using Tdcad.Core.Document;
using Tdcad.Core.Math;

namespace Tdcad.Core.Modes;

public enum StarshipArchetype
{
    WedgeDestroyer,       // Terraced triangular dreadnought / Star Destroyer silhouette
    NavalFrigate,         // Armored spine warship with split prow & broadside decks
    HammerheadCorvette,   // Tactical corvette / blockade runner with flared bow
    CarrierHangarShip,    // Twin-hull / armored flight-deck carrier with massive hangar bay
    SaucerExplorer,       // Primary saucer disc + neck + engineering hull + twin warp nacelles
    RotatingRingStation,  // Orbital centrifuge station with central spire, spokes & habitat ring
    MonCalOrganicCruiser, // Smooth blistered organic Mon Calamari style bio-cruiser
    CovenantBioCruiser    // Sweeping arched teardrop Covenant-style organic warship
}

public sealed class StarshipHullSpec
{
    public string Name { get; set; } = "starship_frigate";
    public StarshipArchetype Archetype { get; set; } = StarshipArchetype.NavalFrigate;

    public double Length { get; set; } = 90.0;        // Z length (m)
    public double BeamWidth { get; set; } = 32.0;     // X beam width (m)
    public double HullHeight { get; set; } = 15.0;    // Y hull height (m)
    public int DeckCount { get; set; } = 4;           // Multi-deck interior floors (3.0m pitch)
    public double DeckHeight { get; set; } = 3.0;     // Standard 3.0m deck spacing

    // Hangar Bay dimensions (embedded inside hull for Cross-Mode Aircraft/Mech/Vehicle docking!)
    public bool IncludeHangarBay { get; set; } = true;
    public double HangarWidth { get; set; } = 18.0;
    public double HangarHeight { get; set; } = 9.0;
    public double HangarLength { get; set; } = 24.0;

    // Multi-deck interior & detail options
    public bool IncludeMultiDeckInterior { get; set; } = true;
    public bool IncludeLitWindows { get; set; } = true;
    public bool IncludeBridgeSuperstructure { get; set; } = true;
    public bool IncludeEngineCluster { get; set; } = true;
    public bool PackageOuterHullAsSubmodel { get; set; } = false;

    public string HullMaterial { get; set; } = "armor_white";
    public string DarkMaterial { get; set; } = "hull_dark";
    public string AccentMaterial { get; set; } = "hull_gray";
    public string WindowGlowMaterial { get; set; } = "glow_amber";
    public string EngineGlowMaterial { get; set; } = "glow_cyan";

    public static StarshipHullSpec FromArchetype(StarshipArchetype archetype) => archetype switch
    {
        StarshipArchetype.WedgeDestroyer => new StarshipHullSpec
        {
            Name = "starship_wedge_destroyer",
            Archetype = archetype,
            Length = 140.0,
            BeamWidth = 76.0,
            HullHeight = 21.0,
            DeckCount = 6,
            IncludeHangarBay = true,
            HangarWidth = 22.0,
            HangarHeight = 10.0,
            HangarLength = 28.0,
            HullMaterial = "armor_white",
            DarkMaterial = "hull_dark",
            AccentMaterial = "hull_gray",
            WindowGlowMaterial = "glow_amber",
            EngineGlowMaterial = "glow_cyan"
        },
        StarshipArchetype.NavalFrigate => new StarshipHullSpec
        {
            Name = "starship_naval_frigate",
            Archetype = archetype,
            Length = 96.0,
            BeamWidth = 28.0,
            HullHeight = 15.0,
            DeckCount = 4,
            IncludeHangarBay = true,
            HangarWidth = 16.0,
            HangarHeight = 8.0,
            HangarLength = 22.0,
            HullMaterial = "hull_gray",
            DarkMaterial = "hull_dark",
            AccentMaterial = "accent_orange",
            WindowGlowMaterial = "glow_amber",
            EngineGlowMaterial = "glow_cyan"
        },
        StarshipArchetype.HammerheadCorvette => new StarshipHullSpec
        {
            Name = "starship_hammerhead_corvette",
            Archetype = archetype,
            Length = 68.0,
            BeamWidth = 24.0,
            HullHeight = 12.0,
            DeckCount = 3,
            IncludeHangarBay = true,
            HangarWidth = 14.0,
            HangarHeight = 6.5,
            HangarLength = 18.0,
            HullMaterial = "armor_white",
            DarkMaterial = "hull_dark",
            AccentMaterial = "accent_orange",
            WindowGlowMaterial = "glow_amber",
            EngineGlowMaterial = "glow_cyan"
        },
        StarshipArchetype.CarrierHangarShip => new StarshipHullSpec
        {
            Name = "starship_fleet_carrier",
            Archetype = archetype,
            Length = 150.0,
            BeamWidth = 54.0,
            HullHeight = 22.0,
            DeckCount = 6,
            IncludeHangarBay = true,
            HangarWidth = 28.0,
            HangarHeight = 14.0,
            HangarLength = 52.0,
            HullMaterial = "hull_gray",
            DarkMaterial = "hull_dark",
            AccentMaterial = "accent_orange",
            WindowGlowMaterial = "glow_amber",
            EngineGlowMaterial = "glow_cyan"
        },
        StarshipArchetype.SaucerExplorer => new StarshipHullSpec
        {
            Name = "starship_saucer_explorer",
            Archetype = archetype,
            Length = 115.0,
            BeamWidth = 52.0,
            HullHeight = 18.0,
            DeckCount = 5,
            IncludeHangarBay = true,
            HangarWidth = 18.0,
            HangarHeight = 8.5,
            HangarLength = 24.0,
            HullMaterial = "armor_white",
            DarkMaterial = "hull_gray",
            AccentMaterial = "hull_dark",
            WindowGlowMaterial = "glow_amber",
            EngineGlowMaterial = "glow_cyan"
        },
        StarshipArchetype.RotatingRingStation => new StarshipHullSpec
        {
            Name = "station_centrifuge_ring",
            Archetype = archetype,
            Length = 90.0,
            BeamWidth = 96.0,
            HullHeight = 36.0,
            DeckCount = 5,
            IncludeHangarBay = true,
            HangarWidth = 22.0,
            HangarHeight = 12.0,
            HangarLength = 26.0,
            HullMaterial = "armor_white",
            DarkMaterial = "hull_dark",
            AccentMaterial = "accent_orange",
            WindowGlowMaterial = "glow_amber",
            EngineGlowMaterial = "glow_cyan"
        },
        StarshipArchetype.MonCalOrganicCruiser => new StarshipHullSpec
        {
            Name = "starship_moncal_organic",
            Archetype = archetype,
            Length = 136.0,
            BeamWidth = 42.0,
            HullHeight = 20.0,
            DeckCount = 5,
            IncludeHangarBay = true,
            HangarWidth = 18.0,
            HangarHeight = 9.0,
            HangarLength = 26.0,
            HullMaterial = "bio_pearl",
            DarkMaterial = "hull_dark",
            AccentMaterial = "hull_gray",
            WindowGlowMaterial = "glow_amber",
            EngineGlowMaterial = "bio_glow_teal"
        },
        StarshipArchetype.CovenantBioCruiser => new StarshipHullSpec
        {
            Name = "starship_covenant_organic",
            Archetype = archetype,
            Length = 132.0,
            BeamWidth = 46.0,
            HullHeight = 22.0,
            DeckCount = 5,
            IncludeHangarBay = true,
            HangarWidth = 20.0,
            HangarHeight = 9.5,
            HangarLength = 26.0,
            HullMaterial = "covenant_violet",
            DarkMaterial = "hull_dark",
            AccentMaterial = "hull_dark",
            WindowGlowMaterial = "bio_glow_teal",
            EngineGlowMaterial = "bio_glow_teal"
        },
        _ => new StarshipHullSpec()
    };
}

