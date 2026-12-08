using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record PiranhaHoundBuildReport(
    string MissileSubmodelPath,
    string TexturesDirectory,
    int TotalElements,
    double LengthMeters,
    double FinSpanMeters,
    int TextureFilesGenerated);

/// <summary>
/// Builds a ground-up, high-resolution, zero-LEGO-stud aerospace replacement for the
/// F-16 Piranha Superiority Fighter's **Hound** supersonic air-to-air missile
/// (`Piranha_Hound_Modernized.tdcad`, exact 1:1 minifig real-world meters: `Z = [-1.73, +0.80]`, `2.53 m` long).
///
/// Preserves the exact local coordinate axis (`X = 0, Y = 0`, nose `+Z`, exhaust `-Z`, dorsal mount `+Y`)
/// so all 4 under-wing mounts in `Piranha.tdcad` drop in cleanly with zero offset drift.
///
/// Key upgraded aerospace features:
///   - Smooth 24-segment parabolic tangent-ogive off-white ceramic seeker radome (`hound_radome_ceramic.png`)
///     with dark sapphire IR aperture &amp; glowing amber passive infrared seeker eye
///   - Titanium seeker collar with 4 recessed laser proximity-fuze optical slits
///   - 4x Razor-beveled diamond-airfoil swept delta forward maneuvering canards (45-deg X-cruciform)
///   - 24-segment matte obsidian composite warhead &amp; sustainer motor fuselage (`hound_body_plating.png`)
///     with NATO yellow warhead band, burnt-copper rocket-motor band &amp; tactical stencil markings
///   - Fortified wasp-waisted pylon-clamp interstage with longitudinal avionics strakes, copper lines
///     &amp; twin dorsal LAU-129 T-lug launch-rail hangers
///   - 4x Beveled diamond-airfoil swept trapezoidal tail fins with wingtip gyroscopic rolleron tabs
///   - Convergent-divergent graphite-steel rocket bell with 4 thrust-vectoring jet vanes, fiery throat glow
///     (`hound_nozzle_glow.png`), and `PT hound_exhaust` / `PT hound_seeker_tip` Film Studio sockets
/// </summary>
public static class PiranhaHoundBuilder
{
    public const string HoundSubmodelFileName = "Piranha_Hound_Modernized.tdcad";

    public static PiranhaHoundBuildReport BuildStandaloneHound(string modelDirectory)
    {
        Directory.CreateDirectory(modelDirectory);
        string texDir = Path.Combine(modelDirectory, "textures");
        IndustrialTextureGenerator.GeneratePiranhaHoundTextures(texDir);

        string outPath = Path.Combine(modelDirectory, HoundSubmodelFileName);
        var (source, count) = GenerateHoundTdcadSource();
        File.WriteAllText(outPath, source, Encoding.UTF8);

        return new PiranhaHoundBuildReport(
            MissileSubmodelPath: outPath,
            TexturesDirectory: texDir,
            TotalElements: count,
            LengthMeters: 2.53,
            FinSpanMeters: 0.72,
            TextureFilesGenerated: 4);
    }

    public static List<MaterialDef> BuildHoundMaterials() =>
    [
        new() { Name = "hd_body_obsidian", Color = new Color4(0.96f, 0.96f, 0.98f, 1f), Roughness = 0.42f, Metallic = 0.48f, TexturePath = "textures/hound_body_plating.png", Tile = new Vec2(1, 1) },
        new() { Name = "hd_fin_titanium",  Color = new Color4(0.95f, 0.96f, 0.98f, 1f), Roughness = 0.34f, Metallic = 0.82f, TexturePath = "textures/hound_fin_titanium.png", Tile = new Vec2(1, 1) },
        new() { Name = "hd_radome_white",  Color = new Color4(0.98f, 0.98f, 0.99f, 1f), Roughness = 0.30f, Metallic = 0.14f, TexturePath = "textures/hound_radome_ceramic.png", Tile = new Vec2(1, 1) },
        new() { Name = "hd_nozzle_glow",   Color = new Color4(1.00f, 0.96f, 0.90f, 1f), Roughness = 0.16f, Metallic = 0.10f, Emissive = 3.8f, TexturePath = "textures/hound_nozzle_glow.png", Tile = new Vec2(1, 1) },
        new() { Name = "hd_dark_graphite", Color = new Color4(0.14f, 0.15f, 0.18f, 1f), Roughness = 0.48f, Metallic = 0.78f },
        new() { Name = "hd_titanium",      Color = new Color4(0.46f, 0.49f, 0.54f, 1f), Roughness = 0.30f, Metallic = 0.88f },
        new() { Name = "hd_chrome",        Color = new Color4(0.82f, 0.85f, 0.90f, 1f), Roughness = 0.15f, Metallic = 0.95f },
        new() { Name = "hd_copper",        Color = new Color4(0.68f, 0.42f, 0.24f, 1f), Roughness = 0.28f, Metallic = 0.88f },
        new() { Name = "hd_sapphire_eye",  Color = new Color4(0.08f, 0.10f, 0.16f, 1f), Roughness = 0.08f, Metallic = 0.40f },
        new() { Name = "hd_seeker_glow",   Color = new Color4(1.00f, 0.52f, 0.12f, 1f), Roughness = 0.12f, Metallic = 0.10f, Emissive = 3.2f },
        new() { Name = "hd_fuze_optic",    Color = new Color4(0.28f, 0.86f, 1.00f, 1f), Roughness = 0.14f, Metallic = 0.10f, Emissive = 2.6f },
        new() { Name = "hd_yellow_trim",   Color = new Color4(0.92f, 0.74f, 0.12f, 1f), Roughness = 0.36f, Metallic = 0.35f }
    ];

