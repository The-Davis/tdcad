using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record KirovSpineBuildReport(
    string Spine1SubmodelPath,
    string Spine2SubmodelPath,
    string TexturesDirectory,
    int Spine1Elements,
    int Spine2Elements,
    int ArticulatedTurretCount,
    int TorpedoCasemateCount,
    int TextureFilesGenerated);

/// <summary>
/// Builds the high-resolution, zero-stud, animation-ready modernized midship armored spine sub-models
/// (`Kirov_spine1_Modernized.tdcad` = Port half, `Kirov_spine2_Modernized.tdcad` = Starboard half +
/// centerline structural keel bridge &amp; dorsal/ventral turrets) for the Kirov Class Destroyer.
///
/// Preserves the exact local coordinate frames so both drop seamlessly into `Kirov_forehull.tdcad`:
///   - `Kirov_spine1_Modernized.tdcad` at `POS -3.0 0 -23.5` (ship centerline `CX_fore = -2.0` => local `X = +1.0`)
///   - `Kirov_spine2_Modernized.tdcad` at `POS -5.5 0 -23.5` (ship centerline `CX_fore = -2.0` => local `X = +3.5`)
///
/// Key upgraded &amp; rigged sub-systems:
///   - 5 alternating weathered-bronze &amp; royal-cobalt armored spine rib bulkheads with chamfered shoulders &amp; keel cowls
///   - Recessed inter-rib spine keel machinery trenches with copper coolant manifolds &amp; cyan reactor power buses
///   - 2x Multi-vane tapered lateral Thermal Radiator Wings (`kirov_radiator_fins.png`) with gusset struts &amp; wingtip RCS pods
///   - 1x Centerline Dorsal 2-axis Heavy Twin-Railgun Main Spine Turret (`#kirov_spine_dorsal_head` + `#kirov_spine_dorsal_barrels`)
///   - 1x Centerline Ventral 2-axis Dual Point-Defense Belly Turret (`#kirov_spine_ventral_head` + `#kirov_spine_ventral_barrels`)
///   - 2x Broadside Flank 2-axis Point-Defense Autocannon Turrets (`#kirov_spine_flank_pd_head` + `#kirov_spine_flank_pd_barrels`)
///   - 4x Recessed Twin-Cell Broadside Torpedo / Countermeasure Casemates with `PT` launch sockets
/// </summary>
public static class KirovSpineBuilder
{
    public const string Spine1SubmodelFileName = "Kirov_spine1_Modernized.tdcad";
    public const string Spine2SubmodelFileName = "Kirov_spine2_Modernized.tdcad";

    // Ship centerline CX_fore = -2.0 mapped into each sub-model's local coordinate frame:
    private const double CX1 = 1.0; // spine1 placed at X = -3.0 => -3.0 + 1.0 = -2.0
    private const double CX2 = 3.5; // spine2 placed at X = -5.5 => -5.5 + 3.5 = -2.0

    public static KirovSpineBuildReport BuildStandaloneSpines(string modelDirectory)
    {
        Directory.CreateDirectory(modelDirectory);
        string texDir = Path.Combine(modelDirectory, "textures");
        IndustrialTextureGenerator.GenerateKirovTextures(texDir);

        string out1 = Path.Combine(modelDirectory, Spine1SubmodelFileName);
        string out2 = Path.Combine(modelDirectory, Spine2SubmodelFileName);

        var (src1, cnt1) = GenerateSpine1TdcadSource();
        var (src2, cnt2) = GenerateSpine2TdcadSource();

        File.WriteAllText(out1, src1, Encoding.UTF8);
        File.WriteAllText(out2, src2, Encoding.UTF8);

        return new KirovSpineBuildReport(
            Spine1SubmodelPath: out1,
            Spine2SubmodelPath: out2,
            TexturesDirectory: texDir,
            Spine1Elements: cnt1,
            Spine2Elements: cnt2,
            ArticulatedTurretCount: 4, // 1 dorsal main + 1 ventral belly + 2 broadside flank PD
            TorpedoCasemateCount: 4,   // 2 port + 2 starboard twin-cell torpedo casemates
            TextureFilesGenerated: 6);
    }

    public static List<MaterialDef> BuildKirovSpineMaterials()
    {
        var mats = KirovHeadBuilder.BuildKirovMaterials();
        mats.Add(new MaterialDef
        {
            Name = "kr_radiator_fins",
            Color = new Color4(0.98f, 0.96f, 0.94f, 1f),
            Roughness = 0.34f,
            Metallic = 0.76f,
            Emissive = 0.68f,
            TexturePath = "textures/kirov_radiator_fins.png",
            Tile = new Vec2(1, 1)
        });
        mats.Add(new MaterialDef
        {
            Name = "kr_spine_machinery",
            Color = new Color4(0.95f, 0.96f, 0.98f, 1f),
            Roughness = 0.46f,
            Metallic = 0.80f,
            TexturePath = "textures/kirov_spine_machinery.png",
            Tile = new Vec2(1, 1)
        });
        return mats;
    }

    // =========================================================================
    // SPINE 1 — PORT (+X) HALF ARMORED SPINE, RADIATOR WING & BROADSIDE SYSTEMS
    // =========================================================================

