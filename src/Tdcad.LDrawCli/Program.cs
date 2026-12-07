using System.Globalization;
using System.Text;
using Tdcad.Core.Export;
using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Parser;
using Tdcad.Core.Scene;

if (args.Length == 0 || args[0] is "-h" or "--help")
{
    PrintHelp();
    return 0;
}

string command = args[0].ToLowerInvariant();
string? GetArg(string name, string? fallback = null)
{
    for (int i = 1; i < args.Length - 1; i++)
        if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase))
            return args[i + 1];
    return fallback;
}
bool HasFlag(string name) => args.Any(a => a.Equals(name, StringComparison.OrdinalIgnoreCase));

string libRoot = GetArg("--ldraw", "ldraw")!;
double scale = double.TryParse(GetArg("--scale", "0.10"), NumberStyles.Float, CultureInfo.InvariantCulture, out double sc) ? sc : 0.10;

var opts = new LDrawImportOptions
{
    LDrawLibraryRoot = libRoot,
    LduToMeters = scale,
    StripLegoStuds = !HasFlag("--keep-studs"),
    StripUndersideCavities = !HasFlag("--keep-studs"),
    WeldInternalFaces = !HasFlag("--no-weld"),
    ModernizeSciFiMaterials = !HasFlag("--raw-materials"),
    IncludeEdgeLines = HasFlag("--edge-lines"),
    PreserveSubmodelBlocks = HasFlag("--submodels"),
    KeepLayerPerSubmodel = true
};

