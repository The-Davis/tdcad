using System.Globalization;
using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record AtlasArmBuildReport(
    string LeftUpperArmPath,
    string RightUpperArmPath,
    string LowerArmPath,
    string TexturesDirectory,
    int NewTextureFilesGenerated,
    int UpperArmElements,
    int ElbowRotorElements,
    int LowerArmElements,
    int MediumLaserElements);

/// <summary>
/// Builds the high-resolution, concept-art metallic modernized upper &amp; lower arm assemblies
/// (<c>AtlasMW4-ULArm_Modernized.tdcad</c>, <c>AtlasMW4-URArm_Modernized.tdcad</c>, and
/// <c>AtlasMW4-LowerArm_Modernized.tdcad</c>) for the 100-ton <b>AS7-D Atlas Assault BattleMech</b>.
/// <para>
/// Authored cleanly upright with exact shoulder → elbow → wrist mechanical lock:
/// <list type="bullet">
///   <item><b>Modernized Upper Arms (<c>ULArm</c> &amp; <c>URArm</c>):</b> Origin <c>(0, 0, 0)</c> locks straight onto <c>LShoulder</c>/<c>RShoulder</c>'s <c>upper_arm_mount</c> (<c>±0.96, -0.94, 0</c>), featuring a 12-bolt bicep yaw-rotation turret bearing, layered desert-khaki/bronze-umber bicep armor, twin fore/aft hydraulic myomer pistons, and a massive articulated <c>#atlas_elbow_rotor</c> drum at <c>Y = -3.065 m</c></item>
///   <item><b>Modernized Lower Arm Gauntlet (<c>LowerArm</c>):</b> Shared symmetric heavy armored forearm gauntlet spanning from the dual-cheek elbow receiver (<c>Z = +0.22</c>, capped by an armored rear elbow ram) forward to a 12-bolt circular wrist-rotation cuff (<c>Z = +3.24</c>), complete with 5-slat lateral cooling louvers and twin ventral wrist-flexor pistons</item>
///   <item><b>Showstopper Dorsal Arm-Mounted Medium Laser (<c>#atlas_arm_medium_laser</c>):</b> Faceted dark blue-slate/khaki capacitor housing with copper heatsink fins, caged glowing emerald capacitor charge-cells, braided high-voltage power conduits, multi-stage focusing barrel with 4 copper-bronze magnetic focusing rings, twin chrome alignment rails, and a flared emitter crown housing a glowing emerald BattleTech Medium Laser crystal lens</item>
/// </list>
/// </para>
/// </summary>
public static class AtlasArmBuilder
{
    public const string LeftUpperArmFileName  = "AtlasMW4-ULArm_Modernized.tdcad";
    public const string RightUpperArmFileName = "AtlasMW4-URArm_Modernized.tdcad";
    public const string LowerArmFileName      = "AtlasMW4-LowerArm_Modernized.tdcad";

    /// <summary>Exact local position inside LShoulder_Modernized / RShoulder_Modernized where UpperArm attaches.</summary>
    public static readonly Vec3 LeftUpperArmMountInShoulder  = new( 0.96, -0.94, 0.00);
    public static readonly Vec3 RightUpperArmMountInShoulder = new(-0.96, -0.94, 0.00);

    /// <summary>Vertical drop from shoulder upper_arm_mount (Y=0) down to elbow rotor axle (Y=-3.065).</summary>
    public const double UpperArmElbowDropY = 3.065;

    // Exact mounts of LowerArm in AtlasMW4.tdcad (matching original forearm & hand alignment!)
    public static readonly Vec3 LeftLowerArmMountInAtlas  = new( 4.3249, -1.5750, -2.3735);
    public static readonly Vec3 RightLowerArmMountInAtlas = new(-4.3001, -1.5750, -2.3735);

    public static AtlasArmBuildReport BuildAllArms(string atlasModelDir, bool updateParentFiles = true)
    {
        Directory.CreateDirectory(atlasModelDir);
        string texDir = Path.Combine(atlasModelDir, "textures");
        int newTex = IndustrialTextureGenerator.GenerateAtlasArmTextures(texDir);

        string leftPath = Path.Combine(atlasModelDir, LeftUpperArmFileName);
        var (leftSrc, upperEls, elbowEls) = BuildUpperArmTdcad(isLeft: true);
        File.WriteAllText(leftPath, leftSrc, Encoding.UTF8);

        string rightPath = Path.Combine(atlasModelDir, RightUpperArmFileName);
        var (rightSrc, _, _) = BuildUpperArmTdcad(isLeft: false);
        File.WriteAllText(rightPath, rightSrc, Encoding.UTF8);

        string lowerPath = Path.Combine(atlasModelDir, LowerArmFileName);
        var (lowerSrc, lowerEls, laserEls) = BuildLowerArmTdcad();
        File.WriteAllText(lowerPath, lowerSrc, Encoding.UTF8);

        if (updateParentFiles)
        {
            UpdateShoulderChildRef(Path.Combine(atlasModelDir, AtlasShoulderBuilder.LeftShoulderFileName), isLeft: true);
            UpdateShoulderChildRef(Path.Combine(atlasModelDir, AtlasShoulderBuilder.RightShoulderFileName), isLeft: false);
            UpdateRootAtlasLowerArmRefs(Path.Combine(atlasModelDir, "AtlasMW4.tdcad"));
        }

        return new AtlasArmBuildReport(
            leftPath,
            rightPath,
            lowerPath,
            texDir,
            newTex,
            upperEls,
            elbowEls,
            lowerEls,
            laserEls);
    }

