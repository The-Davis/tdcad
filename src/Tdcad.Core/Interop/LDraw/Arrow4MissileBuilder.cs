using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record Arrow4MissileBuildReport(
    string DeployedMissilePath,
    string StowedMissilePath,
    string TexturesDirectory,
    int TextureFilesGenerated,
    int TotalElements,
    int TailFinElements,
    int CanardFinElements,
    double TotalLengthMeters,
    double BodyDiameterMeters,
    double DeployedFinSpanMeters);

/// <summary>
/// Builds the high-resolution, futuristic-industrial <b>Arrow IV Heavy Artillery Homing Missile</b>
/// sub-model (<c>ArrowIV_Missile_Modernized.tdcad</c> in flight/deployed configuration and
/// <c>ArrowIV_Missile_Stowed.tdcad</c> in folded tube-loaded configuration).
/// <para>
/// Sized to practically fill the <c>6.90 m</c> Arrow IV launcher tubes (<c>6.70 m</c> overall length,
/// <c>0.62 m</c> fuselage diameter) while preserving the iconic crimson-red warhead nosecone,
/// featuring 4 articulated base stabilizer fins (<c>#arrow4_tail_fin</c>) and 4 articulated forward
/// guidance canards (<c>#arrow4_canard_fin</c>) arranged in an X-cruciform (<c>45/135/225/315 deg</c>)
/// that fold flush inside the launch cell and snap open post-launch!
/// </para>
/// </summary>
public static class Arrow4MissileBuilder
{
    public const string DeployedFileName = "ArrowIV_Missile_Modernized.tdcad";
    public const string StowedFileName   = "ArrowIV_Missile_Stowed.tdcad";

    public const double BodyRadius       = 0.310;  // 0.62 m heavy artillery missile fuselage diameter
    public const double NoseTipZ         =  3.250; // Laser/TAG homing seeker apex
    public const double NozzleExitZ      = -3.450; // Convergent-divergent rocket bell exit (6.70 m total length!)
    public const double TailFinHingeZ    = -2.840; // Base stabilizer hinge station
    public const double CanardFinHingeZ  =  1.420; // Forward guidance canard hinge station
    public const double FinHingeRadius   =  0.305;
    public const double TailFinSpan      =  0.720; // Deployed diagonal wingspan = 2*(0.305+0.720) = 2.05 m!
    public const double CanardFinSpan    =  0.400; // Deployed diagonal canard span = 2*(0.305+0.400) = 1.41 m!

    public static readonly double[] CruciformAnglesDeg = [45.0, 135.0, 225.0, 315.0];

    public static Arrow4MissileBuildReport BuildStandaloneMissiles(string arrow4ModelDir)
    {
        Directory.CreateDirectory(arrow4ModelDir);
        string texDir = Path.Combine(arrow4ModelDir, "textures");
        int texCount = IndustrialTextureGenerator.GenerateArrow4MissileTextures(texDir);

        string deployedPath = Path.Combine(arrow4ModelDir, DeployedFileName);
        string stowedPath   = Path.Combine(arrow4ModelDir, StowedFileName);

        var (deployedSrc, totalEls, tailEls, canardEls) = BuildMissileTdcad(stowed: false);
        var (stowedSrc, _, _, _)                        = BuildMissileTdcad(stowed: true);

        File.WriteAllText(deployedPath, deployedSrc, Encoding.UTF8);
        File.WriteAllText(stowedPath, stowedSrc, Encoding.UTF8);

        return new Arrow4MissileBuildReport(
            deployedPath,
            stowedPath,
            texDir,
            texCount,
            totalEls,
            tailEls,
            canardEls,
            TotalLengthMeters: System.Math.Round(NoseTipZ - NozzleExitZ, 3),
            BodyDiameterMeters: System.Math.Round(BodyRadius * 2.0, 3),
            DeployedFinSpanMeters: System.Math.Round((FinHingeRadius + TailFinSpan) * 2.0, 3));
    }

