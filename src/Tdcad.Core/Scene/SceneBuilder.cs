using Tdcad.Core.Document;
using Tdcad.Core.Greebling;
using Tdcad.Core.Interop.Mesh;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Scene;

public sealed record RenderTriangle(
    Vec3 P0, Vec3 P1, Vec3 P2,
    Vec3 Normal,
    Vec2 Uv0, Vec2 Uv1, Vec2 Uv2,
    string MaterialName,
    string LayerName,
    int SourceLineNumber,
    float EffectiveAlpha,
    bool IsCutaway,
    Vec3? N0 = null,
    Vec3? N1 = null,
    Vec3? N2 = null)
{
    public Vec3 Normal0 => N0 ?? Normal;
    public Vec3 Normal1 => N1 ?? Normal;
    public Vec3 Normal2 => N2 ?? Normal;
}

public sealed record RenderLine(
    Vec3 P0, Vec3 P1,
    string MaterialName,
    int SourceLineNumber,
    bool IsExplicitLine);

public sealed record RenderPoint(
    string Name,
    Vec3 Position,
    int SourceLineNumber);

public sealed record FacePickHit(
    int SourceLineNumber,
    Vec3 HitPoint,
    Vec3 FaceNormal,
    Vec3 FaceTangent,
    Vec3 FaceBitangent,
    double Distance);

public sealed class BuiltScene
{
    public List<RenderTriangle> Triangles { get; } = [];
    public List<RenderLine> Lines { get; } = [];
    public List<RenderPoint> Points { get; } = [];
    public Dictionary<string, MaterialDef> Materials { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<int, BBox> ElementBounds { get; } = [];
    public BBox TotalBounds { get; set; } = BBox.Empty;

    public FacePickHit? Pick(Ray ray, double pointLineTolerance = 0.22)
    {
        double bestT = double.MaxValue;
        FacePickHit? best = null;

        // 1. Check triangles (prefer closest surface hit)
        foreach (var tri in Triangles)
        {
            if (ray.IntersectsTriangle(tri.P0, tri.P1, tri.P2, out double t) && t < bestT)
            {
                bestT = t;
                Vec3 n = tri.Normal.LengthSquared > 1e-10 ? tri.Normal.Normalized() : Vec3.UnitY;
                // Ensure normal faces toward camera ray
                if (Vec3.Dot(n, ray.Direction) > 0) n = -n;
                Vec3 edge = (tri.P1 - tri.P0);
                Vec3 tangent = edge.LengthSquared > 1e-10 ? edge.Normalized() : (System.Math.Abs(n.Y) < 0.9 ? Vec3.Cross(Vec3.UnitY, n).Normalized() : Vec3.UnitX);
                Vec3 bitangent = Vec3.Cross(n, tangent).Normalized();
                best = new FacePickHit(tri.SourceLineNumber, ray.At(t), n, tangent, bitangent, t);
            }
        }

        // 2. Check points if closer or no triangle hit
        foreach (var pt in Points)
        {
            double dist = ray.DistanceToPoint(pt.Position, out double t);
            if (dist <= pointLineTolerance && t < bestT)
            {
                bestT = t;
                best = new FacePickHit(pt.SourceLineNumber, pt.Position, Vec3.UnitY, Vec3.UnitX, Vec3.UnitZ, t);
            }
        }

        // 3. Check explicit lines if no close hit
        if (best is null)
        {
            foreach (var ln in Lines)
            {
                if (!ln.IsExplicitLine) continue;
                double dist = ray.DistanceToSegment(ln.P0, ln.P1, out double t);
                if (dist <= pointLineTolerance && t < bestT)
                {
                    bestT = t;
                    best = new FacePickHit(ln.SourceLineNumber, ray.At(t), Vec3.UnitY, Vec3.UnitX, Vec3.UnitZ, t);
                }
            }
        }

        return best;
    }
}

public static class SceneBuilder
{
    public static BuiltScene Build(TdcadDocument doc, Func<string, TdcadDocument?>? externalFileLoader = null)
    {
        var scene = new BuiltScene();
        foreach (var kv in doc.Materials)
            scene.Materials[kv.Key] = kv.Value;

        string? baseDir = !string.IsNullOrWhiteSpace(doc.FilePath) ? Path.GetDirectoryName(doc.FilePath) : null;
        var fileCache = new Dictionary<string, TdcadDocument?>(StringComparer.OrdinalIgnoreCase);

        TdcadDocument? LoadExternal(string relOrAbs)
        {
            if (externalFileLoader is not null)
                return externalFileLoader(relOrAbs);
            string full = Path.IsPathRooted(relOrAbs) || baseDir is null
                ? relOrAbs
                : Path.GetFullPath(Path.Combine(baseDir, relOrAbs));
            if (fileCache.TryGetValue(full, out var cached)) return cached;
            if (!File.Exists(full))
            {
                fileCache[full] = null;
                return null;
            }
            string text = File.ReadAllText(full);
            var parsed = TdcadParser.Parse(text, full);
            fileCache[full] = parsed;
            return parsed;
        }

        var totalBounds = BBox.Empty;
        var visitedStack = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var line in doc.Lines)
        {
            if (line.SubmodelScope is not null) continue;
            if (line.Element is not GeometryElement geom) continue;

            EmitElement(doc, geom, Mat4.Identity, null, geom.Layer, line.LineNumber, scene, ref totalBounds, LoadExternal, visitedStack, 0);
        }

