using Tdcad.Core.Document;
using Tdcad.Core.Greebling;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;
using Tdcad.Core.Scene;

namespace Tdcad.Core.Editing;

public sealed record NudgePreset(string Name, double StepX, double StepY, double StepZ, double RotDeg);

public sealed class NudgeSettings
{
    public double StepX { get; set; } = 0.5;
    public double StepY { get; set; } = 0.5;
    public double StepZ { get; set; } = 0.5;
    public double RotationStepDeg { get; set; } = 15.0;

    public NudgePreset[] ActivePresets { get; private set; } = DefaultPresets;

    public static readonly NudgePreset[] DefaultPresets =
    [
        new("Coarse (F9)", 1.0, 1.0, 1.0, 45.0),
        new("Medium (F10)", 0.25, 0.25, 0.25, 15.0),
        new("Fine (F11)", 0.05, 0.05, 0.05, 5.0),
        new("Micro (F12)", 0.01, 0.01, 0.01, 1.0)
    ];

    public void SetPresets(NudgePreset[] presets, int selectIndex = 1)
    {
        if (presets.Length > 0)
            ActivePresets = presets;
        ApplyPreset(System.Math.Clamp(selectIndex, 0, ActivePresets.Length - 1));
    }

    public void ApplyPreset(int index)
    {
        if (index < 0 || index >= ActivePresets.Length) return;
        var p = ActivePresets[index];
        StepX = p.StepX;
        StepY = p.StepY;
        StepZ = p.StepZ;
        RotationStepDeg = p.RotDeg;
    }
}

public sealed class UndoRedoStack
{
    private readonly Stack<string> _undo = new();
    private readonly Stack<string> _redo = new();
    private const int MaxEntries = 100;

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    public void PushState(string source)
    {
        if (_undo.Count > 0 && _undo.Peek() == source) return;
        _undo.Push(source);
        _redo.Clear();
        if (_undo.Count > MaxEntries)
        {
            var items = _undo.ToArray();
            _undo.Clear();
            for (int i = System.Math.Min(items.Length - 1, MaxEntries - 1); i >= 0; i--)
                _undo.Push(items[i]);
        }
    }

    public string? Undo(string currentSource)
    {
        if (_undo.Count == 0) return null;
        _redo.Push(currentSource);
        return _undo.Pop();
    }

    public string? Redo(string currentSource)
    {
        if (_redo.Count == 0) return null;
        _undo.Push(currentSource);
        return _redo.Pop();
    }

    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
    }
}

public static class TransformService
{
    public static TdcadElement Translate(TdcadElement element, Vec3 delta)
    {
        var clone = element.Clone();
        switch (clone)
        {
            case PtElement pt:
                pt.Position += delta;
                break;
            case LineElement ln:
                ln.P1 += delta;
                ln.P2 += delta;
                break;
            case TriElement tri:
                tri.P1 += delta;
                tri.P2 += delta;
                tri.P3 += delta;
                break;
            case QuadElement q:
                q.P1 += delta;
                q.P2 += delta;
                q.P3 += delta;
                q.P4 += delta;
                break;
            case BoxElement b:
                b.Position += delta;
                break;
            case WedgeElement w:
                w.Position += delta;
                break;
            case CylElement c:
                c.Position += delta;
                break;
            case RefElement r:
                r.Position += delta;
                break;
            case MeshElement m:
                m.Position += delta;
                break;
            case GreebleElement g:
                g.Position += delta;
                break;
        }
        return clone;
    }

