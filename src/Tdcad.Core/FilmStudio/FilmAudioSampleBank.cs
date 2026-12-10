using System.Collections.Concurrent;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Loaded 44.1 kHz Stereo floating-point audio clip decoded from a local PCM16 WAV asset
/// (such as curated Freesound CC0 BattleMech, cannon, missile, laser, and CIWS recordings).
/// </summary>
public sealed class StereoAudioSample
{
    public string Name { get; }
    public int SampleRate { get; }
    public float[] Left { get; }
    public float[] Right { get; }
    public double DurationSeconds => Left.Length / (double)SampleRate;

    public StereoAudioSample(string name, int sampleRate, float[] left, float[] right)
    {
        Name = name;
        SampleRate = sampleRate;
        Left = left;
        Right = right;
    }
}

/// <summary>
/// Style preset when chaining WAV clips from <c>Models/Audio/Explosions/</c> across a breakup sequence.
/// </summary>
public enum ExplosionChainStyle
{
    SmallChain,
    SparksChain,
    CataclysmChain,
    DemolitionChain
}

/// <summary>
/// Pure-C# offline PCM16 WAV sample loader, slicer, pitch-shifter, and stereo mixer for TDCAD Film Studio.
/// Loads curated Freesound CC0 WAV clips from <c>Models/Audio/Freesound/</c> and explosion WAVs from
/// <c>Models/Audio/Explosions/</c> with graceful fallback when absent.
/// </summary>
public static class FilmAudioSampleBank
{
    private static readonly ConcurrentDictionary<string, StereoAudioSample?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static readonly string[] SmallExplosionSamples =
    [
        "EXPLOSIONSML1", "EXPLOSIONSML2", "EXPLOSIONSML3", "EXPLOSIONSML4",
        "EXPLOSIONSML5", "EXPLOSIONSML6", "EXPLOSIONSML7", "EXPLOSIONSML8"
    ];

    public static readonly string[] SparkExplosionSamples =
    [
        "EXPLOSIONSPARKS1"
    ];

    public static readonly string[] HeavyExplosionSamples =
    [
        "EXPLOSIONSTARSHIP1", "EXPLOSIONSTARSHIP2"
    ];

    public static readonly string[] DemolitionExplosionSamples =
    [
        "EXPLOSIONBIG1", "EXPLOSIONBREAK1", "EXPLOSIONFREIGHTER1", "EXPLOSIONCONTAINER1"
    ];

    public static readonly string[] AllExplosionSamples =
    [
        "EXPLOSIONBIG1", "EXPLOSIONBREAK1", "EXPLOSIONCONTAINER1", "EXPLOSIONFIGHTER1", "EXPLOSIONFREIGHTER1",
        "EXPLOSIONSML1", "EXPLOSIONSML2", "EXPLOSIONSML3", "EXPLOSIONSML4",
        "EXPLOSIONSML5", "EXPLOSIONSML6", "EXPLOSIONSML7", "EXPLOSIONSML8",
        "EXPLOSIONSPARKS1",
        "EXPLOSIONSTARSHIP1", "EXPLOSIONSTARSHIP2",
        "explosion_cinema_deep",
        "explosion_heavy_blast_01",
        "explosion_heavy_blast_02",
        "explosion_heavy_blast_03",
        "reactor_core_detonation_01",
        "reactor_core_detonation_02",
        "reactor_core_detonation_03",
        "reactor_rolling_explosion"
    ];

    public static readonly string[] AllAircraftEngineSamples =
    [
        "ENGINEINTAG", "ENGINEINTAW", "ENGINEINTCORT", "ENGINEINTFALC", "ENGINEINTXW", "ENGINEINTYW",
        "FLY",
        "FLYBYAG", "FLYBYAG3D",
        "FLYBYAW", "FLYBYAW3D",
        "FLYBYCORT", "FLYBYCORT3D",
        "FLYBYXW", "FLYBYXW3D",
        "FLYBYYW", "FLYBYYW3D"
    ];

    public static readonly string[] HullMetalCrunchSamples =
    [
        "hull_metal_crunch_01",
        "hull_metal_crunch_02",
        "hull_metal_crunch_03",
        "hull_metal_crunch_04"
    ];

    public static readonly string[] AllMechanicalAudioSamples =
    [
        "landing_gear_retract",
        "landing_gear_deploy",
        "heavy_locking_arm_door",
        "turret_motor_start",
        "hull_metal_crunch_01",
        "hull_metal_crunch_02",
        "hull_metal_crunch_03",
        "hull_metal_crunch_04",
        "bulkhead_door_open",
        "bulkhead_door_close",
        "ejection_seat_launch",
        "boarding_hatch_enter",
        "hangar_crane_hoist_01",
        "hangar_crane_hoist_02",
        "shuttle_wing_flaps_fold",
        "armored_panel_actuate",
        "cockpit_pod_open",
        "sfoil_wing_actuate",
        "shipyard_metal_bang",
        "shipyard_compactor_loop",
        "shipyard_dispenser_whine",
        "shipyard_door_lock",
        "hangar_blast_doors_heavy_01",
        "hangar_blast_doors_heavy_02",
        "shipyard_metal_groan_01",
        "shipyard_metal_groan_02",
        "shipyard_metal_ring",
        "scrap_metal_clatter_01",
        "scrap_metal_clatter_02",
        "scrap_metal_clatter_03",
        "scrap_metal_clatter_04",
        "pneumatic_arm_swish",
        "shipyard_tractor_hum_loop"
    ];

    /// <summary>Locates the workspace <c>Models/Audio/Freesound</c> directory from <paramref name="startDirectory"/>.</summary>
    public static string? ResolveFreesoundDirectory(string? startDirectory = null) =>
        ResolveAudioSubdirectory("Freesound", startDirectory);

