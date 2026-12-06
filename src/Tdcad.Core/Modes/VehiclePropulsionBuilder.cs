using Tdcad.Core.Document;
using Tdcad.Core.Math;

namespace Tdcad.Core.Modes;

public enum VehiclePropulsionType
{
    TrackedWithAxles,
    TrackWheelsAndAxlesOnly,
    WheeledWithAxles,
    SkirtedHover,
    MagLev,
    AntiGravity,
    RepulsorLift
}

public sealed class VehiclePropulsionSpec
{
    public VehiclePropulsionType Type { get; set; } = VehiclePropulsionType.TrackedWithAxles;

    // Shared geometry (auto-adapted to hull mounts when present!)
    public double Length { get; set; } = 6.2;
    public double HalfSpanX { get; set; } = 1.48;
    public double TrackOrTireWidth { get; set; } = 0.62;
    public double WheelRadius { get; set; } = 0.42;
    public double GroundY { get; set; } = 0.0;
    public double HullBellyY { get; set; } = 0.52;

    // Tracked / Wheeled options
    public int RoadWheelsOrAxles { get; set; } = 5;    // Road wheels per side (treads) OR total axles (wheeled)
    public int ReturnRollers { get; set; } = 3;
    public bool IncludeAxles { get; set; } = true;
    public bool IncludeSideSkirtsOrFenders { get; set; } = true;
    public double FrontWheelSteerDeg { get; set; } = 0.0;      // Steering preview for wheeled vehicles
    public double SuspensionArticulation { get; set; } = 0.0;  // Optional uneven terrain bounce preview (m)

    // Tread wrapping options
    public double TrackLinkPitch { get; set; } = 0.28;
    public double TrackThickness { get; set; } = 0.11;
    public double TopRunSag { get; set; } = 0.05;
    public bool UseSubmodelTrackLink { get; set; } = true;

    // Sci-fi Hover / MagLev / AntiGrav / Repulsor options
    public double HoverRideHeight { get; set; } = 0.55;
    public string PrimaryMaterial { get; set; } = "hull_dark";
    public string ArmorMaterial { get; set; } = "hull_gray";
    public string GlowMaterial { get; set; } = "glow_cyan";
    public string Layer { get; set; } = "propulsion";
}

public sealed record TrackWheelCircle(double X, double Z, double Y, double Radius, double Width);

public sealed class TreadWrapOptions
{
    public double TrackWidth { get; set; } = 0.62;
    public double LinkThickness { get; set; } = 0.11;
    public double LinkPitch { get; set; } = 0.28;
    public double TopRunSag { get; set; } = 0.05;
    public bool UseSubmodelLink { get; set; } = true;
    public bool IncludeSideSkirts { get; set; } = false;
    public string TrackMaterial { get; set; } = "hull_dark";
    public string SkirtMaterial { get; set; } = "hull_gray";
    public string Layer { get; set; } = "treads";
}

public sealed record VehicleMobilityReport(
    double BellyClearanceMeters,
    double ApproachAngleDeg,
    double DepartureAngleDeg,
    double BreakoverAngleDeg,
    string Summary);

