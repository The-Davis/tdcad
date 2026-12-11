using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Scene;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Configuration for a procedural or scripted Film Studio render/preview session.
/// Designed to expand cleanly from single-ship showcases to multi-ship fleet battles.
/// </summary>
public sealed record FilmProjectConfig
{
    public string ScenarioId { get; init; } = "avenger_showcase";
    public double DurationSeconds { get; init; } = 15.0;
    public int Fps { get; init; } = 30;
    public int Width { get; init; } = 1280;
    public int Height { get; init; } = 720;
    public int Seed { get; init; } = 1337;
    public string ModelBaseDirectory { get; init; } = "";
    public string OutputPath { get; init; } = "";

    public int TotalFrames => System.Math.Max(1, (int)System.Math.Round(DurationSeconds * Fps));
}

/// <summary>
/// Descriptor for a registered Film Studio scenario (single-ship demo, fleet battle, etc.).
/// </summary>
public sealed record FilmScenarioInfo(
    string Id,
    string DisplayName,
    string Description,
    double DefaultDurationSeconds);

/// <summary>
/// Per-material dynamic emissive &amp; albedo override applied per mesh instance during rendering.
/// Allows engine nozzles, Hellgun blue rail coils, missile thrusters, and the spinal MAC
/// barrel to pulse brightly — OR to flicker and go completely dark during Power Loss!
/// </summary>
public readonly record struct MaterialGlowOverride(
    float EmissiveMultiplier,
    float AdditiveEmissive,
    float TintR,
    float TintG,
    float TintB,
    float TintBlend,
    float AlbedoScale = 1.0f);

/// <summary>
/// One rigid mesh draw call emitted into a film frame.
/// Supports global power/darkening scaling for ship-wide power loss &amp; charred wreck chunks.
/// </summary>
public sealed record MeshDrawCall(
    string AssetId,
    Mat4 ModelMatrix,
    IReadOnlyDictionary<string, MaterialGlowOverride>? MaterialOverrides = null,
    float GlobalEmissiveScale = 1.0f,
    float GlobalAlbedoScale = 1.0f);

/// <summary>
/// Glowing additive plasma/fire particle OR alpha-blended billowing smoke/vapor particle.
/// Supports velocity stretching for crisp high-speed motion streaks.
/// </summary>
public readonly record struct VfxParticle(
    Vec3 Position,
    Vec3 Velocity,
    float Size,
    float StretchFactor,
    float R,
    float G,
    float B,
    float Alpha,
    float CoreWhite = 0.65f,
    bool IsAlphaBlended = false,
    bool IsHeatShimmer = false);

/// <summary>
/// Oriented 3D battle-damage "sticker" decal quad projected onto a ship hull surface
/// (blast scorch, torn armor breach, or glancing energy slash) with optional cooling molten glow.
/// </summary>
public readonly record struct VfxDecal(
    string TexturePath,
    Vec3 Center,
    Vec3 Normal,
    Vec3 Right,
    Vec3 Up,
    float Width,
    float Height,
    float Opacity,
    float HeatGlow01);

/// <summary>
/// Additive volumetric glowing beam or projectile bolt (PD shots, Hellgun railgun bolts,
/// and the heroic stern-to-bow Spinal Mass Accelerator Cannon blast).
/// </summary>
public readonly record struct VfxBeam(
    Vec3 Start,
    Vec3 End,
    float RadiusStart,
    float RadiusEnd,
    float R,
    float G,
    float B,
    float Alpha,
    float CoreWhite = 0.85f);

/// <summary>
/// Multi-segment crackling electrical / gauss arc (Hellgun barrel discharge, Spinal MAC charge surge).
/// </summary>
public sealed record VfxLightningArc(
    IReadOnlyList<Vec3> Points,
    float Width,
    float R,
    float G,
    float B,
    float Alpha);

/// <summary>
/// Expanding glowing 3D shockwave ring perpendicular to Axis (Spinal MAC blast & heavy muzzle blasts).
/// </summary>
public readonly record struct VfxShockRing(
    Vec3 Center,
    Vec3 Axis,
    float Radius,
    float Thickness,
    float R,
    float G,
    float B,
    float Alpha);

/// <summary>
/// Dynamic local point light for cinematic weapon-fire illumination on nearby hull plating.
/// </summary>
public readonly record struct VfxPointLight(
    Vec3 Position,
    float R,
    float G,
    float B,
    float Intensity,
    float Range);

/// <summary>
/// Free 3D cinema camera state for a single frame.
/// </summary>
public readonly record struct FilmCameraState(
    Vec3 Eye,
    Vec3 Target,
    Vec3 Up,
    double FovDeg,
    float ExposureBoost = 1.0f,
    float FlashIntensity = 0.0f);

/// <summary>
/// Complete renderable state of a single Film Studio frame (meshes + VFX + lighting + camera).
/// </summary>
public sealed class FilmFrameState
{
    public double TimeSeconds { get; init; }
    public int FrameIndex { get; init; }
    public FilmCameraState Camera { get; set; }
    public List<MeshDrawCall> Meshes { get; } = [];
    public List<VfxDecal> Decals { get; } = [];
    public List<VfxParticle> Particles { get; } = [];
    public List<VfxBeam> Beams { get; } = [];
    public List<VfxLightningArc> LightningArcs { get; } = [];
    public List<VfxShockRing> ShockRings { get; } = [];
    public List<VfxPointLight> DynamicLights { get; } = [];
    public FilmAtmosphereState? Atmosphere { get; set; }
    public string HudCaption { get; set; } = "";
}

