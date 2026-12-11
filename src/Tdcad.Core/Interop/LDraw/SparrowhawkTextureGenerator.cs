namespace Tdcad.Core.Interop.LDraw;

/// <summary>
/// Procedural RGBA PNG texture generator for the modernized **SPR-H5 Sparrowhawk Interceptor**
/// (`models/Aerospace/Fighters/Sparrowhawk/textures`) and reusable Inner Sphere aerospace laser weapons
/// (`models/Weapons/textures/weapon_is_laser_metal.png`).
/// Features brushed bare-metal aluminum/titanium panels, red-and-white checkerboard squadron
/// markings, `"AS 404"` forward boom stencils, intake compressor blades, avionics, and tire treads.
/// </summary>
public static class SparrowhawkTextureGenerator
{
    public const int GeneratedAircraftTextureCount = 9;
    public const int GeneratedWeaponTextureCount   = 1;

    public static void GenerateAllTextures(string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        GenerateMetalBoomPng(Path.Combine(texturesDir, "sparrowhawk_metal_boom.png"), 512, 512);
        GenerateMetalWingPng(Path.Combine(texturesDir, "sparrowhawk_metal_wing.png"), 512, 512);
        GenerateMetalTailPng(Path.Combine(texturesDir, "sparrowhawk_metal_tail.png"), 512, 512);
        GenerateMetalPodPng(Path.Combine(texturesDir, "sparrowhawk_metal_pod.png"), 512, 512);
        GenerateIntakeFanPng(Path.Combine(texturesDir, "sparrowhawk_intake_fan.png"), 512, 512);
        GenerateCockpitAvionicsPng(Path.Combine(texturesDir, "sparrowhawk_cockpit_avionics.png"), 512, 256);
        GenerateGearBayPrimerPng(Path.Combine(texturesDir, "sparrowhawk_gear_bay.png"), 512, 512);
        GenerateTireTreadPng(Path.Combine(texturesDir, "sparrowhawk_tire_tread.png"), 256, 256);
        GenerateThrusterGlowPng(Path.Combine(texturesDir, "sparrowhawk_thruster_glow.png"), 512, 512);
    }

    public static void GenerateIsWeaponTextures(string weaponTexturesDir)
    {
        Directory.CreateDirectory(weaponTexturesDir);
        GenerateIsLaserMetalPng(Path.Combine(weaponTexturesDir, "weapon_is_laser_metal.png"), 512, 512);
    }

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

