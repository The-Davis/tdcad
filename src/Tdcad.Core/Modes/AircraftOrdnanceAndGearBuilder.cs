using Tdcad.Core.Document;
using Tdcad.Core.Math;

namespace Tdcad.Core.Modes;

public enum OrdnanceType
{
    AirToAirMissiles,
    DropTanks,
    GunPods,
    SensorPod
}

public enum LandingGearStyle
{
    Tricycle,
    QuadVtolSkids
}

public sealed class OrdnanceSpec
{
    public OrdnanceType Loadout { get; set; } = OrdnanceType.AirToAirMissiles;
    public bool IncludeUnderwingPair { get; set; } = true;
    public bool IncludeCenterline { get; set; } = true;
    public string PylonMaterial { get; set; } = "hull_dark";
    public string BodyMaterial { get; set; } = "armor_white";
    public string AccentMaterial { get; set; } = "accent_orange";
    public string Layer { get; set; } = "ordnance";
}

public sealed class LandingGearSpec
{
    public LandingGearStyle Style { get; set; } = LandingGearStyle.Tricycle;
    public double GroundY { get; set; } = 0.0;
    public double WheelRadius { get; set; } = 0.34;
    public bool IncludeRetractedBayDoors { get; set; } = true;
    public string StrutMaterial { get; set; } = "hull_gray";
    public string TireMaterial { get; set; } = "hull_dark";
}

public sealed record LandingGearClearanceReport(
    double BellyClearanceMeters,
    double MaxTailStrikePitchDeg,
    bool HasAdequateClearance,
    string Summary);

public static class AircraftOrdnanceAndGearBuilder
{
    public static List<TdcadElement> BuildOrdnancePylons(OrdnanceSpec spec, Dictionary<string, Vec3> mounts)
    {
        var list = new List<TdcadElement> { new LayerDef { Name = spec.Layer } };
        var pylonPositions = new List<(string Tag, Vec3 TopAnchor)>();

        if (spec.IncludeUnderwingPair)
        {
            if (mounts.TryGetValue("mount_pylon_L", out var pl) && mounts.TryGetValue("mount_pylon_R", out var pr))
            {
                pylonPositions.Add(("L", pl));
                pylonPositions.Add(("R", pr));
            }
            else if (mounts.TryGetValue(AircraftHardpoints.WingRight, out var wr))
            {
                double px = System.Math.Abs(wr.X) + 1.9;
                pylonPositions.Add(("L", new Vec3(-px, wr.Y - 0.14, wr.Z)));
                pylonPositions.Add(("R", new Vec3( px, wr.Y - 0.14, wr.Z)));
            }
            else
            {
                pylonPositions.Add(("L", new Vec3(-2.8, 1.32, 0.2)));
                pylonPositions.Add(("R", new Vec3( 2.8, 1.32, 0.2)));
            }
        }

        if (spec.IncludeCenterline)
        {
            Vec3 cp = mounts.TryGetValue(AircraftHardpoints.PylonCenter, out var pc) ? pc : new Vec3(0, 0.78, 0.0);
            pylonPositions.Add(("C", cp));
        }

        foreach (var (tag, top) in pylonPositions)
        {
            double pylonH = 0.36;
            Vec3 pylonMid = top + new Vec3(0, -pylonH * 0.5, 0);
            Vec3 storeMount = top + new Vec3(0, -pylonH - 0.14, 0);

            // Aerodynamic pylon blade + wedge fairing + hardpoint socket
            list.Add(new BoxElement { Material = spec.PylonMaterial, Layer = spec.Layer, Position = pylonMid, Size = new Vec3(0.11, pylonH, 1.35) });
            list.Add(new WedgeElement { Material = spec.PylonMaterial, Layer = spec.Layer, Position = pylonMid + new Vec3(0, 0, 0.85), Size = new Vec3(0.11, pylonH, 0.40) });
            list.Add(new PtElement { Name = $"mount_ordnance_{tag}", Layer = spec.Layer, Position = storeMount });

            EmitStore(list, storeMount, spec);
        }

        return list;
    }

