namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Central registry of Film Studio scenarios — includes the primary Weapons &amp; Maneuver Showcase
/// plus the complete suite of 9 procedural Disabling &amp; Destruction animation prefixes!
/// Adding future ships or multi-ship fleet battles simply registers new entries here.
/// </summary>
public static class FilmStudioRegistry
{
    public static readonly FilmScenarioInfo PowerLossScenario = new(
        "avenger_power_loss",
        "Avenger [Disable] — Total Power Loss & Darkening Blackout",
        "Cascading brownouts extinguish engines, viewports, casemates, and darken all underlying textures as the dead ship drifts.",
        10.0);

    public static readonly FilmScenarioInfo BattleDamageScenario = new(
        "avenger_battle_damage",
        "Avenger [Damage] — Battle Damage Decals, Fires & Dark Smoke",
        "Enemy barrage stamps scorch, breach, and slash decals across the armor with pouring black smoke, deck fires, and sparks.",
        12.0);

    public static readonly FilmScenarioInfo HullBreachScenario = new(
        "avenger_hull_breach",
        "Avenger [Damage] — Hull Breach, Atmosphere & Fire Venting",
        "Armor sections blow open with tumbling hull plates, violent white-blue atmosphere decompression plumes, and brief flame jets.",
        10.0);

    public static readonly FilmScenarioInfo EnginesShearedScenario = new(
        "avenger_engines_sheared",
        "Avenger [Disable] — Engine Nacelles Sheared Off",
        "Aft hits rip individual fusion nacelles clean off the engineering bulkhead, tumbling away venting plasma & fire.",
        11.0);

    public static readonly FilmScenarioInfo BridgeDecapitationScenario = new(
        "avenger_bridge_decapitation",
        "Avenger [Disable] — Command Bridge Decapitation",
        "Heavy strike shears the flagship bridge citadel off its plinth, plunging the headless battlecruiser into immediate blackout.",
        10.0);

    public static readonly FilmScenarioInfo MagazineCookOffScenario = new(
        "avenger_magazine_cookoff",
        "Avenger [Destroy] — VLS Missile Magazine Cook-Off",
        "Blast doors blow off as burning magazines misfire wild spiraling orange missiles amidst chained dorsal explosions.",
        11.0);

    public static readonly FilmScenarioInfo KeelSnapScenario = new(
        "avenger_keel_snap",
        "Avenger [Destroy] — Keel-Breaker: Hull Snaps in Half",
        "Devastating midship siege beam slices the battlecruiser cleanly in two; forward & aft halves drift apart with molten broken bulkheads.",
        12.0);

    public static readonly FilmScenarioInfo ReactorBreachScenario = new(
        "avenger_reactor_breach",
        "Avenger [Destroy] — Catastrophic Core Reactor Breach",
        "Internal fusion containment collapse triggers a colossal thermonuclear detonation shattering the entire Avenger into tumbling chunks.",
        12.0);

    public static readonly FilmScenarioInfo FullDestructionReelScenario = new(
        "avenger_destruction_reel",
        "Avenger [Full Suite] — Progressive Battle Damage to Reactor Breach",
        "Complete cinematic escalation: battle-damage stickers & fires → hull breach venting → engines sheared → keel snap-in-half → reactor breach!",
        15.0);

