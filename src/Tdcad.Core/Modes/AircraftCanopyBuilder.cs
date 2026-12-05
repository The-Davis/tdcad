using Tdcad.Core.Document;
using Tdcad.Core.Math;

namespace Tdcad.Core.Modes;

public enum CanopyStyle
{
    BubbleMultiSegment,
    FramedStealth,
    TandemTwoSeat
}

public sealed class CanopySpec
{
    public CanopyStyle Style { get; set; } = CanopyStyle.BubbleMultiSegment;
    public Vec3 MountPos { get; set; } = new(0, 2.20, 2.0);
    public Vec3? DroidMountPos { get; set; }

    public double Length { get; set; } = 3.2;
    public double Width { get; set; } = 1.18;
    public double Height { get; set; } = 0.72;
    public int FrameRibCount { get; set; } = 2;
    public bool IncludePilotSeats { get; set; } = true;
    public bool IncludeDroidDome { get; set; } = false;

    public string GlassMaterial { get; set; } = "glass_cyan";
    public string FrameMaterial { get; set; } = "hull_dark";
    public string HullMaterial { get; set; } = "armor_white";
    public string Layer { get; set; } = "cockpit";

    public static CanopySpec FromStyle(CanopyStyle style, Vec3? cockpitMount = null, Vec3? droidMount = null)
    {
        var spec = style switch
        {
            CanopyStyle.FramedStealth => new CanopySpec
            {
                Style = style,
                Length = 3.0,
                Width = 1.08,
                Height = 0.60,
                FrameRibCount = 2,
                IncludePilotSeats = true,
                IncludeDroidDome = droidMount.HasValue
            },
            CanopyStyle.TandemTwoSeat => new CanopySpec
            {
                Style = style,
                Length = 4.6,
                Width = 1.22,
                Height = 0.76,
                FrameRibCount = 3,
                IncludePilotSeats = true,
                IncludeDroidDome = droidMount.HasValue
            },
            _ => new CanopySpec
            {
                Style = CanopyStyle.BubbleMultiSegment,
                Length = 3.3,
                Width = 1.18,
                Height = 0.74,
                FrameRibCount = 1,
                IncludePilotSeats = true,
                IncludeDroidDome = droidMount.HasValue
            }
        };
        if (cockpitMount.HasValue) spec.MountPos = cockpitMount.Value;
        spec.DroidMountPos = droidMount;
        return spec;
    }
}

