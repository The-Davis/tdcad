using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record AtlasFootBuildReport(
    string FootPath,
    string TexturesDirectory,
    int TextureFilesGenerated,
    int TotalElements,
    int AnkleGearElements,
    int PinionGearElements,
    int ToeCount);

/// <summary>
/// Builds the high-resolution, battle-worn metallic modernized foot assembly
/// (<c>AtlasMW4-Foot_Modernized.tdcad</c>) for the 100-ton <b>AS7-D Atlas Assault BattleMech</b>.
/// <para>
/// Modeled directly after the Atlas concept art while preserving exact local alignment
/// (<c>Cx = 1.125 m</c>, ground sole <c>Y = -1.500 m</c>, ankle pitch pivot <c>(1.125, +0.12, -1.22)</c>)
/// so both feet mate seamlessly beneath <c>AtlasMW4-LowerLeg.tdcad</c> in <c>AtlasMW4.tdcad</c>:
/// <list type="bullet">
///   <item><b>3 distinct heavy armored forward toes</b> (longer proud central toe + 2 splayed beveled outer toes separated by mechanical hydraulic clefts &amp; serrated iron traction soles)</item>
///   <item><b>Distinct articulated rear heel stabilizer spur</b> braced by twin heavy Achilles hydraulic damper struts</item>
///   <item><b>Exposed multi-tooth ankle actuator gear train</b> (<c>#atlas_ankle_gear</c> 16-tooth spur gears + <c>#atlas_ankle_pinion</c> 10-tooth meshing drive pinions on both flanks)</item>
///   <item><b>Sloped riveted desert-khaki &amp; bronze-umber metallic armor</b> with slate-steel trim, forward instep hydraulic pitch rams, lift shackles, and braided hydraulic lines</item>
/// </list>
/// </para>
/// </summary>
public static class AtlasFootBuilder
{
    public const string FootFileName = "AtlasMW4-Foot_Modernized.tdcad";

    // Exact AtlasMW4-Foot local alignment constants (preserving seamless drop-in mating in AtlasMW4.tdcad!)
    public const double Cx = 1.125;
    public const double GroundY = -1.500;
    public const double AnkleY  =  0.120;
    public const double AnkleZ  = -1.220;

    public static readonly Vec3 AnklePivotLocal = new(Cx, AnkleY, AnkleZ);

    public static AtlasFootBuildReport BuildStandaloneFoot(string atlasModelDir, bool updateRootAtlas = true)
    {
        Directory.CreateDirectory(atlasModelDir);
        string texDir = Path.Combine(atlasModelDir, "textures");
        int texCount = IndustrialTextureGenerator.GenerateAtlasFootTextures(texDir);

        string outPath = Path.Combine(atlasModelDir, FootFileName);
        var (src, totalEls, gearEls, pinionEls) = BuildFootTdcad();
        File.WriteAllText(outPath, src, Encoding.UTF8);

        if (updateRootAtlas)
            UpdateRootAtlasRef(Path.Combine(atlasModelDir, "AtlasMW4.tdcad"));

        return new AtlasFootBuildReport(
            outPath,
            texDir,
            texCount,
            totalEls,
            gearEls,
            pinionEls,
            ToeCount: 3);
    }

    private static void UpdateRootAtlasRef(string rootPath)
    {
        if (!File.Exists(rootPath)) return;
        string txt = File.ReadAllText(rootPath);
        txt = txt.Replace("REF AtlasMW4-Foot.tdcad ", $"REF {FootFileName} ", StringComparison.OrdinalIgnoreCase);
        File.WriteAllText(rootPath, txt, Encoding.UTF8);
    }