switch (command)
{
    case "library":
    {
        string outRoot = GetArg("--out", "ldraw_tdcad")!;
        string pattern = GetArg("--pattern", "*.dat")!;
        string? forModel = GetArg("--for-model");
        int maxCount = int.TryParse(GetArg("--max"), out int m) ? m : int.MaxValue;

        IEnumerable<string>? onlyFiles = null;
        if (!string.IsNullOrWhiteSpace(forModel))
        {
            Console.WriteLine($"Scanning LDraw dependency closure for: {forModel}");
            var (_, _, modelReport) = LDrawConverter.ConvertModelToTdcad(forModel, opts);
            onlyFiles = modelReport.UsedLibraryFiles;
            Console.WriteLine($"Found {modelReport.UsedLibraryFiles.Count} library parts/primitives referenced by model.");
        }

        var libOpts = new LDrawImportOptions
        {
            LDrawLibraryRoot = libRoot,
            LduToMeters = double.TryParse(GetArg("--scale", "0.01"), NumberStyles.Float, CultureInfo.InvariantCulture, out double ls) ? ls : 0.01,
            StripLegoStuds = opts.StripLegoStuds,
            StripUndersideCavities = opts.StripUndersideCavities,
            WeldInternalFaces = opts.WeldInternalFaces,
            ModernizeSciFiMaterials = opts.ModernizeSciFiMaterials
        };

        var rep = LDrawConverter.ConvertLibraryPartsAndPrimitives(libRoot, outRoot, libOpts, pattern, onlyFiles, maxCount);
        Console.WriteLine($"Converted {rep.PrimitivesConverted} primitives (p/) + {rep.PartsConverted} parts (parts/) -> {rep.OutputRoot}");
        if (rep.FailedCount > 0)
        {
            Console.WriteLine($"Failed: {rep.FailedCount}");
            foreach (string e in rep.Errors.Take(10)) Console.WriteLine("  " + e);
        }
        return rep.FailedCount == 0 ? 0 : 1;
    }

    case "model":
    {
        string? input = GetArg("--in");
        if (string.IsNullOrWhiteSpace(input) || !File.Exists(input))
        {
            Console.Error.WriteLine("Missing or invalid --in <model.ldr>");
            return 2;
        }
        string output = GetArg("--out", Path.ChangeExtension(input, ".tdcad"))!;
        var (src, _, rep) = LDrawConverter.ConvertModelToTdcad(input, opts);
        string? dir = Path.GetDirectoryName(Path.GetFullPath(output));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(output, src, Encoding.UTF8);

        Console.WriteLine($"Converted: {rep.SourceFile} -> {output}");
        Console.WriteLine($"  Submodels: {rep.SourceSubmodels} | Part Instances: {rep.SourcePartInstances} | Library Files Used: {rep.UsedLibraryFiles.Count}");
        Console.WriteLine($"  LEGO Studs/Cavities Stripped: {rep.StudsStripped}");
        Console.WriteLine($"  Faces: {rep.RawFacesEmitted} raw -> -{rep.InternalFacesWelded} internal welded -> {rep.FinalFaces} final");
        Console.WriteLine($"  Bounds (m): {rep.BoundsMeters.Size.X:0.00} W x {rep.BoundsMeters.Size.Y:0.00} H x {rep.BoundsMeters.Size.Z:0.00} L");
        if (rep.MissingParts.Count > 0)
            Console.WriteLine($"  Missing Parts ({rep.MissingParts.Count}): {string.Join(", ", rep.MissingParts)}");
        return 0;
    }

    case "avenger-modernize":
    {
        string input = GetArg("--in", Path.Combine("Models", "Avenger Class Battlecruiser", "Avenger.ldr"))!;
        string output = GetArg("--out", Path.Combine("Models", "Avenger Class Battlecruiser", "Avenger_Modernized.tdcad"))!;
        var (src, rep) = AvengerModernizer.Modernize(input, libRoot, scale);
        string? dir = Path.GetDirectoryName(Path.GetFullPath(output));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(output, src, Encoding.UTF8);

        Console.WriteLine($"Modernized Avenger Class Battlecruiser -> {output}");
        Console.WriteLine($"  De-studded Base Hull Elements: {rep.BaseHullElements:N0}");
        Console.WriteLine($"  Modernized Sci-Fi Elements:    {rep.ModernizedElements:N0}");
        Console.WriteLine($"  Upgraded Systems: {rep.HellgunTurretsUpgraded} Hellgun Turrets | {rep.BroadsideBatteriesUpgraded} Broadside Casemates | {rep.MissileBaysUpgraded} Missile Bays | {rep.EngineNacellesUpgraded} Fusion Engines");
        Console.WriteLine($"  Final Bounds (m): {rep.FinalBoundsMeters.Size.X:0.0} W x {rep.FinalBoundsMeters.Size.Y:0.0} H x {rep.FinalBoundsMeters.Size.Z:0.0} L");
        return 0;
    }

    case "avenger-engine":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Avenger Class Battlecruiser"))!;
        var rep = AvengerEngineBuilder.BuildStandaloneEngine(modelDir);
        Console.WriteLine($"Built High-Res Industrial Avenger Engine -> {rep.EngineSubmodelPath}");
        Console.WriteLine($"  Textures Generated: {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        Console.WriteLine($"  Elements: {rep.TotalElements:N0} ({rep.NacelleCount} industrial nacelles, {rep.ReactorTurbineCount} recessed reactor turbines)");
        return 0;
    }

    case "avenger-hull-bottom":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Avenger Class Battlecruiser"))!;
        var rep = AvengerHullBottomBuilder.BuildStandaloneHullBottom(modelDir);
        Console.WriteLine($"Built High-Res Industrial Avenger Lower Hull -> {rep.HullBottomSubmodelPath}");
        Console.WriteLine($"  Textures Generated: {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        Console.WriteLine($"  Elements: {rep.TotalElements:N0} ({rep.VentralEmitterCount} recessed ventral emitters, monolithic lofted armor hull)");
        return 0;
    }

    case "avenger-hull-top":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Avenger Class Battlecruiser"))!;
        double dorsalOpen = double.TryParse(GetArg("--dorsal-door", "108"), NumberStyles.Float, CultureInfo.InvariantCulture, out double ddo) ? ddo : 108.0;
        double latOpen    = double.TryParse(GetArg("--lateral-door", "110"), NumberStyles.Float, CultureInfo.InvariantCulture, out double ldo) ? ldo : 110.0;
        double portYaw    = double.TryParse(GetArg("--port-yaw", "90"), NumberStyles.Float, CultureInfo.InvariantCulture, out double py) ? py : 90.0;
        double stbdYaw    = double.TryParse(GetArg("--stbd-yaw", "-90"), NumberStyles.Float, CultureInfo.InvariantCulture, out double sy) ? sy : -90.0;
        double pdPitch    = double.TryParse(GetArg("--pd-pitch", "0"), NumberStyles.Float, CultureInfo.InvariantCulture, out double pp) ? pp : 0.0;
        double launchLift = double.TryParse(GetArg("--demo-launch", "0"), NumberStyles.Float, CultureInfo.InvariantCulture, out double dl) ? dl : 0.0;
        var rig = new AvengerHullTopRigOptions(dorsalOpen, latOpen, portYaw, stbdYaw, pdPitch, launchLift);
        var rep = AvengerHullTopBuilder.BuildStandaloneHullTop(modelDir, rig);
        Console.WriteLine($"Built High-Res Industrial Avenger Upper Hull -> {rep.HullTopSubmodelPath}");
        Console.WriteLine($"  Missile Sub-Model:  {rep.MissileSubmodelPath} ({rep.LaunchableMissileCount} launchable instances)");
        Console.WriteLine($"  Textures Generated: {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        Console.WriteLine($"  Elements: {rep.TotalElements:N0} ({rep.DorsalVlsBayCount} dorsal VLS bays, {rep.LateralSalvoBayCount} lateral salvo bays, {rep.PointDefenseCasemateCount} 2-axis PD turrets)");
        return 0;
    }

    case "avenger-missile":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Avenger Class Battlecruiser"))!;
        var rep = AvengerMissileBuilder.BuildStandaloneMissile(modelDir);
        Console.WriteLine($"Built Standalone Launchable Avenger Cruise Missile -> {rep.MissileSubmodelPath}");
        Console.WriteLine($"  Elements: {rep.TotalElements:N0} | Length: {rep.LengthMeters:0.00}m | Max Radius: {rep.MaxRadiusMeters:0.00}m");
        return 0;
    }

    case "avenger-bridge":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Avenger Class Battlecruiser"))!;
        var rep = AvengerBridgeBuilder.BuildStandaloneBridge(modelDir);
        Console.WriteLine($"Built Hero Flagship Avenger Command Bridge -> {rep.BridgeSubmodelPath}");
        Console.WriteLine($"  Textures Generated: {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        Console.WriteLine($"  Elements: {rep.TotalElements:N0} ({rep.ParabolicDishCount} concave 3D parabolic dishes, {rep.CiwsTurretCount} wing CIWS turrets)");
        return 0;
    }

    case "avenger-hellgun":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Avenger Class Battlecruiser"))!;
        var rep = AvengerHellgunBuilder.BuildStandaloneHellgun(modelDir);
        Console.WriteLine($"Built Articulated Dual-Railgun Avenger Hellgun -> {rep.ShowcaseSubmodelPath}");
        Console.WriteLine($"  Rig Sub-Models: Base + Turret (yaw) + Barrels (pitch+yaw)");
        Console.WriteLine($"  Textures Generated: {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        Console.WriteLine($"  Total Elements: {rep.TotalElements:N0}");
        return 0;
    }

    case "export-blend":
    {
        string? input = GetArg("--in");
        if (string.IsNullOrWhiteSpace(input) || !File.Exists(input))
        {
            Console.Error.WriteLine("Missing or invalid --in <model.tdcad|model.ldr|model.mpd>");
            return 2;
        }

        string fullInput = Path.GetFullPath(input);
        string output = Path.GetFullPath(GetArg("--out", Path.ChangeExtension(fullInput, ".blend"))!);
        string ext = Path.GetExtension(fullInput).ToLowerInvariant();

        Tdcad.Core.Document.TdcadDocument doc;
        string? baseDir = Path.GetDirectoryName(fullInput);

        if (ext is ".ldr" or ".mpd" or ".dat")
        {
            var (tdcadSrc, _, rep) = LDrawConverter.ConvertModelToTdcad(fullInput, opts);
            if (HasFlag("--save-tdcad"))
            {
                string tdcadOut = Path.ChangeExtension(output, ".tdcad");
                File.WriteAllText(tdcadOut, tdcadSrc, new UTF8Encoding(false));
            }
            doc = TdcadParser.Parse(tdcadSrc, fullInput);
            Console.WriteLine($"Converted LDraw '{Path.GetFileName(fullInput)}': {rep.FinalFaces:N0} faces | Bounds: {rep.BoundsMeters.Size.X:0.0}W x {rep.BoundsMeters.Size.Y:0.0}H x {rep.BoundsMeters.Size.Z:0.0}L");
        }
        else
        {
            string tdcadSrc = File.ReadAllText(fullInput);
            doc = TdcadParser.Parse(tdcadSrc, fullInput);
        }

        var scene = SceneBuilder.Build(doc);
        string engineArg = GetArg("--engine", "cycles")!;
        var blendOpts = new BlenderExportOptions
        {
            ModelName = Path.GetFileNameWithoutExtension(output),
            RenderEngine = engineArg.Equals("eevee", StringComparison.OrdinalIgnoreCase)
                ? BlenderRenderEngine.Eevee
                : BlenderRenderEngine.Cycles,
            SplitObjectsByLayer = !HasFlag("--single-mesh"),
            IncludeCameraAndLighting = !HasFlag("--no-studio"),
            IncludeAnchorsAndLines = !HasFlag("--no-anchors"),
            PackTextures = !HasFlag("--no-pack"),
            BlenderExecutablePath = GetArg("--blender")
        };

        var result = await BlenderExporter.ExportBlendAsync(scene, output, null, baseDir, blendOpts);
        if (!result.Success)
        {
            Console.Error.WriteLine($"Blender export failed: {result.ErrorMessage}");
            if (!string.IsNullOrWhiteSpace(result.LogOutput))
                Console.Error.WriteLine(result.LogOutput);
            return 1;
        }

        double kb = File.Exists(result.OutputPath) ? new FileInfo(result.OutputPath).Length / 1024.0 : 0.0;
        Console.WriteLine($"Exported Blender scene: {result.OutputPath} ({kb:0.#} KB) [Blender {result.BlenderVersion}]");
        Console.WriteLine($"  Meshes: {result.MeshObjectCount} | Polygons: {result.PolygonCount:N0} | Materials: {result.MaterialCount} | Packed Textures: {result.PackedTextureCount}");
        return 0;
    }

    default:
        Console.Error.WriteLine($"Unknown command '{command}'.");
        PrintHelp();
        return 2;
}

