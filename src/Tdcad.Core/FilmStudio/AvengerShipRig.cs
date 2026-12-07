using Tdcad.Core.Document;
using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;
using Tdcad.Core.Scene;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Articulated animation state of a single Avenger Class Battlecruiser actor in Film Studio.
/// Multiple instances can exist simultaneously in future fleet-battle scenarios!
/// </summary>
public sealed class AvengerActorState
{
    public string ActorId { get; init; } = "avenger_1";
    public Mat4 WorldTransform { get; set; } = Mat4.Identity;
    public Vec3 WorldPosition { get; set; } = Vec3.Zero;
    public Vec3 WorldVelocity { get; set; } = Vec3.Zero;
    public Vec3 WorldForward { get; set; } = Vec3.UnitZ;
    public Vec3 WorldUp { get; set; } = Vec3.UnitY;
    public Vec3 WorldRight { get; set; } = Vec3.UnitX;

    // Propulsion telemetry (drives blue engine glow intensity, pulse rate, particle rate & velocity)
    public float EngineThrottle01 { get; set; } = 0.45f;
    public float EngineAccel01 { get; set; } = 0.2f;
    public float EnginePulsePhase { get; set; }

    // 3 Articulated Hellguns: [0] Dorsal, [1] Ventral Bow, [2] Ventral Stern
    public double[] HellgunYawDeg { get; } = [0.0, 0.0, 180.0];
    public double[] HellgunPitchDeg { get; } = [-10.0, -6.0, -8.0];
    public float[] HellgunChargeGlow01 { get; } = [0.15f, 0.15f, 0.15f];
    public float[] HellgunRecoilMeters { get; } = [0f, 0f, 0f];

    // 18 Articulated PD turrets (9 Port [0..8], 9 Starboard [9..17])
    public double[] PdYawDeg { get; } = new double[18];
    public double[] PdPitchDeg { get; } = new double[18];

    // 5 Dorsal VLS bays + 2 Lateral Salvo bays door open fraction (0=closed, 1=open)
    public double[] DorsalVlsDoorOpen01 { get; } = new double[5];
    public double[] LateralSalvoDoorOpen01 { get; } = new double[2];

    // Stowed missile visibility flags: 40 dorsal (5*8) + 20 lateral (2*10) = 60
    public bool[] MissileStillStowed { get; } = Enumerable.Repeat(true, 60).ToArray();

    // Spinal Mass Accelerator Cannon (stern-to-bow nose barrel!)
    public float SpinalMacCharge01 { get; set; }
    public float SpinalMacFirePulse01 { get; set; }
    public float SpinalMacRecoilMeters { get; set; }

    public AvengerActorState()
    {
        for (int i = 0; i < 9; i++)
        {
            PdYawDeg[i] = 90.0;
            PdPitchDeg[i] = -6.0;
            PdYawDeg[i + 9] = -90.0;
            PdPitchDeg[i + 9] = -6.0;
        }
    }
}

/// <summary>
/// Free-flying missile instance launched from any ship bay.
/// </summary>
public sealed class ActiveMissileState
{
    public int Id { get; init; }
    public Vec3 Position { get; set; }
    public Vec3 Velocity { get; set; }
    public Vec3 TargetPoint { get; set; }
    public double AgeSeconds { get; set; }
    public double MaxLifetimeSeconds { get; init; } = 6.5;
    public float Thrust01 { get; set; } = 1.0f;
    public bool Alive => AgeSeconds < MaxLifetimeSeconds;

    public Mat4 BuildModelMatrix()
    {
        // Avenger_Missile_Modernized.tdcad points along +Y!
        Vec3 up = Velocity.LengthSquared > 1e-6 ? Velocity.Normalized() : Vec3.UnitY;
        Vec3 refAxis = System.Math.Abs(up.Y) < 0.9 ? Vec3.UnitY : Vec3.UnitZ;
        Vec3 right = Vec3.Cross(refAxis, up).Normalized();
        Vec3 fwd = Vec3.Cross(right, up).Normalized();
        return Mat4.FromBasis(Position, right, up, fwd);
    }
}

/// <summary>
/// Per-section structural damage, power-down, and detachment state for an Avenger actor.
/// Enables Power Loss, Hull Breaches, Engine Shear-Off, Bridge Decapitation, Magazine Cook-Off,
/// Keel Snap-In-Half, and Full Reactor Breach with real separable 3D rigid assemblies.
/// </summary>
public sealed class AvengerDamageState
{
    public float PowerLevel01 { get; set; } = 1.0f;            // 1 = nominal, 0 = dead dark blackout (textures darken!)
    public float HullCharred01 { get; set; } = 0.0f;           // 0 = clean armor, 1 = blackened scorched wreck
    public float InternalOverload01 { get; set; } = 0.0f;      // 0..1 reactor breach orange-white core overpressure glow
    public bool HullSnappedInHalf { get; set; }
    public bool ShipShattered { get; set; }                    // True after full reactor detonation (hides intact halves if shattered)

    // Independent world transforms for forward (Z >= SplitZ) & aft (Z < SplitZ) hull halves when snapped!
    public Mat4 ForwardHalfTransform { get; set; } = Mat4.Identity;
    public Mat4 AftHalfTransform { get; set; } = Mat4.Identity;

    // Separable Command Bridge Citadel
    public bool BridgeDetached { get; set; }
    public bool BridgeVisible { get; set; } = true;
    public Mat4 BridgeDetachedTransform { get; set; } = Mat4.Identity;
    public float BridgePower01 { get; set; } = 1.0f;

    // Separable Aft Engine Core + 6 individual Industrial Fusion Nacelles!
    public bool EngineCoreDetached { get; set; }
    public Mat4 EngineCoreDetachedTransform { get; set; } = Mat4.Identity;
    public bool[] NacelleDetached { get; } = new bool[6];
    public bool[] NacelleVisible { get; } = [true, true, true, true, true, true];
    public float[] NacelleGlow01 { get; } = [1f, 1f, 1f, 1f, 1f, 1f];
    public Mat4[] NacelleDetachedTransform { get; } = [Mat4.Identity, Mat4.Identity, Mat4.Identity, Mat4.Identity, Mat4.Identity, Mat4.Identity];

    // Separable Hellgun turrets (3x) & blown-off dorsal VLS doors (5x)
    public bool[] HellgunDetached { get; } = new bool[3];
    public Mat4[] HellgunDetachedTransform { get; } = [Mat4.Identity, Mat4.Identity, Mat4.Identity];
    public bool[] DorsalVlsDoorBlownOff { get; } = new bool[5];
    public bool[] LateralSalvoDoorBlownOff { get; } = new bool[2];
}

/// <summary>
/// Hardpoint geometry & modular mesh loader for the modernized Avenger Class Battlecruiser.
/// Loads all static, articulated, and fracture-separable sub-assemblies ONCE so hundreds of frames render smoothly.
/// </summary>
public static class AvengerShipRig
{
    public const string AssetStaticHull      = "avenger_static_hull";
    public const string AssetHullFwdHalf     = "avenger_hull_fwd_half";
    public const string AssetHullAftHalf     = "avenger_hull_aft_half";
    public const string AssetBridgeCitadel   = "avenger_bridge_citadel";
    public const string AssetEngineCore      = "avenger_engine_core";
    public const string AssetEngineNacelle   = "avenger_engine_nacelle";
    public const string AssetDebrisArmorSlab = "avenger_debris_armor_slab";
    public const string AssetDebrisGirder    = "avenger_debris_girder";
    public const string AssetHellgunTurret   = "avenger_hellgun_turret";
    public const string AssetHellgunBarrels  = "avenger_hellgun_barrels";
    public const string AssetMissile         = "avenger_missile";
    public const string AssetPdTurretHead    = "avenger_pd_turret_head";
    public const string AssetPdBarrels       = "avenger_pd_barrels";
    public const string AssetVlsDoorPort     = "avenger_vls_door_port";
    public const string AssetVlsDoorStbd     = "avenger_vls_door_starboard";
    public const string AssetSalvoDoorUpper  = "avenger_salvo_door_upper";
    public const string AssetSalvoDoorLower  = "avenger_salvo_door_lower";

