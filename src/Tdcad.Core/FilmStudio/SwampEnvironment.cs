using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Tdcad.Core.Document;
using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Math;
using Tdcad.Core.Scene;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Serializable Ground-Mode Foggy Swamp &amp; Long-Range Artillery Strike Environment configuration.
/// Supports low-light volumetric swamp mist, reflective muddy ground with standing puddles,
/// procedural articulated multi-segment grass/reeds, multi-branch bushes with independent leaf clusters,
/// cypress swamp snags, and a distant fortified enemy command building several miles downrange.
/// </summary>
public sealed class SwampEnvironmentConfig
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public string Name { get; set; } = "Blackwater Fen — Low-Light Foggy Swamp";

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public SkyAtmospherePreset SkyPreset { get; set; } = SkyAtmospherePreset.FoggySwampNight;

    public int Seed { get; set; } = 8421;
    public double WaterLevelY { get; set; } = 0.02;
    public float FogDensity { get; set; } = 0.0115f;

    // Distant fortified target compound (2.65 km downrange across the misty wetlands — simulating a several-mile artillery strike!)
    public double TargetBuildingX { get; set; } = 0.0;
    public double TargetBuildingZ { get; set; } = 2650.0;
    public double TargetPlateauY { get; set; } = 12.0;

    public static SwampEnvironmentConfig CreateBlackwaterSwamp(int seed = 8421) => new()
    {
        Seed = seed,
        SkyPreset = SkyAtmospherePreset.FoggySwampNight
    };

    public void SaveToFile(string jsonPath)
    {
        string? dir = Path.GetDirectoryName(Path.GetFullPath(jsonPath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(jsonPath, JsonSerializer.Serialize(this, JsonOpts) + Environment.NewLine);
    }

    public static SwampEnvironmentConfig LoadFromFile(string jsonPath) =>
        JsonSerializer.Deserialize<SwampEnvironmentConfig>(File.ReadAllText(jsonPath), JsonOpts)
        ?? CreateBlackwaterSwamp();

    /// <summary>
    /// Analytical muddy swamp terrain heightfield Y(x, z).
    /// Carves a realistic shallow muddy vehicle ford with standing bog puddles along the Arrow IV's
    /// traversal corridor (X in [-6..+6], Z in [-20..+45]), surrounded by mossy hummocks and rising
    /// gently into the distant fortified ridge at <see cref="TargetBuildingZ"/>.
    /// </summary>
    public double EvaluateTerrainHeight(double x, double z)
    {
        // 1. Base organic swamp hummocks & bog depressions
        double h1 = System.Math.Sin(x * 0.085 + Seed * 0.01) * System.Math.Cos(z * 0.072 - 0.5) * 0.42;
        double h2 = System.Math.Sin((x * 0.19 - z * 0.14) + 1.3) * 0.18;
        double h3 = System.Math.Cos(x * 0.025 + z * 0.018) * 0.55;
        double raw = 0.18 + h1 + h2 + h3;

        // 2. Sculpt the Arrow IV's muddy swamp trail (X around 0, Z in [-32..+56]):
        //    Dead-level mud track bed at Y ~ -0.02..+0.04 so shallow bog puddles glisten right under the tracks!
        if (z > -45.0 && z < 72.0)
        {
            double distTrailX = System.Math.Abs(x);
            double trailMaskX = 1.0 - SmoothStep(3.8, 10.5, distTrailX);
            double trailMaskZ = SmoothStep(-45.0, -24.0, z) * (1.0 - SmoothStep(44.0, 72.0, z));
            double trailMask = trailMaskX * trailMaskZ;

            // Gentle muddy puddle undulations along the trail (-0.07 m shallow water puddles to +0.05 m wet mud bars)
            double puddleDip = System.Math.Sin(z * 0.36 + 0.6) * 0.045 + System.Math.Cos(x * 0.9) * 0.015;
            double trailY = -0.015 + puddleDip;
            raw = raw * (1.0 - trailMask) + trailY * trailMask;

            // Raised mossy hummock banks flanking the muddy trail (X ~ ±6.5..16 m) for lush bushes & reeds!
            double bankBand = SmoothStep(4.5, 7.2, distTrailX) * (1.0 - SmoothStep(15.0, 26.0, distTrailX)) * trailMaskZ;
            raw += bankBand * (0.48 + 0.25 * System.Math.Sin(z * 0.22 + x * 0.35));
        }

        // 3. Rolling misty marsh hills in mid-distance (Z = 200..2300 m) to give real aerial parallax during missile flight!
        if (z > 120.0 && z < TargetBuildingZ - 180.0)
        {
            double midMask = SmoothStep(120.0, 320.0, z) * (1.0 - SmoothStep(TargetBuildingZ - 420.0, TargetBuildingZ - 180.0, z));
            double marshIslands = System.Math.Sin(x * 0.0085 + 0.7) * System.Math.Cos(z * 0.0065) * 9.5
                                + System.Math.Sin(x * 0.019 - z * 0.012) * 4.2;
            raw += midMask * System.Math.Max(-0.8, marshIslands + 1.6);
        }

        // 4. Elevated fortified plateau around the distant enemy command compound (Z = TargetBuildingZ)
        double dxT = x - TargetBuildingX;
        double dzT = z - TargetBuildingZ;
        double distTarget = System.Math.Sqrt(dxT * dxT + dzT * dzT);
        double ridgeRise = 1.0 - SmoothStep(46.0, 240.0, distTarget);
        double flatPad   = 1.0 - SmoothStep(28.0, 54.0, distTarget);
        double baseWithRidge = raw + ridgeRise * (TargetPlateauY - raw);
        return baseWithRidge * (1.0 - flatPad) + TargetPlateauY * flatPad;
    }

    public FilmAtmosphereState ToAtmosphereState(double timeSeconds, float fogDensityMultiplier = 1.0f)
    {
        var tmp = new LandscapeConfig
        {
            EnvironmentMode = FilmEnvironmentMode.AtmosphereGround,
            SkyPreset = SkyPreset,
            SunDirX = -0.46,
            SunDirY = 0.26,
            SunDirZ = 0.85,
            CloudCoverage = 0.88f,
            FogDensity = FogDensity * fogDensityMultiplier
        };
        return tmp.ToAtmosphereState(timeSeconds, spaceBlend01: 0f);
    }

    private static double SmoothStep(double e0, double e1, double x)
    {
        double t = System.Math.Clamp((x - e0) / System.Math.Max(1e-6, e1 - e0), 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }
}

/// <summary>
/// Builds static swamp terrain, reflective bog puddles, cypress trees, fortified target compound,
/// articulated procedural plant micro-assets (multi-segment grass blades &amp; multi-branch bushes with
/// independent leaf clusters), 3D mud clods, and pre-fractured destructible building chunks.
/// </summary>
public static class SwampEnvironmentBuilder
{
    public const string TerrainAssetId        = "swamp_terrain";
    public const string WaterAssetId          = "swamp_water";
    public const string TreesAssetId          = "swamp_trees";
    public const string TargetCompoundAssetId = "swamp_target_compound";

    // Procedural Articulated Plant Micro-Assets
    public const string GrassSegmentAssetId   = "swamp_grass_seg";
    public const string GrassTipAssetId       = "swamp_grass_tip";
    public const string BushTrunkAssetId      = "swamp_bush_trunk";
    public const string BushBranchAssetId     = "swamp_bush_branch";
    public const string LeafClusterAssetId    = "swamp_leaf_cluster";
    public const string MudClodAssetId        = "swamp_mud_clod";

    // Pre-Fractured Destructible Target Building Structural Chunks
    public const string TargetWallSlabAssetId     = "target_wall_slab";
    public const string TargetCornerPillarAssetId = "target_corner_pillar";
    public const string TargetRoofDeckAssetId     = "target_roof_deck";
    public const string TargetSteelGirderAssetId  = "target_steel_girder";
    public const string TargetRadarDishAssetId    = "target_radar_dish";

    public sealed record SwampSceneAnchors(
        string MudRutDecalTexturePath,
        Vec3 TargetBuildingCenter,
        IReadOnlyList<Vec3> CompoundFloodlightPositions);

    public static SwampSceneAnchors BuildIntoLibrary(FilmAssetLibrary library, SwampEnvironmentConfig cfg, string texturesDir)
    {
        IndustrialTextureGenerator.GenerateSwampEnvironmentTextures(texturesDir);
        string Tex(string file) => Path.GetFullPath(Path.Combine(texturesDir, file));

        library.Assets[TerrainAssetId]        = BuildMuddyTerrainScene(cfg, Tex);
        library.Assets[WaterAssetId]          = BuildSwampWaterScene(cfg, Tex);
        library.Assets[TreesAssetId]          = BuildCypressTreesScene(cfg, Tex);
        var floodlights = new List<Vec3>();
        library.Assets[TargetCompoundAssetId] = BuildTargetCompoundBaseScene(cfg, Tex, floodlights);

        // Articulated procedural foliage micro-assets
        library.Assets[GrassSegmentAssetId]   = BuildGrassSegmentAsset(Tex, isTip: false);
        library.Assets[GrassTipAssetId]       = BuildGrassSegmentAsset(Tex, isTip: true);
        library.Assets[BushTrunkAssetId]      = BuildBushTrunkAsset(Tex);
        library.Assets[BushBranchAssetId]     = BuildBushBranchAsset(Tex);
        library.Assets[LeafClusterAssetId]    = BuildLeafClusterAsset(Tex);
        library.Assets[MudClodAssetId]        = BuildMudClodAsset(Tex);

        // Destructible target building structural chunks
        library.Assets[TargetWallSlabAssetId]     = BuildTargetWallSlabAsset(Tex);
        library.Assets[TargetCornerPillarAssetId] = BuildTargetCornerPillarAsset(Tex);
        library.Assets[TargetRoofDeckAssetId]     = BuildTargetRoofDeckAsset(Tex);
        library.Assets[TargetSteelGirderAssetId]  = BuildTargetSteelGirderAsset();
        library.Assets[TargetRadarDishAssetId]    = BuildTargetRadarDishAsset();

        Vec3 targetCenter = new(cfg.TargetBuildingX, cfg.TargetPlateauY + 9.0, cfg.TargetBuildingZ);
        return new SwampSceneAnchors(Tex("swamp_mud_rut_decal.png"), targetCenter, floodlights);
    }

    // -------------------------------------------------------------------------
    // 1. MULTI-RESOLUTION MUDDY SWAMP TERRAIN (HIGH-RES TRAIL + LONG-RANGE MARSH)
    // -------------------------------------------------------------------------
    private static BuiltScene BuildMuddyTerrainScene(SwampEnvironmentConfig cfg, Func<string, string> tex)
    {
        var scene = new BuiltScene();
        scene.Materials["sw_mud"] = new MaterialDef
        {
            Name = "sw_mud",
            Color = new Color4(0.95f, 0.94f, 0.92f, 1f),
            Roughness = 0.56f, // Wet damp glistening swamp mud!
            Metallic = 0.08f,
            TexturePath = tex("swamp_mud_ground.png")
        };

        // Patch A: High-detail muddy swamp arena right around the Arrow IV traversal & launch clearing
        EmitTerrainPatch(scene, cfg, "sw_mud", -65, 65, -45, 95, nx: 52, nz: 56, uvScale: 1.0 / 9.0, yOffset: 0.0);
        // Patch B: Vast misty marshland corridor spanning miles downrange to the target compound!
        EmitTerrainPatch(scene, cfg, "sw_mud", -420, 420, 88, 2980, nx: 44, nz: 96, uvScale: 1.0 / 34.0, yOffset: -0.06);
        // Patch C: Surrounding left/right & aft wetland skirt so horizon never voids
        EmitTerrainPatch(scene, cfg, "sw_mud", -420, -60, -140, 100, nx: 14, nz: 14, uvScale: 1.0 / 34.0, yOffset: -0.08);
        EmitTerrainPatch(scene, cfg, "sw_mud",  60,  420, -140, 100, nx: 14, nz: 14, uvScale: 1.0 / 34.0, yOffset: -0.08);
        EmitTerrainPatch(scene, cfg, "sw_mud", -420, 420, -260, -40, nx: 22, nz: 12, uvScale: 1.0 / 34.0, yOffset: -0.08);

        return scene;
    }

    private static void EmitTerrainPatch(
        BuiltScene scene, SwampEnvironmentConfig cfg, string mat,
        double minX, double maxX, double minZ, double maxZ,
        int nx, int nz, double uvScale, double yOffset)
    {
        var pts = new Vec3[nx + 1, nz + 1];
        for (int ix = 0; ix <= nx; ix++)
        {
            double x = minX + (maxX - minX) * (ix / (double)nx);
            for (int iz = 0; iz <= nz; iz++)
            {
                double z = minZ + (maxZ - minZ) * (iz / (double)nz);
                pts[ix, iz] = new Vec3(x, cfg.EvaluateTerrainHeight(x, z) + yOffset, z);
            }
        }

        for (int ix = 0; ix < nx; ix++)
        {
            for (int iz = 0; iz < nz; iz++)
            {
                Vec3 p00 = pts[ix, iz];
                Vec3 p10 = pts[ix + 1, iz];
                Vec3 p11 = pts[ix + 1, iz + 1];
                Vec3 p01 = pts[ix, iz + 1];

                Vec2 uv00 = new(p00.X * uvScale, p00.Z * uvScale);
                Vec2 uv10 = new(p10.X * uvScale, p10.Z * uvScale);
                Vec2 uv11 = new(p11.X * uvScale, p11.Z * uvScale);
                Vec2 uv01 = new(p01.X * uvScale, p01.Z * uvScale);

                AddTri(scene, mat, p00, p01, p11, uv00, uv01, uv11);
                AddTri(scene, mat, p00, p11, p10, uv00, uv11, uv10);
            }
        }
    }

    // -------------------------------------------------------------------------
    // 2. REFLECTIVE STANDING SWAMP WATER & MUDDY PUDDLES
    // -------------------------------------------------------------------------
    private static BuiltScene BuildSwampWaterScene(SwampEnvironmentConfig cfg, Func<string, string> tex)
    {
        var scene = new BuiltScene();
        scene.Materials["sw_water"] = new MaterialDef
        {
            Name = "sw_water",
            Color = new Color4(0.76f, 0.86f, 0.82f, 0.82f),
            Roughness = 0.11f, // Wet mirror sheen catching headlights, taillights & rocket flames!
            Metallic = 0.44f,
            TexturePath = tex("swamp_water_murk.png")
        };

        double wy = cfg.WaterLevelY;
        const double uvScale = 1.0 / 12.0;
        // Continuous murky water table covering the swamp basin and distant wetlands (stops before target hill)
        int nx = 20, nz = 32;
        double minX = -380, maxX = 380, minZ = -120, maxZ = 2420;
        for (int ix = 0; ix < nx; ix++)
        {
            double x0 = minX + (maxX - minX) * (ix / (double)nx);
            double x1 = minX + (maxX - minX) * ((ix + 1) / (double)nx);
            for (int iz = 0; iz < nz; iz++)
            {
                double z0 = minZ + (maxZ - minZ) * (iz / (double)nz);
                double z1 = minZ + (maxZ - minZ) * ((iz + 1) / (double)nz);
                Vec3 p00 = new(x0, wy, z0);
                Vec3 p10 = new(x1, wy, z0);
                Vec3 p11 = new(x1, wy, z1);
                Vec3 p01 = new(x0, wy, z1);
                AddTri(scene, "sw_water", p00, p01, p11,
                    new(x0 * uvScale, z0 * uvScale), new(x0 * uvScale, z1 * uvScale), new(x1 * uvScale, z1 * uvScale), 0.82f);
                AddTri(scene, "sw_water", p00, p11, p10,
                    new(x0 * uvScale, z0 * uvScale), new(x1 * uvScale, z1 * uvScale), new(x1 * uvScale, z0 * uvScale), 0.82f);
            }
        }
        return scene;
    }

    // -------------------------------------------------------------------------
    // 3. GNARLED CYPRESS SWAMP TREES & DEADWOOD SNAGS
    // -------------------------------------------------------------------------
    private static BuiltScene BuildCypressTreesScene(SwampEnvironmentConfig cfg, Func<string, string> tex)
    {
        // 3. Organic gnarled cypress & deadwood swamp trees with spreading boughs and layered foliage crowns!
        var doc = new TdcadDocument { Unit = "meters" };
        AddMat(doc, "sw_bark",   new Color4(0.76f, 0.72f, 0.66f, 1f), 0.90f, 0.04f, 0f, tex("swamp_bark_moss.png"));
        AddMat(doc, "sw_canopy", new Color4(0.58f, 0.68f, 0.54f, 1f), 0.82f, 0.02f, 0f, tex("swamp_leaf_cluster.png"));
        AddMat(doc, "sw_moss",   new Color4(0.48f, 0.58f, 0.44f, 1f), 0.88f, 0.02f, 0f, tex("swamp_leaf_cluster.png"));
        void Add(GeometryElement el) => doc.Lines.Add(new DocumentLine { Element = el });

        var rng = new Random(cfg.Seed ^ 0x31A7);

        // Hero silhouette cypress trees flanking the foggy swamp clearing (kept safely outside vehicle & camera corridors!)
        (double X, double Z, double H, double R)[] heroTrees =
        [
            (-13.5, -6.0, 14.5, 0.62), ( 16.5, -4.5, 13.5, 0.58),
            (-14.2,  8.5, 16.0, 0.70), ( 17.8, 12.0, 15.2, 0.66),
            (-12.5, 22.0, 14.2, 0.60), ( 18.2, 24.5, 16.2, 0.72),
            (-16.5, 36.0, 15.5, 0.68), ( 14.5, 39.0, 14.5, 0.62),
            (-22.0, 16.0, 17.5, 0.76), ( 24.5, 18.0, 17.0, 0.74),
            (-24.0, 48.0, 16.0, 0.70), ( 21.0, 52.0, 15.8, 0.68),
            (-10.5, 58.0, 14.8, 0.64), ( 12.5, 62.0, 15.0, 0.66),
            (-28.0,  2.0, 16.5, 0.72), ( 28.0,  6.0, 16.0, 0.70)
        ];

        foreach (var t in heroTrees)
        {
            double gy = cfg.EvaluateTerrainHeight(t.X, t.Z) - 0.35;
            double leanX = (rng.NextDouble() - 0.5) * 7.0;
            double leanZ = (rng.NextDouble() - 0.5) * 7.0;

            // Flared swamp cypress buttress knees & tapered 2-stage gnarled trunk
            for (int r = 0; r < 4; r++)
            {
                double ra = r * 90.0 * System.Math.PI / 180.0;
                Add(new BoxElement
                {
                    Material = "sw_bark",
                    Position = new Vec3(t.X + System.Math.Cos(ra) * t.R * 0.85, gy + 1.1, t.Z + System.Math.Sin(ra) * t.R * 0.85),
                    Size = new Vec3(t.R * 0.9, 2.5, t.R * 0.45),
                    RotationDeg = new Vec3(0, -ra * 180.0 / System.Math.PI, 24)
                });
            }
            Add(new CylElement { Material = "sw_bark", Position = new Vec3(t.X, gy + t.H * 0.28, t.Z), Radius = t.R * 0.86, Length = t.H * 0.58, Segments = 8, RotationDeg = new Vec3(leanX, 0, leanZ) });
            Add(new CylElement { Material = "sw_bark", Position = new Vec3(t.X + leanZ * -0.06, gy + t.H * 0.74, t.Z + leanX * 0.06), Radius = t.R * 0.54, Length = t.H * 0.50, Segments = 7, RotationDeg = new Vec3(leanX * 1.2, 0, leanZ * 1.2) });

            // 6 organic crooked overhanging swamp limbs + drooping Spanish-moss drapes & multi-leaf bough sprays!
            for (int b = 0; b < 6; b++)
            {
                double ang = (b * 60.0 + rng.NextDouble() * 34.0) * System.Math.PI / 180.0;
                double bh = gy + t.H * (0.48 + b * 0.085);
                double blen = 3.2 + rng.NextDouble() * 2.8;
                double bx = t.X + System.Math.Cos(ang) * blen * 0.45;
                double bz = t.Z + System.Math.Sin(ang) * blen * 0.45;
                Add(new CylElement
                {
                    Material = "sw_bark",
                    Position = new Vec3(bx, bh, bz),
                    Radius = 0.13,
                    Length = blen,
                    Segments = 6,
                    RotationDeg = new Vec3(0, -ang * 180.0 / System.Math.PI, 72 + rng.NextDouble() * 14)
                });
                // Sculpted organic multi-leaf bough rosette at each cypress limb tip (no blocky rectangles!)
                double cx = t.X + System.Math.Cos(ang) * blen * 0.84;
                double cz = t.Z + System.Math.Sin(ang) * blen * 0.84;
                for (int fr = 0; fr < 5; fr++)
                {
                    double fa = ang + (fr - 2) * 0.62;
                    double fLen = 1.65 + (fr % 2) * 0.55;
                    Vec3 p0 = new(cx, bh + 0.35, cz);
                    Vec3 pL = new(cx + System.Math.Cos(fa - 0.32) * (fLen * 0.55), bh + 0.55, cz + System.Math.Sin(fa - 0.32) * (fLen * 0.55));
                    Vec3 pR = new(cx + System.Math.Cos(fa + 0.32) * (fLen * 0.55), bh + 0.55, cz + System.Math.Sin(fa + 0.32) * (fLen * 0.55));
                    Vec3 pT = new(cx + System.Math.Cos(fa) * fLen, bh + 0.15, cz + System.Math.Sin(fa) * fLen);
                    Add(new TriElement { Material = "sw_canopy", P1 = p0, P2 = pL, P3 = pT, HasExplicitUv = true, Uv1 = new(0.5, 0), Uv2 = new(0, 0.5), Uv3 = new(0.5, 1) });
                    Add(new TriElement { Material = "sw_canopy", P1 = p0, P2 = pT, P3 = pR, HasExplicitUv = true, Uv1 = new(0.5, 0), Uv2 = new(0.5, 1), Uv3 = new(1, 0.5) });
                }
                // Tapered hanging Spanish moss tendril beneath limb!
                Vec3 mTop = new(cx, bh - 0.05, cz);
                Vec3 mL   = new(cx + 0.18, bh - 0.95, cz + 0.12);
                Vec3 mR   = new(cx - 0.18, bh - 0.95, cz - 0.12);
                Vec3 mBot = new(cx, bh - 2.15, cz);
                Add(new TriElement { Material = "sw_moss", P1 = mTop, P2 = mL, P3 = mBot, HasExplicitUv = true, Uv1 = new(0.5, 0), Uv2 = new(0, 0.5), Uv3 = new(0.5, 1) });
                Add(new TriElement { Material = "sw_moss", P1 = mTop, P2 = mBot, P3 = mR, HasExplicitUv = true, Uv1 = new(0.5, 0), Uv2 = new(0.5, 1), Uv3 = new(1, 0.5) });
            }
            // Organic radial fanned bald-cypress crown canopy
            for (int cr = 0; cr < 7; cr++)
            {
                double ca = cr * (2.0 * System.Math.PI / 7.0) + rng.NextDouble() * 0.3;
                double cLen = 2.8 + (cr % 2) * 0.8;
                Vec3 c0 = new(t.X, gy + t.H + 0.45, t.Z);
                Vec3 cL = new(t.X + System.Math.Cos(ca - 0.35) * (cLen * 0.55), gy + t.H + 0.72, t.Z + System.Math.Sin(ca - 0.35) * (cLen * 0.55));
                Vec3 cR = new(t.X + System.Math.Cos(ca + 0.35) * (cLen * 0.55), gy + t.H + 0.72, t.Z + System.Math.Sin(ca + 0.35) * (cLen * 0.55));
                Vec3 cT = new(t.X + System.Math.Cos(ca) * cLen, gy + t.H + 0.10, t.Z + System.Math.Sin(ca) * cLen);
                Add(new TriElement { Material = "sw_canopy", P1 = c0, P2 = cL, P3 = cT, HasExplicitUv = true, Uv1 = new(0.5, 0), Uv2 = new(0, 0.5), Uv3 = new(0.5, 1) });
                Add(new TriElement { Material = "sw_canopy", P1 = c0, P2 = cT, P3 = cR, HasExplicitUv = true, Uv1 = new(0.5, 0), Uv2 = new(0.5, 1), Uv3 = new(1, 0.5) });
            }
        }

        return SceneBuilder.Build(doc);
    }

    // -------------------------------------------------------------------------
    // 4. DISTANT FORTIFIED TARGET COMPOUND BASE (Z = 2650 m, SEVERAL MILES AWAY!)
    // -------------------------------------------------------------------------
    private static BuiltScene BuildTargetCompoundBaseScene(SwampEnvironmentConfig cfg, Func<string, string> tex, List<Vec3> floodlights)
    {
        var doc = new TdcadDocument { Unit = "meters" };
        AddMat(doc, "tc_concrete", new Color4(0.86f, 0.88f, 0.85f, 1f), 0.86f, 0.08f, 0f, tex("swamp_target_bunker.png"));
        AddMat(doc, "tc_pad",      new Color4(0.28f, 0.30f, 0.31f, 1f), 0.88f, 0.08f);
        AddMat(doc, "tc_steel",    new Color4(0.32f, 0.35f, 0.38f, 1f), 0.44f, 0.78f);
        AddMat(doc, "tc_lamp",     new Color4(1.00f, 0.82f, 0.46f, 1f), 0.12f, 0.10f, 4.2f);
        AddMat(doc, "tc_beacon",   new Color4(1.00f, 0.22f, 0.16f, 1f), 0.12f, 0.10f, 4.5f);
        void Add(GeometryElement el) => doc.Lines.Add(new DocumentLine { Element = el });

        double tx = cfg.TargetBuildingX;
        double ty = cfg.TargetPlateauY;
        double tz = cfg.TargetBuildingZ;

        // Concrete military compound apron slab (76 m x 76 m)
        Add(new BoxElement { Material = "tc_pad", Position = new Vec3(tx, ty + 0.18, tz), Size = new Vec3(76.0, 0.36, 76.0) });

        // Perimeter reinforced blast walls (leaving front driveway gate open on -Z side!)
        Add(new BoxElement { Material = "tc_concrete", Position = new Vec3(tx, ty + 2.2, tz + 36.0), Size = new Vec3(74.0, 4.4, 1.4) });
        Add(new BoxElement { Material = "tc_concrete", Position = new Vec3(tx - 36.0, ty + 2.2, tz), Size = new Vec3(1.4, 4.4, 74.0) });
        Add(new BoxElement { Material = "tc_concrete", Position = new Vec3(tx + 36.0, ty + 2.2, tz), Size = new Vec3(1.4, 4.4, 74.0) });
        Add(new BoxElement { Material = "tc_concrete", Position = new Vec3(tx - 22.0, ty + 2.2, tz - 36.0), Size = new Vec3(28.0, 4.4, 1.4) });
        Add(new BoxElement { Material = "tc_concrete", Position = new Vec3(tx + 22.0, ty + 2.2, tz - 36.0), Size = new Vec3(28.0, 4.4, 1.4) });

        // 4 Corner Perimeter Watchtower Floodlight Masts illuminating the Enemy HQ at night!
        foreach (var (ox, oz) in new[] { (-32.0, -32.0), (32.0, -32.0), (-32.0, 32.0), (32.0, 32.0) })
        {
            Add(new CylElement { Material = "tc_steel", Position = new Vec3(tx + ox, ty + 6.5, tz + oz), Radius = 0.28, Length = 13.0, Segments = 10 });
            Add(new BoxElement { Material = "tc_lamp",  Position = new Vec3(tx + ox, ty + 13.0, tz + oz), Size = new Vec3(1.6, 0.9, 1.6) });
            Add(new BoxElement { Material = "tc_beacon", Position = new Vec3(tx + ox, ty + 14.0, tz + oz), Size = new Vec3(0.65, 0.65, 0.65) });
            floodlights.Add(new Vec3(tx + ox, ty + 13.2, tz + oz));
        }

        // Scorched concrete basement foundation ring directly under the destructible HQ building
        Add(new BoxElement { Material = "tc_concrete", Position = new Vec3(tx, ty + 0.65, tz), Size = new Vec3(28.5, 1.3, 24.5) });

        return SceneBuilder.Build(doc);
    }

    // -------------------------------------------------------------------------
    // 5. PROCEDURAL ARTICULATED PLANT MICRO-ASSETS
    //    (Multi-Segment Grass Blades + Multi-Branch Bushes & Independent Leaf Clusters!)
    // -------------------------------------------------------------------------

    /// <summary>
    /// Sculpted V-creased 3D grass / swamp reed segment extending along +Y from 0.0 to 1.0.
    /// Chained 5 segments deep per blade so grass curves naturally in breeze and bends flat under the tank!
    /// </summary>
    private static BuiltScene BuildGrassSegmentAsset(Func<string, string> tex, bool isTip)
    {
        var scene = new BuiltScene();
        scene.Materials["pl_grass"] = new MaterialDef
        {
            Name = "pl_grass",
            Color = isTip ? new Color4(0.98f, 1.00f, 0.86f, 1f) : new Color4(0.86f, 0.94f, 0.78f, 1f),
            Roughness = 0.52f, // Slightly wet dew sheen catching tank headlights!
            Metallic = 0.04f,
            TexturePath = tex("swamp_leaf_cluster.png")
        };

        double w0 = isTip ? 0.048 : 0.072;
        double w1 = isTip ? 0.005 : 0.052;
        double zCrease0 = isTip ? 0.015 : 0.024;
        double zCrease1 = isTip ? 0.003 : 0.016;

        // V-creased 3D blade (two angled halves meeting along a crisp central spine) so light hits from every angle!
        Vec3 bL = new(-w0, 0.0, 0.0);
        Vec3 bC = new(0.0, 0.0, zCrease0);
        Vec3 bR = new( w0, 0.0, 0.0);

        Vec3 tL = new(-w1, 1.0, 0.0);
        Vec3 tC = new(0.0, 1.0, zCrease1);
        Vec3 tR = new( w1, 1.0, 0.0);

        // Left vane
        AddTri(scene, "pl_grass", bL, bC, tC, new(0.0, 0.0), new(0.5, 0.0), new(0.5, 1.0));
        AddTri(scene, "pl_grass", bL, tC, tL, new(0.0, 0.0), new(0.5, 1.0), new(0.0, 1.0));
        // Right vane
        AddTri(scene, "pl_grass", bC, bR, tR, new(0.5, 0.0), new(1.0, 0.0), new(1.0, 1.0));
        AddTri(scene, "pl_grass", bC, tR, tC, new(0.5, 0.0), new(1.0, 1.0), new(0.5, 1.0));

        return scene;
    }

    private static BuiltScene BuildBushTrunkAsset(Func<string, string> tex)
    {
        var doc = new TdcadDocument { Unit = "meters" };
        AddMat(doc, "pl_bark", new Color4(0.92f, 0.90f, 0.86f, 1f), 0.86f, 0.04f, 0f, tex("swamp_bark_moss.png"));
        doc.Lines.Add(new DocumentLine { Element = new CylElement { Material = "pl_bark", Position = new Vec3(0, 0.22, 0), Radius = 0.14, Length = 0.48, Segments = 7 } });
        doc.Lines.Add(new DocumentLine { Element = new CylElement { Material = "pl_bark", Position = new Vec3(0.06, 0.10, 0.04), Radius = 0.18, Length = 0.24, Segments = 7 } });
        return SceneBuilder.Build(doc);
    }

    /// <summary>
    /// Articulated woody bush branch pivoting at (0,0,0) and extending along +Y (length 1.0, scaled per branch)
    /// with a realistic angled sub-twig fork!
    /// </summary>
    private static BuiltScene BuildBushBranchAsset(Func<string, string> tex)
    {
        var doc = new TdcadDocument { Unit = "meters" };
        AddMat(doc, "pl_bark", new Color4(0.92f, 0.90f, 0.86f, 1f), 0.84f, 0.04f, 0f, tex("swamp_bark_moss.png"));
        // Lower main woody stem (Y = 0..0.55)
        doc.Lines.Add(new DocumentLine { Element = new CylElement { Material = "pl_bark", Position = new Vec3(0, 0.28, 0), Radius = 0.048, Length = 0.58, Segments = 6 } });
        // Upper tapered limb (Y = 0.52..1.00)
        doc.Lines.Add(new DocumentLine { Element = new CylElement { Material = "pl_bark", Position = new Vec3(0.04, 0.76, 0.02), Radius = 0.030, Length = 0.50, Segments = 6, RotationDeg = new Vec3(4, 0, -9) } });
        // Lateral sub-twig fork
        doc.Lines.Add(new DocumentLine { Element = new CylElement { Material = "pl_bark", Position = new Vec3(-0.14, 0.62, 0.05), Radius = 0.024, Length = 0.36, Segments = 5, RotationDeg = new Vec3(10, 0, 38) } });
        return SceneBuilder.Build(doc);
    }

    /// <summary>
    /// Sculpted 3D cluster of 7 overlapping organic diamond swamp leaves radiating around (0,0,0),
    /// designed to mount at multiple nodes along each bush branch and flutter/deflect independently!
    /// </summary>
    private static BuiltScene BuildLeafClusterAsset(Func<string, string> tex)
    {
        var scene = new BuiltScene();
        scene.Materials["pl_leaf"] = new MaterialDef
        {
            Name = "pl_leaf",
            Color = new Color4(0.95f, 0.98f, 0.90f, 1f),
            Roughness = 0.54f,
            Metallic = 0.03f,
            TexturePath = tex("swamp_leaf_cluster.png")
        };

        // 7 overlapping sculpted 3D leaves arranged in a natural rosette + crown tuft
        (double AzDeg, double PitchDeg, double Len, double Wid, double LiftY)[] leaves =
        [
            (  0, 24, 0.54, 0.24, 0.04),
            ( 62, 28, 0.50, 0.23, 0.02),
            (124, 22, 0.52, 0.24, 0.05),
            (186, 26, 0.48, 0.22, 0.01),
            (248, 20, 0.53, 0.24, 0.04),
            (308, 30, 0.49, 0.22, 0.03),
            ( 32, 62, 0.44, 0.21, 0.08) // Central crown leaf
        ];

        foreach (var lf in leaves)
        {
            Mat4 m = Mat4.Translation(new Vec3(0, lf.LiftY, 0))
                   * Mat4.RotationY(lf.AzDeg)
                   * Mat4.RotationX(-lf.PitchDeg);

            Vec3 pBase = m.TransformPoint(new Vec3(0, 0, 0));
            Vec3 pLeft = m.TransformPoint(new Vec3(-lf.Wid * 0.5, 0.05, lf.Len * 0.46));
            Vec3 pMid  = m.TransformPoint(new Vec3(0, 0.09, lf.Len * 0.48));
            Vec3 pRight= m.TransformPoint(new Vec3( lf.Wid * 0.5, 0.05, lf.Len * 0.46));
            Vec3 pTip  = m.TransformPoint(new Vec3(0, -0.02, lf.Len));

            // Creased 4-triangle organic leaf blade
            AddTri(scene, "pl_leaf", pBase, pLeft,  pMid, new(0.5, 0.0), new(0.0, 0.5), new(0.5, 0.5));
            AddTri(scene, "pl_leaf", pBase, pMid, pRight, new(0.5, 0.0), new(0.5, 0.5), new(1.0, 0.5));
            AddTri(scene, "pl_leaf", pMid,  pLeft,  pTip, new(0.5, 0.5), new(0.0, 0.5), new(0.5, 1.0));
            AddTri(scene, "pl_leaf", pMid,  pTip, pRight, new(0.5, 0.5), new(0.5, 1.0), new(1.0, 0.5));
        }

        return scene;
    }

    private static BuiltScene BuildMudClodAsset(Func<string, string> tex)
    {
        var doc = new TdcadDocument { Unit = "meters" };
        AddMat(doc, "sw_mud_clod", new Color4(0.75f, 0.70f, 0.65f, 1f), 0.45f, 0.06f, 0f, tex("swamp_mud_ground.png"));
        doc.Lines.Add(new DocumentLine { Element = new BoxElement { Material = "sw_mud_clod", Position = Vec3.Zero, Size = new Vec3(0.22, 0.16, 0.25), RotationDeg = new Vec3(22, 35, 14) } });
        return SceneBuilder.Build(doc);
    }

    // -------------------------------------------------------------------------
    // 6. PRE-FRACTURED DESTRUCTIBLE TARGET BUILDING CHUNK ASSETS
    // -------------------------------------------------------------------------
    private static BuiltScene BuildTargetWallSlabAsset(Func<string, string> tex)
    {
        var doc = new TdcadDocument { Unit = "meters" };
        AddMat(doc, "tb_wall", new Color4(0.92f, 0.94f, 0.92f, 1f), 0.78f, 0.14f, 0.0f, tex("swamp_target_bunker.png"));
        AddMat(doc, "tb_win",  new Color4(1.00f, 0.76f, 0.32f, 1f), 0.12f, 0.10f, 2.2f);
        doc.Lines.Add(new DocumentLine { Element = new BoxElement { Material = "tb_wall", Position = Vec3.Zero, Size = new Vec3(6.2, 5.4, 1.2) } });
        // Recessed illuminated command window band on both faces so the building glows warmly in low light!
        doc.Lines.Add(new DocumentLine { Element = new BoxElement { Material = "tb_win",  Position = new Vec3(0, 0.55, 0.62),  Size = new Vec3(3.8, 1.35, 0.06) } });
        doc.Lines.Add(new DocumentLine { Element = new BoxElement { Material = "tb_win",  Position = new Vec3(0, 0.55, -0.62), Size = new Vec3(3.8, 1.35, 0.06) } });
        return SceneBuilder.Build(doc);
    }

    private static BuiltScene BuildTargetCornerPillarAsset(Func<string, string> tex)
    {
        var doc = new TdcadDocument { Unit = "meters" };
        AddMat(doc, "tb_pillar", new Color4(0.84f, 0.86f, 0.84f, 1f), 0.82f, 0.14f, 0f, tex("swamp_target_bunker.png"));
        AddMat(doc, "tb_rebar",  new Color4(0.32f, 0.26f, 0.22f, 1f), 0.56f, 0.74f);
        doc.Lines.Add(new DocumentLine { Element = new BoxElement { Material = "tb_pillar", Position = Vec3.Zero, Size = new Vec3(2.4, 6.0, 2.4) } });
        doc.Lines.Add(new DocumentLine { Element = new BoxElement { Material = "tb_rebar",  Position = new Vec3(0.6, 3.2, 0.4), Size = new Vec3(0.14, 1.4, 0.14), RotationDeg = new Vec3(14, 0, 18) } });
        doc.Lines.Add(new DocumentLine { Element = new BoxElement { Material = "tb_rebar",  Position = new Vec3(-0.5, 3.1, -0.5), Size = new Vec3(0.14, 1.2, 0.14), RotationDeg = new Vec3(-12, 0, -16) } });
        return SceneBuilder.Build(doc);
    }

    private static BuiltScene BuildTargetRoofDeckAsset(Func<string, string> tex)
    {
        var doc = new TdcadDocument { Unit = "meters" };
        AddMat(doc, "tb_roof", new Color4(0.76f, 0.78f, 0.76f, 1f), 0.84f, 0.16f, 0f, tex("swamp_target_bunker.png"));
        AddMat(doc, "tb_trim", new Color4(0.28f, 0.30f, 0.32f, 1f), 0.52f, 0.72f);
        doc.Lines.Add(new DocumentLine { Element = new BoxElement { Material = "tb_roof", Position = Vec3.Zero, Size = new Vec3(8.4, 1.35, 7.6) } });
        doc.Lines.Add(new DocumentLine { Element = new BoxElement { Material = "tb_trim", Position = new Vec3(0, 0.78, 0), Size = new Vec3(7.4, 0.32, 6.6) } });
        return SceneBuilder.Build(doc);
    }

    private static BuiltScene BuildTargetSteelGirderAsset()
    {
        var doc = new TdcadDocument { Unit = "meters" };
        AddMat(doc, "tb_girder", new Color4(0.28f, 0.30f, 0.33f, 1f), 0.42f, 0.84f);
        doc.Lines.Add(new DocumentLine { Element = new BoxElement { Material = "tb_girder", Position = Vec3.Zero, Size = new Vec3(6.8, 0.58, 0.48) } });
        return SceneBuilder.Build(doc);
    }

    private static BuiltScene BuildTargetRadarDishAsset()
    {
        var doc = new TdcadDocument { Unit = "meters" };
        AddMat(doc, "tb_radar_steel", new Color4(0.58f, 0.62f, 0.66f, 1f), 0.36f, 0.84f);
        AddMat(doc, "tb_radar_glow",  new Color4(1.00f, 0.24f, 0.16f, 1f), 0.12f, 0.10f, 4.2f);
        doc.Lines.Add(new DocumentLine { Element = new CylElement { Material = "tb_radar_steel", Position = new Vec3(0, 1.6, 0), Radius = 0.85, Length = 3.2, Segments = 12 } });
        doc.Lines.Add(new DocumentLine { Element = new BoxElement { Material = "tb_radar_steel", Position = new Vec3(0, 4.2, 0), Size = new Vec3(7.8, 3.6, 0.42), RotationDeg = new Vec3(-18, 0, 0) } });
        doc.Lines.Add(new DocumentLine { Element = new CylElement { Material = "tb_radar_glow", Position = new Vec3(0, 6.3, 0), Radius = 0.45, Length = 0.85, Segments = 10 } });
        return SceneBuilder.Build(doc);
    }

    private static void AddMat(TdcadDocument doc, string name, Color4 col, float rough, float metal, float emissive = 0f, string? tex = null)
    {
        var m = new MaterialDef { Name = name, Color = col, Roughness = rough, Metallic = metal, Emissive = emissive, TexturePath = tex };
        doc.Materials[name] = m;
        doc.Lines.Add(new DocumentLine { Element = m });
    }

    private static void AddTri(BuiltScene scene, string mat, Vec3 a, Vec3 b, Vec3 c, Vec2 uva, Vec2 uvb, Vec2 uvc, float alpha = 1f)
    {
        Vec3 n = Vec3.Cross(b - a, c - a);
        double len = n.Length;
        n = len > 1e-9 ? n / len : Vec3.UnitY;
        scene.Triangles.Add(new RenderTriangle(a, b, c, n, uva, uvb, uvc, mat, "environment", 0, alpha, false));
        scene.TotalBounds.Expand(a);
        scene.TotalBounds.Expand(b);
        scene.TotalBounds.Expand(c);
    }
}

// =============================================================================
// REAL-TIME DYNAMIC SWAMP SIMULATION:
//   - Multi-Segment Bending Grass / Swamp Reeds (5 articulated segments/blade!)
//   - Multi-Branch Bushes with Independently Moving Branches & Leaf Clusters!
//   - Physical Fluid-Displaced Volumetric Ground Fog (parts & swirls around tank!)
//   - Pre-Fractured 36-Chunk Destructible Fortified Target Building!
// =============================================================================

public sealed class SwampGrassBlade
{
    public Vec3 RootPosition { get; init; }
    public double YawDeg { get; init; }
    public double TotalHeight { get; init; }
    public double WidthScale { get; init; }
    public double WindPhase { get; init; }
    public int SegmentCount { get; init; } = 5;

    // Dynamic 2D tip bend deflection (radians) & velocity for smooth vehicle push-down + spring rebound!
    public double DeflectX { get; set; }
    public double DeflectZ { get; set; }
    public double VelX { get; set; }
    public double VelZ { get; set; }
}

public sealed class SwampLeafClusterNode
{
    public double BranchT { get; init; }        // Mount point along parent branch [0.45..1.0]
    public double LocalAzDeg { get; init; }
    public double Scale { get; init; }
    public double FlutterPhase { get; init; }
    public double FlutterSpeed { get; init; }

    // Independent local leaf-cluster angular flutter + rustle recoil!
    public double RecoilPitchDeg { get; set; }
    public double RecoilRollDeg { get; set; }
    public double VelPitch { get; set; }
    public double VelRoll { get; set; }
}

public sealed class SwampBushBranch
{
    public double AzimuthDeg { get; init; }
    public double BaseTiltDeg { get; init; }     // Outward lean from trunk vertical (22..56 deg)
    public double Length { get; init; }
    public double ThicknessScale { get; init; }
    public double SwayPhase { get; init; }
    public double SwayFreq { get; init; }
    public double Stiffness { get; init; }
    public List<SwampLeafClusterNode> LeafClusters { get; } = [];

    // Independent 2-axis branch angular deflection (degrees) & spring velocity!
    public double DeflectXDeg { get; set; }
    public double DeflectZDeg { get; set; }
    public double VelXDeg { get; set; }
    public double VelZDeg { get; set; }
}

public sealed class SwampBush
{
    public Vec3 RootPosition { get; init; }
    public double Scale { get; init; }
    public List<SwampBushBranch> Branches { get; } = [];
}

public sealed class VolumetricFogPuff
{
    public Vec3 HomePosition { get; init; }
    public Vec3 Position { get; set; }
    public Vec3 Velocity { get; set; }
    public float BaseSize { get; init; }
    public float BaseAlpha { get; init; }
    public double Phase { get; init; }
    public float DisplacedHeat01 { get; set; } // Tracks momentary turbulence/displacement energy
}

public sealed class DestructibleBuildingChunk
{
    public required string AssetId { get; init; }
    public Vec3 IntactPosition { get; init; }
    public Vec3 IntactRotationDeg { get; init; }
    public Vec3 Scale { get; init; } = new(1, 1, 1);

    public Vec3 Position { get; set; }
    public Vec3 RotationDeg { get; set; }
    public Vec3 Velocity { get; set; }
    public Vec3 AngularVelDeg { get; set; }
    public float CharDarken01 { get; set; }
    public bool IsRadarDish { get; init; }
}

/// <summary>
/// Deterministic per-frame physical simulator for the Foggy Swamp Film Studio environment:
/// articulated foliage (5-segment grass + independent multi-branch/multi-cluster bushes),
/// fluid-displaced volumetric ground fog, and the 36-chunk destructible enemy command building.
/// </summary>
public sealed class SwampDynamicSimulation
{
    public SwampEnvironmentConfig Config { get; }
    public List<SwampGrassBlade> GrassBlades { get; } = [];
    public List<SwampBush> Bushes { get; } = [];
    public List<VolumetricFogPuff> FogPuffs { get; } = [];
    public List<DestructibleBuildingChunk> BuildingChunks { get; } = [];
    public bool BuildingDetonated { get; private set; }

    public SwampDynamicSimulation(SwampEnvironmentConfig cfg)
    {
        Config = cfg;
        var rng = new Random(cfg.Seed ^ 0x5B2E91);
        PopulateArticulatedGrass(rng);
        PopulateArticulatedBushes(rng);
        PopulateVolumetricFogField(rng);
        PopulateDestructibleTargetBuilding();
    }

    private void PopulateArticulatedGrass(Random rng)
    {
        // Place ~110 tall 5-segment marsh reed / swamp grass blades densely along & right inside the
        // edges of the Arrow IV's muddy traversal trail (Z = -14 .. +38 m, X = -8.5 .. +8.5 m) so
        // blades visibly bend flat under the hull, part along both skirts, and spring back in the headlights!
        for (int i = 0; i < 112; i++)
        {
            double z = -12.0 + rng.NextDouble() * 48.0;
            // Cluster some right in the path (|X| < 3.6 m) so the tank literally rolls over & parts them,
            // and dense banks right beside the tracks (|X| in 3.2..9.5 m)!
            double x;
            if (i % 4 == 0)
                x = (rng.NextDouble() * 2.0 - 1.0) * 3.8;
            else
            {
                double side = (i % 2 == 0) ? 1.0 : -1.0;
                x = side * (3.1 + rng.NextDouble() * 6.4);
            }

            double y = Config.EvaluateTerrainHeight(x, z) - 0.05;
            GrassBlades.Add(new SwampGrassBlade
            {
                RootPosition = new Vec3(x, y, z),
                YawDeg = rng.NextDouble() * 360.0,
                TotalHeight = 1.15 + rng.NextDouble() * 0.95,
                WidthScale = 0.85 + rng.NextDouble() * 0.65,
                WindPhase = rng.NextDouble() * System.Math.PI * 2.0,
                SegmentCount = 5
            });
        }
    }

    private void PopulateArticulatedBushes(Random rng)
    {
        // 16 lush articulated swamp bushes lining both edges of the muddy trail & launch clearing!
        // Placed at |X| = 3.6..7.8 m so several inner branches physically brush & deflect off the Arrow IV's
        // 6.45 m wide armored track skirts as the tank rolls past!
        // Keep starboard foreground camera lane (X in [6.5..11], Z in [0..30]) clear while lining both edges of the tank's muddy trail!
        (double X, double Z, double Scale)[] bushSpots =
        [
            ( 4.0, -7.5, 1.05), (-4.2, -4.5, 1.12),
            ( 3.9,  0.5, 1.14), (-3.9,  3.8, 1.10),
            ( 4.2,  8.8, 1.18), (-3.8, 11.4, 1.16),
            ( 3.9, 15.8, 1.12), (-4.2, 18.5, 1.22),
            ( 4.5, 22.8, 1.15), (-4.3, 25.2, 1.18),
            ( 5.8, 30.5, 1.24), (-6.2, 31.0, 1.25),
            (-7.8,  8.5, 1.28), (-7.6, 15.5, 1.26),
            (-8.0, 21.5, 1.28), (-8.4, 27.5, 1.26)
        ];

        foreach (var spot in bushSpots)
        {
            double gy = Config.EvaluateTerrainHeight(spot.X, spot.Z) - 0.04;
            var bush = new SwampBush { RootPosition = new Vec3(spot.X, gy, spot.Z), Scale = spot.Scale };

            // 5 independent articulated branches per bush
            int branchCount = 5;
            for (int b = 0; b < branchCount; b++)
            {
                double az = b * (360.0 / branchCount) + (rng.NextDouble() - 0.5) * 32.0;
                var br = new SwampBushBranch
                {
                    AzimuthDeg = az,
                    BaseTiltDeg = 24.0 + rng.NextDouble() * 30.0,
                    Length = (0.95 + rng.NextDouble() * 0.65) * spot.Scale,
                    ThicknessScale = 0.85 + rng.NextDouble() * 0.45,
                    SwayPhase = rng.NextDouble() * System.Math.PI * 2.0,
                    SwayFreq = 1.15 + rng.NextDouble() * 0.85,
                    Stiffness = 11.0 + rng.NextDouble() * 6.0
                };

                // 3 independent leaf clusters mounted along each branch (mid, fork, tip)
                double[] mountTs = [0.52, 0.78, 1.00];
                for (int c = 0; c < mountTs.Length; c++)
                {
                    br.LeafClusters.Add(new SwampLeafClusterNode
                    {
                        BranchT = mountTs[c],
                        LocalAzDeg = c * 118.0 + rng.NextDouble() * 45.0,
                        Scale = (0.78 + rng.NextDouble() * 0.48) * spot.Scale,
                        FlutterPhase = rng.NextDouble() * System.Math.PI * 2.0,
                        FlutterSpeed = 2.4 + rng.NextDouble() * 2.1
                    });
                }

                bush.Branches.Add(br);
            }
            Bushes.Add(bush);
        }
    }

    private void PopulateVolumetricFogField(Random rng)
    {
        // 210 layered low-lying volumetric mist clouds hovering over the muddy swamp corridor & clearing
        // (X in [-24..+24], Z in [-18..+54], Y in [0.7..4.2 m]) — physically displaced by the Arrow IV tank!
        for (int i = 0; i < 210; i++)
        {
            double x, z;
            if (i < 130)
            {
                // Dense hero mist directly across the Arrow IV's path so fog displacement & headlight beams shine!
                x = (rng.NextDouble() * 2.0 - 1.0) * 13.5;
                z = -16.0 + rng.NextDouble() * 64.0;
            }
            else
            {
                // Wider surrounding swamp fog bank framing the cypress silhouettes
                x = (rng.NextDouble() * 2.0 - 1.0) * 28.0;
                z = -24.0 + rng.NextDouble() * 88.0;
            }

            double gy = Config.EvaluateTerrainHeight(x, z);
            double y = System.Math.Max(Config.WaterLevelY, gy) + 0.65 + rng.NextDouble() * 3.1;
            Vec3 home = new(x, y, z);

            FogPuffs.Add(new VolumetricFogPuff
            {
                HomePosition = home,
                Position = home,
                Velocity = Vec3.Zero,
                BaseSize = 3.2f + (float)rng.NextDouble() * 3.8f,
                BaseAlpha = 0.085f + (float)rng.NextDouble() * 0.075f,
                Phase = rng.NextDouble() * System.Math.PI * 2.0
            });
        }
    }

    private void PopulateDestructibleTargetBuilding()
    {
        // 36 pre-fractured structural 3D chunks forming an imposing 3-story Fortified Enemy Command HQ
        // (24.8 m W x 17.5 m H x 20.8 m D) at Z = TargetBuildingZ (2.65 km away)!
        double tx = Config.TargetBuildingX;
        double ty = Config.TargetPlateauY + 1.30; // Rests flush atop concrete foundation slab
        double tz = Config.TargetBuildingZ;

        void AddChunk(string assetId, Vec3 localPos, Vec3 rotDeg, Vec3? scale = null, bool isRadar = false)
        {
            Vec3 wp = new(tx + localPos.X, ty + localPos.Y, tz + localPos.Z);
            BuildingChunks.Add(new DestructibleBuildingChunk
            {
                AssetId = assetId,
                IntactPosition = wp,
                IntactRotationDeg = rotDeg,
                Scale = scale ?? new Vec3(1, 1, 1),
                Position = wp,
                RotationDeg = rotDeg,
                IsRadarDish = isRadar
            });
        }

        // 3 Floors of Front (-Z) and Back (+Z) illuminated concrete wall slabs (3 slabs wide x 2 sides x 3 floors = 18 slabs)
        double[] floorYs = [2.7, 8.1, 13.5];
        double[] frontXs = [-6.4, 0.0, 6.4];
        foreach (double fy in floorYs)
        {
            foreach (double fx in frontXs)
            {
                AddChunk(SwampEnvironmentBuilder.TargetWallSlabAssetId, new Vec3(fx, fy, -9.8), Vec3.Zero);
                AddChunk(SwampEnvironmentBuilder.TargetWallSlabAssetId, new Vec3(fx, fy,  9.8), new Vec3(0, 180, 0));
            }
        }

        // Left (-X) & Right (+X) armored side walls (2 slabs deep x 2 sides x 2 lower floors = 8 slabs)
        foreach (double fy in new[] { 2.7, 8.1 })
        {
            foreach (double fz in new[] { -4.4, 4.4 })
            {
                AddChunk(SwampEnvironmentBuilder.TargetWallSlabAssetId, new Vec3(-10.8, fy, fz), new Vec3(0, 90, 0), new Vec3(1.15, 1.0, 1.0));
                AddChunk(SwampEnvironmentBuilder.TargetWallSlabAssetId, new Vec3( 10.8, fy, fz), new Vec3(0, 90, 0), new Vec3(1.15, 1.0, 1.0));
            }
        }

        // 4 Reinforced Corner Concrete Structural Pillars (lower & upper sections = 4 tall pillars)
        foreach (var (cx, cz) in new[] { (-10.6, -9.8), (10.6, -9.8), (-10.6, 9.8), (10.6, 9.8) })
            AddChunk(SwampEnvironmentBuilder.TargetCornerPillarAssetId, new Vec3(cx, 8.2, cz), Vec3.Zero, new Vec3(1.0, 2.75, 1.0));

        // 4 Armored Roof Deck Sections (2x2 grid covering 16.8 m x 15.2 m roof!)
        foreach (double rx in new[] { -5.2, 5.2 })
            foreach (double rz in new[] { -4.6, 4.6 })
                AddChunk(SwampEnvironmentBuilder.TargetRoofDeckAssetId, new Vec3(rx, 16.9, rz), Vec3.Zero, new Vec3(1.22, 1.0, 1.24));

        // 1 Internal Steel Structural Cross-Girder + 1 Rotating Rooftop Communications Radar Array!
        AddChunk(SwampEnvironmentBuilder.TargetSteelGirderAssetId, new Vec3(0, 11.2, 0), new Vec3(0, 22, 0), new Vec3(2.4, 1.0, 1.0));
        AddChunk(SwampEnvironmentBuilder.TargetRadarDishAssetId,   new Vec3(0, 17.8, 1.0), Vec3.Zero, isRadar: true);
    }

    /// <summary>
    /// Advances articulated grass, multi-branch bushes, volumetric displaced fog, and destructible target
    /// building physics by <paramref name="dt"/> seconds.
    /// </summary>
    public void Step(
        double dt,
        double timeSeconds,
        Vec3 tankPos,
        Vec3 tankVel,
        Vec3 tankForward,
        Vec3? launchBlastOrigin = null,
        double launchBlastStrength = 0.0)
    {
        double tankSpeed = tankVel.Length;
        Vec3 tankRight = new(-tankForward.Z, 0.0, tankForward.X);

        // ---------------------------------------------------------------------
        // 1. MULTI-SEGMENT ARTICULATED GRASS / REED PHYSICS (breeze + tank push + blast!)
        // ---------------------------------------------------------------------
        foreach (var blade in GrassBlades)
        {
            // Target bend from passing Arrow IV hull & tracks
            double targetX = 0.0, targetZ = 0.0;
            Vec3 rel = blade.RootPosition - tankPos;
            double fwdDot = rel.X * tankForward.X + rel.Z * tankForward.Z;
            double sideDot = rel.X * tankRight.X + rel.Z * tankRight.Z;

            // Arrow IV hull envelope: ~3.25 m half-width, ~5.0 m half-length (+0.9 m bow wave margin)
            if (System.Math.Abs(fwdDot) < 6.0 && System.Math.Abs(sideDot) < 4.5)
            {
                double lenFactor = 1.0 - SmoothStep(4.5, 6.0, System.Math.Abs(fwdDot));
                double widFactor = 1.0 - SmoothStep(3.1, 4.5, System.Math.Abs(sideDot));
                double strength = lenFactor * widFactor;

                // Push blades outward away from hull centerline AND forward with the rolling prow!
                double pushSign = sideDot >= 0.0 ? 1.0 : -1.0;
                Vec3 pushDir = (tankRight * (pushSign * 0.85) + tankForward * 0.55).Normalized();
                double maxBendRad = 1.32 * strength; // Up to ~76 deg flat deflection under/beside tracks!
                targetX += pushDir.X * maxBendRad;
                targetZ += pushDir.Z * maxBendRad;
            }

            // Rocket backblast / launch shockwave flattens nearby swamp reeds radially outward!
            if (launchBlastOrigin is Vec3 blastPos && launchBlastStrength > 0.02)
            {
                Vec3 fromBlast = new(blade.RootPosition.X - blastPos.X, 0.0, blade.RootPosition.Z - blastPos.Z);
                double d = fromBlast.Length;
                if (d > 0.2 && d < 24.0)
                {
                    double f = (1.0 - d / 24.0) * launchBlastStrength * 1.45;
                    Vec3 dir = fromBlast / d;
                    targetX += dir.X * f;
                    targetZ += dir.Z * f;
                }
            }

            // Spring-damper integration so reeds fold smoothly when hit and rebound elastically!
            const double kSpring = 24.0;
            const double cDamp   = 5.2;
            blade.VelX += ((targetX - blade.DeflectX) * kSpring - blade.VelX * cDamp) * dt;
            blade.VelZ += ((targetZ - blade.DeflectZ) * kSpring - blade.VelZ * cDamp) * dt;
            blade.DeflectX = System.Math.Clamp(blade.DeflectX + blade.VelX * dt, -1.42, 1.42);
            blade.DeflectZ = System.Math.Clamp(blade.DeflectZ + blade.VelZ * dt, -1.42, 1.42);
        }

        // ---------------------------------------------------------------------
        // 2. ARTICULATED MULTI-BRANCH BUSHES & INDEPENDENT LEAF CLUSTERS
        // ---------------------------------------------------------------------
        foreach (var bush in Bushes)
        {
            foreach (var br in bush.Branches)
            {
                double azRad = br.AzimuthDeg * System.Math.PI / 180.0;
                double tiltRad = br.BaseTiltDeg * System.Math.PI / 180.0;
                Vec3 branchTipWorld = bush.RootPosition + new Vec3(
                    System.Math.Sin(azRad) * System.Math.Sin(tiltRad) * br.Length,
                    0.35 + System.Math.Cos(tiltRad) * br.Length,
                    System.Math.Cos(azRad) * System.Math.Sin(tiltRad) * br.Length);

                double targetXDeg = 0.0, targetZDeg = 0.0;
                double leafRustleImpulse = 0.0;

                // Evaluate physical hull proximity PER BRANCH TIP so branches facing the tank deflect independently!
                Vec3 rel = branchTipWorld - tankPos;
                double fwdDot = rel.X * tankForward.X + rel.Z * tankForward.Z;
                double sideDot = rel.X * tankRight.X + rel.Z * tankRight.Z;
                if (System.Math.Abs(fwdDot) < 6.2 && System.Math.Abs(sideDot) < 5.2)
                {
                    double fLen = 1.0 - SmoothStep(4.7, 6.2, System.Math.Abs(fwdDot));
                    double fWid = 1.0 - SmoothStep(3.1, 5.2, System.Math.Abs(sideDot));
                    double hit = fLen * fWid;

                    double pushSign = sideDot >= 0.0 ? 1.0 : -1.0;
                    Vec3 push = (tankRight * (pushSign * 0.90) + tankForward * 0.45).Normalized();
                    // RotationZ(-deg) leans +X; RotationX(+deg) leans +Z
                    targetZDeg += -push.X * 44.0 * hit;
                    targetXDeg +=  push.Z * 44.0 * hit;
                    leafRustleImpulse += hit * (14.0 + tankSpeed * 4.0);
                }

                // Rocket launch backblast violently shakes bush branches & flutters leaf clusters!
                if (launchBlastOrigin is Vec3 blastPos && launchBlastStrength > 0.02)
                {
                    Vec3 fromBlast = new(branchTipWorld.X - blastPos.X, 0.0, branchTipWorld.Z - blastPos.Z);
                    double d = fromBlast.Length;
                    if (d > 0.3 && d < 28.0)
                    {
                        double f = (1.0 - d / 28.0) * launchBlastStrength;
                        Vec3 dir = fromBlast / d;
                        targetZDeg += -dir.X * 48.0 * f;
                        targetXDeg +=  dir.Z * 48.0 * f;
                        leafRustleImpulse += f * 52.0;
                    }
                }

                // Independent branch spring-damper integration
                double kB = br.Stiffness;
                double cB = 3.8;
                br.VelXDeg += ((targetXDeg - br.DeflectXDeg) * kB - br.VelXDeg * cB) * dt;
                br.VelZDeg += ((targetZDeg - br.DeflectZDeg) * kB - br.VelZDeg * cB) * dt;
                br.DeflectXDeg = System.Math.Clamp(br.DeflectXDeg + br.VelXDeg * dt, -52.0, 52.0);
                br.DeflectZDeg = System.Math.Clamp(br.DeflectZDeg + br.VelZDeg * dt, -52.0, 52.0);

                // Independent leaf cluster flutter & recoil relative to parent branch!
                foreach (var lc in br.LeafClusters)
                {
                    double excite = leafRustleImpulse * System.Math.Sin(timeSeconds * 11.0 + lc.FlutterPhase);
                    lc.VelPitch += (excite - lc.RecoilPitchDeg * 28.0 - lc.VelPitch * 5.2) * dt;
                    lc.VelRoll  += (excite * 0.85 * System.Math.Cos(lc.FlutterPhase) - lc.RecoilRollDeg * 26.0 - lc.VelRoll * 5.0) * dt;
                    lc.RecoilPitchDeg = System.Math.Clamp(lc.RecoilPitchDeg + lc.VelPitch * dt, -34.0, 34.0);
                    lc.RecoilRollDeg  = System.Math.Clamp(lc.RecoilRollDeg  + lc.VelRoll  * dt, -34.0, 34.0);
                }
            }
        }

        // ---------------------------------------------------------------------
        // 3. PHYSICAL FLUID-DISPLACED VOLUMETRIC GROUND FOG!
        //    Pushes & curls fog puffs around the moving Arrow IV tank and blasts them outward on launch!
        // ---------------------------------------------------------------------
        foreach (var fog in FogPuffs)
        {
            // Gentle slow swamp drift + restoring pull back toward ambient mist sheet
            Vec3 ambientTarget = fog.HomePosition + new Vec3(
                System.Math.Sin(timeSeconds * 0.22 + fog.Phase) * 1.4,
                System.Math.Cos(timeSeconds * 0.35 + fog.Phase * 1.3) * 0.32,
                System.Math.Cos(timeSeconds * 0.18 + fog.Phase) * 1.1);

            Vec3 acc = (ambientTarget - fog.Position) * 0.18 - fog.Velocity * 1.15;

            // Physical Arrow IV displacement bow-wave + curling trailing vortices!
            Vec3 rel = fog.Position - (tankPos + new Vec3(0, 2.2, 0));
            double fwdDot = rel.X * tankForward.X + rel.Z * tankForward.Z;
            double sideDot = rel.X * tankRight.X + rel.Z * tankRight.Z;
            double distHoriz = System.Math.Sqrt(rel.X * rel.X + rel.Z * rel.Z);

            // Hull displacement zone: pushes fog strongly radially outward & swirls upward in the wake!
            if (System.Math.Abs(fwdDot) < 8.5 && System.Math.Abs(sideDot) < 7.8 && rel.Y > -3.0 && rel.Y < 5.5)
            {
                double fLen = 1.0 - SmoothStep(5.2, 8.5, System.Math.Abs(fwdDot));
                double fWid = 1.0 - SmoothStep(3.4, 7.8, System.Math.Abs(sideDot));
                double disp = fLen * fWid * (0.45 + tankSpeed * 0.36);

                double sideSign = sideDot >= 0.0 ? 1.0 : -1.0;
                // Push sideways out of the hull + lift upward over the fenders + swirl aft in trailing vortex!
                Vec3 pushOut = tankRight * (sideSign * 14.5 * disp)
                             + Vec3.UnitY * (5.2 * disp)
                             - tankForward * (3.2 * disp);
                acc += pushOut;
                fog.DisplacedHeat01 = System.Math.Min(1.0f, fog.DisplacedHeat01 + (float)(disp * dt * 2.2));
            }
            else if (distHoriz < 11.5 && fwdDot < -4.0 && fwdDot > -18.0 && tankSpeed > 0.6)
            {
                // Trailing wake curl behind the Arrow IV's rear tracks & launcher!
                double wakeW = (1.0 - SmoothStep(4.0, 11.5, distHoriz)) * (1.0 - SmoothStep(4.0, 18.0, -fwdDot));
                double swirlSign = sideDot >= 0.0 ? 1.0 : -1.0;
                acc += (tankRight * (-swirlSign * 3.8) + Vec3.UnitY * 3.4) * wakeW * (tankSpeed * 0.25);
            }

            // Explosive rocket backblast blasts surrounding fog radially outward at high velocity!
            if (launchBlastOrigin is Vec3 blastPos && launchBlastStrength > 0.02)
            {
                Vec3 fromBlast = fog.Position - blastPos;
                double d = fromBlast.Length;
                if (d > 0.4 && d < 32.0)
                {
                    double f = (1.0 - d / 32.0) * launchBlastStrength;
                    acc += (fromBlast / d) * (42.0 * f) + Vec3.UnitY * (12.0 * f);
                    fog.DisplacedHeat01 = System.Math.Min(1.0f, fog.DisplacedHeat01 + (float)(f * dt * 4.0));
                }
            }

            fog.Velocity += acc * dt;
            fog.Position += fog.Velocity * dt;
            double minFogY = Config.WaterLevelY + 0.55;
            if (fog.Position.Y < minFogY)
            {
                fog.Position = new Vec3(fog.Position.X, minFogY, fog.Position.Z);
                if (fog.Velocity.Y < 0) fog.Velocity = new Vec3(fog.Velocity.X, -fog.Velocity.Y * 0.25, fog.Velocity.Z);
            }
            fog.DisplacedHeat01 = System.Math.Max(0f, fog.DisplacedHeat01 - (float)(dt * 0.35));
        }

        // ---------------------------------------------------------------------
        // 4. TARGET BUILDING RADAR ROTATION & POST-DETONATION BALLISTIC CHUNKS
        // ---------------------------------------------------------------------
        double groundY = Config.TargetPlateauY + 0.65;
        foreach (var ch in BuildingChunks)
        {
            if (!BuildingDetonated)
            {
                if (ch.IsRadarDish)
                    ch.RotationDeg = new Vec3(0.0, (timeSeconds * 42.0) % 360.0, 0.0);
                continue;
            }

            ch.Velocity += new Vec3(0.0, -24.5, 0.0) * dt; // Heavy concrete gravity
            ch.Position += ch.Velocity * dt;
            ch.RotationDeg += ch.AngularVelDeg * dt;
            ch.CharDarken01 = System.Math.Min(0.72f, ch.CharDarken01 + (float)(dt * 0.42));

            if (ch.Position.Y < groundY)
            {
                ch.Position = new Vec3(ch.Position.X, groundY, ch.Position.Z);
                ch.Velocity = new Vec3(ch.Velocity.X * 0.52, -ch.Velocity.Y * 0.28, ch.Velocity.Z * 0.52);
                ch.AngularVelDeg *= 0.62;
            }
        }
    }

    /// <summary>
    /// Detonates the distant fortified enemy command building, launching all 36 pre-fractured 3D concrete
    /// wall slabs, pillars, roof decks, steel girder, and rooftop radar dish outward in a massive blast!
    /// </summary>
    public void DetonateTargetBuilding(Vec3 impactPoint, int seed)
    {
        if (BuildingDetonated) return;
        BuildingDetonated = true;
        var rng = new Random(seed ^ 0x7F14C3);

        foreach (var ch in BuildingChunks)
        {
            Vec3 fromImpact = ch.IntactPosition - impactPoint;
            double dist = System.Math.Max(1.8, fromImpact.Length);
            Vec3 dir = fromImpact / dist;

            // Roof & upper facade blow highest; perimeter walls blast violently outward!
            double speed = (34.0 + rng.NextDouble() * 32.0) * System.Math.Clamp(16.0 / (dist + 5.5), 0.55, 1.85);
            double extraUp = (ch.IntactPosition.Y > Config.TargetPlateauY + 12.0 ? 22.0 : 12.0) + rng.NextDouble() * 16.0;

            ch.Velocity = dir * speed + new Vec3(
                (rng.NextDouble() - 0.5) * 14.0,
                extraUp,
                (rng.NextDouble() - 0.5) * 14.0);
            ch.AngularVelDeg = new Vec3(
                (rng.NextDouble() - 0.5) * 260.0,
                (rng.NextDouble() - 0.5) * 260.0,
                (rng.NextDouble() - 0.5) * 260.0);
        }
    }

    /// <summary>
    /// Emits all articulated multi-segment grass blades, multi-branch bushes + independent leaf clusters,
    /// destructible target building chunks, and headlight/taillight/blast-illuminated volumetric fog clouds!
    /// </summary>
    public void EmitToFrame(
        FilmFrameState frame,
        double timeSeconds,
        Vec3 tankPos,
        Vec3 tankForward,
        float headlights01,
        float taillights01,
        Vec3? launchFlashPos = null,
        float launchFlash01 = 0f,
        bool emitSwampFoliageAndFog = true,
        bool emitTargetBuilding = true)
    {
        if (emitSwampFoliageAndFog)
        {
            EmitArticulatedGrass(frame, timeSeconds);
            EmitArticulatedBushes(frame, timeSeconds);
            EmitVolumetricFog(frame, tankPos, tankForward, headlights01, taillights01, launchFlashPos, launchFlash01);
        }

        if (emitTargetBuilding)
        {
            foreach (var ch in BuildingChunks)
            {
                Mat4 m = Mat4.Translation(ch.Position)
                       * Mat4.FromEulerDeg(ch.RotationDeg)
                       * Mat4.Scale(ch.Scale);
                float albedoScale = 1.0f - ch.CharDarken01 * 0.65f;
                float emissiveScale = BuildingDetonated ? System.Math.Max(0.0f, 1.0f - ch.CharDarken01 * 2.2f) : 1.0f;
                frame.Meshes.Add(new MeshDrawCall(ch.AssetId, m, GlobalEmissiveScale: emissiveScale, GlobalAlbedoScale: albedoScale));
            }
        }
    }

    private void EmitArticulatedGrass(FilmFrameState frame, double timeSeconds)
    {
        foreach (var blade in GrassBlades)
        {
            int segs = blade.SegmentCount;
            double segLen = blade.TotalHeight / segs;

            // Natural graceful droop + traveling swamp breeze wave (multi-harmonic)
            double wave1 = System.Math.Sin(timeSeconds * 1.95 + blade.RootPosition.X * 0.28 + blade.RootPosition.Z * 0.22 + blade.WindPhase);
            double wave2 = System.Math.Sin(timeSeconds * 3.40 + blade.RootPosition.Z * 0.45 - blade.WindPhase * 1.4);
            double yawRad = blade.YawDeg * System.Math.PI / 180.0;
            double naturalDroopX = System.Math.Cos(yawRad) * 0.34;
            double naturalDroopZ = System.Math.Sin(yawRad) * 0.34;
            double breezeX = naturalDroopX + (0.16 + 0.20 * wave1 + 0.08 * wave2);
            double breezeZ = naturalDroopZ + (0.10 + 0.14 * wave1 - 0.06 * wave2);

            double totalBendX = breezeX + blade.DeflectX;
            double totalBendZ = breezeZ + blade.DeflectZ;

            Vec3 curPos = blade.RootPosition;
            for (int s = 0; s < segs; s++)
            {
                // Quadratic progressive curvature along the 5 articulated segments:
                // base stays rooted vertically while upper segments curve gracefully in a realistic botanical arc!
                double frac = (s + 0.65) / segs;
                double curv = frac * frac;
                double angZDeg = -totalBendX * curv * (180.0 / System.Math.PI);
                double angXDeg =  totalBendZ * curv * (180.0 / System.Math.PI);

                // Taper width smoothly along segments
                double widthFrac = blade.WidthScale * (1.0 - s * 0.14);
                Mat4 rot = Mat4.RotationX(angXDeg) * Mat4.RotationZ(angZDeg) * Mat4.RotationY(blade.YawDeg);
                Mat4 model = Mat4.Translation(curPos) * rot * Mat4.Scale(new Vec3(widthFrac, segLen, widthFrac));

                string assetId = (s == segs - 1)
                    ? SwampEnvironmentBuilder.GrassTipAssetId
                    : SwampEnvironmentBuilder.GrassSegmentAssetId;
                frame.Meshes.Add(new MeshDrawCall(assetId, model));

                // Advance exact chained tip position for next articulated segment!
                Vec3 segUp = rot.TransformDirection(Vec3.UnitY);
                curPos += segUp * (segLen * 0.96);
            }
        }
    }

    private void EmitArticulatedBushes(FilmFrameState frame, double timeSeconds)
    {
        foreach (var bush in Bushes)
        {
            // Woody flared bush trunk
            Mat4 trunkM = Mat4.Translation(bush.RootPosition) * Mat4.Scale(new Vec3(bush.Scale, bush.Scale, bush.Scale));
            frame.Meshes.Add(new MeshDrawCall(SwampEnvironmentBuilder.BushTrunkAssetId, trunkM));

            Vec3 branchOrigin = bush.RootPosition + new Vec3(0.0, 0.24 * bush.Scale, 0.0);
            foreach (var br in bush.Branches)
            {
                // Independent per-branch swamp breeze sway + dynamic tank deflection!
                double swayX = System.Math.Sin(timeSeconds * br.SwayFreq + br.SwayPhase) * 6.5;
                double swayZ = System.Math.Cos(timeSeconds * br.SwayFreq * 0.82 + br.SwayPhase * 1.4) * 5.8;

                Mat4 branchWorldRot =
                    Mat4.RotationX(br.DeflectXDeg + swayX) *
                    Mat4.RotationZ(br.DeflectZDeg + swayZ) *
                    Mat4.RotationY(br.AzimuthDeg) *
                    Mat4.RotationX(br.BaseTiltDeg);

                Mat4 branchWorld = Mat4.Translation(branchOrigin) * branchWorldRot;
                Mat4 branchDrawM = branchWorld * Mat4.Scale(new Vec3(br.ThicknessScale, br.Length, br.ThicknessScale));
                frame.Meshes.Add(new MeshDrawCall(SwampEnvironmentBuilder.BushBranchAssetId, branchDrawM));

                // Independent leaf clusters mounted along this branch, each fluttering & recoiling on its own!
                foreach (var lc in br.LeafClusters)
                {
                    Vec3 mountLocal = new(0.0, lc.BranchT * br.Length, 0.0);
                    double flutterP = System.Math.Sin(timeSeconds * lc.FlutterSpeed + lc.FlutterPhase) * 8.5 + lc.RecoilPitchDeg;
                    double flutterR = System.Math.Cos(timeSeconds * lc.FlutterSpeed * 1.25 + lc.FlutterPhase) * 7.5 + lc.RecoilRollDeg;

                    Mat4 leafM = branchWorld
                               * Mat4.Translation(mountLocal)
                               * Mat4.RotationY(lc.LocalAzDeg)
                               * Mat4.RotationX(flutterP)
                               * Mat4.RotationZ(flutterR)
                               * Mat4.Scale(new Vec3(lc.Scale, lc.Scale, lc.Scale));
                    frame.Meshes.Add(new MeshDrawCall(SwampEnvironmentBuilder.LeafClusterAssetId, leafM));
                }
            }
        }
    }

    private void EmitVolumetricFog(
        FilmFrameState frame,
        Vec3 tankPos,
        Vec3 tankForward,
        float headlights01,
        float taillights01,
        Vec3? launchFlashPos,
        float launchFlash01)
    {
        Vec3 headOrigin = tankPos + tankForward * 4.8 + new Vec3(0, 1.9, 0);
        Vec3 tailOrigin = tankPos - tankForward * 4.6 + new Vec3(0, 1.9, 0);

        foreach (var fog in FogPuffs)
        {
            // Base cool eerie moonlit swamp mist color
            float r = 0.24f, g = 0.34f, b = 0.35f;
            float alpha = fog.BaseAlpha * (1.0f + fog.DisplacedHeat01 * 0.55f);

            // 1. Warm golden-amber volumetric scattering inside the Arrow IV's forward headlight beams!
            if (headlights01 > 0.02f)
            {
                Vec3 toFog = fog.Position - headOrigin;
                double fwd = Vec3.Dot(toFog, tankForward);
                if (fwd > -1.0 && fwd < 28.0)
                {
                    Vec3 perp = toFog - tankForward * fwd;
                    double coneRad = 2.6 + System.Math.Max(0.0, fwd) * 0.28;
                    double dPerp = perp.Length;
                    if (dPerp < coneRad)
                    {
                        float beamHit = (float)((1.0 - dPerp / coneRad) * (1.0 - System.Math.Max(0.0, fwd) / 28.0)) * headlights01;
                        r += 0.72f * beamHit;
                        g += 0.62f * beamHit;
                        b += 0.32f * beamHit;
                        alpha += 0.085f * beamHit;
                    }
                }
            }

            // 2. Crimson taillight glow illuminating the displaced swirling fog wake behind the tank!
            if (taillights01 > 0.02f)
            {
                Vec3 toTail = fog.Position - tailOrigin;
                double aft = Vec3.Dot(toTail, -tankForward);
                if (aft > -1.0 && aft < 14.0)
                {
                    double d = toTail.Length;
                    if (d < 13.0)
                    {
                        float glow = (float)System.Math.Pow(1.0 - d / 13.0, 1.6) * taillights01;
                        r += 0.76f * glow;
                        g += 0.12f * glow;
                        b += 0.08f * glow;
                        alpha += 0.075f * glow;
                    }
                }
            }

            // 3. Blazing orange rocket-launch illumination across the misty clearing!
            if (launchFlashPos is Vec3 flashP && launchFlash01 > 0.02f)
            {
                double d = (fog.Position - flashP).Length;
                if (d < 36.0)
                {
                    float flash = (float)System.Math.Pow(1.0 - d / 36.0, 1.4) * launchFlash01;
                    r += 1.05f * flash;
                    g += 0.56f * flash;
                    b += 0.16f * flash;
                    alpha += 0.11f * flash;
                }
            }

            float size = fog.BaseSize * (1.0f + fog.DisplacedHeat01 * 0.35f);
            frame.Particles.Add(new VfxParticle(
                Position: fog.Position,
                Velocity: fog.Velocity * 0.25,
                Size: size,
                StretchFactor: 0.05f,
                R: System.Math.Min(1.25f, r),
                G: System.Math.Min(1.15f, g),
                B: System.Math.Min(1.05f, b),
                Alpha: System.Math.Clamp(alpha, 0.04f, 0.36f),
                CoreWhite: 0.08f,
                IsAlphaBlended: true));
        }
    }

    private static double SmoothStep(double e0, double e1, double x)
    {
        double t = System.Math.Clamp((x - e0) / System.Math.Max(1e-6, e1 - e0), 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }
}