    /// <summary>
    /// Brushed bare-metal boom plating:
    ///   - V in [0.00..0.74]: circumferential wrapped cylinder body from aft (V=0.00) to forward (V=0.74),
    ///     with aft heat-bluing, metallic panel grid, and bold red-and-white checkerboard band in V in [0.24..0.38].
    ///   - V in [0.76..1.00]: upright side-flank nameplate banner carrying the iconic stacked "AS 404" stencil
    ///     on brushed metal so side-flank quads render `"AS 404"` crisply and upright on both booms.
    /// </summary>
    private static void GenerateMetalBoomPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = 1.0 - y / (double)(h - 1); // OpenGL V=0 bottom, V=1 top
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)(w - 1);
                // Fine longitudinal metallic brushing + subtle panel-to-panel tonal shift
                double brush = (HashNoise(x, y / 2) - 0.5) * 16.0;
                double panelTint = (HashNoise(x / 64, y / 64) - 0.5) * 18.0;
                double baseVal = 198.0 + brush + panelTint;
                double r = baseVal - 3.0;
                double g = baseVal + 1.0;
                double b = baseVal + 8.0;

                if (v < 0.75)
                {
                    // Aft fusion heat tinting near exhaust bell (v < 0.12)
                    if (v < 0.12)
                    {
                        double heat = (0.12 - v) / 0.12;
                        r -= heat * 32.0;
                        g -= heat * 40.0;
                        b -= heat * 20.0;
                    }

                    // Bold red & white checkerboard band wrapped around mid-boom (v in 0.24..0.38)
                    if (v is >= 0.24 and <= 0.38)
                    {
                        int col = (int)(u * 16.0);
                        int row = (int)((v - 0.24) / 0.035);
                        bool isRed = ((col + row) & 1) == 0;
                        if (isRed)
                        {
                            r = 198.0 + brush * 0.45;
                            g = 30.0 + brush * 0.25;
                            b = 34.0 + brush * 0.25;
                        }
                        else
                        {
                            r = 240.0 + brush * 0.35;
                            g = 242.0 + brush * 0.35;
                            b = 245.0 + brush * 0.35;
                        }
                        // Crisp black trim pin-stripes top/bottom of checker band
                        if (System.Math.Abs(v - 0.24) < 0.008 || System.Math.Abs(v - 0.38) < 0.008)
                        {
                            r = 28; g = 30; b = 34;
                        }
                    }

                    // Metallic panel grid seams & rivets
                    bool seam = (x % 64 < 2) || (y % 48 < 2);
                    if (seam) { r *= 0.54; g *= 0.54; b *= 0.56; }
                    else if (x % 64 == 2 || y % 48 == 2) { r += 16; g += 16; b += 18; }
                    else if ((x % 32 == 6 || x % 32 == 26) && (y % 48 == 7)) { r -= 32; g -= 32; b -= 30; }
                }
                else
                {
                    // Top banner [V=0.76..1.00]: dark frame border & rivets, stencil rendered below
                    bool border = v < 0.775 || v > 0.985 || x < 4 || x > w - 5;
                    if (border) { r *= 0.62; g *= 0.62; b *= 0.64; }
                }

                SetPixel(rgba, w, h, x, y, r, g, b);
            }
        }

        // Draw crisp charcoal stencil "AS 404" in banner band (v in 0.79..0.96 -> PNG y in [0.04*h .. 0.21*h])
        // Match technical drawing: stacked small 'A' over 'S', then bold "404".
        DrawGlyphBlock(rgba, w, h, 'A', x0: 112, y0: 26, scaleX: 5, scaleY: 5, r: 28, g: 31, b: 36);
        DrawGlyphBlock(rgba, w, h, 'S', x0: 112, y0: 64, scaleX: 5, scaleY: 5, r: 28, g: 31, b: 36);
        DrawGlyphBlock(rgba, w, h, '4', x0: 162, y0: 26, scaleX: 11, scaleY: 11, r: 26, g: 29, b: 34);
        DrawGlyphBlock(rgba, w, h, '0', x0: 236, y0: 26, scaleX: 11, scaleY: 11, r: 26, g: 29, b: 34);
        DrawGlyphBlock(rgba, w, h, '4', x0: 310, y0: 26, scaleX: 11, scaleY: 11, r: 26, g: 29, b: 34);

        IndustrialTextureGenerator.WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateMetalWingPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = 1.0 - y / (double)(h - 1); // v=0 trailing edge, v=1 leading edge
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)(w - 1); // u=0 wing root, u=1 wing tip
                double brush = (HashNoise(x, y / 2) - 0.5) * 14.0;
                double panelMod = (HashNoise(x / 56, y / 48) - 0.5) * 18.0;
                double baseVal = 196.0 + brush + panelMod;
                double r = baseVal - 3.0, g = baseVal + 1.0, b = baseVal + 8.0;

                // Bold red & white checkerboard squadron band across outboard mid-wing (u in 0.44..0.72)
                if (u is >= 0.44 and <= 0.72)
                {
                    int col = (int)((u - 0.44) / 0.07);
                    int row = (int)(v * 8.0);
                    bool isRed = ((col + row) & 1) == 0;
                    if (isRed) { r = 198 + brush * 0.4; g = 30 + brush * 0.25; b = 34 + brush * 0.25; }
                    else       { r = 242 + brush * 0.3; g = 244 + brush * 0.3; b = 247 + brush * 0.3; }
                    if (System.Math.Abs(u - 0.44) < 0.007 || System.Math.Abs(u - 0.72) < 0.007)
                    {
                        r = 28; g = 30; b = 34;
                    }
                }
                else if (v < 0.17)
                {
                    // Darker metallic aileron/flap surface
                    r -= 24; g -= 24; b -= 22;
                }

                // Panel grid & flap hinge line
                bool hinge = System.Math.Abs(v - 0.17) < 0.007;
                bool seam = hinge || (x % 64 < 2) || (y % 48 < 2);
                if (seam) { r *= 0.54; g *= 0.54; b *= 0.57; }
                else if (x % 64 == 2 || y % 48 == 2) { r += 14; g += 14; b += 16; }

                // Thin red warning no-step line inboard
                if (u is > 0.10 and < 0.36 && System.Math.Abs(v - 0.28) < 0.009)
                {
                    r = 196; g = 38; b = 38;
                }

                SetPixel(rgba, w, h, x, y, r, g, b);
            }
        }
        IndustrialTextureGenerator.WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateMetalTailPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = 1.0 - y / (double)(h - 1); // OpenGL V=0 root, V=1 tailfin top
            for (int x = 0; x < w; x++)
            {
                double u = x / (double)(w - 1); // u=0 aft edge, u=1 leading edge
                double brush = (HashNoise(x / 2, y) - 0.5) * 14.0;
                double panelMod = (HashNoise(x / 64, y / 64) - 0.5) * 14.0;
                double baseVal = 198.0 + brush + panelMod;
                double r = baseVal - 3.0, g = baseVal + 1.0, b = baseVal + 8.0;

                // Dark metallic rudder strip near trailing edge (u < 0.24)
                if (u < 0.24)
                {
                    r -= 26; g -= 25; b -= 22;
                }

                // Bold red & white checkerboard square panel on mid-upper fin (matches reference drawing!)
                if (u is >= 0.28 and <= 0.84 && v is >= 0.36 and <= 0.72)
                {
                    int col = (int)((u - 0.28) / 0.14);
                    int row = (int)((v - 0.36) / 0.09);
                    bool isRed = ((col + row) & 1) == 0;
                    if (isRed) { r = 198 + brush * 0.4; g = 30 + brush * 0.25; b = 34 + brush * 0.25; }
                    else       { r = 242 + brush * 0.3; g = 244 + brush * 0.3; b = 247 + brush * 0.3; }
                }
                else if (v is >= 0.82 and <= 0.90)
                {
                    // Crimson tip collar stripe below tip ECM pod
                    r = 196; g = 30; b = 34;
                }

                bool border = (System.Math.Abs(u - 0.24) < 0.008) || (x % 64 < 2) || (y % 64 < 2);
                if (border) { r *= 0.54; g *= 0.54; b *= 0.56; }

                SetPixel(rgba, w, h, x, y, r, g, b);
            }
        }
        IndustrialTextureGenerator.WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateMetalPodPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = 1.0 - y / (double)(h - 1);
            for (int x = 0; x < w; x++)
            {
                double brush = (HashNoise(x, y / 2) - 0.5) * 14.0;
                double panelMod = (HashNoise(x / 64, y / 48) - 0.5) * 16.0;
                double val = 188.0 + brush + panelMod;
                double r = val - 2.0, g = val + 2.0, b = val + 9.0;

                // Subtle red nose-tip glare trim band near v in 0.88..0.93
                if (v is > 0.88 and < 0.93)
                {
                    r = 192; g = 34; b = 36;
                }
                bool seam = (x % 64 < 2) || (y % 48 < 2);
                if (seam) { r *= 0.54; g *= 0.54; b *= 0.56; }
                else if (x % 64 == 2 || y % 48 == 2) { r += 15; g += 15; b += 17; }
                else if ((x % 32 == 6) && (y % 48 == 7)) { r -= 28; g -= 28; b -= 26; }

                SetPixel(rgba, w, h, x, y, r, g, b);
            }
        }
        IndustrialTextureGenerator.WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateIntakeFanPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        double cx = (w - 1) * 0.5, cy = (h - 1) * 0.5;
        double maxR = w * 0.48;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double dx = x - cx, dy = y - cy;
                double dist = System.Math.Sqrt(dx * dx + dy * dy);
                double normR = dist / maxR;
                double ang = System.Math.Atan2(dy, dx);

                double r = 18, g = 21, b = 26;
                if (normR < 0.24)
                {
                    // Central machined titanium intake hub spinner
                    double shade = 1.0 - normR / 0.24 * 0.35;
                    r = 165 * shade; g = 172 * shade; b = 184 * shade;
                }
                else if (normR < 0.94)
                {
                    // 18 swept titanium turbine compressor blades with deep inter-blade shadows
                    double swirlAng = ang + normR * 1.15;
                    double bladePhase = (swirlAng * 18.0 / (2.0 * System.Math.PI)) % 1.0;
                    if (bladePhase < 0) bladePhase += 1.0;
                    if (bladePhase < 0.42)
                    {
                        double spec = 128 + 64 * (1.0 - bladePhase / 0.42);
                        r = spec * 0.94; g = spec * 0.97; b = spec * 1.04;
                    }
                    else
                    {
                        r = 16; g = 19; b = 24;
                    }
                    // Concentric shroud ring
                    if (System.Math.Abs(normR - 0.62) < 0.025 || normR > 0.88)
                    {
                        r = 92; g = 98; b = 108;
                    }
                }
                SetPixel(rgba, w, h, x, y, r, g, b);
            }
        }
        IndustrialTextureGenerator.WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateIsLaserMetalPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            double v = 1.0 - y / (double)(h - 1);
            double heat = v > 0.78 ? (v - 0.78) / 0.22 : 0.0;
            for (int x = 0; x < w; x++)
            {
                double brush = (HashNoise(x / 2, y) - 0.5) * 16.0;
                double val = 190.0 + brush + (HashNoise(x / 64, y / 48) - 0.5) * 14.0;
                double r = val - 2.0 + heat * 30.0;
                double g = val + 2.0 + heat * 4.0;
                double b = val + 10.0 - heat * 18.0;

                // Crimson-and-white tactical ring near breech (v in 0.14..0.19)
                if (v is > 0.14 and < 0.19)
                {
                    bool stripe = ((x / 16) & 1) == 0;
                    r = stripe ? 196 : 238;
                    g = stripe ? 32 : 240;
                    b = stripe ? 36 : 244;
                }

                // Longitudinal thermal flutes in mid barrel (v in 0.40..0.64)
                if (v is > 0.40 and < 0.64 && (x % 32 is >= 8 and <= 18))
                {
                    r = 44; g = 48; b = 56;
                }

                bool seam = (y % 64 < 2) || (x % 128 < 2);
                if (seam) { r *= 0.48; g *= 0.48; b *= 0.50; }
                else if (y % 64 == 2 || x % 128 == 2) { r += 18; g += 18; b += 20; }
                else if ((y % 64 == 8) && (x % 32 == 8 || x % 32 == 24)) { r -= 32; g -= 32; b -= 30; }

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
                            r = 248; g = 172; b = 36;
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
                double r = 118 + n, g = 128 + n, b = 86 + n;
                if (x % 48 < 5 || y % 64 < 6) { r = 152; g = 160; b = 112; }
                if (x % 48 == 6 || y % 64 == 7) { r *= 0.52; g *= 0.52; b *= 0.52; }
                if (x % 128 is > 44 and < 52) { r = 148; g = 52; b = 46; }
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
                double v = 38 + n;
                bool groove = (x % 42 < 7) || ((y + (x > w / 2 ? 12 : 0)) % 24 < 4);
                if (groove) v *= 0.45;
                SetPixel(rgba, w, h, x, y, v, v, v + 3);
            }
        }
        IndustrialTextureGenerator.WriteRgbaPng(path, w, h, rgba);
    }

    private static void GenerateThrusterGlowPng(string path, int w, int h)
    {
        byte[] rgba = new byte[w * h * 4];
        double cx = (w - 1) * 0.5, cy = (h - 1) * 0.5;
        double maxR = w * 0.48;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                double dx = (x - cx) / maxR, dy = (y - cy) / maxR;
                double dist = System.Math.Sqrt(dx * dx + dy * dy);
                double core = System.Math.Max(0.0, 1.0 - dist);
                double r = 255 * System.Math.Pow(core, 1.15);
                double g = 240 * System.Math.Pow(core, 0.85);
                double b = 255 * System.Math.Pow(core, 0.52);
                double ang = System.Math.Atan2(dy, dx);
                if (dist > 0.30 && dist < 0.88 && System.Math.Abs(System.Math.Sin(ang * 8.0)) < 0.22)
                {
                    r *= 0.46; g *= 0.50; b *= 0.62;
                }
                SetPixel(rgba, w, h, x, y, r, g, b);
            }
        }
        IndustrialTextureGenerator.WriteRgbaPng(path, w, h, rgba);
    }

    private static void DrawGlyphBlock(
        byte[] rgba, int w, int h, char ch, int x0, int y0, int scaleX, int scaleY, double r, double g, double b)
    {
        string[] rows = ch switch
        {
            'A' => ["01110", "10001", "11111", "10001", "10001"],
            'S' => ["01111", "10000", "01110", "00001", "11110"],
            '4' => ["10010", "10010", "11111", "00010", "00010"],
            '0' => ["01110", "10011", "10101", "11001", "01110"],
            _   => ["00000", "00000", "00000", "00000", "00000"]
        };
        for (int ry = 0; ry < 5; ry++)
        {
            for (int rx = 0; rx < 5; rx++)
            {
                if (rows[ry][rx] != '1') continue;
                for (int sy = 0; sy < scaleY; sy++)
                    for (int sx = 0; sx < scaleX; sx++)
                        SetPixel(rgba, w, h, x0 + rx * scaleX + sx, y0 + ry * scaleY + sy, r, g, b);
            }
        }
    }
}
