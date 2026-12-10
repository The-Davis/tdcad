using Tdcad.Core.Document;
using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;
using Tdcad.Core.Scene;

namespace Tdcad.Core.FilmStudio;

/// <summary>Which cinematic BattleMech showcase clip <see cref="AtlasShowcaseDirector"/> renders.</summary>
public enum AtlasClipKind
{
    /// <summary>100-ton Titan's March beside the 12-story Aegis Command Tower &amp; parked Partisan/Arrow IV with footstep camera shake.</summary>
    CitadelMarch,
    /// <summary>Hostile 6-missile salvo intercepted mid-air by the Atlas's tracking radar &amp; 5-barrel Anti-Missile System (AMS).</summary>
    AmsIntercept,
    /// <summary>Full AS7-D Alpha Strike: Twin Arm Emerald Medium Lasers, 120mm AC/20 Cannon, and 26-missile LRM-10 + SRM-6 barrage obliterating the range bunker.</summary>
    AlphaStrike,
    /// <summary>Complete 28-second IK showcase: 100-ton March past parked vehicles -> Dynamic Combat Pose -> Full Alpha Strike.</summary>
    FullMarchAndAlphaStrike
}

/// <summary>
/// GPU sub-assembly loader &amp; real-time per-frame mesh emitter for the modernized 100-ton <b>AS7-D Atlas</b>.
/// Loads all 16 articulated bones plus independent AMS top-radar rotation and Open/Clenched battle-fist swaps!
/// </summary>
public sealed class AtlasFilmActor
{
    public const string HipsAsset         = "atlas_hips";
    public const string TorsoAsset        = "atlas_torso";
    public const string LeftUpperLegAsset = "atlas_ulleg_body";
    public const string RightUpperLegAsset= "atlas_urleg";
    public const string LowerLegAsset     = "atlas_lowerleg";
    public const string FootAsset         = "atlas_foot";
    public const string LeftShoulderAsset = "atlas_lshoulder_rig";
    public const string RightShoulderAsset= "atlas_rshoulder_rig";
    public const string LeftUpperArmAsset = "atlas_ularm";
    public const string RightUpperArmAsset= "atlas_urarm";
    public const string LowerArmAsset     = "atlas_lowerarm";
    public const string LeftHandAsset     = "atlas_lhand_clenched";
    public const string RightHandAsset    = "atlas_rhand_clenched";
    public const string LeftHandOpenAsset = "atlas_lhand_open";
    public const string AmsBodyAsset      = "atlas_ams_body";
    public const string AmsRadarAsset     = "atlas_ams_radar";

    public static readonly Vec3 AmsMountInLeftUpperLeg = AtlasHandsAndAmsBuilder.AmsMountInLeftUpperLeg;
    public static readonly Vec3 AmsRadarPivotLocal     = new(0.06, 0.78, -0.08);
    public static readonly Vec3 AmsMuzzleLocal         = new(0.06, 0.02,  1.26);

    public FilmAssetLibrary Assets { get; }

    public AtlasFilmActor(string atlasDir, FilmAssetLibrary library)
    {
        Assets = library;
        LoadAllAssets(atlasDir);
    }

    private void LoadAllAssets(string dir)
    {
        if (Assets.Assets.ContainsKey(TorsoAsset))
            return;

        // Ensure standalone rigged shoulder pauldrons exist on disk
        string lShRig = Path.Combine(dir, "AtlasMW4-LShoulder_Rigged.tdcad");
        string rShRig = Path.Combine(dir, "AtlasMW4-RShoulder_Rigged.tdcad");
        if (!File.Exists(lShRig)) AtlasShoulderBuilder.WriteStandaloneShoulderOnly(lShRig, isLeft: true);
        if (!File.Exists(rShRig)) AtlasShoulderBuilder.WriteStandaloneShoulderOnly(rShRig, isLeft: false);

        LoadWhole(HipsAsset,          Path.Combine(dir, AtlasHipsBuilder.HipsFileName), dir);
        LoadWhole(TorsoAsset,         Path.Combine(dir, AtlasTorsoBuilder.TorsoFileName), dir);
        LoadWhole(RightUpperLegAsset, Path.Combine(dir, AtlasUpperLegBuilder.RightUpperLegFileName), dir);
        LoadWhole(LowerLegAsset,      Path.Combine(dir, AtlasLowerLegBuilder.LowerLegFileName), dir);
        LoadWhole(FootAsset,          Path.Combine(dir, AtlasFootBuilder.FootFileName), dir);
        LoadWhole(LeftShoulderAsset,  lShRig, dir);
        LoadWhole(RightShoulderAsset, rShRig, dir);
        LoadWhole(LeftUpperArmAsset,  Path.Combine(dir, AtlasArmBuilder.LeftUpperArmFileName), dir);
        LoadWhole(RightUpperArmAsset, Path.Combine(dir, AtlasArmBuilder.RightUpperArmFileName), dir);
        LoadWhole(LowerArmAsset,      Path.Combine(dir, AtlasArmBuilder.LowerArmFileName), dir);
        LoadWhole(LeftHandAsset,      Path.Combine(dir, AtlasHandsAndAmsBuilder.LeftHandFileName), dir);
        LoadWhole(RightHandAsset,     Path.Combine(dir, AtlasHandsAndAmsBuilder.RightHandFileName), dir);

        // Open left battle-fist variant in memory so the Atlas can flex/clench its fingers mid-shot!
        string openTmp = Path.Combine(Path.GetTempPath(), $"atlas_lhand_open_{Guid.NewGuid():N}.tdcad");
        try
        {
            AtlasHandsAndAmsBuilder.WritePosedHand(openTmp, isLeft: true, AtlasHandFingerPose.OpenHand);
            LoadWhole(LeftHandOpenAsset, openTmp, dir);
        }
        finally
        {
            if (File.Exists(openTmp)) File.Delete(openTmp);
        }

        // Left Upper Leg split from AMS so AMS & its top radar can articulate independently!
        string ulPath = Path.Combine(dir, AtlasUpperLegBuilder.LeftUpperLegFileName);
        var ulDoc = TdcadParser.Parse(File.ReadAllText(ulPath), ulPath);
        Assets.Assets[LeftUpperLegAsset] = BuildFilteredScene(ulDoc, dir, r =>
            !r.Target.Contains("AMS", StringComparison.OrdinalIgnoreCase));

        // AMS split into CIWS battery housing + independent rotating #atlas_ams_radar turret!
        string amsPath = Path.Combine(dir, AtlasHandsAndAmsBuilder.AmsFileName);
        var amsDoc = TdcadParser.Parse(File.ReadAllText(amsPath), amsPath);
        Assets.Assets[AmsBodyAsset] = BuildFilteredScene(amsDoc, dir, r =>
            !r.Target.Equals("#atlas_ams_radar", StringComparison.OrdinalIgnoreCase));
        ExtractSubmodel(amsDoc, "atlas_ams_radar", AmsRadarAsset, dir);
    }

    /// <summary>
    /// Evaluates the full 16-bone Atlas FK rig + AMS turret, appends all GPU draw calls to <paramref name="frame"/>,
    /// and returns world transforms + weapon/AMS anchor positions.
    /// </summary>
    public (AtlasRigWorldState Rig, Vec3 AmsMuzzleWorld, Vec3 AmsForwardWorld, Vec3 AmsRadarWorld) EmitToFrame(
        FilmFrameState frame,
        AtlasMechPose pose,
        double worldHeadingYawDeg = 0.0,
        Vec3 worldOrigin = default,
        double amsYawDeg = 0.0,
        double amsPitchDeg = 0.0,
        double amsRadarYawDeg = 0.0,
        bool leftHandOpen = false,
        float laserGlowBoost = 1.0f,
        float amsRadarGlowBoost = 1.0f,
        float eyeGlowBoost = 1.0f)
    {
        var localState = AtlasMechRig.Evaluate(pose, groundY: 0.0);
        Mat4 worldXform = Mat4.Translation(worldOrigin) * Mat4.RotationY(worldHeadingYawDeg);

        Mat4 W(Mat4 m) => worldXform * m;

        Mat4 mPelvis = W(localState.Pelvis);
        Mat4 mTorso  = W(localState.Torso);
        Mat4 mULLeg  = W(localState.LeftUpperLeg);
        Mat4 mLLLeg  = W(localState.LeftLowerLeg);
        Mat4 mLFoot  = W(localState.LeftFoot);
        Mat4 mURLeg  = W(localState.RightUpperLeg);
        Mat4 mRLLeg  = W(localState.RightLowerLeg);
        Mat4 mRFoot  = W(localState.RightFoot);
        Mat4 mLSh    = W(localState.LeftShoulder);
        Mat4 mLUArm  = W(localState.LeftUpperArm);
        Mat4 mLLArm  = W(localState.LeftLowerArm);
        Mat4 mLHand  = W(localState.LeftHand);
        Mat4 mRSh    = W(localState.RightShoulder);
        Mat4 mRUArm  = W(localState.RightUpperArm);
        Mat4 mRLArm  = W(localState.RightLowerArm);
        Mat4 mRHand  = W(localState.RightHand);

        Dictionary<string, MaterialGlowOverride>? torsoOv = eyeGlowBoost > 1.02f
            ? new Dictionary<string, MaterialGlowOverride>
            {
                ["at_eye_red"] = new(eyeGlowBoost, (eyeGlowBoost - 1f) * 1.4f, 1.0f, 0.14f, 0.08f, 0.25f)
            }
            : null;

        Dictionary<string, MaterialGlowOverride>? armOv = laserGlowBoost > 1.02f
            ? new Dictionary<string, MaterialGlowOverride>
            {
                ["al_laser_glow"] = new(laserGlowBoost, (laserGlowBoost - 1f) * 2.2f, 0.18f, 1.0f, 0.44f, 0.35f)
            }
            : null;

        Dictionary<string, MaterialGlowOverride>? radarOv = amsRadarGlowBoost > 1.02f
            ? new Dictionary<string, MaterialGlowOverride>
            {
                ["am_cyan"]  = new(amsRadarGlowBoost, (amsRadarGlowBoost - 1f) * 1.8f, 0.18f, 0.92f, 1.0f, 0.25f),
                ["am_amber"] = new(amsRadarGlowBoost, (amsRadarGlowBoost - 1f) * 1.4f, 1.0f, 0.62f, 0.12f, 0.25f)
            }
            : null;

        frame.Meshes.Add(new MeshDrawCall(HipsAsset, mPelvis));
        frame.Meshes.Add(new MeshDrawCall(TorsoAsset, mTorso, torsoOv));
        frame.Meshes.Add(new MeshDrawCall(LeftUpperLegAsset, mULLeg));
        frame.Meshes.Add(new MeshDrawCall(LowerLegAsset, mLLLeg));
        frame.Meshes.Add(new MeshDrawCall(FootAsset, mLFoot));
        frame.Meshes.Add(new MeshDrawCall(RightUpperLegAsset, mURLeg));
        frame.Meshes.Add(new MeshDrawCall(LowerLegAsset, mRLLeg));
        frame.Meshes.Add(new MeshDrawCall(FootAsset, mRFoot));

        frame.Meshes.Add(new MeshDrawCall(LeftShoulderAsset, mLSh));
        frame.Meshes.Add(new MeshDrawCall(LeftUpperArmAsset, mLUArm));
        frame.Meshes.Add(new MeshDrawCall(LowerArmAsset, mLLArm, armOv));
        frame.Meshes.Add(new MeshDrawCall(leftHandOpen ? LeftHandOpenAsset : LeftHandAsset, mLHand));

        frame.Meshes.Add(new MeshDrawCall(RightShoulderAsset, mRSh));
        frame.Meshes.Add(new MeshDrawCall(RightUpperArmAsset, mRUArm));
        frame.Meshes.Add(new MeshDrawCall(LowerArmAsset, mRLArm, armOv));
        frame.Meshes.Add(new MeshDrawCall(RightHandAsset, mRHand));

        // Articulated AMS defense pod mounted on Left Upper Leg + independently spinning top tracking radar!
        Mat4 mAms = mULLeg
            * Mat4.Translation(AmsMountInLeftUpperLeg)
            * Mat4.RotationY(amsYawDeg)
            * Mat4.RotationX(-amsPitchDeg);
        Mat4 mAmsRadar = mAms
            * Mat4.Translation(AmsRadarPivotLocal)
            * Mat4.RotationY(amsRadarYawDeg);

        frame.Meshes.Add(new MeshDrawCall(AmsBodyAsset, mAms));
        frame.Meshes.Add(new MeshDrawCall(AmsRadarAsset, mAmsRadar, radarOv));

        var worldState = new AtlasRigWorldState(
            mPelvis, mTorso,
            mULLeg, mLLLeg, mLFoot,
            mURLeg, mRLLeg, mRFoot,
            mLSh, mLUArm, mLLArm, mLHand,
            mRSh, mRUArm, mRLArm, mRHand,
            worldXform.TransformPoint(localState.Ac20MuzzleWorld),
            worldXform.TransformPoint(localState.LeftLaserMuzzleWorld),
            worldXform.TransformPoint(localState.RightLaserMuzzleWorld),
            worldXform.TransformPoint(localState.Lrm10LeftMuzzleWorld),
            worldXform.TransformPoint(localState.Lrm10RightMuzzleWorld),
            worldXform.TransformPoint(localState.Srm6MuzzleWorld),
            localState.LowestFootSoleY);

        Vec3 amsMuzzle = mAms.TransformPoint(AmsMuzzleLocal);
        Vec3 amsFwd    = mAms.TransformDirection(Vec3.UnitZ).Normalized();
        Vec3 amsRadar  = mAmsRadar.TransformPoint(new Vec3(0, 0.34, 0.14));

        return (worldState, amsMuzzle, amsFwd, amsRadar);
    }

