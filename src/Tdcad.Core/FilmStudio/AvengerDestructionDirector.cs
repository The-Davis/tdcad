using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Math;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Comprehensive procedural disabling &amp; destruction director suite for the Avenger Class Battlecruiser.
/// Supports 9 seed-randomized modes (Power Loss, Battle Damage + Decals/Fire/Smoke, Hull Breach +
/// Atmosphere/Fire Venting, Engines Sheared Off, Bridge Decapitation, Missile Magazine Cook-Off,
/// Keel Snap-In-Half, Full Reactor Breach, and a Progressive Full Destruction Reel) that can also
/// serve as reusable combat damage/destruction animation prefixes in future multi-ship fleet battles!
/// </summary>
public sealed class AvengerDestructionDirector : IFilmDirector
{
    public FilmScenarioInfo Info { get; }
    public FilmProjectConfig Config { get; }
    public FilmAssetLibrary Assets { get; }
    public IReadOnlyList<FilmFrameState> Frames => _frames;
    public IReadOnlyList<FilmAudioEvent> AudioEvents => _audioEvents;
    public IReadOnlyList<FilmAudioTelemetry> AudioTelemetry => _audioTelemetry;

    public ShipDestructionMode Mode { get; }

    private readonly List<FilmFrameState> _frames = [];
    private readonly List<FilmAudioEvent> _audioEvents = [];
    private readonly List<FilmAudioTelemetry> _audioTelemetry = [];

    private sealed class DebrisBody
    {
        public required string AssetId;
        public Vec3 Pos;
        public Vec3 Vel;
        public Vec3 RotDeg;
        public Vec3 AngVelDeg;
        public Vec3 Scale = Vec3.One;
        public float Charred01 = 0.35f;
        public bool EmitFire;
        public bool EmitBluePlasma;
        public bool EmitSmoke = true;
        public double TrailDuration = 6.0;
        public double Age;
    }

    private sealed class AttachedDecal
    {
        public required string TexturePath;
        public Vec3 ShipLocalPos;
        public Vec3 ShipLocalNormal;
        public Vec3 ShipLocalRight;
        public Vec3 ShipLocalUp;
        public float Width;
        public float Height;
        public double CreatedAt;
        public bool OnForwardHalf;
        public bool EmitFire;
        public bool EmitSmoke;
        public bool VentAtmosphere;
        public double VentDuration = 2.6;
    }

    private sealed class SimParticle
    {
        public Vec3 Pos;
        public Vec3 Vel;
        public double Age;
        public double Lifetime;
        public float SizeStart;
        public float SizeEnd;
        public float Stretch;
        public float R0, G0, B0;
        public float R1, G1, B1;
        public float AlphaStart;
        public float CoreWhite;
        public bool IsAlphaBlended;
    }

    private sealed class SimShockRing
    {
        public Vec3 Center;
        public Vec3 Axis;
        public double Age;
        public double Lifetime;
        public float RadiusStart;
        public float RadiusEnd;
        public float Thickness;
        public float R, G, B;
    }

    private sealed class IncomingShot
    {
        public double FireTime;
        public double ImpactTime;
        public Vec3 OriginWorld;
        public Vec3 TargetLocal;
        public Vec3 HitNormalLocal;
        public string DecalTexture = AvengerShipRig.DecalScorchBlast;
        public float DecalSize = 7.5f;
        public float R = 1.0f, G = 0.35f, B = 0.12f;
        public float BeamRadius = 0.75f;
        public bool IsSiegeBeam;
        public bool Impacted;
        public Action? OnImpact;
    }

    public AvengerDestructionDirector(
        FilmProjectConfig config,
        ShipDestructionMode mode,
        FilmScenarioInfo info,
        FilmAssetLibrary? preloadedAssets = null)
    {
        Config = config;
        Mode = mode;
        Info = info;
        Assets = preloadedAssets ?? new FilmAssetLibrary(config.ModelBaseDirectory);
        if (!Assets.Assets.ContainsKey(AvengerShipRig.AssetHullFwdHalf))
            AvengerShipRig.LoadAssets(Assets);

        Simulate();
    }

