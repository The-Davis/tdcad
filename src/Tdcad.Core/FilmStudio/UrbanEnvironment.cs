using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Tdcad.Core.Document;
using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Math;
using Tdcad.Core.Scene;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Serializable Ground-Mode Urban Combat City configuration for TDCAD Film Studio.
/// Generates a war-torn metropolitan combat sector with cracked avenues, shadowed ambush alleys,
/// bombed-out multi-story concrete and brick buildings (exposed floor slabs, rebar, collapsed corners),
/// jersey-barrier chicanes, burnt-out civilian wrecks, streetlamps, rubble mounds, and tumbling debris props.
/// </summary>
public sealed class UrbanEnvironmentConfig
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public string Name { get; set; } = "Ironhaven Sector 7 — Urban Combat Zone";

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public SkyAtmospherePreset SkyPreset { get; set; } = SkyAtmospherePreset.UrbanCombatDusk;

    public int Seed { get; set; } = 7742;
    public double MainAvenueWidth { get; set; } = 22.0;       // X in [-11, +11]
    public double SidewalkWidth { get; set; } = 5.0;          // X in [+-11, +-16]
    public double AlleyCenterZ { get; set; } = 0.0;           // Shadowed ambush alley off West side
    public double AlleyWidth { get; set; } = 10.0;            // Z in [-5, +5]
    public double StreetMinZ { get; set; } = -85.0;
    public double StreetMaxZ { get; set; } = 240.0;
    public double CrossStreet1Z { get; set; } = 52.0;
    public double CrossStreet2Z { get; set; } = 132.0;
    public double StreetElevationY { get; set; } = 0.0;
    public float FogDensity { get; set; } = 0.00115f;

    public static UrbanEnvironmentConfig CreateIronhavenAmbushSector(int seed = 7742) => new()
    {
        Seed = seed,
        SkyPreset = SkyAtmospherePreset.UrbanCombatDusk
    };

    public void SaveToFile(string jsonPath)
    {
        string? dir = Path.GetDirectoryName(Path.GetFullPath(jsonPath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(jsonPath, JsonSerializer.Serialize(this, JsonOpts) + Environment.NewLine);
    }

    public static UrbanEnvironmentConfig LoadFromFile(string jsonPath) =>
        JsonSerializer.Deserialize<UrbanEnvironmentConfig>(File.ReadAllText(jsonPath), JsonOpts)
        ?? CreateIronhavenAmbushSector();

    public FilmAtmosphereState ToAtmosphereState(double timeSeconds)
    {
        var tmp = new LandscapeConfig
        {
            EnvironmentMode = FilmEnvironmentMode.AtmosphereGround,
            SkyPreset = SkyPreset,
            SunDirX = 0.64,
            SunDirY = 0.28,
            SunDirZ = -0.71,
            CloudCoverage = 0.80f,
            FogDensity = FogDensity
        };
        return tmp.ToAtmosphereState(timeSeconds, spaceBlend01: 0f);
    }
}

/// <summary>
/// Procedural Ground-Mode Urban Combat City &amp; Set-Piece Geometry Builder for TDCAD Film Studio.
/// Emits high-resolution textured static city meshes plus lightweight tumbling debris micro-assets
/// (flying trash paper scraps, gravel stones, brass autocannon shell casings) into a <see cref="FilmAssetLibrary"/>.
/// </summary>
public static class UrbanEnvironmentBuilder
{
    public const string CityStreetsAssetId    = "urban_city_streets";
    public const string CityBuildingsAssetId  = "urban_city_buildings";
    public const string CityPropsAssetId      = "urban_city_props";
    public const string TrashScrapAssetId     = "urban_trash_scrap";
    public const string GravelChunkAssetId    = "urban_gravel_chunk";
    public const string BrassCasingAssetId    = "urban_brass_casing";

    /// <summary>
    /// Smoldering wreck/fire world anchor points generated inside the city so the director can
    /// emit rising dark smoke columns and ember sparks from bombed-out vehicles and ruins!
    /// </summary>
    public sealed record UrbanSceneAnchors(
        IReadOnlyList<Vec3> SmolderingWreckPoints,
        IReadOnlyList<Vec3> StreetLampBulbPoints,
        string TireSkidDecalTexturePath);

    public static UrbanSceneAnchors BuildIntoLibrary(FilmAssetLibrary library, UrbanEnvironmentConfig cfg, string texturesDir)
    {
        IndustrialTextureGenerator.GenerateUrbanCombatTextures(texturesDir);
        string Tex(string file) => Path.GetFullPath(Path.Combine(texturesDir, file));

        var smolderPts = new List<Vec3>();
        var lampPts = new List<Vec3>();

        library.Assets[CityStreetsAssetId]   = BuildStreetsAndGroundScene(cfg, Tex);
        library.Assets[CityBuildingsAssetId] = BuildDerelictBuildingsScene(cfg, Tex, smolderPts);
        library.Assets[CityPropsAssetId]     = BuildCombatSetPiecesScene(cfg, Tex, smolderPts, lampPts);
        library.Assets[TrashScrapAssetId]    = BuildTrashScrapMicroAsset();
        library.Assets[GravelChunkAssetId]   = BuildGravelChunkMicroAsset();
        library.Assets[BrassCasingAssetId]   = BuildBrassCasingMicroAsset();

        return new UrbanSceneAnchors(smolderPts, lampPts, Tex("urban_tire_skid_decal.png"));
    }

    // -------------------------------------------------------------------------
    // 1. CITY STREETS, INTERSECTIONS, AMBUSH ALLEY, SIDEWALKS & URBAN GROUND
    // -------------------------------------------------------------------------
    private static BuiltScene BuildStreetsAndGroundScene(UrbanEnvironmentConfig cfg, Func<string, string> tex)
    {
        var doc = new TdcadDocument { Unit = "meters" };
        AddMat(doc, "urb_asphalt",  new Color4(0.96f, 0.96f, 0.98f, 1f), 0.86f, 0.04f, 0f, tex("urban_street_asphalt.png"));
        AddMat(doc, "urb_sidewalk", new Color4(0.95f, 0.94f, 0.92f, 1f), 0.90f, 0.03f, 0f, tex("urban_sidewalk_concrete.png"));
        AddMat(doc, "urb_rubble",   new Color4(0.94f, 0.92f, 0.90f, 1f), 0.94f, 0.02f, 0f, tex("urban_rubble_debris.png"));
        AddMat(doc, "urb_curb",     new Color4(0.54f, 0.53f, 0.50f, 1f), 0.88f, 0.04f);
        AddMat(doc, "urb_asphalt_plain", new Color4(0.20f, 0.21f, 0.22f, 1f), 0.88f, 0.04f);

        void Add(GeometryElement el) => doc.Lines.Add(new DocumentLine { Element = el });

        double hw = cfg.MainAvenueWidth * 0.5; // 11.0m
        double sw = cfg.SidewalkWidth;         // 5.0m
        double y0 = cfg.StreetElevationY;

        // Wide city ground apron underneath entire combat district (prevents horizon void!)
        Add(new QuadElement
        {
            Material = "urb_rubble",
            P1 = new Vec3(-320, y0 - 0.14, -220),
            P2 = new Vec3(-320, y0 - 0.14,  380),
            P3 = new Vec3( 320, y0 - 0.14,  380),
            P4 = new Vec3( 320, y0 - 0.14, -220),
            HasExplicitUv = true,
            Uv1 = new(0, 0), Uv2 = new(0, 32), Uv3 = new(32, 32), Uv4 = new(32, 0)
        });

        // Main North-South Avenue tiled asphalt (Z = StreetMinZ .. StreetMaxZ)
        const double tileLen = 22.0;
        for (double z = cfg.StreetMinZ; z < cfg.StreetMaxZ; z += tileLen)
        {
            double z1 = System.Math.Min(z + tileLen, cfg.StreetMaxZ);
            double v1 = (z1 - z) / tileLen;
            Add(new QuadElement
            {
                Material = "urb_asphalt",
                P1 = new Vec3(-hw, y0, z),
                P2 = new Vec3(-hw, y0, z1),
                P3 = new Vec3( hw, y0, z1),
                P4 = new Vec3( hw, y0, z),
                HasExplicitUv = true,
                Uv1 = new(0, 0), Uv2 = new(0, v1), Uv3 = new(1, v1), Uv4 = new(1, 0)
            });
        }

        // Cross Streets 1 & 2 running East-West (X = -140 .. +140, slightly below main avenue at intersection center)
        foreach (double cz in new[] { cfg.CrossStreet1Z, cfg.CrossStreet2Z })
        {
            const double chw = 9.5;
            // West branch & East branch
            foreach (var (xA, xB) in new[] { (-140.0, -hw), (hw, 140.0) })
            {
                double len = xB - xA;
                double tiles = len / 20.0;
                Add(new QuadElement
                {
                    Material = "urb_asphalt",
                    P1 = new Vec3(xA, y0 - 0.01, cz - chw),
                    P2 = new Vec3(xB, y0 - 0.01, cz - chw),
                    P3 = new Vec3(xB, y0 - 0.01, cz + chw),
                    P4 = new Vec3(xA, y0 - 0.01, cz + chw),
                    HasExplicitUv = true,
                    Uv1 = new(0, 0), Uv2 = new(0, tiles), Uv3 = new(1, tiles), Uv4 = new(1, 0)
                });
            }

            // Intersection dark asphalt patch + worn white crosswalk bars!
            Add(new QuadElement
            {
                Material = "urb_asphalt_plain",
                P1 = new Vec3(-hw, y0 + 0.008, cz - chw),
                P2 = new Vec3(-hw, y0 + 0.008, cz + chw),
                P3 = new Vec3( hw, y0 + 0.008, cz + chw),
                P4 = new Vec3( hw, y0 + 0.008, cz - chw)
            });
            for (int stripe = -4; stripe <= 4; stripe++)
            {
                double sx = stripe * 2.1;
                foreach (double zOff in new[] { -chw - 1.8, chw + 1.8 })
                {
                    Add(new BoxElement
                    {
                        Material = "urb_curb",
                        Position = new Vec3(sx, y0 + 0.012, cz + zOff),
                        Size = new Vec3(0.85, 0.015, 2.4)
                    });
                }
            }
        }

        // Shadowed Ambush Alleyway off the West side of Main Street (X = -38 .. -11, Z = -5 .. +5)
        double alleyHalf = cfg.AlleyWidth * 0.5;
        Add(new QuadElement
        {
            Material = "urb_rubble",
            P1 = new Vec3(-42.0, y0 - 0.005, cfg.AlleyCenterZ - alleyHalf),
            P2 = new Vec3(-hw,   y0 - 0.005, cfg.AlleyCenterZ - alleyHalf),
            P3 = new Vec3(-hw,   y0 - 0.005, cfg.AlleyCenterZ + alleyHalf),
            P4 = new Vec3(-42.0, y0 - 0.005, cfg.AlleyCenterZ + alleyHalf),
            HasExplicitUv = true,
            Uv1 = new(0, 0), Uv2 = new(0, 3.2), Uv3 = new(1.2, 3.2), Uv4 = new(1.2, 0)
        });

        // Raised Sidewalk Blocks & Curbs flanking Main Street (leaving openings for the Alley & Cross Streets!)
        var westSegments = new (double Z0, double Z1)[]
        {
            (cfg.StreetMinZ, cfg.AlleyCenterZ - alleyHalf),
            (cfg.AlleyCenterZ + alleyHalf, cfg.CrossStreet1Z - 9.5),
            (cfg.CrossStreet1Z + 9.5, cfg.CrossStreet2Z - 9.5),
            (cfg.CrossStreet2Z + 9.5, cfg.StreetMaxZ)
        };
        var eastSegments = new (double Z0, double Z1)[]
        {
            (cfg.StreetMinZ, cfg.CrossStreet1Z - 9.5),
            (cfg.CrossStreet1Z + 9.5, cfg.CrossStreet2Z - 9.5),
            (cfg.CrossStreet2Z + 9.5, cfg.StreetMaxZ)
        };

        void EmitSidewalkSpan(double xInner, double xOuter, double z0, double z1)
        {
            double len = z1 - z0;
            if (len < 1.0) return;
            double cx = (xInner + xOuter) * 0.5;
            double cz = (z0 + z1) * 0.5;
            double w = System.Math.Abs(xOuter - xInner);
            // Curb lip & concrete body
            Add(new BoxElement { Material = "urb_curb", Position = new Vec3(cx, y0 + 0.09, cz), Size = new Vec3(w, 0.18, len) });
            // Textured paving top slab
            double xMin = System.Math.Min(xInner, xOuter);
            double xMax = System.Math.Max(xInner, xOuter);
            Add(new QuadElement
            {
                Material = "urb_sidewalk",
                P1 = new Vec3(xMin, y0 + 0.185, z0),
                P2 = new Vec3(xMin, y0 + 0.185, z1),
                P3 = new Vec3(xMax, y0 + 0.185, z1),
                P4 = new Vec3(xMax, y0 + 0.185, z0),
                HasExplicitUv = true,
                Uv1 = new(0, 0), Uv2 = new(0, len / 6.0), Uv3 = new(w / 6.0, len / 6.0), Uv4 = new(w / 6.0, 0)
            });
        }

        foreach (var (z0, z1) in westSegments) EmitSidewalkSpan(-hw - sw, -hw, z0, z1);
        foreach (var (z0, z1) in eastSegments) EmitSidewalkSpan(hw, hw + sw, z0, z1);

        // Alley apron ramp so Partisan drives smoothly out of alley onto street with zero curb snag!
        Add(new BoxElement
        {
            Material = "urb_asphalt_plain",
            Position = new Vec3(-hw - 0.4, y0 + 0.005, cfg.AlleyCenterZ),
            Size = new Vec3(1.8, 0.02, cfg.AlleyWidth - 0.6)
        });

        return SceneBuilder.Build(doc);
    }

    // -------------------------------------------------------------------------
    // 2. BOMBED-OUT & DERELICT MULTI-STORY URBAN BUILDINGS + SKYLINE
    // -------------------------------------------------------------------------
    private static BuiltScene BuildDerelictBuildingsScene(
        UrbanEnvironmentConfig cfg, Func<string, string> tex, List<Vec3> smolderPts)
    {
        var doc = new TdcadDocument { Unit = "meters" };
        AddMat(doc, "bld_concrete", new Color4(0.95f, 0.94f, 0.92f, 1f), 0.88f, 0.04f, 0f, tex("urban_building_concrete.png"));
        AddMat(doc, "bld_brick",    new Color4(0.95f, 0.92f, 0.88f, 1f), 0.90f, 0.03f, 0f, tex("urban_building_brick.png"));
        AddMat(doc, "bld_rubble",   new Color4(0.94f, 0.92f, 0.88f, 1f), 0.95f, 0.02f, 0f, tex("urban_rubble_debris.png"));
        AddMat(doc, "bld_slab",     new Color4(0.46f, 0.45f, 0.43f, 1f), 0.90f, 0.05f);
        AddMat(doc, "bld_charred",  new Color4(0.18f, 0.17f, 0.17f, 1f), 0.92f, 0.10f);
        AddMat(doc, "bld_rebar",    new Color4(0.32f, 0.24f, 0.20f, 1f), 0.56f, 0.72f);

        void Add(GeometryElement el) => doc.Lines.Add(new DocumentLine { Element = el });
        var rng = new Random(cfg.Seed ^ 0x2F41A8C3);

        // Helper: emits a textured multi-story building with optional bombed-out corner/roof collapse,
        // exposed interior floor slabs, angled steel rebar rods, parapet ledges, and cascading rubble pile!
        void EmitBuilding(double cx, double cz, double sx, double sz, int floors, bool isBrick, bool bombedOut, int blastCornerSignX = 1)
        {
            double floorH = 3.9;
            double totalH = floors * floorH;
            string wallMat = isBrick ? "bld_brick" : "bld_concrete";
            double x0 = cx - sx * 0.5, x1 = cx + sx * 0.5;
            double z0 = cz - sz * 0.5, z1 = cz + sz * 0.5;
            double uSpanX = System.Math.Max(1.0, System.Math.Round(sx / 8.0));
            double uSpanZ = System.Math.Max(1.0, System.Math.Round(sz / 8.0));

            if (!bombedOut)
            {
                // Intact (derelict, blown-window) multi-story block with UV-mapped facades & concrete roof parapet
                EmitTexturedWall(x0, z0, x1, z0, 0, totalH, uSpanX, floors, wallMat); // South
                EmitTexturedWall(x1, z1, x0, z1, 0, totalH, uSpanX, floors, wallMat); // North
                EmitTexturedWall(x1, z0, x1, z1, 0, totalH, uSpanZ, floors, wallMat); // East
                EmitTexturedWall(x0, z1, x0, z0, 0, totalH, uSpanZ, floors, wallMat); // West

                // Roof slab + parapet walls + rooftop HVAC / elevator penthouse
                Add(new BoxElement { Material = "bld_slab", Position = new Vec3(cx, totalH - 0.25, cz), Size = new Vec3(sx, 0.5, sz) });
                Add(new BoxElement { Material = "bld_slab", Position = new Vec3(cx, totalH + 0.55, z0 + 0.3), Size = new Vec3(sx, 1.1, 0.6) });
                Add(new BoxElement { Material = "bld_slab", Position = new Vec3(cx, totalH + 0.55, z1 - 0.3), Size = new Vec3(sx, 1.1, 0.6) });
                Add(new BoxElement { Material = "bld_slab", Position = new Vec3(x0 + 0.3, totalH + 0.55, cz), Size = new Vec3(0.6, 1.1, sz) });
                Add(new BoxElement { Material = "bld_slab", Position = new Vec3(x1 - 0.3, totalH + 0.55, cz), Size = new Vec3(0.6, 1.1, sz) });
                Add(new BoxElement { Material = "bld_charred", Position = new Vec3(cx + sx * 0.16, totalH + 1.4, cz - sz * 0.15), Size = new Vec3(3.8, 2.4, 3.2) });
            }
            else
            {
                // BOMBED-OUT RUIN: Lower intact floors + upper sheared-off floors exposing floor slabs, pillars & rebar!
                int intactFloors = System.Math.Max(1, floors - 2);
                double intactH = intactFloors * floorH;

                // Lower intact shell
                EmitTexturedWall(x0, z0, x1, z0, 0, intactH, uSpanX, intactFloors, wallMat);
                EmitTexturedWall(x1, z1, x0, z1, 0, intactH, uSpanX, intactFloors, wallMat);
                EmitTexturedWall(x1, z0, x1, z1, 0, intactH, uSpanZ, intactFloors, wallMat);
                EmitTexturedWall(x0, z1, x0, z0, 0, intactH, uSpanZ, intactFloors, wallMat);

                // Exposed intermediate floor slabs + structural support columns + darkened interior core
                for (int f = intactFloors; f <= floors; f++)
                {
                    double fy = f * floorH;
                    double frac = 1.0 - (f - intactFloors) * 0.24;
                    double slabW = sx * frac;
                    double slabD = sz * (0.68 + 0.20 * frac);
                    double shiftX = -blastCornerSignX * (sx - slabW) * 0.46;
                    double slabCenterX = cx + shiftX;
                    double slabCenterZ = cz - (sz - slabD) * 0.35;
                    Add(new BoxElement
                    {
                        Material = f == floors ? "bld_charred" : "bld_slab",
                        Position = new Vec3(slabCenterX, fy, slabCenterZ),
                        Size = new Vec3(slabW, 0.42, slabD)
                    });

                    // Concrete support columns & shattered interior shear-wall stub tying each exposed slab downward
                    if (f > intactFloors)
                    {
                        double colMidY = fy - floorH * 0.5;
                        foreach (double cSignZ in new[] { -0.40, 0.40 })
                        {
                            Add(new BoxElement
                            {
                                Material = "bld_slab",
                                Position = new Vec3(slabCenterX + blastCornerSignX * (slabW * 0.42), colMidY, slabCenterZ + cSignZ * slabD),
                                Size = new Vec3(0.68, floorH, 0.68)
                            });
                        }
                        Add(new BoxElement
                        {
                            Material = "bld_charred",
                            Position = new Vec3(slabCenterX - blastCornerSignX * (slabW * 0.12), colMidY, slabCenterZ),
                            Size = new Vec3(slabW * 0.52, floorH, 0.46)
                        });
                    }

                    // Exposed steel rebar rods jutting out from sheared concrete slab edge!
                    double edgeX = slabCenterX + blastCornerSignX * (slabW * 0.5);
                    for (int rb = 0; rb < 4; rb++)
                    {
                        double rz = slabCenterZ - slabD * 0.35 + rb * (slabD * 0.22);
                        Add(new CylElement
                        {
                            Material = "bld_rebar",
                            Position = new Vec3(edgeX + blastCornerSignX * 0.65, fy + 0.05, rz),
                            RotationDeg = new Vec3(0, 0, 90 + (rb % 2 == 0 ? 12 : -14)),
                            Radius = 0.06,
                            Length = 1.55,
                            Segments = 6
                        });
                    }
                }

                // Remaining tall jagged half-walls framing the blast crater!
                double backX = blastCornerSignX > 0 ? x0 : x1;
                double midX = cx - blastCornerSignX * sx * 0.14;
                EmitTexturedWall(backX, z0, backX, z1, intactH, totalH, uSpanZ, floors - intactFloors, wallMat);
                EmitTexturedWall(x0, z0, midX, z0, intactH, totalH, uSpanX * 0.55, floors - intactFloors, wallMat);

                // Exposed structural concrete columns standing in the blown-out corner
                double colX = blastCornerSignX > 0 ? x1 - 0.5 : x0 + 0.5;
                Add(new BoxElement { Material = "bld_slab", Position = new Vec3(colX, (intactH + totalH * 0.85) * 0.5, z1 - 0.5), Size = new Vec3(0.75, totalH * 0.85 - intactH, 0.75) });
                Add(new BoxElement { Material = "bld_charred", Position = new Vec3(cx, intactH + 1.8, cz), Size = new Vec3(sx * 0.48, 3.6, 0.55) });

                // Cascading jagged rubble mound spilling out at the blasted street-facing corner!
                double rubX = cx + blastCornerSignX * (sx * 0.46 + 1.1);
                double rubZ = cz + sz * 0.25;
                EmitRubbleMound(Add, "bld_rubble", rubX, rubZ, 3.8, 2.1);
                Add(new BoxElement
                {
                    Material = "bld_slab",
                    Position = new Vec3(rubX + blastCornerSignX * 0.8, 0.55, rubZ - 0.9),
                    RotationDeg = new Vec3(14, 28, -22),
                    Size = new Vec3(2.8, 0.38, 2.2)
                });
                if (rng.NextDouble() < 0.55)
                    smolderPts.Add(new Vec3(rubX, 2.2, rubZ));
            }
        }

        void EmitTexturedWall(double ax, double az, double bx, double bz, double yBot, double yTop, double uTiles, double vTiles, string mat)
        {
            Add(new QuadElement
            {
                Material = mat,
                P1 = new Vec3(ax, yBot, az),
                P2 = new Vec3(bx, yBot, bz),
                P3 = new Vec3(bx, yTop, bz),
                P4 = new Vec3(ax, yTop, az),
                HasExplicitUv = true,
                Uv1 = new(0, 0), Uv2 = new(uTiles, 0), Uv3 = new(uTiles, vTiles), Uv4 = new(0, vTiles)
            });
        }

        // --- WEST SIDE OF MAIN AVENUE (Framing the Ambush Alley at Z = -5..+5!) ---
        // South Alley Wall Building (Brick factory tenement, 4 floors, Z = -28 .. -5.2)
        EmitBuilding(cx: -27.5, cz: -16.6, sx: 23.0, sz: 22.8, floors: 4, isBrick: true,  bombedOut: false);
        // North Alley Wall Building (Bombed-out concrete office block, 5 floors, Z = +5.2 .. +38.0)
        EmitBuilding(cx: -27.5, cz:  22.0, sx: 23.0, sz: 33.0, floors: 5, isBrick: false, bombedOut: true, blastCornerSignX: +1);
        // Overhead cracked concrete pedestrian skybridge spanning the Ambush Alley (casts moody alley shadows!)
        Add(new BoxElement { Material = "bld_slab", Position = new Vec3(-19.5, 7.6, 0.0), Size = new Vec3(4.6, 1.35, 11.4) });
        Add(new BoxElement { Material = "bld_charred", Position = new Vec3(-19.5, 8.7, 0.0), Size = new Vec3(4.2, 0.95, 10.6) });
        // Rear alley back-wall ruin closing off the alley vista behind the Partisan at X = -39.5
        EmitBuilding(cx: -47.0, cz: 0.0, sx: 14.0, sz: 26.0, floors: 4, isBrick: true, bombedOut: true, blastCornerSignX: +1);

        // West side south of alley & north of Cross Street 1
        EmitBuilding(cx: -28.0, cz: -52.0, sx: 24.0, sz: 34.0, floors: 6, isBrick: false, bombedOut: true, blastCornerSignX: +1);
        EmitBuilding(cx: -28.0, cz:  82.0, sx: 24.0, sz: 34.0, floors: 6, isBrick: false, bombedOut: true, blastCornerSignX: +1);
        EmitBuilding(cx: -28.0, cz: 112.0, sx: 24.0, sz: 18.0, floors: 4, isBrick: true,  bombedOut: false);
        EmitBuilding(cx: -29.0, cz: 164.0, sx: 26.0, sz: 38.0, floors: 7, isBrick: false, bombedOut: true, blastCornerSignX: +1);
        EmitBuilding(cx: -28.0, cz: 208.0, sx: 24.0, sz: 34.0, floors: 5, isBrick: true,  bombedOut: false);

        // --- EAST SIDE OF MAIN AVENUE (Directly across from the Alley & along the Combat Run!) ---
        EmitBuilding(cx:  28.0, cz: -46.0, sx: 24.0, sz: 32.0, floors: 5, isBrick: false, bombedOut: false);
        EmitBuilding(cx:  28.0, cz:  -6.0, sx: 24.0, sz: 36.0, floors: 6, isBrick: false, bombedOut: true, blastCornerSignX: -1);
        EmitBuilding(cx:  28.0, cz:  26.0, sx: 24.0, sz: 24.0, floors: 4, isBrick: true,  bombedOut: true, blastCornerSignX: -1);
        EmitBuilding(cx:  28.0, cz:  80.0, sx: 24.0, sz: 32.0, floors: 5, isBrick: true,  bombedOut: true, blastCornerSignX: -1);
        EmitBuilding(cx:  28.0, cz: 109.0, sx: 24.0, sz: 20.0, floors: 7, isBrick: false, bombedOut: false);
        EmitBuilding(cx:  29.0, cz: 162.0, sx: 26.0, sz: 36.0, floors: 6, isBrick: false, bombedOut: true, blastCornerSignX: -1);
        EmitBuilding(cx:  28.0, cz: 206.0, sx: 24.0, sz: 34.0, floors: 5, isBrick: false, bombedOut: false);

        // --- OUTER SKYLINE TOWERS (Dramatic war-torn silhouette framing the Piranha overhead!) ---
        (double X, double Z, double Sx, double Sz, int Fl, bool Brick, bool Bombed)[] skyline =
        [
            (-70, -40, 28, 30, 8, false, true),
            (-72,  22, 30, 28, 10, false, true),
            (-68,  86, 26, 32, 9, false, false),
            (-74, 154, 30, 34, 11, false, true),
            (-70, 215, 28, 30, 8, true,  true),
            ( 70, -35, 28, 32, 9, false, false),
            ( 72,  28, 30, 28, 11, false, true),
            ( 68,  92, 28, 30, 8, true,  true),
            ( 74, 158, 32, 34, 10, false, true),
            ( 70, 220, 28, 30, 9, false, false),
            (-18, 252, 30, 24, 12, false, true),
            ( 22, 256, 32, 24, 10, false, true),
            (-115, 70, 34, 42, 13, false, true),
            ( 118, 95, 34, 42, 12, false, true)
        ];
        foreach (var b in skyline)
            EmitBuilding(b.X, b.Z, b.Sx, b.Sz, b.Fl, b.Brick, b.Bombed, b.X < 0 ? +1 : -1);

        return SceneBuilder.Build(doc);
    }

    // -------------------------------------------------------------------------
    // 3. URBAN COMBAT SET PIECES (BARRIERS, WRECKS, STREETLAMPS, CRATES, RUBBLE)
    // -------------------------------------------------------------------------
    private static BuiltScene BuildCombatSetPiecesScene(
        UrbanEnvironmentConfig cfg, Func<string, string> tex, List<Vec3> smolderPts, List<Vec3> lampPts)
    {
        var doc = new TdcadDocument { Unit = "meters" };
        AddMat(doc, "prop_concrete", new Color4(0.62f, 0.61f, 0.58f, 1f), 0.88f, 0.05f, 0f, tex("urban_sidewalk_concrete.png"));
        AddMat(doc, "prop_rubble",   new Color4(0.92f, 0.90f, 0.86f, 1f), 0.94f, 0.02f, 0f, tex("urban_rubble_debris.png"));
        AddMat(doc, "prop_hazard",   new Color4(0.84f, 0.52f, 0.10f, 1f), 0.52f, 0.14f);
        AddMat(doc, "prop_rust",     new Color4(0.32f, 0.21f, 0.16f, 1f), 0.84f, 0.36f);
        AddMat(doc, "prop_charred",  new Color4(0.14f, 0.15f, 0.16f, 1f), 0.86f, 0.28f);
        AddMat(doc, "prop_steel",    new Color4(0.30f, 0.33f, 0.36f, 1f), 0.44f, 0.78f);
        AddMat(doc, "prop_crate",    new Color4(0.36f, 0.38f, 0.30f, 1f), 0.78f, 0.12f);
        AddMat(doc, "prop_lamp_lit", new Color4(1.00f, 0.72f, 0.32f, 1f), 0.14f, 0.05f, 4.2f);
        AddMat(doc, "prop_ember",    new Color4(1.00f, 0.32f, 0.08f, 1f), 0.20f, 0.05f, 2.8f);

        void Add(GeometryElement el) => doc.Lines.Add(new DocumentLine { Element = el });

        // Jersey Barrier helper (classic sloped concrete highway combat barrier)
        void EmitJerseyBarrier(double x, double z, double yawDeg)
        {
            double rad = yawDeg * System.Math.PI / 180.0;
            // Base foot + upper tapered stem + hazard paint stripe
            Add(new BoxElement { Material = "prop_concrete", Position = new Vec3(x, 0.22, z), RotationDeg = new Vec3(0, yawDeg, 0), Size = new Vec3(0.74, 0.44, 3.2) });
            Add(new BoxElement { Material = "prop_concrete", Position = new Vec3(x, 0.68, z), RotationDeg = new Vec3(0, yawDeg, 0), Size = new Vec3(0.38, 0.56, 3.15) });
            Add(new BoxElement { Material = "prop_hazard",   Position = new Vec3(x, 0.94, z), RotationDeg = new Vec3(0, yawDeg, 0), Size = new Vec3(0.40, 0.12, 1.1) });
            _ = rad;
        }

        // Burnt-Out Wrecked Sedan helper (charred shell, tilted hood, missing glass, collapsed wheels)
        void EmitWreckedCar(double x, double z, double yawDeg, bool smoldering)
        {
            Add(new BoxElement { Material = "prop_charred", Position = new Vec3(x, 0.56, z), RotationDeg = new Vec3(0, yawDeg, 3), Size = new Vec3(1.88, 0.72, 4.45) });
            Add(new BoxElement { Material = "prop_rust",    Position = new Vec3(x, 1.14, z - 0.15), RotationDeg = new Vec3(0, yawDeg, 3), Size = new Vec3(1.56, 0.54, 2.10) });
            Add(new BoxElement { Material = "prop_steel",   Position = new Vec3(x, 0.94, z + 1.3), RotationDeg = new Vec3(-12, yawDeg, 0), Size = new Vec3(1.65, 0.10, 1.25) });
            if (smoldering)
            {
                Add(new BoxElement { Material = "prop_ember", Position = new Vec3(x, 0.85, z + 1.1), Size = new Vec3(0.75, 0.22, 0.75) });
                smolderPts.Add(new Vec3(x, 1.25, z + 1.1));
            }
        }

        // Streetlamp helper (tall steel pole with curved arm, optionally bent or flickering warm sodium lamp!)
        void EmitStreetLamp(double x, double z, double faceSignX, bool lit, double bendDeg = 0)
        {
            Add(new CylElement { Material = "prop_steel", Position = new Vec3(x, 4.2, z), RotationDeg = new Vec3(0, 0, bendDeg), Radius = 0.12, Length = 8.4, Segments = 8 });
            double armX = x + faceSignX * 1.45;
            double armY = 8.2 - System.Math.Abs(bendDeg) * 0.06;
            Add(new BoxElement { Material = "prop_steel", Position = new Vec3(armX, armY, z), Size = new Vec3(2.9, 0.14, 0.16) });
            Add(new BoxElement { Material = lit ? "prop_lamp_lit" : "prop_charred", Position = new Vec3(x + faceSignX * 2.55, armY - 0.14, z), Size = new Vec3(0.72, 0.14, 0.34) });
            if (lit)
                lampPts.Add(new Vec3(x + faceSignX * 2.55, armY - 0.35, z));
        }

        // Alleyway set pieces (dumpster, steel barrels, wooden crates & rubble framing the ambush!)
        Add(new BoxElement { Material = "prop_rust",  Position = new Vec3(-24.0, 0.82, -3.6), RotationDeg = new Vec3(0, 6, 0), Size = new Vec3(2.4, 1.55, 1.65) });
        Add(new BoxElement { Material = "prop_crate", Position = new Vec3(-15.8, 0.55,  3.7), RotationDeg = new Vec3(0, -14, 0), Size = new Vec3(1.3, 1.1, 1.2) });
        Add(new CylElement { Material = "prop_rust",  Position = new Vec3(-14.2, 0.48,  3.9), Radius = 0.32, Length = 0.96, Segments = 10 });
        Add(new CylElement { Material = "prop_steel", Position = new Vec3(-13.4, 0.34, -4.0), RotationDeg = new Vec3(0, 22, 90), Radius = 0.32, Length = 0.96, Segments = 10 });
        EmitRubbleMound(Add, "prop_rubble", -27.0, 3.6, 2.2, 1.1);

        // Tactical Chicanes & Combat Barricades along Main Street (giving the Partisan exciting turns to weave through!)
        // Chicane A (East lane blocked at Z = 26..34 -> forces Partisan to carve sharp LEFT toward West lane X = -4.5!)
        EmitJerseyBarrier( 6.2, 26.5, -20);
        EmitJerseyBarrier( 4.0, 30.2, -14);
        EmitJerseyBarrier( 2.8, 34.0,   6);
        EmitWreckedCar( 7.6, 31.5, 14, smoldering: true);

        // Chicane B (West lane blocked at Z = 56..65 -> forces Partisan to whip sharp RIGHT across intersection to East lane X = +4.6!)
        EmitJerseyBarrier(-6.2, 57.5,  22);
        EmitJerseyBarrier(-3.6, 61.2,  12);
        EmitWreckedCar(-7.2, 62.5, -24, smoldering: true);
        Add(new BoxElement { Material = "prop_crate", Position = new Vec3(-8.5, 0.72, 55.0), RotationDeg = new Vec3(0, 18, 0), Size = new Vec3(2.2, 1.4, 1.6) });

        // Fire-Position Cover & Barricade North of Stop Zone (Z = 98..112)
        EmitJerseyBarrier( 7.8, 100.0, -28);
        EmitJerseyBarrier(-7.8, 102.0,  24);
        EmitWreckedCar( 8.2, 114.0, 35, smoldering: false);
        EmitWreckedCar(-8.0, -16.0, -12, smoldering: false);

        // Derelict Shipping Container angled on the Cross Street 1 West apron
        Add(new BoxElement { Material = "prop_rust", Position = new Vec3(-22.0, 1.35, 51.0), RotationDeg = new Vec3(0, 18, 0), Size = new Vec3(6.2, 2.7, 2.5) });
        // Rubble mounds along curbs
        foreach (var (rx, rz, rad) in new[] { (-11.4, 14.5, 2.2), (11.2, 8.0, 2.5), (11.4, 42.0, 2.3), (-11.2, 74.0, 2.6), (11.0, 88.0, 2.1), (-11.4, 108.0, 2.4) })
        {
            EmitRubbleMound(Add, "prop_rubble", rx, rz, rad, rad * 0.56);
        }

        // Streetlamps lining both sidewalks every 26m (some lit amber, some knocked out / bent!)
        double[] lampZs = [-38, -12, 14, 38, 66, 92, 116, 148, 178];
        for (int i = 0; i < lampZs.Length; i++)
        {
            double lz = lampZs[i];
            EmitStreetLamp(-11.8, lz, +1.0, lit: (i % 3 == 0), bendDeg: (i == 2 || i == 6) ? -14 : 0);
            EmitStreetLamp( 11.8, lz + 9.0, -1.0, lit: (i % 3 == 1), bendDeg: (i == 3) ? 18 : 0);
        }

        return SceneBuilder.Build(doc);
    }

    // -------------------------------------------------------------------------
    // 4. TUMBLING 3D MICRO-DEBRIS ASSETS (TRASH, GRAVEL, BRASS SHELL CASINGS)
    // -------------------------------------------------------------------------
    private static BuiltScene BuildTrashScrapMicroAsset()
    {
        var doc = new TdcadDocument { Unit = "meters" };
        AddMat(doc, "trash_paper", new Color4(0.76f, 0.72f, 0.64f, 1f), 0.92f, 0.02f);
        // Slightly folded / crumpled newspaper/cardboard sheet so it catches light while tumbling!
        doc.Lines.Add(new DocumentLine
        {
            Element = new QuadElement
            {
                Material = "trash_paper",
                P1 = new Vec3(-0.24, -0.02, -0.18),
                P2 = new Vec3( 0.02,  0.04, -0.19),
                P3 = new Vec3( 0.03,  0.05,  0.17),
                P4 = new Vec3(-0.22, -0.01,  0.18)
            }
        });
        doc.Lines.Add(new DocumentLine
        {
            Element = new QuadElement
            {
                Material = "trash_paper",
                P1 = new Vec3( 0.02,  0.04, -0.19),
                P2 = new Vec3( 0.25, -0.03, -0.16),
                P3 = new Vec3( 0.23, -0.02,  0.19),
                P4 = new Vec3( 0.03,  0.05,  0.17)
            }
        });
        return SceneBuilder.Build(doc);
    }

    private static BuiltScene BuildGravelChunkMicroAsset()
    {
        var doc = new TdcadDocument { Unit = "meters" };
        AddMat(doc, "gravel_rock", new Color4(0.42f, 0.40f, 0.37f, 1f), 0.94f, 0.04f);
        doc.Lines.Add(new DocumentLine
        {
            Element = new BoxElement
            {
                Material = "gravel_rock",
                Position = Vec3.Zero,
                RotationDeg = new Vec3(18, 32, 12),
                Size = new Vec3(0.14, 0.09, 0.12)
            }
        });
        return SceneBuilder.Build(doc);
    }

    private static BuiltScene BuildBrassCasingMicroAsset()
    {
        var doc = new TdcadDocument { Unit = "meters" };
        AddMat(doc, "brass_casing", new Color4(0.92f, 0.72f, 0.26f, 1f), 0.22f, 0.94f, 0.35f);
        doc.Lines.Add(new DocumentLine
        {
            Element = new CylElement
            {
                Material = "brass_casing",
                Position = Vec3.Zero,
                RotationDeg = new Vec3(90, 0, 0),
                Radius = 0.026,
                Length = 0.19,
                Segments = 8
            }
        });
        return SceneBuilder.Build(doc);
    }

    private static void EmitRubbleMound(Action<GeometryElement> add, string mat, double cx, double cz, double radius, double height)
    {
        const int segs = 8;
        Vec3 apex = new(cx + radius * 0.08, height, cz - radius * 0.06);
        var ring = new Vec3[segs];
        for (int i = 0; i < segs; i++)
        {
            double ang = i * (2.0 * System.Math.PI / segs);
            double r = radius * (0.82 + 0.26 * ((i * 37) % 5) / 4.0);
            ring[i] = new Vec3(cx + System.Math.Cos(ang) * r, 0.0, cz + System.Math.Sin(ang) * r);
        }
        for (int i = 0; i < segs; i++)
        {
            Vec3 a = ring[i];
            Vec3 b = ring[(i + 1) % segs];
            add(new TriElement
            {
                Material = mat,
                P1 = a, P2 = apex, P3 = b,
                HasExplicitUv = true,
                Uv1 = new(0, 0), Uv2 = new(0.5, 1.0), Uv3 = new(1.0, 0)
            });
        }
    }

    private static void AddMat(TdcadDocument doc, string name, Color4 col, float rough, float metal, float emissive = 0f, string? tex = null)
    {
        doc.Materials[name] = new MaterialDef { Name = name, Color = col, Roughness = rough, Metallic = metal, Emissive = emissive, TexturePath = tex };
    }
}
