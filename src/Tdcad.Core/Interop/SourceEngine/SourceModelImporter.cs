using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Tdcad.Core.Math;

namespace Tdcad.Core.Interop.SourceEngine;

public sealed class SourceImportOptions
{
    public required string ModelVirtualPath { get; init; }
    public required string OutputDirectory { get; init; }
    public string? ModelName { get; set; }
    public int SkinIndex { get; set; } = 0;
    public Dictionary<string, int> BodygroupSelections { get; } = new(StringComparer.OrdinalIgnoreCase);
    public double ScaleMetersPerUnit { get; set; } = 0.0254;
    public double YawOffsetDeg { get; set; } = 0.0;
    public bool GroundToOrigin { get; set; } = true;
    public bool ExportNormalMaps { get; set; } = true;
}

public sealed record SourceImportReport(
    string ModelName,
    string SourceMdlPath,
    string TdcadPath,
    string ObjPath,
    string MtlPath,
    string RigPath,
    int VertexCount,
    int TriangleCount,
    int BoneCount,
    int MaterialsResolved,
    List<string> MissingMaterials,
    List<string> WrittenTextures,
    BBox BoundsMeters);

public sealed class SourceRigManifest
{
    public int SchemaVersion { get; set; } = 1;
    public string ModelName { get; set; } = "";
    public string SourceMdlPath { get; set; } = "";
    public int MdlVersion { get; set; }
    public string CoordinateSystem { get; set; } = "RightHanded Y-Up +Z-Forward Meters";
    public double ScaleMetersPerSourceUnit { get; set; } = 0.0254;
    public int SelectedSkin { get; set; }
    public int SkinCount { get; set; }
    public double[] BoundsMinMeters { get; set; } = [0, 0, 0];
    public double[] BoundsMaxMeters { get; set; } = [0, 0, 0];
    public List<RigBoneEntry> Bones { get; set; } = [];
    public List<RigBodygroupEntry> Bodygroups { get; set; } = [];
    public List<SourceSequenceInfo> Sequences { get; set; } = [];
    public List<RigMaterialEntry> Materials { get; set; } = [];
    public RigVertexSkinning VertexSkinning { get; set; } = new();
}

public sealed record RigBoneEntry(
    int Index,
    string Name,
    int ParentIndex,
    int Flags,
    double[] LocalPosMeters,
    double[] LocalQuatXyzw,
    double[] WorldBindPosMeters,
    double[] WorldBindMatrixRowMajor16);

public sealed record RigBodygroupEntry(
    string Name,
    int SelectedSubmodel,
    int SubmodelCount,
    IReadOnlyList<string> SubmodelNames);

public sealed record RigMaterialEntry(
    string Name,
    string? VmtPath,
    string? DiffusePng,
    string? NormalPng,
    bool Translucent,
    bool AlphaTest);

public sealed class RigVertexSkinning
{
    public int VertexCount { get; set; }
    public int BonesPerVertex { get; set; } = 3;

    [JsonConverter(typeof(CompactIntArrayConverter))]
    public int[] BoneIndices { get; set; } = [];

    [JsonConverter(typeof(CompactFloatArrayConverter))]
    public float[] BoneWeights { get; set; } = [];
}

internal sealed class CompactIntArrayConverter : JsonConverter<int[]>
{
    public override int[] Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException();
        var list = new List<int>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            list.Add(reader.GetInt32());
        return [.. list];
    }

    public override void Write(Utf8JsonWriter writer, int[] value, JsonSerializerOptions options)
    {
        var sb = new StringBuilder(value.Length * 3 + 2);
        sb.Append('[');
        for (int i = 0; i < value.Length; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append(value[i].ToString(CultureInfo.InvariantCulture));
        }
        sb.Append(']');
        writer.WriteRawValue(sb.ToString(), skipInputValidation: true);
    }
}

