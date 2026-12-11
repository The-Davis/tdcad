using System.Globalization;
using System.Text;
using System.Text.Json;
using Tdcad.Core.Math;

namespace Tdcad.Core.Interop.SourceEngine;

public sealed record TwoBoneIkTarget(
    string UpperBoneName,
    string MidBoneName,
    string EndBoneName,
    Vec3 WorldTargetMeters,
    Vec3 PoleDirectionHint,
    Vec3? EndEffectorPostEulerDeg = null);

public sealed class SourcePoseSpec
{
    public Vec3 RootTranslationMeters { get; set; }
    public Dictionary<string, Vec3> BoneDeltaEulerDeg { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<TwoBoneIkTarget> LimbIkTargets { get; } = [];
}

public sealed record PosedRigResult(
    Vec3[] PosedVertices,
    Vec3[] PosedNormals,
    Vec3[] BoneWorldPositions,
    Mat4[] BoneWorldRotations,
    BBox Bounds);

/// <summary>
/// Evaluates FK bone deltas, analytical 2-bone limb IK, and Linear Blend Skinning (LBS)
/// against an imported Source Engine <c>.rig.json</c> manifest and Wavefront <c>.obj</c>.
/// </summary>
public static class SourceRigPoser
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static SourceRigManifest LoadRig(string rigJsonPath) =>
        JsonSerializer.Deserialize<SourceRigManifest>(File.ReadAllText(rigJsonPath), JsonOpts)
        ?? throw new InvalidDataException($"Failed to deserialize rig manifest '{rigJsonPath}'.");

