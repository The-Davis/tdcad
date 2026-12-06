using Tdcad.Core.Document;
using Tdcad.Core.Math;

namespace Tdcad.Core.Modes;

public enum BuildingArchetype
{
    ArmoredCommandBunker,
    ColonyHabitatDome,
    ModularColonyCorridor,
    OrbitalTowerModule,
    StarportHangarComplex
}

public enum ArchDoorStyle
{
    SlidingSciFiAirlock,
    CircularPressureHatch,
    VehicleMechGarageDoor
}

public enum VerticalCirculationType
{
    CodeStaircase,
    SlopedAccessRamp,
    GlassElevatorShaft
}

public sealed class BuildingSpec
{
    public string Name { get; set; } = "sci_fi_outpost";
    public BuildingArchetype Archetype { get; set; } = BuildingArchetype.ArmoredCommandBunker;

    public int BaysX { get; set; } = 4;          // Number of structural bays wide
    public int BaysZ { get; set; } = 4;          // Number of structural bays deep
    public double BayPitch { get; set; } = 4.0;  // Modular grid spacing: 3.0m, 4.0m, or 6.0m
    public int Stories { get; set; } = 2;        // 1..10 floors
    public double StoryHeight { get; set; } = 4.0;

    public bool IncludeInteriorColumnsAndSlabs { get; set; } = true;
    public bool IncludeGlassWindows { get; set; } = true;
    public bool IncludeRooftopCommsAndHvac { get; set; } = true;
    public bool IncludeLandingApron { get; set; } = false;

    public string WallMaterial { get; set; } = "hull_gray";
    public string StructuralMaterial { get; set; } = "hull_dark";
    public string AccentMaterial { get; set; } = "accent_orange";
    public string GlassMaterial { get; set; } = "glass_cyan";
    public string GlowMaterial { get; set; } = "glow_cyan";

    public static BuildingSpec FromArchetype(BuildingArchetype archetype) => archetype switch
    {
        BuildingArchetype.ArmoredCommandBunker => new BuildingSpec
        {
            Name = "bldg_command_bunker",
            Archetype = archetype,
            BaysX = 4,
            BaysZ = 4,
            BayPitch = 4.0,
            Stories = 2,
            StoryHeight = 3.8,
            IncludeRooftopCommsAndHvac = true,
            IncludeLandingApron = false,
            WallMaterial = "hull_gray",
            StructuralMaterial = "hull_dark",
            AccentMaterial = "accent_orange"
        },
        BuildingArchetype.ColonyHabitatDome => new BuildingSpec
        {
            Name = "bldg_colony_dome",
            Archetype = archetype,
            BaysX = 5,
            BaysZ = 5,
            BayPitch = 4.0,
            Stories = 2,
            StoryHeight = 3.6,
            IncludeGlassWindows = true,
            IncludeRooftopCommsAndHvac = true,
            WallMaterial = "armor_white",
            StructuralMaterial = "hull_dark",
            AccentMaterial = "accent_orange"
        },
        BuildingArchetype.ModularColonyCorridor => new BuildingSpec
        {
            Name = "bldg_colony_corridor",
            Archetype = archetype,
            BaysX = 2,
            BaysZ = 6,
            BayPitch = 3.0,
            Stories = 1,
            StoryHeight = 3.6,
            IncludeGlassWindows = true,
            IncludeRooftopCommsAndHvac = false,
            WallMaterial = "armor_white",
            StructuralMaterial = "hull_dark",
            AccentMaterial = "accent_orange"
        },
        BuildingArchetype.OrbitalTowerModule => new BuildingSpec
        {
            Name = "bldg_orbital_tower",
            Archetype = archetype,
            BaysX = 4,
            BaysZ = 4,
            BayPitch = 4.0,
            Stories = 6,
            StoryHeight = 4.0,
            IncludeGlassWindows = true,
            IncludeRooftopCommsAndHvac = true,
            IncludeLandingApron = true,
            WallMaterial = "armor_white",
            StructuralMaterial = "hull_dark",
            AccentMaterial = "hull_gray"
        },
        BuildingArchetype.StarportHangarComplex => new BuildingSpec
        {
            Name = "bldg_starport_hangar",
            Archetype = archetype,
            BaysX = 6,
            BaysZ = 6,
            BayPitch = 4.0,
            Stories = 3,
            StoryHeight = 4.5,
            IncludeGlassWindows = true,
            IncludeRooftopCommsAndHvac = true,
            IncludeLandingApron = true,
            WallMaterial = "hull_gray",
            StructuralMaterial = "hull_dark",
            AccentMaterial = "accent_orange"
        },
        _ => new BuildingSpec()
    };
}

public sealed class ArchDoorSpec
{
    public ArchDoorStyle Style { get; set; } = ArchDoorStyle.SlidingSciFiAirlock;
    public double Width { get; set; } = 2.4;
    public double Height { get; set; } = 2.8;
    public Vec3 Position { get; set; } = new(0, 0, 8.0);
    public string FrameMaterial { get; set; } = "hull_dark";
    public string DoorMaterial { get; set; } = "hull_gray";
    public string GlowMaterial { get; set; } = "glow_cyan";
}

