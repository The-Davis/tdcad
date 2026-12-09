using Tdcad.Core.Document;
using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;
using Tdcad.Core.Scene;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Per-frame mechanical articulation &amp; combat state of the modernized tracked <b>Arrow IV Assault Vehicle</b>.
/// Drives all 112 crawling 3D track links, 12 roadwheels, 4 toothed drive/idler sprockets,
/// 2 independently scanning side small-laser turrets, rotating turntable, elevating 8-tube launcher rack,
/// independent per-tube front &amp; rear armored blast doors, headlights/taillights, and missile occupancy!
/// </summary>
public sealed class Arrow4RigPose
{
    /// <summary>World ground-contact track midpoint position (Y = 0 sits all track grousers dead-flush on mud).</summary>
    public Vec3 Position { get; set; }

    /// <summary>Vehicle heading yaw in degrees (0 = +Z North, +90 = +X East).</summary>
    public double YawDeg { get; set; }

    /// <summary>Sprung chassis pitch in degrees (+ = nose dive under braking, - = squat under throttle).</summary>
    public double SuspensionPitchDeg { get; set; }

    /// <summary>Sprung chassis roll in degrees (subtle mud-bog tilt).</summary>
    public double SuspensionRollDeg { get; set; }

    /// <summary>Sprung chassis vertical heave in meters.</summary>
    public double SuspensionHeaveY { get; set; }

    /// <summary>Cumulative forward travel distance in meters driving all 112 track links, 12 roadwheels &amp; 4 sprockets in exact 1:1 lockstep!</summary>
    public double TrackScrollMeters { get; set; }

    /// <summary>Independent azimuth yaw angles (degrees) of the Port (+X) &amp; Starboard (-X) side small-laser turrets.</summary>
    public double LeftSideLaserYawDeg { get; set; } = 22.0;
    public double RightSideLaserYawDeg { get; set; } = -22.0;

    /// <summary>Artillery turntable azimuth yaw in degrees relative to the chassis.</summary>
    public double TurntableYawDeg { get; set; }

    /// <summary>8-tube Arrow IV missile launcher elevation angle in degrees (6.0 = travel rest, 42.0 = steep artillery launch!).</summary>
    public double LauncherElevationDeg { get; set; } = 6.0;

    /// <summary>Independent front &amp; rear blast-door open fraction [0 = sealed, 1 = fully swung open] for each of the 8 tubes (0..3 Upper, 4..7 Lower).</summary>
    public double[] TubeDoorOpen01 { get; } = new double[8];

    /// <summary>Whether each of the 8 launch tubes currently contains its seated stowed Arrow IV missile.</summary>
    public bool[] TubeHasMissile { get; } = [true, true, true, true, true, true, true, true];

    /// <summary>Forward dual-beam armored headlight intensity (0..1).</summary>
    public float Headlights01 { get; set; } = 1.0f;

    /// <summary>Rear crimson tactical taillight / brake-light intensity (0..1).</summary>
    public float Taillights01 { get; set; } = 1.0f;
}

/// <summary>
/// Articulated per-frame state of a launched <b>Arrow IV Heavy Artillery Homing Missile</b> in flight,
/// featuring continuous cruciform tail-stabilizer and forward-canard fin deployment!
/// </summary>
public sealed class Arrow4FlightMissileState
{
    public Vec3 Position { get; set; }
    public Vec3 Forward { get; set; } = Vec3.UnitZ;
    public double RollDeg { get; set; }

    /// <summary>0.0 = fully folded flush inside launch tube; 1.0 = fully deployed X-cruciform flight fins!</summary>
    public double FinDeploy01 { get; set; }

    /// <summary>Solid-propellant rocket motor burn throttle (0..1.5) driving nozzle throat glow &amp; flame beam.</summary>
    public float BurnThrottle01 { get; set; } = 1.0f;
}

/// <summary>
/// Articulated GPU asset loader &amp; hierarchical frame emitter for the modernized <b>Arrow IV Assault Vehicle</b>
/// and its deployable-fin <b>Arrow IV Heavy Artillery Homing Missile</b>.
/// </summary>
public sealed class Arrow4VehicleRig
{
    // Ground-centered vehicle shift from Arrow-IVTank.tdcad root space:
    //   Chassis mounted at (0.5625, -1.05, 4.6875); grouser bottom at chassis Y = -2.205 -> root Y = -3.255 -> lift +3.255 m!
    //   Track contact midpoint in chassis = -4.12 -> root Z = +0.5675 -> shift -0.5675 m so vehicle centers at Z = 0!
    private static readonly Vec3 RootShift = new(0.0, 3.255, -0.5675);
    private static readonly Vec3 ChassisMountInVeh = new Vec3(0.5625, -1.05, 4.6875) + RootShift;
    private static readonly Vec3 TurntablePivotInVeh = new Vec3(0.5625, -1.05, 4.6875) + Arrow4ChassisBuilder.TurntablePivotLocal + RootShift;

