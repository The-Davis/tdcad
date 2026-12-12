using System.Globalization;
using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.FilmStudio;
using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Interop.SourceEngine;
using Tdcad.Core.Parser;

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
List<string> GetAllArgs(string name)
{
    var list = new List<string>();
    for (int i = 1; i < args.Length - 1; i++)
        if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase))
            list.Add(args[i + 1]);
    return list;
}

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
    PreserveExternalSubmodelRefs = HasFlag("--preserve-refs"),
    CenterModelOnOrigin = !HasFlag("--preserve-refs") && !HasFlag("--no-center"),
    KeepLayerPerSubmodel = true,
    HollowInterior = HasFlag("--hollow"),
    HollowResolution = int.TryParse(GetArg("--hollow-res", "1024"), out int hr) ? Math.Clamp(hr, 256, 2048) : 1024
};
string? inlinePartsArg = GetArg("--inline-parts");
if (!string.IsNullOrWhiteSpace(inlinePartsArg))
{
    foreach (string p in inlinePartsArg.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        opts.InlineParts.Add(p);
}
foreach (string sub in GetAllArgs("--part-sub"))
{
    int eq = sub.IndexOf('=');
    if (eq > 0 && eq < sub.Length - 1)
        opts.PartSubstitutions[sub[..eq].Trim()] = sub[(eq + 1)..].Trim();
}
foreach (string ex in GetAllArgs("--exclude-submodel"))
{
    if (!string.IsNullOrWhiteSpace(ex))
        opts.ExcludedSubmodels.Add(ex.Trim());
}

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
        if (rep.HollowedFacesRemoved > 0)
            Console.WriteLine($"  Interior Hollowed: -{rep.HollowedFacesRemoved} occluded faces removed");
        Console.WriteLine($"  Bounds (m): {rep.BoundsMeters.Size.X:0.00} W x {rep.BoundsMeters.Size.Y:0.00} H x {rep.BoundsMeters.Size.Z:0.00} L");
        if (rep.MissingParts.Count > 0)
            Console.WriteLine($"  Missing Parts ({rep.MissingParts.Count}): {string.Join(", ", rep.MissingParts)}");
        return 0;
    }

    case "folder":
    {
        string? inDir = GetArg("--in");
        if (string.IsNullOrWhiteSpace(inDir) || !Directory.Exists(inDir))
        {
            Console.Error.WriteLine("Missing or invalid --in <directory>");
            return 2;
        }
        string outDir = GetArg("--out", inDir)!;
        var rep = LDrawConverter.ConvertModelDirectoryPreservingRefs(inDir, outDir, opts);
        Console.WriteLine($"Converted {rep.FilesConverted} .ldr/.dat files -> {outDir} (Preserved {rep.TotalSubmodelRefsEmitted} external sub-model REF links)");
        foreach (string f in rep.OutputFiles)
            Console.WriteLine("  " + Path.GetFileName(f));
        if (rep.FailedCount > 0)
        {
            Console.WriteLine($"Failed: {rep.FailedCount}");
            foreach (string e in rep.Errors) Console.WriteLine("  " + e);
            return 1;
        }
        return 0;
    }

    case "avenger-modernize":
    {
        string input = GetArg("--in", Path.Combine("Models", "Starships", "Avenger Class Battlecruiser", "Avenger.ldr"))!;
        string output = GetArg("--out", Path.Combine("Models", "Starships", "Avenger Class Battlecruiser", "Avenger_Modernized.tdcad"))!;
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
        string modelDir = GetArg("--dir", Path.Combine("Models", "Starships", "Avenger Class Battlecruiser"))!;
        var rep = AvengerEngineBuilder.BuildStandaloneEngine(modelDir);
        Console.WriteLine($"Built High-Res Industrial Avenger Engine -> {rep.EngineSubmodelPath}");
        Console.WriteLine($"  Textures Generated: {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        Console.WriteLine($"  Elements: {rep.TotalElements:N0} ({rep.NacelleCount} industrial nacelles, {rep.ReactorTurbineCount} recessed reactor turbines)");
        return 0;
    }

    case "avenger-hull-bottom":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Starships", "Avenger Class Battlecruiser"))!;
        var rep = AvengerHullBottomBuilder.BuildStandaloneHullBottom(modelDir);
        Console.WriteLine($"Built High-Res Industrial Avenger Lower Hull -> {rep.HullBottomSubmodelPath}");
        Console.WriteLine($"  Textures Generated: {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        Console.WriteLine($"  Elements: {rep.TotalElements:N0} ({rep.VentralEmitterCount} recessed ventral emitters, monolithic lofted armor hull)");
        return 0;
    }

    case "avenger-hull-top":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Starships", "Avenger Class Battlecruiser"))!;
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
        string modelDir = GetArg("--dir", Path.Combine("Models", "Starships", "Avenger Class Battlecruiser"))!;
        var rep = AvengerMissileBuilder.BuildStandaloneMissile(modelDir);
        Console.WriteLine($"Built Standalone Launchable Avenger Cruise Missile -> {rep.MissileSubmodelPath}");
        Console.WriteLine($"  Elements: {rep.TotalElements:N0} | Length: {rep.LengthMeters:0.00}m | Max Radius: {rep.MaxRadiusMeters:0.00}m");
        return 0;
    }

    case "avenger-bridge":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Starships", "Avenger Class Battlecruiser"))!;
        var rep = AvengerBridgeBuilder.BuildStandaloneBridge(modelDir);
        Console.WriteLine($"Built Hero Flagship Avenger Command Bridge -> {rep.BridgeSubmodelPath}");
        Console.WriteLine($"  Textures Generated: {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        Console.WriteLine($"  Elements: {rep.TotalElements:N0} ({rep.ParabolicDishCount} concave 3D parabolic dishes, {rep.CiwsTurretCount} wing CIWS turrets)");
        return 0;
    }

    case "avenger-hellgun":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Starships", "Avenger Class Battlecruiser"))!;
        var rep = AvengerHellgunBuilder.BuildStandaloneHellgun(modelDir);
        Console.WriteLine($"Built Articulated Dual-Railgun Avenger Hellgun -> {rep.ShowcaseSubmodelPath}");
        Console.WriteLine($"  Rig Sub-Models: Base + Turret (yaw) + Barrels (pitch+yaw)");
        Console.WriteLine($"  Textures Generated: {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        Console.WriteLine($"  Total Elements: {rep.TotalElements:N0}");
        return 0;
    }

    case "kirov-head":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Starships", "Kirov Class Destroyer"))!;
        var rep = KirovHeadBuilder.BuildStandaloneHead(modelDir);
        Console.WriteLine($"Built High-Res Articulated Kirov Hammerhead Bow -> {rep.HeadSubmodelPath}");
        Console.WriteLine($"  Textures Generated: {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        Console.WriteLine($"  Elements: {rep.TotalElements:N0} ({rep.ArticulatedTurretCount} 2-axis turrets, {rep.VlsPodCount} hinged cobalt VLS pods)");
        return 0;
    }

    case "kirov-spine":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Starships", "Kirov Class Destroyer"))!;
        var rep = KirovSpineBuilder.BuildStandaloneSpines(modelDir);
        Console.WriteLine($"Built High-Res Articulated Kirov Armored Midship Spine ->");
        Console.WriteLine($"  Port Half:      {rep.Spine1SubmodelPath} ({rep.Spine1Elements:N0} elements)");
        Console.WriteLine($"  Starboard+Core: {rep.Spine2SubmodelPath} ({rep.Spine2Elements:N0} elements)");
        Console.WriteLine($"  Textures Generated: {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        Console.WriteLine($"  Armament: {rep.ArticulatedTurretCount} 2-axis turrets, {rep.TorpedoCasemateCount} twin-cell broadside torpedo casemates");
        return 0;
    }

    case "kirov-top-bottomdeck":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Starships", "Kirov Class Destroyer"))!;
        var rep = KirovTopBottomDeckBuilder.BuildStandaloneDeck(modelDir);
        Console.WriteLine($"Built High-Res Articulated Kirov Dorsal/Ventral Citadel Deck -> {rep.DeckSubmodelPath}");
        Console.WriteLine($"  Textures Generated: {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        Console.WriteLine($"  Elements: {rep.TotalElements:N0} ({rep.ArticulatedTurretCount} 2-axis turrets, {rep.VlsPodCount} corner 8-cell VLS drums)");
        return 0;
    }

    case "kirov-side-decks":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Starships", "Kirov Class Destroyer"))!;
        var rep = KirovSideDeckBuilder.BuildStandaloneSideDecks(modelDir);
        Console.WriteLine($"Built High-Res Articulated Kirov 37-deg Broadside Wing Decks ->");
        Console.WriteLine($"  Left-Chine  (side-deckl): {rep.SideDeckLeftPath} ({rep.SideDeckLeftElements:N0} elements)");
        Console.WriteLine($"  Right-Chine (side-deckr): {rep.SideDeckRightPath} ({rep.SideDeckRightElements:N0} elements)");
        Console.WriteLine($"  Textures Generated: {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        Console.WriteLine($"  Armament per deck (4x ship-wide): {rep.ArticulatedTurretCountPerDeck} 2-axis twin turrets, {rep.TorpedoDrumCountPerDeck} 4-cell torpedo drums");
        return 0;
    }

    case "kirov-rear":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Starships", "Kirov Class Destroyer"))!;
        var rep = KirovRearBuilder.BuildStandaloneRear(modelDir);
        Console.WriteLine($"Built Final Stage 5 Kirov Aft Reactor Core, Stern Drive & Mid-Aft CIC Superstructure ->");
        Console.WriteLine($"  Rear Skeleton: {rep.RearSkeletonSubmodelPath} ({rep.RearSkeletonElements:N0} elements)");
        Console.WriteLine($"  Rear Assembly: {rep.RearSubmodelPath} ({rep.RearElements:N0} elements)");
        Console.WriteLine($"  Textures Generated: {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        Console.WriteLine($"  Systems: {rep.MainEngineNozzleCount} fusion drive nozzles, {rep.ArticulatedTurretCount} 2-axis PD turrets");
        return 0;
    }

    case "piranha-hound":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Aerospace", "Fighters", "F-16 Piranha Superiority Fighter"))!;
        var rep = PiranhaHoundBuilder.BuildStandaloneHound(modelDir);
        Console.WriteLine($"Built High-Res Aerospace F-16 Piranha Hound Missile -> {rep.MissileSubmodelPath}");
        Console.WriteLine($"  Textures Generated: {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        Console.WriteLine($"  Elements: {rep.TotalElements:N0} | Length: {rep.LengthMeters:0.00} m | Fin Span: {rep.FinSpanMeters:0.00} m");
        return 0;
    }

    case "piranha-wings":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Aerospace", "Fighters", "F-16 Piranha Superiority Fighter"))!;
        var rep = PiranhaWingBuilder.BuildStandaloneWingsAndGear(modelDir);
        Console.WriteLine($"Built Avenger-Faction Forward-Swept F-16 Piranha Wings & Wing-Mounted Landing Gear ->");
        Console.WriteLine($"  Left/Right Flight (Retracted): {Path.GetFileName(rep.LeftWingRetractedPath)} / {Path.GetFileName(rep.RightWingRetractedPath)} ({rep.LeftWingElements:N0} elements each)");
        Console.WriteLine($"  Left/Right Landed (GearDown):  {Path.GetFileName(rep.LeftWingExtendedPath)} / {Path.GetFileName(rep.RightWingExtendedPath)}");
        Console.WriteLine($"  Wing Gear Sub-Models:          {Path.GetFileName(rep.GearExtendedSubmodelPath)} ({rep.GearExtendedElements}) & {Path.GetFileName(rep.GearRetractedSubmodelPath)} ({rep.GearRetractedElements})");
        Console.WriteLine($"  Textures Generated:            {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        return 0;
    }

    case "piranha-body":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Aerospace", "Fighters", "F-16 Piranha Superiority Fighter"))!;
        var rep = PiranhaBodyBuilder.BuildStandaloneBodyAndNoseGear(modelDir);
        Console.WriteLine($"Built Avenger-Faction Aerodynamic F-16 Piranha Fuselage & Retractable Nose Gear ->");
        Console.WriteLine($"  Flight Body (Closed Canopy/Gear): {Path.GetFileName(rep.BodyFlightPath)} ({rep.BodyFlightElements:N0} elements)");
        Console.WriteLine($"  Parked Body (Open Canopy/Gear):   {Path.GetFileName(rep.BodyParkedPath)} ({rep.BodyParkedElements:N0} elements)");
        Console.WriteLine($"  Nose Gear Sub-Models:             {Path.GetFileName(rep.NoseGearExtendedPath)} ({rep.NoseGearExtendedElements}) & {Path.GetFileName(rep.NoseGearRetractedPath)} ({rep.NoseGearRetractedElements})");
        Console.WriteLine($"  Textures Generated:               {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        return 0;
    }

    case "partisan-guns":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Vehicles", "Wheeled", "Partisan AA Vehicle"))!;
        var rep = PartisanGunBuilder.BuildStandaloneGunPods(modelDir);
        Console.WriteLine($"Built High-Res Urban-Camo Partisan Quad-Autocannon Gun Pods ->");
        Console.WriteLine($"  Left/Right Pods:   {Path.GetFileName(rep.LeftGunPath)} & {Path.GetFileName(rep.RightGunPath)} ({rep.ElementsPerPod:N0} elements each; {rep.BarrelClusterElements} rotating barrel-cluster elements)");
        Console.WriteLine($"  Total Length:      {rep.TotalLengthMeters:0.00} m");
        Console.WriteLine($"  Textures Generated:{rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        return 0;
    }

    case "partisan-turret":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Vehicles", "Wheeled", "Partisan AA Vehicle"))!;
        var rep = PartisanTurretBuilder.BuildStandaloneTurret(modelDir);
        Console.WriteLine($"Built High-Res Urban-Camo Partisan AA Turret & 2-Axis Radar -> {Path.GetFileName(rep.TurretPath)}");
        Console.WriteLine($"  Elements:           {rep.TotalElements:N0} (Radar Pedestal: {rep.RadarPedestalElements}, Radar Dish: {rep.RadarDishElements})");
        Console.WriteLine($"  New Textures Added: {rep.NewTextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        return 0;
    }

    case "partisan-chassis":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Vehicles", "Wheeled", "Partisan AA Vehicle"))!;
        var rep = PartisanChassisBuilder.BuildStandaloneChassis(modelDir);
        Console.WriteLine($"Built High-Res Urban-Camo Partisan 6x6 Armored Chassis & Heavy Off-Road Tires -> {Path.GetFileName(rep.ChassisPath)}");
        Console.WriteLine($"  Elements:           {rep.TotalElements:N0} (Articulated Wheel Submodel: {rep.WheelSubmodelElements}, Tire Radius: {rep.WheelRadiusMeters:0.000} m)");
        Console.WriteLine($"  New Textures Added: {rep.NewTextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        return 0;
    }

    case "arrow4-missile":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Vehicles", "Tracked", "Arrow IV Assault Vehicle"))!;
        var rep = Arrow4MissileBuilder.BuildStandaloneMissiles(modelDir);
        Console.WriteLine($"Built High-Res Arrow IV Heavy Artillery Homing Missiles ->");
        Console.WriteLine($"  Deployed / Stowed:  {Path.GetFileName(rep.DeployedMissilePath)} & {Path.GetFileName(rep.StowedMissilePath)}");
        Console.WriteLine($"  Elements:           {rep.TotalElements:N0} (Tail Fin Submodel: {rep.TailFinElements}, Canard Submodel: {rep.CanardFinElements})");
        Console.WriteLine($"  Dimensions:         {rep.TotalLengthMeters:0.00} m L x {rep.BodyDiameterMeters:0.00} m Dia (Deployed Fin Span: {rep.DeployedFinSpanMeters:0.00} m)");
        Console.WriteLine($"  Textures Generated: {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        return 0;
    }

    case "arrow4-racks":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Vehicles", "Tracked", "Arrow IV Assault Vehicle"))!;
        var rep = Arrow4RackBuilder.BuildStandaloneRacks(modelDir);
        Console.WriteLine($"Built High-Res Muddy-Camo Arrow IV Missile Launcher Racks ->");
        Console.WriteLine($"  Closed Upper/Lower: {Path.GetFileName(rep.UpperRackPath)} & {Path.GetFileName(rep.LowerRackPath)} ({rep.ElementsPerTube:N0} elements/tube)");
        Console.WriteLine($"  Open Upper/Lower:   {Path.GetFileName(rep.UpperRackOpenPath)} & {Path.GetFileName(rep.LowerRackOpenPath)} (Front Door: {rep.FrontDoorElements}, Rear Door: {rep.RearDoorElements})");
        Console.WriteLine($"  New Textures Added: {rep.NewTextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        return 0;
    }

    case "arrow4-chassis":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Vehicles", "Tracked", "Arrow IV Assault Vehicle"))!;
        var rep = Arrow4ChassisBuilder.BuildStandaloneChassis(modelDir);
        Console.WriteLine($"Built High-Res Muddy-Camo Arrow IV Heavy Tracked Chassis -> {Path.GetFileName(rep.ChassisPath)}");
        Console.WriteLine($"  Elements:           {rep.TotalElements:N0} ({rep.RoadwheelCount} roadwheels, {rep.SprocketCount} sprockets, {rep.TrackLinkCount} articulated track links, perimeter {rep.TrackLoopPerimeterMeters:0.00} m)");
        Console.WriteLine($"  New Textures Added: {rep.NewTextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        return 0;
    }

    case "atlas-foot":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Mechs", "Assault", "Atlas"))!;
        var rep = AtlasFootBuilder.BuildStandaloneFoot(modelDir);
        Console.WriteLine($"Built High-Res Concept-Art Metallic AS7-D Atlas Armored Foot -> {Path.GetFileName(rep.FootPath)}");
        Console.WriteLine($"  Elements:           {rep.TotalElements:N0} ({rep.ToeCount} distinct armored toes, Ankle Gear: {rep.AnkleGearElements} els, Drive Pinion: {rep.PinionGearElements} els)");
        Console.WriteLine($"  Textures Generated: {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        return 0;
    }

    case "atlas-lowerleg":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Mechs", "Assault", "Atlas"))!;
        var rep = AtlasLowerLegBuilder.BuildStandaloneLowerLeg(modelDir);
        Console.WriteLine($"Built High-Res Concept-Art Metallic AS7-D Atlas Lower Leg -> {Path.GetFileName(rep.LowerLegPath)}");
        Console.WriteLine($"  Elements:           {rep.TotalElements:N0} (Knee Actuator Rotor: {rep.KneeRotorElements} els)");
        Console.WriteLine($"  New Textures Added: {rep.NewTextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        return 0;
    }

    case "atlas-upperlegs":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Mechs", "Assault", "Atlas"))!;
        var rep = AtlasUpperLegBuilder.BuildBothUpperLegs(modelDir);
        Console.WriteLine($"Built High-Res Concept-Art Metallic AS7-D Atlas Upper Legs (Ball-and-Socket Hip + Wide Stance) ->");
        Console.WriteLine($"  Left Upper Leg:     {Path.GetFileName(rep.LeftUpperLegPath)} ({rep.LeftTotalElements:N0} elements)");
        Console.WriteLine($"  Right Upper Leg:    {Path.GetFileName(rep.RightUpperLegPath)} ({rep.RightTotalElements:N0} elements)");
        Console.WriteLine($"  Hip Ball-Socket:    {rep.HipJointElements} elements | Wide Stance Spacing: {rep.WideStanceHalfSpacingMeters * 2.0:0.000} m");
        Console.WriteLine($"  New Textures Added: {rep.NewTextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        return 0;
    }

    case "atlas-hips":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Mechs", "Assault", "Atlas"))!;
        var rep = AtlasHipsBuilder.BuildStandaloneHips(modelDir);
        Console.WriteLine($"Built High-Res Concept-Art Metallic AS7-D Atlas Widened Hips, Waist & Lowered Keel -> {Path.GetFileName(rep.HipsPath)}");
        Console.WriteLine($"  Elements:           {rep.TotalElements:N0} (Waist Turntable: {rep.WaistTurntableElements} els)");
        Console.WriteLine($"  Dimensions:         Width {rep.PelvisWidthMeters:0.00} m | Vertical Keel Depth {rep.LoweredKeelDepthMeters:0.00} m");
        Console.WriteLine($"  New Textures Added: {rep.NewTextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        return 0;
    }

    case "atlas-torso":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Mechs", "Assault", "Atlas"))!;
        var rep = AtlasTorsoBuilder.BuildStandaloneTorso(modelDir);
        Console.WriteLine($"Built High-Res Concept-Art Metallic AS7-D Atlas Torso, Death's-Head Skull & Weapons -> {Path.GetFileName(rep.TorsoPath)}");
        Console.WriteLine($"  Elements:           {rep.TotalElements:N0} (Skull: {rep.SkullHeadElements}, Waist Gears: {rep.WaistGearElements}, LRM-10: {rep.Lrm10PodElements}, SRM-6: {rep.Srm6PodElements})");
        Console.WriteLine($"  New Textures Added: {rep.NewTextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        return 0;
    }

    case "atlas-shoulders":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Mechs", "Assault", "Atlas"))!;
        var rep = AtlasShoulderBuilder.BuildBothShoulders(modelDir);
        Console.WriteLine($"Built High-Res Concept-Art Metallic AS7-D Atlas Heavy Shoulder Pauldrons ->");
        Console.WriteLine($"  Left Shoulder:      {Path.GetFileName(rep.LeftShoulderPath)} ({rep.LeftTotalElements:N0} elements)");
        Console.WriteLine($"  Right Shoulder:     {Path.GetFileName(rep.RightShoulderPath)} ({rep.RightTotalElements:N0} elements)");
        Console.WriteLine($"  Shoulder Joint:     {rep.ShoulderJointElements} elements | New Textures Added: {rep.NewTextureFilesGenerated} PNGs");
        return 0;
    }

    case "atlas-arms":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Mechs", "Assault", "Atlas"))!;
        var rep = AtlasArmBuilder.BuildAllArms(modelDir);
        Console.WriteLine($"Built High-Res Concept-Art Metallic AS7-D Atlas Upper/Lower Arms & Medium Laser ->");
        Console.WriteLine($"  Upper Arms (L/R):   {Path.GetFileName(rep.LeftUpperArmPath)} / {Path.GetFileName(rep.RightUpperArmPath)} ({rep.UpperArmElements:N0} els, Elbow Rotor: {rep.ElbowRotorElements} els)");
        Console.WriteLine($"  Lower Arm Gauntlet: {Path.GetFileName(rep.LowerArmPath)} ({rep.LowerArmElements:N0} els, Medium Laser Pod: {rep.MediumLaserElements} els)");
        Console.WriteLine($"  New Textures Added: {rep.NewTextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        return 0;
    }

    case "atlas-hands-ams":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Mechs", "Assault", "Atlas"))!;
        var rep = AtlasHandsAndAmsBuilder.BuildHandsAndAms(modelDir);
        Console.WriteLine($"Built Dark-Metallic AS7-D Atlas Anti-Missile System & Articulated Battle-Fists ->");
        Console.WriteLine($"  AMS Defense Pod:    {Path.GetFileName(rep.AmsPath)} ({rep.AmsElements:N0} els, Radar Turret: {rep.AmsRadarElements} els)");
        Console.WriteLine($"  Battle-Fists (L/R): {Path.GetFileName(rep.LeftHandPath)} / {Path.GetFileName(rep.RightHandPath)} ({rep.HandElementsPerSide:N0} els each)");
        Console.WriteLine($"  New Textures Added: {rep.NewTextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        return 0;
    }

    case "atlas-pose":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Mechs", "Assault", "Atlas"))!;
        string poseName = GetArg("--pose", "hero")!.ToLowerInvariant();
        var pose = poseName == "neutral" ? AtlasMechPose.NeutralStanding : AtlasMechPose.ConceptArtHero;
        string outFile = GetArg("--out", poseName == "neutral" ? "AtlasMW4_NeutralRigged.tdcad" : AtlasMechRig.HeroPoseFileName)!;
        string path = AtlasMechRig.ExportPosedAtlasAssembly(modelDir, pose, outFile);
        Console.WriteLine($"Exported Fully Rigged AS7-D Atlas Pose ({poseName}) -> {path}");
        return 0;
    }

    case "atlas-carrier":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Starships", "Atlas Class Carrier"))!;
        double bowOpen = double.TryParse(GetArg("--bow-open", "1.0"), NumberStyles.Float, CultureInfo.InvariantCulture, out double bd) ? bd : 1.0;
        double wingOpen = double.TryParse(GetArg("--wing-open", "1.0"), NumberStyles.Float, CultureInfo.InvariantCulture, out double wd) ? wd : 1.0;
        var rep = AtlasCarrierBuilder.BuildStandaloneCarrier(modelDir, new AtlasCarrierRigOptions(bowOpen, wingOpen, wingOpen));
        Console.WriteLine($"Built Reimagined Avenger-Faction Atlas Class Carrier -> {rep.CarrierPath}");
        Console.WriteLine($"  Half-Open Pose:     {rep.HalfOpenCarrierPath}");
        Console.WriteLine($"  Closed Pose:        {rep.ClosedCarrierPath}");
        Console.WriteLine($"  Submodels:          {rep.SubmodelFiles.Count} modular .tdcad files ({rep.HangarBayCount} garage-door bays, {rep.TotalDoorSlats} slats, {rep.NacelleCount} nacelles, {rep.PointDefenseTurretCount} PD turrets)");
        Console.WriteLine($"  Textures Generated: {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        return 0;
    }

    case "weapons-clan":
    {
        string weaponsDir = GetArg("--dir", Path.Combine("Models", "Weapons"))!;
        var rep = ClanWeaponBuilder.BuildAllWeapons(weaponsDir);
        Console.WriteLine($"Built {rep.WeaponFiles.Count} Reusable Aerospace Weapons -> {rep.WeaponsDirectory}");
        foreach (string wf in rep.WeaponFiles)
            Console.WriteLine("  " + wf);
        Console.WriteLine($"  Textures Generated: {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        return 0;
    }

    case "sabutai-modernize":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Aerospace", "Fighters", "Sabutai"))!;
        string weaponsDir = GetArg("--weapons-dir", Path.Combine("Models", "Weapons"))!;
        var rep = SabutaiBuilder.BuildModernizedSabutai(modelDir, weaponsDir);
        Console.WriteLine($"Built Modernized Aerodynamic Sabutai Heavy OmniFighter -> {rep.FlightPath}");
        Console.WriteLine($"  Landed Pose:        {rep.LandedPath}");
        Console.WriteLine($"  Color Variants:     {string.Join(", ", rep.VariantPaths.Select(Path.GetFileName))}");
        Console.WriteLine($"  Airframe Submodels: {rep.SubmodelFiles.Count} modular .tdcad files | Reusable Weapons -> {rep.WeaponsDirectory}");
        Console.WriteLine($"  Textures Generated: {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        return 0;
    }

    case "weapons-is":
    {
        string weaponsDir = GetArg("--dir", Path.Combine("Models", "Weapons"))!;
        var rep = InnerSphereWeaponBuilder.BuildAllWeapons(weaponsDir);
        Console.WriteLine($"Built {rep.WeaponFiles.Count} Reusable Inner Sphere Aerospace Weapons -> {rep.WeaponsDirectory}");
        foreach (string wf in rep.WeaponFiles)
            Console.WriteLine("  " + wf);
        Console.WriteLine($"  Textures Generated: {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        return 0;
    }

    case "sparrowhawk-modernize":
    {
        string modelDir = GetArg("--dir", Path.Combine("Models", "Aerospace", "Fighters", "Sparrowhawk"))!;
        string weaponsDir = GetArg("--weapons-dir", Path.Combine("Models", "Weapons"))!;
        var rep = SparrowhawkBuilder.BuildModernizedSparrowhawk(modelDir, weaponsDir);
        Console.WriteLine($"Built Modernized SPR-H5 Sparrowhawk Interceptor -> {rep.FlightPath}");
        Console.WriteLine($"  Landed Pose:        {rep.LandedPath}");
        Console.WriteLine($"  Airframe Submodels: {rep.SubmodelFiles.Count} modular .tdcad files | Reusable Weapons -> {rep.WeaponsDirectory}");
        Console.WriteLine($"  Textures Generated: {rep.TextureFilesGenerated} PNGs in {rep.TexturesDirectory}");
        return 0;
    }

    case "registry":
    {
        string sub = args.Length > 1 ? args[1].ToLowerInvariant() : "list";
        string modelsDir = GetArg("--models-dir", ModelRegistry.ResolveModelsDirectory(Environment.CurrentDirectory))!;
        string regPath = Path.Combine(modelsDir, ModelRegistry.DefaultFileName);

        if (sub == "sync")
        {
            var reg = ModelRegistry.CreateBuiltInDefault();
            reg.SaveToFile(regPath);
            Console.WriteLine($"Synced TDCAD Model Registry -> {regPath} ({reg.Models.Count} models, schema v{reg.SchemaVersion})");
            sub = "list";
        }

        if (sub == "init")
        {
            var reg = ModelRegistry.CreateBuiltInDefault();
            foreach (var entry in reg.Models)
            {
                string abs = reg.ResolveAbsoluteModelPath(entry.Id, modelsDir);
                if (File.Exists(abs))
                {
                    entry.CadDimensions = ModelRegistry.MeasureModelFile(abs);
                    if (entry.Id.Equals("kirov_destroyer", StringComparison.OrdinalIgnoreCase))
                    {
                        // Calibrate Kirov's exact canonical length to Avenger's exact CAD scale (same scale!)
                        var avenger = reg.GetById("avenger_battlecruiser");
                        double mPerCad = avenger is not null ? avenger.RealMetersPerCadUnit : ScaleConversionRules.StarshipCad010ToRealMeters;
                        entry.CanonicalLengthMeters = System.Math.Round(entry.CadDimensions.LengthZ * mPerCad, 1);
                    }
                }
            }
            reg.SaveToFile(regPath);
            Console.WriteLine($"Initialized & measured TDCAD Model Registry -> {regPath}");
            sub = "list";
        }

        if (sub == "list")
        {
            var reg = File.Exists(regPath) ? ModelRegistry.LoadFromFile(regPath) : ModelRegistry.CreateBuiltInDefault();
            Console.WriteLine($"TDCAD Model Registry ({reg.Models.Count} models, schema v{reg.SchemaVersion}) — Anchor: {reg.CanonicalAnchorId}");
            Console.WriteLine($"{"ID",-26} {"Display Name",-32} {"Class",-16} {"Flags",-6} {"CAD (W x H x L)",-22} {"Real Length",11} {"m/CAD",8} {"vs Avenger",11}");
            Console.WriteLine(new string('-', 138));
            foreach (var m in reg.Models)
            {
                string cad = $"{m.CadDimensions.WidthX:0.##} x {m.CadDimensions.HeightY:0.##} x {m.CadDimensions.LengthZ:0.##}";
                string flags = string.Concat(
                    m.Metadata.IsModernized ? 'M' : '-',
                    m.Metadata.RiggedForAnimation ? 'A' : '-',
                    m.Metadata.RiggedWithWeapons ? 'W' : '-',
                    m.Metadata.RiggedForDestruction ? 'D' : '-');
                double rel = reg.TryGetById(reg.CanonicalAnchorId, out _)
                    ? reg.GetRelativeScaleFactor(m.Id, reg.CanonicalAnchorId)
                    : 1.0;
                Console.WriteLine($"{m.Id,-26} {m.DisplayName,-32} {m.ScaleClass,-16} {flags,-6} {cad,-22} {m.CanonicalLengthMeters,9:0.0} m {m.RealMetersPerCadUnit,8:0.0000} {rel,10:0.0000}x");
            }
            return 0;
        }

        if (sub == "measure")
        {
            string? input = GetArg("--in");
            if (string.IsNullOrWhiteSpace(input) || !File.Exists(input))
            {
                Console.Error.WriteLine("Provide --in <model.tdcad>");
                return 2;
            }
            var dim = ModelRegistry.MeasureModelFile(input);
            Console.WriteLine($"Measured {Path.GetFileName(input)}: {dim.WidthX:0.###} W x {dim.HeightY:0.###} H x {dim.LengthZ:0.###} L (CAD units)");
            Console.WriteLine($"  At CapitalStarship 0.10 scale (x{ScaleConversionRules.StarshipCad010ToRealMeters:0.0000}): {dim.WidthX * ScaleConversionRules.StarshipCad010ToRealMeters:0.0} m W x {dim.HeightY * ScaleConversionRules.StarshipCad010ToRealMeters:0.0} m H x {dim.LengthZ * ScaleConversionRules.StarshipCad010ToRealMeters:0.0} m L");
            return 0;
        }

        if (sub == "batch-measure")
        {
            string? input = GetArg("--in");
            string? output = GetArg("--out");
            if (string.IsNullOrWhiteSpace(input) || !File.Exists(input) || string.IsNullOrWhiteSpace(output))
            {
                Console.Error.WriteLine("Provide --in <roots.json> --out <results.json>");
                return 2;
            }
            var rootPaths = System.Text.Json.JsonSerializer.Deserialize<List<string>>(File.ReadAllText(input)) ?? [];
            var results = new List<object>(rootPaths.Count);
            int failCount = 0;
            foreach (string relOrAbs in rootPaths)
            {
                string abs = Path.GetFullPath(relOrAbs);
                string dir = Path.GetDirectoryName(abs)!;
                var errors = new List<string>();
                var submodels = new List<string>();
                double wx = 0, hy = 0, lz = 0;
                try
                {
                    if (!File.Exists(abs))
                    {
                        errors.Add($"Missing root file: {abs}");
                    }
                    else
                    {
                        var doc = TdcadParser.Parse(File.ReadAllText(abs), abs);
                        if (doc.Diagnostics.Count > 0)
                            errors.Add($"Root diagnostics ({doc.Diagnostics.Count}): {doc.Diagnostics[0]}");
                        var refs = doc.Lines.Select(l => l.Element).OfType<RefElement>().Where(r => !r.IsInlineSubmodel).ToList();
                        foreach (string target in refs.Select(r => r.Target).Distinct(StringComparer.OrdinalIgnoreCase))
                        {
                            string refPath = Path.Combine(dir, target);
                            if (!File.Exists(refPath))
                                errors.Add($"Missing REF target: {target}");
                            else
                                submodels.Add(target);
                        }
                        foreach (string tdcadFile in Directory.GetFiles(dir, "*.tdcad"))
                        {
                            var sDoc = TdcadParser.Parse(File.ReadAllText(tdcadFile), tdcadFile);
                            if (sDoc.Diagnostics.Count > 0)
                                errors.Add($"{Path.GetFileName(tdcadFile)} diagnostics ({sDoc.Diagnostics.Count}): {sDoc.Diagnostics[0]}");
                        }
                        var dim = ModelRegistry.MeasureModelFile(abs);
                        wx = dim.WidthX; hy = dim.HeightY; lz = dim.LengthZ;
                        if (wx <= 0 || hy <= 0 || lz <= 0)
                            errors.Add($"Degenerate bounds: {wx} x {hy} x {lz}");
                    }
                }
                catch (Exception ex)
                {
                    errors.Add(ex.Message);
                }
                if (errors.Count > 0) failCount++;
                results.Add(new { path = relOrAbs, widthX = wx, heightY = hy, lengthZ = lz, submodels, errors });
            }
            File.WriteAllText(output, System.Text.Json.JsonSerializer.Serialize(results, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"Batch-measured {results.Count} models ({failCount} with errors) -> {output}");
            return failCount == 0 ? 0 : 1;
        }

        Console.Error.WriteLine($"Unknown registry subcommand '{sub}'. Use: init | list | measure | batch-measure | sync");
        return 2;
    }

    case "source-scan":
    {
        string gmodDir = GetArg("--gmod", @"C:\Program Files (x86)\Steam\steamapps\common\GarrysMod\garrysmod")!;
        string workshopDir = GetArg("--workshop", @"C:\Program Files (x86)\Steam\steamapps\workshop\content\4000")!;
        string? filter = GetArg("--filter");
        int maxCount = int.TryParse(GetArg("--max"), out int mc) ? mc : 50;

        var entries = SourceCatalogScanner.Scan(gmodDir, workshopDir, filter);
        Console.WriteLine($"Source Engine Catalog Scan ({entries.Count} matching packs, filter='{filter ?? "*"}'):");
        foreach (var e in entries.Take(maxCount))
        {
            Console.WriteLine($"  [{e.SourceKind,-13}] [{e.AddonId,-10}] {e.AddonName} ({e.ModelPaths.Count} mdls) -> {e.ArchivePath}");
            foreach (string m in e.ModelPaths.Take(8))
                Console.WriteLine($"      {m}");
            if (e.ModelPaths.Count > 8)
                Console.WriteLine($"      ... (+{e.ModelPaths.Count - 8} more)");
        }
        return 0;
    }

    case "source-import":
    {
        string? mdlPath = GetArg("--model");
        if (string.IsNullOrWhiteSpace(mdlPath))
        {
            Console.Error.WriteLine("Missing --model <models/.../char.mdl>");
            return 2;
        }
        string gmodDir = GetArg("--gmod", @"C:\Program Files (x86)\Steam\steamapps\common\GarrysMod\garrysmod")!;
        string? archive = GetArg("--archive");
        string? outDir = GetArg("--out");
        string? modelName = GetArg("--name");
        int skinIdx = int.TryParse(GetArg("--skin", "0"), out int si) ? si : 0;
        double yawDeg = double.TryParse(GetArg("--yaw", "0"), NumberStyles.Float, CultureInfo.InvariantCulture, out double yd) ? yd : 0.0;
        double unitScale = double.TryParse(GetArg("--scale", "0.0254"), NumberStyles.Float, CultureInfo.InvariantCulture, out double us) ? us : 0.0254;
        bool noNormals = HasFlag("--no-normals");

        string stem = string.IsNullOrWhiteSpace(modelName) ? Path.GetFileNameWithoutExtension(mdlPath) : modelName;
        outDir ??= Path.Combine("models", "Characters", stem);

        using var fs = new SourceFileSystem();
        if (!string.IsNullOrWhiteSpace(archive))
            fs.MountPath(archive);
        foreach (string extra in GetAllArgs("--mount"))
            fs.MountPath(extra);
        if (Directory.Exists(gmodDir))
            fs.MountGarrysModDefaults(gmodDir);

        var importOpts = new SourceImportOptions
        {
            ModelVirtualPath = mdlPath,
            OutputDirectory = Path.GetFullPath(outDir),
            ModelName = modelName,
            SkinIndex = skinIdx,
            ScaleMetersPerUnit = unitScale,
            YawOffsetDeg = yawDeg,
            GroundToOrigin = true,
            ExportNormalMaps = !noNormals
        };

        string? bgArg = GetArg("--bodygroups");
        if (!string.IsNullOrWhiteSpace(bgArg))
        {
            foreach (string pair in bgArg.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                int eq = pair.IndexOf('=');
                if (eq > 0 && int.TryParse(pair[(eq + 1)..], out int subIdx))
                    importOpts.BodygroupSelections[pair[..eq].Trim()] = subIdx;
            }
        }

        var rep = SourceModelImporter.Import(fs, importOpts);
        Console.WriteLine($"Imported Source Model '{rep.ModelName}' -> {rep.TdcadPath}");
        Console.WriteLine($"  Source:    {rep.SourceMdlPath}");
        Console.WriteLine($"  Mesh:      {rep.VertexCount:N0} verts | {rep.TriangleCount:N0} tris | {rep.BoneCount} bones");
        Console.WriteLine($"  Materials: {rep.MaterialsResolved} resolved ({rep.WrittenTextures.Count} PNGs written)");
        Console.WriteLine($"  Bounds:    {rep.BoundsMeters.Size.X:0.000}m W x {rep.BoundsMeters.Size.Y:0.000}m H x {rep.BoundsMeters.Size.Z:0.000}m L");
        Console.WriteLine($"  Rig JSON:  {rep.RigPath}");
        if (rep.MissingMaterials.Count > 0)
            Console.WriteLine($"  Missing Materials ({rep.MissingMaterials.Count}): {string.Join(", ", rep.MissingMaterials)}");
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
          dotnet run --project src/Tdcad.LDrawCli -- model --in <model.ldr> [--out <model.tdcad>] [--ldraw ldraw] [--scale 0.10] [--keep-studs] [--no-weld] [--submodels] [--preserve-refs] [--raw-materials] [--hollow]
          dotnet run --project src/Tdcad.LDrawCli -- folder --in <dir> [--out <dir>] [--ldraw ldraw] [--scale 0.10] [--keep-studs] [--no-weld] [--raw-materials]
          dotnet run --project src/Tdcad.LDrawCli -- avenger-modernize [--in "Models\Starships\Avenger Class Battlecruiser\Avenger.ldr"] [--out "Models\Starships\Avenger Class Battlecruiser\Avenger_Modernized.tdcad"] [--ldraw ldraw] [--scale 0.10]
          dotnet run --project src/Tdcad.LDrawCli -- avenger-engine [--dir "Models\Starships\Avenger Class Battlecruiser"]
          dotnet run --project src/Tdcad.LDrawCli -- avenger-hull-bottom [--dir "Models\Starships\Avenger Class Battlecruiser"]
          dotnet run --project src/Tdcad.LDrawCli -- avenger-hull-top [--dir "Models\Starships\Avenger Class Battlecruiser"]
          dotnet run --project src/Tdcad.LDrawCli -- avenger-missile [--dir "Models\Starships\Avenger Class Battlecruiser"]
          dotnet run --project src/Tdcad.LDrawCli -- avenger-bridge [--dir "Models\Starships\Avenger Class Battlecruiser"]
          dotnet run --project src/Tdcad.LDrawCli -- avenger-hellgun [--dir "Models\Starships\Avenger Class Battlecruiser"]
          dotnet run --project src/Tdcad.LDrawCli -- kirov-head [--dir "Models\Starships\Kirov Class Destroyer"]
          dotnet run --project src/Tdcad.LDrawCli -- kirov-spine [--dir "Models\Starships\Kirov Class Destroyer"]
          dotnet run --project src/Tdcad.LDrawCli -- kirov-top-bottomdeck [--dir "Models\Starships\Kirov Class Destroyer"]
          dotnet run --project src/Tdcad.LDrawCli -- kirov-side-decks [--dir "Models\Starships\Kirov Class Destroyer"]
          dotnet run --project src/Tdcad.LDrawCli -- kirov-rear [--dir "Models\Starships\Kirov Class Destroyer"]
          dotnet run --project src/Tdcad.LDrawCli -- piranha-hound [--dir "Models\Aerospace\Fighters\F-16 Piranha Superiority Fighter"]
          dotnet run --project src/Tdcad.LDrawCli -- piranha-wings [--dir "Models\Aerospace\Fighters\F-16 Piranha Superiority Fighter"]
          dotnet run --project src/Tdcad.LDrawCli -- piranha-body [--dir "Models\Aerospace\Fighters\F-16 Piranha Superiority Fighter"]
          dotnet run --project src/Tdcad.LDrawCli -- partisan-guns [--dir "Models\Vehicles\Wheeled\Partisan AA Vehicle"]
          dotnet run --project src/Tdcad.LDrawCli -- partisan-turret [--dir "Models\Vehicles\Wheeled\Partisan AA Vehicle"]
          dotnet run --project src/Tdcad.LDrawCli -- partisan-chassis [--dir "Models\Vehicles\Wheeled\Partisan AA Vehicle"]
          dotnet run --project src/Tdcad.LDrawCli -- arrow4-missile [--dir "Models\Vehicles\Tracked\Arrow IV Assault Vehicle"]
          dotnet run --project src/Tdcad.LDrawCli -- arrow4-racks [--dir "Models\Vehicles\Tracked\Arrow IV Assault Vehicle"]
          dotnet run --project src/Tdcad.LDrawCli -- arrow4-chassis [--dir "Models\Vehicles\Tracked\Arrow IV Assault Vehicle"]
          dotnet run --project src/Tdcad.LDrawCli -- atlas-foot [--dir "Models\Mechs\Assault\Atlas"]
          dotnet run --project src/Tdcad.LDrawCli -- atlas-lowerleg [--dir "Models\Mechs\Assault\Atlas"]
          dotnet run --project src/Tdcad.LDrawCli -- atlas-carrier [--dir "Models\Starships\Atlas Class Carrier"] [--bow-open 1.0] [--wing-open 1.0]
          dotnet run --project src/Tdcad.LDrawCli -- weapons-clan [--dir "Models\Weapons"]
          dotnet run --project src/Tdcad.LDrawCli -- weapons-is [--dir "Models\Weapons"]
          dotnet run --project src/Tdcad.LDrawCli -- sabutai-modernize [--dir "Models\Aerospace\Fighters\Sabutai"] [--weapons-dir "Models\Weapons"]
          dotnet run --project src/Tdcad.LDrawCli -- sparrowhawk-modernize [--dir "Models\Aerospace\Fighters\Sparrowhawk"] [--weapons-dir "Models\Weapons"]
          dotnet run --project src/Tdcad.LDrawCli -- registry <init|list|measure> [--models-dir Models] [--in <model.tdcad>]
          dotnet run --project src/Tdcad.LDrawCli -- source-scan [--gmod <dir>] [--workshop <dir>] [--filter <text>] [--max N]
          dotnet run --project src/Tdcad.LDrawCli -- source-import --model <models/...mdl> [--archive <gma/bin/vpk/dir>] [--mount <extra>] [--gmod <dir>] [--out <dir>] [--name <Name>] [--skin 0] [--bodygroups "bp=1,..."] [--yaw 0] [--scale 0.0254]
        """);
}
