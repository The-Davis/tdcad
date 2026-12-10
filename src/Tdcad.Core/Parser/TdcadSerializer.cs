using System.Globalization;
using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;

namespace Tdcad.Core.Parser;

public static class TdcadSerializer
{
    private static string F(double v)
    {
        if (System.Math.Abs(v) < 1e-9) v = 0;
        return v.ToString("0.####", CultureInfo.InvariantCulture);
    }

    private static string F3(Vec3 v) => $"{F(v.X)} {F(v.Y)} {F(v.Z)}";

    private static bool IsNonZero(Vec3 v) =>
        System.Math.Abs(v.X) > 1e-6 || System.Math.Abs(v.Y) > 1e-6 || System.Math.Abs(v.Z) > 1e-6;

    private static bool IsNonOne(Vec3 v) =>
        System.Math.Abs(v.X - 1) > 1e-6 || System.Math.Abs(v.Y - 1) > 1e-6 || System.Math.Abs(v.Z - 1) > 1e-6;

    private static string QuoteIfNeeded(string s) =>
        s.Contains(' ') || s.Contains('/') || s.Contains('\\') ? $"\"{s}\"" : s;

    public static string SerializeElement(TdcadElement element, string? trailingComment = null, string indent = "")
    {
        var sb = new StringBuilder();
        sb.Append(indent);

        switch (element)
        {
            case UnitDirective u:
                sb.Append($"UNIT {u.Unit}");
                break;

            case MaterialDef m:
                sb.Append($"MAT {m.Name} COLOR {m.Color.ToHexRgb()}");
                if (m.Alpha < 0.999f) sb.Append($" ALPHA {F(m.Alpha)}");
                if (System.Math.Abs(m.Roughness - 0.45f) > 0.005f) sb.Append($" ROUGH {F(m.Roughness)}");
                if (System.Math.Abs(m.Metallic - 0.35f) > 0.005f) sb.Append($" METAL {F(m.Metallic)}");
                if (m.Emissive > 0.001f) sb.Append($" EMISSIVE {F(m.Emissive)}");
                if (!string.IsNullOrWhiteSpace(m.TexturePath)) sb.Append($" TEXTURE \"{m.TexturePath}\"");
                if (System.Math.Abs(m.Tile.X - 1) > 1e-4 || System.Math.Abs(m.Tile.Y - 1) > 1e-4)
                    sb.Append($" TILE {F(m.Tile.X)} {F(m.Tile.Y)}");
                if (m.IsCutaway) sb.Append(" CUTAWAY");
                break;

            case LayerDef l:
                sb.Append($"LAYER {l.Name}");
                if (l.Hidden) sb.Append(" HIDDEN");
                if (l.Cutaway) sb.Append(" CUTAWAY");
                if (l.Cutaway && System.Math.Abs(l.Alpha - 0.22f) > 0.005f) sb.Append($" ALPHA {F(l.Alpha)}");
                break;

            case SubmodelBegin b:
                sb.Append($"BEGIN SUBMODEL {b.Name}");
                break;

            case SubmodelEnd:
                sb.Append("END SUBMODEL");
                break;

            case PtElement pt:
                sb.Append($"PT {pt.Name} {F3(pt.Position)}");
                AppendLayer(sb, pt.Layer);
                break;

            case LineElement ln:
                sb.Append($"LINE {ln.Material} {F3(ln.P1)}   {F3(ln.P2)}");
                AppendLayer(sb, ln.Layer);
                break;

            case TriElement tri:
                sb.Append($"TRI {tri.Material} {F3(tri.P1)}   {F3(tri.P2)}   {F3(tri.P3)}");
                if (tri.HasExplicitUv)
                    sb.Append($" UV {F(tri.Uv1.X)} {F(tri.Uv1.Y)} {F(tri.Uv2.X)} {F(tri.Uv2.Y)} {F(tri.Uv3.X)} {F(tri.Uv3.Y)}");
                AppendLayer(sb, tri.Layer);
                break;

            case QuadElement q:
                sb.Append($"QUAD {q.Material} {F3(q.P1)}   {F3(q.P2)}   {F3(q.P3)}   {F3(q.P4)}");
                if (q.HasExplicitUv)
                    sb.Append($" UV {F(q.Uv1.X)} {F(q.Uv1.Y)} {F(q.Uv2.X)} {F(q.Uv2.Y)} {F(q.Uv3.X)} {F(q.Uv3.Y)} {F(q.Uv4.X)} {F(q.Uv4.Y)}");
                AppendLayer(sb, q.Layer);
                break;

            case BoxElement b:
                sb.Append($"BOX {b.Material} POS {F3(b.Position)} SIZE {F3(b.Size)}");
                if (IsNonZero(b.RotationDeg)) sb.Append($" ROT {F3(b.RotationDeg)}");
                AppendLayer(sb, b.Layer);
                break;

            case WedgeElement w:
                sb.Append($"WEDGE {w.Material} POS {F3(w.Position)} SIZE {F3(w.Size)}");
                if (IsNonZero(w.RotationDeg)) sb.Append($" ROT {F3(w.RotationDeg)}");
                AppendLayer(sb, w.Layer);
                break;

            case CylElement c:
                sb.Append($"CYL {c.Material} POS {F3(c.Position)} RAD {F(c.Radius)} LEN {F(c.Length)}");
                if (c.Segments != 20) sb.Append($" SEG {c.Segments}");
                if (IsNonZero(c.RotationDeg)) sb.Append($" ROT {F3(c.RotationDeg)}");
                AppendLayer(sb, c.Layer);
                break;

            case RefElement r:
                string target = r.IsInlineSubmodel ? r.Target : QuoteIfNeeded(r.Target);
                sb.Append($"REF {target} POS {F3(r.Position)}");
                if (IsNonZero(r.RotationDeg)) sb.Append($" ROT {F3(r.RotationDeg)}");
                if (IsNonOne(r.Scale)) sb.Append($" SCALE {F3(r.Scale)}");
                if (!string.IsNullOrWhiteSpace(r.MaterialOverride)) sb.Append($" MAT {r.MaterialOverride}");
                AppendLayer(sb, r.Layer);
                break;

            case MeshElement m:
                sb.Append($"MESH {QuoteIfNeeded(m.Target)} POS {F3(m.Position)}");
                if (IsNonZero(m.RotationDeg)) sb.Append($" ROT {F3(m.RotationDeg)}");
                if (IsNonOne(m.Scale)) sb.Append($" SCALE {F3(m.Scale)}");
                if (!string.IsNullOrWhiteSpace(m.MaterialOverride)) sb.Append($" MAT {m.MaterialOverride}");
                AppendLayer(sb, m.Layer);
                break;

            case GreebleElement g:
                sb.Append($"GREEBLE {g.Material} POS {F3(g.Position)} SIZE {F3(g.Size)}");
                if (IsNonZero(g.RotationDeg)) sb.Append($" ROT {F3(g.RotationDeg)}");
                sb.Append($" STYLE {g.Style.ToString().ToLowerInvariant()} DENSITY {g.Density} HEIGHT {F(g.Height)} SEED {g.Seed}");
                if (!string.IsNullOrWhiteSpace(g.AccentMaterial)) sb.Append($" ACCENT {g.AccentMaterial}");
                AppendLayer(sb, g.Layer);
                break;
        }

        if (!string.IsNullOrWhiteSpace(trailingComment))
            sb.Append($"  {trailingComment}");

        return sb.ToString();
    }

    private static void AppendLayer(StringBuilder sb, string layer)
    {
        if (!string.IsNullOrWhiteSpace(layer) && !layer.Equals("default", StringComparison.OrdinalIgnoreCase))
            sb.Append($" LAYER {layer}");
    }

    public static string ReplaceLineInSource(string source, int lineNumber, TdcadElement updatedElement)
    {
        var lines = source.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        int idx = lineNumber - 1;
        if (idx < 0 || idx >= lines.Length) return source;

        string existing = lines[idx];
        int leadingSpaces = 0;
        while (leadingSpaces < existing.Length && (existing[leadingSpaces] == ' ' || existing[leadingSpaces] == '\t'))
            leadingSpaces++;
        string indent = existing[..leadingSpaces];
        var (_, comment) = TdcadParser.Tokenize(existing);

        lines[idx] = SerializeElement(updatedElement, comment, indent);
        return string.Join(Environment.NewLine, lines);
    }
}