    /// <summary>Locates the workspace <c>Models/Audio/Explosions</c> directory from <paramref name="startDirectory"/>.</summary>
    public static string? ResolveExplosionsDirectory(string? startDirectory = null) =>
        ResolveAudioSubdirectory("Explosions", startDirectory);

    /// <summary>Locates the workspace <c>Models/Audio/Aircraft Engines</c> directory from <paramref name="startDirectory"/>.</summary>
    public static string? ResolveAircraftEnginesDirectory(string? startDirectory = null) =>
        ResolveAudioSubdirectory("Aircraft Engines", startDirectory);

    /// <summary>Locates the workspace <c>Models/Audio/Weapons/Clan</c> directory from <paramref name="startDirectory"/>.</summary>
    public static string? ResolveClanWeaponsDirectory(string? startDirectory = null) =>
        ResolveAudioSubdirectory(Path.Combine("Weapons", "Clan"), startDirectory);

    /// <summary>Locates the workspace <c>Models/Audio/Weapons/InnerSphere</c> directory from <paramref name="startDirectory"/>.</summary>
    public static string? ResolveInnerSphereWeaponsDirectory(string? startDirectory = null) =>
        ResolveAudioSubdirectory(Path.Combine("Weapons", "InnerSphere"), startDirectory);

    /// <summary>Locates the workspace <c>Models/Audio/Vehicles</c> directory from <paramref name="startDirectory"/>.</summary>
    public static string? ResolveVehiclesAudioDirectory(string? startDirectory = null) =>
        ResolveAudioSubdirectory("Vehicles", startDirectory);

    /// <summary>Locates the workspace <c>Models/Audio/Mechanical</c> directory from <paramref name="startDirectory"/>.</summary>
    public static string? ResolveMechanicalAudioDirectory(string? startDirectory = null) =>
        ResolveAudioSubdirectory("Mechanical", startDirectory);

    /// <summary>Locates the workspace <c>Models/Audio/Weapons/Spacecraft</c> directory from <paramref name="startDirectory"/>.</summary>
    public static string? ResolveSpacecraftWeaponsDirectory(string? startDirectory = null) =>
        ResolveAudioSubdirectory(Path.Combine("Weapons", "Spacecraft"), startDirectory);

    /// <summary>Locates the workspace <c>Models/Audio/Propulsion</c> directory from <paramref name="startDirectory"/>.</summary>
    public static string? ResolvePropulsionAudioDirectory(string? startDirectory = null) =>
        ResolveAudioSubdirectory("Propulsion", startDirectory);

    /// <summary>Locates the workspace <c>Models/Audio/Impacts</c> directory from <paramref name="startDirectory"/>.</summary>
    public static string? ResolveImpactsAudioDirectory(string? startDirectory = null) =>
        ResolveAudioSubdirectory("Impacts", startDirectory);

    /// <summary>Locates the workspace <c>Models/Audio/CockpitUI</c> directory from <paramref name="startDirectory"/>.</summary>
    public static string? ResolveCockpitUiAudioDirectory(string? startDirectory = null) =>
        ResolveAudioSubdirectory("CockpitUI", startDirectory);

    /// <summary>Locates the workspace <c>Models/Audio/Ambience</c> directory from <paramref name="startDirectory"/>.</summary>
    public static string? ResolveAmbienceAudioDirectory(string? startDirectory = null) =>
        ResolveAudioSubdirectory("Ambience", startDirectory);

    /// <summary>Locates the workspace <c>Models/Audio/VoicesAndDroids</c> directory from <paramref name="startDirectory"/>.</summary>
    public static string? ResolveVoicesAndDroidsDirectory(string? startDirectory = null) =>
        ResolveAudioSubdirectory("VoicesAndDroids", startDirectory);

    /// <summary>Maps an <see cref="EngineSoundProfile"/> to its ambient continuous WAV stem in <c>Aircraft Engines/</c>.</summary>
    public static string GetAmbientEngineSampleName(EngineSoundProfile profile, bool isAtmosphericJet = false) => profile switch
    {
        EngineSoundProfile.SmallInterceptorAW   => "ENGINEINTAW",
        EngineSoundProfile.SmallSuperiorityXW   => "ENGINEINTXW",
        EngineSoundProfile.SmallStrikeYW        => "ENGINEINTYW",
        EngineSoundProfile.SmallHeavyAssaultAG  => "ENGINEINTAG",
        EngineSoundProfile.CapitalWarshipCort   => "ENGINEINTCORT",
        EngineSoundProfile.CapitalEscortFalc    => "ENGINEINTFALC",
        _ => isAtmosphericJet ? "ENGINEINTXW" : "ENGINEINTCORT"
    };

    /// <summary>Maps an <see cref="EngineSoundProfile"/> to its close-pass flyby WAV stem (and default pitch trim).</summary>
    public static string GetFlybyEngineSampleName(
        EngineSoundProfile profile,
        bool prefer3DStereo,
        out float defaultPitchMultiplier)
    {
        defaultPitchMultiplier = profile == EngineSoundProfile.CapitalEscortFalc ? 0.88f : 1.0f;
        return profile switch
        {
            EngineSoundProfile.SmallInterceptorAW  => prefer3DStereo ? "FLYBYAW3D"   : "FLYBYAW",
            EngineSoundProfile.SmallStrikeYW       => prefer3DStereo ? "FLYBYYW3D"   : "FLYBYYW",
            EngineSoundProfile.SmallHeavyAssaultAG => prefer3DStereo ? "FLYBYAG3D"   : "FLYBYAG",
            EngineSoundProfile.CapitalWarshipCort  => prefer3DStereo ? "FLYBYCORT3D" : "FLYBYCORT",
            EngineSoundProfile.CapitalEscortFalc   => prefer3DStereo ? "FLYBYCORT3D" : "FLYBYCORT",
            _                                      => prefer3DStereo ? "FLYBYXW3D"   : "FLYBYXW"
        };
    }

