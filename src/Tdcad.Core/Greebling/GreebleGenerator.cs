using Tdcad.Core.Document;
using Tdcad.Core.Math;

namespace Tdcad.Core.Greebling;

public static class GreebleGenerator
{
    /// <summary>
    /// Deterministically expands a GreebleElement into concrete BOX/CYL primitives in its local space (centered at origin, growing along +Y).
    /// Can be rendered directly by SceneBuilder OR baked into editable text lines in the document.
    /// </summary>
    public static List<GeometryElement> ExpandLocal(GreebleElement g)
    {
        var list = new List<GeometryElement>();
        var rng = new Random(g.Seed);
        double sx = System.Math.Max(0.1, g.Size.X);
        double sz = System.Math.Max(0.1, g.Size.Z);
        double baseH = System.Math.Max(0.02, g.Height);
        int density = System.Math.Clamp(g.Density, 1, 24);
        string mainMat = g.Material;
        string accentMat = string.IsNullOrWhiteSpace(g.AccentMaterial) ? "hull_dark" : g.AccentMaterial;

        switch (g.Style)
        {
            case GreebleStyle.Panels:
            {
                int nx = System.Math.Max(1, density);
                int nz = System.Math.Max(1, (int)System.Math.Round(density * (sz / sx)));
                double cellX = sx / nx;
                double cellZ = sz / nz;
                double gap = System.Math.Min(cellX, cellZ) * 0.08;

                // Recursive-style binary subdivision per cell for authentic sci-fi plating
                for (int ix = 0; ix < nx; ix++)
                {
                    for (int iz = 0; iz < nz; iz++)
                    {
                        double x0 = -sx * 0.5 + ix * cellX;
                        double z0 = -sz * 0.5 + iz * cellZ;
                        EmitPanelSubdivision(list, rng, x0, z0, cellX, cellZ, gap, baseH, mainMat, accentMat, g.Layer, 0);
                    }
                }
                break;
            }

            case GreebleStyle.Ribs:
            {
                int count = System.Math.Max(2, density * 2);
                double pitch = sx / count;
                double ribW = pitch * 0.42;
                // Backing spine
                list.Add(new BoxElement
                {
                    Material = accentMat,
                    Layer = g.Layer,
                    Position = new Vec3(0, baseH * 0.25, 0),
                    Size = new Vec3(sx * 0.96, baseH * 0.5, sz * 0.22)
                });
                for (int i = 0; i < count; i++)
                {
                    double cx = -sx * 0.5 + (i + 0.5) * pitch;
                    double h = baseH * (0.75 + rng.NextDouble() * 0.5);
                    list.Add(new BoxElement
                    {
                        Material = i % 4 == 0 ? accentMat : mainMat,
                        Layer = g.Layer,
                        Position = new Vec3(cx, h * 0.5, 0),
                        Size = new Vec3(ribW, h, sz * 0.92)
                    });
                }
                break;
            }

            case GreebleStyle.Vents:
            {
                // Outer frame
                double frame = System.Math.Min(sx, sz) * 0.09;
                double frameH = baseH;
                list.Add(new BoxElement { Material = accentMat, Layer = g.Layer, Position = new Vec3(0, frameH * 0.5, -sz * 0.5 + frame * 0.5), Size = new Vec3(sx, frameH, frame) });
                list.Add(new BoxElement { Material = accentMat, Layer = g.Layer, Position = new Vec3(0, frameH * 0.5, sz * 0.5 - frame * 0.5), Size = new Vec3(sx, frameH, frame) });
                list.Add(new BoxElement { Material = accentMat, Layer = g.Layer, Position = new Vec3(-sx * 0.5 + frame * 0.5, frameH * 0.5, 0), Size = new Vec3(frame, frameH, sz - frame * 2) });
                list.Add(new BoxElement { Material = accentMat, Layer = g.Layer, Position = new Vec3(sx * 0.5 - frame * 0.5, frameH * 0.5, 0), Size = new Vec3(frame, frameH, sz - frame * 2) });
                // Dark recess floor
                list.Add(new BoxElement { Material = "hull_dark", Layer = g.Layer, Position = new Vec3(0, baseH * 0.15, 0), Size = new Vec3(sx - frame * 1.8, baseH * 0.3, sz - frame * 1.8) });

                // Angled louver slats
                int slats = System.Math.Max(3, density * 2);
                double innerZ = sz - frame * 2.2;
                double stepZ = innerZ / slats;
                for (int i = 0; i < slats; i++)
                {
                    double cz = -innerZ * 0.5 + (i + 0.5) * stepZ;
                    list.Add(new BoxElement
                    {
                        Material = mainMat,
                        Layer = g.Layer,
                        Position = new Vec3(0, baseH * 0.55, cz),
                        Size = new Vec3(sx - frame * 2.1, baseH * 0.18, stepZ * 0.72),
                        RotationDeg = new Vec3(28, 0, 0)
                    });
                }
                break;
            }

            case GreebleStyle.Scatter:
            {
                int nx = System.Math.Max(2, density);
                int nz = System.Math.Max(2, (int)System.Math.Round(density * (sz / sx)));
                double cellX = sx / nx;
                double cellZ = sz / nz;

                for (int ix = 0; ix < nx; ix++)
                {
                    for (int iz = 0; iz < nz; iz++)
                    {
                        if (rng.NextDouble() < 0.14) continue; // leave occasional breathing room
                        double cx = -sx * 0.5 + (ix + 0.5) * cellX + (rng.NextDouble() - 0.5) * cellX * 0.18;
                        double cz = -sz * 0.5 + (iz + 0.5) * cellZ + (rng.NextDouble() - 0.5) * cellZ * 0.18;
                        double w = cellX * (0.45 + rng.NextDouble() * 0.42);
                        double d = cellZ * (0.45 + rng.NextDouble() * 0.42);
                        double h = baseH * (0.4 + rng.NextDouble() * 1.25);

                        int kind = rng.Next(4);
                        string mat = rng.NextDouble() < 0.25 ? accentMat : mainMat;

                        if (kind == 0)
                        {
                            // Stepped tech block
                            list.Add(new BoxElement { Material = mat, Layer = g.Layer, Position = new Vec3(cx, h * 0.5, cz), Size = new Vec3(w, h, d) });
                            if (rng.NextDouble() < 0.5)
                            {
                                list.Add(new BoxElement
                                {
                                    Material = accentMat,
                                    Layer = g.Layer,
                                    Position = new Vec3(cx, h + h * 0.2, cz),
                                    Size = new Vec3(w * 0.55, h * 0.4, d * 0.55)
                                });
                            }
                        }
                        else if (kind == 1)
                        {
                            // Cylindrical canister / turret base
                            double rad = System.Math.Min(w, d) * 0.42;
                            list.Add(new CylElement
                            {
                                Material = mat,
                                Layer = g.Layer,
                                Position = new Vec3(cx, h * 0.5, cz),
                                Radius = rad,
                                Length = h,
                                Segments = 12
                            });
                        }
                        else if (kind == 2)
                        {
                            // Sloped armor cowling (wedge)
                            int rotY = rng.Next(4) * 90;
                            list.Add(new WedgeElement
                            {
                                Material = mat,
                                Layer = g.Layer,
                                Position = new Vec3(cx, h * 0.45, cz),
                                Size = new Vec3(w, h * 0.9, d),
                                RotationDeg = new Vec3(0, rotY, 0)
                            });
                        }
                        else
                        {
                            // Horizontal pipe segment
                            bool alongX = rng.Next(2) == 0;
                            double r = System.Math.Min(baseH * 0.35, System.Math.Min(cellX, cellZ) * 0.18);
                            list.Add(new CylElement
                            {
                                Material = accentMat,
                                Layer = g.Layer,
                                Position = new Vec3(cx, r * 1.15, cz),
                                Radius = r,
                                Length = alongX ? w : d,
                                Segments = 10,
                                RotationDeg = alongX ? new Vec3(0, 0, 90) : new Vec3(90, 0, 0)
                            });
                        }
                    }
                }
                break;
            }
        }

        return list;
    }

