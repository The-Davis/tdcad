namespace Tdcad.Core.Interop.LDraw;

/// <summary>
/// Procedural RGBA PNG texture generator for reusable aerospace weapons (`models/Weapons/textures`)
/// and the modernized **Sabutai Heavy OmniFighter** across 4 faction color variants
/// (`clanred`, `clanteal`, `jadefalcon`, `stealth`).
/// </summary>
public static class SabutaiTextureGenerator
{
    public sealed record SabutaiVariantPalette(
        string Key,
        string DisplayName,
        byte BaseR, byte BaseG, byte BaseB,
        byte AccentR, byte AccentG, byte AccentB,
        byte TrimR, byte TrimG, byte TrimB,
        byte BellyR, byte BellyG, byte BellyB,
        bool MetallicStealth = false);

    public static readonly SabutaiVariantPalette[] Variants =
    [
        // 1. Hero Matt Plog cutaway scheme: pearl ceramic white + bold Crimson Red stripes + light steel belly
        new("clanred",    "Clan Red / Pearl White (TRO Cutaway)", 230, 233, 238, 192,  32,  36, 178, 184, 192, 168, 174, 186),
        // 2. Classic LDraw BattleTech Turquoise Teal & Metallic Silver
        new("clanteal",   "Classic Turquoise Teal / Silver",       46, 168, 174, 186, 196, 204,  52,  66,  78, 134, 146, 156),
        // 3. Clan Jade Falcon Emerald Green & Amber Gold
        new("jadefalcon", "Clan Jade Falcon Emerald / Gold",       48, 114,  68, 214, 158,  34,  44,  52,  48,  66,  82,  70),
        // 4. Special Operations Matte Stealth Obsidian & Slate Blue
        new("stealth",    "Stealth Obsidian / Low-Vis Slate",      38,  42,  50,  76,  94, 116, 204, 140,  28,  28,  31,  37, MetallicStealth: true)
    ];