    /// <summary>Resolves the recommended <see cref="EngineSoundProfile"/> for a registered starship or aircraft ID.</summary>
    public static EngineSoundProfile ResolveEngineProfileForModelId(string? modelId)
    {
        if (string.IsNullOrWhiteSpace(modelId))
            return EngineSoundProfile.Default;

        string id = modelId.Trim().ToLowerInvariant();
        if (id.EndsWith("_landed", StringComparison.Ordinal))
            id = id[..^7];

        return id switch
        {
            "avenger_battlecruiser" or "atlas_carrier" or "kirov_destroyer" or "dauntless_destroyer"
                => EngineSoundProfile.CapitalWarshipCort,
            "alexandrovna_corvette" or "vigilant_frigate" or "petrov_frigate" or "mercury_transport"
                => EngineSoundProfile.CapitalEscortFalc,
            "sparrowhawk_interceptor" or "cheetah_fighter" or "f12_vampire"
                => EngineSoundProfile.SmallInterceptorAW,
            "f16_piranha" or "f09_valkyrie" or "corsair_fighter" or "yak163_supercobra"
                => EngineSoundProfile.SmallSuperiorityXW,
            "f11_stuka" or "sholagar_fighter"
                => EngineSoundProfile.SmallStrikeYW,
            "sabutai_omnifighter" or "stingray_fighter"
                => EngineSoundProfile.SmallHeavyAssaultAG,
            _ => EngineSoundProfile.Default
        };
    }

    /// <summary>Returns <c>true</c> for small aircraft/fighter profiles (<c>AW</c>, <c>XW</c>, <c>YW</c>, <c>AG</c>).</summary>
    public static bool IsSmallCraftProfile(EngineSoundProfile profile) => profile is
        EngineSoundProfile.SmallInterceptorAW or
        EngineSoundProfile.SmallSuperiorityXW or
        EngineSoundProfile.SmallStrikeYW or
        EngineSoundProfile.SmallHeavyAssaultAG;

    /// <summary>
    /// Evaluates one linearly interpolated sample from a continuous ambient engine loop with a raised-cosine
    /// overlap crossfade across the loop wrap boundary (skipping the initial WAV ramp-in).
    /// </summary>
    public static float SampleLoopedEngine(
        StereoAudioSample clip,
        ref double loopOffset,
        double pitchRate,
        int outputSampleRate)
    {
        int len = clip.Left.Length;
        if (len < 4) return 0f;

        int loopStart = System.Math.Min(len / 4, (int)(clip.SampleRate * 0.25));
        int loopEnd = System.Math.Max(loopStart + 64, len - (int)(clip.SampleRate * 0.12));
        loopEnd = System.Math.Min(loopEnd, len - 2);
        int regionLen = System.Math.Max(32, loopEnd - loopStart);
        int crossfadeLen = System.Math.Clamp(regionLen / 3, 1, (int)(clip.SampleRate * 0.22));
        int loopSpan = System.Math.Max(16, regionLen - crossfadeLen);

        double posInSpan = loopOffset % loopSpan;
        if (posInSpan < 0) posInSpan += loopSpan;

        float ReadAt(double srcPos)
        {
            int idx0 = System.Math.Clamp((int)srcPos, 0, len - 2);
            float frac = (float)(srcPos - idx0);
            return clip.Left[idx0] + (clip.Left[idx0 + 1] - clip.Left[idx0]) * frac;
        }

        float s = ReadAt(loopStart + posInSpan);
        if (posInSpan < crossfadeLen && crossfadeLen > 0)
        {
            float sTail = ReadAt(loopStart + loopSpan + posInSpan);
            float w = 0.5f - 0.5f * MathF.Cos((float)(posInSpan / crossfadeLen) * MathF.PI);
            s = sTail * (1f - w) + s * w;
        }

        double step = (clip.SampleRate / (double)System.Math.Max(1, outputSampleRate))
                    * System.Math.Clamp(pitchRate, 0.45, 2.2);
        loopOffset = (posInSpan + step) % loopSpan;
        return s;
    }