    private void Simulate()
    {
        var rng = new Random(Config.Seed ^ ((int)Mode * 7919));
        double duration = System.Math.Max(5.0, Config.DurationSeconds);
        int fps = System.Math.Clamp(Config.Fps, 12, 120);
        int totalFrames = System.Math.Max(1, (int)System.Math.Round(duration * fps));
        double dt = 1.0 / fps;
        double sideSign = rng.NextDouble() < 0.5 ? 1.0 : -1.0;

        var actor = new AvengerActorState();
        var dmg = new AvengerDamageState();

        var decals = new List<AttachedDecal>(32);
        var debris = new List<DebrisBody>(96);
        var particles = new List<SimParticle>(6000);
        var shockRings = new List<SimShockRing>(48);
        var wildMissiles = new List<ActiveMissileState>(24);
        var shots = new List<IncomingShot>(24);

        // Ship rigid-body motion + broken half rigid-body kinematics
        Vec3 shipPos = Vec3.Zero;
        Vec3 shipVel = new(0, 0, 16.0);
        Vec3 shipRot = Vec3.Zero;      // pitch, yaw, roll deg
        Vec3 shipAngVel = Vec3.Zero;   // deg/sec

        Vec3 fwdHalfPos = Vec3.Zero, fwdHalfVel = Vec3.Zero, fwdHalfRot = Vec3.Zero, fwdHalfAngVel = Vec3.Zero;
        Vec3 aftHalfPos = Vec3.Zero, aftHalfVel = Vec3.Zero, aftHalfRot = Vec3.Zero, aftHalfAngVel = Vec3.Zero;

        // Detached large-component kinematic trackers (Bridge, Engine Core, 6 Nacelles, 3 Hellguns)
        DebrisBody? bridgeBody = null;
        DebrisBody? engineCoreBody = null;
        var nacelleBodies = new DebrisBody?[6];
        var hellgunBodies = new DebrisBody?[3];

        // Camera flash/shake accumulators
        double shakeEnergy = 0.0;
        double flashEnergy = 0.0;
        bool powerDownTriggered = false;
        bool keelSnapTriggered = false;
        bool reactorAlarmTriggered = false;
        bool reactorBoomTriggered = false;
        bool bridgeBoomTriggered = false;
        double nextSecExplTime = duration * 0.25;
        double nextCookoffMissileTime = duration * 0.20;
        int cookoffSlot = 0;

        // Helper: compute exact world transform for a point on either forward or aft hull half
        Mat4 GetHalfTransform(bool forward) => dmg.HullSnappedInHalf
            ? (forward ? dmg.ForwardHalfTransform : dmg.AftHalfTransform)
            : actor.WorldTransform;

        // Helper: trigger a fiery explosion + shock ring + smoke + sparks + sound
        void SpawnExplosion(Vec3 worldPos, float scale, bool addShockRing, double tNow, FilmCameraState cam, bool isMega = false)
        {
            int fireCount = (int)(26 * scale);
            int smokeCount = (int)(18 * scale);
            int sparkCount = (int)(24 * scale);

            for (int i = 0; i < fireCount; i++)
            {
                Vec3 dir = RandomUnitSphere(rng);
                double spd = (8.0 + rng.NextDouble() * 34.0) * scale;
                particles.Add(new SimParticle
                {
                    Pos = worldPos + dir * (rng.NextDouble() * 2.5 * scale),
                    Vel = shipVel * 0.35 + dir * spd,
                    Age = 0,
                    Lifetime = (0.42 + rng.NextDouble() * 0.55) * System.Math.Sqrt(scale),
                    SizeStart = (2.8f + (float)rng.NextDouble() * 3.5f) * scale,
                    SizeEnd = (7.0f + (float)rng.NextDouble() * 6.5f) * scale,
                    Stretch = 0.10f,
                    R0 = 1.00f, G0 = 0.88f, B0 = 0.40f,
                    R1 = 0.95f, G1 = 0.18f, B1 = 0.02f,
                    AlphaStart = 0.92f,
                    CoreWhite = isMega ? 0.95f : 0.72f
                });
            }

            // Thick billowing dark-grey/black alpha-blended smoke cloud!
            for (int i = 0; i < smokeCount; i++)
            {
                Vec3 dir = RandomUnitSphere(rng);
                double spd = (4.0 + rng.NextDouble() * 18.0) * scale;
                float shade = 0.08f + (float)rng.NextDouble() * 0.11f;
                particles.Add(new SimParticle
                {
                    Pos = worldPos + dir * (rng.NextDouble() * 3.5 * scale),
                    Vel = shipVel * 0.25 + dir * spd,
                    Age = 0,
                    Lifetime = (1.6 + rng.NextDouble() * 1.8) * System.Math.Sqrt(scale),
                    SizeStart = (3.4f + (float)rng.NextDouble() * 2.5f) * scale,
                    SizeEnd = (12.5f + (float)rng.NextDouble() * 8.0f) * scale,
                    Stretch = 0f,
                    R0 = shade * 1.4f, G0 = shade * 1.2f, B0 = shade,
                    R1 = shade * 0.6f, G1 = shade * 0.6f, B1 = shade * 0.65f,
                    AlphaStart = 0.68f,
                    CoreWhite = 0f,
                    IsAlphaBlended = true
                });
            }

            // Streaking white-orange sparks & molten shrapnel!
            for (int i = 0; i < sparkCount; i++)
            {
                Vec3 dir = RandomUnitSphere(rng);
                double spd = (24.0 + rng.NextDouble() * 75.0) * scale;
                particles.Add(new SimParticle
                {
                    Pos = worldPos,
                    Vel = shipVel * 0.3 + dir * spd,
                    Age = 0,
                    Lifetime = 0.55 + rng.NextDouble() * 0.85,
                    SizeStart = 0.9f * System.Math.Min(2.2f, scale),
                    SizeEnd = 0.2f,
                    Stretch = 0.45f,
                    R0 = 1.0f, G0 = 0.82f, B0 = 0.35f,
                    R1 = 1.0f, G1 = 0.30f, B1 = 0.05f,
                    AlphaStart = 0.96f,
                    CoreWhite = 0.90f
                });
            }

            if (addShockRing)
            {
                Vec3 axis = RandomUnitSphere(rng).Normalized();
                shockRings.Add(new SimShockRing
                {
                    Center = worldPos,
                    Axis = axis,
                    Age = 0,
                    Lifetime = isMega ? 1.15 : 0.45,
                    RadiusStart = 1.8f * scale,
                    RadiusEnd = (isMega ? 58.0f : 16.0f) * scale,
                    Thickness = isMega ? 2.6f : 0.95f,
                    R = 1.00f, G = isMega ? 0.62f : 0.48f, B = isMega ? 0.22f : 0.10f
                });
            }

            shakeEnergy = System.Math.Max(shakeEnergy, (isMega ? 4.2 : 1.1) * scale);
            flashEnergy = System.Math.Max(flashEnergy, isMega ? 0.85 : 0.16 * scale);
            float pan = ComputeStereoPan(worldPos, cam);
            _audioEvents.Add(new FilmAudioEvent(
                tNow,
                isMega ? FilmAudioEventKind.ReactorBreachDetonation : FilmAudioEventKind.SecondaryExplosion,
                System.Math.Min(1.0f, 0.55f * scale),
                pan,
                (float)(0.85 + rng.NextDouble() * 0.30),
                isMega ? 3.2 : 1.1));
        }

        // Helper: add a permanent 3D battle-damage sticker decal onto the Avenger hull
        void AddHullDecal(Vec3 localPos, Vec3 localNormal, string texPath, float size, double tNow, bool fire, bool smoke, bool ventAtmo)
        {
            Vec3 n = localNormal.Normalized();
            Vec3 upRef = System.Math.Abs(n.Y) < 0.85 ? Vec3.UnitY : Vec3.UnitZ;
            Vec3 r = Vec3.Cross(upRef, n).Normalized();
            Vec3 u = Vec3.Cross(n, r).Normalized();
            // Slight random rotation on surface plane so decals look organic!
            double ang = rng.NextDouble() * 2.0 * System.Math.PI;
            Vec3 rRot = (r * System.Math.Cos(ang) + u * System.Math.Sin(ang)).Normalized();
            Vec3 uRot = Vec3.Cross(n, rRot).Normalized();

            decals.Add(new AttachedDecal
            {
                TexturePath = texPath,
                ShipLocalPos = localPos + n * 0.12,
                ShipLocalNormal = n,
                ShipLocalRight = rRot,
                ShipLocalUp = uRot,
                Width = size,
                Height = size * (texPath == AvengerShipRig.DecalSlashedBurn ? 1.35f : (0.90f + (float)rng.NextDouble() * 0.25f)),
                CreatedAt = tNow,
                OnForwardHalf = localPos.Z >= AvengerShipRig.KeelSnapSplitZ,
                EmitFire = fire,
                EmitSmoke = smoke,
                VentAtmosphere = ventAtmo,
                VentDuration = 2.4 + rng.NextDouble() * 1.4
            });
        }

        // Helper: spawn flying 3D armor plates & girders from a breach/break point
        void SpawnStructuralDebris(Vec3 worldPos, Vec3 outwardDir, int count, float speedScale)
        {
            for (int i = 0; i < count; i++)
            {
                Vec3 dir = (outwardDir + RandomUnitSphere(rng) * 0.75).Normalized();
                bool isSlab = rng.NextDouble() < 0.65;
                debris.Add(new DebrisBody
                {
                    AssetId = isSlab ? AvengerShipRig.AssetDebrisArmorSlab : AvengerShipRig.AssetDebrisGirder,
                    Pos = worldPos + RandomUnitSphere(rng) * 2.2,
                    Vel = shipVel * 0.55 + dir * ((10.0 + rng.NextDouble() * 26.0) * speedScale),
                    RotDeg = new Vec3(rng.NextDouble() * 360, rng.NextDouble() * 360, rng.NextDouble() * 360),
                    AngVelDeg = new Vec3((rng.NextDouble() - 0.5) * 180, (rng.NextDouble() - 0.5) * 180, (rng.NextDouble() - 0.5) * 180),
                    Scale = new Vec3(0.55 + rng.NextDouble() * 0.75, 0.55 + rng.NextDouble() * 0.75, 0.55 + rng.NextDouble() * 0.75),
                    Charred01 = 0.45f + (float)rng.NextDouble() * 0.40f,
                    EmitFire = rng.NextDouble() < 0.35,
                    EmitSmoke = rng.NextDouble() < 0.75,
                    TrailDuration = 4.5
                });
            }
        }

        // Helper: detach one of the 6 engine nacelles cleanly as an independent spinning body!
        void DetachNacelle(int idx, double tNow, FilmCameraState cam, float blastSpeed = 1.0f)
        {
            if (dmg.NacelleDetached[idx]) return;
            dmg.NacelleDetached[idx] = true;
            Mat4 aftM = GetHalfTransform(false);
            Vec3 localP = AvengerShipRig.EngineNacelleShipPositions[idx];
            Vec3 worldP = aftM.TransformPoint(localP);
            Vec3 outDir = (aftM.TransformDirection(new Vec3(localP.X * 0.35, localP.Y * 0.35, -3.5)) + RandomUnitSphere(rng) * 0.4).Normalized();

            nacelleBodies[idx] = new DebrisBody
            {
                AssetId = AvengerShipRig.AssetEngineNacelle,
                Pos = worldP,
                Vel = shipVel * 0.35 + outDir * ((14.0 + rng.NextDouble() * 16.0) * blastSpeed),
                RotDeg = shipRot,
                AngVelDeg = new Vec3((rng.NextDouble() - 0.5) * 95, (rng.NextDouble() - 0.5) * 95, (rng.NextDouble() - 0.5) * 130),
                EmitFire = true,
                EmitBluePlasma = true,
                EmitSmoke = true,
                TrailDuration = 9.0
            };
            dmg.NacelleGlow01[idx] = 0.85f;

            // Torn bulkhead breach decal & plasma explosion where the nacelle tore off!
            AddHullDecal(localP + new Vec3(0, 0, 8.0), new Vec3(0, 0, -1), AvengerShipRig.DecalArmorBreach, 6.2f, tNow, fire: true, smoke: true, ventAtmo: false);
            SpawnExplosion(worldP + actor.WorldForward * 4.0, 0.95f, addShockRing: true, tNow, cam);
            SpawnStructuralDebris(worldP, outDir, 5, 0.9f);
            _audioEvents.Add(new FilmAudioEvent(tNow, FilmAudioEventKind.MetalShearSnap, 0.92f, ComputeStereoPan(worldP, cam), (float)(0.9 + rng.NextDouble() * 0.2), 0.95));
        }

        // Helper: snap the Avenger hull cleanly in half at Z = KeelSnapSplitZ!
        void TriggerKeelSnap(double tNow, FilmCameraState cam)
        {
            if (dmg.HullSnappedInHalf) return;
            dmg.HullSnappedInHalf = true;

            fwdHalfPos = shipPos;
            aftHalfPos = shipPos;
            fwdHalfRot = shipRot;
            aftHalfRot = shipRot;

            // Dramatic zero-G split: forward half pitches nose-down & rolls left; aft half pitches stern-up & rolls right!
            Vec3 fwdDir = actor.WorldForward;
            Vec3 upDir = actor.WorldUp;
            Vec3 rDir = actor.WorldRight;
            fwdHalfVel = shipVel + fwdDir * 4.5 - upDir * 2.2 + rDir * (sideSign * 1.4);
            aftHalfVel = shipVel * 0.65 - fwdDir * 3.8 + upDir * 1.8 - rDir * (sideSign * 1.2);
            fwdHalfAngVel = new Vec3( 8.5,  sideSign * 5.2, -sideSign * 11.0);
            aftHalfAngVel = new Vec3(-7.5, -sideSign * 4.8,  sideSign * 13.5);

            Vec3 seamWorld = actor.WorldTransform.TransformPoint(new Vec3(0, -1.0, AvengerShipRig.KeelSnapSplitZ));
            SpawnExplosion(seamWorld, 1.65f, addShockRing: true, tNow, cam);
            SpawnStructuralDebris(seamWorld, upDir, 12, 1.15f);
            SpawnStructuralDebris(seamWorld, rDir * sideSign, 10, 1.05f);
            _audioEvents.Add(new FilmAudioEvent(tNow, FilmAudioEventKind.MetalShearSnap, 1.0f, ComputeStereoPan(seamWorld, cam), 0.72f, 1.85));
            _audioEvents.Add(new FilmAudioEvent(tNow + 0.12, FilmAudioEventKind.HullBreachDecompression, 0.95f, ComputeStereoPan(seamWorld, cam), 0.90f, 2.1));
        }

        // Helper: trigger colossal full reactor breach shattering the ENTIRE battlecruiser!
        void TriggerReactorBreach(double tNow, FilmCameraState cam)
        {
            if (reactorBoomTriggered) return;
            reactorBoomTriggered = true;

            // Ensure halves split dramatically outward!
            if (!dmg.HullSnappedInHalf)
                TriggerKeelSnap(tNow, cam);

            Vec3 coreWorld = GetHalfTransform(false).TransformPoint(new Vec3(0, -1.0, -24.0));
            fwdHalfVel += actor.WorldForward * 24.0 + actor.WorldUp * 6.0;
            aftHalfVel += -actor.WorldForward * 18.0 - actor.WorldUp * 5.0;
            fwdHalfAngVel = new Vec3(22.0, 14.0 * sideSign, -28.0 * sideSign);
            aftHalfAngVel = new Vec3(-25.0, -18.0 * sideSign, 32.0 * sideSign);

            // Detach Bridge, Engine Core, ALL 6 Nacelles, and ALL 3 Hellguns flying outward!
            if (!dmg.BridgeDetached)
            {
                dmg.BridgeDetached = true;
                Vec3 brW = GetHalfTransform(false).TransformPoint(AvengerBridgeBuilder.DefaultMountPositionInAvenger);
                bridgeBody = new DebrisBody
                {
                    AssetId = AvengerShipRig.AssetBridgeCitadel,
                    Pos = brW,
                    Vel = shipVel * 0.4 + actor.WorldUp * 26.0 - actor.WorldForward * 12.0 + actor.WorldRight * (sideSign * 10.0),
                    RotDeg = shipRot,
                    AngVelDeg = new Vec3(45, -38, 62),
                    EmitFire = true, EmitSmoke = true, TrailDuration = 9.0
                };
            }

            if (!dmg.EngineCoreDetached)
            {
                dmg.EngineCoreDetached = true;
                Vec3 ecW = GetHalfTransform(false).TransformPoint(AvengerEngineBuilder.DefaultMountPositionInAvenger);
                engineCoreBody = new DebrisBody
                {
                    AssetId = AvengerShipRig.AssetEngineCore,
                    Pos = ecW,
                    Vel = shipVel * 0.2 - actor.WorldForward * 28.0 - actor.WorldUp * 6.0,
                    RotDeg = shipRot,
                    AngVelDeg = new Vec3(-32, 24, -48),
                    EmitFire = true, EmitBluePlasma = true, EmitSmoke = true, TrailDuration = 9.0
                };
            }

            for (int n = 0; n < 6; n++) DetachNacelle(n, tNow, cam, blastSpeed: 1.9f);

            for (int h = 0; h < 3; h++)
            {
                if (dmg.HellgunDetached[h]) continue;
                dmg.HellgunDetached[h] = true;
                Vec3 hgW = GetHalfTransform(AvengerShipRig.HellgunMounts[h].PivotPos.Z >= AvengerShipRig.KeelSnapSplitZ)
                    .TransformPoint(AvengerShipRig.HellgunMounts[h].PivotPos);
                Vec3 outDir = (hgW - coreWorld).Normalized() + RandomUnitSphere(rng) * 0.3;
                hellgunBodies[h] = new DebrisBody
                {
                    AssetId = AvengerShipRig.AssetHellgunTurret,
                    Pos = hgW,
                    Vel = shipVel * 0.4 + outDir * (28.0 + rng.NextDouble() * 18.0),
                    RotDeg = shipRot,
                    AngVelDeg = new Vec3(85, -70, 110),
                    EmitFire = true, EmitSmoke = true, TrailDuration = 8.0
                };
            }

            // Massive multi-ring thermonuclear detonation + huge shrapnel debris cloud!
            SpawnExplosion(coreWorld, 3.0f, addShockRing: true, tNow, cam, isMega: true);
            SpawnExplosion(coreWorld + actor.WorldForward * 22.0, 2.0f, addShockRing: true, tNow, cam, isMega: false);
            SpawnExplosion(coreWorld - actor.WorldForward * 18.0, 2.0f, addShockRing: true, tNow, cam, isMega: false);

            // Expanding multi-plane thermonuclear shockwave rings (orange + electric cyan fusion core!)
            for (int r = 0; r < 4; r++)
            {
                shockRings.Add(new SimShockRing
                {
                    Center = coreWorld,
                    Axis = r == 0 ? actor.WorldUp : (r == 1 ? actor.WorldRight : RandomUnitSphere(rng).Normalized()),
                    Age = 0,
                    Lifetime = 1.35 + r * 0.18,
                    RadiusStart = 3.0f + r * 1.5f,
                    RadiusEnd = 95.0f + r * 28.0f,
                    Thickness = 3.4f - r * 0.4f,
                    R = r % 2 == 0 ? 1.0f : 0.35f,
                    G = r % 2 == 0 ? 0.60f : 0.85f,
                    B = r % 2 == 0 ? 0.16f : 1.00f
                });
            }

            SpawnStructuralDebris(coreWorld, actor.WorldUp, 18, 2.1f);
            SpawnStructuralDebris(coreWorld, -actor.WorldUp, 14, 1.9f);
            SpawnStructuralDebris(coreWorld, actor.WorldRight * sideSign, 14, 2.0f);
            dmg.HullCharred01 = 0.88f;
            dmg.PowerLevel01 = 0.0f;
            dmg.InternalOverload01 = 0.0f;
        }

        // Pre-schedule mode-specific incoming enemy weapon impacts (using exact Avenger surface coordinates!)
        ConfigureModeImpactSchedule(mode: Mode, duration, sideSign, rng, shots, AddHullDecal, DetachNacelle, TriggerKeelSnap,
            () => bridgeBoomTriggered = true, ref actor, dmg, SpawnExplosion, SpawnStructuralDebris);

        // Pre-warm gentle blue engine plume for Frame 0
        for (int w = 0; w < 10; w++)
        {
            SpawnEngineParticles(rng, particles, actor, dmg, 0.55f, 0.35f, dt);
            AdvanceParticles(particles, dt);
        }

        // =========================================================================
        // MAIN FRAME-BY-FRAME SIMULATION LOOP
        // =========================================================================
        for (int frame = 0; frame < totalFrames; frame++)
        {
            double t = frame * dt;
            double u = t / duration;

            // Mode-specific power, throttle, overload, and continuous damage curves
            EvaluateModeStateCurves(
                Mode, u, t, dt, rng, actor, dmg,
                ref shipAngVel, ref shipVel,
                ref powerDownTriggered, ref reactorAlarmTriggered,
                ref bridgeBoomTriggered, ref bridgeBody,
                ref keelSnapTriggered,
                ref nextSecExplTime, ref nextCookoffMissileTime, ref cookoffSlot,
                wildMissiles, decals,
                GetHalfTransform, AddHullDecal, DetachNacelle, TriggerKeelSnap, TriggerReactorBreach,
                SpawnExplosion, SpawnStructuralDebris,
                out FilmCameraState? tempCamPlaceholder);

            // Integrate intact ship motion
            shipRot += shipAngVel * dt;
            shipPos += shipVel * dt;
            Mat4 shipM = Mat4.FromTRS(shipPos, shipRot, Vec3.One);
            actor.WorldTransform = shipM;
            actor.WorldPosition = shipPos;
            actor.WorldVelocity = shipVel;
            actor.WorldRight   = shipM.TransformDirection(Vec3.UnitX).Normalized();
            actor.WorldUp      = shipM.TransformDirection(Vec3.UnitY).Normalized();
            actor.WorldForward = shipM.TransformDirection(Vec3.UnitZ).Normalized();

            // Integrate split forward & aft halves if snapped!
            if (dmg.HullSnappedInHalf)
            {
                fwdHalfPos += fwdHalfVel * dt;
                aftHalfPos += aftHalfVel * dt;
                fwdHalfRot += fwdHalfAngVel * dt;
                aftHalfRot += aftHalfAngVel * dt;
                dmg.ForwardHalfTransform = Mat4.FromTRS(fwdHalfPos, fwdHalfRot, Vec3.One);
                dmg.AftHalfTransform     = Mat4.FromTRS(aftHalfPos, aftHalfRot, Vec3.One);
            }
            else
            {
                dmg.ForwardHalfTransform = shipM;
                dmg.AftHalfTransform     = shipM;
            }

            // Integrate detached big parts (Bridge, Engine Core, 6 Nacelles, 3 Hellguns)
            AdvanceDetachedComponent(bridgeBody, dt, out Mat4 brM);
            if (bridgeBody is not null) dmg.BridgeDetachedTransform = brM;
            AdvanceDetachedComponent(engineCoreBody, dt, out Mat4 ecM);
            if (engineCoreBody is not null) dmg.EngineCoreDetachedTransform = ecM;
            for (int n = 0; n < 6; n++)
            {
                if (nacelleBodies[n] is not null)
                {
                    AdvanceDetachedComponent(nacelleBodies[n], dt, out Mat4 nM);
                    dmg.NacelleDetachedTransform[n] = nM;
                    // Detached nacelles sputter & leak wild blue plasma + orange fuel fire!
                    dmg.NacelleGlow01[n] = MathF.Max(0f, dmg.NacelleGlow01[n] - (float)(dt * 0.22));
                }
            }
            for (int h = 0; h < 3; h++)
            {
                if (hellgunBodies[h] is not null)
                {
                    AdvanceDetachedComponent(hellgunBodies[h], dt, out Mat4 hgM);
                    dmg.HellgunDetachedTransform[h] = hgM;
                }
            }

            // Engine pulse phase
            float pulseRateHz = (2.2f + actor.EngineAccel01 * 12.0f) * System.Math.Max(0.15f, dmg.PowerLevel01);
            actor.EnginePulsePhase += (float)(2.0 * System.Math.PI * pulseRateHz * dt);

            // Evaluate camera tailored to the active destruction mode!
            var camera = EvaluateDestructionCamera(Mode, u, t, actor, dmg, sideSign, shakeEnergy, flashEnergy, rng);
            shakeEnergy *= System.Math.Exp(-dt * 4.5);
            flashEnergy *= System.Math.Exp(-dt * 10.0);

            // Process scheduled incoming enemy shots & impact explosions!
            var frameBeams = new List<VfxBeam>();
            var frameArcs = new List<VfxLightningArc>();
            var frameLights = new List<VfxPointLight>();

            foreach (var sh in shots)
            {
                if (t >= sh.FireTime && t <= sh.ImpactTime + (sh.IsSiegeBeam ? 0.35 : 0.04))
                {
                    Mat4 targetHost = GetHalfTransform(sh.TargetLocal.Z >= AvengerShipRig.KeelSnapSplitZ);
                    Vec3 hitWorld = targetHost.TransformPoint(sh.TargetLocal);
                    Vec3 startW = sh.OriginWorld;
                    if (sh.IsSiegeBeam)
                    {
                        double prog = System.Math.Clamp((t - sh.FireTime) / System.Math.Max(0.05, sh.ImpactTime - sh.FireTime), 0.0, 1.0);
                        Vec3 tip = Vec3.Lerp(startW, hitWorld, prog);
                        float fade = t > sh.ImpactTime ? (float)System.Math.Clamp(1.0 - (t - sh.ImpactTime) / 0.35, 0.0, 1.0) : 1.0f;
                        frameBeams.Add(new VfxBeam(startW, tip, sh.BeamRadius * 0.8f * fade, sh.BeamRadius * fade, 1.0f, 0.92f, 0.80f, fade, 1.0f));
                        frameBeams.Add(new VfxBeam(startW, tip, sh.BeamRadius * 2.4f * fade, sh.BeamRadius * 2.8f * fade, sh.R, sh.G, sh.B, 0.72f * fade, 0.45f));
                    }
                    else
                    {
                        double prog = System.Math.Clamp((t - sh.FireTime) / System.Math.Max(0.05, sh.ImpactTime - sh.FireTime), 0.0, 1.0);
                        Vec3 head = Vec3.Lerp(startW, hitWorld, prog);
                        Vec3 dir = (hitWorld - startW).Normalized();
                        frameBeams.Add(new VfxBeam(head - dir * 18.0, head, sh.BeamRadius * 0.5f, sh.BeamRadius, sh.R, sh.G, sh.B, 1.0f, 0.92f));
                    }
                }

                if (!sh.Impacted && t >= sh.ImpactTime)
                {
                    sh.Impacted = true;
                    bool isFwd = sh.TargetLocal.Z >= AvengerShipRig.KeelSnapSplitZ;
                    Mat4 hostM = GetHalfTransform(isFwd);
                    Vec3 hitW = hostM.TransformPoint(sh.TargetLocal);
                    Vec3 normW = hostM.TransformDirection(sh.HitNormalLocal).Normalized();

                    bool ventAtmo = sh.DecalTexture == AvengerShipRig.DecalArmorBreach;
                    AddHullDecal(sh.TargetLocal, sh.HitNormalLocal, sh.DecalTexture, sh.DecalSize, t, fire: true, smoke: true, ventAtmo: ventAtmo);
                    SpawnExplosion(hitW, sh.IsSiegeBeam ? 1.55f : 0.85f, addShockRing: true, t, camera);
                    SpawnStructuralDebris(hitW, normW, sh.IsSiegeBeam ? 8 : 4, 0.95f);
                    _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.HullImpactHit, sh.IsSiegeBeam ? 1.0f : 0.78f, ComputeStereoPan(hitW, camera), (float)(0.88 + rng.NextDouble() * 0.25), 0.55));
                    if (ventAtmo)
                        _audioEvents.Add(new FilmAudioEvent(t + 0.05, FilmAudioEventKind.HullBreachDecompression, 0.90f, ComputeStereoPan(hitW, camera), (float)(0.92 + rng.NextDouble() * 0.16), 2.3));

                    // Impart subtle impact roll/kick!
                    shipAngVel += new Vec3((rng.NextDouble() - 0.5) * 3.0, -sideSign * 1.4, -sideSign * 3.8);
                    sh.OnImpact?.Invoke();
                }
            }