internal sealed class CompactFloatArrayConverter : JsonConverter<float[]>
{
    public override float[] Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException();
        var list = new List<float>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            list.Add(reader.GetSingle());
        return [.. list];
    }

    public override void Write(Utf8JsonWriter writer, float[] value, JsonSerializerOptions options)
    {
        var sb = new StringBuilder(value.Length * 5 + 2);
        sb.Append('[');
        for (int i = 0; i < value.Length; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append(value[i].ToString("0.###", CultureInfo.InvariantCulture));
        }
        sb.Append(']');
        writer.WriteRawValue(sb.ToString(), skipInputValidation: true);
    }
}

/// <summary>
/// Exports a Source Engine model into a modular TDCAD character folder:
/// <c>&lt;Name&gt;.tdcad</c>, <c>&lt;Name&gt;.obj</c>, <c>&lt;Name&gt;.mtl</c>,
/// <c>textures/*.png</c>, and <c>&lt;Name&gt;.rig.json</c>.
/// </summary>
public static class SourceModelImporter
{
    private sealed record ResolvedMat(
        string SafeName,
        SourceMaterialInfo? Info,
        string? RelDiffusePng,
        string? RelNormalPng,
        bool Found);

    public static SourceImportReport Import(SourceFileSystem fs, SourceImportOptions options)
    {
        Directory.CreateDirectory(options.OutputDirectory);
        string texDir = Path.Combine(options.OutputDirectory, "textures");
        Directory.CreateDirectory(texDir);

        string modelName = SanitizeFileStem(
            !string.IsNullOrWhiteSpace(options.ModelName)
                ? options.ModelName!
                : Path.GetFileNameWithoutExtension(options.ModelVirtualPath));

        SourceModelData model = SourceModelReader.Read(
            fs,
            options.ModelVirtualPath,
            options.ScaleMetersPerUnit,
            options.YawOffsetDeg,
            options.GroundToOrigin,
            options.BodygroupSelections);

        // 1. Resolve unique material indices referenced by active meshes + selected skin
        var usedRawMatIndices = model.MeshParts.Select(p => p.MaterialIndex).Distinct().OrderBy(x => x).ToList();
        var usedMatNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var matsByRawIdx = new Dictionary<int, ResolvedMat>();
        var writtenTextures = new List<string>();
        var exportedVtfCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var missingMaterials = new List<string>();
        int resolvedCount = 0;

        foreach (int rawIdx in usedRawMatIndices)
        {
            string texName = model.ResolveTextureName(rawIdx, options.SkinIndex);
            string baseSafe = SanitizeIdentifier(Path.GetFileNameWithoutExtension(texName));
            string safeMat = EnsureUniqueName(baseSafe, usedMatNames);

            var (vmtPath, vmtInfo) = FindAndParseVmt(fs, model.TextureSearchDirs, texName);
            string? relDiffuse = null;
            string? relNormal = null;
            bool found = false;

            if (vmtInfo?.BaseTexture is not null)
            {
                bool allowAlpha = vmtInfo.Translucent || vmtInfo.AlphaTest;
                bool compositeIris = vmtInfo.Shader.Equals("eyes", StringComparison.OrdinalIgnoreCase) &&
                                     vmtInfo.IrisTexture is not null &&
                                     !vmtInfo.IrisTexture.Equals(vmtInfo.BaseTexture, StringComparison.OrdinalIgnoreCase);
                string cacheKey = $"{vmtInfo.BaseTexture}|alpha={allowAlpha}|iris={(compositeIris ? vmtInfo.IrisTexture : "")}";
                if (exportedVtfCache.TryGetValue(cacheKey, out string? cachedRel))
                {
                    relDiffuse = cachedRel;
                    found = true;
                }
                else
                {
                    byte[]? vtfBytes = fs.ReadAllBytes(vmtInfo.BaseTexture);
                    if (vtfBytes is not null)
                    {
                        var decoded = VtfDecoder.Decode(vtfBytes, forceOpaqueAlpha: !allowAlpha);
                        if (compositeIris)
                        {
                            byte[]? irisBytes = fs.ReadAllBytes(vmtInfo.IrisTexture!);
                            if (irisBytes is not null)
                            {
                                var irisTex = VtfDecoder.Decode(irisBytes, forceOpaqueAlpha: false);
                                CompositeCenteredIris(decoded, irisTex);
                            }
                        }
                        string pngFile = $"{safeMat}.png";
                        PngWriter.WriteRgbaPng(Path.Combine(texDir, pngFile), decoded.Width, decoded.Height, decoded.Rgba8888);
                        relDiffuse = $"textures/{pngFile}";
                        exportedVtfCache[cacheKey] = relDiffuse;
                        writtenTextures.Add(relDiffuse);
                        found = true;
                    }
                }
            }

            if (options.ExportNormalMaps && vmtInfo?.BumpMap is not null)
            {
                string cacheKey = $"{vmtInfo.BumpMap}|normal";
                if (exportedVtfCache.TryGetValue(cacheKey, out string? cachedNorm))
                {
                    relNormal = cachedNorm;
                }
                else
                {
                    byte[]? bumpBytes = fs.ReadAllBytes(vmtInfo.BumpMap);
                    if (bumpBytes is not null)
                    {
                        var decoded = VtfDecoder.Decode(bumpBytes, forceOpaqueAlpha: false);
                        string pngFile = $"{safeMat}_normal.png";
                        PngWriter.WriteRgbaPng(Path.Combine(texDir, pngFile), decoded.Width, decoded.Height, decoded.Rgba8888);
                        relNormal = $"textures/{pngFile}";
                        exportedVtfCache[cacheKey] = relNormal;
                        writtenTextures.Add(relNormal);
                    }
                }
            }

            if (found) resolvedCount++;
            else missingMaterials.Add($"{texName} ({vmtInfo?.BaseTexture ?? "missing .vmt"})");

            matsByRawIdx[rawIdx] = new ResolvedMat(safeMat, vmtInfo, relDiffuse, relNormal, found);
        }

        string objName = $"{modelName}.obj";
        string mtlName = $"{modelName}.mtl";
        string tdcadPath = Path.Combine(options.OutputDirectory, $"{modelName}.tdcad");
        string objPath = Path.Combine(options.OutputDirectory, objName);
        string mtlPath = Path.Combine(options.OutputDirectory, mtlName);
        string rigPath = Path.Combine(options.OutputDirectory, $"{modelName}.rig.json");

        // 2. Write OBJ + MTL
        WriteObjAndMtl(objPath, mtlPath, mtlName, model, matsByRawIdx);

        // 3. Write TDCAD wrapper
        WriteTdcadDocument(tdcadPath, objName, model, options, matsByRawIdx);

        // 4. Write future-ready RIG manifest
        WriteRigManifest(rigPath, modelName, model, options, matsByRawIdx);

        int triCount = model.MeshParts.Sum(p => p.TriangleIndices.Length / 3);
        return new SourceImportReport(
            modelName,
            model.VirtualPath,
            tdcadPath,
            objPath,
            mtlPath,
            rigPath,
            model.Vertices.Count,
            triCount,
            model.Bones.Count,
            resolvedCount,
            missingMaterials,
            writtenTextures,
            model.BoundsMeters);
    }