        scene.TotalBounds = totalBounds;
        return scene;
    }

    private static void EmitElement(
        TdcadDocument scopeDoc,
        GeometryElement element,
        Mat4 xform,
        string? matOverride,
        string effectiveLayerName,
        int topSourceLine,
        BuiltScene scene,
        ref BBox totalBounds,
        Func<string, TdcadDocument?> loadExternal,
        HashSet<string> visitedStack,
        int depth)
    {
        if (depth > 16) return;

        // Layer visibility / cutaway resolution
        var layer = scopeDoc.ResolveLayer(effectiveLayerName);
        if (layer.Hidden) return;

        string matName = !string.IsNullOrWhiteSpace(matOverride) ? matOverride : element.Material;
        var mat = scopeDoc.ResolveMaterial(matName);
        if (!scene.Materials.ContainsKey(mat.Name))
            scene.Materials[mat.Name] = mat;

        float effAlpha = mat.Alpha;
        bool isCutaway = mat.IsCutaway || layer.Cutaway;
        if (layer.Cutaway)
            effAlpha = System.Math.Min(effAlpha, layer.Alpha);

        switch (element)
        {
            case PtElement pt:
            {
                Vec3 wp = xform.TransformPoint(pt.Position);
                scene.Points.Add(new RenderPoint(pt.Name, wp, topSourceLine));
                ExpandBounds(scene, topSourceLine, wp, ref totalBounds);
                break;
            }

            case LineElement ln:
            {
                Vec3 a = xform.TransformPoint(ln.P1);
                Vec3 b = xform.TransformPoint(ln.P2);
                scene.Lines.Add(new RenderLine(a, b, mat.Name, topSourceLine, true));
                ExpandBounds(scene, topSourceLine, a, ref totalBounds);
                ExpandBounds(scene, topSourceLine, b, ref totalBounds);
                break;
            }

            case TriElement tri:
            {
                Vec3 a = xform.TransformPoint(tri.P1);
                Vec3 b = xform.TransformPoint(tri.P2);
                Vec3 c = xform.TransformPoint(tri.P3);
                Vec2 uv0, uv1, uv2;
                if (tri.HasExplicitUv)
                {
                    uv0 = tri.Uv1; uv1 = tri.Uv2; uv2 = tri.Uv3;
                }
                else
                {
                    ComputePlanarUv(a, b, c, out uv0, out uv1, out uv2);
                }
                EmitTriangle(scene, a, b, c, uv0, uv1, uv2, mat.Name, effectiveLayerName, topSourceLine, effAlpha, isCutaway, ref totalBounds);
                EmitEdge(scene, a, b, mat.Name, topSourceLine);
                EmitEdge(scene, b, c, mat.Name, topSourceLine);
                EmitEdge(scene, c, a, mat.Name, topSourceLine);
                break;
            }

            case QuadElement q:
            {
                Vec3 p1 = xform.TransformPoint(q.P1);
                Vec3 p2 = xform.TransformPoint(q.P2);
                Vec3 p3 = xform.TransformPoint(q.P3);
                Vec3 p4 = xform.TransformPoint(q.P4);
                Vec2 u1, u2, u3, u4;
                if (q.HasExplicitUv)
                {
                    u1 = q.Uv1; u2 = q.Uv2; u3 = q.Uv3; u4 = q.Uv4;
                }
                else
                {
                    u1 = new Vec2(0, 0); u2 = new Vec2(1, 0); u3 = new Vec2(1, 1); u4 = new Vec2(0, 1);
                }
                EmitTriangle(scene, p1, p2, p3, u1, u2, u3, mat.Name, effectiveLayerName, topSourceLine, effAlpha, isCutaway, ref totalBounds);
                EmitTriangle(scene, p1, p3, p4, u1, u3, u4, mat.Name, effectiveLayerName, topSourceLine, effAlpha, isCutaway, ref totalBounds);
                EmitEdge(scene, p1, p2, mat.Name, topSourceLine);
                EmitEdge(scene, p2, p3, mat.Name, topSourceLine);
                EmitEdge(scene, p3, p4, mat.Name, topSourceLine);
                EmitEdge(scene, p4, p1, mat.Name, topSourceLine);
                break;
            }

            case BoxElement box:
            {
                Mat4 m = xform * Mat4.FromTRS(box.Position, box.RotationDeg, Vec3.One);
                EmitBox(scene, m, box.Size, mat.Name, effectiveLayerName, topSourceLine, effAlpha, isCutaway, ref totalBounds);
                break;
            }

            case WedgeElement wedge:
            {
                Mat4 m = xform * Mat4.FromTRS(wedge.Position, wedge.RotationDeg, Vec3.One);
                EmitWedge(scene, m, wedge.Size, mat.Name, effectiveLayerName, topSourceLine, effAlpha, isCutaway, ref totalBounds);
                break;
            }

            case CylElement cyl:
            {
                Mat4 m = xform * Mat4.FromTRS(cyl.Position, cyl.RotationDeg, Vec3.One);
                EmitCylinder(scene, m, cyl.Radius, cyl.Length, cyl.Segments, mat.Name, effectiveLayerName, topSourceLine, effAlpha, isCutaway, ref totalBounds);
                break;
            }

            case GreebleElement g:
            {
                Mat4 m = xform * Mat4.FromTRS(g.Position, g.RotationDeg, Vec3.One);
                var expanded = GreebleGenerator.ExpandLocal(g);
                foreach (var child in expanded)
                {
                    EmitElement(scopeDoc, child, m, matOverride, effectiveLayerName, topSourceLine, scene, ref totalBounds, loadExternal, visitedStack, depth + 1);
                }
                break;
            }

            case RefElement r:
            {
                Mat4 m = xform * Mat4.FromTRS(r.Position, r.RotationDeg, r.Scale);
                string? nextOverride = !string.IsNullOrWhiteSpace(matOverride) ? matOverride : r.MaterialOverride;

                if (r.IsInlineSubmodel)
                {
                    string smKey = $"#{r.InlineSubmodelName}";
                    if (!visitedStack.Add(smKey)) return;
                    try
                    {
                        if (scopeDoc.Submodels.TryGetValue(r.InlineSubmodelName, out var subLines))
                        {
                            foreach (var sl in subLines)
                            {
                                if (sl.Element is GeometryElement child)
                                    EmitElement(scopeDoc, child, m, nextOverride, effectiveLayerName, topSourceLine, scene, ref totalBounds, loadExternal, visitedStack, depth + 1);
                            }
                        }
                    }
                    finally
                    {
                        visitedStack.Remove(smKey);
                    }
                }
                else
                {
                    if (!visitedStack.Add(r.Target)) return;
                    try
                    {
                        var extDoc = loadExternal(r.Target);
                        if (extDoc is not null)
                        {
                            string? scopeDir = !string.IsNullOrWhiteSpace(scopeDoc.FilePath) ? Path.GetDirectoryName(scopeDoc.FilePath) : null;
                            string? extDir = !string.IsNullOrWhiteSpace(extDoc.FilePath) ? Path.GetDirectoryName(extDoc.FilePath) : null;
                            bool diffDir = !string.IsNullOrWhiteSpace(extDir) &&
                                           !string.Equals(Path.GetFullPath(extDir), scopeDir is null ? "" : Path.GetFullPath(scopeDir), StringComparison.OrdinalIgnoreCase);

                            foreach (var kv in extDoc.Materials)
                            {
                                if (!scene.Materials.ContainsKey(kv.Key))
                                {
                                    MaterialDef extMat = kv.Value;
                                    if (diffDir && !string.IsNullOrWhiteSpace(extMat.TexturePath) && !Path.IsPathRooted(extMat.TexturePath))
                                    {
                                        string rebased = Path.GetFullPath(Path.Combine(extDir!, extMat.TexturePath.Replace('/', Path.DirectorySeparatorChar)));
                                        if (File.Exists(rebased))
                                        {
                                            extMat = new MaterialDef
                                            {
                                                Name = extMat.Name, Color = extMat.Color, Alpha = extMat.Alpha,
                                                Roughness = extMat.Roughness, Metallic = extMat.Metallic, Emissive = extMat.Emissive,
                                                TexturePath = rebased, Tile = extMat.Tile, IsCutaway = extMat.IsCutaway
                                            };
                                        }
                                    }
                                    scene.Materials[kv.Key] = extMat;
                                }
                            }

                            foreach (var line in extDoc.Lines)
                            {
                                if (line.SubmodelScope is not null) continue;
                                if (line.Element is GeometryElement child)
                                    EmitElement(extDoc, child, m, nextOverride, effectiveLayerName, topSourceLine, scene, ref totalBounds, loadExternal, visitedStack, depth + 1);
                            }
                        }
                    }
                    finally
                    {
                        visitedStack.Remove(r.Target);
                    }
                }
                break;
            }

            case MeshElement mesh:
            {
                if (string.IsNullOrWhiteSpace(mesh.Target)) break;
                string? scopeDir = !string.IsNullOrWhiteSpace(scopeDoc.FilePath) ? Path.GetDirectoryName(scopeDoc.FilePath) : null;
                string fullObjPath = Path.IsPathRooted(mesh.Target) || string.IsNullOrWhiteSpace(scopeDir)
                    ? mesh.Target
                    : Path.GetFullPath(Path.Combine(scopeDir, mesh.Target.Replace('/', Path.DirectorySeparatorChar)));
                if (!File.Exists(fullObjPath)) break;

                var objMesh = WavefrontObjLoader.Load(fullObjPath);
                Mat4 m = xform * Mat4.FromTRS(mesh.Position, mesh.RotationDeg, mesh.Scale);
                string? effOverride = !string.IsNullOrWhiteSpace(matOverride) ? matOverride : mesh.MaterialOverride;

                foreach (var tri in objMesh.Triangles)
                {
                    Vec3 p0 = m.TransformPoint(tri.P0);
                    Vec3 p1 = m.TransformPoint(tri.P1);
                    Vec3 p2 = m.TransformPoint(tri.P2);
                    Vec3 faceNorm = Vec3.Cross(p1 - p0, p2 - p0).Normalized();
                    if (faceNorm.LengthSquared < 1e-10) faceNorm = Vec3.UnitY;

                    Vec3? n0 = tri.N0.HasValue ? TransformNormal(m, tri.N0.Value) : null;
                    Vec3? n1 = tri.N1.HasValue ? TransformNormal(m, tri.N1.Value) : null;
                    Vec3? n2 = tri.N2.HasValue ? TransformNormal(m, tri.N2.Value) : null;

                    string triMatName = !string.IsNullOrWhiteSpace(effOverride) ? effOverride : tri.MaterialName;
                    var triMat = scopeDoc.ResolveMaterial(triMatName);
                    if (!scene.Materials.ContainsKey(triMat.Name))
                        scene.Materials[triMat.Name] = triMat;

                    float triEffAlpha = triMat.Alpha;
                    bool triCutaway = triMat.IsCutaway || layer.Cutaway;
                    if (layer.Cutaway)
                        triEffAlpha = System.Math.Min(triEffAlpha, layer.Alpha);

                    scene.Triangles.Add(new RenderTriangle(
                        p0, p1, p2, faceNorm,
                        tri.Uv0, tri.Uv1, tri.Uv2,
                        triMat.Name, effectiveLayerName, topSourceLine,
                        triEffAlpha, triCutaway,
                        n0, n1, n2));

                    ExpandBounds(scene, topSourceLine, p0, ref totalBounds);
                    ExpandBounds(scene, topSourceLine, p1, ref totalBounds);
                    ExpandBounds(scene, topSourceLine, p2, ref totalBounds);
                }
                break;
            }
        }
    }

