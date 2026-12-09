using Tdcad.Core.Document;
using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;
using Tdcad.Core.Scene;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Per-frame mechanical articulation &amp; combat state of the modernized 6x6 MWDA Partisan AA Vehicle.
/// </summary>
public sealed class PartisanRigPose
{
    /// <summary>World ground contact center position (Y = 0 sits all 6 tires dead-flush on street asphalt).</summary>
    public Vec3 Position { get; set; }

    /// <summary>Vehicle heading yaw in degrees (0 = +Z North, +90 = +X East, -90 = -X West).</summary>
    public double YawDeg { get; set; }

    /// <summary>Sprung hull pitch in degrees (+ = nose-dive under heavy braking, - = squat back under hard throttle).</summary>
    public double SuspensionPitchDeg { get; set; }

    /// <summary>Sprung hull body roll in degrees (leans outward during sharp urban turns).</summary>
    public double SuspensionRollDeg { get; set; }

    /// <summary>Sprung hull vertical heave/bounce in meters.</summary>
    public double SuspensionHeaveY { get; set; }

    /// <summary>Front axle steering angle in degrees (+ = steer left toward +X, - = steer right toward -X).</summary>
    public double FrontSteerDeg { get; set; }

    /// <summary>Cumulative forward wheel rotation angle in degrees for all 6 chevron-lugged wheels.</summary>
    public double WheelSpinDeg { get; set; }

    /// <summary>Turret azimuth yaw in degrees relative to chassis heading.</summary>
    public double TurretYawDeg { get; set; }

    /// <summary>Independent radar pedestal azimuth yaw in degrees relative to the turret.</summary>
    public double RadarYawDeg { get; set; }

    /// <summary>Radar dish elevation tilt in degrees (negative = tilted upward toward sky targets, e.g. -42 deg).</summary>
    public double RadarTiltDeg { get; set; } = -12.0;

    /// <summary>Quad-autocannon pod elevation angle in degrees (positive = barrels pitched UP toward sky targets).</summary>
    public double GunElevationDeg { get; set; } = 3.0;

    /// <summary>Continuous rotary spin angle of the quad-autocannon 4-barrel clusters in degrees.</summary>
    public double LeftBarrelSpinDeg { get; set; }
    public double RightBarrelSpinDeg { get; set; }

    /// <summary>Headlight intensity (0 = dark stealth in alley, 1 = full bright quad-LED + volumetric cones).</summary>
    public float Headlights01 { get; set; }

    /// <summary>Braking intensity (0..1, flares red tail/brake lights).</summary>
    public float Braking01 { get; set; }

    /// <summary>Radar active lock-on glow pulse (0..1).</summary>
    public float RadarLockPulse01 { get; set; }

    /// <summary>True on frames where the 12-o'clock top barrel of the Left or Right quad-autocannon fires.</summary>
    public bool LeftMuzzleFlash { get; set; }
    public bool RightMuzzleFlash { get; set; }
}

/// <summary>
/// Articulated GPU asset loader &amp; emitter for the modernized 6x6 MWDA <b>Partisan AA Vehicle</b>.
/// Splits the modernized `.tdcad` files into independently animatable rigid sub-assemblies:
/// <list type="bullet">
///   <item>Sprung armored 6x6 chassis body (with controllable quad-LED headlights &amp; brake taillights)</item>
///   <item>6 independent <c>#partisan_wheel</c> assemblies (rolling + front-axle steering planted on street plane)</item>
///   <item>Rotating AA turret hull</item>
///   <item>Independent 2-axis radar pedestal (<c>#partisan_radar_pedestal</c>) &amp; concave tilting dish (<c>#partisan_radar_dish</c>)</item>
///   <item>Elevating Left &amp; Right quad-autocannon pods + independently spinning <c>#partisan_quad_barrels</c></item>
/// </list>
/// </summary>
public sealed class PartisanVehicleRig
{
    public const double WheelRadiusMeters = PartisanChassisBuilder.TireOuterRadius; // 1.0875 m

