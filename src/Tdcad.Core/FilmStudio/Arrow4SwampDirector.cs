using Tdcad.Core.Math;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Procedural Cinematic Film Studio Director for the modernized tracked <b>Arrow IV Assault Vehicle</b>:
/// <b>"Blackwater Fen — Low-Light Swamp Artillery Strike"</b>.
/// <para>
/// Showcases the new Ground-Mode Swamp &amp; Procedural Foliage Film Studio features:
/// <list type="number">
///   <item>Low-light foggy swamp with headlights &amp; taillights illuminating volumetric ground fog that physically parts and swirls around the moving tank</item>
///   <item>Wet muddy ground &amp; reflective puddles with 112 crawling 3D track links, 16 spinning roadwheels/sprockets, mud splashing, flying 3D mud clods, and track rut decals</item>
///   <item>Procedural multi-segment (5-segment) grass/reed blades bending &amp; rebounding + multi-branch bushes with independent branches &amp; leaf clusters deflecting in breeze and vehicle wake</item>
///   <item>Full stop &amp; steep hydraulic elevation of the 8-tube muddy-camo rocket launcher (<c>6 -&gt; 42 deg</c>)</item>
///   <item>Single-tube front &amp; rear armored blast doors opening (<c>-168 / +142 deg</c>) + colossal rear backblast &amp; Arrow IV rocket launch</item>
///   <item>Aerial chase camera showcasing X-cruciform tail-stabilizer &amp; forward-canard fin deployment in flight</item>
///   <item>Long-range terminal dive slamming into a fortified enemy command building miles away and blowing all 36 structural chunks apart spectacularly!</item>
/// </list>
/// </para>
/// </summary>
public sealed class Arrow4SwampDirector : IFilmDirector
{
    public static readonly FilmScenarioInfo ScenarioMetadata = new(
        "arrow4_swamp_strike",
        "Arrow IV — Foggy Swamp Traversal, Rocket Launch & Demolition",
        "Low-light foggy swamp showcase: volumetric fog displacement, splashing mud, articulated multi-segment grass & multi-branch bushes, launcher elevation, single-tube door open & launch, in-flight fin deployment, and spectacular long-range building demolition!",
        27.0);

    public FilmScenarioInfo Info => ScenarioMetadata;
    public FilmProjectConfig Config { get; }
    public FilmAssetLibrary Assets { get; }
    public IReadOnlyList<FilmFrameState> Frames => _frames;
    public IReadOnlyList<FilmAudioEvent> AudioEvents => _audioEvents;
    public IReadOnlyList<FilmAudioTelemetry> AudioTelemetry => _audioTelemetry;

    public SwampEnvironmentConfig EnvironmentConfig { get; }
    public SwampDynamicSimulation SwampSimulation { get; }

    private readonly List<FilmFrameState> _frames = [];
    private readonly List<FilmAudioEvent> _audioEvents = [];
    private readonly List<FilmAudioTelemetry> _audioTelemetry = [];

    private sealed class SimParticle
    {
        public Vec3 Position;
        public Vec3 Velocity;
        public double Age;
        public double Lifetime;
        public float StartSize;
        public float EndSize;
        public float R, G, B, Alpha;
        public float CoreWhite;
        public bool IsAlphaBlended;
        public double Gravity;
        public double Drag;
        public float StretchFactor;
    }

    private sealed class SimMudClod
    {
        public Vec3 Position;
        public Vec3 Velocity;
        public Vec3 RotationDeg;
        public Vec3 AngularVelDeg;
        public double Age;
        public double Lifetime;
        public double Scale;
    }

    private sealed class SimShockRing
    {
        public Vec3 Center;
        public Vec3 Axis;
        public double Age;
        public double Lifetime;
        public float StartRadius;
        public float EndRadius;
        public float Thickness;
        public float R, G, B;
    }

    public Arrow4SwampDirector(FilmProjectConfig config, FilmAssetLibrary? cachedAssets = null)
    {
        Config = config;
        string arrow4Dir = string.IsNullOrWhiteSpace(config.ModelBaseDirectory)
            ? FilmStudioRegistry.ResolveDefaultArrow4ModelDirectory()
            : config.ModelBaseDirectory;

        Assets = cachedAssets ?? new FilmAssetLibrary(arrow4Dir);
        EnvironmentConfig = SwampEnvironmentConfig.CreateBlackwaterSwamp(config.Seed);

        string texDir = Path.Combine(arrow4Dir, "textures");
        var anchors = SwampEnvironmentBuilder.BuildIntoLibrary(Assets, EnvironmentConfig, texDir);
        var rig = new Arrow4VehicleRig(arrow4Dir, Assets);

        SwampSimulation = new SwampDynamicSimulation(EnvironmentConfig);
        Simulate(rig, anchors);
    }

