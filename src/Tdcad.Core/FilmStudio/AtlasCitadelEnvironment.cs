using Tdcad.Core.Document;
using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Math;
using Tdcad.Core.Scene;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Monumental 1:1 real-world meter scale Ground-Mode Military Plaza &amp; Aegis Command Tower environment
/// built to showcase the towering 17.81 m (5-story) stature and majesty of the 100-ton <b>AS7-D Atlas</b>
/// marching right past our parked <b>Partisan AA Vehicle</b> and <b>Arrow IV Assault Vehicle</b>.
/// </summary>
public static class AtlasCitadelEnvironment
{
    public const string PlazaGroundAssetId    = "atlas_plaza_ground";
    public const string CommandTowerAssetId   = "atlas_command_tower";
    public const string HangarWingAssetId     = "atlas_hangar_wing";
    public const string PlazaPropsAssetId     = "atlas_plaza_props";
    public const string IncomingMissileAssetId = "atlas_incoming_missile";
    public const string SalvoRocketAssetId    = "atlas_salvo_rocket";
    public const string DebrisChunkAssetId    = "atlas_debris_chunk";
    public const string BunkerChunkPrefix     = "atlas_bunker_chunk_";

    public sealed record BunkerChunkSpec(
        string AssetId,
        Vec3 LocalCenter,
        Vec3 EjectVelocity,
        Vec3 AngularVelDeg);

    public sealed record CitadelAnchors(
        Vec3 PartisanParkPos,
        double PartisanParkYawDeg,
        Vec3 Arrow4ParkPos,
        double Arrow4ParkYawDeg,
        Vec3 BunkerCenter,
        IReadOnlyList<BunkerChunkSpec> BunkerChunks,
        IReadOnlyList<Vec3> LampLightPositions,
        string FootScorchDecalPath);

    public static FilmAtmosphereState CreateHeroAtmosphere(double timeSeconds, bool dramaticCombatSky = false)
    {
        var cfg = new LandscapeConfig
        {
            EnvironmentMode = FilmEnvironmentMode.AtmosphereGround,
            SkyPreset = dramaticCombatSky ? SkyAtmospherePreset.UrbanCombatDusk : SkyAtmospherePreset.GoldenHourAlpine,
            SunDirX = 0.62,
            SunDirY = dramaticCombatSky ? 0.26 : 0.34,
            SunDirZ = -0.72,
            CloudCoverage = dramaticCombatSky ? 0.72f : 0.52f,
            FogDensity = dramaticCombatSky ? 0.00072f : 0.00048f
        };
        return cfg.ToAtmosphereState(timeSeconds, spaceBlend01: 0f);
    }

    public static CitadelAnchors BuildIntoLibrary(FilmAssetLibrary library, string texturesDir)
    {
        Directory.CreateDirectory(texturesDir);
        IndustrialTextureGenerator.GenerateUrbanCombatTextures(texturesDir);
        string Tex(string file) => Path.GetFullPath(Path.Combine(texturesDir, file));

        var lampPositions = new List<Vec3>();

        library.Assets[PlazaGroundAssetId]     = BuildPlazaGround(Tex);
        library.Assets[CommandTowerAssetId]    = BuildAegisCommandTower(Tex);
        library.Assets[HangarWingAssetId]      = BuildHangarAndSkyline(Tex);
        library.Assets[PlazaPropsAssetId]      = BuildHumanScalePlazaProps(Tex, lampPositions);
        library.Assets[IncomingMissileAssetId] = BuildMissileMicroAsset(isHostile: true);
        library.Assets[SalvoRocketAssetId]     = BuildMissileMicroAsset(isHostile: false);
        library.Assets[DebrisChunkAssetId]     = BuildDebrisMicroAsset();

        Vec3 bunkerCenter = new(6.5, 0.0, 112.0);
        var bunkerChunks = BuildDestructibleTargetBunker(library, bunkerCenter, Tex);

        return new CitadelAnchors(
            PartisanParkPos: new Vec3(-8.6, 0.0, 10.5),
            PartisanParkYawDeg: 144.0,
            Arrow4ParkPos: new Vec3(-8.8, 0.0, 25.0),
            Arrow4ParkYawDeg: 132.0,
            BunkerCenter: bunkerCenter,
            BunkerChunks: bunkerChunks,
            LampLightPositions: lampPositions,
            FootScorchDecalPath: Tex("urban_tire_skid_decal.png"));
    }

