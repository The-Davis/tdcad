using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record AtlasLowerLegBuildReport(
    string LowerLegPath,
    string TexturesDirectory,
    int NewTextureFilesGenerated,
    int TotalElements,
    int KneeRotorElements);

/// <summary>
/// Builds the high-resolution, concept-art metallic modernized lower leg assembly
/// (<c>AtlasMW4-LowerLeg_Modernized.tdcad</c>) for the 100-ton <b>AS7-D Atlas Assault BattleMech</b>.
/// <para>
/// Authored cleanly upright (Y-up = shin vertical, +Z = forward front greave &amp; kneecap, origin <c>(0,0,0)</c>
/// locked dead-center on the ankle pitch pivot so both legs drop straight onto <c>AtlasMW4-Foot_Modernized.tdcad</c>
/// while mating seamlessly up into <c>AtlasMW4-ULLeg.tdcad</c> / <c>AtlasMW4-URLeg.tdcad</c>):
/// <list type="bullet">
///   <item><b>Multi-tiered weathered shin greave</b> grading from mud-scuffed bronze-umber at the ankle to chipped desert-khaki steel toward the knee, with heavy cheek rails, bolted cross-ribs &amp; curved ankle dust-apron</item>
///   <item><b>Massive sloped armored kneecap battle-shield</b> with dark slate perimeter frame and raised X-braced steel reinforcement ribs</item>
///   <item><b>Iconic circular side knee actuator drums</b> featuring articulated <c>#atlas_knee_rotor</c> hubs (12 radial teeth, bronze bearing races, chrome lug bolts, machined faceplates)</item>
///   <item><b>Recessed side-shin cooling louver bays</b> (5 physical 3D angled slats + textured louver backing) flanked by external side-aft hydraulic stabilizer dampers</item>
///   <item><b>Heavy industrial rear calf assembly</b> with twin rear Achilles hydraulic pistons, 7 forged heat-sink radiator fins, and braided hydraulic flex-hoses</item>
/// </list>
/// </para>
/// </summary>
public static class AtlasLowerLegBuilder
{
    public const string LowerLegFileName = "AtlasMW4-LowerLeg_Modernized.tdcad";

    // Exact upright standing alignment constants relative to ankle pitch pivot (0, 0, 0) in wide BattleMech stance:
    //   Left Leg root mount in AtlasMW4.tdcad:  POS  2.5311 -12.5925 -2.3935 (ROT 0 0 0)
    //   Right Leg root mount in AtlasMW4.tdcad: POS -2.5439 -12.5925 -2.3935 (ROT 0 0 0)
    public static readonly Vec3 LeftLegMountInAtlas  = AtlasUpperLegBuilder.LeftLowerLegWideMountInAtlas;
    public static readonly Vec3 RightLegMountInAtlas = AtlasUpperLegBuilder.RightLowerLegWideMountInAtlas;
    public static readonly Vec3 KneePivotLocal       = new(0.0, 3.35, 0.02);

    public static AtlasLowerLegBuildReport BuildStandaloneLowerLeg(string atlasModelDir, bool updateRootAtlas = true)
    {
        Directory.CreateDirectory(atlasModelDir);
        string texDir = Path.Combine(atlasModelDir, "textures");
        int newTex = IndustrialTextureGenerator.GenerateAtlasLowerLegTextures(texDir);

        string outPath = Path.Combine(atlasModelDir, LowerLegFileName);
        var (src, totalEls, kneeEls) = BuildLowerLegTdcad();
        File.WriteAllText(outPath, src, Encoding.UTF8);

        if (updateRootAtlas)
            UpdateRootAtlasRefs(Path.Combine(atlasModelDir, "AtlasMW4.tdcad"));

        return new AtlasLowerLegBuildReport(outPath, texDir, newTex, totalEls, kneeEls);
    }

    private static void UpdateRootAtlasRefs(string rootPath)
    {
        if (!File.Exists(rootPath)) return;
        var lines = File.ReadAllLines(rootPath);
        var outLines = new List<string>(lines.Length);
        int legIdx = 0;
        foreach (string raw in lines)
        {
            if (raw.Contains("REF AtlasMW4-LowerLeg.tdcad ", StringComparison.OrdinalIgnoreCase) ||
                raw.Contains($"REF {LowerLegFileName} ", StringComparison.OrdinalIgnoreCase))
            {
                Vec3 pos = (legIdx == 0) ? LeftLegMountInAtlas : RightLegMountInAtlas;
                outLines.Add(string.Format(
                    System.Globalization.CultureInfo.InvariantCulture,
                    "REF {0} POS {1:0.####} {2:0.####} {3:0.####} LAYER atlasmw4_lowerleg",
                    LowerLegFileName, pos.X, pos.Y, pos.Z));
                legIdx++;
                continue;
            }
            outLines.Add(raw);
        }
        File.WriteAllText(rootPath, string.Join(Environment.NewLine, outLines) + Environment.NewLine, Encoding.UTF8);
    }

