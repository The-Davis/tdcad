using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record PartisanTurretBuildReport(
    string TurretPath,
    string TexturesDirectory,
    int NewTextureFilesGenerated,
    int TotalElements,
    int RadarPedestalElements,
    int RadarDishElements);

/// <summary>
/// Builds the high-resolution, urban-camouflage modernized AA turret &amp; independent 2-axis
/// phased-array radar mini-turret (<c>PartisanMWDATurret_Modernized.tdcad</c>) for the MWDA
/// <b>Partisan AA Vehicle</b>.
/// <para>
/// Preserves the exact mounting origin, traverse ring (<c>PT turret_yaw_pivot</c>), and side
/// gun-pod trunnion alignment of <c>PartisanMWDATurret.tdcad</c>, while packaging the radar into
/// TWO independently animatable inline submodels:
/// <list type="bullet">
///   <item><c>BEGIN SUBMODEL partisan_radar_pedestal</c> — spins 360 deg around local Y at <c>PT radar_yaw_pivot</c>.</item>
///   <item><c>BEGIN SUBMODEL partisan_radar_dish</c> — concave hexagonal phased-array radar dish + waveguide feed horn,
///         tilting smoothly around local X at <c>PT radar_tilt_pivot</c> with full 360 deg clearance over the aft bustle!</item>
/// </list>
/// </para>
/// </summary>
public static class PartisanTurretBuilder
{
    public const string TurretFileName = "PartisanMWDATurret_Modernized.tdcad";

    // Exact alignment anchors in Turret-local coordinates (mounted at POS 0 1.2 -4.3125 in Partisan.tdcad)
    public static readonly Vec3 TurretYawPivotLocal     = new(0.0, -0.90, -1.3125);
    public static readonly Vec3 LeftTrunnionSocketLocal = new( 1.24, 0.744, -0.43);
    public static readonly Vec3 RightTrunnionSocketLocal= new(-1.24, 0.744, -0.43);
    public static readonly Vec3 RadarYawPivotLocal      = new(0.0,  0.96, -0.46);
    public static readonly Vec3 RadarTiltPivotLocal     = new(0.0,  1.66, -0.46);

    public static PartisanTurretBuildReport BuildStandaloneTurret(string partisanModelDir, bool updateRootPartisan = true)
    {
        Directory.CreateDirectory(partisanModelDir);
        string texDir = Path.Combine(partisanModelDir, "textures");
        int newTex = IndustrialTextureGenerator.GeneratePartisanTurretTextures(texDir);

        string outPath = Path.Combine(partisanModelDir, TurretFileName);
        var (src, totalEls, pedEls, dishEls) = BuildTurretTdcad();
        File.WriteAllText(outPath, src, Encoding.UTF8);

        if (updateRootPartisan)
            UpdateRootAssemblyRef(Path.Combine(partisanModelDir, "Partisan.tdcad"));

        return new PartisanTurretBuildReport(outPath, texDir, newTex, totalEls, pedEls, dishEls);
    }

    private static void UpdateRootAssemblyRef(string rootPath)
    {
        if (!File.Exists(rootPath)) return;
        string txt = File.ReadAllText(rootPath);
        txt = txt.Replace("REF PartisanMWDATurret.tdcad ", $"REF {TurretFileName} ", StringComparison.OrdinalIgnoreCase);
        File.WriteAllText(rootPath, txt, Encoding.UTF8);
    }