    // Midship fracture plane (Z = +3.5m in ship-local space — clean waist between Dorsal Hellgun #1 and aft spine!)
    public const double KeelSnapSplitZ = 3.5;

    // 6 Individual Engine Nacelle mount centers in Avenger ship-local space!
    public static readonly Vec3[] EngineNacelleShipPositions =
    [
        new(-9.0, -2.1, -53.0),
        new(-3.0, -2.1, -53.0),
        new( 3.0, -2.1, -53.0),
        new( 9.0, -2.1, -53.0),
        new(-3.0,  5.1, -53.0),
        new( 3.0,  5.1, -53.0)
    ];

    // Battle-damage "sticker" decal texture relative paths
    public const string DecalScorchBlast = "textures/damage_scorch_blast.png";
    public const string DecalArmorBreach = "textures/damage_armor_breach.png";
    public const string DecalSlashedBurn = "textures/damage_slashed_burn.png";

    // Upper/Lower hull mount offset inside Avenger_Modernized.tdcad
    public static readonly Vec3 HullMountOffset = new(0.0, -5.5, 9.1);
    public static readonly Vec3 EngineMountOffset = AvengerEngineBuilder.DefaultMountPositionInAvenger; // (0, 0, -53)

    // 6 Fusion Engine nozzle exit centers in Avenger ship-local space (pointing aft -Z!)
    public static readonly Vec3[] EngineNozzleExits =
    [
        new(-9.0, -2.1, -65.15),
        new(-3.0, -2.1, -65.15),
        new( 3.0, -2.1, -65.15),
        new( 9.0, -2.1, -65.15),
        new(-3.0,  5.1, -65.15),
        new( 3.0,  5.1, -65.15)
    ];

    // Spinal Mass Accelerator Cannon stern-to-bow axis in ship-local space!
    public static readonly Vec3 SpinalMacSternOrigin = new(0.0, -4.05, -52.0);
    public static readonly Vec3 SpinalMacMuzzleTip   = new(0.0, -4.05,  68.55); // HullTop (0, 1.45, 59.45) + (0, -5.5, 9.1)

    // 3 Authentic Hellgun battery mounts: (BasePos, PivotPos, RollDeg)
    public static readonly (string Name, Vec3 BasePos, Vec3 PivotPos, double RollDeg)[] HellgunMounts =
    [
        ("Dorsal #1",        AvengerHellgunBuilder.DorsalMountBase,       AvengerHellgunBuilder.DorsalMountBase       + new Vec3(0,  AvengerHellgunBuilder.TrunnionPivotHeight, 0),   0.0),
        ("Ventral Bow #2",   AvengerHellgunBuilder.VentralBowMountBase,   AvengerHellgunBuilder.VentralBowMountBase   + new Vec3(0, -AvengerHellgunBuilder.TrunnionPivotHeight, 0), 180.0),
        ("Ventral Stern #3", AvengerHellgunBuilder.VentralSternMountBase, AvengerHellgunBuilder.VentralSternMountBase + new Vec3(0, -AvengerHellgunBuilder.TrunnionPivotHeight, 0), 180.0)
    ];

    // Dual railgun barrel muzzle coordinates in Avenger_Hellgun_Barrels.tdcad local space
    public static readonly Vec3 HellgunLocalMuzzleLeft  = new(-3.15, 0.0, 10.65);
    public static readonly Vec3 HellgunLocalMuzzleRight = new( 3.15, 0.0, 10.65);
    public static readonly Vec3 HellgunLocalBreechLeft  = new(-3.15, 0.0,  1.20);
    public static readonly Vec3 HellgunLocalBreechRight = new( 3.15, 0.0,  1.20);

    // 5 Dorsal VLS bay centers in HullTop local space (add HullMountOffset for ship-local!)
    public static readonly Vec3[] DorsalVlsLocalPositions =
    [
        new(0.0, 14.32,  24.0),
        new(0.0, 12.62,   0.0),
        new(0.0, 12.62,  -8.0),
        new(0.0, 14.22, -28.0),
        new(0.0, 14.22, -50.2)
    ];

    // 2 Lateral Salvo bay centers in HullTop local space (side: +1 Port, -1 Starboard)
    public static readonly (double Side, Vec3 LocalPos)[] LateralSalvoMounts =
    [
        ( 1.0, new( 6.02, 4.2, -6.0)),
        (-1.0, new(-6.02, 4.2, -6.0))
    ];

    // 18 PD turret pivots in ship-local space (first 9 Port +X, next 9 Starboard -X)
    public static readonly (bool IsPort, Vec3 ShipLocalPivot)[] PdMounts = BuildPdMounts();

    // Local muzzle positions inside #avenger_pd_barrels
    public static readonly Vec3 PdLocalMuzzleUpper = new(0.0,  0.22, 2.35);
    public static readonly Vec3 PdLocalMuzzleLower = new(0.0, -0.22, 2.35);

    private static (bool IsPort, Vec3 ShipLocalPivot)[] BuildPdMounts()
    {
        (double X, double Y, double Z)[] pairs =
        [
            (10.0, 5.2, -43.0),
            (10.0, 5.2, -33.0),
            (10.0, 5.2, -23.0),
            ( 6.0, 4.0,   7.0),
            ( 6.0, 4.0,  17.0),
            ( 6.0, 4.0,  27.0),
            ( 6.0, 4.0,  37.0),
            ( 6.0, 8.8,  19.0),
            ( 6.0, 8.8,  29.0)
        ];

        var list = new (bool, Vec3)[18];
        for (int i = 0; i < 9; i++)
        {
            var (px, py, pz) = pairs[i];
            list[i]     = (true,  new Vec3( px + 1.12, py, pz) + HullMountOffset);
            list[i + 9] = (false, new Vec3(-px - 1.12, py, pz) + HullMountOffset);
        }
        return list;
    }

    /// <summary>
    /// Ensures modernized Avenger sub-models exist on disk and loads all static + articulated meshes
    /// into the FilmAssetLibrary once.
    /// </summary>
    public static void LoadAssets(FilmAssetLibrary library)
    {
        string dir = library.BaseDirectory;
        EnsureModernizedSubmodelsExist(dir);

        // 1. Load modular external Hellgun & Missile sub-models directly
        library.Assets[AssetHellgunTurret]  = ParseAndBuild(Path.Combine(dir, AvengerHellgunBuilder.TurretFileName));
        library.Assets[AssetHellgunBarrels] = ParseAndBuild(Path.Combine(dir, AvengerHellgunBuilder.BarrelsFileName));
        library.Assets[AssetMissile]        = ParseAndBuild(Path.Combine(dir, AvengerMissileBuilder.MissileSubmodelFileName));

        // 2. Parse HullTop once so we can separate static armor from animated doors/PD/missiles!
        string hullTopPath = Path.Combine(dir, AvengerHullTopBuilder.HullTopSubmodelFileName);
        var hullTopDoc = TdcadParser.Parse(File.ReadAllText(hullTopPath), hullTopPath);

        string[] dynamicSubmodels =
        [
            "avenger_pd_turret_head",
            "avenger_pd_barrels",
            "avenger_vls_door_port",
            "avenger_vls_door_starboard",
            "avenger_salvo_door_upper",
            "avenger_salvo_door_lower"
        ];

        var submodelAssetMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["avenger_pd_turret_head"]     = AssetPdTurretHead,
            ["avenger_pd_barrels"]         = AssetPdBarrels,
            ["avenger_vls_door_port"]      = AssetVlsDoorPort,
            ["avenger_vls_door_starboard"] = AssetVlsDoorStbd,
            ["avenger_salvo_door_upper"]   = AssetSalvoDoorUpper,
            ["avenger_salvo_door_lower"]   = AssetSalvoDoorLower
        };