    private static Vec3 TransformNormal(Mat4 m, Vec3 n)
    {
        double c00 = m.M11 * m.M22 - m.M12 * m.M21;
        double c01 = m.M12 * m.M20 - m.M10 * m.M22;
        double c02 = m.M10 * m.M21 - m.M11 * m.M20;
        double c10 = m.M02 * m.M21 - m.M01 * m.M22;
        double c11 = m.M00 * m.M22 - m.M02 * m.M20;
        double c12 = m.M01 * m.M20 - m.M00 * m.M21;
        double c20 = m.M01 * m.M12 - m.M02 * m.M11;
        double c21 = m.M02 * m.M10 - m.M00 * m.M12;
        double c22 = m.M00 * m.M11 - m.M01 * m.M10;
        double det = m.M00 * c00 + m.M01 * c01 + m.M02 * c02;
        double sign = det < 0 ? -1.0 : 1.0;

        Vec3 tn = new(
            (c00 * n.X + c01 * n.Y + c02 * n.Z) * sign,
            (c10 * n.X + c11 * n.Y + c12 * n.Z) * sign,
            (c20 * n.X + c21 * n.Y + c22 * n.Z) * sign);
        return tn.LengthSquared > 1e-12 ? tn.Normalized() : Vec3.UnitY;
    }

