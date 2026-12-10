using Tdcad.Core.Document;
using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;
using Tdcad.Core.Scene;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Per-frame articulation, ordnance &amp; propulsion state of a modernized Clan Sabutai Heavy OmniFighter.
/// </summary>
public sealed class SabutaiRigPose
{
    public Vec3 Position { get; set; }
    public Vec3 Velocity { get; set; }
    public double YawDeg { get; set; }
    public double PitchDeg { get; set; }
    public double RollDeg { get; set; }

    /// <summary>Semi-transparent bubble canopy hinge fraction: 0 = sealed closed (0 deg), 1 = open (-46 deg).</summary>
    public double CanopyOpen01 { get; set; }

    /// <summary>Ventral stabilizer fold fraction: 0 = flight deployed (±20 deg down), 1 = folded up (±102 deg stowed).</summary>
    public double VentralFinFold01 { get; set; }

    /// <summary>Tricycle landing gear extension fraction: 0 = retracted inside bays, 1 = extended level at Y = -1.90 m.</summary>
    public double GearDeploy01 { get; set; }

    public EngineExhaustMode ExhaustMode { get; set; } = EngineExhaustMode.AtmosphereHeatShimmer;
    public float Throttle01 { get; set; } = 0.45f;
    public float Afterburner01 { get; set; } = 0.0f;

    /// <summary>6 under-wing hardpoint ordnance stations: [0..2]=Left (AAM, Bomb, Bomb), [3..5]=Right (AAM, Bomb, Bomb).</summary>
    public bool[] OrdnanceMounted { get; } = [true, true, true, true, true, true];
}

/// <summary>
/// Articulated Film Studio asset loader &amp; draw-call emitter for the modernized Sabutai Heavy OmniFighter.
/// Drives the semi-transparent bubble canopy, folding ventral stabilizer fins, retractable tricycle gear,
/// 5 reusable energy weapons, and 6 detachable under-wing hardpoint munitions.
/// </summary>
public sealed class SabutaiFighterRig
{
    public const string AssetFuselage         = "sabutai_fuselage";
    public const string AssetCanopy           = "sabutai_canopy";
    public const string AssetWingLeft         = "sabutai_wing_L";
    public const string AssetWingRight        = "sabutai_wing_R";
    public const string AssetVentralFinLeft   = "sabutai_ventral_fin_L";
    public const string AssetVentralFinRight  = "sabutai_ventral_fin_R";
    public const string AssetNoseGear         = "sabutai_nose_gear";
    public const string AssetMainGear         = "sabutai_main_gear";
    public const string AssetErLargeLaser     = "weapon_erll";
    public const string AssetErPpc            = "weapon_erppc";
    public const string AssetMediumPulseLaser = "weapon_mpl";
    public const string AssetHeavyBomb        = "weapon_heavy_bomb";
    public const string AssetAaMissile        = "weapon_aa_missile";

    public const double GearGroundClearanceY = 1.90;

    public FilmAssetLibrary Assets { get; }

    public SabutaiFighterRig(string sabutaiModelDir, string weaponsDir, FilmAssetLibrary? existingLibrary = null)
    {
        Assets = existingLibrary ?? new FilmAssetLibrary(sabutaiModelDir);
        EnsureAssetsExist(sabutaiModelDir, weaponsDir);
        LoadAssets(sabutaiModelDir, weaponsDir);
    }

    private static void EnsureAssetsExist(string sabutaiDir, string weaponsDir)
    {
        if (!File.Exists(Path.Combine(sabutaiDir, SabutaiBuilder.FuselageSubmodelFileName)) ||
            !File.Exists(Path.Combine(weaponsDir, ClanWeaponBuilder.ErPpcFileName)))
        {
            SabutaiBuilder.BuildModernizedSabutai(sabutaiDir, weaponsDir);
        }
    }