static void PrintHelp()
{
    Console.WriteLine("""
        TDCAD LDraw Parts, Primitives & Model Converter CLI

        Usage:
          dotnet run --project src/Tdcad.LDrawCli -- library [--ldraw ldraw] [--out ldraw_tdcad] [--pattern "*.dat"] [--for-model <path.ldr>] [--max N] [--scale 0.01] [--keep-studs]
          dotnet run --project src/Tdcad.LDrawCli -- model --in <model.ldr> [--out <model.tdcad>] [--ldraw ldraw] [--scale 0.10] [--keep-studs] [--no-weld] [--submodels] [--raw-materials]
          dotnet run --project src/Tdcad.LDrawCli -- export-blend --in <model.tdcad|model.ldr|model.mpd> [--out <model.blend>] [--ldraw ldraw] [--scale 0.10] [--engine cycles|eevee] [--single-mesh] [--no-studio] [--no-anchors] [--save-tdcad]
          dotnet run --project src/Tdcad.LDrawCli -- avenger-modernize [--in "Models\Avenger Class Battlecruiser\Avenger.ldr"] [--out "Models\Avenger Class Battlecruiser\Avenger_Modernized.tdcad"] [--ldraw ldraw] [--scale 0.10]
          dotnet run --project src/Tdcad.LDrawCli -- avenger-engine [--dir "Models\Avenger Class Battlecruiser"]
          dotnet run --project src/Tdcad.LDrawCli -- avenger-hull-bottom [--dir "Models\Avenger Class Battlecruiser"]
          dotnet run --project src/Tdcad.LDrawCli -- avenger-hull-top [--dir "Models\Avenger Class Battlecruiser"]
          dotnet run --project src/Tdcad.LDrawCli -- avenger-missile [--dir "Models\Avenger Class Battlecruiser"]
          dotnet run --project src/Tdcad.LDrawCli -- avenger-bridge [--dir "Models\Avenger Class Battlecruiser"]
          dotnet run --project src/Tdcad.LDrawCli -- avenger-hellgun [--dir "Models\Avenger Class Battlecruiser"]
        """);
}
