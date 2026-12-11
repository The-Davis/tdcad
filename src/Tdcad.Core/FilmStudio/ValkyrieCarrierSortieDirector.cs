using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Math;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Full 4-act Film Studio carrier sortie &amp; fleet strike director starring the **F-09 Carrier Fighter - Valkyrie**:
///  - **Act 1 (`0..14.2 s`)**: Inside a sealed Atlas Class Carrier bow launch bay during preflight checks —
///    open canopy with animated seated pilot head &amp; hands checking controls, dramatic low-belly turbine spin-up,
///    rear gen-5 nozzle warmup &amp; gimbal vectoring test, pull-out &amp; canopy closure.
///  - **Act 2 (`14.2..25.5 s`)**: Atlas's 12-slat bow blast door rolls open into deep space; Valkyrie catapults
///    down the launch deck, retracts landing gear, and zooms out to reveal an advancing Kirov Class Destroyer.
///  - **Act 3 (`25.5..29.0 s`)**: High-speed intercept run; Valkyrie fires both hero Apocalypse nuclear space
///    torpedoes at range and banks hard off-target.
///  - **Act 4 (`29.0..38.0 s`)**: Kirov desperately fires all 6 defensive pulse-laser batteries at the racing
///    torpedoes; both Apocalypse torpedoes slam dead-center into Kirov's hull, triggering a colossal thermonuclear
///    detonation that shatters all 11 Kirov warship sections across space.
/// </summary>
public sealed class ValkyrieCarrierSortieDirector : IFilmDirector
{
    public static readonly FilmScenarioInfo ScenarioMetadata = new(
        "valkyrie_carrier_sortie",
        "F-09 Valkyrie — Atlas Carrier Launch & Kirov Nuclear Strike",
        "Preflight checks inside a sealed Atlas Carrier launch bay, belly turbine spin-up, vectoring nozzle warmup, dramatic hangar bay launch into space, and an Apocalypse nuclear torpedo strike that shatters an advancing Kirov Class Destroyer.",
        38.0);

    public const double CapitalScale = 4.9672; // 133.878 CAD -> 665 m (matches 1:1 meter Valkyrie)

    private sealed class ActiveTorpedo
    {
        public required int StationIndex;
        public required Vec3 Pos;
        public required Vec3 Vel;
        public required double LaunchedAt;
        public bool Impacted;
    }

    private sealed class SimParticle
    {
        public Vec3 Pos, Vel;
        public double Age, Lifetime;
        public float SizeStart, SizeEnd, Stretch;
        public float R0, G0, B0, R1, G1, B1, AlphaStart, CoreWhite;
        public bool IsAlphaBlended;
    }

    private sealed class SimShockRing
    {
        public Vec3 Center, Axis;
        public double Age, Lifetime;
        public float RadiusStart, RadiusEnd, Thickness;
        public float R, G, B;
    }

    private sealed class DefenseBeam
    {
        public required Vec3 Start;
        public required Vec3 End;
        public double BornAt;
        public double Duration;
        public float R, G, B;
    }

    public FilmScenarioInfo Info => ScenarioMetadata;
    public FilmProjectConfig Config { get; }
    public FilmAssetLibrary Assets { get; }
    public LandscapeConfig? Landscape => null;
    public IReadOnlyList<FilmFrameState> Frames => _frames;
    public IReadOnlyList<FilmAudioEvent> AudioEvents => _audioEvents;
    public IReadOnlyList<FilmAudioTelemetry> AudioTelemetry => _audioTelemetry;

    private readonly ValkyrieFighterRig _valkyrieRig;
    private readonly List<FilmFrameState> _frames = [];
    private readonly List<FilmAudioEvent> _audioEvents = [];
    private readonly List<FilmAudioTelemetry> _audioTelemetry = [];

    public ValkyrieCarrierSortieDirector(FilmProjectConfig config, FilmAssetLibrary? cachedAssets = null)
    {
        Config = config;

        string atlasDir = FilmStudioRegistry.ResolveDefaultAtlasCarrierModelDirectory(config.ModelBaseDirectory);
        string kirovDir = FilmStudioRegistry.ResolveDefaultKirovModelDirectory(config.ModelBaseDirectory);
        string valkDir = (!string.IsNullOrWhiteSpace(config.ModelBaseDirectory) &&
                          File.Exists(Path.Combine(config.ModelBaseDirectory, ValkyrieBodyBuilder.BodyFlightFileName)))
            ? config.ModelBaseDirectory
            : FilmStudioRegistry.ResolveDefaultValkyrieModelDirectory(config.ModelBaseDirectory);
        string weaponsDir = FilmStudioRegistry.ResolveDefaultWeaponsDirectory(config.ModelBaseDirectory);
        string piranhaDir = FilmStudioRegistry.ResolveDefaultPiranhaModelDirectory(config.ModelBaseDirectory);

        Assets = cachedAssets ?? new FilmAssetLibrary(valkDir);

        // Load Atlas carrier assets via atlas-rooted library so relative Atlas textures resolve cleanly
        if (!Assets.Assets.ContainsKey(AtlasCarrierRig.AssetStaticHull))
        {
            var atlasLib = new FilmAssetLibrary(atlasDir);
            AtlasCarrierRig.LoadAssets(atlasLib);
            foreach (var kv in atlasLib.Assets)
            {
                ResolveSceneTexturesAbsolute(kv.Value, atlasDir);
                Assets.Assets[kv.Key] = kv.Value;
            }
        }

        KirovShipRig.LoadAssets(Assets, kirovDir);
        _valkyrieRig = new ValkyrieFighterRig(valkDir, weaponsDir, piranhaDir, null, Assets);

        SimulateSortie();
    }

    private static void ResolveSceneTexturesAbsolute(Scene.BuiltScene scene, string baseDir)
    {
        foreach (var mat in scene.Materials.Values)
        {
            if (!string.IsNullOrWhiteSpace(mat.TexturePath) && !Path.IsPathRooted(mat.TexturePath))
                mat.TexturePath = Path.GetFullPath(Path.Combine(baseDir, mat.TexturePath.Replace('/', Path.DirectorySeparatorChar)));
        }
    }