public static class StarshipHardpoints
{
    public const string Bridge = "mount_bridge";
    public const string Engines = "mount_engines";
    public const string HangarBay = "mount_hangar_bay";
    public const string ProwSpine = "mount_prow_spine";
    public const string BroadsideLeft = "mount_broadside_L";
    public const string BroadsideRight = "mount_broadside_R";
    public const string DorsalTurret1 = "mount_dorsal_turret_1";
    public const string DorsalTurret2 = "mount_dorsal_turret_2";
    public const string VentralTurret = "mount_ventral_turret";
    public const string HabitatRing = "mount_habitat_ring";

    public static Dictionary<string, Vec3> FindMounts(TdcadDocument doc) =>
        AircraftHardpoints.FindMounts(doc);

    public static bool TryGet(TdcadDocument doc, string name, out Vec3 pos) =>
        AircraftHardpoints.TryGet(doc, name, out pos);
}

public sealed record StarshipHangarSpecInfo(
    Vec3 Center,
    Vec3 InteriorSize);

public sealed record StarshipBuildResult(
    List<GeometryElement> GeometryElements,
    List<PtElement> MountPoints,
    List<TdcadElement> AllDocumentElements,
    StarshipHangarSpecInfo? HangarBay,
    Vec3 CenterOfMass,
    Vec3 ThrustOrigin,
    double ThrustOffsetMeters);

