using System.Globalization;
using Tdcad.Core.Document;
using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Interop.SourceEngine;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;
using Tdcad.Core.Scene;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Per-frame articulation, propulsion &amp; combat state of a modernized **F-09 Valkyrie Carrier Fighter**.
/// </summary>
public sealed class ValkyrieRigPose
{
    public Vec3 Position { get; set; }
    public Vec3 Velocity { get; set; }
    public double YawDeg { get; set; }
    public double PitchDeg { get; set; }
    public double RollDeg { get; set; }

    /// <summary>Forward-sliding 2-bar canopy fraction: 0 = sealed flush to armor hump, 1 = slid +0.95 m forward.</summary>
    public double CanopyOpen01 { get; set; }

    /// <summary>Carrier landing gear extension fraction: 0 = stowed inside bays, 1 = extended dead-level at Y = -1.68 m.</summary>
    public double GearDeploy01 { get; set; }

    /// <summary>Wheel-well clamshell bay door fraction: 0 = flush closed, 1 = opened ±84 deg.</summary>
    public double GearDoorsOpen01 { get; set; }

    /// <summary>Optional manual override for compressor fan spin angle (degrees around +Z); null spins continuously by throttle.</summary>
    public double? TurbineSpinAngleDeg { get; set; }

    public EngineExhaustMode ExhaustMode { get; set; } = EngineExhaustMode.AtmosphereHeatShimmer;
    public float Throttle01 { get; set; } = 0.45f;
    public float Afterburner01 { get; set; } = 0.0f;

    /// <summary>Engine thermal warmup [0..1]: 0 = cold dark nozzles in bay, 1 = full luminous plasma throat.</summary>
    public float EngineWarmup01 { get; set; } = 1.0f;

    // Articulated gen-5 vectoring nozzle angles (degrees)
    public double NozzleLeftPitchDeg { get; set; }
    public double NozzleLeftYawDeg { get; set; }
    public double NozzleRightPitchDeg { get; set; }
    public double NozzleRightYawDeg { get; set; }

    // Articulated seated pilot head & forearm/hand motion during preflight checks (degrees)
    public double PilotHeadYawDeg { get; set; }
    public double PilotHeadPitchDeg { get; set; }
    public double PilotLeftHandPitchDeg { get; set; }
    public double PilotLeftHandYawDeg { get; set; }
    public double PilotRightHandPitchDeg { get; set; }
    public double PilotRightHandYawDeg { get; set; }

    public bool NoseLasersFiring { get; set; }

    /// <summary>4 Piranha Hound AAM rails ([0]=InboardL, [1]=InboardR, [2]=TipL, [3]=TipR).</summary>
    public bool[] HoundMounted { get; } = [true, true, true, true];

    /// <summary>2 inner-pylon hero Apocalypse nuclear space torpedoes ([0]=Left, [1]=Right).</summary>
    public bool[] ApocalypseMounted { get; } = [true, true];
}

/// <summary>
/// Articulated Film Studio asset loader &amp; draw-call emitter for the modernized F-09 Carrier Fighter - Valkyrie.
/// Drives high-speed rotation of the F-16 belly intake compressor fan (<c>valkyrie_intake_turbine</c>),
/// forward-sliding canopy, hinged nose/main wheel-well bay doors, telescoping carrier landing gear,
/// twin gen-5 nozzle glow/exhaust, nose medium lasers, 4 Hound AAMs, and 2 hero Apocalypse space torpedoes.
/// </summary>
public sealed class ValkyrieFighterRig
{
    public const string AssetBodyShell     = "valkyrie_body_shell";
    public const string AssetCore          = "valkyrie_core";
    public const string AssetWingLeft      = "valkyrie_wing_L";
    public const string AssetWingRight     = "valkyrie_wing_R";
    public const string AssetBodyFwd       = "valkyrie_body_fwd";
    public const string AssetBodyAft       = "valkyrie_body_aft";
    public const string AssetCanopy        = "valkyrie_canopy";
    public const string AssetNoseDoorLeft  = "valkyrie_nose_door_L";
    public const string AssetNoseDoorRight = "valkyrie_nose_door_R";
    public const string AssetMainDoorLeft  = "valkyrie_main_door_L";
    public const string AssetMainDoorRight = "valkyrie_main_door_R";
    public const string AssetIntakeShell   = "valkyrie_intake_shell";
    public const string AssetIntakeTurbine = "valkyrie_intake_turbine";
    public const string AssetNozzleGimbal  = "valkyrie_nozzle_gimbal";
    public const string AssetNoseGear      = "valkyrie_nose_gear";
    public const string AssetRearGear      = "valkyrie_rear_gear";
    public const string AssetTailLeft      = "valkyrie_tail_L";
    public const string AssetTailRight     = "valkyrie_tail_R";
    public const string AssetApocalypse    = "valkyrie_apocalypse";
    public const string AssetHound         = "valkyrie_hound";
    public const string AssetNoseLaser     = "valkyrie_nose_laser";
    public const string AssetPilot         = "valkyrie_pilot";
    public const string AssetPilotTorso    = "valkyrie_pilot_torso";
    public const string AssetPilotHead     = "valkyrie_pilot_head";
    public const string AssetPilotArmLeft  = "valkyrie_pilot_arm_L";
    public const string AssetPilotArmRight = "valkyrie_pilot_arm_R";

    public const string PartBodyFwd        = "body_fwd";
    public const string PartBodyAft        = "body_aft";
    public const string PartWingLeft       = "wing_L";
    public const string PartWingRight      = "wing_R";
    public const string PartTailLeft       = "tail_L";
    public const string PartTailRight      = "tail_R";
    public const string PartCanopy         = "canopy";
    public const string PartIntake         = "intake";
    public const string PartIntakeTurbine  = "intake_turbine";
    public const string PartNoseLaserLeft  = "nose_laser_L";
    public const string PartNoseLaserRight = "nose_laser_R";
    public const string PartPilot          = "pilot";

    public const double GearGroundClearanceY = -ValkyrieLandingGearBuilder.GroundContactWorldY; // 1.68 m

    private static readonly Vec3 TailLeftBodyLocal   = new( 0.88,    1.56, -6.85);
    private static readonly Vec3 TailRightBodyLocal  = new(-0.88,    1.56, -6.85);
    private static readonly Vec3 PilotBodyLocal      = new( 0.0,     0.62, -2.02);
    private static readonly Vec3 NoseLaserLeftLocal  = new( 0.21,    0.16,  1.48);
    private static readonly Vec3 NoseLaserRightLocal = new(-0.21,    0.16,  1.48);
    private static readonly Vec3 NoseDoorHingeL      = new( 0.44,   -0.42, -0.26);
    private static readonly Vec3 NoseDoorHingeR      = new(-0.44,   -0.42, -0.26);
    private static readonly Vec3 MainDoorHingeL      = new( 1.95,   -0.16, -5.89);
    private static readonly Vec3 MainDoorHingeR      = new(-1.95,   -0.16, -5.89);

    private Vec3 _pilotNeckPivot      = new(0.0, 0.72, -0.05);
    private Vec3 _pilotLeftElbowPivot = new(0.28, 0.38,  0.14);
    private Vec3 _pilotRightElbowPivot= new(-0.28, 0.38, 0.14);