    private static (string Source, int TotalElements, int PedestalElements, int DishElements) BuildTurretTdcad()
    {
        const string layerHull  = "partisan_turret";
        const string layerRadar = "partisan_radar";

        var doc = new TdcadDocument { Unit = "meters" };
        void AddMat(string name, Color4 col, float rough, float metal, float emissive = 0f, string? tex = null)
        {
            var m = new MaterialDef { Name = name, Color = col, Roughness = rough, Metallic = metal, Emissive = emissive, TexturePath = tex };
            doc.Materials[name] = m;
            doc.Lines.Add(new DocumentLine { Element = m });
        }

        // Cohesive Multi-Zone Urban Splinter Camouflage Palette (matching PartisanLGun/RGun!)
        AddMat("pt_camo_concrete", new Color4(0.97f, 0.97f, 0.98f, 1f), 0.56f, 0.28f, 0f, "textures/partisan_camo_urban_concrete.png");
        AddMat("pt_camo_slate",    new Color4(0.96f, 0.97f, 0.99f, 1f), 0.50f, 0.38f, 0f, "textures/partisan_camo_urban_slate.png");
        AddMat("pt_camo_olive",    new Color4(0.96f, 0.97f, 0.95f, 1f), 0.54f, 0.32f, 0f, "textures/partisan_camo_urban_olive.png");
        AddMat("pt_camo_charcoal", new Color4(0.96f, 0.97f, 0.98f, 1f), 0.52f, 0.44f, 0f, "textures/partisan_camo_urban_charcoal.png");
        AddMat("pt_mech_detail",   new Color4(0.96f, 0.97f, 0.98f, 1f), 0.36f, 0.80f, 0f, "textures/partisan_gun_mech_detail.png");
        AddMat("pt_cannon_steel",  new Color4(0.96f, 0.97f, 0.99f, 1f), 0.28f, 0.88f, 0f, "textures/partisan_cannon_steel.png");
        AddMat("pt_radar_face",    new Color4(0.98f, 0.98f, 0.99f, 1f), 0.34f, 0.56f, 0f, "textures/partisan_radar_face.png");
        AddMat("pt_aft_panel",     new Color4(0.98f, 0.98f, 0.98f, 1f), 0.44f, 0.52f, 0f, "textures/partisan_turret_aft_panel.png");

        // Hardware / Accent Greebles
        AddMat("pt_chrome",        new Color4(0.76f, 0.80f, 0.85f, 1f), 0.16f, 0.94f);
        AddMat("pt_bronze",        new Color4(0.58f, 0.44f, 0.28f, 1f), 0.30f, 0.88f);
        AddMat("pt_dark_recess",   new Color4(0.07f, 0.08f, 0.09f, 1f), 0.90f, 0.15f);
        AddMat("pt_optics_glass",  new Color4(0.11f, 0.28f, 0.44f, 1f), 0.06f, 0.65f);
        AddMat("pt_sensor_cyan",   new Color4(0.26f, 0.92f, 1.00f, 1f), 0.12f, 0.10f, 3.0f);
        AddMat("pt_status_amber",  new Color4(1.00f, 0.72f, 0.18f, 1f), 0.14f, 0.10f, 2.8f);
        AddMat("pt_beacon_red",    new Color4(1.00f, 0.18f, 0.14f, 1f), 0.14f, 0.10f, 2.8f);

        doc.Layers[layerHull]  = new LayerDef { Name = layerHull };
        doc.Lines.Add(new DocumentLine { Element = doc.Layers[layerHull] });
        doc.Layers[layerRadar] = new LayerDef { Name = layerRadar };
        doc.Lines.Add(new DocumentLine { Element = doc.Layers[layerRadar] });

        int totalElements = 0, pedElements = 0, dishElements = 0;

        void AddRoot(GeometryElement el)
        {
            el.Layer = string.IsNullOrEmpty(el.Layer) ? layerHull : el.Layer;
            doc.Lines.Add(new DocumentLine { Element = el });
            totalElements++;
        }

        // =====================================================================
        // 1. INDEPENDENT RADAR MINI-TURRET PEDESTAL (SUBMODEL: partisan_radar_pedestal)
        //    Local (0,0,0) = RadarYawPivotLocal (0, 0.96, -0.46). Spins 360 deg in Y!
        // =====================================================================
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "partisan_radar_pedestal" } });
        void AddPed(GeometryElement el)
        {
            el.Layer = layerRadar;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "partisan_radar_pedestal" });
            pedElements++;
            totalElements++;
        }

        // Heavy Azimuth Slew-Ring Bearing & Bolted Slip-Ring Drum (Y_rel = 0.00 .. +0.26 m)
        AddPed(new CylElement { Material = "pt_cannon_steel",  Position = new Vec3(0, 0.05, 0), Radius = 0.44, Length = 0.10, Segments = 24 });
        AddPed(new CylElement { Material = "pt_mech_detail",   Position = new Vec3(0, 0.16, 0), Radius = 0.39, Length = 0.16, Segments = 24 });
        AddPed(new CylElement { Material = "pt_bronze",        Position = new Vec3(0, 0.11, 0), Radius = 0.42, Length = 0.035, Segments = 24 });
        for (int b = 0; b < 12; b++)
        {
            double ang = b * 30.0 * System.Math.PI / 180.0;
            AddPed(new CylElement { Material = "pt_chrome", Position = new Vec3(System.Math.Cos(ang) * 0.41, 0.105, System.Math.Sin(ang) * 0.41), Radius = 0.018, Length = 0.05, Segments = 8 });
        }

        // Armored Swivel Base Block & Twin Heavy Elevation Yoke Arms rising to Y_rel = +0.70 m (Tilt Pivot!)
        AddPed(new BoxElement   { Material = "pt_camo_charcoal", Position = new Vec3(0, 0.30, -0.02), Size = new Vec3(0.74, 0.16, 0.42) });
        AddPed(new WedgeElement { Material = "pt_camo_slate",    Position = new Vec3(0, 0.30,  0.24), Size = new Vec3(0.58, 0.14, 0.10) });
        foreach (double sx in new[] { -1.0, 1.0 })
        {
            // Angled armored yoke pillar
            AddPed(new BoxElement   { Material = "pt_camo_charcoal", Position = new Vec3(sx * 0.36, 0.52, -0.04), Size = new Vec3(0.14, 0.38, 0.34), RotationDeg = new Vec3(-8, 0, 0) });
            AddPed(new BoxElement   { Material = "pt_camo_concrete", Position = new Vec3(sx * 0.43, 0.52, -0.04), Size = new Vec3(0.04, 0.28, 0.24), RotationDeg = new Vec3(-8, 0, 0) });
            // Machined elevation trunnion bearing cap at exact Tilt Pivot (Y_rel = +0.70 m)
            AddPed(new CylElement   { Material = "pt_cannon_steel",  Position = new Vec3(sx * 0.38, 0.70, 0.0), Radius = 0.125, Length = 0.18, Segments = 18, RotationDeg = new Vec3(0, 0, 90) });
            AddPed(new CylElement   { Material = "pt_bronze",        Position = new Vec3(sx * 0.47, 0.70, 0.0), Radius = 0.075, Length = 0.04, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
            // Hydraulic Tilt Actuator Cylinder tucked behind the yoke pillar
            AddPed(new CylElement   { Material = "pt_mech_detail",   Position = new Vec3(sx * 0.22, 0.44, -0.18), Radius = 0.048, Length = 0.30, Segments = 12, RotationDeg = new Vec3(18, 0, 0) });
            AddPed(new CylElement   { Material = "pt_chrome",        Position = new Vec3(sx * 0.22, 0.60, -0.12), Radius = 0.026, Length = 0.22, Segments = 10, RotationDeg = new Vec3(18, 0, 0) });
        }
        // Central Horizontal Elevation Crossbar + Rear Counterweight Electronics Box & Active Radar Strobe
        AddPed(new CylElement { Material = "pt_mech_detail",  Position = new Vec3(0, 0.70, 0.0),   Radius = 0.068, Length = 0.68, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });
        AddPed(new BoxElement { Material = "pt_mech_detail",  Position = new Vec3(0, 0.38, -0.34), Size = new Vec3(0.46, 0.22, 0.20) });
        AddPed(new BoxElement { Material = "pt_status_amber", Position = new Vec3(0, 0.50, -0.36), Size = new Vec3(0.10, 0.04, 0.06) });

        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        // =====================================================================
        // 2. INDEPENDENT TILTING PHASED-ARRAY RADAR DISH (SUBMODEL: partisan_radar_dish)
        //    Local (0,0,0) = RadarTiltPivotLocal (0, 1.66, -0.46). Tilts cleanly around X!
        //    Concave sculpted hexagonal AA radar dish (W = 2.12 m, H = 1.04 m) + waveguide horn!
        // =====================================================================
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "partisan_radar_dish" } });
        void AddDish(GeometryElement el)
        {
            el.Layer = layerRadar;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "partisan_radar_dish" });
            dishElements++;
            totalElements++;
        }

        // Concave Multi-Faceted Hexagonal Phased-Array Dish Surface (6 cols x 4 rows parabolic bowl!)
        // Dish faces +Z with gentle concave bowl (center recessed at Z = +0.10, outer corners curving forward to Z = +0.34!)
        const int cols = 6, rows = 4;
        const double dishHalfW = 1.06, dishHalfH = 0.52, thick = 0.095;
        var frontPts = new Vec3[cols + 1, rows + 1];
        var backPts  = new Vec3[cols + 1, rows + 1];

        for (int ix = 0; ix <= cols; ix++)
        {
            double nx = (ix / (double)cols) * 2.0 - 1.0; // -1 .. +1
            for (int iy = 0; iy <= rows; iy++)
            {
                double ny = (iy / (double)rows) * 2.0 - 1.0; // -1 .. +1
                // Clip outer corners subtly into iconic beveled hexagon silhouette (matching both reference drawings!)
                double cornerClip = (System.Math.Abs(nx) > 0.85 && System.Math.Abs(ny) > 0.85) ? 0.84 : 1.0;
                double px = nx * dishHalfW * (System.Math.Abs(ny) > 0.85 ? 0.86 : 1.0);
                double py = ny * dishHalfH * cornerClip;
                double bowlZ = 0.11 + 0.16 * (nx * nx) + 0.075 * (ny * ny);
                frontPts[ix, iy] = new Vec3(px, py, bowlZ);
                backPts[ix, iy]  = new Vec3(px * 0.96, py * 0.95, bowlZ - thick);
            }
        }

        for (int ix = 0; ix < cols; ix++)
        {
            double u0 = ix / (double)cols, u1 = (ix + 1) / (double)cols;
            for (int iy = 0; iy < rows; iy++)
            {
                double v0 = 1.0 - iy / (double)rows, v1 = 1.0 - (iy + 1) / (double)rows;
                // Front AESA Emitter Face (textured with partisan_radar_face.png!)
                AddDish(new QuadElement
                {
                    Material = "pt_radar_face",
                    P1 = frontPts[ix, iy], P2 = frontPts[ix + 1, iy], P3 = frontPts[ix + 1, iy + 1], P4 = frontPts[ix, iy + 1],
                    HasExplicitUv = true,
                    Uv1 = new(u0, v0), Uv2 = new(u1, v0), Uv3 = new(u1, v1), Uv4 = new(u0, v1)
                });
                // Rear Armored Dish Backing (Urban Concrete Camo!)
                AddDish(new QuadElement
                {
                    Material = "pt_camo_concrete",
                    P1 = backPts[ix, iy], P2 = backPts[ix, iy + 1], P3 = backPts[ix + 1, iy + 1], P4 = backPts[ix + 1, iy],
                    HasExplicitUv = true,
                    Uv1 = new(u0, v0), Uv2 = new(u0, v1), Uv3 = new(u1, v1), Uv4 = new(u1, v0)
                });
            }
        }

        // Armored Perimeter Shroud Rim wrapping all 4 edges of the hexagonal concave dish!
        for (int ix = 0; ix < cols; ix++)
        {
            // Bottom edge (iy = 0) & Top edge (iy = rows)
            AddDish(new QuadElement { Material = "pt_camo_charcoal", P1 = backPts[ix, 0], P2 = backPts[ix + 1, 0], P3 = frontPts[ix + 1, 0], P4 = frontPts[ix, 0] });
            AddDish(new QuadElement { Material = "pt_camo_charcoal", P1 = frontPts[ix, rows], P2 = frontPts[ix + 1, rows], P3 = backPts[ix + 1, rows], P4 = backPts[ix, rows] });
        }
        for (int iy = 0; iy < rows; iy++)
        {
            // Left edge (ix = 0) & Right edge (ix = cols)
            AddDish(new QuadElement { Material = "pt_camo_charcoal", P1 = frontPts[0, iy], P2 = frontPts[0, iy + 1], P3 = backPts[0, iy + 1], P4 = backPts[0, iy] });
            AddDish(new QuadElement { Material = "pt_camo_charcoal", P1 = backPts[cols, iy], P2 = backPts[cols, iy + 1], P3 = frontPts[cols, iy + 1], P4 = frontPts[cols, iy] });
        }

        // Protruding Forward Waveguide Feed-Horn Emitter & Exact Symmetric 3-Strut Tripod Focus Boom!
        Vec3 feedCenter = new(0.0, 0.0, 0.44);
        AddDish(new BoxElement { Material = "pt_mech_detail",  Position = feedCenter, Size = new Vec3(0.18, 0.14, 0.16) });
        AddDish(new CylElement { Material = "pt_bronze",       Position = new Vec3(0, 0.0, 0.34), Radius = 0.065, Length = 0.08, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
        AddDish(new BoxElement { Material = "pt_sensor_cyan",  Position = new Vec3(0, 0.0, 0.525), Size = new Vec3(0.08, 0.035, 0.025) });
        // 3 Exact Vector-Aligned Tripod Support Struts anchoring feed-horn symmetrically into the concave dish!
        EmitOrientedStrut(AddDish, "pt_cannon_steel", new Vec3( 0.54, -0.26, 0.18), feedCenter + new Vec3( 0.05, -0.04, -0.03), 0.022);
        EmitOrientedStrut(AddDish, "pt_cannon_steel", new Vec3(-0.54, -0.26, 0.18), feedCenter + new Vec3(-0.05, -0.04, -0.03), 0.022);
        EmitOrientedStrut(AddDish, "pt_cannon_steel", new Vec3( 0.00,  0.38, 0.16), feedCenter + new Vec3( 0.00,  0.05, -0.03), 0.022);

        // Top IFF Friend-or-Foe Dipole Bar & Side Warning Beacons on the Dish Frame
        AddDish(new BoxElement { Material = "pt_mech_detail",  Position = new Vec3(0, 0.53, 0.16), Size = new Vec3(1.18, 0.05, 0.07) });
        AddDish(new BoxElement { Material = "pt_beacon_red",   Position = new Vec3(-0.98, 0.38, 0.24), Size = new Vec3(0.04, 0.08, 0.05) });
        AddDish(new BoxElement { Material = "pt_beacon_red",   Position = new Vec3( 0.98, 0.38, 0.24), Size = new Vec3(0.04, 0.08, 0.05) });

        // Rear Sculpted Radar Signal-Processor Spine, Cooling Heatsinks & Dual Trunnion Knuckles!
        AddDish(new BoxElement   { Material = "pt_camo_charcoal", Position = new Vec3(0, 0.02, -0.06), Size = new Vec3(0.58, 0.48, 0.22) });
        AddDish(new BoxElement   { Material = "pt_camo_slate",    Position = new Vec3(0, 0.02, -0.16), Size = new Vec3(1.52, 0.18, 0.09) });
        AddDish(new WedgeElement { Material = "pt_camo_concrete", Position = new Vec3(0, 0.28, -0.08), Size = new Vec3(0.50, 0.14, 0.20), RotationDeg = new Vec3(0, 180, 0) });
        // Rear cooling fins & twin elevation hinge clevis lugs plugging right onto Pedestal's crossbar!
        for (int f = -2; f <= 2; f++)
            AddDish(new BoxElement { Material = "pt_mech_detail", Position = new Vec3(f * 0.09, 0.02, -0.19), Size = new Vec3(0.03, 0.36, 0.06) });
        foreach (double sx in new[] { -0.26, 0.26 })
            AddDish(new CylElement { Material = "pt_cannon_steel", Position = new Vec3(sx, 0.0, 0.0), Radius = 0.095, Length = 0.10, Segments = 16, RotationDeg = new Vec3(0, 0, 90) });

        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        // Instantiate both independent articulated radar submodels (default 0 deg yaw, -10 deg slight skyward tilt!)
        AddRoot(new RefElement { Target = "#partisan_radar_pedestal", Position = RadarYawPivotLocal,  RotationDeg = Vec3.Zero,         Layer = layerRadar });
        AddRoot(new RefElement { Target = "#partisan_radar_dish",     Position = RadarTiltPivotLocal, RotationDeg = new Vec3(-10, 0, 0), Layer = layerRadar });

        // =====================================================================
        // 3. HEAVY TURRET TRAVERSE RING & ARMORED NECK PEDESTAL (Y = -0.90 .. -0.34 m)
        // =====================================================================
        AddRoot(new CylElement { Material = "pt_cannon_steel",  Position = new Vec3(0, -0.82, -1.3125), Radius = 0.88, Length = 0.16, Segments = 28 });
        AddRoot(new CylElement { Material = "pt_mech_detail",   Position = new Vec3(0, -0.64, -1.3125), Radius = 0.96, Length = 0.22, Segments = 28 });
        AddRoot(new CylElement { Material = "pt_camo_charcoal", Position = new Vec3(0, -0.46, -1.3125), Radius = 1.04, Length = 0.18, Segments = 24 });
        // Gear teeth collar around turret traverse ring
        for (int t = 0; t < 16; t++)
        {
            double deg = t * 22.5;
            double rad = deg * System.Math.PI / 180.0;
            AddRoot(new BoxElement
            {
                Material = "pt_cannon_steel",
                Position = new Vec3(System.Math.Cos(rad) * 0.97, -0.64, -1.3125 + System.Math.Sin(rad) * 0.97),
                Size = new Vec3(0.08, 0.14, 0.07),
                RotationDeg = new Vec3(0, -deg, 0)
            });
        }

        // =====================================================================
        // 4. MAIN SCULPTED TURRET CORE — FORWARD SLOPED ARMOR & AFT TWIN-BAY BUSTLE!
        //    Preserves exact silhouette of PartisanMWDATurret (W=2.36m, Y=-0.40..+1.34m, Z=-3.36..+0.66m)
        //    with sharp chamfered faceted armor plates & 4 distinct urban camo zones!
        // =====================================================================
        // 4A. Lower Heavy Turret Base Hull Tub (Z = -3.28 .. -0.18 m, Y = -0.40 .. +0.34 m)
        EmitChamferedHullSection(AddRoot, "pt_camo_concrete",
            z0: -3.28, z1: -0.18,
            yBot0: -0.40, yTop0: 0.34, halfW0: 1.18, cham0: 0.16,
            yBot1: -0.40, yTop1: 0.34, halfW1: 1.18, cham1: 0.16,
            uvScale: 0.45);
        // Sloped Forward Armored Nose Glacis (Z = -0.18 .. +0.66 m — iconic 40-deg front wedge!)
        EmitChamferedHullSection(AddRoot, "pt_camo_concrete",
            z0: -0.18, z1: 0.66,
            yBot0: -0.40, yTop0: 0.34, halfW0: 1.18, cham0: 0.16,
            yBot1: -0.04, yTop1: 0.14, halfW1: 0.96, cham1: 0.12,
            uvScale: 0.45);
        EmitSectionCap(AddRoot, "pt_camo_slate", 0.66, -0.04, 0.14, 0.96, 0.12, faceForward: true);

        // 4B. Mid-Upper Sloped Forward Glacis & Radar Deck (Z = -1.25 .. +0.44 m, Y = +0.34 .. +0.96 m)
        //     Distinct Urban Olive-Khaki Camo deck under the radar + Slate-Blue forward armored collar!
        EmitChamferedHullSection(AddRoot, "pt_camo_concrete",
            z0: -1.25, z1: -0.14,
            yBot0: 0.34, yTop0: 1.18, halfW0: 1.18, cham0: 0.18,
            yBot1: 0.34, yTop1: 0.88, halfW1: 1.14, cham1: 0.18,
            uvScale: 0.48);
        EmitChamferedHullSection(AddRoot, "pt_camo_slate",
            z0: -0.14, z1: 0.42,
            yBot0: 0.34, yTop0: 0.88, halfW0: 1.14, cham0: 0.18,
            yBot1: 0.14, yTop1: 0.46, halfW1: 0.94, cham1: 0.14,
            uvScale: 0.50);
        EmitSectionCap(AddRoot, "pt_camo_slate", 0.42, 0.14, 0.46, 0.94, 0.14, faceForward: true);

        // Raised Armored Urban-Olive Radar Pedestal Deck (clean chamfered deck pad with crisp UVs!)
        EmitChamferedHullSection(AddRoot, "pt_camo_olive",
            z0: -1.04, z1: 0.14,
            yBot0: 0.82, yTop0: 0.96, halfW0: 0.78, cham0: 0.06,
            yBot1: 0.80, yTop1: 0.96, halfW1: 0.70, cham1: 0.06,
            uvScale: 0.75);
        EmitSectionCap(AddRoot, "pt_camo_olive", 0.14, 0.80, 0.96, 0.70, 0.06, faceForward: true);
        // Forward Recessed Commander / Gunner Optics Slit & Laser Warning Receiver!
        AddRoot(new BoxElement   { Material = "pt_camo_charcoal", Position = new Vec3(0, 0.62,  0.34), Size = new Vec3(0.76, 0.18, 0.24) });
        AddRoot(new BoxElement   { Material = "pt_optics_glass",  Position = new Vec3(0, 0.63,  0.465), Size = new Vec3(0.58, 0.10, 0.03) });
        AddRoot(new BoxElement   { Material = "pt_sensor_cyan",   Position = new Vec3(0, 0.63,  0.482), Size = new Vec3(0.46, 0.025, 0.015) });
        // Flanking 3-Tube Armored Smoke-Grenade Dischargers on Forward Beveled Cheeks!
        foreach (double sx in new[] { -1.0, 1.0 })
        {
            AddRoot(new BoxElement { Material = "pt_camo_charcoal", Position = new Vec3(sx * 0.94, 0.44, 0.34), Size = new Vec3(0.24, 0.16, 0.22), RotationDeg = new Vec3(0, sx * 18, 0) });
            for (int g = -1; g <= 1; g++)
            {
                AddRoot(new CylElement { Material = "pt_cannon_steel", Position = new Vec3(sx * (0.94 + g * 0.06), 0.54, 0.44), Radius = 0.034, Length = 0.24, Segments = 12, RotationDeg = new Vec3(58, sx * 18, 0) });
                AddRoot(new CylElement { Material = "pt_dark_recess",  Position = new Vec3(sx * (0.94 + g * 0.06), 0.60, 0.54), Radius = 0.024, Length = 0.03, Segments = 10, RotationDeg = new Vec3(58, sx * 18, 0) });
            }
        }

        // 4C. Aft Heavy Twin-Bay Ammunition Magazine & Fire-Control Bustle (Z = -3.32 .. -1.25 m, Y = +0.34 .. +1.28 m)
        EmitChamferedHullSection(AddRoot, "pt_camo_concrete",
            z0: -3.32, z1: -1.25,
            yBot0: 0.34, yTop0: 1.24, halfW0: 1.18, cham0: 0.18,
            yBot1: 0.34, yTop1: 1.24, halfW1: 1.18, cham1: 0.18,
            uvScale: 0.45);
        EmitSectionCap(AddRoot, "pt_camo_charcoal", -3.32, 0.34, 1.24, 1.18, 0.18, faceForward: false);
        EmitSectionCap(AddRoot, "pt_camo_charcoal", -3.28, -0.40, 0.34, 1.18, 0.16, faceForward: false);

        // Twin Dorsal Blow-Out Ammunition Compartment Doors with Slatted Heat Louvers (Z = -3.16 .. -1.52 m, Y = +1.28 m)
        foreach (double sx in new[] { -0.52, 0.52 })
        {
            AddRoot(new BoxElement { Material = "pt_camo_olive",    Position = new Vec3(sx, 1.28, -2.34), Size = new Vec3(0.84, 0.10, 1.62) });
            AddRoot(new BoxElement { Material = "pt_camo_charcoal", Position = new Vec3(sx, 1.335, -2.34), Size = new Vec3(0.68, 0.025, 1.38) });
            for (int lv = 0; lv < 6; lv++)
            {
                double lz = -1.78 - lv * 0.22;
                AddRoot(new BoxElement { Material = "pt_dark_recess", Position = new Vec3(sx, 1.35, lz), Size = new Vec3(0.56, 0.025, 0.09) });
                AddRoot(new BoxElement { Material = "pt_mech_detail", Position = new Vec3(sx, 1.362, lz - 0.025), Size = new Vec3(0.58, 0.02, 0.06), RotationDeg = new Vec3(-22, 0, 0) });
            }
        }
        // Center Armored Spine Rib & Dual Whip Communications Antennas at Aft Roof Corners
        AddRoot(new BoxElement { Material = "pt_camo_slate", Position = new Vec3(0, 1.26, -2.26), Size = new Vec3(0.18, 0.09, 1.88) });
        foreach (double sx in new[] { -0.96, 0.96 })
        {
            AddRoot(new CylElement { Material = "pt_mech_detail",  Position = new Vec3(sx, 1.30, -3.14), Radius = 0.065, Length = 0.14, Segments = 12 });
            AddRoot(new CylElement { Material = "pt_cannon_steel", Position = new Vec3(sx, 1.78, -3.18), Radius = 0.016, Length = 0.92, Segments = 8, RotationDeg = new Vec3(-6, 0, 0) });
            AddRoot(new CylElement { Material = "pt_beacon_red",   Position = new Vec3(sx, 2.24, -3.22), Radius = 0.024, Length = 0.05, Segments = 8 });
        }

        // =====================================================================
        // 5. ICONIC TWIN AFT FIRE-CONTROL & AMMO-LOADER DIAGNOSTIC BAYS (Z = -3.38 m)
        //    Honors the two dramatic printed rear panels on the original turret!
        // =====================================================================
        AddRoot(new BoxElement { Material = "pt_camo_charcoal", Position = new Vec3(0, 0.44, -3.35), Size = new Vec3(1.88, 1.34, 0.14) });
        // Crisp upright textured UV-mapped aft diagnostic panel face (Z = -3.425 m, facing -Z! v=1=top, v=0=bottom)
        AddRoot(new QuadElement
        {
            Material = "pt_aft_panel",
            P1 = new Vec3( 0.88, -0.18, -3.425),
            P2 = new Vec3(-0.88, -0.18, -3.425),
            P3 = new Vec3(-0.88,  1.06, -3.425),
            P4 = new Vec3( 0.88,  1.06, -3.425),
            HasExplicitUv = true,
            Uv1 = new(0, 0), Uv2 = new(1, 0), Uv3 = new(1, 1), Uv4 = new(0, 1)
        });
        // Protective armored top rain-brow & lower bumper rail framing the twin aft bays
        AddRoot(new BoxElement { Material = "pt_camo_olive",  Position = new Vec3(0,  1.14, -3.38), Size = new Vec3(1.94, 0.09, 0.22) });
        AddRoot(new BoxElement { Material = "pt_mech_detail", Position = new Vec3(0, -0.26, -3.36), Size = new Vec3(1.94, 0.12, 0.18) });
        AddRoot(new BoxElement { Material = "pt_beacon_red",  Position = new Vec3(-0.88, 1.15, -3.49), Size = new Vec3(0.12, 0.05, 0.03) });
        AddRoot(new BoxElement { Material = "pt_beacon_red",  Position = new Vec3( 0.88, 1.15, -3.49), Size = new Vec3(0.12, 0.05, 0.03) });

        // =====================================================================
        // 6. SIDE GUN-POD TRUNNION SOCKETS & LOWER ARMORED CONDUIT MANIFOLDS!
        //    Exact alignment with PartisanLGun_Modernized & PartisanRGun_Modernized!
        // =====================================================================
        foreach (double sx in new[] { -1.0, 1.0 })
        {
            // Heavy Urban Slate-Blue Reinforced Side Trunnion Saddle Plate
            AddRoot(new BoxElement { Material = "pt_camo_slate",   Position = new Vec3(sx * 1.19, 0.74, -0.68), Size = new Vec3(0.12, 0.62, 1.04) });
            // Machined Trunnion Bearing Socket & Bronze Bushing Collar at exact gun-pod trunnion_pivot (Y=0.744, Z=-0.43)!
            AddRoot(new CylElement { Material = "pt_cannon_steel", Position = new Vec3(sx * 1.24, 0.744, -0.43), Radius = 0.34, Length = 0.16, Segments = 22, RotationDeg = new Vec3(0, 0, 90) });
            AddRoot(new CylElement { Material = "pt_bronze",       Position = new Vec3(sx * 1.31, 0.744, -0.43), Radius = 0.27, Length = 0.06, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });
            AddRoot(new CylElement { Material = "pt_mech_detail",  Position = new Vec3(sx * 1.35, 0.744, -0.43), Radius = 0.21, Length = 0.12, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });

            // Armored Ammo-Feed Transfer Housing behind trunnion (aligns with gun pod's ammo chute at Z ~ -0.90!)
            AddRoot(new BoxElement { Material = "pt_mech_detail",   Position = new Vec3(sx * 1.24, 0.56, -0.92), Size = new Vec3(0.18, 0.30, 0.44) });

            // Iconic Lower Flank Armored Power & Hydraulic Conduit Pipe with 4 Clamps (upgraded from original side hose!)
            AddRoot(new BoxElement { Material = "pt_camo_charcoal", Position = new Vec3(sx * 1.17, -0.06, -1.92), Size = new Vec3(0.10, 0.36, 2.38) });
            AddRoot(new CylElement { Material = "pt_cannon_steel",  Position = new Vec3(sx * 1.25, -0.08, -1.92), Radius = 0.085, Length = 2.24, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            AddRoot(new CylElement { Material = "pt_bronze",        Position = new Vec3(sx * 1.23,  0.05, -1.92), Radius = 0.036, Length = 2.16, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
            for (int c = 0; c < 4; c++)
            {
                double cz = -1.16 - c * 0.52;
                AddRoot(new CylElement { Material = "pt_mech_detail", Position = new Vec3(sx * 1.26, -0.08, cz), Radius = 0.115, Length = 0.12, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
                AddRoot(new BoxElement { Material = "pt_chrome",      Position = new Vec3(sx * 1.32, -0.08, cz), Size = new Vec3(0.04, 0.08, 0.06) });
            }
            // Side Recessed Heat-Vent Louver Grille forward of trunnion
            AddRoot(new BoxElement { Material = "pt_mech_detail", Position = new Vec3(sx * 1.19, 0.38, -0.10), Size = new Vec3(0.06, 0.30, 0.46) });
        }

        // =====================================================================
        // 7. RIGGING ANCHOR POINTS FOR FILM STUDIO TURRET & RADAR AUTOMATION!
        // =====================================================================
        AddRoot(new PtElement { Name = "turret_yaw_pivot",      Position = TurretYawPivotLocal });
        AddRoot(new PtElement { Name = "trunnion_socket_L",     Position = LeftTrunnionSocketLocal });
        AddRoot(new PtElement { Name = "trunnion_socket_R",     Position = RightTrunnionSocketLocal });
        AddRoot(new PtElement { Name = "radar_yaw_pivot",       Position = RadarYawPivotLocal });
        AddRoot(new PtElement { Name = "radar_tilt_pivot",      Position = RadarTiltPivotLocal });

        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# PARTISAN AA VEHICLE (MWDA) — MODERNIZED ROTATING AA TURRET & 2-AXIS RADAR");
        sb.AppendLine("# Urban Splinter Camouflage Armor (Concrete/Olive/Slate/Charcoal), Sculpted");
        sb.AppendLine("# Twin-Bay Ammo Bustle & Independent 360-deg Yaw / Tilt Phased-Array Radar");
        sb.AppendLine("# Rigging: Yaw turret around turret_yaw_pivot; yaw #partisan_radar_pedestal");
        sb.AppendLine("#          around radar_yaw_pivot; tilt #partisan_radar_dish around radar_tilt_pivot");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var line in doc.Lines)
        {
            if (line.Element is null) continue;
            string indent = line.SubmodelScope is not null ? "  " : "";
            sb.AppendLine(TdcadSerializer.SerializeElement(line.Element, indent: indent));
        }
        return (sb.ToString(), totalElements, pedElements, dishElements);
    }

    private static Vec3[] BuildChamferedRing(double z, double yBot, double yTop, double hw, double cham) =>
    [
        new(-hw + cham, yTop,        z),
        new( hw - cham, yTop,        z),
        new( hw,        yTop - cham, z),
        new( hw,        yBot + cham, z),
        new( hw - cham, yBot,        z),
        new(-hw + cham, yBot,        z),
        new(-hw,        yBot + cham, z),
        new(-hw,        yTop - cham, z)
    ];

    private static void EmitChamferedHullSection(
        Action<GeometryElement> emit, string mat,
        double z0, double z1,
        double yBot0, double yTop0, double halfW0, double cham0,
        double yBot1, double yTop1, double halfW1, double cham1,
        double uvScale)
    {
        var r0 = BuildChamferedRing(z0, yBot0, yTop0, halfW0, cham0);
        var r1 = BuildChamferedRing(z1, yBot1, yTop1, halfW1, cham1);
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
                Uv1 = new(0, vAcc),
                Uv2 = new(uSpan, vAcc),
                Uv3 = new(uSpan, vAcc + segLen),
                Uv4 = new(0, vAcc + segLen)
            });
            vAcc += segLen;
        }
    }

    private static void EmitSectionCap(
        Action<GeometryElement> emit, string mat,
        double z, double yBot, double yTop, double hw, double cham, bool faceForward)
    {
        var r = BuildChamferedRing(z, yBot, yTop, hw, cham);
        double cy = (yBot + yTop) * 0.5;
        var center = new Vec3(0, cy, z);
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
                Uv2 = new(0.5 + r[next].X * 0.4, 0.5 + (r[next].Y - cy) * 0.4),
                Uv3 = new(0.5 + r[i].X * 0.4, 0.5 + (r[i].Y - cy) * 0.4)
            });
        }
    }

    private static void EmitOrientedStrut(Action<GeometryElement> emit, string mat, Vec3 a, Vec3 b, double radius)
    {
        Vec3 dir = b - a;
        double len = dir.Length;
        if (len < 1e-6) return;
        Vec3 u = dir / len;
        Vec3 refUp = System.Math.Abs(u.Y) < 0.9 ? Vec3.UnitY : Vec3.UnitX;
        Vec3 s1 = Vec3.Cross(u, refUp).Normalized() * radius;
        Vec3 s2 = Vec3.Cross(u, s1).Normalized() * radius;

        Vec3[] ca = [a + s1, a + s2, a - s1, a - s2];
        Vec3[] cb = [b + s1, b + s2, b - s1, b - s2];
        for (int i = 0; i < 4; i++)
        {
            int n = (i + 1) % 4;
            emit(new QuadElement { Material = mat, P1 = ca[i], P2 = cb[i], P3 = cb[n], P4 = ca[n] });
        }
    }
}