    private void LoadWhole(string assetId, string filePath, string texBaseDir)
    {
        var doc = TdcadParser.Parse(File.ReadAllText(filePath), filePath);
        var built = SceneBuilder.Build(doc);
        ResolveTexturesAbsolute(built, texBaseDir);
        Assets.Assets[assetId] = built;
    }

    private BuiltScene BuildFilteredScene(TdcadDocument sourceDoc, string texBaseDir, Func<RefElement, bool> keepRef)
    {
        var filtered = new TdcadDocument { FilePath = sourceDoc.FilePath, Unit = sourceDoc.Unit };
        foreach (var kv in sourceDoc.Materials) filtered.Materials[kv.Key] = kv.Value;
        foreach (var kv in sourceDoc.Layers) filtered.Layers[kv.Key] = kv.Value;
        foreach (var kv in sourceDoc.Submodels) filtered.Submodels[kv.Key] = kv.Value;
        foreach (var line in sourceDoc.Lines)
        {
            if (line.SubmodelScope is null && line.Element is RefElement r && !keepRef(r))
                continue;
            filtered.Lines.Add(line);
        }
        var built = SceneBuilder.Build(filtered);
        ResolveTexturesAbsolute(built, texBaseDir);
        return built;
    }

    private void ExtractSubmodel(TdcadDocument sourceDoc, string subName, string assetId, string texBaseDir)
    {
        if (!sourceDoc.Submodels.TryGetValue(subName, out var subLines)) return;
        var subDoc = new TdcadDocument { FilePath = sourceDoc.FilePath, Unit = sourceDoc.Unit };
        foreach (var kv in sourceDoc.Materials) subDoc.Materials[kv.Key] = kv.Value;
        foreach (var kv in sourceDoc.Layers) subDoc.Layers[kv.Key] = kv.Value;
        foreach (var line in subLines)
        {
            subDoc.Lines.Add(new DocumentLine
            {
                LineNumber = line.LineNumber,
                RawText = line.RawText,
                Element = line.Element,
                SubmodelScope = null
            });
        }
        var built = SceneBuilder.Build(subDoc);
        ResolveTexturesAbsolute(built, texBaseDir);
        Assets.Assets[assetId] = built;
    }

    private static void ResolveTexturesAbsolute(BuiltScene scene, string modelDir)
    {
        foreach (var mat in scene.Materials.Values)
        {
            if (string.IsNullOrWhiteSpace(mat.TexturePath)) continue;
            if (!Path.IsPathRooted(mat.TexturePath))
                mat.TexturePath = Path.GetFullPath(Path.Combine(modelDir, mat.TexturePath));
        }
    }
}

/// <summary>
/// Cinematic Film Studio Director for the modernized 100-ton <b>AS7-D Atlas Assault BattleMech</b>.
/// Drives 3 distinct showcase scenarios set in the 1:1 scale <b>Aegis Command Tower Plaza</b> alongside our parked
/// <b>Partisan AA Vehicle</b> and <b>Arrow IV Assault Vehicle</b>, featuring physically-attenuated
/// <see cref="CameraShakeRig"/> impulses and curated CC0 Freesound stock audio (including Breviceps #557594 footsteps!).
/// </summary>
public sealed class AtlasShowcaseDirector : IFilmDirector
{
    public static readonly FilmScenarioInfo CitadelMarchMetadata = new(
        "atlas_citadel_march",
        "Atlas [Clip 1] — Titan's March & Monumental Scale Showcase",
        "100-ton AS7-D Atlas stomps past the 12-story Aegis Command Tower and parked Partisan AA & Arrow IV vehicles with seismic footstep camera shake and Breviceps mech-walk audio.",
        16.0);

    public static readonly FilmScenarioInfo AmsInterceptMetadata = new(
        "atlas_ams_intercept",
        "Atlas [Clip 2] — Incoming Salvo & AMS Point-Defense Intercept",
        "Hostile 6-missile barrage streaks over the command plaza; Atlas pivots, spins up its dark-metallic AMS tracking radar, and shreds every missile mid-air with rotary CIWS bursts.",
        15.0);

    public static readonly FilmScenarioInfo AlphaStrikeMetadata = new(
        "atlas_alpha_strike",
        "Atlas [Clip 3] — Full Alpha Strike Weapons Showcase",
        "Atlas steps into a braced combat stance and unleashes its complete arsenal: twin emerald Medium Lasers, earth-shaking 120mm AC/20 shots, and a 26-missile LRM-10 + SRM-6 barrage obliterating the range bunker.",
        17.0);

    public static readonly FilmScenarioInfo FullMarchAndAlphaStrikeMetadata = new(
        "atlas_march_and_alpha_strike",
        "Atlas [Full Showcase] — 100-Ton IK March, Dynamic Pose & Alpha Strike",
        "Full 28s IK-grounded showcase: 100-ton AS7-D Atlas marches past the parked Partisan AA & Arrow IV vehicles with zero-slip footplants and ground-hit impact physics, pivots into a crouched dynamic combat pose, and unleashes its complete Alpha Strike on the target bunker.",
        28.0);

    private sealed class SimParticle
    {
        public Vec3 Position, Velocity;
        public double Age, Lifetime, Gravity, Drag;
        public float StartSize, EndSize, R, G, B, Alpha, CoreWhite, StretchFactor;
        public bool IsAlphaBlended;
    }

    private sealed class SimShockRing
    {
        public Vec3 Center, Axis;
        public double Age, Lifetime;
        public float StartRadius, EndRadius, Thickness, R, G, B;
    }

    private sealed class SimDebris
    {
        public string AssetId = AtlasCitadelEnvironment.DebrisChunkAssetId;
        public Vec3 Position, Velocity, RotDeg, AngVelDeg;
        public double Age, Lifetime, Scale;
    }

    private sealed class IncomingMissile
    {
        public Vec3 StartPos, TargetPos;
        public double LaunchTime, InterceptTime;
        public double ArcHeight;
        public bool Intercepted;
        public Vec3 InterceptWorldPos;
    }

    private sealed class SalvoRocket
    {
        public Vec3 StartPos, P1, P2, TargetPos;
        public double LaunchTime, ImpactTime;
        public double ArcHeight, LateralSway;
        public bool Detonated;
    }

    public FilmScenarioInfo Info { get; }
    public FilmProjectConfig Config { get; }
    public AtlasClipKind ClipKind { get; }
    public FilmAssetLibrary Assets { get; }
    public CameraShakeRig CameraShake { get; } = new();
    public IReadOnlyList<FilmFrameState> Frames => _frames;
    public IReadOnlyList<FilmAudioEvent> AudioEvents => _audioEvents;
    public IReadOnlyList<FilmAudioTelemetry> AudioTelemetry => _audioTelemetry;

    private readonly List<FilmFrameState> _frames = [];
    private readonly List<FilmAudioEvent> _audioEvents = [];
    private readonly List<FilmAudioTelemetry> _audioTelemetry = [];

    private readonly AtlasFilmActor _atlas;
    private readonly PartisanVehicleRig _partisan;
    private readonly Arrow4VehicleRig _arrow4;
    private readonly AtlasCitadelEnvironment.CitadelAnchors _anchors;
    private readonly Random _vehicleRng = new(4242);

    public AtlasShowcaseDirector(FilmProjectConfig config, AtlasClipKind clipKind, FilmAssetLibrary? cachedAssets = null)
    {
        Config = config;
        ClipKind = clipKind;
        Info = clipKind switch
        {
            AtlasClipKind.CitadelMarch            => CitadelMarchMetadata,
            AtlasClipKind.AmsIntercept            => AmsInterceptMetadata,
            AtlasClipKind.AlphaStrike             => AlphaStrikeMetadata,
            _                                     => FullMarchAndAlphaStrikeMetadata
        };

        string atlasDir = string.IsNullOrWhiteSpace(config.ModelBaseDirectory)
            ? FilmStudioRegistry.ResolveDefaultAtlasModelDirectory()
            : config.ModelBaseDirectory;
        string partisanDir = FilmStudioRegistry.ResolveDefaultPartisanModelDirectory(atlasDir);
        string arrow4Dir   = FilmStudioRegistry.ResolveDefaultArrow4ModelDirectory(atlasDir);

        Assets = cachedAssets is not null && string.Equals(cachedAssets.BaseDirectory, atlasDir, StringComparison.OrdinalIgnoreCase)
            ? cachedAssets
            : new FilmAssetLibrary(atlasDir);

        _atlas    = new AtlasFilmActor(atlasDir, Assets);
        _partisan = new PartisanVehicleRig(partisanDir, Assets);
        _arrow4   = new Arrow4VehicleRig(arrow4Dir, Assets);
        _anchors  = AtlasCitadelEnvironment.BuildIntoLibrary(Assets, Path.Combine(atlasDir, "textures", "citadel"));

        switch (clipKind)
        {
            case AtlasClipKind.CitadelMarch:            SimulateCitadelMarch(); break;
            case AtlasClipKind.AmsIntercept:            SimulateAmsIntercept(); break;
            case AtlasClipKind.AlphaStrike:             SimulateAlphaStrike();  break;
            default:                                    SimulateFullMarchAndAlphaStrike(); break;
        }
    }

