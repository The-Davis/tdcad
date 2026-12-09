using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record PartisanChassisBuildReport(
    string ChassisPath,
    string TexturesDirectory,
    int NewTextureFilesGenerated,
    int TotalElements,
    int WheelSubmodelElements,
    double WheelRadiusMeters);

/// <summary>
/// Builds the high-resolution, urban-camouflage modernized 6x6 armored AA carrier chassis
/// (<c>PartisanMWDAChassis_Modernized.tdcad</c>) for the MWDA <b>Partisan AA Vehicle</b>.
/// <para>
/// Preserves the exact local origin (<c>Cx = -0.375</c>, mounted at <c>POS 0.375 0.6 0</c> in <c>Partisan.tdcad</c>),
/// ground plane (<c>Y = -2.475 m</c>, matching the MechWarrior's boots &amp; exact 6x6 tire contact),
/// turret bearing race (<c>X = -0.375, Y = -0.30, Z = -5.625 m</c>), and all 6 axle hub centers,
/// while packaging an ultra-detailed sculpted 3D chevron-lugged heavy military off-road wheel into
/// <c>BEGIN SUBMODEL partisan_wheel</c> for independent rolling &amp; front-axle steering in Film Studio!
/// </para>
/// </summary>
public static class PartisanChassisBuilder
{
    public const string ChassisFileName = "PartisanMWDAChassis_Modernized.tdcad";

    // Exact Chassis-local alignment constants (mounted at POS +0.375 +0.60 0 in Partisan.tdcad)
    public const double Cx = -0.375;
    public const double AxleY = -1.3875;
    public const double TireOuterRadius = 1.0875; // Exact bottom Y = -2.475 m (world Y = -1.875 m = MechWarrior boots!)
    public const double TireWidth = 0.88;
    public const double WheelOffsetX = 2.165;     // Left hub X = +1.790 (outer +2.23), Right hub X = -2.540 (outer -2.98)

    public const double FrontAxleZ = -0.375;
    public const double MidAxleZ   = -4.125;
    public const double RearAxleZ  = -6.375;

    public static readonly Vec3 TurretRingSeatLocal = new(Cx, -0.30, -5.625);
    public static readonly Vec3 GroundContactLocal  = new(Cx, AxleY - TireOuterRadius, -3.40);

    public static PartisanChassisBuildReport BuildStandaloneChassis(string partisanModelDir, bool updateRootPartisan = true)
    {
        Directory.CreateDirectory(partisanModelDir);
        string texDir = Path.Combine(partisanModelDir, "textures");
        int newTex = IndustrialTextureGenerator.GeneratePartisanChassisTextures(texDir);

        string outPath = Path.Combine(partisanModelDir, ChassisFileName);
        var (src, totalEls, wheelEls) = BuildChassisTdcad();
        File.WriteAllText(outPath, src, Encoding.UTF8);

        if (updateRootPartisan)
            UpdateRootAssemblyRef(Path.Combine(partisanModelDir, "Partisan.tdcad"));

        return new PartisanChassisBuildReport(outPath, texDir, newTex, totalEls, wheelEls, TireOuterRadius);
    }

    private static void UpdateRootAssemblyRef(string rootPath)
    {
        if (!File.Exists(rootPath)) return;
        string txt = File.ReadAllText(rootPath);
        txt = txt.Replace("REF PartisanMWDAChassis.tdcad ", $"REF {ChassisFileName} ", StringComparison.OrdinalIgnoreCase);
        File.WriteAllText(rootPath, txt, Encoding.UTF8);
    }

