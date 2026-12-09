using System.Globalization;
using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record AtlasHipsBuildReport(
    string HipsPath,
    string TexturesDirectory,
    int NewTextureFilesGenerated,
    int TotalElements,
    int WaistTurntableElements,
    double PelvisWidthMeters,
    double LoweredKeelDepthMeters);

/// <summary>
/// Builds the high-resolution, concept-art metallic modernized pelvis &amp; waist assembly
/// (<c>AtlasMW4-Hips_Modernized.tdcad</c>) for the 100-ton <b>AS7-D Atlas Assault BattleMech</b>.
/// <para>
/// Heavily re-proportioned from the narrow original LEGO block to match the wide, predatory concept-art
/// BattleMech stance and deeply lowered pelvis/buttock counterweight silhouette:
/// <list type="bullet">
///   <item><b>Origin <c>(0, 0, 0)</c> locked dead-center on the pelvic hip-axis</b> (<c>POS -0.0064 -4.65 -2.3735</c> in <c>AtlasMW4.tdcad</c>) so both left/right hip receiver collars bolt 0.000 m flush onto <c>#atlas_hip_ball_socket</c> at <c>X = ±0.805 m</c></item>
///   <item><b>Articulated Waist-Twist Slewing Turntable (<c>#atlas_waist_turntable</c>):</b> 24-tooth forged ring gear, bronze thrust race, and textured bearing deck at <c>Y = +1.56..+1.70 m</c> locking cleanly into the torso bottom</item>
///   <item><b>Widened Segmented Waist Belt &amp; Sculpted Hip Tassets (~5.85 m wide):</b> Concept-art blue-slate central waist buckle flanked by beveled desert-khaki segmented waist armor blocks and hinged front/rear hip skirt plates spanning cleanly over the 5.075 m wide-stance legs</item>
///   <item><b>Deeply Lowered Armored Codpiece &amp; Rear Buttock Counterweight Keel (<c>Y = -2.72 m</c> / <c>Y_world = -7.37 m</c>):</b> Drops ~1.52 m deeper between the thighs than the original LEGO hips, flanked by concept-art curved 8-rib hip-drive drums, a 6-slat rear gyro cooling louver bay, rear pelvic hydraulic dampers, braided conduits, and bottom recovery tow-shackles</item>
/// </list>
/// </para>
/// </summary>
public static class AtlasHipsBuilder
{
    public const string HipsFileName = "AtlasMW4-Hips_Modernized.tdcad";

    /// <summary>Exact world mount in <c>AtlasMW4.tdcad</c> centered on the Atlas pelvic hip axis.</summary>
    public static readonly Vec3 HipsMountInAtlas = new(-0.0064, -4.6500, -2.3735);

    /// <summary>Local X half-spacing from pelvis center to Left/Right hip-ball centers (±1.3775 m).</summary>
    public const double HipBallHalfSpacingX = 1.3775;

    /// <summary>Local X position of Left/Right pelvis hip-socket receiver flange faces (±0.805 m).</summary>
    public const double HipFlangeHalfSpanX = 0.805;

    /// <summary>Local Y height of the waist-twist turntable top deck mating into Torso bottom (+1.68 m).</summary>
    public const double WaistTurntableTopY = 1.68;

    /// <summary>Local Y bottom of the deeply lowered codpiece &amp; buttock keel (-2.72 m; world Y = -7.37 m).</summary>
    public const double LoweredKeelBottomY = -2.72;

    public static AtlasHipsBuildReport BuildStandaloneHips(string atlasModelDir, bool updateRootAtlas = true)
    {
        Directory.CreateDirectory(atlasModelDir);
        string texDir = Path.Combine(atlasModelDir, "textures");
        int newTex = IndustrialTextureGenerator.GenerateAtlasHipsTextures(texDir);

        string outPath = Path.Combine(atlasModelDir, HipsFileName);
        var (src, totalEls, turntableEls) = BuildHipsTdcad();
        File.WriteAllText(outPath, src, Encoding.UTF8);

        if (updateRootAtlas)
            UpdateRootAtlasHipsRef(Path.Combine(atlasModelDir, "AtlasMW4.tdcad"));

        return new AtlasHipsBuildReport(
            outPath,
            texDir,
            newTex,
            totalEls,
            turntableEls,
            PelvisWidthMeters: 5.90,
            LoweredKeelDepthMeters: WaistTurntableTopY - LoweredKeelBottomY);
    }

