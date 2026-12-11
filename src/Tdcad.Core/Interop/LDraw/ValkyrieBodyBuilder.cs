using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record ValkyrieBodyBuildReport(
    string BodyFlightPath,
    string BodyParkedPath,
    string TexturesDirectory,
    int BodyFlightElements,
    int BodyParkedElements,
    int TextureFilesGenerated);

/// <summary>
/// Aerodynamic modernization builder for the F-9 Carrier Fighter - Valkyrie's fuselage, integrated gull-wing main
/// wings (replacing <c>Valkyrie_Wing_Tip_Left/Right.tdcad</c>), internal nose and rear landing gear wheel wells,
/// forward-sliding transparent canopy on twin rails, small nose laser mounts, and gen-5 variable-thrust closed-throat
/// engine nozzles finished in the Avenger-faction Piranha scheme.
/// </summary>
public static class ValkyrieBodyBuilder
{
    public const string BodyFlightFileName = "Valkyrie_Body_Modernized.tdcad";
    public const string BodyParkedFileName = "Valkyrie_Body_Parked.tdcad";

    // Mounted in Valkyrie root assemblies so local X=0 sits on symmetry plane X_sym = -0.1875 (+Z forward).
    public static readonly Vec3 BodyWorldPos = new(-0.1875, 0.0, 0.0);

    // Rail slope ~ -4.0 deg (dY/dZ = -0.070): 2-bar canopy slides +0.95 m forward on flush deck rails (clearing pilot helmet cleanly).
    public const double CanopyRailSlope = -0.070;
    public static readonly Vec3 CanopyOpenOffset = new(0.0, CanopyRailSlope * 0.95, 0.95);

    public const string NozzleGimbalSubmodelName = "valkyrie_nozzle_gimbal";
    public static readonly Vec3 NozzleGimbalPivotLeft  = new( 0.94, 0.78, -7.96);
    public static readonly Vec3 NozzleGimbalPivotRight = new(-0.94, 0.78, -7.96);

    private const double NoseBayHalfW = 0.44;
    private const double MainBayInnerX = 1.08;
    private const double MainBayOuterX = 1.95;

    private readonly record struct BodyStation(
        double Z,
        double HalfW,
        double TopY,
        double ShoulderY,
        double ChineY,
        double BotY,
        double BellyKneeX,
        double V,
        bool HasCockpitCutout = false,
        bool HasNoseBayCutout = false,
        bool HasMainBayCutout = false);

    // 12-station stealth-chined blended wing-body fuselage loft (Z = +1.96 nose -> Z = -8.02 aft bulkhead).
    // Station[2] matches flush rail termination (Z=+0.48, HalfW=1.04) and Station[6] (Z=-2.55) mates flush to the rear armor hump.
    private static readonly BodyStation[] FuselageStations =
    [
        new(Z:  1.96, HalfW: 0.24, TopY: 0.28, ShoulderY: 0.24, ChineY: 0.14, BotY: -0.02, BellyKneeX: 0.14, V: 1.00), // 0: Pointed radome / nose laser tip apron
        new(Z:  1.45, HalfW: 0.56, TopY: 0.56, ShoulderY: 0.44, ChineY: 0.20, BotY: -0.20, BellyKneeX: 0.34, V: 0.94), // 1: Nose laser housing collar
        new(Z:  0.64, HalfW: 0.96, TopY: 1.02, ShoulderY: 1.01, ChineY: 0.30, BotY: -0.42, BellyKneeX: 0.56, V: 0.86, HasNoseBayCutout: true), // 2: Nose gear bay fwd / flush rail deck end
        new(Z: -0.40, HalfW: 1.16, TopY: 1.09, ShoulderY: 1.09, ChineY: 0.38, BotY: -0.42, BellyKneeX: 0.58, V: 0.75, HasCockpitCutout: true, HasNoseBayCutout: true), // 3: Windscreen / cockpit fwd
        new(Z: -0.95, HalfW: 1.28, TopY: 1.15, ShoulderY: 1.13, ChineY: 0.44, BotY: -0.42, BellyKneeX: 0.62, V: 0.70, HasCockpitCutout: true, HasNoseBayCutout: true), // 4: Nose gear bay aft bulkhead
        new(Z: -1.65, HalfW: 1.46, TopY: 1.24, ShoulderY: 1.18, ChineY: 0.50, BotY: -0.18, BellyKneeX: 0.95, V: 0.62, HasCockpitCutout: true), // 5: Pilot cockpit mid / intake fwd
        new(Z: -2.55, HalfW: 1.72, TopY: 1.44, ShoulderY: 1.24, ChineY: 0.54, BotY: -0.18, BellyKneeX: 1.18, V: 0.53, HasCockpitCutout: true), // 6: Cockpit aft 2nd bar / armor hump start
        new(Z: -3.35, HalfW: 1.96, TopY: 1.66, ShoulderY: 1.38, ChineY: 0.57, BotY: -0.18, BellyKneeX: 1.38, V: 0.45), // 7: Spine ramp transition / LERX
        new(Z: -4.25, HalfW: 2.12, TopY: 1.68, ShoulderY: 1.48, ChineY: 0.58, BotY: -0.18, BellyKneeX: 1.60, V: 0.36), // 8: Spine blend & wing root fwd
        new(Z: -4.92, HalfW: 2.16, TopY: 1.68, ShoulderY: 1.54, ChineY: 0.56, BotY: -0.16, BellyKneeX: 1.95, V: 0.29, HasMainBayCutout: true), // 9: Main gear bay fwd bulkhead
        new(Z: -6.86, HalfW: 2.14, TopY: 1.64, ShoulderY: 1.54, ChineY: 0.52, BotY: -0.16, BellyKneeX: 1.95, V: 0.10, HasMainBayCutout: true), // 10: Main gear bay aft & tail mount
        new(Z: -8.02, HalfW: 1.82, TopY: 1.58, ShoulderY: 1.50, ChineY: 0.76, BotY: -0.02, BellyKneeX: 1.46, V: 0.00), // 11: Aft engine shroud bulkhead
    ];

    private readonly record struct WingStation(double SpanX, double Y, double ZLe, double Chord, double HalfThick, double V);

    // 10-station integrated gull-wing main wing loft replacing flat LEGO wings + separate 45-deg wingtip attachments.
    private static readonly WingStation[] WingStations =
    [
        new(SpanX: 1.68, Y:  0.54, ZLe: -2.85, Chord: 3.18, HalfThick: 0.195, V: 0.000), // 0: Hull root fillet embed
        new(SpanX: 2.08, Y:  0.60, ZLe: -3.14, Chord: 2.74, HalfThick: 0.165, V: 0.095), // 1: Root pylon saddle
        new(SpanX: 2.62, Y:  0.66, ZLe: -3.48, Chord: 2.26, HalfThick: 0.135, V: 0.225), // 2: Inner dihedral rise (clears Apoc Y=-0.075)
        new(SpanX: 3.16, Y:  0.68, ZLe: -3.82, Chord: 1.86, HalfThick: 0.112, V: 0.355), // 3: Gull wing upper crest
        new(SpanX: 3.74, Y:  0.64, ZLe: -4.12, Chord: 1.58, HalfThick: 0.094, V: 0.495), // 4: Transition past inner Hound pylon
        new(SpanX: 4.26, Y:  0.54, ZLe: -4.35, Chord: 1.38, HalfThick: 0.080, V: 0.620), // 5: Gull knee downward bend
        new(SpanX: 4.72, Y:  0.38, ZLe: -4.54, Chord: 1.22, HalfThick: 0.068, V: 0.735), // 6: Outer anhedral droop (~24 deg)
        new(SpanX: 5.14, Y:  0.16, ZLe: -4.70, Chord: 1.08, HalfThick: 0.056, V: 0.840), // 7: Steep outer gull slope
        new(SpanX: 5.52, Y: -0.04, ZLe: -4.83, Chord: 0.96, HalfThick: 0.048, V: 0.930), // 8: Lower wingtip blend
        new(SpanX: 5.82, Y: -0.15, ZLe: -4.92, Chord: 0.86, HalfThick: 0.038, V: 1.000), // 9: Supersonic tip launch rail junction
    ];

    private static readonly (double C, double T)[] Airfoil =
    [
        (0.00, 0.00),
        (0.07, 0.56),
        (0.22, 0.94),
        (0.44, 1.00),
        (0.72, 0.66),
        (0.88, 0.34),
        (1.00, 0.07),
    ];

    /// <summary>
    /// Generates all 8 textures and builds both <c>Valkyrie_Body_Modernized.tdcad</c> (flight) and
    /// <c>Valkyrie_Body_Parked.tdcad</c> (open bays + forward-slid canopy) into <paramref name="modelDirectory"/>.
    /// </summary>
    public static ValkyrieBodyBuildReport BuildStandaloneBody(string modelDirectory)
    {
        Directory.CreateDirectory(modelDirectory);
        string texDir = Path.Combine(modelDirectory, "textures");
        IndustrialTextureGenerator.GenerateValkyrieBodyTextures(texDir);

        var sharedStatic = BuildStaticHullAndWingsGeometry();
        var (canopyTrisAndBoxes, _) = BuildCanopySubmodelGeometry();
        var bayDoorSubmodels = BuildGearBayDoorSubmodels();
        var nozzleGimbal = BuildGen5NozzleGimbalSubmodelGeometry();

        var flightContent = SerializeBodyDocument(
            parkedMode: false,
            sharedStatic,
            canopyTrisAndBoxes,
            bayDoorSubmodels,
            nozzleGimbal,
            out int flightElems);

        var parkedContent = SerializeBodyDocument(
            parkedMode: true,
            sharedStatic,
            canopyTrisAndBoxes,
            bayDoorSubmodels,
            nozzleGimbal,
            out int parkedElems);

        string flightPath = Path.Combine(modelDirectory, BodyFlightFileName);
        string parkedPath = Path.Combine(modelDirectory, BodyParkedFileName);
        File.WriteAllText(flightPath, flightContent);
        File.WriteAllText(parkedPath, parkedContent);

        return new ValkyrieBodyBuildReport(
            BodyFlightPath: flightPath,
            BodyParkedPath: parkedPath,
            TexturesDirectory: texDir,
            BodyFlightElements: flightElems,
            BodyParkedElements: parkedElems,
            TextureFilesGenerated: 8);
    }

