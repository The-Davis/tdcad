using System.Text;
using System.Text.Json;
using Tdcad.Core.Document;
using Tdcad.Core.Scene;

namespace Tdcad.Core.Export;

/// <summary>
/// Exports a self-contained binary glTF 2.0 (.glb) file with PBR materials, transparency, emissive, and embedded textures.
/// Opens natively in Blender (Cycles / Eevee), Windows 3D Viewer, and Unreal Engine.
/// </summary>
public static class GltfExporter
{
    public static byte[] ExportGlb(BuiltScene scene, string? sourceBaseDir = null)
    {
        using var binStream = new MemoryStream();
        using var bw = new BinaryWriter(binStream);

        var bufferViews = new List<object>();
        var accessors = new List<object>();
        var materials = new List<object>();
        var textures = new List<object>();
        var images = new List<object>();
        var primitives = new List<object>();

        var imageCache = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        int AddBufferView(byte[] data, int? target = null)
        {
            // Align to 4-byte boundary per glTF 2.0 spec
            while (binStream.Length % 4 != 0) bw.Write((byte)0);
            int offset = (int)binStream.Length;
            bw.Write(data);
            int idx = bufferViews.Count;
            if (target.HasValue)
                bufferViews.Add(new { buffer = 0, byteOffset = offset, byteLength = data.Length, target = target.Value });
            else
                bufferViews.Add(new { buffer = 0, byteOffset = offset, byteLength = data.Length });
            return idx;
        }

        int? TryEmbedTexture(string? texturePath)
        {
            if (string.IsNullOrWhiteSpace(texturePath)) return null;
            string full = Path.IsPathRooted(texturePath) || sourceBaseDir is null
                ? texturePath
                : Path.GetFullPath(Path.Combine(sourceBaseDir, texturePath));
            if (!File.Exists(full)) return null;
            if (imageCache.TryGetValue(full, out int existingTex)) return existingTex;

            string ext = Path.GetExtension(full).ToLowerInvariant();
            string? mime = ext switch
            {
                ".png" => "image/png",
                ".jpg" or ".jpeg" => "image/jpeg",
                _ => null
            };
            if (mime is null) return null;

            byte[] imgBytes = File.ReadAllBytes(full);
            int bvIdx = AddBufferView(imgBytes);
            int imgIdx = images.Count;
            images.Add(new { bufferView = bvIdx, mimeType = mime });
            int texIdx = textures.Count;
            textures.Add(new { source = imgIdx });
            imageCache[full] = texIdx;
            return texIdx;
        }

        // Group triangles by material & alpha bucket
        var groups = scene.Triangles
            .GroupBy(t => (t.MaterialName, AlphaKey: (int)System.Math.Round(t.EffectiveAlpha * 100)))
            .ToList();

        foreach (var grp in groups)
        {
            var tris = grp.ToList();
            if (tris.Count == 0) continue;

            var matDef = scene.Materials.TryGetValue(grp.Key.MaterialName, out var m) ? m : new MaterialDef();
            float alpha = grp.Key.AlphaKey / 100f;
            int? texIdx = TryEmbedTexture(matDef.TexturePath);

            int matIdx = materials.Count;
            var pbr = new Dictionary<string, object>
            {
                ["baseColorFactor"] = new[] { matDef.Color.R, matDef.Color.G, matDef.Color.B, alpha },
                ["metallicFactor"] = matDef.Metallic,
                ["roughnessFactor"] = matDef.Roughness
            };
            if (texIdx.HasValue)
            {
                pbr["baseColorTexture"] = new { index = texIdx.Value };
                // When textured, let texture color show cleanly (tinted by white unless opaque flat)
                pbr["baseColorFactor"] = new[] { 1f, 1f, 1f, alpha };
            }

            var matObj = new Dictionary<string, object>
            {
                ["name"] = $"{matDef.Name}_{grp.Key.AlphaKey}",
                ["pbrMetallicRoughness"] = pbr,
                ["doubleSided"] = true
            };
            if (alpha < 0.99f)
                matObj["alphaMode"] = "BLEND";
            if (matDef.Emissive > 0.01f)
            {
                float e = System.Math.Min(1f, matDef.Emissive * 0.4f);
                matObj["emissiveFactor"] = new[] { matDef.Color.R * e, matDef.Color.G * e, matDef.Color.B * e };
            }
            materials.Add(matObj);

            int vertCount = tris.Count * 3;
            var posBytes = new byte[vertCount * 12];
            var normBytes = new byte[vertCount * 12];
            var uvBytes = new byte[vertCount * 8];

            float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;

            int pOff = 0, nOff = 0, uOff = 0;
            void WriteVertex(Tdcad.Core.Math.Vec3 p, Tdcad.Core.Math.Vec3 n, Tdcad.Core.Math.Vec2 uv)
            {
                float x = (float)p.X, y = (float)p.Y, z = (float)p.Z;
                if (x < minX) minX = x; if (y < minY) minY = y; if (z < minZ) minZ = z;
                if (x > maxX) maxX = x; if (y > maxY) maxY = y; if (z > maxZ) maxZ = z;

                Buffer.BlockCopy(BitConverter.GetBytes(x), 0, posBytes, pOff, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(y), 0, posBytes, pOff + 4, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(z), 0, posBytes, pOff + 8, 4);
                pOff += 12;

                Buffer.BlockCopy(BitConverter.GetBytes((float)n.X), 0, normBytes, nOff, 4);
                Buffer.BlockCopy(BitConverter.GetBytes((float)n.Y), 0, normBytes, nOff + 4, 4);
                Buffer.BlockCopy(BitConverter.GetBytes((float)n.Z), 0, normBytes, nOff + 8, 4);
                nOff += 12;

                float u = (float)(uv.X * matDef.Tile.X);
                float v = (float)(1.0 - uv.Y * matDef.Tile.Y); // glTF UV origin is top-left
                Buffer.BlockCopy(BitConverter.GetBytes(u), 0, uvBytes, uOff, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(v), 0, uvBytes, uOff + 4, 4);
                uOff += 8;
            }

            foreach (var tri in tris)
            {
                WriteVertex(tri.P0, tri.Normal0, tri.Uv0);
                WriteVertex(tri.P1, tri.Normal1, tri.Uv1);
                WriteVertex(tri.P2, tri.Normal2, tri.Uv2);
            }

            int posBv = AddBufferView(posBytes, 34962);
            int normBv = AddBufferView(normBytes, 34962);
            int uvBv = AddBufferView(uvBytes, 34962);

            int posAcc = accessors.Count;
            accessors.Add(new
            {
                bufferView = posBv,
                componentType = 5126,
                count = vertCount,
                type = "VEC3",
                min = new[] { minX, minY, minZ },
                max = new[] { maxX, maxY, maxZ }
            });
            int normAcc = accessors.Count;
            accessors.Add(new { bufferView = normBv, componentType = 5126, count = vertCount, type = "VEC3" });
            int uvAcc = accessors.Count;
            accessors.Add(new { bufferView = uvBv, componentType = 5126, count = vertCount, type = "VEC2" });

            primitives.Add(new
            {
                attributes = new { POSITION = posAcc, NORMAL = normAcc, TEXCOORD_0 = uvAcc },
                material = matIdx,
                mode = 4
            });
        }

        // Pad binary buffer to 4 bytes
        while (binStream.Length % 4 != 0) bw.Write((byte)0);
        byte[] binData = binStream.ToArray();

        var gltfRoot = new Dictionary<string, object>
        {
            ["asset"] = new { version = "2.0", generator = "TDCAD" },
            ["scene"] = 0,
            ["scenes"] = new[] { new { nodes = primitives.Count > 0 ? new[] { 0 } : Array.Empty<int>() } },
            ["nodes"] = primitives.Count > 0 ? new object[] { new { name = "TdcadModel", mesh = 0 } } : Array.Empty<object>(),
            ["meshes"] = primitives.Count > 0 ? new object[] { new { name = "TdcadMesh", primitives } } : Array.Empty<object>(),
            ["materials"] = materials,
            ["accessors"] = accessors,
            ["bufferViews"] = bufferViews,
            ["buffers"] = new[] { new { byteLength = binData.Length } }
        };
        if (textures.Count > 0) gltfRoot["textures"] = textures;
        if (images.Count > 0) gltfRoot["images"] = images;

        byte[] jsonBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(gltfRoot));
        int jsonPad = (4 - (jsonBytes.Length % 4)) % 4;
        byte[] paddedJson = new byte[jsonBytes.Length + jsonPad];
        Buffer.BlockCopy(jsonBytes, 0, paddedJson, 0, jsonBytes.Length);
        for (int i = jsonBytes.Length; i < paddedJson.Length; i++) paddedJson[i] = 0x20; // space padding per GLB spec

        uint totalLength = (uint)(12 + 8 + paddedJson.Length + 8 + binData.Length);

        using var outStream = new MemoryStream((int)totalLength);
        using var obw = new BinaryWriter(outStream);
        // GLB Header
        obw.Write(0x46546C67u); // "glTF"
        obw.Write(2u);          // version 2
        obw.Write(totalLength);
        // JSON Chunk
        obw.Write((uint)paddedJson.Length);
        obw.Write(0x4E4F534Au); // "JSON"
        obw.Write(paddedJson);
        // BIN Chunk
        obw.Write((uint)binData.Length);
        obw.Write(0x004E4942u); // "BIN\0"
        obw.Write(binData);

        return outStream.ToArray();
    }
}
