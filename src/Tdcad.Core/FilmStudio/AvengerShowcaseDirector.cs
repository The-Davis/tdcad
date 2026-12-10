using Tdcad.Core.Math;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Seed-driven procedural choreographer & VFX simulator for a single Avenger Class Battlecruiser.
/// Guarantees every generated sequence showcases:
///   1. Acceleration-coupled blue engine glow, pulse rate, and high-velocity blue exhaust particles
///   2. Dynamic banking maneuvers + deceleration drift (visibly dimming & slowing engine glow/particles)
///   3. Animated VLS & lateral missile bays launching orange-glowing missiles with dense orange trails
///   4. Rapid-fire 2-axis Point Defense cannon salvos
///   5. Rapid-fire 2-axis Hellgun dual-railguns with glowing blue barrel sections & crackling gauss arcs
///   6. Stern-to-bow Spinal Mass Accelerator Cannon charge-up & "heroic blast" shockwave
/// Different seeds vary maneuver direction, camera framing side, firing patterns, and salvo choreography.
/// </summary>
public sealed class AvengerShowcaseDirector : IFilmDirector
{
    public static readonly FilmScenarioInfo ScenarioMetadata = new(
        Id: "avenger_showcase",
        DisplayName: "Avenger Class Battlecruiser — Weapons & Maneuver Showcase",
        Description: "Single Avenger performing acceleration burns, banking maneuvers, deceleration, missile salvos, PD & Hellgun gauss fire, and a heroic Spinal Mass Accelerator Cannon blast.",
        DefaultDurationSeconds: 15.0);

    public FilmScenarioInfo Info => ScenarioMetadata;
    public FilmProjectConfig Config { get; }
    public FilmAssetLibrary Assets { get; }
    public IReadOnlyList<FilmFrameState> Frames => _frames;
    public IReadOnlyList<FilmAudioEvent> AudioEvents => _audioEvents;
    public IReadOnlyList<FilmAudioTelemetry> AudioTelemetry => _audioTelemetry;

