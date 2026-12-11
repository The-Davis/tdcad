using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record ValkyrieLandingGearBuildReport(
    string NoseExtendedPath,
    string NoseRetractedPath,
    string RearExtendedPath,
    string RearRetractedPath,
    string TexturesDirectory,
    int NoseExtendedElements,
    int NoseRetractedElements,
    int RearExtendedElements,
    int RearRetractedElements);

/// <summary>
/// Aerodynamic modernization builder for the F-9 Carrier Fighter - Valkyrie's retractable carrier-grade
/// landing gear (<c>Valkyrie_LandingGear_Front_Extended/Retracted.tdcad</c> and
/// <c>Valkyrie_LandingGear_Rear_Extended/Retracted.tdcad</c>).
///
/// Extended struts rest dead-level on carrier tarmac <c>Y = -1.68 m</c> (giving 0.74 m ground clearance
/// beneath the modernized F-16 belly intake), while retracted assemblies telescope and stow completely
/// inside <see cref="ValkyrieBodyBuilder"/>'s forward nose and twin flank wheel wells.
/// </summary>
public static class ValkyrieLandingGearBuilder
{
    public const string NoseExtendedFileName  = "Valkyrie_LandingGear_Front_Extended.tdcad";
    public const string NoseRetractedFileName = "Valkyrie_LandingGear_Front_Retracted.tdcad";
    public const string RearExtendedFileName  = "Valkyrie_LandingGear_Rear_Extended.tdcad";
    public const string RearRetractedFileName = "Valkyrie_LandingGear_Rear_Retracted.tdcad";

    public const double GroundContactWorldY = -1.68;

    // Body-local trunnion pivots (relative to BodyWorldPos = (-0.1875, 0, 0), +Z forward)
    public static readonly Vec3 NoseTrunnionBodyLocal      = new(0.0,   -0.04,  0.26);
    public static readonly Vec3 RearTrunnionBodyLocalLeft  = new( 1.515, 0.26, -5.18);
    public static readonly Vec3 RearTrunnionBodyLocalRight = new(-1.515, 0.26, -5.18);

    // World trunnion coordinates placed in Valkyrie.tdcad & Valkyrie with Landing Gear down.tdcad
    public static readonly Vec3 NoseTrunnionWorldPos      = ValkyrieBodyBuilder.BodyWorldPos + NoseTrunnionBodyLocal;
    public static readonly Vec3 RearTrunnionWorldPosLeft  = ValkyrieBodyBuilder.BodyWorldPos + RearTrunnionBodyLocalLeft;
    public static readonly Vec3 RearTrunnionWorldPosRight = ValkyrieBodyBuilder.BodyWorldPos + RearTrunnionBodyLocalRight;

    public static ValkyrieLandingGearBuildReport BuildStandaloneLandingGear(string modelDirectory)
    {
        Directory.CreateDirectory(modelDirectory);
        string texDir = Path.Combine(modelDirectory, "textures");
        IndustrialTextureGenerator.GenerateValkyrieIntakeAndGearTextures(texDir);

        string noseExtPath = Path.Combine(modelDirectory, NoseExtendedFileName);
        string noseRetPath = Path.Combine(modelDirectory, NoseRetractedFileName);
        string rearExtPath = Path.Combine(modelDirectory, RearExtendedFileName);
        string rearRetPath = Path.Combine(modelDirectory, RearRetractedFileName);

        var (noseExtSrc, noseExtCount) = GenerateNoseGearTdcadSource(extended: true);
        var (noseRetSrc, noseRetCount) = GenerateNoseGearTdcadSource(extended: false);
        var (rearExtSrc, rearExtCount) = GenerateRearGearTdcadSource(extended: true);
        var (rearRetSrc, rearRetCount) = GenerateRearGearTdcadSource(extended: false);

        File.WriteAllText(noseExtPath, noseExtSrc, Encoding.UTF8);
        File.WriteAllText(noseRetPath, noseRetSrc, Encoding.UTF8);
        File.WriteAllText(rearExtPath, rearExtSrc, Encoding.UTF8);
        File.WriteAllText(rearRetPath, rearRetSrc, Encoding.UTF8);

        return new ValkyrieLandingGearBuildReport(
            NoseExtendedPath: noseExtPath,
            NoseRetractedPath: noseRetPath,
            RearExtendedPath: rearExtPath,
            RearRetractedPath: rearRetPath,
            TexturesDirectory: texDir,
            NoseExtendedElements: noseExtCount,
            NoseRetractedElements: noseRetCount,
            RearExtendedElements: rearExtCount,
            RearRetractedElements: rearRetCount);
    }

