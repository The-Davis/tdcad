using System.Buffers.Binary;
using System.Text;
using Tdcad.Core.Math;

namespace Tdcad.Core.Interop.SourceEngine;

public sealed record SourceVertex(
    Vec3 PositionMeters,
    Vec3 Normal,
    Vec2 UvGl,
    byte Bone0,
    byte Bone1,
    byte Bone2,
    float Weight0,
    float Weight1,
    float Weight2);

public sealed record SourceBone(
    int Index,
    string Name,
    int ParentIndex,
    int Flags,
    Vec3 LocalPosMeters,
    double[] LocalQuatXyzw,
    Vec3 WorldPosMeters,
    double[] WorldMatrixRowMajor16);

public sealed record SourceMeshPart(
    string BodygroupName,
    int SubmodelIndex,
    string SubmodelName,
    int MaterialIndex,
    string TextureName,
    int[] TriangleIndices); // triplets into SourceModelData.Vertices

public sealed record SourceBodygroupInfo(
    string Name,
    int SubmodelCount,
    IReadOnlyList<string> SubmodelNames);

public sealed record SourceSequenceInfo(int Index, string Name, float Fps);

public sealed class SourceModelData
{
    public string VirtualPath { get; init; } = "";
    public string InternalName { get; init; } = "";
    public int MdlVersion { get; init; }
    public double ScaleMetersPerUnit { get; init; }
    public BBox BoundsMeters { get; set; } = BBox.Empty;
    public List<SourceVertex> Vertices { get; } = [];
    public List<SourceMeshPart> MeshParts { get; } = [];
    public List<SourceBone> Bones { get; } = [];
    public List<SourceBodygroupInfo> Bodygroups { get; } = [];
    public List<SourceSequenceInfo> Sequences { get; } = [];
    public List<string> TextureNames { get; } = [];
    public List<string> TextureSearchDirs { get; } = [];
    public int SkinReferenceCount { get; init; }
    public int SkinFamilyCount { get; init; }
    public List<int[]> SkinFamilies { get; } = [];

    public string ResolveTextureName(int rawMaterialIndex, int skinIndex)
    {
        int matIdx = rawMaterialIndex;
        if (SkinFamilies.Count > 0 && skinIndex >= 0)
        {
            int sf = System.Math.Clamp(skinIndex, 0, SkinFamilies.Count - 1);
            int[] fam = SkinFamilies[sf];
            if (rawMaterialIndex >= 0 && rawMaterialIndex < fam.Length)
                matIdx = fam[rawMaterialIndex];
        }
        return matIdx >= 0 && matIdx < TextureNames.Count ? TextureNames[matIdx] : $"mat_{rawMaterialIndex}";
    }
}

/// <summary>
/// Pure-C# reader for Source Engine binary model triplets (<c>.mdl</c> v44–v49, <c>.vvd</c> v4, <c>.dx90.vtx</c> v7).
/// Converts Source coordinates (+X left, -Y forward, +Z up, inches) into right-handed TDCAD space (+Y up, +Z forward, meters),
/// preserves smooth vertex normals, V-flips UVs for OpenGL, and captures skeleton bones and skin weights.
/// </summary>
public static class SourceModelReader
{
    private readonly record struct RawVvdVertex(
        float W0, float W1, float W2,
        byte B0, byte B1, byte B2, byte NumBones,
        float Px, float Py, float Pz,
        float Nx, float Ny, float Nz,
        float U, float V);

    public static SourceModelData Read(
        SourceFileSystem fs,
        string mdlVirtualPath,
        double scaleMetersPerUnit = 0.0254,
        double yawOffsetDeg = 0.0,
        bool groundToOrigin = true,
        IReadOnlyDictionary<string, int>? bodygroupSelections = null)
    {
        string mdlPath = SourcePathUtil.Normalize(mdlVirtualPath);
        string stem = mdlPath.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase) ? mdlPath[..^4] : mdlPath;
        string vvdPath = stem + ".vvd";
        string vtxPath = stem + ".dx90.vtx";

        byte[] mdl = fs.ReadAllBytes(mdlPath) ?? throw new FileNotFoundException($"Source MDL not found: {mdlPath}");
        byte[] vvd = fs.ReadAllBytes(vvdPath) ?? throw new FileNotFoundException($"Source VVD not found: {vvdPath}");
        byte[] vtx = fs.ReadAllBytes(vtxPath) ?? throw new FileNotFoundException($"Source DX90.VTX not found: {vtxPath}");