    private static void EmitPanelSubdivision(
        List<GeometryElement> list, Random rng,
        double x, double z, double w, double d, double gap, double baseH,
        string mainMat, string accentMat, string layer, int depth)
    {
        if (depth < 2 && (w > gap * 6 || d > gap * 6) && rng.NextDouble() < 0.65)
        {
            bool splitX = w >= d;
            double frac = 0.35 + rng.NextDouble() * 0.3;
            if (splitX)
            {
                double w1 = w * frac;
                EmitPanelSubdivision(list, rng, x, z, w1, d, gap, baseH, mainMat, accentMat, layer, depth + 1);
                EmitPanelSubdivision(list, rng, x + w1, z, w - w1, d, gap, baseH, mainMat, accentMat, layer, depth + 1);
            }
            else
            {
                double d1 = d * frac;
                EmitPanelSubdivision(list, rng, x, z, w, d1, gap, baseH, mainMat, accentMat, layer, depth + 1);
                EmitPanelSubdivision(list, rng, x, z + d1, w, d - d1, gap, baseH, mainMat, accentMat, layer, depth + 1);
            }
            return;
        }

        double pw = System.Math.Max(0.02, w - gap);
        double pd = System.Math.Max(0.02, d - gap);
        double ph = baseH * (0.45 + rng.NextDouble() * 0.9);
        string mat = rng.NextDouble() < 0.18 ? accentMat : mainMat;

        list.Add(new BoxElement
        {
            Material = mat,
            Layer = layer,
            Position = new Vec3(x + w * 0.5, ph * 0.5, z + d * 0.5),
            Size = new Vec3(pw, ph, pd)
        });
    }

