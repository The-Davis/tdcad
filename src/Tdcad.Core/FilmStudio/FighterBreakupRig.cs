using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Scene;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Dynamic 6-DOF rigid-body state for an individually sheared-off fighter wing, boom, canopy,
/// core section, weapon pod, or ordnance piece flying outward after a blast.
/// </summary>
public sealed class FighterBreakupPartState
{
    public required string Key { get; init; }
    public required string AssetId { get; init; }
    public Vec3 Position { get; set; }
    public Vec3 Velocity { get; set; }
    public Vec3 RotDeg { get; set; }
    public Vec3 AngularVelDeg { get; set; }
    public Vec3 Scale { get; set; } = Vec3.One;
    public double DetachedAt { get; init; }
    public bool EmitFire { get; set; } = true;
    public bool EmitSmoke { get; set; } = true;
    public float Charred01 { get; set; } = 0.55f;
    public float HeatGlow01 { get; set; } = 0.85f;
}

/// <summary>
/// Small tumbling 3D charred armor slab or structural girder chunk ejected at high speed.
/// </summary>
public sealed class FighterDebrisChunk
{
    public required string AssetId { get; init; }
    public Vec3 Position { get; set; }
    public Vec3 Velocity { get; set; }
    public Vec3 RotDeg { get; set; }
    public Vec3 AngularVelDeg { get; set; }
    public float Scale { get; set; } = 1.0f;
    public float HeatGlow01 { get; set; } = 0.90f;
    public bool EmitSmoke { get; set; } = true;
    public double BornAt { get; init; }
    public double Lifetime { get; init; } = 7.5;
}

/// <summary>
/// Per-fighter structural damage, power blackout, detached sub-parts, and debris physics state
/// shared across Sabutai, Sparrowhawk, and Piranha breakup rigs.
/// </summary>
public sealed class FighterBreakupState
{
    public float PowerLevel01 { get; set; } = 1.0f;
    public float HullCharred01 { get; set; }
    public float CoreOverload01 { get; set; }
    public bool HullSplit { get; set; }
    public bool CatastrophicDetonated { get; set; }

