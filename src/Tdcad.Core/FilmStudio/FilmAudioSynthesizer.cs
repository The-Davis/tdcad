using System.Text;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Procedural 44.1 kHz 16-bit Stereo sci-fi audio synthesizer for TDCAD Film Studio.
/// Synthesizes lock-step sound effects directly from the director's continuous telemetry
/// (engine hum/pulse rate/roar, missile swarm, MAC charge) and discrete weapon events
/// (missile bay servos, missile launches, rapid PD cannons, Hellgun gauss thumps &amp; arcs,
/// and the earth-shattering Spinal Mass Accelerator Cannon heroic blast).
/// </summary>
public static class FilmAudioSynthesizer
{
    public const int SampleRate = 44100;
    public const int Channels = 2;
    public const int BitsPerSample = 16;

    public static short[] SynthesizeStereoPcm16(
        double durationSeconds,
        IReadOnlyList<FilmAudioTelemetry> telemetry,
        IReadOnlyList<FilmAudioEvent> events,
        int seed)
    {
        int totalSamples = System.Math.Max(1, (int)System.Math.Ceiling(durationSeconds * SampleRate));
        float[] left = new float[totalSamples];
        float[] right = new float[totalSamples];

        // 1. Continuous ambient fusion engine rumble + acceleration-coupled pulse throb + missile roar
        SynthesizeContinuousLayers(left, right, durationSeconds, telemetry, seed);

        // 2. Discrete weapon, servo, gauss crackle, and heroic Spinal MAC blast events
        var rng = new Random(seed ^ 0x5A3C9E17);
        foreach (var ev in events)
        {
            switch (ev.Kind)
            {
                case FilmAudioEventKind.MissileBayDoorServo:
                    AddDoorServo(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.MissileLaunch:
                    AddMissileLaunch(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.PointDefenseShot:
                    AddPointDefenseShot(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.HellgunShot:
                    AddHellgunShot(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.HellgunGaussCrackle:
                    AddGaussCrackle(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.SpinalMacCharge:
                    AddSpinalMacCharge(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.SpinalMacBlast:
                    AddSpinalMacBlast(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.PowerDownSpool:
                    AddPowerDownSpool(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.PowerFlickerBuzz:
                    AddPowerFlickerBuzz(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.HullImpactHit:
                    AddHullImpactHit(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.HullBreachDecompression:
                    AddHullBreachDecompression(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.MetalShearSnap:
                    AddMetalShearSnap(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.SecondaryExplosion:
                    AddSecondaryExplosion(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.ReactorOverloadAlarm:
                    AddReactorOverloadAlarm(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.ReactorBreachDetonation:
                    AddReactorBreachDetonation(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.CanopySealServo:
                    AddCanopySealServo(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.JetAfterburnerIgnite:
                    AddJetAfterburnerIgnite(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.GearAndWingFoldServo:
                    AddGearAndWingFoldServo(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.Gau20CannonBurst:
                    AddGau20CannonBurst(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.SonicFlybyWhoosh:
                    AddSonicFlybyWhoosh(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.HeadlightRelayClick:
                    AddHeadlightRelayClick(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.DieselEngineRevSurge:
                    AddDieselEngineRevSurge(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.TireCornerChirp:
                    AddTireCornerChirp(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.TireScreechBrakeHalt:
                    AddTireScreechBrakeHalt(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.RadarTrackPing:
                    AddRadarTrackPing(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.TurretHydraulicSlew:
                    AddTurretHydraulicSlew(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.QuadAutocannonRound:
                    AddQuadAutocannonRound(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.PiranhaAerialHit:
                    AddPiranhaAerialHit(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.LauncherHydraulicElevate:
                    AddLauncherHydraulicElevate(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.BlastDoorOpenClank:
                    AddBlastDoorOpenClank(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.Arrow4RocketLaunch:
                    AddArrow4RocketLaunch(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.MissileFinDeploySnap:
                    AddMissileFinDeploySnap(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.MissileTerminalDive:
                    AddMissileTerminalDive(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.BuildingDemolitionBlast:
                    AddBuildingDemolitionBlast(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.AtlasFootstepHeavy:
                    AddAtlasFootstep(left, right, ev, rng, isHeavy: true);
                    break;
                case FilmAudioEventKind.AtlasFootstepQuick:
                    AddAtlasFootstep(left, right, ev, rng, isHeavy: false);
                    break;
                case FilmAudioEventKind.AtlasHydraulicServo:
                    AddAtlasHydraulicServo(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.AtlasAc20Cannon:
                    AddAtlasAc20Cannon(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.AtlasMediumLaser:
                    AddAtlasMediumLaser(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.AtlasMissileSalvo:
                    AddAtlasMissileSalvo(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.AtlasAmsCiwsBurst:
                    AddAtlasAmsCiwsBurst(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.AtlasMissileWarning:
                    AddAtlasMissileWarning(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.AtlasFlakIntercept:
                    AddAtlasFlakIntercept(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.AtlasTargetDetonation:
                    AddAtlasTargetDetonation(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.FighterExplosionSmallChain:
                    AddFighterExplosionChain(left, right, ev, rng, ExplosionChainStyle.SmallChain);
                    break;
                case FilmAudioEventKind.FighterExplosionSparksChain:
                    AddFighterExplosionChain(left, right, ev, rng, ExplosionChainStyle.SparksChain);
                    break;
                case FilmAudioEventKind.FighterExplosionCataclysmChain:
                    AddFighterExplosionChain(left, right, ev, rng, ExplosionChainStyle.CataclysmChain);
                    break;
                case FilmAudioEventKind.HangarAmbienceBed:
                    AddHangarAmbienceBed(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.HangarBlastDoorOpen:
                    AddHangarBlastDoorOpen(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.TurbineSpoolUp:
                    AddTurbineSpoolUp(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.NozzleGimbalServo:
                    AddNozzleGimbalServo(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.TorpedoProtonLaunch:
                    AddTorpedoProtonLaunch(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.KirovPulseLaserFire:
                    AddKirovPulseLaserFire(left, right, ev, rng);
                    break;
                case FilmAudioEventKind.NuclearSuperDetonation:
                    AddNuclearSuperDetonation(left, right, ev, rng);
                    break;
            }
        }

        // 3. Mastering fade-in/out + warm cinematic tanh soft limiter -> 16-bit interleaved stereo PCM
        var pcm = new short[totalSamples * 2];
        int fadeInSamples = System.Math.Min(totalSamples / 10, (int)(0.18 * SampleRate));
        int fadeOutSamples = System.Math.Min(totalSamples / 6, (int)(0.35 * SampleRate));

        for (int i = 0; i < totalSamples; i++)
        {
            float env = 1f;
            if (i < fadeInSamples) env = i / (float)System.Math.Max(1, fadeInSamples);
            else if (i > totalSamples - fadeOutSamples) env = (totalSamples - i) / (float)System.Math.Max(1, fadeOutSamples);

            float l = MathF.Tanh(left[i] * 1.15f) * 0.92f * env;
            float r = MathF.Tanh(right[i] * 1.15f) * 0.92f * env;

            pcm[i * 2]     = (short)System.Math.Clamp((int)System.Math.Round(l * 32767f), -32767, 32767);
            pcm[i * 2 + 1] = (short)System.Math.Clamp((int)System.Math.Round(r * 32767f), -32767, 32767);
        }

        return pcm;
    }

    public static void WriteWavFile(string path, short[] stereoPcm16)
    {
        using var fs = File.Create(path);
        using var bw = new BinaryWriter(fs, Encoding.ASCII);

        int dataBytes = stereoPcm16.Length * sizeof(short);
        bw.Write("RIFF".ToCharArray());
        bw.Write(36 + dataBytes);
        bw.Write("WAVE".ToCharArray());

        bw.Write("fmt ".ToCharArray());
        bw.Write(16);
        bw.Write((short)1); // PCM
        bw.Write((short)Channels);
        bw.Write(SampleRate);
        bw.Write(SampleRate * Channels * (BitsPerSample / 8));
        bw.Write((short)(Channels * (BitsPerSample / 8)));
        bw.Write((short)BitsPerSample);

        bw.Write("data".ToCharArray());
        bw.Write(dataBytes);
        byte[] raw = new byte[dataBytes];
        Buffer.BlockCopy(stereoPcm16, 0, raw, 0, dataBytes);
        bw.Write(raw);
    }

    private static void SynthesizeContinuousLayers(
        float[] left, float[] right, double duration, IReadOnlyList<FilmAudioTelemetry> telemetry, int seed)
    {
        if (telemetry.Count == 0) return;

        var rng = new Random(seed ^ 0x13579BDF);
        string? enginesDir = FilmAudioSampleBank.ResolveAircraftEnginesDirectory();
        string? vehiclesDir = FilmAudioSampleBank.ResolveVehiclesAudioDirectory();
        string? isWeaponsDir = FilmAudioSampleBank.ResolveInnerSphereWeaponsDirectory();
        string? ambienceDir = FilmAudioSampleBank.ResolveAmbienceAudioDirectory();
        var engineClipCache = new Dictionary<string, StereoAudioSample?>(StringComparer.OrdinalIgnoreCase);
        StereoAudioSample? tankClip = string.IsNullOrWhiteSpace(vehiclesDir) ? null : FilmAudioSampleBank.TryGetSample("tank_motor_treads_loop", vehiclesDir);
        StereoAudioSample? wheeledVehClip = string.IsNullOrWhiteSpace(vehiclesDir) ? null : FilmAudioSampleBank.TryGetSample("wheeled_vehicle_engine_loop", vehiclesDir);
        StereoAudioSample? rocketTrailClip = string.IsNullOrWhiteSpace(isWeaponsDir) ? null : FilmAudioSampleBank.TryGetSample("is_rocket_flight_trail_loop", isWeaponsDir);
        StereoAudioSample? mechFusionClip = string.IsNullOrWhiteSpace(enginesDir) ? null : FilmAudioSampleBank.TryGetSample("ENGINEINTFALC", enginesDir);
        StereoAudioSample? outdoorAmbClip = string.IsNullOrWhiteSpace(ambienceDir) ? null : FilmAudioSampleBank.TryGetSample("outdoor_ambient_loop", ambienceDir);
        double engineLoopCursor = rng.NextDouble() * 8000.0;
        double tankLoopCursor = rng.NextDouble() * 4000.0;
        double wheeledLoopCursor = rng.NextDouble() * 4000.0;
        double rocketLoopCursor = rng.NextDouble() * 2000.0;
        double mechLoopCursor = rng.NextDouble() * 3000.0;
        double activeMslCursor = rng.NextDouble() * 2000.0;
        double ambLoopCursor = rng.NextDouble() * 12000.0;
        double phaseBass = 0, phaseMid = 0, phaseTurbine = 0, phasePulse = 0;
        float lpNoise = 0f, bpNoise = 0f;
        float mslLp = 0f;
        int n = left.Length;
        double lastTime = telemetry[^1].TimeSeconds;

        for (int i = 0; i < n; i++)
        {
            double t = i / (double)SampleRate;
            double fIdx = lastTime > 1e-6 ? (t / lastTime) * (telemetry.Count - 1) : 0.0;
            int i0 = System.Math.Clamp((int)fIdx, 0, telemetry.Count - 1);
            int i1 = System.Math.Min(telemetry.Count - 1, i0 + 1);
            float frac = (float)(fIdx - i0);

            var a = telemetry[i0];
            var b = telemetry[i1];
            float accel = a.EngineAcceleration01 + (b.EngineAcceleration01 - a.EngineAcceleration01) * frac;
            float throttle = a.EngineThrottle + (b.EngineThrottle - a.EngineThrottle) * frac;
            float pulseHz = a.EnginePulseRateHz + (b.EnginePulseRateHz - a.EnginePulseRateHz) * frac;
            float prox = a.EngineCameraProximity + (b.EngineCameraProximity - a.EngineCameraProximity) * frac;
            float pan = a.EngineStereoPan + (b.EngineStereoPan - a.EngineStereoPan) * frac;
            float activeMsl = a.ActiveMissilesCount + (b.ActiveMissilesCount - a.ActiveMissilesCount) * frac;
            bool isJet = a.IsAtmosphericJet || b.IsAtmosphericJet;
            float ab = a.Afterburner01 + (b.Afterburner01 - a.Afterburner01) * frac;
            bool isGroundVeh = a.IsArmoredGroundVehicle || b.IsArmoredGroundVehicle;
            float rpm = a.VehicleRpm01 + (b.VehicleRpm01 - a.VehicleRpm01) * frac;
            float speed = a.VehicleSpeed01 + (b.VehicleSpeed01 - a.VehicleSpeed01) * frac;
            float skid = a.TireSkid01 + (b.TireSkid01 - a.TireSkid01) * frac;
            bool isTrackedTank = a.IsTrackedTank || b.IsTrackedTank;
            float mudSplash = a.MudSplash01 + (b.MudSplash01 - a.MudSplash01) * frac;
            float rocketProx = a.RocketFlightProximity + (b.RocketFlightProximity - a.RocketFlightProximity) * frac;
            bool isBattleMech = a.IsBattleMech || b.IsBattleMech;

            float engSample;
            if (isBattleMech)
            {
                if (mechFusionClip is not null)
                {
                    // Restrained real sub-bass engine drive bed so footsteps & weapons stay foregrounded
                    float wav = FilmAudioSampleBank.SampleLoopedEngine(mechFusionClip, ref mechLoopCursor, 0.58 + throttle * 0.14, SampleRate);
                    engSample = wav * (0.12f + 0.12f * throttle) * prox;
                }
                else
                {
                    // Fallback procedural 300-rated Fusion Engine sub-bass purr + urban plaza wind air bed
                    double baseHz = 36.0 + throttle * 14.0;
                    phaseBass    += 2.0 * System.Math.PI * baseHz / SampleRate;
                    phaseMid     += 2.0 * System.Math.PI * (baseHz * 2.01) / SampleRate;
                    phaseTurbine += 2.0 * System.Math.PI * (148.0 + throttle * 45.0) / SampleRate;
                    phasePulse   += 2.0 * System.Math.PI * (1.8 + throttle * 1.4) / SampleRate;

                    float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                    lpNoise += 0.018f * (w - lpNoise);
                    float pulse = 0.85f + 0.15f * (float)System.Math.Sin(phasePulse);
                    float fusionHum = ((float)System.Math.Sin(phaseBass) * 0.65f + (float)System.Math.Sin(phaseMid) * 0.25f
                                     + (float)System.Math.Sin(phaseTurbine) * 0.08f) * pulse * (0.06f + 0.07f * throttle) * prox;
                    float plazaWind = lpNoise * 0.055f;
                    engSample = fusionHum + plazaWind;
                }
            }
            else if (isTrackedTank)
            {
                // Heavy Tracked Artillery Tank Motor + Steel Treads/Squealing Metal + Wet Swamp Mud Splash + Night Wind!
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lpNoise += (0.025f + rpm * 0.045f + mudSplash * 0.08f) * (white - lpNoise);
                bpNoise += 0.14f * ((white - lpNoise) - bpNoise);

                // Wet swamp mud squelch & splash spray thrown up by the moving treads
                float mudBub = (mudSplash > 0.05f && rng.NextDouble() < 0.008 * mudSplash) ? (float)(rng.NextDouble() * 0.65) : 0f;
                float mudWash = (bpNoise * 0.62f + lpNoise * 0.38f + mudBub) * mudSplash * 0.52f;

                // Eerie low-light swamp breeze & outdoor wetland ambience
                float swampWind = outdoorAmbClip is not null
                    ? FilmAudioSampleBank.SampleLoopedEngine(outdoorAmbClip, ref ambLoopCursor, 0.95, SampleRate) * 0.55f
                    : lpNoise * (0.09f + 0.04f * MathF.Sin((float)t * 0.65f));

                if (tankClip is not null)
                {
                    double tankRate = 0.76 + rpm * 0.34 + speed * 0.20;
                    float tankWav = FilmAudioSampleBank.SampleLoopedEngine(tankClip, ref tankLoopCursor, tankRate, SampleRate);
                    float tankWavGain = (0.36f + throttle * 0.38f + rpm * 0.32f + speed * 0.24f) * prox;
                    engSample = tankWav * tankWavGain + mudWash * prox + swampWind;
                }
                else
                {
                    double baseHz = 23.0 + rpm * 38.0 + throttle * 8.0;
                    phaseBass    += 2.0 * System.Math.PI * baseHz / SampleRate;
                    phaseMid     += 2.0 * System.Math.PI * (baseHz * 1.50) / SampleRate;
                    phasePulse   += 2.0 * System.Math.PI * (6.5 + speed * 21.0) / SampleRate; // Steel track shoe grouser cadence!
                    phaseTurbine += 2.0 * System.Math.PI * (340.0 + speed * 290.0) / SampleRate; // Metallic track pin squeak!

                    float cylRaw =
                        (float)System.Math.Sin(phaseBass) * 0.90f +
                        (float)System.Math.Sin(phaseMid) * 0.56f +
                        (float)System.Math.Sin(phaseBass * 2.02) * 0.42f;
                    float heavyDiesel = MathF.Tanh(cylRaw * (1.45f + throttle * 1.25f));

                    // Rhythmic heavy steel track clanking & squeaking locked to forward tank speed
                    float linkPulse = MathF.Pow(MathF.Max(0f, (float)System.Math.Sin(phasePulse)), 6.0f);
                    float trackClank = (linkPulse * 0.34f + (float)System.Math.Sin(phaseTurbine) * 0.05f * linkPulse) * speed;

                    float tankGain = (0.30f + throttle * 0.32f + rpm * 0.28f) * prox;
                    engSample = (heavyDiesel * 0.58f + lpNoise * 0.26f) * tankGain
                              + (trackClank + mudWash) * prox
                              + swampWind;
                }

                // Continuous roaring solid-propellant Arrow IV missile sustainer during aerial chase!
                if (rocketProx > 0.02f)
                {
                    if (rocketTrailClip is not null)
                    {
                        float rocketWav = FilmAudioSampleBank.SampleLoopedEngine(rocketTrailClip, ref rocketLoopCursor, 0.94 + rocketProx * 0.14, SampleRate);
                        engSample += rocketWav * rocketProx * 0.85f;
                    }
                    else
                    {
                        float rWhite = (float)(rng.NextDouble() * 2.0 - 1.0);
                        mslLp += 0.16f * (rWhite - mslLp);
                        float crackle = 0.80f + 0.28f * MathF.Sin((float)t * 62.0f + mslLp * 8.0f);
                        float supersonicRush = (mslLp * 0.85f + rWhite * 0.22f) * crackle * rocketProx * 0.72f;
                        engSample += supersonicRush;
                    }
                }
            }
            else if (isGroundVeh)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float exhaustCut = 0.022f + rpm * 0.068f + throttle * 0.055f;
                lpNoise += exhaustCut * (white - lpNoise);
                bpNoise += 0.16f * ((white - lpNoise) - bpNoise);

                if (wheeledVehClip is not null)
                {
                    double vehRate = 0.65 + rpm * 0.62 + throttle * 0.16;
                    float vehWav = FilmAudioSampleBank.SampleLoopedEngine(wheeledVehClip, ref wheeledLoopCursor, vehRate, SampleRate);
                    float gravelPop = (speed > 0.12f && rng.NextDouble() < 0.004 * speed) ? (float)(rng.NextDouble() * 0.45) : 0f;
                    float roadRumble = (lpNoise * 0.55f + bpNoise * 0.35f + gravelPop) * speed * 0.28f;
                    float skidScrub = bpNoise * skid * 0.48f;
                    float engLevel = (1.65f + throttle * 1.45f + rpm * 1.15f) * prox;
                    engSample = vehWav * engLevel + (roadRumble + skidScrub) * prox;
                }
                else
                {
                    // Fallback procedural V12 Turbo-Diesel Carrier Engine Roar + Turbo Whine + Gravel/Asphalt Tire Rumble
                    double baseHz = 27.0 + rpm * 55.0 + throttle * 10.0;
                    double turboHz = 860.0 + rpm * 1550.0 + throttle * 320.0;
                    phaseBass    += 2.0 * System.Math.PI * baseHz / SampleRate;
                    phaseMid     += 2.0 * System.Math.PI * (baseHz * 1.50) / SampleRate;
                    phasePulse   += 2.0 * System.Math.PI * (baseHz * 2.01) / SampleRate;
                    phaseTurbine += 2.0 * System.Math.PI * turboHz / SampleRate;

                    float cylRaw =
                        (float)System.Math.Sin(phaseBass) * 0.85f +
                        (float)System.Math.Sin(phaseMid) * 0.58f +
                        (float)System.Math.Sin(phasePulse) * 0.44f +
                        (float)System.Math.Sin(phaseBass * 3.0) * 0.26f;
                    float dieselGrowl = MathF.Tanh(cylRaw * (1.35f + throttle * 1.45f));

                    float turboWhine = (float)System.Math.Sin(phaseTurbine) * (0.015f + rpm * throttle * 0.095f);
                    float gravelPop = (speed > 0.12f && rng.NextDouble() < 0.004 * speed) ? (float)(rng.NextDouble() * 0.55) : 0f;
                    float roadRumble = (lpNoise * 0.65f + bpNoise * 0.35f + gravelPop) * speed * 0.42f;
                    float skidScrub = bpNoise * skid * 0.55f;

                    float engLevel = (0.34f + throttle * 0.38f + rpm * 0.32f) * prox;
                    engSample = (dieselGrowl * 0.64f + lpNoise * (0.28f + throttle * 0.55f) + turboWhine) * engLevel
                                + (roadRumble + skidScrub) * prox;
                }
            }
            else
            {
                EngineSoundProfile prof = a.EngineProfile != EngineSoundProfile.Default
                    ? a.EngineProfile
                    : (b.EngineProfile != EngineSoundProfile.Default
                        ? b.EngineProfile
                        : (isJet ? EngineSoundProfile.SmallSuperiorityXW : EngineSoundProfile.CapitalWarshipCort));
                StereoAudioSample? engClip = null;
                if (!string.IsNullOrWhiteSpace(enginesDir))
                {
                    string stem = FilmAudioSampleBank.GetAmbientEngineSampleName(prof, isJet);
                    if (!engineClipCache.TryGetValue(stem, out engClip))
                    {
                        engClip = FilmAudioSampleBank.TryGetSample(stem, enginesDir);
                        engineClipCache[stem] = engClip;
                    }
                }

                if (engClip is not null)
                {
                    if (isJet || FilmAudioSampleBank.IsSmallCraftProfile(prof))
                    {
                        double pitchRate = 0.84 + throttle * 0.24 + accel * 0.14 + ab * 0.26;
                        float wav = FilmAudioSampleBank.SampleLoopedEngine(engClip, ref engineLoopCursor, pitchRate, SampleRate);
                        float activeDrive = MathF.Max(throttle, MathF.Max(accel, ab));
                        float gate = activeDrive < 0.002f ? 0f : MathF.Min(1f, activeDrive * 12f);
                        float wavGain = (0.35f + throttle * 0.55f + accel * 0.35f + ab * 0.65f) * gate * prox;

                        if (isJet && ab > 0.05f)
                        {
                            float abLayer;
                            if (rocketTrailClip is not null)
                            {
                                abLayer = FilmAudioSampleBank.SampleLoopedEngine(rocketTrailClip, ref rocketLoopCursor, 0.90 + ab * 0.25, SampleRate) * ab * gate * prox * 0.34f;
                            }
                            else
                            {
                                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                                float cut = 0.025f + throttle * 0.055f + ab * 0.16f;
                                lpNoise += cut * (white - lpNoise);
                                bpNoise += 0.14f * ((white - lpNoise) - bpNoise);
                                float abCrackle = 0.82f + 0.28f * MathF.Sin((float)t * 47.0f + lpNoise * 6.0f);
                                abLayer = (lpNoise * (0.28f + ab * 0.85f) + bpNoise * ab * 0.42f) * abCrackle * ab * gate * prox * 0.28f;
                            }
                            engSample = wav * wavGain * 1.15f + abLayer;
                        }
                        else
                        {
                            engSample = wav * wavGain * 1.15f;
                        }
                    }
                    else
                    {
                        phasePulse += 2.0 * System.Math.PI * pulseHz / SampleRate;
                        float pulseMod = 0.86f + (0.08f + accel * 0.14f) * (float)System.Math.Sin(phasePulse);
                        double pitchRate = 0.80 + throttle * 0.18 + accel * 0.28;
                        float wav = FilmAudioSampleBank.SampleLoopedEngine(engClip, ref engineLoopCursor, pitchRate, SampleRate);
                        float activeDrive = MathF.Max(throttle, accel);
                        float gate = activeDrive < 0.002f ? 0f : MathF.Min(1f, activeDrive * 10f);
                        float engGain = (0.34f + throttle * 0.52f + accel * 0.72f) * gate * prox * pulseMod;
                        engSample = wav * engGain * 1.20f;
                    }
                }
                else if (isJet)
                {
                    // Authentic Fighter Turbofan Jet Spool Whine (850..2150 Hz) + Supersonic Afterburner Broadband Roar!
                    double whineHz = 780.0 + throttle * 1180.0 + ab * 340.0;
                    double lowHz = 68.0 + throttle * 46.0 + ab * 55.0;
                    phaseBass    += 2.0 * System.Math.PI * lowHz / SampleRate;
                    phaseMid     += 2.0 * System.Math.PI * (lowHz * 1.98) / SampleRate;
                    phaseTurbine += 2.0 * System.Math.PI * whineHz / SampleRate;
                    phasePulse   += 2.0 * System.Math.PI * (whineHz * 1.503) / SampleRate;

                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                    float cut = 0.025f + throttle * 0.055f + ab * 0.16f;
                    lpNoise += cut * (white - lpNoise);
                    bpNoise += 0.14f * ((white - lpNoise) - bpNoise);

                    // Crisp compressor whine dominates at idle/taxi; deep roaring Mach crackle dominates in afterburner!
                    float turbine = ((float)System.Math.Sin(phaseTurbine) * 0.65f + (float)System.Math.Sin(phasePulse) * 0.35f) * (0.09f + throttle * 0.11f) * (1.0f - ab * 0.42f);
                    float jetWash = lpNoise * (0.32f + throttle * 0.42f + ab * 1.25f) + bpNoise * (0.14f + ab * 0.62f);
                    float burnerSub = (float)(System.Math.Sin(phaseBass) * 0.6 + System.Math.Sin(phaseMid) * 0.3) * (0.12f + ab * 0.65f);
                    // Afterburner turbulent low-frequency crackle modulation
                    float abCrackle = ab > 0.05f ? (0.82f + 0.28f * MathF.Sin((float)t * 47.0f + lpNoise * 6.0f)) : 1.0f;

                    engSample = (turbine + (jetWash * 0.72f + burnerSub * 0.55f) * abCrackle) * (0.28f + throttle * 0.25f + ab * 0.52f) * prox;
                }
                else
                {
                    // Fusion engine fundamental pitch rises with acceleration (42 Hz -> 78 Hz) + turbine harmonic!
                    double baseFreq = 40.0 + throttle * 14.0 + accel * 34.0;
                    phaseBass    += 2.0 * System.Math.PI * baseFreq / SampleRate;
                    phaseMid     += 2.0 * System.Math.PI * (baseFreq * 2.01) / SampleRate;
                    phaseTurbine += 2.0 * System.Math.PI * (145.0 + accel * 210.0) / SampleRate;
                    phasePulse   += 2.0 * System.Math.PI * pulseHz / SampleRate;

                    float pulseMod = 0.72f + (0.14f + accel * 0.24f) * (float)System.Math.Sin(phasePulse);
                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                    // Low-passed jet thruster roar (cutoff opens brightly as acceleration rises!)
                    float cut = 0.015f + accel * 0.085f;
                    lpNoise += cut * (white - lpNoise);
                    bpNoise += 0.22f * ((white - lpNoise) - bpNoise);

                    float bass = (float)(System.Math.Sin(phaseBass) * 0.55 + System.Math.Sin(phaseMid) * 0.26);
                    float turbine = (float)System.Math.Sin(phaseTurbine) * (0.04f + accel * 0.09f);
                    float roar = lpNoise * (0.28f + accel * 0.95f) + bpNoise * (0.04f + accel * 0.22f);

                    float engGain = (0.14f + throttle * 0.14f + accel * 0.34f) * prox * pulseMod;
                    engSample = (bass * 0.62f + turbine + roar * 0.58f) * engGain;
                }
            }

            // Background fiery swoosh from airborne orange-plume missiles
            float mslSample = 0f;
            if (activeMsl > 0.1f)
            {
                if (rocketTrailClip is not null)
                {
                    mslSample = FilmAudioSampleBank.SampleLoopedEngine(rocketTrailClip, ref activeMslCursor, 1.05, SampleRate)
                              * System.Math.Min(0.28f, activeMsl * 0.032f);
                }
                else
                {
                    float w2 = (float)(rng.NextDouble() * 2.0 - 1.0);
                    mslLp += 0.08f * (w2 - mslLp);
                    float mGain = System.Math.Min(0.24f, activeMsl * 0.022f);
                    mslSample = mslLp * mGain;
                }
            }

            float gL = 0.5f * (1f - pan * 0.75f);
            float gR = 0.5f * (1f + pan * 0.75f);
            left[i]  += engSample * gL + mslSample * 0.5f;
            right[i] += engSample * gR + mslSample * 0.5f;
        }
    }

    private static void AddDoorServo(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? mechDir = FilmAudioSampleBank.ResolveMechanicalAudioDirectory();
        if (!string.IsNullOrWhiteSpace(mechDir))
        {
            float pitch = System.Math.Clamp(ev.PitchScale * 1.06f, 0.55f, 1.75f);
            if (FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate,
                    "heavy_locking_arm_door",
                    destStartSeconds: ev.TimeSeconds,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: System.Math.Min(2.10, System.Math.Max(0.40, (ev.DurationSeconds + 0.15) * pitch)),
                    gain: 0.82f * ev.Intensity,
                    pan: ev.Pan,
                    pitchScale: pitch,
                    fadeInSeconds: 0.015,
                    fadeOutSeconds: 0.10,
                    audioDirectory: mechDir))
                return;
        }

        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double ph = 0;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float env = MathF.Sin(f * MathF.PI);
            double freq = 260.0 + 180.0 * f;
            ph += 2.0 * System.Math.PI * freq / SampleRate;
            float grit = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.18f;
            float s = ((float)System.Math.Sin(ph) * 0.45f + (float)System.Math.Sin(ph * 3.0) * 0.18f + grit) * env * 0.18f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddMissileLaunch(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? isDir = FilmAudioSampleBank.ResolveInnerSphereWeaponsDirectory();
        string? clanDir = FilmAudioSampleBank.ResolveClanWeaponsDirectory();
        bool mixed = false;
        double clipDur = System.Math.Clamp(ev.DurationSeconds, 0.35, 1.85);
        if (!string.IsNullOrWhiteSpace(isDir))
        {
            string internalClip = rng.Next(2) == 0 ? "is_missile_launch_internal_01" : "is_missile_launch_internal_02";
            mixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                internalClip,
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(0.75, clipDur),
                gain: 0.65f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale,
                fadeInSeconds: 0.005,
                fadeOutSeconds: 0.12,
                audioDirectory: isDir);

            mixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "is_srm_salvo",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: clipDur,
                gain: 0.72f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale,
                fadeInSeconds: 0.008,
                fadeOutSeconds: 0.18,
                audioDirectory: isDir);
        }
        else if (!string.IsNullOrWhiteSpace(clanDir))
        {
            string atmClip = rng.Next(2) == 0 ? "clan_atm_launch_01" : "clan_atm_launch_02";
            mixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                atmClip,
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: clipDur,
                gain: 0.78f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale,
                fadeInSeconds: 0.008,
                fadeOutSeconds: 0.18,
                audioDirectory: clanDir);
        }
        if (mixed) return;

        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        float lp = 0f, hp = 0f;
        double ph = 0;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float env = MathF.Min(1f, f * 18f) * MathF.Pow(1f - f, 1.35f);

            // Ignition pop + rushing fiery rocket roar + slight downward Doppler whoosh!
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            float cutoff = (0.28f - 0.19f * f) * ev.PitchScale;
            lp += cutoff * (w - lp);
            hp = w - lp;

            ph += 2.0 * System.Math.PI * (190.0 * MathF.Exp(-f * 4.5f) + 55.0) * ev.PitchScale / SampleRate;
            float pop = (float)System.Math.Sin(ph) * MathF.Exp(-f * 16f) * 0.55f;
            float s = (pop + lp * 0.95f + hp * 0.22f * (1f - f)) * env * 0.30f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddPointDefenseShot(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? isDir = FilmAudioSampleBank.ResolveInnerSphereWeaponsDirectory();
        string? clanDir = FilmAudioSampleBank.ResolveClanWeaponsDirectory();
        double sliceDur = System.Math.Min(0.18, System.Math.Max(0.06, ev.DurationSeconds + 0.06));
        bool mixed = false;
        if (!string.IsNullOrWhiteSpace(isDir))
        {
            mixed = FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "is_small_xpulse_laser_fire",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: sliceDur,
                gain: 0.55f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale * 1.15f,
                fadeInSeconds: 0.003,
                fadeOutSeconds: 0.045,
                audioDirectory: isDir);
        }
        if (!mixed && !string.IsNullOrWhiteSpace(clanDir))
        {
            mixed = FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "clan_laser_short_zap",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: sliceDur,
                gain: 0.55f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale * 1.15f,
                fadeInSeconds: 0.003,
                fadeOutSeconds: 0.045,
                audioDirectory: clanDir);
        }
        if (mixed) return;

        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double ph = 0;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float env = MathF.Exp(-f * 7.5f);
            // Crisp sci-fi rapid autocannon/pulse laser chirp + snappy transient
            double freq = (980.0 * MathF.Exp(-f * 6.0f) + 210.0) * ev.PitchScale;
            ph += 2.0 * System.Math.PI * freq / SampleRate;
            float snap = (float)(rng.NextDouble() * 2.0 - 1.0) * MathF.Exp(-f * 20f) * 0.65f;
            float s = ((float)System.Math.Sin(ph) * 0.65f + snap) * env * 0.24f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddHellgunShot(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        if (FilmAudioSampleBank.TryMixGaussWeaponFire(
                left, right, SampleRate,
                isHeavyCapital: false,
                startSeconds: ev.TimeSeconds,
                gain: 0.82f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale,
                rng: rng))
            return;

        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double phSub = 0, phRail = 0;
        float lp = 0f;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float env = MathF.Exp(-f * 5.2f);

            // Heavy magnetic railgun punch (deep sub drop + metallic electromagnetic whip + arc snap)
            double fSub = (240.0 * MathF.Exp(-f * 10.0f) + 46.0) * ev.PitchScale;
            double fRail = (1650.0 * MathF.Exp(-f * 8.5f) + 340.0) * ev.PitchScale;
            phSub += 2.0 * System.Math.PI * fSub / SampleRate;
            phRail += 2.0 * System.Math.PI * fRail / SampleRate;

            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += 0.22f * (w - lp);
            float crack = (w - lp) * MathF.Exp(-f * 14f) * 0.75f;
            float s = ((float)System.Math.Sin(phSub) * 0.72f + (float)System.Math.Sin(phRail) * 0.28f * MathF.Exp(-f * 4f) + crack + lp * 0.35f)
                    * env * 0.42f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddGaussCrackle(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? clanDir = FilmAudioSampleBank.ResolveClanWeaponsDirectory();
        if (!string.IsNullOrWhiteSpace(clanDir))
        {
            double sliceDur = System.Math.Clamp(ev.DurationSeconds, 0.08, 0.45);
            bool mixed = FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "clan_ppc_arc_sweetener",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: sliceDur,
                gain: 0.52f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale,
                fadeInSeconds: 0.010,
                fadeOutSeconds: 0.045,
                audioDirectory: clanDir);
            if (!mixed)
            {
                mixed = FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate,
                    "clan_gauss_charge_hold_loop",
                    destStartSeconds: ev.TimeSeconds,
                    srcStartSeconds: 0.20,
                    srcDurationSeconds: sliceDur,
                    gain: 0.52f * ev.Intensity,
                    pan: ev.Pan,
                    pitchScale: ev.PitchScale,
                    fadeInSeconds: 0.010,
                    fadeOutSeconds: 0.045,
                    audioDirectory: clanDir);
            }
            if (mixed) return;
        }

        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double ph = 0;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float env = MathF.Sin(f * MathF.PI);
            // High-voltage electrical arc buzz + sporadic spark clicks
            ph += 2.0 * System.Math.PI * (120.0 * ev.PitchScale) / SampleRate;
            float buzz = MathF.Sign((float)System.Math.Sin(ph)) * 0.25f;
            float spark = (rng.NextDouble() < 0.08) ? (float)(rng.NextDouble() * 2.0 - 1.0) * 1.4f : 0f;
            float s = (buzz + spark) * env * 0.16f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddSpinalMacCharge(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? isDir = FilmAudioSampleBank.ResolveInnerSphereWeaponsDirectory();
        string? clanDir = FilmAudioSampleBank.ResolveClanWeaponsDirectory();
        bool wavMixed = false;
        double totalCharge = System.Math.Max(0.45, ev.DurationSeconds);
        if (!string.IsNullOrWhiteSpace(isDir))
        {
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "is_gauss_charge_start",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(1.06, totalCharge * 0.55),
                gain: 0.85f * ev.Intensity,
                pan: ev.Pan * 0.4f,
                pitchScale: ev.PitchScale,
                fadeInSeconds: 0.02,
                fadeOutSeconds: 0.14,
                audioDirectory: isDir);

            double holdCursor = System.Math.Min(0.85, totalCharge * 0.40);
            while (holdCursor < totalCharge - 0.10)
            {
                double rem = totalCharge - holdCursor;
                double chunk = System.Math.Min(1.65, rem + 0.08);
                wavMixed |= FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate,
                    "is_gauss_charge_hold_loop",
                    destStartSeconds: ev.TimeSeconds + holdCursor,
                    srcStartSeconds: 0.10,
                    srcDurationSeconds: chunk,
                    gain: 0.78f * ev.Intensity,
                    pan: ev.Pan * 0.3f,
                    pitchScale: ev.PitchScale,
                    fadeInSeconds: 0.08,
                    fadeOutSeconds: 0.14,
                    audioDirectory: isDir);
                holdCursor += System.Math.Max(0.45, chunk - 0.12);
            }

            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "is_system_activation_loop_01",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: totalCharge,
                gain: 0.48f * ev.Intensity,
                pan: 0f,
                pitchScale: ev.PitchScale,
                fadeInSeconds: 0.08,
                fadeOutSeconds: 0.15,
                audioDirectory: isDir);
        }
        if (!string.IsNullOrWhiteSpace(clanDir))
        {
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "clan_ppc_charge",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(2.27, totalCharge),
                gain: 0.72f * ev.Intensity,
                pan: ev.Pan * 0.3f,
                pitchScale: ev.PitchScale,
                fadeInSeconds: 0.04,
                fadeOutSeconds: 0.14,
                audioDirectory: clanDir);
        }
        if (wavMixed) return;

        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double ph1 = 0, ph2 = 0, ph3 = 0, phPulse = 0;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float rise = MathF.Pow(f, 1.45f);

            // Iconic rising multi-octave sci-fi capacitor charge whine + accelerating pulse + electric crackles!
            double f1 = 75.0 + rise * 520.0;
            double f2 = 152.0 + rise * 1240.0;
            double f3 = 310.0 + rise * 2350.0;
            double pulseHz = 4.0 + rise * 34.0;

            ph1 += 2.0 * System.Math.PI * f1 / SampleRate;
            ph2 += 2.0 * System.Math.PI * f2 / SampleRate;
            ph3 += 2.0 * System.Math.PI * f3 / SampleRate;
            phPulse += 2.0 * System.Math.PI * pulseHz / SampleRate;

            float mod = 0.65f + 0.35f * (float)System.Math.Sin(phPulse);
            float crackle = (rng.NextDouble() < 0.015 + rise * 0.07) ? (float)(rng.NextDouble() * 2.0 - 1.0) * (0.35f + rise * 0.65f) : 0f;
            float tone = (float)(System.Math.Sin(ph1) * 0.45 + System.Math.Sin(ph2) * 0.32 + System.Math.Sin(ph3) * 0.16);
            float env = MathF.Min(1f, f * 6f) * (0.20f + 0.80f * rise);
            float s = (tone * mod + crackle * 0.45f) * env * 0.56f * ev.Intensity;

            // Widens dramatically across stereo as charge peaks!
            left[idx]  += s * (gL * 0.7f + 0.3f);
            right[idx] += s * (gR * 0.7f + 0.3f);
        }
    }

    private static void AddSpinalMacBlast(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        bool wavMixed = FilmAudioSampleBank.TryMixGaussWeaponFire(
            left, right, SampleRate,
            isHeavyCapital: true,
            startSeconds: ev.TimeSeconds,
            gain: 1.05f * ev.Intensity,
            pan: ev.Pan,
            pitchScale: ev.PitchScale,
            rng: rng);
        string? expDir = FilmAudioSampleBank.ResolveExplosionsDirectory();
        if (!string.IsNullOrWhiteSpace(expDir))
        {
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "EXPLOSIONBIG1",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 2.31,
                gain: 0.75f * ev.Intensity,
                pan: ev.Pan * 0.5f,
                pitchScale: System.Math.Clamp(0.82f * ev.PitchScale, 0.5f, 1.5f),
                fadeInSeconds: 0.005,
                fadeOutSeconds: 0.25,
                audioDirectory: expDir);
        }
        if (wavMixed) return;

        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double phBoom = 0, phRing = 0, phHar = 0;
        float lp1 = 0f, lp2 = 0f;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;

            // 1. Earth-shattering seismic sub-bass drop (185 Hz -> 24 Hz!)
            double boomFreq = 165.0 * MathF.Exp(-f * 9.0f) + 26.0;
            phBoom += 2.0 * System.Math.PI * boomFreq / SampleRate;
            float subBoom = MathF.Tanh((float)System.Math.Sin(phBoom) * 2.1f) * MathF.Exp(-f * 2.4f);

            // 2. Relativistic magnetic whip-crack + shimmering plasma ring resonance!
            double ringFreq = 620.0 * MathF.Exp(-f * 3.8f) + 92.0;
            phRing += 2.0 * System.Math.PI * ringFreq / SampleRate;
            phHar  += 2.0 * System.Math.PI * (ringFreq * 2.49) / SampleRate;
            float ring = ((float)System.Math.Sin(phRing) * 0.55f + (float)System.Math.Sin(phHar) * 0.25f) * MathF.Exp(-f * 3.4f);

            // 3. Thunderous plasma shockwave roar (filtered white noise)
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            float cut = 0.42f * MathF.Exp(-f * 3.2f) + 0.03f;
            lp1 += cut * (w - lp1);
            lp2 += (cut * 0.5f) * (lp1 - lp2);
            float crack = w * MathF.Exp(-f * 26.0f) * 1.15f;
            float roar = (lp1 * 0.65f + lp2 * 0.75f) * MathF.Exp(-f * 2.1f);

            float attack = MathF.Min(1f, i / 120f);
            float s = (subBoom * 0.85f + ring * 0.48f + roar * 0.78f + crack) * attack * 0.95f * ev.Intensity;

            // Huge centered cinema impact with subtle stereo spread
            left[idx]  += s * (0.65f + 0.35f * gL);
            right[idx] += s * (0.65f + 0.35f * gR);
        }
    }

    private static void AddPowerDownSpool(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? isDir = FilmAudioSampleBank.ResolveInnerSphereWeaponsDirectory();
        string? clanDir = FilmAudioSampleBank.ResolveClanWeaponsDirectory();
        bool wavMixed = false;
        double dur = System.Math.Max(0.45, ev.DurationSeconds);
        if (!string.IsNullOrWhiteSpace(isDir))
        {
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "is_heavy_gauss_cooldown_tail",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(4.0, dur),
                gain: 0.72f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: System.Math.Clamp(0.76f * ev.PitchScale, 0.45f, 1.5f),
                fadeInSeconds: 0.04,
                fadeOutSeconds: 0.25,
                audioDirectory: isDir);

            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "is_rotary_minigun_tail",
                destStartSeconds: ev.TimeSeconds + 0.12,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(2.14, System.Math.Max(0.30, dur - 0.10)),
                gain: 0.58f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: System.Math.Clamp(0.72f * ev.PitchScale, 0.45f, 1.5f),
                fadeInSeconds: 0.04,
                fadeOutSeconds: 0.22,
                audioDirectory: isDir);
        }
        if (!string.IsNullOrWhiteSpace(clanDir))
        {
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "clan_beam_laser_tail",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(2.25, dur),
                gain: 0.65f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: System.Math.Clamp(0.80f * ev.PitchScale, 0.45f, 1.5f),
                fadeInSeconds: 0.03,
                fadeOutSeconds: 0.22,
                audioDirectory: clanDir);
        }
        if (wavMixed) return;

        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        double ph1 = 0, ph2 = 0, ph3 = 0;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            // Ominous descending multi-harmonic capital reactor turbine spool-down + breaker trip clunks!
            float drop = MathF.Pow(1f - f, 1.55f);
            double f1 = 22.0 + 185.0 * drop;
            double f2 = 44.0 + 460.0 * drop;
            double f3 = 88.0 + 980.0 * drop;
            ph1 += 2.0 * System.Math.PI * f1 / SampleRate;
            ph2 += 2.0 * System.Math.PI * f2 / SampleRate;
            ph3 += 2.0 * System.Math.PI * f3 / SampleRate;

            // Cascading heavy relay/breaker clunks at 18%, 45%, 72%
            float clunk = 0f;
            foreach (float cPos in new[] { 0.18f, 0.45f, 0.72f })
            {
                float d = f - cPos;
                if (d >= 0f && d < 0.04f)
                    clunk += (float)(rng.NextDouble() * 2.0 - 1.0) * MathF.Exp(-d * 140f) * 0.75f;
            }

            float env = MathF.Min(1f, f * 12f) * (1f - f * 0.85f);
            float tone = (float)(System.Math.Sin(ph1) * 0.55 + System.Math.Sin(ph2) * 0.30 + System.Math.Sin(ph3) * 0.14);
            float s = (tone * 0.55f + clunk * 0.55f) * env * 0.62f * ev.Intensity;
            left[idx] += s;
            right[idx] += s;
        }
    }

    private static void AddPowerFlickerBuzz(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? clanDir = FilmAudioSampleBank.ResolveClanWeaponsDirectory();
        string? expDir = FilmAudioSampleBank.ResolveExplosionsDirectory();
        bool wavMixed = false;
        if (!string.IsNullOrWhiteSpace(clanDir))
        {
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "clan_ppc_arc_sweetener",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(0.85, System.Math.Max(0.12, ev.DurationSeconds)),
                gain: 0.62f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale,
                fadeInSeconds: 0.012,
                fadeOutSeconds: 0.06,
                audioDirectory: clanDir);
        }
        if (!string.IsNullOrWhiteSpace(expDir))
        {
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "EXPLOSIONSPARKS1",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(0.45, System.Math.Max(0.12, ev.DurationSeconds)),
                gain: 0.45f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale,
                fadeInSeconds: 0.010,
                fadeOutSeconds: 0.06,
                audioDirectory: expDir);
        }
        if (wavMixed) return;

        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double ph = 0;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float env = MathF.Sin(f * MathF.PI);
            ph += 2.0 * System.Math.PI * (120.0 * ev.PitchScale) / SampleRate;
            float buzz = MathF.Sign((float)System.Math.Sin(ph)) * 0.35f;
            float snap = rng.NextDouble() < 0.09 ? (float)(rng.NextDouble() * 2.0 - 1.0) * 1.1f : 0f;
            float s = (buzz + snap) * env * 0.24f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddHullImpactHit(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? mechDir = FilmAudioSampleBank.ResolveMechanicalAudioDirectory();
        string? expDir = FilmAudioSampleBank.ResolveExplosionsDirectory();
        string? impactsDir = FilmAudioSampleBank.ResolveImpactsAudioDirectory();
        bool wavMixed = false;
        if (!string.IsNullOrWhiteSpace(impactsDir))
        {
            string hitClip = $"hull_impact_0{rng.Next(3) + 1}";
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                hitClip,
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 1.05,
                gain: 0.78f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: System.Math.Clamp(ev.PitchScale, 0.6f, 1.7f),
                fadeInSeconds: 0.004,
                fadeOutSeconds: 0.14,
                audioDirectory: impactsDir);
        }
        if (!string.IsNullOrWhiteSpace(mechDir))
        {
            string clip = FilmAudioSampleBank.HullMetalCrunchSamples[rng.Next(FilmAudioSampleBank.HullMetalCrunchSamples.Length)];
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                clip,
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.35,
                srcDurationSeconds: 0.78,
                gain: 0.72f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: System.Math.Clamp(ev.PitchScale * 1.08f, 0.6f, 1.7f),
                fadeInSeconds: 0.008,
                fadeOutSeconds: 0.18,
                audioDirectory: mechDir);
        }
        if (!string.IsNullOrWhiteSpace(expDir))
        {
            string smlClip = FilmAudioSampleBank.SmallExplosionSamples[rng.Next(FilmAudioSampleBank.SmallExplosionSamples.Length)];
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                smlClip,
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 0.55,
                gain: 0.72f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: System.Math.Clamp(ev.PitchScale * 1.05f, 0.6f, 1.7f),
                fadeInSeconds: 0.005,
                fadeOutSeconds: 0.14,
                audioDirectory: expDir);
        }
        if (wavMixed) return;

        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double phLow = 0, phMetal = 0;
        float lp = 0f;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            double fLow = (160.0 * MathF.Exp(-f * 9.0f) + 38.0) * ev.PitchScale;
            phLow += 2.0 * System.Math.PI * fLow / SampleRate;
            phMetal += 2.0 * System.Math.PI * (420.0 * ev.PitchScale) / SampleRate;

            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (0.28f * MathF.Exp(-f * 4.0f) + 0.04f) * (w - lp);
            float crunch = (w - lp) * MathF.Exp(-f * 14.0f) * 0.90f;
            float thud = (float)System.Math.Sin(phLow) * MathF.Exp(-f * 5.0f) * 0.85f;
            float ring = (float)System.Math.Sin(phMetal) * MathF.Exp(-f * 8.0f) * 0.22f;
            float s = (thud + crunch + lp * 0.55f + ring) * 0.62f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddHullBreachDecompression(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? clanDir = FilmAudioSampleBank.ResolveClanWeaponsDirectory();
        string? mechDir = FilmAudioSampleBank.ResolveMechanicalAudioDirectory();
        bool wavMixed = false;
        double dur = System.Math.Max(0.35, ev.DurationSeconds);
        if (!string.IsNullOrWhiteSpace(clanDir))
        {
            float jetPitch = System.Math.Clamp(ev.PitchScale * 1.28f, 0.70f, 1.85f);
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "clan_flamer_loop",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(2.07, dur * jetPitch),
                gain: 0.82f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: jetPitch,
                fadeInSeconds: 0.015,
                fadeOutSeconds: 0.14,
                audioDirectory: clanDir);

            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "clan_flamer_tail",
                destStartSeconds: ev.TimeSeconds + System.Math.Max(0.10, dur - 0.30),
                srcStartSeconds: 0.0,
                srcDurationSeconds: 0.32,
                gain: 0.65f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: jetPitch,
                fadeInSeconds: 0.012,
                fadeOutSeconds: 0.08,
                audioDirectory: clanDir);
        }
        if (!string.IsNullOrWhiteSpace(mechDir))
        {
            string crunchClip = FilmAudioSampleBank.HullMetalCrunchSamples[rng.Next(FilmAudioSampleBank.HullMetalCrunchSamples.Length)];
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                crunchClip,
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.10,
                srcDurationSeconds: System.Math.Min(0.55, dur),
                gain: 0.65f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: System.Math.Clamp(ev.PitchScale * 1.12f, 0.6f, 1.7f),
                fadeInSeconds: 0.008,
                fadeOutSeconds: 0.14,
                audioDirectory: mechDir);
        }
        if (wavMixed) return;

        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        float lp = 0f, bp = 0f;
        double phTear = 0;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float env = MathF.Min(1f, f * 22f) * MathF.Pow(1f - f, 1.35f);

            // Violent pressurized vacuum decompression hiss + high-frequency escaping air jet + brief metal rip!
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            float cut = 0.08f + 0.35f * (1f - f);
            lp += cut * (w - lp);
            bp += 0.32f * ((w - lp) - bp);

            phTear += 2.0 * System.Math.PI * (340.0 + 480.0 * MathF.Exp(-f * 12.0f)) * ev.PitchScale / SampleRate;
            float tear = (float)System.Math.Sin(phTear) * MathF.Exp(-f * 11.0f) * 0.38f;
            float s = (bp * 0.85f + lp * 0.45f + tear) * env * 0.56f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddMetalShearSnap(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? mechDir = FilmAudioSampleBank.ResolveMechanicalAudioDirectory();
        bool wavMixed = false;
        if (!string.IsNullOrWhiteSpace(mechDir))
        {
            string clip = FilmAudioSampleBank.HullMetalCrunchSamples[rng.Next(FilmAudioSampleBank.HullMetalCrunchSamples.Length)];
            wavMixed = FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                clip,
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(4.5, System.Math.Max(1.6, ev.DurationSeconds + 0.5)),
                gain: 1.25f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale,
                fadeInSeconds: 0.015,
                fadeOutSeconds: 0.28,
                audioDirectory: mechDir);
        }
        if (wavMixed) return;

        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double phGroan = 0, phRip = 0;
        float lp = 0f;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;

            // Deep metallic bulkhead groan -> violent catastrophic structural snap & ripping steel!
            double fGroan = (95.0 + 75.0 * MathF.Sin(f * 9.0f)) * ev.PitchScale;
            double fRip = (290.0 * MathF.Exp(-f * 3.5f) + 65.0) * ev.PitchScale;
            phGroan += 2.0 * System.Math.PI * fGroan / SampleRate;
            phRip   += 2.0 * System.Math.PI * fRip / SampleRate;

            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += 0.16f * (w - lp);
            float groan = MathF.Tanh((float)(System.Math.Sin(phGroan) * 1.9 + System.Math.Sin(phRip) * 0.8)) * MathF.Exp(-f * 2.0f);
            float snap = w * MathF.Exp(-MathF.Abs(f - 0.18f) * 48.0f) * 1.1f;
            float s = (groan * 0.52f + snap * 0.72f + lp * 0.45f * MathF.Exp(-f * 2.4f)) * 0.68f * ev.Intensity;
            left[idx] += s * (0.45f + 0.55f * gL);
            right[idx] += s * (0.45f + 0.55f * gR);
        }
    }

    private static void AddSecondaryExplosion(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        if (FilmAudioSampleBank.TryMixChainedExplosions(
                left, right, SampleRate,
                ExplosionChainStyle.SmallChain,
                ev.TimeSeconds,
                ev.DurationSeconds,
                0.92f * ev.Intensity,
                ev.Pan,
                ev.PitchScale,
                rng))
            return;

        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double ph = 0;
        float lp = 0f;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            double freq = (135.0 * MathF.Exp(-f * 7.5f) + 28.0) * ev.PitchScale;
            ph += 2.0 * System.Math.PI * freq / SampleRate;
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (0.30f * MathF.Exp(-f * 3.5f) + 0.025f) * (w - lp);
            float boom = MathF.Tanh((float)System.Math.Sin(ph) * 1.8f) * MathF.Exp(-f * 3.8f);
            float crack = w * MathF.Exp(-f * 22.0f) * 0.85f;
            float s = (boom * 0.68f + lp * 0.85f * MathF.Exp(-f * 2.3f) + crack) * 0.65f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddReactorOverloadAlarm(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? uiDir = FilmAudioSampleBank.ResolveCockpitUiAudioDirectory();
        string? fsDir = FilmAudioSampleBank.ResolveFreesoundDirectory();
        string? isDir = FilmAudioSampleBank.ResolveInnerSphereWeaponsDirectory();
        bool wavMixed = false;
        double dur = System.Math.Max(0.45, ev.DurationSeconds);
        if (!string.IsNullOrWhiteSpace(uiDir))
        {
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "alarm_danger_loop",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(0.46, dur),
                gain: 0.85f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: System.Math.Clamp(ev.PitchScale * 0.92f, 0.55f, 1.6f),
                fadeInSeconds: 0.015,
                fadeOutSeconds: 0.08,
                audioDirectory: uiDir);

            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "alarm_danger",
                destStartSeconds: ev.TimeSeconds + 0.18,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 0.21,
                gain: 0.80f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale,
                fadeInSeconds: 0.01,
                fadeOutSeconds: 0.05,
                audioDirectory: uiDir);
        }
        if (!wavMixed && !string.IsNullOrWhiteSpace(fsDir))
        {
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "missile_warning_882940",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(3.2, dur),
                gain: 0.68f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: System.Math.Clamp(ev.PitchScale * 0.88f, 0.55f, 1.6f),
                fadeInSeconds: 0.04,
                fadeOutSeconds: 0.16,
                audioDirectory: fsDir);
        }
        if (!string.IsNullOrWhiteSpace(isDir))
        {
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "is_system_activation_loop_01",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(5.5, dur),
                gain: 0.58f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale,
                fadeInSeconds: 0.05,
                fadeOutSeconds: 0.18,
                audioDirectory: isDir);

            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "is_gauss_charge_hold_loop",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.05,
                srcDurationSeconds: System.Math.Min(1.90, dur),
                gain: 0.52f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale,
                fadeInSeconds: 0.04,
                fadeOutSeconds: 0.16,
                audioDirectory: isDir);
        }
        if (wavMixed) return;

        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        double phCore = 0, phAlarm = 0, phPulse = 0;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float rise = MathF.Pow(f, 1.35f);
            // Unstable rising containment rumble + accelerating critical klaxon throb!
            phCore  += 2.0 * System.Math.PI * (52.0 + 340.0 * rise) / SampleRate;
            phAlarm += 2.0 * System.Math.PI * (440.0 + 520.0 * rise) / SampleRate;
            phPulse += 2.0 * System.Math.PI * (3.2 + 16.0 * rise) / SampleRate;

            float pulse = 0.5f + 0.5f * (float)System.Math.Sin(phPulse);
            float rumble = (float)System.Math.Sin(phCore) * 0.55f + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.14f * rise;
            float klaxon = (float)System.Math.Sin(phAlarm) * pulse * (0.18f + 0.28f * rise);
            float s = (rumble + klaxon) * (0.25f + 0.75f * rise) * 0.60f * ev.Intensity;
            left[idx] += s;
            right[idx] += s;
        }
    }

    private static void AddReactorBreachDetonation(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        bool wavMixed = FilmAudioSampleBank.TryMixChainedExplosions(
            left, right, SampleRate,
            ExplosionChainStyle.CataclysmChain,
            ev.TimeSeconds,
            ev.DurationSeconds,
            1.15f * ev.Intensity,
            ev.Pan,
            System.Math.Clamp(ev.PitchScale * 0.88f, 0.55f, 1.55f),
            rng);
        if (wavMixed)
        {
            string? mechDir = FilmAudioSampleBank.ResolveMechanicalAudioDirectory();
            if (!string.IsNullOrWhiteSpace(mechDir))
            {
                string crunchClip = FilmAudioSampleBank.HullMetalCrunchSamples[rng.Next(FilmAudioSampleBank.HullMetalCrunchSamples.Length)];
                FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate,
                    crunchClip,
                    destStartSeconds: ev.TimeSeconds + 0.12,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: System.Math.Min(4.5, ev.DurationSeconds),
                    gain: 0.78f * ev.Intensity,
                    pan: ev.Pan,
                    pitchScale: 0.82f,
                    fadeInSeconds: 0.03,
                    fadeOutSeconds: 0.35,
                    audioDirectory: mechDir);
            }

            string? expDir = FilmAudioSampleBank.ResolveExplosionsDirectory();
            if (!string.IsNullOrWhiteSpace(expDir))
            {
                FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate,
                    "reactor_core_detonation_01",
                    destStartSeconds: ev.TimeSeconds,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: System.Math.Min(5.8, System.Math.Max(1.8, ev.DurationSeconds)),
                    gain: 0.90f * ev.Intensity,
                    pan: ev.Pan,
                    pitchScale: System.Math.Clamp(ev.PitchScale * 0.94f, 0.55f, 1.45f),
                    fadeInSeconds: 0.01,
                    fadeOutSeconds: 0.40,
                    audioDirectory: expDir);

                FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate,
                    "reactor_rolling_explosion",
                    destStartSeconds: ev.TimeSeconds + 0.18,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: System.Math.Min(3.94, System.Math.Max(1.2, ev.DurationSeconds)),
                    gain: 0.78f * ev.Intensity,
                    pan: ev.Pan * 0.5f,
                    pitchScale: System.Math.Clamp(ev.PitchScale * 0.92f, 0.55f, 1.45f),
                    fadeInSeconds: 0.03,
                    fadeOutSeconds: 0.35,
                    audioDirectory: expDir);
            }

            FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "explosion_distant_324277",
                destStartSeconds: ev.TimeSeconds + 0.15,
                srcStartSeconds: 0.10,
                srcDurationSeconds: System.Math.Min(4.2, ev.DurationSeconds),
                gain: 0.80f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: 0.90f,
                fadeInSeconds: 0.03,
                fadeOutSeconds: 0.35);
            return;
        }

        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        double phSub = 0, phShock = 0;
        float lp1 = 0f, lp2 = 0f;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;

            // Monumental multi-stage thermonuclear reactor annihilation!
            double fSub = 190.0 * MathF.Exp(-f * 7.0f) + 21.0;
            double fShock = 480.0 * MathF.Exp(-f * 5.0f) + 52.0;
            phSub   += 2.0 * System.Math.PI * fSub / SampleRate;
            phShock += 2.0 * System.Math.PI * fShock / SampleRate;

            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            float cut = 0.45f * MathF.Exp(-f * 2.6f) + 0.022f;
            lp1 += cut * (w - lp1);
            lp2 += (cut * 0.45f) * (lp1 - lp2);

            float sub = MathF.Tanh((float)System.Math.Sin(phSub) * 2.6f) * MathF.Exp(-f * 1.9f);
            float shock = (float)System.Math.Sin(phShock) * MathF.Exp(-f * 3.2f) * 0.42f;
            float blastCrack = w * MathF.Exp(-f * 18.0f) * 1.25f;
            float fireball = (lp1 * 0.65f + lp2 * 0.90f) * MathF.Exp(-f * 1.55f);
            // Secondary rattling shrapnel pops in the debris tail
            float shrapnel = (f > 0.12f && rng.NextDouble() < 0.008) ? (float)(rng.NextDouble() * 2.0 - 1.0) * 0.55f * (1f - f) : 0f;

            float s = (sub * 0.95f + shock + fireball * 0.92f + blastCrack + shrapnel) * 1.05f * ev.Intensity;
            left[idx] += s;
            right[idx] += s;
        }
    }

    private static void AddCanopySealServo(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? mechDir = FilmAudioSampleBank.ResolveMechanicalAudioDirectory();
        if (!string.IsNullOrWhiteSpace(mechDir))
        {
            if (FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate,
                    "cockpit_pod_open",
                    destStartSeconds: ev.TimeSeconds,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: System.Math.Min(2.15, System.Math.Max(0.45, ev.DurationSeconds)),
                    gain: 0.92f * ev.Intensity,
                    pan: ev.Pan,
                    pitchScale: System.Math.Clamp(ev.PitchScale, 0.70f, 1.75f),
                    fadeInSeconds: 0.015,
                    fadeOutSeconds: 0.12,
                    audioDirectory: mechDir))
                return;

            float pitch = System.Math.Clamp(ev.PitchScale * 1.28f, 0.75f, 1.80f);
            if (FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate,
                    "landing_gear_deploy",
                    destStartSeconds: ev.TimeSeconds,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: System.Math.Min(2.61, System.Math.Max(0.55, ev.DurationSeconds * pitch)),
                    gain: 0.86f * ev.Intensity,
                    pan: ev.Pan,
                    pitchScale: pitch,
                    fadeInSeconds: 0.02,
                    fadeOutSeconds: 0.12,
                    audioDirectory: mechDir))
                return;
        }

        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double ph = 0, phLatch = 0;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float s = 0f;
            if (f < 0.86f)
            {
                float u = f / 0.86f;
                ph += 2.0 * System.Math.PI * (340.0 - 95.0 * u) / SampleRate;
                float env = MathF.Sin(u * MathF.PI);
                float hiss = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.08f;
                s = ((float)System.Math.Sin(ph) * 0.42f + (float)System.Math.Sin(ph * 2.0) * 0.18f + hiss) * env * 0.24f;
            }
            else
            {
                // Crisp pneumatic canopy lock clunk & pressure seal!
                float u = (f - 0.86f) / 0.14f;
                phLatch += 2.0 * System.Math.PI * (140.0 * MathF.Exp(-u * 6.0f) + 65.0) / SampleRate;
                float clunk = (float)System.Math.Sin(phLatch) * MathF.Exp(-u * 9.0f) * 0.55f;
                float hiss = (float)(rng.NextDouble() * 2.0 - 1.0) * MathF.Exp(-u * 5.0f) * 0.22f;
                s = clunk + hiss;
            }
            s *= ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddJetAfterburnerIgnite(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? clanDir = FilmAudioSampleBank.ResolveClanWeaponsDirectory();
        string? engDir = FilmAudioSampleBank.ResolveAircraftEnginesDirectory();
        bool wavMixed = false;
        if (!string.IsNullOrWhiteSpace(clanDir))
        {
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "clan_torpedo_heavy_missile_launch",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(1.25, System.Math.Max(0.35, ev.DurationSeconds)),
                gain: 0.82f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: System.Math.Clamp(ev.PitchScale * 0.92f, 0.55f, 1.65f),
                fadeInSeconds: 0.010,
                fadeOutSeconds: 0.18,
                audioDirectory: clanDir);
        }
        if (!string.IsNullOrWhiteSpace(engDir))
        {
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "FLYBYXW",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.35,
                srcDurationSeconds: System.Math.Min(1.10, System.Math.Max(0.35, ev.DurationSeconds)),
                gain: 0.78f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: System.Math.Clamp(ev.PitchScale * 0.88f, 0.55f, 1.65f),
                fadeInSeconds: 0.015,
                fadeOutSeconds: 0.18,
                audioDirectory: engDir);
        }
        if (wavMixed) return;

        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double phBoom = 0;
        float lp = 0f;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            // Iconic F-16 burner-light "WHUMP!" ignition shock + roaring broadband surge
            phBoom += 2.0 * System.Math.PI * (125.0 * MathF.Exp(-f * 9.0f) + 34.0) / SampleRate;
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (0.28f * MathF.Exp(-f * 2.5f) + 0.06f) * (w - lp);
            float thump = MathF.Tanh((float)System.Math.Sin(phBoom) * 2.2f) * MathF.Exp(-f * 4.5f) * 0.78f;
            float roar = lp * MathF.Pow(f, 0.25f) * MathF.Exp(-f * 1.4f) * 0.85f;
            float s = (thump + roar) * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddGearAndWingFoldServo(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? mechDir = FilmAudioSampleBank.ResolveMechanicalAudioDirectory();
        if (!string.IsNullOrWhiteSpace(mechDir))
        {
            float pitch = System.Math.Clamp(ev.PitchScale <= 0f ? 1f : ev.PitchScale, 0.55f, 1.75f);
            if (FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate,
                    "landing_gear_retract",
                    destStartSeconds: ev.TimeSeconds,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: System.Math.Min(2.55, System.Math.Max(0.45, ev.DurationSeconds * pitch)),
                    gain: 0.92f * ev.Intensity,
                    pan: ev.Pan,
                    pitchScale: pitch,
                    fadeInSeconds: 0.02,
                    fadeOutSeconds: 0.14,
                    audioDirectory: mechDir))
                return;
        }

        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double ph1 = 0, ph2 = 0;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            ph1 += 2.0 * System.Math.PI * (190.0 + 165.0 * MathF.Sin(f * MathF.PI)) / SampleRate;
            ph2 += 2.0 * System.Math.PI * (420.0 + 110.0 * f) / SampleRate;
            float env = MathF.Sin(f * MathF.PI);
            float motor = ((float)System.Math.Sin(ph1) * 0.45f + (float)System.Math.Sin(ph2) * 0.22f) * env * 0.26f;
            // Heavy wing-lock mechanical thud at end of travel (f = 0.88)
            float lockThud = f > 0.86f ? (float)(rng.NextDouble() * 2.0 - 1.0) * MathF.Exp(-(f - 0.86f) * 45.0f) * 0.42f : 0f;
            float s = (motor + lockThud) * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddGau20CannonBurst(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? isDir = FilmAudioSampleBank.ResolveInnerSphereWeaponsDirectory();
        if (!string.IsNullOrWhiteSpace(isDir))
        {
            bool mixed = FilmAudioSampleBank.TryMixLoopedBurstWithTail(
                left, right, SampleRate,
                "is_rotary_minigun_start",
                "is_rotary_minigun_loop",
                "is_rotary_minigun_tail",
                ev.TimeSeconds,
                ev.DurationSeconds,
                0.92f * ev.Intensity,
                ev.Pan,
                ev.PitchScale,
                isDir);
            if (mixed)
            {
                FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate,
                    "is_rac5_fire",
                    destStartSeconds: ev.TimeSeconds,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: System.Math.Min(1.13, ev.DurationSeconds),
                    gain: 0.48f * ev.Intensity,
                    pan: ev.Pan,
                    pitchScale: ev.PitchScale * 1.05f,
                    fadeInSeconds: 0.010,
                    fadeOutSeconds: 0.14,
                    audioDirectory: isDir);
                return;
            }
        }

        // Signature F-16 M61A1 / GAU-20 Vulcan 6000 RPM (100 Hz) brutal "BRRRRRRT" rotary cannon burst!
        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double phGun = 0, phHarm = 0, phSub = 0;
        float lp = 0f;
        double fireRateHz = 96.0 * ev.PitchScale;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float env = System.Math.Min(1f, f * 24f) * System.Math.Min(1f, (1f - f) * 14f);

            phGun  += 2.0 * System.Math.PI * fireRateHz / SampleRate;
            phHarm += 2.0 * System.Math.PI * (fireRateHz * 3.01) / SampleRate;
            phSub  += 2.0 * System.Math.PI * (fireRateHz * 0.5) / SampleRate;

            // Sharp asymmetric rotary impulse sawtooth + supersonic muzzle crack noise
            float cycle = (float)((phGun / (2.0 * System.Math.PI)) % 1.0);
            float pulse = MathF.Exp(-cycle * 5.5f);
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += 0.34f * (w - lp);

            float brrrt = MathF.Tanh((pulse * 1.4f + (float)System.Math.Sin(phHarm) * 0.35f + (float)System.Math.Sin(phSub) * 0.45f) * 1.8f);
            float muzzleCrack = lp * (0.45f + 0.85f * pulse);
            float s = (brrrt * 0.58f + muzzleCrack * 0.54f) * env * 0.72f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddSonicFlybyWhoosh(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        if (FilmAudioSampleBank.TryMixEngineFlyby(
                left, right, SampleRate,
                ev.EngineProfile,
                ev.Prefer3DStereoFlyby,
                ev.TimeSeconds,
                ev.DurationSeconds,
                ev.Intensity,
                ev.Pan,
                ev.PitchScale))
            return;

        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        float lp = 0f;
        double ph = 0;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            // Dramatic stereo pan sweep left->right + Doppler pitch drop!
            float pan = -0.85f + 1.70f * f;
            GetPanGains(pan, out float gL, out float gR);
            float doppler = 1.45f - 0.85f * f;
            ph += 2.0 * System.Math.PI * (240.0 * doppler) / SampleRate;
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (0.04f + 0.24f * MathF.Sin(f * MathF.PI)) * (w - lp);
            float env = MathF.Pow(MathF.Sin(f * MathF.PI), 1.4f);
            float s = (lp * 0.85f + (float)System.Math.Sin(ph) * 0.18f) * env * 0.65f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddHeadlightRelayClick(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? uiDir = FilmAudioSampleBank.ResolveCockpitUiAudioDirectory();
        if (!string.IsNullOrWhiteSpace(uiDir))
        {
            bool uiMixed = FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "switch_relay_click",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 0.02,
                gain: 0.95f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: System.Math.Clamp(ev.PitchScale, 0.75f, 1.8f),
                fadeInSeconds: 0.001,
                fadeOutSeconds: 0.004,
                audioDirectory: uiDir);

            uiMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "switch_button_01",
                destStartSeconds: ev.TimeSeconds + 0.015,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 0.12,
                gain: 0.85f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: System.Math.Clamp(ev.PitchScale * 1.05f, 0.75f, 1.8f),
                fadeInSeconds: 0.002,
                fadeOutSeconds: 0.02,
                audioDirectory: uiDir);

            if (uiMixed) return;
        }

        string? clanDir = FilmAudioSampleBank.ResolveClanWeaponsDirectory();
        if (!string.IsNullOrWhiteSpace(clanDir) &&
            FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "clan_weapon_reload_01",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(0.28, System.Math.Max(0.08, ev.DurationSeconds)),
                gain: 0.72f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: System.Math.Clamp(ev.PitchScale * 1.45f, 0.80f, 2.0f),
                fadeInSeconds: 0.004,
                fadeOutSeconds: 0.04,
                audioDirectory: clanDir))
            return;

        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double ph = 0;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            // Heavy military toggle clack transient + rising high-voltage xenon/LED ballast hum
            float click = MathF.Exp(-f * 65f) * ((float)(rng.NextDouble() * 2.0 - 1.0) * 0.65f + MathF.Sin(f * 180f) * 0.55f);
            ph += 2.0 * System.Math.PI * (340.0 + 480.0 * f) / SampleRate;
            float hum = (float)System.Math.Sin(ph) * MathF.Sin(f * MathF.PI) * 0.14f;
            float s = (click * 0.65f + hum) * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddDieselEngineRevSurge(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? vehDir = FilmAudioSampleBank.ResolveVehiclesAudioDirectory();
        if (!string.IsNullOrWhiteSpace(vehDir))
        {
            bool wavMixed = FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "wheeled_vehicle_engine_start",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(1.77, System.Math.Max(0.45, ev.DurationSeconds)),
                gain: 1.55f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: System.Math.Clamp(ev.PitchScale, 0.65f, 1.65f),
                fadeInSeconds: 0.02,
                fadeOutSeconds: 0.16,
                audioDirectory: vehDir);

            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "wheeled_vehicle_engine_loop",
                destStartSeconds: ev.TimeSeconds + 0.18,
                srcStartSeconds: 0.25,
                srcDurationSeconds: System.Math.Min(1.80, System.Math.Max(0.35, ev.DurationSeconds - 0.15)),
                gain: 1.35f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: System.Math.Clamp(ev.PitchScale * 1.22f, 0.65f, 1.75f),
                fadeInSeconds: 0.05,
                fadeOutSeconds: 0.18,
                audioDirectory: vehDir);

            if (wavMixed) return;
        }

        // Fallback procedural armored V12 turbo-diesel bark & exhaust roar as the Partisan launches
        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double ph1 = 0, ph2 = 0, phTurbo = 0;
        float lp = 0f;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float env = MathF.Min(1f, f * 12f) * MathF.Pow(1f - f, 0.72f);
            double revFreq = (34.0 + 68.0 * MathF.Sin(f * MathF.PI * 0.85f)) * ev.PitchScale;
            ph1 += 2.0 * System.Math.PI * revFreq / SampleRate;
            ph2 += 2.0 * System.Math.PI * (revFreq * 1.50) / SampleRate;
            phTurbo += 2.0 * System.Math.PI * (950.0 + 1350.0 * f) / SampleRate;

            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (0.045f + 0.085f * MathF.Sin(f * MathF.PI)) * (w - lp);
            float bark = MathF.Tanh(((float)System.Math.Sin(ph1) * 0.95f + (float)System.Math.Sin(ph2) * 0.65f + (float)System.Math.Sin(ph1 * 3.0) * 0.35f) * 2.2f);
            float turbo = (float)System.Math.Sin(phTurbo) * 0.09f * f;
            float s = (bark * 0.62f + lp * 0.68f + turbo) * env * 0.82f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddTireCornerChirp(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double ph1 = 0, ph2 = 0;
        float lp = 0f;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float env = MathF.Pow(MathF.Sin(f * MathF.PI), 0.7f);
            float wobble = MathF.Sin(f * 38f) * 65f;
            double f1 = (1080.0 + wobble - 140.0 * f) * ev.PitchScale;
            double f2 = (1490.0 - wobble * 0.7 - 190.0 * f) * ev.PitchScale;
            ph1 += 2.0 * System.Math.PI * f1 / SampleRate;
            ph2 += 2.0 * System.Math.PI * f2 / SampleRate;

            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += 0.22f * (w - lp);
            float chirp = MathF.Tanh(((float)System.Math.Sin(ph1) * 0.6f + (float)System.Math.Sin(ph2) * 0.45f) * 1.4f);
            float s = (chirp * 0.36f + (w - lp) * 0.28f) * env * 0.56f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddTireScreechBrakeHalt(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        // Dramatic multi-harmonic screeching locked tires + asphalt grit roar + pneumatic air-brake PSSSHHH!
        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double ph1 = 0, ph2 = 0, ph3 = 0, phLow = 0;
        float lp = 0f, hp = 0f;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;

            // Tire screech phase occupies 0.00..0.76, followed by heavy suspension thud + pneumatic air-brake release (0.72..1.00)!
            float screechEnv = f < 0.78f
                ? MathF.Min(1f, f * 14f) * MathF.Pow(1f - (f / 0.78f), 0.35f)
                : 0f;
            float flutter = 0.78f + 0.22f * MathF.Sin(f * 95f) * MathF.Cos(f * 41f);

            // Pitch droops slightly as vehicle decelerates into full lock
            float droop = 1.0f - 0.30f * f;
            double f1 = (940.0 * droop + MathF.Sin(f * 52f) * 48f) * ev.PitchScale;
            double f2 = (1385.0 * droop - MathF.Sin(f * 67f) * 55f) * ev.PitchScale;
            double f3 = (1960.0 * droop + MathF.Cos(f * 83f) * 60f) * ev.PitchScale;
            ph1 += 2.0 * System.Math.PI * f1 / SampleRate;
            ph2 += 2.0 * System.Math.PI * f2 / SampleRate;
            ph3 += 2.0 * System.Math.PI * f3 / SampleRate;
            phLow += 2.0 * System.Math.PI * (64.0 * droop) / SampleRate;

            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += 0.14f * (w - lp);
            hp = w - lp;

            // Resonant rubber squeal + coarse asphalt skid noise
            float squeal = MathF.Tanh((
                (float)System.Math.Sin(ph1) * 0.55f +
                (float)System.Math.Sin(ph2) * 0.45f +
                (float)System.Math.Sin(ph3) * 0.30f) * 1.55f) * flutter;
            float skidNoise = (lp * 0.65f + hp * 0.42f + (float)System.Math.Sin(phLow) * 0.30f);

            // Pneumatic air-brake hiss ("PSSSHHH!") & heavy suspension rebound clunk as the 6x6 stops dead!
            float brakeHiss = 0f;
            if (f >= 0.70f)
            {
                float bf = (f - 0.70f) / 0.30f;
                float bEnv = MathF.Min(1f, bf * 14f) * MathF.Exp(-bf * 4.2f);
                brakeHiss = hp * bEnv * 0.72f + (float)System.Math.Sin(phLow) * MathF.Exp(-bf * 22f) * 0.45f;
            }

            float s = ((squeal * 0.50f + skidNoise * 0.42f) * screechEnv + brakeHiss) * 0.85f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddRadarTrackPing(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? uiDir = FilmAudioSampleBank.ResolveCockpitUiAudioDirectory();
        if (!string.IsNullOrWhiteSpace(uiDir))
        {
            bool uiMixed = FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "target_track_ping",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 0.06,
                gain: 1.15f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: System.Math.Clamp(ev.PitchScale, 0.70f, 1.8f),
                fadeInSeconds: 0.002,
                fadeOutSeconds: 0.015,
                audioDirectory: uiDir);

            uiMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "target_lock_tone",
                destStartSeconds: ev.TimeSeconds + 0.06,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 0.27,
                gain: 1.15f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: System.Math.Clamp(ev.PitchScale, 0.70f, 1.8f),
                fadeInSeconds: 0.004,
                fadeOutSeconds: 0.04,
                audioDirectory: uiDir);

            if (uiMixed) return;
        }

        string? fsDir = FilmAudioSampleBank.ResolveFreesoundDirectory();
        if (!string.IsNullOrWhiteSpace(fsDir) &&
            FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "missile_warning_882940",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(0.38, System.Math.Max(0.14, ev.DurationSeconds)),
                gain: 1.10f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: System.Math.Clamp(ev.PitchScale * 1.18f, 0.70f, 1.8f),
                fadeInSeconds: 0.008,
                fadeOutSeconds: 0.06,
                audioDirectory: fsDir))
            return;

        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double ph1 = 0, ph2 = 0;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float env = MathF.Min(1f, f * 30f) * MathF.Exp(-f * 4.2f);
            double freq = (1650.0 + 520.0 * MathF.Min(1f, f * 3.5f)) * ev.PitchScale;
            ph1 += 2.0 * System.Math.PI * freq / SampleRate;
            ph2 += 2.0 * System.Math.PI * (freq * 1.50) / SampleRate;
            float s = ((float)System.Math.Sin(ph1) * 0.55f + (float)System.Math.Sin(ph2) * 0.20f) * env * 0.28f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
        _ = rng;
    }

    private static void AddTurretHydraulicSlew(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? mechDir = FilmAudioSampleBank.ResolveMechanicalAudioDirectory();
        string? isDir = FilmAudioSampleBank.ResolveInnerSphereWeaponsDirectory();
        bool mixed = false;
        if (!string.IsNullOrWhiteSpace(mechDir))
        {
            mixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "turret_motor_start",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(0.43, System.Math.Max(0.20, ev.DurationSeconds)),
                gain: 0.85f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale,
                fadeInSeconds: 0.01,
                fadeOutSeconds: 0.05,
                audioDirectory: mechDir);
        }
        if (!string.IsNullOrWhiteSpace(isDir))
        {
            double slewDelay = mixed ? System.Math.Min(0.26, ev.DurationSeconds * 0.35) : 0.0;
            mixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "is_turret_slew_servo",
                destStartSeconds: ev.TimeSeconds + slewDelay,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(1.65, System.Math.Max(0.25, ev.DurationSeconds - slewDelay * 0.85)),
                gain: 0.80f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale,
                fadeInSeconds: 0.04,
                fadeOutSeconds: 0.12,
                audioDirectory: isDir);
        }
        if (mixed) return;

        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double ph1 = 0, ph2 = 0;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float env = MathF.Sin(f * MathF.PI);
            double freq = (145.0 + 135.0 * MathF.Sin(f * MathF.PI)) * ev.PitchScale;
            ph1 += 2.0 * System.Math.PI * freq / SampleRate;
            ph2 += 2.0 * System.Math.PI * (freq * 2.65) / SampleRate;
            float grit = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.08f;
            float s = ((float)System.Math.Sin(ph1) * 0.45f + (float)System.Math.Sin(ph2) * 0.25f + grit) * env * 0.34f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddQuadAutocannonRound(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? isDir = FilmAudioSampleBank.ResolveInnerSphereWeaponsDirectory();
        if (!string.IsNullOrWhiteSpace(isDir))
        {
            string[] choices = ["is_ac5_fire", "is_uac5_fire", "is_ac2_fire_01", "is_ac2_fire_02"];
            string clip = choices[rng.Next(choices.Length)];
            if (FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate,
                    clip,
                    destStartSeconds: ev.TimeSeconds,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: 0.42,
                    gain: 0.92f * ev.Intensity,
                    pan: ev.Pan,
                    pitchScale: ev.PitchScale,
                    fadeInSeconds: 0.004,
                    fadeOutSeconds: 0.14,
                    audioDirectory: isDir))
                return;
        }

        // Heavy 30mm rotary AA flak autocannon THOOM-CRACK + metallic rotary breech clatter!
        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double phSub = 0, phClang = 0;
        float lp = 0f;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float thumpEnv = MathF.Exp(-f * 9.5f);
            float crackEnv = MathF.Exp(-f * 24.0f);
            double subFreq = (118.0 * MathF.Exp(-f * 6.5f) + 34.0) * ev.PitchScale;
            phSub += 2.0 * System.Math.PI * subFreq / SampleRate;
            phClang += 2.0 * System.Math.PI * (1420.0 * ev.PitchScale) / SampleRate;

            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (0.28f - 0.20f * f) * (w - lp);
            float thump = MathF.Tanh((float)System.Math.Sin(phSub) * 1.9f) * thumpEnv * 0.72f;
            float crack = (w * 0.55f + lp * 0.85f) * crackEnv * 0.65f;
            float bolt = (float)System.Math.Sin(phClang) * MathF.Exp(-f * 40f) * 0.22f;
            float s = (thump + crack + bolt) * 0.78f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddPiranhaAerialHit(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? expDir = FilmAudioSampleBank.ResolveExplosionsDirectory();
        string? mechDir = FilmAudioSampleBank.ResolveMechanicalAudioDirectory();
        bool wavMixed = false;
        if (!string.IsNullOrWhiteSpace(expDir))
        {
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "EXPLOSIONFIGHTER1",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(2.13, System.Math.Max(0.65, ev.DurationSeconds + 0.35)),
                gain: 1.05f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale,
                fadeInSeconds: 0.005,
                fadeOutSeconds: 0.18,
                audioDirectory: expDir);
        }
        if (!string.IsNullOrWhiteSpace(mechDir))
        {
            string crunchClip = FilmAudioSampleBank.HullMetalCrunchSamples[rng.Next(FilmAudioSampleBank.HullMetalCrunchSamples.Length)];
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                crunchClip,
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.25,
                srcDurationSeconds: 0.65,
                gain: 0.68f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: System.Math.Clamp(ev.PitchScale * 1.10f, 0.6f, 1.7f),
                fadeInSeconds: 0.008,
                fadeOutSeconds: 0.16,
                audioDirectory: mechDir);
        }
        if (wavMixed) return;

        // High-energy flak / autocannon detonation ripping into aerospace alloy!
        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double phSub = 0, phRip = 0;
        float lp = 0f;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float env = MathF.Min(1f, f * 35f) * MathF.Pow(1f - f, 1.45f);
            phSub += 2.0 * System.Math.PI * (92.0 * MathF.Exp(-f * 4.5f) + 28.0) / SampleRate;
            phRip += 2.0 * System.Math.PI * (640.0 + 420.0 * MathF.Exp(-f * 10f)) / SampleRate;
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (0.32f - 0.24f * f) * (w - lp);
            float metalTear = (float)System.Math.Sin(phRip) * MathF.Exp(-f * 14f) * 0.45f;
            float boom = MathF.Tanh((float)System.Math.Sin(phSub) * 2.2f) * MathF.Exp(-f * 5.0f) * 0.75f;
            float s = (boom + lp * 0.92f + metalTear) * env * 0.95f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    // -------------------------------------------------------------------------
    // TRACKED ARTILLERY, SWAMP & ARROW IV MISSILE STRIKE AUDIO SUITE
    // -------------------------------------------------------------------------

    private static void AddLauncherHydraulicElevate(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? mechDir = FilmAudioSampleBank.ResolveMechanicalAudioDirectory();
        if (!string.IsNullOrWhiteSpace(mechDir))
        {
            float pitch = System.Math.Clamp((ev.PitchScale <= 0f ? 1f : ev.PitchScale) * 0.84f, 0.65f, 1.25f);
            bool mixed = FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "landing_gear_retract",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(2.55, System.Math.Max(0.45, ev.DurationSeconds * pitch)),
                gain: 0.94f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: pitch,
                fadeInSeconds: 0.025,
                fadeOutSeconds: 0.16,
                audioDirectory: mechDir);

            double firstPassDur = 2.4 / pitch;
            if (mixed && ev.DurationSeconds > firstPassDur)
            {
                double offset = 2.05 / pitch;
                double rem = System.Math.Max(0.35, ev.DurationSeconds - offset);
                FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate,
                    "landing_gear_retract",
                    destStartSeconds: ev.TimeSeconds + offset,
                    srcStartSeconds: 0.15,
                    srcDurationSeconds: System.Math.Min(2.35, rem * pitch),
                    gain: 0.88f * ev.Intensity,
                    pan: ev.Pan,
                    pitchScale: pitch * 0.98f,
                    fadeInSeconds: 0.14,
                    fadeOutSeconds: 0.18,
                    audioDirectory: mechDir);
            }
            if (mixed) return;
        }

        // Deep heavy artillery hydraulic elevation pump whine + pressurized fluid hiss + steel trunnion groan!
        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double phPump = 0, phHarm = 0, phGroan = 0;
        float lp = 0f;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float env = MathF.Min(1f, f * 9f) * MathF.Min(1f, (1f - f) * 7f);
            double pumpHz = (165.0 + 75.0 * f) * ev.PitchScale;
            phPump  += 2.0 * System.Math.PI * pumpHz / SampleRate;
            phHarm  += 2.0 * System.Math.PI * (pumpHz * 2.98) / SampleRate;
            phGroan += 2.0 * System.Math.PI * (58.0 + 14.0 * MathF.Sin(f * 12f)) / SampleRate;

            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += 0.08f * (w - lp);
            float s = ((float)System.Math.Sin(phPump) * 0.32f
                     + (float)System.Math.Sin(phHarm) * 0.16f
                     + (float)System.Math.Sin(phGroan) * 0.28f
                     + lp * 0.24f) * env * 0.42f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddBlastDoorOpenClank(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? mechDir = FilmAudioSampleBank.ResolveMechanicalAudioDirectory();
        if (!string.IsNullOrWhiteSpace(mechDir))
        {
            float pitch = System.Math.Clamp((ev.PitchScale <= 0f ? 1f : ev.PitchScale) * 0.96f, 0.55f, 1.65f);
            if (FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate,
                    "heavy_locking_arm_door",
                    destStartSeconds: ev.TimeSeconds,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: System.Math.Min(2.10, System.Math.Max(0.50, (ev.DurationSeconds + 0.25) * pitch)),
                    gain: 0.96f * ev.Intensity,
                    pan: ev.Pan,
                    pitchScale: pitch,
                    fadeInSeconds: 0.015,
                    fadeOutSeconds: 0.12,
                    audioDirectory: mechDir))
                return;
        }

        // Pneumatic unlatch hiss + armored blast door hydraulic swing + heavy steel stop CLANK!
        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double phMotor = 0, phClank = 0;
        float lp = 0f;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += 0.22f * (w - lp);

            // Initial latch release hiss (0..0.15)
            float hiss = f < 0.22f ? (w - lp) * MathF.Exp(-f * 18f) * 0.55f : 0f;
            // Hydraulic hinge swing (0.08..0.85)
            phMotor += 2.0 * System.Math.PI * (240.0 + 95.0 * f) / SampleRate;
            float motorEnv = (f > 0.05f && f < 0.88f) ? MathF.Sin((f - 0.05f) / 0.83f * MathF.PI) : 0f;
            float motor = (float)System.Math.Sin(phMotor) * motorEnv * 0.24f;
            // Heavy armored steel stop CLANK at f = 0.84!
            float clank = 0f;
            if (f >= 0.82f)
            {
                float cf = (f - 0.82f) / 0.18f;
                phClank += 2.0 * System.Math.PI * (142.0 * MathF.Exp(-cf * 4f) + 64.0) / SampleRate;
                clank = (MathF.Tanh((float)System.Math.Sin(phClank) * 2.4f) * 0.65f + lp * 0.45f) * MathF.Exp(-cf * 9.5f);
            }

            float s = (hiss + motor + clank) * 0.58f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddArrow4RocketLaunch(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? clanDir = FilmAudioSampleBank.ResolveClanWeaponsDirectory();
        string? isDir = FilmAudioSampleBank.ResolveInnerSphereWeaponsDirectory();
        bool wavMixed = false;
        if (!string.IsNullOrWhiteSpace(clanDir))
        {
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "clan_torpedo_heavy_missile_launch",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 2.0,
                gain: 0.95f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale * 0.88f,
                fadeInSeconds: 0.008,
                fadeOutSeconds: 0.22,
                audioDirectory: clanDir);
        }
        if (!string.IsNullOrWhiteSpace(isDir))
        {
            string[] lrms = ["is_lrm_salvo_01", "is_lrm_salvo_02", "is_lrm_salvo_03"];
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                lrms[rng.Next(lrms.Length)],
                destStartSeconds: ev.TimeSeconds + 0.03,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(3.1, ev.DurationSeconds),
                gain: 0.78f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale * 0.86f,
                fadeInSeconds: 0.015,
                fadeOutSeconds: 0.28,
                audioDirectory: isDir);
        }
        if (wavMixed) return;

        // Fallback procedural solid-propellant Arrow IV artillery missile ignition WHOOSH-BOOM + tearing backblast roar!
        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double phSub = 0, phTear = 0;
        float lp = 0f, bp = 0f;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float attack = MathF.Min(1f, f * 38f);
            float decay = MathF.Pow(1f - f, 0.85f);

            phSub  += 2.0 * System.Math.PI * (78.0 * MathF.Exp(-f * 3.8f) + 26.0) / SampleRate;
            phTear += 2.0 * System.Math.PI * (185.0 - 80.0 * f) / SampleRate;

            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (0.24f - 0.14f * f) * (w - lp);
            bp += 0.18f * ((w - lp) - bp);

            float igniteThump = MathF.Tanh((float)System.Math.Sin(phSub) * 2.5f) * MathF.Exp(-f * 5.2f) * 0.85f;
            float crackleMod = 0.78f + 0.34f * MathF.Sin(f * 165f + lp * 9f);
            float backblastRoar = (lp * 0.95f + bp * 0.62f + (float)System.Math.Sin(phTear) * 0.18f) * crackleMod * decay;

            float s = (igniteThump + backblastRoar * 0.92f) * attack * 0.95f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddMissileFinDeploySnap(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? isDir = FilmAudioSampleBank.ResolveInnerSphereWeaponsDirectory();
        string? clanDir = FilmAudioSampleBank.ResolveClanWeaponsDirectory();
        bool wavMixed = false;
        if (!string.IsNullOrWhiteSpace(isDir))
        {
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "is_shell_eject",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(0.65, System.Math.Max(0.20, ev.DurationSeconds)),
                gain: 0.75f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: System.Math.Clamp(ev.PitchScale * 1.12f, 0.6f, 1.8f),
                fadeInSeconds: 0.004,
                fadeOutSeconds: 0.08,
                audioDirectory: isDir);
        }
        if (!string.IsNullOrWhiteSpace(clanDir))
        {
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "clan_weapon_reload_01",
                destStartSeconds: ev.TimeSeconds + 0.12,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 0.35,
                gain: 0.55f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: System.Math.Clamp(ev.PitchScale * 1.35f, 0.7f, 2.0f),
                fadeInSeconds: 0.004,
                fadeOutSeconds: 0.06,
                audioDirectory: clanDir);
        }
        if (wavMixed) return;

        // Crisp twin-stage spring-actuated aerospace fin deployment SNAP-CLICK + supersonic airflow pitch bite!
        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double ph1 = 0, ph2 = 0;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            // Crisp metallic spring lock ping at f = 0.0 and secondary canard lock at f = 0.28
            ph1 += 2.0 * System.Math.PI * (1680.0 * ev.PitchScale) / SampleRate;
            ph2 += 2.0 * System.Math.PI * (2420.0 * ev.PitchScale) / SampleRate;
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);

            float snap1 = MathF.Exp(-f * 24f) * ((float)System.Math.Sin(ph1) * 0.55f + w * 0.45f);
            float snap2 = f >= 0.26f ? MathF.Exp(-(f - 0.26f) * 26f) * ((float)System.Math.Sin(ph2) * 0.50f + w * 0.38f) : 0f;
            float airBite = MathF.Sin(f * MathF.PI) * w * 0.18f;

            float s = (snap1 + snap2 + airBite) * 0.62f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddMissileTerminalDive(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? isDir = FilmAudioSampleBank.ResolveInnerSphereWeaponsDirectory();
        string? clanDir = FilmAudioSampleBank.ResolveClanWeaponsDirectory();
        bool wavMixed = false;
        if (!string.IsNullOrWhiteSpace(isDir))
        {
            wavMixed = FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "is_rocket_passby",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 1.11,
                gain: 0.88f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale * 0.78f,
                fadeInSeconds: 0.05,
                fadeOutSeconds: 0.18,
                audioDirectory: isDir);
        }
        if (!string.IsNullOrWhiteSpace(clanDir))
        {
            if (!wavMixed)
            {
                wavMixed = FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate,
                    "clan_rocket_passby_01",
                    destStartSeconds: ev.TimeSeconds,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: 0.99,
                    gain: 0.88f * ev.Intensity,
                    pan: ev.Pan,
                    pitchScale: ev.PitchScale * 0.78f,
                    fadeInSeconds: 0.05,
                    fadeOutSeconds: 0.18,
                    audioDirectory: clanDir);
            }
            if (ev.DurationSeconds > 1.3)
            {
                wavMixed |= FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate,
                    "clan_rocket_passby_02",
                    destStartSeconds: ev.TimeSeconds + System.Math.Max(0.25, ev.DurationSeconds - 1.15),
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: 1.08,
                    gain: 0.90f * ev.Intensity,
                    pan: ev.Pan,
                    pitchScale: ev.PitchScale * 0.84f,
                    fadeInSeconds: 0.06,
                    fadeOutSeconds: 0.16,
                    audioDirectory: clanDir);
            }
        }
        if (wavMixed) return;

        // Fallback incoming artillery shriek / supersonic Doppler pitch-rise scream right before impact
        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double phWhine = 0;
        float lp = 0f;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float env = MathF.Pow(f, 1.35f) * MathF.Min(1f, (1f - f) * 28f);
            double freq = (320.0 + 780.0 * f * f) * ev.PitchScale;
            phWhine += 2.0 * System.Math.PI * freq / SampleRate;
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (0.08f + 0.28f * f) * (w - lp);
            float s = ((float)System.Math.Sin(phWhine) * 0.34f + lp * 0.85f) * env * 0.72f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddBuildingDemolitionBlast(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        bool wavMixed = FilmAudioSampleBank.TryMixChainedExplosions(
            left, right, SampleRate,
            ExplosionChainStyle.DemolitionChain,
            ev.TimeSeconds,
            ev.DurationSeconds,
            1.05f * ev.Intensity,
            ev.Pan,
            ev.PitchScale,
            rng);
        if (wavMixed)
        {
            string? mechDir = FilmAudioSampleBank.ResolveMechanicalAudioDirectory();
            if (!string.IsNullOrWhiteSpace(mechDir))
            {
                string crunchClip = FilmAudioSampleBank.HullMetalCrunchSamples[rng.Next(FilmAudioSampleBank.HullMetalCrunchSamples.Length)];
                FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate,
                    crunchClip,
                    destStartSeconds: ev.TimeSeconds + 0.18,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: System.Math.Min(4.0, System.Math.Max(0.8, ev.DurationSeconds)),
                    gain: 0.72f * ev.Intensity,
                    pan: ev.Pan,
                    pitchScale: System.Math.Clamp((ev.PitchScale <= 0f ? 1f : ev.PitchScale) * 0.85f, 0.55f, 1.55f),
                    fadeInSeconds: 0.04,
                    fadeOutSeconds: 0.35,
                    audioDirectory: mechDir);
            }
            return;
        }

        // Earth-shattering Arrow IV 200-kg artillery warhead detonation + shattering concrete & collapsing building roar!
        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(ev.DurationSeconds * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double phSub = 0, phRumble = 0;
        float lp = 0f, bp = 0f;

        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float attack = MathF.Min(1f, f * 95f);

            // Seismic shockwave sub-drop (88 Hz -> 20 Hz)
            phSub    += 2.0 * System.Math.PI * (88.0 * MathF.Exp(-f * 5.0f) + 20.0) / SampleRate;
            phRumble += 2.0 * System.Math.PI * (34.0 + 12.0 * MathF.Sin(f * 26f)) / SampleRate;

            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (0.34f * MathF.Exp(-f * 2.2f) + 0.035f) * (w - lp);
            bp += 0.22f * ((w - lp) - bp);

            float shock = MathF.Tanh((float)System.Math.Sin(phSub) * 3.0f) * MathF.Exp(-f * 2.8f) * 0.95f;
            float crack = (w * 0.65f + bp * 0.85f) * MathF.Exp(-f * 16.0f) * 0.85f;
            float collapseRumble = (lp * 0.95f + (float)System.Math.Sin(phRumble) * 0.35f) * MathF.Pow(1f - f, 1.15f) * 0.82f;
            // Cascading falling concrete masonry debris pops!
            float debrisPop = (f > 0.14f && rng.NextDouble() < 0.0055 * (1f - f)) ? (float)(rng.NextDouble() * 0.72) : 0f;

            float s = (shock + crack + collapseRumble + debrisPop) * attack * 1.12f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    // =========================================================================
    // 100-TON BATTLEMECH FREESOUND CC0 SAMPLE-BACKED AUDIO SUITE
    // =========================================================================
    private static void AddAtlasFootstep(float[] left, float[] right, FilmAudioEvent ev, Random rng, bool isHeavy)
    {
        // Breviceps "Battle Mech walks (fast & slow sequence)" (Freesound #557594, CC0)
        // Slow step A: 3.22..4.94s (impact @ +1.00s) | Slow step B: 5.02..6.80s (impact @ +1.02s)
        // Fast step A: 0.06..1.38s (impact @ +0.74s) | Fast step B: 1.44..2.78s (impact @ +0.80s)
        bool alt = rng.Next(2) == 1;
        double srcStart, srcDur, impactOffset;
        if (isHeavy)
        {
            srcStart = alt ? 5.02 : 3.22;
            srcDur = alt ? 1.78 : 1.72;
            impactOffset = alt ? 1.02 : 1.00;
        }
        else
        {
            srcStart = alt ? 1.44 : 0.06;
            srcDur = alt ? 1.34 : 1.32;
            impactOffset = alt ? 0.80 : 0.74;
        }

        float stompPitch = System.Math.Clamp(ev.PitchScale * (isHeavy ? 0.90f : 1.06f), 0.70f, 1.35f);
        string? vehiclesDir = FilmAudioSampleBank.ResolveVehiclesAudioDirectory();
        bool stompMixed = !string.IsNullOrWhiteSpace(vehiclesDir) && FilmAudioSampleBank.TryMixSlice(
            left, right, SampleRate,
            "mech_stomp_heavy",
            destStartSeconds: ev.TimeSeconds - (0.20 / stompPitch),
            srcStartSeconds: 0.05,
            srcDurationSeconds: 1.55,
            gain: (isHeavy ? 1.25f : 0.98f) * ev.Intensity,
            pan: ev.Pan,
            pitchScale: stompPitch,
            fadeInSeconds: 0.015,
            fadeOutSeconds: 0.16,
            audioDirectory: vehiclesDir);

        float pitch = System.Math.Clamp(ev.PitchScale * (isHeavy ? 0.94f : 1.02f), 0.70f, 1.35f);
        double alignedStart = ev.TimeSeconds - (impactOffset / pitch);
        bool walkMixed = FilmAudioSampleBank.TryMixSlice(
            left, right, SampleRate,
            "mech_walk_557594",
            destStartSeconds: alignedStart,
            srcStartSeconds: srcStart,
            srcDurationSeconds: srcDur,
            gain: (stompMixed ? 0.60f : 1.35f) * ev.Intensity,
            pan: ev.Pan,
            pitchScale: pitch,
            fadeInSeconds: 0.035,
            fadeOutSeconds: 0.12);
        bool mixed = stompMixed || walkMixed;
        if (mixed) return;

        // Fallback procedural sub-bass concrete slam right on ev.TimeSeconds
        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)((isHeavy ? 0.62 : 0.42) * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double phSub = 0;
        float lp = 0f;
        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            float atk = MathF.Min(1f, f * 75f);
            phSub += 2.0 * System.Math.PI * (64.0 * MathF.Exp(-f * 5.2f) + 23.0) / SampleRate;
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += 0.09f * (w - lp);
            float thump = MathF.Tanh((float)System.Math.Sin(phSub) * 2.2f) * MathF.Exp(-f * 4.4f) + lp * MathF.Exp(-f * 6.5f) * 0.45f;
            float s = thump * atk * 0.92f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddAtlasHydraulicServo(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        bool mixed = FilmAudioSampleBank.TryMixSlice(
            left, right, SampleRate,
            "mech_servo_875419",
            destStartSeconds: ev.TimeSeconds,
            srcStartSeconds: 0.02,
            srcDurationSeconds: System.Math.Min(1.08, System.Math.Max(0.45, ev.DurationSeconds)),
            gain: 0.85f * ev.Intensity,
            pan: ev.Pan,
            pitchScale: ev.PitchScale * 0.86f,
            fadeInSeconds: 0.03,
            fadeOutSeconds: 0.08);
        if (!mixed)
            AddTurretHydraulicSlew(left, right, ev, rng);
    }

    private static void AddAtlasAc20Cannon(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        // Prefer catalogued Inner Sphere AC/20 + LB 20-X thunder, falling back to Freesound #853281
        string? isDir = FilmAudioSampleBank.ResolveInnerSphereWeaponsDirectory();
        bool mixed = false;
        if (!string.IsNullOrWhiteSpace(isDir))
        {
            mixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "is_ac20_fire",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 2.25,
                gain: 1.25f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale * 0.95f,
                fadeInSeconds: 0.004,
                fadeOutSeconds: 0.18,
                audioDirectory: isDir);

            mixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "is_lbx20_fire_01",
                destStartSeconds: ev.TimeSeconds + 0.01,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 2.2,
                gain: 0.65f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale * 0.88f,
                fadeInSeconds: 0.005,
                fadeOutSeconds: 0.22,
                audioDirectory: isDir);
        }

        if (!mixed)
        {
            mixed = FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "ac20_boom_853281",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 2.35,
                gain: 1.55f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale * 0.90f,
                fadeInSeconds: 0.004,
                fadeOutSeconds: 0.14);
        }
        if (mixed) return;

        // Fallback procedural 120mm muzzle crack + sub-bass recoil shock
        int start = (int)(ev.TimeSeconds * SampleRate);
        int len = (int)(0.75 * SampleRate);
        GetPanGains(ev.Pan, out float gL, out float gR);
        double ph = 0;
        for (int i = 0; i < len; i++)
        {
            int idx = start + i;
            if ((uint)idx >= (uint)left.Length) break;
            float f = i / (float)len;
            ph += 2.0 * System.Math.PI * (96.0 * MathF.Exp(-f * 6.5f) + 28.0) / SampleRate;
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            float crack = w * MathF.Exp(-f * 36f) * 0.72f;
            float boom = MathF.Tanh((float)System.Math.Sin(ph) * 2.8f) * MathF.Exp(-f * 4.5f) * 0.88f;
            float s = (crack + boom) * 1.05f * ev.Intensity;
            left[idx] += s * gL;
            right[idx] += s * gR;
        }
    }

    private static void AddAtlasMediumLaser(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? isDir = FilmAudioSampleBank.ResolveInnerSphereWeaponsDirectory();
        bool m1 = false;
        if (!string.IsNullOrWhiteSpace(isDir))
        {
            string mlClip = rng.Next(2) == 0 ? "is_medium_laser_fire_01" : "is_medium_laser_fire_02";
            double dur = System.Math.Min(1.45, System.Math.Max(0.75, ev.DurationSeconds + 0.30));
            m1 |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                mlClip,
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: dur,
                gain: 1.10f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale,
                fadeInSeconds: 0.005,
                fadeOutSeconds: 0.14,
                audioDirectory: isDir);

            m1 |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "is_er_medium_laser_fire",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(1.07, dur),
                gain: 0.55f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale,
                fadeInSeconds: 0.005,
                fadeOutSeconds: 0.12,
                audioDirectory: isDir);
        }

