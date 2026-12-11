using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record ValkyrieTailBuildReport(
    string LeftTailPath,
    string RightTailPath,
    string TexturesDirectory,
    int LeftElements,
    int RightElements,
    int TextureFilesGenerated);

/// <summary>
/// Aerodynamic modernization builder for the F-9 Carrier Fighter - Valkyrie's twin gull-wing tailfins
/// (<c>Valkyrie_Tail_Left_Modernized.tdcad</c> and <c>Valkyrie_Tail_Right_Modernized.tdcad</c>), replacing
/// the four legacy hinged LEGO tail segments (<c>Valkyrie_Tail_Bottom/Top_Left/Right.tdcad</c>) with two
/// continuous curved supersonic gull-wing airfoil stabilizers textured in the Avenger-faction Piranha scheme.
/// </summary>
public static class ValkyrieTailBuilder
{
    public const string LeftTailFileName = "Valkyrie_Tail_Left_Modernized.tdcad";
    public const string RightTailFileName = "Valkyrie_Tail_Right_Modernized.tdcad";

    // Mounting coordinates on Valkyrie_Body rear deck (symmetry plane X = -0.1875, +Z forward)
    public static readonly Vec3 LeftTailMountPos = new(0.6925, 1.56, -6.85);
    public static readonly Vec3 RightTailMountPos = new(-1.0675, 1.56, -6.85);

    private readonly record struct FinStation(double SpanR, double Y, double ZLe, double Chord, double HalfThick, double V);

    // 11-station continuous smooth gull-wing curve: tucks cleanly over the legacy hull hinge shoulder at ~42 deg
    // upward dihedral, blends seamlessly through a gradual gull elbow, and flares into a thin supersonic outer stabilizer.
    private static readonly FinStation[] Stations =
    [
        new(SpanR: -0.10, Y: -0.06, ZLe:  1.06, Chord: 2.22, HalfThick: 0.105, V: 0.000), // 0: Hull root saddle embed
        new(SpanR:  0.02, Y:  0.04, ZLe:  1.00, Chord: 2.12, HalfThick: 0.090, V: 0.075), // 1: Root fillet exit
        new(SpanR:  0.22, Y:  0.22, ZLe:  0.86, Chord: 1.94, HalfThick: 0.076, V: 0.180), // 2: Inner gull climb
        new(SpanR:  0.44, Y:  0.44, ZLe:  0.69, Chord: 1.75, HalfThick: 0.066, V: 0.295), // 3: Mid climb (~45 deg)
        new(SpanR:  0.68, Y:  0.67, ZLe:  0.50, Chord: 1.56, HalfThick: 0.058, V: 0.415), // 4: Upper climb ease-in
        new(SpanR:  0.90, Y:  0.85, ZLe:  0.32, Chord: 1.39, HalfThick: 0.052, V: 0.525), // 5: Lower gull elbow curve
        new(SpanR:  1.12, Y:  0.96, ZLe:  0.15, Chord: 1.24, HalfThick: 0.047, V: 0.625), // 6: Gull elbow crest
        new(SpanR:  1.36, Y:  1.00, ZLe: -0.02, Chord: 1.12, HalfThick: 0.043, V: 0.725), // 7: Elbow-to-level blend
        new(SpanR:  1.62, Y:  1.00, ZLe: -0.18, Chord: 1.00, HalfThick: 0.038, V: 0.825), // 8: Outer level stabilizer
        new(SpanR:  1.90, Y:  0.97, ZLe: -0.32, Chord: 0.90, HalfThick: 0.034, V: 0.918), // 9: Tapered outer blade
        new(SpanR:  2.16, Y:  0.93, ZLe: -0.45, Chord: 0.80, HalfThick: 0.028, V: 1.000), // 10: Supersonic tip chord
    ];

    // Normalized supersonic double-camber airfoil from leading edge (C=0) to trailing edge (C=1).
    private static readonly (double C, double T)[] Airfoil =
    [
        (0.00, 0.00),
        (0.08, 0.56),
        (0.24, 0.94),
        (0.45, 1.00),
        (0.72, 0.66),
        (0.88, 0.34),
        (1.00, 0.07),
    ];