    // Rear-mounted elevation trunnion pivot on turntable yoke so raising 6 -> 42 deg lifts muzzles dramatically
    // while keeping the rear exhaust blast doors completely clear of the chassis engine deck!
    private static readonly Vec3 ElevationTrunnionInVeh = new(0.0, 3.62, -3.35);

    private const double RestLauncherElevDeg = 6.0;

    /// <summary>
    /// Descriptor for each of the 8 modular Arrow IV launcher tubes (0..3 Upper Tier, 4..7 Lower Tier).
    /// Tube 0 (Upper-Leftmost, X = +1.6875) is the primary hero firing tube!
    /// </summary>
    public readonly record struct LaunchTubeSpec(int Index, bool IsUpperTier, Vec3 RootPosInTank);

    public static readonly LaunchTubeSpec[] Tubes =
    [
        // Upper Tier (Top-hinged doors: front opens -168 deg upright, rear opens +142 deg!)
        new(0, true,  new Vec3( 1.6875, 2.2434, -0.2484)),
        new(1, true,  new Vec3( 0.5625, 2.2434, -0.2484)),
        new(2, true,  new Vec3(-0.5625, 2.2434, -0.2484)),
        new(3, true,  new Vec3(-1.6875, 2.2434, -0.2484)),
        // Lower Tier (Bottom-hinged doors: front opens +132 deg downward, rear opens -125 deg!)
        new(4, false, new Vec3( 1.6875, 1.0499, -0.1230)),
        new(5, false, new Vec3( 0.5625, 1.0499, -0.1230)),
        new(6, false, new Vec3(-0.5625, 1.0499, -0.1230)),
        new(7, false, new Vec3(-1.6875, 1.0499, -0.1230))
    ];

    public FilmAssetLibrary Assets { get; }

    public Arrow4VehicleRig(string arrow4ModelDir, FilmAssetLibrary? existingLibrary = null)
    {
        Assets = existingLibrary ?? new FilmAssetLibrary(arrow4ModelDir);
        EnsureModelsExist(arrow4ModelDir);
        LoadRigAssets(arrow4ModelDir);
    }

    private static void EnsureModelsExist(string dir)
    {
        if (!File.Exists(Path.Combine(dir, Arrow4MissileBuilder.DeployedFileName)) ||
            !File.Exists(Path.Combine(dir, Arrow4MissileBuilder.StowedFileName)))
            Arrow4MissileBuilder.BuildStandaloneMissiles(dir);

        if (!File.Exists(Path.Combine(dir, Arrow4RackBuilder.UpperRackFileName)) ||
            !File.Exists(Path.Combine(dir, Arrow4RackBuilder.LowerRackFileName)))
            Arrow4RackBuilder.BuildStandaloneRacks(dir, updateRootTank: false);

        if (!File.Exists(Path.Combine(dir, Arrow4ChassisBuilder.ChassisFileName)))
            Arrow4ChassisBuilder.BuildStandaloneChassis(dir, updateRootTank: false);
    }