    public Dictionary<string, FighterBreakupPartState> DetachedParts { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<FighterDebrisChunk> DebrisChunks { get; } = [];

    public bool IsDetached(string partKey) => DetachedParts.ContainsKey(partKey);

    public void DetachPart(
        string key,
        string assetId,
        Mat4 currentWorldTransform,
        Vec3 craftVelocity,
        Vec3 impulseVelocity,
        Vec3 angularVelDeg,
        double timeNow,
        bool emitFire = true,
        bool emitSmoke = true,
        float charred01 = 0.55f,
        Vec3? scale = null)
    {
        if (DetachedParts.ContainsKey(key))
            return;

        Vec3 pos = new(currentWorldTransform.M03, currentWorldTransform.M13, currentWorldTransform.M23);
        Vec3 rot = currentWorldTransform.ExtractEulerDeg();
        DetachedParts[key] = new FighterBreakupPartState
        {
            Key = key,
            AssetId = assetId,
            Position = pos,
            Velocity = craftVelocity + impulseVelocity,
            RotDeg = rot,
            AngularVelDeg = angularVelDeg,
            Scale = scale ?? Vec3.One,
            DetachedAt = timeNow,
            EmitFire = emitFire,
            EmitSmoke = emitSmoke,
            Charred01 = charred01,
            HeatGlow01 = 0.90f
        };
    }

    public void SpawnDebrisBurst(Vec3 origin, Vec3 baseVel, Vec3 biasDir, int count, double speedScale, double timeNow, Random rng)
    {
        for (int i = 0; i < count; i++)
        {
            Vec3 randDir = RandomUnitSphere(rng);
            Vec3 dir = (biasDir * 0.45 + randDir * 0.85).Normalized();
            double speed = (5.5 + rng.NextDouble() * 14.5) * speedScale;
            bool isSlab = rng.NextDouble() < 0.62;
            DebrisChunks.Add(new FighterDebrisChunk
            {
                AssetId = isSlab ? FighterBreakupRig.AssetDebrisSlab : FighterBreakupRig.AssetDebrisGirder,
                Position = origin + randDir * 0.45,
                Velocity = baseVel * 0.72 + dir * speed,
                RotDeg = new Vec3(rng.NextDouble() * 360.0, rng.NextDouble() * 360.0, rng.NextDouble() * 360.0),
                AngularVelDeg = new Vec3(
                    (rng.NextDouble() - 0.5) * 420.0,
                    (rng.NextDouble() - 0.5) * 420.0,
                    (rng.NextDouble() - 0.5) * 420.0),
                Scale = (float)(0.70 + rng.NextDouble() * 0.75),
                HeatGlow01 = (float)(0.55 + rng.NextDouble() * 0.45),
                EmitSmoke = rng.NextDouble() < 0.75,
                BornAt = timeNow,
                Lifetime = 6.0 + rng.NextDouble() * 3.0
            });
        }
    }

    public void StepPhysics(double dt)
    {
        foreach (var part in DetachedParts.Values)
        {
            part.Position += part.Velocity * dt;
            part.RotDeg += part.AngularVelDeg * dt;
            part.HeatGlow01 = MathF.Max(0f, part.HeatGlow01 - (float)(dt * 0.22));
        }

        for (int i = 0; i < DebrisChunks.Count; i++)
        {
            var chunk = DebrisChunks[i];
            chunk.Position += chunk.Velocity * dt;
            chunk.RotDeg += chunk.AngularVelDeg * dt;
            chunk.HeatGlow01 = MathF.Max(0f, chunk.HeatGlow01 - (float)(dt * 0.28));
        }
    }

    public void EmitDetachedAndDebrisDrawCalls(List<MeshDrawCall> outCalls)
    {
        foreach (var part in DetachedParts.Values)
        {
            float albedo = 1.0f - part.Charred01 * 0.45f;
            float emissive = 0.08f + part.HeatGlow01 * 1.45f;
            Mat4 m = Mat4.FromTRS(part.Position, part.RotDeg, part.Scale);
            outCalls.Add(new MeshDrawCall(part.AssetId, m, GlobalEmissiveScale: emissive, GlobalAlbedoScale: albedo));
        }

        foreach (var chunk in DebrisChunks)
        {
            float albedo = 0.45f + (1f - chunk.HeatGlow01) * 0.15f;
            Mat4 m = Mat4.FromTRS(chunk.Position, chunk.RotDeg, new Vec3(chunk.Scale, chunk.Scale, chunk.Scale));
            outCalls.Add(new MeshDrawCall(chunk.AssetId, m, GlobalEmissiveScale: 0.20f + chunk.HeatGlow01 * 1.85f, GlobalAlbedoScale: albedo));
        }
    }

    private static Vec3 RandomUnitSphere(Random rng)
    {
        double z = rng.NextDouble() * 2.0 - 1.0;
        double a = rng.NextDouble() * 2.0 * System.Math.PI;
        double r = System.Math.Sqrt(System.Math.Max(0.0, 1.0 - z * z));
        return new Vec3(r * System.Math.Cos(a), r * System.Math.Sin(a), z);
    }
}

/// <summary>
/// Shared geometry slicer, molten fracture capper, and fighter-scale 3D debris asset builder
/// used to make monolithic fighter fuselages cleanly splittable for Film Studio destruction scenes.
/// </summary>
public static class FighterBreakupRig
{
    public const string AssetDebrisSlab   = "fighter_debris_slab";
    public const string AssetDebrisGirder = "fighter_debris_girder";

    public static void BuildFighterDebrisAssets(FilmAssetLibrary library)
    {
        if (!library.Assets.ContainsKey(AssetDebrisSlab))
            library.Assets[AssetDebrisSlab] = BuildDebrisSlabScene();
        if (!library.Assets.ContainsKey(AssetDebrisGirder))
            library.Assets[AssetDebrisGirder] = BuildDebrisGirderScene();
    }

