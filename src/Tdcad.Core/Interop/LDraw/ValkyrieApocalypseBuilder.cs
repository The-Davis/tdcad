using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record ValkyrieApocalypseBuildReport(
    string TorpedoPath,
    string TexturesDirectory,
    int TotalElements,
    double LengthMeters,
    double FinSpanMeters,
    int TextureFilesGenerated);

/// <summary>
/// Builds a high-detail aerospace replacement for the F-9 Carrier Fighter - Valkyrie's hero nuclear space torpedo
/// (<c>Valkyrie_Apocalypse_Modernized.tdcad</c>, <c>3.86 m</c> long, <c>Z = -1.92 .. +1.94</c>, <c>+Y</c> dorsal mount).
///
/// Key space-torpedo hero features:
/// - Ballistic pearl-titanium active-radar penetrator nose cone (<c>ap_warhead_nose</c>) with dark tungsten tip,
///   recessed amber optical arming collar, and 4 laser proximity-fuze ports
/// - Nuclear warhead section (<c>ap_body_plating</c>) bearing nuclear radiation trefoils, hazard chevron bands,
///   and 4 glowing Cherenkov-cyan containment viewport bays (<c>ap_core_cyan</c>) with parallel cryogenic copper lines
/// - Twin heavy dorsal suspension T-lugs (<c>+Y</c> at <c>Z = ±0.34</c>) + arming umbilical socket (<c>Z = 0</c>)
/// - Wasp-waisted zero-G guidance bay with 4 micro-RCS vernier thruster pods and forward cruciform strakes
/// - Fusion booster section with 4 heavy X-cruciform beveled titanium stabilizer fins &amp; tip vernier tabs
/// - Closed-throat variable-thrust space torpedo exhaust bell with glowing cyan-white fusion core (<c>ap_nozzle_glow</c>)
/// </summary>
public static class ValkyrieApocalypseBuilder
{
    public const string ApocalypseFileName = "Valkyrie_Apocalypse_Modernized.tdcad";

    public static ValkyrieApocalypseBuildReport BuildStandaloneApocalypse(string modelDirectory)
    {
        Directory.CreateDirectory(modelDirectory);
        string texDir = Path.Combine(modelDirectory, "textures");
        IndustrialTextureGenerator.GenerateValkyrieApocalypseTextures(texDir);

        string outPath = Path.Combine(modelDirectory, ApocalypseFileName);
        var (source, count) = GenerateApocalypseTdcadSource();
        File.WriteAllText(outPath, source, Encoding.UTF8);

        return new ValkyrieApocalypseBuildReport(
            TorpedoPath: outPath,
            TexturesDirectory: texDir,
            TotalElements: count,
            LengthMeters: 3.86,
            FinSpanMeters: 0.75,
            TextureFilesGenerated: 4);
    }

    public static List<MaterialDef> BuildMaterials() =>
    [
        new() { Name = "ap_body_plating",  Color = new Color4(0.96f, 0.96f, 0.98f, 1f), Roughness = 0.44f, Metallic = 0.50f, TexturePath = "textures/apocalypse_body_plating.png", Tile = new Vec2(1, 1) },
        new() { Name = "ap_warhead_nose",  Color = new Color4(0.98f, 0.98f, 0.99f, 1f), Roughness = 0.28f, Metallic = 0.22f, TexturePath = "textures/apocalypse_warhead_nose.png", Tile = new Vec2(1, 1) },
        new() { Name = "ap_fin_titanium",  Color = new Color4(0.95f, 0.96f, 0.98f, 1f), Roughness = 0.34f, Metallic = 0.84f, TexturePath = "textures/apocalypse_fin_titanium.png", Tile = new Vec2(1, 1) },
        new() { Name = "ap_nozzle_glow",   Color = new Color4(1.00f, 0.98f, 0.96f, 1f), Roughness = 0.12f, Metallic = 0.08f, Emissive = 4.2f, TexturePath = "textures/apocalypse_nozzle_glow.png", Tile = new Vec2(1, 1) },
        new() { Name = "ap_dark_graphite", Color = new Color4(0.14f, 0.15f, 0.18f, 1f), Roughness = 0.48f, Metallic = 0.78f },
        new() { Name = "ap_titanium",      Color = new Color4(0.50f, 0.54f, 0.60f, 1f), Roughness = 0.28f, Metallic = 0.90f },
        new() { Name = "ap_chrome",        Color = new Color4(0.84f, 0.87f, 0.92f, 1f), Roughness = 0.14f, Metallic = 0.96f },
        new() { Name = "ap_copper",        Color = new Color4(0.68f, 0.42f, 0.24f, 1f), Roughness = 0.28f, Metallic = 0.88f },
        new() { Name = "ap_amber_trim",    Color = new Color4(0.94f, 0.72f, 0.12f, 1f), Roughness = 0.34f, Metallic = 0.34f },
        new() { Name = "ap_arming_amber",  Color = new Color4(1.00f, 0.42f, 0.10f, 1f), Roughness = 0.12f, Metallic = 0.10f, Emissive = 3.4f },
        new() { Name = "ap_core_cyan",     Color = new Color4(0.24f, 0.90f, 1.00f, 1f), Roughness = 0.10f, Metallic = 0.08f, Emissive = 3.6f },
    ];