        foreach (string smName in dynamicSubmodels)
        {
            if (hullTopDoc.Submodels.ContainsKey(smName))
                library.Assets[submodelAssetMap[smName]] = BuildIsolatedSubmodel(hullTopDoc, smName);
        }

        // 3. Build unified static Avenger hull mesh AND separable fracture-ready assemblies!
        var bridgeScene = ParseAndBuild(Path.Combine(dir, AvengerBridgeBuilder.BridgeSubmodelFileName));
        var engineDocPath = Path.Combine(dir, AvengerEngineBuilder.EngineSubmodelFileName);
        var engineDoc = TdcadParser.Parse(File.ReadAllText(engineDocPath), engineDocPath);
        var engineFullScene = SceneBuilder.Build(engineDoc);
        var engineCoreScene = SceneBuilder.Build(CreateFilteredDocument(engineDoc, ["#avenger_industrial_nacelle"]));
        var singleNacelleScene = BuildIsolatedSubmodel(engineDoc, "avenger_industrial_nacelle", "avenger_engines");
        var hullBottomScene = ParseAndBuild(Path.Combine(dir, AvengerHullBottomBuilder.HullBottomSubmodelFileName));
        var hgBase = ParseAndBuild(Path.Combine(dir, AvengerHellgunBuilder.BaseFileName));
        var staticTopDoc = CreateFilteredHullTopDocument(hullTopDoc, dynamicSubmodels);
        var staticTopScene = SceneBuilder.Build(staticTopDoc);

        var staticHull = new BuiltScene();
        MergeBuiltScene(staticHull, bridgeScene, Mat4.Translation(AvengerBridgeBuilder.DefaultMountPositionInAvenger));
        MergeBuiltScene(staticHull, engineFullScene, Mat4.Translation(AvengerEngineBuilder.DefaultMountPositionInAvenger));
        MergeBuiltScene(staticHull, hullBottomScene, Mat4.Translation(AvengerHullBottomBuilder.DefaultMountPositionInAvenger));
        foreach (var (_, basePos, _, rollDeg) in HellgunMounts)
            MergeBuiltScene(staticHull, hgBase, Mat4.FromTRS(basePos, new Vec3(0, 0, rollDeg), Vec3.One));
        MergeBuiltScene(staticHull, staticTopScene, Mat4.Translation(HullMountOffset));
        library.Assets[AssetStaticHull] = staticHull;

        // 4. Separable Bridge, Engine Core, and Single Engine Nacelle assets!
        library.Assets[AssetBridgeCitadel] = bridgeScene;
        library.Assets[AssetEngineCore]    = engineCoreScene;
        library.Assets[AssetEngineNacelle] = singleNacelleScene;

        // 5. Separable Forward & Aft Hull Halves (exact plane-clipped at KeelSnapSplitZ + molten interior bulkhead caps!)
        var coreHullOnly = new BuiltScene();
        MergeBuiltScene(coreHullOnly, hullBottomScene, Mat4.Translation(AvengerHullBottomBuilder.DefaultMountPositionInAvenger));
        MergeBuiltScene(coreHullOnly, staticTopScene, Mat4.Translation(HullMountOffset));
        foreach (var (_, basePos, _, rollDeg) in HellgunMounts)
            MergeBuiltScene(coreHullOnly, hgBase, Mat4.FromTRS(basePos, new Vec3(0, 0, rollDeg), Vec3.One));

        SplitSceneAlongZ(coreHullOnly, KeelSnapSplitZ, out var fwdHalf, out var aftHalf);
        AddFractureBulkheadCap(fwdHalf, KeelSnapSplitZ, faceAft: true);
        AddFractureBulkheadCap(aftHalf, KeelSnapSplitZ, faceAft: false);
        library.Assets[AssetHullFwdHalf] = fwdHalf;
        library.Assets[AssetHullAftHalf] = aftHalf;