    public static TdcadElement Rotate(TdcadElement element, Vec3 deltaEulerDeg)
    {
        var clone = element.Clone();
        switch (clone)
        {
            case BoxElement b:
                b.RotationDeg = NormalizeEuler(b.RotationDeg + deltaEulerDeg);
                break;
            case WedgeElement w:
                w.RotationDeg = NormalizeEuler(w.RotationDeg + deltaEulerDeg);
                break;
            case CylElement c:
                c.RotationDeg = NormalizeEuler(c.RotationDeg + deltaEulerDeg);
                break;
            case RefElement r:
                r.RotationDeg = NormalizeEuler(r.RotationDeg + deltaEulerDeg);
                break;
            case MeshElement m:
                m.RotationDeg = NormalizeEuler(m.RotationDeg + deltaEulerDeg);
                break;
            case GreebleElement g:
                g.RotationDeg = NormalizeEuler(g.RotationDeg + deltaEulerDeg);
                break;
            case LineElement ln:
            {
                Vec3 c = (ln.P1 + ln.P2) * 0.5;
                var rot = Mat4.FromEulerDeg(deltaEulerDeg);
                ln.P1 = c + rot.TransformDirection(ln.P1 - c);
                ln.P2 = c + rot.TransformDirection(ln.P2 - c);
                break;
            }
            case TriElement tri:
            {
                Vec3 c = (tri.P1 + tri.P2 + tri.P3) / 3.0;
                var rot = Mat4.FromEulerDeg(deltaEulerDeg);
                tri.P1 = c + rot.TransformDirection(tri.P1 - c);
                tri.P2 = c + rot.TransformDirection(tri.P2 - c);
                tri.P3 = c + rot.TransformDirection(tri.P3 - c);
                break;
            }
            case QuadElement q:
            {
                Vec3 c = (q.P1 + q.P2 + q.P3 + q.P4) * 0.25;
                var rot = Mat4.FromEulerDeg(deltaEulerDeg);
                q.P1 = c + rot.TransformDirection(q.P1 - c);
                q.P2 = c + rot.TransformDirection(q.P2 - c);
                q.P3 = c + rot.TransformDirection(q.P3 - c);
                q.P4 = c + rot.TransformDirection(q.P4 - c);
                break;
            }
        }
        return clone;
    }

    public static string TranslateLines(string source, TdcadDocument doc, IEnumerable<int> lineNumbers, Vec3 delta)
    {
        var lines = source.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        foreach (int ln in lineNumbers.Distinct())
        {
            var docLine = doc.GetLine(ln);
            if (docLine?.Element is not GeometryElement geom) continue;
            var moved = Translate(geom, delta);
            lines[ln - 1] = FormatPreservingIndentAndComment(lines[ln - 1], moved);
        }
        return string.Join(Environment.NewLine, lines);
    }

    public static string RotateLines(string source, TdcadDocument doc, IEnumerable<int> lineNumbers, Vec3 deltaEulerDeg)
    {
        var lines = source.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        foreach (int ln in lineNumbers.Distinct())
        {
            var docLine = doc.GetLine(ln);
            if (docLine?.Element is not GeometryElement geom) continue;
            var rotated = Rotate(geom, deltaEulerDeg);
            lines[ln - 1] = FormatPreservingIndentAndComment(lines[ln - 1], rotated);
        }
        return string.Join(Environment.NewLine, lines);
    }

    public static TdcadElement MirrorX(TdcadElement element)
    {
        var clone = element.Clone();
        static Vec3 Flip(Vec3 v) => new(-v.X, v.Y, v.Z);
        static Vec3 FlipRot(Vec3 r) => new(r.X, -r.Y, -r.Z);

        switch (clone)
        {
            case PtElement pt:
                pt.Name = pt.Name.EndsWith("_L") ? pt.Name[..^2] + "_R" : pt.Name + "_mir";
                pt.Position = Flip(pt.Position);
                break;
            case LineElement ln:
                ln.P1 = Flip(ln.P1);
                ln.P2 = Flip(ln.P2);
                break;
            case TriElement tri:
                // Flip X and reverse winding so outward face normal stays consistent
                (tri.P1, tri.P2, tri.P3) = (Flip(tri.P1), Flip(tri.P3), Flip(tri.P2));
                if (tri.HasExplicitUv) (tri.Uv2, tri.Uv3) = (tri.Uv3, tri.Uv2);
                break;
            case QuadElement q:
                (q.P1, q.P2, q.P3, q.P4) = (Flip(q.P1), Flip(q.P4), Flip(q.P3), Flip(q.P2));
                if (q.HasExplicitUv) (q.Uv2, q.Uv4) = (q.Uv4, q.Uv2);
                break;
            case BoxElement b:
                b.Position = Flip(b.Position);
                b.RotationDeg = NormalizeEuler(FlipRot(b.RotationDeg));
                break;
            case WedgeElement w:
                w.Position = Flip(w.Position);
                w.RotationDeg = NormalizeEuler(FlipRot(w.RotationDeg));
                break;
            case CylElement c:
                c.Position = Flip(c.Position);
                c.RotationDeg = NormalizeEuler(FlipRot(c.RotationDeg));
                break;
            case RefElement r:
                r.Position = Flip(r.Position);
                r.RotationDeg = NormalizeEuler(FlipRot(r.RotationDeg));
                break;
            case MeshElement m:
                m.Position = Flip(m.Position);
                m.RotationDeg = NormalizeEuler(FlipRot(m.RotationDeg));
                break;
            case GreebleElement g:
                g.Position = Flip(g.Position);
                g.RotationDeg = NormalizeEuler(FlipRot(g.RotationDeg));
                break;
        }
        return clone;
    }

