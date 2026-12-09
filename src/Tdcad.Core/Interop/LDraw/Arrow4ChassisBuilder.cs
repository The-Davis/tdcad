using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record Arrow4ChassisBuildReport(
    string ChassisPath,
    string TexturesDirectory,
    int NewTextureFilesGenerated,
    int TotalElements,
    int RoadwheelCount,
    int SprocketCount,
    int TrackLinkCount,
    double TrackLoopPerimeterMeters);

/// <summary>
/// Builds the high-resolution, muddy-camouflage modernized heavy tracked artillery tank chassis
/// (<c>ArrowIVTankChassis_Modernized.tdcad</c>) for the <b>Arrow IV Assault Vehicle</b>.
/// <para>
/// Preserves the exact local origin (<c>Cx = -0.5625</c>, mounted at <c>POS 0.5625 -1.05 4.6875</c> in <c>Arrow-IVTank.tdcad</c>),
/// ground contact plane (<c>Y = -2.18 m</c>), and artillery turntable mount (<c>X = -0.5625, Y = +1.35, Z = -5.1875</c>)
/// mating cleanly beneath the 8-tube modernized Arrow IV missile launcher, while packaging 4 fully articulated inline
/// sub-models ready for Film Studio tracked-vehicle animation:
/// <list type="bullet">
///   <item><c>#arrow4_roadwheel</c> (×12 — 6 per side, spinning around local X)</item>
///   <item><c>#arrow4_drive_sprocket</c> (×4 — 2 toothed drive sprockets &amp; 2 rear idlers, spinning around local X)</item>
///   <item><c>#arrow4_track_link</c> (×112 — 56 sculpted 3D grouser track shoes per side moving along <see cref="EvaluateTrackLoop"/>)</item>
///   <item><c>#arrow4_side_laser_turret</c> (×2 — independently rotating port &amp; starboard twin small-laser dome turrets)</item>
/// </list>
/// Plus a fixed (non-rotating) armored twin medium-laser battery recessed into the sloped front glacis!
/// </para>
/// </summary>
public static class Arrow4ChassisBuilder
{
    public const string ChassisFileName = "ArrowIVTankChassis_Modernized.tdcad";

    // Exact Chassis-local alignment constants (mounted at POS +0.5625 -1.05 +4.6875 in Arrow-IVTank.tdcad)
    public const double Cx = -0.5625;
    public const double TrackOffsetX = 2.42;            // Left track X = +1.8575, Right track X = -2.9825
    public const double RoadwheelY = -1.68;
    public const double RoadwheelRadius = 0.43;
    public const double SprocketY = -1.24;
    public const double SprocketRadius = 0.44;
    public const double FrontSprocketZ = -0.22;
    public const double RearSprocketZ  = -8.02;
    public const double TrackBottomY   = -2.15;
    public const double TrackTopY      = -0.77;
    public const int LinksPerSide      = 56;

    public static readonly double[] RoadwheelZs = [-1.500, -2.625, -3.750, -4.875, -6.000, -7.125];
    public static readonly Vec3 TurntablePivotLocal   = new(Cx, 1.35, -5.1875);
    public static readonly Vec3 SideLaserLeftPivot    = new(Cx + 1.66, 0.44, -2.92);
    public static readonly Vec3 SideLaserRightPivot   = new(Cx - 1.66, 0.44, -2.92);

    // Closed analytical track loop polyline waypoints (Z, Y) tracing clockwise around the roadwheels & sprockets
    private static readonly (double Z, double Y)[] TrackLoopNodes = BuildTrackLoopPolygon();
    public static readonly double TrackLoopPerimeter = ComputeLoopPerimeter(TrackLoopNodes);

    public static Arrow4ChassisBuildReport BuildStandaloneChassis(string arrow4ModelDir, bool updateRootTank = true)
    {
        Directory.CreateDirectory(arrow4ModelDir);
        string texDir = Path.Combine(arrow4ModelDir, "textures");
        int newTex = IndustrialTextureGenerator.GenerateArrow4ChassisTextures(texDir);

        string outPath = Path.Combine(arrow4ModelDir, ChassisFileName);
        var (src, totalEls) = BuildChassisTdcad();
        File.WriteAllText(outPath, src, Encoding.UTF8);

        if (updateRootTank)
            UpdateRootTankRef(Path.Combine(arrow4ModelDir, "Arrow-IVTank.tdcad"));

        return new Arrow4ChassisBuildReport(
            outPath,
            texDir,
            newTex,
            totalEls,
            RoadwheelCount: RoadwheelZs.Length * 2,
            SprocketCount: 4,
            TrackLinkCount: LinksPerSide * 2,
            TrackLoopPerimeterMeters: System.Math.Round(TrackLoopPerimeter, 3));
    }

    private static void UpdateRootTankRef(string rootPath)
    {
        if (!File.Exists(rootPath)) return;
        string txt = File.ReadAllText(rootPath);
        txt = txt.Replace("REF ArrowIVTankChassis.tdcad ", $"REF {ChassisFileName} ", StringComparison.OrdinalIgnoreCase);
        File.WriteAllText(rootPath, txt, Encoding.UTF8);
    }

    /// <summary>
    /// Analytically evaluates the position (<c>z</c>, <c>y</c>) and surface tangent pitch (<c>pitchDeg</c>)
    /// for any arc-length <paramref name="arcDistMeters"/> around the closed tracked suspension loop.
    /// Used both at build time to place all 112 3D track links and in Film Studio to animate crawling treads!
    /// </summary>
    public static void EvaluateTrackLoop(double arcDistMeters, out double z, out double y, out double pitchDeg)
    {
        double p = TrackLoopPerimeter;
        double s = ((arcDistMeters % p) + p) % p;

        int n = TrackLoopNodes.Length;
        double acc = 0.0;
        for (int i = 0; i < n; i++)
        {
            var a = TrackLoopNodes[i];
            var b = TrackLoopNodes[(i + 1) % n];
            double dz = b.Z - a.Z;
            double dy = b.Y - a.Y;
            double seg = System.Math.Sqrt(dz * dz + dy * dy);
            if (s <= acc + seg || i == n - 1)
            {
                double t = seg > 1e-6 ? System.Math.Clamp((s - acc) / seg, 0.0, 1.0) : 0.0;
                z = a.Z + dz * t;
                y = a.Y + dy * t;
                // RotationX(pitchDeg) maps local +Z (0,0,1) -> (0, -sin(p), cos(p)), so pitchDeg = -atan2(dy, dz)!
                pitchDeg = -System.Math.Atan2(dy, dz) * 180.0 / System.Math.PI;
                return;
            }
            acc += seg;
        }
        z = TrackLoopNodes[0].Z;
        y = TrackLoopNodes[0].Y;
        pitchDeg = 0.0;
    }

