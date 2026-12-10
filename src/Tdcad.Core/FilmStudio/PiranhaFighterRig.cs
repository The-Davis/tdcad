using Tdcad.Core.Document;
using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;
using Tdcad.Core.Scene;

namespace Tdcad.Core.FilmStudio;

public enum EngineExhaustMode
{
    AtmosphereHeatShimmer,
    AtmosphereAfterburner,
    SpaceParticles
}

/// <summary>
/// Per-frame articulation &amp; combat state of the F-16 Piranha Superiority Fighter.
/// </summary>
public sealed class PiranhaRigPose
{
    public Vec3 Position { get; set; }
    public Vec3 Velocity { get; set; }
    public double YawDeg { get; set; }
    public double PitchDeg { get; set; }
    public double RollDeg { get; set; }

    /// <summary>Canopy hinge open fraction: 0 = sealed closed (0 deg), 1 = open (-42 deg).</summary>
    public double CanopyOpen01 { get; set; }

    /// <summary>Wing fold fraction: 0 = landed parasol (+2 deg), 1 = attack folded down (-30 deg).</summary>
    public double WingAttackFold01 { get; set; }

    /// <summary>Landing gear extension fraction: 1 = extended on tarmac, 0 = fully retracted inside bays.</summary>
    public double GearDeploy01 { get; set; }

    /// <summary>Wheel-well clamshell door open fraction: 1 = open, 0 = flush sealed.</summary>
    public double GearDoorsOpen01 { get; set; }

    public EngineExhaustMode ExhaustMode { get; set; } = EngineExhaustMode.AtmosphereHeatShimmer;
    public float Throttle01 { get; set; } = 0.35f;
    public float Afterburner01 { get; set; } = 0.0f;

    public bool Gau20Firing { get; set; }
    public bool[] MissileStillMounted { get; } = [true, true, true, true];
}

/// <summary>
/// Articulated GPU asset loader &amp; emitter for the modernized Avenger-faction F-16 Piranha Superiority Fighter.
/// Splits the modernized `.tdcad` files into independently animatable rigid sub-assemblies (fuselage,
/// transparent articulated bubble canopy, left/right forward-swept wings, clamshell bay doors,
/// retractable nose &amp; wing main gear, pilot, and 4 detachable Hound air-to-air missiles).
/// </summary>
public sealed class PiranhaFighterRig
{
    public const string AssetBodyFwd = "piranha_body_fwd";
    public const string AssetBodyAft = "piranha_body_aft";

    public const string PartBodyFwd  = "body_fwd";
    public const string PartBodyAft  = "body_aft";
    public const string PartCanopy   = "canopy";
    public const string PartWingLeft = "wing_L";
    public const string PartWingRight= "wing_R";
    public const string PartPilot    = "pilot";

    public const double GearGroundClearanceY = 2.253; // Fuselage origin Y above runway tarmac (Y = 0) when gear is extended!

    private static readonly Vec3 LeftWingRoot  = new( 1.1852, 0.8387, -6.7500); // Body-local (X_world 1.5602 - 0.375)
    private static readonly Vec3 RightWingRoot = new(-1.1852, 0.8387, -6.7500);
    private static readonly Vec3 PilotLocal    = new( 0.0,   -0.6400, -1.8500);

    private static readonly Vec3 NoseDoorHingeL = new( 0.39, -0.80, 0.08);
    private static readonly Vec3 NoseDoorHingeR = new(-0.39, -0.80, 0.08);

    // Exact wing-local wheel-well door hinge centers matching PiranhaWingBuilder
    private Vec3 _wingDoorFwdHingeL, _wingDoorAftHingeL;
    private Vec3 _wingDoorFwdHingeR, _wingDoorAftHingeR;

    public FilmAssetLibrary Assets { get; }

    public PiranhaFighterRig(string piranhaModelDir, FilmAssetLibrary? existingLibrary = null)
    {
        Assets = existingLibrary ?? new FilmAssetLibrary(piranhaModelDir);
        EnsureModelsExist(piranhaModelDir);
        LoadRigAssets(piranhaModelDir);
    }

    private static void EnsureModelsExist(string dir)
    {
        if (!File.Exists(Path.Combine(dir, PiranhaHoundBuilder.HoundSubmodelFileName)))
            PiranhaHoundBuilder.BuildStandaloneHound(dir);
        if (!File.Exists(Path.Combine(dir, PiranhaWingBuilder.LeftWingRetractedFileName)))
            PiranhaWingBuilder.BuildStandaloneWingsAndGear(dir);
        if (!File.Exists(Path.Combine(dir, PiranhaBodyBuilder.BodyFlightFileName)))
            PiranhaBodyBuilder.BuildStandaloneBodyAndNoseGear(dir);
    }