            // Trigger Bridge Decapitation explosion if flagged by timeline
            if (bridgeBoomTriggered && !dmg.BridgeDetached)
            {
                dmg.BridgeDetached = true;
                dmg.BridgePower01 = 0.0f;
                Mat4 aftM = GetHalfTransform(false);
                Vec3 brBaseW = aftM.TransformPoint(AvengerBridgeBuilder.DefaultMountPositionInAvenger);
                bridgeBody = new DebrisBody
                {
                    AssetId = AvengerShipRig.AssetBridgeCitadel,
                    Pos = brBaseW,
                    Vel = shipVel * 0.55 + actor.WorldUp * 15.0 - actor.WorldForward * 7.5 + actor.WorldRight * (-sideSign * 6.0),
                    RotDeg = shipRot,
                    AngVelDeg = new Vec3(34.0, -24.0 * sideSign, 42.0 * sideSign),
                    Charred01 = 0.65f,
                    EmitFire = true,
                    EmitSmoke = true,
                    TrailDuration = 8.0
                };
                AddHullDecal(new Vec3(0, 8.78, -30.4), Vec3.UnitY, AvengerShipRig.DecalArmorBreach, 11.5f, t, fire: true, smoke: true, ventAtmo: true);
                SpawnExplosion(brBaseW + actor.WorldUp * 3.0, 1.55f, addShockRing: true, t, camera);
                SpawnStructuralDebris(brBaseW, actor.WorldUp, 12, 1.15f);
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.MetalShearSnap, 0.95f, ComputeStereoPan(brBaseW, camera), 0.88f, 1.2));
                _audioEvents.Add(new FilmAudioEvent(t + 0.15, FilmAudioEventKind.PowerDownSpool, 0.90f, 0f, 1.0f, 2.8));
            }

            // Trigger Reactor Breach if time arrived
            if ((Mode == ShipDestructionMode.ReactorBreach && u >= 0.54) ||
                (Mode == ShipDestructionMode.FullDestructionReel && u >= 0.78))
            {
                TriggerReactorBreach(t, camera);
            }

            // Engine blue exhaust particles for still-powered intact nacelles
            if (dmg.PowerLevel01 > 0.08f)
                SpawnEngineParticles(rng, particles, actor, dmg, actor.EngineThrottle01, actor.EngineAccel01, dt);

            // Emit continuous fire, thick dark smoke, electrical sparks, AND pressurized atmosphere venting from every hull decal!
            foreach (var dec in decals)
            {
                double age = t - dec.CreatedAt;
                Mat4 hostM = GetHalfTransform(dec.OnForwardHalf);
                Vec3 posW = hostM.TransformPoint(dec.ShipLocalPos);
                Vec3 normW = hostM.TransformDirection(dec.ShipLocalNormal).Normalized();

                // 1. Brief violent pressurized ATMOSPHERE + OXYGEN-FED FIRE venting from hull breaches!
                if (dec.VentAtmosphere && age >= 0.0 && age < dec.VentDuration)
                {
                    float ventStrength = (float)System.Math.Pow(1.0 - age / dec.VentDuration, 1.15);
                    int atmoCount = 3 + (int)(ventStrength * 6);
                    for (int k = 0; k < atmoCount; k++)
                    {
                        Vec3 jetDir = (normW + RandomUnitSphere(rng) * (0.28 + (1f - ventStrength) * 0.25)).Normalized();
                        double jetSpeed = (22.0 + rng.NextDouble() * 36.0) * ventStrength;
                        // Frosted white-cyan vacuum decompression mist (alpha-blended!)
                        particles.Add(new SimParticle
                        {
                            Pos = posW + RandomUnitSphere(rng) * 0.8,
                            Vel = shipVel * 0.5 + jetDir * jetSpeed,
                            Age = 0,
                            Lifetime = 0.55 + rng.NextDouble() * 0.45,
                            SizeStart = 1.4f + (float)rng.NextDouble() * 1.2f,
                            SizeEnd = 6.2f + (float)rng.NextDouble() * 4.5f,
                            Stretch = 0.28f,
                            R0 = 0.80f, G0 = 0.92f, B0 = 1.00f,
                            R1 = 0.55f, G1 = 0.72f, B1 = 0.88f,
                            AlphaStart = 0.46f * ventStrength,
                            CoreWhite = 0f,
                            IsAlphaBlended = true
                        });
                    }
                    // Brief oxygen-fed jet of flame during first 55% of breach venting!
                    if (age < dec.VentDuration * 0.58)
                    {
                        float fStr = (float)(1.0 - age / (dec.VentDuration * 0.58));
                        for (int k = 0; k < 3; k++)
                        {
                            Vec3 jetDir = (normW + RandomUnitSphere(rng) * 0.22).Normalized();
                            particles.Add(new SimParticle
                            {
                                Pos = posW + normW * 0.4,
                                Vel = shipVel * 0.5 + jetDir * (18.0 + rng.NextDouble() * 24.0) * fStr,
                                Age = 0,
                                Lifetime = 0.24 + rng.NextDouble() * 0.20,
                                SizeStart = 1.6f * fStr + 0.6f,
                                SizeEnd = 3.8f * fStr + 0.8f,
                                Stretch = 0.35f,
                                R0 = 1.0f, G0 = 0.78f, B0 = 0.22f,
                                R1 = 0.98f, G1 = 0.24f, B1 = 0.02f,
                                AlphaStart = 0.85f * fStr,
                                CoreWhite = 0.75f
                            });
                        }
                    }
                }

                // 2. Flickering hull deck fires pouring out of craters & breaches!
                if (dec.EmitFire && rng.NextDouble() < 0.78)
                {
                    Vec3 drift = (normW * 0.65 - actor.WorldForward * 0.35 + RandomUnitSphere(rng) * 0.25).Normalized();
                    particles.Add(new SimParticle
                    {
                        Pos = posW + RandomUnitSphere(rng) * (dec.Width * 0.22),
                        Vel = shipVel * 0.4 + drift * (7.0 + rng.NextDouble() * 14.0),
                        Age = 0,
                        Lifetime = 0.35 + rng.NextDouble() * 0.35,
                        SizeStart = 1.3f + (float)rng.NextDouble() * 1.4f,
                        SizeEnd = 3.2f + (float)rng.NextDouble() * 2.2f,
                        Stretch = 0.20f,
                        R0 = 1.00f, G0 = 0.64f, B0 = 0.12f,
                        R1 = 0.92f, G1 = 0.16f, B1 = 0.02f,
                        AlphaStart = 0.78f,
                        CoreWhite = 0.55f
                    });
                    if (frameLights.Count < 4)
                        frameLights.Add(new VfxPointLight(posW + normW * 2.0, 1.0f, 0.45f, 0.10f, 3.2f, 24f));
                }

                // 3. Thick billowing dark-grey/black smoke streaming off every battle scar!
                if (dec.EmitSmoke && rng.NextDouble() < 0.88)
                {
                    Vec3 smokeDir = (normW * 0.55 - actor.WorldForward * 0.55 + RandomUnitSphere(rng) * 0.22).Normalized();
                    float sh = 0.07f + (float)rng.NextDouble() * 0.09f;
                    particles.Add(new SimParticle
                    {
                        Pos = posW + normW * 0.6 + RandomUnitSphere(rng) * (dec.Width * 0.25),
                        Vel = shipVel * 0.3 + smokeDir * (9.0 + rng.NextDouble() * 14.0),
                        Age = 0,
                        Lifetime = 1.35 + rng.NextDouble() * 1.35,
                        SizeStart = 2.0f + (float)rng.NextDouble() * 1.6f,
                        SizeEnd = 8.2f + (float)rng.NextDouble() * 5.2f,
                        Stretch = 0f,
                        R0 = sh * 1.3f, G0 = sh * 1.2f, B0 = sh,
                        R1 = sh * 0.5f, G1 = sh * 0.5f, B1 = sh * 0.55f,
                        AlphaStart = 0.62f,
                        CoreWhite = 0f,
                        IsAlphaBlended = true
                    });
                }

                // 4. Crackling torn-conduit electrical sparks!
                if (rng.NextDouble() < 0.18 && dmg.PowerLevel01 > 0.04f)
                {
                    frameArcs.Add(BuildArc(rng, posW, posW + normW * 2.5 + RandomUnitSphere(rng) * 2.8, 6, 0.85, 2.2f, 0.35f, 0.82f, 1.0f, 0.90f));
                }
            }

            // Broken midship fracture seam fires, smoke & electrical arcs whenever HullSnappedInHalf!
            if (dmg.HullSnappedInHalf)
            {
                foreach (bool isFwd in new[] { true, false })
                {
                    Mat4 hm = GetHalfTransform(isFwd);
                    Vec3 seamC = hm.TransformPoint(new Vec3(0, -1.0, AvengerShipRig.KeelSnapSplitZ));
                    Vec3 outAx = hm.TransformDirection(new Vec3(0, 0, isFwd ? -1.0 : 1.0)).Normalized();
                    for (int k = 0; k < 3; k++)
                    {
                        Vec3 p0 = seamC + RandomUnitSphere(rng) * 4.2;
                        particles.Add(new SimParticle
                        {
                            Pos = p0,
                            Vel = (isFwd ? fwdHalfVel : aftHalfVel) * 0.4 + outAx * (10.0 + rng.NextDouble() * 16.0) + RandomUnitSphere(rng) * 6.0,
                            Age = 0,
                            Lifetime = 0.45 + rng.NextDouble() * 0.45,
                            SizeStart = 2.2f, SizeEnd = 5.4f, Stretch = 0.18f,
                            R0 = 1.0f, G0 = 0.58f, B0 = 0.10f, R1 = 0.92f, G1 = 0.14f, B1 = 0.02f,
                            AlphaStart = 0.78f, CoreWhite = 0.58f
                        });
                        float sh = 0.07f + (float)rng.NextDouble() * 0.08f;
                        particles.Add(new SimParticle
                        {
                            Pos = p0,
                            Vel = (isFwd ? fwdHalfVel : aftHalfVel) * 0.3 + outAx * (7.0 + rng.NextDouble() * 12.0) + RandomUnitSphere(rng) * 5.0,
                            Age = 0,
                            Lifetime = 1.6 + rng.NextDouble() * 1.2,
                            SizeStart = 3.0f, SizeEnd = 10.5f, Stretch = 0f,
                            R0 = sh, G0 = sh, B0 = sh, R1 = sh * 0.5f, G1 = sh * 0.5f, B1 = sh * 0.55f,
                            AlphaStart = 0.58f, CoreWhite = 0f, IsAlphaBlended = true
                        });
                    }
                    if (rng.NextDouble() < 0.35)
                        frameArcs.Add(BuildArc(rng, seamC + RandomUnitSphere(rng) * 3.5, seamC + outAx * 4.5 + RandomUnitSphere(rng) * 4.0, 6, 1.1, 2.5f, 0.35f, 0.85f, 1.0f, 0.88f));
                }
            }

            // Internal overload glowing vents & lightning cracks right before Reactor Breach!
            if (dmg.InternalOverload01 > 0.08f && !reactorBoomTriggered)
            {
                int arcs = 2 + (int)(dmg.InternalOverload01 * 7);
                for (int a = 0; a < arcs; a++)
                {
                    Vec3 pA = actor.WorldTransform.TransformPoint(new Vec3((rng.NextDouble() - 0.5) * 14.0, (rng.NextDouble() - 0.5) * 10.0, -45.0 + rng.NextDouble() * 80.0));
                    Vec3 pB = pA + RandomUnitSphere(rng) * (8.0 + dmg.InternalOverload01 * 12.0);
                    frameArcs.Add(BuildArc(rng, pA, pB, 7, 1.5, 3.2f, 1.0f, 0.55f + 0.35f * dmg.InternalOverload01, 0.18f, 0.92f));
                }
                if (frameLights.Count < 4)
                    frameLights.Add(new VfxPointLight(actor.WorldTransform.TransformPoint(new Vec3(0, 0, -24.0)), 1.0f, 0.52f, 0.12f, 14.0f * dmg.InternalOverload01, 95f));
            }

            // Power-loss electrical short pops on bridge & superstructure while flickering down!
            if (Mode == ShipDestructionMode.PowerLoss && dmg.PowerLevel01 > 0.05f && dmg.PowerLevel01 < 0.88f && rng.NextDouble() < 0.35)
            {
                Vec3 popLoc = actor.WorldTransform.TransformPoint(new Vec3((rng.NextDouble() - 0.5) * 10.0, 4.0 + rng.NextDouble() * 10.0, -35.0 + rng.NextDouble() * 65.0));
                frameArcs.Add(BuildArc(rng, popLoc, popLoc + RandomUnitSphere(rng) * 5.0, 6, 1.1, 2.5f, 0.30f, 0.78f, 1.0f, 0.92f));
                for (int sp = 0; sp < 6; sp++)
                {
                    particles.Add(new SimParticle
                    {
                        Pos = popLoc, Vel = shipVel * 0.5 + RandomUnitSphere(rng) * 18.0,
                        Age = 0, Lifetime = 0.35, SizeStart = 0.75f, SizeEnd = 0.15f, Stretch = 0.35f,
                        R0 = 0.55f, G0 = 0.90f, B0 = 1.0f, R1 = 1.0f, G1 = 0.55f, B1 = 0.15f,
                        AlphaStart = 0.95f, CoreWhite = 0.95f
                    });
                }
            }

            // Update free-flying debris trails (including detached nacelles spewing blue plasma & fire!)
            void EmitTrailForBody(DebrisBody? db)
            {
                if (db is null || db.Age > db.TrailDuration) return;
                if (db.EmitBluePlasma && rng.NextDouble() < 0.92)
                {
                    particles.Add(new SimParticle
                    {
                        Pos = db.Pos + RandomUnitSphere(rng) * 1.4,
                        Vel = db.Vel * 0.25 + RandomUnitSphere(rng) * 18.0,
                        Age = 0, Lifetime = 0.45 + rng.NextDouble() * 0.35,
                        SizeStart = 1.9f, SizeEnd = 4.2f, Stretch = 0.30f,
                        R0 = 0.15f, G0 = 0.65f, B0 = 1.00f, R1 = 0.04f, G1 = 0.22f, B1 = 0.98f,
                        AlphaStart = 0.75f, CoreWhite = 0.48f
                    });
                }
                if (db.EmitFire && rng.NextDouble() < 0.72)
                {
                    particles.Add(new SimParticle
                    {
                        Pos = db.Pos + RandomUnitSphere(rng) * 1.2,
                        Vel = db.Vel * 0.25 + RandomUnitSphere(rng) * 10.0,
                        Age = 0, Lifetime = 0.40 + rng.NextDouble() * 0.35,
                        SizeStart = 1.6f, SizeEnd = 3.8f, Stretch = 0.15f,
                        R0 = 1.0f, G0 = 0.62f, B0 = 0.12f, R1 = 0.92f, G1 = 0.16f, B1 = 0.02f,
                        AlphaStart = 0.75f, CoreWhite = 0.50f
                    });
                }
                if (db.EmitSmoke && rng.NextDouble() < 0.75)
                {
                    float sh = 0.08f + (float)rng.NextDouble() * 0.08f;
                    particles.Add(new SimParticle
                    {
                        Pos = db.Pos + RandomUnitSphere(rng) * 1.5,
                        Vel = db.Vel * 0.18 + RandomUnitSphere(rng) * 5.0,
                        Age = 0, Lifetime = 1.5 + rng.NextDouble() * 1.2,
                        SizeStart = 2.4f, SizeEnd = 9.0f, Stretch = 0f,
                        R0 = sh, G0 = sh, B0 = sh, R1 = sh * 0.5f, G1 = sh * 0.5f, B1 = sh * 0.55f,
                        AlphaStart = 0.56f, CoreWhite = 0f, IsAlphaBlended = true
                    });
                }
            }

            EmitTrailForBody(bridgeBody);
            EmitTrailForBody(engineCoreBody);
            foreach (var nb in nacelleBodies) EmitTrailForBody(nb);
            foreach (var hb in hellgunBodies) EmitTrailForBody(hb);
            foreach (var db in debris)
            {
                db.Age += dt;
                db.Pos += db.Vel * dt;
                db.RotDeg += db.AngVelDeg * dt;
                EmitTrailForBody(db);
            }

            // Update wild cook-off missiles spiraling erratically with bright orange trails!
            for (int i = wildMissiles.Count - 1; i >= 0; i--)
            {
                var wm = wildMissiles[i];
                wm.AgeSeconds += dt;
                if (!wm.Alive) { wildMissiles.RemoveAt(i); continue; }
                // Wild corkscrew steering!
                Vec3 spiral = new(System.Math.Sin(wm.AgeSeconds * 11.0 + wm.Id), System.Math.Cos(wm.AgeSeconds * 9.5 + wm.Id * 2), System.Math.Sin(wm.AgeSeconds * 7.0));
                Vec3 dir = (wm.Velocity.Normalized() + spiral * (2.6 * dt)).Normalized();
                wm.Velocity = dir * System.Math.Min(150.0, wm.Velocity.Length + 65.0 * dt);
                wm.Position += wm.Velocity * dt;

                Vec3 tailPos = wm.Position - dir * 0.9;
                frameBeams.Add(new VfxBeam(tailPos, tailPos - dir * 11.0, 0.85f, 0.15f, 1.0f, 0.44f, 0.04f, 0.85f, 0.55f));
                for (int k = 0; k < 5; k++)
                {
                    particles.Add(new SimParticle
                    {
                        Pos = tailPos - wm.Velocity * (dt * k / 5.0),
                        Vel = -dir * 20.0 + RandomUnitSphere(rng) * 3.5,
                        Age = 0, Lifetime = 0.45 + rng.NextDouble() * 0.30,
                        SizeStart = 1.0f, SizeEnd = 2.8f, Stretch = 0.50f,
                        R0 = 1.0f, G0 = 0.48f, B0 = 0.05f, R1 = 0.92f, G1 = 0.16f, B1 = 0.01f,
                        AlphaStart = 0.78f, CoreWhite = 0.42f
                    });
                }
            }

            // Advance particles & shock rings
            AdvanceParticles(particles, dt);
            var frameRings = new List<VfxShockRing>(shockRings.Count);
            for (int i = shockRings.Count - 1; i >= 0; i--)
            {
                var sr = shockRings[i];
                sr.Age += dt;
                if (sr.Age >= sr.Lifetime) { shockRings.RemoveAt(i); continue; }
                float f = (float)(sr.Age / sr.Lifetime);
                float ease = 1f - (1f - f) * (1f - f);
                frameRings.Add(new VfxShockRing(sr.Center, sr.Axis,
                    sr.RadiusStart + (sr.RadiusEnd - sr.RadiusStart) * ease,
                    sr.Thickness * (1f - 0.45f * f), sr.R, sr.G, sr.B, (1f - f) * (1f - f)));
            }

            // Assemble FilmFrameState
            var frameState = new FilmFrameState
            {
                TimeSeconds = t,
                FrameIndex = frame,
                Camera = camera,
                HudCaption = GetDestructionCaption(Mode, u, dmg)
            };

            // 1. All separable Avenger assemblies
            AvengerShipRig.EmitFracturableActorDrawCalls(actor, dmg, frameState.Meshes);

            // 2. Flying 3D armor slabs & twisted girder debris
            foreach (var db in debris)
            {
                frameState.Meshes.Add(new MeshDrawCall(
                    db.AssetId,
                    Mat4.FromTRS(db.Pos, db.RotDeg, db.Scale),
                    null,
                    GlobalEmissiveScale: db.Age < 2.5 ? 1.0f : 0.25f,
                    GlobalAlbedoScale: 1.0f - db.Charred01 * 0.55f));
            }

            // 3. Wild cook-off missiles
            var mslOv = new Dictionary<string, MaterialGlowOverride>(StringComparer.OrdinalIgnoreCase)
            {
                ["msl_thruster_glow"] = new(4.8f, 4.0f, 1.0f, 0.48f, 0.08f, 0.95f)
            };
            foreach (var wm in wildMissiles)
                frameState.Meshes.Add(new MeshDrawCall(AvengerShipRig.AssetMissile, wm.BuildModelMatrix(), mslOv));

            // 4. 3D Battle-Damage Sticker Decals locked onto their respective Forward/Aft hull half!
            foreach (var dec in decals)
            {
                Mat4 hm = GetHalfTransform(dec.OnForwardHalf);
                double age = t - dec.CreatedAt;
                float heat = (float)System.Math.Clamp(System.Math.Exp(-age * 0.35), 0.12, 1.0);
                frameState.Decals.Add(new VfxDecal(
                    dec.TexturePath,
                    hm.TransformPoint(dec.ShipLocalPos),
                    hm.TransformDirection(dec.ShipLocalNormal).Normalized(),
                    hm.TransformDirection(dec.ShipLocalRight).Normalized(),
                    hm.TransformDirection(dec.ShipLocalUp).Normalized(),
                    dec.Width,
                    dec.Height,
                    Opacity: 0.96f,
                    HeatGlow01: heat));
            }

            // 5. Blue engine flame cones on intact powered nacelles
            float engPulse = 0.5f + 0.5f * MathF.Sin(actor.EnginePulsePhase);
            for (int n = 0; n < 6; n++)
            {
                if (dmg.NacelleDetached[n] || !dmg.NacelleVisible[n]) continue;
                float nPwr = dmg.NacelleGlow01[n] * dmg.PowerLevel01;
                if (nPwr < 0.06f) continue;
                Mat4 aftM = GetHalfTransform(false);
                Vec3 exitW = aftM.TransformPoint(AvengerShipRig.EngineNozzleExits[n]);
                Vec3 aftDir = -aftM.TransformDirection(Vec3.UnitZ).Normalized();
                float cLen = (4.5f + actor.EngineThrottle01 * 5.5f + actor.EngineAccel01 * 11.0f) * nPwr;
                frameBeams.Add(new VfxBeam(exitW - aftDir * 1.0, exitW + aftDir * (cLen * 0.55), 1.3f * nPwr, 0.14f, 0.18f, 0.68f, 1.0f, 0.85f * nPwr, 0.60f));
                frameBeams.Add(new VfxBeam(exitW, exitW + aftDir * cLen, 2.0f * nPwr, 0.12f, 0.04f, 0.34f, 1.0f, 0.55f * nPwr * (0.75f + 0.25f * engPulse), 0.15f));
            }

            // 6. Emit simulated particles (both additive fire/plasma & alpha-blended smoke/vapor!)
            foreach (var p in particles)
            {
                float age01 = (float)System.Math.Clamp(p.Age / p.Lifetime, 0.0, 1.0);
                float size = p.SizeStart + (p.SizeEnd - p.SizeStart) * age01;
                float r = p.R0 + (p.R1 - p.R0) * age01;
                float g = p.G0 + (p.G1 - p.G0) * age01;
                float b = p.B0 + (p.B1 - p.B0) * age01;
                float alpha = p.IsAlphaBlended
                    ? p.AlphaStart * MathF.Sin(MathF.Min(1f, age01 * 4f) * MathF.PI * 0.5f) * (1f - age01)
                    : p.AlphaStart * (1f - age01) * (1f - age01 * 0.4f);
                if (alpha <= 0.01f) continue;
                frameState.Particles.Add(new VfxParticle(p.Pos, p.Vel, size, p.Stretch, r, g, b, alpha, p.CoreWhite * (1f - age01 * 0.5f), p.IsAlphaBlended));
            }

            frameState.Beams.AddRange(frameBeams);
            frameState.LightningArcs.AddRange(frameArcs);
            frameState.ShockRings.AddRange(frameRings);
            frameState.DynamicLights.AddRange(frameLights);
            _frames.Add(frameState);

            // Continuous audio telemetry (fades out naturally during power loss!)
            Vec3 sternW = GetHalfTransform(false).TransformPoint(new Vec3(0, 0, -64.0));
            float prox = (float)System.Math.Clamp(110.0 / System.Math.Max(30.0, (camera.Eye - sternW).Length), 0.2, 1.25);
            _audioTelemetry.Add(new FilmAudioTelemetry(
                TimeSeconds: t,
                EngineThrottle: actor.EngineThrottle01 * dmg.PowerLevel01,
                EngineAcceleration01: actor.EngineAccel01 * dmg.PowerLevel01,
                EnginePulseRateHz: pulseRateHz,
                EngineCameraProximity: prox,
                EngineStereoPan: ComputeStereoPan(sternW, camera),
                SpinalMacCharge01: dmg.InternalOverload01,
                ActiveMissilesCount: wildMissiles.Count,
                EngineProfile: EngineSoundProfile.CapitalWarshipCort));
        }
    }

    private void ConfigureModeImpactSchedule(
        ShipDestructionMode mode, double duration, double sideSign, Random rng,
        List<IncomingShot> shots,
        Action<Vec3, Vec3, string, float, double, bool, bool, bool> addDecal,
        Action<int, double, FilmCameraState, float> detachNacelle,
        Action<double, FilmCameraState> triggerKeelSnap,
        Action flagBridgeBoom,
        ref AvengerActorState actor,
        AvengerDamageState dmg,
        Action<Vec3, float, bool, double, FilmCameraState, bool> spawnExpl,
        Action<Vec3, Vec3, int, float> spawnDebris)
    {
        Vec3 enemyFar = new(sideSign * 220.0, 48.0, 140.0);

        void QueueHit(double frac, Vec3 localPos, Vec3 localNorm, string decalTex, float decalSize, bool isSiege = false, Action? onHit = null)
        {
            double hitT = duration * frac;
            shots.Add(new IncomingShot
            {
                FireTime = System.Math.Max(0.05, hitT - (isSiege ? 0.42 : 0.30)),
                ImpactTime = hitT,
                OriginWorld = enemyFar + new Vec3(0, (rng.NextDouble() - 0.5) * 40, (rng.NextDouble() - 0.5) * 80),
                TargetLocal = localPos,
                HitNormalLocal = localNorm,
                DecalTexture = decalTex,
                DecalSize = decalSize,
                IsSiegeBeam = isSiege,
                BeamRadius = isSiege ? 1.85f : 0.65f,
                R = isSiege ? 1.0f : 1.0f,
                G = isSiege ? 0.30f : 0.45f,
                B = isSiege ? 0.14f : 0.10f,
                OnImpact = onHit
            });
        }

        switch (mode)
        {
            case ShipDestructionMode.PowerLoss:
                // Single EMP/reactor hit knocks out the power grid cleanly -> slow cascading shutdown!
                QueueHit(0.14, new(sideSign * 8.2, 1.8, -22.0), new(sideSign, 0.2, 0), AvengerShipRig.DecalScorchBlast, 7.5f);
                break;

            case ShipDestructionMode.BattleDamageAndFire:
                QueueHit(0.12, new(sideSign * 6.0, 1.5,  22.0), new(sideSign, 0.15, 0), AvengerShipRig.DecalScorchBlast, 8.2f);
                QueueHit(0.24, new(sideSign * 5.9, 3.2,   4.0), new(sideSign, 0.20, 0), AvengerShipRig.DecalSlashedBurn, 11.0f);
                QueueHit(0.36, new(sideSign * 9.8, 0.8, -26.0), new(sideSign, 0.15, 0), AvengerShipRig.DecalArmorBreach, 9.2f);
                QueueHit(0.48, new(sideSign * 4.2, 8.5,  32.0), new(0.2 * sideSign, 1.0, 0), AvengerShipRig.DecalScorchBlast, 8.5f);
                QueueHit(0.60, new(sideSign * 6.0, 0.2,  38.0), new(sideSign, 0.10, 0.2), AvengerShipRig.DecalSlashedBurn, 10.5f);
                QueueHit(0.72, new(sideSign * 9.6, 3.6, -18.0), new(sideSign, 0.35, 0), AvengerShipRig.DecalArmorBreach, 9.6f);
                QueueHit(0.84, new(sideSign * 5.8, 2.2,  14.0), new(sideSign, 0.18, 0), AvengerShipRig.DecalScorchBlast, 9.0f);
                break;

            case ShipDestructionMode.HullBreachVenting:
                QueueHit(0.16, new(sideSign * 6.0, 2.2,  20.0), new(sideSign, 0.12, 0), AvengerShipRig.DecalArmorBreach, 11.5f);
                QueueHit(0.38, new(sideSign * 9.9, 1.2, -24.0), new(sideSign, 0.15, 0), AvengerShipRig.DecalArmorBreach, 12.2f);
                QueueHit(0.58, new(sideSign * 5.8, 3.0,  36.0), new(sideSign, 0.20, 0.15), AvengerShipRig.DecalArmorBreach, 10.5f);
                break;

            case ShipDestructionMode.EnginesShearedOff:
                QueueHit(0.16, new(sideSign * 9.2, -2.0, -48.0), new(sideSign, 0.1, -0.3), AvengerShipRig.DecalScorchBlast, 8.5f);
                QueueHit(0.32, new(sideSign * 3.5,  5.0, -49.0), new(sideSign * 0.4, 0.7, -0.4), AvengerShipRig.DecalArmorBreach, 8.0f);
                QueueHit(0.50, new(-sideSign * 3.5, -2.0, -49.0), new(-sideSign * 0.3, -0.4, -0.5), AvengerShipRig.DecalArmorBreach, 8.0f);
                break;

            case ShipDestructionMode.BridgeDecapitation:
                QueueHit(0.18, new(sideSign * 9.5, 3.5, -28.0), new(sideSign, 0.3, 0), AvengerShipRig.DecalScorchBlast, 8.5f);
                QueueHit(0.34, new(sideSign * 3.2, 13.5, -30.5), new(sideSign, 0.2, 0.2), AvengerShipRig.DecalArmorBreach, 9.5f, isSiege: true, onHit: flagBridgeBoom);
                break;

            case ShipDestructionMode.MagazineCookOff:
                QueueHit(0.14, new(0.0, 7.6,  9.0), new(0, 1, 0), AvengerShipRig.DecalArmorBreach, 9.5f);
                QueueHit(0.26, new(sideSign * 6.0, -1.2,  3.1), new(sideSign, 0, 0), AvengerShipRig.DecalArmorBreach, 9.0f);
                QueueHit(0.42, new(0.0, 8.8, 33.0), new(0, 1, 0), AvengerShipRig.DecalScorchBlast, 9.2f);
                break;

            case ShipDestructionMode.KeelSnapInHalf:
                QueueHit(0.16, new(sideSign * 6.0, 2.0,  8.0), new(sideSign, 0.15, 0), AvengerShipRig.DecalSlashedBurn, 10.0f);
                QueueHit(0.36, new(sideSign * 6.0, 0.5,  AvengerShipRig.KeelSnapSplitZ), new(sideSign, 0.1, 0), AvengerShipRig.DecalArmorBreach, 13.0f, isSiege: true);
                break;

            case ShipDestructionMode.ReactorBreach:
                QueueHit(0.12, new(sideSign * 9.8, 0.8, -26.0), new(sideSign, 0.15, 0), AvengerShipRig.DecalArmorBreach, 10.5f);
                QueueHit(0.24, new(sideSign * 6.0, 1.5, -14.0), new(sideSign, 0.15, 0), AvengerShipRig.DecalSlashedBurn, 11.0f);
                break;

            case ShipDestructionMode.FullDestructionReel:
                // Escalating barrage: battle damage -> hull breach -> engine hit -> keel-breaker siege shot -> reactor breach!
                QueueHit(0.08, new(sideSign * 6.0, 2.4,  24.0), new(sideSign, 0.15, 0), AvengerShipRig.DecalScorchBlast, 8.8f);
                QueueHit(0.17, new(sideSign * 5.9, 1.8,  11.0), new(sideSign, 0.15, 0), AvengerShipRig.DecalSlashedBurn, 10.5f);
                QueueHit(0.27, new(sideSign * 6.0, 2.2,  33.0), new(sideSign, 0.15, 0), AvengerShipRig.DecalArmorBreach, 11.2f);
                QueueHit(0.44, new(sideSign * 9.6, -1.8, -46.0), new(sideSign, 0.1, -0.3), AvengerShipRig.DecalArmorBreach, 9.5f);
                QueueHit(0.61, new(sideSign * 6.0, 0.5,  AvengerShipRig.KeelSnapSplitZ), new(sideSign, 0.1, 0), AvengerShipRig.DecalArmorBreach, 13.0f, isSiege: true);
                break;
        }
    }

    private void EvaluateModeStateCurves(
        ShipDestructionMode mode, double u, double t, double dt, Random rng,
        AvengerActorState actor, AvengerDamageState dmg,
        ref Vec3 shipAngVel, ref Vec3 shipVel,
        ref bool powerDownTriggered, ref bool reactorAlarmTriggered,
        ref bool bridgeBoomTriggered, ref DebrisBody? bridgeBody,
        ref bool keelSnapTriggered,
        ref double nextSecExplTime, ref double nextCookoffMissileTime, ref int cookoffSlot,
        List<ActiveMissileState> wildMissiles, List<AttachedDecal> decals,
        Func<bool, Mat4> getHalfTransform,
        Action<Vec3, Vec3, string, float, double, bool, bool, bool> addDecal,
        Action<int, double, FilmCameraState, float> detachNacelle,
        Action<double, FilmCameraState> triggerKeelSnap,
        Action<double, FilmCameraState> triggerReactorBreach,
        Action<Vec3, float, bool, double, FilmCameraState, bool> spawnExpl,
        Action<Vec3, Vec3, int, float> spawnDebris,
        out FilmCameraState? _)
    {
        _ = null;
        var dummyCam = new FilmCameraState(actor.WorldPosition + new Vec3(80, 30, 80), actor.WorldPosition, Vec3.UnitY, 45);
        actor.EngineThrottle01 = 0.55f;
        actor.EngineAccel01 = 0.35f;

        switch (mode)
        {
            case ShipDestructionMode.PowerLoss:
            {
                if (u < 0.16)
                {
                    dmg.PowerLevel01 = 1.0f;
                    actor.EngineThrottle01 = 0.72f;
                    actor.EngineAccel01 = 0.58f;
                }
                else if (u < 0.68)
                {
                    if (!powerDownTriggered)
                    {
                        powerDownTriggered = true;
                        _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.PowerDownSpool, 1.0f, 0f, 1.0f, (0.55 * Config.DurationSeconds)));
                    }
                    // Realistic brownout sputter & cascading power-grid collapse!
                    float f = (float)((u - 0.16) / 0.52);
                    float baseDecay = MathF.Pow(1.0f - f, 1.45f);
                    float flicker = MathF.Sin((float)(t * 23.0)) * MathF.Cos((float)(t * 37.0)) > 0.38f ? 0.35f * (1f - f) : 0f;
                    if (f > 0.32f && f < 0.44f) baseDecay *= 0.22f; // Dramatic brownout dip then brief surge!
                    else if (f >= 0.44f && f < 0.54f) baseDecay = MathF.Min(0.62f, baseDecay + 0.28f);
                    dmg.PowerLevel01 = System.Math.Clamp(baseDecay + flicker, 0f, 1f);
                    actor.EngineThrottle01 = 0.65f * dmg.PowerLevel01;
                    actor.EngineAccel01 = 0.45f * dmg.PowerLevel01;

                    if (rng.NextDouble() < 0.08)
                        _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.PowerFlickerBuzz, 0.55f, (float)(rng.NextDouble() * 1.2 - 0.6), (float)(0.85 + rng.NextDouble() * 0.3), 0.14));

                    // Turrets slowly droop dead as power dies
                    for (int h = 0; h < 3; h++)
                        actor.HellgunPitchDeg[h] = actor.HellgunPitchDeg[h] + (2.5 - actor.HellgunPitchDeg[h]) * dt * 0.8;
                }
                else
                {
                    // Pitch-black dead drifting battlecruiser!
                    dmg.PowerLevel01 = 0.0f;
                    actor.EngineThrottle01 = 0.0f;
                    actor.EngineAccel01 = 0.0f;
                }

                // Gentle helpless roll/list as thrusters die
                if (u > 0.25)
                {
                    shipAngVel = Vec3.Lerp(shipAngVel, new Vec3(-1.8, 1.2, 4.5), dt * 0.9);
                    shipVel *= (1.0 - dt * 0.18);
                }
                break;
            }

            case ShipDestructionMode.BattleDamageAndFire:
            {
                dmg.HullCharred01 = (float)System.Math.Clamp(u * 0.55, 0.0, 0.55);
                dmg.PowerLevel01 = (float)System.Math.Clamp(1.0 - u * 0.52 + MathF.Sin((float)(t * 17.0)) * 0.08f * (float)u, 0.35, 1.0);
                actor.EngineThrottle01 = 0.50f * dmg.PowerLevel01;
                actor.EngineAccel01 = 0.28f * dmg.PowerLevel01;
                shipAngVel = Vec3.Lerp(shipAngVel, new Vec3(-1.2, -1.5, 3.8 * u), dt * 0.8);
                break;
            }

            case ShipDestructionMode.HullBreachVenting:
            {
                dmg.HullCharred01 = (float)System.Math.Clamp(u * 0.40, 0.0, 0.42);
                dmg.PowerLevel01 = u < 0.42 ? 0.88f : 0.48f;
                // Venting atmosphere imparts visible sideways/roll drift!
                if (u > 0.18)
                    shipAngVel = Vec3.Lerp(shipAngVel, new Vec3(2.2, -3.5, -7.5), dt * 1.1);
                break;
            }

            case ShipDestructionMode.EnginesShearedOff:
            {
                if (u >= 0.18 && !dmg.NacelleDetached[3]) detachNacelle(3, t, dummyCam, 1.1f);
                if (u >= 0.30 && !dmg.NacelleDetached[5]) detachNacelle(5, t, dummyCam, 1.25f);
                if (u >= 0.44 && !dmg.NacelleDetached[2]) detachNacelle(2, t, dummyCam, 1.05f);
                if (u >= 0.58 && !dmg.NacelleDetached[0]) detachNacelle(0, t, dummyCam, 1.15f);
                dmg.HullCharred01 = (float)System.Math.Clamp(u * 0.48, 0.0, 0.50);
                dmg.PowerLevel01 = u > 0.60 ? (float)System.Math.Max(0.18, 1.0 - (u - 0.60) * 1.8) : 0.90f;
                // Asymmetric thrust makes ship pitch and tumble off course!
                if (u > 0.20)
                {
                    shipAngVel = Vec3.Lerp(shipAngVel, new Vec3(-5.5, 6.2, 11.5), dt * 1.2);
                    shipVel *= (1.0 - dt * 0.25);
                }
                break;
            }

            case ShipDestructionMode.BridgeDecapitation:
            {
                if (u > 0.36)
                {
                    // Ship immediately plunges into blackout after losing its command bridge!
                    dmg.PowerLevel01 = (float)System.Math.Max(0.0, 1.0 - (u - 0.36) * 2.8);
                    dmg.HullCharred01 = (float)System.Math.Min(0.45, (u - 0.34) * 0.9);
                    shipAngVel = Vec3.Lerp(shipAngVel, new Vec3(-3.0, -2.5, 8.8), dt * 1.2);
                    shipVel *= (1.0 - dt * 0.20);
                }
                break;
            }

            case ShipDestructionMode.MagazineCookOff:
            {
                dmg.HullCharred01 = (float)System.Math.Clamp(u * 0.60, 0.0, 0.62);
                dmg.PowerLevel01 = (float)System.Math.Clamp(1.0 - u * 0.72, 0.15, 1.0);
                if (u >= 0.18)
                {
                    for (int b = 0; b < 5; b++)
                    {
                        if (!dmg.DorsalVlsDoorBlownOff[b] && u >= 0.18 + b * 0.08)
                        {
                            dmg.DorsalVlsDoorBlownOff[b] = true;
                            Vec3 bayW = actor.WorldTransform.TransformPoint(AvengerShipRig.DorsalVlsLocalPositions[b] + AvengerShipRig.HullMountOffset);
                            spawnExpl(bayW, 0.95f, true, t, dummyCam, false);
                            spawnDebris(bayW, actor.WorldUp, 4, 1.25f);
                        }
                    }
                    if (!dmg.LateralSalvoDoorBlownOff[0] && u >= 0.27)
                    {
                        dmg.LateralSalvoDoorBlownOff[0] = true;
                        Vec3 lBayW = actor.WorldTransform.TransformPoint(AvengerShipRig.LateralSalvoMounts[0].LocalPos + AvengerShipRig.HullMountOffset);
                        spawnExpl(lBayW, 0.95f, true, t, dummyCam, false);
                        spawnDebris(lBayW, actor.WorldRight, 4, 1.2f);
                    }
                    if (t >= nextCookoffMissileTime && cookoffSlot < 50 && u < 0.80)
                    {
                        nextCookoffMissileTime = t + 0.24 + rng.NextDouble() * 0.16;
                        int slot = (cookoffSlot * 3) % 50;
                        cookoffSlot++;
                        if (actor.MissileStillStowed[slot])
                        {
                            actor.MissileStillStowed[slot] = false;
                            AvengerShipRig.GetMissileSlotLaunchWorld(actor, slot, out Vec3 spW, out Vec3 dW);
                            wildMissiles.Add(new ActiveMissileState
                            {
                                Id = cookoffSlot,
                                Position = spW,
                                Velocity = shipVel + (dW + RandomUnitSphere(rng) * 0.45).Normalized() * 42.0,
                                TargetPoint = spW + RandomUnitSphere(rng) * 200.0,
                                MaxLifetimeSeconds = 3.2
                            });
                            _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.MissileLaunch, 0.78f, 0f, (float)(0.85 + rng.NextDouble() * 0.35), 0.65));
                        }
                    }
                }
                break;
            }

            case ShipDestructionMode.KeelSnapInHalf:
            {
                if (u >= 0.365 && !keelSnapTriggered)
                {
                    keelSnapTriggered = true;
                    triggerKeelSnap(t, dummyCam);
                    _audioEvents.Add(new FilmAudioEvent(t + 0.3, FilmAudioEventKind.PowerDownSpool, 0.92f, 0f, 0.92f, 3.0));
                }
                if (dmg.HullSnappedInHalf)
                {
                    dmg.PowerLevel01 = (float)System.Math.Max(0.0, 1.0 - (u - 0.365) * 2.4);
                    dmg.HullCharred01 = (float)System.Math.Min(0.55, 0.18 + (u - 0.365) * 0.8);
                    if (t >= nextSecExplTime && u < 0.88)
                    {
                        nextSecExplTime = t + 0.95 + rng.NextDouble() * 0.75;
                        Mat4 hm = getHalfTransform(rng.NextDouble() < 0.5);
                        Vec3 pW = hm.TransformPoint(new Vec3((rng.NextDouble() - 0.5) * 8.0, (rng.NextDouble() - 0.5) * 6.0, AvengerShipRig.KeelSnapSplitZ));
                        spawnExpl(pW, 0.82f, false, t, dummyCam, false);
                    }
                }
                break;
            }

            case ShipDestructionMode.ReactorBreach:
            {
                if (u >= 0.20 && u < 0.54)
                {
                    if (!reactorAlarmTriggered)
                    {
                        reactorAlarmTriggered = true;
                        _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.ReactorOverloadAlarm, 1.0f, 0f, 1.0f, (0.34 * Config.DurationSeconds)));
                    }
                    dmg.InternalOverload01 = (float)System.Math.Pow((u - 0.20) / 0.34, 1.5);
                    if (t >= nextSecExplTime)
                    {
                        nextSecExplTime = t + 0.32 + (1.0 - dmg.InternalOverload01) * 0.45;
                        Vec3 pW = actor.WorldTransform.TransformPoint(new Vec3((rng.NextDouble() - 0.5) * 12.0, (rng.NextDouble() - 0.5) * 8.0, -44.0 + rng.NextDouble() * 75.0));
                        spawnExpl(pW, 0.75f + dmg.InternalOverload01 * 0.45f, false, t, dummyCam, false);
                    }
                }
                break;
            }

            case ShipDestructionMode.FullDestructionReel:
            {
                dmg.HullCharred01 = (float)System.Math.Clamp(u * 0.85, 0.0, 0.88);
                if (u >= 0.45 && !dmg.NacelleDetached[3]) detachNacelle(3, t, dummyCam, 1.1f);
                if (u >= 0.52 && !dmg.NacelleDetached[5]) detachNacelle(5, t, dummyCam, 1.2f);
                if (u >= 0.615 && !keelSnapTriggered)
                {
                    keelSnapTriggered = true;
                    triggerKeelSnap(t, dummyCam);
                }
                if (u >= 0.64 && u < 0.78)
                {
                    if (!reactorAlarmTriggered)
                    {
                        reactorAlarmTriggered = true;
                        _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.ReactorOverloadAlarm, 1.0f, 0f, 1.0f, 0.14 * Config.DurationSeconds));
                    }
                    dmg.InternalOverload01 = (float)System.Math.Pow((u - 0.64) / 0.14, 1.3);
                    dmg.PowerLevel01 = 0.25f;
                }
                else if (u < 0.64)
                {
                    dmg.PowerLevel01 = (float)System.Math.Clamp(1.0 - u * 1.15, 0.22, 1.0);
                }
                if (u > 0.20 && !dmg.HullSnappedInHalf)
                    shipAngVel = Vec3.Lerp(shipAngVel, new Vec3(-2.5, 2.2, 6.2), dt * 0.9);
                break;
            }
        }
    }

    private static void AdvanceDetachedComponent(DebrisBody? body, double dt, out Mat4 m)
    {
        if (body is null) { m = Mat4.Identity; return; }
        body.Age += dt;
        body.Pos += body.Vel * dt;
        body.RotDeg += body.AngVelDeg * dt;
        m = Mat4.FromTRS(body.Pos, body.RotDeg, body.Scale);
    }

    private static void SpawnEngineParticles(
        Random rng, List<SimParticle> particles, AvengerActorState actor, AvengerDamageState dmg,
        float throttle01, float accel01, double dt)
    {
        Mat4 aftM = dmg.HullSnappedInHalf ? dmg.AftHalfTransform : actor.WorldTransform;
        Vec3 aftFwd = aftM.TransformDirection(Vec3.UnitZ).Normalized();
        Vec3 aftRight = aftM.TransformDirection(Vec3.UnitX).Normalized();
        Vec3 aftUp = aftM.TransformDirection(Vec3.UnitY).Normalized();

        for (int n = 0; n < 6; n++)
        {
            if (dmg.NacelleDetached[n] || !dmg.NacelleVisible[n]) continue;
            float nPwr = dmg.NacelleGlow01[n] * dmg.PowerLevel01;
            if (nPwr < 0.08f) continue;

            int count = 1 + (int)(nPwr * (2 + accel01 * 5));
            double spd = (20.0 + accel01 * 62.0) * nPwr;
            Vec3 exitW = aftM.TransformPoint(AvengerShipRig.EngineNozzleExits[n]);

            for (int k = 0; k < count; k++)
            {
                double ang = rng.NextDouble() * 2.0 * System.Math.PI;
                double rad = System.Math.Sqrt(rng.NextDouble()) * 1.35;
                Vec3 jitter = aftRight * (System.Math.Cos(ang) * rad) + aftUp * (System.Math.Sin(ang) * rad);
                particles.Add(new SimParticle
                {
                    Pos = exitW + jitter - aftFwd * (rng.NextDouble() * spd * dt),
                    Vel = actor.WorldVelocity - aftFwd * spd + RandomUnitSphere(rng) * 3.0,
                    Age = 0,
                    Lifetime = 0.35 + rng.NextDouble() * 0.28,
                    SizeStart = 1.2f * nPwr + 0.4f,
                    SizeEnd = 2.6f * nPwr + 0.5f,
                    Stretch = 0.25f,
                    R0 = 0.12f, G0 = 0.54f, B0 = 1.00f,
                    R1 = 0.02f, G1 = 0.18f, B1 = 0.96f,
                    AlphaStart = 0.42f * nPwr,
                    CoreWhite = 0.28f
                });
            }
        }
    }

    private static FilmCameraState EvaluateDestructionCamera(
        ShipDestructionMode mode, double u, double t, AvengerActorState actor, AvengerDamageState dmg,
        double sideSign, double shake, double flash, Random rng)
    {
        // Choose optimal hero framing for each destruction mode!
        Vec3 camLocalStart, camLocalEnd, lookStart, lookEnd;
        switch (mode)
        {
            case ShipDestructionMode.PowerLoss:
                camLocalStart = new(sideSign * 56.0, 22.0,  62.0);
                camLocalEnd   = new(sideSign * 74.0, 14.0, -52.0);
                lookStart = new(0, 2, 0); lookEnd = new(0, 0, -10);
                break;

            case ShipDestructionMode.EnginesShearedOff:
                camLocalStart = new(sideSign * 48.0, 14.0, -106.0);
                camLocalEnd   = new(sideSign * 86.0, 28.0,  -84.0);
                lookStart = new(0, 0, -48); lookEnd = new(0, 0, -34);
                break;

            case ShipDestructionMode.BridgeDecapitation:
                camLocalStart = new(sideSign * 44.0, 26.0,  -8.0);
                camLocalEnd   = new(sideSign * 72.0, 34.0, -56.0);
                lookStart = new(0, 12, -30); lookEnd = new(0, 14, -26);
                break;

            case ShipDestructionMode.KeelSnapInHalf:
                camLocalStart = new(sideSign * 82.0, 28.0,  18.0);
                camLocalEnd   = new(sideSign * 118.0, 42.0, -12.0);
                lookStart = new(0, 0, 4); lookEnd = new(0, 0, 4);
                break;

            case ShipDestructionMode.ReactorBreach:
                camLocalStart = new(sideSign * 78.0, 24.0,  34.0);
                camLocalEnd   = new(sideSign * 145.0, 44.0,  58.0);
                lookStart = new(0, 0, -12); lookEnd = new(0, 0, -18);
                break;

            case ShipDestructionMode.FullDestructionReel:
                camLocalStart = new(sideSign * 72.0, 26.0,  46.0);
                camLocalEnd   = new(sideSign * 138.0, 42.0, -32.0);
                lookStart = new(0, 2, 6); lookEnd = new(0, 0, -8);
                break;

            default:
                camLocalStart = new(sideSign * 70.0, 26.0,  52.0);
                camLocalEnd   = new(sideSign * 78.0, 22.0, -28.0);
                lookStart = new(0, 2, 10); lookEnd = new(0, 2, -6);
                break;
        }

        double s = u * u * (3.0 - 2.0 * u);
        // Anchor camera to smooth ship trajectory (not spinning broken hull!) so destruction looks epic & readable!
        Vec3 anchorCenter = actor.WorldPosition;
        Vec3 eye = anchorCenter + Vec3.Lerp(camLocalStart, camLocalEnd, s);
        Vec3 target = anchorCenter + Vec3.Lerp(lookStart, lookEnd, s);

        if (shake > 0.02)
        {
            Vec3 jit = new(
                (System.Math.Sin(t * 77.0) + (rng.NextDouble() - 0.5)) * shake,
                (System.Math.Cos(t * 89.0) + (rng.NextDouble() - 0.5)) * shake,
                (System.Math.Sin(t * 63.0) + (rng.NextDouble() - 0.5)) * shake * 0.5);
            eye += jit;
            target += jit * 0.35;
        }

        return new FilmCameraState(eye, target, Vec3.UnitY, 46.0, 1.0f + (float)(flash * 0.5), (float)System.Math.Min(0.85, flash));
    }

    private static string GetDestructionCaption(ShipDestructionMode mode, double u, AvengerDamageState dmg) => mode switch
    {
        ShipDestructionMode.PowerLoss => dmg.PowerLevel01 > 0.05f ? "CRITICAL POWER GRID FAILURE — CASCADING SHUTDOWN" : "TOTAL SYSTEMS BLACKOUT — ADRIFT",
        ShipDestructionMode.BattleDamageAndFire => "HEAVY HULL DAMAGE — FIRES & SMOKE ACROSS DECKS",
        ShipDestructionMode.HullBreachVenting => "ARMORED HULL BREACH — ATMOSPHERE & FIRE VENTING",
        ShipDestructionMode.EnginesShearedOff => "CATASTROPHIC PROPULSION LOSS — NACELLES SHEARED OFF",
        ShipDestructionMode.BridgeDecapitation => dmg.BridgeDetached ? "COMMAND BRIDGE DESTROYED — SHIP UNRESPONSIVE" : "INCOMING HEAVY STRIKE ON BRIDGE CITADEL",
        ShipDestructionMode.MagazineCookOff => "VLS & SALVO MAGAZINE COOK-OFF — WILD MISSILE DETONATIONS",
        ShipDestructionMode.KeelSnapInHalf => dmg.HullSnappedInHalf ? "KEEL FAILURE — AVENGER SNAPPED IN HALF" : "CRITICAL MIDSHIP STRUCTURAL STRESS",
        ShipDestructionMode.ReactorBreach => dmg.PowerLevel01 <= 0.01f ? "CATASTROPHIC REACTOR BREACH — TOTAL VESSEL LOSS" : "WARNING — CORE CONTAINMENT COLLAPSE IMMINENT",
        ShipDestructionMode.FullDestructionReel => u < 0.25 ? "STAGE 1: BATTLE DAMAGE, DECALS & DECK FIRES"
            : u < 0.44 ? "STAGE 2: HULL BREACH & ATMOSPHERE VENTING"
            : u < 0.61 ? "STAGE 3: ENGINE NACELLES SHEARED OFF"
            : u < 0.78 ? "STAGE 4: MIDSHIP KEEL SNAP-IN-HALF"
            : "STAGE 5: FULL REACTOR BREACH DETONATION",
        _ => "DAMAGE SEQUENCE"
    };

    private static void AdvanceParticles(List<SimParticle> particles, double dt)
    {
        for (int i = particles.Count - 1; i >= 0; i--)
        {
            var p = particles[i];
            p.Age += dt;
            if (p.Age >= p.Lifetime) { particles.RemoveAt(i); continue; }
            p.Pos += p.Vel * dt;
        }
    }

    private static VfxLightningArc BuildArc(Random rng, Vec3 a, Vec3 b, int segs, double jit, float width, float r, float g, float bl, float al)
    {
        var pts = new Vec3[segs + 1];
        pts[0] = a; pts[segs] = b;
        for (int i = 1; i < segs; i++)
        {
            double f = i / (double)segs;
            pts[i] = Vec3.Lerp(a, b, f) + RandomUnitSphere(rng) * (jit * System.Math.Sin(f * System.Math.PI));
        }
        return new VfxLightningArc(pts, width, r, g, bl, al);
    }

    private static float ComputeStereoPan(Vec3 worldPos, FilmCameraState cam)
    {
        Vec3 fwd = (cam.Target - cam.Eye).Normalized();
        Vec3 right = Vec3.Cross(fwd, cam.Up).Normalized();
        Vec3 toObj = worldPos - cam.Eye;
        if (toObj.LengthSquared < 1e-6) return 0f;
        return (float)System.Math.Clamp(Vec3.Dot(toObj.Normalized(), right) * 1.15, -0.95, 0.95);
    }

    private static Vec3 RandomUnitSphere(Random rng)
    {
        double u = rng.NextDouble() * 2.0 - 1.0;
        double theta = rng.NextDouble() * 2.0 * System.Math.PI;
        double r = System.Math.Sqrt(System.Math.Max(0.0, 1.0 - u * u));
        return new Vec3(r * System.Math.Cos(theta), u, r * System.Math.Sin(theta));
    }
}
