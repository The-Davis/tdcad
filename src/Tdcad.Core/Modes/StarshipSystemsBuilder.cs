using Tdcad.Core.Document;
using Tdcad.Core.Math;

namespace Tdcad.Core.Modes;

public enum StarshipEngineStyle
{
    IonClusterBank,     // 2x2 or 3x2 capital ion thruster cluster
    HeavyFusionBells,   // Triple massive Star Destroyer / dreadnought fusion bells
    LinearWarpNacelles, // Twin pylon-mounted FTL warp nacelles
    RingDriveToroid,    // Radial toroidal Alcubierre / jump-ring drive
    OrganicBioTendrils  // Sculpted biomimetic plasma heart ringed by curving organic thruster tendrils
}

public enum StarshipBridgeStyle
{
    TerracedImperialTower, // Elevated armored tower with twin shield generator domes
    ArmoredCicCitadel,     // Low-profile naval warship armored bridge + radar mast
    ObservationDome,       // Panoramic explorer command dome + comms spire
    OrganicSpireCrest      // Swept biomimetic command crest & glowing bio-sensor crown
}

public enum StarshipTurretStyle
{
    QuadHeavyTurbolaser,
    TwinRailBattery,
    PointDefenseCluster,
    MissileVlsSiloBank,
    SpinalMacCannon
}

public sealed class StarshipEngineSpec
{
    public StarshipEngineStyle Style { get; set; } = StarshipEngineStyle.IonClusterBank;
    public double Scale { get; set; } = 1.0;
    public int Columns { get; set; } = 2; // 2 or 3
    public int Rows { get; set; } = 2;    // 1 or 2
    public string ArmorMaterial { get; set; } = "hull_gray";
    public string DarkMaterial { get; set; } = "hull_dark";
    public string GlowMaterial { get; set; } = "glow_cyan";
    public string Layer { get; set; } = "starship_systems";
}

public sealed class StarshipBridgeSpec
{
    public StarshipBridgeStyle Style { get; set; } = StarshipBridgeStyle.ArmoredCicCitadel;
    public double Scale { get; set; } = 1.0;
    public string ArmorMaterial { get; set; } = "armor_white";
    public string DarkMaterial { get; set; } = "hull_dark";
    public string WindowMaterial { get; set; } = "glow_amber";
    public string Layer { get; set; } = "starship_systems";
}

public sealed class StarshipTurretSpec
{
    public StarshipTurretStyle Style { get; set; } = StarshipTurretStyle.QuadHeavyTurbolaser;
    public double Scale { get; set; } = 1.0;
    public bool PlaceOnDorsalMounts { get; set; } = true;
    public bool PlaceOnBroadsides { get; set; } = true;
    public bool PlaceOnVentral { get; set; } = false;
    public string ArmorMaterial { get; set; } = "hull_gray";
    public string GunMaterial { get; set; } = "hull_dark";
    public string GlowMaterial { get; set; } = "glow_cyan";
    public string Layer { get; set; } = "starship_systems";
}

public sealed class StarshipWindowStripSpec
{
    public double StripLength { get; set; } = 48.0;
    public double HalfBeamX { get; set; } = 14.0;
    public int DeckRows { get; set; } = 3;
    public double DeckPitch { get; set; } = 3.0;
    public double CenterY { get; set; } = 0.0;
    public double CenterZ { get; set; } = 0.0;
    public bool IncludeAirlocks { get; set; } = true;
    public bool IncludeHullRibs { get; set; } = false;
    public string GlowMaterial { get; set; } = "glow_amber";
    public string FrameMaterial { get; set; } = "hull_dark";
    public string Layer { get; set; } = "starship_systems";
}

public sealed class StarshipRingSpec
{
    public double RingRadius { get; set; } = 34.0;
    public double TubeWidth { get; set; } = 6.5;
    public double TubeHeight { get; set; } = 5.5;
    public int Segments { get; set; } = 18;
    public int SpokeCount { get; set; } = 4;
    public bool HorizontalPlane { get; set; } = false; // false = vertical XY ring around Z ship spine; true = horizontal XZ station ring
    public bool IncludeLitViewports { get; set; } = true;
    public Vec3 Center { get; set; } = Vec3.Zero;
    public string HullMaterial { get; set; } = "armor_white";
    public string DarkMaterial { get; set; } = "hull_dark";
    public string GlowMaterial { get; set; } = "glow_amber";
    public string Layer { get; set; } = "starship_systems";
}

public sealed record StarshipHangarClearanceReport(
    string CraftLabel,
    Vec3 BayInteriorSize,
    Vec3 CraftSize,
    Vec3 Margins,
    bool FitsCleanly,
    bool IsTightFit,
    string Summary);

public sealed record StarshipOverlayInfo(
    BBox ShipBounds,
    Vec3 CenterOfMass,
    Vec3? EngineAnchor,
    Vec3? HangarCenter,
    Vec3 HangarSize,
    List<Vec3> TurretAnchors,
    double ThrustOffsetMeters);