    private static (string? VmtPath, SourceMaterialInfo? Info) FindAndParseVmt(
        SourceFileSystem fs,
        List<string> cdTextures,
        string textureName)
    {
        string cleanTex = textureName.Replace('\\', '/').Trim().TrimStart('/');
        if (cleanTex.EndsWith(".vmt", StringComparison.OrdinalIgnoreCase))
            cleanTex = cleanTex[..^4];

        var candidates = new List<string>();
        foreach (string cd in cdTextures)
        {
            string dir = cd.Replace('\\', '/').Trim('/');
            string prefix = string.IsNullOrEmpty(dir) ? "materials" : $"materials/{dir}";
            candidates.Add($"{prefix}/{cleanTex}.vmt");
        }
        candidates.Add($"materials/{cleanTex}.vmt");

        foreach (string c in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            string? text = fs.ReadAllText(c);
            if (text is not null)
                return (c, VmtParser.Parse(text, c, fs));
        }

        // Handle short names inside subpaths by stripping leading folder if embedded in cdtextures
        string bare = Path.GetFileName(cleanTex);
        if (!bare.Equals(cleanTex, StringComparison.OrdinalIgnoreCase))
        {
            foreach (string cd in cdTextures)
            {
                string dir = cd.Replace('\\', '/').Trim('/');
                string candidate = string.IsNullOrEmpty(dir) ? $"materials/{bare}.vmt" : $"materials/{dir}/{bare}.vmt";
                string? text = fs.ReadAllText(candidate);
                if (text is not null)
                    return (candidate, VmtParser.Parse(text, candidate, fs));
            }
        }

        return (null, null);
    }

