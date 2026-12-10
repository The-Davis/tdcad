using System.Globalization;
using System.Text;
using Tdcad.Core.Math;

namespace Tdcad.Core.Interop.SourceEngine;

public sealed class SourceMaterialInfo
{
    public string VirtualPath { get; init; } = "";
    public string Shader { get; init; } = "VertexLitGeneric";
    public string? BaseTexture { get; set; }
    public string? IrisTexture { get; set; }
    public string? BumpMap { get; set; }
    public bool Translucent { get; set; }
    public bool AlphaTest { get; set; }
    public bool NoCull { get; set; }
    public bool SelfIllum { get; set; }
    public bool Phong { get; set; }
    public float PhongBoost { get; set; }
    public float PhongExponent { get; set; } = 10f;
    public Color4 ColorTint { get; set; } = new(1f, 1f, 1f, 1f);
    public float Alpha { get; set; } = 1f;
    public Dictionary<string, string> Parameters { get; } = new(StringComparer.OrdinalIgnoreCase);

    public float EstimatedRoughness => Shader.Contains("eye", StringComparison.OrdinalIgnoreCase)
        ? 0.16f
        : (Phong
            ? System.Math.Clamp(1.0f - System.Math.Min(0.85f, MathF.Log2(System.Math.Max(1f, PhongExponent)) * 0.14f), 0.25f, 0.88f)
            : 0.72f);

    public float EstimatedMetallic => Phong && PhongBoost >= 3f ? 0.25f : 0.04f;
}

/// <summary>
/// Parser for Source Engine Valve Material Type (<c>.vmt</c>) KeyValues files, including
/// <c>Patch</c> shader <c>include</c>/<c>replace</c>/<c>insert</c> inheritance.
/// </summary>
public static class VmtParser
{
    public static SourceMaterialInfo Parse(string vmtText, string virtualPath, SourceFileSystem? fs = null, int depth = 0)
    {
        var tokens = Tokenize(vmtText);
        int idx = 0;
        string shader = idx < tokens.Count ? tokens[idx++] : "VertexLitGeneric";
        var rootMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var sections = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        if (idx < tokens.Count && tokens[idx] == "{")
        {
            idx++;
            ParseBlock(tokens, ref idx, rootMap, sections);
        }

        if (shader.Equals("patch", StringComparison.OrdinalIgnoreCase) &&
            depth < 4 &&
            fs is not null &&
            rootMap.TryGetValue("include", out string? incPath))
        {
            string normInc = SourcePathUtil.Normalize(incPath);
            string? baseText = fs.ReadAllText(normInc);
            if (baseText is not null)
            {
                var baseMat = Parse(baseText, normInc, fs, depth + 1);
                var merged = new Dictionary<string, string>(baseMat.Parameters, StringComparer.OrdinalIgnoreCase);
                if (sections.TryGetValue("insert", out var ins))
                    foreach (var kv in ins) merged[kv.Key] = kv.Value;
                if (sections.TryGetValue("replace", out var rep))
                    foreach (var kv in rep) merged[kv.Key] = kv.Value;
                foreach (var kv in rootMap)
                    if (!kv.Key.Equals("include", StringComparison.OrdinalIgnoreCase))
                        merged[kv.Key] = kv.Value;
                return BuildInfo(baseMat.Shader, virtualPath, merged);
            }
        }

        return BuildInfo(shader, virtualPath, rootMap);
    }

