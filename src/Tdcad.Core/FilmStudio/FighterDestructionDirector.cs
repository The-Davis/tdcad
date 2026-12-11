using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Math;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Which aerospace fighter airframe to showcase &amp; destroy in <see cref="FighterDestructionDirector"/>.
/// </summary>
public enum FighterDestructionCraft
{
    Sabutai,
    Sparrowhawk,
    Piranha,
    Valkyrie
}

/// <summary>
/// Cinematic multi-stage mid-air destruction &amp; structural break-apart director for:
///  - **Sabutai Heavy OmniFighter** (`sabutai_explosion`)
///  - **SPR-H5 Sparrowhawk Interceptor** (`sparrowhawk_explosion`)
///  - **F-16 Piranha Superiority Fighter** (`piranha_explosion`)
///  - **F-09 Valkyrie Carrier Fighter** (`valkyrie_explosion`)
/// Chains overlapping WAV explosion samples from `Models/Audio/Explosions/` across the entire
/// breakup sequence while progressively shearing off wings, twin booms, canopies, ventral fins,
/// weapons/missiles, and snapping the fuselage into spinning molten halves + 3D debris chunks.
/// </summary>
public sealed class FighterDestructionDirector : IFilmDirector
{
    public static readonly FilmScenarioInfo SabutaiExplosionMetadata = new(
        "sabutai_explosion",
        "Sabutai [Destroy] — Mid-Air Break-Apart & Core Detonation",
        "Orbital strike shears Sabutai crescent wings, cockpit canopy, ventral fins & weapons before snapping the core in two with chained WAV explosions.",
        12.0);

    public static readonly FilmScenarioInfo SparrowhawkExplosionMetadata = new(
        "sparrowhawk_explosion",
        "Sparrowhawk [Destroy] — Boom Shear & Catastrophic Breakup",
        "Heavy intercept blows apart the Sparrowhawk's wings, cockpit canopy, twin nose booms and central tailfin core with chained WAV explosion audio.",
        12.0);

    public static readonly FilmScenarioInfo PiranhaExplosionMetadata = new(
        "piranha_explosion",
        "F-16 Piranha [Destroy] — Wing Separation & Core Breakup",
        "Anti-air intercept tears away the Piranha's forward-swept wings, Hound missiles and bubble canopy before detonating the aft thruster section with chained WAV audio.",
        12.0);

    public static readonly FilmScenarioInfo ValkyrieExplosionMetadata = new(
        "valkyrie_explosion",
        "F-09 Valkyrie [Destroy] — Gull-Wing Shear & Core Breakup",
        "Enemy intercept tears away the Valkyrie's gull wings, Apocalypse torpedoes, spinning F-16 intake turbine and canopy before snapping the core in two with chained WAV explosions.",
        12.0);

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

    private sealed class IncomingBolt
    {
        public Vec3 Pos, Vel;
        public double BornAt, HitAt;
        public float R, G, B;
    }

    public FilmScenarioInfo Info { get; }
    public FilmProjectConfig Config { get; }
    public FilmAssetLibrary Assets { get; }
    public LandscapeConfig? Landscape => null;
    public IReadOnlyList<FilmFrameState> Frames => _frames;
    public IReadOnlyList<FilmAudioEvent> AudioEvents => _audioEvents;
    public IReadOnlyList<FilmAudioTelemetry> AudioTelemetry => _audioTelemetry;

    private readonly FighterDestructionCraft _craft;
    private readonly SabutaiFighterRig? _sabutaiRig;
    private readonly SparrowhawkFighterRig? _sparrowhawkRig;
    private readonly PiranhaFighterRig? _piranhaRig;
    private readonly ValkyrieFighterRig? _valkyrieRig;

    private readonly List<FilmFrameState> _frames = [];
    private readonly List<FilmAudioEvent> _audioEvents = [];
    private readonly List<FilmAudioTelemetry> _audioTelemetry = [];

    public FighterDestructionDirector(
        FilmProjectConfig config,
        FighterDestructionCraft craft,
        FilmAssetLibrary? cachedAssets = null)
    {
        Config = config;
        _craft = craft;
        Info = craft switch
        {
            FighterDestructionCraft.Sabutai     => SabutaiExplosionMetadata,
            FighterDestructionCraft.Sparrowhawk => SparrowhawkExplosionMetadata,
            FighterDestructionCraft.Valkyrie    => ValkyrieExplosionMetadata,
            _                                   => PiranhaExplosionMetadata
        };

        string weaponsDir = FilmStudioRegistry.ResolveDefaultWeaponsDirectory(config.ModelBaseDirectory);
        switch (craft)
        {
            case FighterDestructionCraft.Sabutai:
            {
                string sabDir = ResolveDir(config.ModelBaseDirectory, SabutaiBuilder.FuselageSubmodelFileName,
                    FilmStudioRegistry.ResolveDefaultSabutaiModelDirectory);
                _sabutaiRig = new SabutaiFighterRig(sabDir, weaponsDir, cachedAssets);
                Assets = _sabutaiRig.Assets;
                break;
            }
            case FighterDestructionCraft.Sparrowhawk:
            {
                string spDir = ResolveDir(config.ModelBaseDirectory, SparrowhawkBuilder.FuselageSubmodelFileName,
                    FilmStudioRegistry.ResolveDefaultSparrowhawkModelDirectory);
                string piranhaDir = FilmStudioRegistry.ResolveDefaultPiranhaModelDirectory(config.ModelBaseDirectory);
                _sparrowhawkRig = new SparrowhawkFighterRig(spDir, weaponsDir, piranhaDir, cachedAssets);
                Assets = _sparrowhawkRig.Assets;
                break;
            }
            case FighterDestructionCraft.Valkyrie:
            {
                string valkDir = ResolveDir(config.ModelBaseDirectory, ValkyrieBodyBuilder.BodyFlightFileName,
                    FilmStudioRegistry.ResolveDefaultValkyrieModelDirectory);
                string piranhaDir = FilmStudioRegistry.ResolveDefaultPiranhaModelDirectory(config.ModelBaseDirectory);
                _valkyrieRig = new ValkyrieFighterRig(valkDir, weaponsDir, piranhaDir, null, cachedAssets);
                Assets = _valkyrieRig.Assets;
                break;
            }
            default:
            {
                string pirDir = ResolveDir(config.ModelBaseDirectory, "Piranha_Modernized.tdcad",
                    FilmStudioRegistry.ResolveDefaultPiranhaModelDirectory);
                _piranhaRig = new PiranhaFighterRig(pirDir, cachedAssets);
                Assets = _piranhaRig.Assets;
                break;
            }
        }

        SimulateAllFrames();
    }

    private static string ResolveDir(string configuredDir, string markerFile, Func<string?, string> fallbackResolver)
    {
        if (!string.IsNullOrWhiteSpace(configuredDir) && File.Exists(Path.Combine(configuredDir, markerFile)))
            return configuredDir;
        return fallbackResolver(configuredDir);
    }