public static class VehiclePropulsionBuilder
{
    public static (List<TdcadElement> Elements, VehicleMobilityReport Mobility) Build(
        VehiclePropulsionSpec spec,
        Dictionary<string, Vec3> mounts,
        BBox? existingHullBounds = null)
    {
        // Auto-fit span & belly height from hull mounts if available
        double halfSpan = mounts.TryGetValue(VehicleHardpoints.PropulsionRight, out var pr)
            ? System.Math.Max(0.6, System.Math.Abs(pr.X))
            : spec.HalfSpanX;
        double bellyY = mounts.TryGetValue(VehicleHardpoints.PropulsionCenter, out var pc)
            ? pc.Y
            : (existingHullBounds is { IsValid: true } hb ? hb.Min.Y : spec.HullBellyY);
        double length = existingHullBounds is { IsValid: true } hbLen
            ? System.Math.Max(3.0, hbLen.Size.Z * 0.90)
            : spec.Length;

        var effective = new VehiclePropulsionSpec
        {
            Type = spec.Type,
            Length = length,
            HalfSpanX = halfSpan,
            TrackOrTireWidth = spec.TrackOrTireWidth,
            WheelRadius = spec.WheelRadius,
            GroundY = spec.GroundY,
            HullBellyY = bellyY,
            RoadWheelsOrAxles = spec.RoadWheelsOrAxles,
            ReturnRollers = spec.ReturnRollers,
            IncludeAxles = spec.IncludeAxles,
            IncludeSideSkirtsOrFenders = spec.IncludeSideSkirtsOrFenders,
            FrontWheelSteerDeg = spec.FrontWheelSteerDeg,
            SuspensionArticulation = spec.SuspensionArticulation,
            TrackLinkPitch = spec.TrackLinkPitch,
            TrackThickness = spec.TrackThickness,
            TopRunSag = spec.TopRunSag,
            UseSubmodelTrackLink = spec.UseSubmodelTrackLink,
            HoverRideHeight = spec.HoverRideHeight,
            PrimaryMaterial = spec.PrimaryMaterial,
            ArmorMaterial = spec.ArmorMaterial,
            GlowMaterial = spec.GlowMaterial,
            Layer = spec.Layer
        };

        List<TdcadElement> elements = effective.Type switch
        {
            VehiclePropulsionType.TrackWheelsAndAxlesOnly => BuildTrackWheelsAndAxles(effective, out _),
            VehiclePropulsionType.TrackedWithAxles => BuildCompleteTrackedAssembly(effective),
            VehiclePropulsionType.WheeledWithAxles => BuildWheeledWithAxles(effective),
            VehiclePropulsionType.SkirtedHover => BuildSkirtedHover(effective),
            VehiclePropulsionType.MagLev => BuildMagLev(effective),
            VehiclePropulsionType.AntiGravity => BuildAntiGravity(effective),
            VehiclePropulsionType.RepulsorLift => BuildRepulsorLift(effective),
            _ => BuildCompleteTrackedAssembly(effective)
        };

        var mobility = ComputeMobilityReport(effective, existingHullBounds);
        return (elements, mobility);
    }

    // =========================================================================
    // 1. TRACK WHEELS + AXLES & INTELLIGENT CONVEX-HULL TREAD WRAPPING
    // =========================================================================

    public static List<TdcadElement> BuildTrackWheelsAndAxles(VehiclePropulsionSpec spec, out List<TrackWheelCircle> createdWheels)
    {
        var list = new List<TdcadElement> { new LayerDef { Name = spec.Layer } };
        var wheels = new List<TrackWheelCircle>();
        createdWheels = wheels;

        int roadCount = System.Math.Clamp(spec.RoadWheelsOrAxles, 2, 10);
        int returnCount = System.Math.Clamp(spec.ReturnRollers, 0, 5);
        double wRad = System.Math.Max(0.22, spec.WheelRadius);
        double sprocketRad = wRad * 1.12;
        double trackW = System.Math.Max(0.25, spec.TrackOrTireWidth);
        double trackClearance = spec.TrackThickness;

        double zFrontIdler = spec.Length * 0.48;
        double zRearSprocket = -spec.Length * 0.48;
        double roadSpan = spec.Length * 0.72;
        double wheelBaseY = spec.GroundY + trackClearance + wRad;
        double highEndY = System.Math.Max(wheelBaseY + wRad * 0.75, spec.HullBellyY + wRad * 0.55);

        void AddWheelPair(double z, double y, double rad, double width, bool addAxle, string rimMat)
        {
            foreach (double s in new[] { -1.0, 1.0 })
            {
                double x = s * spec.HalfSpanX;
                wheels.Add(new TrackWheelCircle(x, z, y, rad, width));
                list.Add(new CylElement
                {
                    Material = rimMat,
                    Layer = spec.Layer,
                    Position = new Vec3(x, y, z),
                    Radius = rad,
                    Length = width,
                    Segments = 16,
                    RotationDeg = new Vec3(0, 0, 90)
                });
                // Outer hub cap
                list.Add(new CylElement
                {
                    Material = spec.PrimaryMaterial,
                    Layer = spec.Layer,
                    Position = new Vec3(x + s * width * 0.46, y, z),
                    Radius = rad * 0.42,
                    Length = 0.08,
                    Segments = 10,
                    RotationDeg = new Vec3(0, 0, 90)
                });
            }

            if (addAxle && spec.IncludeAxles)
            {
                list.Add(new CylElement
                {
                    Material = spec.PrimaryMaterial,
                    Layer = spec.Layer,
                    Position = new Vec3(0, y, z),
                    Radius = System.Math.Max(0.08, rad * 0.24),
                    Length = spec.HalfSpanX * 2.0,
                    Segments = 10,
                    RotationDeg = new Vec3(0, 0, 90)
                });
            }
        }

        // Front tension idler & rear drive sprocket (raised for realistic tank approach/departure!)
        AddWheelPair(zFrontIdler, highEndY, sprocketRad * 0.96, trackW * 0.88, addAxle: true, spec.ArmorMaterial);
        AddWheelPair(zRearSprocket, highEndY, sprocketRad, trackW * 0.92, addAxle: true, spec.PrimaryMaterial);

        // Bottom road wheels with torsion-bar axles & optional terrain articulation preview
        for (int i = 0; i < roadCount; i++)
        {
            double t = roadCount == 1 ? 0.5 : (double)i / (roadCount - 1);
            double z = -roadSpan * 0.5 + t * roadSpan;
            double bounce = spec.SuspensionArticulation * System.Math.Sin(t * System.Math.PI * 2.0);
            AddWheelPair(z, wheelBaseY + bounce, wRad, trackW * 0.86, addAxle: true, spec.ArmorMaterial);
        }

        // Top return rollers supporting the upper track run
        double rollerRad = wRad * 0.36;
        double rollerY = highEndY + sprocketRad * 0.55 - rollerRad;
        for (int i = 0; i < returnCount; i++)
        {
            double t = (double)(i + 1) / (returnCount + 1);
            double z = zRearSprocket + t * (zFrontIdler - zRearSprocket);
            AddWheelPair(z, rollerY, rollerRad, trackW * 0.70, addAxle: false, spec.PrimaryMaterial);
        }

        return list;
    }