    private void LoadRigAssets(string dir)
    {
        if (Assets.Assets.ContainsKey("arrow4_chassis_hull"))
            return;

        // 1. Tracked Chassis split into Hull + #arrow4_roadwheel + #arrow4_drive_sprocket + #arrow4_track_link + #arrow4_side_laser_turret
        string chassisPath = Path.Combine(dir, Arrow4ChassisBuilder.ChassisFileName);
        var chassisDoc = TdcadParser.Parse(File.ReadAllText(chassisPath), chassisPath);
        ExtractInlineSubmodelAsset(chassisDoc, "arrow4_roadwheel",         "arrow4_roadwheel",         dir);
        ExtractInlineSubmodelAsset(chassisDoc, "arrow4_drive_sprocket",    "arrow4_drive_sprocket",    dir);
        ExtractInlineSubmodelAsset(chassisDoc, "arrow4_track_link",        "arrow4_track_link",        dir);
        ExtractInlineSubmodelAsset(chassisDoc, "arrow4_side_laser_turret", "arrow4_side_laser_turret", dir);
        Assets.Assets["arrow4_chassis_hull"] = BuildFilteredRootScene(chassisDoc, dir, r =>
            !r.Target.Equals("#arrow4_roadwheel", StringComparison.OrdinalIgnoreCase) &&
            !r.Target.Equals("#arrow4_drive_sprocket", StringComparison.OrdinalIgnoreCase) &&
            !r.Target.Equals("#arrow4_track_link", StringComparison.OrdinalIgnoreCase) &&
            !r.Target.Equals("#arrow4_side_laser_turret", StringComparison.OrdinalIgnoreCase));

        // 2. Launcher Cradle base from Arrow-IVTank.tdcad (strips all external REF lines)
        string rootPath = Path.Combine(dir, "Arrow-IVTank.tdcad");
        if (File.Exists(rootPath))
        {
            var rootDoc = TdcadParser.Parse(File.ReadAllText(rootPath), rootPath);
            Assets.Assets["arrow4_rack_cradle"] = BuildFilteredRootScene(rootDoc, dir, _ => false);
        }

        // 3. Upper & Lower Modular Launcher Tubes + Independent Front/Rear Armored Blast Doors
        string upperPath = Path.Combine(dir, Arrow4RackBuilder.UpperRackFileName);
        var upperDoc = TdcadParser.Parse(File.ReadAllText(upperPath), upperPath);
        ExtractInlineSubmodelAsset(upperDoc, "arrow4_front_door", "arrow4_upper_fdoor", dir);
        ExtractInlineSubmodelAsset(upperDoc, "arrow4_rear_door",  "arrow4_upper_rdoor", dir);
        Assets.Assets["arrow4_upper_tube"] = BuildFilteredRootScene(upperDoc, dir, r =>
            !r.Target.Equals("#arrow4_front_door", StringComparison.OrdinalIgnoreCase) &&
            !r.Target.Equals("#arrow4_rear_door", StringComparison.OrdinalIgnoreCase) &&
            !r.Target.EndsWith(".tdcad", StringComparison.OrdinalIgnoreCase));

        string lowerPath = Path.Combine(dir, Arrow4RackBuilder.LowerRackFileName);
        var lowerDoc = TdcadParser.Parse(File.ReadAllText(lowerPath), lowerPath);
        ExtractInlineSubmodelAsset(lowerDoc, "arrow4_front_door", "arrow4_lower_fdoor", dir);
        ExtractInlineSubmodelAsset(lowerDoc, "arrow4_rear_door",  "arrow4_lower_rdoor", dir);
        Assets.Assets["arrow4_lower_tube"] = BuildFilteredRootScene(lowerDoc, dir, r =>
            !r.Target.Equals("#arrow4_front_door", StringComparison.OrdinalIgnoreCase) &&
            !r.Target.Equals("#arrow4_rear_door", StringComparison.OrdinalIgnoreCase) &&
            !r.Target.EndsWith(".tdcad", StringComparison.OrdinalIgnoreCase));

        // 4. Stowed Tube-Loaded Arrow IV Missile + Articulated Deployable-Fin Flight Missile!
        string stowedPath = Path.Combine(dir, Arrow4MissileBuilder.StowedFileName);
        var stowedDoc = TdcadParser.Parse(File.ReadAllText(stowedPath), stowedPath);
        var stowedBuilt = SceneBuilder.Build(stowedDoc);
        ResolveTexturesAbsolute(stowedBuilt, dir);
        Assets.Assets["arrow4_missile_stowed"] = stowedBuilt;

        string deployedPath = Path.Combine(dir, Arrow4MissileBuilder.DeployedFileName);
        var deployedDoc = TdcadParser.Parse(File.ReadAllText(deployedPath), deployedPath);
        ExtractInlineSubmodelAsset(deployedDoc, "arrow4_tail_fin",   "arrow4_tail_fin",   dir);
        ExtractInlineSubmodelAsset(deployedDoc, "arrow4_canard_fin", "arrow4_canard_fin", dir);
        Assets.Assets["arrow4_missile_body"] = BuildFilteredRootScene(deployedDoc, dir, r =>
            !r.Target.Equals("#arrow4_tail_fin", StringComparison.OrdinalIgnoreCase) &&
            !r.Target.Equals("#arrow4_canard_fin", StringComparison.OrdinalIgnoreCase));

        // 5. Telescoping Chrome Hydraulic Elevation Ram strut visible when elevating the 8-tube launcher!
        Assets.Assets["arrow4_elev_ram"] = BuildElevationHydraulicRamAsset();
    }

