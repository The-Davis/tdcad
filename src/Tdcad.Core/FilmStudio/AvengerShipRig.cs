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
/// Hardpoint geometry & modular mesh loader for the modernized Avenger Class Battlecruiser.
/// Loads all static & articulated sub-assemblies ONCE so hundreds of frames render smoothly.
/// </summary>
public static class AvengerShipRig
{
    public const string AssetStaticHull      = "avenger_static_hull";
    public const string AssetHellgunTurret   = "avenger_hellgun_turret";
    public const string AssetHellgunBarrels  = "avenger_hellgun_barrels";
    public const string AssetMissile         = "avenger_missile";
    public const string AssetPdTurretHead    = "avenger_pd_turret_head";
    public const string AssetPdBarrels       = "avenger_pd_barrels";
    public const string AssetVlsDoorPort     = "avenger_vls_door_port";
    public const string AssetVlsDoorStbd     = "avenger_vls_door_starboard";
    public const string AssetSalvoDoorUpper  = "avenger_salvo_door_upper";
    public const string AssetSalvoDoorLower  = "avenger_salvo_door_lower";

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

        // 3. Build unified static Avenger hull mesh:
        //    Bridge + Engines + Lower Hull + 3x Hellgun Bases + Static Upper Hull (minus animated doors/PD/missiles!)
        var staticHull = new BuiltScene();
        MergeBuiltScene(staticHull, ParseAndBuild(Path.Combine(dir, AvengerBridgeBuilder.BridgeSubmodelFileName)),
            Mat4.Translation(AvengerBridgeBuilder.DefaultMountPositionInAvenger));
        MergeBuiltScene(staticHull, ParseAndBuild(Path.Combine(dir, AvengerEngineBuilder.EngineSubmodelFileName)),
            Mat4.Translation(AvengerEngineBuilder.DefaultMountPositionInAvenger));
        MergeBuiltScene(staticHull, ParseAndBuild(Path.Combine(dir, AvengerHullBottomBuilder.HullBottomSubmodelFileName)),
            Mat4.Translation(AvengerHullBottomBuilder.DefaultMountPositionInAvenger));

        var hgBase = ParseAndBuild(Path.Combine(dir, AvengerHellgunBuilder.BaseFileName));
        foreach (var (_, basePos, _, rollDeg) in HellgunMounts)
            MergeBuiltScene(staticHull, hgBase, Mat4.FromTRS(basePos, new Vec3(0, 0, rollDeg), Vec3.One));

        // Filter HullTop document to keep only static hull shell, VLS housings, PD bases, bow MAC lance, etc.
        var staticTopDoc = CreateFilteredHullTopDocument(hullTopDoc, dynamicSubmodels);
        MergeBuiltScene(staticHull, SceneBuilder.Build(staticTopDoc), Mat4.Translation(HullMountOffset));

        library.Assets[AssetStaticHull] = staticHull;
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

    private static BuiltScene BuildIsolatedSubmodel(TdcadDocument hostDoc, string submodelName)
    {
        var miniDoc = new TdcadDocument { FilePath = hostDoc.FilePath };
        foreach (var kv in hostDoc.Materials) miniDoc.Materials[kv.Key] = kv.Value;
        foreach (var kv in hostDoc.Layers) miniDoc.Layers[kv.Key] = kv.Value;
        foreach (var kv in hostDoc.Submodels) miniDoc.Submodels[kv.Key] = kv.Value;
        miniDoc.Lines.Add(new DocumentLine { LineNumber = 1, RawText = "", Element = new RefElement { Target = "#" + submodelName, Layer = "avenger_hull_top" } });
        return SceneBuilder.Build(miniDoc);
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
