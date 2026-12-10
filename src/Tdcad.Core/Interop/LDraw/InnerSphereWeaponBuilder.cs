using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record InnerSphereWeaponsBuildReport(
    string WeaponsDirectory,
    string TexturesDirectory,
    List<string> WeaponFiles,
    int TextureFilesGenerated);

/// <summary>
/// Builds reusable, zero-LEGO, aerodynamic Inner Sphere aerospace weapon submodels in `models/Weapons/`
/// (`1:1` real-world meters, mounting origin `(0,0,0)`, pointing `+Z`, up `+Y`):
///   - `IS_HeavyNoseLaser.tdcad`   (twin-boom long stepped conical metallic nose laser cannon)
///   - `IS_WingMediumLaser.tdcad`  (streamlined embedded wing-leading-edge secondary laser barrel)
/// Both submodels expose `PT weapon_muzzle` VFX sockets and reuse `textures/weapon_is_laser_metal.png`.
/// </summary>
public static class InnerSphereWeaponBuilder
{
    public const string HeavyNoseLaserFileName  = "IS_HeavyNoseLaser.tdcad";
    public const string WingMediumLaserFileName = "IS_WingMediumLaser.tdcad";

    public static InnerSphereWeaponsBuildReport BuildAllWeapons(string weaponsDirectory)
    {
        Directory.CreateDirectory(weaponsDirectory);
        string texDir = Path.Combine(weaponsDirectory, "textures");
        SparrowhawkTextureGenerator.GenerateIsWeaponTextures(texDir);

        File.WriteAllText(Path.Combine(weaponsDirectory, HeavyNoseLaserFileName), GenerateHeavyNoseLaserSource(), Encoding.UTF8);
        File.WriteAllText(Path.Combine(weaponsDirectory, WingMediumLaserFileName), GenerateWingMediumLaserSource(), Encoding.UTF8);

        return new InnerSphereWeaponsBuildReport(
            WeaponsDirectory: weaponsDirectory,
            TexturesDirectory: texDir,
            WeaponFiles:
            [
                HeavyNoseLaserFileName,
                WingMediumLaserFileName
            ],
            TextureFilesGenerated: SparrowhawkTextureGenerator.GeneratedWeaponTextureCount);
    }

    public static List<MaterialDef> BuildMaterials() =>
    [
        new() { Name = "wp_is_laser_metal", Color = new Color4(0.95f, 0.96f, 0.99f, 1f), Roughness = 0.25f, Metallic = 0.88f, TexturePath = "textures/weapon_is_laser_metal.png" },
        new() { Name = "wp_is_titanium",    Color = new Color4(0.68f, 0.72f, 0.78f, 1f), Roughness = 0.24f, Metallic = 0.90f },
        new() { Name = "wp_is_chrome",      Color = new Color4(0.86f, 0.90f, 0.94f, 1f), Roughness = 0.14f, Metallic = 0.95f },
        new() { Name = "wp_is_gunmetal",    Color = new Color4(0.20f, 0.22f, 0.26f, 1f), Roughness = 0.38f, Metallic = 0.86f },
        new() { Name = "wp_is_dark_steel",  Color = new Color4(0.11f, 0.12f, 0.15f, 1f), Roughness = 0.50f, Metallic = 0.82f },
        new() { Name = "wp_is_copper",      Color = new Color4(0.76f, 0.46f, 0.25f, 1f), Roughness = 0.26f, Metallic = 0.90f },
        new() { Name = "wp_is_brass",       Color = new Color4(0.80f, 0.65f, 0.24f, 1f), Roughness = 0.28f, Metallic = 0.88f },
        new() { Name = "wp_is_sapphire",    Color = new Color4(0.08f, 0.14f, 0.26f, 1f), Roughness = 0.06f, Metallic = 0.58f },
        new() { Name = "wp_is_ruby_glow",   Color = new Color4(1.00f, 0.24f, 0.26f, 1f), Roughness = 0.10f, Metallic = 0.10f, Emissive = 3.8f },
        new() { Name = "wp_is_emerald_glow",Color = new Color4(0.24f, 0.98f, 0.58f, 1f), Roughness = 0.10f, Metallic = 0.10f, Emissive = 3.6f }
    ];