    // -------------------------------------------------------------------------
    // 1. CEREMONIAL BOULEVARD, MOTOR POOL PARKING APRON & HORIZON GROUND PLANE
    // -------------------------------------------------------------------------
    private static BuiltScene BuildPlazaGround(Func<string, string> tex)
    {
        var doc = new TdcadDocument { Unit = "meters" };
        AddMat(doc, "ac_asphalt",  new Color4(0.88f, 0.89f, 0.92f, 1f), 0.84f, 0.05f, 0f, tex("urban_street_asphalt.png"));
        AddMat(doc, "ac_concrete", new Color4(0.92f, 0.91f, 0.88f, 1f), 0.88f, 0.03f, 0f, tex("urban_sidewalk_concrete.png"));
        AddMat(doc, "ac_dirt",     new Color4(0.76f, 0.72f, 0.66f, 1f), 0.94f, 0.02f, 0f, tex("urban_rubble_debris.png"));
        AddMat(doc, "ac_paint_w",  new Color4(0.92f, 0.93f, 0.94f, 1f), 0.62f, 0.04f);
        AddMat(doc, "ac_paint_y",  new Color4(0.92f, 0.74f, 0.18f, 1f), 0.58f, 0.06f);
        AddMat(doc, "ac_curb",     new Color4(0.56f, 0.55f, 0.52f, 1f), 0.86f, 0.04f);

        void Add(GeometryElement el) => doc.Lines.Add(new DocumentLine { Element = el });

        // Vast outer airfield / metropolitan base floor so horizon is completely solid
        Add(new QuadElement
        {
            Material = "ac_dirt",
            P1 = new Vec3(-420, -0.08, -220), P2 = new Vec3(420, -0.08, -220),
            P3 = new Vec3(420, -0.08, 420),   P4 = new Vec3(-420, -0.08, 420),
            Uv1 = new Vec2(0, 0), Uv2 = new Vec2(64, 0), Uv3 = new Vec2(64, 48), Uv4 = new Vec2(0, 48),
            HasExplicitUv = true
        });

        // Main heavy-armor concrete boulevard (X in [-2.5, +17.5], Z in [-90, +165])
        Add(new QuadElement
        {
            Material = "ac_asphalt",
            P1 = new Vec3(-2.5, 0.0, -90), P2 = new Vec3(17.5, 0.0, -90),
            P3 = new Vec3(17.5, 0.0, 165), P4 = new Vec3(-2.5, 0.0, 165),
            Uv1 = new Vec2(0, 0), Uv2 = new Vec2(3.5, 0), Uv3 = new Vec2(3.5, 36), Uv4 = new Vec2(0, 36),
            HasExplicitUv = true
        });

        // West Motor Pool & Command Tower Ceremonial Concrete Apron (X in [-45, -2.5], Z in [-45, +75])
        Add(new QuadElement
        {
            Material = "ac_concrete",
            P1 = new Vec3(-45.0, 0.015, -45), P2 = new Vec3(-2.5, 0.015, -45),
            P3 = new Vec3(-2.5, 0.015, 75),   P4 = new Vec3(-45.0, 0.015, 75),
            Uv1 = new Vec2(0, 0), Uv2 = new Vec2(10, 0), Uv3 = new Vec2(10, 28), Uv4 = new Vec2(0, 28),
            HasExplicitUv = true
        });

        // East Logistics Sidewalk & Hangar Apron (X in [+17.5, +68], Z in [-45, +85])
        Add(new QuadElement
        {
            Material = "ac_concrete",
            P1 = new Vec3(17.5, 0.015, -45), P2 = new Vec3(68.0, 0.015, -45),
            P3 = new Vec3(68.0, 0.015, 85),  P4 = new Vec3(17.5, 0.015, 85),
            Uv1 = new Vec2(0, 0), Uv2 = new Vec2(12, 0), Uv3 = new Vec2(12, 30), Uv4 = new Vec2(0, 30),
            HasExplicitUv = true
        });

        // Crisp road lane markings & pedestrian crosswalks (strong instant human-scale visual cues!)
        for (double z = -60; z <= 130; z += 9.5)
        {
            Add(new BoxElement { Material = "ac_paint_y", Position = new Vec3(7.5, 0.02, z), Size = new Vec3(0.28, 0.03, 4.4) });
        }
        // Boulevard edge lines
        Add(new BoxElement { Material = "ac_paint_w", Position = new Vec3(-1.8, 0.02, 30), Size = new Vec3(0.22, 0.03, 180) });
        Add(new BoxElement { Material = "ac_paint_w", Position = new Vec3(16.8, 0.02, 30), Size = new Vec3(0.22, 0.03, 180) });

        // Zebra crosswalks right in front of the Aegis Tower lobby (Z = -2.0 and Z = +36.0)
        foreach (double cz in new[] { -2.0, 36.0 })
        {
            for (double cx = -0.5; cx <= 15.5; cx += 1.6)
                Add(new BoxElement { Material = "ac_paint_w", Position = new Vec3(cx, 0.025, cz), Size = new Vec3(0.75, 0.03, 3.6) });
        }

        // Yellow painted Motor Pool parking bay lines flanking our parked Partisan & Arrow IV!
        foreach (double pz in new[] { 4.2, 16.8, 32.8 })
            Add(new BoxElement { Material = "ac_paint_y", Position = new Vec3(-8.8, 0.03, pz), Size = new Vec3(9.4, 0.03, 0.24) });
        Add(new BoxElement { Material = "ac_paint_y", Position = new Vec3(-13.4, 0.03, 18.5), Size = new Vec3(0.24, 0.03, 28.8) });

        // Raised stone curbs along the boulevard
        Add(new BoxElement { Material = "ac_curb", Position = new Vec3(17.7, 0.14, 22), Size = new Vec3(0.42, 0.28, 128) });

        return SceneBuilder.Build(doc);
    }

