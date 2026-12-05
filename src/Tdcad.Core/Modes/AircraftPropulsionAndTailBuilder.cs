using Tdcad.Core.Document;
using Tdcad.Core.Math;

namespace Tdcad.Core.Modes;

public enum IntakeStyle
{
    DiverterlessSupersonic,
    CaretStealth,
    BoxRam
}

public enum IntakePlacement
{
    SideFlanks,
    VentralBelly,
    DorsalSpine
}

public enum NozzleStyle
{
    CircularVectoring,
    Stealth2DPaddles
}

public enum EngineMountLayout
{
    TwinPair,
    SingleCenter,
    QuadBank
}

public enum TailStyle
{
    TwinCant,
    VTail,
    HTail,
    SingleCenterFin
}

public sealed class IntakeSpec
{
    public IntakeStyle Style { get; set; } = IntakeStyle.CaretStealth;
    public IntakePlacement Placement { get; set; } = IntakePlacement.SideFlanks;
    public double Length { get; set; } = 3.2;
    public double Width { get; set; } = 0.78;
    public double Height { get; set; } = 0.72;
    public string HullMaterial { get; set; } = "hull_gray";
    public string LipMaterial { get; set; } = "hull_dark";
    public string Layer { get; set; } = "intakes";
}

public sealed class NozzleSpec
{
    public NozzleStyle Style { get; set; } = NozzleStyle.CircularVectoring;
    public EngineMountLayout Layout { get; set; } = EngineMountLayout.TwinPair;
    public double Radius { get; set; } = 0.48;
    public double Length { get; set; } = 1.65;
    public double VectorPitchDeg { get; set; } = 0.0; // -20..+20 deg thrust vectoring!
    public bool IncludeAfterburnerPlume { get; set; } = true;
    public string CasingMaterial { get; set; } = "hull_dark";
    public string GlowMaterial { get; set; } = "glow_cyan";
    public string Layer { get; set; } = "engines";
}

public sealed class TailSpec
{
    public TailStyle Style { get; set; } = TailStyle.TwinCant;
    public double FinHeight { get; set; } = 2.2;
    public double FinRootChord { get; set; } = 3.0;
    public double CantDeg { get; set; } = 22.0;
    public bool IncludeHorizStabilators { get; set; } = true;
    public bool IncludeCanards { get; set; } = false;
    public bool IncludeVentralStrakes { get; set; } = false;
    public string MainMaterial { get; set; } = "hull_gray";
    public string AccentMaterial { get; set; } = "accent_orange";
    public string Layer { get; set; } = "tail";
}

public static class AircraftPropulsionAndTailBuilder
{
    public static List<TdcadElement> BuildIntakes(IntakeSpec spec, Dictionary<string, Vec3> mounts)
    {
        var list = new List<TdcadElement> { new LayerDef { Name = spec.Layer } };
        double len = System.Math.Max(1.0, spec.Length);
        double w = System.Math.Max(0.3, spec.Width);
        double h = System.Math.Max(0.3, spec.Height);

        if (spec.Placement == IntakePlacement.SideFlanks)
        {
            Vec3 rightPos = mounts.TryGetValue(AircraftHardpoints.IntakeRight, out var r) ? r : new Vec3(1.45, 1.42, 2.2);
            foreach (double s in new[] { -1.0, 1.0 })
            {
                Vec3 pos = new(s * (System.Math.Abs(rightPos.X) + w * 0.35), rightPos.Y, rightPos.Z - len * 0.35);
                EmitSingleIntake(list, pos, s, len, w, h, spec);
            }
        }
        else if (spec.Placement == IntakePlacement.VentralBelly)
        {
            Vec3 basePos = mounts.TryGetValue(AircraftHardpoints.PylonCenter, out var p)
                ? new Vec3(0, p.Y - h * 0.42, p.Z + 1.8)
                : new Vec3(0, 0.72, 1.6);
            EmitSingleIntake(list, basePos, 0, len, w * 1.45, h * 0.85, spec);
        }
        else // DorsalSpine
        {
            Vec3 basePos = mounts.TryGetValue(AircraftHardpoints.Cockpit, out var c)
                ? new Vec3(0, c.Y + h * 0.45, c.Z - 2.4)
                : new Vec3(0, 2.35, -0.5);
            EmitSingleIntake(list, basePos, 0, len, w * 1.2, h * 0.75, spec);
        }

        return list;
    }