    private void LoadRigAssets(string dir)
    {
        if (!Assets.Assets.ContainsKey("piranha_body_shell"))
        {
            // 1. Modernized Fuselage split into shell + canopy + nose bay doors
            string bodyPath = Path.Combine(dir, PiranhaBodyBuilder.BodyFlightFileName);
            var bodyDoc = TdcadParser.Parse(File.ReadAllText(bodyPath), bodyPath);
            ExtractInlineSubmodelAsset(bodyDoc, "piranha_canopy", "piranha_canopy");
            ExtractInlineSubmodelAsset(bodyDoc, "nose_gear_door_L", "piranha_nose_door_L");
            ExtractInlineSubmodelAsset(bodyDoc, "nose_gear_door_R", "piranha_nose_door_R");
            Assets.Assets["piranha_body_shell"] = BuildFilteredRootScene(bodyDoc, r =>
                !r.Target.Equals("#piranha_canopy", StringComparison.OrdinalIgnoreCase) &&
                !r.Target.Equals("#nose_gear_door_L", StringComparison.OrdinalIgnoreCase) &&
                !r.Target.Equals("#nose_gear_door_R", StringComparison.OrdinalIgnoreCase) &&
                !r.Target.Contains("NoseGear", StringComparison.OrdinalIgnoreCase));

            // 2. Modernized Left & Right Wings split into wing shell + forward/aft bay doors
            string wingLPath = Path.Combine(dir, PiranhaWingBuilder.LeftWingRetractedFileName);
            var wingLDoc = TdcadParser.Parse(File.ReadAllText(wingLPath), wingLPath);
            ExtractInlineSubmodelAsset(wingLDoc, "wing_gear_door_fwd", "piranha_wing_door_fwd_L");
            ExtractInlineSubmodelAsset(wingLDoc, "wing_gear_door_aft", "piranha_wing_door_aft_L");
            Assets.Assets["piranha_wing_L"] = BuildFilteredRootScene(wingLDoc, r =>
                !r.Target.StartsWith("#wing_gear_door_", StringComparison.OrdinalIgnoreCase) &&
                !r.Target.Contains("WingGear", StringComparison.OrdinalIgnoreCase));

            string wingRPath = Path.Combine(dir, PiranhaWingBuilder.RightWingRetractedFileName);
            var wingRDoc = TdcadParser.Parse(File.ReadAllText(wingRPath), wingRPath);
            ExtractInlineSubmodelAsset(wingRDoc, "wing_gear_door_fwd", "piranha_wing_door_fwd_R");
            ExtractInlineSubmodelAsset(wingRDoc, "wing_gear_door_aft", "piranha_wing_door_aft_R");
            Assets.Assets["piranha_wing_R"] = BuildFilteredRootScene(wingRDoc, r =>
                !r.Target.StartsWith("#wing_gear_door_", StringComparison.OrdinalIgnoreCase) &&
                !r.Target.Contains("WingGear", StringComparison.OrdinalIgnoreCase));

            ExtractDoorHinges(dir);

            // 3. Standalone Landing Gear, Pilot & Launchable Hound Missile
            LoadSimpleAsset(dir, PiranhaBodyBuilder.NoseGearExtendedFileName, "piranha_nose_gear");
            LoadSimpleAsset(dir, PiranhaWingBuilder.GearExtendedFileName, "piranha_wing_gear");
            LoadSimpleAsset(dir, PiranhaHoundBuilder.HoundSubmodelFileName, "piranha_hound");
            string pilotPath = Path.Combine(dir, "Piranha_Pilot.tdcad");
            if (File.Exists(pilotPath))
                LoadSimpleAsset(dir, "Piranha_Pilot.tdcad", "piranha_pilot");

            // Unit-length chrome canopy lift actuator piston (scaled live between fuselage anchor and opened canopy)
            var strutDoc = new TdcadDocument();
            strutDoc.Materials["pb_chrome"] = new MaterialDef { Name = "pb_chrome", Color = new Color4(0.86f, 0.90f, 0.94f, 1f), Roughness = 0.12f, Metallic = 0.96f };
            strutDoc.Lines.Add(new DocumentLine
            {
                LineNumber = 1,
                Element = new CylElement { Material = "pb_chrome", Layer = "piranha_cockpit", Position = Vec3.Zero, Radius = 0.024, Length = 1.0, Segments = 10 }
            });
            Assets.Assets["piranha_canopy_strut"] = SceneBuilder.Build(strutDoc);
        }
        else
        {
            ExtractDoorHinges(dir);
        }

        if (!Assets.Assets.ContainsKey(AssetBodyFwd))
        {
            FighterBreakupRig.SplitBuiltSceneAlongPlane(Assets.Assets["piranha_body_shell"], 'Z', -5.40, out var bodyFwd, out var bodyAft);
            Assets.Assets[AssetBodyFwd] = bodyFwd;
            Assets.Assets[AssetBodyAft] = bodyAft;
        }
        FighterBreakupRig.BuildFighterDebrisAssets(Assets);
    }