    public FilmAssetLibrary Assets { get; }

    public ValkyrieFighterRig(
        string valkyrieModelDir,
        string? weaponsDir = null,
        string? piranhaDir = null,
        string? charactersDir = null,
        FilmAssetLibrary? existingLibrary = null)
    {
        Assets = existingLibrary ?? new FilmAssetLibrary(valkyrieModelDir);

        string resolvedWeaponsDir = weaponsDir
            ?? Path.GetFullPath(Path.Combine(valkyrieModelDir, "..", "..", "Weapons"));
        string resolvedPiranhaDir = piranhaDir
            ?? Path.GetFullPath(Path.Combine(valkyrieModelDir, "..", "F-16 Piranha Superiority Fighter"));
        string resolvedPilotDir = charactersDir
            ?? Path.GetFullPath(Path.Combine(valkyrieModelDir, "..", "..", "Characters", "HRE Fighter Pilot"));

        EnsureModelsExist(valkyrieModelDir, resolvedPiranhaDir);
        LoadRigAssets(valkyrieModelDir, resolvedWeaponsDir, resolvedPiranhaDir, resolvedPilotDir);
    }

    private static void EnsureModelsExist(string valkyrieDir, string piranhaDir)
    {
        if (!File.Exists(Path.Combine(valkyrieDir, ValkyrieTailBuilder.LeftTailFileName)))
            ValkyrieTailBuilder.BuildStandaloneTails(valkyrieDir);
        if (!File.Exists(Path.Combine(valkyrieDir, ValkyrieBodyBuilder.BodyFlightFileName)))
            ValkyrieBodyBuilder.BuildStandaloneBody(valkyrieDir);
        if (!File.Exists(Path.Combine(valkyrieDir, ValkyrieApocalypseBuilder.ApocalypseFileName)))
            ValkyrieApocalypseBuilder.BuildStandaloneApocalypse(valkyrieDir);
        if (!File.Exists(Path.Combine(valkyrieDir, ValkyrieIntakeBuilder.IntakeFileName)))
            ValkyrieIntakeBuilder.BuildStandaloneIntake(valkyrieDir);
        if (!File.Exists(Path.Combine(valkyrieDir, ValkyrieLandingGearBuilder.NoseExtendedFileName)))
            ValkyrieLandingGearBuilder.BuildStandaloneLandingGear(valkyrieDir);
        if (!File.Exists(Path.Combine(piranhaDir, PiranhaHoundBuilder.HoundSubmodelFileName)))
            PiranhaHoundBuilder.BuildStandaloneHound(piranhaDir);
    }

    private void LoadRigAssets(string valkyrieDir, string weaponsDir, string piranhaDir, string pilotDir)
    {
        if (!Assets.Assets.ContainsKey(AssetBodyShell))
        {
            // 1. Fuselage shell + canopy + nose/main bay doors + gimbaled gen-5 vectoring nozzles
            string bodyPath = Path.Combine(valkyrieDir, ValkyrieBodyBuilder.BodyFlightFileName);
            var bodyDoc = TdcadParser.Parse(File.ReadAllText(bodyPath), bodyPath);
            ExtractInlineSubmodelAsset(bodyDoc, "valkyrie_canopy", AssetCanopy);
            ExtractInlineSubmodelAsset(bodyDoc, "valkyrie_nose_door_L", AssetNoseDoorLeft);
            ExtractInlineSubmodelAsset(bodyDoc, "valkyrie_nose_door_R", AssetNoseDoorRight);
            ExtractInlineSubmodelAsset(bodyDoc, "valkyrie_main_door_L", AssetMainDoorLeft);
            ExtractInlineSubmodelAsset(bodyDoc, "valkyrie_main_door_R", AssetMainDoorRight);
            ExtractInlineSubmodelAsset(bodyDoc, ValkyrieBodyBuilder.NozzleGimbalSubmodelName, AssetNozzleGimbal);
            Assets.Assets[AssetBodyShell] = BuildFilteredRootScene(bodyDoc, r =>
                !r.Target.Equals("#valkyrie_canopy", StringComparison.OrdinalIgnoreCase) &&
                !r.Target.Equals($"#{ValkyrieBodyBuilder.NozzleGimbalSubmodelName}", StringComparison.OrdinalIgnoreCase) &&
                !r.Target.StartsWith("#valkyrie_nose_door_", StringComparison.OrdinalIgnoreCase) &&
                !r.Target.StartsWith("#valkyrie_main_door_", StringComparison.OrdinalIgnoreCase));

            // 2. F-16 Belly Intake split into static duct/cowl + spinning compressor turbine fan!
            string intakePath = Path.Combine(valkyrieDir, ValkyrieIntakeBuilder.IntakeFileName);
            var intakeDoc = TdcadParser.Parse(File.ReadAllText(intakePath), intakePath);
            ExtractInlineSubmodelAsset(intakeDoc, ValkyrieIntakeBuilder.TurbineSubmodelName, AssetIntakeTurbine);
            Assets.Assets[AssetIntakeShell] = BuildFilteredRootScene(intakeDoc, r =>
                !r.Target.Equals($"#{ValkyrieIntakeBuilder.TurbineSubmodelName}", StringComparison.OrdinalIgnoreCase));

            // 3. Landing gear, gull tails, hero Apocalypse, Hound, nose lasers & HRE pilot
            LoadSimpleAsset(valkyrieDir, ValkyrieLandingGearBuilder.NoseExtendedFileName, AssetNoseGear);
            LoadSimpleAsset(valkyrieDir, ValkyrieLandingGearBuilder.RearExtendedFileName, AssetRearGear);
            LoadSimpleAsset(valkyrieDir, ValkyrieTailBuilder.LeftTailFileName, AssetTailLeft);
            LoadSimpleAsset(valkyrieDir, ValkyrieTailBuilder.RightTailFileName, AssetTailRight);
            LoadSimpleAsset(valkyrieDir, ValkyrieApocalypseBuilder.ApocalypseFileName, AssetApocalypse);
            LoadSimpleAsset(piranhaDir, PiranhaHoundBuilder.HoundSubmodelFileName, AssetHound);

            string noseLaserPath = Path.Combine(weaponsDir, InnerSphereWeaponBuilder.WingMediumLaserFileName);
            if (File.Exists(noseLaserPath))
                LoadSimpleAsset(weaponsDir, InnerSphereWeaponBuilder.WingMediumLaserFileName, AssetNoseLaser);

            string pilotPath = Path.Combine(pilotDir, "HREFighterPilot_Seated.tdcad");
            if (File.Exists(pilotPath))
            {
                LoadSimpleAsset(pilotDir, "HREFighterPilot_Seated.tdcad", AssetPilot);
                TryLoadArticulatedPilotPartsReadOnly(pilotDir, pilotPath);
            }
        }
        else
        {
            TryResolvePilotBonePivotsReadOnly(pilotDir);
        }

        if (!Assets.Assets.ContainsKey(AssetWingLeft) || !Assets.Assets.ContainsKey(AssetBodyFwd))
        {
            var bodyShell = Assets.Assets[AssetBodyShell];
            FighterBreakupRig.SplitBuiltSceneAlongPlane(bodyShell, 'X', 2.10, out var wingLeft, out var withoutLeftWing);
            FighterBreakupRig.SplitBuiltSceneAlongPlane(withoutLeftWing, 'X', -2.10, out var core, out var wingRight);
            FighterBreakupRig.SplitBuiltSceneAlongPlane(core, 'Z', -3.60, out var bodyFwd, out var bodyAft);

            Assets.Assets[AssetWingLeft]  = wingLeft;
            Assets.Assets[AssetWingRight] = wingRight;
            Assets.Assets[AssetCore]      = core;
            Assets.Assets[AssetBodyFwd]   = bodyFwd;
            Assets.Assets[AssetBodyAft]   = bodyAft;
        }
        FighterBreakupRig.BuildFighterDebrisAssets(Assets);
    }

