using System.Globalization;
using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record AtlasShoulderBuildReport(
    string LeftShoulderPath,
    string RightShoulderPath,
    string TexturesDirectory,
    int NewTextureFilesGenerated,
    int LeftTotalElements,
    int RightTotalElements,
    int ShoulderJointElements);

/// <summary>
/// Builds the high-resolution, concept-art metallic modernized heavy armored shoulder pauldrons
/// (<c>AtlasMW4-LShoulder_Modernized.tdcad</c> and <c>AtlasMW4-RShoulder_Modernized.tdcad</c>) for the
/// 100-ton <b>AS7-D Atlas Assault BattleMech</b>.
/// <para>
/// Authored cleanly upright (Y-up, +Z forward) with local origin <c>(0, 0, 0)</c> locked dead-on the
/// Torso's 12-bolt shoulder trunnion hubs (<c>POS ±3.28 +1.38 -2.1535</c> in <c>AtlasMW4.tdcad</c>):
/// <list type="bullet">
///   <item><b>Concept-Art Arched Blue-Slate Inner Shoulder Drum:</b> Multi-faceted curved blue-slate steel arch wrapping over the shoulder trunnion with 7 raised forged arch ribs &amp; bronze tie-bolts</item>
///   <item><b>Massive Layered Desert-Khaki Armored Pauldron Carapace:</b> Sculpted crown cap with twin vertical lifting lugs, sweeping front/rear brow shields, iconic front-inner circular shoulder bearing boss, steeply sloped outer lateral flank shield with chamfered armor boss &amp; 4-slat cooling louver bay, and lower mud-umber skirt flare</item>
///   <item><b>Exposed Articulated Shoulder Joint (<c>#atlas_shoulder_joint</c>):</b> Heavy forged rotor drum, bronze bearing collar, 12 radial bolts, under-shoulder yoke cradle, twin chrome elevation/abduction hydraulic actuators &amp; braided flex-hoses</item>
///   <item><b>Exact Child Arm Link Preservation:</b> Retains external <c>AtlasMW4-ULArm.tdcad</c> / <c>AtlasMW4-URArm.tdcad</c> REFs at their exact world-preserving transforms so the arms remain cleanly attached until arm modernization</item>
/// </list>
/// </para>
/// </summary>
public static class AtlasShoulderBuilder
{
    public const string LeftShoulderFileName  = "AtlasMW4-LShoulder_Modernized.tdcad";
    public const string RightShoulderFileName = "AtlasMW4-RShoulder_Modernized.tdcad";

    // Exact upright world mounts locked dead-on to AtlasTorsoBuilder.TorsoMountInAtlas + shoulder_pivot_left/right!
    public static readonly Vec3 LeftShoulderMountInAtlas  = new( 3.2736, 1.3800, -2.1535);
    public static readonly Vec3 RightShoulderMountInAtlas = new(-3.2864, 1.3800, -2.1535);

    public static AtlasShoulderBuildReport BuildBothShoulders(string atlasModelDir, bool updateRootAtlas = true)
    {
        Directory.CreateDirectory(atlasModelDir);
        string texDir = Path.Combine(atlasModelDir, "textures");
        int newTex = IndustrialTextureGenerator.GenerateAtlasShoulderTextures(texDir);

        bool hasModernUlArm = File.Exists(Path.Combine(atlasModelDir, AtlasArmBuilder.LeftUpperArmFileName));
        bool hasModernUrArm = File.Exists(Path.Combine(atlasModelDir, AtlasArmBuilder.RightUpperArmFileName));
        bool hasUlArm = hasModernUlArm || File.Exists(Path.Combine(atlasModelDir, "AtlasMW4-ULArm.tdcad"));
        bool hasUrArm = hasModernUrArm || File.Exists(Path.Combine(atlasModelDir, "AtlasMW4-URArm.tdcad"));

        string leftPath = Path.Combine(atlasModelDir, LeftShoulderFileName);
        var (leftSrc, leftEls, jointEls) = BuildShoulderTdcad(isLeft: true, includeChildArmRef: hasUlArm, useModernChildArm: hasModernUlArm);
        File.WriteAllText(leftPath, leftSrc, Encoding.UTF8);

        string rightPath = Path.Combine(atlasModelDir, RightShoulderFileName);
        var (rightSrc, rightEls, _) = BuildShoulderTdcad(isLeft: false, includeChildArmRef: hasUrArm, useModernChildArm: hasModernUrArm);
        File.WriteAllText(rightPath, rightSrc, Encoding.UTF8);

        if (updateRootAtlas)
            UpdateRootAtlasShoulderRefs(Path.Combine(atlasModelDir, "AtlasMW4.tdcad"));

        return new AtlasShoulderBuildReport(
            leftPath,
            rightPath,
            texDir,
            newTex,
            leftEls,
            rightEls,
            jointEls);
    }