    private static List<TdcadElement> BuildCompleteTrackedAssembly(VehiclePropulsionSpec spec)
    {
        var wheelsAndAxles = BuildTrackWheelsAndAxles(spec, out var wheelCircles);
        var wrapOpts = new TreadWrapOptions
        {
            TrackWidth = spec.TrackOrTireWidth,
            LinkThickness = spec.TrackThickness,
            LinkPitch = spec.TrackLinkPitch,
            TopRunSag = spec.TopRunSag,
            UseSubmodelLink = spec.UseSubmodelTrackLink,
            IncludeSideSkirts = spec.IncludeSideSkirtsOrFenders,
            TrackMaterial = spec.PrimaryMaterial,
            SkirtMaterial = spec.ArmorMaterial,
            Layer = spec.Layer
        };

        var treads = WrapTreadsAroundWheels(wheelCircles, wrapOpts);
        wheelsAndAxles.AddRange(treads);
        return wheelsAndAxles;
    }

    /// <summary>
    /// Detects wheel CYL elements from a TdcadDocument (either from selected lines, or all sideways-oriented
    /// wheel cylinders if nothing is selected).
    /// </summary>
    public static List<TrackWheelCircle> DetectWheelsFromDocument(TdcadDocument doc, IReadOnlySet<int>? selectedLines = null)
    {
        IEnumerable<DocumentLine> candidates;
        if (selectedLines is not null && selectedLines.Count > 0)
        {
            candidates = selectedLines.Order().Select(doc.GetLine).Where(l => l is not null)!;
        }
        else
        {
            candidates = doc.GetMainGeometryLines();
        }

        var wheels = new List<TrackWheelCircle>();
        foreach (var line in candidates)
        {
            if (line.Element is not CylElement cyl) continue;
            // Sideways wheel cylinders are rotated ~±90 deg around Z (axis along X) and aren't tiny long axles
            bool isWheelOriented = System.Math.Abs(System.Math.Abs(cyl.RotationDeg.Z) - 90.0) < 22.0;
            bool isNotAxle = cyl.Length < cyl.Radius * 3.8 && System.Math.Abs(cyl.Position.X) > 0.25;
            if (isWheelOriented && isNotAxle)
            {
                wheels.Add(new TrackWheelCircle(cyl.Position.X, cyl.Position.Z, cyl.Position.Y, cyl.Radius, cyl.Length));
            }
        }
        return wheels;
    }

