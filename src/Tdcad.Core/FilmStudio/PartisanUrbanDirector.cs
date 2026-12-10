using Tdcad.Core.Math;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Full cinematic Ground-Mode Urban Combat Film Studio Director showcasing the modernized 6x6
/// <b>Partisan AA Vehicle</b> ambushing an overhead <b>F-16 Piranha Superiority Fighter</b>
/// (wings down -30 deg in attack mode) across a derelict, bombed-out metropolitan battleground.
/// <para>
/// Storyboard (~28.5 s):
/// <list type="number">
///   <item><b>0.0–3.2 s:</b> Tucked dark in a shadowed alley → headlights snap ON with volumetric cones &amp; diesel roar.</item>
///   <item><b>3.2–7.2 s:</b> Roars out onto cracked city street kicking up 3D trash, gravel chunks, and billowing dust.</item>
///   <item><b>7.2–12.4 s:</b> Tight close-up of the independent 2-axis radar tracking → smooth zoom-out &amp; tilt-up to overhead Piranha.</item>
///   <item><b>12.4–18.2 s:</b> Low front-wheel steering showcase as the Partisan weaves sharp S-turns around barricades &amp; wrecks.</item>
///   <item><b>18.2–24.8 s:</b> Screeching halt (tire smoke, skid decals, brake nose-dive) → turret rotates, twin quad-autocannon pods pitch up, barrels spin &amp; fire 12-o'clock top-barrel bursts.</item>
///   <item><b>24.8–28.5 s:</b> Zoom out following rising tracers straight into a direct aerial hit on the Piranha → smash cut.</item>
/// </list>
/// </para>
/// </summary>
public sealed class PartisanUrbanDirector : IFilmDirector
{
    public static readonly FilmScenarioInfo ScenarioMetadata = new(
        "partisan_urban_ambush",
        "Partisan AA [Urban Combat] — Alley Ambush, Street Chase & Piranha Intercept",
        "Ground-mode bombed-out city showcase: Partisan switches on headlights in an alley, blasts onto the street kicking up trash & gravel, locks radar on an overhead attack-mode Piranha, weaves sharp turns, screeches to a halt, and opens rotary quad-autocannon fire for a direct aerial hit.",
        28.5);

    private sealed class TracerBolt
    {
        public Vec3 Position;
        public Vec3 Velocity;
        public double Age;
        public double MaxAge;
    }

    private sealed class TumbleDebris
    {
        public required string AssetId;
        public Vec3 Position;
        public Vec3 Velocity;
        public Vec3 RotationDeg;
        public Vec3 AngularVelDeg;
        public double Scale;
        public double Age;
        public double MaxAge;
    }

    private sealed class SmokePuff
    {
        public Vec3 Position;
        public Vec3 Velocity;
        public float Size;
        public float GrowRate;
        public float R, G, B;
        public float BaseAlpha;
        public double Age;
        public double MaxAge;
        public bool IsAdditive;
    }

    public FilmScenarioInfo Info => ScenarioMetadata;
    public FilmProjectConfig Config { get; }
    public UrbanEnvironmentConfig UrbanConfig { get; }
    public FilmAssetLibrary Assets { get; }
    public IReadOnlyList<FilmFrameState> Frames => _frames;
    public IReadOnlyList<FilmAudioEvent> AudioEvents => _audioEvents;
    public IReadOnlyList<FilmAudioTelemetry> AudioTelemetry => _audioTelemetry;

    private readonly List<FilmFrameState> _frames = [];
    private readonly List<FilmAudioEvent> _audioEvents = [];
    private readonly List<FilmAudioTelemetry> _audioTelemetry = [];

    private readonly PartisanVehicleRig _partisanRig;
    private readonly PiranhaFighterRig _piranhaRig;
    private readonly UrbanEnvironmentBuilder.UrbanSceneAnchors _urbanAnchors;

    // Waypoints defining the Partisan's smooth urban ambush route through Ironhaven Sector 7
    private static readonly (double T, double X, double Z)[] RouteWaypoints =
    [
        ( 0.00, -20.5,  0.0),  // Tucked dark inside shadowed ambush alley
        ( 2.65, -20.5,  0.0),  // Hold still for headlights ON + engine rev
        ( 4.35, -10.2,  0.4),  // Roaring East out of alley mouth onto Main Street
        ( 5.65,  -2.2,  6.5),  // Hard left turn North onto Main Avenue
        ( 7.20,  -1.8, 19.5),  // Full throttle North kicking up trash/gravel/dust
        ( 9.50,  -4.6, 35.5),  // Threading West past Chicane A (smoldering wreck on East)
        (12.20,  -4.6, 48.0),  // Crossing Intersection 1 during radar->Piranha cut
        (14.35,   4.6, 61.5),  // Sharp RIGHT weave around Chicane B (front wheels crank right!)
        (16.45,  -2.2, 74.5),  // Sharp LEFT counter-turn (front wheels crank left!)
        (18.20,   2.4, 84.5),  // Whipping into final firing stance at speed
        (19.85,   3.2, 91.2),  // Screeching hard-brake halt!
        (28.50,   3.2, 91.2)   // Braced AA firing platform through final cut
    ];

    public PartisanUrbanDirector(FilmProjectConfig config, FilmAssetLibrary? cachedAssets = null, UrbanEnvironmentConfig? urbanConfig = null)
    {
        Config = config;
        UrbanConfig = urbanConfig ?? UrbanEnvironmentConfig.CreateIronhavenAmbushSector(config.Seed);

        string partisanDir = string.IsNullOrWhiteSpace(config.ModelBaseDirectory)
            ? FilmStudioRegistry.ResolveDefaultPartisanModelDirectory()
            : config.ModelBaseDirectory;
        string piranhaDir = FilmStudioRegistry.ResolveDefaultPiranhaModelDirectory(partisanDir);

        Assets = cachedAssets is not null && string.Equals(cachedAssets.BaseDirectory, partisanDir, StringComparison.OrdinalIgnoreCase)
            ? cachedAssets
            : new FilmAssetLibrary(partisanDir);

        _partisanRig = new PartisanVehicleRig(partisanDir, Assets);
        _piranhaRig  = new PiranhaFighterRig(piranhaDir, Assets);

        string urbanTexDir = Path.Combine(partisanDir, "textures", "urban");
        _urbanAnchors = UrbanEnvironmentBuilder.BuildIntoLibrary(Assets, UrbanConfig, urbanTexDir);

        SimulateSequence();
    }

