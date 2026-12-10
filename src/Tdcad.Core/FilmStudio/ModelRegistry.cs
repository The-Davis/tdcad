using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;
using Tdcad.Core.Scene;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Axis-aligned 3D bounding dimensions of a model (Width = X, Height = Y, Length = Z).
/// </summary>
public sealed record ModelDimensions3D(double WidthX, double HeightY, double LengthZ);

/// <summary>
/// Canonical metadata and scale calibration record for a TDCAD model registered in
/// <c>Models/model_registry.json</c>, enabling accurate multi-scale scene composition,
/// renders, and Film Studio animations across ships, aircraft, and vehicles.
/// </summary>
public sealed class ModelRegistryEntry
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;

    /// <summary>Path to the root .tdcad model relative to the workspace Models/ directory (forward slashes).</summary>
    public string RelativeModelPath { get; set; } = string.Empty;

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public ModelScaleClass ScaleClass { get; set; } = ModelScaleClass.CapitalStarship;

    /// <summary>Canonical real-world overall length in meters (used as the authoritative scale ruler).</summary>
    public double CanonicalLengthMeters { get; set; }

    /// <summary>Optional real-world hull-only length in meters (excluding bow antennas, spires, or lances).</summary>
    public double? HullLengthMeters { get; set; }

    /// <summary>Original raw LDraw length in LDU (1 LEGO stud = 20 LDU), if imported from LDraw.</summary>
    public double? RawLduLength { get; set; }

    /// <summary>CAD import scale factor (CAD units per LDU, typically 0.10 for legacy modernized ships).</summary>
    public double CadImportScale { get; set; } = 0.10;

    /// <summary>Measured axis-aligned dimensions of the root .tdcad model in its native CAD units.</summary>
    public ModelDimensions3D CadDimensions { get; set; } = new(0, 0, 1);

    /// <summary>Ship/aircraft nose direction in local model space (typically "+Z").</summary>
    public string ForwardAxis { get; set; } = "+Z";

    /// <summary>Current conversion status (e.g., "Modernized", "Imported", "Planned").</summary>
    public string Status { get; set; } = "Modernized";

    /// <summary>Human-readable provenance, scale calibration, and length notes.</summary>
    public string LengthNotes { get; set; } = string.Empty;

    /// <summary>Modular sub-model .tdcad files belonging to this asset (if any).</summary>
    public List<string> Submodels { get; set; } = [];

    /// <summary>
    /// Uniform scale multiplier converting this model's native CAD units directly to 1:1 real-world meters:
    /// <c>CanonicalLengthMeters / CadDimensions.LengthZ</c>.
    /// </summary>
    [JsonIgnore]
    public double RealMetersPerCadUnit =>
        CadDimensions.LengthZ > 1e-6
            ? CanonicalLengthMeters / CadDimensions.LengthZ
            : ScaleConversionRules.StarshipCad010ToRealMeters;

    /// <summary>Computed real-world dimensions (Beam, Height, Overall Length) in meters.</summary>
    [JsonIgnore]
    public ModelDimensions3D RealWorldDimensionsMeters
    {
        get
        {
            double s = RealMetersPerCadUnit;
            return new ModelDimensions3D(
                System.Math.Round(CadDimensions.WidthX * s, 2),
                System.Math.Round(CadDimensions.HeightY * s, 2),
                System.Math.Round(CadDimensions.LengthZ * s, 2));
        }
    }
}

/// <summary>
/// Central JSON-backed registry of TDCAD models with canonical real-world lengths and scale notes.
/// Computes exact uniform scale multipliers so models authored at different scales (capital starships,
/// minifig-scale aircraft, 1:1 vehicles) can be combined accurately in scenes, renders, and animations.
/// </summary>
public sealed class ModelRegistry
{
    public const string DefaultFileName = "model_registry.json";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public int SchemaVersion { get; set; } = 1;
    public string CanonicalAnchorId { get; set; } = "avenger_battlecruiser";
    public string Notes { get; set; } =
        "Canonical TDCAD model scale registry. Capital starships are calibrated to the Avenger Class Battlecruiser = 665.0 m (0.51075269 m/LDU, ~1:1277 physical LEGO scale; 5.10752688 m per 0.10-scale CAD unit).";

    public List<ModelRegistryEntry> Models { get; set; } = [];

