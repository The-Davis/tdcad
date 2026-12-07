using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record KirovSideDeckBuildReport(
    string SideDeckLeftPath,
    string SideDeckRightPath,
    string TexturesDirectory,
    int SideDeckLeftElements,
    int SideDeckRightElements,
    int ArticulatedTurretCountPerDeck,
    int TorpedoDrumCountPerDeck,
    int TextureFilesGenerated);

/// <summary>
/// Builds the high-resolution, zero-stud, animation-ready modernized angled 37-deg broadside wing decks
/// (`Kirov_side-deckl_Modernized.tdcad` &amp; `Kirov_side-deckr_Modernized.tdcad`) for the Kirov Class Destroyer.
///
/// Instantiated 4x total in `Kirov_rear.tdcad` (upper/lower port &amp; upper/lower starboard flanks at ±37° / ±143°):
///   - `Kirov_side-deckl_Modernized.tdcad`: `X = [-6.0, +4.0]` (inboard chine fairing on `-X` edge, `Z = [-14, +14]`)
///   - `Kirov_side-deckr_Modernized.tdcad`: `X = [-4.0, +6.0]` (inboard chine fairing on `+X` edge, `Z = [-14, +14]`)
///
/// Key upgraded &amp; rigged sub-systems (per deck; quadrupled across all 4 canted broadside flanks!):
///   - Heavy riveted rust-bronze broadside belt armor (`kirov_broadside_armor.png`) + beveled inboard chine flange
///   - 2x Articulated 2-axis Heavy Broadside Twin-Railgun Turrets (8 turrets / 16 heavy barrels ship-wide!)
///   - 2x Recessed Circular 4-Cell Broadside Anti-Ship Torpedo Drums with articulated split clam-shell blast doors
///   - 2x Inboard Multi-Vane 3D Thermal Radiator Louver Banks (16 titanium blades per deck = 64 blades ship-wide!)
///   - Central Mid-Flank Reactor Capacitor Vault framed by 4 bold royal-cobalt armor chevron buttresses
/// </summary>
public static class KirovSideDeckBuilder
{
    public const string SideDeckLeftFileName  = "Kirov_side-deckl_Modernized.tdcad";
    public const string SideDeckRightFileName = "Kirov_side-deckr_Modernized.tdcad";

    public static KirovSideDeckBuildReport BuildStandaloneSideDecks(string modelDirectory)
    {
        Directory.CreateDirectory(modelDirectory);
        string texDir = Path.Combine(modelDirectory, "textures");
        IndustrialTextureGenerator.GenerateKirovTextures(texDir);

        string outL = Path.Combine(modelDirectory, SideDeckLeftFileName);
        string outR = Path.Combine(modelDirectory, SideDeckRightFileName);

        var (srcL, cntL) = GenerateSideDeckSource(isLeft: true);
        var (srcR, cntR) = GenerateSideDeckSource(isLeft: false);

        File.WriteAllText(outL, srcL, Encoding.UTF8);
        File.WriteAllText(outR, srcR, Encoding.UTF8);

        return new KirovSideDeckBuildReport(
            SideDeckLeftPath: outL,
            SideDeckRightPath: outR,
            TexturesDirectory: texDir,
            SideDeckLeftElements: cntL,
            SideDeckRightElements: cntR,
            ArticulatedTurretCountPerDeck: 2, // 2 per deck x 4 decks = 8 heavy broadside twin turrets
            TorpedoDrumCountPerDeck: 2,       // 2 per deck x 4 decks = 8 circular 4-cell torpedo drums
            TextureFilesGenerated: 10);
    }

    public static List<MaterialDef> BuildKirovSideDeckMaterials()
    {
        var mats = KirovTopBottomDeckBuilder.BuildKirovCitadelMaterials();
        mats.Add(new MaterialDef
        {
            Name = "kr_broadside_armor",
            Color = new Color4(0.96f, 0.94f, 0.92f, 1f),
            Roughness = 0.43f,
            Metallic = 0.64f,
            TexturePath = "textures/kirov_broadside_armor.png",
            Tile = new Vec2(1, 1)
        });
        mats.Add(new MaterialDef
        {
            Name = "kr_broadside_casemate",
            Color = new Color4(0.95f, 0.96f, 0.98f, 1f),
            Roughness = 0.40f,
            Metallic = 0.78f,
            TexturePath = "textures/kirov_broadside_casemate.png",
            Tile = new Vec2(1, 1)
        });
        return mats;
    }