    public static Vec3 GetAnchorPosition(GeometryElement element) => element switch
    {
        PtElement pt => pt.Position,
        LineElement ln => (ln.P1 + ln.P2) * 0.5,
        TriElement tri => (tri.P1 + tri.P2 + tri.P3) / 3.0,
        QuadElement q => (q.P1 + q.P2 + q.P3 + q.P4) * 0.25,
        BoxElement b => b.Position,
        WedgeElement w => w.Position,
        CylElement c => c.Position,
        RefElement r => r.Position,
        MeshElement m => m.Position,
        GreebleElement g => g.Position,
        _ => Vec3.Zero
    };

    /// <summary>
    /// Finds a matching X-mirrored twin line in the same document (same element type at (-X, Y, Z) within tolerance).
    /// Returns null for centerline elements (|X| &lt; 0.04) or if no twin exists.
    /// </summary>
    public static int? FindMirroredTwinLine(TdcadDocument doc, int lineNumber, double tolerance = 0.08)
    {
        var srcLine = doc.GetLine(lineNumber);
        if (srcLine?.Element is not GeometryElement srcGeom || srcLine.SubmodelScope is not null)
            return null;

        Vec3 anchor = GetAnchorPosition(srcGeom);
        if (System.Math.Abs(anchor.X) < 0.04) return null;

        Vec3 target = new(-anchor.X, anchor.Y, anchor.Z);
        double bestDist = tolerance;
        int? bestLine = null;

        foreach (var cand in doc.GetMainGeometryLines())
        {
            if (cand.LineNumber == lineNumber) continue;
            if (cand.Element is not GeometryElement candGeom) continue;
            if (candGeom.GetType() != srcGeom.GetType()) continue;

            double dist = Vec3.Distance(GetAnchorPosition(candGeom), target);
            if (dist <= bestDist)
            {
                bestDist = dist;
                bestLine = cand.LineNumber;
            }
        }
        return bestLine;
    }

    public static string TranslateLinesSymmetricX(string source, TdcadDocument doc, IEnumerable<int> lineNumbers, Vec3 delta)
    {
        var selected = new HashSet<int>(lineNumbers);
        var lines = source.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var mirroredDelta = new Vec3(-delta.X, delta.Y, delta.Z);
        var movedTwins = new HashSet<int>();

        foreach (int ln in selected)
        {
            var docLine = doc.GetLine(ln);
            if (docLine?.Element is not GeometryElement geom) continue;
            lines[ln - 1] = FormatPreservingIndentAndComment(lines[ln - 1], Translate(geom, delta));

            int? twin = FindMirroredTwinLine(doc, ln);
            if (twin.HasValue && !selected.Contains(twin.Value) && movedTwins.Add(twin.Value))
            {
                var twinGeom = (GeometryElement)doc.GetLine(twin.Value)!.Element!;
                lines[twin.Value - 1] = FormatPreservingIndentAndComment(lines[twin.Value - 1], Translate(twinGeom, mirroredDelta));
            }
        }
        return string.Join(Environment.NewLine, lines);
    }

