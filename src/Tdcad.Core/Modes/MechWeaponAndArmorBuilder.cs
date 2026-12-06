using Tdcad.Core.Document;
using Tdcad.Core.Math;

namespace Tdcad.Core.Modes;

public enum MechWeaponType
{
    ShoulderLrmPod,
    RotaryAutocannon,
    ParticleCannonPpc,
    GaussRifle,
    DualLaserPod,
    ArmoredBattleFist
}

public enum MechMountSlot
{
    ShouldersBoth,
    ArmsBoth,
    LeftShoulder,
    RightShoulder,
    LeftArm,
    RightArm,
    DorsalHead
}

public sealed class MechWeaponSpec
{
    public MechWeaponType WeaponType { get; set; } = MechWeaponType.ShoulderLrmPod;
    public MechMountSlot MountSlot { get; set; } = MechMountSlot.ShouldersBoth;
    public double Scale { get; set; } = 1.0;
    public double PitchDeg { get; set; } = 0.0;
    public bool IncludeShieldOnFist { get; set; } = true;
    public string ArmorMaterial { get; set; } = "hull_gray";
    public string GunMaterial { get; set; } = "hull_dark";
    public string AccentMaterial { get; set; } = "accent_orange";
    public string GlowMaterial { get; set; } = "glow_cyan";
    public string Layer { get; set; } = "mech_weapons";
}

public sealed class MechInternalBaySpec
{
    public bool IncludeLeftTorsoBay { get; set; } = true;
    public bool IncludeRightTorsoBay { get; set; } = true;
    public bool IncludeCenterTorsoBay { get; set; } = false;
    public int TubesPerBay { get; set; } = 6; // 6 (SRM-6), 10 (LRM-10), 15 (LRM-15)
    public double Scale { get; set; } = 1.0;
    public string ArmorMaterial { get; set; } = "hull_gray";
    public string DarkMaterial { get; set; } = "hull_dark";
    public string WarheadMaterial { get; set; } = "accent_orange";
}

public sealed class MechSystemsSpec
{
    public bool IncludeJumpJets { get; set; } = true;
    public int JumpJetNozzleCount { get; set; } = 4; // 2 or 4
    public bool IncludeHeatsinkFins { get; set; } = true;
    public bool IncludeSensorMast { get; set; } = true;
    public bool IncludeCockpitRollCage { get; set; } = true;
    public double Scale { get; set; } = 1.0;
    public string ArmorMaterial { get; set; } = "hull_gray";
    public string DarkMaterial { get; set; } = "hull_dark";
    public string AccentMaterial { get; set; } = "accent_orange";
    public string GlowMaterial { get; set; } = "glow_cyan";
    public string Layer { get; set; } = "mech_systems";
}

public static class MechWeaponAndArmorBuilder
{
    public static List<TdcadElement> BuildExternalWeapons(
        MechWeaponSpec spec,
        Dictionary<string, Vec3> mounts)
    {
        var outEls = new List<TdcadElement>();

        var anchors = ResolveAnchors(spec.MountSlot, mounts);
        double s = System.Math.Clamp(spec.Scale, 0.4, 2.5);

        foreach (var (anchor, side) in anchors)
        {
            var local = new List<GeometryElement>();
            switch (spec.WeaponType)
            {
                case MechWeaponType.ShoulderLrmPod:
                    BuildLrmPodLocal(local, spec, s, side);
                    break;
                case MechWeaponType.RotaryAutocannon:
                    BuildRotaryAutocannonLocal(local, spec, s, side);
                    break;
                case MechWeaponType.ParticleCannonPpc:
                    BuildPpcLocal(local, spec, s, side);
                    break;
                case MechWeaponType.GaussRifle:
                    BuildGaussRifleLocal(local, spec, s, side);
                    break;
                case MechWeaponType.DualLaserPod:
                    BuildDualLaserPodLocal(local, spec, s, side);
                    break;
                case MechWeaponType.ArmoredBattleFist:
                    BuildBattleFistLocal(local, spec, s, side);
                    break;
            }

            var xform = Mat4.Translation(anchor) * Mat4.RotationX(spec.PitchDeg);
            foreach (var el in local)
                outEls.Add(TransformElement(el, xform));
        }

        return outEls;
    }