    public static (string Source, int ElementCount) GenerateSpine1TdcadSource()
    {
        var sb = new StringBuilder();
        int totalCount = 0;

        void Emit(TdcadElement el, string indent = "")
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(el, indent: indent));
            totalCount++;
        }

        const string L = "kirov_spine1";
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# KIROV CLASS DESTROYER — MODERNIZED MIDSHIP ARMORED SPINE (PORT HALF)");
        sb.AppendLine("# High-Resolution Animation-Ready Replacement for Kirov_spine1.ldr");
        sb.AppendLine("# Local Centerline = X +1.0 (maps to X_fore = -2.0 when placed at POS -3 0 -23.5)");
        sb.AppendLine("#");
        sb.AppendLine("# ANIMATION & TURRET RIGGING GUIDE:");
        sb.AppendLine("#   - Port Broadside Point-Defense Autocannon Turret (2-axis gimbal):");
        sb.AppendLine("#       Yaw:   ROT 0 <yawDeg> 0 on BOTH #kirov_spine_flank_pd_head & #kirov_spine_flank_pd_barrels");
        sb.AppendLine("#       Pitch: ROT <pitchDeg> <yawDeg> 0 on #kirov_spine_flank_pd_barrels");
        sb.AppendLine("#       VFX:   PT kirov_spine_flank_muzzle_upper & PT kirov_spine_flank_muzzle_lower");
        sb.AppendLine("#   - Port Broadside Torpedo Casemates: PT kirov_spine_torp_port_fwd & PT kirov_spine_torp_port_aft");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        foreach (var mat in BuildKirovSpineMaterials())
            Emit(mat);
        sb.AppendLine();

        Emit(new LayerDef { Name = L, Hidden = false, Cutaway = false, Alpha = 0.24f });
        sb.AppendLine();

        // Articulated Broadside Point-Defense Turret sub-models
        sb.AppendLine("# --- Articulated Broadside Point-Defense Turret Head (Origin = Yaw Axle) ---");
        Emit(new SubmodelBegin { Name = "kirov_spine_flank_pd_head" });
        foreach (var el in BuildFlankPdTurretHead(L)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Articulated Broadside Point-Defense Twin Barrels (Origin = Trunnion Axle) ---");
        Emit(new SubmodelBegin { Name = "kirov_spine_flank_pd_barrels" });
        foreach (var el in BuildFlankPdTurretBarrels(L)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        // Main Port (+X) Armored Ribs, Radiator Wing, Broadside Torpedo Casemates & Conduits
        sb.AppendLine("# --- Port (+X) Alternating Bronze/Cobalt Armored Spine Ribs, Radiator Wing & Casemates ---");
        foreach (var el in BuildHalfSpineFlank(CX1, side: +1.0, L, "port"))
            Emit(el);
        sb.AppendLine();

        // Port Broadside Articulated 2-Axis PD Autocannon Turret (aimed outboard + slightly forward/elevated)
        sb.AppendLine("# --- Port Broadside Articulated 2-Axis Point-Defense Autocannon Turret ---");
        var pdPos = new Vec3(CX1 + 5.35, 1.05, 7.0);
        Emit(new RefElement { Target = "#kirov_spine_flank_pd_head",    Layer = L, Position = pdPos, RotationDeg = new Vec3(0, 74, 0) });
        Emit(new RefElement { Target = "#kirov_spine_flank_pd_barrels", Layer = L, Position = pdPos, RotationDeg = new Vec3(-10, 74, 0) });

        return (sb.ToString(), totalCount);
    }

    // =========================================================================
    // SPINE 2 — STARBOARD (-X) HALF + CENTERLINE KEEL BRIDGE & DORSAL/VENTRAL TURRETS
    // =========================================================================

    public static (string Source, int ElementCount) GenerateSpine2TdcadSource()
    {
        var sb = new StringBuilder();
        int totalCount = 0;

        void Emit(TdcadElement el, string indent = "")
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(el, indent: indent));
            totalCount++;
        }

        const string L = "kirov_spine2";
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# KIROV CLASS DESTROYER — MODERNIZED MIDSHIP ARMORED SPINE (STARBOARD + CORE)");
        sb.AppendLine("# High-Resolution Animation-Ready Replacement for Kirov_spine2.ldr");
        sb.AppendLine("# Local Centerline = X +3.5 (maps to X_fore = -2.0 when placed at POS -5.5 0 -23.5)");
        sb.AppendLine("#");
        sb.AppendLine("# ANIMATION & TURRET RIGGING GUIDE:");
        sb.AppendLine("#   1. Center Dorsal Heavy Twin-Railgun Main Spine Turret (360-deg 2-axis gimbal):");
        sb.AppendLine("#      - Yaw:   ROT 0 <yawDeg> 0 on BOTH #kirov_spine_dorsal_head & #kirov_spine_dorsal_barrels");
        sb.AppendLine("#      - Pitch: ROT <pitchDeg> <yawDeg> 0 on #kirov_spine_dorsal_barrels (negative = aim UP)");
        sb.AppendLine("#      - VFX:   PT kirov_spine_dorsal_muzzle_left & PT kirov_spine_dorsal_muzzle_right");
        sb.AppendLine("#   2. Center Ventral Dual Point-Defense Belly Turret (360-deg inverted 2-axis gimbal):");
        sb.AppendLine("#      - Yaw:   ROT 0 <yawDeg> 0 on BOTH #kirov_spine_ventral_head & #kirov_spine_ventral_barrels");
        sb.AppendLine("#      - Pitch: ROT <pitchDeg> <yawDeg> 0 on #kirov_spine_ventral_barrels (positive = aim DOWN)");
        sb.AppendLine("#      - VFX:   PT kirov_spine_ventral_muzzle_left & PT kirov_spine_ventral_muzzle_right");
        sb.AppendLine("#   3. Starboard Broadside Point-Defense Autocannon Turret (2-axis gimbal):");
        sb.AppendLine("#      - Yaw:   ROT 0 <yawDeg> 0 on BOTH #kirov_spine_flank_pd_head & #kirov_spine_flank_pd_barrels");
        sb.AppendLine("#      - Pitch: ROT <pitchDeg> <yawDeg> 0 on #kirov_spine_flank_pd_barrels");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        foreach (var mat in BuildKirovSpineMaterials())
            Emit(mat);
        sb.AppendLine();

        Emit(new LayerDef { Name = L, Hidden = false, Cutaway = false, Alpha = 0.24f });
        sb.AppendLine();

        // Articulated Turret Sub-Models
        sb.AppendLine("# --- Dorsal Heavy Twin-Railgun Main Spine Turret Head (Origin = Yaw Axle) ---");
        Emit(new SubmodelBegin { Name = "kirov_spine_dorsal_head" });
        foreach (var el in BuildDorsalMainTurretHead(L)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Dorsal Heavy Twin-Railgun Main Spine Barrels (Origin = Trunnion Axle) ---");
        Emit(new SubmodelBegin { Name = "kirov_spine_dorsal_barrels" });
        foreach (var el in BuildDorsalMainTurretBarrels(L)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Ventral Dual Point-Defense Belly Turret Head (Origin = Yaw Axle) ---");
        Emit(new SubmodelBegin { Name = "kirov_spine_ventral_head" });
        foreach (var el in BuildVentralBellyTurretHead(L)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Ventral Dual Point-Defense Belly Barrels (Origin = Trunnion Axle) ---");
        Emit(new SubmodelBegin { Name = "kirov_spine_ventral_barrels" });
        foreach (var el in BuildVentralBellyTurretBarrels(L)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Starboard Broadside Point-Defense Turret Head (Origin = Yaw Axle) ---");
        Emit(new SubmodelBegin { Name = "kirov_spine_flank_pd_head" });
        foreach (var el in BuildFlankPdTurretHead(L)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Starboard Broadside Point-Defense Twin Barrels (Origin = Trunnion Axle) ---");
        Emit(new SubmodelBegin { Name = "kirov_spine_flank_pd_barrels" });
        foreach (var el in BuildFlankPdTurretBarrels(L)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        // Centerline Structural Spine Keel, Reactor Coolant Pipes & Dorsal/Ventral Barbettes
        sb.AppendLine("# --- Centerline Armored Structural Keel Spine, Coolant Conduits & Turret Barbettes ---");
        foreach (var el in BuildCenterlineSpineCore(CX2, L))
            Emit(el);
        sb.AppendLine();

        // Starboard (-X) Armored Ribs, Radiator Wing & Broadside Systems
        sb.AppendLine("# --- Starboard (-X) Alternating Bronze/Cobalt Armored Spine Ribs, Radiator Wing & Casemates ---");
        foreach (var el in BuildHalfSpineFlank(CX2, side: -1.0, L, "stbd"))
            Emit(el);
        sb.AppendLine();

        // Articulated Weapon Instances
        sb.AppendLine("# --- Center Dorsal 2-Axis Heavy Twin-Railgun Main Spine Battery Turret ---");
        var dorsalPos = new Vec3(CX2, 3.68, 4.0);
        Emit(new RefElement { Target = "#kirov_spine_dorsal_head",    Layer = L, Position = dorsalPos, RotationDeg = new Vec3(0, 16, 0) });
        Emit(new RefElement { Target = "#kirov_spine_dorsal_barrels", Layer = L, Position = dorsalPos, RotationDeg = new Vec3(-8, 16, 0) });
        sb.AppendLine();

        sb.AppendLine("# --- Center Ventral 2-Axis Dual Point-Defense Belly Turret ---");
        var ventralPos = new Vec3(CX2, -3.12, 4.0);
        Emit(new RefElement { Target = "#kirov_spine_ventral_head",    Layer = L, Position = ventralPos, RotationDeg = new Vec3(0, -22, 0) });
        Emit(new RefElement { Target = "#kirov_spine_ventral_barrels", Layer = L, Position = ventralPos, RotationDeg = new Vec3(12, -22, 0) });
        sb.AppendLine();

        sb.AppendLine("# --- Starboard Broadside Articulated 2-Axis Point-Defense Autocannon Turret ---");
        var pdPos = new Vec3(CX2 - 5.35, 1.05, 7.0);
        Emit(new RefElement { Target = "#kirov_spine_flank_pd_head",    Layer = L, Position = pdPos, RotationDeg = new Vec3(0, -74, 0) });
        Emit(new RefElement { Target = "#kirov_spine_flank_pd_barrels", Layer = L, Position = pdPos, RotationDeg = new Vec3(-10, -74, 0) });

        return (sb.ToString(), totalCount);
    }

    // =========================================================================
    // 1. CENTERLINE STRUCTURAL KEEL CORE, CONDUITS & TURRET BARBETTES
    // =========================================================================

    private static List<GeometryElement> BuildCenterlineSpineCore(double cx, string layer)
    {
        var g = new List<GeometryElement>();

        // 1A. Continuous Heavy Structural Spine Girder Core (Z = -8.0 -> +15.8)
        g.Add(new BoxElement { Material = "kr_spine_machinery", Layer = layer, Position = new Vec3(cx, 0.15, 3.9), Size = new Vec3(4.2, 4.35, 23.6) });
        // Dorsal armored spine deck walkway plate + ribbed stiffening greebles
        g.Add(new BoxElement { Material = "kr_deck_metal", Layer = layer, Position = new Vec3(cx, 2.48, 3.7), Size = new Vec3(3.85, 0.42, 23.0) });
        g.Add(new GreebleElement
        {
            Material = "kr_gunmetal", Layer = layer,
            Position = new Vec3(cx, 2.72, 10.6), Size = new Vec3(2.2, 0.16, 4.8),
            Style = GreebleStyle.Ribs, Density = 6, Seed = 301
        });
        g.Add(new GreebleElement
        {
            Material = "kr_gunmetal", Layer = layer,
            Position = new Vec3(cx, 2.72, -3.2), Size = new Vec3(2.2, 0.16, 5.8),
            Style = GreebleStyle.Ribs, Density = 6, Seed = 307
        });

        // Ventral heavy armored keel truss spine + central recessed bus trench
        g.Add(new BoxElement { Material = "kr_deck_metal", Layer = layer, Position = new Vec3(cx, -2.28, 3.9), Size = new Vec3(3.4, 0.56, 23.4) });
        g.Add(new BoxElement { Material = "kr_dark_steel", Layer = layer, Position = new Vec3(cx, -2.62, 3.9), Size = new Vec3(1.65, 0.28, 22.8) });

        // 1B. Twin Longitudinal Copper Reactor Coolant Pipes & Cyan Power-Bus Strips (Dorsal + Ventral)
        foreach (double s in new[] { -1.0, 1.0 })
        {
            // Dorsal copper high-pressure reactor coolant pipes (Z = -7.6 -> +13.4)
            g.Add(new CylElement
            {
                Material = "kr_copper", Layer = layer,
                Position = new Vec3(cx + s * 1.48, 2.78, 2.9),
                Radius = 0.24, Length = 21.0, Segments = 14, RotationDeg = new Vec3(90, 0, 0)
            });
            // Parallel gunmetal armored shield conduit
            g.Add(new CylElement
            {
                Material = "kr_gunmetal", Layer = layer,
                Position = new Vec3(cx + s * 1.08, 2.74, 2.9),
                Radius = 0.14, Length = 20.6, Segments = 12, RotationDeg = new Vec3(90, 0, 0)
            });

            // Flanged chrome pipe clamp collars at every inter-rib bulkhead station
            foreach (double zClamp in new[] { -5.8, -1.0, 1.2, 6.8, 9.0, 12.2 })
            {
                g.Add(new CylElement
                {
                    Material = "kr_chrome", Layer = layer,
                    Position = new Vec3(cx + s * 1.48, 2.78, zClamp),
                    Radius = 0.31, Length = 0.26, Segments = 14, RotationDeg = new Vec3(90, 0, 0)
                });
            }

            // Ventral armored coolant manifolds + glowing cyan reactor power bus strips
            g.Add(new CylElement
            {
                Material = "kr_gunmetal", Layer = layer,
                Position = new Vec3(cx + s * 1.28, -2.64, 3.9),
                Radius = 0.22, Length = 22.6, Segments = 12, RotationDeg = new Vec3(90, 0, 0)
            });
            g.Add(new BoxElement
            {
                Material = "kr_glow_cyan", Layer = layer,
                Position = new Vec3(cx + s * 0.52, -2.78, 3.9),
                Size = new Vec3(0.14, 0.08, 21.8)
            });
        }

        // 1C. Transverse Armored Splice Bulkhead Bridges across the Spine Centerline (honors spine2's center cap plates!)
        // Forward docking bridge (Z = +13.6) & Aft citadel bridge (Z = -6.0)
        g.Add(new BoxElement { Material = "kr_armor_bronze", Layer = layer, Position = new Vec3(cx, 2.72, 13.4), Size = new Vec3(4.3, 0.72, 3.2) });
        g.Add(new BoxElement { Material = "kr_armor_bronze", Layer = layer, Position = new Vec3(cx, 2.76, -6.0), Size = new Vec3(4.3, 0.84, 3.8) });
        // Cobalt bridge saddles aligning with Ribs 2 & 4 (Z = +9.0 and Z = -1.0)
        foreach (double zBlue in new[] { 9.0, -1.0 })
        {
            g.Add(new BoxElement { Material = "kr_cobalt_trim", Layer = layer, Position = new Vec3(cx, 2.86, zBlue), Size = new Vec3(4.1, 0.56, 2.15) });
            g.Add(new BoxElement { Material = "kr_cobalt_trim", Layer = layer, Position = new Vec3(cx, -2.72, zBlue), Size = new Vec3(3.6, 0.52, 2.05) });
        }

        // 1D. Midship Dorsal Circular Armored Turret Barbette (Z = +4.0, upgrades 4150.DAT round 2x2 tile!)
        g.Add(new BoxElement   { Material = "kr_armor_bronze", Layer = layer, Position = new Vec3(cx, 2.76, 4.0), Size = new Vec3(4.35, 0.78, 4.35) });
        g.Add(new CylElement   { Material = "kr_gunmetal",     Layer = layer, Position = new Vec3(cx, 3.26, 4.0), Radius = 2.05, Length = 0.42, Segments = 24 });
        g.Add(new CylElement   { Material = "kr_cobalt_trim",  Layer = layer, Position = new Vec3(cx, 3.48, 4.0), Radius = 1.88, Length = 0.24, Segments = 24 });
        g.Add(new CylElement   { Material = "kr_chrome",       Layer = layer, Position = new Vec3(cx, 3.60, 4.0), Radius = 1.62, Length = 0.12, Segments = 24 });
        // Forward & aft armored turret blast-deflector glacis wedges framing the dorsal barbette
        g.Add(new WedgeElement { Material = "kr_tan_alloy", Layer = layer, Position = new Vec3(cx, 3.24, 6.55), Size = new Vec3(2.8, 0.62, 0.95), RotationDeg = new Vec3(0, 180, 0) });
        g.Add(new WedgeElement { Material = "kr_tan_alloy", Layer = layer, Position = new Vec3(cx, 3.24, 1.45), Size = new Vec3(2.8, 0.62, 0.95), RotationDeg = new Vec3(0, 0, 0) });

        // 1E. Midship Ventral Circular Belly Turret Barbette (Z = +4.0, opposite the dorsal turret!)
        g.Add(new BoxElement { Material = "kr_armor_bronze", Layer = layer, Position = new Vec3(cx, -2.55, 4.0), Size = new Vec3(3.85, 0.68, 4.15) });
        g.Add(new CylElement { Material = "kr_gunmetal",     Layer = layer, Position = new Vec3(cx, -2.92, 4.0), Radius = 1.65, Length = 0.34, Segments = 22 });
        g.Add(new CylElement { Material = "kr_cobalt_trim",  Layer = layer, Position = new Vec3(cx, -3.08, 4.0), Radius = 1.48, Length = 0.18, Segments = 22 });

        return g;
    }

    // =========================================================================
    // 2. MIRROR-SYMMETRIC HALF-SPINE FLANK (5 ARMORED RIBS, RADIATOR WING, CASEMATES)
    // =========================================================================

    private static List<GeometryElement> BuildHalfSpineFlank(double cx, double side, string layer, string sideTag)
    {
        var g = new List<GeometryElement>();
        double xSign = side; // +1 for spine1 (Port), -1 for spine2 (Starboard)

        // Helper for chamfered armored rib bulkhead block (upper shoulder + main flank + lower keel cowl)
        void AddArmoredRib(double zCenter, double zLen, string primaryMat, bool isCobalt, bool isMidCitadel)
        {
            double xOut = isCobalt ? 5.95 : 5.75;
            double xIn = 2.05;
            double xMid = cx + xSign * ((xIn + xOut) * 0.5);
            double wMain = xOut - xIn; // ~3.7 - 3.9m

            // Main armored flank hull block
            g.Add(new BoxElement
            {
                Material = primaryMat, Layer = layer,
                Position = new Vec3(xMid, 0.72, zCenter),
                Size = new Vec3(wMain, 3.70, zLen)
            });

            // Sloped upper dorsal shoulder chamfer (smoothly replaces blocky 6091.DAT curved bricks!)
            g.Add(new WedgeElement
            {
                Material = primaryMat, Layer = layer,
                Position = new Vec3(cx + xSign * (xOut - 0.55), 2.98, zCenter),
                Size = new Vec3(zLen, 0.88, 1.12),
                RotationDeg = new Vec3(0, xSign > 0 ? 90 : -90, 0)
            });
            // Flat armored dorsal shoulder top cap
            g.Add(new BoxElement
            {
                Material = primaryMat, Layer = layer,
                Position = new Vec3(cx + xSign * (xIn + (wMain - 1.12) * 0.5), 2.98, zCenter),
                Size = new Vec3(wMain - 1.10, 0.88, zLen)
            });

            // Outboard vertical armor applique plate & bevel skirt
            g.Add(new BoxElement
            {
                Material = isCobalt ? "kr_armor_bronze" : "kr_gunmetal", Layer = layer,
                Position = new Vec3(cx + xSign * (xOut + 0.14), 0.72, zCenter),
                Size = new Vec3(0.28, 2.35, zLen * 0.78)
            });
            // Recessed glowing amber/cyan flank marker stripe on outer rib face
            g.Add(new BoxElement
            {
                Material = isCobalt ? "kr_glow_cyan" : "kr_glow_amber", Layer = layer,
                Position = new Vec3(cx + xSign * (xOut + 0.29), 1.48, zCenter),
                Size = new Vec3(0.08, 0.22, zLen * 0.52)
            });

            // Ventral tapered inverted-slope armored keel cowl (replaces blocky 3747/4287 inverted slopes!)
            g.Add(new BoxElement
            {
                Material = primaryMat, Layer = layer,
                Position = new Vec3(cx + xSign * 3.15, -1.85, zCenter),
                Size = new Vec3(2.55, 1.55, zLen * 0.94)
            });
            g.Add(new WedgeElement
            {
                Material = primaryMat, Layer = layer,
                Position = new Vec3(cx + xSign * 5.05, -1.85, zCenter),
                Size = new Vec3(zLen * 0.94, 1.55, 1.35),
                RotationDeg = new Vec3(0, xSign > 0 ? -90 : 90, 180)
            });
            // Lower keel armor rub-strake rib
            g.Add(new BoxElement
            {
                Material = "kr_gunmetal", Layer = layer,
                Position = new Vec3(cx + xSign * 2.85, -2.78, zCenter),
                Size = new Vec3(1.85, 0.34, zLen * 0.88)
            });

            // Dorsal rib-top details: cobalt ribs get tan-alloy sensor fairing strips; mid-citadel gets radiator louvers!
            if (isCobalt)
            {
                g.Add(new BoxElement
                {
                    Material = "kr_tan_alloy", Layer = layer,
                    Position = new Vec3(cx + xSign * 3.45, 3.52, zCenter),
                    Size = new Vec3(2.25, 0.24, zLen * 0.68)
                });
                g.Add(new BoxElement
                {
                    Material = "kr_dark_steel", Layer = layer,
                    Position = new Vec3(cx + xSign * 3.45, 3.66, zCenter),
                    Size = new Vec3(1.15, 0.12, zLen * 0.42)
                });
            }
            else if (isMidCitadel)
            {
                // Dorsal recessed cooling radiator deck panel (upgrades 2412B.DAT dorsal grill tile!)
                g.Add(new BoxElement
                {
                    Material = "kr_radiator_fins", Layer = layer,
                    Position = new Vec3(cx + xSign * 3.55, 3.48, zCenter),
                    Size = new Vec3(2.35, 0.18, zLen * 0.84)
                });
            }
            else
            {
                g.Add(new GreebleElement
                {
                    Material = "kr_gunmetal", Layer = layer,
                    Position = new Vec3(cx + xSign * 3.55, 3.46, zCenter),
                    Size = new Vec3(2.20, 0.16, zLen * 0.72),
                    Style = GreebleStyle.Panels, Density = 4, Seed = (int)(System.Math.Abs(zCenter * 17) + (xSign > 0 ? 11 : 23))
                });
            }
        }

        // 2A. Continuous Recessed Mechanical Flank Trench Backing (visible between all 5 ribs!)
        g.Add(new BoxElement
        {
            Material = "kr_spine_machinery", Layer = layer,
            Position = new Vec3(cx + xSign * 3.35, 0.35, 3.8),
            Size = new Vec3(2.75, 3.65, 22.8)
        });
        // Heavy dark-steel longitudinal armor stringer rails running through every rib
        g.Add(new BoxElement
        {
            Material = "kr_dark_steel", Layer = layer,
            Position = new Vec3(cx + xSign * 4.78, -0.45, 3.8),
            Size = new Vec3(0.42, 0.68, 22.4)
        });
        g.Add(new BoxElement
        {
            Material = "kr_gunmetal", Layer = layer,
            Position = new Vec3(cx + xSign * 4.75, 2.05, 3.8),
            Size = new Vec3(0.36, 0.44, 22.0)
        });

        // 2B. The 5 Alternating Armored Ribs along Z = -8.0 -> +15.8!
        // Rib 1 (Forward Bulkhead, Z = +11.6 -> +14.6, plus recessed docking collar into Kirov_head Z = +14.6 -> +15.8)
        AddArmoredRib(zCenter: 13.1, zLen: 2.95, primaryMat: "kr_armor_bronze", isCobalt: false, isMidCitadel: false);
        // Recessed forward structural mating collar socketing cleanly into Kirov_head_Modernized (Z_fore = -9.5)
        g.Add(new BoxElement
        {
            Material = "kr_gunmetal", Layer = layer,
            Position = new Vec3(cx + xSign * 3.25, 0.65, 15.2),
            Size = new Vec3(2.55, 3.45, 1.35)
        });
        g.Add(new BoxElement
        {
            Material = "kr_cobalt_trim", Layer = layer,
            Position = new Vec3(cx + xSign * 4.45, 0.65, 15.15),
            Size = new Vec3(0.34, 2.55, 1.25)
        });

        // Rib 2 (Forward Royal-Cobalt Girdle Collar, Z = +7.9 -> +10.2)
        AddArmoredRib(zCenter: 9.05, zLen: 2.25, primaryMat: "kr_cobalt_trim", isCobalt: true, isMidCitadel: false);

        // Rib 3 (Midship Main Radiator & Citadel Bastion, Z = +1.9 -> +6.1)
        AddArmoredRib(zCenter: 4.0, zLen: 4.15, primaryMat: "kr_armor_bronze", isCobalt: false, isMidCitadel: true);

        // Rib 4 (Aft Royal-Cobalt Girdle Collar, Z = -2.2 -> +0.1)
        AddArmoredRib(zCenter: -1.05, zLen: 2.25, primaryMat: "kr_cobalt_trim", isCobalt: true, isMidCitadel: false);

        // Rib 5 (Aft Citadel Transition Bulkhead mating cleanly into Kirov_rear, Z = -8.0 -> -4.0)
        AddArmoredRib(zCenter: -6.0, zLen: 3.95, primaryMat: "kr_armor_bronze", isCobalt: false, isMidCitadel: false);

        // 2C. Massive High-Resolution Tapered Lateral Thermal Radiator Wing (Z = +4.0, X_offset = +5.6 -> +12.3!)
        // Replaces the flat gray 2508.DAT LEGO plate with an industrial multi-vane armored thermal wing!
        double zW = 4.0;
        // Wing-root armored structural collar + diagonal dorsal/ventral stabilizer gusset struts
        g.Add(new BoxElement
        {
            Material = "kr_armor_bronze", Layer = layer,
            Position = new Vec3(cx + xSign * 6.05, -0.35, zW),
            Size = new Vec3(1.15, 1.42, 4.35)
        });
        g.Add(new WedgeElement
        {
            Material = "kr_gunmetal", Layer = layer,
            Position = new Vec3(cx + xSign * 6.95, 0.62, zW),
            Size = new Vec3(3.25, 0.82, 1.55),
            RotationDeg = new Vec3(0, xSign > 0 ? 90 : -90, 0)
        });
        g.Add(new WedgeElement
        {
            Material = "kr_gunmetal", Layer = layer,
            Position = new Vec3(cx + xSign * 6.85, -1.32, zW),
            Size = new Vec3(3.05, 0.76, 1.40),
            RotationDeg = new Vec3(0, xSign > 0 ? -90 : 90, 180)
        });

        // Main Radiator Core Slab textured with our brand-new kirov_radiator_fins.png (X_offset = 6.5 -> 11.75)
        g.Add(new BoxElement
        {
            Material = "kr_radiator_fins", Layer = layer,
            Position = new Vec3(cx + xSign * 9.15, -0.35, zW),
            Size = new Vec3(5.35, 0.44, 3.35)
        });
        // Swept armored gunmetal & bronze leading-edge / trailing-edge fairing cuffs
        g.Add(new BoxElement
        {
            Material = "kr_armor_bronze", Layer = layer,
            Position = new Vec3(cx + xSign * 9.10, -0.35, zW + 1.82),
            Size = new Vec3(5.45, 0.56, 0.34)
        });
        g.Add(new WedgeElement
        {
            Material = "kr_gunmetal", Layer = layer,
            Position = new Vec3(cx + xSign * 9.10, -0.35, zW + 2.24),
            Size = new Vec3(5.35, 0.52, 0.54),
            RotationDeg = new Vec3(0, 0, 0)
        });
        g.Add(new BoxElement
        {
            Material = "kr_armor_bronze", Layer = layer,
            Position = new Vec3(cx + xSign * 9.10, -0.35, zW - 1.82),
            Size = new Vec3(5.45, 0.56, 0.34)
        });
        g.Add(new WedgeElement
        {
            Material = "kr_gunmetal", Layer = layer,
            Position = new Vec3(cx + xSign * 9.10, -0.35, zW - 2.24),
            Size = new Vec3(5.35, 0.52, 0.54),
            RotationDeg = new Vec3(0, 180, 0)
        });
        // 3 raised metallic transverse structural cooling spars across the radiator face
        foreach (double dxRib in new[] { 7.45, 9.15, 10.85 })
        {
            g.Add(new BoxElement
            {
                Material = "kr_gunmetal", Layer = layer,
                Position = new Vec3(cx + xSign * dxRib, -0.35, zW),
                Size = new Vec3(0.28, 0.64, 3.85)
            });
            g.Add(new CylElement
            {
                Material = "kr_copper", Layer = layer,
                Position = new Vec3(cx + xSign * (dxRib + 0.24), -0.35, zW),
                Radius = 0.14, Length = 3.65, Segments = 10, RotationDeg = new Vec3(90, 0, 0)
            });
        }
        // Armored Wingtip RCS Thruster & Navigation Beacon Pod (X_offset = 12.1)
        g.Add(new BoxElement
        {
            Material = "kr_armor_bronze", Layer = layer,
            Position = new Vec3(cx + xSign * 12.05, -0.35, zW),
            Size = new Vec3(0.62, 0.86, 3.55)
        });
        g.Add(new BoxElement
        {
            Material = "kr_cobalt_trim", Layer = layer,
            Position = new Vec3(cx + xSign * 12.35, -0.35, zW),
            Size = new Vec3(0.24, 0.64, 2.45)
        });
        // Wingtip navigation strobe (Port = amber/red-gold, Starboard = cyan-blue!)
        g.Add(new BoxElement
        {
            Material = xSign > 0 ? "kr_glow_amber" : "kr_glow_cyan", Layer = layer,
            Position = new Vec3(cx + xSign * 12.50, -0.35, zW + 0.85),
            Size = new Vec3(0.14, 0.24, 0.55)
        });
        // Wingtip dorsal & ventral attitude RCS thruster bells
        g.Add(new CylElement { Material = "kr_dark_steel", Layer = layer, Position = new Vec3(cx + xSign * 12.05,  0.18, zW - 0.95), Radius = 0.22, Length = 0.26, Segments = 12 });
        g.Add(new CylElement { Material = "kr_dark_steel", Layer = layer, Position = new Vec3(cx + xSign * 12.05, -0.88, zW - 0.95), Radius = 0.22, Length = 0.26, Segments = 12 });

        // 2D. Inter-Rib Broadside Weapon & Mechanical Systems (honors 4073.DAT & 50746.dat flank details!)
        // (i) Forward (Z = +10.9) & Aft (Z = -3.1) Twin-Cell Recessed Broadside Torpedo / Countermeasure Casemates
        foreach (var (zTorp, zTag) in new[] { (10.95, "fwd"), (-3.10, "aft") })
        {
            g.Add(new BoxElement
            {
                Material = "kr_dark_steel", Layer = layer,
                Position = new Vec3(cx + xSign * 5.05, 0.55, zTorp),
                Size = new Vec3(0.95, 1.85, 1.25)
            });
            // Sloped bronze blast-hood shield above casemate (upgrades 50746.dat cheese slope!)
            g.Add(new WedgeElement
            {
                Material = "kr_armor_bronze", Layer = layer,
                Position = new Vec3(cx + xSign * 5.15, 1.72, zTorp),
                Size = new Vec3(1.25, 0.52, 0.95),
                RotationDeg = new Vec3(0, xSign > 0 ? 90 : -90, 0)
            });
            // Twin armored broadside torpedo launch tubes + glowing orange warhead readiness tips
            foreach (double dy in new[] { 0.42, -0.38 })
            {
                g.Add(new CylElement
                {
                    Material = "kr_gunmetal", Layer = layer,
                    Position = new Vec3(cx + xSign * 5.42, 0.55 + dy, zTorp),
                    Radius = 0.26, Length = 0.62, Segments = 14, RotationDeg = new Vec3(0, 0, 90)
                });
                g.Add(new CylElement
                {
                    Material = "kr_missile_tip", Layer = layer,
                    Position = new Vec3(cx + xSign * 5.64, 0.55 + dy, zTorp),
                    Radius = 0.14, Length = 0.12, Segments = 10, RotationDeg = new Vec3(0, 0, 90)
                });
            }
            g.Add(new PtElement { Name = $"kirov_spine_torp_{sideTag}_{zTag}", Layer = layer, Position = new Vec3(cx + xSign * 5.80, 0.55, zTorp) });
        }

        // (ii) Mid-Forward Inter-Rib Bay (Z = +7.0): Armored Sponson Pedestal for the Articulated Broadside PD Autocannon!
        g.Add(new BoxElement
        {
            Material = "kr_gunmetal", Layer = layer,
            Position = new Vec3(cx + xSign * 4.95, 0.45, 7.0),
            Size = new Vec3(1.15, 1.10, 1.45)
        });
        g.Add(new CylElement
        {
            Material = "kr_cobalt_trim", Layer = layer,
            Position = new Vec3(cx + xSign * 5.35, 0.85, 7.0),
            Radius = 0.62, Length = 0.36, Segments = 16
        });

        // (iii) Mid-Aft Inter-Rib Bay (Z = +1.0): Armored Coolant Manifold Exchange & Lateral RCS Thruster Pod
        g.Add(new BoxElement
        {
            Material = "kr_dark_steel", Layer = layer,
            Position = new Vec3(cx + xSign * 5.00, 0.55, 1.0),
            Size = new Vec3(0.92, 2.05, 1.45)
        });
        g.Add(new CylElement
        {
            Material = "kr_copper", Layer = layer,
            Position = new Vec3(cx + xSign * 5.38, 1.15, 1.0),
            Radius = 0.22, Length = 1.25, Segments = 12, RotationDeg = new Vec3(90, 0, 0)
        });
        g.Add(new BoxElement
        {
            Material = "kr_glow_cyan", Layer = layer,
            Position = new Vec3(cx + xSign * 5.48, 0.52, 1.0),
            Size = new Vec3(0.08, 0.18, 1.15)
        });
        // Lateral RCS thruster bell
        g.Add(new CylElement
        {
            Material = "kr_gunmetal", Layer = layer,
            Position = new Vec3(cx + xSign * 5.46, -0.18, 1.0),
            Radius = 0.32, Length = 0.44, Segments = 14, RotationDeg = new Vec3(0, 0, 90)
        });

        return g;
    }

    // =========================================================================
    // 3. ARTICULATED 2-AXIS TURRET SUB-MODELS (DORSAL MAIN, VENTRAL BELLY, FLANK PD)
    // =========================================================================

    private static List<GeometryElement> BuildDorsalMainTurretHead(string layer) =>
    [
        // Sleek low-profile heavy destroyer twin-railgun turret armored cupola (Origin = Yaw Axle)
        new CylElement   { Material = "kr_dark_steel",   Layer = layer, Position = new Vec3(0, 0.14, 0),    Radius = 1.48, Length = 0.28, Segments = 22 },
        new BoxElement   { Material = "kr_armor_bronze", Layer = layer, Position = new Vec3(0, 0.64, -0.22), Size = new Vec3(2.35, 0.88, 2.55) },
        // Sloped armored glacis front cheek plates
        new WedgeElement { Material = "kr_armor_bronze", Layer = layer, Position = new Vec3(0, 0.64, 1.40),  Size = new Vec3(2.05, 0.82, 0.72), RotationDeg = new Vec3(0, 0, 0) },
        // Cobalt tactical turret cheek armor wings
        new BoxElement   { Material = "kr_cobalt_trim",  Layer = layer, Position = new Vec3(-1.26, 0.62, -0.15), Size = new Vec3(0.28, 0.72, 2.05) },
        new BoxElement   { Material = "kr_cobalt_trim",  Layer = layer, Position = new Vec3( 1.26, 0.62, -0.15), Size = new Vec3(0.28, 0.72, 2.05) },
        // Armored turret roof cap + recessed fire-control optic rangefinder hood
        new BoxElement   { Material = "kr_tan_alloy",    Layer = layer, Position = new Vec3(0, 1.18, -0.35), Size = new Vec3(1.75, 0.26, 1.95) },
        new BoxElement   { Material = "kr_gunmetal",     Layer = layer, Position = new Vec3(0, 1.38, -0.58), Size = new Vec3(1.15, 0.26, 0.88) },
        new BoxElement   { Material = "kr_glow_cyan",    Layer = layer, Position = new Vec3(0, 1.38, -0.12), Size = new Vec3(0.86, 0.12, 0.08) },
        // Aft armored bustle counterweight & ammunition feed cooling fins
        new BoxElement   { Material = "kr_gunmetal",     Layer = layer, Position = new Vec3(0, 0.68, -1.78), Size = new Vec3(1.92, 0.66, 0.64) },
        new BoxElement   { Material = "kr_glow_amber",   Layer = layer, Position = new Vec3(0, 0.82, -2.12), Size = new Vec3(0.88, 0.14, 0.08) }
    ];

    private static List<GeometryElement> BuildDorsalMainTurretBarrels(string layer)
    {
        var g = new List<GeometryElement>
        {
            // Transverse armored trunnion mantlet cradle
            new CylElement { Material = "kr_chrome", Layer = layer, Position = new Vec3(0, 0.68, 0.88), Radius = 0.34, Length = 1.95, Segments = 14, RotationDeg = new Vec3(0, 0, 90) }
        };

        // Twin Heavy Naval Railgun / Mass-Driver Barrels (X = ±0.54, pointing +Z)
        foreach (var (sx, tag) in new[] { (-0.54, "left"), (0.54, "right") })
        {
            // Heavy armored breech shroud
            g.Add(new BoxElement { Material = "kr_gunmetal",     Layer = layer, Position = new Vec3(sx, 0.68, 1.55), Size = new Vec3(0.46, 0.48, 1.65) });
            // Main rifled steel barrel sleeve
            g.Add(new CylElement { Material = "kr_dark_steel",   Layer = layer, Position = new Vec3(sx, 0.68, 3.15), Radius = 0.16, Length = 2.65, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            // Copper & cobalt electromagnetic rail accelerator jacket collars
            g.Add(new CylElement { Material = "kr_cobalt_trim",  Layer = layer, Position = new Vec3(sx, 0.68, 2.55), Radius = 0.21, Length = 0.48, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "kr_copper",       Layer = layer, Position = new Vec3(sx, 0.68, 3.35), Radius = 0.19, Length = 0.28, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            // Glowing cyan magnetic accelerator rail strips flanking each barrel
            g.Add(new BoxElement { Material = "kr_glow_cyan",    Layer = layer, Position = new Vec3(sx, 0.85, 3.15), Size = new Vec3(0.08, 0.06, 1.85) });
            // Perforated flash-suppressor muzzle brake
            g.Add(new CylElement { Material = "kr_chrome",       Layer = layer, Position = new Vec3(sx, 0.68, 4.42), Radius = 0.20, Length = 0.32, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new PtElement { Name = $"kirov_spine_dorsal_muzzle_{tag}", Layer = layer, Position = new Vec3(sx, 0.68, 4.62) });
        }
        return g;
    }

    private static List<GeometryElement> BuildVentralBellyTurretHead(string layer) =>
    [
        // Inverted ventral dual point-defense ball-turret cupola (Origin = Yaw Axle, hanging downward -Y)
        new CylElement   { Material = "kr_dark_steel",   Layer = layer, Position = new Vec3(0, -0.14, 0),     Radius = 1.15, Length = 0.26, Segments = 20 },
        new BoxElement   { Material = "kr_armor_bronze", Layer = layer, Position = new Vec3(0, -0.54, -0.12), Size = new Vec3(1.65, 0.64, 1.75) },
        new BoxElement   { Material = "kr_cobalt_trim",  Layer = layer, Position = new Vec3(-0.88, -0.52, -0.10), Size = new Vec3(0.20, 0.48, 1.35) },
        new BoxElement   { Material = "kr_cobalt_trim",  Layer = layer, Position = new Vec3( 0.88, -0.52, -0.10), Size = new Vec3(0.20, 0.48, 1.35) },
        new BoxElement   { Material = "kr_tan_alloy",    Layer = layer, Position = new Vec3(0, -0.92, -0.18), Size = new Vec3(1.18, 0.18, 1.25) },
        new BoxElement   { Material = "kr_glow_amber",   Layer = layer, Position = new Vec3(0, -0.78, 0.78),  Size = new Vec3(0.68, 0.12, 0.08) }
    ];

    private static List<GeometryElement> BuildVentralBellyTurretBarrels(string layer)
    {
        var g = new List<GeometryElement>
        {
            new CylElement { Material = "kr_gunmetal", Layer = layer, Position = new Vec3(0, -0.54, 0.65), Radius = 0.22, Length = 1.35, Segments = 12, RotationDeg = new Vec3(0, 0, 90) }
        };
        foreach (var (sx, tag) in new[] { (-0.36, "left"), (0.36, "right") })
        {
            g.Add(new BoxElement { Material = "kr_gunmetal",   Layer = layer, Position = new Vec3(sx, -0.54, 1.15), Size = new Vec3(0.26, 0.28, 0.95) });
            g.Add(new CylElement { Material = "kr_dark_steel", Layer = layer, Position = new Vec3(sx, -0.54, 2.25), Radius = 0.10, Length = 1.85, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "kr_glow_cyan",  Layer = layer, Position = new Vec3(sx, -0.54, 3.12), Radius = 0.12, Length = 0.16, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new PtElement { Name = $"kirov_spine_ventral_muzzle_{tag}", Layer = layer, Position = new Vec3(sx, -0.54, 3.24) });
        }
        return g;
    }

    private static List<GeometryElement> BuildFlankPdTurretHead(string layer) =>
    [
        // Compact broadside 2-axis autocannon gimbal turret (Origin = Yaw Axle)
        new CylElement { Material = "kr_dark_steel",   Layer = layer, Position = new Vec3(0, 0.10, 0),     Radius = 0.56, Length = 0.20, Segments = 16 },
        new BoxElement { Material = "kr_armor_bronze", Layer = layer, Position = new Vec3(0, 0.44, -0.08), Size = new Vec3(0.88, 0.58, 0.96) },
        new BoxElement { Material = "kr_cobalt_trim",  Layer = layer, Position = new Vec3(0, 0.78, -0.12), Size = new Vec3(0.72, 0.16, 0.78) },
        new BoxElement { Material = "kr_glow_cyan",    Layer = layer, Position = new Vec3(0, 0.80, 0.28),  Size = new Vec3(0.42, 0.10, 0.08) }
    ];

    private static List<GeometryElement> BuildFlankPdTurretBarrels(string layer)
    {
        var g = new List<GeometryElement>
        {
            new CylElement { Material = "kr_chrome", Layer = layer, Position = new Vec3(0, 0.44, 0.34), Radius = 0.16, Length = 0.92, Segments = 12, RotationDeg = new Vec3(0, 0, 90) }
        };
        // Over-and-under twin rapid-fire PD autocannon barrels
        foreach (var (dy, tag) in new[] { (0.14, "upper"), (-0.14, "lower") })
        {
            g.Add(new BoxElement { Material = "kr_gunmetal",   Layer = layer, Position = new Vec3(0, 0.44 + dy, 0.68), Size = new Vec3(0.24, 0.18, 0.65) });
            g.Add(new CylElement { Material = "kr_dark_steel", Layer = layer, Position = new Vec3(0, 0.44 + dy, 1.52), Radius = 0.07, Length = 1.45, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "kr_glow_amber", Layer = layer, Position = new Vec3(0, 0.44 + dy, 2.22), Radius = 0.09, Length = 0.12, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new PtElement { Name = $"kirov_spine_flank_muzzle_{tag}", Layer = layer, Position = new Vec3(0, 0.44 + dy, 2.30) });
        }
        return g;
    }
}