    public static string RotateLinesSymmetricX(string source, TdcadDocument doc, IEnumerable<int> lineNumbers, Vec3 deltaEulerDeg)
    {
        var selected = new HashSet<int>(lineNumbers);
        var lines = source.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var mirroredRot = new Vec3(deltaEulerDeg.X, -deltaEulerDeg.Y, -deltaEulerDeg.Z);
        var movedTwins = new HashSet<int>();

        foreach (int ln in selected)
        {
            var docLine = doc.GetLine(ln);
            if (docLine?.Element is not GeometryElement geom) continue;
            lines[ln - 1] = FormatPreservingIndentAndComment(lines[ln - 1], Rotate(geom, deltaEulerDeg));

            int? twin = FindMirroredTwinLine(doc, ln);
            if (twin.HasValue && !selected.Contains(twin.Value) && movedTwins.Add(twin.Value))
            {
                var twinGeom = (GeometryElement)doc.GetLine(twin.Value)!.Element!;
                lines[twin.Value - 1] = FormatPreservingIndentAndComment(lines[twin.Value - 1], Rotate(twinGeom, mirroredRot));
            }
        }
        return string.Join(Environment.NewLine, lines);
    }

    public static string DeleteLinesSymmetricX(string source, TdcadDocument doc, IEnumerable<int> lineNumbers)
    {
        var toDelete = new HashSet<int>(lineNumbers);
        foreach (int ln in lineNumbers.ToList())
        {
            int? twin = FindMirroredTwinLine(doc, ln);
            if (twin.HasValue) toDelete.Add(twin.Value);
        }
        return DeleteLines(source, toDelete);
    }

    public static List<TdcadElement> ExpandOffCenterWithMirrorX(IEnumerable<TdcadElement> elements)
    {
        var result = new List<TdcadElement>();
        foreach (var el in elements)
        {
            result.Add(el);
            if (el is GeometryElement g && System.Math.Abs(GetAnchorPosition(g).X) > 0.05)
                result.Add(MirrorX(g));
        }
        return result;
    }

    public static string MirrorLinesX(string source, TdcadDocument doc, IEnumerable<int> lineNumbers)
    {
        var lines = source.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').ToList();
        var sorted = lineNumbers.Distinct().OrderByDescending(x => x).ToList();
        foreach (int ln in sorted)
        {
            var docLine = doc.GetLine(ln);
            if (docLine?.Element is not GeometryElement geom) continue;
            var mirrored = MirrorX(geom);
            string formatted = FormatPreservingIndentAndComment(lines[ln - 1], mirrored);
            lines.Insert(ln, formatted);
        }
        return string.Join(Environment.NewLine, lines);
    }

    public static string DuplicateLines(string source, TdcadDocument doc, IEnumerable<int> lineNumbers, Vec3 offset)
    {
        var lines = source.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').ToList();
        var sorted = lineNumbers.Distinct().OrderByDescending(x => x).ToList();
        foreach (int ln in sorted)
        {
            var docLine = doc.GetLine(ln);
            if (docLine?.Element is not GeometryElement geom) continue;
            var dup = Translate(geom, offset);
            string formatted = FormatPreservingIndentAndComment(lines[ln - 1], dup);
            lines.Insert(ln, formatted);
        }
        return string.Join(Environment.NewLine, lines);
    }

    public static string DeleteLines(string source, IEnumerable<int> lineNumbers)
    {
        var removeSet = new HashSet<int>(lineNumbers);
        var lines = source.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var kept = new List<string>(lines.Length);
        for (int i = 0; i < lines.Length; i++)
        {
            if (!removeSet.Contains(i + 1))
                kept.Add(lines[i]);
        }
        return string.Join(Environment.NewLine, kept);
    }