    private static string SerializeBodyDocument(
        bool parkedMode,
        List<GeometryElement> staticGeometry,
        List<GeometryElement> canopyGeometry,
        Dictionary<string, List<GeometryElement>> doorSubmodels,
        List<GeometryElement> nozzleGimbalGeometry,
        out int totalCount)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine(parkedMode
            ? "# F-9 CARRIER FIGHTER - VALKYRIE — MODERNIZED BODY (PARKED: SLID CANOPY + OPEN GEAR BAYS)"
            : "# F-9 CARRIER FIGHTER - VALKYRIE — MODERNIZED BODY (FLIGHT: SEALED CANOPY + CLOSED GEAR BAYS)");
        sb.AppendLine("# Blended wing-body + integrated gull wings + gen-5 closed-throat nozzles + nose laser ports");
        sb.AppendLine("# Local Origin (0,0,0) on aircraft symmetry plane X_sym = -0.1875 (+Z forward)");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        sb.AppendLine("MAT vk_armor_sage COLOR #F5FAF5 ROUGH 0.52 METAL 0.44 TEXTURE \"textures/valkyrie_body_armor_sage.png\"");
        sb.AppendLine("MAT vk_belly_olive COLOR #EDF2EB ROUGH 0.56 METAL 0.40 TEXTURE \"textures/valkyrie_body_belly_olive.png\"");
        sb.AppendLine("MAT vk_wing_upper COLOR #F5FAF5 ROUGH 0.54 METAL 0.42 TEXTURE \"textures/valkyrie_wing_upper_sage.png\"");
        sb.AppendLine("MAT vk_wing_lower COLOR #EDF2EB ROUGH 0.58 METAL 0.38 TEXTURE \"textures/valkyrie_wing_lower_olive.png\"");
        sb.AppendLine("MAT vk_avionics_lit COLOR #F2FFFA ROUGH 0.18 METAL 0.14 EMISSIVE 1.70 TEXTURE \"textures/valkyrie_cockpit_avionics.png\"");
        sb.AppendLine("MAT vk_bay_primer COLOR #F5F5EB ROUGH 0.54 TEXTURE \"textures/valkyrie_gear_bay_interior.png\"");
        sb.AppendLine("MAT vk_nozzle_metal COLOR #EBEEF5 ROUGH 0.36 METAL 0.84 TEXTURE \"textures/valkyrie_nozzle_metal.png\"");
        sb.AppendLine("MAT vk_nozzle_core_glow COLOR #FFFFFF ROUGH 0.10 METAL 0.05 EMISSIVE 4.2 TEXTURE \"textures/valkyrie_nozzle_core_glow.png\"");
        sb.AppendLine("MAT vk_nozzle_throat COLOR #FF3D24 ROUGH 0.14 METAL 0.08 EMISSIVE 3.4");
        sb.AppendLine("MAT vk_gunmetal COLOR #383F47 ROUGH 0.40 METAL 0.82");
        sb.AppendLine("MAT vk_titanium COLOR #85909C ROUGH 0.28 METAL 0.90");
        sb.AppendLine("MAT vk_dark_steel COLOR #1D2129 ROUGH 0.52 METAL 0.80");
        sb.AppendLine("MAT vk_olive_solid COLOR #57694F ROUGH 0.50 METAL 0.46");
        sb.AppendLine("MAT vk_sage_solid COLOR #8CA18C ROUGH 0.48 METAL 0.46");
        sb.AppendLine("MAT vk_ochre_trim COLOR #C79429 ROUGH 0.38 METAL 0.34");
        sb.AppendLine("MAT vk_cockpit_dark COLOR #22262B ROUGH 0.70 METAL 0.22");
        sb.AppendLine("MAT vk_canopy_glass COLOR #8CBCE0 ALPHA 0.30 ROUGH 0.06 METAL 0.28");
        sb.AppendLine("MAT vk_hud_glass COLOR #38F59E ALPHA 0.44 ROUGH 0.10 METAL 0.10 EMISSIVE 2.2");
        sb.AppendLine("MAT vk_sapphire COLOR #142442 ROUGH 0.06 METAL 0.58");
        sb.AppendLine("MAT vk_beacon_red COLOR #FF2E24 ROUGH 0.14 METAL 0.10 EMISSIVE 3.2");
        sb.AppendLine("MAT vk_beacon_green COLOR #29FF61 ROUGH 0.14 METAL 0.10 EMISSIVE 3.2");
        sb.AppendLine();
        sb.AppendLine("LAYER valkyrie_hull");
        sb.AppendLine("LAYER valkyrie_wings");
        sb.AppendLine("LAYER valkyrie_cockpit");
        sb.AppendLine("LAYER valkyrie_canopy");
        sb.AppendLine("LAYER valkyrie_gear_bays");
        sb.AppendLine("LAYER valkyrie_nozzles");
        sb.AppendLine();

        sb.AppendLine("BEGIN SUBMODEL valkyrie_canopy");
        foreach (var el in canopyGeometry)
            sb.AppendLine(TdcadSerializer.SerializeElement(el));
        sb.AppendLine("END SUBMODEL");
        sb.AppendLine();

        foreach (var (name, elems) in doorSubmodels)
        {
            sb.AppendLine($"BEGIN SUBMODEL {name}");
            foreach (var el in elems)
                sb.AppendLine(TdcadSerializer.SerializeElement(el));
            sb.AppendLine("END SUBMODEL");
            sb.AppendLine();
        }

        sb.AppendLine($"BEGIN SUBMODEL {NozzleGimbalSubmodelName}");
        foreach (var el in nozzleGimbalGeometry)
            sb.AppendLine(TdcadSerializer.SerializeElement(el));
        sb.AppendLine("END SUBMODEL");
        sb.AppendLine();