    public static List<MaterialDef> BuildMaterials() =>
    [
        new() { Name = "vk_tire_rubber", Color = new Color4(0.92f, 0.92f, 0.95f, 1f), Roughness = 0.84f, Metallic = 0.06f, TexturePath = "textures/valkyrie_tire_tread.png" },
        new() { Name = "vk_olive_solid", Color = new Color4(0.34f, 0.41f, 0.31f, 1f), Roughness = 0.50f, Metallic = 0.46f },
        new() { Name = "vk_sage_solid",  Color = new Color4(0.55f, 0.63f, 0.55f, 1f), Roughness = 0.48f, Metallic = 0.46f },
        new() { Name = "vk_titanium",    Color = new Color4(0.52f, 0.56f, 0.61f, 1f), Roughness = 0.28f, Metallic = 0.90f },
        new() { Name = "vk_gunmetal",    Color = new Color4(0.22f, 0.25f, 0.28f, 1f), Roughness = 0.40f, Metallic = 0.82f },
        new() { Name = "vk_chrome",      Color = new Color4(0.86f, 0.90f, 0.94f, 1f), Roughness = 0.12f, Metallic = 0.96f },
        new() { Name = "vk_ochre_trim",  Color = new Color4(0.78f, 0.58f, 0.16f, 1f), Roughness = 0.38f, Metallic = 0.34f },
        new() { Name = "vk_copper",      Color = new Color4(0.70f, 0.44f, 0.25f, 1f), Roughness = 0.28f, Metallic = 0.88f },
        new() { Name = "vk_hydro_red",   Color = new Color4(0.76f, 0.20f, 0.16f, 1f), Roughness = 0.36f, Metallic = 0.45f },
        new() { Name = "vk_taxi_light",  Color = new Color4(1.00f, 0.96f, 0.84f, 1f), Roughness = 0.12f, Metallic = 0.10f, Emissive = 3.8f },
    ];