    // =========================================================================
    // CLIP 1: TITAN'S MARCH & MONUMENTAL SCALE SHOWCASE (16.0 s)
    // =========================================================================
    private void SimulateCitadelMarch()
    {
        int totalFrames = Config.TotalFrames;
        double duration = Config.DurationSeconds;
        double dt = 1.0 / System.Math.Max(1, Config.Fps);
        double tScale = duration / 16.0;
        var rng = new Random(Config.Seed ^ 0xA71A501);

        var particles  = new List<SimParticle>(1024);
        var shockRings = new List<SimShockRing>(24);
        var footDecals = new List<VfxDecal>(16);

        // 7 thunderous IK-grounded footsteps walking North past parked Partisan & Arrow IV!
        double centerX = 4.2;
        double startZ  = -8.0;
        var steps = BuildWalkFootstepPlan(
            centerX, startZ, stepCount: 7, stridePerStep: 3.45,
            firstStepStart: 0.08 * tScale, stepDuration: 1.54 * tScale,
            liftHeightMeters: 1.30);

        var controller = new AtlasGaitController(
            new AtlasFootTarget(centerX + 2.55, startZ, 0.0,  2.0),
            new AtlasFootTarget(centerX - 2.55, startZ, 0.0, -2.0),
            steps);
        var suspension = new AtlasSuspensionDynamics();
        double tWalkEnd = 11.15 * tScale;

        // Hydraulic servo on final combat halt + hero torso twist!
        _audioEvents.Add(new FilmAudioEvent(11.65 * tScale, FilmAudioEventKind.AtlasHydraulicServo, 0.90f, 0.05f, 0.92f, 1.10));
        _audioEvents.Add(new FilmAudioEvent(13.10 * tScale, FilmAudioEventKind.AtlasHydraulicServo, 0.78f, -0.10f, 1.05f, 0.90));

        bool prevLeftGrounded = true;
        bool prevRightGrounded = true;
        int footImpactSeed = 100;

        for (int f = 0; f < totalFrames; f++)
        {
            double t = f * dt;
            double sT = t / tScale;

            double crouchBlend = SmoothStep(tWalkEnd - 0.35 * tScale, tWalkEnd + 1.85 * tScale, t);
            bool leftHandOpen = sT >= 12.6 && sT <= 13.85;

            var ik = StepAtlasIkWithGroundHits(
                controller, suspension, AtlasMechPose.ConceptArtHero, crouchBlend,
                t, dt, FilmAudioEventKind.AtlasFootstepHeavy,
                ref prevLeftGrounded, ref prevRightGrounded, ref footImpactSeed,
                particles, shockRings, footDecals, rng);

            double pelvisX = ik.WorldState.Pelvis.M03;
            double pelvisZ = ik.WorldState.Pelvis.M23;

            var frame = new FilmFrameState
            {
                TimeSeconds = t,
                FrameIndex = f,
                Atmosphere = AtlasCitadelEnvironment.CreateHeroAtmosphere(t, dramaticCombatSky: false),
                HudCaption = sT < 5.5
                    ? "AS7-D ATLAS (100 TONS / 17.8 m) — IK GROUNDED MARCH"
                    : sT < 11.2
                        ? "SCALE COMPARISON — ZERO-SLIP FOOTPLANTS PAST PARTISAN AA & ARROW IV"
                        : "CONCEPT-ART COMBAT HALT — FULL KINEMATIC RIG"
            };

            EmitStaticPlazaAndParkedVehicles(frame, t, includeBunker: false, bunkerBlastTime: -1);

            _atlas.EmitToFrame(
                frame, ik.Pose,
                worldHeadingYawDeg: 0.0,
                worldOrigin: Vec3.Zero,
                amsRadarYawDeg: 25.0 * System.Math.Sin(t * 1.4),
                leftHandOpen: leftHandOpen,
                eyeGlowBoost: sT > 11.5 ? 1.85f : 1.25f);

            StepVfx(particles, shockRings, null, dt, frame, footDecals);

            FilmCameraState baseCam;
            if (sT < 5.2)
            {
                double u = SmoothStep(0.0, 5.2, sT);
                Vec3 eye = Vec3.Lerp(new Vec3(-2.4, 2.0, 18.5), new Vec3(-4.0, 2.5, 22.0), u);
                Vec3 target = new(pelvisX - 0.8, 9.2 + u * 1.4, pelvisZ + 1.0);
                baseCam = new FilmCameraState(eye, target, Vec3.UnitY, 46.0 - u * 4.0);
            }
            else if (sT < 10.8)
            {
                double u = SmoothStep(5.2, 10.8, sT);
                Vec3 eye = Vec3.Lerp(new Vec3(22.5, 4.4, 30.5), new Vec3(19.5, 6.8, 39.5), u);
                Vec3 target = new(-1.2, 9.8, pelvisZ + 2.0);
                baseCam = new FilmCameraState(eye, target, Vec3.UnitY, 44.0);
            }
            else
            {
                double u = SmoothStep(10.8, 16.0, sT);
                double ang = (-22.0 + u * 52.0) * System.Math.PI / 180.0;
                double dist = 25.5 - u * 3.5;
                Vec3 eye = new(pelvisX + System.Math.Sin(ang) * dist, 3.0 + u * 6.4, pelvisZ + System.Math.Cos(ang) * dist);
                Vec3 target = new(pelvisX - 0.5, 8.8 + u * 0.8, pelvisZ + 0.5);
                baseCam = new FilmCameraState(eye, target, Vec3.UnitY, 42.0 - u * 3.0);
            }

            frame.Camera = CameraShake.Apply(baseCam, t);
            _frames.Add(frame);
            _audioTelemetry.Add(new FilmAudioTelemetry(t, 0.55f, 0.25f, 2.2f, 0.90f, 0f, 0f, 0, IsBattleMech: true));
        }
    }

    // =========================================================================
    // CLIP 2: INCOMING SALVO & AMS POINT-DEFENSE INTERCEPT (15.0 s)
    // =========================================================================
    private void SimulateAmsIntercept()
    {
        int totalFrames = Config.TotalFrames;
        double duration = Config.DurationSeconds;
        double dt = 1.0 / System.Math.Max(1, Config.Fps);
        double tScale = duration / 15.0;
        var rng = new Random(Config.Seed ^ 0xA11502);

        var particles  = new List<SimParticle>(1536);
        var shockRings = new List<SimShockRing>(32);
        var debris     = new List<SimDebris>(128);
        var footDecals = new List<VfxDecal>(8);

        double centerX = 4.2;
        double baseZ   = 17.8;

        // Single defensive pivot step widening left stance foot onto exact ground!
        var controller = new AtlasGaitController(
            new AtlasFootTarget(centerX + 2.55, baseZ, 0.0, 4.0),
            new AtlasFootTarget(centerX - 2.55, baseZ - 0.8, 0.0, -8.0),
            [
                new AtlasFootstepPlan(
                    IsLeft: true,
                    TargetX: centerX + 3.25,
                    TargetZ: baseZ + 1.85,
                    TargetYawDeg: 22.0,
                    StepStartTime: 1.95 * tScale,
                    StepDuration: 1.15 * tScale,
                    LiftHeightMeters: 1.15)
            ]);
        var suspension = new AtlasSuspensionDynamics();

        // 6 hostile incoming missiles arching down from across the skyline toward the Atlas & Command Plaza!
        var missiles = new List<IncomingMissile>
        {
            new() { StartPos = new Vec3( 28, 66, 138), TargetPos = new Vec3(4.5, 11.5, 18.0), LaunchTime = 0.60 * tScale, InterceptTime =  5.15 * tScale, ArcHeight = 14 },
            new() { StartPos = new Vec3( -6, 72, 146), TargetPos = new Vec3(3.2, 12.2, 18.0), LaunchTime = 1.15 * tScale, InterceptTime =  6.45 * tScale, ArcHeight = 16 },
            new() { StartPos = new Vec3( 42, 62, 142), TargetPos = new Vec3(5.0, 10.8, 18.0), LaunchTime = 1.85 * tScale, InterceptTime =  7.75 * tScale, ArcHeight = 13 },
            new() { StartPos = new Vec3( 12, 76, 150), TargetPos = new Vec3(4.0, 13.0, 18.0), LaunchTime = 2.65 * tScale, InterceptTime =  9.15 * tScale, ArcHeight = 18 },
            new() { StartPos = new Vec3(-14, 68, 148), TargetPos = new Vec3(-5.0, 6.0, 14.0), LaunchTime = 3.45 * tScale, InterceptTime = 10.55 * tScale, ArcHeight = 15 },
            new() { StartPos = new Vec3( 22, 64, 140), TargetPos = new Vec3(4.2, 12.5, 18.0), LaunchTime = 4.30 * tScale, InterceptTime = 12.10 * tScale, ArcHeight = 10 }
        };

        _audioEvents.Add(new FilmAudioEvent(0.35 * tScale, FilmAudioEventKind.AtlasMissileWarning, 0.85f, 0.0f, 1.0f, 3.0 * tScale));
        _audioEvents.Add(new FilmAudioEvent(3.05 * tScale, FilmAudioEventKind.AtlasHydraulicServo, 0.85f, -0.20f, 1.05f, 0.95));

        for (int i = 0; i < missiles.Count; i++)
        {
            var m = missiles[i];
            double burstStart = m.InterceptTime - 0.88 * tScale;
            double burstDur   = 0.92 * tScale;
            _audioEvents.Add(new FilmAudioEvent(burstStart, FilmAudioEventKind.AtlasAmsCiwsBurst, 1.05f, -0.22f, 1.0f + i * 0.02f, burstDur));
            CameraShake.AddRotaryVibration(burstStart, burstDur, new Vec3(7.0, 8.8, 17.5), intensity: 0.85, seed: 300 + i * 11);

            _audioEvents.Add(new FilmAudioEvent(m.InterceptTime, FilmAudioEventKind.AtlasFlakIntercept, 1.15f + (i == 5 ? 0.25f : 0f), (i % 2 == 0) ? 0.22f : -0.22f, 0.96f + i * 0.03f, 1.85));
            double uInt = (m.InterceptTime - m.LaunchTime) / (5.6 * tScale);
            Vec3 intPos = EvalArc(m.StartPos, m.TargetPos, System.Math.Clamp(uInt, 0.1, 0.92), m.ArcHeight);
            m.InterceptWorldPos = intPos;
            CameraShake.AddExplosionShockwave(m.InterceptTime, intPos, intensity: i == 5 ? 1.35 : 0.82, durationSeconds: 0.95, seed: 400 + i * 19);
        }

        var amsStance = AtlasMechPose.ConceptArtHero with
        {
            PelvisYawDeg = 18.0,
            TorsoYawDeg = -10.0,
            LeftShoulderPitchDeg = -16.0,
            LeftShoulderRollDeg = 22.0,
            LeftElbowPitchDeg = 32.0
        };
        var braceShieldPose = amsStance with
        {
            TorsoPitchDeg = 9.0,
            LeftShoulderPitchDeg = -52.0,
            LeftShoulderRollDeg = 12.0,
            LeftElbowPitchDeg = -18.0,
            RightShoulderRollDeg = -24.0
        };

        bool prevLeftGrounded = true;
        bool prevRightGrounded = true;
        int footSeed = 210;

        for (int f = 0; f < totalFrames; f++)
        {
            double t = f * dt;
            double sT = t / tScale;

            double pivotBlend = SmoothStep(2.0 * tScale, 3.2 * tScale, t);
            AtlasMechPose armOverlay = amsStance;
            if (sT > 11.3 && sT < 13.8)
            {
                double shieldU = sT < 12.15
                    ? SmoothStep(11.3, 12.15, sT)
                    : 1.0 - SmoothStep(12.4, 13.8, sT);
                armOverlay = LerpPose(amsStance, braceShieldPose, shieldU);
            }

            var ik = StepAtlasIkWithGroundHits(
                controller, suspension, armOverlay, pivotBlend,
                t, dt, FilmAudioEventKind.AtlasFootstepQuick,
                ref prevLeftGrounded, ref prevRightGrounded, ref footSeed,
                particles, shockRings, footDecals, rng);

            IncomingMissile? tracked = null;
            bool amsFiring = false;
            int activeMissileCount = 0;
            foreach (var m in missiles)
            {
                if (t >= m.LaunchTime && t < m.InterceptTime)
                {
                    activeMissileCount++;
                    if (tracked is null) tracked = m;
                    if (t >= m.InterceptTime - 0.90 * tScale)
                        amsFiring = true;
                }
            }

            double amsYaw = 0.0, amsPitch = 28.0, radarYaw = t * 140.0;
            Vec3 trackedPos = new(14.0, 38.0, 75.0);
            if (tracked is not null)
            {
                double u = System.Math.Clamp((t - tracked.LaunchTime) / (5.6 * tScale), 0.0, 0.95);
                trackedPos = EvalArc(tracked.StartPos, tracked.TargetPos, u, tracked.ArcHeight);
                Vec3 roughAms = new(centerX + 1.0, 8.8, baseZ - 0.5);
                Vec3 toTgt = (trackedPos - roughAms).Normalized();
                amsYaw = System.Math.Atan2(toTgt.X, toTgt.Z) * 180.0 / System.Math.PI - 36.0;
                amsYaw = System.Math.Clamp(amsYaw, -48.0, 48.0);
                amsPitch = System.Math.Asin(System.Math.Clamp(toTgt.Y, -0.2, 0.92)) * 180.0 / System.Math.PI;
                radarYaw = amsYaw * 0.4 + System.Math.Sin(t * 22.0) * 6.0;
            }

            var frame = new FilmFrameState
            {
                TimeSeconds = t,
                FrameIndex = f,
                Atmosphere = AtlasCitadelEnvironment.CreateHeroAtmosphere(t, dramaticCombatSky: true),
                HudCaption = sT < 3.5
                    ? "WARNING — HOSTILE 6-MISSILE SALVO INBOUND OVER AEGIS PLAZA"
                    : sT < 12.5
                        ? "ANTI-MISSILE SYSTEM (AMS) ACTIVE — 5-BARREL CIWS INTERCEPT"
                        : "ALL 6 INCOMING MISSILES NEUTRALIZED — ZERO PLAZA DAMAGE"
            };

            EmitStaticPlazaAndParkedVehicles(frame, t, includeBunker: false, bunkerBlastTime: -1, partisanRadarTrackTarget: trackedPos);

            var (_, amsMuzzle, amsFwd, amsRadarPos) = _atlas.EmitToFrame(
                frame, ik.Pose,
                worldHeadingYawDeg: 0.0,
                worldOrigin: Vec3.Zero,
                amsYawDeg: amsYaw,
                amsPitchDeg: amsPitch,
                amsRadarYawDeg: radarYaw,
                amsRadarGlowBoost: tracked is not null ? 2.6f : 1.1f,
                eyeGlowBoost: 1.9f);

            foreach (var m in missiles)
            {
                if (t < m.LaunchTime) continue;

                if (t < m.InterceptTime)
                {
                    double u = System.Math.Clamp((t - m.LaunchTime) / (5.6 * tScale), 0.0, 0.95);
                    var (pos, dir) = EvaluateParabolicArc(m.StartPos, m.TargetPos, u, m.ArcHeight);

                    Mat4 mMat = BuildOrientedMatrix(pos, dir, (t - m.LaunchTime) * 140.0);
                    frame.Meshes.Add(new MeshDrawCall(AtlasCitadelEnvironment.IncomingMissileAssetId, mMat));

                    frame.Beams.Add(new VfxBeam(pos - dir * 1.1, pos - dir * 4.2, 0.24f, 0.06f, 1.0f, 0.56f, 0.14f, 0.95f, 0.90f));
                    frame.DynamicLights.Add(new VfxPointLight(pos - dir * 1.5, 1.0f, 0.52f, 0.14f, 18f, 22f));

                    particles.Add(new SimParticle
                    {
                        Position = pos - dir * 1.8,
                        Velocity = -dir * 4.0 + RandVec(rng, 1.4),
                        Age = 0, Lifetime = 1.65, Gravity = 0.6, Drag = 1.2,
                        StartSize = 0.65f, EndSize = 3.2f,
                        R = 0.82f, G = 0.80f, B = 0.78f, Alpha = 0.42f, IsAlphaBlended = true
                    });
                }
                else if (!m.Intercepted)
                {
                    m.Intercepted = true;
                    SpawnAirburstExplosion(particles, shockRings, debris, m.InterceptWorldPos, rng, scale: 1.15);
                    frame.DynamicLights.Add(new VfxPointLight(m.InterceptWorldPos, 1.0f, 0.62f, 0.18f, 140f, 85f));
                }
            }

            if (amsFiring && tracked is not null)
            {
                Vec3 aimDir = (trackedPos - amsMuzzle).Normalized();
                double distToMsl = (trackedPos - amsMuzzle).Length;

                frame.DynamicLights.Add(new VfxPointLight(amsRadarPos, 0.15f, 0.88f, 1.0f, 14f, 12f));
                frame.DynamicLights.Add(new VfxPointLight(amsMuzzle + aimDir * 0.6, 1.0f, 0.72f, 0.28f, 48f, 26f));

                for (int b = 0; b < 3; b++)
                {
                    double phase = ((f * 0.37 + b * 0.333) % 1.0);
                    double d0 = System.Math.Max(0.4, phase * distToMsl - 5.5);
                    double d1 = System.Math.Min(distToMsl, phase * distToMsl + 2.5);
                    Vec3 jitter = RandVec(rng, 0.22 * phase);
                    Vec3 p0 = amsMuzzle + aimDir * d0 + jitter;
                    Vec3 p1 = amsMuzzle + aimDir * d1 + jitter;
                    frame.Beams.Add(new VfxBeam(p0, p1, 0.10f, 0.07f, 1.0f, 0.82f, 0.34f, 0.96f, 0.95f));
                }

                particles.Add(new SimParticle
                {
                    Position = amsMuzzle + aimDir * 0.35,
                    Velocity = aimDir * 16.0 + RandVec(rng, 3.0),
                    Age = 0, Lifetime = 0.08, Gravity = 0, Drag = 2.0,
                    StartSize = 0.85f, EndSize = 1.45f,
                    R = 1.0f, G = 0.78f, B = 0.30f, Alpha = 0.95f, CoreWhite = 0.92f
                });
                if (f % 2 == 0)
                {
                    particles.Add(new SimParticle
                    {
                        Position = amsMuzzle + aimDir * 0.6,
                        Velocity = aimDir * 5.0 + new Vec3(0, 1.8, 0) + RandVec(rng, 1.4),
                        Age = 0, Lifetime = 0.85, Gravity = 0.5, Drag = 1.8,
                        StartSize = 0.45f, EndSize = 2.1f,
                        R = 0.86f, G = 0.86f, B = 0.88f, Alpha = 0.34f, IsAlphaBlended = true
                    });
                }
            }
            else if (sT > 12.2 && f % 3 == 0)
            {
                particles.Add(new SimParticle
                {
                    Position = amsMuzzle + amsFwd * 0.2,
                    Velocity = new Vec3(0.4, 2.2, 0.2) + RandVec(rng, 0.4),
                    Age = 0, Lifetime = 1.2, Gravity = 0.4, Drag = 1.0,
                    StartSize = 0.28f, EndSize = 1.15f,
                    R = 0.90f, G = 0.92f, B = 0.96f, Alpha = 0.28f, IsAlphaBlended = true
                });
            }

            StepVfx(particles, shockRings, debris, dt, frame, footDecals);

            FilmCameraState baseCam;
            if (sT < 3.0)
            {
                double u = SmoothStep(0.0, 3.0, sT);
                Vec3 eye = Vec3.Lerp(new Vec3(14.5, 4.2, 3.5), new Vec3(12.0, 5.6, 5.0), u);
                Vec3 target = Vec3.Lerp(new Vec3(10.0, 32.0, 62.0), new Vec3(7.2, 11.2, 22.0), u);
                baseCam = new FilmCameraState(eye, target, Vec3.UnitY, 48.0);
            }
            else if (sT < 6.8)
            {
                double u = SmoothStep(3.0, 6.8, sT);
                Vec3 eye = Vec3.Lerp(new Vec3(13.8, 9.2, 22.8), new Vec3(16.2, 10.2, 26.5), u);
                Vec3 target = Vec3.Lerp(amsMuzzle + new Vec3(-0.6, 0.5, 0.5), new Vec3(8.5, 16.0, 36.0), u * 0.65);
                baseCam = new FilmCameraState(eye, target, Vec3.UnitY, 40.0 + u * 6.0);
            }
            else if (sT < 12.6)
            {
                double u = SmoothStep(6.8, 12.6, sT);
                Vec3 eye = Vec3.Lerp(new Vec3(17.5, 5.2, 1.5), new Vec3(19.5, 4.4, 3.5), u);
                Vec3 target = Vec3.Lerp(new Vec3(9.0, 22.0, 52.0), new Vec3(7.0, 17.0, 34.0), u);
                baseCam = new FilmCameraState(eye, target, Vec3.UnitY, 50.0);
            }
            else
            {
                double u = SmoothStep(12.6, 15.0, sT);
                Vec3 eye = Vec3.Lerp(new Vec3(16.5, 5.0, 38.5), new Vec3(13.5, 6.2, 34.0), u);
                Vec3 target = new(4.5, 10.5, 18.0);
                baseCam = new FilmCameraState(eye, target, Vec3.UnitY, 42.0);
            }

            frame.Camera = CameraShake.Apply(baseCam, t);
            _frames.Add(frame);
            _audioTelemetry.Add(new FilmAudioTelemetry(t, 0.65f, 0.35f, 2.6f, 0.92f, 0f, 0f, activeMissileCount, IsBattleMech: true));
        }
    }