        return ParseTriplet(mdl, vvd, vtx, mdlPath, scaleMetersPerUnit, yawOffsetDeg, groundToOrigin, bodygroupSelections);
    }

    public static SourceModelData ParseTriplet(
        ReadOnlySpan<byte> mdl,
        ReadOnlySpan<byte> vvd,
        ReadOnlySpan<byte> vtx,
        string mdlPath,
        double scaleMetersPerUnit = 0.0254,
        double yawOffsetDeg = 0.0,
        bool groundToOrigin = true,
        IReadOnlyDictionary<string, int>? bodygroupSelections = null)
    {
        if (mdl.Length < 256 || mdl[0] != 'I' || mdl[1] != 'D' || mdl[2] != 'S' || mdl[3] != 'T')
            throw new InvalidDataException($"Invalid StudioMDL header in {mdlPath}.");

        int mdlVer = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(4, 4));
        string internalName = ReadFixedString(mdl.Slice(12, 64));

        int boneCount = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(156, 4));
        int boneOffset = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(160, 4));
        int localSeqCount = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(188, 4));
        int localSeqOffset = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(192, 4));
        int texCount = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(204, 4));
        int texOffset = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(208, 4));
        int cdTexCount = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(212, 4));
        int cdTexOffset = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(216, 4));
        int skinRefCount = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(220, 4));
        int skinFamCount = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(224, 4));
        int skinOffset = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(228, 4));
        int bpCount = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(232, 4));
        int bpOffset = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(236, 4));

        var data = new SourceModelData
        {
            VirtualPath = mdlPath,
            InternalName = internalName,
            MdlVersion = mdlVer,
            ScaleMetersPerUnit = scaleMetersPerUnit,
            SkinReferenceCount = skinRefCount,
            SkinFamilyCount = skinFamCount
        };

        // 1. Textures & search dirs
        for (int i = 0; i < texCount; i++)
        {
            int tOff = texOffset + i * 64;
            int nameOff = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(tOff, 4));
            data.TextureNames.Add(ReadNullTerminated(mdl, tOff + nameOff));
        }

        for (int i = 0; i < cdTexCount; i++)
        {
            int strOff = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(cdTexOffset + i * 4, 4));
            data.TextureSearchDirs.Add(ReadNullTerminated(mdl, strOff).Replace('\\', '/').Trim('/'));
        }

        for (int f = 0; f < skinFamCount; f++)
        {
            int[] row = new int[skinRefCount];
            for (int r = 0; r < skinRefCount; r++)
                row[r] = BinaryPrimitives.ReadInt16LittleEndian(mdl.Slice(skinOffset + (f * skinRefCount + r) * 2, 2));
            data.SkinFamilies.Add(row);
        }

        // 2. Sequences
        for (int i = 0; i < localSeqCount; i++)
        {
            int sOff = localSeqOffset + i * 212;
            if (sOff + 16 > mdl.Length) break;
            int lblOff = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(sOff + 4, 4));
            string seqName = lblOff > 0 && sOff + lblOff < mdl.Length ? ReadNullTerminated(mdl, sOff + lblOff) : $"seq_{i}";
            data.Sequences.Add(new SourceSequenceInfo(i, seqName, 30f));
        }

        // 3. Parse VVD LOD 0 vertices (handling fixup table)
        RawVvdVertex[] vvdVerts = ParseVvdLod0(vvd);

        // 4. Parse VTX LOD 0 geometry & map to VVD vertices
        int vtxVer = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(0, 4));
        if (vtxVer != 7)
            throw new NotSupportedException($"Unsupported DX90.VTX version {vtxVer} in {mdlPath}.");

        int vtxBpCount = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(28, 4));
        int vtxBpOffset = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(32, 4));

        // 5. Coordinate mapping helper: Rx(-90) * optional yaw around Y
        double yawRad = yawOffsetDeg * System.Math.PI / 180.0;
        double cosY = System.Math.Cos(yawRad);
        double sinY = System.Math.Sin(yawRad);

        Vec3 MapVector(double sx, double sy, double sz)
        {
            // Rx(-90): (x, z, -y)
            double tx = sx;
            double ty = sz;
            double tz = -sy;
            return new Vec3(
                tx * cosY + tz * sinY,
                ty,
                -tx * sinY + tz * cosY);
        }

        // Deduplicate shared VVD vertex indices into compact OBJ vertex array
        var vvdToOutIndex = new Dictionary<int, int>(vvdVerts.Length);
        int GetOrAddVertex(int vvdIdx)
        {
            if (vvdToOutIndex.TryGetValue(vvdIdx, out int existing))
                return existing;

            var rv = vvdVerts[vvdIdx];
            Vec3 p = MapVector(rv.Px, rv.Py, rv.Pz) * scaleMetersPerUnit;
            Vec3 n = MapVector(rv.Nx, rv.Ny, rv.Nz);
            n = n.LengthSquared > 1e-12 ? n.Normalized() : Vec3.UnitY;
            Vec2 uv = new(rv.U, 1.0 - rv.V);

            int outIdx = data.Vertices.Count;
            data.Vertices.Add(new SourceVertex(p, n, uv, rv.B0, rv.B1, rv.B2, rv.W0, rv.W1, rv.W2));
            vvdToOutIndex[vvdIdx] = outIdx;
            return outIdx;
        }

        int bodypartIterCount = System.Math.Min(bpCount, vtxBpCount);
        for (int bpi = 0; bpi < bodypartIterCount; bpi++)
        {
            int mdlBpOff = bpOffset + bpi * 16;
            int bpNameOff = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(mdlBpOff, 4));
            int numSubmodels = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(mdlBpOff + 4, 4));
            int mdlModelRelOff = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(mdlBpOff + 12, 4));
            string bpName = ReadNullTerminated(mdl, mdlBpOff + bpNameOff);

            int vtxBpOff = vtxBpOffset + bpi * 8;
            int vtxNumModels = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(vtxBpOff, 4));
            int vtxModelRelOff = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(vtxBpOff + 4, 4));

            var subNames = new List<string>(numSubmodels);
            for (int smi = 0; smi < numSubmodels; smi++)
            {
                int mOff = mdlBpOff + mdlModelRelOff + smi * 148;
                subNames.Add(ReadFixedString(mdl.Slice(mOff, 64)));
            }
            data.Bodygroups.Add(new SourceBodygroupInfo(bpName, numSubmodels, subNames));

            int selectedSm = 0;
            if (bodygroupSelections is not null && bodygroupSelections.TryGetValue(bpName, out int reqSm))
                selectedSm = System.Math.Clamp(reqSm, 0, System.Math.Max(0, numSubmodels - 1));
            if (selectedSm >= numSubmodels || selectedSm >= vtxNumModels)
                continue;

            int mdlModOff = mdlBpOff + mdlModelRelOff + selectedSm * 148;
            string smName = ReadFixedString(mdl.Slice(mdlModOff, 64));
            int numMeshes = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(mdlModOff + 72, 4));
            int meshRelOff = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(mdlModOff + 76, 4));
            int modelVertexByteOffset = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(mdlModOff + 84, 4));
            int modelVertBase = modelVertexByteOffset / 48;

            int vtxModOff = vtxBpOff + vtxModelRelOff + selectedSm * 8;
            int vtxNumLods = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(vtxModOff, 4));
            int vtxLodRelOff = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(vtxModOff + 4, 4));
            if (vtxNumLods <= 0) continue;

            // LOD 0
            int vtxLodOff = vtxModOff + vtxLodRelOff;
            int vtxNumMeshes = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(vtxLodOff, 4));
            int vtxMeshRelOff = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(vtxLodOff + 4, 4));

            int meshIterCount = System.Math.Min(numMeshes, vtxNumMeshes);
            for (int mi = 0; mi < meshIterCount; mi++)
            {
                int mdlMeshOff = mdlModOff + meshRelOff + mi * 116;
                int materialIndex = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(mdlMeshOff, 4));
                int meshVertOffset = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(mdlMeshOff + 12, 4));
                int meshVertBase = modelVertBase + meshVertOffset;

                int vtxMeshOff = vtxLodOff + vtxMeshRelOff + mi * 9;
                int numStripGroups = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(vtxMeshOff, 4));
                int sgRelOff = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(vtxMeshOff + 4, 4));
                if (numStripGroups <= 0) continue;

                int sgBase = vtxMeshOff + sgRelOff;
                int sgStride = DetectStripGroupStride(vtx, sgBase, mdlVer);
                int stripStride = DetectStripStride(vtx, sgBase, mdlVer);

                var triList = new List<int>(2048);
                for (int sgi = 0; sgi < numStripGroups; sgi++)
                {
                    int sgOff = sgBase + sgi * sgStride;
                    int sgNumVerts = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(sgOff, 4));
                    int sgVertOff = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(sgOff + 4, 4));
                    int sgNumIndices = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(sgOff + 8, 4));
                    int sgIdxOff = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(sgOff + 12, 4));
                    int sgNumStrips = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(sgOff + 16, 4));
                    int sgStripOff = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(sgOff + 20, 4));

                    int vTableStart = sgOff + sgVertOff;
                    int iTableStart = sgOff + sgIdxOff;
                    int sTableStart = sgOff + sgStripOff;

                    for (int si = 0; si < sgNumStrips; si++)
                    {
                        int stOff = sTableStart + si * stripStride;
                        int stNumIndices = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(stOff, 4));
                        int stIdxOffset = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(stOff + 4, 4));
                        byte stFlags = vtx[stOff + 18];

                        int MapStripIndex(ReadOnlySpan<byte> vtxSpan, int localIdx)
                        {
                            int sgVertIdx = BinaryPrimitives.ReadUInt16LittleEndian(vtxSpan.Slice(iTableStart + (stIdxOffset + localIdx) * 2, 2));
                            if (sgVertIdx >= sgNumVerts) return -1;
                            int origMeshVertId = BinaryPrimitives.ReadUInt16LittleEndian(vtxSpan.Slice(vTableStart + sgVertIdx * 9 + 4, 2));
                            int vvdIdx = meshVertBase + origMeshVertId;
                            if ((uint)vvdIdx >= (uint)vvdVerts.Length) return -1;
                            return GetOrAddVertex(vvdIdx);
                        }

                        if ((stFlags & 0x02) != 0) // STRIP_IS_TRISTRIP
                        {
                            for (int k = 0; k + 2 < stNumIndices; k++)
                            {
                                int i0 = MapStripIndex(vtx, k);
                                int i1 = MapStripIndex(vtx, (k & 1) == 0 ? k + 1 : k + 2);
                                int i2 = MapStripIndex(vtx, (k & 1) == 0 ? k + 2 : k + 1);
                                if (i0 >= 0 && i1 >= 0 && i2 >= 0 && i0 != i1 && i1 != i2 && i0 != i2)
                                {
                                    triList.Add(i0);
                                    triList.Add(i1);
                                    triList.Add(i2);
                                }
                            }
                        }
                        else // STRIP_IS_TRILIST (0x01 or default)
                        {
                            for (int k = 0; k + 2 < stNumIndices; k += 3)
                            {
                                int i0 = MapStripIndex(vtx, k);
                                int i1 = MapStripIndex(vtx, k + 1);
                                int i2 = MapStripIndex(vtx, k + 2);
                                if (i0 >= 0 && i1 >= 0 && i2 >= 0 && i0 != i1 && i1 != i2 && i0 != i2)
                                {
                                    triList.Add(i0);
                                    triList.Add(i1);
                                    triList.Add(i2);
                                }
                            }
                        }
                    }
                }

                if (triList.Count > 0)
                {
                    string texName = materialIndex >= 0 && materialIndex < data.TextureNames.Count
                        ? data.TextureNames[materialIndex]
                        : $"mat_{materialIndex}";
                    data.MeshParts.Add(new SourceMeshPart(bpName, selectedSm, smName, materialIndex, texName, triList.ToArray()));
                }
            }
        }

        // Verify winding against vertex normals (flip if inverted relative to average smooth normal)
        double windingDotSum = 0.0;
        int checkedTris = 0;
        foreach (var part in data.MeshParts)
        {
            for (int i = 0; i + 2 < part.TriangleIndices.Length && checkedTris < 4096; i += 3)
            {
                var v0 = data.Vertices[part.TriangleIndices[i]];
                var v1 = data.Vertices[part.TriangleIndices[i + 1]];
                var v2 = data.Vertices[part.TriangleIndices[i + 2]];
                Vec3 face = Vec3.Cross(v1.PositionMeters - v0.PositionMeters, v2.PositionMeters - v0.PositionMeters);
                Vec3 avgN = v0.Normal + v1.Normal + v2.Normal;
                windingDotSum += Vec3.Dot(face, avgN);
                checkedTris++;
            }
        }
        if (windingDotSum < 0.0)
        {
            foreach (var part in data.MeshParts)
            {
                for (int i = 0; i + 2 < part.TriangleIndices.Length; i += 3)
                    (part.TriangleIndices[i + 1], part.TriangleIndices[i + 2]) = (part.TriangleIndices[i + 2], part.TriangleIndices[i + 1]);
            }
        }

        // Compute bounds & optionally center XZ on origin and ground feet at Y = 0
        var bounds = BBox.Empty;
        foreach (var v in data.Vertices)
            bounds.Expand(v.PositionMeters);

        Vec3 offsetMeters = Vec3.Zero;
        if (groundToOrigin && bounds.IsValid)
        {
            offsetMeters = new Vec3(-bounds.Center.X, -bounds.Min.Y, -bounds.Center.Z);
            for (int i = 0; i < data.Vertices.Count; i++)
                data.Vertices[i] = data.Vertices[i] with { PositionMeters = data.Vertices[i].PositionMeters + offsetMeters };

            bounds = BBox.Empty;
            foreach (var v in data.Vertices)
                bounds.Expand(v.PositionMeters);
        }
        data.BoundsMeters = bounds;

        // 6. Parse bones with matching coordinate mapping + offset
        for (int i = 0; i < boneCount; i++)
        {
            int bOff = boneOffset + i * 216;
            int bNameOff = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(bOff, 4));
            int parent = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(bOff + 4, 4));
            string bName = ReadNullTerminated(mdl, bOff + bNameOff);

            float lx = BinaryPrimitives.ReadSingleLittleEndian(mdl.Slice(bOff + 32, 4));
            float ly = BinaryPrimitives.ReadSingleLittleEndian(mdl.Slice(bOff + 36, 4));
            float lz = BinaryPrimitives.ReadSingleLittleEndian(mdl.Slice(bOff + 40, 4));
            Vec3 localPosMeters = MapVector(lx, ly, lz) * scaleMetersPerUnit;

            double qx = BinaryPrimitives.ReadSingleLittleEndian(mdl.Slice(bOff + 44, 4));
            double qy = BinaryPrimitives.ReadSingleLittleEndian(mdl.Slice(bOff + 48, 4));
            double qz = BinaryPrimitives.ReadSingleLittleEndian(mdl.Slice(bOff + 52, 4));
            double qw = BinaryPrimitives.ReadSingleLittleEndian(mdl.Slice(bOff + 56, 4));

            // poseToBone is inverse bind matrix (row-major 3x4): invert orthonormal rotation + translation
            float[] p2b = new float[12];
            for (int k = 0; k < 12; k++)
                p2b[k] = BinaryPrimitives.ReadSingleLittleEndian(mdl.Slice(bOff + 96 + k * 4, 4));

            float tx = p2b[3], ty = p2b[7], tz = p2b[11];
            double wxSrc = -(p2b[0] * tx + p2b[4] * ty + p2b[8] * tz);
            double wySrc = -(p2b[1] * tx + p2b[5] * ty + p2b[9] * tz);
            double wzSrc = -(p2b[2] * tx + p2b[6] * ty + p2b[10] * tz);
            Vec3 worldPos = MapVector(wxSrc, wySrc, wzSrc) * scaleMetersPerUnit + offsetMeters;

            Vec3 col0 = MapVector(p2b[0], p2b[1], p2b[2]).Normalized();
            Vec3 col1 = MapVector(p2b[4], p2b[5], p2b[6]).Normalized();
            Vec3 col2 = MapVector(p2b[8], p2b[9], p2b[10]).Normalized();
            double[] worldMat =
            [
                col0.X, col1.X, col2.X, worldPos.X,
                col0.Y, col1.Y, col2.Y, worldPos.Y,
                col0.Z, col1.Z, col2.Z, worldPos.Z,
                0, 0, 0, 1
            ];

            int flags = BinaryPrimitives.ReadInt32LittleEndian(mdl.Slice(bOff + 160, 4));
            data.Bones.Add(new SourceBone(i, bName, parent, flags, localPosMeters, [qx, qy, qz, qw], worldPos, worldMat));
        }

        return data;
    }

    private static int DetectStripGroupStride(ReadOnlySpan<byte> vtx, int sgBase, int mdlVer)
    {
        int vertOff = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(sgBase + 4, 4));
        int stripOff = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(sgBase + 20, 4));
        if (stripOff > 0)
        {
            if (stripOff % 33 == 0 && stripOff % 25 != 0) return 33;
            if (stripOff % 25 == 0 && stripOff % 33 != 0) return 25;
        }
        return mdlVer >= 49 ? 33 : 25;
    }

    private static int DetectStripStride(ReadOnlySpan<byte> vtx, int sgBase, int mdlVer)
    {
        int numStrips = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(sgBase + 16, 4));
        int stripOff = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(sgBase + 20, 4));
        int vertOff = BinaryPrimitives.ReadInt32LittleEndian(vtx.Slice(sgBase + 4, 4));
        int delta = vertOff - stripOff;
        if (numStrips > 0 && delta > 0)
        {
            if (delta == numStrips * 35) return 35;
            if (delta == numStrips * 27) return 27;
        }
        return mdlVer >= 49 ? 35 : 27;
    }

    private static RawVvdVertex[] ParseVvdLod0(ReadOnlySpan<byte> vvd)
    {
        if (vvd.Length < 64 || vvd[0] != 'I' || vvd[1] != 'D' || vvd[2] != 'S' || vvd[3] != 'V')
            throw new InvalidDataException("Invalid VVD signature.");

        int ver = BinaryPrimitives.ReadInt32LittleEndian(vvd.Slice(4, 4));
        if (ver != 4)
            throw new NotSupportedException($"Unsupported VVD version {ver}.");

        int lod0VertCount = BinaryPrimitives.ReadInt32LittleEndian(vvd.Slice(16, 4));
        int numFixups = BinaryPrimitives.ReadInt32LittleEndian(vvd.Slice(48, 4));
        int fixupTableOffset = BinaryPrimitives.ReadInt32LittleEndian(vvd.Slice(52, 4));
        int vertexDataOffset = BinaryPrimitives.ReadInt32LittleEndian(vvd.Slice(56, 4));

        static RawVvdVertex ReadVert(ReadOnlySpan<byte> vvdSpan, int vtxDataOff, int idx)
        {
            int o = vtxDataOff + idx * 48;
            return new RawVvdVertex(
                BinaryPrimitives.ReadSingleLittleEndian(vvdSpan.Slice(o, 4)),
                BinaryPrimitives.ReadSingleLittleEndian(vvdSpan.Slice(o + 4, 4)),
                BinaryPrimitives.ReadSingleLittleEndian(vvdSpan.Slice(o + 8, 4)),
                vvdSpan[o + 12], vvdSpan[o + 13], vvdSpan[o + 14], vvdSpan[o + 15],
                BinaryPrimitives.ReadSingleLittleEndian(vvdSpan.Slice(o + 16, 4)),
                BinaryPrimitives.ReadSingleLittleEndian(vvdSpan.Slice(o + 20, 4)),
                BinaryPrimitives.ReadSingleLittleEndian(vvdSpan.Slice(o + 24, 4)),
                BinaryPrimitives.ReadSingleLittleEndian(vvdSpan.Slice(o + 28, 4)),
                BinaryPrimitives.ReadSingleLittleEndian(vvdSpan.Slice(o + 32, 4)),
                BinaryPrimitives.ReadSingleLittleEndian(vvdSpan.Slice(o + 36, 4)),
                BinaryPrimitives.ReadSingleLittleEndian(vvdSpan.Slice(o + 40, 4)),
                BinaryPrimitives.ReadSingleLittleEndian(vvdSpan.Slice(o + 44, 4)));
        }

        if (numFixups <= 0)
        {
            var raw = new RawVvdVertex[lod0VertCount];
            for (int i = 0; i < lod0VertCount; i++)
                raw[i] = ReadVert(vvd, vertexDataOffset, i);
            return raw;
        }

        var list = new List<RawVvdVertex>(lod0VertCount);
        for (int f = 0; f < numFixups; f++)
        {
            int fOff = fixupTableOffset + f * 12;
            int lod = BinaryPrimitives.ReadInt32LittleEndian(vvd.Slice(fOff, 4));
            int sourceVertId = BinaryPrimitives.ReadInt32LittleEndian(vvd.Slice(fOff + 4, 4));
            int count = BinaryPrimitives.ReadInt32LittleEndian(vvd.Slice(fOff + 8, 4));
            if (lod >= 0)
            {
                for (int k = 0; k < count; k++)
                    list.Add(ReadVert(vvd, vertexDataOffset, sourceVertId + k));
            }
        }
        return [.. list];
    }

    private static string ReadFixedString(ReadOnlySpan<byte> bytes)
    {
        int end = bytes.IndexOf((byte)0);
        if (end >= 0) bytes = bytes[..end];
        return Encoding.ASCII.GetString(bytes).Trim();
    }

    private static string ReadNullTerminated(ReadOnlySpan<byte> data, int offset)
    {
        if ((uint)offset >= (uint)data.Length) return "";
        int end = offset;
        while (end < data.Length && data[end] != 0) end++;
        return Encoding.ASCII.GetString(data[offset..end]);
    }
}