    private readonly List<FilmFrameState> _frames = [];
    private readonly List<FilmAudioEvent> _audioEvents = [];
    private readonly List<FilmAudioTelemetry> _audioTelemetry = [];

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
    }

    private sealed class SimProjectile
    {
        public Vec3 Pos;
        public Vec3 Vel;
        public double Age;
        public double Lifetime;
        public float Length;
        public float Radius;
        public float R, G, B;
        public bool IsHellgun;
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

    public AvengerShowcaseDirector(FilmProjectConfig config, FilmAssetLibrary? preloadedAssets = null)
    {
        Config = config;
        Assets = preloadedAssets ?? new FilmAssetLibrary(config.ModelBaseDirectory);
        if (!Assets.Assets.ContainsKey(AvengerShipRig.AssetStaticHull))
            AvengerShipRig.LoadAssets(Assets);

        SimulateTimeline();
    }

    private void SimulateTimeline()
    {
        var rng = new Random(Config.Seed);
        double duration = System.Math.Max(4.0, Config.DurationSeconds);
        int fps = System.Math.Clamp(Config.Fps, 12, 120);
        int totalFrames = System.Math.Max(1, (int)System.Math.Round(duration * fps));
        double dt = 1.0 / fps;

        // Seed-driven choreography variations (keeps every run fresh yet cinematically balanced!)
        double sideSign   = rng.NextDouble() < 0.5 ? 1.0 : -1.0; // +1 = Port hero side, -1 = Starboard hero side
        double turnSign   = rng.NextDouble() < 0.5 ? 1.0 : -1.0;
        double pitchBias  = (rng.NextDouble() - 0.5) * 10.0;
        double bankAmp    = 22.0 + rng.NextDouble() * 14.0;
        double yawRateAmp = 14.0 + rng.NextDouble() * 10.0;
        double camAltOff  = (rng.NextDouble() - 0.5) * 10.0;
        double timingJit  = (rng.NextDouble() - 0.5) * 0.03;

        // Pick which dorsal & lateral missile bays fire (always camera-facing lateral bay + 2 dorsal bays!)
        int primaryLateralIdx = sideSign > 0 ? 0 : 1; // 0 = Port (+X), 1 = Starboard (-X)
        int[] activeDorsalBays = rng.NextDouble() < 0.5 ? [0, 1, 2] : [1, 2, 3];

        // Normalized beat schedule [0..1]
        double tMissileDoorsOpen  = System.Math.Clamp(0.18 + timingJit, 0.14, 0.24);
        double tMissileSalvoStart = tMissileDoorsOpen + 0.05;
        double tMissileSalvoEnd   = tMissileSalvoStart + 0.20;
        double tWeaponsStart      = System.Math.Clamp(0.20 + timingJit * 0.5, 0.16, 0.26);
        double tWeaponsEnd        = 0.56;
        double tDecelStart        = 0.52;
        double tDecelEnd          = 0.69;
        double tMacChargeStart    = 0.66;
        double tMacFireTime       = 0.805;
        double tMacBlastEnd       = 0.905;
        double tAfterburnerExit   = 0.89;

        // Actor + dynamic pools
        var actor = new AvengerActorState();
        var particles = new List<SimParticle>(4096);
        var projectiles = new List<SimProjectile>(256);
        var missiles = new List<ActiveMissileState>(32);
        var shockRings = new List<SimShockRing>(32);

        // Build missile launch queue (interleaved dorsal VLS + camera-facing lateral salvo!)
        var launchQueue = new Queue<(double FireFrac, int SlotIndex)>();
        var slotOrder = new List<int>();
        for (int i = 0; i < 6; i++)
        {
            slotOrder.Add(activeDorsalBays[i % activeDorsalBays.Length] * 8 + (i * 3) % 8);
            slotOrder.Add(40 + primaryLateralIdx * 10 + (i * 2) % 10);
        }
        for (int i = 0; i < 4; i++)
            slotOrder.Add(activeDorsalBays[(i + 1) % activeDorsalBays.Length] * 8 + ((i * 5 + 1) % 8));

        for (int i = 0; i < slotOrder.Count; i++)
        {
            double frac = tMissileSalvoStart + (tMissileSalvoEnd - tMissileSalvoStart) * (i / (double)System.Math.Max(1, slotOrder.Count - 1));
            launchQueue.Enqueue((frac, slotOrder[i]));
        }

        // Ship flight state integrated cleanly frame-by-frame
        Vec3 shipPos = Vec3.Zero;
        double headingDeg = 0.0;
        double pitchDeg = 0.0;
        double rollDeg = 0.0;
        double speed = 22.0;

        // Weapon timers & one-shot triggers
        double[] hgCooldown = [0.0, 0.12, 0.08];
        bool[] hgNextRight = [false, true, false];
        double pdCooldown = 0.0;
        int pdRoundRobin = 0;
        bool doorsServoEmitted = false;
        bool macChargeSoundEmitted = false;
        bool macBlastSoundEmitted = false;
        bool exitFlybyEmitted = false;
        int nextMissileId = 1;
        double macShockTimer = 0.0;

        // Pre-warm engine exhaust particles for 0.6s so Frame 0 already has a natural blue plume!
        for (int w = 0; w < 16; w++)
        {
            SpawnEngineParticles(rng, particles, actor, 0.45f, 0.35f, dt);
            AdvanceParticles(particles, dt);
        }

        for (int frame = 0; frame < totalFrames; frame++)
        {
            double t = frame * dt;
            double u = t / duration;

            // =====================================================================
            // 1. SHIP ACCELERATION, DECELERATION & BANKING MANEUVER KINEMATICS
            // =====================================================================
            float accel01 = EvaluateAccelerationCurve(u, tDecelStart, tDecelEnd, tAfterburnerExit);
            float throttle01 = EvaluateThrottleCurve(u, tDecelStart, tDecelEnd, tAfterburnerExit);

            // Smooth banking combat turn in first half, leveling out to line up bow MAC in second half!
            double maneuverEnv = SmoothPulse(u, 0.05, 0.18, 0.48, 0.66);
            double targetRoll = turnSign * bankAmp * maneuverEnv + System.Math.Sin(u * 12.0 + Config.Seed) * 2.5 * maneuverEnv;
            double targetPitch = (pitchBias + 9.0 * System.Math.Sin(u * System.Math.PI * 2.2)) * maneuverEnv
                               + (-4.0 * SmoothStep(0.64, 0.78, u) * (1.0 - SmoothStep(0.88, 0.98, u)));

            // Integrate heading, attitude & forward speed cleanly
            double yawDeltaDeg = -turnSign * yawRateAmp * maneuverEnv * dt;
            headingDeg += yawDeltaDeg;
            rollDeg = Lerp(rollDeg, targetRoll, System.Math.Min(1.0, dt * 3.8));
            pitchDeg = Lerp(pitchDeg, targetPitch, System.Math.Min(1.0, dt * 3.5));

            double targetSpeed = 12.0 + throttle01 * 56.0 + accel01 * 38.0;
            // Subtle braking slowdown during deceleration beat, huge surge during afterburner
            speed = Lerp(speed, targetSpeed, System.Math.Min(1.0, dt * 2.8));

            Mat4 shipRot = Mat4.RotationY(headingDeg) * Mat4.RotationX(pitchDeg) * Mat4.RotationZ(rollDeg);
            Vec3 shipRight = shipRot.TransformDirection(Vec3.UnitX).Normalized();
            Vec3 shipUp    = shipRot.TransformDirection(Vec3.UnitY).Normalized();
            Vec3 shipFwd   = shipRot.TransformDirection(Vec3.UnitZ).Normalized();

            Vec3 shipVel = shipFwd * speed;
            shipPos += shipVel * dt;

            // Subtle bow kickback tremor right on Spinal MAC firing!
            float macRecoil = 0f;
            if (u >= tMacFireTime && u < tMacFireTime + 0.06)
            {
                double rNorm = (u - tMacFireTime) / 0.06;
                macRecoil = (float)(System.Math.Sin(rNorm * System.Math.PI) * 1.15);
            }

            Vec3 renderShipPos = shipPos - shipFwd * macRecoil;
            actor.WorldPosition = renderShipPos;
            actor.WorldVelocity = shipVel;
            actor.WorldForward = shipFwd;
            actor.WorldUp = shipUp;
            actor.WorldRight = shipRight;
            actor.WorldTransform = Mat4.FromBasis(renderShipPos, shipRight, shipUp, shipFwd);
            actor.EngineThrottle01 = throttle01;
            actor.EngineAccel01 = accel01;
            actor.SpinalMacRecoilMeters = macRecoil;

            // Engine pulse rate rises dramatically with acceleration (2.2 Hz calm idle -> 17 Hz full burn!)
            float pulseRateHz = 2.2f + accel01 * 14.8f;
            actor.EnginePulsePhase += (float)(2.0 * System.Math.PI * pulseRateHz * dt);

            // =====================================================================
            // 2. CINEMATIC TRACKING CAMERA CHOREOGRAPHY
            // =====================================================================
            var camera = EvaluateCinematicCamera(
                u, t, actor, sideSign, camAltOff,
                tMacChargeStart, tMacFireTime, tMacBlastEnd, tAfterburnerExit, rng);

            // =====================================================================
            // 3. ENGINE BLUE GLOW & ACCELERATION-DRIVEN BLUE EXHAUST PARTICLES
            // =====================================================================
            SpawnEngineParticles(rng, particles, actor, throttle01, accel01, dt);

            // =====================================================================
            // 4. MISSILE BAY DOORS & ORANGE-PLUME MISSILE SALVOS
            // =====================================================================
            double doorTarget = (u >= tMissileDoorsOpen && u <= tMissileSalvoEnd + 0.08) ? 1.0 : 0.0;
            if (u >= tMissileDoorsOpen && !doorsServoEmitted)
            {
                doorsServoEmitted = true;
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.MissileBayDoorServo, 0.75f, (float)(sideSign * 0.25), 1.0f, 0.65));
            }
            for (int b = 0; b < 5; b++)
            {
                bool activeBay = Array.IndexOf(activeDorsalBays, b) >= 0;
                double tgt = activeBay ? doorTarget : 0.0;
                actor.DorsalVlsDoorOpen01[b] = MoveTowards(actor.DorsalVlsDoorOpen01[b], tgt, dt * 1.9);
            }
            for (int s = 0; s < 2; s++)
            {
                double tgt = (s == primaryLateralIdx) ? doorTarget : 0.0;
                actor.LateralSalvoDoorOpen01[s] = MoveTowards(actor.LateralSalvoDoorOpen01[s], tgt, dt * 1.9);
            }

            while (launchQueue.Count > 0 && u >= launchQueue.Peek().FireFrac)
            {
                var (_, slot) = launchQueue.Dequeue();
                if (!actor.MissileStillStowed[slot]) continue;
                actor.MissileStillStowed[slot] = false;

                AvengerShipRig.GetMissileSlotLaunchWorld(actor, slot, out Vec3 mSpawn, out Vec3 mDir);
                // Aim missiles toward an aggressive forward-flank distant convergence zone so trails arc beautifully in frame!
                Vec3 aimOffset = shipFwd * (240.0 + rng.NextDouble() * 140.0)
                               + shipRight * (sideSign * (65.0 + rng.NextDouble() * 90.0))
                               + shipUp * (-15.0 + rng.NextDouble() * 65.0);

                var m = new ActiveMissileState
                {
                    Id = nextMissileId++,
                    Position = mSpawn,
                    Velocity = shipVel + mDir * (slot < 40 ? 28.0 : 34.0),
                    TargetPoint = shipPos + aimOffset,
                    AgeSeconds = 0.0,
                    MaxLifetimeSeconds = 5.5,
                    Thrust01 = 1.0f
                };
                missiles.Add(m);

                // Orange launch ignition flash burst!
                for (int p = 0; p < 12; p++)
                {
                    Vec3 jitter = RandomUnitSphere(rng) * (6.0 + rng.NextDouble() * 10.0);
                    particles.Add(new SimParticle
                    {
                        Pos = mSpawn,
                        Vel = shipVel - mDir * 14.0 + jitter,
                        Age = 0,
                        Lifetime = 0.25 + rng.NextDouble() * 0.22,
                        SizeStart = 1.4f,
                        SizeEnd = 3.2f,
                        Stretch = 0.15f,
                        R0 = 1.0f, G0 = 0.85f, B0 = 0.35f,
                        R1 = 1.0f, G1 = 0.28f, B1 = 0.04f,
                        AlphaStart = 0.95f,
                        CoreWhite = 0.85f
                    });
                }

                float pan = ComputeStereoPan(mSpawn, camera);
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.MissileLaunch, 0.82f, pan, (float)(0.92 + rng.NextDouble() * 0.18), 0.75));
            }

            // Update free-flying missiles & emit roaring orange exhaust particles!
            for (int i = missiles.Count - 1; i >= 0; i--)
            {
                var m = missiles[i];
                m.AgeSeconds += dt;
                if (!m.Alive)
                {
                    missiles.RemoveAt(i);
                    continue;
                }

                // After 0.28s silo clearance, pitch smoothly & accelerate hard toward target point
                Vec3 toTarget = (m.TargetPoint - m.Position);
                Vec3 desiredDir = toTarget.LengthSquared > 1.0 ? toTarget.Normalized() : shipFwd;
                double turnBlend = m.AgeSeconds < 0.22 ? 0.5 : 4.8;
                double curSpeed = System.Math.Max(25.0, m.Velocity.Length);
                double nextSpeed = System.Math.Min(195.0, curSpeed + (m.AgeSeconds < 0.22 ? 42.0 : 120.0) * dt);
                Vec3 curDir = m.Velocity.LengthSquared > 1e-6 ? m.Velocity.Normalized() : desiredDir;
                Vec3 newDir = Vec3.Lerp(curDir, desiredDir, System.Math.Min(1.0, turnBlend * dt)).Normalized();
                m.Velocity = newDir * nextSpeed;
                m.Position += m.Velocity * dt;

                // Fiery molten-orange exhaust particles streaming behind missile tail!
                Vec3 tailPos = m.Position - newDir * 0.95;
                int mSpawns = 9;
                for (int k = 0; k < mSpawns; k++)
                {
                    double backFrac = k / (double)mSpawns;
                    Vec3 pPos = tailPos - m.Velocity * (dt * backFrac);
                    Vec3 pVel = -newDir * (22.0 + rng.NextDouble() * 18.0) + RandomUnitSphere(rng) * 2.6;
                    particles.Add(new SimParticle
                    {
                        Pos = pPos,
                        Vel = pVel,
                        Age = 0,
                        Lifetime = 0.46 + rng.NextDouble() * 0.34,
                        SizeStart = 0.95f + (float)(rng.NextDouble() * 0.45),
                        SizeEnd = 2.6f + (float)(rng.NextDouble() * 0.9),
                        Stretch = 0.58f,
                        R0 = 1.00f, G0 = 0.48f, B0 = 0.05f,
                        R1 = 0.95f, G1 = 0.16f, B1 = 0.01f,
                        AlphaStart = 0.76f,
                        CoreWhite = 0.42f
                    });
                }
            }

            // =====================================================================
            // 5. POINT DEFENSE CANNONS (ARTICULATED TRACKING + RAPID-FIRE BOLTS)
            // =====================================================================
            bool pdFiringWindow = (u >= tWeaponsStart && u <= tWeaponsEnd) || (u >= tMacFireTime + 0.02 && u <= tMacBlastEnd);
            double sweepWave = System.Math.Sin(t * 2.4 + Config.Seed);

            for (int i = 0; i < 18; i++)
            {
                bool isPort = i < 9;
                double baseYaw = isPort ? 90.0 : -90.0;
                double pdTgtYaw = baseYaw + (isPort ? 1 : -1) * (-26.0 + 34.0 * System.Math.Sin(t * 1.9 + i * 0.55));
                double pdTgtPitch = -14.0 + 18.0 * System.Math.Cos(t * 2.3 + i * 0.7);
                actor.PdYawDeg[i] = Lerp(actor.PdYawDeg[i], pdTgtYaw, System.Math.Min(1.0, dt * 6.0));
                actor.PdPitchDeg[i] = Lerp(actor.PdPitchDeg[i], pdTgtPitch, System.Math.Min(1.0, dt * 6.0));
            }

            if (pdFiringWindow)
            {
                pdCooldown -= dt;
                while (pdCooldown <= 0.0)
                {
                    pdCooldown += 0.048; // ~21 rapid PD projectiles/second across active broadside!
                    // Bias heavily toward the camera-facing broadside so shots look dense and exciting!
                    int baseIdx = sideSign > 0 ? 0 : 9;
                    int pdIdx = (pdRoundRobin % 5 == 0) ? ((9 - baseIdx) + (pdRoundRobin % 9)) : (baseIdx + (pdRoundRobin % 9));
                    bool upper = (pdRoundRobin % 2) == 0;
                    pdRoundRobin++;

                    AvengerShipRig.GetPdMuzzleWorld(actor, pdIdx, upper, out Vec3 mPos, out Vec3 mFwd);
                    Vec3 spreadDir = (mFwd + RandomUnitSphere(rng) * 0.025).Normalized();

                    projectiles.Add(new SimProjectile
                    {
                        Pos = mPos,
                        Vel = shipVel + spreadDir * 280.0,
                        Age = 0,
                        Lifetime = 1.15,
                        Length = 7.5f,
                        Radius = 0.24f,
                        R = 1.00f, G = 0.84f, B = 0.32f,
                        IsHellgun = false
                    });

                    // Bright PD muzzle flash particle
                    particles.Add(new SimParticle
                    {
                        Pos = mPos,
                        Vel = shipVel + spreadDir * 8.0,
                        Age = 0,
                        Lifetime = 0.075,
                        SizeStart = 1.35f,
                        SizeEnd = 0.35f,
                        Stretch = 0.05f,
                        R0 = 1.0f, G0 = 0.92f, B0 = 0.55f,
                        R1 = 1.0f, G1 = 0.55f, B1 = 0.15f,
                        AlphaStart = 1.0f,
                        CoreWhite = 0.95f
                    });

                    if (pdRoundRobin % 2 == 0)
                    {
                        float pan = ComputeStereoPan(mPos, camera);
                        _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.PointDefenseShot, 0.36f, pan, (float)(0.88 + rng.NextDouble() * 0.28), 0.08));
                    }
                }
            }

            // =====================================================================
            // 6. HELLGUN TURRETS (2-AXIS SLEW + RAPID GAUSS FIRE + BLUE GLOW + ARCS!)
            // =====================================================================
            bool hgFiringWindow = (u >= tWeaponsStart + 0.02 && u <= tWeaponsEnd + 0.03)
                               || (u >= tMacFireTime + 0.015 && u <= tMacBlastEnd + 0.02);

            double[] hgTargetYaw =
            [
                sideSign * (28.0 + 30.0 * System.Math.Sin(t * 1.15 + Config.Seed)),       // Dorsal #1 sweeps across camera-side forward arc!
                sideSign * (20.0 + 24.0 * System.Math.Cos(t * 1.35 + Config.Seed * 0.5)), // Ventral Bow #2 tracks forward-flank!
                180.0 - sideSign * (22.0 + 28.0 * sweepWave)                              // Ventral Stern #3 tracks aft-flank!
            ];
            double[] hgTargetPitch =
            [
                -14.0 - 10.0 * System.Math.Abs(System.Math.Sin(t * 0.9)),
                -10.0 - 9.0 * System.Math.Abs(System.Math.Cos(t * 1.1)),
                -11.0 - 8.0 * System.Math.Abs(System.Math.Sin(t * 1.0 + 1.0))
            ];

            var frameArcs = new List<VfxLightningArc>();
            var frameLights = new List<VfxPointLight>();

            for (int b = 0; b < 3; b++)
            {
                actor.HellgunYawDeg[b] = Lerp(actor.HellgunYawDeg[b], hgTargetYaw[b], System.Math.Min(1.0, dt * 4.2));
                actor.HellgunPitchDeg[b] = Lerp(actor.HellgunPitchDeg[b], hgTargetPitch[b], System.Math.Min(1.0, dt * 4.2));
                actor.HellgunRecoilMeters[b] = MathF.Max(0f, actor.HellgunRecoilMeters[b] - (float)(dt * 3.5));

                float targetGlow = hgFiringWindow ? (0.82f + 0.18f * MathF.Sin((float)(t * 28.0 + b * 2.1))) : 0.18f;
                actor.HellgunChargeGlow01[b] = (float)Lerp(actor.HellgunChargeGlow01[b], targetGlow, System.Math.Min(1.0, dt * 8.0));

                if (hgFiringWindow)
                {
                    // Continuous crackling electrical/gauss arcs around BOTH barrels while charging & firing!
                    AvengerShipRig.GetHellgunMuzzleWorld(actor, b, false, out Vec3 mL, out Vec3 brL, out Vec3 fwdL);
                    AvengerShipRig.GetHellgunMuzzleWorld(actor, b, true,  out Vec3 mR, out Vec3 brR, out Vec3 fwdR);

                    // Spiral crackling electric-blue gauss arcs along each barrel's blue coil section!
                    EmitBarrelGaussArcs(rng, frameArcs, brL, mL, fwdL, 1.55, 3);
                    EmitBarrelGaussArcs(rng, frameArcs, brR, mR, fwdR, 1.55, 3);

                    // Frequent high-voltage cross-barrel gauss arcs jumping between the twin railguns!
                    if (rng.NextDouble() < 0.72)
                    {
                        double zFrac = 0.22 + rng.NextDouble() * 0.68;
                        Vec3 pA = Vec3.Lerp(brL, mL, zFrac);
                        Vec3 pB = Vec3.Lerp(brR, mR, zFrac);
                        frameArcs.Add(BuildLightningArc(rng, pA, pB, segments: 8, jitter: 0.95, width: 3.4f, r: 0.14f, g: 0.62f, b: 1.0f, a: 0.96f));
                    }

                    hgCooldown[b] -= dt;
                    if (hgCooldown[b] <= 0.0)
                    {
                        hgCooldown[b] = 0.115 + rng.NextDouble() * 0.045; // Rapid-fire gauss bursts (~7.5 shots/sec per turret!)
                        bool rightB = hgNextRight[b];
                        hgNextRight[b] = !rightB;

                        Vec3 muzzle = rightB ? mR : mL;
                        Vec3 fwd = rightB ? fwdR : fwdL;
                        Vec3 shotDir = (fwd + RandomUnitSphere(rng) * 0.012).Normalized();

                        actor.HellgunRecoilMeters[b] = 0.58f;
                        actor.HellgunChargeGlow01[b] = 1.0f;

                        projectiles.Add(new SimProjectile
                        {
                            Pos = muzzle,
                            Vel = shipVel + shotDir * 420.0,
                            Age = 0,
                            Lifetime = 1.4,
                            Length = 19.0f,
                            Radius = 0.52f,
                            R = 0.25f, G = 0.82f, B = 1.00f,
                            IsHellgun = true
                        });

                        // Crisp electric-blue gauss muzzle flash & miniature magnetic shock ring!
                        shockRings.Add(new SimShockRing
                        {
                            Center = muzzle + shotDir * 0.4,
                            Axis = shotDir,
                            Age = 0,
                            Lifetime = 0.16,
                            RadiusStart = 0.7f,
                            RadiusEnd = 3.6f,
                            Thickness = 0.24f,
                            R = 0.28f, G = 0.85f, B = 1.00f
                        });

                        for (int sp = 0; sp < 8; sp++)
                        {
                            particles.Add(new SimParticle
                            {
                                Pos = muzzle,
                                Vel = shipVel + shotDir * (35.0 + rng.NextDouble() * 45.0) + RandomUnitSphere(rng) * 16.0,
                                Age = 0,
                                Lifetime = 0.14 + rng.NextDouble() * 0.14,
                                SizeStart = 1.25f,
                                SizeEnd = 0.25f,
                                Stretch = 0.18f,
                                R0 = 0.70f, G0 = 0.96f, B0 = 1.00f,
                                R1 = 0.15f, G1 = 0.55f, B1 = 1.00f,
                                AlphaStart = 1.0f,
                                CoreWhite = 0.95f
                            });
                        }

                        frameLights.Add(new VfxPointLight(muzzle, 0.25f, 0.82f, 1.0f, 3.2f, 26f));

                        float pan = ComputeStereoPan(muzzle, camera);
                        _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.HellgunShot, b == 0 ? 0.65f : 0.48f, pan, (float)(0.94 + rng.NextDouble() * 0.14), 0.16));
                        if (rng.NextDouble() < 0.40)
                            _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.HellgunGaussCrackle, 0.42f, pan, (float)(0.85 + rng.NextDouble() * 0.35), 0.12));
                    }
                }
            }

            // =====================================================================
            // 7. SPINAL MASS ACCELERATOR CANNON — STERN-TO-BOW CHARGE & HEROIC BLAST!
            // =====================================================================
            Vec3 macSternW = actor.WorldTransform.TransformPoint(AvengerShipRig.SpinalMacSternOrigin);
            Vec3 macMuzzleW = actor.WorldTransform.TransformPoint(AvengerShipRig.SpinalMacMuzzleTip);
            Vec3 macAxisW = (macMuzzleW - macSternW).Normalized();

            var frameBeams = new List<VfxBeam>();
            float macCharge01 = 0f;
            float macFire01 = 0f;

            if (u >= tMacChargeStart && u < tMacFireTime)
            {
                double cNorm = (u - tMacChargeStart) / (tMacFireTime - tMacChargeStart);
                macCharge01 = (float)System.Math.Pow(System.Math.Clamp(cNorm, 0.0, 1.0), 1.35);

                if (!macChargeSoundEmitted)
                {
                    macChargeSoundEmitted = true;
                    double chargeDur = (tMacFireTime - tMacChargeStart) * duration;
                    _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.SpinalMacCharge, 1.0f, ComputeStereoPan(macMuzzleW, camera), 1.0f, chargeDur));
                }

                // Stern-to-bow hull capacitor energy surge pulses racing forward along the ship's entire length!
                int surgePulses = 4;
                for (int s = 0; s < surgePulses; s++)
                {
                    double phase = (t * (1.8 + macCharge01 * 2.8) + s / (double)surgePulses) % 1.0;
                    Vec3 pHead = Vec3.Lerp(macSternW, macMuzzleW, phase);
                    Vec3 pTail = Vec3.Lerp(macSternW, macMuzzleW, System.Math.Max(0.0, phase - 0.22));

                    // Bold dorsal & flank stern-to-bow spinal conduit arcs racing toward the nose barrel!
                    Vec3 dorsalOff = shipUp * (12.0 * (1.0 - phase * 0.75) + 1.8);
                    Vec3 portOff   = shipRight * (8.5 * (1.0 - phase * 0.78) + 1.6);
                    frameArcs.Add(BuildLightningArc(rng, pTail + dorsalOff, pHead + dorsalOff * 0.85, 9, 1.8 * macCharge01 + 0.6, 4.2f, 0.14f, 0.66f, 1.0f, 0.70f + 0.30f * macCharge01));
                    frameArcs.Add(BuildLightningArc(rng, pTail + portOff,   pHead + portOff * 0.85,   8, 1.5 * macCharge01 + 0.5, 3.8f, 0.10f, 0.56f, 1.0f, 0.65f + 0.35f * macCharge01));
                    frameArcs.Add(BuildLightningArc(rng, pTail - portOff,   pHead - portOff * 0.85,   8, 1.5 * macCharge01 + 0.5, 3.8f, 0.10f, 0.56f, 1.0f, 0.65f + 0.35f * macCharge01));
                }

                // Converging high-voltage arcs snapping directly into the nose MAC barrel!
                int noseArcs = 3 + (int)(macCharge01 * 5);
                for (int a = 0; a < noseArcs; a++)
                {
                    Vec3 outer = macMuzzleW - macAxisW * (4.0 + rng.NextDouble() * 16.0) + RandomUnitSphere(rng) * (6.5 + 8.0 * (1.0 - macCharge01));
                    frameArcs.Add(BuildLightningArc(rng, outer, macMuzzleW + macAxisW * 0.8, 7, 1.15, 2.6f, 0.55f, 0.94f, 1.0f, 0.90f));
                }

                // Imploding energy particles being sucked into the blinding nose charge orb!
                int chargeParticles = 4 + (int)(macCharge01 * 14);
                for (int cp = 0; cp < chargeParticles; cp++)
                {
                    Vec3 offset = RandomUnitSphere(rng) * (8.0 + rng.NextDouble() * 14.0);
                    particles.Add(new SimParticle
                    {
                        Pos = macMuzzleW + offset,
                        Vel = shipVel - offset.Normalized() * (32.0 + macCharge01 * 48.0),
                        Age = 0,
                        Lifetime = 0.24,
                        SizeStart = 0.55f + macCharge01 * 0.9f,
                        SizeEnd = 0.15f,
                        Stretch = 0.25f,
                        R0 = 0.35f, G0 = 0.88f, B0 = 1.0f,
                        R1 = 0.95f, G1 = 0.99f, B1 = 1.0f,
                        AlphaStart = 0.92f,
                        CoreWhite = 0.90f
                    });
                }

                // Glowing nose plasma charge sphere!
                float orbSize = 1.6f + macCharge01 * 6.8f + MathF.Sin((float)(t * 42.0)) * 0.55f * macCharge01;
                particles.Add(new SimParticle
                {
                    Pos = macMuzzleW + macAxisW * 1.1,
                    Vel = shipVel,
                    Age = 0,
                    Lifetime = dt * 1.5,
                    SizeStart = orbSize,
                    SizeEnd = orbSize,
                    Stretch = 0f,
                    R0 = 0.35f, G0 = 0.88f, B0 = 1.0f,
                    R1 = 0.35f, G1 = 0.88f, B1 = 1.0f,
                    AlphaStart = 0.95f,
                    CoreWhite = 0.98f
                });

                frameLights.Add(new VfxPointLight(macMuzzleW + macAxisW * 2.0, 0.35f, 0.88f, 1.0f, 3.0f + macCharge01 * 9.0f, 65f));
            }
            else if (u >= tMacFireTime && u <= tMacBlastEnd)
            {
                double bNorm = (u - tMacFireTime) / (tMacBlastEnd - tMacFireTime);
                // Instant blinding spike -> sustained roaring plasma lance -> dramatic collapse
                float env = bNorm < 0.08
                    ? (float)(bNorm / 0.08)
                    : (float)System.Math.Pow(1.0 - (bNorm - 0.08) / 0.92, 0.72);
                macFire01 = System.Math.Clamp(env, 0f, 1f);
                macCharge01 = macFire01;

                if (!macBlastSoundEmitted)
                {
                    macBlastSoundEmitted = true;
                    _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.SpinalMacBlast, 1.0f, ComputeStereoPan(macMuzzleW, camera), 1.0f, 2.2));
                    // Initial massive shockwave rings right at detonation!
                    for (int r = 0; r < 3; r++)
                    {
                        shockRings.Add(new SimShockRing
                        {
                            Center = macMuzzleW + macAxisW * (1.8 + r * 5.5),
                            Axis = macAxisW,
                            Age = 0,
                            Lifetime = 0.58 + r * 0.14,
                            RadiusStart = 1.6f + r * 0.8f,
                            RadiusEnd = 24.0f + r * 11.0f,
                            Thickness = 2.0f - r * 0.25f,
                            R = 0.14f, G = 0.62f, B = 1.00f
                        });
                    }
                    // Massive plasma blast back-spray sparks at muzzle!
                    for (int sp = 0; sp < 85; sp++)
                    {
                        Vec3 radial = RandomUnitSphere(rng);
                        Vec3 pVel = shipVel + macAxisW * (35.0 + rng.NextDouble() * 140.0) + radial * (28.0 + rng.NextDouble() * 52.0);
                        particles.Add(new SimParticle
                        {
                            Pos = macMuzzleW + macAxisW * (rng.NextDouble() * 4.0),
                            Vel = pVel,
                            Age = 0,
                            Lifetime = 0.45 + rng.NextDouble() * 0.65,
                            SizeStart = 1.4f + (float)(rng.NextDouble() * 2.2),
                            SizeEnd = 0.35f,
                            Stretch = 0.25f,
                            R0 = 0.80f, G0 = 0.97f, B0 = 1.00f,
                            R1 = 0.12f, G1 = 0.50f, B1 = 1.00f,
                            AlphaStart = 1.0f,
                            CoreWhite = 0.95f
                        });
                    }
                }

                // Follow-up shockwave rings pulsing down the beam every 0.18s!
                macShockTimer -= dt;
                if (macShockTimer <= 0.0 && bNorm < 0.72)
                {
                    macShockTimer = 0.16;
                    shockRings.Add(new SimShockRing
                    {
                        Center = macMuzzleW + macAxisW * (3.0 + bNorm * 45.0),
                        Axis = macAxisW,
                        Age = 0,
                        Lifetime = 0.42,
                        RadiusStart = 2.2f,
                        RadiusEnd = 19.0f * (0.6f + 0.4f * macFire01),
                        Thickness = 0.85f,
                        R = 0.30f, G = 0.85f, B = 1.00f
                    });
                }

                // THE HEROIC BEAM: triple-layered relativistic core + bright plasma sleeve + wide electric aura!
                double beamLen = 520.0 * System.Math.Min(1.0, bNorm * 14.0 + 0.15);
                Vec3 beamEnd = macMuzzleW + macAxisW * beamLen;
                float flicker = 0.88f + 0.12f * MathF.Sin((float)(t * 85.0));

                // Inner blinding white-cyan hypervelocity core
                frameBeams.Add(new VfxBeam(macMuzzleW, beamEnd, 1.35f * macFire01 * flicker, 2.0f * macFire01, 0.78f, 0.94f, 1.00f, 1.0f * macFire01, 0.96f));
                // Mid vivid electric-blue plasma lance
                frameBeams.Add(new VfxBeam(macMuzzleW - macAxisW * 1.5, beamEnd, 3.8f * macFire01 * flicker, 6.4f * macFire01, 0.08f, 0.54f, 1.00f, 0.78f * macFire01, 0.42f));
                // Wide sapphire volumetric ionization halo
                frameBeams.Add(new VfxBeam(macMuzzleW - macAxisW * 3.0, beamEnd, 8.2f * macFire01, 13.0f * macFire01, 0.04f, 0.28f, 1.00f, 0.42f * macFire01, 0.10f));

                // Twin helical crackling gauss arcs spiraling all the way down the heroic blast!
                for (int h = 0; h < 2; h++)
                {
                    var helixPts = new List<Vec3>(20);
                    Vec3 sideA = shipRight;
                    Vec3 sideB = shipUp;
                    for (int k = 0; k < 20; k++)
                    {
                        double f = k / 19.0;
                        double ang = f * 18.0 - t * 28.0 + h * System.Math.PI;
                        double rad = (2.2 + f * 5.8) * macFire01;
                        Vec3 p = macMuzzleW + macAxisW * (f * System.Math.Min(beamLen, 220.0))
                               + (sideA * System.Math.Cos(ang) + sideB * System.Math.Sin(ang)) * rad
                               + RandomUnitSphere(rng) * (0.9 * macFire01);
                        helixPts.Add(p);
                    }
                    frameArcs.Add(new VfxLightningArc(helixPts, 3.2f * macFire01 + 1.0f, 0.48f, 0.92f, 1.0f, 0.95f * macFire01));
                }

                // Blinding muzzle flare orb!
                float flareSize = (10.5f + 5.5f * flicker) * macFire01;
                particles.Add(new SimParticle
                {
                    Pos = macMuzzleW + macAxisW * 1.5,
                    Vel = shipVel,
                    Age = 0,
                    Lifetime = dt * 1.5,
                    SizeStart = flareSize,
                    SizeEnd = flareSize,
                    Stretch = 0f,
                    R0 = 0.55f, G0 = 0.92f, B0 = 1.0f,
                    R1 = 0.25f, G1 = 0.75f, B1 = 1.0f,
                    AlphaStart = 1.0f,
                    CoreWhite = 1.0f
                });

                frameLights.Add(new VfxPointLight(macMuzzleW + macAxisW * 8.0, 0.40f, 0.88f, 1.0f, 18.0f * macFire01, 140f));
            }

            actor.SpinalMacCharge01 = macCharge01;
            actor.SpinalMacFirePulse01 = macFire01;

            // =====================================================================
            // 8. ADVANCE PARTICLES, PROJECTILES & SHOCK RINGS -> ASSEMBLE FRAME!
            // =====================================================================
            AdvanceParticles(particles, dt);

            for (int i = projectiles.Count - 1; i >= 0; i--)
            {
                var pr = projectiles[i];
                pr.Age += dt;
                pr.Pos += pr.Vel * dt;
                if (pr.Age >= pr.Lifetime)
                {
                    projectiles.RemoveAt(i);
                    continue;
                }
                Vec3 dir = pr.Vel.LengthSquared > 1e-6 ? pr.Vel.Normalized() : Vec3.UnitZ;
                Vec3 tail = pr.Pos - dir * pr.Length;
                float fade = (float)System.Math.Clamp(1.0 - (pr.Age / pr.Lifetime) * 0.6, 0.2, 1.0);
                frameBeams.Add(new VfxBeam(tail, pr.Pos, pr.Radius * 0.55f, pr.Radius, pr.R, pr.G, pr.B, fade, pr.IsHellgun ? 0.95f : 0.90f));
                if (pr.IsHellgun)
                {
                    // Outer electric-blue plasma halo around every Hellgun railgun slug!
                    frameBeams.Add(new VfxBeam(tail - dir * 3.5, pr.Pos + dir * 0.5, pr.Radius * 1.3f, pr.Radius * 2.1f, 0.14f, 0.62f, 1.0f, fade * 0.45f, 0.35f));
                }
            }

            var frameRings = new List<VfxShockRing>(shockRings.Count);
            for (int i = shockRings.Count - 1; i >= 0; i--)
            {
                var sr = shockRings[i];
                sr.Age += dt;
                if (sr.Age >= sr.Lifetime)
                {
                    shockRings.RemoveAt(i);
                    continue;
                }
                float f = (float)(sr.Age / sr.Lifetime);
                float easeOut = 1f - (1f - f) * (1f - f);
                float rad = sr.RadiusStart + (sr.RadiusEnd - sr.RadiusStart) * easeOut;
                float alpha = (1f - f) * (1f - f);
                frameRings.Add(new VfxShockRing(sr.Center, sr.Axis, rad, sr.Thickness * (1f - 0.5f * f), sr.R, sr.G, sr.B, alpha));
            }

            // Build final FilmFrameState
            var frameState = new FilmFrameState
            {
                TimeSeconds = t,
                FrameIndex = frame,
                Camera = camera,
                HudCaption = GetBeatCaption(u, tDecelStart, tMacChargeStart, tMacFireTime, tAfterburnerExit)
            };

            // Ship & all articulated meshes
            AvengerShipRig.EmitActorDrawCalls(actor, frameState.Meshes);

            // Free-flying missiles with blazing orange thruster glow override!
            var missileGlowOverrides = new Dictionary<string, MaterialGlowOverride>(StringComparer.OrdinalIgnoreCase)
            {
                ["msl_thruster_glow"] = new(4.8f, 4.2f, 1.00f, 0.48f, 0.08f, 0.95f)
            };
            foreach (var m in missiles)
            {
                frameState.Meshes.Add(new MeshDrawCall(AvengerShipRig.AssetMissile, m.BuildModelMatrix(), missileGlowOverrides));
                // Glowing fiery orange thruster plume cone & continuous molten-orange exhaust ribbon!
                Vec3 dir = m.Velocity.LengthSquared > 1e-6 ? m.Velocity.Normalized() : Vec3.UnitY;
                Vec3 tailPos = m.Position - dir * 0.92;
                double ribbonLen = System.Math.Min(16.0, m.Velocity.Length * 0.14);
                frameState.Beams.Add(new VfxBeam(tailPos, tailPos - dir * ribbonLen, 0.85f, 0.15f, 1.00f, 0.42f, 0.04f, 0.82f, 0.48f));
                frameState.Particles.Add(new VfxParticle(tailPos, -dir * 20.0, 1.55f, 0.35f, 1.00f, 0.48f, 0.06f, 0.92f, 0.68f));
            }

            // Additive vivid electric-blue volumetric thruster flame cones right behind all 6 engine nozzles!
            float engPulse = 0.5f + 0.5f * MathF.Sin(actor.EnginePulsePhase);
            float coneLen = 4.5f + throttle01 * 5.0f + accel01 * (14.5f + 5.0f * engPulse);
            float coneRad = 1.65f + accel01 * (0.90f + 0.28f * engPulse);
            float coneAlpha = 0.32f + throttle01 * 0.20f + accel01 * (0.38f + 0.20f * engPulse);
            foreach (var localExit in AvengerShipRig.EngineNozzleExits)
            {
                Vec3 exitW = actor.WorldTransform.TransformPoint(localExit);
                Vec3 tipW = exitW - shipFwd * coneLen;
                // Hot cyan-blue inner plasma jet
                frameState.Beams.Add(new VfxBeam(exitW + shipFwd * 1.2, exitW - shipFwd * (coneLen * 0.52), coneRad * 0.72f, 0.14f, 0.18f, 0.68f, 1.00f, System.Math.Min(0.95f, coneAlpha * 0.95f), 0.65f));
                // Outer deep electric-blue exhaust plume
                frameState.Beams.Add(new VfxBeam(exitW + shipFwd * 0.4, tipW, coneRad * 1.24f, 0.12f, 0.04f, 0.34f, 1.00f, System.Math.Min(0.85f, coneAlpha * 0.68f), 0.18f));
            }

            // Blue engine glow point light illuminating nearby stern plating!
            Vec3 sternMidW = actor.WorldTransform.TransformPoint(new Vec3(0, 0.5, -69.0));
            frameLights.Add(new VfxPointLight(sternMidW, 0.16f, 0.62f, 1.0f, 1.8f + accel01 * (6.5f + 2.5f * engPulse), 48f));

            // Emit simulated particles into frameState
            foreach (var p in particles)
            {
                float age01 = (float)System.Math.Clamp(p.Age / p.Lifetime, 0.0, 1.0);
                float size = p.SizeStart + (p.SizeEnd - p.SizeStart) * age01;
                float r = p.R0 + (p.R1 - p.R0) * age01;
                float g = p.G0 + (p.G1 - p.G0) * age01;
                float b = p.B0 + (p.B1 - p.B0) * age01;
                float alpha = p.AlphaStart * (1f - age01) * (1f - age01 * 0.4f);
                if (alpha <= 0.01f) continue;
                frameState.Particles.Add(new VfxParticle(p.Pos, p.Vel, size, p.Stretch, r, g, b, alpha, p.CoreWhite * (1f - age01 * 0.55f)));
            }

            frameState.Beams.AddRange(frameBeams);
            frameState.LightningArcs.AddRange(frameArcs);
            frameState.ShockRings.AddRange(frameRings);
            frameState.DynamicLights.AddRange(frameLights);
            _frames.Add(frameState);

            if (u >= tAfterburnerExit && !exitFlybyEmitted)
            {
                exitFlybyEmitted = true;
                _audioEvents.Add(new FilmAudioEvent(
                    t,
                    FilmAudioEventKind.SonicFlybyWhoosh,
                    0.92f,
                    (float)(sideSign * 0.35),
                    0.95f,
                    System.Math.Max(1.6, duration * (1.0 - tAfterburnerExit)),
                    EngineSoundProfile.CapitalWarshipCort,
                    Prefer3DStereoFlyby: true));
            }

            // Continuous audio telemetry for sample-accurate engine/MAC synthesis!
            double camDist = (camera.Eye - sternMidW).Length;
            float prox = (float)System.Math.Clamp(115.0 / System.Math.Max(28.0, camDist), 0.25, 1.35);
            _audioTelemetry.Add(new FilmAudioTelemetry(
                TimeSeconds: t,
                EngineThrottle: throttle01,
                EngineAcceleration01: accel01,
                EnginePulseRateHz: pulseRateHz,
                EngineCameraProximity: prox,
                EngineStereoPan: ComputeStereoPan(sternMidW, camera),
                SpinalMacCharge01: macCharge01,
                ActiveMissilesCount: missiles.Count,
                EngineProfile: EngineSoundProfile.CapitalWarshipCort));
        }
    }

    private static void SpawnEngineParticles(
        Random rng, List<SimParticle> particles, AvengerActorState actor,
        float throttle01, float accel01, double dt)
    {
        // Number AND exit velocity of blue particles scale strongly with acceleration!
        int perNozzle = 1 + (int)System.Math.Round(throttle01 * 2.0 + accel01 * 8.0);
        double baseJetSpeed = 24.0 + throttle01 * 22.0 + accel01 * 88.0;

        foreach (var localExit in AvengerShipRig.EngineNozzleExits)
        {
            Vec3 exitW = actor.WorldTransform.TransformPoint(localExit);
            for (int k = 0; k < perNozzle; k++)
            {
                double ang = rng.NextDouble() * 2.0 * System.Math.PI;
                double rad = System.Math.Sqrt(rng.NextDouble()) * 1.45;
                Vec3 nozzleJitter = actor.WorldRight * (System.Math.Cos(ang) * rad)
                                  + actor.WorldUp * (System.Math.Sin(ang) * rad);
                double jetSpeed = baseJetSpeed * (0.78 + rng.NextDouble() * 0.52);
                Vec3 lateralSpread = RandomUnitSphere(rng) * (2.5 + accel01 * 5.5);

                // Distribute slightly back along dt so particles form silky continuous exhaust streams!
                Vec3 vel = actor.WorldVelocity - actor.WorldForward * jetSpeed + lateralSpread;
                Vec3 pos = exitW + nozzleJitter - actor.WorldForward * (rng.NextDouble() * jetSpeed * dt);

                bool isBrightSpark = rng.NextDouble() < (0.28 + accel01 * 0.25);
                particles.Add(new SimParticle
                {
                    Pos = pos,
                    Vel = vel,
                    Age = 0,
                    Lifetime = (isBrightSpark ? 0.32 : 0.45) + rng.NextDouble() * (0.26 + accel01 * 0.24),
                    SizeStart = (isBrightSpark ? 0.68f : 1.45f) + accel01 * (isBrightSpark ? 0.42f : 1.05f),
                    SizeEnd = isBrightSpark ? 0.20f : (2.8f + accel01 * 2.2f),
                    Stretch = isBrightSpark ? (0.34f + accel01 * 0.28f) : (0.20f + accel01 * 0.18f),
                    R0 = isBrightSpark ? 0.26f : 0.06f,
                    G0 = isBrightSpark ? 0.72f : 0.46f,
                    B0 = 1.00f,
                    R1 = 0.02f,
                    G1 = 0.18f,
                    B1 = 0.96f,
                    AlphaStart = isBrightSpark ? 0.72f : (0.26f + accel01 * 0.22f),
                    CoreWhite = isBrightSpark ? 0.45f : 0.18f
                });
            }
        }
    }

    private static void AdvanceParticles(List<SimParticle> particles, double dt)
    {
        for (int i = particles.Count - 1; i >= 0; i--)
        {
            var p = particles[i];
            p.Age += dt;
            if (p.Age >= p.Lifetime)
            {
                particles.RemoveAt(i);
                continue;
            }
            p.Pos += p.Vel * dt;
        }
    }

    private static void EmitBarrelGaussArcs(
        Random rng, List<VfxLightningArc> arcs, Vec3 breech, Vec3 muzzle, Vec3 fwd, double radius, int count)
    {
        Vec3 upRef = System.Math.Abs(fwd.Y) < 0.9 ? Vec3.UnitY : Vec3.UnitX;
        Vec3 t1 = Vec3.Cross(fwd, upRef).Normalized();
        Vec3 t2 = Vec3.Cross(t1, fwd).Normalized();

        for (int c = 0; c < count; c++)
        {
            double f0 = rng.NextDouble() * 0.35;
            double f1 = System.Math.Min(1.0, f0 + 0.45 + rng.NextDouble() * 0.45);
            double ang0 = rng.NextDouble() * 2.0 * System.Math.PI;
            double ang1 = ang0 + (rng.NextDouble() - 0.5) * 3.8;
            Vec3 p0 = Vec3.Lerp(breech, muzzle, f0) + (t1 * System.Math.Cos(ang0) + t2 * System.Math.Sin(ang0)) * radius;
            Vec3 p1 = Vec3.Lerp(breech, muzzle, f1) + (t1 * System.Math.Cos(ang1) + t2 * System.Math.Sin(ang1)) * (radius * 0.85);
            arcs.Add(BuildLightningArc(rng, p0, p1, segments: 7, jitter: 0.78, width: 3.1f, r: 0.14f, g: 0.62f, b: 1.0f, a: 0.96f));
        }
    }

    private static VfxLightningArc BuildLightningArc(
        Random rng, Vec3 start, Vec3 end, int segments, double jitter,
        float width, float r, float g, float b, float a)
    {
        var pts = new Vec3[segments + 1];
        pts[0] = start;
        pts[segments] = end;
        for (int i = 1; i < segments; i++)
        {
            double f = i / (double)segments;
            double env = System.Math.Sin(f * System.Math.PI);
            pts[i] = Vec3.Lerp(start, end, f) + RandomUnitSphere(rng) * (jitter * env);
        }
        return new VfxLightningArc(pts, width, r, g, b, a);
    }

    private static float EvaluateAccelerationCurve(double u, double decelStart, double decelEnd, double exitStart)
    {
        // Beat 1: Hard acceleration surge right out of the gate!
        double surge1 = SmoothStep(0.00, 0.12, u) * (1.0 - SmoothStep(0.24, 0.38, u));
        // Beat 2: Moderate combat cruise thrust
        double cruise = 0.42 * SmoothStep(0.20, 0.32, u) * (1.0 - SmoothStep(decelStart - 0.04, decelStart + 0.05, u));
        // Beat 3: Explicit deceleration lull (engines visibly calm & dim!)
        double decelMask = 1.0 - 0.88 * SmoothPulse(u, decelStart, decelStart + 0.05, decelEnd - 0.03, decelEnd + 0.05);
        // Beat 5: Max afterburner surge after Spinal MAC blast!
        double exitSurge = SmoothStep(exitStart - 0.02, exitStart + 0.06, u);

        double val = System.Math.Clamp((0.28 + surge1 * 0.72 + cruise) * decelMask + exitSurge * 0.92, 0.05, 1.0);
        return (float)val;
    }

    private static float EvaluateThrottleCurve(double u, double decelStart, double decelEnd, double exitStart)
    {
        double decelDrop = SmoothPulse(u, decelStart, decelStart + 0.06, decelEnd - 0.04, decelEnd + 0.06);
        double exitBoost = SmoothStep(exitStart - 0.02, exitStart + 0.05, u);
        double val = 0.62 - 0.48 * decelDrop + 0.38 * exitBoost;
        return (float)System.Math.Clamp(val, 0.12, 1.0);
    }

    private static FilmCameraState EvaluateCinematicCamera(
        double u, double t, AvengerActorState actor, double sideSign, double camAltOff,
        double tMacChargeStart, double tMacFireTime, double tMacBlastEnd, double tAfterburnerExit, Random rng)
    {
        // Keyframed ship-local camera waypoints smoothly Catmull-Rom / cubic-blended for silky film cinematography!
        // Waypoints in ship-local space (Right, Up, Forward):
        //   0.00 -> Aft-quarter chase showing all 6 glowing blue engines surging!
        //   0.22 -> Sweeping outward along mid-aft flank as missile doors open
        //   0.46 -> Hero broadside/dorsal weapons view (orange missiles + PD + Hellguns with gauss arcs!)
        //   0.64 -> Sweeping forward around prow during deceleration
        //   0.78 -> Dramatic bow-3/4 hero angle framing full stern-to-bow Spinal MAC charge & blast!
        //   0.92 -> Wide bow-flank angle watching the colossal beam & afterburner flyby!
        (double U, Vec3 Offset, Vec3 LookLocal, double Fov)[] keys =
        [
            (0.00, new(sideSign * 42.0,  14.0 + camAltOff * 0.4, -108.0), new(0.0,  1.0, -34.0), 46.0),
            (0.18, new(sideSign * 56.0,  20.0 + camAltOff * 0.5,  -78.0), new(0.0,  2.0,  -8.0), 45.0),
            (0.36, new(sideSign * 78.0,  32.0 + camAltOff * 0.5,   28.0), new(0.0,  4.0,  14.0), 44.0),
            (0.55, new(sideSign * 64.0,  24.0 + camAltOff * 0.3,   76.0), new(0.0,  1.0,  26.0), 43.0),
            (0.72, new(sideSign * 58.0,  15.0 + camAltOff * 0.2,  118.0), new(0.0, -2.0,  34.0), 44.0),
            (0.84, new(sideSign * 68.0,  18.0 + camAltOff * 0.2,  136.0), new(0.0, -3.0,  58.0), 49.0),
            (1.00, new(sideSign * 52.0,  12.0,                    -88.0), new(0.0,  0.0, -18.0), 48.0)
        ];

        // Find active segment & apply smoothstep easing
        int idx = 0;
        while (idx < keys.Length - 2 && u > keys[idx + 1].U) idx++;
        var k0 = keys[idx];
        var k1 = keys[idx + 1];
        double segT = System.Math.Clamp((u - k0.U) / System.Math.Max(1e-5, k1.U - k0.U), 0.0, 1.0);
        double s = segT * segT * (3.0 - 2.0 * segT);

        // Catmull-Rom tangents for buttery-smooth orbital camera motion with zero abrupt direction kinks
        var km1 = keys[System.Math.Max(0, idx - 1)];
        var kp2 = keys[System.Math.Min(keys.Length - 1, idx + 2)];
        Vec3 camLocal = CatmullRom(km1.Offset, k0.Offset, k1.Offset, kp2.Offset, segT);
        Vec3 lookLocal = Vec3.Lerp(k0.LookLocal, k1.LookLocal, s);
        double fov = Lerp(k0.Fov, k1.Fov, s);

        Vec3 eye = actor.WorldTransform.TransformPoint(camLocal);
        Vec3 target = actor.WorldTransform.TransformPoint(lookLocal);

        // Cinematic camera shake during engine full-burn flyby AND heavy visceral shake on Spinal MAC blast!
        double shake = 0.12 * actor.EngineAccel01;
        float flash = 0f;
        float exposure = 1.0f;

        if (u >= tMacChargeStart && u < tMacFireTime)
        {
            double c = (u - tMacChargeStart) / (tMacFireTime - tMacChargeStart);
            shake += 0.35 * c * c;
        }
        else if (u >= tMacFireTime && u <= tMacBlastEnd)
        {
            double b = (u - tMacFireTime) / (tMacBlastEnd - tMacFireTime);
            double decay = System.Math.Exp(-b * 4.5);
            shake += 2.6 * decay;
            flash = (float)(0.55 * System.Math.Exp(-b * 18.0));
            exposure = 1.0f + (float)(0.35 * System.Math.Exp(-b * 7.0));
        }

        if (shake > 0.01)
        {
            Vec3 jitter = new(
                (System.Math.Sin(t * 73.1) + (rng.NextDouble() - 0.5)) * shake,
                (System.Math.Cos(t * 91.7) + (rng.NextDouble() - 0.5)) * shake,
                (System.Math.Sin(t * 59.3) + (rng.NextDouble() - 0.5)) * shake * 0.5);
            eye += jitter;
            target += jitter * 0.35;
        }

        // Keep camera horizon gently canted with ship bank (30% roll follow = feels epic, never disorienting!)
        Vec3 up = Vec3.Lerp(Vec3.UnitY, actor.WorldUp, 0.30).Normalized();
        return new FilmCameraState(eye, target, up, fov, exposure, flash);
    }

    private static float ComputeStereoPan(Vec3 worldPos, FilmCameraState cam)
    {
        Vec3 fwd = (cam.Target - cam.Eye).Normalized();
        Vec3 right = Vec3.Cross(fwd, cam.Up).Normalized();
        Vec3 toObj = worldPos - cam.Eye;
        if (toObj.LengthSquared < 1e-6) return 0f;
        double pan = Vec3.Dot(toObj.Normalized(), right);
        return (float)System.Math.Clamp(pan * 1.15, -0.95, 0.95);
    }

    private static string GetBeatCaption(double u, double decelStart, double macCharge, double macFire, double exitStart)
    {
        if (u < 0.20) return "FUSION DRIVE FULL ACCELERATION";
        if (u < decelStart) return "WEAPONS FREE — VLS SALVO, PD & HELLGUN GAUSS";
        if (u < macCharge) return "RETRO-DECELERATION & BOW ALIGNMENT";
        if (u < macFire) return "SPINAL MASS ACCELERATOR — CHARGING";
        if (u < exitStart) return "SPINAL MASS ACCELERATOR — FIRING";
        return "AFTERBURNER COMBAT BREAK";
    }

    private static Vec3 RandomUnitSphere(Random rng)
    {
        double u = rng.NextDouble() * 2.0 - 1.0;
        double theta = rng.NextDouble() * 2.0 * System.Math.PI;
        double r = System.Math.Sqrt(System.Math.Max(0.0, 1.0 - u * u));
        return new Vec3(r * System.Math.Cos(theta), u, r * System.Math.Sin(theta));
    }

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;

    private static double MoveTowards(double cur, double target, double maxDelta)
    {
        if (System.Math.Abs(target - cur) <= maxDelta) return target;
        return cur + System.Math.Sign(target - cur) * maxDelta;
    }

    private static double SmoothStep(double edge0, double edge1, double x)
    {
        double t = System.Math.Clamp((x - edge0) / System.Math.Max(1e-6, edge1 - edge0), 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }

    private static double SmoothPulse(double x, double in0, double in1, double out0, double out1)
        => SmoothStep(in0, in1, x) * (1.0 - SmoothStep(out0, out1, x));

    private static Vec3 CatmullRom(Vec3 p0, Vec3 p1, Vec3 p2, Vec3 p3, double t)
    {
        double t2 = t * t;
        double t3 = t2 * t;
        return 0.5 * (
            (2.0 * p1) +
            (-p0 + p2) * t +
            (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * t2 +
            (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * t3);
    }
}