    private static (string Source, int TotalElements, int GearElements, int PinionElements) BuildFootTdcad()
    {
        const string layerArmor = "atlas_foot_armor";
        const string layerMech  = "atlas_foot_mech";
        const string layerGears = "atlas_foot_gears";
        const string layerSole  = "atlas_foot_sole";

        var doc = new TdcadDocument { Unit = "meters" };
        void AddMat(string name, Color4 col, float rough, float metal, float emissive = 0f, string? tex = null)
        {
            var m = new MaterialDef { Name = name, Color = col, Roughness = rough, Metallic = metal, Emissive = emissive, TexturePath = tex };
            doc.Materials[name] = m;
            doc.Lines.Add(new DocumentLine { Element = m });
        }

        // Concept-Art Battle-Worn Metallic AS7-D Atlas PBR Palette (Zero LEGO plastic!)
        AddMat("at_khaki",   new Color4(0.98f, 0.97f, 0.95f, 1f), 0.44f, 0.54f, 0f, "textures/atlas_armor_khaki.png");
        AddMat("at_umber",   new Color4(0.96f, 0.95f, 0.93f, 1f), 0.50f, 0.50f, 0f, "textures/atlas_armor_umber.png");
        AddMat("at_slate",   new Color4(0.96f, 0.97f, 0.99f, 1f), 0.40f, 0.68f, 0f, "textures/atlas_armor_slate.png");
        AddMat("at_gear",    new Color4(0.96f, 0.96f, 0.98f, 1f), 0.36f, 0.82f, 0f, "textures/atlas_mech_gear_steel.png");

        // Machined Forged Metals, Hydraulic Chrome, Bronze Bushings & Dark Sole Iron
        AddMat("at_steel",   new Color4(0.42f, 0.44f, 0.47f, 1f), 0.30f, 0.88f);
        AddMat("at_iron",    new Color4(0.20f, 0.21f, 0.23f, 1f), 0.46f, 0.80f);
        AddMat("at_chrome",  new Color4(0.84f, 0.87f, 0.90f, 1f), 0.12f, 0.96f);
        AddMat("at_bronze",  new Color4(0.64f, 0.46f, 0.26f, 1f), 0.28f, 0.88f);
        AddMat("at_hose",    new Color4(0.14f, 0.14f, 0.15f, 1f), 0.72f, 0.35f);

        foreach (string l in new[] { layerArmor, layerMech, layerGears, layerSole })
        {
            doc.Layers[l] = new LayerDef { Name = l };
            doc.Lines.Add(new DocumentLine { Element = doc.Layers[l] });
        }

        int totalEls = 0, gearEls = 0, pinionEls = 0;
        void AddRoot(GeometryElement el, string layer = layerArmor)
        {
            el.Layer = layer;
            doc.Lines.Add(new DocumentLine { Element = el });
            totalEls++;
        }

        // =====================================================================
        // 1. ARTICULATED SUBMODEL: 16-TOOTH EXPOSED ANKLE ACTUATOR SPUR GEAR (#atlas_ankle_gear)
        //    Axis along local X; rotates cleanly around local X when ankle pitches!
        // =====================================================================
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "atlas_ankle_gear" } });
        void AddGear(GeometryElement el)
        {
            el.Layer = layerGears;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "atlas_ankle_gear" });
            gearEls++;
        }

        // Heavy forged steel gear rim, recessed inner web, bronze bearing race & central spline hub
        AddGear(new CylElement { Material = "at_gear",   Position = Vec3.Zero, Radius = 0.43, Length = 0.22, Segments = 24, RotationDeg = new Vec3(0, 0, 90) });
        AddGear(new CylElement { Material = "at_iron",   Position = Vec3.Zero, Radius = 0.34, Length = 0.24, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });
        AddGear(new CylElement { Material = "at_bronze", Position = Vec3.Zero, Radius = 0.23, Length = 0.27, Segments = 18, RotationDeg = new Vec3(0, 0, 90) });
        AddGear(new CylElement { Material = "at_steel",  Position = Vec3.Zero, Radius = 0.14, Length = 0.31, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
        AddGear(new CylElement { Material = "at_chrome", Position = Vec3.Zero, Radius = 0.08, Length = 0.34, Segments = 6,  RotationDeg = new Vec3(0, 0, 90) });

        // 16 Sculpted Forged Involute-Profile Spur Gear Teeth around the outer rim (OuterR = 0.56 m!)
        const int mainTeeth = 16;
        for (int t = 0; t < mainTeeth; t++)
        {
            double deg = t * (360.0 / mainTeeth);
            double rad = deg * System.Math.PI / 180.0;
            double ty = System.Math.Sin(rad) * 0.475;
            double tz = System.Math.Cos(rad) * 0.475;
            AddGear(new BoxElement
            {
                Material = (t % 2 == 0) ? "at_steel" : "at_gear",
                Position = new Vec3(0, ty, tz),
                Size = new Vec3(0.21, 0.088, 0.145),
                RotationDeg = new Vec3(-deg, 0, 0)
            });
        }

        // 6 Radial Structural Gear Spokes & 6 Chrome Perimeter Retaining Bolts on outer face
        for (int s = 0; s < 6; s++)
        {
            double deg = s * 60.0;
            double rad = deg * System.Math.PI / 180.0;
            AddGear(new BoxElement
            {
                Material = "at_steel",
                Position = new Vec3(0, System.Math.Sin(rad) * 0.27, System.Math.Cos(rad) * 0.27),
                Size = new Vec3(0.255, 0.055, 0.16),
                RotationDeg = new Vec3(-deg, 0, 0)
            });
            AddGear(new CylElement
            {
                Material = "at_chrome",
                Position = new Vec3(0, System.Math.Sin(rad) * 0.36, System.Math.Cos(rad) * 0.36),
                Radius = 0.024, Length = 0.265, Segments = 8, RotationDeg = new Vec3(0, 0, 90)
            });
        }
        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        // =====================================================================
        // 2. ARTICULATED SUBMODEL: 10-TOOTH MESHING DRIVE PINION (#atlas_ankle_pinion)
        // =====================================================================
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "atlas_ankle_pinion" } });
        void AddPinion(GeometryElement el)
        {
            el.Layer = layerGears;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "atlas_ankle_pinion" });
            pinionEls++;
        }

        AddPinion(new CylElement { Material = "at_bronze", Position = Vec3.Zero, Radius = 0.19, Length = 0.21, Segments = 18, RotationDeg = new Vec3(0, 0, 90) });
        AddPinion(new CylElement { Material = "at_steel",  Position = Vec3.Zero, Radius = 0.10, Length = 0.26, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
        const int pinTeeth = 10;
        for (int t = 0; t < pinTeeth; t++)
        {
            double deg = t * (360.0 / pinTeeth);
            double rad = deg * System.Math.PI / 180.0;
            AddPinion(new BoxElement
            {
                Material = "at_steel",
                Position = new Vec3(0, System.Math.Sin(rad) * 0.225, System.Math.Cos(rad) * 0.225),
                Size = new Vec3(0.195, 0.064, 0.095),
                RotationDeg = new Vec3(-deg, 0, 0)
            });
        }
        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        // Instantiate Port (+X) & Starboard (-X) Exposed Meshing Ankle Gear Trains!
        foreach (double side in new[] { 1.0, -1.0 })
        {
            double gx = Cx + side * 1.04;
            AddRoot(new RefElement { Target = "#atlas_ankle_gear",   Position = new Vec3(gx, AnkleY, AnkleZ), RotationDeg = Vec3.Zero }, layerGears);
            AddRoot(new RefElement { Target = "#atlas_ankle_pinion", Position = new Vec3(gx, AnkleY - 0.50, AnkleZ - 0.52), RotationDeg = new Vec3(18, 0, 0) }, layerGears);
            // Cylindrical dark-iron hydraulic torque drive motor behind the pinion
            AddRoot(new CylElement { Material = "at_iron",   Position = new Vec3(Cx + side * 0.72, AnkleY - 0.50, AnkleZ - 0.52), Radius = 0.22, Length = 0.44, Segments = 16, RotationDeg = new Vec3(0, 0, 90) }, layerMech);
            AddRoot(new CylElement { Material = "at_bronze", Position = new Vec3(Cx + side * 0.90, AnkleY - 0.50, AnkleZ - 0.52), Radius = 0.16, Length = 0.08, Segments = 14, RotationDeg = new Vec3(0, 0, 90) }, layerMech);
        }

        // =====================================================================
        // 3. THREE DISTINCT HEAVY ARMORED FORWARD TOES (CONCEPT-ART TALON PROFILE!)
        //    Central Hero Toe (X = Cx, reaches Z = +2.24 m) + Left & Right Outer Splayed Toes (X = Cx ± 0.94 m, Z = +1.98 m)
        // =====================================================================
        // Central Main Armored Toe (proud, slightly longer & wider, heavy riveted desert-khaki + umber claw tip!)
        EmitSculptedArmoredToe(AddRoot,
            cx: Cx, zHinge: 0.22, zTip: 2.24,
            halfWidthRoot: 0.42, halfWidthTip: 0.34,
            yTopRoot: -0.44, yTopMid: -0.78, yTopTip: -1.14,
            splayYawDeg: 0.0, isCenter: true, layerArmor, layerMech, layerSole);

        // Port (+X) & Starboard (-X) Distinct Outer Armored Toes (splayed outward ±6.5 deg with crisp mechanical clefts!)
        foreach (double side in new[] { 1.0, -1.0 })
        {
            EmitSculptedArmoredToe(AddRoot,
                cx: Cx + side * 0.92, zHinge: 0.14, zTip: 1.98,
                halfWidthRoot: 0.37, halfWidthTip: 0.29,
                yTopRoot: -0.52, yTopMid: -0.84, yTopTip: -1.16,
                splayYawDeg: side * 6.5, isCenter: false, layerArmor, layerMech, layerSole);
        }

        // Heavy Forged Steel Metatarsal Transverse Axle & Toe-Curl Hydraulic Rods visible inside the inter-toe clefts!
        AddRoot(new CylElement { Material = "at_steel", Position = new Vec3(Cx, -1.04, 0.16), Radius = 0.18, Length = 2.46, Segments = 18, RotationDeg = new Vec3(0, 0, 90) }, layerMech);
        foreach (double cxGap in new[] { Cx - 0.48, Cx + 0.48 })
        {
            // Exposed bronze bearing collars & mini chrome toe-curl actuators inside both deep toe clefts!
            AddRoot(new CylElement { Material = "at_bronze", Position = new Vec3(cxGap, -1.04, 0.16), Radius = 0.215, Length = 0.12, Segments = 16, RotationDeg = new Vec3(0, 0, 90) }, layerMech);
            AddRoot(new CylElement { Material = "at_iron",   Position = new Vec3(cxGap, -0.76, 0.34), Radius = 0.072, Length = 0.54, Segments = 12, RotationDeg = new Vec3(-66, 0, 0) }, layerMech);
            AddRoot(new CylElement { Material = "at_chrome", Position = new Vec3(cxGap, -0.93, 0.68), Radius = 0.044, Length = 0.48, Segments = 12, RotationDeg = new Vec3(-66, 0, 0) }, layerMech);
        }

        // =====================================================================
        // 4. MASSIVE SLOPED ARMORED INSTEP BRIDGE, MID-FOOT CHASSIS & SOLE BLOCK
        //    (Z = -1.96 .. +0.34 m — connects the 3 toes cleanly up into the ankle gear drum!)
        // =====================================================================
        // Heavy Dark-Iron Under-Foot Chassis Core & Ground-Contact Mid-Sole Skid Pad (Y = -1.500 .. -1.24 m)
        EmitLoftedProfile(AddRoot, "at_iron",
            z0: -1.96, z1: 0.26,
            cx0: Cx, hw0: 1.06, yBot0: GroundY, yTop0: -1.20, cham0: 0.08,
            cx1: Cx, hw1: 1.18, yBot1: GroundY, yTop1: -1.16, cham1: 0.08, uvScale: 0.55, layer: layerSole);
        // Serrated Forged Steel Mid-Sole Ground Grip Cleat Bars along bottom
        for (int g = 0; g < 4; g++)
        {
            double gz = -1.72 + g * 0.56;
            AddRoot(new BoxElement { Material = "at_gear", Position = new Vec3(Cx, GroundY + 0.055, gz), Size = new Vec3(2.22, 0.11, 0.22) }, layerSole);
        }

        // Main Sloped Weathered-Umber Lower Foot Armored Carapace (Z = -1.92 .. +0.34 m)
        EmitLoftedProfile(AddRoot, "at_umber",
            z0: -1.92, z1: -0.62,
            cx0: Cx, hw0: 1.16, yBot0: -1.24, yTop0: -0.32, cham0: 0.14,
            cx1: Cx, hw1: 1.28, yBot1: -1.20, yTop1: -0.18, cham1: 0.16, uvScale: 0.44, layer: layerArmor);
        EmitLoftedProfile(AddRoot, "at_khaki",
            z0: -0.62, z1: 0.34,
            cx0: Cx, hw0: 1.28, yBot0: -1.20, yTop0: -0.18, cham0: 0.16,
            cx1: Cx, hw1: 1.32, yBot1: -1.18, yTop1: -0.52, cham1: 0.14, uvScale: 0.44, layer: layerArmor);
        EmitEndCap(AddRoot, "at_slate", z: 0.34, cx: Cx, hw: 1.32, yBot: -1.18, yTop: -0.52, cham: 0.14, faceForward: true, layer: layerArmor);
        EmitEndCap(AddRoot, "at_iron",  z: -1.92, cx: Cx, hw: 1.16, yBot: -1.24, yTop: -0.32, cham: 0.14, faceForward: false, layer: layerMech);

        // Raised Sloped Armored Instep Toe-Bridge Cowling Plate (Desert-Khaki with Slate Bevel Collar!)
        EmitLoftedProfile(AddRoot, "at_khaki",
            z0: -0.82, z1: 0.22,
            cx0: Cx, hw0: 0.88, yBot0: -0.32, yTop0: 0.06, cham0: 0.12,
            cx1: Cx, hw1: 1.14, yBot1: -0.62, yTop1: -0.36, cham1: 0.10, uvScale: 0.52, layer: layerArmor);
        EmitEndCap(AddRoot, "at_slate", z: 0.22, cx: Cx, hw: 1.14, yBot: -0.62, yTop: -0.36, cham: 0.10, faceForward: true, layer: layerArmor);

        // Heavy Riveted Armored Side Cheek Plates, Lifting Shackles & Bolted Ribbing on Port & Starboard Flanks!
        foreach (double side in new[] { 1.0, -1.0 })
        {
            double fx = Cx + side * 1.28;
            // Beveled khaki/slate outer foot side bumper plate
            AddRoot(new BoxElement { Material = "at_khaki",  Position = new Vec3(fx, -0.86, -0.26), Size = new Vec3(0.18, 0.50, 1.16), RotationDeg = new Vec3(0, 0, side * -12) }, layerArmor);
            AddRoot(new BoxElement { Material = "at_slate",  Position = new Vec3(fx + side * 0.06, -0.86, -0.26), Size = new Vec3(0.08, 0.24, 0.84), RotationDeg = new Vec3(0, 0, side * -12) }, layerArmor);
            // Forged heavy steel tie-down / recovery shackle lug on outer foot flank
            AddRoot(new BoxElement { Material = "at_bronze", Position = new Vec3(fx + side * 0.11, -0.86, -0.26), Size = new Vec3(0.10, 0.14, 0.24) }, layerMech);
            AddRoot(new CylElement { Material = "at_chrome", Position = new Vec3(fx + side * 0.14, -0.86, -0.26), Radius = 0.036, Length = 0.28, Segments = 10, RotationDeg = new Vec3(90, 0, 0) }, layerMech);
            // 3 Armored Structural Side Stiffener Ribs along mid-foot
            for (int r = 0; r < 3; r++)
                AddRoot(new BoxElement { Material = "at_umber", Position = new Vec3(Cx + side * 1.24, -0.96, -1.52 + r * 0.42), Size = new Vec3(0.14, 0.44, 0.12) }, layerArmor);

            // Twin Forward Instep Hydraulic Pitch Pistons plunging cleanly from ankle yoke -> forward instep bridge!
            double px = Cx + side * 0.52;
            AddRoot(new BoxElement { Material = "at_steel",  Position = new Vec3(px, -0.44, 0.14), Size = new Vec3(0.24, 0.22, 0.26) }, layerMech);
            AddRoot(new CylElement { Material = "at_bronze", Position = new Vec3(px, -0.42, 0.14), Radius = 0.068, Length = 0.28, Segments = 12, RotationDeg = new Vec3(0, 0, 90) }, layerMech);
            AddRoot(new CylElement { Material = "at_iron",   Position = new Vec3(px,  0.04, -0.46), Radius = 0.112, Length = 0.60, Segments = 14, RotationDeg = new Vec3(-52, 0, 0) }, layerMech);
            AddRoot(new CylElement { Material = "at_bronze", Position = new Vec3(px, -0.14, -0.23), Radius = 0.126, Length = 0.06, Segments = 14, RotationDeg = new Vec3(-52, 0, 0) }, layerMech);
            AddRoot(new CylElement { Material = "at_chrome", Position = new Vec3(px, -0.27, -0.06), Radius = 0.066, Length = 0.56, Segments = 14, RotationDeg = new Vec3(-52, 0, 0) }, layerMech);
        }

        // =====================================================================
        // 5. DISTINCT HEAVY ARTICULATED REAR HEEL STABILIZER SPUR & ACHILLES DAMPERS
        //    (Z = -2.02 .. -3.38 m — iconic rear blocky battle-scarred heel talon from concept art!)
        // =====================================================================
        // Heavy Forged Steel Heel Hinge Axle & Twin Clevis Knuckles bridging mid-foot -> rear heel spur!
        AddRoot(new CylElement { Material = "at_steel", Position = new Vec3(Cx, -0.98, -2.02), Radius = 0.20, Length = 2.02, Segments = 18, RotationDeg = new Vec3(0, 0, 90) }, layerMech);
        foreach (double side in new[] { 1.0, -1.0 })
        {
            AddRoot(new BoxElement { Material = "at_iron",   Position = new Vec3(Cx + side * 0.72, -0.98, -2.02), Size = new Vec3(0.26, 0.44, 0.46) }, layerMech);
            AddRoot(new CylElement { Material = "at_bronze", Position = new Vec3(Cx + side * 0.96, -0.98, -2.02), Radius = 0.23, Length = 0.12, Segments = 16, RotationDeg = new Vec3(0, 0, 90) }, layerMech);
        }

        // Distinct Heavy Serrated Iron Heel Ground-Grip Sole Pad (Y = -1.500 .. -1.24 m, Z = -3.32 .. -2.14 m)
        EmitLoftedProfile(AddRoot, "at_iron",
            z0: -3.30, z1: -2.14,
            cx0: Cx, hw0: 0.74, yBot0: GroundY, yTop0: -1.22, cham0: 0.08,
            cx1: Cx, hw1: 0.94, yBot1: GroundY, yTop1: -1.18, cham1: 0.08, uvScale: 0.55, layer: layerSole);
        for (int g = 0; g < 3; g++)
            AddRoot(new BoxElement { Material = "at_gear", Position = new Vec3(Cx, GroundY + 0.055, -3.14 + g * 0.42), Size = new Vec3(1.56 + g * 0.14, 0.11, 0.18) }, layerSole);

        // Sculpted Sloped Armored Rear Heel Stabilizer Carapace (Weathered Umber Lower + Khaki & Slate Upper Cap!)
        EmitLoftedProfile(AddRoot, "at_umber",
            z0: -3.38, z1: -2.12,
            cx0: Cx, hw0: 0.76, yBot0: -1.28, yTop0: -0.64, cham0: 0.14,
            cx1: Cx, hw1: 1.00, yBot1: -1.20, yTop1: -0.44, cham1: 0.14, uvScale: 0.48, layer: layerArmor);
        EmitEndCap(AddRoot, "at_slate", z: -3.38, cx: Cx, hw: 0.76, yBot: -1.28, yTop: -0.64, cham: 0.14, faceForward: false, layer: layerArmor);
        EmitEndCap(AddRoot, "at_iron",  z: -2.12, cx: Cx, hw: 1.00, yBot: -1.20, yTop: -0.44, cham: 0.14, faceForward: true,  layer: layerMech);

        // Angled Armored Khaki Heel Cap & Rear Counterweight Bumper Plate (matches concept art's canted heel block!)
        AddRoot(new BoxElement { Material = "at_khaki", Position = new Vec3(Cx, -0.56, -2.76), Size = new Vec3(1.62, 0.22, 1.18), RotationDeg = new Vec3(10, 0, 0) }, layerArmor);
        AddRoot(new BoxElement { Material = "at_slate", Position = new Vec3(Cx, -0.86, -3.36), Size = new Vec3(1.36, 0.46, 0.16), RotationDeg = new Vec3(-14, 0, 0) }, layerArmor);
        AddRoot(new BoxElement { Material = "at_steel", Position = new Vec3(Cx, -0.86, -3.44), Size = new Vec3(0.84, 0.16, 0.10), RotationDeg = new Vec3(-14, 0, 0) }, layerMech);

        // Twin Massive Rear Achilles Hydraulic Shock-Absorber Struts (Upper Rear Ankle -> Rear Heel Spur!)
        foreach (double side in new[] { 1.0, -1.0 })
        {
            double ax = Cx + side * 0.48;
            // Heel-top shock clevis anchor
            AddRoot(new BoxElement { Material = "at_steel",  Position = new Vec3(ax, -0.50, -2.84), Size = new Vec3(0.24, 0.22, 0.28) }, layerMech);
            AddRoot(new CylElement { Material = "at_bronze", Position = new Vec3(ax, -0.46, -2.84), Radius = 0.068, Length = 0.28, Segments = 12, RotationDeg = new Vec3(0, 0, 90) }, layerMech);
            // Upper thick hydraulic damper cylinder + bronze seal collar + gleaming chrome shock shaft plunging cleanly into clevis!
            AddRoot(new CylElement { Material = "at_iron",   Position = new Vec3(ax,  0.04, -2.02), Radius = 0.130, Length = 0.64, Segments = 14, RotationDeg = new Vec3(56, 0, 0) }, layerMech);
            AddRoot(new CylElement { Material = "at_bronze", Position = new Vec3(ax, -0.15, -2.30), Radius = 0.145, Length = 0.07, Segments = 14, RotationDeg = new Vec3(56, 0, 0) }, layerMech);
            AddRoot(new CylElement { Material = "at_chrome", Position = new Vec3(ax, -0.30, -2.54), Radius = 0.076, Length = 0.68, Segments = 14, RotationDeg = new Vec3(56, 0, 0) }, layerMech);
        }

        // =====================================================================
        // 6. CENTRAL ARMORED ANKLE ACTUATOR DRUM, PARTIAL-ARC GEAR GUARDS & SHIN YOKE
        //    (Mates cleanly up into AtlasMW4-LowerLeg.tdcad at Y = +0.05..+0.52 m, Z = -1.22 m!)
        // =====================================================================
        // Massive Central Forged Steel Ankle Drum Axle bridging both exposed #atlas_ankle_gear wheels!
        AddRoot(new CylElement { Material = "at_gear",  Position = new Vec3(Cx, AnkleY, AnkleZ), Radius = 0.46, Length = 1.88, Segments = 24, RotationDeg = new Vec3(0, 0, 90) }, layerMech);
        AddRoot(new CylElement { Material = "at_iron",  Position = new Vec3(Cx, AnkleY, AnkleZ), Radius = 0.52, Length = 1.12, Segments = 24, RotationDeg = new Vec3(0, 0, 90) }, layerMech);

        // Heavy Dual-Lug Armored Ankle Pitch Clevis Yoke rising smoothly into the lower shin socket!
        AddRoot(new BoxElement { Material = "at_slate", Position = new Vec3(Cx, AnkleY + 0.22, AnkleZ), Size = new Vec3(1.56, 0.42, 0.96) }, layerMech);
        foreach (double side in new[] { 1.0, -1.0 })
        {
            // Twin forged ankle riser cheek plates + upper pivot pin collars
            AddRoot(new BoxElement { Material = "at_steel",  Position = new Vec3(Cx + side * 0.68, AnkleY + 0.30, AnkleZ), Size = new Vec3(0.24, 0.46, 0.84) }, layerMech);
            AddRoot(new CylElement { Material = "at_bronze", Position = new Vec3(Cx + side * 0.78, AnkleY + 0.36, AnkleZ), Radius = 0.14, Length = 0.12, Segments = 14, RotationDeg = new Vec3(0, 0, 90) }, layerMech);

            // Sculpted Partial-Arc Armored Gear Guard Fender (hugs upper-front quadrant while showcasing the meshing gear teeth!)
            double gx = Cx + side * 1.06;
            AddRoot(new BoxElement { Material = "at_slate", Position = new Vec3(gx, AnkleY + 0.50, AnkleZ + 0.26), Size = new Vec3(0.32, 0.12, 0.58), RotationDeg = new Vec3(24, 0, 0) }, layerArmor);
            AddRoot(new BoxElement { Material = "at_khaki", Position = new Vec3(gx, AnkleY + 0.16, AnkleZ + 0.56), Size = new Vec3(0.30, 0.46, 0.12), RotationDeg = new Vec3(-16, 0, 0) }, layerArmor);

            // Curved Heavy Braided Hydraulic Flex-Conduit routing power smoothly from ankle turret into instep manifold!
            AddRoot(new CylElement { Material = "at_hose", Position = new Vec3(Cx + side * 0.86, -0.06, -0.60), Radius = 0.052, Length = 0.50, Segments = 10, RotationDeg = new Vec3(-62, 0, 0) }, layerMech);
            AddRoot(new CylElement { Material = "at_hose", Position = new Vec3(Cx + side * 0.88, -0.28, -0.20), Radius = 0.052, Length = 0.44, Segments = 10, RotationDeg = new Vec3(-34, 0, 0) }, layerMech);
        }

        // Sloped Armored Front Ankle Shin-Splash Guard Hood (Desert-Khaki with Slate Edge Trim!)
        AddRoot(new BoxElement { Material = "at_khaki", Position = new Vec3(Cx, AnkleY + 0.14, AnkleZ + 0.64), Size = new Vec3(1.48, 0.54, 0.18), RotationDeg = new Vec3(-26, 0, 0) }, layerArmor);
        AddRoot(new BoxElement { Material = "at_slate", Position = new Vec3(Cx, AnkleY + 0.36, AnkleZ + 0.54), Size = new Vec3(1.56, 0.14, 0.24), RotationDeg = new Vec3(-26, 0, 0) }, layerArmor);
        // Rear Ankle Hydraulic Manifold Block & Cooling Fins
        AddRoot(new BoxElement { Material = "at_slate", Position = new Vec3(Cx, AnkleY + 0.14, AnkleZ - 0.58), Size = new Vec3(1.44, 0.46, 0.28) }, layerMech);
        for (int f = -2; f <= 2; f++)
            AddRoot(new BoxElement { Material = "at_steel", Position = new Vec3(Cx + f * 0.24, AnkleY + 0.16, AnkleZ - 0.74), Size = new Vec3(0.06, 0.34, 0.10) }, layerMech);

        // =====================================================================
        // 7. RIGGING ANCHOR POINTS FOR FUTURE BATTLEMECH WALK-CYCLE ANIMATION!
        // =====================================================================
        AddRoot(new PtElement { Name = "ankle_pitch_pivot", Position = AnklePivotLocal }, layerMech);
        AddRoot(new PtElement { Name = "foot_ground_center", Position = new Vec3(Cx, GroundY, -0.56) }, layerSole);
        AddRoot(new PtElement { Name = "toe_tip_center", Position = new Vec3(Cx, GroundY, 2.24) }, layerSole);
        AddRoot(new PtElement { Name = "heel_tip_center", Position = new Vec3(Cx, GroundY, -3.38) }, layerSole);

        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# AS7-D ATLAS ASSAULT BATTLEMECH — MODERNIZED ARMORED FOOT & ANKLE ACTUATOR");
        sb.AppendLine("# 3 Distinct Sculpted Toes | Articulated Rear Heel Spur | Exposed 16-Tooth Ankle Gears");
        sb.AppendLine("# Concept-Art Weathered Metallic Khaki / Bronze-Umber / Slate-Steel PBR Suite");
        sb.AppendLine("# Rigging: Rotate #atlas_ankle_gear & #atlas_ankle_pinion around X with ankle pitch!");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var line in doc.Lines)
        {
            if (line.Element is null) continue;
            string indent = line.SubmodelScope is not null ? "  " : "";
            sb.AppendLine(TdcadSerializer.SerializeElement(line.Element, indent: indent));
        }
        return (sb.ToString(), totalEls, gearEls, pinionEls);
    }

    /// <summary>
    /// Emits one distinct heavy multi-station armored BattleMech toe (beveled khaki upper shell,
    /// mud-scuffed umber talon nose-cap, forged iron traction cleat sole, dorsal rib, and hinge yoke).
    /// </summary>
    private static void EmitSculptedArmoredToe(
        Action<GeometryElement, string> add,
        double cx, double zHinge, double zTip,
        double halfWidthRoot, double halfWidthTip,
        double yTopRoot, double yTopMid, double yTopTip,
        double splayYawDeg, bool isCenter,
        string layerArmor, string layerMech, string layerSole)
    {
        double len = zTip - zHinge;
        double zMid = zHinge + len * 0.56;
        double hwMid = (halfWidthRoot + halfWidthTip) * 0.52;

        // Splay offset along X from hinge -> mid -> tip so outer toes fan subtly like the Atlas concept art!
        double tanSplay = System.Math.Tan(splayYawDeg * System.Math.PI / 180.0);
        double cxMid = cx + (zMid - zHinge) * tanSplay;
        double cxTip = cx + (zTip - zHinge) * tanSplay;

        // 1. Heavy Dark Forged-Iron Serrated Ground-Grip Toe Sole Pad (Y = -1.500 .. -1.26 m)
        EmitLoftedProfile(add, "at_iron",
            z0: zHinge + 0.04, z1: zTip - 0.04,
            cx0: cx, hw0: halfWidthRoot * 0.94, yBot0: GroundY, yTop0: -1.24, cham0: 0.06,
            cx1: cxTip, hw1: halfWidthTip * 0.92, yBot1: GroundY, yTop1: -1.28, cham1: 0.06, uvScale: 0.62, layer: layerSole);
        for (int g = 0; g < 3; g++)
        {
            double frac = 0.22 + g * 0.28;
            double gz = zHinge + len * frac;
            double gx = cx + (gz - zHinge) * tanSplay;
            double gw = (halfWidthRoot + (halfWidthTip - halfWidthRoot) * frac) * 1.84;
            add(new BoxElement
            {
                Material = "at_gear",
                Position = new Vec3(gx, GroundY + 0.055, gz),
                Size = new Vec3(gw, 0.11, 0.18),
                RotationDeg = new Vec3(0, splayYawDeg, 0)
            }, layerSole);
        }

        // 2. Rear Toe Segment: Sloped Desert-Khaki Armored Toe Carapace (zHinge -> zMid)
        EmitLoftedProfile(add, "at_khaki",
            z0: zHinge, z1: zMid,
            cx0: cx, hw0: halfWidthRoot, yBot0: -1.24, yTop0: yTopRoot, cham0: 0.11,
            cx1: cxMid, hw1: hwMid, yBot1: -1.26, yTop1: yTopMid, cham1: 0.10, uvScale: 0.56, layer: layerArmor);
        EmitEndCap(add, "at_iron", z: zHinge, cx: cx, hw: halfWidthRoot, yBot: -1.24, yTop: yTopRoot, cham: 0.11, faceForward: false, layer: layerMech);

        // 3. Forward Toe Claw Tip: Heavily Scuffed Bronze-Umber Armored Shovel Nose (zMid -> zTip)
        EmitLoftedProfile(add, "at_umber",
            z0: zMid, z1: zTip,
            cx0: cxMid, hw0: hwMid, yBot0: -1.26, yTop0: yTopMid, cham0: 0.10,
            cx1: cxTip, hw1: halfWidthTip, yBot1: -1.30, yTop1: yTopTip, cham1: 0.07, uvScale: 0.58, layer: layerArmor);
        EmitEndCap(add, "at_slate", z: zTip, cx: cxTip, hw: halfWidthTip, yBot: -1.30, yTop: yTopTip, cham: 0.07, faceForward: true, layer: layerArmor);

        // 4. Sculpted Beveled Dorsal Armor Reinforcement Rib + Slate Knuckle Collar + Forged Toe Bolts!
        double midSlopeDeg = System.Math.Atan2(yTopRoot - yTopMid, zMid - zHinge) * 180.0 / System.Math.PI;
        double tipSlopeDeg = System.Math.Atan2(yTopMid - yTopTip, zTip - zMid) * 180.0 / System.Math.PI;

        add(new BoxElement
        {
            Material = isCenter ? "at_slate" : "at_umber",
            Position = new Vec3((cx + cxMid) * 0.5, (yTopRoot + yTopMid) * 0.5 + 0.04, (zHinge + zMid) * 0.5),
            Size = new Vec3(isCenter ? 0.34 : 0.24, 0.10, (zMid - zHinge) * 0.88),
            RotationDeg = new Vec3(midSlopeDeg, splayYawDeg, 0)
        }, layerArmor);
        add(new BoxElement
        {
            Material = "at_steel",
            Position = new Vec3((cxMid + cxTip) * 0.5, (yTopMid + yTopTip) * 0.5 + 0.03, (zMid + zTip) * 0.5),
            Size = new Vec3(isCenter ? 0.28 : 0.20, 0.075, (zTip - zMid) * 0.84),
            RotationDeg = new Vec3(tipSlopeDeg, splayYawDeg, 0)
        }, layerMech);

        // Heavy Forged Steel Toe-Cap Bumper Lip right at leading toe claw edge
        add(new BoxElement
        {
            Material = "at_gear",
            Position = new Vec3(cxTip, -1.24, zTip + 0.03),
            Size = new Vec3(halfWidthTip * 1.72, 0.16, 0.09),
            RotationDeg = new Vec3(14, splayYawDeg, 0)
        }, layerMech);

        // Armored Hinge Knuckle Bracket & Chrome Pivot Pins at toe root
        add(new BoxElement
        {
            Material = "at_slate",
            Position = new Vec3(cx, yTopRoot + 0.05, zHinge + 0.10),
            Size = new Vec3(halfWidthRoot * 1.48, 0.14, 0.24),
            RotationDeg = new Vec3(0, splayYawDeg, 0)
        }, layerArmor);
        add(new CylElement
        {
            Material = "at_chrome",
            Position = new Vec3(cx, yTopRoot + 0.06, zHinge + 0.08),
            Radius = 0.045, Length = halfWidthRoot * 1.72, Segments = 10,
            RotationDeg = new Vec3(0, splayYawDeg, 90)
        }, layerMech);
    }

    private static (double X, double Y)[] BuildOctaProfile(double cx, double hw, double yBot, double yTop, double ch)
    {
        double c = System.Math.Min(ch, System.Math.Min(hw * 0.45, (yTop - yBot) * 0.40));
        return
        [
            (cx - hw + c, yBot),
            (cx + hw - c, yBot),
            (cx + hw,     yBot + c),
            (cx + hw,     yTop - c),
            (cx + hw - c, yTop),
            (cx - hw + c, yTop),
            (cx - hw,     yTop - c),
            (cx - hw,     yBot + c)
        ];
    }

    private static void EmitLoftedProfile(
        Action<GeometryElement, string> add, string mat,
        double z0, double z1,
        double cx0, double hw0, double yBot0, double yTop0, double cham0,
        double cx1, double hw1, double yBot1, double yTop1, double cham1,
        double uvScale, string layer)
    {
        var r0 = BuildOctaProfile(cx0, hw0, yBot0, yTop0, cham0);
        var r1 = BuildOctaProfile(cx1, hw1, yBot1, yTop1, cham1);
        double vSpan = System.Math.Abs(z1 - z0) * uvScale;
        double uAcc = 0.0;

        for (int i = 0; i < r0.Length; i++)
        {
            int j = (i + 1) % r0.Length;
            Vec3 p00 = new(r0[i].X, r0[i].Y, z0);
            Vec3 p10 = new(r0[j].X, r0[j].Y, z0);
            Vec3 p11 = new(r1[j].X, r1[j].Y, z1);
            Vec3 p01 = new(r1[i].X, r1[i].Y, z1);
            double edgeLen = System.Math.Sqrt(
                (r0[j].X - r0[i].X) * (r0[j].X - r0[i].X) +
                (r0[j].Y - r0[i].Y) * (r0[j].Y - r0[i].Y));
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
    }

    private static void EmitEndCap(
        Action<GeometryElement, string> add, string mat,
        double z, double cx, double hw, double yBot, double yTop, double cham,
        bool faceForward, string layer)
    {
        var ring = BuildOctaProfile(cx, hw, yBot, yTop, cham);
        Vec3 center = new(cx, (yBot + yTop) * 0.5, z);
        double hSpan = System.Math.Max(1e-4, yTop - yBot);
        double wSpan = System.Math.Max(1e-4, hw * 2.0);
        for (int i = 0; i < ring.Length; i++)
        {
            int j = (i + 1) % ring.Length;
            Vec3 a = new(ring[i].X, ring[i].Y, z);
            Vec3 b = new(ring[j].X, ring[j].Y, z);
            Vec2 ua = new((ring[i].X - (cx - hw)) / wSpan, (ring[i].Y - yBot) / hSpan);
            Vec2 ub = new((ring[j].X - (cx - hw)) / wSpan, (ring[j].Y - yBot) / hSpan);
            add(new TriElement
            {
                Material = mat,
                P1 = center,
                P2 = faceForward ? a : b,
                P3 = faceForward ? b : a,
                HasExplicitUv = true,
                Uv1 = new(0.5, 0.5),
                Uv2 = faceForward ? ua : ub,
                Uv3 = faceForward ? ub : ua
            }, layer);
        }
    }
}