    /// <summary>
    /// Mixes a close-range flyby WAV from <c>Models/Audio/Aircraft Engines/</c>, optionally synthesizing
    /// a continuous 3D L/R stereo Doppler pan + interaural Haas delay sweep when <paramref name="prefer3DStereo"/> is set.
    /// </summary>
    public static bool TryMixEngineFlyby(
        float[] outL,
        float[] outR,
        int outputSampleRate,
        EngineSoundProfile profile,
        bool prefer3DStereo,
        double startSeconds,
        double durationSeconds,
        float gain,
        float pan,
        float pitchScale,
        string? enginesDirectory = null)
    {
        string? dir = string.IsNullOrWhiteSpace(enginesDirectory)
            ? ResolveAircraftEnginesDirectory()
            : enginesDirectory;
        if (string.IsNullOrWhiteSpace(dir))
            return false;

        string clipName = GetFlybyEngineSampleName(profile, prefer3DStereo, out float profilePitch);
        var clip = TryGetSample(clipName, dir);
        if (clip is null || clip.Left.Length < 4)
            return false;

        float effectivePitch = System.Math.Clamp((pitchScale <= 0f ? 1f : pitchScale) * profilePitch, 0.55f, 1.85f);

        if (!prefer3DStereo)
        {
            double srcDur = durationSeconds > 0.1
                ? System.Math.Min(clip.DurationSeconds, durationSeconds * effectivePitch)
                : clip.DurationSeconds;
            return TryMixSlice(
                outL, outR, outputSampleRate,
                clipName,
                destStartSeconds: startSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: srcDur,
                gain: gain * 1.15f,
                pan: pan,
                pitchScale: effectivePitch,
                fadeInSeconds: 0.03,
                fadeOutSeconds: 0.16,
                audioDirectory: dir);
        }

        double naturalDur = clip.DurationSeconds / effectivePitch;
        double outDur = durationSeconds > 0.25
            ? System.Math.Min(naturalDur, System.Math.Max(durationSeconds, System.Math.Min(naturalDur, 1.4)))
            : naturalDur;
        double srcWindowDur = System.Math.Min(clip.DurationSeconds, outDur * effectivePitch);
        double srcStartSec = 0.0;
        if (srcWindowDur < clip.DurationSeconds - 0.01)
        {
            double peakCenter = clip.DurationSeconds * 0.34;
            srcStartSec = System.Math.Clamp(peakCenter - srcWindowDur * 0.5, 0.0, clip.DurationSeconds - srcWindowDur);
        }

        int outCount = (int)System.Math.Round(outDur * outputSampleRate);
        if (outCount <= 1) return false;
        int destStartIdx = (int)System.Math.Round(startSeconds * outputSampleRate);

        double srcStartSample = srcStartSec * clip.SampleRate;
        double rateRatio = (clip.SampleRate / (double)outputSampleRate) * effectivePitch;
        int fadeInN = System.Math.Max(1, (int)(0.06 * outputSampleRate));
        int fadeOutN = System.Math.Max(1, (int)(0.22 * outputSampleRate));
        float sweepStartPan = pan >= 0f ? -0.86f : 0.86f;
        float sweepEndPan = -sweepStartPan;
        double maxHaasSamples = 0.00035 * clip.SampleRate;
        int maxIdx = clip.Left.Length - 2;
        float masterGain = gain * 1.35f;

        float ReadClipLinear(double pos)
        {
            int i0 = System.Math.Clamp((int)pos, 0, maxIdx);
            float frac = (float)System.Math.Clamp(pos - i0, 0.0, 1.0);
            return clip.Left[i0] + (clip.Left[i0 + 1] - clip.Left[i0]) * frac;
        }

        for (int i = 0; i < outCount; i++)
        {
            int dst = destStartIdx + i;
            if (dst < 0) continue;
            if (dst >= outL.Length) break;

            float f = i / (float)(outCount - 1);
            float instPan = sweepStartPan + (sweepEndPan - sweepStartPan) * f;
            double srcPos = srcStartSample + i * rateRatio;
            if (srcPos > maxIdx) break;

            double itd = instPan * maxHaasSamples;
            float sL = ReadClipLinear(srcPos - itd);
            float sR = ReadClipLinear(srcPos + itd);

            float panL = MathF.Sqrt(0.5f * (1f - instPan * 0.85f)) * masterGain;
            float panR = MathF.Sqrt(0.5f * (1f + instPan * 0.85f)) * masterGain;

            float env = 1f;
            if (i < fadeInN)
            {
                float u = i / (float)fadeInN;
                env *= 0.5f - 0.5f * MathF.Cos(u * MathF.PI);
            }
            int rem = outCount - 1 - i;
            if (rem < fadeOutN)
            {
                float u = rem / (float)fadeOutN;
                env *= 0.5f - 0.5f * MathF.Cos(u * MathF.PI);
            }

            outL[dst] += sL * panL * env;
            outR[dst] += sR * panR * env;
        }

        return true;
    }

    /// <summary>
    /// Mixes a multi-part burst weapon from optional <paramref name="startSampleName"/>, tiled crossfaded
    /// <paramref name="loopSampleName"/> across <paramref name="durationSeconds"/>, and optional release <paramref name="tailSampleName"/>.
    /// </summary>
    public static bool TryMixLoopedBurstWithTail(
        float[] outL,
        float[] outR,
        int outputSampleRate,
        string? startSampleName,
        string loopSampleName,
        string? tailSampleName,
        double startSeconds,
        double durationSeconds,
        float gain,
        float pan,
        float pitchScale,
        string? audioDirectory)
    {
        if (string.IsNullOrWhiteSpace(audioDirectory))
            return false;

        double totalDur = System.Math.Max(0.12, durationSeconds);
        float pitch = System.Math.Clamp(pitchScale <= 0f ? 1f : pitchScale, 0.45f, 2.0f);
        bool mixed = false;
        double loopStartOffset = 0.0;

        if (!string.IsNullOrWhiteSpace(startSampleName))
        {
            var startClip = TryGetSample(startSampleName, audioDirectory);
            if (startClip is not null && startClip.Left.Length > 4)
            {
                double startOutDur = System.Math.Min(startClip.DurationSeconds / pitch, System.Math.Min(0.35, totalDur * 0.30));
                if (startOutDur > 0.04)
                {
                    mixed |= TryMixSlice(
                        outL, outR, outputSampleRate,
                        startSampleName,
                        destStartSeconds: startSeconds,
                        srcStartSeconds: 0.0,
                        srcDurationSeconds: startOutDur * pitch,
                        gain: gain,
                        pan: pan,
                        pitchScale: pitch,
                        fadeInSeconds: 0.008,
                        fadeOutSeconds: 0.045,
                        audioDirectory: audioDirectory);
                    loopStartOffset = System.Math.Max(0.0, startOutDur - 0.05);
                }
            }
        }

        var loopClip = TryGetSample(loopSampleName, audioDirectory);
        if (loopClip is not null && loopClip.Left.Length > 4)
        {
            double clipOutDur = loopClip.DurationSeconds / pitch;
            double usableOut = System.Math.Max(0.18, clipOutDur - 0.12);
            double cursor = loopStartOffset;
            bool firstChunk = true;
            while (cursor < totalDur - 0.03)
            {
                double rem = totalDur - cursor;
                double chunkOut = System.Math.Min(usableOut, rem + 0.06);
                if (chunkOut < 0.06) break;

                mixed |= TryMixSlice(
                    outL, outR, outputSampleRate,
                    loopSampleName,
                    destStartSeconds: startSeconds + cursor,
                    srcStartSeconds: firstChunk ? 0.02 : 0.06,
                    srcDurationSeconds: chunkOut * pitch,
                    gain: gain,
                    pan: pan,
                    pitchScale: pitch,
                    fadeInSeconds: firstChunk && loopStartOffset <= 0.01 ? 0.012 : 0.055,
                    fadeOutSeconds: 0.065,
                    audioDirectory: audioDirectory);

                cursor += System.Math.Max(0.12, chunkOut - 0.06);
                firstChunk = false;
            }
        }

        if (!string.IsNullOrWhiteSpace(tailSampleName))
        {
            double tailOffset = System.Math.Max(0.05, totalDur - 0.08);
            mixed |= TryMixSlice(
                outL, outR, outputSampleRate,
                tailSampleName,
                destStartSeconds: startSeconds + tailOffset,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 0.0,
                gain: gain * 0.92f,
                pan: pan,
                pitchScale: pitch,
                fadeInSeconds: 0.02,
                fadeOutSeconds: 0.14,
                audioDirectory: audioDirectory);
        }

        return mixed;
    }