    private void Simulate(Arrow4VehicleRig rig, SwampEnvironmentBuilder.SwampSceneAnchors anchors)
    {
        int totalFrames = Config.TotalFrames;
        double dt = 1.0 / System.Math.Max(1, Config.Fps);
        double duration = Config.DurationSeconds;
        var rng = new Random(Config.Seed ^ 0x4A9C21);

        // Key timeline beats (scaled proportionally if user sets custom duration, exact at 27.0 s!)
        double scaleT = duration / 27.0;
        double tStop         = 8.60 * scaleT;
        double tElevStart    = 8.95 * scaleT;
        double tElevEnd      = 11.20 * scaleT;
        double tDoorStart    = 11.60 * scaleT;
        double tDoorEnd      = 12.60 * scaleT;
        double tLaunch       = 12.95 * scaleT;
        double tClearTube    = tLaunch + 0.58 * scaleT;
        double tChaseStart   = 14.80 * scaleT;
        double tFinStart     = 15.65 * scaleT;
        double tFinEnd       = 16.85 * scaleT;
        double tTargetCamCut = 20.80 * scaleT;
        double tImpact       = 22.30 * scaleT;
        double tSecBlast1    = 22.88 * scaleT;
        double tSecBlast2    = 23.48 * scaleT;

        const int firingTubeIdx = 0; // Upper-Leftmost tube (X = +1.6875, crisp hero framing!)

        var pose = new Arrow4RigPose
        {
            Position = new Vec3(0.0, 0.0, -8.0),
            YawDeg = 0.0,
            Headlights01 = 1.0f,
            Taillights01 = 1.0f
        };

        var particles  = new List<SimParticle>(1024);
        var mudClods   = new List<SimMudClod>(128);
        var shockRings = new List<SimShockRing>(16);
        var trackRuts  = new List<VfxDecal>(128);

        double lastRutZ = -100.0;
        double prevZ = pose.Position.Z;
        double trackScroll = 0.0;

        bool launched = false;
        bool impacted = false;
        bool secBlast1Fired = false;
        bool secBlast2Fired = false;
        Vec3 launchOrigin = Vec3.Zero;
        Vec3 launchDir = Vec3.UnitZ;
        Vec3 launchRearPort = Vec3.Zero;

        Vec3 impactPoint = new(
            EnvironmentConfig.TargetBuildingX,
            EnvironmentConfig.TargetPlateauY + 12.5,
            EnvironmentConfig.TargetBuildingZ - 9.2);

        // Schedule discrete lock-step stereo cinema audio events!
        _audioEvents.Add(new FilmAudioEvent(tElevStart, FilmAudioEventKind.LauncherHydraulicElevate, 0.85f, 0.05f, 1.0f, tElevEnd - tElevStart));
        _audioEvents.Add(new FilmAudioEvent(tDoorStart, FilmAudioEventKind.BlastDoorOpenClank, 0.90f, -0.15f, 1.0f, tDoorEnd - tDoorStart));
        _audioEvents.Add(new FilmAudioEvent(tLaunch, FilmAudioEventKind.Arrow4RocketLaunch, 1.15f, 0.0f, 1.0f, 3.20));
        _audioEvents.Add(new FilmAudioEvent(tFinStart, FilmAudioEventKind.MissileFinDeploySnap, 0.92f, 0.12f, 1.0f, 0.85));
        _audioEvents.Add(new FilmAudioEvent(tTargetCamCut + 0.10, FilmAudioEventKind.MissileTerminalDive, 0.95f, -0.10f, 1.0f, tImpact - tTargetCamCut - 0.05));
        _audioEvents.Add(new FilmAudioEvent(tImpact, FilmAudioEventKind.BuildingDemolitionBlast, 1.25f, 0.0f, 1.0f, 4.40));
        _audioEvents.Add(new FilmAudioEvent(tSecBlast1, FilmAudioEventKind.SecondaryExplosion, 0.95f, -0.28f, 0.88f, 1.85));
        _audioEvents.Add(new FilmAudioEvent(tSecBlast2, FilmAudioEventKind.SecondaryExplosion, 0.88f,  0.30f, 0.96f, 1.75));

        Arrow4FlightMissileState? flightMissile = null;

        for (int f = 0; f < totalFrames; f++)
        {
            double t = f * dt;

            // =================================================================
            // 1. ARROW IV TANK KINEMATICS: SWAMP TRAVERSAL -> STOP -> ELEVATE -> DOOR -> FIRE
            // =================================================================
            double tankSpeed = 0.0;
            if (t < tStop)
            {
                // Smooth heavy-armor acceleration through muddy bog, cruising ~4.0 m/s, then braking heavily to stop at Z = +22 m!
                double u = t / tStop;
                double zPos = -8.0 + 30.0 * SmoothStep(0.0, 1.0, u);
                tankSpeed = (zPos - prevZ) / dt;
                prevZ = zPos;
                trackScroll += System.Math.Max(0.0, tankSpeed * dt);

                double mudY = EnvironmentConfig.EvaluateTerrainHeight(0.0, zPos);
                // Keep track grousers planted right at the wet mud/water surface
                double groundY = System.Math.Max(EnvironmentConfig.WaterLevelY - 0.04, mudY);
                pose.Position = new Vec3(0.0, groundY, zPos);
                pose.TrackScrollMeters = trackScroll;

                // Realistic heavy armored suspension pitching over mud undulations + nose-dive during final braking!
                double brakeZone = SmoothStep(tStop - 1.4, tStop - 0.15, t) * (1.0 - SmoothStep(tStop - 0.15, tStop + 0.25, t));
                pose.SuspensionPitchDeg = System.Math.Sin(zPos * 0.42) * 1.15 + brakeZone * 2.6;
                pose.SuspensionRollDeg  = System.Math.Sin(zPos * 0.31 + 0.8) * 1.45;
                pose.SuspensionHeaveY   = System.Math.Sin(zPos * 0.65) * 0.045;
                pose.Taillights01       = 1.0f + (float)brakeZone * 0.65f;
            }
            else
            {
                // Heavy suspension settle oscillation right after halting
                double settleT = t - tStop;
                double settle = System.Math.Exp(-settleT * 3.8) * System.Math.Sin(settleT * 7.5);
                pose.SuspensionPitchDeg = settle * 1.4;
                pose.SuspensionRollDeg  = settle * 0.45;
                pose.SuspensionHeaveY   = settle * 0.025;
                pose.Taillights01       = 1.05f;
            }

            // Independent scanning side small-laser turrets sweeping alertly through the foggy swamp!
            pose.LeftSideLaserYawDeg  =  26.0 + System.Math.Sin(t * 0.95) * 34.0;
            pose.RightSideLaserYawDeg = -26.0 + System.Math.Cos(t * 0.82 + 0.7) * 34.0;

            // Steep hydraulic launcher elevation (6.0 deg -> 42.0 deg)!
            double elev01 = SmoothStep(tElevStart, tElevEnd, t);
            pose.LauncherElevationDeg = 6.0 + 36.0 * elev01;

            // Single-tube front & rear armored blast doors swing open!
            pose.TubeDoorOpen01[firingTubeIdx] = SmoothStep(tDoorStart, tDoorEnd, t);

            // Launch recoil rock on tank chassis right at rocket ignition!
            if (t >= tLaunch && t < tLaunch + 1.2)
            {
                double rt = t - tLaunch;
                pose.SuspensionPitchDeg -= System.Math.Exp(-rt * 5.0) * System.Math.Sin(rt * 14.0) * 1.65;
            }

            Vec3 tankForward = new(System.Math.Sin(pose.YawDeg * System.Math.PI / 180.0), 0.0, System.Math.Cos(pose.YawDeg * System.Math.PI / 180.0));
            Vec3 tankVel = tankForward * tankSpeed;

            // =================================================================
            // 2. TRACK MUD SPLASHING, FLYING 3D MUD CLODS & WET TRACK RUT DECALS!
            // =================================================================
            var (trL, trR, tfL, tfR) = Arrow4VehicleRig.GetTrackGroundPoints(pose);
            if (tankSpeed > 0.35 && t < tStop)
            {
                // Stamp permanent wet grouser track rut decals behind both left & right tracks
                if (pose.Position.Z - lastRutZ > 1.35)
                {
                    lastRutZ = pose.Position.Z;
                    foreach (Vec3 tp in new[] { trL, trR })
                    {
                        trackRuts.Add(new VfxDecal(
                            anchors.MudRutDecalTexturePath,
                            Center: new Vec3(tp.X, pose.Position.Y + 0.04, tp.Z),
                            Normal: Vec3.UnitY,
                            Right: Vec3.UnitX,
                            Up: Vec3.UnitZ,
                            Width: 1.35f,
                            Height: 1.95f,
                            Opacity: 0.78f,
                            HeatGlow01: 0f));
                    }
                    if (trackRuts.Count > 90) trackRuts.RemoveRange(0, 2);
                }

                // Continuous wet mud water spray + dark bog mist thrown from both front & rear track runs!
                foreach (Vec3 sp in new[] { tfL, tfR, trL, trR })
                {
                    double sideSign = sp.X >= pose.Position.X ? 1.0 : -1.0;
                    for (int k = 0; k < 2; k++)
                    {
                        bool isWaterSplash = (k == 0);
                        particles.Add(new SimParticle
                        {
                            Position = sp + new Vec3((rng.NextDouble() - 0.5) * 0.7, 0.14, (rng.NextDouble() - 0.5) * 0.8),
                            Velocity = new Vec3(
                                sideSign * (1.2 + rng.NextDouble() * 2.6),
                                1.6 + rng.NextDouble() * 2.6 * (tankSpeed / 3.8),
                                -tankSpeed * 0.45 + (rng.NextDouble() - 0.5) * 1.4),
                            Lifetime = 0.55 + rng.NextDouble() * 0.45,
                            StartSize = isWaterSplash ? 0.32f : 0.42f,
                            EndSize = isWaterSplash ? 1.05f : 1.30f,
                            R = isWaterSplash ? 0.36f : 0.24f,
                            G = isWaterSplash ? 0.38f : 0.19f,
                            B = isWaterSplash ? 0.30f : 0.12f,
                            Alpha = isWaterSplash ? 0.42f : 0.50f,
                            CoreWhite = 0.05f,
                            IsAlphaBlended = true,
                            Gravity = 9.5,
                            Drag = 0.8,
                            StretchFactor = 0.18f
                        });
                    }

                    // Flying 3D wet mud clods flung upward from the rear sprockets & front grousers!
                    if (rng.NextDouble() < 0.42)
                    {
                        mudClods.Add(new SimMudClod
                        {
                            Position = sp + new Vec3((rng.NextDouble() - 0.5) * 0.5, 0.22, (rng.NextDouble() - 0.5) * 0.5),
                            Velocity = new Vec3(
                                sideSign * (1.4 + rng.NextDouble() * 2.8),
                                2.4 + rng.NextDouble() * 3.1,
                                -tankSpeed * 0.55 + (rng.NextDouble() - 0.5) * 2.2),
                            RotationDeg = new Vec3(rng.NextDouble() * 360, rng.NextDouble() * 360, rng.NextDouble() * 360),
                            AngularVelDeg = new Vec3((rng.NextDouble() - 0.5) * 420, (rng.NextDouble() - 0.5) * 420, (rng.NextDouble() - 0.5) * 420),
                            Lifetime = 0.95 + rng.NextDouble() * 0.55,
                            Scale = 0.55 + rng.NextDouble() * 0.85
                        });
                    }
                }
            }

            // =================================================================
            // 3. ARROW IV MISSILE LAUNCH, IN-FLIGHT FIN DEPLOYMENT & TERMINAL IMPACT!
            // =================================================================
            Vec3? launchBlastPos = null;
            double launchBlastStrength = 0.0;
            float launchFlash01 = 0f;

            if (!launched && t >= tLaunch)
            {
                launched = true;
                pose.TubeHasMissile[firingTubeIdx] = false;
                var geom = Arrow4VehicleRig.GetTubeLaunchGeometry(pose, firingTubeIdx);
                launchOrigin   = geom.MissileCenter;
                launchDir      = geom.ForwardDir;
                launchRearPort = geom.RearExhaust;

                flightMissile = new Arrow4FlightMissileState
                {
                    Position = launchOrigin,
                    Forward = launchDir,
                    FinDeploy01 = 0.0,
                    BurnThrottle01 = 1.45f
                };

                // Initial ignition shockwave ring at both rear exhaust & front muzzle!
                shockRings.Add(new SimShockRing
                {
                    Center = launchRearPort,
                    Axis = launchDir,
                    Lifetime = 0.72,
                    StartRadius = 0.55f,
                    EndRadius = 11.5f,
                    Thickness = 0.45f,
                    R = 1.00f, G = 0.62f, B = 0.18f
                });
            }

            if (launched && !impacted && flightMissile is not null)
            {
                double tSinceLaunch = t - tLaunch;
                if (t < tImpact)
                {
                    // Evaluate smooth 2.65 km artillery arc from launch tube straight into enemy command HQ!
                    var (mPos, mFwd) = EvaluateMissileArc(
                        t, tLaunch, tClearTube, tImpact,
                        launchOrigin, launchDir, impactPoint);

                    flightMissile.Position = mPos;
                    flightMissile.Forward  = mFwd;
                    flightMissile.RollDeg  = tSinceLaunch * 18.0; // Slow stabilizing roll so all 4 cruciform fins gleam!
                    flightMissile.FinDeploy01 = SmoothStep(tFinStart, tFinEnd, t);
                    flightMissile.BurnThrottle01 = t < tLaunch + 2.5 ? 1.45f : 1.05f;

                    // Massive fiery rear backblast erupting out of Tube #0's open rear door during launch exit!
                    if (tSinceLaunch < 1.35)
                    {
                        double bbFade = 1.0 - (tSinceLaunch / 1.35);
                        launchBlastPos = launchRearPort;
                        launchBlastStrength = bbFade * 1.45;
                        launchFlash01 = (float)System.Math.Pow(bbFade, 0.75);

                        for (int k = 0; k < 6; k++)
                        {
                            bool fire = k < 3;
                            particles.Add(new SimParticle
                            {
                                Position = launchRearPort - launchDir * (rng.NextDouble() * 1.4),
                                Velocity = -launchDir * (14.0 + rng.NextDouble() * 20.0)
                                         + new Vec3((rng.NextDouble() - 0.5) * 6.5, (rng.NextDouble() - 0.5) * 4.5, (rng.NextDouble() - 0.5) * 6.5),
                                Lifetime = fire ? (0.35 + rng.NextDouble() * 0.25) : (1.8 + rng.NextDouble() * 1.2),
                                StartSize = fire ? 1.15f : 1.55f,
                                EndSize = fire ? 3.20f : 6.80f,
                                R = fire ? 1.00f : 0.76f,
                                G = fire ? 0.58f : 0.72f,
                                B = fire ? 0.14f : 0.66f,
                                Alpha = fire ? (float)(0.92 * bbFade) : (float)(0.42 * bbFade),
                                CoreWhite = fire ? 0.85f : 0.12f,
                                IsAlphaBlended = !fire,
                                Gravity = fire ? -1.5 : -2.2,
                                Drag = 1.4
                            });
                        }
                    }

                    // Continuous thick luminous solid-rocket smoke & fiery ember trail behind the flying missile!
                    Vec3 nozzlePos = mPos - mFwd * 3.45;
                    int trailCount = (t >= tChaseStart && t < tTargetCamCut) ? 4 : 3;
                    for (int k = 0; k < trailCount; k++)
                    {
                        bool flame = k == 0;
                        particles.Add(new SimParticle
                        {
                            Position = nozzlePos - mFwd * (k * 0.65),
                            Velocity = -mFwd * (12.0 + rng.NextDouble() * 14.0)
                                     + new Vec3((rng.NextDouble() - 0.5) * 2.4, (rng.NextDouble() - 0.5) * 2.4, (rng.NextDouble() - 0.5) * 2.4),
                            Lifetime = flame ? 0.16 : 2.1,
                            StartSize = flame ? 0.75f : 1.15f,
                            EndSize = flame ? 1.45f : 7.2f,
                            R = flame ? 1.00f : 0.82f,
                            G = flame ? 0.68f : 0.80f,
                            B = flame ? 0.22f : 0.76f,
                            Alpha = flame ? 0.90f : 0.44f,
                            CoreWhite = flame ? 0.88f : 0.18f,
                            IsAlphaBlended = !flame,
                            Gravity = -0.8,
                            Drag = 1.1
                        });
                    }
                }
                else
                {
                    // =========================================================
                    // DIRECT IMPACT & SPECTACULAR BUILDING DEMOLITION!
                    // =========================================================
                    impacted = true;
                    flightMissile = null;
                    SwampSimulation.DetonateTargetBuilding(impactPoint, Config.Seed);
                    SpawnSpectacularBuildingExplosion(impactPoint, particles, shockRings, rng, intensity: 1.0f);
                }
            }

            // Chained secondary ammunition & fuel cook-off blasts inside the shattered HQ!
            if (impacted && !secBlast1Fired && t >= tSecBlast1)
            {
                secBlast1Fired = true;
                SpawnSpectacularBuildingExplosion(impactPoint + new Vec3(-7.5, -2.5, 5.0), particles, shockRings, rng, intensity: 0.68f);
            }
            if (impacted && !secBlast2Fired && t >= tSecBlast2)
            {
                secBlast2Fired = true;
                SpawnSpectacularBuildingExplosion(impactPoint + new Vec3(6.5, -1.5, 8.0), particles, shockRings, rng, intensity: 0.62f);
            }

            // Continuous roaring post-detonation rising mushroom smoke column & burning embers!
            if (impacted)
            {
                double postT = t - tImpact;
                float fireFade = (float)System.Math.Clamp(1.0 - postT / 5.2, 0.25, 1.0);
                for (int k = 0; k < 4; k++)
                {
                    bool flame = k < 2;
                    particles.Add(new SimParticle
                    {
                        Position = impactPoint + new Vec3((rng.NextDouble() - 0.5) * 18.0, -3.5 + rng.NextDouble() * 9.0, (rng.NextDouble() - 0.5) * 16.0),
                        Velocity = new Vec3((rng.NextDouble() - 0.5) * 7.5, 14.0 + rng.NextDouble() * 18.0, (rng.NextDouble() - 0.5) * 7.5),
                        Lifetime = flame ? 1.15 : 4.2,
                        StartSize = flame ? 11.5f : 14.0f,
                        EndSize = flame ? 24.0f : 38.0f,
                        R = flame ? 1.00f : 0.14f,
                        G = flame ? 0.34f : 0.12f,
                        B = flame ? 0.05f : 0.11f,
                        Alpha = flame ? (0.52f * fireFade) : 0.68f,
                        CoreWhite = flame ? 0.24f : 0.01f,
                        IsAlphaBlended = !flame,
                        Gravity = -3.8,
                        Drag = 0.45
                    });
                }
            }

            // =================================================================
            // 4. STEP SWAMP SIMULATION (GRASS, BUSHES, DISPLACED FOG, CHUNKS) & VFX
            // =================================================================
            SwampSimulation.Step(dt, t, pose.Position, tankVel, tankForward, launchBlastPos, launchBlastStrength);
            StepParticles(particles, dt);
            StepMudClods(mudClods, dt, pose.Position.Y);
            StepShockRings(shockRings, dt);

            // =================================================================
            // 5. CAMERA CHOREOGRAPHY ACROSS ALL 6 CINEMATIC ACTS!
            // =================================================================
            var cam = ComputeCamera(
                t, dt,
                tStop, tElevStart, tDoorStart, tLaunch, tChaseStart, tFinStart, tTargetCamCut, tImpact,
                pose, flightMissile, impactPoint, rng);

            // Reduce atmospheric fog density slightly during high-altitude aerial chase so the distant compound & marshland shine!
            float fogMult = (t >= tChaseStart && t < tTargetCamCut) ? 0.14f
                          : (t >= tTargetCamCut) ? 0.28f
                          : 1.0f;

            var frame = new FilmFrameState
            {
                TimeSeconds = t,
                FrameIndex = f,
                Camera = cam,
                Atmosphere = EnvironmentConfig.ToAtmosphereState(t, fogMult),
                HudCaption = GetHudCaption(t, tStop, tElevStart, tDoorStart, tLaunch, tFinStart, tTargetCamCut, tImpact)
            };

            // Static world meshes (swamp terrain, reflective puddles, cypress trees, distant compound)
            frame.Meshes.Add(new MeshDrawCall(SwampEnvironmentBuilder.TerrainAssetId, Mat4.Identity));
            frame.Meshes.Add(new MeshDrawCall(SwampEnvironmentBuilder.WaterAssetId,   Mat4.Identity));
            if (t < tTargetCamCut)
                frame.Meshes.Add(new MeshDrawCall(SwampEnvironmentBuilder.TreesAssetId, Mat4.Identity));
            if (t >= tChaseStart)
                frame.Meshes.Add(new MeshDrawCall(SwampEnvironmentBuilder.TargetCompoundAssetId, Mat4.Identity));

            // Dynamic Arrow IV Tank (visible through launch & early ascent!)
            bool nearSwamp = t < tTargetCamCut;
            if (nearSwamp)
            {
                rig.EmitTankToFrame(frame, pose);
                foreach (var rut in trackRuts) frame.Decals.Add(rut);

                // Flying 3D wet mud clods!
                foreach (var cl in mudClods)
                {
                    Mat4 cm = Mat4.Translation(cl.Position) * Mat4.FromEulerDeg(cl.RotationDeg) * Mat4.Scale(new Vec3(cl.Scale, cl.Scale, cl.Scale));
                    frame.Meshes.Add(new MeshDrawCall(SwampEnvironmentBuilder.MudClodAssetId, cm));
                }

                // Massive fiery rear backblast jet beam during ignition!
                if (launched && (t - tLaunch) < 1.15)
                {
                    float bb = (float)(1.0 - (t - tLaunch) / 1.15);
                    frame.Beams.Add(new VfxBeam(
                        launchRearPort, launchRearPort - launchDir * (14.5 * bb + 2.0),
                        RadiusStart: 0.42f, RadiusEnd: 2.35f * bb + 0.35f,
                        R: 1.00f, G: 0.56f, B: 0.14f, Alpha: 0.92f * bb, CoreWhite: 0.88f));
                }
            }

            // Dynamic In-Flight Arrow IV Missile (with unfolding X-cruciform fins!)
            Vec3 missileNozzlePos = Vec3.Zero;
            if (flightMissile is not null)
            {
                var (_, noz) = rig.EmitFlightMissileToFrame(frame, flightMissile);
                missileNozzlePos = noz;
            }

            // Articulated Multi-Segment Grass, Multi-Branch Bushes, Displaced Volumetric Fog & Target Building Chunks!
            SwampSimulation.EmitToFrame(
                frame, t,
                pose.Position, tankForward,
                pose.Headlights01, pose.Taillights01,
                launchBlastPos, launchFlash01,
                emitSwampFoliageAndFog: t < tChaseStart,
                emitTargetBuilding: t >= tChaseStart);

            // Active VFX particles & shockwave rings
            foreach (var p in particles)
            {
                float u = (float)System.Math.Clamp(p.Age / p.Lifetime, 0.0, 1.0);
                float sz = p.StartSize + (p.EndSize - p.StartSize) * u;
                float al = p.Alpha * (1.0f - u * u);
                if (al <= 0.008f) continue;
                frame.Particles.Add(new VfxParticle(p.Position, p.Velocity, sz, p.StretchFactor, p.R, p.G, p.B, al, p.CoreWhite, p.IsAlphaBlended));
            }
            foreach (var sr in shockRings)
            {
                float u = (float)System.Math.Clamp(sr.Age / sr.Lifetime, 0.0, 1.0);
                float rad = sr.StartRadius + (sr.EndRadius - sr.StartRadius) * (1f - MathF.Pow(1f - u, 2.2f));
                float al = (1f - u) * 0.92f;
                frame.ShockRings.Add(new VfxShockRing(sr.Center, sr.Axis, rad, sr.Thickness * (1f + u * 2.2f), sr.R, sr.G, sr.B, al));
            }

            // =================================================================
            // 6. DYNAMIC POINT LIGHTS (VOLUMETRICALLY SCATTERED THROUGH THE FOG!)
            // =================================================================
            if (t < tChaseStart)
            {
                var (hlL, hlR, tlL, tlR, fwd) = Arrow4VehicleRig.GetLightWorldPositions(pose);
                Vec3 headPool = (hlL + hlR) * 0.5 + fwd * 8.5 + new Vec3(0, 0.6, 0);
                Vec3 tailPool = (tlL + tlR) * 0.5 - fwd * 3.8 + new Vec3(0, 0.5, 0);

                // Warm golden headlight pool illuminating muddy ground, reeds, bushes & swamp fog!
                frame.DynamicLights.Add(new VfxPointLight(headPool, 1.00f, 0.86f, 0.52f, 14.5f * pose.Headlights01, 28.0f));
                // Deep crimson taillight pool illuminating swirling wake fog & wet mud ruts!
                frame.DynamicLights.Add(new VfxPointLight(tailPool, 1.00f, 0.14f, 0.08f, 11.0f * pose.Taillights01, 18.0f));

                if (launchFlash01 > 0.02f && launchBlastPos is Vec3 lb)
                    frame.DynamicLights.Add(new VfxPointLight(lb, 1.00f, 0.50f, 0.12f, 24.0f * launchFlash01, 34.0f));
                if (flightMissile is not null)
                    frame.DynamicLights.Add(new VfxPointLight(missileNozzlePos, 1.00f, 0.62f, 0.18f, 22.0f, 34.0f));
            }
            else if (t < tTargetCamCut)
            {
                // Aerial missile chase: crisp orange rocket plume lighting the deploying metallic fins & fuselage!
                if (flightMissile is not null)
                {
                    frame.DynamicLights.Add(new VfxPointLight(missileNozzlePos - flightMissile.Forward * 1.2, 1.00f, 0.64f, 0.20f, 18.0f, 26.0f));
                    // Subtle moonlit rim fill from slightly above-front so the crimson nose & deploying fins pop crisply!
                    frame.DynamicLights.Add(new VfxPointLight(flightMissile.Position + new Vec3(6, 7, 5), 0.68f, 0.82f, 1.00f, 9.5f, 28.0f));
                }
            }
            else
            {
                // Target Compound & Building Demolition lighting (moody twilight compound + roaring fiery explosion glow!)
                frame.DynamicLights.Add(new VfxPointLight(impactPoint + new Vec3(-26, 8, -26), 1.00f, 0.74f, 0.36f, 9.5f, 52.0f));
                frame.DynamicLights.Add(new VfxPointLight(impactPoint + new Vec3( 26, 8, -26), 1.00f, 0.74f, 0.36f, 9.5f, 52.0f));
                if (flightMissile is not null)
                    frame.DynamicLights.Add(new VfxPointLight(missileNozzlePos, 1.00f, 0.62f, 0.18f, 22.0f, 48.0f));
                if (impacted)
                {
                    double postT = t - tImpact;
                    float blastGlow = (float)(System.Math.Exp(-postT * 0.85) * 42.0 + 14.0);
                    frame.DynamicLights.Add(new VfxPointLight(impactPoint + new Vec3(0, 8, 0), 1.00f, 0.48f, 0.10f, blastGlow, 125.0f));
                }
            }

            _frames.Add(frame);

            // =================================================================
            // 7. CONTINUOUS STEREO AUDIO TELEMETRY
            // =================================================================
            float speed01 = (float)System.Math.Clamp(tankSpeed / 4.2, 0.0, 1.0);
            float rpm01 = t < tStop ? (0.35f + speed01 * 0.55f) : 0.22f;
            float tankProx = t < tChaseStart ? 1.0f : (t < tChaseStart + 1.0 ? (float)(1.0 - (t - tChaseStart)) : 0.0f);
            float rocketProx = (flightMissile is not null && t >= tLaunch)
                ? (t >= tChaseStart && t < tTargetCamCut ? 1.0f : 0.55f)
                : 0.0f;

            _audioTelemetry.Add(new FilmAudioTelemetry(
                TimeSeconds: t,
                EngineThrottle: t < tStop ? 0.68f : 0.25f,
                EngineAcceleration01: speed01,
                EnginePulseRateHz: 10f,
                EngineCameraProximity: tankProx,
                EngineStereoPan: 0.0f,
                SpinalMacCharge01: 0f,
                ActiveMissilesCount: flightMissile is not null ? 1 : 0,
                IsTrackedTank: true,
                VehicleRpm01: rpm01,
                VehicleSpeed01: speed01,
                MudSplash01: speed01,
                RocketFlightProximity: rocketProx));
        }
    }