    private void ExtractInlineSubmodelAsset(TdcadDocument sourceDoc, string submodelName, string assetId)
    {
        if (!sourceDoc.Submodels.TryGetValue(submodelName, out var subLines)) return;
        var subDoc = new TdcadDocument { FilePath = sourceDoc.FilePath };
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
        ResolveMaterialTexturesAbsolute(built, Path.GetDirectoryName(sourceDoc.FilePath) ?? "");
        Assets.Assets[assetId] = built;
    }

    private static BuiltScene BuildFilteredRootScene(TdcadDocument sourceDoc, Func<RefElement, bool> keepRef)
    {
        var filtered = new TdcadDocument { FilePath = sourceDoc.FilePath };
        foreach (var kv in sourceDoc.Materials) filtered.Materials[kv.Key] = kv.Value;
        foreach (var kv in sourceDoc.Layers) filtered.Layers[kv.Key] = kv.Value;
        foreach (var kv in sourceDoc.Submodels) filtered.Submodels[kv.Key] = kv.Value;
        foreach (var line in sourceDoc.Lines)
        {
            if (line.Element is RefElement r && !keepRef(r)) continue;
            filtered.Lines.Add(line);
        }
        var built = SceneBuilder.Build(filtered);
        ResolveMaterialTexturesAbsolute(built, Path.GetDirectoryName(sourceDoc.FilePath) ?? "");
        return built;
    }

    private void LoadSimpleAsset(string dir, string fileName, string assetId)
    {
        string path = Path.Combine(dir, fileName);
        var doc = TdcadParser.Parse(File.ReadAllText(path), path);
        var built = SceneBuilder.Build(doc);
        ResolveMaterialTexturesAbsolute(built, dir);
        Assets.Assets[assetId] = built;
    }

    private static void ResolveMaterialTexturesAbsolute(BuiltScene scene, string baseDir)
    {
        if (string.IsNullOrWhiteSpace(baseDir)) return;
        foreach (var mat in scene.Materials.Values)
        {
            if (!string.IsNullOrWhiteSpace(mat.TexturePath) && !Path.IsPathRooted(mat.TexturePath))
                mat.TexturePath = Path.GetFullPath(Path.Combine(baseDir, mat.TexturePath.Replace('/', Path.DirectorySeparatorChar)));
        }
    }

    private void TryResolvePilotBonePivotsReadOnly(string pilotDir)
    {
        string basicDir = Path.GetFullPath(Path.Combine(pilotDir, "..", "Basic Fighter Pilot"));
        string rigPath = Path.Combine(basicDir, "FighterPilot.rig.json");
        string bindObjPath = Path.Combine(basicDir, "FighterPilot.obj");
        if (!File.Exists(rigPath) || !File.Exists(bindObjPath)) return;

        try
        {
            var rig = SourceRigPoser.LoadRig(rigPath);
            ParseObjVerticesAndNormalsOnly(bindObjPath, out var bindV, out var bindN);
            if (bindV.Count != rig.VertexSkinning.VertexCount) return;
            var posed = SourceRigPoser.EvaluatePose(rig, bindV, bindN, SourceRigPoser.CreateFighterPilotSeatedPose());
            AssignBonePivotsFromPosedRig(rig, posed);
        }
        catch
        {
            // Keep default pivots cleanly on fallback
        }
    }

    private void TryLoadArticulatedPilotPartsReadOnly(string pilotDir, string pilotTdcadPath)
    {
        string basicDir = Path.GetFullPath(Path.Combine(pilotDir, "..", "Basic Fighter Pilot"));
        string rigPath = Path.Combine(basicDir, "FighterPilot.rig.json");
        string bindObjPath = Path.Combine(basicDir, "FighterPilot.obj");
        string seatedObjPath = Path.Combine(basicDir, "FighterPilot_Seated.obj");
        if (!File.Exists(rigPath) || !File.Exists(bindObjPath) || !File.Exists(seatedObjPath))
            return;

        try
        {
            var rig = SourceRigPoser.LoadRig(rigPath);
            ParseObjVerticesAndNormalsOnly(bindObjPath, out var bindV, out var bindN);
            if (bindV.Count != rig.VertexSkinning.VertexCount) return;

            var posed = SourceRigPoser.EvaluatePose(rig, bindV, bindN, SourceRigPoser.CreateFighterPilotSeatedPose());
            AssignBonePivotsFromPosedRig(rig, posed);

            // Classify bones: 0 = Torso, 1 = Head (Neck1+), 2 = Left Forearm/Hand, 3 = Right Forearm/Hand
            int boneCount = rig.Bones.Count;
            var boneGroup = new int[boneCount];
            int neckIdx = FindBoneIndex(rig, "ValveBiped.Bip01_Neck1");
            int lForearmIdx = FindBoneIndex(rig, "ValveBiped.Bip01_L_Forearm");
            int rForearmIdx = FindBoneIndex(rig, "ValveBiped.Bip01_R_Forearm");
            for (int b = 0; b < boneCount; b++)
            {
                int cur = b;
                while (cur >= 0 && cur < boneCount)
                {
                    if (cur == neckIdx) { boneGroup[b] = 1; break; }
                    if (cur == lForearmIdx) { boneGroup[b] = 2; break; }
                    if (cur == rForearmIdx) { boneGroup[b] = 3; break; }
                    cur = rig.Bones[cur].ParentIndex;
                }
            }

            // Classify each vertex by dominant skinning group weight
            int vCount = rig.VertexSkinning.VertexCount;
            int stride = System.Math.Max(1, rig.VertexSkinning.BonesPerVertex);
            var vertGroup = new int[vCount];
            var gw = new double[4];
            for (int v = 0; v < vCount; v++)
            {
                gw[0] = gw[1] = gw[2] = gw[3] = 0.0;
                for (int k = 0; k < stride; k++)
                {
                    int bIdx = rig.VertexSkinning.BoneIndices[v * stride + k];
                    float w = rig.VertexSkinning.BoneWeights[v * stride + k];
                    if (w > 1e-6f && (uint)bIdx < (uint)boneCount)
                        gw[boneGroup[bIdx]] += w;
                }
                int bestG = 0;
                if (gw[1] > gw[bestG]) bestG = 1;
                if (gw[2] > gw[bestG]) bestG = 2;
                if (gw[3] > gw[bestG]) bestG = 3;
                vertGroup[v] = bestG;
            }

            var pilotDoc = TdcadParser.Parse(File.ReadAllText(pilotTdcadPath), pilotTdcadPath);
            var groupScenes = new BuiltScene[4];
            for (int i = 0; i < 4; i++)
            {
                var sc = new BuiltScene();
                foreach (var kv in pilotDoc.Materials)
                {
                    var clonedMat = new MaterialDef
                    {
                        Name = kv.Value.Name,
                        Color = kv.Value.Color,
                        Roughness = kv.Value.Roughness,
                        Metallic = kv.Value.Metallic,
                        Emissive = kv.Value.Emissive,
                        Alpha = kv.Value.Alpha,
                        TexturePath = kv.Value.TexturePath,
                        Tile = kv.Value.Tile
                    };
                    sc.Materials[kv.Key] = clonedMat;
                }
                ResolveMaterialTexturesAbsolute(sc, pilotDir);
                groupScenes[i] = sc;
            }

            Vec3[] pivots = [Vec3.Zero, _pilotNeckPivot, _pilotLeftElbowPivot, _pilotRightElbowPivot];
            PartitionSeatedObjIntoScenes(seatedObjPath, vertGroup, pivots, pilotDoc, groupScenes);

            if (groupScenes[0].Triangles.Count > 100 && groupScenes[1].Triangles.Count > 20)
            {
                Assets.Assets[AssetPilotTorso]    = groupScenes[0];
                Assets.Assets[AssetPilotHead]     = groupScenes[1];
                Assets.Assets[AssetPilotArmLeft]  = groupScenes[2];
                Assets.Assets[AssetPilotArmRight] = groupScenes[3];
            }
        }
        catch
        {
            // Keep monolithic AssetPilot safely on any parse/rig mismatch
        }
    }

