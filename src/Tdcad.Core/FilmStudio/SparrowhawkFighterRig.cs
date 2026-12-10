using Tdcad.Core.Document;
using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;
using Tdcad.Core.Scene;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Per-frame articulation, ordnance &amp; propulsion state of a modernized **SPR-H5 Sparrowhawk Interceptor**.
/// </summary>
public sealed class SparrowhawkRigPose
{
    public Vec3 Position { get; set; }
    public Vec3 Velocity { get; set; }
    public double YawDeg { get; set; }
    public double PitchDeg { get; set; }
    public double RollDeg { get; set; }

    /// <summary>Section 2 framed bubble canopy hinge fraction: 0 = sealed (0 deg), 1 = open (-46 deg).</summary>
    public double CanopyOpen01 { get; set; }

    /// <summary>Twin boom 5-wheel inline sled gear deployment fraction: 0 = stowed inside closed bays, 1 = extended level at Y = -2.02 m.</summary>
    public double SledGearDeploy01 { get; set; }

    public EngineExhaustMode ExhaustMode { get; set; } = EngineExhaustMode.AtmosphereHeatShimmer;
    public float Throttle01 { get; set; } = 0.45f;
    public float Afterburner01 { get; set; } = 0.0f;

    /// <summary>4 under-wing Piranha Hound air-to-air missile stations ([0..1]=Left, [2..3]=Right).</summary>
    public bool[] HoundMounted { get; } = [true, true, true, true];
}

/// <summary>
/// Articulated Film Studio asset loader &amp; draw-call emitter for the modernized SPR-H5 Sparrowhawk Interceptor.
/// Drives the hinged middle canopy section, twin 5-wheel inline sled landing gear &amp; hinged ventral bay doors,
/// twin reusable nose heavy lasers, twin embedded wing medium lasers, and 4 detachable Piranha Hound missiles.
/// </summary>
public sealed class SparrowhawkFighterRig
{
    public const string AssetFuselage        = "sparrowhawk_fuselage";
    public const string AssetCanopy          = "sparrowhawk_canopy";
    public const string AssetWingLeft        = "sparrowhawk_wing_L";
    public const string AssetWingRight       = "sparrowhawk_wing_R";
    public const string AssetSledGear        = "sparrowhawk_sled_gear";
    public const string AssetBayDoor         = "sparrowhawk_bay_door";
    public const string AssetHeavyNoseLaser  = "weapon_is_nose_laser";
    public const string AssetWingMediumLaser = "weapon_is_wing_laser";
    public const string AssetPiranhaHound    = "piranha_hound_missile";

    public const double SledGroundClearanceY = 2.02;

    public FilmAssetLibrary Assets { get; }

    public SparrowhawkFighterRig(
        string sparrowhawkModelDir,
        string weaponsDir,
        string? piranhaModelDir = null,
        FilmAssetLibrary? existingLibrary = null)
    {
        Assets = existingLibrary ?? new FilmAssetLibrary(sparrowhawkModelDir);
        string resolvedPiranhaDir = piranhaModelDir
            ?? Path.GetFullPath(Path.Combine(sparrowhawkModelDir, "..", "F-16 Piranha Superiority Fighter"));

        EnsureAssetsExist(sparrowhawkModelDir, weaponsDir, resolvedPiranhaDir);
        LoadAssets(sparrowhawkModelDir, weaponsDir, resolvedPiranhaDir);
    }

    private static void EnsureAssetsExist(string sparrowhawkDir, string weaponsDir, string piranhaDir)
    {
        if (!File.Exists(Path.Combine(sparrowhawkDir, SparrowhawkBuilder.FuselageSubmodelFileName)) ||
            !File.Exists(Path.Combine(weaponsDir, InnerSphereWeaponBuilder.HeavyNoseLaserFileName)))
        {
            string houndCandidate = Path.Combine(piranhaDir, SparrowhawkBuilder.PiranhaHoundFileName);
            string houndRel = Path.GetRelativePath(Path.GetFullPath(sparrowhawkDir), Path.GetFullPath(houndCandidate)).Replace('\\', '/');
            SparrowhawkBuilder.BuildModernizedSparrowhawk(sparrowhawkDir, weaponsDir, houndRel);
        }
    }

    private void LoadAssets(string sparrowhawkDir, string weaponsDir, string piranhaDir)
    {
        if (Assets.Assets.ContainsKey(AssetFuselage))
            return;

        LoadSceneAsset(sparrowhawkDir, SparrowhawkBuilder.FuselageSubmodelFileName, AssetFuselage);
        LoadSceneAsset(sparrowhawkDir, SparrowhawkBuilder.CanopySubmodelFileName, AssetCanopy);
        LoadSceneAsset(sparrowhawkDir, SparrowhawkBuilder.WingLeftSubmodelFileName, AssetWingLeft);
        LoadSceneAsset(sparrowhawkDir, SparrowhawkBuilder.WingRightSubmodelFileName, AssetWingRight);
        LoadSceneAsset(sparrowhawkDir, SparrowhawkBuilder.SledGearSubmodelFileName, AssetSledGear);
        LoadSceneAsset(sparrowhawkDir, SparrowhawkBuilder.BayDoorSubmodelFileName, AssetBayDoor);

        LoadSceneAsset(weaponsDir, InnerSphereWeaponBuilder.HeavyNoseLaserFileName, AssetHeavyNoseLaser);
        LoadSceneAsset(weaponsDir, InnerSphereWeaponBuilder.WingMediumLaserFileName, AssetWingMediumLaser);

        string houndFull = Path.Combine(piranhaDir, SparrowhawkBuilder.PiranhaHoundFileName);
        if (File.Exists(houndFull))
            LoadSceneAsset(piranhaDir, SparrowhawkBuilder.PiranhaHoundFileName, AssetPiranhaHound);
    }