        int count = 0;
        void Emit(GeometryElement el)
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(el));
            count++;
        }

        foreach (var el in staticGeometry)
            Emit(el);

        // Rigging & exhaust anchor points
        Emit(new PtElement { Name = "valkyrie_exhaust_L", Position = new Vec3(0.94, 0.78, -8.625), Layer = "valkyrie_nozzles" });
        Emit(new PtElement { Name = "valkyrie_exhaust_R", Position = new Vec3(-0.94, 0.78, -8.625), Layer = "valkyrie_nozzles" });
        Emit(new PtElement { Name = "valkyrie_canopy_closed", Position = Vec3.Zero, Layer = "valkyrie_canopy" });
        Emit(new PtElement { Name = "valkyrie_canopy_open", Position = CanopyOpenOffset, Layer = "valkyrie_canopy" });
        Emit(new PtElement { Name = "valkyrie_gear_nose_pivot", Position = new Vec3(0, -0.42, -0.26), Layer = "valkyrie_gear_bays" });
        Emit(new PtElement { Name = "valkyrie_gear_main_L_pivot", Position = new Vec3(MainBayOuterX, -0.16, -5.89), Layer = "valkyrie_gear_bays" });
        Emit(new PtElement { Name = "valkyrie_gear_main_R_pivot", Position = new Vec3(-MainBayOuterX, -0.16, -5.89), Layer = "valkyrie_gear_bays" });

        // Sliding canopy submodel placement
        Vec3 canopyPos = parkedMode ? CanopyOpenOffset : Vec3.Zero;
        Emit(new RefElement { Target = "#valkyrie_canopy", Position = canopyPos, RotationDeg = Vec3.Zero, Layer = "valkyrie_canopy" });

        // Articulated gear bay doors: flush closed in flight (0 deg), hinged downward when parked
        double noseDoorAngL = parkedMode ? -84.0 : 0.0;
        double noseDoorAngR = parkedMode ? 84.0 : 0.0;
        Emit(new RefElement { Target = "#valkyrie_nose_door_L", Position = new Vec3(NoseBayHalfW, -0.42, -0.26), RotationDeg = new Vec3(0, 0, noseDoorAngL), Layer = "valkyrie_gear_bays" });
        Emit(new RefElement { Target = "#valkyrie_nose_door_R", Position = new Vec3(-NoseBayHalfW, -0.42, -0.26), RotationDeg = new Vec3(0, 0, noseDoorAngR), Layer = "valkyrie_gear_bays" });

        double mainDoorAngL = parkedMode ? -84.0 : 0.0;
        double mainDoorAngR = parkedMode ? 84.0 : 0.0;
        Emit(new RefElement { Target = "#valkyrie_main_door_L", Position = new Vec3(MainBayOuterX, -0.16, -5.89), RotationDeg = new Vec3(0, 0, mainDoorAngL), Layer = "valkyrie_gear_bays" });
        Emit(new RefElement { Target = "#valkyrie_main_door_R", Position = new Vec3(-MainBayOuterX, -0.16, -5.89), RotationDeg = new Vec3(0, 0, mainDoorAngR), Layer = "valkyrie_gear_bays" });

        // Articulated gen-5 vectoring engine nozzles
        Emit(new RefElement { Target = $"#{NozzleGimbalSubmodelName}", Position = NozzleGimbalPivotLeft,  RotationDeg = Vec3.Zero, Layer = "valkyrie_nozzles" });
        Emit(new RefElement { Target = $"#{NozzleGimbalSubmodelName}", Position = NozzleGimbalPivotRight, RotationDeg = Vec3.Zero, Layer = "valkyrie_nozzles" });

        totalCount = count;
        return sb.ToString();
    }

    private static List<GeometryElement> BuildStaticHullAndWingsGeometry()
    {
        var g = new List<GeometryElement>();

        EmitFuselageLoft(g);
        EmitNoseLaserHousingsAndSensors(g);
        EmitInternalGearBays(g);
        EmitCockpitAndSlideRails(g);
        EmitRearCockpitArmorHump(g);
        EmitGullWingSide(g, side: +1.0);
        EmitGullWingSide(g, side: -1.0);
        EmitGen5EngineShroud(g, side: +1.0);
        EmitGen5EngineShroud(g, side: -1.0);
        EmitAftTransomAndSpineStinger(g);

        return g;
    }

    // =========================================================================
    // 1. BLENDED STEALTH-CHINED FUSELAGE LOFT
    // =========================================================================

    private static Vec3[] EvalFuselageRing(BodyStation st)
    {
        // 14-point closed ring around fuselage (top center 0 -> +X side -> belly center 7 -> -X side)
        // Indices: 0=TopCenter, 1=LeftSill, 2=LeftShoulder, 3=LeftChine, 4=LeftSponsonOuter, 5=LeftBellyKnee,
        //          6=LeftBayInner, 7=BellyCenter, 8=RightBayInner, 9=RightBellyKnee, 10=RightSponsonOuter,
        //          11=RightChine, 12=RightShoulder, 13=RightSill.
        double sillX = System.Math.Min(0.56, st.HalfW * 0.56);
        double shX = System.Math.Max(sillX + 0.04, st.HalfW * 0.72);
        double kneeX = System.Math.Min(st.BellyKneeX, st.HalfW * 0.92);
        double innerBayX = System.Math.Min(MainBayInnerX, kneeX * 0.58);
        if (st.HasNoseBayCutout) innerBayX = NoseBayHalfW;

        double yInnerBay = st.BotY;
        double yKnee = st.BotY;
        double yOuterDrop = st.Z <= -4.8 ? st.ChineY * 0.62 + st.BotY * 0.38 : st.ChineY * 0.38 + st.BotY * 0.62;

        return
        [
            new Vec3( 0.00,      st.TopY,      st.Z), // 0: Dorsal centerline
            new Vec3( sillX,     st.ShoulderY * 0.98 + st.TopY * 0.02, st.Z), // 1: Left sill/deck ridge
            new Vec3( shX,       st.ShoulderY, st.Z), // 2: Left upper shoulder
            new Vec3( st.HalfW,  st.ChineY,    st.Z), // 3: Left sharp stealth chine
            new Vec3( kneeX + (st.HalfW - kneeX) * 0.48, yOuterDrop, st.Z), // 4: Left lower sponson bevel
            new Vec3( kneeX,     yKnee,        st.Z), // 5: Left belly knee / main bay outer edge
            new Vec3( innerBayX, yInnerBay,    st.Z), // 6: Left bay inner edge
            new Vec3( 0.00,      st.BotY,      st.Z), // 7: Ventral belly centerline
            new Vec3(-innerBayX, yInnerBay,    st.Z), // 8: Right bay inner edge
            new Vec3(-kneeX,     yKnee,        st.Z), // 9: Right belly knee / main bay outer edge
            new Vec3(-(kneeX + (st.HalfW - kneeX) * 0.48), yOuterDrop, st.Z), // 10: Right lower sponson bevel
            new Vec3(-st.HalfW,  st.ChineY,    st.Z), // 11: Right sharp stealth chine
            new Vec3(-shX,       st.ShoulderY, st.Z), // 12: Right upper shoulder
            new Vec3(-sillX,     st.ShoulderY * 0.98 + st.TopY * 0.02, st.Z), // 13: Right sill/deck ridge
        ];
    }

    private static void EmitFuselageLoft(List<GeometryElement> g)
    {
        const string LHull = "valkyrie_hull";
        var rings = FuselageStations.Select(EvalFuselageRing).ToArray();
        int n = rings[0].Length;

        for (int s = 0; s < FuselageStations.Length - 1; s++)
        {
            var a = FuselageStations[s];
            var b = FuselageStations[s + 1];
            double v0 = a.V, v1 = b.V;

            bool inCockpit = a.HasCockpitCutout && b.HasCockpitCutout;
            bool inNoseBay = a.HasNoseBayCutout && b.HasNoseBayCutout;
            bool inMainBay = a.HasMainBayCutout && b.HasMainBayCutout;

            for (int i = 0; i < n; i++)
            {
                int iNext = (i + 1) % n;

                // Omit upper deck between sills across cockpit opening
                if (inCockpit && (i == 0 || i == n - 1)) continue;
                // Omit center belly across forward nose gear bay
                if (inNoseBay && (i == 6 || i == 7)) continue;
                // Omit outer belly across left/right rear main gear bays
                if (inMainBay && (i == 5 || i == 8)) continue;

                Vec3 pA0 = rings[s][i];
                Vec3 pA1 = rings[s][iNext];
                Vec3 pB0 = rings[s + 1][i];
                Vec3 pB1 = rings[s + 1][iNext];

                bool isBelly = i is >= 4 and <= 9;
                string mat = isBelly ? "vk_belly_olive" : "vk_armor_sage";
                double u0 = 0.5 + i / (double)n;
                double u1 = 0.5 + (i + 1) / (double)n;

                Vec3 midCenter = new(0.0, (a.ChineY + b.ChineY) * 0.45, (a.Z + b.Z) * 0.5);
                Vec3 quadMid = (pA0 + pA1 + pB0 + pB1) * 0.25;
                Vec3 outDir = (quadMid - midCenter);
                if (outDir.LengthSquared < 1e-8) outDir = Vec3.UnitY;

                EmitOrientedQuad(
                    g, mat, LHull,
                    pA0, pA1, pB1, pB0,
                    new(u0, v0), new(u1, v0), new(u1, v1), new(u0, v1),
                    expectedOutward: outDir.Normalized());
            }
        }

        // Seal nose tip cap (s = 0)
        Vec3 noseTip = new(0.0, 0.14, 2.02);
        Vec3[] r0 = rings[0];
        for (int i = 0; i < n; i++)
        {
            int iNext = (i + 1) % n;
            EmitOrientedTri(g, "vk_dark_steel", LHull, noseTip, r0[iNext], r0[i], expectedOutward: Vec3.UnitZ);
        }
    }

    // =========================================================================
    // 2. SMALL NOSE LASERS FAIRINGS & CHIN EOTS SENSOR PRISM
    // =========================================================================

    private static void EmitNoseLaserHousingsAndSensors(List<GeometryElement> g)
    {
        const string LHull = "valkyrie_hull";
        foreach (double side in new[] { +1.0, -1.0 })
        {
            // Streamlined cheek blister fairing enclosing IS_WingMediumLaser breech at X = ±0.21, Y = 0.16, Z = 1.48
            g.Add(new BoxElement
            {
                Material = "vk_gunmetal",
                Layer = LHull,
                Position = new Vec3(side * 0.21, 0.16, 1.62),
                Size = new Vec3(0.24, 0.22, 0.58),
                RotationDeg = new Vec3(2.0, side * 4.0, 0.0)
            });
            g.Add(new CylElement
            {
                Material = "vk_titanium",
                Layer = LHull,
                Position = new Vec3(side * 0.21, 0.16, 1.92),
                Radius = 0.115,
                Length = 0.08,
                Segments = 14,
                RotationDeg = new Vec3(90, 0, 0)
            });
        }

        // Gen-5 stealth faceted chin EOTS electro-optical targeting prism
        g.Add(new BoxElement
        {
            Material = "vk_gunmetal",
            Layer = LHull,
            Position = new Vec3(0.0, -0.24, 1.12),
            Size = new Vec3(0.24, 0.14, 0.36),
            RotationDeg = new Vec3(-12, 0, 0)
        });
        g.Add(new WedgeElement
        {
            Material = "vk_sapphire",
            Layer = LHull,
            Position = new Vec3(0.0, -0.29, 1.24),
            Size = new Vec3(0.18, 0.12, 0.18),
            RotationDeg = new Vec3(180, 0, 0)
        });
    }

    // =========================================================================
    // 3. RECESSED INTERNAL LANDING GEAR BAYS & HINGED CLAMSHELL DOORS
    // =========================================================================

    private static void EmitInternalGearBays(List<GeometryElement> g)
    {
        const string LBay = "valkyrie_gear_bays";

        // Forward nose landing gear bay: |X|<=0.44, Y=[-0.42, +0.69], Z=[-0.95, -0.40..+0.42]
        // Completely encloses Valkyrie_LandingGear_Front when retracted at (0, 0.375, -0.4125) ROT(-45,0,0).
        EmitRecessedBayWalls(g, LBay, xMin: -NoseBayHalfW, xMax: NoseBayHalfW, yBot: -0.42, yTop: 0.69, zBack: -0.95, zFront: 0.42);
        // Hydraulic drag-brace mount inside nose bay
        g.Add(new CylElement { Material = "vk_titanium", Layer = LBay, Position = new Vec3(0, 0.50, -0.42), Radius = 0.045, Length = 0.72, Segments = 10, RotationDeg = new Vec3(0, 0, 90) });

        // Twin rear main landing gear wells inside blended flanks: |X|=[1.08, 1.95], Y=[-0.16, +0.66], Z=[-6.86, -4.92]
        // Completely encloses Valkyrie_LandingGear_Rear when retracted inside fuselage sponson.
        foreach (double side in new[] { +1.0, -1.0 })
        {
            double xA = side > 0 ? MainBayInnerX : -MainBayOuterX;
            double xB = side > 0 ? MainBayOuterX : -MainBayInnerX;
            EmitRecessedBayWalls(g, LBay, xMin: xA, xMax: xB, yBot: -0.16, yTop: 0.66, zBack: -6.86, zFront: -4.92);
            double xMid = (xA + xB) * 0.5;
            g.Add(new CylElement { Material = "vk_titanium", Layer = LBay, Position = new Vec3(xMid, 0.46, -5.62), Radius = 0.055, Length = 0.74, Segments = 10, RotationDeg = new Vec3(0, 0, 90) });
        }
    }

    private static void EmitRecessedBayWalls(
        List<GeometryElement> g, string layer,
        double xMin, double xMax, double yBot, double yTop, double zBack, double zFront)
    {
        Vec3 c00 = new(xMin, yBot, zFront), c10 = new(xMax, yBot, zFront);
        Vec3 c11 = new(xMax, yBot, zBack),  c01 = new(xMin, yBot, zBack);
        Vec3 t00 = new(xMin, yTop, zFront), t10 = new(xMax, yTop, zFront);
        Vec3 t11 = new(xMax, yTop, zBack),  t01 = new(xMin, yTop, zBack);

        // Top ceiling (normal -Y downward into bay)
        EmitOrientedQuad(g, "vk_bay_primer", layer, t00, t10, t11, t01, new(0, 1), new(1, 1), new(1, 0), new(0, 0), -Vec3.UnitY);
        // Left (+xMax) & Right (xMin) side walls facing inward
        EmitOrientedQuad(g, "vk_bay_primer", layer, c10, c11, t11, t10, new(0, 0), new(1, 0), new(1, 1), new(0, 1), -Vec3.UnitX);
        EmitOrientedQuad(g, "vk_bay_primer", layer, c00, t00, t01, c01, new(0, 0), new(0, 1), new(1, 1), new(1, 0), Vec3.UnitX);
        // Forward (zFront) & Aft (zBack) bulkheads facing inward
        EmitOrientedQuad(g, "vk_bay_primer", layer, c00, c10, t10, t00, new(0, 0), new(1, 0), new(1, 1), new(0, 1), -Vec3.UnitZ);
        EmitOrientedQuad(g, "vk_bay_primer", layer, c01, t01, t11, c11, new(0, 0), new(0, 1), new(1, 1), new(1, 0), Vec3.UnitZ);
    }

    private static Dictionary<string, List<GeometryElement>> BuildGearBayDoorSubmodels()
    {
        const string LBay = "valkyrie_gear_bays";
        var dict = new Dictionary<string, List<GeometryElement>>();

        // Nose bay split clamshell doors hinged at (X=±0.44, Y=-0.42, Z=-0.26)
        dict["valkyrie_nose_door_L"] = BuildSingleDoor(LBay, spanInward: -NoseBayHalfW, lengthZ: 1.35);
        dict["valkyrie_nose_door_R"] = BuildSingleDoor(LBay, spanInward: +NoseBayHalfW, lengthZ: 1.35);

        // Main bay outer-hinged doors hinged at (X=±1.95, Y=-0.16, Z=-5.89) covering [1.08, 1.95]
        double mainWidth = MainBayOuterX - MainBayInnerX;
        dict["valkyrie_main_door_L"] = BuildSingleDoor(LBay, spanInward: -mainWidth, lengthZ: 1.92);
        dict["valkyrie_main_door_R"] = BuildSingleDoor(LBay, spanInward: +mainWidth, lengthZ: 1.92);

        return dict;
    }

    private static List<GeometryElement> BuildSingleDoor(string layer, double spanInward, double lengthZ)
    {
        var list = new List<GeometryElement>();
        double x0 = 0.0, x1 = spanInward;
        if (x0 > x1) (x0, x1) = (x1, x0);
        double thick = 0.032;
        double hz = lengthZ * 0.5;

        // Top primer face (+Y inside bay), Bottom olive skin (-Y exterior)
        EmitOrientedQuad(list, "vk_bay_primer", layer, new(x0, thick, -hz), new(x1, thick, -hz), new(x1, thick, hz), new(x0, thick, hz), new(0, 0), new(1, 0), new(1, 1), new(0, 1), Vec3.UnitY);
        EmitOrientedQuad(list, "vk_belly_olive", layer, new(x0, 0, -hz), new(x1, 0, -hz), new(x1, 0, hz), new(x0, 0, hz), new(0, 0), new(1, 0), new(1, 1), new(0, 1), -Vec3.UnitY);
        // Perimeter edge trim
        EmitOrientedQuad(list, "vk_gunmetal", layer, new(x0, 0, hz), new(x1, 0, hz), new(x1, thick, hz), new(x0, thick, hz), new(0, 0), new(1, 0), new(1, 1), new(0, 1), Vec3.UnitZ);
        EmitOrientedQuad(list, "vk_gunmetal", layer, new(x0, 0, -hz), new(x0, thick, -hz), new(x1, thick, -hz), new(x1, 0, -hz), new(0, 0), new(0, 1), new(1, 1), new(1, 0), -Vec3.UnitZ);
        EmitOrientedQuad(list, "vk_gunmetal", layer, new(x0, 0, -hz), new(x0, 0, hz), new(x0, thick, hz), new(x0, thick, -hz), new(0, 0), new(1, 0), new(1, 1), new(0, 1), -Vec3.UnitX);
        EmitOrientedQuad(list, "vk_gunmetal", layer, new(x1, 0, -hz), new(x1, thick, -hz), new(x1, thick, hz), new(x1, 0, hz), new(0, 0), new(0, 1), new(1, 1), new(1, 0), Vec3.UnitX);

        return list;
    }

    // =========================================================================
    // 4. RECESSED COCKPIT, AVIONICS, TWIN GUIDE RAILS & FORWARD-SLIDING CANOPY
    // =========================================================================

    private static void EmitCockpitAndSlideRails(List<GeometryElement> g)
    {
        const string LCockpit = "valkyrie_cockpit";
        const string LCanopy = "valkyrie_canopy";

        // Matte cockpit tub floor & vertical inner walls enclosing Z = -2.55 .. -0.45
        g.Add(new BoxElement { Material = "vk_cockpit_dark", Layer = LCockpit, Position = new Vec3(0, 0.15, -1.50), Size = new Vec3(1.06, 0.08, 2.12) });
        foreach (double side in new[] { +1.0, -1.0 })
        {
            EmitSlopedCockpitSideWall(g, LCockpit, side);
            // Side HOTAS / throttle console banks
            g.Add(new BoxElement { Material = "vk_gunmetal", Layer = LCockpit, Position = new Vec3(side * 0.44, 0.56, -1.55), Size = new Vec3(0.14, 0.22, 1.25), RotationDeg = new Vec3(0, 0, -side * 14) });
        }

        // Front instrument glareshield + illuminated avionics display + HUD combiner glass
        g.Add(new BoxElement { Material = "vk_gunmetal", Layer = LCockpit, Position = new Vec3(0, 0.78, -0.78), Size = new Vec3(0.96, 0.42, 0.56), RotationDeg = new Vec3(14, 0, 0) });
        EmitOrientedQuad(
            g, "vk_avionics_lit", LCockpit,
            new(-0.36, 0.66, -1.02), new(0.36, 0.66, -1.02), new(0.36, 1.04, -0.94), new(-0.36, 1.04, -0.94),
            new(0, 0), new(1, 0), new(1, 1), new(0, 1), expectedOutward: -Vec3.UnitZ);

        // HUD combiner frame & angled green holographic projector glass
        g.Add(new BoxElement { Material = "vk_gunmetal", Layer = LCockpit, Position = new Vec3(0, 1.08, -0.96), Size = new Vec3(0.30, 0.04, 0.14) });
        g.Add(new BoxElement { Material = "vk_hud_glass", Layer = LCockpit, Position = new Vec3(0, 1.22, -0.94), Size = new Vec3(0.24, 0.24, 0.022), RotationDeg = new Vec3(-28, 0, 0) });

        // Sculpted ACES-II ejection seat pan, side bolsters & headrest cradling HRE Fighter Pilot
        g.Add(new BoxElement { Material = "vk_cockpit_dark", Layer = LCockpit, Position = new Vec3(0, 0.34, -2.14), Size = new Vec3(0.46, 0.36, 0.54) });
        g.Add(new BoxElement { Material = "vk_olive_solid",  Layer = LCockpit, Position = new Vec3(0, 0.54, -2.08), Size = new Vec3(0.44, 0.08, 0.48) });
        g.Add(new BoxElement { Material = "vk_cockpit_dark", Layer = LCockpit, Position = new Vec3(0, 1.00, -2.38), Size = new Vec3(0.42, 0.96, 0.12), RotationDeg = new Vec3(-10, 0, 0) });
        g.Add(new BoxElement { Material = "vk_gunmetal",     Layer = LCockpit, Position = new Vec3(0, 1.60, -2.42), Size = new Vec3(0.28, 0.30, 0.14), RotationDeg = new Vec3(-6, 0, 0) });

        // Solid cockpit rear firewall bulkhead sealing cockpit tub cleanly behind ACES-II seat (Z = -2.56)
        g.Add(new BoxElement { Material = "vk_cockpit_dark", Layer = LCockpit, Position = new Vec3(0, 0.70, -2.56), Size = new Vec3(1.12, 1.12, 0.10) });

        // Twin straight machined titanium guide rails mounted strictly within the fuselage upper deck:
        // aft = -2.55 (flush into front of rear armor hump), fwd = +0.62 (flush inside Station[2] wide upper deck).
        double railZ0 = -2.55, railZ1 = 0.62;
        double railY0 = 1.24, railY1 = railY0 + (railZ1 - railZ0) * CanopyRailSlope;
        double railLen = System.Math.Sqrt((railZ1 - railZ0) * (railZ1 - railZ0) + (railY1 - railY0) * (railY1 - railY0));
        double railPitchDeg = System.Math.Atan2(railY1 - railY0, railZ1 - railZ0) * 180.0 / System.Math.PI;
        foreach (double side in new[] { +1.0, -1.0 })
        {
            g.Add(new BoxElement
            {
                Material = "vk_dark_steel",
                Layer = LCanopy,
                Position = new Vec3(side * 0.565, (railY0 + railY1) * 0.5 - 0.015, (railZ0 + railZ1) * 0.5),
                Size = new Vec3(0.068, 0.038, railLen),
                RotationDeg = new Vec3(-railPitchDeg, 0, 0)
            });
            g.Add(new BoxElement
            {
                Material = "vk_titanium",
                Layer = LCanopy,
                Position = new Vec3(side * 0.565, (railY0 + railY1) * 0.5 + 0.012, (railZ0 + railZ1) * 0.5),
                Size = new Vec3(0.032, 0.022, railLen - 0.04),
                RotationDeg = new Vec3(-railPitchDeg, 0, 0)
            });
        }
    }

    private static void EmitSlopedCockpitSideWall(List<GeometryElement> g, string layer, double side)
    {
        double xIn = side * 0.49;
        double xOut = side * 0.57;
        double xMin = System.Math.Min(xIn, xOut);
        double xMax = System.Math.Max(xIn, xOut);
        const double zBack = -2.56;
        const double zFront = -0.44;
        const double yBot = 0.15;
        double yTopBack = 1.24 - 0.015;
        double yTopFront = 1.24 + (zFront - (-2.55)) * CanopyRailSlope - 0.015;

        Vec3 outDir = new(side, 0, 0);
        Vec3 inDir = new(-side, 0, 0);
        Vec2 uv00 = new(0, 0), uv10 = new(1, 0), uv11 = new(1, 1), uv01 = new(0, 1);

        EmitOrientedQuad(g, "vk_cockpit_dark", layer,
            new Vec3(xOut, yBot, zBack), new Vec3(xOut, yBot, zFront), new Vec3(xOut, yTopFront, zFront), new Vec3(xOut, yTopBack, zBack),
            uv00, uv10, uv11, uv01, outDir);
        EmitOrientedQuad(g, "vk_cockpit_dark", layer,
            new Vec3(xIn, yBot, zFront), new Vec3(xIn, yBot, zBack), new Vec3(xIn, yTopBack, zBack), new Vec3(xIn, yTopFront, zFront),
            uv00, uv10, uv11, uv01, inDir);
        EmitOrientedQuad(g, "vk_cockpit_dark", layer,
            new Vec3(xMin, yTopBack, zBack), new Vec3(xMax, yTopBack, zBack), new Vec3(xMax, yTopFront, zFront), new Vec3(xMin, yTopFront, zFront),
            uv00, uv10, uv11, uv01, new Vec3(0, 1, 0));
        EmitOrientedQuad(g, "vk_cockpit_dark", layer,
            new Vec3(xMin, yBot, zFront), new Vec3(xMax, yBot, zFront), new Vec3(xMax, yBot, zBack), new Vec3(xMin, yBot, zBack),
            uv00, uv10, uv11, uv01, new Vec3(0, -1, 0));
        EmitOrientedQuad(g, "vk_cockpit_dark", layer,
            new Vec3(xMin, yBot, zFront), new Vec3(xMax, yBot, zFront), new Vec3(xMax, yTopFront, zFront), new Vec3(xMin, yTopFront, zFront),
            uv00, uv10, uv11, uv01, new Vec3(0, 0, 1));
        EmitOrientedQuad(g, "vk_cockpit_dark", layer,
            new Vec3(xMax, yBot, zBack), new Vec3(xMin, yBot, zBack), new Vec3(xMin, yTopBack, zBack), new Vec3(xMax, yTopBack, zBack),
            uv00, uv10, uv11, uv01, new Vec3(0, 0, -1));
    }

    private static void EmitRearCockpitArmorHump(List<GeometryElement> g)
    {
        const string LHull = "valkyrie_hull";
        const int arcPts = 8;

        // Solid sculpted dorsal armor hump beginning at Z=-2.55 matching the canopy 2nd frame bar arch 1:1
        // and faired smoothly aft into the dorsal fuselage spine.
        var stations = new (double Z, double Rw, double Rh, double BaseY, double V)[]
        {
            (-2.55, 0.56, 0.72, 1.24, 0.53), // Flush match to closed canopy aft bar (peak Y=1.96)
            (-3.05, 0.54, 0.56, 1.34, 0.48), // High turtleback spine shoulder (peak Y=1.90)
            (-3.65, 0.48, 0.34, 1.48, 0.42), // Swept dorsal spine taper (peak Y=1.82)
            (-4.25, 0.38, 0.14, 1.58, 0.36), // Spine blend at Station[8] (peak Y=1.72)
            (-4.85, 0.22, 0.04, 1.64, 0.30), // Flush tail-root deck fade
        };

        var rings = new Vec3[stations.Length][];
        for (int s = 0; s < stations.Length; s++)
        {
            var st = stations[s];
            rings[s] = new Vec3[arcPts + 1];
            for (int ia = 0; ia <= arcPts; ia++)
            {
                double ang = System.Math.PI * (1.0 - ia / (double)arcPts); // PI (-X) -> 0 (+X)
                rings[s][ia] = new Vec3(System.Math.Cos(ang) * st.Rw, st.BaseY + System.Math.Sin(ang) * st.Rh, st.Z);
            }
        }

        for (int s = 0; s < stations.Length - 1; s++)
        {
            double v0 = stations[s].V, v1 = stations[s + 1].V;
            for (int ia = 0; ia < arcPts; ia++)
            {
                Vec3 pA0 = rings[s][ia], pA1 = rings[s][ia + 1];
                Vec3 pB0 = rings[s + 1][ia], pB1 = rings[s + 1][ia + 1];
                Vec3 midBase = new(0.0, (stations[s].BaseY + stations[s + 1].BaseY) * 0.5 - 0.15, (stations[s].Z + stations[s + 1].Z) * 0.5);
                Vec3 outDir = ((pA0 + pA1 + pB0 + pB1) * 0.25 - midBase).Normalized();

                double u0 = 0.32 + 0.36 * (ia / (double)arcPts);
                double u1 = 0.32 + 0.36 * ((ia + 1) / (double)arcPts);
                EmitOrientedQuad(
                    g, "vk_armor_sage", LHull,
                    pA0, pA1, pB1, pB0,
                    new(u0, v0), new(u1, v0), new(u1, v1), new(u0, v1),
                    expectedOutward: outDir);
            }
        }

        // Seal front face of rear armor hump solidly at Z=-2.55 (acts as cockpit rear firewall bulkhead)
        Vec3 frontCenter = new(0.0, stations[0].BaseY, stations[0].Z);
        for (int ia = 0; ia < arcPts; ia++)
        {
            EmitOrientedTri(g, "vk_cockpit_dark", LHull, frontCenter, rings[0][ia], rings[0][ia + 1], expectedOutward: Vec3.UnitZ);
        }

        // Crisp centerline olive spine strip hugging the descending armor hump (-7.5 deg slope aft)
        g.Add(new BoxElement { Material = "vk_olive_solid", Layer = LHull, Position = new Vec3(0, 1.85, -3.45), Size = new Vec3(0.18, 0.05, 1.42), RotationDeg = new Vec3(-7.5, 0, 0) });
    }

    private static (List<GeometryElement> Geometry, int Count) BuildCanopySubmodelGeometry()
    {
        const string LCanopy = "valkyrie_canopy";
        var g = new List<GeometryElement>();

        // 9-station transparent aerodynamic bubble canopy (Z = -0.35 front tip -> Z = -2.55 aft 2nd frame bar).
        // Curve uses Sin(PI/2 * u) so the aft bar reaches full width (0.56) & full height (1.24+0.72=1.96)
        // mating 100% flush against the front face of the rear fuselage armor hump.
        const int segZ = 8;
        const int arcPts = 8;
        const double zFront = -0.35, zBack = -2.55;
        const double ySillBack = 1.24;

        var rings = new Vec3[segZ + 1][];
        for (int iz = 0; iz <= segZ; iz++)
        {
            double t = iz / (double)segZ; // 0 = front tip, 1 = aft 2nd bar
            double z = zFront + (zBack - zFront) * t;
            double sillY = ySillBack + (z - zBack) * CanopyRailSlope;

            double wf = System.Math.Sin(System.Math.PI * 0.5 * System.Math.Pow(t, 0.56));
            double hf = System.Math.Sin(System.Math.PI * 0.5 * System.Math.Pow(t, 0.72));
            if (iz == 0) { wf = 0.08; hf = 0.06; }

            double rw = 0.56 * wf;
            double rh = 0.72 * hf;

            rings[iz] = new Vec3[arcPts + 1];
            for (int ia = 0; ia <= arcPts; ia++)
            {
                double ang = System.Math.PI * (1.0 - ia / (double)arcPts); // PI (-X) -> 0 (+X)
                rings[iz][ia] = new Vec3(System.Math.Cos(ang) * rw, sillY + System.Math.Sin(ang) * rh, z);
            }
        }

        // Transparent armored canopy glass loft
        for (int iz = 0; iz < segZ; iz++)
        {
            for (int ia = 0; ia < arcPts; ia++)
            {
                Vec3 pA0 = rings[iz][ia];
                Vec3 pA1 = rings[iz][ia + 1];
                Vec3 pB0 = rings[iz + 1][ia];
                Vec3 pB1 = rings[iz + 1][ia + 1];

                Vec3 midBase = new(0.0, (pA0.Y + pA1.Y + pB0.Y + pB1.Y) * 0.25 - 0.30, (pA0.Z + pB0.Z) * 0.5);
                Vec3 outDir = ((pA0 + pA1 + pB0 + pB1) * 0.25 - midBase).Normalized();

                EmitOrientedQuad(
                    g, "vk_canopy_glass", LCanopy,
                    pA0, pA1, pB1, pB0,
                    new(ia / (double)arcPts, 1.0 - iz / (double)segZ),
                    new((ia + 1) / (double)arcPts, 1.0 - iz / (double)segZ),
                    new((ia + 1) / (double)arcPts, 1.0 - (iz + 1) / (double)segZ),
                    new(ia / (double)arcPts, 1.0 - (iz + 1) / (double)segZ),
                    expectedOutward: outDir);
            }
        }

        // Exactly 2 canopy frame bars: 1st forward windscreen bow (iz=3) + 2nd aft mating frame bar (iz=8, flush against hump)
        foreach (int hoopIz in new[] { 3, 8 })
        {
            for (int ia = 0; ia < arcPts; ia++)
            {
                Vec3 mid = (rings[hoopIz][ia] + rings[hoopIz][ia + 1]) * 0.5 + new Vec3(0, 0.005, 0);
                double len = (rings[hoopIz][ia + 1] - rings[hoopIz][ia]).Length;
                double angZ = System.Math.Atan2(rings[hoopIz][ia + 1].Y - rings[hoopIz][ia].Y, rings[hoopIz][ia + 1].X - rings[hoopIz][ia].X) * 180.0 / System.Math.PI;
                g.Add(new BoxElement
                {
                    Material = "vk_gunmetal",
                    Layer = LCanopy,
                    Position = mid,
                    Size = new Vec3(len + 0.016, 0.036, 0.056),
                    RotationDeg = new Vec3(0, 0, angZ)
                });
            }
        }

        // Conformal sill skirts & titanium slide shoes gripping the flush fuselage guide rails (|X|=0.56)
        foreach (double side in new[] { +1.0, -1.0 })
        {
            double railPitchDeg = System.Math.Atan(CanopyRailSlope) * 180.0 / System.Math.PI;
            double midZ = (zFront + zBack) * 0.5;
            double midY = ySillBack + (midZ - zBack) * CanopyRailSlope;
            double railLen = System.Math.Sqrt((zFront - zBack) * (zFront - zBack) * (1.0 + CanopyRailSlope * CanopyRailSlope));
            g.Add(new BoxElement
            {
                Material = "vk_gunmetal",
                Layer = LCanopy,
                Position = new Vec3(side * 0.555, midY + 0.01, midZ),
                Size = new Vec3(0.052, 0.048, railLen),
                RotationDeg = new Vec3(-railPitchDeg, 0, 0)
            });

            foreach (double shoeZ in new[] { -2.35, -0.80 })
            {
                double shoeY = ySillBack + (shoeZ - zBack) * CanopyRailSlope;
                g.Add(new BoxElement
                {
                    Material = "vk_titanium",
                    Layer = LCanopy,
                    Position = new Vec3(side * 0.565, shoeY - 0.010, shoeZ),
                    Size = new Vec3(0.068, 0.042, 0.20),
                    RotationDeg = new Vec3(-railPitchDeg, 0, 0)
                });
            }
        }

        return (g, g.Count);
    }

    // =========================================================================
    // 5. INTEGRATED SMOOTH GULL-WING MAIN WINGS + PYLONS + WINGTIP LAUNCH RAILS
    // =========================================================================

    private static void EmitGullWingSide(List<GeometryElement> g, double side)
    {
        const string LWings = "valkyrie_wings";

        var spanUps = new Vec3[WingStations.Length];
        for (int s = 0; s < WingStations.Length; s++)
        {
            int sPrev = System.Math.Max(0, s - 1);
            int sNext = System.Math.Min(WingStations.Length - 1, s + 1);
            double dx = side * (WingStations[sNext].SpanX - WingStations[sPrev].SpanX);
            double dy = WingStations[sNext].Y - WingStations[sPrev].Y;
            double len = System.Math.Sqrt(dx * dx + dy * dy);
            spanUps[s] = new Vec3(-side * (dy / len), side * (dx / len), 0.0).Normalized();
        }

        Vec3 EvalWing(int s, int chordIdx, bool upper)
        {
            WingStation st = WingStations[s];
            var (c, t) = Airfoil[chordIdx];
            Vec3 camber = new(side * st.SpanX, st.Y, st.ZLe - c * st.Chord);
            double offset = upper ? 1.06 : -0.86;
            return camber + spanUps[s] * (offset * t * st.HalfThick);
        }

        for (int s = 0; s < WingStations.Length - 1; s++)
        {
            Vec3 midUp = (spanUps[s] + spanUps[s + 1]).Normalized();
            double v0 = WingStations[s].V, v1 = WingStations[s + 1].V;

            for (int i = 0; i < Airfoil.Length - 1; i++)
            {
                double u0 = Airfoil[i].C, u1 = Airfoil[i + 1].C;

                EmitOrientedQuad(
                    g, "vk_wing_upper", LWings,
                    EvalWing(s, i, upper: true),
                    EvalWing(s + 1, i, upper: true),
                    EvalWing(s + 1, i + 1, upper: true),
                    EvalWing(s, i + 1, upper: true),
                    new(u0, v0), new(u0, v1), new(u1, v1), new(u1, v0),
                    expectedOutward: midUp);

                EmitOrientedQuad(
                    g, "vk_wing_lower", LWings,
                    EvalWing(s, i, upper: false),
                    EvalWing(s + 1, i, upper: false),
                    EvalWing(s + 1, i + 1, upper: false),
                    EvalWing(s, i + 1, upper: false),
                    new(u0, v0), new(u0, v1), new(u1, v1), new(u1, v0),
                    expectedOutward: -midUp);
            }

            // Close trailing edge thickness watertight
            int te = Airfoil.Length - 1;
            EmitOrientedQuad(
                g, "vk_gunmetal", LWings,
                EvalWing(s, te, upper: false),
                EvalWing(s, te, upper: true),
                EvalWing(s + 1, te, upper: true),
                EvalWing(s + 1, te, upper: false),
                new(0, 0), new(0, 1), new(1, 1), new(1, 0),
                expectedOutward: -Vec3.UnitZ);
        }

        // Tip cross-section closure cap
        int tipIdx = WingStations.Length - 1;
        for (int i = 0; i < Airfoil.Length - 1; i++)
        {
            Vec3 p0L = EvalWing(tipIdx, i, false), p0U = EvalWing(tipIdx, i, true);
            Vec3 p1U = EvalWing(tipIdx, i + 1, true), p1L = EvalWing(tipIdx, i + 1, false);
            if (i == 0)
                EmitOrientedTri(g, "vk_gunmetal", LWings, p0L, p1U, p1L, new Vec3(side, 0, 0));
            else
                EmitOrientedQuad(g, "vk_gunmetal", LWings, p0L, p0U, p1U, p1L, new(0, 0), new(0, 1), new(1, 1), new(1, 0), new Vec3(side, 0, 0));
        }

        // Swept LERX leading-edge root strake sweeping inward along the fuselage chine from wing root
        g.Add(new BoxElement
        {
            Material = "vk_olive_solid",
            Layer = LWings,
            Position = new Vec3(side * 1.48, 0.56, -2.58),
            Size = new Vec3(0.24, 0.13, 1.42),
            RotationDeg = new Vec3(0, -side * 12, 0)
        });

        // Hardpoint 1: Inner swept knife-edge pylon & BRU ejector rack mating flush with Valkyrie_Apocalypse_Modernized (|X|=2.44)
        EmitAerodynamicSweptPylon(
            g, LWings, xCenter: side * 2.44,
            yTop: 0.555, zTopLead: -3.44, zTopTrail: -5.56,
            yBot: 0.085, zBotLead: -3.70, zBotTrail: -4.96,
            halfThickTop: 0.046, halfThickBot: 0.036);
        EmitFlushLaunchRack(g, LWings, xCenter: side * 2.44, yTop: 0.095, yBot: 0.036, zLead: -3.66, zTrail: -4.94, halfWidth: 0.048);
        // Sculpted titanium sway-brace clamp arms hugging Apocalypse warhead hull at Z = -3.91 & -4.59
        foreach (double zBrace in new[] { -3.91, -4.59 })
        {
            foreach (double bSide in new[] { +1.0, -1.0 })
            {
                g.Add(new BoxElement
                {
                    Material = "vk_titanium", Layer = LWings,
                    Position = new Vec3(side * 2.44 + bSide * 0.135, -0.022, zBrace),
                    Size = new Vec3(0.032, 0.155, 0.068),
                    RotationDeg = new Vec3(0, 0, -bSide * 38.0)
                });
            }
        }

        // Hardpoint 2: Mid swept knife-edge pylon & LAU-129 launch rail mating flush with Piranha_Hound_Modernized (|X|=3.5625)
        EmitAerodynamicSweptPylon(
            g, LWings, xCenter: side * 3.5625,
            yTop: 0.590, zTopLead: -4.06, zTopTrail: -5.58,
            yBot: 0.275, zBotLead: -4.20, zBotTrail: -5.44,
            halfThickTop: 0.034, halfThickBot: 0.026);
        EmitFlushLaunchRack(g, LWings, xCenter: side * 3.5625, yTop: 0.282, yBot: 0.232, zLead: -4.14, zTrail: -5.48, halfWidth: 0.032);

        // Hardpoint 3: Seamless gull-tip LAU-129 launch rail + ECM pod & nav strobe (|X|=5.845, over outer Hound at Y=-0.390)
        WingStation tip = WingStations[^1];
        double tipX = side * (tip.SpanX + 0.025); // 5.845 -> exact align with outer Hound (5.6575 + 0.1875)
        double railCenterZ = -5.38;
        Vec3 podPos = new(tipX, -0.155, railCenterZ);
        g.Add(new CylElement { Material = "vk_gunmetal", Layer = LWings, Position = podPos, Radius = 0.056, Length = 1.24, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "vk_ochre_trim", Layer = LWings, Position = podPos + new Vec3(0, 0, 0.44), Radius = 0.058, Length = 0.14, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new BoxElement { Material = side > 0 ? "vk_beacon_red" : "vk_beacon_green", Layer = LWings, Position = podPos + new Vec3(side * 0.036, 0.042, 0.56), Size = new Vec3(0.042, 0.034, 0.092) });
        // Ventral tip LAU-129 launch shoe locking flush into outer Hound dorsal T-lugs (Y=-0.242..-0.211)
        EmitFlushLaunchRack(g, LWings, xCenter: tipX, yTop: -0.180, yBot: -0.238, zLead: -4.74, zTrail: -6.02, halfWidth: 0.031);
    }

    private static void EmitAerodynamicSweptPylon(
        List<GeometryElement> g, string layer, double xCenter,
        double yTop, double zTopLead, double zTopTrail,
        double yBot, double zBotLead, double zBotTrail,
        double halfThickTop, double halfThickBot)
    {
        double zTopMid = zTopLead * 0.55 + zTopTrail * 0.45;
        double zBotMid = zBotLead * 0.55 + zBotTrail * 0.45;

        Vec3 tL = new(xCenter, yTop, zTopLead), tT = new(xCenter, yTop, zTopTrail);
        Vec3 bL = new(xCenter, yBot, zBotLead), bT = new(xCenter, yBot, zBotTrail);
        Vec3 tMP = new(xCenter + halfThickTop, yTop, zTopMid), tMN = new(xCenter - halfThickTop, yTop, zTopMid);
        Vec3 bMP = new(xCenter + halfThickBot, yBot, zBotMid), bMN = new(xCenter - halfThickBot, yBot, zBotMid);

        // +X swept diamond airfoil faces
        EmitOrientedQuad(g, "vk_sage_solid", layer, tL, tMP, bMP, bL, new(0, 1), new(0.45, 1), new(0.45, 0), new(0, 0), Vec3.UnitX);
        EmitOrientedQuad(g, "vk_gunmetal",   layer, tMP, tT, bT, bMP, new(0.45, 1), new(1, 1), new(1, 0), new(0.45, 0), Vec3.UnitX);
        // -X swept diamond airfoil faces
        EmitOrientedQuad(g, "vk_sage_solid", layer, tMN, tL, bL, bMN, new(0.45, 1), new(0, 1), new(0, 0), new(0.45, 0), -Vec3.UnitX);
        EmitOrientedQuad(g, "vk_gunmetal",   layer, tT, tMN, bMN, bT, new(1, 1), new(0.45, 1), new(0.45, 0), new(1, 0), -Vec3.UnitX);
    }

    private static void EmitFlushLaunchRack(
        List<GeometryElement> g, string layer, double xCenter,
        double yTop, double yBot, double zLead, double zTrail, double halfWidth)
    {
        double h = yTop - yBot;
        double len = zLead - zTrail;
        g.Add(new BoxElement
        {
            Material = "vk_dark_steel",
            Layer = layer,
            Position = new Vec3(xCenter, (yTop + yBot) * 0.5, (zLead + zTrail) * 0.5),
            Size = new Vec3(halfWidth * 2.0, h, len)
        });
        g.Add(new WedgeElement
        {
            Material = "vk_titanium",
            Layer = layer,
            Position = new Vec3(xCenter, (yTop + yBot) * 0.5, zLead + 0.08),
            Size = new Vec3(halfWidth * 1.9, h, 0.16),
            RotationDeg = Vec3.Zero
        });
        g.Add(new WedgeElement
        {
            Material = "vk_gunmetal",
            Layer = layer,
            Position = new Vec3(xCenter, (yTop + yBot) * 0.5, zTrail - 0.06),
            Size = new Vec3(halfWidth * 1.9, h, 0.12),
            RotationDeg = new Vec3(0, 180, 0)
        });
    }

    // =========================================================================
    // 6. GEN-5 VARIABLE-THRUST SHAPED CLOSED-THROAT NOZZLES (MATCHING REF IMAGE)
    // =========================================================================

    private static void EmitGen5EngineShroud(List<GeometryElement> g, double side)
    {
        const string LNoz = "valkyrie_nozzles";
        Vec3 center = new(side * 0.94, 0.78, 0.0);
        const int segs = 24;

        // Static nacelle cowl enclosing gimbal ball joint (-7.32 -> -7.96)
        var profile = new (double Z, double R, string Mat)[]
        {
            (-7.32, 0.80, "vk_armor_sage"),   // 0: Outer nacelle cowl front
            (-7.92, 0.74, "vk_gunmetal"),     // 1: Armored shroud shoulder
            (-7.96, 0.70, "vk_titanium"),     // 2: Stepped gimbal collar step
        };

        for (int p = 0; p < profile.Length - 1; p++)
        {
            double z0 = profile[p].Z, r0 = profile[p].R;
            double z1 = profile[p + 1].Z, r1 = profile[p + 1].R;
            string mat = profile[p + 1].Mat;

            for (int i = 0; i < segs; i++)
            {
                double a0 = 2.0 * System.Math.PI * i / segs;
                double a1 = 2.0 * System.Math.PI * (i + 1) / segs;
                Vec3 pA0 = center + new Vec3(System.Math.Cos(a0) * r0, System.Math.Sin(a0) * r0, z0);
                Vec3 pA1 = center + new Vec3(System.Math.Cos(a1) * r0, System.Math.Sin(a1) * r0, z0);
                Vec3 pB0 = center + new Vec3(System.Math.Cos(a0) * r1, System.Math.Sin(a0) * r1, z1);
                Vec3 pB1 = center + new Vec3(System.Math.Cos(a1) * r1, System.Math.Sin(a1) * r1, z1);

                double aMid = (a0 + a1) * 0.5;
                Vec3 radial = new(System.Math.Cos(aMid), System.Math.Sin(aMid), 0);
                Vec3 outward = z1 == z0 ? -Vec3.UnitZ : radial;

                EmitOrientedQuad(
                    g, mat, LNoz,
                    pA0, pA1, pB1, pB0,
                    new(i / (double)segs, 1.0),
                    new((i + 1) / (double)segs, 1.0),
                    new((i + 1) / (double)segs, 0.0),
                    new(i / (double)segs, 0.0),
                    expectedOutward: outward);
            }
        }

        // 4 sculpted slim swept gen-5 thrust-vectoring cowl clamps hugging outer shroud (dark gunmetal & titanium)
        for (int k = 0; k < 4; k++)
        {
            double ang = k * System.Math.PI * 0.5 + System.Math.PI * 0.25;
            Vec3 radial = new(System.Math.Cos(ang), System.Math.Sin(ang), 0);
            g.Add(new WedgeElement
            {
                Material = k % 2 == 0 ? "vk_gunmetal" : "vk_titanium",
                Layer = LNoz,
                Position = center + radial * 0.745 + new Vec3(0, 0, -7.82),
                Size = new Vec3(0.24, 0.08, 0.56),
                RotationDeg = new Vec3(0, 180, ang * 180.0 / System.Math.PI + 90.0)
            });
        }
    }

    private static List<GeometryElement> BuildGen5NozzleGimbalSubmodelGeometry()
    {
        const string LNoz = "valkyrie_nozzles";
        var g = new List<GeometryElement>();
        const int segs = 24;

        // Articulated gimbaled thrust-vectoring barrel centered at Z = -7.96 (local 0,0,0 -> aft exit at -0.665m)
        var profile = new (double Z, double R, string Mat)[]
        {
            ( 0.140, 0.64, "vk_dark_steel"),   // Internal gimbal spherical shroud seal (prevents gaps at max deflection)
            ( 0.000, 0.70, "vk_titanium"),     // Gimbal pivot collar
            (-0.260, 0.65, "vk_nozzle_metal"), // Gimbal vectoring ring aft (-8.22)
            (-0.300, 0.60, "vk_nozzle_metal"), // Convergent petal root (-8.26)
            (-0.665, 0.50, "vk_nozzle_metal"), // Nozzle exit rim outer (-8.625)
            (-0.665, 0.44, "vk_gunmetal"),     // Sharp nozzle exit lip (-8.625)
        };

        for (int p = 0; p < profile.Length - 1; p++)
        {
            double z0 = profile[p].Z, r0 = profile[p].R;
            double z1 = profile[p + 1].Z, r1 = profile[p + 1].R;
            string mat = profile[p + 1].Mat;

            for (int i = 0; i < segs; i++)
            {
                double a0 = 2.0 * System.Math.PI * i / segs;
                double a1 = 2.0 * System.Math.PI * (i + 1) / segs;
                Vec3 pA0 = new(System.Math.Cos(a0) * r0, System.Math.Sin(a0) * r0, z0);
                Vec3 pA1 = new(System.Math.Cos(a1) * r0, System.Math.Sin(a1) * r0, z0);
                Vec3 pB0 = new(System.Math.Cos(a0) * r1, System.Math.Sin(a0) * r1, z1);
                Vec3 pB1 = new(System.Math.Cos(a1) * r1, System.Math.Sin(a1) * r1, z1);

                double aMid = (a0 + a1) * 0.5;
                Vec3 radial = new(System.Math.Cos(aMid), System.Math.Sin(aMid), 0);
                Vec3 outward = z1 == z0 ? -Vec3.UnitZ : radial;

                EmitOrientedQuad(
                    g, mat, LNoz,
                    pA0, pA1, pB1, pB0,
                    new(i / (double)segs, 1.0),
                    new((i + 1) / (double)segs, 1.0),
                    new((i + 1) / (double)segs, 0.0),
                    new(i / (double)segs, 0.0),
                    expectedOutward: outward);
            }
        }

        // Concave glowing thrust chamber & closed core throat disk (moving with vectoring nozzle!)
        var innerBowl = new (double Z, double R, double UvRad)[]
        {
            (-0.665, 0.44, 0.475),
            (-0.380, 0.34, 0.340),
            (-0.180, 0.22, 0.195),
        };
        for (int b = 0; b < innerBowl.Length - 1; b++)
        {
            double z0 = innerBowl[b].Z, r0 = innerBowl[b].R, ur0 = innerBowl[b].UvRad;
            double z1 = innerBowl[b + 1].Z, r1 = innerBowl[b + 1].R, ur1 = innerBowl[b + 1].UvRad;
            for (int i = 0; i < segs; i++)
            {
                double a0 = 2.0 * System.Math.PI * i / segs;
                double a1 = 2.0 * System.Math.PI * (i + 1) / segs;
                double c0 = System.Math.Cos(a0), s0 = System.Math.Sin(a0);
                double c1 = System.Math.Cos(a1), s1 = System.Math.Sin(a1);

                Vec3 pA0 = new(c0 * r0, s0 * r0, z0);
                Vec3 pA1 = new(c1 * r0, s1 * r0, z0);
                Vec3 pB0 = new(c0 * r1, s0 * r1, z1);
                Vec3 pB1 = new(c1 * r1, s1 * r1, z1);
                double aMid = (a0 + a1) * 0.5;
                Vec3 outward = (-new Vec3(System.Math.Cos(aMid), System.Math.Sin(aMid), 0) * 0.78 - Vec3.UnitZ * 0.62).Normalized();

                EmitOrientedQuad(
                    g, "vk_nozzle_core_glow", LNoz,
                    pA0, pA1, pB1, pB0,
                    new(0.5 + ur0 * c0, 0.5 + ur0 * s0),
                    new(0.5 + ur0 * c1, 0.5 + ur0 * s1),
                    new(0.5 + ur1 * c1, 0.5 + ur1 * s1),
                    new(0.5 + ur1 * c0, 0.5 + ur1 * s0),
                    expectedOutward: outward);
            }
        }

        Vec3 diskCenter = new(0, 0, innerBowl[^1].Z);
        double rCore = innerBowl[^1].R, urCore = innerBowl[^1].UvRad;
        for (int i = 0; i < segs; i++)
        {
            double a0 = 2.0 * System.Math.PI * i / segs;
            double a1 = 2.0 * System.Math.PI * (i + 1) / segs;
            double c0 = System.Math.Cos(a0), s0 = System.Math.Sin(a0);
            double c1 = System.Math.Cos(a1), s1 = System.Math.Sin(a1);
            Vec3 v0 = diskCenter + new Vec3(c0 * rCore, s0 * rCore, 0);
            Vec3 v1 = diskCenter + new Vec3(c1 * rCore, s1 * rCore, 0);
            EmitOrientedTri(
                g, "vk_nozzle_core_glow", LNoz,
                diskCenter, v0, v1,
                expectedOutward: -Vec3.UnitZ,
                uv1: new(0.5, 0.5),
                uv2: new(0.5 + urCore * c0, 0.5 + urCore * s0),
                uv3: new(0.5 + urCore * c1, 0.5 + urCore * s1));
        }

        // 6 radial vectoring actuator linkage struts attached to gimbal barrel
        for (int k = 0; k < 6; k++)
        {
            double ang = k * System.Math.PI / 3.0;
            Vec3 radial = new(System.Math.Cos(ang), System.Math.Sin(ang), 0);
            g.Add(new CylElement
            {
                Material = "vk_titanium",
                Layer = LNoz,
                Position = radial * 0.68 + new Vec3(0, 0, -0.16),
                Radius = 0.026,
                Length = 0.42,
                Segments = 8,
                RotationDeg = new Vec3(90, 0, 0)
            });
        }

        return g;
    }

    private static void EmitAftTransomAndSpineStinger(List<GeometryElement> g)
    {
        const string LHull = "valkyrie_hull";
        // Sealed aft fuselage transom & sleek tapered gunmetal beaver-tail spine stinger between twin engine nozzles
        g.Add(new BoxElement { Material = "vk_gunmetal", Layer = LHull, Position = new Vec3(0.0, 0.78, -7.96), Size = new Vec3(2.85, 1.48, 0.22) });
        g.Add(new WedgeElement
        {
            Material = "vk_titanium",
            Layer = LHull,
            Position = new Vec3(0.0, 0.90, -8.28),
            Size = new Vec3(0.32, 0.42, 0.64),
            RotationDeg = new Vec3(0, 180, 0)
        });
        g.Add(new BoxElement { Material = "vk_dark_steel", Layer = LHull, Position = new Vec3(0.0, 0.66, -8.14), Size = new Vec3(0.36, 0.28, 0.36) });
    }

    // =========================================================================
    // 7. ORIENTED PRIMITIVE HELPERS
    // =========================================================================

    private static void EmitOrientedQuad(
        List<GeometryElement> g, string material, string layer,
        Vec3 p1, Vec3 p2, Vec3 p3, Vec3 p4,
        Vec2 uv1, Vec2 uv2, Vec2 uv3, Vec2 uv4,
        Vec3 expectedOutward)
    {
        Vec3 faceN = Vec3.Cross(p2 - p1, p3 - p1);
        bool flip = Vec3.Dot(faceN, expectedOutward) < 0;
        g.Add(new QuadElement
        {
            Material = material,
            Layer = layer,
            P1 = p1,
            P2 = flip ? p4 : p2,
            P3 = p3,
            P4 = flip ? p2 : p4,
            HasExplicitUv = true,
            Uv1 = uv1,
            Uv2 = flip ? uv4 : uv2,
            Uv3 = uv3,
            Uv4 = flip ? uv2 : uv4
        });
    }

    private static void EmitOrientedTri(
        List<GeometryElement> g, string material, string layer,
        Vec3 p1, Vec3 p2, Vec3 p3, Vec3 expectedOutward,
        Vec2? uv1 = null, Vec2? uv2 = null, Vec2? uv3 = null)
    {
        bool flip = Vec3.Dot(Vec3.Cross(p2 - p1, p3 - p1), expectedOutward) < 0;
        bool hasUv = uv1.HasValue && uv2.HasValue && uv3.HasValue;
        g.Add(new TriElement
        {
            Material = material,
            Layer = layer,
            P1 = p1,
            P2 = flip ? p3 : p2,
            P3 = flip ? p2 : p3,
            HasExplicitUv = hasUv,
            Uv1 = uv1 ?? default,
            Uv2 = (flip ? uv3 : uv2) ?? default,
            Uv3 = (flip ? uv2 : uv3) ?? default
        });
    }
}
