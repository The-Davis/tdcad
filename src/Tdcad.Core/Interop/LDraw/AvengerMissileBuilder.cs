using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record AvengerMissileBuildReport(
    string MissileSubmodelPath,
    int TotalElements,
    double LengthMeters,
    double MaxRadiusMeters);

/// <summary>
/// Builds the standalone, reusable, launchable Exodus Wars capital anti-ship / point-defense
/// cruise missile sub-model (`Avenger_Missile_Modernized.tdcad`).
/// Origin (0,0,0) is centered on the aft booster exhaust rim with the missile pointing straight up (+Y)
/// so it sits natively inside vertical VLS tubes (`ROT 0 0 0`), rotates cleanly into horizontal broadside
/// salvo tubes (`ROT 0 0 -90` for +X / `ROT 0 0 90` for -X), and can be freely duplicated and translated
/// along its launch vector in future animations.
/// </summary>
public static class AvengerMissileBuilder
{
    public const string MissileSubmodelFileName = "Avenger_Missile_Modernized.tdcad";
    public const double MissileLengthMeters = 1.88;

    public static AvengerMissileBuildReport BuildStandaloneMissile(string modelDirectory)
    {
        Directory.CreateDirectory(modelDirectory);
        string texDir = Path.Combine(modelDirectory, "textures");
        if (!File.Exists(Path.Combine(texDir, "engine_hazard_trim.png")))
            IndustrialTextureGenerator.GenerateAvengerEngineTextures(texDir);

        string outPath = Path.Combine(modelDirectory, MissileSubmodelFileName);
        var (source, count) = GenerateMissileTdcadSource();
        File.WriteAllText(outPath, source, Encoding.UTF8);

        return new AvengerMissileBuildReport(
            MissileSubmodelPath: outPath,
            TotalElements: count,
            LengthMeters: MissileLengthMeters,
            MaxRadiusMeters: 0.35);
    }

    public static List<MaterialDef> BuildMissileMaterials() =>
    [
        new() { Name = "msl_body_olive",  Color = new Color4(0.32f, 0.39f, 0.31f, 1f), Roughness = 0.42f, Metallic = 0.65f },
        new() { Name = "msl_gunmetal",    Color = new Color4(0.18f, 0.20f, 0.24f, 1f), Roughness = 0.38f, Metallic = 0.85f },
        new() { Name = "msl_chrome",      Color = new Color4(0.84f, 0.88f, 0.92f, 1f), Roughness = 0.16f, Metallic = 0.95f },
        new() { Name = "msl_copper",      Color = new Color4(0.64f, 0.44f, 0.28f, 1f), Roughness = 0.30f, Metallic = 0.88f },
        new() { Name = "msl_hazard",      Color = new Color4(0.98f, 0.96f, 0.92f, 1f), Roughness = 0.40f, Metallic = 0.35f, TexturePath = "textures/engine_hazard_trim.png", Tile = new Vec2(2, 1) },
        new() { Name = "msl_warhead_hot", Color = new Color4(0.98f, 0.32f, 0.10f, 1f), Roughness = 0.24f, Metallic = 0.22f, Emissive = 1.6f },
        new() { Name = "msl_thruster",    Color = new Color4(1.00f, 0.66f, 0.18f, 1f), Roughness = 0.15f, Metallic = 0.10f, Emissive = 4.0f }
    ];