    private static (double Z, double Y)[] BuildTrackLoopPolygon()
    {
        var pts = new List<(double Z, double Y)>();
        // 1. Top return run going FORWARD (+Z) from rear idler top -> front sprocket top
        pts.Add((RearSprocketZ, TrackTopY));
        pts.Add((FrontSprocketZ, TrackTopY));
        // 2. Front drive sprocket arc wrapping down from +90 deg -> -52 deg (smooth 6-step arc)
        double rArc = SprocketRadius + 0.04;
        for (int k = 1; k <= 6; k++)
        {
            double ang = (90.0 - k * (142.0 / 6.0)) * System.Math.PI / 180.0;
            pts.Add((FrontSprocketZ + System.Math.Cos(ang) * rArc, SprocketY + System.Math.Sin(ang) * rArc));
        }
        // 3. Front climbing slope down to first roadwheel bottom & flat ground run going AFT (-Z)
        pts.Add((RoadwheelZs[0], TrackBottomY));
        pts.Add((RoadwheelZs[^1], TrackBottomY));
        // 4. Rear idler arc wrapping up from -128 deg -> -270 deg (+90 deg) (smooth 6-step arc)
        for (int k = 1; k <= 5; k++)
        {
            double ang = (-128.0 - k * (142.0 / 6.0)) * System.Math.PI / 180.0;
            pts.Add((RearSprocketZ + System.Math.Cos(ang) * rArc, SprocketY + System.Math.Sin(ang) * rArc));
        }
        return [.. pts];
    }

    private static double ComputeLoopPerimeter((double Z, double Y)[] nodes)
    {
        double total = 0.0;
        for (int i = 0; i < nodes.Length; i++)
        {
            var a = nodes[i];
            var b = nodes[(i + 1) % nodes.Length];
            double dz = b.Z - a.Z, dy = b.Y - a.Y;
            total += System.Math.Sqrt(dz * dz + dy * dy);
        }
        return total;
    }

