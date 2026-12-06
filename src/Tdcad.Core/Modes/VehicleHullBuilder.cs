using Tdcad.Core.Document;
using Tdcad.Core.Math;

namespace Tdcad.Core.Modes;

public enum VehicleArchetype
{
    MainBattleTank,
    ArmoredPersonnelCarrier,
    ScoutBuggy,
    Hovertank,
    MobileArtillery
}

public sealed class VehicleMountOptions
{
    public bool IncludeTurret { get; set; } = true;
    public bool IncludePropulsion { get; set; } = true;
    public bool IncludeGlacisEra { get; set; } = true;
    public bool IncludeStowage { get; set; } = true;
    public bool IncludeInteriorCrew { get; set; } = true;
}

public sealed class VehicleHullSpec
{
    public string Name { get; set; } = "vehicle_mbt";
    public VehicleArchetype Archetype { get; set; } = VehicleArchetype.MainBattleTank;

    public double Length { get; set; } = 6.8;
    public double Width { get; set; } = 3.4;
    public double HullHeight { get; set; } = 1.10;
    public double GroundClearance { get; set; } = 0.55;  // Belly height above Y=0
    public double FrontGlacisLength { get; set; } = 1.65;
    public double RearSlopeLength { get; set; } = 0.85;
    public double UpperDeckWidthRatio { get; set; } = 0.78;
    public double TurretOffsetZ { get; set; } = 0.25;    // +Z forward, -Z rear (e.g. artillery rear-mounted!)
    public bool IncludeSideSponsons { get; set; } = true;
    public bool PackageAsSubmodel { get; set; } = false;

    public string MainMaterial { get; set; } = "hull_gray";
    public string TrimMaterial { get; set; } = "hull_dark";
    public string AccentMaterial { get; set; } = "accent_orange";
    public string Layer { get; set; } = "outer_hull";

    public VehicleMountOptions Mounts { get; set; } = new();

    public static VehicleHullSpec FromArchetype(VehicleArchetype archetype) => archetype switch
    {
        VehicleArchetype.MainBattleTank => new VehicleHullSpec
        {
            Name = "hull_mbt",
            Archetype = archetype,
            Length = 7.0,
            Width = 3.5,
            HullHeight = 1.05,
            GroundClearance = 0.50,
            FrontGlacisLength = 1.85,
            RearSlopeLength = 0.75,
            UpperDeckWidthRatio = 0.74,
            TurretOffsetZ = 0.25,
            IncludeSideSponsons = true,
            MainMaterial = "hull_gray",
            TrimMaterial = "hull_dark"
        },
        VehicleArchetype.ArmoredPersonnelCarrier => new VehicleHullSpec
        {
            Name = "hull_apc",
            Archetype = archetype,
            Length = 6.6,
            Width = 2.9,
            HullHeight = 1.48,
            GroundClearance = 0.58,
            FrontGlacisLength = 1.45,
            RearSlopeLength = 0.35,
            UpperDeckWidthRatio = 0.80,
            TurretOffsetZ = 0.45,
            IncludeSideSponsons = false,
            MainMaterial = "hull_gray",
            TrimMaterial = "hull_dark"
        },
        VehicleArchetype.ScoutBuggy => new VehicleHullSpec
        {
            Name = "hull_scout",
            Archetype = archetype,
            Length = 4.6,
            Width = 2.2,
            HullHeight = 0.92,
            GroundClearance = 0.48,
            FrontGlacisLength = 1.30,
            RearSlopeLength = 0.65,
            UpperDeckWidthRatio = 0.70,
            TurretOffsetZ = -0.25,
            IncludeSideSponsons = false,
            MainMaterial = "armor_white",
            TrimMaterial = "hull_dark"
        },
        VehicleArchetype.Hovertank => new VehicleHullSpec
        {
            Name = "hull_hovertank",
            Archetype = archetype,
            Length = 7.6,
            Width = 4.1,
            HullHeight = 1.12,
            GroundClearance = 0.75,
            FrontGlacisLength = 2.15,
            RearSlopeLength = 1.10,
            UpperDeckWidthRatio = 0.68,
            TurretOffsetZ = 0.15,
            IncludeSideSponsons = true,
            MainMaterial = "hull_gray",
            TrimMaterial = "hull_dark"
        },
        VehicleArchetype.MobileArtillery => new VehicleHullSpec
        {
            Name = "hull_artillery",
            Archetype = archetype,
            Length = 8.4,
            Width = 3.5,
            HullHeight = 1.25,
            GroundClearance = 0.52,
            FrontGlacisLength = 1.50,
            RearSlopeLength = 0.55,
            UpperDeckWidthRatio = 0.84,
            TurretOffsetZ = -1.65,
            IncludeSideSponsons = true,
            MainMaterial = "hull_gray",
            TrimMaterial = "hull_dark"
        },
        _ => new VehicleHullSpec()
    };
}