    public static (string Source, int ElementCount) GenerateApocalypseTdcadSource()
    {
        var sb = new StringBuilder();
        var geom = new List<GeometryElement>();
        const string L = "valkyrie_apocalypse";

        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# F-9 CARRIER FIGHTER - VALKYRIE — HERO 'APOCALYPSE' NUCLEAR SPACE TORPEDO");
        sb.AppendLine("# Length: 3.86 m (Z = -1.92 -> +1.94) | Diameter: 0.58 m | X-Fin Span: 0.75 m");
        sb.AppendLine("# VFX Sockets: PT apocalypse_exhaust | PT apocalypse_nose | PT apocalypse_pylon_mount");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var mat in BuildMaterials())
            sb.AppendLine(TdcadSerializer.SerializeElement(mat));
        sb.AppendLine();
        sb.AppendLine($"LAYER {L}");
        sb.AppendLine();

        // 1A. Hardened Penetrator Spike & Active-Radar Ogive Nose Cone (Z = +0.84 -> +1.94, V = 0 -> 1)
        geom.Add(new CylElement
        {
            Material = "ap_dark_graphite", Layer = L,
            Position = new Vec3(0, 0, 1.91), Radius = 0.036, Length = 0.06, Segments = 16, RotationDeg = new Vec3(90, 0, 0)
        });
        AddLoftedRevolution(geom, "ap_warhead_nose", L, segments: 24,
        [
            (0.840, 0.278, 0.00),
            (0.960, 0.270, 0.14),
            (1.160, 0.246, 0.34),
            (1.380, 0.204, 0.54),
            (1.600, 0.144, 0.74),
            (1.780, 0.082, 0.88),
            (1.910, 0.036, 1.00),
        ]);
        // Recessed glowing nuclear arming indicator ring behind nose cone & 4 proximity-fuze windows
        geom.Add(new CylElement { Material = "ap_arming_amber", Layer = L, Position = new Vec3(0, 0, 1.775), Radius = 0.086, Length = 0.018, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });
        for (int i = 0; i < 4; i++)
        {
            double ang = (45.0 + i * 90.0) * (System.Math.PI / 180.0);
            geom.Add(new BoxElement
            {
                Material = "ap_core_cyan", Layer = L,
                Position = new Vec3(System.Math.Cos(ang) * 0.268, System.Math.Sin(ang) * 0.268, 0.92),
                Size = new Vec3(0.022, 0.048, 0.068),
                RotationDeg = new Vec3(0, 0, 45.0 + i * 90.0)
            });
        }

        // 1B. Thermonuclear Warhead Jacket (Z = -0.22 -> +0.84, V = 0.52 -> 1.00: trefoils + hazard chevrons + crimson ring)
        AddLoftedRevolution(geom, "ap_body_plating", L, segments: 24,
        [
            (-0.220, 0.285, 0.52),
            ( 0.040, 0.290, 0.64),
            ( 0.380, 0.290, 0.80),
            ( 0.680, 0.286, 0.94),
            ( 0.840, 0.278, 1.00),
        ]);