    private void SimulateSequence()
    {
        int totalFrames = Config.TotalFrames;
        double duration = Config.DurationSeconds;
        double dt = 1.0 / System.Math.Max(1, Config.Fps);
        var rng = new Random(Config.Seed ^ 0x6B41D923);

        // Stateful simulation pools
        var tracers = new List<TracerBolt>(96);
        var debris  = new List<TumbleDebris>(220);
        var puffs   = new List<SmokePuff>(450);
        var skidDecals = new List<VfxDecal>(48);

        // Pre-compute timeline scaling if user picked non-default duration (normalized to 28.5s canonical script)
        double timeScale = 28.5 / System.Math.Max(6.0, duration);

        // Persistent kinematic accumulators
        double wheelSpinDeg = 0.0;
        double leftBarrelSpinDeg = 0.0;
        double rightBarrelSpinDeg = 0.0;
        double smoothedSteerDeg = 0.0;
        double smoothedRollDeg = 0.0;
        double smoothedPitchDeg = 0.0;
        double turretYawDeg = 0.0;
        double gunElevDeg = 3.0;
        double radarYawDeg = 0.0;
        double radarTiltDeg = -12.0;

        // Track discrete audio trigger latches
        bool firedHeadlightClick = false;
        bool firedAlleyRev = false;
        bool firedRadarPing1 = false;
        bool firedRadarPing2 = false;
        bool firedJetFlyby = false;
        bool firedChirpRight = false;
        bool firedChirpLeft = false;
        bool firedBrakeScreech = false;
        bool firedTurretSlew = false;
        bool firedHit1 = false, firedHit2 = false, firedHit3 = false;

        double nextFireTime = 21.55;
        bool nextFireLeft = true;
        double lastSkidStampT = -10.0;

        Vec3 prevPos = EvaluateRoutePos(0.0);
        double prevSpeed = 0.0;
        double prevYawDeg = 90.0;

        for (int f = 0; f < totalFrames; f++)
        {
            double realT = f * dt;
            double st = realT * timeScale; // Canonical script time in [0 .. 28.5]

            // -----------------------------------------------------------------
            // 1. PARTISAN CHASSIS KINEMATICS (POSITION, HEADING, SPEED, STEERING)
            // -----------------------------------------------------------------
            Vec3 pos = EvaluateRoutePos(st);
            Vec3 posAhead = EvaluateRoutePos(st + 0.08);
            Vec3 posBehind = EvaluateRoutePos(System.Math.Max(0.0, st - 0.08));
            Vec3 vel = f == 0 ? Vec3.Zero : (pos - prevPos) / dt;
            double speed = vel.Length;

            // Compute smooth heading yaw (stays +90 deg East while parked in alley; ends angled -26 deg at halt!)
            double yawDeg;
            if (st < 2.75)
            {
                yawDeg = 90.0;
            }
            else if (st >= 19.85)
            {
                yawDeg = -24.0;
            }
            else
            {
                Vec3 dir = posAhead - posBehind;
                if (dir.LengthSquared > 1e-4)
                    yawDeg = System.Math.Atan2(dir.X, dir.Z) * 180.0 / System.Math.PI;
                else
                    yawDeg = prevYawDeg;

                // During final screeching brake slide (18.4..19.85), kick tail slightly right into an angled braced AA stance (-24 deg)!
                if (st > 18.25)
                {
                    double slide = SmoothStep(18.25, 19.85, st);
                    yawDeg = LerpAngleDeg(yawDeg, -24.0, slide * slide);
                }
            }

            // Compute angular yaw rate -> drives authentic front-wheel steering angle & body roll!
            double yawDeltaDeg = WrapAngleDeg(yawDeg - prevYawDeg);
            double yawRateDegPerSec = f == 0 ? 0.0 : yawDeltaDeg / dt;

            double targetSteerDeg;
            if (st >= 12.2 && st <= 18.3)
            {
                // Emphasize crisp, unmistakable front-wheel steering during the street slalom showcase!
                targetSteerDeg = System.Math.Clamp(yawRateDegPerSec * 0.72, -32.0, 32.0);
                // Add decisive counter-steer visual accent at peak Chicane B apexes
                if (st is > 12.6 and < 14.3) targetSteerDeg = System.Math.Min(targetSteerDeg, -26.0 * System.Math.Sin((st - 12.6) / 1.7 * System.Math.PI));
                else if (st is > 14.6 and < 16.5) targetSteerDeg = System.Math.Max(targetSteerDeg, 28.0 * System.Math.Sin((st - 14.6) / 1.9 * System.Math.PI));
            }
            else if (st >= 19.85)
            {
                targetSteerDeg = -14.0; // Left slightly turned into the halt for gritty realism!
            }
            else
            {
                targetSteerDeg = System.Math.Clamp(yawRateDegPerSec * 0.58, -30.0, 30.0);
            }
            smoothedSteerDeg += (targetSteerDeg - smoothedSteerDeg) * System.Math.Min(1.0, dt * 11.0);

            // Wheel rolling spin: locks up during hard braking (18.45..19.80) for authentic tire skid!
            bool hardBraking = st >= 18.25 && st <= 19.90;
            float brake01 = hardBraking ? (float)SmoothStep(18.25, 18.55, st) * (float)(1.0 - SmoothStep(19.70, 19.95, st)) : 0f;
            double wheelSpinScale = hardBraking ? (1.0 - 0.88 * brake01) : 1.0;
            wheelSpinDeg += (speed * dt / PartisanVehicleRig.WheelRadiusMeters) * (180.0 / System.Math.PI) * wheelSpinScale;

            // Suspension pitch (squat back on launch, nose-dive hard on screeching halt!) & cornering body roll
            double accel = f == 0 ? 0.0 : (speed - prevSpeed) / dt;
            double targetPitchDeg = System.Math.Clamp(-accel * 0.28, -3.2, 4.4);
            if (hardBraking)
                targetPitchDeg = 4.2 * brake01;
            else if (st > 19.90 && st < 20.75)
                targetPitchDeg = -1.6 * System.Math.Exp(-(st - 19.90) * 5.0) * System.Math.Sin((st - 19.90) * 14.0); // Heavy shock rebound!
            else if (st >= 2.15 && st < 3.6)
                targetPitchDeg = -2.2 * System.Math.Sin(SmoothStep(2.15, 3.6, st) * System.Math.PI); // Launch torque squat!

            double targetRollDeg = System.Math.Clamp(-yawRateDegPerSec * speed * 0.011, -4.5, 4.5);
            smoothedPitchDeg += (targetPitchDeg - smoothedPitchDeg) * System.Math.Min(1.0, dt * 10.0);
            smoothedRollDeg  += (targetRollDeg - smoothedRollDeg) * System.Math.Min(1.0, dt * 9.0);

            // Subtle diesel idle engine vibration + rough cobblestone/street heave
            double idleVib = 0.008 * System.Math.Sin(realT * 42.0) + 0.018 * System.Math.Clamp(speed / 15.0, 0.0, 1.0) * System.Math.Sin(realT * 19.0);

            // Headlights flick ON sharply inside the dark alley at st = 1.30s (boldest in dark alley, crisp on open street!)
            float headlights01 = 0f;
            if (st >= 1.30)
            {
                double dtHl = st - 1.30;
                float rawHl = dtHl < 0.07 ? (float)(dtHl / 0.07 * 1.40)
                            : dtHl < 0.15 ? (float)(1.40 - (dtHl - 0.07) / 0.08 * 0.20)
                            : 1.20f;
                // Slightly soften cone brightness once out of the dark alley onto sunlit street so front tires stay razor-clear
                float streetAtten = (float)(1.0 - 0.38 * SmoothStep(4.5, 6.2, st));
                headlights01 = rawHl * streetAtten;
            }

            // -----------------------------------------------------------------
            // 2. OVERHEAD F-16 PIRANHA FLIGHT PATH (WINGS DOWN -30 DEG ATTACK MODE!)
            // -----------------------------------------------------------------
            var piranhaPose = EvaluatePiranhaPose(st, dt);

            // -----------------------------------------------------------------
            // 3. PARTISAN RADAR LOCK, TURRET SLEW, GUN ELEVATION & ROTARY FIRE
            // -----------------------------------------------------------------
            Vec3 approxTurretWorld = pos + new Vec3(0, 3.6, 0);
            Vec3 toPiranha = piranhaPose.Position - approxTurretWorld;
            double targetWorldAzDeg = System.Math.Atan2(toPiranha.X, toPiranha.Z) * 180.0 / System.Math.PI;
            double horizDist = System.Math.Sqrt(toPiranha.X * toPiranha.X + toPiranha.Z * toPiranha.Z);
            double targetElevDeg = System.Math.Atan2(toPiranha.Y, System.Math.Max(1.0, horizDist)) * 180.0 / System.Math.PI;

            // Turret Yaw: forward during drive; powerfully rotates onto Piranha right after screeching halt (st >= 19.90s)!
            double desiredTurretYaw = 0.0;
            if (st >= 19.85)
            {
                // Lead the Piranha slightly so tracers fired at 23..26s intercept squarely at 26.2s!
                Vec3 leadTarget = piranhaPose.Position + piranhaPose.Velocity * 0.42;
                Vec3 toLead = leadTarget - approxTurretWorld;
                double leadAz = System.Math.Atan2(toLead.X, toLead.Z) * 180.0 / System.Math.PI;
                desiredTurretYaw = WrapAngleDeg(leadAz - yawDeg);
                double slewAlpha = SmoothStep(19.85, 21.45, st);
                turretYawDeg = LerpAngleDeg(turretYawDeg, desiredTurretYaw, System.Math.Min(1.0, slewAlpha * dt * 6.5));
            }
            else
            {
                turretYawDeg = LerpAngleDeg(turretYawDeg, 0.0, dt * 4.0);
            }

            // Gun Pod Elevation: level cruise (4 deg) during drive; pitches sharply skyward after halt (st >= 20.1s)!
            if (st >= 20.05)
            {
                Vec3 leadTarget = piranhaPose.Position + piranhaPose.Velocity * 0.42;
                Vec3 toLead = leadTarget - (pos + new Vec3(0, 3.9, 0));
                double leadH = System.Math.Sqrt(toLead.X * toLead.X + toLead.Z * toLead.Z);
                double desiredGunElev = System.Math.Clamp(System.Math.Atan2(toLead.Y, System.Math.Max(1.0, leadH)) * 180.0 / System.Math.PI, 4.0, 62.0);
                double elevRate = SmoothStep(20.05, 21.65, st);
                gunElevDeg += (desiredGunElev - gunElevDeg) * System.Math.Min(1.0, elevRate * dt * 5.8);
            }
            else
            {
                gunElevDeg += (4.0 - gunElevDeg) * System.Math.Min(1.0, dt * 4.0);
            }

            // Independent 2-Axis Radar Dish: scans smoothly in alley, snaps tightly onto Piranha during Act 3 close-up (st >= 7.1s)!
            float radarLockPulse = 0f;
            if (st < 6.8)
            {
                radarYawDeg = System.Math.Sin(st * 1.4) * 38.0;
                radarTiltDeg = -14.0;
            }
            else
            {
                double relAz = WrapAngleDeg(targetWorldAzDeg - (yawDeg + turretYawDeg));
                double desiredTilt = -System.Math.Clamp(targetElevDeg, 14.0, 56.0);
                double trackSpeed = st < 9.5 ? 5.5 : 7.5;
                radarYawDeg = LerpAngleDeg(radarYawDeg, relAz, System.Math.Min(1.0, dt * trackSpeed));
                radarTiltDeg += (desiredTilt - radarTiltDeg) * System.Math.Min(1.0, dt * trackSpeed);
                radarLockPulse = (float)(0.45 + 0.55 * System.Math.Max(0.0, System.Math.Sin(realT * 14.0)));
            }

            // Quad-Autocannon Rotary Spin & Top-Barrel Firing!
            bool spoolingBarrels = st >= 21.05 && st <= 26.60;
            bool firingBarrels   = st >= 21.55 && st <= 26.15;
            double barrelRpmDegPerSec = spoolingBarrels ? 760.0 * SmoothStep(21.05, 21.65, st) : 0.0;
            leftBarrelSpinDeg  += barrelRpmDegPerSec * dt;
            rightBarrelSpinDeg -= barrelRpmDegPerSec * dt; // Counter-rotating twin quad clusters!

            bool leftFlash = false, rightFlash = false;

            var partisanPose = new PartisanRigPose
            {
                Position = pos,
                YawDeg = yawDeg,
                SuspensionPitchDeg = smoothedPitchDeg,
                SuspensionRollDeg = smoothedRollDeg,
                SuspensionHeaveY = idleVib,
                FrontSteerDeg = smoothedSteerDeg,
                WheelSpinDeg = wheelSpinDeg,
                TurretYawDeg = turretYawDeg,
                RadarYawDeg = radarYawDeg,
                RadarTiltDeg = radarTiltDeg,
                GunElevationDeg = gunElevDeg,
                LeftBarrelSpinDeg = leftBarrelSpinDeg,
                RightBarrelSpinDeg = rightBarrelSpinDeg,
                Headlights01 = headlights01,
                Braking01 = brake01,
                RadarLockPulse01 = radarLockPulse
            };

            // -----------------------------------------------------------------
            // 4. DISCRETE AUDIO EVENTS & ROTARY TRACER SPAWNING
            // -----------------------------------------------------------------
            if (!firedHeadlightClick && st >= 1.30)
            {
                firedHeadlightClick = true;
                _audioEvents.Add(new FilmAudioEvent(realT, FilmAudioEventKind.HeadlightRelayClick, 0.95f, 0f, 1.0f, 0.24));
            }
            if (!firedAlleyRev && st >= 2.20)
            {
                firedAlleyRev = true;
                _audioEvents.Add(new FilmAudioEvent(realT, FilmAudioEventKind.DieselEngineRevSurge, 1.0f, 0f, 0.96f, 2.35));
            }
            if (!firedRadarPing1 && st >= 7.75)
            {
                firedRadarPing1 = true;
                _audioEvents.Add(new FilmAudioEvent(realT, FilmAudioEventKind.RadarTrackPing, 0.88f, 0.15f, 1.0f, 0.34));
            }
            if (!firedRadarPing2 && st >= 8.55)
            {
                firedRadarPing2 = true;
                _audioEvents.Add(new FilmAudioEvent(realT, FilmAudioEventKind.RadarTrackPing, 0.95f, 0.10f, 1.18f, 0.42));
            }
            if (!firedJetFlyby && st >= 9.65)
            {
                firedJetFlyby = true;
                _audioEvents.Add(new FilmAudioEvent(realT, FilmAudioEventKind.SonicFlybyWhoosh, 0.92f, 0f, 1.0f, 2.65, EngineSoundProfile.SmallSuperiorityXW, Prefer3DStereoFlyby: true));
            }
            if (!firedChirpRight && st >= 13.15)
            {
                firedChirpRight = true;
                _audioEvents.Add(new FilmAudioEvent(realT, FilmAudioEventKind.TireCornerChirp, 0.85f, -0.25f, 1.04f, 0.72));
            }
            if (!firedChirpLeft && st >= 15.20)
            {
                firedChirpLeft = true;
                _audioEvents.Add(new FilmAudioEvent(realT, FilmAudioEventKind.TireCornerChirp, 0.90f, 0.25f, 0.96f, 0.78));
            }
            if (!firedBrakeScreech && st >= 18.25)
            {
                firedBrakeScreech = true;
                _audioEvents.Add(new FilmAudioEvent(realT, FilmAudioEventKind.TireScreechBrakeHalt, 1.0f, 0f, 1.0f, 2.05));
            }
            if (!firedTurretSlew && st >= 19.95)
            {
                firedTurretSlew = true;
                _audioEvents.Add(new FilmAudioEvent(realT, FilmAudioEventKind.TurretHydraulicSlew, 0.92f, 0f, 1.0f, 1.75));
            }

            // Alternate 12-o'clock top-barrel rotary firing (~13 rounds/sec combined!)
            if (firingBarrels && st >= nextFireTime)
            {
                nextFireTime = st + 0.075;
                bool fireL = nextFireLeft;
                nextFireLeft = !nextFireLeft;
                if (fireL) leftFlash = true; else rightFlash = true;

                var (muzzlePos, muzzleDir) = PartisanVehicleRig.GetTopMuzzleWorld(partisanPose, fireL);
                // Slight realistic autocannon dispersion cone (~1.2 deg), tightening straight onto Piranha at final salvo!
                double spread = st > 24.4 ? 0.008 : 0.022;
                Vec3 aimDir = muzzleDir;
                if (st > 24.2)
                {
                    // Guide final burst cleanly toward Piranha hit point so the aerial hit looks razor-authentic!
                    Vec3 pFuture = EvaluatePiranhaPose(System.Math.Min(26.7, st + 0.44), dt).Position;
                    aimDir = (pFuture - muzzlePos).Normalized();
                }
                Vec3 jitter = new((rng.NextDouble() - 0.5) * spread, (rng.NextDouble() - 0.5) * spread, (rng.NextDouble() - 0.5) * spread);
                Vec3 shotDir = (aimDir + jitter).Normalized();

                tracers.Add(new TracerBolt
                {
                    Position = muzzlePos + shotDir * 0.6,
                    Velocity = shotDir * 142.0,
                    Age = 0.0,
                    MaxAge = 0.85
                });

                // Eject spinning 3D brass shell casing from ventral ejection port!
                Vec3 ejectPos = PartisanVehicleRig.GetShellEjectionWorld(partisanPose, fireL);
                Vec3 ejectOut = PartisanVehicleRig.BuildTurretWorldMatrix(partisanPose).TransformDirection(new Vec3(fireL ? -1.0 : 1.0, -0.35, -0.35)).Normalized();
                debris.Add(new TumbleDebris
                {
                    AssetId = UrbanEnvironmentBuilder.BrassCasingAssetId,
                    Position = ejectPos,
                    Velocity = ejectOut * (3.2 + rng.NextDouble() * 1.4) + new Vec3(0, 1.2 + rng.NextDouble(), 0),
                    RotationDeg = new Vec3(rng.NextDouble() * 360, rng.NextDouble() * 360, rng.NextDouble() * 360),
                    AngularVelDeg = new Vec3(520, 740, 410),
                    Scale = 1.15,
                    Age = 0.0,
                    MaxAge = 1.4
                });

                _audioEvents.Add(new FilmAudioEvent(
                    realT, FilmAudioEventKind.QuadAutocannonRound,
                    Intensity: 0.94f, Pan: fireL ? -0.22f : 0.22f,
                    PitchScale: 0.95f + (float)rng.NextDouble() * 0.12f, DurationSeconds: 0.18));
            }

            partisanPose.LeftMuzzleFlash = leftFlash;
            partisanPose.RightMuzzleFlash = rightFlash;

            // -----------------------------------------------------------------
            // 5. WHEEL WAKE DEBRIS (TRASH, GRAVEL, DUST) + BRAKE SMOKE & SKID MARKS
            // -----------------------------------------------------------------
            if (speed > 2.4 && st < 19.7)
            {
                Vec3 vehBack = PartisanVehicleRig.BuildVehicleGroundMatrix(partisanPose).TransformDirection(-Vec3.UnitZ);
                Vec3 vehRight = PartisanVehicleRig.BuildVehicleGroundMatrix(partisanPose).TransformDirection(Vec3.UnitX);
                double intensity = System.Math.Clamp((speed - 2.0) / 11.0, 0.2, 1.0);

                // Spawn dusty wheel wake puffs behind rear & front wheels
                for (int w = 0; w < 6; w += (speed > 8.0 ? 1 : 2))
                {
                    if (rng.NextDouble() > 0.65 * intensity) continue;
                    Vec3 contact = PartisanVehicleRig.GetWheelContactWorld(partisanPose, w);
                    puffs.Add(new SmokePuff
                    {
                        Position = contact + new Vec3(0, 0.28, 0) + vehBack * 0.45,
                        Velocity = vehBack * (2.2 + rng.NextDouble() * 2.5) + new Vec3((rng.NextDouble() - 0.5) * 1.6, 0.9 + rng.NextDouble() * 1.2, (rng.NextDouble() - 0.5) * 1.6),
                        Size = 0.72f + (float)rng.NextDouble() * 0.45f,
                        GrowRate = 1.45f,
                        R = 0.58f, G = 0.54f, B = 0.48f,
                        BaseAlpha = (float)(0.36 * intensity),
                        MaxAge = 1.25
                    });
                }

                // Kick up tumbling 3D TRASH paper scraps & GRAVEL chunks in the Partisan's wake!
                int debrisBurst = st < 7.5 ? 3 : 2;
                for (int d = 0; d < debrisBurst; d++)
                {
                    if (rng.NextDouble() > 0.72 * intensity) continue;
                    int wi = rng.Next(6);
                    Vec3 contact = PartisanVehicleRig.GetWheelContactWorld(partisanPose, wi);
                    bool isTrash = rng.NextDouble() < 0.42;
                    double sideKick = (wi % 2 == 0 ? 1.0 : -1.0) * (1.2 + rng.NextDouble() * 2.4);
                    debris.Add(new TumbleDebris
                    {
                        AssetId = isTrash ? UrbanEnvironmentBuilder.TrashScrapAssetId : UrbanEnvironmentBuilder.GravelChunkAssetId,
                        Position = contact + new Vec3(0, 0.16, 0),
                        Velocity = vehBack * (3.2 + rng.NextDouble() * 5.2) + vehRight * sideKick + new Vec3(0, (isTrash ? 2.8 : 2.1) + rng.NextDouble() * 2.6, 0),
                        RotationDeg = new Vec3(rng.NextDouble() * 360, rng.NextDouble() * 360, rng.NextDouble() * 360),
                        AngularVelDeg = new Vec3((rng.NextDouble() - 0.5) * 680, (rng.NextDouble() - 0.5) * 680, (rng.NextDouble() - 0.5) * 680),
                        Scale = isTrash ? (0.85 + rng.NextDouble() * 0.65) : (0.70 + rng.NextDouble() * 0.90),
                        Age = 0.0,
                        MaxAge = isTrash ? 2.1 : 1.35
                    });
                }
            }

            // SCREECHING HALT: Thick white-gray tire smoke + permanent dark rubber skid-mark decals on asphalt!
            if (hardBraking && brake01 > 0.25f)
            {
                Vec3 vehFwd = PartisanVehicleRig.BuildVehicleGroundMatrix(partisanPose).TransformDirection(Vec3.UnitZ).Normalized();
                Vec3 vehRight = PartisanVehicleRig.BuildVehicleGroundMatrix(partisanPose).TransformDirection(Vec3.UnitX).Normalized();

                for (int w = 0; w < 6; w++)
                {
                    Vec3 contact = PartisanVehicleRig.GetWheelContactWorld(partisanPose, w);
                    puffs.Add(new SmokePuff
                    {
                        Position = contact + new Vec3((rng.NextDouble() - 0.5) * 0.25, 0.24, (rng.NextDouble() - 0.5) * 0.25),
                        Velocity = -vehFwd * (1.5 + rng.NextDouble() * 2.0) + new Vec3((rng.NextDouble() - 0.5) * 1.4, 1.35 + rng.NextDouble() * 1.1, (rng.NextDouble() - 0.5) * 1.4),
                        Size = 0.85f + (float)rng.NextDouble() * 0.5f,
                        GrowRate = 1.95f,
                        R = 0.78f, G = 0.78f, B = 0.80f,
                        BaseAlpha = 0.48f * brake01,
                        MaxAge = 1.85
                    });
                }

                // Stamp dual parallel tire rubber skid marks onto the asphalt every 0.14s during the slide!
                if (st - lastSkidStampT >= 0.14)
                {
                    lastSkidStampT = st;
                    foreach (int wi in new[] { 4, 5 }) // Rear left & right tires lay continuous tracks!
                    {
                        Vec3 contact = PartisanVehicleRig.GetWheelContactWorld(partisanPose, wi);
                        skidDecals.Add(new VfxDecal(
                            _urbanAnchors.TireSkidDecalTexturePath,
                            Center: new Vec3(contact.X, 0.025, contact.Z),
                            Normal: Vec3.UnitY,
                            Right: vehRight,
                            Up: vehFwd,
                            Width: 0.92f,
                            Height: 2.35f,
                            Opacity: 0.76f * brake01,
                            HeatGlow01: 0f));
                    }
                }
            }

            // Ambient rising dark smoke from smoldering bombed-out wrecks along the city street
            if (f % 3 == 0)
            {
                foreach (var sp in _urbanAnchors.SmolderingWreckPoints)
                {
                    puffs.Add(new SmokePuff
                    {
                        Position = sp + new Vec3((rng.NextDouble() - 0.5) * 0.7, 0.2, (rng.NextDouble() - 0.5) * 0.7),
                        Velocity = new Vec3(0.45 + (rng.NextDouble() - 0.5) * 0.4, 2.2 + rng.NextDouble() * 1.1, 0.25),
                        Size = 1.15f + (float)rng.NextDouble() * 0.55f,
                        GrowRate = 1.1f,
                        R = 0.14f, G = 0.14f, B = 0.15f,
                        BaseAlpha = 0.40f,
                        MaxAge = 3.2
                    });
                }
            }

            // -----------------------------------------------------------------
            // 6. DIRECT AERIAL HIT ON THE PIRANHA (st = 26.15 .. 28.20 s)!
            // -----------------------------------------------------------------
            bool hitMoment1 = !firedHit1 && st >= 26.12;
            bool hitMoment2 = !firedHit2 && st >= 26.36;
            bool hitMoment3 = !firedHit3 && st >= 26.62;
            if (hitMoment1 || hitMoment2 || hitMoment3)
            {
                if (hitMoment1) firedHit1 = true;
                if (hitMoment2) firedHit2 = true;
                if (hitMoment3) firedHit3 = true;

                Vec3 hitOffset = hitMoment1 ? new Vec3(-1.4, -0.2, -1.8)
                               : hitMoment2 ? new Vec3( 0.8,  0.3, -3.2)
                                            : new Vec3(-2.6, -0.1, -4.6);
                Vec3 hitWorld = PiranhaFighterRig.BuildFighterWorldMatrix(piranhaPose).TransformPoint(hitOffset);

                _audioEvents.Add(new FilmAudioEvent(realT, FilmAudioEventKind.PiranhaAerialHit, 1.0f, hitMoment1 ? -0.15f : 0.15f, 1.0f, 0.85));

                // Blazing aerial flak explosion fireball + sparks + dark blast smoke!
                for (int k = 0; k < 18; k++)
                {
                    Vec3 burstDir = new Vec3(rng.NextDouble() - 0.5, rng.NextDouble() - 0.5, rng.NextDouble() - 0.5).Normalized();
                    puffs.Add(new SmokePuff
                    {
                        Position = hitWorld + burstDir * 0.5,
                        Velocity = piranhaPose.Velocity * 0.35 + burstDir * (8.0 + rng.NextDouble() * 14.0),
                        Size = 1.7f + (float)rng.NextDouble() * 1.2f,
                        GrowRate = 2.4f,
                        R = 1.00f, G = 0.44f + (float)rng.NextDouble() * 0.20f, B = 0.08f,
                        BaseAlpha = 0.96f,
                        MaxAge = 0.44,
                        IsAdditive = true
                    });
                }
                for (int k = 0; k < 10; k++)
                {
                    Vec3 burstDir = new Vec3(rng.NextDouble() - 0.5, rng.NextDouble() - 0.5, rng.NextDouble() - 0.5).Normalized();
                    puffs.Add(new SmokePuff
                    {
                        Position = hitWorld,
                        Velocity = piranhaPose.Velocity * 0.22 + burstDir * (4.0 + rng.NextDouble() * 6.0),
                        Size = 2.1f + (float)rng.NextDouble() * 1.3f,
                        GrowRate = 3.2f,
                        R = 0.12f, G = 0.12f, B = 0.13f,
                        BaseAlpha = 0.72f,
                        MaxAge = 1.85,
                        IsAdditive = false
                    });
                }
            }

            // Continuous trailing fire & thick black damage smoke pouring from the hit Piranha!
            if (st >= 26.15 && st < 28.25)
            {
                Vec3 dmgPt = PiranhaFighterRig.BuildFighterWorldMatrix(piranhaPose).TransformPoint(new Vec3(-1.3, 0.0, -2.8));
                puffs.Add(new SmokePuff
                {
                    Position = dmgPt,
                    Velocity = piranhaPose.Velocity * 0.18 + new Vec3((rng.NextDouble() - 0.5) * 2.5, 1.5, (rng.NextDouble() - 0.5) * 2.5),
                    Size = 1.8f,
                    GrowRate = 2.8f,
                    R = 0.11f, G = 0.11f, B = 0.12f,
                    BaseAlpha = 0.74f,
                    MaxAge = 1.65,
                    IsAdditive = false
                });
                puffs.Add(new SmokePuff
                {
                    Position = dmgPt,
                    Velocity = piranhaPose.Velocity * 0.30,
                    Size = 1.35f,
                    GrowRate = 1.1f,
                    R = 1.00f, G = 0.52f, B = 0.14f,
                    BaseAlpha = 0.92f,
                    MaxAge = 0.22,
                    IsAdditive = true
                });
            }

            // -----------------------------------------------------------------
            // 7. INTEGRATE DYNAMIC TRACERS, TUMBLING 3D DEBRIS & SMOKE PUFFS
            // -----------------------------------------------------------------
            for (int i = tracers.Count - 1; i >= 0; i--)
            {
                var tr = tracers[i];
                tr.Position += tr.Velocity * dt;
                tr.Age += dt;
                if (tr.Age >= tr.MaxAge) tracers.RemoveAt(i);
            }
            for (int i = debris.Count - 1; i >= 0; i--)
            {
                var d = debris[i];
                bool isTrash = d.AssetId == UrbanEnvironmentBuilder.TrashScrapAssetId;
                double gravity = isTrash ? -3.4 : -13.5; // Paper trash flutters lightly in the wake; gravel/brass arcs crisply!
                d.Velocity = new Vec3(d.Velocity.X * (isTrash ? 0.96 : 0.99), d.Velocity.Y + gravity * dt, d.Velocity.Z * (isTrash ? 0.96 : 0.99));
                d.Position += d.Velocity * dt;
                if (d.Position.Y < 0.05)
                {
                    d.Position = new Vec3(d.Position.X, 0.05, d.Position.Z);
                    d.Velocity = new Vec3(d.Velocity.X * 0.45, -d.Velocity.Y * 0.28, d.Velocity.Z * 0.45);
                }
                d.RotationDeg += d.AngularVelDeg * dt;
                d.Age += dt;
                if (d.Age >= d.MaxAge) debris.RemoveAt(i);
            }
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                var p = puffs[i];
                p.Position += p.Velocity * dt;
                p.Velocity *= p.IsAdditive ? 0.92 : 0.97;
                p.Size += p.GrowRate * (float)dt;
                p.Age += dt;
                if (p.Age >= p.MaxAge) puffs.RemoveAt(i);
            }

            // -----------------------------------------------------------------
            // 8. ASSEMBLE FRAME STATE, CAMERA & AUDIO TELEMETRY
            // -----------------------------------------------------------------
            var frame = new FilmFrameState
            {
                TimeSeconds = realT,
                FrameIndex = f,
                Atmosphere = UrbanConfig.ToAtmosphereState(realT),
                Camera = EvaluateCinemaCamera(st, partisanPose, piranhaPose, rng),
                HudCaption = EvaluateCaption(st)
            };

            // Static Urban Combat City (Streets, Bombed-Out Buildings, Barricades, Wrecks, Streetlamps)
            frame.Meshes.Add(new MeshDrawCall(UrbanEnvironmentBuilder.CityStreetsAssetId, Mat4.Identity));
            frame.Meshes.Add(new MeshDrawCall(UrbanEnvironmentBuilder.CityBuildingsAssetId, Mat4.Identity));
            frame.Meshes.Add(new MeshDrawCall(UrbanEnvironmentBuilder.CityPropsAssetId, Mat4.Identity));

            // Articulated 6x6 Partisan AA Vehicle + Overhead Attack-Mode F-16 Piranha!
            _partisanRig.EmitIntoFrame(frame, partisanPose, rng);
            _piranhaRig.EmitIntoFrame(frame, piranhaPose, realT, rng);

            // Tumbling 3D trash scraps, gravel stones & brass shell casings
            foreach (var d in debris)
            {
                Mat4 dm = Mat4.Translation(d.Position) *
                          Mat4.RotationY(d.RotationDeg.Y) *
                          Mat4.RotationX(d.RotationDeg.X) *
                          Mat4.RotationZ(d.RotationDeg.Z) *
                          Mat4.Scale(new Vec3(d.Scale, d.Scale, d.Scale));
                frame.Meshes.Add(new MeshDrawCall(d.AssetId, dm));
            }

            // Permanent rubber brake skid-mark decals stamped onto the street
            foreach (var sd in skidDecals)
                frame.Decals.Add(sd);

            // Blazing 30mm rotary tracer streams streaking skyward toward the Piranha!
            foreach (var tr in tracers)
            {
                Vec3 tail = tr.Position - tr.Velocity.Normalized() * 5.2;
                frame.Beams.Add(new VfxBeam(
                    tail, tr.Position,
                    RadiusStart: 0.05f, RadiusEnd: 0.14f,
                    R: 1.00f, G: 0.72f, B: 0.22f,
                    Alpha: 0.96f, CoreWhite: 0.95f));
            }

            // Expanding aerial hit shock rings right on impact frames
            if (st >= 26.12 && st <= 27.15)
            {
                double hAge = st - 26.12;
                if (hAge < 0.48)
                {
                    frame.ShockRings.Add(new VfxShockRing(
                        piranhaPose.Position, (frame.Camera.Eye - piranhaPose.Position).Normalized(),
                        Radius: (float)(1.2 + hAge * 13.5), Thickness: 0.34f,
                        R: 1.00f, G: 0.48f, B: 0.10f, Alpha: (float)(0.82 * (1.0 - hAge / 0.48))));
                }
                if (hAge < 0.35)
                {
                    frame.DynamicLights.Add(new VfxPointLight(
                        piranhaPose.Position, R: 1.00f, G: 0.62f, B: 0.18f,
                        Intensity: 48.0f * (float)(1.0 - hAge / 0.35), Range: 32.0f));
                }
            }

            // Billowing dust clouds, tire brake smoke, smoldering city smoke & flak explosion bursts
            foreach (var p in puffs)
            {
                float life = (float)(p.Age / p.MaxAge);
                float alpha = p.BaseAlpha * MathF.Min(1f, life * 6f) * MathF.Pow(1f - life, p.IsAdditive ? 1.2f : 1.5f);
                if (alpha < 0.01f) continue;
                frame.Particles.Add(new VfxParticle(
                    p.Position, p.Velocity, p.Size,
                    StretchFactor: p.IsAdditive ? 0.35f : 0f,
                    R: p.R, G: p.G, B: p.B, Alpha: alpha,
                    CoreWhite: p.IsAdditive ? 0.85f : 0f,
                    IsAlphaBlended: !p.IsAdditive));
            }

            _frames.Add(frame);

            // Continuous Audio Telemetry (Deep Armored V12 Diesel Engine RPM + Street Speed + Tire Skid!)
            float speed01 = (float)System.Math.Clamp(speed / 15.5, 0.0, 1.0);
            float throttle01 = st < 2.10 ? 0.12f
                             : st < 3.40 ? (float)(0.25 + 0.75 * SmoothStep(2.10, 3.0, st))
                             : st < 18.25 ? (float)System.Math.Clamp(0.48 + speed01 * 0.45 + System.Math.Max(0.0, accel) * 0.06, 0.35, 1.0)
                             : 0.16f;
            // Realistic 3-gear RPM sawtooth as the 25-ton 6x6 accelerates out of the alley & through the streets!
            float gearMod = speed01 < 0.35f ? (speed01 / 0.35f) * 0.72f
                          : speed01 < 0.70f ? 0.38f + ((speed01 - 0.35f) / 0.35f) * 0.52f
                                            : 0.52f + ((speed01 - 0.70f) / 0.30f) * 0.48f;
            float rpm01 = st < 2.10 ? 0.14f
                        : st < 2.90 ? (float)(0.14 + 0.76 * SmoothStep(2.10, 2.85, st))
                        : st >= 19.85 ? 0.18f
                        : System.Math.Clamp(0.24f + gearMod * 0.74f, 0.16f, 1.0f);

            // Lower vehicle engine presence during high-altitude Piranha sky shots
            float camProx = st is > 9.9 and < 12.2 ? 0.25f
                          : st >= 25.3 ? 0.22f
                          : st >= 28.20 ? 0.0f
                          : 0.92f;

            _audioTelemetry.Add(new FilmAudioTelemetry(
                TimeSeconds: realT,
                EngineThrottle: throttle01,
                EngineAcceleration01: (float)System.Math.Clamp(accel / 8.0, 0.0, 1.0),
                EnginePulseRateHz: 24f + rpm01 * 48f,
                EngineCameraProximity: camProx,
                EngineStereoPan: 0f,
                SpinalMacCharge01: 0f,
                ActiveMissilesCount: 0,
                IsAtmosphericJet: false,
                Afterburner01: 0f,
                IsArmoredGroundVehicle: true,
                VehicleRpm01: rpm01,
                VehicleSpeed01: speed01,
                TireSkid01: brake01));

            prevPos = pos;
            prevSpeed = speed;
            prevYawDeg = yawDeg;
        }
    }

    private static PiranhaRigPose EvaluatePiranhaPose(double st, double dt)
    {
        Vec3 EvalP(double t)
        {
            if (t < 17.5)
            {
                // Pass 1 (overhead recon/attack sweep framed during Act 3 zoom-out t = 9.6..12.4 s!)
                // Sweeps dynamically across the urban skyline from South-East to North-West at Y ~ 50m!
                double u = t - 10.9; // Centered right over Main Street at t = 10.9s!
                double x = -u * 26.0;
                double z = 112.0 + u * 14.0 + 9.0 * System.Math.Sin(u * 0.6);
                double y = 50.0 + 4.0 * System.Math.Sin(u * 0.7);
                return new Vec3(x, y, z);
            }
            else
            {
                // Pass 2 (Attack Run sweeping right into the Partisan's firing envelope; HIT at t = 26.2s!)
                // At t = 26.2s: Pos = (+12.0, 44.5, 134.0) — ~61m slant range at +42 deg elevation from Partisan!
                double u = t - 26.2;
                double x = 12.0 + u * 22.0;
                double z = 134.0 - u * 11.5;
                double y = 44.5 - u * 1.4;
                // Dramatic aerodynamic jolt & break-away climb/swerve right after taking autocannon fire (t > 26.15s)!
                if (t > 26.15)
                {
                    double h = t - 26.15;
                    y += h * h * 4.2;
                    x += h * h * 3.5;
                }
                return new Vec3(x, y, z);
            }
        }

        Vec3 p = EvalP(st);
        Vec3 pNext = EvalP(st + System.Math.Max(0.02, dt));
        Vec3 vel = (pNext - p) / System.Math.Max(0.02, dt);
        double yaw = System.Math.Atan2(vel.X, vel.Z) * 180.0 / System.Math.PI;
        double horiz = System.Math.Sqrt(vel.X * vel.X + vel.Z * vel.Z);
        double pitch = -System.Math.Atan2(vel.Y, System.Math.Max(1.0, horiz)) * 180.0 / System.Math.PI;
        double roll = st < 17.5 ? -28.0 : 24.0;

        // Sharp violent wing-rock jolt on autocannon impact!
        if (st >= 26.12)
        {
            double h = st - 26.12;
            roll += -56.0 * SmoothStep(0.0, 0.35, h) + 14.0 * System.Math.Sin(h * 22.0) * System.Math.Exp(-h * 2.5);
            pitch += -12.0 * SmoothStep(0.0, 0.45, h);
        }

        return new PiranhaRigPose
        {
            Position = p,
            Velocity = vel,
            YawDeg = yaw,
            PitchDeg = pitch,
            RollDeg = roll,
            CanopyOpen01 = 0.0,
            WingAttackFold01 = 1.0, // WINGS FOLDED DOWN -30 DEG IN ATTACK MODE!
            GearDeploy01 = 0.0,
            GearDoorsOpen01 = 0.0,
            ExhaustMode = EngineExhaustMode.AtmosphereAfterburner,
            Throttle01 = 0.88f,
            Afterburner01 = 0.72f
        };
    }

    private static FilmCameraState EvaluateCinemaCamera(double st, PartisanRigPose partisan, PiranhaRigPose piranha, Random rng)
    {
        // Hard instant smash cut to black at the very end of the film!
        if (st >= 28.22)
            return new FilmCameraState(new Vec3(0, 10, 0), new Vec3(0, 10, 10), Vec3.UnitY, 45.0, ExposureBoost: 0.0f);

        Vec3 shake = Vec3.Zero;
        double shakeAmp = 0.0;
        if (st >= 2.25 && st < 6.8) shakeAmp = 0.045;
        else if (st >= 18.25 && st < 19.9) shakeAmp = 0.085;
        else if (st >= 21.55 && st < 25.0) shakeAmp = 0.075;
        else if (st >= 26.12 && st < 27.1) shakeAmp = 0.24 * System.Math.Exp(-(st - 26.12) * 3.2);
        if (shakeAmp > 0.001)
            shake = new Vec3((rng.NextDouble() - 0.5) * shakeAmp, (rng.NextDouble() - 0.5) * shakeAmp, (rng.NextDouble() - 0.5) * shakeAmp);

        // ACT 1 (0.0 .. 3.35 s): Moody shadowed alley ambush — headlights snap ON & Partisan roars toward camera!
        if (st < 3.35)
        {
            double u = SmoothStep(0.0, 3.35, st);
            Vec3 eye = new Vec3(-7.4 + u * 2.4, 1.72 + u * 0.18, 2.35 - u * 0.35) + shake;
            Vec3 tgt = partisan.Position + new Vec3(2.8, 1.75, 0.0);
            return new FilmCameraState(eye, tgt, Vec3.UnitY, 44.0 - u * 3.0, ExposureBoost: 1.05f);
        }

        // ACT 2 (3.35 .. 7.20 s): Roaring out of alley onto cracked city street kicking up trash, gravel & dust!
        if (st < 7.20)
        {
            double u = SmoothStep(3.35, 7.20, st);
            Vec3 eye = new Vec3(6.4 + u * 1.4, 2.15 + u * 0.85, -3.2 + u * 16.5) + shake;
            Vec3 tgt = partisan.Position + new Vec3(-0.6, 2.1, 0.8);
            return new FilmCameraState(eye, tgt, Vec3.UnitY, 46.0, ExposureBoost: 1.06f);
        }

        // ACT 3A (7.20 .. 9.60 s): Tight close-up on the 2-axis radar dish rotating & tilting skyward to lock on!
        if (st < 9.60)
        {
            double u = SmoothStep(7.20, 9.60, st);
            Vec3 dishPos = PartisanVehicleRig.BuildRadarDishWorldMatrix(partisan).TransformPoint(Vec3.Zero);
            Vec3 eye = dishPos + new Vec3(3.4 - u * 0.5, 0.85 + u * 0.45, 3.1 - u * 0.4) + shake * 0.4;
            return new FilmCameraState(eye, dishPos + new Vec3(0, 0.08, 0), Vec3.UnitY, 34.0, ExposureBoost: 1.08f);
        }

        // ACT 3B (9.60 .. 12.40 s): Smooth dramatic zoom-out & tilt-up from radar past bombed towers to overhead Piranha!
        if (st < 12.40)
        {
            double u = SmoothStep(9.60, 12.40, st);
            Vec3 dishPos = PartisanVehicleRig.BuildRadarDishWorldMatrix(partisan).TransformPoint(Vec3.Zero);
            Vec3 startEye = dishPos + new Vec3(2.9, 1.30, 2.7);
            Vec3 endEye   = piranha.Position + new Vec3(-14.0, -9.5, -24.0);
            // Smooth camera pull-back & skyward crane zoom revealing the attack-mode Piranha overhead!
            double craneU = System.Math.Pow(u, 1.25);
            Vec3 eye = startEye + (endEye - startEye) * craneU;
            Vec3 tgt = dishPos + (piranha.Position - dishPos) * SmoothStep(0.0, 0.72, u);
            double fov = 34.0 + 12.0 * u;
            return new FilmCameraState(eye, tgt, Vec3.UnitY, fov, ExposureBoost: 1.06f);
        }

        // ACT 4 (12.40 .. 18.20 s): Low hero front-wheel steering & street slalom showcase!
        if (st < 18.20)
        {
            double u = (st - 12.40) / 5.80;
            // Ride low & close ahead-outboard so the chunky 3D chevron front tires cranking right & left fill the frame cleanly!
            double smoothSide = 5.2 - 10.4 * SmoothStep(0.38, 0.66, u);
            Vec3 eye = partisan.Position + new Vec3(smoothSide, 1.62, 9.2) + shake;
            // Keep eye inside Main Street corridor so it never clips a building facade!
            eye = new Vec3(System.Math.Clamp(eye.X, -9.6, 9.6), eye.Y, eye.Z);
            Vec3 tgt = partisan.Position + new Vec3(0.0, 1.55, 1.8); // Aimed squarely at front steering axle & armored nose!
            return new FilmCameraState(eye, tgt, Vec3.UnitY, 44.0, ExposureBoost: 1.06f);
        }

        // ACT 5 (18.20 .. 24.80 s): Screeching halt -> turret slew -> cannon pitch-up -> rotary quad-autocannon barrage!
        if (st < 24.80)
        {
            if (st < 20.15)
            {
                // Low front-quarter anchor camera watching the 25-ton 6x6 charge in and lock all 6 wheels in smoke!
                double u = SmoothStep(18.20, 20.15, st);
                Vec3 eye = new Vec3(-4.2 - u * 1.3, 1.45 + u * 0.48, 98.8 - u * 0.5) + shake;
                Vec3 tgt = partisan.Position + new Vec3(0.0, 1.65, 1.0);
                return new FilmCameraState(eye, tgt, Vec3.UnitY, 44.0, ExposureBoost: 1.06f);
            }
            else
            {
                // Hero low AA weapon-showcase orbit: backed slightly to frame FULL muzzle flashes & rising golden tracer streams!
                double u = SmoothStep(20.15, 24.80, st);
                Vec3 eye = new Vec3(-5.5 - u * 1.4, 1.93 + u * 1.15, 98.3 + u * 2.2) + shake;
                Vec3 tgt = partisan.Position + new Vec3(0.5, 3.65 + u * 1.35, 0.6);
                float flash = (partisan.LeftMuzzleFlash || partisan.RightMuzzleFlash) ? 0.04f : 0f;
                return new FilmCameraState(eye, tgt, Vec3.UnitY, 48.0, ExposureBoost: 1.08f, FlashIntensity: flash);
            }
        }

        // ACT 6 (24.80 .. 28.22 s): Dramatic zoom-out following the tracer streams straight into the DIRECT HIT on the Piranha!
        {
            double zoomU = SmoothStep(24.80, 25.95, st);
            Vec3 groundEye = new Vec3(-6.9, 3.08, 100.5);
            Vec3 aerialEye = piranha.Position + new Vec3(-15.5, -5.5, -19.5);
            Vec3 eye = groundEye + (aerialEye - groundEye) * zoomU + shake;
            Vec3 groundTgt = partisan.Position + new Vec3(0.5, 5.0, 0.6);
            Vec3 tgt = groundTgt + (piranha.Position - groundTgt) * SmoothStep(0.0, 0.72, zoomU);
            float impactFlash = (st >= 26.12 && st <= 26.26) ? (float)(0.38 * (1.0 - (st - 26.12) / 0.14))
                              : (st >= 26.36 && st <= 26.48) ? (float)(0.26 * (1.0 - (st - 26.36) / 0.12))
                              : 0f;
            return new FilmCameraState(eye, tgt, Vec3.UnitY, 42.0 - zoomU * 4.0, ExposureBoost: 1.08f, FlashIntensity: impactFlash);
        }
    }

    private static string EvaluateCaption(double st)
    {
        if (st < 1.30) return "IRONHAVEN SECTOR 7 — PARTISAN AA IN AMBUSH";
        if (st < 3.35) return "HEADLIGHTS ON — V12 DIESEL SPOOLING";
        if (st < 7.20) return "BREAKOUT — KICKING UP URBAN DEBRIS";
        if (st < 9.60) return "PHASED-ARRAY RADAR — ACQUIRING HOSTILE AIRCRAFT";
        if (st < 12.40) return "BANDIT OVERHEAD — F-16 PIRANHA IN ATTACK CONFIGURATION";
        if (st < 18.20) return "EVASIVE INTERCEPT — 6x6 HIGH-SPEED STREET SLALOM";
        if (st < 20.15) return "EMERGENCY BRAKE HALT — LOCKING FIRING STANCE";
        if (st < 21.55) return "TURRET SLEW & TWIN QUAD-AUTOCANNON ELEVATION";
        if (st < 24.80) return "WEAPONS FREE — ROTARY 30MM FLAK BARRAGE";
        if (st < 28.22) return "DIRECT HIT ON PIRANHA";
        return "";
    }

    private static Vec3 EvaluateRoutePos(double st)
    {
        if (st <= RouteWaypoints[0].T) return new Vec3(RouteWaypoints[0].X, 0.0, RouteWaypoints[0].Z);
        int last = RouteWaypoints.Length - 1;
        if (st >= RouteWaypoints[last].T) return new Vec3(RouteWaypoints[last].X, 0.0, RouteWaypoints[last].Z);

        int idx = 0;
        for (int i = 0; i < last; i++)
        {
            if (st >= RouteWaypoints[i].T && st <= RouteWaypoints[i + 1].T)
            {
                idx = i;
                break;
            }
        }

        // Catmull-Rom spline with clamped tangent at stationary alley/halt endpoints!
        var w1 = RouteWaypoints[idx];
        var w2 = RouteWaypoints[idx + 1];
        double span = System.Math.Max(1e-5, w2.T - w1.T);
        double u = (st - w1.T) / span;

        // If stationary segment (alley wait or post-halt), hold exact position with zero spline overshoot!
        if (System.Math.Abs(w2.X - w1.X) < 1e-4 && System.Math.Abs(w2.Z - w1.Z) < 1e-4)
            return new Vec3(w1.X, 0.0, w1.Z);

        Vec3 p1 = new(w1.X, 0.0, w1.Z);
        Vec3 p2 = new(w2.X, 0.0, w2.Z);
        Vec3 p0 = idx > 0 ? new Vec3(RouteWaypoints[idx - 1].X, 0.0, RouteWaypoints[idx - 1].Z) : p1;
        Vec3 p3 = idx + 2 <= last ? new Vec3(RouteWaypoints[idx + 2].X, 0.0, RouteWaypoints[idx + 2].Z) : p2;

        // Smooth ease-in out of alley (idx == 1) and ease-out into screeching halt (idx == last - 2)
        if (idx == 1) u = u * u * (2.0 - u); // Strong explosive acceleration out of alley!
        if (idx == last - 2) u = 1.0 - (1.0 - u) * (1.0 - u); // Hard rapid braking deceleration into halt!

        Vec3 m1 = (p2 - p0) * 0.5;
        Vec3 m2 = (p3 - p1) * 0.5;
        if (idx == 1) m1 = new Vec3(6.5, 0.0, 0.0); // Launch strictly East out of the alley walls!
        if (idx == last - 2) m2 = Vec3.Zero;       // Come to dead zero velocity at halt!

        double u2 = u * u, u3 = u2 * u;
        double h00 = 2 * u3 - 3 * u2 + 1;
        double h10 = u3 - 2 * u2 + u;
        double h01 = -2 * u3 + 3 * u2;
        double h11 = u3 - u2;
        return p1 * h00 + m1 * h10 + p2 * h01 + m2 * h11;
    }

    private static double SmoothStep(double e0, double e1, double x)
    {
        double t = System.Math.Clamp((x - e0) / System.Math.Max(1e-6, e1 - e0), 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }

    private static double WrapAngleDeg(double deg)
    {
        while (deg > 180.0) deg -= 360.0;
        while (deg < -180.0) deg += 360.0;
        return deg;
    }

    private static double LerpAngleDeg(double a, double b, double t) =>
        a + WrapAngleDeg(b - a) * System.Math.Clamp(t, 0.0, 1.0);
}