public static class StarshipHullBuilder
{
    public static StarshipBuildResult Build(StarshipHullSpec spec)
    {
        var geom = new List<GeometryElement>();
        var mounts = new List<PtElement>();
        var layers = new List<LayerDef>
        {
            new() { Name = "outer_hull", Hidden = false, Cutaway = false, Alpha = 0.22f },
            new() { Name = "interior", Hidden = false, Cutaway = false, Alpha = 0.25f },
            new() { Name = "hangar_bay", Hidden = false, Cutaway = false, Alpha = 0.25f },
            new() { Name = "starship_systems", Hidden = false, Cutaway = false, Alpha = 0.25f }
        };

        double L = System.Math.Max(25.0, spec.Length);
        double W = System.Math.Max(12.0, spec.BeamWidth);
        double H = System.Math.Max(6.0, spec.HullHeight);
        int decks = System.Math.Clamp(spec.DeckCount, 2, 12);
        double deckH = System.Math.Clamp(spec.DeckHeight, 2.4, 4.5);

        Vec3 bridgeMount;
        Vec3 engineMount;
        Vec3 hangarCenter;
        Vec3 prowMount;
        Vec3 dorsal1, dorsal2, ventral, broadL, broadR;

        switch (spec.Archetype)
        {
            case StarshipArchetype.WedgeDestroyer:
                BuildWedgeDestroyerHull(geom, spec, L, W, H, out bridgeMount, out engineMount, out hangarCenter, out prowMount, out dorsal1, out dorsal2, out ventral, out broadL, out broadR);
                break;
            case StarshipArchetype.HammerheadCorvette:
                BuildHammerheadCorvetteHull(geom, spec, L, W, H, out bridgeMount, out engineMount, out hangarCenter, out prowMount, out dorsal1, out dorsal2, out ventral, out broadL, out broadR);
                break;
            case StarshipArchetype.CarrierHangarShip:
                BuildCarrierHull(geom, spec, L, W, H, out bridgeMount, out engineMount, out hangarCenter, out prowMount, out dorsal1, out dorsal2, out ventral, out broadL, out broadR);
                break;
            case StarshipArchetype.SaucerExplorer:
                BuildSaucerExplorerHull(geom, spec, L, W, H, out bridgeMount, out engineMount, out hangarCenter, out prowMount, out dorsal1, out dorsal2, out ventral, out broadL, out broadR);
                break;
            case StarshipArchetype.RotatingRingStation:
                BuildRotatingStationHull(geom, spec, L, W, H, out bridgeMount, out engineMount, out hangarCenter, out prowMount, out dorsal1, out dorsal2, out ventral, out broadL, out broadR);
                break;
            case StarshipArchetype.MonCalOrganicCruiser:
                BuildOrganicLoftedHull(geom, spec, L, W, H, isCovenant: false, out bridgeMount, out engineMount, out hangarCenter, out prowMount, out dorsal1, out dorsal2, out ventral, out broadL, out broadR);
                break;
            case StarshipArchetype.CovenantBioCruiser:
                BuildOrganicLoftedHull(geom, spec, L, W, H, isCovenant: true, out bridgeMount, out engineMount, out hangarCenter, out prowMount, out dorsal1, out dorsal2, out ventral, out broadL, out broadR);
                break;
            default:
                BuildNavalFrigateHull(geom, spec, L, W, H, out bridgeMount, out engineMount, out hangarCenter, out prowMount, out dorsal1, out dorsal2, out ventral, out broadL, out broadR);
                break;
        }

        // Multi-Deck Interior Cutaway Structure (decks, corridor spine, turbo-lift shaft, bulkheads)
        if (spec.IncludeMultiDeckInterior)
        {
            double intLen = L * (spec.Archetype == StarshipArchetype.RotatingRingStation ? 0.34 : 0.62);
            double intW = W * (spec.Archetype == StarshipArchetype.WedgeDestroyer ? 0.32 : (spec.Archetype == StarshipArchetype.RotatingRingStation ? 0.20 : 0.56));
            double startY = -((decks - 1) * deckH) * 0.5;
            double intZ = spec.Archetype == StarshipArchetype.WedgeDestroyer ? -L * 0.10 : 0.0;

            for (int d = 0; d < decks; d++)
            {
                double dy = startY + d * deckH;
                // Deck floor plate
                geom.Add(new BoxElement { Material = spec.AccentMaterial, Layer = "interior", Position = new Vec3(0, dy, intZ), Size = new Vec3(intW, 0.24, intLen) });
                // Central illuminated corridor walkway
                geom.Add(new BoxElement { Material = spec.WindowGlowMaterial, Layer = "interior", Position = new Vec3(0, dy + 0.14, intZ), Size = new Vec3(1.8, 0.06, intLen * 0.92) });
                // Transverse watertight bulkheads
                for (int b = -1; b <= 1; b++)
                {
                    double bz = intZ + b * (intLen * 0.30);
                    geom.Add(new BoxElement { Material = spec.DarkMaterial, Layer = "interior", Position = new Vec3(-intW * 0.30, dy + deckH * 0.45, bz), Size = new Vec3(intW * 0.36, deckH * 0.85, 0.26) });
                    geom.Add(new BoxElement { Material = spec.DarkMaterial, Layer = "interior", Position = new Vec3( intW * 0.30, dy + deckH * 0.45, bz), Size = new Vec3(intW * 0.36, deckH * 0.85, 0.26) });
                }
            }

            // Vertical central elevator / reactor core shaft spanning all decks
            double shaftH = decks * deckH + 1.5;
            geom.Add(new CylElement { Material = spec.EngineGlowMaterial, Layer = "interior", Position = new Vec3(0, 0, intZ - intLen * 0.22), Radius = 1.6, Length = shaftH, Segments = 14 });
            geom.Add(new CylElement { Material = spec.DarkMaterial, Layer = "interior", Position = new Vec3(0, 0, intZ + intLen * 0.22), Radius = 1.25, Length = shaftH, Segments = 12 });
        }

        // Embedded Hangar Bay (sized to accept Aircraft, Vehicles, or Mechs!)
        StarshipHangarSpecInfo? hangarInfo = null;
        if (spec.IncludeHangarBay)
        {
            double hw = System.Math.Clamp(spec.HangarWidth, 8.0, W * 0.92);
            double hh = System.Math.Clamp(spec.HangarHeight, 4.5, H * 0.95);
            double hl = System.Math.Clamp(spec.HangarLength, 12.0, L * 0.65);
            hangarInfo = new StarshipHangarSpecInfo(hangarCenter, new Vec3(hw, hh, hl));

            // Armored flight deck floor + glowing guide runway strips
            double floorY = hangarCenter.Y - hh * 0.5;
            geom.Add(new BoxElement { Material = spec.DarkMaterial, Layer = "hangar_bay", Position = new Vec3(hangarCenter.X, floorY, hangarCenter.Z), Size = new Vec3(hw, 0.45, hl) });
            geom.Add(new BoxElement { Material = spec.WindowGlowMaterial, Layer = "hangar_bay", Position = new Vec3(hangarCenter.X, floorY + 0.26, hangarCenter.Z), Size = new Vec3(0.55, 0.06, hl * 0.90) });
            foreach (double sx in new[] { -hw * 0.38, hw * 0.38 })
                geom.Add(new BoxElement { Material = spec.EngineGlowMaterial, Layer = "hangar_bay", Position = new Vec3(hangarCenter.X + sx, floorY + 0.26, hangarCenter.Z), Size = new Vec3(0.28, 0.06, hl * 0.86) });

            // Overhead gantry crane beam & blast door framing
            geom.Add(new BoxElement { Material = spec.AccentMaterial, Layer = "hangar_bay", Position = new Vec3(hangarCenter.X, hangarCenter.Y + hh * 0.5 - 0.35, hangarCenter.Z), Size = new Vec3(hw, 0.55, 1.4) });
            foreach (double sx in new[] { -hw * 0.5, hw * 0.5 })
                geom.Add(new BoxElement { Material = spec.DarkMaterial, Layer = "hangar_bay", Position = new Vec3(hangarCenter.X + sx, hangarCenter.Y, hangarCenter.Z), Size = new Vec3(0.55, hh, hl * 0.95) });
            // Glowing magnetic atmosphere containment field frame at bay mouth
            geom.Add(new BoxElement { Material = spec.EngineGlowMaterial, Layer = "hangar_bay", Position = new Vec3(hangarCenter.X, hangarCenter.Y + hh * 0.48, hangarCenter.Z + hl * 0.48), Size = new Vec3(hw, 0.32, 0.32) });
        }

        // Optional starter Lit Window Strips
        if (spec.IncludeLitWindows && spec.Archetype != StarshipArchetype.RotatingRingStation)
        {
            var winEls = StarshipSystemsBuilder.BuildLitWindowStrips(new StarshipWindowStripSpec
            {
                StripLength = L * 0.48,
                HalfBeamX = W * (spec.Archetype == StarshipArchetype.WedgeDestroyer ? 0.24 : 0.48),
                DeckRows = System.Math.Min(decks, 4),
                DeckPitch = deckH * 0.85,
                CenterY = 0.0,
                CenterZ = spec.Archetype == StarshipArchetype.WedgeDestroyer ? -L * 0.14 : 0.0,
                IncludeAirlocks = true,
                GlowMaterial = spec.WindowGlowMaterial,
                FrameMaterial = spec.DarkMaterial
            });
            geom.AddRange(winEls.OfType<GeometryElement>());
        }

        // Optional Starter Bridge & Engine Cluster
        var tempMounts = new Dictionary<string, Vec3>(StringComparer.OrdinalIgnoreCase)
        {
            [StarshipHardpoints.Bridge] = bridgeMount,
            [StarshipHardpoints.Engines] = engineMount,
            [StarshipHardpoints.HangarBay] = hangarCenter,
            [StarshipHardpoints.ProwSpine] = prowMount
        };

        if (spec.IncludeBridgeSuperstructure)
        {
            var bStyle = spec.Archetype switch
            {
                StarshipArchetype.WedgeDestroyer => StarshipBridgeStyle.TerracedImperialTower,
                StarshipArchetype.SaucerExplorer => StarshipBridgeStyle.ObservationDome,
                StarshipArchetype.MonCalOrganicCruiser or StarshipArchetype.CovenantBioCruiser => StarshipBridgeStyle.OrganicSpireCrest,
                _ => StarshipBridgeStyle.ArmoredCicCitadel
            };
            var bEls = StarshipSystemsBuilder.BuildBridgeTower(new StarshipBridgeSpec
            {
                Style = bStyle,
                Scale = System.Math.Clamp(L / 100.0, 0.65, 1.8),
                ArmorMaterial = spec.HullMaterial,
                DarkMaterial = spec.DarkMaterial,
                WindowMaterial = spec.WindowGlowMaterial
            }, tempMounts);
            geom.AddRange(bEls.OfType<GeometryElement>());
        }

        if (spec.IncludeEngineCluster && spec.Archetype != StarshipArchetype.RotatingRingStation && spec.Archetype != StarshipArchetype.SaucerExplorer)
        {
            var eStyle = spec.Archetype switch
            {
                StarshipArchetype.WedgeDestroyer => StarshipEngineStyle.HeavyFusionBells,
                StarshipArchetype.MonCalOrganicCruiser or StarshipArchetype.CovenantBioCruiser => StarshipEngineStyle.OrganicBioTendrils,
                _ => StarshipEngineStyle.IonClusterBank
            };
            var eEls = StarshipSystemsBuilder.BuildCapitalEngines(new StarshipEngineSpec
            {
                Style = eStyle,
                Scale = System.Math.Clamp(L / 95.0, 0.65, 1.9),
                ArmorMaterial = spec.HullMaterial,
                DarkMaterial = spec.DarkMaterial,
                GlowMaterial = spec.EngineGlowMaterial
            }, tempMounts);
            geom.AddRange(eEls.OfType<GeometryElement>());
        }

        // Hardpoint PT Sockets
        mounts.Add(new PtElement { Name = StarshipHardpoints.Bridge, Position = bridgeMount });
        mounts.Add(new PtElement { Name = StarshipHardpoints.Engines, Position = engineMount });
        mounts.Add(new PtElement { Name = StarshipHardpoints.HangarBay, Position = hangarCenter });
        mounts.Add(new PtElement { Name = StarshipHardpoints.ProwSpine, Position = prowMount });
        mounts.Add(new PtElement { Name = StarshipHardpoints.BroadsideLeft, Position = broadL });
        mounts.Add(new PtElement { Name = StarshipHardpoints.BroadsideRight, Position = broadR });
        mounts.Add(new PtElement { Name = StarshipHardpoints.DorsalTurret1, Position = dorsal1 });
        mounts.Add(new PtElement { Name = StarshipHardpoints.DorsalTurret2, Position = dorsal2 });
        mounts.Add(new PtElement { Name = StarshipHardpoints.VentralTurret, Position = ventral });
        mounts.Add(new PtElement { Name = StarshipHardpoints.HabitatRing, Position = new Vec3(0, 0, 0) });

        // Compute Mass Centroid & Thrust Axis Offset
        Vec3 com = MechChassisBuilder.EstimateCenterOfGravity(geom);
        double thrustOffset = System.Math.Sqrt((com.X - engineMount.X) * (com.X - engineMount.X) + (com.Y - engineMount.Y) * (com.Y - engineMount.Y));

        // Assemble full document element list
        var all = new List<TdcadElement>();
        all.AddRange(layers);
        if (spec.PackageOuterHullAsSubmodel)
        {
            string smName = Sanitize(spec.Name, "starship_hull") + "_outer";
            var outerEls = geom.Where(g => g.Layer.Equals("outer_hull", StringComparison.OrdinalIgnoreCase)).ToList();
            var otherEls = geom.Where(g => !g.Layer.Equals("outer_hull", StringComparison.OrdinalIgnoreCase)).ToList();
            all.Add(new SubmodelBegin { Name = smName });
            all.AddRange(outerEls);
            all.Add(new SubmodelEnd());
            all.Add(new RefElement { Target = "#" + smName, Layer = "outer_hull", Position = Vec3.Zero, RotationDeg = Vec3.Zero });
            all.AddRange(otherEls);
        }
        else
        {
            all.AddRange(geom);
        }
        all.AddRange(mounts);

        return new StarshipBuildResult(geom, mounts, all, hangarInfo, com, engineMount, thrustOffset);
    }