    // -------------------------------------------------------------------------
    // 2. RECOGNIZABLE 12-STORY (46 m TALL) AEGIS AEROSPACE COMMAND TOWER
    //    (Every floor = 3.8 m -> the 17.81 m Atlas stands 5 STORIES TALL!)
    // -------------------------------------------------------------------------
    private static BuiltScene BuildAegisCommandTower(Func<string, string> tex)
    {
        var doc = new TdcadDocument { Unit = "meters" };
        AddMat(doc, "tw_stone",   new Color4(0.84f, 0.82f, 0.78f, 1f), 0.78f, 0.08f, 0f, tex("urban_sidewalk_concrete.png"));
        AddMat(doc, "tw_precast", new Color4(0.62f, 0.64f, 0.67f, 1f), 0.72f, 0.14f, 0f, tex("urban_building_concrete.png"));
        AddMat(doc, "tw_dark",    new Color4(0.22f, 0.24f, 0.28f, 1f), 0.44f, 0.65f);
        AddMat(doc, "tw_steel",   new Color4(0.46f, 0.50f, 0.56f, 1f), 0.30f, 0.82f);
        AddMat(doc, "tw_glass",   new Color4(0.16f, 0.27f, 0.38f, 1f), 0.12f, 0.78f);
        AddMat(doc, "tw_lit_warm",new Color4(1.00f, 0.84f, 0.54f, 1f), 0.18f, 0.10f, 1.35f);
        AddMat(doc, "tw_lit_cool",new Color4(0.62f, 0.88f, 1.00f, 1f), 0.15f, 0.10f, 1.45f);
        AddMat(doc, "tw_beacon",  new Color4(1.00f, 0.16f, 0.10f, 1f), 0.12f, 0.05f, 3.20f);

        void Add(GeometryElement el) => doc.Lines.Add(new DocumentLine { Element = el });

        // Tower footprint: X in [-38.0, -16.0] (22 m deep), Z in [-14.0, +46.0] (60 m wide!), Y = 0..45.6 m (12 stories!)
        const double xFront = -16.0;
        const double xCenter = -27.0;
        const double zCenter = 16.0;

        // Grand recessed granite entrance steps (3 crisp human-scale steps leading into lobby!)
        for (int s = 0; s < 3; s++)
        {
            Add(new BoxElement
            {
                Material = "tw_stone",
                Position = new Vec3(xFront + 1.35 - s * 0.42, 0.14 + s * 0.26, zCenter),
                Size = new Vec3(0.65, 0.26, 26.0)
            });
        }

        // 2-Story Grand Glass Entrance Lobby (Y = 0..7.6 m) with glowing warm interior + 8 monumental colonnade pillars!
        Add(new BoxElement { Material = "tw_precast",  Position = new Vec3(xCenter - 1.2, 3.8, zCenter), Size = new Vec3(19.6, 7.6, 58.0) });
        // Warm illuminated lobby curtain-glass facade recessed behind pillars
        Add(new BoxElement { Material = "tw_lit_warm", Position = new Vec3(xFront - 1.45, 3.8, zCenter), Size = new Vec3(0.25, 6.2, 46.0) });
        // Vertical dark aluminum mullions across the glass lobby so human doorway scale reads crisply!
        for (double mz = -5.5; mz <= 37.5; mz += 3.2)
            Add(new BoxElement { Material = "tw_dark", Position = new Vec3(xFront - 1.28, 3.8, mz), Size = new Vec3(0.22, 6.6, 0.22) });
        // Horizontal transom beam at doorway height (Y = 2.8 m — unmistakable human door height!)
        Add(new BoxElement { Material = "tw_dark", Position = new Vec3(xFront - 1.26, 2.85, zCenter), Size = new Vec3(0.26, 0.24, 46.4) });

        // 8 Fluted Concrete Colonnade Pillars along the front porch (X = -15.6)
        for (int p = 0; p < 8; p++)
        {
            double pz = -10.0 + p * 7.42;
            Add(new BoxElement { Material = "tw_stone", Position = new Vec3(xFront + 0.15, 3.8, pz), Size = new Vec3(1.15, 7.6, 1.15) });
            Add(new BoxElement { Material = "tw_dark",  Position = new Vec3(xFront + 0.15, 0.45, pz), Size = new Vec3(1.38, 0.90, 1.38) });
        }

        // Cantilevered Steel-and-Glass Entrance Marquee Canopy (Y = 7.7 m) with glowing cyan architectural trim
        Add(new BoxElement { Material = "tw_dark",     Position = new Vec3(xFront + 1.4, 7.75, zCenter), Size = new Vec3(4.6, 0.65, 30.0) });
        Add(new BoxElement { Material = "tw_lit_cool", Position = new Vec3(xFront + 3.72, 7.75, zCenter), Size = new Vec3(0.12, 0.24, 29.6) });

        // 10 Upper Stories (Floors 3..12, Y = 7.6..45.6 m, exact 3.8 m floor-to-floor!)
        // Main structural concrete core
        Add(new BoxElement { Material = "tw_precast", Position = new Vec3(xCenter, 26.6, zCenter), Size = new Vec3(21.4, 38.0, 56.0) });

        // Dramatic stepped twin end-wing buttress towers (front & rear bookends!)
        foreach (double wz in new[] { -11.5, 43.5 })
        {
            Add(new BoxElement { Material = "tw_stone", Position = new Vec3(xFront - 3.5, 25.0, wz), Size = new Vec3(8.4, 48.0, 7.6) });
            Add(new BoxElement { Material = "tw_dark",  Position = new Vec3(xFront + 0.72, 25.0, wz), Size = new Vec3(0.45, 46.5, 1.2) });
        }

        var rng = new Random(4049);
        // Individual recognizable floors with spandrel ledges, reflective glass bays & selective lit office rooms!
        for (int floor = 0; floor < 10; floor++)
        {
            double fy = 7.6 + floor * 3.8;
            // Concrete floor slab spandrel ledge projecting cleanly out to X = -15.3
            Add(new BoxElement { Material = "tw_stone", Position = new Vec3(xFront + 0.15, fy + 0.45, zCenter), Size = new Vec3(1.35, 0.92, 48.0) });
            // Continuous sky-reflective curtain-wall glass strip for this story
            Add(new BoxElement { Material = "tw_glass", Position = new Vec3(xFront - 0.15, fy + 2.35, zCenter), Size = new Vec3(0.35, 2.75, 46.8) });

            // Lit interior office window bays (gives immediate unmistakable skyscraper scale!)
            for (int bay = 0; bay < 11; bay++)
            {
                double bz = -4.0 + bay * 4.0;
                // Structural vertical concrete pier every 2 bays
                if (bay % 2 == 0)
                    Add(new BoxElement { Material = "tw_precast", Position = new Vec3(xFront + 0.12, fy + 2.35, bz - 2.0), Size = new Vec3(0.85, 2.95, 0.65) });
                else
                    Add(new BoxElement { Material = "tw_dark", Position = new Vec3(xFront + 0.04, fy + 2.35, bz - 2.0), Size = new Vec3(0.28, 2.85, 0.22) });

                double roll = rng.NextDouble();
                if (roll < 0.34)
                {
                    string mat = roll < 0.22 ? "tw_lit_warm" : "tw_lit_cool";
                    Add(new BoxElement { Material = mat, Position = new Vec3(xFront - 0.02, fy + 2.32, bz), Size = new Vec3(0.22, 2.15, 2.95) });
                }
            }
        }

        // Rooftop Crown Parapet, Mechanical Penthouse, Radar Dome & Aviation Warning Spires (Y = 45.6..62 m!)
        Add(new BoxElement { Material = "tw_stone", Position = new Vec3(xCenter, 46.4, zCenter), Size = new Vec3(22.6, 1.8, 57.6) });
        Add(new BoxElement { Material = "tw_dark",  Position = new Vec3(xCenter - 2.0, 49.5, zCenter), Size = new Vec3(13.0, 4.6, 26.0) });
        Add(new CylElement { Material = "tw_steel", Position = new Vec3(xCenter + 3.0, 52.8, zCenter + 6.0), Radius = 3.2, Length = 3.6, Segments = 20 });
        // Tall twin communications spires with glowing red aviation obstruction beacons
        foreach (double sz in new[] { zCenter - 9.0, zCenter + 14.0 })
        {
            Add(new CylElement { Material = "tw_steel",  Position = new Vec3(xCenter + 2.0, 55.5, sz), Radius = 0.32, Length = 14.0, Segments = 12 });
            Add(new CylElement { Material = "tw_beacon", Position = new Vec3(xCenter + 2.0, 62.6, sz), Radius = 0.45, Length = 0.75, Segments = 12 });
        }

        return SceneBuilder.Build(doc);
    }

