using Tdcad.Core.Document;
using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;
using Tdcad.Core.Scene;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Evaluated kinematic pose of a single sectional garage-door slat in ship-local space.
/// SegmentIndex: 0 = Sloped Bay Ramp (Seg A), 1 = Brow Roller Elbow (Seg B),
/// 2 = Horizontal Ceiling Pocket (Seg C), 3 = Aft 90° Bend (Seg D), 4 = Vertical Magazine (Seg E).
/// </summary>
public readonly record struct SlatTrackPose(Vec3 Position, double PitchDeg, int SegmentIndex);

/// <summary>
/// Piecewise C1-continuous 5-segment J-track specification for an Atlas Class Carrier
/// retractable sectional armored garage door. All coordinates are in Atlas ship-local space.
/// </summary>
public sealed record GarageDoorTrackSpec(
    string Name,
    double BayCenterX,
    double SlopeDeg,
    double YCeiling,
    double ZUpperElbowEnd,
    double UpperElbowRadius,
    double SegALength,
    double SegCLength,
    double AftElbowRadius,
    double SegELength,
    int SlatCount,
    double SlatWidth,
    double SlatPitch,
    double SlatLength,
    double SlatHalfThickness,
    double MaxTravel)
{
    public double SlopeRad => SlopeDeg * System.Math.PI / 180.0;
    public double SegBLength => UpperElbowRadius * SlopeRad;
    public double SegDLength => AftElbowRadius * (System.Math.PI * 0.5);

    public double ZSegAEnd => ZUpperElbowEnd + UpperElbowRadius * System.Math.Sin(SlopeRad);
    public double YSegAEnd => (YCeiling - UpperElbowRadius) + UpperElbowRadius * System.Math.Cos(SlopeRad);
    public double ZAftElbowStart => ZUpperElbowEnd - SegCLength;
    public double ZVerticalDrop => ZAftElbowStart - AftElbowRadius;

    public double S_BStart => SegALength;
    public double S_CStart => S_BStart + SegBLength;
    public double S_DStart => S_CStart + SegCLength;
    public double S_EStart => S_DStart + SegDLength;
    public double TotalTrackLength => S_EStart + SegELength;

    /// <summary>
    /// Evaluates ship-local slat center position and X-rotation pitch angle at arc-length s (in CAD meters
    /// measured aft-and-up from the bottom front launch-bay stop).
    /// </summary>
    public SlatTrackPose EvaluatePoseAtArcLength(double s)
    {
        double alpha = SlopeRad;
        double sB = S_BStart;
        double sC = S_CStart;
        double sD = S_DStart;
        double sE = S_EStart;

        if (s <= sB)
        {
            // Seg A: sloped straight track over the hangar opening
            double u = sB - s;
            double z = ZSegAEnd + u * System.Math.Cos(alpha);
            double y = YSegAEnd - u * System.Math.Sin(alpha);
            return new SlatTrackPose(new Vec3(BayCenterX, y, z), SlopeDeg, 0);
        }

        if (s <= sC)
        {
            // Seg B: smooth C1 upper brow roller elbow (+SlopeDeg -> 0 deg)
            double theta = alpha - (s - sB) / UpperElbowRadius;
            double z = ZUpperElbowEnd + UpperElbowRadius * System.Math.Sin(theta);
            double y = (YCeiling - UpperElbowRadius) + UpperElbowRadius * System.Math.Cos(theta);
            return new SlatTrackPose(new Vec3(BayCenterX, y, z), theta * 180.0 / System.Math.PI, 1);
        }

        if (s <= sD)
        {
            // Seg C: horizontal internal ceiling pocket
            double d = s - sC;
            double z = ZUpperElbowEnd - d;
            return new SlatTrackPose(new Vec3(BayCenterX, YCeiling, z), 0.0, 2);
        }

        if (s <= sE)
        {
            // Seg D: smooth C1 aft 90-degree roller elbow (0 deg -> -90 deg)
            double phi = (s - sD) / AftElbowRadius;
            double z = ZAftElbowStart - AftElbowRadius * System.Math.Sin(phi);
            double y = (YCeiling - AftElbowRadius) + AftElbowRadius * System.Math.Cos(phi);
            return new SlatTrackPose(new Vec3(BayCenterX, y, z), -phi * 180.0 / System.Math.PI, 3);
        }

        // Seg E: vertical downward magazine drop inside hull/sponson core
        {
            double d = s - sE;
            double y = (YCeiling - AftElbowRadius) - d;
            return new SlatTrackPose(new Vec3(BayCenterX, y, ZVerticalDrop), -90.0, 4);
        }
    }

    /// <summary>
    /// Computes poses for all slats (index 0 = leading bottom slat, N-1 = trailing top slat)
    /// for openFraction01 in [0.0 = sealed closed, 1.0 = fully retracted inside hull].
    /// </summary>
    public SlatTrackPose[] EvaluateSlats(double openFraction01)
    {
        double t = System.Math.Clamp(openFraction01, 0.0, 1.0);
        double travel = t * MaxTravel;
        double startCenterS = SlatPitch * 0.5;
        var poses = new SlatTrackPose[SlatCount];
        for (int i = 0; i < SlatCount; i++)
        {
            double s = startCenterS + i * SlatPitch + travel;
            poses[i] = EvaluatePoseAtArcLength(s);
        }
        return poses;
    }

    /// <summary>
    /// Returns the 8 world-space corner points of a slat box at the given track pose,
    /// useful for geometric collision/containment verification.
    /// </summary>
    public Vec3[] EvaluateSlatBoundsCorners(SlatTrackPose pose, double lateralMargin = 0.0)
    {
        double hx = SlatWidth * 0.5 + lateralMargin;
        double hy = SlatHalfThickness;
        double hz = SlatLength * 0.5;
        Mat4 m = Mat4.FromTRS(pose.Position, new Vec3(pose.PitchDeg, 0.0, 0.0), Vec3.One);

        var corners = new Vec3[8];
        int idx = 0;
        foreach (double sx in new[] { -hx, hx })
        {
            foreach (double sy in new[] { -hy, hy })
            {
                foreach (double sz in new[] { -hz, hz })
                    corners[idx++] = m.TransformPoint(new Vec3(sx, sy, sz));
            }
        }
        return corners;
    }
}