    /// <summary>
    /// Converts a GreebleElement into explicit world-space GeometryElement instances ready to be written as editable lines.
    /// </summary>
    public static List<GeometryElement> BakeToWorldElements(GreebleElement g)
    {
        var local = ExpandLocal(g);
        var xform = Mat4.FromTRS(g.Position, g.RotationDeg, Vec3.One);
        var result = new List<GeometryElement>(local.Count);

        foreach (var el in local)
        {
            switch (el)
            {
                case BoxElement b:
                {
                    var m = xform * Mat4.FromTRS(b.Position, b.RotationDeg, Vec3.One);
                    result.Add(new BoxElement
                    {
                        Material = b.Material,
                        Layer = g.Layer,
                        Position = xform.TransformPoint(b.Position),
                        Size = b.Size,
                        RotationDeg = m.ExtractEulerDeg()
                    });
                    break;
                }
                case WedgeElement w:
                {
                    var m = xform * Mat4.FromTRS(w.Position, w.RotationDeg, Vec3.One);
                    result.Add(new WedgeElement
                    {
                        Material = w.Material,
                        Layer = g.Layer,
                        Position = xform.TransformPoint(w.Position),
                        Size = w.Size,
                        RotationDeg = m.ExtractEulerDeg()
                    });
                    break;
                }
                case CylElement c:
                {
                    var m = xform * Mat4.FromTRS(c.Position, c.RotationDeg, Vec3.One);
                    result.Add(new CylElement
                    {
                        Material = c.Material,
                        Layer = g.Layer,
                        Position = xform.TransformPoint(c.Position),
                        Radius = c.Radius,
                        Length = c.Length,
                        Segments = c.Segments,
                        RotationDeg = m.ExtractEulerDeg()
                    });
                    break;
                }
            }
        }
        return result;
    }

    /// <summary>
    /// Generates a segmented sci-fi conduit/pipe run connecting waypoints with elbow joints.
    /// </summary>
    public static List<GeometryElement> BuildPipeRun(IReadOnlyList<Vec3> waypoints, double radius, string material, string layer = "default")
    {
        var result = new List<GeometryElement>();
        if (waypoints.Count < 2) return result;

        for (int i = 0; i < waypoints.Count - 1; i++)
        {
            Vec3 a = waypoints[i];
            Vec3 b = waypoints[i + 1];
            Vec3 delta = b - a;
            double len = delta.Length;
            if (len < 1e-4) continue;

            Vec3 mid = (a + b) * 0.5;
            Vec3 dir = delta / len;

            // Default cylinder axis is +Y. Build basis aligning +Y with dir.
            Vec3 refVec = System.Math.Abs(dir.Y) < 0.9 ? Vec3.UnitY : Vec3.UnitX;
            Vec3 right = Vec3.Cross(refVec, dir).Normalized();
            Vec3 forward = Vec3.Cross(dir, right).Normalized();
            var basis = Mat4.FromBasis(mid, right, dir, forward);

            result.Add(new CylElement
            {
                Material = material,
                Layer = layer,
                Position = mid,
                Radius = radius,
                Length = len,
                Segments = 14,
                RotationDeg = basis.ExtractEulerDeg()
            });

            // Flange / elbow collar at intermediate joints
            if (i > 0)
            {
                result.Add(new BoxElement
                {
                    Material = material,
                    Layer = layer,
                    Position = a,
                    Size = new Vec3(radius * 2.4, radius * 2.4, radius * 2.4)
                });
            }
        }
        return result;
    }
}