    private static void UpdateRootAtlasHipsRef(string rootPath)
    {
        if (!File.Exists(rootPath)) return;
        var lines = File.ReadAllLines(rootPath);
        var outLines = new List<string>(lines.Length);

        foreach (string raw in lines)
        {
            if (raw.Contains("REF AtlasMW4-Hips.tdcad ", StringComparison.OrdinalIgnoreCase) ||
                raw.Contains($"REF {HipsFileName} ", StringComparison.OrdinalIgnoreCase))
            {
                outLines.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "REF {0} POS {1:0.####} {2:0.####} {3:0.####} LAYER atlasmw4_hips",
                    HipsFileName, HipsMountInAtlas.X, HipsMountInAtlas.Y, HipsMountInAtlas.Z));
                continue;
            }
            outLines.Add(raw);
        }

        File.WriteAllText(rootPath, string.Join(Environment.NewLine, outLines) + Environment.NewLine, Encoding.UTF8);
    }

    private static (string Source, int TotalElements, int WaistTurntableElements) BuildHipsTdcad()
    {
        const string layerArmor   = "atlas_hips_armor";
        const string layerWaist   = "atlas_hips_waist";
        const string layerKeel    = "atlas_hips_keel";
        const string layerMech    = "atlas_hips_mech";

        var doc = new TdcadDocument { Unit = "meters" };
        void AddMat(string name, Color4 col, float rough, float metal, float emissive = 0f, string? tex = null)
        {
            var m = new MaterialDef { Name = name, Color = col, Roughness = rough, Metallic = metal, Emissive = emissive, TexturePath = tex };
            doc.Materials[name] = m;
            doc.Lines.Add(new DocumentLine { Element = m });
        }

        // Cohesive Concept-Art Metallic AS7-D Atlas PBR Palette (matches Foot, LowerLeg & UpperLegs!)
        AddMat("ah_khaki",     new Color4(0.98f, 0.97f, 0.95f, 1f), 0.44f, 0.54f, 0f, "textures/atlas_armor_khaki.png");
        AddMat("ah_umber",     new Color4(0.96f, 0.95f, 0.93f, 1f), 0.50f, 0.50f, 0f, "textures/atlas_armor_umber.png");
        AddMat("ah_slate",     new Color4(0.96f, 0.97f, 0.99f, 1f), 0.40f, 0.68f, 0f, "textures/atlas_armor_slate.png");
        AddMat("ah_gear",      new Color4(0.96f, 0.96f, 0.98f, 1f), 0.34f, 0.84f, 0f, "textures/atlas_mech_gear_steel.png");
        AddMat("ah_hip",       new Color4(0.98f, 0.97f, 0.95f, 1f), 0.45f, 0.54f, 0f, "textures/atlas_hip_armor.png");
        AddMat("ah_codpiece",  new Color4(0.97f, 0.96f, 0.94f, 1f), 0.46f, 0.56f, 0f, "textures/atlas_pelvis_codpiece.png");
        AddMat("ah_turntable", new Color4(0.96f, 0.97f, 0.99f, 1f), 0.32f, 0.86f, 0f, "textures/atlas_waist_turntable.png");
        AddMat("ah_louver",    new Color4(0.96f, 0.96f, 0.98f, 1f), 0.42f, 0.72f, 0f, "textures/atlas_shin_louver.png");

        // Machined Metals, Hydraulic Chrome, Bronze Bushings & Dark Internal Myomer Steel
        AddMat("ah_steel",     new Color4(0.42f, 0.44f, 0.48f, 1f), 0.28f, 0.88f);
        AddMat("ah_iron",      new Color4(0.19f, 0.20f, 0.22f, 1f), 0.46f, 0.80f);
        AddMat("ah_chrome",    new Color4(0.86f, 0.88f, 0.92f, 1f), 0.12f, 0.96f);
        AddMat("ah_bronze",    new Color4(0.66f, 0.48f, 0.27f, 1f), 0.28f, 0.88f);
        AddMat("ah_hose",      new Color4(0.14f, 0.14f, 0.16f, 1f), 0.72f, 0.35f);

        foreach (string l in new[] { layerArmor, layerWaist, layerKeel, layerMech })
        {
            doc.Layers[l] = new LayerDef { Name = l };
            doc.Lines.Add(new DocumentLine { Element = doc.Layers[l] });
        }

        int totalEls = 0, turntableEls = 0;
        void AddRoot(GeometryElement el, string layer = layerArmor)
        {
            el.Layer = layer;
            doc.Lines.Add(new DocumentLine { Element = el });
            totalEls++;
        }

        // =====================================================================
        // 1. ARTICULATED WAIST-TWIST SLEWING TURNTABLE (#atlas_waist_turntable)
        //    Rotates cleanly around Y for 360-deg torso twist!
        //    Sits at Y = +1.56 (top deck at +1.70 locking into Torso bottom +1.65)
        // =====================================================================
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "atlas_waist_turntable" } });
        void AddTurntable(GeometryElement el)
        {
            el.Layer = layerWaist;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "atlas_waist_turntable" });
            turntableEls++;
        }

        AddTurntable(new CylElement { Material = "ah_gear",   Position = new Vec3(0,  0.00, 0), Radius = 1.48, Length = 0.24, Segments = 32 });
        AddTurntable(new CylElement { Material = "ah_bronze", Position = new Vec3(0,  0.08, 0), Radius = 1.26, Length = 0.14, Segments = 28 });
        AddTurntable(new CylElement { Material = "ah_iron",   Position = new Vec3(0, -0.06, 0), Radius = 1.56, Length = 0.10, Segments = 32 });
        AddTurntable(new CylElement { Material = "ah_steel",  Position = new Vec3(0,  0.14, 0), Radius = 0.78, Length = 0.16, Segments = 20 });
        AddTurntable(new CylElement { Material = "ah_chrome", Position = new Vec3(0,  0.19, 0), Radius = 0.34, Length = 0.10, Segments = 14 });

        // Textured concentric slewing ring gear top deck (`atlas_waist_turntable.png`)
        EmitTexturedDiscY(AddTurntable, "ah_turntable", y: 0.128, radius: 1.44, segs: 28, facePosY: true);

        // 24 Forged Slewing Ring-Gear Teeth around the outer turntable perimeter!
        for (int t = 0; t < 24; t++)
        {
            double deg = t * 15.0;
            double rad = deg * System.Math.PI / 180.0;
            AddTurntable(new BoxElement
            {
                Material = (t % 2 == 0) ? "ah_steel" : "ah_gear",
                Position = new Vec3(System.Math.Sin(rad) * 1.52, 0.00, System.Math.Cos(rad) * 1.52),
                Size = new Vec3(0.11, 0.20, 0.12),
                RotationDeg = new Vec3(0, deg, 0)
            });
        }

        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        AddRoot(new RefElement { Target = "#atlas_waist_turntable", Position = new Vec3(0, 1.55, 0.04) }, layerWaist);

        // =====================================================================
        // 2. WIDENED SEGMENTED WAIST ARMOR BELT (Concept Art Signature!)
        //    Spans W = 5.65 m (X = -2.82..+2.82) with iconic central blue-slate
        //    waist buckle block + 6 beveled weathered desert-khaki belt blocks!
        // =====================================================================
        // Forged dark gunmetal inner waist-belt torsion chassis ring + weathered beveled top deck armor
        AddRoot(new BoxElement { Material = "ah_iron",  Position = new Vec3(0, 1.18, 0.02), Size = new Vec3(5.12, 0.60, 2.44) }, layerWaist);
        AddRoot(new BoxElement { Material = "ah_slate", Position = new Vec3(0, 1.48, 0.02), Size = new Vec3(5.06, 0.10, 2.38) }, layerWaist);
        AddRoot(new BoxElement { Material = "ah_hip",   Position = new Vec3(0, 1.52, 0.02), Size = new Vec3(4.82, 0.06, 2.18) }, layerWaist);
        AddRoot(new BoxElement { Material = "ah_steel", Position = new Vec3(0, 0.88, 0.02), Size = new Vec3(5.18, 0.10, 2.52) }, layerWaist);

        // Iconic Concept-Art Central Blue-Slate Front Waist Buckle Block
        AddRoot(new BoxElement { Material = "ah_slate", Position = new Vec3(0, 1.20, 1.38), Size = new Vec3(1.16, 0.56, 0.36) }, layerWaist);
        AddRoot(new BoxElement { Material = "ah_steel", Position = new Vec3(0, 1.20, 1.57), Size = new Vec3(0.86, 0.36, 0.08) }, layerWaist);
        foreach (int bSide in new[] { -1, 1 })
        {
            AddRoot(new CylElement { Material = "ah_chrome", Position = new Vec3(bSide * 0.44, 1.34, 1.58), Radius = 0.036, Length = 0.06, Segments = 6, RotationDeg = new Vec3(90, 0, 0) }, layerWaist);
            AddRoot(new CylElement { Material = "ah_chrome", Position = new Vec3(bSide * 0.44, 1.06, 1.58), Radius = 0.036, Length = 0.06, Segments = 6, RotationDeg = new Vec3(90, 0, 0) }, layerWaist);
        }

        // Flanking Segmented Weathered Desert-Khaki Waist Belt Armor Blocks (Left & Right, Front/Corner/Side/Rear!)
        foreach (int side in new[] { -1, 1 })
        {
            // Front inner waist block
            AddRoot(new BoxElement
            {
                Material = "ah_hip",
                Position = new Vec3(side * 1.34, 1.20, 1.34),
                Size = new Vec3(1.26, 0.54, 0.34),
                RotationDeg = new Vec3(0, -side * 5, 0)
            }, layerWaist);
            // Front-outer chamfered waist corner bolster (widens out cleanly above hip joints!)
            AddRoot(new BoxElement
            {
                Material = "ah_hip",
                Position = new Vec3(side * 2.42, 1.20, 1.04),
                Size = new Vec3(1.06, 0.56, 0.44),
                RotationDeg = new Vec3(0, -side * 28, 0)
            }, layerWaist);
            // Wide Outer Lateral Waist Bolster Guard (X = ±2.82 m, framing wide-stance hip crown!)
            AddRoot(new BoxElement
            {
                Material = "ah_hip",
                Position = new Vec3(side * 2.78, 1.18, 0.02),
                Size = new Vec3(0.38, 0.60, 1.72),
                RotationDeg = new Vec3(0, 0, side * 8)
            }, layerWaist);
            AddRoot(new BoxElement
            {
                Material = "ah_slate",
                Position = new Vec3(side * 2.94, 1.18, 0.02),
                Size = new Vec3(0.10, 0.34, 1.24),
                RotationDeg = new Vec3(0, 0, side * 8)
            }, layerWaist);
            // Rear-outer chamfered waist corner bolster
            AddRoot(new BoxElement
            {
                Material = "ah_hip",
                Position = new Vec3(side * 2.38, 1.20, -1.04),
                Size = new Vec3(1.04, 0.56, 0.44),
                RotationDeg = new Vec3(0, side * 28, 0)
            }, layerWaist);
            // Rear inner waist block
            AddRoot(new BoxElement
            {
                Material = "ah_hip",
                Position = new Vec3(side * 1.24, 1.20, -1.32),
                Size = new Vec3(1.24, 0.54, 0.34),
                RotationDeg = new Vec3(0, side * 5, 0)
            }, layerWaist);

            // Forged vertical armor articulation hinge pins between waist blocks
            AddRoot(new CylElement { Material = "ah_bronze", Position = new Vec3(side * 0.66, 1.20,  1.42), Radius = 0.07, Length = 0.52, Segments = 10 }, layerWaist);
            AddRoot(new CylElement { Material = "ah_bronze", Position = new Vec3(side * 1.98, 1.20,  1.26), Radius = 0.07, Length = 0.52, Segments = 10 }, layerWaist);
            AddRoot(new CylElement { Material = "ah_bronze", Position = new Vec3(side * 1.92, 1.20, -1.24), Radius = 0.07, Length = 0.52, Segments = 10 }, layerWaist);
        }
        // Central rear waist armored spinal latch block
        AddRoot(new BoxElement { Material = "ah_slate", Position = new Vec3(0, 1.20, -1.38), Size = new Vec3(1.06, 0.56, 0.34) }, layerWaist);

        // =====================================================================
        // 3. CENTRAL FORGED PELVIC CORE & TWIN HIP-SOCKET RECEIVER COLLARS
        //    Bolts 0.000 m flush onto #atlas_hip_ball_socket flanges at X = ±0.805!
        // =====================================================================
        // Massive central forged-steel pelvic drive gearbox block
        AddRoot(new BoxElement { Material = "ah_iron",  Position = new Vec3(0, -0.35, -0.08), Size = new Vec3(1.54, 2.25, 2.10) }, layerMech);
        AddRoot(new BoxElement { Material = "ah_gear",  Position = new Vec3(0,  0.00,  0.00), Size = new Vec3(1.62, 1.56, 1.88) }, layerMech);
        // Heavy continuous transverse forged steel hip main-axle beam spanning Left <-> Right sockets!
        AddRoot(new CylElement { Material = "ah_steel", Position = new Vec3(0,  0.00,  0.00), Radius = 0.54, Length = 1.64, Segments = 24, RotationDeg = new Vec3(0, 0, 90) }, layerMech);

        foreach (int side in new[] { -1, 1 })
        {
            double fx = side * HipFlangeHalfSpanX;
            // Heavy machined circular pelvis hip-socket receiver collar mating flush to UpperLeg flange!
            AddRoot(new CylElement { Material = "ah_gear",   Position = new Vec3(fx - side * 0.08, 0, 0), Radius = 0.80, Length = 0.16, Segments = 24, RotationDeg = new Vec3(0, 0, 90) }, layerMech);
            AddRoot(new CylElement { Material = "ah_bronze", Position = new Vec3(fx - side * 0.18, 0, 0), Radius = 0.83, Length = 0.08, Segments = 24, RotationDeg = new Vec3(0, 0, 90) }, layerMech);

            // 8 radial heavy gusset lugs + chrome mounting bolts locking receiver collar to pelvic core
            for (int k = 0; k < 8; k++)
            {
                double rad = k * 45.0 * System.Math.PI / 180.0;
                double gy = System.Math.Sin(rad) * 0.74;
                double gz = System.Math.Cos(rad) * 0.74;
                AddRoot(new CylElement
                {
                    Material = "ah_chrome",
                    Position = new Vec3(fx - side * 0.10, gy, gz),
                    Radius = 0.036,
                    Length = 0.22,
                    Segments = 6,
                    RotationDeg = new Vec3(0, 0, 90)
                }, layerMech);
            }

            // CONCEPT-ART SIGNATURE: Curved Ribbed Mechanical Pelvic Drum Flanking the Codpiece!
            // Sweeps down from hip-axle (Y = -0.15) to deep groin keel (Y = -2.20) at X = ±0.72..±1.02!
            AddRoot(new CylElement
            {
                Material = "ah_iron",
                Position = new Vec3(side * 0.78, -1.12, -0.12),
                Radius = 0.92,
                Length = 0.36,
                Segments = 20,
                RotationDeg = new Vec3(0, 0, 90)
            }, layerMech);
            AddRoot(new CylElement
            {
                Material = "ah_gear",
                Position = new Vec3(side * 0.92, -1.12, -0.12),
                Radius = 0.76,
                Length = 0.16,
                Segments = 20,
                RotationDeg = new Vec3(0, 0, 90)
            }, layerMech);
            // Machined central bronze hub boss, chrome center cap & 6 radial reinforcement spokes on drum face!
            AddRoot(new CylElement { Material = "ah_bronze", Position = new Vec3(side * 1.00, -1.12, -0.12), Radius = 0.36, Length = 0.08, Segments = 18, RotationDeg = new Vec3(0, 0, 90) }, layerMech);
            AddRoot(new CylElement { Material = "ah_steel",  Position = new Vec3(side * 1.04, -1.12, -0.12), Radius = 0.20, Length = 0.06, Segments = 12, RotationDeg = new Vec3(0, 0, 90) }, layerMech);
            AddRoot(new CylElement { Material = "ah_chrome", Position = new Vec3(side * 1.07, -1.12, -0.12), Radius = 0.09, Length = 0.04, Segments = 6,  RotationDeg = new Vec3(0, 0, 90) }, layerMech);
            for (int sp = 0; sp < 6; sp++)
            {
                double spDeg = sp * 60.0;
                double spRad = spDeg * System.Math.PI / 180.0;
                AddRoot(new BoxElement
                {
                    Material = "ah_steel",
                    Position = new Vec3(side * 1.00, -1.12 + System.Math.Sin(spRad) * 0.52, -0.12 + System.Math.Cos(spRad) * 0.52),
                    Size = new Vec3(0.06, 0.09, 0.42),
                    RotationDeg = new Vec3(spDeg, 0, 0)
                }, layerMech);
            }

            // 7 radiating forged-steel structural ribs arcing around the lower front/bottom of each pelvic drum!
            for (int r = 0; r < 7; r++)
            {
                double angDeg = -25.0 + r * 22.0; // Sweeps from forward-mid down to bottom-aft
                double angRad = angDeg * System.Math.PI / 180.0;
                double ry = -1.12 - System.Math.Sin(angRad) * 0.96;
                double rz = -0.12 + System.Math.Cos(angRad) * 0.96;
                AddRoot(new BoxElement
                {
                    Material = (r % 2 == 0) ? "ah_steel" : "ah_bronze",
                    Position = new Vec3(side * 0.82, ry, rz),
                    Size = new Vec3(0.32, 0.08, 0.18),
                    RotationDeg = new Vec3(angDeg, 0, 0)
                }, layerMech);
            }

            // Heavy internal pelvic suspension damper bracing lower keel -> hip socket housing!
            AddHydraulicPiston(
                el => AddRoot(el, layerMech),
                new Vec3(side * 0.56, -2.30, -0.05),
                new Vec3(side * 0.88, -0.58, -0.30),
                barrelRadius: 0.095, rodRadius: 0.056, barrelFraction: 0.55);
        }

        // =====================================================================
        // 4. WIDENED SCULPTED FRONT & REAR HIP-TASSET SKIRT ARMOR
        //    Replaces flat LEGO checkerboard flaps with angled, hinged heavy
        //    weathered desert-khaki metallic BattleMech tassets spanning ~5.8 m!
        // =====================================================================
        foreach (int side in new[] { -1, 1 })
        {
            // 4a. Front Angled Hip Tasset Skirt Plate (cleanly frames top of widened X-braced thigh!)
            AddRoot(new BoxElement
            {
                Material = "ah_hip",
                Position = new Vec3(side * 1.88, 0.52, 1.46),
                Size = new Vec3(1.68, 0.78, 0.24),
                RotationDeg = new Vec3(-12, -side * 10, side * 6)
            }, layerArmor);
            // Outer chamfered corner wrap seamlessly continuing front tasset into outer bolster
            AddRoot(new BoxElement
            {
                Material = "ah_hip",
                Position = new Vec3(side * 2.66, 0.62, 1.24),
                Size = new Vec3(0.46, 0.62, 0.22),
                RotationDeg = new Vec3(-10, -side * 36, side * 6)
            }, layerArmor);
            // Raised vertical slate stiffener strap & forged hinge knuckles on front tasset
            AddRoot(new BoxElement
            {
                Material = "ah_slate",
                Position = new Vec3(side * 1.88, 0.52, 1.60),
                Size = new Vec3(0.18, 0.72, 0.08),
                RotationDeg = new Vec3(-12, -side * 10, side * 6)
            }, layerArmor);
            AddRoot(new BoxElement
            {
                Material = "ah_steel",
                Position = new Vec3(side * 1.88, 0.16, 1.54),
                Size = new Vec3(1.56, 0.09, 0.09),
                RotationDeg = new Vec3(-12, -side * 10, side * 6)
            }, layerArmor);
            foreach (double hx in new[] { 1.38, 2.34 })
            {
                AddRoot(new CylElement
                {
                    Material = "ah_bronze",
                    Position = new Vec3(side * hx, 0.90, 1.40),
                    Radius = 0.082,
                    Length = 0.26,
                    Segments = 12,
                    RotationDeg = new Vec3(0, 0, 90)
                }, layerMech);
            }

            // 4b. Rear Angled Hip Tasset Skirt Plate (mirrors wide BattleMech silhouette in rear!)
            AddRoot(new BoxElement
            {
                Material = "ah_hip",
                Position = new Vec3(side * 1.90, 0.50, -1.46),
                Size = new Vec3(1.66, 0.80, 0.24),
                RotationDeg = new Vec3(14, side * 12, side * 6)
            }, layerArmor);
            AddRoot(new BoxElement
            {
                Material = "ah_hip",
                Position = new Vec3(side * 2.66, 0.60, -1.24),
                Size = new Vec3(0.46, 0.64, 0.22),
                RotationDeg = new Vec3(12, side * 36, side * 6)
            }, layerArmor);
            AddRoot(new BoxElement
            {
                Material = "ah_slate",
                Position = new Vec3(side * 1.90, 0.50, -1.60),
                Size = new Vec3(0.20, 0.74, 0.08),
                RotationDeg = new Vec3(14, side * 12, side * 6)
            }, layerArmor);
            foreach (double hx in new[] { 1.40, 2.36 })
            {
                AddRoot(new CylElement
                {
                    Material = "ah_bronze",
                    Position = new Vec3(side * hx, 0.90, -1.40),
                    Radius = 0.082,
                    Length = 0.26,
                    Segments = 12,
                    RotationDeg = new Vec3(0, 0, 90)
                }, layerMech);
            }
        }

        // =====================================================================
        // 5. DEEPLY LOWERED FRONT ARMORED CODPIECE PROW (Y = +0.92 .. -2.72!)
        //    Drops 1.52 m deeper between the thighs straight from concept art!
        // =====================================================================
        // Upper proud beveled khaki codpiece cap block right beneath waist buckle
        AddRoot(new BoxElement
        {
            Material = "ah_hip",
            Position = new Vec3(0, 0.50, 1.50),
            Size = new Vec3(1.28, 0.74, 0.52),
            RotationDeg = new Vec3(-6, 0, 0)
        }, layerKeel);
        AddRoot(new BoxElement
        {
            Material = "ah_slate",
            Position = new Vec3(0, 0.84, 1.56),
            Size = new Vec3(1.12, 0.14, 0.36),
            RotationDeg = new Vec3(-16, 0, 0)
        }, layerKeel);

        // Main sweeping lowered codpiece prow (`atlas_pelvis_codpiece.png`, tucked flush under upper cap!)
        AddRoot(new BoxElement
        {
            Material = "ah_codpiece",
            Position = new Vec3(0, -1.04, 1.22),
            Size = new Vec3(1.04, 2.16, 0.50),
            RotationDeg = new Vec3(12, 0, 0)
        }, layerKeel);
        // Proud central vertical beveled khaki-steel armor ridge running down the codpiece spine
        AddRoot(new BoxElement
        {
            Material = "ah_khaki",
            Position = new Vec3(0, -1.04, 1.48),
            Size = new Vec3(0.46, 2.02, 0.14),
            RotationDeg = new Vec3(12, 0, 0)
        }, layerKeel);
        AddRoot(new BoxElement
        {
            Material = "ah_slate",
            Position = new Vec3(0, -1.04, 1.56),
            Size = new Vec3(0.16, 1.92, 0.06),
            RotationDeg = new Vec3(12, 0, 0)
        }, layerKeel);

        // Twin chamfered mud-scuffed bronze-umber codpiece cheek guards flanking the spine cleanly
        foreach (int side in new[] { -1, 1 })
        {
            AddRoot(new BoxElement
            {
                Material = "ah_umber",
                Position = new Vec3(side * 0.54, -1.12, 1.00),
                Size = new Vec3(0.26, 2.02, 0.60),
                RotationDeg = new Vec3(12, side * 18, -side * 5)
            }, layerKeel);
            AddRoot(new BoxElement
            {
                Material = "ah_steel",
                Position = new Vec3(side * 0.40, -1.04, 1.44),
                Size = new Vec3(0.10, 1.94, 0.10),
                RotationDeg = new Vec3(12, 0, 0)
            }, layerKeel);
        }

        // Deeply Lowered Tapered Under-Keel Skid Plate & Dual Battlefield Tow Shackles (Y = -2.30 .. -2.72!)
        AddRoot(new BoxElement
        {
            Material = "ah_umber",
            Position = new Vec3(0, -2.26, 0.72),
            Size = new Vec3(0.94, 0.62, 0.78),
            RotationDeg = new Vec3(36, 0, 0)
        }, layerKeel);
        AddRoot(new BoxElement
        {
            Material = "ah_slate",
            Position = new Vec3(0, -2.56, -0.18),
            Size = new Vec3(1.16, 0.28, 2.06)
        }, layerKeel);
        AddRoot(new BoxElement
        {
            Material = "ah_iron",
            Position = new Vec3(0, -2.40, -0.12),
            Size = new Vec3(1.26, 0.42, 1.96)
        }, layerKeel);
        // Twin forged steel under-keel recovery tow-shackle bars (front & rear!)
        foreach (int side in new[] { -1, 1 })
        {
            AddRoot(new BoxElement { Material = "ah_steel", Position = new Vec3(side * 0.36, -2.66,  0.66), Size = new Vec3(0.10, 0.18, 0.24) }, layerMech);
            AddRoot(new BoxElement { Material = "ah_steel", Position = new Vec3(side * 0.36, -2.66, -1.04), Size = new Vec3(0.10, 0.18, 0.24) }, layerMech);
        }
        AddRoot(new CylElement { Material = "ah_chrome", Position = new Vec3(0, -2.70,  0.74), Radius = 0.048, Length = 0.82, Segments = 10, RotationDeg = new Vec3(0, 0, 90) }, layerMech);
        AddRoot(new CylElement { Material = "ah_chrome", Position = new Vec3(0, -2.70, -1.12), Radius = 0.048, Length = 0.82, Segments = 10, RotationDeg = new Vec3(0, 0, 90) }, layerMech);

        // =====================================================================
        // 6. LOWERED HEAVY FACETED REAR BUTTOCK & GYRO COUNTERWEIGHT BUSTLE (-Z)
        //    Deeply lowered down to Y = -2.65 m (Y_world = -7.30 m), projecting
        //    confidently aft to Z = -2.14 m with sculpted gluteal armor cheeks,
        //    6-slat gyro/hydraulic radiator louvers, dampers & braided conduits!
        // =====================================================================
        // Structural forged rear bustle core block (Y = +0.55 down to -2.42)
        AddRoot(new BoxElement { Material = "ah_iron",  Position = new Vec3(0, -0.92, -1.26), Size = new Vec3(1.76, 2.78, 1.02) }, layerKeel);
        // Upper rear khaki beveled pelvic deck hood
        AddRoot(new BoxElement
        {
            Material = "ah_hip",
            Position = new Vec3(0, 0.42, -1.52),
            Size = new Vec3(2.12, 0.88, 0.56),
            RotationDeg = new Vec3(16, 0, 0)
        }, layerKeel);

        // Twin Sculpted Lowered Rear Buttock / Counterweight Armor Cheeks (Left & Right, khaki upper -> umber lower!)
        foreach (int side in new[] { -1, 1 })
        {
            // Upper rear cheek facet (weathered desert-khaki)
            AddRoot(new BoxElement
            {
                Material = "ah_hip",
                Position = new Vec3(side * 0.72, -0.58, -1.68),
                Size = new Vec3(0.84, 1.38, 0.44),
                RotationDeg = new Vec3(8, -side * 16, -side * 4)
            }, layerKeel);
            // Lower rear buttock counterweight facet (mud-scuffed bronze-umber sweeping deeply down!)
            AddRoot(new BoxElement
            {
                Material = "ah_umber",
                Position = new Vec3(side * 0.64, -1.82, -1.64),
                Size = new Vec3(0.76, 1.24, 0.52),
                RotationDeg = new Vec3(-16, -side * 16, side * 6)
            }, layerKeel);
            // Outer-aft chamfered slate-steel protective side cheek bumper
            AddRoot(new BoxElement
            {
                Material = "ah_slate",
                Position = new Vec3(side * 1.04, -1.18, -1.44),
                Size = new Vec3(0.22, 1.98, 0.46),
                RotationDeg = new Vec3(-4, -side * 28, side * 5)
            }, layerKeel);
            // Two flush-angled steel armor reinforcement straps matching upper (+8 deg) & lower (-16 deg) rear cheeks!
            AddRoot(new BoxElement
            {
                Material = "ah_steel",
                Position = new Vec3(side * 0.74, -0.60, -1.91),
                Size = new Vec3(0.13, 1.12, 0.08),
                RotationDeg = new Vec3(8, -side * 16, -side * 4)
            }, layerKeel);
            AddRoot(new BoxElement
            {
                Material = "ah_steel",
                Position = new Vec3(side * 0.66, -1.80, -1.91),
                Size = new Vec3(0.13, 1.04, 0.08),
                RotationDeg = new Vec3(-16, -side * 16, side * 6)
            }, layerKeel);

            // Exposed Rear Pelvic Shock-Absorber Hydraulic Strut bracing lower buttock -> hip drive flange!
            AddHydraulicPiston(
                el => AddRoot(el, layerMech),
                new Vec3(side * 0.78, -2.26, -1.48),
                new Vec3(side * 1.06, -0.32, -0.78),
                barrelRadius: 0.092, rodRadius: 0.054, barrelFraction: 0.54);

            // Curved Armored Braided Hydraulic Flex-Hose routing from central rear gyro block -> hip joint!
            AddSegmentedHose(
                el => AddRoot(el, layerMech),
                [
                    new Vec3(side * 0.36, -0.78, -1.88),
                    new Vec3(side * 0.86, -0.58, -1.82),
                    new Vec3(side * 1.18, -0.26, -1.24),
                    new Vec3(side * 1.04, -0.06, -0.62)
                ],
                radius: 0.052);
        }

        // Central Rear 6-Slat Gyro & Hydraulic Radiator Exhaust Louver Bay (`atlas_shin_louver.png` + 6 physical slats!)
        AddRoot(new BoxElement { Material = "ah_louver", Position = new Vec3(0, -1.18, -1.84), Size = new Vec3(0.84, 1.66, 0.14) }, layerKeel);
        AddRoot(new BoxElement { Material = "ah_slate",  Position = new Vec3(0, -0.32, -1.88), Size = new Vec3(0.96, 0.12, 0.18) }, layerKeel);
        AddRoot(new BoxElement { Material = "ah_slate",  Position = new Vec3(0, -2.04, -1.88), Size = new Vec3(0.96, 0.12, 0.18) }, layerKeel);
        foreach (int side in new[] { -1, 1 })
        {
            AddRoot(new BoxElement { Material = "ah_slate", Position = new Vec3(side * 0.45, -1.18, -1.88), Size = new Vec3(0.10, 1.76, 0.18) }, layerKeel);
        }
        for (int v = 0; v < 6; v++)
        {
            double vy = -0.56 - v * 0.25;
            AddRoot(new BoxElement
            {
                Material = (v % 2 == 0) ? "ah_steel" : "ah_gear",
                Position = new Vec3(0, vy, -1.94),
                Size = new Vec3(0.78, 0.09, 0.16),
                RotationDeg = new Vec3(-28, 0, 0)
            }, layerMech);
        }

        // Lower Rear Buttock Under-Slope Armored Plate closing into bottom skid keel
        AddRoot(new BoxElement
        {
            Material = "ah_codpiece",
            Position = new Vec3(0, -2.30, -1.36),
            Size = new Vec3(1.24, 0.62, 0.68),
            RotationDeg = new Vec3(-34, 0, 0)
        }, layerKeel);

        // =====================================================================
        // 7. RIGGING & ARTICULATION ANCHOR POINTS
        // =====================================================================
        AddRoot(new PtElement { Name = "pelvis_center",        Position = Vec3.Zero }, layerMech);
        AddRoot(new PtElement { Name = "waist_twist_pivot",    Position = new Vec3(0, WaistTurntableTopY, 0.04) }, layerWaist);
        AddRoot(new PtElement { Name = "hip_socket_left",      Position = new Vec3( HipBallHalfSpacingX, 0, 0) }, layerMech);
        AddRoot(new PtElement { Name = "hip_socket_right",     Position = new Vec3(-HipBallHalfSpacingX, 0, 0) }, layerMech);
        AddRoot(new PtElement { Name = "codpiece_keel_bottom", Position = new Vec3(0, LoweredKeelBottomY, 0) }, layerKeel);

        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# AS7-D ATLAS ASSAULT BATTLEMECH — MODERNIZED WIDENED PELVIS, HIPS & WAIST");
        sb.AppendLine("# Origin (0,0,0) = Pelvic Hip-Axis Center | Waist Turntable Top = +1.68 m");
        sb.AppendLine("# Lowered Armored Codpiece & Buttock Keel = -2.72 m (World Y = -7.37 m)");
        sb.AppendLine("# Concept-Art Weathered Metallic Khaki / Bronze-Umber / Slate-Steel PBR Suite");
        sb.AppendLine("# Rigging: Rotate #atlas_waist_turntable around Y for 360-deg Torso Twist!");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var line in doc.Lines)
        {
            if (line.Element is null) continue;
            string indent = line.SubmodelScope is not null ? "  " : "";
            sb.AppendLine(TdcadSerializer.SerializeElement(line.Element, indent: indent));
        }
        return (sb.ToString(), totalEls, turntableEls);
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

        emit(new CylElement { Material = "ah_gear",   Position = barrelMid, Radius = barrelRadius,        Length = barrelLen, Segments = 14, RotationDeg = rot });
        emit(new CylElement { Material = "ah_bronze", Position = collarPos, Radius = barrelRadius * 1.18, Length = 0.09,      Segments = 14, RotationDeg = rot });
        emit(new CylElement { Material = "ah_chrome", Position = rodMid,    Radius = rodRadius,           Length = rodLen,    Segments = 12, RotationDeg = rot });
        emit(new CylElement { Material = "ah_bronze", Position = start,     Radius = barrelRadius * 1.08, Length = barrelRadius * 2.0, Segments = 10, RotationDeg = new Vec3(0, 0, 90) });
        emit(new CylElement { Material = "ah_bronze", Position = end,       Radius = barrelRadius * 0.94, Length = barrelRadius * 1.8, Segments = 10, RotationDeg = new Vec3(0, 0, 90) });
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
                Material = "ah_hose",
                Position = (a + b) * 0.5,
                Radius = radius,
                Length = len + radius * 0.8,
                Segments = 10,
                RotationDeg = rot
            });
            if (i > 0)
                emit(new CylElement { Material = "ah_steel", Position = a, Radius = radius * 1.32, Length = radius * 1.4, Segments = 10, RotationDeg = rot });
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

    private static void EmitTexturedDiscY(Action<GeometryElement> emit, string mat, double y, double radius, int segs, bool facePosY)
    {
        Vec3 center = new(0, y, 0);
        Vec2 uvCenter = new(0.5, 0.5);
        for (int i = 0; i < segs; i++)
        {
            double a0 = (i / (double)segs) * 2.0 * System.Math.PI;
            double a1 = ((i + 1) / (double)segs) * 2.0 * System.Math.PI;
            double c0 = System.Math.Cos(a0), s0 = System.Math.Sin(a0);
            double c1 = System.Math.Cos(a1), s1 = System.Math.Sin(a1);

            Vec3 p0 = new(s0 * radius, y, c0 * radius);
            Vec3 p1 = new(s1 * radius, y, c1 * radius);
            Vec2 uv0 = new(0.5 + s0 * 0.49, 0.5 + c0 * 0.49);
            Vec2 uv1 = new(0.5 + s1 * 0.49, 0.5 + c1 * 0.49);

            emit(new TriElement
            {
                Material = mat,
                P1 = center,
                P2 = facePosY ? p0 : p1,
                P3 = facePosY ? p1 : p0,
                HasExplicitUv = true,
                Uv1 = uvCenter,
                Uv2 = facePosY ? uv0 : uv1,
                Uv3 = facePosY ? uv1 : uv0
            });
        }
    }
}