    public static (string Source, int ElementCount) GenerateNoseGearTdcadSource(bool extended)
    {
        const string L = "valkyrie_landinggear_front";
        var g = new List<TdcadElement>();

        if (extended)
        {
            // Mount Y = -0.04, Wheel center Y_local = -1.41, Radius = 0.23 -> Ground contact Y_local = -1.64 (World Y = -1.68 m)
            // 1. Trunnion cross-shaft & steering actuator housing
            g.Add(new CylElement { Material = "vk_titanium",    Layer = L, Position = new Vec3(0,  0.00, 0.00), Radius = 0.075, Length = 0.56, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new BoxElement { Material = "vk_gunmetal",    Layer = L, Position = new Vec3(0, -0.05, 0.00), Size = new Vec3(0.24, 0.15, 0.20) });

            // 2. Upper Avenger-olive oleo cylinder (Y = -0.10 -> -0.78)
            g.Add(new CylElement { Material = "vk_olive_solid", Layer = L, Position = new Vec3(0, -0.44, 0.00), Radius = 0.082, Length = 0.68, Segments = 18 });
            g.Add(new CylElement { Material = "vk_ochre_trim",  Layer = L, Position = new Vec3(0, -0.32, 0.00), Radius = 0.086, Length = 0.07, Segments = 18 });
            g.Add(new CylElement { Material = "vk_titanium",    Layer = L, Position = new Vec3(0, -0.77, 0.00), Radius = 0.094, Length = 0.065, Segments = 18 });

            // 3. Steerable chrome oleo piston (Y = -0.78 -> -1.41)
            g.Add(new CylElement { Material = "vk_chrome", Layer = L, Position = new Vec3(0, -1.095, 0.00), Radius = 0.056, Length = 0.63, Segments = 18 });

            // 4. Aft scissor torque links & joint pin
            g.Add(new BoxElement { Material = "vk_titanium", Layer = L, Position = new Vec3(0, -0.96, -0.11), Size = new Vec3(0.064, 0.044, 0.23), RotationDeg = new Vec3(-34, 0, 0) });
            g.Add(new BoxElement { Material = "vk_titanium", Layer = L, Position = new Vec3(0, -1.16, -0.11), Size = new Vec3(0.064, 0.044, 0.23), RotationDeg = new Vec3( 34, 0, 0) });
            g.Add(new CylElement { Material = "vk_chrome",   Layer = L, Position = new Vec3(0, -1.06, -0.20), Radius = 0.022, Length = 0.09, Segments = 10, RotationDeg = new Vec3(0, 0, 90) });

            // 5. Carrier catapult launch bar (forward downward tow shoe) + holdback fitting
            g.Add(new BoxElement { Material = "vk_gunmetal",   Layer = L, Position = new Vec3(0, -1.36, 0.14), Size = new Vec3(0.062, 0.042, 0.30), RotationDeg = new Vec3(46, 0, 0) });
            g.Add(new BoxElement { Material = "vk_ochre_trim", Layer = L, Position = new Vec3(0, -1.46, 0.23), Size = new Vec3(0.072, 0.048, 0.08), RotationDeg = new Vec3(46, 0, 0) });
            g.Add(new BoxElement { Material = "vk_titanium",   Layer = L, Position = new Vec3(0, -1.32, -0.11), Size = new Vec3(0.08, 0.06, 0.10) });

            // 6. Aft folding drag brace & hydraulic steering lines
            g.Add(new CylElement { Material = "vk_titanium",  Layer = L, Position = new Vec3(0, -0.32, -0.33), Radius = 0.036, Length = 0.88, Segments = 12, RotationDeg = new Vec3(-42, 0, 0) });
            g.Add(new CylElement { Material = "vk_chrome",    Layer = L, Position = new Vec3(0, -0.16, -0.47), Radius = 0.024, Length = 0.36, Segments = 10, RotationDeg = new Vec3(-42, 0, 0) });
            g.Add(new CylElement { Material = "vk_hydro_red", Layer = L, Position = new Vec3( 0.072, -0.58, -0.02), Radius = 0.011, Length = 0.82, Segments = 8 });
            g.Add(new CylElement { Material = "vk_copper",    Layer = L, Position = new Vec3(-0.072, -0.58, -0.02), Radius = 0.011, Length = 0.82, Segments = 8 });

            // 7. Dual forward carrier LED taxi/approach spotlights
            g.Add(new BoxElement { Material = "vk_gunmetal",   Layer = L, Position = new Vec3(0, -0.58, 0.11), Size = new Vec3(0.21, 0.095, 0.09) });
            g.Add(new CylElement { Material = "vk_taxi_light", Layer = L, Position = new Vec3(-0.052, -0.58, 0.155), Radius = 0.036, Length = 0.02, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "vk_taxi_light", Layer = L, Position = new Vec3( 0.052, -0.58, 0.155), Radius = 0.036, Length = 0.02, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });

            // 8. Dual carrier nose tires (R = 0.23m -> bottom = -1.64m local -> -1.68m world) + axle + FOD mudguard
            g.Add(new CylElement { Material = "vk_chrome", Layer = L, Position = new Vec3(0, -1.41, 0.00), Radius = 0.044, Length = 0.38, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });
            foreach (double sx in new[] { -0.12, 0.12 })
            {
                g.Add(new CylElement { Material = "vk_tire_rubber", Layer = L, Position = new Vec3(sx, -1.41, 0.00), Radius = 0.23, Length = 0.115, Segments = 24, RotationDeg = new Vec3(0, 0, 90) });
                g.Add(new CylElement { Material = "vk_sage_solid",  Layer = L, Position = new Vec3(sx, -1.41, 0.00), Radius = 0.115, Length = 0.132, Segments = 18, RotationDeg = new Vec3(0, 0, 90) });
            }
            g.Add(new BoxElement { Material = "vk_olive_solid", Layer = L, Position = new Vec3(0, -1.20, -0.17), Size = new Vec3(0.32, 0.028, 0.18), RotationDeg = new Vec3(-24, 0, 0) });
            g.Add(new PtElement  { Name = "valkyrie_nose_gear_contact", Layer = L, Position = new Vec3(0, -1.64, 0.00) });
        }
        else
        {
            // Stowed aft inside forward nose wheel well (|X|<=0.44, Y_body=[-0.38,+0.11], Z_body=[-0.95,+0.42])
            g.Add(new CylElement { Material = "vk_titanium",    Layer = L, Position = new Vec3(0,  0.00,  0.00), Radius = 0.070, Length = 0.42, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new CylElement { Material = "vk_olive_solid", Layer = L, Position = new Vec3(0, -0.05, -0.34), Radius = 0.076, Length = 0.64, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "vk_chrome",      Layer = L, Position = new Vec3(0, -0.07, -0.74), Radius = 0.052, Length = 0.28, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "vk_chrome",      Layer = L, Position = new Vec3(0, -0.09, -0.94), Radius = 0.040, Length = 0.34, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
            foreach (double sx in new[] { -0.12, 0.12 })
            {
                g.Add(new CylElement { Material = "vk_tire_rubber", Layer = L, Position = new Vec3(sx, -0.09, -0.94), Radius = 0.225, Length = 0.112, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });
                g.Add(new CylElement { Material = "vk_sage_solid",  Layer = L, Position = new Vec3(sx, -0.09, -0.94), Radius = 0.110, Length = 0.124, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });
            }
            g.Add(new PtElement { Name = "valkyrie_nose_gear_stowed", Layer = L, Position = new Vec3(0, -0.09, -0.94) });
        }

        string header = extended
            ? "# F-9 CARRIER FIGHTER - VALKYRIE — CARRIER NOSE LANDING GEAR (EXTENDED: LEVEL AT Y=-1.68 m)"
            : "# F-9 CARRIER FIGHTER - VALKYRIE — CARRIER NOSE LANDING GEAR (RETRACTED INSIDE NOSE BAY)";
        return SerializeGearDocument(header, L, g);
    }

    public static (string Source, int ElementCount) GenerateRearGearTdcadSource(bool extended)
    {
        const string L = "valkyrie_landinggear_rear";
        var g = new List<TdcadElement>();

        if (extended)
        {
            // Mount Y = +0.26, Wheel center Y_local = -1.60, Radius = 0.34 -> Ground contact Y_local = -1.94 (World Y = -1.68 m dead-level!)
            // 1. Heavy trunnion cross-shaft, twin yoke lugs & V side-braces
            g.Add(new CylElement { Material = "vk_titanium",    Layer = L, Position = new Vec3(0, 0.00, 0.00), Radius = 0.095, Length = 0.64, Segments = 18, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new BoxElement { Material = "vk_gunmetal",    Layer = L, Position = new Vec3(-0.24, 0.03, 0.00), Size = new Vec3(0.11, 0.22, 0.22) });
            g.Add(new BoxElement { Material = "vk_gunmetal",    Layer = L, Position = new Vec3( 0.24, 0.03, 0.00), Size = new Vec3(0.11, 0.22, 0.22) });
            g.Add(new CylElement { Material = "vk_gunmetal",    Layer = L, Position = new Vec3( 0.13, -0.36, -0.02), Radius = 0.034, Length = 0.78, Segments = 12, RotationDeg = new Vec3(0, 0, -18.5) });
            g.Add(new CylElement { Material = "vk_gunmetal",    Layer = L, Position = new Vec3(-0.13, -0.36, -0.02), Radius = 0.034, Length = 0.78, Segments = 12, RotationDeg = new Vec3(0, 0,  18.5) });

            // 2. Heavy Avenger-olive upper main shock strut (Y = -0.10 -> -1.04) with locking collars & ochre hazard ring
            g.Add(new BoxElement { Material = "vk_olive_solid", Layer = L, Position = new Vec3(0, -0.12, 0.00), Size = new Vec3(0.28, 0.22, 0.26) });
            g.Add(new CylElement { Material = "vk_olive_solid", Layer = L, Position = new Vec3(0, -0.57, 0.00), Radius = 0.105, Length = 0.94, Segments = 18 });
            g.Add(new CylElement { Material = "vk_titanium",    Layer = L, Position = new Vec3(0, -0.26, 0.00), Radius = 0.118, Length = 0.055, Segments = 18 });
            g.Add(new CylElement { Material = "vk_ochre_trim",  Layer = L, Position = new Vec3(0, -0.46, 0.00), Radius = 0.110, Length = 0.09, Segments = 18 });
            g.Add(new CylElement { Material = "vk_titanium",    Layer = L, Position = new Vec3(0, -0.74, 0.00), Radius = 0.118, Length = 0.055, Segments = 18 });
            g.Add(new CylElement { Material = "vk_titanium",    Layer = L, Position = new Vec3(0, -1.02, 0.00), Radius = 0.118, Length = 0.06, Segments = 18 });

            // 3. Stepped titanium barrel & mirror-chrome oleo piston (Y = -1.04 -> -1.60)
            g.Add(new CylElement { Material = "vk_titanium", Layer = L, Position = new Vec3(0, -1.14, 0.00), Radius = 0.088, Length = 0.22, Segments = 18 });
            g.Add(new CylElement { Material = "vk_chrome",   Layer = L, Position = new Vec3(0, -1.42, 0.00), Radius = 0.068, Length = 0.42, Segments = 18 });

            // 4. Heavy aft scissor torque links + aft folding drag brace
            g.Add(new BoxElement { Material = "vk_titanium", Layer = L, Position = new Vec3(0, -1.20, -0.13), Size = new Vec3(0.076, 0.052, 0.26), RotationDeg = new Vec3(-34, 0, 0) });
            g.Add(new BoxElement { Material = "vk_titanium", Layer = L, Position = new Vec3(0, -1.42, -0.13), Size = new Vec3(0.076, 0.052, 0.26), RotationDeg = new Vec3( 34, 0, 0) });
            g.Add(new CylElement { Material = "vk_chrome",   Layer = L, Position = new Vec3(0, -1.31, -0.24), Radius = 0.028, Length = 0.11, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });

            g.Add(new CylElement { Material = "vk_titanium", Layer = L, Position = new Vec3(0, -0.38, -0.40), Radius = 0.042, Length = 1.12, Segments = 12, RotationDeg = new Vec3(-45, 0, 0) });
            g.Add(new CylElement { Material = "vk_chrome",   Layer = L, Position = new Vec3(0, -0.18, -0.60), Radius = 0.028, Length = 0.44, Segments = 10, RotationDeg = new Vec3(-45, 0, 0) });

            // 5. Hydraulic brake manifolds & forward landing floodlight
            g.Add(new CylElement { Material = "vk_hydro_red",  Layer = L, Position = new Vec3( 0.095, -0.68, -0.02), Radius = 0.012, Length = 1.04, Segments = 8 });
            g.Add(new CylElement { Material = "vk_copper",     Layer = L, Position = new Vec3(-0.095, -0.68, -0.02), Radius = 0.012, Length = 1.04, Segments = 8 });
            g.Add(new CylElement { Material = "vk_gunmetal",   Layer = L, Position = new Vec3(0, -0.88, 0.15), Radius = 0.072, Length = 0.095, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "vk_taxi_light", Layer = L, Position = new Vec3(0, -0.88, 0.20), Radius = 0.056, Length = 0.022, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });

            // 6. Dual machined fork arms, chrome axle, wide radial carrier main tire (R=0.34 -> -1.94m) & carbon brake rotor
            g.Add(new BoxElement { Material = "vk_gunmetal", Layer = L, Position = new Vec3(0, -1.48, 0.00), Size = new Vec3(0.40, 0.11, 0.18) });
            g.Add(new BoxElement { Material = "vk_titanium", Layer = L, Position = new Vec3(-0.19, -1.55, 0.00), Size = new Vec3(0.065, 0.22, 0.15) });
            g.Add(new BoxElement { Material = "vk_titanium", Layer = L, Position = new Vec3( 0.19, -1.55, 0.00), Size = new Vec3(0.065, 0.22, 0.15) });
            g.Add(new CylElement { Material = "vk_chrome",   Layer = L, Position = new Vec3(0, -1.60, 0.00), Radius = 0.058, Length = 0.46, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });

            g.Add(new CylElement { Material = "vk_tire_rubber", Layer = L, Position = new Vec3(0, -1.60, 0.00), Radius = 0.34, Length = 0.26, Segments = 28, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new CylElement { Material = "vk_sage_solid",  Layer = L, Position = new Vec3(0, -1.60, 0.00), Radius = 0.18, Length = 0.28, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new CylElement { Material = "vk_gunmetal",    Layer = L, Position = new Vec3(0, -1.60, 0.00), Radius = 0.11, Length = 0.30, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });

            // Aft FOD deflector mudguard
            g.Add(new BoxElement { Material = "vk_olive_solid", Layer = L, Position = new Vec3(0, -1.30, -0.26), Size = new Vec3(0.32, 0.032, 0.25), RotationDeg = new Vec3(-28, 0, 0) });
            g.Add(new PtElement  { Name = "valkyrie_rear_gear_contact", Layer = L, Position = new Vec3(0, -1.94, 0.00) });
        }
        else
        {
            // Stowed aft completely inside fuselage sponson bay (|X|=[1.08,1.95], Y_body=[-0.128,+0.66], Z_body=[-6.86,-4.92])
            g.Add(new CylElement { Material = "vk_titanium",    Layer = L, Position = new Vec3(0,  0.00,  0.00), Radius = 0.085, Length = 0.54, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new CylElement { Material = "vk_olive_solid", Layer = L, Position = new Vec3(0, -0.02, -0.46), Radius = 0.095, Length = 0.88, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "vk_chrome",      Layer = L, Position = new Vec3(0, -0.02, -0.96), Radius = 0.064, Length = 0.34, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "vk_chrome",      Layer = L, Position = new Vec3(0, -0.02, -1.22), Radius = 0.052, Length = 0.34, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new CylElement { Material = "vk_tire_rubber", Layer = L, Position = new Vec3(0, -0.02, -1.22), Radius = 0.335, Length = 0.25, Segments = 24, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new CylElement { Material = "vk_sage_solid",  Layer = L, Position = new Vec3(0, -0.02, -1.22), Radius = 0.175, Length = 0.27, Segments = 18, RotationDeg = new Vec3(0, 0, 90) });
            g.Add(new PtElement  { Name = "valkyrie_rear_gear_stowed", Layer = L, Position = new Vec3(0, -0.02, -1.22) });
        }

        string header = extended
            ? "# F-9 CARRIER FIGHTER - VALKYRIE — CARRIER MAIN LANDING GEAR (EXTENDED: LEVEL AT Y=-1.68 m)"
            : "# F-9 CARRIER FIGHTER - VALKYRIE — CARRIER MAIN LANDING GEAR (RETRACTED INSIDE MAIN BAY)";
        return SerializeGearDocument(header, L, g);
    }

    private static (string Source, int ElementCount) SerializeGearDocument(string header, string layer, List<TdcadElement> elements)
    {
        var sb = new StringBuilder(8_192);
        sb.AppendLine("# ============================================================================");
        sb.AppendLine(header);
        sb.AppendLine("# Local Origin (0,0,0) = Retraction Trunnion Pivot (+Z Forward, +Y Up)");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var mat in BuildMaterials())
            sb.AppendLine(TdcadSerializer.SerializeElement(mat));
        sb.AppendLine();
        sb.AppendLine($"LAYER {layer}");
        sb.AppendLine();

        foreach (var el in elements)
            sb.AppendLine(TdcadSerializer.SerializeElement(el));

        return (sb.ToString(), elements.Count);
    }
}
