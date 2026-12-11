using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record PiranhaBodyBuildReport(
    string BodyFlightPath,
    string BodyParkedPath,
    string NoseGearExtendedPath,
    string NoseGearRetractedPath,
    string TexturesDirectory,
    int BodyFlightElements,
    int BodyParkedElements,
    int NoseGearExtendedElements,
    int NoseGearRetractedElements,
    int TextureFilesGenerated);

/// <summary>
/// Ground-up, high-resolution, zero-LEGO aerodynamic redesign of the F-16 Piranha Superiority Fighter's
/// main fuselage (`Piranha_Body_Modernized.tdcad` flight / `Piranha_Body_Parked.tdcad` landed) and
/// retractable forward nose landing gear sub-models (`Piranha_NoseGear_Extended.tdcad` / `Retracted.tdcad`)
/// finished in the **Avenger Class Battlecruiser faction color scheme**.
///
/// Key upgraded aerospace subsystems:
///   - Sleek stealth-chined multi-station lofted fuselage (`Z = +3.15 -> -9.60`, centered on `X = 0`)
///     with wing-fold receiver saddles matching `Piranha_Wing_Left/Right_Modernized` at `(±1.185, +0.84, -6.75)`
///   - Aerodynamic sensor nose (ditched nose cannons!) with faceted lower-chin EOTS optical prism &amp; IRST sensor bulge
///   - Razor-beveled aerodynamic cheek canards beneath &amp; aft of the cockpit
///   - Fuselage-integrated stealth DSI (Diverterless Supersonic Inlet) cheek air intakes with radar-blocker vanes
///   - Eye-catching twin dorsal-shoulder 6-barrel **GAU-20 / M61A1 Vulcan** rotary cannons behind the cockpit
///   - Detailed recessed glass cockpit (illuminated MFDs, emerald HUD, HOTAS, ejection seat) + articulated
///     open/close stealth bubble canopy (`SUBMODEL piranha_canopy`: `0 deg` flight / `-42 deg` parked)
///   - Sized-up, 20-deg outward-canted (F-35 style), forward-swept aerodynamic twin vertical tail fins + ECM tip pods
///   - Real recessed forward nose wheel well + hinged clamshell bay doors + retractable nose gear touching tarmac
///     dead-level (`Y = -2.81 m`) with the wing-mounted main landing gear
///   - 16-petal convergent-divergent feathered afterburner nozzle + glowing Mach core (`PT piranha_exhaust`)
/// </summary>
public static class PiranhaBodyBuilder
{
    public const string BodyFlightFileName        = "Piranha_Body_Modernized.tdcad";
    public const string BodyParkedFileName        = "Piranha_Body_Parked.tdcad";
    public const string NoseGearExtendedFileName  = "Piranha_NoseGear_Extended.tdcad";
    public const string NoseGearRetractedFileName = "Piranha_NoseGear_Retracted.tdcad";

    // Mount coordinates in Piranha.tdcad / Piranha_A.tdcad (centered on aircraft symmetry plane X = +0.375)
    public static readonly Vec3 BodyWorldPos = new(0.375, 0.0, 0.0);

    // Local coordinates of internal pivots & mounts
    public static readonly Vec3 NoseGearMountLocal            = new(0.0, -0.28,  0.92);
    public static readonly Vec3 CanopyHingeLocal              = new(0.0,  0.66, -3.05);
    public const double CanopyOpenAngleDeg                    = -42.0;
    public static readonly Vec3 CanopyActuatorBaseLocal       = new(0.0,  0.56, -2.74);
    public static readonly Vec3 CanopyActuatorRoofCanopyLocal = new(0.0,  0.22,  0.56);

    private readonly record struct BodyStation(double Z, double HalfW, double TopY, double BotY, double ChineY, double V);

    // 10-station sculpted supersonic stealth-fighter fuselage loft (Nose tip +3.15 -> Aft engine shroud -9.55)
    private static readonly BodyStation[] Stations =
    [
        new(Z:  3.15, HalfW: 0.06, TopY: -0.20, BotY: -0.34, ChineY: -0.28, V: 1.00), // 0: Pointed stealth radome tip
        new(Z:  2.45, HalfW: 0.42, TopY:  0.04, BotY: -0.58, ChineY: -0.30, V: 0.94), // 1: Radome mid / EOTS sensor nose
        new(Z:  1.10, HalfW: 0.80, TopY:  0.34, BotY: -0.78, ChineY: -0.24, V: 0.84), // 2: Nose gear bay fwd bulkhead
        new(Z: -0.35, HalfW: 0.98, TopY:  0.54, BotY: -0.82, ChineY: -0.18, V: 0.72), // 3: Cockpit fwd / glareshield
        new(Z: -0.95, HalfW: 1.06, TopY:  0.56, BotY: -0.82, ChineY: -0.16, V: 0.67), // 4: Nose gear bay aft bulkhead
        new(Z: -2.95, HalfW: 1.18, TopY:  0.66, BotY: -0.78, ChineY: -0.12, V: 0.52), // 5: Cockpit aft / canopy hinge
        new(Z: -4.85, HalfW: 1.24, TopY:  0.90, BotY: -0.74, ChineY: -0.02, V: 0.37), // 6: Dorsal spine / GAU-20 & intake merge
        new(Z: -6.85, HalfW: 1.26, TopY:  0.92, BotY: -0.70, ChineY:  0.02, V: 0.21), // 7: Wing root hinge core
        new(Z: -8.65, HalfW: 1.14, TopY:  0.86, BotY: -0.58, ChineY:  0.06, V: 0.07), // 8: Twin canted tail root boom
        new(Z: -9.55, HalfW: 0.82, TopY:  0.66, BotY: -0.44, ChineY:  0.10, V: 0.00)  // 9: Aft afterburner shroud lip
    ];

    // Normalized 12-vertex stealth-chined ring (CCW viewed from +Z looking toward -Z: 0=Top, 3=LeftChine, 6=Bottom, 9=RightChine)
    private static readonly (double Fx, double FyMode, double U)[] RingShape =
    [
        ( 0.00,  1.00, 0.500), // 0: Dorsal centerline ridge
        (-0.46,  0.86, 0.417), // 1: Upper-left cockpit sill / shoulder
        (-0.84,  0.46, 0.333), // 2: Upper-left chine slope
        (-1.00,  0.00, 0.250), // 3: Sharp left stealth chine
        (-0.82, -0.62, 0.167), // 4: Lower-left flank
        (-0.42, -0.96, 0.083), // 5: Lower-left belly keel edge
        ( 0.00, -1.00, 0.000), // 6: Ventral belly centerline
        ( 0.42, -0.96, 0.917), // 7: Lower-right belly keel edge
        ( 0.82, -0.62, 0.833), // 8: Lower-right flank
        ( 1.00,  0.00, 0.750), // 9: Sharp right stealth chine
        ( 0.84,  0.46, 0.667), // 10: Upper-right chine slope
        ( 0.46,  0.86, 0.583)  // 11: Upper-right cockpit sill / shoulder
    ];

    public static PiranhaBodyBuildReport BuildStandaloneBodyAndNoseGear(string modelDirectory)
    {
        Directory.CreateDirectory(modelDirectory);
        string texDir = Path.Combine(modelDirectory, "textures");
        IndustrialTextureGenerator.GeneratePiranhaBodyTextures(texDir);
        // Ensure wing/gear shared textures (gear bay primer, tire tread, wing sage) also exist if run standalone
        if (!File.Exists(Path.Combine(texDir, "piranha_gear_bay_interior.png")))
            IndustrialTextureGenerator.GeneratePiranhaWingTextures(texDir);

        string noseExtPath = Path.Combine(modelDirectory, NoseGearExtendedFileName);
        string noseRetPath = Path.Combine(modelDirectory, NoseGearRetractedFileName);
        var (noseExtSrc, noseExtCount) = GenerateNoseGearTdcadSource(extended: true);
        var (noseRetSrc, noseRetCount) = GenerateNoseGearTdcadSource(extended: false);
        File.WriteAllText(noseExtPath, noseExtSrc, Encoding.UTF8);
        File.WriteAllText(noseRetPath, noseRetSrc, Encoding.UTF8);

        string flightPath = Path.Combine(modelDirectory, BodyFlightFileName);
        string parkedPath = Path.Combine(modelDirectory, BodyParkedFileName);
        var (flightSrc, flightCount) = GenerateBodyTdcadSource(parkedMode: false);
        var (parkedSrc, parkedCount) = GenerateBodyTdcadSource(parkedMode: true);
        File.WriteAllText(flightPath, flightSrc, Encoding.UTF8);
        File.WriteAllText(parkedPath, parkedSrc, Encoding.UTF8);

        return new PiranhaBodyBuildReport(
            BodyFlightPath: flightPath,
            BodyParkedPath: parkedPath,
            NoseGearExtendedPath: noseExtPath,
            NoseGearRetractedPath: noseRetPath,
            TexturesDirectory: texDir,
            BodyFlightElements: flightCount,
            BodyParkedElements: parkedCount,
            NoseGearExtendedElements: noseExtCount,
            NoseGearRetractedElements: noseRetCount,
            TextureFilesGenerated: 5);
    }