    /// <summary>
    /// Intelligently wraps segmented tank treads around any arbitrary set of existing wheel circles!
    /// Groups wheels into track lanes by X coordinate, computes the exact outer-rim 2D convex hull
    /// in the (Z, Y) plane, applies optional upper-run catenary sag, and emits aligned track links.
    /// </summary>
    public static List<TdcadElement> WrapTreadsAroundWheels(IReadOnlyList<TrackWheelCircle> wheels, TreadWrapOptions opts)
    {
        var result = new List<TdcadElement>();
        if (wheels.Count < 2) return result;

        // Cluster wheels into independent track lanes by X coordinate (handles L+R tanks, quad-tracks, etc.)
        var lanes = new List<List<TrackWheelCircle>>();
        foreach (var w in wheels.OrderBy(c => c.X))
        {
            var match = lanes.FirstOrDefault(l => System.Math.Abs(l.Average(c => c.X) - w.X) < 0.55);
            if (match is not null) match.Add(w);
            else lanes.Add([w]);
        }

        var validLanes = lanes.Where(l => l.Count >= 2).ToList();
        if (validLanes.Count == 0) return result;

        result.Add(new LayerDef { Name = opts.Layer });

        double linkPitch = System.Math.Max(0.10, opts.LinkPitch);
        double linkThick = System.Math.Max(0.04, opts.LinkThickness);
        double trackW = System.Math.Max(0.20, opts.TrackWidth);
        string linkSubmodelName = "track_link_shoe";

        if (opts.UseSubmodelLink)
        {
            result.Add(new SubmodelBegin { Name = linkSubmodelName });
            result.Add(new BoxElement { Material = opts.TrackMaterial, Layer = opts.Layer, Position = Vec3.Zero, Size = new Vec3(trackW, linkThick * 0.72, linkPitch * 0.86) });
            // Outer grouser tread bar for crisp detail
            result.Add(new BoxElement { Material = opts.TrackMaterial, Layer = opts.Layer, Position = new Vec3(0, linkThick * 0.42, 0), Size = new Vec3(trackW * 0.94, linkThick * 0.30, linkPitch * 0.30) });
            result.Add(new SubmodelEnd());
        }

        foreach (var lane in validLanes)
        {
            double laneX = lane.Average(c => c.X);
            double laneWidth = System.Math.Max(trackW, lane.Max(c => c.Width) * 1.08);
            var hull = ComputeOuterWheelBeltHull(lane, linkThick * 0.5);
            if (hull.Count < 3) continue;

            // Optional top-run catenary sag between high wheels/rollers
            var beltPath = opts.TopRunSag > 0.005 ? ApplyTopRunSag(hull, opts.TopRunSag) : hull;

            // Walk closed perimeter at uniform linkPitch intervals
            int n = beltPath.Count;
            double totalLen = 0;
            for (int i = 0; i < n; i++)
                totalLen += Vec2Dist(beltPath[i], beltPath[(i + 1) % n]);

            int linkCount = System.Math.Max(8, (int)System.Math.Round(totalLen / linkPitch));
            double actualStep = totalLen / linkCount;

            int segIdx = 0;
            double segOffset = 0;
            for (int k = 0; k < linkCount; k++)
            {
                double targetDist = k * actualStep;
                while (segIdx < n)
                {
                    var a = beltPath[segIdx];
                    var b = beltPath[(segIdx + 1) % n];
                    double segLen = Vec2Dist(a, b);
                    if (segOffset + segLen >= targetDist || segIdx == n - 1)
                    {
                        double localT = segLen > 1e-6 ? System.Math.Clamp((targetDist - segOffset) / segLen, 0.0, 1.0) : 0.0;
                        double z = a.X + (b.X - a.X) * localT;
                        double y = a.Y + (b.Y - a.Y) * localT;
                        double dz = b.X - a.X;
                        double dy = b.Y - a.Y;
                        // In right-handed coords, RotationX(deg) maps local +Z (0,0,1) -> (0, sin(deg), cos(deg))
                        double rotX = System.Math.Atan2(dy, dz) * 180.0 / System.Math.PI;

                        if (opts.UseSubmodelLink)
                        {
                            result.Add(new RefElement
                            {
                                Target = $"#{linkSubmodelName}",
                                Layer = opts.Layer,
                                Position = new Vec3(laneX, y, z),
                                RotationDeg = new Vec3(rotX, 0, 0)
                            });
                        }
                        else
                        {
                            result.Add(new BoxElement
                            {
                                Material = opts.TrackMaterial,
                                Layer = opts.Layer,
                                Position = new Vec3(laneX, y, z),
                                Size = new Vec3(laneWidth, linkThick, actualStep * 0.88),
                                RotationDeg = new Vec3(rotX, 0, 0)
                            });
                        }
                        break;
                    }
                    segOffset += segLen;
                    segIdx++;
                }
            }

            // Optional armored ballistic side skirts shielding upper run
            if (opts.IncludeSideSkirts)
            {
                double minZ = beltPath.Min(p => p.X);
                double maxZ = beltPath.Max(p => p.X);
                double maxY = beltPath.Max(p => p.Y);
                double minY = beltPath.Min(p => p.Y);
                double skirtH = (maxY - minY) * 0.56;
                double sideSign = laneX >= 0 ? 1.0 : -1.0;
                result.Add(new BoxElement
                {
                    Material = opts.SkirtMaterial,
                    Layer = opts.Layer,
                    Position = new Vec3(laneX + sideSign * (laneWidth * 0.56), maxY - skirtH * 0.45, (minZ + maxZ) * 0.5),
                    Size = new Vec3(0.10, skirtH, (maxZ - minZ) * 0.98)
                });
            }
        }

        return result;
    }