    // Ground-centered vehicle local shift from Partisan.tdcad root space:
    //   Tire bottom in Partisan.tdcad = +0.60 + (-1.3875 - 1.0875) = -1.875 m -> lift by +1.875 m so Y = 0 is street asphalt!
    //   Wheelbase center in Partisan.tdcad = -3.40 m -> shift by +3.40 m so vehicle turns cleanly around Z = 0!
    private static readonly Vec3 RootShift = new(0.0, 1.875, 3.40);

    private static readonly Vec3 ChassisMountInVeh = new Vec3(0.375, 0.60, 0.0) + RootShift;
    private static readonly Vec3 TurretPivotInVeh  = new Vec3(0.0, 1.20, -4.3125) + PartisanTurretBuilder.TurretYawPivotLocal + RootShift;
    private static readonly Vec3 LeftTrunnionInTurret  = new( 1.875, 0.7438, -0.4304);
    private static readonly Vec3 RightTrunnionInTurret = new(-1.875, 0.7438, -0.4304);
    private static readonly Vec3 DishOffsetOnPedestal  = PartisanTurretBuilder.RadarTiltPivotLocal - PartisanTurretBuilder.RadarYawPivotLocal;

    // 6 wheel hub positions in ground-centered vehicle space (Y = WheelRadiusMeters = 1.0875 m!)
    public static readonly (string Tag, Vec3 HubInVeh, bool IsFront, bool IsRight)[] WheelStations =
    [
        ("FL", new Vec3( PartisanChassisBuilder.WheelOffsetX, WheelRadiusMeters, 3.40 + PartisanChassisBuilder.FrontAxleZ), true,  false),
        ("FR", new Vec3(-PartisanChassisBuilder.WheelOffsetX, WheelRadiusMeters, 3.40 + PartisanChassisBuilder.FrontAxleZ), true,  true),
        ("ML", new Vec3( PartisanChassisBuilder.WheelOffsetX, WheelRadiusMeters, 3.40 + PartisanChassisBuilder.MidAxleZ),   false, false),
        ("MR", new Vec3(-PartisanChassisBuilder.WheelOffsetX, WheelRadiusMeters, 3.40 + PartisanChassisBuilder.MidAxleZ),   false, true),
        ("RL", new Vec3( PartisanChassisBuilder.WheelOffsetX, WheelRadiusMeters, 3.40 + PartisanChassisBuilder.RearAxleZ),  false, false),
        ("RR", new Vec3(-PartisanChassisBuilder.WheelOffsetX, WheelRadiusMeters, 3.40 + PartisanChassisBuilder.RearAxleZ),  false, true)
    ];

    public FilmAssetLibrary Assets { get; }

    public PartisanVehicleRig(string partisanModelDir, FilmAssetLibrary? existingLibrary = null)
    {
        Assets = existingLibrary ?? new FilmAssetLibrary(partisanModelDir);
        EnsureModelsExist(partisanModelDir);
        LoadRigAssets(partisanModelDir);
    }

    private static void EnsureModelsExist(string dir)
    {
        if (!File.Exists(Path.Combine(dir, PartisanGunBuilder.LeftGunFileName)))
            PartisanGunBuilder.BuildStandaloneGunPods(dir, updateRootPartisan: false);
        if (!File.Exists(Path.Combine(dir, PartisanTurretBuilder.TurretFileName)))
            PartisanTurretBuilder.BuildStandaloneTurret(dir, updateRootPartisan: false);
        if (!File.Exists(Path.Combine(dir, PartisanChassisBuilder.ChassisFileName)))
            PartisanChassisBuilder.BuildStandaloneChassis(dir, updateRootPartisan: false);
    }