    /// <summary>
    /// Layers multi-stem Gauss / Railgun / Spinal MAC firing audio (punch, coil discharge, sonic boom,
    /// projectile flight zip, and tail/cooldown) from the catalogued Clan &amp; Inner Sphere weapon libraries.
    /// </summary>
    public static bool TryMixGaussWeaponFire(
        float[] outL,
        float[] outR,
        int outputSampleRate,
        bool isHeavyCapital,
        double startSeconds,
        float gain,
        float pan,
        float pitchScale,
        Random rng,
        string? clanDir = null,
        string? isDir = null)
    {
        clanDir ??= ResolveClanWeaponsDirectory();
        isDir ??= ResolveInnerSphereWeaponsDirectory();
        if (string.IsNullOrWhiteSpace(clanDir) && string.IsNullOrWhiteSpace(isDir))
            return false;

        float pitch = System.Math.Clamp(pitchScale <= 0f ? 1f : pitchScale, 0.55f, 1.75f);
        bool mixed = false;

        if (isHeavyCapital)
        {
            if (!string.IsNullOrWhiteSpace(isDir))
            {
                mixed |= TryMixSlice(
                    outL, outR, outputSampleRate,
                    "is_heavy_gauss_fire",
                    destStartSeconds: startSeconds,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: 3.6,
                    gain: gain * 1.15f,
                    pan: pan * 0.5f,
                    pitchScale: pitch * 0.78f,
                    fadeInSeconds: 0.005,
                    fadeOutSeconds: 0.35,
                    audioDirectory: isDir);

                mixed |= TryMixSlice(
                    outL, outR, outputSampleRate,
                    "is_heavy_gauss_cooldown_tail",
                    destStartSeconds: startSeconds + 0.55,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: 2.6,
                    gain: gain * 0.72f,
                    pan: pan * 0.4f,
                    pitchScale: pitch * 0.92f,
                    fadeInSeconds: 0.08,
                    fadeOutSeconds: 0.45,
                    audioDirectory: isDir);
            }

            if (!string.IsNullOrWhiteSpace(clanDir))
            {
                mixed |= TryMixSlice(
                    outL, outR, outputSampleRate,
                    "clan_gauss_discharge",
                    destStartSeconds: startSeconds,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: 1.03,
                    gain: gain * 0.88f,
                    pan: pan * 0.5f,
                    pitchScale: pitch * 0.82f,
                    fadeInSeconds: 0.005,
                    fadeOutSeconds: 0.20,
                    audioDirectory: clanDir);

                mixed |= TryMixSlice(
                    outL, outR, outputSampleRate,
                    "clan_gauss_sonic_boom_01",
                    destStartSeconds: startSeconds + 0.02,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: 2.4,
                    gain: gain * 0.92f,
                    pan: pan * 0.5f,
                    pitchScale: pitch * 0.80f,
                    fadeInSeconds: 0.006,
                    fadeOutSeconds: 0.35,
                    audioDirectory: clanDir);
            }

            return mixed;
        }

        if (!string.IsNullOrWhiteSpace(clanDir))
        {
            string boomClip = rng.Next(2) == 0 ? "clan_gauss_sonic_boom_01" : "clan_gauss_sonic_boom_02";
            string flightClip = rng.Next(3) switch
            {
                0 => "clan_gauss_projectile_flight_01",
                1 => "clan_gauss_projectile_flight_02",
                _ => "clan_gauss_projectile_flight_03"
            };

            mixed |= TryMixSlice(
                outL, outR, outputSampleRate,
                "clan_gauss_fire_punch",
                destStartSeconds: startSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 0.32,
                gain: gain * 0.90f,
                pan: pan,
                pitchScale: pitch,
                fadeInSeconds: 0.004,
                fadeOutSeconds: 0.06,
                audioDirectory: clanDir);

            mixed |= TryMixSlice(
                outL, outR, outputSampleRate,
                "clan_gauss_discharge",
                destStartSeconds: startSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 0.95,
                gain: gain * 0.85f,
                pan: pan,
                pitchScale: pitch,
                fadeInSeconds: 0.004,
                fadeOutSeconds: 0.16,
                audioDirectory: clanDir);

            mixed |= TryMixSlice(
                outL, outR, outputSampleRate,
                boomClip,
                destStartSeconds: startSeconds + 0.01,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 1.45,
                gain: gain * 0.72f,
                pan: pan,
                pitchScale: pitch,
                fadeInSeconds: 0.005,
                fadeOutSeconds: 0.25,
                audioDirectory: clanDir);

            mixed |= TryMixSlice(
                outL, outR, outputSampleRate,
                flightClip,
                destStartSeconds: startSeconds + 0.02,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 0.95,
                gain: gain * 0.58f,
                pan: pan,
                pitchScale: pitch * 1.04f,
                fadeInSeconds: 0.006,
                fadeOutSeconds: 0.22,
                audioDirectory: clanDir);

            mixed |= TryMixSlice(
                outL, outR, outputSampleRate,
                "clan_gauss_fire_tail",
                destStartSeconds: startSeconds + 0.18,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 1.30,
                gain: gain * 0.55f,
                pan: pan,
                pitchScale: pitch,
                fadeInSeconds: 0.03,
                fadeOutSeconds: 0.25,
                audioDirectory: clanDir);
        }
        else if (!string.IsNullOrWhiteSpace(isDir))
        {
            mixed |= TryMixSlice(
                outL, outR, outputSampleRate,
                "is_gauss_discharge",
                destStartSeconds: startSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 1.0,
                gain: gain * 0.90f,
                pan: pan,
                pitchScale: pitch,
                fadeInSeconds: 0.005,
                fadeOutSeconds: 0.18,
                audioDirectory: isDir);

            mixed |= TryMixSlice(
                outL, outR, outputSampleRate,
                "is_gauss_projectile_flight",
                destStartSeconds: startSeconds + 0.02,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 1.0,
                gain: gain * 0.65f,
                pan: pan,
                pitchScale: pitch,
                fadeInSeconds: 0.008,
                fadeOutSeconds: 0.22,
                audioDirectory: isDir);
        }

        return mixed;
    }

