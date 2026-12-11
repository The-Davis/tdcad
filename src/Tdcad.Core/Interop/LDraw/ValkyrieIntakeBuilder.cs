using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record ValkyrieIntakeBuildReport(
    string IntakePath,
    string TexturesDirectory,
    int TotalElements,
    int TurbineElements,
    int TextureFilesGenerated);

/// <summary>
/// Aerodynamic modernization builder for the F-9 Carrier Fighter - Valkyrie's F-16 style smiling-D belly
/// air intake (<c>Valkyrie_Intake_Modernized.tdcad</c>), complete with boundary-layer splitter plate, diverter
/// struts, hollow acoustic S-duct liner, and an articulated 18-blade compressor turbine submodel
/// (<c>valkyrie_intake_turbine</c>) rigged for high-speed rotation.
/// </summary>
public static class ValkyrieIntakeBuilder
{
    public const string IntakeFileName = "Valkyrie_Intake_Modernized.tdcad";
    public const string TurbineSubmodelName = "valkyrie_intake_turbine";

    // Mounted in Valkyrie root assemblies aligned with Valkyrie_Body_Modernized/Parked (X_sym = -0.1875, +Z forward).
    public static readonly Vec3 IntakeWorldPos = ValkyrieBodyBuilder.BodyWorldPos;

    // Compressor turbine rotation center relative to IntakeWorldPos. Spins around local +Z.
    public static readonly Vec3 TurbinePivotLocal = new(0.0, -0.54, -2.35);

    private const int PerimSegs = 20;

    private readonly record struct CowlStation(
        double ZTop,
        double ZBot,
        double HalfW,
        double YTop,
        double YBot,
        double ShoulderDrop,
        double V);

    private static readonly CowlStation[] CowlStations =
    [
        new(ZTop: -1.62, ZBot: -1.80, HalfW: 0.68, YTop: -0.24, YBot: -0.94, ShoulderDrop: 0.14, V: 1.00), // 0: F-16 oblique smiling-D lip collar
        new(ZTop: -2.02, ZBot: -2.06, HalfW: 0.78, YTop: -0.14, YBot: -0.93, ShoulderDrop: 0.12, V: 0.90), // 1: Diverter blend / compressor collar
        new(ZTop: -2.65, ZBot: -2.65, HalfW: 0.83, YTop: -0.14, YBot: -0.91, ShoulderDrop: 0.11, V: 0.76), // 2: Full trunk section
        new(ZTop: -3.55, ZBot: -3.55, HalfW: 0.84, YTop: -0.14, YBot: -0.87, ShoulderDrop: 0.11, V: 0.58), // 3: Mid belly trunk
        new(ZTop: -4.45, ZBot: -4.45, HalfW: 0.82, YTop: -0.14, YBot: -0.82, ShoulderDrop: 0.11, V: 0.41), // 4: Pre-main-bay transition
        new(ZTop: -5.05, ZBot: -5.05, HalfW: 0.78, YTop: -0.13, YBot: -0.74, ShoulderDrop: 0.10, V: 0.30), // 5: Main bay inboard clearance (< 1.08m)
        new(ZTop: -5.85, ZBot: -5.85, HalfW: 0.64, YTop: -0.13, YBot: -0.54, ShoulderDrop: 0.08, V: 0.17), // 6: Aft sponson taper
        new(ZTop: -6.50, ZBot: -6.50, HalfW: 0.42, YTop: -0.13, YBot: -0.34, ShoulderDrop: 0.05, V: 0.07), // 7: Belly fillet taper
        new(ZTop: -7.05, ZBot: -7.05, HalfW: 0.18, YTop: -0.13, YBot: -0.18, ShoulderDrop: 0.01, V: 0.00), // 8: Aft keel merge into engine tunnel
    ];

    public static ValkyrieIntakeBuildReport BuildStandaloneIntake(string modelDirectory)
    {
        Directory.CreateDirectory(modelDirectory);
        string texDir = Path.Combine(modelDirectory, "textures");
        IndustrialTextureGenerator.GenerateValkyrieIntakeAndGearTextures(texDir);

        var (source, totalCount, turbineCount) = GenerateIntakeTdcadSource();
        string outPath = Path.Combine(modelDirectory, IntakeFileName);
        File.WriteAllText(outPath, source, Encoding.UTF8);

        return new ValkyrieIntakeBuildReport(
            IntakePath: outPath,
            TexturesDirectory: texDir,
            TotalElements: totalCount,
            TurbineElements: turbineCount,
            TextureFilesGenerated: 3);
    }