    private static BuiltScene BuildDebrisSlabScene()
    {
        var doc = new TdcadDocument();
        doc.Materials["fdb_metal"]  = new MaterialDef { Name = "fdb_metal",  Color = new Color4(0.56f, 0.59f, 0.64f, 1f), Roughness = 0.42f, Metallic = 0.78f };
        doc.Materials["fdb_char"]   = new MaterialDef { Name = "fdb_char",   Color = new Color4(0.14f, 0.14f, 0.16f, 1f), Roughness = 0.74f, Metallic = 0.68f };
        doc.Materials["fdb_molten"] = new MaterialDef { Name = "fdb_molten", Color = new Color4(1.00f, 0.42f, 0.08f, 1f), Roughness = 0.25f, Metallic = 0.20f, Emissive = 2.8f };
        doc.Lines.Add(new DocumentLine { LineNumber = 1, Element = new BoxElement { Material = "fdb_metal",  Position = Vec3.Zero, Size = new Vec3(0.68, 0.07, 0.56) } });
        doc.Lines.Add(new DocumentLine { LineNumber = 2, Element = new BoxElement { Material = "fdb_char",   Position = new Vec3(0.06, -0.045, 0.04), Size = new Vec3(0.52, 0.04, 0.42) } });
        doc.Lines.Add(new DocumentLine { LineNumber = 3, Element = new BoxElement { Material = "fdb_molten", Position = new Vec3(-0.34, 0.0, 0.0), Size = new Vec3(0.05, 0.08, 0.48) } });
        return SceneBuilder.Build(doc);
    }

    private static BuiltScene BuildDebrisGirderScene()
    {
        var doc = new TdcadDocument();
        doc.Materials["fdb_steel"]  = new MaterialDef { Name = "fdb_steel",  Color = new Color4(0.24f, 0.26f, 0.30f, 1f), Roughness = 0.52f, Metallic = 0.86f };
        doc.Materials["fdb_molten"] = new MaterialDef { Name = "fdb_molten", Color = new Color4(1.00f, 0.45f, 0.10f, 1f), Roughness = 0.25f, Metallic = 0.20f, Emissive = 2.2f };
        doc.Lines.Add(new DocumentLine { LineNumber = 1, Element = new BoxElement { Material = "fdb_steel",  Position = Vec3.Zero, Size = new Vec3(0.09, 0.09, 0.92) } });
        doc.Lines.Add(new DocumentLine { LineNumber = 2, Element = new BoxElement { Material = "fdb_steel",  Position = new Vec3(0, 0, -0.24), Size = new Vec3(0.32, 0.06, 0.07) } });
        doc.Lines.Add(new DocumentLine { LineNumber = 3, Element = new BoxElement { Material = "fdb_molten", Position = new Vec3(0, 0,  0.46), Size = new Vec3(0.10, 0.10, 0.06) } });
        return SceneBuilder.Build(doc);
    }

