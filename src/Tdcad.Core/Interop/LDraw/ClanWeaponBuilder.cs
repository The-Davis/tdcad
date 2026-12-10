using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record ClanWeaponsBuildReport(
    string WeaponsDirectory,
    string TexturesDirectory,
    List<string> WeaponFiles,
    int TextureFilesGenerated);

/// <summary>
/// Builds high-detail, aerodynamic, zero-LEGO reusable aerospace weapon and hardpoint ordnance
/// submodels in `models/Weapons/` (`1:1` real-world meters, pointing `+Z`, up `+Y`):
///   - `Clan_ERPPC.tdcad`          (heavy particle cannon with magnetic coils &amp; copper busbars)
///   - `Clan_ERLargeLaser.tdcad`   (streamlined chin/hardpoint focusing laser cannon)
///   - `Clan_MediumPulseLaser.tdcad` (compact hooded rapid-pulse laser barrel)
///   - `Aero_HeavyBomb.tdcad`      (cutaway-faithful white/green/amber striped heavy aerospace bomb)
///   - `Aero_AAMissile.tdcad`      (slim cruciform-fin guided air-to-air interceptor missile)
/// Every file includes `PT` VFX sockets (`weapon_muzzle` / `ordnance_tail` / `missile_exhaust`).
/// </summary>
public static class ClanWeaponBuilder
{
    public const string ErPpcFileName            = "Clan_ERPPC.tdcad";
    public const string ErLargeLaserFileName     = "Clan_ERLargeLaser.tdcad";
    public const string MediumPulseLaserFileName = "Clan_MediumPulseLaser.tdcad";
    public const string HeavyBombFileName        = "Aero_HeavyBomb.tdcad";
    public const string AaMissileFileName        = "Aero_AAMissile.tdcad";

    public static ClanWeaponsBuildReport BuildAllWeapons(string weaponsDirectory)
    {
        Directory.CreateDirectory(weaponsDirectory);
        string texDir = Path.Combine(weaponsDirectory, "textures");
        SabutaiTextureGenerator.GenerateWeaponTextures(texDir);

        WriteWeapon(Path.Combine(weaponsDirectory, ErPpcFileName), GenerateErPpcSource());
        WriteWeapon(Path.Combine(weaponsDirectory, ErLargeLaserFileName), GenerateErLargeLaserSource());
        WriteWeapon(Path.Combine(weaponsDirectory, MediumPulseLaserFileName), GenerateMediumPulseLaserSource());
        WriteWeapon(Path.Combine(weaponsDirectory, HeavyBombFileName), GenerateHeavyBombSource());
        WriteWeapon(Path.Combine(weaponsDirectory, AaMissileFileName), GenerateAaMissileSource());

        return new ClanWeaponsBuildReport(
            WeaponsDirectory: weaponsDirectory,
            TexturesDirectory: texDir,
            WeaponFiles:
            [
                ErPpcFileName,
                ErLargeLaserFileName,
                MediumPulseLaserFileName,
                HeavyBombFileName,
                AaMissileFileName
            ],
            TextureFilesGenerated: 4);
    }

    private static void WriteWeapon(string path, string src) =>
        File.WriteAllText(path, src, Encoding.UTF8);