    private static SourceMaterialInfo BuildInfo(string shader, string virtualPath, Dictionary<string, string> p)
    {
        var info = new SourceMaterialInfo
        {
            VirtualPath = virtualPath,
            Shader = shader
        };
        foreach (var kv in p)
            info.Parameters[kv.Key] = kv.Value;

        if (p.TryGetValue("$iris", out string? iris) && !string.IsNullOrWhiteSpace(iris))
            info.IrisTexture = NormalizeTextureRef(iris);
        if (p.TryGetValue("$basetexture", out string? bt) && !string.IsNullOrWhiteSpace(bt))
            info.BaseTexture = NormalizeTextureRef(bt);
        else if (info.IrisTexture is not null)
            info.BaseTexture = info.IrisTexture;
        if (p.TryGetValue("$bumpmap", out string? bm) && !string.IsNullOrWhiteSpace(bm))
            info.BumpMap = NormalizeTextureRef(bm);

        info.Translucent = ParseBool(p, "$translucent");
        info.AlphaTest = ParseBool(p, "$alphatest");
        info.NoCull = ParseBool(p, "$nocull");
        info.SelfIllum = ParseBool(p, "$selfillum");
        info.Phong = ParseBool(p, "$phong");
        info.PhongBoost = ParseFloat(p, "$phongboost", 1f);
        info.PhongExponent = ParseFloat(p, "$phongexponent", 10f);
        info.Alpha = System.Math.Clamp(ParseFloat(p, "$alpha", 1f), 0f, 1f);

        if (p.TryGetValue("$color2", out string? c2) && TryParseColorVec(c2, out var tint2))
            info.ColorTint = tint2;
        else if (p.TryGetValue("$color", out string? c1) && TryParseColorVec(c1, out var tint1))
            info.ColorTint = tint1;

        return info;
    }

    private static string NormalizeTextureRef(string raw)
    {
        string p = raw.Replace('\\', '/').Trim().Trim('/');
        if (p.EndsWith(".vtf", StringComparison.OrdinalIgnoreCase))
            p = p[..^4];
        return $"materials/{p}.vtf".ToLowerInvariant();
    }

    private static bool ParseBool(Dictionary<string, string> p, string key) =>
        p.TryGetValue(key, out string? v) && float.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float f) && f >= 0.5f;

    private static float ParseFloat(Dictionary<string, string> p, string key, float fallback) =>
        p.TryGetValue(key, out string? v) && float.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : fallback;

    private static bool TryParseColorVec(string raw, out Color4 color)
    {
        color = new Color4(1f, 1f, 1f, 1f);
        string s = raw.Trim();
        bool isByte = s.StartsWith('{');
        s = s.Trim('[', ']', '{', '}', ' ');
        var parts = s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3) return false;
        if (!float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float r) ||
            !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float g) ||
            !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float b))
            return false;

        if (isByte || r > 1.5f || g > 1.5f || b > 1.5f)
        {
            r /= 255f; g /= 255f; b /= 255f;
        }
        color = new Color4(r, g, b, 1f);
        return true;
    }

    private static void ParseBlock(
        List<string> tokens,
        ref int idx,
        Dictionary<string, string> map,
        Dictionary<string, Dictionary<string, string>> sections)
    {
        while (idx < tokens.Count)
        {
            string key = tokens[idx++];
            if (key == "}") return;
            if (key == "{")
            {
                SkipBlock(tokens, ref idx);
                continue;
            }
            if (idx >= tokens.Count) return;

            string next = tokens[idx];
            if (next == "{")
            {
                idx++;
                var subMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var subSec = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
                ParseBlock(tokens, ref idx, subMap, subSec);
                sections[key] = subMap;
            }
            else if (next == "}")
            {
                idx++;
                return;
            }
            else
            {
                idx++;
                map[key] = next;
            }
        }
    }

    private static void SkipBlock(List<string> tokens, ref int idx)
    {
        int depth = 1;
        while (idx < tokens.Count && depth > 0)
        {
            string tok = tokens[idx++];
            if (tok == "{") depth++;
            else if (tok == "}") depth--;
        }
    }

    private static List<string> Tokenize(string text)
    {
        var tokens = new List<string>();
        var sb = new StringBuilder();
        int i = 0;
        while (i < text.Length)
        {
            char c = text[i];
            if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
            {
                while (i < text.Length && text[i] != '\n') i++;
                continue;
            }
            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }
            if (c == '{' || c == '}')
            {
                tokens.Add(c.ToString());
                i++;
                continue;
            }
            if (c == '"')
            {
                i++;
                sb.Clear();
                while (i < text.Length && text[i] != '"')
                {
                    sb.Append(text[i++]);
                }
                if (i < text.Length && text[i] == '"') i++;
                tokens.Add(sb.ToString());
                continue;
            }
            sb.Clear();
            while (i < text.Length && !char.IsWhiteSpace(text[i]) && text[i] != '{' && text[i] != '}' && text[i] != '"')
            {
                if (text[i] == '/' && i + 1 < text.Length && text[i + 1] == '/')
                    break;
                sb.Append(text[i++]);
            }
            tokens.Add(sb.ToString());
        }
        return tokens;
    }
}
