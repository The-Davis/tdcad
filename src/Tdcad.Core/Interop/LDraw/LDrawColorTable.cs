using System.Globalization;
using System.Text.RegularExpressions;
using Tdcad.Core.Document;
using Tdcad.Core.Math;

namespace Tdcad.Core.Interop.LDraw;

public sealed record LDrawColorEntry(
    int Code,
    string Name,
    Color4 Color,
    float Alpha,
    bool IsMetallic,
    bool IsEmissive);

/// <summary>
/// Parses LDraw LDConfig.ldr and decodes legacy MLCad/LDraw direct RGB &amp; dithered color codes
/// (0x02RRGGBB opaque, 0x03RRGGBB translucent, 0x04R1G1B1R2G2B2 dithered opaque, 0x05/0x06 dithered translucent).
/// </summary>
public sealed class LDrawColorTable
{
    private readonly Dictionary<int, LDrawColorEntry> _colors = new();
    private static readonly Regex ColourRegex = new(
        @"^0\s+!COLOUR\s+(\S+)\s+CODE\s+(-?\d+)\s+VALUE\s+#([0-9A-Fa-f]{6})\b(.*)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex AlphaRegex = new(@"\bALPHA\s+(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public LDrawColorTable()
    {
        // Minimal safe built-in defaults if LDConfig.ldr is unavailable
        AddDefault(0, "ld_black", 0x1B, 0x2A, 0x34, 1f);
        AddDefault(1, "ld_blue", 0x1E, 0x5A, 0xA8, 1f);
        AddDefault(4, "ld_red", 0xB4, 0x00, 0x00, 1f);
        AddDefault(7, "ld_light_gray", 0x9B, 0xA1, 0x9D, 1f);
        AddDefault(8, "ld_dark_gray", 0x6D, 0x6E, 0x5C, 1f);
        AddDefault(14, "ld_yellow", 0xFA, 0xC8, 0x0A, 1f);
        AddDefault(15, "ld_white", 0xF4, 0xF4, 0xF4, 1f);
        AddDefault(71, "ld_light_bluish_gray", 0xA0, 0xA5, 0xA9, 1f);
        AddDefault(72, "ld_dark_bluish_gray", 0x6C, 0x6E, 0x68, 1f);
    }

    public static LDrawColorTable LoadFromLibrary(string ldrawRootDir)
    {
        var table = new LDrawColorTable();
        string cfg = Path.Combine(ldrawRootDir, "LDConfig.ldr");
        if (File.Exists(cfg))
            table.ParseConfigFile(cfg);
        return table;
    }

    public void ParseConfigFile(string path)
    {
        foreach (string raw in File.ReadLines(path))
        {
            string line = raw.Trim();
            var m = ColourRegex.Match(line);
            if (!m.Success) continue;

            string rawName = m.Groups[1].Value;
            if (!int.TryParse(m.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int code))
                continue;
            string hex = m.Groups[3].Value;
            string rest = m.Groups[4].Value;

            byte r = byte.Parse(hex[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            byte g = byte.Parse(hex.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            byte b = byte.Parse(hex.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

            float alpha = 1.0f;
            var am = AlphaRegex.Match(rest);
            if (am.Success && int.TryParse(am.Groups[1].Value, out int aByte))
                alpha = System.Math.Clamp(aByte / 255f, 0.08f, 1.0f);

            bool metal = rest.Contains("METAL", StringComparison.OrdinalIgnoreCase) ||
                         rest.Contains("CHROME", StringComparison.OrdinalIgnoreCase) ||
                         rest.Contains("PEARL", StringComparison.OrdinalIgnoreCase);
            bool glow = rest.Contains("LUMINANCE", StringComparison.OrdinalIgnoreCase) ||
                        rawName.Contains("Glow", StringComparison.OrdinalIgnoreCase);

            string cleanName = "ld_" + SanitizeName(rawName);
            _colors[code] = new LDrawColorEntry(code, cleanName, new Color4(r / 255f, g / 255f, b / 255f, 1f), alpha, metal, glow);
        }
    }

    public LDrawColorEntry Resolve(int colorCode)
    {
        if (_colors.TryGetValue(colorCode, out var found))
            return found;

        // Legacy MLCad / LDraw Direct RGB & Dithered Colors!
        uint u = unchecked((uint)colorCode);
        uint prefix = (u >> 24) & 0xFF;

        if (prefix == 0x02 || prefix == 0x03)
        {
            // 24-bit Direct RGB (0x02 = opaque, 0x03 = translucent)
            byte r = (byte)((u >> 16) & 0xFF);
            byte g = (byte)((u >> 8) & 0xFF);
            byte b = (byte)(u & 0xFF);
            float alpha = prefix == 0x03 ? 0.42f : 1.0f;
            string name = $"{(prefix == 0x03 ? "ld_trans" : "ld_rgb")}_{r:x2}{g:x2}{b:x2}";
            return new LDrawColorEntry(colorCode, name, new Color4(r / 255f, g / 255f, b / 255f, 1f), alpha, false, false);
        }

        if (prefix is 0x04 or 0x05 or 0x06)
        {
            // Classic LDraw 12-bit dithered pair: 0x04 R1 G1 B1 R2 G2 B2 (average the two 4-bit colors!)
            int r1 = (int)((u >> 20) & 0xF) * 17;
            int g1 = (int)((u >> 16) & 0xF) * 17;
            int b1 = (int)((u >> 12) & 0xF) * 17;
            int r2 = (int)((u >> 8) & 0xF) * 17;
            int g2 = (int)((u >> 4) & 0xF) * 17;
            int b2 = (int)(u & 0xF) * 17;

            byte r = (byte)((r1 + r2) / 2);
            byte g = (byte)((g1 + g2) / 2);
            byte b = (byte)((b1 + b2) / 2);
            float alpha = prefix == 0x04 ? 1.0f : 0.45f;
            string name = $"{(prefix == 0x04 ? "ld_dith" : "ld_dith_trans")}_{r:x2}{g:x2}{b:x2}";
            return new LDrawColorEntry(colorCode, name, new Color4(r / 255f, g / 255f, b / 255f, 1f), alpha, false, false);
        }

        return new LDrawColorEntry(colorCode, $"ld_color_{colorCode}", new Color4(0.62f, 0.66f, 0.70f, 1f), 1.0f, false, false);
    }

    public MaterialDef ToMaterialDef(LDrawColorEntry entry, bool modernizeSciFi)
    {
        float rough;
        float metal;
        float emissive = entry.IsEmissive ? 2.5f : 0f;

        if (modernizeSciFi)
        {
            // Give imported bricks realistic sci-fi armor/gunmetal/glass PBR finishes instead of glossy LEGO plastic!
            if (entry.Alpha < 0.95f)
            {
                rough = 0.12f;
                metal = 0.25f;
            }
            else if (entry.Color.R < 0.28f && entry.Color.G < 0.28f && entry.Color.B < 0.28f)
            {
                // Dark gunmetal / engine interior
                rough = 0.46f;
                metal = 0.78f;
            }
            else
            {
                // Brushed military armor plating
                rough = 0.44f;
                metal = entry.IsMetallic ? 0.85f : 0.58f;
            }
        }
        else
        {
            rough = entry.Alpha < 0.95f ? 0.10f : (entry.IsMetallic ? 0.25f : 0.35f);
            metal = entry.IsMetallic ? 0.85f : 0.08f;
        }

        return new MaterialDef
        {
            Name = entry.Name,
            Color = entry.Color,
            Alpha = entry.Alpha,
            Roughness = rough,
            Metallic = metal,
            Emissive = emissive
        };
    }

    private void AddDefault(int code, string name, byte r, byte g, byte b, float alpha) =>
        _colors[code] = new LDrawColorEntry(code, name, new Color4(r / 255f, g / 255f, b / 255f, 1f), alpha, false, false);

    private static string SanitizeName(string raw)
    {
        var chars = raw.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray();
        string s = new string(chars).Trim('_');
        while (s.Contains("__")) s = s.Replace("__", "_");
        return string.IsNullOrWhiteSpace(s) ? "mat" : s;
    }
}