    /// <summary>
    /// Samples each wheel's outer rim (radius + pad) in 2D (Z, Y) and returns the CCW convex hull.
    /// </summary>
    private static List<Vec2> ComputeOuterWheelBeltHull(List<TrackWheelCircle> lane, double radialOffset)
    {
        const int rimSamples = 20;
        var pts = new List<Vec2>(lane.Count * rimSamples);
        foreach (var w in lane)
        {
            double r = w.Radius + radialOffset;
            for (int i = 0; i < rimSamples; i++)
            {
                double ang = 2.0 * System.Math.PI * i / rimSamples;
                pts.Add(new Vec2(w.Z + System.Math.Cos(ang) * r, w.Y + System.Math.Sin(ang) * r));
            }
        }

        pts.Sort((a, b) =>
        {
            int cmp = a.X.CompareTo(b.X);
            return cmp != 0 ? cmp : a.Y.CompareTo(b.Y);
        });

        var lower = new List<Vec2>();
        foreach (var p in pts)
        {
            while (lower.Count >= 2 && Cross2(lower[^2], lower[^1], p) <= 1e-9)
                lower.RemoveAt(lower.Count - 1);
            lower.Add(p);
        }

        var upper = new List<Vec2>();
        for (int i = pts.Count - 1; i >= 0; i--)
        {
            var p = pts[i];
            while (upper.Count >= 2 && Cross2(upper[^2], upper[^1], p) <= 1e-9)
                upper.RemoveAt(upper.Count - 1);
            upper.Add(p);
        }

        lower.RemoveAt(lower.Count - 1);
        upper.RemoveAt(upper.Count - 1);
        lower.AddRange(upper);
        return lower;
    }

    private static List<Vec2> ApplyTopRunSag(List<Vec2> hull, double sagAmount)
    {
        double avgY = hull.Average(p => p.Y);
        var result = new List<Vec2>(hull.Count + 12);
        int n = hull.Count;

        for (int i = 0; i < n; i++)
        {
            var a = hull[i];
            var b = hull[(i + 1) % n];
            result.Add(a);

            double segLen = Vec2Dist(a, b);
            // Long nearly-horizontal segments along the upper run get subtle downward catenary sag
            if (segLen > 0.75 && a.Y > avgY && b.Y > avgY && System.Math.Abs(b.Y - a.Y) < segLen * 0.30)
            {
                int sub = 4;
                for (int s = 1; s < sub; s++)
                {
                    double t = (double)s / sub;
                    double drop = 4.0 * t * (1.0 - t) * sagAmount;
                    result.Add(new Vec2(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t - drop));
                }
            }
        }
        return result;
    }

    // =========================================================================
    // 2. WHEELED RUNNING GEAR WITH AXLES, SUSPENSION & FENDERS
    // =========================================================================