    public static IReadOnlyList<FilmScenarioInfo> Scenarios { get; } =
    [
        AtlasShowcaseDirector.FullMarchAndAlphaStrikeMetadata,
        AtlasShowcaseDirector.CitadelMarchMetadata,
        AtlasShowcaseDirector.AmsInterceptMetadata,
        AtlasShowcaseDirector.AlphaStrikeMetadata,
        Arrow4SwampDirector.ScenarioMetadata,
        PartisanUrbanDirector.ScenarioMetadata,
        PiranhaShowcaseDirector.CanyonSortieMetadata,
        PiranhaShowcaseDirector.SpacePatrolMetadata,
        FighterDestructionDirector.SabutaiExplosionMetadata,
        FighterDestructionDirector.SparrowhawkExplosionMetadata,
        FighterDestructionDirector.PiranhaExplosionMetadata,
        ValkyrieCarrierSortieDirector.ScenarioMetadata,
        FighterDestructionDirector.ValkyrieExplosionMetadata,
        AvengerShowcaseDirector.ScenarioMetadata,
        FullDestructionReelScenario,
        PowerLossScenario,
        BattleDamageScenario,
        HullBreachScenario,
        EnginesShearedScenario,
        BridgeDecapitationScenario,
        MagazineCookOffScenario,
        KeelSnapScenario,
        ReactorBreachScenario
    ];

    public static IFilmDirector CreateDirector(FilmProjectConfig config, FilmAssetLibrary? cachedAssets = null)
    {
        return config.ScenarioId.ToLowerInvariant() switch
        {
            "atlas_march_and_alpha_strike"=> new AtlasShowcaseDirector(config, AtlasClipKind.FullMarchAndAlphaStrike, cachedAssets),
            "atlas_citadel_march"         => new AtlasShowcaseDirector(config, AtlasClipKind.CitadelMarch, cachedAssets),
            "atlas_ams_intercept"         => new AtlasShowcaseDirector(config, AtlasClipKind.AmsIntercept, cachedAssets),
            "atlas_alpha_strike"          => new AtlasShowcaseDirector(config, AtlasClipKind.AlphaStrike,  cachedAssets),
            "arrow4_swamp_strike"         => new Arrow4SwampDirector(config, cachedAssets),
            "partisan_urban_ambush"       => new PartisanUrbanDirector(config, cachedAssets),
            "piranha_canyon_sortie"       => new PiranhaShowcaseDirector(config, spaceMode: false, cachedAssets),
            "piranha_space_patrol"        => new PiranhaShowcaseDirector(config, spaceMode: true,  cachedAssets),
            "sabutai_explosion"           => new FighterDestructionDirector(config, FighterDestructionCraft.Sabutai, cachedAssets),
            "sparrowhawk_explosion"       => new FighterDestructionDirector(config, FighterDestructionCraft.Sparrowhawk, cachedAssets),
            "piranha_explosion"           => new FighterDestructionDirector(config, FighterDestructionCraft.Piranha, cachedAssets),
            "valkyrie_carrier_sortie"     => new ValkyrieCarrierSortieDirector(config, cachedAssets),
            "valkyrie_explosion"          => new FighterDestructionDirector(config, FighterDestructionCraft.Valkyrie, cachedAssets),
            "avenger_showcase"            => new AvengerShowcaseDirector(config, cachedAssets),
            "avenger_power_loss"          => new AvengerDestructionDirector(config, ShipDestructionMode.PowerLoss, PowerLossScenario, cachedAssets),
            "avenger_battle_damage"       => new AvengerDestructionDirector(config, ShipDestructionMode.BattleDamageAndFire, BattleDamageScenario, cachedAssets),
            "avenger_hull_breach"         => new AvengerDestructionDirector(config, ShipDestructionMode.HullBreachVenting, HullBreachScenario, cachedAssets),
            "avenger_engines_sheared"     => new AvengerDestructionDirector(config, ShipDestructionMode.EnginesShearedOff, EnginesShearedScenario, cachedAssets),
            "avenger_bridge_decapitation" => new AvengerDestructionDirector(config, ShipDestructionMode.BridgeDecapitation, BridgeDecapitationScenario, cachedAssets),
            "avenger_magazine_cookoff"    => new AvengerDestructionDirector(config, ShipDestructionMode.MagazineCookOff, MagazineCookOffScenario, cachedAssets),
            "avenger_keel_snap"           => new AvengerDestructionDirector(config, ShipDestructionMode.KeelSnapInHalf, KeelSnapScenario, cachedAssets),
            "avenger_reactor_breach"      => new AvengerDestructionDirector(config, ShipDestructionMode.ReactorBreach, ReactorBreachScenario, cachedAssets),
            "avenger_destruction_reel"    => new AvengerDestructionDirector(config, ShipDestructionMode.FullDestructionReel, FullDestructionReelScenario, cachedAssets),
            _                             => new AvengerShowcaseDirector(config, cachedAssets)
        };
    }

