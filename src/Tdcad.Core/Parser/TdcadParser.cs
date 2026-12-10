using System.Globalization;
using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;

namespace Tdcad.Core.Parser;

public static class TdcadParser
{
    public static TdcadDocument Parse(string source, string? filePath = null)
    {
        var doc = new TdcadDocument { FilePath = filePath };
        var rawLines = SplitLines(source);
        string? currentSubmodel = null;

        for (int i = 0; i < rawLines.Length; i++)
        {
            int lineNum = i + 1;
            string raw = rawLines[i];
            var docLine = new DocumentLine
            {
                LineNumber = lineNum,
                RawText = raw,
                SubmodelScope = currentSubmodel
            };

            string trimmed = raw.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#') || trimmed.StartsWith("//"))
            {
                doc.Lines.Add(docLine);
                continue;
            }

            var (tokens, comment) = Tokenize(raw);
            docLine.TrailingComment = comment;
            if (tokens.Count == 0)
            {
                doc.Lines.Add(docLine);
                continue;
            }

            string keyword = tokens[0].ToUpperInvariant();
            try
            {
                switch (keyword)
                {
                    case "UNIT":
                        if (tokens.Count >= 2)
                        {
                            doc.Unit = tokens[1];
                            docLine.Element = new UnitDirective { LineNumber = lineNum, Unit = tokens[1] };
                        }
                        break;

                    case "MAT":
                    {
                        var mat = ParseMaterial(tokens, lineNum, doc.Diagnostics);
                        if (mat is not null)
                        {
                            doc.Materials[mat.Name] = mat;
                            docLine.Element = mat;
                        }
                        break;
                    }

                    case "LAYER":
                    {
                        var layer = ParseLayer(tokens, lineNum, doc.Diagnostics);
                        if (layer is not null)
                        {
                            doc.Layers[layer.Name] = layer;
                            docLine.Element = layer;
                        }
                        break;
                    }

                    case "BEGIN":
                    {
                        if (tokens.Count >= 3 && tokens[1].Equals("SUBMODEL", StringComparison.OrdinalIgnoreCase))
                        {
                            string smName = tokens[2];
                            if (currentSubmodel is not null)
                                doc.Diagnostics.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Error, $"Nested SUBMODEL '{smName}' inside '{currentSubmodel}' is not allowed."));
                            currentSubmodel = smName;
                            if (!doc.Submodels.ContainsKey(smName))
                                doc.Submodels[smName] = [];
                            docLine.SubmodelScope = null;
                            docLine.Element = new SubmodelBegin { LineNumber = lineNum, Name = smName };
                        }
                        else
                        {
                            doc.Diagnostics.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Error, "Expected 'BEGIN SUBMODEL <name>'."));
                        }
                        break;
                    }