public static class VehicleHardpoints
{
    public const string Turret = "mount_turret";
    public const string PropulsionLeft = "mount_propulsion_L";
    public const string PropulsionRight = "mount_propulsion_R";
    public const string PropulsionCenter = "mount_propulsion_center";
    public const string Glacis = "mount_glacis";
    public const string StowageRear = "mount_stowage_rear";
    public const string StowageLeft = "mount_stowage_L";
    public const string StowageRight = "mount_stowage_R";
    public const string InteriorDriver = "mount_interior_driver";
    public const string InteriorCrew = "mount_interior_crew";
    public const string InteriorEngine = "mount_interior_engine";

    public static Dictionary<string, Vec3> FindMounts(TdcadDocument doc) =>
        AircraftHardpoints.FindMounts(doc);

    public static bool TryGet(TdcadDocument doc, string name, out Vec3 pos) =>
        FindMounts(doc).TryGetValue(name, out pos);
}

public sealed record VehicleHullBuildResult(
    List<GeometryElement> GeometryElements,
    List<PtElement> MountPoints,
    List<TdcadElement> AllDocumentElements,
    double ApproachAngleDeg,
    double DepartureAngleDeg);

public static class VehicleHullBuilder
{
    /// <summary>
    /// Builds a sloped armored vehicle chassis (lower belly pan, sloped upper/lower front glacis,
    /// sloped side armor walls, rear engine deck, optional track sponsons, and bolt-on PT sockets).
    /// </summary>
    public static VehicleHullBuildResult Build(VehicleHullSpec spec)
    {
        double len = System.Math.Max(3.0, spec.Length);
        double w = System.Math.Max(1.4, spec.Width);
        double h = System.Math.Max(0.5, spec.HullHeight);
        double clr = System.Math.Max(0.15, spec.GroundClearance);

        double frontLen = System.Math.Clamp(spec.FrontGlacisLength, 0.4, len * 0.45);
        double rearLen = System.Math.Clamp(spec.RearSlopeLength, 0.2, len * 0.30);
        double topWRatio = System.Math.Clamp(spec.UpperDeckWidthRatio, 0.50, 0.98);

        double zFront = len * 0.5;
        double zRear = -len * 0.5;
        double zGlacisTop = zFront - frontLen;
        double zRearTop = zRear + rearLen;
        double zBellyFront = zFront - frontLen * 0.52;
        double zBellyRear = zRear + rearLen * 0.42;

        double yBelly = clr;
        double yNoseTip = clr + h * 0.44;
        double yRearTip = clr + h * 0.58;
        double yRoof = clr + h;

        double bw = w * 0.5 * (spec.IncludeSideSponsons ? 0.64 : 0.86); // Narrower lower tub leaves room for tracks/wheels!
        double sw = w * 0.5 * (spec.IncludeSideSponsons ? 0.96 : 0.92); // Mid-belt sponson width
        double tw = w * 0.5 * topWRatio;                                // Sloped roof deck width

        // Build clean 6-station faceted hull loft from front nose (+Z) to rear bulkhead (-Z)
        // Cross-section vertices per station (6-pt CCW viewed from +Z):
        // 0: top-right, 1: top-left, 2: mid-left, 3: belly-left, 4: belly-right, 5: mid-right
        Vec3[] Ring(double zTop, double zMid, double zBot, double yTop, double yMid, double yBot, double halfTopW, double halfMidW, double halfBotW) =>
        [
            new( halfTopW, yTop, zTop),
            new(-halfTopW, yTop, zTop),
            new(-halfMidW, yMid, zMid),
            new(-halfBotW, yBot, zBot),
            new( halfBotW, yBot, zBot),
            new( halfMidW, yMid, zMid)
        ];

        // 4 longitudinal profile rings for crisp sloped tank/APC/hovertank geometry
        Vec3[] rNose = Ring(zFront, zFront, zFront, yNoseTip + 0.06, yNoseTip, yNoseTip - 0.06, tw * 0.88, sw * 0.92, bw * 0.90);
        Vec3[] rFrontDeck = Ring(zGlacisTop, zGlacisTop + frontLen * 0.18, zBellyFront, yRoof, yNoseTip + h * 0.14, yBelly, tw, sw, bw);
        Vec3[] rRearDeck = Ring(zRearTop, zRearTop - rearLen * 0.15, zBellyRear, yRoof, yRearTip + h * 0.08, yBelly, tw, sw, bw);
        Vec3[] rTail = Ring(zRear, zRear, zRear, yRearTip + 0.08, yRearTip, yRearTip - 0.14, tw * 0.90, sw * 0.92, bw * 0.90);

        Vec3[][] rings = [rNose, rFrontDeck, rRearDeck, rTail];
        var geom = new List<GeometryElement>();

        for (int s = 0; s < rings.Length - 1; s++)
        {
            var a = rings[s];
            var b = rings[s + 1];
            for (int i = 0; i < 6; i++)
            {
                int next = (i + 1) % 6;
                // Lower belly & underside panels use TrimMaterial
                string mat = i is 2 or 3 or 4 ? spec.TrimMaterial : spec.MainMaterial;
                geom.Add(new QuadElement
                {
                    Material = mat,
                    Layer = spec.Layer,
                    P1 = a[i],
                    P2 = b[i],
                    P3 = b[next],
                    P4 = a[next]
                });
            }
        }

        // Front nose bezel cap & rear transom cap
        EmitCap(geom, rNose, flip: true, spec.TrimMaterial, spec.Layer);
        EmitCap(geom, rTail, flip: false, spec.TrimMaterial, spec.Layer);

        // Recessed driver viewport slit on upper glacis + rear engine radiator grille
        double glacisMidZ = (zFront + zGlacisTop) * 0.5;
        double glacisMidY = (yNoseTip + yRoof) * 0.5 + 0.04;
        double glacisSlopeDeg = System.Math.Atan2(yRoof - yNoseTip, frontLen) * 180.0 / System.Math.PI;
        geom.Add(new BoxElement
        {
            Material = "glass_cyan",
            Layer = spec.Layer,
            Position = new Vec3(0, glacisMidY + 0.03, glacisMidZ - 0.08),
            Size = new Vec3(tw * 0.55, 0.10, 0.28),
            RotationDeg = new Vec3(glacisSlopeDeg, 0, 0)
        });
        geom.Add(new BoxElement
        {
            Material = spec.TrimMaterial,
            Layer = spec.Layer,
            Position = new Vec3(0, yRoof + 0.03, zRearTop + (zGlacisTop - zRearTop) * 0.16),
            Size = new Vec3(tw * 1.25, 0.08, System.Math.Max(0.8, (zGlacisTop - zRearTop) * 0.24))
        });

        // Compute approach & departure angles from belly break points to nose/tail tips
        double approachDeg = System.Math.Atan2(yNoseTip - yBelly, System.Math.Max(0.1, zFront - zBellyFront)) * 180.0 / System.Math.PI;
        double departureDeg = System.Math.Atan2(yRearTip - yBelly, System.Math.Max(0.1, zBellyRear - zRear)) * 180.0 / System.Math.PI;

        // Emit bolt-on hardpoint sockets (PT elements)
        var mounts = new List<PtElement>();
        if (spec.Mounts.IncludeTurret)
            mounts.Add(new PtElement { Name = VehicleHardpoints.Turret, Position = new Vec3(0, yRoof, spec.TurretOffsetZ) });

        if (spec.Mounts.IncludePropulsion)
        {
            double trackX = (bw + sw) * 0.54;
            double propY = clr * 0.5 + h * 0.12;
            mounts.Add(new PtElement { Name = VehicleHardpoints.PropulsionLeft, Position = new Vec3(-trackX, propY, 0) });
            mounts.Add(new PtElement { Name = VehicleHardpoints.PropulsionRight, Position = new Vec3( trackX, propY, 0) });
            mounts.Add(new PtElement { Name = VehicleHardpoints.PropulsionCenter, Position = new Vec3(0, yBelly, 0) });
        }

        if (spec.Mounts.IncludeGlacisEra)
            mounts.Add(new PtElement { Name = VehicleHardpoints.Glacis, Position = new Vec3(0, glacisMidY, glacisMidZ) });

        if (spec.Mounts.IncludeStowage)
        {
            mounts.Add(new PtElement { Name = VehicleHardpoints.StowageRear, Position = new Vec3(0, yRearTip + 0.18, zRear) });
            mounts.Add(new PtElement { Name = VehicleHardpoints.StowageLeft, Position = new Vec3(-sw, yNoseTip + h * 0.18, -0.4) });
            mounts.Add(new PtElement { Name = VehicleHardpoints.StowageRight, Position = new Vec3( sw, yNoseTip + h * 0.18, -0.4) });
        }

        if (spec.Mounts.IncludeInteriorCrew)
        {
            mounts.Add(new PtElement { Name = VehicleHardpoints.InteriorDriver, Position = new Vec3(0, yBelly + 0.12, zGlacisTop - 0.35) });
            mounts.Add(new PtElement { Name = VehicleHardpoints.InteriorCrew, Position = new Vec3(0, yBelly + 0.12, spec.TurretOffsetZ) });
            mounts.Add(new PtElement { Name = VehicleHardpoints.InteriorEngine, Position = new Vec3(0, yBelly + 0.14, zRearTop + 0.75) });
        }

        var all = new List<TdcadElement> { new LayerDef { Name = spec.Layer } };
        if (spec.PackageAsSubmodel)
        {
            string smName = Sanitize(spec.Name, "vehicle_hull");
            all.Add(new SubmodelBegin { Name = smName });
            all.AddRange(geom);
            all.Add(new SubmodelEnd());
            all.Add(new RefElement { Target = $"#{smName}", Position = Vec3.Zero, Layer = spec.Layer });
        }
        else
        {
            all.AddRange(geom);
        }
        all.AddRange(mounts);

        return new VehicleHullBuildResult(geom, mounts, all, approachDeg, departureDeg);
    }

    private static void EmitCap(List<GeometryElement> geom, Vec3[] r, bool flip, string mat, string layer)
    {
        // Cap 6-vertex polygon as 2 quads (top half 0-1-2-5, bottom half 2-3-4-5)
        if (flip)
        {
            geom.Add(new QuadElement { Material = mat, Layer = layer, P1 = r[0], P2 = r[5], P3 = r[2], P4 = r[1] });
            geom.Add(new QuadElement { Material = mat, Layer = layer, P1 = r[5], P2 = r[4], P3 = r[3], P4 = r[2] });
        }
        else
        {
            geom.Add(new QuadElement { Material = mat, Layer = layer, P1 = r[0], P2 = r[1], P3 = r[2], P4 = r[5] });
            geom.Add(new QuadElement { Material = mat, Layer = layer, P1 = r[5], P2 = r[2], P3 = r[3], P4 = r[4] });
        }
    }

    private static string Sanitize(string name, string fallback)
    {
        var chars = name.Trim().Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_').ToArray();
        string s = new string(chars).Trim('_');
        return string.IsNullOrWhiteSpace(s) ? fallback : s;
    }
}