/// <summary>
/// Articulated Film Studio actor state for an Atlas Class Carrier with independent
/// sectional garage-door actuation per launch bay and live engine glow modulation.
/// </summary>
public sealed class AtlasCarrierActorState
{
    public string ActorId { get; init; } = "atlas_carrier_1";
    public Mat4 WorldTransform { get; set; } = Mat4.Identity;

    // Door retraction fractions: 0.0 = flush sealed closed, 1.0 = recessed inside internal J-track magazine
    public double BowDoorOpen01 { get; set; } = 1.0;
    public double PortWingDoorOpen01 { get; set; } = 1.0;
    public double StarboardWingDoorOpen01 { get; set; } = 1.0;

    // Propulsion telemetry for Film Studio shaders
    public float EngineThrottle01 { get; set; } = 0.65f;
    public float EngineAccel01 { get; set; } = 0.15f;
    public float EnginePulsePhase { get; set; }
}

/// <summary>
/// Kinematic rig &amp; modular Film Studio asset loader for the modernized Atlas Class Carrier.
/// Drives 34 articulated garage-door slats across 3 fighter launch bays along C1 J-tracks
/// that curve smoothly into internal hull and wing-sponson pockets.
/// </summary>
public static class AtlasCarrierRig
{
    public const string AssetStaticHull   = "atlas_carrier_static_hull";
    public const string AssetBowSlat      = "atlas_carrier_bow_slat";
    public const string AssetBowLeadSlat  = "atlas_carrier_bow_lead_slat";
    public const string AssetWingSlat     = "atlas_carrier_wing_slat";
    public const string AssetWingLeadSlat = "atlas_carrier_wing_lead_slat";

    public const int BowSlatCount = 12;
    public const int WingSlatCount = 11;
    public const int TotalSlatCount = BowSlatCount + WingSlatCount * 2; // 34 articulated slats