    public static (string Source, int ElementCount) GenerateSideDeckSource(bool isLeft)
    {
        var sb = new StringBuilder();
        int totalCount = 0;

        void Emit(TdcadElement el, string indent = "")
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(el, indent: indent));
            totalCount++;
        }

        string layer = isLeft ? "kirov_side_deckl" : "kirov_side_deckr";
        // innerEdge = -1 for side-deckl (inboard chine flange on -X [-6..-4]), +1 for side-deckr (+X [+4..+6])
        double innerEdge = isLeft ? -1.0 : 1.0;
        string sideLabel = isLeft ? "LEFT-CHINE (side-deckl)" : "RIGHT-CHINE (side-deckr)";

        sb.AppendLine("# ============================================================================");
        sb.AppendLine($"# KIROV CLASS DESTROYER — MODERNIZED 37-DEG BROADSIDE WING DECK ({sideLabel})");
        sb.AppendLine($"# High-Resolution Animation-Ready Replacement for {(isLeft ? "Kirov_side-deckl.ldr" : "Kirov_side-deckr.ldr")}");
        sb.AppendLine("#");
        sb.AppendLine("# ANIMATION & TURRET RIGGING GUIDE:");
        sb.AppendLine("#   1. 2x Heavy Broadside Twin-Railgun Turrets (Z = +5.0 fwd, Z = -5.0 aft | 2-axis gimbal):");
        sb.AppendLine("#      - Yaw:   ROT 0 <yawDeg> 0 on BOTH #kirov_side_turret_head & #kirov_side_turret_barrels");
        sb.AppendLine("#      - Pitch: ROT <pitchDeg> <yawDeg> 0 on #kirov_side_turret_barrels (negative = aim UP/outward)");
        sb.AppendLine("#      - VFX:   PT kirov_side_muzzle_left & PT kirov_side_muzzle_right");
        sb.AppendLine("#   2. 2x Circular 4-Cell Broadside Anti-Ship Torpedo Drums (Z = +10.0 fwd, Z = -10.0 aft):");
        sb.AppendLine("#      - Split clam-shell blast doors: ROT 0 0 <±openDeg> on #kirov_side_silo_door_l / _r (0=closed, 105=open)");
        sb.AppendLine("#      - VFX:   PT kirov_side_torp_1 .. PT kirov_side_torp_4");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        foreach (var mat in BuildKirovSideDeckMaterials())
            Emit(mat);
        sb.AppendLine();

        Emit(new LayerDef { Name = layer, Hidden = false, Cutaway = false, Alpha = 0.24f });
        sb.AppendLine();

        // =========================================================================
        // ARTICULATED REUSABLE SUB-MODELS (BROADSIDE TURRETS & TORPEDO SILO DOORS)
        // =========================================================================
        sb.AppendLine("# --- Heavy Broadside Twin-Railgun Turret Head (Origin = Yaw Axle) ---");
        Emit(new SubmodelBegin { Name = "kirov_side_turret_head" });
        foreach (var el in BuildBroadsideTurretHead(layer)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Heavy Broadside Twin-Railgun Barrels (Origin = Trunnion Axle) ---");
        Emit(new SubmodelBegin { Name = "kirov_side_turret_barrels" });
        foreach (var el in BuildBroadsideTurretBarrels(layer)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Heavy Circular 4-Cell Broadside Anti-Ship Torpedo Silo Drum ---");
        Emit(new SubmodelBegin { Name = "kirov_side_torp_drum" });
        foreach (var el in BuildTorpedoDrumHousing(layer)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Articulated Split Clam-Shell Torpedo Blast Door Left (Hinge at X = 0, spans +X) ---");
        Emit(new SubmodelBegin { Name = "kirov_side_silo_door_l" });
        foreach (var el in BuildSiloClamshellDoor(layer, doorSign: +1.0)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Articulated Split Clam-Shell Torpedo Blast Door Right (Hinge at X = 0, spans -X) ---");
        Emit(new SubmodelBegin { Name = "kirov_side_silo_door_r" });
        foreach (var el in BuildSiloClamshellDoor(layer, doorSign: -1.0)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        // =========================================================================
        // MAIN BROADSIDE ARMOR DECK, RADIATOR BANKS, CHEVRON NODE & BULKHEADS
        // =========================================================================
        sb.AppendLine("# --- Armored Broadside Hull Deck, Inboard Chine Fairing & Multi-Vane Radiator Banks ---");
        foreach (var el in BuildBroadsideDeckStructure(layer, innerEdge)) Emit(el);
        sb.AppendLine();

        // =========================================================================
        // ARTICULATED WEAPON & TORPEDO DRUM INSTANCES
        // =========================================================================
        sb.AppendLine("# --- 2x Articulated 2-Axis Heavy Broadside Twin-Railgun Turrets (Z = +5.0 fwd, Z = -5.0 aft) ---");
        double fwdYaw = -innerEdge * 14.0;
        double aftYaw = 180.0 + innerEdge * 14.0;
        Emit(new RefElement { Target = "#kirov_side_turret_head",    Layer = layer, Position = new Vec3(0, 0.92,  5.0), RotationDeg = new Vec3(0, fwdYaw, 0) });
        Emit(new RefElement { Target = "#kirov_side_turret_barrels", Layer = layer, Position = new Vec3(0, 0.92,  5.0), RotationDeg = new Vec3(-8, fwdYaw, 0) });
        Emit(new RefElement { Target = "#kirov_side_turret_head",    Layer = layer, Position = new Vec3(0, 0.92, -5.0), RotationDeg = new Vec3(0, aftYaw, 0) });
        Emit(new RefElement { Target = "#kirov_side_turret_barrels", Layer = layer, Position = new Vec3(0, 0.92, -5.0), RotationDeg = new Vec3(-8, aftYaw, 0) });
        sb.AppendLine();

        sb.AppendLine("# --- 2x Circular 4-Cell Broadside Anti-Ship Torpedo Silo Drums (Fwd Open, Aft Sealed) ---");
        // Forward drum (Z = +10.0): split clam-shell doors swung wide open ±105 deg revealing all 4 glowing torpedo tips!
        Emit(new RefElement { Target = "#kirov_side_torp_drum",    Layer = layer, Position = new Vec3(0, 0.40, 10.0) });
        Emit(new RefElement { Target = "#kirov_side_silo_door_l",  Layer = layer, Position = new Vec3(-1.46, 1.06, 10.0), RotationDeg = new Vec3(0, 0,  105) });
        Emit(new RefElement { Target = "#kirov_side_silo_door_r",  Layer = layer, Position = new Vec3( 1.46, 1.06, 10.0), RotationDeg = new Vec3(0, 0, -105) });

        // Aft drum (Z = -10.0): split clam-shell doors sealed flush (0 deg)!
        Emit(new RefElement { Target = "#kirov_side_torp_drum",    Layer = layer, Position = new Vec3(0, 0.40, -10.0) });
        Emit(new RefElement { Target = "#kirov_side_silo_door_l",  Layer = layer, Position = new Vec3(-1.46, 1.06, -10.0), RotationDeg = new Vec3(0, 0, 0) });
        Emit(new RefElement { Target = "#kirov_side_silo_door_r",  Layer = layer, Position = new Vec3( 1.46, 1.06, -10.0), RotationDeg = new Vec3(0, 0, 0) });

        return (sb.ToString(), totalCount);
    }

    // =========================================================================
    // 1. BROADSIDE ARMOR DECK, INBOARD CHINE FLANGE, RADIATOR RACKS & CASEMATES
    // =========================================================================

    private static List<GeometryElement> BuildBroadsideDeckStructure(string layer, double innerEdge)
    {
        var g = new List<GeometryElement>();
        double outerEdge = -innerEdge;

        // 1A. Main Broadside Armored Belt Plinth (X = [-4.0, +4.0], Z = [-14.0, +14.0], Y = [-0.80, +0.40])
        g.Add(new BoxElement { Material = "kr_broadside_armor", Layer = layer, Position = new Vec3(0.0, -0.20, 0.0), Size = new Vec3(7.92, 1.20, 27.85) });
        // Recessed central gunmetal machinery deck inlay
        g.Add(new BoxElement { Material = "kr_deck_metal", Layer = layer, Position = new Vec3(0.0, 0.42, 0.0), Size = new Vec3(5.65, 0.08, 25.40) });

        // 1B. Inboard Chine Sealing Flange (X = innerEdge * 5.0, width 2.0m — mates seamlessly with Kirov_top-bottomdeck!)
        g.Add(new BoxElement   { Material = "kr_broadside_armor", Layer = layer, Position = new Vec3(innerEdge * 4.96, -0.26, 0.0), Size = new Vec3(2.04, 1.06, 27.85) });
        g.Add(new BoxElement   { Material = "kr_gunmetal",        Layer = layer, Position = new Vec3(innerEdge * 5.88, -0.22, 0.0), Size = new Vec3(0.24, 1.12, 27.95) });
        // Structural bolt-rib spline along the inboard chine deck seam
        g.Add(new BoxElement   { Material = "kr_dark_steel",      Layer = layer, Position = new Vec3(innerEdge * 4.18, 0.36, 0.0), Size = new Vec3(0.36, 0.24, 27.40) });
        g.Add(new GreebleElement
        {
            Material = "kr_gunmetal", Layer = layer,
            Position = new Vec3(innerEdge * 5.02, 0.34, 0.0), Size = new Vec3(1.15, 0.14, 24.8),
            Style = GreebleStyle.Ribs, Density = 10, Seed = innerEdge < 0 ? 501 : 509
        });

        // 1C. Outboard Armored Gunwale Strake & Flanking Navigation Light Bars (X = outerEdge * 3.88)
        g.Add(new BoxElement { Material = "kr_gunmetal",   Layer = layer, Position = new Vec3(outerEdge * 3.88, -0.15, 0.0), Size = new Vec3(0.28, 1.24, 27.95) });
        g.Add(new BoxElement { Material = "kr_glow_cyan",  Layer = layer, Position = new Vec3(outerEdge * 4.04,  0.10,  7.5), Size = new Vec3(0.06, 0.14, 3.20) });
        g.Add(new BoxElement { Material = "kr_glow_cyan",  Layer = layer, Position = new Vec3(outerEdge * 4.04,  0.10, -7.5), Size = new Vec3(0.06, 0.14, 3.20) });
        // Outboard raised bronze armor cheek rails alongside both circular torpedo drums (honors 2431.DAT at Z = ±10!)
        foreach (double sz in new[] { -1.0, 1.0 })
        {
            g.Add(new BoxElement { Material = "kr_armor_bronze", Layer = layer, Position = new Vec3(outerEdge * 2.98, 0.68, sz * 10.0), Size = new Vec3(1.45, 0.56, 4.35) });
            g.Add(new BoxElement { Material = "kr_tan_alloy",    Layer = layer, Position = new Vec3(outerEdge * 2.98, 1.00, sz * 10.0), Size = new Vec3(0.82, 0.14, 3.45) });
        }

        // 1D. 2x Inboard Multi-Vane 3D Thermal Radiator Louver Banks (X = innerEdge * 2.96, Z = ±10.0 — upgrades 3743.DAT!)
        foreach (double sz in new[] { -1.0, 1.0 })
        {
            double zBank = sz * 10.0;
            // Armored dark-steel trough + glowing copper-amber thermal bed
            g.Add(new BoxElement { Material = "kr_dark_steel",    Layer = layer, Position = new Vec3(innerEdge * 2.96, 0.56, zBank), Size = new Vec3(1.58, 0.34, 4.95) });
            g.Add(new BoxElement { Material = "kr_radiator_fins", Layer = layer, Position = new Vec3(innerEdge * 2.96, 0.74, zBank), Size = new Vec3(1.26, 0.08, 4.55) });
            // Copper coolant header pipe along the inboard edge of the radiator trough
            g.Add(new CylElement { Material = "kr_copper",        Layer = layer, Position = new Vec3(innerEdge * 3.68, 0.86, zBank), Radius = 0.16, Length = 4.65, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });

            // 8 crisp angled 3D titanium heat-sink fin blades per bank (16 blades per deck = 64 across all 4 flanks!)
            for (int i = 0; i < 8; i++)
            {
                double zFin = zBank - 2.10 + i * 0.60;
                g.Add(new BoxElement
                {
                    Material = "kr_gunmetal", Layer = layer,
                    Position = new Vec3(innerEdge * 2.92, 0.96, zFin),
                    Size = new Vec3(1.36, 0.46, 0.16),
                    RotationDeg = new Vec3(sz > 0 ? 18 : -18, 0, 0)
                });
            }
        }

        // 1E. Fore & Aft Armored Transverse Bumper Bulkheads (Z = ±13.10 — upgrades 69.DAT end blocks!)
        foreach (double sz in new[] { -1.0, 1.0 })
        {
            g.Add(new BoxElement   { Material = "kr_armor_bronze", Layer = layer, Position = new Vec3(0.0, 0.76, sz * 13.05), Size = new Vec3(4.35, 0.72, 1.55) });
            g.Add(new WedgeElement { Material = "kr_gunmetal",     Layer = layer, Position = new Vec3(0.0, 1.24, sz * 13.05), Size = new Vec3(3.45, 0.32, 1.15), RotationDeg = new Vec3(0, sz > 0 ? 0 : 180, 0) });
            g.Add(new BoxElement   { Material = "kr_glow_amber",   Layer = layer, Position = new Vec3(0.0, 0.84, sz * 13.86), Size = new Vec3(2.15, 0.16, 0.08) });
        }

        // 1F. 2x Fortified Broadside Turret Casemate Emplacements (Z = +5.0 fwd & Z = -5.0 aft)
        foreach (double sz in new[] { -1.0, 1.0 })
        {
            double zTur = sz * 5.0;
            // Raised octagonal armor turret deck well + circular race ring
            g.Add(new BoxElement { Material = "kr_armor_bronze", Layer = layer, Position = new Vec3(0.0, 0.56, zTur), Size = new Vec3(4.35, 0.34, 4.15) });
            g.Add(new CylElement { Material = "kr_gunmetal",     Layer = layer, Position = new Vec3(0.0, 0.78, zTur), Radius = 1.66, Length = 0.24, Segments = 22 });
            g.Add(new CylElement { Material = "kr_cobalt_trim",  Layer = layer, Position = new Vec3(0.0, 0.90, zTur), Radius = 1.48, Length = 0.14, Segments = 22 });

            // Flanking Royal-Cobalt Sloped Armored Cheek Shields (X = ±3.05, upgrades cobalt 50746.dat!)
            foreach (double sx in new[] { -1.0, 1.0 })
            {
                g.Add(new WedgeElement
                {
                    Material = "kr_cobalt_trim", Layer = layer,
                    Position = new Vec3(sx * 3.05, 0.92, zTur),
                    Size = new Vec3(2.25, 0.98, 1.45),
                    RotationDeg = new Vec3(0, sx > 0 ? 90 : -90, 0)
                });
            }

            // Fore & Aft Sloped Dark-Steel Glacis Blast Deflector Wedges (upgrades 4x black 50746.dat around each gun pit!)
            g.Add(new WedgeElement { Material = "kr_dark_steel", Layer = layer, Position = new Vec3(0.0, 0.86, zTur + 2.15), Size = new Vec3(3.15, 0.78, 0.92), RotationDeg = new Vec3(0, 0, 0) });
            g.Add(new WedgeElement { Material = "kr_dark_steel", Layer = layer, Position = new Vec3(0.0, 0.86, zTur - 2.15), Size = new Vec3(3.15, 0.78, 0.92), RotationDeg = new Vec3(0, 180, 0) });
        }

        // 1G. Central Mid-Flank Reactor Capacitor & Royal-Cobalt Tactical Chevron Node (Z = -2.2 .. +2.2)
        // Directly honors the 4 bold cobalt chevrons & central black/gray emitter checkerboard at (0, 0, 0)!
        g.Add(new BoxElement { Material = "kr_broadside_casemate", Layer = layer, Position = new Vec3(0.0, 0.56, 0.0), Size = new Vec3(4.25, 0.36, 3.65) });
        // Central armored flux-capacitor / shield-emitter core module
        g.Add(new BoxElement { Material = "kr_gunmetal",           Layer = layer, Position = new Vec3(0.0, 0.88, 0.0), Size = new Vec3(2.55, 0.36, 2.35) });
        g.Add(new BoxElement { Material = "kr_tan_alloy",          Layer = layer, Position = new Vec3(0.0, 1.12, 0.0), Size = new Vec3(1.85, 0.16, 1.65) });
        // Twin glowing cyan harmonic capacitor bars + copper cross-bus feeds
        foreach (double sz in new[] { -0.45, 0.45 })
        {
            g.Add(new BoxElement { Material = "kr_glow_cyan", Layer = layer, Position = new Vec3(0.0, 1.22, sz), Size = new Vec3(1.45, 0.08, 0.24) });
        }
        foreach (double sx in new[] { -1.55, 1.55 })
        {
            g.Add(new CylElement { Material = "kr_copper", Layer = layer, Position = new Vec3(sx, 0.88, 0.0), Radius = 0.16, Length = 2.85, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
        }
        // 4 bold Royal-Cobalt Sloped Armor Chevron Buttresses flanking the central node!
        foreach (double sx in new[] { -1.0, 1.0 })
        {
            foreach (double sz in new[] { -1.02, 1.02 })
            {
                g.Add(new WedgeElement
                {
                    Material = "kr_cobalt_trim", Layer = layer,
                    Position = new Vec3(sx * 3.05, 0.90, sz),
                    Size = new Vec3(1.72, 0.94, 1.45),
                    RotationDeg = new Vec3(0, sx > 0 ? 90 : -90, 0)
                });
            }
        }

        return g;
    }

    // =========================================================================
    // 2. ARTICULATED BROADSIDE TURRET & SPLIT-DOOR TORPEDO DRUM SUB-MODELS
    // =========================================================================

    private static List<GeometryElement> BuildBroadsideTurretHead(string layer) =>
    [
        // Sleek Heavy Broadside Twin-Railgun Armored Gunhouse (Origin = Yaw Axle)
        new CylElement   { Material = "kr_dark_steel",     Layer = layer, Position = new Vec3(0, 0.14, 0),     Radius = 1.32, Length = 0.28, Segments = 20 },
        new BoxElement   { Material = "kr_turret_plating", Layer = layer, Position = new Vec3(0, 0.66, -0.20), Size = new Vec3(2.25, 0.86, 2.35) },
        new WedgeElement { Material = "kr_turret_plating", Layer = layer, Position = new Vec3(0, 0.64,  1.28), Size = new Vec3(1.95, 0.78, 0.68), RotationDeg = new Vec3(0, 0, 0) },
        // Royal-cobalt cheek armor trim + bronze roof cap + optical fire-control bar
        new BoxElement   { Material = "kr_cobalt_trim",    Layer = layer, Position = new Vec3(-1.20, 0.64, -0.15), Size = new Vec3(0.22, 0.72, 1.85) },
        new BoxElement   { Material = "kr_cobalt_trim",    Layer = layer, Position = new Vec3( 1.20, 0.64, -0.15), Size = new Vec3(0.22, 0.72, 1.85) },
        new BoxElement   { Material = "kr_armor_bronze",   Layer = layer, Position = new Vec3(0, 1.18, -0.28), Size = new Vec3(1.75, 0.22, 1.85) },
        new BoxElement   { Material = "kr_tan_alloy",      Layer = layer, Position = new Vec3(0, 1.36, -0.48), Size = new Vec3(1.12, 0.22, 0.82) },
        new BoxElement   { Material = "kr_glow_cyan",      Layer = layer, Position = new Vec3(0, 1.36, -0.06), Size = new Vec3(0.84, 0.10, 0.08) },
        // Aft armored bustle counterweight
        new BoxElement   { Material = "kr_gunmetal",       Layer = layer, Position = new Vec3(0, 0.68, -1.65), Size = new Vec3(1.82, 0.64, 0.56) },
        new BoxElement   { Material = "kr_glow_amber",     Layer = layer, Position = new Vec3(0, 0.80, -1.95), Size = new Vec3(0.92, 0.12, 0.08) }
    ];

    private static List<GeometryElement> BuildBroadsideTurretBarrels(string layer)
    {
        var g = new List<GeometryElement>
        {
            new CylElement { Material = "kr_chrome", Layer = layer, Position = new Vec3(0, 0.66, 0.86), Radius = 0.30, Length = 1.85, Segments = 14, RotationDeg = new Vec3(0, 0, 90) }
        };
        foreach (var (sx, tag) in new[] { (-0.56, "left"), (0.56, "right") })
        {
            g.Add(new BoxElement { Material = "kr_gunmetal",    Layer = layer, Position = new Vec3(sx, 0.66, 1.48), Size = new Vec3(0.44, 0.46, 1.45) });
            g.Add(new CylElement { Material = "kr_dark_steel",  Layer = layer, Position = new Vec3(sx, 0.66, 2.85), Radius = 0.15, Length = 2.25, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "kr_cobalt_trim", Layer = layer, Position = new Vec3(sx, 0.66, 2.38), Radius = 0.20, Length = 0.44, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "kr_copper",      Layer = layer, Position = new Vec3(sx, 0.66, 3.12), Radius = 0.18, Length = 0.26, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new BoxElement { Material = "kr_glow_cyan",   Layer = layer, Position = new Vec3(sx, 0.83, 2.95), Size = new Vec3(0.08, 0.06, 1.65) });
            g.Add(new CylElement { Material = "kr_chrome",      Layer = layer, Position = new Vec3(sx, 0.66, 3.92), Radius = 0.19, Length = 0.28, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new PtElement  { Name = $"kirov_side_muzzle_{tag}", Layer = layer, Position = new Vec3(sx, 0.66, 4.10) });
        }
        return g;
    }

    private static List<GeometryElement> BuildTorpedoDrumHousing(string layer)
    {
        var g = new List<GeometryElement>
        {
            // Heavy Dark-Gunmetal Circular 4-Cell Broadside Anti-Ship Torpedo Drum (R = 1.88m, upgrades 4150.DAT!)
            new CylElement { Material = "kr_gunmetal",   Layer = layer, Position = new Vec3(0, 0.26, 0), Radius = 1.88, Length = 0.52, Segments = 24 },
            new CylElement { Material = "kr_dark_steel", Layer = layer, Position = new Vec3(0, 0.52, 0), Radius = 1.68, Length = 0.16, Segments = 24 },
            new CylElement { Material = "kr_copper",     Layer = layer, Position = new Vec3(0, 0.56, 0), Radius = 1.48, Length = 0.08, Segments = 24 },
            new CylElement { Material = "kr_dark_steel", Layer = layer, Position = new Vec3(0, 0.44, 0), Radius = 1.38, Length = 0.24, Segments = 24 }
        };

        // 4 large heavy anti-ship torpedo silo tubes arranged in a 2x2 quad cluster inside the drum!
        int idx = 1;
        foreach (double sx in new[] { -0.58, 0.58 })
        {
            foreach (double sz in new[] { -0.58, 0.58 })
            {
                g.Add(new CylElement { Material = "kr_gunmetal",    Layer = layer, Position = new Vec3(sx, 0.48, sz), Radius = 0.42, Length = 0.24, Segments = 14 });
                g.Add(new CylElement { Material = "kr_missile_tip", Layer = layer, Position = new Vec3(sx, 0.61, sz), Radius = 0.29, Length = 0.14, Segments = 14 });
                g.Add(new PtElement  { Name = $"kirov_side_torp_{idx++}", Layer = layer, Position = new Vec3(sx, 0.80, sz) });
            }
        }
        return g;
    }

    private static List<GeometryElement> BuildSiloClamshellDoor(string layer, double doorSign) =>
    [
        // Split hinged armored blast door (Origin = Hinge Pin at X = 0; doorSign = +1 spans X [0..+1.45], -1 spans [-1.45..0])
        new CylElement { Material = "kr_chrome",             Layer = layer, Position = new Vec3(0, 0, 0),                Radius = 0.11, Length = 1.85, Segments = 10, RotationDeg = new Vec3(90, 0, 0) },
        new BoxElement { Material = "kr_broadside_casemate", Layer = layer, Position = new Vec3(doorSign * 0.72, 0.06, 0), Size = new Vec3(1.42, 0.16, 2.38) },
        new BoxElement { Material = "kr_armor_bronze",       Layer = layer, Position = new Vec3(doorSign * 0.72, 0.16, 0), Size = new Vec3(1.24, 0.08, 0.34) },
        new BoxElement { Material = "kr_cobalt_trim",        Layer = layer, Position = new Vec3(doorSign * 1.30, 0.15, 0), Size = new Vec3(0.20, 0.08, 1.92) }
    ];
}