    /// <summary>
    /// Generates Avenger-faction tail textures and writes both modernized gull-wing tail sub-models into
    /// <paramref name="modelDirectory"/>.
    /// </summary>
    public static ValkyrieTailBuildReport BuildStandaloneTails(string modelDirectory)
    {
        Directory.CreateDirectory(modelDirectory);
        string texDir = Path.Combine(modelDirectory, "textures");
        IndustrialTextureGenerator.GenerateValkyrieTailTextures(texDir);

        int leftCount = WriteTailDocument(
            Path.Combine(modelDirectory, LeftTailFileName),
            layerName: "valkyrie_tail_left",
            side: +1.0,
            titleComment: "F-9 CARRIER FIGHTER - VALKYRIE — MODERNIZED LEFT (PORT) GULL-WING TAILFIN");

        int rightCount = WriteTailDocument(
            Path.Combine(modelDirectory, RightTailFileName),
            layerName: "valkyrie_tail_right",
            side: -1.0,
            titleComment: "F-9 CARRIER FIGHTER - VALKYRIE — MODERNIZED RIGHT (STARBOARD) GULL-WING TAILFIN");

        return new ValkyrieTailBuildReport(
            LeftTailPath: Path.Combine(modelDirectory, LeftTailFileName),
            RightTailPath: Path.Combine(modelDirectory, RightTailFileName),
            TexturesDirectory: texDir,
            LeftElements: leftCount,
            RightElements: rightCount,
            TextureFilesGenerated: 2);
    }

