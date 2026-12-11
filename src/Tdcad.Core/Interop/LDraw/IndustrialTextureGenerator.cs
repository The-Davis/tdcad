using System.Buffers.Binary;
using System.IO.Compression;

namespace Tdcad.Core.Interop.LDraw;

/// <summary>
/// Zero-dependency procedural PNG texture generator for mass-produced industrial sci-fi spacecraft surfaces
/// (riveted armor panels, machined turbine casings, louvered heat-exchanger vents, hazard trim, and plasma cores).
/// </summary>
public static class IndustrialTextureGenerator
{
    public static void GenerateAvengerEngineTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        GenerateTurbineCasingPng(Path.Combine(texturesDir, "engine_casing_industrial.png"), 1024, 1024);
        GenerateArmorPlatingPng(Path.Combine(texturesDir, "engine_armor_sage.png"), 1024, 1024, baseR: 138, baseG: 156, baseB: 138, accentHazard: true);
        GenerateArmorPlatingPng(Path.Combine(texturesDir, "engine_armor_olive.png"), 1024, 1024, baseR: 84, baseG: 102, baseB: 78, accentHazard: false);
        GenerateRadiatorVentPng(Path.Combine(texturesDir, "engine_radiator_vent.png"), 1024, 1024);
        GenerateHazardTrimPng(Path.Combine(texturesDir, "engine_hazard_trim.png"), 512, 512);
        GeneratePlasmaCorePng(Path.Combine(texturesDir, "engine_plasma_core.png"), 512, 512);
    }

    public static void GenerateAvengerHullBottomTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        GenerateNavalHullPlatingPng(Path.Combine(texturesDir, "hull_armor_sage_plates.png"), 1024, 1024, baseR: 142, baseG: 160, baseB: 142, stripeR: 78, stripeG: 94, stripeB: 72, addTacticalStripe: true);
        GenerateNavalHullPlatingPng(Path.Combine(texturesDir, "hull_armor_olive_heavy.png"), 1024, 1024, baseR: 84, baseG: 102, baseB: 78, stripeR: 168, stripeG: 128, stripeB: 42, addTacticalStripe: true);
        GenerateKeelStructuralPng(Path.Combine(texturesDir, "hull_keel_gunmetal.png"), 1024, 1024);
        GenerateVentralBayDoorPng(Path.Combine(texturesDir, "hull_ventral_bay_door.png"), 1024, 1024);
        GenerateSensorEmitterPng(Path.Combine(texturesDir, "hull_sensor_emitter.png"), 512, 512);
    }

    public static void GenerateAvengerHullTopTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        GenerateNavalHullPlatingPng(Path.Combine(texturesDir, "hull_top_armor_sage.png"), 1024, 1024, baseR: 146, baseG: 164, baseB: 146, stripeR: 72, stripeG: 88, stripeB: 68, addTacticalStripe: true);
        GenerateDorsalDeckOlivePng(Path.Combine(texturesDir, "hull_top_deck_olive.png"), 1024, 1024);
        GenerateCasemateViewportBeltPng(Path.Combine(texturesDir, "hull_top_casemate_lit.png"), 1024, 1024);
        GenerateVlsSiloDeckPng(Path.Combine(texturesDir, "hull_vls_silo_deck.png"), 512, 512);
    }

    public static void GenerateAvengerBridgeTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        GenerateNavalHullPlatingPng(Path.Combine(texturesDir, "bridge_citadel_armor.png"), 1024, 1024, baseR: 150, baseG: 168, baseB: 150, stripeR: 74, stripeG: 92, stripeB: 70, addTacticalStripe: true);
        GenerateBridgeViewportGlowPng(Path.Combine(texturesDir, "bridge_viewport_glow.png"), 1024, 512);
        GeneratePhasedArrayRadarPng(Path.Combine(texturesDir, "bridge_radar_array.png"), 512, 512);
        GenerateDorsalDeckOlivePng(Path.Combine(texturesDir, "bridge_deck_olive.png"), 1024, 1024);
    }

    public static void GenerateAvengerHellgunTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        GenerateNavalHullPlatingPng(Path.Combine(texturesDir, "hellgun_turret_armor.png"), 1024, 1024, baseR: 138, baseG: 158, baseB: 136, stripeR: 204, stripeG: 148, stripeB: 32, addTacticalStripe: true);
        GenerateRailgunBarrelCoilPng(Path.Combine(texturesDir, "hellgun_barrel_coil.png"), 1024, 512);
        GenerateCapacitorDrumPng(Path.Combine(texturesDir, "hellgun_capacitor_drum.png"), 512, 512);
    }

    public static void GenerateAtlasCarrierTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        GenerateAvengerEngineTextures(texturesDir);
        GenerateAvengerHullTopTextures(texturesDir);
        GenerateAvengerHullBottomTextures(texturesDir);
        GenerateAvengerBridgeTextures(texturesDir);
        GenerateAtlasFlightDeckPng(Path.Combine(texturesDir, "atlas_flight_deck.png"), 512, 512);
        GenerateAtlasHangarDoorPng(Path.Combine(texturesDir, "atlas_hangar_door.png"), 512, 512);
        GenerateAtlasSquadronRoundelPng(Path.Combine(texturesDir, "atlas_squadron_roundel.png"), 512, 512);
    }

    /// <summary>
    /// Heavy dark gunmetal machined turbine barrel casing with riveted seam rings, cooling flutes,
    /// bolted inspection hatches, stencil service bands, and subtle heat-tempering discoloration.
    /// </summary>
    private static void GenerateTurbineCasingPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double vNorm = y / (double)h;
            // Subtle thermal bluing/browning near the exhaust end (bottom/top band)
            double heat = System.Math.Pow(System.Math.Max(0, (vNorm - 0.68) / 0.32), 1.6);

            for (int x = 0; x < w; x++)
            {
                int panelX = x / 128;
                int panelY = y / 128;
                int lx = x % 128;
                int ly = y % 128;

                // Machined circumferential grain + panel tonal variation
                int hash = Hash2(panelX, panelY);
                double baseVal = 60 + (hash % 15) - 7;
                double brush = (Hash2(x / 4, y) % 9) - 4;
                double v = baseVal + brush;

                // Fine longitudinal machined cooling flutes on middle bands
                if (panelY is 2 or 3 or 5)
                {
                    int flute = x % 16;
                    if (flute < 3) v -= 18;
                    else if (flute == 3) v += 10;
                }

                // Deep recessed panel seam grooves & crisp highlight bevels
                bool seamH = ly < 3 || ly > 125;
                bool seamV = lx < 3 || lx > 125;
                bool bevel = (ly == 3 || lx == 3) && !seamH && !seamV;
                if (seamH || seamV) v -= 32;
                else if (bevel) v += 14;

                // Heavy circumferential bolted reinforcement bands at y = 256 & y = 768
                if (System.Math.Abs(y - 256) < 18 || System.Math.Abs(y - 768) < 18)
                {
                    v += 16;
                    if (System.Math.Abs(y - 256) is 17 or 16 || System.Math.Abs(y - 768) is 17 or 16)
                        v -= 35;
                    int bx = x % 32;
                    int by = (y % 256);
                    if (by > 128) by -= 256;
                    if ((bx - 16) * (bx - 16) + by * by < 24)
                        v = (bx < 16) ? v + 22 : v - 26; // 3D hex bolt head!
                }

                // Recessed inspection hatch panels with corner rivets
                bool inHatch = (panelX + panelY) % 3 == 0 && lx >= 22 && lx <= 106 && ly >= 26 && ly <= 102;
                if (inHatch)
                {
                    v -= 6;
                    if (lx is 22 or 23 or 105 or 106 || ly is 26 or 27 or 101 or 102)
                        v -= 22;
                    // 4 corner bolts
                    bool bolt = (lx is >= 29 and <= 33 || lx is >= 95 and <= 99) &&
                                (ly is >= 33 and <= 37 || ly is >= 91 and <= 95);
                    if (bolt) v += 24;
                }

                // Industrial yellow/amber stencil service stripe along one circumferential band
                bool isStencilBand = y >= 500 && y <= 516 && ((x / 18) % 3 != 0);
                double r = v - 2 + heat * 18;
                double g = v + 1 + heat * 4;
                double b = v + 6 + heat * 24;

                if (isStencilBand)
                {
                    r = 185 + brush * 2;
                    g = 138 + brush * 2;
                    b = 36;
                }

                // Soot weathering along panel seams
                if (ly is >= 4 and <= 9 || ly is >= 119 and <= 124)
                {
                    double soot = 0.88;
                    r *= soot; g *= soot; b *= soot;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Mass-produced Exodus Wars military armored hull plating with beveled panel seams,
    /// corner rivets, inspection access doors, subtle brushed metal grain, and weathering.
    /// </summary>
    private static void GenerateArmorPlatingPng(string path, int w, int h, int baseR, int baseG, int baseB, bool accentHazard)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int cx = x / 128;
                int cy = y / 128;
                int lx = x % 128;
                int ly = y % 128;

                int panelOffset = (Hash2(cx, cy) % 19) - 9;
                int brush = (Hash2(x, y / 3) % 7) - 3;
                double delta = panelOffset + brush;

                // Secondary sub-panel split on alternating rows for realistic industrial fabrication
                bool subSplit = (cy % 2 == 0) ? (lx is 63 or 64) : (ly is 63 or 64);
                bool seam = lx < 3 || ly < 3 || lx > 125 || ly > 125 || subSplit;
                bool bevel = (lx == 3 || ly == 3) && !seam;

                if (seam) delta -= 44;
                else if (bevel) delta += 16;

                // Rivet rows along top & bottom edges of every armor plate
                bool rivetY = ly is >= 9 and <= 12 || ly is >= 116 and <= 119;
                bool rivetX = (lx % 24) is >= 10 and <= 13;
                if (rivetY && rivetX && !seam) delta -= 24;

                // Subtle grime streak beneath horizontal seams
                if (ly is >= 4 and <= 14)
                {
                    int streak = Hash2(x / 6, cy) % 10;
                    if (streak < 4) delta -= (14 - ly) * 1.1;
                }

                double r = baseR + delta;
                double g = baseG + delta;
                double b = baseB + delta;

                // Subtle stenciled maintenance warning stripe near edge of plate 3
                if (accentHazard && cy == 6 && ly >= 56 && ly <= 70 && ((x + y) / 14) % 2 == 0 && (cx % 2 == 0))
                {
                    r = 195 + brush; g = 148 + brush; b = 42;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// High-density industrial heat-exchanger louver grill with riveted steel frame
    /// and deep recessed warm thermal glow between angled radiator slats.
    /// </summary>
    private static void GenerateRadiatorVentPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool border = x < 34 || x >= w - 34 || y < 34 || y >= h - 34;
                bool midBar = System.Math.Abs(x - w / 2) < 14;
                int noise = (Hash2(x / 2, y / 2) % 9) - 4;

                if (border || midBar)
                {
                    double v = 76 + noise;
                    if (x is 33 or 34 || x == w - 35 || y is 33 or 34 || y == h - 35) v -= 30;
                    // Perimeter frame bolts
                    int bx = x % 48, by = y % 48;
                    if (border && (bx - 24) * (bx - 24) + (by - 24) * (by - 24) < 36) v += 24;
                    SetPixel(rgba, w, x, y, v - 2, v, v + 4, 255);
                    continue;
                }

                // Louvered radiator slats (period 32 px)
                int sy = y % 32;
                if (sy < 6)
                {
                    // Deep shadowed vent throat with faint warm reactor heat glow!
                    double heatPulse = 0.65 + 0.35 * System.Math.Sin((x / (double)w) * System.Math.PI);
                    SetPixel(rgba, w, x, y, 58 + 52 * heatPulse, 26 + 18 * heatPulse, 18, 255);
                }
                else if (sy < 11)
                {
                    // Bright metallic top bevel of angled louver blade
                    double v = 118 + noise;
                    SetPixel(rgba, w, x, y, v, v + 2, v + 6, 255);
                }
                else
                {
                    // Sloped dark steel slat face shading smoothly downward
                    double t = (sy - 11) / 21.0;
                    double v = 86 - t * 44 + noise;
                    SetPixel(rgba, w, x, y, v - 2, v, v + 4, 255);
                }
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }


    /// <summary>
    /// Industrial weathered black-and-amber diagonal safety chevron striping.
    /// </summary>
    private static void GenerateHazardTrimPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool edgeTrim = y < 22 || y >= h - 22;
                int wear = (Hash2(x / 2, y / 2) % 21) - 10;
                bool scratch = (Hash2(x, y / 4) % 97) == 0;

                if (edgeTrim)
                {
                    double v = 54 + wear * 0.5;
                    SetPixel(rgba, w, x, y, v, v + 2, v + 5, 255);
                    continue;
                }

                bool yellow = (((x + y) / 44) % 2) == 0;
                double r = yellow ? 214 + wear : 36 + wear * 0.5;
                double g = yellow ? 156 + wear : 38 + wear * 0.5;
                double b = yellow ? 28 + wear * 0.4 : 42 + wear * 0.5;
                if (scratch) { r = 140; g = 144; b = 150; }
                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }


    /// <summary>
    /// Radial concentric magnetic fusion containment grid over blazing cyan-white plasma core.
    /// </summary>
    private static void GeneratePlasmaCorePng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        double cx = w * 0.5, cy = h * 0.5;
        double maxR = w * 0.5;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double dx = (x - cx) / maxR;
                double dy = (y - cy) / maxR;
                double dist = System.Math.Sqrt(dx * dx + dy * dy);
                double ang = System.Math.Atan2(dy, dx);

                // Blazing white-hot center -> luminous electric cyan -> deep magnetic rim
                double core = System.Math.Clamp(1.0 - dist * 0.92, 0.0, 1.0);
                double ringWave = 0.85 + 0.15 * System.Math.Cos(dist * 26.0);
                double turb = 0.92 + 0.08 * System.Math.Sin(ang * 12.0 + dist * 10.0);

                // Dark radial magnetic containment stator vanes (6 spokes + concentric ring)
                double spokeDist = System.Math.Abs(System.Math.Sin(ang * 3.0)) * dist;
                bool isVane = (spokeDist < 0.032 && dist > 0.22 && dist < 0.94) ||
                              (System.Math.Abs(dist - 0.62) < 0.028) ||
                              (dist > 0.90);

                double r, g, b;
                if (isVane)
                {
                    r = 34; g = 52; b = 64;
                }
                else
                {
                    double intensity = core * ringWave * turb;
                    r = 40 + 215 * System.Math.Pow(intensity, 1.7);
                    g = 170 + 85 * System.Math.Pow(intensity, 0.8);
                    b = 225 + 30 * intensity;
                }
                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Running-bond staggered military warship armor hull plating with varied plate widths,
    /// crisp 3D beveled seams, perimeter rivet lines, recessed service hatches, directional weathering,
    /// and painted tactical identification bands.
    /// </summary>
    private static void GenerateNavalHullPlatingPng(
        string path, int w, int h,
        int baseR, int baseG, int baseB,
        int stripeR, int stripeG, int stripeB,
        bool addTacticalStripe)
    {
        byte[] rgba = new byte[w * h * 4];
        const int rowH = 128; // 8 horizontal strake courses across 1024 px

        for (int y = 0; y < h; y++)
        {
            int row = y / rowH;
            int ly = y % rowH;
            // Stagger every other strake course like real riveted/welded naval armor belts!
            int colW = (row % 3 == 0) ? 256 : 192;
            int xOff = (row % 2 == 1) ? colW / 2 : 0;

            for (int x = 0; x < w; x++)
            {
                int sx = (x + xOff) % w;
                int col = sx / colW;
                int lx = sx % colW;

                int pHash = Hash2(col * 17 + row * 31, row * 13 + 7);
                double toneShift = (pHash % 23) - 11; // distinct factory-forged plate-to-plate tint
                double brush = (Hash2(x / 6, y) % 9) - 4;
                // Subtle longitudinal micrometeorite/grime weathering streak
                double streakHash = (Hash2(x / 3, y / 40) % 100) / 100.0;
                double grime = streakHash > 0.86 ? -10.0 * (streakHash - 0.86) / 0.14 : 0.0;

                double r = baseR + toneShift + brush + grime;
                double g = baseG + toneShift + brush + grime;
                double b = baseB + toneShift * 0.9 + brush + grime;

                // Subtle painted tactical armor trim band along strake 3
                if (addTacticalStripe && row == 3 && ly >= 42 && ly <= 64)
                {
                    bool dash = ((x / 48) % 5) != 0;
                    if (dash)
                    {
                        r = stripeR + brush;
                        g = stripeG + brush;
                        b = stripeB + brush * 0.6;
                    }
                }

                // Crisp recessed panel weld grooves & metallic edge highlight bevels
                bool seamH = ly < 3 || ly >= rowH - 3;
                bool seamV = lx < 3 || lx >= colW - 3;
                bool hiBevel = (ly == 3 || lx == 3) && !seamH && !seamV;
                bool loBevel = (ly == rowH - 4 || lx == colW - 4) && !seamH && !seamV;

                if (seamH || seamV)
                {
                    r -= 46; g -= 48; b -= 46;
                }
                else if (hiBevel)
                {
                    r += 18; g += 18; b += 17;
                }
                else if (loBevel)
                {
                    r -= 16; g -= 16; b -= 15;
                }

                // Seam grime halo right beside weld lines
                if (!seamH && !seamV && (ly is >= 4 and <= 11 || ly is >= rowH - 12 and <= rowH - 5))
                {
                    r *= 0.94; g *= 0.94; b *= 0.94;
                }

                // Periodic industrial edge rivets along plate borders
                if (!seamH && !seamV)
                {
                    bool onTopBotRivetLine = (ly >= 10 && ly <= 14) || (ly >= rowH - 15 && ly <= rowH - 11);
                    if (onTopBotRivetLine && (lx % 24 is >= 10 and <= 13) && lx > 8 && lx < colW - 8)
                    {
                        bool bright = (lx % 24) <= 11;
                        double rv = bright ? 16 : -22;
                        r += rv; g += rv; b += rv;
                    }
                }

                // Recessed inspection access hatches with double seam & corner fasteners on selected plates
                if ((pHash % 5) == 0 && lx >= 28 && lx <= colW - 28 && ly >= 24 && ly <= rowH - 24)
                {
                    r -= 9; g -= 9; b -= 8;
                    if (lx is 28 or 29 || lx == colW - 28 || lx == colW - 29 ||
                        ly is 24 or 25 || ly == rowH - 24 || ly == rowH - 25)
                    {
                        r -= 28; g -= 28; b -= 28;
                    }
                    // Diagonal ventilation micro-slits inside hatch
                    if (lx >= 42 && lx <= 76 && ly >= 42 && ly <= rowH - 42 && (ly % 8) < 3)
                    {
                        r -= 32; g -= 32; b -= 30;
                    }
                }

                // Subtle bare-steel edge scratches near corners
                if ((Hash2(x / 2, y) % 389) == 0 && (ly < 24 || ly > rowH - 24))
                {
                    r += 26; g += 28; b += 30;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Heavy cast dark gunmetal keel box-girder plating with structural cross-ribs,
    /// bolted splice flanges, and recessed industrial conduit grates.
    /// </summary>
    private static void GenerateKeelStructuralPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int bandY = y % 128;
            for (int x = 0; x < w; x++)
            {
                int cellX = x % 128;
                int hash = Hash2(x / 128, y / 128);
                double grain = (Hash2(x / 3, y) % 9) - 4;
                double v = 54 + (hash % 13) - 6 + grain;

                // Heavy transverse cast-steel box girder ribs
                if (bandY < 20 || bandY > 108)
                {
                    v += 16;
                    if (bandY is 19 or 109) v -= 28;
                    int bx = x % 24;
                    int by = bandY < 20 ? bandY - 10 : bandY - 118;
                    if ((bx - 12) * (bx - 12) + by * by < 18)
                        v += (bx < 12) ? 18 : -20;
                }
                else
                {
                    // Recessed structural bay with diagonal X-gusset shadow & longitudinal ribs
                    if (cellX < 8 || cellX > 120) v += 12;
                    else if ((x % 16) < 3) v -= 14;
                }

                SetPixel(rgba, w, x, y, v - 2, v, v + 5, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Armored ventral auxiliary drop-bay / docking clamshell door plating with diagonal hazard border,
    /// hydraulic locking latches, central split seam, and directional bay guide markings.
    /// </summary>
    private static void GenerateVentralBayDoorPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double grain = (Hash2(x / 3, y / 2) % 11) - 5;
                bool border = x < 44 || x >= w - 44 || y < 44 || y >= h - 44;
                bool innerFrame = (x >= 44 && x < 72) || (x >= w - 72 && x < w - 44) ||
                                  (y >= 44 && y < 72) || (y >= h - 72 && y < h - 44);

                if (border)
                {
                    double v = 58 + grain;
                    SetPixel(rgba, w, x, y, v - 1, v + 1, v + 4, 255);
                    continue;
                }
                if (innerFrame)
                {
                    bool yellow = (((x + y) / 28) % 2) == 0;
                    double r = yellow ? 204 + grain : 38 + grain * 0.5;
                    double g = yellow ? 148 + grain : 40 + grain * 0.5;
                    double b = yellow ? 32 + grain * 0.4 : 44 + grain * 0.5;
                    SetPixel(rgba, w, x, y, r, g, b, 255);
                    continue;
                }

                // Heavy armored door panels split cleanly down the centerline (x = w/2)
                double rv = 76 + grain;
                double gv = 84 + grain;
                double bv = 78 + grain;

                // Corrugated blast stiffening ribs running across door leaves
                int rib = y % 64;
                if (rib < 6) { rv -= 24; gv -= 24; bv -= 22; }
                else if (rib < 10) { rv += 14; gv += 14; bv += 13; }

                // Centerline clamshell split seal + heavy hydraulic locking dogs
                int dxMid = System.Math.Abs(x - w / 2);
                if (dxMid < 5) { rv = 22; gv = 24; bv = 28; }
                else if (dxMid < 26 && ((y / 96) % 2 == 0) && (y % 96) > 22 && (y % 96) < 74)
                {
                    rv = 128 + grain; gv = 132 + grain; bv = 136 + grain;
                }

                // Glowing amber center docking alignment chevron dashes near top/bottom
                if (dxMid > 55 && dxMid < 85 && (y % 128) < 42 && y > 120 && y < h - 120)
                {
                    rv = 216; gv = 166; bv = 48;
                }

                SetPixel(rgba, w, x, y, rv, gv, bv, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Circular armored ventral sensor / shield-condenser emitter grid with concentric titanium baffles
    /// and a crisp cyan-teal diagnostic core ring.
    /// </summary>
    private static void GenerateSensorEmitterPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        double cx = w * 0.5, cy = h * 0.5, maxR = w * 0.5;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double dx = (x - cx) / maxR;
                double dy = (y - cy) / maxR;
                double r = System.Math.Sqrt(dx * dx + dy * dy);
                double ang = System.Math.Atan2(dy, dx);
                double grain = (Hash2(x, y) % 9) - 4;

                if (r > 0.94)
                {
                    SetPixel(rgba, w, x, y, 42 + grain, 46 + grain, 52 + grain, 255);
                    continue;
                }

                // Concentric cooling/emitter rings
                bool outerGlow = r is >= 0.66 and <= 0.76;
                bool innerGlow = r is >= 0.24 and <= 0.36;
                double spoke = System.Math.Abs(System.Math.Sin(ang * 4.0));
                bool onSpoke = spoke < 0.08 && r > 0.16;

                if (onSpoke)
                {
                    SetPixel(rgba, w, x, y, 52 + grain, 58 + grain, 64 + grain, 255);
                }
                else if (outerGlow || innerGlow)
                {
                    double pulse = 0.85 + 0.15 * System.Math.Sin(ang * 8.0);
                    SetPixel(rgba, w, x, y, 48 * pulse, 210 * pulse, 232 * pulse, 255);
                }
                else if (r < 0.18)
                {
                    SetPixel(rgba, w, x, y, 90 + grain, 102 + grain, 110 + grain, 255);
                }
                else
                {
                    // Concentric machined baffle louvers
                    double baffle = (((int)(r * 36)) % 2 == 0) ? 74 : 46;
                    SetPixel(rgba, w, x, y, baffle + grain, baffle + 6 + grain, baffle + 10 + grain, 255);
                }
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Dark olive-drab dorsal capital-ship weather deck plating with riveted panels,
    /// central industrial anti-slip walkway grating, yellow safety guide dashes, and blast hatches.
    /// </summary>
    private static void GenerateDorsalDeckOlivePng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        const int cell = 128;
        for (int y = 0; y < h; y++)
        {
            int py = y / cell;
            int ly = y % cell;
            bool inWalkway = y >= 430 && y <= 594;
            bool onSafetyLine = (y >= 414 && y <= 426) || (y >= 598 && y <= 610);

            for (int x = 0; x < w; x++)
            {
                int px = x / cell;
                int lx = x % cell;
                int hash = Hash2(px * 19 + py * 7, py * 23 + 3);
                double grain = (Hash2(x / 4, y / 2) % 9) - 4;

                double r = 82 + (hash % 15) - 7 + grain;
                double g = 100 + (hash % 15) - 7 + grain;
                double b = 76 + (hash % 13) - 6 + grain;

                if (inWalkway)
                {
                    // Dark diamond-plate / grated industrial service catwalk down center of dorsal deck
                    bool grate = ((x % 16) < 4) || ((y % 16) < 4);
                    double gv = grate ? 72 + grain : 44 + grain;
                    r = gv - 2; g = gv + 2; b = gv + 4;
                }
                else if (onSafetyLine && ((x / 36) % 2 == 0))
                {
                    r = 198 + grain; g = 152 + grain; b = 38;
                }
                else
                {
                    bool seam = lx < 3 || lx >= cell - 3 || ly < 3 || ly >= cell - 3;
                    bool bevel = (lx == 3 || ly == 3) && !seam;
                    if (seam) { r -= 34; g -= 36; b -= 32; }
                    else if (bevel) { r += 14; g += 15; b += 13; }

                    // Bolted deck equipment hatches
                    if ((hash % 4) == 0 && lx >= 24 && lx <= 104 && ly >= 24 && ly <= 104)
                    {
                        r -= 8; g -= 8; b -= 7;
                        if (lx is 24 or 25 or 103 or 104 || ly is 24 or 25 or 103 or 104)
                        {
                            r -= 24; g -= 24; b -= 22;
                        }
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Armored warship casemate hull belt plating featuring recessed horizontal armored viewport strips
    /// (mix of warm amber-lit crew decks and darkened shuttered ports) framed by blast mullions &amp; rivets.
    /// </summary>
    private static void GenerateCasemateViewportBeltPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        const int rowH = 128;
        const int colW = 192;

        for (int y = 0; y < h; y++)
        {
            int row = y / rowH;
            int ly = y % rowH;
            int xOff = (row % 2 == 1) ? colW / 2 : 0;

            for (int x = 0; x < w; x++)
            {
                int sx = (x + xOff) % w;
                int col = sx / colW;
                int lx = sx % colW;
                int pHash = Hash2(col * 29 + row * 13, row * 17 + 5);
                double grain = (Hash2(x / 5, y) % 9) - 4;

                double r = 132 + (pHash % 19) - 9 + grain;
                double g = 148 + (pHash % 19) - 9 + grain;
                double b = 132 + (pHash % 17) - 8 + grain;

                // Panel seams & bevels
                bool seam = ly < 3 || ly >= rowH - 3 || lx < 3 || lx >= colW - 3;
                if (seam) { r -= 42; g -= 44; b -= 42; }
                else if (ly == 3 || lx == 3) { r += 16; g += 16; b += 15; }

                // Recessed armored deck viewport slit band across rows 2 & 5!
                if ((row == 2 || row == 5) && ly >= 46 && ly <= 82)
                {
                    // Dark armored window frame coaming
                    if (ly < 52 || ly > 76)
                    {
                        r = 40 + grain; g = 44 + grain; b = 48 + grain;
                    }
                    else
                    {
                        int winIdx = x / 28;
                        int wx = x % 28;
                        if (wx < 6 || wx > 23)
                        {
                            // Heavy armored vertical window mullion
                            r = 46 + grain; g = 50 + grain; b = 54 + grain;
                        }
                        else
                        {
                            // Realistic pattern: ~55% warm illuminated crew cabins, ~45% dark shuttered bays
                            int wHash = Hash2(winIdx, row * 41 + 9);
                            if ((wHash % 11) < 6)
                            {
                                double warm = 0.85 + 0.15 * ((wHash % 5) / 4.0);
                                r = 248 * warm; g = 204 * warm; b = 112 * warm;
                            }
                            else
                            {
                                r = 28; g = 34; b = 42;
                            }
                        }
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Blast-scorched dark gunmetal VLS missile silo deck plating with diagonal yellow-black blast perimeter
    /// and riveted deflector panels.
    /// </summary>
    private static void GenerateVlsSiloDeckPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double grain = (Hash2(x / 2, y / 2) % 11) - 5;
                bool outerTrim = x < 24 || x >= w - 24 || y < 24 || y >= h - 24;
                bool hazardBorder = !outerTrim && (x < 46 || x >= w - 46 || y < 46 || y >= h - 46);

                if (outerTrim)
                {
                    double v = 54 + grain;
                    SetPixel(rgba, w, x, y, v - 1, v + 1, v + 5, 255);
                }
                else if (hazardBorder)
                {
                    bool yellow = (((x + y) / 22) % 2) == 0;
                    double r = yellow ? 210 + grain : 36 + grain * 0.5;
                    double g = yellow ? 152 + grain : 38 + grain * 0.5;
                    double b = yellow ? 28 + grain * 0.4 : 42 + grain * 0.5;
                    SetPixel(rgba, w, x, y, r, g, b, 255);
                }
                else
                {
                    // Dark heat-scorched silo deck grid with riveted seam dividers
                    int lx = x % 64, ly = y % 64;
                    double v = 46 + grain;
                    if (lx < 3 || ly < 3) v -= 18;
                    else if (lx == 3 || ly == 3) v += 12;
                    // Subtle blast soot around center launch cells
                    double dx = (x - w * 0.5) / (w * 0.5);
                    double dy = (y - h * 0.5) / (h * 0.5);
                    double soot = System.Math.Max(0, 1.0 - (dx * dx + dy * dy));
                    v -= soot * 10;
                    SetPixel(rgba, w, x, y, v, v + 1, v + 4, 255);
                }
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Illuminated panoramic capital-ship command bridge viewport texture:
    /// heavy dark titanium frame &amp; angled armored window mullions revealing warm amber-gold
    /// tactical CIC consoles and a subtle cyan holographic command display in the center!
    /// </summary>
    private static void GenerateBridgeViewportGlowPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double vNorm = y / (double)h;
            bool frameH = y < 44 || y >= h - 44;
            bool sillBevel = (y >= 44 && y < 56) || (y >= h - 56 && y < h - 44);

            for (int x = 0; x < w; x++)
            {
                double uNorm = x / (double)w;
                double grain = (Hash2(x / 2, y / 2) % 9) - 4;

                // 6 wide armored panoramic bridge panes separated by heavy vertical titanium mullions
                int pane = x / 170;
                int lx = x % 170;
                bool mullion = lx < 14 || lx > 156 || x < 18 || x >= w - 18;

                if (frameH || mullion)
                {
                    double v = 42 + grain;
                    if (lx is 14 or 15 or 155 or 156) v += 14;
                    SetPixel(rgba, w, x, y, v - 1, v + 2, v + 6, 255);
                    continue;
                }
                if (sillBevel)
                {
                    double v = 64 + grain;
                    SetPixel(rgba, w, x, y, v, v + 3, v + 8, 255);
                    continue;
                }

                // Interior CIC lighting: bright warm amber command deck below, cooler cyan holo-glow in center panes!
                double centerFactor = System.Math.Max(0.0, 1.0 - System.Math.Abs(uNorm - 0.5) * 2.4);
                double floorGlow = System.Math.Pow(System.Math.Clamp((vNorm - 0.20) / 0.72, 0.0, 1.0), 1.25);

                // Subtle console indicator bars near lower window sill
                bool consoleLine = vNorm > 0.68 && vNorm < 0.80 && ((x % 22) < 14);
                // Ceiling dark structural rib overhang near top of pane
                double ceilingShade = vNorm < 0.28 ? (vNorm / 0.28) : 1.0;

                double r = (88 + 168 * floorGlow) * ceilingShade;
                double g = (102 + 114 * floorGlow + 42 * centerFactor) * ceilingShade;
                double b = (92 + 34 * floorGlow + 128 * centerFactor) * ceilingShade;

                if (consoleLine)
                {
                    bool isCyanPip = ((x / 22) + pane) % 3 == 0;
                    if (isCyanPip) { r = 82; g = 236; b = 255; }
                    else { r = 255; g = 198; b = 88; }
                }

                // Subtle diagonal glass specular reflection streak
                double refl = System.Math.Abs(((uNorm * 2.4 + vNorm * 0.9) % 1.0) - 0.5);
                if (refl < 0.045)
                {
                    r += 28; g += 36; b += 42;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Active Electronically Scanned Array (AESA) fire-control radar panel texture:
    /// dark bronze-slate emitter matrix tiles, bolted gunmetal bezel, and glowing emerald active ticks.
    /// </summary>
    private static void GeneratePhasedArrayRadarPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double grain = (Hash2(x, y) % 9) - 4;
                bool bezel = x < 34 || x >= w - 34 || y < 34 || y >= h - 34;
                if (bezel)
                {
                    double v = 54 + grain;
                    // Perimeter hex bolts
                    if ((x is >= 14 and <= 20 || x >= w - 20 && x <= w - 14) && (y % 48 is >= 20 and <= 26))
                        v += 28;
                    SetPixel(rgba, w, x, y, v - 1, v + 1, v + 5, 255);
                    continue;
                }

                int tx = x % 24, ty = y % 24;
                bool gridGap = tx < 3 || ty < 3;
                int cellHash = Hash2(x / 24, y / 24);
                if (gridGap)
                {
                    SetPixel(rgba, w, x, y, 24, 28, 32, 255);
                }
                else
                {
                    double r = 68 + (cellHash % 13) - 6 + grain;
                    double g = 74 + (cellHash % 11) - 5 + grain;
                    double b = 64 + (cellHash % 9) - 4 + grain;
                    // Active emerald-cyan transceiver status pip in selected center elements
                    if ((cellHash % 17) == 0 && tx >= 9 && tx <= 15 && ty >= 9 && ty <= 15)
                    {
                        r = 68; g = 238; b = 178;
                    }
                    SetPixel(rgba, w, x, y, r, g, b, 255);
                }
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// High-tech rapid-fire electromagnetic railgun barrel texture:
    /// repeating linear-accelerator induction coils, slotted rotary cooling perforations,
    /// copper superconducting bus rails, glowing emerald-cyan plasma charge cells, and muzzle heat bluing!
    /// </summary>
    private static void GenerateRailgunBarrelCoilPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double vNorm = y / (double)h; // 0 = breech, 1 = muzzle end
            double muzzleHeat = System.Math.Pow(System.Math.Max(0.0, (vNorm - 0.65) / 0.35), 1.5);
            int coilBand = y % 64;

            for (int x = 0; x < w; x++)
            {
                double grain = (Hash2(x / 3, y) % 9) - 4;
                double v = 58 + grain;

                // Longitudinal machined rotary barrel flutes & heat-dissipation cooling slots
                int slotX = x % 32;
                bool inCoolingSlot = (slotX >= 6 && slotX <= 14) && (coilBand >= 14 && coilBand <= 48);
                bool inCopperBus = (x >= 230 && x <= 262) || (x >= 760 && x <= 792);
                bool inChargeCell = (coilBand >= 24 && coilBand <= 38) && ((x % 128) >= 48 && (x % 128) <= 80);

                if (inChargeCell)
                {
                    // Glowing emerald-cyan magnetic accelerator charge cell window!
                    double pulse = 0.80 + 0.20 * System.Math.Sin((x % 32) * 0.2);
                    SetPixel(rgba, w, x, y, 42 * pulse, 238 * pulse, 188 * pulse, 255);
                    continue;
                }

                if (inCopperBus && coilBand >= 8 && coilBand <= 56)
                {
                    // Copper superconducting induction bus bar running down the barrel!
                    double r = 168 + grain;
                    double g = 112 + grain;
                    double b = 68 + grain * 0.5;
                    if (coilBand % 16 < 3) { r -= 38; g -= 28; b -= 18; }
                    SetPixel(rgba, w, x, y, r, g, b, 255);
                    continue;
                }

                if (coilBand < 8 || coilBand >= 56)
                {
                    // Heavy raised machined titanium induction collar ring with bolts
                    v += 22;
                    if (coilBand is 7 or 56) v -= 36;
                    if ((x % 32) is >= 14 and <= 18 && (coilBand is >= 2 and <= 5)) v += 24;
                }
                else if (inCoolingSlot)
                {
                    // Deep dark recessed rapid-fire heat vent perforation with faint cyan plasma reflection
                    SetPixel(rgba, w, x, y, 22, 42 + muzzleHeat * 25, 48 + muzzleHeat * 40, 255);
                    continue;
                }

                double rr = v - 2 + muzzleHeat * 28;
                double gg = v + 2 + muzzleHeat * 8;
                double bb = v + 8 + muzzleHeat * 36;
                SetPixel(rgba, w, x, y, rr, gg, bb, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// High-energy rotary capacitor / rapid-feed autoloader drum texture with dark gunmetal ribs
    /// and glowing cyan-emerald energy charge level bars.
    /// </summary>
    private static void GenerateCapacitorDrumPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int band = y % 64;
            for (int x = 0; x < w; x++)
            {
                double grain = (Hash2(x / 2, y) % 9) - 4;
                int seg = x % 64;
                bool isGlowCell = (band >= 20 && band <= 44) && (seg >= 16 && seg <= 48) && ((y / 64) % 2 == 1);
                if (isGlowCell)
                {
                    bool barGap = (seg % 8) < 2;
                    if (barGap) SetPixel(rgba, w, x, y, 24, 30, 34, 255);
                    else SetPixel(rgba, w, x, y, 48, 226, 206, 255);
                    continue;
                }

                double v = 54 + grain;
                if (band < 6 || band > 58) v -= 24;
                else if (seg < 5 || seg > 59) v += 16;
                SetPixel(rgba, w, x, y, v - 1, v + 3, v + 5, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Generates the reusable weathered rust-bronze armor, royal cobalt-blue tactical trim,
    /// gunmetal radiator deck, illuminated sensor-bay, thermal radiator fin, and spine machinery
    /// PNG textures for the Kirov Class Destroyer.
    /// </summary>
    public static void GenerateKirovTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        GenerateKirovArmorBronzePng(Path.Combine(texturesDir, "kirov_armor_bronze.png"), 1024, 1024);
        GenerateKirovCobaltTrimPng(Path.Combine(texturesDir, "kirov_cobalt_trim.png"), 512, 512);
        GenerateKirovDeckGunmetalPng(Path.Combine(texturesDir, "kirov_deck_gunmetal.png"), 1024, 1024);
        GenerateKirovSensorViewportPng(Path.Combine(texturesDir, "kirov_sensor_viewport.png"), 512, 256);
        GenerateKirovRadiatorFinsPng(Path.Combine(texturesDir, "kirov_radiator_fins.png"), 1024, 512);
        GenerateKirovSpineMachineryPng(Path.Combine(texturesDir, "kirov_spine_machinery.png"), 1024, 1024);
        GenerateKirovCitadelArmorPng(Path.Combine(texturesDir, "kirov_citadel_armor.png"), 1024, 1024);
        GenerateKirovTurretPlatingPng(Path.Combine(texturesDir, "kirov_turret_plating.png"), 1024, 512);
        GenerateKirovBroadsideArmorPng(Path.Combine(texturesDir, "kirov_broadside_armor.png"), 1024, 1024);
        GenerateKirovBroadsideCasematePng(Path.Combine(texturesDir, "kirov_broadside_casemate.png"), 512, 512);
        GenerateKirovReactorBulkheadPng(Path.Combine(texturesDir, "kirov_reactor_bulkhead.png"), 1024, 1024);
        GenerateKirovEnginePlasmaPng(Path.Combine(texturesDir, "kirov_engine_plasma.png"), 512, 512);
    }

    private static void GenerateKirovArmorBronzePng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int row = y / 128;
            int ly = y % 128;
            for (int x = 0; x < w; x++)
            {
                int col = (x + (row % 2) * 128) / 256;
                int lx = (x + (row % 2) * 128) % 256;
                int pHash = Hash2(col * 31 + 7, row * 19 + 3);
                double toneShift = ((pHash % 19) - 9) * 1.1;
                double grain = (Hash2(x / 2, y) % 9) - 4;
                double wear = (Fbm2(x / 72.0, y / 72.0, 41) - 0.5) * 16.0;

                // Industrial weathered bronze-brown naval armor (honors Kirov's signature dark brown!)
                double r = 104 + toneShift + grain * 0.7 + wear;
                double g =  75 + toneShift * 0.78 + grain * 0.6 + wear * 0.75;
                double b =  56 + toneShift * 0.62 + grain * 0.5 + wear * 0.55;

                // Crisp panel weld seams & beveled highlight edge
                bool seam = ly < 3 || lx < 3;
                bool bevel = ly == 3 || lx == 3;
                if (seam) { r *= 0.42; g *= 0.42; b *= 0.45; }
                else if (bevel) { r += 16; g += 13; b += 10; }

                // Rivet lines inset 12px from panel seams
                if (!seam && ((ly is >= 10 and <= 13) || (ly is >= 114 and <= 117)) && (lx % 24) is >= 10 and <= 13)
                {
                    r += 22; g += 18; b += 14;
                }

                // Subtle recessed armor access hatch on selected panels
                if ((pHash % 5 == 0) && lx >= 44 && lx <= 112 && ly >= 34 && ly <= 92)
                {
                    if (lx is 44 or 45 or 111 or 112 || ly is 34 or 35 or 91 or 92)
                    {
                        r *= 0.45; g *= 0.45; b *= 0.45;
                    }
                    else
                    {
                        r -= 10; g -= 8; b -= 6;
                    }
                }

                // Subtle weathered dark-steel expansion joint strip every 4th row
                if (row % 4 == 2 && ly >= 56 && ly <= 70)
                {
                    r = r * 0.55 + 18; g = g * 0.55 + 18; b = b * 0.55 + 22;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateKirovCobaltTrimPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int ly = y % 64;
            for (int x = 0; x < w; x++)
            {
                int lx = x % 128;
                double grain = (Hash2(x / 2, y) % 9) - 4;
                double wear = (Fbm2(x / 48.0, y / 48.0, 59) - 0.5) * 18.0;

                // Deep royal tactical cobalt-blue armor plating (honors Kirov's bold blue accents!)
                double r =  32 + grain * 0.5 + wear * 0.45;
                double g =  66 + grain * 0.6 + wear * 0.65;
                double b = 158 + grain * 0.9 + wear * 0.90;

                // Subtle metallic chamfer stripe & panel seams
                if (ly < 3 || lx < 3) { r *= 0.40; g *= 0.42; b *= 0.48; }
                else if (ly == 3 || lx == 3) { r += 26; g += 32; b += 42; }

                // Thin tactical light-ice-blue fleet stripe along center band
                if (y >= 244 && y <= 268)
                {
                    bool dash = ((x / 32) % 3) != 0;
                    if (dash) { r += 48; g += 74; b += 78; }
                }

                // Rivet dots
                if ((ly is >= 10 and <= 13) && (lx % 24) is >= 10 and <= 13)
                {
                    r += 24; g += 28; b += 34;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateKirovDeckGunmetalPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int row = y / 128;
            int ly = y % 128;
            for (int x = 0; x < w; x++)
            {
                int col = x / 128;
                int lx = x % 128;
                double grain = (Hash2(x / 2, y) % 9) - 4;

                double r = 52 + grain * 0.6;
                double g = 56 + grain * 0.6;
                double b = 64 + grain * 0.7;

                // Alternating industrial radiator louver grates & bolted steel deck tiles
                bool isGratePanel = ((row + col) % 2 == 0) && lx >= 16 && lx <= 112 && ly >= 16 && ly <= 112;
                if (isGratePanel)
                {
                    int slat = ly % 12;
                    if (slat < 5) { r = 20; g = 22; b = 26; }
                    else if (slat == 5) { r = 74; g = 78; b = 86; }
                    else { r = 44; g = 47; b = 54; }
                }
                else
                {
                    if (lx < 3 || ly < 3) { r *= 0.45; g *= 0.45; b *= 0.45; }
                    else if (lx == 3 || ly == 3) { r += 16; g += 16; b += 18; }
                    // Subtle caution amber trim stripe on non-grate tiles
                    if (ly >= 112 && ly <= 120 && ((lx / 16) % 2 == 0))
                    {
                        r = 165; g = 114; b = 34;
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateKirovSensorViewportPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double grain = (Hash2(x / 2, y) % 7) - 3;
                // Armored gunmetal surround with segmented illuminated amber-gold & cyan fire-control optics!
                double r = 42 + grain, g = 46 + grain, b = 54 + grain;

                bool inMainBand = y >= 72 && y <= 184 && x >= 28 && x <= w - 28;
                if (inMainBand)
                {
                    int mullion = x % 64;
                    if (mullion < 7 || y < 80 || y > 176)
                    {
                        r = 26; g = 28; b = 34; // Armored window frame mullion
                    }
                    else
                    {
                        double vGrad = 1.0 - System.Math.Abs((y - 128.0) / 56.0);
                        bool isCyanCore = ((x / 64) == 3 || (x / 64) == 4);
                        if (isCyanCore)
                        {
                            r = 70 + 110 * vGrad;
                            g = 205 + 48 * vGrad;
                            b = 240 + 15 * vGrad;
                        }
                        else
                        {
                            r = 225 + 30 * vGrad;
                            g = 148 + 72 * vGrad;
                            b = 38 + 42 * vGrad;
                        }
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// High-contrast armored thermal radiator wing plating: dark-graphite heat-sink louver slats
    /// with deep recessed amber-copper radiant heat glow, riveted titanium structural cross-spars,
    /// and caution thermal border trim for the Kirov spine radiator fins and cooling decks.
    /// </summary>
    private static void GenerateKirovRadiatorFinsPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double grain = (Hash2(x / 2, y) % 9) - 4;
                double wear = (Fbm2(x / 56.0, y / 56.0, 73) - 0.5) * 14.0;

                // Outer armored titanium-gray radiator wing cuff & cross-ribs (3 bays across 1024px)
                bool outerBorder = y < 34 || y >= h - 34 || x < 28 || x >= w - 28;
                int sparX = x % 340;
                bool crossSpar = (sparX < 18 || sparX > 322) && !outerBorder;
                bool midSpar = (y >= h / 2 - 12 && y <= h / 2 + 12) && !outerBorder;

                if (outerBorder || crossSpar || midSpar)
                {
                    double r = 74 + grain * 0.6 + wear * 0.6;
                    double g = 78 + grain * 0.6 + wear * 0.6;
                    double b = 82 + grain * 0.7 + wear * 0.5;

                    // Crisp frame seams & metallic rivet bolts along structural spars
                    bool seam = (y is 33 or 34 || y == h - 35 || x is 27 or 28 || x == w - 29 || sparX == 17 || sparX == 323);
                    if (seam) { r *= 0.42; g *= 0.42; b *= 0.44; }
                    else if ((y is >= 14 and <= 18 || y is >= 494 and <= 498) && (x % 32) is >= 12 and <= 16)
                    {
                        r += 34; g += 34; b += 36;
                    }

                    // Caution amber-black thermal warning dashes along leading/trailing edge strip
                    if ((y >= 22 && y <= 30) || (y >= h - 31 && y <= h - 23))
                    {
                        if (((x + y) / 20) % 2 == 0) { r = 188; g = 128; b = 32; }
                        else { r = 28; g = 30; b = 34; }
                    }
                    SetPixel(rgba, w, x, y, r, g, b, 255);
                    continue;
                }

                // Inside radiator louver bays: tightly spaced dark-graphite heat-sink blades with subtle thermal glow!
                int fin = y % 14;
                double heatBand = 1.0 - System.Math.Abs(((x % 340) - 170.0) / 152.0);
                heatBand = System.Math.Clamp(heatBand, 0.0, 1.0);
                double glow = heatBand * heatBand;

                double cr, cg, cb;
                if (fin < 4)
                {
                    // Deep thermal channel glowing warm dull-copper/amber inside the core!
                    cr = 44 + 148 * glow;
                    cg = 22 + 58 * glow;
                    cb = 16 + 14 * glow;
                }
                else if (fin == 4 || fin == 5)
                {
                    // Machined metallic fin crest catching studio key light
                    cr = 92 + grain * 0.7;
                    cg = 96 + grain * 0.7;
                    cb = 104 + grain * 0.7;
                }
                else
                {
                    // Dark anodized titanium heat-sink fin face
                    double slope = (fin - 5) / 9.0;
                    cr = 58 - slope * 22 + grain * 0.5 + wear * 0.4;
                    cg = 61 - slope * 22 + grain * 0.5 + wear * 0.4;
                    cb = 68 - slope * 20 + grain * 0.5 + wear * 0.4;
                }

                SetPixel(rgba, w, x, y, cr, cg, cb, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Recessed industrial spine keel machinery plating: dark-steel structural bulkhead trusses,
    /// longitudinal copper &amp; gunmetal coolant manifolds, bolted inspection hatches, and faint
    /// cyan reactor bus telemetry indicators for the Kirov inter-rib mechanical trenches.
    /// </summary>
    private static void GenerateKirovSpineMachineryPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int row = y / 128;
            int ly = y % 128;
            for (int x = 0; x < w; x++)
            {
                int col = x / 128;
                int lx = x % 128;
                double grain = (Hash2(x / 2, y) % 9) - 4;
                double grime = (Fbm2(x / 64.0, y / 64.0, 89) - 0.5) * 18.0;

                // Deep recessed gunmetal bulkhead background
                double r = 34 + grain * 0.6 + grime * 0.5;
                double g = 37 + grain * 0.6 + grime * 0.5;
                double b = 43 + grain * 0.7 + grime * 0.6;

                // Heavy riveted structural frame ribs every 128px
                bool frame = lx < 12 || lx >= 116 || ly < 12 || ly >= 116;
                if (frame)
                {
                    r = 56 + grain * 0.6 + grime * 0.4;
                    g = 60 + grain * 0.6 + grime * 0.4;
                    b = 68 + grain * 0.6 + grime * 0.4;
                    if (lx is 0 or 1 or 11 or 116 or 127 || ly is 0 or 1 or 11 or 116 or 127)
                    {
                        r *= 0.45; g *= 0.45; b *= 0.48;
                    }
                    else if ((lx is 5 or 6 || lx is 121 or 122) && (ly % 24) is 5 or 6)
                    {
                        r += 28; g += 28; b += 30;
                    }
                }
                else
                {
                    int cellType = (row * 3 + col * 5) % 4;
                    if (cellType == 0 || cellType == 2)
                    {
                        // Longitudinal copper & steel coolant conduit pipes with flanged clamp collars
                        int pipeBand = (lx - 16) % 32;
                        bool clamp = (ly % 36) < 8;
                        if (pipeBand >= 4 && pipeBand <= 24)
                        {
                            double cyl = System.Math.Sin(((pipeBand - 4) / 20.0) * System.Math.PI);
                            bool isCopper = (lx >= 48 && lx < 80);
                            if (clamp)
                            {
                                r = 46 + cyl * 36; g = 50 + cyl * 38; b = 56 + cyl * 42;
                            }
                            else if (isCopper)
                            {
                                r = 74 + cyl * 88; g = 46 + cyl * 54; b = 28 + cyl * 32;
                            }
                            else
                            {
                                r = 42 + cyl * 58; g = 46 + cyl * 62; b = 54 + cyl * 68;
                            }
                        }
                    }
                    else if (cellType == 1)
                    {
                        // Bolted heavy steel armor inspection hatch with cyan power-bus status bar
                        if (lx >= 24 && lx <= 104 && ly >= 24 && ly <= 104)
                        {
                            r = 48 + grain * 0.5; g = 52 + grain * 0.5; b = 59 + grain * 0.6;
                            if (lx is 24 or 25 or 103 or 104 || ly is 24 or 25 or 103 or 104)
                            {
                                r *= 0.40; g *= 0.40; b *= 0.42;
                            }
                            else if (ly >= 58 && ly <= 68 && lx >= 40 && lx <= 88)
                            {
                                // Crisp glowing cyan reactor conduit telemetry bar
                                r = 48; g = 188; b = 228;
                            }
                        }
                    }
                    else
                    {
                        // Cross-braced dark industrial vent louver bay
                        int slat = (lx + ly) % 16;
                        if (slat < 5) { r = 18; g = 20; b = 24; }
                        else if (slat == 5) { r = 68; g = 72; b = 80; }
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Heavy sloped capital-ship citadel glacis plating: staggered dark rust-bronze composite
    /// armor slabs, heavy bolted structural rib stiffeners, tactical cobalt/amber fleet identification
    /// stripes, recessed maintenance access hatches, and weathered micrometeorite pitting.
    /// </summary>
    private static void GenerateKirovCitadelArmorPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int row = y / 128;
            int ly = y % 128;
            for (int x = 0; x < w; x++)
            {
                int stagger = (row % 2) * 160;
                int col = (x + stagger) / 256;
                int lx = (x + stagger) % 256;
                int pHash = Hash2(col * 29 + 11, row * 23 + 5);
                double toneShift = ((pHash % 21) - 10) * 1.15;
                double grain = (Hash2(x / 2, y) % 9) - 4;
                double wear = (Fbm2(x / 64.0, y / 64.0, 103) - 0.5) * 18.0;

                // Deep fortified rust-bronze naval citadel armor (slightly richer & heavier than bow skin)
                double r = 100 + toneShift + grain * 0.7 + wear;
                double g =  72 + toneShift * 0.76 + grain * 0.6 + wear * 0.72;
                double b =  54 + toneShift * 0.60 + grain * 0.5 + wear * 0.55;

                // Longitudinal heavy dark-gunmetal rib stiffener beams at x = 0..22 and 512..534
                bool mainRib = (x % 512) < 22;
                if (mainRib)
                {
                    int rx = x % 512;
                    r = 46 + grain * 0.6 + wear * 0.4;
                    g = 50 + grain * 0.6 + wear * 0.4;
                    b = 58 + grain * 0.6 + wear * 0.4;
                    if (rx is 0 or 1 or 20 or 21) { r *= 0.42; g *= 0.42; b *= 0.44; }
                    else if (rx is 9 or 10 or 11 && (y % 28) is >= 10 and <= 15) { r += 36; g += 36; b += 40; }
                }
                else
                {
                    // Staggered interlocking composite armor weld seams & machined bevels
                    bool seam = ly < 4 || lx < 4;
                    bool bevel = (ly == 4 || lx == 4) && !seam;
                    if (seam) { r *= 0.38; g *= 0.38; b *= 0.42; }
                    else if (bevel) { r += 20; g += 16; b += 12; }

                    // Perimeter heavy naval armor bolts
                    if (!seam && ((ly is >= 11 and <= 15) || (ly is >= 113 and <= 117)) && (lx % 28) is >= 10 and <= 14)
                    {
                        r += 26; g += 22; b += 18;
                    }

                    // Signature Kirov cobalt & amber tactical citadel stripe band on strake 2 & 6
                    if ((row == 2 || row == 6) && ly >= 44 && ly <= 84)
                    {
                        if (ly < 50 || ly > 78)
                        {
                            r = 24; g = 26; b = 32; // Dark trim border
                        }
                        else if (((x / 36) % 4) != 0)
                        {
                            r = 34 + grain * 0.5; g = 68 + grain * 0.6; b = 156 + grain * 0.8;
                        }
                        else
                        {
                            r = 186 + grain * 0.5; g = 132 + grain * 0.5; b = 38 + grain * 0.4;
                        }
                    }

                    // Recessed dark armor inspection hatch with warm amber latch marker
                    if ((pHash % 4 == 0) && row != 2 && row != 6 && lx >= 64 && lx <= 168 && ly >= 28 && ly <= 96)
                    {
                        if (lx is 64 or 65 or 167 or 168 || ly is 28 or 29 or 95 or 96)
                        {
                            r *= 0.40; g *= 0.40; b *= 0.44;
                        }
                        else if (lx >= 74 && lx <= 84 && ly >= 56 && ly <= 68)
                        {
                            r = 205; g = 140; b = 34; // Recessed hatch lock indicator
                        }
                        else
                        {
                            r -= 14; g -= 11; b -= 9;
                        }
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Heavy capital-ship main-battery gunhouse armor plating: dark gunmetal-bronze composite
    /// cheek slabs, riveted mantlet seams, recoil venting louvers, metallic bevel wear, and
    /// stenciled amber-white naval battery markings.
    /// </summary>
    private static void GenerateKirovTurretPlatingPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int row = y / 128;
            int ly = y % 128;
            for (int x = 0; x < w; x++)
            {
                int col = x / 128;
                int lx = x % 128;
                int pHash = Hash2(col * 17 + 5, row * 29 + 11);
                double grain = (Hash2(x / 2, y) % 9) - 4;
                double wear = (Fbm2(x / 48.0, y / 48.0, 131) - 0.5) * 16.0;

                // Dark heavy gunhouse forged gunmetal-bronze alloy
                double r = 68 + ((pHash % 13) - 6) + grain * 0.6 + wear * 0.6;
                double g = 60 + ((pHash % 11) - 5) + grain * 0.6 + wear * 0.55;
                double b = 56 + ((pHash % 11) - 5) + grain * 0.6 + wear * 0.5;

                // Crisp recessed armor slab seams & worn titanium highlight edge
                bool seam = lx < 3 || ly < 3;
                bool bevel = (lx == 3 || ly == 3) && !seam;
                if (seam) { r *= 0.36; g *= 0.36; b *= 0.40; }
                else if (bevel) { r += 26; g += 24; b += 22; }

                // Corner armored hex bolts
                if (!seam && ((lx is >= 10 and <= 15) || (lx is >= 113 and <= 118)) && ((ly is >= 10 and <= 15) || (ly is >= 113 and <= 118)))
                {
                    r += 34; g += 34; b += 38;
                }

                // Recoil heat-vent louver bay on alternating gunhouse panels
                if (row == 1 && (col % 2 == 1) && lx >= 22 && lx <= 106 && ly >= 26 && ly <= 102)
                {
                    int slat = ly % 10;
                    if (slat < 4) { r = 18; g = 20; b = 24; }
                    else if (slat == 4) { r = 84; g = 86; b = 94; }
                    else { r = 46; g = 48; b = 54; }
                }

                // Stenciled tactical white-amber turret identification chevron band along lower skirt (row 3)
                if (row == 3 && ly >= 46 && ly <= 78)
                {
                    int chev = ((x + y) / 28) % 2;
                    if (ly < 50 || ly > 74) { r = 24; g = 26; b = 30; }
                    else if (chev == 0) { r = 212 + grain * 0.5; g = 152 + grain * 0.5; b = 42 + grain * 0.3; }
                    else { r = 34; g = 38; b = 44; }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Heavy angled broadside belt armor plating for the 4 canted 37-deg Kirov side wing decks:
    /// riveted dark rust-bronze interlocking armor slabs, reinforced longitudinal dark-steel blast
    /// strakes, subtle muzzle-blast scorch weathering, and thin tactical cobalt-blue seam bands.
    /// </summary>
    private static void GenerateKirovBroadsideArmorPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int row = y / 128;
            int ly = y % 128;
            for (int x = 0; x < w; x++)
            {
                int col = (x + (row % 2) * 96) / 192;
                int lx = (x + (row % 2) * 96) % 192;
                int pHash = Hash2(col * 37 + 13, row * 23 + 9);
                double toneShift = ((pHash % 19) - 9) * 1.1;
                double grain = (Hash2(x / 2, y) % 9) - 4;
                double wear = (Fbm2(x / 68.0, y / 68.0, 157) - 0.5) * 18.0;

                // Heavy weathered rust-bronze broadside armor
                double r = 102 + toneShift + grain * 0.7 + wear;
                double g =  73 + toneShift * 0.76 + grain * 0.6 + wear * 0.72;
                double b =  54 + toneShift * 0.60 + grain * 0.5 + wear * 0.55;

                // Reinforced longitudinal dark-steel armor blast-belt strake every 4 rows
                bool steelStrake = (row == 0 || row == 4) && ly >= 10 && ly <= 42;
                if (steelStrake)
                {
                    r = 44 + grain * 0.6 + wear * 0.4;
                    g = 48 + grain * 0.6 + wear * 0.4;
                    b = 56 + grain * 0.6 + wear * 0.4;
                    if (ly is 10 or 11 or 41 or 42) { r *= 0.42; g *= 0.42; b *= 0.45; }
                    else if (ly >= 23 && ly <= 29 && ((x / 40) % 2 == 0))
                    {
                        r = 34; g = 68; b = 158; // Royal cobalt dashed flank trim stripe!
                    }
                }
                else
                {
                    bool seam = ly < 3 || lx < 3;
                    bool bevel = (ly == 3 || lx == 3) && !seam;
                    if (seam) { r *= 0.40; g *= 0.40; b *= 0.44; }
                    else if (bevel) { r += 18; g += 15; b += 12; }

                    // Perimeter heavy naval armor rivets
                    if (!seam && ((ly is >= 10 and <= 13) || (ly is >= 114 and <= 117)) && (lx % 24) is >= 9 and <= 12)
                    {
                        r += 24; g += 20; b += 16;
                    }

                    // Recessed armored munitions-feed hatch on selected broadside plates
                    if ((pHash % 5 == 0) && lx >= 42 && lx <= 136 && ly >= 30 && ly <= 94)
                    {
                        if (lx is 42 or 43 or 135 or 136 || ly is 30 or 31 or 93 or 94)
                        {
                            r *= 0.38; g *= 0.38; b *= 0.42;
                        }
                        else if (ly >= 56 && ly <= 64 && lx >= 62 && lx <= 116)
                        {
                            // Recessed cooling slit
                            r = 22; g = 24; b = 28;
                        }
                        else
                        {
                            r -= 12; g -= 9; b -= 7;
                        }
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Heavy dark-gunmetal broadside torpedo silo hatch &amp; reactor capacitor vault plating:
    /// cross-braced structural blast doors, caution amber-black launch-hazard borders, riveted
    /// perimeter frame, and glowing cyan interlock status telemetry strips.
    /// </summary>
    private static void GenerateKirovBroadsideCasematePng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double grain = (Hash2(x / 2, y) % 9) - 4;
                double wear = (Fbm2(x / 42.0, y / 42.0, 179) - 0.5) * 14.0;

                double r = 46 + grain * 0.6 + wear * 0.5;
                double g = 50 + grain * 0.6 + wear * 0.5;
                double b = 58 + grain * 0.6 + wear * 0.5;

                // Outer bolted steel blast frame & diagonal amber-black hazard launch border
                bool outerRim = x < 24 || x >= w - 24 || y < 24 || y >= h - 24;
                bool hazardBand = !outerRim && (x < 44 || x >= w - 44 || y < 44 || y >= h - 44);
                bool centerSplit = System.Math.Abs(x - w / 2) < 8 || System.Math.Abs(y - h / 2) < 8;

                if (outerRim)
                {
                    r = 62 + grain * 0.6; g = 66 + grain * 0.6; b = 74 + grain * 0.6;
                    if (x is 0 or 1 or 23 || x == w - 24 || y is 0 or 1 or 23 || y == h - 24)
                    {
                        r *= 0.42; g *= 0.42; b *= 0.46;
                    }
                    else if (((x is >= 9 and <= 14) || (x >= w - 15 && x <= w - 10)) && (y % 32) is >= 12 and <= 17)
                    {
                        r += 34; g += 34; b += 38;
                    }
                }
                else if (hazardBand)
                {
                    bool amber = (((x + y) / 22) % 2) == 0;
                    if (amber) { r = 202 + grain * 0.5; g = 142 + grain * 0.5; b = 34; }
                    else { r = 26; g = 28; b = 32; }
                }
                else if (centerSplit)
                {
                    // Heavy armored cross-seam blast lock rib
                    r = 28 + grain * 0.4; g = 30 + grain * 0.4; b = 36 + grain * 0.4;
                }
                else
                {
                    // Recessed quadrant blast plate with diagonal reinforcement ribbing & cyan interlock bar
                    int qx = x % (w / 2);
                    int qy = y % (h / 2);
                    int diag = System.Math.Abs(qx - qy);
                    if (diag < 8)
                    {
                        r += 16; g += 16; b += 18;
                    }
                    else if (qy >= 118 && qy <= 136 && qx >= 88 && qx <= 168)
                    {
                        // Glowing cyan launch-interlock status bar
                        r = 44; g = 196; b = 236;
                    }
                    else if ((qx % 24) < 3 && qy >= 64 && qy <= 92)
                    {
                        r = 24; g = 26; b = 30;
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Heavy stern reactor transom &amp; aft hexagonal core bulkhead armor: dark forged gunmetal-steel
    /// radiation-shielding slabs, bolted cross-girders, recessed warm amber-copper thermal expansion
    /// louvers, reactor warning chevrons, and exhaust soot weathering.
    /// </summary>
    private static void GenerateKirovReactorBulkheadPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int row = y / 128;
            int ly = y % 128;
            for (int x = 0; x < w; x++)
            {
                int col = x / 128;
                int lx = x % 128;
                int pHash = Hash2(col * 23 + 9, row * 31 + 17);
                double grain = (Hash2(x / 2, y) % 9) - 4;
                double soot = (Fbm2(x / 58.0, y / 58.0, 211) - 0.5) * 24.0;

                // Heavy soot-weathered forged reactor bulkhead steel-bronze
                double r = 46 + ((pHash % 13) - 6) + grain * 0.6 + soot * 0.6;
                double g = 48 + ((pHash % 11) - 5) + grain * 0.6 + soot * 0.55;
                double b = 55 + ((pHash % 11) - 5) + grain * 0.6 + soot * 0.55;

                // Heavy bolted blast frame beams every 256px
                bool heavyGirder = (x % 256) < 18 || (y % 256) < 18;
                if (heavyGirder)
                {
                    r = 66 + grain * 0.6 + soot * 0.4;
                    g = 62 + grain * 0.6 + soot * 0.4;
                    b = 58 + grain * 0.6 + soot * 0.4;
                    if ((x % 256) is 0 or 1 or 16 or 17 || (y % 256) is 0 or 1 or 16 or 17)
                    {
                        r *= 0.40; g *= 0.40; b *= 0.44;
                    }
                    else if (((x % 256) is >= 7 and <= 10 && (y % 32) is >= 12 and <= 16) ||
                             ((y % 256) is >= 7 and <= 10 && (x % 32) is >= 12 and <= 16))
                    {
                        r += 34; g += 34; b += 36;
                    }
                }
                else
                {
                    bool seam = lx < 3 || ly < 3;
                    if (seam) { r *= 0.42; g *= 0.42; b *= 0.45; }

                    // Recessed amber-glowing reactor thermal exhaust louvers on alternating panels
                    if (((row + col) % 3 == 0) && lx >= 22 && lx <= 108 && ly >= 26 && ly <= 102)
                    {
                        int slat = ly % 12;
                        if (slat < 4) { r = 138; g = 62; b = 18; }
                        else if (slat == 4) { r = 82; g = 86; b = 94; }
                        else { r = 34; g = 36; b = 42; }
                    }
                    // Caution radiation warning band across row 3 & 7
                    else if ((row == 3 || row == 7) && ly >= 92 && ly <= 112)
                    {
                        bool amber = (((x + y) / 20) % 2) == 0;
                        if (amber) { r = 198; g = 136; b = 30; }
                        else { r = 24; g = 26; b = 30; }
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Concentric radial fusion drive plasma core for the Kirov stern propulsion engine bells:
    /// incandescent white-cyan center fading through electric cobalt-blue into deep magnetic
    /// containment stator vanes (8 radial spokes + 2 induction rings).
    /// </summary>
    private static void GenerateKirovEnginePlasmaPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        double cx = w * 0.5, cy = h * 0.5;
        double maxR = w * 0.5;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double dx = (x - cx) / maxR;
                double dy = (y - cy) / maxR;
                double dist = System.Math.Sqrt(dx * dx + dy * dy);
                double ang = System.Math.Atan2(dy, dx);

                double core = System.Math.Clamp(1.0 - dist * 0.90, 0.0, 1.0);
                double pulse = 0.86 + 0.14 * System.Math.Cos(dist * 30.0);
                double swirl = 0.93 + 0.07 * System.Math.Sin(ang * 16.0 + dist * 12.0);

                // 8 radial dark-steel magnetic containment turbine vanes + 2 concentric induction rings
                double spokeDist = System.Math.Abs(System.Math.Sin(ang * 4.0)) * dist;
                bool isVane = (spokeDist < 0.028 && dist > 0.24 && dist < 0.95) ||
                              (System.Math.Abs(dist - 0.56) < 0.024) ||
                              (System.Math.Abs(dist - 0.82) < 0.024) ||
                              (dist > 0.92);

                double r, g, b;
                if (isVane)
                {
                    r = 28; g = 38; b = 56;
                }
                else
                {
                    double intensity = core * pulse * swirl;
                    // Royal electric cobalt-blue -> blazing cyan-white core (signature Kirov stern drive glow!)
                    r = 26 + 229 * System.Math.Pow(intensity, 2.0);
                    g = 118 + 137 * System.Math.Pow(intensity, 1.05);
                    b = 220 + 35 * intensity;
                }
                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Generates bespoke aerospace PBR PNG textures for the modernized F-16 Piranha Hound
    /// supersonic air-to-air missile: matte obsidian composite body plating with NATO tactical
    /// ordnance bands, brushed titanium fin skin, off-white ceramic seeker radome, and fiery
    /// solid-propellant rocket motor throat glow.
    /// </summary>
    public static void GeneratePiranhaHoundTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        GenerateHoundBodyPlatingPng(Path.Combine(texturesDir, "hound_body_plating.png"), 1024, 512);
        GenerateHoundFinTitaniumPng(Path.Combine(texturesDir, "hound_fin_titanium.png"), 512, 512);
        GenerateHoundRadomeCeramicPng(Path.Combine(texturesDir, "hound_radome_ceramic.png"), 512, 512);
        GenerateHoundNozzleGlowPng(Path.Combine(texturesDir, "hound_nozzle_glow.png"), 256, 256);
    }

    private static void GenerateHoundBodyPlatingPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)(h - 1); // 0..1 along missile axis
            for (int x = 0; x < w; x++)
            {
                double grain = (Hash2(x / 2, y) % 9) - 4;
                double streak = (Fbm2(x / 24.0, y / 96.0, 241) - 0.5) * 14.0;

                // Matte tactical obsidian-graphite aerospace composite fuselage skin
                double r = 34 + grain * 0.5 + streak * 0.5;
                double g = 37 + grain * 0.5 + streak * 0.5;
                double b = 44 + grain * 0.6 + streak * 0.6;

                // Circumferential panel weld joints & flush countersunk rivets every 128px along V
                int ly = y % 128;
                int lx = x % 256;
                bool seam = ly < 3 || lx < 3;
                bool bevel = (ly == 3 || lx == 3) && !seam;
                if (seam) { r *= 0.40; g *= 0.40; b *= 0.44; }
                else if (bevel) { r += 20; g += 22; b += 26; }

                if (!seam && ((ly is >= 10 and <= 13) || (ly is >= 115 and <= 118)) && (lx % 24) is >= 10 and <= 13)
                {
                    r += 32; g += 34; b += 38;
                }

                // NATO Tactical Ordnance Bands (matches real air-to-air missiles & Piranha black-yellow livery!)
                // Yellow High-Explosive Live Warhead Band (v = 0.14..0.24)
                if (v >= 0.14 && v <= 0.24)
                {
                    if (v < 0.155 || v > 0.225) { r = 20; g = 22; b = 26; }
                    else
                    {
                        r = 222 + grain * 0.6 + streak * 0.4;
                        g = 178 + grain * 0.5 + streak * 0.4;
                        b =  26 + grain * 0.3;
                    }
                }
                // Burnt-Copper / Brown Live Solid-Propellant Rocket Motor Band (v = 0.72..0.80)
                else if (v >= 0.72 && v <= 0.80)
                {
                    if (v < 0.735 || v > 0.785) { r = 20; g = 22; b = 26; }
                    else
                    {
                        r = 148 + grain * 0.6 + streak * 0.4;
                        g =  76 + grain * 0.5 + streak * 0.3;
                        b =  36 + grain * 0.3;
                    }
                }
                // Stenciled aerospace warning hatch & technical dashed nomenclature markings (v = 0.42..0.58)
                else if (v >= 0.44 && v <= 0.56)
                {
                    if (lx >= 64 && lx <= 164 && ly >= 42 && ly <= 84)
                    {
                        if (lx is 64 or 65 or 163 or 164 || ly is 42 or 43 or 83 or 84)
                        {
                            r = 165; g = 132; b = 28; // Yellow stencil access outline
                        }
                        else if ((ly is >= 54 and <= 58 || ly is >= 68 and <= 72) && ((lx / 10) % 2 == 0))
                        {
                            r = 178; g = 184; b = 194; // Crisp white-gray tactical stencil ticks
                        }
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateHoundFinTitaniumPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)(h - 1);
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)(w - 1);
                double brush = (Hash2(x, y / 4) % 11) - 5;
                double heat = (Fbm2(x / 40.0, y / 40.0, 263) - 0.5) * 16.0;

                // Brushed dark gunmetal-titanium supersonic aero surface (honors Hound's dark gray fins!)
                double r = 92 + brush * 0.7 + heat * 0.6;
                double g = 96 + brush * 0.7 + heat * 0.55;
                double b = 104 + brush * 0.8 + heat * 0.5;

                // Heat-darkened supersonic leading-edge carbon-composite strip (u < 0.14)
                if (u < 0.14)
                {
                    double t = u / 0.14;
                    r = 44 + t * 48 + brush * 0.5;
                    g = 46 + t * 50 + brush * 0.5;
                    b = 52 + t * 52 + brush * 0.5;
                }
                // Crisp yellow-gold tactical tip safety stripe (v > 0.84)
                else if (v >= 0.85 && v <= 0.94)
                {
                    r = 216 + brush * 0.5;
                    g = 172 + brush * 0.5;
                    b =  28 + brush * 0.3;
                }

                // Machined structural panel ribs & flush countersunk rivets
                int lx = x % 128;
                int ly = y % 128;
                if (lx < 2 || ly < 2) { r *= 0.48; g *= 0.48; b *= 0.52; }
                else if (lx == 2 || ly == 2) { r += 18; g += 18; b += 20; }
                else if ((lx is >= 10 and <= 13) && (ly % 24) is >= 10 and <= 13)
                {
                    r += 24; g += 24; b += 28;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateHoundRadomeCeramicPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)(h - 1);
            for (int x = 0; x < w; x++)
            {
                double grain = (Hash2(x / 2, y / 2) % 7) - 3;
                double patina = (Fbm2(x / 52.0, y / 52.0, 277) - 0.5) * 10.0;

                // High-temperature matte off-white ceramic dielectric seeker radome (honors Hound's white nose!)
                double r = 226 + grain * 0.6 + patina * 0.5;
                double g = 228 + grain * 0.6 + patina * 0.5;
                double b = 232 + grain * 0.6 + patina * 0.4;

                // 4 longitudinal metallic anti-static lightning diverter strips around the radome
                int div = x % 128;
                if (div >= 60 && div <= 66 && v > 0.12 && v < 0.88)
                {
                    r = 128 + grain; g = 132 + grain; b = 140 + grain;
                }

                // Precision thermal expansion ring seam & dark titanium base joint
                if (y is >= 462 and <= 470 || y is >= 96 and <= 100)
                {
                    r *= 0.58; g *= 0.58; b *= 0.62;
                }
                else if (y > 470)
                {
                    r = 68 + grain; g = 72 + grain; b = 80 + grain;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateHoundNozzleGlowPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        double cx = w * 0.5, cy = h * 0.5, maxR = w * 0.5;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double dx = (x - cx) / maxR;
                double dy = (y - cy) / maxR;
                double dist = System.Math.Sqrt(dx * dx + dy * dy);
                double ang = System.Math.Atan2(dy, dx);

                // 4 dark solid-graphite thrust-vectoring jet deflector vanes (0, 90, 180, 270 deg)
                double vaneDist = System.Math.Min(System.Math.Abs(dx), System.Math.Abs(dy));
                bool isVane = (vaneDist < 0.055 && dist > 0.28 && dist < 0.92) || dist > 0.88;

                double r, g, b;
                if (isVane)
                {
                    r = 34; g = 32; b = 36;
                }
                else
                {
                    double core = System.Math.Clamp(1.0 - dist * 0.94, 0.0, 1.0);
                    double turb = 0.88 + 0.12 * System.Math.Cos(ang * 8.0 + dist * 16.0);
                    double it = core * turb;
                    // Fiery incandescent yellow-white -> deep rocket-orange solid-propellant throat glow!
                    r = 165 + 90 * System.Math.Pow(it, 0.55);
                    g =  48 + 198 * System.Math.Pow(it, 1.35);
                    b =  12 + 135 * System.Math.Pow(it, 2.50);
                }
                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Generates transparent-alpha battle-damage "sticker" decal PNGs used across all Film Studio
    /// ship destruction &amp; combat damage animations (blast scorch, torn hull breach, and railgun/beam slash).
    /// </summary>
    public static void GenerateBattleDamageDecalTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        GenerateDamageScorchBlastPng(Path.Combine(texturesDir, "damage_scorch_blast.png"), 512, 512);
        GenerateDamageArmorBreachPng(Path.Combine(texturesDir, "damage_armor_breach.png"), 512, 512);
        GenerateDamageSlashedBurnPng(Path.Combine(texturesDir, "damage_slashed_burn.png"), 512, 512);
    }

    private static double ValueNoise2(double x, double y, int seed)
    {
        int ix = (int)System.Math.Floor(x);
        int iy = (int)System.Math.Floor(y);
        double fx = x - ix;
        double fy = y - iy;
        fx = fx * fx * (3.0 - 2.0 * fx);
        fy = fy * fy * (3.0 - 2.0 * fy);
        double n00 = (Hash2(ix + seed * 17, iy + seed * 31) % 1000) / 1000.0;
        double n10 = (Hash2(ix + 1 + seed * 17, iy + seed * 31) % 1000) / 1000.0;
        double n01 = (Hash2(ix + seed * 17, iy + 1 + seed * 31) % 1000) / 1000.0;
        double n11 = (Hash2(ix + 1 + seed * 17, iy + 1 + seed * 31) % 1000) / 1000.0;
        double nx0 = n00 + (n10 - n00) * fx;
        double nx1 = n01 + (n11 - n01) * fx;
        return nx0 + (nx1 - nx0) * fy;
    }

    private static double Fbm2(double x, double y, int seed)
    {
        double sum = 0.0, amp = 0.5;
        for (int o = 0; o < 4; o++)
        {
            sum += amp * ValueNoise2(x, y, seed + o * 13);
            x *= 2.05;
            y *= 2.05;
            amp *= 0.5;
        }
        return sum;
    }

    private static void GenerateDamageScorchBlastPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double ny = (y / (double)(h - 1)) * 2.0 - 1.0;
            for (int x = 0; x < w; x++)
            {
                double nx = (x / (double)(w - 1)) * 2.0 - 1.0;
                double r = System.Math.Sqrt(nx * nx + ny * ny);
                double ang = System.Math.Atan2(ny, nx);

                // Seamless starburst soot rays (periodic cos/sin avoids atan2 wrap seam!) + FBM roughness
                double rays = ValueNoise2(System.Math.Cos(ang) * 2.8 + 10.0, System.Math.Sin(ang) * 2.8 + 10.0, 11) * 0.34
                            + Fbm2(nx * 5.0 + 4.0, ny * 5.0 + 4.0, 23) * 0.28;
                double effR = r - rays * 0.42;

                if (effR > 0.88)
                {
                    SetPixel(rgba, w, x, y, 0, 0, 0, 0);
                    continue;
                }

                // Soft feathered outer carbon soot -> deep blackened crater -> molten glowing cracks at center
                double alpha = System.Math.Clamp((0.88 - effR) / 0.50, 0.0, 1.0);
                alpha = alpha * alpha * (3.0 - 2.0 * alpha);

                double crackNoise = Fbm2(nx * 14.0 + 8.0, ny * 14.0 + 8.0, 37);
                bool inCrater = effR < 0.26;
                bool hotRim = effR >= 0.18 && effR < 0.36 && crackNoise > 0.52;
                bool hotCore = effR < 0.16 && crackNoise > 0.42;

                double cr = 18, cg = 17, cb = 16;
                if (inCrater)
                {
                    cr = 8; cg = 7; cb = 7;
                    alpha = System.Math.Max(alpha, 0.96);
                }
                if (hotRim || hotCore)
                {
                    double heat = hotCore ? 1.0 : (crackNoise - 0.52) / 0.30;
                    heat = System.Math.Clamp(heat, 0.0, 1.0);
                    cr = 255;
                    cg = 85 + heat * 145;
                    cb = 12 + heat * 65;
                    alpha = 1.0;
                }
                else if (effR < 0.52)
                {
                    double charFade = (effR - 0.26) / 0.26;
                    cr = 14 + charFade * 24;
                    cg = 13 + charFade * 21;
                    cb = 14 + charFade * 19;
                }

                SetPixel(rgba, w, x, y, cr, cg, cb, (byte)(alpha * 255));
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateDamageArmorBreachPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double ny = (y / (double)(h - 1)) * 2.0 - 1.0;
            for (int x = 0; x < w; x++)
            {
                double nx = (x / (double)(w - 1)) * 2.0 - 1.0;
                // Slightly elongated hull puncture silhouette
                double r = System.Math.Sqrt(nx * nx * 0.85 + ny * ny * 1.25);
                double ang = System.Math.Atan2(ny, nx);
                double jagged = Fbm2(nx * 6.5 + 3.0, ny * 6.5 + 3.0, 51) * 0.34
                              + ValueNoise2(System.Math.Cos(ang) * 3.2 + 5.0, System.Math.Sin(ang) * 3.2 + 5.0, 67) * 0.18;
                double effR = r - jagged * 0.55;

                if (effR > 0.84)
                {
                    SetPixel(rgba, w, x, y, 0, 0, 0, 0);
                    continue;
                }

                if (effR < 0.34)
                {
                    // Deep pitch-black interior deck void crossed by broken dark-steel bulkhead girders!
                    bool horizGirder = System.Math.Abs(((ny + 0.08 * nx) * 6.0) % 1.0) < 0.14;
                    bool vertRib = System.Math.Abs(((nx - 0.12 * ny) * 5.0) % 1.0) < 0.11;
                    double ember = Fbm2(nx * 16.0, ny * 16.0, 79);
                    if (horizGirder || vertRib)
                    {
                        double steel = 36 + ember * 26;
                        SetPixel(rgba, w, x, y, steel, steel - 2, steel - 4, 255);
                    }
                    else if (ember > 0.72)
                    {
                        // Interior deck fire glow peeking through breach
                        SetPixel(rgba, w, x, y, 255, 118, 22, 255);
                    }
                    else
                    {
                        SetPixel(rgba, w, x, y, 5, 6, 9, 255);
                    }
                }
                else if (effR < 0.44)
                {
                    // Torn, glowing incandescent molten armor rim!
                    double t = (effR - 0.34) / 0.10;
                    double hot = 1.0 - t;
                    double n = Fbm2(nx * 18.0, ny * 18.0, 83);
                    if (hot * n > 0.20)
                        SetPixel(rgba, w, x, y, 255, 70 + hot * 155, 15 + hot * 55, 255);
                    else
                        SetPixel(rgba, w, x, y, 48, 44, 42, 255);
                }
                else
                {
                    // Outer scorched soot & peeled steel blast halo
                    double a = System.Math.Clamp((0.84 - effR) / 0.40, 0.0, 1.0);
                    a = a * a * 0.92;
                    double s = 18 + (1.0 - a) * 16;
                    SetPixel(rgba, w, x, y, s, s - 1, s - 2, (byte)(a * 255));
                }
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateDamageSlashedBurnPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double ny = (y / (double)(h - 1)) * 2.0 - 1.0;
            for (int x = 0; x < w; x++)
            {
                double nx = (x / (double)(w - 1)) * 2.0 - 1.0;
                // Diagonal railgun/beam slash along u = (nx + ny) * 0.707, perpendicular v = (-nx + ny) * 0.707
                double u = (nx * 0.86 + ny * 0.51);
                double v = (-nx * 0.51 + ny * 0.86);
                double n = Fbm2(nx * 9.0 + 2.0, ny * 9.0 + 2.0, 97);

                double alongMask = 1.0 - System.Math.Clamp((System.Math.Abs(u) - 0.55) / 0.35, 0.0, 1.0);
                double dist = System.Math.Abs(v + (n - 0.5) * 0.16);
                double widthAtU = 0.06 + 0.18 * alongMask;

                if (alongMask <= 0.01 || dist > widthAtU * 2.6)
                {
                    SetPixel(rgba, w, x, y, 0, 0, 0, 0);
                    continue;
                }

                if (dist < widthAtU * 0.38)
                {
                    // Blazing white-orange molten slag trench!
                    double core = 1.0 - dist / (widthAtU * 0.38);
                    SetPixel(rgba, w, x, y, 255, 105 + core * 135, 18 + core * 90, (byte)(alongMask * 255));
                }
                else if (dist < widthAtU * 0.85)
                {
                    // Charred black armor gouge lip
                    SetPixel(rgba, w, x, y, 16, 14, 14, (byte)(alongMask * 245));
                }
                else
                {
                    // Feathered soot scorch halo flanking the slash
                    double fade = System.Math.Clamp(1.0 - (dist - widthAtU * 0.85) / (widthAtU * 1.75), 0.0, 1.0);
                    double a = fade * fade * alongMask * 0.82;
                    SetPixel(rgba, w, x, y, 22, 20, 20, (byte)(a * 255));
                }
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    public static void GeneratePiranhaWingTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        GeneratePiranhaWingSkinSagePng(Path.Combine(texturesDir, "piranha_wing_skin_sage.png"), 1024, 1024);
        GeneratePiranhaWingBellyOlivePng(Path.Combine(texturesDir, "piranha_wing_belly_olive.png"), 1024, 1024);
        GeneratePiranhaGearBayInteriorPng(Path.Combine(texturesDir, "piranha_gear_bay_interior.png"), 512, 512);
        GeneratePiranhaTireTreadPng(Path.Combine(texturesDir, "piranha_tire_tread.png"), 512, 512);
    }

    /// <summary>
    /// Avenger-faction sage military-green supersonic fighter upper wing skin (U = span root->tip, V = chord TE->LE).
    /// Includes dark gunmetal thermal leading-edge erosion strip, Avenger olive-drab structural ribs, dual
    /// ochre-gold tactical squadron identification stripes, flush riveted aerospace panels, and airflow streaks.
    /// </summary>
    private static void GeneratePiranhaWingSkinSagePng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double yNorm = y / (double)h; // 0 = Leading Edge (OpenGL V=1), 1 = Trailing Edge (OpenGL V=0)
            for (int x = 0; x < w; x++)
            {
                double xNorm = x / (double)w; // 0 = Root, 1 = Tip
                int px = x / 128;
                int py = y / 128;
                int lx = x % 128;
                int ly = y % 128;
                int hash = Hash2(px, py);

                // Avenger flagship sage military-green base (RGB 144, 162, 144) with per-panel tonal shift
                double delta = (hash % 15) - 7;
                double grain = (Hash2(x / 2, y / 6) % 7) - 3; // subtle chordwise airflow brush
                double r = 144 + delta + grain;
                double g = 162 + delta + grain;
                double b = 144 + delta + grain;

                // Subtle airflow grime streaks trailing aft from panel seams
                double streak = ((Hash2(x / 3, py) % 100) < 16) ? -7.0 * (1.0 - ly / 128.0) : 0.0;
                r += streak; g += streak; b += streak;

                // Structural Avenger olive-drab reinforcement zone along mid-spar & trailing control bay
                if ((yNorm > 0.72 && yNorm < 0.80) || (xNorm < 0.11 && yNorm > 0.12 && yNorm < 0.86))
                {
                    r = 86 + delta * 0.6 + grain;
                    g = 104 + delta * 0.6 + grain;
                    b = 80 + delta * 0.6 + grain;
                }

                // Dual Avenger ochre-gold tactical squadron stripes (inboard bold + outboard slim)
                bool inMainStripe = xNorm >= 0.13 && xNorm <= 0.23 && yNorm >= 0.09 && yNorm <= 0.88;
                bool inOutStripe  = xNorm >= 0.68 && xNorm <= 0.74 && yNorm >= 0.09 && yNorm <= 0.86;
                if (inMainStripe || inOutStripe)
                {
                    bool edge = (inMainStripe && (xNorm < 0.138 || xNorm > 0.222))
                             || (inOutStripe  && (xNorm < 0.686 || xNorm > 0.734));
                    if (edge)
                    {
                        r = 56 + grain; g = 64 + grain; b = 52 + grain;
                    }
                    else
                    {
                        r = 198 + delta * 0.5 + grain;
                        g = 150 + delta * 0.5 + grain;
                        b = 38 + delta * 0.3 + grain;
                    }
                }

                // Leading-edge dark gunmetal titanium thermal erosion strip (yNorm < 0.085 -> OpenGL V > 0.915)
                if (yNorm < 0.085)
                {
                    r = 62 + grain; g = 68 + grain; b = 74 + grain;
                    if (yNorm > 0.076) { r -= 26; g -= 26; b -= 26; }
                }

                // Trailing-edge dark graphite flap/flaperon hinge gutter (yNorm > 0.885)
                if (yNorm > 0.885)
                {
                    r = 66 + grain; g = 74 + grain; b = 70 + grain;
                    if (yNorm < 0.896) { r -= 28; g -= 28; b -= 28; }
                }

                // Aerospace panel seams, bevel highlights, & flush countersunk rivets
                bool seamH = ly < 2 || ly > 125;
                bool seamV = lx < 2 || lx > 125;
                bool bevel = (ly == 2 || lx == 2) && !seamH && !seamV;
                if (seamH || seamV)
                {
                    r -= 34; g -= 34; b -= 34;
                }
                else if (bevel)
                {
                    r += 12; g += 12; b += 12;
                }
                else if ((ly is 9 or 118 && lx % 16 == 8) || (lx is 9 or 118 && ly % 16 == 8))
                {
                    r -= 20; g -= 20; b -= 20;
                }

                // Recessed avionics inspection hatches with dark border & amber caution stencil tick
                bool isHatch = ((px == 3 && py == 3) || (px == 4 && py == 4) || (px == 2 && py == 5))
                               && lx >= 22 && lx <= 106 && ly >= 26 && ly <= 102;
                if (isHatch)
                {
                    if (lx is 22 or 23 or 105 or 106 || ly is 26 or 27 or 101 or 102)
                    {
                        r -= 28; g -= 28; b -= 28;
                    }
                    else if (ly >= 34 && ly <= 40 && lx >= 32 && lx <= 66)
                    {
                        r = 188; g = 142; b = 38; // "NO STEP" tactical stencil bar
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Avenger-faction olive-drab ventral wing underside & gear-bay door skin with recessed maintenance
    /// hatches, heavy spar rivets, subtle hydraulic oil weathering, and tactical bay-door safety borders.
    /// </summary>
    private static void GeneratePiranhaWingBellyOlivePng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double yNorm = y / (double)h;
            for (int x = 0; x < w; x++)
            {
                int px = x / 128;
                int py = y / 128;
                int lx = x % 128;
                int ly = y % 128;
                int hash = Hash2(px + 17, py + 29);

                double delta = (hash % 13) - 6;
                double grain = (Hash2(x / 2, y / 4) % 7) - 3;
                // Avenger deep military olive-drab (RGB 88, 106, 82)
                double r = 88 + delta + grain;
                double g = 106 + delta + grain;
                double b = 82 + delta + grain;

                // Leading-edge dark steel strip
                if (yNorm < 0.08)
                {
                    r = 56 + grain; g = 62 + grain; b = 68 + grain;
                }

                // Panel seams & bolts
                bool seamH = ly < 2 || ly > 125;
                bool seamV = lx < 2 || lx > 125;
                if (seamH || seamV)
                {
                    r -= 28; g -= 28; b -= 28;
                }
                else if (ly == 2 || lx == 2)
                {
                    r += 10; g += 10; b += 10;
                }
                else if ((ly is 10 or 117 && lx % 16 == 8) || (lx is 10 or 117 && ly % 16 == 8))
                {
                    r -= 16; g -= 16; b -= 16;
                }

                // Recessed bolted access plates + ochre-yellow hazard corner chevrons
                bool inPlate = ((px + py) % 2 == 0) && lx >= 24 && lx <= 104 && ly >= 24 && ly <= 104;
                if (inPlate)
                {
                    r -= 5; g -= 5; b -= 5;
                    if (lx is 24 or 25 or 103 or 104 || ly is 24 or 25 or 103 or 104)
                    {
                        r -= 24; g -= 24; b -= 24;
                    }
                    else if (ly >= 92 && ly <= 98 && lx >= 32 && lx <= 96 && ((lx / 8) % 2 == 0))
                    {
                        r = 186; g = 144; b = 36;
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Fighter wheel-well interior bulkhead texture in military zinc-chromate primer green/cream
    /// with structural rib stiffeners, circular lightening holes, rivet rows, and hydraulic markings.
    /// </summary>
    private static void GeneratePiranhaGearBayInteriorPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int cx = x % 128;
                int cy = y % 128;
                double grain = (Hash2(x, y) % 9) - 4;

                // Zinc-chromate primer olive-cream
                double r = 158 + grain;
                double g = 166 + grain;
                double b = 122 + grain;

                // Heavy dark structural bulkhead rib frames every 128 px
                bool rib = cx < 10 || cx > 118 || cy < 10 || cy > 118;
                if (rib)
                {
                    r = 86 + grain; g = 94 + grain; b = 72 + grain;
                    if (cx is 9 or 119 || cy is 9 or 119) { r -= 26; g -= 26; b -= 26; }
                }
                else
                {
                    // Machined circular lightening hole with flanged bevel ring in each structural bay!
                    double dx = cx - 64.0;
                    double dy = cy - 64.0;
                    double dist = System.Math.Sqrt(dx * dx + dy * dy);
                    if (dist < 28.0)
                    {
                        // Recessed dark cavity inside lightening hole
                        r = 46 + grain; g = 50 + grain; b = 44 + grain;
                    }
                    else if (dist < 34.0)
                    {
                        // Stamped bevel flange catching light
                        double lit = (dx + dy < 0) ? 24.0 : -22.0;
                        r += lit; g += lit; b += lit;
                    }
                    else if ((cx is 16 or 112) && (cy % 16 == 8))
                    {
                        r -= 24; g -= 24; b -= 24; // rivets
                    }
                }

                // Red/amber hydraulic pressure line stencil band across middle
                if (y >= 248 && y <= 264)
                {
                    r = ((x / 16) % 2 == 0) ? 185 : 210;
                    g = ((x / 16) % 2 == 0) ? 54 : 162;
                    b = 34;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Heavy radial aircraft vulcanized rubber tire tread with 5 deep circumferential hydroplane grooves,
    /// cross-cut shoulder tread sipes, subtle tarmac wear grain, and dark beveled sidewalls.
    /// </summary>
    private static void GeneratePiranhaTireTreadPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double vNorm = y / (double)h;
            for (int x = 0; x < w; x++)
            {
                double uNorm = x / (double)w;
                double grain = (Hash2(x, y) % 11) - 5;

                double r = 42 + grain;
                double g = 44 + grain;
                double b = 48 + grain;

                // 5 deep circumferential anti-hydroplaning grooves along tire width (vNorm)
                bool inGroove = System.Math.Abs(vNorm - 0.22) < 0.025
                             || System.Math.Abs(vNorm - 0.36) < 0.022
                             || System.Math.Abs(vNorm - 0.50) < 0.025
                             || System.Math.Abs(vNorm - 0.64) < 0.022
                             || System.Math.Abs(vNorm - 0.78) < 0.025;
                if (inGroove)
                {
                    r = 18 + grain * 0.4; g = 19 + grain * 0.4; b = 22 + grain * 0.4;
                }
                else if (vNorm < 0.14 || vNorm > 0.86)
                {
                    // Shoulder tread blocks + sidewall dark shading
                    bool sipe = ((x % 24) < 4) && (vNorm > 0.06 && vNorm < 0.94);
                    double shade = sipe ? -16 : -6;
                    r += shade; g += shade; b += shade;
                }
                else
                {
                    // Subtle tarmac dust wear on center contact ribs
                    double dust = 6.0 * (1.0 - System.Math.Abs(vNorm - 0.50) * 2.0);
                    r += dust; g += dust * 0.95; b += dust * 0.85;
                }

                // Subtle vulcanization rib highlight lines
                if ((x % 32) == 0 && !inGroove && vNorm > 0.18 && vNorm < 0.82)
                {
                    r -= 8; g -= 8; b -= 8;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    public static void GeneratePiranhaBodyTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        GeneratePiranhaBodyArmorSagePng(Path.Combine(texturesDir, "piranha_body_armor_sage.png"), 1024, 1024);
        GeneratePiranhaBodyBellyOlivePng(Path.Combine(texturesDir, "piranha_body_belly_olive.png"), 1024, 1024);
        GeneratePiranhaTailfinSagePng(Path.Combine(texturesDir, "piranha_tailfin_sage.png"), 512, 512);
        GeneratePiranhaCockpitAvionicsPng(Path.Combine(texturesDir, "piranha_cockpit_avionics.png"), 512, 512);
        GeneratePiranhaAfterburnerGlowPng(Path.Combine(texturesDir, "piranha_afterburner_glow.png"), 512, 512);
    }

    /// <summary>
    /// Avenger-faction sage military-green stealth fighter fuselage plating (U = circumferential, V = tail->nose).
    /// Features riveted aerospace panels, olive-drab dorsal spine tone, ochre-gold squadron chine stripe,
    /// stealth sawtooth access hatches, and subtle supersonic airflow weathering.
    /// </summary>
    private static void GeneratePiranhaBodyArmorSagePng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double yNorm = y / (double)h; // 0 = nose (OpenGL V=1), 1 = tail (OpenGL V=0)
            for (int x = 0; x < w; x++)
            {
                double xNorm = x / (double)w;
                int px = x / 128;
                int py = y / 128;
                int lx = x % 128;
                int ly = y % 128;
                int hash = Hash2(px + 41, py + 73);

                double delta = (hash % 15) - 7;
                double grain = (Hash2(x / 2, y / 6) % 7) - 3;

                // Avenger flagship sage military-green armor (RGB 144, 162, 144)
                double r = 144 + delta + grain;
                double g = 162 + delta + grain;
                double b = 144 + delta + grain;

                // Subtle airflow streak darkening aft of panel joints
                double streak = ((Hash2(x / 3, py) % 100) < 18) ? -8.0 * (1.0 - ly / 128.0) : 0.0;
                r += streak; g += streak; b += streak;

                // Dark gunmetal radar-absorbent nose radome cap (top 14% of PNG -> OpenGL V > 0.86)
                if (yNorm < 0.145)
                {
                    r = 66 + grain; g = 72 + grain; b = 76 + grain;
                    if (yNorm > 0.136) { r -= 26; g -= 26; b -= 26; }
                }
                else
                {
                    // Avenger olive-drab dorsal/mid longitudinal accent band along center U & aft engine bay
                    bool isAftDeck = yNorm > 0.80;
                    if (isAftDeck)
                    {
                        r = 88 + delta * 0.6 + grain;
                        g = 104 + delta * 0.6 + grain;
                        b = 82 + delta * 0.6 + grain;
                    }

                    // Crisp Avenger ochre-gold tactical chine stripe running along side bands (xNorm ~ 0.24 & 0.76)
                    double dStripe = System.Math.Min(System.Math.Abs(xNorm - 0.24), System.Math.Abs(xNorm - 0.76));
                    if (dStripe < 0.032 && yNorm > 0.16 && yNorm < 0.90)
                    {
                        if (dStripe > 0.026) { r = 52; g = 60; b = 48; }
                        else { r = 198 + delta * 0.4 + grain; g = 150 + delta * 0.4 + grain; b = 38 + grain; }
                    }
                }

                // Aerospace panel seams, subtle bevel highlight & flush countersunk rivets
                bool seamH = ly < 2 || ly > 125;
                bool seamV = lx < 2 || lx > 125;
                if (seamH || seamV)
                {
                    r -= 34; g -= 34; b -= 34;
                }
                else if (ly == 2 || lx == 2)
                {
                    r += 12; g += 12; b += 12;
                }
                else if ((ly is 9 or 118 && lx % 16 == 8) || (lx is 9 or 118 && ly % 16 == 8))
                {
                    r -= 19; g -= 19; b -= 19;
                }

                // Stealth diamond/beveled avionics access panels with red/amber service stencil tick
                bool isHatch = ((px + py) % 3 == 1) && yNorm > 0.18 && yNorm < 0.86
                               && lx >= 24 && lx <= 104 && ly >= 26 && ly <= 102;
                if (isHatch)
                {
                    if (lx is 24 or 25 or 103 or 104 || ly is 26 or 27 or 101 or 102)
                    {
                        r -= 28; g -= 28; b -= 28;
                    }
                    else if (ly >= 34 && ly <= 40 && lx >= 34 && lx <= 56)
                    {
                        r = 196; g = 58; b = 36; // Rescue / avionics warning stencil
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Avenger-faction olive-drab ventral stealth belly plating with recessed chaff/flare dispenser arrays,
    /// heavy bolted maintenance bays, and hydraulic soot streaks.
    /// </summary>
    private static void GeneratePiranhaBodyBellyOlivePng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int px = x / 128;
                int py = y / 128;
                int lx = x % 128;
                int ly = y % 128;
                int hash = Hash2(px + 91, py + 13);

                double delta = (hash % 13) - 6;
                double grain = (Hash2(x / 2, y / 5) % 7) - 3;

                double r = 84 + delta + grain;
                double g = 102 + delta + grain;
                double b = 78 + delta + grain;

                // Recessed panel joints & fasteners
                bool seamH = ly < 2 || ly > 125;
                bool seamV = lx < 2 || lx > 125;
                if (seamH || seamV)
                {
                    r -= 30; g -= 30; b -= 30;
                }
                else if (ly == 2 || lx == 2)
                {
                    r += 10; g += 10; b += 10;
                }
                else if ((ly is 10 or 117 && lx % 16 == 8) || (lx is 10 or 117 && ly % 16 == 8))
                {
                    r -= 16; g -= 16; b -= 16;
                }

                // Chaff/flare countermeasure cassette grid on aft belly panels
                if (py >= 5 && (px is 2 or 5) && lx >= 28 && lx <= 100 && ly >= 28 && ly <= 100)
                {
                    int gx = (lx - 28) % 18;
                    int gy = (ly - 28) % 18;
                    if (gx >= 3 && gx <= 14 && gy >= 3 && gy <= 14)
                    {
                        r = 46 + grain; g = 50 + grain; b = 52 + grain;
                    }
                    else
                    {
                        r = 66 + grain; g = 74 + grain; b = 64 + grain;
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Avenger-faction vertical tail stabilizer skin (U = chord LE->TE, V = root->tip).
    /// Features dark gunmetal supersonic leading edge, ochre-gold &amp; olive squadron tip flash,
    /// rudder articulation seam, and riveted sage-green composite skin.
    /// </summary>
    private static void GeneratePiranhaTailfinSagePng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double yNorm = y / (double)h; // 0 = fin tip (OpenGL V=1), 1 = fin root (OpenGL V=0)
            for (int x = 0; x < w; x++)
            {
                double xNorm = x / (double)w; // 0 = Leading Edge, 1 = Trailing Edge
                int px = x / 128;
                int py = y / 128;
                int lx = x % 128;
                int ly = y % 128;
                double delta = (Hash2(px + 7, py + 19) % 13) - 6;
                double grain = (Hash2(x / 2, y / 4) % 7) - 3;

                // Avenger sage military green
                double r = 144 + delta + grain;
                double g = 162 + delta + grain;
                double b = 144 + delta + grain;

                // Articulated rudder zone (aft 28% chord, xNorm > 0.72) in slightly darker olive-sage
                if (xNorm > 0.72)
                {
                    r = 112 + delta * 0.6 + grain;
                    g = 130 + delta * 0.6 + grain;
                    b = 110 + delta * 0.6 + grain;
                    if (xNorm < 0.735) { r -= 42; g -= 42; b -= 42; } // deep rudder hinge gap
                }

                // Bold Avenger ochre-gold squadron tip flash band (near top of PNG: yNorm 0.08..0.21)
                if (yNorm >= 0.08 && yNorm <= 0.21 && xNorm > 0.10)
                {
                    if (yNorm < 0.095 || yNorm > 0.195)
                    {
                        r = 54; g = 62; b = 50; // crisp dark-olive pin-stripe border
                    }
                    else
                    {
                        r = 204 + grain; g = 154 + grain; b = 36 + grain;
                    }
                }
                // Secondary olive squadron carrier-wing badge bar below tip flash
                else if (yNorm >= 0.24 && yNorm <= 0.31 && xNorm > 0.18 && xNorm < 0.68)
                {
                    r = 78 + grain; g = 96 + grain; b = 72 + grain;
                }

                // Supersonic dark gunmetal leading-edge erosion strip (xNorm < 0.12)
                if (xNorm < 0.12)
                {
                    r = 60 + grain; g = 66 + grain; b = 72 + grain;
                    if (xNorm > 0.108) { r -= 26; g -= 26; b -= 26; }
                }

                // Panel joints & flush rivets
                if (lx < 2 || ly < 2) { r -= 30; g -= 30; b -= 30; }
                else if ((lx == 9 && ly % 16 == 8) || (ly == 9 && lx % 16 == 8)) { r -= 18; g -= 18; b -= 18; }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Illuminated fighter cockpit glass avionics panel with 3 active multi-function displays
    /// (radar PPI scope, attitude director horizon, engine/weapons telemetry) and backlit switch rows.
    /// </summary>
    private static void GeneratePiranhaCockpitAvionicsPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double grain = (Hash2(x, y) % 7) - 3;
                // Matte dark charcoal cockpit bezel
                double r = 24 + grain;
                double g = 27 + grain;
                double b = 32 + grain;

                // 3 Glass MFDs across upper half (y = 56..296)
                int mfd = -1;
                int mx = 0, my = y - 56;
                if (y >= 56 && y < 296)
                {
                    if (x >= 26 && x < 166)       { mfd = 0; mx = x - 26; }
                    else if (x >= 186 && x < 326) { mfd = 1; mx = x - 186; }
                    else if (x >= 346 && x < 486) { mfd = 2; mx = x - 346; }
                }

                if (mfd >= 0)
                {
                    bool bezel = mx < 6 || mx > 133 || my < 6 || my > 233;
                    if (bezel)
                    {
                        r = 46; g = 50; b = 56;
                    }
                    else
                    {
                        // Deep glowing emerald-teal glass screen background
                        r = 10; g = 34; b = 28;
                        if (mfd == 0)
                        {
                            // Tactical Radar PPI scope with concentric rings & sweep wedge
                            double dx = mx - 70.0, dy = my - 120.0;
                            double rad = System.Math.Sqrt(dx * dx + dy * dy);
                            if (System.Math.Abs(rad - 24) < 1.6 || System.Math.Abs(rad - 48) < 1.6 || System.Math.Abs(dx) < 1.2 || System.Math.Abs(dy) < 1.2)
                            { r = 40; g = 225; b = 155; }
                            // Hostile radar blips
                            if ((mx - 54) * (mx - 54) + (my - 88) * (my - 88) < 20 || (mx - 94) * (mx - 94) + (my - 98) * (my - 98) < 20)
                            { r = 255; g = 188; b = 42; }
                        }
                        else if (mfd == 1)
                        {
                            // Artificial Horizon Attitude Director (cyan sky / amber ground + pitch ladder)
                            if (my < 120) { r = 16; g = 92; b = 138; }
                            else          { r = 92; g = 62; b = 24; }
                            if (System.Math.Abs(my - 120) < 2 || (my % 24 == 0 && mx > 34 && mx < 106))
                            { r = 82; g = 255; b = 168; }
                        }
                        else
                        {
                            // Engine & Weapons Telemetry Bar Graphs (4 Hound status + GAU-20 ammo)
                            int bar = (mx - 18) / 26;
                            int bx = (mx - 18) % 26;
                            if (bar >= 0 && bar < 4 && bx < 16 && my > 48 + bar * 18 && my < 210)
                            { r = 56; g = 228; b = 148; }
                            if (my >= 18 && my <= 36 && mx >= 18 && mx <= 122)
                            { r = 245; g = 178; b = 38; }
                        }
                    }
                }
                else if (y >= 332 && y <= 474 && x >= 32 && x <= 480)
                {
                    // Lower backlit tactical switch matrix & master-caution annunciator strip
                    int sx = (x - 32) % 32;
                    int sy = (y - 332) % 28;
                    if (sx >= 6 && sx <= 22 && sy >= 6 && sy <= 18)
                    {
                        int h2 = Hash2(x / 32, y / 28) % 10;
                        if (h2 < 2)      { r = 245; g = 164; b = 28; } // amber caution
                        else if (h2 < 6) { r = 48;  g = 216; b = 142; } // green active
                        else             { r = 52;  g = 62;  b = 70; }  // dark toggle
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Supersonic vectoring afterburner throat core texture: incandescent blue-white central Mach shock core,
    /// radial flameholder spraybars, fiery amber-orange outer combustion ring, and charred dark ceramic rim.
    /// </summary>
    private static void GeneratePiranhaAfterburnerGlowPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        double cx = w * 0.5, cy = h * 0.5;
        double maxR = w * 0.48;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double dx = (x - cx) / maxR;
                double dy = (y - cy) / maxR;
                double rad = System.Math.Sqrt(dx * dx + dy * dy);
                double ang = System.Math.Atan2(dy, dx);

                double r, g, b;
                if (rad > 1.0)
                {
                    r = 28; g = 30; b = 34;
                }
                else
                {
                    // Swirling afterburner flame turbulence + 12 radial spraybar flameholders
                    double flame = 0.88 + 0.12 * System.Math.Sin(ang * 12.0 + rad * 5.0);
                    double core = System.Math.Pow(System.Math.Max(0, 1.0 - rad), 0.72) * flame;

                    // Blue-white Mach diamond core -> brilliant gold-amber -> deep fiery orange rim
                    if (rad < 0.34)
                    {
                        double t = rad / 0.34;
                        r = 210 + 45 * t;
                        g = 235 + 15 * (1.0 - t);
                        b = 255 - 120 * t;
                    }
                    else
                    {
                        double t = (rad - 0.34) / 0.66;
                        r = 255 - 70 * t;
                        g = 225 * (1.0 - t * 0.78);
                        b = 135 * (1.0 - t * 0.94);
                    }

                    // Dark concentric flameholder rings & radial struts silhouetted against the afterburner!
                    bool ring = System.Math.Abs(rad - 0.42) < 0.022 || System.Math.Abs(rad - 0.74) < 0.024;
                    double strutPhase = System.Math.Abs(System.Math.Sin(ang * 6.0));
                    bool spoke = rad > 0.24 && rad < 0.94 && strutPhase < 0.045;
                    if (ring || spoke)
                    {
                        r *= 0.32; g *= 0.26; b *= 0.22;
                    }
                    else
                    {
                        r *= (0.72 + 0.38 * core);
                        g *= (0.72 + 0.38 * core);
                        b *= (0.72 + 0.38 * core);
                    }
                }
                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Generates Avenger-faction aerospace textures matching the F-16 Piranha palette for the modernized
    /// F-9 Valkyrie gull-wing tailfins (<c>valkyrie_tail_upper_sage.png</c> and <c>valkyrie_tail_lower_olive.png</c>).
    /// </summary>
    public static void GenerateValkyrieTailTextures(string texturesDirectory)
    {
        Directory.CreateDirectory(texturesDirectory);
        GenerateValkyrieTailSkinPng(Path.Combine(texturesDirectory, "valkyrie_tail_upper_sage.png"), 512, 512, upperSurface: true);
        GenerateValkyrieTailSkinPng(Path.Combine(texturesDirectory, "valkyrie_tail_lower_olive.png"), 512, 512, upperSurface: false);
    }

    private static void GenerateValkyrieTailSkinPng(string path, int w, int h, bool upperSurface)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double yNorm = y / (double)h; // 0 = tip (OpenGL V=1), 1 = root (OpenGL V=0)
            for (int x = 0; x < w; x++)
            {
                double xNorm = x / (double)w; // 0 = Leading Edge, 1 = Trailing Edge
                int px = x / 128;
                int py = y / 128;
                int lx = x % 128;
                int ly = y % 128;
                double delta = (Hash2(px + (upperSurface ? 11 : 53), py + (upperSurface ? 23 : 67)) % 13) - 6;
                double grain = (Hash2(x / 2, y / 4) % 7) - 3;

                // Base Avenger composite armor: sage-green upper surface, darker olive-drab ventral underside
                double r = (upperSurface ? 144 : 88) + delta + grain;
                double g = (upperSurface ? 162 : 106) + delta + grain;
                double b = (upperSurface ? 144 : 82) + delta + grain;

                // Subtle airflow streak darkening aft of chord panel seams
                double streak = ((Hash2(x / 3, py + (upperSurface ? 0 : 17)) % 100) < 16) ? -7.0 * (1.0 - lx / 128.0) : 0.0;
                r += streak; g += streak; b += streak;

                // Articulated rudder / elevon control surface zone (aft 28% chord, xNorm > 0.72)
                if (xNorm > 0.72)
                {
                    r = (upperSurface ? 112 : 70) + delta * 0.6 + grain;
                    g = (upperSurface ? 130 : 86) + delta * 0.6 + grain;
                    b = (upperSurface ? 110 : 66) + delta * 0.6 + grain;
                    if (xNorm < 0.736) { r -= 40; g -= 40; b -= 40; } // crisp actuator hinge gap
                }

                // Gull-bend structural rib seam around mid-span (yNorm ~ 0.56) where dihedral flattens into horizontal tip
                if (yNorm >= 0.545 && yNorm <= 0.575 && xNorm > 0.11)
                {
                    r -= 22; g -= 22; b -= 22;
                }

                // Avenger ochre-gold tactical squadron tip flash band (upper strong, lower subtle pinstripe repeat)
                double flashStart = upperSurface ? 0.11 : 0.12;
                double flashEnd = upperSurface ? 0.23 : 0.19;
                if (yNorm >= flashStart && yNorm <= flashEnd && xNorm > 0.11)
                {
                    if (yNorm < flashStart + 0.014 || yNorm > flashEnd - 0.014)
                    {
                        r = 52; g = 60; b = 48; // dark-olive pin-stripe border
                    }
                    else
                    {
                        r = (upperSurface ? 204 : 182) + grain;
                        g = (upperSurface ? 154 : 138) + grain;
                        b = (upperSurface ? 36 : 34) + grain;
                    }
                }
                else if (upperSurface && yNorm >= 0.27 && yNorm <= 0.34 && xNorm > 0.16 && xNorm < 0.68)
                {
                    // Secondary olive carrier-wing ID bar below tip flash
                    r = 78 + grain; g = 96 + grain; b = 72 + grain;
                }
                else if (!upperSurface && yNorm >= 0.38 && yNorm <= 0.45 && xNorm > 0.24 && xNorm < 0.64)
                {
                    // Underside hydraulic service hatch panel + subtle amber warning tick
                    if (lx < 4 || ly < 4) { r = 46; g = 52; b = 46; }
                    else if (yNorm <= 0.405 && xNorm < 0.34) { r = 186; g = 62; b = 38; }
                }

                // Supersonic dark gunmetal leading-edge erosion cuff (xNorm < 0.12)
                if (xNorm < 0.12)
                {
                    r = 60 + grain; g = 66 + grain; b = 72 + grain;
                    if (xNorm > 0.106) { r -= 26; g -= 26; b -= 26; }
                }

                // 128px composite panel seams & flush countersunk rivets
                if (lx < 2 || ly < 2) { r -= 30; g -= 30; b -= 30; }
                else if (lx == 2 || ly == 2) { r += 10; g += 10; b += 10; }
                else if ((lx == 9 && ly % 16 == 8) || (ly == 9 && lx % 16 == 8)) { r -= 18; g -= 18; b -= 18; }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Generates all 8 textures for the modernized F-9 Valkyrie hull, gull-wing main wings, cockpit avionics,
    /// internal wheel bays, and gen-5 variable-thrust closed-throat nozzles in the Avenger-faction Piranha palette.
    /// </summary>
    public static void GenerateValkyrieBodyTextures(string texturesDirectory)
    {
        Directory.CreateDirectory(texturesDirectory);
        GeneratePiranhaBodyArmorSagePng(Path.Combine(texturesDirectory, "valkyrie_body_armor_sage.png"), 1024, 1024);
        GeneratePiranhaBodyBellyOlivePng(Path.Combine(texturesDirectory, "valkyrie_body_belly_olive.png"), 1024, 1024);
        GeneratePiranhaCockpitAvionicsPng(Path.Combine(texturesDirectory, "valkyrie_cockpit_avionics.png"), 512, 512);
        GenerateValkyrieWingSkinPng(Path.Combine(texturesDirectory, "valkyrie_wing_upper_sage.png"), 512, 512, upperSurface: true);
        GenerateValkyrieWingSkinPng(Path.Combine(texturesDirectory, "valkyrie_wing_lower_olive.png"), 512, 512, upperSurface: false);
        GenerateValkyrieGearBayInteriorPng(Path.Combine(texturesDirectory, "valkyrie_gear_bay_interior.png"), 512, 512);
        GenerateValkyrieNozzleMetalPng(Path.Combine(texturesDirectory, "valkyrie_nozzle_metal.png"), 512, 512);
        GenerateValkyrieNozzleCoreGlowPng(Path.Combine(texturesDirectory, "valkyrie_nozzle_core_glow.png"), 512, 512);
    }

    private static void GenerateValkyrieWingSkinPng(string path, int w, int h, bool upperSurface)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double yNorm = y / (double)h; // 0 = wingtip (OpenGL V=1), 1 = root (OpenGL V=0)
            for (int x = 0; x < w; x++)
            {
                double xNorm = x / (double)w; // 0 = leading edge, 1 = trailing edge
                int px = x / 128;
                int py = y / 128;
                int lx = x % 128;
                int ly = y % 128;
                double delta = (Hash2(px + (upperSurface ? 31 : 79), py + (upperSurface ? 13 : 47)) % 13) - 6;
                double grain = (Hash2(x / 2, y / 4) % 7) - 3;

                double r = (upperSurface ? 142 : 86) + delta + grain;
                double g = (upperSurface ? 160 : 104) + delta + grain;
                double b = (upperSurface ? 142 : 80) + delta + grain;

                // Airflow grime streaks aft of chord seams
                double streak = ((Hash2(x / 3, py + (upperSurface ? 5 : 29)) % 100) < 16) ? -7.0 * (1.0 - lx / 128.0) : 0.0;
                r += streak; g += streak; b += streak;

                // Articulated aileron / flaperon trailing zone (xNorm > 0.74)
                if (xNorm > 0.74)
                {
                    r = (upperSurface ? 114 : 72) + delta * 0.6 + grain;
                    g = (upperSurface ? 132 : 88) + delta * 0.6 + grain;
                    b = (upperSurface ? 112 : 68) + delta * 0.6 + grain;
                    if (xNorm < 0.756) { r -= 40; g -= 40; b -= 40; }
                }

                // Gull-crest structural rib seam around yNorm ~ 0.64 (OpenGL V ~ 0.36)
                if (yNorm >= 0.625 && yNorm <= 0.652 && xNorm > 0.11)
                {
                    r -= 22; g -= 22; b -= 22;
                }

                // Avenger ochre-gold tactical wing flash stripe near outer gull elbow
                double fStart = upperSurface ? 0.22 : 0.23;
                double fEnd = upperSurface ? 0.34 : 0.30;
                if (yNorm >= fStart && yNorm <= fEnd && xNorm > 0.11)
                {
                    if (yNorm < fStart + 0.015 || yNorm > fEnd - 0.015)
                    {
                        r = 52; g = 60; b = 48;
                    }
                    else
                    {
                        r = (upperSurface ? 204 : 180) + grain;
                        g = (upperSurface ? 154 : 136) + grain;
                        b = (upperSurface ? 36 : 34) + grain;
                    }
                }
                else if (upperSurface && yNorm >= 0.42 && yNorm <= 0.50 && xNorm > 0.18 && xNorm < 0.66)
                {
                    // Dark olive tactical squadron wing bar
                    r = 76 + grain; g = 94 + grain; b = 70 + grain;
                }
                else if (!upperSurface && px is 1 or 2 && py >= 1 && py <= 2 && lx >= 26 && lx <= 102 && ly >= 26 && ly <= 102)
                {
                    // Underside ordnance/pylon service access hatch outline
                    if (lx is 26 or 27 or 101 or 102 || ly is 26 or 27 or 101 or 102) { r -= 26; g -= 26; b -= 26; }
                }

                // Dark gunmetal supersonic leading edge strip
                if (xNorm < 0.115)
                {
                    r = 60 + grain; g = 66 + grain; b = 72 + grain;
                    if (xNorm > 0.102) { r -= 26; g -= 26; b -= 26; }
                }

                // Panel joints & rivets
                if (lx < 2 || ly < 2) { r -= 30; g -= 30; b -= 30; }
                else if (lx == 2 || ly == 2) { r += 10; g += 10; b += 10; }
                else if ((lx == 9 && ly % 16 == 8) || (ly == 9 && lx % 16 == 8)) { r -= 18; g -= 18; b -= 18; }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateValkyrieGearBayInteriorPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double grain = (Hash2(x / 2, y / 2) % 7) - 3;
                // Chromate off-white / pale zinc aircraft bay primer
                double r = 216 + grain;
                double g = 218 + grain;
                double b = 198 + grain;

                // Transverse structural bulkheads every 64 px
                int rib = y % 64;
                if (rib < 6) { r -= 42; g -= 42; b -= 38; }
                else if (rib is >= 6 and < 10) { r -= 16; g -= 16; b -= 14; }

                // Longitudinal hydraulic manifolds (red/amber + bare steel conduit lines)
                if (x >= 112 && x <= 122) { r = 178 + grain; g = 52; b = 42; }
                else if (x >= 134 && x <= 142) { r = 196 + grain; g = 148; b = 38; }
                else if (x >= 364 && x <= 376) { r = 132 + grain; g = 138 + grain; b = 144 + grain; }

                // Lightened bay recesses between stringers
                int bayCell = x % 128;
                if (bayCell < 3 || bayCell > 124) { r -= 34; g -= 34; b -= 30; }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateValkyrieNozzleMetalPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double yNorm = y / (double)h; // 0 = exit rim, 1 = forward collar
            for (int x = 0; x < w; x++)
            {
                double xNorm = x / (double)w; // circumferential petal phase
                double grain = (Hash2(x, y / 2) % 7) - 3;
                double streak = (Hash2(x / 2, y / 10) % 9) - 4;

                // Stepped slate-gunmetal / tempered titanium exhaust plating
                double r = 74 + grain + streak * 0.6;
                double g = 78 + grain + streak * 0.5;
                double b = 86 + grain + streak * 0.4;

                // Subtle thermal heat tint toward nozzle exit rim
                if (yNorm < 0.35)
                {
                    double heat = (0.35 - yNorm) / 0.35;
                    r += 22 * heat; g += 8 * heat; b -= 10 * heat;
                }

                // 12 thrust-vectoring overlap petal seams around circumference + mechanical latch bands
                double petalPos = (xNorm * 12.0) % 1.0;
                if (petalPos < 0.06 || petalPos > 0.94)
                {
                    r -= 30; g -= 30; b -= 30;
                }
                else if (petalPos < 0.14)
                {
                    r += 14; g += 14; b += 16;
                }

                // Circumferential mechanical vector-ring joints
                if (System.Math.Abs(yNorm - 0.34) < 0.014 || System.Math.Abs(yNorm - 0.68) < 0.014)
                {
                    r -= 32; g -= 32; b -= 32;
                }
                else if (yNorm > 0.46 && yNorm < 0.56 && petalPos > 0.35 && petalPos < 0.65)
                {
                    // Mechanical actuator latch block highlight
                    r = 122 + grain; g = 128 + grain; b = 136 + grain;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateValkyrieNozzleCoreGlowPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        double cx = w * 0.5, cy = h * 0.5;
        double maxR = w * 0.49;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double dx = (x - cx) / maxR;
                double dy = (y - cy) / maxR;
                double rad = System.Math.Sqrt(dx * dx + dy * dy);
                double ang = System.Math.Atan2(dy, dx);

                double r, g, b;
                if (rad >= 0.96)
                {
                    r = 34; g = 24; b = 26;
                }
                else if (rad < 0.46)
                {
                    // Incandescent cream-white / warm pale gold inner thrust core (matching reference center glow)
                    double t = rad / 0.46;
                    r = 255;
                    g = 246 - 48 * t * t;
                    b = 205 - 110 * t;
                }
                else
                {
                    // Smooth glowing crimson-red / orange-red variable-thrust chamber surround
                    double t = (rad - 0.46) / 0.50;
                    double petalFacet = 0.90 + 0.10 * System.Math.Cos(ang * 12.0);
                    r = (242 - 115 * t * t) * petalFacet;
                    g = (118 * (1.0 - t * 0.85)) * petalFacet;
                    b = (48 * (1.0 - t * 0.90)) * petalFacet;

                    // Crisp subtle radial petal ribs on the inner crimson shroud
                    double segPhase = System.Math.Abs(System.Math.Sin(ang * 6.0));
                    if (rad > 0.52 && rad < 0.92 && segPhase < 0.035)
                    {
                        r *= 0.65; g *= 0.52; b *= 0.48;
                    }
                }
                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Generates 4 high-contrast textures for the modernized F-9 Valkyrie hero nuclear space torpedo
    /// (<c>apocalypse_body_plating.png</c>, <c>apocalypse_warhead_nose.png</c>, <c>apocalypse_fin_titanium.png</c>,
    /// and <c>apocalypse_nozzle_glow.png</c>).
    /// </summary>
    public static void GenerateValkyrieApocalypseTextures(string texturesDirectory)
    {
        Directory.CreateDirectory(texturesDirectory);
        GenerateApocalypseBodyPlatingPng(Path.Combine(texturesDirectory, "apocalypse_body_plating.png"), 1024, 512);
        GenerateApocalypseWarheadNosePng(Path.Combine(texturesDirectory, "apocalypse_warhead_nose.png"), 512, 512);
        GenerateApocalypseFinTitaniumPng(Path.Combine(texturesDirectory, "apocalypse_fin_titanium.png"), 512, 512);
        GenerateApocalypseNozzleGlowPng(Path.Combine(texturesDirectory, "apocalypse_nozzle_glow.png"), 512, 512);
    }

    private static void GenerateApocalypseBodyPlatingPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double yNorm = y / (double)h; // 0 = forward warhead shoulder (V=1), 1 = aft booster flange (V=0)
            for (int x = 0; x < w; x++)
            {
                double xNorm = x / (double)w;
                int px = x / 128;
                int py = y / 64;
                int lx = x % 128;
                int ly = y % 64;
                double delta = (Hash2(px + 29, py + 53) % 11) - 5;
                double grain = (Hash2(x / 2, y / 2) % 7) - 3;

                // Matte charcoal-graphite stealth warhead hull
                double r = 44 + delta + grain;
                double g = 48 + delta + grain;
                double b = 56 + delta + grain;

                // Procedurally drawn nuclear radiation trefoil emblems around warhead collar (4 copies, yNorm 0.08..0.22)
                if (yNorm >= 0.08 && yNorm <= 0.22)
                {
                    double cellX = ((xNorm * 4.0) % 1.0) - 0.5;
                    double cellY = (yNorm - 0.15) / 0.07; // normalized [-1..+1] vertically
                    double dist = System.Math.Sqrt(cellX * cellX * 3.2 + cellY * cellY);
                    if (dist < 0.72)
                    {
                        double ang = System.Math.Atan2(cellY, cellX * 1.8);
                        if (dist < 0.16)
                        {
                            r = 236; g = 182; b = 26; // center amber nucleus
                        }
                        else if (dist > 0.23 && dist < 0.62)
                        {
                            // 3 radial 60-deg trefoil blades
                            double deg = ((ang * 180.0 / System.Math.PI) + 360.0) % 120.0;
                            if (deg >= 28.0 && deg <= 88.0)
                            {
                                r = 236; g = 182; b = 26;
                            }
                        }
                    }
                }

                // Bold amber-yellow & black diagonal nuclear hazard chevron band (yNorm 0.24..0.34)
                if (yNorm >= 0.24 && yNorm <= 0.34)
                {
                    if (yNorm < 0.252 || yNorm > 0.328)
                    {
                        r = 24; g = 24; b = 26;
                    }
                    else
                    {
                        double chev = ((xNorm * 18.0 + (yNorm - 0.24) * 14.0) % 1.0);
                        if (chev < 0.52)
                        {
                            r = 238 + grain; g = 184 + grain; b = 24;
                        }
                        else
                        {
                            r = 22 + grain; g = 24 + grain; b = 28;
                        }
                    }
                }

                // High-yield armed crimson tactical band (yNorm 0.36..0.41)
                if (yNorm >= 0.36 && yNorm <= 0.41)
                {
                    r = 196 + grain; g = 40 + grain; b = 34;
                    if (yNorm < 0.368 || yNorm > 0.402) { r = 28; g = 26; b = 28; }
                }

                // Burnt-copper fusion booster induction band near aft section (yNorm 0.72..0.85)
                if (yNorm >= 0.72 && yNorm <= 0.85)
                {
                    r = 166 + grain; g = 96 + grain; b = 52;
                    if (yNorm < 0.732 || yNorm > 0.838) { r = 36; g = 34; b = 36; }
                }

                // Crisp panel joints & flush fasteners
                if (lx < 2 || ly < 2) { r -= 20; g -= 20; b -= 20; }
                else if (lx == 2 || ly == 2) { r += 8; g += 8; b += 8; }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateApocalypseWarheadNosePng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double yNorm = y / (double)h; // 0 = spike tip (V=1), 1 = collar base (V=0)
            for (int x = 0; x < w; x++)
            {
                double grain = (Hash2(x, y / 2) % 7) - 3;
                // Satin pearl-titanium ballistic ceramic nose shroud
                double r = 216 + grain;
                double g = 222 + grain;
                double b = 230 + grain;

                if (yNorm < 0.16)
                {
                    // Dark hardened armor-piercing tungsten nose tip
                    r = 56 + grain; g = 60 + grain; b = 68 + grain;
                    if (yNorm > 0.145) { r = 224; g = 172; b = 28; } // crisp gold sensor collar trim
                }
                else if (yNorm > 0.86)
                {
                    // Aft Titanium Collar Ring band
                    r = 110 + grain; g = 118 + grain; b = 128 + grain;
                    if (yNorm < 0.875) { r -= 32; g -= 32; b -= 32; }
                }
                else if ((y % 64) < 2 || (x % 128) < 2)
                {
                    r -= 24; g -= 24; b -= 24;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateApocalypseFinTitaniumPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double yNorm = y / (double)h; // 0 = fin tip (V=1), 1 = root (V=0)
            for (int x = 0; x < w; x++)
            {
                double xNorm = x / (double)w; // 0 = leading edge, 1 = trailing edge
                double grain = (Hash2(x / 2, y / 2) % 7) - 3;

                // Brushed dark titanium blade
                double r = 96 + grain;
                double g = 104 + grain;
                double b = 116 + grain;

                // Hazard-amber tactical fin tip stripe
                if (yNorm < 0.15)
                {
                    r = 228 + grain; g = 172 + grain; b = 26;
                    if (yNorm > 0.132) { r = 30; g = 32; b = 36; }
                }

                // Supersonic dark gunmetal leading edge cuff
                if (xNorm < 0.15)
                {
                    r = 48 + grain; g = 52 + grain; b = 58 + grain;
                    if (xNorm > 0.132) { r -= 18; g -= 18; b -= 18; }
                }

                if ((x % 128) < 2 || (y % 128) < 2) { r -= 24; g -= 24; b -= 24; }
                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateApocalypseNozzleGlowPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        double cx = w * 0.5, cy = h * 0.5;
        double maxR = w * 0.49;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double dx = (x - cx) / maxR;
                double dy = (y - cy) / maxR;
                double rad = System.Math.Sqrt(dx * dx + dy * dy);
                double ang = System.Math.Atan2(dy, dx);

                double r, g, b;
                if (rad >= 0.94)
                {
                    r = 26; g = 28; b = 34;
                }
                else if (rad < 0.42)
                {
                    // Incandescent blue-white fusion plasma core
                    double t = rad / 0.42;
                    r = 235 - 35 * t;
                    g = 248 - 16 * t;
                    b = 255;
                }
                else
                {
                    // Electric cyan-to-amber Cherenkov plasma ring with 12 vector-vane radial ribs
                    double t = (rad - 0.42) / 0.52;
                    double vane = 0.88 + 0.12 * System.Math.Cos(ang * 12.0);
                    r = (210 + 40 * t * (1.0 - t)) * vane;
                    g = (224 * (1.0 - 0.55 * t)) * vane;
                    b = (255 * (1.0 - 0.82 * t * t)) * vane;
                }
                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    public static void GenerateValkyrieIntakeAndGearTextures(string texturesDirectory)
    {
        Directory.CreateDirectory(texturesDirectory);
        GenerateValkyrieIntakeCowlPng(Path.Combine(texturesDirectory, "valkyrie_intake_cowl.png"), 512, 512);
        GenerateValkyrieIntakeLinerPng(Path.Combine(texturesDirectory, "valkyrie_intake_liner.png"), 512, 512);
        GeneratePiranhaTireTreadPng(Path.Combine(texturesDirectory, "valkyrie_tire_tread.png"), 512, 512);
    }

    private static void GenerateValkyrieIntakeCowlPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double vNorm = 1.0 - y / (double)h; // 1 = forward intake lip, 0 = aft fairing tail
            for (int x = 0; x < w; x++)
            {
                double uNorm = x / (double)w; // 0..1 around cowl perimeter
                int px = x / 64;
                int py = y / 64;
                int lx = x % 64;
                int ly = y % 64;
                double delta = (Hash2(px + 41, py + 73) % 11) - 5;
                double grain = (Hash2(x / 2, y / 2) % 7) - 3;

                // Avenger ventral olive-drab / sage panel tone matching Valkyrie_Body belly
                double r = 74 + delta + grain;
                double g = 90 + delta + grain;
                double b = 68 + delta + grain;

                // Crisp panel joints & flush rivets
                if (lx < 2 || ly < 2)
                {
                    r -= 22; g -= 22; b -= 20;
                }
                else if (lx == 2 || ly == 2)
                {
                    r += 7; g += 8; b += 7;
                }
                if ((lx == 8 || lx == 56) && (ly % 16) == 8)
                {
                    r -= 14; g -= 14; b -= 12;
                }

                // Subtle airflow grime streaking aft from panel seams
                double streak = ((Hash2(x / 3, py + 19) % 100) < 18) ? -8.0 * (1.0 - ly / 64.0) : 0.0;
                r += streak; g += streak; b += streak;

                // Leading-edge ochre warning trim band right aft of titanium lip
                if (vNorm > 0.88)
                {
                    r = 186 + grain; g = 136 + grain; b = 34;
                    if (vNorm < 0.896) { r = 24; g = 26; b = 28; }
                }

                // Intake-hazard warning triangles on upper port/starboard flanks (uNorm ~ 0.16 & 0.84, vNorm 0.72..0.82)
                if (vNorm >= 0.72 && vNorm <= 0.82)
                {
                    foreach (double cu in new[] { 0.16, 0.84 })
                    {
                        double du = System.Math.Abs(uNorm - cu);
                        double tv = (vNorm - 0.72) / 0.10; // 0..1
                        if (du < 0.045 * (1.0 - tv * 0.8))
                        {
                            r = 198 + grain; g = 42 + grain; b = 34;
                        }
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateValkyrieIntakeLinerPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double vNorm = 1.0 - y / (double)h; // 1 = bright lip entrance, 0 = dark compressor throat
            for (int x = 0; x < w; x++)
            {
                double grain = (Hash2(x / 2, y / 2) % 7) - 3;
                double shade = 0.28 + 0.72 * System.Math.Pow(vNorm, 0.85);
                double baseVal = 158 * shade + grain;

                double r = baseVal;
                double g = baseVal + 2 * shade;
                double b = baseVal + 6 * shade;

                // Circumferential acoustic liner rib seams
                int ly = y % 40;
                if (ly < 3)
                {
                    r -= 24 * shade; g -= 24 * shade; b -= 24 * shade;
                }
                else if (ly == 3)
                {
                    r += 8 * shade; g += 8 * shade; b += 8 * shade;
                }
                if ((x % 64) < 2)
                {
                    r -= 14 * shade; g -= 14 * shade; b -= 14 * shade;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateAtlasFlightDeckPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)h;
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)w;
                double grain = (Hash2(x, y) % 13) - 6;
                double panel = (Hash2(x / 64, y / 64) % 11) - 5;

                // Weathered gunmetal carrier flight deck
                double r = 48 + grain + panel;
                double g = 52 + grain + panel;
                double b = 58 + grain + panel;

                // Steel deck plate seams
                if ((x % 64) < 2 || (y % 64) < 2)
                {
                    r -= 16; g -= 16; b -= 16;
                }

                // Subtle thruster/landing skid marks along twin catapult lanes (u ~ 0.30 & 0.70)
                double skidL = System.Math.Exp(-System.Math.Pow((u - 0.30) / 0.08, 2.0));
                double skidR = System.Math.Exp(-System.Math.Pow((u - 0.70) / 0.08, 2.0));
                double skid = System.Math.Max(skidL, skidR) * 12.0;
                r -= skid; g -= skid; b -= skid;

                // Outer amber/yellow hazard border stripes
                if (u < 0.06 || u > 0.94)
                {
                    bool stripe = (((x + y) / 18) % 2) == 0;
                    r = stripe ? 204 : 30;
                    g = stripe ? 152 : 32;
                    b = stripe ? 34 : 36;
                }
                else if (System.Math.Abs(u - 0.50) < 0.014 && ((y / 28) % 2 == 0))
                {
                    // Centerline yellow dashed deck divider
                    r = 212; g = 164; b = 42;
                }
                else
                {
                    // Twin cyan electromagnetic catapult rails + launch chevrons
                    bool catRail = System.Math.Abs(u - 0.30) < 0.014 || System.Math.Abs(u - 0.70) < 0.014;
                    double laneDist = System.Math.Min(System.Math.Abs(u - 0.30), System.Math.Abs(u - 0.70));
                    double chevPhase = (v * 6.0 - laneDist * 4.0);
                    bool chevron = laneDist < 0.11 && laneDist > 0.024 && (chevPhase - System.Math.Floor(chevPhase)) < 0.16;
                    if (catRail)
                    {
                        r = 56; g = 218; b = 248;
                    }
                    else if (chevron)
                    {
                        r = 205; g = 160; b = 44;
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateAtlasHangarDoorPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)h;
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)w;
                double grain = (Hash2(x / 2, y) % 9) - 4;
                double panel = (Hash2(x / 64, y / 64) % 13) - 6;

                // Dark military olive armored blast-door plating
                double r = 74 + grain + panel;
                double g = 92 + grain + panel;
                double b = 70 + grain + panel;

                // Corrugated horizontal blast ribs
                int ribY = y % 64;
                if (ribY < 5) { r -= 22; g -= 22; b -= 22; }
                else if (ribY is >= 5 and <= 10) { r += 12; g += 12; b += 12; }

                // Vertical armored panel seams & corner bolts
                int lx = x % 128;
                if (lx < 3 || lx > 125) { r -= 20; g -= 20; b -= 20; }
                bool bolt = (lx is >= 10 and <= 14 || lx is >= 114 and <= 118) && (ribY is >= 18 and <= 22 || ribY is >= 50 and <= 54);
                if (bolt) { r += 26; g += 26; b += 26; }

                // Amber/black leading-edge hazard stripe at front lip (v > 0.88)
                if (v > 0.88)
                {
                    bool stripe = (((x + y) / 20) % 2) == 0;
                    r = stripe ? 204 : 28;
                    g = stripe ? 152 : 30;
                    b = stripe ? 34 : 34;
                }
                else if (v is > 0.14 and < 0.22 && u is > 0.20 and < 0.80 && ((x / 24) % 2 == 0))
                {
                    // Stencil naval hangar marking dashes
                    r = 188; g = 196; b = 182;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateAtlasSquadronRoundelPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)h;
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)w;
                double grain = (Hash2(x / 3, y) % 9) - 4;
                double r = 146 + grain;
                double g = 164 + grain;
                double b = 146 + grain;

                // Subtle sage hull panel seams
                if ((x % 128) < 2 || (y % 128) < 2)
                {
                    r -= 20; g -= 20; b -= 20;
                }

                // Crisp royal-blue circular squadron ring emblem matching reference bow marking
                double dx = u - 0.5;
                double dy = v - 0.5;
                double dist = System.Math.Sqrt(dx * dx + dy * dy);
                if (dist is >= 0.21 and <= 0.34)
                {
                    r = 36 + grain * 0.5;
                    g = 72 + grain * 0.5;
                    b = 186 + grain * 0.5;
                }
                else if (dist is >= 0.34 and <= 0.365 || dist is >= 0.185 and <= 0.21)
                {
                    r = 212 + grain * 0.4;
                    g = 220 + grain * 0.4;
                    b = 212 + grain * 0.4;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    public static void GenerateLandscapeTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        GenerateRunwayAsphaltPng(Path.Combine(texturesDir, "env_runway_asphalt.png"), 1024, 1024);
        GenerateCanyonRockPng(Path.Combine(texturesDir, "env_canyon_rock.png"), 1024, 1024);
        GenerateValleyTerrainPng(Path.Combine(texturesDir, "env_valley_terrain.png"), 1024, 1024);
        GenerateAlpineSnowPng(Path.Combine(texturesDir, "env_alpine_snow.png"), 512, 512);
    }

    /// <summary>
    /// Military airfield asphalt runway texture (U = width across runway 0..1, V = repeating along runway).
    /// Features weathered dark tarmac aggregate, crisp white centerline dashes, edge sidelines,
    /// yellow shoulder chevrons, and subtle rubber tire touchdown skid marks.
    /// </summary>
    private static void GenerateRunwayAsphaltPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)h;
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)w;
                double grain = (Hash2(x, y) % 19) - 9;
                double coarse = (Hash2(x / 4, y / 4) % 11) - 5;

                // Weathered dark charcoal asphalt concrete
                double r = 54 + grain + coarse;
                double g = 56 + grain + coarse;
                double b = 60 + grain + coarse;

                // Subtle twin dark rubber tire wear tracks near runway center (u ~ 0.36..0.44 & 0.56..0.64)
                double track = System.Math.Exp(-System.Math.Pow((System.Math.Abs(u - 0.5) - 0.10) / 0.055, 2.0));
                r -= track * 16.0; g -= track * 16.0; b -= track * 16.0;

                // Concrete expansion joint seams every 256px along length
                if ((y % 256) < 3) { r -= 18; g -= 18; b -= 18; }

                // Solid crisp white outer runway boundary lines (u = 0.075..0.095 & 0.905..0.925)
                bool edgeStripe = (u >= 0.075 && u <= 0.095) || (u >= 0.905 && u <= 0.925);
                // Dashed white runway centerline (u = 0.486..0.514, dashed 60% on / 40% off)
                bool centerDash = System.Math.Abs(u - 0.5) < 0.015 && ((y % 256) < 156);
                // Touchdown zone twin aiming blocks (v = 0.08..0.20)
                bool aimBars = (v >= 0.06 && v <= 0.18) && ((u >= 0.24 && u <= 0.32) || (u >= 0.68 && u <= 0.76));

                if (edgeStripe || centerDash || aimBars)
                {
                    double paintWear = (Hash2(x / 2, y / 2) % 16);
                    r = 228 - paintWear;
                    g = 228 - paintWear;
                    b = 222 - paintWear;
                }
                else if (u < 0.055 || u > 0.945)
                {
                    // Shoulder blast zone with angled tactical ochre-yellow chevrons
                    r = 46 + grain * 0.7; g = 48 + grain * 0.7; b = 46 + grain * 0.7;
                    double diag = ((x + y) % 128) / 128.0;
                    if (diag < 0.18 && (u > 0.015 && u < 0.985))
                    {
                        r = 196; g = 152; b = 38;
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Stratified sandstone, terracotta ochre, and dark granite canyon cliff rock texture.
    /// </summary>
    private static void GenerateCanyonRockPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)h;
            // Sedimentary geological strata bands
            double strata = System.Math.Sin(v * 34.0) * 14.0 + System.Math.Sin(v * 92.0) * 7.0 + System.Math.Cos(v * 15.0) * 18.0;
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)w;
                double warp = System.Math.Sin(u * 12.56 + v * 6.28) * 6.0;
                double fine = (Hash2(x / 2, y / 2) % 21) - 10;
                double crack = ((Hash2(x / 6, y / 18) % 100) < 7) ? -28.0 : 0.0;

                // Warm red-ochre & weathered desert granite cliffs
                double r = 138 + strata * 1.15 + warp + fine + crack;
                double g = 96  + strata * 0.80 + warp * 0.6 + fine + crack;
                double b = 70  + strata * 0.55 + fine * 0.8 + crack;

                // Occasional dark iron-rich basalt band
                if (System.Math.Sin(v * 18.0 + u * 2.0) > 0.72)
                {
                    r *= 0.68; g *= 0.70; b *= 0.74;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Highland valley arid sage-grass, dusty gravel, and rocky earth terrain texture.
    /// </summary>
    private static void GenerateValleyTerrainPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double n1 = ((Hash2(x / 16, y / 16) % 100) / 100.0);
                double n2 = ((Hash2(x / 4, y / 4) % 100) / 100.0);
                double fine = (Hash2(x, y) % 15) - 7;

                // Blend dusty desert earth with dry highland sagebrush patches
                double grassMask = System.Math.Clamp((n1 * 0.65 + n2 * 0.35 - 0.35) * 2.2, 0.0, 1.0);
                double r = (128 * (1.0 - grassMask) + 86 * grassMask) + fine;
                double g = (108 * (1.0 - grassMask) + 102 * grassMask) + fine;
                double b = (82  * (1.0 - grassMask) + 70 * grassMask) + fine;

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Sunlit alpine mountain snow &amp; windswept dark slate granite ridge texture.
    /// </summary>
    private static void GenerateAlpineSnowPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double n1 = (Hash2(x / 12, y / 12) % 100) / 100.0;
                double fine = (Hash2(x / 2, y / 2) % 15) - 7;
                bool rockStreak = n1 < 0.24;

                double r = rockStreak ? 96 + fine : 228 + fine * 0.6;
                double g = rockStreak ? 100 + fine : 234 + fine * 0.6;
                double b = rockStreak ? 108 + fine : 244 + fine * 0.5;
                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static int Hash2(int x, int y)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263;
            h = (h ^ (h >> 13)) * 1274126177;
            return (h ^ (h >> 16)) & 0x7FFFFFFF;
        }
    }

    private static void SetPixel(byte[] rgba, int w, int x, int y, double r, double g, double b, byte a)
    {
        int i = (y * w + x) * 4;
        rgba[i] = (byte)System.Math.Clamp((int)r, 0, 255);
        rgba[i + 1] = (byte)System.Math.Clamp((int)g, 0, 255);
        rgba[i + 2] = (byte)System.Math.Clamp((int)b, 0, 255);
        rgba[i + 3] = a;
    }

    // =========================================================================
    // PARTISAN AA VEHICLE (MWDA) — URBAN SPLINTER CAMO & HEAVY ORDNANCE TEXTURES
    // =========================================================================

    /// <summary>
    /// Generates 5 high-resolution (512x512) procedural PNG textures for the modernized
    /// Partisan AA Vehicle quad-autocannon gun pods: 3 distinct urban splinter camouflage
    /// armor zones (Urban Slate-Blue receiver, Urban Concrete upper cowl, Urban Charcoal
    /// aft ammo bustle), machined heat-blued heavy cannon steel, and hydraulic/mech detail.
    /// </summary>
    public static int GeneratePartisanGunTextures(string texturesDirectory)
    {
        Directory.CreateDirectory(texturesDirectory);
        GenerateUrbanCamoArmorPng(
            Path.Combine(texturesDirectory, "partisan_camo_urban_slate.png"), 512, 512,
            c0: (68, 92, 116),   // Cool Urban Steel-Blue base (distinct center receiver zone!)
            c1: (40, 58, 78),    // Deep Storm Navy splinter
            c2: (126, 142, 156), // Cool Pale Slate splinter
            c3: (30, 38, 48),    // Tactical Charcoal splinter
            seed: 411, includeHazardBand: true, includeLouvers: false);

        GenerateUrbanCamoArmorPng(
            Path.Combine(texturesDirectory, "partisan_camo_urban_concrete.png"), 512, 512,
            c0: (148, 154, 158), // Matte Weathered Urban Concrete base (distinct light armor zone!)
            c1: (102, 110, 118), // Medium Urban Slate splinter
            c2: (176, 181, 185), // Pale Ash Concrete splinter
            c3: (64, 70, 76),    // Dark Basalt splinter
            seed: 523, includeHazardBand: false, includeLouvers: false);

        GenerateUrbanCamoArmorPng(
            Path.Combine(texturesDirectory, "partisan_camo_urban_charcoal.png"), 512, 512,
            c0: (48, 52, 58),    // Dark Urban Charcoal / Basalt base (distinct aft bustle zone!)
            c1: (74, 80, 88),    // Weathered Steel-Gray splinter
            c2: (32, 36, 42),    // Night Basalt splinter
            c3: (92, 98, 106),   // Subtle Concrete-Ash splinter accent
            seed: 637, includeHazardBand: false, includeLouvers: true);

        GeneratePartisanCannonSteelPng(Path.Combine(texturesDirectory, "partisan_cannon_steel.png"), 512, 512);
        GeneratePartisanGunMechDetailPng(Path.Combine(texturesDirectory, "partisan_gun_mech_detail.png"), 512, 512);
        return 5;
    }

    /// <summary>
    /// Generates 3 additional high-resolution (512x512) procedural PNG textures for the modernized
    /// Partisan AA Vehicle rotating turret &amp; independent 2-axis AA radar mini-turret (while also
    /// ensuring the shared Partisan urban-camo base textures exist).
    /// </summary>
    public static int GeneratePartisanTurretTextures(string texturesDirectory)
    {
        GeneratePartisanGunTextures(texturesDirectory);

        // Distinct Warm Urban Khaki-Olive / Tactical Field-Gray splinter camo (replaces LEGO tan/dark-gray midsection!)
        GenerateUrbanCamoArmorPng(
            Path.Combine(texturesDirectory, "partisan_camo_urban_olive.png"), 512, 512,
            c0: (108, 110, 96),  // Urban Olive-Khaki Gray base
            c1: (74, 78, 68),    // Tactical Field Olive splinter
            c2: (146, 148, 138), // Pale Limestone Gray splinter
            c3: (48, 52, 48),    // Dark Basalt-Olive splinter
            seed: 743, includeHazardBand: false, includeLouvers: false);

        GeneratePartisanRadarFacePng(Path.Combine(texturesDirectory, "partisan_radar_face.png"), 512, 512);
        GeneratePartisanTurretAftPanelPng(Path.Combine(texturesDirectory, "partisan_turret_aft_panel.png"), 512, 512);
        return 3;
    }

    /// <summary>
    /// Generates 3 additional high-resolution (512x512) procedural PNG textures for the modernized
    /// Partisan AA Vehicle 6x6 armored chassis: realistic heavy military off-road V-chevron tire
    /// tread rubber, bolted planetary-hub wheel rim, and armored radiator/exhaust louver grille.
    /// </summary>
    public static int GeneratePartisanChassisTextures(string texturesDirectory)
    {
        GeneratePartisanTurretTextures(texturesDirectory);
        GeneratePartisanHeavyTireTreadPng(Path.Combine(texturesDirectory, "partisan_heavy_tire_tread.png"), 512, 512);
        GeneratePartisanWheelHubPng(Path.Combine(texturesDirectory, "partisan_wheel_hub.png"), 512, 512);
        GeneratePartisanChassisGrillePng(Path.Combine(texturesDirectory, "partisan_chassis_grille.png"), 512, 512);
        return 3;
    }

    /// <summary>
    /// Realistic heavy military off-road vulcanized rubber tire tread:
    /// alternating V-chevron tread lugs, shoulder bite ribs, siping micro-grooves,
    /// subtle dusty earth accumulation in recessed tread channels, and matte rubber grain.
    /// </summary>
    private static void GeneratePartisanHeavyTireTreadPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)h; // across tire width (0 = inner sidewall, 0.5 = crown center, 1 = outer sidewall)
            double distCtr = System.Math.Abs(v - 0.5);
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)w; // around tire circumference
                double grain = (Hash2(x, y) % 11) - 5;
                double micro = (Fbm2(u * 32.0, v * 24.0, 911) - 0.5) * 14.0;

                // Dark matte vulcanized military tire rubber base
                double r = 34 + grain * 0.55 + micro * 0.45;
                double g = 35 + grain * 0.55 + micro * 0.45;
                double b = 37 + grain * 0.55 + micro * 0.45;

                if (distCtr < 0.36)
                {
                    // Main tread crown: staggered angled V-chevron lugs!
                    double sideSign = v < 0.5 ? -1.0 : 1.0;
                    double phase = (u * 12.0 + distCtr * 2.15 + (sideSign > 0 ? 0.5 : 0.0));
                    double cell = phase - System.Math.Floor(phase);
                    bool centerGroove = distCtr < 0.028;
                    bool onLug = !centerGroove && cell >= 0.22 && cell <= 0.80;

                    if (onLug)
                    {
                        // Raised matte vulcanized rubber lug block with subtle top scuffing & siping cut
                        double scuff = (Fbm2(u * 18.0, v * 18.0, 947) - 0.5) * 12.0;
                        r = 46 + grain * 0.5 + scuff;
                        g = 47 + grain * 0.5 + scuff;
                        b = 49 + grain * 0.5 + scuff;
                        // Thin traction sipe cut across middle of lug
                        if (cell > 0.49 && cell < 0.53) { r *= 0.55; g *= 0.55; b *= 0.58; }
                        // Crisp beveled lug edge highlight
                        else if (cell < 0.26 || cell > 0.76) { r += 10; g += 10; b += 10; }
                    }
                    else
                    {
                        // Deep mud-clearing tread trough with subtle dusty olive-tan proving-ground dirt!
                        double dust = System.Math.Clamp(Fbm2(u * 22.0, v * 14.0, 977), 0.0, 1.0);
                        r = 22 + dust * 28.0 + grain * 0.4;
                        g = 22 + dust * 25.0 + grain * 0.4;
                        b = 21 + dust * 19.0 + grain * 0.4;
                    }
                }
                else
                {
                    // Sidewall region: radial armor protector ribs + concentric sidewall scuff ring
                    double ribPhase = (u * 24.0) - System.Math.Floor(u * 24.0);
                    if (distCtr < 0.43 && ribPhase < 0.46)
                    {
                        r = 44 + grain * 0.5; g = 45 + grain * 0.5; b = 47 + grain * 0.5;
                    }
                    else if (distCtr > 0.45 && distCtr < 0.475)
                    {
                        r += 12; g += 12; b += 12; // Molded sidewall curb-guard rib
                    }
                    else
                    {
                        r = 28 + grain * 0.5 + micro * 0.35;
                        g = 29 + grain * 0.5 + micro * 0.35;
                        b = 31 + grain * 0.5 + micro * 0.35;
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Heavy armored 6x6 military wheel rim &amp; planetary reduction hub texture:
    /// matte urban-olive/gunmetal dish, 16-bolt beadlock ring, 8 recessed lug nuts,
    /// CTIS valve guard ring, and subtle brake-dust weathering.
    /// </summary>
    private static void GeneratePartisanWheelHubPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double dy = (y / (double)h - 0.5) * 2.0;
            for (int x = 0; x < w; x++)
            {
                double dx = (x / (double)w - 0.5) * 2.0;
                double rad = System.Math.Sqrt(dx * dx + dy * dy);
                double ang = System.Math.Atan2(dy, dx);
                double grain = (Hash2(x, y) % 9) - 4;
                double dust = (Fbm2(dx * 5.0 + 3.0, dy * 5.0 + 3.0, 1021) - 0.5) * 14.0;

                // Weathered dark tactical steel-olive wheel rim base
                double r = 68 + grain * 0.6 + dust * 0.6;
                double g = 72 + grain * 0.6 + dust * 0.6;
                double b = 70 + grain * 0.6 + dust * 0.5;

                // Outer beadlock steel clamping ring (rad = 0.80..0.98)
                if (rad >= 0.80 && rad <= 0.98)
                {
                    r = 52 + grain * 0.5; g = 56 + grain * 0.5; b = 62 + grain * 0.5;
                    if (System.Math.Abs(rad - 0.80) < 0.025 || System.Math.Abs(rad - 0.96) < 0.025) { r *= 0.45; g *= 0.45; b *= 0.48; }
                    // 16 beadlock bolts around ring
                    double bPhase = ((ang + System.Math.PI) / (2.0 * System.Math.PI)) * 16.0;
                    double bCell = System.Math.Abs(bPhase - System.Math.Round(bPhase));
                    if (bCell < 0.14 && System.Math.Abs(rad - 0.89) < 0.045) { r = 165; g = 168; b = 174; }
                }
                // 6 armored cooling cutouts in mid wheel dish (rad = 0.52..0.72)
                else if (rad >= 0.52 && rad <= 0.72)
                {
                    double slotPhase = ((ang + System.Math.PI) / (2.0 * System.Math.PI)) * 6.0;
                    double slotCell = System.Math.Abs(slotPhase - System.Math.Round(slotPhase));
                    if (slotCell < 0.22)
                    {
                        r = 22 + grain * 0.3; g = 24 + grain * 0.3; b = 27 + grain * 0.3;
                    }
                    else if (slotCell < 0.27)
                    {
                        r += 24; g += 24; b += 26; // Machined slot bevel
                    }
                }
                // Central planetary reduction hubcap & 8 heavy lug nuts (rad < 0.42)
                else if (rad < 0.42)
                {
                    r = 46 + grain * 0.5; g = 50 + grain * 0.5; b = 56 + grain * 0.5;
                    if (System.Math.Abs(rad - 0.40) < 0.025) { r = 136; g = 104; b = 64; } // Bronze CTIS ring
                    double lugPhase = ((ang + System.Math.PI) / (2.0 * System.Math.PI)) * 8.0;
                    double lugCell = System.Math.Abs(lugPhase - System.Math.Round(lugPhase));
                    if (lugCell < 0.16 && System.Math.Abs(rad - 0.28) < 0.05) { r = 178; g = 182; b = 188; }
                    if (rad < 0.16) { r = 34 + grain * 0.4; g = 38 + grain * 0.4; b = 42 + grain * 0.4; }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Armored radiator louver grille &amp; engine-bay exhaust deck grate texture for the Partisan chassis.
    /// </summary>
    private static void GeneratePartisanChassisGrillePng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double grain = (Hash2(x / 2, y) % 9) - 4;
                double soot = Fbm2(x / 85.0, y / 85.0, 1103) * 18.0;
                bool border = x < 14 || x >= w - 14 || y < 14 || y >= h - 14;
                double r, g, b;
                if (border)
                {
                    r = 62 + grain; g = 66 + grain; b = 70 + grain;
                    if (x is 12 or 13 || x == w - 15 || y is 12 or 13 || y == h - 15) { r *= 0.45; g *= 0.45; b *= 0.48; }
                }
                else
                {
                    int slat = y % 18;
                    int rib = x % 64;
                    if (rib < 6)
                    {
                        r = 74 + grain; g = 78 + grain; b = 84 + grain; // Vertical armored support bar
                    }
                    else if (slat < 7)
                    {
                        r = 14; g = 16; b = 19; // Deep dark radiator cavity
                    }
                    else if (slat == 7 || slat == 8)
                    {
                        r = 116 - soot * 0.5; g = 120 - soot * 0.5; b = 124 - soot * 0.5; // Machined louver edge
                    }
                    else
                    {
                        r = 56 - soot + grain * 0.5; g = 60 - soot + grain * 0.5; b = 64 - soot + grain * 0.5;
                    }
                }
                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Active Phased-Array (AESA) AA Acquisition &amp; Fire-Control Radar Face:
    /// metallic hexagonal T/R emitter cell matrix, segmented dielectric radome seams,
    /// calibration target ring, and glowing golden-amber central waveguide emitter bars.
    /// </summary>
    private static void GeneratePartisanRadarFacePng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)h;
            double dy = v - 0.5;
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)w;
                double dx = u - 0.5;
                double dist = System.Math.Sqrt(dx * dx * 1.45 + dy * dy * 1.45);
                double grain = (Hash2(x / 2, y / 2) % 7) - 3;

                // Subtle hexagonal / staggered AESA T/R module grid
                int cellH = 16, cellW = 16;
                int row = y / cellH;
                int lx = (x + (row % 2) * 8) % cellW;
                int ly = y % cellH;
                bool cellBorder = lx == 0 || ly == 0 || lx == 15;

                // Brushed dielectric radar-gray radome face with subtle concentric gain shading
                double radShade = 1.0 - 0.16 * System.Math.Clamp(dist * 1.3, 0.0, 1.0);
                double r = (138 + grain) * radShade;
                double g = (146 + grain) * radShade;
                double b = (154 + grain) * radShade;

                if (cellBorder) { r *= 0.80; g *= 0.82; b *= 0.84; }
                else if (lx == 8 && ly == 8) { r += 18; g += 20; b += 22; } // T/R emitter pin glint

                // Structural quadrant panel seams & recessed mounting flange frame
                bool frame = x < 18 || x >= w - 18 || y < 22 || y >= h - 22;
                if (frame)
                {
                    r = 62 + grain; g = 68 + grain; b = 76 + grain;
                    if (x is 16 or 17 || x == w - 19 || y is 20 or 21 || y == h - 23) { r *= 0.45; g *= 0.45; b *= 0.48; }
                    if ((x % 48) is >= 22 and <= 26 && (y is >= 8 and <= 12 || y >= h - 13 && y <= h - 9))
                    { r += 36; g += 36; b += 38; } // perimeter bolts
                }
                else
                {
                    // Horizontal & vertical radome sub-panel joints
                    if (System.Math.Abs(y - h / 2) <= 2 || System.Math.Abs(x - w / 3) <= 1 || System.Math.Abs(x - (2 * w) / 3) <= 1)
                    {
                        r *= 0.48; g *= 0.50; b *= 0.54;
                    }

                    // Calibration crosshair & thin gold-amber phased-array focus ring (honoring original radar ring!)
                    double ringDist = System.Math.Abs(dist - 0.30);
                    if (ringDist < 0.011)
                    {
                        r = 212; g = 166; b = 46;
                    }
                    else if (ringDist < 0.018)
                    {
                        r *= 0.58; g *= 0.60; b *= 0.64;
                    }

                    // Iconic 4 Central Golden-Amber Active Phased-Array Emitter Bars (upgraded from original yellow bars!)
                    if (y >= h / 2 - 42 && y <= h / 2 + 42)
                    {
                        for (int bar = 0; bar < 4; bar++)
                        {
                            int bx0 = w / 2 - 64 + bar * 36;
                            int bx1 = bx0 + 20;
                            if (x >= bx0 && x <= bx1)
                            {
                                bool inner = x >= bx0 + 3 && x <= bx1 - 3 && y >= h / 2 - 36 && y <= h / 2 + 36;
                                if (inner)
                                {
                                    r = 236; g = 182; b = 44;
                                }
                                else
                                {
                                    r = 40; g = 44; b = 50; // Dark emitter bezel
                                }
                            }
                        }
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Twin-Bay Aft Turret Ammunition-Loader &amp; Fire-Control Electronics Panel:
    /// honors the iconic dual rear mechanical/computer bay doors on the original Partisan turret
    /// with louvered heat exchangers, rotary drum access hatches, gauges, hazard trim &amp; status LEDs.
    /// </summary>
    private static void GeneratePartisanTurretAftPanelPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                // Mirror two symmetric bays side-by-side (left bay x=0..255, right bay x=256..511)
                int lx = x % 256;
                int ly = y;
                double grain = (Hash2(x / 2, y) % 9) - 4;

                // Heavy urban olive-slate armored bulkhead frame
                double r = 92 + grain * 0.7;
                double g = 96 + grain * 0.7;
                double b = 94 + grain * 0.7;

                bool outerSeam = lx < 10 || lx >= 246 || ly < 12 || ly >= 500;
                if (outerSeam)
                {
                    r = 46 + grain * 0.5; g = 50 + grain * 0.5; b = 54 + grain * 0.5;
                    if (lx is 9 or 246 || ly is 11 or 500) { r *= 0.45; g *= 0.45; b *= 0.48; }
                }
                else
                {
                    // Upper recessed diagnostic viewport / exhaust intake hood (ly = 30..108)
                    if (lx >= 28 && lx <= 228 && ly >= 30 && ly <= 112)
                    {
                        if (lx < 34 || lx > 222 || ly < 36 || ly > 106) { r = 24; g = 27; b = 32; }
                        else if (ly >= 44 && ly <= 96 && lx >= 44 && lx <= 186)
                        {
                            // Slatted heat-exchanger grille
                            int sl = ly % 10;
                            if (sl < 4) { r = 16; g = 18; b = 22; }
                            else { r = 64 + grain; g = 68 + grain; b = 74 + grain; }
                        }
                        else if (lx >= 196 && lx <= 214)
                        {
                            // Vertical diagnostic LED status column (amber/red/green!)
                            if (ly >= 46 && ly <= 62) { r = 224; g = 52; b = 38; }
                            else if (ly >= 68 && ly <= 84) { r = 232; g = 172; b = 38; }
                            else if (ly >= 88 && ly <= 100) { r = 56; g = 212; b = 112; }
                            else { r = 22; g = 25; b = 30; }
                        }
                        else { r = 38; g = 42; b = 48; }
                    }
                    // Center armored heat-sink fin array & cooling conduits (ly = 132..268)
                    else if (lx >= 26 && lx <= 230 && ly >= 132 && ly <= 268)
                    {
                        bool inCenterVent = lx >= 64 && lx <= 192 && ly >= 144 && ly <= 254;
                        if (inCenterVent)
                        {
                            int fin = lx % 12;
                            if (fin < 5) { r = 20; g = 23; b = 28; }
                            else if (fin == 5) { r = 128; g = 134; b = 142; }
                            else { r = 66 + grain; g = 70 + grain; b = 76 + grain; }
                            // Center amber thermal breaker LED
                            if (lx >= 120 && lx <= 136 && ly >= 190 && ly <= 210) { r = 228; g = 68; b = 36; }
                        }
                        else
                        {
                            // Armored side conduit channels framing the fins
                            r = 42 + grain * 0.5; g = 46 + grain * 0.5; b = 52 + grain * 0.5;
                            if (lx is 26 or 27 or 229 or 230 || ly is 132 or 133 or 267 or 268) { r *= 0.45; g *= 0.45; b *= 0.50; }
                        }
                    }
                    // Lower bolted rotary ammo-drum reload hatch (ly = 288..452)
                    else if (lx >= 36 && lx <= 220 && ly >= 288 && ly <= 452)
                    {
                        r = 126 + grain * 0.7; g = 130 + grain * 0.7; b = 134 + grain * 0.7;
                        if (lx < 40 || lx > 216 || ly < 292 || ly > 448) { r = 26; g = 29; b = 34; }
                        // 4 corner heavy hex access bolts
                        bool cornerBolt = ((lx >= 50 && lx <= 66) || (lx >= 190 && lx <= 206)) && ((ly >= 302 && ly <= 318) || (ly >= 422 && ly <= 438));
                        if (cornerBolt) { r = 54; g = 58; b = 64; }
                        // Recessed center ammo-drum latch bar
                        if (lx >= 94 && lx <= 162 && ly >= 358 && ly <= 382) { r = 42; g = 46; b = 52; }
                    }
                    // Bottom caution stripe band (ly = 466..488)
                    else if (ly >= 466 && ly <= 488 && lx >= 16 && lx <= 240)
                    {
                        int chev = ((lx + ly) / 20) % 2;
                        if (chev == 0) { r = 204; g = 152; b = 36; }
                        else { r = 28; g = 31; b = 36; }
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static int EvalUrbanSplinterZone(double u, double v, int seed)
    {
        // Crisp razor-sharp angular military urban splinter polygons (piecewise-linear tilted Voronoi/half-plane cells)
        static double Saw(double x) => x - System.Math.Floor(x);

        // Layer 1: Large sharp diagonal urban splinter shards (tilted 28 deg & -52 deg)
        double a1 = u * 2.4 + v * 1.25 + seed * 0.13;
        double b1 = -u * 1.35 + v * 2.65 - seed * 0.21;
        int ix1 = (int)System.Math.Floor(a1);
        int iy1 = (int)System.Math.Floor(b1);
        double fx1 = Saw(a1), fy1 = Saw(b1);
        // Diagonal triangle split inside each tilted parallelogram cell -> crisp straight polygonal edges!
        int tri1 = (fx1 + fy1 * 0.85 > 0.92) ? 1 : 0;
        int h1 = Hash2(ix1 * 17 + tri1 * 5 + seed, iy1 * 29 + 3);

        // Layer 2: Secondary sharper intersecting angular shard overlay (gives authentic multi-scale splinter camo!)
        double a2 = u * 4.2 - v * 2.1 + seed * 0.37;
        double b2 = u * 1.9 + v * 4.0 + seed * 0.19;
        int ix2 = (int)System.Math.Floor(a2);
        int iy2 = (int)System.Math.Floor(b2);
        double fx2 = Saw(a2), fy2 = Saw(b2);
        int tri2 = (fx2 * 1.15 - fy2 > 0.18) ? 1 : 0;
        int h2 = Hash2(ix2 * 23 + tri2 * 7 + seed * 3, iy2 * 31 + 11);

        if ((h2 % 7) == 0) return 2; // Sharp pale highlight shard
        if ((h2 % 9) == 1) return 3; // Sharp dark shadow shard
        return (h1 % 10) switch
        {
            0 or 1 or 2 => 1,
            3 or 4 => 2,
            5 => 3,
            _ => 0
        };
    }

    private static void GenerateUrbanCamoArmorPng(
        string path, int w, int h,
        (double R, double G, double B) c0,
        (double R, double G, double B) c1,
        (double R, double G, double B) c2,
        (double R, double G, double B) c3,
        int seed, bool includeHazardBand, bool includeLouvers)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int row = y / 128;
            int ly = y % 128;
            double v = y / (double)h;
            for (int x = 0; x < w; x++)
            {
                int col = (x + (row % 2) * 64) / 128;
                int lx = (x + (row % 2) * 64) % 128;
                double u = x / (double)w;

                int zone = EvalUrbanSplinterZone(u, v, seed);
                var baseCol = zone switch { 1 => c1, 2 => c2, 3 => c3, _ => c0 };

                int pHash = Hash2(col * 31 + seed, row * 19 + 7);
                double panelShift = ((pHash % 13) - 6) * 0.9;
                double grain = (Hash2(x / 2, y) % 9) - 4;
                double wear = (Fbm2(u * 9.0, v * 9.0, seed + 17) - 0.5) * 18.0;
                double streak = (Fbm2(u * 26.0, v * 4.5, seed + 53) - 0.5) * 14.0;

                double r = baseCol.R + panelShift + grain * 0.65 + wear * 0.65 + streak * 0.45;
                double g = baseCol.G + panelShift + grain * 0.65 + wear * 0.65 + streak * 0.45;
                double b = baseCol.B + panelShift + grain * 0.65 + wear * 0.65 + streak * 0.45;

                bool seam = lx < 3 || ly < 3;
                bool bevel = !seam && (lx == 3 || ly == 3 || lx == 4 || ly == 4);
                if (seam)
                {
                    r *= 0.34; g *= 0.35; b *= 0.38;
                }
                else if (bevel)
                {
                    double chip = (Hash2(x, y) % 10 < 7) ? 24.0 : 8.0;
                    r += chip; g += chip; b += chip + 2.0;
                }

                if (!seam && ((lx is >= 10 and <= 14) || (lx is >= 114 and <= 118)) && ((ly is >= 10 and <= 14) || (ly is >= 114 and <= 118)))
                {
                    bool center = (lx is 12 or 116) && (ly is 12 or 116);
                    if (center) { r *= 0.45; g *= 0.45; b *= 0.48; }
                    else { r += 26; g += 26; b += 28; }
                }

                if (includeLouvers && (row == 1 || row == 2) && (col % 2 == 1) && lx >= 18 && lx <= 110 && ly >= 22 && ly <= 106)
                {
                    int slat = ly % 10;
                    if (slat < 4) { r = 16; g = 18; b = 22; }
                    else if (slat == 4) { r = 92; g = 96; b = 104; }
                    else { r = 42 + grain * 0.5; g = 46 + grain * 0.5; b = 52 + grain * 0.5; }
                }

                if (!includeLouvers && (pHash % 5 == 0) && row != 3 && lx >= 34 && lx <= 96 && ly >= 30 && ly <= 96)
                {
                    if (lx is 34 or 35 or 95 or 96 || ly is 30 or 31 or 95 or 96)
                    {
                        r *= 0.40; g *= 0.40; b *= 0.44;
                    }
                    else if (lx >= 82 && lx <= 90 && ly >= 58 && ly <= 68)
                    {
                        r = 210; g = 152; b = 38;
                    }
                }

                if (includeHazardBand && row == 3 && ly >= 82 && ly <= 102)
                {
                    if (ly < 85 || ly > 99) { r = 24; g = 26; b = 30; }
                    else
                    {
                        int stripe = ((x + y) / 18) % 2;
                        if (stripe == 0) { r = 196 + grain * 0.5; g = 148 + grain * 0.4; b = 36 + grain * 0.3; }
                        else { r = 34; g = 38; b = 44; }
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GeneratePartisanCannonSteelPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)h;
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)w;
                double grain = (Hash2(x, y / 2) % 9) - 4;
                double wear = (Fbm2(u * 14.0, v * 10.0, 709) - 0.5) * 18.0;

                double fluteWave = System.Math.Sin(u * System.Math.PI * 24.0);
                double fluteShade = fluteWave > 0.35 ? 16.0 : (fluteWave < -0.45 ? -18.0 : 0.0);

                double r = 74 + fluteShade + grain * 0.65 + wear * 0.7;
                double g = 79 + fluteShade + grain * 0.65 + wear * 0.7;
                double b = 88 + fluteShade * 1.05 + grain * 0.65 + wear * 0.75;

                int ringBand = y % 64;
                if (ringBand is 0 or 1 or 2)
                {
                    r *= 0.38; g *= 0.40; b *= 0.44;
                }
                else if (ringBand is 3 or 4)
                {
                    r += 34; g += 36; b += 40;
                }

                if (v >= 0.22 && v <= 0.56)
                {
                    int cellX = x % 32;
                    int cellY = y % 28;
                    double dx = (cellX - 16.0) / 7.0;
                    double dy = (cellY - 14.0) / 5.0;
                    double d2 = dx * dx + dy * dy;
                    if (d2 < 0.85) { r = 16; g = 18; b = 22; }
                    else if (d2 < 1.25) { r += 24; g += 24; b += 26; }
                }

                if (v > 0.72 && v <= 0.90)
                {
                    // Realistic subtle tempered gun-steel & warm straw-bronze heat patina (no purple cast!)
                    double ht = System.Math.Sin(((v - 0.72) / 0.18) * System.Math.PI);
                    r += ht * 16.0;
                    g += ht * 13.0;
                    b += ht * 8.0;
                }
                else if (v > 0.90)
                {
                    double soot = (v - 0.90) / 0.10;
                    r *= (1.0 - 0.56 * soot);
                    g *= (1.0 - 0.57 * soot);
                    b *= (1.0 - 0.54 * soot);
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GeneratePartisanGunMechDetailPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int row = y / 128;
            int ly = y % 128;
            for (int x = 0; x < w; x++)
            {
                int lx = x % 128;
                double grain = (Hash2(x / 2, y) % 9) - 4;
                double wear = (Fbm2(x / 42.0, y / 42.0, 821) - 0.5) * 16.0;

                double r = 96 + grain * 0.7 + wear * 0.6;
                double g = 101 + grain * 0.7 + wear * 0.6;
                double b = 108 + grain * 0.7 + wear * 0.65;

                if (row == 0 && ly >= 20 && ly <= 108)
                {
                    int rib = lx % 14;
                    if (rib < 5) { r = 24; g = 27; b = 32; }
                    else if (rib == 5) { r = 132; g = 136; b = 144; }
                    else { r = 68 + grain * 0.5; g = 72 + grain * 0.5; b = 78 + grain * 0.5; }
                }
                else if (row == 1 && ly >= 36 && ly <= 92)
                {
                    if (ly < 42 || ly > 86) { r = 26; g = 28; b = 32; }
                    else if ((ly % 16) is >= 4 and <= 11)
                    {
                        double cyl = System.Math.Sin(((ly % 16) - 4) / 7.0 * System.Math.PI);
                        r = 142 + cyl * 56 + grain * 0.5;
                        g = 94 + cyl * 42 + grain * 0.4;
                        b = 46 + cyl * 22 + grain * 0.3;
                    }
                    else { r = 34; g = 38; b = 44; }
                }
                else if (row == 3 && ly >= 34 && ly <= 94)
                {
                    if (ly < 38 || ly > 90) { r = 22; g = 24; b = 28; }
                    else
                    {
                        int chev = ((x + y) / 22) % 2;
                        if (chev == 0) { r = 208 + grain * 0.5; g = 156 + grain * 0.5; b = 36 + grain * 0.3; }
                        else { r = 30; g = 33; b = 38; }
                    }
                }
                else
                {
                    bool seam = lx < 3 || ly < 3;
                    if (seam) { r *= 0.36; g *= 0.38; b *= 0.42; }
                    else if (lx == 3 || ly == 3) { r += 26; g += 26; b += 28; }
                    if (!seam && (lx % 24) is >= 10 and <= 13 && (ly is >= 12 and <= 15 or >= 112 and <= 115))
                    {
                        r += 30; g += 30; b += 32;
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Generates 6 procedural urban combat environment PNG textures for Film Studio Ground Mode:
    /// cracked city asphalt, weathered sidewalk concrete, war-torn concrete building facade,
    /// derelict industrial brick facade, rubble/gravel piles, and alpha-blended heavy tire skid-mark decal.
    /// </summary>
    public static int GenerateUrbanCombatTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        GenerateUrbanStreetAsphaltPng(Path.Combine(texturesDir, "urban_street_asphalt.png"), 512, 512);
        GenerateUrbanSidewalkConcretePng(Path.Combine(texturesDir, "urban_sidewalk_concrete.png"), 512, 512);
        GenerateUrbanBuildingConcretePng(Path.Combine(texturesDir, "urban_building_concrete.png"), 512, 512);
        GenerateUrbanBuildingBrickPng(Path.Combine(texturesDir, "urban_building_brick.png"), 512, 512);
        GenerateUrbanRubbleDebrisPng(Path.Combine(texturesDir, "urban_rubble_debris.png"), 512, 512);
        GenerateUrbanTireSkidDecalPng(Path.Combine(texturesDir, "urban_tire_skid_decal.png"), 256, 512);
        return 6;
    }

    private static void GenerateUrbanStreetAsphaltPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)h;
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)w;
                double coarse = Fbm2(x / 54.0, y / 54.0, 501);
                double grit = ((Hash2(x, y) & 0xFF) / 255.0 - 0.5) * 26.0;
                double oil = Fbm2(x / 26.0, y / 82.0, 509);

                // Dark weathered charcoal-gray asphalt with dusty patches & oil tire tracks
                double baseVal = 52.0 + (coarse - 0.5) * 24.0 + grit * 0.65;
                // Subtle tire wear ruts in both lanes
                double laneTrack = System.Math.Exp(-System.Math.Pow((u - 0.28) * 14.0, 2)) +
                                   System.Math.Exp(-System.Math.Pow((u - 0.72) * 14.0, 2));
                baseVal -= laneTrack * 9.0;

                // Dusty curb debris accumulation along outer edges (u < 0.08 or u > 0.92)
                double edgeDust = System.Math.Max(0.0, 1.0 - System.Math.Min(u, 1.0 - u) / 0.11);
                double r = baseVal + edgeDust * 34.0 + (oil - 0.5) * 8.0;
                double g = baseVal + edgeDust * 30.0 + (oil - 0.5) * 7.0;
                double b = baseVal + 2.0 + edgeDust * 22.0 + (oil - 0.5) * 5.0;

                // Jagged dark asphalt cracks using ridged FBM
                double crackN = System.Math.Abs(Fbm2(x / 34.0, y / 34.0, 523) - 0.50);
                if (crackN < 0.011 && coarse > 0.42)
                {
                    r *= 0.36; g *= 0.36; b *= 0.38;
                }

                // Faded double-yellow center divider & worn white shoulder lines
                bool yellowLine = (System.Math.Abs(u - 0.488) < 0.008 || System.Math.Abs(u - 0.512) < 0.008)
                                  && ((int)(v * 4.0) % 2 == 0 || System.Math.Abs(u - 0.488) < 0.008);
                bool whiteEdge = System.Math.Abs(u - 0.055) < 0.008 || System.Math.Abs(u - 0.945) < 0.008;
                double paintWear = Fbm2(x / 12.0, y / 12.0, 541);
                if (yellowLine && paintWear > 0.36)
                {
                    r = r * 0.35 + 196.0 * 0.65;
                    g = g * 0.35 + 152.0 * 0.65;
                    b = b * 0.35 +  44.0 * 0.65;
                }
                else if (whiteEdge && paintWear > 0.40)
                {
                    r = r * 0.45 + 188.0 * 0.55;
                    g = g * 0.45 + 186.0 * 0.55;
                    b = b * 0.45 + 180.0 * 0.55;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateUrbanSidewalkConcretePng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double f = Fbm2(x / 46.0, y / 46.0, 557);
                double grit = ((Hash2(x, y) & 0xFF) / 255.0 - 0.5) * 18.0;
                double r = 128.0 + (f - 0.5) * 36.0 + grit;
                double g = 124.0 + (f - 0.5) * 34.0 + grit;
                double b = 116.0 + (f - 0.5) * 32.0 + grit;

                // Concrete paving slab grid (128x128px joints)
                int lx = x % 128, ly = y % 128;
                if (lx < 3 || ly < 3) { r *= 0.48; g *= 0.48; b *= 0.48; }
                else if (lx == 3 || ly == 3) { r += 16; g += 15; b += 14; }

                // Diagonal stress fractures & soot blotches
                double cr = System.Math.Abs(Fbm2(x / 28.0, y / 28.0, 563) - 0.5);
                if (cr < 0.009) { r *= 0.44; g *= 0.44; b *= 0.44; }
                double soot = Fbm2(x / 70.0, y / 70.0, 569);
                if (soot > 0.66)
                {
                    double s = (soot - 0.66) * 2.2;
                    r *= (1.0 - s * 0.45); g *= (1.0 - s * 0.46); b *= (1.0 - s * 0.48);
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateUrbanBuildingConcretePng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double f = Fbm2(x / 48.0, y / 48.0, 577);
                double streak = Fbm2(x / 14.0, y / 96.0, 587);
                double grit = ((Hash2(x, y) & 0xFF) / 255.0 - 0.5) * 16.0;

                // Weathered brutalist precast concrete panels with vertical rain/soot streaks
                double r = 114.0 + (f - 0.5) * 30.0 - (streak - 0.5) * 26.0 + grit * 0.7;
                double g = 112.0 + (f - 0.5) * 28.0 - (streak - 0.5) * 26.0 + grit * 0.7;
                double b = 107.0 + (f - 0.5) * 26.0 - (streak - 0.5) * 24.0 + grit * 0.7;

                // Floor slab bands every 128px vertically, column joints every 128px horizontally
                int lx = x % 128, ly = y % 128;
                int cellX = x / 128, cellY = y / 128;
                int cellHash = Hash2(cellX + 17, cellY + 31);

                bool slabBand = ly < 16 || ly > 118;
                bool pillar = lx < 18 || lx > 112;
                if (slabBand || pillar)
                {
                    r += 10; g += 9; b += 8;
                    if (ly == 0 || ly == 16 || lx == 0) { r *= 0.55; g *= 0.55; b *= 0.56; }
                }
                else
                {
                    // Recessed blown-out / shattered dark window bays!
                    bool frame = lx < 22 || lx > 108 || ly < 20 || ly > 114 || System.Math.Abs(lx - 65) < 3;
                    if (frame)
                    {
                        r = 56 + grit * 0.4; g = 58 + grit * 0.4; b = 60 + grit * 0.4;
                    }
                    else
                    {
                        // Dark cavernous blasted interior with occasional jagged remaining glass shards
                        double shard = Fbm2(x / 10.0, y / 10.0, 593 + (cellHash & 15));
                        bool hasGlass = (cellHash % 3 != 0) && (ly > 78 || shard > 0.64);
                        if (hasGlass)
                        {
                            // Dusty reflective broken pane
                            r = 44 + shard * 26; g = 54 + shard * 30; b = 64 + shard * 34;
                        }
                        else
                        {
                            // Hollow bombed interior shadow
                            r = 16 + grit * 0.2; g = 17 + grit * 0.2; b = 19 + grit * 0.2;
                        }
                    }
                }

                // Fire-soot plume staining rising above blown-out windows
                if ((cellHash % 4 == 0) && lx > 20 && lx < 110 && ly < 28)
                {
                    double sootAmt = (1.0 - ly / 28.0) * (0.45 + 0.45 * streak);
                    r *= (1.0 - sootAmt * 0.65);
                    g *= (1.0 - sootAmt * 0.66);
                    b *= (1.0 - sootAmt * 0.68);
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateUrbanBuildingBrickPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int row = y / 16;
            int offset = (row % 2) * 20;
            int by = y % 16;
            for (int x = 0; x < w; x++)
            {
                int bx = (x + offset) % 40;
                int col = (x + offset) / 40;
                int bHash = Hash2(col, row);
                double f = Fbm2(x / 40.0, y / 40.0, 601);
                double grit = ((Hash2(x, y) & 0xFF) / 255.0 - 0.5) * 14.0;

                double r, g, b;
                if (by < 2 || bx < 2)
                {
                    // Cracked dusty mortar line
                    r = 104 + grit * 0.5; g = 98 + grit * 0.5; b = 90 + grit * 0.5;
                }
                else
                {
                    double shade = ((bHash & 31) - 15) * 1.1;
                    r = 118 + shade + (f - 0.5) * 26.0 + grit * 0.6;
                    g =  68 + shade * 0.7 + (f - 0.5) * 18.0 + grit * 0.5;
                    b =  54 + shade * 0.6 + (f - 0.5) * 14.0 + grit * 0.5;
                }

                // Scorched soot & weathered concrete lintels + blown industrial windows every 128px
                int lx = x % 128, ly = y % 128;
                if (lx >= 24 && lx <= 104 && ly >= 24 && ly <= 108)
                {
                    if (ly < 30 || ly > 102)
                    {
                        r = 108 + grit * 0.5; g = 104 + grit * 0.5; b = 96 + grit * 0.5; // stone lintel/sill
                    }
                    else if (lx < 28 || lx > 100)
                    {
                        r = 46; g = 46; b = 48;
                    }
                    else
                    {
                        r = 18; g = 19; b = 22; // dark hollow window bay
                    }
                }

                double soot = Fbm2(x / 64.0, y / 64.0, 613);
                if (soot > 0.60)
                {
                    double s = (soot - 0.60) * 1.8;
                    r *= (1.0 - s * 0.55); g *= (1.0 - s * 0.56); b *= (1.0 - s * 0.56);
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateUrbanRubbleDebrisPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double f1 = Fbm2(x / 36.0, y / 36.0, 631);
                double f2 = Fbm2(x / 10.0, y / 10.0, 641);
                int chunk = Hash2(x / 9, y / 9);
                double grit = ((Hash2(x, y) & 0xFF) / 255.0 - 0.5) * 28.0;

                // Mix of crushed gray concrete chunks, dusty brown dirt, and scattered broken brick chips
                double r = 92 + (f1 - 0.5) * 44.0 + (f2 - 0.5) * 32.0 + grit;
                double g = 86 + (f1 - 0.5) * 40.0 + (f2 - 0.5) * 30.0 + grit;
                double b = 78 + (f1 - 0.5) * 36.0 + (f2 - 0.5) * 26.0 + grit;

                if ((chunk % 7) == 0)
                {
                    // Scattered red-brown broken brick chunks
                    r += 34; g -= 6; b -= 14;
                }
                else if ((chunk % 5) == 0)
                {
                    // Lighter fractured concrete slab pieces
                    r += 26; g += 24; b += 20;
                }
                else if ((chunk % 11) == 0)
                {
                    // Dark ash/charred wood pockets
                    r *= 0.45; g *= 0.45; b *= 0.47;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateUrbanTireSkidDecalPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)(h - 1);
            // Smooth lengthwise fade-in (brakes biting) and abrupt stop at end
            double lenFade = System.Math.Min(1.0, v / 0.22) * System.Math.Min(1.0, (1.0 - v) / 0.08);
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)(w - 1);
                // Heavy single tire track with subtle V-chevron rubber smudge striations
                double edge = 1.0 - System.Math.Pow(System.Math.Abs(u - 0.5) * 2.0, 2.4);
                double chevron = 0.72 + 0.28 * System.Math.Sin((v * 46.0 - System.Math.Abs(u - 0.5) * 14.0) * System.Math.PI);
                double noise = 0.75 + 0.25 * Fbm2(x / 12.0, y / 22.0, 653);
                double alpha = System.Math.Clamp(edge * lenFade * chevron * noise * 0.88, 0.0, 1.0);
                double shade = 14.0 + (1.0 - noise) * 16.0;
                SetPixel(rgba, w, x, y, shade, shade, shade + 2.0, (byte)System.Math.Clamp((int)System.Math.Round(alpha * 255.0), 0, 255));
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Generates 4 bespoke futuristic-industrial aerospace PBR PNG textures for the modernized
    /// Arrow IV Heavy Artillery Homing Missile: matte crimson ablative radome plating, dark slate-titanium
    /// composite booster body with NATO ordnance bands &amp; hatches, carbon-titanium stabilizer fin skin,
    /// and solid-propellant rocket throat core glow.
    /// </summary>
    public static int GenerateArrow4MissileTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        GenerateArrow4NoseCrimsonPng(Path.Combine(texturesDir, "arrow4_nose_crimson.png"), 512, 512);
        GenerateArrow4BodyArmorPng(Path.Combine(texturesDir, "arrow4_body_armor.png"), 1024, 512);
        GenerateArrow4FinCompositePng(Path.Combine(texturesDir, "arrow4_fin_composite.png"), 512, 512);
        GenerateArrow4NozzleGlowPng(Path.Combine(texturesDir, "arrow4_nozzle_glow.png"), 256, 256);
        return 4;
    }

    private static void GenerateArrow4NoseCrimsonPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)(h - 1); // 0 = base collar, 1 = nose apex
            for (int x = 0; x < w; x++)
            {
                double f = Fbm2(x / 36.0, y / 36.0, 701);
                double streak = Fbm2(x / 12.0, y / 90.0, 709);
                double grit = ((Hash2(x, y) & 0xFF) / 255.0 - 0.5) * 14.0;

                // Rich matte military crimson-red ablative ceramic warhead nosecone
                double r = 166.0 + (f - 0.5) * 24.0 - (streak - 0.5) * 18.0 + grit * 0.55;
                double g =  34.0 + (f - 0.5) * 10.0 - (streak - 0.5) *  8.0 + grit * 0.35;
                double b =  32.0 + (f - 0.5) * 10.0 - (streak - 0.5) *  8.0 + grit * 0.35;

                // Axial seam lines (4 quadrants) & circumferential ablative tile joint rings
                int lx = x % 128;
                int ly = y % 128;
                bool seam = lx < 2 || ly < 2;
                bool bevel = (lx == 2 || ly == 2) && !seam;
                if (seam) { r *= 0.42; g *= 0.40; b *= 0.42; }
                else if (bevel) { r += 22; g += 10; b += 10; }

                // Flush titanium micro-fasteners flanking circumferential joints
                if (!seam && ((ly is >= 8 and <= 11) || (ly is >= 117 and <= 120)) && (lx % 24) is >= 10 and <= 12)
                {
                    r = 162; g = 166; b = 172;
                }

                // Subtle dark titanium heat-shield shoulder ring near base (v < 0.09)
                if (v < 0.085)
                {
                    r = 58 + grit * 0.5; g = 62 + grit * 0.5; b = 68 + grit * 0.5;
                    if (v > 0.072) { r = 205; g = 158; b = 34; } // crisp gold-yellow warning hairline
                }
                // Subtle charred aero-heating darkening right near apex (v > 0.86)
                else if (v > 0.86)
                {
                    double heat = (v - 0.86) / 0.14;
                    r = r * (1.0 - heat * 0.42) + 46 * heat * 0.42;
                    g = g * (1.0 - heat * 0.30) + 48 * heat * 0.30;
                    b = b * (1.0 - heat * 0.25) + 52 * heat * 0.25;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateArrow4BodyArmorPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)(h - 1); // 0..1 along rocket fuselage length
            for (int x = 0; x < w; x++)
            {
                double f = Fbm2(x / 44.0, y / 44.0, 719);
                double streak = Fbm2(x / 18.0, y / 96.0, 727);
                double grit = ((Hash2(x, y) & 0xFF) / 255.0 - 0.5) * 14.0;

                // Futuristic-industrial dark gunmetal-slate aerospace composite body with subtle cool steel sheen
                double r = 64.0 + (f - 0.5) * 22.0 + (streak - 0.5) * 14.0 + grit * 0.55;
                double g = 70.0 + (f - 0.5) * 22.0 + (streak - 0.5) * 14.0 + grit * 0.55;
                double b = 78.0 + (f - 0.5) * 24.0 + (streak - 0.5) * 16.0 + grit * 0.60;

                // Subtle alternating panel tone variation per hull plate
                int cellX = x / 256, cellY = y / 128;
                double cellShift = ((Hash2(cellX + 3, cellY + 11) & 15) - 7) * 1.1;
                r += cellShift; g += cellShift; b += cellShift * 1.1;

                // Panel weld joints, bevel highlights & countersunk aerospace rivets
                int lx = x % 256, ly = y % 128;
                bool seam = lx < 3 || ly < 3;
                bool bevel = (lx == 3 || ly == 3) && !seam;
                if (seam) { r *= 0.38; g *= 0.38; b *= 0.42; }
                else if (bevel) { r += 20; g += 22; b += 26; }

                if (!seam && ((ly is >= 10 and <= 13) || (ly is >= 114 and <= 117)) && (lx % 24) is >= 10 and <= 13)
                {
                    r += 34; g += 36; b += 40;
                }

                // NATO High-Explosive Live Artillery Warhead Yellow Hazard Band (v = 0.14..0.22)
                if (v >= 0.14 && v <= 0.22)
                {
                    if (v < 0.152 || v > 0.208) { r = 20; g = 22; b = 26; }
                    else
                    {
                        bool chev = (((x / 20) + (y / 20)) % 2 == 0) && (v < 0.168 || v > 0.192);
                        if (chev) { r = 24; g = 26; b = 28; }
                        else { r = 220 + grit * 0.5; g = 174 + grit * 0.4; b = 28 + grit * 0.3; }
                    }
                }
                // Crimson-Red Arrow IV Artillery Faction Identification Band (v = 0.24..0.29)
                else if (v >= 0.24 && v <= 0.29)
                {
                    if (v < 0.248 || v > 0.282) { r = 22; g = 24; b = 28; }
                    else { r = 162 + grit * 0.5; g = 34 + grit * 0.3; b = 34 + grit * 0.3; }
                }
                // Live Solid-Propellant Sustainer Motor Burnt-Copper Ordnance Band (v = 0.70..0.77)
                else if (v >= 0.70 && v <= 0.77)
                {
                    if (v < 0.712 || v > 0.758) { r = 20; g = 22; b = 26; }
                    else { r = 152 + grit * 0.5; g = 78 + grit * 0.4; b = 38 + grit * 0.3; }
                }
                // Recessed Avionics Service Hatches & Tactical Stencil Ticks on mid-body panels
                else if (v >= 0.38 && v <= 0.62 && lx >= 48 && lx <= 204 && ly >= 28 && ly <= 96)
                {
                    if (lx is 48 or 49 or 203 or 204 || ly is 28 or 29 or 95 or 96)
                    {
                        r = 26; g = 28; b = 32;
                    }
                    else if (lx is 50 or 202 || ly is 30 or 94)
                    {
                        r += 24; g += 24; b += 26;
                    }
                    else if ((ly is >= 48 and <= 52 || ly is >= 64 and <= 68) && ((lx / 12) % 2 == 0) && lx > 70 && lx < 184)
                    {
                        r = 186; g = 190; b = 196; // crisp technical stencil bars
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateArrow4FinCompositePng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)(h - 1); // 0 = root, 1 = fin tip
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)(w - 1); // 0 = trailing edge, 1 = leading edge
                double f = Fbm2(x / 30.0, y / 30.0, 739);
                double brush = Fbm2(x / 6.0, y / 64.0, 743);
                double grit = ((Hash2(x, y) & 0xFF) / 255.0 - 0.5) * 12.0;

                // Brushed dark carbon-titanium stabilizer fin skin
                double r = 56.0 + (f - 0.5) * 18.0 + (brush - 0.5) * 14.0 + grit * 0.5;
                double g = 60.0 + (f - 0.5) * 18.0 + (brush - 0.5) * 14.0 + grit * 0.5;
                double b = 67.0 + (f - 0.5) * 20.0 + (brush - 0.5) * 16.0 + grit * 0.5;

                // Structural rib seams & access panel lines
                int lx = x % 128, ly = y % 128;
                if (lx < 2 || ly < 2) { r *= 0.45; g *= 0.45; b *= 0.48; }
                else if (lx == 2 || ly == 2) { r += 18; g += 18; b += 20; }

                // Bright forged titanium leading-edge thermal ablation strip (u > 0.86)
                if (u > 0.86)
                {
                    r = 128 + grit * 0.5; g = 132 + grit * 0.5; b = 138 + grit * 0.5;
                    if (u < 0.875) { r *= 0.45; g *= 0.45; b *= 0.45; }
                }
                // Crimson-red & tactical yellow tip visibility stripe (v > 0.84)
                else if (v > 0.84 && v < 0.94)
                {
                    r = 166 + grit * 0.5; g = 36 + grit * 0.3; b = 34 + grit * 0.3;
                }
                else if (v >= 0.94)
                {
                    r = 216; g = 172; b = 32;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateArrow4NozzleGlowPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        double cx = w * 0.5, cy = h * 0.5, maxR = w * 0.5;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double dx = (x - cx) / maxR, dy = (y - cy) / maxR;
                double dist = System.Math.Sqrt(dx * dx + dy * dy);
                double ang = System.Math.Atan2(dy, dx);
                double core = System.Math.Clamp(1.0 - dist * 0.92, 0.0, 1.0);
                double ripple = 0.88 + 0.12 * System.Math.Cos(dist * 26.0 + System.Math.Sin(ang * 8.0));

                bool isRing = (System.Math.Abs(dist - 0.72) < 0.03) || dist > 0.90;
                double r, g, b;
                if (isRing)
                {
                    r = 42; g = 36; b = 34;
                }
                else
                {
                    double k = core * ripple;
                    r = 120 + 135 * System.Math.Pow(k, 0.55);
                    g =  32 + 215 * System.Math.Pow(k, 1.25);
                    b =  12 + 220 * System.Math.Pow(k, 2.50);
                }
                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Generates 4 procedural muddy-camouflage &amp; dark-gray armored launcher PBR PNG textures for
    /// the modernized Arrow IV Assault Vehicle missile racks (and shared with the chassis):
    /// muddy field camouflage armor, dark-gray reinforced end-cap armor, solid X-braced blast door
    /// with crimson warhead-ready reticle, and armored cooling/vent louver grille.
    /// </summary>
    public static int GenerateArrow4RackTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        GenerateArrow4CamoMuddyOlivePng(Path.Combine(texturesDir, "arrow4_camo_muddy_olive.png"), 512, 512);
        GenerateArrow4CamoDarkArmorPng(Path.Combine(texturesDir, "arrow4_camo_dark_armor.png"), 512, 512);
        GenerateArrow4BlastDoorPng(Path.Combine(texturesDir, "arrow4_blast_door.png"), 512, 512);
        GenerateArrow4LauncherLouverPng(Path.Combine(texturesDir, "arrow4_launcher_louver.png"), 512, 512);
        return 4;
    }

    private static void GenerateArrow4CamoMuddyOlivePng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                // Multi-scale warped field-mud camouflage blotches (mud brown, olive drab, ochre clay, peat charcoal)
                double wx = x / 72.0 + (Fbm2(x / 42.0, y / 42.0, 809) - 0.5) * 1.15;
                double wy = y / 72.0 + (Fbm2(x / 42.0, y / 42.0, 811) - 0.5) * 1.15;
                double patchA = Fbm2(wx, wy, 821);
                double patchB = Fbm2(wx * 1.45 + 3.1, wy * 1.45 - 1.7, 823);
                double mudFleck = Fbm2(x / 14.0, y / 14.0, 827);
                double grit = ((Hash2(x, y) & 0xFF) / 255.0 - 0.5) * 14.0;

                double r, g, b;
                if (patchA < 0.39)
                {
                    // Rich wet field-mud brown
                    r = 96; g = 75; b = 52;
                }
                else if (patchB > 0.57)
                {
                    // Dark peat-charcoal mud shadow patch
                    r = 54; g = 52; b = 44;
                }
                else if (patchA > 0.62)
                {
                    // Dried clay ochre-khaki tactical patch
                    r = 126; g = 109; b = 78;
                }
                else
                {
                    // Field olive-drab armored base coat
                    r = 82; g = 91; b = 60;
                }

                // Subtle dried mud splatter specks & matte weathered armor texture
                if (mudFleck > 0.68)
                {
                    double m = (mudFleck - 0.68) * 1.9;
                    r = r * (1.0 - m * 0.45) + 104 * m * 0.45;
                    g = g * (1.0 - m * 0.45) +  84 * m * 0.45;
                    b = b * (1.0 - m * 0.45) +  58 * m * 0.45;
                }
                r += grit * 0.65; g += grit * 0.62; b += grit * 0.55;

                // Bolted armor plate grid (128x128px panels) with dark grime seams & worn steel bevels
                int lx = x % 128, ly = y % 128;
                bool seam = lx < 3 || ly < 3;
                bool bevel = (lx == 3 || ly == 3) && !seam;
                if (seam) { r *= 0.42; g *= 0.41; b *= 0.39; }
                else if (bevel) { r += 18; g += 17; b += 15; }

                // Recessed corner bolt rivets along panel edges
                if (!seam && ((lx is >= 9 and <= 12) || (lx is >= 116 and <= 119)) && (ly % 32) is >= 14 and <= 17)
                {
                    r += 24; g += 22; b += 18;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateArrow4CamoDarkArmorPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double f = Fbm2(x / 46.0, y / 46.0, 839);
                double mudDust = Fbm2(x / 24.0, y / 24.0, 853);
                double grit = ((Hash2(x, y) & 0xFF) / 255.0 - 0.5) * 14.0;

                // Heavy dark charcoal-gray forged steel armor (honoring original dark-gray caps) with earthy dust
                double r = 64.0 + (f - 0.5) * 20.0 + grit * 0.6;
                double g = 67.0 + (f - 0.5) * 20.0 + grit * 0.6;
                double b = 71.0 + (f - 0.5) * 20.0 + grit * 0.6;

                if (mudDust > 0.62)
                {
                    double m = (mudDust - 0.62) * 1.4;
                    r += m * 24.0; g += m * 17.0; b += m * 7.0;
                }

                // Heavy bolted armor plate seams & corner hex bolts
                int lx = x % 128, ly = y % 128;
                bool seam = lx < 3 || ly < 3;
                bool bevel = (lx == 3 || ly == 3) && !seam;
                if (seam) { r *= 0.40; g *= 0.40; b *= 0.42; }
                else if (bevel) { r += 22; g += 22; b += 24; }

                if (!seam && ((lx is >= 10 and <= 14) || (lx is >= 114 and <= 118)) &&
                    ((ly is >= 10 and <= 14) || (ly is >= 114 and <= 118)))
                {
                    r += 34; g += 34; b += 36;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateArrow4BlastDoorPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        double cx = w * 0.5, cy = h * 0.5;
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)(h - 1);
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)(w - 1);
                double f = Fbm2(x / 36.0, y / 36.0, 859);
                double mud = Fbm2(x / 20.0, y / 20.0, 863);
                double grit = ((Hash2(x, y) & 0xFF) / 255.0 - 0.5) * 14.0;

                // Heavy gunmetal-charcoal armored blast door face with mud-dusted edges
                double r = 68.0 + (f - 0.5) * 20.0 + grit * 0.6;
                double g = 70.0 + (f - 0.5) * 20.0 + grit * 0.6;
                double b = 74.0 + (f - 0.5) * 20.0 + grit * 0.6;
                if (mud > 0.60)
                {
                    double m = (mud - 0.60) * 1.5;
                    r += m * 28.0; g += m * 20.0; b += m * 8.0;
                }

                // Heavy perimeter armored frame & black blast-gasket groove
                double edge = System.Math.Min(System.Math.Min(u, 1.0 - u), System.Math.Min(v, 1.0 - v));
                if (edge < 0.045)
                {
                    r = 32; g = 34; b = 36; // Blast rubber perimeter seal
                }
                else if (edge < 0.105)
                {
                    // Stamped outer armor frame with subtle hazard ticks on top & bottom lip
                    r += 14; g += 14; b += 14;
                    if ((v < 0.095 || v > 0.905) && u > 0.14 && u < 0.86 && (((x + y) / 22) % 2 == 0))
                    {
                        r = 186; g = 144; b = 32; // worn ordnance caution ticks
                    }
                }
                else if (edge < 0.118)
                {
                    r *= 0.42; g *= 0.42; b *= 0.44;
                }

                // Stamped diagonal X-channel recess shading (reinforced by real 3D X-ribs on the door!)
                double d1 = System.Math.Abs(u - v);
                double d2 = System.Math.Abs(u - (1.0 - v));
                if ((d1 < 0.045 || d2 < 0.045) && edge > 0.11)
                {
                    r += 16; g += 16; b += 18;
                    if (System.Math.Abs(d1 - 0.042) < 0.008 || System.Math.Abs(d2 - 0.042) < 0.008)
                    {
                        r *= 0.45; g *= 0.45; b *= 0.46;
                    }
                }

                // Signature Crimson-Red Warhead-Loaded Center Reticle & Armored Viewport Ring
                // (evokes the iconic crimson Arrow IV missile tip "peeking" behind the solid door!)
                double dx = (x - cx) / (w * 0.5);
                double dy = (y - cy) / (h * 0.5);
                double dist = System.Math.Sqrt(dx * dx + dy * dy);
                if (dist < 0.30)
                {
                    if (dist > 0.25)
                    {
                        r = 38; g = 40; b = 44; // Machined dark bezel ring
                    }
                    else if (dist > 0.19)
                    {
                        // Bold crimson-red warhead-loaded armored reticle ring!
                        r = 176 + grit * 0.5; g = 34 + grit * 0.3; b = 32 + grit * 0.3;
                    }
                    else if (dist > 0.165)
                    {
                        r = 26; g = 28; b = 32; // Recessed armored shadow lip
                    }
                    else
                    {
                        // Deep dark-crimson armored sight-plug core (suggesting the crimson cone just behind!)
                        double coreGlow = System.Math.Clamp(1.0 - dist / 0.165, 0.0, 1.0);
                        r = 98 + coreGlow * 74 + grit * 0.4;
                        g = 22 + coreGlow * 18 + grit * 0.2;
                        b = 22 + coreGlow * 16 + grit * 0.2;
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateArrow4LauncherLouverPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double grit = ((Hash2(x, y) & 0xFF) / 255.0 - 0.5) * 14.0;
                double soot = Fbm2(x / 32.0, y / 32.0, 877);

                // Heavy horizontal armored exhaust/cooling louvers with vertical reinforcing bars
                int slat = y % 32;
                int bayX = x % 128;
                double r, g, b;
                if (bayX < 10 || bayX > 118)
                {
                    r = 68 + grit * 0.5; g = 70 + grit * 0.5; b = 74 + grit * 0.5;
                }
                else if (slat < 9)
                {
                    r = 18 + grit * 0.2; g = 19 + grit * 0.2; b = 22 + grit * 0.2; // deep dark vent cavity
                }
                else if (slat < 14)
                {
                    r = 104 + grit * 0.5; g = 106 + grit * 0.5; b = 110 + grit * 0.5; // chamfered steel louver edge
                }
                else
                {
                    r = 56 + grit * 0.5 - (soot - 0.5) * 18.0;
                    g = 58 + grit * 0.5 - (soot - 0.5) * 18.0;
                    b = 62 + grit * 0.5 - (soot - 0.5) * 18.0;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Generates 3 chassis-specific procedural PBR PNG textures for the modernized tracked
    /// Arrow IV Assault Vehicle chassis (and ensures the 4 shared muddy-camo rack textures exist):
    /// mud-spattered reactive side-skirt camo armor, manganese-steel mud-caked tank track tread,
    /// and radial machined artillery turntable ring gear deck.
    /// </summary>
    public static int GenerateArrow4ChassisTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        if (!File.Exists(Path.Combine(texturesDir, "arrow4_camo_muddy_olive.png")))
            GenerateArrow4RackTextures(texturesDir);

        GenerateArrow4CamoMuddySkirtPng(Path.Combine(texturesDir, "arrow4_camo_muddy_skirt.png"), 512, 512);
        GenerateArrow4TrackSteelPng(Path.Combine(texturesDir, "arrow4_track_steel.png"), 512, 512);
        GenerateArrow4TurntableDeckPng(Path.Combine(texturesDir, "arrow4_turntable_deck.png"), 512, 512);
        return 3;
    }

    private static void GenerateArrow4CamoMuddySkirtPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)(h - 1); // 0 = top of skirt, 1 = bottom mud-splashed edge
            for (int x = 0; x < w; x++)
            {
                double wx = x / 66.0 + (Fbm2(x / 38.0, y / 38.0, 907) - 0.5) * 1.1;
                double wy = y / 66.0 + (Fbm2(x / 38.0, y / 38.0, 911) - 0.5) * 1.1;
                double patch = Fbm2(wx, wy, 919);
                double mudNoise = Fbm2(x / 16.0, y / 22.0, 929);
                double grit = ((Hash2(x, y) & 0xFF) / 255.0 - 0.5) * 16.0;

                // Muddy dark-charcoal & field-olive reactive armor side skirt base
                double r, g, b;
                if (patch < 0.40) { r = 88; g = 70; b = 49; }      // wet earth mud brown
                else if (patch > 0.64) { r = 56; g = 58; b = 54; } // dark charcoal steel
                else { r = 76; g = 84; b = 58; }                   // field olive drab

                // Heavy realistic dried & wet mud splash buildup along lower skirt edge (v > 0.58)
                double splashThresh = 0.84 - v * 0.58;
                if (mudNoise > splashThresh)
                {
                    double m = System.Math.Clamp((mudNoise - splashThresh) * 3.2, 0.0, 0.92);
                    double darkMud = v > 0.80 ? 0.78 : 1.0;
                    r = r * (1.0 - m) + (102 * darkMud) * m;
                    g = g * (1.0 - m) + ( 81 * darkMud) * m;
                    b = b * (1.0 - m) + ( 54 * darkMud) * m;
                }

                r += grit * 0.7; g += grit * 0.65; b += grit * 0.55;

                // Heavy vertical modular armor-block seam & perimeter bolts
                int lx = x % 128, ly = y % 256;
                if (lx < 4 || ly < 4) { r *= 0.38; g *= 0.38; b *= 0.40; }
                else if (lx == 4 || ly == 4) { r += 20; g += 18; b += 16; }
                else if ((lx is >= 12 and <= 16 || lx is >= 112 and <= 116) && (ly is >= 18 and <= 24 || ly is >= 230 and <= 236))
                {
                    r += 32; g += 30; b += 26;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateArrow4TrackSteelPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double f = Fbm2(x / 24.0, y / 24.0, 937);
                double mud = Fbm2(x / 18.0, y / 18.0, 941);
                double grit = ((Hash2(x, y) & 0xFF) / 255.0 - 0.5) * 20.0;

                // Forged dark manganese track steel with caked brown mud in recessed troughs
                double r = 46 + (f - 0.5) * 18 + grit * 0.6;
                double g = 47 + (f - 0.5) * 18 + grit * 0.6;
                double b = 50 + (f - 0.5) * 18 + grit * 0.6;

                int ly = y % 64;
                int lx = x % 128;
                bool grouserBar = (ly is >= 14 and <= 26) || (ly is >= 42 and <= 54);
                bool centerGap = (lx is >= 54 and <= 74);

                if (centerGap)
                {
                    // Dark sprocket tooth pocket with compacted mud
                    r = 32 + mud * 34; g = 28 + mud * 26; b = 22 + mud * 14;
                }
                else if (grouserBar)
                {
                    // Ground-polished bright steel track cleat ridge!
                    r = 108 + grit * 0.5; g = 109 + grit * 0.5; b = 112 + grit * 0.5;
                    if (ly == 14 || ly == 26 || ly == 42 || ly == 54) { r *= 0.45; g *= 0.45; b *= 0.45; }
                }
                else if (mud > 0.48)
                {
                    // Mud packed between rubber track pads
                    double m = (mud - 0.48) * 1.6;
                    r = r * (1.0 - m * 0.7) + 94 * m * 0.7;
                    g = g * (1.0 - m * 0.7) + 74 * m * 0.7;
                    b = b * (1.0 - m * 0.7) + 48 * m * 0.7;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateArrow4TurntableDeckPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        double cx = w * 0.5, cy = h * 0.5, maxR = w * 0.5;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double dx = (x - cx) / maxR, dy = (y - cy) / maxR;
                double dist = System.Math.Sqrt(dx * dx + dy * dy);
                double ang = System.Math.Atan2(dy, dx);
                double grit = ((Hash2(x, y) & 0xFF) / 255.0 - 0.5) * 14.0;
                double grease = Fbm2(x / 32.0, y / 32.0, 953);

                double r = 64 + grit * 0.6 - (grease - 0.5) * 16;
                double g = 66 + grit * 0.6 - (grease - 0.5) * 16;
                double b = 70 + grit * 0.6 - (grease - 0.5) * 16;

                // Exposed radial heavy gear teeth around outer bearing ring (dist = 0.76..0.94, matching Matt Plog drawing!)
                double tooth = System.Math.Sin(ang * 36.0);
                double spoke = System.Math.Abs(System.Math.Sin(ang * 8.0));
                if (dist > 0.78 && dist < 0.94)
                {
                    if (tooth > 0.15) { r = 104 + grit * 0.5; g = 106 + grit * 0.5; b = 110 + grit * 0.5; }
                    else { r = 24; g = 25; b = 28; }
                }
                else if (dist > 0.54 && dist <= 0.78)
                {
                    // Radial structural stiffener ribs inside the turntable well!
                    if (spoke < 0.14) { r = 92 + grit * 0.5; g = 90 + grit * 0.5; b = 86 + grit * 0.5; }
                    else { r = 42 + grease * 14; g = 43 + grease * 12; b = 45 + grease * 10; }
                }
                else if (System.Math.Abs(dist - 0.52) < 0.03)
                {
                    r = 136; g = 102; b = 62; // Bronze slewing bearing ring
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    // =========================================================================
    // GROUND-MODE SWAMP, VOLUMETRIC FOG, ARTICULATED FOLIAGE & TARGET BUNKER TEXTURES
    // =========================================================================

    /// <summary>
    /// Generates 6 procedural 512x512 RGBA PNG textures for Ground-Mode Foggy Swamp environments,
    /// articulated foliage (bark, leaf clusters), wet muddy terrain, track mud ruts, and the distant
    /// fortified enemy command building targeted by the Arrow IV artillery missile.
    /// </summary>
    public static int GenerateSwampEnvironmentTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        GenerateSwampMudGroundPng(Path.Combine(texturesDir, "swamp_mud_ground.png"), 512, 512);
        GenerateSwampWaterMurkPng(Path.Combine(texturesDir, "swamp_water_murk.png"), 512, 512);
        GenerateSwampBarkMossPng(Path.Combine(texturesDir, "swamp_bark_moss.png"), 512, 512);
        GenerateSwampLeafClusterPng(Path.Combine(texturesDir, "swamp_leaf_cluster.png"), 512, 512);
        GenerateSwampMudRutDecalPng(Path.Combine(texturesDir, "swamp_mud_rut_decal.png"), 256, 256);
        GenerateSwampTargetBunkerPng(Path.Combine(texturesDir, "swamp_target_bunker.png"), 512, 512);
        return 6;
    }

    private static void GenerateSwampMudGroundPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double macro = Fbm2(x / 62.0, y / 62.0, 911);
                double micro = Fbm2(x / 16.0, y / 16.0, 919);
                double moss  = Fbm2(x / 36.0 + 4.1, y / 36.0 - 2.3, 929);
                double grit  = ((Hash2(x, y) % 13) - 6) * 0.9;

                // Rich dark wet peat mud base
                double r = 56 + macro * 26 + micro * 12 + grit;
                double g = 46 + macro * 21 + micro * 10 + grit * 0.8;
                double b = 32 + macro * 13 + micro * 7 + grit * 0.6;

                // Wet glistening black-brown silt puddles
                if (macro < 0.42)
                {
                    double t = System.Math.Clamp((0.42 - macro) / 0.22, 0.0, 1.0);
                    r = r * (1 - t) + (28 + micro * 10) * t;
                    g = g * (1 - t) + (26 + micro * 10) * t;
                    b = b * (1 - t) + (22 + micro * 9) * t;
                }
                // Damp olive-emerald marsh moss patches on slightly drier hummocks
                else if (moss > 0.60)
                {
                    double t = System.Math.Clamp((moss - 0.60) / 0.22, 0.0, 1.0);
                    r = r * (1 - t) + (48 + micro * 14) * t;
                    g = g * (1 - t) + (74 + micro * 18) * t;
                    b = b * (1 - t) + (38 + micro * 10) * t;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateSwampWaterMurkPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double swirl = Fbm2(x / 48.0, y / 48.0, 941);
                double ripple = System.Math.Sin(x * 0.14 + swirl * 6.5) * 0.5 + 0.5;
                double duckweed = Fbm2(x / 18.0 + 3.2, y / 18.0 - 1.7, 953);

                double r = 24 + swirl * 18 + ripple * 5;
                double g = 38 + swirl * 24 + ripple * 7;
                double b = 34 + swirl * 20 + ripple * 8;

                // Floating swamp algae / duckweed mats
                if (duckweed > 0.68)
                {
                    double t = System.Math.Clamp((duckweed - 0.68) / 0.18, 0.0, 1.0);
                    r = r * (1 - t) + 52 * t;
                    g = g * (1 - t) + 78 * t;
                    b = b * (1 - t) + 36 * t;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateSwampBarkMossPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double ridge = Fbm2(x / 9.5, y / 68.0, 967);
                double moss  = Fbm2(x / 28.0 + 1.9, y / 34.0, 977);
                double grain = ((Hash2(x, y / 2) % 11) - 5) * 0.8;

                double r = 54 + ridge * 32 + grain;
                double g = 44 + ridge * 24 + grain * 0.8;
                double b = 33 + ridge * 17 + grain * 0.6;

                // Vertical furrowed bark cracks
                if (ridge < 0.34) { r *= 0.55; g *= 0.55; b *= 0.58; }

                // Wet green swamp moss clinging to bark grooves
                if (moss > 0.58)
                {
                    double t = System.Math.Clamp((moss - 0.58) / 0.22, 0.0, 1.0);
                    r = r * (1 - t) + 46 * t;
                    g = g * (1 - t) + 84 * t;
                    b = b * (1 - t) + 40 * t;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateSwampLeafClusterPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)h;
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)w;
                double leafVar = Fbm2(x / 26.0, y / 26.0, 983);
                double fine    = Fbm2(x / 8.0, y / 8.0, 991);
                // Central leaf midrib vein + angled lateral veins
                double dxCenter = System.Math.Abs(u - 0.5);
                double midrib = System.Math.Exp(-dxCenter * 48.0);
                double lateral = System.Math.Sin((v * 18.0 - dxCenter * 16.0) * System.Math.PI);
                double vein = System.Math.Max(midrib, lateral > 0.86 ? 0.45 : 0.0);

                // Lush swamp olive-emerald foliage with warm sunlit tip gradient
                double r = 42 + leafVar * 32 + fine * 10 + v * 16 + vein * 18;
                double g = 88 + leafVar * 46 + fine * 16 + v * 26 + vein * 24;
                double b = 38 + leafVar * 18 + fine * 8 + v * 8 + vein * 8;

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateSwampMudRutDecalPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double ny = (y / (double)(h - 1)) * 2.0 - 1.0;
            for (int x = 0; x < w; x++)
            {
                double nx = (x / (double)(w - 1)) * 2.0 - 1.0;
                // Heavy armored grouser bar tread imprint across the width of one track!
                double grouser = System.Math.Sin(y * 0.48) * 0.5 + 0.5;
                double edgeX = 1.0 - System.Math.Pow(System.Math.Min(1.0, System.Math.Abs(nx)), 3.2);
                double edgeY = 1.0 - System.Math.Pow(System.Math.Min(1.0, System.Math.Abs(ny)), 2.4);
                double n = Fbm2(x / 18.0, y / 18.0, 1009);
                double alpha = System.Math.Clamp(edgeX * edgeY * (0.52 + 0.48 * grouser) * (0.75 + 0.35 * n), 0.0, 1.0);

                // Dark churned wet mud trough with raised outer mud berms
                double berm = System.Math.Abs(nx) > 0.72 ? 1.35 : 0.65;
                double r = (30 + n * 16) * berm;
                double g = (23 + n * 12) * berm;
                double b = (15 + n * 8) * berm;

                SetPixel(rgba, w, x, y, r, g, b, (byte)System.Math.Clamp((int)System.Math.Round(alpha * 235.0), 0, 255));
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateSwampTargetBunkerPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int row = y / 128;
            int ly = y % 128;
            for (int x = 0; x < w; x++)
            {
                int col = x / 128;
                int lx = x % 128;
                double concrete = Fbm2(x / 34.0, y / 34.0, 1021);
                double grime = Fbm2(x / 16.0, y / 52.0, 1031);
                double grit = ((Hash2(x, y) % 11) - 5) * 0.8;

                // Reinforced military bunker concrete slabs
                double r = 104 + concrete * 28 - grime * 18 + grit;
                double g = 108 + concrete * 28 - grime * 16 + grit;
                double b = 104 + concrete * 26 - grime * 14 + grit;

                // Expansion joints & bolt seams
                if (lx < 4 || ly < 4) { r *= 0.44; g *= 0.44; b *= 0.46; }
                // Caution amber/black blast stripe along lower concrete dado
                else if (row == 3 && ly >= 96 && ly <= 114)
                {
                    bool stripe = ((x + y) / 14) % 2 == 0;
                    if (stripe) { r = 204; g = 148; b = 32; }
                    else        { r = 28;  g = 30;  b = 32; }
                }
                // Fortified recessed slit command windows with warm amber/teal interior light!
                else if (row is 1 or 2 && lx >= 24 && lx <= 104 && ly >= 42 && ly <= 84)
                {
                    if (lx < 29 || lx > 99 || ly < 47 || ly > 79)
                    {
                        r = 42; g = 45; b = 48; // Armored steel window frame
                    }
                    else
                    {
                        bool cyanRoom = (col + row) % 3 == 0;
                        if (cyanRoom) { r = 110; g = 215; b = 235; }
                        else          { r = 248; g = 186; b = 88;  }
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    // =========================================================================
    // AS7-D ATLAS ASSAULT BATTLEMECH — CONCEPT-ART METALLIC ARMOR & MACHINERY TEXTURES
    // =========================================================================

    /// <summary>
    /// Generates 4 procedural 512x512 metallic battle-worn PBR textures matching the AS7-D Atlas concept art:
    /// weathered desert-khaki steel armor, mud-scuffed bronze-umber lower armor, slate blue-steel trim,
    /// and forged oily iron-titanium mechanical actuator steel.
    /// </summary>
    public static int GenerateAtlasFootTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        GenerateAtlasArmorKhakiPng(Path.Combine(texturesDir, "atlas_armor_khaki.png"), 512, 512);
        GenerateAtlasArmorUmberPng(Path.Combine(texturesDir, "atlas_armor_umber.png"), 512, 512);
        GenerateAtlasArmorSlatePng(Path.Combine(texturesDir, "atlas_armor_slate.png"), 512, 512);
        GenerateAtlasMechGearSteelPng(Path.Combine(texturesDir, "atlas_mech_gear_steel.png"), 512, 512);
        return 4;
    }

    private static void GenerateAtlasArmorKhakiPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int row = y / 128;
            int ly  = y % 128;
            for (int x = 0; x < w; x++)
            {
                int col = (x + (row % 2) * 64) / 128;
                int lx  = (x + (row % 2) * 64) % 128;
                int pHash = Hash2(col * 31 + 7, row * 19 + 5);

                double mottling = Fbm2(x / 58.0, y / 58.0, 1103);
                double grime    = Fbm2(x / 20.0, y / 38.0, 1109);
                double brush    = ((Hash2(x / 3, y) % 11) - 5) * 1.1;
                double scratch  = Fbm2(x / 5.5, y / 34.0, 1117);
                double panelShift = ((pHash % 15) - 7) * 1.4;

                // Concept-art weathered metallic desert-tan / khaki-sand steel base!
                double r = 152 + panelShift + brush + (mottling - 0.5) * 28.0;
                double g = 136 + panelShift * 0.90 + brush * 0.9 + (mottling - 0.5) * 24.0;
                double b = 108 + panelShift * 0.72 + brush * 0.7 + (mottling - 0.5) * 18.0;

                // Subtle warm bronze-brown battlefield camo blotches & oil streaks
                if (mottling < 0.40)
                {
                    double t = System.Math.Clamp((0.40 - mottling) / 0.22, 0.0, 1.0) * 0.65;
                    r = r * (1 - t) + 92 * t;
                    g = g * (1 - t) + 74 * t;
                    b = b * (1 - t) + 52 * t;
                }

                // Vertical rain/oil grime streaks pooling below panel seams
                double streak = System.Math.Exp(-ly / 22.0) * System.Math.Max(0.0, grime - 0.46) * 1.3;
                r *= (1.0 - streak * 0.42);
                g *= (1.0 - streak * 0.44);
                b *= (1.0 - streak * 0.48);

                // Welded armor panel grooves, bright metallic chipped edges & recessed hex bolts
                bool seam  = lx < 3 || ly < 3;
                bool chip  = !seam && (lx is 3 or 4 or 126 or 127 || ly is 3 or 4 or 126 or 127) && (scratch > 0.46);
                bool rivet = !seam && ((lx is >= 9 and <= 13) || (lx is >= 115 and <= 119)) &&
                                      ((ly is >= 9 and <= 13) || (ly is >= 115 and <= 119));

                if (seam)
                {
                    r *= 0.34; g *= 0.34; b *= 0.36;
                }
                else if (chip)
                {
                    // Exposed bright bare brushed titanium/steel chipping along armor edges!
                    r = 196 + brush; g = 194 + brush; b = 188 + brush;
                }
                else if (rivet)
                {
                    bool core = (lx == 11 || lx == 117) && (ly == 11 || ly == 117);
                    r = core ? 176 : 58;
                    g = core ? 172 : 54;
                    b = core ? 166 : 48;
                }
                else if (scratch > 0.78)
                {
                    // Fine metallic battle scratches
                    r += 28; g += 26; b += 24;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateAtlasArmorUmberPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int ly = y % 128;
            for (int x = 0; x < w; x++)
            {
                int lx = x % 128;
                double mottling = Fbm2(x / 46.0, y / 46.0, 1123);
                double scuff    = Fbm2(x / 14.0, y / 14.0, 1129);
                double brush    = ((Hash2(x / 2, y) % 11) - 5) * 1.1;

                // Deep concept-art weathered bronze-umber / dark mud-scuffed steel lower armor!
                double r = 96 + (mottling - 0.5) * 32.0 + brush;
                double g = 78 + (mottling - 0.5) * 26.0 + brush * 0.85;
                double b = 56 + (mottling - 0.5) * 18.0 + brush * 0.70;

                // Dark gritty swamp/battlefield dirt & metallic abrasions near panel edges
                if (scuff < 0.38)
                {
                    double t = System.Math.Clamp((0.38 - scuff) / 0.22, 0.0, 1.0) * 0.60;
                    r = r * (1 - t) + 46 * t;
                    g = g * (1 - t) + 37 * t;
                    b = b * (1 - t) + 27 * t;
                }

                bool seam = lx < 3 || ly < 3;
                bool edgeChip = !seam && (lx is 3 or 4 or 126 or 127 || ly is 3 or 4 or 126 or 127) && scuff > 0.50;
                bool bolt = !seam && (lx % 32) is >= 14 and <= 17 && (ly is >= 10 and <= 13 or >= 114 and <= 117);

                if (seam) { r *= 0.34; g *= 0.34; b *= 0.36; }
                else if (edgeChip) { r = 164 + brush; g = 160 + brush; b = 154 + brush; }
                else if (bolt) { r = 132; g = 126; b = 118; }
                else if (scuff > 0.76) { r += 34; g += 32; b += 30; }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateAtlasArmorSlatePng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int ly = y % 128;
            for (int x = 0; x < w; x++)
            {
                int lx = x % 128;
                double wear  = Fbm2(x / 40.0, y / 40.0, 1151);
                double scuff = Fbm2(x / 10.0, y / 28.0, 1153);
                double brush = ((Hash2(x / 3, y) % 9) - 4) * 1.0;

                // Concept-art weathered blue-slate steel trim plating (shoulders/waist/ankle guards!)
                double r = 74 + (wear - 0.5) * 22.0 + brush;
                double g = 82 + (wear - 0.5) * 24.0 + brush;
                double b = 96 + (wear - 0.5) * 26.0 + brush;

                bool seam = lx < 3 || ly < 3;
                bool chip = !seam && (lx is 3 or 4 || ly is 3 or 4) && scuff > 0.48;
                bool hazard = !seam && ly >= 106 && ly <= 116 && ((x + y) / 10) % 2 == 0 && (x % 256) < 64;

                if (seam) { r *= 0.36; g *= 0.36; b *= 0.40; }
                else if (chip) { r = 168 + brush; g = 174 + brush; b = 182 + brush; }
                else if (hazard) { r = 182; g = 136; b = 46; }
                else if (scuff > 0.79) { r += 26; g += 28; b += 32; }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateAtlasMechGearSteelPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double oil   = Fbm2(x / 32.0, y / 32.0, 1163);
                double micro = Fbm2(x / 7.0,  y / 7.0,  1171);
                double grain = ((Hash2(x, y / 2) % 13) - 6) * 1.0;

                // Heavy forged oily gunmetal-iron actuator & gear machinery steel!
                double r = 64 + (oil - 0.5) * 24.0 + micro * 14.0 + grain;
                double g = 66 + (oil - 0.5) * 24.0 + micro * 14.0 + grain;
                double b = 70 + (oil - 0.5) * 22.0 + micro * 14.0 + grain;

                // Machined horizontal milling grooves & dark grease bands
                if ((y % 16) is 0 or 1) { r *= 0.62; g *= 0.62; b *= 0.65; }
                else if ((y % 16) == 2) { r += 18; g += 18; b += 20; }

                // Oil grime darkening
                if (oil < 0.36) { r *= 0.70; g *= 0.68; b *= 0.65; }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Generates 3 bespoke 512x512 metallic lower-leg PBR textures for the AS7-D Atlas (and ensures the 4 shared
    /// Atlas armor &amp; gear textures exist): vertical weathered shin greave, recessed side cooling louvers,
    /// and concentric machined circular knee actuator faceplate.
    /// </summary>
    public static int GenerateAtlasLowerLegTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        if (!File.Exists(Path.Combine(texturesDir, "atlas_armor_khaki.png")))
            GenerateAtlasFootTextures(texturesDir);

        GenerateAtlasShinGreavePng(Path.Combine(texturesDir, "atlas_shin_greave.png"), 512, 512);
        GenerateAtlasShinLouverPng(Path.Combine(texturesDir, "atlas_shin_louver.png"), 512, 512);
        GenerateAtlasKneeActuatorPng(Path.Combine(texturesDir, "atlas_knee_actuator.png"), 512, 512);
        return 3;
    }

    private static void GenerateAtlasShinGreavePng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            // v = 0 at ankle bottom (heavy mud-scuffed umber), v = 1 at upper shin/knee (weathered desert-khaki steel!)
            double v = y / (double)(h - 1);
            int ly = y % 128;
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)(w - 1);
                int lx = x % 128;

                double mottling = Fbm2(x / 52.0, y / 52.0, 1201);
                double grime    = Fbm2(x / 18.0, y / 28.0, 1213);
                double scratch  = Fbm2(x / 6.0,  y / 38.0, 1217);
                double brush    = ((Hash2(x / 3, y) % 11) - 5) * 1.1;

                // Vertical weathering blend: heavy dark bronze-umber mud wear near ankle -> desert-khaki steel near knee!
                double khakiT = System.Math.Clamp((v - 0.14) / 0.72, 0.0, 1.0);
                double r = (92  * (1 - khakiT) + 150 * khakiT) + (mottling - 0.5) * 30.0 + brush;
                double g = (75  * (1 - khakiT) + 134 * khakiT) + (mottling - 0.5) * 25.0 + brush * 0.9;
                double b = (54  * (1 - khakiT) + 106 * khakiT) + (mottling - 0.5) * 18.0 + brush * 0.75;

                // Dark gritty battle mud spatter concentrated on lower 38% of shin
                double mudZone = System.Math.Clamp(1.0 - v * 2.35, 0.0, 1.0);
                if (mudZone > 0.05 && grime < 0.52)
                {
                    double m = mudZone * System.Math.Clamp((0.52 - grime) / 0.25, 0.0, 1.0) * 0.65;
                    r = r * (1 - m) + 48 * m;
                    g = g * (1 - m) + 39 * m;
                    b = b * (1 - m) + 28 * m;
                }

                // Vertical central armor seam & horizontal bolted segment seams
                bool centerSeam = System.Math.Abs(u - 0.5) < 0.012;
                bool horizSeam  = ly < 4;
                bool sideFrame  = x < 14 || x >= w - 14;
                bool edgeChip   = !horizSeam && (ly is 4 or 5 or 126 or 127 || x == 14 || x == 15 || x == w - 15 || x == w - 16) && scratch > 0.44;
                bool rivet      = !horizSeam && !sideFrame && ((lx is >= 18 and <= 22) || (lx is >= 106 and <= 110)) &&
                                  ((ly is >= 12 and <= 16) || (ly is >= 112 and <= 116));

                if (centerSeam || horizSeam)
                {
                    r *= 0.34; g *= 0.34; b *= 0.36;
                }
                else if (sideFrame)
                {
                    // Dark slate-steel armored shin flange border
                    r = 68 + brush; g = 74 + brush; b = 82 + brush;
                }
                else if (edgeChip)
                {
                    r = 194 + brush; g = 190 + brush; b = 184 + brush;
                }
                else if (rivet)
                {
                    r = 172; g = 166; b = 158;
                }
                else if (scratch > 0.77)
                {
                    r += 32; g += 30; b += 26;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateAtlasShinLouverPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int slotY = y % 64;
            for (int x = 0; x < w; x++)
            {
                double wear  = Fbm2(x / 28.0, y / 28.0, 1223);
                double brush = ((Hash2(x / 2, y) % 9) - 4) * 1.0;

                bool border = x < 34 || x >= w - 34 || y < 22 || y >= h - 22;
                double r, g, b;
                if (border)
                {
                    // Riveted weathered bronze-umber outer louver housing frame
                    r = 104 + (wear - 0.5) * 26.0 + brush;
                    g =  86 + (wear - 0.5) * 22.0 + brush;
                    b =  64 + (wear - 0.5) * 16.0 + brush;
                    if (x == 33 || x == w - 34 || y == 21 || y == h - 22) { r *= 0.38; g *= 0.38; b *= 0.40; }
                    else if (((x >= 14 && x <= 20) || (x >= w - 20 && x <= w - 14)) && (y % 64) is >= 28 and <= 34)
                    {
                        r = 174; g = 168; b = 160; // Recessed frame bolts
                    }
                }
                else
                {
                    // Deep angled dark-steel horizontal cooling louver slats (8 bold vents!)
                    if (slotY < 16)
                    {
                        // Deep dark shadowed vent slit
                        r = 22 + brush * 0.4; g = 24 + brush * 0.4; b = 27 + brush * 0.4;
                    }
                    else if (slotY < 24)
                    {
                        // Bright chipped top bevel of angled louver blade
                        r = 148 + brush; g = 142 + brush; b = 132 + brush;
                    }
                    else
                    {
                        // Sloped slate-gunmetal louver vane face
                        double grad = 1.0 - (slotY - 24) / 48.0;
                        r = (58 + grad * 38) + (wear - 0.5) * 18.0 + brush;
                        g = (62 + grad * 38) + (wear - 0.5) * 18.0 + brush;
                        b = (68 + grad * 36) + (wear - 0.5) * 16.0 + brush;
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateAtlasKneeActuatorPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        double cx = (w - 1) * 0.5;
        double cy = (h - 1) * 0.5;
        double maxR = w * 0.49;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double dx = (x - cx) / maxR;
                double dy = (y - cy) / maxR;
                double rad = System.Math.Sqrt(dx * dx + dy * dy);
                double ang = System.Math.Atan2(dy, dx);
                double wear = Fbm2(x / 24.0, y / 24.0, 1231);
                double brush = ((Hash2(x, y) % 9) - 4) * 0.9;

                // Concentric machined circular gunmetal & bronze BattleMech knee actuator faceplate!
                double r = 74 + (wear - 0.5) * 20.0 + brush;
                double g = 78 + (wear - 0.5) * 20.0 + brush;
                double b = 86 + (wear - 0.5) * 20.0 + brush;

                if (rad > 0.84)
                {
                    // Outer weathered khaki-slate armored bezel ring
                    r = 112 + (wear - 0.5) * 24.0; g = 104 + (wear - 0.5) * 22.0; b = 92 + (wear - 0.5) * 18.0;
                }
                else if (rad is > 0.78 and <= 0.84 || rad is > 0.52 and <= 0.57 || rad is > 0.24 and <= 0.28)
                {
                    // Machined concentric dark bearing grooves
                    r = 30; g = 32; b = 36;
                }
                else if (rad is > 0.57 and <= 0.66)
                {
                    // Forged bronze internal bearing race ring!
                    r = 152 + brush; g = 112 + brush * 0.8; b = 68 + brush * 0.6;
                }
                else if (rad <= 0.24)
                {
                    // Bright brushed titanium central pivot cap
                    r = 144 + brush; g = 148 + brush; b = 154 + brush;
                }

                // 12 radial bolt heads around outer pitch circle (rad ~ 0.72)
                double spokePhase = ((ang + System.Math.PI) / (2.0 * System.Math.PI)) * 12.0;
                double spokeDist = System.Math.Abs(spokePhase - System.Math.Round(spokePhase));
                if (rad > 0.68 && rad < 0.76 && spokeDist < 0.14)
                {
                    r = 186; g = 184; b = 180;
                }
                else if (rad > 0.28 && rad < 0.52 && spokeDist < 0.04)
                {
                    // Radial machined spline grooves
                    r *= 0.45; g *= 0.45; b *= 0.48;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Generates 3 concept-art metallic PBR textures specifically for the AS7-D Atlas upper leg &amp; hip
    /// ball-and-socket assemblies (<c>atlas_thigh_xpanel.png</c>, <c>atlas_thigh_armor.png</c>,
    /// <c>atlas_hip_socket.png</c>), while ensuring the shared Atlas base metallic textures exist.
    /// </summary>
    public static int GenerateAtlasUpperLegTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        if (!File.Exists(Path.Combine(texturesDir, "atlas_armor_khaki.png")))
            GenerateAtlasFootTextures(texturesDir);

        GenerateAtlasThighXPanelPng(Path.Combine(texturesDir, "atlas_thigh_xpanel.png"), 512, 512);
        GenerateAtlasThighArmorPng(Path.Combine(texturesDir, "atlas_thigh_armor.png"), 512, 512);
        GenerateAtlasHipSocketPng(Path.Combine(texturesDir, "atlas_hip_socket.png"), 512, 512);
        return 3;
    }

    private static void GenerateAtlasThighXPanelPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)(h - 1);
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)(w - 1);
                double wear    = Fbm2(x / 30.0, y / 30.0, 1409);
                double grime   = Fbm2(x / 18.0, y / 52.0, 1423);
                double scratch = Fbm2(x / 7.0,  y / 44.0, 1439);
                double brush   = ((Hash2(x / 2, y) % 9) - 4) * 0.9;

                bool outerFrame = x < 42 || x >= w - 42 || y < 42 || y >= h - 42;
                bool innerSeam  = !outerFrame && (x < 48 || x >= w - 48 || y < 48 || y >= h - 48);

                double r, g, b;
                if (outerFrame)
                {
                    // Weathered desert-khaki chamfered armor border frame
                    r = 166 + (wear - 0.5) * 34.0 + (grime - 0.5) * 20.0 + brush;
                    g = 150 + (wear - 0.5) * 30.0 + (grime - 0.5) * 18.0 + brush;
                    b = 122 + (wear - 0.5) * 24.0 + (grime - 0.5) * 14.0 + brush;

                    // Outer dark chamfer lip & inner bright edge wear
                    if (x < 4 || x >= w - 4 || y < 4 || y >= h - 4)
                    {
                        r *= 0.42; g *= 0.42; b *= 0.44;
                    }
                    else if ((x >= 38 && x < 42) || (x >= w - 42 && x < w - 38) || (y >= 38 && y < 42) || (y >= h - 42 && y < h - 38))
                    {
                        r = 198 + brush; g = 194 + brush; b = 186 + brush; // Chipped steel bevel
                    }
                    else
                    {
                        // Heavy recessed hex bolts around khaki border
                        int bx = x % 64;
                        int by = y % 64;
                        bool boltRowH = (y >= 16 && y <= 24 || y >= h - 24 && y <= h - 16) && bx >= 28 && bx <= 36;
                        bool boltRowV = (x >= 16 && x <= 24 || x >= w - 24 && x <= w - 16) && by >= 28 && by <= 36;
                        if (boltRowH || boltRowV)
                        {
                            r = 178; g = 174; b = 168;
                        }
                    }
                }
                else if (innerSeam)
                {
                    // Deep dark recessed channel bordering the slate X-panel
                    r = 26 + brush * 0.4; g = 29 + brush * 0.4; b = 34 + brush * 0.4;
                }
                else
                {
                    // Concept-art iconic dark blue-slate steel X-braced thigh shield face
                    r = 88 + (wear - 0.5) * 26.0 + (grime - 0.5) * 18.0 + brush;
                    g = 96 + (wear - 0.5) * 26.0 + (grime - 0.5) * 18.0 + brush;
                    b = 104 + (wear - 0.5) * 24.0 + (grime - 0.5) * 16.0 + brush;

                    // Mud & oil vertical run-down weathering near lower edge
                    double mud = System.Math.Max(0.0, (v - 0.62) / 0.38) * (0.45 + 0.55 * grime);
                    r = r * (1.0 - mud * 0.36) + 84.0 * mud * 0.36;
                    g = g * (1.0 - mud * 0.38) + 66.0 * mud * 0.38;
                    b = b * (1.0 - mud * 0.42) + 46.0 * mud * 0.42;

                    // Stamped dark forged-steel diagonal X-brace channels with bright metallic bevel edges
                    double du = (u - 0.5) * 2.0;
                    double dv = (v - 0.5) * 2.0;
                    double d1 = System.Math.Abs(du - dv);
                    double d2 = System.Math.Abs(du + dv);
                    double minDiag = System.Math.Min(d1, d2);

                    if (minDiag < 0.085)
                    {
                        // Deep recessed/stamped X bar face
                        r = 46 + (wear - 0.5) * 18.0 + brush;
                        g = 50 + (wear - 0.5) * 18.0 + brush;
                        b = 56 + (wear - 0.5) * 18.0 + brush;
                    }
                    else if (minDiag < 0.115)
                    {
                        // Bright scraped metallic edge highlight along X-rib bevel
                        r = 156 + brush; g = 158 + brush; b = 160 + brush;
                    }
                    else if (scratch > 0.78)
                    {
                        r += 28; g += 28; b += 26;
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateAtlasThighArmorPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)(h - 1);
            for (int x = 0; x < w; x++)
            {
                double wear    = Fbm2(x / 32.0, y / 32.0, 1451);
                double grime   = Fbm2(x / 18.0, y / 60.0, 1471);
                double scratch = Fbm2(x / 6.0,  y / 42.0, 1483);
                double brush   = ((Hash2(x / 2, y) % 9) - 4) * 1.0;

                // Vertical weathering gradient: weathered desert-khaki steel upper -> bronze-umber lower
                double mudBlend = System.Math.Clamp((v - 0.42) / 0.58, 0.0, 1.0);
                double baseR = 166 * (1.0 - mudBlend * 0.36) + 106 * (mudBlend * 0.36);
                double baseG = 150 * (1.0 - mudBlend * 0.38) +  86 * (mudBlend * 0.38);
                double baseB = 122 * (1.0 - mudBlend * 0.44) +  64 * (mudBlend * 0.44);

                double r = baseR + (wear - 0.5) * 34.0 + (grime - 0.5) * 20.0 + brush;
                double g = baseG + (wear - 0.5) * 30.0 + (grime - 0.5) * 18.0 + brush;
                double b = baseB + (wear - 0.5) * 24.0 + (grime - 0.5) * 14.0 + brush;

                // Armored sub-panel seams (2x2 heavy ballistic plates + upper inspection strip)
                bool seamV = (x >= 254 && x <= 258) || x < 4 || x >= w - 4;
                bool seamH = (y >= 168 && y <= 172) || (y >= 344 && y <= 348) || y < 4 || y >= h - 4;
                bool bevel = x == 259 || x == 4 || y == 173 || y == 349 || y == 4;

                if (seamV || seamH)
                {
                    r *= 0.36; g *= 0.36; b *= 0.38;
                }
                else if (bevel)
                {
                    r += 24; g += 22; b += 20;
                }
                else
                {
                    // Perimeter hex rivets along panel borders
                    int lx = x % 256;
                    int ly = y % 172;
                    bool rivet = ((lx >= 12 && lx <= 16 || lx >= 240 && lx <= 244) && (ly % 32) is >= 14 and <= 18)
                              || ((ly >= 12 && ly <= 16 || ly >= 156 && ly <= 160) && (lx % 32) is >= 14 and <= 18);
                    if (rivet)
                    {
                        r = 178; g = 172; b = 164;
                    }
                    else if (scratch > 0.78)
                    {
                        r += 32; g += 30; b += 26;
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateAtlasHipSocketPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        double cx = (w - 1) * 0.5;
        double cy = (h - 1) * 0.5;
        double maxR = w * 0.49;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double dx = (x - cx) / maxR;
                double dy = (y - cy) / maxR;
                double rad = System.Math.Sqrt(dx * dx + dy * dy);
                double ang = System.Math.Atan2(dy, dx);
                double wear = Fbm2(x / 22.0, y / 22.0, 1493);
                double brush = ((Hash2(x, y) % 9) - 4) * 0.9;

                // Heavy forged gunmetal ball-socket retaining collar
                double r = 68 + (wear - 0.5) * 20.0 + brush;
                double g = 72 + (wear - 0.5) * 20.0 + brush;
                double b = 78 + (wear - 0.5) * 20.0 + brush;

                if (rad > 0.86)
                {
                    // Outer dark slate-steel mounting flange
                    r = 92 + (wear - 0.5) * 20.0; g = 96 + (wear - 0.5) * 20.0; b = 104 + (wear - 0.5) * 18.0;
                }
                else if (rad is > 0.80 and <= 0.86 || rad is > 0.58 and <= 0.63 || rad is > 0.34 and <= 0.38)
                {
                    // Deep machined hydraulic seal / grease grooves
                    r = 24; g = 26; b = 30;
                }
                else if (rad is > 0.44 and <= 0.58)
                {
                    // Heavy forged bronze spherical bearing seat
                    r = 162 + brush; g = 118 + brush * 0.8; b = 70 + brush * 0.6;
                }
                else if (rad <= 0.34)
                {
                    // Polished hardened chrome-steel socket ball crown
                    double spec = System.Math.Max(0.0, 1.0 - rad / 0.34) * 44.0;
                    r = 132 + spec + brush; g = 138 + spec + brush; b = 146 + spec + brush;
                }

                // 16 radial flange bolts + 8 machined oil channels
                double boltPhase = ((ang + System.Math.PI) / (2.0 * System.Math.PI)) * 16.0;
                double boltDist = System.Math.Abs(boltPhase - System.Math.Round(boltPhase));
                if (rad > 0.70 && rad < 0.79 && boltDist < 0.16)
                {
                    r = 194; g = 194; b = 196;
                }
                else if (rad > 0.38 && rad < 0.44 && boltDist < 0.08)
                {
                    r *= 0.42; g *= 0.42; b *= 0.45;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Generates 3 concept-art metallic PBR textures specifically for the AS7-D Atlas widened pelvis,
    /// lowered codpiece/buttock keel, and waist-twist turntable (<c>atlas_hip_armor.png</c>,
    /// <c>atlas_pelvis_codpiece.png</c>, <c>atlas_waist_turntable.png</c>), while ensuring the shared
    /// Atlas base metallic textures exist.
    /// </summary>
    public static int GenerateAtlasHipsTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        if (!File.Exists(Path.Combine(texturesDir, "atlas_armor_khaki.png")))
            GenerateAtlasFootTextures(texturesDir);
        if (!File.Exists(Path.Combine(texturesDir, "atlas_shin_louver.png")))
            GenerateAtlasLowerLegTextures(texturesDir);

        GenerateAtlasHipArmorPng(Path.Combine(texturesDir, "atlas_hip_armor.png"), 512, 512);
        GenerateAtlasPelvisCodpiecePng(Path.Combine(texturesDir, "atlas_pelvis_codpiece.png"), 512, 512);
        GenerateAtlasWaistTurntablePng(Path.Combine(texturesDir, "atlas_waist_turntable.png"), 512, 512);
        return 3;
    }

    private static void GenerateAtlasHipArmorPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)(h - 1);
            for (int x = 0; x < w; x++)
            {
                double wear    = Fbm2(x / 30.0, y / 30.0, 1511);
                double grime   = Fbm2(x / 18.0, y / 56.0, 1523);
                double scratch = Fbm2(x / 7.0,  y / 44.0, 1531);
                double brush   = ((Hash2(x / 2, y) % 9) - 4) * 0.9;

                // Weathered desert-khaki upper pelvis grading gently into warm bronze-umber lower edge
                double mud = System.Math.Clamp((v - 0.50) / 0.50, 0.0, 1.0);
                double baseR = 168 * (1.0 - mud * 0.34) + 108 * (mud * 0.34);
                double baseG = 152 * (1.0 - mud * 0.36) +  88 * (mud * 0.36);
                double baseB = 124 * (1.0 - mud * 0.42) +  66 * (mud * 0.42);

                double r = baseR + (wear - 0.5) * 32.0 + (grime - 0.5) * 20.0 + brush;
                double g = baseG + (wear - 0.5) * 28.0 + (grime - 0.5) * 18.0 + brush;
                double b = baseB + (wear - 0.5) * 22.0 + (grime - 0.5) * 14.0 + brush;

                // Heavy ballistic sub-panel seams + top slate trim band
                bool topBand = y >= 10 && y <= 38;
                bool seamH = (y >= 176 && y <= 180) || (y >= 348 && y <= 352) || y < 5 || y >= h - 5;
                bool seamV = (x >= 254 && x <= 258) || x < 5 || x >= w - 5;
                bool bevel = y == 181 || y == 353 || x == 259 || y == 5 || x == 5;

                if (seamH || seamV)
                {
                    r *= 0.36; g *= 0.36; b *= 0.38;
                }
                else if (topBand)
                {
                    // Dark blue-slate reinforced upper tasset edge strip
                    r = 80 + (wear - 0.5) * 22.0 + brush;
                    g = 86 + (wear - 0.5) * 22.0 + brush;
                    b = 96 + (wear - 0.5) * 20.0 + brush;
                }
                else if (bevel)
                {
                    r += 24; g += 22; b += 18;
                }
                else
                {
                    int lx = x % 256;
                    int ly = y % 174;
                    bool rivet = ((lx >= 14 && lx <= 18 || lx >= 238 && lx <= 242) && (ly % 32) is >= 14 and <= 18)
                              || ((ly >= 14 && ly <= 18 || ly >= 156 && ly <= 160) && (lx % 32) is >= 14 and <= 18);
                    if (rivet)
                    {
                        r = 180; g = 174; b = 166;
                    }
                    else if (scratch > 0.78)
                    {
                        r += 32; g += 30; b += 26;
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateAtlasPelvisCodpiecePng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)(h - 1);
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)(w - 1);
                double wear    = Fbm2(x / 26.0, y / 26.0, 1543);
                double grime   = Fbm2(x / 16.0, y / 52.0, 1553);
                double scratch = Fbm2(x / 6.0,  y / 40.0, 1567);
                double brush   = ((Hash2(x / 2, y) % 9) - 4) * 1.0;

                // Vertical weathering gradient: khaki upper codpiece -> mud-scuffed bronze-umber keel
                double mud = System.Math.Clamp((v - 0.34) / 0.66, 0.0, 1.0);
                double r = (162 * (1.0 - mud * 0.44) + 96 * (mud * 0.44)) + (wear - 0.5) * 34.0 + (grime - 0.5) * 20.0 + brush;
                double g = (146 * (1.0 - mud * 0.46) + 78 * (mud * 0.46)) + (wear - 0.5) * 30.0 + (grime - 0.5) * 18.0 + brush;
                double b = (118 * (1.0 - mud * 0.52) + 56 * (mud * 0.52)) + (wear - 0.5) * 24.0 + (grime - 0.5) * 14.0 + brush;

                // Vertical dark-slate center reinforcement channel + flanged borders
                bool sideFrame = x < 34 || x >= w - 34;
                bool centerChannel = System.Math.Abs(u - 0.5) < 0.085;
                bool centerSeam = System.Math.Abs(u - 0.5) >= 0.085 && System.Math.Abs(u - 0.5) < 0.102;
                bool horizSeam = (y >= 124 && y <= 128) || (y >= 260 && y <= 264) || (y >= 392 && y <= 396);
                bool edgeChip = (x >= 34 && x <= 38) || (x >= w - 38 && x <= w - 34) || y == 129 || y == 265 || y == 397;

                if (centerSeam || horizSeam)
                {
                    r *= 0.34; g *= 0.34; b *= 0.36;
                }
                else if (sideFrame || centerChannel)
                {
                    r = 72 + (wear - 0.5) * 22.0 + brush;
                    g = 78 + (wear - 0.5) * 22.0 + brush;
                    b = 86 + (wear - 0.5) * 20.0 + brush;
                }
                else if (edgeChip)
                {
                    r = 194 + brush; g = 190 + brush; b = 184 + brush;
                }
                else
                {
                    bool rivet = ((x >= 50 && x <= 56) || (x >= w - 56 && x <= w - 50)) && (y % 48) is >= 20 and <= 26;
                    if (rivet)
                    {
                        r = 178; g = 172; b = 164;
                    }
                    else if (scratch > 0.77)
                    {
                        r += 32; g += 30; b += 26;
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateAtlasWaistTurntablePng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        double cx = (w - 1) * 0.5;
        double cy = (h - 1) * 0.5;
        double maxR = w * 0.49;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double dx = (x - cx) / maxR;
                double dy = (y - cy) / maxR;
                double rad = System.Math.Sqrt(dx * dx + dy * dy);
                double ang = System.Math.Atan2(dy, dx);
                double wear = Fbm2(x / 22.0, y / 22.0, 1579);
                double brush = ((Hash2(x, y) % 9) - 4) * 0.9;

                double r = 64 + (wear - 0.5) * 20.0 + brush;
                double g = 68 + (wear - 0.5) * 20.0 + brush;
                double b = 74 + (wear - 0.5) * 20.0 + brush;

                // Outer slewing ring gear teeth (32 teeth!)
                double toothPhase = ((ang + System.Math.PI) / (2.0 * System.Math.PI)) * 32.0;
                double toothFrac = System.Math.Abs(toothPhase - System.Math.Round(toothPhase));
                if (rad > 0.84)
                {
                    bool tooth = toothFrac < 0.24;
                    r = tooth ? 116 + brush : 32;
                    g = tooth ? 120 + brush : 34;
                    b = tooth ? 126 + brush : 38;
                }
                else if (rad is > 0.78 and <= 0.84 || rad is > 0.54 and <= 0.58 || rad is > 0.28 and <= 0.32)
                {
                    r = 26; g = 28; b = 32;
                }
                else if (rad is > 0.58 and <= 0.70)
                {
                    // Heavy forged bronze slewing thrust race
                    r = 160 + brush; g = 116 + brush * 0.8; b = 68 + brush * 0.6;
                }
                else if (rad <= 0.28)
                {
                    // Central forged steel reactor/gyro torque shaft boss
                    r = 128 + brush; g = 132 + brush; b = 138 + brush;
                }

                // 16 perimeter chrome mounting bolts
                double boltPhase = ((ang + System.Math.PI) / (2.0 * System.Math.PI)) * 16.0;
                double boltDist = System.Math.Abs(boltPhase - System.Math.Round(boltPhase));
                if (rad > 0.71 && rad < 0.78 && boltDist < 0.16)
                {
                    r = 194; g = 194; b = 196;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Generates 4 concept-art metallic PBR textures specifically for the AS7-D Atlas Torso &amp; Death's-Head Skull
    /// (<c>atlas_skull_bone.png</c>, <c>atlas_torso_armor.png</c>, <c>atlas_chest_era.png</c>,
    /// <c>atlas_reactor_grille.png</c>), while ensuring shared Atlas base metallic textures exist.
    /// </summary>
    public static int GenerateAtlasTorsoTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        if (!File.Exists(Path.Combine(texturesDir, "atlas_armor_khaki.png")))
            GenerateAtlasFootTextures(texturesDir);
        if (!File.Exists(Path.Combine(texturesDir, "atlas_shin_louver.png")))
            GenerateAtlasLowerLegTextures(texturesDir);
        if (!File.Exists(Path.Combine(texturesDir, "atlas_waist_turntable.png")))
            GenerateAtlasHipsTextures(texturesDir);

        GenerateAtlasSkullBonePng(Path.Combine(texturesDir, "atlas_skull_bone.png"), 512, 512);
        GenerateAtlasTorsoArmorPng(Path.Combine(texturesDir, "atlas_torso_armor.png"), 512, 512);
        GenerateAtlasChestEraPng(Path.Combine(texturesDir, "atlas_chest_era.png"), 512, 512);
        GenerateAtlasReactorGrillePng(Path.Combine(texturesDir, "atlas_reactor_grille.png"), 512, 512);
        return 4;
    }

    private static void GenerateAtlasSkullBonePng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double wear    = Fbm2(x / 32.0, y / 32.0, 1601);
                double grime   = Fbm2(x / 18.0, y / 56.0, 1609);
                double scratch = Fbm2(x / 6.0,  y / 42.0, 1619);
                double brush   = ((Hash2(x / 2, y) % 9) - 4) * 0.8;

                // Battle-scarred bone-white / pale-titanium armored skull plating (matches concept art!)
                double r = 212 + (wear - 0.5) * 26.0 + (grime - 0.5) * 18.0 + brush;
                double g = 210 + (wear - 0.5) * 26.0 + (grime - 0.5) * 18.0 + brush;
                double b = 206 + (wear - 0.5) * 24.0 + (grime - 0.5) * 16.0 + brush;

                // Subtle cranial armor panel seams & recessed hex rivets
                bool seamV = (x >= 254 && x <= 257) || (x >= 126 && x <= 128) || (x >= 384 && x <= 386);
                bool seamH = (y >= 170 && y <= 173) || (y >= 342 && y <= 345);
                bool bevel = x == 258 || y == 174 || y == 346;

                if (seamV || seamH)
                {
                    r *= 0.44; g *= 0.44; b *= 0.46;
                }
                else if (bevel)
                {
                    r += 18; g += 18; b += 18;
                }
                else
                {
                    // Subtle crimson tactical micro-stencils (like the tiny red warning ticks on the concept-art skull!)
                    bool redTick = (y >= 142 && y <= 152 && ((x >= 88 && x <= 114) || (x >= 398 && x <= 424)))
                                || (y >= 316 && y <= 324 && x >= 220 && x <= 246);
                    int lx = x % 128;
                    int ly = y % 172;
                    bool rivet = ((lx >= 12 && lx <= 16) || (lx >= 112 && lx <= 116)) && ((ly >= 14 && ly <= 18) || (ly >= 152 && ly <= 156));
                    if (redTick)
                    {
                        r = 186; g = 46; b = 42;
                    }
                    else if (rivet)
                    {
                        r = 112; g = 114; b = 118;
                    }
                    else if (scratch > 0.79)
                    {
                        r -= 42; g -= 42; b -= 40; // Dark battle-scar steel gouges
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateAtlasTorsoArmorPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)(h - 1);
            for (int x = 0; x < w; x++)
            {
                double wear    = Fbm2(x / 30.0, y / 30.0, 1627);
                double grime   = Fbm2(x / 18.0, y / 58.0, 1637);
                double scratch = Fbm2(x / 7.0,  y / 44.0, 1657);
                double brush   = ((Hash2(x / 2, y) % 9) - 4) * 1.0;

                // Weathered desert-khaki upper carapace grading softly into warm umber-bronze shadow
                double mud = System.Math.Clamp((v - 0.52) / 0.48, 0.0, 1.0);
                double r = (170 * (1.0 - mud * 0.30) + 110 * (mud * 0.30)) + (wear - 0.5) * 34.0 + (grime - 0.5) * 20.0 + brush;
                double g = (154 * (1.0 - mud * 0.32) +  90 * (mud * 0.32)) + (wear - 0.5) * 30.0 + (grime - 0.5) * 18.0 + brush;
                double b = (126 * (1.0 - mud * 0.38) +  68 * (mud * 0.38)) + (wear - 0.5) * 24.0 + (grime - 0.5) * 14.0 + brush;

                bool seamV = (x >= 254 && x <= 258) || x < 5 || x >= w - 5;
                bool seamH = (y >= 170 && y <= 174) || (y >= 342 && y <= 346) || y < 5 || y >= h - 5;
                bool bevel = x == 259 || y == 175 || y == 347 || x == 5 || y == 5;

                if (seamV || seamH)
                {
                    r *= 0.36; g *= 0.36; b *= 0.38;
                }
                else if (bevel)
                {
                    r += 24; g += 22; b += 18;
                }
                else
                {
                    int lx = x % 256;
                    int ly = y % 172;
                    bool rivet = ((lx >= 14 && lx <= 18 || lx >= 238 && lx <= 242) && (ly % 32) is >= 14 and <= 18)
                              || ((ly >= 14 && ly <= 18 || ly >= 154 && ly <= 158) && (lx % 32) is >= 14 and <= 18);
                    if (rivet)
                    {
                        r = 182; g = 176; b = 168;
                    }
                    else if (scratch > 0.78)
                    {
                        r += 32; g += 30; b += 26;
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateAtlasChestEraPng(string path, int w, int h)
    {
        // Concept-art 3x2 X-stamped reactive armor (ERA) center chest tiles!
        byte[] rgba = new byte[w * h * 4];
        int tileW = w / 3;
        int tileH = h / 2;

        for (int y = 0; y < h; y++)
        {
            int ly = y % tileH;
            double tv = (ly / (double)(tileH - 1)) * 2.0 - 1.0;
            for (int x = 0; x < w; x++)
            {
                int lx = x % tileW;
                double tu = (lx / (double)(tileW - 1)) * 2.0 - 1.0;
                double wear  = Fbm2(x / 24.0, y / 24.0, 1667);
                double brush = ((Hash2(x / 2, y) % 9) - 4) * 0.9;

                bool border = lx < 8 || lx >= tileW - 8 || ly < 10 || ly >= tileH - 10;
                double r, g, b;
                if (border)
                {
                    // Deep dark recessed tile perimeter gap
                    r = 28 + brush * 0.4; g = 30 + brush * 0.4; b = 34 + brush * 0.4;
                }
                else
                {
                    // Weathered desert-khaki metallic ERA brick face
                    r = 154 + (wear - 0.5) * 32.0 + brush;
                    g = 138 + (wear - 0.5) * 28.0 + brush;
                    b = 112 + (wear - 0.5) * 22.0 + brush;

                    // Crisp stamped diagonal X relief across each ERA tile!
                    double d1 = System.Math.Abs(tu - tv);
                    double d2 = System.Math.Abs(tu + tv);
                    double md = System.Math.Min(d1, d2);
                    if (md < 0.095)
                    {
                        r = 56 + brush; g = 58 + brush; b = 62 + brush;
                    }
                    else if (md < 0.135)
                    {
                        r = 192 + brush; g = 186 + brush; b = 176 + brush; // Bright metallic bevel edge
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateAtlasReactorGrillePng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int slotY = y % 48;
            for (int x = 0; x < w; x++)
            {
                double wear  = Fbm2(x / 24.0, y / 24.0, 1693);
                double brush = ((Hash2(x, y) % 9) - 4) * 0.9;
                bool border = x < 30 || x >= w - 30 || y < 22 || y >= h - 22;

                double r, g, b;
                if (border)
                {
                    // Soot-darkened forged bronze-steel reactor exhaust collar
                    r = 78 + (wear - 0.5) * 22.0 + brush;
                    g = 72 + (wear - 0.5) * 20.0 + brush;
                    b = 64 + (wear - 0.5) * 18.0 + brush;
                    if (((x >= 12 && x <= 18) || (x >= w - 18 && x <= w - 12)) && (y % 48) is >= 20 and <= 26)
                    {
                        r = 176; g = 166; b = 152;
                    }
                }
                else if (slotY < 14)
                {
                    // Warm dark-amber fusion reactor core thermal glow recessed deep inside vent slot!
                    double glow = 0.55 + 0.45 * System.Math.Sin((x / (double)w) * System.Math.PI);
                    r = 112 * glow + 26;
                    g =  54 * glow + 18;
                    b =  18 * glow + 14;
                }
                else if (slotY < 20)
                {
                    r = 142 + brush; g = 136 + brush; b = 128 + brush;
                }
                else
                {
                    r = 46 + (wear - 0.5) * 16.0 + brush;
                    g = 48 + (wear - 0.5) * 16.0 + brush;
                    b = 54 + (wear - 0.5) * 16.0 + brush;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Generates 2 concept-art metallic PBR textures specifically for the AS7-D Atlas heavy armored shoulder
    /// pauldrons (<c>atlas_shoulder_pauldron.png</c> and <c>atlas_shoulder_slate_rib.png</c>), while ensuring
    /// shared Atlas base metallic textures exist.
    /// </summary>
    public static int GenerateAtlasShoulderTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        if (!File.Exists(Path.Combine(texturesDir, "atlas_armor_khaki.png")))
            GenerateAtlasFootTextures(texturesDir);
        if (!File.Exists(Path.Combine(texturesDir, "atlas_shin_louver.png")))
            GenerateAtlasLowerLegTextures(texturesDir);

        GenerateAtlasShoulderPauldronPng(Path.Combine(texturesDir, "atlas_shoulder_pauldron.png"), 512, 512);
        GenerateAtlasShoulderSlateRibPng(Path.Combine(texturesDir, "atlas_shoulder_slate_rib.png"), 512, 512);
        return 2;
    }

    private static void GenerateAtlasShoulderPauldronPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)(h - 1);
            for (int x = 0; x < w; x++)
            {
                double wear    = Fbm2(x / 30.0, y / 30.0, 1721);
                double grime   = Fbm2(x / 18.0, y / 56.0, 1733);
                double scratch = Fbm2(x / 6.0,  y / 42.0, 1747);
                double brush   = ((Hash2(x / 2, y) % 9) - 4) * 1.0;

                // Weathered desert-khaki heavy pauldron armor grading subtly to warm bronze-umber near lower skirt
                double mud = System.Math.Clamp((v - 0.56) / 0.44, 0.0, 1.0);
                double r = (172 * (1.0 - mud * 0.34) + 108 * (mud * 0.34)) + (wear - 0.5) * 34.0 + (grime - 0.5) * 20.0 + brush;
                double g = (156 * (1.0 - mud * 0.36) +  88 * (mud * 0.36)) + (wear - 0.5) * 30.0 + (grime - 0.5) * 18.0 + brush;
                double b = (128 * (1.0 - mud * 0.42) +  66 * (mud * 0.42)) + (wear - 0.5) * 24.0 + (grime - 0.5) * 14.0 + brush;

                // Heavy recessed ballistic pauldron seams + subtle slate outer border stripe
                bool seamH = (y >= 166 && y <= 170) || (y >= 344 && y <= 348) || y < 5 || y >= h - 5;
                bool seamV = (x >= 254 && x <= 258) || x < 5 || x >= w - 5;
                bool bevel = y == 171 || y == 349 || x == 259 || y == 5 || x == 5;
                bool lowerStripe = y >= h - 42 && y < h - 10;

                if (seamH || seamV)
                {
                    r *= 0.35; g *= 0.35; b *= 0.38;
                }
                else if (lowerStripe)
                {
                    r = 82 + (wear - 0.5) * 22.0 + brush;
                    g = 88 + (wear - 0.5) * 22.0 + brush;
                    b = 98 + (wear - 0.5) * 20.0 + brush;
                }
                else if (bevel)
                {
                    r += 26; g += 24; b += 20;
                }
                else
                {
                    int lx = x % 256;
                    int ly = y % 174;
                    bool rivet = ((lx >= 14 && lx <= 18 || lx >= 238 && lx <= 242) && (ly % 32) is >= 14 and <= 18)
                              || ((ly >= 14 && ly <= 18 || ly >= 154 && ly <= 158) && (lx % 32) is >= 14 and <= 18);
                    if (rivet)
                    {
                        r = 184; g = 178; b = 170;
                    }
                    else if (scratch > 0.78)
                    {
                        r += 34; g += 32; b += 28;
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateAtlasShoulderSlateRibPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int band = y % 64;
            for (int x = 0; x < w; x++)
            {
                double wear    = Fbm2(x / 26.0, y / 26.0, 1759);
                double scratch = Fbm2(x / 6.0,  y / 40.0, 1777);
                double brush   = ((Hash2(x / 2, y) % 9) - 4) * 1.0;

                // Concept-art weathered blue-slate arched inner shoulder armor ribs!
                double r = 86 + (wear - 0.5) * 26.0 + brush;
                double g = 96 + (wear - 0.5) * 26.0 + brush;
                double b = 112 + (wear - 0.5) * 24.0 + brush;

                bool ribGroove = band < 7;
                bool ribHighlight = band >= 7 && band < 12;
                bool edgeFrame = x < 24 || x >= w - 24;

                if (ribGroove)
                {
                    r *= 0.34; g *= 0.36; b *= 0.40;
                }
                else if (ribHighlight)
                {
                    r += 34; g += 34; b += 34;
                }
                else if (edgeFrame)
                {
                    r = 128 + (wear - 0.5) * 24.0 + brush;
                    g = 118 + (wear - 0.5) * 22.0 + brush;
                    b = 102 + (wear - 0.5) * 18.0 + brush;
                    if (((x >= 9 && x <= 15) || (x >= w - 15 && x <= w - 9)) && band is >= 28 and <= 36)
                    {
                        r = 192; g = 190; b = 186;
                    }
                }
                else if (scratch > 0.78)
                {
                    r += 36; g += 36; b += 34;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Generates 2 concept-art metallic PBR textures specifically for the AS7-D Atlas upper/lower arm gauntlets
    /// and arm-mounted Medium Laser weapon pods (<c>atlas_arm_armor.png</c> and <c>atlas_laser_housing.png</c>),
    /// while ensuring shared Atlas base metallic textures exist.
    /// </summary>
    public static int GenerateAtlasArmTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        if (!File.Exists(Path.Combine(texturesDir, "atlas_armor_khaki.png")))
            GenerateAtlasFootTextures(texturesDir);
        if (!File.Exists(Path.Combine(texturesDir, "atlas_shin_louver.png")))
            GenerateAtlasLowerLegTextures(texturesDir);

        GenerateAtlasArmArmorPng(Path.Combine(texturesDir, "atlas_arm_armor.png"), 512, 512);
        GenerateAtlasLaserHousingPng(Path.Combine(texturesDir, "atlas_laser_housing.png"), 512, 512);
        return 2;
    }

    private static void GenerateAtlasArmArmorPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)(h - 1);
            for (int x = 0; x < w; x++)
            {
                double wear    = Fbm2(x / 28.0, y / 28.0, 1811);
                double grime   = Fbm2(x / 18.0, y / 52.0, 1823);
                double scratch = Fbm2(x / 6.0,  y / 38.0, 1831);
                double brush   = ((Hash2(x / 2, y) % 9) - 4) * 1.0;

                // Weathered desert-khaki gauntlet plating grading toward battle-worn bronze-umber lower edge
                double mud = System.Math.Clamp((v - 0.50) / 0.50, 0.0, 1.0);
                double r = (170 * (1.0 - mud * 0.36) + 106 * (mud * 0.36)) + (wear - 0.5) * 34.0 + (grime - 0.5) * 20.0 + brush;
                double g = (154 * (1.0 - mud * 0.38) +  86 * (mud * 0.38)) + (wear - 0.5) * 30.0 + (grime - 0.5) * 18.0 + brush;
                double b = (126 * (1.0 - mud * 0.44) +  64 * (mud * 0.44)) + (wear - 0.5) * 24.0 + (grime - 0.5) * 14.0 + brush;

                bool seamH = (y >= 170 && y <= 174) || (y >= 342 && y <= 346) || y < 5 || y >= h - 5;
                bool seamV = (x >= 254 && x <= 258) || x < 5 || x >= w - 5;
                bool bevel = y == 175 || y == 347 || x == 259 || y == 5 || x == 5;

                if (seamH || seamV)
                {
                    r *= 0.35; g *= 0.35; b *= 0.38;
                }
                else if (bevel)
                {
                    r += 24; g += 22; b += 18;
                }
                else
                {
                    int lx = x % 256;
                    int ly = y % 172;
                    bool rivet = ((lx >= 14 && lx <= 18 || lx >= 238 && lx <= 242) && (ly % 32) is >= 14 and <= 18)
                              || ((ly >= 14 && ly <= 18 || ly >= 154 && ly <= 158) && (lx % 32) is >= 14 and <= 18);
                    if (rivet)
                    {
                        r = 184; g = 178; b = 170;
                    }
                    else if (scratch > 0.77)
                    {
                        r += 34; g += 32; b += 28;
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateAtlasLaserHousingPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double wear    = Fbm2(x / 24.0, y / 24.0, 1847);
                double scratch = Fbm2(x / 6.0,  y / 38.0, 1861);
                double brush   = ((Hash2(x / 2, y) % 9) - 4) * 0.9;

                // Military-industrial dark blue-slate & forged gunmetal laser emitter housing
                double r = 64 + (wear - 0.5) * 22.0 + brush;
                double g = 72 + (wear - 0.5) * 22.0 + brush;
                double b = 84 + (wear - 0.5) * 22.0 + brush;

                bool border = x < 18 || x >= w - 18 || y < 18 || y >= h - 18;
                bool seamH = (y >= 126 && y <= 130) || (y >= 382 && y <= 386);
                bool hazardBand = y >= 404 && y <= 434 && x >= 32 && x < w - 32;
                bool copperCooling = y >= 152 && y <= 358 && x >= 36 && x < w - 36 && (y % 22) < 9;

                if (border)
                {
                    r = 46 + brush; g = 50 + brush; b = 58 + brush;
                    if (((x >= 7 && x <= 11) || (x >= w - 11 && x <= w - 7)) && (y % 48) is >= 20 and <= 26)
                    {
                        r = 188; g = 186; b = 184;
                    }
                }
                else if (seamH)
                {
                    r = 22; g = 24; b = 28;
                }
                else if (hazardBand)
                {
                    // High-voltage laser emitter amber/black diagonal caution stripe!
                    bool stripe = (((x + y) / 18) % 2) == 0;
                    r = stripe ? 204 : 30;
                    g = stripe ? 148 : 32;
                    b = stripe ?  34 : 34;
                }
                else if (copperCooling)
                {
                    // Forged copper-bronze thermal dissipation fin ribs
                    r = 152 + brush; g = 104 + brush * 0.8; b = 62 + brush * 0.6;
                }
                else if (scratch > 0.78)
                {
                    r += 34; g += 34; b += 34;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    /// <summary>
    /// Generates 3 darker, high-detail concept-art metallic PBR textures specifically for the AS7-D Atlas
    /// Battle-Fists and Anti-Missile System (<c>atlas_hand_dark_armor.png</c>, <c>atlas_hand_knuckle_steel.png</c>,
    /// and <c>atlas_ams_dark_steel.png</c>) so the hands and AMS stand out sharply against the khaki-umber chassis.
    /// </summary>
    public static int GenerateAtlasHandsAndAmsTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        if (!File.Exists(Path.Combine(texturesDir, "atlas_armor_khaki.png")))
            GenerateAtlasFootTextures(texturesDir);
        if (!File.Exists(Path.Combine(texturesDir, "atlas_shin_louver.png")))
            GenerateAtlasLowerLegTextures(texturesDir);

        GenerateAtlasHandDarkArmorPng(Path.Combine(texturesDir, "atlas_hand_dark_armor.png"), 512, 512);
        GenerateAtlasHandKnuckleSteelPng(Path.Combine(texturesDir, "atlas_hand_knuckle_steel.png"), 512, 512);
        GenerateAtlasAmsDarkSteelPng(Path.Combine(texturesDir, "atlas_ams_dark_steel.png"), 512, 512);
        return 3;
    }

    private static void GenerateAtlasHandDarkArmorPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double wear    = Fbm2(x / 24.0, y / 24.0, 1901);
                double dust    = Fbm2(x / 18.0, y / 44.0, 1913);
                double scratch = Fbm2(x / 5.0,  y / 32.0, 1931);
                double brush   = ((Hash2(x / 2, y) % 9) - 4) * 1.1;

                // Dark blackened charcoal-gunmetal battle-fist dorsal armor (much darker than khaki gauntlets!)
                double r = 54 + (wear - 0.5) * 24.0 + dust * 10.0 + brush;
                double g = 56 + (wear - 0.5) * 22.0 + dust *  8.0 + brush;
                double b = 62 + (wear - 0.5) * 22.0 + dust *  4.0 + brush;

                // Heavy forged metacarpal armor panel seams & diagonal impact chamfers
                bool seamH = (y >= 126 && y <= 130) || (y >= 254 && y <= 258) || (y >= 382 && y <= 386) || y < 6 || y >= h - 6;
                bool seamV = (x >= 168 && x <= 172) || (x >= 340 && x <= 344) || x < 6 || x >= w - 6;
                bool edgeChip = y == 131 || y == 259 || y == 387 || x == 173 || x == 345 || y == 6 || x == 6;

                if (seamH || seamV)
                {
                    r = 18; g = 19; b = 22;
                }
                else if (edgeChip)
                {
                    // Bright battle-scuffed bare forged steel highlights along armor ridges!
                    r = 148 + brush; g = 152 + brush; b = 158 + brush;
                }
                else
                {
                    // Subtle warm battle-dust pooled near seam corners + crisp titanium hex-rivets
                    int lx = x % 172;
                    int ly = y % 128;
                    bool rivet = ((lx >= 12 && lx <= 16) || (lx >= 156 && lx <= 160)) && ((ly >= 12 && ly <= 16) || (ly >= 110 && ly <= 114));
                    bool stencil = y >= 218 && y <= 230 && x >= 204 && x <= 308 && ((x / 10) % 2 == 0);
                    if (rivet)
                    {
                        r = 166; g = 168; b = 172;
                    }
                    else if (stencil)
                    {
                        r = 176; g = 118; b = 34; // Subtle amber hydraulic warning tick bar
                    }
                    else if (scratch > 0.76)
                    {
                        // Heavy melee-combat silver steel scratches across fist armor!
                        r += 58; g += 60; b += 62;
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateAtlasHandKnuckleSteelPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)(h - 1);
            for (int x = 0; x < w; x++)
            {
                double wear    = Fbm2(x / 20.0, y / 20.0, 1949);
                double scratch = Fbm2(x / 5.0,  y / 28.0, 1973);
                double brush   = ((Hash2(x, y / 2) % 9) - 4) * 1.1;

                // Deep dark forged iron-titanium finger/knuckle plating with high-contrast impact bevels
                double r = 46 + (wear - 0.5) * 22.0 + brush;
                double g = 49 + (wear - 0.5) * 22.0 + brush;
                double b = 55 + (wear - 0.5) * 22.0 + brush;

                bool border = x < 16 || x >= w - 16 || y < 16 || y >= h - 16;
                bool knuckleRidge = System.Math.Abs(v - 0.5) < 0.08;
                bool gripGroove = (y > 360) && ((x % 24) < 8);

                if (border)
                {
                    r = 26 + brush; g = 28 + brush; b = 32 + brush;
                    if (x == 15 || x == w - 16 || y == 15 || y == h - 16) { r = 132; g = 136; b = 142; }
                }
                else if (knuckleRidge)
                {
                    // Battle-worn bright brushed-titanium knuckle impact strike ridge!
                    r = 128 + (wear - 0.5) * 30.0 + brush;
                    g = 132 + (wear - 0.5) * 30.0 + brush;
                    b = 138 + (wear - 0.5) * 28.0 + brush;
                }
                else if (gripGroove)
                {
                    r = 24; g = 26; b = 30;
                }
                else if (((x >= 32 && x <= 38) || (x >= w - 38 && x <= w - 32)) && ((y >= 40 && y <= 46) || (y >= h - 46 && y <= h - 40)))
                {
                    r = 178; g = 142; b = 90; // Bronze hinge pin rivets
                }
                else if (scratch > 0.75)
                {
                    r += 54; g += 56; b += 58;
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateAtlasAmsDarkSteelPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double wear    = Fbm2(x / 24.0, y / 24.0, 1987);
                double scratch = Fbm2(x / 6.0,  y / 38.0, 1993);
                double brush   = ((Hash2(x / 2, y) % 9) - 4) * 1.0;

                // Dark matte tactical charcoal-slate Anti-Missile System defense pod armor
                double r = 46 + (wear - 0.5) * 20.0 + brush;
                double g = 50 + (wear - 0.5) * 20.0 + brush;
                double b = 58 + (wear - 0.5) * 20.0 + brush;

                bool seamH = (y >= 120 && y <= 124) || (y >= 376 && y <= 380) || y < 6 || y >= h - 6;
                bool seamV = (x >= 254 && x <= 258) || x < 6 || x >= w - 6;
                bool hazardBar = y >= 408 && y <= 446 && x >= 28 && x < w - 28;
                bool redAccent = y >= 54 && y <= 76 && x >= 36 && x < w - 36;
                bool ventSlot  = y >= 164 && y <= 340 && x >= 44 && x < 224 && (y % 22) < 9;

                if (seamH || seamV)
                {
                    r = 18; g = 20; b = 24;
                }
                else if (hazardBar)
                {
                    bool stripe = (((x + y) / 20) % 2) == 0;
                    r = stripe ? 208 : 26;
                    g = stripe ? 152 : 28;
                    b = stripe ?  30 : 32;
                }
                else if (redAccent)
                {
                    // High-contrast crimson CIWS defense warning band
                    r = 166 + brush; g = 36 + brush; b = 34 + brush;
                }
                else if (ventSlot)
                {
                    r = 20; g = 22; b = 26;
                }
                else
                {
                    bool rivet = ((x >= 18 && x <= 22) || (x >= w - 22 && x <= w - 18)) && (y % 48) is >= 20 and <= 26;
                    if (rivet)
                    {
                        r = 172; g = 174; b = 178;
                    }
                    else if (scratch > 0.78)
                    {
                        r += 44; g += 44; b += 46;
                    }
                }

                SetPixel(rgba, w, x, y, r, g, b, 255);
            }
        }
        WriteRgbaPng(path, w, h, rgba);
    }

    private static readonly object PngWriteLock = new();

    /// <summary>
    /// Writes a standard uncompressed-filter RGBA PNG using .NET ZLibStream + IEEE CRC32 (zero external dependencies).
    /// </summary>
    public static void WriteRgbaPng(string path, int width, int height, byte[] rgba)
    {
        byte[] pngBytes;
        using (var ms = new MemoryStream(width * height))
        {
            // PNG Signature
            ms.Write([137, 80, 78, 71, 13, 10, 26, 10]);

            // IHDR
            byte[] ihdr = new byte[13];
            BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0, 4), width);
            BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4, 4), height);
            ihdr[8] = 8; // bit depth
            ihdr[9] = 6; // color type RGBA
            ihdr[10] = 0; ihdr[11] = 0; ihdr[12] = 0;
            WriteChunk(ms, "IHDR", ihdr);

            // IDAT (filter byte 0 per scanline + RGBA bytes compressed with ZLib)
            byte[] rawScanlines = new byte[height * (1 + width * 4)];
            int rowBytes = width * 4;
            for (int y = 0; y < height; y++)
            {
                int dst = y * (1 + rowBytes);
                rawScanlines[dst] = 0;
                Buffer.BlockCopy(rgba, y * rowBytes, rawScanlines, dst + 1, rowBytes);
            }

            byte[] compressed;
            using (var cms = new MemoryStream())
            {
                using (var zlib = new ZLibStream(cms, CompressionLevel.Fastest, leaveOpen: true))
                    zlib.Write(rawScanlines, 0, rawScanlines.Length);
                compressed = cms.ToArray();
            }
            WriteChunk(ms, "IDAT", compressed);

            // IEND
            WriteChunk(ms, "IEND", []);
            pngBytes = ms.ToArray();
        }

        lock (PngWriteLock)
        {
            string tmp = path + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp";
            File.WriteAllBytes(tmp, pngBytes);
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    File.Move(tmp, path, overwrite: true);
                    return;
                }
                catch (IOException) when (attempt < 4)
                {
                    Thread.Sleep(25 * (attempt + 1));
                }
            }
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }

    private static void WriteChunk(Stream s, string type, byte[] data)
    {
        byte[] lenBuf = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(lenBuf, data.Length);
        s.Write(lenBuf);

        byte[] typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
        s.Write(typeBytes);
        if (data.Length > 0) s.Write(data);

        uint crc = ComputeCrc32(typeBytes, data);
        byte[] crcBuf = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crcBuf, crc);
        s.Write(crcBuf);
    }

    private static readonly uint[] CrcTable = BuildCrcTable();
    private static uint[] BuildCrcTable()
    {
        var t = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            t[n] = c;
        }
        return t;
    }

    private static uint ComputeCrc32(byte[] a, byte[] b)
    {
        uint c = 0xFFFFFFFFu;
        foreach (byte x in a) c = CrcTable[(c ^ x) & 0xFF] ^ (c >> 8);
        foreach (byte x in b) c = CrcTable[(c ^ x) & 0xFF] ^ (c >> 8);
        return c ^ 0xFFFFFFFFu;
    }
}