    // =========================================================================
    // CLIP 3: FULL ALPHA STRIKE WEAPONS SHOWCASE (17.0 s)
    // =========================================================================
    private void SimulateAlphaStrike()
    {
        double tScale = Config.DurationSeconds / 17.0;
        var steps = new List<AtlasFootstepPlan>
        {
            new(IsLeft: false, TargetX: 1.50, TargetZ: 15.8, TargetYawDeg: -10.0,
                StepStartTime: 0.15 * tScale, StepDuration: 1.30 * tScale, LiftHeightMeters: 1.22),
            new(IsLeft: true, TargetX: 7.60, TargetZ: 19.2, TargetYawDeg: 26.0,
                StepStartTime: 1.50 * tScale, StepDuration: 1.40 * tScale, LiftHeightMeters: 1.32)
        };
        var controller = new AtlasGaitController(
            new AtlasFootTarget(6.75, 12.0, 0.0,  2.0),
            new AtlasFootTarget(1.65, 12.0, 0.0, -2.0),
            steps);

        SimulateAlphaStrikeChoreography(
            controller,
            defaultDuration: 17.0,
            marchEndScaleT: 3.10,
            poseHoldEndScaleT: 3.45,
            tLaser1StartScaleT: 3.70, tLaser1EndScaleT: 4.65,
            tLaser2StartScaleT: 4.85, tLaser2EndScaleT: 5.80,
            tAc1ScaleT: 7.35, tAc2ScaleT: 8.85,
            tSalvoStartScaleT: 10.65,
            tBunkerCollapseScaleT: 13.45,
            includeAct1WalkShots: false);
    }

    // =========================================================================
    // CLIP 4: FULL 28s IK MARCH PAST VEHICLES -> DYNAMIC POSE -> ALPHA STRIKE
    // =========================================================================
    private void SimulateFullMarchAndAlphaStrike()
    {
        double tScale = Config.DurationSeconds / 28.0;
        const double centerX = 4.2;
        const double startZ  = -3.0;

        // Act 1 (0..12.1 s): 7 heavy footsteps marching North past parked Partisan AA (Z=10.5) & Arrow IV (Z=25.0)
        var steps = BuildWalkFootstepPlan(
            centerX, startZ, stepCount: 7, stridePerStep: 3.20,
            firstStepStart: 0.12 * tScale, stepDuration: 1.66 * tScale,
            liftHeightMeters: 1.32);

        // Act 2 (12.15..15.35 s): Heavy combat pivot into crouched wide Concept-Art Dynamic Pose!
        steps.Add(new AtlasFootstepPlan(
            IsLeft: false, TargetX: 1.45, TargetZ: 18.2, TargetYawDeg: -10.0,
            StepStartTime: 12.18 * tScale, StepDuration: 1.48 * tScale, LiftHeightMeters: 1.15));
        steps.Add(new AtlasFootstepPlan(
            IsLeft: true, TargetX: 7.65, TargetZ: 21.6, TargetYawDeg: 26.0,
            StepStartTime: 13.75 * tScale, StepDuration: 1.55 * tScale, LiftHeightMeters: 1.38));

        var controller = new AtlasGaitController(
            new AtlasFootTarget(centerX + 2.55, startZ, 0.0,  2.0),
            new AtlasFootTarget(centerX - 2.55, startZ, 0.0, -2.0),
            steps);

        SimulateAlphaStrikeChoreography(
            controller,
            defaultDuration: 28.0,
            marchEndScaleT: 11.95,
            poseHoldEndScaleT: 16.25,
            tLaser1StartScaleT: 16.70, tLaser1EndScaleT: 17.65,
            tLaser2StartScaleT: 17.85, tLaser2EndScaleT: 18.80,
            tAc1ScaleT: 19.90, tAc2ScaleT: 21.25,
            tSalvoStartScaleT: 22.35,
            tBunkerCollapseScaleT: 25.05,
            includeAct1WalkShots: true);
    }