    private static int WriteTailDocument(string outputPath, string layerName, double side, string titleComment)
    {
        var geometry = BuildGullWingTailGeometry(layerName, side);

        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine($"# {titleComment}");
        sb.AppendLine("# Smooth curved aerodynamic gull-wing replacement for legacy 2-part LEGO hinged tail");
        sb.AppendLine("# Local Origin (0,0,0) = Tail Root Deck Mount | POS (+/-0.880 from X_sym, +1.56, -6.85)");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        sb.AppendLine("MAT vt_upper_sage COLOR #F5FAF5 ROUGH 0.56 METAL 0.42 TEXTURE \"textures/valkyrie_tail_upper_sage.png\"");
        sb.AppendLine("MAT vt_lower_olive COLOR #F0F5F0 ROUGH 0.60 METAL 0.38 TEXTURE \"textures/valkyrie_tail_lower_olive.png\"");
        sb.AppendLine("MAT vt_gunmetal COLOR #3D454C ROUGH 0.40 METAL 0.82");
        sb.AppendLine("MAT vt_titanium COLOR #808A94 ROUGH 0.30 METAL 0.88");
        sb.AppendLine("MAT vt_olive_solid COLOR #57694F ROUGH 0.48 METAL 0.50");
        sb.AppendLine("MAT vt_ochre_trim COLOR #C79429 ROUGH 0.38 METAL 0.32");
        sb.AppendLine("MAT vt_beacon_red COLOR #FF2E24 ROUGH 0.14 METAL 0.10 EMISSIVE 3.2");
        sb.AppendLine("MAT vt_beacon_green COLOR #29FF61 ROUGH 0.14 METAL 0.10 EMISSIVE 3.2");
        sb.AppendLine();
        sb.AppendLine($"LAYER {layerName}");
        sb.AppendLine();
        foreach (var el in geometry)
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(el));
        }

        File.WriteAllText(outputPath, sb.ToString());
        return geometry.Count;
    }

    private static List<GeometryElement> BuildGullWingTailGeometry(string layer, double side)
    {
        var g = new List<GeometryElement>();

        // Precompute continuous perpendicular surface normals along the gull-wing spanwise curve.
        var spanUps = new Vec3[Stations.Length];
        for (int s = 0; s < Stations.Length; s++)
        {
            int sPrev = System.Math.Max(0, s - 1);
            int sNext = System.Math.Min(Stations.Length - 1, s + 1);
            double dx = side * (Stations[sNext].SpanR - Stations[sPrev].SpanR);
            double dy = Stations[sNext].Y - Stations[sPrev].Y;
            double len = System.Math.Sqrt(dx * dx + dy * dy);
            double tx = dx / len;
            double ty = dy / len;
            // Orthogonal normal pointing away from blade upper surface (+Y component always positive).
            spanUps[s] = new Vec3(-side * ty, side * tx, 0.0).Normalized();
        }

        Vec3 EvalSurface(int s, int chordIdx, bool upper)
        {
            FinStation st = Stations[s];
            var (c, t) = Airfoil[chordIdx];
            Vec3 camberLine = new(side * st.SpanR, st.Y, st.ZLe - c * st.Chord);
            double offsetScale = upper ? 1.08 : -0.82;
            return camberLine + spanUps[s] * (offsetScale * t * st.HalfThick);
        }

        for (int s = 0; s < Stations.Length - 1; s++)
        {
            Vec3 midUp = (spanUps[s] + spanUps[s + 1]).Normalized();
            double v0 = Stations[s].V, v1 = Stations[s + 1].V;

            for (int i = 0; i < Airfoil.Length - 1; i++)
            {
                double u0 = Airfoil[i].C, u1 = Airfoil[i + 1].C;

                // Upper aerodynamic skin (+midUp normal)
                EmitOrientedQuad(
                    g, "vt_upper_sage", layer,
                    EvalSurface(s, i, upper: true),
                    EvalSurface(s + 1, i, upper: true),
                    EvalSurface(s + 1, i + 1, upper: true),
                    EvalSurface(s, i + 1, upper: true),
                    new(u0, v0), new(u0, v1), new(u1, v1), new(u1, v0),
                    expectedOutward: midUp);

                // Lower aerodynamic skin (-midUp normal)
                EmitOrientedQuad(
                    g, "vt_lower_olive", layer,
                    EvalSurface(s, i, upper: false),
                    EvalSurface(s + 1, i, upper: false),
                    EvalSurface(s + 1, i + 1, upper: false),
                    EvalSurface(s, i + 1, upper: false),
                    new(u0, v0), new(u0, v1), new(u1, v1), new(u1, v0),
                    expectedOutward: -midUp);
            }

            // Close trailing edge thickness edge watertight in gunmetal
            int te = Airfoil.Length - 1;
            EmitOrientedQuad(
                g, "vt_gunmetal", layer,
                EvalSurface(s, te, upper: false),
                EvalSurface(s, te, upper: true),
                EvalSurface(s + 1, te, upper: true),
                EvalSurface(s + 1, te, upper: false),
                new(0, 0), new(0, 1), new(1, 1), new(1, 0),
                expectedOutward: new Vec3(0, 0, -1));
        }

        // Watertight root (s=0) & tip (s=last) airfoil cross-section end caps
        EmitStationCap(g, layer, stationIdx: 0, outwardNormal: new Vec3(-side, -0.4, 0).Normalized(), EvalSurface);
        EmitStationCap(g, layer, stationIdx: Stations.Length - 1, outwardNormal: new Vec3(side, 0, 0), EvalSurface);

        // Streamlined beveled root fillet cuff wrapping the hull mount seam without poking past trailing edge
        EmitRootFilletCuff(g, layer, side);

        // Two compact underside elevon hydraulic actuator fairings along inner climb & outer blade
        AddActuatorPod(g, layer, side, spanIdx: 4, spanUp: spanUps[4]);
        AddActuatorPod(g, layer, side, spanIdx: 8, spanUp: spanUps[8]);

        // Supersonic outer wingtip ECM / navigation pod + ochre trim band + port/starboard strobe
        FinStation tip = Stations[^1];
        double tipCenterZ = tip.ZLe - tip.Chord * 0.50;
        Vec3 podCenter = new(side * (tip.SpanR + 0.035), tip.Y, tipCenterZ);
        g.Add(new CylElement
        {
            Material = "vt_gunmetal",
            Layer = layer,
            Position = podCenter,
            Radius = 0.048,
            Length = 1.02,
            Segments = 14,
            RotationDeg = new Vec3(90, 0, 0)
        });
        g.Add(new CylElement
        {
            Material = "vt_ochre_trim",
            Layer = layer,
            Position = podCenter + new Vec3(0, 0, 0.38),
            Radius = 0.050,
            Length = 0.11,
            Segments = 14,
            RotationDeg = new Vec3(90, 0, 0)
        });
        g.Add(new CylElement
        {
            Material = "vt_titanium",
            Layer = layer,
            Position = podCenter + new Vec3(0, 0, -0.49),
            Radius = 0.036,
            Length = 0.10,
            Segments = 14,
            RotationDeg = new Vec3(90, 0, 0)
        });
        g.Add(new BoxElement
        {
            Material = side > 0 ? "vt_beacon_red" : "vt_beacon_green",
            Layer = layer,
            Position = podCenter + new Vec3(side * 0.03, 0.036, 0.48),
            Size = new Vec3(0.038, 0.032, 0.085)
        });

        return g;
    }

    private static void EmitRootFilletCuff(List<GeometryElement> g, string layer, double side)
    {
        // Sculpted root fairing collar from Z_le = +1.04 back to Z_te = -1.08, enveloping the hull mount
        // seam cleanly on top and underside with beveled outer taper and zero protruding bars.
        double zFwd = 1.04, zMid = 0.05, zAft = -1.08;
        Vec3 inBotFwd = new(-side * 0.14, -0.10, zFwd);
        Vec3 inBotMid = new(-side * 0.14, -0.10, zMid);
        Vec3 inBotAft = new(-side * 0.14, -0.10, zAft);
        Vec3 inTopFwd = new(-side * 0.10,  0.14, zFwd);
        Vec3 inTopMid = new(-side * 0.10,  0.14, zMid);
        Vec3 inTopAft = new(-side * 0.10,  0.12, zAft);
        Vec3 outFwd   = new( side * 0.07,  0.04, zFwd - 0.12);
        Vec3 outMid   = new( side * 0.13,  0.11, zMid);
        Vec3 outAft   = new( side * 0.05,  0.02, zAft + 0.06);

        Vec3 outUp = new Vec3(-side * 0.45, 0.89, 0.0).Normalized();
        Vec3 outSide = new Vec3(side, 0.25, 0.0).Normalized();

        EmitOrientedQuad(g, "vt_olive_solid", layer, inTopFwd, outFwd, outMid, inTopMid, new(0, 1), new(1, 1), new(1, 0.5), new(0, 0.5), outUp);
        EmitOrientedQuad(g, "vt_olive_solid", layer, inTopMid, outMid, outAft, inTopAft, new(0, 0.5), new(1, 0.5), new(1, 0), new(0, 0), outUp);
        EmitOrientedQuad(g, "vt_olive_solid", layer, inBotFwd, inBotMid, outMid, outFwd, new(0, 1), new(0, 0.5), new(1, 0.5), new(1, 1), outSide);
        EmitOrientedQuad(g, "vt_olive_solid", layer, inBotMid, inBotAft, outAft, outMid, new(0, 0.5), new(0, 0), new(1, 0), new(1, 0.5), outSide);
        EmitOrientedTri(g, "vt_gunmetal", layer, inBotFwd, inTopFwd, outFwd, new(0, 0, 1));
        EmitOrientedTri(g, "vt_gunmetal", layer, inBotAft, outAft, inTopAft, new(0, 0, -1));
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
            P3 = flip ? p2 : p3
        });
    }

    private static void AddActuatorPod(List<GeometryElement> g, string layer, double side, int spanIdx, Vec3 spanUp)
    {
        FinStation st = Stations[spanIdx];
        Vec3 pos = new Vec3(side * st.SpanR, st.Y, st.ZLe - st.Chord * 0.68) - spanUp * (st.HalfThick * 0.95);
        g.Add(new CylElement
        {
            Material = "vt_gunmetal",
            Layer = layer,
            Position = pos,
            Radius = 0.022,
            Length = st.Chord * 0.30,
            Segments = 10,
            RotationDeg = new Vec3(90, 0, 0)
        });
    }

    private static void EmitStationCap(
        List<GeometryElement> g, string layer, int stationIdx, Vec3 outwardNormal,
        Func<int, int, bool, Vec3> evalSurface)
    {
        for (int i = 0; i < Airfoil.Length - 1; i++)
        {
            Vec3 p0L = evalSurface(stationIdx, i, false);
            Vec3 p0U = evalSurface(stationIdx, i, true);
            Vec3 p1U = evalSurface(stationIdx, i + 1, true);
            Vec3 p1L = evalSurface(stationIdx, i + 1, false);

            // At Leading Edge (i=0), p0L == p0U, so use TriElement instead of degenerate quad.
            if (i == 0)
            {
                Vec3 triN = Vec3.Cross(p1U - p0L, p1L - p0L);
                bool flip = Vec3.Dot(triN, outwardNormal) < 0;
                g.Add(new TriElement
                {
                    Material = "vt_gunmetal",
                    Layer = layer,
                    P1 = p0L,
                    P2 = flip ? p1L : p1U,
                    P3 = flip ? p1U : p1L
                });
            }
            else
            {
                EmitOrientedQuad(
                    g, "vt_gunmetal", layer,
                    p0L, p0U, p1U, p1L,
                    new(0, 0), new(0, 1), new(1, 1), new(1, 0),
                    expectedOutward: outwardNormal);
            }
        }
    }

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
}