public sealed class VerticalCirculationSpec
{
    public VerticalCirculationType Kind { get; set; } = VerticalCirculationType.CodeStaircase;
    public double RiseHeight { get; set; } = 4.0;
    public double RunLength { get; set; } = 6.0;
    public double Width { get; set; } = 2.0;
    public Vec3 BasePosition { get; set; } = new(0, 0, 0);
    public string StructureMaterial { get; set; } = "hull_dark";
    public string DeckMaterial { get; set; } = "hull_gray";
    public string GlassMaterial { get; set; } = "glass_cyan";
    public string AccentMaterial { get; set; } = "accent_orange";
    public string Layer { get; set; } = "circulation";
}

public sealed class CatwalkFacadeSpec
{
    public bool IncludeCatwalk { get; set; } = true;
    public double CatwalkLength { get; set; } = 12.0;
    public double CatwalkWidth { get; set; } = 2.0;
    public double CatwalkElevationY { get; set; } = 4.0;
    public bool IncludeSolarRadiatorArray { get; set; } = true;
    public bool IncludeFacadeCurtainRibs { get; set; } = false;
    public Vec3 Anchor { get; set; } = Vec3.Zero;
    public string StructureMaterial { get; set; } = "hull_dark";
    public string AccentMaterial { get; set; } = "accent_orange";
    public string GlowMaterial { get; set; } = "glow_cyan";
    public string Layer { get; set; } = "arch_details";
}

public static class BuildingHardpoints
{
    public const string Entrance = "mount_entrance";
    public const string Roof = "mount_roof";
    public const string LandingPad = "mount_landing_pad";
    public const string Stairwell = "mount_stairwell";
    public const string Catwalk = "mount_catwalk";

    public static Dictionary<string, Vec3> FindMounts(TdcadDocument doc) =>
        AircraftHardpoints.FindMounts(doc);
}

public sealed record BuildingBuildResult(
    List<GeometryElement> GeometryElements,
    List<PtElement> MountPoints,
    List<TdcadElement> AllDocumentElements,
    double TotalWidth,
    double TotalDepth,
    double TotalHeight);