    private static void EmitSingleIntake(List<TdcadElement> list, Vec3 center, double side, double len, double w, double h, IntakeSpec spec)
    {
        // Main intake duct body
        list.Add(new BoxElement { Material = spec.HullMaterial, Layer = spec.Layer, Position = center, Size = new Vec3(w, h, len) });
        // Dark recessed intake aperture at front
        list.Add(new BoxElement { Material = spec.LipMaterial, Layer = spec.Layer, Position = center + new Vec3(0, 0, len * 0.50), Size = new Vec3(w * 0.84, h * 0.80, 0.14) });

        switch (spec.Style)
        {
            case IntakeStyle.DiverterlessSupersonic:
                // DSI blended compression bump on inboard wall + swept upper cowl lip
                double bumpX = side != 0 ? -side * (w * 0.38) : 0;
                list.Add(new WedgeElement
                {
                    Material = spec.HullMaterial,
                    Layer = spec.Layer,
                    Position = center + new Vec3(bumpX, 0, len * 0.52),
                    Size = new Vec3(w * 0.42, h * 0.65, len * 0.30)
                });
                list.Add(new WedgeElement
                {
                    Material = spec.HullMaterial,
                    Layer = spec.Layer,
                    Position = center + new Vec3(0, h * 0.42, len * 0.58),
                    Size = new Vec3(w * 1.02, h * 0.22, len * 0.26)
                });
                break;

            case IntakeStyle.CaretStealth:
                // Iconic F-22 / F/A-18 angled diamond-canted stealth caret overhang
                double cantZ = side != 0 ? -side * 16.0 : 0;
                list.Add(new BoxElement
                {
                    Material = spec.HullMaterial,
                    Layer = spec.Layer,
                    Position = center + new Vec3(0, h * 0.48, len * 0.54),
                    Size = new Vec3(w * 1.08, 0.10, len * 0.30),
                    RotationDeg = new Vec3(0, 0, cantZ)
                });
                list.Add(new WedgeElement
                {
                    Material = spec.LipMaterial,
                    Layer = spec.Layer,
                    Position = center + new Vec3(side * w * 0.48, 0, len * 0.54),
                    Size = new Vec3(0.10, h * 1.04, len * 0.28),
                    RotationDeg = new Vec3(0, 0, cantZ)
                });
                break;

            case IntakeStyle.BoxRam:
                // Classic angled F-15 / Viper variable ramp top lip
                list.Add(new WedgeElement
                {
                    Material = spec.LipMaterial,
                    Layer = spec.Layer,
                    Position = center + new Vec3(0, h * 0.46, len * 0.56),
                    Size = new Vec3(w * 1.02, 0.14, len * 0.22),
                    RotationDeg = new Vec3(14, 0, 0)
                });
                break;
        }
    }