    public static string ResolveModelDirectoryForScenario(string scenarioId, string? startDirectory = null)
    {
        if (scenarioId.StartsWith("atlas_", StringComparison.OrdinalIgnoreCase))
            return ResolveDefaultAtlasModelDirectory(startDirectory);
        if (scenarioId.StartsWith("arrow4_", StringComparison.OrdinalIgnoreCase))
            return ResolveDefaultArrow4ModelDirectory(startDirectory);
        if (scenarioId.StartsWith("partisan_", StringComparison.OrdinalIgnoreCase))
            return ResolveDefaultPartisanModelDirectory(startDirectory);
        if (scenarioId.StartsWith("piranha_", StringComparison.OrdinalIgnoreCase))
            return ResolveDefaultPiranhaModelDirectory(startDirectory);
        if (scenarioId.StartsWith("sabutai_", StringComparison.OrdinalIgnoreCase))
            return ResolveDefaultSabutaiModelDirectory(startDirectory);
        if (scenarioId.StartsWith("sparrowhawk_", StringComparison.OrdinalIgnoreCase))
            return ResolveDefaultSparrowhawkModelDirectory(startDirectory);
        if (scenarioId.StartsWith("valkyrie_", StringComparison.OrdinalIgnoreCase))
            return ResolveDefaultValkyrieModelDirectory(startDirectory);
        return ResolveDefaultAvengerModelDirectory(startDirectory);
    }

    public static string ResolveDefaultSabutaiModelDirectory(string? startDirectory = null) =>
        ResolveModelsSubpath(startDirectory, "Aerospace", "Fighters", "Sabutai");

    public static string ResolveDefaultSparrowhawkModelDirectory(string? startDirectory = null) =>
        ResolveModelsSubpath(startDirectory, "Aerospace", "Fighters", "Sparrowhawk");

    public static string ResolveDefaultValkyrieModelDirectory(string? startDirectory = null) =>
        ResolveModelsSubpath(startDirectory, "Aerospace", "Fighters", "F-9 Carrier Fighter - Valkyrie");

    public static string ResolveDefaultAtlasCarrierModelDirectory(string? startDirectory = null) =>
        ResolveModelsSubpath(startDirectory, "Starships", "Atlas Class Carrier");

    public static string ResolveDefaultKirovModelDirectory(string? startDirectory = null) =>
        ResolveModelsSubpath(startDirectory, "Starships", "Kirov Class Destroyer");

    public static string ResolveDefaultWeaponsDirectory(string? startDirectory = null) =>
        ResolveModelsSubpath(startDirectory, "Weapons");

    private static string ResolveModelsSubpath(string? startDirectory, params string[] segments)
    {
        string modelsDir = ModelRegistry.ResolveModelsDirectory(startDirectory);
        string candidate = Path.Combine(new[] { modelsDir }.Concat(segments).ToArray());
        if (Directory.Exists(candidate))
            return candidate;

        string cwdCandidate = Path.Combine(new[] { Environment.CurrentDirectory, "Models" }.Concat(segments).ToArray());
        return Directory.Exists(cwdCandidate) ? cwdCandidate : Environment.CurrentDirectory;
    }