    private static void BuildWedgeDestroyerHull(
        List<GeometryElement> g, StarshipHullSpec s, double L, double W, double H,
        out Vec3 bridge, out Vec3 engines, out Vec3 hangar, out Vec3 prow,
        out Vec3 d1, out Vec3 d2, out Vec3 vent, out Vec3 bL, out Vec3 bR)
    {
        // Classic dagger-wedge capital destroyer built from stepped armored triangular tiers!
        // Lower & upper main hull wedges
        g.Add(new WedgeElement { Material = s.HullMaterial, Layer = "outer_hull", Position = new Vec3(0, H * 0.14, 0), Size = new Vec3(W, H * 0.42, L) });
        g.Add(new WedgeElement { Material = s.HullMaterial, Layer = "outer_hull", Position = new Vec3(0, -H * 0.18, -L * 0.02), Size = new Vec3(W * 0.94, H * 0.34, L * 0.94), RotationDeg = new Vec3(0, 0, 180) });
        // Recessed dark equatorial brim trench (signature Star Destroyer trench!)
        g.Add(new BoxElement { Material = s.DarkMaterial, Layer = "outer_hull", Position = new Vec3(0, -0.2, -L * 0.18), Size = new Vec3(W * 0.82, H * 0.14, L * 0.52) });
        // Terraced upper command decks
        g.Add(new WedgeElement { Material = s.HullMaterial, Layer = "outer_hull", Position = new Vec3(0, H * 0.40, -L * 0.14), Size = new Vec3(W * 0.56, H * 0.26, L * 0.56) });
        g.Add(new BoxElement { Material = s.AccentMaterial, Layer = "outer_hull", Position = new Vec3(0, H * 0.56, -L * 0.24), Size = new Vec3(W * 0.30, H * 0.20, L * 0.28) });
        // Heavy stern engine bulkhead
        g.Add(new BoxElement { Material = s.DarkMaterial, Layer = "outer_hull", Position = new Vec3(0, 0, -L * 0.47), Size = new Vec3(W * 0.72, H * 0.52, L * 0.08) });

        bridge = new Vec3(0, H * 0.66, -L * 0.28);
        engines = new Vec3(0, 0, -L * 0.52);
        hangar = new Vec3(0, -H * 0.18, L * 0.06);
        prow = new Vec3(0, 0, L * 0.50);
        d1 = new Vec3(0, H * 0.36, L * 0.10);
        d2 = new Vec3(0, H * 0.52, -L * 0.08);
        vent = new Vec3(0, -H * 0.36, -L * 0.10);
        bL = new Vec3(-W * 0.30, H * 0.18, -L * 0.16);
        bR = new Vec3( W * 0.30, H * 0.18, -L * 0.16);
    }