    public static List<TdcadElement> BuildNozzles(NozzleSpec spec, Dictionary<string, Vec3> mounts)
    {
        var list = new List<TdcadElement> { new LayerDef { Name = spec.Layer } };
        var positions = new List<Vec3>();

        switch (spec.Layout)
        {
            case EngineMountLayout.SingleCenter:
                positions.Add(mounts.TryGetValue(AircraftHardpoints.EngineCenter, out var ec) ? ec : new Vec3(0, 1.5, -7.2));
                break;

            case EngineMountLayout.QuadBank:
                if (mounts.TryGetValue(AircraftHardpoints.EngineUpperLeft, out var ul) &&
                    mounts.TryGetValue(AircraftHardpoints.EngineUpperRight, out var ur) &&
                    mounts.TryGetValue(AircraftHardpoints.EngineLowerLeft, out var ll) &&
                    mounts.TryGetValue(AircraftHardpoints.EngineLowerRight, out var lr))
                {
                    positions.AddRange([ul, ur, ll, lr]);
                }
                else
                {
                    Vec3 c = mounts.TryGetValue(AircraftHardpoints.EngineCenter, out var c0) ? c0 : new Vec3(0, 1.5, -6.2);
                    double sx = spec.Radius * 1.65, sy = spec.Radius * 1.15;
                    positions.AddRange([c + new Vec3(-sx, sy, 0), c + new Vec3(sx, sy, 0), c + new Vec3(-sx, -sy, 0), c + new Vec3(sx, -sy, 0)]);
                }
                break;

            case EngineMountLayout.TwinPair:
            default:
                if (mounts.TryGetValue(AircraftHardpoints.EngineLeft, out var el) &&
                    mounts.TryGetValue(AircraftHardpoints.EngineRight, out var er))
                {
                    positions.AddRange([el, er]);
                }
                else
                {
                    positions.Add(new Vec3(-0.78, 1.5, -7.2));
                    positions.Add(new Vec3( 0.78, 1.5, -7.2));
                }
                break;
        }

        double rad = System.Math.Max(0.18, spec.Radius);
        double len = System.Math.Max(0.6, spec.Length);
        double vecPitch = System.Math.Clamp(spec.VectorPitchDeg, -22.0, 22.0);

        foreach (var mountPos in positions)
        {
            Vec3 nozzleCenter = mountPos + new Vec3(0, 0, -len * 0.42);
            if (spec.Style == NozzleStyle.Stealth2DPaddles)
            {
                // F-22 style rectangular 2D thrust-vectoring nozzle with top/bottom articulating paddles
                double nw = rad * 2.35;
                double nh = rad * 1.45;
                list.Add(new BoxElement { Material = spec.CasingMaterial, Layer = spec.Layer, Position = nozzleCenter, Size = new Vec3(nw, nh, len * 0.62) });
                // Side cheeks
                list.Add(new BoxElement { Material = "hull_gray", Layer = spec.Layer, Position = nozzleCenter + new Vec3(-nw * 0.48, 0, -len * 0.40), Size = new Vec3(0.12, nh * 0.92, len * 0.42) });
                list.Add(new BoxElement { Material = "hull_gray", Layer = spec.Layer, Position = nozzleCenter + new Vec3( nw * 0.48, 0, -len * 0.40), Size = new Vec3(0.12, nh * 0.92, len * 0.42) });
                // Articulating upper & lower 2D vectoring paddles
                list.Add(new BoxElement { Material = spec.CasingMaterial, Layer = spec.Layer, Position = nozzleCenter + new Vec3(0, nh * 0.42, -len * 0.44), Size = new Vec3(nw * 0.88, 0.12, len * 0.48), RotationDeg = new Vec3(vecPitch - 8, 0, 0) });
                list.Add(new BoxElement { Material = spec.CasingMaterial, Layer = spec.Layer, Position = nozzleCenter + new Vec3(0, -nh * 0.42, -len * 0.44), Size = new Vec3(nw * 0.88, 0.12, len * 0.48), RotationDeg = new Vec3(vecPitch + 8, 0, 0) });
                // Glowing rectangular exhaust slit
                list.Add(new BoxElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = nozzleCenter + new Vec3(0, 0, -len * 0.34), Size = new Vec3(nw * 0.76, nh * 0.52, 0.16) });
                if (spec.IncludeAfterburnerPlume)
                    list.Add(new BoxElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = nozzleCenter + new Vec3(0, 0, -len * 0.88), Size = new Vec3(nw * 0.56, nh * 0.34, len * 0.72), RotationDeg = new Vec3(vecPitch, 0, 0) });
            }
            else
            {
                // Circular variable-geometry feathered turkey-feather nozzle
                list.Add(new CylElement { Material = "hull_gray", Layer = spec.Layer, Position = nozzleCenter + new Vec3(0, 0, len * 0.12), Radius = rad * 1.06, Length = len * 0.55, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
                list.Add(new CylElement { Material = spec.CasingMaterial, Layer = spec.Layer, Position = nozzleCenter + new Vec3(0, 0, -len * 0.28), Radius = rad * 0.90, Length = len * 0.46, Segments = 14, RotationDeg = new Vec3(90 + vecPitch, 0, 0) });
                list.Add(new CylElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = nozzleCenter + new Vec3(0, 0, -len * 0.46), Radius = rad * 0.70, Length = 0.18, Segments = 16, RotationDeg = new Vec3(90 + vecPitch, 0, 0) });
                if (spec.IncludeAfterburnerPlume)
                    list.Add(new CylElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = nozzleCenter + new Vec3(0, 0, -len * 0.92), Radius = rad * 0.50, Length = len * 0.78, Segments = 14, RotationDeg = new Vec3(90 + vecPitch, 0, 0) });
            }
        }

        return list;
    }

    public static List<TdcadElement> BuildTailAndStabilizers(TailSpec spec, Dictionary<string, Vec3> mounts)
    {
        var list = new List<TdcadElement> { new LayerDef { Name = spec.Layer } };
        Vec3 tailC = mounts.TryGetValue(AircraftHardpoints.TailCenter, out var tc) ? tc : new Vec3(0, 2.0, -5.8);
        Vec3 tailR = mounts.TryGetValue(AircraftHardpoints.TailRight, out var tr) ? tr : new Vec3(1.15, 1.95, -5.8);

        double finH = System.Math.Max(0.8, spec.FinHeight);
        double finC = System.Math.Max(1.0, spec.FinRootChord);

        switch (spec.Style)
        {
            case TailStyle.TwinCant:
            {
                double cant = System.Math.Clamp(spec.CantDeg, 0, 45);
                double mx = System.Math.Abs(tailR.X);
                double tipOff = System.Math.Sin(cant * System.Math.PI / 180.0) * finH * 0.5;
                foreach (double s in new[] { -1.0, 1.0 })
                {
                    list.Add(new WedgeElement
                    {
                        Material = spec.MainMaterial,
                        Layer = spec.Layer,
                        Position = new Vec3(s * (mx + tipOff * 0.45), tailR.Y + finH * 0.46, tailR.Z),
                        Size = new Vec3(0.16, finH, finC),
                        RotationDeg = new Vec3(0, 180, -s * cant)
                    });
                    list.Add(new BoxElement
                    {
                        Material = spec.AccentMaterial,
                        Layer = spec.Layer,
                        Position = new Vec3(s * (mx + tipOff * 0.95), tailR.Y + finH * 0.94, tailR.Z - finC * 0.14),
                        Size = new Vec3(0.18, 0.22, finC * 0.42),
                        RotationDeg = new Vec3(0, 0, -s * cant)
                    });
                }
                break;
            }

            case TailStyle.VTail:
            {
                // Stealth butterfly V-tail (YF-23 / Predator style at ~42-50 deg!)
                double vAng = System.Math.Clamp(spec.CantDeg < 25 ? 44.0 : spec.CantDeg, 25, 62);
                double mx = System.Math.Max(0.45, System.Math.Abs(tailR.X) * 0.65);
                double spanX = System.Math.Sin(vAng * System.Math.PI / 180.0) * finH * 0.55;
                double spanY = System.Math.Cos(vAng * System.Math.PI / 180.0) * finH * 0.55;
                foreach (double s in new[] { -1.0, 1.0 })
                {
                    list.Add(new WedgeElement
                    {
                        Material = spec.MainMaterial,
                        Layer = spec.Layer,
                        Position = new Vec3(s * (mx + spanX), tailC.Y + spanY, tailC.Z),
                        Size = new Vec3(0.16, finH * 1.25, finC),
                        RotationDeg = new Vec3(0, 180, -s * vAng)
                    });
                }
                break;
            }

            case TailStyle.HTail:
            {
                // Wide horizontal tailplane with vertical endplate fins on both tips
                double hSpan = System.Math.Max(3.2, System.Math.Abs(tailR.X) * 3.4);
                list.Add(new BoxElement
                {
                    Material = spec.MainMaterial,
                    Layer = spec.Layer,
                    Position = new Vec3(0, tailC.Y + 0.05, tailC.Z - 0.2),
                    Size = new Vec3(hSpan, 0.16, finC * 0.72)
                });
                foreach (double s in new[] { -1.0, 1.0 })
                {
                    list.Add(new WedgeElement
                    {
                        Material = spec.MainMaterial,
                        Layer = spec.Layer,
                        Position = new Vec3(s * hSpan * 0.5, tailC.Y + finH * 0.30, tailC.Z - 0.15),
                        Size = new Vec3(0.16, finH * 0.85, finC * 0.85),
                        RotationDeg = new Vec3(0, 180, 0)
                    });
                    list.Add(new BoxElement
                    {
                        Material = spec.AccentMaterial,
                        Layer = spec.Layer,
                        Position = new Vec3(s * hSpan * 0.5, tailC.Y + finH * 0.72, tailC.Z - finC * 0.28),
                        Size = new Vec3(0.18, 0.18, finC * 0.36)
                    });
                }
                break;
            }

            case TailStyle.SingleCenterFin:
            default:
                list.Add(new WedgeElement
                {
                    Material = spec.MainMaterial,
                    Layer = spec.Layer,
                    Position = new Vec3(0, tailC.Y + finH * 0.48, tailC.Z),
                    Size = new Vec3(0.20, finH * 1.15, finC * 1.05),
                    RotationDeg = new Vec3(0, 180, 0)
                });
                list.Add(new BoxElement
                {
                    Material = spec.AccentMaterial,
                    Layer = spec.Layer,
                    Position = new Vec3(0, tailC.Y + finH * 1.04, tailC.Z - finC * 0.18),
                    Size = new Vec3(0.22, 0.22, finC * 0.38)
                });
                break;
        }

        // Optional Horizontal Stabilators (for TwinCant / SingleCenterFin)
        if (spec.IncludeHorizStabilators && spec.Style is TailStyle.TwinCant or TailStyle.SingleCenterFin)
        {
            double rootX = System.Math.Max(0.65, System.Math.Abs(tailR.X) * 0.95);
            double stabSpan = 2.6;
            double stabY = tailR.Y - 0.35;
            double zLead = tailR.Z + finC * 0.25;
            foreach (double s in new[] { -1.0, 1.0 })
            {
                Vec3 rL = new(s * rootX, stabY, zLead);
                Vec3 tL = new(s * (rootX + stabSpan), stabY - 0.08, zLead - 1.1);
                Vec3 tT = new(s * (rootX + stabSpan), stabY - 0.08, zLead - 1.95);
                Vec3 rT = new(s * rootX, stabY, zLead - 2.1);
                Vec3 th = new(0, 0.06, 0);
                list.Add(new QuadElement { Material = spec.MainMaterial, Layer = spec.Layer, P1 = rL + th, P2 = tL + th, P3 = tT + th, P4 = rT + th });
                list.Add(new QuadElement { Material = "hull_dark", Layer = spec.Layer, P1 = rL - th, P2 = rT - th, P3 = tT - th, P4 = tL - th });
            }
        }

        // Optional Forward Canards (L + R) near cockpit/intake forward flanks!
        if (spec.IncludeCanards)
        {
            Vec3 canardRef = mounts.TryGetValue(AircraftHardpoints.IntakeRight, out var ir)
                ? ir + new Vec3(0, 0.18, 0.8)
                : (mounts.TryGetValue(AircraftHardpoints.Cockpit, out var ck) ? new Vec3(0.95, ck.Y - 0.35, ck.Z + 0.6) : new Vec3(0.95, 1.55, 2.8));
            double rx = System.Math.Max(0.65, System.Math.Abs(canardRef.X));
            double cSpan = 1.85;
            foreach (double s in new[] { -1.0, 1.0 })
            {
                Vec3 rL = new(s * rx, canardRef.Y, canardRef.Z + 0.5);
                Vec3 tL = new(s * (rx + cSpan), canardRef.Y + 0.12, canardRef.Z - 0.45);
                Vec3 tT = new(s * (rx + cSpan), canardRef.Y + 0.12, canardRef.Z - 1.05);
                Vec3 rT = new(s * rx, canardRef.Y, canardRef.Z - 1.25);
                Vec3 th = new(0, 0.05, 0);
                list.Add(new QuadElement { Material = spec.MainMaterial, Layer = spec.Layer, P1 = rL + th, P2 = tL + th, P3 = tT + th, P4 = rT + th });
                list.Add(new QuadElement { Material = "hull_dark", Layer = spec.Layer, P1 = rL - th, P2 = rT - th, P3 = tT - th, P4 = tL - th });
            }
        }

        // Optional Ventral Stability Strakes under aft fuselage (classic F-16 / Su-27 / space-fighter look!)
        if (spec.IncludeVentralStrakes)
        {
            double mx = System.Math.Max(0.55, System.Math.Abs(tailR.X) * 0.72);
            double vy = tailC.Y - 1.15;
            foreach (double s in new[] { -1.0, 1.0 })
            {
                list.Add(new WedgeElement
                {
                    Material = "hull_dark",
                    Layer = spec.Layer,
                    Position = new Vec3(s * mx, vy, tailC.Z + 0.3),
                    Size = new Vec3(0.10, 0.72, finC * 0.85),
                    RotationDeg = new Vec3(180, 180, s * 16)
                });
            }
        }

        return list;
    }
}