    private static string? ResolveAudioSubdirectory(string subDirName, string? startDirectory)
    {
        string modelsDir = ModelRegistry.ResolveModelsDirectory(startDirectory);
        string candidate = Path.Combine(modelsDir, "Audio", subDirName);
        if (Directory.Exists(candidate))
            return candidate;

        string cwdCandidate = Path.Combine(Environment.CurrentDirectory, "Models", "Audio", subDirName);
        return Directory.Exists(cwdCandidate) ? cwdCandidate : null;
    }

    /// <summary>
    /// Chains overlapping explosion WAV clips from <c>Models/Audio/Explosions/</c> across
    /// <paramref name="durationSeconds"/> with deterministic variety, crossfades, pitch jitter, and stereo pan spread.
    /// Returns <c>true</c> if at least one real explosion WAV clip was mixed.
    /// </summary>
    public static bool TryMixChainedExplosions(
        float[] outL,
        float[] outR,
        int outputSampleRate,
        ExplosionChainStyle style,
        double startSeconds,
        double durationSeconds,
        float gain,
        float pan,
        float pitchScale,
        Random rng,
        string? explosionsDirectory = null)
    {
        string? dir = string.IsNullOrWhiteSpace(explosionsDirectory)
            ? ResolveExplosionsDirectory()
            : explosionsDirectory;
        if (string.IsNullOrWhiteSpace(dir))
            return false;

        double totalDur = System.Math.Max(0.45, durationSeconds);
        bool mixedAny = false;
        double cursor = 0.0;
        int lastSmlIdx = -1;

        string PickSmall()
        {
            int idx = rng.Next(SmallExplosionSamples.Length);
            if (idx == lastSmlIdx) idx = (idx + 1) % SmallExplosionSamples.Length;
            lastSmlIdx = idx;
            return SmallExplosionSamples[idx];
        }

        if (style == ExplosionChainStyle.SparksChain)
        {
            while (cursor < totalDur)
            {
                string clipName = (cursor > totalDur * 0.45 && rng.NextDouble() < 0.35)
                    ? PickSmall()
                    : SparkExplosionSamples[0];
                double rem = totalDur - cursor;
                double sliceDur = System.Math.Clamp(rem + 0.12, 0.45, 1.35);
                float clipPitch = pitchScale * (float)(0.92 + rng.NextDouble() * 0.20);
                float clipPan = System.Math.Clamp(pan + (float)(rng.NextDouble() * 0.30 - 0.15), -1f, 1f);
                mixedAny |= TryMixSlice(
                    outL, outR, outputSampleRate,
                    clipName,
                    destStartSeconds: startSeconds + cursor,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: sliceDur,
                    gain: gain * (clipName.StartsWith("EXPLOSIONSPARKS", StringComparison.OrdinalIgnoreCase) ? 1.05f : 0.72f),
                    pan: clipPan,
                    pitchScale: clipPitch,
                    fadeInSeconds: 0.010,
                    fadeOutSeconds: 0.16,
                    audioDirectory: dir);
                cursor += 0.58 + rng.NextDouble() * 0.32;
            }
            return mixedAny;
        }

        if (style == ExplosionChainStyle.CataclysmChain)
        {
            // Initial punchy small crack + booming starship blast chained into alternate starship blast & tailing crackles
            mixedAny |= TryMixSlice(
                outL, outR, outputSampleRate,
                PickSmall(),
                destStartSeconds: startSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 1.50,
                gain: gain * 0.92f,
                pan: pan,
                pitchScale: pitchScale * 1.02f,
                fadeInSeconds: 0.006,
                fadeOutSeconds: 0.22,
                audioDirectory: dir);

            int heavyIdx = rng.Next(HeavyExplosionSamples.Length);
            while (cursor < totalDur)
            {
                bool useHeavy = cursor < totalDur - 0.85 || cursor < 0.5;
                string clipName = useHeavy ? HeavyExplosionSamples[heavyIdx % HeavyExplosionSamples.Length] : PickSmall();
                heavyIdx++;
                var clip = TryGetSample(clipName, dir);
                double clipLen = clip?.DurationSeconds ?? 2.4;
                double step = System.Math.Max(0.95, System.Math.Min(clipLen * 0.68, totalDur - cursor));
                double srcDur = System.Math.Min(clipLen, System.Math.Max(0.8, totalDur - cursor + 0.35));
                float fade = cursor < 0.05 ? 0.008f : 0.06f;

                mixedAny |= TryMixSlice(
                    outL, outR, outputSampleRate,
                    clipName,
                    destStartSeconds: startSeconds + cursor,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: srcDur,
                    gain: gain * (useHeavy ? 1.25f : 0.88f),
                    pan: System.Math.Clamp(pan * 0.6f + (float)(rng.NextDouble() * 0.28 - 0.14), -1f, 1f),
                    pitchScale: pitchScale * (float)(0.94 + rng.NextDouble() * 0.12),
                    fadeInSeconds: fade,
                    fadeOutSeconds: 0.28,
                    audioDirectory: dir);

                if (useHeavy && cursor + 0.45 < totalDur && rng.NextDouble() < 0.75)
                {
                    mixedAny |= TryMixSlice(
                        outL, outR, outputSampleRate,
                        SparkExplosionSamples[0],
                        destStartSeconds: startSeconds + cursor + 0.38,
                        srcStartSeconds: 0.0,
                        srcDurationSeconds: 1.15,
                        gain: gain * 0.68f,
                        pan: -pan * 0.5f,
                        pitchScale: pitchScale * (float)(0.95 + rng.NextDouble() * 0.15),
                        fadeInSeconds: 0.015,
                        fadeOutSeconds: 0.18,
                        audioDirectory: dir);
                }
                cursor += step;
            }
            return mixedAny;
        }

        if (style == ExplosionChainStyle.DemolitionChain)
        {
            // Opening heavy warhead detonation + structural rupture, then cascading building collapse explosions
            mixedAny |= TryMixSlice(
                outL, outR, outputSampleRate,
                "EXPLOSIONBIG1",
                destStartSeconds: startSeconds,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 2.31,
                gain: gain * 1.30f,
                pan: pan,
                pitchScale: pitchScale * 0.90f,
                fadeInSeconds: 0.005,
                fadeOutSeconds: 0.28,
                audioDirectory: dir);

            mixedAny |= TryMixSlice(
                outL, outR, outputSampleRate,
                "EXPLOSIONBREAK1",
                destStartSeconds: startSeconds + 0.06,
                srcStartSeconds: 0.0,
                srcDurationSeconds: 2.27,
                gain: gain * 1.05f,
                pan: System.Math.Clamp(pan - 0.14f, -1f, 1f),
                pitchScale: pitchScale * 0.92f,
                fadeInSeconds: 0.008,
                fadeOutSeconds: 0.25,
                audioDirectory: dir);

            string[] cascadePool =
            [
                "EXPLOSIONFREIGHTER1",
                "EXPLOSIONCONTAINER1",
                "EXPLOSIONSTARSHIP1",
                "EXPLOSIONSTARSHIP2"
            ];
            int cascadeIdx = rng.Next(cascadePool.Length);
            double demCursor = 0.42;
            int demStep = 0;
            while (demCursor < totalDur)
            {
                double prog = demCursor / totalDur;
                string clipName = (demStep % 3 == 2)
                    ? SparkExplosionSamples[0]
                    : (demStep % 2 == 0
                        ? cascadePool[(cascadeIdx + demStep / 2) % cascadePool.Length]
                        : PickSmall());

                var clip = TryGetSample(clipName, dir);
                double clipLen = clip?.DurationSeconds ?? 1.8;
                double srcDur = System.Math.Min(clipLen, System.Math.Max(0.75, totalDur - demCursor + 0.35));
                float stepGain = gain * (float)(1.08 - prog * 0.46);
                float stepPan = System.Math.Clamp(pan + (float)(rng.NextDouble() * 0.52 - 0.26), -1f, 1f);
                float stepPitch = pitchScale * (float)(0.84 + rng.NextDouble() * 0.21);

                mixedAny |= TryMixSlice(
                    outL, outR, outputSampleRate,
                    clipName,
                    destStartSeconds: startSeconds + demCursor,
                    srcStartSeconds: 0.0,
                    srcDurationSeconds: srcDur,
                    gain: stepGain,
                    pan: stepPan,
                    pitchScale: stepPitch,
                    fadeInSeconds: 0.015,
                    fadeOutSeconds: 0.24,
                    audioDirectory: dir);

                demCursor += 0.62 + rng.NextDouble() * 0.36;
                demStep++;
            }
            return mixedAny;
        }

        // SmallChain: overlapping secondary explosions & sparks filling durationSeconds
        int stepCount = 0;
        while (cursor < totalDur)
        {
            string clipName = (stepCount > 0 && stepCount % 3 == 2)
                ? SparkExplosionSamples[0]
                : PickSmall();
            double rem = totalDur - cursor;
            double srcDur = System.Math.Clamp(rem + 0.25, 0.55, 1.85);
            float stepPan = System.Math.Clamp(pan + (float)(rng.NextDouble() * 0.36 - 0.18), -1f, 1f);
            float stepPitch = pitchScale * (float)(0.90 + rng.NextDouble() * 0.20);
            float stepGain = gain * (1.0f - (float)(cursor / totalDur) * 0.22f);

            mixedAny |= TryMixSlice(
                outL, outR, outputSampleRate,
                clipName,
                destStartSeconds: startSeconds + cursor,
                srcStartSeconds: 0.0,
                srcDurationSeconds: srcDur,
                gain: stepGain,
                pan: stepPan,
                pitchScale: stepPitch,
                fadeInSeconds: cursor < 0.05 ? 0.008 : 0.025,
                fadeOutSeconds: 0.20,
                audioDirectory: dir);

            cursor += 0.55 + rng.NextDouble() * 0.35;
            stepCount++;
        }

        return mixedAny;
    }