    private static (Vec3 Pos, Vec3 Fwd) EvaluateMissileArc(
        double t, double tLaunch, double tClearTube, double tImpact,
        Vec3 launchOrigin, Vec3 launchDir, Vec3 targetImpact)
    {
        if (t <= tClearTube)
        {
            double dtRail = System.Math.Max(0.0, t - tLaunch);
            double accel = 32.0; // Exits the 6.9 m launcher canister cleanly with snappy acceleration!
            double s = 0.5 * accel * dtRail * dtRail;
            return (launchOrigin + launchDir * s, launchDir);
        }

        double railSpan = 0.5 * 32.0 * (tClearTube - tLaunch) * (tClearTube - tLaunch);
        Vec3 p0 = launchOrigin + launchDir * railSpan;
        Vec3 p3 = targetImpact;

        // Control points sculpting a heroic ballistic artillery arc peaking at Y ~ 240 m across 2.65 km
        // and plunging steeply (-28 deg) directly into the upper facade of the enemy Command HQ!
        Vec3 p1 = p0 + launchDir * 520.0;
        Vec3 p2 = p3 + new Vec3(0.0, 420.0, -760.0);

        double u = System.Math.Clamp((t - tClearTube) / System.Math.Max(0.01, tImpact - tClearTube), 0.0, 1.0);
        // Smooth progressive speed ramp (slower right after launch so camera shows fins clearly, faster supersonic dive!)
        double sCurve = u * (0.62 + 0.38 * u);
        double om = 1.0 - sCurve;

        Vec3 pos = p0 * (om * om * om)
                 + p1 * (3.0 * om * om * sCurve)
                 + p2 * (3.0 * om * sCurve * sCurve)
                 + p3 * (sCurve * sCurve * sCurve);

        Vec3 deriv = (p1 - p0) * (3.0 * om * om)
                   + (p2 - p1) * (6.0 * om * sCurve)
                   + (p3 - p2) * (3.0 * sCurve * sCurve);
        Vec3 fwd = deriv.Length > 1e-4 ? deriv.Normalized() : launchDir;
        return (pos, fwd);
    }