    public static List<MaterialDef> BuildBodyMaterials() =>
    [
        new() { Name = "pb_armor_sage",   Color = new Color4(0.96f, 0.98f, 0.96f, 1f), Roughness = 0.44f, Metallic = 0.56f, TexturePath = "textures/piranha_body_armor_sage.png" },
        new() { Name = "pb_belly_olive",  Color = new Color4(0.95f, 0.97f, 0.95f, 1f), Roughness = 0.50f, Metallic = 0.50f, TexturePath = "textures/piranha_body_belly_olive.png" },
        new() { Name = "pb_tail_sage",    Color = new Color4(0.96f, 0.98f, 0.96f, 1f), Roughness = 0.44f, Metallic = 0.56f, TexturePath = "textures/piranha_tailfin_sage.png" },
        new() { Name = "pb_canard_sage",  Color = new Color4(0.96f, 0.98f, 0.96f, 1f), Roughness = 0.42f, Metallic = 0.58f, TexturePath = "textures/piranha_wing_skin_sage.png" },
        new() { Name = "pb_avionics_lit", Color = new Color4(0.98f, 1.00f, 0.98f, 1f), Roughness = 0.18f, Metallic = 0.15f, Emissive = 1.6f, TexturePath = "textures/piranha_cockpit_avionics.png" },
        new() { Name = "pb_afterburner",  Color = new Color4(1.00f, 0.96f, 0.92f, 1f), Roughness = 0.14f, Metallic = 0.10f, Emissive = 3.8f, TexturePath = "textures/piranha_afterburner_glow.png" },
        new() { Name = "pb_bay_primer",   Color = new Color4(0.96f, 0.96f, 0.92f, 1f), Roughness = 0.54f, Metallic = 0.35f, TexturePath = "textures/piranha_gear_bay_interior.png" },
        new() { Name = "pb_tire_rubber",  Color = new Color4(0.94f, 0.94f, 0.96f, 1f), Roughness = 0.84f, Metallic = 0.06f, TexturePath = "textures/piranha_tire_tread.png" },
        new() { Name = "pb_gunmetal",     Color = new Color4(0.22f, 0.25f, 0.28f, 1f), Roughness = 0.38f, Metallic = 0.84f },
        new() { Name = "pb_dark_intake",  Color = new Color4(0.08f, 0.09f, 0.11f, 1f), Roughness = 0.72f, Metallic = 0.40f },
        new() { Name = "pb_titanium",     Color = new Color4(0.52f, 0.56f, 0.62f, 1f), Roughness = 0.28f, Metallic = 0.90f },
        new() { Name = "pb_cannon_steel", Color = new Color4(0.32f, 0.36f, 0.42f, 1f), Roughness = 0.24f, Metallic = 0.94f },
        new() { Name = "pb_chrome",       Color = new Color4(0.86f, 0.90f, 0.94f, 1f), Roughness = 0.12f, Metallic = 0.96f },
        new() { Name = "pb_copper",       Color = new Color4(0.74f, 0.46f, 0.26f, 1f), Roughness = 0.26f, Metallic = 0.90f },
        new() { Name = "pb_sage_solid",   Color = new Color4(0.55f, 0.63f, 0.55f, 1f), Roughness = 0.46f, Metallic = 0.52f },
        new() { Name = "pb_olive_solid",  Color = new Color4(0.34f, 0.41f, 0.31f, 1f), Roughness = 0.48f, Metallic = 0.50f },
        new() { Name = "pb_ochre_trim",   Color = new Color4(0.80f, 0.59f, 0.15f, 1f), Roughness = 0.36f, Metallic = 0.32f },
        new() { Name = "pb_cockpit_dark", Color = new Color4(0.14f, 0.16f, 0.18f, 1f), Roughness = 0.68f, Metallic = 0.30f },
        new() { Name = "pb_canopy_glass", Color = new Color4(0.68f, 0.84f, 0.90f, 1f), Alpha = 0.28f, Roughness = 0.06f, Metallic = 0.25f },
        new() { Name = "pb_hud_glass",    Color = new Color4(0.22f, 0.98f, 0.64f, 1f), Alpha = 0.42f, Roughness = 0.10f, Metallic = 0.10f, Emissive = 2.4f },
        new() { Name = "pb_eots_sapphire",Color = new Color4(0.12f, 0.24f, 0.36f, 1f), Roughness = 0.06f, Metallic = 0.62f },
        new() { Name = "pb_eots_glow",    Color = new Color4(0.32f, 0.90f, 1.00f, 1f), Roughness = 0.12f, Metallic = 0.10f, Emissive = 2.8f },
        new() { Name = "pb_beacon_red",   Color = new Color4(1.00f, 0.18f, 0.14f, 1f), Roughness = 0.14f, Metallic = 0.10f, Emissive = 3.2f },
        new() { Name = "pb_taxi_light",   Color = new Color4(1.00f, 0.96f, 0.84f, 1f), Roughness = 0.12f, Metallic = 0.10f, Emissive = 3.8f },
        new() { Name = "pb_hydro_red",    Color = new Color4(0.76f, 0.20f, 0.16f, 1f), Roughness = 0.36f, Metallic = 0.45f }
    ];

    // =========================================================================
    // 1. RETRACTABLE FORWARD NOSE LANDING GEAR SUB-MODELS (EXTENDED & RETRACTED)
    // =========================================================================

    public static (string Source, int ElementCount) GenerateNoseGearTdcadSource(bool extended)
    {
        var sb = new StringBuilder(16_384);
        int totalCount = 0;
        void Emit(TdcadElement el) { sb.AppendLine(TdcadSerializer.SerializeElement(el)); totalCount++; }

        const string L = "piranha_nose_gear";
        string label = extended ? "OPEN / EXTENDED (DEAD-LEVEL WITH WING MAIN GEAR)" : "CLOSED / RETRACTED (STOWED IN FORWARD NOSE BAY)";

        sb.AppendLine("# ============================================================================");
        sb.AppendLine($"# F-16 PIRANHA — FORWARD NOSE LANDING GEAR ({label})");
        sb.AppendLine("# Local Origin (0,0,0) = Forward Wheel-Well Trunnion Pivot (+Z Forward, +Y Up)");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var mat in BuildBodyMaterials()) Emit(mat);
        sb.AppendLine();
        Emit(new LayerDef { Name = L, Hidden = false, Cutaway = false, Alpha = 0.25f });
        sb.AppendLine();

        var g = new List<GeometryElement>();