    public static List<MaterialDef> BuildSharedWeaponMaterials() =>
    [
        new() { Name = "wp_titanium_tex", Color = new Color4(0.95f, 0.96f, 0.98f, 1f), Roughness = 0.30f, Metallic = 0.86f, TexturePath = "textures/weapon_barrel_titanium.png" },
        new() { Name = "wp_erppc_coil",   Color = new Color4(0.96f, 0.98f, 1.00f, 1f), Roughness = 0.34f, Metallic = 0.78f, Emissive = 0.55f, TexturePath = "textures/weapon_erppc_coil.png" },
        new() { Name = "wp_bomb_tex",     Color = new Color4(0.98f, 0.98f, 0.99f, 1f), Roughness = 0.34f, Metallic = 0.24f, TexturePath = "textures/weapon_bomb_striped.png" },
        new() { Name = "wp_missile_tex",  Color = new Color4(0.97f, 0.97f, 0.99f, 1f), Roughness = 0.36f, Metallic = 0.38f, TexturePath = "textures/weapon_missile_body.png" },
        new() { Name = "wp_gunmetal",     Color = new Color4(0.20f, 0.22f, 0.26f, 1f), Roughness = 0.40f, Metallic = 0.84f },
        new() { Name = "wp_dark_steel",   Color = new Color4(0.11f, 0.12f, 0.15f, 1f), Roughness = 0.50f, Metallic = 0.80f },
        new() { Name = "wp_titanium",     Color = new Color4(0.58f, 0.62f, 0.68f, 1f), Roughness = 0.26f, Metallic = 0.90f },
        new() { Name = "wp_chrome",       Color = new Color4(0.84f, 0.88f, 0.92f, 1f), Roughness = 0.14f, Metallic = 0.95f },
        new() { Name = "wp_copper",       Color = new Color4(0.74f, 0.45f, 0.24f, 1f), Roughness = 0.26f, Metallic = 0.90f },
        new() { Name = "wp_brass",        Color = new Color4(0.78f, 0.64f, 0.24f, 1f), Roughness = 0.28f, Metallic = 0.88f },
        new() { Name = "wp_sapphire",     Color = new Color4(0.08f, 0.14f, 0.24f, 1f), Roughness = 0.06f, Metallic = 0.55f },
        new() { Name = "wp_ppc_glow",     Color = new Color4(0.28f, 0.78f, 1.00f, 1f), Roughness = 0.10f, Metallic = 0.10f, Emissive = 4.2f },
        new() { Name = "wp_laser_glow",   Color = new Color4(0.24f, 0.98f, 0.62f, 1f), Roughness = 0.10f, Metallic = 0.10f, Emissive = 3.8f },
        new() { Name = "wp_amber_glow",   Color = new Color4(1.00f, 0.66f, 0.16f, 1f), Roughness = 0.12f, Metallic = 0.10f, Emissive = 3.6f },
        new() { Name = "wp_nozzle_hot",   Color = new Color4(1.00f, 0.42f, 0.12f, 1f), Roughness = 0.16f, Metallic = 0.10f, Emissive = 4.0f }
    ];