    // -------------------------------------------------------------------------
    // 3. EAST AEROSPACE HANGAR WING + DISTANT CITY SKYLINE SILHOUETTES
    // -------------------------------------------------------------------------
    private static BuiltScene BuildHangarAndSkyline(Func<string, string> tex)
    {
        var doc = new TdcadDocument { Unit = "meters" };
        AddMat(doc, "hw_wall",  new Color4(0.72f, 0.73f, 0.75f, 1f), 0.74f, 0.22f, 0f, tex("urban_building_concrete.png"));
        AddMat(doc, "hw_steel", new Color4(0.36f, 0.40f, 0.45f, 1f), 0.42f, 0.76f);
        AddMat(doc, "hw_door",  new Color4(0.26f, 0.28f, 0.32f, 1f), 0.52f, 0.68f);
        AddMat(doc, "hw_amber", new Color4(0.95f, 0.68f, 0.16f, 1f), 0.38f, 0.20f);
        AddMat(doc, "hw_lit",   new Color4(0.98f, 0.86f, 0.60f, 1f), 0.18f, 0.10f, 1.25f);
        AddMat(doc, "hw_skyline", new Color4(0.34f, 0.37f, 0.42f, 1f), 0.84f, 0.12f);

        void Add(GeometryElement el) => doc.Lines.Add(new DocumentLine { Element = el });

        // East Heavy Mech / Armor Hangar Bay (X = +26..+54, Z = +12..+62, Height = 20 m — big, yet Atlas nearly matches its roofline!)
        Add(new BoxElement { Material = "hw_wall",  Position = new Vec3(40.0, 10.0, 37.0), Size = new Vec3(26.0, 20.0, 48.0) });
        Add(new BoxElement { Material = "hw_steel", Position = new Vec3(40.0, 20.4, 37.0), Size = new Vec3(27.2, 1.4, 49.2) });
        // Two massive corrugated hangar bay doors facing the boulevard (X = 26.9)
        foreach (double dz in new[] { 25.0, 48.0 })
        {
            Add(new BoxElement { Material = "hw_door",  Position = new Vec3(26.85, 6.2, dz), Size = new Vec3(0.55, 12.4, 14.0) });
            Add(new BoxElement { Material = "hw_amber", Position = new Vec3(26.75, 12.75, dz), Size = new Vec3(0.70, 0.65, 14.8) });
            // Horizontal blast-door ribs
            for (double ry = 2.0; ry <= 10.8; ry += 2.2)
                Add(new BoxElement { Material = "hw_steel", Position = new Vec3(26.55, ry, dz), Size = new Vec3(0.28, 0.24, 13.6) });
        }
        // Upper observation gallery windows on hangar wing
        Add(new BoxElement { Material = "hw_lit", Position = new Vec3(26.80, 16.5, 37.0), Size = new Vec3(0.30, 2.2, 36.0) });

        // Distant perimeter skyline towers (depths Z = -120..+240, X = +-95..+-165) giving rich city scale horizon!
        (double X, double Z, double W, double D, double H)[] towers =
        [
            (-98,  -30, 26, 28, 64),
            (-112,  55, 32, 30, 82),
            (-92,  140, 28, 26, 56),
            (-52,  185, 34, 24, 74),
            ( 68,  175, 30, 28, 68),
            (108,   92, 28, 32, 78),
            (102,  -15, 26, 26, 52),
            ( 15,  225, 42, 26, 88)
        ];
        foreach (var t in towers)
        {
            Add(new BoxElement { Material = "hw_skyline", Position = new Vec3(t.X, t.H * 0.5, t.Z), Size = new Vec3(t.W, t.H, t.D) });
            Add(new BoxElement { Material = "hw_steel",   Position = new Vec3(t.X, t.H + 1.2, t.Z), Size = new Vec3(t.W * 0.72, 2.4, t.D * 0.72) });
        }

        return SceneBuilder.Build(doc);
    }

