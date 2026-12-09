using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Tdcad.Core.Document;
using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Math;
using Tdcad.Core.Scene;

namespace Tdcad.Core.FilmStudio;

public enum FilmEnvironmentMode
{
    DeepSpace,
    AtmosphereGround
}

public enum SkyAtmospherePreset
{
    GoldenHourAlpine,
    CrispDaylight,
    SunsetCanyon,
    OvercastTactical,
    UrbanCombatDusk,
    FoggySwampNight
}

/// <summary>
/// Configurable military airstrip / runway parameters embedded seamlessly into the terrain heightfield.
/// </summary>
public sealed class RunwayConfig
{
    public bool Enabled { get; set; } = true;
    public double CenterX { get; set; } = 0.0;
    public double StartZ { get; set; } = -120.0;
    public double Length { get; set; } = 740.0;
    public double Width { get; set; } = 32.0;
    public double ElevationY { get; set; } = 0.0;
    public bool IncludeEdgeLights { get; set; } = true;
    public bool IncludeApproachStrobes { get; set; } = true;
}

/// <summary>
/// Serializable ground/atmospheric landscape configuration for TDCAD Film Studio.
/// Can be generated procedurally on the fly or saved/loaded from JSON so any scenario
/// can customize sky, clouds, mountains, canyon geometry, and runway placement.
/// </summary>
public sealed class LandscapeConfig
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public string Name { get; set; } = "Redstone Canyon Airbase";

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public FilmEnvironmentMode EnvironmentMode { get; set; } = FilmEnvironmentMode.AtmosphereGround;

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public SkyAtmospherePreset SkyPreset { get; set; } = SkyAtmospherePreset.GoldenHourAlpine;

    public int Seed { get; set; } = 4207;

    // Sky, Sun, Clouds & Aerial Perspective Fog
    public double SunDirX { get; set; } = 0.58;
    public double SunDirY { get; set; } = 0.34;
    public double SunDirZ { get; set; } = 0.74;
    public float CloudCoverage { get; set; } = 0.58f;
    public float CloudAltitudeMeters { get; set; } = 460f;
    public float FogDensity { get; set; } = 0.00042f;

    // Mountain & Canyon Corridor Geometry
    public double TerrainHalfWidthX { get; set; } = 1350.0;
    public double TerrainMinZ { get; set; } = -450.0;
    public double TerrainMaxZ { get; set; } = 3850.0;
    public int GridSegmentsX { get; set; } = 128;
    public int GridSegmentsZ { get; set; } = 192;
    public double MountainPeakHeight { get; set; } = 340.0;
    public double CanyonStartZ { get; set; } = 680.0;
    public double CanyonFloorY { get; set; } = -14.0;
    public double CanyonHalfWidth { get; set; } = 68.0;
    public double SnowlineY { get; set; } = 185.0;

    public RunwayConfig Runway { get; set; } = new();

    public static LandscapeConfig CreatePiranhaCanyonAirbase(int seed = 4207) => new()
    {
        Name = "Redstone Canyon Airbase",
        EnvironmentMode = FilmEnvironmentMode.AtmosphereGround,
        SkyPreset = SkyAtmospherePreset.GoldenHourAlpine,
        Seed = seed,
        SunDirX = 0.56,
        SunDirY = 0.32,
        SunDirZ = 0.76,
        CloudCoverage = 0.62f,
        CloudAltitudeMeters = 450f,
        FogDensity = 0.00038f,
        Runway = new RunwayConfig
        {
            Enabled = true,
            CenterX = 0.0,
            StartZ = -120.0,
            Length = 740.0,
            Width = 32.0,
            ElevationY = 0.0,
            IncludeEdgeLights = true,
            IncludeApproachStrobes = true
        }
    };

    public void SaveToFile(string jsonPath)
    {
        string? dir = Path.GetDirectoryName(Path.GetFullPath(jsonPath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(jsonPath, JsonSerializer.Serialize(this, JsonOpts) + Environment.NewLine);
    }

    public static LandscapeConfig LoadFromFile(string jsonPath)
    {
        return JsonSerializer.Deserialize<LandscapeConfig>(File.ReadAllText(jsonPath), JsonOpts)
               ?? CreatePiranhaCanyonAirbase();
    }

    /// <summary>
    /// Computes the horizontal X centerline of the winding canyon corridor for any Z coordinate.
    /// Used by both terrain generation and aircraft flight directors to weave cleanly through the canyon!
    /// </summary>
    public double GetCanyonCenterX(double z)
    {
        if (z <= CanyonStartZ) return Runway.CenterX;
        double dz = z - CanyonStartZ;
        // Smooth S-curve canyon slalom starting cleanly from runway heading X = 0
        double ramp = SmoothStep(0.0, 260.0, dz);
        return Runway.CenterX + ramp * (185.0 * System.Math.Sin(dz / 360.0) + 72.0 * System.Math.Sin(dz / 165.0));
    }

    /// <summary>
    /// Computes the analytical terrain height Y (meters) at any world (X, Z) point.
    /// Guarantees a dead-flat runway plateau at <see cref="RunwayConfig.ElevationY"/> where the aircraft's
    /// landing gear interacts directly with the tarmac!
    /// </summary>
    public double EvaluateTerrainHeight(double x, double z)
    {
        double fbm = RidgedFbm(x * 0.0022 + Seed * 0.13, z * 0.0022 - Seed * 0.07);
        double detail = ValueFbm(x * 0.0095, z * 0.0095) * 26.0;
        double baseMountain = System.Math.Pow(fbm, 1.45) * MountainPeakHeight + detail;

        // 1. Winding canyon gorge carving deeply through the mountains beyond the runway
        double canyonX = GetCanyonCenterX(z);
        double distFromCanyon = System.Math.Abs(x - canyonX);
        double canyonFloorFactor = SmoothStep(CanyonHalfWidth * 0.65, CanyonHalfWidth * 2.40, distFromCanyon);
        // Dramatic sculpted canyon walls rising outside CanyonHalfWidth without jagged sawtooth rims
        double wallBoost = SmoothStep(CanyonHalfWidth * 1.05, CanyonHalfWidth * 3.30, distFromCanyon) * 138.0;
        double canyonHeight = CanyonFloorY + (baseMountain + wallBoost - CanyonFloorY) * canyonFloorFactor;

        // Subtle terraced sedimentary steps along canyon cliff faces
        if (canyonHeight > 12.0 && canyonHeight < 175.0)
            canyonHeight += System.Math.Sin(canyonHeight * 0.22) * 2.2;

        // 2. Smooth leveled military airfield valley plateau around the runway
        if (!Runway.Enabled) return canyonHeight;

        double rMinZ = Runway.StartZ - 35.0;
        double rMaxZ = Runway.StartZ + Runway.Length + 50.0;
        double dxRunway = System.Math.Max(0.0, System.Math.Abs(x - Runway.CenterX) - (Runway.Width * 0.5 + 32.0));
        double dzRunway = z < rMinZ ? (rMinZ - z) : (z > rMaxZ ? (z - rMaxZ) : 0.0);
        double distToPad = System.Math.Sqrt(dxRunway * dxRunway + dzRunway * dzRunway);

        // Flat plateau around the runway apron, smoothly rising into surrounding valley walls over 0..275m
        double padBlend = SmoothStep(0.0, 275.0, distToPad);
        double valleyTarget = Runway.ElevationY - 0.18; // Slight 18cm recess so tarmac mesh never z-fights
        return valleyTarget + (canyonHeight - valleyTarget) * padBlend;
    }

    public FilmAtmosphereState ToAtmosphereState(double timeSeconds, float spaceBlend01 = 0f)
    {
        Vec3 sun = new Vec3(SunDirX, SunDirY, SunDirZ).Normalized();
        return SkyPreset switch
        {
            SkyAtmospherePreset.CrispDaylight => new FilmAtmosphereState(
                EnvironmentMode, sun,
                SunR: 1.00f, SunG: 0.96f, SunB: 0.86f,
                ZenithR: 0.14f, ZenithG: 0.36f, ZenithB: 0.78f,
                HorizonR: 0.62f, HorizonG: 0.78f, HorizonB: 0.94f,
                FogR: 0.60f, FogG: 0.74f, FogB: 0.88f,
                FogDensity: FogDensity,
                CloudCoverage: CloudCoverage,
                TimeSeconds: (float)timeSeconds,
                SpaceBlend01: spaceBlend01),

            SkyAtmospherePreset.SunsetCanyon => new FilmAtmosphereState(
                EnvironmentMode, sun,
                SunR: 1.00f, SunG: 0.62f, SunB: 0.28f,
                ZenithR: 0.14f, ZenithG: 0.22f, ZenithB: 0.50f,
                HorizonR: 0.96f, HorizonG: 0.54f, HorizonB: 0.30f,
                FogR: 0.78f, FogG: 0.52f, FogB: 0.38f,
                FogDensity: FogDensity * 1.15f,
                CloudCoverage: CloudCoverage,
                TimeSeconds: (float)timeSeconds,
                SpaceBlend01: spaceBlend01),

            SkyAtmospherePreset.OvercastTactical => new FilmAtmosphereState(
                EnvironmentMode, sun,
                SunR: 0.88f, SunG: 0.90f, SunB: 0.94f,
                ZenithR: 0.34f, ZenithG: 0.40f, ZenithB: 0.48f,
                HorizonR: 0.64f, HorizonG: 0.68f, HorizonB: 0.72f,
                FogR: 0.62f, FogG: 0.66f, FogB: 0.70f,
                FogDensity: FogDensity * 1.45f,
                CloudCoverage: 0.85f,
                TimeSeconds: (float)timeSeconds,
                SpaceBlend01: spaceBlend01),

            SkyAtmospherePreset.UrbanCombatDusk => new FilmAtmosphereState(
                EnvironmentMode, sun,
                SunR: 1.00f, SunG: 0.78f, SunB: 0.56f,
                ZenithR: 0.14f, ZenithG: 0.19f, ZenithB: 0.28f,
                HorizonR: 0.54f, HorizonG: 0.46f, HorizonB: 0.40f,
                FogR: 0.40f, FogG: 0.37f, FogB: 0.35f,
                FogDensity: FogDensity * 2.2f,
                CloudCoverage: 0.78f,
                TimeSeconds: (float)timeSeconds,
                SpaceBlend01: spaceBlend01),

            SkyAtmospherePreset.FoggySwampNight => new FilmAtmosphereState(
                EnvironmentMode, sun,
                SunR: 0.16f, SunG: 0.22f, SunB: 0.30f,
                ZenithR: 0.020f, ZenithG: 0.038f, ZenithB: 0.068f,
                HorizonR: 0.085f, HorizonG: 0.125f, HorizonB: 0.145f,
                FogR: 0.105f, FogG: 0.145f, FogB: 0.155f,
                FogDensity: FogDensity,
                CloudCoverage: 0.86f,
                TimeSeconds: (float)timeSeconds,
                SpaceBlend01: spaceBlend01,
                AmbientScale: 0.20f,
                FogHeightFalloff: 0.16f,
                VolumetricScatter: 0.65f),

            _ => new FilmAtmosphereState( // GoldenHourAlpine (heroic warm sunlight + crisp alpine azure zenith!)
                EnvironmentMode, sun,
                SunR: 1.00f, SunG: 0.86f, SunB: 0.62f,
                ZenithR: 0.12f, ZenithG: 0.32f, ZenithB: 0.72f,
                HorizonR: 0.88f, HorizonG: 0.74f, HorizonB: 0.58f,
                FogR: 0.74f, FogG: 0.68f, FogB: 0.64f,
                FogDensity: FogDensity,
                CloudCoverage: CloudCoverage,
                TimeSeconds: (float)timeSeconds,
                SpaceBlend01: spaceBlend01)
        };
    }

    private static double SmoothStep(double e0, double e1, double x)
    {
        double t = System.Math.Clamp((x - e0) / System.Math.Max(1e-6, e1 - e0), 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }

    private static double Hash2D(int ix, int iz)
    {
        unchecked
        {
            int n = ix * 374761393 + iz * 668265263;
            n = (n ^ (n >> 13)) * 1274126177;
            return ((n ^ (n >> 16)) & 0x7FFFFFFF) / (double)0x7FFFFFFF;
        }
    }

    private static double ValueNoise(double x, double z)
    {
        int ix = (int)System.Math.Floor(x);
        int iz = (int)System.Math.Floor(z);
        double fx = x - ix;
        double fz = z - iz;
        double ux = fx * fx * (3.0 - 2.0 * fx);
        double uz = fz * fz * (3.0 - 2.0 * fz);
        double a = Hash2D(ix, iz);
        double b = Hash2D(ix + 1, iz);
        double c = Hash2D(ix, iz + 1);
        double d = Hash2D(ix + 1, iz + 1);
        return (a + (b - a) * ux) + ((c + (d - c) * ux) - (a + (b - a) * ux)) * uz;
    }

    private static double ValueFbm(double x, double z)
    {
        double sum = 0.0, amp = 0.5;
        for (int i = 0; i < 4; i++)
        {
            sum += amp * ValueNoise(x, z);
            x *= 2.07; z *= 2.07;
            amp *= 0.5;
        }
        return sum;
    }

    private static double RidgedFbm(double x, double z)
    {
        double sum = 0.0, amp = 0.55;
        for (int i = 0; i < 5; i++)
        {
            double n = ValueNoise(x, z);
            double ridge = 1.0 - System.Math.Abs(n * 2.0 - 1.0);
            sum += amp * ridge * ridge;
            x *= 2.05; z *= 2.05;
            amp *= 0.48;
        }
        return System.Math.Clamp(sum, 0.0, 1.35);
    }
}

/// <summary>
/// Per-frame GPU atmospheric rendering parameters passed to <c>GlFilmRenderer</c>.
/// </summary>
public readonly record struct FilmAtmosphereState(
    FilmEnvironmentMode Mode,
    Vec3 SunDir,
    float SunR, float SunG, float SunB,
    float ZenithR, float ZenithG, float ZenithB,
    float HorizonR, float HorizonG, float HorizonB,
    float FogR, float FogG, float FogB,
    float FogDensity,
    float CloudCoverage,
    float TimeSeconds,
    float SpaceBlend01 = 0f,
    float AmbientScale = 1.0f,
    float FogHeightFalloff = 0.0018f,
    float VolumetricScatter = 0.0f);

/// <summary>
/// Procedurally builds high-resolution 3D GPU-ready terrain, mountain peaks, canyon walls,
/// river floor, volumetric 3D cloud decks, and a lighted military airstrip/runway directly
/// from any <see cref="LandscapeConfig"/>.
/// </summary>
public static class LandscapeGeometryGenerator
{
    public static void BuildIntoLibrary(FilmAssetLibrary library, LandscapeConfig cfg, string texturesDir)
    {
        IndustrialTextureGenerator.GenerateLandscapeTextures(texturesDir);
        library.Assets["env_terrain"] = BuildTerrainScene(cfg);
        if (cfg.Runway.Enabled)
            library.Assets["env_runway"] = BuildRunwayScene(cfg);
        library.Assets["env_clouds"] = BuildCloudDeckScene(cfg);
    }

    private static BuiltScene BuildTerrainScene(LandscapeConfig cfg)
    {
        var scene = new BuiltScene();
        scene.Materials["env_valley_scrub"] = new MaterialDef { Name = "env_valley_scrub", Color = new Color4(0.96f, 0.96f, 0.94f, 1f), Roughness = 0.92f, Metallic = 0.02f, TexturePath = "textures/env_valley_terrain.png" };
        scene.Materials["env_canyon_cliff"] = new MaterialDef { Name = "env_canyon_cliff", Color = new Color4(0.98f, 0.96f, 0.94f, 1f), Roughness = 0.88f, Metallic = 0.04f, TexturePath = "textures/env_canyon_rock.png" };
        scene.Materials["env_alpine_snow"]  = new MaterialDef { Name = "env_alpine_snow",  Color = new Color4(0.98f, 0.99f, 1.00f, 1f), Roughness = 0.62f, Metallic = 0.05f, TexturePath = "textures/env_alpine_snow.png" };
        scene.Materials["env_river_water"]  = new MaterialDef { Name = "env_river_water",  Color = new Color4(0.14f, 0.36f, 0.44f, 1f), Roughness = 0.14f, Metallic = 0.45f };

        int nx = System.Math.Max(24, cfg.GridSegmentsX);
        int nz = System.Math.Max(24, cfg.GridSegmentsZ);
        double minX = -cfg.TerrainHalfWidthX;
        double maxX =  cfg.TerrainHalfWidthX;
        double minZ =  cfg.TerrainMinZ;
        double maxZ =  cfg.TerrainMaxZ;

        var pts = new Vec3[nx + 1, nz + 1];
        for (int ix = 0; ix <= nx; ix++)
        {
            double x = minX + (maxX - minX) * (ix / (double)nx);
            for (int iz = 0; iz <= nz; iz++)
            {
                double z = minZ + (maxZ - minZ) * (iz / (double)nz);
                pts[ix, iz] = new Vec3(x, cfg.EvaluateTerrainHeight(x, z), z);
            }
        }

        const double uvScale = 1.0 / 95.0;
        for (int ix = 0; ix < nx; ix++)
        {
            for (int iz = 0; iz < nz; iz++)
            {
                Vec3 p00 = pts[ix, iz];
                Vec3 p10 = pts[ix + 1, iz];
                Vec3 p11 = pts[ix + 1, iz + 1];
                Vec3 p01 = pts[ix, iz + 1];

                double avgY = (p00.Y + p10.Y + p11.Y + p01.Y) * 0.25;
                Vec3 n1 = Vec3.Cross(p01 - p00, p10 - p00).Normalized();
                Vec3 n2 = Vec3.Cross(p01 - p10, p11 - p10).Normalized();
                if (n1.Y < 0) n1 = -n1;
                if (n2.Y < 0) n2 = -n2;

                double slope = 1.0 - System.Math.Min(n1.Y, n2.Y);
                string mat = (avgY >= cfg.SnowlineY && slope < 0.48)
                    ? "env_alpine_snow"
                    : (slope > 0.16 || avgY > 22.0)
                        ? "env_canyon_cliff"
                        : "env_valley_scrub";

                // Triplanar-style horizontal sedimentary rock-strata UV mapping on steep canyon cliffs
                // prevents vertical texture stretching on canyon walls!
                Vec2 u00, u10, u11, u01;
                if (mat == "env_canyon_cliff" && slope > 0.20)
                {
                    const double cliffU = 0.0085, cliffV = 0.020;
                    u00 = new((p00.X + p00.Z) * cliffU, p00.Y * cliffV);
                    u10 = new((p10.X + p10.Z) * cliffU, p10.Y * cliffV);
                    u11 = new((p11.X + p11.Z) * cliffU, p11.Y * cliffV);
                    u01 = new((p01.X + p01.Z) * cliffU, p01.Y * cliffV);
                }
                else
                {
                    u00 = new(p00.X * uvScale, p00.Z * uvScale);
                    u10 = new(p10.X * uvScale, p10.Z * uvScale);
                    u11 = new(p11.X * uvScale, p11.Z * uvScale);
                    u01 = new(p01.X * uvScale, p01.Z * uvScale);
                }

                AddTri(scene, p00, p01, p10, n1, u00, u01, u10, mat);
                AddTri(scene, p10, p01, p11, n2, u10, u01, u11, mat);
            }
        }

        // Glistening Canyon River Ribbon flowing down the canyon floor (Z = CanyonStartZ -> TerrainMaxZ)
        const int riverSegs = 60;
        double riverY = cfg.CanyonFloorY + 3.2;
        for (int i = 0; i < riverSegs; i++)
        {
            double z0 = cfg.CanyonStartZ + (cfg.TerrainMaxZ - cfg.CanyonStartZ) * (i / (double)riverSegs);
            double z1 = cfg.CanyonStartZ + (cfg.TerrainMaxZ - cfg.CanyonStartZ) * ((i + 1) / (double)riverSegs);
            double x0 = cfg.GetCanyonCenterX(z0);
            double x1 = cfg.GetCanyonCenterX(z1);
            double rw = cfg.CanyonHalfWidth * 0.72;
            Vec3 a = new(x0 - rw, riverY, z0), b = new(x0 + rw, riverY, z0);
            Vec3 c = new(x1 + rw, riverY, z1), d = new(x1 - rw, riverY, z1);
            AddTri(scene, a, d, b, Vec3.UnitY, new(0, 0), new(0, 1), new(1, 0), "env_river_water");
            AddTri(scene, b, d, c, Vec3.UnitY, new(1, 0), new(0, 1), new(1, 1), "env_river_water");
        }

        return scene;
    }

    private static BuiltScene BuildRunwayScene(LandscapeConfig cfg)
    {
        var r = cfg.Runway;
        var doc = new TdcadDocument();
        doc.Materials["rwy_asphalt"] = new MaterialDef { Name = "rwy_asphalt", Color = new Color4(0.96f, 0.96f, 0.98f, 1f), Roughness = 0.84f, Metallic = 0.04f, TexturePath = "textures/env_runway_asphalt.png" };
        doc.Materials["rwy_concrete"] = new MaterialDef { Name = "rwy_concrete", Color = new Color4(0.56f, 0.56f, 0.54f, 1f), Roughness = 0.88f, Metallic = 0.04f };
        doc.Materials["rwy_gunmetal"] = new MaterialDef { Name = "rwy_gunmetal", Color = new Color4(0.24f, 0.26f, 0.28f, 1f), Roughness = 0.45f, Metallic = 0.78f };
        doc.Materials["rwy_light_white"] = new MaterialDef { Name = "rwy_light_white", Color = new Color4(1.00f, 0.96f, 0.86f, 1f), Roughness = 0.14f, Emissive = 3.8f };
        doc.Materials["rwy_light_amber"] = new MaterialDef { Name = "rwy_light_amber", Color = new Color4(1.00f, 0.68f, 0.16f, 1f), Roughness = 0.14f, Emissive = 3.6f };
        doc.Materials["rwy_light_green"] = new MaterialDef { Name = "rwy_light_green", Color = new Color4(0.18f, 1.00f, 0.42f, 1f), Roughness = 0.14f, Emissive = 3.8f };
        doc.Materials["rwy_light_red"]   = new MaterialDef { Name = "rwy_light_red",   Color = new Color4(1.00f, 0.18f, 0.14f, 1f), Roughness = 0.14f, Emissive = 3.8f };

        void AddEl(GeometryElement el) => doc.Lines.Add(new DocumentLine { Element = el });

        double hw = r.Width * 0.5;
        double yTop = r.ElevationY; // Exact ground plane Y = 0.00m where Piranha landing gear tires rest!
        int strips = 18;
        double segLen = r.Length / strips;

        // Textured main runway asphalt surface tiled cleanly along length
        for (int i = 0; i < strips; i++)
        {
            double z0 = r.StartZ + i * segLen;
            double z1 = z0 + segLen;
            AddEl(new QuadElement
            {
                Material = "rwy_asphalt",
                P1 = new Vec3(r.CenterX - hw, yTop, z0),
                P2 = new Vec3(r.CenterX - hw, yTop, z1),
                P3 = new Vec3(r.CenterX + hw, yTop, z1),
                P4 = new Vec3(r.CenterX + hw, yTop, z0),
                HasExplicitUv = true,
                Uv1 = new(0, 0), Uv2 = new(0, 1), Uv3 = new(1, 1), Uv4 = new(1, 0)
            });
        }

        // Raised concrete apron / shoulder curb & blast pads at start and end of runway
        AddEl(new BoxElement { Material = "rwy_concrete", Position = new Vec3(r.CenterX, yTop - 0.12, r.StartZ + r.Length * 0.5), Size = new Vec3(r.Width + 10.0, 0.22, r.Length + 36.0) });

        // Illuminated Runway Edge Lights, Green Threshold Bars & Red End Lights!
        if (r.IncludeEdgeLights)
        {
            int count = 20;
            for (int i = 0; i <= count; i++)
            {
                double z = r.StartZ + (r.Length * i / (double)count);
                string lMat = (i == 0) ? "rwy_light_green" : (i == count) ? "rwy_light_red" : (i > count - 4) ? "rwy_light_amber" : "rwy_light_white";
                foreach (double sx in new[] { -1.0, 1.0 })
                {
                    double lx = r.CenterX + sx * (hw + 2.2);
                    AddEl(new CylElement { Material = "rwy_gunmetal", Position = new Vec3(lx, yTop + 0.16, z), Radius = 0.16, Length = 0.34, Segments = 8 });
                    AddEl(new CylElement { Material = lMat,           Position = new Vec3(lx, yTop + 0.38, z), Radius = 0.22, Length = 0.22, Segments = 10 });
                }
            }
        }

        // Approach / Departure centerline lead-out strobes beyond runway end
        if (r.IncludeApproachStrobes)
        {
            for (int s = 1; s <= 5; s++)
            {
                double z = r.StartZ + r.Length + s * 32.0;
                AddEl(new BoxElement { Material = "rwy_gunmetal",    Position = new Vec3(r.CenterX, yTop + 0.35, z), Size = new Vec3(6.5, 0.28, 0.32) });
                AddEl(new BoxElement { Material = "rwy_light_white", Position = new Vec3(r.CenterX, yTop + 0.62, z), Size = new Vec3(5.8, 0.24, 0.24) });
            }
        }

        return SceneBuilder.Build(doc);
    }

    private static BuiltScene BuildCloudDeckScene(LandscapeConfig cfg)
    {
        // Volumetric clouds are rendered smoothly via the procedural GLSL atmospheric sky shader
        // plus soft alpha-blended cumulus billboard puffs in the frame VFX pass (avoiding faceted 3D polygon silhouettes).
        return new BuiltScene();
    }

    private static void AddTri(BuiltScene s, Vec3 p0, Vec3 p1, Vec3 p2, Vec3 norm, Vec2 u0, Vec2 u1, Vec2 u2, string mat)
    {
        var tri = new RenderTriangle(p0, p1, p2, norm, u0, u1, u2, mat, "environment", 0, 1.0f, false);
        s.Triangles.Add(tri);
        s.TotalBounds.Expand(p0);
        s.TotalBounds.Expand(p1);
        s.TotalBounds.Expand(p2);
    }
}
