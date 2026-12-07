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
            float engSample = (bass * 0.62f + turbine + roar * 0.58f) * engGain;

            // Background fiery swoosh from airborne orange-plume missiles
            float mslSample = 0f;
            if (activeMsl > 0.1f)
            {
                float w2 = (float)(rng.NextDouble() * 2.0 - 1.0);
                mslLp += 0.08f * (w2 - mslLp);
                float mGain = System.Math.Min(0.24f, activeMsl * 0.022f);
                mslSample = mslLp * mGain;
            }

            float gL = 0.5f * (1f - pan * 0.75f);
            float gR = 0.5f * (1f + pan * 0.75f);
            left[i]  += engSample * gL + mslSample * 0.5f;
            right[i] += engSample * gR + mslSample * 0.5f;
        }
    }

    private static void AddDoorServo(float[] left, float[] right, FilmAudioEvent ev, Random rng)
    {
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

    private static void GetPanGains(float pan, out float gainL, out float gainR)
    {
        float p = System.Math.Clamp(pan, -1f, 1f);
        // Constant-power stereo pan law
        float angle = (p + 1f) * 0.25f * MathF.PI;
        gainL = MathF.Cos(angle);
        gainR = MathF.Sin(angle);
    }
}