    private static void EmitStore(List<TdcadElement> list, Vec3 pos, OrdnanceSpec spec)
    {
        switch (spec.Loadout)
        {
            case OrdnanceType.AirToAirMissiles:
                // Sleek sci-fi AIM-120 style missile: main tube, radome cone, cruciform fins, thruster
                list.Add(new CylElement { Material = spec.BodyMaterial, Layer = spec.Layer, Position = pos, Radius = 0.10, Length = 2.6, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
                list.Add(new CylElement { Material = spec.AccentMaterial, Layer = spec.Layer, Position = pos + new Vec3(0, 0, 0.75), Radius = 0.106, Length = 0.16, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
                list.Add(new WedgeElement { Material = spec.BodyMaterial, Layer = spec.Layer, Position = pos + new Vec3(0, 0, 1.52), Size = new Vec3(0.16, 0.16, 0.45) });
                // Cruciform aft & mid fins
                list.Add(new BoxElement { Material = spec.PylonMaterial, Layer = spec.Layer, Position = pos + new Vec3(0, 0, -1.05), Size = new Vec3(0.54, 0.03, 0.36) });
                list.Add(new BoxElement { Material = spec.PylonMaterial, Layer = spec.Layer, Position = pos + new Vec3(0, 0, -1.05), Size = new Vec3(0.03, 0.54, 0.36) });
                list.Add(new BoxElement { Material = spec.PylonMaterial, Layer = spec.Layer, Position = pos + new Vec3(0, 0, 0.05), Size = new Vec3(0.40, 0.03, 0.24) });
                list.Add(new CylElement { Material = "glow_amber", Layer = spec.Layer, Position = pos + new Vec3(0, 0, -1.32), Radius = 0.075, Length = 0.10, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
                break;

            case OrdnanceType.DropTanks:
                list.Add(new CylElement { Material = spec.BodyMaterial, Layer = spec.Layer, Position = pos + new Vec3(0, -0.14, 0), Radius = 0.30, Length = 3.2, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
                list.Add(new CylElement { Material = spec.AccentMaterial, Layer = spec.Layer, Position = pos + new Vec3(0, -0.14, 1.92), Radius = 0.18, Length = 0.65, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
                list.Add(new CylElement { Material = spec.PylonMaterial, Layer = spec.Layer, Position = pos + new Vec3(0, -0.14, -1.85), Radius = 0.20, Length = 0.55, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
                list.Add(new BoxElement { Material = spec.PylonMaterial, Layer = spec.Layer, Position = pos + new Vec3(0, -0.14, -1.65), Size = new Vec3(0.84, 0.04, 0.45) });
                break;

            case OrdnanceType.GunPods:
                list.Add(new BoxElement { Material = spec.PylonMaterial, Layer = spec.Layer, Position = pos + new Vec3(0, -0.06, -0.1), Size = new Vec3(0.36, 0.34, 2.2) });
                list.Add(new CylElement { Material = "hull_gray", Layer = spec.Layer, Position = pos + new Vec3(0, -0.06, 1.55), Radius = 0.11, Length = 1.25, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
                list.Add(new CylElement { Material = spec.AccentMaterial, Layer = spec.Layer, Position = pos + new Vec3(0, -0.06, 2.20), Radius = 0.125, Length = 0.14, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
                break;

            case OrdnanceType.SensorPod:
                list.Add(new CylElement { Material = spec.PylonMaterial, Layer = spec.Layer, Position = pos + new Vec3(0, -0.06, -0.1), Radius = 0.20, Length = 2.0, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
                list.Add(new CylElement { Material = "hull_gray", Layer = spec.Layer, Position = pos + new Vec3(0, -0.06, 1.05), Radius = 0.19, Length = 0.36, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
                list.Add(new BoxElement { Material = "glow_cyan", Layer = spec.Layer, Position = pos + new Vec3(0, -0.08, 1.24), Size = new Vec3(0.18, 0.16, 0.08) });
                break;
        }
    }

    public static (List<TdcadElement> Elements, LandingGearClearanceReport Report) BuildLandingGear(
        LandingGearSpec spec,
        Dictionary<string, Vec3> mounts,
        BBox? existingHullBounds = null)
    {
        const string deployedLayer = "landing_gear_deployed";
        const string retractedLayer = "landing_gear_retracted";

        var list = new List<TdcadElement> { new LayerDef { Name = deployedLayer, Hidden = false } };
        if (spec.IncludeRetractedBayDoors)
            list.Add(new LayerDef { Name = retractedLayer, Hidden = true });

        Vec3 nose = mounts.TryGetValue(AircraftHardpoints.GearNose, out var n) ? n : new Vec3(0, 0.95, 4.2);
        Vec3 mainL = mounts.TryGetValue(AircraftHardpoints.GearMainLeft, out var l) ? l : new Vec3(-1.25, 0.88, -1.2);
        Vec3 mainR = mounts.TryGetValue(AircraftHardpoints.GearMainRight, out var r) ? r : new Vec3( 1.25, 0.88, -1.2);

        double mainRad = System.Math.Max(0.16, spec.WheelRadius);
        double noseRad = mainRad * 0.72;

        if (spec.Style == LandingGearStyle.QuadVtolSkids)
        {
            // 4 heavy VTOL / dropship armored landing legs with wide articulated footpads
            double fx = System.Math.Max(1.0, System.Math.Abs(mainR.X));
            Vec3[] legs =
            [
                new(-fx * 0.85, nose.Y, nose.Z - 0.6),
                new( fx * 0.85, nose.Y, nose.Z - 0.6),
                new(-fx * 1.10, mainL.Y, mainL.Z - 0.6),
                new( fx * 1.10, mainR.Y, mainR.Z - 0.6)
            ];
            foreach (var leg in legs)
            {
                double strutH = System.Math.Max(0.25, leg.Y - spec.GroundY - 0.14);
                list.Add(new CylElement { Material = spec.StrutMaterial, Layer = deployedLayer, Position = new Vec3(leg.X, spec.GroundY + 0.14 + strutH * 0.5, leg.Z), Radius = 0.11, Length = strutH, Segments = 12 });
                list.Add(new BoxElement { Material = spec.TireMaterial, Layer = deployedLayer, Position = new Vec3(leg.X, spec.GroundY + 0.07, leg.Z), Size = new Vec3(0.65, 0.14, 0.95) });
                if (spec.IncludeRetractedBayDoors)
                    list.Add(new BoxElement { Material = spec.StrutMaterial, Layer = retractedLayer, Position = leg + new Vec3(0, -0.02, 0), Size = new Vec3(0.70, 0.06, 1.05) });
            }
        }
        else
        {
            void AddWheeledLeg(Vec3 mount, double rad, double width, double doorLen)
            {
                double strutH = System.Math.Max(0.22, mount.Y - spec.GroundY - rad);
                // Main oleo strut + drag brace
                list.Add(new CylElement { Material = spec.StrutMaterial, Layer = deployedLayer, Position = new Vec3(mount.X, spec.GroundY + rad + strutH * 0.5, mount.Z), Radius = 0.075, Length = strutH, Segments = 10 });
                list.Add(new BoxElement { Material = spec.StrutMaterial, Layer = deployedLayer, Position = new Vec3(mount.X, spec.GroundY + rad + strutH * 0.65, mount.Z + 0.18), Size = new Vec3(0.06, strutH * 0.65, 0.06), RotationDeg = new Vec3(24, 0, 0) });
                // Tire + hub
                list.Add(new CylElement { Material = spec.TireMaterial, Layer = deployedLayer, Position = new Vec3(mount.X, spec.GroundY + rad, mount.Z), Radius = rad, Length = width, Segments = 18, RotationDeg = new Vec3(0, 0, 90) });
                list.Add(new CylElement { Material = spec.StrutMaterial, Layer = deployedLayer, Position = new Vec3(mount.X, spec.GroundY + rad, mount.Z), Radius = rad * 0.45, Length = width * 1.04, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
                // Open bay door on deployed layer
                list.Add(new BoxElement { Material = spec.StrutMaterial, Layer = deployedLayer, Position = new Vec3(mount.X + (mount.X >= 0 ? 0.34 : -0.34), mount.Y - 0.24, mount.Z), Size = new Vec3(0.05, 0.46, doorLen) });

                if (spec.IncludeRetractedBayDoors)
                    list.Add(new BoxElement { Material = spec.StrutMaterial, Layer = retractedLayer, Position = mount + new Vec3(0, -0.02, 0), Size = new Vec3(0.55, 0.05, doorLen) });
            }

            AddWheeledLeg(nose, noseRad, 0.18, 1.05);
            AddWheeledLeg(mainL, mainRad, 0.26, 1.35);
            AddWheeledLeg(mainR, mainRad, 0.26, 1.35);
        }

        // Compute belly clearance & tail-strike pitch angle check
        double bellyY = existingHullBounds is { IsValid: true } hb ? hb.Min.Y : System.Math.Min(nose.Y, mainL.Y);
        double clearance = bellyY - spec.GroundY;
        double tailZ = existingHullBounds is { IsValid: true } hb2 ? hb2.Min.Z : (mainL.Z - 5.0);
        double aftLever = System.Math.Max(1.0, mainL.Z - tailZ);
        double tailStrikeDeg = System.Math.Atan2(System.Math.Max(0.05, clearance), aftLever) * 180.0 / System.Math.PI;
        bool ok = clearance >= 0.45;
        string summary = ok
            ? $"Ground Clearance: {clearance:0.00} m (OK) | Safe Takeoff Pitch: {tailStrikeDeg:0.#}°"
            : $"Warning: Low Belly Clearance ({clearance:0.00} m < 0.45 m) | Tail-Strike Pitch: {tailStrikeDeg:0.#}°";

        return (list, new LandingGearClearanceReport(clearance, tailStrikeDeg, ok, summary));
    }
}