    private Vec3 GetVisualCenterOffset() => _craft switch
    {
        FighterDestructionCraft.Sabutai     => new Vec3(0.0, 0.2,  0.3),
        FighterDestructionCraft.Sparrowhawk => new Vec3(0.0, 0.3,  0.4),
        FighterDestructionCraft.Valkyrie    => new Vec3(0.0, 0.45, -3.10),
        _                                   => new Vec3(0.0, 0.0, -4.4)
    };

    private void SimulateAllFrames()
    {
        var rng = new Random(Config.Seed ^ ((int)_craft * 0x1F2E3D4C + 0x51A7));
        int totalFrames = Config.TotalFrames;
        double duration = Config.DurationSeconds;
        double dt = 1.0 / System.Math.Max(1, Config.Fps);
        double scaleDur = duration / 12.0;

        // Key timeline beats scaled smoothly to any requested duration
        double tBoltStart  = 1.45 * scaleDur;
        double tPortHit    = 2.15 * scaleDur;
        double tCanopyBlow = 3.55 * scaleDur;
        double tStbdHit    = 4.65 * scaleDur;
        double tCoreHeat   = 6.15 * scaleDur;
        double tDetonate   = 6.85 * scaleDur;

        var breakup = new FighterBreakupState();
        var particles = new List<SimParticle>();
        var shockRings = new List<SimShockRing>();
        var bolts = new List<IncomingBolt>();
        var camShake = new CameraShakeRig();

        Vec3 centerOffset = GetVisualCenterOffset();
        Vec3 shipPos = Vec3.Zero;
        Vec3 shipVel = new(0, 0, 22.0);
        double roll = 12.0, pitch = -4.0, yaw = 0.0;
        double rollVel = -14.0, pitchVel = 2.0, yawVel = 3.5;

        bool firedBolts = false;
        bool didPortShear = false;
        bool didCanopyBlow = false;
        bool didStbdShear = false;
        bool startedCoreChain = false;
        bool didDetonate = false;
        EngineSoundProfile engineProfile = _craft switch
        {
            FighterDestructionCraft.Sabutai     => EngineSoundProfile.SmallHeavyAssaultAG,
            FighterDestructionCraft.Sparrowhawk => EngineSoundProfile.SmallInterceptorAW,
            FighterDestructionCraft.Valkyrie    => EngineSoundProfile.SmallSuperiorityXW,
            FighterDestructionCraft.Piranha     => EngineSoundProfile.SmallSuperiorityXW,
            _                                   => EngineSoundProfile.SmallSuperiorityXW
        };
        _audioEvents.Add(new FilmAudioEvent(
            0.15,
            FilmAudioEventKind.SonicFlybyWhoosh,
            0.65f,
            0.25f,
            1.0f,
            1.8,
            engineProfile,
            Prefer3DStereoFlyby: true));
        double flashEnergy = 0.0;

        // Precompute clean explosion + debris spawn helper
        void SpawnExplosionBurst(Vec3 worldPos, float scale, bool addRing, bool isMega, double tNow)
        {
            int fireN = (int)(26 * scale);
            int smokeN = (int)(18 * scale);
            int sparkN = (int)(24 * scale);

            for (int i = 0; i < fireN; i++)
            {
                Vec3 d = RandomUnitSphere(rng);
                double spd = (4.0 + rng.NextDouble() * 14.0) * scale;
                particles.Add(new SimParticle
                {
                    Pos = worldPos + d * (rng.NextDouble() * 0.9 * scale),
                    Vel = shipVel * 0.45 + d * spd,
                    Age = 0,
                    Lifetime = (0.45 + rng.NextDouble() * 0.55) * System.Math.Sqrt(scale),
                    SizeStart = (1.1f + (float)rng.NextDouble() * 1.4f) * scale,
                    SizeEnd = (3.4f + (float)rng.NextDouble() * 2.8f) * scale,
                    Stretch = 0.08f,
                    R0 = 1.00f, G0 = 0.88f, B0 = 0.38f,
                    R1 = 0.95f, G1 = 0.16f, B1 = 0.02f,
                    AlphaStart = 0.94f,
                    CoreWhite = isMega ? 0.96f : 0.78f
                });
            }

            for (int i = 0; i < smokeN; i++)
            {
                Vec3 d = RandomUnitSphere(rng);
                double spd = (2.2 + rng.NextDouble() * 7.5) * scale;
                float shade = 0.09f + (float)rng.NextDouble() * 0.10f;
                particles.Add(new SimParticle
                {
                    Pos = worldPos + d * (rng.NextDouble() * 1.2 * scale),
                    Vel = shipVel * 0.30 + d * spd,
                    Age = 0,
                    Lifetime = (1.8 + rng.NextDouble() * 1.9) * System.Math.Sqrt(scale),
                    SizeStart = (1.1f + (float)rng.NextDouble() * 0.9f) * scale,
                    SizeEnd = (2.2f + (float)rng.NextDouble() * 1.4f) * scale,
                    Stretch = 0f,
                    R0 = shade * 1.3f, G0 = shade * 1.15f, B0 = shade,
                    R1 = shade * 0.6f, G1 = shade * 0.6f, B1 = shade * 0.65f,
                    AlphaStart = 0.42f,
                    CoreWhite = 0f,
                    IsAlphaBlended = true
                });
            }

            for (int i = 0; i < sparkN; i++)
            {
                Vec3 d = RandomUnitSphere(rng);
                double spd = (12.0 + rng.NextDouble() * 32.0) * scale;
                particles.Add(new SimParticle
                {
                    Pos = worldPos,
                    Vel = shipVel * 0.35 + d * spd,
                    Age = 0,
                    Lifetime = 0.55 + rng.NextDouble() * 0.85,
                    SizeStart = 0.38f * System.Math.Min(2.2f, scale),
                    SizeEnd = 0.09f,
                    Stretch = 0.42f,
                    R0 = 1.0f, G0 = 0.84f, B0 = 0.38f,
                    R1 = 1.0f, G1 = 0.28f, B1 = 0.04f,
                    AlphaStart = 0.96f,
                    CoreWhite = 0.92f
                });
            }

            if (addRing)
            {
                shockRings.Add(new SimShockRing
                {
                    Center = worldPos,
                    Axis = RandomUnitSphere(rng).Normalized(),
                    Age = 0,
                    Lifetime = isMega ? 1.05 : 0.48,
                    RadiusStart = 0.8f * scale,
                    RadiusEnd = (isMega ? 19.5f : 6.8f) * scale,
                    Thickness = isMega ? 0.95f : 0.38f,
                    R = 1.00f, G = isMega ? 0.64f : 0.46f, B = isMega ? 0.22f : 0.12f
                });
            }

            flashEnergy = System.Math.Max(flashEnergy, isMega ? 0.78 : 0.18 * scale);
        }

        for (int f = 0; f < totalFrames; f++)
        {
            double t = f * dt;

            // Fighter flight kinematics -> spin out after port shear -> stall/coast after detonation
            if (t < tPortHit)
            {
                roll = 12.0 + System.Math.Sin(t * 1.4) * 18.0;
                pitch = -3.0 + System.Math.Sin(t * 0.9) * 4.0;
                yaw = System.Math.Sin(t * 0.7) * 5.0;
            }
            else if (t < tDetonate)
            {
                rollVel += (-58.0 * dt);
                pitchVel += (-9.0 * dt);
                roll += rollVel * dt;
                pitch += pitchVel * dt;
                yaw += yawVel * dt;
                shipVel = shipVel * (1.0 - 0.12 * dt);
            }
            else
            {
                shipVel = shipVel * (1.0 - 0.18 * dt);
            }

            shipPos += shipVel * dt;

            // Construct current pose for this aircraft
            var shipPoseBase = Mat4.Translation(shipPos) * Mat4.RotationY(yaw) * Mat4.RotationX(pitch) * Mat4.RotationZ(roll);
            Vec3 craftCenter = shipPoseBase.TransformPoint(centerOffset);

            var sabPose = new SabutaiRigPose
            {
                Position = shipPos, Velocity = shipVel,
                YawDeg = yaw, PitchDeg = pitch, RollDeg = roll,
                CanopyOpen01 = 0, VentralFinFold01 = 0, GearDeploy01 = 0,
                ExhaustMode = EngineExhaustMode.SpaceParticles,
                Throttle01 = breakup.PowerLevel01 * 0.92f
            };
            var spPose = new SparrowhawkRigPose
            {
                Position = shipPos, Velocity = shipVel,
                YawDeg = yaw, PitchDeg = pitch, RollDeg = roll,
                CanopyOpen01 = 0, SledGearDeploy01 = 0,
                ExhaustMode = EngineExhaustMode.SpaceParticles,
                Throttle01 = breakup.PowerLevel01 * 0.92f
            };
            var pirPose = new PiranhaRigPose
            {
                Position = shipPos, Velocity = shipVel,
                YawDeg = yaw, PitchDeg = pitch, RollDeg = roll,
                CanopyOpen01 = 0, WingAttackFold01 = 1.0, GearDeploy01 = 0, GearDoorsOpen01 = 0,
                ExhaustMode = EngineExhaustMode.SpaceParticles,
                Throttle01 = breakup.PowerLevel01 * 0.92f
            };
            var valkPose = new ValkyrieRigPose
            {
                Position = shipPos, Velocity = shipVel,
                YawDeg = yaw, PitchDeg = pitch, RollDeg = roll,
                CanopyOpen01 = 0, GearDeploy01 = 0, GearDoorsOpen01 = 0,
                ExhaustMode = EngineExhaustMode.SpaceParticles,
                Throttle01 = breakup.PowerLevel01 * 0.92f
            };

            // Stage 1b: Incoming enemy laser bolts converging onto port wing!
            if (!firedBolts && t >= tBoltStart)
            {
                firedBolts = true;
                Vec3 portHitFuture = shipPoseBase.TransformPoint(centerOffset + new Vec3(2.8, 0.2, 0.5)) + shipVel * (tPortHit - t);
                for (int b = 0; b < 3; b++)
                {
                    Vec3 startOff = new(34.0 + b * 4.5, 9.5 + (b - 1) * 3.0, 28.0 - b * 5.0);
                    Vec3 bStart = portHitFuture + startOff;
                    double hitAt = tPortHit - (2 - b) * 0.09;
                    bolts.Add(new IncomingBolt
                    {
                        Pos = bStart,
                        Vel = (portHitFuture - bStart) / System.Math.Max(0.15, hitAt - t),
                        BornAt = t,
                        HitAt = hitAt,
                        R = 1.0f, G = 0.25f, B = 0.14f
                    });
                }
            }

            // Stage 2a: Port wing & outer ordnance shear off!
            if (!didPortShear && t >= tPortHit)
            {
                didPortShear = true;
                breakup.HullCharred01 = 0.30f;
                breakup.PowerLevel01 = 0.72f;

                Vec3 blastPos = shipPoseBase.TransformPoint(centerOffset + new Vec3(2.8, 0.0, 0.0));
                SpawnExplosionBurst(blastPos, 1.45f, addRing: true, isMega: false, t);
                breakup.SpawnDebrisBurst(blastPos, shipVel, new Vec3(1.0, 0.4, -0.2), 10, 1.0, t, rng);
                camShake.AddExplosionShockwave(t, blastPos, 0.95, 1.25, Config.Seed + 11);

                _audioEvents.Add(new FilmAudioEvent(
                    t,
                    FilmAudioEventKind.FighterExplosionSmallChain,
                    Intensity: 0.95f,
                    Pan: 0.35f,
                    PitchScale: 1.0f,
                    DurationSeconds: System.Math.Max(1.6, tStbdHit - tPortHit + 0.35)));

                if (_craft == FighterDestructionCraft.Sabutai)
                {
                    breakup.DetachPart(SabutaiFighterRig.PartWingLeft, SabutaiFighterRig.AssetWingLeft,
                        SabutaiFighterRig.ComputePartWorldMatrix(sabPose, SabutaiFighterRig.PartWingLeft),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(11.5, 3.2, -3.5)), new Vec3(45, -75, 110), t);
                    breakup.DetachPart(SabutaiFighterRig.PartWingPpcLeft, SabutaiFighterRig.AssetErPpc,
                        SabutaiFighterRig.ComputePartWorldMatrix(sabPose, SabutaiFighterRig.PartWingPpcLeft),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(14.5, 4.5, 4.2)), new Vec3(-120, 60, 85), t);
                    breakup.DetachPart(SabutaiFighterRig.PartWingMplLeft, SabutaiFighterRig.AssetMediumPulseLaser,
                        SabutaiFighterRig.ComputePartWorldMatrix(sabPose, SabutaiFighterRig.PartWingMplLeft),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(10.0, -2.5, 2.0)), new Vec3(95, -90, 60), t);
                    for (int o = 0; o < 3; o++)
                    {
                        string asset = SabutaiBuilder.HardpointOrdnanceMounts[o].WeaponFile == ClanWeaponBuilder.AaMissileFileName
                            ? SabutaiFighterRig.AssetAaMissile
                            : SabutaiFighterRig.AssetHeavyBomb;
                        string key = $"ordnance_{o}";
                        breakup.DetachPart(key, asset,
                            SabutaiFighterRig.ComputePartWorldMatrix(sabPose, key),
                            shipVel, shipPoseBase.TransformDirection(new Vec3(8.5 + o * 2.0, -4.5, 1.5)), new Vec3(140, 80, -110), t);
                    }
                }
                else if (_craft == FighterDestructionCraft.Sparrowhawk)
                {
                    breakup.DetachPart(SparrowhawkFighterRig.PartWingLeft, SparrowhawkFighterRig.AssetWingLeft,
                        SparrowhawkFighterRig.ComputePartWorldMatrix(spPose, SparrowhawkFighterRig.PartWingLeft),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(12.0, 3.5, -3.5)), new Vec3(55, -80, 120), t);
                    breakup.DetachPart(SparrowhawkFighterRig.PartWingLaserLeft, SparrowhawkFighterRig.AssetWingMediumLaser,
                        SparrowhawkFighterRig.ComputePartWorldMatrix(spPose, SparrowhawkFighterRig.PartWingLaserLeft),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(13.5, 1.8, 5.2)), new Vec3(-130, 85, 70), t);
                    foreach (int hIdx in new[] { 0, 1 })
                    {
                        string key = $"hound_{hIdx}";
                        breakup.DetachPart(key, SparrowhawkFighterRig.AssetPiranhaHound,
                            SparrowhawkFighterRig.ComputePartWorldMatrix(spPose, key),
                            shipVel, shipPoseBase.TransformDirection(new Vec3(9.5 + hIdx * 2.4, -4.8, 2.2)), new Vec3(150, -90, 95), t);
                    }
                }
                else if (_craft == FighterDestructionCraft.Valkyrie)
                {
                    breakup.DetachPart(ValkyrieFighterRig.PartWingLeft, ValkyrieFighterRig.AssetWingLeft,
                        shipPoseBase, shipVel, shipPoseBase.TransformDirection(new Vec3(12.2, 3.6, -3.2)), new Vec3(58, -82, 118), t);
                    breakup.DetachPart(ValkyrieFighterRig.PartTailLeft, ValkyrieFighterRig.AssetTailLeft,
                        ValkyrieFighterRig.ComputePartWorldMatrix(valkPose, ValkyrieFighterRig.PartTailLeft),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(9.0, 8.2, -5.0)), new Vec3(-95, 110, 140), t);
                    breakup.DetachPart("apocalypse_0", ValkyrieFighterRig.AssetApocalypse,
                        ValkyrieFighterRig.ComputePartWorldMatrix(valkPose, "apocalypse_0"),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(8.5, -5.2, 4.0)), new Vec3(125, -75, -90), t);
                    foreach (int hIdx in new[] { 0, 2 })
                    {
                        string key = $"hound_{hIdx}";
                        breakup.DetachPart(key, ValkyrieFighterRig.AssetHound,
                            ValkyrieFighterRig.ComputePartWorldMatrix(valkPose, key),
                            shipVel, shipPoseBase.TransformDirection(new Vec3(11.0 + hIdx * 1.4, -4.4, 2.8)), new Vec3(145, 70, -105), t);
                    }
                }
                else
                {
                    breakup.DetachPart(PiranhaFighterRig.PartWingLeft, "piranha_wing_L",
                        PiranhaFighterRig.ComputePartWorldMatrix(pirPose, PiranhaFighterRig.PartWingLeft),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(12.0, 3.5, -3.0)), new Vec3(55, -80, 115), t);
                    foreach (int hIdx in new[] { 0, 2 })
                    {
                        string key = $"hound_{hIdx}";
                        breakup.DetachPart(key, "piranha_hound",
                            PiranhaFighterRig.ComputePartWorldMatrix(pirPose, key),
                            shipVel, shipPoseBase.TransformDirection(new Vec3(11.0 + hIdx * 1.5, -4.5, 3.0)), new Vec3(145, 70, -105), t);
                    }
                }
            }

            // Stage 2b: Cockpit canopy & structural sparks tear away
            if (!didCanopyBlow && t >= tCanopyBlow)
            {
                didCanopyBlow = true;
                breakup.HullCharred01 = 0.52f;
                breakup.PowerLevel01 = 0.48f;

                Vec3 canPos = shipPoseBase.TransformPoint(centerOffset + new Vec3(0, 0.9, 1.4));
                SpawnExplosionBurst(canPos, 1.15f, addRing: false, isMega: false, t);
                breakup.SpawnDebrisBurst(canPos, shipVel, new Vec3(0.0, 1.0, 0.3), 7, 0.9, t, rng);
                camShake.AddExplosionShockwave(t, canPos, 0.65, 0.90, Config.Seed + 22);

                _audioEvents.Add(new FilmAudioEvent(
                    t,
                    FilmAudioEventKind.FighterExplosionSparksChain,
                    Intensity: 0.90f,
                    Pan: -0.08f,
                    PitchScale: 1.04f,
                    DurationSeconds: System.Math.Max(1.2, tCoreHeat - tCanopyBlow + 0.25)));

                if (_craft == FighterDestructionCraft.Sabutai)
                {
                    breakup.DetachPart(SabutaiFighterRig.PartCanopy, SabutaiFighterRig.AssetCanopy,
                        SabutaiFighterRig.ComputePartWorldMatrix(sabPose, SabutaiFighterRig.PartCanopy),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(-2.5, 11.5, -2.0)), new Vec3(-195, 45, 65), t, emitFire: false);
                }
                else if (_craft == FighterDestructionCraft.Sparrowhawk)
                {
                    breakup.DetachPart(SparrowhawkFighterRig.PartCanopy, SparrowhawkFighterRig.AssetCanopy,
                        SparrowhawkFighterRig.ComputePartWorldMatrix(spPose, SparrowhawkFighterRig.PartCanopy),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(2.2, 11.8, -1.8)), new Vec3(-210, -55, 75), t, emitFire: false);
                }
                else if (_craft == FighterDestructionCraft.Valkyrie)
                {
                    breakup.DetachPart(ValkyrieFighterRig.PartCanopy, ValkyrieFighterRig.AssetCanopy,
                        ValkyrieFighterRig.ComputePartWorldMatrix(valkPose, ValkyrieFighterRig.PartCanopy),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(-1.8, 11.4, 2.8)), new Vec3(-185, 60, -75), t, emitFire: false);
                    breakup.DetachPart(ValkyrieFighterRig.PartIntakeTurbine, ValkyrieFighterRig.AssetIntakeTurbine,
                        ValkyrieFighterRig.ComputePartWorldMatrix(valkPose, ValkyrieFighterRig.PartIntakeTurbine, t),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(2.4, -6.8, 9.2)), new Vec3(120, -90, 960), t, emitFire: true);
                }
                else
                {
                    breakup.DetachPart(PiranhaFighterRig.PartCanopy, "piranha_canopy",
                        PiranhaFighterRig.ComputePartWorldMatrix(pirPose, PiranhaFighterRig.PartCanopy),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(-2.0, 11.2, -2.5)), new Vec3(-185, 65, -75), t, emitFire: false);
                }
            }

            // Stage 3: Starboard wing, boom/cannon, and ventral stabilizer shear!
            if (!didStbdShear && t >= tStbdHit)
            {
                didStbdShear = true;
                breakup.HullCharred01 = 0.76f;
                breakup.PowerLevel01 = 0.26f;

                Vec3 stbdPos = shipPoseBase.TransformPoint(centerOffset + new Vec3(-2.4, -0.1, -0.3));
                SpawnExplosionBurst(stbdPos, 1.60f, addRing: true, isMega: false, t);
                breakup.SpawnDebrisBurst(stbdPos, shipVel, new Vec3(-1.0, 0.2, -0.3), 12, 1.15, t, rng);
                camShake.AddExplosionShockwave(t, stbdPos, 1.15, 1.40, Config.Seed + 33);

                _audioEvents.Add(new FilmAudioEvent(
                    t,
                    FilmAudioEventKind.FighterExplosionSmallChain,
                    Intensity: 1.0f,
                    Pan: -0.32f,
                    PitchScale: 0.94f,
                    DurationSeconds: System.Math.Max(1.8, tDetonate - tStbdHit + 0.45)));

                if (_craft == FighterDestructionCraft.Sabutai)
                {
                    breakup.DetachPart(SabutaiFighterRig.PartWingRight, SabutaiFighterRig.AssetWingRight,
                        SabutaiFighterRig.ComputePartWorldMatrix(sabPose, SabutaiFighterRig.PartWingRight),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(-12.5, -2.8, -4.0)), new Vec3(-65, 95, -135), t);
                    breakup.DetachPart(SabutaiFighterRig.PartWingPpcRight, SabutaiFighterRig.AssetErPpc,
                        SabutaiFighterRig.ComputePartWorldMatrix(sabPose, SabutaiFighterRig.PartWingPpcRight),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(-15.5, 3.2, 4.0)), new Vec3(140, -70, -90), t);
                    breakup.DetachPart(SabutaiFighterRig.PartWingMplRight, SabutaiFighterRig.AssetMediumPulseLaser,
                        SabutaiFighterRig.ComputePartWorldMatrix(sabPose, SabutaiFighterRig.PartWingMplRight),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(-10.5, -4.0, 2.5)), new Vec3(-95, 110, 60), t);
                    breakup.DetachPart(SabutaiFighterRig.PartVentralFinLeft, SabutaiFighterRig.AssetVentralFinLeft,
                        SabutaiFighterRig.ComputePartWorldMatrix(sabPose, SabutaiFighterRig.PartVentralFinLeft),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(5.5, -9.0, -5.0)), new Vec3(160, 45, 130), t);
                    breakup.DetachPart(SabutaiFighterRig.PartVentralFinRight, SabutaiFighterRig.AssetVentralFinRight,
                        SabutaiFighterRig.ComputePartWorldMatrix(sabPose, SabutaiFighterRig.PartVentralFinRight),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(-6.0, -9.5, -4.5)), new Vec3(-155, -55, -120), t);
                    for (int o = 3; o < 6; o++)
                    {
                        string asset = SabutaiBuilder.HardpointOrdnanceMounts[o].WeaponFile == ClanWeaponBuilder.AaMissileFileName
                            ? SabutaiFighterRig.AssetAaMissile
                            : SabutaiFighterRig.AssetHeavyBomb;
                        string key = $"ordnance_{o}";
                        breakup.DetachPart(key, asset,
                            SabutaiFighterRig.ComputePartWorldMatrix(sabPose, key),
                            shipVel, shipPoseBase.TransformDirection(new Vec3(-9.5 - (o - 3) * 1.8, -5.0, 1.0)), new Vec3(-135, -80, 100), t);
                    }
                }
                else if (_craft == FighterDestructionCraft.Sparrowhawk)
                {
                    // Tear away starboard wing + missiles AND shear the port boom + nose laser!
                    breakup.DetachPart(SparrowhawkFighterRig.PartWingRight, SparrowhawkFighterRig.AssetWingRight,
                        SparrowhawkFighterRig.ComputePartWorldMatrix(spPose, SparrowhawkFighterRig.PartWingRight),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(-12.5, -2.5, -4.0)), new Vec3(-65, 95, -135), t);
                    breakup.DetachPart(SparrowhawkFighterRig.PartWingLaserRight, SparrowhawkFighterRig.AssetWingMediumLaser,
                        SparrowhawkFighterRig.ComputePartWorldMatrix(spPose, SparrowhawkFighterRig.PartWingLaserRight),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(-14.0, 2.5, 4.5)), new Vec3(135, -75, -85), t);
                    foreach (int hIdx in new[] { 2, 3 })
                    {
                        string key = $"hound_{hIdx}";
                        breakup.DetachPart(key, SparrowhawkFighterRig.AssetPiranhaHound,
                            SparrowhawkFighterRig.ComputePartWorldMatrix(spPose, key),
                            shipVel, shipPoseBase.TransformDirection(new Vec3(-10.0 - (hIdx - 2) * 2.2, -5.2, 1.5)), new Vec3(-145, 85, -110), t);
                    }
                    breakup.HullSplit = true;
                    breakup.DetachPart(SparrowhawkFighterRig.PartBoomLeft, SparrowhawkFighterRig.AssetBoomLeft,
                        shipPoseBase, shipVel, shipPoseBase.TransformDirection(new Vec3(8.5, 4.2, -2.5)), new Vec3(35, -55, 80), t);
                    breakup.DetachPart(SparrowhawkFighterRig.PartNoseLaserLeft, SparrowhawkFighterRig.AssetHeavyNoseLaser,
                        SparrowhawkFighterRig.ComputePartWorldMatrix(spPose, SparrowhawkFighterRig.PartNoseLaserLeft),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(10.5, 5.5, 8.5)), new Vec3(120, -70, 95), t);
                }
                else if (_craft == FighterDestructionCraft.Valkyrie)
                {
                    breakup.DetachPart(ValkyrieFighterRig.PartWingRight, ValkyrieFighterRig.AssetWingRight,
                        shipPoseBase, shipVel, shipPoseBase.TransformDirection(new Vec3(-12.5, -2.6, -3.8)), new Vec3(-65, 95, -135), t);
                    breakup.DetachPart(ValkyrieFighterRig.PartTailRight, ValkyrieFighterRig.AssetTailRight,
                        ValkyrieFighterRig.ComputePartWorldMatrix(valkPose, ValkyrieFighterRig.PartTailRight),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(-9.2, 7.8, -5.2)), new Vec3(105, -105, -130), t);
                    breakup.DetachPart("apocalypse_1", ValkyrieFighterRig.AssetApocalypse,
                        ValkyrieFighterRig.ComputePartWorldMatrix(valkPose, "apocalypse_1"),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(-9.0, -5.6, 3.6)), new Vec3(-130, 80, 95), t);
                    foreach (int hIdx in new[] { 1, 3 })
                    {
                        string key = $"hound_{hIdx}";
                        breakup.DetachPart(key, ValkyrieFighterRig.AssetHound,
                            ValkyrieFighterRig.ComputePartWorldMatrix(valkPose, key),
                            shipVel, shipPoseBase.TransformDirection(new Vec3(-11.0 - (hIdx - 1) * 1.4, -4.8, 2.4)), new Vec3(-140, -75, 110), t);
                    }
                    breakup.DetachPart(ValkyrieFighterRig.PartIntake, ValkyrieFighterRig.AssetIntakeShell,
                        ValkyrieFighterRig.ComputePartWorldMatrix(valkPose, ValkyrieFighterRig.PartIntake),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(-1.5, -9.8, -4.2)), new Vec3(135, 55, -80), t);
                }
                else
                {
                    breakup.DetachPart(PiranhaFighterRig.PartWingRight, "piranha_wing_R",
                        PiranhaFighterRig.ComputePartWorldMatrix(pirPose, PiranhaFighterRig.PartWingRight),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(-12.5, -2.8, -3.5)), new Vec3(-65, 95, -135), t);
                    foreach (int hIdx in new[] { 1, 3 })
                    {
                        string key = $"hound_{hIdx}";
                        breakup.DetachPart(key, "piranha_hound",
                            PiranhaFighterRig.ComputePartWorldMatrix(pirPose, key),
                            shipVel, shipPoseBase.TransformDirection(new Vec3(-11.0 - (hIdx - 1) * 1.4, -4.8, 2.5)), new Vec3(-140, -75, 110), t);
                    }
                }
            }

            // Stage 4a: Core overload glow before cataclysmic break-apart
            if (t >= tCoreHeat && t < tDetonate)
            {
                breakup.CoreOverload01 = (float)System.Math.Clamp((t - tCoreHeat) / System.Math.Max(0.1, tDetonate - tCoreHeat), 0.0, 1.0);
                if (!startedCoreChain)
                {
                    startedCoreChain = true;
                    _audioEvents.Add(new FilmAudioEvent(
                        t,
                        FilmAudioEventKind.FighterExplosionSparksChain,
                        Intensity: 0.95f,
                        Pan: 0.0f,
                        PitchScale: 0.92f,
                        DurationSeconds: (tDetonate - tCoreHeat) + 0.25));
                }
            }

            // Stage 4b: Cataclysmic core detonation — snap fuselage apart cleanly & launch chained starship WAV blasts!
            if (!didDetonate && t >= tDetonate)
            {
                didDetonate = true;
                breakup.HullSplit = true;
                breakup.CatastrophicDetonated = true;
                breakup.PowerLevel01 = 0.0f;
                breakup.HullCharred01 = 0.92f;
                breakup.CoreOverload01 = 0.0f;

                SpawnExplosionBurst(craftCenter, 2.45f, addRing: true, isMega: true, t);
                SpawnExplosionBurst(craftCenter + shipPoseBase.TransformDirection(new Vec3(0, 0.5, -1.0)), 1.65f, addRing: true, isMega: false, t);
                breakup.SpawnDebrisBurst(craftCenter, shipVel, new Vec3(0, 0.3, 0), 32, 1.45, t, rng);
                camShake.AddExplosionShockwave(t, craftCenter, 1.65, 2.10, Config.Seed + 77);

                double remainAudioDur = System.Math.Max(3.6, duration - tDetonate - 0.15);
                _audioEvents.Add(new FilmAudioEvent(
                    t,
                    FilmAudioEventKind.FighterExplosionCataclysmChain,
                    Intensity: 1.0f,
                    Pan: 0.0f,
                    PitchScale: 1.0f,
                    DurationSeconds: remainAudioDur));

                if (_craft == FighterDestructionCraft.Sabutai)
                {
                    breakup.DetachPart(SabutaiFighterRig.PartFuselageFwd, SabutaiFighterRig.AssetFuselageFwd,
                        shipPoseBase, shipVel, shipPoseBase.TransformDirection(new Vec3(1.6, 2.2, 4.0)), new Vec3(-42, 34, 58), t);
                    breakup.DetachPart(SabutaiFighterRig.PartFuselageAft, SabutaiFighterRig.AssetFuselageAft,
                        shipPoseBase, shipVel, shipPoseBase.TransformDirection(new Vec3(-1.8, -1.6, -3.6)), new Vec3(48, -38, -64), t);
                    breakup.DetachPart(SabutaiFighterRig.PartNoseWeapon, SabutaiFighterRig.AssetErLargeLaser,
                        SabutaiFighterRig.ComputePartWorldMatrix(sabPose, SabutaiFighterRig.PartNoseWeapon),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(1.2, -3.4, 6.2)), new Vec3(145, 70, -90), t);
                }
                else if (_craft == FighterDestructionCraft.Sparrowhawk)
                {
                    breakup.DetachPart(SparrowhawkFighterRig.PartBoomRight, SparrowhawkFighterRig.AssetBoomRight,
                        shipPoseBase, shipVel, shipPoseBase.TransformDirection(new Vec3(-4.2, -1.8, -1.4)), new Vec3(-48, 62, -88), t);
                    breakup.DetachPart(SparrowhawkFighterRig.PartNoseLaserRight, SparrowhawkFighterRig.AssetHeavyNoseLaser,
                        SparrowhawkFighterRig.ComputePartWorldMatrix(spPose, SparrowhawkFighterRig.PartNoseLaserRight),
                        shipVel, shipPoseBase.TransformDirection(new Vec3(-5.2, 2.6, 5.4)), new Vec3(135, -75, -95), t);
                    breakup.DetachPart(SparrowhawkFighterRig.PartCoreFwd, SparrowhawkFighterRig.AssetCoreFwd,
                        shipPoseBase, shipVel, shipPoseBase.TransformDirection(new Vec3(1.2, 2.5, 4.0)), new Vec3(-52, 28, 46), t);
                    breakup.DetachPart(SparrowhawkFighterRig.PartCoreAft, SparrowhawkFighterRig.AssetCoreAft,
                        shipPoseBase, shipVel, shipPoseBase.TransformDirection(new Vec3(-1.3, -1.5, -3.8)), new Vec3(44, -36, -54), t);
                }
                else if (_craft == FighterDestructionCraft.Valkyrie)
                {
                    breakup.DetachPart(ValkyrieFighterRig.PartBodyFwd, ValkyrieFighterRig.AssetBodyFwd,
                        shipPoseBase, shipVel, shipPoseBase.TransformDirection(new Vec3(1.5, 2.4, 4.0)), new Vec3(-46, 36, 54), t);
                    breakup.DetachPart(ValkyrieFighterRig.PartBodyAft, ValkyrieFighterRig.AssetBodyAft,
                        shipPoseBase, shipVel, shipPoseBase.TransformDirection(new Vec3(-1.6, -1.5, -3.8)), new Vec3(48, -34, -58), t);
                    var laserScale = new Vec3(0.54, 0.54, 0.54);
                    if (Assets.Assets.ContainsKey(ValkyrieFighterRig.AssetNoseLaser))
                    {
                        breakup.DetachPart(ValkyrieFighterRig.PartNoseLaserLeft, ValkyrieFighterRig.AssetNoseLaser,
                            ValkyrieFighterRig.ComputePartWorldMatrix(valkPose, ValkyrieFighterRig.PartNoseLaserLeft),
                            shipVel, shipPoseBase.TransformDirection(new Vec3(6.5, 3.2, 8.2)), new Vec3(140, -80, 95), t, scale: laserScale);
                        breakup.DetachPart(ValkyrieFighterRig.PartNoseLaserRight, ValkyrieFighterRig.AssetNoseLaser,
                            ValkyrieFighterRig.ComputePartWorldMatrix(valkPose, ValkyrieFighterRig.PartNoseLaserRight),
                            shipVel, shipPoseBase.TransformDirection(new Vec3(-6.8, -2.8, 7.8)), new Vec3(-135, 75, -90), t, scale: laserScale);
                    }
                    if (Assets.Assets.ContainsKey(ValkyrieFighterRig.AssetPilot))
                    {
                        breakup.DetachPart(ValkyrieFighterRig.PartPilot, ValkyrieFighterRig.AssetPilot,
                            ValkyrieFighterRig.ComputePartWorldMatrix(valkPose, ValkyrieFighterRig.PartPilot),
                            shipVel, shipPoseBase.TransformDirection(new Vec3(1.4, 6.2, 2.0)), new Vec3(-95, 55, 35), t, emitFire: false, emitSmoke: false, scale: new Vec3(1.15, 1.15, 1.15));
                    }
                }
                else
                {
                    breakup.DetachPart(PiranhaFighterRig.PartBodyFwd, PiranhaFighterRig.AssetBodyFwd,
                        shipPoseBase, shipVel, shipPoseBase.TransformDirection(new Vec3(1.4, 2.2, 3.8)), new Vec3(-44, 38, 52), t);
                    breakup.DetachPart(PiranhaFighterRig.PartBodyAft, PiranhaFighterRig.AssetBodyAft,
                        shipPoseBase, shipVel, shipPoseBase.TransformDirection(new Vec3(-1.6, -1.5, -3.6)), new Vec3(46, -34, -58), t);
                    if (Assets.Assets.ContainsKey("piranha_pilot"))
                    {
                        breakup.DetachPart(PiranhaFighterRig.PartPilot, "piranha_pilot",
                            PiranhaFighterRig.ComputePartWorldMatrix(pirPose, PiranhaFighterRig.PartPilot),
                            shipVel, shipPoseBase.TransformDirection(new Vec3(1.2, 5.8, 1.8)), new Vec3(-95, 55, 35), t, emitFire: false, emitSmoke: false);
                    }
                }
            }

            // Advance physics & emit persistent fire/smoke trails behind flying broken pieces!
            breakup.StepPhysics(dt);

            if (t >= tPortHit && f % 2 == 0)
            {
                foreach (var part in breakup.DetachedParts.Values)
                {
                    if (part.EmitSmoke)
                    {
                        particles.Add(new SimParticle
                        {
                            Pos = part.Position + RandomUnitSphere(rng) * 0.35,
                            Vel = part.Velocity * 0.25 + RandomUnitSphere(rng) * 1.4,
                            Age = 0,
                            Lifetime = 1.6 + rng.NextDouble() * 1.1,
                            SizeStart = 0.85f,
                            SizeEnd = 3.2f,
                            Stretch = 0f,
                            R0 = 0.14f, G0 = 0.12f, B0 = 0.11f,
                            R1 = 0.08f, G1 = 0.08f, B1 = 0.09f,
                            AlphaStart = 0.56f,
                            IsAlphaBlended = true
                        });
                    }
                    if (part.EmitFire && (t - part.DetachedAt) < 2.8)
                    {
                        particles.Add(new SimParticle
                        {
                            Pos = part.Position + RandomUnitSphere(rng) * 0.28,
                            Vel = part.Velocity * 0.45 + RandomUnitSphere(rng) * 2.2,
                            Age = 0,
                            Lifetime = 0.32 + rng.NextDouble() * 0.25,
                            SizeStart = 0.90f,
                            SizeEnd = 0.18f,
                            Stretch = 0.08f,
                            R0 = 1.0f, G0 = 0.72f, B0 = 0.22f,
                            R1 = 0.9f, G1 = 0.15f, B1 = 0.02f,
                            AlphaStart = 0.88f,
                            CoreWhite = 0.65f
                        });
                    }
                }

                // Trailing smoke from tumbling debris chunks shortly after blast
                foreach (var chunk in breakup.DebrisChunks)
                {
                    if (chunk.EmitSmoke && (t - chunk.BornAt) < 2.2 && rng.NextDouble() < 0.45)
                    {
                        particles.Add(new SimParticle
                        {
                            Pos = chunk.Position,
                            Vel = chunk.Velocity * 0.25,
                            Age = 0,
                            Lifetime = 1.2 + rng.NextDouble() * 0.8,
                            SizeStart = 0.45f,
                            SizeEnd = 1.85f,
                            R0 = 0.14f, G0 = 0.13f, B0 = 0.12f,
                            R1 = 0.07f, G1 = 0.07f, B1 = 0.08f,
                            AlphaStart = 0.48f,
                            IsAlphaBlended = true
                        });
                    }
                }
            }

            // Advance particles, shock rings, bolts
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

            // Build frame state
            double orbitAngle = -0.58 + (t / duration) * 0.92;
            double camDist = t < tDetonate
                ? 21.5 - (t / tDetonate) * 2.0
                : 19.5 + ((t - tDetonate) / System.Math.Max(1.0, duration - tDetonate)) * 10.5;
            Vec3 eyeOffset = new(
                System.Math.Sin(orbitAngle) * camDist,
                4.2 + System.Math.Sin(t * 0.6) * 1.4,
                System.Math.Cos(orbitAngle) * camDist);
            var rawCam = new FilmCameraState(
                Eye: craftCenter + eyeOffset,
                Target: craftCenter,
                Up: Vec3.UnitY,
                FovDeg: 45.0,
                ExposureBoost: 1.0f + (float)(flashEnergy * 0.65),
                FlashIntensity: (float)System.Math.Clamp(flashEnergy, 0.0, 0.85));
            var cam = camShake.Apply(rawCam, t);
            flashEnergy = System.Math.Max(0.0, flashEnergy - dt * 1.65);

            var frame = new FilmFrameState
            {
                TimeSeconds = t,
                FrameIndex = f,
                Camera = cam,
                HudCaption = BuildCaption(t, tPortHit, tCanopyBlow, tStbdHit, tDetonate)
            };

            // Emit aircraft meshes (and Piranha engine particles if intact)
            if (_craft == FighterDestructionCraft.Sabutai)
            {
                SabutaiFighterRig.EmitBreakupDrawCalls(sabPose, breakup, frame.Meshes);
                if (!breakup.HullSplit && breakup.PowerLevel01 > 0.15f)
                    EmitTwinEngineParticles(frame, shipPoseBase, [new Vec3(0.46, 0.10, -5.70), new Vec3(-0.46, 0.10, -5.70)], breakup.PowerLevel01, t, rng);
            }
            else if (_craft == FighterDestructionCraft.Sparrowhawk)
            {
                bool hasHounds = _sparrowhawkRig!.Assets.Assets.ContainsKey(SparrowhawkFighterRig.AssetPiranhaHound);
                SparrowhawkFighterRig.EmitBreakupDrawCalls(spPose, breakup, frame.Meshes, hasHounds);
                if (breakup.PowerLevel01 > 0.15f)
                {
                    var nozs = new List<Vec3>();
                    if (!breakup.IsDetached(SparrowhawkFighterRig.PartBoomLeft))  nozs.Add(new Vec3( SparrowhawkBuilder.BoomCenterX, 0.00, -4.68));
                    if (!breakup.IsDetached(SparrowhawkFighterRig.PartBoomRight)) nozs.Add(new Vec3(-SparrowhawkBuilder.BoomCenterX, 0.00, -4.68));
                    if (!breakup.IsDetached(SparrowhawkFighterRig.PartCoreAft))   nozs.Add(new Vec3(0.0, 0.04, -4.22));
                    if (nozs.Count > 0)
                        EmitTwinEngineParticles(frame, shipPoseBase, nozs, breakup.PowerLevel01, t, rng);
                }
            }
            else if (_craft == FighterDestructionCraft.Valkyrie)
            {
                _valkyrieRig!.EmitBreakupIntoFrame(frame, valkPose, breakup, t, rng);
            }
            else
            {
                _piranhaRig!.EmitBreakupIntoFrame(frame, pirPose, breakup, t, rng);
            }

            // Incoming laser bolts
            for (int i = bolts.Count - 1; i >= 0; i--)
            {
                var b = bolts[i];
                if (t > b.HitAt) { bolts.RemoveAt(i); continue; }
                b.Pos += b.Vel * dt;
                Vec3 dir = b.Vel.Normalized();
                frame.Beams.Add(new VfxBeam(b.Pos - dir * 5.2, b.Pos, 0.16f, 0.24f, b.R, b.G, b.B, 0.96f, 0.92f));
            }

            // Core overload light before catastrophic detonation
            if (breakup.CoreOverload01 > 0.05f)
            {
                float ov = breakup.CoreOverload01;
                frame.DynamicLights.Add(new VfxPointLight(craftCenter, 1.0f, 0.58f, 0.18f, 18.0f * ov, 32.0f));
            }

            // Flash point light right after major blasts
            if (flashEnergy > 0.04)
                frame.DynamicLights.Add(new VfxPointLight(craftCenter, 1.0f, 0.62f, 0.22f, (float)(42.0 * flashEnergy), 65.0f));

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
                frame.ShockRings.Add(new VfxShockRing(r.Center, r.Axis, rad, r.Thickness * (1f - u * 0.45f), r.R, r.G, r.B, (1f - u) * 0.92f));
            }

            _frames.Add(frame);
            _audioTelemetry.Add(new FilmAudioTelemetry(
                TimeSeconds: t,
                EngineThrottle: breakup.PowerLevel01 * 0.72f,
                EngineAcceleration01: breakup.PowerLevel01 * 0.50f,
                EnginePulseRateHz: 6.0f + breakup.PowerLevel01 * 12.0f,
                EngineCameraProximity: breakup.PowerLevel01 * 0.80f,
                EngineStereoPan: 0f,
                SpinalMacCharge01: breakup.CoreOverload01,
                ActiveMissilesCount: 0,
                EngineProfile: engineProfile));
        }
    }

    private string BuildCaption(double t, double tPortHit, double tCanopyBlow, double tStbdHit, double tDetonate)
    {
        string name = _craft switch
        {
            FighterDestructionCraft.Sabutai     => "CLAN SABUTAI",
            FighterDestructionCraft.Sparrowhawk => "SPR-H5 SPARROWHAWK",
            FighterDestructionCraft.Valkyrie    => "F-09 VALKYRIE",
            _                                   => "F-16 PIRANHA"
        };
        if (t < tPortHit)    return $"{name} // COMBAT PATROL — INCOMING FIRE!";
        if (t < tCanopyBlow) return $"{name} // PORT WING SHEARED — LOSS OF CONTROL";
        if (t < tStbdHit)    return $"{name} // COCKPIT BREACH & SECONDARY SPARKS";
        if (t < tDetonate)   return $"{name} // STRUCTURAL FAILURE & CORE OVERLOAD";
        return                      $"{name} // CATACLYSMIC DETONATION";
    }

    private static void EmitTwinEngineParticles(
        FilmFrameState frame, Mat4 shipM, IEnumerable<Vec3> localNozzles, float power01, double timeSec, Random rng)
    {
        Vec3 exhaustDir = shipM.TransformDirection(new Vec3(0, 0, -1)).Normalized();
        int count = 14;
        foreach (var noz in localNozzles)
        {
            Vec3 wp = shipM.TransformPoint(noz);
            for (int i = 0; i < count; i++)
            {
                double frac = (i + (timeSec * 24.0 % 1.0)) / count;
                double dist = 0.25 + frac * (4.5 + 4.0 * power01);
                double spread = frac * 0.35;
                Vec3 jitter = new((rng.NextDouble() - 0.5) * spread, (rng.NextDouble() - 0.5) * spread, (rng.NextDouble() - 0.5) * spread);
                float sz = (float)((0.40 - frac * 0.22) * (0.65 + 0.45 * power01));
                float r = (float)(0.24 + frac * 0.72);
                float g = (float)(0.78 - frac * 0.32);
                float b = (float)(1.00 - frac * 0.82);
                frame.Particles.Add(new VfxParticle(wp + exhaustDir * dist + jitter, exhaustDir * 35.0, sz, 0.04f, r, g, b, (float)((1.0 - frac) * 0.88 * power01), 0.86f));
            }
        }
    }

    private static Vec3 RandomUnitSphere(Random rng)
    {
        double z = rng.NextDouble() * 2.0 - 1.0;
        double a = rng.NextDouble() * 2.0 * System.Math.PI;
        double r = System.Math.Sqrt(System.Math.Max(0.0, 1.0 - z * z));
        return new Vec3(r * System.Math.Cos(a), r * System.Math.Sin(a), z);
    }
}