    private void AssignBonePivotsFromPosedRig(SourceRigManifest rig, PosedRigResult posed)
    {
        int neckIdx = FindBoneIndex(rig, "ValveBiped.Bip01_Neck1");
        int lForearmIdx = FindBoneIndex(rig, "ValveBiped.Bip01_L_Forearm");
        int rForearmIdx = FindBoneIndex(rig, "ValveBiped.Bip01_R_Forearm");
        if (neckIdx >= 0) _pilotNeckPivot = posed.BoneWorldPositions[neckIdx];
        if (lForearmIdx >= 0) _pilotLeftElbowPivot = posed.BoneWorldPositions[lForearmIdx];
        if (rForearmIdx >= 0) _pilotRightElbowPivot = posed.BoneWorldPositions[rForearmIdx];
    }

    private static int FindBoneIndex(SourceRigManifest rig, string name)
    {
        for (int i = 0; i < rig.Bones.Count; i++)
        {
            if (rig.Bones[i].Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }

    private static void ParseObjVerticesAndNormalsOnly(string objPath, out List<Vec3> verts, out List<Vec3> normals)
    {
        verts = new List<Vec3>(26500);
        normals = new List<Vec3>(26500);
        foreach (string raw in File.ReadLines(objPath))
        {
            string line = raw.TrimStart();
            if (line.StartsWith("v ", StringComparison.Ordinal))
            {
                var p = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length >= 4)
                    verts.Add(new Vec3(ParseInv(p[1]), ParseInv(p[2]), ParseInv(p[3])));
            }
            else if (line.StartsWith("vn ", StringComparison.Ordinal))
            {
                var p = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length >= 4)
                    normals.Add(new Vec3(ParseInv(p[1]), ParseInv(p[2]), ParseInv(p[3])).Normalized());
            }
        }
    }