        // 4 Glowing Cherenkov-cyan electromagnetic containment coil viewports (45-deg X-sides clear of +Y pylon)
        for (int i = 0; i < 4; i++)
        {
            double ang = (45.0 + i * 90.0) * (System.Math.PI / 180.0);
            double cA = System.Math.Cos(ang), sA = System.Math.Sin(ang);
            double deg = 45.0 + i * 90.0;

            geom.Add(new BoxElement { Material = "ap_dark_graphite", Layer = L, Position = new Vec3(cA * 0.286, sA * 0.286, 0.02), Size = new Vec3(0.028, 0.088, 0.52), RotationDeg = new Vec3(0, 0, deg) });
            geom.Add(new BoxElement { Material = "ap_core_cyan",     Layer = L, Position = new Vec3(cA * 0.294, sA * 0.294, 0.02), Size = new Vec3(0.016, 0.046, 0.44), RotationDeg = new Vec3(0, 0, deg) });
            foreach (double zRib in new[] { -0.16, 0.02, 0.20 })
            {
                geom.Add(new BoxElement { Material = "ap_titanium", Layer = L, Position = new Vec3(cA * 0.298, sA * 0.298, zRib), Size = new Vec3(0.024, 0.068, 0.036), RotationDeg = new Vec3(0, 0, deg) });
            }

            // Cryogenic copper coolant conduits along forward warhead bay (clear of forward strake at Z=+0.16)
            double cAng = ang + 0.32;
            geom.Add(new CylElement
            {
                Material = "ap_copper", Layer = L,
                Position = new Vec3(System.Math.Cos(cAng) * 0.286, System.Math.Sin(cAng) * 0.286, 0.44),
                Radius = 0.014, Length = 0.52, Segments = 8, RotationDeg = new Vec3(90, 0, 0)
            });
        }

        // Twin Heavy Dorsal Pylon Suspension T-Lugs (+Y at Z = +0.34, -0.34 -> lug tops Y = +0.325) & Arming Umbilical
        foreach (double zLug in new[] { 0.34, -0.34 })
        {
            geom.Add(new BoxElement { Material = "ap_chrome",   Layer = L, Position = new Vec3(0, 0.296, zLug), Size = new Vec3(0.040, 0.048, 0.064) });
            geom.Add(new BoxElement { Material = "ap_titanium", Layer = L, Position = new Vec3(0, 0.322, zLug), Size = new Vec3(0.088, 0.018, 0.076) });
        }
        geom.Add(new BoxElement { Material = "ap_amber_trim", Layer = L, Position = new Vec3(0, 0.296, 0.0), Size = new Vec3(0.056, 0.024, 0.095) });

        // 1C. Wasp-Waisted Zero-G Attitude Control & RCS Section (Z = -0.64 -> -0.22)
        AddLoftedRevolution(geom, "ap_titanium", L, segments: 24,
        [
            (-0.640, 0.278, 0.20),
            (-0.460, 0.248, 0.42),
            (-0.280, 0.258, 0.62),
            (-0.220, 0.285, 0.72),
        ]);

        // 4 Brushed-titanium Micro-RCS vernier thruster pods at orthogonal cardinals (0, 90, 180, 270 deg)
        for (int i = 0; i < 4; i++)
        {
            double ang = i * (System.Math.PI * 0.5);
            double rPod = (i == 1) ? 0.268 : 0.272; // clear of dorsal bay
            geom.Add(new BoxElement
            {
                Material = "ap_dark_graphite", Layer = L,
                Position = new Vec3(System.Math.Cos(ang) * rPod, System.Math.Sin(ang) * rPod, -0.46),
                Size = new Vec3(0.048, 0.056, 0.22),
                RotationDeg = new Vec3(0, 0, i * 90.0)
            });
            geom.Add(new CylElement
            {
                Material = "ap_chrome", Layer = L,
                Position = new Vec3(System.Math.Cos(ang) * (rPod + 0.020), System.Math.Sin(ang) * (rPod + 0.020), -0.46),
                Radius = 0.018, Length = 0.036, Segments = 10, RotationDeg = new Vec3(0, 0, i * 90.0 - 90.0)
            });
        }