        // 6. Procedural 3D Torn Armor Slab & Twisted Girder Debris chunks for breaches, keel snaps & reactor breach!
        library.Assets[AssetDebrisArmorSlab] = BuildDebrisArmorSlabScene();
        library.Assets[AssetDebrisGirder]    = BuildDebrisGirderScene();
    }

    /// <summary>
    /// Emits all separable rigid &amp; articulated MeshDrawCalls for a damage/destruction-capable Avenger actor.
    /// Supports real power-loss darkening, detachable nacelles, bridge decapitation, keel snap-in-half, and full breakup!
    /// </summary>
    public static void EmitFracturableActorDrawCalls(
        AvengerActorState actor, AvengerDamageState dmg, List<MeshDrawCall> outCalls)
    {
        Mat4 fwdM = dmg.HullSnappedInHalf ? dmg.ForwardHalfTransform : actor.WorldTransform;
        Mat4 aftM = dmg.HullSnappedInHalf ? dmg.AftHalfTransform     : actor.WorldTransform;

        float pwr = System.Math.Clamp(dmg.PowerLevel01, 0f, 1f);
        float albedoHull = 1.0f - dmg.HullCharred01 * 0.48f - (1.0f - pwr) * 0.24f;
        float ovl = System.Math.Clamp(dmg.InternalOverload01, 0f, 1f);

        // Materials whose underlying lit textures MUST go dark during Power Loss!
        var powerMatOverrides = BuildPowerAndOverloadOverrides(actor, pwr, ovl, dmg.HullSnappedInHalf);

        // 1. Forward & Aft Hull Halves (hidden only if shattered into pure cloud, though reactor breach keeps tumbling halves too!)
        if (!dmg.ShipShattered)
        {
            outCalls.Add(new MeshDrawCall(AssetHullFwdHalf, fwdM, powerMatOverrides, GlobalEmissiveScale: pwr + ovl * 2.5f, GlobalAlbedoScale: albedoHull));
            outCalls.Add(new MeshDrawCall(AssetHullAftHalf, aftM, powerMatOverrides, GlobalEmissiveScale: pwr + ovl * 2.5f, GlobalAlbedoScale: albedoHull));
        }

        // 2. Separable Command Bridge Citadel
        if (dmg.BridgeVisible)
        {
            float bPwr = System.Math.Clamp(dmg.BridgePower01 * pwr, 0f, 1f);
            Mat4 brM = dmg.BridgeDetached
                ? dmg.BridgeDetachedTransform
                : aftM * Mat4.Translation(AvengerBridgeBuilder.DefaultMountPositionInAvenger);
            var brOverrides = BuildPowerAndOverloadOverrides(actor, bPwr, ovl, dmg.HullSnappedInHalf);
            outCalls.Add(new MeshDrawCall(AssetBridgeCitadel, brM, brOverrides, GlobalEmissiveScale: bPwr + ovl * 2.0f, GlobalAlbedoScale: 1.0f - dmg.HullCharred01 * 0.45f - (1f - bPwr) * 0.25f));
        }

        // 3. Separable Aft Engine Core + 6 Individual Industrial Fusion Nacelles!
        Mat4 engCoreM = dmg.EngineCoreDetached
            ? dmg.EngineCoreDetachedTransform
            : aftM * Mat4.Translation(AvengerEngineBuilder.DefaultMountPositionInAvenger);
        outCalls.Add(new MeshDrawCall(AssetEngineCore, engCoreM, powerMatOverrides, GlobalEmissiveScale: pwr + ovl * 2.2f, GlobalAlbedoScale: albedoHull));

        float pulseWave = 0.5f + 0.5f * MathF.Sin(actor.EnginePulsePhase);
        for (int n = 0; n < 6; n++)
        {
            if (!dmg.NacelleVisible[n]) continue;
            Mat4 nacM = dmg.NacelleDetached[n]
                ? dmg.NacelleDetachedTransform[n]
                : aftM * Mat4.Translation(EngineNacelleShipPositions[n]);

            float nGlow = System.Math.Clamp(dmg.NacelleGlow01[n] * pwr, 0f, 1.5f);
            float engInt = nGlow * (0.75f + actor.EngineThrottle01 * 0.9f + actor.EngineAccel01 * (1.8f + 1.35f * pulseWave));
            var nacOverrides = new Dictionary<string, MaterialGlowOverride>(StringComparer.OrdinalIgnoreCase)
            {
                ["eng_plasma_tex"]  = new(engInt, nGlow * actor.EngineAccel01 * 2.0f + ovl * 4.5f, ovl > 0.2f ? 1.0f : 0.08f, ovl > 0.2f ? 0.55f : 0.44f, ovl > 0.2f ? 0.15f : 1.00f, 0.92f, AlbedoScale: 0.14f + 0.86f * System.Math.Min(1f, nGlow)),
                ["eng_plasma_core"] = new(engInt * 1.15f, nGlow * actor.EngineAccel01 * 2.6f + ovl * 5.0f, ovl > 0.2f ? 1.0f : 0.12f, ovl > 0.2f ? 0.65f : 0.54f, ovl > 0.2f ? 0.18f : 1.00f, 0.95f, AlbedoScale: 0.12f + 0.88f * System.Math.Min(1f, nGlow)),
                ["eng_bus_cyan"]    = new(nGlow * (0.8f + actor.EngineAccel01 * 1.6f), nGlow * actor.EngineAccel01 * 0.9f, 0.08f, 0.48f, 1.00f, 0.90f, AlbedoScale: 0.15f + 0.85f * System.Math.Min(1f, nGlow))
            };
            outCalls.Add(new MeshDrawCall(AssetEngineNacelle, nacM, nacOverrides, GlobalEmissiveScale: System.Math.Max(nGlow, ovl * 2.0f), GlobalAlbedoScale: albedoHull));
        }

        // 4. All 3 Articulated Hellguns (locked to Forward Half or Aft Half, or detached tumbling!)
        for (int i = 0; i < 3; i++)
        {
            var (_, _, pivotPos, rollDeg) = HellgunMounts[i];
            Mat4 hostM = pivotPos.Z >= KeelSnapSplitZ ? fwdM : aftM;
            double yaw = actor.HellgunYawDeg[i];
            double pitch = actor.HellgunPitchDeg[i];
            float glow = actor.HellgunChargeGlow01[i] * pwr;
            double recoil = actor.HellgunRecoilMeters[i];

            Mat4 turretM = dmg.HellgunDetached[i]
                ? dmg.HellgunDetachedTransform[i]
                : hostM * Mat4.FromTRS(pivotPos, new Vec3(0, yaw, rollDeg), Vec3.One);
            Mat4 barrelsM = dmg.HellgunDetached[i]
                ? dmg.HellgunDetachedTransform[i] * Mat4.RotationX(pitch)
                : hostM * Mat4.FromTRS(pivotPos, new Vec3(pitch, yaw, rollDeg), Vec3.One) * Mat4.Translation(new Vec3(0, 0, -recoil));

            var hgOverrides = new Dictionary<string, MaterialGlowOverride>(StringComparer.OrdinalIgnoreCase)
            {
                ["hg_cyan_glow"]   = new(pwr * (1.0f + glow * 4.2f), glow * 3.0f, 0.08f, 0.46f, 1.00f, 0.90f, AlbedoScale: 0.05f + 0.95f * pwr),
                ["hg_barrel_coil"] = new(pwr, glow * 1.80f, 0.08f, 0.48f, 1.00f, glow * 0.80f, AlbedoScale: 0.42f + 0.58f * pwr),
                ["hg_cap_drum"]    = new(pwr * (1.0f + glow * 1.6f), glow * 0.9f, 0.10f, 0.50f, 1.00f, glow * 0.65f, AlbedoScale: 0.30f + 0.70f * pwr)
            };
            outCalls.Add(new MeshDrawCall(AssetHellgunTurret, turretM, hgOverrides, GlobalEmissiveScale: pwr, GlobalAlbedoScale: albedoHull));
            outCalls.Add(new MeshDrawCall(AssetHellgunBarrels, barrelsM, hgOverrides, GlobalEmissiveScale: pwr, GlobalAlbedoScale: albedoHull));
        }

        // 5. All 18 Articulated PD Turrets (bound to Forward or Aft half!)
        var pdOv = new Dictionary<string, MaterialGlowOverride>(StringComparer.OrdinalIgnoreCase)
        {
            ["ht_lance_cyan"] = new(pwr, 0f, 1f, 1f, 1f, 0f, AlbedoScale: 0.05f + 0.95f * pwr)
        };
        for (int i = 0; i < 18; i++)
        {
            Vec3 pivot = PdMounts[i].ShipLocalPivot;
            Mat4 hostM = pivot.Z >= KeelSnapSplitZ ? fwdM : aftM;
            outCalls.Add(new MeshDrawCall(AssetPdTurretHead, hostM * Mat4.FromTRS(pivot, new Vec3(0, actor.PdYawDeg[i], 0), Vec3.One), pdOv, pwr, albedoHull));
            outCalls.Add(new MeshDrawCall(AssetPdBarrels,    hostM * Mat4.FromTRS(pivot, new Vec3(actor.PdPitchDeg[i], actor.PdYawDeg[i], 0), Vec3.One), pdOv, pwr, albedoHull));
        }

        // 6. 5 Dorsal VLS Bays (bound to Forward or Aft half!)
        int mSlot = 0;
        for (int b = 0; b < 5; b++)
        {
            Vec3 bayShip = DorsalVlsLocalPositions[b] + HullMountOffset;
            Mat4 hostM = bayShip.Z >= KeelSnapSplitZ ? fwdM : aftM;
            double openDeg = System.Math.Clamp(actor.DorsalVlsDoorOpen01[b], 0.0, 1.0) * 108.0;

            if (!dmg.DorsalVlsDoorBlownOff[b])
            {
                outCalls.Add(new MeshDrawCall(AssetVlsDoorPort, hostM * Mat4.FromTRS(bayShip + new Vec3( 2.20, 0.78, 0.0), new Vec3(0, 0, -openDeg), Vec3.One), null, pwr, albedoHull));
                outCalls.Add(new MeshDrawCall(AssetVlsDoorStbd, hostM * Mat4.FromTRS(bayShip + new Vec3(-2.20, 0.78, 0.0), new Vec3(0, 0,  openDeg), Vec3.One), null, pwr, albedoHull));
            }
            for (int row = -1; row <= 1; row += 2)
            {
                double mx = row * 1.12;
                for (int c = 0; c < 4; c++)
                {
                    if (actor.MissileStillStowed[mSlot])
                    {
                        double mz = -1.95 + c * 1.30;
                        outCalls.Add(new MeshDrawCall(AssetMissile, hostM * Mat4.Translation(bayShip + new Vec3(mx, -1.13, mz)), null, pwr, albedoHull));
                    }
                    mSlot++;
                }
            }
        }

        // 7. 2 Lateral Salvo Bays (on Aft half, Z = +3.1)
        for (int sIdx = 0; sIdx < 2; sIdx++)
        {
            var (side, localBay) = LateralSalvoMounts[sIdx];
            Vec3 bayShip = localBay + HullMountOffset;
            Mat4 hostM = bayShip.Z >= KeelSnapSplitZ ? fwdM : aftM;
            double bayYaw = side > 0 ? 0.0 : 180.0;
            double openDeg = System.Math.Clamp(actor.LateralSalvoDoorOpen01[sIdx], 0.0, 1.0) * 110.0;

            if (!dmg.LateralSalvoDoorBlownOff[sIdx])
            {
                outCalls.Add(new MeshDrawCall(AssetSalvoDoorUpper, hostM * Mat4.FromTRS(bayShip + new Vec3(side * 1.16,  1.48, 0.0), new Vec3(0, bayYaw,  side * openDeg), Vec3.One), null, pwr, albedoHull));
                outCalls.Add(new MeshDrawCall(AssetSalvoDoorLower, hostM * Mat4.FromTRS(bayShip + new Vec3(side * 1.16, -1.48, 0.0), new Vec3(0, bayYaw, -side * openDeg), Vec3.One), null, pwr, albedoHull));
            }
            for (int r = -1; r <= 1; r += 2)
            {
                double my = r * 0.72;
                for (int c = 0; c < 5; c++)
                {
                    if (actor.MissileStillStowed[mSlot])
                    {
                        double mz = -2.9 + c * 1.45;
                        outCalls.Add(new MeshDrawCall(AssetMissile, hostM * Mat4.FromTRS(bayShip + new Vec3(side * -0.77, my, mz), new Vec3(0, 0, side > 0 ? -90.0 : 90.0), Vec3.One), null, pwr, albedoHull));
                    }
                    mSlot++;
                }
            }
        }
    }

    private static Dictionary<string, MaterialGlowOverride> BuildPowerAndOverloadOverrides(AvengerActorState actor, float pwr, float overload, bool hullSnapped)
    {
        float darkLitTex = 0.05f + 0.95f * pwr; // Underlying lit viewport/casemate/emitter textures go genuinely PITCH DARK at power=0!
        var ov = new Dictionary<string, MaterialGlowOverride>(StringComparer.OrdinalIgnoreCase)
        {
            // Bridge viewports, radar displays, nav beacons
            ["br_viewport_glow"] = new(pwr, overload * 3.5f, 1.0f, 0.50f, 0.12f, overload, AlbedoScale: darkLitTex),
            ["br_radar_array"]   = new(pwr, 0f, 1f, 1f, 1f, 0f, AlbedoScale: 0.12f + 0.88f * pwr),
            ["br_nav_port"]      = new(pwr, 0f, 1f, 1f, 1f, 0f, AlbedoScale: darkLitTex),
            ["br_nav_stbd"]      = new(pwr, 0f, 1f, 1f, 1f, 0f, AlbedoScale: darkLitTex),
            ["br_beacon_white"]  = new(pwr, 0f, 1f, 1f, 1f, 0f, AlbedoScale: darkLitTex),
            // Upper & lower hull lit window belts, emitters, docking lights, spinal lance
            ["ht_casemate_lit"]  = new(pwr, overload * 2.8f, 1.0f, 0.46f, 0.10f, overload, AlbedoScale: 0.22f + 0.78f * pwr),
            ["ht_lance_cyan"]    = new(pwr * (1.0f + actor.SpinalMacCharge01 * 4.5f), overload * 4.0f, overload > 0.1f ? 1.0f : 0.55f, overload > 0.1f ? 0.52f : 0.90f, overload > 0.1f ? 0.14f : 1.00f, System.Math.Max(overload, actor.SpinalMacCharge01), AlbedoScale: darkLitTex),
            ["hb_emitter_tex"]   = new(pwr, overload * 3.5f, 1.0f, 0.45f, 0.10f, overload, AlbedoScale: darkLitTex),
            ["hb_nav_cyan"]      = new(pwr, 0f, 1f, 1f, 1f, 0f, AlbedoScale: darkLitTex),
            ["hb_dock_amber"]    = new(pwr, 0f, 1f, 1f, 1f, 0f, AlbedoScale: darkLitTex),
            // Aft reactor turbines & fracture molten edges (fracture edges stay invisible/dark until snapped!)
            ["eng_reactor_hot"]  = new(pwr + overload * 4.5f, overload * 3.8f, 1.0f, 0.48f, 0.10f, overload, AlbedoScale: 0.08f + 0.92f * System.Math.Min(1f, pwr + overload)),
            ["fx_molten_edge"]   = hullSnapped
                ? new(1.0f, 2.8f + overload * 3.5f, 1.0f, 0.42f, 0.08f, 0.90f, AlbedoScale: 1.0f)
                : new(0.0f, 0.0f, 1f, 1f, 1f, 0f, AlbedoScale: 0.10f)
        };
        return ov;
    }

    /// <summary>
    /// Emits all rigid & articulated MeshDrawCalls for one Avenger actor on a given frame.
    /// </summary>
    public static void EmitActorDrawCalls(AvengerActorState actor, List<MeshDrawCall> outCalls)
    {
        Mat4 shipM = actor.WorldTransform;

        // Dynamic hull/engine/MAC emissive overrides!
        float pulseWave = 0.5f + 0.5f * MathF.Sin(actor.EnginePulsePhase);
        float engIntensity = 0.75f + actor.EngineThrottle01 * 0.9f + actor.EngineAccel01 * (1.8f + 1.35f * pulseWave);
        var hullOverrides = new Dictionary<string, MaterialGlowOverride>(StringComparer.OrdinalIgnoreCase)
        {
            // Engines glow vivid electric blue, pulsing faster & brighter as acceleration rises!
            ["eng_plasma_tex"]  = new(engIntensity, actor.EngineAccel01 * 2.0f, 0.08f, 0.44f, 1.00f, 0.92f),
            ["eng_plasma_core"] = new(engIntensity * 1.10f, actor.EngineAccel01 * 2.6f, 0.12f, 0.54f, 1.00f, 0.95f),
            ["eng_bus_cyan"]    = new(0.8f + actor.EngineAccel01 * (1.4f + 0.9f * pulseWave), actor.EngineAccel01 * 0.9f, 0.08f, 0.48f, 1.00f, 0.90f),
            // Spinal Mass Accelerator Cannon nose barrel glows blazing blue-white during charge & blast!
            ["ht_lance_cyan"]   = new(1.0f + actor.SpinalMacCharge01 * 4.5f + actor.SpinalMacFirePulse01 * 9.0f,
                                      actor.SpinalMacCharge01 * 3.0f + actor.SpinalMacFirePulse01 * 8.0f,
                                      0.55f, 0.90f, 1.00f, System.Math.Clamp(actor.SpinalMacCharge01 + actor.SpinalMacFirePulse01, 0f, 1f))
        };
        outCalls.Add(new MeshDrawCall(AssetStaticHull, shipM, hullOverrides));

        // 1. All 3 articulated 2-axis Hellgun batteries (Turret + Barrels with blue barrel glow!)
        for (int i = 0; i < 3; i++)
        {
            var (_, _, pivotPos, rollDeg) = HellgunMounts[i];
            double yaw = actor.HellgunYawDeg[i];
            double pitch = actor.HellgunPitchDeg[i];
            float glow = actor.HellgunChargeGlow01[i];
            double recoil = actor.HellgunRecoilMeters[i];

            Mat4 turretM = shipM * Mat4.FromTRS(pivotPos, new Vec3(0, yaw, rollDeg), Vec3.One);
            Mat4 barrelsM = shipM * Mat4.FromTRS(pivotPos, new Vec3(pitch, yaw, rollDeg), Vec3.One)
                                  * Mat4.Translation(new Vec3(0, 0, -recoil));

            var hgOverrides = new Dictionary<string, MaterialGlowOverride>(StringComparer.OrdinalIgnoreCase)
            {
                // Blue/cyan sections of the Hellgun barrels glow vividly electric blue when firing/charging!
                ["hg_cyan_glow"]   = new(1.1f + glow * 4.4f, glow * 3.2f, 0.08f, 0.46f, 1.00f, 0.92f),
                ["hg_barrel_coil"] = new(1.0f, glow * 1.85f, 0.08f, 0.48f, 1.00f, glow * 0.82f),
                ["hg_cap_drum"]    = new(1.0f + glow * 1.8f, glow * 1.0f, 0.10f, 0.50f, 1.00f, glow * 0.70f)
            };
            outCalls.Add(new MeshDrawCall(AssetHellgunTurret, turretM, hgOverrides));
            outCalls.Add(new MeshDrawCall(AssetHellgunBarrels, barrelsM, hgOverrides));
        }

        // 2. All 18 articulated 2-axis Point Defense turrets
        for (int i = 0; i < 18; i++)
        {
            Vec3 pivot = PdMounts[i].ShipLocalPivot;
            double yaw = actor.PdYawDeg[i];
            double pitch = actor.PdPitchDeg[i];
            outCalls.Add(new MeshDrawCall(AssetPdTurretHead, shipM * Mat4.FromTRS(pivot, new Vec3(0, yaw, 0), Vec3.One)));
            outCalls.Add(new MeshDrawCall(AssetPdBarrels, shipM * Mat4.FromTRS(pivot, new Vec3(pitch, yaw, 0), Vec3.One)));
        }

        // 3. 5 Dorsal VLS hinged door pairs + remaining stowed missiles
        int mSlot = 0;
        for (int b = 0; b < 5; b++)
        {
            Vec3 bayShip = DorsalVlsLocalPositions[b] + HullMountOffset;
            double openDeg = System.Math.Clamp(actor.DorsalVlsDoorOpen01[b], 0.0, 1.0) * 108.0;

            outCalls.Add(new MeshDrawCall(AssetVlsDoorPort,
                shipM * Mat4.FromTRS(bayShip + new Vec3( 2.20, 0.78, 0.0), new Vec3(0, 0, -openDeg), Vec3.One)));
            outCalls.Add(new MeshDrawCall(AssetVlsDoorStbd,
                shipM * Mat4.FromTRS(bayShip + new Vec3(-2.20, 0.78, 0.0), new Vec3(0, 0,  openDeg), Vec3.One)));

            for (int row = -1; row <= 1; row += 2)
            {
                double mx = row * 1.12;
                for (int c = 0; c < 4; c++)
                {
                    if (actor.MissileStillStowed[mSlot])
                    {
                        double mz = -1.95 + c * 1.30;
                        outCalls.Add(new MeshDrawCall(AssetMissile,
                            shipM * Mat4.Translation(bayShip + new Vec3(mx, -1.13, mz))));
                    }
                    mSlot++;
                }
            }
        }

        // 4. 2 Lateral Broadside Salvo hinged door pairs + remaining stowed missiles
        for (int sIdx = 0; sIdx < 2; sIdx++)
        {
            var (side, localBay) = LateralSalvoMounts[sIdx];
            Vec3 bayShip = localBay + HullMountOffset;
            double bayYaw = side > 0 ? 0.0 : 180.0;
            double openDeg = System.Math.Clamp(actor.LateralSalvoDoorOpen01[sIdx], 0.0, 1.0) * 110.0;

            outCalls.Add(new MeshDrawCall(AssetSalvoDoorUpper,
                shipM * Mat4.FromTRS(bayShip + new Vec3(side * 1.16,  1.48, 0.0), new Vec3(0, bayYaw,  side * openDeg), Vec3.One)));
            outCalls.Add(new MeshDrawCall(AssetSalvoDoorLower,
                shipM * Mat4.FromTRS(bayShip + new Vec3(side * 1.16, -1.48, 0.0), new Vec3(0, bayYaw, -side * openDeg), Vec3.One)));

            for (int r = -1; r <= 1; r += 2)
            {
                double my = r * 0.72;
                for (int c = 0; c < 5; c++)
                {
                    if (actor.MissileStillStowed[mSlot])
                    {
                        double mz = -2.9 + c * 1.45;
                        outCalls.Add(new MeshDrawCall(AssetMissile,
                            shipM * Mat4.FromTRS(bayShip + new Vec3(side * -0.77, my, mz), new Vec3(0, 0, side > 0 ? -90.0 : 90.0), Vec3.One)));
                    }
                    mSlot++;
                }
            }
        }
    }

    /// <summary>
    /// Computes the exact world-space position & forward direction of a Hellgun barrel muzzle.
    /// </summary>
    public static void GetHellgunMuzzleWorld(
        AvengerActorState actor, int batteryIndex, bool isRightBarrel,
        out Vec3 muzzleWorld, out Vec3 breechWorld, out Vec3 forwardWorld)
    {
        var (_, _, pivotPos, rollDeg) = HellgunMounts[batteryIndex];
        double yaw = actor.HellgunYawDeg[batteryIndex];
        double pitch = actor.HellgunPitchDeg[batteryIndex];
        Mat4 barrelsM = actor.WorldTransform * Mat4.FromTRS(pivotPos, new Vec3(pitch, yaw, rollDeg), Vec3.One);

        Vec3 localMuzzle = isRightBarrel ? HellgunLocalMuzzleRight : HellgunLocalMuzzleLeft;
        Vec3 localBreech = isRightBarrel ? HellgunLocalBreechRight : HellgunLocalBreechLeft;
        muzzleWorld = barrelsM.TransformPoint(localMuzzle);
        breechWorld = barrelsM.TransformPoint(localBreech);
        forwardWorld = (muzzleWorld - breechWorld).Normalized();
    }

    /// <summary>
    /// Computes the exact world-space position & forward direction of a Point-Defense muzzle.
    /// </summary>
    public static void GetPdMuzzleWorld(
        AvengerActorState actor, int pdIndex, bool upperBarrel,
        out Vec3 muzzleWorld, out Vec3 forwardWorld)
    {
        Vec3 pivot = PdMounts[pdIndex].ShipLocalPivot;
        double yaw = actor.PdYawDeg[pdIndex];
        double pitch = actor.PdPitchDeg[pdIndex];
        Mat4 barrelsM = actor.WorldTransform * Mat4.FromTRS(pivot, new Vec3(pitch, yaw, 0), Vec3.One);
        Vec3 localMuzzle = upperBarrel ? PdLocalMuzzleUpper : PdLocalMuzzleLower;
        muzzleWorld = barrelsM.TransformPoint(localMuzzle);
        Vec3 basePt = barrelsM.TransformPoint(new Vec3(0, localMuzzle.Y, 0.2));
        forwardWorld = (muzzleWorld - basePt).Normalized();
    }

    /// <summary>
    /// Computes the world-space spawn position & initial launch velocity direction of missile slot [0..59].
    /// </summary>
    public static void GetMissileSlotLaunchWorld(
        AvengerActorState actor, int slotIndex, out Vec3 spawnWorld, out Vec3 launchDirWorld)
    {
        if (slotIndex < 40)
        {
            int bay = slotIndex / 8;
            int inner = slotIndex % 8;
            int row = (inner / 4) == 0 ? -1 : 1;
            int c = inner % 4;
            Vec3 bayShip = DorsalVlsLocalPositions[bay] + HullMountOffset;
            Vec3 localPos = bayShip + new Vec3(row * 1.12, 0.45, -1.95 + c * 1.30);
            spawnWorld = actor.WorldTransform.TransformPoint(localPos);
            launchDirWorld = actor.WorldUp;
        }
        else
        {
            int rem = slotIndex - 40;
            int sIdx = rem / 10;
            int inner = rem % 10;
            int r = (inner / 5) == 0 ? -1 : 1;
            int c = inner % 5;
            var (side, localBay) = LateralSalvoMounts[sIdx];
            Vec3 bayShip = localBay + HullMountOffset;
            Vec3 localPos = bayShip + new Vec3(side * 1.25, r * 0.72, -2.9 + c * 1.45);
            spawnWorld = actor.WorldTransform.TransformPoint(localPos);
            launchDirWorld = (actor.WorldRight * side).Normalized();
        }
    }

    private static void EnsureModernizedSubmodelsExist(string modelDir)
    {
        string texDir = Path.Combine(modelDir, "textures");
        if (!File.Exists(Path.Combine(texDir, "damage_scorch_blast.png")) ||
            !File.Exists(Path.Combine(texDir, "damage_armor_breach.png")) ||
            !File.Exists(Path.Combine(texDir, "damage_slashed_burn.png")))
        {
            IndustrialTextureGenerator.GenerateBattleDamageDecalTextures(texDir);
        }

        if (!File.Exists(Path.Combine(modelDir, AvengerEngineBuilder.EngineSubmodelFileName)))
            AvengerEngineBuilder.BuildStandaloneEngine(modelDir);
        if (!File.Exists(Path.Combine(modelDir, AvengerHullBottomBuilder.HullBottomSubmodelFileName)))
            AvengerHullBottomBuilder.BuildStandaloneHullBottom(modelDir);
        if (!File.Exists(Path.Combine(modelDir, AvengerHullTopBuilder.HullTopSubmodelFileName)))
            AvengerHullTopBuilder.BuildStandaloneHullTop(modelDir);
        if (!File.Exists(Path.Combine(modelDir, AvengerBridgeBuilder.BridgeSubmodelFileName)))
            AvengerBridgeBuilder.BuildStandaloneBridge(modelDir);
        if (!File.Exists(Path.Combine(modelDir, AvengerHellgunBuilder.BarrelsFileName)))
            AvengerHellgunBuilder.BuildStandaloneHellgun(modelDir);
    }

    private static BuiltScene ParseAndBuild(string filePath)
    {
        var doc = TdcadParser.Parse(File.ReadAllText(filePath), filePath);
        return SceneBuilder.Build(doc);
    }

    private static BuiltScene BuildIsolatedSubmodel(TdcadDocument hostDoc, string submodelName, string layerName = "avenger_hull_top")
    {
        var miniDoc = new TdcadDocument { FilePath = hostDoc.FilePath };
        foreach (var kv in hostDoc.Materials) miniDoc.Materials[kv.Key] = kv.Value;
        foreach (var kv in hostDoc.Layers) miniDoc.Layers[kv.Key] = kv.Value;
        foreach (var kv in hostDoc.Submodels) miniDoc.Submodels[kv.Key] = kv.Value;
        miniDoc.Lines.Add(new DocumentLine { LineNumber = 1, RawText = "", Element = new RefElement { Target = "#" + submodelName, Layer = layerName } });
        return SceneBuilder.Build(miniDoc);
    }

    private static TdcadDocument CreateFilteredDocument(TdcadDocument hostDoc, string[] skipRefTargets)
    {
        var skip = new HashSet<string>(skipRefTargets, StringComparer.OrdinalIgnoreCase);
        var filtered = new TdcadDocument { FilePath = hostDoc.FilePath };
        foreach (var kv in hostDoc.Materials) filtered.Materials[kv.Key] = kv.Value;
        foreach (var kv in hostDoc.Layers) filtered.Layers[kv.Key] = kv.Value;
        foreach (var kv in hostDoc.Submodels) filtered.Submodels[kv.Key] = kv.Value;
        foreach (var line in hostDoc.Lines)
        {
            if (line.Element is RefElement r && skip.Contains(r.Target))
                continue;
            filtered.Lines.Add(line);
        }
        return filtered;
    }

    /// <summary>
    /// Clips a BuiltScene cleanly along plane Z = splitZ into Forward (Z >= splitZ) and Aft (Z &lt;= splitZ) scenes!
    /// Triangles straddling the plane are accurately clipped with interpolated UVs so zero holes appear.
    /// </summary>
    private static void SplitSceneAlongZ(BuiltScene src, double splitZ, out BuiltScene fwd, out BuiltScene aft)
    {
        fwd = new BuiltScene();
        aft = new BuiltScene();
        foreach (var kv in src.Materials)
        {
            fwd.Materials[kv.Key] = kv.Value;
            aft.Materials[kv.Key] = kv.Value;
        }

        foreach (var tri in src.Triangles)
        {
            ClipTriAgainstZ(tri, splitZ, keepForward: true, fwd);
            ClipTriAgainstZ(tri, splitZ, keepForward: false, aft);
        }
    }

    private static void ClipTriAgainstZ(RenderTriangle tri, double splitZ, bool keepForward, BuiltScene dest)
    {
        var pts = new (Vec3 P, Vec2 Uv, double D)[]
        {
            (tri.P0, tri.Uv0, keepForward ? tri.P0.Z - splitZ : splitZ - tri.P0.Z),
            (tri.P1, tri.Uv1, keepForward ? tri.P1.Z - splitZ : splitZ - tri.P1.Z),
            (tri.P2, tri.Uv2, keepForward ? tri.P2.Z - splitZ : splitZ - tri.P2.Z)
        };

        var poly = new List<(Vec3 P, Vec2 Uv)>(4);
        for (int i = 0; i < 3; i++)
        {
            var a = pts[i];
            var b = pts[(i + 1) % 3];
            bool aIn = a.D >= -1e-6;
            bool bIn = b.D >= -1e-6;
            if (aIn) poly.Add((a.P, a.Uv));
            if (aIn != bIn)
            {
                double t = a.D / (a.D - b.D);
                Vec3 ip = Vec3.Lerp(a.P, b.P, t);
                Vec2 iuv = new(a.Uv.X + (b.Uv.X - a.Uv.X) * t, a.Uv.Y + (b.Uv.Y - a.Uv.Y) * t);
                poly.Add((ip, iuv));
            }
        }

        if (poly.Count < 3) return;
        for (int i = 1; i < poly.Count - 1; i++)
        {
            dest.Triangles.Add(tri with
            {
                P0 = poly[0].P, Uv0 = poly[0].Uv,
                P1 = poly[i].P, Uv1 = poly[i].Uv,
                P2 = poly[i + 1].P, Uv2 = poly[i + 1].Uv
            });
        }
    }

    /// <summary>
    /// Caps the broken midship fracture cross-section of each snapped hull half with recessed dark interior
    /// bulkhead decks, torn structural girders, and a glowing molten sheared-steel outer rim!
    /// </summary>
    private static void AddFractureBulkheadCap(BuiltScene target, double splitZ, bool faceAft)
    {
        target.Materials["fx_interior_dark"] = new MaterialDef { Name = "fx_interior_dark", Color = new Color4(0.08f, 0.085f, 0.10f, 1f), Roughness = 0.78f, Metallic = 0.65f };
        target.Materials["fx_molten_edge"]   = new MaterialDef { Name = "fx_molten_edge",   Color = new Color4(1.00f, 0.42f, 0.08f, 1f), Roughness = 0.25f, Metallic = 0.20f, Emissive = 3.2f };

        double nSign = faceAft ? -1.0 : 1.0;
        Vec3 norm = new(0, 0, nSign);
        double zCap = splitZ + (faceAft ? 0.18 : -0.18); // Slightly recessed so zero Z-fighting when intact!

        void EmitQuad(Vec3 a, Vec3 b, Vec3 c, Vec3 d, string mat)
        {
            if (faceAft)
            {
                target.Triangles.Add(new RenderTriangle(a, c, b, norm, default, default, default, mat, "fracture", 0, 1f, false));
                target.Triangles.Add(new RenderTriangle(a, d, c, norm, default, default, default, mat, "fracture", 0, 1f, false));
            }
            else
            {
                target.Triangles.Add(new RenderTriangle(a, b, c, norm, default, default, default, mat, "fracture", 0, 1f, false));
                target.Triangles.Add(new RenderTriangle(a, c, d, norm, default, default, default, mat, "fracture", 0, 1f, false));
            }
        }

        // Main dark interior bulkhead cross-section inset cleanly inside midship hull (-5.1..+5.1 X, -7.8..+5.4 Y)
        // so ZERO pixels poke through the outer hull skin before the keel snaps!
        EmitQuad(new(-5.0, -7.6, zCap), new(5.0, -7.6, zCap), new(5.0, 5.2, zCap), new(-5.0, 5.2, zCap), "fx_interior_dark");
        // Glowing molten sheared perimeter collar strips + twisted interior deck ribs!
        double zHot = splitZ + (faceAft ? 0.10 : -0.10);
        EmitQuad(new(-5.1,  4.5, zHot), new( 5.1,  4.5, zHot), new( 5.1,  5.4, zHot), new(-5.1,  5.4, zHot), "fx_molten_edge");
        EmitQuad(new(-5.1, -7.8, zHot), new( 5.1, -7.8, zHot), new( 5.1, -6.9, zHot), new(-5.1, -6.9, zHot), "fx_molten_edge");
        EmitQuad(new(-5.2, -7.6, zHot), new(-4.5, -7.6, zHot), new(-4.5,  5.2, zHot), new(-5.2,  5.2, zHot), "fx_molten_edge");
        EmitQuad(new( 4.5, -7.6, zHot), new( 5.2, -7.6, zHot), new( 5.2,  5.2, zHot), new( 4.5,  5.2, zHot), "fx_molten_edge");
        // Protruding snapped longitudinal interior keel beams sticking out across the break!
        double zStub = splitZ + (faceAft ? -1.4 : 1.4);
        foreach (double gx in new[] { -3.2, 0.0, 3.2 })
        {
            foreach (double gy in new[] { -5.2, -1.2, 2.8 })
            {
                var box = new TdcadDocument();
                box.Materials["fx_interior_dark"] = target.Materials["fx_interior_dark"];
                box.Lines.Add(new DocumentLine
                {
                    LineNumber = 1,
                    Element = new BoxElement
                    {
                        Material = "fx_interior_dark",
                        Layer = "fracture",
                        Position = new Vec3(gx, gy, (zCap + zStub) * 0.5),
                        Size = new Vec3(0.55, 0.55, System.Math.Abs(zStub - zCap))
                    }
                });
                MergeBuiltScene(target, SceneBuilder.Build(box), Mat4.Identity);
            }
        }
    }

    private static BuiltScene BuildDebrisArmorSlabScene()
    {
        var doc = new TdcadDocument();
        doc.Materials["deb_armor"] = new MaterialDef { Name = "deb_armor", Color = new Color4(0.58f, 0.62f, 0.56f, 1f), Roughness = 0.55f, Metallic = 0.65f, TexturePath = "textures/hull_top_armor_sage.png", Tile = new Vec2(1, 1) };
        doc.Materials["deb_char"]  = new MaterialDef { Name = "deb_char",  Color = new Color4(0.14f, 0.14f, 0.15f, 1f), Roughness = 0.72f, Metallic = 0.70f };
        doc.Materials["fx_molten_edge"] = new MaterialDef { Name = "fx_molten_edge", Color = new Color4(1.0f, 0.42f, 0.08f, 1f), Roughness = 0.25f, Metallic = 0.20f, Emissive = 2.6f };
        doc.Lines.Add(new DocumentLine { LineNumber = 1, Element = new BoxElement { Material = "deb_armor", Position = Vec3.Zero, Size = new Vec3(4.6, 0.55, 6.2) } });
        doc.Lines.Add(new DocumentLine { LineNumber = 2, Element = new BoxElement { Material = "deb_char",  Position = new Vec3(0.4, -0.35, 0.2), Size = new Vec3(3.8, 0.35, 5.2) } });
        doc.Lines.Add(new DocumentLine { LineNumber = 3, Element = new BoxElement { Material = "fx_molten_edge", Position = new Vec3(-2.35, 0, 0), Size = new Vec3(0.28, 0.58, 5.8) } });
        return SceneBuilder.Build(doc);
    }

    private static BuiltScene BuildDebrisGirderScene()
    {
        var doc = new TdcadDocument();
        doc.Materials["deb_steel"] = new MaterialDef { Name = "deb_steel", Color = new Color4(0.22f, 0.24f, 0.28f, 1f), Roughness = 0.58f, Metallic = 0.82f };
        doc.Lines.Add(new DocumentLine { LineNumber = 1, Element = new BoxElement { Material = "deb_steel", Position = Vec3.Zero, Size = new Vec3(0.65, 0.65, 9.5) } });
        doc.Lines.Add(new DocumentLine { LineNumber = 2, Element = new BoxElement { Material = "deb_steel", Position = new Vec3(0, 0, -2.5), Size = new Vec3(2.8, 0.45, 0.55) } });
        doc.Lines.Add(new DocumentLine { LineNumber = 3, Element = new BoxElement { Material = "deb_steel", Position = new Vec3(0, 0,  2.5), Size = new Vec3(2.2, 0.45, 0.55) } });
        return SceneBuilder.Build(doc);
    }

    private static TdcadDocument CreateFilteredHullTopDocument(TdcadDocument hostDoc, string[] dynamicSubmodels)
    {
        var skipTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var sm in dynamicSubmodels) skipTargets.Add("#" + sm);
        skipTargets.Add(AvengerMissileBuilder.MissileSubmodelFileName);

        var filtered = new TdcadDocument { FilePath = hostDoc.FilePath };
        foreach (var kv in hostDoc.Materials) filtered.Materials[kv.Key] = kv.Value;
        foreach (var kv in hostDoc.Layers) filtered.Layers[kv.Key] = kv.Value;
        foreach (var kv in hostDoc.Submodels) filtered.Submodels[kv.Key] = kv.Value;

        foreach (var line in hostDoc.Lines)
        {
            if (line.Element is RefElement r && skipTargets.Contains(r.Target))
                continue;
            filtered.Lines.Add(line);
        }
        return filtered;
    }

    private static void MergeBuiltScene(BuiltScene dest, BuiltScene src, Mat4 xform)
    {
        foreach (var kv in src.Materials)
            dest.Materials.TryAdd(kv.Key, kv.Value);

        foreach (var tri in src.Triangles)
        {
            Vec3 p0 = xform.TransformPoint(tri.P0);
            Vec3 p1 = xform.TransformPoint(tri.P1);
            Vec3 p2 = xform.TransformPoint(tri.P2);
            Vec3 n = xform.TransformDirection(tri.Normal);
            if (n.LengthSquared > 1e-10) n = n.Normalized();
            dest.Triangles.Add(tri with { P0 = p0, P1 = p1, P2 = p2, Normal = n });
            var tb = dest.TotalBounds;
            tb.Expand(p0);
            tb.Expand(p1);
            tb.Expand(p2);
            dest.TotalBounds = tb;
        }

        foreach (var pt in src.Points)
            dest.Points.Add(pt with { Position = xform.TransformPoint(pt.Position) });
    }
}
