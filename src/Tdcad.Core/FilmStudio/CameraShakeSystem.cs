using Tdcad.Core.Math;

namespace Tdcad.Core.FilmStudio;

/// <summary>Physical character of a cinematic camera shake impulse.</summary>
public enum CameraShakeKind
{
    /// <summary>Heavy low-frequency seismic thump + vertical bounce from a 100-ton BattleMech footfall.</summary>
    FootstepSeismic,
    /// <summary>Sharp high-energy concussive recoil punch from heavy artillery or AC/20 firing.</summary>
    CannonRecoil,
    /// <summary>Broadband airburst / target demolition shockwave with roll &amp; FOV punch.</summary>
    ExplosionShockwave,
    /// <summary>Tight high-frequency mechanical vibration during sustained rotary AMS / gatling bursts.</summary>
    RotaryVibration
}

/// <summary>
/// A timestamped, spatially located camera shake event evaluated deterministically by <see cref="CameraShakeRig"/>.
/// </summary>
public readonly record struct CameraShakeImpulse(
    double StartTimeSeconds,
    double DurationSeconds,
    Vec3 SourcePosition,
    double ReferenceDistanceMeters,
    double AmplitudeMeters,
    double RollAmplitudeDeg,
    double FovPunchDeg,
    CameraShakeKind Kind,
    int Seed);

/// <summary>
/// Deterministic, physically-attenuated cinematic Camera Shake engine for TDCAD Film Studio.
/// Supports seismic BattleMech footsteps, cannon recoil, explosion shockwaves, and rotary gunfire vibration.
/// </summary>
public sealed class CameraShakeRig
{
    private readonly List<CameraShakeImpulse> _impulses = [];

    public IReadOnlyList<CameraShakeImpulse> Impulses => _impulses;

    public void Clear() => _impulses.Clear();

    /// <summary>Registers a heavy 100-ton BattleMech footfall seismic shake impulse.</summary>
    public void AddFootstepImpact(
        double impactTimeSeconds,
        Vec3 footWorldPosition,
        double intensity = 1.0,
        int seed = 101)
    {
        _impulses.Add(new CameraShakeImpulse(
            StartTimeSeconds: impactTimeSeconds,
            DurationSeconds: 0.72,
            SourcePosition: footWorldPosition,
            ReferenceDistanceMeters: 34.0,
            AmplitudeMeters: 0.42 * intensity,
            RollAmplitudeDeg: 1.55 * intensity,
            FovPunchDeg: 0.75 * intensity,
            Kind: CameraShakeKind.FootstepSeismic,
            Seed: seed));
    }

    /// <summary>Registers a sharp concussive weapon firing shake (e.g. AC/20 cannon or missile volley).</summary>
    public void AddWeaponRecoil(
        double fireTimeSeconds,
        Vec3 muzzleWorldPosition,
        double intensity = 1.0,
        double durationSeconds = 0.48,
        int seed = 202)
    {
        _impulses.Add(new CameraShakeImpulse(
            StartTimeSeconds: fireTimeSeconds,
            DurationSeconds: durationSeconds,
            SourcePosition: muzzleWorldPosition,
            ReferenceDistanceMeters: 42.0,
            AmplitudeMeters: 0.36 * intensity,
            RollAmplitudeDeg: 1.35 * intensity,
            FovPunchDeg: 1.15 * intensity,
            Kind: CameraShakeKind.CannonRecoil,
            Seed: seed));
    }

    /// <summary>Registers an explosive airburst or bunker demolition shockwave shake.</summary>
    public void AddExplosionShockwave(
        double blastTimeSeconds,
        Vec3 blastWorldPosition,
        double intensity = 1.0,
        double durationSeconds = 1.15,
        int seed = 303)
    {
        _impulses.Add(new CameraShakeImpulse(
            StartTimeSeconds: blastTimeSeconds,
            DurationSeconds: durationSeconds,
            SourcePosition: blastWorldPosition,
            ReferenceDistanceMeters: 68.0,
            AmplitudeMeters: 0.54 * intensity,
            RollAmplitudeDeg: 2.10 * intensity,
            FovPunchDeg: 1.45 * intensity,
            Kind: CameraShakeKind.ExplosionShockwave,
            Seed: seed));
    }

    /// <summary>Registers a sustained high-frequency mechanical rattle (AMS CIWS rotary burst).</summary>
    public void AddRotaryVibration(
        double startTimeSeconds,
        double durationSeconds,
        Vec3 mountWorldPosition,
        double intensity = 1.0,
        int seed = 404)
    {
        _impulses.Add(new CameraShakeImpulse(
            StartTimeSeconds: startTimeSeconds,
            DurationSeconds: durationSeconds,
            SourcePosition: mountWorldPosition,
            ReferenceDistanceMeters: 28.0,
            AmplitudeMeters: 0.11 * intensity,
            RollAmplitudeDeg: 0.45 * intensity,
            FovPunchDeg: 0.25 * intensity,
            Kind: CameraShakeKind.RotaryVibration,
            Seed: seed));
    }