    /// <summary>
    /// Clips all triangles of <paramref name="source"/> cleanly along a world axis plane
    /// (<c>'X'</c>, <c>'Y'</c>, or <c>'Z'</c>) into positive (<c>&gt;= splitCoord</c>) and negative
    /// (<c>&lt;= splitCoord</c>) rigid sub-meshes, preserving exact UVs, materials, and optionally
    /// adding an inset molten fracture bulkhead cap on both sides.
    /// </summary>
    public static void SplitBuiltSceneAlongPlane(
        BuiltScene source,
        char axis,
        double splitCoord,
        out BuiltScene positiveHalf,
        out BuiltScene negativeHalf,
        bool addMoltenCap = true)
    {
        char ax = char.ToUpperInvariant(axis);
        positiveHalf = new BuiltScene();
        negativeHalf = new BuiltScene();

        foreach (var kv in source.Materials)
        {
            positiveHalf.Materials[kv.Key] = kv.Value;
            negativeHalf.Materials[kv.Key] = kv.Value;
        }

        double minU = double.PositiveInfinity, maxU = double.NegativeInfinity;
        double minV = double.PositiveInfinity, maxV = double.NegativeInfinity;

        void TrackBoundaryPoint(Vec3 p)
        {
            var (u, v) = GetPlaneCoords(p, ax);
            if (u < minU) minU = u;
            if (u > maxU) maxU = u;
            if (v < minV) minV = v;
            if (v > maxV) maxV = v;
        }

        foreach (var tri in source.Triangles)
        {
            ClipTriAgainstAxis(tri, ax, splitCoord, keepPositive: true,  positiveHalf, TrackBoundaryPoint);
            ClipTriAgainstAxis(tri, ax, splitCoord, keepPositive: false, negativeHalf, TrackBoundaryPoint);
        }

        foreach (var pt in source.Points)
        {
            if (GetAxis(pt.Position, ax) >= splitCoord) positiveHalf.Points.Add(pt);
            else negativeHalf.Points.Add(pt);
        }

        RecomputeBounds(positiveHalf);
        RecomputeBounds(negativeHalf);

        if (addMoltenCap && maxU > minU + 0.08 && maxV > minV + 0.08)
        {
            // Inset 18% from clipped contour edges so caps never poke outside curved fuselage plating when intact
            double padU = (maxU - minU) * 0.18;
            double padV = (maxV - minV) * 0.18;
            double u0 = minU + padU, u1 = maxU - padU;
            double v0 = minV + padV, v1 = maxV - padV;
            if (u1 > u0 + 0.04 && v1 > v0 + 0.04)
            {
                AddInsetFractureCap(positiveHalf, ax, splitCoord + 0.04, u0, u1, v0, v1, facePositive: false);
                AddInsetFractureCap(negativeHalf, ax, splitCoord - 0.04, u0, u1, v0, v1, facePositive: true);
            }
        }
    }

    private static double GetAxis(Vec3 p, char axis) => axis switch
    {
        'X' => p.X,
        'Y' => p.Y,
        _   => p.Z
    };

    private static (double U, double V) GetPlaneCoords(Vec3 p, char axis) => axis switch
    {
        'X' => (p.Z, p.Y),
        'Y' => (p.X, p.Z),
        _   => (p.X, p.Y)
    };

    private static Vec3 MakePoint(char axis, double sliceCoord, double u, double v) => axis switch
    {
        'X' => new Vec3(sliceCoord, v, u),
        'Y' => new Vec3(u, sliceCoord, v),
        _   => new Vec3(u, v, sliceCoord)
    };

    private static void ClipTriAgainstAxis(
        RenderTriangle tri, char axis, double splitCoord, bool keepPositive, BuiltScene dest, Action<Vec3> onClipPoint)
    {
        double d0 = keepPositive ? GetAxis(tri.P0, axis) - splitCoord : splitCoord - GetAxis(tri.P0, axis);
        double d1 = keepPositive ? GetAxis(tri.P1, axis) - splitCoord : splitCoord - GetAxis(tri.P1, axis);
        double d2 = keepPositive ? GetAxis(tri.P2, axis) - splitCoord : splitCoord - GetAxis(tri.P2, axis);

        var pts = new (Vec3 P, Vec2 Uv, double D)[]
        {
            (tri.P0, tri.Uv0, d0),
            (tri.P1, tri.Uv1, d1),
            (tri.P2, tri.Uv2, d2)
        };

        var poly = new List<(Vec3 P, Vec2 Uv)>(4);
        for (int i = 0; i < 3; i++)
        {
            var a = pts[i];
            var b = pts[(i + 1) % 3];
            bool aIn = a.D >= -1e-6;
            bool bIn = b.D >= -1e-6;
            if (aIn) poly.Add((a.P, a.Uv));
            if (aIn != bIn)
            {
                double t = a.D / (a.D - b.D);
                Vec3 ip = Vec3.Lerp(a.P, b.P, t);
                Vec2 iuv = new(a.Uv.X + (b.Uv.X - a.Uv.X) * t, a.Uv.Y + (b.Uv.Y - a.Uv.Y) * t);
                poly.Add((ip, iuv));
                if (System.Math.Abs(GetAxis(ip, axis) - splitCoord) < 0.02)
                    onClipPoint(ip);
            }
        }

        if (poly.Count < 3) return;
        for (int i = 1; i < poly.Count - 1; i++)
        {
            dest.Triangles.Add(tri with
            {
                P0 = poly[0].P, Uv0 = poly[0].Uv,
                P1 = poly[i].P, Uv1 = poly[i].Uv,
                P2 = poly[i + 1].P, Uv2 = poly[i + 1].Uv
            });
        }
    }

