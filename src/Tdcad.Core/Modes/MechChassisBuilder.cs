using Tdcad.Core.Document;
using Tdcad.Core.Math;

namespace Tdcad.Core.Modes;

public enum MechLegConfig
{
    DigitigradeBiped,
    HumanoidBiped,
    QuadrupedWalker,
    SpiderMultiLeg,
    TripodWalker,
    IndustrialLoader
}

public enum MechArchetype
{
    HeavyOmniMech,    // Timber Wolf / Mad Cat style digitigrade biped
    AssaultHumanoid,  // Atlas / Battlemaster heavy humanoid biped
    QuadBattleMech,   // Goliath / Scorpion 4-legged quadruped mech
    ArachnidSpider,   // 6- or 8-legged independent spider mech
    SuperheavyTripod  // Ares-class 3-legged radial tripod
}

public sealed class MechChassisSpec
{
    public string Name { get; set; } = "mech_heavy_omni";
    public MechArchetype Archetype { get; set; } = MechArchetype.HeavyOmniMech;
    public MechLegConfig LegConfig { get; set; } = MechLegConfig.DigitigradeBiped;

    public double TotalHeight { get; set; } = 11.2;    // Target standing height (m)
    public double PelvisHeight { get; set; } = 5.6;    // Hip/pelvis height above ground Y=0
    public double StanceRadius { get; set; } = 2.0;    // Lateral foot stance half-width (or radial radius for Spider/Tripod)
    public double TorsoWidth { get; set; } = 3.4;
    public double TorsoDepth { get; set; } = 3.2;
    public double TorsoHeight { get; set; } = 2.9;
    public int SpiderLegCount { get; set; } = 6;       // 4..8 independent radial legs (used for SpiderMultiLeg)

    // Live IK Pose & Walk-Cycle controls
    public double StridePhaseDeg { get; set; } = 0.0;  // 0..360 deg walk cycle
    public double StrideAmplitude { get; set; } = 0.0; // 0 = neutral standing; 0.5..1.8m = active stride!
    public double TorsoTwistDeg { get; set; } = 0.0;   // -60..+60 deg waist twist
    public double TorsoPitchDeg { get; set; } = 0.0;   // -18..+18 deg forward/back lean

    // Features
    public bool IncludeArms { get; set; } = true;
    public bool IncludeHydraulics { get; set; } = true;
    public bool IncludeArmorShrouds { get; set; } = true;
    public bool PackageAsSubmodel { get; set; } = false;

    public string ArmorMaterial { get; set; } = "hull_gray";
    public string FrameMaterial { get; set; } = "hull_dark";
    public string AccentMaterial { get; set; } = "accent_orange";
    public string GlassMaterial { get; set; } = "glass_cyan";
    public string Layer { get; set; } = "mech_chassis";

    public static MechChassisSpec FromArchetype(MechArchetype archetype) => archetype switch
    {
        MechArchetype.HeavyOmniMech => new MechChassisSpec
        {
            Name = "mech_timber_omni",
            Archetype = archetype,
            LegConfig = MechLegConfig.DigitigradeBiped,
            TotalHeight = 11.2,
            PelvisHeight = 5.6,
            StanceRadius = 1.9,
            TorsoWidth = 3.3,
            TorsoDepth = 3.8,
            TorsoHeight = 2.8,
            IncludeArms = true,
            IncludeHydraulics = true,
            ArmorMaterial = "hull_gray",
            FrameMaterial = "hull_dark",
            AccentMaterial = "accent_orange"
        },
        MechArchetype.AssaultHumanoid => new MechChassisSpec
        {
            Name = "mech_assault_titan",
            Archetype = archetype,
            LegConfig = MechLegConfig.HumanoidBiped,
            TotalHeight = 13.4,
            PelvisHeight = 6.4,
            StanceRadius = 2.1,
            TorsoWidth = 4.4,
            TorsoDepth = 3.0,
            TorsoHeight = 3.6,
            IncludeArms = true,
            IncludeHydraulics = true,
            ArmorMaterial = "armor_white",
            FrameMaterial = "hull_dark",
            AccentMaterial = "accent_orange"
        },
        MechArchetype.QuadBattleMech => new MechChassisSpec
        {
            Name = "mech_quad_goliath",
            Archetype = archetype,
            LegConfig = MechLegConfig.QuadrupedWalker,
            TotalHeight = 8.4,
            PelvisHeight = 4.6,
            StanceRadius = 2.4,
            TorsoWidth = 3.2,
            TorsoDepth = 5.8,
            TorsoHeight = 2.2,
            IncludeArms = false,
            IncludeHydraulics = true,
            ArmorMaterial = "hull_gray",
            FrameMaterial = "hull_dark",
            AccentMaterial = "accent_orange"
        },
        MechArchetype.ArachnidSpider => new MechChassisSpec
        {
            Name = "mech_spider_6leg",
            Archetype = archetype,
            LegConfig = MechLegConfig.SpiderMultiLeg,
            SpiderLegCount = 6,
            TotalHeight = 7.4,
            PelvisHeight = 4.0,
            StanceRadius = 4.2,
            TorsoWidth = 3.6,
            TorsoDepth = 3.8,
            TorsoHeight = 2.0,
            IncludeArms = false,
            IncludeHydraulics = true,
            ArmorMaterial = "hull_dark",
            FrameMaterial = "hull_gray",
            AccentMaterial = "accent_orange"
        },
        MechArchetype.SuperheavyTripod => new MechChassisSpec
        {
            Name = "mech_tripod_ares",
            Archetype = archetype,
            LegConfig = MechLegConfig.TripodWalker,
            TotalHeight = 13.8,
            PelvisHeight = 6.8,
            StanceRadius = 3.6,
            TorsoWidth = 4.2,
            TorsoDepth = 4.2,
            TorsoHeight = 3.4,
            IncludeArms = true,
            IncludeHydraulics = true,
            ArmorMaterial = "hull_gray",
            FrameMaterial = "hull_dark",
            AccentMaterial = "accent_orange"
        },
        _ => new MechChassisSpec()
    };
}