    public static List<MaterialDef> BuildMaterials() =>
    [
        new() { Name = "vi_cowl_olive",  Color = new Color4(0.95f, 0.97f, 0.94f, 1f), Roughness = 0.52f, Metallic = 0.42f, TexturePath = "textures/valkyrie_intake_cowl.png" },
        new() { Name = "vi_duct_liner",  Color = new Color4(0.96f, 0.97f, 0.98f, 1f), Roughness = 0.40f, Metallic = 0.72f, TexturePath = "textures/valkyrie_intake_liner.png" },
        new() { Name = "vi_lip_titanium",Color = new Color4(0.58f, 0.63f, 0.70f, 1f), Roughness = 0.24f, Metallic = 0.92f },
        new() { Name = "vi_fan_blade",   Color = new Color4(0.70f, 0.75f, 0.82f, 1f), Roughness = 0.20f, Metallic = 0.94f },
        new() { Name = "vi_chrome",      Color = new Color4(0.86f, 0.90f, 0.95f, 1f), Roughness = 0.12f, Metallic = 0.96f },
        new() { Name = "vi_gunmetal",    Color = new Color4(0.22f, 0.25f, 0.29f, 1f), Roughness = 0.40f, Metallic = 0.84f },
        new() { Name = "vi_dark_throat", Color = new Color4(0.10f, 0.12f, 0.15f, 1f), Roughness = 0.62f, Metallic = 0.50f },
        new() { Name = "vi_ochre_trim",  Color = new Color4(0.84f, 0.62f, 0.16f, 1f), Roughness = 0.36f, Metallic = 0.34f },
        new() { Name = "vi_warning_red", Color = new Color4(0.82f, 0.18f, 0.15f, 1f), Roughness = 0.38f, Metallic = 0.25f },
    ];