        // 1D. Fusion Sustainer Booster Casing (Z = -1.56 -> -0.64, V = 0.00 -> 0.50: burnt-copper motor induction band)
        AddLoftedRevolution(geom, "ap_body_plating", L, segments: 24,
        [
            (-1.560, 0.246, 0.00),
            (-1.400, 0.272, 0.10),
            (-1.050, 0.284, 0.28),
            (-0.640, 0.278, 0.50),
        ]);

        // 2. 4x FORWARD SWEPT GUIDANCE STRAKES & 4x HEAVY X-CRUCIFORM TAIL FINS (45-deg X-planes)
        for (int i = 0; i < 4; i++)
        {
            double angRad = (45.0 + i * 90.0) * (System.Math.PI / 180.0);
            double cosA = System.Math.Cos(angRad), sinA = System.Math.Sin(angRad);

            // Swept forward guidance strakes (Z = +0.18 -> -0.20, R = 0.278 -> 0.345)
            AddDiamondAirfoilFin(
                geom, "ap_fin_titanium", L, angRad,
                rRoot: 0.274, rTip: 0.348,
                zRootLead: 0.16, zRootTrail: -0.22,
                zTipLead: -0.02, zTipTrail: -0.22,
                rootHalfThick: 0.018, tipHalfThick: 0.006);

            // Heavy swept trapezoidal nuclear torpedo tail fins (Z = -1.16 -> -1.60, tip R = 0.375)
            AddDiamondAirfoilFin(
                geom, "ap_fin_titanium", L, angRad,
                rRoot: 0.242, rTip: 0.375,
                zRootLead: -1.14, zRootTrail: -1.56,
                zTipLead: -1.34, zTipTrail: -1.64,
                rootHalfThick: 0.022, tipHalfThick: 0.007);

            // Wingtip gyroscopic rolleron trim pod
            geom.Add(new BoxElement
            {
                Material = "ap_dark_graphite", Layer = L,
                Position = new Vec3(cosA * 0.375, sinA * 0.375, -1.54),
                Size = new Vec3(0.028, 0.026, 0.14),
                RotationDeg = new Vec3(0, 0, 45.0 + i * 90.0)
            });
        }