    public static string SetMaterialOnLines(string source, TdcadDocument doc, IEnumerable<int> lineNumbers, string materialName)
    {
        var lines = source.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        foreach (int ln in lineNumbers.Distinct())
        {
            var docLine = doc.GetLine(ln);
            if (docLine?.Element is not GeometryElement geom) continue;
            var clone = (GeometryElement)geom.Clone();
            if (clone is RefElement r)
                r.MaterialOverride = materialName;
            else
                clone.Material = materialName;
            lines[ln - 1] = FormatPreservingIndentAndComment(lines[ln - 1], clone);
        }
        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>
    /// Explodes a BOX, WEDGE, or GREEBLE line into editable child lines (QUAD/TRI or baked primitives).
    /// </summary>
    public static string ExplodeLine(string source, TdcadDocument doc, int lineNumber)
    {
        var docLine = doc.GetLine(lineNumber);
        if (docLine?.Element is not GeometryElement geom) return source;

        var replacementElements = new List<TdcadElement>();
        if (geom is GreebleElement g)
        {
            replacementElements.AddRange(GreebleGenerator.BakeToWorldElements(g));
        }
        else if (geom is BoxElement box)
        {
            Mat4 m = Mat4.FromTRS(box.Position, box.RotationDeg, Vec3.One);
            double hx = box.Size.X * 0.5, hy = box.Size.Y * 0.5, hz = box.Size.Z * 0.5;
            Vec3[] v =
            [
                m.TransformPoint(new Vec3(-hx, -hy,  hz)),
                m.TransformPoint(new Vec3( hx, -hy,  hz)),
                m.TransformPoint(new Vec3( hx,  hy,  hz)),
                m.TransformPoint(new Vec3(-hx,  hy,  hz)),
                m.TransformPoint(new Vec3(-hx, -hy, -hz)),
                m.TransformPoint(new Vec3( hx, -hy, -hz)),
                m.TransformPoint(new Vec3( hx,  hy, -hz)),
                m.TransformPoint(new Vec3(-hx,  hy, -hz)),
            ];
            int[,] faces = { {0,1,2,3}, {5,4,7,6}, {1,5,6,2}, {4,0,3,7}, {3,2,6,7}, {4,5,1,0} };
            for (int f = 0; f < 6; f++)
            {
                replacementElements.Add(new QuadElement
                {
                    Material = box.Material,
                    Layer = box.Layer,
                    P1 = v[faces[f, 0]],
                    P2 = v[faces[f, 1]],
                    P3 = v[faces[f, 2]],
                    P4 = v[faces[f, 3]]
                });
            }
        }
        else
        {
            return source;
        }

        var lines = source.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').ToList();
        int idx = lineNumber - 1;
        string existing = lines[idx];
        int indentLen = 0;
        while (indentLen < existing.Length && (existing[indentLen] == ' ' || existing[indentLen] == '\t')) indentLen++;
        string indent = existing[..indentLen];

        lines.RemoveAt(idx);
        var serialized = replacementElements.Select(e => TdcadSerializer.SerializeElement(e, null, indent)).ToList();
        lines.InsertRange(idx, serialized);
        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>
    /// Computes Euler rotation (degrees) aligning local +Y to the picked face's normal (for Stick-to-Face placement).
    /// </summary>
    public static Vec3 ComputeFaceAlignedEulerDeg(FacePickHit hit)
    {
        Vec3 up = hit.FaceNormal.Normalized();
        Vec3 right = hit.FaceTangent.Normalized();
        Vec3 forward = Vec3.Cross(right, up).Normalized();
        if (forward.LengthSquared < 1e-8)
        {
            Vec3 refV = System.Math.Abs(up.Y) < 0.9 ? Vec3.UnitY : Vec3.UnitX;
            right = Vec3.Cross(refV, up).Normalized();
            forward = Vec3.Cross(right, up).Normalized();
        }
        // Re-orthogonalize right-handed basis (right, up, forward) where det = +1: right x up = forward
        right = Vec3.Cross(up, forward).Normalized();
        // Ensure det(right, up, forward) > 0: Cross(right, up) should equal forward
        if (Vec3.Dot(Vec3.Cross(right, up), forward) < 0)
            forward = -forward;

        var basis = Mat4.FromBasis(hit.HitPoint, right, up, forward);
        return NormalizeEuler(basis.ExtractEulerDeg());
    }

    private static Vec3 NormalizeEuler(Vec3 e) =>
        new(WrapAngle(e.X), WrapAngle(e.Y), WrapAngle(e.Z));

    private static double WrapAngle(double deg)
    {
        deg %= 360.0;
        if (deg > 180.0) deg -= 360.0;
        if (deg <= -180.0) deg += 360.0;
        return System.Math.Abs(deg) < 1e-6 ? 0 : deg;
    }

    private static string FormatPreservingIndentAndComment(string originalLine, TdcadElement updated)
    {
        int indentLen = 0;
        while (indentLen < originalLine.Length && (originalLine[indentLen] == ' ' || originalLine[indentLen] == '\t'))
            indentLen++;
        string indent = originalLine[..indentLen];
        var (_, comment) = TdcadParser.Tokenize(originalLine);
        return TdcadSerializer.SerializeElement(updated, comment, indent);
    }
}