    public static PosedRigResult EvaluatePose(
        SourceRigManifest rig,
        IReadOnlyList<Vec3> bindVertices,
        IReadOnlyList<Vec3> bindNormals,
        SourcePoseSpec pose)
    {
        int boneCount = rig.Bones.Count;
        var bindPos = new Vec3[boneCount];
        var worldPos = new Vec3[boneCount];
        var worldRot = new Mat4[boneCount];
        var nameToIdx = new Dictionary<string, int>(boneCount, StringComparer.OrdinalIgnoreCase);
        var children = new List<int>[boneCount];

        for (int i = 0; i < boneCount; i++)
        {
            var b = rig.Bones[i];
            bindPos[i] = new Vec3(b.WorldBindPosMeters[0], b.WorldBindPosMeters[1], b.WorldBindPosMeters[2]);
            worldRot[i] = Mat4.Identity;
            nameToIdx[b.Name] = i;
            children[i] = [];
        }
        for (int i = 0; i < boneCount; i++)
        {
            int p = rig.Bones[i].ParentIndex;
            if (p >= 0 && p < boneCount)
                children[p].Add(i);
        }

        // Order bones parent-before-child regardless of manifest order
        int[] evalOrder = BuildTopologicalOrder(rig.Bones);

        // Remember bones driven by IK limb targets so hand/finger local deltas apply after IK
        var handAndDescendantPostDeltas = new HashSet<int>();
        var ikEndIndices = new HashSet<int>();
        foreach (var ik in pose.LimbIkTargets)
        {
            if (nameToIdx.TryGetValue(ik.EndBoneName, out int eIdx))
            {
                ikEndIndices.Add(eIdx);
                CollectDescendants(eIdx, children, handAndDescendantPostDeltas);
            }
        }

        // Pass 1: Forward kinematics for non-post-IK deltas
        foreach (int i in evalOrder)
        {
            var b = rig.Bones[i];
            Mat4 delta = !handAndDescendantPostDeltas.Contains(i) &&
                         pose.BoneDeltaEulerDeg.TryGetValue(b.Name, out var deg)
                ? Mat4.FromEulerDeg(deg)
                : Mat4.Identity;

            if (b.ParentIndex < 0 || b.ParentIndex >= boneCount)
            {
                worldPos[i] = bindPos[i] + pose.RootTranslationMeters;
                worldRot[i] = delta;
            }
            else
            {
                int p = b.ParentIndex;
                worldPos[i] = worldPos[p] + worldRot[p].TransformDirection(bindPos[i] - bindPos[p]);
                worldRot[i] = worldRot[p] * delta;
            }
        }

        // Pass 2: Analytical 2-bone limb IK
        foreach (var ik in pose.LimbIkTargets)
        {
            if (!nameToIdx.TryGetValue(ik.UpperBoneName, out int u) ||
                !nameToIdx.TryGetValue(ik.MidBoneName, out int m) ||
                !nameToIdx.TryGetValue(ik.EndBoneName, out int e))
                continue;

            SolveTwoBoneIk(u, m, e, ik, bindPos, worldPos, worldRot, children);
        }

        // Re-apply hand/finger deltas relative to the IK-posed parent frames so curls stay aligned with the hand
        if (handAndDescendantPostDeltas.Count > 0)
        {
            foreach (int i in evalOrder)
            {
                if (!handAndDescendantPostDeltas.Contains(i)) continue;
                var b = rig.Bones[i];
                if (b.ParentIndex < 0) continue;
                int p = b.ParentIndex;
                // End effector gets EndEffectorPostEulerDeg around its own pivot (unless also listed in BoneDeltaEulerDeg)
                if (!ikEndIndices.Contains(i))
                {
                    worldPos[i] = worldPos[p] + worldRot[p].TransformDirection(bindPos[i] - bindPos[p]);
                    Mat4 localDelta = pose.BoneDeltaEulerDeg.TryGetValue(b.Name, out var deg)
                        ? Mat4.FromEulerDeg(deg)
                        : Mat4.Identity;
                    worldRot[i] = worldRot[p] * localDelta;
                }
                else if (pose.BoneDeltaEulerDeg.TryGetValue(b.Name, out var handDeg))
                {
                    // Hand already updated by parent m; apply local delta on top if specified
                    worldRot[i] = worldRot[i] * Mat4.FromEulerDeg(handDeg);
                }
            }
        }

        // Pass 3: Linear Blend Skinning (LBS)
        int vertCount = bindVertices.Count;
        var posedVerts = new Vec3[vertCount];
        var posedNorms = new Vec3[vertCount];
        var skin = rig.VertexSkinning;
        int stride = System.Math.Max(1, skin.BonesPerVertex);
        var bounds = BBox.Empty;

        for (int i = 0; i < vertCount; i++)
        {
            Vec3 vBind = bindVertices[i];
            Vec3 nBind = i < bindNormals.Count ? bindNormals[i] : Vec3.UnitY;

            if (i * stride + (stride - 1) >= skin.BoneIndices.Length)
            {
                posedVerts[i] = vBind + pose.RootTranslationMeters;
                posedNorms[i] = nBind;
                bounds.Expand(posedVerts[i]);
                continue;
            }

            Vec3 accPos = Vec3.Zero;
            Vec3 accNrm = Vec3.Zero;
            double totalW = 0;
            for (int k = 0; k < stride; k++)
            {
                int bIdx = skin.BoneIndices[i * stride + k];
                float w = skin.BoneWeights[i * stride + k];
                if (w <= 1e-6f || (uint)bIdx >= (uint)boneCount) continue;

                totalW += w;
                accPos += (worldPos[bIdx] + worldRot[bIdx].TransformDirection(vBind - bindPos[bIdx])) * w;
                accNrm += worldRot[bIdx].TransformDirection(nBind) * w;
            }

            if (totalW <= 1e-6)
            {
                posedVerts[i] = vBind + pose.RootTranslationMeters;
                posedNorms[i] = nBind;
            }
            else
            {
                if (System.Math.Abs(totalW - 1.0) > 1e-4)
                    accPos /= totalW;
                posedVerts[i] = accPos;
                double nLenSq = accNrm.LengthSquared;
                posedNorms[i] = nLenSq > 1e-10 ? accNrm * (1.0 / System.Math.Sqrt(nLenSq)) : nBind;
            }

            bounds.Expand(posedVerts[i]);
        }

        return new PosedRigResult(posedVerts, posedNorms, worldPos, worldRot, bounds);
    }