    private static (string Source, int TotalElements, int KneeRotorElements) BuildLowerLegTdcad()
    {
        const string layerArmor  = "atlas_lowerleg_armor";
        const string layerKnee   = "atlas_lowerleg_knee";
        const string layerMech   = "atlas_lowerleg_mech";
        const string layerLouver = "atlas_lowerleg_louvers";

        var doc = new TdcadDocument { Unit = "meters" };
        void AddMat(string name, Color4 col, float rough, float metal, float emissive = 0f, string? tex = null)
        {
            var m = new MaterialDef { Name = name, Color = col, Roughness = rough, Metallic = metal, Emissive = emissive, TexturePath = tex };
            doc.Materials[name] = m;
            doc.Lines.Add(new DocumentLine { Element = m });
        }

        // Cohesive Concept-Art Metallic AS7-D Atlas PBR Palette (matches AtlasMW4-Foot_Modernized!)
        AddMat("al_khaki",   new Color4(0.98f, 0.97f, 0.95f, 1f), 0.44f, 0.54f, 0f, "textures/atlas_armor_khaki.png");
        AddMat("al_umber",   new Color4(0.96f, 0.95f, 0.93f, 1f), 0.50f, 0.50f, 0f, "textures/atlas_armor_umber.png");
        AddMat("al_slate",   new Color4(0.96f, 0.97f, 0.99f, 1f), 0.40f, 0.68f, 0f, "textures/atlas_armor_slate.png");
        AddMat("al_gear",    new Color4(0.96f, 0.96f, 0.98f, 1f), 0.36f, 0.82f, 0f, "textures/atlas_mech_gear_steel.png");
        AddMat("al_shin",    new Color4(0.98f, 0.97f, 0.95f, 1f), 0.46f, 0.54f, 0f, "textures/atlas_shin_greave.png");
        AddMat("al_louver",  new Color4(0.96f, 0.96f, 0.98f, 1f), 0.42f, 0.72f, 0f, "textures/atlas_shin_louver.png");
        AddMat("al_knee",    new Color4(0.96f, 0.97f, 0.99f, 1f), 0.34f, 0.84f, 0f, "textures/atlas_knee_actuator.png");

        // Machined Metals, Hydraulic Chrome, Bronze Bushings & Dark Internal Myomer Iron
        AddMat("al_steel",   new Color4(0.42f, 0.44f, 0.47f, 1f), 0.30f, 0.88f);
        AddMat("al_iron",    new Color4(0.20f, 0.21f, 0.23f, 1f), 0.46f, 0.80f);
        AddMat("al_chrome",  new Color4(0.84f, 0.87f, 0.90f, 1f), 0.12f, 0.96f);
        AddMat("al_bronze",  new Color4(0.64f, 0.46f, 0.26f, 1f), 0.28f, 0.88f);
        AddMat("al_hose",    new Color4(0.14f, 0.14f, 0.15f, 1f), 0.72f, 0.35f);

        foreach (string l in new[] { layerArmor, layerKnee, layerMech, layerLouver })
        {
            doc.Layers[l] = new LayerDef { Name = l };
            doc.Lines.Add(new DocumentLine { Element = doc.Layers[l] });
        }

        int totalEls = 0, kneeEls = 0;
        void AddRoot(GeometryElement el, string layer = layerArmor)
        {
            el.Layer = layer;
            doc.Lines.Add(new DocumentLine { Element = el });
            totalEls++;
        }

        // =====================================================================
        // 1. ARTICULATED SUBMODEL: CIRCULAR KNEE ACTUATOR ROTOR HUB (#atlas_knee_rotor)
        //    Straight from the concept art's huge recessed circular side knee drum!
        //    Axis along local X; rotates cleanly around local X when knee flexes!
        // =====================================================================
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "atlas_knee_rotor" } });
        void AddKnee(GeometryElement el)
        {
            el.Layer = layerKnee;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "atlas_knee_rotor" });
            kneeEls++;
        }

        // Outer machined gunmetal drum + recessed bronze bearing ring + central titanium cap
        AddKnee(new CylElement { Material = "al_gear",   Position = Vec3.Zero, Radius = 0.50, Length = 0.20, Segments = 24, RotationDeg = new Vec3(0, 0, 90) });
        AddKnee(new CylElement { Material = "al_iron",   Position = Vec3.Zero, Radius = 0.40, Length = 0.23, Segments = 24, RotationDeg = new Vec3(0, 0, 90) });
        AddKnee(new CylElement { Material = "al_bronze", Position = Vec3.Zero, Radius = 0.28, Length = 0.26, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });
        AddKnee(new CylElement { Material = "al_steel",  Position = Vec3.Zero, Radius = 0.16, Length = 0.30, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
        AddKnee(new CylElement { Material = "al_chrome", Position = Vec3.Zero, Radius = 0.08, Length = 0.33, Segments = 6,  RotationDeg = new Vec3(0, 0, 90) });

        // Textured circular actuator faceplate disc on BOTH outer faces (`atlas_knee_actuator.png`)
        EmitTexturedDiscX(AddKnee, "al_knee", x:  0.125, radius: 0.47, segs: 24, facePosX: true);
        EmitTexturedDiscX(AddKnee, "al_knee", x: -0.125, radius: 0.47, segs: 24, facePosX: false);

        // 12 Forged Perimeter Spline Lugs & 6 Chrome Retaining Bolts around the knee rotor!
        for (int k = 0; k < 12; k++)
        {
            double deg = k * 30.0;
            double rad = deg * System.Math.PI / 180.0;
            AddKnee(new BoxElement
            {
                Material = (k % 2 == 0) ? "al_steel" : "al_gear",
                Position = new Vec3(0, System.Math.Sin(rad) * 0.51, System.Math.Cos(rad) * 0.51),
                Size = new Vec3(0.18, 0.075, 0.095),
                RotationDeg = new Vec3(-deg, 0, 0)
            });
            if (k % 2 == 0)
            {
                AddKnee(new CylElement
                {
                    Material = "al_chrome",
                    Position = new Vec3(0, System.Math.Sin(rad) * 0.36, System.Math.Cos(rad) * 0.36),
                    Radius = 0.028, Length = 0.28, Segments = 8, RotationDeg = new Vec3(0, 0, 90)
                });
            }
        }
        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        // Instantiate Port (+X) & Starboard (-X) Circular Knee Actuator Rotors & Armored Outer Bezel Rings!
        double ky = KneePivotLocal.Y;
        double kz = KneePivotLocal.Z;
        foreach (double side in new[] { 1.0, -1.0 })
        {
            double kx = side * 1.18;
            AddRoot(new RefElement { Target = "#atlas_knee_rotor", Position = new Vec3(kx, ky, kz), RotationDeg = Vec3.Zero }, layerKnee);
            // Sculpted octagonal recessed outer knee drum bezel armor collar framing the circular rotor!
            AddRoot(new CylElement { Material = "al_slate", Position = new Vec3(side * 1.04, ky, kz), Radius = 0.64, Length = 0.22, Segments = 16, RotationDeg = new Vec3(0, 0, 90) }, layerKnee);
            AddRoot(new BoxElement { Material = "al_umber", Position = new Vec3(side * 1.12, ky + 0.58, kz), Size = new Vec3(0.32, 0.16, 0.94) }, layerKnee);
        }

        // =====================================================================
        // 2. INTERNAL FORGED MYOMER SKELETON COLUMN & ANKLE CLEVIS YOKE
        //    (Locks onto AtlasMW4-Foot_Modernized central ankle axle at Y = 0 while leaving the
        //     foot's exposed 16-tooth ankle spur gears fiercely visible on both flanks!)
        // =====================================================================
        // Heavy Central Forged Iron Skeletal Shin Core Column (Y = +0.25 .. +3.75 m)
        EmitVerticalLoftedColumn(AddRoot, "al_iron",
            y0: 0.25, y1: 3.65,
            hw0: 0.78, zBack0: -0.68, zFront0: 0.68, cham0: 0.14,
            hw1: 0.88, zBack1: -0.74, zFront1: 0.76, cham1: 0.16, uvScale: 0.45, layer: layerMech);

        // Twin Heavy Forged Ankle Yoke Cheek Struts gripping the foot's central ankle yoke cleanly (X = ±0.76, Y = 0..+0.68)!
        AddRoot(new CylElement { Material = "al_steel", Position = new Vec3(0, 0.0, 0.0), Radius = 0.34, Length = 1.62, Segments = 20, RotationDeg = new Vec3(0, 0, 90) }, layerMech);
        foreach (double side in new[] { 1.0, -1.0 })
        {
            AddRoot(new BoxElement { Material = "al_steel",  Position = new Vec3(side * 0.74, 0.34, 0.0), Size = new Vec3(0.24, 0.72, 0.74) }, layerMech);
            AddRoot(new CylElement { Material = "al_bronze", Position = new Vec3(side * 0.84, 0.46, 0.0), Radius = 0.15, Length = 0.10, Segments = 14, RotationDeg = new Vec3(0, 0, 90) }, layerMech);
            // Swept Armored Ankle Cuff Over-Arch curving neatly OVER the foot's exposed 16-tooth gears (Y = +0.58 .. +0.96)!
            AddRoot(new BoxElement { Material = "al_umber",  Position = new Vec3(side * 1.08, 0.78,  0.06), Size = new Vec3(0.36, 0.26, 1.38), RotationDeg = new Vec3(0, 0, side * 12) }, layerArmor);
            AddRoot(new BoxElement { Material = "al_slate",  Position = new Vec3(side * 1.18, 0.62, -0.58), Size = new Vec3(0.26, 0.44, 0.34), RotationDeg = new Vec3(-20, 0, 0) }, layerArmor);
        }

        // Upper Knee Drum Axle Shaft & Heavy Forged Thigh-Mating Clevis Rising into ULLeg (Y = +3.35 .. +4.12 m)!
        AddRoot(new CylElement { Material = "al_gear",  Position = new Vec3(0, ky, kz), Radius = 0.56, Length = 2.26, Segments = 24, RotationDeg = new Vec3(0, 0, 90) }, layerKnee);
        AddRoot(new BoxElement { Material = "al_iron",  Position = new Vec3(0, ky + 0.42, kz - 0.06), Size = new Vec3(1.74, 0.76, 1.24) }, layerMech);
        foreach (double side in new[] { 1.0, -1.0 })
            AddRoot(new BoxElement { Material = "al_slate", Position = new Vec3(side * 0.76, ky + 0.56, kz - 0.04), Size = new Vec3(0.30, 0.68, 1.08) }, layerMech);

        // =====================================================================
        // 3. HEAVY MULTI-TIERED FRONT SHIN GREAVE ARMOR (CONCEPT-ART SILHOUETTE!)
        //    Mud-scuffed bronze-umber lower ankle apron -> tapered weathered shin shield -> steel cheek rails!
        // =====================================================================
        // Tier A: Sloped Lower Front Ankle Dust-Apron Visor (arches cleanly above foot's instep pistons!)
        EmitVerticalLoftedColumn(AddRoot, "al_umber",
            y0: 0.42, y1: 1.02,
            hw0: 1.04, zBack0: 0.46, zFront0: 1.28, cham0: 0.14,
            hw1: 1.14, zBack1: 0.56, zFront1: 1.18, cham1: 0.16, uvScale: 0.50, layer: layerArmor);
        // Heavy riveted slate-steel lower ankle bumper lip & twin bronze tow/lift shackles
        AddRoot(new BoxElement { Material = "al_slate", Position = new Vec3(0, 0.48, 1.24), Size = new Vec3(1.88, 0.18, 0.16), RotationDeg = new Vec3(-14, 0, 0) }, layerArmor);
        foreach (double side in new[] { 1.0, -1.0 })
        {
            AddRoot(new BoxElement { Material = "al_bronze", Position = new Vec3(side * 0.64, 0.66, 1.29), Size = new Vec3(0.14, 0.18, 0.14) }, layerMech);
            AddRoot(new CylElement { Material = "al_chrome", Position = new Vec3(side * 0.64, 0.66, 1.35), Radius = 0.036, Length = 0.22, Segments = 10, RotationDeg = new Vec3(0, 0, 90) }, layerMech);
        }

        // Tier B: Main Sculpted Vertical Front Shin Greave Armor (`atlas_shin_greave.png`: umber->khaki weathering!)
        EmitVerticalLoftedColumn(AddRoot, "al_shin",
            y0: 0.96, y1: 3.16,
            hw0: 1.16, zBack0: 0.42, zFront0: 1.22, cham0: 0.18,
            hw1: 1.08, zBack1: 0.54, zFront1: 1.38, cham1: 0.18, uvScale: 0.46, layer: layerArmor);

        // Twin Heavy Raised Vertical Armored Shin Cheek Flanges framing a recessed central gunmetal channel!
        foreach (double side in new[] { 1.0, -1.0 })
        {
            AddRoot(new BoxElement
            {
                Material = "al_khaki",
                Position = new Vec3(side * 0.64, 2.04, 1.35),
                Size = new Vec3(0.46, 2.06, 0.18),
                RotationDeg = new Vec3(-4.5, side * -10, 0)
            }, layerArmor);
            // Vertical chrome bolt strip along outer shin cheek rail
            for (int b = 0; b < 5; b++)
            {
                AddRoot(new CylElement
                {
                    Material = "al_chrome",
                    Position = new Vec3(side * 0.72, 1.20 + b * 0.42, 1.38 + b * 0.03),
                    Radius = 0.032, Length = 0.09, Segments = 8, RotationDeg = new Vec3(90, 0, 0)
                }, layerMech);
            }
        }
        // Central Recessed Dark-Iron Shin Channel + 4 Heavy Horizontal Bolted Armor Rib Straps!
        AddRoot(new BoxElement { Material = "al_iron", Position = new Vec3(0, 2.04, 1.32), Size = new Vec3(0.68, 2.06, 0.12), RotationDeg = new Vec3(-4.5, 0, 0) }, layerMech);
        for (int r = 0; r < 4; r++)
        {
            double ry = 1.28 + r * 0.48;
            double rz = 1.34 + r * 0.035;
            AddRoot(new BoxElement { Material = (r < 2) ? "al_umber" : "al_khaki", Position = new Vec3(0, ry, rz), Size = new Vec3(0.76, 0.16, 0.16), RotationDeg = new Vec3(-4.5, 0, 0) }, layerArmor);
            AddRoot(new BoxElement { Material = "al_steel", Position = new Vec3(0, ry + 0.12, rz), Size = new Vec3(0.56, 0.045, 0.12), RotationDeg = new Vec3(-4.5, 0, 0) }, layerMech);
        }

        // =====================================================================
        // 4. MASSIVE SLOPED ARMORED KNEECAP BATTLE-SHIELD (CONCEPT-ART ICON!)
        //    Forward-jutting beveled khaki/slate shield with bold raised diagonal X-brace ribs!
        // =====================================================================
        // Sculpted Thick Chamfered Kneecap Backing Block (Y = +3.02 .. +4.26 m, canted cleanly forward!)
        EmitVerticalLoftedColumn(AddRoot, "al_slate",
            y0: 2.98, y1: 3.68,
            hw0: 0.94, zBack0: 0.72, zFront0: 1.56, cham0: 0.16,
            hw1: 1.02, zBack1: 0.80, zFront1: 1.66, cham1: 0.16, uvScale: 0.54, layer: layerKnee);
        EmitVerticalLoftedColumn(AddRoot, "al_khaki",
            y0: 3.68, y1: 4.28,
            hw0: 1.02, zBack0: 0.80, zFront0: 1.66, cham0: 0.16,
            hw1: 0.78, zBack1: 0.86, zFront1: 1.44, cham1: 0.14, uvScale: 0.54, layer: layerKnee);

        // Recessed Dark-Slate Kneecap Face Plate + Raised Perimeter Armor Frame + Bold Diagonal X-Brace Ribs
        // Seated dead-flush onto the upper sloped kneecap armor carapace (tilted -14 deg matching top-back slope!)
        double kFaceY = 3.64;
        double kFaceZ = 1.62;
        AddRoot(new BoxElement { Material = "al_iron",  Position = new Vec3(0, kFaceY, kFaceZ), Size = new Vec3(1.50, 0.94, 0.08), RotationDeg = new Vec3(-14, 0, 0) }, layerKnee);
        AddRoot(new BoxElement { Material = "al_khaki", Position = new Vec3(0, kFaceY + 0.43, kFaceZ - 0.10), Size = new Vec3(1.66, 0.16, 0.16), RotationDeg = new Vec3(-14, 0, 0) }, layerKnee);
        AddRoot(new BoxElement { Material = "al_khaki", Position = new Vec3(0, kFaceY - 0.43, kFaceZ + 0.10), Size = new Vec3(1.66, 0.16, 0.16), RotationDeg = new Vec3(-14, 0, 0) }, layerKnee);
        foreach (double side in new[] { 1.0, -1.0 })
            AddRoot(new BoxElement { Material = "al_khaki", Position = new Vec3(side * 0.77, kFaceY, kFaceZ), Size = new Vec3(0.16, 0.96, 0.16), RotationDeg = new Vec3(-14, 0, 0) }, layerKnee);
        foreach (double diag in new[] { 34.0, -34.0 })
        {
            AddRoot(new BoxElement
            {
                Material = "al_slate",
                Position = new Vec3(0, kFaceY, kFaceZ + 0.045),
                Size = new Vec3(1.36, 0.13, 0.08),
                RotationDeg = new Vec3(-14, 0, diag)
            }, layerKnee);
        }
        // Central armored boss rivet cap on kneecap X-intersection
        AddRoot(new CylElement { Material = "al_bronze", Position = new Vec3(0, kFaceY, kFaceZ + 0.08), Radius = 0.14, Length = 0.06, Segments = 14, RotationDeg = new Vec3(76, 0, 0) }, layerKnee);
        AddRoot(new CylElement { Material = "al_steel",  Position = new Vec3(0, kFaceY, kFaceZ + 0.10), Radius = 0.08, Length = 0.05, Segments = 6,  RotationDeg = new Vec3(76, 0, 0) }, layerKnee);

        // =====================================================================
        // 5. RECESSED SIDE-SHIN COOLING LOUVER BAYS & SIDE HYDRAULIC STABILIZERS
        //    (Straight from the right-leg side view in the Atlas concept art!)
        // =====================================================================
        foreach (double side in new[] { 1.0, -1.0 })
        {
            double sx = side * 1.10;
            // Thick Weathered Umber/Khaki Outer Side-Shin Armor Box framing the louver recess!
            AddRoot(new BoxElement { Material = "al_umber", Position = new Vec3(sx, 1.88,  0.42), Size = new Vec3(0.32, 2.08, 0.36) }, layerArmor);
            AddRoot(new BoxElement { Material = "al_umber", Position = new Vec3(sx, 1.88, -0.52), Size = new Vec3(0.32, 2.08, 0.34) }, layerArmor);
            AddRoot(new BoxElement { Material = "al_khaki", Position = new Vec3(sx, 2.86, -0.05), Size = new Vec3(0.34, 0.24, 1.24) }, layerArmor);
            AddRoot(new BoxElement { Material = "al_khaki", Position = new Vec3(sx, 0.88, -0.05), Size = new Vec3(0.34, 0.24, 1.24) }, layerArmor);

            // Textured Recessed Side Louver Backing Panel (`atlas_shin_louver.png`)
            double lx = side * 1.12;
            AddRoot(new QuadElement
            {
                Material = "al_louver",
                P1 = new Vec3(lx, 1.00, side > 0 ?  0.26 : -0.36),
                P2 = new Vec3(lx, 1.00, side > 0 ? -0.36 :  0.26),
                P3 = new Vec3(lx, 2.74, side > 0 ? -0.36 :  0.26),
                P4 = new Vec3(lx, 2.74, side > 0 ?  0.26 : -0.36),
                HasExplicitUv = true, Uv1 = new(0, 0), Uv2 = new(1, 0), Uv3 = new(1, 1), Uv4 = new(0, 1)
            }, layerLouver);

            // 5 Physical 3D Angled Forged-Steel Cooling Louver Slats inside each side bay!
            for (int v = 0; v < 5; v++)
            {
                double vy = 1.18 + v * 0.34;
                AddRoot(new BoxElement
                {
                    Material = "al_slate",
                    Position = new Vec3(side * 1.18, vy, -0.05),
                    Size = new Vec3(0.16, 0.08, 0.60),
                    RotationDeg = new Vec3(0, 0, side * -32)
                }, layerLouver);
            }

            // External Side-Aft Hydraulic Shin Damper Piston (Rear Knee Drum -> Lower Ankle Cuff!)
            double hx = side * 1.16;
            AddRoot(new BoxElement { Material = "al_steel",  Position = new Vec3(hx, 2.74, -0.74), Size = new Vec3(0.22, 0.24, 0.26) }, layerMech);
            AddRoot(new BoxElement { Material = "al_steel",  Position = new Vec3(hx, 0.92, -0.78), Size = new Vec3(0.22, 0.24, 0.26) }, layerMech);
            AddRoot(new CylElement { Material = "al_iron",   Position = new Vec3(hx, 2.22, -0.75), Radius = 0.115, Length = 0.96, Segments = 14 }, layerMech);
            AddRoot(new CylElement { Material = "al_bronze", Position = new Vec3(hx, 1.72, -0.76), Radius = 0.130, Length = 0.07, Segments = 14 }, layerMech);
            AddRoot(new CylElement { Material = "al_chrome", Position = new Vec3(hx, 1.34, -0.77), Radius = 0.068, Length = 0.84, Segments = 14 }, layerMech);
        }

        // =====================================================================
        // 6. HEAVY INDUSTRIAL REAR CALF ARMOR, ACHILLES HYDRAULICS & HEAT-SINK FINS
        //    (Z = -0.60 .. -1.24 m — muscular armored rear calf + cooling spine!)
        // =====================================================================
        // Sculpted Beveled Rear Calf Armored Cowling (Weathered Umber Lower + Slate Upper Hood)
        EmitVerticalLoftedColumn(AddRoot, "al_umber",
            y0: 0.68, y1: 2.38,
            hw0: 0.94, zBack0: -1.14, zFront0: -0.58, cham0: 0.14,
            hw1: 1.04, zBack1: -1.24, zFront1: -0.64, cham1: 0.16, uvScale: 0.48, layer: layerArmor);
        EmitVerticalLoftedColumn(AddRoot, "al_slate",
            y0: 2.38, y1: 3.12,
            hw0: 1.04, zBack0: -1.24, zFront0: -0.64, cham0: 0.16,
            hw1: 0.86, zBack1: -0.98, zFront1: -0.60, cham1: 0.14, uvScale: 0.52, layer: layerArmor);

        // Twin Huge Rear Calf Hydraulic Tendon Actuators + Armored Braided Flex-Hoses!
        foreach (double side in new[] { 1.0, -1.0 })
        {
            double rx = side * 0.56;
            // Upper rear hydraulic barrel emerging from rear knee recess into calf housing
            AddRoot(new CylElement { Material = "al_iron",   Position = new Vec3(rx, 2.86, -1.08), Radius = 0.145, Length = 0.82, Segments = 14, RotationDeg = new Vec3(14, 0, 0) }, layerMech);
            AddRoot(new CylElement { Material = "al_bronze", Position = new Vec3(rx, 2.44, -1.18), Radius = 0.162, Length = 0.08, Segments = 14, RotationDeg = new Vec3(14, 0, 0) }, layerMech);
            AddRoot(new CylElement { Material = "al_chrome", Position = new Vec3(rx, 2.02, -1.24), Radius = 0.084, Length = 0.86, Segments = 14 }, layerMech);
            AddRoot(new BoxElement { Material = "al_steel",  Position = new Vec3(rx, 1.54, -1.20), Size = new Vec3(0.28, 0.24, 0.28) }, layerMech);
            // Curved braided hydraulic power conduit tucking cleanly into the rear knee housing
            AddRoot(new CylElement { Material = "al_hose", Position = new Vec3(side * 0.80, 3.24, -0.86), Radius = 0.056, Length = 0.56, Segments = 10, RotationDeg = new Vec3(24, 0, 0) }, layerMech);
        }

        // Vertical Bank of 7 Forged-Steel Heat-Sink Radiator Fins along Center Rear Calf Spine!
        AddRoot(new BoxElement { Material = "al_iron", Position = new Vec3(0, 1.62, -1.22), Size = new Vec3(0.68, 1.54, 0.14) }, layerMech);
        for (int f = 0; f < 7; f++)
        {
            AddRoot(new BoxElement
            {
                Material = (f % 2 == 0) ? "al_steel" : "al_gear",
                Position = new Vec3(0, 0.98 + f * 0.21, -1.30),
                Size = new Vec3(0.58, 0.065, 0.14),
                RotationDeg = new Vec3(18, 0, 0)
            }, layerMech);
        }

        // =====================================================================
        // 7. RIGGING ANCHOR POINTS FOR BATTLEMECH WALK-CYCLE ANIMATION!
        // =====================================================================
        AddRoot(new PtElement { Name = "ankle_pivot",   Position = Vec3.Zero }, layerMech);
        AddRoot(new PtElement { Name = "knee_pivot",    Position = KneePivotLocal }, layerKnee);
        AddRoot(new PtElement { Name = "kneecap_front", Position = new Vec3(0, kFaceY, kFaceZ + 0.12) }, layerKnee);
        AddRoot(new PtElement { Name = "shin_center",   Position = new Vec3(0, 2.0, 0.0) }, layerArmor);

        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# AS7-D ATLAS ASSAULT BATTLEMECH — MODERNIZED LOWER LEG, SHIN GREAVE & KNEE");
        sb.AppendLine("# Origin (0,0,0) = Ankle Pitch Pivot | Knee Pivot = (0, +3.35, +0.02)");
        sb.AppendLine("# Concept-Art Weathered Metallic Khaki / Bronze-Umber / Slate-Steel PBR Suite");
        sb.AppendLine("# Rigging: Rotate #atlas_knee_rotor around X during knee flexion!");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var line in doc.Lines)
        {
            if (line.Element is null) continue;
            string indent = line.SubmodelScope is not null ? "  " : "";
            sb.AppendLine(TdcadSerializer.SerializeElement(line.Element, indent: indent));
        }
        return (sb.ToString(), totalEls, kneeEls);
    }

    private static (double X, double Z)[] BuildHorizOctaRing(double hw, double zBack, double zFront, double ch)
    {
        double c = System.Math.Min(ch, System.Math.Min(hw * 0.45, (zFront - zBack) * 0.35));
        return
        [
            (-hw + c, zBack),
            ( hw - c, zBack),
            ( hw,     zBack + c),
            ( hw,     zFront - c),
            ( hw - c, zFront),
            (-hw + c, zFront),
            (-hw,     zFront - c),
            (-hw,     zBack + c)
        ];
    }

    private static void EmitVerticalLoftedColumn(
        Action<GeometryElement, string> add, string mat,
        double y0, double y1,
        double hw0, double zBack0, double zFront0, double cham0,
        double hw1, double zBack1, double zFront1, double cham1,
        double uvScale, string layer)
    {
        var r0 = BuildHorizOctaRing(hw0, zBack0, zFront0, cham0);
        var r1 = BuildHorizOctaRing(hw1, zBack1, zFront1, cham1);
        double vSpan = System.Math.Abs(y1 - y0) * uvScale;
        double uAcc = 0.0;

        for (int i = 0; i < r0.Length; i++)
        {
            int j = (i + 1) % r0.Length;
            Vec3 p00 = new(r0[i].X, y0, r0[i].Z);
            Vec3 p10 = new(r0[j].X, y0, r0[j].Z);
            Vec3 p11 = new(r1[j].X, y1, r1[j].Z);
            Vec3 p01 = new(r1[i].X, y1, r1[i].Z);
            double edgeLen = System.Math.Sqrt(
                (r0[j].X - r0[i].X) * (r0[j].X - r0[i].X) +
                (r0[j].Z - r0[i].Z) * (r0[j].Z - r0[i].Z));
            double uNext = uAcc + edgeLen * uvScale;
            add(new QuadElement
            {
                Material = mat,
                P1 = p00, P2 = p10, P3 = p11, P4 = p01,
                HasExplicitUv = true,
                Uv1 = new(uAcc, 0), Uv2 = new(uNext, 0), Uv3 = new(uNext, vSpan), Uv4 = new(uAcc, vSpan)
            }, layer);
            uAcc = uNext;
        }

        // Top & bottom sealed caps
        Vec3 cBot = new(0, y0, (zBack0 + zFront0) * 0.5);
        Vec3 cTop = new(0, y1, (zBack1 + zFront1) * 0.5);
        for (int i = 0; i < r0.Length; i++)
        {
            int j = (i + 1) % r0.Length;
            add(new TriElement
            {
                Material = mat,
                P1 = cBot, P2 = new Vec3(r0[j].X, y0, r0[j].Z), P3 = new Vec3(r0[i].X, y0, r0[i].Z),
                HasExplicitUv = true, Uv1 = new(0.5, 0.5), Uv2 = new(0.8, 0.2), Uv3 = new(0.2, 0.2)
            }, layer);
            add(new TriElement
            {
                Material = mat,
                P1 = cTop, P2 = new Vec3(r1[i].X, y1, r1[i].Z), P3 = new Vec3(r1[j].X, y1, r1[j].Z),
                HasExplicitUv = true, Uv1 = new(0.5, 0.5), Uv2 = new(0.2, 0.8), Uv3 = new(0.8, 0.8)
            }, layer);
        }
    }

    private static void EmitTexturedDiscX(Action<GeometryElement> add, string mat, double x, double radius, int segs, bool facePosX)
    {
        Vec3 center = new(x, 0, 0);
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * (2.0 * System.Math.PI / segs);
            double a1 = (i + 1) * (2.0 * System.Math.PI / segs);
            Vec3 p0 = new(x, System.Math.Sin(a0) * radius, System.Math.Cos(a0) * radius);
            Vec3 p1 = new(x, System.Math.Sin(a1) * radius, System.Math.Cos(a1) * radius);
            Vec2 u0 = new(0.5 + 0.49 * System.Math.Cos(a0), 0.5 + 0.49 * System.Math.Sin(a0));
            Vec2 u1 = new(0.5 + 0.49 * System.Math.Cos(a1), 0.5 + 0.49 * System.Math.Sin(a1));
            add(new TriElement
            {
                Material = mat,
                P1 = center,
                P2 = facePosX ? p1 : p0,
                P3 = facePosX ? p0 : p1,
                HasExplicitUv = true,
                Uv1 = new(0.5, 0.5),
                Uv2 = facePosX ? u1 : u0,
                Uv3 = facePosX ? u0 : u1
            });
        }
    }
}