    private static (string Source, int TotalElements) BuildChassisTdcad()
    {
        const string layerHull    = "arrow4_chassis_hull";
        const string layerTracks  = "arrow4_chassis_tracks";
        const string layerWheels  = "arrow4_chassis_wheels";
        const string layerWeapons = "arrow4_chassis_weapons";

        var doc = new TdcadDocument { Unit = "meters" };
        void AddMat(string name, Color4 col, float rough, float metal, float emissive = 0f, string? tex = null)
        {
            var m = new MaterialDef { Name = name, Color = col, Roughness = rough, Metallic = metal, Emissive = emissive, TexturePath = tex };
            doc.Materials[name] = m;
            doc.Lines.Add(new DocumentLine { Element = m });
        }

        // Cohesive Muddy Field Camouflage + Dark-Gray Armor + Forged Track Steel PBR Palette!
        AddMat("ac_camo_muddy",  new Color4(0.96f, 0.96f, 0.94f, 1f), 0.62f, 0.28f, 0f, "textures/arrow4_camo_muddy_olive.png");
        AddMat("ac_camo_skirt",  new Color4(0.96f, 0.96f, 0.94f, 1f), 0.66f, 0.26f, 0f, "textures/arrow4_camo_muddy_skirt.png");
        AddMat("ac_dark_armor",  new Color4(0.96f, 0.96f, 0.98f, 1f), 0.50f, 0.56f, 0f, "textures/arrow4_camo_dark_armor.png");
        AddMat("ac_track_steel", new Color4(0.96f, 0.96f, 0.96f, 1f), 0.68f, 0.64f, 0f, "textures/arrow4_track_steel.png");
        AddMat("ac_turntable",   new Color4(0.96f, 0.96f, 0.98f, 1f), 0.44f, 0.72f, 0f, "textures/arrow4_turntable_deck.png");
        AddMat("ac_louver",      new Color4(0.96f, 0.96f, 0.98f, 1f), 0.46f, 0.68f, 0f, "textures/arrow4_launcher_louver.png");

        // Hardware, Rubber Tires, Laser Optics & Lights
        AddMat("ac_steel",       new Color4(0.38f, 0.40f, 0.43f, 1f), 0.34f, 0.86f);
        AddMat("ac_gunmetal",    new Color4(0.22f, 0.24f, 0.27f, 1f), 0.32f, 0.88f);
        AddMat("ac_rubber",      new Color4(0.14f, 0.14f, 0.14f, 1f), 0.88f, 0.06f);
        AddMat("ac_bronze",      new Color4(0.60f, 0.44f, 0.26f, 1f), 0.28f, 0.88f);
        AddMat("ac_chrome",      new Color4(0.82f, 0.86f, 0.90f, 1f), 0.14f, 0.96f);
        AddMat("ac_armor_glass", new Color4(0.14f, 0.28f, 0.38f, 1f), 0.08f, 0.62f);
        AddMat("ac_laser_cyan",  new Color4(0.18f, 0.96f, 0.88f, 1f), 0.10f, 0.12f, 3.2f);
        AddMat("ac_laser_ruby",  new Color4(1.00f, 0.24f, 0.14f, 1f), 0.10f, 0.12f, 3.4f);
        AddMat("ac_headlamp",    new Color4(1.00f, 0.96f, 0.82f, 1f), 0.12f, 0.10f, 3.4f);
        AddMat("ac_taillight",   new Color4(1.00f, 0.18f, 0.12f, 1f), 0.14f, 0.10f, 2.8f);

        foreach (string l in new[] { layerHull, layerTracks, layerWheels, layerWeapons })
        {
            doc.Layers[l] = new LayerDef { Name = l };
            doc.Lines.Add(new DocumentLine { Element = doc.Layers[l] });
        }

        int totalEls = 0;
        void AddRoot(GeometryElement el, string? layer = null)
        {
            el.Layer = layer ?? layerHull;
            doc.Lines.Add(new DocumentLine { Element = el });
            totalEls++;
        }

        // =====================================================================
        // 1. ARTICULATED SUBMODEL: HEAVY DUAL-RIM ROADWHEEL (#arrow4_roadwheel)
        //    Axis along local X; spins cleanly around local X when animated!
        // =====================================================================
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "arrow4_roadwheel" } });
        void AddRoadwheel(GeometryElement el)
        {
            el.Layer = layerWheels;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "arrow4_roadwheel" });
        }

        // Dual heavy rubber-tired steel roadwheels separated by central track guide-horn trough!
        foreach (double ox in new[] { -0.24, 0.24 })
        {
            AddRoadwheel(new CylElement { Material = "ac_rubber",     Position = new Vec3(ox, 0, 0), Radius = RoadwheelRadius, Length = 0.24, Segments = 22, RotationDeg = new Vec3(0, 0, 90) });
            AddRoadwheel(new CylElement { Material = "ac_dark_armor", Position = new Vec3(ox, 0, 0), Radius = RoadwheelRadius - 0.065, Length = 0.26, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });
        }
        // Central connecting axle drum + protruding armored planetary hubcap & 6 radial lug bolts!
        AddRoadwheel(new CylElement { Material = "ac_steel",  Position = Vec3.Zero, Radius = 0.19, Length = 0.72, Segments = 18, RotationDeg = new Vec3(0, 0, 90) });
        AddRoadwheel(new CylElement { Material = "ac_bronze", Position = new Vec3(0.36, 0, 0), Radius = 0.145, Length = 0.08, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });
        AddRoadwheel(new CylElement { Material = "ac_steel",  Position = new Vec3(0.41, 0, 0), Radius = 0.095, Length = 0.06, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
        for (int b = 0; b < 6; b++)
        {
            double ang = b * 60.0 * System.Math.PI / 180.0;
            AddRoadwheel(new BoxElement
            {
                Material = "ac_chrome",
                Position = new Vec3(0.38, System.Math.Sin(ang) * 0.24, System.Math.Cos(ang) * 0.24),
                Size = new Vec3(0.04, 0.045, 0.045)
            });
        }
        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        // =====================================================================
        // 2. ARTICULATED SUBMODEL: TOOTHED DRIVE SPROCKET (#arrow4_drive_sprocket)
        //    12 forged drive teeth engaging the moving track links; spins around local X!
        // =====================================================================
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "arrow4_drive_sprocket" } });
        void AddSprocket(GeometryElement el)
        {
            el.Layer = layerWheels;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "arrow4_drive_sprocket" });
        }

        foreach (double ox in new[] { -0.28, 0.28 })
            AddSprocket(new CylElement { Material = "ac_steel", Position = new Vec3(ox, 0, 0), Radius = SprocketRadius - 0.05, Length = 0.10, Segments = 22, RotationDeg = new Vec3(0, 0, 90) });
        AddSprocket(new CylElement { Material = "ac_dark_armor", Position = Vec3.Zero, Radius = 0.28, Length = 0.72, Segments = 18, RotationDeg = new Vec3(0, 0, 90) });
        AddSprocket(new CylElement { Material = "ac_bronze",     Position = new Vec3(0.39, 0, 0), Radius = 0.18, Length = 0.10, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });
        // 12 Forged Sprocket Drive Teeth on both outer rings!
        for (int t = 0; t < 12; t++)
        {
            double deg = t * 30.0;
            double rad = deg * System.Math.PI / 180.0;
            double ty = System.Math.Sin(rad) * (SprocketRadius - 0.01);
            double tz = System.Math.Cos(rad) * (SprocketRadius - 0.01);
            foreach (double ox in new[] { -0.28, 0.28 })
            {
                AddSprocket(new BoxElement
                {
                    Material = "ac_steel",
                    Position = new Vec3(ox, ty, tz),
                    Size = new Vec3(0.085, 0.11, 0.075),
                    RotationDeg = new Vec3(-deg, 0, 0)
                });
            }
        }
        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        // =====================================================================
        // 3. ARTICULATED SUBMODEL: SCULPTED 3D TANK TRACK SHOE (#arrow4_track_link)
        //    Centered at (0,0,0), local +Z = forward tangent, +Y = outward tread normal!
        // =====================================================================
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "arrow4_track_link" } });
        void AddTrackLink(GeometryElement el)
        {
            el.Layer = layerTracks;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "arrow4_track_link" });
        }

        // Main heavy manganese-steel track link body (`0.92 m` wide x `0.26 m` pitch)
        AddTrackLink(new BoxElement { Material = "ac_track_steel", Position = new Vec3(0, 0.0, 0), Size = new Vec3(0.92, 0.055, 0.25) });
        // Dual raised armored grouser cleats biting into the mud!
        AddTrackLink(new BoxElement { Material = "ac_rubber", Position = new Vec3(-0.24, 0.042, 0), Size = new Vec3(0.32, 0.036, 0.17) });
        AddTrackLink(new BoxElement { Material = "ac_rubber", Position = new Vec3( 0.24, 0.042, 0), Size = new Vec3(0.32, 0.036, 0.17) });
        // End-connector steel track hinge pin & inner center guide tooth horn
        AddTrackLink(new CylElement { Material = "ac_steel", Position = new Vec3(0, 0.0, 0.13), Radius = 0.026, Length = 0.96, Segments = 8, RotationDeg = new Vec3(0, 0, 90) });
        AddTrackLink(new BoxElement { Material = "ac_steel", Position = new Vec3(0, -0.055, 0), Size = new Vec3(0.065, 0.075, 0.11) });
        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        // =====================================================================
        // 4. ARTICULATED SUBMODEL: ROTATING SIDE SMALL LASER TURRET (#arrow4_side_laser_turret)
        //    Upgrades the original 43898.dat inverted-dish cupolas into armored twin-laser turrets
        //    rotating freely around local Y!
        // =====================================================================
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "arrow4_side_laser_turret" } });
        void AddSideTurret(GeometryElement el)
        {
            el.Layer = layerWeapons;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "arrow4_side_laser_turret" });
        }

        // Machined bearing ring & bronze slewing collar at Y = 0
        AddSideTurret(new CylElement { Material = "ac_steel",  Position = new Vec3(0, 0.04, 0), Radius = 0.56, Length = 0.08, Segments = 22 });
        AddSideTurret(new CylElement { Material = "ac_bronze", Position = new Vec3(0, 0.09, 0), Radius = 0.52, Length = 0.04, Segments = 22 });
        // Sculpted multi-station armored cupola dome (honoring both 43898.dat dome & Matt Plog drawing!)
        EmitDomeCupola(AddSideTurret, "ac_dark_armor", centerY: 0.11, baseR: 0.50, height: 0.46, segs: 20);
        AddSideTurret(new CylElement { Material = "ac_camo_muddy", Position = new Vec3(0, 0.56, 0), Radius = 0.24, Length = 0.05, Segments = 18 });
        // Armored sensor viewport slit & twin-barrel weapon mantlet box facing local +Z
        AddSideTurret(new BoxElement { Material = "ac_gunmetal",   Position = new Vec3(0, 0.34, 0.36), Size = new Vec3(0.54, 0.26, 0.32) });
        AddSideTurret(new BoxElement { Material = "ac_armor_glass",Position = new Vec3(0, 0.48, 0.34), Size = new Vec3(0.28, 0.06, 0.06) });
        // Twin Heavy Heat-Shrouded Small Laser Barrels + Copper Coils + Glowing Cyan Emitter Lenses!
        foreach (double bx in new[] { -0.14, 0.14 })
        {
            AddSideTurret(new CylElement { Material = "ac_gunmetal",   Position = new Vec3(bx, 0.32, 0.72), Radius = 0.072, Length = 0.62, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            AddSideTurret(new CylElement { Material = "ac_bronze",     Position = new Vec3(bx, 0.32, 0.66), Radius = 0.082, Length = 0.07, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            AddSideTurret(new CylElement { Material = "ac_bronze",     Position = new Vec3(bx, 0.32, 0.86), Radius = 0.082, Length = 0.07, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            AddSideTurret(new CylElement { Material = "ac_steel",      Position = new Vec3(bx, 0.32, 1.08), Radius = 0.052, Length = 0.28, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            AddSideTurret(new CylElement { Material = "ac_laser_cyan", Position = new Vec3(bx, 0.32, 1.225), Radius = 0.036, Length = 0.02, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
        }
        // Rear cupola capacitor pack & stub antenna
        AddSideTurret(new BoxElement { Material = "ac_camo_muddy", Position = new Vec3(0, 0.30, -0.44), Size = new Vec3(0.44, 0.24, 0.22) });
        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        // =====================================================================
        // 5. INSTANTIATE ALL 12 ROADWHEELS, 4 SPROCKETS, 112 TRACK LINKS & 2 SIDE LASER TURRETS!
        // =====================================================================
        foreach (var (sideTag, sideSign, rotY) in new[] { ("L", 1.0, 0.0), ("R", -1.0, 180.0) })
        {
            double tx = Cx + sideSign * TrackOffsetX;

            // 6 Roadwheels per side + armored torsion-bar swing arms tying each wheel to the hull!
            for (int w = 0; w < RoadwheelZs.Length; w++)
            {
                double wz = RoadwheelZs[w];
                AddRoot(new RefElement { Target = "#arrow4_roadwheel", Position = new Vec3(tx, RoadwheelY, wz), RotationDeg = new Vec3(0, rotY, 0) }, layerWheels);
                AddRoot(new PtElement { Name = $"roadwheel_{sideTag}{w}", Position = new Vec3(tx, RoadwheelY, wz) }, layerWheels);
                // Heavy torsion-bar swing arm & suspension bogie bracket
                AddRoot(new BoxElement { Material = "ac_steel", Position = new Vec3(Cx + sideSign * 1.88, RoadwheelY + 0.16, wz - 0.14), Size = new Vec3(0.56, 0.16, 0.38), RotationDeg = new Vec3(22, 0, 0) }, layerHull);
            }

            // Front Drive Sprocket & Rear Idler Sprocket
            AddRoot(new RefElement { Target = "#arrow4_drive_sprocket", Position = new Vec3(tx, SprocketY, FrontSprocketZ), RotationDeg = new Vec3(0, rotY, 0) }, layerWheels);
            AddRoot(new RefElement { Target = "#arrow4_drive_sprocket", Position = new Vec3(tx, SprocketY, RearSprocketZ),  RotationDeg = new Vec3(0, rotY, 0) }, layerWheels);
            AddRoot(new PtElement { Name = $"sprocket_F{sideTag}", Position = new Vec3(tx, SprocketY, FrontSprocketZ) }, layerWheels);
            AddRoot(new PtElement { Name = $"sprocket_R{sideTag}", Position = new Vec3(tx, SprocketY, RearSprocketZ) }, layerWheels);

            // 56 Articulated 3D Track Shoes crawling continuously around the analytical oval loop!
            for (int k = 0; k < LinksPerSide; k++)
            {
                double dist = (k / (double)LinksPerSide) * TrackLoopPerimeter;
                EvaluateTrackLoop(dist, out double lz, out double ly, out double lPitch);
                AddRoot(new RefElement
                {
                    Target = "#arrow4_track_link",
                    Position = new Vec3(tx, ly, lz),
                    RotationDeg = new Vec3(lPitch, 0, 0)
                }, layerTracks);
            }

            // 3 Upper Return Rollers supporting the top track run inside the track tunnel
            foreach (double rz in new[] { -2.10, -4.30, -6.50 })
                AddRoot(new CylElement { Material = "ac_gunmetal", Position = new Vec3(tx, TrackTopY - 0.16, rz), Radius = 0.13, Length = 0.64, Segments = 14, RotationDeg = new Vec3(0, 0, 90) }, layerWheels);
        }

        // 2 Independently Rotating Side Small Laser Turrets (angled slightly outward in alert posture!)
        AddRoot(new RefElement { Target = "#arrow4_side_laser_turret", Position = SideLaserLeftPivot,  RotationDeg = new Vec3(0,  22, 0) }, layerWeapons);
        AddRoot(new RefElement { Target = "#arrow4_side_laser_turret", Position = SideLaserRightPivot, RotationDeg = new Vec3(0, -22, 0) }, layerWeapons);
        AddRoot(new PtElement { Name = "side_laser_pivot_L", Position = SideLaserLeftPivot }, layerWeapons);
        AddRoot(new PtElement { Name = "side_laser_pivot_R", Position = SideLaserRightPivot }, layerWeapons);

        // =====================================================================
        // 6. MAIN ARMORED HULL, SLOPED GLACIS, RIBBED FRONT BUMPER & TRACK SPONSONS
        //    Muddy Field Camouflage + Dark Charcoal-Gray Reinforced Trim!
        // =====================================================================
        // Lower Armored V-Belly Hull Tub running between the left & right track runs (Z = -8.25 .. +0.35 m)
        EmitLoftedHullBelt(AddRoot, "ac_dark_armor",
            z0: -8.35, z1: -0.10,
            yBot0: -1.62, yTop0: -0.44, hw0: 1.88, cham0: 0.24,
            yBot1: -1.62, yTop1: -0.44, hw1: 1.88, cham1: 0.24, uvScale: 0.36);
        EmitHullCap(AddRoot, "ac_dark_armor", -8.35, -1.62, -0.44, 1.88, 0.24, faceForward: false);
        AddRoot(new BoxElement { Material = "ac_steel", Position = new Vec3(Cx, -1.04, -8.38), Size = new Vec3(2.20, 0.72, 0.08) });

        // Sloped Lower Front Glacis Plate & Iconic Matt Plog Vertical-Ribbed Armored Chin Bumper (Z = -0.10 .. +1.05 m)!
        EmitLoftedHullBelt(AddRoot, "ac_camo_muddy",
            z0: -0.10, z1: 0.96,
            yBot0: -1.62, yTop0: -0.24, hw0: 1.94, cham0: 0.22,
            yBot1: -1.04, yTop1: -0.42, hw1: 1.84, cham1: 0.16, uvScale: 0.44);
        EmitHullCap(AddRoot, "ac_dark_armor", 0.96, -1.04, -0.42, 1.84, 0.16, faceForward: true);

        // Heavy Vertical-Ribbed Armored Dozer / Intake Bumper Bars across Front Nose (straight from Matt Plog drawing!)
        AddRoot(new BoxElement { Material = "ac_dark_armor", Position = new Vec3(Cx, -0.74, 1.02), Size = new Vec3(3.48, 0.46, 0.18) });
        for (int r = -5; r <= 5; r++)
        {
            AddRoot(new BoxElement
            {
                Material = "ac_steel",
                Position = new Vec3(Cx + r * 0.29, -0.74, 1.12),
                Size = new Vec3(0.085, 0.50, 0.16),
                RotationDeg = new Vec3(-14, 0, 0)
            });
        }
        // Forged front tow shackles & heavy recovery eyes
        foreach (double sx in new[] { -1.35, 1.35 })
            AddRoot(new BoxElement { Material = "ac_bronze", Position = new Vec3(Cx + sx, -0.92, 1.14), Size = new Vec3(0.18, 0.16, 0.24) });

        // Sloped Upper Front Armored Glacis Deck (Z = -2.45 .. +0.72 m, Y = -0.44 .. +0.46 m)
        EmitLoftedHullBelt(AddRoot, "ac_camo_muddy",
            z0: -2.55, z1: 0.72,
            yBot0: -0.44, yTop0: 0.46, hw0: 2.02, cham0: 0.18,
            yBot1: -0.44, yTop1: -0.22, hw1: 1.90, cham1: 0.14, uvScale: 0.38);

        // Main Mid & Rear Armored Hull Superstructure Deck (Z = -8.45 .. -2.50 m, Deck Top Y = +0.46 m!)
        EmitLoftedHullBelt(AddRoot, "ac_camo_muddy",
            z0: -8.45, z1: -2.50,
            yBot0: -0.44, yTop0: 0.46, hw0: 2.04, cham0: 0.16,
            yBot1: -0.44, yTop1: 0.46, hw1: 2.04, cham1: 0.16, uvScale: 0.36);
        EmitHullCap(AddRoot, "ac_dark_armor", -8.45, -0.44, 0.46, 2.04, 0.16, faceForward: false);

        // Wide Armored Track Fenders / Sponson Deck Wings overhanging both tracks (X = Cx ± 2.00 .. ±3.08 m!)
        foreach (double sx in new[] { -1.0, 1.0 })
        {
            double fx = Cx + sx * 2.48;
            // Upper horizontal track fender deck in muddy camo (Z = -8.52 .. +0.58 m)
            AddRoot(new BoxElement { Material = "ac_camo_muddy", Position = new Vec3(fx, -0.34, -3.96), Size = new Vec3(1.18, 0.24, 9.12) });
            // Sloped armored front fender mudguard prow + recessed dual-beam armored headlights (Matt Plog drawing!)
            AddRoot(new BoxElement { Material = "ac_camo_muddy", Position = new Vec3(fx, -0.52, 0.74), Size = new Vec3(1.14, 0.22, 0.56), RotationDeg = new Vec3(26, 0, 0) });
            AddRoot(new BoxElement { Material = "ac_dark_armor", Position = new Vec3(fx, -0.34, 0.58), Size = new Vec3(0.56, 0.26, 0.28) });
            AddRoot(new CylElement { Material = "ac_headlamp",   Position = new Vec3(fx - sx * 0.12, -0.34, 0.73), Radius = 0.085, Length = 0.04, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            AddRoot(new CylElement { Material = "ac_headlamp",   Position = new Vec3(fx + sx * 0.12, -0.34, 0.73), Radius = 0.085, Length = 0.04, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            // Rear armored fender mudflap & red tactical taillight cluster
            AddRoot(new BoxElement { Material = "ac_dark_armor", Position = new Vec3(fx, -0.54, -8.58), Size = new Vec3(1.14, 0.36, 0.18), RotationDeg = new Vec3(-18, 0, 0) });
            AddRoot(new BoxElement { Material = "ac_taillight",  Position = new Vec3(fx, -0.30, -8.56), Size = new Vec3(0.32, 0.11, 0.05) });

            // 5 ICONIC SEGMENTED REACTIVE-ARMOR TRACK SKIRT BLOCKS PER SIDE (straight from Matt Plog drawing!)
            // Covers upper return track cleanly while leaving lower roadwheels, toothed sprockets & 3D treads clearly visible!
            double[] skirtZs = [-0.62, -2.30, -3.98, -5.66, -7.34];
            for (int sk = 0; sk < skirtZs.Length; sk++)
            {
                double sz = skirtZs[sk];
                double skX = Cx + sx * 3.06;
                // Heavy beveled modular armor skirt block mapped with mud-spattered `arrow4_camo_muddy_skirt.png`!
                AddRoot(new BoxElement { Material = "ac_camo_skirt", Position = new Vec3(skX, -0.84, sz), Size = new Vec3(0.22, 0.96, 1.56) });
                // Top chamfered armor bevel & steel hinge mounting brackets tying skirt to fender
                AddRoot(new BoxElement { Material = "ac_dark_armor", Position = new Vec3(skX - sx * 0.04, -0.33, sz), Size = new Vec3(0.24, 0.12, 1.52), RotationDeg = new Vec3(0, 0, sx * -22) });
                AddRoot(new BoxElement { Material = "ac_steel",      Position = new Vec3(skX + sx * 0.115, -0.44, sz - 0.56), Size = new Vec3(0.03, 0.10, 0.12) });
                AddRoot(new BoxElement { Material = "ac_steel",      Position = new Vec3(skX + sx * 0.115, -0.44, sz + 0.56), Size = new Vec3(0.03, 0.10, 0.12) });
                // Mud-scuffed dark steel bottom trim lip
                AddRoot(new BoxElement { Material = "ac_gunmetal",   Position = new Vec3(skX, -1.33, sz), Size = new Vec3(0.20, 0.05, 1.54) });
            }

            // Fender-top industrial stowage boxes, grab rails, & traction grate walkways
            AddRoot(new BoxElement { Material = "ac_dark_armor", Position = new Vec3(fx, -0.08, -6.55), Size = new Vec3(0.74, 0.30, 1.48) });
            AddRoot(new BoxElement { Material = "ac_bronze",     Position = new Vec3(fx,  0.08, -6.55), Size = new Vec3(0.68, 0.04, 0.12) });
            AddRoot(new QuadElement
            {
                Material = "ac_louver",
                P1 = new Vec3(fx - 0.34, -0.215, -1.85), P2 = new Vec3(fx - 0.34, -0.215, -0.35),
                P3 = new Vec3(fx + 0.34, -0.215, -0.35), P4 = new Vec3(fx + 0.34, -0.215, -1.85),
                HasExplicitUv = true, Uv1 = new(0, 0), Uv2 = new(0, 2.0), Uv3 = new(1, 2.0), Uv4 = new(1, 0)
            });

            // Armored Sponson Plinth supporting each Rotating Side Small Laser Turret!
            AddRoot(new BoxElement { Material = "ac_camo_muddy", Position = new Vec3(Cx + sx * 1.66, 0.18, -2.92), Size = new Vec3(1.18, 0.52, 1.24) });
            AddRoot(new BoxElement { Material = "ac_dark_armor", Position = new Vec3(Cx + sx * 1.66, 0.42, -2.92), Size = new Vec3(1.10, 0.08, 1.14) });
        }

        // =====================================================================
        // 7. FIXED FORWARD-FACING MEDIUM LASER BATTERY (NON-ROTATING, UPPER GLACIS!)
        //    Heavy recessed ballistic shroud + twin multi-stage ruby-amber medium laser cannons!
        // =====================================================================
        // Sloped dark-gray armored glacis weapon bay & ballistic blast shield collar (Z = -2.25 .. -0.35 m)
        AddRoot(new BoxElement { Material = "ac_dark_armor", Position = new Vec3(Cx, 0.38, -1.28), Size = new Vec3(1.52, 0.52, 1.56) });
        AddRoot(new WedgeElement { Material = "ac_dark_armor", Position = new Vec3(Cx, 0.34, -0.32), Size = new Vec3(1.48, 0.46, 0.38) });
        // Rear cooling capacitor block, copper power conduits & forward optical rangefinder blister
        AddRoot(new BoxElement { Material = "ac_steel",      Position = new Vec3(Cx, 0.66, -1.55), Size = new Vec3(1.24, 0.24, 0.72) });
        AddRoot(new BoxElement { Material = "ac_gunmetal",   Position = new Vec3(Cx, 0.72, -0.82), Size = new Vec3(0.32, 0.18, 0.44) });
        AddRoot(new BoxElement { Material = "ac_laser_cyan", Position = new Vec3(Cx, 0.73, -0.59), Size = new Vec3(0.18, 0.08, 0.03) });
        // Twin Fixed Forward Medium Laser Cannons (X = Cx ± 0.34 m, L = 2.15 m, pointing straight +Z!)
        foreach (double lx in new[] { -0.34, 0.34 })
        {
            double bx = Cx + lx;
            double by = 0.56;
            // Heavy rectangular armored emitter cradle & breech heatsink jacket
            AddRoot(new BoxElement { Material = "ac_gunmetal", Position = new Vec3(bx, by, -0.95), Size = new Vec3(0.30, 0.32, 0.96) });
            // Main fluted dark-steel laser barrel shroud & dual copper magnetic focusing coils
            AddRoot(new CylElement { Material = "ac_gunmetal", Position = new Vec3(bx, by,  0.02), Radius = 0.115, Length = 1.24, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
            AddRoot(new CylElement { Material = "ac_bronze",   Position = new Vec3(bx, by, -0.26), Radius = 0.132, Length = 0.09, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
            AddRoot(new CylElement { Material = "ac_bronze",   Position = new Vec3(bx, by,  0.22), Radius = 0.132, Length = 0.09, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
            // Stepped forward barrel muzzle sleeve + glowing ruby-crimson focal emitter lens!
            AddRoot(new CylElement { Material = "ac_steel",      Position = new Vec3(bx, by, 0.76), Radius = 0.086, Length = 0.34, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
            AddRoot(new CylElement { Material = "ac_laser_ruby", Position = new Vec3(bx, by, 0.935), Radius = 0.062, Length = 0.025, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
            // Dorsal armored cooling fin rail along each medium laser barrel
            AddRoot(new BoxElement { Material = "ac_steel", Position = new Vec3(bx, by + 0.125, -0.04), Size = new Vec3(0.055, 0.045, 1.18) });
        }

        // =====================================================================
        // 8. CREW HATCHES, PERISCOPES, FORWARD DECK GREEBLES & REAR ENGINE DECK!
        // =====================================================================
        // Driver Armored Cupola Hatch & 3 Periscopes on Port-Forward Glacis (matching Matt Plog drawing!)
        AddRoot(new CylElement { Material = "ac_dark_armor", Position = new Vec3(Cx + 1.18, 0.28, -1.15), Radius = 0.44, Length = 0.16, Segments = 20 });
        AddRoot(new CylElement { Material = "ac_camo_muddy", Position = new Vec3(Cx + 1.18, 0.38, -1.15), Radius = 0.34, Length = 0.08, Segments = 20 });
        foreach (double pDeg in new[] { -36.0, 0.0, 36.0 })
        {
            double pr = pDeg * System.Math.PI / 180.0;
            AddRoot(new BoxElement { Material = "ac_gunmetal",    Position = new Vec3(Cx + 1.18 + System.Math.Sin(pr) * 0.38, 0.36, -1.15 + System.Math.Cos(pr) * 0.38), Size = new Vec3(0.14, 0.09, 0.10), RotationDeg = new Vec3(0, pDeg, 0) });
            AddRoot(new BoxElement { Material = "ac_armor_glass", Position = new Vec3(Cx + 1.18 + System.Math.Sin(pr) * 0.43, 0.36, -1.15 + System.Math.Cos(pr) * 0.43), Size = new Vec3(0.10, 0.05, 0.02), RotationDeg = new Vec3(0, pDeg, 0) });
        }
        // Starboard-Forward Hinged Avionics / Gunner Inspection Hatches & Armored Bulkhead Wall behind Glacis
        AddRoot(new BoxElement { Material = "ac_dark_armor", Position = new Vec3(Cx - 1.24, 0.26, -1.15), Size = new Vec3(0.66, 0.12, 0.86), RotationDeg = new Vec3(14, 0, 0) });
        AddRoot(new BoxElement { Material = "ac_bronze",     Position = new Vec3(Cx - 1.24, 0.33, -1.52), Size = new Vec3(0.52, 0.05, 0.08) });
        // Raised armored forward splash baffle wall separating front hull from launcher backwash
        AddRoot(new BoxElement { Material = "ac_camo_muddy", Position = new Vec3(Cx, 0.68, -2.54), Size = new Vec3(1.92, 0.48, 0.28) });
        AddRoot(new BoxElement { Material = "ac_dark_armor", Position = new Vec3(Cx, 0.93, -2.54), Size = new Vec3(1.96, 0.06, 0.32) });

        // Rear Armored Engine Cooling Deck, Twin Exhaust Mufflers & Twin Stub Antennas (Z = -8.40 .. -7.10 m)
        AddRoot(new QuadElement
        {
            Material = "ac_louver",
            P1 = new Vec3(Cx - 1.56, 0.47, -8.28), P2 = new Vec3(Cx - 1.56, 0.47, -7.24),
            P3 = new Vec3(Cx + 1.56, 0.47, -7.24), P4 = new Vec3(Cx + 1.56, 0.47, -8.28),
            HasExplicitUv = true, Uv1 = new(0, 0), Uv2 = new(0, 1.4), Uv3 = new(2.4, 1.4), Uv4 = new(2.4, 0)
        });
        // Heavy Armored Rear Exhaust Bustle Box & Twin Angled Exhaust Pipes + Rear Tow Pintle
        AddRoot(new BoxElement { Material = "ac_dark_armor", Position = new Vec3(Cx, 0.12, -8.62), Size = new Vec3(2.86, 0.62, 0.42) });
        foreach (double sx in new[] { -0.96, 0.96 })
        {
            AddRoot(new CylElement { Material = "ac_gunmetal", Position = new Vec3(Cx + sx, 0.18, -8.84), Radius = 0.14, Length = 0.26, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            AddRoot(new BoxElement { Material = "ac_bronze",   Position = new Vec3(Cx + sx * 1.25, -0.10, -8.84), Size = new Vec3(0.16, 0.18, 0.22) });
            // Twin flexible rear-hull comms whip antennas (angled aft clear of missile backblast!)
            AddRoot(new CylElement { Material = "ac_steel", Position = new Vec3(Cx + sx * 1.98, 0.72, -8.22), Radius = 0.022, Length = 1.10, Segments = 8, RotationDeg = new Vec3(-18, 0, sx * 8) });
        }

        // =====================================================================
        // 9. MASSIVE EXPOSED-GEAR ARTILLERY TURNTABLE RING & LAUNCHER ELEVATION PEDESTAL
        //    Centered at (Cx, Y = +0.46 .. +1.35 m, Z = -5.1875 m) — mates flush under 8-tube rack!
        // =====================================================================
        double tZ = TurntablePivotLocal.Z; // -5.1875 m
        // Outer Heavy Bolted Azimuth Ring Housing + Radial Exposed-Gear Turntable Deck (`arrow4_turntable_deck.png`!)
        AddRoot(new CylElement { Material = "ac_dark_armor", Position = new Vec3(Cx, 0.56, tZ), Radius = 1.96, Length = 0.22, Segments = 32 });
        EmitTurntableDisc(AddRoot, "ac_turntable", Cx, y: 0.68, z: tZ, radius: 1.92, segs: 32);
        // 16 3D Armored Radial Ring-Gear Guard Brackets around the turntable rim (Matt Plog signature!)
        for (int g = 0; g < 16; g++)
        {
            double deg = g * 22.5;
            double rad = deg * System.Math.PI / 180.0;
            AddRoot(new BoxElement
            {
                Material = (g % 2 == 0) ? "ac_steel" : "ac_dark_armor",
                Position = new Vec3(Cx + System.Math.Sin(rad) * 1.88, 0.64, tZ + System.Math.Cos(rad) * 1.88),
                Size = new Vec3(0.14, 0.22, 0.26),
                RotationDeg = new Vec3(0, deg, 0)
            });
        }
        // Sculpted Conical Armored Turret Pedestal Drum + Bronze Slew Collar (Y = +0.68 .. +1.18 m)
        AddRoot(new CylElement { Material = "ac_bronze",     Position = new Vec3(Cx, 0.74, tZ), Radius = 1.38, Length = 0.12, Segments = 28 });
        AddRoot(new CylElement { Material = "ac_dark_armor", Position = new Vec3(Cx, 0.96, tZ), Radius = 1.24, Length = 0.36, Segments = 28 });
        // Twin Heavy Steel Launcher Elevation Yoke Arms & Twin Hydraulic Elevation Rams (Y = +1.05 .. +1.38 m!)
        foreach (double yx in new[] { -0.96, 0.96 })
        {
            AddRoot(new BoxElement { Material = "ac_steel",  Position = new Vec3(Cx + yx, 1.24, tZ), Size = new Vec3(0.32, 0.42, 1.64) });
            AddRoot(new CylElement { Material = "ac_bronze", Position = new Vec3(Cx + yx, 1.32, tZ), Radius = 0.18, Length = 0.42, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });
            // Angled Hydraulic Elevation Ram Cylinder + Polished Chrome Piston Rod!
            AddRoot(new CylElement { Material = "ac_gunmetal", Position = new Vec3(Cx + yx * 0.72, 0.96, tZ + 0.78), Radius = 0.10, Length = 0.62, Segments = 14, RotationDeg = new Vec3(26, 0, 0) });
            AddRoot(new CylElement { Material = "ac_chrome",   Position = new Vec3(Cx + yx * 0.72, 1.20, tZ + 0.90), Radius = 0.055, Length = 0.48, Segments = 12, RotationDeg = new Vec3(26, 0, 0) });
        }
        // Transverse Launcher Cradle Saddle Crossbeam directly supporting the 4 lower rack tubes!
        AddRoot(new BoxElement { Material = "ac_dark_armor", Position = new Vec3(Cx, 1.33, tZ), Size = new Vec3(3.64, 0.14, 1.18) });

        // =====================================================================
        // 10. RIGGING ANCHOR POINTS FOR FILM STUDIO TRACKED VEHICLE ANIMATION!
        // =====================================================================
        AddRoot(new PtElement { Name = "turntable_yaw_pivot", Position = TurntablePivotLocal }, layerHull);
        AddRoot(new PtElement { Name = "ground_contact",      Position = new Vec3(Cx, TrackBottomY - 0.055, -4.30) }, layerTracks);
        AddRoot(new PtElement { Name = "med_laser_muzzle_L",  Position = new Vec3(Cx + 0.34, 0.56, 0.96) }, layerWeapons);
        AddRoot(new PtElement { Name = "med_laser_muzzle_R",  Position = new Vec3(Cx - 0.34, 0.56, 0.96) }, layerWeapons);

        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# ARROW IV ASSAULT VEHICLE — MODERNIZED HEAVY TRACKED ARTILLERY CHASSIS");
        sb.AppendLine("# Muddy Field Camouflage + Dark-Gray Armor, 12 Roadwheels, 4 Toothed Sprockets,");
        sb.AppendLine("# 112 Articulated 3D Track Links, 2 Rotating Side Small-Laser Turrets, Fixed");
        sb.AppendLine("# Forward Twin Medium-Laser Battery & Exposed-Gear Artillery Turntable Pedestal");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var line in doc.Lines)
        {
            if (line.Element is null) continue;
            string indent = line.SubmodelScope is not null ? "  " : "";
            sb.AppendLine(TdcadSerializer.SerializeElement(line.Element, indent: indent));
        }
        return (sb.ToString(), totalEls);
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
        Action<GeometryElement, string?> add, string mat,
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
            add(new QuadElement
            {
                Material = mat,
                P1 = r0[i], P2 = r1[i], P3 = r1[next], P4 = r0[next],
                HasExplicitUv = true,
                Uv1 = new(0, vAcc), Uv2 = new(uSpan, vAcc), Uv3 = new(uSpan, vAcc + segLen), Uv4 = new(0, vAcc + segLen)
            }, null);
            vAcc += segLen;
        }
    }

    private static void EmitHullCap(
        Action<GeometryElement, string?> add, string mat,
        double z, double yBot, double yTop, double hw, double cham, bool faceForward)
    {
        var r = BuildHullRing(z, yBot, yTop, hw, cham);
        Vec3 center = new(Cx, (yBot + yTop) * 0.5, z);
        for (int i = 0; i < 8; i++)
        {
            int next = (i + 1) % 8;
            add(faceForward
                ? new TriElement { Material = mat, P1 = center, P2 = r[next], P3 = r[i] }
                : new TriElement { Material = mat, P1 = center, P2 = r[i],    P3 = r[next] }, null);
        }
    }

    private static void EmitDomeCupola(Action<GeometryElement> add, string mat, double centerY, double baseR, double height, int segs)
    {
        const int rings = 5;
        for (int r = 0; r < rings; r++)
        {
            double f0 = r / (double)rings;
            double f1 = (r + 1) / (double)rings;
            double a0 = f0 * (System.Math.PI * 0.46);
            double a1 = f1 * (System.Math.PI * 0.46);
            double rad0 = System.Math.Cos(a0) * baseR;
            double rad1 = System.Math.Cos(a1) * baseR;
            double y0 = centerY + System.Math.Sin(a0) * height;
            double y1 = centerY + System.Math.Sin(a1) * height;

            for (int i = 0; i < segs; i++)
            {
                double t0 = i * (2.0 * System.Math.PI / segs);
                double t1 = (i + 1) * (2.0 * System.Math.PI / segs);
                Vec3 p00 = new(System.Math.Cos(t0) * rad0, y0, System.Math.Sin(t0) * rad0);
                Vec3 p10 = new(System.Math.Cos(t1) * rad0, y0, System.Math.Sin(t1) * rad0);
                Vec3 p11 = new(System.Math.Cos(t1) * rad1, y1, System.Math.Sin(t1) * rad1);
                Vec3 p01 = new(System.Math.Cos(t0) * rad1, y1, System.Math.Sin(t0) * rad1);
                add(new QuadElement
                {
                    Material = mat, P1 = p00, P2 = p10, P3 = p11, P4 = p01,
                    HasExplicitUv = true,
                    Uv1 = new(i / (double)segs, f0), Uv2 = new((i + 1) / (double)segs, f0),
                    Uv3 = new((i + 1) / (double)segs, f1), Uv4 = new(i / (double)segs, f1)
                });
            }
        }
    }

    private static void EmitTurntableDisc(Action<GeometryElement, string?> add, string mat, double cx, double y, double z, double radius, int segs)
    {
        Vec3 center = new(cx, y, z);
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
                P2 = new Vec3(cx + c1 * radius, y, z + s1 * radius),
                P3 = new Vec3(cx + c0 * radius, y, z + s0 * radius),
                HasExplicitUv = true,
                Uv1 = new(0.5, 0.5),
                Uv2 = new(0.5 + 0.5 * c1, 0.5 + 0.5 * s1),
                Uv3 = new(0.5 + 0.5 * c0, 0.5 + 0.5 * s0)
            }, null);
        }
    }
}