    private static void EmitBox(
        BuiltScene scene, Mat4 m, Vec3 size,
        string matName, string layerName, int lineNum, float alpha, bool isCutaway, ref BBox totalBounds)
    {
        double hx = size.X * 0.5, hy = size.Y * 0.5, hz = size.Z * 0.5;
        Vec3[] v =
        [
            m.TransformPoint(new Vec3(-hx, -hy,  hz)), // 0
            m.TransformPoint(new Vec3( hx, -hy,  hz)), // 1
            m.TransformPoint(new Vec3( hx,  hy,  hz)), // 2
            m.TransformPoint(new Vec3(-hx,  hy,  hz)), // 3
            m.TransformPoint(new Vec3(-hx, -hy, -hz)), // 4
            m.TransformPoint(new Vec3( hx, -hy, -hz)), // 5
            m.TransformPoint(new Vec3( hx,  hy, -hz)), // 6
            m.TransformPoint(new Vec3(-hx,  hy, -hz)), // 7
        ];

        int[,] faces =
        {
            { 0, 1, 2, 3 }, // +Z
            { 5, 4, 7, 6 }, // -Z
            { 1, 5, 6, 2 }, // +X
            { 4, 0, 3, 7 }, // -X
            { 3, 2, 6, 7 }, // +Y
            { 4, 5, 1, 0 }, // -Y
        };

        Vec2 u0 = new(0, 0), u1 = new(1, 0), u2 = new(1, 1), u3 = new(0, 1);
        for (int f = 0; f < 6; f++)
        {
            Vec3 a = v[faces[f, 0]], b = v[faces[f, 1]], c = v[faces[f, 2]], d = v[faces[f, 3]];
            EmitTriangle(scene, a, b, c, u0, u1, u2, matName, layerName, lineNum, alpha, isCutaway, ref totalBounds);
            EmitTriangle(scene, a, c, d, u0, u2, u3, matName, layerName, lineNum, alpha, isCutaway, ref totalBounds);
        }

        int[,] edges =
        {
            {0,1},{1,2},{2,3},{3,0},
            {4,5},{5,6},{6,7},{7,4},
            {0,4},{1,5},{2,6},{3,7}
        };
        for (int e = 0; e < 12; e++)
            EmitEdge(scene, v[edges[e, 0]], v[edges[e, 1]], matName, lineNum);
    }