    private void SimulateAlphaStrikeChoreography(
        AtlasGaitController controller,
        double defaultDuration,
        double marchEndScaleT,
        double poseHoldEndScaleT,
        double tLaser1StartScaleT, double tLaser1EndScaleT,
        double tLaser2StartScaleT, double tLaser2EndScaleT,
        double tAc1ScaleT, double tAc2ScaleT,
        double tSalvoStartScaleT,
        double tBunkerCollapseScaleT,
        bool includeAct1WalkShots)
    {
        int totalFrames = Config.TotalFrames;
        double duration = Config.DurationSeconds;
        double dt = 1.0 / System.Math.Max(1, Config.Fps);
        double tScale = duration / defaultDuration;
        var rng = new Random(Config.Seed ^ 0xA1FA57);

        var particles  = new List<SimParticle>(2048);
        var shockRings = new List<SimShockRing>(48);
        var debris     = new List<SimDebris>(256);
        var footDecals = new List<VfxDecal>(16);
        var suspension = new AtlasSuspensionDynamics();

        Vec3 bunkerHitCenter = _anchors.BunkerCenter + new Vec3(0.0, 4.8, -4.8);
        double tBunkerCollapse = tBunkerCollapseScaleT * tScale;

        double tLaser1Start = tLaser1StartScaleT * tScale, tLaser1End = tLaser1EndScaleT * tScale;
        double tLaser2Start = tLaser2StartScaleT * tScale, tLaser2End = tLaser2EndScaleT * tScale;
        double tAc1 = tAc1ScaleT * tScale, tAc1Hit = (tAc1ScaleT + 0.33) * tScale;
        double tAc2 = tAc2ScaleT * tScale, tAc2Hit = (tAc2ScaleT + 0.33) * tScale;

        _audioEvents.Add(new FilmAudioEvent((marchEndScaleT + 0.45) * tScale, FilmAudioEventKind.AtlasHydraulicServo, 0.90f, 0.0f, 0.94f, 1.05));
        if (includeAct1WalkShots)
            _audioEvents.Add(new FilmAudioEvent((poseHoldEndScaleT - 1.05) * tScale, FilmAudioEventKind.AtlasHydraulicServo, 0.85f, -0.10f, 1.02f, 0.90));

        _audioEvents.Add(new FilmAudioEvent(tLaser1Start, FilmAudioEventKind.AtlasMediumLaser, 1.05f, -0.22f, 1.00f, 1.05));
        _audioEvents.Add(new FilmAudioEvent(tLaser1Start + 0.06 * tScale, FilmAudioEventKind.AtlasMediumLaser, 1.05f, 0.22f, 1.06f, 1.05));
        _audioEvents.Add(new FilmAudioEvent(tLaser2Start, FilmAudioEventKind.AtlasMediumLaser, 1.08f, -0.20f, 0.98f, 1.05));
        _audioEvents.Add(new FilmAudioEvent(tLaser2Start + 0.05 * tScale, FilmAudioEventKind.AtlasMediumLaser, 1.08f, 0.20f, 1.04f, 1.05));

        _audioEvents.Add(new FilmAudioEvent((tAc1ScaleT - 0.80) * tScale, FilmAudioEventKind.AtlasHydraulicServo, 0.82f, 0.12f, 0.88f, 0.85));
        _audioEvents.Add(new FilmAudioEvent(tAc1, FilmAudioEventKind.AtlasAc20Cannon, 1.30f, 0.18f, 0.96f, 2.35));
        _audioEvents.Add(new FilmAudioEvent(tAc1Hit, FilmAudioEventKind.AtlasFlakIntercept, 0.85f, 0.05f, 0.84f, 1.65));
        _audioEvents.Add(new FilmAudioEvent(tAc2, FilmAudioEventKind.AtlasAc20Cannon, 1.35f, 0.18f, 0.92f, 2.35));
        _audioEvents.Add(new FilmAudioEvent(tAc2Hit, FilmAudioEventKind.AtlasFlakIntercept, 0.92f, -0.05f, 0.80f, 1.75));
        CameraShake.AddWeaponRecoil(tAc1, new Vec3(2.0, 11.5, 21.5), intensity: 1.35, durationSeconds: 0.62, seed: 601);
        CameraShake.AddWeaponRecoil(tAc2, new Vec3(2.0, 11.5, 21.5), intensity: 1.45, durationSeconds: 0.66, seed: 602);
        CameraShake.AddExplosionShockwave(tAc1Hit, bunkerHitCenter, intensity: 0.65, durationSeconds: 0.80, seed: 603);
        CameraShake.AddExplosionShockwave(tAc2Hit, bunkerHitCenter, intensity: 0.72, durationSeconds: 0.85, seed: 604);

        var salvoRockets = new List<SalvoRocket>(26);
        for (int i = 0; i < 26; i++)
        {
            double lTime = (tSalvoStartScaleT + i * 0.072) * tScale;
            double flightDur = (2.55 + (i % 5) * 0.14) * tScale;
            Vec3 spread = new((rng.NextDouble() * 2 - 1) * 6.5, (rng.NextDouble() * 2 - 1) * 3.5, (rng.NextDouble() * 2 - 1) * 3.0);
            salvoRockets.Add(new SalvoRocket
            {
                LaunchTime = lTime,
                ImpactTime = lTime + flightDur,
                TargetPos = bunkerHitCenter + spread,
                ArcHeight = i < 20 ? 15.0 + (i % 4) * 3.5 : 5.5 + (i % 3) * 1.8,
                LateralSway = (i % 2 == 0 ? 1.0 : -1.0) * (1.8 + (i % 3) * 1.2)
            });
        }
        _audioEvents.Add(new FilmAudioEvent((tSalvoStartScaleT - 0.03) * tScale, FilmAudioEventKind.AtlasMissileSalvo, 1.15f, -0.22f, 0.96f, 2.20));
        _audioEvents.Add(new FilmAudioEvent((tSalvoStartScaleT + 0.53) * tScale, FilmAudioEventKind.AtlasMissileSalvo, 1.12f,  0.22f, 1.04f, 2.10));
        _audioEvents.Add(new FilmAudioEvent((tSalvoStartScaleT + 1.13) * tScale, FilmAudioEventKind.AtlasMissileSalvo, 1.08f, -0.10f, 1.00f, 1.80));
        CameraShake.AddRotaryVibration(tSalvoStartScaleT * tScale, 2.10 * tScale, new Vec3(4.2, 13.5, 20.0), intensity: 0.90, seed: 701);

        _audioEvents.Add(new FilmAudioEvent(tBunkerCollapse, FilmAudioEventKind.AtlasTargetDetonation, 1.38f, 0.0f, 0.95f, 3.80));
        _audioEvents.Add(new FilmAudioEvent(tBunkerCollapse + 0.45 * tScale, FilmAudioEventKind.AtlasFlakIntercept, 1.05f, -0.25f, 0.88f, 1.80));
        _audioEvents.Add(new FilmAudioEvent(tBunkerCollapse + 0.90 * tScale, FilmAudioEventKind.AtlasFlakIntercept, 0.98f,  0.28f, 0.82f, 1.80));
        CameraShake.AddExplosionShockwave(tBunkerCollapse, bunkerHitCenter, intensity: 1.55, durationSeconds: 1.55, seed: 801);
        CameraShake.AddExplosionShockwave(tBunkerCollapse + 0.48 * tScale, bunkerHitCenter, intensity: 1.10, durationSeconds: 1.15, seed: 802);

        var heroCombatPose = AtlasMechPose.ConceptArtHero with
        {
            PelvisYawDeg = 14.0,
            PelvisPitchDeg = 4.0,
            PelvisRollDeg = -2.5,
            TorsoYawDeg = -16.0,
            TorsoPitchDeg = 6.0,
            LeftShoulderPitchDeg = 4.0,  LeftShoulderRollDeg = 18.0,  LeftElbowPitchDeg = 54.0,
            RightShoulderPitchDeg = 8.0, RightShoulderRollDeg = -22.0, RightElbowPitchDeg = 48.0
        };
        var laserAimPose = heroCombatPose with
        {
            PelvisYawDeg = 4.0,
            TorsoYawDeg = -4.0,
            LeftShoulderPitchDeg = -18.0,  LeftShoulderRollDeg = 8.0,  LeftElbowPitchDeg = 8.0,
            RightShoulderPitchDeg = -18.0, RightShoulderRollDeg = -8.0, RightElbowPitchDeg = 8.0
        };
        var ac20AimPose = heroCombatPose with
        {
            PelvisYawDeg = 10.0,
            TorsoYawDeg = -8.0,
            TorsoPitchDeg = 4.0,
            RightShoulderRollDeg = -22.0, RightElbowPitchDeg = 44.0,
            LeftShoulderRollDeg = 16.0,   LeftElbowPitchDeg = 42.0
        };
        var salvoBracePose = heroCombatPose with
        {
            PelvisYawDeg = 6.0,
            TorsoYawDeg = -4.0,
            TorsoPitchDeg = -6.0,
            RightShoulderRollDeg = -24.0, RightElbowPitchDeg = 50.0,
            LeftShoulderRollDeg = 22.0,   LeftElbowPitchDeg = 48.0
        };

        bool prevLeftGrounded = true;
        bool prevRightGrounded = true;
        int footSeed = 501;
        bool ac1MuzzleDone = false, ac1HitDone = false, ac1RecoilApplied = false;
        bool ac2MuzzleDone = false, ac2HitDone = false, ac2RecoilApplied = false;
        bool bunkerBoomDone = false;

        for (int f = 0; f < totalFrames; f++)
        {
            double t = f * dt;
            double sT = t / tScale;

            double combatBlend = SmoothStep(marchEndScaleT, marchEndScaleT + 1.85, sT);
            AtlasMechPose overlayPose;
            if (sT < poseHoldEndScaleT)
            {
                overlayPose = heroCombatPose;
            }
            else if (sT < tLaser2EndScaleT + 0.55)
            {
                double u = SmoothStep(poseHoldEndScaleT - 0.15, tLaser1StartScaleT - 0.05, sT);
                overlayPose = LerpPose(heroCombatPose, laserAimPose, u);
            }
            else if (sT < tSalvoStartScaleT - 0.35)
            {
                double u = SmoothStep(tLaser2EndScaleT + 0.55, tAc1ScaleT - 0.15, sT);
                overlayPose = LerpPose(laserAimPose, ac20AimPose, u);
                double recoil = ComputeRecoilKick(t, tAc1, 0.55) + ComputeRecoilKick(t, tAc2, 0.55);
                if (recoil > 0.001)
                {
                    overlayPose = overlayPose with
                    {
                        TorsoPitchDeg = overlayPose.TorsoPitchDeg - recoil * 7.5,
                        TorsoYawDeg = overlayPose.TorsoYawDeg - recoil * 6.0,
                        RightShoulderPitchDeg = overlayPose.RightShoulderPitchDeg + recoil * 12.0
                    };
                }
            }
            else
            {
                double u = SmoothStep(tSalvoStartScaleT - 0.35, tSalvoStartScaleT + 0.15, sT);
                overlayPose = LerpPose(ac20AimPose, salvoBracePose, u);
            }

            if (!ac1RecoilApplied && t >= tAc1)
            {
                ac1RecoilApplied = true;
                suspension.ApplyWeaponRecoil(pitchKickDeg: -38.0, rollKickDeg: -14.0, downwardDropImpulseMps: 1.65);
            }
            if (!ac2RecoilApplied && t >= tAc2)
            {
                ac2RecoilApplied = true;
                suspension.ApplyWeaponRecoil(pitchKickDeg: -42.0, rollKickDeg: -16.0, downwardDropImpulseMps: 1.80);
            }

            var ik = StepAtlasIkWithGroundHits(
                controller, suspension, overlayPose, combatBlend,
                t, dt, FilmAudioEventKind.AtlasFootstepHeavy,
                ref prevLeftGrounded, ref prevRightGrounded, ref footSeed,
                particles, shockRings, footDecals, rng);

            double pelvisX = ik.WorldState.Pelvis.M03;
            double pelvisZ = ik.WorldState.Pelvis.M23;

            bool leftHandOpen = includeAct1WalkShots && sT >= poseHoldEndScaleT - 1.35 && sT <= poseHoldEndScaleT - 0.35;
            bool lasersActive = (t >= tLaser1Start && t <= tLaser1End) || (t >= tLaser2Start && t <= tLaser2End);
            float laserGlow = lasersActive ? 3.8f : 1.15f;

            string caption = includeAct1WalkShots
                ? sT < 5.2
                    ? "AS7-D ATLAS (100 TONS) — IK GROUND-CONTACT MARCH"
                    : sT < marchEndScaleT
                        ? "MARCHING PAST PARKED PARTISAN AA & ARROW IV VEHICLES"
                        : sT < poseHoldEndScaleT
                            ? "COMBAT PIVOT — 100-TON DYNAMIC CROUCH STANCE"
                            : sT < tLaser2EndScaleT + 0.55
                                ? "ALPHA STRIKE [1/3] — TWIN EMERALD MEDIUM LASERS"
                                : sT < tSalvoStartScaleT - 0.35
                                    ? "ALPHA STRIKE [2/3] — 120mm AC/20 RECOIL ABSORPTION"
                                    : "ALPHA STRIKE [3/3] — FULL 26-MISSILE LRM-10 + SRM-6 SALVO"
                : sT < poseHoldEndScaleT
                    ? "AS7-D ATLAS — ADVANCING TO FIRING LINE"
                    : sT < tLaser2EndScaleT + 0.55
                        ? "WEAPON 1: TWIN ARM-MOUNTED EMERALD MEDIUM LASERS"
                        : sT < tSalvoStartScaleT - 0.35
                            ? "WEAPON 2: RIGHT-TORSO 120mm AC/20 HEAVY AUTOCANNON"
                            : "WEAPON 3: FULL 26-MISSILE ALPHA STRIKE (2x LRM-10 + SRM-6)";

            var frame = new FilmFrameState
            {
                TimeSeconds = t,
                FrameIndex = f,
                Atmosphere = AtlasCitadelEnvironment.CreateHeroAtmosphere(t, dramaticCombatSky: false),
                HudCaption = caption
            };

            EmitStaticPlazaAndParkedVehicles(frame, t, includeBunker: true, bunkerBlastTime: tBunkerCollapse);

            var rig = ik.WorldState;
            _atlas.EmitToFrame(
                frame, ik.Pose,
                worldHeadingYawDeg: 0.0,
                worldOrigin: Vec3.Zero,
                amsRadarYawDeg: System.Math.Sin(t * 2.0) * 18.0,
                leftHandOpen: leftHandOpen,
                laserGlowBoost: laserGlow,
                eyeGlowBoost: lasersActive || sT > marchEndScaleT ? 2.2f : 1.4f);

            if (lasersActive)
            {
                double sweep = System.Math.Sin(t * 5.2) * 3.2;
                Vec3 tgtL = bunkerHitCenter + new Vec3(-2.4 + sweep,  0.6, 0.0);
                Vec3 tgtR = bunkerHitCenter + new Vec3( 2.4 + sweep, -0.4, 0.0);

                frame.Beams.Add(new VfxBeam(rig.LeftLaserMuzzleWorld,  tgtL, 0.22f, 0.30f, 0.18f, 1.0f, 0.42f, 0.96f, 0.90f));
                frame.Beams.Add(new VfxBeam(rig.RightLaserMuzzleWorld, tgtR, 0.22f, 0.30f, 0.18f, 1.0f, 0.42f, 0.96f, 0.90f));
                frame.DynamicLights.Add(new VfxPointLight(rig.LeftLaserMuzzleWorld,  0.18f, 1.0f, 0.42f, 38f, 24f));
                frame.DynamicLights.Add(new VfxPointLight(rig.RightLaserMuzzleWorld, 0.18f, 1.0f, 0.42f, 38f, 24f));
                frame.DynamicLights.Add(new VfxPointLight(tgtL, 0.25f, 1.0f, 0.45f, 55f, 32f));

                for (int sp = 0; sp < 4; sp++)
                {
                    Vec3 hitP = (sp % 2 == 0) ? tgtL : tgtR;
                    particles.Add(new SimParticle
                    {
                        Position = hitP,
                        Velocity = new Vec3((rng.NextDouble() * 2 - 1) * 10, 4 + rng.NextDouble() * 9, -8 - rng.NextDouble() * 8),
                        Age = 0, Lifetime = 0.48, Gravity = -14.0, Drag = 0.6,
                        StartSize = 0.55f, EndSize = 0.18f, StretchFactor = 2.6f,
                        R = 0.55f, G = 1.0f, B = 0.62f, Alpha = 0.95f, CoreWhite = 0.95f
                    });
                }
            }

            EmitAc20ShotVfx(t, tAc1, tAc1Hit, rig.Ac20MuzzleWorld, bunkerHitCenter + new Vec3(-2.0, 0.5, 0), ref ac1MuzzleDone, ref ac1HitDone, frame, particles, shockRings, debris, rng);
            EmitAc20ShotVfx(t, tAc2, tAc2Hit, rig.Ac20MuzzleWorld, bunkerHitCenter + new Vec3( 2.2, 1.2, 0), ref ac2MuzzleDone, ref ac2HitDone, frame, particles, shockRings, debris, rng);

            int activeRockets = 0;
            for (int i = 0; i < salvoRockets.Count; i++)
            {
                var r = salvoRockets[i];
                if (t < r.LaunchTime) continue;

                if (r.StartPos.Length < 1e-9)
                {
                    Vec3 basePod = i < 10 ? rig.Lrm10LeftMuzzleWorld : i < 20 ? rig.Lrm10RightMuzzleWorld : rig.Srm6MuzzleWorld;
                    Vec3 tubeJitter = new(((i % 5) - 2) * 0.24, ((i / 5) % 2 - 0.5) * 0.26, 0.15);
                    r.StartPos = basePod + tubeJitter;

                    // Compute exact angled chest/torso launcher forward vector matching AtlasTorsoBuilder!
                    Vec3 localPodEuler = i < 10
                        ? new Vec3(-12.0, -20.0,  16.0)
                        : i < 20
                            ? new Vec3(-12.0,  20.0, -16.0)
                            : new Vec3(  0.0,  -6.0,   0.0);
                    Vec3 localPodFwd = Mat4.FromEulerDeg(localPodEuler).TransformDirection(Vec3.UnitZ).Normalized();
                    Vec3 launchDir = rig.Torso.TransformDirection(localPodFwd).Normalized();

                    r.P1 = r.StartPos + launchDir * (i < 20 ? 18.0 : 16.0);
                    r.P2 = r.TargetPos + new Vec3(r.LateralSway * 0.35, i < 20 ? r.ArcHeight * 0.95 : r.ArcHeight * 0.45, -26.0);

                    particles.Add(new SimParticle
                    {
                        Position = r.StartPos,
                        Velocity = launchDir * 6.0 + RandVec(rng, 1.8),
                        Age = 0, Lifetime = 0.72, Gravity = 0.8, Drag = 2.0,
                        StartSize = 0.70f, EndSize = 2.4f,
                        R = 1.0f, G = 0.72f, B = 0.30f, Alpha = 0.85f, CoreWhite = 0.85f
                    });
                }

                if (t < r.ImpactTime)
                {
                    activeRockets++;
                    double u = System.Math.Clamp((t - r.LaunchTime) / System.Math.Max(0.1, r.ImpactTime - r.LaunchTime), 0.0, 1.0);
                    var (pos, dir) = EvaluateGuidedCubic(r.StartPos, r.P1, r.P2, r.TargetPos, u);

                    frame.Meshes.Add(new MeshDrawCall(AtlasCitadelEnvironment.SalvoRocketAssetId, BuildOrientedMatrix(pos, dir, (t - r.LaunchTime) * 140.0)));
                    frame.Beams.Add(new VfxBeam(pos - dir * 0.7, pos - dir * 3.1, 0.18f, 0.05f, 1.0f, 0.65f, 0.20f, 0.94f, 0.92f));

                    if ((f + i) % 2 == 0)
                    {
                        particles.Add(new SimParticle
                        {
                            Position = pos - dir * 1.4,
                            Velocity = -dir * 2.5 + RandVec(rng, 0.9),
                            Age = 0, Lifetime = 1.45, Gravity = 0.5, Drag = 1.3,
                            StartSize = 0.55f, EndSize = 2.8f,
                            R = 0.88f, G = 0.86f, B = 0.84f, Alpha = 0.40f, IsAlphaBlended = true
                        });
                    }
                }
                else if (!r.Detonated)
                {
                    r.Detonated = true;
                    SpawnAirburstExplosion(particles, shockRings, debris, r.TargetPos, rng, scale: 0.95);
                    frame.DynamicLights.Add(new VfxPointLight(r.TargetPos, 1.0f, 0.58f, 0.16f, 95f, 65f));
                }
            }

            if (activeRockets > 0 && sT < tSalvoStartScaleT + 2.15)
                frame.DynamicLights.Add(new VfxPointLight(rig.Lrm10LeftMuzzleWorld + new Vec3(0, 0, 1.2), 1.0f, 0.66f, 0.22f, 45f, 28f));

            if (!bunkerBoomDone && t >= tBunkerCollapse)
            {
                bunkerBoomDone = true;
                SpawnAirburstExplosion(particles, shockRings, debris, bunkerHitCenter + new Vec3(0, 2.5, 2.0), rng, scale: 2.35);
            }

            StepVfx(particles, shockRings, debris, dt, frame, footDecals);

            FilmCameraState baseCam;
            if (includeAct1WalkShots && sT < 5.2)
            {
                // Shot 1: Low-angle concrete-level camera framing planted feet up to full skull beside Partisan AA!
                double u = SmoothStep(0.0, 5.2, sT);
                Vec3 eye = Vec3.Lerp(new Vec3(-1.5, 1.85, 19.5), new Vec3(-3.0, 2.35, 24.5), u);
                Vec3 target = new(pelvisX - 0.5, 7.8 + u * 0.8, pelvisZ + 0.5);
                baseCam = new FilmCameraState(eye, target, Vec3.UnitY, 52.0);
            }
            else if (includeAct1WalkShots && sT < marchEndScaleT)
            {
                // Shot 2: Clean unobstructed boulevard front-3/4 view past parked Partisan AA, Arrow IV & Aegis Tower!
                double u = SmoothStep(5.2, marchEndScaleT, sT);
                Vec3 eye = Vec3.Lerp(new Vec3(15.8, 4.2, 24.0), new Vec3(16.2, 5.8, 40.5), u);
                Vec3 target = new(pelvisX - 2.6, 8.2, pelvisZ + 1.0);
                baseCam = new FilmCameraState(eye, target, Vec3.UnitY, 52.0);
            }
            else if (sT < poseHoldEndScaleT)
            {
                // Shot 3 / Combat Pivot: Heroic low-angle orbit showing full Atlas head-to-toe in wide dynamic crouch!
                double segStart = includeAct1WalkShots ? marchEndScaleT : 0.0;
                double u = SmoothStep(segStart, poseHoldEndScaleT, sT);
                double ang = (-28.0 + u * 54.0) * System.Math.PI / 180.0;
                double dist = 26.5 - u * 1.5;
                Vec3 eye = includeAct1WalkShots
                    ? new(pelvisX + System.Math.Sin(ang) * dist, 2.8 + u * 3.8, pelvisZ + System.Math.Cos(ang) * dist)
                    : Vec3.Lerp(new Vec3(-2.5, 2.8, 34.0), new Vec3(-4.5, 3.8, 37.5), u);
                Vec3 target = new(pelvisX - 0.4, 7.8, pelvisZ + 0.5);
                baseCam = new FilmCameraState(eye, target, Vec3.UnitY, 46.0);
            }
            else if (sT < tLaser2EndScaleT + 0.55)
            {
                double u = SmoothStep(poseHoldEndScaleT, tLaser2EndScaleT + 0.55, sT);
                Vec3 eye = Vec3.Lerp(new Vec3(14.5, 9.5, pelvisZ - 11.5), new Vec3(16.8, 10.5, pelvisZ - 7.0), u);
                Vec3 target = Vec3.Lerp(new Vec3(5.5, 8.8, 42.0), new Vec3(6.2, 6.8, 68.0), u);
                baseCam = new FilmCameraState(eye, target, Vec3.UnitY, 46.0);
            }
            else if (sT < tSalvoStartScaleT - 0.35)
            {
                double u = SmoothStep(tLaser2EndScaleT + 0.55, tSalvoStartScaleT - 0.35, sT);
                Vec3 eye = Vec3.Lerp(new Vec3(-9.5, 8.2, pelvisZ + 15.5), new Vec3(-12.5, 7.2, pelvisZ + 18.0), u);
                Vec3 target = new(pelvisX - 1.4, 10.0, pelvisZ + 2.0);
                baseCam = new FilmCameraState(eye, target, Vec3.UnitY, 41.0);
            }
            else if (sT < tSalvoStartScaleT + 2.25)
            {
                double u = SmoothStep(tSalvoStartScaleT - 0.35, tSalvoStartScaleT + 2.25, sT);
                Vec3 eye = Vec3.Lerp(new Vec3(17.0, 4.4, pelvisZ + 17.5), new Vec3(20.5, 6.2, pelvisZ + 20.5), u);
                Vec3 target = new(pelvisX, 12.8 + u * 3.0, pelvisZ + 4.0 + u * 8.0);
                baseCam = new FilmCameraState(eye, target, Vec3.UnitY, 48.0);
            }
            else if (sT < tBunkerCollapseScaleT + 1.65)
            {
                double u = SmoothStep(tSalvoStartScaleT + 2.25, tBunkerCollapseScaleT + 1.65, sT);
                Vec3 eye = Vec3.Lerp(new Vec3(-14.0, 8.0, 82.0), new Vec3(-19.0, 12.5, 76.0), u);
                Vec3 target = bunkerHitCenter + new Vec3(0, 3.5, 0);
                baseCam = new FilmCameraState(eye, target, Vec3.UnitY, 46.0);
            }
            else
            {
                double u = SmoothStep(tBunkerCollapseScaleT + 1.65, defaultDuration, sT);
                Vec3 eye = Vec3.Lerp(new Vec3(21.0, 5.2, pelvisZ + 20.0), new Vec3(23.5, 7.0, pelvisZ + 23.0), u);
                Vec3 target = new(pelvisX - 1.5, 9.2, pelvisZ + 0.5);
                baseCam = new FilmCameraState(eye, target, Vec3.UnitY, 44.0);
            }

            frame.Camera = CameraShake.Apply(baseCam, t);
            _frames.Add(frame);
            _audioTelemetry.Add(new FilmAudioTelemetry(t, 0.72f, 0.40f, 2.8f, 0.94f, 0f, 0f, activeRockets, IsBattleMech: true));
        }
    }