    // =========================================================================
    // 1. INNER SPHERE HEAVY NOSE LASER CANNON (~3.45 m stepped conical boom gun)
    // =========================================================================
    public static string GenerateHeavyNoseLaserSource()
    {
        const string L = "weapon_is_nose_laser";
        var sb = BeginDoc("INNER SPHERE AEROSPACE WEAPON SUBMODEL: HEAVY STEPPED NOSE LASER (1:1 METERS)", L);
        var g = new List<GeometryElement>();

        // 1. Root bolted titanium mounting shroud blending cleanly with boom prow collar (Z = -0.15 -> +0.62)
        ClanWeaponBuilder.AddLoftedRevolution(g, "wp_is_laser_metal", L, 24,
        [
            (-0.15, 0.440, 0.00),
            ( 0.05, 0.435, 0.08),
            ( 0.52, 0.365, 0.20),
            ( 0.64, 0.320, 0.24)
        ]);
        ClanWeaponBuilder.AddRadialDisc(g, 24, -0.15, 0.440, faceForward: false, "wp_is_dark_steel", L);
        // Machined titanium attachment flange bolts around breech ring
        for (int k = 0; k < 12; k++)
        {
            double ang = k * (2.0 * System.Math.PI / 12.0);
            g.Add(new CylElement
            {
                Material = "wp_is_chrome", Layer = L,
                Position = new Vec3(System.Math.Cos(ang) * 0.41, System.Math.Sin(ang) * 0.41, 0.06),
                Radius = 0.022, Length = 0.06, Segments = 8, RotationDeg = new Vec3(90, 0, 0)
            });
        }

        // 2. Recessed thermal radiator neck & twin copper capacitor conduits (Z = +0.64 -> +1.02)
        ClanWeaponBuilder.AddLoftedRevolution(g, "wp_is_gunmetal", L, 24,
        [
            (0.64, 0.265, 0.24),
            (1.02, 0.258, 0.34)
        ]);
        for (int i = 0; i < 6; i++)
        {
            double zf = 0.68 + i * 0.060;
            g.Add(new CylElement { Material = "wp_is_titanium", Layer = L, Position = new Vec3(0, 0, zf), Radius = 0.295, Length = 0.022, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });
        }
        foreach (double sy in new[] { -1.0, 1.0 })
        {
            g.Add(new CylElement { Material = "wp_is_copper", Layer = L, Position = new Vec3(0, sy * 0.290, 0.83), Radius = 0.024, Length = 0.48, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
        }

        // 3. Long tapered brushed-metal mid barrel shroud (Z = +1.02 -> +2.42)
        ClanWeaponBuilder.AddLoftedRevolution(g, "wp_is_laser_metal", L, 24,
        [
            (1.02, 0.315, 0.34),
            (1.12, 0.320, 0.38),
            (1.78, 0.275, 0.54),
            (2.36, 0.235, 0.70),
            (2.44, 0.210, 0.73)
        ]);
        // Two heavy external machined clamping collars + recessed vent fairings
        foreach (double zc in new[] { 1.48, 2.02 })
        {
            double rCol = zc < 1.7 ? 0.308 : 0.270;
            g.Add(new CylElement { Material = "wp_is_titanium", Layer = L, Position = new Vec3(0, 0, zc), Radius = rCol, Length = 0.065, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });
        }
        foreach (double sx in new[] { -1.0, 1.0 })
        {
            g.Add(new BoxElement { Material = "wp_is_gunmetal", Layer = L, Position = new Vec3(sx * 0.265, 0, 1.72), Size = new Vec3(0.06, 0.14, 0.72) });
        }

        // 4. Forward tapered emitter tip cone (Z = +2.44 -> +3.36) + slotted muzzle collar
        ClanWeaponBuilder.AddLoftedRevolution(g, "wp_is_laser_metal", L, 24,
        [
            (2.44, 0.205, 0.73),
            (2.54, 0.212, 0.76),
            (3.16, 0.162, 0.92),
            (3.32, 0.148, 0.97),
            (3.36, 0.132, 1.00)
        ]);
        // Brass focusing ring + chrome muzzle tip lip
        g.Add(new CylElement { Material = "wp_is_brass",  Layer = L, Position = new Vec3(0, 0, 2.86), Radius = 0.194, Length = 0.045, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = "wp_is_chrome", Layer = L, Position = new Vec3(0, 0, 3.29), Radius = 0.156, Length = 0.055, Segments = 24, RotationDeg = new Vec3(90, 0, 0) });
        // 4 slotted muzzle stabilizer vanes
        for (int k = 0; k < 4; k++)
        {
            double ang = (k * 90.0 + 45.0) * System.Math.PI / 180.0;
            g.Add(new BoxElement
            {
                Material = "wp_is_gunmetal", Layer = L,
                Position = new Vec3(System.Math.Cos(ang) * 0.154, System.Math.Sin(ang) * 0.154, 3.16),
                Size = new Vec3(0.030, 0.042, 0.24),
                RotationDeg = new Vec3(0, 0, k * 90.0 + 45.0)
            });
        }

        // Recessed sapphire emitter housing + ruby focusing crystal lens + VFX socket
        ClanWeaponBuilder.AddRadialDisc(g, 20, 3.35, 0.125, faceForward: true, "wp_is_sapphire", L);
        g.Add(new CylElement { Material = "wp_is_ruby_glow", Layer = L, Position = new Vec3(0, 0, 3.355), Radius = 0.072, Length = 0.025, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new PtElement  { Name = "weapon_muzzle", Layer = L, Position = new Vec3(0, 0, 3.45) });

        EmitElements(sb, g);
        return sb.ToString();
    }

    // =========================================================================
    // 2. INNER SPHERE EMBEDDED WING MEDIUM LASER (~1.75 m streamlined barrel)
    // =========================================================================
    public static string GenerateWingMediumLaserSource()
    {
        const string L = "weapon_is_wing_laser";
        var sb = BeginDoc("INNER SPHERE AEROSPACE WEAPON SUBMODEL: EMBEDDED WING MEDIUM LASER (1:1 METERS)", L);
        var g = new List<GeometryElement>();

        // 1. Sleek brushed-metal nacelle mounting collar (Z = -0.15 -> +0.58)
        ClanWeaponBuilder.AddLoftedRevolution(g, "wp_is_laser_metal", L, 20,
        [
            (-0.15, 0.215, 0.00),
            ( 0.18, 0.212, 0.16),
            ( 0.56, 0.182, 0.34)
        ]);
        ClanWeaponBuilder.AddRadialDisc(g, 20, -0.15, 0.215, faceForward: false, "wp_is_dark_steel", L);
        g.Add(new CylElement { Material = "wp_is_titanium", Layer = L, Position = new Vec3(0, 0, 0.22), Radius = 0.218, Length = 0.05, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });

        // 2. Dark gunmetal slotted cooling jacket (Z = +0.56 -> +1.14)
        ClanWeaponBuilder.AddLoftedRevolution(g, "wp_is_gunmetal", L, 20,
        [
            (0.56, 0.155, 0.34),
            (1.14, 0.148, 0.64)
        ]);
        for (int i = 0; i < 4; i++)
        {
            double zf = 0.64 + i * 0.115;
            g.Add(new CylElement { Material = "wp_is_titanium", Layer = L, Position = new Vec3(0, 0, zf), Radius = 0.172, Length = 0.020, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
        }
        g.Add(new CylElement { Material = "wp_is_brass", Layer = L, Position = new Vec3(0, 0, 1.08), Radius = 0.164, Length = 0.04, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });

        // 3. Tapered metallic focusing barrel cone (Z = +1.14 -> +1.70)
        ClanWeaponBuilder.AddLoftedRevolution(g, "wp_is_laser_metal", L, 20,
        [
            (1.14, 0.156, 0.64),
            (1.48, 0.128, 0.84),
            (1.70, 0.106, 1.00)
        ]);
        g.Add(new CylElement { Material = "wp_is_chrome", Layer = L, Position = new Vec3(0, 0, 1.66), Radius = 0.112, Length = 0.045, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });

        // Optical bore + glowing emerald lens + VFX socket
        ClanWeaponBuilder.AddRadialDisc(g, 18, 1.69, 0.098, faceForward: true, "wp_is_sapphire", L);
        g.Add(new CylElement { Material = "wp_is_emerald_glow", Layer = L, Position = new Vec3(0, 0, 1.695), Radius = 0.056, Length = 0.022, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new PtElement  { Name = "weapon_muzzle", Layer = L, Position = new Vec3(0, 0, 1.75) });

        EmitElements(sb, g);
        return sb.ToString();
    }

    private static StringBuilder BeginDoc(string title, string layerName)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine($"# {title}");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var mat in BuildMaterials())
            sb.AppendLine(TdcadSerializer.SerializeElement(mat));
        sb.AppendLine();
        sb.AppendLine(TdcadSerializer.SerializeElement(new LayerDef { Name = layerName, Hidden = false, Cutaway = false, Alpha = 0.24f }));
        sb.AppendLine();
        return sb;
    }

    private static void EmitElements(StringBuilder sb, List<GeometryElement> elements)
    {
        foreach (var el in elements)
            sb.AppendLine(TdcadSerializer.SerializeElement(el));
    }
}