    private static (string Source, int TotalElements, int WheelElements) BuildChassisTdcad()
    {
        const string layerHull   = "partisan_chassis";
        const string layerWheels = "partisan_wheels";
        const string layerSusp   = "partisan_suspension";

        var doc = new TdcadDocument { Unit = "meters" };
        void AddMat(string name, Color4 col, float rough, float metal, float emissive = 0f, string? tex = null)
        {
            var m = new MaterialDef { Name = name, Color = col, Roughness = rough, Metallic = metal, Emissive = emissive, TexturePath = tex };
            doc.Materials[name] = m;
            doc.Lines.Add(new DocumentLine { Element = m });
        }

        // Cohesive Multi-Zone Urban Splinter Camouflage Palette (matching Turret & Gun Pods!)
        AddMat("pc_camo_olive",    new Color4(0.96f, 0.97f, 0.95f, 1f), 0.54f, 0.32f, 0f, "textures/partisan_camo_urban_olive.png");
        AddMat("pc_camo_slate",    new Color4(0.96f, 0.97f, 0.99f, 1f), 0.50f, 0.38f, 0f, "textures/partisan_camo_urban_slate.png");
        AddMat("pc_camo_concrete", new Color4(0.97f, 0.97f, 0.98f, 1f), 0.56f, 0.28f, 0f, "textures/partisan_camo_urban_concrete.png");
        AddMat("pc_camo_charcoal", new Color4(0.96f, 0.97f, 0.98f, 1f), 0.52f, 0.44f, 0f, "textures/partisan_camo_urban_charcoal.png");
        AddMat("pc_mech_detail",   new Color4(0.96f, 0.97f, 0.98f, 1f), 0.36f, 0.80f, 0f, "textures/partisan_gun_mech_detail.png");
        AddMat("pc_cannon_steel",  new Color4(0.96f, 0.97f, 0.99f, 1f), 0.30f, 0.86f, 0f, "textures/partisan_cannon_steel.png");
        AddMat("pc_tire_rubber",   new Color4(0.96f, 0.96f, 0.96f, 1f), 0.86f, 0.04f, 0f, "textures/partisan_heavy_tire_tread.png");
        AddMat("pc_wheel_hub",     new Color4(0.96f, 0.97f, 0.96f, 1f), 0.46f, 0.72f, 0f, "textures/partisan_wheel_hub.png");
        AddMat("pc_grille",        new Color4(0.96f, 0.97f, 0.98f, 1f), 0.42f, 0.74f, 0f, "textures/partisan_chassis_grille.png");

        // Hardware / Accent Greebles (lights, armored glass, hydraulic shocks, dark recesses)
        AddMat("pc_chrome",        new Color4(0.78f, 0.82f, 0.86f, 1f), 0.14f, 0.96f);
        AddMat("pc_bronze",        new Color4(0.58f, 0.44f, 0.28f, 1f), 0.30f, 0.88f);
        AddMat("pc_dark_cavity",   new Color4(0.06f, 0.07f, 0.08f, 1f), 0.92f, 0.12f);
        AddMat("pc_armor_glass",   new Color4(0.12f, 0.24f, 0.36f, 1f), 0.08f, 0.62f);
        AddMat("pc_headlamp_led",  new Color4(1.00f, 0.96f, 0.84f, 1f), 0.12f, 0.10f, 3.6f);
        AddMat("pc_taillight_red", new Color4(1.00f, 0.16f, 0.12f, 1f), 0.14f, 0.10f, 3.0f);
        AddMat("pc_marker_amber",  new Color4(1.00f, 0.68f, 0.16f, 1f), 0.14f, 0.10f, 2.6f);

        foreach (string l in new[] { layerHull, layerWheels, layerSusp })
        {
            doc.Layers[l] = new LayerDef { Name = l };
            doc.Lines.Add(new DocumentLine { Element = doc.Layers[l] });
        }

        int totalElements = 0, wheelElements = 0;

        void AddRoot(GeometryElement el, string layer = layerHull)
        {
            el.Layer = layer;
            doc.Lines.Add(new DocumentLine { Element = el });
            totalElements++;
        }

        // =====================================================================
        // 1. REALISTIC HEAVY MILITARY 6x6 OFF-ROAD TIRE & ARMORED WHEEL SUBMODEL
        //    (BEGIN SUBMODEL partisan_wheel) — Local (0,0,0) = Hub Center, +X = Outboard!
        //    Contoured 32-segment curved-shoulder carcass + 48 angled 3D V-chevron
        //    tread lugs + recessed 16-bolt planetary reduction armored hubcap!
        // =====================================================================
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "partisan_wheel" } });
        void AddWheel(GeometryElement el)
        {
            el.Layer = layerWheels;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "partisan_wheel" });
            wheelElements++;
            totalElements++;
        }

        // 1A. Smooth Contoured 7-Station Revolved Heavy Off-Road Tire Carcass (28 circumferential segments!)
        //     Cross-section (x along width, r radius, v texture coord across width)
        double hw = TireWidth * 0.5; // 0.44 m
        (double X, double R, double V)[] profile =
        [
            (-hw * 0.82, 0.58,  0.00), // Inner beadlip
            (-hw * 1.00, 0.86,  0.09), // Inner sidewall bulge
            (-hw * 0.90, 1.015, 0.18), // Inner chamfered shoulder
            (-hw * 0.55, 1.046, 0.34), // Inner crown
            ( hw * 0.55, 1.046, 0.66), // Outer crown
            ( hw * 0.90, 1.015, 0.82), // Outer chamfered shoulder
            ( hw * 1.00, 0.86,  0.91), // Outer sidewall bulge
            ( hw * 0.82, 0.58,  1.00)  // Outer beadlip
        ];
        const int segs = 28;
        for (int s = 0; s < segs; s++)
        {
            double a0 = (s / (double)segs) * 2.0 * System.Math.PI;
            double a1 = ((s + 1) / (double)segs) * 2.0 * System.Math.PI;
            double c0 = System.Math.Cos(a0), sn0 = System.Math.Sin(a0);
            double c1 = System.Math.Cos(a1), sn1 = System.Math.Sin(a1);
            double u0 = (s / (double)segs) * 2.0; // tile tread twice around giant 6.8m circumference for crisp lug density!
            double u1 = ((s + 1) / (double)segs) * 2.0;

            for (int k = 0; k < profile.Length - 1; k++)
            {
                var pA = profile[k];
                var pB = profile[k + 1];
                Vec3 q1 = new(pA.X, c0 * pA.R, sn0 * pA.R);
                Vec3 q2 = new(pA.X, c1 * pA.R, sn1 * pA.R);
                Vec3 q3 = new(pB.X, c1 * pB.R, sn1 * pB.R);
                Vec3 q4 = new(pB.X, c0 * pB.R, sn0 * pB.R);
                AddWheel(new QuadElement
                {
                    Material = "pc_tire_rubber",
                    P1 = q1, P2 = q2, P3 = q3, P4 = q4,
                    HasExplicitUv = true,
                    Uv1 = new(u0, pA.V), Uv2 = new(u1, pA.V), Uv3 = new(u1, pB.V), Uv4 = new(u0, pB.V)
                });
            }
        }

        // 1B. TRUE 3D SCULPTED STAGGERED V-CHEVRON OFF-ROAD TREAD LUGS (22 pairs = 44 chunky heavy lugs!)
        //     Embedded solidly into the carcass (no shoulder gap!) with aggressive 4.5cm off-road bite!
        const int lugPairs = 22;
        double rLug = TireOuterRadius - 0.046; // lug outer face reaches exact TireOuterRadius = 1.0875 m!
        for (int i = 0; i < lugPairs; i++)
        {
            // Left half-chevron lug (+X outboard half)
            double degL = (i / (double)lugPairs) * 360.0;
            double radL = degL * System.Math.PI / 180.0;
            AddWheel(new BoxElement
            {
                Material = "pc_tire_rubber",
                Position = new Vec3(hw * 0.40, System.Math.Cos(radL) * rLug, System.Math.Sin(radL) * rLug),
                Size = new Vec3(hw * 0.74, 0.092, 0.185),
                RotationDeg = new Vec3(degL, -22.0, 0.0)
            });

            // Staggered opposing right half-chevron lug (-X inboard half, offset by half a pitch!)
            double degR = ((i + 0.5) / lugPairs) * 360.0;
            double radR = degR * System.Math.PI / 180.0;
            AddWheel(new BoxElement
            {
                Material = "pc_tire_rubber",
                Position = new Vec3(-hw * 0.40, System.Math.Cos(radR) * rLug, System.Math.Sin(radR) * rLug),
                Size = new Vec3(hw * 0.74, 0.092, 0.185),
                RotationDeg = new Vec3(degR, 22.0, 0.0)
            });
        }

        // 1C. Deeply Recessed Armored Military Wheel Rim, 3D Beadlock Ring & Planetary Reduction Hub (Outboard +X face!)
        //     Inner rim barrel recessed at x = +0.20 (outer face +0.31), exposing the crisp UV-mapped hub disc at +0.325
        //     and protruding heavy 3D armored planetary hub cap + CTIS guard + 12 real 3D beadlock bolts!
        AddWheel(new CylElement { Material = "pc_cannon_steel", Position = new Vec3( hw * 0.44, 0, 0), Radius = 0.595, Length = 0.22, Segments = 24, RotationDeg = new Vec3(0, 0, 90) });
        EmitWheelHubDisc(AddWheel, "pc_wheel_hub", xPos: hw * 0.44 + 0.116, radius: 0.585, segs: 28, facePosX: true);
        // 3D Outer Beadlock Rim Flange Bolts (12 crisp machined bolts around the recessed wheel rim!)
        double beadX = hw * 0.44 + 0.132;
        for (int b = 0; b < 12; b++)
        {
            double ba = b * 30.0 * System.Math.PI / 180.0;
            AddWheel(new CylElement { Material = "pc_chrome", Position = new Vec3(beadX, System.Math.Cos(ba) * 0.515, System.Math.Sin(ba) * 0.515), Radius = 0.024, Length = 0.036, Segments = 8, RotationDeg = new Vec3(0, 0, 90) });
        }
        // Protruding Heavy 3D Armored Planetary Reduction Gear Hub Cap & Bronze CTIS Valve Guard Ring!
        AddWheel(new CylElement { Material = "pc_camo_charcoal", Position = new Vec3(hw * 0.44 + 0.155, 0, 0), Radius = 0.255, Length = 0.10, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });
        AddWheel(new CylElement { Material = "pc_bronze",        Position = new Vec3(hw * 0.44 + 0.205, 0, 0), Radius = 0.215, Length = 0.04, Segments = 18, RotationDeg = new Vec3(0, 0, 90) });
        AddWheel(new CylElement { Material = "pc_cannon_steel",  Position = new Vec3(hw * 0.44 + 0.232, 0, 0), Radius = 0.135, Length = 0.05, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });
        // 6 Armored Radial Reinforcement Spokes across the deep dish rim
        for (int sp = 0; sp < 6; sp++)
        {
            double sDeg = sp * 60.0;
            double sr = sDeg * System.Math.PI / 180.0;
            AddWheel(new BoxElement
            {
                Material = "pc_mech_detail",
                Position = new Vec3(hw * 0.44 + 0.128, System.Math.Cos(sr) * 0.37, System.Math.Sin(sr) * 0.37),
                Size = new Vec3(0.035, 0.24, 0.075),
                RotationDeg = new Vec3(sDeg, 0, 0)
            });
        }
        // Heavy Armored Inner Brake Drum & Axle Backing Plate (Inboard -X face!)
        AddWheel(new CylElement { Material = "pc_cannon_steel", Position = new Vec3(-hw * 0.54, 0, 0), Radius = 0.58, Length = 0.22, Segments = 24, RotationDeg = new Vec3(0, 0, 90) });
        AddWheel(new CylElement { Material = "pc_mech_detail",  Position = new Vec3(-hw * 0.70, 0, 0), Radius = 0.36, Length = 0.18, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });

        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        // Instantiate all 6 articulated wheels at their exact axle hubs!
        // Left wheels (+X outboard) use ROT 0 0 0; Right wheels (-X outboard) use ROT 0 180 0!
        (string Tag, double X, double Z, double RotY)[] wheels =
        [
            ("FL", Cx + WheelOffsetX, FrontAxleZ,   0.0),
            ("FR", Cx - WheelOffsetX, FrontAxleZ, 180.0),
            ("ML", Cx + WheelOffsetX, MidAxleZ,     0.0),
            ("MR", Cx - WheelOffsetX, MidAxleZ,   180.0),
            ("RL", Cx + WheelOffsetX, RearAxleZ,    0.0),
            ("RR", Cx - WheelOffsetX, RearAxleZ,  180.0)
        ];
        foreach (var w in wheels)
        {
            AddRoot(new RefElement
            {
                Target = "#partisan_wheel",
                Position = new Vec3(w.X, AxleY, w.Z),
                RotationDeg = new Vec3(0, w.RotY, 0)
            }, layerWheels);
            AddRoot(new PtElement { Name = $"wheel_hub_{w.Tag}", Position = new Vec3(w.X, AxleY, w.Z) }, layerWheels);
        }

        // =====================================================================
        // 2. HEAVY 6x6 UNDERCARRIAGE, AXLE BEAMS, DIFFERENTIALS & COIL-OVER SHOCKS!
        // =====================================================================
        // Armored V-Hull Belly Skid Pan & Heavy Longitudinal Frame Rails (Z = -7.20 .. +1.05 m)
        AddRoot(new BoxElement { Material = "pc_camo_charcoal", Position = new Vec3(Cx, -1.24, -3.15), Size = new Vec3(2.10, 0.36, 7.80) }, layerSusp);
        foreach (double sx in new[] { -0.82, 0.82 })
            AddRoot(new BoxElement { Material = "pc_cannon_steel", Position = new Vec3(Cx + sx, -1.36, -3.15), Size = new Vec3(0.24, 0.30, 8.10) }, layerSusp);
        // Central armored driveshaft running through all 3 heavy axles
        AddRoot(new CylElement { Material = "pc_mech_detail", Position = new Vec3(Cx, AxleY + 0.04, -3.38), Radius = 0.11, Length = 6.20, Segments = 14, RotationDeg = new Vec3(90, 0, 0) }, layerSusp);

        foreach (double az in new[] { FrontAxleZ, MidAxleZ, RearAxleZ })
        {
            // Heavy solid armored axle housing + central differential pumpkin
            AddRoot(new CylElement { Material = "pc_cannon_steel", Position = new Vec3(Cx, AxleY, az), Radius = 0.16, Length = 3.50, Segments = 16, RotationDeg = new Vec3(0, 0, 90) }, layerSusp);
            AddRoot(new CylElement { Material = "pc_mech_detail",  Position = new Vec3(Cx, AxleY, az), Radius = 0.30, Length = 0.42, Segments = 16, RotationDeg = new Vec3(90, 0, 0) }, layerSusp);
            // Left & Right Upper/Lower Wishbone Arms + Angled Hydraulic Coil-Over Shock Absorbers!
            foreach (double sx in new[] { -1.0, 1.0 })
            {
                AddRoot(new BoxElement { Material = "pc_camo_charcoal", Position = new Vec3(Cx + sx * 1.24, AxleY + 0.12, az + 0.22), Size = new Vec3(0.76, 0.11, 0.14), RotationDeg = new Vec3(0, 0, sx * -10) }, layerSusp);
                AddRoot(new BoxElement { Material = "pc_camo_charcoal", Position = new Vec3(Cx + sx * 1.24, AxleY + 0.12, az - 0.22), Size = new Vec3(0.76, 0.11, 0.14), RotationDeg = new Vec3(0, 0, sx * -10) }, layerSusp);
                // Dual Hydraulic Coil-Over Shock Strut (dark reservoir + polished chrome rod + bronze collar!)
                AddRoot(new CylElement { Material = "pc_mech_detail", Position = new Vec3(Cx + sx * 1.32, AxleY + 0.56, az), Radius = 0.088, Length = 0.44, Segments = 14, RotationDeg = new Vec3(0, 0, sx * 16) }, layerSusp);
                AddRoot(new CylElement { Material = "pc_chrome",      Position = new Vec3(Cx + sx * 1.42, AxleY + 0.24, az), Radius = 0.044, Length = 0.42, Segments = 12, RotationDeg = new Vec3(0, 0, sx * 16) }, layerSusp);
                AddRoot(new CylElement { Material = "pc_bronze",      Position = new Vec3(Cx + sx * 1.36, AxleY + 0.42, az), Radius = 0.100, Length = 0.06, Segments = 14, RotationDeg = new Vec3(0, 0, sx * 16) }, layerSusp);
            }
        }

        // =====================================================================
        // 3. FRONT SPLIT ARMORED BULLBAR, RADIATOR GRILLE, QUAD LED HEADLAMPS & SKID PLATE!
        //    Directly echoing BOTH the 2D reference drawing and 3D render!
        // =====================================================================
        // Sloped Heavy Ventral Armor Skid Plate protecting the front differential
        EmitLoftedHullBelt(AddRoot, "pc_camo_concrete",
            z0: 0.45, z1: 1.28,
            yBot0: -1.42, yTop0: -1.06, hw0: 1.16, cham0: 0.14,
            yBot1: -0.96, yTop1: -0.68, hw1: 1.24, cham1: 0.12, uvScale: 0.55);
        // Center Armored Radiator Grille Housing (5 vertical armored slats — straight from the 2D drawing!)
        AddRoot(new BoxElement { Material = "pc_camo_charcoal", Position = new Vec3(Cx, -0.68, 1.12), Size = new Vec3(1.16, 0.56, 0.30) });
        AddRoot(new QuadElement
        {
            Material = "pc_grille",
            P1 = new Vec3(Cx - 0.52, -0.92, 1.28), P2 = new Vec3(Cx + 0.52, -0.92, 1.28),
            P3 = new Vec3(Cx + 0.52, -0.44, 1.28), P4 = new Vec3(Cx - 0.52, -0.44, 1.28),
            HasExplicitUv = true, Uv1 = new(0, 0), Uv2 = new(1, 0), Uv3 = new(1, 1), Uv4 = new(0, 1)
        });
        for (int s = -2; s <= 2; s++)
            AddRoot(new BoxElement { Material = "pc_cannon_steel", Position = new Vec3(Cx + s * 0.21, -0.68, 1.29), Size = new Vec3(0.055, 0.52, 0.06) });

        // Twin Quad-Pod Armored LED Headlight Clusters flanking the radiator grille (4 lamps per side!)
        foreach (double sx in new[] { -1.0, 1.0 })
        {
            double hx = Cx + sx * 0.92;
            AddRoot(new BoxElement { Material = "pc_camo_charcoal", Position = new Vec3(hx, -0.66, 1.08), Size = new Vec3(0.56, 0.44, 0.34) });
            AddRoot(new BoxElement { Material = "pc_camo_concrete", Position = new Vec3(hx, -0.43, 1.10), Size = new Vec3(0.60, 0.05, 0.38) });
            foreach (double ox in new[] { -0.13, 0.13 })
            {
                foreach (double oy in new[] { -0.09, 0.09 })
                {
                    AddRoot(new CylElement { Material = "pc_mech_detail", Position = new Vec3(hx + ox, -0.66 + oy, 1.24), Radius = 0.082, Length = 0.06, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
                    AddRoot(new CylElement { Material = "pc_headlamp_led", Position = new Vec3(hx + ox, -0.66 + oy, 1.27), Radius = 0.062, Length = 0.025, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
                }
            }
            // Iconic Split Heavy Armored Front Ram Bullbar Wing (chamfered steel bumper with amber corner marker!)
            AddRoot(new BoxElement   { Material = "pc_camo_concrete", Position = new Vec3(Cx + sx * 1.16, -0.92, 1.38), Size = new Vec3(1.56, 0.24, 0.20) });
            AddRoot(new BoxElement   { Material = "pc_cannon_steel",  Position = new Vec3(Cx + sx * 1.16, -0.92, 1.48), Size = new Vec3(1.48, 0.07, 0.04) });
            AddRoot(new BoxElement   { Material = "pc_mech_detail",   Position = new Vec3(Cx + sx * 0.56, -0.92, 1.24), Size = new Vec3(0.18, 0.22, 0.24) });
            AddRoot(new BoxElement   { Material = "pc_marker_amber",  Position = new Vec3(Cx + sx * 1.92, -0.92, 1.42), Size = new Vec3(0.06, 0.10, 0.08) });
            // Heavy front recovery tow shackle
            AddRoot(new CylElement   { Material = "pc_cannon_steel",  Position = new Vec3(Cx + sx * 0.62, -1.08, 1.36), Radius = 0.075, Length = 0.14, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
        }

        // =====================================================================
        // 4. SCULPTED SLOPED ARMORED NOSE GLACIS & ARMORED DRIVER CAB (Z = -3.35 .. +1.12 m)
        //    Distinct Multi-Zone Urban Splinter Camo:
        //      - Lower Steep Nose Hood & Cab Side Skirts: Urban Slate-Blue (replaces LEGO blue!)
        //      - Upper Glacis, Cab Roof & Aft Hull Deck:  Urban Olive-Khaki (replaces LEGO olive-gray!)
        //      - Armor Trim, Cupola & Split Bumpers:      Urban Concrete & Charcoal!
        // =====================================================================
        // 4A. Lower Nose Glacis Hood (Urban Slate-Blue Camo — replaces custom 10034.dat blue wedge!)
        EmitLoftedHullBelt(AddRoot, "pc_camo_slate",
            z0: -0.45, z1: 1.08,
            yBot0: -0.98, yTop0: 0.02, hw0: 1.48, cham0: 0.18,
            yBot1: -0.82, yTop1: -0.40, hw1: 1.32, cham1: 0.14, uvScale: 0.45);
        // Sculpted Urban Slate-Blue Forward Wheel-Well Fender Arches (smoothly meeting nose & headlamp pods!)
        foreach (double sx in new[] { -1.0, 1.0 })
        {
            AddRoot(new BoxElement   { Material = "pc_camo_slate",    Position = new Vec3(Cx + sx * 1.60, -0.22, -0.40), Size = new Vec3(0.56, 0.12, 1.52), RotationDeg = new Vec3(-8, 0, sx * -12) });
            AddRoot(new BoxElement   { Material = "pc_camo_slate",    Position = new Vec3(Cx + sx * 1.56, -0.44,  0.52), Size = new Vec3(0.54, 0.12, 0.62), RotationDeg = new Vec3(32, 0, sx * -10) });
            AddRoot(new BoxElement   { Material = "pc_camo_charcoal", Position = new Vec3(Cx + sx * 1.88, -0.28, -0.40), Size = new Vec3(0.08, 0.16, 1.58), RotationDeg = new Vec3(-8, 0, 0) });
        }

        // 4B. Upper Steep Armored Cab Glacis & Sloped Windshield Brow (Urban Olive-Khaki Camo!)
        EmitLoftedHullBelt(AddRoot, "pc_camo_olive",
            z0: -1.68, z1: -0.42,
            yBot0: -0.22, yTop0: 0.46, hw0: 1.52, cham0: 0.24,
            yBot1: -0.32, yTop1: 0.02, hw1: 1.46, cham1: 0.18, uvScale: 0.45);
        // Recessed Armored Slit Windshield Vision Blocks embedded into the steep olive glacis!
        foreach (double sx in new[] { -0.46, 0.46 })
        {
            AddRoot(new BoxElement { Material = "pc_camo_charcoal", Position = new Vec3(Cx + sx, 0.22, -1.02), Size = new Vec3(0.74, 0.20, 0.16), RotationDeg = new Vec3(22, 0, 0) });
            AddRoot(new BoxElement { Material = "pc_armor_glass",   Position = new Vec3(Cx + sx, 0.24, -0.96), Size = new Vec3(0.62, 0.12, 0.06), RotationDeg = new Vec3(22, 0, 0) });
        }

        // 4C. Main Armored Crew Cabin & Side Entry Doors (Z = -3.26 .. -1.66 m, between front & mid wheels!)
        //     Lower cab flanks in Urban Slate-Blue; upper beveled cab roof & shoulders in Urban Olive-Khaki!
        EmitLoftedHullBelt(AddRoot, "pc_camo_slate",
            z0: -3.22, z1: -1.42,
            yBot0: -1.16, yTop0: -0.18, hw0: 1.72, cham0: 0.16,
            yBot1: -1.16, yTop1: -0.18, hw1: 1.72, cham1: 0.16, uvScale: 0.45);
        EmitLoftedHullBelt(AddRoot, "pc_camo_olive",
            z0: -3.18, z1: -1.66,
            yBot0: -0.18, yTop0: 0.46, hw0: 1.58, cham0: 0.24,
            yBot1: -0.18, yTop1: 0.46, hw1: 1.52, cham1: 0.24, uvScale: 0.45);
        EmitHullCap(AddRoot, "pc_camo_charcoal", -3.18, -0.18, 0.46, 1.58, 0.24, faceForward: false);

        // Detailed Armored Cab Side Doors, Armored Side Vision Windows, Crew Step Rungs & Side Camera Mirrors!
        foreach (double sx in new[] { -1.0, 1.0 })
        {
            double dx = Cx + sx * 1.73;
            // Armored flush door frame with recessed vision block (matches the 2D drawing's cab door!)
            AddRoot(new BoxElement { Material = "pc_camo_concrete", Position = new Vec3(dx, -0.58, -2.26), Size = new Vec3(0.08, 0.92, 1.12) });
            AddRoot(new BoxElement { Material = "pc_camo_charcoal", Position = new Vec3(dx + sx * 0.04, -0.34, -2.26), Size = new Vec3(0.04, 0.34, 0.68) });
            AddRoot(new BoxElement { Material = "pc_armor_glass",   Position = new Vec3(dx + sx * 0.06, -0.34, -2.26), Size = new Vec3(0.02, 0.24, 0.56) });
            // Crew boarding stirrup step & armored side grab handles
            AddRoot(new BoxElement { Material = "pc_cannon_steel",  Position = new Vec3(dx + sx * 0.08, -1.14, -2.26), Size = new Vec3(0.18, 0.06, 0.72) });
            AddRoot(new BoxElement { Material = "pc_mech_detail",   Position = new Vec3(dx + sx * 0.05, -0.74, -2.70), Size = new Vec3(0.05, 0.34, 0.05) });
            // Rugged Armored Side-View Mirror / Camera Pod at front cab pillar (matches the 2D drawing!)
            AddRoot(new BoxElement { Material = "pc_camo_charcoal", Position = new Vec3(Cx + sx * 1.84, -0.22, -1.48), Size = new Vec3(0.24, 0.34, 0.14), RotationDeg = new Vec3(0, sx * -14, 0) });
            AddRoot(new BoxElement { Material = "pc_armor_glass",   Position = new Vec3(Cx + sx * 1.84, -0.22, -1.555), Size = new Vec3(0.16, 0.24, 0.02), RotationDeg = new Vec3(0, sx * -14, 0) });
            // Armored rear-cab exhaust stack & tactical marker light
            AddRoot(new CylElement { Material = "pc_cannon_steel",  Position = new Vec3(Cx + sx * 1.56, 0.22, -3.14), Radius = 0.075, Length = 0.62, Segments = 12 });
            AddRoot(new BoxElement { Material = "pc_marker_amber",  Position = new Vec3(Cx + sx * 1.74, -0.92, -1.52), Size = new Vec3(0.04, 0.08, 0.14) });
        }

        // 4D. Armored Driver Hatch Cupola, Periscopes, Roof Louver & Twin Forward Antennas (Z = -2.35 m, Y = +0.46..+0.74 m)
        AddRoot(new CylElement { Material = "pc_camo_concrete", Position = new Vec3(Cx, 0.54, -2.32), Radius = 0.62, Length = 0.16, Segments = 24 });
        AddRoot(new CylElement { Material = "pc_camo_concrete", Position = new Vec3(Cx, 0.66, -2.32), Radius = 0.46, Length = 0.10, Segments = 24 });
        AddRoot(new CylElement { Material = "pc_mech_detail",   Position = new Vec3(Cx, 0.72, -2.32), Radius = 0.22, Length = 0.05, Segments = 18 });
        // 3 Driver Periscope Vision Blocks around cupola rim
        foreach (double pDeg in new[] { -42.0, 0.0, 42.0 })
        {
            double pr = pDeg * System.Math.PI / 180.0;
            AddRoot(new BoxElement { Material = "pc_camo_charcoal", Position = new Vec3(Cx + System.Math.Sin(pr) * 0.54, 0.62, -2.32 + System.Math.Cos(pr) * 0.54), Size = new Vec3(0.18, 0.12, 0.14), RotationDeg = new Vec3(0, pDeg, 0) });
            AddRoot(new BoxElement { Material = "pc_armor_glass",   Position = new Vec3(Cx + System.Math.Sin(pr) * 0.61, 0.62, -2.32 + System.Math.Cos(pr) * 0.61), Size = new Vec3(0.12, 0.06, 0.02), RotationDeg = new Vec3(0, pDeg, 0) });
        }
        // Starboard roof auxiliary optics box & twin aft-cab stub antennas (honoring the original roof details!)
        AddRoot(new BoxElement { Material = "pc_camo_concrete", Position = new Vec3(Cx - 0.88, 0.56, -2.36), Size = new Vec3(0.42, 0.20, 0.50) });
        AddRoot(new BoxElement { Material = "pc_armor_glass",   Position = new Vec3(Cx - 0.88, 0.58, -2.10), Size = new Vec3(0.28, 0.10, 0.03) });
        foreach (double sx in new[] { -0.94, 0.94 })
        {
            AddRoot(new CylElement { Material = "pc_mech_detail",  Position = new Vec3(Cx + sx, 0.48, -3.02), Radius = 0.055, Length = 0.12, Segments = 12 });
            AddRoot(new CylElement { Material = "pc_cannon_steel", Position = new Vec3(Cx + sx, 0.78, -3.08), Radius = 0.018, Length = 0.56, Segments = 8, RotationDeg = new Vec3(-14, 0, 0) });
        }

        // =====================================================================
        // 5. REAR TURRET-DECK ARMORED HULL, ENGINE COOLING DECK & TURRET RING RACE
        //    (Z = -7.42 .. -3.18 m, Deck Top Y = -0.30 m — dead-flush under Turret!)
        // =====================================================================
        EmitLoftedHullBelt(AddRoot, "pc_camo_olive",
            z0: -7.40, z1: -3.16,
            yBot0: -1.16, yTop0: -0.30, hw0: 1.56, cham0: 0.16,
            yBot1: -1.16, yTop1: -0.30, hw1: 1.56, cham1: 0.16, uvScale: 0.42);
        EmitHullCap(AddRoot, "pc_camo_charcoal", -7.40, -1.16, -0.30, 1.56, 0.16, faceForward: false);

        // Recessed Engine Intake & Cooling Deck Grille directly behind the cab (honors the blue deck grate!)
        AddRoot(new BoxElement { Material = "pc_camo_slate", Position = new Vec3(Cx, -0.26, -3.86), Size = new Vec3(1.52, 0.10, 0.88) });
        AddRoot(new QuadElement
        {
            Material = "pc_grille",
            P1 = new Vec3(Cx - 0.68, -0.205, -4.24), P2 = new Vec3(Cx + 0.68, -0.205, -4.24),
            P3 = new Vec3(Cx + 0.68, -0.205, -3.48), P4 = new Vec3(Cx - 0.68, -0.205, -3.48),
            HasExplicitUv = true, Uv1 = new(0, 0), Uv2 = new(1, 0), Uv3 = new(1, 1), Uv4 = new(0, 1)
        });

        // Precision Machined Circular Turret Bearing Ring Race centered at TurretRingSeatLocal (X=-0.375, Y=-0.30, Z=-5.625)!
        AddRoot(new CylElement { Material = "pc_cannon_steel", Position = new Vec3(Cx, -0.31, -5.625), Radius = 1.06, Length = 0.08, Segments = 28 });
        AddRoot(new CylElement { Material = "pc_dark_cavity",  Position = new Vec3(Cx, -0.29, -5.625), Radius = 0.92, Length = 0.06, Segments = 28 });
        AddRoot(new CylElement { Material = "pc_bronze",       Position = new Vec3(Cx, -0.265, -5.625), Radius = 0.99, Length = 0.025, Segments = 28 });

        // Sculpted Side Fender Mudguards & Armored Sponson Rails over Mid & Rear Tandem Axles!
        foreach (double sx in new[] { -1.0, 1.0 })
        {
            // Upper fender top-skirt framing mid & rear wheel wells (clears R=1.0875 tires cleanly!)
            AddRoot(new BoxElement   { Material = "pc_camo_olive",    Position = new Vec3(Cx + sx * 1.62, -0.24, -5.25), Size = new Vec3(0.46, 0.14, 4.35) });
            AddRoot(new BoxElement   { Material = "pc_camo_charcoal", Position = new Vec3(Cx + sx * 1.86, -0.26, -5.25), Size = new Vec3(0.06, 0.16, 4.40) });
            // Rear corner armored stowage boxes flanking the rear deck
            AddRoot(new BoxElement   { Material = "pc_camo_concrete", Position = new Vec3(Cx + sx * 1.32, -0.18, -7.12), Size = new Vec3(0.56, 0.26, 0.62) });
            AddRoot(new BoxElement   { Material = "pc_mech_detail",   Position = new Vec3(Cx + sx * 1.32, -0.04, -7.12), Size = new Vec3(0.46, 0.04, 0.50) });
        }

        // =====================================================================
        // 6. AFT ARMORED HULL, ENGINE EXHAUST RADIATOR GRILLE & SPLIT REAR BUMPER (Z = -7.40..-7.62 m)
        // =====================================================================
        AddRoot(new QuadElement
        {
            Material = "pc_grille",
            P1 = new Vec3(Cx + 0.92, -0.96, -7.42), P2 = new Vec3(Cx - 0.92, -0.96, -7.42),
            P3 = new Vec3(Cx - 0.92, -0.44, -7.42), P4 = new Vec3(Cx + 0.92, -0.44, -7.42),
            HasExplicitUv = true, Uv1 = new(0, 0), Uv2 = new(1, 0), Uv3 = new(1, 1), Uv4 = new(0, 1)
        });
        foreach (double sx in new[] { -1.0, 1.0 })
        {
            // Heavy Split Rear Bumper Wings (matching original chassis rear bumper!)
            AddRoot(new BoxElement { Material = "pc_camo_concrete", Position = new Vec3(Cx + sx * 1.06, -1.04, -7.54), Size = new Vec3(1.24, 0.24, 0.18) });
            AddRoot(new BoxElement { Material = "pc_cannon_steel",  Position = new Vec3(Cx + sx * 1.06, -1.04, -7.63), Size = new Vec3(1.16, 0.06, 0.03) });
            // Armored Rear LED Brake / Tail Light Pods + Recovery Tow Shackles
            AddRoot(new BoxElement { Material = "pc_camo_charcoal", Position = new Vec3(Cx + sx * 1.24, -0.68, -7.46), Size = new Vec3(0.42, 0.24, 0.14) });
            AddRoot(new BoxElement { Material = "pc_taillight_red", Position = new Vec3(Cx + sx * 1.28, -0.68, -7.54), Size = new Vec3(0.24, 0.12, 0.03) });
            AddRoot(new BoxElement { Material = "pc_marker_amber",  Position = new Vec3(Cx + sx * 1.08, -0.68, -7.54), Size = new Vec3(0.08, 0.12, 0.03) });
            AddRoot(new CylElement { Material = "pc_cannon_steel",  Position = new Vec3(Cx + sx * 0.56, -1.16, -7.48), Radius = 0.075, Length = 0.14, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
        }

        // =====================================================================
        // 7. RIGGING ANCHOR POINTS FOR FILM STUDIO DRIVING, STEERING & TURRET MOUNT!
        // =====================================================================
        AddRoot(new PtElement { Name = "turret_ring_seat", Position = TurretRingSeatLocal });
        AddRoot(new PtElement { Name = "ground_contact",   Position = GroundContactLocal });

        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# PARTISAN AA VEHICLE (MWDA) — MODERNIZED 6x6 ARMORED CHASSIS & HEAVY TIRES");
        sb.AppendLine("# Urban Splinter Camouflage Hull (Olive/Slate/Concrete/Charcoal), Sculpted");
        sb.AppendLine("# Front Glacis & Bullbar, 6x6 Suspension & Articulated 3D Chevron-Lug Tires");
        sb.AppendLine("# Rigging: Roll all 6 #partisan_wheel around X; steer FL/FR around Y; ground Y=-2.475");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var line in doc.Lines)
        {
            if (line.Element is null) continue;
            string indent = line.SubmodelScope is not null ? "  " : "";
            sb.AppendLine(TdcadSerializer.SerializeElement(line.Element, indent: indent));
        }
        return (sb.ToString(), totalElements, wheelElements);
    }

    private static void EmitWheelHubDisc(Action<GeometryElement> emit, string mat, double xPos, double radius, int segs, bool facePosX)
    {
        var center = new Vec3(xPos, 0, 0);
        for (int i = 0; i < segs; i++)
        {
            double a0 = (i / (double)segs) * 2.0 * System.Math.PI;
            double a1 = ((i + 1) / (double)segs) * 2.0 * System.Math.PI;
            Vec3 p0 = new(xPos, System.Math.Cos(a0) * radius, System.Math.Sin(a0) * radius);
            Vec3 p1 = new(xPos, System.Math.Cos(a1) * radius, System.Math.Sin(a1) * radius);
            Vec2 uv0 = new(0.5 + 0.49 * System.Math.Sin(a0), 0.5 + 0.49 * System.Math.Cos(a0));
            Vec2 uv1 = new(0.5 + 0.49 * System.Math.Sin(a1), 0.5 + 0.49 * System.Math.Cos(a1));
            emit(new TriElement
            {
                Material = mat,
                P1 = center,
                P2 = facePosX ? p0 : p1,
                P3 = facePosX ? p1 : p0,
                HasExplicitUv = true,
                Uv1 = new(0.5, 0.5),
                Uv2 = facePosX ? uv0 : uv1,
                Uv3 = facePosX ? uv1 : uv0
            });
        }
    }

    private static Vec3[] BuildHullRing(double z, double yBot, double yTop, double hw, double cham) =>
    [
        new(Cx - hw + cham, yTop,        z),
        new(Cx + hw - cham, yTop,        z),
        new(Cx + hw,        yTop - cham, z),
        new(Cx + hw,        yBot + cham, z),
        new(Cx + hw - cham, yBot,        z),
        new(Cx - hw + cham, yBot,        z),
        new(Cx - hw,        yBot + cham, z),
        new(Cx - hw,        yTop - cham, z)
    ];

    private static void EmitLoftedHullBelt(
        Action<GeometryElement, string> emit, string mat,
        double z0, double z1,
        double yBot0, double yTop0, double hw0, double cham0,
        double yBot1, double yTop1, double hw1, double cham1,
        double uvScale)
    {
        var r0 = BuildHullRing(z0, yBot0, yTop0, hw0, cham0);
        var r1 = BuildHullRing(z1, yBot1, yTop1, hw1, cham1);
        double uSpan = System.Math.Abs(z1 - z0) * uvScale;
        double vAcc = 0.0;
        for (int i = 0; i < 8; i++)
        {
            int next = (i + 1) % 8;
            double segLen = (r0[next] - r0[i]).Length * uvScale;
            emit(new QuadElement
            {
                Material = mat,
                P1 = r0[i], P2 = r1[i], P3 = r1[next], P4 = r0[next],
                HasExplicitUv = true,
                Uv1 = new(0, vAcc), Uv2 = new(uSpan, vAcc), Uv3 = new(uSpan, vAcc + segLen), Uv4 = new(0, vAcc + segLen)
            }, "partisan_chassis");
            vAcc += segLen;
        }
    }

    private static void EmitHullCap(
        Action<GeometryElement, string> emit, string mat,
        double z, double yBot, double yTop, double hw, double cham, bool faceForward)
    {
        var r = BuildHullRing(z, yBot, yTop, hw, cham);
        double cy = (yBot + yTop) * 0.5;
        var center = new Vec3(Cx, cy, z);
        for (int i = 0; i < 8; i++)
        {
            int next = (i + 1) % 8;
            emit(new TriElement
            {
                Material = mat,
                P1 = center,
                P2 = faceForward ? r[next] : r[i],
                P3 = faceForward ? r[i] : r[next],
                HasExplicitUv = true,
                Uv1 = new(0.5, 0.5),
                Uv2 = new(0.5 + (r[next].X - Cx) * 0.3, 0.5 + (r[next].Y - cy) * 0.3),
                Uv3 = new(0.5 + (r[i].X - Cx) * 0.3, 0.5 + (r[i].Y - cy) * 0.3)
            }, "partisan_chassis");
        }
    }
}
