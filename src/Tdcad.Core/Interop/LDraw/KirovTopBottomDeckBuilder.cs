using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record KirovTopBottomDeckBuildReport(
    string DeckSubmodelPath,
    string TexturesDirectory,
    int TotalElements,
    int ArticulatedTurretCount,
    int VlsPodCount,
    int TextureFilesGenerated);

/// <summary>
/// Builds the high-resolution, zero-stud, animation-ready modernized dorsal/ventral aft citadel heavy armor deck
/// (`Kirov_top-bottomdeck_Modernized.tdcad`) for the Kirov Class Destroyer (`Kirov_top-bottomdeck.ldr`).
///
/// Instantiated 2x in `Kirov_rear.tdcad`:
///   - Dorsal Deck:  `POS -2  4.8 -21.5`
///   - Ventral Deck: `POS -2 -8.4 -21.5 ROT 0 0 -180`
///
/// Preserves the exact local coordinate envelope (`X = [-6.0, +6.0]`, `Z = [-14.0, +14.0]`, base `Y = -0.80`)
/// so both dorsal and ventral instances upgrade seamlessly in symmetric alignment with the 37-deg side wing decks.
///
/// Key upgraded &amp; rigged sub-systems (per deck; doubled across dorsal + ventral!):
///   - Monolithic UV-mapped sloped bronze citadel carapace (`kirov_citadel_armor.png`) &amp; royal-cobalt 45-deg skirts
///   - 1x Super-Heavy 2-axis Capital-Ship Twin-Railgun Main-Battery Turret (`#kirov_citadel_turret_head` + `#kirov_citadel_turret_barrels`)
///   - 2x Articulated 2-axis Forward Flanking CIWS Point-Defense Turrets (`#kirov_citadel_ciws_head` + `#kirov_citadel_ciws_barrels`)
///   - 4x Corner Royal-Cobalt 8-Cell Heavy Cruise-Missile VLS Silo Drums with hinged blast lids (`#kirov_citadel_vls_lid`)
///   - Recessed copper-amber thermal louver decks, fore fire-control cupolas, aft exhaust manifolds &amp; axial RCS ports
/// </summary>
public static class KirovTopBottomDeckBuilder
{
    public const string DeckSubmodelFileName = "Kirov_top-bottomdeck_Modernized.tdcad";

    public static KirovTopBottomDeckBuildReport BuildStandaloneDeck(string modelDirectory)
    {
        Directory.CreateDirectory(modelDirectory);
        string texDir = Path.Combine(modelDirectory, "textures");
        IndustrialTextureGenerator.GenerateKirovTextures(texDir);

        string outPath = Path.Combine(modelDirectory, DeckSubmodelFileName);
        var (source, count) = GenerateDeckTdcadSource();
        File.WriteAllText(outPath, source, Encoding.UTF8);

        return new KirovTopBottomDeckBuildReport(
            DeckSubmodelPath: outPath,
            TexturesDirectory: texDir,
            TotalElements: count,
            ArticulatedTurretCount: 3, // 1 super-heavy main twin turret + 2 forward flanking CIWS turrets
            VlsPodCount: 4,            // 4 corner 8-cell cobalt VLS drums
            TextureFilesGenerated: 8);
    }

    public static List<MaterialDef> BuildKirovCitadelMaterials()
    {
        var mats = KirovSpineBuilder.BuildKirovSpineMaterials();
        mats.Add(new MaterialDef
        {
            Name = "kr_citadel_armor",
            Color = new Color4(0.96f, 0.94f, 0.92f, 1f),
            Roughness = 0.42f,
            Metallic = 0.65f,
            TexturePath = "textures/kirov_citadel_armor.png",
            Tile = new Vec2(1, 1)
        });
        mats.Add(new MaterialDef
        {
            Name = "kr_turret_plating",
            Color = new Color4(0.95f, 0.94f, 0.93f, 1f),
            Roughness = 0.38f,
            Metallic = 0.74f,
            TexturePath = "textures/kirov_turret_plating.png",
            Tile = new Vec2(1, 1)
        });
        return mats;
    }