    private static void UpdateShoulderChildRef(string shoulderPath, bool isLeft)
    {
        if (!File.Exists(shoulderPath)) return;
        string oldName = isLeft ? "AtlasMW4-ULArm.tdcad" : "AtlasMW4-URArm.tdcad";
        string newName = isLeft ? LeftUpperArmFileName   : RightUpperArmFileName;
        Vec3 pos       = isLeft ? LeftUpperArmMountInShoulder : RightUpperArmMountInShoulder;
        string layer   = isLeft ? "atlasmw4_ularm"       : "atlasmw4_urarm";

        var lines = File.ReadAllLines(shoulderPath);
        var outLines = new List<string>(lines.Length);
        foreach (string raw in lines)
        {
            if (raw.Contains($"REF {oldName} ", StringComparison.OrdinalIgnoreCase) ||
                raw.Contains($"REF {newName} ", StringComparison.OrdinalIgnoreCase))
            {
                outLines.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "REF {0} POS {1:0.####} {2:0.####} {3:0.####} LAYER {4}",
                    newName, pos.X, pos.Y, pos.Z, layer));
                continue;
            }
            outLines.Add(raw);
        }
        File.WriteAllText(shoulderPath, string.Join(Environment.NewLine, outLines) + Environment.NewLine, Encoding.UTF8);
    }

    private static void UpdateRootAtlasLowerArmRefs(string rootPath)
    {
        if (!File.Exists(rootPath)) return;
        var lines = File.ReadAllLines(rootPath);
        var outLines = new List<string>(lines.Length);
        int idx = 0;

        foreach (string raw in lines)
        {
            if (raw.Contains("REF AtlasMW4-LowerArm.tdcad ", StringComparison.OrdinalIgnoreCase) ||
                raw.Contains($"REF {LowerArmFileName} ", StringComparison.OrdinalIgnoreCase))
            {
                Vec3 pos = (idx == 0) ? LeftLowerArmMountInAtlas : RightLowerArmMountInAtlas;
                outLines.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "REF {0} POS {1:0.####} {2:0.####} {3:0.####} LAYER atlasmw4_lowerarm",
                    LowerArmFileName, pos.X, pos.Y, pos.Z));
                idx++;
                continue;
            }
            outLines.Add(raw);
        }
        File.WriteAllText(rootPath, string.Join(Environment.NewLine, outLines) + Environment.NewLine, Encoding.UTF8);
    }

    // =========================================================================
    // PART A: MODERNIZED UPPER ARM (ULArm & URArm)
    // =========================================================================
    private static (string Source, int TotalElements, int ElbowElements) BuildUpperArmTdcad(bool isLeft)
    {
        double s = isLeft ? 1.0 : -1.0;
        // Gentle lateral offset from shoulder upper_arm_mount (±4.24) to LowerArm elbow centerline (±4.31)
        double elbowX = isLeft ? 0.0913 : -0.0537;
        double elbowY = -UpperArmElbowDropY; // -3.065 m

        string layerArmor = isLeft ? "atlas_ularm_armor" : "atlas_urarm_armor";
        string layerMech  = isLeft ? "atlas_ularm_mech"  : "atlas_urarm_mech";
        string layerElbow = isLeft ? "atlas_ularm_elbow" : "atlas_urarm_elbow";

        var doc = new TdcadDocument { Unit = "meters" };
        void AddMat(string name, Color4 col, float rough, float metal, float emissive = 0f, string? tex = null)
        {
            var m = new MaterialDef { Name = name, Color = col, Roughness = rough, Metallic = metal, Emissive = emissive, TexturePath = tex };
            doc.Materials[name] = m;
            doc.Lines.Add(new DocumentLine { Element = m });
        }

        AddMat("aa_arm",    new Color4(0.98f, 0.97f, 0.95f, 1f), 0.44f, 0.55f, 0f, "textures/atlas_arm_armor.png");
        AddMat("aa_khaki",  new Color4(0.98f, 0.97f, 0.95f, 1f), 0.44f, 0.54f, 0f, "textures/atlas_armor_khaki.png");
        AddMat("aa_umber",  new Color4(0.96f, 0.95f, 0.93f, 1f), 0.50f, 0.50f, 0f, "textures/atlas_armor_umber.png");
        AddMat("aa_slate",  new Color4(0.96f, 0.97f, 0.99f, 1f), 0.40f, 0.68f, 0f, "textures/atlas_armor_slate.png");
        AddMat("aa_gear",   new Color4(0.96f, 0.96f, 0.98f, 1f), 0.34f, 0.84f, 0f, "textures/atlas_mech_gear_steel.png");
        AddMat("aa_louver", new Color4(0.96f, 0.96f, 0.98f, 1f), 0.42f, 0.72f, 0f, "textures/atlas_shin_louver.png");
        AddMat("aa_steel",  new Color4(0.42f, 0.44f, 0.48f, 1f), 0.28f, 0.88f);
        AddMat("aa_iron",   new Color4(0.18f, 0.19f, 0.21f, 1f), 0.46f, 0.80f);
        AddMat("aa_chrome", new Color4(0.86f, 0.88f, 0.92f, 1f), 0.12f, 0.96f);
        AddMat("aa_bronze", new Color4(0.66f, 0.48f, 0.27f, 1f), 0.28f, 0.88f);
        AddMat("aa_hose",   new Color4(0.14f, 0.14f, 0.16f, 1f), 0.72f, 0.35f);

        foreach (string l in new[] { layerArmor, layerMech, layerElbow })
        {
            doc.Layers[l] = new LayerDef { Name = l };
            doc.Lines.Add(new DocumentLine { Element = doc.Layers[l] });
        }

        int totalEls = 0, elbowEls = 0;
        void AddRoot(GeometryElement el, string layer = "")
        {
            el.Layer = string.IsNullOrEmpty(layer) ? layerArmor : layer;
            doc.Lines.Add(new DocumentLine { Element = el });
            totalEls++;
        }

        // 1. ARTICULATED ELBOW ACTUATOR ROTOR DRUM (#atlas_elbow_rotor)
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "atlas_elbow_rotor" } });
        void AddElbow(GeometryElement el)
        {
            el.Layer = layerElbow;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "atlas_elbow_rotor" });
            elbowEls++;
        }

        AddElbow(new CylElement { Material = "aa_gear",   Position = Vec3.Zero, Radius = 0.56, Length = 1.62, Segments = 24, RotationDeg = new Vec3(0, 0, 90) });
        AddElbow(new CylElement { Material = "aa_iron",   Position = Vec3.Zero, Radius = 0.46, Length = 1.72, Segments = 24, RotationDeg = new Vec3(0, 0, 90) });
        AddElbow(new CylElement { Material = "aa_bronze", Position = Vec3.Zero, Radius = 0.34, Length = 1.82, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });
        AddElbow(new CylElement { Material = "aa_steel",  Position = Vec3.Zero, Radius = 0.20, Length = 1.92, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
        AddElbow(new CylElement { Material = "aa_chrome", Position = Vec3.Zero, Radius = 0.09, Length = 1.98, Segments = 6,  RotationDeg = new Vec3(0, 0, 90) });

        // 12 Forged Perimeter Spline Lugs on outer & inner elbow rotor rings!
        for (int k = 0; k < 12; k++)
        {
            double deg = k * 30.0;
            double rad = deg * System.Math.PI / 180.0;
            foreach (int rSide in new[] { -1, 1 })
            {
                AddElbow(new BoxElement
                {
                    Material = (k % 2 == 0) ? "aa_steel" : "aa_bronze",
                    Position = new Vec3(rSide * 0.72, System.Math.Sin(rad) * 0.57, System.Math.Cos(rad) * 0.57),
                    Size = new Vec3(0.18, 0.075, 0.095),
                    RotationDeg = new Vec3(deg, 0, 0)
                });
            }
        }
        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        AddRoot(new RefElement { Target = "#atlas_elbow_rotor", Position = new Vec3(elbowX, elbowY, 0.0) }, layerElbow);

        // 2. UPPER SHOULDER SWIVEL YOKE & 12-BOLT BICEP YAW-ROTATION BEARING (Y = 0 .. -0.68)
        AddRoot(new CylElement { Material = "aa_steel",  Position = new Vec3(0,  0.00, 0), Radius = 0.34, Length = 1.18, Segments = 18, RotationDeg = new Vec3(90, 0, 0) }, layerMech);
        AddRoot(new CylElement { Material = "aa_bronze", Position = new Vec3(0,  0.00, 0), Radius = 0.24, Length = 1.28, Segments = 16, RotationDeg = new Vec3(90, 0, 0) }, layerMech);
        AddRoot(new BoxElement { Material = "aa_iron",   Position = new Vec3(0, -0.22, 0), Size = new Vec3(1.12, 0.54, 1.04) }, layerMech);
        AddRoot(new BoxElement { Material = "aa_slate",  Position = new Vec3(0, -0.22, 0), Size = new Vec3(1.22, 0.22, 0.86) }, layerMech);
        AddRoot(new CylElement { Material = "aa_gear",   Position = new Vec3(0, -0.58, 0), Radius = 0.68, Length = 0.24, Segments = 24 }, layerMech);
        AddRoot(new CylElement { Material = "aa_bronze", Position = new Vec3(0, -0.72, 0), Radius = 0.62, Length = 0.12, Segments = 24 }, layerMech);
        for (int b = 0; b < 12; b++)
        {
            double rad = b * 30.0 * System.Math.PI / 180.0;
            AddRoot(new CylElement
            {
                Material = "aa_chrome",
                Position = new Vec3(System.Math.Cos(rad) * 0.63, -0.58, System.Math.Sin(rad) * 0.63),
                Radius = 0.032,
                Length = 0.28,
                Segments = 6
            }, layerMech);
        }

        // 3. FORGED HUMERUS ENDOSKELETON CORE & LAYERED CONCEPT-ART BICEP ARMOR (Y = -0.78 .. -2.65)
        double midX = elbowX * 0.5;
        AddRoot(new BoxElement { Material = "aa_iron",  Position = new Vec3(midX, -1.78, 0.00), Size = new Vec3(1.14, 2.08, 1.18) }, layerMech);
        AddRoot(new BoxElement { Material = "aa_steel", Position = new Vec3(midX, -1.78, 0.00), Size = new Vec3(1.24, 0.22, 1.28) }, layerMech);

        // Outer weathered desert-khaki beveled bicep armor shield (+s*X)
        AddRoot(new BoxElement
        {
            Material = "aa_arm",
            Position = new Vec3(midX + s * 0.72, -1.58, 0.00),
            Size = new Vec3(0.32, 1.66, 1.46),
            RotationDeg = new Vec3(0, 0, -s * 5)
        }, layerArmor);
        // Proud outer chamfered bronze-umber deltoid ridge & recessed 4-slat bicep cooling vent!
        AddRoot(new BoxElement
        {
            Material = "aa_umber",
            Position = new Vec3(midX + s * 0.88, -1.36, 0.00),
            Size = new Vec3(0.16, 1.02, 1.04),
            RotationDeg = new Vec3(0, 0, -s * 5)
        }, layerArmor);
        AddRoot(new BoxElement
        {
            Material = "aa_louver",
            Position = new Vec3(midX + s * 0.96, -1.36, 0.00),
            Size = new Vec3(0.06, 0.74, 0.76),
            RotationDeg = new Vec3(0, 0, -s * 5)
        }, layerMech);

        // Inner sloped mud-scuffed bronze-umber bicep guard (-s*X)
        AddRoot(new BoxElement
        {
            Material = "aa_umber",
            Position = new Vec3(midX - s * 0.68, -1.62, 0.00),
            Size = new Vec3(0.26, 1.54, 1.28),
            RotationDeg = new Vec3(0, 0, s * 6)
        }, layerArmor);

        // Front & Rear Chamfered Blue-Slate Bicep Plates + Twin Heavy Exposed Hydraulic Myomer Pistons!
        foreach (int zSide in new[] { -1, 1 })
        {
            AddRoot(new BoxElement
            {
                Material = (zSide > 0) ? "aa_arm" : "aa_umber",
                Position = new Vec3(midX, -1.42, zSide * 0.72),
                Size = new Vec3(1.28, 1.26, 0.24),
                RotationDeg = new Vec3(-zSide * 8, 0, 0)
            }, layerArmor);
            AddRoot(new BoxElement
            {
                Material = "aa_slate",
                Position = new Vec3(midX, -1.42, zSide * 0.85),
                Size = new Vec3(0.66, 1.04, 0.09),
                RotationDeg = new Vec3(-zSide * 8, 0, 0)
            }, layerArmor);

            // Exposed Bicep (front) & Tricep (rear) Heavy Hydraulic Pistons driving down to elbow yoke!
            AddHydraulicPiston(
                el => AddRoot(el, layerMech),
                new Vec3(midX + s * 0.42, -0.82, zSide * 0.64),
                new Vec3(elbowX + s * 0.56, elbowY + 0.36, zSide * 0.46),
                barrelRadius: 0.088, rodRadius: 0.052, barrelFraction: 0.55);
        }

        // Double-Cheek Forged Elbow Clevis Arms clamping down onto #atlas_elbow_rotor
        foreach (int cSide in new[] { -1, 1 })
        {
            AddRoot(new BoxElement
            {
                Material = "aa_slate",
                Position = new Vec3(elbowX + cSide * 0.64, elbowY + 0.52, -0.02),
                Size = new Vec3(0.24, 1.06, 0.86)
            }, layerElbow);
        }
        // Rear Armored Elbow Guard Brow (-Z)
        AddRoot(new BoxElement
        {
            Material = "aa_umber",
            Position = new Vec3(elbowX, elbowY + 0.36, -0.68),
            Size = new Vec3(1.42, 0.88, 0.28),
            RotationDeg = new Vec3(18, 0, 0)
        }, layerArmor);

        // Rigging Anchor Points
        AddRoot(new PtElement { Name = "upper_arm_shoulder_pivot", Position = Vec3.Zero }, layerMech);
        AddRoot(new PtElement { Name = "elbow_pitch_pivot",        Position = new Vec3(elbowX, elbowY, 0.0) }, layerElbow);

        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine($"# AS7-D ATLAS ASSAULT BATTLEMECH — MODERNIZED {(isLeft ? "UPPER LEFT ARM (ULArm)" : "UPPER RIGHT ARM (URArm)")}");
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "# Origin (0,0,0) = Shoulder Arm Mount | Elbow Pivot = ({0:0.####}, {1:0.####}, 0)", elbowX, elbowY));
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var line in doc.Lines)
        {
            if (line.Element is null) continue;
            string indent = line.SubmodelScope is not null ? "  " : "";
            sb.AppendLine(TdcadSerializer.SerializeElement(line.Element, indent: indent));
        }
        return (sb.ToString(), totalEls, elbowEls);
    }

    // =========================================================================
    // PART B: MODERNIZED LOWER ARM GAUNTLET + SHOWSTOPPER MEDIUM LASER POD
    // =========================================================================
    private static (string Source, int TotalElements, int LaserElements) BuildLowerArmTdcad()
    {
        const string layerArmor = "atlas_lowerarm_armor";
        const string layerMech  = "atlas_lowerarm_mech";
        const string layerLaser = "atlas_lowerarm_laser";

        var doc = new TdcadDocument { Unit = "meters" };
        void AddMat(string name, Color4 col, float rough, float metal, float emissive = 0f, string? tex = null)
        {
            var m = new MaterialDef { Name = name, Color = col, Roughness = rough, Metallic = metal, Emissive = emissive, TexturePath = tex };
            doc.Materials[name] = m;
            doc.Lines.Add(new DocumentLine { Element = m });
        }

        AddMat("al_arm",     new Color4(0.98f, 0.97f, 0.95f, 1f), 0.44f, 0.55f, 0f, "textures/atlas_arm_armor.png");
        AddMat("al_khaki",   new Color4(0.98f, 0.97f, 0.95f, 1f), 0.44f, 0.54f, 0f, "textures/atlas_armor_khaki.png");
        AddMat("al_umber",   new Color4(0.96f, 0.95f, 0.93f, 1f), 0.50f, 0.50f, 0f, "textures/atlas_armor_umber.png");
        AddMat("al_slate",   new Color4(0.96f, 0.97f, 0.99f, 1f), 0.40f, 0.68f, 0f, "textures/atlas_armor_slate.png");
        AddMat("al_gear",    new Color4(0.96f, 0.96f, 0.98f, 1f), 0.34f, 0.84f, 0f, "textures/atlas_mech_gear_steel.png");
        AddMat("al_louver",  new Color4(0.96f, 0.96f, 0.98f, 1f), 0.42f, 0.72f, 0f, "textures/atlas_shin_louver.png");
        AddMat("al_laser",   new Color4(0.96f, 0.97f, 0.99f, 1f), 0.36f, 0.76f, 0f, "textures/atlas_laser_housing.png");

        AddMat("al_steel",       new Color4(0.42f, 0.44f, 0.48f, 1f), 0.28f, 0.88f);
        AddMat("al_iron",        new Color4(0.17f, 0.18f, 0.20f, 1f), 0.48f, 0.80f);
        AddMat("al_bore",        new Color4(0.06f, 0.07f, 0.08f, 1f), 0.88f, 0.20f);
        AddMat("al_chrome",      new Color4(0.86f, 0.88f, 0.92f, 1f), 0.12f, 0.96f);
        AddMat("al_copper",      new Color4(0.76f, 0.44f, 0.22f, 1f), 0.26f, 0.90f);
        AddMat("al_bronze",      new Color4(0.66f, 0.48f, 0.27f, 1f), 0.28f, 0.88f);
        AddMat("al_hose",        new Color4(0.14f, 0.14f, 0.16f, 1f), 0.72f, 0.35f);
        // Iconic BattleTech Medium Laser Glowing Emerald-Jade Focusing Crystal & Charge Core!
        AddMat("al_laser_glow",  new Color4(0.16f, 0.98f, 0.46f, 1f), 0.10f, 0.12f, 2.40f);
        AddMat("al_laser_core",  new Color4(0.76f, 1.00f, 0.86f, 1f), 0.08f, 0.05f, 3.20f);
        AddMat("al_amber_led",   new Color4(1.00f, 0.64f, 0.14f, 1f), 0.14f, 0.10f, 1.60f);

        foreach (string l in new[] { layerArmor, layerMech, layerLaser })
        {
            doc.Layers[l] = new LayerDef { Name = l };
            doc.Lines.Add(new DocumentLine { Element = doc.Layers[l] });
        }

        int totalEls = 0, laserEls = 0;
        void AddRoot(GeometryElement el, string layer = layerArmor)
        {
            el.Layer = layer;
            doc.Lines.Add(new DocumentLine { Element = el });
            totalEls++;
        }

        // =====================================================================
        // 1. SHOWSTOPPER DORSAL ARM-MOUNTED MEDIUM LASER (#atlas_arm_medium_laser)
        //    Origin (0, 0, 0) = Laser pod base center on forearm dorsal rail!
        //    Draws the eye immediately with copper heatsink fins, caged glowing
        //    emerald capacitor cells, 4 copper magnetic focusing coils, twin chrome
        //    rails & a blazing recessed emerald BattleTech laser crystal lens!
        // =====================================================================
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "atlas_arm_medium_laser" } });
        void AddLaser(GeometryElement el)
        {
            el.Layer = layerLaser;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "atlas_arm_medium_laser" });
            laserEls++;
        }

        // 1a. Heavy Armored Mounting Pedestal & Recoil Saddle
        AddLaser(new BoxElement { Material = "al_iron",  Position = new Vec3(0, 0.08, -0.05), Size = new Vec3(1.06, 0.18, 1.88) });
        AddLaser(new BoxElement { Material = "al_slate", Position = new Vec3(0, 0.18, -0.05), Size = new Vec3(0.96, 0.10, 1.74) });

        // 1b. Sculpted Faceted Laser Capacitor Breech & Cooling Shroud (`atlas_laser_housing.png`)
        AddLaser(new BoxElement { Material = "al_laser", Position = new Vec3(0, 0.54, -0.18), Size = new Vec3(0.94, 0.66, 1.54) });
        // Sloped top armored dorsal cowl hood + optical targeting sight rail + flush chamfered rear cap!
        AddLaser(new BoxElement { Material = "al_khaki", Position = new Vec3(0, 0.89, -0.28), Size = new Vec3(0.76, 0.14, 1.16), RotationDeg = new Vec3(-10, 0, 0) });
        AddLaser(new BoxElement { Material = "al_slate", Position = new Vec3(0, 0.96,  0.14), Size = new Vec3(0.32, 0.14, 0.52) });
        AddLaser(new CylElement { Material = "al_amber_led", Position = new Vec3(0, 0.96, 0.42), Radius = 0.055, Length = 0.05, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
        // Flush sloped rear armored capacitor cap (-Z, cleanly meeting top hood chamfer!)
        AddLaser(new BoxElement { Material = "al_umber", Position = new Vec3(0, 0.48, -0.96), Size = new Vec3(0.84, 0.56, 0.28), RotationDeg = new Vec3(-22, 0, 0) });

        // Caged Glowing Emerald Capacitor Charge-Core Cells & 5 Copper Heatsink Fins on BOTH Sides!
        foreach (int side in new[] { -1, 1 })
        {
            // Angled armored side cheek fairing
            AddLaser(new BoxElement
            {
                Material = "al_slate",
                Position = new Vec3(side * 0.52, 0.54, -0.16),
                Size = new Vec3(0.14, 0.56, 1.38),
                RotationDeg = new Vec3(0, 0, -side * 10)
            });
            // Glowing emerald plasma/capacitor charge-tube window nestled along upper flank!
            AddLaser(new CylElement
            {
                Material = "al_laser_glow",
                Position = new Vec3(side * 0.56, 0.68, -0.18),
                Radius = 0.075,
                Length = 0.88,
                Segments = 14,
                RotationDeg = new Vec3(90, 0, 0)
            });
            // 4 Protective Forged Copper/Steel Cage Rings wrapping the glowing charge cell!
            for (int c = 0; c < 4; c++)
            {
                double cz = -0.52 + c * 0.22;
                AddLaser(new CylElement
                {
                    Material = "al_copper",
                    Position = new Vec3(side * 0.56, 0.68, cz),
                    Radius = 0.095,
                    Length = 0.055,
                    Segments = 14,
                    RotationDeg = new Vec3(90, 0, 0)
                });
            }
            // 5 Exposed Machined Copper Thermal Dissipation Heatsink Fins on lower rear flank!
            for (int f = 0; f < 5; f++)
            {
                double fz = -0.76 + f * 0.18;
                AddLaser(new BoxElement
                {
                    Material = "al_copper",
                    Position = new Vec3(side * 0.59, 0.38, fz),
                    Size = new Vec3(0.14, 0.22, 0.05),
                    RotationDeg = new Vec3(0, side * 14, 0)
                });
            }
            // Twin Gleaming Chrome Laser Focusing Alignment Guide Rails flanking the barrel!
            AddLaser(new CylElement
            {
                Material = "al_chrome",
                Position = new Vec3(side * 0.34, 0.54, 1.30),
                Radius = 0.042,
                Length = 1.48,
                Segments = 12,
                RotationDeg = new Vec3(90, 0, 0)
            });
            AddLaser(new BoxElement
            {
                Material = "al_steel",
                Position = new Vec3(side * 0.34, 0.54, 0.62),
                Size = new Vec3(0.12, 0.14, 0.18)
            });
        }

        // 1c. Multi-Stage Focusing Barrel, 4 Copper Magnetic Focusing Coils & Blazing Emerald Emitter Crown!
        // Heavy forged octagonal breech collar + stepped copper focusing ring
        AddLaser(new CylElement { Material = "al_gear",   Position = new Vec3(0, 0.54, 0.72), Radius = 0.36, Length = 0.32, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
        AddLaser(new CylElement { Material = "al_copper", Position = new Vec3(0, 0.54, 0.92), Radius = 0.31, Length = 0.12, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
        // Main perforated gunmetal emitter barrel tube + inner polished titanium beam guide
        AddLaser(new CylElement { Material = "al_iron",   Position = new Vec3(0, 0.54, 1.54), Radius = 0.23, Length = 1.18, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
        AddLaser(new CylElement { Material = "al_steel",  Position = new Vec3(0, 0.54, 1.48), Radius = 0.26, Length = 0.84, Segments = 8,  RotationDeg = new Vec3(90, 0, 0) });
        // 4 Raised Copper-Bronze Magnetic Focusing Coil Rings spaced cleanly along the barrel!
        foreach (double ringZ in new[] { 1.16, 1.38, 1.60, 1.82 })
        {
            AddLaser(new CylElement { Material = "al_copper", Position = new Vec3(0, 0.54, ringZ), Radius = 0.295, Length = 0.065, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
        }
        // Flared Crowned Focusing Emitter Shroud + 4 Armored Muzzle Petals (strict Z separation -> zero z-fighting!)
        AddLaser(new CylElement { Material = "al_gear",  Position = new Vec3(0, 0.54, 2.08), Radius = 0.29, Length = 0.26, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
        AddLaser(new CylElement { Material = "al_bore",  Position = new Vec3(0, 0.54, 2.15), Radius = 0.22, Length = 0.12, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
        for (int p = 0; p < 4; p++)
        {
            double ang = (45.0 + p * 90.0) * System.Math.PI / 180.0;
            AddLaser(new BoxElement
            {
                Material = "al_slate",
                Position = new Vec3(System.Math.Cos(ang) * 0.27, 0.54 + System.Math.Sin(ang) * 0.27, 2.16),
                Size = new Vec3(0.11, 0.08, 0.34),
                RotationDeg = new Vec3(0, 0, 45.0 + p * 90.0)
            });
        }
        // Blazing Recessed Emerald-Jade Medium Laser Focusing Crystal Lens + Hot White-Green Core!
        AddLaser(new CylElement { Material = "al_laser_glow", Position = new Vec3(0, 0.54, 2.23), Radius = 0.185, Length = 0.04, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
        AddLaser(new CylElement { Material = "al_laser_core", Position = new Vec3(0, 0.54, 2.26), Radius = 0.095, Length = 0.03, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });

        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        // Instantiate Medium Laser Pod atop forearm dorsal rail (Y = -0.10, Z = +1.35 -> muzzle at Z = +3.60!)
        AddRoot(new RefElement { Target = "#atlas_arm_medium_laser", Position = new Vec3(0.0, -0.10, 1.35) }, layerLaser);

        // =====================================================================
        // 2. FORGED FOREARM ENDOSKELETON, ELBOW YOKE & HEAVY WRIST CUFF
        // =====================================================================
        // Core internal dark forged-steel forearm box frame (Z = +0.18 .. +3.18, Y = -2.02 .. -0.12)
        AddRoot(new BoxElement { Material = "al_iron",  Position = new Vec3(0, -1.08, 1.66), Size = new Vec3(1.88, 1.72, 2.94) }, layerMech);
        AddRoot(new BoxElement { Material = "al_steel", Position = new Vec3(0, -1.05, 0.22), Size = new Vec3(1.94, 1.24, 0.72) }, layerMech);

        // Rear Sculpted Armored Elbow Ram / Spur Guard (-Z cap behind elbow pivot Z = +0.22!)
        AddRoot(new BoxElement { Material = "al_umber", Position = new Vec3(0, -1.08, -0.22), Size = new Vec3(1.56, 1.32, 0.42), RotationDeg = new Vec3(14, 0, 0) }, layerArmor);
        AddRoot(new BoxElement { Material = "al_slate", Position = new Vec3(0, -1.12, -0.44), Size = new Vec3(1.06, 0.86, 0.24), RotationDeg = new Vec3(20, 0, 0) }, layerArmor);
        AddRoot(new BoxElement { Material = "al_steel", Position = new Vec3(0, -1.14, -0.56), Size = new Vec3(0.46, 0.56, 0.12), RotationDeg = new Vec3(20, 0, 0) }, layerMech);

        // Heavy Machined Circular Wrist-Rotation Bearing Cuff at Z = +3.18 (mates cleanly into LHand / RHand!)
        AddRoot(new CylElement { Material = "al_gear",   Position = new Vec3(0, -1.18, 3.16), Radius = 0.84, Length = 0.28, Segments = 24, RotationDeg = new Vec3(90, 0, 0) }, layerMech);
        AddRoot(new CylElement { Material = "al_bronze", Position = new Vec3(0, -1.18, 3.28), Radius = 0.68, Length = 0.14, Segments = 24, RotationDeg = new Vec3(90, 0, 0) }, layerMech);
        AddRoot(new CylElement { Material = "al_steel",  Position = new Vec3(0, -1.18, 3.36), Radius = 0.44, Length = 0.18, Segments = 18, RotationDeg = new Vec3(90, 0, 0) }, layerMech);
        for (int b = 0; b < 12; b++)
        {
            double rad = b * 30.0 * System.Math.PI / 180.0;
            AddRoot(new CylElement
            {
                Material = "al_chrome",
                Position = new Vec3(System.Math.Cos(rad) * 0.74, -1.18 + System.Math.Sin(rad) * 0.74, 3.28),
                Radius = 0.034,
                Length = 0.12,
                Segments = 6,
                RotationDeg = new Vec3(90, 0, 0)
            }, layerMech);
        }

        // =====================================================================
        // 3. LAYERED CONCEPT-ART FOREARM GAUNTLET ARMOR, 5-SLAT LOUVERS & PISTONS
        // =====================================================================
        // Dorsal weathered desert-khaki upper forearm deck plate (Y = -0.18)
        AddRoot(new BoxElement { Material = "al_arm",   Position = new Vec3(0, -0.18, 1.66), Size = new Vec3(2.12, 0.26, 2.98) }, layerArmor);
        AddRoot(new BoxElement { Material = "al_slate", Position = new Vec3(0, -0.14, 3.14), Size = new Vec3(2.04, 0.28, 0.24), RotationDeg = new Vec3(14, 0, 0) }, layerArmor);

        // Twin Sweeping Sloped Lateral Forearm Armor Shields (Left & Right X = ±1.06!)
        foreach (int side in new[] { -1, 1 })
        {
            // Upper weathered desert-khaki flank shield (`atlas_arm_armor.png`)
            AddRoot(new BoxElement
            {
                Material = "al_arm",
                Position = new Vec3(side * 1.04, -0.78, 1.72),
                Size = new Vec3(0.28, 1.12, 2.86),
                RotationDeg = new Vec3(0, 0, side * 6)
            }, layerArmor);
            // Lower sloped mud-scuffed bronze-umber forearm bevel shield
            AddRoot(new BoxElement
            {
                Material = "al_umber",
                Position = new Vec3(side * 0.96, -1.62, 1.72),
                Size = new Vec3(0.26, 0.84, 2.74),
                RotationDeg = new Vec3(0, 0, -side * 16)
            }, layerArmor);
            // Raised diagonal structural steel bumper rib & forward wrist cuff guard!
            AddRoot(new BoxElement
            {
                Material = "al_slate",
                Position = new Vec3(side * 1.14, -0.82, 2.98),
                Size = new Vec3(0.18, 1.24, 0.36),
                RotationDeg = new Vec3(0, 0, side * 6)
            }, layerArmor);

            // Recessed 5-Slat Forearm Heat-Exchanger Louver Bay (`atlas_shin_louver.png` + 5 physical slats!)
            AddRoot(new BoxElement
            {
                Material = "al_louver",
                Position = new Vec3(side * 1.18, -0.82, 1.56),
                Size = new Vec3(0.08, 0.72, 1.46),
                RotationDeg = new Vec3(0, 0, side * 6)
            }, layerMech);
            AddRoot(new BoxElement { Material = "al_slate", Position = new Vec3(side * 1.20, -0.44, 1.56), Size = new Vec3(0.10, 0.08, 1.54), RotationDeg = new Vec3(0, 0, side * 6) }, layerArmor);
            AddRoot(new BoxElement { Material = "al_slate", Position = new Vec3(side * 1.20, -1.20, 1.56), Size = new Vec3(0.10, 0.08, 1.54), RotationDeg = new Vec3(0, 0, side * 6) }, layerArmor);
            for (int v = 0; v < 5; v++)
            {
                double vz = 0.98 + v * 0.28;
                AddRoot(new BoxElement
                {
                    Material = (v % 2 == 0) ? "al_steel" : "al_gear",
                    Position = new Vec3(side * 1.23, -0.82, vz),
                    Size = new Vec3(0.08, 0.64, 0.09),
                    RotationDeg = new Vec3(0, side * 26, side * 6)
                }, layerMech);
            }

            // Twin Braided High-Voltage Laser Power Cables routing from forearm core -> rear of Medium Laser pod!
            AddSegmentedHose(
                el => AddRoot(el, layerLaser),
                [
                    new Vec3(side * 0.64, -0.24, 0.32),
                    new Vec3(side * 0.72,  0.14, 0.24),
                    new Vec3(side * 0.62,  0.34, 0.42),
                    new Vec3(side * 0.44,  0.38, 0.56)
                ],
                radius: 0.048);

            // Twin Exposed Ventral Wrist-Flexor Hydraulic Pistons under the gauntlet!
            AddHydraulicPiston(
                el => AddRoot(el, layerMech),
                new Vec3(side * 0.48, -2.02, 0.44),
                new Vec3(side * 0.44, -1.94, 2.98),
                barrelRadius: 0.085, rodRadius: 0.048, barrelFraction: 0.56, matPrefix: "al_");
        }

        // Sloped Ventral Armored Belly Keel Plate
        AddRoot(new BoxElement { Material = "al_umber", Position = new Vec3(0, -1.98, 1.66), Size = new Vec3(1.48, 0.22, 2.58) }, layerArmor);
        AddRoot(new BoxElement { Material = "al_slate", Position = new Vec3(0, -2.10, 1.66), Size = new Vec3(0.68, 0.10, 2.24) }, layerArmor);

        // Rigging & Weapon Muzzle Anchor Points
        AddRoot(new PtElement { Name = "elbow_socket_pivot", Position = new Vec3(0.0, -1.05, 0.22) }, layerMech);
        AddRoot(new PtElement { Name = "wrist_pivot",        Position = new Vec3(0.0, -1.18, 3.28) }, layerMech);
        AddRoot(new PtElement { Name = "medium_laser_muzzle",Position = new Vec3(0.0,  0.44, 3.60) }, layerLaser);

        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# AS7-D ATLAS ASSAULT BATTLEMECH — MODERNIZED LOWER ARM GAUNTLET & MEDIUM LASER");
        sb.AppendLine("# Elbow Socket = (0, -1.05, +0.22) | Wrist Pivot = (0, -1.18, +3.28)");
        sb.AppendLine("# Showstopper Dorsal Medium Laser (#atlas_arm_medium_laser) w/ Emerald Lens!");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var line in doc.Lines)
        {
            if (line.Element is null) continue;
            string indent = line.SubmodelScope is not null ? "  " : "";
            sb.AppendLine(TdcadSerializer.SerializeElement(line.Element, indent: indent));
        }
        return (sb.ToString(), totalEls, laserEls);
    }

    private static void AddHydraulicPiston(
        Action<GeometryElement> emit,
        Vec3 start,
        Vec3 end,
        double barrelRadius,
        double rodRadius,
        double barrelFraction = 0.55,
        string matPrefix = "aa_")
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

        emit(new CylElement { Material = matPrefix + "gear",   Position = barrelMid, Radius = barrelRadius,        Length = barrelLen, Segments = 14, RotationDeg = rot });
        emit(new CylElement { Material = matPrefix + "bronze", Position = collarPos, Radius = barrelRadius * 1.18, Length = 0.09,      Segments = 14, RotationDeg = rot });
        emit(new CylElement { Material = matPrefix + "chrome", Position = rodMid,    Radius = rodRadius,           Length = rodLen,    Segments = 12, RotationDeg = rot });
        emit(new CylElement { Material = matPrefix + "bronze", Position = start,     Radius = barrelRadius * 1.08, Length = barrelRadius * 2.0, Segments = 10, RotationDeg = new Vec3(0, 0, 90) });
        emit(new CylElement { Material = matPrefix + "bronze", Position = end,       Radius = barrelRadius * 0.94, Length = barrelRadius * 1.8, Segments = 10, RotationDeg = new Vec3(0, 0, 90) });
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
                Material = "al_hose",
                Position = (a + b) * 0.5,
                Radius = radius,
                Length = len + radius * 0.8,
                Segments = 10,
                RotationDeg = rot
            });
            if (i > 0)
                emit(new CylElement { Material = "al_steel", Position = a, Radius = radius * 1.32, Length = radius * 1.4, Segments = 10, RotationDeg = rot });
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