public static class StarshipSystemsBuilder
{
    public static List<TdcadElement> BuildCapitalEngines(
        StarshipEngineSpec spec,
        Dictionary<string, Vec3> mounts)
    {
        var outEls = new List<TdcadElement>();
        double s = System.Math.Clamp(spec.Scale, 0.4, 3.0);
        Vec3 anchor = mounts.TryGetValue(StarshipHardpoints.Engines, out var m) ? m : new Vec3(0, 0, -42.0);

        switch (spec.Style)
        {
            case StarshipEngineStyle.IonClusterBank:
            {
                int cols = System.Math.Clamp(spec.Columns, 1, 4);
                int rows = System.Math.Clamp(spec.Rows, 1, 3);
                double sx = 4.8 * s;
                double sy = 4.4 * s;
                outEls.Add(new BoxElement { Material = spec.DarkMaterial, Layer = spec.Layer, Position = anchor + new Vec3(0, 0, 1.4 * s), Size = new Vec3((cols * sx) + 2.2 * s, (rows * sy) + 1.8 * s, 3.2 * s) });
                for (int r = 0; r < rows; r++)
                {
                    double oy = ((rows - 1) * 0.5 - r) * sy;
                    for (int c = 0; c < cols; c++)
                    {
                        double ox = (c - (cols - 1) * 0.5) * sx;
                        Vec3 p = anchor + new Vec3(ox, oy, -1.6 * s);
                        outEls.Add(new CylElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = p, Radius = 1.95 * s, Length = 5.2 * s, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
                        outEls.Add(new CylElement { Material = spec.DarkMaterial, Layer = spec.Layer, Position = p + new Vec3(0, 0, -2.5 * s), Radius = 2.15 * s, Length = 1.4 * s, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
                        outEls.Add(new CylElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = p + new Vec3(0, 0, -3.15 * s), Radius = 1.62 * s, Length = 0.65 * s, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
                    }
                }
                break;
            }

            case StarshipEngineStyle.HeavyFusionBells:
            {
                // 3 massive main fusion bells + 4 auxiliary trim thrusters (Star Destroyer stern bank!)
                double[] mainX = [-9.2 * s, 0.0, 9.2 * s];
                foreach (double ox in mainX)
                {
                    Vec3 p = anchor + new Vec3(ox, 0, -2.2 * s);
                    outEls.Add(new CylElement { Material = spec.DarkMaterial, Layer = spec.Layer, Position = p, Radius = 3.6 * s, Length = 6.2 * s, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
                    outEls.Add(new CylElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = p + new Vec3(0, 0, -2.6 * s), Radius = 4.1 * s, Length = 1.8 * s, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
                    outEls.Add(new CylElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = p + new Vec3(0, 0, -3.55 * s), Radius = 3.25 * s, Length = 0.85 * s, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
                }
                foreach (double ox in new[] { -4.6 * s, 4.6 * s })
                {
                    foreach (double oy in new[] { -2.8 * s, 2.8 * s })
                    {
                        Vec3 p = anchor + new Vec3(ox, oy, -1.8 * s);
                        outEls.Add(new CylElement { Material = spec.DarkMaterial, Layer = spec.Layer, Position = p, Radius = 1.45 * s, Length = 4.4 * s, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
                        outEls.Add(new CylElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = p + new Vec3(0, 0, -2.2 * s), Radius = 1.12 * s, Length = 0.55 * s, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
                    }
                }
                break;
            }

            case StarshipEngineStyle.LinearWarpNacelles:
            {
                foreach (double side in new[] { -1.0, 1.0 })
                {
                    double nx = side * 14.5 * s;
                    double ny = 6.2 * s;
                    // Angled structural warp pylon
                    outEls.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = anchor + new Vec3(side * 7.8 * s, 3.0 * s, 6.0 * s), Size = new Vec3(14.0 * s, 1.1 * s, 4.8 * s), RotationDeg = new Vec3(0, 0, side * 24) });
                    // Sleek FTL nacelle body
                    outEls.Add(new CylElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = anchor + new Vec3(nx, ny, 2.5 * s), Radius = 2.35 * s, Length = 34.0 * s, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
                    // Glowing side warp-field plasma coils
                    outEls.Add(new BoxElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = anchor + new Vec3(nx + side * 2.1 * s, ny, 2.5 * s), Size = new Vec3(0.65 * s, 1.5 * s, 26.0 * s) });
                    // Forward Bussard ramscoop cap
                    outEls.Add(new CylElement { Material = "accent_orange", Layer = spec.Layer, Position = anchor + new Vec3(nx, ny, 20.0 * s), Radius = 2.25 * s, Length = 3.0 * s, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
                }
                break;
            }

            case StarshipEngineStyle.RingDriveToroid:
            {
                var ringEls = BuildHabitatRing(new StarshipRingSpec
                {
                    RingRadius = 19.0 * s,
                    TubeWidth = 3.2 * s,
                    TubeHeight = 3.2 * s,
                    Segments = 20,
                    SpokeCount = 3,
                    HorizontalPlane = false,
                    IncludeLitViewports = true,
                    Center = anchor + new Vec3(0, 0, 8.0 * s),
                    HullMaterial = spec.ArmorMaterial,
                    DarkMaterial = spec.DarkMaterial,
                    GlowMaterial = spec.GlowMaterial,
                    Layer = spec.Layer
                });
                outEls.AddRange(ringEls);
                break;
            }

            case StarshipEngineStyle.OrganicBioTendrils:
            {
                // Glowing biomimetic impulse heart recessed in a petaled stern housing
                outEls.Add(new CylElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = anchor + new Vec3(0, 0, 1.8 * s), Radius = 4.6 * s, Length = 5.4 * s, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
                outEls.Add(new CylElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = anchor + new Vec3(0, 0, -1.6 * s), Radius = 3.2 * s, Length = 2.6 * s, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });

                // 6 curving segmented organic thruster tendrils / bio-fins sweeping gracefully aft!
                const int tendrilCount = 6;
                const int segs = 4;
                for (int i = 0; i < tendrilCount; i++)
                {
                    double baseAng = i * 2.0 * System.Math.PI / tendrilCount;
                    double ca = System.Math.Cos(baseAng);
                    double sa = System.Math.Sin(baseAng);

                    Vec3 prev = anchor + new Vec3(ca * 3.8 * s, sa * 3.8 * s, 1.5 * s);
                    for (int k = 1; k <= segs; k++)
                    {
                        double t = k / (double)segs;
                        // Flare outward then curl gently inward like Vorlon / Covenant bio-fins!
                        double radialR = (3.8 + 5.2 * System.Math.Sin(t * System.Math.PI * 0.78)) * s;
                        double zPos = (1.5 - t * 18.5) * s;
                        Vec3 next = anchor + new Vec3(ca * radialR, sa * radialR, zPos);

                        Vec3 delta = next - prev;
                        double len = delta.Length;
                        Vec3 dir = delta / System.Math.Max(1e-4, len);
                        Vec3 refV = System.Math.Abs(dir.Y) < 0.9 ? Vec3.UnitY : Vec3.UnitX;
                        Vec3 right = Vec3.Cross(refV, dir).Normalized();
                        Vec3 up = Vec3.Cross(dir, right).Normalized();
                        Vec3 rot = Mat4.FromBasis((prev + next) * 0.5, right, dir, up).ExtractEulerDeg();

                        double segRadius = (1.45 * (1.0 - t * 0.62)) * s;
                        outEls.Add(new CylElement
                        {
                            Material = (k == segs) ? spec.GlowMaterial : ((k % 2 == 1) ? spec.ArmorMaterial : spec.DarkMaterial),
                            Layer = spec.Layer,
                            Position = (prev + next) * 0.5,
                            Radius = segRadius,
                            Length = len * 1.12,
                            Segments = 10,
                            RotationDeg = rot
                        });
                        prev = next;
                    }
                }
                break;
            }
        }

        return outEls;
    }

    public static List<TdcadElement> BuildBridgeTower(
        StarshipBridgeSpec spec,
        Dictionary<string, Vec3> mounts)
    {
        var outEls = new List<TdcadElement>();
        double s = System.Math.Clamp(spec.Scale, 0.4, 3.0);
        Vec3 anchor = mounts.TryGetValue(StarshipHardpoints.Bridge, out var m) ? m : new Vec3(0, 10.0, -18.0);

        switch (spec.Style)
        {
            case StarshipBridgeStyle.TerracedImperialTower:
                // Sloped armored neck stalk
                outEls.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = anchor + new Vec3(0, 4.8 * s, 0), Size = new Vec3(5.6 * s, 9.6 * s, 6.2 * s) });
                // Wide T-bar command bridge head
                outEls.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = anchor + new Vec3(0, 11.2 * s, 0.6 * s), Size = new Vec3(22.0 * s, 4.2 * s, 7.6 * s) });
                // Illuminated forward command viewport slit
                outEls.Add(new BoxElement { Material = spec.WindowMaterial, Layer = spec.Layer, Position = anchor + new Vec3(0, 11.1 * s, 4.45 * s), Size = new Vec3(14.0 * s, 1.1 * s, 0.35 * s) });
                // Twin iconic deflector shield domes on top of bridge wings!
                foreach (double sx in new[] { -7.2 * s, 7.2 * s })
                {
                    outEls.Add(new CylElement { Material = spec.DarkMaterial, Layer = spec.Layer, Position = anchor + new Vec3(sx, 14.0 * s, 0.4 * s), Radius = 0.8 * s, Length = 2.0 * s, Segments = 10 });
                    outEls.Add(new CylElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = anchor + new Vec3(sx, 16.0 * s, 0.4 * s), Radius = 2.5 * s, Length = 2.6 * s, Segments = 16 });
                }
                // Central tractor/comms sensor array mast
                outEls.Add(new BoxElement { Material = spec.DarkMaterial, Layer = spec.Layer, Position = anchor + new Vec3(0, 15.8 * s, 0.2 * s), Size = new Vec3(3.4 * s, 5.2 * s, 1.2 * s) });
                break;

            case StarshipBridgeStyle.ArmoredCicCitadel:
                // Low-profile sloped naval command superstructure
                outEls.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = anchor + new Vec3(0, 2.2 * s, 0), Size = new Vec3(9.4 * s, 4.4 * s, 13.0 * s) });
                outEls.Add(new WedgeElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = anchor + new Vec3(0, 2.2 * s, 8.2 * s), Size = new Vec3(8.8 * s, 4.2 * s, 3.6 * s) });
                outEls.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = anchor + new Vec3(0, 5.5 * s, -0.8 * s), Size = new Vec3(6.8 * s, 2.4 * s, 8.6 * s) });
                outEls.Add(new BoxElement { Material = spec.WindowMaterial, Layer = spec.Layer, Position = anchor + new Vec3(0, 5.6 * s, 3.55 * s), Size = new Vec3(5.6 * s, 0.85 * s, 0.35 * s) });
                // Twin dorsal radar & communications masts
                outEls.Add(new CylElement { Material = spec.DarkMaterial, Layer = spec.Layer, Position = anchor + new Vec3(0, 9.6 * s, -2.4 * s), Radius = 0.42 * s, Length = 6.2 * s, Segments = 10 });
                outEls.Add(new BoxElement { Material = spec.DarkMaterial, Layer = spec.Layer, Position = anchor + new Vec3(0, 11.4 * s, -2.4 * s), Size = new Vec3(5.8 * s, 0.45 * s, 0.55 * s) });
                break;

            case StarshipBridgeStyle.ObservationDome:
                outEls.Add(new CylElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = anchor + new Vec3(0, 1.2 * s, 0), Radius = 6.2 * s, Length = 2.4 * s, Segments = 20 });
                outEls.Add(new CylElement { Material = spec.WindowMaterial, Layer = spec.Layer, Position = anchor + new Vec3(0, 2.9 * s, 0), Radius = 4.4 * s, Length = 1.4 * s, Segments = 20 });
                outEls.Add(new CylElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = anchor + new Vec3(0, 3.8 * s, 0), Radius = 3.2 * s, Length = 0.9 * s, Segments = 18 });
                break;

            case StarshipBridgeStyle.OrganicSpireCrest:
                // Sleek swept organic command carapace + recessed bio-luminescent optical crown
                outEls.Add(new CylElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = anchor + new Vec3(0, 1.4 * s, 0.5 * s), Radius = 3.6 * s, Length = 12.5 * s, Segments = 16, RotationDeg = new Vec3(84, 0, 0) });
                outEls.Add(new CylElement { Material = spec.DarkMaterial, Layer = spec.Layer, Position = anchor + new Vec3(0, 3.6 * s, -0.8 * s), Radius = 2.2 * s, Length = 9.2 * s, Segments = 14, RotationDeg = new Vec3(76, 0, 0) });
                outEls.Add(new CylElement { Material = spec.WindowMaterial, Layer = spec.Layer, Position = anchor + new Vec3(0, 2.9 * s, 5.0 * s), Radius = 1.45 * s, Length = 2.6 * s, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
                // Swept organic twin lateral antenna crest fins
                foreach (double side in new[] { -1.0, 1.0 })
                    outEls.Add(new WedgeElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = anchor + new Vec3(side * 3.4 * s, 2.8 * s, -2.5 * s), Size = new Vec3(1.1 * s, 3.4 * s, 9.6 * s), RotationDeg = new Vec3(12, 0, side * -28) });
                break;
        }