    // -------------------------------------------------------------------------
    // 4. HUMAN-SCALE PLAZA PROPS: 6 m STREETLAMPS, CONTAINERS, BOLLARDS, BARRIERS
    // -------------------------------------------------------------------------
    private static BuiltScene BuildHumanScalePlazaProps(Func<string, string> tex, List<Vec3> lampPositions)
    {
        var doc = new TdcadDocument { Unit = "meters" };
        AddMat(doc, "pr_pole",   new Color4(0.24f, 0.26f, 0.30f, 1f), 0.36f, 0.82f);
        AddMat(doc, "pr_bulb",   new Color4(1.00f, 0.90f, 0.68f, 1f), 0.12f, 0.05f, 3.00f);
        AddMat(doc, "pr_yellow", new Color4(0.92f, 0.72f, 0.14f, 1f), 0.48f, 0.25f);
        AddMat(doc, "pr_conc",   new Color4(0.62f, 0.61f, 0.58f, 1f), 0.88f, 0.04f, 0f, tex("urban_sidewalk_concrete.png"));
        AddMat(doc, "pr_crate_b",new Color4(0.20f, 0.34f, 0.48f, 1f), 0.56f, 0.48f);
        AddMat(doc, "pr_crate_r",new Color4(0.56f, 0.22f, 0.18f, 1f), 0.56f, 0.48f);

        void Add(GeometryElement el) => doc.Lines.Add(new DocumentLine { Element = el });

        // 6.2 m Tall Boulevard Streetlamps along East curb (X = +18.2) & West Plaza edge (X = -3.2, north/south of vehicles!)
        foreach (double lz in new[] { -16.0, 2.0, 20.0, 38.0, 56.0, 74.0 })
        {
            // East side lamps
            Add(new CylElement { Material = "pr_pole", Position = new Vec3(18.4, 3.1, lz), Radius = 0.11, Length = 6.2, Segments = 10 });
            Add(new BoxElement { Material = "pr_pole", Position = new Vec3(17.5, 6.1, lz), Size = new Vec3(1.9, 0.16, 0.22) });
            Add(new BoxElement { Material = "pr_bulb", Position = new Vec3(16.7, 5.96, lz), Size = new Vec3(0.68, 0.12, 0.34) });
            lampPositions.Add(new Vec3(16.7, 5.8, lz));
        }
        foreach (double lz in new[] { -16.0, -3.5, 38.5, 56.0 })
        {
            Add(new CylElement { Material = "pr_pole", Position = new Vec3(-3.4, 3.1, lz), Radius = 0.11, Length = 6.2, Segments = 10 });
            Add(new BoxElement { Material = "pr_pole", Position = new Vec3(-2.5, 6.1, lz), Size = new Vec3(1.9, 0.16, 0.22) });
            Add(new BoxElement { Material = "pr_bulb", Position = new Vec3(-1.7, 5.96, lz), Size = new Vec3(0.68, 0.12, 0.34) });
            lampPositions.Add(new Vec3(-1.7, 5.8, lz));
        }

        // Human-scale 1.2 m yellow/black security bollards along Tower front plaza steps (X = -13.6)
        for (double bz = -6.0; bz <= 34.0; bz += 3.8)
        {
            Add(new CylElement { Material = "pr_yellow", Position = new Vec3(-13.6, 0.58, bz), Radius = 0.14, Length = 1.16, Segments = 10 });
            Add(new CylElement { Material = "pr_pole",   Position = new Vec3(-13.6, 0.14, bz), Radius = 0.16, Length = 0.28, Segments = 10 });
        }

        // Standard 20-ft Intermodal Shipping Containers (2.44 m wide x 2.59 m tall x 6.06 m long) stacked outside East Hangar!
        // Instant global standard size cue!
        Add(new BoxElement { Material = "pr_crate_b", Position = new Vec3(22.2, 1.30, 14.0), Size = new Vec3(2.44, 2.59, 6.06) });
        Add(new BoxElement { Material = "pr_crate_r", Position = new Vec3(22.2, 1.30, 21.0), Size = new Vec3(2.44, 2.59, 6.06) });
        Add(new BoxElement { Material = "pr_crate_r", Position = new Vec3(22.2, 3.89, 17.5), Size = new Vec3(2.44, 2.59, 6.06), RotationDeg = new Vec3(0, 4, 0) });

        // Concrete Jersey Barriers framing the firing-range north boundary (Z = +62 m)
        foreach (double bx in new[] { -10.0, -5.5, 19.0, 23.5 })
            Add(new BoxElement { Material = "pr_conc", Position = new Vec3(bx, 0.55, 62.0), Size = new Vec3(3.8, 1.1, 0.72) });

        return SceneBuilder.Build(doc);
    }