    private static BuiltScene BuildElevationHydraulicRamAsset()
    {
        var doc = new TdcadDocument { Unit = "meters" };
        doc.Materials["ram_housing"] = new MaterialDef { Name = "ram_housing", Color = new Color4(0.24f, 0.26f, 0.28f, 1f), Roughness = 0.42f, Metallic = 0.80f };
        doc.Materials["ram_chrome"]  = new MaterialDef { Name = "ram_chrome",  Color = new Color4(0.84f, 0.88f, 0.92f, 1f), Roughness = 0.14f, Metallic = 0.96f };
        // Pivot at bottom (0,0,0), extends along +Y from 0..1.0 so scaling Y stretches cleanly between turntable & launcher!
        doc.Lines.Add(new DocumentLine { Element = new CylElement { Material = "ram_housing", Position = new Vec3(0, 0.26, 0), Radius = 0.115, Length = 0.52, Segments = 12 } });
        doc.Lines.Add(new DocumentLine { Element = new CylElement { Material = "ram_chrome",  Position = new Vec3(0, 0.68, 0), Radius = 0.072, Length = 0.64, Segments = 12 } });
        return SceneBuilder.Build(doc);
    }

    private void ExtractInlineSubmodelAsset(TdcadDocument sourceDoc, string submodelName, string assetId, string dir)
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
        ResolveTexturesAbsolute(built, dir);
        Assets.Assets[assetId] = built;
    }

    private static BuiltScene BuildFilteredRootScene(TdcadDocument sourceDoc, string dir, Func<RefElement, bool> keepRef)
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
        ResolveTexturesAbsolute(built, dir);
        return built;
    }

    private static void ResolveTexturesAbsolute(BuiltScene scene, string dir)
    {
        foreach (var mat in scene.Materials.Values)
        {
            if (!string.IsNullOrWhiteSpace(mat.TexturePath) && !Path.IsPathRooted(mat.TexturePath))
                mat.TexturePath = Path.GetFullPath(Path.Combine(dir, mat.TexturePath));
        }
    }

    // -------------------------------------------------------------------------
    // KINEMATIC TRANSFORMS (EXPOSED FOR DIRECTOR CAMERA, LAUNCH & VFX ALIGNMENT!)
    // -------------------------------------------------------------------------

    public static Mat4 BuildVehicleGroundMatrix(Arrow4RigPose pose) =>
        Mat4.Translation(pose.Position) * Mat4.RotationY(pose.YawDeg);

    public static Mat4 BuildChassisSprungMatrix(Arrow4RigPose pose) =>
        BuildVehicleGroundMatrix(pose) *
        Mat4.Translation(new Vec3(0.0, 1.60 + pose.SuspensionHeaveY, 0.0)) *
        Mat4.RotationX(pose.SuspensionPitchDeg) *
        Mat4.RotationZ(pose.SuspensionRollDeg) *
        Mat4.Translation(new Vec3(0.0, -1.60, 0.0));

    public static Mat4 BuildChassisLocalToWorld(Arrow4RigPose pose) =>
        BuildChassisSprungMatrix(pose) * Mat4.Translation(ChassisMountInVeh);

    public static Mat4 BuildLauncherPivotWorldMatrix(Arrow4RigPose pose)
    {
        double deltaElev = pose.LauncherElevationDeg - RestLauncherElevDeg;
        return BuildChassisSprungMatrix(pose)
             * Mat4.Translation(TurntablePivotInVeh)
             * Mat4.RotationY(pose.TurntableYawDeg)
             * Mat4.Translation(-TurntablePivotInVeh)
             * Mat4.Translation(ElevationTrunnionInVeh)
             * Mat4.RotationX(-deltaElev)
             * Mat4.Translation(-ElevationTrunnionInVeh);
    }

    public static Mat4 BuildTubeWorldMatrix(Arrow4RigPose pose, int tubeIndex)
    {
        var spec = Tubes[System.Math.Clamp(tubeIndex, 0, 7)];
        return BuildLauncherPivotWorldMatrix(pose)
             * Mat4.Translation(spec.RootPosInTank + RootShift)
             * Mat4.RotationX(-RestLauncherElevDeg);
    }

    /// <summary>
    /// Returns exact world coordinates of the missile seated inside <paramref name="tubeIndex"/>,
    /// its forward launch direction, its front muzzle exit, and its rear backblast exhaust port!
    /// </summary>
    public static (Vec3 MissileCenter, Vec3 ForwardDir, Vec3 FrontMuzzle, Vec3 RearExhaust) GetTubeLaunchGeometry(Arrow4RigPose pose, int tubeIndex)
    {
        Mat4 tubeM = BuildTubeWorldMatrix(pose, tubeIndex);
        Vec3 center = tubeM.TransformPoint(Arrow4RackBuilder.LoadedMissileLocalPos);
        Vec3 fwd    = tubeM.TransformDirection(Vec3.UnitZ).Normalized();
        Vec3 front  = tubeM.TransformPoint(new Vec3(0.0, Arrow4RackBuilder.BoreY, Arrow4RackBuilder.ZFront + 0.15));
        Vec3 rear   = tubeM.TransformPoint(new Vec3(0.0, Arrow4RackBuilder.BoreY, Arrow4RackBuilder.ZRear - 0.15));
        return (center, fwd, front, rear);
    }

    public static (Vec3 LeftHeadlight, Vec3 RightHeadlight, Vec3 LeftTaillight, Vec3 RightTaillight, Vec3 ForwardDir) GetLightWorldPositions(Arrow4RigPose pose)
    {
        Mat4 ch = BuildChassisLocalToWorld(pose);
        Vec3 hlL = ch.TransformPoint(new Vec3(Arrow4ChassisBuilder.Cx + 2.48, -0.34,  0.74));
        Vec3 hlR = ch.TransformPoint(new Vec3(Arrow4ChassisBuilder.Cx - 2.48, -0.34,  0.74));
        Vec3 tlL = ch.TransformPoint(new Vec3(Arrow4ChassisBuilder.Cx + 2.48, -0.30, -8.58));
        Vec3 tlR = ch.TransformPoint(new Vec3(Arrow4ChassisBuilder.Cx - 2.48, -0.30, -8.58));
        Vec3 fwd = ch.TransformDirection(Vec3.UnitZ).Normalized();
        return (hlL, hlR, tlL, tlR, fwd);
    }

    public static (Vec3 LeftTrackRear, Vec3 RightTrackRear, Vec3 LeftTrackFront, Vec3 RightTrackFront) GetTrackGroundPoints(Arrow4RigPose pose)
    {
        Mat4 ch = BuildChassisLocalToWorld(pose);
        double lx = Arrow4ChassisBuilder.Cx + Arrow4ChassisBuilder.TrackOffsetX;
        double rx = Arrow4ChassisBuilder.Cx - Arrow4ChassisBuilder.TrackOffsetX;
        double by = Arrow4ChassisBuilder.TrackBottomY;
        return (
            ch.TransformPoint(new Vec3(lx, by, -7.2)),
            ch.TransformPoint(new Vec3(rx, by, -7.2)),
            ch.TransformPoint(new Vec3(lx, by, -1.2)),
            ch.TransformPoint(new Vec3(rx, by, -1.2))
        );
    }

    // -------------------------------------------------------------------------
    // COMPLETE ARTICULATED VEHICLE EMITTER (CHASSIS + 112 TRACKS + 16 WHEELS + 8 TUBES + LIGHTS!)
    // -------------------------------------------------------------------------

    public void EmitTankToFrame(FilmFrameState frame, Arrow4RigPose pose)
    {
        Mat4 chassisWorld = BuildChassisLocalToWorld(pose);

        // 1. Dynamic Headlight & Taillight emissive material overrides on chassis hull
        var hullOverrides = new Dictionary<string, MaterialGlowOverride>(StringComparer.OrdinalIgnoreCase)
        {
            ["ac_headlamp"] = pose.Headlights01 > 0.02f
                ? new MaterialGlowOverride(pose.Headlights01 * 2.2f, pose.Headlights01 * 3.8f, 1.0f, 0.94f, 0.74f, 0.65f)
                : new MaterialGlowOverride(0.04f, 0f, 0.35f, 0.35f, 0.35f, 0.5f, 0.35f),
            ["ac_taillight"] = pose.Taillights01 > 0.02f
                ? new MaterialGlowOverride(pose.Taillights01 * 2.4f, pose.Taillights01 * 3.2f, 1.0f, 0.14f, 0.08f, 0.75f)
                : new MaterialGlowOverride(0.08f, 0f, 0.35f, 0.08f, 0.08f, 0.5f, 0.45f)
        };
        frame.Meshes.Add(new MeshDrawCall("arrow4_chassis_hull", chassisWorld, hullOverrides));

        // 2. 12 Spinning Roadwheels + 4 Toothed Sprockets + 112 Crawling 3D Track Shoes (56 per side!)
        double wheelSpinDeg    = (pose.TrackScrollMeters / Arrow4ChassisBuilder.RoadwheelRadius) * (180.0 / System.Math.PI);
        double sprocketSpinDeg = (pose.TrackScrollMeters / Arrow4ChassisBuilder.SprocketRadius)  * (180.0 / System.Math.PI);

        foreach (double sideSign in new[] { 1.0, -1.0 })
        {
            double tx = Arrow4ChassisBuilder.Cx + sideSign * Arrow4ChassisBuilder.TrackOffsetX;
            double flipY = sideSign > 0 ? 0.0 : 180.0;

            // 6 Roadwheels per side
            foreach (double wz in Arrow4ChassisBuilder.RoadwheelZs)
            {
                Mat4 wM = chassisWorld
                        * Mat4.Translation(new Vec3(tx, Arrow4ChassisBuilder.RoadwheelY, wz))
                        * Mat4.RotationX(wheelSpinDeg)
                        * Mat4.RotationY(flipY);
                frame.Meshes.Add(new MeshDrawCall("arrow4_roadwheel", wM));
            }

            // Front Drive Sprocket & Rear Idler Sprocket
            foreach (double sz in new[] { Arrow4ChassisBuilder.FrontSprocketZ, Arrow4ChassisBuilder.RearSprocketZ })
            {
                Mat4 sM = chassisWorld
                        * Mat4.Translation(new Vec3(tx, Arrow4ChassisBuilder.SprocketY, sz))
                        * Mat4.RotationX(sprocketSpinDeg)
                        * Mat4.RotationY(flipY);
                frame.Meshes.Add(new MeshDrawCall("arrow4_drive_sprocket", sM));
            }

            // 56 Articulated 3D Steel Track Links crawling continuously around the analytical oval loop!
            int links = Arrow4ChassisBuilder.LinksPerSide;
            double perim = Arrow4ChassisBuilder.TrackLoopPerimeter;
            for (int k = 0; k < links; k++)
            {
                double arcDist = (k / (double)links) * perim + pose.TrackScrollMeters;
                Arrow4ChassisBuilder.EvaluateTrackLoop(arcDist, out double lz, out double ly, out double lPitch);
                Mat4 lM = chassisWorld
                        * Mat4.Translation(new Vec3(tx, ly, lz))
                        * Mat4.RotationX(lPitch);
                frame.Meshes.Add(new MeshDrawCall("arrow4_track_link", lM));
            }
        }

        // 3. Two Independently Rotating Side Small-Laser Turrets!
        Mat4 leftLaserM = chassisWorld
                        * Mat4.Translation(Arrow4ChassisBuilder.SideLaserLeftPivot)
                        * Mat4.RotationY(pose.LeftSideLaserYawDeg);
        Mat4 rightLaserM = chassisWorld
                         * Mat4.Translation(Arrow4ChassisBuilder.SideLaserRightPivot)
                         * Mat4.RotationY(pose.RightSideLaserYawDeg);
        frame.Meshes.Add(new MeshDrawCall("arrow4_side_laser_turret", leftLaserM));
        frame.Meshes.Add(new MeshDrawCall("arrow4_side_laser_turret", rightLaserM));

        // 4. Elevating Artillery Turntable Cradle, Hydraulic Lift Rams & All 8 Modular Launcher Tubes!
        Mat4 launcherPivotWorld = BuildLauncherPivotWorldMatrix(pose);
        if (Assets.Assets.ContainsKey("arrow4_rack_cradle"))
            frame.Meshes.Add(new MeshDrawCall("arrow4_rack_cradle", launcherPivotWorld * Mat4.Translation(RootShift)));

        // Twin gleaming hydraulic elevation rams connecting the turntable base deck up to the tilting launcher!
        if (pose.LauncherElevationDeg > RestLauncherElevDeg + 1.5)
        {
            Mat4 turntableWorld = BuildChassisSprungMatrix(pose)
                                * Mat4.Translation(TurntablePivotInVeh)
                                * Mat4.RotationY(pose.TurntableYawDeg)
                                * Mat4.Translation(-TurntablePivotInVeh);
            foreach (double rx in new[] { -1.15, 1.15 })
            {
                Vec3 pBot = turntableWorld.TransformPoint(new Vec3(rx, 3.15, -0.35));
                Vec3 pTop = launcherPivotWorld.TransformPoint(new Vec3(rx, 3.65, -0.35));
                Vec3 span = pTop - pBot;
                double len = span.Length;
                if (len > 0.25)
                {
                    Vec3 up = span / len;
                    Vec3 side = Vec3.Cross(up, Vec3.UnitZ);
                    if (side.Length < 1e-4) side = Vec3.UnitX;
                    side = side.Normalized();
                    Vec3 fwd = Vec3.Cross(side, up).Normalized();
                    Mat4 ramM = BuildBasisMatrix(pBot, side, up * len, fwd);
                    frame.Meshes.Add(new MeshDrawCall("arrow4_elev_ram", ramM));
                }
            }
        }

        // Emit all 8 tubes, their independently articulated Front & Rear blast doors, and seated missiles!
        for (int i = 0; i < Tubes.Length; i++)
        {
            var spec = Tubes[i];
            Mat4 tubeWorld = BuildTubeWorldMatrix(pose, i);
            string tubeAsset  = spec.IsUpperTier ? "arrow4_upper_tube"  : "arrow4_lower_tube";
            string fDoorAsset = spec.IsUpperTier ? "arrow4_upper_fdoor" : "arrow4_lower_fdoor";
            string rDoorAsset = spec.IsUpperTier ? "arrow4_upper_rdoor" : "arrow4_lower_rdoor";

            frame.Meshes.Add(new MeshDrawCall(tubeAsset, tubeWorld));

            double open01 = System.Math.Clamp(pose.TubeDoorOpen01[i], 0.0, 1.0);
            double hingeY = spec.IsUpperTier ? (Arrow4RackBuilder.YTop - 0.015) : (Arrow4RackBuilder.YBottom + 0.015);
            double fAngle = open01 * (spec.IsUpperTier ? -168.0 :  132.0);
            double rAngle = open01 * (spec.IsUpperTier ?  142.0 : -125.0);

            Mat4 fDoorM = tubeWorld
                        * Mat4.Translation(new Vec3(0.0, hingeY, Arrow4RackBuilder.ZFront + 0.010))
                        * Mat4.RotationX(fAngle);
            Mat4 rDoorM = tubeWorld
                        * Mat4.Translation(new Vec3(0.0, hingeY, Arrow4RackBuilder.ZRear - 0.010))
                        * Mat4.RotationX(rAngle);

            frame.Meshes.Add(new MeshDrawCall(fDoorAsset, fDoorM));
            frame.Meshes.Add(new MeshDrawCall(rDoorAsset, rDoorM));

            if (pose.TubeHasMissile[i])
            {
                Mat4 mslM = tubeWorld * Mat4.Translation(Arrow4RackBuilder.LoadedMissileLocalPos);
                frame.Meshes.Add(new MeshDrawCall("arrow4_missile_stowed", mslM));
            }
        }

        // 5. Headlight Volumetric Cones + Taillight Glow Halos Cutting Through the Low-Light Swamp Fog!
        var (hlL, hlR, tlL, tlR, fwdDir) = GetLightWorldPositions(pose);
        Vec3 beamDir = (fwdDir + new Vec3(0, -0.095, 0)).Normalized();

        if (pose.Headlights01 > 0.03f)
        {
            float hl = pose.Headlights01;
            foreach (Vec3 lampPos in new[] { hlL, hlR })
            {
                // Outer wide golden mist cone cutting 24 m through the swamp fog!
                frame.Beams.Add(new VfxBeam(
                    lampPos, lampPos + beamDir * 24.0,
                    RadiusStart: 0.20f, RadiusEnd: 3.15f,
                    R: 1.00f, G: 0.90f, B: 0.62f,
                    Alpha: 0.24f * hl, CoreWhite: 0.35f));
                // Inner crisp bright beam core
                frame.Beams.Add(new VfxBeam(
                    lampPos, lampPos + beamDir * 14.0,
                    RadiusStart: 0.12f, RadiusEnd: 1.15f,
                    R: 1.00f, G: 0.96f, B: 0.80f,
                    Alpha: 0.36f * hl, CoreWhite: 0.72f));
                // Intense glowing headlamp lens flare
                frame.Particles.Add(new VfxParticle(
                    lampPos + fwdDir * 0.08, Vec3.Zero,
                    Size: 0.78f * hl, StretchFactor: 0f,
                    R: 1.00f, G: 0.95f, B: 0.76f, Alpha: 0.90f * hl, CoreWhite: 0.92f));
            }
        }

        if (pose.Taillights01 > 0.03f)
        {
            float tl = pose.Taillights01;
            foreach (Vec3 tailPos in new[] { tlL, tlR })
            {
                // Crimson taillight mist cones illuminating the swirling displaced wake behind the tank!
                frame.Beams.Add(new VfxBeam(
                    tailPos, tailPos - fwdDir * 7.5 + new Vec3(0, -0.6, 0),
                    RadiusStart: 0.16f, RadiusEnd: 1.45f,
                    R: 1.00f, G: 0.14f, B: 0.08f,
                    Alpha: 0.20f * tl, CoreWhite: 0.18f));
                frame.Particles.Add(new VfxParticle(
                    tailPos - fwdDir * 0.08, Vec3.Zero,
                    Size: 0.72f * tl, StretchFactor: 0f,
                    R: 1.00f, G: 0.16f, B: 0.08f, Alpha: 0.88f * tl, CoreWhite: 0.65f));
            }
        }
    }

    // -------------------------------------------------------------------------
    // ARTICULATED IN-FLIGHT ARROW IV MISSILE EMITTER (CONTINUOUS FIN DEPLOYMENT!)
    // -------------------------------------------------------------------------

    /// <summary>
    /// Emits the launched Arrow IV missile with dynamically unfolding X-cruciform base stabilizer fins
    /// (<c>-88 -> 0 deg</c>) and forward guidance canards (<c>+86 -> 0 deg</c>), glowing solid-rocket throat,
    /// and supersonic exhaust flame plume!
    /// </summary>
    public (Vec3 NoseWorld, Vec3 NozzleWorld) EmitFlightMissileToFrame(FilmFrameState frame, Arrow4FlightMissileState msl)
    {
        Vec3 fwd = msl.Forward.Normalized();
        Vec3 worldUp = System.Math.Abs(fwd.Y) > 0.96 ? Vec3.UnitX : Vec3.UnitY;
        Vec3 right = Vec3.Cross(worldUp, fwd).Normalized();
        Vec3 up = Vec3.Cross(fwd, right).Normalized();

        Mat4 mslWorld = BuildBasisMatrix(msl.Position, right, up, fwd) * Mat4.RotationZ(msl.RollDeg);

        var bodyOverrides = new Dictionary<string, MaterialGlowOverride>(StringComparer.OrdinalIgnoreCase)
        {
            ["a4_nozzle_glow"] = new MaterialGlowOverride(
                1.0f + msl.BurnThrottle01 * 2.5f,
                msl.BurnThrottle01 * 2.4f,
                1.0f, 0.78f, 0.36f, 0.45f),
            ["a4_seeker_cyan"] = new MaterialGlowOverride(1.6f, 1.2f, 0.2f, 0.96f, 1.0f, 0.5f)
        };
        frame.Meshes.Add(new MeshDrawCall("arrow4_missile_body", mslWorld, bodyOverrides));

        double deploy = System.Math.Clamp(msl.FinDeploy01, 0.0, 1.0);
        double tailFoldDeg   = -88.0 * (1.0 - deploy);
        double canardFoldDeg =  86.0 * (1.0 - deploy);

        foreach (double angDeg in Arrow4MissileBuilder.CruciformAnglesDeg)
        {
            double rad = angDeg * System.Math.PI / 180.0;
            double hx = System.Math.Cos(rad) * Arrow4MissileBuilder.FinHingeRadius;
            double hy = System.Math.Sin(rad) * Arrow4MissileBuilder.FinHingeRadius;

            Mat4 tailM = mslWorld
                       * Mat4.Translation(new Vec3(hx, hy, Arrow4MissileBuilder.TailFinHingeZ))
                       * Mat4.FromEulerDeg(new Vec3(0.0, tailFoldDeg, angDeg));
            frame.Meshes.Add(new MeshDrawCall("arrow4_tail_fin", tailM));

            Mat4 canardM = mslWorld
                         * Mat4.Translation(new Vec3(hx, hy, Arrow4MissileBuilder.CanardFinHingeZ))
                         * Mat4.FromEulerDeg(new Vec3(0.0, canardFoldDeg, angDeg));
            frame.Meshes.Add(new MeshDrawCall("arrow4_canard_fin", canardM));
        }

        Vec3 noseWorld   = mslWorld.TransformPoint(new Vec3(0.0, 0.0, Arrow4MissileBuilder.NoseTipZ));
        Vec3 nozzleWorld = mslWorld.TransformPoint(new Vec3(0.0, 0.0, Arrow4MissileBuilder.NozzleExitZ));

        // Blazing solid-propellant rocket motor exhaust flame cone!
        if (msl.BurnThrottle01 > 0.05f)
        {
            float th = msl.BurnThrottle01;
            double flameLen = 5.4 + th * 4.2;
            frame.Beams.Add(new VfxBeam(
                nozzleWorld, nozzleWorld - fwd * flameLen,
                RadiusStart: 0.34f, RadiusEnd: 0.08f,
                R: 1.00f, G: 0.72f, B: 0.24f, Alpha: 0.94f, CoreWhite: 0.90f));
            frame.Beams.Add(new VfxBeam(
                nozzleWorld, nozzleWorld - fwd * (flameLen * 0.55),
                RadiusStart: 0.22f, RadiusEnd: 0.05f,
                R: 1.00f, G: 0.96f, B: 0.82f, Alpha: 0.98f, CoreWhite: 0.98f));
            frame.Particles.Add(new VfxParticle(
                nozzleWorld - fwd * 0.25, -fwd * 18.0,
                Size: 1.15f * th, StretchFactor: 0.12f,
                R: 1.00f, G: 0.82f, B: 0.36f, Alpha: 0.95f, CoreWhite: 0.92f));
        }

        return (noseWorld, nozzleWorld);
    }

    private static Mat4 BuildBasisMatrix(Vec3 origin, Vec3 xAxis, Vec3 yAxis, Vec3 zAxis) => new(
        xAxis.X, yAxis.X, zAxis.X, origin.X,
        xAxis.Y, yAxis.Y, zAxis.Y, origin.Y,
        xAxis.Z, yAxis.Z, zAxis.Z, origin.Z,
        0, 0, 0, 1);
}
