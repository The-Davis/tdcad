using Tdcad.Core.Document;
using Tdcad.Core.Math;

namespace Tdcad.Core.Modes;

public enum VehicleTurretStyle
{
    MainBattleCannon,
    TwinAutocannon,
    RailgunLance,
    MissileArtillery,
    ReconRemote
}

public sealed class VehicleTurretSpec
{
    public VehicleTurretStyle Style { get; set; } = VehicleTurretStyle.MainBattleCannon;
    public Vec3 MountPos { get; set; } = new(0, 1.55, 0.25);
    public double BarrelLength { get; set; } = 3.8;
    public double GunElevationDeg { get; set; } = 0.0; // -10..+45 deg
    public double TurretYawDeg { get; set; } = 0.0;    // -180..+180 deg
    public bool IncludeSmokeDischargers { get; set; } = true;
    public bool IncludeRoofPintle { get; set; } = true;
    public bool IncludeCupola { get; set; } = true;
    public string ArmorMaterial { get; set; } = "hull_gray";
    public string BarrelMaterial { get; set; } = "hull_dark";
    public string GlowMaterial { get; set; } = "glow_cyan";
    public string Layer { get; set; } = "turret";
}

public sealed class VehicleEraAndStowageSpec
{
    public bool IncludeGlacisEra { get; set; } = true;
    public bool IncludeSideEra { get; set; } = true;
    public int EraColumns { get; set; } = 5;
    public int EraRows { get; set; } = 2;
    public double GlacisSlopeDeg { get; set; } = 28.0;
    public bool IncludeStowageAndHardware { get; set; } = true;
    public bool IncludeInteriorCrew { get; set; } = false;
    public string EraMaterial { get; set; } = "hull_gray";
    public string HardwareMaterial { get; set; } = "hull_dark";
}

public static class VehicleTurretAndDetailBuilder
{
    public static List<TdcadElement> BuildTurret(VehicleTurretSpec spec)
    {
        var local = new List<GeometryElement>();
        double elev = System.Math.Clamp(spec.GunElevationDeg, -12.0, 50.0);
        double bLen = System.Math.Max(1.4, spec.BarrelLength);
        // Positive elevation raises +Z barrel toward +Y => RotationX(-elev) in our right-handed coords!
        // Check: RotationX(r) maps (0,0,1) -> (0, sin(r), cos(r)), so +elev maps +Z to +Y!
        double barrelRotX = 90.0 - elev; // Cylinder axis is +Y; RotationX(90) puts +Y along +Z; RotationX(90 - elev) tilts tip UP!
        double elevRad = elev * System.Math.PI / 180.0;

        // Turret ring base
        local.Add(new CylElement { Material = spec.BarrelMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.12, 0), Radius = 1.12, Length = 0.24, Segments = 20 });