public static class AircraftCanopyBuilder
{
    public static List<TdcadElement> Build(CanopySpec spec)
    {
        var list = new List<TdcadElement> { new LayerDef { Name = spec.Layer } };
        Vec3 c = spec.MountPos;
        double len = System.Math.Max(1.6, spec.Length);
        double w = System.Math.Max(0.6, spec.Width);
        double h = System.Math.Max(0.35, spec.Height);

        // Sill base rails (port & starboard)
        list.Add(new BoxElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = c + new Vec3(-w * 0.48, 0.04, 0), Size = new Vec3(0.08, 0.10, len * 0.96) });
        list.Add(new BoxElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = c + new Vec3( w * 0.48, 0.04, 0), Size = new Vec3(0.08, 0.10, len * 0.96) });

        // Longitudinal cross-section stations from front (+Z) to rear (-Z)
        int segZ = spec.Style == CanopyStyle.FramedStealth ? 4 : 7;
        int arcPts = spec.Style == CanopyStyle.FramedStealth ? 4 : 6; // arch vertices from left sill over top to right sill

        var rings = new List<Vec3[]>(segZ + 1);
        for (int iz = 0; iz <= segZ; iz++)
        {
            double t = (double)iz / segZ; // 0 = front tip, 1 = aft tip
            double z = c.Z + len * (0.5 - t);

            // Teardrop / fighter canopy longitudinal envelope (peaks around t = 0.36)
            double widthFactor = System.Math.Sin(System.Math.PI * System.Math.Pow(t, 0.78));
            double heightFactor = spec.Style == CanopyStyle.TandemTwoSeat
                ? System.Math.Sin(System.Math.PI * System.Math.Pow(t, 0.85)) * (0.92 + 0.12 * System.Math.Sin(t * System.Math.PI * 2.0))
                : System.Math.Sin(System.Math.PI * System.Math.Pow(t, 0.72));

            if (iz == 0 || iz == segZ)
            {
                widthFactor = 0.08;
                heightFactor = 0.04;
            }

            double rw = w * 0.5 * widthFactor;
            double rh = h * heightFactor;

            var ring = new Vec3[arcPts + 1];
            for (int ia = 0; ia <= arcPts; ia++)
            {
                // Angle from PI (left sill) to 0 (right sill)
                double a = System.Math.PI * (1.0 - (double)ia / arcPts);
                double x = System.Math.Cos(a) * rw;
                double y = c.Y + System.Math.Sin(a) * rh;
                if (spec.Style == CanopyStyle.FramedStealth)
                {
                    // Flatten top crown slightly for crisp faceted stealth glass
                    y = c.Y + System.Math.Min(rh * 0.92, System.Math.Sin(a) * rh * 1.06);
                }
                ring[ia] = new Vec3(c.X + x, y, z);
            }
            rings.Add(ring);
        }

        // Loft multi-segment glass panels
        for (int iz = 0; iz < segZ; iz++)
        {
            var r0 = rings[iz];
            var r1 = rings[iz + 1];
            // Rearmost segment uses armored hull fairing material for realistic fighter spine blend
            string mat = iz == segZ - 1 ? spec.HullMaterial : spec.GlassMaterial;

            for (int ia = 0; ia < arcPts; ia++)
            {
                list.Add(new QuadElement
                {
                    Material = mat,
                    Layer = spec.Layer,
                    P1 = r0[ia],
                    P2 = r1[ia],
                    P3 = r1[ia + 1],
                    P4 = r0[ia + 1]
                });
            }
        }

        // Automatic transverse frame ribs (canopy arches)
        int ribs = System.Math.Clamp(spec.FrameRibCount, 0, 5);
        for (int r = 1; r <= ribs; r++)
        {
            double frac = (double)r / (ribs + 1);
            int ringIdx = System.Math.Clamp((int)System.Math.Round(frac * segZ), 1, segZ - 1);
            var ring = rings[ringIdx];
            for (int ia = 0; ia < arcPts; ia++)
            {
                Vec3 pA = ring[ia];
                Vec3 pB = ring[ia + 1];
                Vec3 mid = (pA + pB) * 0.5;
                Vec3 d = pB - pA;
                double segLen = d.Length;
                if (segLen < 0.02) continue;
                double rotZ = System.Math.Atan2(d.Y, d.X) * 180.0 / System.Math.PI;
                list.Add(new BoxElement
                {
                    Material = spec.FrameMaterial,
                    Layer = spec.Layer,
                    Position = mid + new Vec3(0, 0.015, 0),
                    Size = new Vec3(segLen + 0.03, 0.045, 0.06),
                    RotationDeg = new Vec3(0, 0, rotZ)
                });
            }
        }

        // Optional interior ejection seat(s) & HUD combiner
        if (spec.IncludePilotSeats)
        {
            double[] seatOffsets = spec.Style == CanopyStyle.TandemTwoSeat
                ? [len * 0.16, -len * 0.18]
                : [len * 0.02];
            foreach (double sz in seatOffsets)
            {
                list.Add(new BoxElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = c + new Vec3(0, 0.22, sz - 0.18), Size = new Vec3(0.46, 0.56, 0.12), RotationDeg = new Vec3(-14, 0, 0) }); // Seat back + headrest
                list.Add(new BoxElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = c + new Vec3(0, 0.08, sz + 0.08), Size = new Vec3(0.46, 0.10, 0.42) }); // Seat pan
                list.Add(new BoxElement { Material = "glow_cyan", Layer = spec.Layer, Position = c + new Vec3(0, 0.34, sz + 0.46), Size = new Vec3(0.24, 0.16, 0.02), RotationDeg = new Vec3(32, 0, 0) }); // HUD glass
            }
        }

        // Optional recessed astromech / utility droid dome behind cockpit
        if (spec.IncludeDroidDome)
        {
            Vec3 d = spec.DroidMountPos ?? (c + new Vec3(0, -0.02, -len * 0.58));
            list.Add(new CylElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = d + new Vec3(0, 0.05, 0), Radius = 0.34, Length = 0.14, Segments = 16 });
            list.Add(new CylElement { Material = spec.HullMaterial, Layer = spec.Layer, Position = d + new Vec3(0, 0.22, 0), Radius = 0.28, Length = 0.24, Segments = 16 });
            list.Add(new CylElement { Material = "hull_gray", Layer = spec.Layer, Position = d + new Vec3(0, 0.37, 0), Radius = 0.20, Length = 0.10, Segments = 16 });
            list.Add(new BoxElement { Material = "glow_cyan", Layer = spec.Layer, Position = d + new Vec3(0, 0.26, 0.26), Size = new Vec3(0.11, 0.09, 0.06) });
        }

        return list;
    }

    /// <summary>
    /// Appends Seated Pilot Sight-Line Cone rays (straight-ahead HUD axis, -12°/-15° over-the-nose
    /// landing visibility check, ±60° side-sill vision, and +35° upward dogfight vision) to an overlay.
    /// </summary>
    public static void AppendPilotSightLines(ReferenceOverlayData overlay, Vec3 cockpitMount)
    {
        Vec3 eye = cockpitMount + new Vec3(0, 0.44, 0.05);
        double rayLen = 11.0;

        // Straight-ahead HUD bore sight (bright green)
        overlay.Lines.Add(new OverlayLine(eye, eye + new Vec3(0, 0, rayLen), 0.25f, 1.0f, 0.45f, 0.80f));

        // Over-the-nose landing visibility check (-12 deg & -15 deg pitch down)
        foreach (double pitchDownDeg in new[] { 12.0, 15.0 })
        {
            double rad = pitchDownDeg * System.Math.PI / 180.0;
            Vec3 end = eye + new Vec3(0, -System.Math.Sin(rad) * rayLen, System.Math.Cos(rad) * rayLen);
            overlay.Lines.Add(new OverlayLine(eye, end, 1.0f, 0.85f, 0.20f, 0.78f));
        }

        // Upward dogfight visibility (+35 deg)
        double upRad = 35.0 * System.Math.PI / 180.0;
        overlay.Lines.Add(new OverlayLine(eye, eye + new Vec3(0, System.Math.Sin(upRad) * (rayLen * 0.7), System.Math.Cos(upRad) * (rayLen * 0.7)), 0.35f, 0.92f, 1.0f, 0.55f));

        // Port & Starboard peripheral sight rays over canopy sill (±55 deg yaw, -10 deg down)
        double yawRad = 55.0 * System.Math.PI / 180.0;
        double sideDown = -10.0 * System.Math.PI / 180.0;
        foreach (double s in new[] { -1.0, 1.0 })
        {
            Vec3 dir = new(s * System.Math.Sin(yawRad) * System.Math.Cos(sideDown), System.Math.Sin(sideDown), System.Math.Cos(yawRad) * System.Math.Cos(sideDown));
            overlay.Lines.Add(new OverlayLine(eye, eye + dir * (rayLen * 0.65), 0.25f, 0.95f, 0.55f, 0.55f));
        }
    }
}