        if (extended)
        {
            // Ground contact at Y_local = -1.97m -> World Y = -0.28 + (-1.97) = -2.25m (dead-level with 15%-shorter wing main gear!)
            // 1. Trunnion Yoke & Hydraulic Steering Collar
            g.Add(new CylElement { Material = "pb_titanium",    Layer = L, Position = new Vec3(0,  0.00, 0.00), Radius = 0.095, Length = 0.50, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new BoxElement { Material = "pb_gunmetal",    Layer = L, Position = new Vec3(0, -0.06, 0.00), Size = new Vec3(0.28, 0.18, 0.24) });
            // 2. Avenger-Olive Upper Nose Shock Cylinder (Y = -0.14 -> -0.96, L = 0.82m)
            g.Add(new CylElement { Material = "pb_olive_solid", Layer = L, Position = new Vec3(0, -0.55, 0.00), Radius = 0.105, Length = 0.82, Segments = 18 });
            g.Add(new CylElement { Material = "pb_ochre_trim",  Layer = L, Position = new Vec3(0, -0.36, 0.00), Radius = 0.109, Length = 0.08, Segments = 18 });
            g.Add(new CylElement { Material = "pb_titanium",    Layer = L, Position = new Vec3(0, -0.94, 0.00), Radius = 0.118, Length = 0.075, Segments = 18 });
            // 3. Steerable Polished Chrome Oleo Piston (Y = -0.94 -> -1.69, L = 0.75m)
            g.Add(new CylElement { Material = "pb_chrome",      Layer = L, Position = new Vec3(0, -1.32, 0.00), Radius = 0.074, Length = 0.75, Segments = 18 });
            // 4. Aft Scissor Torque Links
            g.Add(new BoxElement { Material = "pb_titanium", Layer = L, Position = new Vec3(0, -1.16, -0.13), Size = new Vec3(0.07, 0.048, 0.26), RotationDeg = new Vec3(-34, 0, 0) });
            g.Add(new BoxElement { Material = "pb_titanium", Layer = L, Position = new Vec3(0, -1.38, -0.13), Size = new Vec3(0.07, 0.048, 0.26), RotationDeg = new Vec3( 34, 0, 0) });
            g.Add(new CylElement { Material = "pb_chrome",   Layer = L, Position = new Vec3(0, -1.27, -0.23), Radius = 0.026, Length = 0.10, Segments = 10, RotationDeg = new Vec3(0, 0, 90) });
            // 5. Aft Folding Drag Brace anchored into aft nose wheel well (connects (0, 0.02, -0.66) -> (0, -0.78, -0.06))
            g.Add(new CylElement { Material = "pb_titanium", Layer = L, Position = new Vec3(0, -0.38, -0.36), Radius = 0.040, Length = 1.00, Segments = 12, RotationDeg = new Vec3(-37, 0, 0) });
            g.Add(new CylElement { Material = "pb_chrome",   Layer = L, Position = new Vec3(0, -0.18, -0.51), Radius = 0.026, Length = 0.42, Segments = 10, RotationDeg = new Vec3(-37, 0, 0) });
            // 6. Dual High-Intensity Forward LED Landing & Taxi Spotlights
            g.Add(new BoxElement { Material = "pb_gunmetal",   Layer = L, Position = new Vec3(0, -0.76, 0.14), Size = new Vec3(0.24, 0.11, 0.10) });
            g.Add(new CylElement { Material = "pb_taxi_light", Layer = L, Position = new Vec3(-0.06, -0.76, 0.19), Radius = 0.042, Length = 0.02, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "pb_taxi_light", Layer = L, Position = new Vec3( 0.06, -0.76, 0.19), Radius = 0.042, Length = 0.02, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            // 7. Twin Fighter Nose Wheels (Carrier-grade dual nose tires, R = 0.28m, Axle Y = -1.69 -> Ground Y = -1.97m!)
            g.Add(new CylElement { Material = "pb_chrome", Layer = L, Position = new Vec3(0, -1.69, 0.00), Radius = 0.050, Length = 0.46, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });
            foreach (double sx in new[] { -0.145, 0.145 })
            {
                g.Add(new CylElement { Material = "pb_tire_rubber", Layer = L, Position = new Vec3(sx, -1.69, 0.00), Radius = 0.28, Length = 0.145, Segments = 24, RotationDeg = new Vec3(0, 0, 90) });
                g.Add(new CylElement { Material = "pb_sage_solid",  Layer = L, Position = new Vec3(sx, -1.69, 0.00), Radius = 0.14, Length = 0.165, Segments = 18, RotationDeg = new Vec3(0, 0, 90) });
            }
            // Spray / FOD chine deflector mudguard
            g.Add(new BoxElement { Material = "pb_olive_solid", Layer = L, Position = new Vec3(0, -1.42, -0.20), Size = new Vec3(0.40, 0.032, 0.22), RotationDeg = new Vec3(-24, 0, 0) });
            g.Add(new PtElement  { Name = "nose_gear_contact",  Layer = L, Position = new Vec3(0, -1.97, 0.00) });
        }
        else
        {
            // Fully retracted aft along -Z inside nose bay (Z_local: 0.00 -> -1.45, Y_local: -0.34 -> +0.04)
            g.Add(new CylElement { Material = "pb_titanium",    Layer = L, Position = new Vec3(0,  0.00,  0.00), Radius = 0.085, Length = 0.44, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new CylElement { Material = "pb_olive_solid", Layer = L, Position = new Vec3(0, -0.10, -0.45), Radius = 0.092, Length = 0.86, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "pb_chrome",      Layer = L, Position = new Vec3(0, -0.12, -0.96), Radius = 0.064, Length = 0.34, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            foreach (double sx in new[] { -0.14, 0.14 })
                g.Add(new CylElement { Material = "pb_tire_rubber", Layer = L, Position = new Vec3(sx, -0.14, -1.24), Radius = 0.26, Length = 0.13, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new PtElement { Name = "nose_gear_stowed", Layer = L, Position = new Vec3(0, -0.14, -1.24) });
        }

        foreach (var el in g) Emit(el);
        return (sb.ToString(), totalCount);
    }

    // =========================================================================
    // 2. MAIN AERODYNAMIC FUSELAGE (FLIGHT & PARKED MODES)
    // =========================================================================

    public static (string Source, int ElementCount) GenerateBodyTdcadSource(bool parkedMode)
    {
        var sb = new StringBuilder(98_304);
        int totalCount = 0;
        void Emit(TdcadElement el, string indent = "")
        {
            sb.AppendLine(indent + TdcadSerializer.SerializeElement(el));
            totalCount++;
        }

        const string L = "piranha_body";
        const string LCockpit = "piranha_cockpit";
        const string LGuns = "piranha_gau20";
        const string LBay = "piranha_nose_bay";
        string modeDesc = parkedMode ? "PARKED / LANDED (CANOPY OPEN -42 deg, NOSE GEAR EXTENDED)" : "ATTACK FLIGHT (CANOPY CLOSED, NOSE GEAR RETRACTED)";

        sb.AppendLine("# ============================================================================");
        sb.AppendLine($"# F-16 PIRANHA SUPERIORITY FIGHTER — MODERNIZED FUSELAGE ({modeDesc})");
        sb.AppendLine("# Avenger-Faction Stealth-Chined Loft, EOTS Sensor Nose, DSI Intakes,");
        sb.AppendLine("# Twin GAU-20 Rotary Cannons, 20-deg Canted Forward-Swept Tails & Retractable Nose Gear");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        foreach (var mat in BuildBodyMaterials()) Emit(mat);
        sb.AppendLine();
        Emit(new LayerDef { Name = L, Hidden = false, Cutaway = false, Alpha = 0.24f });
        Emit(new LayerDef { Name = LCockpit, Hidden = false, Cutaway = false, Alpha = 0.24f });
        Emit(new LayerDef { Name = LGuns, Hidden = false, Cutaway = false, Alpha = 0.24f });
        Emit(new LayerDef { Name = LBay, Hidden = false, Cutaway = false, Alpha = 0.24f });
        sb.AppendLine();

        // -------------------------------------------------------------------------
        // A. ARTICULATED SUB-MODELS (OPEN/CLOSE CANOPY & NOSE-GEAR BAY DOORS!)
        // -------------------------------------------------------------------------
        EmitCanopySubmodel(sb, LCockpit, ref totalCount);
        EmitNoseBayDoorSubmodel(sb, "nose_gear_door_L", LBay, side:  1.0, ref totalCount);
        EmitNoseBayDoorSubmodel(sb, "nose_gear_door_R", LBay, side: -1.0, ref totalCount);

        var geom = new List<GeometryElement>();

        // -------------------------------------------------------------------------
        // B. 10-STATION STEALTH-CHINED AERODYNAMIC FUSELAGE SKIN LOFT
        //    (With Real Cutouts for Cockpit Tub & Forward Nose Wheel Well!)
        // -------------------------------------------------------------------------
        var rings = new Vec3[Stations.Length][];
        for (int s = 0; s < Stations.Length; s++)
            rings[s] = EvalRing(Stations[s]);

        for (int s = 0; s < Stations.Length - 1; s++)
        {
            var rA = rings[s];
            var rB = rings[s + 1];
            double vA = Stations[s].V;
            double vB = Stations[s + 1].V;

            bool isCockpitSpan = (s == 3 || s == 4); // Z = -0.35 -> -2.95
            bool isNoseBaySpan = (s == 2 || s == 3); // Z = +1.10 -> -0.95

            for (int i = 0; i < RingShape.Length; i++)
            {
                int next = (i + 1) % RingShape.Length;

                // Omit top cockpit hatch segments (11->0 and 0->1) so the recessed glass cockpit is truly open!
                if (isCockpitSpan && (i == 0 || i == 11))
                    continue;

                // Omit ventral nose-bay belly segments (5->6 and 6->7) so the forward wheel well truly opens!
                if (isNoseBaySpan && (i == 5 || i == 6))
                    continue;

                bool isBelly = (i >= 4 && i <= 7);
                string mat = isBelly ? "pb_belly_olive" : "pb_armor_sage";
                double u0 = RingShape[i].U;
                double u1 = RingShape[next].U;
                if (next == 0) u1 = 0.500;
                if (i == 6) { u0 = 1.000; }

                // Outward-facing CCW quad for a.Z > b.Z: (rA[i], rB[i], rB[next], rA[next])!
                geom.Add(new QuadElement
                {
                    Material = mat, Layer = L,
                    P1 = rA[i], P2 = rB[i], P3 = rB[next], P4 = rA[next],
                    HasExplicitUv = true,
                    Uv1 = new Vec2(u0, vA), Uv2 = new Vec2(u0, vB), Uv3 = new Vec2(u1, vB), Uv4 = new Vec2(u1, vA)
                });
            }
        }

        // Pointed Nose Tip Cap & Supersonic Pitot-Static Sensor Probe (NO nose cannons!)
        Vec3 noseApex = new(0, -0.27, 3.34);
        for (int i = 0; i < RingShape.Length; i++)
        {
            int next = (i + 1) % RingShape.Length;
            geom.Add(new TriElement { Material = "pb_gunmetal", Layer = L, P1 = noseApex, P2 = rings[0][i], P3 = rings[0][next] });
        }
        geom.Add(new CylElement { Material = "pb_titanium", Layer = L, Position = new Vec3(0, -0.27, 3.56), Radius = 0.016, Length = 0.46, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });

        // -------------------------------------------------------------------------
        // C. AERODYNAMIC LOWER-NOSE EOTS & INTERNAL SENSOR BULGE (F-35 STYLE!)
        // -------------------------------------------------------------------------
        // Sculpted chin sensor pod housing AESA/EOTS targeting optics beneath the sleek nose (Z = +1.18 -> +2.42)
        geom.Add(new BoxElement   { Material = "pb_olive_solid",   Layer = L, Position = new Vec3(0, -0.74, 1.72), Size = new Vec3(0.46, 0.24, 0.86) });
        geom.Add(new WedgeElement { Material = "pb_gunmetal",      Layer = L, Position = new Vec3(0, -0.74, 2.34), Size = new Vec3(0.42, 0.22, 0.40) });
        geom.Add(new WedgeElement { Material = "pb_olive_solid",   Layer = L, Position = new Vec3(0, -0.74, 1.16), Size = new Vec3(0.44, 0.22, 0.28), RotationDeg = new Vec3(0, 180, 0) });
        // Faceted sapphire EOTS optical diamond prism + glowing cyan laser targeting aperture
        geom.Add(new BoxElement   { Material = "pb_eots_sapphire", Layer = L, Position = new Vec3(0, -0.85, 2.02), Size = new Vec3(0.28, 0.14, 0.34), RotationDeg = new Vec3(18, 0, 0) });
        geom.Add(new BoxElement   { Material = "pb_eots_glow",     Layer = L, Position = new Vec3(0, -0.88, 2.16), Size = new Vec3(0.14, 0.07, 0.08), RotationDeg = new Vec3(18, 0, 0) });

        // -------------------------------------------------------------------------
        // D. RECESSED HIGH-DETAIL GLASS COCKPIT TUB (MFDs, HUD, HOTAS & EJECTION SEAT!)
        // -------------------------------------------------------------------------
        double sillY = 0.50;
        double tubFloorY = -0.66;
        double tubW = 0.48;
        // Cockpit floor & side walls (all inward-facing!)
        geom.Add(new BoxElement { Material = "pb_cockpit_dark", Layer = LCockpit, Position = new Vec3( 0.00, tubFloorY, -1.65), Size = new Vec3(1.06, 0.08, 2.66) });
        geom.Add(new BoxElement { Material = "pb_cockpit_dark", Layer = LCockpit, Position = new Vec3(-0.52, -0.08, -1.65), Size = new Vec3(0.08, 1.18, 2.62) });
        geom.Add(new BoxElement { Material = "pb_cockpit_dark", Layer = LCockpit, Position = new Vec3( 0.52, -0.08, -1.65), Size = new Vec3(0.08, 1.18, 2.62) });
        geom.Add(new BoxElement { Material = "pb_cockpit_dark", Layer = LCockpit, Position = new Vec3( 0.00, -0.05, -2.96), Size = new Vec3(1.06, 1.24, 0.10) });
        geom.Add(new BoxElement { Material = "pb_cockpit_dark", Layer = LCockpit, Position = new Vec3( 0.00, -0.08, -0.34), Size = new Vec3(1.02, 1.16, 0.10) });

        // Titanium beveled cockpit sill rails
        foreach (double sx in new[] { -tubW, tubW })
            geom.Add(new BoxElement { Material = "pb_gunmetal", Layer = LCockpit, Position = new Vec3(sx, sillY, -1.65), Size = new Vec3(0.11, 0.08, 2.68) });

        // Sloped Illuminated Multi-Function Display (MFD) Glass Avionics Dash + Coaming Glareshield!
        geom.Add(new BoxElement { Material = "pb_cockpit_dark", Layer = LCockpit, Position = new Vec3(0, 0.44, -0.56), Size = new Vec3(0.92, 0.14, 0.46) });
        // Aft-facing textured glass avionics display quad (normal faces -Z toward pilot!)
        geom.Add(new QuadElement
        {
            Material = "pb_avionics_lit", Layer = LCockpit,
            P1 = new Vec3(-0.42, -0.10, -0.78), P2 = new Vec3( 0.42, -0.10, -0.78),
            P3 = new Vec3( 0.42,  0.42, -0.64), P4 = new Vec3(-0.42,  0.42, -0.64),
            HasExplicitUv = true, Uv1 = new(0, 0), Uv2 = new(1, 0), Uv3 = new(1, 1), Uv4 = new(0, 1)
        });
        // Glowing Emerald Holographic HUD Combiner Glass + Projector Lens
        geom.Add(new BoxElement { Material = "pb_gunmetal",  Layer = LCockpit, Position = new Vec3(0, 0.52, -0.66), Size = new Vec3(0.28, 0.06, 0.22) });
        geom.Add(new BoxElement { Material = "pb_hud_glass", Layer = LCockpit, Position = new Vec3(0, 0.68, -0.68), Size = new Vec3(0.24, 0.26, 0.025), RotationDeg = new Vec3(26, 0, 0) });

        // Side Avionics Consoles (backlit switch panels + left throttle quadrant + right HOTAS stick!)
        foreach (double sx in new[] { -0.38, 0.38 })
        {
            geom.Add(new BoxElement { Material = "pb_cockpit_dark", Layer = LCockpit, Position = new Vec3(sx, -0.26, -1.62), Size = new Vec3(0.22, 0.36, 1.85) });
            geom.Add(new QuadElement
            {
                Material = "pb_avionics_lit", Layer = LCockpit,
                P1 = new Vec3(sx - 0.09, -0.07, -0.82), P2 = new Vec3(sx - 0.09, -0.07, -2.35),
                P3 = new Vec3(sx + 0.09, -0.07, -2.35), P4 = new Vec3(sx + 0.09, -0.07, -0.82),
                HasExplicitUv = true, Uv1 = new(0, 0), Uv2 = new(1, 0), Uv3 = new(1, 0.42), Uv4 = new(0, 0.42)
            });
        }
        // Right-hand sidestick HOTAS & Left-hand fighter throttle grip
        geom.Add(new CylElement { Material = "pb_gunmetal", Layer = LCockpit, Position = new Vec3(-0.36, 0.06, -1.38), Radius = 0.024, Length = 0.22, Segments = 10, RotationDeg = new Vec3(-12, 0, 0) });
        geom.Add(new BoxElement { Material = "pb_gunmetal", Layer = LCockpit, Position = new Vec3( 0.36, 0.04, -1.42), Size = new Vec3(0.12, 0.07, 0.14) });

        // Armored Zero-Zero Ejection Seat Frame, Headrest & Yellow/Black Ejection Handles (tucked cleanly under sleeker canopy)
        geom.Add(new BoxElement { Material = "pb_gunmetal",   Layer = LCockpit, Position = new Vec3(0,  0.08, -2.48), Size = new Vec3(0.52, 1.24, 0.16), RotationDeg = new Vec3(-14, 0, 0) });
        geom.Add(new BoxElement { Material = "pb_olive_solid",Layer = LCockpit, Position = new Vec3(0,  0.66, -2.50), Size = new Vec3(0.36, 0.28, 0.18), RotationDeg = new Vec3(-12, 0, 0) });
        geom.Add(new BoxElement { Material = "pb_ochre_trim", Layer = LCockpit, Position = new Vec3(0,  0.82, -2.50), Size = new Vec3(0.24, 0.045, 0.09) }); // Ejection chute header
        geom.Add(new BoxElement { Material = "pb_titanium",   Layer = LCockpit, Position = new Vec3(-0.20, 0.08, -2.54), Size = new Vec3(0.055, 1.16, 0.055), RotationDeg = new Vec3(-14, 0, 0) });
        geom.Add(new BoxElement { Material = "pb_titanium",   Layer = LCockpit, Position = new Vec3( 0.20, 0.08, -2.54), Size = new Vec3(0.055, 1.16, 0.055), RotationDeg = new Vec3(-14, 0, 0) });

        // Hydraulic Canopy Lift Actuator Strut (connects fixed aft fuselage anchor cleanly to opened canopy arch!)
        if (parkedMode)
        {
            Vec3 pBase = CanopyActuatorBaseLocal;
            Vec3 pTop = CanopyHingeLocal + Mat4.RotationX(CanopyOpenAngleDeg).TransformDirection(CanopyActuatorRoofCanopyLocal);
            Vec3 d = pTop - pBase;
            double pitchDeg = System.Math.Atan2(d.Z, d.Y) * 180.0 / System.Math.PI;
            geom.Add(new CylElement { Material = "pb_chrome", Layer = LCockpit, Position = (pBase + pTop) * 0.5, Radius = 0.024, Length = d.Length, Segments = 10, RotationDeg = new Vec3(pitchDeg, 0, 0) });
        }

        // Fixed Front Windscreen Assembly (stays anchored to fuselage ahead of HUD while main canopy hinges open!)
        AddFixedFrontWindscreen(geom, LCockpit);

        // -------------------------------------------------------------------------
        // E. REAL RECESSED FORWARD NOSE WHEEL WELL (Z = -0.95 -> +1.10)
        // -------------------------------------------------------------------------
        double bayW = 0.39;
        double bayCeilY = -0.18;
        double bayBotY  = -0.80;
        // Ceiling facing DOWN (-Y into bay)
        geom.Add(new QuadElement
        {
            Material = "pb_bay_primer", Layer = LBay,
            P1 = new Vec3(-bayW, bayCeilY,  1.10), P2 = new Vec3(-bayW, bayCeilY, -0.95),
            P3 = new Vec3( bayW, bayCeilY, -0.95), P4 = new Vec3( bayW, bayCeilY,  1.10),
            HasExplicitUv = true, Uv1 = new(0, 1), Uv2 = new(0, 0), Uv3 = new(1, 0), Uv4 = new(1, 1)
        });
        // 4 Inward-facing bay bulkheads
        AddQuadUv(geom, "pb_bay_primer", LBay, new(-bayW, bayBotY, 1.10), new( bayW, bayBotY, 1.10), new( bayW, bayCeilY, 1.10), new(-bayW, bayCeilY, 1.10)); // Fwd (-Z)
        AddQuadUv(geom, "pb_bay_primer", LBay, new( bayW, bayBotY,-0.95), new(-bayW, bayBotY,-0.95), new(-bayW, bayCeilY,-0.95), new( bayW, bayCeilY,-0.95)); // Aft (+Z)
        AddQuadUv(geom, "pb_bay_primer", LBay, new(-bayW, bayBotY,-0.95), new(-bayW, bayBotY, 1.10), new(-bayW, bayCeilY, 1.10), new(-bayW, bayCeilY,-0.95)); // Right wall (+X)
        AddQuadUv(geom, "pb_bay_primer", LBay, new( bayW, bayBotY, 1.10), new( bayW, bayBotY,-0.95), new( bayW, bayCeilY,-0.95), new( bayW, bayCeilY, 1.10)); // Left wall (-X)
        // Internal hydraulic accumulator & lines inside nose well
        geom.Add(new CylElement { Material = "pb_hydro_red", Layer = LBay, Position = new Vec3(-0.26, -0.28, -0.35), Radius = 0.042, Length = 0.42, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
        geom.Add(new CylElement { Material = "pb_copper",    Layer = LBay, Position = new Vec3( 0.28, -0.25,  0.10), Radius = 0.014, Length = 1.65, Segments = 8,  RotationDeg = new Vec3(90, 0, 0) });

        // -------------------------------------------------------------------------
        // F. AERODYNAMIC CHEEK CANARDS FORWARD OF ENGINE INTAKES (ZERO COLLISION!)
        // -------------------------------------------------------------------------
        foreach (double side in new[] { -1.0, 1.0 })
        {
            // Machined titanium rotary canard spindle boss tucked cleanly into cockpit-flank chine ahead of DSI intake (Z_intake = -2.20)
            geom.Add(new CylElement { Material = "pb_titanium", Layer = L, Position = new Vec3(side * 0.98, -0.18, -0.92), Radius = 0.105, Length = 0.22, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
            // Razor-beveled supersonic diamond-airfoil aerodynamic canard blade (trailing edge at -1.85m, clear of intake lip at -2.20m!)
            AddCanardBlade(
                geom, "pb_canard_sage", L, side,
                xRoot: 0.92, xTip: 2.30,
                yRoot: -0.18, yTip: -0.32,
                zRootLead:  0.10, zRootTrail: -1.85,
                zTipLead:  -0.82, zTipTrail:  -1.68,
                rootHalfThick: 0.072, tipHalfThick: 0.022);
        }

        // -------------------------------------------------------------------------
        // G. FUSELAGE-INTEGRATED STEALTH DSI JET AIR INTAKES (BOTH FLANKS!)
        // -------------------------------------------------------------------------
        foreach (double side in new[] { -1.0, 1.0 })
        {
            // Sculpted stealth caret air-intake nacelle seamlessly blended along fuselage side (Z = -5.65 -> -2.20)
            EmitStealthIntake(geom, side, L);
        }

        // -------------------------------------------------------------------------
        // H. TWIN EYE-CATCHING GAU-20 / M61A1 VULCAN 6-BARREL ROTARY CANNONS!
        //    (Prominently mounted on dorsal-lateral shoulders behind the cockpit!)
        // -------------------------------------------------------------------------
        foreach (double side in new[] { -1.0, 1.0 })
        {
            EmitGau20RotaryCannon(geom, side, LGuns);
        }

        // -------------------------------------------------------------------------
        // I. SIZED-UP, 20-DEG OUTWARD-CANTED, FORWARD-SWEPT TWIN AERODYNAMIC TAIL FINS!
        // -------------------------------------------------------------------------
        foreach (double side in new[] { -1.0, 1.0 })
        {
            EmitCantedForwardSweptTailFin(geom, side, L);
        }

        // -------------------------------------------------------------------------
        // J. AFT 16-PETAL FEATHERED VECTORING AFTERBURNER NOZZLE & RICH GREEBLING
        // -------------------------------------------------------------------------
        Vec3 nozCenter = new(0, 0.10, -9.55);
        // Outer dark graphite convergent nozzle shroud collar
        geom.Add(new CylElement { Material = "pb_gunmetal", Layer = L, Position = nozCenter + new Vec3(0, 0, -0.18), Radius = 0.72, Length = 0.36, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });
        geom.Add(new CylElement { Material = "pb_copper",   Layer = L, Position = nozCenter + new Vec3(0, 0, -0.34), Radius = 0.68, Length = 0.06, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });
        // 16 Overlapping Sculpted Titanium Turkey-Feather Vectoring Exhaust Petals!
        for (int p = 0; p < 16; p++)
        {
            double ang = p * (System.Math.PI * 2.0 / 16.0);
            double deg = p * (360.0 / 16.0);
            double rMid = 0.61;
            string pMat = (p % 2 == 0) ? "pb_titanium" : "pb_gunmetal";
            geom.Add(new BoxElement
            {
                Material = pMat, Layer = L,
                Position = nozCenter + new Vec3(System.Math.Cos(ang) * rMid, System.Math.Sin(ang) * rMid, -0.62),
                Size = new Vec3(0.055, 0.24, 0.62),
                RotationDeg = new Vec3(0, 0, deg)
            });
        }
        // Incandescent Afterburner Mach Core Disk + Film Studio Exhaust Socket!
        geom.Add(new CylElement { Material = "pb_afterburner", Layer = L, Position = nozCenter + new Vec3(0, 0, -0.82), Radius = 0.56, Length = 0.08, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });
        geom.Add(new PtElement  { Name = "piranha_exhaust",    Layer = L, Position = nozCenter + new Vec3(0, 0, -0.96) });

        // Dorsal Conformal Avionics Spine, Aerial Refueling Hatch, Bleed Louvers & Wing-Fold Saddles
        geom.Add(new BoxElement   { Material = "pb_olive_solid", Layer = L, Position = new Vec3(0, 0.90, -5.85), Size = new Vec3(0.68, 0.22, 4.95) });
        geom.Add(new WedgeElement { Material = "pb_olive_solid", Layer = L, Position = new Vec3(0, 0.90, -3.14), Size = new Vec3(0.64, 0.20, 0.52) });
        geom.Add(new WedgeElement { Material = "pb_gunmetal",    Layer = L, Position = new Vec3(0, 0.90, -8.56), Size = new Vec3(0.64, 0.20, 0.48), RotationDeg = new Vec3(0, 180, 0) });
        // Aerial refueling slipway hatch + ochre surround
        geom.Add(new BoxElement   { Material = "pb_ochre_trim",  Layer = L, Position = new Vec3(0, 1.02, -4.75), Size = new Vec3(0.32, 0.025, 0.58) });
        geom.Add(new BoxElement   { Material = "pb_gunmetal",    Layer = L, Position = new Vec3(0, 1.03, -4.75), Size = new Vec3(0.22, 0.025, 0.44) });
        // Dorsal twin engine-bay heat-exchanger exhaust louvers (Z = -7.65 .. -6.45)
        for (int s = 0; s < 6; s++)
            geom.Add(new BoxElement { Material = "pb_titanium", Layer = L, Position = new Vec3(0, 1.02, -6.55 - s * 0.22), Size = new Vec3(0.52, 0.03, 0.10), RotationDeg = new Vec3(22, 0, 0) });
        // Heavy Titanium Wing-Fold Receiver Saddles meeting Piranha_Wing_Left/Right at (±1.185, +0.84, -6.75)
        foreach (double side in new[] { -1.0, 1.0 })
        {
            geom.Add(new BoxElement { Material = "pb_gunmetal", Layer = L, Position = new Vec3(side * 1.12, 0.78, -6.75), Size = new Vec3(0.26, 0.28, 3.20) });
            geom.Add(new BoxElement { Material = "pb_ochre_trim", Layer = L, Position = new Vec3(side * 1.06, 0.92, -6.75), Size = new Vec3(0.10, 0.03, 2.80) });
            // Ventral twin supersonic directional stability strakes beneath aft engine bay
            geom.Add(new BoxElement { Material = "pb_gunmetal", Layer = L, Position = new Vec3(side * 0.62, -0.78, -7.85), Size = new Vec3(0.04, 0.28, 2.15), RotationDeg = new Vec3(0, 0, side * 14) });
        }
        // Dorsal IFF blade antenna & ventral UHF blade antenna
        geom.Add(new BoxElement { Material = "pb_gunmetal", Layer = L, Position = new Vec3(0,  1.14, -3.75), Size = new Vec3(0.03, 0.24, 0.30), RotationDeg = new Vec3(-22, 0, 0) });
        geom.Add(new BoxElement { Material = "pb_gunmetal", Layer = L, Position = new Vec3(0, -0.92, -3.45), Size = new Vec3(0.03, 0.22, 0.26), RotationDeg = new Vec3( 24, 0, 0) });

        foreach (var el in geom) Emit(el);
        sb.AppendLine();

        // -------------------------------------------------------------------------
        // K. INSTANTIATE ARTICULATED CANOPY, NOSE BAY DOORS & NOSE GEAR SUB-MODEL!
        // -------------------------------------------------------------------------
        // Canopy rotates around +X at aft hinge (0, +0.66, -3.05): 0 deg = closed, CanopyOpenAngleDeg = hinged UP open!
        double canopyAngle = parkedMode ? CanopyOpenAngleDeg : 0.0;
        Emit(new RefElement { Target = "#piranha_canopy", Position = CanopyHingeLocal, RotationDeg = new Vec3(canopyAngle, 0, 0), Layer = LCockpit });

        // Twin longitudinal clamshell nose-gear bay doors hinged along X = ±0.39, Y = -0.80, Z = +0.08
        // Right-hand rule around +Z: Left (+X) door opens DOWNWARD with -88 deg; Right (-X) door opens DOWNWARD with +88 deg!
        double doorAngleL = parkedMode ? -88.0 : 0.0;
        double doorAngleR = parkedMode ?  88.0 : 0.0;
        Emit(new RefElement { Target = "#nose_gear_door_L", Position = new Vec3( 0.39, -0.80, 0.08), RotationDeg = new Vec3(0, 0, doorAngleL), Layer = LBay });
        Emit(new RefElement { Target = "#nose_gear_door_R", Position = new Vec3(-0.39, -0.80, 0.08), RotationDeg = new Vec3(0, 0, doorAngleR), Layer = LBay });

        // Standalone Retractable Nose Landing Gear Sub-Model REF
        string noseGearFile = parkedMode ? NoseGearExtendedFileName : NoseGearRetractedFileName;
        Emit(new RefElement { Target = noseGearFile, Position = NoseGearMountLocal, RotationDeg = Vec3.Zero, Layer = LBay });

        return (sb.ToString(), totalCount);
    }

    // =========================================================================
    // SUBSYSTEM GEOMETRY BUILDERS
    // =========================================================================

    private static Vec3[] EvalRing(BodyStation st)
    {
        var ring = new Vec3[RingShape.Length];
        for (int i = 0; i < RingShape.Length; i++)
        {
            double x = RingShape[i].Fx * st.HalfW;
            double fy = RingShape[i].FyMode;
            double y = fy >= 0
                ? st.ChineY + (st.TopY - st.ChineY) * fy
                : st.ChineY + (st.ChineY - st.BotY) * fy;
            ring[i] = new Vec3(x, y, st.Z);
        }
        return ring;
    }

    // Shared canopy loft rings (iz = 0 front tip -> iz = 2 fixed windscreen bow -> iz = 8 aft hinge)
    private const int CanopySegZ = 8;
    private const int CanopyArcPts = 8;
    private const int WindscreenSplitIdx = 2; // iz 0..2 fixed on fuselage; iz 2..8 hinges open!

    private static Vec3[][] BuildCanopyRings(Vec3 offset)
    {
        var rings = new Vec3[CanopySegZ + 1][];
        for (int iz = 0; iz <= CanopySegZ; iz++)
        {
            double t = iz / (double)CanopySegZ; // 0 = front tip (+2.85), 1 = aft hinge (0.00)
            double z = 2.85 * (1.0 - t);
            double wf = System.Math.Sin(System.Math.PI * System.Math.Pow(t, 0.78));
            double hf = System.Math.Sin(System.Math.PI * System.Math.Pow(t, 0.95));
            if (iz == 0) { wf = 0.0; hf = 0.0; }
            else if (iz == CanopySegZ) { wf = 0.14; hf = 0.05; }

            double rw = 0.54 * wf;
            double rh = 0.52 * hf;
            double sillDrop = -0.14 * (1.0 - t);

            rings[iz] = new Vec3[CanopyArcPts + 1];
            for (int ia = 0; ia <= CanopyArcPts; ia++)
            {
                double a = System.Math.PI * (1.0 - ia / (double)CanopyArcPts);
                rings[iz][ia] = offset + new Vec3(System.Math.Cos(a) * rw, sillDrop + System.Math.Sin(a) * rh, z);
            }
        }
        return rings;
    }

    private static void EmitCanopyArchFrame(List<GeometryElement> g, Vec3[] ring, string layer)
    {
        for (int ia = 0; ia < CanopyArcPts; ia++)
        {
            Vec3 mid = (ring[ia] + ring[ia + 1]) * 0.5 + new Vec3(0, 0.008, 0);
            double len = (ring[ia + 1] - ring[ia]).Length;
            double angZ = System.Math.Atan2(ring[ia + 1].Y - ring[ia].Y, ring[ia + 1].X - ring[ia].X) * 180.0 / System.Math.PI;
            g.Add(new BoxElement { Material = "pb_gunmetal", Layer = layer, Position = mid, Size = new Vec3(len + 0.015, 0.036, 0.052), RotationDeg = new Vec3(0, 0, angZ) });
        }
    }

    private static void EmitConformalSillRail(List<GeometryElement> g, Vec3[][] rings, int startIz, int endIz, string layer)
    {
        foreach (int ia in new[] { 0, CanopyArcPts })
        {
            for (int iz = startIz; iz < endIz; iz++)
            {
                Vec3 p0 = rings[iz][ia];
                Vec3 p1 = rings[iz + 1][ia];
                Vec3 mid = (p0 + p1) * 0.5;
                Vec3 seg = p0 - p1; // +Z direction along sill
                double len = seg.Length;
                if (len < 1e-5) continue;
                Vec3 dir = seg / len;
                double pitchDeg = System.Math.Asin(-System.Math.Clamp(dir.Y, -1.0, 1.0)) * 180.0 / System.Math.PI;
                double yawDeg = System.Math.Atan2(dir.X, dir.Z) * 180.0 / System.Math.PI;
                g.Add(new BoxElement
                {
                    Material = "pb_gunmetal",
                    Layer = layer,
                    Position = mid,
                    Size = new Vec3(0.046, 0.052, len + 0.02),
                    RotationDeg = new Vec3(pitchDeg, yawDeg, 0)
                });
            }
        }
    }

    /// <summary>
    /// Fixed forward fighter windscreen (stations 0..2) permanently attached to the fuselage over the HUD,
    /// complete with conformal gunmetal sill rails and windscreen bow arch so the canopy seals flush against it!
    /// </summary>
    private static void AddFixedFrontWindscreen(List<GeometryElement> g, string layer)
    {
        var rings = BuildCanopyRings(CanopyHingeLocal);
        for (int iz = 0; iz < WindscreenSplitIdx; iz++)
        {
            for (int ia = 0; ia < CanopyArcPts; ia++)
            {
                if (iz == 0)
                {
                    g.Add(new TriElement
                    {
                        Material = "pb_canopy_glass", Layer = layer,
                        P1 = rings[0][0], P2 = rings[1][ia + 1], P3 = rings[1][ia]
                    });
                }
                else
                {
                    g.Add(new QuadElement
                    {
                        Material = "pb_canopy_glass", Layer = layer,
                        P1 = rings[iz][ia], P2 = rings[iz][ia + 1],
                        P3 = rings[iz + 1][ia + 1], P4 = rings[iz + 1][ia]
                    });
                }
            }
        }
        // Fixed front windscreen bow arch, conformal windscreen coaming rails & joined nose-apex cap
        EmitCanopyArchFrame(g, rings[WindscreenSplitIdx], layer);
        EmitConformalSillRail(g, rings, 0, WindscreenSplitIdx, layer);
        g.Add(new BoxElement
        {
            Material = "pb_gunmetal",
            Layer = layer,
            Position = rings[0][0] + new Vec3(0, 0.002, -0.015),
            Size = new Vec3(0.068, 0.052, 0.09)
        });
    }

    /// <summary>
    /// Articulated main fighter bubble canopy sub-model (stations 2..8) pivoted at its aft hinge `(0, 0, 0)`
    /// so negative X-rotation hinges it cleanly UP open while the front windscreen remains fixed!
    /// </summary>
    private static void EmitCanopySubmodel(StringBuilder sb, string layer, ref int totalCount)
    {
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelBegin { Name = "piranha_canopy" }));
        var g = new List<GeometryElement>();
        var rings = BuildCanopyRings(Vec3.Zero);

        // Loft transparent crystal-tinted main bubble glass (stations 2..7) + armored aft fairing collar (station 7..8)
        for (int iz = WindscreenSplitIdx; iz < CanopySegZ; iz++)
        {
            string mat = (iz == CanopySegZ - 1) ? "pb_olive_solid" : "pb_canopy_glass";
            for (int ia = 0; ia < CanopyArcPts; ia++)
            {
                g.Add(new QuadElement
                {
                    Material = mat, Layer = layer,
                    P1 = rings[iz][ia], P2 = rings[iz][ia + 1],
                    P3 = rings[iz + 1][ia + 1], P4 = rings[iz + 1][ia]
                });
            }
        }

        // Conformal Gunmetal Canopy Sill Frame Rails & canopy bow arches
        EmitConformalSillRail(g, rings, WindscreenSplitIdx, CanopySegZ, layer);
        EmitCanopyArchFrame(g, rings[WindscreenSplitIdx], layer);
        EmitCanopyArchFrame(g, rings[6], layer);

        foreach (var el in g) { sb.AppendLine("  " + TdcadSerializer.SerializeElement(el)); totalCount++; }
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelEnd()));
        sb.AppendLine();
    }

    private static void EmitNoseBayDoorSubmodel(StringBuilder sb, string name, string layer, double side, ref int totalCount)
    {
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelBegin { Name = name }));
        var g = new List<GeometryElement>();
        // Hinged along X = 0 (outer edge), extends inward to X = -side * 0.39, Z = -1.02 .. +1.02
        double xIn = -side * 0.39;
        double xMid = -side * 0.195;
        g.Add(new BoxElement { Material = "pb_belly_olive", Layer = layer, Position = new Vec3(xMid, -0.015, 0.0), Size = new Vec3(0.39, 0.030, 2.02) });
        g.Add(new BoxElement { Material = "pb_bay_primer",  Layer = layer, Position = new Vec3(xMid,  0.014, 0.0), Size = new Vec3(0.35, 0.020, 1.94) });
        g.Add(new BoxElement { Material = "pb_ochre_trim",  Layer = layer, Position = new Vec3(xIn + side * 0.03, 0.022, 0.0), Size = new Vec3(0.04, 0.015, 1.80) });
        foreach (double hz in new[] { -0.72, 0.0, 0.72 })
            g.Add(new CylElement { Material = "pb_titanium", Layer = layer, Position = new Vec3(0, 0.0, hz), Radius = 0.022, Length = 0.14, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });

        foreach (var el in g) { sb.AppendLine("  " + TdcadSerializer.SerializeElement(el)); totalCount++; }
        sb.AppendLine(TdcadSerializer.SerializeElement(new SubmodelEnd()));
        sb.AppendLine();
    }

    /// <summary>
    /// Sculpted stealth DSI (Diverterless Supersonic Inlet) fuselage-integrated side air intake
    /// with forward-swept caret cowl lip, compression bump, deep shadowed duct, and radar-blocker vanes.
    /// </summary>
    private static void EmitStealthIntake(List<GeometryElement> g, double side, string layer)
    {
        // Intake spans Z = -5.75 (blended into aft flank) -> -2.25 (caret inlet lip), X = side * (1.02 -> 1.62)
        double xIn  = side * 1.00;
        double xOut = side * 1.62;
        double xAft = side * 1.18;

        // Top cowl roof (swept forward at lip!)
        Vec3 tInFwd  = new(xIn,  0.34, -2.20);
        Vec3 tOutFwd = new(xOut, 0.24, -2.62);
        Vec3 tOutAft = new(xAft, 0.26, -5.70);
        Vec3 tInAft  = new(xIn,  0.38, -5.70);
        AddOrientedPairQuad(g, "pb_armor_sage", layer, side, isUpper: true, tInFwd, tOutFwd, tOutAft, tInAft);

        // Bottom cowl floor
        Vec3 bInFwd  = new(xIn,  -0.44, -2.42);
        Vec3 bOutFwd = new(xOut, -0.40, -2.84);
        Vec3 bOutAft = new(xAft, -0.46, -5.70);
        Vec3 bInAft  = new(xIn,  -0.52, -5.70);
        AddOrientedPairQuad(g, "pb_belly_olive", layer, side, isUpper: false, bInFwd, bOutFwd, bOutAft, bInAft);

        // Outer stealth-canted intake side wall + tapered aft blend into fuselage flank
        bool flipOut = side < 0;
        AddQuadUv(g, "pb_armor_sage", layer, bOutFwd, bOutAft, tOutAft, tOutFwd, flip: flipOut);
        // Dark gunmetal intake caret lip trim + red/ochre "DANGER INTAKE" chevron stripe on outer cowl
        g.Add(new BoxElement   { Material = "pb_gunmetal",   Layer = layer, Position = new Vec3(side * 1.56, -0.08, -2.68), Size = new Vec3(0.07, 0.62, 0.14), RotationDeg = new Vec3(-14, side * 14, 0) });
        g.Add(new WedgeElement { Material = "pb_olive_solid",Layer = layer, Position = new Vec3(side * 1.18, -0.08, -5.92), Size = new Vec3(0.28, 0.62, 0.56), RotationDeg = new Vec3(0, 180, 0) });
        g.Add(new BoxElement   { Material = "pb_hydro_red",  Layer = layer, Position = new Vec3(side * 1.53, -0.06, -3.12), Size = new Vec3(0.04, 0.28, 0.14), RotationDeg = new Vec3(0, side * 8, 0) });
        g.Add(new BoxElement   { Material = "pb_ochre_trim", Layer = layer, Position = new Vec3(side * 1.53, -0.06, -3.32), Size = new Vec3(0.04, 0.28, 0.12), RotationDeg = new Vec3(0, side * 8, 0) });

        // Recessed dark intake throat opening + machined titanium DSI compression bump & 3 angled radar-blocker vanes!
        AddQuadUv(g, "pb_dark_intake", layer, bInFwd, bOutFwd, tOutFwd, tInFwd, flip: side < 0);
        // Raised DSI diverter compression bump hugging fuselage flank right inside inlet mouth
        g.Add(new CylElement { Material = "pb_olive_solid", Layer = layer, Position = new Vec3(side * 1.08, -0.06, -2.54), Radius = 0.22, Length = 0.72, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        for (int v = -1; v <= 1; v++)
            g.Add(new BoxElement { Material = "pb_titanium", Layer = layer, Position = new Vec3(side * 1.32, -0.08 + v * 0.16, -2.72), Size = new Vec3(0.46, 0.025, 0.34), RotationDeg = new Vec3(0, side * 14, 0) });
    }

    /// <summary>
    /// Eye-catching twin dorsal-shoulder 6-barrel **GAU-20 / M61A1 Vulcan** rotary cannon pod behind cockpit!
    /// Includes sculpted armored gun-bay blister, cooling gas vents, ammo hazard stripe, 6 true rotary
    /// Gatling barrels, 3 perforated titanium barrel clamps, copper heat-tint tips &amp; VFX muzzle socket.
    /// </summary>
    private static void EmitGau20RotaryCannon(List<GeometryElement> g, double side, string layer)
    {
        double gx = side * 0.88;
        double gy = 0.62;

        // 1. Sculpted Armored Conformal Gun-Bay Blister & Cooling Gas-Vent Louvers (Z = -5.15 -> -3.10)
        g.Add(new BoxElement   { Material = "pb_olive_solid", Layer = layer, Position = new Vec3(gx, gy, -4.12), Size = new Vec3(0.38, 0.34, 1.92) });
        g.Add(new WedgeElement { Material = "pb_olive_solid", Layer = layer, Position = new Vec3(gx, gy, -5.28), Size = new Vec3(0.36, 0.32, 0.44), RotationDeg = new Vec3(0, 180, 0) });
        g.Add(new WedgeElement { Material = "pb_gunmetal",    Layer = layer, Position = new Vec3(gx, gy + 0.02, -3.02), Size = new Vec3(0.34, 0.28, 0.32) });
        // Distinct ochre-gold ordnance access stripe & cooling purge vents on gun blister
        g.Add(new BoxElement   { Material = "pb_ochre_trim",  Layer = layer, Position = new Vec3(gx + side * 0.19, gy + 0.04, -4.10), Size = new Vec3(0.03, 0.10, 1.55) });
        for (int v = 0; v < 4; v++)
            g.Add(new BoxElement { Material = "pb_gunmetal",  Layer = layer, Position = new Vec3(gx, gy + 0.18, -3.55 - v * 0.26), Size = new Vec3(0.24, 0.03, 0.12), RotationDeg = new Vec3(18, 0, 0) });

        // 2. Heavy Machined Rotary Breech Collar & Brass/Copper Recoil Jacket (Z = -3.18 -> -2.85)
        g.Add(new CylElement { Material = "pb_gunmetal", Layer = layer, Position = new Vec3(gx, gy, -3.04), Radius = 0.135, Length = 0.32, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "pb_copper",   Layer = layer, Position = new Vec3(gx, gy, -2.86), Radius = 0.118, Length = 0.12, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });

        // 3. True 6-Barrel Clustered Rotary Gatling Barrel Assembly (Z = -2.84 -> -1.58, 1.26m exposed!)
        const int barrels = 6;
        double clusterR = 0.068;
        // Central chrome drive rotor spindle
        g.Add(new CylElement { Material = "pb_chrome", Layer = layer, Position = new Vec3(gx, gy, -2.28), Radius = 0.028, Length = 1.16, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
        for (int b = 0; b < barrels; b++)
        {
            double ang = b * (System.Math.PI * 2.0 / barrels);
            double bx = gx + System.Math.Cos(ang) * clusterR;
            double by = gy + System.Math.Sin(ang) * clusterR;
            // Main polished cannon-steel barrel
            g.Add(new CylElement { Material = "pb_cannon_steel", Layer = layer, Position = new Vec3(bx, by, -2.21), Radius = 0.022, Length = 1.26, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
            // Heat-blued/copper muzzle crown tip
            g.Add(new CylElement { Material = "pb_copper",       Layer = layer, Position = new Vec3(bx, by, -1.57), Radius = 0.025, Length = 0.07, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
        }

        // 4. Three Machined Titanium Barrel-Clamp Rings & Slotted Blast Suppressor Shroud
        foreach (double cz in new[] { -2.52, -2.06, -1.66 })
            g.Add(new CylElement { Material = "pb_titanium", Layer = layer, Position = new Vec3(gx, gy, cz), Radius = 0.102, Length = 0.065, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });

        // Film Studio Muzzle Flash VFX Socket!
        string sockName = side > 0 ? "piranha_cannon_L" : "piranha_cannon_R";
        g.Add(new PtElement { Name = sockName, Layer = layer, Position = new Vec3(gx, gy, -1.50) });
    }

    /// <summary>
    /// Sized-up, 20-deg outward-canted (F-35 style), forward-swept supersonic aerodynamic vertical tail fin
    /// with textured Avenger sage/ochre skin, ECM wingtip pod, and glowing red anti-collision beacon.
    /// </summary>
    private static void EmitCantedForwardSweptTailFin(List<GeometryElement> g, double side, string layer)
    {
        // Cant 20 deg outward around Z axis: span vector = (side * sin(20), cos(20), 0), thickness normal = (cos(20), -side * sin(20), 0)
        double cantRad = 20.0 * (System.Math.PI / 180.0);
        Vec3 spanDir = new(side * System.Math.Sin(cantRad), System.Math.Cos(cantRad), 0);
        Vec3 normDir = new(System.Math.Cos(cantRad), -side * System.Math.Sin(cantRad), 0);

        Vec3 rootBase = new(side * 0.78, 0.72, 0);
        // 3 spanwise stations (h = 0.00 -> 1.15 -> 2.38m tall!), maintaining crisp FORWARD SWEEP!
        var finStations = new (double H, double ZLead, double ZTrail, double HalfThick, double V)[]
        {
            (0.00, -6.30, -9.15, 0.115, 0.00), // Root (2.85m chord)
            (1.18, -5.85, -8.05, 0.075, 0.50), // Mid-fin
            (2.38, -5.32, -6.54, 0.038, 1.00)  // Tip (1.22m chord — forward swept +0.98m!)
        };

        // 5-sample supersonic double-wedge/cambered airfoil along chord
        var af = new (double C, double T)[]
        {
            (0.00, 0.00),
            (0.22, 0.88),
            (0.50, 1.00),
            (0.78, 0.62),
            (1.00, 0.00)
        };

        Vec3 EvalFin(int sIdx, int aIdx, double nSign)
        {
            var st = finStations[sIdx];
            double z = st.ZLead + (st.ZTrail - st.ZLead) * af[aIdx].C;
            double offN = nSign * st.HalfThick * af[aIdx].T;
            return rootBase + spanDir * st.H + normDir * offN + new Vec3(0, 0, z);
        }

        // Loft both aerodynamic faces (+normDir and -normDir) with verified outward CCW winding!
        for (int s = 0; s < finStations.Length - 1; s++)
        {
            for (int i = 0; i < af.Length - 1; i++)
            {
                double u0 = af[i].C, u1 = af[i + 1].C;
                double v0 = finStations[s].V, v1 = finStations[s + 1].V;

                // +normDir face: cross(dSpan, dChord(-Z)) = spanDir x (-Z) = +normDir!
                // Wait check: for side=+1: spanDir=(+0.34, +0.94, 0); (-Z)=(0,0,-1) -> cross = (-0.94, +0.34, 0) = -normDir!
                // So cross(dChord(-Z), dSpan) = +normDir for BOTH sides!! Let's verify side=-1:
                // side=-1: spanDir=(-0.34, +0.94, 0), (-Z)=(0,0,-1) -> (-Z) x spanDir = (+0.94, +0.34, 0) = +normDir!!
                // YES!! (a0, a1, b1, b0) ALWAYS faces +normDir!
                Vec3 pA0 = EvalFin(s, i,  1.0), pA1 = EvalFin(s, i + 1,  1.0);
                Vec3 pB1 = EvalFin(s + 1, i + 1,  1.0), pB0 = EvalFin(s + 1, i,  1.0);
                g.Add(new QuadElement
                {
                    Material = "pb_tail_sage", Layer = layer,
                    P1 = pA0, P2 = pA1, P3 = pB1, P4 = pB0,
                    HasExplicitUv = true, Uv1 = new(u0, v0), Uv2 = new(u1, v0), Uv3 = new(u1, v1), Uv4 = new(u0, v1)
                });

                // -normDir face: reverse order (a0, b0, b1, a1) ALWAYS faces -normDir!
                Vec3 nA0 = EvalFin(s, i, -1.0), nA1 = EvalFin(s, i + 1, -1.0);
                Vec3 nB1 = EvalFin(s + 1, i + 1, -1.0), nB0 = EvalFin(s + 1, i, -1.0);
                g.Add(new QuadElement
                {
                    Material = "pb_tail_sage", Layer = layer,
                    P1 = nA0, P2 = nB0, P3 = nB1, P4 = nA1,
                    HasExplicitUv = true, Uv1 = new(u0, v0), Uv2 = new(u0, v1), Uv3 = new(u1, v1), Uv4 = new(u1, v0)
                });
            }
        }

        // Streamlined Fin-Root Fillet Fairing & Wingtip ECM / RWR Radar-Warning Pod + Red Tail Strobe!
        g.Add(new BoxElement { Material = "pb_olive_solid", Layer = layer, Position = new Vec3(side * 0.80, 0.78, -7.70), Size = new Vec3(0.30, 0.22, 2.95), RotationDeg = new Vec3(0, 0, -side * 20) });
        Vec3 tipMid = rootBase + spanDir * 2.40 + new Vec3(0, 0, -5.92);
        g.Add(new CylElement { Material = "pb_gunmetal",   Layer = layer, Position = tipMid, Radius = 0.075, Length = 1.48, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "pb_ochre_trim", Layer = layer, Position = tipMid + new Vec3(0, 0, 0.68), Radius = 0.068, Length = 0.16, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new BoxElement { Material = "pb_beacon_red", Layer = layer, Position = tipMid + new Vec3(0, 0.06, -0.68), Size = new Vec3(0.06, 0.08, 0.14) });
    }

    private static void AddCanardBlade(
        List<GeometryElement> g, string material, string layer, double side,
        double xRoot, double xTip, double yRoot, double yTip,
        double zRootLead, double zRootTrail, double zTipLead, double zTipTrail,
        double rootHalfThick, double tipHalfThick)
    {
        double zRMid = zRootLead * 0.58 + zRootTrail * 0.42;
        double zTMid = zTipLead  * 0.58 + zTipTrail  * 0.42;

        Vec3 rLead  = new(side * xRoot, yRoot, zRootLead);
        Vec3 rTrail = new(side * xRoot, yRoot, zRootTrail);
        Vec3 tLead  = new(side * xTip,  yTip,  zTipLead);
        Vec3 tTrail = new(side * xTip,  yTip,  zTipTrail);

        Vec3 rTop = new(side * xRoot, yRoot + rootHalfThick, zRMid);
        Vec3 rBot = new(side * xRoot, yRoot - rootHalfThick, zRMid);
        Vec3 tTop = new(side * xTip,  yTip  + tipHalfThick,  zTMid);
        Vec3 tBot = new(side * xTip,  yTip  - tipHalfThick,  zTMid);

        // Upper leading & trailing bevel wedges
        AddOrientedPairQuad(g, material, layer, side, isUpper: true,  rLead, tLead, tTop,   rTop,   new(0, 1), new(1, 1), new(1, 0.55), new(0, 0.55));
        AddOrientedPairQuad(g, material, layer, side, isUpper: true,  rTop,  tTop,  tTrail, rTrail, new(0, 0.55), new(1, 0.55), new(1, 0), new(0, 0));
        // Lower leading & trailing bevel wedges
        AddOrientedPairQuad(g, "pb_belly_olive", layer, side, isUpper: false, rLead, tLead, tBot,   rBot,   new(0, 1), new(1, 1), new(1, 0.55), new(0, 0.55));
        AddOrientedPairQuad(g, "pb_belly_olive", layer, side, isUpper: false, rBot,  tBot,  tTrail, rTrail, new(0, 0.55), new(1, 0.55), new(1, 0), new(0, 0));
        // Watertight tip cap
        AddQuadUv(g, "pb_ochre_trim", layer, tLead, tTop, tTrail, tBot, flip: side < 0);
    }

    private static void AddOrientedPairQuad(
        List<GeometryElement> g, string material, string layer, double side, bool isUpper,
        Vec3 a0, Vec3 b0, Vec3 b1, Vec3 a1,
        Vec2? ua0 = null, Vec2? ub0 = null, Vec2? ub1 = null, Vec2? ua1 = null)
    {
        bool flip = isUpper ? (side < 0) : (side > 0);
        Vec2 uA0 = ua0 ?? new(0, 1), uB0 = ub0 ?? new(1, 1), uB1 = ub1 ?? new(1, 0), uA1 = ua1 ?? new(0, 0);
        g.Add(new QuadElement
        {
            Material = material, Layer = layer,
            P1 = a0, P2 = flip ? a1 : b0, P3 = b1, P4 = flip ? b0 : a1,
            HasExplicitUv = true,
            Uv1 = uA0, Uv2 = flip ? uA1 : uB0, Uv3 = uB1, Uv4 = flip ? uB0 : uA1
        });
    }

    private static void AddQuadUv(List<GeometryElement> g, string material, string layer,
        Vec3 p1, Vec3 p2, Vec3 p3, Vec3 p4, bool flip = false)
    {
        g.Add(new QuadElement
        {
            Material = material, Layer = layer,
            P1 = p1, P2 = flip ? p4 : p2, P3 = p3, P4 = flip ? p2 : p4,
            HasExplicitUv = true,
            Uv1 = new(0, 0), Uv2 = flip ? new(0, 1) : new(1, 0), Uv3 = new(1, 1), Uv4 = flip ? new(1, 0) : new(0, 1)
        });
    }
}