    /// <summary>Writes a shoulder pauldron sub-model without nested child arm REF (used by <see cref="FilmStudio.AtlasMechRig"/> for independent arm posing).</summary>
    public static void WriteStandaloneShoulderOnly(string outputPath, bool isLeft)
    {
        var (src, _, _) = BuildShoulderTdcad(isLeft, includeChildArmRef: false, useModernChildArm: false);
        File.WriteAllText(outputPath, src, Encoding.UTF8);
    }

    private static void UpdateRootAtlasShoulderRefs(string rootPath)
    {
        if (!File.Exists(rootPath)) return;
        var lines = File.ReadAllLines(rootPath);
        var outLines = new List<string>(lines.Length);

        foreach (string raw in lines)
        {
            if (raw.Contains("REF AtlasMW4-LShoulder.tdcad ", StringComparison.OrdinalIgnoreCase) ||
                raw.Contains($"REF {LeftShoulderFileName} ", StringComparison.OrdinalIgnoreCase))
            {
                outLines.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "REF {0} POS {1:0.####} {2:0.####} {3:0.####} LAYER atlasmw4_lshoulder",
                    LeftShoulderFileName, LeftShoulderMountInAtlas.X, LeftShoulderMountInAtlas.Y, LeftShoulderMountInAtlas.Z));
                continue;
            }
            if (raw.Contains("REF AtlasMW4-RShoulder.tdcad ", StringComparison.OrdinalIgnoreCase) ||
                raw.Contains($"REF {RightShoulderFileName} ", StringComparison.OrdinalIgnoreCase))
            {
                outLines.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "REF {0} POS {1:0.####} {2:0.####} {3:0.####} LAYER atlasmw4_rshoulder",
                    RightShoulderFileName, RightShoulderMountInAtlas.X, RightShoulderMountInAtlas.Y, RightShoulderMountInAtlas.Z));
                continue;
            }
            outLines.Add(raw);
        }

        File.WriteAllText(rootPath, string.Join(Environment.NewLine, outLines) + Environment.NewLine, Encoding.UTF8);
    }

    private static (string Source, int TotalElements, int JointElements) BuildShoulderTdcad(bool isLeft, bool includeChildArmRef, bool useModernChildArm = false)
    {
        double s = isLeft ? 1.0 : -1.0; // +1 = Left (+X outboard), -1 = Right (-X outboard)

        string layerArmor = isLeft ? "atlas_lshoulder_armor" : "atlas_rshoulder_armor";
        string layerSlate = isLeft ? "atlas_lshoulder_slate" : "atlas_rshoulder_slate";
        string layerMech  = isLeft ? "atlas_lshoulder_mech"  : "atlas_rshoulder_mech";
        string layerChild = isLeft ? "atlasmw4_ularm"        : "atlasmw4_urarm";

        var doc = new TdcadDocument { Unit = "meters" };
        void AddMat(string name, Color4 col, float rough, float metal, float emissive = 0f, string? tex = null)
        {
            var m = new MaterialDef { Name = name, Color = col, Roughness = rough, Metallic = metal, Emissive = emissive, TexturePath = tex };
            doc.Materials[name] = m;
            doc.Lines.Add(new DocumentLine { Element = m });
        }

        // Cohesive Concept-Art Metallic AS7-D Atlas PBR Palette
        AddMat("as_khaki",    new Color4(0.98f, 0.97f, 0.95f, 1f), 0.44f, 0.54f, 0f, "textures/atlas_armor_khaki.png");
        AddMat("as_umber",    new Color4(0.96f, 0.95f, 0.93f, 1f), 0.50f, 0.50f, 0f, "textures/atlas_armor_umber.png");
        AddMat("as_slate",    new Color4(0.96f, 0.97f, 0.99f, 1f), 0.40f, 0.68f, 0f, "textures/atlas_armor_slate.png");
        AddMat("as_gear",     new Color4(0.96f, 0.96f, 0.98f, 1f), 0.34f, 0.84f, 0f, "textures/atlas_mech_gear_steel.png");
        AddMat("as_pauldron", new Color4(0.98f, 0.97f, 0.95f, 1f), 0.44f, 0.55f, 0f, "textures/atlas_shoulder_pauldron.png");
        AddMat("as_slaterib", new Color4(0.96f, 0.97f, 0.99f, 1f), 0.38f, 0.72f, 0f, "textures/atlas_shoulder_slate_rib.png");
        AddMat("as_louver",   new Color4(0.96f, 0.96f, 0.98f, 1f), 0.42f, 0.72f, 0f, "textures/atlas_shin_louver.png");

        AddMat("as_steel",    new Color4(0.42f, 0.44f, 0.48f, 1f), 0.28f, 0.88f);
        AddMat("as_iron",     new Color4(0.18f, 0.19f, 0.21f, 1f), 0.46f, 0.80f);
        AddMat("as_chrome",   new Color4(0.86f, 0.88f, 0.92f, 1f), 0.12f, 0.96f);
        AddMat("as_bronze",   new Color4(0.66f, 0.48f, 0.27f, 1f), 0.28f, 0.88f);
        AddMat("as_hose",     new Color4(0.14f, 0.14f, 0.16f, 1f), 0.72f, 0.35f);

        foreach (string l in new[] { layerArmor, layerSlate, layerMech, layerChild })
        {
            doc.Layers[l] = new LayerDef { Name = l };
            doc.Lines.Add(new DocumentLine { Element = doc.Layers[l] });
        }

        int totalEls = 0, jointEls = 0;
        void AddRoot(GeometryElement el, string layer = "")
        {
            el.Layer = string.IsNullOrEmpty(layer) ? layerArmor : layer;
            doc.Lines.Add(new DocumentLine { Element = el });
            totalEls++;
        }

        // =====================================================================
        // 1. ARTICULATED SHOULDER ROTOR DRUM & ELEVATION YOKE (#atlas_shoulder_joint)
        //    Origin (0, 0, 0) locks 0.000 m flush onto Torso's 12-bolt trunnion!
        // =====================================================================
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "atlas_shoulder_joint" } });
        void AddJoint(GeometryElement el)
        {
            el.Layer = layerMech;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "atlas_shoulder_joint" });
            jointEls++;
        }

        // Heavy forged inner shoulder rotor drum + bronze bearing race + central shaft spanning out to upper arm!
        AddJoint(new CylElement { Material = "as_gear",   Position = new Vec3(s * 0.22, 0, 0), Radius = 0.82, Length = 0.48, Segments = 24, RotationDeg = new Vec3(0, 0, 90) });
        AddJoint(new CylElement { Material = "as_bronze", Position = new Vec3(s * 0.46, 0, 0), Radius = 0.72, Length = 0.14, Segments = 24, RotationDeg = new Vec3(0, 0, 90) });
        AddJoint(new CylElement { Material = "as_steel",  Position = new Vec3(s * 0.78, 0, 0), Radius = 0.56, Length = 0.68, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });
        AddJoint(new CylElement { Material = "as_iron",   Position = new Vec3(s * 1.12, 0, 0), Radius = 0.64, Length = 0.24, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });
        // 12 radial chrome lock-bolts around the shoulder drum flange
        for (int k = 0; k < 12; k++)
        {
            double rad = k * 30.0 * System.Math.PI / 180.0;
            AddJoint(new CylElement
            {
                Material = "as_chrome",
                Position = new Vec3(s * 0.46, System.Math.Sin(rad) * 0.66, System.Math.Cos(rad) * 0.66),
                Radius = 0.036,
                Length = 0.18,
                Segments = 6,
                RotationDeg = new Vec3(0, 0, 90)
            });
        }
        // Forged structural upper-arm hanger yoke extending downward beneath the pauldron
        AddJoint(new BoxElement { Material = "as_iron",   Position = new Vec3(s * 0.96, -0.32, 0.00), Size = new Vec3(0.92, 0.88, 1.18) });
        AddJoint(new BoxElement { Material = "as_steel",  Position = new Vec3(s * 0.96, -0.82, 0.00), Size = new Vec3(0.74, 0.34, 1.04) });
        AddJoint(new CylElement { Material = "as_bronze", Position = new Vec3(s * 0.96, -0.94, 0.00), Radius = 0.28, Length = 1.24, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });

        // Twin heavy shoulder elevation / abduction hydraulic pistons bracing trunnion -> pauldron crown!
        AddHydraulicPiston(AddJoint,
            new Vec3(s * 0.24,  0.56,  0.62),
            new Vec3(s * 1.38,  1.22,  0.68),
            barrelRadius: 0.088, rodRadius: 0.052, barrelFraction: 0.54);
        AddHydraulicPiston(AddJoint,
            new Vec3(s * 0.24,  0.56, -0.62),
            new Vec3(s * 1.38,  1.22, -0.68),
            barrelRadius: 0.088, rodRadius: 0.052, barrelFraction: 0.54);

        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        AddRoot(new RefElement { Target = "#atlas_shoulder_joint", Position = Vec3.Zero }, layerMech);

        // =====================================================================
        // 2. CONCEPT-ART ARCHED BLUE-SLATE INNER SHOULDER DRUM (X = s*0.18..s*0.92)
        //    Solid dark-iron inner bulkhead drum wrapped by 7 faceted curved blue-slate ribs!
        // =====================================================================
        AddRoot(new CylElement
        {
            Material = "as_iron",
            Position = new Vec3(s * 0.58, 0.28, 0.00),
            Radius = 1.24,
            Length = 0.72,
            Segments = 24,
            RotationDeg = new Vec3(0, 0, 90)
        }, layerMech);
        for (int i = -3; i <= 3; i++)
        {
            double angDeg = i * 22.0; // -66 deg (aft) -> 0 deg (crown) -> +66 deg (fore)
            double angRad = angDeg * System.Math.PI / 180.0;
            double ry = 0.28 + System.Math.Cos(angRad) * 1.38;
            double rz = System.Math.Sin(angRad) * 1.38;

            // Main blue-slate arched armor segment (`atlas_shoulder_slate_rib.png`)
            AddRoot(new BoxElement
            {
                Material = "as_slaterib",
                Position = new Vec3(s * 0.58, ry, rz),
                Size = new Vec3(0.74, 0.26, 0.58),
                RotationDeg = new Vec3(angDeg, 0, -s * 8)
            }, layerSlate);

            // Raised steel arch divider rib & bronze tie-bolt on every segment
            double ribY = 0.28 + System.Math.Cos(angRad) * 1.50;
            double ribZ = System.Math.Sin(angRad) * 1.50;
            AddRoot(new BoxElement
            {
                Material = (i % 2 == 0) ? "as_steel" : "as_gear",
                Position = new Vec3(s * 0.58, ribY, ribZ),
                Size = new Vec3(0.80, 0.09, 0.12),
                RotationDeg = new Vec3(angDeg, 0, -s * 8)
            }, layerSlate);
        }

        // Inner-flank protective khaki rim lip bordering the blue-slate shoulder arch!
        for (int i = -2; i <= 2; i++)
        {
            double angDeg = i * 28.0;
            double angRad = angDeg * System.Math.PI / 180.0;
            double ry = 0.28 + System.Math.Cos(angRad) * 1.44;
            double rz = System.Math.Sin(angRad) * 1.44;
            AddRoot(new BoxElement
            {
                Material = "as_khaki",
                Position = new Vec3(s * 0.16, ry, rz),
                Size = new Vec3(0.16, 0.28, 0.68),
                RotationDeg = new Vec3(angDeg, 0, 0)
            }, layerArmor);
        }

        // =====================================================================
        // 3. MASSIVE LAYERED DESERT-KHAKI ARMORED PAULDRON CARAPACE
        //    Sweeping faceted crown cap, twin top lifting lugs, front/rear brow
        //    shields, iconic circular front pivot boss & sloped outer flank shield!
        // =====================================================================
        // 3a. Heavy Faceted Pauldron Crown Cap (Y = +1.30 .. +1.84, X = s*0.95..s*1.85)
        AddRoot(new BoxElement
        {
            Material = "as_pauldron",
            Position = new Vec3(s * 1.38, 1.52, 0.00),
            Size = new Vec3(1.18, 0.42, 2.26),
            RotationDeg = new Vec3(0, 0, -s * 22)
        }, layerArmor);
        // Front-crown & rear-crown sloped khaki brow wedges seamlessly closing the pauldron dome
        foreach (int zSide in new[] { -1, 1 })
        {
            AddRoot(new BoxElement
            {
                Material = "as_pauldron",
                Position = new Vec3(s * 1.32, 1.16, zSide * 1.16),
                Size = new Vec3(1.18, 0.54, 0.86),
                RotationDeg = new Vec3(zSide * 34, 0, -s * 20)
            }, layerArmor);
            // Sweeping lower front & rear pauldron cheek guards shielding the shoulder joint (matched slope!)
            AddRoot(new BoxElement
            {
                Material = "as_pauldron",
                Position = new Vec3(s * 1.24, 0.28, zSide * 1.38),
                Size = new Vec3(1.44, 1.18, 0.28),
                RotationDeg = new Vec3(zSide * 8, -s * zSide * 8, s * 10)
            }, layerArmor);
            // Dark slate trim bar & steel vertical stiffener along front & rear pauldron brows
            AddRoot(new BoxElement
            {
                Material = "as_slate",
                Position = new Vec3(s * 1.28, -0.30, zSide * 1.44),
                Size = new Vec3(1.38, 0.14, 0.18),
                RotationDeg = new Vec3(zSide * 8, -s * zSide * 8, s * 10)
            }, layerSlate);
            AddRoot(new BoxElement
            {
                Material = "as_steel",
                Position = new Vec3(s * 1.34, 0.30, zSide * 1.52),
                Size = new Vec3(0.14, 1.04, 0.08),
                RotationDeg = new Vec3(zSide * 8, -s * zSide * 8, s * 10)
            }, layerMech);
        }

        // Concept-Art Twin Proud Vertical Crane Lifting Lugs & Sensor Brackets atop Shoulder Crown!
        foreach (int zSide in new[] { -1, 1 })
        {
            AddRoot(new BoxElement
            {
                Material = "as_khaki",
                Position = new Vec3(s * 0.96, 1.84, zSide * 0.64),
                Size = new Vec3(0.24, 0.34, 0.30),
                RotationDeg = new Vec3(0, 0, -s * 10)
            }, layerArmor);
            AddRoot(new BoxElement
            {
                Material = "as_steel",
                Position = new Vec3(s * 0.96, 2.02, zSide * 0.64),
                Size = new Vec3(0.10, 0.18, 0.20),
                RotationDeg = new Vec3(0, 0, -s * 10)
            }, layerMech);
        }
        // Central crowned steel spine handle bar across the top of the pauldron
        AddRoot(new BoxElement { Material = "as_slate", Position = new Vec3(s * 1.24, 1.78, 0.00), Size = new Vec3(0.46, 0.16, 1.18), RotationDeg = new Vec3(0, 0, -s * 22) }, layerSlate);

        // ICONIC CONCEPT-ART CIRCULAR FRONT-INNER SHOULDER BEARING BOSS (+Z front face!)
        AddRoot(new CylElement { Material = "as_gear",   Position = new Vec3(s * 0.56, 0.14, 1.48), Radius = 0.32, Length = 0.20, Segments = 20, RotationDeg = new Vec3(90, 0, 0) }, layerMech);
        AddRoot(new CylElement { Material = "as_bronze", Position = new Vec3(s * 0.56, 0.14, 1.56), Radius = 0.22, Length = 0.10, Segments = 18, RotationDeg = new Vec3(90, 0, 0) }, layerMech);
        AddRoot(new CylElement { Material = "as_chrome", Position = new Vec3(s * 0.56, 0.14, 1.61), Radius = 0.08, Length = 0.08, Segments = 6,  RotationDeg = new Vec3(90, 0, 0) }, layerMech);
        // Matching rear hydraulic manifold boss on -Z rear face
        AddRoot(new CylElement { Material = "as_gear",   Position = new Vec3(s * 0.56, 0.14, -1.48), Radius = 0.28, Length = 0.20, Segments = 18, RotationDeg = new Vec3(90, 0, 0) }, layerMech);
        AddRoot(new CylElement { Material = "as_bronze", Position = new Vec3(s * 0.56, 0.14, -1.56), Radius = 0.16, Length = 0.10, Segments = 16, RotationDeg = new Vec3(90, 0, 0) }, layerMech);

        // 3b. Steeply Sloped Massive Outer Lateral Pauldron Shield (X = s*1.82..s*2.32!)
        // Main upper outer flank plate (weathered desert-khaki `atlas_shoulder_pauldron.png`)
        AddRoot(new BoxElement
        {
            Material = "as_pauldron",
            Position = new Vec3(s * 1.98, 0.62, 0.00),
            Size = new Vec3(0.36, 1.58, 2.66),
            RotationDeg = new Vec3(0, 0, s * 16)
        }, layerArmor);
        // Lower flared mud-scuffed bronze-umber outer skirt shielding the bicep/deltoid!
        AddRoot(new BoxElement
        {
            Material = "as_umber",
            Position = new Vec3(s * 2.08, -0.34, 0.00),
            Size = new Vec3(0.30, 0.68, 2.42),
            RotationDeg = new Vec3(0, 0, s * 22)
        }, layerArmor);

        // Proud Chamfered Hex-Beveled Outer Pauldron Armor Boss Plate (breaks up any flat silhouette!)
        AddRoot(new BoxElement
        {
            Material = "as_khaki",
            Position = new Vec3(s * 2.18, 0.68, 0.00),
            Size = new Vec3(0.22, 1.02, 1.62),
            RotationDeg = new Vec3(0, 0, s * 16)
        }, layerArmor);
        AddRoot(new BoxElement
        {
            Material = "as_slate",
            Position = new Vec3(s * 2.28, 0.68, 0.00),
            Size = new Vec3(0.10, 0.68, 1.18),
            RotationDeg = new Vec3(0, 0, s * 16)
        }, layerSlate);
        // Recessed 4-Slat Side Shoulder Cooling Louver Bay inside outer armor boss!
        AddRoot(new BoxElement
        {
            Material = "as_louver",
            Position = new Vec3(s * 2.33, 0.68, 0.00),
            Size = new Vec3(0.06, 0.54, 0.94),
            RotationDeg = new Vec3(0, 0, s * 16)
        }, layerMech);
        for (int v = 0; v < 4; v++)
        {
            double vy = 0.86 - v * 0.12;
            AddRoot(new BoxElement
            {
                Material = (v % 2 == 0) ? "as_steel" : "as_gear",
                Position = new Vec3(s * (2.37 - v * 0.032), vy, 0.00),
                Size = new Vec3(0.08, 0.055, 0.84),
                RotationDeg = new Vec3(0, 0, -s * 18)
            }, layerMech);
        }

        // Front & Rear Outer Chamfered Corner Armor Facets wrapping smoothly from outer shield to front/rear brows!
        foreach (int zSide in new[] { -1, 1 })
        {
            AddRoot(new BoxElement
            {
                Material = "as_pauldron",
                Position = new Vec3(s * 1.84, 0.44, zSide * 1.24),
                Size = new Vec3(0.32, 1.46, 0.56),
                RotationDeg = new Vec3(zSide * 8, -s * zSide * 38, s * 14)
            }, layerArmor);
            // Flanking vertical steel armor guard rails + 4 gleaming corner hex bolts on outer armor boss!
            AddRoot(new BoxElement
            {
                Material = "as_steel",
                Position = new Vec3(s * 2.30, 0.68, zSide * 0.78),
                Size = new Vec3(0.08, 0.92, 0.10),
                RotationDeg = new Vec3(0, 0, s * 16)
            }, layerMech);
            AddRoot(new CylElement
            {
                Material = "as_chrome",
                Position = new Vec3(s * 2.24, 0.98, zSide * 0.64),
                Radius = 0.038,
                Length = 0.10,
                Segments = 6,
                RotationDeg = new Vec3(0, 0, 90)
            }, layerMech);
            AddRoot(new CylElement
            {
                Material = "as_chrome",
                Position = new Vec3(s * 2.38, 0.38, zSide * 0.64),
                Radius = 0.038,
                Length = 0.10,
                Segments = 6,
                RotationDeg = new Vec3(0, 0, 90)
            }, layerMech);
        }

        // Under-shoulder armored hydraulic conduit looping from trunnion out to outer shoulder actuator
        AddSegmentedHose(
            el => AddRoot(el, layerMech),
            [
                new Vec3(s * 0.38, -0.52, -0.56),
                new Vec3(s * 0.88, -0.68, -0.78),
                new Vec3(s * 1.46, -0.46, -0.74),
                new Vec3(s * 1.72,  0.12, -0.56)
            ],
            radius: 0.048);

        // =====================================================================
        // 4. PRESERVED EXTERNAL CHILD UPPER-ARM SUB-MODEL REFERENCE
        //    Exact world-preserving transform keeps ULArm / URArm locked in place!
        // =====================================================================
        if (includeChildArmRef)
        {
            if (useModernChildArm)
            {
                AddRoot(new RefElement
                {
                    Target = isLeft ? AtlasArmBuilder.LeftUpperArmFileName : AtlasArmBuilder.RightUpperArmFileName,
                    Position = isLeft ? AtlasArmBuilder.LeftUpperArmMountInShoulder : AtlasArmBuilder.RightUpperArmMountInShoulder
                }, layerChild);
            }
            else if (isLeft)
            {
                AddRoot(new RefElement
                {
                    Target = "AtlasMW4-ULArm.tdcad",
                    Position = new Vec3(1.5950, -1.5232, 0.9506),
                    RotationDeg = new Vec3(14.825, -2.320, 8.698)
                }, layerChild);
            }
            else
            {
                AddRoot(new RefElement
                {
                    Target = "AtlasMW4-URArm.tdcad",
                    Position = new Vec3(0.2613, -1.7949, 0.8778),
                    RotationDeg = new Vec3(14.825, 2.320, -8.698)
                }, layerChild);
            }
        }

        // =====================================================================
        // 5. RIGGING & ARTICULATION ANCHOR POINTS
        // =====================================================================
        AddRoot(new PtElement { Name = "shoulder_pitch_pivot", Position = Vec3.Zero }, layerMech);
        AddRoot(new PtElement { Name = "upper_arm_mount",      Position = new Vec3(s * 0.96, -0.94, 0.00) }, layerMech);
        AddRoot(new PtElement { Name = "pauldron_crown",       Position = new Vec3(s * 1.24,  1.88, 0.00) }, layerArmor);
        AddRoot(new PtElement { Name = "pauldron_outer_boss",  Position = new Vec3(s * 2.38,  0.68, 0.00) }, layerArmor);

        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine($"# AS7-D ATLAS ASSAULT BATTLEMECH — MODERNIZED {(isLeft ? "LEFT SHOULDER PAULDRON (LShoulder)" : "RIGHT SHOULDER PAULDRON (RShoulder)")}");
        sb.AppendLine("# Origin (0,0,0) = Shoulder Pitch Pivot (locks flush to Torso 12-bolt trunnion)");
        sb.AppendLine("# Concept-Art Arched Blue-Slate Inner Drum + Layered Desert-Khaki Armor Pauldron");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var line in doc.Lines)
        {
            if (line.Element is null) continue;
            string indent = line.SubmodelScope is not null ? "  " : "";
            sb.AppendLine(TdcadSerializer.SerializeElement(line.Element, indent: indent));
        }
        return (sb.ToString(), totalEls, jointEls);
    }

    private static void AddHydraulicPiston(
        Action<GeometryElement> emit,
        Vec3 start,
        Vec3 end,
        double barrelRadius,
        double rodRadius,
        double barrelFraction = 0.55)
    {
        Vec3 delta = end - start;
        double totalLen = delta.Length;
        if (totalLen < 1e-4) return;
        Vec3 dir = delta / totalLen;
        Vec3 rot = CylinderRotationFromDir(dir);

        double barrelLen = totalLen * barrelFraction;
        double rodLen = totalLen * (1.0 - barrelFraction) + 0.14;

        Vec3 barrelMid = start + dir * (barrelLen * 0.5);
        Vec3 collarPos = start + dir * barrelLen;
        Vec3 rodMid    = start + dir * (totalLen - rodLen * 0.5);

        emit(new CylElement { Material = "as_gear",   Position = barrelMid, Radius = barrelRadius,        Length = barrelLen, Segments = 14, RotationDeg = rot });
        emit(new CylElement { Material = "as_bronze", Position = collarPos, Radius = barrelRadius * 1.18, Length = 0.09,      Segments = 14, RotationDeg = rot });
        emit(new CylElement { Material = "as_chrome", Position = rodMid,    Radius = rodRadius,           Length = rodLen,    Segments = 12, RotationDeg = rot });
        emit(new CylElement { Material = "as_bronze", Position = start,     Radius = barrelRadius * 1.08, Length = barrelRadius * 2.0, Segments = 10, RotationDeg = new Vec3(0, 0, 90) });
        emit(new CylElement { Material = "as_bronze", Position = end,       Radius = barrelRadius * 0.94, Length = barrelRadius * 1.8, Segments = 10, RotationDeg = new Vec3(0, 0, 90) });
    }

    private static void AddSegmentedHose(Action<GeometryElement> emit, Vec3[] pts, double radius)
    {
        for (int i = 0; i < pts.Length - 1; i++)
        {
            Vec3 a = pts[i];
            Vec3 b = pts[i + 1];
            Vec3 d = b - a;
            double len = d.Length;
            if (len < 1e-4) continue;
            Vec3 rot = CylinderRotationFromDir(d / len);
            emit(new CylElement
            {
                Material = "as_hose",
                Position = (a + b) * 0.5,
                Radius = radius,
                Length = len + radius * 0.8,
                Segments = 10,
                RotationDeg = rot
            });
            if (i > 0)
                emit(new CylElement { Material = "as_steel", Position = a, Radius = radius * 1.32, Length = radius * 1.4, Segments = 10, RotationDeg = rot });
        }
    }

    private static Vec3 CylinderRotationFromDir(Vec3 unitDir)
    {
        double dy = System.Math.Clamp(unitDir.Y, -1.0, 1.0);
        double rx = System.Math.Acos(dy) * 180.0 / System.Math.PI;
        double sinRx = System.Math.Sqrt(System.Math.Max(0.0, 1.0 - dy * dy));
        double ry = (sinRx > 1e-5) ? System.Math.Atan2(unitDir.X, unitDir.Z) * 180.0 / System.Math.PI : 0.0;
        return new Vec3(rx, ry, 0.0);
    }
}