    private static void WriteObjAndMtl(
        string objPath,
        string mtlPath,
        string mtlFileName,
        SourceModelData model,
        Dictionary<int, ResolvedMat> matsByRawIdx)
    {
        static string F(double v) => v.ToString("0.######", CultureInfo.InvariantCulture);
        static string F4(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);

        var mtl = new StringBuilder();
        mtl.AppendLine("# Source Engine Material Library exported by TDCAD");
        foreach (var rm in matsByRawIdx.Values)
        {
            Color4 col = rm.Info?.ColorTint ?? new Color4(0.82f, 0.82f, 0.84f, 1f);
            float alpha = rm.Info?.Alpha ?? 1f;
            float spec = rm.Info?.Phong == true ? 0.35f : 0.12f;

            mtl.AppendLine($"newmtl {rm.SafeName}");
            mtl.AppendLine($"Kd {F4(col.R)} {F4(col.G)} {F4(col.B)}");
            mtl.AppendLine($"Ks {F4(spec)} {F4(spec)} {F4(spec)}");
            mtl.AppendLine($"d {F4(alpha)}");
            if (!string.IsNullOrWhiteSpace(rm.RelDiffusePng))
                mtl.AppendLine($"map_Kd {rm.RelDiffusePng}");
            if (!string.IsNullOrWhiteSpace(rm.RelNormalPng))
                mtl.AppendLine($"map_Bump {rm.RelNormalPng}");
            mtl.AppendLine();
        }
        File.WriteAllText(mtlPath, mtl.ToString(), Encoding.UTF8);

        var obj = new StringBuilder(model.Vertices.Count * 96);
        obj.AppendLine($"# Imported from Source Engine: {model.VirtualPath}");
        obj.AppendLine($"# Coordinates: TDCAD meters (Y-up, +Z forward, grounded at Y=0)");
        obj.AppendLine($"mtllib {mtlFileName}");
        obj.AppendLine();

        foreach (var v in model.Vertices)
            obj.AppendLine($"v {F(v.PositionMeters.X)} {F(v.PositionMeters.Y)} {F(v.PositionMeters.Z)}");
        foreach (var v in model.Vertices)
            obj.AppendLine($"vt {F(v.UvGl.X)} {F(v.UvGl.Y)}");
        foreach (var v in model.Vertices)
            obj.AppendLine($"vn {F(v.Normal.X)} {F(v.Normal.Y)} {F(v.Normal.Z)}");

        string? lastGroup = null;
        string? lastMat = null;
        foreach (var part in model.MeshParts)
        {
            string grp = SanitizeIdentifier($"{part.BodygroupName}_{part.SubmodelIndex}");
            if (grp != lastGroup)
            {
                obj.AppendLine($"g {grp}");
                lastGroup = grp;
            }
            string matName = matsByRawIdx[part.MaterialIndex].SafeName;
            if (matName != lastMat)
            {
                obj.AppendLine($"usemtl {matName}");
                lastMat = matName;
            }

            int[] tris = part.TriangleIndices;
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                int a = tris[i] + 1;
                int b = tris[i + 1] + 1;
                int c = tris[i + 2] + 1;
                obj.AppendLine($"f {a}/{a}/{a} {b}/{b}/{b} {c}/{c}/{c}");
            }
        }
        File.WriteAllText(objPath, obj.ToString(), Encoding.UTF8);
    }

    private static void WriteTdcadDocument(
        string tdcadPath,
        string objFileName,
        SourceModelData model,
        SourceImportOptions options,
        Dictionary<int, ResolvedMat> matsByRawIdx)
    {
        static string F2(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        var sb = new StringBuilder();
        sb.AppendLine($"// Source Engine Import: {model.VirtualPath} (MDL v{model.MdlVersion}, skin {options.SkinIndex})");
        sb.AppendLine($"// Bounds: {model.BoundsMeters.Size.X:0.000}m W x {model.BoundsMeters.Size.Y:0.000}m H x {model.BoundsMeters.Size.Z:0.000}m L | Bones: {model.Bones.Count} | Verts: {model.Vertices.Count}");
        sb.AppendLine($"// Retexture: edit PNG files in textures/ or duplicate this .tdcad and change TEXTURE paths below.");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        foreach (var rm in matsByRawIdx.Values)
        {
            Color4 col = rm.Info?.ColorTint ?? new Color4(0.82f, 0.82f, 0.84f, 1f);
            float rough = rm.Info?.EstimatedRoughness ?? 0.68f;
            float metal = rm.Info?.EstimatedMetallic ?? 0.04f;
            float alpha = rm.Info?.Alpha ?? 1f;
            float emissive = rm.Info?.SelfIllum == true ? 1.5f : 0f;

            sb.Append($"MAT {rm.SafeName} COLOR {col.ToHexRgb()}");
            if (alpha < 0.999f) sb.Append($" ALPHA {F2(alpha)}");
            sb.Append($" ROUGH {F2(rough)} METAL {F2(metal)}");
            if (emissive > 0.01f) sb.Append($" EMISSIVE {F2(emissive)}");
            if (!string.IsNullOrWhiteSpace(rm.RelDiffusePng))
                sb.Append($" TEXTURE \"{rm.RelDiffusePng}\"");
            sb.AppendLine();
        }

        sb.AppendLine();
        sb.AppendLine("LAYER character_mesh");
        sb.AppendLine($"MESH \"{objFileName}\" POS 0 0 0 LAYER character_mesh");
        File.WriteAllText(tdcadPath, sb.ToString(), Encoding.UTF8);
    }

    private static void WriteRigManifest(
        string rigPath,
        string modelName,
        SourceModelData model,
        SourceImportOptions options,
        Dictionary<int, ResolvedMat> matsByRawIdx)
    {
        int n = model.Vertices.Count;
        int[] bIdx = new int[n * 3];
        float[] bWgt = new float[n * 3];
        for (int i = 0; i < n; i++)
        {
            var v = model.Vertices[i];
            int k = i * 3;
            bIdx[k] = v.Bone0;
            bIdx[k + 1] = v.Bone1;
            bIdx[k + 2] = v.Bone2;
            bWgt[k] = v.Weight0;
            bWgt[k + 1] = v.Weight1;
            bWgt[k + 2] = v.Weight2;
        }

        var manifest = new SourceRigManifest
        {
            ModelName = modelName,
            SourceMdlPath = model.VirtualPath,
            MdlVersion = model.MdlVersion,
            ScaleMetersPerSourceUnit = options.ScaleMetersPerUnit,
            SelectedSkin = options.SkinIndex,
            SkinCount = model.SkinFamilyCount,
            BoundsMinMeters = [model.BoundsMeters.Min.X, model.BoundsMeters.Min.Y, model.BoundsMeters.Min.Z],
            BoundsMaxMeters = [model.BoundsMeters.Max.X, model.BoundsMeters.Max.Y, model.BoundsMeters.Max.Z],
            Bones = model.Bones.Select(b => new RigBoneEntry(
                b.Index,
                b.Name,
                b.ParentIndex,
                b.Flags,
                [b.LocalPosMeters.X, b.LocalPosMeters.Y, b.LocalPosMeters.Z],
                b.LocalQuatXyzw,
                [b.WorldPosMeters.X, b.WorldPosMeters.Y, b.WorldPosMeters.Z],
                b.WorldMatrixRowMajor16)).ToList(),
            Bodygroups = model.Bodygroups.Select(bg => new RigBodygroupEntry(
                bg.Name,
                options.BodygroupSelections.TryGetValue(bg.Name, out int sel) ? sel : 0,
                bg.SubmodelCount,
                bg.SubmodelNames)).ToList(),
            Sequences = model.Sequences,
            Materials = matsByRawIdx.Values.Select(rm => new RigMaterialEntry(
                rm.SafeName,
                rm.Info?.VirtualPath,
                rm.RelDiffusePng,
                rm.RelNormalPng,
                rm.Info?.Translucent ?? false,
                rm.Info?.AlphaTest ?? false)).ToList(),
            VertexSkinning = new RigVertexSkinning
            {
                VertexCount = n,
                BonesPerVertex = 3,
                BoneIndices = bIdx,
                BoneWeights = bWgt
            }
        };

        var jsonOpts = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };
        File.WriteAllText(rigPath, JsonSerializer.Serialize(manifest, jsonOpts), Encoding.UTF8);
    }

    private static string SanitizeFileStem(string raw)
    {
        var sb = new StringBuilder();
        foreach (char c in raw.Trim())
        {
            if (char.IsLetterOrDigit(c) || c == '_' || c == '-')
                sb.Append(c);
            else if (c == ' ')
                sb.Append('_');
        }
        return sb.Length > 0 ? sb.ToString() : "character";
    }

    private static string SanitizeIdentifier(string raw)
    {
        var sb = new StringBuilder();
        foreach (char c in raw.Trim())
            sb.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');
        string res = sb.ToString().Trim('_');
        while (res.Contains("__", StringComparison.Ordinal))
            res = res.Replace("__", "_", StringComparison.Ordinal);
        if (res.Length == 0 || char.IsDigit(res[0]))
            res = "m_" + res;
        return res.ToLowerInvariant();
    }

    private static string EnsureUniqueName(string baseName, HashSet<string> used)
    {
        string cand = baseName;
        int n = 2;
        while (!used.Add(cand))
            cand = $"{baseName}_{n++}";
        return cand;
    }

    private static void CompositeCenteredIris(DecodedTexture sclera, DecodedTexture iris)
    {
        bool hasAlphaChannel = false;
        for (int i = 3; i < iris.Rgba8888.Length; i += 4)
        {
            if (iris.Rgba8888[i] < 250) { hasAlphaChannel = true; break; }
        }

        int drawW = System.Math.Max(4, (int)System.Math.Round(sclera.Width * 0.44));
        int drawH = System.Math.Max(4, (int)System.Math.Round(sclera.Height * 0.44));
        int x0 = (sclera.Width - drawW) / 2;
        int y0 = (sclera.Height - drawH) / 2;

        for (int dy = 0; dy < drawH; dy++)
        {
            int sy = y0 + dy;
            if ((uint)sy >= (uint)sclera.Height) continue;
            float v = (dy + 0.5f) / drawH;
            int iy = System.Math.Clamp((int)(v * iris.Height), 0, iris.Height - 1);

            for (int dx = 0; dx < drawW; dx++)
            {
                int sx = x0 + dx;
                if ((uint)sx >= (uint)sclera.Width) continue;
                float u = (dx + 0.5f) / drawW;
                int ix = System.Math.Clamp((int)(u * iris.Width), 0, iris.Width - 1);

                int sOff = (sy * sclera.Width + sx) * 4;
                int iOff = (iy * iris.Width + ix) * 4;

                float alpha = hasAlphaChannel ? iris.Rgba8888[iOff + 3] / 255f : 1f;
                float dist = MathF.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f));
                if (!hasAlphaChannel && dist > 0.42f)
                    alpha *= System.Math.Clamp((0.50f - dist) / 0.08f, 0f, 1f);
                if (alpha <= 0.001f) continue;

                float inv = 1f - alpha;
                sclera.Rgba8888[sOff]     = (byte)System.Math.Clamp(sclera.Rgba8888[sOff] * inv + iris.Rgba8888[iOff] * alpha, 0, 255);
                sclera.Rgba8888[sOff + 1] = (byte)System.Math.Clamp(sclera.Rgba8888[sOff + 1] * inv + iris.Rgba8888[iOff + 1] * alpha, 0, 255);
                sclera.Rgba8888[sOff + 2] = (byte)System.Math.Clamp(sclera.Rgba8888[sOff + 2] * inv + iris.Rgba8888[iOff + 2] * alpha, 0, 255);
            }
        }
    }
}