    /// <summary>
    /// Evaluates all active impulses at <paramref name="timeSeconds"/> and returns the shaken camera state
    /// while preserving clean orthonormal basis vectors and clamped FOV bounds.
    /// </summary>
    public FilmCameraState Apply(FilmCameraState baseCam, double timeSeconds)
    {
        if (_impulses.Count == 0)
            return baseCam;

        Vec3 forward = (baseCam.Target - baseCam.Eye).Normalized();
        if (forward.Length < 1e-6) forward = Vec3.UnitZ;
        Vec3 right = Vec3.Cross(forward, baseCam.Up).Normalized();
        if (right.Length < 1e-6) right = Vec3.UnitX;
        Vec3 up = Vec3.Cross(right, forward).Normalized();

        double offsetRight = 0.0;
        double offsetUp = 0.0;
        double offsetFwd = 0.0;
        double rollDeg = 0.0;
        double fovDelta = 0.0;

        foreach (var imp in _impulses)
        {
            double dt = timeSeconds - imp.StartTimeSeconds;
            if (dt < 0.0 || dt > imp.DurationSeconds)
                continue;

            double u = dt / System.Math.Max(1e-4, imp.DurationSeconds);
            double dist = (baseCam.Eye - imp.SourcePosition).Length;
            double distScale = 1.0 / (1.0 + System.Math.Pow(dist / System.Math.Max(1.0, imp.ReferenceDistanceMeters), 1.45));
            // Keep at least a subtle cinematic seismic floor so distant colossal impacts still register
            distScale = System.Math.Max(0.18, distScale);

            double p1 = (imp.Seed * 1.6180339) % 6.28318;
            double p2 = (imp.Seed * 2.7182818) % 6.28318;
            double p3 = (imp.Seed * 3.1415926) % 6.28318;

            double sx, sy, sz, sr, sf;
            switch (imp.Kind)
            {
                case CameraShakeKind.FootstepSeismic:
                {
                    // Sharp initial downward ground-slam thump followed by damped seismic rebound & micro-rattle
                    double env = System.Math.Exp(-4.6 * u) * System.Math.Min(1.0, u * 22.0);
                    double slamDrop = -System.Math.Sin(dt * 24.0) * 0.85 - System.Math.Sin(dt * 47.0 + p1) * 0.35;
                    sy = slamDrop * env;
                    sx = (System.Math.Sin(dt * 33.0 + p2) * 0.55 + System.Math.Cos(dt * 61.0 + p3) * 0.25) * env;
                    sz = System.Math.Cos(dt * 29.0 + p1) * 0.22 * env;
                    sr = (System.Math.Sin(dt * 21.0 + p3) * 0.70 + System.Math.Cos(dt * 52.0 + p1) * 0.30) * env;
                    sf = System.Math.Exp(-9.0 * u) * System.Math.Sin(u * System.Math.PI);
                    break;
                }
                case CameraShakeKind.CannonRecoil:
                {
                    double env = System.Math.Exp(-6.2 * u);
                    sx = (System.Math.Sin(dt * 58.0 + p1) * 0.65 + System.Math.Sin(dt * 113.0 + p2) * 0.35) * env;
                    sy = (System.Math.Cos(dt * 49.0 + p2) * 0.75 + System.Math.Sin(dt * 97.0 + p3) * 0.30) * env;
                    sz = -0.65 * env;
                    sr = System.Math.Sin(dt * 42.0 + p3) * env;
                    sf = System.Math.Exp(-10.0 * u);
                    break;
                }
                case CameraShakeKind.ExplosionShockwave:
                {
                    double env = System.Math.Exp(-3.4 * u) * System.Math.Min(1.0, u * 18.0);
                    sx = (System.Math.Sin(dt * 37.0 + p1) * 0.60 + System.Math.Cos(dt * 83.0 + p2) * 0.40) * env;
                    sy = (System.Math.Cos(dt * 31.0 + p2) * 0.70 + System.Math.Sin(dt * 71.0 + p3) * 0.35) * env;
                    sz = System.Math.Sin(dt * 45.0 + p3) * 0.35 * env;
                    sr = (System.Math.Sin(dt * 26.0 + p1) * 0.75 + System.Math.Cos(dt * 67.0 + p2) * 0.25) * env;
                    sf = System.Math.Exp(-5.5 * u);
                    break;
                }
                default: // RotaryVibration
                {
                    double fadeIn = System.Math.Min(1.0, u * 12.0);
                    double fadeOut = System.Math.Min(1.0, (1.0 - u) * 10.0);
                    double env = fadeIn * fadeOut;
                    sx = (System.Math.Sin(dt * 145.0 + p1) * 0.65 + System.Math.Cos(dt * 211.0 + p2) * 0.35) * env;
                    sy = (System.Math.Cos(dt * 131.0 + p2) * 0.65 + System.Math.Sin(dt * 197.0 + p3) * 0.35) * env;
                    sz = 0.0;
                    sr = System.Math.Sin(dt * 117.0 + p3) * env;
                    sf = 0.35 * env;
                    break;
                }
            }

            offsetRight += sx * imp.AmplitudeMeters * distScale;
            offsetUp    += sy * imp.AmplitudeMeters * distScale;
            offsetFwd   += sz * imp.AmplitudeMeters * distScale;
            rollDeg     += sr * imp.RollAmplitudeDeg * distScale;
            fovDelta    += sf * imp.FovPunchDeg * distScale;
        }

        Vec3 shakeWorld = right * offsetRight + up * offsetUp + forward * offsetFwd;
        // Target receives ~55% of eye displacement so horizon & subject vibrate authentically without losing framing
        Vec3 shakenEye = baseCam.Eye + shakeWorld;
        Vec3 shakenTarget = baseCam.Target + shakeWorld * 0.55;

        double rollRad = rollDeg * System.Math.PI / 180.0;
        Vec3 shakenUp = (up * System.Math.Cos(rollRad) + right * System.Math.Sin(rollRad)).Normalized();
        double shakenFov = System.Math.Clamp(baseCam.FovDeg + fovDelta, 18.0, 92.0);

        return baseCam with
        {
            Eye = shakenEye,
            Target = shakenTarget,
            Up = shakenUp,
            FovDeg = shakenFov
        };
    }
}