    private static void EmitWedge(
        BuiltScene scene, Mat4 m, Vec3 size,
        string matName, string layerName, int lineNum, float alpha, bool isCutaway, ref BBox totalBounds)
    {
        // Ramp sloping down from -Z (top height +hy) to +Z (base height -hy)
        double hx = size.X * 0.5, hy = size.Y * 0.5, hz = size.Z * 0.5;
        Vec3[] v =
        [
            m.TransformPoint(new Vec3(-hx, -hy,  hz)), // 0 front-bottom-left
            m.TransformPoint(new Vec3( hx, -hy,  hz)), // 1 front-bottom-right
            m.TransformPoint(new Vec3(-hx, -hy, -hz)), // 2 back-bottom-left
            m.TransformPoint(new Vec3( hx, -hy, -hz)), // 3 back-bottom-right
            m.TransformPoint(new Vec3(-hx,  hy, -hz)), // 4 back-top-left
            m.TransformPoint(new Vec3( hx,  hy, -hz)), // 5 back-top-right
        ];

        Vec2 u0 = new(0, 0), u1 = new(1, 0), u2 = new(1, 1), u3 = new(0, 1);
        // Bottom quad
        EmitQuadFace(scene, v[2], v[3], v[1], v[0], u0, u1, u2, u3, matName, layerName, lineNum, alpha, isCutaway, ref totalBounds);
        // Back vertical quad
        EmitQuadFace(scene, v[3], v[2], v[4], v[5], u0, u1, u2, u3, matName, layerName, lineNum, alpha, isCutaway, ref totalBounds);
        // Sloped top quad
        EmitQuadFace(scene, v[0], v[1], v[5], v[4], u0, u1, u2, u3, matName, layerName, lineNum, alpha, isCutaway, ref totalBounds);
        // Left triangle
        EmitTriangle(scene, v[2], v[0], v[4], u0, u1, u3, matName, layerName, lineNum, alpha, isCutaway, ref totalBounds);
        // Right triangle
        EmitTriangle(scene, v[1], v[3], v[5], u0, u1, u2, matName, layerName, lineNum, alpha, isCutaway, ref totalBounds);

        int[,] edges =
        {
            {0,1},{1,3},{3,2},{2,0},
            {2,4},{3,5},{4,5},
            {0,4},{1,5}
        };
        for (int e = 0; e < 9; e++)
            EmitEdge(scene, v[edges[e, 0]], v[edges[e, 1]], matName, lineNum);
    }