    public static (string Source, int ElementCount) GenerateDeckTdcadSource()
    {
        var sb = new StringBuilder();
        int totalCount = 0;

        void Emit(TdcadElement el, string indent = "")
        {
            sb.AppendLine(TdcadSerializer.SerializeElement(el, indent: indent));
            totalCount++;
        }

        const string L = "kirov_top_bottomdeck";
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# KIROV CLASS DESTROYER — MODERNIZED DORSAL / VENTRAL AFT CITADEL ARMOR DECK");
        sb.AppendLine("# High-Resolution Animation-Ready Replacement for Kirov_top-bottomdeck.ldr");
        sb.AppendLine("# Instantiated 2x in Kirov_rear.tdcad (Dorsal Upright + Ventral Flipped -180Z)");
        sb.AppendLine("#");
        sb.AppendLine("# ANIMATION & TURRET RIGGING GUIDE:");
        sb.AppendLine("#   1. Super-Heavy Main-Battery Twin-Railgun Turret (360-deg 2-axis gimbal):");
        sb.AppendLine("#      - Yaw:   ROT 0 <yawDeg> 0 on BOTH #kirov_citadel_turret_head & #kirov_citadel_turret_barrels");
        sb.AppendLine("#      - Pitch: ROT <pitchDeg> <yawDeg> 0 on #kirov_citadel_turret_barrels (negative = aim UP)");
        sb.AppendLine("#      - VFX:   PT kirov_citadel_muzzle_left & PT kirov_citadel_muzzle_right");
        sb.AppendLine("#   2. Forward Flanking CIWS Point-Defense Turrets (2x 2-axis gimbal):");
        sb.AppendLine("#      - Yaw:   ROT 0 <yawDeg> 0 on BOTH #kirov_citadel_ciws_head & #kirov_citadel_ciws_barrels");
        sb.AppendLine("#      - Pitch: ROT <pitchDeg> <yawDeg> 0 on #kirov_citadel_ciws_barrels");
        sb.AppendLine("#      - VFX:   PT kirov_citadel_ciws_muzzle_left & PT kirov_citadel_ciws_muzzle_right");
        sb.AppendLine("#   3. 4x Corner Cobalt 8-Cell Heavy VLS Silo Drums (hinged blast lids):");
        sb.AppendLine("#      - Lid open: ROT <openDeg> <yawDeg> 0 on #kirov_citadel_vls_lid (0 = closed, -55 = open)");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        foreach (var mat in BuildKirovCitadelMaterials())
            Emit(mat);
        sb.AppendLine();

        Emit(new LayerDef { Name = L, Hidden = false, Cutaway = false, Alpha = 0.24f });
        sb.AppendLine();

        // =========================================================================
        // ARTICULATED REUSABLE SUB-MODELS (MAIN TURRET, CIWS TURRETS, VLS SILO DRUMS)
        // =========================================================================
        sb.AppendLine("# --- Super-Heavy Main-Battery Twin-Railgun Turret Head (Origin = Yaw Axle) ---");
        Emit(new SubmodelBegin { Name = "kirov_citadel_turret_head" });
        foreach (var el in BuildMainTurretHead(L)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Super-Heavy Main-Battery Twin-Railgun Barrels (Origin = Trunnion Axle) ---");
        Emit(new SubmodelBegin { Name = "kirov_citadel_turret_barrels" });
        foreach (var el in BuildMainTurretBarrels(L)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Flanking CIWS Point-Defense Turret Head (Origin = Yaw Axle) ---");
        Emit(new SubmodelBegin { Name = "kirov_citadel_ciws_head" });
        foreach (var el in BuildCiwsTurretHead(L)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Flanking CIWS Point-Defense Twin Barrels (Origin = Trunnion Axle) ---");
        Emit(new SubmodelBegin { Name = "kirov_citadel_ciws_barrels" });
        foreach (var el in BuildCiwsTurretBarrels(L)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Corner Royal-Cobalt 8-Cell Heavy Cruise-Missile VLS Silo Drum ---");
        Emit(new SubmodelBegin { Name = "kirov_citadel_vls_housing" });
        foreach (var el in BuildCornerVlsHousing(L)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        sb.AppendLine("# --- Hinged Royal-Cobalt VLS Blast Lid (Origin = Hinge Pin | Rx 0=Closed, -55=Open) ---");
        Emit(new SubmodelBegin { Name = "kirov_citadel_vls_lid" });
        foreach (var el in BuildCornerVlsLid(L)) Emit(el, "  ");
        Emit(new SubmodelEnd());
        sb.AppendLine();

        // =========================================================================
        // MAIN CITADEL DECK PLINTH, MONOLITHIC SLOPED REDOUBT & DECK SUB-SYSTEMS
        // =========================================================================
        sb.AppendLine("# --- Base Armored Citadel Deck Plinth & Monolithic Sloped Glacis Redoubt ---");
        foreach (var el in BuildCitadelRedoubtShell(L)) Emit(el);
        sb.AppendLine();

        sb.AppendLine("# --- Thermal Louver Decks, Fire-Control Cupolas, Aft Exhausts & Axial RCS Ports ---");
        foreach (var el in BuildDeckSubsystemsAndGreebles(L)) Emit(el);
        sb.AppendLine();

        // =========================================================================
        // ARTICULATED WEAPON & VLS INSTANCES
        // =========================================================================
        sb.AppendLine("# --- Super-Heavy 2-Axis Main-Battery Twin-Railgun Turret (Center Redoubt, Z = -0.95) ---");
        var mainPos = new Vec3(0.0, 3.28, -0.95);
        Emit(new RefElement { Target = "#kirov_citadel_turret_head",    Layer = L, Position = mainPos, RotationDeg = new Vec3(0, 10, 0) });
        Emit(new RefElement { Target = "#kirov_citadel_turret_barrels", Layer = L, Position = mainPos, RotationDeg = new Vec3(-7, 10, 0) });
        sb.AppendLine();

        sb.AppendLine("# --- 2x Forward Flanking Articulated 2-Axis CIWS Point-Defense Turrets ---");
        var ciwsPort = new Vec3( 4.65, 0.72, 7.85);
        var ciwsStbd = new Vec3(-4.65, 0.72, 7.85);
        Emit(new RefElement { Target = "#kirov_citadel_ciws_head",    Layer = L, Position = ciwsPort, RotationDeg = new Vec3(0,  28, 0) });
        Emit(new RefElement { Target = "#kirov_citadel_ciws_barrels", Layer = L, Position = ciwsPort, RotationDeg = new Vec3(-12, 28, 0) });
        Emit(new RefElement { Target = "#kirov_citadel_ciws_head",    Layer = L, Position = ciwsStbd, RotationDeg = new Vec3(0, -28, 0) });
        Emit(new RefElement { Target = "#kirov_citadel_ciws_barrels", Layer = L, Position = ciwsStbd, RotationDeg = new Vec3(-12, -28, 0) });
        sb.AppendLine();

        sb.AppendLine("# --- 4x Corner Royal-Cobalt 8-Cell Heavy Cruise-Missile VLS Silo Drums ---");
        // Forward 2 drums (Z = +11.85): hinged on aft edge (Z = +10.22), cracked open -50 deg revealing armed missiles!
        foreach (double sx in new[] { -4.05, 4.05 })
        {
            Emit(new RefElement { Target = "#kirov_citadel_vls_housing", Layer = L, Position = new Vec3(sx, 0.30, 11.85) });
            Emit(new RefElement { Target = "#kirov_citadel_vls_lid",     Layer = L, Position = new Vec3(sx, 1.18, 10.22), RotationDeg = new Vec3(-50, 0, 0) });
        }
        // Aft 2 drums (Z = -11.85): hinged on forward edge (Z = -10.22), closed flush (0 deg) sealing the blast hatch!
        foreach (double sx in new[] { -4.05, 4.05 })
        {
            Emit(new RefElement { Target = "#kirov_citadel_vls_housing", Layer = L, Position = new Vec3(sx, 0.30, -11.85) });
            Emit(new RefElement { Target = "#kirov_citadel_vls_lid",     Layer = L, Position = new Vec3(sx, 1.18, -10.22), RotationDeg = new Vec3(0, 180, 0) });
        }

        return (sb.ToString(), totalCount);
    }

    // =========================================================================
    // 1. BASE ARMOR PLINTH & MONOLITHIC UV-MAPPED SLOPED CITADEL REDOUBT
    // =========================================================================

    private static List<GeometryElement> BuildCitadelRedoubtShell(string layer)
    {
        var g = new List<GeometryElement>();

        // 1A. Heavy Armored Base Citadel Deck Plinth (X = [-6.0, +6.0], Z = [-14.0, +14.0], Y = [-0.80, +0.30])
        g.Add(new BoxElement { Material = "kr_armor_bronze", Layer = layer, Position = new Vec3(0, -0.25, 0), Size = new Vec3(11.85, 1.10, 27.85) });
        // Recessed central structural deck armor strip & beveled perimeter rub-strake gunwales
        g.Add(new BoxElement { Material = "kr_deck_metal", Layer = layer, Position = new Vec3(0, 0.31, 0), Size = new Vec3(11.35, 0.08, 27.30) });
        foreach (double s in new[] { -1.0, 1.0 })
        {
            g.Add(new BoxElement { Material = "kr_gunmetal", Layer = layer, Position = new Vec3(s * 5.88, -0.20, 0), Size = new Vec3(0.28, 1.16, 27.95) });
            g.Add(new BoxElement { Material = "kr_dark_steel", Layer = layer, Position = new Vec3(s * 5.95, 0.15, 0), Size = new Vec3(0.14, 0.36, 13.8) });
        }
        foreach (double sz in new[] { -1.0, 1.0 })
        {
            g.Add(new BoxElement { Material = "kr_gunmetal", Layer = layer, Position = new Vec3(0, -0.20, sz * 13.88), Size = new Vec3(11.95, 1.16, 0.28) });
        }

        // 1B. Central Monolithic Elevated Armored Citadel Core (Z = -6.2 -> +6.2, Y = +0.30 -> +3.02)
        g.Add(new BoxElement { Material = "kr_citadel_armor", Layer = layer, Position = new Vec3(0, 1.66, 0), Size = new Vec3(6.20, 2.72, 12.20) });

        // 1C. Sweeping Port & Starboard Royal-Cobalt 45-deg Sloped Casemate Armor Skirts (upgrades 2875.DAT!)
        // Custom UV-mapped slanted armor faces from X = ±3.05 (Y = 3.02) down to X = ±5.58 (Y = 0.30), Z = [-6.35, +6.35]
        const double zSkirt = 6.35;
        const double yTop = 3.02;
        const double yBot = 0.30;
        const double xTop = 3.05;
        const double xBot = 5.58;

        // Port (+X) Cobalt Sloped Skirt
        AddUvQuad(g, "kr_cobalt_trim", layer,
            new Vec3(xBot, yBot, -zSkirt), new Vec3(xBot, yBot,  zSkirt),
            new Vec3(xTop, yTop,  zSkirt), new Vec3(xTop, yTop, -zSkirt),
            new(0, 0), new(2, 0), new(2, 1), new(0, 1));
        // End triangular/trapezoidal bronze bulkhead cheeks closing the skirt fore & aft
        AddUvQuad(g, "kr_citadel_armor", layer,
            new Vec3(xTop, yBot,  zSkirt), new Vec3(xBot, yBot,  zSkirt),
            new Vec3(xTop, yTop,  zSkirt), new Vec3(xTop, yTop,  zSkirt),
            new(0, 0), new(0.5, 0), new(0, 0.5), new(0, 0.5));
        AddUvQuad(g, "kr_citadel_armor", layer,
            new Vec3(xBot, yBot, -zSkirt), new Vec3(xTop, yBot, -zSkirt),
            new Vec3(xTop, yTop, -zSkirt), new Vec3(xTop, yTop, -zSkirt),
            new(0, 0), new(0.5, 0), new(0, 0.5), new(0, 0.5));

        // Starboard (-X) Cobalt Sloped Skirt
        AddUvQuad(g, "kr_cobalt_trim", layer,
            new Vec3(-xBot, yBot,  zSkirt), new Vec3(-xBot, yBot, -zSkirt),
            new Vec3(-xTop, yTop, -zSkirt), new Vec3(-xTop, yTop,  zSkirt),
            new(0, 0), new(2, 0), new(2, 1), new(0, 1));
        AddUvQuad(g, "kr_citadel_armor", layer,
            new Vec3(-xBot, yBot,  zSkirt), new Vec3(-xTop, yBot,  zSkirt),
            new Vec3(-xTop, yTop,  zSkirt), new Vec3(-xTop, yTop,  zSkirt),
            new(0, 0), new(0.5, 0), new(0, 0.5), new(0, 0.5));
        AddUvQuad(g, "kr_citadel_armor", layer,
            new Vec3(-xTop, yBot, -zSkirt), new Vec3(-xBot, yBot, -zSkirt),
            new Vec3(-xTop, yTop, -zSkirt), new Vec3(-xTop, yTop, -zSkirt),
            new(0, 0), new(0.5, 0), new(0, 0.5), new(0, 0.5));

        // Heavy armored bronze buttress ribs + glowing cyan flank slit lights reinforcing both cobalt skirts!
        foreach (double s in new[] { -1.0, 1.0 })
        {
            foreach (double zRib in new[] { -5.1, 0.0, 5.1 })
            {
                g.Add(new BoxElement
                {
                    Material = "kr_gunmetal", Layer = layer,
                    Position = new Vec3(s * 4.35, 1.66, zRib),
                    Size = new Vec3(0.45, 3.85, 0.46),
                    RotationDeg = new Vec3(0, 0, s > 0 ? 43.0 : -43.0)
                });
            }
            // Lower armored cobalt-to-deck fairing lip + glowing cyan side navigation bars
            g.Add(new BoxElement { Material = "kr_dark_steel", Layer = layer, Position = new Vec3(s * 5.62, 0.44, 0), Size = new Vec3(0.32, 0.28, 12.75) });
            g.Add(new BoxElement { Material = "kr_glow_cyan",  Layer = layer, Position = new Vec3(s * 5.79, 0.44, 2.55), Size = new Vec3(0.06, 0.14, 2.65) });
            g.Add(new BoxElement { Material = "kr_glow_cyan",  Layer = layer, Position = new Vec3(s * 5.79, 0.44, -2.55), Size = new Vec3(0.06, 0.14, 2.65) });
        }

        // 1D. Sweeping Forward & Aft Faceted Pyramidal Armored Glacis Ramps (upgrades 6069.DAT triple wedges!)
        // Taper smoothly from the redoubt crown (Z = ±6.1, |X| = 3.05, Y = 3.02) down to a fortified prow (Z = ±12.55, |X| = 1.65, Y = 0.30)!
        void AddGlacisRamp(double zSign)
        {
            double zIn  = zSign * 6.32;
            double zMid = zSign * 8.15;
            double zTip = zSign * 12.55;

            double xTopIn = 3.05;
            double xTopMid = 2.05;
            double xBotTip = 1.55;
            double xBotSide = 4.10;
            double yCrown = 3.02;
            double yKnuckle = 2.58;
            double yDeck = 0.30;

            // Upper crown deck bevel (Z_in -> Z_mid)
            if (zSign > 0)
            {
                AddUvQuad(g, "kr_citadel_armor", layer,
                    new Vec3(-xTopIn,  yCrown,   zIn),  new Vec3( xTopIn,  yCrown,   zIn),
                    new Vec3( xTopMid, yKnuckle, zMid), new Vec3(-xTopMid, yKnuckle, zMid),
                    new(0, 0), new(1, 0), new(0.8, 0.35), new(0.2, 0.35));
                // Main forward center armored glacis plate (Z_mid -> Z_tip)
                AddUvQuad(g, "kr_citadel_armor", layer,
                    new Vec3(-xTopMid, yKnuckle, zMid), new Vec3( xTopMid, yKnuckle, zMid),
                    new Vec3( xBotTip, yDeck,    zTip), new Vec3(-xBotTip, yDeck,    zTip),
                    new(0.15, 0.35), new(0.85, 0.35), new(0.75, 1.0), new(0.25, 1.0));
                // Port (+X) cheek facet (two crisp planar outward-facing triangles)
                AddUvQuad(g, "kr_citadel_armor", layer,
                    new Vec3( xTopIn,   yCrown,   zIn),  new Vec3( xBotSide, yDeck,    zIn),
                    new Vec3( xTopMid,  yKnuckle, zMid), new Vec3( xTopMid,  yKnuckle, zMid),
                    new(0, 0), new(0.5, 0), new(0.3, 0.65), new(0.3, 0.65));
                AddUvQuad(g, "kr_citadel_armor", layer,
                    new Vec3( xTopMid,  yKnuckle, zMid), new Vec3( xBotSide, yDeck,    zIn),
                    new Vec3( xBotTip,  yDeck,    zTip), new Vec3( xBotTip,  yDeck,    zTip),
                    new(0.3, 0.65), new(0.5, 0), new(1, 1), new(1, 1));
                // Starboard (-X) cheek facet (two crisp planar outward-facing triangles)
                AddUvQuad(g, "kr_citadel_armor", layer,
                    new Vec3(-xBotSide, yDeck,    zIn),  new Vec3(-xTopIn,   yCrown,   zIn),
                    new Vec3(-xTopMid,  yKnuckle, zMid), new Vec3(-xTopMid,  yKnuckle, zMid),
                    new(0.5, 0), new(0, 0), new(0.3, 0.65), new(0.3, 0.65));
                AddUvQuad(g, "kr_citadel_armor", layer,
                    new Vec3(-xBotSide, yDeck,    zIn),  new Vec3(-xTopMid,  yKnuckle, zMid),
                    new Vec3(-xBotTip,  yDeck,    zTip), new Vec3(-xBotTip,  yDeck,    zTip),
                    new(0.5, 0), new(0.3, 0.65), new(1, 1), new(1, 1));
            }
            else
            {
                AddUvQuad(g, "kr_citadel_armor", layer,
                    new Vec3( xTopIn,  yCrown,   zIn),  new Vec3(-xTopIn,  yCrown,   zIn),
                    new Vec3(-xTopMid, yKnuckle, zMid), new Vec3( xTopMid, yKnuckle, zMid),
                    new(0, 0), new(1, 0), new(0.8, 0.35), new(0.2, 0.35));
                AddUvQuad(g, "kr_citadel_armor", layer,
                    new Vec3( xTopMid, yKnuckle, zMid), new Vec3(-xTopMid, yKnuckle, zMid),
                    new Vec3(-xBotTip, yDeck,    zTip), new Vec3( xBotTip, yDeck,    zTip),
                    new(0.15, 0.35), new(0.85, 0.35), new(0.75, 1.0), new(0.25, 1.0));
                AddUvQuad(g, "kr_citadel_armor", layer,
                    new Vec3( xBotSide, yDeck,    zIn),  new Vec3( xTopIn,   yCrown,   zIn),
                    new Vec3( xTopMid,  yKnuckle, zMid), new Vec3( xTopMid,  yKnuckle, zMid),
                    new(0.5, 0), new(0, 0), new(0.3, 0.65), new(0.3, 0.65));
                AddUvQuad(g, "kr_citadel_armor", layer,
                    new Vec3( xBotSide, yDeck,    zIn),  new Vec3( xTopMid,  yKnuckle, zMid),
                    new Vec3( xBotTip,  yDeck,    zTip), new Vec3( xBotTip,  yDeck,    zTip),
                    new(0.5, 0), new(0.3, 0.65), new(1, 1), new(1, 1));
                AddUvQuad(g, "kr_citadel_armor", layer,
                    new Vec3(-xTopIn,   yCrown,   zIn),  new Vec3(-xBotSide, yDeck,    zIn),
                    new Vec3(-xTopMid,  yKnuckle, zMid), new Vec3(-xTopMid,  yKnuckle, zMid),
                    new(0, 0), new(0.5, 0), new(0.3, 0.65), new(0.3, 0.65));
                AddUvQuad(g, "kr_citadel_armor", layer,
                    new Vec3(-xTopMid,  yKnuckle, zMid), new Vec3(-xBotSide, yDeck,    zIn),
                    new Vec3(-xBotTip,  yDeck,    zTip), new Vec3(-xBotTip,  yDeck,    zTip),
                    new(0.3, 0.65), new(0.5, 0), new(1, 1), new(1, 1));
            }

            // Solid armored backing keel core tucked strictly inside each glacis ramp so it is 100% opaque & flush
            g.Add(new BoxElement { Material = "kr_dark_steel", Layer = layer, Position = new Vec3(0, 0.92, zSign * 7.65), Size = new Vec3(3.0, 1.24, 3.1) });

            // Twin longitudinal heavy gunmetal glacis armor spine ribs + amber optical sensor bar on the glacis prow!
            foreach (double sx in new[] { -0.95, 0.95 })
            {
                g.Add(new BoxElement
                {
                    Material = "kr_gunmetal", Layer = layer,
                    Position = new Vec3(sx, 1.48, zSign * 10.25),
                    Size = new Vec3(0.24, 0.24, 4.85),
                    RotationDeg = new Vec3(zSign > 0 ? 27.5 : -27.5, 0, 0)
                });
            }
            g.Add(new BoxElement
            {
                Material = "kr_dark_steel", Layer = layer,
                Position = new Vec3(0, 2.66, zSign * 7.85),
                Size = new Vec3(2.55, 0.34, 0.65)
            });
            g.Add(new BoxElement
            {
                Material = "kr_glow_amber", Layer = layer,
                Position = new Vec3(0, 2.68, zSign * 8.19),
                Size = new Vec3(1.85, 0.14, 0.08)
            });
        }

        AddGlacisRamp(+1.0); // Forward citadel glacis ramp
        AddGlacisRamp(-1.0); // Aft citadel glacis ramp

        return g;
    }

    // =========================================================================
    // 2. DORSAL THERMAL LOUVERS, BARBETTE, FIRE-CONTROL CUPOLAS & DECK GREEBLING
    // =========================================================================

    private static List<GeometryElement> BuildDeckSubsystemsAndGreebles(string layer)
    {
        var g = new List<GeometryElement>();

        // 2A. Recessed Thermal Radiator Louver Decks fore & aft of the main turret (upgrades 2412B.DAT dorsal grilles!)
        g.Add(new BoxElement { Material = "kr_radiator_fins", Layer = layer, Position = new Vec3(0, 3.06,  3.85), Size = new Vec3(3.85, 0.16, 3.95) });
        g.Add(new BoxElement { Material = "kr_radiator_fins", Layer = layer, Position = new Vec3(0, 3.06, -4.75), Size = new Vec3(3.85, 0.16, 2.25) });

        // Flanking raised armored parapet rails along X = ±2.55 (upgrades 69.DAT parapet blocks!)
        foreach (double s in new[] { -1.0, 1.0 })
        {
            g.Add(new BoxElement { Material = "kr_armor_bronze", Layer = layer, Position = new Vec3(s * 2.55, 3.18, 0.0), Size = new Vec3(0.95, 0.34, 11.40) });
            g.Add(new BoxElement { Material = "kr_tan_alloy",    Layer = layer, Position = new Vec3(s * 2.55, 3.38, -2.5), Size = new Vec3(0.52, 0.12, 4.65) });
            g.Add(new BoxElement { Material = "kr_tan_alloy",    Layer = layer, Position = new Vec3(s * 2.55, 3.38,  2.5), Size = new Vec3(0.52, 0.12, 3.45) });

            // Twin cobalt-blue armored blast shields flanking the main turret barbette (upgrades cobalt 50746.dat!)
            g.Add(new WedgeElement
            {
                Material = "kr_cobalt_trim", Layer = layer,
                Position = new Vec3(s * 2.85, 3.68, -0.95),
                Size = new Vec3(2.45, 0.85, 0.78),
                RotationDeg = new Vec3(0, s > 0 ? 90 : -90, 0)
            });

            // 2x Forward Circular Fire-Control Laser-Designator Cupolas (upgrades black 4073.DAT at (±3.0, 3.2, +5.0)!)
            g.Add(new CylElement { Material = "kr_gunmetal",   Layer = layer, Position = new Vec3(s * 2.55, 3.48, 4.85), Radius = 0.68, Length = 0.38, Segments = 18 });
            g.Add(new CylElement { Material = "kr_dark_steel", Layer = layer, Position = new Vec3(s * 2.55, 3.74, 4.85), Radius = 0.48, Length = 0.22, Segments = 16 });
            g.Add(new CylElement { Material = "kr_glow_cyan",  Layer = layer, Position = new Vec3(s * 2.55, 3.88, 4.85), Radius = 0.24, Length = 0.10, Segments = 14 });
        }

        // 2B. Heavy Armored Circular Main-Battery Turret Barbette Collar (Center at Z = -0.95)
        g.Add(new CylElement   { Material = "kr_gunmetal",     Layer = layer, Position = new Vec3(0, 3.10, -0.95), Radius = 2.38, Length = 0.34, Segments = 28 });
        g.Add(new CylElement   { Material = "kr_cobalt_trim",  Layer = layer, Position = new Vec3(0, 3.22, -0.95), Radius = 2.18, Length = 0.20, Segments = 28 });
        g.Add(new CylElement   { Material = "kr_chrome",       Layer = layer, Position = new Vec3(0, 3.30, -0.95), Radius = 1.92, Length = 0.10, Segments = 28 });
        // Fore & aft armored barbette glacis blast-deflector wedges (upgrades 4x black 50746.dat!)
        g.Add(new WedgeElement { Material = "kr_dark_steel", Layer = layer, Position = new Vec3(0, 3.32,  1.65), Size = new Vec3(2.95, 0.52, 0.92), RotationDeg = new Vec3(0, 0, 0) });
        g.Add(new WedgeElement { Material = "kr_dark_steel", Layer = layer, Position = new Vec3(0, 3.32, -3.55), Size = new Vec3(2.95, 0.52, 0.92), RotationDeg = new Vec3(0, 180, 0) });

        // 2C. Forward Flanking CIWS Sponson Pedestals (Z = +7.85) & Aft Flanking Reactor Exhaust Louver Bays (Z = -7.85)
        foreach (double s in new[] { -1.0, 1.0 })
        {
            // Forward flanking CIWS armored barbette deck pad
            g.Add(new BoxElement { Material = "kr_gunmetal",    Layer = layer, Position = new Vec3(s * 4.65, 0.44, 7.85), Size = new Vec3(2.15, 0.30, 2.75) });
            g.Add(new CylElement { Material = "kr_cobalt_trim", Layer = layer, Position = new Vec3(s * 4.65, 0.64, 7.85), Radius = 0.88, Length = 0.20, Segments = 18 });
            g.Add(new GreebleElement
            {
                Material = "kr_dark_steel", Layer = layer,
                Position = new Vec3(s * 4.65, 0.36, 9.55), Size = new Vec3(1.85, 0.14, 0.72),
                Style = GreebleStyle.Ribs, Density = 4, Seed = s > 0 ? 411 : 419
            });

            // Aft flanking reactor exhaust heat-dump manifold bay (upgrades aft 2412B + 3794 bays!)
            g.Add(new BoxElement { Material = "kr_dark_steel",    Layer = layer, Position = new Vec3(s * 4.60, 0.48, -7.85), Size = new Vec3(2.25, 0.38, 2.85) });
            g.Add(new BoxElement { Material = "kr_radiator_fins", Layer = layer, Position = new Vec3(s * 4.60, 0.70, -7.85), Size = new Vec3(1.85, 0.14, 2.35) });
            g.Add(new CylElement { Material = "kr_copper",        Layer = layer, Position = new Vec3(s * 3.65, 0.62, -7.85), Radius = 0.18, Length = 2.45, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new BoxElement { Material = "kr_glow_amber",    Layer = layer, Position = new Vec3(s * 5.74, 0.50, -7.85), Size = new Vec3(0.06, 0.12, 1.85) });
        }

        // 2D. 4x Extreme Fore & Aft Axial Attitude-Control RCS Thruster / Umbilical Ports (upgrades 4073.DAT at (±1.0, 0.8, ±13.0)!)
        foreach (double sz in new[] { -1.0, 1.0 })
        {
            g.Add(new BoxElement { Material = "kr_gunmetal", Layer = layer, Position = new Vec3(0, 0.42, sz * 13.10), Size = new Vec3(3.35, 0.28, 1.25) });
            foreach (double sx in new[] { -0.95, 0.95 })
            {
                g.Add(new CylElement { Material = "kr_tan_alloy",  Layer = layer, Position = new Vec3(sx, 0.62, sz * 13.10), Radius = 0.56, Length = 0.24, Segments = 16 });
                g.Add(new CylElement { Material = "kr_dark_steel", Layer = layer, Position = new Vec3(sx, 0.74, sz * 13.10), Radius = 0.36, Length = 0.10, Segments = 14 });
                g.Add(new CylElement { Material = "kr_glow_cyan",  Layer = layer, Position = new Vec3(sx, 0.78, sz * 13.10), Radius = 0.16, Length = 0.06, Segments = 12 });
            }
        }

        return g;
    }

    // =========================================================================
    // 3. ARTICULATED TURRET & CORNER VLS SUB-MODELS
    // =========================================================================

    private static List<GeometryElement> BuildMainTurretHead(string layer) =>
    [
        // Super-Heavy Capital-Ship Twin-Railgun Armored Gunhouse (Origin = Yaw Axle)
        new CylElement   { Material = "kr_dark_steel",     Layer = layer, Position = new Vec3(0, 0.18, 0),     Radius = 1.88, Length = 0.34, Segments = 24 },
        new BoxElement   { Material = "kr_turret_plating", Layer = layer, Position = new Vec3(0, 0.96, -0.35), Size = new Vec3(3.45, 1.32, 3.55) },
        // Heavy sloped armored front glacis mantlet cheeks
        new WedgeElement { Material = "kr_turret_plating", Layer = layer, Position = new Vec3(0, 0.94,  1.88), Size = new Vec3(3.05, 1.24, 0.96), RotationDeg = new Vec3(0, 0, 0) },
        // Bold royal-cobalt flank armor cheek wings
        new BoxElement   { Material = "kr_cobalt_trim",    Layer = layer, Position = new Vec3(-1.86, 0.92, -0.25), Size = new Vec3(0.32, 1.08, 2.85) },
        new BoxElement   { Material = "kr_cobalt_trim",    Layer = layer, Position = new Vec3( 1.86, 0.92, -0.25), Size = new Vec3(0.32, 1.08, 2.85) },
        // Armored weathered-bronze gunhouse roof cap & stereoscopic fire-control rangefinder cupola
        new BoxElement   { Material = "kr_armor_bronze",   Layer = layer, Position = new Vec3(0, 1.72, -0.45), Size = new Vec3(2.85, 0.28, 2.95) },
        new BoxElement   { Material = "kr_tan_alloy",      Layer = layer, Position = new Vec3(0, 1.98, -0.78), Size = new Vec3(1.85, 0.32, 1.35) },
        // Twin side-mounted armored rangefinder optical ears + glowing cyan targeting visor
        new CylElement   { Material = "kr_gunmetal",       Layer = layer, Position = new Vec3(0, 1.96, -0.78), Radius = 0.24, Length = 2.85, Segments = 14, RotationDeg = new Vec3(0, 0, 90) },
        new BoxElement   { Material = "kr_glow_cyan",      Layer = layer, Position = new Vec3(0, 1.98, -0.09), Size = new Vec3(1.38, 0.14, 0.08) },
        // Heavy aft ammunition-bustle counterweight & thermal exhaust louver
        new BoxElement   { Material = "kr_gunmetal",       Layer = layer, Position = new Vec3(0, 0.98, -2.52), Size = new Vec3(2.85, 1.02, 0.88) },
        new BoxElement   { Material = "kr_radiator_fins",  Layer = layer, Position = new Vec3(0, 1.52, -2.52), Size = new Vec3(2.25, 0.12, 0.64) },
        new BoxElement   { Material = "kr_glow_amber",     Layer = layer, Position = new Vec3(0, 1.12, -2.98), Size = new Vec3(1.45, 0.16, 0.08) }
    ];

    private static List<GeometryElement> BuildMainTurretBarrels(string layer)
    {
        var g = new List<GeometryElement>
        {
            // Heavy armored transverse trunnion axle
            new CylElement { Material = "kr_chrome", Layer = layer, Position = new Vec3(0, 0.96, 1.25), Radius = 0.44, Length = 2.85, Segments = 16, RotationDeg = new Vec3(0, 0, 90) }
        };

        // Twin Colossal Capital-Ship Plasma-Rail Siege Cannons (X = ±0.98, extending to Z = +6.05!)
        foreach (var (sx, tag) in new[] { (-0.98, "left"), (0.98, "right") })
        {
            // Armored recoil recuperator & breech shroud
            g.Add(new BoxElement { Material = "kr_gunmetal",     Layer = layer, Position = new Vec3(sx, 0.96, 2.05), Size = new Vec3(0.68, 0.72, 2.05) });
            g.Add(new BoxElement { Material = "kr_armor_bronze", Layer = layer, Position = new Vec3(sx, 1.34, 1.95), Size = new Vec3(0.56, 0.16, 1.65) });
            // Main heavy rifled dark-steel barrel tube
            g.Add(new CylElement { Material = "kr_dark_steel",   Layer = layer, Position = new Vec3(sx, 0.96, 4.15), Radius = 0.24, Length = 3.55, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
            // Electromagnetic accelerator coil rings (cobalt + copper + chrome)
            g.Add(new CylElement { Material = "kr_cobalt_trim",  Layer = layer, Position = new Vec3(sx, 0.96, 3.25), Radius = 0.31, Length = 0.62, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "kr_copper",       Layer = layer, Position = new Vec3(sx, 0.96, 4.25), Radius = 0.28, Length = 0.42, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "kr_cobalt_trim",  Layer = layer, Position = new Vec3(sx, 0.96, 5.05), Radius = 0.27, Length = 0.36, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
            // Luminous cyan twin magnetic accelerator rail channels along each barrel!
            g.Add(new BoxElement { Material = "kr_glow_cyan",    Layer = layer, Position = new Vec3(sx, 1.21, 4.25), Size = new Vec3(0.11, 0.08, 2.65) });
            g.Add(new BoxElement { Material = "kr_glow_cyan",    Layer = layer, Position = new Vec3(sx, 0.71, 4.25), Size = new Vec3(0.11, 0.08, 2.65) });
            // Heavy perforated chrome flash-suppressor muzzle brake
            g.Add(new CylElement { Material = "kr_chrome",       Layer = layer, Position = new Vec3(sx, 0.96, 5.82), Radius = 0.30, Length = 0.42, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new PtElement  { Name = $"kirov_citadel_muzzle_{tag}", Layer = layer, Position = new Vec3(sx, 0.96, 6.08) });
        }
        return g;
    }

    private static List<GeometryElement> BuildCiwsTurretHead(string layer) =>
    [
        // Compact High-Rate-of-Fire Flanking CIWS Turret (Origin = Yaw Axle)
        new CylElement { Material = "kr_dark_steel",   Layer = layer, Position = new Vec3(0, 0.12, 0),     Radius = 0.72, Length = 0.24, Segments = 18 },
        new BoxElement { Material = "kr_armor_bronze", Layer = layer, Position = new Vec3(0, 0.52, -0.10), Size = new Vec3(1.12, 0.64, 1.24) },
        new BoxElement { Material = "kr_cobalt_trim",  Layer = layer, Position = new Vec3(0, 0.90, -0.15), Size = new Vec3(0.92, 0.18, 0.98) },
        new BoxElement { Material = "kr_tan_alloy",    Layer = layer, Position = new Vec3(0, 1.06, -0.22), Size = new Vec3(0.58, 0.18, 0.56) },
        new BoxElement { Material = "kr_glow_cyan",    Layer = layer, Position = new Vec3(0, 1.06,  0.08), Size = new Vec3(0.42, 0.10, 0.08) }
    ];

    private static List<GeometryElement> BuildCiwsTurretBarrels(string layer)
    {
        var g = new List<GeometryElement>
        {
            new CylElement { Material = "kr_chrome", Layer = layer, Position = new Vec3(0, 0.52, 0.44), Radius = 0.18, Length = 1.10, Segments = 12, RotationDeg = new Vec3(0, 0, 90) }
        };
        foreach (var (sx, tag) in new[] { (-0.28, "left"), (0.28, "right") })
        {
            g.Add(new BoxElement { Material = "kr_gunmetal",   Layer = layer, Position = new Vec3(sx, 0.52, 0.85), Size = new Vec3(0.22, 0.24, 0.78) });
            g.Add(new CylElement { Material = "kr_dark_steel", Layer = layer, Position = new Vec3(sx, 0.52, 1.85), Radius = 0.08, Length = 1.65, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = "kr_glow_amber", Layer = layer, Position = new Vec3(sx, 0.52, 2.62), Radius = 0.10, Length = 0.14, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new PtElement  { Name = $"kirov_citadel_ciws_muzzle_{tag}", Layer = layer, Position = new Vec3(sx, 0.52, 2.72) });
        }
        return g;
    }

    private static List<GeometryElement> BuildCornerVlsHousing(string layer)
    {
        var g = new List<GeometryElement>
        {
            // Royal-cobalt heavy cylindrical 8-cell VLS missile drum (R = 1.82m, upgrades 4150.DAT blue corner pads!)
            new CylElement { Material = "kr_cobalt_trim", Layer = layer, Position = new Vec3(0, 0.36, 0), Radius = 1.82, Length = 0.72, Segments = 24 },
            new CylElement { Material = "kr_gunmetal",    Layer = layer, Position = new Vec3(0, 0.74, 0), Radius = 1.66, Length = 0.14, Segments = 24 },
            new CylElement { Material = "kr_dark_steel",  Layer = layer, Position = new Vec3(0, 0.62, 0), Radius = 1.44, Length = 0.28, Segments = 24 },
            // Central armored rotary telemetry hub
            new CylElement { Material = "kr_tan_alloy",   Layer = layer, Position = new Vec3(0, 0.78, 0), Radius = 0.36, Length = 0.18, Segments = 14 },
            new CylElement { Material = "kr_glow_cyan",   Layer = layer, Position = new Vec3(0, 0.89, 0), Radius = 0.16, Length = 0.06, Segments = 12 }
        };

        // 8 radial heavy anti-ship cruise-missile silo cells with armed glowing orange warhead tips!
        for (int i = 0; i < 8; i++)
        {
            double ang = i * (System.Math.PI * 2.0 / 8.0) + (System.Math.PI / 8.0);
            double mx = System.Math.Cos(ang) * 0.96;
            double mz = System.Math.Sin(ang) * 0.96;
            g.Add(new CylElement { Material = "kr_gunmetal",    Layer = layer, Position = new Vec3(mx, 0.66, mz), Radius = 0.30, Length = 0.22, Segments = 12 });
            g.Add(new CylElement { Material = "kr_missile_tip", Layer = layer, Position = new Vec3(mx, 0.79, mz), Radius = 0.21, Length = 0.14, Segments = 12 });
            g.Add(new PtElement  { Name = $"kirov_citadel_vls_{i + 1}", Layer = layer, Position = new Vec3(mx, 0.96, mz) });
        }
        return g;
    }

    private static List<GeometryElement> BuildCornerVlsLid(string layer) =>
    [
        // Hinged royal-cobalt armored circular VLS blast lid (Origin = Hinge Pin at Z = 0, Lid Center = Z +1.63!)
        new CylElement { Material = "kr_chrome",      Layer = layer, Position = new Vec3(0, 0, 0),        Radius = 0.14, Length = 1.25, Segments = 12, RotationDeg = new Vec3(0, 0, 90) },
        new BoxElement { Material = "kr_gunmetal",    Layer = layer, Position = new Vec3(0, 0, 0.28),     Size = new Vec3(0.95, 0.16, 0.55) },
        new CylElement { Material = "kr_cobalt_trim", Layer = layer, Position = new Vec3(0, 0.06, 1.63),  Radius = 1.68, Length = 0.22, Segments = 24 },
        new BoxElement { Material = "kr_armor_bronze",Layer = layer, Position = new Vec3(0, 0.19, 1.63),  Size = new Vec3(2.85, 0.10, 0.36) },
        new BoxElement { Material = "kr_armor_bronze",Layer = layer, Position = new Vec3(0, 0.19, 1.63),  Size = new Vec3(0.36, 0.10, 2.85) },
        new CylElement { Material = "kr_dark_steel",  Layer = layer, Position = new Vec3(0, 0.22, 1.63),  Radius = 0.42, Length = 0.10, Segments = 14 }
    ];

    private static void AddUvQuad(
        List<GeometryElement> g, string material, string layer,
        Vec3 p1, Vec3 p2, Vec3 p3, Vec3 p4,
        Vec2 uv1, Vec2 uv2, Vec2 uv3, Vec2 uv4)
    {
        if ((p3 - p4).Length < 1e-4)
        {
            g.Add(new TriElement
            {
                Material = material, Layer = layer,
                P1 = p1, P2 = p2, P3 = p3,
                HasExplicitUv = true,
                Uv1 = uv1, Uv2 = uv2, Uv3 = uv3
            });
        }
        else
        {
            g.Add(new QuadElement
            {
                Material = material, Layer = layer,
                P1 = p1, P2 = p2, P3 = p3, P4 = p4,
                HasExplicitUv = true,
                Uv1 = uv1, Uv2 = uv2, Uv3 = uv3, Uv4 = uv4
            });
        }
    }
}