    private static FilmCameraState ComputeCamera(
        double t, double dt,
        double tStop, double tElevStart, double tDoorStart, double tLaunch,
        double tChaseStart, double tFinStart, double tTargetCamCut, double tImpact,
        Arrow4RigPose pose, Arrow4FlightMissileState? missile, Vec3 impactPoint, Random rng)
    {
        // ACT 1 (0..5.2 s): Clean unobstructed low front-3/4 tracking shot showcasing headlights cutting dark volumetric fog,
        // crawling 3D tracks, mud splashes, bending multi-segment grass & swaying multi-branch bushes!
        if (t < 5.2)
        {
            double u = t / 5.2;
            Vec3 eye = pose.Position + new Vec3(9.4 - u * 1.6, 2.85 - u * 0.25, 13.5 - u * 2.8);
            Vec3 tgt = pose.Position + new Vec3(0.0, 2.20, 0.6);
            return new FilmCameraState(eye, tgt, Vec3.UnitY, 46.0, ExposureBoost: 1.02f);
        }

        // ACT 2 (5.2..8.4 s): Low rear-3/4 tracking shot showcasing glowing crimson taillights,
        // carved swirling displaced fog wake, wet track mud ruts & rebounding swamp foliage!
        if (t < 8.4)
        {
            double u = (t - 5.2) / 3.2;
            Vec3 eye = pose.Position + new Vec3(-8.4 - u * 1.2, 2.75 + u * 0.55, -11.4 + u * 1.6);
            Vec3 tgt = pose.Position + new Vec3(0.0, 2.35, -1.2);
            return new FilmCameraState(eye, tgt, Vec3.UnitY, 48.0, ExposureBoost: 1.02f);
        }

        // ACT 3 (8.4..11.4 s): Heroic side-bow silhouette as the Arrow IV halts & angles its 8-tube launcher skyward!
        if (t < 11.4)
        {
            double u = (t - 8.4) / 3.0;
            Vec3 eye = pose.Position + new Vec3(13.6 - u * 2.2, 3.2 + u * 2.4, 7.6 + u * 0.8);
            Vec3 tgt = pose.Position + new Vec3(0.0, 4.1 + u * 1.3, -0.8);
            return new FilmCameraState(eye, tgt, Vec3.UnitY, 44.0, ExposureBoost: 1.05f);
        }

        // ACT 4 (11.4..14.8 s): Tight dramatic launcher framing — Tube #0 front & rear blast doors swing open & FIRE!
        if (t < tChaseStart)
        {
            double u = (t - 11.4) / System.Math.Max(0.1, tChaseStart - 11.4);
            Vec3 shake = Vec3.Zero;
            float flash = 0f;
            if (t >= tLaunch && t < tLaunch + 1.2)
            {
                double st = 1.0 - (t - tLaunch) / 1.2;
                shake = new Vec3((rng.NextDouble() - 0.5) * 0.50, (rng.NextDouble() - 0.5) * 0.50, (rng.NextDouble() - 0.5) * 0.30) * st;
                flash = (float)(System.Math.Exp(-(t - tLaunch) * 9.0) * 0.24);
            }

            Vec3 eye = pose.Position + new Vec3(9.8 + u * 2.8, 7.4 + u * 1.2, 6.2 - u * 1.5) + shake;
            Vec3 tgt = pose.Position + new Vec3(0.8, 5.8, -0.6);
            if (missile is not null && t > tLaunch + 0.35)
            {
                double blend = SmoothStep(tLaunch + 0.35, tChaseStart, t);
                tgt = tgt * (1.0 - blend) + missile.Position * blend;
            }
            return new FilmCameraState(eye, tgt, Vec3.UnitY, 45.0, ExposureBoost: 0.98f, FlashIntensity: flash);
        }

        // ACT 5 (14.8..20.8 s): Close-up aerial wingman chase camera alongside the roaring Arrow IV missile
        // clearly showcasing all 4 base stabilizer fins & 4 forward canards snapping open in X-cruciform!
        if (t < tTargetCamCut && missile is not null)
        {
            double u = (t - tChaseStart) / System.Math.Max(0.1, tTargetCamCut - tChaseStart);
            Vec3 fwd = missile.Forward.Normalized();
            Vec3 right = Vec3.Cross(Vec3.UnitY, fwd).Normalized();
            Vec3 up = Vec3.Cross(fwd, right).Normalized();

            // Orbit smoothly from forward-starboard 3/4 (best close-up angle on unfolding fins & crimson nose!)
            // around toward aft-starboard so the glowing target compound miles ahead comes into view!
            double sideDist = 6.2 - System.Math.Sin(u * System.Math.PI) * 1.1;
            double fwdOff   = 4.6 - u * 11.2;
            double upOff    = 1.8 + u * 1.2;

            // Subtle supersonic airflow vibration
            Vec3 aeroJitter = new Vec3(
                System.Math.Sin(t * 27.0) * 0.05,
                System.Math.Cos(t * 31.0) * 0.05,
                0.0);

            Vec3 eye = missile.Position + right * sideDist + up * upOff + fwd * fwdOff + aeroJitter;
            Vec3 tgt = missile.Position + fwd * 0.4;
            return new FilmCameraState(eye, tgt, Vec3.UnitY, 44.0, ExposureBoost: 1.05f);
        }

        // ACT 6 (20.8..27.0 s): Fortified Enemy Command Building — terminal missile dive, DIRECT HIT & SPECTACULAR DEMOLITION!
        {
            double postImpact = System.Math.Max(0.0, t - tImpact);
            double pullU = SmoothStep(tTargetCamCut, tImpact + 4.5, t);
            Vec3 baseEye = impactPoint + new Vec3(40.0 + pullU * 22.0, 9.5 + pullU * 14.0, -68.0 - pullU * 24.0);

            Vec3 shake = Vec3.Zero;
            float flash = 0f;
            if (t >= tImpact)
            {
                double sh = System.Math.Exp(-postImpact * 1.45);
                shake = new Vec3(
                    (rng.NextDouble() - 0.5) * 3.8,
                    (rng.NextDouble() - 0.5) * 3.4,
                    (rng.NextDouble() - 0.5) * 2.2) * sh;
                flash = (float)(System.Math.Exp(-postImpact * 7.2) * 0.55);
            }

            Vec3 tgt = impactPoint + new Vec3(0.0, 4.0 + System.Math.Min(18.0, postImpact * 4.5), 0.0);
            if (missile is not null && t < tImpact)
            {
                double trackBlend = 1.0 - SmoothStep(tTargetCamCut, tImpact - 0.25, t);
                tgt = impactPoint * (1.0 - trackBlend * 0.45) + missile.Position * (trackBlend * 0.45);
            }
            return new FilmCameraState(baseEye + shake, tgt, Vec3.UnitY, 48.0, ExposureBoost: 0.96f, FlashIntensity: flash);
        }
    }