    public static PosedRigResult PoseObjFile(
        string bindObjPath,
        string rigJsonPath,
        string outputObjPath,
        SourcePoseSpec pose)
    {
        SourceRigManifest rig = LoadRig(rigJsonPath);
        string[] rawLines = File.ReadAllLines(bindObjPath);
        var bindVerts = new List<Vec3>(rig.VertexSkinning.VertexCount);
        var bindNorms = new List<Vec3>(rig.VertexSkinning.VertexCount);

        foreach (string raw in rawLines)
        {
            string line = raw.TrimStart();
            if (line.StartsWith("v ", StringComparison.Ordinal))
            {
                var p = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length >= 4)
                    bindVerts.Add(new Vec3(ParseD(p[1]), ParseD(p[2]), ParseD(p[3])));
            }
            else if (line.StartsWith("vn ", StringComparison.Ordinal))
            {
                var p = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length >= 4)
                    bindNorms.Add(new Vec3(ParseD(p[1]), ParseD(p[2]), ParseD(p[3])).Normalized());
            }
        }

        if (bindVerts.Count != rig.VertexSkinning.VertexCount)
        {
            throw new InvalidDataException(
                $"OBJ vertex count ({bindVerts.Count}) does not match rig manifest vertexSkinning.vertexCount ({rig.VertexSkinning.VertexCount}).");
        }

        PosedRigResult posed = EvaluatePose(rig, bindVerts, bindNorms, pose);

        static string F(double v) => v.ToString("0.######", CultureInfo.InvariantCulture);

        int vi = 0, vni = 0;
        var sb = new StringBuilder(rawLines.Length * 40);
        foreach (string raw in rawLines)
        {
            string trimmed = raw.TrimStart();
            if (trimmed.StartsWith("v ", StringComparison.Ordinal) && vi < posed.PosedVertices.Length)
            {
                Vec3 p = posed.PosedVertices[vi++];
                sb.AppendLine($"v {F(p.X)} {F(p.Y)} {F(p.Z)}");
            }
            else if (trimmed.StartsWith("vn ", StringComparison.Ordinal) && vni < posed.PosedNormals.Length)
            {
                Vec3 n = posed.PosedNormals[vni++];
                sb.AppendLine($"vn {F(n.X)} {F(n.Y)} {F(n.Z)}");
            }
            else
            {
                sb.AppendLine(raw);
            }
        }

        string? outDir = Path.GetDirectoryName(Path.GetFullPath(outputObjPath));
        if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);
        File.WriteAllText(outputObjPath, sb.ToString(), Encoding.UTF8);
        return posed;
    }

    /// <summary>
    /// Creates the default seated fighter-pilot pose in 1:1 meters (butt/seat cushion contact near Y = 0),
    /// tuned so hands grip the F-16 side-stick &amp; throttle and knees fit comfortably inside the Piranha cockpit.
    /// </summary>
    public static SourcePoseSpec CreateFighterPilotSeatedPose(
        Vec3? rightHandTargetMeters = null,
        Vec3? leftHandTargetMeters = null)
    {
        var pose = new SourcePoseSpec
        {
            RootTranslationMeters = new Vec3(0.0, -0.84, 0.0)
        };

        // Seated reclined torso (~ -8 deg overall) + level head looking straight toward HUD
        pose.BoneDeltaEulerDeg["ValveBiped.Bip01_Pelvis"] = new Vec3(-10, 0, 0);
        pose.BoneDeltaEulerDeg["ValveBiped.Bip01_Spine"]  = new Vec3(-2, 0, 0);
        pose.BoneDeltaEulerDeg["ValveBiped.Bip01_Spine1"] = new Vec3(0, 0, 0);
        pose.BoneDeltaEulerDeg["ValveBiped.Bip01_Spine2"] = new Vec3(2, 0, 0);
        pose.BoneDeltaEulerDeg["ValveBiped.Bip01_Spine4"] = new Vec3(5, 0, 0);
        pose.BoneDeltaEulerDeg["ValveBiped.Bip01_Neck1"]  = new Vec3(3, 0, 0);
        pose.BoneDeltaEulerDeg["ValveBiped.Bip01_Head1"]  = new Vec3(2, 0, 0);

        // Subtle forward/inward shoulder roll toward side-stick and throttle
        pose.BoneDeltaEulerDeg["ValveBiped.Bip01_R_Clavicle"] = new Vec3(8, 10, 0);
        pose.BoneDeltaEulerDeg["ValveBiped.Bip01_L_Clavicle"] = new Vec3(8, -10, 0);

        // Seated legs resting squarely on seat pan, knees narrow inside side consoles, boots clear in footwell
        pose.BoneDeltaEulerDeg["ValveBiped.Bip01_R_Thigh"] = new Vec3(-86, -5, -4);
        pose.BoneDeltaEulerDeg["ValveBiped.Bip01_L_Thigh"] = new Vec3(-86, 5, 4);
        pose.BoneDeltaEulerDeg["ValveBiped.Bip01_R_Calf"]  = new Vec3(76, 0, 0);
        pose.BoneDeltaEulerDeg["ValveBiped.Bip01_L_Calf"]  = new Vec3(76, 0, 0);
        pose.BoneDeltaEulerDeg["ValveBiped.Bip01_R_Foot"]  = new Vec3(10, 0, 0);
        pose.BoneDeltaEulerDeg["ValveBiped.Bip01_L_Foot"]  = new Vec3(10, 0, 0);

        // Curl gloved fingers around side-stick (R) and throttle (L)
        AddFingerGripCurl(pose, "R");
        AddFingerGripCurl(pose, "L");

        // Analytical 2-bone IK for arms onto exact Piranha side-stick & throttle grips (scaled at 1.15x, POS (0, 0.46, -0.02))
        pose.LimbIkTargets.Add(new TwoBoneIkTarget(
            "ValveBiped.Bip01_R_UpperArm",
            "ValveBiped.Bip01_R_Forearm",
            "ValveBiped.Bip01_R_Hand",
            rightHandTargetMeters ?? new Vec3(-0.313, 0.278, 0.417),
            new Vec3(-0.65, -0.75, -0.35),
            EndEffectorPostEulerDeg: new Vec3(0, -10, 0)));

        pose.LimbIkTargets.Add(new TwoBoneIkTarget(
            "ValveBiped.Bip01_L_UpperArm",
            "ValveBiped.Bip01_L_Forearm",
            "ValveBiped.Bip01_L_Hand",
            leftHandTargetMeters ?? new Vec3(0.313, 0.235, 0.391),
            new Vec3(0.65, -0.75, -0.35),
            EndEffectorPostEulerDeg: new Vec3(-35, 10, 0)));

        return pose;
    }

    private static void AddFingerGripCurl(SourcePoseSpec pose, string side)
    {
        double s = side == "R" ? 1.0 : -1.0;
        // Fingers 1..4 curl inward toward palm
        for (int f = 1; f <= 4; f++)
        {
            pose.BoneDeltaEulerDeg[$"ValveBiped.Bip01_{side}_Finger{f}"]  = new Vec3(0, 0, 42 * s);
            pose.BoneDeltaEulerDeg[$"ValveBiped.Bip01_{side}_Finger{f}1"] = new Vec3(0, 0, 52 * s);
            pose.BoneDeltaEulerDeg[$"ValveBiped.Bip01_{side}_Finger{f}2"] = new Vec3(0, 0, 38 * s);
        }
        // Thumb gently wrapped
        pose.BoneDeltaEulerDeg[$"ValveBiped.Bip01_{side}_Finger0"]  = new Vec3(18, -14 * s, 10 * s);
        pose.BoneDeltaEulerDeg[$"ValveBiped.Bip01_{side}_Finger01"] = new Vec3(24, 0, 12 * s);
        pose.BoneDeltaEulerDeg[$"ValveBiped.Bip01_{side}_Finger02"] = new Vec3(22, 0, 10 * s);
    }

    private static void SolveTwoBoneIk(
        int u,
        int m,
        int e,
        TwoBoneIkTarget ik,
        Vec3[] bindPos,
        Vec3[] worldPos,
        Mat4[] worldRot,
        List<int>[] children)
    {
        Vec3 pU = worldPos[u];
        Vec3 pM = worldPos[m];
        Vec3 pE = worldPos[e];

        double l1 = (pM - pU).Length;
        double l2 = (pE - pM).Length;
        if (l1 < 1e-5 || l2 < 1e-5) return;

        Vec3 toTarget = ik.WorldTargetMeters - pU;
        double rawDist = toTarget.Length;
        if (rawDist < 1e-5) return;

        double minDist = System.Math.Abs(l1 - l2) + 1e-4;
        double maxDist = (l1 + l2) * 0.998;
        double d = System.Math.Clamp(rawDist, minDist, maxDist);

        Vec3 dir = toTarget / rawDist;
        Vec3 poleProj = ik.PoleDirectionHint - dir * Vec3.Dot(ik.PoleDirectionHint, dir);
        Vec3 bendDir = poleProj.LengthSquared > 1e-8
            ? poleProj.Normalized()
            : Vec3.Cross(dir, System.Math.Abs(dir.Y) < 0.9 ? Vec3.UnitY : Vec3.UnitX).Normalized();

        double cosAlpha = System.Math.Clamp((l1 * l1 + d * d - l2 * l2) / (2.0 * l1 * d), -1.0, 1.0);
        double sinAlpha = System.Math.Sqrt(System.Math.Max(0.0, 1.0 - cosAlpha * cosAlpha));
        Vec3 newMid = pU + dir * (l1 * cosAlpha) + bendDir * (l1 * sinAlpha);
        Vec3 newEnd = pU + dir * d;

        Vec3 curUpperDir = (worldPos[m] - worldPos[u]).Normalized();
        Vec3 desUpperDir = (newMid - pU).Normalized();
        Mat4 rUpperDelta = RotationFromTo(curUpperDir, desUpperDir);
        RotateSubtreeAroundPivot(u, pU, rUpperDelta, bindPos, worldPos, worldRot, children);

        Vec3 curMidDir = (worldPos[e] - worldPos[m]).Normalized();
        Vec3 desMidDir = (newEnd - worldPos[m]).Normalized();
        Mat4 rMidDelta = RotationFromTo(curMidDir, desMidDir);
        RotateSubtreeAroundPivot(m, worldPos[m], rMidDelta, bindPos, worldPos, worldRot, children);

        if (ik.EndEffectorPostEulerDeg is { } postDeg)
        {
            Mat4 rEnd = Mat4.FromEulerDeg(postDeg);
            RotateSubtreeAroundPivot(e, worldPos[e], rEnd, bindPos, worldPos, worldRot, children);
        }
    }

    private static void RotateSubtreeAroundPivot(
        int rootIdx,
        Vec3 pivotWorld,
        Mat4 deltaRot,
        Vec3[] bindPos,
        Vec3[] worldPos,
        Mat4[] worldRot,
        List<int>[] children)
    {
        worldRot[rootIdx] = deltaRot * worldRot[rootIdx];
        var stack = new Stack<int>();
        foreach (int c in children[rootIdx])
            stack.Push(c);

        while (stack.Count > 0)
        {
            int cur = stack.Pop();
            worldPos[cur] = pivotWorld + deltaRot.TransformDirection(worldPos[cur] - pivotWorld);
            worldRot[cur] = deltaRot * worldRot[cur];
            foreach (int c in children[cur])
                stack.Push(c);
        }
    }

    public static Mat4 RotationFromTo(Vec3 from, Vec3 to)
    {
        Vec3 f = from.Normalized();
        Vec3 t = to.Normalized();
        double dot = System.Math.Clamp(Vec3.Dot(f, t), -1.0, 1.0);
        if (dot > 0.999999) return Mat4.Identity;

        Vec3 axis;
        double angleRad;
        if (dot < -0.999999)
        {
            Vec3 ortho = Vec3.Cross(System.Math.Abs(f.X) < 0.9 ? Vec3.UnitX : Vec3.UnitY, f);
            axis = ortho.Normalized();
            angleRad = System.Math.PI;
        }
        else
        {
            axis = Vec3.Cross(f, t).Normalized();
            angleRad = System.Math.Acos(dot);
        }

        double c = System.Math.Cos(angleRad);
        double s = System.Math.Sin(angleRad);
        double omc = 1.0 - c;
        double x = axis.X, y = axis.Y, z = axis.Z;

        return new Mat4(
            c + x * x * omc,     x * y * omc - z * s, x * z * omc + y * s, 0,
            y * x * omc + z * s, c + y * y * omc,     y * z * omc - x * s, 0,
            z * x * omc - y * s, z * y * omc + x * s, c + z * z * omc,     0,
            0,                   0,                   0,                   1);
    }

    private static int[] BuildTopologicalOrder(List<RigBoneEntry> bones)
    {
        int n = bones.Count;
        var visited = new bool[n];
        var order = new List<int>(n);

        void Visit(int idx)
        {
            if (visited[idx]) return;
            visited[idx] = true;
            int p = bones[idx].ParentIndex;
            if (p >= 0 && p < n && !visited[p])
                Visit(p);
            order.Add(idx);
        }

        for (int i = 0; i < n; i++)
            Visit(i);

        return [.. order];
    }

    private static void CollectDescendants(int root, List<int>[] children, HashSet<int> acc)
    {
        var stack = new Stack<int>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            int cur = stack.Pop();
            if (!acc.Add(cur)) continue;
            foreach (int c in children[cur])
                stack.Push(c);
        }
    }

    private static double ParseD(string s) =>
        double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
}