    // =========================================================================
    // SHARED ENVIRONMENT, PARKED VEHICLES, WALK CYCLE & VFX HELPERS
    // =========================================================================
    private void EmitStaticPlazaAndParkedVehicles(
        FilmFrameState frame,
        double t,
        bool includeBunker,
        double bunkerBlastTime,
        Vec3? partisanRadarTrackTarget = null)
    {
        frame.Meshes.Add(new MeshDrawCall(AtlasCitadelEnvironment.PlazaGroundAssetId, Mat4.Identity));
        frame.Meshes.Add(new MeshDrawCall(AtlasCitadelEnvironment.CommandTowerAssetId, Mat4.Identity));
        frame.Meshes.Add(new MeshDrawCall(AtlasCitadelEnvironment.HangarWingAssetId, Mat4.Identity));
        frame.Meshes.Add(new MeshDrawCall(AtlasCitadelEnvironment.PlazaPropsAssetId, Mat4.Identity));

        // Parked Partisan AA Vehicle (1:1 real-world meters right outside the Aegis Command Tower!)
        double radarYaw = t * 38.0;
        double radarTilt = -20.0;
        if (partisanRadarTrackTarget is Vec3 tgt)
        {
            Vec3 toT = (tgt - (_anchors.PartisanParkPos + new Vec3(0, 4.5, 0))).Normalized();
            radarYaw = System.Math.Atan2(toT.X, toT.Z) * 180.0 / System.Math.PI - _anchors.PartisanParkYawDeg;
            radarTilt = -System.Math.Asin(System.Math.Clamp(toT.Y, 0.05, 0.85)) * 180.0 / System.Math.PI;
        }
        var partisanPose = new PartisanRigPose
        {
            Position = _anchors.PartisanParkPos,
            YawDeg = _anchors.PartisanParkYawDeg,
            TurretYawDeg = -18.0,
            RadarYawDeg = radarYaw,
            RadarTiltDeg = radarTilt,
            GunElevationDeg = partisanRadarTrackTarget.HasValue ? 24.0 : 8.0,
            Headlights01 = 0.85f,
            RadarLockPulse01 = partisanRadarTrackTarget.HasValue ? 0.95f : 0.25f
        };
        _partisan.EmitIntoFrame(frame, partisanPose, _vehicleRng);

        // Parked Arrow IV Assault Vehicle (1:1 real-world meters right beside Partisan!)
        var arrowPose = new Arrow4RigPose
        {
            Position = _anchors.Arrow4ParkPos,
            YawDeg = _anchors.Arrow4ParkYawDeg,
            TurntableYawDeg = -14.0,
            LauncherElevationDeg = 9.0,
            LeftSideLaserYawDeg = 18.0 + System.Math.Sin(t * 0.7) * 12.0,
            RightSideLaserYawDeg = -18.0 + System.Math.Cos(t * 0.6) * 10.0,
            Headlights01 = 0.85f,
            Taillights01 = 0.65f
        };
        _arrow4.EmitTankToFrame(frame, arrowPose);

        // Destructible 18-chunk Downrange Target Bunker (Clip 3!)
        if (includeBunker)
        {
            double dtBlast = bunkerBlastTime >= 0.0 ? t - bunkerBlastTime : -1.0;
            foreach (var ch in _anchors.BunkerChunks)
            {
                Vec3 worldPos = _anchors.BunkerCenter + ch.LocalCenter;
                Vec3 rotDeg = Vec3.Zero;
                float darkScale = 1.0f;
                if (dtBlast > 0.0)
                {
                    double yPos = worldPos.Y + ch.EjectVelocity.Y * dtBlast - 0.5 * 19.5 * dtBlast * dtBlast;
                    double tGround = yPos < 1.8 ? dtBlast : dtBlast;
                    worldPos = new Vec3(
                        worldPos.X + ch.EjectVelocity.X * tGround,
                        System.Math.Max(1.8, yPos),
                        worldPos.Z + ch.EjectVelocity.Z * tGround);
                    rotDeg = ch.AngularVelDeg * System.Math.Min(dtBlast, 2.2);
                    darkScale = 0.45f;
                }
                frame.Meshes.Add(new MeshDrawCall(ch.AssetId, Mat4.FromTRS(worldPos, rotDeg, Vec3.One), GlobalAlbedoScale: darkScale));
            }
        }
    }