    private void LoadRigAssets(string dir)
    {
        if (Assets.Assets.ContainsKey("partisan_chassis_body"))
            return;

        // 1. Chassis split into sprung body + standalone #partisan_wheel
        string chassisPath = Path.Combine(dir, PartisanChassisBuilder.ChassisFileName);
        var chassisDoc = TdcadParser.Parse(File.ReadAllText(chassisPath), chassisPath);
        ExtractInlineSubmodelAsset(chassisDoc, "partisan_wheel", "partisan_wheel", dir);
        Assets.Assets["partisan_chassis_body"] = BuildFilteredRootScene(chassisDoc, dir, r =>
            !r.Target.Equals("#partisan_wheel", StringComparison.OrdinalIgnoreCase));

        // 2. Turret split into turret body + #partisan_radar_pedestal + #partisan_radar_dish
        string turretPath = Path.Combine(dir, PartisanTurretBuilder.TurretFileName);
        var turretDoc = TdcadParser.Parse(File.ReadAllText(turretPath), turretPath);
        ExtractInlineSubmodelAsset(turretDoc, "partisan_radar_pedestal", "partisan_radar_pedestal", dir);
        ExtractInlineSubmodelAsset(turretDoc, "partisan_radar_dish", "partisan_radar_dish", dir);
        Assets.Assets["partisan_turret_body"] = BuildFilteredRootScene(turretDoc, dir, r =>
            !r.Target.Equals("#partisan_radar_pedestal", StringComparison.OrdinalIgnoreCase) &&
            !r.Target.Equals("#partisan_radar_dish", StringComparison.OrdinalIgnoreCase));

        // 3. Left & Right Quad-Autocannon pods split into breech housing + #partisan_quad_barrels
        string lGunPath = Path.Combine(dir, PartisanGunBuilder.LeftGunFileName);
        var lGunDoc = TdcadParser.Parse(File.ReadAllText(lGunPath), lGunPath);
        ExtractInlineSubmodelAsset(lGunDoc, "partisan_quad_barrels", "partisan_quad_barrels", dir);
        Assets.Assets["partisan_lgun_body"] = BuildFilteredRootScene(lGunDoc, dir, r =>
            !r.Target.Equals("#partisan_quad_barrels", StringComparison.OrdinalIgnoreCase));

        string rGunPath = Path.Combine(dir, PartisanGunBuilder.RightGunFileName);
        var rGunDoc = TdcadParser.Parse(File.ReadAllText(rGunPath), rGunPath);
        Assets.Assets["partisan_rgun_body"] = BuildFilteredRootScene(rGunDoc, dir, r =>
            !r.Target.Equals("#partisan_quad_barrels", StringComparison.OrdinalIgnoreCase));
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
    // KINEMATIC HELPERS (EXPOSED SO DIRECTOR CAN AIM CAMERA, TRACERS & DEBRIS!)
    // -------------------------------------------------------------------------
    public static Mat4 BuildVehicleGroundMatrix(PartisanRigPose pose) =>
        Mat4.Translation(pose.Position) * Mat4.RotationY(pose.YawDeg);

    public static Mat4 BuildChassisSprungMatrix(PartisanRigPose pose) =>
        BuildVehicleGroundMatrix(pose) *
        Mat4.Translation(new Vec3(0.0, 1.35 + pose.SuspensionHeaveY, 0.0)) *
        Mat4.RotationX(pose.SuspensionPitchDeg) *
        Mat4.RotationZ(pose.SuspensionRollDeg) *
        Mat4.Translation(new Vec3(0.0, -1.35, 0.0));

    public static Mat4 BuildTurretWorldMatrix(PartisanRigPose pose) =>
        BuildChassisSprungMatrix(pose) *
        Mat4.Translation(TurretPivotInVeh) *
        Mat4.RotationY(pose.TurretYawDeg) *
        Mat4.Translation(-PartisanTurretBuilder.TurretYawPivotLocal);

    public static Mat4 BuildRadarDishWorldMatrix(PartisanRigPose pose)
    {
        Mat4 turretWorld = BuildTurretWorldMatrix(pose);
        Mat4 pedWorld = turretWorld *
                        Mat4.Translation(PartisanTurretBuilder.RadarYawPivotLocal) *
                        Mat4.RotationY(pose.RadarYawDeg);
        return pedWorld *
               Mat4.Translation(DishOffsetOnPedestal) *
               Mat4.RotationX(pose.RadarTiltDeg);
    }

    public static Mat4 BuildGunPodWorldMatrix(PartisanRigPose pose, bool isLeft)
    {
        Mat4 turretWorld = BuildTurretWorldMatrix(pose);
        Vec3 trunnion = isLeft ? LeftTrunnionInTurret : RightTrunnionInTurret;
        return turretWorld *
               Mat4.Translation(trunnion) *
               Mat4.RotationX(-pose.GunElevationDeg) *
               Mat4.Translation(-PartisanGunBuilder.TrunnionPivotLocal);
    }

    public static (Vec3 Position, Vec3 Direction) GetTopMuzzleWorld(PartisanRigPose pose, bool isLeft)
    {
        Mat4 gunWorld = BuildGunPodWorldMatrix(pose, isLeft);
        Vec3 p = gunWorld.TransformPoint(PartisanGunBuilder.TopMuzzleFireLocal);
        Vec3 d = gunWorld.TransformDirection(Vec3.UnitZ).Normalized();
        return (p, d);
    }

    public static Vec3 GetShellEjectionWorld(PartisanRigPose pose, bool isLeft)
    {
        Mat4 gunWorld = BuildGunPodWorldMatrix(pose, isLeft);
        double outSign = isLeft ? 1.0 : -1.0;
        Vec3 local = new(PartisanGunBuilder.PodCenterX - outSign * 0.28, PartisanGunBuilder.PodCenterY - 0.66, -1.35);
        return gunWorld.TransformPoint(local);
    }

    public static Vec3 GetWheelContactWorld(PartisanRigPose pose, int stationIndex)
    {
        var st = WheelStations[stationIndex];
        Mat4 ground = BuildVehicleGroundMatrix(pose);
        return ground.TransformPoint(new Vec3(st.HubInVeh.X, 0.04, st.HubInVeh.Z));
    }

    /// <summary>
    /// Emits all articulated Partisan rigid meshes (sprung chassis, 6 steering/rolling wheels,
    /// yawing turret, 2-axis radar pedestal + concave dish, elevating twin quad-autocannon pods &amp;
    /// spinning 4-barrel clusters) plus headlight beams, point lights, and top-barrel muzzle flashes!
    /// </summary>
    public void EmitIntoFrame(FilmFrameState frame, PartisanRigPose pose, Random rng)
    {
        Mat4 vehGround     = BuildVehicleGroundMatrix(pose);
        Mat4 chassisSprung = BuildChassisSprungMatrix(pose);
        Mat4 chassisWorld  = chassisSprung * Mat4.Translation(ChassisMountInVeh);

        // Dynamic Headlight & Brake Taillight Emissive Overrides!
        float hl = System.Math.Clamp(pose.Headlights01, 0f, 1.5f);
        float br = System.Math.Clamp(pose.Braking01, 0f, 1.2f);
        var chassisOverrides = new Dictionary<string, MaterialGlowOverride>(StringComparer.OrdinalIgnoreCase)
        {
            ["pc_headlamp_led"] = hl > 0.02f
                ? new MaterialGlowOverride(0.4f + hl * 3.8f, hl * 2.4f, 1.0f, 0.94f, 0.78f, 0.35f, 1.0f)
                : new MaterialGlowOverride(0.0f, 0.0f, 0.25f, 0.28f, 0.32f, 0.6f, 0.28f),
            ["pc_taillight_red"] = new MaterialGlowOverride(
                0.35f + hl * 0.65f + br * 3.4f,
                br * 1.8f, 1.0f, 0.14f, 0.10f, 0.2f, 1.0f),
            ["pc_marker_amber"] = hl > 0.02f
                ? new MaterialGlowOverride(0.5f + hl * 1.6f, hl * 0.4f, 1.0f, 0.68f, 0.16f, 0.2f, 1.0f)
                : new MaterialGlowOverride(0.08f, 0.0f, 0.4f, 0.3f, 0.15f, 0.4f, 0.5f)
        };

        // 1. Sprung 6x6 Armored Chassis Body
        frame.Meshes.Add(new MeshDrawCall("partisan_chassis_body", chassisWorld, chassisOverrides));

        // 2. All 6 Independent Articulated Chevron-Lugged Wheels (planted on street plane!)
        foreach (var st in WheelStations)
        {
            double steer = st.IsFront ? pose.FrontSteerDeg : 0.0;
            Mat4 wheelWorld = vehGround *
                              Mat4.Translation(st.HubInVeh) *
                              Mat4.RotationY(steer) *
                              Mat4.RotationX(pose.WheelSpinDeg) *
                              Mat4.RotationY(st.IsRight ? 180.0 : 0.0);
            frame.Meshes.Add(new MeshDrawCall("partisan_wheel", wheelWorld));
        }

        // 3. Rotating AA Turret Hull
        Mat4 turretWorld = BuildTurretWorldMatrix(pose);
        var radarOverrides = pose.RadarLockPulse01 > 0.01f
            ? new Dictionary<string, MaterialGlowOverride>(StringComparer.OrdinalIgnoreCase)
            {
                ["pt_sensor_cyan"] = new(1.2f + pose.RadarLockPulse01 * 4.5f, pose.RadarLockPulse01 * 2.2f, 0.15f, 0.96f, 1.0f, 0.5f)
            }
            : null;
        frame.Meshes.Add(new MeshDrawCall("partisan_turret_body", turretWorld, radarOverrides));

        // 4. Independent 2-Axis Radar Pedestal (Yaw) + Concave Hexagonal Dish (Tilt)
        Mat4 pedWorld = turretWorld *
                        Mat4.Translation(PartisanTurretBuilder.RadarYawPivotLocal) *
                        Mat4.RotationY(pose.RadarYawDeg);
        Mat4 dishWorld = pedWorld *
                         Mat4.Translation(DishOffsetOnPedestal) *
                         Mat4.RotationX(pose.RadarTiltDeg);
        frame.Meshes.Add(new MeshDrawCall("partisan_radar_pedestal", pedWorld));
        frame.Meshes.Add(new MeshDrawCall("partisan_radar_dish", dishWorld, radarOverrides));

        // 5. Elevating Twin Quad-Autocannon Pods + Independently Spinning 4-Barrel Clusters!
        foreach (bool isLeft in new[] { true, false })
        {
            Mat4 gunWorld = BuildGunPodWorldMatrix(pose, isLeft);
            frame.Meshes.Add(new MeshDrawCall(isLeft ? "partisan_lgun_body" : "partisan_rgun_body", gunWorld));

            double spinDeg = isLeft ? pose.LeftBarrelSpinDeg : pose.RightBarrelSpinDeg;
            Mat4 barrelsWorld = gunWorld *
                                Mat4.Translation(PartisanGunBuilder.BarrelSpinAxisLocal) *
                                Mat4.RotationZ(spinDeg);
            frame.Meshes.Add(new MeshDrawCall("partisan_quad_barrels", barrelsWorld));
        }

        // 6. Volumetric Headlight Light Cones & Dynamic Street Illumination Lights!
        if (hl > 0.05f)
        {
            Vec3 fwdDir = chassisWorld.TransformDirection(new Vec3(0.0, -0.095, 1.0)).Normalized();
            foreach (double sx in new[] { -0.88, 0.88 })
            {
                Vec3 lampOrigin = chassisWorld.TransformPoint(new Vec3(PartisanChassisBuilder.Cx + sx, -0.68, 1.32));
                Vec3 beamEnd = lampOrigin + fwdDir * (14.0 + hl * 7.0);

                // Outer soft volumetric dust-beam cone + bright inner core flare
                frame.Beams.Add(new VfxBeam(
                    lampOrigin, beamEnd,
                    RadiusStart: 0.22f, RadiusEnd: 2.35f,
                    R: 1.00f, G: 0.92f, B: 0.72f,
                    Alpha: 0.11f * hl, CoreWhite: 0.30f));
                frame.Beams.Add(new VfxBeam(
                    lampOrigin, lampOrigin + fwdDir * 5.6,
                    RadiusStart: 0.16f, RadiusEnd: 0.85f,
                    R: 1.00f, G: 0.96f, B: 0.82f,
                    Alpha: 0.18f * hl, CoreWhite: 0.60f));
                // Crisp lens bloom glint right on the headlamp cluster
                frame.Particles.Add(new VfxParticle(
                    lampOrigin + fwdDir * 0.15, Vec3.Zero,
                    Size: 0.62f * hl, StretchFactor: 0f,
                    R: 1.00f, G: 0.95f, B: 0.80f,
                    Alpha: 0.62f * hl, CoreWhite: 0.85f));
            }

            // Dynamic headlight illumination point light projected ahead of the vehicle onto alley walls & asphalt!
            Vec3 lightPos = chassisWorld.TransformPoint(new Vec3(PartisanChassisBuilder.Cx, -0.35, 6.2));
            frame.DynamicLights.Add(new VfxPointLight(
                lightPos, R: 1.00f, G: 0.92f, B: 0.74f,
                Intensity: 18.0f * hl, Range: 26.0f));
        }

        // 7. 12-o'Clock Top-Barrel Quad-Autocannon Muzzle Flashes, Shock Rings & Muzzle Light!
        foreach (bool isLeft in new[] { true, false })
        {
            bool flash = isLeft ? pose.LeftMuzzleFlash : pose.RightMuzzleFlash;
            if (!flash) continue;

            var (muzzlePos, dir) = GetTopMuzzleWorld(pose, isLeft);
            // Blazing star-like muzzle blast jet along firing axis
            frame.Beams.Add(new VfxBeam(
                muzzlePos, muzzlePos + dir * (2.6 + rng.NextDouble() * 1.1),
                RadiusStart: 0.32f, RadiusEnd: 0.04f,
                R: 1.00f, G: 0.72f, B: 0.24f,
                Alpha: 0.95f, CoreWhite: 0.95f));
            // Incandescent fireball core + radial muzzle brake flash ring
            frame.Particles.Add(new VfxParticle(
                muzzlePos + dir * 0.35, dir * 18.0,
                Size: 1.45f + (float)rng.NextDouble() * 0.35f, StretchFactor: 0.35f,
                R: 1.00f, G: 0.78f, B: 0.28f,
                Alpha: 0.96f, CoreWhite: 0.92f));
            frame.ShockRings.Add(new VfxShockRing(
                muzzlePos + dir * 0.28, dir,
                Radius: 0.62f, Thickness: 0.16f,
                R: 1.00f, G: 0.64f, B: 0.22f, Alpha: 0.78f));
            // Cordite propellant smoke puff at muzzle
            frame.Particles.Add(new VfxParticle(
                muzzlePos + dir * 0.9, dir * 4.0 + new Vec3(0, 1.2, 0),
                Size: 1.1f, StretchFactor: 0f,
                R: 0.56f, G: 0.54f, B: 0.52f,
                Alpha: 0.42f, CoreWhite: 0f, IsAlphaBlended: true));

            frame.DynamicLights.Add(new VfxPointLight(
                muzzlePos + dir * 0.5, R: 1.00f, G: 0.68f, B: 0.24f,
                Intensity: 24.0f, Range: 18.0f));
        }
    }
}