    public static string ResolveDefaultAvengerModelDirectory(string? startDirectory = null)
    {
        string dir = string.IsNullOrWhiteSpace(startDirectory) ? AppContext.BaseDirectory : startDirectory;
        var cur = new DirectoryInfo(dir);
        for (int i = 0; i < 8 && cur is not null; i++)
        {
            string candidate = Path.Combine(cur.FullName, "Models", "Starships", "Avenger Class Battlecruiser");
            if (Directory.Exists(candidate))
                return candidate;
            cur = cur.Parent;
        }
        string cwdCandidate = Path.Combine(Environment.CurrentDirectory, "Models", "Starships", "Avenger Class Battlecruiser");
        return Directory.Exists(cwdCandidate) ? cwdCandidate : Environment.CurrentDirectory;
    }

    public static string ResolveDefaultPiranhaModelDirectory(string? startDirectory = null)
    {
        string dir = string.IsNullOrWhiteSpace(startDirectory) ? AppContext.BaseDirectory : startDirectory;
        var cur = new DirectoryInfo(dir);
        for (int i = 0; i < 8 && cur is not null; i++)
        {
            string candidate = Path.Combine(cur.FullName, "Models", "Aerospace", "Fighters", "F-16 Piranha Superiority Fighter");
            if (Directory.Exists(candidate))
                return candidate;
            cur = cur.Parent;
        }
        string cwdCandidate = Path.Combine(Environment.CurrentDirectory, "Models", "Aerospace", "Fighters", "F-16 Piranha Superiority Fighter");
        return Directory.Exists(cwdCandidate) ? cwdCandidate : Environment.CurrentDirectory;
    }

    public static string ResolveDefaultPartisanModelDirectory(string? startDirectory = null)
    {
        string dir = string.IsNullOrWhiteSpace(startDirectory) ? AppContext.BaseDirectory : startDirectory;
        var cur = new DirectoryInfo(dir);
        for (int i = 0; i < 8 && cur is not null; i++)
        {
            string candidate = Path.Combine(cur.FullName, "Models", "Vehicles", "Wheeled", "Partisan AA Vehicle");
            if (Directory.Exists(candidate))
                return candidate;
            cur = cur.Parent;
        }
        string cwdCandidate = Path.Combine(Environment.CurrentDirectory, "Models", "Vehicles", "Wheeled", "Partisan AA Vehicle");
        return Directory.Exists(cwdCandidate) ? cwdCandidate : Environment.CurrentDirectory;
    }

    public static string ResolveDefaultArrow4ModelDirectory(string? startDirectory = null)
    {
        string dir = string.IsNullOrWhiteSpace(startDirectory) ? AppContext.BaseDirectory : startDirectory;
        var cur = new DirectoryInfo(dir);
        for (int i = 0; i < 8 && cur is not null; i++)
        {
            string candidate = Path.Combine(cur.FullName, "Models", "Vehicles", "Tracked", "Arrow IV Assault Vehicle");
            if (Directory.Exists(candidate))
                return candidate;
            cur = cur.Parent;
        }
        string cwdCandidate = Path.Combine(Environment.CurrentDirectory, "Models", "Vehicles", "Tracked", "Arrow IV Assault Vehicle");
        return Directory.Exists(cwdCandidate) ? cwdCandidate : Environment.CurrentDirectory;
    }

    public static string ResolveDefaultAtlasModelDirectory(string? startDirectory = null)
    {
        string dir = string.IsNullOrWhiteSpace(startDirectory) ? AppContext.BaseDirectory : startDirectory;
        var cur = new DirectoryInfo(dir);
        for (int i = 0; i < 8 && cur is not null; i++)
        {
            string candidate = Path.Combine(cur.FullName, "Models", "Mechs", "Assault", "Atlas");
            if (Directory.Exists(candidate))
                return candidate;
            cur = cur.Parent;
        }
        string cwdCandidate = Path.Combine(Environment.CurrentDirectory, "Models", "Mechs", "Assault", "Atlas");
        return Directory.Exists(cwdCandidate) ? cwdCandidate : Environment.CurrentDirectory;
    }
}