    public static readonly GarageDoorTrackSpec BowBayTrack = new(
        Name: "Bow Launch Bay #1",
        BayCenterX: 0.0,
        SlopeDeg: System.Math.Atan2(6.8, 27.0) * 180.0 / System.Math.PI, // 14.136 deg
        YCeiling: 7.75,
        ZUpperElbowEnd: 34.40,
        UpperElbowRadius: 2.00,
        SegALength: 25.00,
        SegCLength: 9.60,
        AftElbowRadius: 1.80,
        SegELength: 10.60,
        SlatCount: BowSlatCount,
        SlatWidth: 14.00,
        SlatPitch: 2.00,
        SlatLength: 1.95,
        SlatHalfThickness: 0.22,
        MaxTravel: 23.30);

    public static readonly GarageDoorTrackSpec PortWingBayTrack = CreateWingTrack("Port Wing Bay #2", +25.50);
    public static readonly GarageDoorTrackSpec StarboardWingBayTrack = CreateWingTrack("Starboard Wing Bay #3", -25.50);

    private static GarageDoorTrackSpec CreateWingTrack(string name, double bayCenterX) => new(
        Name: name,
        BayCenterX: bayCenterX,
        SlopeDeg: System.Math.Atan2(6.4, 23.7) * 180.0 / System.Math.PI, // 15.111 deg
        YCeiling: 7.80,
        ZUpperElbowEnd: -39.0 - 6.60, // -45.60 in ship-local space (wing mount at Z = -39.0)
        UpperElbowRadius: 1.80,
        SegALength: 22.40,
        SegCLength: 8.60,
        AftElbowRadius: 1.60,
        SegELength: 9.80,
        SlatCount: WingSlatCount,
        SlatWidth: 14.20,
        SlatPitch: 2.00,
        SlatLength: 1.95,
        SlatHalfThickness: 0.22,
        MaxTravel: 20.80);

    /// <summary>
    /// Ensures the modernized Atlas Class Carrier modular submodels exist in library.BaseDirectory
    /// and loads the static carrier shell + 4 reusable garage-door slat meshes into library.Assets.
    /// </summary>
    public static void LoadAssets(FilmAssetLibrary library)
    {
        string dir = library.BaseDirectory;
        EnsureModernizedSubmodelsExist(dir);

        // Combine the 6 static subassemblies at their nominal ship mounts (without slats)
        var staticDoc = new TdcadDocument
        {
            FilePath = Path.Combine(dir, "__atlas_static_hull_virtual.tdcad")
        };
        staticDoc.Lines.Add(new DocumentLine { LineNumber = 1, Element = new RefElement { Target = AtlasCarrierBuilder.HullSubmodelFileName, Layer = "atlas_hull", Position = Vec3.Zero } });
        staticDoc.Lines.Add(new DocumentLine { LineNumber = 2, Element = new RefElement { Target = AtlasCarrierBuilder.BowHangarSubmodelFileName, Layer = "atlas_bow_hangar", Position = Vec3.Zero } });
        staticDoc.Lines.Add(new DocumentLine { LineNumber = 3, Element = new RefElement { Target = AtlasCarrierBuilder.WingPortSubmodelFileName, Layer = "atlas_wing_sponsons", Position = AtlasCarrierBuilder.PortWingPos } });
        staticDoc.Lines.Add(new DocumentLine { LineNumber = 4, Element = new RefElement { Target = AtlasCarrierBuilder.WingStarboardSubmodelFileName, Layer = "atlas_wing_sponsons", Position = AtlasCarrierBuilder.StarboardWingPos } });
        staticDoc.Lines.Add(new DocumentLine { LineNumber = 5, Element = new RefElement { Target = AtlasCarrierBuilder.BridgeSubmodelFileName, Layer = "atlas_bridge", Position = AtlasCarrierBuilder.BridgeMountPos } });
        staticDoc.Lines.Add(new DocumentLine { LineNumber = 6, Element = new RefElement { Target = AtlasCarrierBuilder.EngineSubmodelFileName, Layer = "atlas_engines", Position = AtlasCarrierBuilder.EngineMountPos } });

        library.Assets[AssetStaticHull]   = SceneBuilder.Build(staticDoc);
        library.Assets[AssetBowSlat]      = ParseAndBuild(Path.Combine(dir, AtlasCarrierBuilder.BowSlatSubmodelFileName));
        library.Assets[AssetBowLeadSlat]  = ParseAndBuild(Path.Combine(dir, AtlasCarrierBuilder.BowLeadSlatSubmodelFileName));
        library.Assets[AssetWingSlat]     = ParseAndBuild(Path.Combine(dir, AtlasCarrierBuilder.WingSlatSubmodelFileName));
        library.Assets[AssetWingLeadSlat] = ParseAndBuild(Path.Combine(dir, AtlasCarrierBuilder.WingLeadSlatSubmodelFileName));
    }