    public static List<TdcadElement> BuildInternalMissileBays(
        MechInternalBaySpec spec,
        Dictionary<string, Vec3> mounts)
    {
        var outEls = new List<TdcadElement>
        {
            new LayerDef { Name = "mech_bays_open", Hidden = false },
            new LayerDef { Name = "mech_bays_closed", Hidden = true }
        };

        double s = System.Math.Clamp(spec.Scale, 0.5, 2.2);
        var bays = new List<(string label, Vec3 anchor)>();

        if (spec.IncludeLeftTorsoBay)
        {
            Vec3 pos = mounts.TryGetValue(MechHardpoints.TorsoLeft, out var m)
                ? m + new Vec3(0, 0.15 * s, 0.12 * s)
                : new Vec3(-1.35, 7.6, 1.85);
            bays.Add(("LT", pos));
        }
        if (spec.IncludeRightTorsoBay)
        {
            Vec3 pos = mounts.TryGetValue(MechHardpoints.TorsoRight, out var m)
                ? m + new Vec3(0, 0.15 * s, 0.12 * s)
                : new Vec3(1.35, 7.6, 1.85);
            bays.Add(("RT", pos));
        }
        if (spec.IncludeCenterTorsoBay)
        {
            Vec3 pos = mounts.TryGetValue(MechHardpoints.TorsoCenter, out var m)
                ? m + new Vec3(0, -0.35 * s, 0.18 * s)
                : new Vec3(0.0, 7.2, 2.05);
            bays.Add(("CT", pos));
        }

        int tubes = System.Math.Clamp(spec.TubesPerBay, 4, 20);
        int cols = tubes <= 6 ? 3 : (tubes <= 12 ? 4 : 5);
        int rows = (int)System.Math.Ceiling(tubes / (double)cols);

        double bayW = (0.30 * cols + 0.22) * s;
        double bayH = (0.28 * rows + 0.22) * s;
        double bayD = 0.42 * s;

        foreach (var (_, anchor) in bays)
        {
            // OPEN LAYER: Recessed cavity, missile tube array, warhead tips, and hinged open doors!
            outEls.Add(new BoxElement { Material = spec.DarkMaterial, Layer = "mech_bays_open", Position = anchor + new Vec3(0, 0, -bayD * 0.35), Size = new Vec3(bayW, bayH, bayD * 0.7) });
            // Outer armor bezel frame
            outEls.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = "mech_bays_open", Position = anchor + new Vec3(0, bayH * 0.5 + 0.06 * s, 0), Size = new Vec3(bayW + 0.16 * s, 0.12 * s, 0.22 * s) });
            outEls.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = "mech_bays_open", Position = anchor + new Vec3(0, -bayH * 0.5 - 0.06 * s, 0), Size = new Vec3(bayW + 0.16 * s, 0.12 * s, 0.22 * s) });

            int placed = 0;
            for (int r = 0; r < rows && placed < tubes; r++)
            {
                double ry = ((rows - 1) * 0.5 - r) * 0.26 * s;
                for (int c = 0; c < cols && placed < tubes; c++)
                {
                    double cx = (c - (cols - 1) * 0.5) * 0.28 * s;
                    Vec3 tPos = anchor + new Vec3(cx, ry, 0.04 * s);
                    // Launch tube collar
                    outEls.Add(new CylElement { Material = spec.DarkMaterial, Layer = "mech_bays_open", Position = tPos, Radius = 0.105 * s, Length = 0.28 * s, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
                    // Missile warhead nose cone peeking out
                    outEls.Add(new CylElement { Material = spec.WarheadMaterial, Layer = "mech_bays_open", Position = tPos + new Vec3(0, 0, 0.13 * s), Radius = 0.072 * s, Length = 0.14 * s, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
                    placed++;
                }
            }

            // Hinged open twin armored bay doors (swung outward 115 degrees!)
            double doorW = bayW * 0.5;
            outEls.Add(new BoxElement
            {
                Material = spec.ArmorMaterial,
                Layer = "mech_bays_open",
                Position = anchor + new Vec3(-bayW * 0.56, 0, doorW * 0.45),
                Size = new Vec3(0.08 * s, bayH, doorW),
                RotationDeg = new Vec3(0, -25, 0)
            });
            outEls.Add(new BoxElement
            {
                Material = spec.ArmorMaterial,
                Layer = "mech_bays_open",
                Position = anchor + new Vec3(bayW * 0.56, 0, doorW * 0.45),
                Size = new Vec3(0.08 * s, bayH, doorW),
                RotationDeg = new Vec3(0, 25, 0)
            });

            // CLOSED LAYER: Flush-sealed armored bay doors + accent hazard stripe
            outEls.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = "mech_bays_closed", Position = anchor + new Vec3(-doorW * 0.5 - 0.015 * s, 0, 0.08 * s), Size = new Vec3(doorW - 0.03 * s, bayH + 0.10 * s, 0.14 * s) });
            outEls.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = "mech_bays_closed", Position = anchor + new Vec3(doorW * 0.5 + 0.015 * s, 0, 0.08 * s), Size = new Vec3(doorW - 0.03 * s, bayH + 0.10 * s, 0.14 * s) });
            outEls.Add(new BoxElement { Material = spec.DarkMaterial, Layer = "mech_bays_closed", Position = anchor + new Vec3(0, 0, 0.11 * s), Size = new Vec3(0.05 * s, bayH + 0.08 * s, 0.12 * s) });
            outEls.Add(new BoxElement { Material = spec.WarheadMaterial, Layer = "mech_bays_closed", Position = anchor + new Vec3(0, -bayH * 0.36, 0.15 * s), Size = new Vec3(bayW * 0.78, 0.09 * s, 0.04 * s) });
        }

        return outEls;
    }

    public static List<TdcadElement> BuildJumpJetsAndSystems(
        MechSystemsSpec spec,
        Dictionary<string, Vec3> mounts)
    {
        var outEls = new List<TdcadElement>();

        double s = System.Math.Clamp(spec.Scale, 0.5, 2.2);
        Vec3 backAnchor = mounts.TryGetValue(MechHardpoints.BackJets, out var bj) ? bj : new Vec3(0, 7.6, -1.9);
        Vec3 headAnchor = mounts.TryGetValue(MechHardpoints.Head, out var hd) ? hd : new Vec3(0, 9.5, 0.3);

        // 1. Dorsal Jump-Jet Thruster Pack
        if (spec.IncludeJumpJets)
        {
            outEls.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = backAnchor + new Vec3(0, 0.1 * s, -0.45 * s), Size = new Vec3(2.3 * s, 1.9 * s, 0.9 * s) });
            outEls.Add(new WedgeElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = backAnchor + new Vec3(0, 1.25 * s, -0.45 * s), Size = new Vec3(2.1 * s, 0.55 * s, 0.85 * s), RotationDeg = new Vec3(0, 180, 0) });

            int n = spec.JumpJetNozzleCount <= 2 ? 2 : 4;
            double[] xOffsets = n == 2 ? [-0.65 * s, 0.65 * s] : [-0.88 * s, -0.32 * s, 0.32 * s, 0.88 * s];
            foreach (double ox in xOffsets)
            {
                Vec3 nozPos = backAnchor + new Vec3(ox, -0.88 * s, -0.62 * s);
                // Armored gimbal nozzle bell angled slightly aft (-22 deg around X)
                outEls.Add(new CylElement { Material = spec.DarkMaterial, Layer = spec.Layer, Position = nozPos, Radius = 0.24 * s, Length = 0.72 * s, Segments = 14, RotationDeg = new Vec3(-22, 0, 0) });
                // Glowing plasma thrust core
                outEls.Add(new CylElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = nozPos + new Vec3(0, -0.36 * s, -0.14 * s), Radius = 0.17 * s, Length = 0.32 * s, Segments = 12, RotationDeg = new Vec3(-22, 0, 0) });
            }
        }

        // 2. Double Heatsink Radiator Fin Arrays (left + right upper dorsal vents)
        if (spec.IncludeHeatsinkFins)
        {
            foreach (double side in new[] { -1.0, 1.0 })
            {
                Vec3 bankBase = backAnchor + new Vec3(side * 1.45 * s, 0.72 * s, -0.22 * s);
                outEls.Add(new BoxElement { Material = spec.DarkMaterial, Layer = spec.Layer, Position = bankBase, Size = new Vec3(0.55 * s, 1.15 * s, 0.68 * s) });
                for (int i = 0; i < 5; i++)
                {
                    double fy = -0.42 * s + i * 0.21 * s;
                    outEls.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = bankBase + new Vec3(side * 0.10 * s, fy, -0.28 * s), Size = new Vec3(0.62 * s, 0.06 * s, 0.42 * s), RotationDeg = new Vec3(18, 0, 0) });
                }
                // Warm thermal glow core inside vent
                outEls.Add(new BoxElement { Material = spec.AccentMaterial, Layer = spec.Layer, Position = bankBase + new Vec3(0, 0, -0.26 * s), Size = new Vec3(0.32 * s, 0.85 * s, 0.08 * s) });
            }
        }

        // 3. Tactical Sensor Mast, ECM Pod & Whip Antenna
        if (spec.IncludeSensorMast)
        {
            Vec3 mastBase = headAnchor + new Vec3(-0.78 * s, 0.55 * s, -0.25 * s);
            outEls.Add(new BoxElement { Material = spec.DarkMaterial, Layer = spec.Layer, Position = mastBase, Size = new Vec3(0.36 * s, 0.42 * s, 0.48 * s) });
            outEls.Add(new CylElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = mastBase + new Vec3(0, 0.45 * s, 0), Radius = 0.09 * s, Length = 0.72 * s, Segments = 10 });
            // Dish / FLIR optic pod
            outEls.Add(new CylElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = mastBase + new Vec3(0, 0.85 * s, 0.08 * s), Radius = 0.28 * s, Length = 0.14 * s, Segments = 16, RotationDeg = new Vec3(75, 0, 0) });
            outEls.Add(new CylElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = mastBase + new Vec3(0, 0.85 * s, 0.16 * s), Radius = 0.11 * s, Length = 0.08 * s, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
            // Tall comm whip antenna on opposite side
            Vec3 antBase = headAnchor + new Vec3(0.76 * s, 0.35 * s, -0.45 * s);
            outEls.Add(new CylElement { Material = spec.DarkMaterial, Layer = spec.Layer, Position = antBase + new Vec3(0, 1.1 * s, -0.15 * s), Radius = 0.03 * s, Length = 2.2 * s, Segments = 8, RotationDeg = new Vec3(-8, 0, 0) });
        }

        // 4. Reinforced Cockpit Roll-Cage / Brow Guard
        if (spec.IncludeCockpitRollCage)
        {
            Vec3 browPos = headAnchor + new Vec3(0, 0.35 * s, 0.65 * s);
            outEls.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = browPos, Size = new Vec3(1.55 * s, 0.16 * s, 0.55 * s), RotationDeg = new Vec3(12, 0, 0) });
            foreach (double side in new[] { -0.72 * s, 0.72 * s })
                outEls.Add(new CylElement { Material = spec.DarkMaterial, Layer = spec.Layer, Position = headAnchor + new Vec3(side, -0.05 * s, 0.82 * s), Radius = 0.055 * s, Length = 0.86 * s, Segments = 8, RotationDeg = new Vec3(-12, 0, 0) });
        }

        return outEls;
    }

    /// <summary>
    /// Auto-routes either a 2-stage telescoping hydraulic actuator piston OR a catenary drooping
    /// armored power-cable bundle cleanly between any two 3D points!
    /// </summary>
    public static List<TdcadElement> BuildHydraulicOrCableConnector(
        Vec3 a,
        Vec3 b,
        bool isCableBundle,
        double radius = 0.11,
        double cableDroop = 0.45,
        string barrelMat = "hull_dark",
        string rodMat = "metal_chrome",
        string layer = "mech_hydraulics")
    {
        var outEls = new List<TdcadElement>();

        var geom = new List<GeometryElement>();
        if (!isCableBundle)
        {
            MechChassisBuilder.AddHydraulicPiston(geom, a, b, System.Math.Max(0.03, radius), barrelMat, rodMat, layer);
        }
        else
        {
            const int segments = 10;
            double r = System.Math.Max(0.03, radius);
            double droop = System.Math.Max(0.0, cableDroop);

            // Terminal socket collars at both ends
            geom.Add(new BoxElement { Material = barrelMat, Layer = layer, Position = a, Size = new Vec3(r * 2.6, r * 2.6, r * 2.6) });
            geom.Add(new BoxElement { Material = barrelMat, Layer = layer, Position = b, Size = new Vec3(r * 2.6, r * 2.6, r * 2.6) });

            Vec3 prev = a;
            for (int i = 1; i <= segments; i++)
            {
                double t = i / (double)segments;
                // Parabolic catenary droop: 4*t*(1-t) peaks at 1.0 at t=0.5
                double sag = droop * 4.0 * t * (1.0 - t);
                Vec3 next = Vec3.Lerp(a, b, t) + new Vec3(0, -sag, 0);

                Vec3 delta = next - prev;
                double len = delta.Length;
                if (len > 1e-4)
                {
                    Vec3 dir = delta / len;
                    Vec3 refV = System.Math.Abs(dir.Y) < 0.9 ? Vec3.UnitY : Vec3.UnitX;
                    Vec3 right = Vec3.Cross(refV, dir).Normalized();
                    Vec3 fwd = Vec3.Cross(dir, right).Normalized();
                    Vec3 rot = Mat4.FromBasis((prev + next) * 0.5, right, dir, fwd).ExtractEulerDeg();

                    // Alternating ribbed conduit sleeves for authentic armored hose look
                    string segMat = (i % 2 == 0) ? barrelMat : rodMat;
                    double segRadius = (i % 2 == 0) ? r : r * 0.86;
                    geom.Add(new CylElement
                    {
                        Material = segMat,
                        Layer = layer,
                        Position = (prev + next) * 0.5,
                        Radius = segRadius,
                        Length = len * 1.08,
                        Segments = 10,
                        RotationDeg = rot
                    });
                }
                prev = next;
            }
        }

        outEls.AddRange(geom);
        return outEls;
    }

    /// <summary>
    /// Appends the live 3D Mech Center-of-Gravity Plumb Line &amp; Convex Support Footprint Polygon
    /// onto the viewport ReferenceOverlayData so the designer can see balance at a glance in 3D!
    /// </summary>
    public static void AppendMechStabilityOverlay(ReferenceOverlayData d, MechStabilityReport stability)
    {
        float r = stability.IsStaticallyStable ? 0.25f : 1.00f;
        float g = stability.IsStaticallyStable ? 0.95f : 0.30f;
        float b = stability.IsStaticallyStable ? 0.45f : 0.20f;
        const double groundY = 0.04;

        // 1. Convex-Hull Support Footprint Polygon on ground plane
        var poly = stability.FootprintPolygonXZ;
        if (poly.Count >= 3)
        {
            Vec2 centroid = Vec2.Zero;
            foreach (var p in poly) centroid += p;
            centroid = new Vec2(centroid.X / poly.Count, centroid.Y / poly.Count);
            Vec3 c3 = new(centroid.X, groundY, centroid.Y);

            for (int i = 0; i < poly.Count; i++)
            {
                var p0 = poly[i];
                var p1 = poly[(i + 1) % poly.Count];
                Vec3 v0 = new(p0.X, groundY, p0.Y);
                Vec3 v1 = new(p1.X, groundY, p1.Y);
                d.Lines.Add(new OverlayLine(v0, v1, r, g, b, 0.92f));
                // Subtle diagonal spiderweb lines to polygon centroid
                d.Lines.Add(new OverlayLine(v0, c3, r, g, b, 0.28f));
            }
        }

        // 2. Center of Gravity 3D Crosshair + Plumb Line straight down to ground plane
        Vec3 cg = stability.CenterOfGravity;
        Vec3 cgGround = new(cg.X, groundY, cg.Z);

        // Plumb line
        d.Lines.Add(new OverlayLine(cg, cgGround, r, g, b, 0.95f));

        // 3D CG diamond crosshair
        const double arm = 0.55;
        d.Lines.Add(new OverlayLine(cg - Vec3.UnitX * arm, cg + Vec3.UnitX * arm, 1.0f, 0.92f, 0.25f, 0.95f));
        d.Lines.Add(new OverlayLine(cg - Vec3.UnitY * arm, cg + Vec3.UnitY * arm, 1.0f, 0.92f, 0.25f, 0.95f));
        d.Lines.Add(new OverlayLine(cg - Vec3.UnitZ * arm, cg + Vec3.UnitZ * arm, 1.0f, 0.92f, 0.25f, 0.95f));
        d.GhostBoxes.Add(new OverlayBox(cg, new Vec3(0.36, 0.36, 0.36), new Vec3(0, 45, 0), 1.0f, 0.85f, 0.20f, 0.45f));

        // Ground-plane target reticle + ring around projected CG
        const double retR = 0.48;
        d.Lines.Add(new OverlayLine(cgGround - Vec3.UnitX * (retR * 1.4), cgGround + Vec3.UnitX * (retR * 1.4), r, g, b, 0.95f));
        d.Lines.Add(new OverlayLine(cgGround - Vec3.UnitZ * (retR * 1.4), cgGround + Vec3.UnitZ * (retR * 1.4), r, g, b, 0.95f));
        const int ringSegs = 16;
        for (int i = 0; i < ringSegs; i++)
        {
            double a0 = i * 2.0 * System.Math.PI / ringSegs;
            double a1 = (i + 1) * 2.0 * System.Math.PI / ringSegs;
            Vec3 q0 = cgGround + new Vec3(System.Math.Cos(a0) * retR, 0, System.Math.Sin(a0) * retR);
            Vec3 q1 = cgGround + new Vec3(System.Math.Cos(a1) * retR, 0, System.Math.Sin(a1) * retR);
            d.Lines.Add(new OverlayLine(q0, q1, r, g, b, 0.90f));
        }
    }

    private static List<(Vec3 anchor, double side)> ResolveAnchors(
        MechMountSlot slot,
        Dictionary<string, Vec3> mounts)
    {
        Vec3 Get(string name, Vec3 fallback) => mounts.TryGetValue(name, out var v) ? v : fallback;

        return slot switch
        {
            MechMountSlot.ShouldersBoth =>
            [
                (Get(MechHardpoints.ShoulderLeft, new Vec3(-2.1, 9.2, 0.2)), -1.0),
                (Get(MechHardpoints.ShoulderRight, new Vec3(2.1, 9.2, 0.2)), 1.0)
            ],
            MechMountSlot.ArmsBoth =>
            [
                (Get(MechHardpoints.ArmLeft, new Vec3(-2.6, 6.8, 1.4)), -1.0),
                (Get(MechHardpoints.ArmRight, new Vec3(2.6, 6.8, 1.4)), 1.0)
            ],
            MechMountSlot.LeftShoulder => [(Get(MechHardpoints.ShoulderLeft, new Vec3(-2.1, 9.2, 0.2)), -1.0)],
            MechMountSlot.RightShoulder => [(Get(MechHardpoints.ShoulderRight, new Vec3(2.1, 9.2, 0.2)), 1.0)],
            MechMountSlot.LeftArm => [(Get(MechHardpoints.ArmLeft, new Vec3(-2.6, 6.8, 1.4)), -1.0)],
            MechMountSlot.RightArm => [(Get(MechHardpoints.ArmRight, new Vec3(2.6, 6.8, 1.4)), 1.0)],
            MechMountSlot.DorsalHead =>
            [
                (mounts.TryGetValue(MechHardpoints.Head, out var h)
                    ? h + new Vec3(0, 0.95, -0.25)
                    : Get(MechHardpoints.TorsoCenter, new Vec3(0, 9.8, 0.0)), 1.0)
            ],
            _ => [(new Vec3(2.1, 9.2, 0.2), 1.0)]
        };
    }

    private static void BuildLrmPodLocal(List<GeometryElement> g, MechWeaponSpec spec, double s, double side)
    {
        // Mounting strut pylon
        g.Add(new BoxElement { Material = spec.GunMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.28 * s, 0), Size = new Vec3(0.45 * s, 0.65 * s, 0.72 * s) });
        // Main armored ear-box pod (Timber Wolf / Mad Cat silhouette)
        Vec3 podCenter = new(side * 0.12 * s, 1.05 * s, 0.12 * s);
        g.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = podCenter, Size = new Vec3(1.38 * s, 1.18 * s, 1.85 * s) });
        // Sloped top cowling & rear exhaust baffle
        g.Add(new WedgeElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = podCenter + new Vec3(0, 0.76 * s, -0.05 * s), Size = new Vec3(1.32 * s, 0.34 * s, 1.75 * s) });
        g.Add(new BoxElement { Material = spec.GunMaterial, Layer = spec.Layer, Position = podCenter + new Vec3(0, 0, -0.96 * s), Size = new Vec3(1.15 * s, 0.92 * s, 0.16 * s) });
        // Dark recessed launch face
        g.Add(new BoxElement { Material = spec.GunMaterial, Layer = spec.Layer, Position = podCenter + new Vec3(0, 0, 0.92 * s), Size = new Vec3(1.22 * s, 1.02 * s, 0.10 * s) });
        // 3x5 LRM-15 missile warhead grid
        for (int r = 0; r < 3; r++)
        {
            double ry = (1 - r) * 0.28 * s;
            for (int c = 0; c < 5; c++)
            {
                double cx = (c - 2) * 0.22 * s;
                g.Add(new CylElement { Material = spec.AccentMaterial, Layer = spec.Layer, Position = podCenter + new Vec3(cx, ry, 0.99 * s), Radius = 0.068 * s, Length = 0.14 * s, Segments = 8, RotationDeg = new Vec3(90, 0, 0) });
            }
        }
    }

    private static void BuildRotaryAutocannonLocal(List<GeometryElement> g, MechWeaponSpec spec, double s, double side)
    {
        // Heavy receiver + ammo drum
        g.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.05 * s, 0.35 * s), Size = new Vec3(0.82 * s, 0.88 * s, 1.55 * s) });
        g.Add(new CylElement { Material = spec.GunMaterial, Layer = spec.Layer, Position = new Vec3(side * 0.45 * s, -0.18 * s, 0.10 * s), Radius = 0.38 * s, Length = 0.56 * s, Segments = 14, RotationDeg = new Vec3(0, 0, 90) });
        // Perforated cooling shroud
        g.Add(new CylElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.05 * s, 1.55 * s), Radius = 0.36 * s, Length = 0.95 * s, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        // 6-barrel Gatling rotary cluster
        for (int i = 0; i < 6; i++)
        {
            double ang = i * System.Math.PI / 3.0;
            double bx = System.Math.Cos(ang) * 0.19 * s;
            double by = 0.05 * s + System.Math.Sin(ang) * 0.19 * s;
            g.Add(new CylElement { Material = spec.GunMaterial, Layer = spec.Layer, Position = new Vec3(bx, by, 2.35 * s), Radius = 0.058 * s, Length = 2.65 * s, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
        }
        // Twin barrel clamp rings
        g.Add(new CylElement { Material = spec.AccentMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.05 * s, 2.60 * s), Radius = 0.28 * s, Length = 0.16 * s, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = spec.GunMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.05 * s, 3.45 * s), Radius = 0.28 * s, Length = 0.20 * s, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
    }

    private static void BuildPpcLocal(List<GeometryElement> g, MechWeaponSpec spec, double s, double side)
    {
        // Capacitor housing
        g.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.08 * s, 0.25 * s), Size = new Vec3(0.92 * s, 0.92 * s, 1.50 * s) });
        // Twin armored upper/lower containment shrouds
        g.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.34 * s, 1.85 * s), Size = new Vec3(0.58 * s, 0.22 * s, 2.25 * s) });
        g.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(0, -0.18 * s, 1.85 * s), Size = new Vec3(0.58 * s, 0.22 * s, 2.25 * s) });
        // Glowing plasma accelerator core + 4 magnetic field rings
        g.Add(new CylElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.08 * s, 1.85 * s), Radius = 0.16 * s, Length = 2.35 * s, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        for (int i = 0; i < 4; i++)
        {
            double rz = 1.15 * s + i * 0.48 * s;
            g.Add(new CylElement { Material = spec.GunMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.08 * s, rz), Radius = 0.25 * s, Length = 0.12 * s, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        }
        // Heavy emitter muzzle collar
        g.Add(new CylElement { Material = spec.GunMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.08 * s, 3.12 * s), Radius = 0.30 * s, Length = 0.32 * s, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
    }

    private static void BuildGaussRifleLocal(List<GeometryElement> g, MechWeaponSpec spec, double s, double side)
    {
        // Massive magnetic breech + capacitor box
        g.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.10 * s, 0.30 * s), Size = new Vec3(0.95 * s, 1.05 * s, 1.85 * s) });
        g.Add(new BoxElement { Material = spec.AccentMaterial, Layer = spec.Layer, Position = new Vec3(side * 0.48 * s, 0.10 * s, 0.30 * s), Size = new Vec3(0.08 * s, 0.25 * s, 1.40 * s) });
        // Long twin electromagnetic rail bars (upper & lower)
        g.Add(new BoxElement { Material = spec.GunMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.30 * s, 2.65 * s), Size = new Vec3(0.32 * s, 0.20 * s, 3.40 * s) });
        g.Add(new BoxElement { Material = spec.GunMaterial, Layer = spec.Layer, Position = new Vec3(0, -0.10 * s, 2.65 * s), Size = new Vec3(0.32 * s, 0.20 * s, 3.40 * s) });
        // Recessed glowing induction channel
        g.Add(new BoxElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.10 * s, 2.55 * s), Size = new Vec3(0.14 * s, 0.16 * s, 3.10 * s) });
        // Armored side cheek plates
        g.Add(new WedgeElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.46 * s, 1.90 * s), Size = new Vec3(0.55 * s, 0.24 * s, 1.65 * s) });
        // Muzzle brake
        g.Add(new BoxElement { Material = spec.GunMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.10 * s, 4.38 * s), Size = new Vec3(0.50 * s, 0.62 * s, 0.35 * s) });
    }

    private static void BuildDualLaserPodLocal(List<GeometryElement> g, MechWeaponSpec spec, double s, double side)
    {
        // Sleek armored twin laser shroud
        g.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.05 * s, 0.65 * s), Size = new Vec3(0.95 * s, 0.65 * s, 1.85 * s) });
        g.Add(new WedgeElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.48 * s, 0.60 * s), Size = new Vec3(0.88 * s, 0.22 * s, 1.70 * s) });
        // Dual emitter barrels + glowing emitter lenses
        foreach (double ox in new[] { -0.24 * s, 0.24 * s })
        {
            g.Add(new CylElement { Material = spec.GunMaterial, Layer = spec.Layer, Position = new Vec3(ox, 0.05 * s, 1.85 * s), Radius = 0.14 * s, Length = 0.82 * s, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = new Vec3(ox, 0.05 * s, 2.26 * s), Radius = 0.095 * s, Length = 0.08 * s, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
        }
    }

    private static void BuildBattleFistLocal(List<GeometryElement> g, MechWeaponSpec spec, double s, double side)
    {
        // Armored gauntlet cuff & palm
        g.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(0, 0, 0.42 * s), Size = new Vec3(0.86 * s, 0.78 * s, 0.96 * s) });
        // 4 articulated armored fingers curled into combat fist + thumb
        for (int i = 0; i < 4; i++)
        {
            double fx = (i - 1.5) * 0.20 * s;
            g.Add(new BoxElement { Material = spec.GunMaterial, Layer = spec.Layer, Position = new Vec3(fx, -0.10 * s, 1.02 * s), Size = new Vec3(0.15 * s, 0.46 * s, 0.34 * s) });
        }
        g.Add(new BoxElement { Material = spec.GunMaterial, Layer = spec.Layer, Position = new Vec3(-side * 0.48 * s, 0.08 * s, 0.86 * s), Size = new Vec3(0.18 * s, 0.24 * s, 0.42 * s) });
        // Twin underslung wrist medium lasers
        foreach (double ox in new[] { -0.18 * s, 0.18 * s })
        {
            g.Add(new CylElement { Material = spec.GunMaterial, Layer = spec.Layer, Position = new Vec3(ox, -0.46 * s, 0.65 * s), Radius = 0.075 * s, Length = 0.78 * s, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
            g.Add(new CylElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = new Vec3(ox, -0.46 * s, 1.05 * s), Radius = 0.05 * s, Length = 0.06 * s, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
        }
        // Optional angled forearm battle-shield
        if (spec.IncludeShieldOnFist)
        {
            g.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(side * 0.62 * s, 0.12 * s, 0.45 * s), Size = new Vec3(0.16 * s, 1.85 * s, 1.35 * s) });
            g.Add(new BoxElement { Material = spec.AccentMaterial, Layer = spec.Layer, Position = new Vec3(side * 0.72 * s, 0.12 * s, 0.45 * s), Size = new Vec3(0.05 * s, 1.55 * s, 0.22 * s) });
        }
    }

    private static GeometryElement TransformElement(GeometryElement el, Mat4 xform)
    {
        var clone = (GeometryElement)el.Clone();
        switch (clone)
        {
            case BoxElement b:
            {
                var m = xform * Mat4.FromTRS(b.Position, b.RotationDeg, Vec3.One);
                b.Position = xform.TransformPoint(b.Position);
                b.RotationDeg = m.ExtractEulerDeg();
                break;
            }
            case WedgeElement w:
            {
                var m = xform * Mat4.FromTRS(w.Position, w.RotationDeg, Vec3.One);
                w.Position = xform.TransformPoint(w.Position);
                w.RotationDeg = m.ExtractEulerDeg();
                break;
            }
            case CylElement c:
            {
                var m = xform * Mat4.FromTRS(c.Position, c.RotationDeg, Vec3.One);
                c.Position = xform.TransformPoint(c.Position);
                c.RotationDeg = m.ExtractEulerDeg();
                break;
            }
        }
        return clone;
    }
}
