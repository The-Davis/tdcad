using System.Globalization;
using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record AtlasTorsoBuildReport(
    string TorsoPath,
    string TexturesDirectory,
    int NewTextureFilesGenerated,
    int TotalElements,
    int WaistGearElements,
    int Lrm10PodElements,
    int Srm6PodElements,
    int SkullHeadElements);

/// <summary>
/// Builds the high-resolution, concept-art metallic modernized torso, weapon bays &amp; death's-head skull assembly
/// (<c>AtlasMW4-Torso_Modernized.tdcad</c>) for the 100-ton <b>AS7-D Atlas Assault BattleMech</b>.
/// <para>
/// Authored upright with local origin <c>(0, 0, 0)</c> locked dead-on the <b>waist-twist pivot</b>
/// (<c>POS -0.0064 -2.97 -2.3335</c> in <c>AtlasMW4.tdcad</c>, mating 0.000 m flush onto
/// <c>AtlasMW4-Hips_Modernized.tdcad</c>'s <c>#atlas_waist_turntable</c>):
/// <list type="bullet">
///   <item><b>Menacing Sculpted Death's-Head Skull &amp; High Dorsal Cowling (<c>#atlas_skull_head</c>):</b> Multi-ring lofted bone-titanium cranium, scowling overhanging brow ridges, deep-set glowing crimson cockpit eye-slits, recessed nasal cavity with micro-optics, swept cheekbones, 7-bar gunmetal jaw respirator grille, twin asymmetric whip antennas, and an imposing weathered desert-khaki dorsal hood cowling behind the head</item>
///   <item><b>Distinct Torso Weapon Systems:</b> Twin canted upper-chest <b>LRM-10</b> missile packs (10 distinct recessed circular tubes each in 2×5 arrays), a protruding lower-left torso <b>SRM-6</b> launcher pod (6 distinct circular tubes in 2×3 array) positioned parallel in elevation to the lower-right torso <b>AC/20</b> heavy autocannon with perforated cooling shroud and glowing molten bore</item>
///   <item><b>Beefed-Up Exposed Waist-Twist Gear Train:</b> Massive 28-tooth forged steel bull ring gear (<c>#atlas_torso_waist_gear</c>) visibly meshed with twin lateral + rear 10-tooth bronze-steel hydraulic torsion drive pinions (<c>#atlas_torso_drive_pinion</c>)</item>
///   <item><b>Concept-Art Sternum, Ribcage Vents &amp; Fusion Reactor Pack:</b> Central 3×2 X-stamped reactive armor (ERA) tiles, twin recessed glowing amber center-torso optics, angled side ribcage cooling louvers, twin 8-slat rear fusion reactor heat-sink exhaust bays with warm core glow, coolant canisters, and armored shoulder trunnions</item>
/// </list>
/// </para>
/// </summary>
public static class AtlasTorsoBuilder
{
    public const string TorsoFileName = "AtlasMW4-Torso_Modernized.tdcad";

    /// <summary>Exact world mount in <c>AtlasMW4.tdcad</c> locked directly onto <c>Hips</c> waist-twist pivot.</summary>
    public static readonly Vec3 TorsoMountInAtlas = new(-0.0064, -2.9700, -2.3335);

    public static AtlasTorsoBuildReport BuildStandaloneTorso(string atlasModelDir, bool updateRootAtlas = true)
    {
        Directory.CreateDirectory(atlasModelDir);
        string texDir = Path.Combine(atlasModelDir, "textures");
        int newTex = IndustrialTextureGenerator.GenerateAtlasTorsoTextures(texDir);

        string outPath = Path.Combine(atlasModelDir, TorsoFileName);
        var (src, totalEls, gearEls, lrmEls, srmEls, skullEls) = BuildTorsoTdcad();
        File.WriteAllText(outPath, src, Encoding.UTF8);

        if (updateRootAtlas)
            UpdateRootAtlasTorsoRef(Path.Combine(atlasModelDir, "AtlasMW4.tdcad"));

        return new AtlasTorsoBuildReport(
            outPath,
            texDir,
            newTex,
            totalEls,
            gearEls,
            lrmEls,
            srmEls,
            skullEls);
    }