    // =========================================================================
    // 1. CLAN ER PPC (Magnetic Particle Accelerator Cannon)
    // =========================================================================
    public static string GenerateErPpcSource()
    {
        const string L = "weapon_erppc";
        var sb = BeginDoc("CLAN AEROSPACE WEAPON SUBMODEL: ER PARTICLE PROJECTION CANNON (1:1 METERS)", L);
        var g = new List<GeometryElement>();

        // Conformal mounting root shroud blending into wingtip pod (Z = -0.22 -> +0.42)
        AddLoftedRevolution(g, "wp_titanium_tex", L, 24,
        [
            (-0.22, 0.240, 0.02),
            ( 0.00, 0.245, 0.25),
            ( 0.26, 0.228, 0.52),
            ( 0.42, 0.205, 0.72)
        ]);
        AddRadialDisc(g, 24, -0.22, 0.240, faceForward: false, "wp_dark_steel", L);

        // Mid magnetic accelerator coil jacket (Z = +0.42 -> +1.36)
        AddLoftedRevolution(g, "wp_erppc_coil", L, 24,
        [
            (0.42, 0.200, 0.00),
            (0.88, 0.198, 0.50),
            (1.36, 0.186, 1.00)
        ]);

        // 7 radial dark-steel radiator cooling fins & 3 glowing cyan ionizing accelerator rings
        for (int i = 0; i < 7; i++)
        {
            double zf = 0.48 + i * 0.132;
            g.Add(new CylElement { Material = "wp_gunmetal", Layer = L, Position = new Vec3(0, 0, zf), Radius = 0.214, Length = 0.026, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });
        }
        foreach (double zc in new[] { 0.61, 0.90, 1.19 })
            g.Add(new CylElement { Material = "wp_ppc_glow", Layer = L, Position = new Vec3(0, 0, zc), Radius = 0.208, Length = 0.032, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });

        // Twin external copper plasma conduits flanking accelerator (X = ±0.215)
        foreach (double sx in new[] { -1.0, 1.0 })
        {
            g.Add(new CylElement { Material = "wp_copper", Layer = L, Position = new Vec3(sx * 0.218, 0, 0.90), Radius = 0.026, Length = 1.05, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new BoxElement { Material = "wp_titanium", Layer = L, Position = new Vec3(sx * 0.215, 0, 0.42), Size = new Vec3(0.06, 0.09, 0.10) });
            g.Add(new BoxElement { Material = "wp_titanium", Layer = L, Position = new Vec3(sx * 0.200, 0, 1.38), Size = new Vec3(0.06, 0.09, 0.10) });
        }

        // Tapered forward barrel + bulbous magnetic focusing muzzle (Z = +1.36 -> +2.44)
        AddLoftedRevolution(g, "wp_titanium_tex", L, 24,
        [
            (1.36, 0.186, 0.20),
            (1.62, 0.145, 0.42),
            (1.94, 0.138, 0.62),
            (2.08, 0.178, 0.76),
            (2.28, 0.172, 0.90),
            (2.42, 0.134, 0.98)
        ]);
        // Recessed muzzle bore & glowing cobalt PPC emitter aperture + 3 peripheral vent ports
        AddLoftedRevolution(g, "wp_dark_steel", L, 20, [(2.42, 0.134, 0), (2.42, 0.095, 0.5), (2.26, 0.088, 1.0)]);
        AddRadialDisc(g, 20, 2.34, 0.088, faceForward: true, "wp_ppc_glow", L);
        for (int k = 0; k < 3; k++)
        {
            double ang = k * (2.0 * System.Math.PI / 3.0) + System.Math.PI * 0.5;
            g.Add(new CylElement
            {
                Material = "wp_dark_steel", Layer = L,
                Position = new Vec3(System.Math.Cos(ang) * 0.165, System.Math.Sin(ang) * 0.165, 2.20),
                Radius = 0.024, Length = 0.04, Segments = 10, RotationDeg = new Vec3(90, 0, 0)
            });
        }

        g.Add(new PtElement { Name = "weapon_muzzle", Layer = L, Position = new Vec3(0, 0, 2.46) });
        EmitElements(sb, g);
        return sb.ToString();
    }

    // =========================================================================
    // 2. CLAN ER LARGE LASER (Nose / Hardpoint Precision Optical Cannon)
    // =========================================================================
    public static string GenerateErLargeLaserSource()
    {
        const string L = "weapon_erll";
        var sb = BeginDoc("CLAN AEROSPACE WEAPON SUBMODEL: ER LARGE LASER CANNON (1:1 METERS)", L);
        var g = new List<GeometryElement>();

        // Dorsal streamlined chin-fairing saddle (integrates seamlessly under Sabutai prow)
        g.Add(new WedgeElement { Material = "wp_gunmetal", Layer = L, Position = new Vec3(0, 0.13, 0.05), Size = new Vec3(0.24, 0.16, 0.72), RotationDeg = new Vec3(0, 0, 0) });

        // Rear collar + main titanium barrel + heat-radiator collar (Z = -0.25 -> +2.18)
        AddLoftedRevolution(g, "wp_titanium_tex", L, 24,
        [
            (-0.25, 0.195, 0.02),
            ( 0.25, 0.205, 0.22),
            ( 0.52, 0.165, 0.38),
            ( 1.25, 0.155, 0.68),
            ( 1.48, 0.172, 0.80),
            ( 1.88, 0.136, 0.92),
            ( 2.16, 0.118, 0.99)
        ]);
        AddRadialDisc(g, 24, -0.25, 0.195, faceForward: false, "wp_dark_steel", L);

        // 4 longitudinal machined heat-sink strakes + glowing emerald power ring
        for (int i = 0; i < 4; i++)
        {
            double ang = i * (System.Math.PI * 0.5) + System.Math.PI * 0.25;
            g.Add(new BoxElement
            {
                Material = "wp_gunmetal", Layer = L,
                Position = new Vec3(System.Math.Cos(ang) * 0.160, System.Math.Sin(ang) * 0.160, 0.88),
                Size = new Vec3(0.032, 0.052, 0.72),
                RotationDeg = new Vec3(0, 0, i * 90.0 + 45.0)
            });
        }
        g.Add(new CylElement { Material = "wp_laser_glow", Layer = L, Position = new Vec3(0, 0, 1.42), Radius = 0.176, Length = 0.028, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "wp_copper",     Layer = L, Position = new Vec3(0, -0.17, 0.65), Radius = 0.024, Length = 0.85, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });

        // Recessed sapphire optical lens & glowing emerald emitter core
        AddLoftedRevolution(g, "wp_dark_steel", L, 20, [(2.16, 0.118, 0), (2.16, 0.088, 0.5), (2.06, 0.082, 1.0)]);
        AddRadialDisc(g, 20, 2.09, 0.082, faceForward: true, "wp_sapphire", L);
        AddRadialDisc(g, 16, 2.11, 0.048, faceForward: true, "wp_laser_glow", L);

        g.Add(new PtElement { Name = "weapon_muzzle", Layer = L, Position = new Vec3(0, 0, 2.20) });
        EmitElements(sb, g);
        return sb.ToString();
    }

    // =========================================================================
    // 3. CLAN MEDIUM PULSE LASER (Inboard Wingtip Hooded Barrel)
    // =========================================================================
    public static string GenerateMediumPulseLaserSource()
    {
        const string L = "weapon_mpl";
        var sb = BeginDoc("CLAN AEROSPACE WEAPON SUBMODEL: MEDIUM PULSE LASER (1:1 METERS)", L);
        var g = new List<GeometryElement>();

        AddLoftedRevolution(g, "wp_titanium_tex", L, 20,
        [
            (-0.18, 0.155, 0.05),
            ( 0.20, 0.160, 0.30),
            ( 0.42, 0.128, 0.50),
            ( 0.96, 0.118, 0.80),
            ( 1.24, 0.098, 0.96)
        ]);
        AddRadialDisc(g, 20, -0.18, 0.155, faceForward: false, "wp_dark_steel", L);

        // Aggressive hooded upper blast shield + cooling jacket rings + copper feed
        g.Add(new BoxElement { Material = "wp_gunmetal", Layer = L, Position = new Vec3(0, 0.12, 0.72), Size = new Vec3(0.14, 0.05, 0.68) });
        foreach (double zc in new[] { 0.54, 0.70, 0.86 })
            g.Add(new CylElement { Material = "wp_titanium", Layer = L, Position = new Vec3(0, 0, zc), Radius = 0.130, Length = 0.025, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });

        // Twin glowing emerald pulse lenses side-by-side inside muzzle hood (honoring Image 1 right wing!)
        AddRadialDisc(g, 16, 1.24, 0.096, faceForward: true, "wp_dark_steel", L);
        foreach (double sx in new[] { -0.042, 0.042 })
        {
            g.Add(new CylElement { Material = "wp_sapphire",   Layer = L, Position = new Vec3(sx, 0, 1.25), Radius = 0.032, Length = 0.03, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "wp_laser_glow", Layer = L, Position = new Vec3(sx, 0, 1.268), Radius = 0.020, Length = 0.014, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
        }

        g.Add(new PtElement { Name = "weapon_muzzle", Layer = L, Position = new Vec3(0, 0, 1.30) });
        EmitElements(sb, g);
        return sb.ToString();
    }

    // =========================================================================
    // 4. AERO HEAVY BOMB / GUIDED STRIKE MUNITION (Green & Amber Stripes)
    // =========================================================================
    public static string GenerateHeavyBombSource()
    {
        const string L = "weapon_heavy_bomb";
        var sb = BeginDoc("AEROSPACE ORDNANCE SUBMODEL: HEAVY GUIDED BOMB / ASM (1:1 METERS)", L);
        var g = new List<GeometryElement>();

        // 24-segment smooth ogive warhead & teardrop boat-tail casing (Z = -0.84 -> +0.96, radius 0.165 m)
        // Dorsal pylon suspension lugs sit along Y = +0.165
        AddLoftedRevolution(g, "wp_bomb_tex", L, 24,
        [
            (-0.84, 0.042, 0.02),
            (-0.68, 0.096, 0.12),
            (-0.46, 0.152, 0.24),
            (-0.18, 0.165, 0.42),
            ( 0.28, 0.165, 0.66),
            ( 0.56, 0.146, 0.80),
            ( 0.78, 0.104, 0.90),
            ( 0.92, 0.052, 0.97),
            ( 0.97, 0.018, 1.00)
        ]);
        AddRadialDisc(g, 20, -0.84, 0.042, faceForward: false, "wp_dark_steel", L);
        // Brass nose contact fuze cap
        g.Add(new CylElement { Material = "wp_brass", Layer = L, Position = new Vec3(0, 0, 0.99), Radius = 0.024, Length = 0.045, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });

        // Dorsal pylon saddle lugs (Y = +0.175)
        foreach (double zl in new[] { -0.14, 0.14 })
            g.Add(new BoxElement { Material = "wp_gunmetal", Layer = L, Position = new Vec3(0, 0.172, zl), Size = new Vec3(0.036, 0.036, 0.048) });

        // 4 cruciform X-fins + aerodynamic shroud ring aft (Z = -0.52 -> -0.84)
        for (int i = 0; i < 4; i++)
        {
            double ang = i * (System.Math.PI * 0.5) + System.Math.PI * 0.25;
            AddSweptFin(g, "wp_titanium", L, ang, zRootFwd: -0.46, zRootAft: -0.80, rRoot: 0.11, zTipFwd: -0.62, zTipAft: -0.85, rTip: 0.26, halfThick: 0.010);
        }
        g.Add(new PtElement { Name = "ordnance_tail", Layer = L, Position = new Vec3(0, 0, -0.86) });
        EmitElements(sb, g);
        return sb.ToString();
    }

    // =========================================================================
    // 5. AERO AIR-TO-AIR INTERCEPTOR MISSILE
    // =========================================================================
    public static string GenerateAaMissileSource()
    {
        const string L = "weapon_aa_missile";
        var sb = BeginDoc("AEROSPACE ORDNANCE SUBMODEL: INTERCEPTOR AIR-TO-AIR MISSILE (1:1 METERS)", L);
        var g = new List<GeometryElement>();

        AddLoftedRevolution(g, "wp_missile_tex", L, 20,
        [
            (-1.02, 0.056, 0.02),
            (-0.88, 0.082, 0.12),
            (-0.20, 0.085, 0.45),
            ( 0.62, 0.085, 0.80),
            ( 0.84, 0.068, 0.90),
            ( 0.99, 0.036, 0.97),
            ( 1.04, 0.018, 1.00)
        ]);
        // Optical sapphire IR dome + amber seeker glow
        g.Add(new CylElement { Material = "wp_sapphire",   Layer = L, Position = new Vec3(0, 0, 1.045), Radius = 0.020, Length = 0.018, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "wp_amber_glow", Layer = L, Position = new Vec3(0, 0, 1.055), Radius = 0.010, Length = 0.008, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });

        // Dorsal launch rail lugs (Y = +0.095)
        foreach (double zl in new[] { -0.25, 0.25 })
            g.Add(new BoxElement { Material = "wp_gunmetal", Layer = L, Position = new Vec3(0, 0.092, zl), Size = new Vec3(0.028, 0.026, 0.044) });

        // 4 forward steering canards & 4 swept tail stabilizer fins
        for (int i = 0; i < 4; i++)
        {
            double ang = i * (System.Math.PI * 0.5) + System.Math.PI * 0.25;
            AddSweptFin(g, "wp_titanium",  L, ang, zRootFwd:  0.64, zRootAft:  0.40, rRoot: 0.08, zTipFwd:  0.46, zTipAft:  0.38, rTip: 0.21, halfThick: 0.007);
            AddSweptFin(g, "wp_gunmetal",  L, ang, zRootFwd: -0.68, zRootAft: -1.00, rRoot: 0.08, zTipFwd: -0.82, zTipAft: -1.02, rTip: 0.24, halfThick: 0.008);
        }

        // Rocket exhaust cone
        AddRadialDisc(g, 18, -1.00, 0.052, faceForward: false, "wp_nozzle_hot", L);
        g.Add(new PtElement { Name = "missile_exhaust", Layer = L, Position = new Vec3(0, 0, -1.05) });
        EmitElements(sb, g);
        return sb.ToString();
    }

    // -------------------------------------------------------------------------
    // SHARED GEOMETRY HELPERS
    // -------------------------------------------------------------------------
    private static StringBuilder BeginDoc(string title, string layer)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# {title}");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var mat in BuildSharedWeaponMaterials())
            sb.AppendLine(TdcadSerializer.SerializeElement(mat));
        sb.AppendLine();
        sb.AppendLine(TdcadSerializer.SerializeElement(new LayerDef { Name = layer, Hidden = false, Cutaway = false, Alpha = 0.24f }));
        sb.AppendLine();
        return sb;
    }

    private static void EmitElements(StringBuilder sb, IEnumerable<GeometryElement> geom)
    {
        foreach (var el in geom)
            sb.AppendLine(TdcadSerializer.SerializeElement(el));
    }

    internal static void AddLoftedRevolution(
        List<GeometryElement> g,
        string mat,
        string layer,
        int segments,
        (double Z, double Radius, double V)[] profile)
    {
        for (int s = 0; s < profile.Length - 1; s++)
        {
            var (z0, r0, v0) = profile[s];
            var (z1, r1, v1) = profile[s + 1];
            for (int i = 0; i < segments; i++)
            {
                double u0 = (double)i / segments;
                double u1 = (double)(i + 1) / segments;
                double a0 = u0 * 2.0 * System.Math.PI;
                double a1 = u1 * 2.0 * System.Math.PI;

                Vec3 p00 = new(System.Math.Cos(a0) * r0, System.Math.Sin(a0) * r0, z0);
                Vec3 p01 = new(System.Math.Cos(a1) * r0, System.Math.Sin(a1) * r0, z0);
                Vec3 p11 = new(System.Math.Cos(a1) * r1, System.Math.Sin(a1) * r1, z1);
                Vec3 p10 = new(System.Math.Cos(a0) * r1, System.Math.Sin(a0) * r1, z1);

                // Outward-facing CCW for z0 < z1 (verified: (p01-p00) x (p10-p00) points radially outward)
                if (z1 >= z0)
                {
                    g.Add(new QuadElement
                    {
                        Material = mat, Layer = layer,
                        P1 = p00, P2 = p01, P3 = p11, P4 = p10,
                        HasExplicitUv = true,
                        Uv1 = new Vec2(u0, v0), Uv2 = new Vec2(u1, v0), Uv3 = new Vec2(u1, v1), Uv4 = new Vec2(u0, v1)
                    });
                }
                else
                {
                    g.Add(new QuadElement
                    {
                        Material = mat, Layer = layer,
                        P1 = p00, P2 = p10, P3 = p11, P4 = p01,
                        HasExplicitUv = true,
                        Uv1 = new Vec2(u0, v0), Uv2 = new Vec2(u0, v1), Uv3 = new Vec2(u1, v1), Uv4 = new Vec2(u1, v0)
                    });
                }
            }
        }
    }

    internal static void AddRadialDisc(List<GeometryElement> g, int segs, double z, double radius, bool faceForward, string mat, string layer)
    {
        Vec3 c = new(0, 0, z);
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * 2.0 * System.Math.PI / segs;
            double a1 = (i + 1) * 2.0 * System.Math.PI / segs;
            Vec3 p0 = new(System.Math.Cos(a0) * radius, System.Math.Sin(a0) * radius, z);
            Vec3 p1 = new(System.Math.Cos(a1) * radius, System.Math.Sin(a1) * radius, z);
            if (faceForward)
                g.Add(new TriElement { Material = mat, Layer = layer, P1 = c, P2 = p0, P3 = p1 });
            else
                g.Add(new TriElement { Material = mat, Layer = layer, P1 = c, P2 = p1, P3 = p0 });
        }
    }

    internal static void AddSweptFin(
        List<GeometryElement> g,
        string mat,
        string layer,
        double angleRad,
        double zRootFwd, double zRootAft, double rRoot,
        double zTipFwd, double zTipAft, double rTip,
        double halfThick)
    {
        double ca = System.Math.Cos(angleRad), sa = System.Math.Sin(angleRad);
        Vec3 radial = new(ca, sa, 0);
        Vec3 perp = new(-sa, ca, 0);

        Vec3 rfMid = radial * rRoot + new Vec3(0, 0, zRootFwd);
        Vec3 raMid = radial * rRoot + new Vec3(0, 0, zRootAft);
        Vec3 tfMid = radial * rTip  + new Vec3(0, 0, zTipFwd);
        Vec3 taMid = radial * rTip  + new Vec3(0, 0, zTipAft);

        Vec3 rfA = rfMid + perp * halfThick, rfB = rfMid - perp * halfThick;
        Vec3 raA = raMid + perp * halfThick, raB = raMid - perp * halfThick;
        Vec3 tfA = tfMid + perp * (halfThick * 0.5), tfB = tfMid - perp * (halfThick * 0.5);
        Vec3 taA = taMid + perp * (halfThick * 0.5), taB = taMid - perp * (halfThick * 0.5);

        EmitOrientedQuad(g, mat, layer, rfA, raA, taA, tfA, rfA + perp);
        EmitOrientedQuad(g, mat, layer, rfB, tfB, taB, raB, rfB - perp);
        EmitOrientedQuad(g, mat, layer, rfB, rfA, tfA, tfB, rfMid + new Vec3(0, 0, 1));
        EmitOrientedQuad(g, mat, layer, raA, raB, taB, taA, raMid - new Vec3(0, 0, 1));
        EmitOrientedQuad(g, mat, layer, tfA, taA, taB, tfB, tfMid + radial);
    }

    internal static void EmitOrientedQuad(List<GeometryElement> g, string mat, string layer, Vec3 a, Vec3 b, Vec3 c, Vec3 d, Vec3 outwardTargetPoint)
    {
        Vec3 center = (a + b + c + d) * 0.25;
        Vec3 n = Vec3.Cross(b - a, c - a);
        if (Vec3.Dot(n, outwardTargetPoint - center) >= 0)
            g.Add(new QuadElement { Material = mat, Layer = layer, P1 = a, P2 = b, P3 = c, P4 = d });
        else
            g.Add(new QuadElement { Material = mat, Layer = layer, P1 = a, P2 = d, P3 = c, P4 = b });
    }
}
