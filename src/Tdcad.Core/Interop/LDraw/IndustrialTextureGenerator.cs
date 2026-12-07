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

    /// <summary>
    /// Writes a standard uncompressed-filter RGBA PNG using .NET ZLibStream + IEEE CRC32 (zero external dependencies).
    /// </summary>
    public static void WriteRgbaPng(string path, int width, int height, byte[] rgba)
    {
        using var fs = File.Create(path);
        // PNG Signature
        fs.Write([137, 80, 78, 71, 13, 10, 26, 10]);

        // IHDR
        byte[] ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0, 4), width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4, 4), height);
        ihdr[8] = 8; // bit depth
        ihdr[9] = 6; // color type RGBA
        ihdr[10] = 0; ihdr[11] = 0; ihdr[12] = 0;
        WriteChunk(fs, "IHDR", ihdr);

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
        using (var ms = new MemoryStream())
        {
            using (var zlib = new ZLibStream(ms, CompressionLevel.Fastest, leaveOpen: true))
                zlib.Write(rawScanlines, 0, rawScanlines.Length);
            compressed = ms.ToArray();
        }
        WriteChunk(fs, "IDAT", compressed);

        // IEND
        WriteChunk(fs, "IEND", []);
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