    public static (string Source, int TotalElements, int TurbineElements) GenerateIntakeTdcadSource()
    {
        var sb = new StringBuilder(65_536);
        const string LIntake = "valkyrie_intake";
        const string LTurbine = "valkyrie_intake_turbine";

        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# F-9 CARRIER FIGHTER - VALKYRIE — MODERNIZED F-16 BELLY INTAKE & TURBINE");
        sb.AppendLine("# Boundary-Layer Splitter/Diverter + Hollow Acoustic S-Duct + 18-Blade Fan");
        sb.AppendLine("# Rigged Spin Axis: #valkyrie_intake_turbine around +Z at PT valkyrie_turbine_pivot");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        foreach (var mat in BuildMaterials())
            sb.AppendLine(TdcadSerializer.SerializeElement(mat));
        sb.AppendLine();
        sb.AppendLine($"LAYER {LIntake}");
        sb.AppendLine($"LAYER {LTurbine}");
        sb.AppendLine();

        // 1. Articulated Spinning Compressor Fan Submodel
        var turbineElems = BuildTurbineSubmodelGeometry(LTurbine);
        sb.AppendLine($"BEGIN SUBMODEL {TurbineSubmodelName}");
        foreach (var el in turbineElems)
            sb.AppendLine(TdcadSerializer.SerializeElement(el));
        sb.AppendLine("END SUBMODEL");
        sb.AppendLine();

        // 2. Static F-16 Intake Cowl, Boundary-Layer Diverter, Hollow Duct Liner & Greebling
        var staticElems = new List<GeometryElement>();
        EmitBoundaryLayerSplitterAndDiverter(staticElems, LIntake);
        EmitOuterCowlLoft(staticElems, LIntake);
        EmitTitaniumLipAndHollowDuctLiner(staticElems, LIntake);
        EmitExteriorGreebling(staticElems, LIntake);

        int count = 0;
        void Emit(TdcadElement el)
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(el));
            count++;
        }

        foreach (var el in staticElems)
            Emit(el);

        // Rigging anchor & inline reference placing spinning compressor fan cleanly inside duct barrel
        Emit(new PtElement { Name = "valkyrie_turbine_pivot", Position = TurbinePivotLocal, Layer = LTurbine });
        Emit(new PtElement { Name = "valkyrie_intake_mouth", Position = new Vec3(0.0, -0.56, -1.70), Layer = LIntake });
        Emit(new RefElement
        {
            Target = $"#{TurbineSubmodelName}",
            Position = TurbinePivotLocal,
            RotationDeg = Vec3.Zero,
            Layer = LTurbine
        });

        return (sb.ToString(), count, turbineElems.Count);
    }

    // =========================================================================
    // 1. ARTICULATED 18-BLADE COMPRESSOR FAN & SPIRAL SPINNER SUBMODEL
    // =========================================================================

    private static List<GeometryElement> BuildTurbineSubmodelGeometry(string layer)
    {
        var g = new List<GeometryElement>();

        // Rotor hub drum & solid dark backing shroud disk (rotates cleanly around local +Z)
        g.Add(new CylElement { Material = "vi_gunmetal",    Layer = layer, Position = new Vec3(0, 0, -0.02), Radius = 0.105, Length = 0.16,  Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "vi_dark_throat", Layer = layer, Position = new Vec3(0, 0, -0.09), Radius = 0.324, Length = 0.024, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });

        // Multi-ring conical spinner (+0.04 -> +0.24) with high-visibility amber spiral spin-indicator stripe
        var spinnerProfile = new (double Z, double R)[]
        {
            (0.040, 0.104),
            (0.095, 0.088),
            (0.150, 0.062),
            (0.202, 0.032),
            (0.240, 0.012),
        };
        const int spinSegs = 16;
        for (int s = 0; s < spinnerProfile.Length - 1; s++)
        {
            double z0 = spinnerProfile[s].Z, r0 = spinnerProfile[s].R;
            double z1 = spinnerProfile[s + 1].Z, r1 = spinnerProfile[s + 1].R;
            for (int i = 0; i < spinSegs; i++)
            {
                double a0 = 2.0 * System.Math.PI * i / spinSegs;
                double a1 = 2.0 * System.Math.PI * (i + 1) / spinSegs;
                // Spiral phase wraps around spinner cone so rotation is unmistakable in motion!
                int spiralSegA = (s * 2) % spinSegs;
                int spiralSegB = (spiralSegA + 1) % spinSegs;
                string mat = (i == spiralSegA || i == spiralSegB) ? "vi_ochre_trim" : "vi_dark_throat";

                Vec3 pA0 = new(System.Math.Cos(a0) * r0, System.Math.Sin(a0) * r0, z0);
                Vec3 pA1 = new(System.Math.Cos(a1) * r0, System.Math.Sin(a1) * r0, z0);
                Vec3 pB0 = new(System.Math.Cos(a0) * r1, System.Math.Sin(a0) * r1, z1);
                Vec3 pB1 = new(System.Math.Cos(a1) * r1, System.Math.Sin(a1) * r1, z1);
                double aMid = (a0 + a1) * 0.5;
                Vec3 outDir = new Vec3(System.Math.Cos(aMid), System.Math.Sin(aMid), 0.55).Normalized();
                EmitOrientedQuad(g, mat, layer, pA0, pA1, pB1, pB0, new(0, 0), new(1, 0), new(1, 1), new(0, 1), outDir);
            }
        }
        g.Add(new CylElement { Material = "vi_chrome", Layer = layer, Position = new Vec3(0, 0, 0.242), Radius = 0.013, Length = 0.018, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });

        // 18 twisted wide-chord titanium compressor fan blades (r = 0.095 .. 0.320, chord = 0.092m, pitch = 32 -> 46 deg)
        const int bladeCount = 18;
        const double rRoot = 0.095;
        const double rTip = 0.320;
        const double halfChord = 0.046;
        const double halfThick = 0.007;

        for (int b = 0; b < bladeCount; b++)
        {
            double baseAngle = 2.0 * System.Math.PI * b / bladeCount;
            Vec3 radial = new(System.Math.Cos(baseAngle), System.Math.Sin(baseAngle), 0.0);
            Vec3 tang = new(-System.Math.Sin(baseAngle), System.Math.Cos(baseAngle), 0.0);
            Vec3 fwd = Vec3.UnitZ;

            void EvalBladeCorners(double r, double twistDeg, out Vec3 leF, out Vec3 teF, out Vec3 teB, out Vec3 leB)
            {
                double rad = twistDeg * System.Math.PI / 180.0;
                Vec3 chordDir = (fwd * System.Math.Cos(rad) + tang * System.Math.Sin(rad)).Normalized();
                Vec3 thickDir = (-fwd * System.Math.Sin(rad) + tang * System.Math.Cos(rad)).Normalized();
                Vec3 center = radial * r;
                Vec3 le = center + chordDir * halfChord;
                Vec3 te = center - chordDir * halfChord;
                leF = le + thickDir * halfThick;
                leB = le - thickDir * halfThick;
                teF = te + thickDir * (halfThick * 0.72);
                teB = te - thickDir * (halfThick * 0.72);
            }

            EvalBladeCorners(rRoot, 32.0, out var rLeF, out var rTeF, out var rTeB, out var rLeB);
            EvalBladeCorners(rTip,  46.0, out var tLeF, out var tTeF, out var tTeB, out var tLeB);

            Vec3 faceNormalEstimate = (tang * 0.75 + fwd * 0.65).Normalized();
            // Front pressure surface & aft suction surface
            EmitOrientedQuad(g, "vi_fan_blade",    layer, rLeF, rTeF, tTeF, tLeF, new(0, 0), new(1, 0), new(1, 1), new(0, 1),  faceNormalEstimate);
            EmitOrientedQuad(g, "vi_fan_blade",    layer, rTeB, rLeB, tLeB, tTeB, new(0, 0), new(1, 0), new(1, 1), new(0, 1), -faceNormalEstimate);
            // Polished chrome leading edge & dark trailing edge & titanium tip cap
            EmitOrientedQuad(g, "vi_chrome",       layer, rLeB, rLeF, tLeF, tLeB, new(0, 0), new(1, 0), new(1, 1), new(0, 1),  fwd);
            EmitOrientedQuad(g, "vi_gunmetal",     layer, rTeF, rTeB, tTeB, tTeF, new(0, 0), new(1, 0), new(1, 1), new(0, 1), -fwd);
            EmitOrientedQuad(g, "vi_lip_titanium", layer, tLeB, tLeF, tTeF, tTeB, new(0, 0), new(1, 0), new(1, 1), new(0, 1),  radial);
        }

        return g;
    }

    // =========================================================================
    // 2. BOUNDARY-LAYER SPLITTER PLATE & DIVERTER STRUTS
    // =========================================================================

    private static void EmitBoundaryLayerSplitterAndDiverter(List<GeometryElement> g, string layer)
    {
        // Razor-edged supersonic splitter plate beneath fuselage belly (Z = -1.36 .. -1.86)
        g.Add(new BoxElement { Material = "vi_gunmetal", Layer = layer, Position = new Vec3(0.0, -0.185, -1.62), Size = new Vec3(0.84, 0.036, 0.44) });
        g.Add(new WedgeElement { Material = "vi_lip_titanium", Layer = layer, Position = new Vec3(0.0, -0.195, -1.33), Size = new Vec3(0.76, 0.036, 0.16), RotationDeg = new Vec3(0, 0, 180) });

        // Twin angled titanium boundary-layer diverter struts bridging fuselage splitter (Y=-0.185) to intake upper lip (Y=-0.245)
        foreach (double side in new[] { +1.0, -1.0 })
        {
            g.Add(new BoxElement { Material = "vi_lip_titanium", Layer = layer, Position = new Vec3(side * 0.28, -0.22, -1.66), Size = new Vec3(0.044, 0.088, 0.34), RotationDeg = new Vec3(0, 0, -side * 12) });
        }
        // Center diverter splitter pylon inside the 6cm boundary-layer bleed gap
        g.Add(new BoxElement { Material = "vi_dark_throat", Layer = layer, Position = new Vec3(0.0, -0.22, -1.78), Size = new Vec3(0.24, 0.08, 0.28) });
    }

    // =========================================================================
    // 3. F-16 "SMILING D" OUTER COWL LOFT
    // =========================================================================

    private static Vec3[] EvalSmilingDCowlRing(CowlStation st)
    {
        var pts = new Vec3[PerimSegs];
        for (int i = 0; i < PerimSegs; i++)
        {
            double theta = 2.0 * System.Math.PI * i / PerimSegs; // 0 = top center, pi = bottom keel
            double sinT = System.Math.Sin(theta);
            double cosT = System.Math.Cos(theta);

            double x = sinT * st.HalfW;
            double y;
            if (cosT >= 0.0)
            {
                // Top deck & upper cheek "smile": flat/gently crowned across top center, dipping to cheekbones at |X|=HalfW
                double shoulderY = st.YTop - st.ShoulderDrop;
                double tEdge = System.Math.Abs(sinT);
                y = st.YTop + (shoulderY - st.YTop) * System.Math.Pow(tEdge, 1.55);
            }
            else
            {
                // Deep smooth D-chin elliptical lower bowl from cheekbones down to YBot keel
                double shoulderY = st.YTop - st.ShoulderDrop;
                double d = -cosT; // 0 at sides -> 1 at belly keel
                y = shoulderY + (st.YBot - shoulderY) * System.Math.Pow(d, 0.88);
            }

            double z = st.ZTop + (st.ZBot - st.ZTop) * (0.5 - 0.5 * cosT);
            pts[i] = new Vec3(x, y, z);
        }
        return pts;
    }

    private static void EmitOuterCowlLoft(List<GeometryElement> g, string layer)
    {
        var rings = CowlStations.Select(EvalSmilingDCowlRing).ToArray();
        for (int s = 0; s < CowlStations.Length - 1; s++)
        {
            double v0 = CowlStations[s].V;
            double v1 = CowlStations[s + 1].V;
            Vec3 centerMid = new(0.0, (CowlStations[s].YTop + CowlStations[s].YBot + CowlStations[s + 1].YTop + CowlStations[s + 1].YBot) * 0.25,
                (CowlStations[s].ZTop + CowlStations[s + 1].ZTop) * 0.5);

            for (int i = 0; i < PerimSegs; i++)
            {
                int next = (i + 1) % PerimSegs;
                Vec3 pA0 = rings[s][i];
                Vec3 pA1 = rings[s][next];
                Vec3 pB0 = rings[s + 1][i];
                Vec3 pB1 = rings[s + 1][next];

                double u0 = i / (double)PerimSegs;
                double u1 = (i + 1) / (double)PerimSegs;
                Vec3 outDir = ((pA0 + pA1 + pB0 + pB1) * 0.25 - centerMid).Normalized();

                EmitOrientedQuad(
                    g, "vi_cowl_olive", layer,
                    pA0, pA1, pB1, pB0,
                    new(u0, v0), new(u1, v0), new(u1, v1), new(u0, v1),
                    expectedOutward: outDir);
            }
        }

        // Seal aft keel cap at station [^1] (Z = -7.05) cleanly
        Vec3[] aftRing = rings[^1];
        Vec3 aftCap = new(0.0, (CowlStations[^1].YTop + CowlStations[^1].YBot) * 0.5, -7.12);
        for (int i = 0; i < PerimSegs; i++)
        {
            int next = (i + 1) % PerimSegs;
            EmitOrientedTri(g, "vi_cowl_olive", layer, aftCap, aftRing[next], aftRing[i], expectedOutward: -Vec3.UnitZ);
        }
    }

    // =========================================================================
    // 4. MACHINED TITANIUM LIP COLLAR & HOLLOW S-DUCT LINER
    // =========================================================================

    private static Vec3[] EvalDuctSection(double blendCircular, double halfW, double yTop, double yBot, double shoulderDrop, double zTop, double zBot, double circleR, double circleCY)
    {
        var pts = new Vec3[PerimSegs];
        for (int i = 0; i < PerimSegs; i++)
        {
            double theta = 2.0 * System.Math.PI * i / PerimSegs;
            double sinT = System.Math.Sin(theta);
            double cosT = System.Math.Cos(theta);

            // D-mouth coordinates
            double dx = sinT * halfW;
            double dy;
            double shoulderY = yTop - shoulderDrop;
            if (cosT >= 0.0)
                dy = yTop + (shoulderY - yTop) * System.Math.Pow(System.Math.Abs(sinT), 1.55);
            else
                dy = shoulderY + (yBot - shoulderY) * System.Math.Pow(-cosT, 0.88);
            double dz = zTop + (zBot - zTop) * (0.5 - 0.5 * cosT);

            // Circular compressor barrel coordinates centered at (0, circleCY)
            double cx = sinT * circleR;
            double cy = circleCY + cosT * circleR;
            double cz = zTop;

            double x = dx + (cx - dx) * blendCircular;
            double y = dy + (cy - dy) * blendCircular;
            double z = dz + (cz - dz) * blendCircular;
            pts[i] = new Vec3(x, y, z);
        }
        return pts;
    }

    private static void EmitTitaniumLipAndHollowDuctLiner(List<GeometryElement> g, string layer)
    {
        Vec3[] outerFront = EvalSmilingDCowlRing(CowlStations[0]);
        // Rounded titanium leading-edge highlight crown ring (+0.045m forward lip bevel)
        Vec3[] crownRing = EvalDuctSection(
            blendCircular: 0.0, halfW: 0.625, yTop: -0.265, yBot: -0.905, shoulderDrop: 0.13,
            zTop: -1.575, zBot: -1.755, circleR: 0.335, circleCY: -0.54);
        // Inner lip throat edge
        Vec3[] innerLip = EvalDuctSection(
            blendCircular: 0.0, halfW: 0.565, yTop: -0.305, yBot: -0.860, shoulderDrop: 0.12,
            zTop: -1.625, zBot: -1.805, circleR: 0.335, circleCY: -0.54);

        for (int i = 0; i < PerimSegs; i++)
        {
            int next = (i + 1) % PerimSegs;
            EmitOrientedQuad(g, "vi_lip_titanium", layer, outerFront[i], outerFront[next], crownRing[next], crownRing[i],
                new(0, 0), new(1, 0), new(1, 1), new(0, 1), expectedOutward: Vec3.UnitZ);

            Vec3 lipInward = (new Vec3(0, -0.54, -1.68) - crownRing[i] + Vec3.UnitZ * 0.4).Normalized();
            EmitOrientedQuad(g, "vi_lip_titanium", layer, crownRing[i], crownRing[next], innerLip[next], innerLip[i],
                new(0, 0), new(1, 0), new(1, 1), new(0, 1), expectedOutward: lipInward);
        }

        // 5-station hollow S-duct morphing smoothly from smiling-D mouth -> R=0.335m circular fan barrel at Z=-2.65
        var ductRings = new (Vec3[] Ring, double V, double CY, double ZMid)[]
        {
            (innerLip, 1.00, -0.56, -1.70),
            (EvalDuctSection(0.32, 0.49, -0.31, -0.82, 0.10, -1.86, -1.94, 0.335, -0.54), 0.72, -0.55, -1.90),
            (EvalDuctSection(0.75, 0.40, -0.25, -0.84, 0.05, -2.08, -2.10, 0.335, -0.54), 0.44, -0.54, -2.09),
            (EvalDuctSection(1.00, 0.335,-0.205,-0.875,0.00, -2.28, -2.28, 0.335, -0.54), 0.22, -0.54, -2.28),
            (EvalDuctSection(1.00, 0.335,-0.205,-0.875,0.00, -2.65, -2.65, 0.335, -0.54), 0.00, -0.54, -2.65),
        };

        for (int s = 0; s < ductRings.Length - 1; s++)
        {
            Vec3[] rA = ductRings[s].Ring;
            Vec3[] rB = ductRings[s + 1].Ring;
            double v0 = ductRings[s].V, v1 = ductRings[s + 1].V;
            Vec3 axisMid = new(0.0, (ductRings[s].CY + ductRings[s + 1].CY) * 0.5, (ductRings[s].ZMid + ductRings[s + 1].ZMid) * 0.5);

            for (int i = 0; i < PerimSegs; i++)
            {
                int next = (i + 1) % PerimSegs;
                Vec3 quadMid = (rA[i] + rA[next] + rB[i] + rB[next]) * 0.25;
                Vec3 inward = (axisMid - quadMid).Normalized(); // INWARD-facing duct wall!
                EmitOrientedQuad(
                    g, "vi_duct_liner", layer,
                    rA[i], rA[next], rB[next], rB[i],
                    new(i / (double)PerimSegs, v0),
                    new((i + 1) / (double)PerimSegs, v0),
                    new((i + 1) / (double)PerimSegs, v1),
                    new(i / (double)PerimSegs, v1),
                    expectedOutward: inward);
            }
        }

        // Fixed rear stator guide vanes behind rotor + solid dark compressor bulkhead cap at Z = -2.65
        const int statorCount = 12;
        Vec3 hubCenter = new(0.0, -0.54, -2.52);
        for (int v = 0; v < statorCount; v++)
        {
            double ang = 2.0 * System.Math.PI * v / statorCount;
            double x = hubCenter.X + System.Math.Cos(ang) * 0.215;
            double y = hubCenter.Y + System.Math.Sin(ang) * 0.215;
            g.Add(new BoxElement
            {
                Material = "vi_gunmetal",
                Layer = layer,
                Position = new Vec3(x, y, hubCenter.Z),
                Size = new Vec3(0.22, 0.016, 0.12),
                RotationDeg = new Vec3(0, 0, ang * 180.0 / System.Math.PI)
            });
        }
        g.Add(new CylElement { Material = "vi_gunmetal", Layer = layer, Position = new Vec3(0, -0.54, -2.54), Radius = 0.11, Length = 0.20, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });

        Vec3[] backRing = ductRings[^1].Ring;
        Vec3 capCenter = new(0.0, -0.54, -2.65);
        for (int i = 0; i < PerimSegs; i++)
        {
            int next = (i + 1) % PerimSegs;
            EmitOrientedTri(g, "vi_dark_throat", layer, capCenter, backRing[i], backRing[next], expectedOutward: Vec3.UnitZ);
        }
    }

    // =========================================================================
    // 5. EXTERIOR VENTRAL STRAKES, BLEED LOUVERS & AOA PROBES
    // =========================================================================

    private static void EmitExteriorGreebling(List<GeometryElement> g, string layer)
    {
        foreach (double side in new[] { +1.0, -1.0 })
        {
            // Ventral keel protective rubbing strakes contoured flush along belly taper (Z = -2.30 .. -4.40)
            g.Add(new BoxElement { Material = "vi_gunmetal", Layer = layer, Position = new Vec3(side * 0.32, -0.82, -3.35), Size = new Vec3(0.048, 0.044, 2.10), RotationDeg = new Vec3(2.8, 0, 0) });
            g.Add(new BoxElement { Material = "vi_lip_titanium", Layer = layer, Position = new Vec3(side * 0.32, -0.82, -2.21), Size = new Vec3(0.046, 0.038, 0.18), RotationDeg = new Vec3(22, 0, 0) });

            // Forward AOA total-temperature pitot probes & intake danger stripe decals on flanks
            g.Add(new BoxElement { Material = "vi_warning_red", Layer = layer, Position = new Vec3(side * 0.77, -0.44, -2.15), Size = new Vec3(0.014, 0.11, 0.24) });
            g.Add(new CylElement { Material = "vi_chrome",      Layer = layer, Position = new Vec3(side * 0.80, -0.54, -2.02), Radius = 0.012, Length = 0.16, Segments = 8, RotationDeg = new Vec3(90, 0, 0) });

            // Upper side boundary-layer bleed louvers & aft ECS cooling scoop
            for (int k = 0; k < 3; k++)
            {
                g.Add(new BoxElement { Material = "vi_dark_throat", Layer = layer, Position = new Vec3(side * 0.81, -0.25, -2.92 - k * 0.26), Size = new Vec3(0.028, 0.065, 0.14), RotationDeg = new Vec3(0, 0, -side * 12) });
            }
            g.Add(new BoxElement { Material = "vi_gunmetal", Layer = layer, Position = new Vec3(side * 0.60, -0.34, -5.55), Size = new Vec3(0.09, 0.10, 0.42), RotationDeg = new Vec3(0, -side * 8, 0) });
        }
    }

    // =========================================================================
    // 6. ORIENTED PRIMITIVE HELPERS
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
        Vec3 p1, Vec3 p2, Vec3 p3, Vec3 expectedOutward)
    {
        bool flip = Vec3.Dot(Vec3.Cross(p2 - p1, p3 - p1), expectedOutward) < 0;
        g.Add(new TriElement
        {
            Material = material,
            Layer = layer,
            P1 = p1,
            P2 = flip ? p3 : p2,
            P3 = flip ? p2 : p3,
            HasExplicitUv = false
        });
    }
}