    private void LoadAssets(string sabutaiDir, string weaponsDir)
    {
        if (Assets.Assets.ContainsKey(AssetFuselage))
            return;

        LoadSceneAsset(sabutaiDir, SabutaiBuilder.FuselageSubmodelFileName, AssetFuselage);
        LoadSceneAsset(sabutaiDir, SabutaiBuilder.CanopySubmodelFileName, AssetCanopy);
        LoadSceneAsset(sabutaiDir, SabutaiBuilder.WingLeftSubmodelFileName, AssetWingLeft);
        LoadSceneAsset(sabutaiDir, SabutaiBuilder.WingRightSubmodelFileName, AssetWingRight);
        LoadSceneAsset(sabutaiDir, SabutaiBuilder.VentralFinLeftFileName, AssetVentralFinLeft);
        LoadSceneAsset(sabutaiDir, SabutaiBuilder.VentralFinRightFileName, AssetVentralFinRight);
        LoadSceneAsset(sabutaiDir, SabutaiBuilder.NoseGearSubmodelFileName, AssetNoseGear);
        LoadSceneAsset(sabutaiDir, SabutaiBuilder.MainGearSubmodelFileName, AssetMainGear);

        LoadSceneAsset(weaponsDir, ClanWeaponBuilder.ErLargeLaserFileName, AssetErLargeLaser);
        LoadSceneAsset(weaponsDir, ClanWeaponBuilder.ErPpcFileName, AssetErPpc);
        LoadSceneAsset(weaponsDir, ClanWeaponBuilder.MediumPulseLaserFileName, AssetMediumPulseLaser);
        LoadSceneAsset(weaponsDir, ClanWeaponBuilder.HeavyBombFileName, AssetHeavyBomb);
        LoadSceneAsset(weaponsDir, ClanWeaponBuilder.AaMissileFileName, AssetAaMissile);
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

    public static Mat4 BuildWorldMatrix(SabutaiRigPose pose) =>
        Mat4.Translation(pose.Position) *
        Mat4.RotationY(pose.YawDeg) *
        Mat4.RotationX(pose.PitchDeg) *
        Mat4.RotationZ(pose.RollDeg);

    public static void EmitDrawCalls(SabutaiRigPose pose, List<MeshDrawCall> outCalls)
    {
        Mat4 shipM = BuildWorldMatrix(pose);

        float thrusterGlow = pose.ExhaustMode switch
        {
            EngineExhaustMode.AtmosphereAfterburner => 0.70f + 2.40f * pose.Afterburner01,
            EngineExhaustMode.SpaceParticles        => 0.90f + 1.85f * pose.Throttle01,
            _                                       => 0.25f + 0.55f * pose.Throttle01
        };
        var bodyOverrides = new Dictionary<string, MaterialGlowOverride>(StringComparer.OrdinalIgnoreCase)
        {
            ["sb_thruster_glow"] = new(thrusterGlow, pose.Afterburner01 * 1.4f, 0.30f, 0.85f, 1.00f, 0.35f)
        };

        outCalls.Add(new MeshDrawCall(AssetFuselage, shipM, bodyOverrides));
        outCalls.Add(new MeshDrawCall(AssetWingLeft, shipM));
        outCalls.Add(new MeshDrawCall(AssetWingRight, shipM));

        // Semi-transparent canopy (0 deg closed -> -46 deg open)
        double canopyDeg = -46.0 * System.Math.Clamp(pose.CanopyOpen01, 0.0, 1.0);
        outCalls.Add(new MeshDrawCall(AssetCanopy, shipM * Mat4.FromTRS(SabutaiBuilder.CanopyHingePos, new Vec3(canopyDeg, 0, 0), Vec3.One)));

        // Folding ventral stabilizer fins (±22 deg deployed -> ±96 deg folded up behind trailing wing)
        double finAbsDeg = 22.0 + (96.0 - 22.0) * System.Math.Clamp(pose.VentralFinFold01, 0.0, 1.0);
        outCalls.Add(new MeshDrawCall(AssetVentralFinLeft,  shipM * Mat4.FromTRS(SabutaiBuilder.VentralFinLeftPivot,  new Vec3(0, 0,  finAbsDeg), Vec3.One)));
        outCalls.Add(new MeshDrawCall(AssetVentralFinRight, shipM * Mat4.FromTRS(SabutaiBuilder.VentralFinRightPivot, new Vec3(0, 0, -finAbsDeg), Vec3.One)));

        // Retractable tricycle gear
        double gearRet = 1.0 - System.Math.Clamp(pose.GearDeploy01, 0.0, 1.0);
        outCalls.Add(new MeshDrawCall(AssetNoseGear, shipM * Mat4.FromTRS(SabutaiBuilder.NoseGearPivot,      new Vec3(92.0 * gearRet, 0, 0), Vec3.One)));
        outCalls.Add(new MeshDrawCall(AssetMainGear, shipM * Mat4.FromTRS(SabutaiBuilder.MainGearLeftPivot,  new Vec3(0, 0, -86.0 * gearRet), Vec3.One)));
        outCalls.Add(new MeshDrawCall(AssetMainGear, shipM * Mat4.FromTRS(SabutaiBuilder.MainGearRightPivot, new Vec3(0, 0,  86.0 * gearRet), Vec3.One)));

        // 5 Fixed Primary Energy Weapons (from models/Weapons/)
        outCalls.Add(new MeshDrawCall(AssetErLargeLaser,     shipM * Mat4.Translation(SabutaiBuilder.NoseErLargeLaserPos)));
        outCalls.Add(new MeshDrawCall(AssetErPpc,            shipM * Mat4.Translation(SabutaiBuilder.WingTipErPpcLeftPos)));
        outCalls.Add(new MeshDrawCall(AssetErPpc,            shipM * Mat4.Translation(SabutaiBuilder.WingTipErPpcRightPos)));
        outCalls.Add(new MeshDrawCall(AssetMediumPulseLaser, shipM * Mat4.Translation(SabutaiBuilder.WingTipMplLeftPos)));
        outCalls.Add(new MeshDrawCall(AssetMediumPulseLaser, shipM * Mat4.Translation(SabutaiBuilder.WingTipMplRightPos)));

        // 6 Detachable Hardpoint Munitions
        for (int i = 0; i < SabutaiBuilder.HardpointOrdnanceMounts.Length; i++)
        {
            if (i < pose.OrdnanceMounted.Length && !pose.OrdnanceMounted[i])
                continue;
            var (wpFile, wpPos) = SabutaiBuilder.HardpointOrdnanceMounts[i];
            string asset = wpFile.Equals(ClanWeaponBuilder.AaMissileFileName, StringComparison.OrdinalIgnoreCase)
                ? AssetAaMissile
                : AssetHeavyBomb;
            outCalls.Add(new MeshDrawCall(asset, shipM * Mat4.Translation(wpPos)));
        }
    }
}
