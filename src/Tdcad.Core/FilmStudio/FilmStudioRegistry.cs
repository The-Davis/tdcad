namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Central registry of Film Studio scenarios.
/// Adding new modernized ships or full multi-ship fleet battle scripts is as simple as
/// registering a new ScenarioInfo + IFilmDirector factory here!
/// </summary>
public static class FilmStudioRegistry
{
    public static IReadOnlyList<FilmScenarioInfo> Scenarios { get; } =
    [
        AvengerShowcaseDirector.ScenarioMetadata
    ];

    public static IFilmDirector CreateDirector(FilmProjectConfig config, FilmAssetLibrary? cachedAssets = null)
    {
        return config.ScenarioId.ToLowerInvariant() switch
        {
            "avenger_showcase" => new AvengerShowcaseDirector(config, cachedAssets),
            _ => new AvengerShowcaseDirector(config, cachedAssets)
        };
    }

    /// <summary>
    /// Locates the Avenger Class Battlecruiser model directory from a workspace root or app base directory.
    /// </summary>
    public static string ResolveDefaultAvengerModelDirectory(string? startDirectory = null)
    {
        string dir = string.IsNullOrWhiteSpace(startDirectory) ? AppContext.BaseDirectory : startDirectory;
        var cur = new DirectoryInfo(dir);
        for (int i = 0; i < 8 && cur is not null; i++)
        {
            string candidate = Path.Combine(cur.FullName, "Models", "Avenger Class Battlecruiser");
            if (Directory.Exists(candidate))
                return candidate;
            cur = cur.Parent;
        }
        string cwdCandidate = Path.Combine(Environment.CurrentDirectory, "Models", "Avenger Class Battlecruiser");
        return Directory.Exists(cwdCandidate) ? cwdCandidate : Environment.CurrentDirectory;
    }
}
