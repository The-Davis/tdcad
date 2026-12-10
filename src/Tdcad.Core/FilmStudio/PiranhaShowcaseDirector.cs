using Tdcad.Core.Math;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Cinematic Film Studio director for the Avenger-faction **F-16 Piranha Superiority Fighter**.
/// Supports TWO full showcase modes:
///   1. <c>piranha_canyon_sortie</c> (Atmosphere Ground Mode): Configurable alpine/canyon landscape +
///      lighted military runway, canopy seal, heat-shimmer taxi, roaring Mach-diamond afterburner takeoff,
///      retracting gear &amp; -30 deg attack wing fold, high-G canyon slalom with wingtip vapor trails,
///      dual GAU-20 Vulcan rotary cannon strafe, and full 4x Hound missile ripple salvo!
///   2. <c>piranha_space_patrol</c> (Deep Space Mode): High-G orbital patrol using Avenger-style streaming
///      ion/plasma exhaust particles, dual GAU-20 rotary cannon bursts, and 4x Hound missile salvo!
/// </summary>
public sealed class PiranhaShowcaseDirector : IFilmDirector
{
    public static readonly FilmScenarioInfo CanyonSortieMetadata = new(
        "piranha_canyon_sortie",
        "F-16 Piranha — Airbase Taxi, Takeoff & Canyon Weapons Sortie",
        "Full atmospheric ground-mode sortie: mountain canyon & lighted runway, canopy close, heat-shimmer taxi, afterburner takeoff, gear retract, -30° wing fold, GAU-20 strafe, and 4× Hound missile salvo!",
        20.0);

    public static readonly FilmScenarioInfo SpacePatrolMetadata = new(
        "piranha_space_patrol",
        "F-16 Piranha — Deep Space Combat Patrol & Weapons Demo",
        "Deep-space superiority patrol featuring Avenger-style streaming plasma exhaust particles, high-G rolls, dual GAU-20 rotary bursts, and 4× Hound missile ripple launch.",
        12.0);

    private sealed class ActiveHoundMissile
    {
        public int StationIndex;
        public double LaunchTime;
        public Vec3 Position;
        public Vec3 Velocity;
        public Vec3 Forward;
        public double Speed;
        public double DetonateTime;
        public bool Detonated;
        public Vec3 TargetPos;
        public readonly List<Vec3> Trail = [];
    }

    private sealed class TracerBolt
    {
        public Vec3 Position;
        public Vec3 Velocity;
        public double BornTime;
        public double Life;
    }

    private sealed class CanyonExplosion
    {
        public Vec3 Center;
        public double StartTime;
        public double Duration;
        public float Scale;
    }

    public FilmScenarioInfo Info { get; }
    public FilmProjectConfig Config { get; }
    public FilmAssetLibrary Assets { get; }
    public LandscapeConfig? Landscape { get; }
    public IReadOnlyList<FilmFrameState> Frames => _frames;
    public IReadOnlyList<FilmAudioEvent> AudioEvents => _audioEvents;
    public IReadOnlyList<FilmAudioTelemetry> AudioTelemetry => _audioTelemetry;

    private readonly List<FilmFrameState> _frames = [];
    private readonly List<FilmAudioEvent> _audioEvents = [];
    private readonly List<FilmAudioTelemetry> _audioTelemetry = [];
    private readonly PiranhaFighterRig _rig;
    private readonly bool _isSpaceMode;

    public PiranhaShowcaseDirector(FilmProjectConfig config, bool spaceMode = false, FilmAssetLibrary? cachedAssets = null, LandscapeConfig? landscapeOverride = null)
    {
        Config = config;
        _isSpaceMode = spaceMode;
        Info = spaceMode ? SpacePatrolMetadata : CanyonSortieMetadata;

        string piranhaDir = ResolvePiranhaDir(config.ModelBaseDirectory);
        _rig = new PiranhaFighterRig(piranhaDir, cachedAssets);
        Assets = _rig.Assets;

        if (!spaceMode)
        {
            // Load configurable landscape JSON if present in Piranha folder, otherwise generate & save default!
            string cfgPath = Path.Combine(piranhaDir, "piranha_canyon_landscape.json");
            Landscape = landscapeOverride ?? (File.Exists(cfgPath)
                ? LandscapeConfig.LoadFromFile(cfgPath)
                : LandscapeConfig.CreatePiranhaCanyonAirbase(config.Seed));
            if (!File.Exists(cfgPath))
                Landscape.SaveToFile(cfgPath);

            if (!Assets.Assets.ContainsKey("env_terrain"))
                LandscapeGeometryGenerator.BuildIntoLibrary(Assets, Landscape, Path.Combine(piranhaDir, "textures"));
        }

        SimulateAllFrames();
    }

    private static string ResolvePiranhaDir(string configuredDir)
    {
        if (!string.IsNullOrWhiteSpace(configuredDir) &&
            File.Exists(Path.Combine(configuredDir, "Piranha.tdcad")))
            return configuredDir;

        return FilmStudioRegistry.ResolveDefaultPiranhaModelDirectory(configuredDir);
    }

    private void SimulateAllFrames()
    {
        if (_isSpaceMode) SimulateSpacePatrol();
        else SimulateCanyonSortie();
    }

    // =========================================================================
    // SCENARIO 1: ATMOSPHERIC AIRBASE TAXI, TAKEOFF, CANYON SLALOM & WEAPONS!
    // =========================================================================