    public ModelRegistryEntry? GetById(string id) =>
        Models.FirstOrDefault(m => m.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    public bool TryGetById(string id, out ModelRegistryEntry? entry)
    {
        entry = GetById(id);
        return entry is not null;
    }

    public IReadOnlyList<ModelRegistryEntry> FindByName(string query) =>
        Models.Where(m =>
            m.Id.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            m.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            m.Role.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();

    public void AddOrUpdate(ModelRegistryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (string.IsNullOrWhiteSpace(entry.Id))
            throw new ArgumentException("Model registry entry Id cannot be empty.", nameof(entry));

        int idx = Models.FindIndex(m => m.Id.Equals(entry.Id, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0) Models[idx] = entry;
        else Models.Add(entry);
    }

    /// <summary>
    /// Uniform scale factor converting <paramref name="modelId"/> from its native CAD units into 1:1 real-world meters.
    /// </summary>
    public double GetRealWorldScaleFactor(string modelId)
    {
        var entry = RequireEntry(modelId);
        return entry.RealMetersPerCadUnit;
    }

    /// <summary>
    /// Uniform scale factor required to place <paramref name="modelId"/> accurately into
    /// <paramref name="referenceModelId"/>'s native CAD coordinate space (so both appear at their
    /// exact relative real-world sizes in a combined render or animation).
    /// </summary>
    public double GetRelativeScaleFactor(string modelId, string referenceModelId)
    {
        var subject = RequireEntry(modelId);
        var reference = RequireEntry(referenceModelId);
        return subject.RealMetersPerCadUnit / reference.RealMetersPerCadUnit;
    }

    /// <summary>
    /// Returns the real-world dimensions (Width/Beam, Height, Length) in meters for a registered model.
    /// </summary>
    public ModelDimensions3D GetRealWorldDimensions(string modelId) =>
        RequireEntry(modelId).RealWorldDimensionsMeters;

    /// <summary>
    /// Resolves the absolute filesystem path to a registered model's root .tdcad file.
    /// </summary>
    public string ResolveAbsoluteModelPath(string modelId, string? modelsRootDirectory = null)
    {
        var entry = RequireEntry(modelId);
        string root = string.IsNullOrWhiteSpace(modelsRootDirectory)
            ? ResolveModelsDirectory()
            : modelsRootDirectory;
        string normalized = entry.RelativeModelPath.Replace('/', Path.DirectorySeparatorChar);
        return Path.Combine(root, normalized);
    }

    /// <summary>
    /// Formats a ready-to-paste TDCAD <c>REF</c> statement placing <paramref name="modelId"/> into either
    /// 1:1 real-world meter space (<paramref name="referenceModelId"/> = null) or into another registered
    /// model's native CAD space (e.g., placing a minifig-scale fighter alongside Avenger or Kirov).
    /// </summary>
    public string FormatCombinedRefLine(
        string modelId,
        Vec3 position,
        Vec3 rotationDeg,
        string? referenceModelId = null,
        string? layer = null)
    {
        var entry = RequireEntry(modelId);
        double scale = string.IsNullOrWhiteSpace(referenceModelId)
            ? entry.RealMetersPerCadUnit
            : GetRelativeScaleFactor(modelId, referenceModelId);

        string F(double v) => v.ToString("0.####", CultureInfo.InvariantCulture);
        string target = entry.RelativeModelPath.Contains(' ')
            ? $"\"{entry.RelativeModelPath}\""
            : entry.RelativeModelPath;

        var parts = new List<string>
        {
            $"REF {target}",
            $"POS {F(position.X)} {F(position.Y)} {F(position.Z)}"
        };
        if (rotationDeg.Length > 1e-6)
            parts.Add($"ROT {F(rotationDeg.X)} {F(rotationDeg.Y)} {F(rotationDeg.Z)}");
        if (System.Math.Abs(scale - 1.0) > 1e-5)
            parts.Add($"SCALE {F(scale)}");
        if (!string.IsNullOrWhiteSpace(layer))
            parts.Add($"LAYER {layer}");

        return string.Join(" ", parts);
    }

    /// <summary>
    /// Parses and builds any .tdcad file via <see cref="SceneBuilder"/> to measure its exact CAD bounding dimensions.
    /// </summary>
    public static ModelDimensions3D MeasureModelFile(string tdcadPath)
    {
        string fullPath = Path.GetFullPath(tdcadPath);
        string source = File.ReadAllText(fullPath);
        var doc = TdcadParser.Parse(source, fullPath);
        var scene = SceneBuilder.Build(doc);
        if (!scene.TotalBounds.IsValid)
            return new ModelDimensions3D(0, 0, 0);

        return new ModelDimensions3D(
            System.Math.Round(scene.TotalBounds.Size.X, 3),
            System.Math.Round(scene.TotalBounds.Size.Y, 3),
            System.Math.Round(scene.TotalBounds.Size.Z, 3));
    }

    public void SaveToFile(string jsonPath)
    {
        string? dir = Path.GetDirectoryName(Path.GetFullPath(jsonPath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        string json = JsonSerializer.Serialize(this, JsonOpts);
        File.WriteAllText(jsonPath, json + Environment.NewLine);
    }

    public static ModelRegistry LoadFromFile(string jsonPath)
    {
        string json = File.ReadAllText(jsonPath);
        return JsonSerializer.Deserialize<ModelRegistry>(json, JsonOpts)
               ?? throw new InvalidDataException($"Failed to deserialize model registry from '{jsonPath}'.");
    }

    public static string ResolveModelsDirectory(string? startDirectory = null)
    {
        string dir = string.IsNullOrWhiteSpace(startDirectory) ? AppContext.BaseDirectory : startDirectory;
        var cur = new DirectoryInfo(dir);
        for (int i = 0; i < 8 && cur is not null; i++)
        {
            string candidate = Path.Combine(cur.FullName, "Models");
            if (Directory.Exists(candidate))
                return candidate;
            cur = cur.Parent;
        }
        string cwdModels = Path.Combine(Environment.CurrentDirectory, "Models");
        return Directory.Exists(cwdModels) ? cwdModels : Environment.CurrentDirectory;
    }

    public static string ResolveRegistryPath(string? startDirectory = null) =>
        Path.Combine(ResolveModelsDirectory(startDirectory), DefaultFileName);

    public static ModelRegistry LoadDefault(string? startDirectory = null)
    {
        string path = ResolveRegistryPath(startDirectory);
        return File.Exists(path) ? LoadFromFile(path) : CreateBuiltInDefault();
    }

    public static ModelRegistry CreateBuiltInDefault() => new()
    {
        SchemaVersion = 1,
        CanonicalAnchorId = "avenger_battlecruiser",
        Models =
        [
            new ModelRegistryEntry
            {
                Id = "avenger_battlecruiser",
                DisplayName = "Avenger Class Battlecruiser",
                Role = "Battlecruiser",
                RelativeModelPath = "Starships/Avenger Class Battlecruiser/Avenger_Modernized.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = ScaleConversionRules.AvengerCanonicalLengthMeters,
                HullLengthMeters = ScaleConversionRules.AvengerCanonicalLengthMeters,
                RawLduLength = ScaleConversionRules.AvengerRawLduLength,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(28.88, 42.25, 133.878),
                ForwardAxis = "+Z",
                Status = "Modernized",
                LengthNotes =
                    "Canonical capital-starship scale anchor (665.0 m overall length, including spinal Mass Accelerator Cannon prow). " +
                    "Original LDraw Avenger.ldr = 1302.0 LDU (65.1 LEGO studs) -> 0.51075269 m/LDU (~1:1277 physical LEGO scale). " +
                    "Modernized CAD model measures 133.878 units at 0.10 units/LDU (x4.9672 for 1:1 meters).",
                Submodels =
                [
                    "Avenger_Engine_Modernized.tdcad",
                    "Avenger_Hull_Bottom_Modernized.tdcad",
                    "Avenger_Hull_Top_Modernized.tdcad",
                    "Avenger_Bridge_Modernized.tdcad",
                    "Avenger_Hellgun_Base.tdcad",
                    "Avenger_Hellgun_Turret.tdcad",
                    "Avenger_Hellgun_Barrels.tdcad",
                    "Avenger_Missile_Modernized.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "kirov_destroyer",
                DisplayName = "Kirov Class Destroyer",
                Role = "Destroyer",
                RelativeModelPath = "Starships/Kirov Class Destroyer/Kirov.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 477.9,
                HullLengthMeters = 439.0,
                RawLduLength = 980.0,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(34.86, 24.16, 96.21),
                ForwardAxis = "+Z",
                Status = "Modernized",
                LengthNotes =
                    "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~1:1277 physical LEGO scale). " +
                    "Modernized Kirov.tdcad measures 96.21 CAD units -> 477.9 m overall length including starboard bow targeting lance (~439.0 m main hull prow-to-stern; original raw LDraw Kirov.ldr = 980.0 LDU / 500.5 m with longer LEGO antenna).",
                Submodels =
                [
                    "Kirov_forehull.tdcad",
                    "Kirov_head_Modernized.tdcad",
                    "Kirov_spine1_Modernized.tdcad",
                    "Kirov_spine2_Modernized.tdcad",
                    "Kirov_rear_Modernized.tdcad",
                    "Kirov_rearskeleton_Modernized.tdcad",
                    "Kirov_top-bottomdeck_Modernized.tdcad",
                    "Kirov_side-deckl_Modernized.tdcad",
                    "Kirov_side-deckr_Modernized.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "vigilant_frigate",
                DisplayName = "Vigilant Class Frigate",
                Role = "Frigate",
                RelativeModelPath = "Starships/Vigilant Class Frigate/Vigilant.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 410.3,
                HullLengthMeters = 410.3,
                RawLduLength = 826.0,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(21.6, 18.9, 82.6),
                ForwardAxis = "+Z",
                Status = "Imported",
                LengthNotes =
                    "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD). " +
                    "Measures 82.60 CAD units -> 410.3 m overall length x 107.29 m beam x 93.88 m height (raw LDraw Vigilant.ldr = 826.0 LDU / 421.9 m at 0.51075 m/LDU).",
                Submodels =
                [
                    "Vigilant_Hull.tdcad",
                    "Vigilant_GaussCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "dauntless_destroyer",
                DisplayName = "Dauntless Class Destroyer",
                Role = "Destroyer",
                RelativeModelPath = "Starships/Dauntless Class Destroyer/Dauntless.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 452.0,
                HullLengthMeters = 452.0,
                RawLduLength = 910.0,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(52.2, 21.9, 91.0),
                ForwardAxis = "+Z",
                Status = "Imported",
                LengthNotes =
                    "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD). " +
                    "Measures 91.00 CAD units -> 452.0 m overall length x 259.28 m beam x 108.78 m height (raw LDraw Dauntless.ldr = 910.0 LDU / 464.8 m at 0.51075 m/LDU).",
                Submodels =
                [
                    "Dauntless_Hull.tdcad",
                    "Dauntless_GaussCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "atlas_carrier",
                DisplayName = "Atlas Class Carrier",
                Role = "Carrier",
                RelativeModelPath = "Starships/Atlas Class Carrier/Atlas_Modernized.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 776.9,
                HullLengthMeters = 693.9,
                RawLduLength = 1564.0,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(78.861, 40.5, 156.4),
                ForwardAxis = "+Z",
                Status = "Modernized",
                LengthNotes =
                    "Reimagined Avenger-faction modernized Atlas Class Carrier calibrated to Avenger Class Battlecruiser scale (1.0000x relative scale in 0.10 CAD space; ~4.9674 m/CAD). " +
                    "Measures 78.861 W x 40.50 H x 156.40 CAD units -> 391.73 m beam x 201.18 m height x 776.9 m overall length (~693.9 m main prow-to-stern excluding bow approach lances). " +
                    "Features 3 articulated fighter launch bays (1 bow + 2 wing sponsons) with retractable 34-slat sectional armored garage doors riding internal C1 J-tracks (AtlasCarrierRig), 24x 2-axis PD turrets, stepped Avenger-faction bridge citadel, and 6 industrial fusion nacelles.",
                Submodels =
                [
                    "Atlas_Hull_Modernized.tdcad",
                    "Atlas_BowHangar_Modernized.tdcad",
                    "Atlas_BowHangar_Slat.tdcad",
                    "Atlas_BowHangar_LeadSlat.tdcad",
                    "Atlas_WingSponson_Port_Modernized.tdcad",
                    "Atlas_WingSponson_Starboard_Modernized.tdcad",
                    "Atlas_WingHangar_Slat.tdcad",
                    "Atlas_WingHangar_LeadSlat.tdcad",
                    "Atlas_Bridge_Modernized.tdcad",
                    "Atlas_Engine_Modernized.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "alexandrovna_corvette",
                DisplayName = "Alexandrovna Class Corvette",
                Role = "Corvette",
                RelativeModelPath = "Starships/Alexandrovna Class Corvette/Alexandrovna.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 230.0,
                HullLengthMeters = 230.0,
                RawLduLength = 463.12,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(10.0, 12.2, 46.312),
                ForwardAxis = "+Z",
                Status = "Imported",
                LengthNotes =
                    "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD). " +
                    "Measures 46.312 CAD units -> 230.0 m overall length x 49.66 m beam x 60.59 m height (raw LDraw Alexandrovna.ldr = 463.12 LDU / 236.5 m at 0.51075 m/LDU).",
                Submodels =
                [
                    "alexandrovna_Hull_Center.tdcad",
                    "alexandrovna_Hull_Bottom.tdcad",
                    "alexandrovna_Hull_Top.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "petrov_frigate",
                DisplayName = "Petrov Class Frigate",
                Role = "Frigate",
                RelativeModelPath = "Starships/Petrov Class Frigate/Petrov.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 488.8,
                HullLengthMeters = 488.8,
                RawLduLength = 984.12,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(16.0, 16.0, 98.412),
                ForwardAxis = "+Z",
                Status = "Imported",
                LengthNotes =
                    "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD). " +
                    "Measures 98.412 CAD units -> 488.8 m overall length x 79.47 m beam x 79.47 m height (raw LDraw Petrov.ldr = 984.12 LDU / 502.6 m at 0.51075 m/LDU).",
                Submodels =
                [
                    "Petrov_Hull_Middle.tdcad",
                    "Petrov_Hull_Front_Top.tdcad",
                    "Petrov_Hull_Front_Bottom.tdcad",
                    "Petrov_Hull_Side_Front.tdcad",
                    "Petrov_Hull_Side_Back.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "f16_piranha",
                DisplayName = "F-16 Piranha Superiority Fighter (Attack)",
                Role = "Space/Air Superiority Fighter",
                RelativeModelPath = "Aircraft/F-16 Piranha Superiority Fighter/Piranha.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 14.3,
                HullLengthMeters = 13.84,
                RawLduLength = 668.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(14.157, 5.818, 14.3),
                ForwardAxis = "+Z",
                Status = "Modernized",
                LengthNotes =
                    "Avenger-faction carrier superiority fighter (Attack Flight configuration: forward-swept wings folded -30 deg, " +
                    "retracted nose/wing landing gear, closed canopy, 4x Hound air-to-air missiles). " +
                    "Authored at minifig real-world scale (0.01875 m/LDU = 1:1 meters; 1.0000 m/CAD). " +
                    "Overall length 14.30 m including nose pitot probe (13.84 m fuselage nose-to-afterburner), " +
                    "14.16 m folded wingspan, 5.82 m height. Scale by ~0.2013x to place directly into Avenger/Kirov 0.10 CAD space.",
                Submodels =
                [
                    "Piranha_Body_Modernized.tdcad",
                    "Piranha_Wing_Left_Modernized.tdcad",
                    "Piranha_Wing_Right_Modernized.tdcad",
                    "Piranha_Hound_Modernized.tdcad",
                    "Piranha_NoseGear_Retracted.tdcad",
                    "Piranha_WingGear_Retracted.tdcad",
                    "Piranha_Pilot.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "f16_piranha_landed",
                DisplayName = "F-16 Piranha Superiority Fighter (Landed)",
                Role = "Space/Air Superiority Fighter",
                RelativeModelPath = "Aircraft/F-16 Piranha Superiority Fighter/Piranha_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 14.3,
                HullLengthMeters = 13.84,
                RawLduLength = 668.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(14.836, 5.334, 14.3),
                ForwardAxis = "+Z",
                Status = "Modernized",
                LengthNotes =
                    "Avenger-faction carrier superiority fighter (Landed Parasol configuration: forward-swept wings raised to +2 deg parasol, " +
                    "extended wing-mounted main gear & dual-wheel nose gear resting level on tarmac, rear canopy hinged open -42 deg). " +
                    "Authored 1:1 in real-world meters (14.30 m length, 14.84 m parasol wingspan, 5.33 m parked height).",
                Submodels =
                [
                    "Piranha_Body_Parked.tdcad",
                    "Piranha_Wing_Left_GearDown.tdcad",
                    "Piranha_Wing_Right_GearDown.tdcad",
                    "Piranha_NoseGear_Extended.tdcad",
                    "Piranha_WingGear_Extended.tdcad",
                    "Piranha_Pilot.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "cheetah_fighter",
                DisplayName = "Cheetah Light Aerospace Fighter",
                Role = "Light Aerospace Fighter",
                RelativeModelPath = "Aircraft/Cheetah/Cheetah.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.625,
                HullLengthMeters = 8.625,
                RawLduLength = 460.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.75, 2.756, 8.625),
                ForwardAxis = "+Z",
                Status = "Imported",
                LengthNotes =
                    "Minifig-scale light aerospace fighter imported from LDraw Cheetah.ldr (0.01875 m/LDU = 1:1 meters; 1.0000x relative to F-16 Piranha). " +
                    "Inlines custom canopies 4284xx.ldr and 4594xx.ldr. Measures 8.63 m length x 6.75 m wingspan x 2.76 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "corsair_fighter",
                DisplayName = "Corsair Aerospace Fighter",
                Role = "Medium Aerospace Fighter",
                RelativeModelPath = "Aircraft/Corsair/Corsair.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.275,
                HullLengthMeters = 13.275,
                RawLduLength = 708.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(12.938, 6.9, 13.275),
                ForwardAxis = "+Z",
                Status = "Imported",
                LengthNotes =
                    "Minifig-scale BattleTech/FASA Corsair aerospace fighter imported from Corsair.dat (0.01875 m/LDU = 1:1 meters; 1.0000x relative to F-16 Piranha). " +
                    "Preserves external left/right engine pod submodels. Measures 13.28 m length x 12.94 m wingspan x 6.90 m height.",
                Submodels =
                [
                    "CorsairLeftEngine.tdcad",
                    "CorsairRightEngine.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "f11_stuka",
                DisplayName = "F-11 Stuka Heavy Fighter",
                Role = "Heavy Strike Fighter",
                RelativeModelPath = "Aircraft/F-11 Heavy Fighter - Stuka/Stuka.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 16.05,
                HullLengthMeters = 16.05,
                RawLduLength = 856.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(15.074, 3.831, 16.05),
                ForwardAxis = "+Z",
                Status = "Imported",
                LengthNotes =
                    "Exodus Wars minifig-scale F-11 Heavy Strike Fighter imported from Stuka.ldr (0.01875 m/LDU = 1:1 meters; 1.0000x relative to F-16 Piranha). " +
                    "Preserves modular fuselage, gull wingtips, vertical tails, landing gear, pilot, and Hound missiles. Measures 16.05 m length x 15.07 m wingspan x 3.83 m height.",
                Submodels =
                [
                    "Stuka_Body.tdcad",
                    "Stuka_Hound.tdcad",
                    "Stuka_LandingGear.tdcad",
                    "Stuka_Pilot.tdcad",
                    "Stuka_Tail_Left.tdcad",
                    "Stuka_Tail_Right.tdcad",
                    "Stuka_Wing_Tip_Left.tdcad",
                    "Stuka_Wing_Tip_Right.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "f12_vampire",
                DisplayName = "F-12 Vampire Fighter (Attack)",
                Role = "Interceptor / Multi-Role Fighter",
                RelativeModelPath = "Aircraft/F-12 Fighter - Vampire/Vampire.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.5,
                HullLengthMeters = 13.5,
                RawLduLength = 720.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.5, 3.914, 13.5),
                ForwardAxis = "+Z",
                Status = "Imported",
                LengthNotes =
                    "Minifig-scale F-12 Vampire armed configuration (2x Wren + 2x Hound missiles, gear retracted) imported from Vampire.ldr at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 13.50 m length x 7.50 m wingspan x 3.91 m height.",
                Submodels =
                [
                    "Vampire_Body.tdcad",
                    "Vampire_Hound.tdcad",
                    "Vampire_Wren.tdcad",
                    "Vampire_LandingGear_Front.tdcad",
                    "Vampire_LandingGear_Back.tdcad",
                    "Vampire_Pilot.tdcad",
                    "Vampire_Tail_Left.tdcad",
                    "Vampire_Tail_Right.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "f12_vampire_landed",
                DisplayName = "F-12 Vampire Fighter (Landed)",
                Role = "Interceptor / Multi-Role Fighter",
                RelativeModelPath = "Aircraft/F-12 Fighter - Vampire/Vampire_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.5,
                HullLengthMeters = 13.5,
                RawLduLength = 720.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.5, 4.046, 13.5),
                ForwardAxis = "+Z",
                Status = "Imported",
                LengthNotes =
                    "Minifig-scale F-12 Vampire landed configuration (extended nose/main gear) imported from Vampire_A.ldr at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 13.50 m length x 7.50 m wingspan x 4.05 m parked height.",
                Submodels =
                [
                    "Vampire_Body.tdcad",
                    "Vampire_LandingGear_Front.tdcad",
                    "Vampire_LandingGear_Back.tdcad",
                    "Vampire_Pilot.tdcad",
                    "Vampire_Tail_Left.tdcad",
                    "Vampire_Tail_Right.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "f09_valkyrie",
                DisplayName = "F-09 Valkyrie Carrier Fighter (Attack)",
                Role = "Carrier Superiority Fighter",
                RelativeModelPath = "Aircraft/F-9 Carrier Fighter - Valkyrie/Valkyrie.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.988,
                HullLengthMeters = 10.988,
                RawLduLength = 586.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(12.152, 3.701, 10.988),
                ForwardAxis = "+Z",
                Status = "Imported",
                LengthNotes =
                    "Exodus Wars minifig-scale F-09 Valkyrie armed carrier configuration (4x Hound + 2x Apocalypse missiles, gear retracted) imported from Valkyrie.ldr at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 10.99 m length x 12.15 m wingspan x 3.70 m height.",
                Submodels =
                [
                    "Valkyrie_Body.tdcad",
                    "Valkyrie_Intake.tdcad",
                    "Valkyrie_Hound.tdcad",
                    "Valkyrie_Apocalypse.tdcad",
                    "Valkyrie_LandingGear_Front.tdcad",
                    "Valkyrie_LandingGear_Rear.tdcad",
                    "Valkyrie_Pilot.tdcad",
                    "Valkyrie_Tail_Bottom_Left.tdcad",
                    "Valkyrie_Tail_Bottom_Right.tdcad",
                    "Valkyrie_Tail_Top_Left.tdcad",
                    "Valkyrie_Tail_Top_Right.tdcad",
                    "Valkyrie_Wing_Tip_Left.tdcad",
                    "Valkyrie_Wing_Tip_Right.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "f09_valkyrie_landed",
                DisplayName = "F-09 Valkyrie Carrier Fighter (Landed)",
                Role = "Carrier Superiority Fighter",
                RelativeModelPath = "Aircraft/F-9 Carrier Fighter - Valkyrie/Valkyrie with Landing Gear down.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.988,
                HullLengthMeters = 10.988,
                RawLduLength = 586.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(11.774, 3.847, 10.988),
                ForwardAxis = "+Z",
                Status = "Imported",
                LengthNotes =
                    "Exodus Wars minifig-scale F-09 Valkyrie landed deck configuration (extended nose/main gear) imported at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 10.99 m length x 11.77 m wingspan x 3.85 m parked height.",
                Submodels =
                [
                    "Valkyrie_Body.tdcad",
                    "Valkyrie_Intake.tdcad",
                    "Valkyrie_LandingGear_Front.tdcad",
                    "Valkyrie_LandingGear_Rear.tdcad",
                    "Valkyrie_Pilot.tdcad",
                    "Valkyrie_Tail_Bottom_Left.tdcad",
                    "Valkyrie_Tail_Bottom_Right.tdcad",
                    "Valkyrie_Tail_Top_Left.tdcad",
                    "Valkyrie_Tail_Top_Right.tdcad",
                    "Valkyrie_Wing_Tip_Left.tdcad",
                    "Valkyrie_Wing_Tip_Right.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "sabutai_omnifighter",
                DisplayName = "Sabutai Heavy OmniFighter",
                Role = "Heavy OmniFighter",
                RelativeModelPath = "Aircraft/Sabutai/Sabutai_Modernized.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.35,
                HullLengthMeters = 11.40,
                RawLduLength = 658.7,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(12.655, 3.888, 12.35),
                ForwardAxis = "+Z",
                Status = "Modernized",
                LengthNotes =
                    "Aerodynamically modernized TRO 3055 Clan Sabutai Heavy OmniFighter (Combat Flight configuration: " +
                    "ventral stabilizer fins deployed ±22 deg on lower-aft fuselage hinge fairings, tricycle gear retracted, semi-transparent canopy closed, " +
                    "embedded wing air intakes & radiator louvers). Shares 5 reusable weapon/ordnance submodels in Weapons/ " +
                    "(Nose ER Large Laser, 2x ER PPC, 2x Medium Pulse Laser, 4x Aero Heavy Bombs, 2x AA Missiles) and " +
                    "ships in 4 color variants (ClanRed, ClanTeal, JadeFalcon, Stealth). Authored 1:1 in meters (12.35 m x 12.66 m span x 3.89 m).",
                Submodels =
                [
                    "Sabutai_Fuselage_Modernized.tdcad",
                    "Sabutai_Canopy_Modernized.tdcad",
                    "Sabutai_Wing_Left_Modernized.tdcad",
                    "Sabutai_Wing_Right_Modernized.tdcad",
                    "Sabutai_VentralFin_Left_Modernized.tdcad",
                    "Sabutai_VentralFin_Right_Modernized.tdcad",
                    "Sabutai_NoseGear_Modernized.tdcad",
                    "Sabutai_MainGear_Modernized.tdcad",
                    "../../Weapons/Clan_ERLargeLaser.tdcad",
                    "../../Weapons/Clan_ERPPC.tdcad",
                    "../../Weapons/Clan_MediumPulseLaser.tdcad",
                    "../../Weapons/Aero_HeavyBomb.tdcad",
                    "../../Weapons/Aero_AAMissile.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "sabutai_omnifighter_landed",
                DisplayName = "Sabutai Heavy OmniFighter (Landed)",
                Role = "Heavy OmniFighter",
                RelativeModelPath = "Aircraft/Sabutai/Sabutai_Modernized_Landed.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.35,
                HullLengthMeters = 11.40,
                RawLduLength = 658.7,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(12.655, 4.366, 12.35),
                ForwardAxis = "+Z",
                Status = "Modernized",
                LengthNotes =
                    "Aerodynamically modernized Sabutai Heavy OmniFighter (Landed / Parked configuration: " +
                    "tricycle landing gear extended level at Y=-1.90m, folding ventral stabilizer fins stowed up ±96 deg flush against lower-aft fuselage flanks, " +
                    "semi-transparent bubble canopy hinged open -46 deg exposing backlit MFD/HUD cockpit & pilot). Measures 12.35 m x 12.66 m x 4.35 m parked height.",
                Submodels =
                [
                    "Sabutai_Fuselage_Modernized.tdcad",
                    "Sabutai_Canopy_Modernized.tdcad",
                    "Sabutai_Wing_Left_Modernized.tdcad",
                    "Sabutai_Wing_Right_Modernized.tdcad",
                    "Sabutai_VentralFin_Left_Modernized.tdcad",
                    "Sabutai_VentralFin_Right_Modernized.tdcad",
                    "Sabutai_NoseGear_Modernized.tdcad",
                    "Sabutai_MainGear_Modernized.tdcad",
                    "../../Weapons/Clan_ERLargeLaser.tdcad",
                    "../../Weapons/Clan_ERPPC.tdcad",
                    "../../Weapons/Clan_MediumPulseLaser.tdcad",
                    "../../Weapons/Aero_HeavyBomb.tdcad",
                    "../../Weapons/Aero_AAMissile.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "sholagar_fighter",
                DisplayName = "Sholagar Light Aerospace Fighter",
                Role = "Light Aerospace Fighter",
                RelativeModelPath = "Aircraft/Sholagar/Sholagar.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.05,
                HullLengthMeters = 13.05,
                RawLduLength = 696.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.5, 3.6, 13.05),
                ForwardAxis = "+Z",
                Status = "Imported",
                LengthNotes =
                    "Minifig-scale Sholagar saucer-wing light aerospace fighter imported from Sholagar.dat at 0.01875 m/LDU (1:1 meters). " +
                    "Inlines unofficial 41883.dat 4x6x2 windscreen canopy and preserves AerospacePilot submodel. Measures 13.05 m length x 7.50 m beam x 3.60 m height.",
                Submodels =
                [
                    "AerospacePilot.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "sparrowhawk_interceptor",
                DisplayName = "SPR-H5 Sparrowhawk Interceptor (Modernized Flight)",
                Role = "Light Interceptor",
                RelativeModelPath = "Aircraft/Sparrowhawk/Sparrowhawk_Modernized.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.11,
                HullLengthMeters = 12.11,
                RawLduLength = 643.1,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(13.023, 4.647, 12.11),
                ForwardAxis = "+Z",
                Status = "Modernized",
                LengthNotes =
                    "Aerodynamic bare-metal brushed-titanium modernization of the SPR-H5 Sparrowhawk Interceptor (BattleTech TRO lineart). " +
                    "Twin cylindrical booms with 'AS 404' stencils & red/white checkerboard markings, elongated dorsal circular intake nacelles, " +
                    "central 3-section framed semi-transparent cockpit, single central vertical tailfin with top cylindrical ECM/thruster pod, swept wings " +
                    "with embedded secondary wing lasers, bi-directional wingtip winglets, 2x reusable IS_HeavyNoseLaser + 2x IS_WingMediumLaser, " +
                    "and 4x under-wing Piranha Hound missiles. Sealed 5-wheel sled landing gear bays; measures 12.11 m length x 13.02 m span x 4.65 m height.",
                Submodels =
                [
                    "Sparrowhawk_Fuselage_Modernized.tdcad",
                    "Sparrowhawk_Canopy_Modernized.tdcad",
                    "Sparrowhawk_Wing_Left_Modernized.tdcad",
                    "Sparrowhawk_Wing_Right_Modernized.tdcad",
                    "Sparrowhawk_BayDoor_Modernized.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "sparrowhawk_interceptor_landed",
                DisplayName = "SPR-H5 Sparrowhawk Interceptor (Landed)",
                Role = "Light Interceptor",
                RelativeModelPath = "Aircraft/Sparrowhawk/Sparrowhawk_Modernized_Landed.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.11,
                HullLengthMeters = 12.11,
                RawLduLength = 643.1,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(13.023, 5.281, 12.11),
                ForwardAxis = "+Z",
                Status = "Modernized",
                LengthNotes =
                    "Parked aerodynamic SPR-H5 Sparrowhawk Interceptor with middle framed semi-transparent canopy section hinged open (-46 deg), " +
                    "single central vertical tailfin & elongated dorsal intakes, hinged ventral boom bay doors open (±84 deg), and twin 5-wheel inline tandem bogie 'sled' landing gear extended level to " +
                    "Y = -2.02 m (0.62 m tarmac clearance beneath downward wingtip winglets). Measures 12.11 m length x 13.02 m span x 5.28 m height.",
                Submodels =
                [
                    "Sparrowhawk_Fuselage_Modernized.tdcad",
                    "Sparrowhawk_Canopy_Modernized.tdcad",
                    "Sparrowhawk_Wing_Left_Modernized.tdcad",
                    "Sparrowhawk_Wing_Right_Modernized.tdcad",
                    "Sparrowhawk_BayDoor_Modernized.tdcad",
                    "Sparrowhawk_SledGear_Modernized.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "stingray_fighter",
                DisplayName = "Stingray Heavy Aerospace Fighter",
                Role = "Heavy Aerospace Fighter",
                RelativeModelPath = "Aircraft/Stingray/Stingray.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.65,
                HullLengthMeters = 13.65,
                RawLduLength = 728.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(13.5, 2.888, 13.65),
                ForwardAxis = "+Z",
                Status = "Imported",
                LengthNotes =
                    "Minifig-scale F-90 Stingray heavy aerospace fighter imported from Stingray.dat at 0.01875 m/LDU (1:1 meters). " +
                    "Extrapolated missing yellow tapered nose wedge core 10034.dat seamlessly joining upper curved slopes and lower inverted wedges. Measures 13.65 m length x 13.50 m wingspan x 2.89 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "yak163_supercobra",
                DisplayName = "Yak-163 Supercobra Fighter (Attack)",
                Role = "Heavy Strike Fighter",
                RelativeModelPath = "Aircraft/Yak-163 Fighter - Supercobra/Yak163.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 14.85,
                HullLengthMeters = 14.85,
                RawLduLength = 792.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(11.25, 3.55, 14.85),
                ForwardAxis = "+Z",
                Status = "Imported",
                LengthNotes =
                    "Minifig-scale Yak-163 Supercobra armed attack configuration (4x Alkali missile hardpoints, gear retracted) imported from Yak163.ldr at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 14.85 m length x 11.25 m wingspan x 3.55 m height.",
                Submodels =
                [
                    "Yak163_Body.tdcad",
                    "Yak163_Engine.tdcad",
                    "Yak163_Hardpoint_A.tdcad",
                    "Yak163_Alkali.tdcad",
                    "Yak163_Landing_Back.tdcad",
                    "Yak163_Landing_Wings.tdcad",
                    "Yak163_Wing_Left.tdcad",
                    "Yak163_Wing_Right.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "yak163_supercobra_landed",
                DisplayName = "Yak-163 Supercobra Fighter (Landed)",
                Role = "Heavy Strike Fighter",
                RelativeModelPath = "Aircraft/Yak-163 Fighter - Supercobra/Yak163_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 14.85,
                HullLengthMeters = 14.85,
                RawLduLength = 792.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(11.25, 4.243, 14.85),
                ForwardAxis = "+Z",
                Status = "Imported",
                LengthNotes =
                    "Minifig-scale Yak-163 Supercobra landed configuration (extended wing & tail landing gear, empty hardpoints) imported from Yak163_A.ldr at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 14.85 m length x 11.25 m wingspan x 4.24 m parked height.",
                Submodels =
                [
                    "Yak163_Body.tdcad",
                    "Yak163_Engine.tdcad",
                    "Yak163_Hardpoint.tdcad",
                    "Yak163_Landing_Back.tdcad",
                    "Yak163_Landing_Wings.tdcad",
                    "Yak163_Wing_Left.tdcad",
                    "Yak163_Wing_Right.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "partisan_aa_vehicle",
                DisplayName = "Partisan AA Vehicle (MWDA)",
                Role = "Wheeled Anti-Aircraft Vehicle",
                RelativeModelPath = "Vehicles/Partisan AA Vehicle/Partisan.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.075,
                HullLengthMeters = 9.075,
                RawLduLength = 484.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.250, 5.152, 9.075),
                ForwardAxis = "+Z",
                Status = "Modernized",
                LengthNotes =
                    "6x6 heavy wheeled anti-aircraft vehicle with twin urban-camo quad-autocannon pods, independent 2-axis phased-array radar turret, and sculpted 6x6 chassis with 3D chevron-lugged tires. " +
                    "Authored at 1:1 real-world meters (0.01875 m/LDU; 1.0000x relative to F-16 Piranha). " +
                    "Measures 9.08 m overall length, 5.25 m hull width, 5.15 m height.",
                Submodels =
                [
                    "PartisanMWDAChassis_Modernized.tdcad",
                    "PartisanMWDATurret_Modernized.tdcad",
                    "PartisanLGun_Modernized.tdcad",
                    "PartisanRGun_Modernized.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "arrow_iv_assault_vehicle",
                DisplayName = "Arrow IV Assault Vehicle",
                Role = "Tracked Artillery & Missile Tank",
                RelativeModelPath = "Vehicles/Arrow IV Assault Vehicle/Arrow-IVTank.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.083,
                HullLengthMeters = 10.050,
                RawLduLength = 537.76,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.450, 6.061, 10.083),
                ForwardAxis = "+Z",
                Status = "Modernized",
                LengthNotes =
                    "Heavy tracked Arrow IV artillery tank with 8-tube muddy-camo missile launcher (4x lower Arrow-IVLRack_Modernized + 4x upper Arrow-IVRack_Modernized with articulated X-braced blast doors & 8 loaded ArrowIV_Missile_Stowed rockets), modernized tracked chassis (12 roadwheels, 4 toothed sprockets, 112 articulated 3D track links, 2 rotating side small-laser turrets, fixed forward twin medium-laser battery, and exposed-gear artillery turntable). " +
                    "Authored at 1:1 real-world meters (0.01875 m/LDU; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha).",
                Submodels =
                [
                    "ArrowIVTankChassis_Modernized.tdcad",
                    "Arrow-IVLRack_Modernized.tdcad",
                    "Arrow-IVRack_Modernized.tdcad",
                    "ArrowIV_Missile_Modernized.tdcad",
                    "ArrowIV_Missile_Stowed.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "atlas_mw4_mech",
                DisplayName = "AS7-D Atlas Assault BattleMech (MW4)",
                Role = "100-Ton Assault BattleMech",
                RelativeModelPath = "Mechs/Atlas/AtlasMW4.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 6.963,
                HullLengthMeters = 6.963,
                RawLduLength = 360.21,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(11.250, 17.812, 6.963),
                ForwardAxis = "+Z",
                Status = "Modernized",
                LengthNotes =
                    "100-ton MW4 AS7-D Atlas Assault BattleMech fully modernized across all 14 modular articulated sub-models " +
                    "(Foot, LowerLeg, wide-stance ball-socket ULLeg/URLeg, widened lowered-keel Hips, Torso with sculpted bone-titanium " +
                    "Death's-Head skull & dorsal cowling, twin distinct LRM-10s, lower-left SRM-6 parallel to AC/20 & exposed waist gear train, " +
                    "concept-art Shoulders, UpperArms & LowerArm with emerald Medium Laser pod, dark charcoal CIWS AMS with top tracking radar, " +
                    "and dark gunmetal 5-finger articulated Battle-Fists) plus full AtlasMechRig kinematic posing (AtlasMW4_HeroPose.tdcad). " +
                    "Authored at 1:1 real-world meters (0.01875 m/LDU; 1.0000x relative to Arrow IV, Partisan AA Vehicle & F-16 Piranha). " +
                    "Stands 17.81 m tall x 11.25 m shoulder width x 6.96 m fore-aft depth.",
                Submodels =
                [
                    "AtlasMW4-Torso_Modernized.tdcad",
                    "AtlasMW4-Hips_Modernized.tdcad",
                    "AtlasMW4-LShoulder_Modernized.tdcad",
                    "AtlasMW4-RShoulder_Modernized.tdcad",
                    "AtlasMW4-ULArm_Modernized.tdcad",
                    "AtlasMW4-URArm_Modernized.tdcad",
                    "AtlasMW4-LowerArm_Modernized.tdcad",
                    "AtlasMW4-LHand_Modernized.tdcad",
                    "AtlasMW4-RHand_Modernized.tdcad",
                    "AtlasMW4-ULLeg_Modernized.tdcad",
                    "AtlasMW4-URLeg_Modernized.tdcad",
                    "AtlasMW4-LowerLeg_Modernized.tdcad",
                    "AtlasMW4-Foot_Modernized.tdcad",
                    "AtlasMW4-AMS_Modernized.tdcad"
                ]
            }
        ]
    };

    private ModelRegistryEntry RequireEntry(string modelId) =>
        GetById(modelId) ?? throw new KeyNotFoundException($"Model '{modelId}' is not registered in the TDCAD model registry.");
}