    private static void PartitionSeatedObjIntoScenes(
        string seatedObjPath, int[] vertGroup, Vec3[] pivots, TdcadDocument pilotDoc, BuiltScene[] groupScenes)
    {
        var verts = new List<Vec3>(26500);
        var uvs = new List<Vec2>(26500);
        var norms = new List<Vec3>(26500);
        string activeMat = "pilot_00";
        var bounds = new BBox[4];
        for (int i = 0; i < 4; i++) bounds[i] = BBox.Empty;

        static (int v, int vt, int vn) ParseFaceToken(string tok, int vCount, int vtCount, int vnCount)
        {
            var parts = tok.Split('/');
            int vi = int.Parse(parts[0], CultureInfo.InvariantCulture);
            if (vi < 0) vi = vCount + vi; else vi--;
            int vti = parts.Length > 1 && parts[1].Length > 0 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : 0;
            if (vti < 0) vti = vtCount + vti; else if (vti > 0) vti--; else vti = -1;
            int vni = parts.Length > 2 && parts[2].Length > 0 ? int.Parse(parts[2], CultureInfo.InvariantCulture) : 0;
            if (vni < 0) vni = vnCount + vni; else if (vni > 0) vni--; else vni = -1;
            return (vi, vti, vni);
        }

        foreach (string raw in File.ReadLines(seatedObjPath))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;

            if (line.StartsWith("v ", StringComparison.Ordinal))
            {
                var p = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length >= 4) verts.Add(new Vec3(ParseInv(p[1]), ParseInv(p[2]), ParseInv(p[3])));
            }
            else if (line.StartsWith("vt ", StringComparison.Ordinal))
            {
                var p = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length >= 3) uvs.Add(new Vec2(ParseInv(p[1]), ParseInv(p[2])));
            }
            else if (line.StartsWith("vn ", StringComparison.Ordinal))
            {
                var p = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length >= 4) norms.Add(new Vec3(ParseInv(p[1]), ParseInv(p[2]), ParseInv(p[3])).Normalized());
            }
            else if (line.StartsWith("usemtl ", StringComparison.Ordinal))
            {
                activeMat = line.Substring(7).Trim();
            }
            else if (line.StartsWith("f ", StringComparison.Ordinal))
            {
                var p = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 4) continue;

                var f0 = ParseFaceToken(p[1], verts.Count, uvs.Count, norms.Count);
                for (int k = 2; k < p.Length - 1; k++)
                {
                    var f1 = ParseFaceToken(p[k], verts.Count, uvs.Count, norms.Count);
                    var f2 = ParseFaceToken(p[k + 1], verts.Count, uvs.Count, norms.Count);

                    if ((uint)f0.v >= (uint)verts.Count || (uint)f1.v >= (uint)verts.Count || (uint)f2.v >= (uint)verts.Count)
                        continue;

                    int g0 = (uint)f0.v < (uint)vertGroup.Length ? vertGroup[f0.v] : 0;
                    int g1 = (uint)f1.v < (uint)vertGroup.Length ? vertGroup[f1.v] : 0;
                    int g2 = (uint)f2.v < (uint)vertGroup.Length ? vertGroup[f2.v] : 0;
                    int g = (g0 == g1 || g0 == g2) ? g0 : (g1 == g2 ? g1 : g0);

                    Vec3 piv = pivots[g];
                    Vec3 p0 = verts[f0.v] - piv;
                    Vec3 p1 = verts[f1.v] - piv;
                    Vec3 p2 = verts[f2.v] - piv;
                    Vec3 fn = Vec3.Cross(p1 - p0, p2 - p0).Normalized();
                    if (fn.LengthSquared < 1e-10) fn = Vec3.UnitY;

                    Vec2 uv0 = (uint)f0.vt < (uint)uvs.Count ? uvs[f0.vt] : Vec2.Zero;
                    Vec2 uv1 = (uint)f1.vt < (uint)uvs.Count ? uvs[f1.vt] : Vec2.Zero;
                    Vec2 uv2 = (uint)f2.vt < (uint)uvs.Count ? uvs[f2.vt] : Vec2.Zero;
                    Vec3? n0 = (uint)f0.vn < (uint)norms.Count ? norms[f0.vn] : null;
                    Vec3? n1 = (uint)f1.vn < (uint)norms.Count ? norms[f1.vn] : null;
                    Vec3? n2 = (uint)f2.vn < (uint)norms.Count ? norms[f2.vn] : null;

                    var mat = pilotDoc.ResolveMaterial(activeMat);
                    if (!groupScenes[g].Materials.ContainsKey(mat.Name))
                        groupScenes[g].Materials[mat.Name] = mat;

                    groupScenes[g].Triangles.Add(new RenderTriangle(
                        p0, p1, p2, fn, uv0, uv1, uv2,
                        mat.Name, "character_mesh", 27, mat.Alpha, mat.IsCutaway, n0, n1, n2));

                    bounds[g].Expand(p0);
                    bounds[g].Expand(p1);
                    bounds[g].Expand(p2);
                }
            }
        }

        for (int i = 0; i < 4; i++)
            groupScenes[i].TotalBounds = bounds[i];
    }

    private static double ParseInv(string s) =>
        double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

    public static Mat4 BuildFighterWorldMatrix(ValkyrieRigPose pose) =>
        Mat4.Translation(pose.Position) *
        Mat4.RotationY(pose.YawDeg) *
        Mat4.RotationX(pose.PitchDeg) *
        Mat4.RotationZ(pose.RollDeg);

    public static double ComputeTurbineSpinAngleDeg(ValkyrieRigPose pose, double timeSec) =>
        pose.TurbineSpinAngleDeg ?? timeSec * (1440.0 + 5760.0 * pose.Throttle01 + 2880.0 * pose.Afterburner01);

    public static Mat4 ComputeHoundStationWorldMatrix(ValkyrieRigPose pose, int stationIndex)
    {
        Mat4 bodyWorld = BuildFighterWorldMatrix(pose);
        Vec3 local = stationIndex switch
        {
            0 => new Vec3( 3.5625,  0.08, -4.35),
            1 => new Vec3(-3.5625,  0.08, -4.35),
            2 => new Vec3( 5.845,  -0.39, -4.92),
            _ => new Vec3(-5.845,  -0.39, -4.92),
        };
        return bodyWorld * Mat4.Translation(local);
    }

    public static Mat4 ComputeApocalypseStationWorldMatrix(ValkyrieRigPose pose, int stationIndex)
    {
        Mat4 bodyWorld = BuildFighterWorldMatrix(pose);
        Vec3 local = stationIndex == 0 ? new Vec3(2.44, -0.26, -4.25) : new Vec3(-2.44, -0.26, -4.25);
        return bodyWorld * Mat4.Translation(local);
    }

    /// <summary>
    /// Computes the exact unscaled world transform for a named Valkyrie structural part or weapon station
    /// (for scale-sensitive parts such as pilot and nose lasers, callers pass explicit scale to DetachPart).
    /// </summary>
    public static Mat4 ComputePartWorldMatrix(ValkyrieRigPose pose, string partKey, double timeSec = 0.0)
    {
        Mat4 bodyWorld = BuildFighterWorldMatrix(pose);
        double canopyFrac = System.Math.Clamp(pose.CanopyOpen01, 0.0, 1.0);
        return partKey switch
        {
            PartCanopy         => bodyWorld * Mat4.Translation(ValkyrieBodyBuilder.CanopyOpenOffset * canopyFrac),
            PartTailLeft       => bodyWorld * Mat4.Translation(TailLeftBodyLocal),
            PartTailRight      => bodyWorld * Mat4.Translation(TailRightBodyLocal),
            PartIntake         => bodyWorld,
            PartIntakeTurbine  => bodyWorld * Mat4.Translation(ValkyrieIntakeBuilder.TurbinePivotLocal) * Mat4.RotationZ(ComputeTurbineSpinAngleDeg(pose, timeSec)),
            PartPilot          => bodyWorld * Mat4.Translation(PilotBodyLocal),
            PartNoseLaserLeft  => bodyWorld * Mat4.Translation(NoseLaserLeftLocal),
            PartNoseLaserRight => bodyWorld * Mat4.Translation(NoseLaserRightLocal),
            _ when partKey.StartsWith("hound_", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(partKey.AsSpan(6), out int hIdx)
                && (uint)hIdx < 4u => ComputeHoundStationWorldMatrix(pose, hIdx),
            _ when partKey.StartsWith("apocalypse_", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(partKey.AsSpan(11), out int aIdx)
                && (uint)aIdx < 2u => ComputeApocalypseStationWorldMatrix(pose, aIdx),
            _ => bodyWorld
        };
    }

    /// <summary>
    /// Emits articulated Valkyrie draw calls plus break-apart structural separation (shearing gull wings,
    /// gull tails, F-16 intake + spinning compressor fan, sliding canopy, ordnance, forward/aft core halves,
    /// nose lasers, pilot, and tumbling 3D debris chunks).
    /// </summary>
    public void EmitBreakupIntoFrame(
        FilmFrameState frame, ValkyrieRigPose pose, FighterBreakupState breakup, double timeSec, Random rng)
    {
        Mat4 bodyWorld = BuildFighterWorldMatrix(pose);
        float pwr = System.Math.Clamp(breakup.PowerLevel01, 0f, 1f);
        float albedo = 1.0f - breakup.HullCharred01 * 0.45f - (1.0f - pwr) * 0.18f;
        float ovl = System.Math.Clamp(breakup.CoreOverload01, 0f, 1f);

        float warm = System.Math.Clamp(pose.EngineWarmup01, 0f, 1f);
        float burnerGlow = pose.ExhaustMode switch
        {
            EngineExhaustMode.AtmosphereAfterburner => pwr * warm * (0.65f + 2.55f * pose.Afterburner01),
            EngineExhaustMode.SpaceParticles        => pwr * warm * (0.85f + 1.80f * pose.Throttle01),
            _                                       => pwr * warm * (0.25f + 0.45f * pose.Throttle01)
        };
        var bodyOverrides = new Dictionary<string, MaterialGlowOverride>(StringComparer.OrdinalIgnoreCase)
        {
            ["vk_nozzle_core_glow"] = warm < 0.02f && ovl < 0.02f
                ? new(0.02f, 0f, 1f, 1f, 1f, 0f, 0.25f)
                : new(burnerGlow + ovl * 2.5f, pose.Afterburner01 * 1.4f * pwr * warm, 1.0f, 0.42f, 0.22f, pose.Afterburner01 * 0.45f)
        };
        float globalEm = pwr + ovl * 2.4f;

        bool wingsIntact = !breakup.IsDetached(PartWingLeft) && !breakup.IsDetached(PartWingRight);
        if (!breakup.HullSplit && wingsIntact)
        {
            frame.Meshes.Add(new MeshDrawCall(AssetBodyShell, bodyWorld, bodyOverrides, globalEm, albedo));
        }
        else
        {
            if (!breakup.HullSplit)
            {
                frame.Meshes.Add(new MeshDrawCall(AssetCore, bodyWorld, bodyOverrides, globalEm, albedo));
            }
            else
            {
                if (!breakup.IsDetached(PartBodyFwd))
                    frame.Meshes.Add(new MeshDrawCall(AssetBodyFwd, bodyWorld, bodyOverrides, globalEm, albedo));
                if (!breakup.IsDetached(PartBodyAft))
                    frame.Meshes.Add(new MeshDrawCall(AssetBodyAft, bodyWorld, bodyOverrides, globalEm, albedo));
            }
            if (!breakup.IsDetached(PartWingLeft))
                frame.Meshes.Add(new MeshDrawCall(AssetWingLeft, bodyWorld, null, globalEm, albedo));
            if (!breakup.IsDetached(PartWingRight))
                frame.Meshes.Add(new MeshDrawCall(AssetWingRight, bodyWorld, null, globalEm, albedo));
        }

        if (Assets.Assets.ContainsKey(AssetNozzleGimbal) && (!breakup.HullSplit || !breakup.IsDetached(PartBodyAft)))
        {
            Mat4 nozL = bodyWorld * Mat4.Translation(ValkyrieBodyBuilder.NozzleGimbalPivotLeft)
                * Mat4.RotationY(pose.NozzleLeftYawDeg) * Mat4.RotationX(pose.NozzleLeftPitchDeg);
            Mat4 nozR = bodyWorld * Mat4.Translation(ValkyrieBodyBuilder.NozzleGimbalPivotRight)
                * Mat4.RotationY(pose.NozzleRightYawDeg) * Mat4.RotationX(pose.NozzleRightPitchDeg);
            frame.Meshes.Add(new MeshDrawCall(AssetNozzleGimbal, nozL, bodyOverrides, globalEm, albedo));
            frame.Meshes.Add(new MeshDrawCall(AssetNozzleGimbal, nozR, bodyOverrides, globalEm, albedo));
        }

        double doorFrac = System.Math.Clamp(pose.GearDoorsOpen01, 0.0, 1.0);
        if (!breakup.HullSplit || !breakup.IsDetached(PartBodyFwd))
        {
            frame.Meshes.Add(new MeshDrawCall(AssetNoseDoorLeft,  bodyWorld * Mat4.Translation(NoseDoorHingeL) * Mat4.RotationZ(-84.0 * doorFrac), null, pwr, albedo));
            frame.Meshes.Add(new MeshDrawCall(AssetNoseDoorRight, bodyWorld * Mat4.Translation(NoseDoorHingeR) * Mat4.RotationZ( 84.0 * doorFrac), null, pwr, albedo));
        }
        if (!breakup.HullSplit || !breakup.IsDetached(PartBodyAft))
        {
            frame.Meshes.Add(new MeshDrawCall(AssetMainDoorLeft,  bodyWorld * Mat4.Translation(MainDoorHingeL) * Mat4.RotationZ(-84.0 * doorFrac), null, pwr, albedo));
            frame.Meshes.Add(new MeshDrawCall(AssetMainDoorRight, bodyWorld * Mat4.Translation(MainDoorHingeR) * Mat4.RotationZ( 84.0 * doorFrac), null, pwr, albedo));
        }

        if (!breakup.IsDetached(PartTailLeft))
            frame.Meshes.Add(new MeshDrawCall(AssetTailLeft, ComputePartWorldMatrix(pose, PartTailLeft), null, globalEm, albedo));
        if (!breakup.IsDetached(PartTailRight))
            frame.Meshes.Add(new MeshDrawCall(AssetTailRight, ComputePartWorldMatrix(pose, PartTailRight), null, globalEm, albedo));
        if (!breakup.IsDetached(PartCanopy))
            frame.Meshes.Add(new MeshDrawCall(AssetCanopy, ComputePartWorldMatrix(pose, PartCanopy), null, pwr, albedo));

        if (!breakup.IsDetached(PartIntake))
        {
            frame.Meshes.Add(new MeshDrawCall(AssetIntakeShell, bodyWorld, null, globalEm, albedo));
            if (!breakup.IsDetached(PartIntakeTurbine))
                frame.Meshes.Add(new MeshDrawCall(AssetIntakeTurbine, ComputePartWorldMatrix(pose, PartIntakeTurbine, timeSec), null, pwr, albedo));
        }

        if (Assets.Assets.ContainsKey(AssetPilot) && !breakup.IsDetached(PartPilot))
            frame.Meshes.Add(new MeshDrawCall(AssetPilot, ComputePartWorldMatrix(pose, PartPilot) * Mat4.Scale(new Vec3(1.15, 1.15, 1.15)), null, pwr, albedo));

        if (Assets.Assets.ContainsKey(AssetNoseLaser))
        {
            Mat4 sLaser = Mat4.Scale(new Vec3(0.54, 0.54, 0.54));
            if (!breakup.IsDetached(PartNoseLaserLeft))
                frame.Meshes.Add(new MeshDrawCall(AssetNoseLaser, ComputePartWorldMatrix(pose, PartNoseLaserLeft) * sLaser, null, pwr, albedo));
            if (!breakup.IsDetached(PartNoseLaserRight))
                frame.Meshes.Add(new MeshDrawCall(AssetNoseLaser, ComputePartWorldMatrix(pose, PartNoseLaserRight) * sLaser, null, pwr, albedo));
        }

        for (int i = 0; i < 4; i++)
        {
            if (pose.HoundMounted[i] && !breakup.IsDetached($"hound_{i}"))
                frame.Meshes.Add(new MeshDrawCall(AssetHound, ComputeHoundStationWorldMatrix(pose, i), null, pwr, albedo));
        }
        for (int i = 0; i < 2; i++)
        {
            if (pose.ApocalypseMounted[i] && !breakup.IsDetached($"apocalypse_{i}"))
                frame.Meshes.Add(new MeshDrawCall(AssetApocalypse, ComputeApocalypseStationWorldMatrix(pose, i), null, pwr, albedo));
        }

        if ((!breakup.HullSplit || !breakup.IsDetached(PartBodyAft)) && pwr > 0.15f)
        {
            Vec3 exhaustDir = bodyWorld.TransformDirection(new Vec3(0, 0, -1)).Normalized();
            var scaledPose = new ValkyrieRigPose
            {
                Position = pose.Position, Velocity = pose.Velocity,
                YawDeg = pose.YawDeg, PitchDeg = pose.PitchDeg, RollDeg = pose.RollDeg,
                ExhaustMode = pose.ExhaustMode,
                Throttle01 = pose.Throttle01 * pwr,
                Afterburner01 = pose.Afterburner01 * pwr
            };
            foreach (double sideX in new[] { -0.94, 0.94 })
            {
                Vec3 exhaustPos = bodyWorld.TransformPoint(new Vec3(sideX, 0.78, -8.625));
                EmitNozzleExhaustVfx(frame, scaledPose, exhaustPos, exhaustDir, timeSec, rng);
            }
        }

        breakup.EmitDetachedAndDebrisDrawCalls(frame.Meshes);
    }

    /// <summary>
    /// Emits all articulated Valkyrie meshes including the high-speed spinning intake turbine,
    /// sliding canopy, carrier gear &amp; bay doors, ordnance, and twin gen-5 nozzle exhaust VFX.
    /// </summary>
    public void EmitIntoFrame(FilmFrameState frame, ValkyrieRigPose pose, double timeSec, Random rng)
    {
        Mat4 bodyWorld = BuildFighterWorldMatrix(pose);

        float warm = System.Math.Clamp(pose.EngineWarmup01, 0f, 1f);
        float burnerGlow = pose.ExhaustMode switch
        {
            EngineExhaustMode.AtmosphereAfterburner => warm * (0.65f + 2.55f * pose.Afterburner01),
            EngineExhaustMode.SpaceParticles        => warm * (0.85f + 1.80f * pose.Throttle01),
            _                                       => warm * (0.25f + 0.45f * pose.Throttle01)
        };
        var bodyOverrides = new Dictionary<string, MaterialGlowOverride>(StringComparer.OrdinalIgnoreCase)
        {
            ["vk_nozzle_core_glow"] = warm < 0.02f
                ? new(0.02f, 0f, 1f, 1f, 1f, 0f, 0.25f)
                : new(burnerGlow, pose.Afterburner01 * 1.4f * warm, 1.0f, 0.42f, 0.22f, pose.Afterburner01 * 0.45f)
        };

        // 1. Airframe fuselage shell, gull tails, gimbaled gen-5 nozzles, nose lasers & seated HRE pilot
        frame.Meshes.Add(new MeshDrawCall(AssetBodyShell, bodyWorld, bodyOverrides));
        if (Assets.Assets.ContainsKey(AssetNozzleGimbal))
        {
            Mat4 nozL = bodyWorld * Mat4.Translation(ValkyrieBodyBuilder.NozzleGimbalPivotLeft)
                * Mat4.RotationY(pose.NozzleLeftYawDeg) * Mat4.RotationX(pose.NozzleLeftPitchDeg);
            Mat4 nozR = bodyWorld * Mat4.Translation(ValkyrieBodyBuilder.NozzleGimbalPivotRight)
                * Mat4.RotationY(pose.NozzleRightYawDeg) * Mat4.RotationX(pose.NozzleRightPitchDeg);
            frame.Meshes.Add(new MeshDrawCall(AssetNozzleGimbal, nozL, bodyOverrides));
            frame.Meshes.Add(new MeshDrawCall(AssetNozzleGimbal, nozR, bodyOverrides));
        }
        frame.Meshes.Add(new MeshDrawCall(AssetTailLeft,  bodyWorld * Mat4.Translation(TailLeftBodyLocal)));
        frame.Meshes.Add(new MeshDrawCall(AssetTailRight, bodyWorld * Mat4.Translation(TailRightBodyLocal)));

        Mat4 pilotBase = bodyWorld * Mat4.Translation(PilotBodyLocal) * Mat4.Scale(new Vec3(1.15, 1.15, 1.15));
        if (Assets.Assets.ContainsKey(AssetPilotTorso))
        {
            frame.Meshes.Add(new MeshDrawCall(AssetPilotTorso, pilotBase));
            frame.Meshes.Add(new MeshDrawCall(AssetPilotHead, pilotBase
                * Mat4.Translation(_pilotNeckPivot)
                * Mat4.RotationY(pose.PilotHeadYawDeg)
                * Mat4.RotationX(pose.PilotHeadPitchDeg)));
            frame.Meshes.Add(new MeshDrawCall(AssetPilotArmLeft, pilotBase
                * Mat4.Translation(_pilotLeftElbowPivot)
                * Mat4.RotationY(pose.PilotLeftHandYawDeg)
                * Mat4.RotationX(pose.PilotLeftHandPitchDeg)));
            frame.Meshes.Add(new MeshDrawCall(AssetPilotArmRight, pilotBase
                * Mat4.Translation(_pilotRightElbowPivot)
                * Mat4.RotationY(pose.PilotRightHandYawDeg)
                * Mat4.RotationX(pose.PilotRightHandPitchDeg)));
        }
        else if (Assets.Assets.ContainsKey(AssetPilot))
        {
            frame.Meshes.Add(new MeshDrawCall(AssetPilot, pilotBase));
        }

        if (Assets.Assets.ContainsKey(AssetNoseLaser))
        {
            Mat4 sLaser = Mat4.Scale(new Vec3(0.54, 0.54, 0.54));
            frame.Meshes.Add(new MeshDrawCall(AssetNoseLaser, bodyWorld * Mat4.Translation(NoseLaserLeftLocal)  * sLaser));
            frame.Meshes.Add(new MeshDrawCall(AssetNoseLaser, bodyWorld * Mat4.Translation(NoseLaserRightLocal) * sLaser));
        }

        // 2. F-16 Belly Air Intake Shell + High-Speed Spinning Compressor Turbine Fan around +Z
        frame.Meshes.Add(new MeshDrawCall(AssetIntakeShell, bodyWorld));
        double turbineDeg = ComputeTurbineSpinAngleDeg(pose, timeSec);
        Mat4 turbineWorld = bodyWorld *
            Mat4.Translation(ValkyrieIntakeBuilder.TurbinePivotLocal) *
            Mat4.RotationZ(turbineDeg);
        frame.Meshes.Add(new MeshDrawCall(AssetIntakeTurbine, turbineWorld));

        // 3. Forward-Sliding 2-Bar Transparent Canopy along -4 deg Flush Deck Rails
        double canopyFrac = System.Math.Clamp(pose.CanopyOpen01, 0.0, 1.0);
        frame.Meshes.Add(new MeshDrawCall(AssetCanopy, bodyWorld * Mat4.Translation(ValkyrieBodyBuilder.CanopyOpenOffset * canopyFrac)));

        // 4. Hinged Nose & Twin Main Gear Bay Doors + Telescoping Retractable Landing Gear
        if (Assets.Assets.ContainsKey(AssetNozzleGimbal) && (!breakup.HullSplit || !breakup.IsDetached(PartBodyAft)))
        {
            Mat4 nozL = bodyWorld * Mat4.Translation(ValkyrieBodyBuilder.NozzleGimbalPivotLeft)
                * Mat4.RotationY(pose.NozzleLeftYawDeg) * Mat4.RotationX(pose.NozzleLeftPitchDeg);
            Mat4 nozR = bodyWorld * Mat4.Translation(ValkyrieBodyBuilder.NozzleGimbalPivotRight)
                * Mat4.RotationY(pose.NozzleRightYawDeg) * Mat4.RotationX(pose.NozzleRightPitchDeg);
            frame.Meshes.Add(new MeshDrawCall(AssetNozzleGimbal, nozL, bodyOverrides, globalEm, albedo));
            frame.Meshes.Add(new MeshDrawCall(AssetNozzleGimbal, nozR, bodyOverrides, globalEm, albedo));
        }

        double doorFrac = System.Math.Clamp(pose.GearDoorsOpen01, 0.0, 1.0);
        double gearFrac = System.Math.Clamp(pose.GearDeploy01, 0.0, 1.0);

        frame.Meshes.Add(new MeshDrawCall(AssetNoseDoorLeft,  bodyWorld * Mat4.Translation(NoseDoorHingeL) * Mat4.RotationZ(-84.0 * doorFrac)));
        frame.Meshes.Add(new MeshDrawCall(AssetNoseDoorRight, bodyWorld * Mat4.Translation(NoseDoorHingeR) * Mat4.RotationZ( 84.0 * doorFrac)));
        frame.Meshes.Add(new MeshDrawCall(AssetMainDoorLeft,  bodyWorld * Mat4.Translation(MainDoorHingeL) * Mat4.RotationZ(-84.0 * doorFrac)));
        frame.Meshes.Add(new MeshDrawCall(AssetMainDoorRight, bodyWorld * Mat4.Translation(MainDoorHingeR) * Mat4.RotationZ( 84.0 * doorFrac)));

        if (gearFrac > 0.04)
        {
            double retractDeg = (1.0 - gearFrac) * 88.0;
            double compNoseY = 0.62 + 0.38 * gearFrac;
            double compRearY = 0.72 + 0.28 * gearFrac;

            frame.Meshes.Add(new MeshDrawCall(AssetNoseGear, bodyWorld *
                Mat4.Translation(ValkyrieLandingGearBuilder.NoseTrunnionBodyLocal) *
                Mat4.RotationX(retractDeg) *
                Mat4.Scale(new Vec3(1.0, compNoseY, 1.0))));

            frame.Meshes.Add(new MeshDrawCall(AssetRearGear, bodyWorld *
                Mat4.Translation(ValkyrieLandingGearBuilder.RearTrunnionBodyLocalLeft) *
                Mat4.RotationX(retractDeg) *
                Mat4.Scale(new Vec3(1.0, compRearY, 1.0))));

            frame.Meshes.Add(new MeshDrawCall(AssetRearGear, bodyWorld *
                Mat4.Translation(ValkyrieLandingGearBuilder.RearTrunnionBodyLocalRight) *
                Mat4.RotationX(retractDeg) *
                Mat4.Scale(new Vec3(1.0, compRearY, 1.0))));
        }

        // 5. Detachable Hardpoint Ordnance (4x Piranha Hounds + 2x Hero Apocalypse Nuclear Torpedoes)
        for (int i = 0; i < 4; i++)
        {
            if (pose.HoundMounted[i])
                frame.Meshes.Add(new MeshDrawCall(AssetHound, ComputeHoundStationWorldMatrix(pose, i)));
        }
        for (int i = 0; i < 2; i++)
        {
            if (pose.ApocalypseMounted[i])
                frame.Meshes.Add(new MeshDrawCall(AssetApocalypse, ComputeApocalypseStationWorldMatrix(pose, i)));
        }

        // 6. Twin Gen-5 Engine Exhaust VFX & Nose Medium Laser Pulses
        if (warm > 0.12f)
        {
            Vec3 exhaustDirL = bodyWorld.TransformDirection(
                (Mat4.RotationY(pose.NozzleLeftYawDeg) * Mat4.RotationX(pose.NozzleLeftPitchDeg)).TransformDirection(new Vec3(0, 0, -1))).Normalized();
            Vec3 exhaustDirR = bodyWorld.TransformDirection(
                (Mat4.RotationY(pose.NozzleRightYawDeg) * Mat4.RotationX(pose.NozzleRightPitchDeg)).TransformDirection(new Vec3(0, 0, -1))).Normalized();
            EmitNozzleExhaustVfx(frame, pose, bodyWorld.TransformPoint(new Vec3( 0.94, 0.78, -8.625)), exhaustDirL, timeSec, rng);
            EmitNozzleExhaustVfx(frame, pose, bodyWorld.TransformPoint(new Vec3(-0.94, 0.78, -8.625)), exhaustDirR, timeSec, rng);
        }

        if (pose.NoseLasersFiring)
        {
            Vec3 fwd = bodyWorld.TransformDirection(Vec3.UnitZ).Normalized();
            foreach (double sideX in new[] { -0.21, 0.21 })
            {
                Vec3 muz = bodyWorld.TransformPoint(new Vec3(sideX, 0.16, 2.02));
                float pulse = 0.76f + 0.24f * (float)rng.NextDouble();
                frame.Beams.Add(new VfxBeam(muz, muz + fwd * (2.6 + rng.NextDouble() * 1.1), 0.16f * pulse, 0.04f, 0.22f, 1.00f, 0.45f, 0.96f, 0.96f));
                frame.Particles.Add(new VfxParticle(muz + fwd * 0.15, fwd * 30.0, 0.34f * pulse, 0.08f, 0.30f, 1.00f, 0.55f, 0.95f, 0.95f));
            }
            Vec3 mid = bodyWorld.TransformPoint(new Vec3(0.0, 0.16, 2.05));
            frame.DynamicLights.Add(new VfxPointLight(mid, 0.26f, 1.00f, 0.48f, 10.0f, 16.0f));
        }
    }

    private static void EmitNozzleExhaustVfx(
        FilmFrameState frame, ValkyrieRigPose pose, Vec3 exhaustPos, Vec3 exhaustDir, double timeSec, Random rng)
    {
        if (pose.ExhaustMode == EngineExhaustMode.SpaceParticles)
        {
            double thr = 0.45 + 0.55 * pose.Throttle01;
            int pCount = 3 + (int)(thr * 4.0);
            for (int k = 0; k < pCount; k++)
            {
                Vec3 jitter = new((rng.NextDouble() - 0.5) * 0.18, (rng.NextDouble() - 0.5) * 0.18, 0.0);
                double d = 0.22 + rng.NextDouble() * 2.2 * thr;
                frame.Particles.Add(new VfxParticle(
                    exhaustPos + exhaustDir * d + jitter * (0.2 + d * 0.3),
                    exhaustDir * 24.0 + pose.Velocity * 0.15,
                    (float)(0.26 + 0.22 * thr), 0.05f,
                    0.35f, 0.80f, 1.00f,
                    0.82f, 0.85f));
            }
            frame.DynamicLights.Add(new VfxPointLight(exhaustPos + exhaustDir * 0.55, 0.35f, 0.72f, 1.0f, 9.0f, (float)(6.0 + 7.0 * thr)));
        }
        else if (pose.ExhaustMode == EngineExhaustMode.AtmosphereAfterburner)
        {
            float ab = System.Math.Clamp(pose.Afterburner01, 0.2f, 1.0f);
            double flicker = 0.88 + 0.22 * System.Math.Sin(timeSec * 44.0 + rng.NextDouble() * 0.6);
            double plumeLen = (2.8 + 4.8 * ab) * flicker;
            frame.Beams.Add(new VfxBeam(exhaustPos, exhaustPos + exhaustDir * plumeLen,
                (float)(0.42 + 0.16 * ab), 0.06f, 1.0f, 0.42f, 0.16f, 0.88f, 0.90f));
            frame.DynamicLights.Add(new VfxPointLight(exhaustPos + exhaustDir * 0.9, 1.0f, 0.44f, 0.18f, 14.0f, 16.0f * ab));
        }
        else
        {
            for (int k = 0; k < 2; k++)
            {
                double dist = 0.32 + rng.NextDouble() * 1.4;
                frame.Particles.Add(new VfxParticle(
                    exhaustPos + exhaustDir * dist,
                    exhaustDir * 12.0 + new Vec3((rng.NextDouble() - 0.5) * 0.6, 0.35, 0),
                    (float)(0.26 + rng.NextDouble() * 0.20),
                    0.0f, 0.82f, 0.86f, 0.90f, 0.09f, 0.0f, IsAlphaBlended: true));
            }
        }
    }
}