    private static void AddInsetFractureCap(
        BuiltScene target, char axis, double planeCoord, double u0, double u1, double v0, double v1, bool facePositive)
    {
        target.Materials["fighter_interior_dark"] = new MaterialDef { Name = "fighter_interior_dark", Color = new Color4(0.08f, 0.085f, 0.10f, 1f), Roughness = 0.78f, Metallic = 0.65f };
        target.Materials["fighter_molten_cap"]    = new MaterialDef { Name = "fighter_molten_cap",    Color = new Color4(1.00f, 0.44f, 0.09f, 1f), Roughness = 0.25f, Metallic = 0.20f, Emissive = 3.2f };

        double nSign = facePositive ? 1.0 : -1.0;
        Vec3 norm = axis switch
        {
            'X' => new Vec3(nSign, 0, 0),
            'Y' => new Vec3(0, nSign, 0),
            _   => new Vec3(0, 0, nSign)
        };

        void EmitQuad(double qa0, double qa1, double qb0, double qb1, string mat, double offset)
        {
            double c = planeCoord + (facePositive ? -offset : offset);
            Vec3 p0 = MakePoint(axis, c, qa0, qb0);
            Vec3 p1 = MakePoint(axis, c, qa1, qb0);
            Vec3 p2 = MakePoint(axis, c, qa1, qb1);
            Vec3 p3 = MakePoint(axis, c, qa0, qb1);
            Vec3 cross = Vec3.Cross(p1 - p0, p2 - p0);
            bool flip = Vec3.Dot(cross, norm) < 0;
            if (!flip)
            {
                target.Triangles.Add(new RenderTriangle(p0, p1, p2, norm, default, default, default, mat, "fracture", 0, 1f, false));
                target.Triangles.Add(new RenderTriangle(p0, p2, p3, norm, default, default, default, mat, "fracture", 0, 1f, false));
            }
            else
            {
                target.Triangles.Add(new RenderTriangle(p0, p2, p1, norm, default, default, default, mat, "fracture", 0, 1f, false));
                target.Triangles.Add(new RenderTriangle(p0, p3, p2, norm, default, default, default, mat, "fracture", 0, 1f, false));
            }
        }

        // Inner dark bulkhead core + glowing molten outer collar strip
        double rimU = System.Math.Min(0.10, (u1 - u0) * 0.18);
        double rimV = System.Math.Min(0.10, (v1 - v0) * 0.18);
        EmitQuad(u0, u1, v0, v1, "fighter_interior_dark", 0.02);
        EmitQuad(u0, u1, v1 - rimV, v1, "fighter_molten_cap", 0.00);
        EmitQuad(u0, u1, v0, v0 + rimV, "fighter_molten_cap", 0.00);
        EmitQuad(u0, u0 + rimU, v0 + rimV, v1 - rimV, "fighter_molten_cap", 0.00);
        EmitQuad(u1 - rimU, u1, v0 + rimV, v1 - rimV, "fighter_molten_cap", 0.00);
    }

    private static void RecomputeBounds(BuiltScene scene)
    {
        var bounds = BBox.Empty;
        foreach (var tri in scene.Triangles)
        {
            bounds.Expand(tri.P0);
            bounds.Expand(tri.P1);
            bounds.Expand(tri.P2);
        }
        scene.TotalBounds = bounds;
    }
}