    private static void BuildNavalFrigateHull(
        List<GeometryElement> g, StarshipHullSpec s, double L, double W, double H,
        out Vec3 bridge, out Vec3 engines, out Vec3 hangar, out Vec3 prow,
        out Vec3 d1, out Vec3 d2, out Vec3 vent, out Vec3 bL, out Vec3 bR)
    {
        // Central armored keel & split forward twin-prong prow (UNSC / Battlestar silhouette)
        g.Add(new BoxElement { Material = s.HullMaterial, Layer = "outer_hull", Position = new Vec3(0, 0, -L * 0.08), Size = new Vec3(W * 0.78, H * 0.78, L * 0.64) });
        // Split forward bow prongs flanking spinal railgun channel
        foreach (double side in new[] { -1.0, 1.0 })
        {
            g.Add(new BoxElement { Material = s.HullMaterial, Layer = "outer_hull", Position = new Vec3(side * W * 0.28, 0.2, L * 0.32), Size = new Vec3(W * 0.24, H * 0.56, L * 0.36) });
            g.Add(new WedgeElement { Material = s.HullMaterial, Layer = "outer_hull", Position = new Vec3(side * W * 0.28, H * 0.38, L * 0.34), Size = new Vec3(W * 0.22, H * 0.22, L * 0.30) });
            // Side armored broadside sponsons
            g.Add(new BoxElement { Material = s.AccentMaterial, Layer = "outer_hull", Position = new Vec3(side * W * 0.45, 0, -L * 0.08), Size = new Vec3(W * 0.18, H * 0.52, L * 0.46) });
        }
        // Sloped dorsal spine armor
        g.Add(new WedgeElement { Material = s.HullMaterial, Layer = "outer_hull", Position = new Vec3(0, H * 0.48, -L * 0.04), Size = new Vec3(W * 0.52, H * 0.26, L * 0.58) });
        // Ventral sensor keel
        g.Add(new BoxElement { Material = s.DarkMaterial, Layer = "outer_hull", Position = new Vec3(0, -H * 0.45, -L * 0.06), Size = new Vec3(W * 0.42, H * 0.22, L * 0.50) });

        bridge = new Vec3(0, H * 0.58, -L * 0.18);
        engines = new Vec3(0, 0, -L * 0.43);
        hangar = new Vec3(0, -H * 0.10, L * 0.04);
        prow = new Vec3(0, 0.2, L * 0.48);
        d1 = new Vec3(0, H * 0.50, L * 0.16);
        d2 = new Vec3(0, H * 0.52, -L * 0.30);
        vent = new Vec3(0, -H * 0.56, L * 0.08);
        bL = new Vec3(-W * 0.54, 0.2, -L * 0.06);
        bR = new Vec3( W * 0.54, 0.2, -L * 0.06);
    }