    private static void SpawnSpectacularBuildingExplosion(
        Vec3 center, List<SimParticle> particles, List<SimShockRing> shockRings, Random rng, float intensity)
    {
        // Triple concentric blazing shockwave rings racing outward across the compound!
        shockRings.Add(new SimShockRing
        {
            Center = center, Axis = Vec3.UnitY, Lifetime = 1.35,
            StartRadius = 3.0f, EndRadius = 118.0f * intensity, Thickness = 2.6f,
            R = 1.00f, G = 0.78f, B = 0.34f
        });
        shockRings.Add(new SimShockRing
        {
            Center = center + new Vec3(0, 4, 0), Axis = new Vec3(0.25, 0.92, -0.28).Normalized(), Lifetime = 1.05,
            StartRadius = 2.0f, EndRadius = 82.0f * intensity, Thickness = 1.9f,
            R = 1.00f, G = 0.92f, B = 0.65f
        });

        // Core overlapping blazing orange-crimson fireball + billowing incandescent blast cloud!
        int fireCount = (int)(64 * intensity);
        for (int i = 0; i < fireCount; i++)
        {
            Vec3 dir = RandomUnitSphere(rng);
            double spd = (10.0 + rng.NextDouble() * 34.0) * intensity;
            particles.Add(new SimParticle
            {
                Position = center + dir * (rng.NextDouble() * 5.0),
                Velocity = dir * spd + new Vec3(0, 11.0 + rng.NextDouble() * 16.0, 0),
                Lifetime = 1.4 + rng.NextDouble() * 1.5,
                StartSize = (10.5f + (float)rng.NextDouble() * 8.5f) * intensity,
                EndSize = (24.0f + (float)rng.NextDouble() * 18.0f) * intensity,
                R = 1.00f,
                G = 0.34f + (float)rng.NextDouble() * 0.28f,
                B = 0.04f + (float)rng.NextDouble() * 0.08f,
                Alpha = 0.62f,
                CoreWhite = 0.28f,
                IsAlphaBlended = false,
                Gravity = -4.8,
                Drag = 0.92
            });
        }

        // High-velocity streaking incendiary sparks & glowing masonry embers (75 stretched sparks!)
        int sparkCount = (int)(75 * intensity);
        for (int i = 0; i < sparkCount; i++)
        {
            Vec3 dir = RandomUnitSphere(rng);
            dir = new Vec3(dir.X, System.Math.Abs(dir.Y) * 0.85 + 0.25, dir.Z).Normalized();
            double spd = (32.0 + rng.NextDouble() * 58.0) * intensity;
            particles.Add(new SimParticle
            {
                Position = center + dir * 2.5,
                Velocity = dir * spd,
                Lifetime = 1.6 + rng.NextDouble() * 1.9,
                StartSize = 1.10f,
                EndSize = 0.25f,
                R = 1.00f, G = 0.72f, B = 0.22f, Alpha = 0.95f, CoreWhite = 0.85f,
                IsAlphaBlended = false,
                Gravity = 22.0,
                Drag = 0.22,
                StretchFactor = 0.42f
            });
        }

        // Massive billowing charcoal-black concrete dust & mushroom smoke clouds (68 volumetric puffs!)
        int smokeCount = (int)(68 * intensity);
        for (int i = 0; i < smokeCount; i++)
        {
            Vec3 dir = RandomUnitSphere(rng);
            double spd = (9.0 + rng.NextDouble() * 28.0) * intensity;
            particles.Add(new SimParticle
            {
                Position = center + dir * (rng.NextDouble() * 8.0),
                Velocity = dir * spd + new Vec3(0, 12.0 + rng.NextDouble() * 22.0, 0),
                Lifetime = 3.5 + rng.NextDouble() * 2.4,
                StartSize = (11.5f + (float)rng.NextDouble() * 8.0f) * intensity,
                EndSize = (32.0f + (float)rng.NextDouble() * 24.0f) * intensity,
                R = 0.14f, G = 0.12f, B = 0.11f, Alpha = 0.72f, CoreWhite = 0.01f,
                IsAlphaBlended = true,
                Gravity = -4.2,
                Drag = 0.55
            });
        }
    }