    private void ExtractDoorHinges(string dir)
    {
        var wingLDoc = TdcadParser.Parse(File.ReadAllText(Path.Combine(dir, PiranhaWingBuilder.LeftWingRetractedFileName)));
        var wingRDoc = TdcadParser.Parse(File.ReadAllText(Path.Combine(dir, PiranhaWingBuilder.RightWingRetractedFileName)));
        foreach (var r in wingLDoc.Lines.Select(l => l.Element).OfType<RefElement>())
        {
            if (r.Target.Equals("#wing_gear_door_fwd", StringComparison.OrdinalIgnoreCase)) _wingDoorFwdHingeL = r.Position;
            if (r.Target.Equals("#wing_gear_door_aft", StringComparison.OrdinalIgnoreCase)) _wingDoorAftHingeL = r.Position;
        }
        foreach (var r in wingRDoc.Lines.Select(l => l.Element).OfType<RefElement>())
        {
            if (r.Target.Equals("#wing_gear_door_fwd", StringComparison.OrdinalIgnoreCase)) _wingDoorFwdHingeR = r.Position;
            if (r.Target.Equals("#wing_gear_door_aft", StringComparison.OrdinalIgnoreCase)) _wingDoorAftHingeR = r.Position;
        }
    }

    private void ExtractInlineSubmodelAsset(TdcadDocument sourceDoc, string submodelName, string assetId)
    {
        if (!sourceDoc.Submodels.TryGetValue(submodelName, out var subLines)) return;
        var subDoc = new TdcadDocument { FilePath = sourceDoc.FilePath };
        foreach (var kv in sourceDoc.Materials) subDoc.Materials[kv.Key] = kv.Value;
        foreach (var kv in sourceDoc.Layers) subDoc.Layers[kv.Key] = kv.Value;
        // Reset SubmodelScope to null so SceneBuilder emits these elements as root geometry!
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
        Assets.Assets[assetId] = SceneBuilder.Build(subDoc);
        ResolveMaterialTexturesAbsolute(Assets.Assets[assetId], Path.GetDirectoryName(sourceDoc.FilePath) ?? "");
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
                mat.TexturePath = Path.GetFullPath(Path.Combine(baseDir, mat.TexturePath));
        }
    }

    public static Mat4 BuildFighterWorldMatrix(PiranhaRigPose pose) =>
        Mat4.Translation(pose.Position) *
        Mat4.RotationY(pose.YawDeg) *
        Mat4.RotationX(pose.PitchDeg) *
        Mat4.RotationZ(pose.RollDeg);

    /// <summary>
    /// Computes the exact world matrix for each of the 4 Hound missile stations (0=InboardL, 1=InboardR, 2=TipL, 3=TipR),
    /// tracking the live wing fold angle smoothly!
    /// </summary>
    public static Mat4 ComputeHoundStationWorldMatrix(PiranhaRigPose pose, int stationIndex)
    {
        Mat4 bodyWorld = BuildFighterWorldMatrix(pose);
        double wingDegL = 2.0 + (-30.0 - 2.0) * System.Math.Clamp(pose.WingAttackFold01, 0.0, 1.0);
        double wingDegR = -wingDegL;

        bool isLeft = (stationIndex == 0 || stationIndex == 2);
        bool isTip  = (stationIndex == 2 || stationIndex == 3);

        Mat4 wingWorld = bodyWorld *
            Mat4.Translation(isLeft ? LeftWingRoot : RightWingRoot) *
            Mat4.RotationZ(isLeft ? wingDegL : wingDegR);

        if (!isTip)
        {
            double sx = isLeft ? 2.90 : -2.90;
            return wingWorld * Mat4.Translation(new Vec3(sx, -0.58, 1.54));
        }
        else
        {
            double sx = isLeft ? 6.39 : -6.39;
            double rotZDeg = isLeft ? 90.0 : -90.0;
            return wingWorld * Mat4.Translation(new Vec3(sx, -0.02, 2.75)) * Mat4.RotationZ(rotZDeg);
        }
    }

    /// <summary>
    /// Emits all articulated Piranha rigid meshes (body, canopy, wings, bay doors, gear, pilot, mounted Hounds)
    /// plus engine exhaust (heat shimmer / afterburner flame / space particles) and GAU-20 muzzle flashes into <paramref name="frame"/>.
    /// </summary>
    public void EmitIntoFrame(FilmFrameState frame, PiranhaRigPose pose, double timeSec, Random rng)
    {
        Mat4 bodyWorld = BuildFighterWorldMatrix(pose);

        // Dynamic afterburner core emissive glow override
        float burnerGlow = pose.ExhaustMode switch
        {
            EngineExhaustMode.AtmosphereAfterburner => 0.55f + 2.45f * pose.Afterburner01,
            EngineExhaustMode.SpaceParticles        => 0.85f + 1.80f * pose.Throttle01,
            _                                       => 0.14f + 0.35f * pose.Throttle01 // subtle warm turbine glow during shimmer!
        };
        var bodyOverrides = new Dictionary<string, MaterialGlowOverride>(StringComparer.OrdinalIgnoreCase)
        {
            ["pb_afterburner"] = new(burnerGlow, pose.Afterburner01 * 1.4f, 1.0f, 0.68f, 0.25f, pose.Afterburner01 * 0.45f)
        };

        // 1. Main Fuselage Shell + Pilot
        frame.Meshes.Add(new MeshDrawCall("piranha_body_shell", bodyWorld, bodyOverrides));
        if (Assets.Assets.ContainsKey("piranha_pilot"))
            frame.Meshes.Add(new MeshDrawCall("piranha_pilot", bodyWorld * Mat4.Translation(PilotLocal)));

        // 2. Articulated Transparent Rear Bubble Canopy (0 deg closed -> CanopyOpenAngleDeg open) + live telescoping lift strut
        double canopyOpen = System.Math.Clamp(pose.CanopyOpen01, 0.0, 1.0);
        double canopyDeg = PiranhaBodyBuilder.CanopyOpenAngleDeg * canopyOpen;
        Mat4 canopyWorld = bodyWorld * Mat4.Translation(PiranhaBodyBuilder.CanopyHingeLocal) * Mat4.RotationX(canopyDeg);
        frame.Meshes.Add(new MeshDrawCall("piranha_canopy", canopyWorld));

        if (canopyOpen > 0.02 && Assets.Assets.ContainsKey("piranha_canopy_strut"))
        {
            Vec3 pBase = PiranhaBodyBuilder.CanopyActuatorBaseLocal;
            Vec3 pTop = PiranhaBodyBuilder.CanopyHingeLocal + Mat4.RotationX(canopyDeg).TransformDirection(PiranhaBodyBuilder.CanopyActuatorRoofCanopyLocal);
            Vec3 d = pTop - pBase;
            double len = d.Length;
            if (len > 0.01)
            {
                double pitchDeg = System.Math.Atan2(d.Z, d.Y) * 180.0 / System.Math.PI;
                Mat4 strutWorld = bodyWorld * Mat4.Translation((pBase + pTop) * 0.5) * Mat4.RotationX(pitchDeg) * Mat4.Scale(new Vec3(1.0, len, 1.0));
                frame.Meshes.Add(new MeshDrawCall("piranha_canopy_strut", strutWorld));
            }
        }

        // 3. Nose Wheel-Well Bay Doors & Retractable Dual-Wheel Nose Gear
        double doorFrac = System.Math.Clamp(pose.GearDoorsOpen01, 0.0, 1.0);
        double gearFrac = System.Math.Clamp(pose.GearDeploy01, 0.0, 1.0);
        frame.Meshes.Add(new MeshDrawCall("piranha_nose_door_L", bodyWorld * Mat4.Translation(NoseDoorHingeL) * Mat4.RotationZ(-88.0 * doorFrac)));
        frame.Meshes.Add(new MeshDrawCall("piranha_nose_door_R", bodyWorld * Mat4.Translation(NoseDoorHingeR) * Mat4.RotationZ( 88.0 * doorFrac)));

        if (gearFrac > 0.05)
        {
            // Smoothly swing nose gear aft (+86 deg around X) & compress into the recessed nose bay!
            double retractDeg = (1.0 - gearFrac) * 86.0;
            double compScaleY = 0.52 + 0.48 * gearFrac;
            Mat4 noseGearWorld = bodyWorld *
                Mat4.Translation(PiranhaBodyBuilder.NoseGearMountLocal) *
                Mat4.RotationX(retractDeg) *
                Mat4.Scale(new Vec3(1.0, compScaleY, 1.0));
            frame.Meshes.Add(new MeshDrawCall("piranha_nose_gear", noseGearWorld));
        }

        // 4. Left & Right Articulated Forward-Swept Wings (+2 deg parasol -> -30 deg attack fold-down!)
        double wingDegL = 2.0 + (-30.0 - 2.0) * System.Math.Clamp(pose.WingAttackFold01, 0.0, 1.0);
        Mat4 wingWorldL = bodyWorld * Mat4.Translation(LeftWingRoot)  * Mat4.RotationZ( wingDegL);
        Mat4 wingWorldR = bodyWorld * Mat4.Translation(RightWingRoot) * Mat4.RotationZ(-wingDegL);

        frame.Meshes.Add(new MeshDrawCall("piranha_wing_L", wingWorldL));
        frame.Meshes.Add(new MeshDrawCall("piranha_wing_R", wingWorldR));

        // Wing wheel-well clamshell bay doors (Left & Right)
        double fwdDoorDeg = -88.0 * doorFrac;
        double aftDoorDeg =  84.0 * doorFrac;
        frame.Meshes.Add(new MeshDrawCall("piranha_wing_door_fwd_L", wingWorldL * Mat4.Translation(_wingDoorFwdHingeL) * Mat4.RotationX(fwdDoorDeg)));
        frame.Meshes.Add(new MeshDrawCall("piranha_wing_door_aft_L", wingWorldL * Mat4.Translation(_wingDoorAftHingeL) * Mat4.RotationX(aftDoorDeg)));
        frame.Meshes.Add(new MeshDrawCall("piranha_wing_door_fwd_R", wingWorldR * Mat4.Translation(_wingDoorFwdHingeR) * Mat4.RotationX(fwdDoorDeg)));
        frame.Meshes.Add(new MeshDrawCall("piranha_wing_door_aft_R", wingWorldR * Mat4.Translation(_wingDoorAftHingeR) * Mat4.RotationX(aftDoorDeg)));

        // Wing-mounted telescoping main landing gear (Left & Right)
        if (gearFrac > 0.05)
        {
            double wingGearRetractDeg = -(1.0 - gearFrac) * 86.0; // swings forward into wing bay!
            double compY = 0.42 + 0.58 * gearFrac;
            Vec3 mL = PiranhaWingBuilder.GearMountLocalLeft;
            Vec3 mR = new(-mL.X, mL.Y, mL.Z);
            frame.Meshes.Add(new MeshDrawCall("piranha_wing_gear", wingWorldL * Mat4.Translation(mL) * Mat4.RotationX(wingGearRetractDeg) * Mat4.Scale(new Vec3(1.0, compY, 1.0))));
            frame.Meshes.Add(new MeshDrawCall("piranha_wing_gear", wingWorldR * Mat4.Translation(mR) * Mat4.RotationX(wingGearRetractDeg) * Mat4.Scale(new Vec3(1.0, compY, 1.0))));
        }

        // 5. Attached Hound Air-to-Air Missiles (any station not yet fired!)
        for (int i = 0; i < 4; i++)
        {
            if (!pose.MissileStillMounted[i]) continue;
            frame.Meshes.Add(new MeshDrawCall("piranha_hound", ComputeHoundStationWorldMatrix(pose, i)));
        }

        // 6. Engine Exhaust VFX (3 distinct regimes: Heat Shimmer / Afterburner Flame / Space Particles!)
        Vec3 exhaustPos = bodyWorld.TransformPoint(new Vec3(0, 0.10, -10.50));
        Vec3 exhaustDir = bodyWorld.TransformDirection(new Vec3(0, 0, -1)).Normalized();
        EmitEngineVfx(frame, pose, exhaustPos, exhaustDir, timeSec, rng);

        // 7. Dual GAU-20 6-Barrel Rotary Cannon Muzzle Flashes & Dynamic Lighting!
        if (pose.Gau20Firing)
        {
            Vec3 fwd = bodyWorld.TransformDirection(Vec3.UnitZ).Normalized();
            foreach (double sx in new[] { -0.88, 0.88 })
            {
                Vec3 muz = bodyWorld.TransformPoint(new Vec3(sx, 0.62, -1.48));
                float pulse = 0.72f + 0.28f * (float)rng.NextDouble();
                frame.Beams.Add(new VfxBeam(muz, muz + fwd * (1.85 + rng.NextDouble() * 1.15), 0.26f * pulse, 0.04f, 1.00f, 0.76f, 0.28f, 0.95f, 0.96f));
                frame.Particles.Add(new VfxParticle(muz + fwd * 0.25, fwd * 25.0, 0.72f * pulse, 0.12f, 1.00f, 0.82f, 0.36f, 0.95f, 0.95f));
                frame.Particles.Add(new VfxParticle(muz + fwd * 0.45, pose.Velocity * 0.3 + new Vec3(sx * 4.0, 2.5, 0), 0.68f, 0.0f, 0.65f, 0.62f, 0.58f, 0.28f, 0.0f, IsAlphaBlended: true));
            }
            Vec3 midFlash = bodyWorld.TransformPoint(new Vec3(0, 0.85, -1.55));
            frame.DynamicLights.Add(new VfxPointLight(midFlash, 1.0f, 0.74f, 0.30f, 14.0f, 22.0f));
        }
    }

    public static Mat4 ComputePartWorldMatrix(PiranhaRigPose pose, string partKey)
    {
        Mat4 bodyWorld = BuildFighterWorldMatrix(pose);
        double canopyDeg = PiranhaBodyBuilder.CanopyOpenAngleDeg * System.Math.Clamp(pose.CanopyOpen01, 0.0, 1.0);
        double wingDegL = 2.0 + (-30.0 - 2.0) * System.Math.Clamp(pose.WingAttackFold01, 0.0, 1.0);
        return partKey switch
        {
            PartPilot     => bodyWorld * Mat4.Translation(PilotLocal),
            PartCanopy    => bodyWorld * Mat4.Translation(PiranhaBodyBuilder.CanopyHingeLocal) * Mat4.RotationX(canopyDeg),
            PartWingLeft  => bodyWorld * Mat4.Translation(LeftWingRoot) * Mat4.RotationZ(wingDegL),
            PartWingRight => bodyWorld * Mat4.Translation(RightWingRoot) * Mat4.RotationZ(-wingDegL),
            _ when partKey.StartsWith("hound_", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(partKey.AsSpan(6), out int hIdx)
                && (uint)hIdx < 4u => ComputeHoundStationWorldMatrix(pose, hIdx),
            _ => bodyWorld
        };
    }

    /// <summary>
    /// Emits articulated Piranha draw calls + break-apart structural separation (fwd/aft body halves,
    /// canopy, folded wings, Hound missiles, bay doors, and tumbling debris chunks).
    /// </summary>
    public void EmitBreakupIntoFrame(
        FilmFrameState frame, PiranhaRigPose pose, FighterBreakupState breakup, double timeSec, Random rng)
    {
        Mat4 bodyWorld = BuildFighterWorldMatrix(pose);
        float pwr = System.Math.Clamp(breakup.PowerLevel01, 0f, 1f);
        float albedo = 1.0f - breakup.HullCharred01 * 0.45f - (1.0f - pwr) * 0.18f;
        float ovl = System.Math.Clamp(breakup.CoreOverload01, 0f, 1f);

        float burnerGlow = pose.ExhaustMode switch
        {
            EngineExhaustMode.AtmosphereAfterburner => pwr * (0.55f + 2.45f * pose.Afterburner01),
            EngineExhaustMode.SpaceParticles        => pwr * (0.85f + 1.80f * pose.Throttle01),
            _                                       => pwr * (0.14f + 0.35f * pose.Throttle01)
        };
        var bodyOverrides = new Dictionary<string, MaterialGlowOverride>(StringComparer.OrdinalIgnoreCase)
        {
            ["pb_afterburner"] = new(burnerGlow + ovl * 2.5f, pose.Afterburner01 * 1.4f * pwr, 1.0f, 0.68f, 0.25f, pose.Afterburner01 * 0.45f)
        };
        float globalEm = pwr + ovl * 2.4f;

        if (!breakup.HullSplit)
        {
            frame.Meshes.Add(new MeshDrawCall("piranha_body_shell", bodyWorld, bodyOverrides, globalEm, albedo));
        }
        else
        {
            if (!breakup.IsDetached(PartBodyFwd))
                frame.Meshes.Add(new MeshDrawCall(AssetBodyFwd, bodyWorld, bodyOverrides, globalEm, albedo));
            if (!breakup.IsDetached(PartBodyAft))
                frame.Meshes.Add(new MeshDrawCall(AssetBodyAft, bodyWorld, bodyOverrides, globalEm, albedo));
        }

        if (Assets.Assets.ContainsKey("piranha_pilot") && !breakup.IsDetached(PartPilot))
            frame.Meshes.Add(new MeshDrawCall("piranha_pilot", ComputePartWorldMatrix(pose, PartPilot), null, pwr, albedo));
        if (!breakup.IsDetached(PartCanopy))
            frame.Meshes.Add(new MeshDrawCall("piranha_canopy", ComputePartWorldMatrix(pose, PartCanopy), null, pwr, albedo));

        double doorFrac = System.Math.Clamp(pose.GearDoorsOpen01, 0.0, 1.0);
        if (!breakup.HullSplit || !breakup.IsDetached(PartBodyFwd))
        {
            frame.Meshes.Add(new MeshDrawCall("piranha_nose_door_L", bodyWorld * Mat4.Translation(NoseDoorHingeL) * Mat4.RotationZ(-88.0 * doorFrac), null, pwr, albedo));
            frame.Meshes.Add(new MeshDrawCall("piranha_nose_door_R", bodyWorld * Mat4.Translation(NoseDoorHingeR) * Mat4.RotationZ( 88.0 * doorFrac), null, pwr, albedo));
        }

        double fwdDoorDeg = -88.0 * doorFrac;
        double aftDoorDeg =  84.0 * doorFrac;
        if (!breakup.IsDetached(PartWingLeft))
        {
            Mat4 wingWorldL = ComputePartWorldMatrix(pose, PartWingLeft);
            frame.Meshes.Add(new MeshDrawCall("piranha_wing_L", wingWorldL, null, globalEm, albedo));
            frame.Meshes.Add(new MeshDrawCall("piranha_wing_door_fwd_L", wingWorldL * Mat4.Translation(_wingDoorFwdHingeL) * Mat4.RotationX(fwdDoorDeg), null, pwr, albedo));
            frame.Meshes.Add(new MeshDrawCall("piranha_wing_door_aft_L", wingWorldL * Mat4.Translation(_wingDoorAftHingeL) * Mat4.RotationX(aftDoorDeg), null, pwr, albedo));
        }
        if (!breakup.IsDetached(PartWingRight))
        {
            Mat4 wingWorldR = ComputePartWorldMatrix(pose, PartWingRight);
            frame.Meshes.Add(new MeshDrawCall("piranha_wing_R", wingWorldR, null, globalEm, albedo));
            frame.Meshes.Add(new MeshDrawCall("piranha_wing_door_fwd_R", wingWorldR * Mat4.Translation(_wingDoorFwdHingeR) * Mat4.RotationX(fwdDoorDeg), null, pwr, albedo));
            frame.Meshes.Add(new MeshDrawCall("piranha_wing_door_aft_R", wingWorldR * Mat4.Translation(_wingDoorAftHingeR) * Mat4.RotationX(aftDoorDeg), null, pwr, albedo));
        }

        for (int i = 0; i < 4; i++)
        {
            if (!pose.MissileStillMounted[i]) continue;
            if (breakup.IsDetached($"hound_{i}")) continue;
            frame.Meshes.Add(new MeshDrawCall("piranha_hound", ComputeHoundStationWorldMatrix(pose, i), null, pwr, albedo));
        }

        breakup.EmitDetachedAndDebrisDrawCalls(frame.Meshes);

        if (pwr > 0.15f && (!breakup.HullSplit || !breakup.IsDetached(PartBodyAft)))
        {
            Vec3 exhaustPos = bodyWorld.TransformPoint(new Vec3(0, 0.10, -10.50));
            Vec3 exhaustDir = bodyWorld.TransformDirection(new Vec3(0, 0, -1)).Normalized();
            var scaledPose = new PiranhaRigPose
            {
                ExhaustMode = pose.ExhaustMode,
                Throttle01 = pose.Throttle01 * pwr,
                Afterburner01 = pose.Afterburner01 * pwr
            };
            EmitEngineVfx(frame, scaledPose, exhaustPos, exhaustDir, timeSec, rng);
        }
    }

    private static void EmitEngineVfx(FilmFrameState frame, PiranhaRigPose pose, Vec3 nozPos, Vec3 exhaustDir, double timeSec, Random rng)
    {
        if (pose.ExhaustMode == EngineExhaustMode.AtmosphereHeatShimmer)
        {
            // NORMAL ATMOSPHERIC OPERATION: Convective translucent heat-shimmer ripples (NO loud afterburner flame!)
            int puffs = 16;
            for (int i = 0; i < puffs; i++)
            {
                double t = (i + (timeSec * 14.0 % 1.0)) / puffs;
                double dist = 0.45 + t * (5.5 + pose.Throttle01 * 5.0);
                double swayX = System.Math.Sin(timeSec * 19.0 + i * 1.3) * (0.12 + t * 0.45);
                double swayY = System.Math.Cos(timeSec * 15.0 + i * 1.7) * (0.08 + t * 0.35) + t * 0.45; // hot air rises!
                Vec3 pos = nozPos + exhaustDir * dist + new Vec3(swayX, swayY, 0);
                float sz = (float)(0.75 + t * 1.55);
                float alpha = (float)((1.0 - t) * (0.16 + 0.16 * pose.Throttle01));
                frame.Particles.Add(new VfxParticle(
                    pos, exhaustDir * 18.0, sz, 0.06f,
                    0.82f, 0.86f, 0.90f, alpha,
                    CoreWhite: 0.0f, IsAlphaBlended: true, IsHeatShimmer: true));
            }
            return;
        }

        if (pose.ExhaustMode == EngineExhaustMode.AtmosphereAfterburner)
        {
            // ATMOSPHERIC AFTERBURNER: Roaring incandescent supersonic flame + pulsing Mach shock diamonds!
            float ab = System.Math.Clamp(pose.Afterburner01, 0.15f, 1.0f);
            float flicker = 0.90f + 0.18f * (float)System.Math.Sin(timeSec * 62.0) + 0.10f * (float)rng.NextDouble();
            double flameLen = (5.2 + 5.8 * ab) * flicker;

            // Outer fiery amber-orange turbulent exhaust envelope
            frame.Beams.Add(new VfxBeam(nozPos, nozPos + exhaustDir * flameLen, 0.62f * ab + 0.18f, 0.06f, 1.00f, 0.44f, 0.08f, 0.88f * ab, 0.62f));
            // Inner blue-white supersonic core cone
            frame.Beams.Add(new VfxBeam(nozPos, nozPos + exhaustDir * (flameLen * 0.56), 0.42f * ab + 0.10f, 0.05f, 0.58f, 0.82f, 1.00f, 0.92f * ab, 0.94f));

            // 5 Iconic Supersonic Mach Shock Diamonds pulsing along the afterburner plume!
            for (int d = 0; d < 5; d++)
            {
                double frac = (d + 0.45) / 5.4;
                Vec3 dp = nozPos + exhaustDir * (flameLen * frac);
                float sz = (float)((0.58 - frac * 0.34) * (0.7 + 0.45 * ab) * flicker);
                frame.Particles.Add(new VfxParticle(dp, exhaustDir * 45.0, sz, 0.025f, 1.00f, 0.78f, 0.36f, 0.95f * ab, 0.96f));
            }

            // Subtle trailing heat-shimmer haze past the flame tip
            for (int i = 0; i < 6; i++)
            {
                double dist = flameLen * 0.85 + i * 1.45;
                frame.Particles.Add(new VfxParticle(
                    nozPos + exhaustDir * dist, exhaustDir * 30.0, (float)(1.3 + i * 0.35), 0.04f,
                    0.92f, 0.84f, 0.74f, (float)((1.0 - i / 6.0) * 0.18 * ab),
                    CoreWhite: 0f, IsAlphaBlended: true, IsHeatShimmer: true));
            }

            // Blazing orange afterburner dynamic point light illuminating tail fins & runway tarmac!
            frame.DynamicLights.Add(new VfxPointLight(nozPos + exhaustDir * 1.4, 1.0f, 0.52f, 0.16f, 18.0f * ab, 36.0f));
            return;
        }

        // SPACE MODE: Avenger-Style Streaming Ion/Plasma Exhaust Particles!
        float thr = System.Math.Clamp(pose.Throttle01, 0.2f, 1.0f);
        int count = 24;
        for (int i = 0; i < count; i++)
        {
            double frac = (i + (timeSec * 26.0 % 1.0)) / count;
            double dist = 0.25 + frac * (7.5 + 8.0 * thr);
            double spread = frac * 0.55;
            Vec3 jitter = new((rng.NextDouble() - 0.5) * spread, (rng.NextDouble() - 0.5) * spread, (rng.NextDouble() - 0.5) * spread);
            Vec3 pos = nozPos + exhaustDir * dist + jitter;
            float sz = (float)((0.55 - frac * 0.30) * (0.7 + 0.5 * thr));
            float r = (float)(0.26 + frac * 0.72); // cyan-blue core -> fiery plasma amber tail (just like Avenger!)
            float g = (float)(0.78 - frac * 0.30);
            float b = (float)(1.00 - frac * 0.84);
            frame.Particles.Add(new VfxParticle(pos, exhaustDir * (42.0 + 35.0 * thr), sz, 0.045f, r, g, b, (float)((1.0 - frac) * 0.92), 0.88f));
        }
        frame.DynamicLights.Add(new VfxPointLight(nozPos + exhaustDir * 1.0, 0.42f, 0.82f, 1.0f, 14.0f * thr, 28.0f));
    }
}