    public static (string Source, int ElementCount) GenerateMissileTdcadSource()
    {
        var sb = new StringBuilder();
        int totalCount = 0;
        const string L = "avenger_missiles";

        void Emit(TdcadElement el)
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(el));
            totalCount++;
        }

        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# EXODUS WARS — AVENGER CLASS BATTLECRUISER: LAUNCHABLE CRUISE MISSILE");
        sb.AppendLine("# Reusable Animation-Ready Sub-Model (Avenger_Missile_Modernized.tdcad)");
        sb.AppendLine("# Origin (0,0,0) = Booster exhaust rim | Axis = +Y (1.88m total length)");
        sb.AppendLine("# Attach thruster trails to PT exhaust_origin; target lock to PT warhead_tip.");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        foreach (var mat in BuildMissileMaterials())
            Emit(mat);
        sb.AppendLine();

        Emit(new LayerDef { Name = L, Hidden = false, Cutaway = false, Alpha = 0.25f });
        sb.AppendLine();

        // Named VFX / animation attachment anchor points
        Emit(new PtElement { Name = "exhaust_origin", Position = new Vec3(0, 0.0, 0) });
        Emit(new PtElement { Name = "warhead_tip",    Position = new Vec3(0, MissileLengthMeters, 0) });
        sb.AppendLine();

        const int segs = 16;

        // 1. Flared Booster Exhaust Bell (Y = 0.00 -> 0.24) + Glowing Recessed Thruster Throat
        AddVerticalTaperedRing(Emit, segs, y0: 0.00, r0: 0.25, y1: 0.24, r1: 0.19, mat: "msl_gunmetal", layer: L);
        Emit(new CylElement { Material = "msl_thruster", Layer = L, Position = new Vec3(0, 0.04, 0), Radius = 0.16, Length = 0.06, Segments = 14 });

        // 2. 4 Cruciform Folding Stabilizer Fins (fits inside R = 0.35m launch tube!)
        for (int i = 0; i < 4; i++)
        {
            double angDeg = i * 90.0 + 45.0;
            double rad = angDeg * System.Math.PI / 180.0;
            Emit(new BoxElement
            {
                Material = "msl_gunmetal",
                Layer = L,
                Position = new Vec3(System.Math.Cos(rad) * 0.24, 0.32, System.Math.Sin(rad) * 0.24),
                Size = new Vec3(0.20, 0.44, 0.045),
                RotationDeg = new Vec3(0, -angDeg, 0)
            });
            Emit(new BoxElement
            {
                Material = "msl_body_olive",
                Layer = L,
                Position = new Vec3(System.Math.Cos(rad) * 0.32, 0.26, System.Math.Sin(rad) * 0.32),
                Size = new Vec3(0.05, 0.32, 0.055),
                RotationDeg = new Vec3(0, -angDeg, 0)
            });
        }

        // 3. Booster Stage Casing (Y = 0.24 -> 0.72) + Interstage Hazard Band (Y = 0.72 -> 0.86)
        Emit(new CylElement { Material = "msl_gunmetal",   Layer = L, Position = new Vec3(0, 0.48, 0), Radius = 0.22, Length = 0.48, Segments = segs });
        Emit(new CylElement { Material = "msl_hazard",     Layer = L, Position = new Vec3(0, 0.79, 0), Radius = 0.23, Length = 0.14, Segments = segs });

        // 4. Main Armored Warhead Fuselage (Y = 0.86 -> 1.24) + 4 Forward Canard Control Vanes
        Emit(new CylElement { Material = "msl_body_olive", Layer = L, Position = new Vec3(0, 1.05, 0), Radius = 0.23, Length = 0.38, Segments = segs });
        for (int i = 0; i < 4; i++)
        {
            double angDeg = i * 90.0;
            double rad = angDeg * System.Math.PI / 180.0;
            Emit(new BoxElement
            {
                Material = "msl_chrome",
                Layer = L,
                Position = new Vec3(System.Math.Cos(rad) * 0.26, 1.18, System.Math.Sin(rad) * 0.26),
                Size = new Vec3(0.11, 0.14, 0.035),
                RotationDeg = new Vec3(0, -angDeg, 0)
            });
        }

        // 5. Copper Electromagnetic Guidance / Telemetry Collar (Y = 1.24 -> 1.38)
        Emit(new CylElement { Material = "msl_copper",     Layer = L, Position = new Vec3(0, 1.31, 0), Radius = 0.24, Length = 0.14, Segments = segs });

        // 6. Tapered Ogive Warhead Nosecone & Glowing Active-Radar Seeker Dome (Y = 1.38 -> 1.76)
        AddVerticalTaperedRing(Emit, segs, y0: 1.38, r0: 0.23, y1: 1.62, r1: 0.14, mat: "msl_warhead_hot", layer: L);
        AddVerticalTaperedRing(Emit, segs, y0: 1.62, r0: 0.14, y1: 1.76, r1: 0.05, mat: "msl_warhead_hot", layer: L);

        // 7. Chrome Laser / Pitot Seeker Probe Tip (Y = 1.76 -> 1.88)
        Emit(new CylElement { Material = "msl_chrome",     Layer = L, Position = new Vec3(0, 1.82, 0), Radius = 0.035, Length = 0.14, Segments = 10 });

        return (sb.ToString(), totalCount);
    }

    private static void AddVerticalTaperedRing(
        Action<TdcadElement> emit, int segs,
        double y0, double r0, double y1, double r1,
        string mat, string layer)
    {
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * 2.0 * System.Math.PI / segs;
            double a1 = (i + 1) * 2.0 * System.Math.PI / segs;
            Vec3 p00 = new(System.Math.Cos(a0) * r0, y0, System.Math.Sin(a0) * r0);
            Vec3 p01 = new(System.Math.Cos(a1) * r0, y0, System.Math.Sin(a1) * r0);
            Vec3 p11 = new(System.Math.Cos(a1) * r1, y1, System.Math.Sin(a1) * r1);
            Vec3 p10 = new(System.Math.Cos(a0) * r1, y1, System.Math.Sin(a0) * r1);
            // Outward normal: Cross(+Y, +Z_tangent) = +X_radial -> (p00, p10, p11, p01)
            emit(new QuadElement { Material = mat, Layer = layer, P1 = p00, P2 = p10, P3 = p11, P4 = p01 });
        }
    }
}
