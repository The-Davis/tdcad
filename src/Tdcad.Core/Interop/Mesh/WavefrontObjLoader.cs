using System.Collections.Concurrent;
using System.Globalization;
using Tdcad.Core.Math;

namespace Tdcad.Core.Interop.Mesh;

public sealed record ObjTriangle(
    Vec3 P0,
    Vec3 P1,
    Vec3 P2,
    Vec3? N0,
    Vec3? N1,
    Vec3? N2,
    Vec2 Uv0,
    Vec2 Uv1,
    Vec2 Uv2,
    string MaterialName,
    string GroupName);

public sealed class ObjMeshData
{
    public string FilePath { get; init; } = "";
    public string? MtlLib { get; set; }
    public List<ObjTriangle> Triangles { get; } = [];
    public BBox LocalBounds { get; set; } = BBox.Empty;
}

/// <summary>
/// Fast, cached Wavefront OBJ mesh loader for high-detail smooth-shaded character and prop meshes.
/// Cache invalidates automatically when the file's last-write timestamp changes.
/// </summary>
public static class WavefrontObjLoader
{
    private sealed record CacheEntry(DateTime LastWriteUtc, ObjMeshData Mesh);
    private static readonly ConcurrentDictionary<string, CacheEntry> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static ObjMeshData Load(string path)
    {
        string full = Path.GetFullPath(path);
        if (!File.Exists(full))
            throw new FileNotFoundException($"OBJ mesh file not found: {full}", full);

        DateTime mtime = File.GetLastWriteTimeUtc(full);
        if (Cache.TryGetValue(full, out var cached) && cached.LastWriteUtc == mtime)
            return cached.Mesh;

        ObjMeshData parsed = ParseFile(full);
        Cache[full] = new CacheEntry(mtime, parsed);
        return parsed;
    }

    public static void Invalidate(string path)
    {
        string full = Path.GetFullPath(path);
        Cache.TryRemove(full, out _);
    }

    private static ObjMeshData ParseFile(string fullPath)
    {
        var positions = new List<Vec3>(4096);
        var uvs = new List<Vec2>(4096);
        var normals = new List<Vec3>(4096);
        var mesh = new ObjMeshData { FilePath = fullPath };
        string currentMat = "default";
        string currentGroup = "default";
        var bounds = BBox.Empty;
        var faceIndices = new List<(int V, int Vt, int Vn)>(8);

        foreach (string rawLine in File.ReadLines(fullPath))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line[0] == '#') continue;

            if (line.StartsWith("v ", StringComparison.Ordinal))
            {
                var p = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length >= 4)
                {
                    var v = new Vec3(ParseD(p[1]), ParseD(p[2]), ParseD(p[3]));
                    positions.Add(v);
                    bounds.Expand(v);
                }
            }
            else if (line.StartsWith("vt ", StringComparison.Ordinal))
            {
                var p = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length >= 3)
                    uvs.Add(new Vec2(ParseD(p[1]), ParseD(p[2])));
            }
            else if (line.StartsWith("vn ", StringComparison.Ordinal))
            {
                var p = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length >= 4)
                    normals.Add(new Vec3(ParseD(p[1]), ParseD(p[2]), ParseD(p[3])).Normalized());
            }
            else if (line.StartsWith("f ", StringComparison.Ordinal))
            {
                var p = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 4) continue;
                faceIndices.Clear();
                for (int i = 1; i < p.Length; i++)
                    faceIndices.Add(ParseFaceVertex(p[i], positions.Count, uvs.Count, normals.Count));

                var v0 = faceIndices[0];
                for (int i = 1; i + 1 < faceIndices.Count; i++)
                {
                    var v1 = faceIndices[i];
                    var v2 = faceIndices[i + 1];
                    if (v0.V < 0 || v0.V >= positions.Count ||
                        v1.V < 0 || v1.V >= positions.Count ||
                        v2.V < 0 || v2.V >= positions.Count)
                        continue;

                    Vec3? n0 = v0.Vn >= 0 && v0.Vn < normals.Count ? normals[v0.Vn] : null;
                    Vec3? n1 = v1.Vn >= 0 && v1.Vn < normals.Count ? normals[v1.Vn] : null;
                    Vec3? n2 = v2.Vn >= 0 && v2.Vn < normals.Count ? normals[v2.Vn] : null;

                    Vec2 uv0 = v0.Vt >= 0 && v0.Vt < uvs.Count ? uvs[v0.Vt] : Vec2.Zero;
                    Vec2 uv1 = v1.Vt >= 0 && v1.Vt < uvs.Count ? uvs[v1.Vt] : new Vec2(1, 0);
                    Vec2 uv2 = v2.Vt >= 0 && v2.Vt < uvs.Count ? uvs[v2.Vt] : new Vec2(0, 1);

                    mesh.Triangles.Add(new ObjTriangle(
                        positions[v0.V], positions[v1.V], positions[v2.V],
                        n0, n1, n2,
                        uv0, uv1, uv2,
                        currentMat, currentGroup));
                }
            }
            else if (line.StartsWith("usemtl ", StringComparison.OrdinalIgnoreCase))
            {
                currentMat = line[7..].Trim();
                if (string.IsNullOrEmpty(currentMat)) currentMat = "default";
            }
            else if (line.StartsWith("mtllib ", StringComparison.OrdinalIgnoreCase))
            {
                mesh.MtlLib ??= line[7..].Trim();
            }
            else if (line.StartsWith("g ", StringComparison.OrdinalIgnoreCase) || line.StartsWith("o ", StringComparison.OrdinalIgnoreCase))
            {
                string g = line[2..].Trim();
                if (!string.IsNullOrEmpty(g)) currentGroup = g;
            }
        }

        mesh.LocalBounds = bounds;
        return mesh;
    }

    private static (int V, int Vt, int Vn) ParseFaceVertex(string token, int posCount, int uvCount, int normCount)
    {
        int s1 = token.IndexOf('/');
        if (s1 < 0)
            return (ResolveIndex(token, posCount), -1, -1);

        int v = ResolveIndex(token.AsSpan(0, s1), posCount);
        int s2 = token.IndexOf('/', s1 + 1);
        if (s2 < 0)
        {
            int vtOnly = ResolveIndex(token.AsSpan(s1 + 1), uvCount);
            return (v, vtOnly, -1);
        }

        int vt = s2 > s1 + 1 ? ResolveIndex(token.AsSpan(s1 + 1, s2 - s1 - 1), uvCount) : -1;
        int vn = s2 + 1 < token.Length ? ResolveIndex(token.AsSpan(s2 + 1), normCount) : -1;
        return (v, vt, vn);
    }

    private static int ResolveIndex(ReadOnlySpan<char> span, int count)
    {
        if (span.IsEmpty || !int.TryParse(span, NumberStyles.Integer, CultureInfo.InvariantCulture, out int raw))
            return -1;
        if (raw > 0) return raw - 1;
        if (raw < 0) return count + raw;
        return -1;
    }

    private static double ParseD(string s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0.0;
}