public static class BuildingArchitectureBuilder
{
    public static BuildingBuildResult Build(BuildingSpec spec)
    {
        var geom = new List<GeometryElement>();
        var mounts = new List<PtElement>();
        var layers = new List<LayerDef>
        {
            new() { Name = "outer_walls", Hidden = false, Cutaway = false, Alpha = 0.22f },
            new() { Name = "roof", Hidden = false, Cutaway = false, Alpha = 0.22f }
        };

        int bx = System.Math.Clamp(spec.BaysX, 1, 12);
        int bz = System.Math.Clamp(spec.BaysZ, 1, 12);
        double pitch = System.Math.Clamp(spec.BayPitch, 2.5, 8.0);
        int stories = System.Math.Clamp(spec.Stories, 1, 12);
        double storyH = System.Math.Clamp(spec.StoryHeight, 2.8, 7.0);

        double W = bx * pitch;
        double D = bz * pitch;
        double H = stories * storyH;

        for (int st = 1; st <= stories; st++)
            layers.Add(new LayerDef { Name = $"story_{st}", Hidden = false, Cutaway = false, Alpha = 0.25f });

        // 1. Foundation Plinth & Modular Structural Bay Grid (Floor Slabs + Grid Columns)
        geom.Add(new BoxElement { Material = spec.StructuralMaterial, Layer = "story_1", Position = new Vec3(0, 0.20, 0), Size = new Vec3(W + 0.8, 0.40, D + 0.8) });

        if (spec.IncludeInteriorColumnsAndSlabs)
        {
            for (int st = 0; st < stories; st++)
            {
                string stLayer = $"story_{st + 1}";
                double yFloor = st * storyH;
                if (st > 0)
                    geom.Add(new BoxElement { Material = spec.WallMaterial, Layer = stLayer, Position = new Vec3(0, yFloor, 0), Size = new Vec3(W - 0.3, 0.28, D - 0.3) });

                // Structural columns at every perimeter bay intersection
                for (int ix = 0; ix <= bx; ix++)
                {
                    double cx = -W * 0.5 + ix * pitch;
                    for (int iz = 0; iz <= bz; iz++)
                    {
                        bool isPerimeter = ix == 0 || ix == bx || iz == 0 || iz == bz;
                        if (!isPerimeter && (ix % 2 != 0 || iz % 2 != 0)) continue;
                        double cz = -D * 0.5 + iz * pitch;
                        geom.Add(new BoxElement { Material = spec.StructuralMaterial, Layer = stLayer, Position = new Vec3(cx, yFloor + storyH * 0.5, cz), Size = new Vec3(0.45, storyH, 0.45) });
                    }
                }
            }
        }

        // 2. Archetype-Specific Exterior Architecture on 'outer_walls' and 'roof'!
        Vec3 entrancePos = new(0, 0, D * 0.5 + 0.3);
        Vec3 roofPos = new(0, H + 0.4, 0);
        Vec3 padPos = new(0, H + 0.5, 0);

        switch (spec.Archetype)
        {
            case BuildingArchetype.ArmoredCommandBunker:
                BuildArmoredBunkerShell(geom, spec, W, D, H, stories, storyH);
                break;

            case BuildingArchetype.ColonyHabitatDome:
                BuildHabitatDomeShell(geom, spec, W, D, H);
                roofPos = new Vec3(0, H * 1.15, 0);
                break;

            case BuildingArchetype.ModularColonyCorridor:
                BuildColonyCorridorShell(geom, spec, W, D, storyH, bz, pitch);
                H = storyH;
                roofPos = new Vec3(0, storyH + 0.3, 0);
                break;

            case BuildingArchetype.OrbitalTowerModule:
                BuildOrbitalTowerShell(geom, spec, W, D, H, stories, storyH);
                padPos = new Vec3(0, H + 0.45, 0);
                break;

            case BuildingArchetype.StarportHangarComplex:
                BuildStarportHangarShell(geom, spec, W, D, H, stories, storyH);
                padPos = new Vec3(0, 0.35, D * 0.5 + 12.0);
                break;
        }

        // Optional Exterior / Rooftop Landing Apron Pad (ready for Aircraft / Mechs / Vehicles!)
        if (spec.IncludeLandingApron)
        {
            double padSpan = System.Math.Max(14.0, System.Math.Min(W, 24.0));
            geom.Add(new CylElement { Material = spec.StructuralMaterial, Layer = "roof", Position = padPos, Radius = padSpan * 0.5, Length = 0.45, Segments = 8 });
            geom.Add(new CylElement { Material = spec.GlowMaterial, Layer = "roof", Position = padPos + new Vec3(0, 0.25, 0), Radius = padSpan * 0.42, Length = 0.08, Segments = 16 });
            // "H" landing pad marking bars
            geom.Add(new BoxElement { Material = spec.AccentMaterial, Layer = "roof", Position = padPos + new Vec3(-padSpan * 0.14, 0.26, 0), Size = new Vec3(0.75, 0.08, padSpan * 0.38) });
            geom.Add(new BoxElement { Material = spec.AccentMaterial, Layer = "roof", Position = padPos + new Vec3( padSpan * 0.14, 0.26, 0), Size = new Vec3(0.75, 0.08, padSpan * 0.38) });
            geom.Add(new BoxElement { Material = spec.AccentMaterial, Layer = "roof", Position = padPos + new Vec3(0, 0.26, 0), Size = new Vec3(padSpan * 0.32, 0.08, 0.75) });
        }

        // Optional Rooftop Comms Spire, Radar Dish & HVAC Greeble Cluster
        if (spec.IncludeRooftopCommsAndHvac)
        {
            Vec3 rBase = roofPos + new Vec3(-W * 0.24, 0, -D * 0.22);
            geom.Add(new BoxElement { Material = spec.StructuralMaterial, Layer = "roof", Position = rBase + new Vec3(0, 0.65, 0), Size = new Vec3(2.8, 1.3, 2.2) });
            geom.Add(new CylElement { Material = spec.WallMaterial, Layer = "roof", Position = rBase + new Vec3(1.8, 0.6, 0.4), Radius = 0.55, Length = 1.2, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
            geom.Add(new CylElement { Material = spec.StructuralMaterial, Layer = "roof", Position = rBase + new Vec3(0, 3.8, 0), Radius = 0.18, Length = 5.6, Segments = 10 });
            geom.Add(new CylElement { Material = spec.AccentMaterial, Layer = "roof", Position = rBase + new Vec3(0, 4.6, 0.65), Radius = 1.15, Length = 0.24, Segments = 14, RotationDeg = new Vec3(68, 0, 0) });
            geom.Add(new CylElement { Material = spec.GlowMaterial, Layer = "roof", Position = rBase + new Vec3(0, 6.7, 0), Radius = 0.16, Length = 0.35, Segments = 10 });
        }

        // Architectural Hardpoint Snap Sockets
        mounts.Add(new PtElement { Name = BuildingHardpoints.Entrance, Position = entrancePos });
        mounts.Add(new PtElement { Name = BuildingHardpoints.Roof, Position = roofPos });
        mounts.Add(new PtElement { Name = BuildingHardpoints.LandingPad, Position = padPos });
        mounts.Add(new PtElement { Name = BuildingHardpoints.Stairwell, Position = new Vec3(-W * 0.30, 0, -D * 0.25) });
        mounts.Add(new PtElement { Name = BuildingHardpoints.Catwalk, Position = new Vec3(0, storyH, D * 0.5 + 1.6) });

        var all = new List<TdcadElement>();
        all.AddRange(layers);
        all.AddRange(geom);
        all.AddRange(mounts);

        return new BuildingBuildResult(geom, mounts, all, W, D, H);
    }

    private static void BuildArmoredBunkerShell(List<GeometryElement> g, BuildingSpec s, double W, double D, double H, int stories, double storyH)
    {
        // Sloped brutalist bunker perimeter walls + corner buttresses
        g.Add(new BoxElement { Material = s.WallMaterial, Layer = "outer_walls", Position = new Vec3(0, H * 0.5, -D * 0.5), Size = new Vec3(W, H, 0.65) });
        g.Add(new BoxElement { Material = s.WallMaterial, Layer = "outer_walls", Position = new Vec3(-W * 0.5, H * 0.5, 0), Size = new Vec3(0.65, H, D) });
        g.Add(new BoxElement { Material = s.WallMaterial, Layer = "outer_walls", Position = new Vec3( W * 0.5, H * 0.5, 0), Size = new Vec3(0.65, H, D) });
        // Front wall split around central doorway portal
        double wingW = System.Math.Max(1.2, (W - 3.2) * 0.5);
        g.Add(new BoxElement { Material = s.WallMaterial, Layer = "outer_walls", Position = new Vec3(-W * 0.5 + wingW * 0.5, H * 0.5, D * 0.5), Size = new Vec3(wingW, H, 0.65) });
        g.Add(new BoxElement { Material = s.WallMaterial, Layer = "outer_walls", Position = new Vec3( W * 0.5 - wingW * 0.5, H * 0.5, D * 0.5), Size = new Vec3(wingW, H, 0.65) });
        if (H > 3.2)
            g.Add(new BoxElement { Material = s.WallMaterial, Layer = "outer_walls", Position = new Vec3(0, 3.0 + (H - 3.0) * 0.5, D * 0.5), Size = new Vec3(3.4, H - 3.0, 0.65) });

        // 4 sloped corner blast buttresses
        foreach (double sx in new[] { -1.0, 1.0 })
            foreach (double sz in new[] { -1.0, 1.0 })
                g.Add(new WedgeElement { Material = s.StructuralMaterial, Layer = "outer_walls", Position = new Vec3(sx * (W * 0.5 + 0.65), H * 0.42, sz * (D * 0.5 + 0.2)), Size = new Vec3(1.5, H * 0.84, 1.8), RotationDeg = new Vec3(0, sx > 0 ? 90 : -90, 0) });

        // Armored horizontal observation window slits on upper stories
        if (s.IncludeGlassWindows)
        {
            for (int st = 0; st < stories; st++)
            {
                double wy = st * storyH + storyH * 0.62;
                g.Add(new BoxElement { Material = s.GlassMaterial, Layer = "outer_walls", Position = new Vec3(-W * 0.5 - 0.12, wy, 0), Size = new Vec3(0.45, 0.95, D * 0.68) });
                g.Add(new BoxElement { Material = s.GlassMaterial, Layer = "outer_walls", Position = new Vec3( W * 0.5 + 0.12, wy, 0), Size = new Vec3(0.45, 0.95, D * 0.68) });
            }
        }

        // Reinforced beveled roof slab + armored parapet lip
        g.Add(new BoxElement { Material = s.WallMaterial, Layer = "roof", Position = new Vec3(0, H + 0.30, 0), Size = new Vec3(W + 1.0, 0.60, D + 1.0) });
        g.Add(new BoxElement { Material = s.AccentMaterial, Layer = "roof", Position = new Vec3(0, H + 0.72, D * 0.5 + 0.35), Size = new Vec3(W + 0.6, 0.35, 0.35) });
    }

    private static void BuildHabitatDomeShell(List<GeometryElement> g, BuildingSpec s, double W, double D, double H)
    {
        double R = System.Math.Min(W, D) * 0.48;
        // Tiered octagonal/cylindrical pressurized habitat dome + structural geodesic ribs
        g.Add(new CylElement { Material = s.WallMaterial, Layer = "outer_walls", Position = new Vec3(0, H * 0.25, 0), Radius = R, Length = H * 0.50, Segments = 16 });
        g.Add(new CylElement { Material = s.IncludeGlassWindows ? s.GlassMaterial : s.WallMaterial, Layer = "outer_walls", Position = new Vec3(0, H * 0.64, 0), Radius = R * 0.84, Length = H * 0.30, Segments = 16 });
        g.Add(new CylElement { Material = s.WallMaterial, Layer = "roof", Position = new Vec3(0, H * 0.92, 0), Radius = R * 0.58, Length = H * 0.28, Segments = 16 });
        g.Add(new CylElement { Material = s.AccentMaterial, Layer = "roof", Position = new Vec3(0, H * 1.10, 0), Radius = R * 0.28, Length = H * 0.14, Segments = 14 });

        // 8 radial exterior geodesic exoskeleton ribs
        for (int i = 0; i < 8; i++)
        {
            double ang = i * System.Math.PI / 4.0;
            double deg = ang * 180.0 / System.Math.PI;
            g.Add(new BoxElement { Material = s.StructuralMaterial, Layer = "outer_walls", Position = new Vec3(System.Math.Cos(ang) * R * 0.98, H * 0.44, System.Math.Sin(ang) * R * 0.98), Size = new Vec3(0.45, H * 0.86, 0.65), RotationDeg = new Vec3(0, -deg, 0) });
        }

        // Pressurized forward airlock entry vestibule tunnel
        g.Add(new BoxElement { Material = s.WallMaterial, Layer = "outer_walls", Position = new Vec3(0, 1.7, R + 1.4), Size = new Vec3(3.6, 3.4, 3.2) });
        g.Add(new BoxElement { Material = s.AccentMaterial, Layer = "outer_walls", Position = new Vec3(0, 3.45, R + 1.4), Size = new Vec3(3.8, 0.25, 3.3) });
    }

    private static void BuildColonyCorridorShell(List<GeometryElement> g, BuildingSpec s, double W, double D, double storyH, int bz, double pitch)
    {
        // Classic sci-fi octagonal ribbed corridor tube with floor grates, ceiling light spine & bulkhead arches!
        g.Add(new BoxElement { Material = s.WallMaterial, Layer = "outer_walls", Position = new Vec3(-W * 0.5, storyH * 0.5, 0), Size = new Vec3(0.38, storyH * 0.72, D) });
        g.Add(new BoxElement { Material = s.WallMaterial, Layer = "outer_walls", Position = new Vec3( W * 0.5, storyH * 0.5, 0), Size = new Vec3(0.38, storyH * 0.72, D) });
        // Chamfered upper corridor shoulder panels & ceiling roof
        g.Add(new BoxElement { Material = s.WallMaterial, Layer = "roof", Position = new Vec3(-W * 0.36, storyH * 0.88, 0), Size = new Vec3(W * 0.34, 0.34, D), RotationDeg = new Vec3(0, 0, 35) });
        g.Add(new BoxElement { Material = s.WallMaterial, Layer = "roof", Position = new Vec3( W * 0.36, storyH * 0.88, 0), Size = new Vec3(W * 0.34, 0.34, D), RotationDeg = new Vec3(0, 0, -35) });
        g.Add(new BoxElement { Material = s.WallMaterial, Layer = "roof", Position = new Vec3(0, storyH, 0), Size = new Vec3(W * 0.56, 0.34, D) });
        // Overhead glowing strip light running corridor length
        g.Add(new BoxElement { Material = s.GlowMaterial, Layer = "roof", Position = new Vec3(0, storyH - 0.18, 0), Size = new Vec3(0.45, 0.10, D * 0.94) });

        // Ribbed transverse bulkhead structural arches every bay
        for (int i = 0; i <= bz; i++)
        {
            double z = -D * 0.5 + i * pitch;
            g.Add(new BoxElement { Material = s.StructuralMaterial, Layer = "story_1", Position = new Vec3(-W * 0.45, storyH * 0.5, z), Size = new Vec3(0.55, storyH * 0.92, 0.48) });
            g.Add(new BoxElement { Material = s.StructuralMaterial, Layer = "story_1", Position = new Vec3( W * 0.45, storyH * 0.5, z), Size = new Vec3(0.55, storyH * 0.92, 0.48) });
            g.Add(new BoxElement { Material = s.AccentMaterial, Layer = "roof", Position = new Vec3(0, storyH - 0.12, z), Size = new Vec3(W * 0.96, 0.44, 0.48) });
        }
    }

    private static void BuildOrbitalTowerShell(List<GeometryElement> g, BuildingSpec s, double W, double D, double H, int stories, double storyH)
    {
        // Sleek multi-story curtain-wall glass tower + heavy armored corner exoskeleton piers
        for (int st = 0; st < stories; st++)
        {
            double ym = st * storyH + storyH * 0.5;
            string wallMat = s.IncludeGlassWindows ? s.GlassMaterial : s.WallMaterial;
            // Curtain glass panels
            g.Add(new BoxElement { Material = wallMat, Layer = "outer_walls", Position = new Vec3(0, ym, -D * 0.5), Size = new Vec3(W - 1.2, storyH - 0.75, 0.25) });
            g.Add(new BoxElement { Material = wallMat, Layer = "outer_walls", Position = new Vec3(0, ym,  D * 0.5), Size = new Vec3(W - 1.2, storyH - 0.75, 0.25) });
            g.Add(new BoxElement { Material = wallMat, Layer = "outer_walls", Position = new Vec3(-W * 0.5, ym, 0), Size = new Vec3(0.25, storyH - 0.75, D - 1.2) });
            g.Add(new BoxElement { Material = wallMat, Layer = "outer_walls", Position = new Vec3( W * 0.5, ym, 0), Size = new Vec3(0.25, storyH - 0.75, D - 1.2) });
            // Horizontal architectural spandrel bands around each floor
            g.Add(new BoxElement { Material = s.WallMaterial, Layer = "outer_walls", Position = new Vec3(0, st * storyH + 0.35, 0), Size = new Vec3(W + 0.35, 0.65, D + 0.35) });
        }
        // Heavy vertical exoskeleton corner fins
        foreach (double sx in new[] { -1.0, 1.0 })
            foreach (double sz in new[] { -1.0, 1.0 })
                g.Add(new BoxElement { Material = s.StructuralMaterial, Layer = "outer_walls", Position = new Vec3(sx * (W * 0.5 + 0.25), H * 0.5, sz * (D * 0.5 + 0.25)), Size = new Vec3(1.15, H + 0.8, 1.15) });

        g.Add(new BoxElement { Material = s.WallMaterial, Layer = "roof", Position = new Vec3(0, H + 0.25, 0), Size = new Vec3(W + 0.8, 0.55, D + 0.8) });
    }

    private static void BuildStarportHangarShell(List<GeometryElement> g, BuildingSpec s, double W, double D, double H, int stories, double storyH)
    {
        // Massive clear-span hangar bay open on front (+Z) + attached starboard ATC control tower!
        g.Add(new BoxElement { Material = s.WallMaterial, Layer = "outer_walls", Position = new Vec3(0, H * 0.5, -D * 0.5), Size = new Vec3(W, H, 0.75) });
        g.Add(new BoxElement { Material = s.WallMaterial, Layer = "outer_walls", Position = new Vec3(-W * 0.5, H * 0.5, 0), Size = new Vec3(0.75, H, D) });
        g.Add(new BoxElement { Material = s.WallMaterial, Layer = "outer_walls", Position = new Vec3( W * 0.5, H * 0.5, 0), Size = new Vec3(0.75, H, D) });
        // Chamfered hangar roof vault
        g.Add(new BoxElement { Material = s.WallMaterial, Layer = "roof", Position = new Vec3(0, H + 0.35, 0), Size = new Vec3(W + 1.2, 0.75, D + 0.8) });
        // Glowing hazard portal beam over open front hangar mouth
        g.Add(new BoxElement { Material = s.AccentMaterial, Layer = "outer_walls", Position = new Vec3(0, H - 0.6, D * 0.5), Size = new Vec3(W, 1.2, 0.9) });
        g.Add(new BoxElement { Material = s.GlowMaterial, Layer = "outer_walls", Position = new Vec3(0, 0.26, 0), Size = new Vec3(0.45, 0.08, D * 0.92) });

        // Attached Starport Air-Traffic Control Tower on starboard flank!
        double towerX = W * 0.5 + 3.2;
        double towerH = H + storyH * 1.4;
        g.Add(new BoxElement { Material = s.StructuralMaterial, Layer = "outer_walls", Position = new Vec3(towerX, towerH * 0.5, -D * 0.25), Size = new Vec3(4.8, towerH, 5.4) });
        g.Add(new BoxElement { Material = s.GlassMaterial, Layer = "outer_walls", Position = new Vec3(towerX, towerH + 1.4, -D * 0.25), Size = new Vec3(6.2, 2.6, 6.4) });
        g.Add(new BoxElement { Material = s.WallMaterial, Layer = "roof", Position = new Vec3(towerX, towerH + 2.9, -D * 0.25), Size = new Vec3(6.8, 0.55, 7.0) });
    }

    /// <summary>
    /// Builds parametric sci-fi airlocks, circular pressure hatches, or giant mech/vehicle garage doors
    /// with toggleable 'doors_open' and 'doors_closed' layers!
    /// </summary>
    public static List<TdcadElement> BuildDoorOrAirlock(ArchDoorSpec spec)
    {
        var els = new List<TdcadElement>
        {
            new LayerDef { Name = "doors_open", Hidden = false },
            new LayerDef { Name = "doors_closed", Hidden = true }
        };

        Vec3 p = spec.Position;
        double w = System.Math.Max(1.0, spec.Width);
        double h = System.Math.Max(2.0, spec.Height);

        // Heavy outer bulkhead frame (always visible on story_1)
        els.Add(new BoxElement { Material = spec.FrameMaterial, Layer = "story_1", Position = p + new Vec3(-w * 0.5 - 0.22, h * 0.5, 0), Size = new Vec3(0.44, h + 0.4, 0.65) });
        els.Add(new BoxElement { Material = spec.FrameMaterial, Layer = "story_1", Position = p + new Vec3( w * 0.5 + 0.22, h * 0.5, 0), Size = new Vec3(0.44, h + 0.4, 0.65) });
        els.Add(new BoxElement { Material = spec.FrameMaterial, Layer = "story_1", Position = p + new Vec3(0, h + 0.22, 0), Size = new Vec3(w + 0.88, 0.44, 0.65) });

        switch (spec.Style)
        {
            case ArchDoorStyle.CircularPressureHatch:
            {
                double r = System.Math.Min(w, h) * 0.48;
                Vec3 c = p + new Vec3(0, r + 0.15, 0);
                els.Add(new CylElement { Material = spec.FrameMaterial, Layer = "story_1", Position = c, Radius = r + 0.25, Length = 0.55, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
                // CLOSED: sealed pressure hatch disc + locking wheel spokes
                els.Add(new CylElement { Material = spec.DoorMaterial, Layer = "doors_closed", Position = c, Radius = r, Length = 0.32, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });
                els.Add(new BoxElement { Material = "accent_orange", Layer = "doors_closed", Position = c + new Vec3(0, 0, 0.20), Size = new Vec3(r * 1.2, 0.14, 0.10) });
                // OPEN: hatch swung aside + glowing open status indicator
                els.Add(new CylElement { Material = spec.DoorMaterial, Layer = "doors_open", Position = c + new Vec3(r * 1.45, 0, r * 0.65), Radius = r, Length = 0.30, Segments = 16, RotationDeg = new Vec3(90, 75, 0) });
                els.Add(new BoxElement { Material = spec.GlowMaterial, Layer = "doors_open", Position = p + new Vec3(0, h + 0.22, 0.36), Size = new Vec3(w * 0.6, 0.14, 0.08) });
                break;
            }

            case ArchDoorStyle.VehicleMechGarageDoor:
            {
                // CLOSED: heavy ribbed sectional blast bay door
                for (int i = 0; i < 4; i++)
                {
                    double sy = (i + 0.5) * (h / 4.0);
                    els.Add(new BoxElement { Material = (i % 2 == 0) ? spec.DoorMaterial : spec.FrameMaterial, Layer = "doors_closed", Position = p + new Vec3(0, sy, 0), Size = new Vec3(w - 0.06, (h / 4.0) - 0.06, 0.36) });
                }
                els.Add(new BoxElement { Material = "accent_orange", Layer = "doors_closed", Position = p + new Vec3(0, 0.35, 0.20), Size = new Vec3(w * 0.92, 0.22, 0.06) });
                // OPEN: retracted overhead armored leaf stack + glowing green clearance bar
                els.Add(new BoxElement { Material = spec.DoorMaterial, Layer = "doors_open", Position = p + new Vec3(0, h - 0.25, -0.55), Size = new Vec3(w - 0.06, 0.55, 1.25) });
                els.Add(new BoxElement { Material = spec.GlowMaterial, Layer = "doors_open", Position = p + new Vec3(0, h + 0.22, 0.36), Size = new Vec3(w * 0.85, 0.16, 0.08) });
                break;
            }

            default: // SlidingSciFiAirlock
            {
                double leafW = w * 0.5;
                // CLOSED: interlocking twin armored leaves + amber lock strip
                els.Add(new BoxElement { Material = spec.DoorMaterial, Layer = "doors_closed", Position = p + new Vec3(-leafW * 0.5, h * 0.5, 0), Size = new Vec3(leafW - 0.04, h - 0.06, 0.28) });
                els.Add(new BoxElement { Material = spec.DoorMaterial, Layer = "doors_closed", Position = p + new Vec3( leafW * 0.5, h * 0.5, 0), Size = new Vec3(leafW - 0.04, h - 0.06, 0.28) });
                els.Add(new BoxElement { Material = "glow_amber", Layer = "doors_closed", Position = p + new Vec3(0, h + 0.22, 0.36), Size = new Vec3(w * 0.5, 0.12, 0.08) });
                // OPEN: leaves retracted into left & right bulkhead pockets + cyan open status
                els.Add(new BoxElement { Material = spec.DoorMaterial, Layer = "doors_open", Position = p + new Vec3(-w * 0.85, h * 0.5, 0), Size = new Vec3(leafW * 0.5, h - 0.06, 0.26) });
                els.Add(new BoxElement { Material = spec.DoorMaterial, Layer = "doors_open", Position = p + new Vec3( w * 0.85, h * 0.5, 0), Size = new Vec3(leafW * 0.5, h - 0.06, 0.26) });
                els.Add(new BoxElement { Material = spec.GlowMaterial, Layer = "doors_open", Position = p + new Vec3(0, h + 0.22, 0.36), Size = new Vec3(w * 0.5, 0.12, 0.08) });
                break;
            }
        }

        return els;
    }

    /// <summary>
    /// Builds vertical circulation: code-calibrated staircases, sloped vehicle/mech access ramps
    /// (with slope-angle readout), or glass/armored sci-fi elevator shafts!
    /// </summary>
    public static (List<TdcadElement> Elements, string Summary) BuildVerticalCirculation(VerticalCirculationSpec spec)
    {
        var els = new List<TdcadElement>
        {
            new LayerDef { Name = spec.Layer, Hidden = false, Cutaway = false, Alpha = 0.25f }
        };

        Vec3 o = spec.BasePosition;
        double rise = System.Math.Max(1.0, spec.RiseHeight);
        double run = System.Math.Max(1.5, spec.RunLength);
        double w = System.Math.Max(0.9, spec.Width);

        switch (spec.Kind)
        {
            case VerticalCirculationType.CodeStaircase:
            {
                int steps = System.Math.Clamp((int)System.Math.Round(rise / 0.18), 5, 36);
                double stepH = rise / steps;
                double stepD = run / steps;

                for (int i = 0; i < steps; i++)
                {
                    double y = (i + 0.5) * stepH;
                    double z = (i + 0.5) * stepD;
                    els.Add(new BoxElement { Material = spec.DeckMaterial, Layer = spec.Layer, Position = o + new Vec3(0, y, z), Size = new Vec3(w, stepH, stepD + 0.04) });
                }
                // Sloped side stringers & safety handrails
                double diag = System.Math.Sqrt(rise * rise + run * run);
                double slopeDeg = System.Math.Atan2(rise, run) * 180.0 / System.Math.PI;
                foreach (double sx in new[] { -w * 0.5 - 0.06, w * 0.5 + 0.06 })
                {
                    els.Add(new BoxElement { Material = spec.StructureMaterial, Layer = spec.Layer, Position = o + new Vec3(sx, rise * 0.5, run * 0.5), Size = new Vec3(0.12, 0.26, diag), RotationDeg = new Vec3(-slopeDeg, 0, 0) });
                    els.Add(new BoxElement { Material = spec.AccentMaterial, Layer = spec.Layer, Position = o + new Vec3(sx, rise * 0.5 + 1.0, run * 0.5), Size = new Vec3(0.08, 0.08, diag), RotationDeg = new Vec3(-slopeDeg, 0, 0) });
                    // Vertical handrail posts
                    for (int p = 0; p <= 3; p++)
                    {
                        double t = p / 3.0;
                        els.Add(new BoxElement { Material = spec.StructureMaterial, Layer = spec.Layer, Position = o + new Vec3(sx, rise * t + 0.5, run * t), Size = new Vec3(0.07, 1.0, 0.07) });
                    }
                }
                return (els, $"Built {steps}-step staircase ({stepH * 100:0.#}cm rise × {stepD * 100:0.#}cm tread, {slopeDeg:0.#}° slope).");
            }

            case VerticalCirculationType.SlopedAccessRamp:
            {
                double diag = System.Math.Sqrt(rise * rise + run * run);
                double slopeDeg = System.Math.Atan2(rise, run) * 180.0 / System.Math.PI;
                els.Add(new BoxElement { Material = spec.DeckMaterial, Layer = spec.Layer, Position = o + new Vec3(0, rise * 0.5, run * 0.5), Size = new Vec3(w, 0.24, diag), RotationDeg = new Vec3(-slopeDeg, 0, 0) });
                foreach (double sx in new[] { -w * 0.5 - 0.08, w * 0.5 + 0.08 })
                    els.Add(new BoxElement { Material = spec.AccentMaterial, Layer = spec.Layer, Position = o + new Vec3(sx, rise * 0.5 + 0.24, run * 0.5), Size = new Vec3(0.16, 0.35, diag), RotationDeg = new Vec3(-slopeDeg, 0, 0) });

                string rating = slopeDeg <= 12.0 ? "Vehicle/ADA Friendly" : (slopeDeg <= 22.0 ? "Armored Vehicle/Mech Grade" : "Steep Assault Ramp");
                return (els, $"Built {w:0.#}m wide ramp ({slopeDeg:0.#}° slope — {rating}).");
            }

            default: // GlassElevatorShaft
            {
                double shaftW = System.Math.Max(2.2, w);
                // 4 armored corner guide rails
                foreach (double sx in new[] { -shaftW * 0.5, shaftW * 0.5 })
                    foreach (double sz in new[] { -shaftW * 0.5, shaftW * 0.5 })
                        els.Add(new BoxElement { Material = spec.StructureMaterial, Layer = spec.Layer, Position = o + new Vec3(sx, rise * 0.5, sz), Size = new Vec3(0.24, rise + 0.4, 0.24) });
                // Panoramic glass enclosure + illuminated elevator cab at mid-height
                els.Add(new BoxElement { Material = spec.GlassMaterial, Layer = spec.Layer, Position = o + new Vec3(0, rise * 0.5, 0), Size = new Vec3(shaftW - 0.16, rise, shaftW - 0.16) });
                els.Add(new BoxElement { Material = spec.DeckMaterial, Layer = spec.Layer, Position = o + new Vec3(0, 1.35, 0), Size = new Vec3(shaftW - 0.45, 2.5, shaftW - 0.45) });
                els.Add(new BoxElement { Material = "glow_cyan", Layer = spec.Layer, Position = o + new Vec3(0, 2.55, 0), Size = new Vec3(shaftW - 0.65, 0.12, shaftW - 0.65) });
                return (els, $"Built {rise:0.#}m glass elevator shaft & cab.");
            }
        }
    }

    /// <summary>
    /// Builds modular elevated catwalks with safety railings, support struts, exterior solar/radiator arrays,
    /// and optional illuminated exterior curtain-wall rib modules!
    /// </summary>
    public static List<TdcadElement> BuildCatwalkAndFacade(CatwalkFacadeSpec spec)
    {
        var els = new List<TdcadElement>
        {
            new LayerDef { Name = spec.Layer, Hidden = false, Cutaway = false, Alpha = 0.25f }
        };

        Vec3 o = spec.Anchor;
        if (spec.IncludeCatwalk)
        {
            double len = System.Math.Max(3.0, spec.CatwalkLength);
            double w = System.Math.Max(1.0, spec.CatwalkWidth);
            double y = spec.CatwalkElevationY;

            // Gridded catwalk deck + twin edge beams
            els.Add(new BoxElement { Material = spec.StructureMaterial, Layer = spec.Layer, Position = new Vec3(o.X, y, o.Z), Size = new Vec3(len, 0.16, w) });
            foreach (double sz in new[] { -w * 0.5, w * 0.5 })
            {
                // Upper & mid safety railings
                els.Add(new BoxElement { Material = spec.AccentMaterial, Layer = spec.Layer, Position = new Vec3(o.X, y + 1.05, o.Z + sz), Size = new Vec3(len, 0.06, 0.06) });
                els.Add(new BoxElement { Material = spec.StructureMaterial, Layer = spec.Layer, Position = new Vec3(o.X, y + 0.55, o.Z + sz), Size = new Vec3(len, 0.05, 0.05) });
                // Vertical stanchion posts every 2.0m
                int posts = System.Math.Max(2, (int)System.Math.Ceiling(len / 2.0) + 1);
                for (int i = 0; i < posts; i++)
                {
                    double px = o.X - len * 0.5 + (i / (double)(posts - 1)) * len;
                    els.Add(new BoxElement { Material = spec.StructureMaterial, Layer = spec.Layer, Position = new Vec3(px, y + 0.52, o.Z + sz), Size = new Vec3(0.06, 1.05, 0.06) });
                }
            }
            // Angled under-deck support struts at both ends
            foreach (double sx in new[] { -len * 0.42, len * 0.42 })
                els.Add(new BoxElement { Material = spec.StructureMaterial, Layer = spec.Layer, Position = new Vec3(o.X + sx, y * 0.5, o.Z), Size = new Vec3(0.24, y, 0.24) });
        }

        if (spec.IncludeSolarRadiatorArray)
        {
            Vec3 basePos = o + new Vec3(0, spec.CatwalkElevationY + 1.2, -3.0);
            els.Add(new CylElement { Material = spec.StructureMaterial, Layer = spec.Layer, Position = basePos, Radius = 0.22, Length = 2.4, Segments = 10 });
            for (int i = -1; i <= 1; i++)
            {
                els.Add(new BoxElement { Material = "hull_dark", Layer = spec.Layer, Position = basePos + new Vec3(i * 2.8, 1.4, 0), Size = new Vec3(2.4, 0.10, 4.2), RotationDeg = new Vec3(24, 0, 0) });
                els.Add(new BoxElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = basePos + new Vec3(i * 2.8, 1.46, 0), Size = new Vec3(2.1, 0.04, 3.8), RotationDeg = new Vec3(24, 0, 0) });
            }
        }

        if (spec.IncludeFacadeCurtainRibs)
        {
            for (int i = -3; i <= 3; i++)
            {
                els.Add(new BoxElement { Material = spec.StructureMaterial, Layer = spec.Layer, Position = o + new Vec3(i * 2.0, spec.CatwalkElevationY, 0.5), Size = new Vec3(0.28, 8.0, 0.65) });
                els.Add(new BoxElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = o + new Vec3(i * 2.0, spec.CatwalkElevationY, 0.85), Size = new Vec3(0.08, 7.6, 0.08) });
            }
        }

        return els;
    }
}