public static class MechHardpoints
{
    public const string Head = "mount_head";
    public const string TorsoCenter = "mount_torso_center";
    public const string TorsoLeft = "mount_torso_L";
    public const string TorsoRight = "mount_torso_R";
    public const string ShoulderLeft = "mount_shoulder_L";
    public const string ShoulderRight = "mount_shoulder_R";
    public const string ArmLeft = "mount_arm_L";
    public const string ArmRight = "mount_arm_R";
    public const string BackJets = "mount_back_jets";
    public const string FootPrefix = "mount_foot_";

    public static Dictionary<string, Vec3> FindMounts(TdcadDocument doc) =>
        AircraftHardpoints.FindMounts(doc);

    public static List<Vec3> FindFootMounts(TdcadDocument doc) =>
        FindMounts(doc)
            .Where(kv => kv.Key.StartsWith(FootPrefix, StringComparison.OrdinalIgnoreCase))
            .OrderBy(kv => kv.Key)
            .Select(kv => kv.Value)
            .ToList();
}

public sealed record MechLegSkeletonPreview(
    Vec3 Hip,
    Vec3 Knee,
    Vec3 Ankle,
    Vec3 Foot,
    Vec3? PistonStart,
    Vec3? PistonEnd);

public sealed record MechStabilityReport(
    Vec3 CenterOfGravity,
    List<Vec2> FootprintPolygonXZ,
    bool IsStaticallyStable,
    double StabilityMarginMeters,
    string Summary);

public sealed record MechBuildResult(
    List<GeometryElement> GeometryElements,
    List<PtElement> MountPoints,
    List<TdcadElement> AllDocumentElements,
    List<MechLegSkeletonPreview> LegSkeletons,
    MechStabilityReport Stability);