    private void SimulateSortie()
    {
        var rng = new Random(Config.Seed ^ 0x4A7E29D1);
        int totalFrames = Config.TotalFrames;
        double duration = System.Math.Max(12.0, Config.DurationSeconds);
        double dt = duration / System.Math.Max(1, totalFrames);
        double sDur = duration / 38.0;

        // Beat timestamps scaled cleanly to any requested clip duration
        double tIntakeStart =  5.2 * sDur;
        double tNozzleStart =  8.2 * sDur;
        double tCanopyPull  = 11.4 * sDur;
        double tDoorStart   = 14.2 * sDur;
        double tLaunchStart = 18.0 * sDur;
        double tLipClear    = 19.6 * sDur;
        double tGearUpEnd   = 21.8 * sDur;
        double tZoomReveal  = 22.0 * sDur;
        double tAttackRun   = 25.5 * sDur;
        double tTorp1Fire   = 26.8 * sDur;
        double tTorp2Fire   = 27.3 * sDur;
        double tVeerOff     = 28.0 * sDur;
        double tKirovFire   = 29.0 * sDur;
        double tHit1        = 31.8 * sDur;
        double tHit2        = 32.15 * sDur;

        // Atlas Carrier State (at origin facing +Z, slow forward drift +3 m/s)
        var atlas = new AtlasCarrierActorState
        {
            BowDoorOpen01 = 0.0,
            PortWingDoorOpen01 = 0.0,
            StarboardWingDoorOpen01 = 0.0,
            EngineThrottle01 = 0.48f,
            EngineAccel01 = 0.12f
        };
        Vec3 atlasPos = Vec3.Zero;
        Vec3 atlasVel = new(0.0, 0.0, 3.0);

        // Kirov Destroyer State (1460 m ahead facing -Z toward Atlas at -14 m/s: clean long-range torpedo run + wide fleet framing)
        var kirov = new KirovActorState
        {
            WorldPosition = new Vec3(95.0, 42.0, 1460.0),
            WorldVelocity = new Vec3(0.0, 0.0, -14.0),
            ShipScale = CapitalScale,
            EngineThrottle01 = 0.72f
        };
        var kirovDmg = new KirovDestructionState { PowerLevel01 = 1.0f };

        // Atlas Bow Bay #1 Port Catapult Rail Geometry
        const double railAtlasX = 2.86;
        const double deckZStartAtlas = 35.0, deckZEndAtlas = 61.2;
        const double deckYStartAtlas = 3.0, deckYEndAtlas = 0.6;
        double deckPitchDeg = System.Math.Atan2(deckYStartAtlas - deckYEndAtlas, deckZEndAtlas - deckZStartAtlas) * 180.0 / System.Math.PI;
        double deckCos = System.Math.Cos(deckPitchDeg * System.Math.PI / 180.0);

        double EvalDeckWorldY(double valkWorldZ, double shipOriginZ)
        {
            double zAtlas = (valkWorldZ - shipOriginZ) / CapitalScale;
            double frac = (zAtlas - deckZStartAtlas) / (deckZEndAtlas - deckZStartAtlas);
            return (deckYStartAtlas + (deckYEndAtlas - deckYStartAtlas) * frac) * CapitalScale;
        }

        double parkZWorld0 = 43.0 * CapitalScale; // 213.59 m
        double railWorldX = railAtlasX * CapitalScale; // 14.206 m

        var particles = new List<SimParticle>(4000);
        var shockRings = new List<SimShockRing>(32);
        var defenseBeams = new List<DefenseBeam>(48);
        var activeTorps = new List<ActiveTorpedo>(2);
        var camShake = new CameraShakeRig();

        double turbineAngleDeg = 0.0;
        double flashEnergy = 0.0;
        double nextLaserTime = tKirovFire;
        int laserIdx = 0;

        bool emittedAmbience = false, emittedIntakeSpool = false, emittedNozzleServo = false;
        bool emittedCanopyClose = false, emittedDoorOpen = false, emittedAfterburner = false;
        bool emittedGearRetract = false, emittedKirovFlyby = false;
        bool firedTorp1 = false, firedTorp2 = false, didVeerFlyby = false;
        bool didImpact1 = false, didImpact2 = false;

        void SpawnExplosionBurst(Vec3 worldPos, float scale, bool addRing, bool isMega)
        {
            int fireN = (int)(32 * scale);
            int smokeN = (int)(18 * scale);
            int sparkN = (int)(26 * scale);

            for (int i = 0; i < fireN; i++)
            {
                Vec3 d = RandomUnitSphere(rng);
                double spd = (18.0 + rng.NextDouble() * 58.0) * scale;
                particles.Add(new SimParticle
                {
                    Pos = worldPos + d * (4.0 * scale),
                    Vel = kirov.WorldVelocity * 0.4 + d * spd,
                    Age = 0,
                    Lifetime = (0.85 + rng.NextDouble() * 1.15) * System.Math.Sqrt(scale),
                    SizeStart = (8.0f + (float)rng.NextDouble() * 10.0f) * scale,
                    SizeEnd = (28.0f + (float)rng.NextDouble() * 24.0f) * scale,
                    Stretch = 0.08f,
                    R0 = 1.00f, G0 = 0.90f, B0 = 0.44f,
                    R1 = 0.96f, G1 = 0.16f, B1 = 0.02f,
                    AlphaStart = 0.96f,
                    CoreWhite = isMega ? 0.98f : 0.80f
                });
            }

            for (int i = 0; i < smokeN; i++)
            {
                Vec3 d = RandomUnitSphere(rng);
                double spd = (8.0 + rng.NextDouble() * 28.0) * scale;
                float shade = 0.10f + (float)rng.NextDouble() * 0.12f;
                particles.Add(new SimParticle
                {
                    Pos = worldPos + d * (6.0 * scale),
                    Vel = kirov.WorldVelocity * 0.25 + d * spd,
                    Age = 0,
                    Lifetime = (2.4 + rng.NextDouble() * 2.2) * System.Math.Sqrt(scale),
                    SizeStart = (9.5f + (float)rng.NextDouble() * 6.0f) * scale,
                    SizeEnd = (26.0f + (float)rng.NextDouble() * 16.0f) * scale,
                    R0 = shade * 1.25f, G0 = shade * 1.1f, B0 = shade,
                    R1 = shade * 0.55f, G1 = shade * 0.55f, B1 = shade * 0.6f,
                    AlphaStart = 0.45f,
                    IsAlphaBlended = true
                });
            }

            for (int i = 0; i < sparkN; i++)
            {
                Vec3 d = RandomUnitSphere(rng);
                double spd = (42.0 + rng.NextDouble() * 115.0) * scale;
                particles.Add(new SimParticle
                {
                    Pos = worldPos,
                    Vel = d * spd,
                    Age = 0,
                    Lifetime = 1.1 + rng.NextDouble() * 1.4,
                    SizeStart = 3.2f * System.Math.Min(2.4f, scale),
                    SizeEnd = 0.8f,
                    Stretch = 0.45f,
                    R0 = 1.0f, G0 = 0.88f, B0 = 0.45f,
                    R1 = 1.0f, G1 = 0.30f, B1 = 0.04f,
                    AlphaStart = 0.96f,
                    CoreWhite = 0.95f
                });
            }

            if (addRing)
            {
                shockRings.Add(new SimShockRing
                {
                    Center = worldPos,
                    Axis = RandomUnitSphere(rng).Normalized(),
                    Age = 0,
                    Lifetime = isMega ? 1.85 : 0.85,
                    RadiusStart = 6.0f * scale,
                    RadiusEnd = (isMega ? 145.0f : 55.0f) * scale,
                    Thickness = isMega ? 8.5f : 3.5f,
                    R = 1.00f, G = isMega ? 0.68f : 0.48f, B = isMega ? 0.24f : 0.14f
                });
            }
            flashEnergy = System.Math.Max(flashEnergy, isMega ? 0.95 : 0.35);
        }

        // Track Valkyrie continuous world kinematics cleanly across all 4 acts
        Vec3 valkPos = new(railWorldX, EvalDeckWorldY(parkZWorld0, 0.0) + 1.68 / deckCos, parkZWorld0);
        Vec3 valkVel = Vec3.Zero;
        double valkYaw = 0.0, valkPitch = deckPitchDeg, valkRoll = 0.0;
        double flightSpeed = 0.0;

        for (int f = 0; f < totalFrames; f++)
        {
            double t = f * dt;

            // Advance capital ships smoothly
            atlasPos += atlasVel * dt;
            atlas.WorldTransform = Mat4.Translation(atlasPos) * Mat4.Scale(new Vec3(CapitalScale, CapitalScale, CapitalScale));
            atlas.EnginePulsePhase = (float)(t * 3.8);

            kirov.WorldPosition += kirov.WorldVelocity * dt;
            kirov.WorldTransform = Mat4.Translation(kirov.WorldPosition)
                * Mat4.RotationY(180.0)
                * Mat4.Scale(new Vec3(CapitalScale, CapitalScale, CapitalScale));
            kirov.EnginePulsePhase = (float)(t * 4.4);
            KirovShipRig.StepBreakup(kirovDmg, dt);

            // =================================================================
            // TRIGGER SCORED WAV-LIBRARY AUDIO CUES
            // =================================================================
            if (!emittedAmbience)
            {
                emittedAmbience = true;
                _audioEvents.Add(new FilmAudioEvent(0.0, FilmAudioEventKind.HangarAmbienceBed, 0.85f, 0.0f, 1.0f, tDoorStart + 0.5));
                _audioEvents.Add(new FilmAudioEvent(1.2 * sDur, FilmAudioEventKind.HeadlightRelayClick, 0.72f, -0.15f, 1.05f, 0.18));
                _audioEvents.Add(new FilmAudioEvent(2.8 * sDur, FilmAudioEventKind.HeadlightRelayClick, 0.78f,  0.15f, 0.96f, 0.18));
                _audioEvents.Add(new FilmAudioEvent(4.1 * sDur, FilmAudioEventKind.RadarTrackPing,      0.60f,  0.0f,  1.10f, 0.25));
            }
            if (!emittedIntakeSpool && t >= tIntakeStart)
            {
                emittedIntakeSpool = true;
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.TurbineSpoolUp, 0.90f, 0.0f, 1.08f, tNozzleStart - tIntakeStart + 0.6));
            }
            if (!emittedNozzleServo && t >= tNozzleStart)
            {
                emittedNozzleServo = true;
                _audioEvents.Add(new FilmAudioEvent(t + 0.4 * sDur, FilmAudioEventKind.NozzleGimbalServo, 0.85f, -0.18f, 1.0f, 1.2));
                _audioEvents.Add(new FilmAudioEvent(t + 1.8 * sDur, FilmAudioEventKind.NozzleGimbalServo, 0.82f,  0.18f, 0.94f, 1.1));
            }
            if (!emittedCanopyClose && t >= tCanopyPull + 0.9 * sDur)
            {
                emittedCanopyClose = true;
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.CanopySealServo, 0.92f, 0.0f, 0.96f, 1.65));
            }
            if (!emittedDoorOpen && t >= tDoorStart)
            {
                emittedDoorOpen = true;
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.HangarBlastDoorOpen, 0.95f, 0.0f, 1.0f, tLaunchStart - tDoorStart + 0.5));
            }
            if (!emittedAfterburner && t >= tLaunchStart)
            {
                emittedAfterburner = true;
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.JetAfterburnerIgnite, 0.96f, 0.0f, 1.0f, 1.45));
                _audioEvents.Add(new FilmAudioEvent(t + 0.65 * sDur, FilmAudioEventKind.SonicFlybyWhoosh, 0.88f, 0.1f, 1.06f, 2.2, EngineSoundProfile.SmallSuperiorityXW, Prefer3DStereoFlyby: true));
            }
            if (!emittedGearRetract && t >= tLipClear)
            {
                emittedGearRetract = true;
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.GearAndWingFoldServo, 0.90f, 0.0f, 1.0f, 1.8));
            }
            if (!emittedKirovFlyby && t >= tZoomReveal + 0.8 * sDur)
            {
                emittedKirovFlyby = true;
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.SonicFlybyWhoosh, 0.72f, 0.2f, 0.94f, 2.6, EngineSoundProfile.CapitalWarshipCort, Prefer3DStereoFlyby: true));
            }

            // =================================================================
            // VALKYRIE PREFLIGHT ARTICULATION, LAUNCH & COMBAT MANEUVERS
            // =================================================================
            var valkPose = new ValkyrieRigPose
            {
                ExhaustMode = EngineExhaustMode.SpaceParticles,
                CanopyOpen01 = 1.0,
                GearDeploy01 = 1.0,
                GearDoorsOpen01 = 1.0,
                EngineWarmup01 = 0.0f,
                Throttle01 = 0.0f,
                Afterburner01 = 0.0f
            };
            valkPose.ApocalypseMounted[0] = !firedTorp1;
            valkPose.ApocalypseMounted[1] = !firedTorp2;

            double rotorRpmDegPerSec = 0.0;

            if (t < tDoorStart)
            {
                // Parked on carrier bow deck rail
                double parkZ = parkZWorld0 + atlasPos.Z;
                valkPos = new Vec3(railWorldX, EvalDeckWorldY(parkZ, atlasPos.Z) + 1.68 / deckCos, parkZ);
                valkVel = atlasVel;
                valkPitch = deckPitchDeg;
                valkYaw = 0.0;
                valkRoll = 0.0;

                if (t < tIntakeStart)
                {
                    // Act 1A: Seated pilot head scanning left/down/right/HUD + hands moving between HOTAS & consoles
                    double u = t / System.Math.Max(0.1, tIntakeStart);
                    valkPose.PilotHeadYawDeg = 28.0 * System.Math.Sin(u * System.Math.PI * 2.4 + 0.4);
                    valkPose.PilotHeadPitchDeg = -10.0 + 12.0 * System.Math.Sin(u * System.Math.PI * 3.1 + 0.5);
                    valkPose.PilotLeftHandPitchDeg = -18.0 * (0.5 + 0.5 * System.Math.Sin(u * System.Math.PI * 3.8));
                    valkPose.PilotLeftHandYawDeg = 16.0 * System.Math.Sin(u * System.Math.PI * 2.2);
                    valkPose.PilotRightHandPitchDeg = -15.0 * (0.5 + 0.5 * System.Math.Cos(u * System.Math.PI * 3.4));
                    valkPose.PilotRightHandYawDeg = -14.0 * System.Math.Sin(u * System.Math.PI * 2.6);
                }
                else if (t < tNozzleStart)
                {
                    // Act 1B: Intake turbine spins up smoothly 0 -> high-speed RPM!
                    double u = Smooth01((t - tIntakeStart) / System.Math.Max(0.1, tNozzleStart - tIntakeStart));
                    rotorRpmDegPerSec = u * 2880.0;
                    valkPose.Throttle01 = (float)(0.28 * u);
                    valkPose.PilotHeadYawDeg = -6.0;
                    valkPose.PilotLeftHandPitchDeg = -8.0 * u; // advances throttle forward!
                }
                else if (t < tCanopyPull)
                {
                    // Act 1C: Rear nozzles glow up from cold metal -> luminous core and shift/gimbal!
                    double u = Smooth01((t - tNozzleStart) / System.Math.Max(0.1, tCanopyPull - tNozzleStart));
                    rotorRpmDegPerSec = 2880.0 + 1200.0 * u;
                    valkPose.EngineWarmup01 = (float)u;
                    valkPose.Throttle01 = (float)(0.28 + 0.25 * u);

                    double gPhase = (t - tNozzleStart) / System.Math.Max(0.1, tCanopyPull - tNozzleStart);
                    double env = System.Math.Sin(gPhase * System.Math.PI);
                    valkPose.NozzleLeftPitchDeg  =  17.0 * System.Math.Sin(gPhase * System.Math.PI * 1.55) * env;
                    valkPose.NozzleRightPitchDeg = -15.0 * System.Math.Sin(gPhase * System.Math.PI * 1.55) * env;
                    valkPose.NozzleLeftYawDeg    =  13.0 * System.Math.Sin(gPhase * System.Math.PI * 2.3 + 0.4) * env;
                    valkPose.NozzleRightYawDeg   = -13.0 * System.Math.Sin(gPhase * System.Math.PI * 2.3 + 0.4) * env;
                }
                else
                {
                    // Act 1D: Pull-out + sliding canopy seals shut flush against rear armor hump
                    double u = Smooth01((t - tCanopyPull) / System.Math.Max(0.1, tDoorStart - tCanopyPull));
                    rotorRpmDegPerSec = 4080.0;
                    valkPose.EngineWarmup01 = 1.0f;
                    valkPose.Throttle01 = 0.52f;
                    valkPose.CanopyOpen01 = 1.0 - Smooth01((u - 0.15) / 0.65);
                }
            }
            else
            {
                // Doors open cleanly -> catapult roll -> deep-space intercept -> veer off!
                valkPose.CanopyOpen01 = 0.0;
                valkPose.EngineWarmup01 = 1.0f;
                atlas.BowDoorOpen01 = Smooth01((t - tDoorStart) / System.Math.Max(0.1, tLaunchStart - tDoorStart - 0.4 * sDur));

                if (t < tLaunchStart)
                {
                    double parkZ = parkZWorld0 + atlasPos.Z;
                    valkPos = new Vec3(railWorldX, EvalDeckWorldY(parkZ, atlasPos.Z) + 1.68 / deckCos, parkZ);
                    valkVel = atlasVel;
                    valkPitch = deckPitchDeg;
                    valkPose.Throttle01 = 0.62f;
                    rotorRpmDegPerSec = 4400.0;
                }
                else if (t < tLipClear)
                {
                    // Catapult launch acceleration down bow deck to bow lip (Z_atlas = 61.2 -> 304 m)
                    double u = (t - tLaunchStart) / System.Math.Max(0.1, tLipClear - tLaunchStart);
                    double ease = u * u;
                    double bowLipZ = deckZEndAtlas * CapitalScale + atlasPos.Z;
                    double z = parkZWorld0 + (bowLipZ - parkZWorld0) * ease;
                    valkPos = new Vec3(railWorldX, EvalDeckWorldY(z, atlasPos.Z) + 1.68 / deckCos, z);
                    flightSpeed = 95.0 * u;
                    valkVel = new Vec3(0, -10.0, flightSpeed);
                    valkPitch = deckPitchDeg;
                    valkPose.Throttle01 = 1.0f;
                    valkPose.Afterburner01 = 0.85f;
                    rotorRpmDegPerSec = 6800.0;
                }
                else if (t < tVeerOff)
                {
                    // Space intercept toward Kirov, retracting gear immediately off deck!
                    double gearU = Smooth01((t - tLipClear) / System.Math.Max(0.1, tGearUpEnd - tLipClear));
                    valkPose.GearDeploy01 = 1.0 - System.Math.Clamp(gearU * 1.18, 0.0, 1.0);
                    valkPose.GearDoorsOpen01 = 1.0 - Smooth01((gearU - 0.55) / 0.45);
                    valkPose.Throttle01 = 1.0f;
                    valkPose.Afterburner01 = 0.90f;
                    rotorRpmDegPerSec = 7600.0;

                    double uFly = Smooth01((t - tLipClear) / System.Math.Max(0.1, tVeerOff - tLipClear));
                    double riseU = Smooth01((t - tLipClear) / (3.2 * sDur));
                    Vec3 aimTarget = kirov.WorldPosition + new Vec3(-42.0, 18.0, -440.0);
                    Vec3 startP = new(railWorldX, EvalDeckWorldY(deckZEndAtlas * CapitalScale, 0) + 1.68, deckZEndAtlas * CapitalScale);
                    valkPos = Lerp(startP, aimTarget, uFly) + new Vec3(0.0, 18.0 * System.Math.Sin(riseU * System.Math.PI), 0.0);
                    valkPitch = deckPitchDeg * (1.0 - riseU) + (-3.5) * riseU;
                    valkYaw = 6.5 * uFly;
                    valkRoll = -14.0 * System.Math.Sin(uFly * System.Math.PI);
                    valkVel = (aimTarget - startP).Normalized() * 115.0;
                }
                else
                {
                    // Sharp evasive break left & upward away from Kirov firing arcs!
                    valkPose.GearDeploy01 = 0.0;
                    valkPose.GearDoorsOpen01 = 0.0;
                    valkPose.Throttle01 = 1.0f;
                    valkPose.Afterburner01 = 1.0f;
                    rotorRpmDegPerSec = 8200.0;

                    double uv = (t - tVeerOff) / System.Math.Max(0.1, duration - tVeerOff);
                    double turn = Smooth01(uv / 0.45);
                    valkYaw = 6.5 + 76.0 * turn;
                    valkPitch = -3.5 - 24.0 * turn;
                    valkRoll = 56.0 * System.Math.Sin(System.Math.Min(1.0, uv / 0.55) * System.Math.PI * 0.85);
                    Vec3 dir = new(System.Math.Sin(valkYaw * System.Math.PI / 180.0), 0.34 * turn, System.Math.Cos(valkYaw * System.Math.PI / 180.0));
                    valkVel = dir.Normalized() * 125.0;
                    valkPos += valkVel * dt;
                }
            }

            turbineAngleDeg += rotorRpmDegPerSec * dt;
            valkPose.Position = valkPos;
            valkPose.Velocity = valkVel;
            valkPose.YawDeg = valkYaw;
            valkPose.PitchDeg = valkPitch;
            valkPose.RollDeg = valkRoll;
            valkPose.TurbineSpinAngleDeg = turbineAngleDeg;

            // =================================================================
            // HERO APOCALYPSE TORPEDO SALVO & NOSE-FIRST TERMINAL TRACKING
            // =================================================================
            Vec3 impactTarget = kirov.WorldTransform.TransformPoint(KirovShipRig.KirovMidshipCenterLocal);

            if (!firedTorp1 && t >= tTorp1Fire)
            {
                firedTorp1 = true;
                Vec3 p0 = new(ValkyrieFighterRig.ComputeApocalypseStationWorldMatrix(valkPose, 0).M03,
                              ValkyrieFighterRig.ComputeApocalypseStationWorldMatrix(valkPose, 0).M13,
                              ValkyrieFighterRig.ComputeApocalypseStationWorldMatrix(valkPose, 0).M23);
                activeTorps.Add(new ActiveTorpedo { StationIndex = 0, Pos = p0, Vel = valkVel + new Vec3(0, -4, 42), LaunchedAt = t });
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.TorpedoProtonLaunch, 1.0f, 0.25f, 1.0f, 1.35));
            }
            if (!firedTorp2 && t >= tTorp2Fire)
            {
                firedTorp2 = true;
                Vec3 p1 = new(ValkyrieFighterRig.ComputeApocalypseStationWorldMatrix(valkPose, 1).M03,
                              ValkyrieFighterRig.ComputeApocalypseStationWorldMatrix(valkPose, 1).M13,
                              ValkyrieFighterRig.ComputeApocalypseStationWorldMatrix(valkPose, 1).M23);
                activeTorps.Add(new ActiveTorpedo { StationIndex = 1, Pos = p1, Vel = valkVel + new Vec3(0, -4, 42), LaunchedAt = t });
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.TorpedoProtonLaunch, 1.0f, -0.25f, 0.96f, 1.35));
            }
            if (!didVeerFlyby && t >= tVeerOff + 0.35 * sDur)
            {
                didVeerFlyby = true;
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.SonicFlybyWhoosh, 0.85f, 0.35f, 1.12f, 2.0, EngineSoundProfile.SmallSuperiorityXW, Prefer3DStereoFlyby: true));
            }

            // Guide torpedoes cleanly to dead-center impact on Kirov's spine!
            foreach (var torp in activeTorps)
            {
                if (torp.Impacted) continue;
                double tGoal = torp.StationIndex == 0 ? tHit1 : tHit2;
                double rem = System.Math.Max(dt, tGoal - t);
                Vec3 toGoal = impactTarget - torp.Pos;
                Vec3 desiredVel = toGoal / rem;
                torp.Vel = torp.Vel * 0.65 + desiredVel * 0.35;
                if (torp.Vel.Length < 110.0)
                    torp.Vel = toGoal.Normalized() * 110.0;
                torp.Pos += torp.Vel * dt;
            }

            // Kirov desperate pulse laser defense vs racing torpedoes
            if (t >= tKirovFire && t < tHit1 - 0.12 * sDur && activeTorps.Count > 0 && t >= nextLaserTime)
            {
                nextLaserTime += 0.085 * sDur;
                var aimTorp = activeTorps[laserIdx % activeTorps.Count];
                Vec3 muzLocal = KirovShipRig.KirovPulseLaserMuzzlesLocal[laserIdx % KirovShipRig.KirovPulseLaserMuzzlesLocal.Length];
                Vec3 muzWorld = kirov.WorldTransform.TransformPoint(muzLocal);
                Vec3 missVec = new((laserIdx % 2 == 0 ? 1 : -1) * (10.0 + rng.NextDouble() * 8.0), (rng.NextDouble() - 0.5) * 12.0, 0.0);
                Vec3 dir = (aimTorp.Pos + missVec - muzWorld).Normalized();
                bool isCyan = (laserIdx % 2) == 0;
                defenseBeams.Add(new DefenseBeam
                {
                    Start = muzWorld,
                    End = muzWorld + dir * 280.0,
                    BornAt = t,
                    Duration = 0.28,
                    R = isCyan ? 0.18f : 1.00f,
                    G = isCyan ? 0.96f : 0.28f,
                    B = isCyan ? 1.00f : 0.16f
                });
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.KirovPulseLaserFire, 0.84f, (float)((laserIdx % 2 == 0 ? 1 : -1) * 0.32f), 1.0f, 0.65));
                laserIdx++;
            }

            // Apocalypse Impact #1 -> Kirov core overload!
            if (!didImpact1 && t >= tHit1)
            {
                didImpact1 = true;
                if (activeTorps.Count > 0) activeTorps[0].Impacted = true;
                kirovDmg.HullCharred01 = 0.45f;
                kirovDmg.OverloadGlow01 = 0.85f;
                SpawnExplosionBurst(impactTarget + new Vec3(0, 8, 12), 1.9f, addRing: true, isMega: false);
                camShake.AddExplosionShockwave(t, impactTarget, 5.5, 1.35, Config.Seed + 41);
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.HullImpactHit, 1.0f, 0.1f, 0.88f, 1.4));
            }

            // Apocalypse Impact #2 -> KABOOM! BIGGEST EXPLOSION EVER! All 11 Kirov sections shatter!
            if (!didImpact2 && t >= tHit2)
            {
                didImpact2 = true;
                if (activeTorps.Count > 1) activeTorps[1].Impacted = true;
                KirovShipRig.TriggerCataclysmicBreakup(kirovDmg, kirov.WorldTransform, CapitalScale, impactTarget, kirov.WorldVelocity, rng);

                SpawnExplosionBurst(impactTarget, 3.6f, addRing: true, isMega: true);
                SpawnExplosionBurst(impactTarget + new Vec3(-35, 18, -45), 2.5f, addRing: true, isMega: true);
                SpawnExplosionBurst(impactTarget + new Vec3(40, -14, 48), 2.4f, addRing: true, isMega: true);
                // Colossal thermonuclear double shock rings (broad, camera-facing glowing plasma rings)
                shockRings.Add(new SimShockRing
                {
                    Center = impactTarget,
                    Axis = new Vec3(-0.62, 0.32, -0.71).Normalized(),
                    Age = 0,
                    Lifetime = 2.45,
                    RadiusStart = 24.0f,
                    RadiusEnd = 340.0f,
                    Thickness = 32.0f,
                    R = 1.0f, G = 0.78f, B = 0.28f
                });
                shockRings.Add(new SimShockRing
                {
                    Center = impactTarget,
                    Axis = new Vec3(-0.35, 0.68, -0.64).Normalized(),
                    Age = 0,
                    Lifetime = 2.15,
                    RadiusStart = 18.0f,
                    RadiusEnd = 270.0f,
                    Thickness = 26.0f,
                    R = 1.0f, G = 0.42f, B = 0.10f
                });

                camShake.AddExplosionShockwave(t, impactTarget, 16.0, 2.8, Config.Seed + 99);
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.NuclearSuperDetonation, 1.0f, 0.0f, 0.92f, System.Math.Max(4.2, duration - t - 0.15)));
            }

            // Trailing smoke & fire behind shattering Kirov warship sections
            if (kirovDmg.IsBrokenUp && f % 2 == 0)
            {
                foreach (var sec in kirovDmg.BrokenSections)
                {
                    if ((t - tHit2) < 4.5 && rng.NextDouble() < 0.75)
                    {
                        particles.Add(new SimParticle
                        {
                            Pos = sec.Pos + RandomUnitSphere(rng) * 8.0,
                            Vel = sec.Vel * 0.25 + RandomUnitSphere(rng) * 6.0,
                            Age = 0,
                            Lifetime = 1.8 + rng.NextDouble() * 1.4,
                            SizeStart = 12.0f,
                            SizeEnd = 32.0f,
                            R0 = 0.16f, G0 = 0.13f, B0 = 0.12f,
                            R1 = 0.07f, G1 = 0.07f, B1 = 0.08f,
                            AlphaStart = 0.48f,
                            IsAlphaBlended = true
                        });
                    }
                    if ((t - tHit2) < 3.4)
                    {
                        particles.Add(new SimParticle
                        {
                            Pos = sec.Pos + RandomUnitSphere(rng) * 6.0,
                            Vel = sec.Vel * 0.4 + RandomUnitSphere(rng) * 10.0,
                            Age = 0,
                            Lifetime = 0.45 + rng.NextDouble() * 0.40,
                            SizeStart = 13.5f,
                            SizeEnd = 3.5f,
                            Stretch = 0.1f,
                            R0 = 1.0f, G0 = 0.76f, B0 = 0.26f,
                            R1 = 0.92f, G1 = 0.18f, B1 = 0.02f,
                            AlphaStart = 0.90f,
                            CoreWhite = 0.75f
                        });
                    }
                }
            }

            // Advance active particles & shock rings
            for (int i = particles.Count - 1; i >= 0; i--)
            {
                var p = particles[i];
                p.Age += dt;
                if (p.Age >= p.Lifetime) { particles.RemoveAt(i); continue; }
                p.Pos += p.Vel * dt;
            }
            for (int i = shockRings.Count - 1; i >= 0; i--)
            {
                shockRings[i].Age += dt;
                if (shockRings[i].Age >= shockRings[i].Lifetime) shockRings.RemoveAt(i);
            }

            // =================================================================
            // CINEMATOGRAPHY CAMERA CHOREOGRAPHY
            // =================================================================
            var rawCam = ComputeCameraForTime(
                t, valkPose, valkPos, valkVel, atlasPos, kirov.WorldPosition, activeTorps, impactTarget,
                tIntakeStart, tNozzleStart, tCanopyPull, tDoorStart, tLaunchStart, tZoomReveal, tAttackRun, tVeerOff, tKirovFire, tHit1, tHit2,
                flashEnergy);
            var cam = camShake.Apply(rawCam, t);
            flashEnergy = System.Math.Max(0.0, flashEnergy - dt * 1.15);

            var frame = new FilmFrameState
            {
                TimeSeconds = t,
                FrameIndex = f,
                Camera = cam,
                HudCaption = BuildCaption(t, tIntakeStart, tNozzleStart, tCanopyPull, tDoorStart, tLaunchStart, tZoomReveal, tAttackRun, tKirovFire, tHit1, tHit2)
            };

            // Emit Atlas Class Carrier, Kirov Class Destroyer & Valkyrie
            AtlasCarrierRig.EmitActorDrawCalls(atlas, frame.Meshes);
            KirovShipRig.EmitIntoFrame(frame, kirov, kirovDmg, t, rng);
            _valkyrieRig.EmitIntoFrame(frame, valkPose, t, rng);

            // Hangar bay interior theatrical lighting during preflight & launch inside Atlas Bow Bay #1
            if (t < tLaunchStart + 2.5 * sDur)
            {
                Mat4 bm = ValkyrieFighterRig.BuildFighterWorldMatrix(valkPose);
                frame.DynamicLights.Add(new VfxPointLight(bm.TransformPoint(new Vec3(0.0, 4.8, -1.2)), 1.00f, 0.94f, 0.84f, 5.5f, 32.0f));
                frame.DynamicLights.Add(new VfxPointLight(bm.TransformPoint(new Vec3(0.0, -0.58, -1.15)), 0.88f, 0.94f, 1.00f, 3.2f, 12.0f));
                frame.DynamicLights.Add(new VfxPointLight(bm.TransformPoint(new Vec3(0.0, 2.2, -9.8)), 1.00f, 0.82f, 0.62f, 5.0f, 24.0f));
            }

            // Emit free-flying Apocalypse nuclear torpedoes (strictly nose-first along velocity!)
            foreach (var torp in activeTorps)
            {
                if (torp.Impacted) continue;
                Vec3 fwd = torp.Vel.LengthSquared > 1e-4 ? torp.Vel.Normalized() : Vec3.UnitZ;
                Vec3 right = Vec3.Cross(Vec3.UnitY, fwd);
                if (right.LengthSquared < 1e-6) right = Vec3.UnitX;
                else right = right.Normalized();
                Vec3 up = Vec3.Cross(fwd, right).Normalized();
                Mat4 tm = Mat4.FromBasis(torp.Pos, right, up, fwd);
                frame.Meshes.Add(new MeshDrawCall(ValkyrieFighterRig.AssetApocalypse, tm));

                // Luminous cyan-amber nuclear booster plume behind torpedo
                Vec3 noz = torp.Pos - fwd * 2.05;
                frame.Beams.Add(new VfxBeam(noz, noz - fwd * (8.5 + rng.NextDouble() * 4.5), 0.42f, 0.08f, 0.35f, 0.92f, 1.00f, 0.95f, 0.92f));
                frame.Particles.Add(new VfxParticle(noz - fwd * (2.5 + rng.NextDouble() * 4.0), torp.Vel * 0.15 - fwd * 25.0,
                    (float)(1.4 + rng.NextDouble() * 0.9), 0.15f, 0.35f, 0.88f, 1.00f, 0.90f, 0.88f));
                frame.DynamicLights.Add(new VfxPointLight(noz, 0.35f, 0.90f, 1.00f, 6.5f, 24.0f));
            }

            // Kirov pulse-laser beams & muzzle flashes
            for (int i = defenseBeams.Count - 1; i >= 0; i--)
            {
                var db = defenseBeams[i];
                double age = t - db.BornAt;
                if (age > db.Duration) { defenseBeams.RemoveAt(i); continue; }
                float alpha = (float)(1.0 - age / db.Duration);
                frame.Beams.Add(new VfxBeam(db.Start, db.End, 2.35f, 1.45f, db.R, db.G, db.B, 0.98f * alpha, 0.95f));
            }

            // Flash point lights during nuclear impact
            if (flashEnergy > 0.04)
                frame.DynamicLights.Add(new VfxPointLight(impactTarget, 1.0f, 0.72f, 0.28f, (float)(42.0 * flashEnergy), 420.0f));

            foreach (var p in particles)
            {
                float u = (float)(p.Age / p.Lifetime);
                float sz = p.SizeStart + (p.SizeEnd - p.SizeStart) * u;
                float alpha = p.IsAlphaBlended
                    ? p.AlphaStart * MathF.Sin(MathF.Min(1f, u * 4f) * MathF.PI * 0.5f) * (1f - u)
                    : p.AlphaStart * (1f - u * u);
                frame.Particles.Add(new VfxParticle(
                    p.Pos, p.Vel, sz, p.Stretch,
                    p.R0 + (p.R1 - p.R0) * u,
                    p.G0 + (p.G1 - p.G0) * u,
                    p.B0 + (p.B1 - p.B0) * u,
                    MathF.Max(0f, alpha),
                    p.CoreWhite * (1f - u),
                    p.IsAlphaBlended));
            }

            foreach (var r in shockRings)
            {
                float u = (float)(r.Age / r.Lifetime);
                float rad = r.RadiusStart + (r.RadiusEnd - r.RadiusStart) * MathF.Sqrt(u);
                frame.ShockRings.Add(new VfxShockRing(r.Center, r.Axis, rad, r.Thickness * (1f - u * 0.45f), r.R, r.G, r.B, (1f - u) * 0.95f));
            }

            _frames.Add(frame);

            EngineSoundProfile engProf = (t >= tZoomReveal && t < tAttackRun)
                ? EngineSoundProfile.CapitalWarshipCort
                : EngineSoundProfile.SmallSuperiorityXW;
            float prox = (t >= tIntakeStart && !didImpact2) ? (t < tDoorStart ? 0.55f : 0.85f) : 0.25f;
            _audioTelemetry.Add(new FilmAudioTelemetry(
                TimeSeconds: t,
                EngineThrottle: valkPose.Throttle01,
                EngineAcceleration01: valkPose.Afterburner01 * 0.75f,
                EnginePulseRateHz: 6.0f + valkPose.Throttle01 * 14.0f,
                EngineCameraProximity: prox,
                EngineStereoPan: 0f,
                SpinalMacCharge01: kirovDmg.OverloadGlow01,
                ActiveMissilesCount: activeTorps.Count(x => !x.Impacted),
                EngineProfile: engProf));
        }
    }

    private static FilmCameraState ComputeCameraForTime(
        double t,
        ValkyrieRigPose valkPose,
        Vec3 valkPos, Vec3 valkVel, Vec3 atlasPos, Vec3 kirovPos,
        List<ActiveTorpedo> torps, Vec3 impactTarget,
        double tIntakeStart, double tNozzleStart, double tCanopyPull, double tDoorStart,
        double tLaunchStart, double tZoomReveal, double tAttackRun, double tVeerOff,
        double tKirovFire, double tHit1, double tHit2,
        double flashEnergy)
    {
        float expBoost = 1.0f + (float)(flashEnergy * 0.95);
        float flash = (float)System.Math.Clamp(flashEnergy, 0.0, 0.94);
        Mat4 bodyWorld = ValkyrieFighterRig.BuildFighterWorldMatrix(valkPose);

        if (t < tIntakeStart)
        {
            // Act 1A: Tight front-3/4 cockpit preflight shot — helmet visor, head turns & both hands on controls
            double u = t / System.Math.Max(0.1, tIntakeStart);
            Vec3 eye = bodyWorld.TransformPoint(new Vec3(1.25 - u * 0.45, 2.15, -1.05 - u * 0.35));
            Vec3 tgt = bodyWorld.TransformPoint(new Vec3(0.0, 1.38, -1.78));
            return new FilmCameraState(eye, tgt, Vec3.UnitY, 40.0);
        }
        if (t < tNozzleStart)
        {
            // Act 1B: Dramatic low closeup cleanly past nose gear straight into F-16 belly intake & spinning turbine
            double u = (t - tIntakeStart) / System.Math.Max(0.1, tNozzleStart - tIntakeStart);
            Vec3 eye = bodyWorld.TransformPoint(new Vec3(0.58 - u * 1.16, -0.82, -0.72));
            Vec3 tgt = bodyWorld.TransformPoint(new Vec3(0.0, -0.54, -2.35));
            return new FilmCameraState(eye, tgt, Vec3.UnitY, 36.0);
        }
        if (t < tCanopyPull)
        {
            // Act 1C: Dramatic aft closeup on gen-5 nozzles warming up and vectoring
            double u = (t - tNozzleStart) / System.Math.Max(0.1, tCanopyPull - tNozzleStart);
            Vec3 eye = bodyWorld.TransformPoint(new Vec3(-3.0 + u * 6.0, 1.35, -12.6));
            Vec3 tgt = bodyWorld.TransformPoint(new Vec3(0.0, 0.92, -7.96));
            return new FilmCameraState(eye, tgt, Vec3.UnitY, 42.0);
        }
        if (t < tDoorStart)
        {
            // Act 1D: Pull-out to full Valkyrie inside closed bay as canopy closes
            double u = Smooth01((t - tCanopyPull) / System.Math.Max(0.1, tDoorStart - tCanopyPull));
            Vec3 startEye = bodyWorld.TransformPoint(new Vec3(3.0, 1.35, -12.6));
            Vec3 endEye = valkPos + new Vec3(-13.8, 4.4, 11.8);
            Vec3 eye = Lerp(startEye, endEye, u);
            Vec3 tgt = valkPos + new Vec3(0.0, 1.5, -3.2);
            return new FilmCameraState(eye, tgt, Vec3.UnitY, 45.0);
        }
        if (t < tLaunchStart)
        {
            // Act 2A: Past Valkyrie's nose out through mid-retracting 12-slat Atlas garage door to deep space!
            double u = Smooth01((t - tDoorStart) / System.Math.Max(0.1, tLaunchStart - tDoorStart));
            Vec3 eye = valkPos + new Vec3(-12.0 - u * 1.8, 4.0, -16.5);
            Vec3 tgt = valkPos + new Vec3(-0.8, 9.8, 55.0);
            return new FilmCameraState(eye, tgt, Vec3.UnitY, 52.0);
        }
        if (t < tZoomReveal)
        {
            // Act 2B: Tracking Valkyrie catapulting off the bow deck & retracting gear
            double u = (t - tLaunchStart) / System.Math.Max(0.1, tZoomReveal - tLaunchStart);
            Vec3 eye = valkPos + new Vec3(-15.5 - u * 5.0, 3.8 + u * 4.5, 16.0 - u * 17.5);
            Vec3 tgt = valkPos + new Vec3(0.0, 1.0, -1.5);
            return new FilmCameraState(eye, tgt, Vec3.UnitY, 46.0);
        }
        if (t < tAttackRun)
        {
            // Act 2C: Sweeping zoom out framing FULL unescorted Atlas Carrier + advancing Kirov Class Destroyer!
            double u = Smooth01((t - tZoomReveal) / System.Math.Max(0.1, tAttackRun - tZoomReveal));
            Vec3 startEye = valkPos + new Vec3(-20.5, 8.3, -1.5);
            Vec3 wideEye = atlasPos + new Vec3(-520.0, 215.0, -310.0);
            Vec3 wideTgt = Lerp(valkPos, atlasPos + new Vec3(40.0, 28.0, 480.0), u);
            return new FilmCameraState(Lerp(startEye, wideEye, u), wideTgt, Vec3.UnitY, 52.0);
        }
        if (t < tKirovFire)
        {
            // Act 3: Hero attack run framing Valkyrie firing both Apocalypse nuclear torpedoes & banking away!
            double u = Smooth01((t - tAttackRun) / System.Math.Max(0.1, tKirovFire - tAttackRun));
            Vec3 eye = valkPos + new Vec3(-14.0 - u * 28.0, 5.5 + u * 12.0, 13.0 + u * 14.0);
            Vec3 tgt = u < 0.55
                ? valkPos + new Vec3(12.0, 0.0, 35.0)
                : Lerp(valkPos, kirovPos, 0.35);
            return new FilmCameraState(eye, tgt, Vec3.UnitY, 46.0);
        }
        if (t < tHit2)
        {
            // Act 4A: Clear high-3/4 corridor beside racing Apocalypse torpedoes + Kirov dorsal turrets firing pulse-laser volleys!
            Vec3 leadTorp = torps.FirstOrDefault(x => !x.Impacted)?.Pos ?? (impactTarget + new Vec3(-28, 12, -260));
            Vec3 toKirov = (impactTarget - leadTorp);
            toKirov = toKirov.LengthSquared > 1e-4 ? toKirov.Normalized() : Vec3.UnitZ;
            Vec3 eye = leadTorp - toKirov * 26.0 + new Vec3(-26.0, 14.0, 0.0);
            Vec3 tgt = Lerp(leadTorp, impactTarget, 0.24) + new Vec3(0.0, 3.0, 0.0);
            return new FilmCameraState(eye, tgt, Vec3.UnitY, 48.0, expBoost, flash);
        }

        // Act 4B: Colossal detonation orbit framing the shattering Kirov warship!
        double uBoom = (t - tHit2) / System.Math.Max(0.1, 6.0);
        Vec3 boomEye = impactTarget + new Vec3(
            -310.0 - 95.0 * uBoom,
            135.0 + 40.0 * System.Math.Sin(uBoom * 1.4),
            -260.0 - 65.0 * uBoom);
        return new FilmCameraState(boomEye, impactTarget, Vec3.UnitY, 50.0, expBoost, flash);
    }

    private static string BuildCaption(
        double t,
        double tIntakeStart, double tNozzleStart, double tCanopyPull, double tDoorStart,
        double tLaunchStart, double tZoomReveal, double tAttackRun, double tKirovFire,
        double tHit1, double tHit2)
    {
        if (t < tIntakeStart) return "ATLAS BOW BAY #1 // F-09 VALKYRIE PREFLIGHT — AVIONICS & CONTROLS CHECK";
        if (t < tNozzleStart) return "ATLAS BOW BAY #1 // BELLY INTAKE TURBINE SPOOL-UP";
        if (t < tCanopyPull)  return "ATLAS BOW BAY #1 // GEN-5 VECTORING NOZZLES WARMUP & GIMBAL CHECK";
        if (t < tDoorStart)   return "ATLAS BOW BAY #1 // CANOPY SEALED — READY FOR LAUNCH";
        if (t < tLaunchStart) return "ATLAS BOW BAY #1 // BLAST DOORS OPENING TO SPACE";
        if (t < tZoomReveal)  return "CATAPULT LAUNCH // GEAR RETRACT — INTERCEPTING HOSTILE CONTACT";
        if (t < tAttackRun)   return "WARNING // UNESCORTED ATLAS THREATENED BY KIROV CLASS DESTROYER";
        if (t < tKirovFire)   return "WEAPONS FREE // APOCALYPSE NUCLEAR TORPEDOES AWAY — BREAKING OFF";
        if (t < tHit2)        return "TERMINAL APPROACH // KIROV PULSE-LASER POINT DEFENSE ENGAGED";
        return                       "DIRECT NUCLEAR IMPACT // KIROV CLASS DESTROYER ANNIHILATED";
    }

    private static double Smooth01(double x)
    {
        double c = System.Math.Clamp(x, 0.0, 1.0);
        return c * c * (3.0 - 2.0 * c);
    }

    private static Vec3 Lerp(Vec3 a, Vec3 b, double t) => a + (b - a) * t;

    private static Vec3 RandomUnitSphere(Random rng)
    {
        double z = rng.NextDouble() * 2.0 - 1.0;
        double a = rng.NextDouble() * 2.0 * System.Math.PI;
        double r = System.Math.Sqrt(System.Math.Max(0.0, 1.0 - z * z));
        return new Vec3(r * System.Math.Cos(a), r * System.Math.Sin(a), z);
    }
}