    /// <summary>
    /// Emits 1 static carrier mesh draw call + 34 individually articulated sectional garage-door slat
    /// draw calls driven by BowDoorOpen01, PortWingDoorOpen01, and StarboardWingDoorOpen01.
    /// </summary>
    public static void EmitActorDrawCalls(AtlasCarrierActorState actor, List<MeshDrawCall> outCalls)
    {
        Mat4 shipM = actor.WorldTransform;
        float pulseWave = 0.5f + 0.5f * MathF.Sin(actor.EnginePulsePhase);
        float engIntensity = 0.75f + actor.EngineThrottle01 * 0.9f + actor.EngineAccel01 * (1.8f + 1.35f * pulseWave);

        var hullOverrides = new Dictionary<string, MaterialGlowOverride>(StringComparer.OrdinalIgnoreCase)
        {
            ["at_plasma_tex"]  = new(engIntensity, actor.EngineAccel01 * 2.0f, 0.08f, 0.44f, 1.00f, 0.92f),
            ["at_plasma_core"] = new(engIntensity * 1.10f, actor.EngineAccel01 * 2.6f, 0.12f, 0.54f, 1.00f, 0.95f)
        };
        outCalls.Add(new MeshDrawCall(AssetStaticHull, shipM, hullOverrides));

        EmitBaySlats(shipM, BowBayTrack, actor.BowDoorOpen01, AssetBowLeadSlat, AssetBowSlat, outCalls);
        EmitBaySlats(shipM, PortWingBayTrack, actor.PortWingDoorOpen01, AssetWingLeadSlat, AssetWingSlat, outCalls);
        EmitBaySlats(shipM, StarboardWingBayTrack, actor.StarboardWingDoorOpen01, AssetWingLeadSlat, AssetWingSlat, outCalls);
    }

    private static void EmitBaySlats(
        Mat4 shipM,
        GarageDoorTrackSpec track,
        double open01,
        string leadAsset,
        string standardAsset,
        List<MeshDrawCall> outCalls)
    {
        SlatTrackPose[] poses = track.EvaluateSlats(open01);
        for (int i = 0; i < poses.Length; i++)
        {
            var pose = poses[i];
            string asset = i == 0 ? leadAsset : standardAsset;
            Mat4 m = shipM * Mat4.FromTRS(pose.Position, new Vec3(pose.PitchDeg, 0.0, 0.0), Vec3.One);
            outCalls.Add(new MeshDrawCall(asset, m));
        }
    }

    private static void EnsureModernizedSubmodelsExist(string dir)
    {
        string[] required =
        [
            AtlasCarrierBuilder.HullSubmodelFileName,
            AtlasCarrierBuilder.BowHangarSubmodelFileName,
            AtlasCarrierBuilder.BowSlatSubmodelFileName,
            AtlasCarrierBuilder.BowLeadSlatSubmodelFileName,
            AtlasCarrierBuilder.WingPortSubmodelFileName,
            AtlasCarrierBuilder.WingStarboardSubmodelFileName,
            AtlasCarrierBuilder.WingSlatSubmodelFileName,
            AtlasCarrierBuilder.WingLeadSlatSubmodelFileName,
            AtlasCarrierBuilder.BridgeSubmodelFileName,
            AtlasCarrierBuilder.EngineSubmodelFileName
        ];

        if (required.Any(name => !File.Exists(Path.Combine(dir, name))))
            AtlasCarrierBuilder.BuildStandaloneCarrier(dir);
    }

    private static BuiltScene ParseAndBuild(string filePath)
    {
        var doc = TdcadParser.Parse(File.ReadAllText(filePath), filePath);
        return SceneBuilder.Build(doc);
    }
}