    private static void UpdateRootAtlasTorsoRef(string rootPath)
    {
        if (!File.Exists(rootPath)) return;
        var lines = File.ReadAllLines(rootPath);
        var outLines = new List<string>(lines.Length);

        foreach (string raw in lines)
        {
            if (raw.Contains("REF AtlasMW4-Torso.tdcad ", StringComparison.OrdinalIgnoreCase) ||
                raw.Contains($"REF {TorsoFileName} ", StringComparison.OrdinalIgnoreCase))
            {
                outLines.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "REF {0} POS {1:0.####} {2:0.####} {3:0.####} LAYER atlasmw4_torso",
                    TorsoFileName, TorsoMountInAtlas.X, TorsoMountInAtlas.Y, TorsoMountInAtlas.Z));
                continue;
            }
            outLines.Add(raw);
        }

        File.WriteAllText(rootPath, string.Join(Environment.NewLine, outLines) + Environment.NewLine, Encoding.UTF8);
    }

    private static (string Source, int TotalElements, int WaistGearElements, int Lrm10Elements, int Srm6Elements, int SkullElements) BuildTorsoTdcad()
    {
        const string layerArmor   = "atlas_torso_armor";
        const string layerSkull   = "atlas_torso_skull";
        const string layerWeapons = "atlas_torso_weapons";
        const string layerGears   = "atlas_torso_waist_gears";
        const string layerReactor = "atlas_torso_reactor";

        var doc = new TdcadDocument { Unit = "meters" };
        void AddMat(string name, Color4 col, float rough, float metal, float emissive = 0f, string? tex = null)
        {
            var m = new MaterialDef { Name = name, Color = col, Roughness = rough, Metallic = metal, Emissive = emissive, TexturePath = tex };
            doc.Materials[name] = m;
            doc.Lines.Add(new DocumentLine { Element = m });
        }

        // Cohesive Concept-Art Metallic AS7-D Atlas PBR Palette + Skull Bone-Titanium & Emissives
        AddMat("at_khaki",   new Color4(0.98f, 0.97f, 0.95f, 1f), 0.44f, 0.54f, 0f, "textures/atlas_armor_khaki.png");
        AddMat("at_umber",   new Color4(0.96f, 0.95f, 0.93f, 1f), 0.50f, 0.50f, 0f, "textures/atlas_armor_umber.png");
        AddMat("at_slate",   new Color4(0.96f, 0.97f, 0.99f, 1f), 0.40f, 0.68f, 0f, "textures/atlas_armor_slate.png");
        AddMat("at_gear",    new Color4(0.96f, 0.96f, 0.98f, 1f), 0.34f, 0.84f, 0f, "textures/atlas_mech_gear_steel.png");
        AddMat("at_torso",   new Color4(0.98f, 0.97f, 0.95f, 1f), 0.44f, 0.55f, 0f, "textures/atlas_torso_armor.png");
        AddMat("at_era",     new Color4(0.98f, 0.97f, 0.95f, 1f), 0.42f, 0.62f, 0f, "textures/atlas_chest_era.png");
        AddMat("at_skull",   new Color4(0.98f, 0.98f, 0.98f, 1f), 0.38f, 0.46f, 0f, "textures/atlas_skull_bone.png");
        AddMat("at_reactor", new Color4(0.98f, 0.96f, 0.94f, 1f), 0.42f, 0.72f, 0.20f, "textures/atlas_reactor_grille.png");
        AddMat("at_louver",  new Color4(0.96f, 0.96f, 0.98f, 1f), 0.42f, 0.72f, 0f, "textures/atlas_shin_louver.png");

        // Machined Metals, Chrome, Bronze, Dark Bore & Glowing Concept-Art Emissives!
        AddMat("at_steel",       new Color4(0.42f, 0.44f, 0.48f, 1f), 0.28f, 0.88f);
        AddMat("at_iron",        new Color4(0.17f, 0.18f, 0.20f, 1f), 0.48f, 0.80f);
        AddMat("at_bore",        new Color4(0.06f, 0.06f, 0.08f, 1f), 0.88f, 0.20f);
        AddMat("at_chrome",      new Color4(0.86f, 0.88f, 0.92f, 1f), 0.12f, 0.96f);
        AddMat("at_bronze",      new Color4(0.66f, 0.48f, 0.27f, 1f), 0.28f, 0.88f);
        AddMat("at_warhead_red", new Color4(0.76f, 0.16f, 0.14f, 1f), 0.34f, 0.46f);
        AddMat("at_hose",        new Color4(0.14f, 0.14f, 0.16f, 1f), 0.72f, 0.35f);
        AddMat("at_eye_red",     new Color4(1.00f, 0.14f, 0.10f, 1f), 0.14f, 0.10f, 2.20f);
        AddMat("at_eye_core",    new Color4(1.00f, 0.58f, 0.36f, 1f), 0.10f, 0.05f, 3.00f);
        AddMat("at_optic_gold",  new Color4(0.88f, 0.86f, 0.28f, 1f), 0.16f, 0.15f, 1.45f);
        AddMat("at_bore_glow",   new Color4(1.00f, 0.44f, 0.12f, 1f), 0.20f, 0.10f, 1.85f);

        foreach (string l in new[] { layerArmor, layerSkull, layerWeapons, layerGears, layerReactor })
        {
            doc.Layers[l] = new LayerDef { Name = l };
            doc.Lines.Add(new DocumentLine { Element = doc.Layers[l] });
        }

        int totalEls = 0, gearEls = 0, lrmEls = 0, srmEls = 0, skullEls = 0;
        void AddRoot(GeometryElement el, string layer = layerArmor)
        {
            el.Layer = layer;
            doc.Lines.Add(new DocumentLine { Element = el });
            totalEls++;
        }

        // =====================================================================
        // 1. BEEFED-UP EXPOSED WAIST-TWIST GEAR TRAIN
        //    #atlas_torso_waist_gear (28-tooth forged bull ring gear) +
        //    #atlas_torso_drive_pinion (10-tooth meshing bronze-steel drive pinion x3!)
        // =====================================================================
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "atlas_torso_waist_gear" } });
        void AddWaistGear(GeometryElement el)
        {
            el.Layer = layerGears;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "atlas_torso_waist_gear" });
            gearEls++;
        }

        AddWaistGear(new CylElement { Material = "at_gear",   Position = new Vec3(0,  0.00, 0), Radius = 1.64, Length = 0.36, Segments = 32 });
        AddWaistGear(new CylElement { Material = "at_bronze", Position = new Vec3(0,  0.22, 0), Radius = 1.46, Length = 0.12, Segments = 28 });
        AddWaistGear(new CylElement { Material = "at_iron",   Position = new Vec3(0, -0.20, 0), Radius = 1.56, Length = 0.10, Segments = 32 });
        AddWaistGear(new CylElement { Material = "at_steel",  Position = new Vec3(0,  0.32, 0), Radius = 1.18, Length = 0.16, Segments = 24 });
        // 28 Heavy Forged Bull Ring-Gear Teeth around circumference!
        for (int t = 0; t < 28; t++)
        {
            double deg = t * (360.0 / 28.0);
            double rad = deg * System.Math.PI / 180.0;
            AddWaistGear(new BoxElement
            {
                Material = (t % 2 == 0) ? "at_steel" : "at_gear",
                Position = new Vec3(System.Math.Sin(rad) * 1.71, 0.00, System.Math.Cos(rad) * 1.71),
                Size = new Vec3(0.13, 0.34, 0.16),
                RotationDeg = new Vec3(0, deg, 0)
            });
            if (t % 2 == 0)
            {
                AddWaistGear(new CylElement
                {
                    Material = "at_chrome",
                    Position = new Vec3(System.Math.Sin(rad) * 1.38, 0.25, System.Math.Cos(rad) * 1.38),
                    Radius = 0.036,
                    Length = 0.12,
                    Segments = 6
                });
            }
        }
        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        // Articulated 10-Tooth Hydraulic Torsion Drive Pinion (#atlas_torso_drive_pinion)
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "atlas_torso_drive_pinion" } });
        void AddPinion(GeometryElement el)
        {
            el.Layer = layerGears;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "atlas_torso_drive_pinion" });
            gearEls++;
        }
        AddPinion(new CylElement { Material = "at_bronze", Position = new Vec3(0, 0.00, 0), Radius = 0.30, Length = 0.38, Segments = 18 });
        AddPinion(new CylElement { Material = "at_steel",  Position = new Vec3(0, 0.32, 0), Radius = 0.22, Length = 0.34, Segments = 16 });
        AddPinion(new CylElement { Material = "at_gear",   Position = new Vec3(0, 0.60, 0), Radius = 0.32, Length = 0.42, Segments = 16 });
        AddPinion(new CylElement { Material = "at_chrome", Position = new Vec3(0, -0.22, 0), Radius = 0.12, Length = 0.12, Segments = 8 });
        for (int p = 0; p < 10; p++)
        {
            double deg = p * 36.0;
            double rad = deg * System.Math.PI / 180.0;
            AddPinion(new BoxElement
            {
                Material = "at_bronze",
                Position = new Vec3(System.Math.Sin(rad) * 0.34, 0.00, System.Math.Cos(rad) * 0.34),
                Size = new Vec3(0.085, 0.34, 0.11),
                RotationDeg = new Vec3(0, deg, 0)
            });
        }
        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        // Instantiate central bull ring gear + 3 meshing hydraulic torsion drive pinions (left, right, rear!)
        AddRoot(new RefElement { Target = "#atlas_torso_waist_gear",   Position = new Vec3( 0.00, 0.26,  0.00) }, layerGears);
        AddRoot(new RefElement { Target = "#atlas_torso_drive_pinion", Position = new Vec3( 2.02, 0.26,  0.22) }, layerGears);
        AddRoot(new RefElement { Target = "#atlas_torso_drive_pinion", Position = new Vec3(-2.02, 0.26,  0.22) }, layerGears);
        AddRoot(new RefElement { Target = "#atlas_torso_drive_pinion", Position = new Vec3( 0.00, 0.26, -2.02) }, layerGears);

        // Cutaway dark-slate gear housing arches flanking the meshing pinions + armored lower waist apron!
        foreach (int side in new[] { -1, 1 })
        {
            AddRoot(new BoxElement
            {
                Material = "at_slate",
                Position = new Vec3(side * 2.12, 0.72, 0.22),
                Size = new Vec3(0.72, 0.20, 0.94),
                RotationDeg = new Vec3(0, 0, -side * 12)
            }, layerGears);
            AddRoot(new BoxElement
            {
                Material = "at_iron",
                Position = new Vec3(side * 1.72, 0.62, -0.78),
                Size = new Vec3(0.56, 0.56, 1.12),
                RotationDeg = new Vec3(0, side * 18, 0)
            }, layerGears);
        }

        // =====================================================================
        // 2. DISTINCT UPPER-CHEST LRM-10 MISSILE PACK (#atlas_lrm10_pod x2)
        //    10 distinct recessed circular missile tubes (2 cols x 5 rows)!
        // =====================================================================
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "atlas_lrm10_pod" } });
        void AddLrm(GeometryElement el)
        {
            el.Layer = layerWeapons;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "atlas_lrm10_pod" });
            lrmEls++;
        }

        // Outer beveled armored khaki/slate missile launcher housing
        AddLrm(new BoxElement { Material = "at_torso", Position = new Vec3(0, 0, -0.06), Size = new Vec3(1.12, 1.96, 1.12) });
        AddLrm(new BoxElement { Material = "at_slate", Position = new Vec3(0, 0,  0.48), Size = new Vec3(0.96, 1.82, 0.14) });
        // Top, bottom & lateral blast-deflector armor collars (flush-trimmed to sit cleanly in pectoral bays)
        AddLrm(new BoxElement { Material = "at_khaki", Position = new Vec3(0,  0.98,  0.10), Size = new Vec3(1.14, 0.14, 0.86), RotationDeg = new Vec3(6, 0, 0) });
        AddLrm(new BoxElement { Material = "at_umber", Position = new Vec3(0, -0.96,  0.04), Size = new Vec3(1.12, 0.12, 0.76), RotationDeg = new Vec3(-6, 0, 0) });
        foreach (int bSide in new[] { -1, 1 })
        {
            AddLrm(new BoxElement { Material = "at_slate", Position = new Vec3(bSide * 0.54, 0, 0.18), Size = new Vec3(0.11, 1.84, 0.68) });
        }
        // 10 Distinct Recessed Circular LRM-10 Launch Tubes (2 columns x 5 rows = 10 tubes!)
        for (int row = 0; row < 5; row++)
        {
            double ty = 0.68 - row * 0.34;
            for (int col = 0; col < 2; col++)
            {
                double tx = (col == 0) ? -0.22 : 0.22;
                AddLrm(new CylElement { Material = "at_steel",       Position = new Vec3(tx, ty, 0.55), Radius = 0.138, Length = 0.14, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
                AddLrm(new CylElement { Material = "at_bore",        Position = new Vec3(tx, ty, 0.59), Radius = 0.108, Length = 0.08, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
                AddLrm(new CylElement { Material = "at_warhead_red", Position = new Vec3(tx, ty, 0.57), Radius = 0.052, Length = 0.06, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
            }
        }
        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        // =====================================================================
        // 3. DISTINCT LOWER-LEFT TORSO SRM-6 MISSILE POD (#atlas_srm6_pod)
        //    6 distinct heavy circular SRM tubes (2 cols x 3 rows), parallel to AC/20!
        // =====================================================================
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "atlas_srm6_pod" } });
        void AddSrm(GeometryElement el)
        {
            el.Layer = layerWeapons;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "atlas_srm6_pod" });
            srmEls++;
        }

        AddSrm(new BoxElement { Material = "at_umber", Position = new Vec3(0, 0, -0.10), Size = new Vec3(1.06, 1.38, 1.38) });
        AddSrm(new BoxElement { Material = "at_torso", Position = new Vec3(0.04, 0.06, -0.10), Size = new Vec3(1.10, 1.06, 1.24) });
        AddSrm(new BoxElement { Material = "at_slate", Position = new Vec3(0, 0,  0.56), Size = new Vec3(0.92, 1.24, 0.14) });
        AddSrm(new BoxElement { Material = "at_khaki", Position = new Vec3(0,  0.72,  0.04), Size = new Vec3(1.14, 0.14, 1.26), RotationDeg = new Vec3(6, 0, 0) });
        AddSrm(new BoxElement { Material = "at_slate", Position = new Vec3(0, -0.72,  0.02), Size = new Vec3(1.12, 0.14, 1.20) });
        // Side ammo feed rib & hex bolts
        AddSrm(new BoxElement { Material = "at_steel", Position = new Vec3(0.56, 0, -0.06), Size = new Vec3(0.10, 0.94, 0.72) });
        // 6 Distinct Heavy Circular SRM-6 Launch Tubes (2 columns x 3 rows = 6 tubes!)
        for (int row = 0; row < 3; row++)
        {
            double ty = 0.38 - row * 0.38;
            for (int col = 0; col < 2; col++)
            {
                double tx = (col == 0) ? -0.22 : 0.22;
                AddSrm(new CylElement { Material = "at_steel",       Position = new Vec3(tx, ty, 0.64), Radius = 0.155, Length = 0.16, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
                AddSrm(new CylElement { Material = "at_bore",        Position = new Vec3(tx, ty, 0.69), Radius = 0.122, Length = 0.08, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
                AddSrm(new CylElement { Material = "at_warhead_red", Position = new Vec3(tx, ty, 0.66), Radius = 0.062, Length = 0.07, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
            }
        }
        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        // =====================================================================
        // 4. STAR OF THE SHOW: SCULPTED MENACING DEATH'S-HEAD SKULL (#atlas_skull_head)
        //    Battle-scarred bone-titanium multi-ring cranium dome, scowling brow,
        //    deep-set glowing crimson visor eyes, nasal cleft, sculpted cheekbones,
        //    7-bar gunmetal maxilla teeth grille & asymmetric comms whip antennas!
        // =====================================================================
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "atlas_skull_head" } });
        void AddSkull(GeometryElement el)
        {
            el.Layer = layerSkull;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "atlas_skull_head" });
            skullEls++;
        }

        // 4a. High-Resolution Sculpted Anatomical Bone-Titanium Cranium Dome (Origin (0,0,0) = eye-level skull center!)
        //     Smooth continuous rounded-faceted skull helmet — zero boxy slabs glued onto forehead!
        EmitSculptedSkullDome(AddSkull, "at_skull",
            rx: 1.20, ryTop: 1.18, ryBot: 0.70, rzFront: 1.08, rzBack: 1.14, latSegs: 16, lonSegs: 28);

        // Low-profile flush cranial sagittal armor seam & central forehead tactical sensor stud
        AddSkull(new BoxElement { Material = "at_slate", Position = new Vec3(0, 0.88, 0.18), Size = new Vec3(0.12, 0.12, 1.26), RotationDeg = new Vec3(-8, 0, 0) });
        AddSkull(new BoxElement { Material = "at_steel", Position = new Vec3(0, 0.64, 0.86), Size = new Vec3(0.16, 0.22, 0.08), RotationDeg = new Vec3(-28, 0, 0) });
        AddSkull(new CylElement { Material = "at_eye_red", Position = new Vec3(0, 0.66, 0.90), Radius = 0.036, Length = 0.04, Segments = 10, RotationDeg = new Vec3(62, 0, 0) });

        // 4b. Heavy Scowling Overhanging Brow Ridges & Deep-Set Glowing Crimson Visor Eyes!
        // Dark armored orbital recess backing block seated cleanly inside the face contour
        AddSkull(new BoxElement { Material = "at_iron", Position = new Vec3(0, -0.02, 0.78), Size = new Vec3(1.52, 0.66, 0.44) });

        foreach (int side in new[] { -1, 1 })
        {
            // Sleek swept downward-scowling bone-titanium brow ridge hugging the cranium curve!
            AddSkull(new BoxElement
            {
                Material = "at_skull",
                Position = new Vec3(side * 0.46, 0.28, 0.94),
                Size = new Vec3(0.72, 0.17, 0.34),
                RotationDeg = new Vec3(8, -side * 24, side * 15)
            });
            // Recessed dark gunmetal eye-socket armor bezel
            AddSkull(new BoxElement
            {
                Material = "at_bore",
                Position = new Vec3(side * 0.45, 0.02, 0.96),
                Size = new Vec3(0.54, 0.26, 0.16),
                RotationDeg = new Vec3(0, -side * 20, side * 11)
            });
            // Glowing Crimson-Red Cockpit Visor Eye-Slit + Blazing Hot-Core Optic Bar!
            AddSkull(new BoxElement
            {
                Material = "at_eye_red",
                Position = new Vec3(side * 0.45, 0.02, 1.02),
                Size = new Vec3(0.44, 0.14, 0.07),
                RotationDeg = new Vec3(0, -side * 20, side * 11)
            });
            AddSkull(new BoxElement
            {
                Material = "at_eye_core",
                Position = new Vec3(side * 0.43, 0.02, 1.06),
                Size = new Vec3(0.26, 0.055, 0.035),
                RotationDeg = new Vec3(0, -side * 20, side * 11)
            });

            // Concept-Art Contoured Lower-Cheek Steel-Slate Respirator Plates & Twin Circular Cheek Filter Discs!
            AddSkull(new BoxElement
            {
                Material = "at_skull",
                Position = new Vec3(side * 0.74, -0.26, 0.72),
                Size = new Vec3(0.38, 0.44, 0.56),
                RotationDeg = new Vec3(6, -side * 32, -side * 14)
            });
            AddSkull(new BoxElement
            {
                Material = "at_slate",
                Position = new Vec3(side * 0.54, -0.58, 0.80),
                Size = new Vec3(0.44, 0.50, 0.38),
                RotationDeg = new Vec3(12, -side * 26, -side * 16)
            });
            // Iconic Concept-Art Circular Cheek Respirator Valve Pods flanking the skull jaw!
            AddSkull(new CylElement
            {
                Material = "at_steel",
                Position = new Vec3(side * 0.58, -0.56, 0.96),
                Radius = 0.15,
                Length = 0.12,
                Segments = 16,
                RotationDeg = new Vec3(80, -side * 26, 0)
            });
            AddSkull(new CylElement
            {
                Material = "at_bore",
                Position = new Vec3(side * 0.60, -0.56, 1.01),
                Radius = 0.095,
                Length = 0.06,
                Segments = 14,
                RotationDeg = new Vec3(80, -side * 26, 0)
            });

            // Flush Circular Audio/Targeting Sensor Drums nestled neatly on skull temples (zero tall horn fins!)
            AddSkull(new CylElement
            {
                Material = "at_gear",
                Position = new Vec3(side * 1.12, -0.04, 0.06),
                Radius = 0.24,
                Length = 0.14,
                Segments = 16,
                RotationDeg = new Vec3(0, 0, 90)
            });
            AddSkull(new CylElement
            {
                Material = "at_bronze",
                Position = new Vec3(side * 1.18, -0.04, 0.06),
                Radius = 0.11,
                Length = 0.08,
                Segments = 12,
                RotationDeg = new Vec3(0, 0, 90)
            });

            // Twin flanking crimson micro-sensor beads alongside the nasal bridge (concept art!)
            AddSkull(new CylElement
            {
                Material = "at_eye_red",
                Position = new Vec3(side * 0.16, -0.22, 1.04),
                Radius = 0.030,
                Length = 0.05,
                Segments = 10,
                RotationDeg = new Vec3(90, 0, 0)
            });
            // Lower jaw armored hydraulic breather struts
            AddSkull(new CylElement
            {
                Material = "at_steel",
                Position = new Vec3(side * 0.50, -0.82, 0.56),
                Radius = 0.085,
                Length = 0.42,
                Segments = 12,
                RotationDeg = new Vec3(34, -side * 18, 0)
            });
        }

        // 4c. Narrow Sculpted Nasal Bridge & Recessed Dark Triangular Nasal Aperture
        AddSkull(new BoxElement { Material = "at_skull", Position = new Vec3(0,  0.14, 0.99), Size = new Vec3(0.20, 0.48, 0.24), RotationDeg = new Vec3(-6, 0, 0) });
        AddSkull(new BoxElement { Material = "at_bore",  Position = new Vec3(0, -0.26, 0.97), Size = new Vec3(0.24, 0.34, 0.16) });
        AddSkull(new BoxElement { Material = "at_steel", Position = new Vec3(0, -0.26, 1.04), Size = new Vec3(0.042, 0.28, 0.06) }); // Nasal septum

        // 4d. Menacing Dark Forged-Steel Skull Maxilla / Jaw Respirator Teeth Grille (7 vertical bars!)
        AddSkull(new BoxElement { Material = "at_iron",  Position = new Vec3(0, -0.74, 0.68), Size = new Vec3(0.96, 0.62, 0.60) });
        AddSkull(new BoxElement { Material = "at_bore",  Position = new Vec3(0, -0.72, 0.92), Size = new Vec3(0.76, 0.44, 0.18) });
        AddSkull(new BoxElement { Material = "at_slate", Position = new Vec3(0, -0.48, 0.98), Size = new Vec3(0.84, 0.08, 0.16) }); // Upper lip bar
        AddSkull(new BoxElement { Material = "at_slate", Position = new Vec3(0, -0.98, 0.94), Size = new Vec3(0.72, 0.12, 0.18) }); // Chin armor bar
        for (int tooth = -3; tooth <= 3; tooth++)
        {
            AddSkull(new BoxElement
            {
                Material = (tooth % 2 == 0) ? "at_chrome" : "at_steel",
                Position = new Vec3(tooth * 0.102, -0.72, 1.00),
                Size = new Vec3(0.042, 0.40, 0.07)
            });
        }

        // 4e. Armored Articulated Neck Ring + Twin Swept Asymmetric Comms Whip Antennas (Concept Art!)
        AddSkull(new CylElement { Material = "at_gear",   Position = new Vec3(0, -1.10, 0.26), Radius = 0.74, Length = 0.36, Segments = 20 });
        AddSkull(new CylElement { Material = "at_bronze", Position = new Vec3(0, -0.98, 0.26), Radius = 0.78, Length = 0.09, Segments = 20 });
        // Left taller swept comms whip antenna + Right shorter targeting whip antenna
        AddSkull(new CylElement { Material = "at_bronze", Position = new Vec3( 0.72, 0.86, -0.34), Radius = 0.08,  Length = 0.22, Segments = 10 });
        AddSkull(new CylElement { Material = "at_iron",   Position = new Vec3( 0.98, 1.56, -0.62), Radius = 0.022, Length = 1.48, Segments = 8, RotationDeg = new Vec3(-22, 0, -20) });
        AddSkull(new CylElement { Material = "at_bronze", Position = new Vec3(-0.68, 0.84, -0.28), Radius = 0.075, Length = 0.20, Segments = 10 });
        AddSkull(new CylElement { Material = "at_iron",   Position = new Vec3(-0.84, 1.32, -0.48), Radius = 0.020, Length = 1.02, Segments = 8, RotationDeg = new Vec3(-20, 0,  18) });

        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        // Mount Death's-Head Skull menacingly hunched forward & nestled between chest shoulders!
        AddRoot(new RefElement { Target = "#atlas_skull_head", Position = new Vec3(0.0, 5.18, 0.86) }, layerSkull);

        // =====================================================================
        // 5. HIGH ARMORED DORSAL HEAD COWLING / TURTLE-HOOD (Concept Art!)
        //    Rises up behind and cradles the back & flanks of the white skull!
        // =====================================================================
        // Main swept dorsal cowl carapace rising behind the skull up to Y = 6.55
        AddRoot(new BoxElement
        {
            Material = "at_torso",
            Position = new Vec3(0, 5.56, -0.82),
            Size = new Vec3(2.86, 1.66, 1.32),
            RotationDeg = new Vec3(14, 0, 0)
        }, layerArmor);
        // Sculpted overhanging top cowl hood brow framing the rear crown of the skull!
        AddRoot(new BoxElement
        {
            Material = "at_khaki",
            Position = new Vec3(0, 6.42, -0.44),
            Size = new Vec3(1.94, 0.34, 1.38),
            RotationDeg = new Vec3(12, 0, 0)
        }, layerArmor);
        AddRoot(new BoxElement
        {
            Material = "at_slate",
            Position = new Vec3(0, 6.56, -0.58),
            Size = new Vec3(1.42, 0.14, 0.96),
            RotationDeg = new Vec3(12, 0, 0)
        }, layerArmor);
        // Heavy angled armored collar walls cradling both left & right sides of the skull!
        foreach (int side in new[] { -1, 1 })
        {
            AddRoot(new BoxElement
            {
                Material = "at_torso",
                Position = new Vec3(side * 1.48, 5.42, 0.24),
                Size = new Vec3(0.56, 1.54, 1.56),
                RotationDeg = new Vec3(8, -side * 12, -side * 14)
            }, layerArmor);
            AddRoot(new BoxElement
            {
                Material = "at_slate",
                Position = new Vec3(side * 1.24, 5.42, 0.34),
                Size = new Vec3(0.14, 1.38, 1.34),
                RotationDeg = new Vec3(8, -side * 12, -side * 14)
            }, layerArmor);
            // Dorsal cowl angled top shoulder cheek bevels blending smoothly into collar walls
            AddRoot(new BoxElement
            {
                Material = "at_torso",
                Position = new Vec3(side * 1.24, 6.06, -0.52),
                Size = new Vec3(0.84, 0.34, 1.24),
                RotationDeg = new Vec3(14, 0, -side * 28)
            }, layerArmor);
            // Armored dorsal cowl lifting U-shackles
            AddRoot(new BoxElement { Material = "at_steel", Position = new Vec3(side * 0.72, 6.64, -0.42), Size = new Vec3(0.08, 0.16, 0.44) }, layerArmor);
        }

        // =====================================================================
        // 6. MAIN TORSO CHEST CARAPACE, STERNUM ERA TILES, OPTICS & RIBCAGE VENTS
        // =====================================================================
        // Massive internal forged-steel torso reactor chassis core
        AddRoot(new BoxElement { Material = "at_iron",  Position = new Vec3(0, 2.85, -0.10), Size = new Vec3(4.64, 3.86, 3.04) }, layerArmor);
        AddRoot(new BoxElement { Material = "at_gear",  Position = new Vec3(0, 1.30,  0.00), Size = new Vec3(3.74, 1.48, 2.58) }, layerArmor);
        AddRoot(new BoxElement { Material = "at_torso", Position = new Vec3(0, 4.55, -0.15), Size = new Vec3(5.68, 1.44, 2.86) }, layerArmor);

        // 6a. Central Stepped Sternum Command Glacis (3x2 X-ERA Tiles + Twin Glowing Amber Optics!)
        // Lower belly armored chin keel above waist gear
        AddRoot(new BoxElement
        {
            Material = "at_umber",
            Position = new Vec3(0, 0.96, 1.56),
            Size = new Vec3(2.24, 0.84, 0.56),
            RotationDeg = new Vec3(-18, 0, 0)
        }, layerArmor);
        // Mid-lower sternum bezel block holding the twin iconic glowing amber-gold optics!
        AddRoot(new BoxElement
        {
            Material = "at_torso",
            Position = new Vec3(0, 1.78, 1.84),
            Size = new Vec3(2.14, 0.84, 0.52),
            RotationDeg = new Vec3(-6, 0, 0)
        }, layerArmor);
        foreach (int side in new[] { -1, 1 })
        {
            AddRoot(new CylElement { Material = "at_iron",       Position = new Vec3(side * 0.48, 1.78, 2.10), Radius = 0.24, Length = 0.16, Segments = 18, RotationDeg = new Vec3(84, 0, 0) }, layerWeapons);
            AddRoot(new CylElement { Material = "at_bronze",     Position = new Vec3(side * 0.48, 1.78, 2.14), Radius = 0.21, Length = 0.12, Segments = 18, RotationDeg = new Vec3(84, 0, 0) }, layerWeapons);
            AddRoot(new CylElement { Material = "at_optic_gold", Position = new Vec3(side * 0.48, 1.78, 2.18), Radius = 0.15, Length = 0.06, Segments = 16, RotationDeg = new Vec3(84, 0, 0) }, layerWeapons);
        }

        // Concept-Art 3x2 X-Stamped Reactive Armor (ERA) Center Chest Block (`atlas_chest_era.png`)
        AddRoot(new BoxElement
        {
            Material = "at_era",
            Position = new Vec3(0, 2.58, 1.98),
            Size = new Vec3(2.04, 0.86, 0.32),
            RotationDeg = new Vec3(6, 0, 0)
        }, layerArmor);
        AddRoot(new BoxElement
        {
            Material = "at_slate",
            Position = new Vec3(0, 3.08, 1.86),
            Size = new Vec3(2.18, 0.22, 0.44),
            RotationDeg = new Vec3(18, 0, 0)
        }, layerArmor);

        // Upper Sternum Weathered Desert-Khaki Collar Glacis framing the bottom of the Death's-Head Skull!
        AddRoot(new BoxElement
        {
            Material = "at_torso",
            Position = new Vec3(0, 3.58, 1.56),
            Size = new Vec3(2.38, 0.88, 0.62),
            RotationDeg = new Vec3(22, 0, 0)
        }, layerArmor);
        AddRoot(new BoxElement
        {
            Material = "at_slate",
            Position = new Vec3(0, 4.02, 1.38),
            Size = new Vec3(1.88, 0.20, 0.44),
            RotationDeg = new Vec3(14, 0, 0)
        }, layerArmor);

        // 6b. Concept-Art Angled Lower-Ribcage Cooling Louver Bays + Upper Pectoral Flank Armor
        foreach (int side in new[] { -1, 1 })
        {
            // Sloped ribcage intake recessed bay (`X = ±1.48`) with 6 angled forged-steel cooling slats!
            AddRoot(new BoxElement
            {
                Material = "at_iron",
                Position = new Vec3(side * 1.42, 1.62, 1.48),
                Size = new Vec3(0.96, 1.12, 0.36),
                RotationDeg = new Vec3(-8, -side * 24, side * 12)
            }, layerArmor);
            for (int v = 0; v < 6; v++)
            {
                double vy = 2.02 - v * 0.16;
                AddRoot(new BoxElement
                {
                    Material = (v % 2 == 0) ? "at_steel" : "at_slate",
                    Position = new Vec3(side * 1.46, vy, 1.66),
                    Size = new Vec3(0.86, 0.065, 0.16),
                    RotationDeg = new Vec3(-22, -side * 24, side * 12)
                }, layerArmor);
            }

            // Heavy sculpted side-chest pectoral armor walls sloping back toward the shoulders
            AddRoot(new BoxElement
            {
                Material = "at_torso",
                Position = new Vec3(side * 2.54, 3.68, 0.56),
                Size = new Vec3(0.88, 2.48, 2.32),
                RotationDeg = new Vec3(0, -side * 10, -side * 6)
            }, layerArmor);
            AddRoot(new BoxElement
            {
                Material = "at_umber",
                Position = new Vec3(side * 2.28, 1.68, 0.18),
                Size = new Vec3(0.76, 1.72, 2.24),
                RotationDeg = new Vec3(0, -side * 8, side * 10)
            }, layerArmor);
            // Upper beveled clavicle shoulder brow
            AddRoot(new BoxElement
            {
                Material = "at_khaki",
                Position = new Vec3(side * 2.42, 5.12, 0.22),
                Size = new Vec3(1.18, 0.44, 2.28),
                RotationDeg = new Vec3(8, 0, -side * 14)
            }, layerArmor);

            // Heavy Circular Armored Shoulder-Mount Trunnion Hubs (X = ±3.02, Y = 4.35, Z = +0.18)!
            AddRoot(new CylElement { Material = "at_gear",   Position = new Vec3(side * 2.96, 4.35, 0.18), Radius = 0.88, Length = 0.44, Segments = 24, RotationDeg = new Vec3(0, 0, 90) }, layerGears);
            AddRoot(new CylElement { Material = "at_bronze", Position = new Vec3(side * 3.16, 4.35, 0.18), Radius = 0.64, Length = 0.24, Segments = 20, RotationDeg = new Vec3(0, 0, 90) }, layerGears);
            AddRoot(new CylElement { Material = "at_steel",  Position = new Vec3(side * 3.28, 4.35, 0.18), Radius = 0.36, Length = 0.22, Segments = 16, RotationDeg = new Vec3(0, 0, 90) }, layerGears);
            for (int boltIdx = 0; boltIdx < 12; boltIdx++)
            {
                double sRad = boltIdx * 30.0 * System.Math.PI / 180.0;
                AddRoot(new CylElement
                {
                    Material = "at_chrome",
                    Position = new Vec3(side * 3.22, 4.35 + System.Math.Sin(sRad) * 0.74, 0.18 + System.Math.Cos(sRad) * 0.74),
                    Radius = 0.036,
                    Length = 0.12,
                    Segments = 6,
                    RotationDeg = new Vec3(0, 0, 90)
                }, layerGears);
            }
        }

        // =====================================================================
        // 7. MOUNT DISTINCT WEAPON SYSTEMS (LRM-10 x2, Parallel SRM-6 & AC/20!)
        // =====================================================================
        // 7a. Twin Distinct Upper-Chest LRM-10 Missile Packs (Left & Right sloped pectoral bays!)
        AddRoot(new RefElement
        {
            Target = "#atlas_lrm10_pod",
            Position = new Vec3( 1.88, 3.84, 1.56),
            RotationDeg = new Vec3(-12, -20, 16)
        }, layerWeapons);
        AddRoot(new RefElement
        {
            Target = "#atlas_lrm10_pod",
            Position = new Vec3(-1.88, 3.84, 1.56),
            RotationDeg = new Vec3(-12,  20, -16)
        }, layerWeapons);

        // 7b. Lower-Left Torso (+X) SRM-6 Missile Pod — Parallel in Elevation (Y = 1.92) to Right-Torso AC/20!
        AddRoot(new RefElement
        {
            Target = "#atlas_srm6_pod",
            Position = new Vec3( 2.48, 1.92, 1.64),
            RotationDeg = new Vec3(0, -6, 0)
        }, layerWeapons);

        // 7c. Lower-Right Torso (-X) Heavy AC/20 Autocannon (Y = 1.92, Parallel to Left SRM-6 Pod!)
        const double acX = -2.42;
        const double acY =  1.92;
        // Heavy armored AC/20 gun casemate housing & breech recoil mantle
        AddRoot(new BoxElement { Material = "at_umber",  Position = new Vec3(acX, acY, 1.24), Size = new Vec3(1.12, 1.32, 1.46) }, layerWeapons);
        AddRoot(new BoxElement { Material = "at_torso",  Position = new Vec3(acX - 0.04, acY + 0.08, 1.26), Size = new Vec3(1.18, 0.96, 1.26) }, layerWeapons);
        AddRoot(new BoxElement { Material = "at_slate",  Position = new Vec3(acX, acY, 1.96), Size = new Vec3(0.94, 1.12, 0.18) }, layerWeapons);
        // Heavy gun breech drum + bronze recoil recuperator ring
        AddRoot(new CylElement { Material = "at_gear",   Position = new Vec3(acX, acY, 2.18), Radius = 0.36, Length = 0.42, Segments = 20, RotationDeg = new Vec3(90, 0, 0) }, layerWeapons);
        AddRoot(new CylElement { Material = "at_bronze", Position = new Vec3(acX, acY, 2.44), Radius = 0.30, Length = 0.16, Segments = 20, RotationDeg = new Vec3(90, 0, 0) }, layerWeapons);
        // Massive AC/20 rifled main barrel + cooling shroud jacket + clamp rings
        AddRoot(new CylElement { Material = "at_iron",   Position = new Vec3(acX, acY, 2.98), Radius = 0.21, Length = 1.24, Segments = 20, RotationDeg = new Vec3(90, 0, 0) }, layerWeapons);
        AddRoot(new CylElement { Material = "at_steel",  Position = new Vec3(acX, acY, 2.80), Radius = 0.255, Length = 0.64, Segments = 16, RotationDeg = new Vec3(90, 0, 0) }, layerWeapons);
        foreach (double ringZ in new[] { 2.58, 2.80, 3.02, 3.36 })
        {
            AddRoot(new CylElement { Material = "at_bronze", Position = new Vec3(acX, acY, ringZ), Radius = 0.27, Length = 0.06, Segments = 18, RotationDeg = new Vec3(90, 0, 0) }, layerWeapons);
        }
        // Heavy flared muzzle brake + glowing molten-amber inner bore!
        AddRoot(new CylElement { Material = "at_gear",      Position = new Vec3(acX, acY, 3.54), Radius = 0.26, Length = 0.28, Segments = 18, RotationDeg = new Vec3(90, 0, 0) }, layerWeapons);
        AddRoot(new CylElement { Material = "at_bore_glow", Position = new Vec3(acX, acY, 3.66), Radius = 0.15, Length = 0.08, Segments = 16, RotationDeg = new Vec3(90, 0, 0) }, layerWeapons);
        // Twin under-barrel hydraulic recoil damper cylinders
        foreach (int rSide in new[] { -1, 1 })
        {
            AddRoot(new CylElement { Material = "at_chrome", Position = new Vec3(acX + rSide * 0.20, acY - 0.24, 2.56), Radius = 0.048, Length = 0.86, Segments = 10, RotationDeg = new Vec3(90, 0, 0) }, layerWeapons);
        }

        // =====================================================================
        // 8. MASSIVE REAR FUSION REACTOR CARAPACE, TWIN 8-SLAT EXHAUSTS & PIPING (-Z)
        // =====================================================================
        // Upper faceted weathered desert-khaki dorsal back carapace + lower umber reactor skirt
        AddRoot(new BoxElement { Material = "at_torso", Position = new Vec3(0, 3.92, -1.68), Size = new Vec3(4.56, 2.26, 0.56), RotationDeg = new Vec3(6, 0, 0) }, layerReactor);
        AddRoot(new BoxElement { Material = "at_umber", Position = new Vec3(0, 1.82, -1.66), Size = new Vec3(3.86, 2.04, 0.52), RotationDeg = new Vec3(-10, 0, 0) }, layerReactor);
        // Central armored reactor spine plate & bolted core access hatch
        AddRoot(new BoxElement { Material = "at_slate", Position = new Vec3(0, 3.24, -1.96), Size = new Vec3(0.86, 2.86, 0.22) }, layerReactor);
        AddRoot(new BoxElement { Material = "at_khaki", Position = new Vec3(0, 1.96, -1.94), Size = new Vec3(1.14, 1.18, 0.20), RotationDeg = new Vec3(-10, 0, 0) }, layerReactor);
        AddRoot(new BoxElement { Material = "at_steel", Position = new Vec3(0, 1.96, -2.06), Size = new Vec3(0.56, 0.12, 0.08), RotationDeg = new Vec3(-10, 0, 0) }, layerReactor);

        foreach (int side in new[] { -1, 1 })
        {
            // Twin Massive Recessed 8-Slat Fusion Reactor Heat-Sink Exhaust Bays (`atlas_reactor_grille.png`)!
            double exX = side * 1.26;
            AddRoot(new BoxElement { Material = "at_reactor", Position = new Vec3(exX, 3.68, -1.96), Size = new Vec3(1.24, 1.84, 0.16), RotationDeg = new Vec3(6, 0, 0) }, layerReactor);
            AddRoot(new BoxElement { Material = "at_slate",   Position = new Vec3(exX, 4.64, -1.92), Size = new Vec3(1.38, 0.16, 0.26), RotationDeg = new Vec3(6, 0, 0) }, layerReactor);
            AddRoot(new BoxElement { Material = "at_slate",   Position = new Vec3(exX, 2.72, -2.08), Size = new Vec3(1.38, 0.16, 0.26), RotationDeg = new Vec3(6, 0, 0) }, layerReactor);
            for (int s = 0; s < 8; s++)
            {
                double sy = 4.44 - s * 0.22;
                double sz = -2.04 - (s * 0.02);
                AddRoot(new BoxElement
                {
                    Material = (s % 2 == 0) ? "at_steel" : "at_gear",
                    Position = new Vec3(exX, sy, sz),
                    Size = new Vec3(1.16, 0.08, 0.18),
                    RotationDeg = new Vec3(-28, 0, 0)
                }, layerReactor);
            }

            // Twin Vertical Armored Reactor Coolant Accumulator Canisters flanking the exhaust stacks!
            AddRoot(new CylElement { Material = "at_gear",   Position = new Vec3(side * 2.26, 3.24, -1.78), Radius = 0.28, Length = 2.08, Segments = 18 }, layerReactor);
            AddRoot(new CylElement { Material = "at_bronze", Position = new Vec3(side * 2.26, 4.26, -1.78), Radius = 0.32, Length = 0.16, Segments = 18 }, layerReactor);
            AddRoot(new CylElement { Material = "at_bronze", Position = new Vec3(side * 2.26, 2.22, -1.78), Radius = 0.32, Length = 0.16, Segments = 18 }, layerReactor);
            AddRoot(new CylElement { Material = "at_steel",  Position = new Vec3(side * 2.26, 3.24, -1.78), Radius = 0.31, Length = 0.18, Segments = 18 }, layerReactor);

            // Braided Rear Hydraulic Power Conduit routing coolant canister -> waist drive pinion!
            AddSegmentedHose(
                el => AddRoot(el, layerReactor),
                [
                    new Vec3(side * 2.26, 2.12, -1.78),
                    new Vec3(side * 1.98, 1.42, -1.96),
                    new Vec3(side * 1.18, 0.86, -2.06),
                    new Vec3(side * 0.34, 0.56, -2.02)
                ],
                radius: 0.056);

            // Rear Dorsal Shoulder Recovery Shackles
            AddRoot(new BoxElement { Material = "at_steel", Position = new Vec3(side * 1.88, 5.02, -1.62), Size = new Vec3(0.12, 0.28, 0.44) }, layerReactor);
        }

        // =====================================================================
        // 9. RIGGING & WEAPON MUZZLE ANCHOR POINTS
        // =====================================================================
        AddRoot(new PtElement { Name = "waist_twist_pivot",   Position = Vec3.Zero }, layerGears);
        AddRoot(new PtElement { Name = "skull_head_center",   Position = new Vec3(0.0, 5.18, 0.86) }, layerSkull);
        AddRoot(new PtElement { Name = "lrm10_left_muzzle",   Position = new Vec3( 1.98, 3.84, 2.18) }, layerWeapons);
        AddRoot(new PtElement { Name = "lrm10_right_muzzle",  Position = new Vec3(-1.98, 3.84, 2.18) }, layerWeapons);
        AddRoot(new PtElement { Name = "srm6_left_muzzle",    Position = new Vec3( 2.48, 1.92, 2.38) }, layerWeapons);
        AddRoot(new PtElement { Name = "ac20_right_muzzle",   Position = new Vec3( acX,  acY,  3.70) }, layerWeapons);
        AddRoot(new PtElement { Name = "shoulder_pivot_left", Position = new Vec3( 3.28, 4.35, 0.18) }, layerGears);
        AddRoot(new PtElement { Name = "shoulder_pivot_right",Position = new Vec3(-3.28, 4.35, 0.18) }, layerGears);

        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# AS7-D ATLAS ASSAULT BATTLEMECH — MODERNIZED TORSO, SKULL HEAD & WEAPONS");
        sb.AppendLine("# Origin (0,0,0) = Waist-Twist Pivot (POS -0.0064 -2.97 -2.3335 in AtlasMW4)");
        sb.AppendLine("# Distinct LRM-10 x2 Upper Chest | Lower-Left SRM-6 Parallel to Right AC/20");
        sb.AppendLine("# Sculpted Bone-Titanium Death's-Head Skull, Dorsal Cowling & Waist Gear Train");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var line in doc.Lines)
        {
            if (line.Element is null) continue;
            string indent = line.SubmodelScope is not null ? "  " : "";
            sb.AppendLine(TdcadSerializer.SerializeElement(line.Element, indent: indent));
        }
        return (sb.ToString(), totalEls, gearEls, lrmEls, srmEls, skullEls);
    }

    /// <summary>
    /// Emits a sculpted, anatomical multi-ring armored skull cranium dome (wider parietal crown,
    /// tapering temples/cheeklines, flattened aggressive brow profile) with clean spherical UVs.
    /// </summary>
    private static void EmitSculptedSkullDome(
        Action<GeometryElement> emit, string mat,
        double rx, double ryTop, double ryBot, double rzFront, double rzBack,
        int latSegs, int lonSegs)
    {
        Vec3 PointAt(int lat, int lon)
        {
            // phi from 0 (top crown) to ~0.78*PI (base of skull cheekbones, leaving jaw recess open!)
            double phi = (lat / (double)latSegs) * (0.76 * System.Math.PI);
            double theta = (lon / (double)lonSegs) * 2.0 * System.Math.PI;
            double sp = System.Math.Sin(phi);
            double cp = System.Math.Cos(phi);
            double ct = System.Math.Cos(theta);
            double st = System.Math.Sin(theta);

            // Subtle anatomical skull shaping: slightly broader temples, flattened armored forehead face (+Z)
            double y = (cp >= 0) ? cp * ryTop : cp * ryBot;
            double zBase = (st >= 0) ? st * rzFront : st * rzBack;
            if (st > 0.45 && cp < 0.55 && cp > -0.35)
                zBase *= 0.94; // Flattened aggressive armored face plane
            double xBase = ct * rx;
            if (cp < 0)
                xBase *= (1.0 + cp * 0.24); // Taper smoothly down toward jawline!

            return new Vec3(xBase * sp, y, zBase * sp);
        }

        for (int lat = 0; lat < latSegs; lat++)
        {
            double v0 = lat / (double)latSegs;
            double v1 = (lat + 1) / (double)latSegs;
            for (int lon = 0; lon < lonSegs; lon++)
            {
                double u0 = lon / (double)lonSegs;
                double u1 = (lon + 1) / (double)lonSegs;
                int lonNext = (lon + 1) % lonSegs;

                Vec3 p00 = PointAt(lat, lon);
                Vec3 p01 = PointAt(lat, lonNext);
                Vec3 p10 = PointAt(lat + 1, lon);
                Vec3 p11 = PointAt(lat + 1, lonNext);

                if (lat == 0)
                {
                    emit(new TriElement
                    {
                        Material = mat,
                        P1 = p00, P2 = p11, P3 = p10,
                        HasExplicitUv = true,
                        Uv1 = new(u0, v0), Uv2 = new(u1, v1), Uv3 = new(u0, v1)
                    });
                }
                else
                {
                    emit(new QuadElement
                    {
                        Material = mat,
                        P1 = p00, P2 = p01, P3 = p11, P4 = p10,
                        HasExplicitUv = true,
                        Uv1 = new(u0, v0), Uv2 = new(u1, v0), Uv3 = new(u1, v1), Uv4 = new(u0, v1)
                    });
                }
            }
        }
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
                Material = "at_hose",
                Position = (a + b) * 0.5,
                Radius = radius,
                Length = len + radius * 0.8,
                Segments = 10,
                RotationDeg = rot
            });
            if (i > 0)
                emit(new CylElement { Material = "at_steel", Position = a, Radius = radius * 1.32, Length = radius * 1.4, Segments = 10, RotationDeg = rot });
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