    public static (string Source, int ElementCount) GenerateHoundTdcadSource()
    {
        var sb = new StringBuilder();
        int totalCount = 0;

        void Emit(TdcadElement el)
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(el));
            totalCount++;
        }

        const string L = "piranha_hound";
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# F-16 PIRANHA SUPERIORITY FIGHTER — MODERNIZED 'HOUND' AIR-TO-AIR MISSILE");
        sb.AppendLine("# High-Resolution Aerospace Replacement for Piranha_Hound.ldr (1:1 Real Meters)");
        sb.AppendLine("# Length: 2.53 m (Z = -1.73 -> +0.80) | Cruciform X-Fin Span: 0.72 m");
        sb.AppendLine("# VFX Sockets: PT hound_exhaust (orange rocket plume) | PT hound_seeker_tip");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        foreach (var mat in BuildHoundMaterials())
            Emit(mat);
        sb.AppendLine();

        Emit(new LayerDef { Name = L, Hidden = false, Cutaway = false, Alpha = 0.24f });
        sb.AppendLine();

        var geom = new List<GeometryElement>();

        // =========================================================================
        // 1. LOFTED 24-SEGMENT AEROSPACE FUSELAGE & PARABOLIC CERAMIC RADOME
        // =========================================================================
        // 1A. Parabolic Tangent-Ogive White Ceramic Seeker Radome (Z = +0.44 -> +0.785)
        // OpenGL V=0 is PNG bottom (base titanium seam), V=1 is PNG top (clean ceramic tip)
        AddLoftedRevolution(geom, "hd_radome_white", L, segments: 24,
        [
            (0.440, 0.140, 0.04),
            (0.515, 0.135, 0.22),
            (0.585, 0.124, 0.42),
            (0.650, 0.106, 0.62),
            (0.710, 0.082, 0.80),
            (0.758, 0.056, 0.92),
            (0.784, 0.036, 0.98)
        ]);
        // Dark sapphire optical IR seeker dome & glowing amber passive infrared gimbal eye at tip (+0.785 -> +0.805)
        geom.Add(new CylElement { Material = "hd_titanium",     Layer = L, Position = new Vec3(0, 0, 0.778), Radius = 0.044, Length = 0.022, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
        geom.Add(new CylElement { Material = "hd_sapphire_eye", Layer = L, Position = new Vec3(0, 0, 0.792), Radius = 0.034, Length = 0.018, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
        geom.Add(new CylElement { Material = "hd_seeker_glow",  Layer = L, Position = new Vec3(0, 0, 0.801), Radius = 0.018, Length = 0.008, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
        geom.Add(new PtElement  { Name = "hound_seeker_tip",    Layer = L, Position = new Vec3(0, 0, 0.810) });

        // 1B. Seeker Bulkhead Collar & 4 Recessed Laser Proximity-Fuze Optical Slits (Z = +0.38 -> +0.44)
        AddLoftedRevolution(geom, "hd_fin_titanium", L, segments: 24,
        [
            (0.380, 0.144, 0.30),
            (0.415, 0.148, 0.62),
            (0.440, 0.140, 0.94)
        ]);
        for (int i = 0; i < 4; i++)
        {
            double ang = i * (System.Math.PI * 0.5);
            double deg = i * 90.0;
            geom.Add(new BoxElement
            {
                Material = "hd_dark_graphite", Layer = L,
                Position = new Vec3(System.Math.Cos(ang) * 0.146, System.Math.Sin(ang) * 0.146, 0.412),
                Size = new Vec3(0.014, 0.046, 0.026),
                RotationDeg = new Vec3(0, 0, deg)
            });
            geom.Add(new BoxElement
            {
                Material = "hd_fuze_optic", Layer = L,
                Position = new Vec3(System.Math.Cos(ang) * 0.151, System.Math.Sin(ang) * 0.151, 0.412),
                Size = new Vec3(0.006, 0.032, 0.012),
                RotationDeg = new Vec3(0, 0, deg)
            });
        }

        // 1C. Forward Guidance & Canard Actuator Bay (Z = +0.04 -> +0.38, pure brushed titanium V=0.25..0.95)
        AddLoftedRevolution(geom, "hd_fin_titanium", L, segments: 24,
        [
            (0.040, 0.142, 0.25),
            (0.210, 0.142, 0.60),
            (0.380, 0.144, 0.95)
        ]);

        // 1D. Forward Live-Warhead Section (Z = -0.36 -> +0.04 | OpenGL V = 0.66..1.00 shows NATO Yellow HE Warhead Band!)
        AddLoftedRevolution(geom, "hd_body_obsidian", L, segments: 24,
        [
            (-0.360, 0.144, 0.66),
            (-0.160, 0.146, 0.83),
            ( 0.040, 0.142, 1.00)
        ]);

        // 1E. Fortified Wasp-Waisted Pylon-Clamp & Avionics Interstage (Z = -0.92 -> -0.36)
        // Smooth conical transitions honoring the Hound's classic waisted profile without a toy bar!
        AddLoftedRevolution(geom, "hd_body_obsidian", L, segments: 24,
        [
            (-0.920, 0.144, 0.34),
            (-0.855, 0.114, 0.38),
            (-0.640, 0.112, 0.50),
            (-0.425, 0.114, 0.62),
            (-0.360, 0.144, 0.66)
        ]);
        // Structural titanium stiffening clamp rings & longitudinal armored avionics fairing strakes along the waist
        foreach (double zRing in new[] { -0.84, -0.64, -0.44 })
        {
            geom.Add(new CylElement { Material = "hd_titanium", Layer = L, Position = new Vec3(0, 0, zRing), Radius = 0.124, Length = 0.028, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });
        }
        for (int i = 0; i < 4; i++)
        {
            double ang = i * (System.Math.PI * 0.5);
            double deg = i * 90.0;
            // Longitudinal armored external wiring/propellant raceway strake
            geom.Add(new BoxElement
            {
                Material = "hd_dark_graphite", Layer = L,
                Position = new Vec3(System.Math.Cos(ang) * 0.126, System.Math.Sin(ang) * 0.126, -0.640),
                Size = new Vec3(0.032, 0.038, 0.540),
                RotationDeg = new Vec3(0, 0, deg)
            });
            // Fine parallel copper hydraulic/avionics conduit tube alongside each strake
            double cAng = ang + 0.36;
            geom.Add(new CylElement
            {
                Material = "hd_copper", Layer = L,
                Position = new Vec3(System.Math.Cos(cAng) * 0.121, System.Math.Sin(cAng) * 0.121, -0.640),
                Radius = 0.009, Length = 0.490, Segments = 8, RotationDeg = new Vec3(90, 0, 0)
            });
        }

        // Twin Dorsal Aerospace LAU-129 T-Lug Launch-Rail Swaybrace Hangers (+Y dorsal edge) & Umbilical Plug
        foreach (double zLug in new[] { -0.46, -0.78 })
        {
            geom.Add(new BoxElement { Material = "hd_chrome",   Layer = L, Position = new Vec3(0, 0.148, zLug), Size = new Vec3(0.024, 0.044, 0.042) });
            geom.Add(new BoxElement { Material = "hd_titanium", Layer = L, Position = new Vec3(0, 0.172, zLug), Size = new Vec3(0.058, 0.014, 0.052) });
        }
        // Umbilical data quick-disconnect socket between the lugs
        geom.Add(new BoxElement { Material = "hd_yellow_trim", Layer = L, Position = new Vec3(0, 0.144, -0.62), Size = new Vec3(0.036, 0.018, 0.056) });

        // 1F. Aft Solid-Rocket Sustainer Motor Casing (Z = -1.32 -> -0.92 | OpenGL V = 0.00..0.34 shows Burnt-Copper Rocket Motor Band!)
        AddLoftedRevolution(geom, "hd_body_obsidian", L, segments: 24,
        [
            (-1.320, 0.142, 0.00),
            (-1.120, 0.146, 0.17),
            (-0.920, 0.144, 0.34)
        ]);
        // Continuous dorsal & ventral external avionics conduit spine running from guidance bay to tail shroud
        foreach (double sy in new[] { -1.0, 1.0 })
        {
            geom.Add(new BoxElement { Material = "hd_dark_graphite", Layer = L, Position = new Vec3(0, sy * 0.148, -0.16), Size = new Vec3(0.026, 0.016, 0.36) });
            geom.Add(new BoxElement { Material = "hd_dark_graphite", Layer = L, Position = new Vec3(0, sy * 0.148, -1.12), Size = new Vec3(0.026, 0.016, 0.36) });
        }

        // 1G. Aft Titanium Tail Fin Shroud & Tapered Boattail (Z = -1.62 -> -1.32, pure brushed titanium V=0.25..0.95)
        AddLoftedRevolution(geom, "hd_fin_titanium", L, segments: 24,
        [
            (-1.620, 0.120, 0.25),
            (-1.520, 0.138, 0.55),
            (-1.320, 0.142, 0.95)
        ]);

        // =========================================================================
        // 2. 4x FORWARD SWEPT DELTA CANARDS + 4x AFT TRAPEZOIDAL ROLLERON TAIL FINS
        //    (45-deg X-Cruciform — Custom UV-Mapped Diamond-Airfoil 3D Blades!)
        // =========================================================================
        for (int i = 0; i < 4; i++)
        {
            double angRad = (45.0 + i * 90.0) * (System.Math.PI / 180.0);
            double cosA = System.Math.Cos(angRad);
            double sinA = System.Math.Sin(angRad);

            // Forward Canard Rotary Servo Actuator Boss
            geom.Add(new CylElement
            {
                Material = "hd_chrome", Layer = L,
                Position = new Vec3(cosA * 0.144, sinA * 0.144, 0.175),
                Radius = 0.024, Length = 0.028, Segments = 12,
                RotationDeg = new Vec3(0, 0, -45.0 + i * 90.0)
            });

            // Forward Swept Supersonic Delta Canard Fin (root Z: +0.36 -> +0.06, tip Z: +0.16 -> +0.06, R: 0.135 -> 0.345m!)
            AddDiamondAirfoilFin(
                geom, "hd_fin_titanium", L, angRad,
                rRoot: 0.134, rTip: 0.345,
                zRootLead: 0.365, zRootTrail: 0.060,
                zTipLead:  0.155, zTipTrail:  0.065,
                rootHalfThick: 0.016, tipHalfThick: 0.005);

            // Aft Swept Supersonic Trapezoidal Tail Stabilizer Fin (root Z: -1.32 -> -1.62, tip Z: -1.50 -> -1.69, R: 0.126 -> 0.365m!)
            AddDiamondAirfoilFin(
                geom, "hd_fin_titanium", L, angRad,
                rRoot: 0.126, rTip: 0.365,
                zRootLead: -1.325, zRootTrail: -1.615,
                zTipLead:  -1.495, zTipTrail:  -1.695,
                rootHalfThick: 0.018, tipHalfThick: 0.006);

            // Wingtip Gyroscopic Rolleron Stabilizer Pod (signature real dogfight missile tail-fin detail!)
            double tipR = 0.365;
            geom.Add(new BoxElement
            {
                Material = "hd_dark_graphite", Layer = L,
                Position = new Vec3(cosA * tipR, sinA * tipR, -1.635),
                Size = new Vec3(0.024, 0.022, 0.105),
                RotationDeg = new Vec3(0, 0, 45.0 + i * 90.0)
            });
            geom.Add(new CylElement
            {
                Material = "hd_chrome", Layer = L,
                Position = new Vec3(cosA * tipR, sinA * tipR, -1.682),
                Radius = 0.014, Length = 0.026, Segments = 12,
                RotationDeg = new Vec3(0, 0, 45.0 + i * 90.0)
            });
        }

        // =========================================================================
        // 3. CONVERGENT-DIVERGENT THRUST-VECTORING ROCKET MOTOR NOZZLE (Z = -1.73 -> -1.60)
        // =========================================================================
        // Copper regenerative throat collar + lofted graphite-steel divergent rocket bell
        geom.Add(new CylElement { Material = "hd_copper", Layer = L, Position = new Vec3(0, 0, -1.625), Radius = 0.114, Length = 0.024, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });
        AddLoftedRevolution(geom, "hd_dark_graphite", L, segments: 24,
        [
            (-1.730, 0.118, 1.00),
            (-1.690, 0.106, 0.60),
            (-1.655, 0.092, 0.30),
            (-1.625, 0.108, 0.00)
        ]);
        // Glowing fiery-orange propellant throat core disk exposed cleanly inside the nozzle exit!
        geom.Add(new CylElement
        {
            Material = "hd_nozzle_glow", Layer = L,
            Position = new Vec3(0, 0, -1.718),
            Radius = 0.094, Length = 0.016, Segments = 24, RotationDeg = new Vec3(90, 0, 0)
        });
        // 4 Machined Thrust-Vectoring Jet Vane Actuator Fairings clamped tightly onto the rocket bell exterior
        for (int i = 0; i < 4; i++)
        {
            double ang = i * (System.Math.PI * 0.5);
            geom.Add(new BoxElement
            {
                Material = "hd_titanium", Layer = L,
                Position = new Vec3(System.Math.Cos(ang) * 0.112, System.Math.Sin(ang) * 0.112, -1.682),
                Size = new Vec3(0.020, 0.016, 0.056),
                RotationDeg = new Vec3(0, 0, i * 90.0)
            });
        }
        // Film Studio Rocket Exhaust Plume Anchor Socket!
        geom.Add(new PtElement { Name = "hound_exhaust", Layer = L, Position = new Vec3(0, 0, -1.755) });

        foreach (var el in geom)
            Emit(el);

        return (sb.ToString(), totalCount);
    }

    // =========================================================================
    // PROCEDURAL AEROSPACE LOFTING HELPERS (REVOLUTION BODIES & DIAMOND AIRFOILS)
    // =========================================================================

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

                // Outward-facing CCW winding (since b.Z > a.Z, cross(p10 - p00, p01 - p00) points radially outward!)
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

    /// <summary>
    /// Builds a watertight, beveled supersonic double-wedge (diamond) airfoil fin blade along radial angle
    /// <paramref name="angRad"/> with razor-sharp leading/trailing edges and crisp UV mapping.
    /// </summary>
    private static void AddDiamondAirfoilFin(
        List<GeometryElement> g, string material, string layer,
        double angRad,
        double rRoot, double rTip,
        double zRootLead, double zRootTrail,
        double zTipLead, double zTipTrail,
        double rootHalfThick, double tipHalfThick)
    {
        Vec3 radial = new(System.Math.Cos(angRad), System.Math.Sin(angRad), 0);
        Vec3 normal = new(-System.Math.Sin(angRad), System.Math.Cos(angRad), 0); // tangential thickness axis

        double zRootMid = zRootLead * 0.45 + zRootTrail * 0.55;
        double zTipMid  = zTipLead  * 0.45 + zTipTrail  * 0.55;

        Vec3 rLead  = radial * rRoot + new Vec3(0, 0, zRootLead);
        Vec3 rTrail = radial * rRoot + new Vec3(0, 0, zRootTrail);
        Vec3 tLead  = radial * rTip  + new Vec3(0, 0, zTipLead);
        Vec3 tTrail = radial * rTip  + new Vec3(0, 0, zTipTrail);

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

        // +Normal side: forward leading-edge wedge & aft trailing-edge wedge
        // OpenGL V=1 is root (brushed titanium), V=0 is tip (yellow tactical tip warning stripe!)
        Quad(rLead,  rMidPos, tMidPos, tLead,  new(0.0, 1.0), new(0.45, 1.0), new(0.45, 0.0), new(0.0, 0.0));
        Quad(rMidPos, rTrail, tTrail,  tMidPos, new(0.45, 1.0), new(1.0, 1.0), new(1.0, 0.0), new(0.45, 0.0));

        // -Normal side: reversed winding so normals point outward along -normal
        Quad(rMidNeg, rLead,  tLead,   tMidNeg, new(0.45, 1.0), new(0.0, 1.0), new(0.0, 0.0), new(0.45, 0.0));
        Quad(rTrail,  rMidNeg, tMidNeg, tTrail, new(1.0, 1.0), new(0.45, 1.0), new(0.45, 0.0), new(1.0, 0.0));

        // Fin tip end-cap sealing the diamond cross-section watertight!
        Quad(tLead, tMidPos, tTrail, tMidNeg, new(0.0, 0.08), new(0.5, 0.04), new(1.0, 0.08), new(0.5, 0.12));
    }
}