    private static (string Source, int TotalElements, int TailFinElements, int CanardFinElements) BuildMissileTdcad(bool stowed)
    {
        const string layerBody = "arrow4_missile_body";
        const string layerFins = "arrow4_missile_fins";
        const string layerDet  = "arrow4_missile_detail";

        var doc = new TdcadDocument { Unit = "meters" };
        void AddMat(string name, Color4 col, float rough, float metal, float emissive = 0f, string? tex = null)
        {
            var m = new MaterialDef { Name = name, Color = col, Roughness = rough, Metallic = metal, Emissive = emissive, TexturePath = tex };
            doc.Materials[name] = m;
            doc.Lines.Add(new DocumentLine { Element = m });
        }

        // Textured Aerospace PBR Palette (Zero flat LEGO colors!)
        AddMat("a4_nose_crimson",  new Color4(0.98f, 0.96f, 0.96f, 1f), 0.36f, 0.24f, 0f, "textures/arrow4_nose_crimson.png");
        AddMat("a4_body_armor",    new Color4(0.96f, 0.97f, 0.99f, 1f), 0.44f, 0.62f, 0f, "textures/arrow4_body_armor.png");
        AddMat("a4_fin_composite", new Color4(0.96f, 0.97f, 0.99f, 1f), 0.38f, 0.72f, 0f, "textures/arrow4_fin_composite.png");
        AddMat("a4_nozzle_glow",   new Color4(1.00f, 0.92f, 0.78f, 1f), 0.16f, 0.10f, 2.8f, "textures/arrow4_nozzle_glow.png");

        // Machined Metal & Sensor Accent Hardware
        AddMat("a4_titanium",      new Color4(0.62f, 0.66f, 0.72f, 1f), 0.26f, 0.90f);
        AddMat("a4_gunmetal",      new Color4(0.26f, 0.28f, 0.32f, 1f), 0.34f, 0.84f);
        AddMat("a4_tungsten",      new Color4(0.18f, 0.19f, 0.22f, 1f), 0.42f, 0.86f);
        AddMat("a4_bronze",        new Color4(0.62f, 0.44f, 0.26f, 1f), 0.28f, 0.88f);
        AddMat("a4_chrome",        new Color4(0.82f, 0.86f, 0.90f, 1f), 0.12f, 0.96f);
        AddMat("a4_seeker_cyan",   new Color4(0.16f, 0.92f, 1.00f, 1f), 0.10f, 0.20f, 3.2f);
        AddMat("a4_beacon_amber",  new Color4(1.00f, 0.68f, 0.16f, 1f), 0.14f, 0.10f, 2.2f);

        foreach (string l in new[] { layerBody, layerFins, layerDet })
        {
            doc.Layers[l] = new LayerDef { Name = l };
            doc.Lines.Add(new DocumentLine { Element = doc.Layers[l] });
        }

        int totalEls = 0, tailFinEls = 0, canardFinEls = 0;

        void AddRoot(GeometryElement el, string layer = layerBody)
        {
            el.Layer = layer;
            doc.Lines.Add(new DocumentLine { Element = el });
            totalEls++;
        }

        // =====================================================================
        // 1. ARTICULATED SUBMODEL: DEPLOYABLE BASE STABILIZER TAIL FIN
        //    Hinge pivot at (0,0,0), extends radially along +X (Span = 0.66 m),
        //    folds FORWARD smoothly via ROT 0 -84 <rollDeg> into hull slot!
        // =====================================================================
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "arrow4_tail_fin" } });
        void AddTailFin(GeometryElement el)
        {
            el.Layer = layerFins;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "arrow4_tail_fin" });
            tailFinEls++;
        }

        // Diamond-beveled supersonic swept delta stabilizer airfoil (root z=[0..+0.34], tip z=[0..+0.19])
        EmitAirfoilFinBlade(AddTailFin, "a4_fin_composite",
            xRoot: 0.015, xTip: TailFinSpan,
            zLeadRoot: 0.34, zTrailRoot: 0.00,
            zLeadTip: 0.19,  zTrailTip: 0.00,
            halfThickRoot: 0.030, halfThickTip: 0.009);
        // Forged titanium hinge knuckle pin & actuator collar right at pivot (0,0,0)
        AddTailFin(new CylElement { Material = "a4_titanium", Position = new Vec3(0.0, 0.0, 0.02), Radius = 0.038, Length = 0.098, Segments = 14 });
        AddTailFin(new CylElement { Material = "a4_bronze",   Position = new Vec3(0.0, 0.0, 0.02), Radius = 0.044, Length = 0.024, Segments = 14 });
        // Structural root stiffener rib + wingtip telemetry fairing pod!
        AddTailFin(new BoxElement { Material = "a4_gunmetal", Position = new Vec3(0.16, 0.0, 0.16), Size = new Vec3(0.26, 0.052, 0.040) });
        AddTailFin(new CylElement { Material = "a4_titanium", Position = new Vec3(TailFinSpan + 0.01, 0.0, 0.095), Radius = 0.016, Length = 0.25, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
        AddTailFin(new BoxElement { Material = "a4_beacon_amber", Position = new Vec3(TailFinSpan + 0.01, 0.0, 0.21), Size = new Vec3(0.020, 0.020, 0.028) });
        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        // =====================================================================
        // 2. ARTICULATED SUBMODEL: DEPLOYABLE FORWARD GUIDANCE CANARD FIN
        //    Hinge pivot at (0,0,0), extends radially along +X (Span = 0.38 m),
        //    folds AFT smoothly via ROT 0 +84 <rollDeg> flush into forward pocket!
        // =====================================================================
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "arrow4_canard_fin" } });
        void AddCanardFin(GeometryElement el)
        {
            el.Layer = layerFins;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "arrow4_canard_fin" });
            canardFinEls++;
        }

        // Razor-swept high-G guidance control canard airfoil (root z=[-0.26..0.00], tip z=[-0.22..-0.08])
        EmitAirfoilFinBlade(AddCanardFin, "a4_fin_composite",
            xRoot: 0.012, xTip: CanardFinSpan,
            zLeadRoot: 0.00,   zTrailRoot: -0.26,
            zLeadTip: -0.08,   zTrailTip: -0.22,
            halfThickRoot: 0.020, halfThickTip: 0.007);
        // Titanium servo spindle shaft & bronze bearing collar at canard hinge (0,0,0)
        AddCanardFin(new CylElement { Material = "a4_titanium", Position = new Vec3(0.0, 0.0, -0.02), Radius = 0.028, Length = 0.075, Segments = 14 });
        AddCanardFin(new CylElement { Material = "a4_chrome",   Position = new Vec3(0.08, 0.0, -0.11), Radius = 0.014, Length = 0.14, Segments = 10, RotationDeg = new Vec3(0, 0, 90) });
        AddCanardFin(new CylElement { Material = "a4_gunmetal", Position = new Vec3(CanardFinSpan + 0.008, 0.0, -0.15), Radius = 0.011, Length = 0.16, Segments = 8, RotationDeg = new Vec3(90, 0, 0) });
        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        // Instantiate all 8 articulated deployable fins (4 base stabilizers + 4 upper guidance canards)!
        double tailFoldDeg   = stowed ? -88.0 : 0.0;
        double canardFoldDeg = stowed ?  86.0 : 0.0;

        for (int i = 0; i < CruciformAnglesDeg.Length; i++)
        {
            double angDeg = CruciformAnglesDeg[i];
            double rad = angDeg * System.Math.PI / 180.0;
            double hx = System.Math.Cos(rad) * FinHingeRadius;
            double hy = System.Math.Sin(rad) * FinHingeRadius;

            AddRoot(new RefElement
            {
                Target = "#arrow4_tail_fin",
                Position = new Vec3(hx, hy, TailFinHingeZ),
                RotationDeg = new Vec3(0, tailFoldDeg, angDeg)
            }, layerFins);
            AddRoot(new PtElement { Name = $"tail_fin_hinge_{i}", Position = new Vec3(hx, hy, TailFinHingeZ) }, layerFins);

            AddRoot(new RefElement
            {
                Target = "#arrow4_canard_fin",
                Position = new Vec3(hx, hy, CanardFinHingeZ),
                RotationDeg = new Vec3(0, canardFoldDeg, angDeg)
            }, layerFins);
            AddRoot(new PtElement { Name = $"canard_hinge_{i}", Position = new Vec3(hx, hy, CanardFinHingeZ) }, layerFins);
        }

        // =====================================================================
        // 3. SIGNATURE CRIMSON-RED PARABOLIC OGIVE WARHEAD NOSECONE (Z = +1.85..+3.25 m)
        //    High-resolution 28-segment multi-station tangent ogive + TAG laser seeker apex!
        // =====================================================================
        const int segs = 28;
        (double Z, double R)[] noseProfile =
        [
            (1.85, BodyRadius),
            (2.05, 0.302),
            (2.26, 0.284),
            (2.47, 0.254),
            (2.68, 0.212),
            (2.88, 0.158),
            (3.05, 0.102),
            (3.17, 0.056)
        ];
        EmitLoftedRevolution(AddRoot, "a4_nose_crimson", noseProfile, segs, vStart: 1.0, vEnd: 0.0);

        // Polished Titanium TAG Laser/Optical Homing Seeker Cap & Glowing Cyan Seeker Aperture (Z = +3.17..+3.25 m)
        EmitLoftedRevolution(AddRoot, "a4_titanium", [(3.165, 0.058), (3.215, 0.042), (3.245, 0.024)], 22, 0, 1);
        AddRoot(new CylElement { Material = "a4_seeker_cyan", Position = new Vec3(0, 0, 3.242), Radius = 0.022, Length = 0.016, Segments = 18, RotationDeg = new Vec3(90, 0, 0) }, layerDet);
        // Machined Bronze Thermal Separation Collar & 4 Recessed Static Pressure Pitot Ports on Nose
        AddRoot(new CylElement { Material = "a4_bronze",   Position = new Vec3(0, 0, 1.855), Radius = BodyRadius + 0.010, Length = 0.042, Segments = 28, RotationDeg = new Vec3(90, 0, 0) }, layerDet);
        AddRoot(new CylElement { Material = "a4_gunmetal", Position = new Vec3(0, 0, 1.815), Radius = BodyRadius + 0.008, Length = 0.036, Segments = 28, RotationDeg = new Vec3(90, 0, 0) }, layerDet);
        foreach (double pDeg in new[] { 0.0, 90.0, 180.0, 270.0 })
        {
            double pr = pDeg * System.Math.PI / 180.0;
            AddRoot(new BoxElement
            {
                Material = "a4_gunmetal",
                Position = new Vec3(System.Math.Cos(pr) * 0.278, System.Math.Sin(pr) * 0.278, 2.28),
                Size = new Vec3(0.032, 0.032, 0.12),
                RotationDeg = new Vec3(0, 0, pDeg)
            }, layerDet);
            AddRoot(new CylElement
            {
                Material = "a4_chrome",
                Position = new Vec3(System.Math.Cos(pr) * 0.285, System.Math.Sin(pr) * 0.285, 2.38),
                Radius = 0.007,
                Length = 0.10,
                Segments = 8,
                RotationDeg = new Vec3(90, 0, 0)
            }, layerDet);
        }

        // =====================================================================
        // 4. HIGH-RESOLUTION STEPPED AEROSPACE FUSELAGE & PAYLOAD CASING (Z = -2.92..+1.85 m)
        //    28-segment multi-section body with forged launch-rail sabot rings & recessed fin bays!
        // =====================================================================
        (double Z, double R)[] bodyProfile =
        [
            (-2.92, 0.275),  // Boat-tail aft taper into rocket nozzle collar
            (-2.82, 0.304),
            (-2.10, 0.308),  // Aft stabilizer fin-box section
            (-1.98, 0.314),  // Interstage reinforcement step
            (-1.20, 0.312),  // Solid-propellant sustainer motor casing
            (-1.12, 0.306),  // Recessed telemetry coupler groove
            (-0.98, 0.312),
            ( 0.62, 0.312),  // Heavy Arrow IV 200-kg warhead payload bay
            ( 0.72, 0.305),  // Forward guidance bay neck
            ( 1.85, BodyRadius)
        ];
        EmitLoftedRevolution(AddRoot, "a4_body_armor", bodyProfile, segs, vStart: 0.0, vEnd: 1.0);

        // =====================================================================
        // 5. INDUSTRIAL GREEBLING: LAUNCH SABOT RINGS, AVIONICS RACEWAYS, FIN HOUSINGS,
        //    INSPECTION HATCHES, UMBILICAL CONNECTORS & THERMAL VENTS!
        // =====================================================================
        // 3 Heavy Forged Titanium Launch-Tube Guide Sabot Collars with 4 Machined Slide-Shoes each
        foreach (double sz in new[] { -1.90, -0.35, 0.88 })
        {
            AddRoot(new CylElement { Material = "a4_titanium", Position = new Vec3(0, 0, sz), Radius = 0.324, Length = 0.085, Segments = 28, RotationDeg = new Vec3(90, 0, 0) }, layerDet);
            AddRoot(new CylElement { Material = "a4_gunmetal", Position = new Vec3(0, 0, sz + 0.052), Radius = 0.318, Length = 0.022, Segments = 28, RotationDeg = new Vec3(90, 0, 0) }, layerDet);
            AddRoot(new CylElement { Material = "a4_gunmetal", Position = new Vec3(0, 0, sz - 0.052), Radius = 0.318, Length = 0.022, Segments = 28, RotationDeg = new Vec3(90, 0, 0) }, layerDet);
            // 4 Cardinal Launch-Rail Rider Shoes (at 0/90/180/270 deg — clear of the 45-deg X-cruciform fins!)
            foreach (double rDeg in new[] { 0.0, 90.0, 180.0, 270.0 })
            {
                double rr = rDeg * System.Math.PI / 180.0;
                AddRoot(new BoxElement
                {
                    Material = "a4_bronze",
                    Position = new Vec3(System.Math.Cos(rr) * 0.332, System.Math.Sin(rr) * 0.332, sz),
                    Size = new Vec3(0.024, 0.058, 0.135),
                    RotationDeg = new Vec3(0, 0, rDeg)
                }, layerDet);
            }
        }

        // Twin Dorsal & Ventral Armored Avionics Data-Bus Cable Raceways (0 deg & 180 deg / 90 deg & 270 deg)
        foreach (double cDeg in new[] { 90.0, 270.0 })
        {
            double cr = cDeg * System.Math.PI / 180.0;
            double cx = System.Math.Cos(cr) * 0.322;
            double cy = System.Math.Sin(cr) * 0.322;
            // Armored spine duct running from guidance section to booster TVC actuators
            AddRoot(new BoxElement { Material = "a4_gunmetal", Position = new Vec3(cx, cy, -0.52), Size = new Vec3(0.036, 0.072, 4.10), RotationDeg = new Vec3(0, 0, cDeg) }, layerDet);
            AddRoot(new BoxElement { Material = "a4_titanium", Position = new Vec3(System.Math.Cos(cr) * 0.338, System.Math.Sin(cr) * 0.338, -0.52), Size = new Vec3(0.012, 0.038, 3.92), RotationDeg = new Vec3(0, 0, cDeg) }, layerDet);
            // Machined clamp brackets every 0.58 m along the cable raceway
            for (double cz = -2.35; cz <= 1.35; cz += 0.58)
            {
                AddRoot(new BoxElement
                {
                    Material = "a4_bronze",
                    Position = new Vec3(System.Math.Cos(cr) * 0.328, System.Math.Sin(cr) * 0.328, cz),
                    Size = new Vec3(0.036, 0.092, 0.044),
                    RotationDeg = new Vec3(0, 0, cDeg)
                }, layerDet);
            }
        }

        // Port & Starboard Mid-Body Armored Service Hatches, Pneumatic Pressure Lines & Umbilical Quick-Disconnects (0 deg & 180 deg)
        foreach (double sDeg in new[] { 0.0, 180.0 })
        {
            double sr = sDeg * System.Math.PI / 180.0;
            double sx = System.Math.Cos(sr);
            // Recessed avionics umbilical plug housing at Z = -0.95 m
            AddRoot(new BoxElement { Material = "a4_gunmetal", Position = new Vec3(sx * 0.312, 0, -0.95), Size = new Vec3(0.028, 0.14, 0.24) }, layerDet);
            AddRoot(new CylElement { Material = "a4_bronze",   Position = new Vec3(sx * 0.328, 0, -0.95), Radius = 0.038, Length = 0.026, Segments = 14, RotationDeg = new Vec3(0, 0, 90) }, layerDet);
            AddRoot(new CylElement { Material = "a4_chrome",   Position = new Vec3(sx * 0.336, 0.045, -1.01), Radius = 0.012, Length = 0.024, Segments = 10, RotationDeg = new Vec3(0, 0, 90) }, layerDet);
            // External braided steel propellant pressure pipe bridging interstage (Z = -1.78..-0.42 m)
            AddRoot(new CylElement { Material = "a4_chrome",   Position = new Vec3(sx * 0.326, 0.06, -1.10), Radius = 0.013, Length = 1.24, Segments = 10, RotationDeg = new Vec3(90, 0, 0) }, layerDet);
            AddRoot(new CylElement { Material = "a4_titanium", Position = new Vec3(sx * 0.326, -0.06, -1.10), Radius = 0.013, Length = 1.24, Segments = 10, RotationDeg = new Vec3(90, 0, 0) }, layerDet);
            // Forward warhead arming fuse bay & glowing amber safe/arm status LED (Z = +0.28 m)
            AddRoot(new BoxElement { Material = "a4_gunmetal",     Position = new Vec3(sx * 0.312, 0, 0.28), Size = new Vec3(0.026, 0.12, 0.26) }, layerDet);
            AddRoot(new BoxElement { Material = "a4_beacon_amber", Position = new Vec3(sx * 0.326, 0, 0.28), Size = new Vec3(0.010, 0.028, 0.075) }, layerDet);
        }

        // 4 Sculpted Armored Fin-Deployment Hinge Fairings & Stowage Channel Guards at 45/135/225/315 deg!
        foreach (double angDeg in CruciformAnglesDeg)
        {
            double rad = angDeg * System.Math.PI / 180.0;
            double cx = System.Math.Cos(rad);
            double cy = System.Math.Sin(rad);
            // Aft Tail-Fin Armored Hinge Housing & Longitudinal Stowage Rail
            AddRoot(new BoxElement { Material = "a4_gunmetal", Position = new Vec3(cx * 0.308, cy * 0.308, TailFinHingeZ + 0.12), Size = new Vec3(0.056, 0.095, 0.44), RotationDeg = new Vec3(0, 0, angDeg) }, layerDet);
            AddRoot(new BoxElement { Material = "a4_titanium", Position = new Vec3(cx * 0.322, cy * 0.322, TailFinHingeZ + 0.40), Size = new Vec3(0.026, 0.064, 0.16), RotationDeg = new Vec3(0, 0, angDeg) }, layerDet);
            // Forward Canard Servo Actuator Pod & Aero Fairing Blister
            AddRoot(new BoxElement { Material = "a4_gunmetal", Position = new Vec3(cx * 0.308, cy * 0.308, CanardFinHingeZ - 0.11), Size = new Vec3(0.048, 0.078, 0.34), RotationDeg = new Vec3(0, 0, angDeg) }, layerDet);
            AddRoot(new BoxElement { Material = "a4_bronze",   Position = new Vec3(cx * 0.326, cy * 0.326, CanardFinHingeZ + 0.04), Size = new Vec3(0.022, 0.054, 0.06), RotationDeg = new Vec3(0, 0, angDeg) }, layerDet);
        }

        // =====================================================================
        // 6. SCULPTED HOLLOW CONVERGENT-DIVERGENT SOLID-PROPELLANT ROCKET NOZZLE BELL
        //    (Z = -3.45..-2.92 m, 28-segment tungsten outer bell + hollow inner cone + glowing throat!)
        // =====================================================================
        (double Z, double R)[] nozzleOuterProfile =
        [
            (-3.45, 0.264), // Flared tungsten exit lip
            (-3.41, 0.268),
            (-3.36, 0.252),
            (-3.20, 0.214),
            (-3.04, 0.178), // Convergent throat pinch
            (-2.92, 0.275)  // Aft motor bulkhead flange
        ];
        EmitLoftedRevolution(AddRoot, "a4_tungsten", nozzleOuterProfile, segs, 0, 1);

        // Hollow Titanium Exit Lip Bevel + Deep Recessed Inner Expansion Cone exposing the glowing throat core!
        (double Z, double R)[] nozzleLipAndInner =
        [
            (-3.45, 0.264), // Outer rim
            (-3.45, 0.236), // Machined thick nozzle wall rim face
            (-3.20, 0.168)  // Deep tapered inner exhaust cone leading directly to fiery throat!
        ];
        EmitLoftedRevolution(AddRoot, "a4_titanium", nozzleLipAndInner, segs, 0, 1);

        // Reinforced external bronze compression band + 8 radial Thrust-Vectoring Control (TVC) hydraulic pistons!
        EmitLoftedRevolution(AddRoot, "a4_bronze", [(-3.24, 0.228), (-3.20, 0.228)], segs, 0, 1);
        for (int s = 0; s < 8; s++)
        {
            double ang = s * 45.0;
            double r = ang * System.Math.PI / 180.0;
            AddRoot(new CylElement
            {
                Material = (s % 2 == 0) ? "a4_chrome" : "a4_titanium",
                Position = new Vec3(System.Math.Cos(r) * 0.236, System.Math.Sin(r) * 0.236, -3.14),
                Radius = 0.014,
                Length = 0.42,
                Segments = 10,
                RotationDeg = new Vec3(90, 0, 0)
            }, layerDet);
        }

        // Recessed Fiery Solid-Propellant Rocket Throat Core Disc (`arrow4_nozzle_glow.png`, visible inside hollow bell!)
        EmitNozzleGlowDisc(AddRoot, "a4_nozzle_glow", z: -3.20, radius: 0.168, segs: 24);

        // =====================================================================
        // 7. RIGGING ANCHOR POINTS FOR LAUNCH & FILM STUDIO ANIMATION!
        // =====================================================================
        AddRoot(new PtElement { Name = "nose_tip",       Position = new Vec3(0, 0, NoseTipZ) }, layerDet);
        AddRoot(new PtElement { Name = "exhaust_nozzle", Position = new Vec3(0, 0, NozzleExitZ) }, layerDet);
        AddRoot(new PtElement { Name = "center_of_mass", Position = new Vec3(0, 0, -0.15) }, layerDet);

        string modeTag = stowed ? "STOWED (TUBE-LOADED, FINS FOLDED)" : "DEPLOYED (FLIGHT, X-CRUCIFORM FINS OPEN)";
        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine($"# ARROW IV ASSAULT VEHICLE — HEAVY ARTILLERY HOMING MISSILE ({modeTag})");
        sb.AppendLine($"# Length: 6.70 m | Fuselage Diameter: 0.62 m | Deployed Span: 1.93 m (Tail) / 1.37 m (Canard)");
        sb.AppendLine("# Rigging: Rotate #arrow4_tail_fin Y from -84 -> 0 deg; #arrow4_canard_fin Y from +84 -> 0 deg");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var line in doc.Lines)
        {
            if (line.Element is null) continue;
            string indent = line.SubmodelScope is not null ? "  " : "";
            sb.AppendLine(TdcadSerializer.SerializeElement(line.Element, indent: indent));
        }
        return (sb.ToString(), totalEls, tailFinEls, canardFinEls);
    }

    private static void EmitLoftedRevolution(
        Action<GeometryElement, string> add, string mat,
        (double Z, double R)[] profile, int segs, double vStart, double vEnd)
    {
        double zMin = profile[0].Z;
        double zMax = profile[^1].Z;
        double zSpan = System.Math.Abs(zMax - zMin) > 1e-6 ? (zMax - zMin) : 1.0;

        for (int s = 0; s < profile.Length - 1; s++)
        {
            double z0 = profile[s].Z, r0 = profile[s].R;
            double z1 = profile[s + 1].Z, r1 = profile[s + 1].R;
            // Map V strictly proportional to physical Z so ordnance bands & panel seams never stretch across short bevels!
            double t0 = (z0 - zMin) / zSpan;
            double t1 = (z1 - zMin) / zSpan;
            double v0 = vStart + (vEnd - vStart) * t0;
            double v1 = vStart + (vEnd - vStart) * t1;

            for (int i = 0; i < segs; i++)
            {
                double a0 = i * (2.0 * System.Math.PI / segs);
                double a1 = (i + 1) * (2.0 * System.Math.PI / segs);
                double u0 = i / (double)segs;
                double u1 = (i + 1) / (double)segs;

                Vec3 p00 = new(System.Math.Cos(a0) * r0, System.Math.Sin(a0) * r0, z0);
                Vec3 p10 = new(System.Math.Cos(a1) * r0, System.Math.Sin(a1) * r0, z0);
                Vec3 p11 = new(System.Math.Cos(a1) * r1, System.Math.Sin(a1) * r1, z1);
                Vec3 p01 = new(System.Math.Cos(a0) * r1, System.Math.Sin(a0) * r1, z1);

                add(new QuadElement
                {
                    Material = mat,
                    P1 = p00, P2 = p10, P3 = p11, P4 = p01,
                    HasExplicitUv = true,
                    Uv1 = new(u0, v0), Uv2 = new(u1, v0), Uv3 = new(u1, v1), Uv4 = new(u0, v1)
                }, "arrow4_missile_body");
            }
        }
    }

    /// <summary>
    /// Emits a sharp supersonic diamond-beveled airfoil fin blade extending along +X from xRoot..xTip
    /// with crisp leading/trailing edges and UV mapping (u=chord 0..1, v=span 0..1).
    /// </summary>
    private static void EmitAirfoilFinBlade(
        Action<GeometryElement> add, string mat,
        double xRoot, double xTip,
        double zLeadRoot, double zTrailRoot,
        double zLeadTip, double zTrailTip,
        double halfThickRoot, double halfThickTip)
    {
        double zMidRoot = zTrailRoot + (zLeadRoot - zTrailRoot) * 0.62;
        double zMidTip  = zTrailTip  + (zLeadTip  - zTrailTip)  * 0.62;

        Vec3 rLead  = new(xRoot,  0.0,           zLeadRoot);
        Vec3 rTrail = new(xRoot,  0.0,           zTrailRoot);
        Vec3 rTop   = new(xRoot,  halfThickRoot, zMidRoot);
        Vec3 rBot   = new(xRoot, -halfThickRoot, zMidRoot);

        Vec3 tLead  = new(xTip,  0.0,          zLeadTip);
        Vec3 tTrail = new(xTip,  0.0,          zTrailTip);
        Vec3 tTop   = new(xTip,  halfThickTip, zMidTip);
        Vec3 tBot   = new(xTip, -halfThickTip, zMidTip);

        void Q(Vec3 a, Vec3 b, Vec3 c, Vec3 d, double ua, double ub, double uc, double ud, double va, double vb, double vc, double vd) =>
            add(new QuadElement
            {
                Material = mat, P1 = a, P2 = b, P3 = c, P4 = d,
                HasExplicitUv = true,
                Uv1 = new(ua, va), Uv2 = new(ub, vb), Uv3 = new(uc, vc), Uv4 = new(ud, vd)
            });

        // Upper bevel facets (+Y side): leading bevel & trailing bevel (v=1 at root -> v=0 at tip matches OpenGL bottom-up PNG!)
        Q(rLead,  tLead,  tTop,   rTop,   1.0, 1.0, 0.62, 0.62, 1.0, 0.0, 0.0, 1.0);
        Q(rTop,   tTop,   tTrail, rTrail, 0.62, 0.62, 0.0, 0.0, 1.0, 0.0, 0.0, 1.0);
        // Lower bevel facets (-Y side): leading bevel & trailing bevel
        Q(rBot,   tBot,   tLead,  rLead,  0.62, 0.62, 1.0, 1.0, 1.0, 0.0, 0.0, 1.0);
        Q(rTrail, tTrail, tBot,   rBot,   0.0, 0.0, 0.62, 0.62, 1.0, 0.0, 0.0, 1.0);
        // Sealed tip cap & root cap
        Q(tLead,  tBot,   tTrail, tTop,   1.0, 0.62, 0.0, 0.62, 0.0, 0.0, 0.0, 0.0);
        Q(rLead,  rTop,   rTrail, rBot,   1.0, 0.62, 0.0, 0.62, 1.0, 1.0, 1.0, 1.0);
    }

    private static void EmitNozzleGlowDisc(Action<GeometryElement, string> add, string mat, double z, double radius, int segs)
    {
        Vec3 center = new(0, 0, z);
        for (int i = 0; i < segs; i++)
        {
            double a0 = i * (2.0 * System.Math.PI / segs);
            double a1 = (i + 1) * (2.0 * System.Math.PI / segs);
            double c0 = System.Math.Cos(a0), s0 = System.Math.Sin(a0);
            double c1 = System.Math.Cos(a1), s1 = System.Math.Sin(a1);
            add(new TriElement
            {
                Material = mat,
                P1 = center,
                P2 = new Vec3(c1 * radius, s1 * radius, z),
                P3 = new Vec3(c0 * radius, s0 * radius, z),
                HasExplicitUv = true,
                Uv1 = new(0.5, 0.5),
                Uv2 = new(0.5 + 0.5 * c1, 0.5 + 0.5 * s1),
                Uv3 = new(0.5 + 0.5 * c0, 0.5 + 0.5 * s0)
            }, "arrow4_missile_detail");
        }
    }
}