    private static void BuildHammerheadCorvetteHull(
        List<GeometryElement> g, StarshipHullSpec s, double L, double W, double H,
        out Vec3 bridge, out Vec3 engines, out Vec3 hangar, out Vec3 prow,
        out Vec3 d1, out Vec3 d2, out Vec3 vent, out Vec3 bL, out Vec3 bR)
    {
        // Wide flared Hammerhead bow + slender mid-spine + wide stern engine block
        g.Add(new BoxElement { Material = s.HullMaterial, Layer = "outer_hull", Position = new Vec3(0, 0, L * 0.36), Size = new Vec3(W * 0.96, H * 0.72, L * 0.22) });
        g.Add(new WedgeElement { Material = s.AccentMaterial, Layer = "outer_hull", Position = new Vec3(0, H * 0.46, L * 0.36), Size = new Vec3(W * 0.88, H * 0.24, L * 0.20) });
        // Tubular armored mid-neck spine
        g.Add(new CylElement { Material = s.HullMaterial, Layer = "outer_hull", Position = new Vec3(0, 0, 0), Radius = H * 0.38, Length = L * 0.56, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new BoxElement { Material = s.DarkMaterial, Layer = "outer_hull", Position = new Vec3(0, 0, 0), Size = new Vec3(W * 0.44, H * 0.56, L * 0.48) });
        // Flared stern engine housing
        g.Add(new BoxElement { Material = s.HullMaterial, Layer = "outer_hull", Position = new Vec3(0, 0, -L * 0.34), Size = new Vec3(W * 0.86, H * 0.82, L * 0.26) });

        bridge = new Vec3(0, H * 0.55, L * 0.32);
        engines = new Vec3(0, 0, -L * 0.48);
        hangar = new Vec3(0, -H * 0.12, 0.0);
        prow = new Vec3(0, 0, L * 0.49);
        d1 = new Vec3(0, H * 0.42, L * 0.08);
        d2 = new Vec3(0, H * 0.45, -L * 0.30);
        vent = new Vec3(0, -H * 0.44, L * 0.10);
        bL = new Vec3(-W * 0.46, 0, L * 0.34);
        bR = new Vec3( W * 0.46, 0, L * 0.34);
    }

    private static void BuildCarrierHull(
        List<GeometryElement> g, StarshipHullSpec s, double L, double W, double H,
        out Vec3 bridge, out Vec3 engines, out Vec3 hangar, out Vec3 prow,
        out Vec3 d1, out Vec3 d2, out Vec3 vent, out Vec3 bL, out Vec3 bR)
    {
        // Twin armored flight-pod outriggers flanking a massive central through-deck hangar canyon!
        double podX = W * 0.36;
        double podW = W * 0.26;
        foreach (double side in new[] { -1.0, 1.0 })
        {
            g.Add(new BoxElement { Material = s.HullMaterial, Layer = "outer_hull", Position = new Vec3(side * podX, 0, 0), Size = new Vec3(podW, H * 0.84, L * 0.86) });
            g.Add(new WedgeElement { Material = s.HullMaterial, Layer = "outer_hull", Position = new Vec3(side * podX, 0, L * 0.48), Size = new Vec3(podW * 0.94, H * 0.72, L * 0.12) });
            g.Add(new BoxElement { Material = s.AccentMaterial, Layer = "outer_hull", Position = new Vec3(side * (podX + podW * 0.45), 0, 0), Size = new Vec3(1.2, H * 0.32, L * 0.78) });
        }
        // Armored dorsal flight-deck roof & ventral keel spanning between twin pods
        g.Add(new BoxElement { Material = s.HullMaterial, Layer = "outer_hull", Position = new Vec3(0, H * 0.44, -L * 0.04), Size = new Vec3(W * 0.96, H * 0.16, L * 0.78) });
        g.Add(new BoxElement { Material = s.DarkMaterial, Layer = "outer_hull", Position = new Vec3(0, -H * 0.44, -L * 0.04), Size = new Vec3(W * 0.92, H * 0.16, L * 0.76) });
        // Stern engineering spine linking both hulls
        g.Add(new BoxElement { Material = s.DarkMaterial, Layer = "outer_hull", Position = new Vec3(0, 0, -L * 0.40), Size = new Vec3(W * 0.84, H * 0.72, L * 0.16) });

        // Offset island carrier bridge on starboard pod!
        bridge = new Vec3(podX, H * 0.54, -L * 0.14);
        engines = new Vec3(0, 0, -L * 0.50);
        hangar = new Vec3(0, 0.0, L * 0.10);
        prow = new Vec3(0, 0, L * 0.48);
        d1 = new Vec3(-podX, H * 0.54, L * 0.18);
        d2 = new Vec3(-podX, H * 0.54, -L * 0.22);
        vent = new Vec3(0, -H * 0.55, 0.0);
        bL = new Vec3(-W * 0.51, 0, 0.0);
        bR = new Vec3( W * 0.51, 0, 0.0);
    }

    private static void BuildSaucerExplorerHull(
        List<GeometryElement> g, StarshipHullSpec s, double L, double W, double H,
        out Vec3 bridge, out Vec3 engines, out Vec3 hangar, out Vec3 prow,
        out Vec3 d1, out Vec3 d2, out Vec3 vent, out Vec3 bL, out Vec3 bR)
    {
        double saucerR = W * 0.48;
        double saucerZ = L * 0.22;
        double saucerY = H * 0.24;

        // Primary circular saucer hull (tiered beveled disc)
        g.Add(new CylElement { Material = s.HullMaterial, Layer = "outer_hull", Position = new Vec3(0, saucerY, saucerZ), Radius = saucerR, Length = H * 0.22, Segments = 28 });
        g.Add(new CylElement { Material = s.HullMaterial, Layer = "outer_hull", Position = new Vec3(0, saucerY + H * 0.14, saucerZ), Radius = saucerR * 0.74, Length = H * 0.14, Segments = 24 });
        g.Add(new CylElement { Material = s.AccentMaterial, Layer = "outer_hull", Position = new Vec3(0, saucerY - H * 0.13, saucerZ), Radius = saucerR * 0.78, Length = H * 0.12, Segments = 24 });

        // Dorsal neck connecting saucer to secondary engineering hull
        g.Add(new BoxElement { Material = s.HullMaterial, Layer = "outer_hull", Position = new Vec3(0, 0, -L * 0.02), Size = new Vec3(W * 0.16, H * 0.55, L * 0.16), RotationDeg = new Vec3(22, 0, 0) });

        // Secondary cylindrical engineering hull + glowing forward deflector dish
        double engY = -H * 0.26;
        double engZ = -L * 0.14;
        g.Add(new CylElement { Material = s.HullMaterial, Layer = "outer_hull", Position = new Vec3(0, engY, engZ), Radius = H * 0.28, Length = L * 0.42, Segments = 20, RotationDeg = new Vec3(90, 0, 0) });
        g.Add(new CylElement { Material = s.EngineGlowMaterial, Layer = "outer_hull", Position = new Vec3(0, engY, engZ + L * 0.22), Radius = H * 0.20, Length = 1.2, Segments = 18, RotationDeg = new Vec3(90, 0, 0) });

        // Twin angled warp nacelle pylons + glowing FTL warp nacelles!
        foreach (double side in new[] { -1.0, 1.0 })
        {
            double nacX = side * W * 0.36;
            double nacY = H * 0.36;
            double nacZ = -L * 0.24;
            g.Add(new BoxElement { Material = s.AccentMaterial, Layer = "outer_hull", Position = new Vec3(side * W * 0.20, 0.06 * H, -L * 0.18), Size = new Vec3(W * 0.38, 0.9, 4.2), RotationDeg = new Vec3(0, 0, side * 34) });
            g.Add(new CylElement { Material = s.HullMaterial, Layer = "outer_hull", Position = new Vec3(nacX, nacY, nacZ), Radius = H * 0.13, Length = L * 0.46, Segments = 16, RotationDeg = new Vec3(90, 0, 0) });
            // Glowing warp field grille + orange Bussard ramscoop tip
            g.Add(new BoxElement { Material = s.EngineGlowMaterial, Layer = "outer_hull", Position = new Vec3(nacX + side * H * 0.11, nacY, nacZ), Size = new Vec3(0.45, H * 0.10, L * 0.34) });
            g.Add(new CylElement { Material = "accent_orange", Layer = "outer_hull", Position = new Vec3(nacX, nacY, nacZ + L * 0.24), Radius = H * 0.13, Length = 2.6, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        }

        bridge = new Vec3(0, saucerY + H * 0.23, saucerZ);
        engines = new Vec3(0, engY, engZ - L * 0.22);
        hangar = new Vec3(0, engY, engZ - L * 0.12);
        prow = new Vec3(0, saucerY, saucerZ + saucerR);
        d1 = new Vec3(0, saucerY + H * 0.18, saucerZ + saucerR * 0.55);
        d2 = new Vec3(0, engY + H * 0.28, engZ - L * 0.05);
        vent = new Vec3(0, saucerY - H * 0.22, saucerZ);
        bL = new Vec3(-saucerR * 0.85, saucerY, saucerZ);
        bR = new Vec3( saucerR * 0.85, saucerY, saucerZ);
    }

    private static void BuildRotatingStationHull(
        List<GeometryElement> g, StarshipHullSpec s, double L, double W, double H,
        out Vec3 bridge, out Vec3 engines, out Vec3 hangar, out Vec3 prow,
        out Vec3 d1, out Vec3 d2, out Vec3 vent, out Vec3 bL, out Vec3 bR)
    {
        double ringR = System.Math.Max(W, L) * 0.44;
        // Central zero-G docking spire
        g.Add(new CylElement { Material = s.HullMaterial, Layer = "outer_hull", Position = new Vec3(0, 0, 0), Radius = ringR * 0.20, Length = H * 1.15, Segments = 18 });
        g.Add(new CylElement { Material = s.AccentMaterial, Layer = "outer_hull", Position = new Vec3(0, H * 0.46, 0), Radius = ringR * 0.26, Length = H * 0.22, Segments = 18 });
        g.Add(new CylElement { Material = s.DarkMaterial, Layer = "outer_hull", Position = new Vec3(0, -H * 0.44, 0), Radius = ringR * 0.24, Length = H * 0.24, Segments = 18 });

        // Built-in Rotating Centrifuge Habitat Ring (horizontal XZ plane!)
        var ringEls = StarshipSystemsBuilder.BuildHabitatRing(new StarshipRingSpec
        {
            RingRadius = ringR,
            TubeWidth = System.Math.Clamp(ringR * 0.18, 4.5, 10.0),
            TubeHeight = System.Math.Clamp(H * 0.22, 4.5, 9.0),
            Segments = 20,
            SpokeCount = 4,
            HorizontalPlane = true,
            IncludeLitViewports = s.IncludeLitWindows,
            HullMaterial = s.HullMaterial,
            DarkMaterial = s.DarkMaterial,
            GlowMaterial = s.WindowGlowMaterial,
            Layer = "outer_hull"
        });
        g.AddRange(ringEls.OfType<GeometryElement>());

        bridge = new Vec3(0, H * 0.60, 0);
        engines = new Vec3(0, -H * 0.60, 0);
        hangar = new Vec3(0, 0, ringR * 0.22);
        prow = new Vec3(0, 0, ringR);
        d1 = new Vec3(0, H * 0.35, ringR * 0.24);
        d2 = new Vec3(0, H * 0.35, -ringR * 0.24);
        vent = new Vec3(0, -H * 0.56, 0);
        bL = new Vec3(-ringR, 0, 0);
        bR = new Vec3( ringR, 0, 0);
    }

    private static void BuildOrganicLoftedHull(
        List<GeometryElement> g, StarshipHullSpec s, double L, double W, double H, bool isCovenant,
        out Vec3 bridge, out Vec3 engines, out Vec3 hangar, out Vec3 prow,
        out Vec3 d1, out Vec3 d2, out Vec3 vent, out Vec3 bL, out Vec3 bR)
    {
        var keelSpec = new StarshipKeelSpec
        {
            Length = L,
            StationCount = 10,
            CurveStyle = isCovenant ? KeelCurveStyle.CovenantArch : KeelCurveStyle.MantaWave,
            CamberHeight = isCovenant ? H * 0.48 : H * 0.16,
            IncludeDorsalSpine = false
        };
        var ribSpec = new StarshipRibSpec
        {
            Profile = isCovenant ? OrganicRibProfile.CovenantTeardrop : OrganicRibProfile.MonCalEllipsoid,
            Envelope = isCovenant ? HullLongitudinalEnvelope.CovenantBulbBow : HullLongitudinalEnvelope.MonCalBlistered,
            MaxBeamWidth = W,
            MaxHullHeight = H,
            OrganicUndulation = isCovenant ? 0.10 : 0.22,
            PinchBow = false,
            PinchStern = isCovenant,
            EmitRibPoints = false
        };
        var skinSpec = new StarshipSkinSpec
        {
            SkinStyle = isCovenant ? HullSkinStyle.BioLuminescentVeins : HullSkinStyle.SmoothOrganic,
            IncludeOrganicBlisters = !isCovenant,
            IncludeKeelFin = isCovenant,
            IncludeHardpointMounts = true,
            HullMaterial = s.HullMaterial,
            AccentMaterial = s.AccentMaterial,
            BioGlowMaterial = s.EngineGlowMaterial,
            Layer = "outer_hull"
        };

        var keelPts = StarshipKeelRibSkinBuilder.ComputeKeelCurve(keelSpec);
        var ribs = StarshipKeelRibSkinBuilder.SetRibsOnKeel(keelPts, ribSpec);
        var skin = StarshipKeelRibSkinBuilder.WrapHullPlates(ribs.Rings, skinSpec);
        g.AddRange(skin.SkinGeometry);

        var mMap = skin.DerivedMounts.ToDictionary(m => m.Name, m => m.Position, StringComparer.OrdinalIgnoreCase);
        Vec3 Get(string k, Vec3 fb) => mMap.TryGetValue(k, out var v) ? v : fb;
        bridge = Get(StarshipHardpoints.Bridge, new Vec3(0, H * 0.5, -L * 0.2));
        engines = Get(StarshipHardpoints.Engines, new Vec3(0, 0, -L * 0.52));
        hangar = Get(StarshipHardpoints.HangarBay, new Vec3(0, -H * 0.15, 0));
        prow = Get(StarshipHardpoints.ProwSpine, new Vec3(0, 0, L * 0.52));
        d1 = Get(StarshipHardpoints.DorsalTurret1, new Vec3(0, H * 0.45, L * 0.15));
        d2 = Get(StarshipHardpoints.DorsalTurret2, new Vec3(0, H * 0.45, -L * 0.05));
        vent = Get(StarshipHardpoints.VentralTurret, new Vec3(0, -H * 0.45, 0));
        bL = Get(StarshipHardpoints.BroadsideLeft, new Vec3(-W * 0.48, 0, 0));
        bR = Get(StarshipHardpoints.BroadsideRight, new Vec3( W * 0.48, 0, 0));
    }

    private static string Sanitize(string s, string fallback)
    {
        var chars = s.Trim().Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_').ToArray();
        string cleaned = new string(chars).Trim('_');
        return string.IsNullOrWhiteSpace(cleaned) ? fallback : cleaned;
    }
}