    // -------------------------------------------------------------------------
    // 5. DESTRUCTIBLE FORTIFIED RANGE BUNKER (18 RIGID CHUNKS FOR CLIP 3 ALPHA STRIKE!)
    // -------------------------------------------------------------------------
    private static List<BunkerChunkSpec> BuildDestructibleTargetBunker(
        FilmAssetLibrary library,
        Vec3 center,
        Func<string, string> tex)
    {
        var specs = new List<BunkerChunkSpec>(18);
        var rng = new Random(9182);

        // 3x2x3 reinforced armored bunker blocks (total 14 m wide x 10 m tall x 10 m deep)
        int idx = 0;
        for (int ix = -1; ix <= 1; ix++)
        {
            for (int iy = 0; iy < 2; iy++)
            {
                for (int iz = 0; iz < 3; iz++)
                {
                    string assetId = $"{BunkerChunkPrefix}{idx}";
                    double w = 4.6, h = 4.6, d = 3.3;
                    Vec3 localPos = new(ix * 4.7, 2.3 + iy * 4.7, (iz - 1) * 3.4);

                    var doc = new TdcadDocument { Unit = "meters" };
                    AddMat(doc, "bk_conc",  new Color4(0.58f, 0.57f, 0.54f, 1f), 0.88f, 0.08f, 0f, tex("urban_building_concrete.png"));
                    AddMat(doc, "bk_steel", new Color4(0.28f, 0.30f, 0.33f, 1f), 0.45f, 0.75f);
                    AddMat(doc, "bk_warn",  new Color4(0.92f, 0.34f, 0.14f, 1f), 0.55f, 0.12f);

                    doc.Lines.Add(new DocumentLine { Element = new BoxElement { Material = "bk_conc", Position = Vec3.Zero, Size = new Vec3(w, h, d) } });
                    doc.Lines.Add(new DocumentLine { Element = new BoxElement { Material = "bk_steel", Position = new Vec3(0, h * 0.42, -d * 0.48), Size = new Vec3(w * 0.92, 0.55, 0.32) } });
                    if (iy == 1 && iz == 0)
                        doc.Lines.Add(new DocumentLine { Element = new BoxElement { Material = "bk_warn", Position = new Vec3(0, 0, -d * 0.51), Size = new Vec3(w * 0.65, 0.75, 0.14) } });

                    library.Assets[assetId] = SceneBuilder.Build(doc);

                    Vec3 outward = (localPos - new Vec3(0, 1.2, -1.8)).Normalized();
                    Vec3 ejectVel = new(
                        outward.X * (16.0 + rng.NextDouble() * 14.0),
                        11.0 + iy * 8.0 + rng.NextDouble() * 12.0,
                        outward.Z * (14.0 + rng.NextDouble() * 14.0) + 6.0);
                    Vec3 angVel = new(
                        (rng.NextDouble() * 2 - 1) * 190.0,
                        (rng.NextDouble() * 2 - 1) * 190.0,
                        (rng.NextDouble() * 2 - 1) * 190.0);

                    specs.Add(new BunkerChunkSpec(assetId, localPos, ejectVel, angVel));
                    idx++;
                }
            }
        }
        return specs;
    }