        return outEls;
    }

    public static List<TdcadElement> BuildCapitalWeapons(
        StarshipTurretSpec spec,
        Dictionary<string, Vec3> mounts)
    {
        var outEls = new List<TdcadElement>();
        double s = System.Math.Clamp(spec.Scale, 0.4, 3.0);

        if (spec.Style == StarshipTurretStyle.SpinalMacCannon)
        {
            Vec3 prow = mounts.TryGetValue(StarshipHardpoints.ProwSpine, out var p) ? p : new Vec3(0, 0, 44.0);
            // Twin massive electromagnetic railgun jaws protruding from the bow!
            outEls.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = prow + new Vec3(-1.8 * s, 0, -2.0 * s), Size = new Vec3(1.4 * s, 3.4 * s, 18.0 * s) });
            outEls.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = prow + new Vec3( 1.8 * s, 0, -2.0 * s), Size = new Vec3(1.4 * s, 3.4 * s, 18.0 * s) });
            outEls.Add(new BoxElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = prow + new Vec3(0, 0, -1.0 * s), Size = new Vec3(0.95 * s, 1.2 * s, 16.5 * s) });
            // Accelerator field rings along muzzle
            for (int i = 0; i < 4; i++)
                outEls.Add(new BoxElement { Material = spec.GunMaterial, Layer = spec.Layer, Position = prow + new Vec3(0, 0, -6.5 * s + i * 4.2 * s), Size = new Vec3(4.6 * s, 4.0 * s, 0.9 * s) });
            return outEls;
        }

        var placements = new List<(Vec3 pos, Vec3 rotDeg)>();
        if (spec.PlaceOnDorsalMounts)
        {
            if (mounts.TryGetValue(StarshipHardpoints.DorsalTurret1, out var d1)) placements.Add((d1, Vec3.Zero));
            else placements.Add((new Vec3(0, 8.0, 14.0), Vec3.Zero));
            if (mounts.TryGetValue(StarshipHardpoints.DorsalTurret2, out var d2)) placements.Add((d2, new Vec3(0, 180, 0)));
            else placements.Add((new Vec3(0, 8.0, -14.0), new Vec3(0, 180, 0)));
        }
        if (spec.PlaceOnBroadsides)
        {
            if (mounts.TryGetValue(StarshipHardpoints.BroadsideLeft, out var bL)) placements.Add((bL, new Vec3(0, -90, 0)));
            else placements.Add((new Vec3(-16.0, 1.0, 0), new Vec3(0, -90, 0)));
            if (mounts.TryGetValue(StarshipHardpoints.BroadsideRight, out var bR)) placements.Add((bR, new Vec3(0, 90, 0)));
            else placements.Add((new Vec3(16.0, 1.0, 0), new Vec3(0, 90, 0)));
        }
        if (spec.PlaceOnVentral)
        {
            if (mounts.TryGetValue(StarshipHardpoints.VentralTurret, out var v)) placements.Add((v, new Vec3(0, 0, 180)));
            else placements.Add((new Vec3(0, -8.0, 4.0), new Vec3(0, 0, 180)));
        }

        foreach (var (pos, rotDeg) in placements)
        {
            var local = new List<GeometryElement>();
            BuildSingleTurretLocal(local, spec, s);
            var xform = Mat4.FromTRS(pos, rotDeg, Vec3.One);
            foreach (var el in local)
                outEls.Add(TransformElement(el, xform));
        }

        return outEls;
    }

    private static void BuildSingleTurretLocal(List<GeometryElement> g, StarshipTurretSpec spec, double s)
    {
        // Armored barbette ring
        g.Add(new CylElement { Material = spec.GunMaterial, Layer = spec.Layer, Position = new Vec3(0, 0.55 * s, 0), Radius = 2.6 * s, Length = 1.1 * s, Segments = 14 });

        switch (spec.Style)
        {
            case StarshipTurretStyle.QuadHeavyTurbolaser:
                g.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(0, 1.8 * s, -0.4 * s), Size = new Vec3(4.8 * s, 2.2 * s, 4.6 * s) });
                foreach (double bx in new[] { -1.5 * s, -0.5 * s, 0.5 * s, 1.5 * s })
                {
                    g.Add(new CylElement { Material = spec.GunMaterial, Layer = spec.Layer, Position = new Vec3(bx, 1.9 * s, 4.2 * s), Radius = 0.28 * s, Length = 6.2 * s, Segments = 10, RotationDeg = new Vec3(80, 0, 0) });
                    g.Add(new CylElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = new Vec3(bx, 2.4 * s, 7.2 * s), Radius = 0.22 * s, Length = 0.45 * s, Segments = 10, RotationDeg = new Vec3(80, 0, 0) });
                }
                break;

            case StarshipTurretStyle.TwinRailBattery:
                g.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(0, 1.7 * s, -0.5 * s), Size = new Vec3(4.2 * s, 2.0 * s, 5.2 * s) });
                g.Add(new WedgeElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(0, 1.7 * s, 2.8 * s), Size = new Vec3(3.8 * s, 1.8 * s, 1.6 * s) });
                foreach (double bx in new[] { -0.95 * s, 0.95 * s })
                {
                    g.Add(new BoxElement { Material = spec.GunMaterial, Layer = spec.Layer, Position = new Vec3(bx, 2.0 * s, 5.2 * s), Size = new Vec3(0.55 * s, 0.85 * s, 7.8 * s), RotationDeg = new Vec3(-12, 0, 0) });
                    g.Add(new BoxElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = new Vec3(bx, 2.0 * s, 5.2 * s), Size = new Vec3(0.22 * s, 0.25 * s, 7.4 * s), RotationDeg = new Vec3(-12, 0, 0) });
                }
                break;

            case StarshipTurretStyle.PointDefenseCluster:
                g.Add(new CylElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(0, 1.4 * s, 0), Radius = 1.65 * s, Length = 1.4 * s, Segments = 12 });
                foreach (double bx in new[] { -0.6 * s, 0.6 * s })
                    g.Add(new CylElement { Material = spec.GunMaterial, Layer = spec.Layer, Position = new Vec3(bx, 1.8 * s, 2.2 * s), Radius = 0.16 * s, Length = 3.8 * s, Segments = 8, RotationDeg = new Vec3(68, 0, 0) });
                break;

            case StarshipTurretStyle.MissileVlsSiloBank:
                g.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = spec.Layer, Position = new Vec3(0, 1.2 * s, 0), Size = new Vec3(5.6 * s, 1.6 * s, 5.6 * s) });
                for (int r = -1; r <= 1; r++)
                    for (int c = -1; c <= 1; c++)
                        g.Add(new BoxElement { Material = spec.GunMaterial, Layer = spec.Layer, Position = new Vec3(c * 1.55 * s, 2.08 * s, r * 1.55 * s), Size = new Vec3(1.15 * s, 0.22 * s, 1.15 * s) });
                break;
        }
    }

    /// <summary>
    /// Procedurally generates rows of recessed glowing capital-ship porthole window strips,
    /// docking airlocks, and optional armored exterior hull ribs along port &amp; starboard walls.
    /// </summary>
    public static List<TdcadElement> BuildLitWindowStrips(StarshipWindowStripSpec spec)
    {
        var outEls = new List<TdcadElement>();
        double len = System.Math.Max(10.0, spec.StripLength);
        int rows = System.Math.Clamp(spec.DeckRows, 1, 8);
        int winCols = System.Math.Clamp((int)(len / 4.2), 4, 24);
        double colStep = len / winCols;
        double startZ = spec.CenterZ - len * 0.5 + colStep * 0.5;
        double startY = spec.CenterY - (rows - 1) * spec.DeckPitch * 0.5;

        foreach (double side in new[] { -1.0, 1.0 })
        {
            double xWall = side * spec.HalfBeamX;
            for (int r = 0; r < rows; r++)
            {
                double y = startY + r * spec.DeckPitch;
                // Dark recessed strip channel
                outEls.Add(new BoxElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = new Vec3(xWall, y, spec.CenterZ), Size = new Vec3(0.45, 0.92, len) });

                for (int c = 0; c < winCols; c++)
                {
                    // Skip occasional segments to create realistic lit/unlit deck compartments!
                    if ((r * 7 + c * 3) % 5 == 0) continue;
                    double z = startZ + c * colStep;
                    outEls.Add(new BoxElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = new Vec3(xWall + side * 0.16, y, z), Size = new Vec3(0.24, 0.52, colStep * 0.62) });
                }
            }

            if (spec.IncludeAirlocks)
            {
                // Armored cylindrical docking airlock collars fore & aft
                foreach (double az in new[] { spec.CenterZ - len * 0.35, spec.CenterZ + len * 0.35 })
                {
                    outEls.Add(new CylElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = new Vec3(xWall + side * 0.45, spec.CenterY, az), Radius = 1.75, Length = 1.4, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
                    outEls.Add(new CylElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = new Vec3(xWall + side * 1.15, spec.CenterY, az), Radius = 1.15, Length = 0.25, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
                }
            }
        }

        if (spec.IncludeHullRibs)
        {
            int ribCount = System.Math.Clamp((int)(len / 8.0), 3, 12);
            double ribH = rows * spec.DeckPitch + 2.8;
            for (int i = 0; i < ribCount; i++)
            {
                double t = ribCount == 1 ? 0.5 : i / (double)(ribCount - 1);
                double rz = spec.CenterZ - len * 0.46 + t * (len * 0.92);
                // Top & bottom & side armored structural rib frames
                outEls.Add(new BoxElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = new Vec3(0, spec.CenterY + ribH * 0.5, rz), Size = new Vec3(spec.HalfBeamX * 2.08, 0.85, 1.15) });
                outEls.Add(new BoxElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = new Vec3(0, spec.CenterY - ribH * 0.5, rz), Size = new Vec3(spec.HalfBeamX * 2.08, 0.85, 1.15) });
                outEls.Add(new BoxElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = new Vec3(-spec.HalfBeamX - 0.35, spec.CenterY, rz), Size = new Vec3(0.95, ribH, 1.15) });
                outEls.Add(new BoxElement { Material = spec.FrameMaterial, Layer = spec.Layer, Position = new Vec3( spec.HalfBeamX + 0.35, spec.CenterY, rz), Size = new Vec3(0.95, ribH, 1.15) });
            }
        }

        return outEls;
    }

    /// <summary>
    /// Generates an N-segment rotating centrifuge habitat ring (or radial drive ring) with radial spokes,
    /// hub collar, and optional glowing circumferential viewport strips!
    /// </summary>
    public static List<TdcadElement> BuildHabitatRing(StarshipRingSpec spec)
    {
        var outEls = new List<TdcadElement>();
        double R = System.Math.Max(8.0, spec.RingRadius);
        int segs = System.Math.Clamp(spec.Segments, 8, 36);
        int spokes = System.Math.Clamp(spec.SpokeCount, 2, 8);
        double chordLen = 2.0 * R * System.Math.Tan(System.Math.PI / segs) * 1.04;

        // Ring segments
        for (int i = 0; i < segs; i++)
        {
            double ang = i * 2.0 * System.Math.PI / segs;
            double deg = ang * 180.0 / System.Math.PI;
            double ca = System.Math.Cos(ang);
            double sa = System.Math.Sin(ang);

            if (spec.HorizontalPlane)
            {
                // Ring lies in XZ plane around Y axis
                Vec3 pos = spec.Center + new Vec3(ca * R, 0, sa * R);
                Vec3 rot = new(0, -deg, 0);
                outEls.Add(new BoxElement { Material = spec.HullMaterial, Layer = spec.Layer, Position = pos, Size = new Vec3(spec.TubeWidth, spec.TubeHeight, chordLen), RotationDeg = rot });
                if (spec.IncludeLitViewports)
                {
                    Vec3 winPos = spec.Center + new Vec3(ca * (R + spec.TubeWidth * 0.48), 0, sa * (R + spec.TubeWidth * 0.48));
                    outEls.Add(new BoxElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = winPos, Size = new Vec3(0.35, spec.TubeHeight * 0.24, chordLen * 0.72), RotationDeg = rot });
                }
            }
            else
            {
                // Ring lies in XY plane around Z ship spine!
                Vec3 pos = spec.Center + new Vec3(ca * R, sa * R, 0);
                Vec3 rot = new(0, 0, deg);
                outEls.Add(new BoxElement { Material = spec.HullMaterial, Layer = spec.Layer, Position = pos, Size = new Vec3(spec.TubeHeight, chordLen, spec.TubeWidth), RotationDeg = rot });
                if (spec.IncludeLitViewports)
                {
                    Vec3 winPos = spec.Center + new Vec3(ca * (R + spec.TubeHeight * 0.48), sa * (R + spec.TubeHeight * 0.48), 0);
                    outEls.Add(new BoxElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = winPos, Size = new Vec3(0.35, chordLen * 0.70, spec.TubeWidth * 0.26), RotationDeg = rot });
                }
            }
        }

        // Radial structural elevator spokes connecting central hub to the ring
        for (int k = 0; k < spokes; k++)
        {
            double ang = k * 2.0 * System.Math.PI / spokes;
            double deg = ang * 180.0 / System.Math.PI;
            double ca = System.Math.Cos(ang);
            double sa = System.Math.Sin(ang);

            if (spec.HorizontalPlane)
            {
                Vec3 pos = spec.Center + new Vec3(ca * (R * 0.5), 0, sa * (R * 0.5));
                outEls.Add(new BoxElement { Material = spec.DarkMaterial, Layer = spec.Layer, Position = pos, Size = new Vec3(R * 0.96, spec.TubeHeight * 0.48, spec.TubeWidth * 0.42), RotationDeg = new Vec3(0, -deg, 0) });
            }
            else
            {
                Vec3 pos = spec.Center + new Vec3(ca * (R * 0.5), sa * (R * 0.5), 0);
                outEls.Add(new BoxElement { Material = spec.DarkMaterial, Layer = spec.Layer, Position = pos, Size = new Vec3(R * 0.96, spec.TubeHeight * 0.42, spec.TubeWidth * 0.48), RotationDeg = new Vec3(0, 0, deg) });
            }
        }

        return outEls;
    }

    /// <summary>
    /// Cross-Mode Hangar Bay Validator: evaluates whether an imported Aircraft, Vehicle, or Mech
    /// (measured from its actual 3D bounding box or standard envelope) fits inside the starship's hangar bay!
    /// </summary>
    public static StarshipHangarClearanceReport ValidateHangarFit(
        string craftLabel,
        Vec3 bayInteriorSize,
        Vec3 craftSize)
    {
        double mx = (bayInteriorSize.X - craftSize.X) * 0.5;
        double my = bayInteriorSize.Y - craftSize.Y; // Overhead headroom clearance
        double mz = (bayInteriorSize.Z - craftSize.Z) * 0.5;

        bool fits = mx >= 0.0 && my >= 0.0 && mz >= 0.0;
        double minMargin = System.Math.Min(mx, System.Math.Min(my, mz));
        bool tight = fits && minMargin < 1.25;

        string verdict = !fits
            ? $"COLLISION — {craftLabel} exceeds bay by {System.Math.Abs(minMargin):0.00} m!"
            : (tight
                ? $"TIGHT FIT — {craftLabel} fits with {minMargin:0.00} m min clearance (W:+{mx:0.0}m/side, H:+{my:0.0}m, L:+{mz:0.0}m/end)"
                : $"PASS — {craftLabel} clears bay cleanly! (Wingtip:+{mx:0.0}m/side, Headroom:+{my:0.0}m, Fore/Aft:+{mz:0.0}m)");

        return new StarshipHangarClearanceReport(
            craftLabel,
            bayInteriorSize,
            craftSize,
            new Vec3(mx, my, mz),
            fits,
            tight,
            verdict);
    }

    /// <summary>
    /// Appends live 3D Starship tactical guides onto ReferenceOverlayData:
    /// 3m deck planes, dorsal/broadside turret firing arcs, main thrust axis vector vs CoM alignment,
    /// and hangar bay clearance envelope!
    /// </summary>
    public static void AppendStarshipOverlay(ReferenceOverlayData d, StarshipOverlayInfo info)
    {
        var b = info.ShipBounds;
        double halfX = System.Math.Max(12.0, b.Size.X * 0.52);
        double halfZ = System.Math.Max(28.0, b.Size.Z * 0.52);
        double cx = b.Center.X;
        double cz = b.Center.Z;

        // 1. Dynamic 3.0m Multi-Deck Level Guide Rails along ship length
        double minY = System.Math.Floor(b.Min.Y / 3.0) * 3.0;
        double maxY = System.Math.Ceiling(b.Max.Y / 3.0) * 3.0;
        int deckLines = 0;
        for (double y = minY; y <= maxY + 0.01 && deckLines < 14; y += 3.0, deckLines++)
        {
            d.Lines.Add(new OverlayLine(new Vec3(cx - halfX, y, cz - halfZ), new Vec3(cx - halfX, y, cz + halfZ), 0.30f, 0.85f, 0.72f, 0.35f));
            d.Lines.Add(new OverlayLine(new Vec3(cx + halfX, y, cz - halfZ), new Vec3(cx + halfX, y, cz + halfZ), 0.30f, 0.85f, 0.72f, 0.35f));
        }

        // 2. Main Thrust Axis Vector & Center-of-Mass Alignment Check!
        if (info.EngineAnchor.HasValue)
        {
            Vec3 eng = info.EngineAnchor.Value;
            Vec3 com = info.CenterOfMass;
            bool aligned = info.ThrustOffsetMeters <= 2.5;
            float tr = aligned ? 0.25f : 1.0f;
            float tg = aligned ? 0.95f : 0.55f;
            float tb = aligned ? 0.65f : 0.15f;

            // Thrust line firing forward from engine mount through ship spine
            d.Lines.Add(new OverlayLine(eng - new Vec3(0, 0, 14.0), eng + new Vec3(0, 0, b.Size.Z + 18.0), tr, tg, tb, 0.90f));
            // CoM marker diamond + offset connector line
            const double arm = 2.2;
            d.Lines.Add(new OverlayLine(com - Vec3.UnitX * arm, com + Vec3.UnitX * arm, 1.0f, 0.88f, 0.22f, 0.95f));
            d.Lines.Add(new OverlayLine(com - Vec3.UnitY * arm, com + Vec3.UnitY * arm, 1.0f, 0.88f, 0.22f, 0.95f));
            d.Lines.Add(new OverlayLine(com - Vec3.UnitZ * arm, com + Vec3.UnitZ * arm, 1.0f, 0.88f, 0.22f, 0.95f));
            d.Lines.Add(new OverlayLine(com, new Vec3(eng.X, eng.Y, com.Z), 1.0f, 0.45f, 0.20f, 0.85f));
        }

        // 3. Turret Firing Arcs (dorsal & broadside coverage cones!)
        foreach (var tPos in info.TurretAnchors)
        {
            const double arcR = 14.0;
            bool isLeft = tPos.X < -4.0;
            bool isRight = tPos.X > 4.0;
            double startDeg = isLeft ? 115.0 : (isRight ? -65.0 : -75.0);
            double endDeg = isLeft ? 245.0 : (isRight ? 65.0 : 255.0);
            int steps = 12;
            Vec3? prev = null;
            for (int i = 0; i <= steps; i++)
            {
                double ang = (startDeg + (endDeg - startDeg) * (i / (double)steps)) * System.Math.PI / 180.0;
                Vec3 pt = tPos + new Vec3(System.Math.Cos(ang) * arcR, 0.5, System.Math.Sin(ang) * arcR);
                if (i == 0 || i == steps)
                    d.Lines.Add(new OverlayLine(tPos, pt, 1.0f, 0.65f, 0.20f, 0.65f));
                if (prev.HasValue)
                    d.Lines.Add(new OverlayLine(prev.Value, pt, 1.0f, 0.65f, 0.20f, 0.72f));
                prev = pt;
            }
        }

        // 4. Hangar Bay Clearance Envelope Box
        if (info.HangarCenter.HasValue)
        {
            Vec3 hc = info.HangarCenter.Value;
            Vec3 hs = info.HangarSize;
            d.GhostBoxes.Add(new OverlayBox(hc, hs, Vec3.Zero, 0.25f, 0.90f, 1.0f, 0.16f));
            double hx = hs.X * 0.5, hy = hs.Y * 0.5, hz = hs.Z * 0.5;
            Vec3[] v =
            [
                hc + new Vec3(-hx, -hy,  hz), hc + new Vec3( hx, -hy,  hz),
                hc + new Vec3( hx,  hy,  hz), hc + new Vec3(-hx,  hy,  hz),
                hc + new Vec3(-hx, -hy, -hz), hc + new Vec3( hx, -hy, -hz),
                hc + new Vec3( hx,  hy, -hz), hc + new Vec3(-hx,  hy, -hz)
            ];
            int[,] e = { {0,1},{1,2},{2,3},{3,0},{4,5},{5,6},{6,7},{7,4},{0,4},{1,5},{2,6},{3,7} };
            for (int i = 0; i < 12; i++)
                d.Lines.Add(new OverlayLine(v[e[i, 0]], v[e[i, 1]], 0.25f, 0.95f, 1.0f, 0.85f));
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