    private static List<AtlasFootstepPlan> BuildWalkFootstepPlan(
        double centerX,
        double startZ,
        int stepCount,
        double stridePerStep,
        double firstStepStart,
        double stepDuration,
        double liftHeightMeters,
        double leftOutboardX = 2.55,
        double rightOutboardX = -2.55)
    {
        var steps = new List<AtlasFootstepPlan>(stepCount);
        for (int s = 0; s < stepCount; s++)
        {
            bool isLeft = (s % 2) == 0;
            double targetZ = startZ + (s + 1) * stridePerStep;
            steps.Add(new AtlasFootstepPlan(
                IsLeft: isLeft,
                TargetX: centerX + (isLeft ? leftOutboardX : rightOutboardX),
                TargetZ: targetZ,
                TargetYawDeg: isLeft ? 3.0 : -3.0,
                StepStartTime: firstStepStart + s * stepDuration,
                StepDuration: stepDuration * 0.96,
                LiftHeightMeters: liftHeightMeters));
        }
        return steps;
    }

    private AtlasIkSolveResult StepAtlasIkWithGroundHits(
        AtlasGaitController controller,
        AtlasSuspensionDynamics suspension,
        AtlasMechPose upperOverlay,
        double combatCrouchBlend01,
        double t,
        double dt,
        FilmAudioEventKind footAudioKind,
        ref bool prevLeftGrounded,
        ref bool prevRightGrounded,
        ref int footImpactSeed,
        List<SimParticle> particles,
        List<SimShockRing> shockRings,
        List<VfxDecal> footDecals,
        Random rng)
    {
        var gait = controller.Evaluate(t, combatCrouchBlend01, suspension, upperOverlay);
        double w = System.Math.Clamp(combatCrouchBlend01, 0.0, 1.0);
        double L(double a, double b) => a + (b - a) * w;

        var upperTemplate = upperOverlay with
        {
            TorsoPitchDeg = gait.TorsoPitchDeg,
            TorsoYawDeg   = gait.TorsoYawDeg,
            TorsoRollDeg  = gait.TorsoRollDeg,
            LeftShoulderPitchDeg  = gait.LeftShoulderPitchDeg,
            LeftShoulderYawDeg    = L(0.0, upperOverlay.LeftShoulderYawDeg),
            LeftShoulderRollDeg   = gait.LeftShoulderRollDeg,
            LeftUpperArmYawDeg    = L(0.0, upperOverlay.LeftUpperArmYawDeg),
            LeftElbowPitchDeg     = gait.LeftElbowPitchDeg,
            LeftWristPitchDeg     = L(0.0, upperOverlay.LeftWristPitchDeg),
            LeftWristRollDeg      = L(0.0, upperOverlay.LeftWristRollDeg),
            RightShoulderPitchDeg = gait.RightShoulderPitchDeg,
            RightShoulderYawDeg   = L(0.0, upperOverlay.RightShoulderYawDeg),
            RightShoulderRollDeg  = gait.RightShoulderRollDeg,
            RightUpperArmYawDeg   = L(0.0, upperOverlay.RightUpperArmYawDeg),
            RightElbowPitchDeg    = gait.RightElbowPitchDeg,
            RightWristPitchDeg    = L(0.0, upperOverlay.RightWristPitchDeg),
            RightWristRollDeg     = L(0.0, upperOverlay.RightWristRollDeg)
        };

        var ik = AtlasLegIkSolver.Solve(
            gait.LeftFoot,
            gait.RightFoot,
            new Vec3(gait.PelvisBaseX, gait.PelvisBaseY, gait.PelvisBaseZ),
            gait.PelvisPitchDeg,
            gait.PelvisYawDeg,
            gait.PelvisRollDeg,
            upperTemplate,
            AtlasCitadelEnvironment.SampleGroundHeight,
            prevLeftGrounded,
            prevRightGrounded,
            gait.LeftFootVelY,
            gait.RightFootVelY);

        void HandleTouchdown(AtlasFootContactState c, bool isLeft, ref int seed)
        {
            if (!c.JustTouchedDown) return;
            seed += 17;
            double spd = System.Math.Abs(c.VerticalVelocityMps) + 2.4;
            suspension.ApplyFootImpact(spd, isLeft);
            double shakeAmp = footAudioKind == FilmAudioEventKind.AtlasFootstepHeavy ? 1.15 : 0.95;
            CameraShake.AddFootstepImpact(t, c.SoleCenterWorld, intensity: shakeAmp, seed: seed);
            _audioEvents.Add(new FilmAudioEvent(
                t,
                footAudioKind,
                Intensity: footAudioKind == FilmAudioEventKind.AtlasFootstepHeavy ? 1.18f : 1.08f,
                Pan: isLeft ? -0.18f : 0.18f,
                PitchScale: (float)(0.94 + (seed % 3) * 0.03),
                DurationSeconds: footAudioKind == FilmAudioEventKind.AtlasFootstepHeavy ? 1.75 : 1.35));
            SpawnFootstepImpactVfx(particles, shockRings, footDecals, c.SoleCenterWorld, rng);
        }

        HandleTouchdown(ik.LeftFoot, isLeft: true, ref footImpactSeed);
        HandleTouchdown(ik.RightFoot, isLeft: false, ref footImpactSeed);
        prevLeftGrounded = ik.LeftFoot.IsGrounded;
        prevRightGrounded = ik.RightFoot.IsGrounded;
        suspension.Step(dt);
        return ik;
    }

    private static AtlasMechPose LerpPose(AtlasMechPose a, AtlasMechPose b, double u)
    {
        double L(double x, double y) => x + (y - x) * u;
        return new AtlasMechPose
        {
            PelvisOffset = Vec3.Lerp(a.PelvisOffset, b.PelvisOffset, u),
            PelvisPitchDeg = L(a.PelvisPitchDeg, b.PelvisPitchDeg),
            PelvisYawDeg   = L(a.PelvisYawDeg,   b.PelvisYawDeg),
            PelvisRollDeg  = L(a.PelvisRollDeg,  b.PelvisRollDeg),

            TorsoPitchDeg  = L(a.TorsoPitchDeg,  b.TorsoPitchDeg),
            TorsoYawDeg    = L(a.TorsoYawDeg,    b.TorsoYawDeg),
            TorsoRollDeg   = L(a.TorsoRollDeg,   b.TorsoRollDeg),

            LeftHipPitchDeg  = L(a.LeftHipPitchDeg,  b.LeftHipPitchDeg),
            LeftHipYawDeg    = L(a.LeftHipYawDeg,    b.LeftHipYawDeg),
            LeftHipRollDeg   = L(a.LeftHipRollDeg,   b.LeftHipRollDeg),
            LeftKneePitchDeg = L(a.LeftKneePitchDeg, b.LeftKneePitchDeg),
            LeftAnkleYawDeg  = L(a.LeftAnkleYawDeg,  b.LeftAnkleYawDeg),

            RightHipPitchDeg  = L(a.RightHipPitchDeg,  b.RightHipPitchDeg),
            RightHipYawDeg    = L(a.RightHipYawDeg,    b.RightHipYawDeg),
            RightHipRollDeg   = L(a.RightHipRollDeg,   b.RightHipRollDeg),
            RightKneePitchDeg = L(a.RightKneePitchDeg, b.RightKneePitchDeg),
            RightAnkleYawDeg  = L(a.RightAnkleYawDeg,  b.RightAnkleYawDeg),

            LeftShoulderPitchDeg = L(a.LeftShoulderPitchDeg, b.LeftShoulderPitchDeg),
            LeftShoulderYawDeg   = L(a.LeftShoulderYawDeg,   b.LeftShoulderYawDeg),
            LeftShoulderRollDeg  = L(a.LeftShoulderRollDeg,  b.LeftShoulderRollDeg),
            LeftUpperArmYawDeg   = L(a.LeftUpperArmYawDeg,   b.LeftUpperArmYawDeg),
            LeftElbowPitchDeg    = L(a.LeftElbowPitchDeg,    b.LeftElbowPitchDeg),
            LeftWristPitchDeg    = L(a.LeftWristPitchDeg,    b.LeftWristPitchDeg),
            LeftWristRollDeg     = L(a.LeftWristRollDeg,     b.LeftWristRollDeg),

            RightShoulderPitchDeg = L(a.RightShoulderPitchDeg, b.RightShoulderPitchDeg),
            RightShoulderYawDeg   = L(a.RightShoulderYawDeg,   b.RightShoulderYawDeg),
            RightShoulderRollDeg  = L(a.RightShoulderRollDeg,  b.RightShoulderRollDeg),
            RightUpperArmYawDeg   = L(a.RightUpperArmYawDeg,   b.RightUpperArmYawDeg),
            RightElbowPitchDeg    = L(a.RightElbowPitchDeg,    b.RightElbowPitchDeg),
            RightWristPitchDeg    = L(a.RightWristPitchDeg,    b.RightWristPitchDeg),
            RightWristRollDeg     = L(a.RightWristRollDeg,     b.RightWristRollDeg),

            AutoLevelFeet = true,
            SnapLowestFootToGround = true
        };
    }