    private static void StepParticles(List<SimParticle> list, double dt)
    {
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var p = list[i];
            p.Age += dt;
            if (p.Age >= p.Lifetime)
            {
                list.RemoveAt(i);
                continue;
            }
            double dragFactor = System.Math.Max(0.0, 1.0 - p.Drag * dt);
            p.Velocity = p.Velocity * dragFactor + new Vec3(0, -p.Gravity * dt, 0);
            p.Position += p.Velocity * dt;
        }
    }

    private static void StepMudClods(List<SimMudClod> clods, double dt, double groundY)
    {
        for (int i = clods.Count - 1; i >= 0; i--)
        {
            var c = clods[i];
            c.Age += dt;
            if (c.Age >= c.Lifetime)
            {
                clods.RemoveAt(i);
                continue;
            }
            c.Velocity += new Vec3(0, -14.5 * dt, 0);
            c.Position += c.Velocity * dt;
            c.RotationDeg += c.AngularVelDeg * dt;
            if (c.Position.Y < groundY)
            {
                c.Position = new Vec3(c.Position.X, groundY, c.Position.Z);
                c.Velocity = new Vec3(c.Velocity.X * 0.25, -c.Velocity.Y * 0.15, c.Velocity.Z * 0.25);
            }
        }
    }

    private static void StepShockRings(List<SimShockRing> rings, double dt)
    {
        for (int i = rings.Count - 1; i >= 0; i--)
        {
            rings[i].Age += dt;
            if (rings[i].Age >= rings[i].Lifetime) rings.RemoveAt(i);
        }
    }

    private static Vec3 RandomUnitSphere(Random rng)
    {
        double z = rng.NextDouble() * 2.0 - 1.0;
        double a = rng.NextDouble() * System.Math.PI * 2.0;
        double r = System.Math.Sqrt(System.Math.Max(0.0, 1.0 - z * z));
        return new Vec3(r * System.Math.Cos(a), z, r * System.Math.Sin(a));
    }

    private static string GetHudCaption(
        double t, double tStop, double tElevStart, double tDoorStart, double tLaunch,
        double tFinStart, double tTargetCamCut, double tImpact)
    {
        if (t < 5.2)           return "BLACKWATER FEN — ARROW IV SWAMP TRAVERSAL";
        if (t < tStop)         return "VOLUMETRIC FOG WAKE & MUD TRACKING";
        if (t < tDoorStart)    return "HALT — ELEVATING ARROW IV ARTILLERY LAUNCHER (42°)";
        if (t < tLaunch)       return "TUBE 01 ARMORED BLAST DOORS OPEN — ARMED";
        if (t < tFinStart)     return "ARROW IV LAUNCH — BACKBLAST CLEAR";
        if (t < tTargetCamCut) return "CRUCIFORM FIN DEPLOYMENT — CRUISE FLIGHT";
        if (t < tImpact)       return "TERMINAL DIVE — ENEMY COMMAND COMPOUND LOCKED";
        return "DIRECT HIT — TARGET BUILDING OBLITERATED";
    }

    private static double SmoothStep(double e0, double e1, double x)
    {
        double t = System.Math.Clamp((x - e0) / System.Math.Max(1e-6, e1 - e0), 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }
}