public enum FilmAudioEventKind
{
    MissileBayDoorServo,
    MissileLaunch,
    PointDefenseShot,
    HellgunShot,
    HellgunGaussCrackle,
    SpinalMacCharge,
    SpinalMacBlast,
    ManeuverThrusterPulse,
    // Disabling & Destruction Audio Suite
    PowerDownSpool,
    PowerFlickerBuzz,
    HullImpactHit,
    HullBreachDecompression,
    MetalShearSnap,
    SecondaryExplosion,
    ReactorOverloadAlarm,
    ReactorBreachDetonation,
    // Atmospheric Jet Fighter Audio Suite
    CanopySealServo,
    JetAfterburnerIgnite,
    GearAndWingFoldServo,
    Gau20CannonBurst,
    SonicFlybyWhoosh,
    // Armored Ground Vehicle & Urban Combat Audio Suite
    HeadlightRelayClick,
    DieselEngineRevSurge,
    TireCornerChirp,
    TireScreechBrakeHalt,
    RadarTrackPing,
    TurretHydraulicSlew,
    QuadAutocannonRound,
    PiranhaAerialHit,
    // Tracked Artillery, Swamp & Arrow IV Missile Strike Audio Suite
    LauncherHydraulicElevate,
    BlastDoorOpenClank,
    Arrow4RocketLaunch,
    MissileFinDeploySnap,
    MissileTerminalDive,
    BuildingDemolitionBlast,
    // 100-Ton BattleMech & Freesound CC0 Sample-Backed Combat Audio Suite
    AtlasFootstepHeavy,
    AtlasFootstepQuick,
    AtlasHydraulicServo,
    AtlasAc20Cannon,
    AtlasMediumLaser,
    AtlasMissileSalvo,
    AtlasAmsCiwsBurst,
    AtlasMissileWarning,
    AtlasFlakIntercept,
    AtlasTargetDetonation,
    // Fighter Break-Apart Explosion Audio Library Chains (models/Audio/Explosions/*.WAV)
    FighterExplosionSmallChain,
    FighterExplosionSparksChain,
    FighterExplosionCataclysmChain,
    // Valkyrie Carrier Sortie & Kirov Strike WAV Library Audio Suite
    HangarAmbienceBed,
    HangarBlastDoorOpen,
    TurbineSpoolUp,
    NozzleGimbalServo,
    TorpedoProtonLaunch,
    KirovPulseLaserFire,
    NuclearSuperDetonation
}

/// <summary>
/// Procedural disabling &amp; destruction choreography presets ("prefixes") applicable to capital ships.
/// </summary>
public enum ShipDestructionMode
{
    PowerLoss,
    BattleDamageAndFire,
    HullBreachVenting,
    EnginesShearedOff,
    BridgeDecapitation,
    MagazineCookOff,
    KeelSnapInHalf,
    ReactorBreach,
    FullDestructionReel
}

/// <summary>
/// Engine WAV acoustic profile selector mapped to <c>Models/Audio/Aircraft Engines/</c>.
/// </summary>
public enum EngineSoundProfile
{
    Default = 0,
    SmallInterceptorAW,
    SmallSuperiorityXW,
    SmallStrikeYW,
    SmallHeavyAssaultAG,
    CapitalWarshipCort,
    CapitalEscortFalc
}

/// <summary>
/// Discrete timestamped sound event emitted during simulation for lock-step audio synthesis.
/// </summary>
public readonly record struct FilmAudioEvent(
    double TimeSeconds,
    FilmAudioEventKind Kind,
    float Intensity,
    float Pan,        // -1 (left) .. +1 (right)
    float PitchScale, // 1.0 = nominal
    double DurationSeconds = 0.25,
    EngineSoundProfile EngineProfile = EngineSoundProfile.Default,
    bool Prefer3DStereoFlyby = true);

/// <summary>
/// Continuous per-frame telemetry used to drive engine hum, pulse rate, thruster roar, and MAC hum.
/// </summary>
public readonly record struct FilmAudioTelemetry(
    double TimeSeconds,
    float EngineThrottle,
    float EngineAcceleration01,
    float EnginePulseRateHz,
    float EngineCameraProximity,
    float EngineStereoPan,
    float SpinalMacCharge01,
    int ActiveMissilesCount,
    bool IsAtmosphericJet = false,
    float Afterburner01 = 0f,
    bool IsArmoredGroundVehicle = false,
    float VehicleRpm01 = 0f,
    float VehicleSpeed01 = 0f,
    float TireSkid01 = 0f,
    bool IsTrackedTank = false,
    float MudSplash01 = 0f,
    float RocketFlightProximity = 0f,
    bool IsBattleMech = false,
    EngineSoundProfile EngineProfile = EngineSoundProfile.Default);

/// <summary>
/// Named collection of pre-built static sub-assembly scenes ready for GPU upload.
/// </summary>
public sealed class FilmAssetLibrary
{
    public string BaseDirectory { get; }
    public Dictionary<string, BuiltScene> Assets { get; } = new(StringComparer.OrdinalIgnoreCase);

    public FilmAssetLibrary(string baseDirectory)
    {
        BaseDirectory = baseDirectory;
    }
}

/// <summary>
/// Extensible director contract. Each scenario (single Avenger showcase, multi-ship battle, etc.)
/// prepares its mesh library, pre-simulates deterministic frames + audio events, and provides frames by index.
/// </summary>
public interface IFilmDirector
{
    FilmScenarioInfo Info { get; }
    FilmProjectConfig Config { get; }
    FilmAssetLibrary Assets { get; }
    IReadOnlyList<FilmFrameState> Frames { get; }
    IReadOnlyList<FilmAudioEvent> AudioEvents { get; }
    IReadOnlyList<FilmAudioTelemetry> AudioTelemetry { get; }
}