                    case "END":
                    {
                        if (tokens.Count >= 2 && tokens[1].Equals("SUBMODEL", StringComparison.OrdinalIgnoreCase))
                        {
                            if (currentSubmodel is null)
                                doc.Diagnostics.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Warning, "Unexpected 'END SUBMODEL' with no matching BEGIN."));
                            currentSubmodel = null;
                            docLine.SubmodelScope = null;
                            docLine.Element = new SubmodelEnd { LineNumber = lineNum };
                        }
                        else
                        {
                            doc.Diagnostics.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Error, "Expected 'END SUBMODEL'."));
                        }
                        break;
                    }

                    case "PT":
                    case "POINT":
                        docLine.Element = ParsePt(tokens, lineNum, doc.Diagnostics);
                        break;

                    case "LINE":
                        docLine.Element = ParseLine(tokens, lineNum, doc.Diagnostics);
                        break;

                    case "TRI":
                        docLine.Element = ParseTri(tokens, lineNum, doc.Diagnostics);
                        break;

                    case "QUAD":
                        docLine.Element = ParseQuad(tokens, lineNum, doc.Diagnostics);
                        break;

                    case "BOX":
                        docLine.Element = ParseBox(tokens, lineNum, doc.Diagnostics);
                        break;

                    case "WEDGE":
                        docLine.Element = ParseWedge(tokens, lineNum, doc.Diagnostics);
                        break;

                    case "CYL":
                        docLine.Element = ParseCyl(tokens, lineNum, doc.Diagnostics);
                        break;

                    case "REF":
                        docLine.Element = ParseRef(tokens, lineNum, doc.Diagnostics);
                        break;

                    case "MESH":
                        docLine.Element = ParseMesh(tokens, lineNum, doc.Diagnostics);
                        break;

                    case "GREEBLE":
                        docLine.Element = ParseGreeble(tokens, lineNum, doc.Diagnostics);
                        break;

                    default:
                        doc.Diagnostics.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Error, $"Unknown command '{tokens[0]}'."));
                        break;
                }
            }
            catch (Exception ex)
            {
                doc.Diagnostics.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Error, ex.Message));
            }

            doc.Lines.Add(docLine);
            if (currentSubmodel is not null && docLine.SubmodelScope == currentSubmodel && docLine.Element is GeometryElement)
            {
                doc.Submodels[currentSubmodel].Add(docLine);
            }
        }

        if (currentSubmodel is not null)
            doc.Diagnostics.Add(new ParseDiagnostic(rawLines.Length, DiagnosticSeverity.Warning, $"Unclosed SUBMODEL '{currentSubmodel}'."));

        return doc;
    }

    private static string[] SplitLines(string text)
    {
        if (string.IsNullOrEmpty(text)) return [];
        return text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
    }

    internal static (List<string> Tokens, string? TrailingComment) Tokenize(string line)
    {
        var tokens = new List<string>();
        var sb = new StringBuilder();
        bool inQuotes = false;
        string? comment = null;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];

            if (inQuotes)
            {
                if (c == '"' && (i == 0 || line[i - 1] != '\\'))
                {
                    inQuotes = false;
                    tokens.Add(sb.ToString());
                    sb.Clear();
                }
                else
                {
                    sb.Append(c);
                }
                continue;
            }

            // Comments: "//" anywhere outside quotes, or "#" preceded by whitespace & followed by whitespace/EOL (so #RRGGBB and #submodel still parse as tokens)
            if (c == '/' && i + 1 < line.Length && line[i + 1] == '/')
            {
                if (sb.Length > 0) { tokens.Add(sb.ToString()); sb.Clear(); }
                comment = line[i..].TrimEnd();
                break;
            }

            if (c == '#' && sb.Length == 0 && (i + 1 >= line.Length || char.IsWhiteSpace(line[i + 1])))
            {
                comment = line[i..].TrimEnd();
                break;
            }

            if (char.IsWhiteSpace(c))
            {
                if (sb.Length > 0)
                {
                    tokens.Add(sb.ToString());
                    sb.Clear();
                }
                continue;
            }

            if (c == '"' && sb.Length == 0)
            {
                inQuotes = true;
                continue;
            }

            sb.Append(c);
        }

        if (sb.Length > 0)
            tokens.Add(sb.ToString());

        return (tokens, comment);
    }

    private static MaterialDef? ParseMaterial(List<string> t, int lineNum, List<ParseDiagnostic> diags)
    {
        if (t.Count < 2)
        {
            diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Error, "MAT requires a name."));
            return null;
        }
        var mat = new MaterialDef { LineNumber = lineNum, Name = t[1] };
        int i = 2;
        while (i < t.Count)
        {
            string k = t[i].ToUpperInvariant();
            switch (k)
            {
                case "COLOR" when i + 1 < t.Count:
                    if (Color4.TryParseHex(t[i + 1], out var col))
                    {
                        mat.Color = col;
                        if (t[i + 1].TrimStart('#').Length == 8) mat.Alpha = col.A;
                    }
                    else
                    {
                        diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Warning, $"Invalid hex color '{t[i + 1]}'."));
                    }
                    i += 2;
                    break;
                case "ALPHA" when i + 1 < t.Count:
                    mat.Alpha = System.Math.Clamp((float)ParseDouble(t[i + 1], lineNum, "ALPHA"), 0f, 1f);
                    i += 2;
                    break;
                case "ROUGH" when i + 1 < t.Count:
                case "ROUGHNESS" when i + 1 < t.Count:
                    mat.Roughness = System.Math.Clamp((float)ParseDouble(t[i + 1], lineNum, "ROUGH"), 0.04f, 1f);
                    i += 2;
                    break;
                case "METAL" when i + 1 < t.Count:
                case "METALLIC" when i + 1 < t.Count:
                    mat.Metallic = System.Math.Clamp((float)ParseDouble(t[i + 1], lineNum, "METAL"), 0f, 1f);
                    i += 2;
                    break;
                case "EMISSIVE" when i + 1 < t.Count:
                    mat.Emissive = System.Math.Max(0f, (float)ParseDouble(t[i + 1], lineNum, "EMISSIVE"));
                    i += 2;
                    break;
                case "TEXTURE" when i + 1 < t.Count:
                    mat.TexturePath = t[i + 1];
                    i += 2;
                    break;
                case "TILE" when i + 2 < t.Count:
                    mat.Tile = new Vec2(ParseDouble(t[i + 1], lineNum, "TILE U"), ParseDouble(t[i + 2], lineNum, "TILE V"));
                    i += 3;
                    break;
                case "CUTAWAY":
                    mat.IsCutaway = true;
                    if (mat.Alpha >= 0.99f) mat.Alpha = 0.22f;
                    i++;
                    break;
                default:
                    diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Warning, $"Unknown MAT attribute '{t[i]}'."));
                    i++;
                    break;
            }
        }
        return mat;
    }

    private static LayerDef? ParseLayer(List<string> t, int lineNum, List<ParseDiagnostic> diags)
    {
        if (t.Count < 2)
        {
            diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Error, "LAYER requires a name."));
            return null;
        }
        var layer = new LayerDef { LineNumber = lineNum, Name = t[1] };
        int i = 2;
        while (i < t.Count)
        {
            string k = t[i].ToUpperInvariant();
            switch (k)
            {
                case "HIDDEN":
                    layer.Hidden = true;
                    i++;
                    break;
                case "CUTAWAY":
                    layer.Cutaway = true;
                    i++;
                    break;
                case "ALPHA" when i + 1 < t.Count:
                    layer.Alpha = System.Math.Clamp((float)ParseDouble(t[i + 1], lineNum, "ALPHA"), 0.05f, 1f);
                    i += 2;
                    break;
                default:
                    diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Warning, $"Unknown LAYER attribute '{t[i]}'."));
                    i++;
                    break;
            }
        }
        return layer;
    }

    private static PtElement? ParsePt(List<string> t, int lineNum, List<ParseDiagnostic> diags)
    {
        if (t.Count < 5)
        {
            diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Error, "PT syntax: PT <name> <x> <y> <z> [LAYER <name>]"));
            return null;
        }
        var pt = new PtElement
        {
            LineNumber = lineNum,
            Name = t[1],
            Position = ParseVec3(t, 2, lineNum)
        };
        ParseOptionalTrailing(t, 5, pt, lineNum, diags);
        return pt;
    }

    private static LineElement? ParseLine(List<string> t, int lineNum, List<ParseDiagnostic> diags)
    {
        if (t.Count < 8)
        {
            diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Error, "LINE syntax: LINE <mat> <x1> <y1> <z1> <x2> <y2> <z2> [LAYER <name>]"));
            return null;
        }
        var el = new LineElement
        {
            LineNumber = lineNum,
            Material = t[1],
            P1 = ParseVec3(t, 2, lineNum),
            P2 = ParseVec3(t, 5, lineNum)
        };
        ParseOptionalTrailing(t, 8, el, lineNum, diags);
        return el;
    }

    private static TriElement? ParseTri(List<string> t, int lineNum, List<ParseDiagnostic> diags)
    {
        if (t.Count < 11)
        {
            diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Error, "TRI syntax: TRI <mat> <x1 y1 z1> <x2 y2 z2> <x3 y3 z3> [UV u1 v1 u2 v2 u3 v3] [LAYER <name>]"));
            return null;
        }
        var el = new TriElement
        {
            LineNumber = lineNum,
            Material = t[1],
            P1 = ParseVec3(t, 2, lineNum),
            P2 = ParseVec3(t, 5, lineNum),
            P3 = ParseVec3(t, 8, lineNum)
        };
        int i = 11;
        while (i < t.Count)
        {
            string k = t[i].ToUpperInvariant();
            if (k == "UV" && i + 6 < t.Count)
            {
                el.HasExplicitUv = true;
                el.Uv1 = new Vec2(ParseDouble(t[i + 1], lineNum, "u1"), ParseDouble(t[i + 2], lineNum, "v1"));
                el.Uv2 = new Vec2(ParseDouble(t[i + 3], lineNum, "u2"), ParseDouble(t[i + 4], lineNum, "v2"));
                el.Uv3 = new Vec2(ParseDouble(t[i + 5], lineNum, "u3"), ParseDouble(t[i + 6], lineNum, "v3"));
                i += 7;
            }
            else if (k == "LAYER" && i + 1 < t.Count)
            {
                el.Layer = t[i + 1];
                i += 2;
            }
            else
            {
                diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Warning, $"Unexpected token '{t[i]}' in TRI."));
                i++;
            }
        }
        return el;
    }

    private static QuadElement? ParseQuad(List<string> t, int lineNum, List<ParseDiagnostic> diags)
    {
        if (t.Count < 14)
        {
            diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Error, "QUAD syntax: QUAD <mat> <x1 y1 z1> <x2 y2 z2> <x3 y3 z3> <x4 y4 z4> [UV u1..v4] [LAYER <name>]"));
            return null;
        }
        var el = new QuadElement
        {
            LineNumber = lineNum,
            Material = t[1],
            P1 = ParseVec3(t, 2, lineNum),
            P2 = ParseVec3(t, 5, lineNum),
            P3 = ParseVec3(t, 8, lineNum),
            P4 = ParseVec3(t, 11, lineNum)
        };
        int i = 14;
        while (i < t.Count)
        {
            string k = t[i].ToUpperInvariant();
            if (k == "UV" && i + 8 < t.Count)
            {
                el.HasExplicitUv = true;
                el.Uv1 = new Vec2(ParseDouble(t[i + 1], lineNum, "u1"), ParseDouble(t[i + 2], lineNum, "v1"));
                el.Uv2 = new Vec2(ParseDouble(t[i + 3], lineNum, "u2"), ParseDouble(t[i + 4], lineNum, "v2"));
                el.Uv3 = new Vec2(ParseDouble(t[i + 5], lineNum, "u3"), ParseDouble(t[i + 6], lineNum, "v3"));
                el.Uv4 = new Vec2(ParseDouble(t[i + 7], lineNum, "u4"), ParseDouble(t[i + 8], lineNum, "v4"));
                i += 9;
            }
            else if (k == "LAYER" && i + 1 < t.Count)
            {
                el.Layer = t[i + 1];
                i += 2;
            }
            else
            {
                diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Warning, $"Unexpected token '{t[i]}' in QUAD."));
                i++;
            }
        }
        return el;
    }

    private static BoxElement? ParseBox(List<string> t, int lineNum, List<ParseDiagnostic> diags)
    {
        if (t.Count < 2)
        {
            diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Error, "BOX syntax: BOX <mat> POS x y z SIZE sx sy sz [ROT rx ry rz] [LAYER l]"));
            return null;
        }
        var el = new BoxElement { LineNumber = lineNum, Material = t[1] };
        int i = 2;
        while (i < t.Count)
        {
            string k = t[i].ToUpperInvariant();
            switch (k)
            {
                case "POS" when i + 3 < t.Count:
                    el.Position = ParseVec3(t, i + 1, lineNum);
                    i += 4;
                    break;
                case "SIZE" when i + 3 < t.Count:
                    el.Size = ParseVec3(t, i + 1, lineNum);
                    i += 4;
                    break;
                case "ROT" when i + 3 < t.Count:
                    el.RotationDeg = ParseVec3(t, i + 1, lineNum);
                    i += 4;
                    break;
                case "LAYER" when i + 1 < t.Count:
                    el.Layer = t[i + 1];
                    i += 2;
                    break;
                default:
                    diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Warning, $"Unknown BOX token '{t[i]}'."));
                    i++;
                    break;
            }
        }
        return el;
    }

    private static WedgeElement? ParseWedge(List<string> t, int lineNum, List<ParseDiagnostic> diags)
    {
        if (t.Count < 2)
        {
            diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Error, "WEDGE syntax: WEDGE <mat> POS x y z SIZE sx sy sz [ROT rx ry rz] [LAYER l]"));
            return null;
        }
        var el = new WedgeElement { LineNumber = lineNum, Material = t[1] };
        int i = 2;
        while (i < t.Count)
        {
            string k = t[i].ToUpperInvariant();
            switch (k)
            {
                case "POS" when i + 3 < t.Count:
                    el.Position = ParseVec3(t, i + 1, lineNum);
                    i += 4;
                    break;
                case "SIZE" when i + 3 < t.Count:
                    el.Size = ParseVec3(t, i + 1, lineNum);
                    i += 4;
                    break;
                case "ROT" when i + 3 < t.Count:
                    el.RotationDeg = ParseVec3(t, i + 1, lineNum);
                    i += 4;
                    break;
                case "LAYER" when i + 1 < t.Count:
                    el.Layer = t[i + 1];
                    i += 2;
                    break;
                default:
                    diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Warning, $"Unknown WEDGE token '{t[i]}'."));
                    i++;
                    break;
            }
        }
        return el;
    }

    private static CylElement? ParseCyl(List<string> t, int lineNum, List<ParseDiagnostic> diags)
    {
        if (t.Count < 2)
        {
            diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Error, "CYL syntax: CYL <mat> POS x y z RAD r LEN h [SEG n] [ROT rx ry rz] [LAYER l]"));
            return null;
        }
        var el = new CylElement { LineNumber = lineNum, Material = t[1] };
        int i = 2;
        while (i < t.Count)
        {
            string k = t[i].ToUpperInvariant();
            switch (k)
            {
                case "POS" when i + 3 < t.Count:
                    el.Position = ParseVec3(t, i + 1, lineNum);
                    i += 4;
                    break;
                case "RAD" when i + 1 < t.Count:
                    el.Radius = System.Math.Max(0.001, ParseDouble(t[i + 1], lineNum, "RAD"));
                    i += 2;
                    break;
                case "LEN" when i + 1 < t.Count:
                    el.Length = System.Math.Max(0.001, ParseDouble(t[i + 1], lineNum, "LEN"));
                    i += 2;
                    break;
                case "SEG" when i + 1 < t.Count:
                    el.Segments = System.Math.Clamp((int)System.Math.Round(ParseDouble(t[i + 1], lineNum, "SEG")), 3, 96);
                    i += 2;
                    break;
                case "ROT" when i + 3 < t.Count:
                    el.RotationDeg = ParseVec3(t, i + 1, lineNum);
                    i += 4;
                    break;
                case "LAYER" when i + 1 < t.Count:
                    el.Layer = t[i + 1];
                    i += 2;
                    break;
                default:
                    diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Warning, $"Unknown CYL token '{t[i]}'."));
                    i++;
                    break;
            }
        }
        return el;
    }

    private static RefElement? ParseRef(List<string> t, int lineNum, List<ParseDiagnostic> diags)
    {
        if (t.Count < 2)
        {
            diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Error, "REF syntax: REF <\"file.tdcad\"|#submodel> POS x y z [ROT rx ry rz] [SCALE sx sy sz] [MAT override] [LAYER l]"));
            return null;
        }
        var el = new RefElement { LineNumber = lineNum, Target = t[1] };
        int i = 2;
        while (i < t.Count)
        {
            string k = t[i].ToUpperInvariant();
            switch (k)
            {
                case "POS" when i + 3 < t.Count:
                    el.Position = ParseVec3(t, i + 1, lineNum);
                    i += 4;
                    break;
                case "ROT" when i + 3 < t.Count:
                    el.RotationDeg = ParseVec3(t, i + 1, lineNum);
                    i += 4;
                    break;
                case "SCALE" when i + 3 < t.Count:
                    el.Scale = ParseVec3(t, i + 1, lineNum);
                    i += 4;
                    break;
                case "MAT" when i + 1 < t.Count:
                case "MAT_OVERRIDE" when i + 1 < t.Count:
                    el.MaterialOverride = t[i + 1];
                    i += 2;
                    break;
                case "LAYER" when i + 1 < t.Count:
                    el.Layer = t[i + 1];
                    i += 2;
                    break;
                default:
                    diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Warning, $"Unknown REF token '{t[i]}'."));
                    i++;
                    break;
            }
        }
        return el;
    }

    private static MeshElement? ParseMesh(List<string> t, int lineNum, List<ParseDiagnostic> diags)
    {
        if (t.Count < 2)
        {
            diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Error, "MESH syntax: MESH \"file.obj\" [POS x y z] [ROT rx ry rz] [SCALE sx sy sz] [MAT override] [LAYER l]"));
            return null;
        }
        var el = new MeshElement { LineNumber = lineNum, Target = t[1] };
        int i = 2;
        while (i < t.Count)
        {
            string k = t[i].ToUpperInvariant();
            switch (k)
            {
                case "POS" when i + 3 < t.Count:
                    el.Position = ParseVec3(t, i + 1, lineNum);
                    i += 4;
                    break;
                case "ROT" when i + 3 < t.Count:
                    el.RotationDeg = ParseVec3(t, i + 1, lineNum);
                    i += 4;
                    break;
                case "SCALE" when i + 3 < t.Count:
                    el.Scale = ParseVec3(t, i + 1, lineNum);
                    i += 4;
                    break;
                case "MAT" when i + 1 < t.Count:
                case "MAT_OVERRIDE" when i + 1 < t.Count:
                    el.MaterialOverride = t[i + 1];
                    i += 2;
                    break;
                case "LAYER" when i + 1 < t.Count:
                    el.Layer = t[i + 1];
                    i += 2;
                    break;
                default:
                    diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Warning, $"Unknown MESH token '{t[i]}'."));
                    i++;
                    break;
            }
        }
        return el;
    }

    private static GreebleElement? ParseGreeble(List<string> t, int lineNum, List<ParseDiagnostic> diags)
    {
        if (t.Count < 2)
        {
            diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Error, "GREEBLE syntax: GREEBLE <mat> POS x y z SIZE sx sy sz [ROT rx ry rz] [STYLE panels|ribs|vents|scatter] [DENSITY n] [HEIGHT h] [SEED s] [ACCENT mat] [LAYER l]"));
            return null;
        }
        var el = new GreebleElement { LineNumber = lineNum, Material = t[1] };
        int i = 2;
        while (i < t.Count)
        {
            string k = t[i].ToUpperInvariant();
            switch (k)
            {
                case "POS" when i + 3 < t.Count:
                    el.Position = ParseVec3(t, i + 1, lineNum);
                    i += 4;
                    break;
                case "SIZE" when i + 3 < t.Count:
                    el.Size = ParseVec3(t, i + 1, lineNum);
                    i += 4;
                    break;
                case "ROT" when i + 3 < t.Count:
                    el.RotationDeg = ParseVec3(t, i + 1, lineNum);
                    i += 4;
                    break;
                case "STYLE" when i + 1 < t.Count:
                    if (Enum.TryParse<GreebleStyle>(t[i + 1], true, out var style))
                        el.Style = style;
                    else
                        diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Warning, $"Unknown GREEBLE style '{t[i + 1]}'."));
                    i += 2;
                    break;
                case "DENSITY" when i + 1 < t.Count:
                    el.Density = System.Math.Clamp((int)System.Math.Round(ParseDouble(t[i + 1], lineNum, "DENSITY")), 1, 24);
                    i += 2;
                    break;
                case "HEIGHT" when i + 1 < t.Count:
                    el.Height = System.Math.Max(0.01, ParseDouble(t[i + 1], lineNum, "HEIGHT"));
                    i += 2;
                    break;
                case "SEED" when i + 1 < t.Count:
                    el.Seed = (int)System.Math.Round(ParseDouble(t[i + 1], lineNum, "SEED"));
                    i += 2;
                    break;
                case "ACCENT" when i + 1 < t.Count:
                    el.AccentMaterial = t[i + 1];
                    i += 2;
                    break;
                case "LAYER" when i + 1 < t.Count:
                    el.Layer = t[i + 1];
                    i += 2;
                    break;
                default:
                    diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Warning, $"Unknown GREEBLE token '{t[i]}'."));
                    i++;
                    break;
            }
        }
        return el;
    }

    private static void ParseOptionalTrailing(List<string> t, int start, TdcadElement el, int lineNum, List<ParseDiagnostic> diags)
    {
        int i = start;
        while (i < t.Count)
        {
            if (t[i].Equals("LAYER", StringComparison.OrdinalIgnoreCase) && i + 1 < t.Count)
            {
                el.Layer = t[i + 1];
                i += 2;
            }
            else
            {
                diags.Add(new ParseDiagnostic(lineNum, DiagnosticSeverity.Warning, $"Unexpected token '{t[i]}'."));
                i++;
            }
        }
    }

    private static Vec3 ParseVec3(List<string> t, int index, int lineNum) =>
        new(
            ParseDouble(t[index], lineNum, "X"),
            ParseDouble(t[index + 1], lineNum, "Y"),
            ParseDouble(t[index + 2], lineNum, "Z"));

    private static double ParseDouble(string token, int lineNum, string field)
    {
        if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double val))
            return val;
        throw new FormatException($"Line {lineNum}: Invalid number '{token}' for {field}.");
    }
}