    private void SimulateCanyonSortie()
    {
        var land = Landscape!;
        int totalFrames = Config.TotalFrames;
        double dt = 1.0 / System.Math.Max(1, Config.Fps);
        double dur = System.Math.Max(6.0, Config.DurationSeconds);
        double tScale = dur / 20.0; // Scales choreography cleanly if user picks shorter/longer duration!
        double T(double nominalSec) => nominalSec * tScale;

        var rng = new Random(Config.Seed ^ 0x4F16A9);
        var activeMissiles = new List<ActiveHoundMissile>();
        var tracers = new List<TracerBolt>();
        var explosions = new List<CanyonExplosion>();
        var wingtipLeftTrail = new List<(Vec3 Pos, double Born)>();
        var wingtipRightTrail = new List<(Vec3 Pos, double Born)>();
        var smokePuffs = new List<(Vec3 Pos, Vec3 Vel, double Born, double Life, float Size, float Gray)>();

        // Pre-seed soft volumetric sunlit cumulus cloud banks drifting high above the canyon peaks
        var cloudPuffs = new List<(Vec3 BasePos, float Size, float Shade)>();
        var cloudRng = new Random(land.Seed ^ 0x51C0AD);
        int cloudClusters = System.Math.Clamp((int)(land.CloudCoverage * 20), 6, 20);
        for (int c = 0; c < cloudClusters; c++)
        {
            double cx = (cloudRng.NextDouble() * 2.0 - 1.0) * land.TerrainHalfWidthX * 0.80;
            double cz = land.TerrainMinZ + 200.0 + cloudRng.NextDouble() * (land.TerrainMaxZ - land.TerrainMinZ - 350.0);
            double cy = land.CloudAltitudeMeters + (cloudRng.NextDouble() - 0.5) * 110.0;
            for (int p = 0; p < 5; p++)
            {
                Vec3 bp = new(cx + (cloudRng.NextDouble() - 0.5) * 160.0, cy + (cloudRng.NextDouble() - 0.3) * 32.0, cz + (cloudRng.NextDouble() - 0.5) * 160.0);
                cloudPuffs.Add((bp, (float)(95.0 + cloudRng.NextDouble() * 115.0), (float)(0.86 + cloudRng.NextDouble() * 0.14)));
            }
        }

        bool canopyAudioFired = false, burnerAudioFired = false, gearAudioFired = false, wingFoldAudioFired = false;
        bool gauBurst1Fired = false, gauBurst2Fired = false, flybyFired = false, spaceBreakWhooshFired = false;
        bool[] missileLaunched = new bool[4];
        double[] missileTimes = [T(13.4), T(13.9), T(14.4), T(14.9)];

        // Integrate fighter position along runway -> climb -> winding canyon corridor!
        double zPos = -55.0;
        double xPos = 0.0;
        double yPos = PiranhaFighterRig.GearGroundClearanceY; // Exact tarmac tire contact at Y = 0.0!
        double prevX = xPos, prevY = yPos, prevZ = zPos;

        for (int f = 0; f < totalFrames; f++)
        {
            double t = f * dt;
            double nt = t / tScale; // Normalized 0..20s choreography timeline

            var pose = new PiranhaRigPose();

            // 1. Speed, Throttle & Exhaust Regime across the 5 Acts (Taxi -> Takeoff -> Wing Fold -> Maverick Canyon -> Climb to Space!)
            double speed;
            float spaceBlend = (float)SmoothStep(16.3, 19.0, nt);
            if (nt < 1.2)
            {
                // Parked on tarmac while transparent canopy closes & engine idles with heat shimmer
                speed = 0.0;
                pose.Throttle01 = (float)(0.22 + 0.15 * (nt / 1.2));
                pose.Afterburner01 = 0f;
                pose.ExhaustMode = EngineExhaustMode.AtmosphereHeatShimmer;
            }
            else if (nt < 4.0)
            {
                // Smooth runway taxi under normal jet thrust (rippling heat shimmer!)
                double u = SmoothStep(1.2, 4.0, nt);
                speed = 18.0 + 28.0 * u;
                pose.Throttle01 = (float)(0.38 + 0.25 * u);
                pose.Afterburner01 = 0f;
                pose.ExhaustMode = EngineExhaustMode.AtmosphereHeatShimmer;
            }
            else if (nt < 8.6)
            {
                // FULL AFTERBURNER TAKEOFF ROLL, LIFTOFF, GEAR RETRACT & ATTACK WING FOLD!
                double u = SmoothStep(4.0, 8.6, nt);
                speed = 46.0 + 138.0 * u;
                pose.Throttle01 = 1.0f;
                pose.Afterburner01 = (float)SmoothStep(4.0, 4.5, nt);
                pose.ExhaustMode = EngineExhaustMode.AtmosphereAfterburner;
            }
            else if (nt < 9.4)
            {
                // Brief normal-thrust atmospheric glide dropping into the canyon mouth (shows in-flight heat shimmer!)
                speed = 184.0;
                pose.Throttle01 = 0.72f;
                pose.Afterburner01 = 0f;
                pose.ExhaustMode = EngineExhaustMode.AtmosphereHeatShimmer;
            }
            else if (nt < 18.2)
            {
                // Supersonic Top Gun canyon slalom, GAU-20 strafe, Hound missile salvo & steep afterburner space climb!
                double climbBoost = SmoothStep(15.6, 18.2, nt) * 145.0;
                speed = 205.0 + climbBoost;
                pose.Throttle01 = 1.0f;
                pose.Afterburner01 = (float)(0.82 + 0.18 * SmoothStep(15.6, 17.0, nt));
                pose.ExhaustMode = EngineExhaustMode.AtmosphereAfterburner;
            }
            else
            {
                // BREAKING ATMOSPHERE INTO DEEP SPACE — seamless ignition of Avenger-style Space Plasma Particles!
                speed = 350.0 + SmoothStep(18.2, 20.0, nt) * 90.0;
                pose.Throttle01 = 0.96f;
                pose.Afterburner01 = 0f;
                pose.ExhaustMode = EngineExhaustMode.SpaceParticles;
            }

            // Advance Z along runway & canyon corridor (slower horizontal Z once climbing steeply into orbit)
            double horizFactor = 1.0 - 0.58 * SmoothStep(15.6, 17.6, nt);
            zPos += speed * horizFactor * dt;

            // Compute X (centerline on runway, weaving aggressively down the canyon gorge!)
            double targetX = land.GetCanyonCenterX(zPos);
            if (nt < 8.4) targetX = 0.0;
            else if (nt < 16.0) targetX *= SmoothStep(8.4, 9.6, nt);
            else targetX = xPos + (targetX - xPos) * 0.02; // hold clean orbital climb line!
            xPos = targetX;

            // Compute Y (dead-flat tarmac until rotation at nt = 5.3s, low Maverick canyon run, then steep climb into space!)
            if (nt < 5.3)
            {
                yPos = PiranhaFighterRig.GearGroundClearanceY;
            }
            else if (nt < 15.6)
            {
                double climbU = SmoothStep(5.3, 8.8, nt);
                double canyonAlt = 42.0 + 13.0 * System.Math.Sin((nt - 8.8) * 1.15);
                yPos = PiranhaFighterRig.GearGroundClearanceY + (canyonAlt - PiranhaFighterRig.GearGroundClearanceY) * climbU;
            }
            else
            {
                // Steep vertical climb straight out of the canyon through the stratosphere into deep space!
                double climbRate = SmoothStep(15.6, 17.0, nt) * 440.0;
                yPos += climbRate * dt;
            }

            Vec3 curPos = new(xPos, yPos, zPos);
            Vec3 vel = (f == 0) ? new Vec3(0, 0, speed) : (curPos - new Vec3(prevX, prevY, prevZ)) / dt;
            prevX = xPos; prevY = yPos; prevZ = zPos;

            // Compute aerodynamic heading (Yaw), takeoff/space-climb Pitch, and aggressive Top Gun: Maverick Roll/Bank!
            double lookZ = zPos + System.Math.Max(22.0, speed * 0.24);
            double nextX = (nt < 8.4) ? 0.0 : (nt < 16.0 ? land.GetCanyonCenterX(lookZ) * SmoothStep(8.4, 9.6, nt) : xPos);
            double dx = nextX - xPos;
            double dz = System.Math.Max(1.0, lookZ - zPos);
            double yawDeg = System.Math.Atan2(dx, dz) * 180.0 / System.Math.PI;

            double pitchDeg;
            if (nt < 5.0) pitchDeg = 0.0;
            else if (nt < 7.6) pitchDeg = -14.5 * SmoothStep(5.0, 5.9, nt) * (1.0 - 0.55 * SmoothStep(6.5, 7.6, nt)); // -X rotation pitches nose UP (+Y)
            else if (nt < 15.6) pitchDeg = -System.Math.Clamp(vel.Y / System.Math.Max(40.0, speed), -0.35, 0.35) * 48.0;
            else pitchDeg = -72.0 * SmoothStep(15.6, 16.9, nt) + 20.0 * SmoothStep(18.6, 20.0, nt); // Steep 72-deg climb into orbit, easing slightly into space patrol!

            // TOP GUN: MAVERICK CANYON BANKING & SNAP-ROLLS!
            // Positive curvature (curving left +X) -> negative rollDeg (left wing drops); curving right (-X) -> positive rollDeg!
            double look2Z = zPos + 85.0;
            double x2 = (nt < 8.6 || nt >= 15.8) ? xPos : land.GetCanyonCenterX(look2Z) * SmoothStep(8.6, 9.6, nt);
            double curv = (x2 - 2.0 * nextX + xPos);
            double rollDeg = 0.0;
            if (nt >= 8.8 && nt < 15.8)
            {
                double envIn = SmoothStep(8.8, 9.6, nt);
                double envOut = 1.0 - SmoothStep(15.1, 15.8, nt);
                // Steep 68..84 deg knife-edge canyon banking + dynamic weaving S-bank!
                double canyonBank = System.Math.Clamp(-curv * 14.0 + System.Math.Sin((nt - 9.0) * 1.85) * 58.0, -82.0, 82.0);
                // Thrilling 360-deg Maverick aileron roll between the two GAU-20 strafing runs!
                double snapRoll = 360.0 * SmoothStep(11.35, 12.35, nt);
                rollDeg = (canyonBank + snapRoll) * envIn * envOut;
            }
            else if (nt >= 15.8)
            {
                // Heroic graceful 360-deg orbital ascent roll climbing straight into the stars!
                rollDeg = 360.0 * SmoothStep(16.2, 19.4, nt);
            }

            pose.Position = curPos;
            pose.Velocity = vel;
            pose.YawDeg = yawDeg;
            pose.PitchDeg = pitchDeg;
            pose.RollDeg = rollDeg;

            // 2. Exact Articulation Sequence:
            //    Canopy closes (0.2..1.6s) -> Takeoff -> Landing Gear retracts (5.7..6.9s) -> Bay Doors close (6.8..7.4s)
            //    -> THEN Forward-Swept Wings rotate DOWN to -30 deg attack position (7.5..8.9s)!
            pose.CanopyOpen01     = 1.0 - SmoothStep(0.2, 1.6, nt);
            pose.GearDeploy01     = 1.0 - SmoothStep(5.7, 6.9, nt);
            pose.GearDoorsOpen01  = 1.0 - SmoothStep(6.8, 7.4, nt);
            pose.WingAttackFold01 = SmoothStep(7.5, 8.9, nt);

            // 3. Audio Discrete Events
            if (!canopyAudioFired && nt >= 0.25)
            {
                canopyAudioFired = true;
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.CanopySealServo, 0.85f, 0f, 1.0f, 1.4 * tScale));
            }
            if (!burnerAudioFired && nt >= 4.0)
            {
                burnerAudioFired = true;
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.JetAfterburnerIgnite, 1.0f, 0f, 1.0f, 1.2 * tScale));
            }
            if (!gearAudioFired && nt >= 5.75)
            {
                gearAudioFired = true;
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.GearAndWingFoldServo, 0.88f, 0f, 0.95f, 1.3 * tScale));
            }
            if (!wingFoldAudioFired && nt >= 7.50)
            {
                wingFoldAudioFired = true;
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.GearAndWingFoldServo, 0.95f, 0f, 1.15f, 1.4 * tScale));
            }
            if (!flybyFired && nt >= 11.4)
            {
                flybyFired = true;
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.SonicFlybyWhoosh, 0.95f, 0.15f, 1.0f, 1.25 * tScale, EngineSoundProfile.SmallSuperiorityXW, Prefer3DStereoFlyby: true));
            }
            if (!spaceBreakWhooshFired && nt >= 17.8)
            {
                spaceBreakWhooshFired = true;
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.SonicFlybyWhoosh, 0.85f, -0.2f, 0.86f, 1.6 * tScale, EngineSoundProfile.SmallSuperiorityXW, Prefer3DStereoFlyby: true));
            }

            // 4. Dual GAU-20 6-Barrel Rotary Cannon Bursts (9.9..11.0s & 12.2..13.1s)
            bool firingGau = (nt >= 9.9 && nt <= 11.0) || (nt >= 12.2 && nt <= 13.15);
            pose.Gau20Firing = firingGau;
            if (!gauBurst1Fired && nt >= 9.9)
            {
                gauBurst1Fired = true;
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.Gau20CannonBurst, 1.0f, 0f, 1.0f, 1.1 * tScale));
            }
            if (!gauBurst2Fired && nt >= 12.2)
            {
                gauBurst2Fired = true;
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.Gau20CannonBurst, 1.0f, 0f, 1.05f, 0.95 * tScale));
            }

            Mat4 fighterWorld = PiranhaFighterRig.BuildFighterWorldMatrix(pose);
            Vec3 fighterFwd = fighterWorld.TransformDirection(Vec3.UnitZ).Normalized();

            if (firingGau)
            {
                foreach (double sx in new[] { -0.88, 0.88 })
                {
                    Vec3 muz = fighterWorld.TransformPoint(new Vec3(sx, 0.62, -1.48));
                    Vec3 spread = new((rng.NextDouble() - 0.5) * 14.0, (rng.NextDouble() - 0.5) * 10.0 - 18.0, (rng.NextDouble() - 0.5) * 10.0);
                    tracers.Add(new TracerBolt { Position = muz, Velocity = fighterFwd * 560.0 + spread, BornTime = t, Life = 0.72 });
                }
                // Spawn canyon-wall impact dust & fire bursts ahead of tracers!
                if (f % 6 == 0)
                {
                    double impactZ = zPos + 240.0 + rng.NextDouble() * 90.0;
                    double impactX = land.GetCanyonCenterX(impactZ) + (rng.NextDouble() - 0.5) * 75.0;
                    double impactY = land.EvaluateTerrainHeight(impactX, impactZ) + 4.0;
                    explosions.Add(new CanyonExplosion { Center = new Vec3(impactX, impactY, impactZ), StartTime = t + 0.35, Duration = 0.95, Scale = 10.0f });
                }
            }

            // 5. Ripple Launch All 4 Modernized Hound Air-to-Air Missiles!
            for (int m = 0; m < 4; m++)
            {
                pose.MissileStillMounted[m] = !missileLaunched[m];
                if (!missileLaunched[m] && t >= missileTimes[m])
                {
                    missileLaunched[m] = true;
                    pose.MissileStillMounted[m] = false;
                    Mat4 stMat = PiranhaFighterRig.ComputeHoundStationWorldMatrix(pose, m);
                    Vec3 launchPos = stMat.TransformPoint(Vec3.Zero);
                    double tgtZ = zPos + 640.0 + m * 95.0;
                    double tgtX = land.GetCanyonCenterX(tgtZ) + (m % 2 == 0 ? -28.0 : 28.0);
                    double tgtY = land.EvaluateTerrainHeight(tgtX, tgtZ) + 28.0;
                    var msl = new ActiveHoundMissile
                    {
                        StationIndex = m,
                        LaunchTime = t,
                        Position = launchPos,
                        Forward = fighterFwd,
                        Speed = speed + 55.0,
                        Velocity = fighterFwd * (speed + 55.0),
                        TargetPos = new Vec3(tgtX, tgtY, tgtZ),
                        DetonateTime = t + 1.55 + m * 0.12
                    };
                    activeMissiles.Add(msl);
                    _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.MissileLaunch, 1.0f, m % 2 == 0 ? -0.35f : 0.35f, 1.05f + m * 0.04f, 0.9));
                }
            }

            // Tire takeoff dust puffs on rotation
            if (nt >= 5.3 && nt <= 6.1 && f % 2 == 0)
            {
                foreach (double sx in new[] { -2.2, 2.2 })
                    smokePuffs.Add((new Vec3(xPos + sx, 0.35, zPos - 6.8), new Vec3(sx * 1.4, 2.4, -12.0), t, 0.85, 1.9f, 0.82f));
            }

            // Wingtip high-G condensation vapor trails during hard canyon banking!
            if (nt >= 9.0 && nt <= 16.4 && System.Math.Abs(rollDeg) > 14.0)
            {
                Mat4 tipL = PiranhaFighterRig.ComputeHoundStationWorldMatrix(pose, 2);
                Mat4 tipR = PiranhaFighterRig.ComputeHoundStationWorldMatrix(pose, 3);
                wingtipLeftTrail.Add((tipL.TransformPoint(Vec3.Zero), t));
                wingtipRightTrail.Add((tipR.TransformPoint(Vec3.Zero), t));
            }

            // Build Frame State!
            var frame = new FilmFrameState
            {
                FrameIndex = f,
                TimeSeconds = t,
                Atmosphere = land.ToAtmosphereState(t, spaceBlend01: spaceBlend),
                HudCaption = GetCanyonCaption(nt)
            };

            // Add Landscape Environment Meshes (Terrain + Lighted Runway) while still within planetary atmosphere
            if (spaceBlend < 0.96f)
            {
                frame.Meshes.Add(new MeshDrawCall("env_terrain", Mat4.Identity));
                frame.Meshes.Add(new MeshDrawCall("env_runway", Mat4.Identity));
            }

            // Emit Soft Sunlit Volumetric Cumulus Cloud Banks (fading out smoothly as fighter breaks into orbit!)
            if (spaceBlend < 0.92f)
            {
                float cAlpha = 0.34f * (1f - spaceBlend);
                foreach (var cp in cloudPuffs)
                {
                    Vec3 cpos = cp.BasePos + new Vec3(t * 4.5, 0, t * 2.0);
                    frame.Particles.Add(new VfxParticle(
                        cpos, Vec3.Zero, cp.Size, 0f,
                        cp.Shade, cp.Shade * 0.96f, cp.Shade * 0.92f,
                        cAlpha, CoreWhite: 0f, IsAlphaBlended: true));
                }
            }

            // Emit Articulated F-16 Piranha + Engine Exhaust + GAU-20 Muzzle Flashes!
            _rig.EmitIntoFrame(frame, pose, t, rng);

            // Update & Render Active Hound Missiles + Fiery Plumes + White Smoke Contrails!
            UpdateAndEmitMissiles(frame, activeMissiles, explosions, t, dt, isSpace: false);

            // Update & Render GAU-20 Supersonic Golden Tracer Bolts!
            UpdateAndEmitTracers(frame, tracers, t, dt);

            // Render Canyon Explosions & Expanding Shockwaves!
            EmitExplosions(frame, explosions, t, rng);

            // Render High-G Wingtip Condensation Vapor Trails & Runway Tire Puffs!
            EmitVaporTrail(frame, wingtipLeftTrail, t);
            EmitVaporTrail(frame, wingtipRightTrail, t);
            EmitSmokePuffs(frame, smokePuffs, t);

            // Dynamic Cinema Camera Choreography (tracks runway taxi -> low takeoff -> canyon chase -> missile salvo!)
            frame.Camera = ComputeCanyonCamera(nt, pose, fighterWorld, activeMissiles, land);

            _frames.Add(frame);

            // Continuous Lock-Step Jet -> Orbital Ion Drive Audio Telemetry!
            bool inAtmoAudio = nt < 18.2;
            double camDist = (frame.Camera.Eye - pose.Position).Length;
            float prox = (float)System.Math.Clamp(22.0 / System.Math.Max(10.0, camDist), 0.18, 1.0);
            _audioTelemetry.Add(new FilmAudioTelemetry(
                TimeSeconds: t,
                EngineThrottle: pose.Throttle01,
                EngineAcceleration01: inAtmoAudio ? pose.Afterburner01 : 0.72f,
                EnginePulseRateHz: inAtmoAudio ? 0f : 11.5f,
                EngineCameraProximity: prox,
                EngineStereoPan: 0f,
                SpinalMacCharge01: 0f,
                ActiveMissilesCount: activeMissiles.Count(m => !m.Detonated),
                IsAtmosphericJet: inAtmoAudio,
                Afterburner01: inAtmoAudio ? pose.Afterburner01 * (1f - (float)SmoothStep(17.5, 18.2, nt)) : 0f,
                EngineProfile: EngineSoundProfile.SmallSuperiorityXW));
        }
    }

    // =========================================================================
    // SCENARIO 2: DEEP SPACE COMBAT PATROL (AVENGER-STYLE PLASMA PARTICLES!)
    // =========================================================================

    private void SimulateSpacePatrol()
    {
        int totalFrames = Config.TotalFrames;
        double dt = 1.0 / System.Math.Max(1, Config.Fps);
        double dur = System.Math.Max(5.0, Config.DurationSeconds);
        double tScale = dur / 12.0;
        double T(double s) => s * tScale;

        var rng = new Random(Config.Seed ^ 0x5A2E16);
        var activeMissiles = new List<ActiveHoundMissile>();
        var tracers = new List<TracerBolt>();
        var explosions = new List<CanyonExplosion>();
        bool[] missileLaunched = new bool[4];
        double[] missileTimes = [T(5.8), T(6.3), T(6.8), T(7.3)];
        bool gauFired = false;
        bool evasiveFlybyFired = false;

        for (int f = 0; f < totalFrames; f++)
        {
            double t = f * dt;
            double nt = t / tScale;

            // Sweeping orbital dogfight trajectory
            double zPos = nt * 95.0;
            double xPos = 42.0 * System.Math.Sin(nt * 0.65);
            double yPos = 18.0 * System.Math.Sin(nt * 0.45);
            double yawDeg = 22.0 * System.Math.Cos(nt * 0.65);
            double pitchDeg = -10.0 * System.Math.Cos(nt * 0.45);
            double rollDeg = -46.0 * System.Math.Sin(nt * 0.65) + (nt > 8.5 ? (nt - 8.5) * 105.0 : 0.0);

            var pose = new PiranhaRigPose
            {
                Position = new Vec3(xPos, yPos, zPos),
                Velocity = new Vec3(27.0 * System.Math.Cos(nt * 0.65), 8.0 * System.Math.Cos(nt * 0.45), 95.0),
                YawDeg = yawDeg,
                PitchDeg = pitchDeg,
                RollDeg = rollDeg,
                CanopyOpen01 = 0.0,
                WingAttackFold01 = 1.0, // Full -30 deg attack configuration!
                GearDeploy01 = 0.0,
                GearDoorsOpen01 = 0.0,
                ExhaustMode = EngineExhaustMode.SpaceParticles, // Avenger-style plasma particles!
                Throttle01 = (float)(0.72 + 0.28 * SmoothStep(4.5, 9.5, nt)),
                Afterburner01 = 0f,
                Gau20Firing = (nt >= 2.8 && nt <= 4.3)
            };

            if (!gauFired && nt >= 2.8)
            {
                gauFired = true;
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.Gau20CannonBurst, 0.95f, 0f, 1.02f, 1.5 * tScale));
            }
            if (!evasiveFlybyFired && nt >= 8.5)
            {
                evasiveFlybyFired = true;
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.SonicFlybyWhoosh, 0.88f, 0.2f, 1.0f, 1.8 * tScale, EngineSoundProfile.SmallSuperiorityXW, Prefer3DStereoFlyby: true));
            }

            Mat4 fw = PiranhaFighterRig.BuildFighterWorldMatrix(pose);
            Vec3 fwd = fw.TransformDirection(Vec3.UnitZ).Normalized();
            if (pose.Gau20Firing)
            {
                foreach (double sx in new[] { -0.88, 0.88 })
                {
                    Vec3 muz = fw.TransformPoint(new Vec3(sx, 0.62, -1.48));
                    tracers.Add(new TracerBolt { Position = muz, Velocity = fwd * 520.0, BornTime = t, Life = 0.75 });
                }
            }

            for (int m = 0; m < 4; m++)
            {
                pose.MissileStillMounted[m] = !missileLaunched[m];
                if (!missileLaunched[m] && t >= missileTimes[m])
                {
                    missileLaunched[m] = true;
                    pose.MissileStillMounted[m] = false;
                    Mat4 st = PiranhaFighterRig.ComputeHoundStationWorldMatrix(pose, m);
                    Vec3 lp = st.TransformPoint(Vec3.Zero);
                    activeMissiles.Add(new ActiveHoundMissile
                    {
                        StationIndex = m,
                        LaunchTime = t,
                        Position = lp,
                        Forward = fwd,
                        Speed = 165.0,
                        Velocity = fwd * 165.0,
                        TargetPos = lp + fwd * 360.0 + new Vec3((m - 1.5) * 28.0, (m % 2 == 0 ? 18.0 : -14.0), 0),
                        DetonateTime = t + 1.5
                    });
                    _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.MissileLaunch, 0.95f, m % 2 == 0 ? -0.35f : 0.35f, 1.0f, 0.85));
                }
            }

            var frame = new FilmFrameState
            {
                FrameIndex = f,
                TimeSeconds = t,
                Atmosphere = null, // Deep Space Starfield & Nebula!
                HudCaption = nt < 2.8 ? "F-16 PIRANHA — DEEP SPACE INTERCEPT (ION PARTICLE DRIVE)"
                           : nt < 5.5 ? "DUAL GAU-20 6-BARREL ROTARY CANNONS ENGAGED"
                           : nt < 8.5 ? "4× HOUND AIR-TO-AIR MISSILE RIPPLE SALVO"
                           : "HIGH-G EVASIVE BREAK"
            };

            _rig.EmitIntoFrame(frame, pose, t, rng);
            UpdateAndEmitMissiles(frame, activeMissiles, explosions, t, dt, isSpace: true);
            UpdateAndEmitTracers(frame, tracers, t, dt);
            EmitExplosions(frame, explosions, t, rng);

            double orbitAng = -0.65 + nt * 0.24;
            Vec3 eye = pose.Position + new Vec3(System.Math.Sin(orbitAng) * 24.0, 7.5 + 3.5 * System.Math.Sin(nt * 0.5), System.Math.Cos(orbitAng) * 24.0);
            frame.Camera = new FilmCameraState(eye, pose.Position + fwd * 3.5, Vec3.UnitY, 46.0);
            _frames.Add(frame);

            _audioTelemetry.Add(new FilmAudioTelemetry(
                TimeSeconds: t,
                EngineThrottle: pose.Throttle01,
                EngineAcceleration01: 0.55f,
                EnginePulseRateHz: 11.0f,
                EngineCameraProximity: 0.78f,
                EngineStereoPan: 0f,
                SpinalMacCharge01: 0f,
                ActiveMissilesCount: activeMissiles.Count(m => !m.Detonated),
                IsAtmosphericJet: false,
                Afterburner01: 0f,
                EngineProfile: EngineSoundProfile.SmallSuperiorityXW));
        }
    }

    private void UpdateAndEmitMissiles(FilmFrameState frame, List<ActiveHoundMissile> missiles, List<CanyonExplosion> explosions, double t, double dt, bool isSpace)
    {
        foreach (var m in missiles)
        {
            if (m.Detonated) continue;
            if (t >= m.DetonateTime)
            {
                m.Detonated = true;
                explosions.Add(new CanyonExplosion { Center = m.Position, StartTime = t, Duration = 1.65, Scale = 26.0f });
                _audioEvents.Add(new FilmAudioEvent(t, FilmAudioEventKind.SecondaryExplosion, 1.0f, 0f, 0.85f, 1.3));
                continue;
            }

            // Accelerate missile smoothly & curve toward target!
            double age = t - m.LaunchTime;
            m.Speed = System.Math.Min(420.0, m.Speed + 280.0 * dt);
            Vec3 toTgt = (m.TargetPos - m.Position).Normalized();
            m.Forward = (m.Forward * (1.0 - 2.6 * dt) + toTgt * (2.6 * dt)).Normalized();
            m.Velocity = m.Forward * m.Speed;
            m.Position += m.Velocity * dt;
            m.Trail.Add(m.Position);
            if (m.Trail.Count > 26) m.Trail.RemoveAt(0);

            // Orient missile nose along m.Forward (Mat4.RotationX/Y take DEGREES!)
            double yawDeg = System.Math.Atan2(m.Forward.X, m.Forward.Z) * 180.0 / System.Math.PI;
            double pitchDeg = -System.Math.Asin(System.Math.Clamp(m.Forward.Y, -0.99, 0.99)) * 180.0 / System.Math.PI;
            Mat4 mMat = Mat4.Translation(m.Position) * Mat4.RotationY(yawDeg) * Mat4.RotationX(pitchDeg);
            frame.Meshes.Add(new MeshDrawCall("piranha_hound", mMat));

            // Blazing orange solid-rocket plume!
            Vec3 noz = m.Position - m.Forward * 1.75;
            frame.Beams.Add(new VfxBeam(noz, noz - m.Forward * 6.5, 0.36f, 0.04f, 1.00f, 0.56f, 0.14f, 0.96f, 0.92f));
            frame.Particles.Add(new VfxParticle(noz - m.Forward * 0.4, -m.Forward * 40.0, 0.95f, 0.04f, 1.00f, 0.72f, 0.25f, 0.95f, 0.95f));
            if (age < 0.35)
                frame.DynamicLights.Add(new VfxPointLight(noz, 1.0f, 0.62f, 0.18f, 18.0f, 32.0f));

            // Thick white rocket smoke contrail in atmosphere (or glowing spark trail in space!)
            for (int i = 0; i < m.Trail.Count; i++)
            {
                float frac = i / (float)System.Math.Max(1, m.Trail.Count);
                if (!isSpace)
                {
                    frame.Particles.Add(new VfxParticle(m.Trail[i], Vec3.Zero, 0.55f + (1f - frac) * 1.65f, 0f, 0.88f, 0.86f, 0.82f, frac * 0.44f, 0f, IsAlphaBlended: true));
                }
                else
                {
                    frame.Particles.Add(new VfxParticle(m.Trail[i], Vec3.Zero, 0.32f + (1f - frac) * 0.55f, 0f, 1.00f, 0.55f, 0.16f, frac * 0.55f, 0.6f));
                }
            }
        }
    }

    private static void UpdateAndEmitTracers(FilmFrameState frame, List<TracerBolt> tracers, double t, double dt)
    {
        for (int i = tracers.Count - 1; i >= 0; i--)
        {
            var tr = tracers[i];
            if (t - tr.BornTime > tr.Life) { tracers.RemoveAt(i); continue; }
            Vec3 prev = tr.Position;
            tr.Position += tr.Velocity * dt;
            Vec3 tail = tr.Position - tr.Velocity.Normalized() * 14.0;
            frame.Beams.Add(new VfxBeam(tail, tr.Position, 0.08f, 0.16f, 1.00f, 0.82f, 0.26f, 0.96f, 0.95f));
        }
    }

    private static void EmitExplosions(FilmFrameState frame, List<CanyonExplosion> explosions, double t, Random rng)
    {
        foreach (var ex in explosions)
        {
            double age = t - ex.StartTime;
            if (age < 0 || age > ex.Duration) continue;
            float u = (float)(age / ex.Duration);
            float inv = 1.0f - u;

            // Core blinding fireball + expanding shockwave ring + rising dark smoke plume!
            float fireSz = ex.Scale * (0.45f + u * 1.15f);
            frame.Particles.Add(new VfxParticle(ex.Center + new Vec3(0, u * ex.Scale * 0.4, 0), Vec3.Zero, fireSz, 0f, 1.00f, 0.56f * inv + 0.18f, 0.12f, inv * 0.95f, inv * 0.95f));
            frame.ShockRings.Add(new VfxShockRing(ex.Center, Vec3.UnitY, ex.Scale * (0.4f + u * 2.6f), ex.Scale * 0.16f * inv, 1.0f, 0.72f, 0.32f, inv * 0.85f));
            for (int k = 0; k < 6; k++)
            {
                double ang = k * 1.047 + ex.StartTime * 3.0;
                Vec3 off = new(System.Math.Cos(ang) * ex.Scale * u * 0.65, u * ex.Scale * (0.5 + 0.2 * (k % 3)), System.Math.Sin(ang) * ex.Scale * u * 0.65);
                frame.Particles.Add(new VfxParticle(ex.Center + off, Vec3.Zero, ex.Scale * (0.45f + u * 0.75f), 0f, 0.24f, 0.22f, 0.20f, inv * 0.58f, 0f, IsAlphaBlended: true));
            }
            if (u < 0.5f)
                frame.DynamicLights.Add(new VfxPointLight(ex.Center, 1.0f, 0.58f, 0.16f, 45.0f * (1f - u * 2f), ex.Scale * 6.0f));
        }
    }

    private static void EmitVaporTrail(FilmFrameState frame, List<(Vec3 Pos, double Born)> trail, double t)
    {
        for (int i = trail.Count - 1; i >= 0; i--)
        {
            double age = t - trail[i].Born;
            if (age > 0.65) { trail.RemoveAt(i); continue; }
            float alpha = (float)((1.0 - age / 0.65) * 0.34);
            frame.Particles.Add(new VfxParticle(trail[i].Pos, Vec3.Zero, (float)(0.26 + age * 0.85), 0f, 0.95f, 0.97f, 1.00f, alpha, 0f, IsAlphaBlended: true));
        }
    }

    private static void EmitSmokePuffs(FilmFrameState frame, List<(Vec3 Pos, Vec3 Vel, double Born, double Life, float Size, float Gray)> puffs, double t)
    {
        for (int i = puffs.Count - 1; i >= 0; i--)
        {
            var p = puffs[i];
            double age = t - p.Born;
            if (age > p.Life) { puffs.RemoveAt(i); continue; }
            float u = (float)(age / p.Life);
            frame.Particles.Add(new VfxParticle(p.Pos + p.Vel * age, Vec3.Zero, p.Size * (0.6f + u * 1.4f), 0f, p.Gray, p.Gray, p.Gray, (1f - u) * 0.48f, 0f, IsAlphaBlended: true));
        }
    }

    private static FilmCameraState ComputeCanyonCamera(double nt, PiranhaRigPose pose, Mat4 fighterWorld, List<ActiveHoundMissile> missiles, LandscapeConfig land)
    {
        Vec3 pos = pose.Position;
        Vec3 fwd = fighterWorld.TransformDirection(Vec3.UnitZ).Normalized();
        Vec3 eye, target;
        Vec3 up = Vec3.UnitY;
        double fov = 48.0;

        if (nt < 3.4)
        {
            // Low heroic tarmac shot watching wide-open transparent canopy seal shut & heat-shimmer taxi!
            double u = SmoothStep(0.0, 3.4, nt);
            eye = pos + new Vec3(14.0 - 3.2 * u, 2.5 + 1.3 * u, 13.0 - 11.0 * u);
            target = pos + new Vec3(0, 0.5, -1.5);
            fov = 44.0;
        }
        else if (nt < 6.1)
        {
            // Dramatic rear-3/4 runway chase watching full afterburner ignite & liftoff!
            double u = SmoothStep(3.4, 6.1, nt);
            eye = pos + new Vec3(-12.5 + 4.5 * u, 3.2 + 2.0 * u, -17.5 - 3.5 * u);
            target = pos + new Vec3(0, 0.5, 4.0);
            fov = 52.0;
        }
        else if (nt < 9.2)
        {
            // Hero front-3/4 beauty shot clearly watching:
            //   1) Landing gear retract & bay doors snap shut (6.1..7.4s),
            //   2) THEN both forward-swept wings rotate dramatically DOWN to -30 deg attack mode (7.5..8.9s)!
            double u = SmoothStep(6.1, 9.2, nt);
            eye = pos + new Vec3(17.5 - 6.5 * u, 3.2 - 3.8 * u, 16.5 - 10.5 * u);
            target = pos + new Vec3(0, 0.1, -2.5);
            fov = 45.0;
        }
        else if (nt < 13.2)
        {
            // TOP GUN: MAVERICK low canyon chase with banking horizon & GAU-20 strafe!
            double sway = System.Math.Sin((nt - 9.2) * 1.15) * 9.0;
            eye = pos - fwd * 21.5 + new Vec3(sway, 5.6, 0);
            target = pos + fwd * 18.0;
            // Subtle dynamic chase-camera bank (28% of fighter bank) for visceral Top Gun G-force feel!
            double camRollRad = System.Math.Clamp(pose.RollDeg, -85.0, 85.0) * 0.28 * System.Math.PI / 180.0;
            up = new Vec3(-System.Math.Sin(camRollRad), System.Math.Cos(camRollRad), 0).Normalized();
            fov = 56.0;
        }
        else if (nt < 15.6)
        {
            // Forward-quarter canyon weapon-salvo angle watching all 4 Hound missiles fire while banking!
            double u = SmoothStep(13.2, 15.6, nt);
            eye = pos + new Vec3(-13.5 + 16.0 * u, 5.0 + 2.5 * u, -18.5 + 2.5 * u);
            target = pos + fwd * 34.0;
            double camRollRad = System.Math.Clamp(pose.RollDeg, -85.0, 85.0) * 0.20 * System.Math.PI / 180.0;
            up = new Vec3(-System.Math.Sin(camRollRad), System.Math.Cos(camRollRad), 0).Normalized();
            fov = 52.0;
        }
        else
        {
            // GRAND FINALE: Steep skyward climb looking UP past the Piranha into the darkening stratosphere & deep-space starfield!
            double u = SmoothStep(15.6, 20.0, nt);
            eye = pos - fwd * (22.0 + 3.5 * u) + new Vec3(13.5 - 5.0 * u, -8.5 + 3.5 * u, -7.0);
            target = pos + fwd * 7.5;
            fov = 50.0 - 4.0 * u;
        }

        // Clamp camera safely above ground/terrain while inside atmosphere!
        if (nt < 17.5)
        {
            double floorY = System.Math.Max(0.95, land.EvaluateTerrainHeight(eye.X, eye.Z) + 4.5);
            if (eye.Y < floorY) eye = new Vec3(eye.X, floorY, eye.Z);
        }

        return new FilmCameraState(eye, target, up, fov, ExposureBoost: 1.0f);
    }

    private static string GetCanyonCaption(double nt) => nt switch
    {
        < 1.7 => "REDSTONE CANYON AIRBASE — CANOPY SEAL & TURBINE SPOOL-UP",
        < 4.0 => "RUNWAY TAXI — ATMOSPHERIC JET HEAT SHIMMER",
        < 5.8 => "FULL AFTERBURNER TAKEOFF — MACH SHOCK DIAMONDS",
        < 7.4 => "LANDING GEAR RETRACTION & BAY DOORS SEALED",
        < 9.1 => "ATTACK CONFIGURATION — FORWARD-SWEPT WINGS FOLDING -30°",
        < 13.2 => "REDSTONE CANYON RUN — HIGH-G BANKING & DUAL GAU-20 STRAFE",
        < 15.6 => "HOUND AIR-TO-AIR MISSILE SALVO (4× RIPPLE LAUNCH)",
        < 18.2 => "VERTICAL AFTERBURNER CLIMB — BREAKING ATMOSPHERE",
        _ => "ORBITAL INSERTION — ION PARTICLE DRIVE ENGAGED"
    };

    private static double SmoothStep(double e0, double e1, double x)
    {
        double t = System.Math.Clamp((x - e0) / System.Math.Max(1e-6, e1 - e0), 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }
}