    private static List<TdcadElement> BuildWheeledWithAxles(VehiclePropulsionSpec spec)
    {
        var list = new List<TdcadElement> { new LayerDef { Name = spec.Layer } };
        int axles = System.Math.Clamp(spec.RoadWheelsOrAxles, 2, 6);
        double rad = System.Math.Max(0.28, spec.WheelRadius * 1.35);
        double w = System.Math.Max(0.24, spec.TrackOrTireWidth * 0.72);
        double wheelbase = spec.Length * 0.76;

        for (int i = 0; i < axles; i++)
        {
            double t = axles == 1 ? 0.5 : (double)i / (axles - 1);
            double z = -wheelbase * 0.5 + t * wheelbase;
            double bounce = spec.SuspensionArticulation * System.Math.Sin(t * System.Math.PI * 2.0);
            double wy = spec.GroundY + rad + bounce;
            // Front axle steers by FrontWheelSteerDeg (and rear axle counter-steers slightly on 8x8+)
            double steerY = i == axles - 1 ? spec.FrontWheelSteerDeg : (axles >= 4 && i == 0 ? -spec.FrontWheelSteerDeg * 0.45 : 0.0);

            foreach (double s in new[] { -1.0, 1.0 })
            {
                double x = s * spec.HalfSpanX;
                // Heavy armored tire + inner wheel rim + hubcap
                list.Add(new CylElement { Material = spec.PrimaryMaterial, Layer = spec.Layer, Position = new Vec3(x, wy, z), Radius = rad, Length = w, Segments = 20, RotationDeg = new Vec3(0, steerY, 90) });
                list.Add(new CylElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(x + s * 0.03, wy, z), Radius = rad * 0.54, Length = w * 0.96, Segments = 14, RotationDeg = new Vec3(0, steerY, 90) });
                // Coil-over shock strut connecting axle hub up to hull
                double strutTop = System.Math.Max(wy + 0.35, spec.HullBellyY + 0.35);
                list.Add(new CylElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(x - s * w * 0.62, (wy + strutTop) * 0.5, z), Radius = 0.075, Length = strutTop - wy, Segments = 10 });

                if (spec.IncludeSideSkirtsOrFenders)
                {
                    list.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(x, wy + rad + 0.14, z), Size = new Vec3(w * 1.15, 0.08, rad * 2.15) });
                }
            }

            if (spec.IncludeAxles)
            {
                // Transverse solid axle + central differential housing
                list.Add(new CylElement { Material = spec.PrimaryMaterial, Layer = spec.Layer, Position = new Vec3(0, wy, z), Radius = System.Math.Max(0.09, rad * 0.20), Length = spec.HalfSpanX * 2.0, Segments = 10, RotationDeg = new Vec3(0, 0, 90) });
                list.Add(new BoxElement { Material = spec.PrimaryMaterial, Layer = spec.Layer, Position = new Vec3(0, wy, z), Size = new Vec3(0.42, rad * 0.55, 0.42) });
            }
        }
        return list;
    }

    // =========================================================================
    // 3. SKIRTED HOVER VEHICLE (Air-Cushion Plenum, Flex Skirt & Shrouded Fans)
    // =========================================================================

    private static List<TdcadElement> BuildSkirtedHover(VehiclePropulsionSpec spec)
    {
        var list = new List<TdcadElement> { new LayerDef { Name = spec.Layer } };
        double fullW = spec.HalfSpanX * 2.0 + spec.TrackOrTireWidth * 0.85;
        double fullL = spec.Length * 1.04;
        double skirtH = System.Math.Max(0.45, spec.HullBellyY - spec.GroundY + 0.12);
        double skirtY = spec.GroundY + skirtH * 0.5;
        double wallT = 0.34;

        // Segmented rubber/armored flex skirt perimeter (port, starboard, bow, stern)
        list.Add(new BoxElement { Material = spec.PrimaryMaterial, Layer = spec.Layer, Position = new Vec3(-fullW * 0.5 + wallT * 0.5, skirtY, 0), Size = new Vec3(wallT, skirtH, fullL - wallT * 2) });
        list.Add(new BoxElement { Material = spec.PrimaryMaterial, Layer = spec.Layer, Position = new Vec3( fullW * 0.5 - wallT * 0.5, skirtY, 0), Size = new Vec3(wallT, skirtH, fullL - wallT * 2) });
        list.Add(new WedgeElement { Material = spec.PrimaryMaterial, Layer = spec.Layer, Position = new Vec3(0, skirtY, fullL * 0.5 - wallT * 0.4), Size = new Vec3(fullW, skirtH, wallT * 1.6) });
        list.Add(new BoxElement { Material = spec.PrimaryMaterial, Layer = spec.Layer, Position = new Vec3(0, skirtY, -fullL * 0.5 + wallT * 0.5), Size = new Vec3(fullW, skirtH, wallT) });

        // Armored upper bumper rail above flex skirt
        list.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(0, spec.GroundY + skirtH + 0.06, 0), Size = new Vec3(fullW * 1.03, 0.14, fullL * 1.01) });

        // Ventral recessed air-cushion lift plenum + glowing pressure ring
        list.Add(new BoxElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = new Vec3(0, spec.GroundY + 0.05, 0), Size = new Vec3(fullW - wallT * 2.4, 0.06, fullL - wallT * 2.4) });

        // Twin stern shrouded propulsion thrust fans!
        double fanRad = System.Math.Clamp(fullW * 0.20, 0.45, 0.95);
        double fanY = spec.HullBellyY + fanRad + 0.35;
        double fanZ = -fullL * 0.48;
        foreach (double s in new[] { -1.0, 1.0 })
        {
            double fx = s * (fullW * 0.28);
            list.Add(new CylElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(fx, fanY, fanZ), Radius = fanRad, Length = 0.55, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
            list.Add(new CylElement { Material = spec.PrimaryMaterial, Layer = spec.Layer, Position = new Vec3(fx, fanY, fanZ - 0.05), Radius = fanRad * 0.80, Length = 0.42, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
            list.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(fx, fanY - fanRad * 0.72, fanZ), Size = new Vec3(0.24, fanRad * 0.95, 0.42) }); // Pylon strut
        }
        return list;
    }

    // =========================================================================
    // 4. MAG-LEV (Superconducting Levitation Skis & Linear Induction Coils)
    // =========================================================================

    private static List<TdcadElement> BuildMagLev(VehiclePropulsionSpec spec)
    {
        var list = new List<TdcadElement> { new LayerDef { Name = spec.Layer } };
        double railLen = spec.Length * 0.96;
        double railW = System.Math.Max(0.32, spec.TrackOrTireWidth * 0.75);
        double railH = 0.28;
        double hoverY = spec.GroundY + System.Math.Max(0.28, spec.HoverRideHeight * 0.65);

        foreach (double s in new[] { -1.0, 1.0 })
        {
            double x = s * spec.HalfSpanX;
            // Superconducting rail beam + upturned forward ski tip
            list.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(x, hoverY, 0), Size = new Vec3(railW, railH, railLen) });
            list.Add(new WedgeElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(x, hoverY + 0.08, railLen * 0.5 + 0.35), Size = new Vec3(railW, railH * 1.2, 0.75), RotationDeg = new Vec3(180, 180, 0) });
            // Glowing superconducting magnetic induction strip along underside
            list.Add(new BoxElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = new Vec3(x, hoverY - railH * 0.54, 0), Size = new Vec3(railW * 0.68, 0.06, railLen * 0.92) });
            // Struts tying mag-lev rail up to hull belly
            foreach (double zf in new[] { -0.34, 0.0, 0.34 })
            {
                double strutH = System.Math.Max(0.18, spec.HullBellyY - hoverY);
                list.Add(new BoxElement { Material = spec.PrimaryMaterial, Layer = spec.Layer, Position = new Vec3(x, hoverY + strutH * 0.5, railLen * zf), Size = new Vec3(railW * 0.60, strutH, 0.36) });
            }
        }

        // Transverse mag-lev stabilizer crossbars
        foreach (double zf in new[] { -0.30, 0.30 })
            list.Add(new BoxElement { Material = spec.PrimaryMaterial, Layer = spec.Layer, Position = new Vec3(0, hoverY + 0.14, railLen * zf), Size = new Vec3(spec.HalfSpanX * 2.0, 0.16, 0.26) });

        return list;
    }

    // =========================================================================
    // 5. ANTIGRAVITY (Armored Gravitic Field Projector Pods & Core Rings)
    // =========================================================================

    private static List<TdcadElement> BuildAntiGravity(VehiclePropulsionSpec spec)
    {
        var list = new List<TdcadElement> { new LayerDef { Name = spec.Layer } };
        double podY = System.Math.Max(spec.GroundY + spec.HoverRideHeight, spec.HullBellyY - 0.10);
        double podRad = System.Math.Clamp(spec.TrackOrTireWidth * 0.92, 0.42, 0.85);
        double zOff = spec.Length * 0.34;

        // 4 corner heavy armored gravitic projector pods (+ optional center core)
        foreach (double sx in new[] { -1.0, 1.0 })
        {
            foreach (double sz in new[] { -1.0, 1.0 })
            {
                Vec3 pos = new(sx * spec.HalfSpanX, podY, sz * zOff);
                // Outer armored grav-pod nacelle
                list.Add(new CylElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = pos + new Vec3(0, 0.12, 0), Radius = podRad, Length = 0.38, Segments = 16 });
                // Recessed dark field ring
                list.Add(new CylElement { Material = spec.PrimaryMaterial, Layer = spec.Layer, Position = pos - new Vec3(0, 0.08, 0), Radius = podRad * 0.84, Length = 0.16, Segments = 16 });
                // Glowing antigravity core emitter
                list.Add(new CylElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = pos - new Vec3(0, 0.16, 0), Radius = podRad * 0.62, Length = 0.08, Segments = 16 });
                // Support arm into hull
                list.Add(new BoxElement { Material = spec.PrimaryMaterial, Layer = spec.Layer, Position = new Vec3(sx * spec.HalfSpanX * 0.62, podY + 0.24, sz * zOff), Size = new Vec3(spec.HalfSpanX * 0.72, 0.20, 0.45) });
            }
        }
        return list;
    }

    // =========================================================================
    // 6. REPULSOR LIFT (Underslung Repulsor Emitter Pads & Angled Vanes)
    // =========================================================================

    private static List<TdcadElement> BuildRepulsorLift(VehiclePropulsionSpec spec)
    {
        var list = new List<TdcadElement> { new LayerDef { Name = spec.Layer } };
        double padY = System.Math.Max(spec.GroundY + spec.HoverRideHeight * 0.85, spec.HullBellyY - 0.06);
        double padW = spec.HalfSpanX * 1.45;

        // Forward & aft wide ventral repulsorlift emitter plates
        foreach (double sz in new[] { -0.28, 0.28 })
        {
            double z = spec.Length * sz;
            list.Add(new BoxElement { Material = spec.PrimaryMaterial, Layer = spec.Layer, Position = new Vec3(0, padY, z), Size = new Vec3(padW, 0.14, spec.Length * 0.32) });
            list.Add(new BoxElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = new Vec3(0, padY - 0.08, z), Size = new Vec3(padW * 0.78, 0.05, spec.Length * 0.22) });
        }

        // Angled flanking repulsorlift stabilizer vanes (Star Wars AAT / speeder silhouette)
        foreach (double s in new[] { -1.0, 1.0 })
        {
            list.Add(new WedgeElement
            {
                Material = spec.ArmorMaterial,
                Layer = spec.Layer,
                Position = new Vec3(s * (spec.HalfSpanX + 0.16), padY + 0.12, 0),
                Size = new Vec3(0.45, 0.28, spec.Length * 0.78),
                RotationDeg = new Vec3(0, 0, -s * 22)
            });
            list.Add(new BoxElement
            {
                Material = spec.GlowMaterial,
                Layer = spec.Layer,
                Position = new Vec3(s * (spec.HalfSpanX + 0.12), padY - 0.04, 0),
                Size = new Vec3(0.20, 0.04, spec.Length * 0.62),
                RotationDeg = new Vec3(0, 0, -s * 22)
            });
        }

        // Twin rear directional repulsor thruster nozzles
        foreach (double s in new[] { -1.0, 1.0 })
        {
            list.Add(new CylElement { Material = spec.PrimaryMaterial, Layer = spec.Layer, Position = new Vec3(s * spec.HalfSpanX * 0.55, padY + 0.32, -spec.Length * 0.50), Radius = 0.32, Length = 0.75, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
            list.Add(new CylElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = new Vec3(s * spec.HalfSpanX * 0.55, padY + 0.32, -spec.Length * 0.55), Radius = 0.22, Length = 0.12, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        }

        return list;
    }

    public static VehicleMobilityReport ComputeMobilityReport(VehiclePropulsionSpec spec, BBox? hullBounds)
    {
        double clearance = System.Math.Max(0.05, spec.HullBellyY - spec.GroundY);
        double wheelbase = spec.Length * 0.72;
        double overhang = System.Math.Max(0.25, (spec.Length - wheelbase) * 0.5);
        double approach = System.Math.Atan2(clearance + 0.25, overhang) * 180.0 / System.Math.PI;
        double departure = System.Math.Atan2(clearance + 0.20, overhang) * 180.0 / System.Math.PI;
        double breakover = 2.0 * System.Math.Atan2(clearance, wheelbase * 0.5) * 180.0 / System.Math.PI;

        string modeLabel = spec.Type switch
        {
            VehiclePropulsionType.SkirtedHover => "Hover Cushion",
            VehiclePropulsionType.MagLev => "Mag-Lev",
            VehiclePropulsionType.AntiGravity => "Anti-Gravity",
            VehiclePropulsionType.RepulsorLift => "Repulsorlift",
            VehiclePropulsionType.WheeledWithAxles => $"{spec.RoadWheelsOrAxles * 2}x{spec.RoadWheelsOrAxles * 2} Wheeled",
            _ => "Tracked"
        };

        string summary = $"{modeLabel} | Belly Clearance: {clearance:0.00} m | Approach: {approach:0.#}° | Departure: {departure:0.#}° | Breakover: {breakover:0.#}°";
        return new VehicleMobilityReport(clearance, approach, departure, breakover, summary);
    }

    private static double Cross2(Vec2 o, Vec2 a, Vec2 b) =>
        (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);

    private static double Vec2Dist(Vec2 a, Vec2 b) =>
        System.Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
}