    private static void EmitCylinder(
        BuiltScene scene, Mat4 m, double radius, double length, int segments,
        string matName, string layerName, int lineNum, float alpha, bool isCutaway, ref BBox totalBounds)
    {
        int seg = System.Math.Clamp(segments, 3, 96);
        double hh = length * 0.5;
        Vec3 topCenter = m.TransformPoint(new Vec3(0, hh, 0));
        Vec3 botCenter = m.TransformPoint(new Vec3(0, -hh, 0));

        var topRing = new Vec3[seg];
        var botRing = new Vec3[seg];
        for (int i = 0; i < seg; i++)
        {
            double ang = 2.0 * System.Math.PI * i / seg;
            double x = System.Math.Cos(ang) * radius;
            double z = System.Math.Sin(ang) * radius;
            topRing[i] = m.TransformPoint(new Vec3(x, hh, z));
            botRing[i] = m.TransformPoint(new Vec3(x, -hh, z));
        }

        for (int i = 0; i < seg; i++)
        {
            int next = (i + 1) % seg;
            double u0 = (double)i / seg;
            double u1 = (double)(i + 1) / seg;

            // Side quad (outward winding)
            EmitQuadFace(
                scene,
                botRing[next], botRing[i], topRing[i], topRing[next],
                new Vec2(u1, 0), new Vec2(u0, 0), new Vec2(u0, 1), new Vec2(u1, 1),
                matName, layerName, lineNum, alpha, isCutaway, ref totalBounds);

            // Top cap
            EmitTriangle(scene, topCenter, topRing[next], topRing[i], new Vec2(0.5, 0.5), new Vec2(1, 0), new Vec2(0, 0), matName, layerName, lineNum, alpha, isCutaway, ref totalBounds);
            // Bottom cap
            EmitTriangle(scene, botCenter, botRing[i], botRing[next], new Vec2(0.5, 0.5), new Vec2(0, 0), new Vec2(1, 0), matName, layerName, lineNum, alpha, isCutaway, ref totalBounds);

            EmitEdge(scene, topRing[i], topRing[next], matName, lineNum);
            EmitEdge(scene, botRing[i], botRing[next], matName, lineNum);
        }
    }