public static class MechChassisBuilder
{
    public static MechBuildResult Build(MechChassisSpec spec)
    {
        var geom = new List<GeometryElement>();
        var mounts = new List<PtElement>();
        var legPreviews = new List<MechLegSkeletonPreview>();

        double hipY = System.Math.Max(2.0, spec.PelvisHeight);
        double torsoY = hipY + 0.75 + spec.TorsoHeight * 0.5;
        double strideRad = spec.StridePhaseDeg * System.Math.PI / 180.0;
        double strideAmp = System.Math.Clamp(spec.StrideAmplitude, 0.0, 2.2);

        // 1. Pelvis / Lower Chassis Core
        if (spec.LegConfig == MechLegConfig.SpiderMultiLeg)
        {
            geom.Add(new CylElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = new Vec3(0, hipY, 0), Radius = spec.TorsoWidth * 0.48, Length = 0.95, Segments = System.Math.Clamp(spec.SpiderLegCount * 2, 8, 20) });
        }
        else if (spec.LegConfig == MechLegConfig.TripodWalker)
        {
            geom.Add(new CylElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = new Vec3(0, hipY, 0), Radius = spec.TorsoWidth * 0.44, Length = 1.15, Segments = 12 });
        }
        else if (spec.LegConfig == MechLegConfig.QuadrupedWalker)
        {
            geom.Add(new BoxElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = new Vec3(0, hipY, 0), Size = new Vec3(spec.TorsoWidth * 0.72, 0.95, spec.TorsoDepth * 0.85) });
        }
        else
        {
            geom.Add(new BoxElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = new Vec3(0, hipY, 0), Size = new Vec3(spec.StanceRadius * 1.15, 0.95, spec.TorsoDepth * 0.56) });
            geom.Add(new CylElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = new Vec3(0, hipY, 0), Radius = 0.42, Length = spec.StanceRadius * 1.75, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
        }

        // 2. Build IK Legs per LegConfig
        var legSpecs = ComputeLegDefinitions(spec, hipY, strideRad, strideAmp);
        for (int i = 0; i < legSpecs.Count; i++)
        {
            var (hip, foot, bendDir, legThick, isDigitigrade) = legSpecs[i];
            BuildIkLeg(geom, legPreviews, hip, foot, bendDir, legThick, isDigitigrade, spec);
            mounts.Add(new PtElement { Name = $"{MechHardpoints.FootPrefix}{i}", Position = new Vec3(foot.X, 0.0, foot.Z) });
        }

        // 3. Waist Turntable + Upper Torso (rotated by TorsoTwistDeg & TorsoPitchDeg!)
        Vec3 waistPivot = new(0, hipY + 0.58, 0);
        geom.Add(new CylElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = waistPivot, Radius = System.Math.Min(spec.TorsoWidth, spec.TorsoDepth) * 0.30, Length = 0.65, Segments = 18 });

        var torsoXform = Mat4.Translation(waistPivot) * Mat4.RotationY(spec.TorsoTwistDeg) * Mat4.RotationX(spec.TorsoPitchDeg);
        var torsoLocal = new List<GeometryElement>();
        var torsoLocalMounts = new List<PtElement>();
        BuildTorsoAndArmsLocal(torsoLocal, torsoLocalMounts, spec, torsoY - waistPivot.Y);

        foreach (var el in torsoLocal)
            geom.Add(TransformTorsoElement(el, torsoXform, spec.TorsoTwistDeg, spec.TorsoPitchDeg));

        foreach (var m in torsoLocalMounts)
        {
            mounts.Add(new PtElement
            {
                Name = m.Name,
                Position = torsoXform.TransformPoint(m.Position)
            });
        }

        // 4. Center-of-Gravity & Footprint Stability Polygon analysis
        var footPts = legPreviews.Select(l => new Vec3(l.Foot.X, 0, l.Foot.Z)).ToList();
        var cg = EstimateCenterOfGravity(geom);
        var stability = AnalyzeStability(cg, footPts);

        // 5. Assemble document lines
        var all = new List<TdcadElement> { new LayerDef { Name = spec.Layer } };
        if (spec.PackageAsSubmodel)
        {
            string smName = Sanitize(spec.Name, "mech_chassis");
            all.Add(new SubmodelBegin { Name = smName });
            all.AddRange(geom);
            all.Add(new SubmodelEnd());
            all.Add(new RefElement { Target = $"#{smName}", Position = Vec3.Zero, Layer = spec.Layer });
        }
        else
        {
            all.AddRange(geom);
        }
        all.AddRange(mounts);

        return new MechBuildResult(geom, mounts, all, legPreviews, stability);
    }

    private static List<(Vec3 Hip, Vec3 Foot, Vec3 BendDir, double Thick, bool Digitigrade)> ComputeLegDefinitions(
        MechChassisSpec spec, double hipY, double strideRad, double strideAmp)
    {
        var legs = new List<(Vec3, Vec3, Vec3, double, bool)>();
        double r = System.Math.Max(1.0, spec.StanceRadius);

        switch (spec.LegConfig)
        {
            case MechLegConfig.HumanoidBiped:
            case MechLegConfig.IndustrialLoader:
            {
                double thick = spec.LegConfig == MechLegConfig.IndustrialLoader ? 0.72 : 0.92;
                foreach (double s in new[] { -1.0, 1.0 })
                {
                    double phase = s < 0 ? strideRad : strideRad + System.Math.PI;
                    double zStep = System.Math.Sin(phase) * strideAmp;
                    double yLift = System.Math.Max(0, System.Math.Cos(phase)) * strideAmp * 0.28;
                    Vec3 hip = new(s * r * 0.86, hipY, 0);
                    Vec3 foot = new(s * r, yLift, zStep);
                    // Humanoid knee bends FORWARD (+Z)
                    legs.Add((hip, foot, Vec3.UnitZ, thick, false));
                }
                break;
            }

            case MechLegConfig.DigitigradeBiped:
            {
                foreach (double s in new[] { -1.0, 1.0 })
                {
                    double phase = s < 0 ? strideRad : strideRad + System.Math.PI;
                    double zStep = System.Math.Sin(phase) * strideAmp;
                    double yLift = System.Math.Max(0, System.Math.Cos(phase)) * strideAmp * 0.28;
                    Vec3 hip = new(s * r * 0.85, hipY, 0);
                    Vec3 foot = new(s * r, yLift, zStep + 0.15);
                    // Reverse knee bends BACKWARD (-Z) on lower leg / forward thigh!
                    legs.Add((hip, foot, Vec3.UnitZ, 0.86, true));
                }
                break;
            }

            case MechLegConfig.QuadrupedWalker:
            {
                // 4 quadruped legs: Front L/R + Rear L/R with alternating diagonal trot gait!
                double zOff = spec.TorsoDepth * 0.40;
                var corners = new (double sx, double sz, double phaseOff)[]
                {
                    (-1,  1, 0.0),
                    ( 1,  1, System.Math.PI),
                    (-1, -1, System.Math.PI),
                    ( 1, -1, 0.0)
                };
                foreach (var (sx, sz, pOff) in corners)
                {
                    double phase = strideRad + pOff;
                    double zStep = System.Math.Sin(phase) * strideAmp * 0.85;
                    double yLift = System.Math.Max(0, System.Math.Cos(phase)) * strideAmp * 0.24;
                    Vec3 hip = new(sx * spec.TorsoWidth * 0.44, hipY, sz * zOff);
                    Vec3 foot = new(sx * r, yLift, sz * (zOff + 0.35) + zStep);
                    // Front legs bend slightly aft (elbow), rear legs bend forward (stifle) — classic quadruped silhouette!
                    Vec3 bend = sz > 0 ? -Vec3.UnitZ : Vec3.UnitZ;
                    legs.Add((hip, foot, bend, 0.72, false));
                }
                break;
            }

            case MechLegConfig.SpiderMultiLeg:
            {
                // Independent radially splayed 4, 6, or 8 arachnid legs with alternating tripod gait!
                int count = System.Math.Clamp(spec.SpiderLegCount, 4, 8);
                double hipRad = spec.TorsoWidth * 0.48;
                for (int i = 0; i < count; i++)
                {
                    double ang = (2.0 * System.Math.PI * i / count) + (System.Math.PI / count);
                    double ca = System.Math.Cos(ang);
                    double sa = System.Math.Sin(ang);
                    Vec3 radial = new(ca, 0, sa);
                    Vec3 tangent = new(-sa, 0, ca);

                    // Alternating spider gait (even legs vs odd legs!)
                    double phase = strideRad + (i % 2 == 0 ? 0.0 : System.Math.PI);
                    double swing = System.Math.Sin(phase) * strideAmp * 0.65;
                    double lift = System.Math.Max(0, System.Math.Cos(phase)) * strideAmp * 0.35;

                    Vec3 hip = new(ca * hipRad, hipY, sa * hipRad);
                    Vec3 foot = new Vec3(ca * r, lift, sa * r) + tangent * swing;
                    // Arachnid knees arch HIGH UPWARD (+Y) and slightly outward!
                    Vec3 bend = (Vec3.UnitY * 1.4 + radial * 0.6).Normalized();
                    legs.Add((hip, foot, bend, 0.56, false));
                }
                break;
            }

            case MechLegConfig.TripodWalker:
            {
                // 3 radial legs at 120° intervals (front-center or rear-center balanced tripod!)
                double hipRad = spec.TorsoWidth * 0.40;
                double[] anglesDeg = [30.0, 150.0, 270.0]; // Front-Right, Front-Left, Rear-Center
                for (int i = 0; i < 3; i++)
                {
                    double ang = anglesDeg[i] * System.Math.PI / 180.0;
                    double ca = System.Math.Cos(ang);
                    double sa = System.Math.Sin(ang);
                    Vec3 radial = new(ca, 0, sa);

                    double phase = strideRad + i * (2.0 * System.Math.PI / 3.0);
                    double step = System.Math.Sin(phase) * strideAmp * 0.7;
                    double lift = System.Math.Max(0, System.Math.Cos(phase)) * strideAmp * 0.25;

                    Vec3 hip = new(ca * hipRad, hipY, sa * hipRad);
                    Vec3 foot = new(ca * r, lift, sa * r + step);
                    Vec3 bend = (radial + Vec3.UnitY * 0.35).Normalized();
                    legs.Add((hip, foot, bend, 0.96, false));
                }
                break;
            }
        }
        return legs;
    }

    /// <summary>
    /// Exact 2-bone analytical Inverse Kinematics solver in 3D.
    /// Given root (hip), target (ankle), bone lengths (l1, l2), and preferred knee pole vector (bendDir),
    /// returns the exact 3D knee joint position!
    /// </summary>
    public static Vec3 SolveTwoBoneIk(Vec3 root, Vec3 target, double l1, double l2, Vec3 bendDir)
    {
        Vec3 diff = target - root;
        double d = diff.Length;
        double maxReach = (l1 + l2) * 0.992;
        double minReach = System.Math.Abs(l1 - l2) + 0.05;
        d = System.Math.Clamp(d, minReach, maxReach);

        Vec3 dir = diff.Length > 1e-6 ? diff.Normalized() : -Vec3.UnitY;
        // Law of cosines for distance along root->target and perpendicular offset toward bendDir
        double a = (l1 * l1 - l2 * l2 + d * d) / (2.0 * d);
        double h = System.Math.Sqrt(System.Math.Max(0.0, l1 * l1 - a * a));

        // Orthogonalize bendDir against dir
        Vec3 pole = bendDir - dir * Vec3.Dot(bendDir, dir);
        if (pole.LengthSquared < 1e-8)
            pole = System.Math.Abs(dir.Z) < 0.9 ? Vec3.UnitZ : Vec3.UnitX;
        pole = pole.Normalized();

        return root + dir * a + pole * h;
    }

    private static void BuildIkLeg(
        List<GeometryElement> geom,
        List<MechLegSkeletonPreview> previews,
        Vec3 hip, Vec3 foot, Vec3 bendDir, double thick, bool isDigitigrade, MechChassisSpec spec)
    {
        Vec3 ankle = foot + new Vec3(0, 0.55, isDigitigrade ? -0.35 : 0.0);
        double dist = Vec3.Distance(hip, ankle);

        double l1, l2;
        if (spec.LegConfig == MechLegConfig.SpiderMultiLeg)
        {
            l1 = System.Math.Max(dist * 0.56, 2.2);
            l2 = System.Math.Max(dist * 0.72, 3.0);
        }
        else if (isDigitigrade)
        {
            l1 = dist * 0.54;
            l2 = dist * 0.58;
        }
        else
        {
            l1 = dist * 0.55;
            l2 = dist * 0.55;
        }

        // For digitigrade BattleMechs, knee bends forward (+Z) and ankle kicks back (-Z) then foot forward!
        Vec3 knee = SolveTwoBoneIk(hip, ankle, l1, l2, bendDir);

        // Hip, Knee & Ankle mechanical joint drums
        geom.Add(new CylElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = hip, Radius = thick * 0.52, Length = thick * 1.15, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
        geom.Add(new CylElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = knee, Radius = thick * 0.48, Length = thick * 1.10, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
        geom.Add(new CylElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = ankle, Radius = thick * 0.36, Length = thick * 0.95, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });

        // Upper thigh limb + lower shin limb aligned along exact IK bones
        AddLimbSegment(geom, hip, knee, thick * 0.96, thick * 1.05, spec.ArmorMaterial, spec.Layer);
        AddLimbSegment(geom, knee, ankle, thick * 0.84, thick * 0.92, spec.ArmorMaterial, spec.Layer);
        if (Vec3.Distance(ankle, foot) > 0.25)
            AddLimbSegment(geom, ankle, foot + new Vec3(0, 0.28, 0), thick * 0.55, thick * 0.65, spec.FrameMaterial, spec.Layer);

        // Armored Knee Guard cap
        if (spec.IncludeArmorShrouds)
        {
            geom.Add(new WedgeElement
            {
                Material = spec.AccentMaterial,
                Layer = spec.Layer,
                Position = knee + bendDir.Normalized() * (thick * 0.48),
                Size = new Vec3(thick * 0.85, thick * 0.65, thick * 0.55)
            });
        }

        // Dynamic Hydraulic Piston spanning thigh-to-shin behind/beside the knee!
        Vec3? pStart = null, pEnd = null;
        if (spec.IncludeHydraulics)
        {
            Vec3 backOffset = -bendDir.Normalized() * (thick * 0.58);
            pStart = Vec3.Lerp(hip, knee, 0.42) + backOffset;
            pEnd = Vec3.Lerp(knee, ankle, 0.42) + backOffset;
            AddHydraulicPiston(geom, pStart.Value, pEnd.Value, thick * 0.14, spec.FrameMaterial, "armor_white", spec.Layer);
        }

        // Armored Foot Pad (wide heavy BattleMech toes or pointed arachnid claw foot!)
        if (spec.LegConfig == MechLegConfig.SpiderMultiLeg)
        {
            geom.Add(new CylElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = foot + new Vec3(0, 0.22, 0), Radius = thick * 0.52, Length = 0.44, Segments = 10 });
        }
        else
        {
            geom.Add(new BoxElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = foot + new Vec3(0, 0.24, 0), Size = new Vec3(thick * 1.35, 0.48, thick * 1.55) });
            geom.Add(new WedgeElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = foot + new Vec3(-thick * 0.36, 0.20, thick * 1.15), Size = new Vec3(thick * 0.52, 0.40, thick * 0.95) });
            geom.Add(new WedgeElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = foot + new Vec3( thick * 0.36, 0.20, thick * 1.15), Size = new Vec3(thick * 0.52, 0.40, thick * 0.95) });
            geom.Add(new WedgeElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = foot + new Vec3(0, 0.20, -thick * 1.02), Size = new Vec3(thick * 0.72, 0.38, thick * 0.80), RotationDeg = new Vec3(0, 180, 0) });
        }

        previews.Add(new MechLegSkeletonPreview(hip, knee, ankle, foot, pStart, pEnd));
    }

    private static void BuildTorsoAndArmsLocal(
        List<GeometryElement> geom,
        List<PtElement> mounts,
        MechChassisSpec spec,
        double localTorsoCenterY)
    {
        double tw = spec.TorsoWidth;
        double th = spec.TorsoHeight;
        double td = spec.TorsoDepth;
        Vec3 c = new(0, localTorsoCenterY, 0);

        if (spec.LegConfig == MechLegConfig.SpiderMultiLeg)
        {
            // Circular armored spider command hull with forward sensor blister
            geom.Add(new CylElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = c, Radius = tw * 0.52, Length = th, Segments = 12 });
            geom.Add(new WedgeElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = c + new Vec3(0, 0.05, tw * 0.52), Size = new Vec3(tw * 0.58, th * 0.72, 1.35) });
            geom.Add(new BoxElement { Material = spec.GlassMaterial, Layer = spec.Layer, Position = c + new Vec3(0, 0.18, tw * 0.58), Size = new Vec3(tw * 0.44, th * 0.28, 0.65), RotationDeg = new Vec3(14, 0, 0) });
        }
        else if (spec.LegConfig == MechLegConfig.QuadrupedWalker)
        {
            // Low wide BattleTech Quadruped armored hull
            geom.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = c, Size = new Vec3(tw, th, td) });
            geom.Add(new WedgeElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = c + new Vec3(0, -0.08, td * 0.5 + 0.85), Size = new Vec3(tw * 0.86, th * 0.88, 1.70) });
            geom.Add(new BoxElement { Material = spec.GlassMaterial, Layer = spec.Layer, Position = c + new Vec3(0, th * 0.30, td * 0.5 + 0.35), Size = new Vec3(tw * 0.52, th * 0.30, 0.90), RotationDeg = new Vec3(20, 0, 0) });
        }
        else if (spec.LegConfig == MechLegConfig.HumanoidBiped)
        {
            // Heroic broad-shouldered Assault BattleMech torso + armored head cockpit!
            geom.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = c, Size = new Vec3(tw, th, td) });
            geom.Add(new WedgeElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = c + new Vec3(0, 0.15, td * 0.5 + 0.35), Size = new Vec3(tw * 0.76, th * 0.68, 0.75) });
            // Distinct BattleMech armored head + glowing visor slit
            geom.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = c + new Vec3(0, th * 0.5 + 0.55, 0.20), Size = new Vec3(1.25, 1.05, 1.35) });
            geom.Add(new BoxElement { Material = spec.GlassMaterial, Layer = spec.Layer, Position = c + new Vec3(0, th * 0.5 + 0.58, 0.86), Size = new Vec3(0.95, 0.36, 0.18) });
        }
        else
        {
            // Iconic BattleTech Forward-Slung Nose-Cockpit Torso (Timber Wolf / Marauder / Ares style!)
            geom.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = c, Size = new Vec3(tw, th, td * 0.78) });
            geom.Add(new WedgeElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = c + new Vec3(0, -0.10, td * 0.39 + 1.05), Size = new Vec3(tw * 0.66, th * 0.80, 2.1) });
            geom.Add(new BoxElement { Material = spec.GlassMaterial, Layer = spec.Layer, Position = c + new Vec3(0, th * 0.18, td * 0.39 + 0.85), Size = new Vec3(tw * 0.52, th * 0.34, 1.25), RotationDeg = new Vec3(22, 0, 0) });
        }

        // Rear fusion reactor cowling & cooling vents
        geom.Add(new BoxElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = c + new Vec3(0, 0.10, -td * 0.52), Size = new Vec3(tw * 0.72, th * 0.76, 0.95) });

        // Standard BattleTech Bolt-On Hardpoint Mounts
        mounts.Add(new PtElement { Name = MechHardpoints.Head, Position = c + new Vec3(0, th * 0.52 + (spec.LegConfig == MechLegConfig.HumanoidBiped ? 1.05 : 0.05), 0.15) });
        mounts.Add(new PtElement { Name = MechHardpoints.TorsoCenter, Position = c + new Vec3(0, -0.10, td * 0.52) });
        mounts.Add(new PtElement { Name = MechHardpoints.TorsoLeft, Position = c + new Vec3(-tw * 0.34, 0.15, td * 0.42) });
        mounts.Add(new PtElement { Name = MechHardpoints.TorsoRight, Position = c + new Vec3( tw * 0.34, 0.15, td * 0.42) });
        mounts.Add(new PtElement { Name = MechHardpoints.ShoulderLeft, Position = c + new Vec3(-tw * 0.52, th * 0.52, -0.15) });
        mounts.Add(new PtElement { Name = MechHardpoints.ShoulderRight, Position = c + new Vec3( tw * 0.52, th * 0.52, -0.15) });
        mounts.Add(new PtElement { Name = MechHardpoints.BackJets, Position = c + new Vec3(0, 0.05, -td * 0.52 - 0.50) });

        // Optional Articulated Arms + Arm Weapon Hardpoints!
        if (spec.IncludeArms)
        {
            foreach (double s in new[] { -1.0, 1.0 })
            {
                string tag = s < 0 ? MechHardpoints.ArmLeft : MechHardpoints.ArmRight;
                double sx = s * (tw * 0.5 + 0.58);
                Vec3 shoulder = c + new Vec3(sx, th * 0.28, -0.10);
                Vec3 elbow = c + new Vec3(sx + s * 0.16, -th * 0.38, -0.15);
                Vec3 wrist = c + new Vec3(sx + s * 0.16, -th * 0.42, 1.45);

                // Shoulder pauldron & ball joint
                geom.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = shoulder + new Vec3(0, 0.25, 0), Size = new Vec3(1.10, 0.95, 1.35) });
                geom.Add(new CylElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = shoulder, Radius = 0.42, Length = 1.15, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
                // Upper arm + elbow drum + lower forearm weapon boom
                AddLimbSegment(geom, shoulder, elbow, 0.62, 0.68, spec.FrameMaterial, spec.Layer);
                geom.Add(new CylElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = elbow, Radius = 0.38, Length = 0.85, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
                AddLimbSegment(geom, elbow, wrist, 0.72, 0.72, spec.ArmorMaterial, spec.Layer);

                mounts.Add(new PtElement { Name = tag, Position = wrist });
            }
        }
        else
        {
            // Quad/Spider side flank weapon mounts
            mounts.Add(new PtElement { Name = MechHardpoints.ArmLeft, Position = c + new Vec3(-tw * 0.56, 0.0, 0.35) });
            mounts.Add(new PtElement { Name = MechHardpoints.ArmRight, Position = c + new Vec3( tw * 0.56, 0.0, 0.35) });
        }
    }

    public static void AddLimbSegment(List<GeometryElement> geom, Vec3 a, Vec3 b, double w, double d, string mat, string layer)
    {
        Vec3 delta = b - a;
        double len = delta.Length;
        if (len < 0.05) return;
        Vec3 dir = delta / len;
        Vec3 refV = System.Math.Abs(dir.Y) < 0.9 ? Vec3.UnitY : Vec3.UnitX;
        Vec3 right = Vec3.Cross(refV, dir).Normalized();
        Vec3 fwd = Vec3.Cross(dir, right).Normalized();
        var basis = Mat4.FromBasis((a + b) * 0.5, right, dir, fwd);

        geom.Add(new BoxElement
        {
            Material = mat,
            Layer = layer,
            Position = (a + b) * 0.5,
            Size = new Vec3(w, len, d),
            RotationDeg = basis.ExtractEulerDeg()
        });
    }

    /// <summary>
    /// Adds a 2-stage telescoping hydraulic actuator (outer barrel + chrome inner piston rod + end collars)
    /// dynamically stretched between any two 3D anchor points!
    /// </summary>
    public static void AddHydraulicPiston(
        List<GeometryElement> geom, Vec3 a, Vec3 b, double radius,
        string barrelMat, string rodMat, string layer)
    {
        Vec3 delta = b - a;
        double len = delta.Length;
        if (len < 0.1) return;
        Vec3 dir = delta / len;
        Vec3 refV = System.Math.Abs(dir.Y) < 0.9 ? Vec3.UnitY : Vec3.UnitX;
        Vec3 right = Vec3.Cross(refV, dir).Normalized();
        Vec3 fwd = Vec3.Cross(dir, right).Normalized();
        Vec3 rot = Mat4.FromBasis((a + b) * 0.5, right, dir, fwd).ExtractEulerDeg();

        // Outer cylinder barrel (58% length from A)
        double barrelLen = len * 0.58;
        geom.Add(new CylElement { Material = barrelMat, Layer = layer, Position = a + dir * (barrelLen * 0.5), Radius = radius, Length = barrelLen, Segments = 10, RotationDeg = rot });
        // Inner telescoping piston rod (56% length to B)
        double rodLen = len * 0.56;
        geom.Add(new CylElement { Material = rodMat, Layer = layer, Position = b - dir * (rodLen * 0.5), Radius = radius * 0.56, Length = rodLen, Segments = 10, RotationDeg = rot });
        // End clevis collars
        geom.Add(new BoxElement { Material = barrelMat, Layer = layer, Position = a, Size = new Vec3(radius * 2.4, radius * 2.4, radius * 2.4) });
        geom.Add(new BoxElement { Material = barrelMat, Layer = layer, Position = b, Size = new Vec3(radius * 2.2, radius * 2.2, radius * 2.2) });
    }

    private static GeometryElement TransformTorsoElement(GeometryElement el, Mat4 xform, double yawDeg, double pitchDeg)
    {
        var clone = (GeometryElement)el.Clone();
        switch (clone)
        {
            case BoxElement b:
            {
                var m = xform * Mat4.FromTRS(b.Position, b.RotationDeg, Vec3.One);
                b.Position = xform.TransformPoint(b.Position);
                b.RotationDeg = m.ExtractEulerDeg();
                break;
            }
            case WedgeElement w:
            {
                var m = xform * Mat4.FromTRS(w.Position, w.RotationDeg, Vec3.One);
                w.Position = xform.TransformPoint(w.Position);
                w.RotationDeg = m.ExtractEulerDeg();
                break;
            }
            case CylElement c:
            {
                var m = xform * Mat4.FromTRS(c.Position, c.RotationDeg, Vec3.One);
                c.Position = xform.TransformPoint(c.Position);
                c.RotationDeg = m.ExtractEulerDeg();
                break;
            }
        }
        return clone;
    }

    public static Vec3 EstimateCenterOfGravity(IEnumerable<GeometryElement> elements)
    {
        Vec3 weightedSum = Vec3.Zero;
        double totalWeight = 0;
        foreach (var el in elements)
        {
            Vec3 pos;
            double vol;
            switch (el)
            {
                case BoxElement b:
                    pos = b.Position;
                    vol = System.Math.Max(0.05, b.Size.X * b.Size.Y * b.Size.Z);
                    break;
                case WedgeElement w:
                    pos = w.Position;
                    vol = System.Math.Max(0.05, w.Size.X * w.Size.Y * w.Size.Z * 0.5);
                    break;
                case CylElement c:
                    pos = c.Position;
                    vol = System.Math.Max(0.05, System.Math.PI * c.Radius * c.Radius * c.Length);
                    break;
                default:
                    continue;
            }
            weightedSum += pos * vol;
            totalWeight += vol;
        }
        return totalWeight > 1e-6 ? weightedSum / totalWeight : Vec3.Zero;
    }

    /// <summary>
    /// Computes the convex support footprint polygon on the XZ ground plane (padded by foot size)
    /// and tests whether the projected Center of Gravity falls cleanly inside!
    /// </summary>
    public static MechStabilityReport AnalyzeStability(Vec3 cg, IReadOnlyList<Vec3> footPositions)
    {
        var pts = new List<Vec2>();
        const double footPad = 0.65;
        foreach (var f in footPositions)
        {
            pts.Add(new Vec2(f.X - footPad, f.Z - footPad));
            pts.Add(new Vec2(f.X + footPad, f.Z - footPad));
            pts.Add(new Vec2(f.X + footPad, f.Z + footPad));
            pts.Add(new Vec2(f.X - footPad, f.Z + footPad));
        }

        var hull = ComputeConvexHull2D(pts);
        var cg2 = new Vec2(cg.X, cg.Z);
        double margin = ComputeSignedMarginToConvexHull(cg2, hull);
        bool stable = margin >= 0.0;
        string summary = stable
            ? $"CG ({cg.X:0.##}, {cg.Y:0.##}, {cg.Z:0.##}) — STABLE (margin +{margin:0.00} m inside support polygon)"
            : $"CG ({cg.X:0.##}, {cg.Y:0.##}, {cg.Z:0.##}) — WARNING: Unbalanced ({margin:0.00} m outside footprint!)";
        return new MechStabilityReport(cg, hull, stable, margin, summary);
    }

    private static List<Vec2> ComputeConvexHull2D(List<Vec2> pts)
    {
        if (pts.Count < 3) return pts;
        pts.Sort((a, b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y));
        var lower = new List<Vec2>();
        foreach (var p in pts)
        {
            while (lower.Count >= 2 && Cross2(lower[^2], lower[^1], p) <= 1e-9) lower.RemoveAt(lower.Count - 1);
            lower.Add(p);
        }
        var upper = new List<Vec2>();
        for (int i = pts.Count - 1; i >= 0; i--)
        {
            var p = pts[i];
            while (upper.Count >= 2 && Cross2(upper[^2], upper[^1], p) <= 1e-9) upper.RemoveAt(upper.Count - 1);
            upper.Add(p);
        }
        lower.RemoveAt(lower.Count - 1);
        upper.RemoveAt(upper.Count - 1);
        lower.AddRange(upper);
        return lower;
    }

    private static double ComputeSignedMarginToConvexHull(Vec2 p, List<Vec2> ccwHull)
    {
        if (ccwHull.Count < 3) return -1.0;
        double minSigned = double.MaxValue;
        for (int i = 0; i < ccwHull.Count; i++)
        {
            var a = ccwHull[i];
            var b = ccwHull[(i + 1) % ccwHull.Count];
            double edgeLen = System.Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
            if (edgeLen < 1e-9) continue;
            double signedDist = Cross2(a, b, p) / edgeLen;
            if (signedDist < minSigned) minSigned = signedDist;
        }
        return minSigned;
    }

    private static double Cross2(Vec2 o, Vec2 a, Vec2 b) =>
        (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);

    private static string Sanitize(string s, string fallback)
    {
        var chars = s.Trim().Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_').ToArray();
        string cleaned = new string(chars).Trim('_');
        return string.IsNullOrWhiteSpace(cleaned) ? fallback : cleaned;
    }
}