    private void EmitAc20ShotVfx(
        double t, double tFire, double tHit,
        Vec3 muzzleWorld, Vec3 hitWorld,
        ref bool muzzleDone, ref bool hitDone,
        FilmFrameState frame,
        List<SimParticle> particles, List<SimShockRing> shockRings, List<SimDebris> debris, Random rng)
    {
        if (t >= tFire && !muzzleDone)
        {
            muzzleDone = true;
            Vec3 dir = (hitWorld - muzzleWorld).Normalized();
            shockRings.Add(new SimShockRing
            {
                Center = muzzleWorld + dir * 0.6, Axis = dir,
                Age = 0, Lifetime = 0.36, StartRadius = 0.45f, EndRadius = 4.2f, Thickness = 0.28f,
                R = 1.0f, G = 0.72f, B = 0.28f
            });
            for (int i = 0; i < 18; i++)
            {
                particles.Add(new SimParticle
                {
                    Position = muzzleWorld + dir * 0.4,
                    Velocity = dir * (12 + rng.NextDouble() * 18) + RandVec(rng, 5.5),
                    Age = 0, Lifetime = 0.45 + rng.NextDouble() * 0.35, Gravity = 0.6, Drag = 2.6,
                    StartSize = 1.15f, EndSize = 3.1f,
                    R = 1.0f, G = 0.64f, B = 0.18f, Alpha = 0.92f, CoreWhite = 0.92f
                });
            }
            for (int i = 0; i < 14; i++)
            {
                particles.Add(new SimParticle
                {
                    Position = muzzleWorld + dir * 0.8,
                    Velocity = dir * (4 + rng.NextDouble() * 6) + new Vec3(0, 1.5, 0) + RandVec(rng, 2.8),
                    Age = 0, Lifetime = 1.65, Gravity = 0.5, Drag = 1.4,
                    StartSize = 0.90f, EndSize = 3.8f,
                    R = 0.78f, G = 0.76f, B = 0.74f, Alpha = 0.48f, IsAlphaBlended = true
                });
            }
        }

        if (t >= tFire && t < tFire + 0.14)
        {
            frame.DynamicLights.Add(new VfxPointLight(muzzleWorld + new Vec3(0, 0, 1.0), 1.0f, 0.66f, 0.22f, 110f, 52f));
        }

        if (t >= tFire && t <= tHit)
        {
            double u = (t - tFire) / System.Math.Max(0.05, tHit - tFire);
            Vec3 pHead = Vec3.Lerp(muzzleWorld, hitWorld, u);
            Vec3 pTail = Vec3.Lerp(muzzleWorld, hitWorld, System.Math.Max(0.0, u - 0.22));
            frame.Beams.Add(new VfxBeam(pTail, pHead, 0.20f, 0.32f, 1.0f, 0.76f, 0.26f, 0.98f, 0.96f));
        }

        if (t >= tHit && !hitDone)
        {
            hitDone = true;
            SpawnAirburstExplosion(particles, shockRings, debris, hitWorld, rng, scale: 1.45);
            frame.DynamicLights.Add(new VfxPointLight(hitWorld, 1.0f, 0.56f, 0.16f, 130f, 75f));
        }
    }

    private void SpawnFootstepImpactVfx(
        List<SimParticle> particles, List<SimShockRing> shockRings, List<VfxDecal> decals, Vec3 footWorld, Random rng)
    {
        // Expanding low ground dust shockwave ring!
        shockRings.Add(new SimShockRing
        {
            Center = new Vec3(footWorld.X, 0.14, footWorld.Z),
            Axis = Vec3.UnitY,
            Age = 0, Lifetime = 0.55,
            StartRadius = 1.4f, EndRadius = 6.2f, Thickness = 0.35f,
            R = 0.86f, G = 0.78f, B = 0.64f
        });

        // Radial ring of concrete dust plumes kicked up by 100 tons hitting the boulevard!
        for (int i = 0; i < 18; i++)
        {
            double ang = (i / 18.0) * 2.0 * System.Math.PI + rng.NextDouble() * 0.25;
            double spd = 3.2 + rng.NextDouble() * 3.8;
            particles.Add(new SimParticle
            {
                Position = new Vec3(footWorld.X + System.Math.Cos(ang) * 1.4, 0.25, footWorld.Z + System.Math.Sin(ang) * 1.4),
                Velocity = new Vec3(System.Math.Cos(ang) * spd, 1.1 + rng.NextDouble() * 1.8, System.Math.Sin(ang) * spd),
                Age = 0, Lifetime = 1.35 + rng.NextDouble() * 0.55, Gravity = -0.8, Drag = 1.8,
                StartSize = 0.95f, EndSize = 3.4f,
                R = 0.74f, G = 0.68f, B = 0.58f, Alpha = 0.44f, IsAlphaBlended = true
            });
        }

        // Faint concrete pressure mark under the foot
        decals.Add(new VfxDecal(
            _anchors.FootScorchDecalPath,
            new Vec3(footWorld.X, 0.035, footWorld.Z),
            Vec3.UnitY, Vec3.UnitX, Vec3.UnitZ,
            2.4f, 3.8f, 0.42f, 0f));
    }

    private static void SpawnAirburstExplosion(
        List<SimParticle> particles, List<SimShockRing> shockRings, List<SimDebris> debris,
        Vec3 center, Random rng, double scale)
    {
        shockRings.Add(new SimShockRing
        {
            Center = center, Axis = new Vec3(0.2, 0.9, -0.35).Normalized(),
            Age = 0, Lifetime = 0.52,
            StartRadius = (float)(0.8 * scale), EndRadius = (float)(11.0 * scale), Thickness = (float)(0.45 * scale),
            R = 1.0f, G = 0.68f, B = 0.24f
        });

        int fireCount = (int)(18 * scale);
        for (int i = 0; i < fireCount; i++)
        {
            particles.Add(new SimParticle
            {
                Position = center + RandVec(rng, 0.9 * scale),
                Velocity = RandVec(rng, 10.5 * scale) + new Vec3(0, 3.2 * scale, 0),
                Age = 0, Lifetime = 0.55 + rng.NextDouble() * 0.45, Gravity = 1.5, Drag = 2.0,
                StartSize = (float)(1.8 * scale), EndSize = (float)(5.2 * scale),
                R = 1.0f, G = (float)(0.42 + rng.NextDouble() * 0.34), B = 0.12f, Alpha = 0.94f, CoreWhite = 0.88f
            });
        }

        int smokeCount = (int)(16 * scale);
        for (int i = 0; i < smokeCount; i++)
        {
            particles.Add(new SimParticle
            {
                Position = center + RandVec(rng, 1.4 * scale),
                Velocity = RandVec(rng, 5.5 * scale) + new Vec3(0, 4.5 * scale, 0),
                Age = 0, Lifetime = 2.2 + rng.NextDouble() * 1.1, Gravity = 1.2, Drag = 1.1,
                StartSize = (float)(2.0 * scale), EndSize = (float)(7.5 * scale),
                R = 0.24f, G = 0.23f, B = 0.22f, Alpha = 0.62f, IsAlphaBlended = true
            });
        }

        int debCount = (int)(10 * scale);
        for (int i = 0; i < debCount; i++)
        {
            debris.Add(new SimDebris
            {
                Position = center + RandVec(rng, 0.8 * scale),
                Velocity = RandVec(rng, 16.0 * scale) + new Vec3(0, 7.0 * scale, 0),
                RotDeg = RandVec(rng, 180),
                AngVelDeg = RandVec(rng, 320),
                Age = 0, Lifetime = 2.4, Scale = 0.6 + rng.NextDouble() * 0.9 * scale
            });
        }
    }

    private static void StepVfx(
        List<SimParticle> particles, List<SimShockRing> shockRings, List<SimDebris>? debris,
        double dt, FilmFrameState frame, List<VfxDecal> decals)
    {
        foreach (var d in decals) frame.Decals.Add(d);

        for (int i = particles.Count - 1; i >= 0; i--)
        {
            var p = particles[i];
            p.Age += dt;
            if (p.Age >= p.Lifetime) { particles.RemoveAt(i); continue; }
            double dragF = System.Math.Max(0.0, 1.0 - p.Drag * dt);
            p.Velocity = p.Velocity * dragF + new Vec3(0, p.Gravity * dt, 0);
            p.Position += p.Velocity * dt;
            float u = (float)(p.Age / p.Lifetime);
            float sz = p.StartSize + (p.EndSize - p.StartSize) * u;
            float alpha = p.Alpha * (1f - u) * System.Math.Min(1f, u * 12f);
            frame.Particles.Add(new VfxParticle(p.Position, p.Velocity, sz, p.StretchFactor, p.R, p.G, p.B, alpha, p.CoreWhite, p.IsAlphaBlended));
        }

        for (int i = shockRings.Count - 1; i >= 0; i--)
        {
            var r = shockRings[i];
            r.Age += dt;
            if (r.Age >= r.Lifetime) { shockRings.RemoveAt(i); continue; }
            float u = (float)(r.Age / r.Lifetime);
            float rad = r.StartRadius + (r.EndRadius - r.StartRadius) * (1f - (1f - u) * (1f - u));
            frame.ShockRings.Add(new VfxShockRing(r.Center, r.Axis, rad, r.Thickness * (1f - u * 0.5f), r.R, r.G, r.B, (1f - u) * 0.85f));
        }

        if (debris is not null)
        {
            for (int i = debris.Count - 1; i >= 0; i--)
            {
                var d = debris[i];
                d.Age += dt;
                if (d.Age >= d.Lifetime) { debris.RemoveAt(i); continue; }
                d.Velocity += new Vec3(0, -18.5 * dt, 0);
                d.Position += d.Velocity * dt;
                if (d.Position.Y < 0.25)
                {
                    d.Position = new Vec3(d.Position.X, 0.25, d.Position.Z);
                    d.Velocity = new Vec3(d.Velocity.X * 0.5, -d.Velocity.Y * 0.25, d.Velocity.Z * 0.5);
                }
                d.RotDeg += d.AngVelDeg * dt;
                frame.Meshes.Add(new MeshDrawCall(d.AssetId, Mat4.FromTRS(d.Position, d.RotDeg, new Vec3(d.Scale, d.Scale, d.Scale))));
            }
        }
    }

    private static Vec3 EvalArc(Vec3 a, Vec3 b, double u, double arcHeight)
    {
        Vec3 p = Vec3.Lerp(a, b, u);
        return new Vec3(p.X, p.Y + 4.0 * u * (1.0 - u) * arcHeight, p.Z);
    }

    public static (Vec3 Pos, Vec3 Forward) EvaluateParabolicArc(Vec3 a, Vec3 b, double u, double arcHeight)
    {
        double uc = System.Math.Clamp(u, 0.0, 1.0);
        Vec3 pos = EvalArc(a, b, uc, arcHeight);
        Vec3 tang = (b - a) + new Vec3(0.0, 4.0 * (1.0 - 2.0 * uc) * arcHeight, 0.0);
        Vec3 fwd = tang.LengthSquared > 1e-12 ? tang.Normalized() : Vec3.UnitZ;
        return (pos, fwd);
    }

    /// <summary>
    /// Evaluates a fin-stabilized Cubic Bézier guided missile trajectory and its exact tangent velocity direction.
    /// Guarantees nose-first alignment along the launcher tube axis at <c>u = 0</c> and into the target at <c>u = 1</c>.
    /// </summary>
    public static (Vec3 Pos, Vec3 Forward) EvaluateGuidedCubic(Vec3 p0, Vec3 p1, Vec3 p2, Vec3 p3, double u)
    {
        double t = System.Math.Clamp(u, 0.0, 1.0);
        double omt = 1.0 - t;
        double omt2 = omt * omt;
        double t2 = t * t;

        Vec3 pos = p0 * (omt2 * omt)
                 + p1 * (3.0 * omt2 * t)
                 + p2 * (3.0 * omt * t2)
                 + p3 * (t2 * t);

        Vec3 deriv = (p1 - p0) * (3.0 * omt2)
                   + (p2 - p1) * (6.0 * omt * t)
                   + (p3 - p2) * (3.0 * t2);

        Vec3 fallback = p3 - p0;
        Vec3 fwd = deriv.LengthSquared > 1e-12
            ? deriv.Normalized()
            : (fallback.LengthSquared > 1e-12 ? fallback.Normalized() : Vec3.UnitZ);
        return (pos, fwd);
    }

    /// <summary>
    /// Builds an orthonormal transform placing local <c>+Z</c> (missile nose) strictly along
    /// <paramref name="unitForward"/> and spinning <paramref name="rollDeg"/> around the longitudinal missile axis.
    /// </summary>
    public static Mat4 BuildOrientedMatrix(Vec3 pos, Vec3 unitForward, double rollDeg)
    {
        Vec3 fwd = unitForward.LengthSquared > 1e-12 ? unitForward.Normalized() : Vec3.UnitZ;
        Vec3 refUp = System.Math.Abs(fwd.Y) > 0.96 ? Vec3.UnitX : Vec3.UnitY;
        Vec3 right = Vec3.Cross(refUp, fwd).Normalized();
        Vec3 up = Vec3.Cross(fwd, right).Normalized();
        return Mat4.FromBasis(pos, right, up, fwd) * Mat4.RotationZ(rollDeg);
    }

    private static double ComputeRecoilKick(double t, double tFire, double dur)
    {
        double dt = t - tFire;
        if (dt < 0.0 || dt > dur) return 0.0;
        double u = dt / dur;
        return System.Math.Sin(System.Math.Min(1.0, u * 4.5) * System.Math.PI * 0.5) * System.Math.Exp(-4.8 * u);
    }

    private static double SmoothStep(double edge0, double edge1, double x)
    {
        double t = System.Math.Clamp((x - edge0) / System.Math.Max(1e-6, edge1 - edge0), 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }

    private static Vec3 RandVec(Random rng, double amp) =>
        new((rng.NextDouble() * 2 - 1) * amp, (rng.NextDouble() * 2 - 1) * amp, (rng.NextDouble() * 2 - 1) * amp);
}