        // 3. CLOSED-THROAT VARIABLE-THRUST SPACE TORPEDO FUSION EXHAUST BELL (Z = -1.92 -> -1.56)
        geom.Add(new CylElement { Material = "ap_copper", Layer = L, Position = new Vec3(0, 0, -1.57), Radius = 0.242, Length = 0.04, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });
        AddLoftedRevolution(geom, "ap_dark_graphite", L, segments: 24,
        [
            (-1.920, 0.195, 1.00), // Sharp outer nozzle lip
            (-1.820, 0.218, 0.72),
            (-1.690, 0.236, 0.38),
            (-1.560, 0.246, 0.00),
        ]);
        // Inner closed radially-mapped concave fusion throat glow bowl (Z = -1.92 lip -> -1.75 deep core)
        var throatRings = new (double Z, double R, double UvR)[]
        {
            (-1.920, 0.180, 0.46),
            (-1.820, 0.128, 0.28),
            (-1.750, 0.072, 0.14),
        };
        const int nSegs = 24;
        for (int tr = 0; tr < throatRings.Length - 1; tr++)
        {
            double z0 = throatRings[tr].Z, r0 = throatRings[tr].R, ur0 = throatRings[tr].UvR;
            double z1 = throatRings[tr + 1].Z, r1 = throatRings[tr + 1].R, ur1 = throatRings[tr + 1].UvR;
            for (int i = 0; i < nSegs; i++)
            {
                double a0 = 2.0 * System.Math.PI * i / nSegs;
                double a1 = 2.0 * System.Math.PI * (i + 1) / nSegs;
                double c0 = System.Math.Cos(a0), s0 = System.Math.Sin(a0);
                double c1 = System.Math.Cos(a1), s1 = System.Math.Sin(a1);
                geom.Add(new QuadElement
                {
                    Material = "ap_nozzle_glow", Layer = L,
                    P1 = new Vec3(c0 * r0, s0 * r0, z0),
                    P2 = new Vec3(c1 * r0, s1 * r0, z0),
                    P3 = new Vec3(c1 * r1, s1 * r1, z1),
                    P4 = new Vec3(c0 * r1, s0 * r1, z1),
                    HasExplicitUv = true,
                    Uv1 = new(0.5 + ur0 * c0, 0.5 + ur0 * s0),
                    Uv2 = new(0.5 + ur0 * c1, 0.5 + ur0 * s1),
                    Uv3 = new(0.5 + ur1 * c1, 0.5 + ur1 * s1),
                    Uv4 = new(0.5 + ur1 * c0, 0.5 + ur1 * s0),
                });
            }
        }
        // Closed luminous plasma core center disk at Z = -1.75
        double zCenter = throatRings[^1].Z, rCore = throatRings[^1].R, urCore = throatRings[^1].UvR;
        for (int i = 0; i < nSegs; i++)
        {
            double a0 = 2.0 * System.Math.PI * i / nSegs;
            double a1 = 2.0 * System.Math.PI * (i + 1) / nSegs;
            double c0 = System.Math.Cos(a0), s0 = System.Math.Sin(a0);
            double c1 = System.Math.Cos(a1), s1 = System.Math.Sin(a1);
            geom.Add(new TriElement
            {
                Material = "ap_nozzle_glow", Layer = L,
                P1 = new Vec3(0, 0, zCenter),
                P2 = new Vec3(c0 * rCore, s0 * rCore, zCenter),
                P3 = new Vec3(c1 * rCore, s1 * rCore, zCenter),
                HasExplicitUv = true,
                Uv1 = new(0.5, 0.5),
                Uv2 = new(0.5 + urCore * c0, 0.5 + urCore * s0),
                Uv3 = new(0.5 + urCore * c1, 0.5 + urCore * s1),
            });
        }
        // 4 Armored Thrust-Vectoring Gimbal Vane Actuators around nozzle shroud
        for (int i = 0; i < 4; i++)
        {
            double ang = i * (System.Math.PI * 0.5);
            geom.Add(new BoxElement
            {
                Material = "ap_titanium", Layer = L,
                Position = new Vec3(System.Math.Cos(ang) * 0.228, System.Math.Sin(ang) * 0.228, -1.78),
                Size = new Vec3(0.036, 0.032, 0.18),
                RotationDeg = new Vec3(0, 0, i * 90.0)
            });
        }

        // Film Studio anchors
        geom.Add(new PtElement { Name = "apocalypse_exhaust",     Layer = L, Position = new Vec3(0, 0, -1.94) });
        geom.Add(new PtElement { Name = "apocalypse_nose",        Layer = L, Position = new Vec3(0, 0,  1.96) });
        geom.Add(new PtElement { Name = "apocalypse_pylon_mount", Layer = L, Position = new Vec3(0, 0.31, 0.0) });

        foreach (var el in geom)
            sb.AppendLine(TdcadSerializer.SerializeElement(el));