        if (!m1)
        {
            // Freesound #567308 "PlasmaCannon" + #814049 "Ion Cannon" transient blend fallback
            m1 = FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "laser_blast_567308",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(1.50, System.Math.Max(0.75, ev.DurationSeconds + 0.35)),
                gain: 1.25f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale * 1.08f,
                fadeInSeconds: 0.005,
                fadeOutSeconds: 0.12);
            FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "laser_ion_814049",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.05,
                srcDurationSeconds: 0.95,
                gain: 0.45f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale * 1.18f,
                fadeInSeconds: 0.008,
                fadeOutSeconds: 0.18);
        }

        if (!m1)
            AddHellgunShot(left, right, ev, rng);
    }

    private static void AddAtlasMissileSalvo(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? isDir = FilmAudioSampleBank.ResolveInnerSphereWeaponsDirectory();
        double dur = System.Math.Clamp(ev.DurationSeconds, 0.75, 2.80);
        bool mixed = false;
        if (!string.IsNullOrWhiteSpace(isDir))
        {
            string[] salvos = ["is_lrm_salvo_01", "is_lrm_salvo_02", "is_lrm_salvo_03", "is_srm_salvo"];
            mixed = FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                salvos[rng.Next(salvos.Length)],
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: dur,
                gain: 0.95f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale,
                fadeInSeconds: 0.012,
                fadeOutSeconds: 0.18,
                audioDirectory: isDir);
        }

        if (!mixed)
        {
            double[] offsets = [0.0, 2.65, 4.10];
            double srcOff = offsets[rng.Next(offsets.Length)];
            mixed = FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "missile_launch_854476",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: srcOff,
                srcDurationSeconds: dur,
                gain: 0.92f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale,
                fadeInSeconds: 0.015,
                fadeOutSeconds: 0.16);
        }
        if (!mixed)
            AddMissileLaunch(left, right, ev, rng);
    }

    private static void AddAtlasAmsCiwsBurst(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        double dur = System.Math.Max(0.35, ev.DurationSeconds);
        string? isDir = FilmAudioSampleBank.ResolveInnerSphereWeaponsDirectory();
        bool mixed = false;
        if (!string.IsNullOrWhiteSpace(isDir))
        {
            mixed = FilmAudioSampleBank.TryMixLoopedBurstWithTail(
                left, right, SampleRate,
                startSampleName: null,
                loopSampleName: "is_ams_ballistic_loop",
                tailSampleName: "is_mg_fire_tail",
                startSeconds: ev.TimeSeconds,
                durationSeconds: dur,
                gain: 0.85f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale,
                audioDirectory: isDir);

            FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "is_ams_ballistic_thirdperson_loop",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(0.69, dur),
                gain: 0.55f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale,
                fadeInSeconds: 0.015,
                fadeOutSeconds: 0.08,
                audioDirectory: isDir);
        }

        if (!mixed)
        {
            double tCursor = 0.0;
            while (tCursor < dur)
            {
                double sliceDur = System.Math.Min(0.52, dur - tCursor);
                if (sliceDur < 0.08) break;
                mixed |= FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate,
                    "ams_minigun_500304",
                    destStartSeconds: ev.TimeSeconds + tCursor,
                    srcStartSeconds: 0.02,
                    srcDurationSeconds: sliceDur + 0.06,
                    gain: 0.82f * ev.Intensity,
                    pan: ev.Pan,
                    pitchScale: ev.PitchScale * 1.06f,
                    fadeInSeconds: 0.018,
                    fadeOutSeconds: 0.05);
                tCursor += 0.44;
            }

            FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "ams_autocannon_162259",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.40 + rng.NextDouble() * 4.0,
                srcDurationSeconds: dur,
                gain: 0.55f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: ev.PitchScale * 1.25f,
                fadeInSeconds: 0.02,
                fadeOutSeconds: 0.08);
        }

        if (!mixed)
            AddGau20CannonBurst(left, right, ev, rng);
    }

    private static void AddAtlasMissileWarning(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? uiDir = FilmAudioSampleBank.ResolveCockpitUiAudioDirectory();
        if (!string.IsNullOrWhiteSpace(uiDir))
        {
            string clip = $"alarm_missile_0{rng.Next(3) + 1}";
            if (FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate,
                    clip,
                    destStartSeconds: ev.TimeSeconds,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: System.Math.Min(0.61, System.Math.Max(0.12, ev.DurationSeconds)),
                    gain: 0.85f * ev.Intensity,
                    pan: ev.Pan,
                    pitchScale: System.Math.Clamp(ev.PitchScale, 0.70f, 1.6f),
                    fadeInSeconds: 0.01,
                    fadeOutSeconds: 0.08,
                    audioDirectory: uiDir))
                return;
        }

        bool mixed = FilmAudioSampleBank.TryMixSlice(
            left, right, SampleRate,
            "missile_warning_882940",
            destStartSeconds: ev.TimeSeconds,
            srcStartSeconds: 0.0,
            srcDurationSeconds: System.Math.Min(3.2, ev.DurationSeconds),
            gain: 0.52f * ev.Intensity,
            pan: ev.Pan,
            pitchScale: ev.PitchScale,
            fadeInSeconds: 0.03,
            fadeOutSeconds: 0.12);
        if (!mixed)
            AddRadarTrackPing(left, right, ev, rng);
    }

    private static void AddAtlasFlakIntercept(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        // Mid-air missile intercept detonation: Freesound #757038 "fx_explosion" + bright airburst snap
        bool mixed = FilmAudioSampleBank.TryMixSlice(
            left, right, SampleRate,
            "explosion_close_757038",
            destStartSeconds: ev.TimeSeconds,
            srcStartSeconds: 0.0,
            srcDurationSeconds: 1.85,
            gain: 1.05f * ev.Intensity,
            pan: ev.Pan,
            pitchScale: ev.PitchScale * (float)(0.96 + rng.NextDouble() * 0.16),
            fadeInSeconds: 0.005,
            fadeOutSeconds: 0.14);
        if (!mixed)
            AddSecondaryExplosion(left, right, ev, rng);
    }

    private static void AddAtlasTargetDetonation(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        // Massive bunker / distant target obliteration: Freesound #757038 + #324277 "distant explosion"
        bool m1 = FilmAudioSampleBank.TryMixSlice(
            left, right, SampleRate,
            "explosion_close_757038",
            destStartSeconds: ev.TimeSeconds,
            srcStartSeconds: 0.0,
            srcDurationSeconds: 2.05,
            gain: 1.15f * ev.Intensity,
            pan: ev.Pan,
            pitchScale: ev.PitchScale * 0.82f,
            fadeInSeconds: 0.005,
            fadeOutSeconds: 0.18);
        bool m2 = FilmAudioSampleBank.TryMixSlice(
            left, right, SampleRate,
            "explosion_distant_324277",
            destStartSeconds: ev.TimeSeconds + 0.08,
            srcStartSeconds: 0.15,
            srcDurationSeconds: 3.60,
            gain: 0.95f * ev.Intensity,
            pan: ev.Pan,
            pitchScale: ev.PitchScale * 0.92f,
            fadeInSeconds: 0.02,
            fadeOutSeconds: 0.35);
        if (!m1 && !m2)
            AddBuildingDemolitionBlast(left, right, ev, rng);
    }

    private static void AddFighterExplosionChain(
        float[] left, float[] right, FilmAudioEvent ev, Random rng, ExplosionChainStyle style)
    {
        bool mixed = FilmAudioSampleBank.TryMixChainedExplosions(
            left, right, SampleRate,
            style,
            startSeconds: ev.TimeSeconds,
            durationSeconds: ev.DurationSeconds,
            gain: ev.Intensity,
            pan: ev.Pan,
            pitchScale: ev.PitchScale,
            rng: rng);
        if (!mixed)
        {
            if (style == ExplosionChainStyle.CataclysmChain)
                AddReactorBreachDetonation(left, right, ev, rng);
            else
                AddSecondaryExplosion(left, right, ev, rng);
        }
    }

    private static void AddHangarAmbienceBed(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? ambDir = FilmAudioSampleBank.ResolveAmbienceAudioDirectory();
        if (!string.IsNullOrWhiteSpace(ambDir))
        {
            double dur = System.Math.Max(1.0, ev.DurationSeconds);
            bool m1 = FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "hangar_ambience_00",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Min(dur, 9.0),
                gain: 0.42f * ev.Intensity,
                pan: -0.18f + ev.Pan * 0.5f,
                pitchScale: 1.0f,
                fadeInSeconds: 0.35,
                fadeOutSeconds: 0.65,
                audioDirectory: ambDir);
            if (dur > 6.5)
            {
                m1 |= FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate,
                    "hangar_ambience_02",
                    destStartSeconds: ev.TimeSeconds + 6.0,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: dur - 6.0,
                    gain: 0.38f * ev.Intensity,
                    pan: 0.18f + ev.Pan * 0.5f,
                    pitchScale: 0.98f,
                    fadeInSeconds: 0.45,
                    fadeOutSeconds: 0.85,
                    audioDirectory: ambDir);
            }
            if (m1) return;
        }
        AddPowerFlickerBuzz(left, right, ev, rng);
    }

    private static void AddHangarBlastDoorOpen(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? mechDir = FilmAudioSampleBank.ResolveMechanicalAudioDirectory();
        if (!string.IsNullOrWhiteSpace(mechDir))
        {
            float pitch = System.Math.Clamp(ev.PitchScale <= 0f ? 1f : ev.PitchScale, 0.55f, 1.55f);
            bool m = FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "hangar_blast_doors_heavy_01",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Max(1.2, ev.DurationSeconds),
                gain: 0.95f * ev.Intensity,
                pan: -0.25f,
                pitchScale: 0.92f * pitch,
                fadeInSeconds: 0.02,
                fadeOutSeconds: 0.25,
                audioDirectory: mechDir);
            m |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "hangar_blast_doors_heavy_02",
                destStartSeconds: ev.TimeSeconds + 0.35,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Max(1.0, ev.DurationSeconds - 0.35),
                gain: 0.85f * ev.Intensity,
                pan: 0.25f,
                pitchScale: 0.88f * pitch,
                fadeInSeconds: 0.04,
                fadeOutSeconds: 0.28,
                audioDirectory: mechDir);
            m |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "heavy_locking_arm_door",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 1.4,
                gain: 0.65f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: 0.82f * pitch,
                fadeInSeconds: 0.015,
                fadeOutSeconds: 0.15,
                audioDirectory: mechDir);
            if (m) return;
        }
        AddDoorServo(left, right, ev, rng);
    }

    private static void AddTurbineSpoolUp(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? propDir = FilmAudioSampleBank.ResolvePropulsionAudioDirectory();
        if (!string.IsNullOrWhiteSpace(propDir))
        {
            float pitch = System.Math.Clamp(ev.PitchScale <= 0f ? 1f : ev.PitchScale, 0.55f, 1.65f);
            bool m = FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "freighter_takeoff_spool",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Max(1.0, ev.DurationSeconds),
                gain: 0.86f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: 1.08f * pitch,
                fadeInSeconds: 0.05,
                fadeOutSeconds: 0.25,
                audioDirectory: propDir);
            m |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "reactor_drive_accel",
                destStartSeconds: ev.TimeSeconds + 0.35,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Max(0.8, ev.DurationSeconds - 0.35),
                gain: 0.68f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: 1.15f * pitch,
                fadeInSeconds: 0.06,
                fadeOutSeconds: 0.22,
                audioDirectory: propDir);
            if (m) return;
        }
        AddJetAfterburnerIgnite(left, right, ev, rng);
    }

    private static void AddNozzleGimbalServo(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? mechDir = FilmAudioSampleBank.ResolveMechanicalAudioDirectory();
        if (!string.IsNullOrWhiteSpace(mechDir))
        {
            float pitch = System.Math.Clamp(ev.PitchScale <= 0f ? 1f : ev.PitchScale, 0.65f, 1.65f);
            bool m = FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "armored_panel_actuate",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Max(0.45, ev.DurationSeconds),
                gain: 0.82f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: 1.05f * pitch,
                fadeInSeconds: 0.015,
                fadeOutSeconds: 0.12,
                audioDirectory: mechDir);
            m |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "pneumatic_arm_swish",
                destStartSeconds: ev.TimeSeconds + 0.12,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Max(0.40, ev.DurationSeconds - 0.12),
                gain: 0.66f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: 0.96f * pitch,
                fadeInSeconds: 0.02,
                fadeOutSeconds: 0.12,
                audioDirectory: mechDir);
            if (m) return;
        }
        AddDoorServo(left, right, ev, rng);
    }

    private static void AddTorpedoProtonLaunch(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? spcDir = FilmAudioSampleBank.ResolveSpacecraftWeaponsDirectory();
        if (!string.IsNullOrWhiteSpace(spcDir))
        {
            float pitch = System.Math.Clamp(ev.PitchScale <= 0f ? 1f : ev.PitchScale, 0.60f, 1.60f);
            bool m = FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "proton_torpedo_fire",
                destStartSeconds: ev.TimeSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Max(0.65, ev.DurationSeconds),
                gain: 1.05f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: pitch,
                fadeInSeconds: 0.008,
                fadeOutSeconds: 0.16,
                audioDirectory: spcDir);
            m |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate,
                "heavy_rocket_fire",
                destStartSeconds: ev.TimeSeconds + 0.04,
                srcStartSeconds: 0.0,
                srcDurationSeconds: System.Math.Max(0.60, ev.DurationSeconds),
                gain: 0.68f * ev.Intensity,
                pan: ev.Pan,
                pitchScale: 0.94f * pitch,
                fadeInSeconds: 0.012,
                fadeOutSeconds: 0.18,
                audioDirectory: spcDir);
            if (m) return;
        }
        AddMissileLaunch(left, right, ev, rng);
    }

    private static void AddKirovPulseLaserFire(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        string? isDir = FilmAudioSampleBank.ResolveInnerSphereWeaponsDirectory();
        string? clanDir = FilmAudioSampleBank.ResolveClanWeaponsDirectory();
        float pitch = System.Math.Clamp(ev.PitchScale <= 0f ? 1f : ev.PitchScale, 0.65f, 1.55f);
        bool useClan = rng.NextDouble() < 0.5 && !string.IsNullOrWhiteSpace(clanDir);
        if (useClan)
        {
            string[] clanStems = ["clan_large_pulse_laser_fire_01", "clan_large_pulse_laser_fire_02", "clan_large_pulse_laser_fire_03"];
            if (FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate,
                    clanStems[rng.Next(clanStems.Length)],
                    destStartSeconds: ev.TimeSeconds,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: 0.72,
                    gain: 0.88f * ev.Intensity,
                    pan: ev.Pan,
                    pitchScale: pitch * (0.94f + (float)rng.NextDouble() * 0.12f),
                    fadeInSeconds: 0.004,
                    fadeOutSeconds: 0.09,
                    audioDirectory: clanDir))
                return;
        }
        if (!string.IsNullOrWhiteSpace(isDir))
        {
            string[] isStems = ["is_large_xpulse_laser_fire", "is_pulse_laser_fire"];
            if (FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate,
                    isStems[rng.Next(isStems.Length)],
                    destStartSeconds: ev.TimeSeconds,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: 0.72,
                    gain: 0.88f * ev.Intensity,
                    pan: ev.Pan,
                    pitchScale: pitch * (0.94f + (float)rng.NextDouble() * 0.12f),
                    fadeInSeconds: 0.004,
                    fadeOutSeconds: 0.09,
                    audioDirectory: isDir))
                return;
        }
        AddPointDefenseShot(left, right, ev, rng);
    }

    private static void AddNuclearSuperDetonation(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
        double dur = System.Math.Max(2.5, ev.DurationSeconds);
        float pitch = System.Math.Clamp(ev.PitchScale <= 0f ? 1f : ev.PitchScale, 0.55f, 1.35f);
        bool wavMixed = FilmAudioSampleBank.TryMixChainedExplosions(
            left, right, SampleRate,
            ExplosionChainStyle.CataclysmChain,
            ev.TimeSeconds,
            dur,
            1.20f * ev.Intensity,
            ev.Pan,
            0.84f * pitch,
            rng);

        string? expDir = FilmAudioSampleBank.ResolveExplosionsDirectory();
        if (!string.IsNullOrWhiteSpace(expDir))
        {
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate, "explosion_cinema_deep",
                ev.TimeSeconds, 0.0, System.Math.Min(5.5, dur), 1.15f * ev.Intensity, 0f, 0.88f * pitch, 0.008, 0.45, expDir);
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate, "reactor_core_detonation_01",
                ev.TimeSeconds + 0.02, 0.0, System.Math.Min(5.8, dur), 1.05f * ev.Intensity, -0.22f, 0.90f * pitch, 0.01, 0.40, expDir);
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate, "reactor_rolling_explosion",
                ev.TimeSeconds + 0.15, 0.0, System.Math.Min(4.5, dur), 0.95f * ev.Intensity, 0.22f, 0.86f * pitch, 0.02, 0.40, expDir);
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate, "reactor_core_detonation_02",
                ev.TimeSeconds + 0.25, 0.0, System.Math.Min(5.2, dur - 0.25), 0.92f * ev.Intensity, 0.15f, 0.88f * pitch, 0.02, 0.40, expDir);
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate, "explosion_heavy_blast_01",
                ev.TimeSeconds + 0.40, 0.0, System.Math.Min(4.2, dur - 0.40), 0.90f * ev.Intensity, -0.35f, 0.85f * pitch, 0.02, 0.35, expDir);
            if (dur > 1.2)
            {
                wavMixed |= FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate, "reactor_core_detonation_03",
                    ev.TimeSeconds + 0.65, 0.0, System.Math.Min(4.8, dur - 0.65), 0.88f * ev.Intensity, -0.15f, 0.84f * pitch, 0.02, 0.40, expDir);
                wavMixed |= FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate, "explosion_heavy_blast_02",
                    ev.TimeSeconds + 1.10, 0.0, System.Math.Min(4.0, dur - 1.10), 0.82f * ev.Intensity, 0.35f, 0.82f * pitch, 0.02, 0.35, expDir);
            }
            if (dur > 2.2)
            {
                wavMixed |= FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate, "explosion_heavy_blast_03",
                    ev.TimeSeconds + 2.00, 0.0, System.Math.Min(3.8, dur - 2.00), 0.78f * ev.Intensity, 0f, 0.80f * pitch, 0.03, 0.45, expDir);
            }
        }

        string? mechDir = FilmAudioSampleBank.ResolveMechanicalAudioDirectory();
        if (!string.IsNullOrWhiteSpace(mechDir))
        {
            wavMixed |= FilmAudioSampleBank.TryMixSlice(
                left, right, SampleRate, "hull_metal_crunch_01",
                ev.TimeSeconds + 0.18, 0.0, System.Math.Min(4.0, dur - 0.18), 0.82f * ev.Intensity, -0.25f, 0.78f * pitch, 0.02, 0.30, mechDir);
            if (dur > 1.4)
            {
                wavMixed |= FilmAudioSampleBank.TryMixSlice(
                    left, right, SampleRate, "hull_metal_crunch_03",
                    ev.TimeSeconds + 1.05, 0.0, System.Math.Min(3.6, dur - 1.05), 0.76f * ev.Intensity, 0.25f, 0.76f * pitch, 0.02, 0.35, mechDir);
            }
        }

        if (!wavMixed)
            AddReactorBreachDetonation(left, right, ev, rng);
    }

    private static void GetPanGains(float pan, out float gainL, out float gainR)
    {
        float p = System.Math.Clamp(pan, -1f, 1f);
        // Constant-power stereo pan law
        float angle = (p + 1f) * 0.25f * MathF.PI;
        gainL = MathF.Cos(angle);
        gainR = MathF.Sin(angle);
    }
}