    private void LoadSceneAsset(string dir, string fileName, string assetId)
    {
        string full = Path.Combine(dir, fileName);
        var doc = TdcadParser.Parse(File.ReadAllText(full), full);
        var built = SceneBuilder.Build(doc);
        foreach (var mat in built.Materials.Values)
        {
            if (!string.IsNullOrWhiteSpace(mat.TexturePath) && !Path.IsPathRooted(mat.TexturePath))
                mat.TexturePath = Path.GetFullPath(Path.Combine(dir, mat.TexturePath.Replace('/', Path.DirectorySeparatorChar)));
        }
        Assets.Assets[assetId] = built;
    }

    public static Mat4 BuildWorldMatrix(SparrowhawkRigPose pose) =>
        Mat4.Translation(pose.Position) *
        Mat4.RotationY(pose.YawDeg) *
        Mat4.RotationX(pose.PitchDeg) *
        Mat4.RotationZ(pose.RollDeg);

    public static void EmitDrawCalls(SparrowhawkRigPose pose, List<MeshDrawCall> outCalls)
    {
        Mat4 shipM = BuildWorldMatrix(pose);

        float thrusterGlow = pose.ExhaustMode switch
        {
            EngineExhaustMode.AtmosphereAfterburner => 0.72f + 2.45f * pose.Afterburner01,
            EngineExhaustMode.SpaceParticles        => 0.90f + 1.90f * pose.Throttle01,
            _                                       => 0.25f + 0.55f * pose.Throttle01
        };
        var bodyOverrides = new Dictionary<string, MaterialGlowOverride>(StringComparer.OrdinalIgnoreCase)
        {
            ["sp_thruster_glow"] = new(thrusterGlow, pose.Afterburner01 * 1.4f, 0.30f, 0.85f, 1.00f, 0.35f)
        };

        outCalls.Add(new MeshDrawCall(AssetFuselage, shipM, bodyOverrides));
        outCalls.Add(new MeshDrawCall(AssetWingLeft, shipM));
        outCalls.Add(new MeshDrawCall(AssetWingRight, shipM));

        // Section 2 articulated middle canopy (0 deg closed -> -46 deg open)
        double canopyDeg = -46.0 * System.Math.Clamp(pose.CanopyOpen01, 0.0, 1.0);
        outCalls.Add(new MeshDrawCall(AssetCanopy, shipM * Mat4.FromTRS(SparrowhawkBuilder.CanopyHingePos, new Vec3(canopyDeg, 0, 0), Vec3.One)));

        // Ventral sled bay doors & telescoping 5-wheel inline tandem sleds inside both booms
        double deploy = System.Math.Clamp(pose.SledGearDeploy01, 0.0, 1.0);
        double doorDeg = 84.0 * System.Math.Min(1.0, deploy * 2.0); // Doors open completely in first 50% of gear cycle
        double hx = SparrowhawkBuilder.BayDoorHalfOffsetX;
        double hy = SparrowhawkBuilder.BayDoorMountY;
        foreach (double sx in new[] { SparrowhawkBuilder.BoomCenterX, -SparrowhawkBuilder.BoomCenterX })
        {
            outCalls.Add(new MeshDrawCall(AssetBayDoor, shipM * Mat4.FromTRS(new Vec3(sx - hx, hy, 0), new Vec3(0,   0, -doorDeg), Vec3.One)));
            outCalls.Add(new MeshDrawCall(AssetBayDoor, shipM * Mat4.FromTRS(new Vec3(sx + hx, hy, 0), new Vec3(0, 180,  doorDeg), Vec3.One)));
        }

        if (deploy > 0.03)
        {
            double sledRetractLiftY = (1.0 - deploy) * 0.90;
            outCalls.Add(new MeshDrawCall(AssetSledGear, shipM * Mat4.Translation(SparrowhawkBuilder.SledGearLeftPos  + new Vec3(0, sledRetractLiftY, 0))));
            outCalls.Add(new MeshDrawCall(AssetSledGear, shipM * Mat4.Translation(SparrowhawkBuilder.SledGearRightPos + new Vec3(0, sledRetractLiftY, 0))));
        }

        // Reusable primary & secondary Inner Sphere lasers (models/Weapons/)
        outCalls.Add(new MeshDrawCall(AssetHeavyNoseLaser,  shipM * Mat4.Translation(SparrowhawkBuilder.NoseLaserLeftPos)));
        outCalls.Add(new MeshDrawCall(AssetHeavyNoseLaser,  shipM * Mat4.Translation(SparrowhawkBuilder.NoseLaserRightPos)));
        outCalls.Add(new MeshDrawCall(AssetWingMediumLaser, shipM * Mat4.Translation(SparrowhawkBuilder.WingLaserLeftPos)));
        outCalls.Add(new MeshDrawCall(AssetWingMediumLaser, shipM * Mat4.Translation(SparrowhawkBuilder.WingLaserRightPos)));

        // 4 detachable under-wing Piranha Hound air-to-air interceptor missiles
        for (int i = 0; i < SparrowhawkBuilder.HoundMissileMounts.Length; i++)
        {
            if (i < pose.HoundMounted.Length && !pose.HoundMounted[i])
                continue;
            outCalls.Add(new MeshDrawCall(AssetPiranhaHound, shipM * Mat4.Translation(SparrowhawkBuilder.HoundMissileMounts[i])));
        }
    }
}