    /// <summary>Loads (and caches) a named WAV sample (without <c>.wav</c> extension) from the Freesound bank.</summary>
    public static StereoAudioSample? TryGetSample(string sampleName, string? audioDirectory = null)
    {
        string? dir = string.IsNullOrWhiteSpace(audioDirectory) ? ResolveFreesoundDirectory() : audioDirectory;
        if (string.IsNullOrWhiteSpace(dir))
            return null;

        string fullPath = Path.Combine(dir, sampleName.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)
            ? sampleName
            : sampleName + ".wav");

        return Cache.GetOrAdd(fullPath, static path => File.Exists(path) ? ReadPcm16Wav(path) : null);
    }

    /// <summary>
    /// Mixes a time-sliced window of a stereo Freesound sample into <paramref name="outL"/> / <paramref name="outR"/>
    /// with linear-interpolated pitch shifting, stereo panning, and click-free raised-cosine edge fades.
    /// Returns <c>true</c> if the sample was found and mixed.
    /// </summary>
    public static bool TryMixSlice(
        float[] outL,
        float[] outR,
        int outputSampleRate,
        string sampleName,
        double destStartSeconds,
        double srcStartSeconds,
        double srcDurationSeconds,
        float gain,
        float pan,
        float pitchScale = 1.0f,
        double fadeInSeconds = 0.012,
        double fadeOutSeconds = 0.045,
        string? audioDirectory = null)
    {
        var clip = TryGetSample(sampleName, audioDirectory);
        if (clip is null || clip.Left.Length == 0)
            return false;

        double rateRatio = (clip.SampleRate / (double)outputSampleRate) * System.Math.Clamp(pitchScale, 0.35f, 2.5f);
        double srcStartSample = System.Math.Max(0.0, srcStartSeconds * clip.SampleRate);
        double maxAvailableSec = System.Math.Max(0.0, (clip.Left.Length - srcStartSample) / clip.SampleRate);
        double actualSrcDur = srcDurationSeconds <= 0.0 ? maxAvailableSec : System.Math.Min(srcDurationSeconds, maxAvailableSec);
        if (actualSrcDur <= 0.002)
            return false;

        double outDurationSec = actualSrcDur / System.Math.Clamp(pitchScale, 0.35f, 2.5f);
        int outCount = (int)System.Math.Round(outDurationSec * outputSampleRate);
        int destStartIdx = (int)System.Math.Round(destStartSeconds * outputSampleRate);

        float clampedPan = System.Math.Clamp(pan, -1f, 1f);
        // Constant-power stereo balance that preserves stereo width of source recording
        float panL = MathF.Sqrt(0.5f * (1f - clampedPan * 0.72f)) * 1.22f * gain;
        float panR = MathF.Sqrt(0.5f * (1f + clampedPan * 0.72f)) * 1.22f * gain;

        int fadeInN = System.Math.Max(1, (int)(fadeInSeconds * outputSampleRate));
        int fadeOutN = System.Math.Max(1, (int)(fadeOutSeconds * outputSampleRate));
        int maxSrcIdx = clip.Left.Length - 2;

        for (int i = 0; i < outCount; i++)
        {
            int dst = destStartIdx + i;
            if (dst < 0) continue;
            if (dst >= outL.Length) break;

            double srcPos = srcStartSample + i * rateRatio;
            int idx0 = (int)srcPos;
            if (idx0 < 0 || idx0 > maxSrcIdx) break;
            float frac = (float)(srcPos - idx0);

            float sL = clip.Left[idx0] + (clip.Left[idx0 + 1] - clip.Left[idx0]) * frac;
            float sR = clip.Right[idx0] + (clip.Right[idx0 + 1] - clip.Right[idx0]) * frac;

            float env = 1f;
            if (i < fadeInN)
            {
                float u = i / (float)fadeInN;
                env *= 0.5f - 0.5f * MathF.Cos(u * MathF.PI);
            }
            int rem = outCount - 1 - i;
            if (rem < fadeOutN)
            {
                float u = rem / (float)fadeOutN;
                env *= 0.5f - 0.5f * MathF.Cos(u * MathF.PI);
            }

            outL[dst] += sL * panL * env;
            outR[dst] += sR * panR * env;
        }

        return true;
    }

    private static StereoAudioSample? ReadPcm16Wav(string path)
    {
        using var fs = File.OpenRead(path);
        using var br = new BinaryReader(fs);
        if (fs.Length < 44) return null;

        string riff = new(br.ReadChars(4));
        if (riff != "RIFF") return null;
        br.ReadInt32(); // file size
        string wave = new(br.ReadChars(4));
        if (wave != "WAVE") return null;

        int channels = 0, sampleRate = 0, bitsPerSample = 0;
        byte[]? pcmBytes = null;

        while (fs.Position + 8 <= fs.Length)
        {
            string chunkId = new(br.ReadChars(4));
            int chunkSize = br.ReadInt32();
            if (chunkSize < 0 || fs.Position + chunkSize > fs.Length) break;

            if (chunkId == "fmt ")
            {
                long nextPos = fs.Position + chunkSize;
                short audioFormat = br.ReadInt16();
                channels = br.ReadInt16();
                sampleRate = br.ReadInt32();
                br.ReadInt32(); // byteRate
                br.ReadInt16(); // blockAlign
                bitsPerSample = br.ReadInt16();
                if (audioFormat != 1 || bitsPerSample != 16 || (channels != 1 && channels != 2))
                    return null;
                fs.Position = nextPos;
            }
            else if (chunkId == "data")
            {
                pcmBytes = br.ReadBytes(chunkSize);
                break;
            }
            else
            {
                fs.Position += chunkSize;
            }

            if ((chunkSize & 1) == 1 && fs.Position < fs.Length)
                fs.Position++;
        }

        if (pcmBytes is null || sampleRate <= 0 || channels <= 0)
            return null;

        int bytesPerFrame = channels * 2;
        int frames = pcmBytes.Length / bytesPerFrame;
        var left = new float[frames];
        var right = new float[frames];
        const float inv32768 = 1f / 32768f;

        if (channels == 2)
        {
            for (int i = 0; i < frames; i++)
            {
                int off = i * 4;
                left[i]  = BitConverter.ToInt16(pcmBytes, off) * inv32768;
                right[i] = BitConverter.ToInt16(pcmBytes, off + 2) * inv32768;
            }
        }
        else
        {
            for (int i = 0; i < frames; i++)
            {
                float s = BitConverter.ToInt16(pcmBytes, i * 2) * inv32768;
                left[i] = s;
                right[i] = s;
            }
        }

        return new StereoAudioSample(Path.GetFileNameWithoutExtension(path), sampleRate, left, right);
    }
}