    public static void GenerateWeaponTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        GenerateWeaponTitaniumPng(Path.Combine(texturesDir, "weapon_barrel_titanium.png"), 512, 512);
        GenerateErPpcCoilPng(Path.Combine(texturesDir, "weapon_erppc_coil.png"), 512, 512);
        GenerateStripedBombPng(Path.Combine(texturesDir, "weapon_bomb_striped.png"), 512, 512);
        GenerateAaMissileBodyPng(Path.Combine(texturesDir, "weapon_missile_body.png"), 512, 512);
    }

    public static void GenerateSabutaiTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        GenerateCockpitAvionicsPng(Path.Combine(texturesDir, "sabutai_cockpit_avionics.png"), 512, 256);
        GenerateGearBayPrimerPng(Path.Combine(texturesDir, "sabutai_gear_bay.png"), 512, 512);
        GenerateTireTreadPng(Path.Combine(texturesDir, "sabutai_tire_tread.png"), 256, 256);
        GenerateThrusterGlowPng(Path.Combine(texturesDir, "sabutai_thruster_glow.png"), 512, 512);
        GenerateIntakeLouversPng(Path.Combine(texturesDir, "sabutai_intake_louvers.png"), 512, 512);

        foreach (var v in Variants)
        {
            GenerateHullLiveryPng(Path.Combine(texturesDir, $"sabutai_{v.Key}_hull.png"), 512, 512, v);
            GenerateWingLiveryPng(Path.Combine(texturesDir, $"sabutai_{v.Key}_wing.png"), 512, 512, v);
            GenerateTailLiveryPng(Path.Combine(texturesDir, $"sabutai_{v.Key}_tail.png"), 512, 512, v);
        }
    }

    // -------------------------------------------------------------------------
    // SHARED PIXEL HELPERS
    // -------------------------------------------------------------------------
    private static void SetPixel(byte[] rgba, int w, int h, int x, int y, double r, double g, double b, byte a = 255)
    {
        if ((uint)x >= (uint)w || (uint)y >= (uint)h) return;
        int idx = (y * w + x) * 4;
        rgba[idx + 0] = (byte)System.Math.Clamp((int)System.Math.Round(r), 0, 255);
        rgba[idx + 1] = (byte)System.Math.Clamp((int)System.Math.Round(g), 0, 255);
        rgba[idx + 2] = (byte)System.Math.Clamp((int)System.Math.Round(b), 0, 255);
        rgba[idx + 3] = a;
    }

    private static double HashNoise(int x, int y)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFF) / 65535.0;
        }
    }

    // -------------------------------------------------------------------------
    // WEAPON TEXTURES
    // -------------------------------------------------------------------------
    private static void GenerateWeaponTitaniumPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = 1.0 - y / (double)(h - 1);
            // Subtle muzzle heat tinting near top V (v -> 1.0)
            double heat = v > 0.78 ? (v - 0.78) / 0.22 : 0.0;
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)(w - 1);
                double grain = (HashNoise(x / 2, y) - 0.5) * 14.0;
                double r = 138 + grain + heat * 26.0;
                double g = 144 + grain + heat * 6.0;
                double b = 154 + grain - heat * 18.0;

                // Circumferential seam grooves & longitudinal panel splits
                bool seamH = (y % 64 < 2) || (System.Math.Abs(y - h * 0.5) < 2);
                bool seamV = (x % 128 < 2);
                if (seamH || seamV) { r *= 0.48; g *= 0.48; b *= 0.50; }
                else if (y % 64 == 2 || x % 128 == 2) { r += 20; g += 20; b += 22; }

                // Caution yellow band near base (v in 0.14..0.19)
                if (v is > 0.14 and < 0.19)
                {
                    bool stripe = ((x + y) / 14) % 2 == 0;
                    r = stripe ? 218 : 34;
                    g = stripe ? 170 : 36;
                    b = stripe ? 32 : 42;
                }

                // Cooling vent slots in middle jacket
                if (v is > 0.42 and < 0.62 && (x % 32 is >= 6 and <= 18) && (y % 24 is >= 5 and <= 14))
                {
                    r = 38; g = 42; b = 48;
                }

                // Micro-rivets along horizontal panel lines
                if ((y % 64 == 8 || y % 64 == 56) && (x % 16 == 8))
                {
                    r *= 0.68; g *= 0.68; b *= 0.72;
                }

                SetPixel(rgba, w, h, x, y, r, g, b);
            }
        }
        IndustrialTextureGenerator.WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateErPpcCoilPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = 1.0 - y / (double)(h - 1);
            for (int x = 0; x < w; x++)
            {
                double grain = (HashNoise(x, y / 2) - 0.5) * 10.0;
                double r = 52 + grain, g = 58 + grain, b = 68 + grain;

                // Machined copper accelerator traces
                if (x % 64 is >= 26 and <= 36)
                {
                    r = 178 + grain; g = 114 + grain * 0.6; b = 64 + grain * 0.4;
                }

                // Glowing cobalt-cyan ionizing magnetic ring slits every 96px
                int band = y % 96;
                if (band is >= 42 and <= 50)
                {
                    double pulse = 1.0 - System.Math.Abs(band - 46) / 5.0;
                    r = 45 + pulse * 90;
                    g = 175 + pulse * 75;
                    b = 255;
                }
                else if (band is 40 or 52 || (x % 64 == 2))
                {
                    r *= 0.45; g *= 0.45; b *= 0.50;
                }

                SetPixel(rgba, w, h, x, y, r, g, b);
            }
        }
        IndustrialTextureGenerator.WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateStripedBombPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = 1.0 - y / (double)(h - 1);
            for (int x = 0; x < w; x++)
            {
                double n = (HashNoise(x / 2, y / 2) - 0.5) * 9.0;
                double r = 232 + n, g = 235 + n, b = 239 + n;

                // Forward bright lime-green warhead band + secondary amber-yellow guidance band (honoring cutaway!)
                if (v is > 0.62 and < 0.72)
                {
                    r = 68 + n; g = 212 + n; b = 58 + n;
                }
                else if (v is > 0.46 and < 0.54)
                {
                    r = 228 + n; g = 172 + n; b = 28 + n;
                }
                else if (v is > 0.14 and < 0.19)
                {
                    r = 56; g = 62; b = 70; // Dark lug mount band
                }

                // Panel lines & fasteners
                if (y % 84 < 2 || x % 128 < 2) { r *= 0.55; g *= 0.55; b *= 0.58; }
                SetPixel(rgba, w, h, x, y, r, g, b);
            }
        }
        IndustrialTextureGenerator.WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateAaMissileBodyPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = 1.0 - y / (double)(h - 1);
            for (int x = 0; x < w; x++)
            {
                double n = (HashNoise(x / 2, y / 2) - 0.5) * 8.0;
                double r = 222 + n, g = 226 + n, b = 232 + n;
                if (v is > 0.72 and < 0.77) { r = 224; g = 172; b = 24; } // Warhead band
                else if (v is > 0.30 and < 0.34) { r = 178; g = 42; b = 38; } // Motor hazard band
                else if (v < 0.24) { r = 64 + n; g = 68 + n; b = 76 + n; } // Aft graphite motor section
                if (y % 64 < 2 || x % 128 < 2) { r *= 0.58; g *= 0.58; b *= 0.62; }
                SetPixel(rgba, w, h, x, y, r, g, b);
            }
        }
        IndustrialTextureGenerator.WriteRgbaPng(path, w, h, rgba);
    }

    // -------------------------------------------------------------------------
    // SABUTAI LIVERY & AEROSPACE SUBSYSTEM TEXTURES
    // -------------------------------------------------------------------------
    private static void GenerateHullLiveryPng(string path, int w, int h, SabutaiVariantPalette p)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)(h - 1);
            // Subtle aft thruster soot gradient near v < 0.14
            double soot = v < 0.14 ? (1.0 - v / 0.14) * 0.28 : 0.0;
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)(w - 1);
                double n = (HashNoise(x / 2, y / 2) - 0.5) * (p.MetallicStealth ? 10.0 : 12.0);

                // U in [0,1] wraps around perimeter: ~0.5 = dorsal spine, 0/1 = ventral belly, 0.25/0.75 = side chines
                double distSpine = System.Math.Abs(u - 0.5);
                double distChineL = System.Math.Abs(u - 0.22);
                double distChineR = System.Math.Abs(u - 0.78);
                bool isSpineTrim = distSpine < 0.035 && v > 0.15 && v < 0.88;
                bool isChineAccent = (distChineL < 0.055 || distChineR < 0.055) && v > 0.20 && v < 0.92;
                bool isBelly = u < 0.16 || u > 0.84;

                double r = isBelly ? p.BellyR : p.BaseR;
                double g = isBelly ? p.BellyG : p.BaseG;
                double b = isBelly ? p.BellyB : p.BaseB;

                if (isChineAccent)
                {
                    r = p.AccentR; g = p.AccentG; b = p.AccentB;
                }
                else if (isSpineTrim)
                {
                    r = p.TrimR; g = p.TrimG; b = p.TrimB;
                }

                // Checkerboard / micro-panel modulation
                int px = x / 64, py = y / 64;
                double panelBias = (HashNoise(px, py) - 0.5) * 14.0;
                r += n + panelBias; g += n + panelBias; b += n + panelBias;

                // Soot weathering aft
                r *= (1.0 - soot); g *= (1.0 - soot); b *= (1.0 - soot * 0.92);

                // Panel grid seams & directional bevel highlights
                bool seam = (x % 64 < 2) || (y % 64 < 2);
                bool bevel = !seam && (x % 64 == 2 || y % 64 == 2);
                if (seam) { r *= 0.56; g *= 0.56; b *= 0.59; }
                else if (bevel) { r += 16; g += 16; b += 18; }

                // Rivet dots near seams
                if (!seam && (x % 64 == 7 || x % 64 == 57) && (y % 16 == 8))
                {
                    r *= 0.76; g *= 0.76; b *= 0.78;
                }

                // Occasional louvered maintenance grilles on mid-dorsal flanks
                if ((distSpine is > 0.08 and < 0.13) && (v is > 0.30 and < 0.42) && (y % 8 < 3))
                {
                    r *= 0.45; g *= 0.45; b *= 0.48;
                }

                SetPixel(rgba, w, h, x, y, r, g, b);
            }
        }
        IndustrialTextureGenerator.WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateWingLiveryPng(string path, int w, int h, SabutaiVariantPalette p)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = y / (double)(h - 1); // 0 = trailing edge, 1 = leading edge
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)(w - 1); // 0 = wing root, 1 = wingtip
                double n = (HashNoise(x / 2, y / 2) - 0.5) * 12.0;
                double panelBias = (HashNoise(x / 64, y / 48) - 0.5) * 14.0;

                double r = p.BaseR, g = p.BaseG, b = p.BaseB;

                // Bold diagonal tactical squadron band swept across main wing (honoring Images 1 & 2!)
                double stripeCenter = 0.46 + (u - 0.5) * 0.28;
                bool isSquadronStripe = System.Math.Abs(v - stripeCenter) < 0.14 && u > 0.08 && u < 0.86;
                bool isTipAccent = u > 0.90 && v > 0.32 && v < 0.76;
                bool isLeadingCarbon = v > 0.94;
                bool isFlapTrim = v < 0.15;

                if (isLeadingCarbon)
                {
                    r = 46; g = 50; b = 58;
                }
                else if (isSquadronStripe || isTipAccent)
                {
                    r = p.AccentR; g = p.AccentG; b = p.AccentB;
                }
                else if (isFlapTrim)
                {
                    r = p.TrimR; g = p.TrimG; b = p.TrimB;
                }

                r += n + panelBias; g += n + panelBias; b += n + panelBias;

                // Panel grid & flap hinge line
                bool hinge = System.Math.Abs(v - 0.15) < 0.006;
                bool seam = hinge || (x % 64 < 2) || (y % 48 < 2);
                if (seam) { r *= 0.54; g *= 0.54; b *= 0.57; }
                else if (x % 64 == 2 || y % 48 == 2) { r += 14; g += 14; b += 16; }

                // Caution yellow hardpoint inspection stencil near u = 0.36..0.58, v = 0.70..0.73
                if (u is > 0.36 and < 0.58 && v is > 0.71 and < 0.735)
                {
                    r = 216; g = 164; b = 28;
                }

                SetPixel(rgba, w, h, x, y, r, g, b);
            }
        }
        IndustrialTextureGenerator.WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateTailLiveryPng(string path, int w, int h, SabutaiVariantPalette p)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = 1.0 - y / (double)(h - 1); // OpenGL V=0 is root, V=1 is fin tip
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)(w - 1);
                double n = (HashNoise(x / 2, y / 2) - 0.5) * 10.0;
                double r = p.BaseR, g = p.BaseG, b = p.BaseB;

                // Bold accent fin-tip flash (honoring Image 1 red stabilizer tip!)
                if (v > 0.80)
                {
                    r = p.AccentR; g = p.AccentG; b = p.AccentB;
                }
                else if (u < 0.22)
                {
                    r = p.TrimR; g = p.TrimG; b = p.TrimB; // Rudder panel
                }

                r += n; g += n; b += n;
                if (System.Math.Abs(u - 0.22) < 0.008 || x % 64 < 2 || y % 64 < 2)
                {
                    r *= 0.55; g *= 0.55; b *= 0.58;
                }
                SetPixel(rgba, w, h, x, y, r, g, b);
            }
        }
        IndustrialTextureGenerator.WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateCockpitAvionicsPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double r = 16, g = 22, b = 26;
                // 3 MFD screens across panel
                foreach (int cx in new[] { 96, 256, 416 })
                {
                    int dx = x - cx, dy = y - 128;
                    if (System.Math.Abs(dx) < 58 && System.Math.Abs(dy) < 76)
                    {
                        r = 8; g = 34; b = 28;
                        double dist = System.Math.Sqrt(dx * dx + dy * dy);
                        if (System.Math.Abs(dx) > 54 || System.Math.Abs(dy) > 72) { r = 42; g = 48; b = 52; }
                        else if (System.Math.Abs(dist - 36) < 2.2 || System.Math.Abs(dist - 18) < 1.8)
                        {
                            r = 32; g = 238; b = 175;
                        }
                        else if (System.Math.Abs(dy) < 2 || System.Math.Abs(dx) < 2)
                        {
                            r = 22; g = 186; b = 128;
                        }
                        else if (cx == 256 && dy is > -48 and < -20 && (dx % 12 is >= -2 and <= 2))
                        {
                            r = 248; g = 172; b = 36; // Amber status ticks
                        }
                    }
                }
                SetPixel(rgba, w, h, x, y, r, g, b);
            }
        }
        IndustrialTextureGenerator.WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateGearBayPrimerPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double n = (HashNoise(x / 2, y / 2) - 0.5) * 14.0;
                double r = 178 + n, g = 186 + n, b = 72 + n;
                if (x % 48 < 5 || y % 48 < 5) { r *= 0.72; g *= 0.72; b *= 0.68; }
                if ((x + y) % 128 < 3) { r = 92; g = 98; b = 104; }
                SetPixel(rgba, w, h, x, y, r, g, b);
            }
        }
        IndustrialTextureGenerator.WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateTireTreadPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double n = (HashNoise(x, y) - 0.5) * 10.0;
                double r = 36 + n, g = 38 + n, b = 42 + n;
                if (x % 32 < 4 || ((x + y) % 24 < 3)) { r *= 0.55; g *= 0.55; b *= 0.58; }
                SetPixel(rgba, w, h, x, y, r, g, b);
            }
        }
        IndustrialTextureGenerator.WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateThrusterGlowPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        double half = (w - 1) * 0.5;
        for (int y = 0; y < h; y++)
        {
            double dy = (y - half) / half;
            for (int x = 0; x < w; x++)
            {
                double dx = (x - half) / half;
                double rad = System.Math.Min(1.0, System.Math.Sqrt(dx * dx + dy * dy));
                double core = System.Math.Pow(1.0 - rad, 1.45);
                double ring = System.Math.Exp(-System.Math.Pow((rad - 0.68) / 0.11, 2.0));
                double r = 24 + core * 225 + ring * 55;
                double g = 115 + core * 140 + ring * 145;
                double b = 225 + core * 30 + ring * 30;
                SetPixel(rgba, w, h, x, y, r, g, b);
            }
        }
        IndustrialTextureGenerator.WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateIntakeLouversPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int slot = y % 36;
                double r, g, b;
                if (slot < 10) { r = 132; g = 140; b = 152; }      // Titanium vane leading lip
                else if (slot < 14) { r = 74; g = 80; b = 88; }   // Bevel
                else { r = 18; g = 20; b = 26; }                  // Deep shadowed intake throat
                if (x < 10 || x > w - 11 || x % 128 < 3) { r *= 0.65; g *= 0.65; b *= 0.68; }
                SetPixel(rgba, w, h, x, y, r, g, b);
            }
        }
        IndustrialTextureGenerator.WriteRgbaPng(path, w, h, rgba);
    }
}