        switch (spec.Style)
        {
            case VehicleTurretStyle.MainBattleCannon:
                local.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.56, -0.35), Size = new Vec3(2.35, 0.72, 2.55) });
                local.Add(new WedgeElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(-0.70, 0.56, 1.32), Size = new Vec3(0.95, 0.72, 0.95) });
                local.Add(new WedgeElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3( 0.70, 0.56, 1.32), Size = new Vec3(0.95, 0.72, 0.95) });
                local.Add(new BoxElement { Material = spec.BarrelMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.58, 1.48), Size = new Vec3(0.56, 0.44, 0.48) }); // Mantlet
                // Main gun barrel + bore evacuator
                AddBarrel(local, new Vec3(0, 0.60, 1.65), bLen, 0.11, elevRad, barrelRotX, spec.BarrelMaterial, spec.Layer);
                AddBarrel(local, new Vec3(0, 0.60, 1.65), bLen * 0.46, 0.17, elevRad, barrelRotX, spec.ArmorMaterial, spec.Layer, startFrac: 0.30, segLen: 0.65);
                // Rear bustle stowage rack
                local.Add(new BoxElement { Material = spec.BarrelMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.62, -1.85), Size = new Vec3(1.95, 0.46, 0.52) });
                break;

            case VehicleTurretStyle.TwinAutocannon:
                local.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.50, -0.15), Size = new Vec3(1.75, 0.62, 1.95) });
                local.Add(new WedgeElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.50, 1.15), Size = new Vec3(1.55, 0.60, 0.75) });
                AddBarrel(local, new Vec3(-0.22, 0.54, 1.35), bLen * 0.78, 0.068, elevRad, barrelRotX, spec.BarrelMaterial, spec.Layer);
                AddBarrel(local, new Vec3( 0.22, 0.54, 1.35), bLen * 0.78, 0.068, elevRad, barrelRotX, spec.BarrelMaterial, spec.Layer);
                // Side twin ATGM missile launcher pod
                local.Add(new BoxElement { Material = spec.BarrelMaterial, Layer = spec.Layer, Position = new Vec3(1.12, 0.68, -0.10), Size = new Vec3(0.45, 0.46, 1.35), RotationDeg = new Vec3(-elev * 0.5, 0, 0) });
                local.Add(new BoxElement { Material = "accent_orange", Layer = spec.Layer, Position = new Vec3(1.12, 0.68, 0.58), Size = new Vec3(0.36, 0.36, 0.08), RotationDeg = new Vec3(-elev * 0.5, 0, 0) });
                break;

            case VehicleTurretStyle.RailgunLance:
                local.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.56, -0.35), Size = new Vec3(2.2, 0.68, 2.6) });
                local.Add(new WedgeElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.56, 1.35), Size = new Vec3(1.9, 0.66, 0.95) });
                // Twin parallel magnetic accelerator rails + glowing plasma core channel
                Vec3 pivot = new(0, 0.60, 1.50);
                Vec3 dir = new(0, System.Math.Sin(elevRad), System.Math.Cos(elevRad));
                Vec3 mid = pivot + dir * (bLen * 0.55);
                local.Add(new BoxElement { Material = spec.BarrelMaterial, Layer = spec.Layer, Position = mid + new Vec3(-0.18, 0, 0), Size = new Vec3(0.14, 0.28, bLen * 1.1), RotationDeg = new Vec3(-elev, 0, 0) });
                local.Add(new BoxElement { Material = spec.BarrelMaterial, Layer = spec.Layer, Position = mid + new Vec3( 0.18, 0, 0), Size = new Vec3(0.14, 0.28, bLen * 1.1), RotationDeg = new Vec3(-elev, 0, 0) });
                local.Add(new BoxElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = mid, Size = new Vec3(0.14, 0.12, bLen * 1.04), RotationDeg = new Vec3(-elev, 0, 0) });
                break;

            case VehicleTurretStyle.MissileArtillery:
                local.Add(new BoxElement { Material = spec.BarrelMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.44, 0), Size = new Vec3(1.85, 0.46, 1.85) });
                double podElev = System.Math.Max(10.0, elev);
                local.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(0, 1.18, -0.15), Size = new Vec3(2.15, 1.05, 3.1), RotationDeg = new Vec3(-podElev, 0, 0) });
                // Glowing rocket cells at front face
                double peRad = podElev * System.Math.PI / 180.0;
                Vec3 faceCenter = new Vec3(0, 1.18, -0.15) + new Vec3(0, System.Math.Sin(peRad) * 1.56, System.Math.Cos(peRad) * 1.56);
                for (int ix = -2; ix <= 2; ix++)
                {
                    local.Add(new CylElement { Material = "glow_amber", Layer = spec.Layer, Position = faceCenter + new Vec3(ix * 0.36, 0, 0), Radius = 0.12, Length = 0.12, Segments = 10, RotationDeg = new Vec3(90 - podElev, 0, 0) });
                }
                break;

            case VehicleTurretStyle.ReconRemote:
                local.Add(new BoxElement { Material = spec.BarrelMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.42, 0), Size = new Vec3(1.10, 0.42, 1.15) });
                local.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(-0.35, 0.78, 0.18), Size = new Vec3(0.38, 0.36, 0.44) }); // Sensor pod
                local.Add(new BoxElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = new Vec3(-0.35, 0.78, 0.41), Size = new Vec3(0.24, 0.20, 0.05) });
                AddBarrel(local, new Vec3(0.22, 0.65, 0.55), bLen * 0.52, 0.05, elevRad, barrelRotX, spec.BarrelMaterial, spec.Layer);
                break;
        }

        if (spec.IncludeCupola && spec.Style is not (VehicleTurretStyle.ReconRemote or VehicleTurretStyle.MissileArtillery))
        {
            local.Add(new CylElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(-0.48, 1.02, -0.58), Radius = 0.36, Length = 0.22, Segments = 14 });
            local.Add(new BoxElement { Material = "glass_cyan", Layer = spec.Layer, Position = new Vec3(-0.48, 1.04, -0.24), Size = new Vec3(0.32, 0.10, 0.08) });
        }

        if (spec.IncludeRoofPintle && spec.Style is not (VehicleTurretStyle.ReconRemote or VehicleTurretStyle.MissileArtillery))
        {
            local.Add(new CylElement { Material = spec.BarrelMaterial, Layer = spec.Layer, Position = new Vec3(0.55, 1.08, -0.35), Radius = 0.04, Length = 0.32, Segments = 8 });
            local.Add(new BoxElement { Material = spec.BarrelMaterial, Layer = spec.Layer, Position = new Vec3(0.55, 1.24, -0.15), Size = new Vec3(0.14, 0.14, 0.62) });
            local.Add(new CylElement { Material = spec.BarrelMaterial, Layer = spec.Layer, Position = new Vec3(0.55, 1.24, 0.45), Radius = 0.025, Length = 0.65, Segments = 8, RotationDeg = new Vec3(90, 0, 0) });
        }

        if (spec.IncludeSmokeDischargers)
        {
            foreach (double s in new[] { -1.0, 1.0 })
            {
                for (int i = 0; i < 3; i++)
                {
                    local.Add(new CylElement
                    {
                        Material = spec.BarrelMaterial,
                        Layer = spec.Layer,
                        Position = new Vec3(s * 1.18, 0.72 + i * 0.06, 0.55 - i * 0.18),
                        Radius = 0.055,
                        Length = 0.32,
                        Segments = 8,
                        RotationDeg = new Vec3(58, s * 28, 0)
                    });
                }
            }
        }

        // Transform all local turret elements by MountPos + TurretYawDeg
        var yawMat = Mat4.Translation(spec.MountPos) * Mat4.RotationY(spec.TurretYawDeg);
        var result = new List<TdcadElement> { new LayerDef { Name = spec.Layer } };

        foreach (var el in local)
        {
            result.Add(TransformLocalElement(el, yawMat, spec.TurretYawDeg));
        }
        return result;
    }

    private static void AddBarrel(
        List<GeometryElement> list, Vec3 pivot, double len, double rad,
        double elevRad, double barrelRotX, string mat, string layer,
        double startFrac = 0.0, double? segLen = null)
    {
        double actualLen = segLen ?? len;
        double centerDist = startFrac * len + actualLen * 0.5;
        Vec3 dir = new(0, System.Math.Sin(elevRad), System.Math.Cos(elevRad));
        list.Add(new CylElement
        {
            Material = mat,
            Layer = layer,
            Position = pivot + dir * centerDist,
            Radius = rad,
            Length = actualLen,
            Segments = 14,
            RotationDeg = new Vec3(barrelRotX, 0, 0)
        });
    }

    private static GeometryElement TransformLocalElement(GeometryElement el, Mat4 yawMat, double yawDeg)
    {
        var clone = (GeometryElement)el.Clone();
        switch (clone)
        {
            case BoxElement b:
                b.Position = yawMat.TransformPoint(b.Position);
                b.RotationDeg = new Vec3(b.RotationDeg.X, b.RotationDeg.Y + yawDeg, b.RotationDeg.Z);
                break;
            case WedgeElement w:
                w.Position = yawMat.TransformPoint(w.Position);
                w.RotationDeg = new Vec3(w.RotationDeg.X, w.RotationDeg.Y + yawDeg, w.RotationDeg.Z);
                break;
            case CylElement c:
                c.Position = yawMat.TransformPoint(c.Position);
                c.RotationDeg = new Vec3(c.RotationDeg.X, c.RotationDeg.Y + yawDeg, c.RotationDeg.Z);
                break;
        }
        return clone;
    }

    // =========================================================================
    // ERA REACTIVE ARMOR BRICKS, STOWAGE KIT & INTERIOR CREW CUTAWAY
    // =========================================================================

    public static List<TdcadElement> BuildEraAndStowage(VehicleEraAndStowageSpec spec, Dictionary<string, Vec3> mounts)
    {
        var list = new List<TdcadElement>();

        if (spec.IncludeGlacisEra || spec.IncludeSideEra)
        {
            const string eraLayer = "era_armor";
            list.Add(new LayerDef { Name = eraLayer });

            if (spec.IncludeGlacisEra)
            {
                Vec3 glacis = mounts.TryGetValue(VehicleHardpoints.Glacis, out var g) ? g : new Vec3(0, 1.25, 2.55);
                int cols = System.Math.Clamp(spec.EraColumns, 2, 9);
                int rows = System.Math.Clamp(spec.EraRows, 1, 4);
                double brickW = 0.40, brickH = 0.11, brickD = 0.44;
                double slopeRad = spec.GlacisSlopeDeg * System.Math.PI / 180.0;

                for (int r = 0; r < rows; r++)
                {
                    double rowOff = (r - (rows - 1) * 0.5) * (brickD + 0.06);
                    for (int c = 0; c < cols; c++)
                    {
                        double colOff = (c - (cols - 1) * 0.5) * (brickW + 0.05);
                        Vec3 pos = glacis + new Vec3(colOff, -rowOff * System.Math.Sin(slopeRad) + 0.07, rowOff * System.Math.Cos(slopeRad) + 0.04);
                        list.Add(new BoxElement
                        {
                            Material = spec.EraMaterial,
                            Layer = eraLayer,
                            Position = pos,
                            Size = new Vec3(brickW, brickH, brickD),
                            RotationDeg = new Vec3(spec.GlacisSlopeDeg, 0, 0)
                        });
                    }
                }
            }

            if (spec.IncludeSideEra)
            {
                Vec3 sideR = mounts.TryGetValue(VehicleHardpoints.StowageRight, out var sr) ? sr : new Vec3(1.74, 1.10, 0.2);
                int sideTiles = 6;
                for (int i = 0; i < sideTiles; i++)
                {
                    double z = -1.6 + i * 0.68;
                    foreach (double s in new[] { -1.0, 1.0 })
                    {
                        list.Add(new BoxElement
                        {
                            Material = spec.EraMaterial,
                            Layer = eraLayer,
                            Position = new Vec3(s * (System.Math.Abs(sideR.X) + 0.06), sideR.Y, z),
                            Size = new Vec3(0.11, 0.52, 0.60)
                        });
                    }
                }
            }
        }

        if (spec.IncludeStowageAndHardware)
        {
            const string stowLayer = "stowage";
            list.Add(new LayerDef { Name = stowLayer });
            Vec3 rear = mounts.TryGetValue(VehicleHardpoints.StowageRear, out var rr) ? rr : new Vec3(0, 1.25, -3.45);
            Vec3 glacis = mounts.TryGetValue(VehicleHardpoints.Glacis, out var g) ? g : new Vec3(0, 1.10, 3.20);

            // Front & rear heavy tow hooks/shackles
            foreach (double s in new[] { -1.0, 1.0 })
            {
                list.Add(new BoxElement { Material = spec.HardwareMaterial, Layer = stowLayer, Position = new Vec3(s * 0.72, glacis.Y - 0.35, glacis.Z + 0.85), Size = new Vec3(0.12, 0.16, 0.32) });
                list.Add(new BoxElement { Material = spec.HardwareMaterial, Layer = stowLayer, Position = new Vec3(s * 0.72, rear.Y - 0.25, rear.Z - 0.12), Size = new Vec3(0.12, 0.16, 0.32) });
            }

            // Rear armored stowage rack + jerrycans + supply crates
            list.Add(new BoxElement { Material = spec.HardwareMaterial, Layer = stowLayer, Position = rear + new Vec3(0, 0.05, -0.24), Size = new Vec3(2.1, 0.38, 0.42) });
            list.Add(new BoxElement { Material = "accent_orange", Layer = stowLayer, Position = rear + new Vec3(-0.62, 0.18, -0.24), Size = new Vec3(0.32, 0.42, 0.28) });
            list.Add(new BoxElement { Material = "accent_orange", Layer = stowLayer, Position = rear + new Vec3(-0.24, 0.18, -0.24), Size = new Vec3(0.32, 0.42, 0.28) });
            list.Add(new BoxElement { Material = spec.EraMaterial, Layer = stowLayer, Position = rear + new Vec3(0.45, 0.16, -0.24), Size = new Vec3(0.75, 0.34, 0.32) });

            // Front armored mudguards
            Vec3 propR = mounts.TryGetValue(VehicleHardpoints.PropulsionRight, out var pr) ? pr : new Vec3(1.45, 0.95, 0);
            foreach (double s in new[] { -1.0, 1.0 })
            {
                list.Add(new BoxElement { Material = spec.HardwareMaterial, Layer = stowLayer, Position = new Vec3(s * System.Math.Abs(propR.X), propR.Y + 0.48, glacis.Z + 0.52), Size = new Vec3(0.68, 0.08, 0.72), RotationDeg = new Vec3(18, 0, 0) });
            }
        }

        if (spec.IncludeInteriorCrew)
        {
            list.AddRange(BuildInteriorCrewCompartment(mounts));
        }

        return list;
    }

    /// <summary>
    /// Drops a cutaway-ready interior crew compartment (driver station, gunner/commander seats,
    /// turret ammo carousel, and rear powerpack engine block) onto the 'interior' layer.
    /// </summary>
    public static List<TdcadElement> BuildInteriorCrewCompartment(Dictionary<string, Vec3> mounts)
    {
        const string layer = "interior";
        Vec3 driver = mounts.TryGetValue(VehicleHardpoints.InteriorDriver, out var d) ? d : new Vec3(0, 0.65, 1.45);
        Vec3 crew = mounts.TryGetValue(VehicleHardpoints.InteriorCrew, out var c) ? c : new Vec3(0, 0.65, 0.15);
        Vec3 eng = mounts.TryGetValue(VehicleHardpoints.InteriorEngine, out var e) ? e : new Vec3(0, 0.65, -2.05);

        return
        [
            new LayerDef { Name = layer, Hidden = false },
            // Driver reclined seat + control console
            new BoxElement { Material = "hull_dark", Layer = layer, Position = driver + new Vec3(0, 0.18, 0), Size = new Vec3(0.55, 0.12, 0.68) },
            new BoxElement { Material = "hull_dark", Layer = layer, Position = driver + new Vec3(0, 0.42, -0.28), Size = new Vec3(0.52, 0.56, 0.12), RotationDeg = new Vec3(-28, 0, 0) },
            new BoxElement { Material = "glow_cyan", Layer = layer, Position = driver + new Vec3(0, 0.46, 0.48), Size = new Vec3(0.42, 0.22, 0.08), RotationDeg = new Vec3(22, 0, 0) },

            // Turret basket ring + Gunner (L) & Commander (R) seats + Ammo Carousel
            new CylElement { Material = "hull_gray", Layer = layer, Position = crew + new Vec3(0, 0.06, 0), Radius = 0.96, Length = 0.10, Segments = 18 },
            new BoxElement { Material = "hull_dark", Layer = layer, Position = crew + new Vec3(-0.44, 0.42, -0.10), Size = new Vec3(0.46, 0.64, 0.48) },
            new BoxElement { Material = "hull_dark", Layer = layer, Position = crew + new Vec3( 0.44, 0.42, -0.10), Size = new Vec3(0.46, 0.64, 0.48) },
            new CylElement { Material = "accent_orange", Layer = layer, Position = crew + new Vec3(0, 0.22, -0.58), Radius = 0.42, Length = 0.34, Segments = 12 }, // Ammo drum

            // Rear turbine/fusion powerpack engine block + twin radiator fans + glowing core
            new BoxElement { Material = "hull_dark", Layer = layer, Position = eng + new Vec3(0, 0.38, 0), Size = new Vec3(1.55, 0.72, 1.55) },
            new CylElement { Material = "glow_amber", Layer = layer, Position = eng + new Vec3(0, 0.40, 0), Radius = 0.34, Length = 1.62, Segments = 14, RotationDeg = new Vec3(90, 0, 0) },
            new CylElement { Material = "hull_gray", Layer = layer, Position = eng + new Vec3(-0.48, 0.76, -0.15), Radius = 0.32, Length = 0.10, Segments = 14 },
            new CylElement { Material = "hull_gray", Layer = layer, Position = eng + new Vec3( 0.48, 0.76, -0.15), Radius = 0.32, Length = 0.10, Segments = 14 }
        ];
    }

    /// <summary>
    /// Appends 3D Turret Traverse Sweep Ring, Gun Elevation/Depression Arcs (-10° to +25°),
    /// and 30° Terrain Approach/Departure Slope Clearance Guides to the Vehicle Mode overlay!
    /// </summary>
    public static void AppendVehicleOverlayGuides(ReferenceOverlayData overlay, Vec3? turretMount)
    {
        // 1. 30-degree approach & departure terrain slope ramps at front (+3.5m) & rear (-3.5m)
        double slopeRad = 30.0 * System.Math.PI / 180.0;
        double run = 2.4;
        double rise = run * System.Math.Tan(slopeRad);
        foreach (double sx in new[] { -1.5, 1.5 })
        {
            overlay.Lines.Add(new OverlayLine(new Vec3(sx, 0, 3.2), new Vec3(sx, rise, 3.2 + run), 0.25f, 0.95f, 0.55f, 0.65f));
            overlay.Lines.Add(new OverlayLine(new Vec3(sx, 0, -3.2), new Vec3(sx, rise, -3.2 - run), 0.25f, 0.95f, 0.55f, 0.65f));
        }

        if (!turretMount.HasValue) return;
        Vec3 t = turretMount.Value + new Vec3(0, 0.58, 0);

        // 2. 360-degree Turret Traverse Sweep Ring (radius 2.2m — catches bustle/deck collisions!)
        const int segs = 32;
        double ringR = 2.2;
        for (int i = 0; i < segs; i++)
        {
            double a0 = 2.0 * System.Math.PI * i / segs;
            double a1 = 2.0 * System.Math.PI * (i + 1) / segs;
            overlay.Lines.Add(new OverlayLine(
                t + new Vec3(System.Math.Cos(a0) * ringR, 0, System.Math.Sin(a0) * ringR),
                t + new Vec3(System.Math.Cos(a1) * ringR, 0, System.Math.Sin(a1) * ringR),
                0.28f, 0.88f, 1.0f, 0.72f));
        }

        // 3. Gun Depression (-10 deg amber warning check!) & Elevation (+25 deg cyan arc)
        double rayLen = 5.4;
        double depRad = -10.0 * System.Math.PI / 180.0;
        double elevRad = 25.0 * System.Math.PI / 180.0;
        Vec3 pDep = t + new Vec3(0, System.Math.Sin(depRad) * rayLen, System.Math.Cos(depRad) * rayLen);
        Vec3 pFlat = t + new Vec3(0, 0, rayLen);
        Vec3 pElev = t + new Vec3(0, System.Math.Sin(elevRad) * rayLen, System.Math.Cos(elevRad) * rayLen);

        overlay.Lines.Add(new OverlayLine(t, pDep, 1.0f, 0.65f, 0.18f, 0.85f));
        overlay.Lines.Add(new OverlayLine(t, pFlat, 0.35f, 0.95f, 0.60f, 0.65f));
        overlay.Lines.Add(new OverlayLine(t, pElev, 0.35f, 0.90f, 1.0f, 0.75f));

        // Arc connecting -10 deg through +25 deg
        const int arcSteps = 10;
        for (int i = 0; i < arcSteps; i++)
        {
            double a0 = depRad + (elevRad - depRad) * i / arcSteps;
            double a1 = depRad + (elevRad - depRad) * (i + 1) / arcSteps;
            overlay.Lines.Add(new OverlayLine(
                t + new Vec3(0, System.Math.Sin(a0) * rayLen, System.Math.Cos(a0) * rayLen),
                t + new Vec3(0, System.Math.Sin(a1) * rayLen, System.Math.Cos(a1) * rayLen),
                1.0f, 0.80f, 0.25f, 0.70f));
        }
    }
}