        return (sb.ToString(), geom.Count);
    }

    private static void AddLoftedRevolution(
        List<GeometryElement> g, string material, string layer, int segments,
        (double Z, double Radius, double V)[] stations)
    {
        for (int s = 0; s < stations.Length - 1; s++)
        {
            var a = stations[s];
            var b = stations[s + 1];

            for (int i = 0; i < segments; i++)
            {
                double u0 = i / (double)segments;
                double u1 = (i + 1) / (double)segments;
                double a0 = u0 * System.Math.PI * 2.0;
                double a1 = u1 * System.Math.PI * 2.0;
                double c0 = System.Math.Cos(a0), s0 = System.Math.Sin(a0);
                double c1 = System.Math.Cos(a1), s1 = System.Math.Sin(a1);

                Vec3 p00 = new(c0 * a.Radius, s0 * a.Radius, a.Z);
                Vec3 p10 = new(c1 * a.Radius, s1 * a.Radius, a.Z);
                Vec3 p11 = new(c1 * b.Radius, s1 * b.Radius, b.Z);
                Vec3 p01 = new(c0 * b.Radius, s0 * b.Radius, b.Z);

                g.Add(new QuadElement
                {
                    Material = material, Layer = layer,
                    P1 = p00, P2 = p10, P3 = p11, P4 = p01,
                    HasExplicitUv = true,
                    Uv1 = new Vec2(u0, a.V),
                    Uv2 = new Vec2(u1, a.V),
                    Uv3 = new Vec2(u1, b.V),
                    Uv4 = new Vec2(u0, b.V)
                });
            }
        }
    }

    private static void AddDiamondAirfoilFin(
        List<GeometryElement> g, string material, string layer,
        double angRad,
        double rRoot, double rTip,
        double zRootLead, double zRootTrail,
        double zTipLead, double zTipTrail,
        double rootHalfThick, double tipHalfThick)
    {
        Vec3 radial = new(System.Math.Cos(angRad), System.Math.Sin(angRad), 0);
        Vec3 normal = new(-System.Math.Sin(angRad), System.Math.Cos(angRad), 0);

        double zRootMid = zRootLead * 0.45 + zRootTrail * 0.55;
        double zTipMid  = zTipLead  * 0.45 + zTipTrail  * 0.55;

        Vec3 rLead   = radial * rRoot + new Vec3(0, 0, zRootLead);
        Vec3 rTrail  = radial * rRoot + new Vec3(0, 0, zRootTrail);
        Vec3 tLead   = radial * rTip  + new Vec3(0, 0, zTipLead);
        Vec3 tTrail  = radial * rTip  + new Vec3(0, 0, zTipTrail);
        Vec3 rMidPos = radial * rRoot + normal *  rootHalfThick + new Vec3(0, 0, zRootMid);
        Vec3 rMidNeg = radial * rRoot + normal * -rootHalfThick + new Vec3(0, 0, zRootMid);
        Vec3 tMidPos = radial * rTip  + normal *  tipHalfThick  + new Vec3(0, 0, zTipMid);
        Vec3 tMidNeg = radial * rTip  + normal * -tipHalfThick  + new Vec3(0, 0, zTipMid);

        void Quad(Vec3 p1, Vec3 p2, Vec3 p3, Vec3 p4, Vec2 u1, Vec2 u2, Vec2 u3, Vec2 u4)
        {
            g.Add(new QuadElement
            {
                Material = material, Layer = layer,
                P1 = p1, P2 = p2, P3 = p3, P4 = p4,
                HasExplicitUv = true, Uv1 = u1, Uv2 = u2, Uv3 = u3, Uv4 = u4
            });
        }

        // OpenGL V=0 = root, V=1 = tip (matching GenerateApocalypseFinTitaniumPng yellow tip stripe at yNorm<0.15)
        Quad(rLead,   rMidPos, tMidPos, tLead,   new(0.0, 0.0), new(0.45, 0.0), new(0.45, 1.0), new(0.0, 1.0));
        Quad(rMidPos, rTrail,  tTrail,  tMidPos, new(0.45, 0.0), new(1.0, 0.0), new(1.0, 1.0), new(0.45, 1.0));
        Quad(rMidNeg, rLead,   tLead,   tMidNeg, new(0.45, 0.0), new(0.0, 0.0), new(0.0, 1.0), new(0.45, 1.0));
        Quad(rTrail,  rMidNeg, tMidNeg, tTrail,  new(1.0, 0.0), new(0.45, 0.0), new(0.45, 1.0), new(1.0, 1.0));
        Quad(tLead,   tMidPos, tTrail,  tMidNeg, new(0.0, 0.90), new(0.5, 0.95), new(1.0, 0.90), new(0.5, 0.85));
    }
}