    private static void EmitQuadFace(
        BuiltScene scene, Vec3 a, Vec3 b, Vec3 c, Vec3 d,
        Vec2 ua, Vec2 ub, Vec2 uc, Vec2 ud,
        string matName, string layerName, int lineNum, float alpha, bool isCutaway, ref BBox totalBounds)
    {
        EmitTriangle(scene, a, b, c, ua, ub, uc, matName, layerName, lineNum, alpha, isCutaway, ref totalBounds);
        EmitTriangle(scene, a, c, d, ua, uc, ud, matName, layerName, lineNum, alpha, isCutaway, ref totalBounds);
    }

    private static void EmitTriangle(
        BuiltScene scene, Vec3 a, Vec3 b, Vec3 c,
        Vec2 ua, Vec2 ub, Vec2 uc,
        string matName, string layerName, int lineNum, float alpha, bool isCutaway, ref BBox totalBounds)
    {
        Vec3 n = Vec3.Cross(b - a, c - a).Normalized();
        if (n.LengthSquared < 1e-10) n = Vec3.UnitY;
        scene.Triangles.Add(new RenderTriangle(a, b, c, n, ua, ub, uc, matName, layerName, lineNum, alpha, isCutaway));
        ExpandBounds(scene, lineNum, a, ref totalBounds);
        ExpandBounds(scene, lineNum, b, ref totalBounds);
        ExpandBounds(scene, lineNum, c, ref totalBounds);
    }

    private static void EmitEdge(BuiltScene scene, Vec3 a, Vec3 b, string matName, int lineNum) =>
        scene.Lines.Add(new RenderLine(a, b, matName, lineNum, false));

    private static void ExpandBounds(BuiltScene scene, int lineNum, Vec3 p, ref BBox total)
    {
        total.Expand(p);
        if (!scene.ElementBounds.TryGetValue(lineNum, out var eb))
            eb = BBox.Empty;
        eb.Expand(p);
        scene.ElementBounds[lineNum] = eb;
    }

    private static void ComputePlanarUv(Vec3 a, Vec3 b, Vec3 c, out Vec2 ua, out Vec2 ub, out Vec2 uc)
    {
        Vec3 ab = b - a;
        double len = ab.Length;
        if (len < 1e-8)
        {
            ua = Vec2.Zero; ub = new Vec2(1, 0); uc = new Vec2(0, 1);
            return;
        }
        Vec3 uAxis = ab / len;
        Vec3 n = Vec3.Cross(ab, c - a).Normalized();
        Vec3 vAxis = Vec3.Cross(n, uAxis).Normalized();
        Vec3 ac = c - a;
        ua = new Vec2(0, 0);
        ub = new Vec2(len, 0);
        uc = new Vec2(Vec3.Dot(ac, uAxis), Vec3.Dot(ac, vAxis));
    }
}