    // -------------------------------------------------------------------------
    // 6. MICRO-ASSETS: HOSTILE INCOMING MISSILES, ATLAS SALVO ROCKETS & DEBRIS
    // -------------------------------------------------------------------------
    private static BuiltScene BuildMissileMicroAsset(bool isHostile)
    {
        var doc = new TdcadDocument { Unit = "meters" };
        AddMat(doc, "ms_body", new Color4(isHostile ? 0.28f : 0.74f, isHostile ? 0.30f : 0.72f, isHostile ? 0.34f : 0.66f, 1f), 0.36f, 0.72f);
        AddMat(doc, "ms_nose", new Color4(isHostile ? 0.95f : 0.85f, isHostile ? 0.22f : 0.55f, isHostile ? 0.14f : 0.14f, 1f), 0.32f, 0.35f);
        AddMat(doc, "ms_glow", new Color4(1.00f, 0.76f, 0.28f, 1f), 0.12f, 0.10f, 3.60f);

        double len = isHostile ? 2.40 : 1.65;
        double rad = isHostile ? 0.18 : 0.13;
        doc.Lines.Add(new DocumentLine { Element = new CylElement { Material = "ms_body", Position = Vec3.Zero, Radius = rad, Length = len, Segments = 10, RotationDeg = new Vec3(90, 0, 0) } });
        doc.Lines.Add(new DocumentLine { Element = new CylElement { Material = "ms_nose", Position = new Vec3(0, 0, len * 0.58), Radius = rad * 0.78, Length = len * 0.34, Segments = 10, RotationDeg = new Vec3(90, 0, 0) } });
        doc.Lines.Add(new DocumentLine { Element = new BoxElement { Material = "ms_body", Position = new Vec3(0, 0, -len * 0.36), Size = new Vec3(rad * 4.2, 0.04, len * 0.28) } });
        doc.Lines.Add(new DocumentLine { Element = new BoxElement { Material = "ms_body", Position = new Vec3(0, 0, -len * 0.36), Size = new Vec3(0.04, rad * 4.2, len * 0.28) } });
        doc.Lines.Add(new DocumentLine { Element = new CylElement { Material = "ms_glow", Position = new Vec3(0, 0, -len * 0.54), Radius = rad * 0.85, Length = 0.18, Segments = 10, RotationDeg = new Vec3(90, 0, 0) } });

        return SceneBuilder.Build(doc);
    }

    private static BuiltScene BuildDebrisMicroAsset()
    {
        var doc = new TdcadDocument { Unit = "meters" };
        AddMat(doc, "db_char", new Color4(0.24f, 0.22f, 0.20f, 1f), 0.85f, 0.35f);
        doc.Lines.Add(new DocumentLine { Element = new BoxElement { Material = "db_char", Position = Vec3.Zero, Size = new Vec3(0.55, 0.32, 0.72) } });
        return SceneBuilder.Build(doc);
    }

    private static void AddMat(TdcadDocument doc, string name, Color4 col, float rough, float metal, float emissive = 0f, string? tex = null)
    {
        var m = new MaterialDef { Name = name, Color = col, Roughness = rough, Metallic = metal, Emissive = emissive, TexturePath = tex };
        doc.Materials[name] = m;
        doc.Lines.Add(new DocumentLine { Element = m });
    }
}
