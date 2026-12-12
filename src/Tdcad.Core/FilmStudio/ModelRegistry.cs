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
/// Structured capability, modernization, rigging, and provenance metadata for a registered model.
/// </summary>
public sealed class ModelMetadata
{
    public bool IsModernized { get; set; }
    public bool RiggedWithWeapons { get; set; }
    public bool RiggedForDestruction { get; set; }
    public bool RiggedForAnimation { get; set; }
    public bool HasFilmStudioRig { get; set; }
    public bool HasSkeletalRig { get; set; }
    public bool HasCustomTextures { get; set; }
    public string SourceFormat { get; set; } = "LDraw";
    public int? BoneCount { get; set; }
    public string? RigClass { get; set; }
    public double? MassTons { get; set; }
    public string? WeightClass { get; set; }
    public List<string>? AnimationFeatures { get; set; }
    public List<string>? WeaponSystems { get; set; }
    public List<string>? DestructionModes { get; set; }
}

/// <summary>
/// Canonical metadata and scale calibration record for a TDCAD model registered in
/// <c>Models/model_registry.json</c>, enabling accurate multi-scale scene composition,
/// renders, and Film Studio animations across ships, aircraft, and vehicles.
/// </summary>
public sealed partial class ModelRegistryEntry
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

    /// <summary>Structured metadata describing modernization, weapons, destruction, animation, and rig capabilities.</summary>
    public ModelMetadata Metadata { get; set; } = new();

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
public sealed partial class ModelRegistry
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

    public int SchemaVersion { get; set; } = 2;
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

    public IReadOnlyList<ModelRegistryEntry> FilterByMetadata(
        bool? isModernized = null,
        bool? riggedWithWeapons = null,
        bool? riggedForDestruction = null,
        bool? riggedForAnimation = null) =>
        Models.Where(m =>
            (!isModernized.HasValue || m.Metadata.IsModernized == isModernized.Value) &&
            (!riggedWithWeapons.HasValue || m.Metadata.RiggedWithWeapons == riggedWithWeapons.Value) &&
            (!riggedForDestruction.HasValue || m.Metadata.RiggedForDestruction == riggedForDestruction.Value) &&
            (!riggedForAnimation.HasValue || m.Metadata.RiggedForAnimation == riggedForAnimation.Value))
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
        SchemaVersion = 2,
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
                Metadata = new ModelMetadata
                {
                    IsModernized = true,
                    RiggedWithWeapons = true,
                    RiggedForDestruction = true,
                    RiggedForAnimation = true,
                    HasFilmStudioRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "LDraw",
                    RigClass = "AvengerShipRig",
                    AnimationFeatures = ["engines", "hellgun_turrets", "pd_turrets", "vls_doors", "lateral_salvo_doors", "spinal_mac_recoil"],
                    WeaponSystems = ["spinal_mac", "hellgun_turrets", "pd_turrets", "dorsal_vls_missiles", "lateral_salvo_missiles"],
                    DestructionModes = ["power_loss", "battle_damage", "hull_breach", "engines_sheared", "bridge_decapitation", "magazine_cookoff", "keel_snap", "reactor_breach"]
                },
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
                Metadata = new ModelMetadata
                {
                    IsModernized = true,
                    RiggedWithWeapons = true,
                    RiggedForDestruction = true,
                    RiggedForAnimation = true,
                    HasFilmStudioRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "LDraw",
                    RigClass = "KirovShipRig",
                    AnimationFeatures = ["engines", "modular_sections"],
                    WeaponSystems = ["pulse_laser_turrets"],
                    DestructionModes = ["power_loss", "hull_charring", "overload", "cataclysmic_11_section_breakup"]
                },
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
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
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
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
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
                Metadata = new ModelMetadata
                {
                    IsModernized = true,
                    RiggedWithWeapons = false,
                    RiggedForDestruction = false,
                    RiggedForAnimation = true,
                    HasFilmStudioRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "LDraw",
                    RigClass = "AtlasCarrierRig",
                    AnimationFeatures = ["bow_hangar_door", "port_wing_hangar_door", "starboard_wing_hangar_door", "engines"]
                },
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
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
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
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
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
                RelativeModelPath = "Aerospace/Fighters/F-16 Piranha Superiority Fighter/Piranha.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 14.3,
                HullLengthMeters = 13.84,
                RawLduLength = 668.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(14.157, 5.818, 14.3),
                ForwardAxis = "+Z",
                Status = "Modernized",
                Metadata = new ModelMetadata
                {
                    IsModernized = true,
                    RiggedWithWeapons = true,
                    RiggedForDestruction = true,
                    RiggedForAnimation = true,
                    HasFilmStudioRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "LDraw",
                    RigClass = "PiranhaFighterRig",
                    AnimationFeatures = ["canopy", "forward_swept_wings", "landing_gear", "gear_doors", "afterburner"],
                    WeaponSystems = ["gau20_autocannon", "hound_aam"],
                    DestructionModes = ["power_loss", "airframe_breakup", "core_explosion"]
                },
                LengthNotes =
                    "Avenger-faction carrier superiority fighter (Attack Flight configuration: forward-swept wings folded -30 deg, " +
                    "retracted nose/wing landing gear, closed canopy, 4x Hound air-to-air missiles, seated cel-shaded HRE Fighter Pilot). " +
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
                RelativeModelPath = "Aerospace/Fighters/F-16 Piranha Superiority Fighter/Piranha_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 14.3,
                HullLengthMeters = 13.84,
                RawLduLength = 668.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(14.836, 5.334, 14.3),
                ForwardAxis = "+Z",
                Status = "Modernized",
                Metadata = new ModelMetadata
                {
                    IsModernized = true,
                    RiggedWithWeapons = true,
                    RiggedForDestruction = true,
                    RiggedForAnimation = true,
                    HasFilmStudioRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "LDraw",
                    RigClass = "PiranhaFighterRig",
                    AnimationFeatures = ["canopy", "forward_swept_wings", "landing_gear", "gear_doors", "afterburner"],
                    WeaponSystems = ["gau20_autocannon", "hound_aam"],
                    DestructionModes = ["power_loss", "airframe_breakup", "core_explosion"]
                },
                LengthNotes =
                    "Avenger-faction carrier superiority fighter (Landed Parasol configuration: forward-swept wings raised to +2 deg parasol, " +
                    "extended wing-mounted main gear & dual-wheel nose gear resting level on tarmac, rear canopy hinged open -42 deg, seated cel-shaded HRE Fighter Pilot). " +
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
                RelativeModelPath = "Aerospace/Fighters/Cheetah/Cheetah.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.625,
                HullLengthMeters = 8.625,
                RawLduLength = 460.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.75, 2.756, 8.625),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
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
                RelativeModelPath = "Aerospace/Fighters/Corsair/Corsair.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.275,
                HullLengthMeters = 13.275,
                RawLduLength = 708.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(12.938, 6.9, 13.275),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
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
                RelativeModelPath = "Aerospace/Fighters/F-11 Heavy Fighter - Stuka/Stuka.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 16.05,
                HullLengthMeters = 16.05,
                RawLduLength = 856.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(15.074, 3.831, 16.05),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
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
                RelativeModelPath = "Aerospace/Fighters/F-12 Fighter - Vampire/Vampire.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.5,
                HullLengthMeters = 13.5,
                RawLduLength = 720.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.5, 3.914, 13.5),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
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
                RelativeModelPath = "Aerospace/Fighters/F-12 Fighter - Vampire/Vampire_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.5,
                HullLengthMeters = 13.5,
                RawLduLength = 720.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.5, 4.046, 13.5),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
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
                RelativeModelPath = "Aerospace/Fighters/F-9 Carrier Fighter - Valkyrie/Valkyrie.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.050,
                HullLengthMeters = 11.050,
                RawLduLength = 586.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(12.244, 3.546, 11.050),
                ForwardAxis = "+Z",
                Status = "Modernized",
                Metadata = new ModelMetadata
                {
                    IsModernized = true,
                    RiggedWithWeapons = true,
                    RiggedForDestruction = true,
                    RiggedForAnimation = true,
                    HasFilmStudioRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "LDraw",
                    RigClass = "ValkyrieFighterRig",
                    AnimationFeatures = ["sliding_canopy", "landing_gear", "gear_doors", "intake_turbine", "vectoring_nozzles", "seated_pilot_head_and_hands", "afterburner"],
                    WeaponSystems = ["nose_medium_lasers", "hound_aam", "apocalypse_space_torpedoes"],
                    DestructionModes = ["power_loss", "airframe_breakup", "core_explosion"]
                },
                LengthNotes =
                    "Exodus Wars minifig-scale F-09 Valkyrie armed carrier configuration (4x Piranha Hound + 2x hero Apocalypse nuclear space torpedoes, 2x IS nose medium lasers, cel-shaded HRE fighter pilot, F-16 style smiling-D belly intake with boundary-layer diverter & rigged 18-blade spinning turbine, retracted carrier gear stowed cleanly inside internal bays, modernized blended body, integrated gull wings, swept aerodynamic wing pylons, 2-bar sliding canopy flush to rear armor hump, gull tails, and gen-5 closed nozzles in Avenger-faction palette). " +
                    "Measures 11.05 m length x 12.24 m wingspan x 3.55 m height.",
                Submodels =
                [
                    "Valkyrie_Body_Modernized.tdcad",
                    "Valkyrie_Intake_Modernized.tdcad",
                    "../F-16 Piranha Superiority Fighter/Piranha_Hound_Modernized.tdcad",
                    "Valkyrie_Apocalypse_Modernized.tdcad",
                    "Valkyrie_LandingGear_Front_Retracted.tdcad",
                    "Valkyrie_LandingGear_Rear_Retracted.tdcad",
                    "../../../Characters/HRE Fighter Pilot/HREFighterPilot_Seated.tdcad",
                    "Valkyrie_Tail_Left_Modernized.tdcad",
                    "Valkyrie_Tail_Right_Modernized.tdcad",
                    "../../../Weapons/IS_WingMediumLaser.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "f09_valkyrie_landed",
                DisplayName = "F-09 Valkyrie Carrier Fighter (Landed)",
                Role = "Carrier Superiority Fighter",
                RelativeModelPath = "Aerospace/Fighters/F-9 Carrier Fighter - Valkyrie/Valkyrie with Landing Gear down.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.050,
                HullLengthMeters = 11.050,
                RawLduLength = 586.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(11.806, 4.286, 11.050),
                ForwardAxis = "+Z",
                Status = "Modernized",
                Metadata = new ModelMetadata
                {
                    IsModernized = true,
                    RiggedWithWeapons = true,
                    RiggedForDestruction = true,
                    RiggedForAnimation = true,
                    HasFilmStudioRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "LDraw",
                    RigClass = "ValkyrieFighterRig",
                    AnimationFeatures = ["sliding_canopy", "landing_gear", "gear_doors", "intake_turbine", "vectoring_nozzles", "seated_pilot_head_and_hands", "afterburner"],
                    WeaponSystems = ["nose_medium_lasers", "hound_aam", "apocalypse_space_torpedoes"],
                    DestructionModes = ["power_loss", "airframe_breakup", "core_explosion"]
                },
                LengthNotes =
                    "Exodus Wars minifig-scale F-09 Valkyrie landed deck configuration (extended carrier-grade nose/main oleo gear resting dead-level at Y=-1.68 m beneath open internal bays, F-16 style belly intake with 18-blade compressor turbine, 2-bar canopy slid +0.95 m forward on flush deck rails, cel-shaded HRE fighter pilot, 2x IS nose medium lasers, modernized blended body, integrated gull wings, swept wing pylons, gull tails, and gen-5 closed nozzles in Avenger-faction palette). " +
                    "Measures 11.05 m length x 11.81 m wingspan x 4.29 m parked height.",
                Submodels =
                [
                    "Valkyrie_Body_Parked.tdcad",
                    "Valkyrie_Intake_Modernized.tdcad",
                    "Valkyrie_LandingGear_Front_Extended.tdcad",
                    "Valkyrie_LandingGear_Rear_Extended.tdcad",
                    "../../../Characters/HRE Fighter Pilot/HREFighterPilot_Seated.tdcad",
                    "Valkyrie_Tail_Left_Modernized.tdcad",
                    "Valkyrie_Tail_Right_Modernized.tdcad",
                    "../../../Weapons/IS_WingMediumLaser.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "sabutai_omnifighter",
                DisplayName = "Sabutai Heavy OmniFighter",
                Role = "Heavy OmniFighter",
                RelativeModelPath = "Aerospace/Fighters/Sabutai/Sabutai_Modernized.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.35,
                HullLengthMeters = 11.40,
                RawLduLength = 658.7,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(12.655, 3.888, 12.35),
                ForwardAxis = "+Z",
                Status = "Modernized",
                Metadata = new ModelMetadata
                {
                    IsModernized = true,
                    RiggedWithWeapons = true,
                    RiggedForDestruction = true,
                    RiggedForAnimation = true,
                    HasFilmStudioRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "LDraw",
                    RigClass = "SabutaiFighterRig",
                    AnimationFeatures = ["canopy", "folding_ventral_fins", "landing_gear", "afterburner"],
                    WeaponSystems = ["clan_er_large_laser", "clan_er_ppc", "clan_medium_pulse_laser", "aero_heavy_bombs", "aero_aa_missiles"],
                    DestructionModes = ["power_loss", "airframe_breakup", "core_explosion"]
                },
                LengthNotes =
                    "Aerodynamically modernized TRO 3055 Clan Sabutai Heavy OmniFighter (Combat Flight configuration: " +
                    "ventral stabilizer fins deployed ÃƒÆ’Ã†â€™ÃƒÂ¢Ã¢â€šÂ¬Ã…Â¡ÃƒÆ’Ã¢â‚¬Å¡Ãƒâ€šÃ‚Â±22 deg on lower-aft fuselage hinge fairings, tricycle gear retracted, semi-transparent canopy closed, " +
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
                    "../../../Weapons/Clan_ERLargeLaser.tdcad",
                    "../../../Weapons/Clan_ERPPC.tdcad",
                    "../../../Weapons/Clan_MediumPulseLaser.tdcad",
                    "../../../Weapons/Aero_HeavyBomb.tdcad",
                    "../../../Weapons/Aero_AAMissile.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "sabutai_omnifighter_landed",
                DisplayName = "Sabutai Heavy OmniFighter (Landed)",
                Role = "Heavy OmniFighter",
                RelativeModelPath = "Aerospace/Fighters/Sabutai/Sabutai_Modernized_Landed.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.35,
                HullLengthMeters = 11.40,
                RawLduLength = 658.7,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(12.655, 4.366, 12.35),
                ForwardAxis = "+Z",
                Status = "Modernized",
                Metadata = new ModelMetadata
                {
                    IsModernized = true,
                    RiggedWithWeapons = true,
                    RiggedForDestruction = true,
                    RiggedForAnimation = true,
                    HasFilmStudioRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "LDraw",
                    RigClass = "SabutaiFighterRig",
                    AnimationFeatures = ["canopy", "folding_ventral_fins", "landing_gear", "afterburner"],
                    WeaponSystems = ["clan_er_large_laser", "clan_er_ppc", "clan_medium_pulse_laser", "aero_heavy_bombs", "aero_aa_missiles"],
                    DestructionModes = ["power_loss", "airframe_breakup", "core_explosion"]
                },
                LengthNotes =
                    "Aerodynamically modernized Sabutai Heavy OmniFighter (Landed / Parked configuration: " +
                    "tricycle landing gear extended level at Y=-1.90m, folding ventral stabilizer fins stowed up ÃƒÆ’Ã†â€™ÃƒÂ¢Ã¢â€šÂ¬Ã…Â¡ÃƒÆ’Ã¢â‚¬Å¡Ãƒâ€šÃ‚Â±96 deg flush against lower-aft fuselage flanks, " +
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
                    "../../../Weapons/Clan_ERLargeLaser.tdcad",
                    "../../../Weapons/Clan_ERPPC.tdcad",
                    "../../../Weapons/Clan_MediumPulseLaser.tdcad",
                    "../../../Weapons/Aero_HeavyBomb.tdcad",
                    "../../../Weapons/Aero_AAMissile.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "sholagar_fighter",
                DisplayName = "Sholagar Light Aerospace Fighter",
                Role = "Light Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Sholagar/Sholagar.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.05,
                HullLengthMeters = 13.05,
                RawLduLength = 696.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.5, 3.6, 13.05),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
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
                RelativeModelPath = "Aerospace/Fighters/Sparrowhawk/Sparrowhawk_Modernized.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.11,
                HullLengthMeters = 12.11,
                RawLduLength = 643.1,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(13.023, 4.647, 12.11),
                ForwardAxis = "+Z",
                Status = "Modernized",
                Metadata = new ModelMetadata
                {
                    IsModernized = true,
                    RiggedWithWeapons = true,
                    RiggedForDestruction = true,
                    RiggedForAnimation = true,
                    HasFilmStudioRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "LDraw",
                    RigClass = "SparrowhawkFighterRig",
                    AnimationFeatures = ["canopy", "sled_landing_gear", "ventral_bay_doors", "afterburner"],
                    WeaponSystems = ["is_heavy_nose_lasers", "is_wing_medium_lasers", "hound_aam"],
                    DestructionModes = ["power_loss", "airframe_breakup", "core_explosion"]
                },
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
                RelativeModelPath = "Aerospace/Fighters/Sparrowhawk/Sparrowhawk_Modernized_Landed.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.11,
                HullLengthMeters = 12.11,
                RawLduLength = 643.1,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(13.023, 5.281, 12.11),
                ForwardAxis = "+Z",
                Status = "Modernized",
                Metadata = new ModelMetadata
                {
                    IsModernized = true,
                    RiggedWithWeapons = true,
                    RiggedForDestruction = true,
                    RiggedForAnimation = true,
                    HasFilmStudioRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "LDraw",
                    RigClass = "SparrowhawkFighterRig",
                    AnimationFeatures = ["canopy", "sled_landing_gear", "ventral_bay_doors", "afterburner"],
                    WeaponSystems = ["is_heavy_nose_lasers", "is_wing_medium_lasers", "hound_aam"],
                    DestructionModes = ["power_loss", "airframe_breakup", "core_explosion"]
                },
                LengthNotes =
                    "Parked aerodynamic SPR-H5 Sparrowhawk Interceptor with middle framed semi-transparent canopy section hinged open (-46 deg), " +
                    "single central vertical tailfin & elongated dorsal intakes, hinged ventral boom bay doors open (ÃƒÆ’Ã†â€™ÃƒÂ¢Ã¢â€šÂ¬Ã…Â¡ÃƒÆ’Ã¢â‚¬Å¡Ãƒâ€šÃ‚Â±84 deg), and twin 5-wheel inline tandem bogie 'sled' landing gear extended level to " +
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
                RelativeModelPath = "Aerospace/Fighters/Stingray/Stingray.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.65,
                HullLengthMeters = 13.65,
                RawLduLength = 728.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(13.5, 2.888, 13.65),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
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
                RelativeModelPath = "Aerospace/Fighters/Yak-163 Fighter - Supercobra/Yak163.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 14.85,
                HullLengthMeters = 14.85,
                RawLduLength = 792.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(11.25, 3.55, 14.85),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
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
                RelativeModelPath = "Aerospace/Fighters/Yak-163 Fighter - Supercobra/Yak163_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 14.85,
                HullLengthMeters = 14.85,
                RawLduLength = 792.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(11.25, 4.243, 14.85),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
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
                RelativeModelPath = "Vehicles/Wheeled/Partisan AA Vehicle/Partisan.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.075,
                HullLengthMeters = 9.075,
                RawLduLength = 484.0,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.250, 5.152, 9.075),
                ForwardAxis = "+Z",
                Status = "Modernized",
                Metadata = new ModelMetadata
                {
                    IsModernized = true,
                    RiggedWithWeapons = true,
                    RiggedForDestruction = false,
                    RiggedForAnimation = true,
                    HasFilmStudioRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "LDraw",
                    RigClass = "PartisanVehicleRig",
                    AnimationFeatures = ["suspension", "front_steering", "6x6_wheels", "turret_yaw", "2axis_radar", "gun_elevation", "rotating_barrels"],
                    WeaponSystems = ["twin_quad_autocannons"]
                },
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
                RelativeModelPath = "Vehicles/Tracked/Arrow IV Assault Vehicle/Arrow-IVTank.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.083,
                HullLengthMeters = 10.050,
                RawLduLength = 537.76,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.450, 6.061, 10.083),
                ForwardAxis = "+Z",
                Status = "Modernized",
                Metadata = new ModelMetadata
                {
                    IsModernized = true,
                    RiggedWithWeapons = true,
                    RiggedForDestruction = false,
                    RiggedForAnimation = true,
                    HasFilmStudioRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "LDraw",
                    RigClass = "Arrow4VehicleRig",
                    AnimationFeatures = ["suspension", "articulated_tracks", "roadwheels_and_sprockets", "turntable_yaw", "launcher_elevation", "blast_doors", "side_laser_turrets", "headlights_taillights"],
                    WeaponSystems = ["arrow_iv_8tube_missile_launcher", "side_small_laser_turrets", "forward_twin_medium_lasers"]
                },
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
                RelativeModelPath = "Mechs/Assault/Atlas/AtlasMW4.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 6.963,
                HullLengthMeters = 6.963,
                RawLduLength = 360.21,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(11.250, 17.812, 6.963),
                ForwardAxis = "+Z",
                Status = "Modernized",
                Metadata = new ModelMetadata
                {
                    IsModernized = true,
                    RiggedWithWeapons = true,
                    RiggedForDestruction = false,
                    RiggedForAnimation = true,
                    HasFilmStudioRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "LDraw",
                    RigClass = "AtlasMechRig",
                    MassTons = 100,
                    WeightClass = "Assault",
                    AnimationFeatures = ["16bone_biped_fk_ik", "locomotion_walk_cycle", "torso_twist", "articulated_arms_and_hands", "ams_turret_and_radar"],
                    WeaponSystems = ["ac20_autocannon", "twin_lrm10", "srm6", "twin_arm_medium_lasers", "ams_ciws"]
                },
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
            },
            new ModelRegistryEntry
            {
                Id = "air_control_tower",
                DisplayName = "Air Control Tower",
                Role = "Airfield Control Tower",
                RelativeModelPath = "Buildings/Air Control Tower/AirControlTower.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.849,
                HullLengthMeters = 10.849,
                RawLduLength = 578.61,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(16.661, 17.100, 10.849),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Air Control Tower imported from AirControlTower.ldr at 0.01875 m/LDU (1:1 meters), inlining custom 3144x.dat. " +
                    "Measures 10.85 m length x 16.66 m width x 17.10 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "bt_gun_turret",
                DisplayName = "BT Gun Turret",
                Role = "Defensive Gun Turret",
                RelativeModelPath = "Buildings/BT Gun Turret/BTGunTurret.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 6.000,
                HullLengthMeters = 6.000,
                RawLduLength = 320.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.227, 2.838, 6.000),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale BT Gun Turret imported from BTGunTurret.dat at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 6.00 m length x 6.23 m width x 2.84 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "bt_missile_turret",
                DisplayName = "BT Missile Turret",
                Role = "Defensive Missile Turret",
                RelativeModelPath = "Buildings/BT Gun Turret/BTMissileTurret.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 6.000,
                HullLengthMeters = 6.000,
                RawLduLength = 319.99,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.000, 3.141, 6.000),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale BT Missile Turret imported from BTMissileTurret.dat at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 6.00 m length x 6.00 m width x 3.14 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "clan_admin_building",
                DisplayName = "Clan Admin Building",
                Role = "Clan Administration Complex",
                RelativeModelPath = "Buildings/Clan Admin Building/ClanAdminBuilding.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 14.736,
                HullLengthMeters = 14.736,
                RawLduLength = 785.92,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(21.128, 12.375, 14.736),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Clan Admin Building imported from ClanAdminBuilding.dat at 0.01875 m/LDU (1:1 meters), inlining custom 7930x.dat and preserving 5 modular submodels. " +
                    "Measures 14.74 m length x 21.13 m width x 12.38 m height.",
                Submodels =
                [
                    "ClanAdmin-Dome.tdcad",
                    "Tree1.tdcad",
                    "Staisright.tdcad",
                    "stairsleft.tdcad",
                    "Clanwarrior.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "command_center",
                DisplayName = "Command Center",
                Role = "Base Command Complex",
                RelativeModelPath = "Buildings/Command Center/CommandCenter.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 34.500,
                HullLengthMeters = 34.500,
                RawLduLength = 1840.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(34.500, 26.588, 34.500),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Command Center imported from CommandCenter.dat at 0.01875 m/LDU (1:1 meters), inlining custom 3939x.dat, 43708.dat, and 73435x.dat, substituting 4740.dat for missing 214.dat, and preserving 4 modular submodels. " +
                    "Measures 34.50 m length x 34.50 m width x 26.59 m height.",
                Submodels =
                [
                    "CommandCenterMainHall.tdcad",
                    "CommandCenterTower.tdcad",
                    "CommandCenterSideWing.tdcad",
                    "CommandCenterMonolith.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "component_warehouse",
                DisplayName = "Component Warehouse",
                Role = "Logistics & Supply Warehouse",
                RelativeModelPath = "Buildings/Component Warehouse/ComponentWarehouse.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 16.500,
                HullLengthMeters = 16.500,
                RawLduLength = 880.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(25.500, 5.700, 16.500),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Component Warehouse imported from ComponentWarehouse.ldr at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 16.50 m length x 25.50 m width x 5.70 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "container_stack",
                DisplayName = "Container Stack",
                Role = "Cargo Container Stack",
                RelativeModelPath = "Buildings/Container Stack/ContainerStack.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 15.000,
                HullLengthMeters = 15.000,
                RawLduLength = 800.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.750, 7.800, 15.000),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Container Stack imported from ArtyCrate.mpd at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 15.00 m length x 6.75 m width x 7.80 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "elemental_barracks",
                DisplayName = "Elemental Barracks",
                Role = "Elemental Troop Barracks",
                RelativeModelPath = "Buildings/Elemental Barracks/ElementalBarracks.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 22.957,
                HullLengthMeters = 22.957,
                RawLduLength = 1224.38,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(15.000, 8.576, 22.957),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Elemental Barracks imported from ElementalBarracks.ldr at 0.01875 m/LDU (1:1 meters), inlining 50746.dat and preserving ClanElementalArmor.tdcad submodel. " +
                    "Measures 22.96 m length x 15.00 m width x 8.58 m height.",
                Submodels =
                [
                    "ClanElementalArmor.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "farmhouse",
                DisplayName = "Farmhouse",
                Role = "Civilian Farmhouse",
                RelativeModelPath = "Buildings/Farmhouse/Farmhouse.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 15.375,
                HullLengthMeters = 15.375,
                RawLduLength = 820.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(17.006, 6.525, 15.375),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Farmhouse imported from Farmhouse.ldr at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 15.38 m length x 17.01 m width x 6.53 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "fighter_hangar",
                DisplayName = "Fighter Hangar",
                Role = "Aerospace Fighter Hangar",
                RelativeModelPath = "Buildings/Fighter Hangar/FighterHanger.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 29.625,
                HullLengthMeters = 29.625,
                RawLduLength = 1580.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(21.000, 9.825, 29.625),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Fighter Hangar imported from FighterHanger.ldr at 0.01875 m/LDU (1:1 meters), inlining 41883.dat and preserving Sholagar.tdcad & AerospacePilot.tdcad submodels. " +
                    "Measures 29.63 m length x 21.00 m width x 9.83 m height.",
                Submodels =
                [
                    "Sholagar.tdcad",
                    "AerospacePilot.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "gas_tank",
                DisplayName = "Gas Tank",
                Role = "Industrial Storage Tank",
                RelativeModelPath = "Buildings/Gas Tank/GasTank.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 7.875,
                HullLengthMeters = 7.875,
                RawLduLength = 420.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.500, 7.350, 7.875),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Gas Tank imported from GasTank.ldr at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 7.88 m length x 4.50 m width x 7.35 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "gate_control",
                DisplayName = "Gate Control",
                Role = "Perimeter Gate Control",
                RelativeModelPath = "Buildings/Gate Control/GateControl.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 5.250,
                HullLengthMeters = 5.250,
                RawLduLength = 280.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(10.125, 15.938, 5.250),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Gate Control tower imported from GateControl.ldr at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 5.25 m length x 10.13 m width x 15.94 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "hazmat_tank_and_sphere",
                DisplayName = "HazMat Tank & Sphere",
                Role = "Hazardous Material Storage",
                RelativeModelPath = "Buildings/HazMat Sphere/TankAndSphere.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 14.711,
                HullLengthMeters = 14.711,
                RawLduLength = 784.59,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(15.248, 10.500, 14.711),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale HazMat Tank & Sphere assembly imported from TankAndSphere.ldr at 0.01875 m/LDU (1:1 meters), substituting 4070.dat for 4070p01.dat and preserving FuelTank.tdcad & HazMat-Sphere.tdcad submodels. " +
                    "Measures 14.71 m length x 15.25 m width x 10.50 m height.",
                Submodels =
                [
                    "FuelTank.tdcad",
                    "HazMat-Sphere.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "heavy_gate",
                DisplayName = "Heavy Gate",
                Role = "Fortified Perimeter Gate",
                RelativeModelPath = "Buildings/Heavy Gate/HeavyGate.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.500,
                HullLengthMeters = 10.500,
                RawLduLength = 560.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(25.500, 12.300, 10.500),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Heavy Gate imported from HeavyGate.ldr at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 10.50 m length x 25.50 m width x 12.30 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "heavy_wall_segment",
                DisplayName = "Heavy Wall Segment",
                Role = "Fortified Perimeter Wall",
                RelativeModelPath = "Buildings/Heavy Wall/HeavyWallSegment.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.500,
                HullLengthMeters = 10.500,
                RawLduLength = 560.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(25.500, 12.300, 10.500),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Heavy Wall segment imported from HeavyWallSegment.ldr at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 10.50 m length x 25.50 m width x 12.30 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "heavy_wall_corner",
                DisplayName = "Heavy Wall Corner",
                Role = "Fortified Wall Corner",
                RelativeModelPath = "Buildings/Heavy Wall Corner/HeavyWallCornerpiece.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 19.125,
                HullLengthMeters = 19.125,
                RawLduLength = 1020.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(19.125, 12.300, 19.125),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Heavy Wall cornerpiece imported from HeavyWallCornerpiece.ldr at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 19.13 m length x 19.13 m width x 12.30 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "heavy_wall_end",
                DisplayName = "Heavy Wall End",
                Role = "Fortified Wall Endpiece",
                RelativeModelPath = "Buildings/Heavy Wall End/HeavyWallEndpiece.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.500,
                HullLengthMeters = 10.500,
                RawLduLength = 560.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(12.000, 12.300, 10.500),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Heavy Wall endpiece imported from HeavyWallEndpiece.ldr at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 10.50 m length x 12.00 m width x 12.30 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "heavy_wall_t_piece",
                DisplayName = "Heavy Wall T-Piece",
                Role = "Fortified Wall Junction",
                RelativeModelPath = "Buildings/Heavy Wall T-Piece/HeavyWallTpiece.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 19.125,
                HullLengthMeters = 19.125,
                RawLduLength = 1020.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(27.750, 12.300, 19.125),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Heavy Wall T-piece junction imported from HeavyWallTpiece.ldr at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 19.13 m length x 27.75 m width x 12.30 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "house_with_pool",
                DisplayName = "House with Pool",
                Role = "Civilian Residence",
                RelativeModelPath = "Buildings/House with Pool/House-with-pool.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 23.625,
                HullLengthMeters = 23.625,
                RawLduLength = 1260.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(22.790, 8.550, 23.625),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale House with Pool imported from House-with-pool.ldr at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 23.63 m length x 22.79 m width x 8.55 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "hpg_station",
                DisplayName = "HPG Station",
                Role = "HyperPulse Generator Facility",
                RelativeModelPath = "Buildings/HPG/HPG.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 19.741,
                HullLengthMeters = 19.741,
                RawLduLength = 1052.85,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(20.760, 18.863, 19.741),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale HPG Station imported from HPG.dat at 0.01875 m/LDU (1:1 meters), inlining custom 42060/42061/50304/50304s01/50305 parts, resolving official 45729.dat dish, and preserving 8 modular submodels. " +
                    "Measures 19.74 m length x 20.76 m width x 18.86 m height.",
                Submodels =
                [
                    "HPG-Center.tdcad",
                    "HPG-Antenna.tdcad",
                    "HPG-Dish.tdcad",
                    "HPG-Wing-A.tdcad",
                    "HPG-CenterPanel.tdcad",
                    "HPG-Wall-B.tdcad",
                    "HPG-Wall-A.tdcad",
                    "HPG-Wing-B.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "hq_building",
                DisplayName = "HQ Building",
                Role = "Military Headquarters",
                RelativeModelPath = "Buildings/HQ/HQ.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.588,
                HullLengthMeters = 13.588,
                RawLduLength = 724.71,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(16.650, 15.820, 13.588),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale HQ Building imported from HQ.ldr at 0.01875 m/LDU (1:1 meters), inlining 2454dg/2875dg/3660dg/3660s01dg/3754dg/4216dg/4460red/30249dg parts and preserving 5 modular submodels. " +
                    "Measures 13.59 m length x 16.65 m width x 15.82 m height.",
                Submodels =
                [
                    "HQ-building.dat.tdcad",
                    "HQ-dish.tdcad",
                    "HQ-supportA.tdcad",
                    "HQ-supportB.tdcad",
                    "HQ-windows.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "large_gate_control",
                DisplayName = "Large Gate Control",
                Role = "Heavy Perimeter Gate Control",
                RelativeModelPath = "Buildings/Large Gate Control/LargeGateControl.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 5.250,
                HullLengthMeters = 5.250,
                RawLduLength = 280.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(10.875, 15.047, 5.250),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Large Gate Control tower imported from LargeGateControl.ldr at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 5.25 m length x 10.88 m width x 15.05 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "main_power_generator",
                DisplayName = "Main Power Generator",
                Role = "Base Fusion Power Plant",
                RelativeModelPath = "Buildings/Main Power Generator/PowerGenerator.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 20.250,
                HullLengthMeters = 20.250,
                RawLduLength = 1080.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(21.000, 10.575, 20.250),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Main Power Generator imported from PowerGenerator.ldr at 0.01875 m/LDU (1:1 meters), inlining 50746.dat. " +
                    "Measures 20.25 m length x 21.00 m width x 10.58 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "mechbay",
                DisplayName = "Mechbay",
                Role = "BattleMech Repair & Gantry Bay",
                RelativeModelPath = "Buildings/Mechbay/Mechbay.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 18.443,
                HullLengthMeters = 18.443,
                RawLduLength = 983.65,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(21.135, 14.400, 18.443),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Mechbay imported from Mechbay.ldr at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 18.44 m length x 21.14 m width x 14.40 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "mechwarrior_barracks",
                DisplayName = "Mechwarrior Barracks",
                Role = "MechWarrior Quarters",
                RelativeModelPath = "Buildings/Mechwarrior Barracks/MechwarriorBarracks.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 18.000,
                HullLengthMeters = 18.000,
                RawLduLength = 960.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(18.188, 11.719, 18.000),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Mechwarrior Barracks imported from MechwarriorBarracks.ldr at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 18.00 m length x 18.19 m width x 11.72 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "mission_control",
                DisplayName = "Mission Control",
                Role = "Tactical Mission Control",
                RelativeModelPath = "Buildings/Mission Control/MissionControl.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 24.000,
                HullLengthMeters = 24.000,
                RawLduLength = 1280.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(27.375, 6.225, 24.000),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Mission Control building imported from MissionControl.ldr at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 24.00 m length x 27.38 m width x 6.23 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "orbital_power_uplink",
                DisplayName = "Orbital Power Uplink",
                Role = "Orbital Power & HPG Uplink",
                RelativeModelPath = "Buildings/Orbital Power Uplink/HPGBuilding.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 17.040,
                HullLengthMeters = 17.040,
                RawLduLength = 908.78,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(21.614, 19.791, 17.040),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Orbital Power Uplink imported from HPGBuilding.dat at 0.01875 m/LDU (1:1 meters), inlining 3185x/4476x/7930x parts and preserving PowerGenerator.tdcad & HPGDish.tdcad submodels. " +
                    "Measures 17.04 m length x 21.61 m width x 19.79 m height.",
                Submodels =
                [
                    "PowerGenerator.tdcad",
                    "HPGDish.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "perimeter_alarm",
                DisplayName = "Perimeter Alarm",
                Role = "Perimeter Sensor Tower",
                RelativeModelPath = "Buildings/Perimeter Alarm/PerimeterAlarm.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 3.750,
                HullLengthMeters = 3.750,
                RawLduLength = 200.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.250, 9.244, 3.750),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Perimeter Alarm tower imported from PerimeterAlarm.ldr at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 3.75 m length x 5.25 m width x 9.24 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "primus_palace",
                DisplayName = "Primus Palace",
                Role = "ComStar Primus Citadel",
                RelativeModelPath = "Buildings/Primus Palace/PrimusPalace.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 33.750,
                HullLengthMeters = 33.750,
                RawLduLength = 1800.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(33.750, 35.962, 33.750),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Primus Palace imported from PrimusPalace.dat at 0.01875 m/LDU (1:1 meters), preserving PrimusPalacePillar.tdcad & ComStarPrimus2.tdcad submodels. " +
                    "Measures 33.75 m length x 33.75 m width x 35.96 m height.",
                Submodels =
                [
                    "PrimusPalacePillar.tdcad",
                    "ComStarPrimus2.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "resource_bunker",
                DisplayName = "Resource Bunker",
                Role = "Armored Supply & Fuel Bunker",
                RelativeModelPath = "Buildings/Resource Bunker/ResourceBunker.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 15.000,
                HullLengthMeters = 15.000,
                RawLduLength = 800.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(12.578, 4.275, 15.000),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Resource Bunker imported from ResourceBunker.ldr at 0.01875 m/LDU (1:1 meters), substituting 3004p01.dat for m3004p01.dat and preserving FuelTruck.tdcad submodel. " +
                    "Measures 15.00 m length x 12.58 m width x 4.28 m height.",
                Submodels =
                [
                    "FuelTruck.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "service_vehicle",
                DisplayName = "Service Vehicle",
                Role = "Airfield Support Vehicle",
                RelativeModelPath = "Buildings/Service Vehicle/ServiceVehicle.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 4.012,
                HullLengthMeters = 4.012,
                RawLduLength = 214.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(2.250, 2.231, 4.012),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Service Vehicle imported from ServiceVehicle.ldr at 0.01875 m/LDU (1:1 meters), inlining s8.dat. " +
                    "Measures 4.01 m length x 2.25 m width x 2.23 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "support_building",
                DisplayName = "Support Building",
                Role = "Base Support Facility",
                RelativeModelPath = "Buildings/Support Building/SupportBuilding.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.844,
                HullLengthMeters = 12.844,
                RawLduLength = 685.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(11.625, 5.100, 12.844),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Support Building imported from SupportBuilding.ldr at 0.01875 m/LDU (1:1 meters). " +
                    "Measures 12.84 m length x 11.63 m width x 5.10 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "turret_control",
                DisplayName = "Turret Control",
                Role = "Defensive Turret Control Tower",
                RelativeModelPath = "Buildings/Turret Control/TurretControl.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 7.594,
                HullLengthMeters = 7.594,
                RawLduLength = 405.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.875, 14.835, 7.594),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Turret Control tower imported from TurretControl.ldr at 0.01875 m/LDU (1:1 meters), stripping 2 invalid MLCad Unknown placeholders. " +
                    "Measures 7.59 m length x 7.88 m width x 14.84 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "underground_bunker",
                DisplayName = "Underground Bunker",
                Role = "Hardened Underground Bunker",
                RelativeModelPath = "Buildings/Underground Bunker/UndergroundBunker.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 20.250,
                HullLengthMeters = 20.250,
                RawLduLength = 1080.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(18.000, 5.550, 20.250),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Underground Bunker imported from UndergroundBunker.ldr at 0.01875 m/LDU (1:1 meters), inlining custom 6187x.dat. " +
                    "Measures 20.25 m length x 18.00 m width x 5.55 m height.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "vehicle_hangar",
                DisplayName = "Vehicle Hangar",
                Role = "Combat Vehicle Hangar",
                RelativeModelPath = "Buildings/Vehicle Hangar/Vehiclehangar.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.762,
                HullLengthMeters = 13.762,
                RawLduLength = 734.00,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(12.000, 5.175, 13.762),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes =
                    "Minifig-scale Vehicle Hangar imported from Vehiclehangar.ldr at 0.01875 m/LDU (1:1 meters), preserving FuelTruck.tdcad submodel. " +
                    "Measures 13.76 m length x 12.00 m width x 5.18 m height.",
                Submodels =
                [
                    "FuelTruck.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "citizen_rebel_male",
                DisplayName = "Citizen Rebel Male (HL2)",
                Role = "Human Rebel Infantry",
                RelativeModelPath = "Characters/Citizen Rebel Male/CitizenRebelMale.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 0.489,
                HullLengthMeters = 0.489,
                RawLduLength = null,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(1.322, 1.836, 0.489),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 68,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes =
                    "High-detail Source Engine human mesh (5,039 tris, 68 ValveBiped bones, 7 PNG textures) imported from Garry's Mod HL2 VPK (models/humans/group03/male_07.mdl) at 0.0254 m/unit (1:1 meters). " +
                    "Stands 1.836 m tall x 1.322 m arm span x 0.489 m depth; rig & skin weights stored in CitizenRebelMale.rig.json.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "rda_flight_pilot",
                DisplayName = "RDA Flight Pilot",
                Role = "Human Aerospace Pilot",
                RelativeModelPath = "Characters/RDA Flight Pilot/RDAFlightPilot.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 0.440,
                HullLengthMeters = 0.440,
                RawLduLength = null,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(1.301, 1.880, 0.440),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 76,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes =
                    "High-detail Source Engine human pilot mesh (34,637 tris, 76 bones, including helmet visor & EyeRefract eyes) imported from Workshop 3843070079 .gma (models/player/rda/rda_flight_pilot.mdl) at 0.0254 m/unit (1:1 meters). " +
                    "Stands 1.880 m tall x 1.301 m arm span x 0.440 m depth; shared mesh/rig/visor/normal maps live in Characters/Basic Fighter Pilot/ (FighterPilot.obj, FighterPilot.rig.json).",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "hre_fighter_pilot",
                DisplayName = "HRE Fighter Pilot",
                Role = "Human Aerospace Pilot (HRE Cel-Shaded)",
                RelativeModelPath = "Characters/HRE Fighter Pilot/HREFighterPilot.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 0.440,
                HullLengthMeters = 0.440,
                RawLduLength = null,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(1.301, 1.880, 0.440),
                ForwardAxis = "+Z",
                Status = "Modernized",
                Metadata = new ModelMetadata
                {
                    IsModernized = true,
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 76,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes =
                    "Cel-shaded HRE fighter pilot variant sharing FighterPilot.obj & FighterPilot.rig.json from Characters/Basic Fighter Pilot/ (34,637 tris, 76 bones, 1:1 meters). " +
                    "Stands 1.880 m tall x 1.301 m arm span x 0.440 m depth; all letter/company markings erased and RDA emblems replaced by HRE emblem across helmet, chest collar, back, and shoulders.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "rda_marine",
                DisplayName = "RDA Marine",
                Role = "Human Colonial Marine",
                RelativeModelPath = "Characters/RDA Marine/RDAMarine.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 0.392,
                HullLengthMeters = 0.392,
                RawLduLength = null,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(1.076, 1.836, 0.392),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 50,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes =
                    "High-detail Source Engine colonial marine mesh (20,115 tris, 50 bones, 19 PNG textures) imported from Workshop 3843070079 .gma (models/player/rda/rda_soldier_marine.mdl) at 0.0254 m/unit (1:1 meters). " +
                    "Stands 1.836 m tall x 1.076 m arm span x 0.392 m depth; rig & skin weights stored in RDAMarine.rig.json.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "unsc_fleet_officer",
                DisplayName = "UNSC Fleet Officer",
                Role = "Human Naval Officer",
                RelativeModelPath = "Characters/UNSC Fleet Officer/UNSCFleetOfficer.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 0.376,
                HullLengthMeters = 0.376,
                RawLduLength = null,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(1.335, 1.849, 0.376),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 62,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes =
                    "High-detail MDL v49 Source Engine naval officer mesh (12,732 tris, 62 bones, 17 PNG textures) imported from Workshop 3017276625 + shared head pack 2956202041 (models/valk/halo4/unsc/characters/fleetofficer/fleet_male_01.mdl) at 0.0254 m/unit (1:1 meters). " +
                    "Stands 1.849 m tall x 1.335 m arm span x 0.376 m depth; rig & skin weights stored in UNSCFleetOfficer.rig.json.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "lambda_marine",
                DisplayName = "Lambda Marine",
                Role = "Human Combat Marine",
                RelativeModelPath = "Characters/Lambda Marine/LambdaMarine.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 0.371,
                HullLengthMeters = 0.371,
                RawLduLength = null,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(1.362, 1.851, 0.371),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 27,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes =
                    "High-detail Source Engine combat marine mesh (2,210 tris, 27 bones, 6 PNG textures) imported from LZMA-compressed Workshop 1104005219 _legacy.bin (models/npc/marine.mdl) at 0.0254 m/unit (1:1 meters). " +
                    "Stands 1.851 m tall x 1.362 m arm span x 0.371 m depth; rig & skin weights stored in LambdaMarine.rig.json.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "zerg_zergling",
                DisplayName = "StarCraft II Zergling",
                Role = "Zerg Fast Swarmer",
                RelativeModelPath = "Aliens/Zerg/Zergling/Zergling.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 3.446,
                HullLengthMeters = 3.446,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(1.268, 1.963, 3.446),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 32,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "StarCraft II Zergling bio-form (3,937 tris, 32 bones, 2 PNGs) from Workshop 1639765950 at 0.0254 m/unit (1:1 meters). Measures 1.27m W x 1.96m H x 3.45m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "zerg_baneling",
                DisplayName = "StarCraft II Baneling",
                Role = "Zerg Acid Swarmer",
                RelativeModelPath = "Aliens/Zerg/Baneling/Baneling.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 3.765,
                HullLengthMeters = 3.765,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(3.384, 2.407, 3.765),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 52,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "StarCraft II Baneling bio-form (16,490 tris, 52 bones, 2 PNGs) from Workshop 1639765950 at 0.0254 m/unit (1:1 meters). Measures 3.38m W x 2.41m H x 3.77m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "zerg_roach",
                DisplayName = "StarCraft II Roach",
                Role = "Zerg Armored Assault",
                RelativeModelPath = "Aliens/Zerg/Roach/Roach.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 3.615,
                HullLengthMeters = 3.615,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(3.386, 2.143, 3.615),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 28,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "StarCraft II Roach bio-form (18,100 tris, 28 bones, 2 PNGs) from Workshop 1639765950 at 0.0254 m/unit (1:1 meters). Measures 3.39m W x 2.14m H x 3.62m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "zerg_hydralisk",
                DisplayName = "StarCraft II Hydralisk",
                Role = "Zerg Ranged Hunter-Killer",
                RelativeModelPath = "Aliens/Zerg/Hydralisk/Hydralisk.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 6.968,
                HullLengthMeters = 6.968,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(4.733, 3.695, 6.968),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 46,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "StarCraft II Hydralisk bio-form (15,084 tris, 46 bones, 2 PNGs) from Workshop 1639765950 at 0.0254 m/unit (1:1 meters). Measures 4.73m W x 3.70m H x 6.97m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "zerg_mutalisk",
                DisplayName = "StarCraft II Mutalisk",
                Role = "Zerg Aerial Flyer",
                RelativeModelPath = "Aliens/Zerg/Mutalisk/Mutalisk.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 3.451,
                HullLengthMeters = 3.451,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(14.057, 5.629, 3.451),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 28,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "StarCraft II Mutalisk flyer (10,456 tris, 28 bones, 3 PNGs) from Workshop 1639765950 at 0.0254 m/unit (1:1 meters). Measures 14.06m span x 5.63m H x 3.45m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "zerg_ultralisk",
                DisplayName = "StarCraft II Ultralisk",
                Role = "Zerg Siege Behemoth",
                RelativeModelPath = "Aliens/Zerg/Ultralisk/Ultralisk.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 28.535,
                HullLengthMeters = 28.535,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(20.739, 22.672, 28.535),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 45,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "StarCraft II Ultralisk siege bio-titan (14,732 tris, 45 bones, 2 PNGs) from Workshop 1639765950 at 0.0254 m/unit (1:1 meters). Measures 20.74m W x 22.67m H x 28.54m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "tyranid_hormagaunt",
                DisplayName = "Tyranid Hormagaunt",
                Role = "Tyranid Bio-Swarmer",
                RelativeModelPath = "Aliens/Tyranids/Hormagaunt/Hormagaunt.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 3.873,
                HullLengthMeters = 3.873,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(1.726, 1.394, 3.873),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 55,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "WH40K Space Marine 2 Tyranid Hormagaunt (42,146 tris, 55 bones, 8 PNGs) from Workshop 3365717694 at 0.0254 m/unit (1:1 meters). Measures 1.73m W x 1.39m H x 3.87m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "tyranid_termagant",
                DisplayName = "Tyranid Termagant",
                Role = "Tyranid Bio-Gunner",
                RelativeModelPath = "Aliens/Tyranids/Termagant/Termagant.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 3.601,
                HullLengthMeters = 3.601,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(1.115, 1.395, 3.601),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 87,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "WH40K Space Marine 2 Tyranid Termagant (41,508 tris, 87 bones, 10 PNGs) from Workshop 3365717694 at 0.0254 m/unit (1:1 meters). Measures 1.12m W x 1.40m H x 3.60m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "tyranid_warrior",
                DisplayName = "Tyranid Warrior",
                Role = "Tyranid Synapse Warrior",
                RelativeModelPath = "Aliens/Tyranids/Tyranid Warrior/TyranidWarrior.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 4.244,
                HullLengthMeters = 4.244,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(1.873, 2.754, 4.244),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 107,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "WH40K Space Marine 2 Tyranid Warrior (54,312 tris, 107 bones, 9 PNGs) from Workshop 3365717694 at 0.0254 m/unit (1:1 meters). Measures 1.87m W x 2.75m H x 4.24m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "tyranid_lictor",
                DisplayName = "Tyranid Lictor",
                Role = "Tyranid Vanguard Stalker",
                RelativeModelPath = "Aliens/Tyranids/Lictor/Lictor.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 4.939,
                HullLengthMeters = 4.939,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(3.060, 3.889, 4.939),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 76,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "WH40K Space Marine 2 Tyranid Lictor (120,067 tris, 76 bones, 16 PNGs) from Workshop 3365717694 at 0.0254 m/unit (1:1 meters). Measures 3.06m W x 3.89m H x 4.94m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "tyranid_carnifex",
                DisplayName = "Tyranid Carnifex",
                Role = "Tyranid Living Battering Ram",
                RelativeModelPath = "Aliens/Tyranids/Carnifex/Carnifex.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 8.307,
                HullLengthMeters = 8.307,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(4.845, 4.024, 8.307),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 121,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "WH40K Space Marine 2 Tyranid Carnifex (295,757 tris, 121 bones, 18 PNGs) from Workshop 3365717694 at 0.0254 m/unit (1:1 meters). Measures 4.85m W x 4.02m H x 8.31m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "tyranid_hive_tyrant",
                DisplayName = "Tyranid Hive Tyrant",
                Role = "Tyranid Apex Commander",
                RelativeModelPath = "Aliens/Tyranids/Hive Tyrant/HiveTyrant.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 10.581,
                HullLengthMeters = 10.581,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(7.566, 6.603, 10.581),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 126,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "WH40K Space Marine 2 Tyranid Hive Tyrant (264,228 tris, 126 bones, 20 PNGs) from Workshop 3365717694 at 0.0254 m/unit (1:1 meters). Measures 7.57m W x 6.60m H x 10.58m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "tyranid_zoanthrope",
                DisplayName = "Tyranid Zoanthrope",
                Role = "Tyranid Warp Psyker",
                RelativeModelPath = "Aliens/Tyranids/Zoanthrope/Zoanthrope.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 2.533,
                HullLengthMeters = 2.533,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(2.099, 5.375, 2.533),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 74,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "WH40K Space Marine 2 Tyranid Zoanthrope (50,356 tris, 74 bones, 12 PNGs) from Workshop 3365717694 at 0.0254 m/unit (1:1 meters). Measures 2.10m W x 5.38m H x 2.53m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "tyranid_genestealer",
                DisplayName = "Tyranid Genestealer",
                Role = "Tyranid Shock Ambush Organism",
                RelativeModelPath = "Aliens/Tyranids/Genestealer/Genestealer.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 1.869,
                HullLengthMeters = 1.869,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(2.097, 1.825, 1.869),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 55,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "WH40K Tyranid Genestealer (3,916 tris, 55 bones, 6 PNGs) from Workshop 3827745736 at 0.0254 m/unit (1:1 meters). Measures 2.10m W x 1.83m H x 1.87m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "mw5_dire_wolf",
                DisplayName = "Dire Wolf (Daishi) OmniMech",
                Role = "100-Ton Clan Assault OmniMech",
                RelativeModelPath = "Mechs/Assault/Dire Wolf/DireWolf.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 12.411,
                HullLengthMeters = 12.411,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(9.429, 16.674, 12.411),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 56,
                    MassTons = 100,
                    WeightClass = "Assault",
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "MW5 100-ton Dire Wolf (Daishi) OmniMech (36,051 tris, 56 bones, 9 PNGs) from Workshop 3851665634 at 0.0254 m/unit (1:1 meters). Stands 16.67m H x 9.43m W x 12.41m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "mw5_ebon_jaguar",
                DisplayName = "Ebon Jaguar (Cauldron-Born)",
                Role = "65-Ton Clan Heavy OmniMech",
                RelativeModelPath = "Mechs/Heavy/Ebon Jaguar/EbonJaguar.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 13.245,
                HullLengthMeters = 13.245,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(8.815, 14.824, 13.245),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 58,
                    MassTons = 65,
                    WeightClass = "Heavy",
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "MW5 65-ton Ebon Jaguar OmniMech (42,090 tris, 58 bones, 9 PNGs) from Workshop 3851665634 at 0.0254 m/unit (1:1 meters). Stands 14.82m H x 8.82m W x 13.25m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "mw5_mad_dog",
                DisplayName = "Mad Dog (Vulture) OmniMech",
                Role = "60-Ton Clan Heavy Fire-Support Mech",
                RelativeModelPath = "Mechs/Heavy/Mad Dog/MadDog.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 11.505,
                HullLengthMeters = 11.505,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(7.639, 15.966, 11.505),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 62,
                    MassTons = 60,
                    WeightClass = "Heavy",
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "MW5 60-ton Mad Dog (Vulture) OmniMech (29,526 tris, 62 bones, 9 PNGs) from Workshop 3851665634 at 0.0254 m/unit (1:1 meters). Stands 15.97m H x 7.64m W x 11.51m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "mw5_summoner",
                DisplayName = "Summoner (Thor) OmniMech",
                Role = "70-Ton Clan Heavy Jump Mech",
                RelativeModelPath = "Mechs/Heavy/Summoner/Summoner.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 11.915,
                HullLengthMeters = 11.915,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(8.364, 15.881, 11.915),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 53,
                    MassTons = 70,
                    WeightClass = "Heavy",
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "MW5 70-ton Summoner (Thor) OmniMech (30,408 tris, 53 bones, 9 PNGs) from Workshop 3851665634 at 0.0254 m/unit (1:1 meters). Stands 15.88m H x 8.36m W x 11.92m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "mw5_stormcrow",
                DisplayName = "Stormcrow (Ryoken) OmniMech",
                Role = "55-Ton Clan Medium OmniMech",
                RelativeModelPath = "Mechs/Medium/Stormcrow/Stormcrow.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 10.148,
                HullLengthMeters = 10.148,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(6.661, 13.800, 10.148),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 61,
                    MassTons = 55,
                    WeightClass = "Medium",
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "MW5 55-ton Stormcrow (Ryoken) OmniMech (35,405 tris, 61 bones, 8 PNGs) from Workshop 3851665634 at 0.0254 m/unit (1:1 meters). Stands 13.80m H x 6.66m W x 10.15m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "mwo_timber_wolf",
                DisplayName = "Timber Wolf (Mad Cat) OmniMech",
                Role = "75-Ton Clan Heavy OmniMech",
                RelativeModelPath = "Mechs/Heavy/Timber Wolf/TimberWolf.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 8.210,
                HullLengthMeters = 8.210,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(12.032, 16.663, 8.210),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 30,
                    MassTons = 75,
                    WeightClass = "Heavy",
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "MWO 75-ton Timber Wolf (Mad Cat) OmniMech (16,990 tris, 30 bones, 6 PNGs) from Workshop 3095113517 at 0.0254 m/unit (1:1 meters). Stands 16.66m H x 12.03m W x 8.21m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "mwo_atlas",
                DisplayName = "AS7-D Atlas (MWO Mesh)",
                Role = "100-Ton Inner Sphere Assault Mech",
                RelativeModelPath = "Mechs/Assault/Atlas MWO/AtlasMWO.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 7.072,
                HullLengthMeters = 7.072,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(14.037, 19.577, 7.072),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 52,
                    MassTons = 100,
                    WeightClass = "Assault",
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "MWO 100-ton AS7-D Atlas mesh (47,920 tris, 52 bones, 2 PNGs) from Workshop 3095113517 at 0.0254 m/unit (1:1 meters). Stands 19.58m H x 14.04m W x 7.07m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "mwo_awesome",
                DisplayName = "AWS-8Q Awesome",
                Role = "80-Ton Inner Sphere Assault Mech",
                RelativeModelPath = "Mechs/Assault/Awesome/Awesome.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 6.099,
                HullLengthMeters = 6.099,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(12.906, 18.123, 6.099),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 18,
                    MassTons = 80,
                    WeightClass = "Assault",
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "MWO 80-ton AWS-8Q Awesome (16,544 tris, 18 bones, 4 PNGs) from Workshop 3095113517 at 0.0254 m/unit (1:1 meters). Stands 18.12m H x 12.91m W x 6.10m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "mwo_catapult",
                DisplayName = "CPLT-C1 Catapult",
                Role = "65-Ton Inner Sphere Missile Support Mech",
                RelativeModelPath = "Mechs/Heavy/Catapult/Catapult.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 10.432,
                HullLengthMeters = 10.432,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(12.570, 18.429, 10.432),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 12,
                    MassTons = 65,
                    WeightClass = "Heavy",
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "MWO 65-ton CPLT-C1 Catapult (21,866 tris, 12 bones, 4 PNGs) from Workshop 3095113517 at 0.0254 m/unit (1:1 meters). Stands 18.43m H x 12.57m W x 10.43m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "mwo_dragon",
                DisplayName = "DRG-1N Dragon",
                Role = "60-Ton Inner Sphere Heavy Cavalry Mech",
                RelativeModelPath = "Mechs/Heavy/Dragon/Dragon.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 9.993,
                HullLengthMeters = 9.993,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(15.824, 16.517, 9.993),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 12,
                    MassTons = 60,
                    WeightClass = "Heavy",
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "MWO 60-ton DRG-1N Dragon (17,555 tris, 12 bones, 4 PNGs) from Workshop 3095113517 at 0.0254 m/unit (1:1 meters). Stands 16.52m H x 15.82m W x 9.99m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "mwo_raven",
                DisplayName = "RVN-3L Raven",
                Role = "35-Ton Inner Sphere Recon Light Mech",
                RelativeModelPath = "Mechs/Light/Raven/Raven.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 8.737,
                HullLengthMeters = 8.737,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(6.771, 12.132, 8.737),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 10,
                    MassTons = 35,
                    WeightClass = "Light",
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "MWO 35-ton RVN-3L Raven (15,954 tris, 10 bones, 4 PNGs) from Workshop 3095113517 at 0.0254 m/unit (1:1 meters). Stands 12.13m H x 6.77m W x 8.74m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "bt_hetzer",
                DisplayName = "Hetzer Wheeled Assault Gun",
                Role = "40-Ton Wheeled AC/20 Tank Destroyer",
                RelativeModelPath = "Vehicles/Wheeled/Hetzer/Hetzer.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 3.985,
                HullLengthMeters = 3.985,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(6.789, 3.875, 3.985),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 10,
                    AnimationFeatures = ["skeletal_rig", "gun_mount", "wheels_and_treads"]
                },
                LengthNotes = "MW5 Hetzer Wheeled Assault Gun (41,985 tris, 10 bones, 4 PNGs) from Workshop 3848487589 at 0.0254 m/unit (1:1 meters). Measures 6.79m x 3.88m H x 3.99m.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "bt_lrm_carrier",
                DisplayName = "LRM Carrier",
                Role = "60-Ton Tracked Missile Support Vehicle",
                RelativeModelPath = "Vehicles/Tracked/LRM Carrier/LRMCarrier.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 4.180,
                HullLengthMeters = 4.180,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(7.846, 4.267, 4.180),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 3,
                    AnimationFeatures = ["skeletal_rig", "turret"]
                },
                LengthNotes = "MW5 60-ton LRM Carrier (26,969 tris, 3 bones, 9 PNGs) from Workshop 3848487589 at 0.0254 m/unit (1:1 meters). Measures 7.85m x 4.27m H x 4.18m.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "bt_rommel_tank",
                DisplayName = "Rommel Heavy Tank",
                Role = "65-Ton Tracked Main Battle Tank",
                RelativeModelPath = "Vehicles/Tracked/Rommel Tank/RommelTank.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 4.649,
                HullLengthMeters = 4.649,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(8.329, 3.129, 4.649),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 4,
                    AnimationFeatures = ["skeletal_rig", "turret", "gun"]
                },
                LengthNotes = "MW5 65-ton Rommel Heavy Tank (21,045 tris, 4 bones, 7 PNGs) from Workshop 3848487589 at 0.0254 m/unit (1:1 meters). Measures 8.33m x 3.13m H x 4.65m.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "bt_demolisher",
                DisplayName = "Demolisher Heavy Tank",
                Role = "80-Ton Twin AC/20 Assault Tank",
                RelativeModelPath = "Vehicles/Tracked/Demolisher/Demolisher.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 9.818,
                HullLengthMeters = 9.818,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(5.579, 4.135, 9.818),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 1
                },
                LengthNotes = "MW5 80-ton Demolisher Heavy Tank (20,609 tris, 1 bone, 4 PNGs) from Workshop 3849801172 at 0.0254 m/unit (1:1 meters). Measures 5.58m W x 4.14m H x 9.82m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "bt_patton_tank",
                DisplayName = "Patton Heavy Tank",
                Role = "65-Ton Tracked Heavy Tank",
                RelativeModelPath = "Vehicles/Tracked/Patton Tank/PattonTank.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 7.459,
                HullLengthMeters = 7.459,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(4.184, 2.817, 7.459),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 1
                },
                LengthNotes = "MW5 65-ton Patton Heavy Tank (20,447 tris, 1 bone, 4 PNGs) from Workshop 3849801172 at 0.0254 m/unit (1:1 meters). Measures 4.18m W x 2.82m H x 7.46m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "bt_jedgar_hover_tank",
                DisplayName = "J. Edgar Light Hover Tank",
                Role = "25-Ton Fast Hover Tank",
                RelativeModelPath = "Vehicles/Hover/J Edgar Hover Tank/JEdgarHoverTank.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 5.311,
                HullLengthMeters = 5.311,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(2.787, 2.382, 5.311),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 1
                },
                LengthNotes = "MW5 25-ton J. Edgar Hover Tank (11,321 tris, 1 bone, 2 PNGs) from Workshop 3849801172 at 0.0254 m/unit (1:1 meters). Measures 2.79m W x 2.38m H x 5.31m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "bt_jagatai_fighter",
                DisplayName = "Jagatai Heavy OmniFighter",
                Role = "70-Ton Clan Heavy Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Jagatai/Jagatai.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 50.340,
                HullLengthMeters = 50.340,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(54.382, 14.919, 50.340),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 1
                },
                LengthNotes = "BattleTech 3073 Jagatai Heavy OmniFighter (30,099 tris, 1 bone, 3 PNGs) from Workshop 3849451940 at 0.0254 m/unit (1:1 meters). Measures 54.38m span x 14.92m H x 50.34m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "bt_kirghiz_fighter",
                DisplayName = "Kirghiz Heavy OmniFighter",
                Role = "100-Ton Clan Assault Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Kirghiz/Kirghiz.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 67.755,
                HullLengthMeters = 67.755,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(58.685, 18.110, 67.755),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 1
                },
                LengthNotes = "BattleTech 3073 Kirghiz Assault OmniFighter (27,780 tris, 1 bone, 5 PNGs) from Workshop 3849451940 at 0.0254 m/unit (1:1 meters). Measures 58.69m span x 18.11m H x 67.76m L.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "rda_marine_female",
                DisplayName = "RDA Marine (Female)",
                Role = "Human Colonial Marine",
                RelativeModelPath = "Characters/RDA Marine Female/RDAMarineFemale.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 0.365,
                HullLengthMeters = 0.365,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(1.058, 1.806, 0.365),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 50,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "RDA Female Colonial Marine (20,543 tris, 50 bones, 20 PNGs) from Workshop 3843070079 at 0.0254 m/unit (1:1 meters). Stands 1.806m tall.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "rda_scientist",
                DisplayName = "RDA Scientist",
                Role = "Human Research Scientist",
                RelativeModelPath = "Characters/RDA Scientist/RDAScientist.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 0.386,
                HullLengthMeters = 0.386,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(1.007, 1.843, 0.386),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 59,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "RDA Research Scientist in labcoat (17,892 tris, 59 bones, 16 PNGs) from Workshop 3843070079 at 0.0254 m/unit (1:1 meters). Stands 1.843m tall.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "unsc_fleet_officer_female",
                DisplayName = "UNSC Fleet Officer (Female)",
                Role = "Human Naval Officer",
                RelativeModelPath = "Characters/UNSC Fleet Officer Female/UNSCFleetOfficerFemale.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 0.346,
                HullLengthMeters = 0.346,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(1.326, 1.883, 0.346),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 60,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "Halo 4 UNSC Female Fleet Officer (13,524 tris, 60 bones, 21 PNGs) from Workshop 3017276625 + 2956202041 at 0.0254 m/unit (1:1 meters). Stands 1.883m tall.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "unsc_army_trooper",
                DisplayName = "UNSC Army Trooper",
                Role = "Human Army Infantry",
                RelativeModelPath = "Characters/UNSC Army Trooper/UNSCArmyTrooper.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 0.474,
                HullLengthMeters = 0.474,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(1.331, 1.857, 0.474),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 68,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "Halo CEV UNSC Army Trooper (74,298 tris, 68 bones, 11 PNGs) from Workshop 3809889530 + 2956202041 at 0.0254 m/unit (1:1 meters). Stands 1.857m tall.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "mobile_infantry_trooper",
                DisplayName = "Mobile Infantry Trooper",
                Role = "Human Futuristic Trooper",
                RelativeModelPath = "Characters/Mobile Infantry Trooper/MobileInfantryTrooper.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 0.415,
                HullLengthMeters = 0.415,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(1.332, 1.864, 0.415),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 60,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "Starship Troopers Extermination Mobile Infantry Trooper (64,881 tris, 60 bones, 10 PNGs) from Workshop 2979500443 at 0.0254 m/unit (1:1 meters). Stands 1.864m tall.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "imperial_guardsman",
                DisplayName = "Imperial Guardsman",
                Role = "Human Shock Infantry",
                RelativeModelPath = "Characters/Imperial Guardsman/ImperialGuardsman.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 0.427,
                HullLengthMeters = 0.427,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(1.330, 1.855, 0.427),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 58,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "WH40K Imperial Guardsman (4,515 tris, 58 bones, 8 PNGs) from Workshop 863363960 at 0.0254 m/unit (1:1 meters). Stands 1.855m tall.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "sc2_terran_marine",
                DisplayName = "SC2 Terran Marine",
                Role = "CMC Powered Combat Suit Infantry",
                RelativeModelPath = "Characters/SC2 Terran Marine/SC2TerranMarine.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 0.825,
                HullLengthMeters = 0.825,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(1.350, 1.711, 0.825),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 53,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "StarCraft II Terran Marine (11,152 tris, 53 bones, 8 PNGs) from Workshop 1853303786 _legacy.bin at 0.0254 m/unit (1:1 meters). Stands 1.711m tall.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "xcom_citizen_female",
                DisplayName = "XCOM Civilian (Female)",
                Role = "Human Civilian",
                RelativeModelPath = "Characters/XCOM Citizen Female/XCOMCitizenFemale.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 0.323,
                HullLengthMeters = 0.323,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(1.093, 1.769, 0.323),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 72,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "XCOM Female Civilian (4,188 tris, 72 bones, 10 PNGs) from Workshop 527846582 _legacy.bin at 0.0254 m/unit (1:1 meters). Stands 1.769m tall.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "clan_elemental_ba",
                DisplayName = "Clan Elemental Battle Armor",
                Role = "2-Meter Genetically Engineered Battle Armor",
                RelativeModelPath = "Characters/Clan Elemental/ClanElemental.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 1.096,
                HullLengthMeters = 1.096,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(1.664, 2.037, 1.096),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 19,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "MW5 Clan Elemental Battle Armor (139,437 tris, 19 bones, 10 PNGs) from Workshop 3849011126 at 0.0254 m/unit (1:1 meters). Stands 2.037m tall.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "is_battle_armor",
                DisplayName = "Inner Sphere Standard Battle Armor",
                Role = "IS Powered Battle Armor Suit",
                RelativeModelPath = "Characters/IS Battle Armor/ISBattleArmor.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 0.777,
                HullLengthMeters = 0.777,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(1.881, 2.288, 0.777),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    RiggedForAnimation = true,
                    HasSkeletalRig = true,
                    HasCustomTextures = true,
                    SourceFormat = "SourceEngine",
                    BoneCount = 37,
                    AnimationFeatures = ["skeletal_rig"]
                },
                LengthNotes = "MW5 Inner Sphere Battle Armor (40,949 tris, 37 bones, 6 PNGs) from Workshop 3849011126 at 0.0254 m/unit (1:1 meters). Stands 2.288m tall.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "alacorn_tank",
                DisplayName = "Alacorn Heavy Tank",
                Role = "95-Ton Heavy Tank",
                RelativeModelPath = "Vehicles/Tracked/Alacorn/Alacorn.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9,
                HullLengthMeters = 9,
                RawLduLength = 480,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.823, 3.45, 9),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Tracked/Alacorn at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 9 m L x 5.823 m W x 3.45 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "ammo_truck_mc",
                DisplayName = "Ammo Truck (MC)",
                Role = "Logistics Ammunition Truck",
                RelativeModelPath = "Vehicles/Wheeled/AmmoTruck_MC/AmmoTruck.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.215,
                HullLengthMeters = 13.215,
                RawLduLength = 704.8,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.788, 4.148, 13.215),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Wheeled/AmmoTruck_MC at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 13.215 m L x 3.788 m W x 4.148 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "aod_bishop_transport",
                DisplayName = "Bishop Transport (AoD)",
                Role = "Heavy Cargo VTOL Transport",
                RelativeModelPath = "Vehicles/VTOL/AoD_BishopTransport/AoD-Bishop.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 15.555,
                HullLengthMeters = 15.555,
                RawLduLength = 829.6,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(9.938, 12.388, 15.555),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/VTOL/AoD_BishopTransport at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 13 modular submodel(s). Measures 15.555 m L x 9.938 m W x 12.388 m H.",
                Submodels =
                [
                    "AoD-Bishop-chassis.tdcad",
                    "AoD-Bishop-container.tdcad",
                    "AoD-Bishop-engine1.tdcad",
                    "AoD-Bishop-engine2.tdcad",
                    "AoD-Bishop-engine3.tdcad",
                    "AoD-Bishop-engine4.tdcad",
                    "AoD-Bishop-grabber.tdcad",
                    "AoD-Bishop-LeftWing.tdcad",
                    "AoD-Bishop-midsection.tdcad",
                    "AoD-Bishop-RightWing.tdcad",
                    "AoD-Bishop-tail.tdcad",
                    "FreeLegionSoldier.tdcad",
                    "MechwarriorZ.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "aod_cizin",
                DisplayName = "Cizin Hover Tank (AoD)",
                Role = "Heavy Hover Combat Vehicle",
                RelativeModelPath = "Vehicles/Hover/AoD_Cizin/AoD-Cizin.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.025,
                HullLengthMeters = 11.025,
                RawLduLength = 588,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.3, 5.601, 11.025),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Hover/AoD_Cizin at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 4 modular submodel(s). Measures 11.025 m L x 6.3 m W x 5.601 m H.",
                Submodels =
                [
                    "AoD-CizinChassis.tdcad",
                    "AoD-Cizin-LGuns.tdcad",
                    "AoD-Cizin-RGuns.tdcad",
                    "MechwarriorZ.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "bulldog_tank",
                DisplayName = "Bulldog Medium Tank",
                Role = "60-Ton Medium Tank",
                RelativeModelPath = "Vehicles/Tracked/Bulldog/Bulldog.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.166,
                HullLengthMeters = 9.166,
                RawLduLength = 488.85,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.85, 4.931, 9.166),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Tracked/Bulldog at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 2 modular submodel(s). Measures 9.166 m L x 5.85 m W x 4.931 m H.",
                Submodels =
                [
                    "BulldogChassis.tdcad",
                    "BulldogTurret.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "cardinal_transport",
                DisplayName = "Cardinal Transport (MWDA)",
                Role = "Heavy VTOL Transport",
                RelativeModelPath = "Vehicles/VTOL/Cardinal_Transport/Cardinal.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.214,
                HullLengthMeters = 13.214,
                RawLduLength = 704.75,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(13.238, 5.237, 13.214),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/VTOL/Cardinal_Transport at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 6 modular submodel(s). Measures 13.214 m L x 13.238 m W x 5.237 m H.",
                Submodels =
                [
                    "CardinalChassis.tdcad",
                    "CardinalLRotor.tdcad",
                    "CardinalLWing.tdcad",
                    "CardinalRRotor.tdcad",
                    "CardinalRWing.tdcad",
                    "Mechwarrior.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "centipede_scout",
                DisplayName = "Centipede Scout Car",
                Role = "20-Ton Recon Hovercraft",
                RelativeModelPath = "Vehicles/Hover/Centipede/Centipede.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 6.3,
                HullLengthMeters = 6.3,
                RawLduLength = 336,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.75, 2.55, 6.3),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Hover/Centipede at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 6.3 m L x 3.75 m W x 2.55 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "chevalier_tank",
                DisplayName = "Chevalier Light Tank",
                Role = "35-Ton Wheeled Light Tank",
                RelativeModelPath = "Vehicles/Wheeled/Chevalier/Chevalier.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.15,
                HullLengthMeters = 9.15,
                RawLduLength = 488,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.5, 4.102, 9.15),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Wheeled/Chevalier at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 3 modular submodel(s). Measures 9.15 m L x 4.5 m W x 4.102 m H.",
                Submodels =
                [
                    "ChevalierTankChassis.tdcad",
                    "ChevalierTurret.tdcad",
                    "ComGuardDriver.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "condor_hover_tank",
                DisplayName = "Condor Heavy Hover Tank",
                Role = "50-Ton Heavy Hover Tank",
                RelativeModelPath = "Vehicles/Hover/Condor/Condor.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 7.594,
                HullLengthMeters = 7.594,
                RawLduLength = 405.01,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.5, 3.15, 7.594),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Hover/Condor at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 7.594 m L x 4.5 m W x 3.15 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "giggins_apc",
                DisplayName = "Giggins APC (MWDA)",
                Role = "Armored Personnel Carrier",
                RelativeModelPath = "Vehicles/Wheeled/GigginsAPC/MWDA_GigginsAPC.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.925,
                HullLengthMeters = 8.925,
                RawLduLength = 476,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.425, 4.159, 8.925),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Wheeled/GigginsAPC at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 1 modular submodel(s). Measures 8.925 m L x 4.425 m W x 4.159 m H.",
                Submodels =
                [
                    "Driver.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "glory_heavy_tank",
                DisplayName = "Glory Heavy Tank (MWDA)",
                Role = "Heavy Assault Tank",
                RelativeModelPath = "Vehicles/Tracked/Glory/Glory.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 14.906,
                HullLengthMeters = 14.906,
                RawLduLength = 794.99,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.43, 5.688, 14.906),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Tracked/Glory at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 2 modular submodel(s). Measures 14.906 m L x 6.43 m W x 5.688 m H.",
                Submodels =
                [
                    "GloryChassis.tdcad",
                    "GloryTurret.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "hadur_support_vehicle",
                DisplayName = "Hadur Fast Support Vehicle (MWDA)",
                Role = "Missile Support Hovercraft",
                RelativeModelPath = "Vehicles/Hover/Hadur/Hadur.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.424,
                HullLengthMeters = 10.424,
                RawLduLength = 555.95,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.5, 4.695, 10.424),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Hover/Hadur at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 3 modular submodel(s). Measures 10.424 m L x 7.5 m W x 4.695 m H.",
                Submodels =
                [
                    "HadurChassis.tdcad",
                    "HadurLauncher.tdcad",
                    "MechwarriorZ.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "harasser_hover_platform",
                DisplayName = "Harasser Missile Platform",
                Role = "25-Ton Missile Hovercraft",
                RelativeModelPath = "Vehicles/Hover/Harasser/Harasser.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 6.375,
                HullLengthMeters = 6.375,
                RawLduLength = 340,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.088, 2.85, 6.375),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Hover/Harasser at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 6.375 m L x 4.088 m W x 2.85 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "jedgar_hover_tank_lego",
                DisplayName = "J. Edgar Light Hover Tank (LEGO)",
                Role = "25-Ton Fast Hover Tank",
                RelativeModelPath = "Vehicles/Hover/JEdgar/JEdgar.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.272,
                HullLengthMeters = 12.272,
                RawLduLength = 654.51,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(9.123, 3.094, 12.272),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Hover/JEdgar at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 12.272 m L x 9.123 m W x 3.094 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "jes_iii_missile_carrier",
                DisplayName = "JES III Missile Carrier (MWDA)",
                Role = "Wheeled LRM Support Carrier",
                RelativeModelPath = "Vehicles/Wheeled/JESIII/JESIII_MissileCarrier.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.347,
                HullLengthMeters = 12.347,
                RawLduLength = 658.51,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.05, 6.152, 12.347),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Wheeled/JESIII at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 7 modular submodel(s). Measures 12.347 m L x 7.05 m W x 6.152 m H.",
                Submodels =
                [
                    "JES3_chassis.tdcad",
                    "JES3_Crew.tdcad",
                    "JES3_launcher.tdcad",
                    "JES3_Ldoor.tdcad",
                    "JES3_MG.tdcad",
                    "JES3_Rdoor.tdcad",
                    "JES3_wheel.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "long_tom_artillery",
                DisplayName = "Long Tom Mobile Artillery (MWDA)",
                Role = "Heavy Tracked Self-Propelled Artillery",
                RelativeModelPath = "Vehicles/Tracked/LongTomArty/LongTomArty.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 19.676,
                HullLengthMeters = 19.676,
                RawLduLength = 1049.39,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.625, 7.413, 19.676),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Tracked/LongTomArty at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 4 modular submodel(s). Measures 19.676 m L x 5.625 m W x 7.413 m H.",
                Submodels =
                [
                    "LongTomArty-Chassis1.tdcad",
                    "LongTomArty-Chassis2.tdcad",
                    "LongTomArty-GunTurret.tdcad",
                    "LongTomArty-MainGun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "lrm_carrier_lego",
                DisplayName = "LRM Carrier (LEGO)",
                Role = "60-Ton Tracked Missile Support Vehicle",
                RelativeModelPath = "Vehicles/Tracked/LRM-Carrier/LRMCarrier.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.071,
                HullLengthMeters = 9.071,
                RawLduLength = 483.79,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.9, 5.671, 9.071),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Tracked/LRM-Carrier at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 3 modular submodel(s). Measures 9.071 m L x 3.9 m W x 5.671 m H.",
                Submodels =
                [
                    "LRMCarrierTruck.tdcad",
                    "LRMRack.tdcad",
                    "Soldier.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "lrm_carrier_mw4",
                DisplayName = "LRM Carrier (MW4)",
                Role = "60-Ton Missile Support Vehicle",
                RelativeModelPath = "Vehicles/Tracked/LRM_CarrierMw4/Mw4lrm.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.964,
                HullLengthMeters = 8.964,
                RawLduLength = 478.08,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.25, 5.657, 8.964),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Tracked/LRM_CarrierMw4 at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 2 modular submodel(s). Measures 8.964 m L x 5.25 m W x 5.657 m H.",
                Submodels =
                [
                    "LRM4.tdcad",
                    "Mechwarrior.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "mars_assault_vehicle",
                DisplayName = "Mars Assault Vehicle (MWDA)",
                Role = "100-Ton Assault Tank",
                RelativeModelPath = "Vehicles/Tracked/Mars/Mars.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.375,
                HullLengthMeters = 12.375,
                RawLduLength = 660,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.404, 3.919, 12.375),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Tracked/Mars at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 7 modular submodel(s). Measures 12.375 m L x 7.404 m W x 3.919 m H.",
                Submodels =
                [
                    "MarsAssaultTankChassis.tdcad",
                    "MarsAssaultTankLauncher1.tdcad",
                    "MarsAssaultTankLauncher2.tdcad",
                    "MarsAssaultTankLeftSRM.tdcad",
                    "MarsAssaultTankRightSRM.tdcad",
                    "MarsAssaultTankTreads.tdcad",
                    "MarsAssaultTankTurret.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "mobile_hq",
                DisplayName = "Mobile HQ",
                Role = "25-Ton Command Support Vehicle",
                RelativeModelPath = "Vehicles/Wheeled/MobileHQ/MobileHQ.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.238,
                HullLengthMeters = 10.238,
                RawLduLength = 546.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.273, 7.58, 10.238),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Wheeled/MobileHQ at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 10.238 m L x 4.273 m W x 7.58 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "nacon_scout",
                DisplayName = "Nacon Scout Hovertank (MWDA)",
                Role = "Wheeled Armored Scout",
                RelativeModelPath = "Vehicles/Wheeled/Nacon_Scout/Nacon.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 7.306,
                HullLengthMeters = 7.306,
                RawLduLength = 389.65,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.515, 4.078, 7.306),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Wheeled/Nacon_Scout at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 4 modular submodel(s). Measures 7.306 m L x 4.515 m W x 4.078 m H.",
                Submodels =
                [
                    "Mechwarrior.tdcad",
                    "NaconChassis.tdcad",
                    "NaconLeftSide.tdcad",
                    "NaconRightSide.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "pegasus_scout_tank",
                DisplayName = "Pegasus Scout Hover Tank",
                Role = "35-Ton Scout Hover Tank",
                RelativeModelPath = "Vehicles/Hover/Pegasus/Pegasus.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 6.75,
                HullLengthMeters = 6.75,
                RawLduLength = 360,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.75, 2.55, 6.75),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Hover/Pegasus at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 6.75 m L x 3.75 m W x 2.55 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "pegasus_mwda_hover_tank",
                DisplayName = "Pegasus Hover Tank (MWDA)",
                Role = "Light Hover Tank",
                RelativeModelPath = "Vehicles/Hover/Pegasus_MWDA/Pegasus.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.125,
                HullLengthMeters = 10.125,
                RawLduLength = 540,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.25, 3.825, 10.125),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Hover/Pegasus_MWDA at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 2 modular submodel(s). Measures 10.125 m L x 5.25 m W x 3.825 m H.",
                Submodels =
                [
                    "PegasusChassis.tdcad",
                    "PegasusLauncher.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "peregrine_vtol",
                DisplayName = "Peregrine Attack VTOL",
                Role = "Attack Helicopter / VTOL",
                RelativeModelPath = "Vehicles/VTOL/Peregrine/copter_xd.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 15.194,
                HullLengthMeters = 15.194,
                RawLduLength = 810.35,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(13.729, 5.8, 15.194),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/VTOL/Peregrine at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 4 modular submodel(s). Measures 15.194 m L x 13.729 m W x 5.8 m H.",
                Submodels =
                [
                    "copter_fuselage.tdcad",
                    "copter_gun.tdcad",
                    "copter_lmis.tdcad",
                    "copter_rotor.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "pilum_heavy_tank",
                DisplayName = "Pilum Heavy Tank",
                Role = "70-Ton Missile Assault Tank",
                RelativeModelPath = "Vehicles/Wheeled/Pilum/Pilum.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.278,
                HullLengthMeters = 11.278,
                RawLduLength = 601.49,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.45, 4.793, 11.278),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Wheeled/Pilum at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 2 modular submodel(s). Measures 11.278 m L x 6.45 m W x 4.793 m H.",
                Submodels =
                [
                    "PilumChassis.tdcad",
                    "PilumLauncher.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "saracen_hover_tank",
                DisplayName = "Saracen Medium Hover Tank",
                Role = "35-Ton Medium Hover Tank",
                RelativeModelPath = "Vehicles/Hover/Saracen/Saracen.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 6.413,
                HullLengthMeters = 6.413,
                RawLduLength = 342.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.55, 3.15, 6.413),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Hover/Saracen at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 6.413 m L x 5.55 m W x 3.15 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "savannah_master",
                DisplayName = "Savannah Master Hovercraft",
                Role = "5-Ton Ultra-Light Scout Hovercraft",
                RelativeModelPath = "Vehicles/Hover/SavannahMaster/SavannahMaster.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 6.366,
                HullLengthMeters = 6.366,
                RawLduLength = 339.52,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.158, 2.55, 6.366),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Hover/SavannahMaster at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 6.366 m L x 3.158 m W x 2.55 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "saxon_apc",
                DisplayName = "Saxon APC (MWDA)",
                Role = "Hover Armored Personnel Carrier",
                RelativeModelPath = "Vehicles/Hover/SaxonAPC/SaxonAPC.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 6.9,
                HullLengthMeters = 6.9,
                RawLduLength = 368,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.25, 2.7, 6.9),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Hover/SaxonAPC at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 6.9 m L x 5.25 m W x 2.7 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "vehicle_service_vehicle",
                DisplayName = "Service Vehicle (Vehicles)",
                Role = "Airfield Support Vehicle",
                RelativeModelPath = "Vehicles/Wheeled/ServiceVehicle/ServiceVehicle.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 4.013,
                HullLengthMeters = 4.013,
                RawLduLength = 214.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(2.25, 2.231, 4.013),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Wheeled/ServiceVehicle at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 4.013 m L x 2.25 m W x 2.231 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "shandra_acv",
                DisplayName = "Shandra Armored Command Vehicle (MWDA)",
                Role = "Wheeled Armored Command Vehicle",
                RelativeModelPath = "Vehicles/Wheeled/Shandra/Shandra.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 7.831,
                HullLengthMeters = 7.831,
                RawLduLength = 417.65,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.75, 3.394, 7.831),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Wheeled/Shandra at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 2 modular submodel(s). Measures 7.831 m L x 3.75 m W x 3.394 m H.",
                Submodels =
                [
                    "Officer.tdcad",
                    "Soldier.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "skanda_vtol",
                DisplayName = "Skanda Attack VTOL (MWDA)",
                Role = "Tracked Heavy Tank",
                RelativeModelPath = "Vehicles/Tracked/Skanda/Skanda.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 7.838,
                HullLengthMeters = 7.838,
                RawLduLength = 418.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.553, 3.579, 7.838),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Tracked/Skanda at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 3 modular submodel(s). Measures 7.838 m L x 5.553 m W x 3.579 m H.",
                Submodels =
                [
                    "SkandaChassis.tdcad",
                    "SkandaLGun.tdcad",
                    "SkandaRGun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "sm1_tank_destroyer",
                DisplayName = "SM1 Tank Destroyer (MWDA)",
                Role = "Heavy Tank Destroyer",
                RelativeModelPath = "Vehicles/Hover/SM1TankDestroyer/SM1TankDestroyer.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.044,
                HullLengthMeters = 11.044,
                RawLduLength = 589.01,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.185, 3.646, 11.044),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Hover/SM1TankDestroyer at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 7 modular submodel(s). Measures 11.044 m L x 7.185 m W x 3.646 m H.",
                Submodels =
                [
                    "Calamity.tdcad",
                    "SM1TankDestroyerChassis.tdcad",
                    "SM1TankDestroyerFins.tdcad",
                    "SM1TankDestroyerLCabin.tdcad",
                    "SM1TankDestroyerMainGun.tdcad",
                    "SM1TankDestroyerMGs.tdcad",
                    "SM1TankDestroyerRCabin.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "sortek_assault_craft",
                DisplayName = "Sortek Assault Craft (MWDA)",
                Role = "Hover Assault Craft",
                RelativeModelPath = "Vehicles/Hover/Sortek/Sortek.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.5,
                HullLengthMeters = 10.5,
                RawLduLength = 560,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6, 3.941, 10.5),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Hover/Sortek at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 5 modular submodel(s). Measures 10.5 m L x 6 m W x 3.941 m H.",
                Submodels =
                [
                    "Mechwarrior.tdcad",
                    "SortekChassis.tdcad",
                    "SortekLGun.tdcad",
                    "SortekRGun.tdcad",
                    "SortekTurret.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "striker_light_tank",
                DisplayName = "Striker Light Tank",
                Role = "35-Ton Wheeled Light Tank",
                RelativeModelPath = "Vehicles/Wheeled/Striker/LEGO_Striker.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.112,
                HullLengthMeters = 9.112,
                RawLduLength = 485.97,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.35, 4.796, 9.112),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Wheeled/Striker at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 2 modular submodel(s). Measures 9.112 m L x 4.35 m W x 4.796 m H.",
                Submodels =
                [
                    "Strikerchassis.tdcad",
                    "strikermissilepod.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "swiftwind_scout_car",
                DisplayName = "Swiftwind Scout Car",
                Role = "15-Ton Armored Recon Car",
                RelativeModelPath = "Vehicles/Wheeled/Swiftwind/Swiftwind.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 5.224,
                HullLengthMeters = 5.224,
                RawLduLength = 278.61,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(2.983, 2.88, 5.224),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Wheeled/Swiftwind at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 5.224 m L x 2.983 m W x 2.88 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "tamerlane_tank",
                DisplayName = "Tamerlane Strike Tank (MWDA)",
                Role = "Medium Strike Tank",
                RelativeModelPath = "Vehicles/Hover/Tamerlane/Tamerlane.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 6.375,
                HullLengthMeters = 6.375,
                RawLduLength = 340,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.675, 3.612, 6.375),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Hover/Tamerlane at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 6.375 m L x 3.675 m W x 3.612 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "tokugawa_heavy_tank",
                DisplayName = "Tokugawa Heavy Tank (MWDA)",
                Role = "60-Ton Heavy Tank",
                RelativeModelPath = "Vehicles/Wheeled/Tokugawa/TokugawaTank.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.14,
                HullLengthMeters = 11.14,
                RawLduLength = 594.13,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.5, 4.502, 11.14),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Wheeled/Tokugawa at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 3 modular submodel(s). Measures 11.14 m L x 7.5 m W x 4.502 m H.",
                Submodels =
                [
                    "TokugawaChassis.tdcad",
                    "TokugawaGun.tdcad",
                    "TokugawaTurret.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "towed_arrow_iv",
                DisplayName = "Towed Arrow IV Artillery (MWDA)",
                Role = "Towed Artillery Launcher",
                RelativeModelPath = "Vehicles/Wheeled/TowedArrowIV/TowedArrow-IV.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.231,
                HullLengthMeters = 10.231,
                RawLduLength = 545.65,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.783, 7.444, 10.231),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Wheeled/TowedArrowIV at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 2 modular submodel(s). Measures 10.231 m L x 5.783 m W x 7.444 m H.",
                Submodels =
                [
                    "DI-towed-Arrow-IVRack.tdcad",
                    "DI-towed-Arrow-IVTrailer.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "von_luckner_tank",
                DisplayName = "Von Luckner Heavy Tank",
                Role = "75-Ton Heavy Assault Tank",
                RelativeModelPath = "Vehicles/Tracked/Von_Luckner/Von-Luckner.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.738,
                HullLengthMeters = 11.738,
                RawLduLength = 626.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.25, 7.312, 11.738),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Tracked/Von_Luckner at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 3 modular submodel(s). Measures 11.738 m L x 5.25 m W x 7.312 m H.",
                Submodels =
                [
                    "tank_gun.tdcad",
                    "tank_ht.tdcad",
                    "tank_tur.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "warrior_vtol",
                DisplayName = "Warrior Attack Helicopter",
                Role = "21-Ton Combat VTOL",
                RelativeModelPath = "Vehicles/VTOL/Warrior/Warrior.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.75,
                HullLengthMeters = 9.75,
                RawLduLength = 520,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.381, 4.284, 9.75),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/VTOL/Warrior at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 9.75 m L x 6.381 m W x 4.284 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "zibler_fast_strike",
                DisplayName = "Zibler Fast Strike Tank (MWDA)",
                Role = "Fast Strike Tank",
                RelativeModelPath = "Vehicles/Hover/Zibler/Zibler.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.975,
                HullLengthMeters = 9.975,
                RawLduLength = 532,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.65, 4.462, 9.975),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw vehicle imported from Vehicles/Hover/Zibler at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 3 modular submodel(s). Measures 9.975 m L x 4.65 m W x 4.462 m H.",
                Submodels =
                [
                    "MechwarriorZ.tdcad",
                    "Ziblerchassis.tdcad",
                    "Ziblerturret.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "archer_am",
                DisplayName = "Archer Artillery Mortar (AM)",
                Role = "Wheeled Self-Propelled Mortar",
                RelativeModelPath = "Vehicles/Wheeled/Archer_AM/Archer.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.006,
                HullLengthMeters = 11.006,
                RawLduLength = 586.99,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.95, 6, 11.006),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/Archer_AM/Archer.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 7 modular submodel(s). Measures 11.006 m L x 7.95 m W x 6 m H.",
                Submodels =
                [
                    "Archer_Cannon_Barrel.tdcad",
                    "Archer_Tire.tdcad",
                    "Archer_Chassis_Side_Back.tdcad",
                    "Archer_Chassis_Side_Front_Right.tdcad",
                    "Archer_Chassis_Side_Front_Left.tdcad",
                    "Archer_Chassis.tdcad",
                    "Archer_Cannon_Platform.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "av200_ac",
                DisplayName = "AV-200 Armored Car",
                Role = "Wheeled Armored Scout Car",
                RelativeModelPath = "Vehicles/Wheeled/AV-200_AC/AV200.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 6.806,
                HullLengthMeters = 6.806,
                RawLduLength = 362.99,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.375, 3.394, 6.806),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/AV-200_AC/AV200.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 4 modular submodel(s). Measures 6.806 m L x 3.375 m W x 3.394 m H.",
                Submodels =
                [
                    "AV200_Tire.tdcad",
                    "AV200_Chassis.tdcad",
                    "AV200_Door_Back.tdcad",
                    "AV200_Gun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "av400_ac",
                DisplayName = "AV-400 Armored Car",
                Role = "Wheeled Armored Car",
                RelativeModelPath = "Vehicles/Wheeled/AV-400_AC/AV400.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 7.627,
                HullLengthMeters = 7.627,
                RawLduLength = 406.77,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.9, 3.094, 7.627),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/AV-400_AC/AV400.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 4 modular submodel(s). Measures 7.627 m L x 3.9 m W x 3.094 m H.",
                Submodels =
                [
                    "AV400_Tire.tdcad",
                    "AV400_Door.tdcad",
                    "AV400_Chassis.tdcad",
                    "AV400_Turret.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "av401_ac",
                DisplayName = "AV-401 Armored Car",
                Role = "Wheeled Armored Car",
                RelativeModelPath = "Vehicles/Wheeled/AV-401_AC/AV401.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 7.622,
                HullLengthMeters = 7.622,
                RawLduLength = 406.51,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.317, 3.861, 7.622),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/AV-401_AC/AV401.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 4 modular submodel(s). Measures 7.622 m L x 5.317 m W x 3.861 m H.",
                Submodels =
                [
                    "AV401_Tire.tdcad",
                    "AV401_Turret.tdcad",
                    "AV401_Door.tdcad",
                    "AV401_Chassis.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "av412_ac",
                DisplayName = "AV-412 Armored Car",
                Role = "Wheeled Gun Armored Car",
                RelativeModelPath = "Vehicles/Wheeled/AV-412_AC/AV412.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 7.641,
                HullLengthMeters = 7.641,
                RawLduLength = 407.52,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.9, 4.031, 7.641),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/AV-412_AC/AV412.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 5 modular submodel(s). Measures 7.641 m L x 3.9 m W x 4.031 m H.",
                Submodels =
                [
                    "AV412_Tire.tdcad",
                    "AV412_Door.tdcad",
                    "AV412_Chassis.tdcad",
                    "AV412_Turret.tdcad",
                    "AV412_Gun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "av423_ac",
                DisplayName = "AV-423 Armored Car",
                Role = "Wheeled Heavy Armored Car",
                RelativeModelPath = "Vehicles/Wheeled/AV-423_AC/AV423.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.541,
                HullLengthMeters = 8.541,
                RawLduLength = 455.52,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.9, 4.311, 8.541),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/AV-423_AC/AV423.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 5 modular submodel(s). Measures 8.541 m L x 3.9 m W x 4.311 m H.",
                Submodels =
                [
                    "AV423_Tire.tdcad",
                    "AV423_Door.tdcad",
                    "AV423_Chassis.tdcad",
                    "AV423_Gun_Primary.tdcad",
                    "AV423_Turret.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "av500_ac",
                DisplayName = "AV-500 Heavy Armored Car",
                Role = "8x8 Heavy Wheeled Assault Car",
                RelativeModelPath = "Vehicles/Wheeled/AV-500_AC/AV500.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.297,
                HullLengthMeters = 11.297,
                RawLduLength = 602.51,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(8.1, 4.667, 11.297),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/AV-500_AC/AV500.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 8 modular submodel(s). Substitutes 4150.dat for 4150P104.DAT. Measures 11.297 m L x 8.1 m W x 4.667 m H.",
                Submodels =
                [
                    "AV500_Tire.tdcad",
                    "AV500_Door_Bottom.tdcad",
                    "AV500_Chassis.tdcad",
                    "AV500_Gun_Secondary.tdcad",
                    "AV500_Side.tdcad",
                    "AV500_Door_Top.tdcad",
                    "AV500_Gun_Primary.tdcad",
                    "AV500_Turret.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "badger_av",
                DisplayName = "Badger Armored Vehicle",
                Role = "Wheeled Armored Fighting Vehicle",
                RelativeModelPath = "Vehicles/Wheeled/Badger_AV/Badger.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 7.632,
                HullLengthMeters = 7.632,
                RawLduLength = 407.04,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.24, 3.787, 7.632),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/Badger_AV/Badger.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 6 modular submodel(s). Measures 7.632 m L x 4.24 m W x 3.787 m H.",
                Submodels =
                [
                    "Badger_Tire.tdcad",
                    "Badger_Axil.tdcad",
                    "Badger_Front.tdcad",
                    "Badger_Chassis.tdcad",
                    "Badger_Turret.tdcad",
                    "Badger_Turret_Gun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "buccaneer_av",
                DisplayName = "Buccaneer Armored Vehicle",
                Role = "Wheeled Turreted Combat Vehicle",
                RelativeModelPath = "Vehicles/Wheeled/Buccaneer_AV/Buccaneer.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.006,
                HullLengthMeters = 8.006,
                RawLduLength = 426.99,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.656, 3.75, 8.006),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/Buccaneer_AV/Buccaneer.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 4 modular submodel(s). Measures 8.006 m L x 3.656 m W x 3.75 m H.",
                Submodels =
                [
                    "Buccaneer_Tire.tdcad",
                    "Buccaneer_Chassis.tdcad",
                    "Buccaneer_Chassis_Back.tdcad",
                    "Buccaneer_Turret.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "civveh_fire_engine",
                DisplayName = "Spaceport Fire Engine",
                Role = "Wheeled Emergency Fire Engine",
                RelativeModelPath = "Vehicles/Wheeled/CivVeh_Fire_Engine/FireEngine.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.025,
                HullLengthMeters = 11.025,
                RawLduLength = 588,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.525, 4.3, 11.025),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/CivVeh_Fire_Engine/FireEngine.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 4 modular submodel(s). Measures 11.025 m L x 3.525 m W x 4.3 m H.",
                Submodels =
                [
                    "FireEngine_Chassis_Front.tdcad",
                    "FireEngine_Tire.tdcad",
                    "FireEngine_Chassis.tdcad",
                    "FireEngine_Nozzle.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "mash_ambulance",
                DisplayName = "MASH Ambulance",
                Role = "Wheeled Medical Evacuation Truck",
                RelativeModelPath = "Vehicles/Wheeled/CivVeh_MASH_Ambulance/MASH_Ambulance.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 22.312,
                HullLengthMeters = 22.312,
                RawLduLength = 1189.97,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.25, 6.076, 22.312),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/CivVeh_MASH_Ambulance/MASH_Ambulance.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 4 modular submodel(s). Measures 22.312 m L x 5.25 m W x 6.076 m H.",
                Submodels =
                [
                    "MASH_Ambulance_Tire.tdcad",
                    "MASH_Ambulance_Door.tdcad",
                    "MASH_Ambulance_Base.tdcad",
                    "MASH_Ambulance_Container.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "mash_ambulance_b",
                DisplayName = "MASH Ambulance (Variant B)",
                Role = "Wheeled Medical Evacuation Truck",
                RelativeModelPath = "Vehicles/Wheeled/CivVeh_MASH_Ambulance/MASH_Ambulance_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 22.238,
                HullLengthMeters = 22.238,
                RawLduLength = 1186.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.5, 5.1, 22.238),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/CivVeh_MASH_Ambulance/MASH_Ambulance_B.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 4 modular submodel(s). Measures 22.238 m L x 4.5 m W x 5.1 m H.",
                Submodels =
                [
                    "MASH_Ambulance_Tire.tdcad",
                    "MASH_Ambulance_Door.tdcad",
                    "MASH_Ambulance_Base_B.tdcad",
                    "MASH_Ambulance_Container.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "mash_surgery_truck",
                DisplayName = "MASH Surgery Truck (Travel)",
                Role = "Wheeled Mobile Field Hospital Rig",
                RelativeModelPath = "Vehicles/Wheeled/CivVeh_MASH_Surgery_Truck/MASH_SurgeryTruck.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 31.744,
                HullLengthMeters = 31.744,
                RawLduLength = 1693.01,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.45, 5.963, 31.744),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/CivVeh_MASH_Surgery_Truck/MASH_SurgeryTruck.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 5 modular submodel(s). Measures 31.744 m L x 6.45 m W x 5.963 m H.",
                Submodels =
                [
                    "MASH_SurgeryTruck_Base.tdcad",
                    "MASH_SurgeryTruck_Trailer_A.tdcad",
                    "MASH_SurgeryTruck_Airtank.tdcad",
                    "MASH_SurgeryTruck_Table.tdcad",
                    "MASH_SurgeryTruck_TrailerDoor.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "mash_surgery_truck_deployed",
                DisplayName = "MASH Surgery Truck (Deployed)",
                Role = "Wheeled Mobile Field Hospital Rig",
                RelativeModelPath = "Vehicles/Wheeled/CivVeh_MASH_Surgery_Truck/MASH_SurgeryTruck_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 32.854,
                HullLengthMeters = 32.854,
                RawLduLength = 1752.21,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(15.667, 6.075, 32.854),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/CivVeh_MASH_Surgery_Truck/MASH_SurgeryTruck_B.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 5 modular submodel(s). Measures 32.854 m L x 15.667 m W x 6.075 m H.",
                Submodels =
                [
                    "MASH_SurgeryTruck_Base.tdcad",
                    "MASH_SurgeryTruck_Trailer_B.tdcad",
                    "MASH_SurgeryTruck_TrailerDoor.tdcad",
                    "MASH_SurgeryTruck_Airtank.tdcad",
                    "MASH_SurgeryTruck_Table.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "spaceport_patrol_car",
                DisplayName = "Spaceport Patrol Car",
                Role = "Wheeled Security Patrol Car",
                RelativeModelPath = "Vehicles/Wheeled/CivVeh_Spaceport_Patrol_Car/SpaceportCar.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.65,
                HullLengthMeters = 10.65,
                RawLduLength = 568,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.6, 3.934, 10.65),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/CivVeh_Spaceport_Patrol_Car/SpaceportCar.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 7 modular submodel(s). Measures 10.65 m L x 3.6 m W x 3.934 m H.",
                Submodels =
                [
                    "SpaceportCar_Tire.tdcad",
                    "SpaceportCar_Body.tdcad",
                    "SpaceportCar_Turret.tdcad",
                    "SpaceportCar_Door_A.tdcad",
                    "SpaceportCar_Roof.tdcad",
                    "SpaceportCar_Door_B.tdcad",
                    "SpaceportCar_Gun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "spaceport_patrol_car_open",
                DisplayName = "Spaceport Patrol Car (Open Doors)",
                Role = "Wheeled Security Patrol Car",
                RelativeModelPath = "Vehicles/Wheeled/CivVeh_Spaceport_Patrol_Car/SpaceportCar_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.65,
                HullLengthMeters = 10.65,
                RawLduLength = 568,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6, 3.934, 10.65),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/CivVeh_Spaceport_Patrol_Car/SpaceportCar_B.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 7 modular submodel(s). Measures 10.65 m L x 6 m W x 3.934 m H.",
                Submodels =
                [
                    "SpaceportCar_Tire.tdcad",
                    "SpaceportCar_Door_B.tdcad",
                    "SpaceportCar_Body.tdcad",
                    "SpaceportCar_Door_A.tdcad",
                    "SpaceportCar_Turret.tdcad",
                    "SpaceportCar_Roof.tdcad",
                    "SpaceportCar_Gun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "dagger_av",
                DisplayName = "Dagger Armored Vehicle",
                Role = "Wheeled Reconnaissance Vehicle",
                RelativeModelPath = "Vehicles/Wheeled/Dagger_AV/Dagger.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.756,
                HullLengthMeters = 8.756,
                RawLduLength = 466.99,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.656, 3.638, 8.756),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/Dagger_AV/Dagger.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 5 modular submodel(s). Measures 8.756 m L x 3.656 m W x 3.638 m H.",
                Submodels =
                [
                    "Dagger_Tire.tdcad",
                    "Dagger_Chassis.tdcad",
                    "Dagger_Turret.tdcad",
                    "Dagger_Bar.tdcad",
                    "Dagger_Turret_Gun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "enforcer_ac",
                DisplayName = "Enforcer Armored Car",
                Role = "Wheeled Missile & Cannon Car",
                RelativeModelPath = "Vehicles/Wheeled/Enforcer_AC/Enforcer.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.756,
                HullLengthMeters = 8.756,
                RawLduLength = 466.99,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.9, 3.75, 8.756),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/Enforcer_AC/Enforcer.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 5 modular submodel(s). Substitutes 3069b.dat for 3069BP30.DAT and 3020.dat for 3020A.DAT. Measures 8.756 m L x 3.9 m W x 3.75 m H.",
                Submodels =
                [
                    "Enforcer_Tire.tdcad",
                    "Enforcer_Chassis.tdcad",
                    "Enforcer_Turret.tdcad",
                    "Enforcer_Cannon.tdcad",
                    "Enforcer_Missile.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "guppy_av",
                DisplayName = "Guppy Armored Vehicle",
                Role = "Wheeled Light Support Vehicle",
                RelativeModelPath = "Vehicles/Wheeled/Guppy_AV/Guppy.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 6.694,
                HullLengthMeters = 6.694,
                RawLduLength = 357.01,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.34, 3.034, 6.694),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/Guppy_AV/Guppy.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 3 modular submodel(s). Measures 6.694 m L x 5.34 m W x 3.034 m H.",
                Submodels =
                [
                    "Guppy_Tire.tdcad",
                    "Guppy_Chassis.tdcad",
                    "Guppy_Gun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "paladin_ifv",
                DisplayName = "Paladin Infantry Fighting Vehicle",
                Role = "Wheeled Infantry Fighting Vehicle",
                RelativeModelPath = "Vehicles/Wheeled/Paladin_IFV/Paladin.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.475,
                HullLengthMeters = 11.475,
                RawLduLength = 612,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.1, 5.081, 11.475),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/Paladin_IFV/Paladin.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 8 modular submodel(s). Measures 11.475 m L x 5.1 m W x 5.081 m H.",
                Submodels =
                [
                    "Paladin_Tire.tdcad",
                    "Paladin_Axle.tdcad",
                    "Paladin_Cannon_Left.tdcad",
                    "Paladin_Chassis.tdcad",
                    "Paladin_Door_Side.tdcad",
                    "Paladin_Cannon_Right.tdcad",
                    "Paladin_Turret_Back.tdcad",
                    "Paladin_Turret_Back_Gun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "repair_rig_acv",
                DisplayName = "Repair Rig Armored Command Vehicle",
                Role = "Heavy Wheeled Field Repair & Laser Rig",
                RelativeModelPath = "Vehicles/Wheeled/Repair_Rig_ACV/RepairRig_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 31.575,
                HullLengthMeters = 31.575,
                RawLduLength = 1684,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(11.1, 6.281, 31.575),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/Repair_Rig_ACV/RepairRig_A.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 12 modular submodel(s). Measures 31.575 m L x 11.1 m W x 6.281 m H.",
                Submodels =
                [
                    "RepairRig_Body_Rear.tdcad",
                    "RepairRig_Body_Front.tdcad",
                    "RepairRig_Body_Wheels_Rear.tdcad",
                    "RepairRig_Body_Wheels_Front.tdcad",
                    "RepairRig_Body_Middle.tdcad",
                    "RepairRig_Rack.tdcad",
                    "RepairRig_Tank_Big.tdcad",
                    "RepairRig_Turret_SRM.tdcad",
                    "RepairRig_Tire.tdcad",
                    "RepairRig_Tank_Small.tdcad",
                    "RepairRig_Laser.tdcad",
                    "RepairRig_Laser_Head.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "tatar_av",
                DisplayName = "Tatar Armored Vehicle",
                Role = "Wheeled Armored Troop Carrier",
                RelativeModelPath = "Vehicles/Wheeled/Tatar_AV/Tatar.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.423,
                HullLengthMeters = 11.423,
                RawLduLength = 609.23,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.525, 4.35, 11.423),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/Tatar_AV/Tatar.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 4 modular submodel(s). Measures 11.423 m L x 4.525 m W x 4.35 m H.",
                Submodels =
                [
                    "Tatar_Tire.tdcad",
                    "Tatar_Cover.tdcad",
                    "Tatar_Door.tdcad",
                    "Tatar_Chassis.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "uv10_uv",
                DisplayName = "UV-10 Utility Vehicle",
                Role = "Wheeled Light Utility Vehicle",
                RelativeModelPath = "Vehicles/Wheeled/UV-10_UV/UV10.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.281,
                HullLengthMeters = 9.281,
                RawLduLength = 494.99,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.434, 2.944, 9.281),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/UV-10_UV/UV10.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 2 modular submodel(s). Substitutes 3069b.dat for 3069BP30.DAT. Measures 9.281 m L x 4.434 m W x 2.944 m H.",
                Submodels =
                [
                    "UV10_Tire.tdcad",
                    "UV10_Chassis.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "bear_mav",
                DisplayName = "Bear Modular Armored Vehicle (Chassis)",
                Role = "Half-Track Modular Tractor Chassis",
                RelativeModelPath = "Vehicles/Tracked/Bear_MAV/Bear.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.135,
                HullLengthMeters = 12.135,
                RawLduLength = 647.2,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.488, 5.1, 12.135),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Half-Track ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Tracked/Bear_MAV/Bear.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 4 modular submodel(s). Measures 12.135 m L x 4.488 m W x 5.1 m H.",
                Submodels =
                [
                    "Bear_Treads.tdcad",
                    "Bear_Tire.tdcad",
                    "Bear_Chassis.tdcad",
                    "Bear_Treads_Front.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "bear_mav_cargo",
                DisplayName = "Bear Modular Armored Vehicle (Cargo Sled)",
                Role = "Half-Track Cargo Hauler",
                RelativeModelPath = "Vehicles/Tracked/Bear_MAV/Bear_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.541,
                HullLengthMeters = 13.541,
                RawLduLength = 722.19,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.488, 5.1, 13.541),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Half-Track ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Tracked/Bear_MAV/Bear_A.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 5 modular submodel(s). Measures 13.541 m L x 4.488 m W x 5.1 m H.",
                Submodels =
                [
                    "Bear_Treads.tdcad",
                    "Bear_Tire.tdcad",
                    "Bear_Chassis.tdcad",
                    "Bear_Sled_Open.tdcad",
                    "Bear_Treads_Front.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "bear_mav_apc",
                DisplayName = "Bear Modular Armored Vehicle (APC Sled)",
                Role = "Half-Track Armored Personnel Carrier",
                RelativeModelPath = "Vehicles/Tracked/Bear_MAV/Bear_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.473,
                HullLengthMeters = 12.473,
                RawLduLength = 665.23,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.488, 5.1, 12.473),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Half-Track ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Tracked/Bear_MAV/Bear_B.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 7 modular submodel(s). Measures 12.473 m L x 4.488 m W x 5.1 m H.",
                Submodels =
                [
                    "Bear_Treads.tdcad",
                    "Bear_Tire.tdcad",
                    "Bear_Sled_APC_Door.tdcad",
                    "Bear_Chassis.tdcad",
                    "Bear_Sled_APC.tdcad",
                    "Bear_Sled_APC_Back.tdcad",
                    "Bear_Treads_Front.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "chevalier_apc",
                DisplayName = "Chevalier APC (Systems Ground)",
                Role = "Tracked Armored Personnel Carrier",
                RelativeModelPath = "Vehicles/Tracked/Chevalier_APC/Chevalier.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.931,
                HullLengthMeters = 10.931,
                RawLduLength = 582.99,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.75, 3.863, 10.931),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Tracked ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Tracked/Chevalier_APC/Chevalier.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 6 modular submodel(s). Measures 10.931 m L x 6.75 m W x 3.863 m H.",
                Submodels =
                [
                    "Chevalier_Treads_Complete.tdcad",
                    "Chevalier_Chassis.tdcad",
                    "Chevalier_Door.tdcad",
                    "Chevalier_Turret.tdcad",
                    "Chevalier_Cannon.tdcad",
                    "Chevalier_Treads_Front.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "swat_rammer",
                DisplayName = "SWAT Rammer (Bob)",
                Role = "Tracked Armored Breaching Vehicle",
                RelativeModelPath = "Vehicles/Tracked/CivVeh_SWAT_Rammer/Bob.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.25,
                HullLengthMeters = 8.25,
                RawLduLength = 440,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.5, 4.122, 8.25),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Tracked ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Tracked/CivVeh_SWAT_Rammer/Bob.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 4 modular submodel(s). Measures 8.25 m L x 4.5 m W x 4.122 m H.",
                Submodels =
                [
                    "Bob_Ram.tdcad",
                    "Bob_Armor_Left.tdcad",
                    "Bob_Armor_Right.tdcad",
                    "Bob_Base.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "ferret_acv",
                DisplayName = "Ferret Armored Combat Vehicle",
                Role = "Tracked Mine-Clearing & Engineering Vehicle",
                RelativeModelPath = "Vehicles/Tracked/Ferret_ACV/Ferret.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 15.675,
                HullLengthMeters = 15.675,
                RawLduLength = 836,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(8.038, 7.014, 15.675),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Tracked ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Tracked/Ferret_ACV/Ferret.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 8 modular submodel(s). Measures 15.675 m L x 8.038 m W x 7.014 m H.",
                Submodels =
                [
                    "Ferret_Tread_A.tdcad",
                    "Ferret_MineClearer.tdcad",
                    "Ferret_Armor_Side.tdcad",
                    "Ferret_Chassis.tdcad",
                    "Ferret_Gun.tdcad",
                    "Ferret_Turntable.tdcad",
                    "Ferret_Digger.tdcad",
                    "Ferret_Tread.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "hammer_htt",
                DisplayName = "Hammer Heavy Tactical Transport",
                Role = "Half-Track Heavy Artillery Hauler",
                RelativeModelPath = "Vehicles/Tracked/Hammer_HTT/Hammer.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 15.199,
                HullLengthMeters = 15.199,
                RawLduLength = 810.61,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.526, 5.55, 15.199),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Half-Track ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Tracked/Hammer_HTT/Hammer.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 7 modular submodel(s). Measures 15.199 m L x 7.526 m W x 5.55 m H.",
                Submodels =
                [
                    "Hammer_Shell_Standard.tdcad",
                    "Hammer_Treads.tdcad",
                    "Hammer_Tire.tdcad",
                    "Hammer_Chassis.tdcad",
                    "Hammer_Shell_HighExplosive.tdcad",
                    "Hammer_Cannon.tdcad",
                    "Hammer_Treads_Front.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "schwert_htt",
                DisplayName = "Schwert Heavy Tracked Tank",
                Role = "Tracked Heavy Main Battle Tank",
                RelativeModelPath = "Vehicles/Tracked/Schwert_HTT/Schwert.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 16.836,
                HullLengthMeters = 16.836,
                RawLduLength = 897.92,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.45, 7.797, 16.836),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Tracked ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Tracked/Schwert_HTT/Schwert.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 10 modular submodel(s). Substitutes 4150.dat for 4150P104.DAT. Measures 16.836 m L x 6.45 m W x 7.797 m H.",
                Submodels =
                [
                    "Schwert_Treads_Complete.tdcad",
                    "Schwert_Armor_Side.tdcad",
                    "Schwert_Armor_Front.tdcad",
                    "Schwert_Armor_Back_Left.tdcad",
                    "Schwert_Armor_Back_Right.tdcad",
                    "Schwert_Chassis.tdcad",
                    "Schwert_Gun_Main.tdcad",
                    "Schwert_Gun_Secondary.tdcad",
                    "Schwert_Turret.tdcad",
                    "Schwert_Treads_Front.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "spartan_apc",
                DisplayName = "Spartan APC",
                Role = "Tracked Armored Personnel Carrier",
                RelativeModelPath = "Vehicles/Tracked/Spartan_APC/Spartan.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 18.539,
                HullLengthMeters = 18.539,
                RawLduLength = 988.75,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.048, 5.438, 18.539),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Tracked ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Tracked/Spartan_APC/Spartan.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 7 modular submodel(s). Measures 18.539 m L x 7.048 m W x 5.438 m H.",
                Submodels =
                [
                    "Spartan_Door_Bottom.tdcad",
                    "Spartan_EquipRack.tdcad",
                    "Spartan_Chassis.tdcad",
                    "Spartan_Door_Top.tdcad",
                    "Spartan_Turret.tdcad",
                    "Spartan_Rattler.tdcad",
                    "Spartan_Turret_Gun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "dasher_av",
                DisplayName = "Dasher Hover Armored Vehicle",
                Role = "Light Hover Combat Vehicle",
                RelativeModelPath = "Vehicles/Hover/Dasher_AV/Dasher.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.263,
                HullLengthMeters = 9.263,
                RawLduLength = 494.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.3, 3.15, 9.263),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Hover/Dasher_AV/Dasher.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 3 modular submodel(s). Measures 9.263 m L x 6.3 m W x 3.15 m H.",
                Submodels =
                [
                    "Dasher_Chassis.tdcad",
                    "Dasher_Engine.tdcad",
                    "Dasher_Cannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "falco_ac",
                DisplayName = "Falco Hover Armored Car",
                Role = "Hover Armored Scout Car",
                RelativeModelPath = "Vehicles/Hover/Falco_AC/Falco.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.831,
                HullLengthMeters = 9.831,
                RawLduLength = 524.32,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.525, 2.597, 9.831),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Hover/Falco_AC/Falco.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 5 modular submodel(s). Skips missing legacy unofficial part X596.DAT. Measures 9.831 m L x 4.525 m W x 2.597 m H.",
                Submodels =
                [
                    "Falco_Chassis_Side.tdcad",
                    "Falco_Chassis_Front.tdcad",
                    "Falco_Engine.tdcad",
                    "Falco_Chassis.tdcad",
                    "Falco_Chassis_Back.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "sentinel_ac",
                DisplayName = "Sentinel Hover Armored Car",
                Role = "Hover Armored Reconnaissance Car",
                RelativeModelPath = "Vehicles/Hover/Sentinel_AC/Sentinel.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.744,
                HullLengthMeters = 10.744,
                RawLduLength = 573.01,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.44, 3.347, 10.744),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Hover/Sentinel_AC/Sentinel.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 6 modular submodel(s). Skips missing legacy unofficial part X596.DAT. Measures 10.744 m L x 4.44 m W x 3.347 m H.",
                Submodels =
                [
                    "Sentinel_Chassis_Front.tdcad",
                    "Sentinel_Side_Right.tdcad",
                    "Sentinel_Side_Left.tdcad",
                    "Sentinel_Engine.tdcad",
                    "Sentinel_Chassis_Trunk.tdcad",
                    "Sentinel_Chassis.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "siglio_ac",
                DisplayName = "Siglio Hover Armored Car",
                Role = "Heavy Hover Armored Car",
                RelativeModelPath = "Vehicles/Hover/Siglio_AC/Siglio.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.625,
                HullLengthMeters = 11.625,
                RawLduLength = 620,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.184, 3.499, 11.625),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Hover/Siglio_AC/Siglio.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 6 modular submodel(s). Skips missing legacy unofficial part X596.DAT. Measures 11.625 m L x 5.184 m W x 3.499 m H.",
                Submodels =
                [
                    "Siglio_Engine.tdcad",
                    "Siglio_Chassis_Front.tdcad",
                    "Siglio_Side_Right.tdcad",
                    "Siglio_Side_Left.tdcad",
                    "Siglio_Chassis_Door.tdcad",
                    "Siglio_Chassis.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "skywatcher_aas",
                DisplayName = "Skywatcher Anti-Air System",
                Role = "Hover Air-Defense Missile Launcher",
                RelativeModelPath = "Vehicles/Hover/Skywatcher_AAS/Skywatcher.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.575,
                HullLengthMeters = 10.575,
                RawLduLength = 564,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.8, 5.303, 10.575),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Hover/Skywatcher_AAS/Skywatcher.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 4 modular submodel(s). Skips missing legacy unofficial part X902.DAT. Measures 10.575 m L x 4.8 m W x 5.303 m H.",
                Submodels =
                [
                    "Skywatcher_Chassis.tdcad",
                    "Skywatcher_Launcher_Base.tdcad",
                    "Skywatcher_Launcher_Arm.tdcad",
                    "Skywatcher_Bullshark.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "stinger_hht",
                DisplayName = "Stinger Heavy Hover Tank",
                Role = "Heavy Hover Tank",
                RelativeModelPath = "Vehicles/Hover/Stinger_HHT/Stinger.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.175,
                HullLengthMeters = 11.175,
                RawLduLength = 596,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.1, 5.699, 11.175),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Hover/Stinger_HHT/Stinger.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 4 modular submodel(s). Measures 11.175 m L x 5.1 m W x 5.699 m H.",
                Submodels =
                [
                    "Stinger_Body_Back.tdcad",
                    "Stinger_Chassis.tdcad",
                    "Stinger_Turret.tdcad",
                    "Stinger_Cannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "targe_apc",
                DisplayName = "Targe Hover APC",
                Role = "Hover Armored Personnel Carrier",
                RelativeModelPath = "Vehicles/Hover/Targe_APC/Targe.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.487,
                HullLengthMeters = 12.487,
                RawLduLength = 665.97,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(8.063, 2.85, 12.487),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Hover/Targe_APC/Targe.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 3 modular submodel(s). Measures 12.487 m L x 8.063 m W x 2.85 m H.",
                Submodels =
                [
                    "Targe_Chassis.tdcad",
                    "Targe_Door_Back.tdcad",
                    "Targe_Gun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "uv20_uv",
                DisplayName = "UV-20 Hover Utility Vehicle",
                Role = "Light Hover Utility Craft",
                RelativeModelPath = "Vehicles/Hover/UV-20_UV/UV20.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.006,
                HullLengthMeters = 8.006,
                RawLduLength = 426.99,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.544, 2.799, 8.006),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Hover/UV-20_UV/UV20.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 2 modular submodel(s). Measures 8.006 m L x 4.544 m W x 2.799 m H.",
                Submodels =
                [
                    "UV20_Engine.tdcad",
                    "UV20_Chassis.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "wolverine_lht",
                DisplayName = "Wolverine Light Hover Tank",
                Role = "Light Hover Tank",
                RelativeModelPath = "Vehicles/Hover/Wolverine_LHT/Wolverine.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.355,
                HullLengthMeters = 8.355,
                RawLduLength = 445.6,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.624, 3.468, 8.355),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover ground vehicle (Justin Rahn Systems_Ground) imported from Vehicles/Hover/Wolverine_LHT/Wolverine.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 4 modular submodel(s). Measures 8.355 m L x 4.624 m W x 3.468 m H.",
                Submodels =
                [
                    "Wolverine_SRM.tdcad",
                    "Wolverine_Chassis.tdcad",
                    "Wolverine_Fin.tdcad",
                    "Wolverine_Cannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "swat_van",
                DisplayName = "SWAT Hover Van",
                Role = "Hover Tactical Police Van",
                RelativeModelPath = "Vehicles/Hover/CivVeh_SWAT_Van/SWAT_Van.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 15.225,
                HullLengthMeters = 15.225,
                RawLduLength = 812,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.25, 4.14, 15.225),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover van (Justin Rahn Systems_Ground) imported from Vehicles/Hover/CivVeh_SWAT_Van/SWAT_Van.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 3 modular submodel(s). Measures 15.225 m L x 5.25 m W x 4.14 m H.",
                Submodels =
                [
                    "SWATVan_EquipmentCompartment.tdcad",
                    "SWATVan_TroopCompartment.tdcad",
                    "SWATVan_DriverCompartment.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "kiyoweafrit_has",
                DisplayName = "Kiyowe'afrit Hover Assault Skiff",
                Role = "Hover Assault Skiff",
                RelativeModelPath = "Vehicles/Hover/Kiyowe'afrit_HAS/Kiyowe'afrit.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 18.309,
                HullLengthMeters = 18.309,
                RawLduLength = 976.48,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.215, 4.415, 18.309),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover assault skiff (Justin Rahn Systems_Ground) imported from Vehicles/Hover/Kiyowe'afrit_HAS/Kiyowe'afrit.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 4 modular submodel(s). Measures 18.309 m L x 7.215 m W x 4.415 m H.",
                Submodels =
                [
                    "Kiyowe'afrit_Chassis_Side.tdcad",
                    "Kiyowe'afrit_Gun_Secondary.tdcad",
                    "Kiyowe'afrit_Chassis.tdcad",
                    "Kiyowe'afrit_Gun_Primary.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "little_joe_at",
                DisplayName = "Little Joe Towed Anti-Tank Artillery",
                Role = "Towed Anti-Tank Artillery Trailer",
                RelativeModelPath = "Vehicles/Wheeled/Little_Joe_AT/LittleJoe.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.081,
                HullLengthMeters = 8.081,
                RawLduLength = 430.99,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(2.25, 4.958, 8.081),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Towed wheeled anti-tank artillery trailer (Justin Rahn Systems_Ground) imported from Vehicles/Wheeled/Little_Joe_AT/LittleJoe.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 3 modular submodel(s). Substitutes 4150.dat for 4150P104.DAT. Measures 8.081 m L x 2.25 m W x 4.958 m H.",
                Submodels =
                [
                    "LittleJoe_Tire.tdcad",
                    "LittleJoe_Chassis.tdcad",
                    "LittleJoe_Barrel.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "risf_crimson_guard",
                DisplayName = "RISF Crimson Guard",
                Role = "RISF Elite Guard Infantry",
                RelativeModelPath = "Characters/RISF_Crimson_Guard/CrimsonGuard.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 1.159,
                HullLengthMeters = 1.159,
                RawLduLength = 61.81,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(1.16, 3.613, 1.159),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw character (Justin Rahn Systems_Ground) imported from Characters/RISF_Crimson_Guard/CrimsonGuard.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 2 modular submodel(s). Measures 1.159 m L x 1.16 m W x 3.613 m H.",
                Submodels =
                [
                    "CrimsonGuard_Torso.tdcad",
                    "CrimsonGuard_Staff.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "risf_infantry",
                DisplayName = "RISF Infantry",
                Role = "RISF Ground Infantry",
                RelativeModelPath = "Characters/RISF_Infantry/Infantry.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 1.164,
                HullLengthMeters = 1.164,
                RawLduLength = 62.08,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(1.101, 2.25, 1.164),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw character (Justin Rahn Systems_Ground) imported from Characters/RISF_Infantry/Infantry.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 1 modular submodel(s). Measures 1.164 m L x 1.101 m W x 2.25 m H.",
                Submodels =
                [
                    "Infantry_Torso.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "risf_infantry_a",
                DisplayName = "RISF Infantry (Action Pose)",
                Role = "RISF Ground Infantry",
                RelativeModelPath = "Characters/RISF_Infantry/Infantry_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 2.198,
                HullLengthMeters = 2.198,
                RawLduLength = 117.23,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(1.246, 2.25, 2.198),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw character in action pose with rifle (Justin Rahn Systems_Ground) imported from Characters/RISF_Infantry/Infantry_A.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 2 modular submodel(s). Measures 2.198 m L x 1.246 m W x 2.25 m H.",
                Submodels =
                [
                    "Infantry_Torso.tdcad",
                    "Infantry_Rifle.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "risf_marine",
                DisplayName = "RISF Marine",
                Role = "RISF Space Marine",
                RelativeModelPath = "Characters/RISF_Marine/Marine.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 1.051,
                HullLengthMeters = 1.051,
                RawLduLength = 56.05,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(1.102, 2.081, 1.051),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw character (Justin Rahn Systems_Ground) imported from Characters/RISF_Marine/Marine.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 1 modular submodel(s). Measures 1.051 m L x 1.102 m W x 2.081 m H.",
                Submodels =
                [
                    "Marine_Torso.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "risf_marine_a",
                DisplayName = "RISF Marine (Action Pose)",
                Role = "RISF Space Marine",
                RelativeModelPath = "Characters/RISF_Marine/Marine_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 1.969,
                HullLengthMeters = 1.969,
                RawLduLength = 105.01,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(1.192, 2.081, 1.969),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw character in action pose with rifle (Justin Rahn Systems_Ground) imported from Characters/RISF_Marine/Marine_A.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Preserves 2 modular submodel(s). Measures 1.969 m L x 1.192 m W x 2.081 m H.",
                Submodels =
                [
                    "Marine_Torso.tdcad",
                    "Marine_Rifle.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "rec_construction_yard",
                DisplayName = "REC Construction Yard",
                Role = "Orbital / Industrial Construction Yard",
                RelativeModelPath = "Buildings/REC Construction Yard/ConstructionYard.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 66,
                HullLengthMeters = 66,
                RawLduLength = 3520,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(75, 9.525, 66),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale REC Construction Yard (Justin Rahn Systems_Buildings) imported from Buildings/REC Construction Yard/ConstructionYard.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha & existing Buildings). Preserves 5 modular submodels. Measures 66 m L x 75 m W x 9.525 m H.",
                Submodels =
                [
                    "CY_Hull_Connector.tdcad",
                    "CY_Dock_Middle.tdcad",
                    "CY_Dock_End.tdcad",
                    "CY_Dock_Hold.tdcad",
                    "CY_Hull_Tower.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "rec_corporate_factory",
                DisplayName = "REC Corporate Factory",
                Role = "Industrial Manufacturing Facility",
                RelativeModelPath = "Buildings/REC Corporate Factory/Factory.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 54,
                HullLengthMeters = 54,
                RawLduLength = 2880,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(13.5, 4.238, 54),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale REC Corporate Factory (Justin Rahn Systems_Buildings) imported from Buildings/REC Corporate Factory/Factory.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha & existing Buildings). Preserves 5 modular submodels. Measures 54 m L x 13.5 m W x 4.238 m H.",
                Submodels =
                [
                    "Factory_Factory.tdcad",
                    "Factory_Platform_Landing.tdcad",
                    "Factory_Top_Piping.tdcad",
                    "Factory_Dish.tdcad",
                    "Factory_Top_AirConditioner.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "rec_corporate_headquarters",
                DisplayName = "REC Corporate Headquarters",
                Role = "Corporate Command Headquarters",
                RelativeModelPath = "Buildings/REC Corporate Headquarters/HQ.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 33,
                HullLengthMeters = 33,
                RawLduLength = 1760,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(33, 24.863, 33),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale REC Corporate Headquarters (Justin Rahn Systems_Buildings) imported from Buildings/REC Corporate Headquarters/HQ.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha & existing Buildings). Preserves 8 modular submodels. Measures 33 m L x 33 m W x 24.863 m H.",
                Submodels =
                [
                    "HQ_Body_Bottom.tdcad",
                    "HQ_Body_Arm_A.tdcad",
                    "HQ_Body_Top.tdcad",
                    "HQ_Platform_A.tdcad",
                    "HQ_Body_Dome.tdcad",
                    "HQ_Platform_B.tdcad",
                    "HQ_Platform_B_Dish.tdcad",
                    "HQ_Platform_B_Tower.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "rec_warship_development_center",
                DisplayName = "REC Warship Development Center",
                Role = "Warship Design & Assembly Facility",
                RelativeModelPath = "Buildings/REC Warship Development Center/WDC.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 36,
                HullLengthMeters = 36,
                RawLduLength = 1920,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(13.5, 9.15, 36),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale REC Warship Development Center (Justin Rahn Systems_Buildings) imported from Buildings/REC Warship Development Center/WDC.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha & existing Buildings). Preserves 2 modular submodels. Measures 36 m L x 13.5 m W x 9.15 m H.",
                Submodels =
                [
                    "WDC_Hull_Side.tdcad",
                    "WDC_Hull_Top.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "spire_of_truth",
                DisplayName = "Spire of Truth",
                Role = "Multi-Story Monumental Citadel Tower",
                RelativeModelPath = "Buildings/Spire of Truth/SpireofTruth.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 30.375,
                HullLengthMeters = 30.375,
                RawLduLength = 1620,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(24.75, 49.875, 30.375),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Spire of Truth (Justin Rahn Systems_Buildings) imported from Buildings/Spire of Truth/SpireofTruth.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha & existing Buildings). Preserves 16 modular submodels. Measures 30.375 m L x 24.75 m W x 49.875 m H.",
                Submodels =
                [
                    "SpireofTruth_FirstFloor.tdcad",
                    "SpireofTruth_SecondFloor.tdcad",
                    "SpireofTruth_ThirdFloor.tdcad",
                    "SpireofTruth_FourthFloor.tdcad",
                    "SpireofTruth_FifthFloor.tdcad",
                    "SpireofTruth_SixthFloor.tdcad",
                    "SpireofTruth_SeventhFloor.tdcad",
                    "SpireofTruth_TopFloor.tdcad",
                    "SpireofTruth_FirstFloor_Roof.tdcad",
                    "SpireofTruth_Pedestal.tdcad",
                    "SpireofTruth_FirstFloor_WindowFrame.tdcad",
                    "SpireofTruth_SpiralStairs.tdcad",
                    "SpireofTruth_Statue.tdcad",
                    "SpireofTruth_StraightStairs.tdcad",
                    "SpireofTruth_Flag_A.tdcad",
                    "SpireofTruth_Flag_B.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "modular_cafe_corner",
                DisplayName = "Cafe Corner (Modular Building)",
                Role = "Commercial Corner Cafe & Hotel",
                RelativeModelPath = "Buildings/Modular Buildings/Cafe Corner.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.375,
                HullLengthMeters = 12.375,
                RawLduLength = 660,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(12, 17.025, 12.375),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LEGO Modular Building imported from Cafe Corner.mpd at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha & existing Buildings). Measures 12.375 m L x 12 m W x 17.025 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "modular_green_grocer",
                DisplayName = "Green Grocer (Modular Building)",
                Role = "Urban Grocery & Townhouse",
                RelativeModelPath = "Buildings/Modular Buildings/Green Grocer.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.375,
                HullLengthMeters = 12.375,
                RawLduLength = 660,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(12, 15.675, 12.375),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LEGO Modular Building imported from Green Grocer.mpd at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha & existing Buildings). Measures 12.375 m L x 12 m W x 15.675 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "modular_market_street",
                DisplayName = "Market Street (Modular Building)",
                Role = "Urban Market & Townhouse",
                RelativeModelPath = "Buildings/Modular Buildings/Market Street.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.487,
                HullLengthMeters = 12.487,
                RawLduLength = 665.97,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(12.375, 15.375, 12.487),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LEGO Modular Building imported from Market Street.mpd at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha & existing Buildings). Measures 12.487 m L x 12.375 m W x 15.375 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "modular_fire_brigade",
                DisplayName = "Fire Brigade (Modular Building)",
                Role = "Urban Fire Station",
                RelativeModelPath = "Buildings/Modular Buildings/Fire Brigade.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.713,
                HullLengthMeters = 12.713,
                RawLduLength = 678.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(16.352, 18.225, 12.713),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LEGO Modular Building imported from Fire Brigade.mpd at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha & existing Buildings). Measures 12.713 m L x 16.352 m W x 18.225 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "neoframe_fighter",
                DisplayName = "Neoframe Aerospace Fighter",
                Role = "Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Neoframe/Neoframe.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.95,
                HullLengthMeters = 13.95,
                RawLduLength = 744,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(12.033, 3.517, 13.95),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Neoframe aerospace fighter (Andrew Sears) imported from Aerospace/Fighters/Neoframe/Neoframe.tdcad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Substitutes 3245a.dat for 3245.DAT and preserves 5 modular submodels (Nose, Body, Pilot, MissilePodL, MissilePod). Measures 13.95 m L x 12.033 m W x 3.517 m H.",
                Submodels =
                [
                    "Nose.tdcad",
                    "Body.tdcad",
                    "Pilot.tdcad",
                    "MissilePodL.tdcad",
                    "MissilePod.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "alaska_mk2_carrier",
                DisplayName = "Alaska Mk II Class Carrier",
                Role = "Carrier",
                RelativeModelPath = "Starships/Alaska Mk II Class Carrier/AlaskaMkII.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 660.6,
                HullLengthMeters = 660.6,
                RawLduLength = 1330,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(50, 23.2, 133),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 133 CAD units -> 660.6 m overall length x 248.36 m beam x 115.24 m height. Preserves 12 modular submodel(s).",
                Submodels =
                [
                    "AlaskaMkII_Hull_Fighterbay_Bottom_Right.tdcad",
                    "AlaskaMkII_Hull_Fighterbay_Bottom_Left.tdcad",
                    "AlaskaMkII_Hull_Center_Bottom.tdcad",
                    "AlaskaMkII_Hull_Center_Top.tdcad",
                    "AlaskaMkII_Engine.tdcad",
                    "AlaskaMkII_Hull_Fighterbay_Top_Right.tdcad",
                    "AlaskaMkII_Hull_Fighterbay_Top_Left.tdcad",
                    "AlaskaMkII_Bridge.tdcad",
                    "AlaskaMkII_NeutronCannon_L.tdcad",
                    "AlaskaMkII_NeutronCannon_R.tdcad",
                    "AlaskaMkII_NavalCannon.tdcad",
                    "AlaskaMkII_NeutronCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "alpha_omega_battleship",
                DisplayName = "Alpha Omega Class Battleship",
                Role = "Battleship",
                RelativeModelPath = "Starships/Alpha Omega Class Battleship/AlphaOmega.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 922.9,
                HullLengthMeters = 922.9,
                RawLduLength = 1858.04,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(52, 30.4, 185.804),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 185.804 CAD units -> 922.9 m overall length x 258.29 m beam x 151 m height. Preserves 14 modular submodel(s).",
                Submodels =
                [
                    "AlphaOmega_Engine_Right.tdcad",
                    "AlphaOmega_Engine_Left.tdcad",
                    "AlphaOmega_Hull_Middle_Bottom.tdcad",
                    "AlphaOmega_Hull_Front_Bottom.tdcad",
                    "AlphaOmega_Hull_Back_Bottom.tdcad",
                    "AlphaOmega_Hull_Front_Top.tdcad",
                    "AlphaOmega_Hull_Middle_Top.tdcad",
                    "AlphaOmega_Hull_Back_Top.tdcad",
                    "AlphaOmega_Bridge.tdcad",
                    "AlphaOmega_NeutronCannon.tdcad",
                    "AlphaOmega_NeutronCannon_L.tdcad",
                    "AlphaOmega_NeutronCannon_R.tdcad",
                    "AlphaOmega_Hellgun.tdcad",
                    "AlphaOmega_NavalCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "asclepius_hospital_ship",
                DisplayName = "Asclepius Class Hospital Ship",
                Role = "Hospital Ship",
                RelativeModelPath = "Starships/Asclepius Class Hospital Ship/Asclepius.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 466.9,
                HullLengthMeters = 466.9,
                RawLduLength = 940,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(23.2, 20.8, 94),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 94 CAD units -> 466.9 m overall length x 115.24 m beam x 103.32 m height. Preserves 6 modular submodel(s).",
                Submodels =
                [
                    "Asclepius_Engine_Left.tdcad",
                    "Asclepius_Iaso_Dropship.tdcad",
                    "Asclepius_Hull_Bottom.tdcad",
                    "Asclepius_Engine_Right.tdcad",
                    "Asclepius_Hull_Top.tdcad",
                    "Asclepius_Bridge.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "aztec_mk2_cruiser",
                DisplayName = "Aztec Mk II Class Cruiser",
                Role = "Cruiser",
                RelativeModelPath = "Starships/Aztec Mk II Class Cruiser/AztecMkII.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 573.7,
                HullLengthMeters = 573.7,
                RawLduLength = 1154.96,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(20, 26.4, 115.496),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 115.496 CAD units -> 573.7 m overall length x 99.34 m beam x 131.13 m height. Preserves 8 modular submodel(s).",
                Submodels =
                [
                    "AztecMkII_Hull_Front_Bottom.tdcad",
                    "AztecMkII_Hull_Back_Bottom.tdcad",
                    "AztecMkII_Hull_Back_Top.tdcad",
                    "AztecMkII_Hull_Front_Top.tdcad",
                    "AztecMkII_Bridge.tdcad",
                    "AztecMkII_NeutronCannon_R.tdcad",
                    "AztecMkII_NeutronCannon_L.tdcad",
                    "AztecMkII_NeutronCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "bastion_mk2_flagship",
                DisplayName = "Bastion Mk II Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Bastion Mk II Flagship/BastionMkII.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 887.1,
                HullLengthMeters = 887.1,
                RawLduLength = 1786,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(51.6, 39.2, 178.6),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 178.6 CAD units -> 887.1 m overall length x 256.31 m beam x 194.71 m height. Preserves 14 modular submodel(s).",
                Submodels =
                [
                    "BastionMkII_Hull_Front_Bottom.tdcad",
                    "BastionMkII_Hull_Side_Right.tdcad",
                    "BastionMkII_Hull_Side_Left.tdcad",
                    "BastionMkII_Hull_Front_Top.tdcad",
                    "BastionMkII_Hull_Rear_Bottom.tdcad",
                    "BastionMkII_Engine_Right.tdcad",
                    "BastionMkII_Engine_Left.tdcad",
                    "BastionMkII_Hull_Rear_Top.tdcad",
                    "BastionMkII_Bridge.tdcad",
                    "BastionMkII_NeutronCannon.tdcad",
                    "BastionMkII_HellGun.tdcad",
                    "BastionMkII_MassDriver.tdcad",
                    "BastionMkII_NeutronCannon_A.tdcad",
                    "BastionMkII_NeutronCannon_B.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "broktai_cruiser_destroyer",
                DisplayName = "Broktai Class Cruiser Destroyer",
                Role = "Cruiser Destroyer",
                RelativeModelPath = "Starships/Broktai Class Cruiser Destroyer/Broktai.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 729.7,
                HullLengthMeters = 729.7,
                RawLduLength = 1468.98,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(35.2, 33.29, 146.898),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 146.898 CAD units -> 729.7 m overall length x 174.85 m beam x 165.36 m height. Preserves 4 modular submodel(s). Skips missing legacy unofficial part X346.DAT.",
                Submodels =
                [
                    "Broktai_Hull_Side.tdcad",
                    "Broktai_Hull_Front.tdcad",
                    "Broktai_Blaster.tdcad",
                    "Broktai_Blaster_Large.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "caspia_frigate",
                DisplayName = "Caspia Class Light Attack Frigate",
                Role = "Light Attack Frigate",
                RelativeModelPath = "Starships/Caspia Class Light Attack Frigate/Caspia.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 382.5,
                HullLengthMeters = 382.5,
                RawLduLength = 770.12,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(16.462, 12.1, 77.012),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 77.012 CAD units -> 382.5 m overall length x 81.77 m beam x 60.1 m height. Preserves 4 modular submodel(s).",
                Submodels =
                [
                    "Caspia_Hull_Middle.tdcad",
                    "Caspia_Hull_Side.tdcad",
                    "Caspia_Hull_Bottom.tdcad",
                    "Caspia_Hull_Top.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "cossack_frigate",
                DisplayName = "Cossack Class Missile Frigate",
                Role = "Missile Frigate",
                RelativeModelPath = "Starships/Cossack Class Missile Frigate/Cossack.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 214.6,
                HullLengthMeters = 214.6,
                RawLduLength = 432,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(10, 10, 43.2),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 43.2 CAD units -> 214.6 m overall length x 49.67 m beam x 49.67 m height. Preserves 3 modular submodel(s).",
                Submodels =
                [
                    "Cossack_Hull_TopBottom.tdcad",
                    "Cossack_Hull_Side.tdcad",
                    "Cossack_Hull_Middle.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "crab_heavy_cruiser",
                DisplayName = "Crab Class Heavy Cruiser",
                Role = "Heavy Cruiser",
                RelativeModelPath = "Starships/Crab Class Heavy Cruiser/Crab.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 708.3,
                HullLengthMeters = 708.3,
                RawLduLength = 1426,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(63.68, 59.799, 142.6),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 142.6 CAD units -> 708.3 m overall length x 316.31 m beam x 297.03 m height. Preserves 8 modular submodel(s).",
                Submodels =
                [
                    "Crab_Hull_Center.tdcad",
                    "Crab_Hull_Side_Front.tdcad",
                    "Crab_Hull_Side_Back.tdcad",
                    "Crab_Hull_TopBottom.tdcad",
                    "Crab_Gobori'dogo.tdcad",
                    "Crab_Bunduki'kubwa.tdcad",
                    "Crab_Gobori'dogo_R.tdcad",
                    "Crab_Gobori'dogo_L.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "crawfish_corvette",
                DisplayName = "Crawfish Class Corvette",
                Role = "Corvette",
                RelativeModelPath = "Starships/Crawfish Class Corvette/Crawfish.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 205.2,
                HullLengthMeters = 205.2,
                RawLduLength = 413.2,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(19.84, 23.2, 41.32),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 41.32 CAD units -> 205.2 m overall length x 98.55 m beam x 115.24 m height. Preserves 4 modular submodel(s).",
                Submodels =
                [
                    "Crawfish_Hull_Center.tdcad",
                    "Crawfish_Hull_Side.tdcad",
                    "Crawfish_Hull_TopBottom.tdcad",
                    "Crawfish_Gobori'dogo.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "eclipse_flagship",
                DisplayName = "Eclipse Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Eclipse Flagship/Eclipse.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 657.7,
                HullLengthMeters = 657.7,
                RawLduLength = 1324,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(37.6, 24.2, 132.4),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 132.4 CAD units -> 657.7 m overall length x 186.77 m beam x 120.21 m height. Preserves 9 modular submodel(s).",
                Submodels =
                [
                    "Eclipse_Engine_Right.tdcad",
                    "Eclipse_Engine_Left.tdcad",
                    "Eclipse_Hull_Top.tdcad",
                    "Eclipse_Hull_Bottom.tdcad",
                    "Eclipse_Bridge.tdcad",
                    "Eclipse_NeutronCannon.tdcad",
                    "Eclipse_NeutronCannon_A.tdcad",
                    "Eclipse_Hellgun.tdcad",
                    "Eclipse_NavalCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "gardien_frigate",
                DisplayName = "Gardien Class Light Frigate",
                Role = "Light Frigate",
                RelativeModelPath = "Starships/Gardien Class Light Frigate/Gardien.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 166.9,
                HullLengthMeters = 166.9,
                RawLduLength = 336,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(11.6, 10.8, 33.6),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 33.6 CAD units -> 166.9 m overall length x 57.62 m beam x 53.65 m height. Preserves 4 modular submodel(s).",
                Submodels =
                [
                    "Gardien_Hull_Center.tdcad",
                    "Gardien_Hull_Bottom.tdcad",
                    "Gardien_Hull_Top.tdcad",
                    "Gardien_NeutronCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "grappler_tug",
                DisplayName = "Grappler Class Tug",
                Role = "Space Tug",
                RelativeModelPath = "Starships/Grappler Class Tug/Grappler.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 99.34,
                HullLengthMeters = 99.34,
                RawLduLength = 200,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(10.4, 18.6, 20),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 20 CAD units -> 99.34 m overall length x 51.66 m beam x 92.39 m height. Preserves 2 modular submodel(s).",
                Submodels =
                [
                    "Grappler_Hull.tdcad",
                    "Grappler_Arm.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "grappler_tug_open",
                DisplayName = "Grappler Class Tug (Deployed Arms)",
                Role = "Space Tug",
                RelativeModelPath = "Starships/Grappler Class Tug/Grappler_B.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 131.1,
                HullLengthMeters = 131.1,
                RawLduLength = 264,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(10.4, 17.2, 26.4),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 26.4 CAD units -> 131.1 m overall length x 51.66 m beam x 85.44 m height. Preserves 2 modular submodel(s).",
                Submodels =
                [
                    "Grappler_Hull.tdcad",
                    "Grappler_Arm.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "guardian_frigate",
                DisplayName = "Guardian Class Frigate",
                Role = "Frigate",
                RelativeModelPath = "Starships/Guardian Class Frigate/Guardian.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 441.1,
                HullLengthMeters = 441.1,
                RawLduLength = 888,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(30.8, 15, 88.8),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 88.8 CAD units -> 441.1 m overall length x 152.99 m beam x 74.51 m height. Preserves 6 modular submodel(s).",
                Submodels =
                [
                    "Guardian_Engine_Right.tdcad",
                    "Guardian_Engine_Left.tdcad",
                    "Guardian_Hull_Side.tdcad",
                    "Guardian_Hull_TopBottom.tdcad",
                    "Guardian_Bridge.tdcad",
                    "Guardian_NeutronCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "hammerhead_cruiser",
                DisplayName = "Hammerhead Class Cruiser",
                Role = "Cruiser",
                RelativeModelPath = "Starships/Hammerhead Class Cruiser/Hammerhead.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 382.6,
                HullLengthMeters = 382.6,
                RawLduLength = 770.25,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(32.8, 20, 77.025),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 77.025 CAD units -> 382.6 m overall length x 162.92 m beam x 99.34 m height. Preserves 8 modular submodel(s).",
                Submodels =
                [
                    "Hammerhead_Hull_Center.tdcad",
                    "Hammerhead_Hull_Bottom.tdcad",
                    "Hammerhead_Hull_Side.tdcad",
                    "Hammerhead_Hull_Top.tdcad",
                    "Hammerhead_NavalCannon.tdcad",
                    "Hammerhead_NeutronCannon_L.tdcad",
                    "Hammerhead_NeutronCannon_R.tdcad",
                    "Hammerhead_NeutronCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "indomitable_mk2_cruiser",
                DisplayName = "Indomitable Mk II Class Light Cruiser",
                Role = "Light Cruiser",
                RelativeModelPath = "Starships/Indomitable Mk II Class Light Cruiser/IndomitableMkII.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 430.2,
                HullLengthMeters = 430.2,
                RawLduLength = 866,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(24, 18.4, 86.6),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 86.6 CAD units -> 430.2 m overall length x 119.21 m beam x 91.4 m height. Preserves 8 modular submodel(s).",
                Submodels =
                [
                    "IndomitableMkII_Hull_Top.tdcad",
                    "IndomitableMkII_Bridge.tdcad",
                    "IndomitableMkII_Engine.tdcad",
                    "IndomitableMkII_Hull_Bottom.tdcad",
                    "IndomitableMkII_NeutronCannon_L.tdcad",
                    "IndomitableMkII_NeutronCannon_R.tdcad",
                    "IndomitableMkII_NeutronCannon.tdcad",
                    "IndomitableMkII_NavalCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "alien_mothership",
                DisplayName = "Mothership",
                Role = "Alien Mothership",
                RelativeModelPath = "Starships/Mothership/Mothership.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 1701.8,
                HullLengthMeters = 1701.8,
                RawLduLength = 3426,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(103.415, 79.2, 342.6),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 342.6 CAD units -> 1701.8 m overall length x 513.68 m beam x 393.4 m height. Preserves 13 modular submodel(s). Skips missing legacy unofficial part X377.DAT.",
                Submodels =
                [
                    "Mothership_Hull_Center.tdcad",
                    "Mothership_Shrimp.tdcad",
                    "Mothership_Hull_Side_Mid.tdcad",
                    "Mothership_Hull_Side_Front.tdcad",
                    "Mothership_Hull_Side_Back.tdcad",
                    "Mothership_Hull_Mid_B.tdcad",
                    "Mothership_Hull_Mid_A.tdcad",
                    "Mothership_Hull_TopBottom.tdcad",
                    "Mothership_Gobori'dogo.tdcad",
                    "Mothership_Gobori'dogo_L.tdcad",
                    "Mothership_Gobori'dogo_R.tdcad",
                    "Mothership_Hull_Mid_Side.tdcad",
                    "Mothership_Bunduki'kubwa.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "provider_mk2_logistics",
                DisplayName = "Provider Mk II Class Logistics Ship",
                Role = "Logistics Ship",
                RelativeModelPath = "Starships/Provider Mk II Class Logistics Ship/ProviderMkII.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 331.8,
                HullLengthMeters = 331.8,
                RawLduLength = 667.97,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(20, 20, 66.797),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 66.797 CAD units -> 331.8 m overall length x 99.34 m beam x 99.34 m height. Preserves 6 modular submodel(s).",
                Submodels =
                [
                    "ProviderMkII_Hull_Bottom.tdcad",
                    "ProviderMkII_Hull_Top.tdcad",
                    "ProviderMkII_Bridge.tdcad",
                    "ProviderMkII_NeutronCannon.tdcad",
                    "ProviderMkII_NeutronCannon_R.tdcad",
                    "ProviderMkII_NeutronCannon_L.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "repulse_corvette",
                DisplayName = "Repulse Class Corvette",
                Role = "Corvette",
                RelativeModelPath = "Starships/Repulse Class Corvette/Repulse.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 282.1,
                HullLengthMeters = 282.1,
                RawLduLength = 568,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(21.6, 12, 56.8),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 56.8 CAD units -> 282.1 m overall length x 107.29 m beam x 59.61 m height. Preserves 2 modular submodel(s).",
                Submodels =
                [
                    "Repulse_Hull_Top.tdcad",
                    "Repulse_NeutronCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "saucer_destroyer",
                DisplayName = "Saucer Class Destroyer",
                Role = "Destroyer",
                RelativeModelPath = "Starships/Saucer Class Destroyer/Saucer.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 262.3,
                HullLengthMeters = 262.3,
                RawLduLength = 528,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(52.8, 22.552, 52.8),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 52.8 CAD units -> 262.3 m overall length x 262.27 m beam x 112.02 m height. Preserves 4 modular submodel(s).",
                Submodels =
                [
                    "Saucer_Hull_Bottom.tdcad",
                    "Saucer_Hull_Top.tdcad",
                    "Saucer_Hull_Bottom_Side.tdcad",
                    "Saucer_Gobori'dogo.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "shrimp_destroyer",
                DisplayName = "Shrimp Class Medium Destroyer",
                Role = "Medium Destroyer",
                RelativeModelPath = "Starships/Shrimp Class Medium Destroyer/Shrimp.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 144.6,
                HullLengthMeters = 144.6,
                RawLduLength = 291.2,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(25.6, 12.8, 29.12),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 29.12 CAD units -> 144.6 m overall length x 127.16 m beam x 63.58 m height. Preserves 1 modular submodel(s).",
                Submodels =
                [
                    "Shrimp_Gobori'dogo.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "sovereign_battleship",
                DisplayName = "Sovereign Class Battleship",
                Role = "Battleship",
                RelativeModelPath = "Starships/Sovereign Class Battleship/Sovereign.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 345.7,
                HullLengthMeters = 345.7,
                RawLduLength = 696,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(13.2, 19.8, 69.6),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 69.6 CAD units -> 345.7 m overall length x 65.57 m beam x 98.35 m height. Preserves 8 modular submodel(s).",
                Submodels =
                [
                    "Sovereign_Hull_Center.tdcad",
                    "Sovereign_Hull_Bottom.tdcad",
                    "Sovereign_Hull_Side.tdcad",
                    "Sovereign_Hull_Top.tdcad",
                    "Sovereign_Bridge.tdcad",
                    "Sovereign_NeutronCannon_L.tdcad",
                    "Sovereign_NeutronCannon_R.tdcad",
                    "Sovereign_NeutronCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "squid_battleship",
                DisplayName = "Squid Class Battleship",
                Role = "Battleship",
                RelativeModelPath = "Starships/Squid Class Battleship/Squid.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 1129.5,
                HullLengthMeters = 1129.5,
                RawLduLength = 2274,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(78, 61.31, 227.4),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 227.4 CAD units -> 1129.5 m overall length x 387.44 m beam x 304.54 m height. Preserves 9 modular submodel(s).",
                Submodels =
                [
                    "Squid_Hull_Center.tdcad",
                    "Squid_Hull_Back_TopBottom.tdcad",
                    "Squid_Hull_Back_Side.tdcad",
                    "Squid_Hull_Front_TopBottom.tdcad",
                    "Squid_Hull_Front_Side.tdcad",
                    "Squid_Gobori'dogo.tdcad",
                    "Squid_Bunduki'kubwa.tdcad",
                    "Squid_Gobori'dogo_R.tdcad",
                    "Squid_Gobori'dogo_L.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "trenchant_corvette",
                DisplayName = "Trenchant Class Corvette",
                Role = "Corvette",
                RelativeModelPath = "Starships/Trenchant Class Corvette/Trenchant.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 298,
                HullLengthMeters = 298,
                RawLduLength = 600,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(13.6, 14.4, 60),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 60 CAD units -> 298 m overall length x 67.55 m beam x 71.53 m height. Preserves 3 modular submodel(s).",
                Submodels =
                [
                    "Trenchant_Hull_Back.tdcad",
                    "Trenchant_Hull_Front.tdcad",
                    "Trenchant_NeutronCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "triumph_mk2_flagship",
                DisplayName = "Triumph Mk II Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Triumph Mk II Flagship/TriumphMkII.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 843.4,
                HullLengthMeters = 843.4,
                RawLduLength = 1698,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(62, 32.2, 169.8),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 169.8 CAD units -> 843.4 m overall length x 307.97 m beam x 159.94 m height. Preserves 9 modular submodel(s).",
                Submodels =
                [
                    "TriumphMkII_Cannon.tdcad",
                    "TriumphMkII_Hull_Bottom.tdcad",
                    "TriumphMkII_Hull_Top.tdcad",
                    "TriumphMkII_Bridge.tdcad",
                    "TriumphMkII_NeutronCannon_R.tdcad",
                    "TriumphMkII_NeutronCannon_L.tdcad",
                    "TriumphMkII_NeutronCannon.tdcad",
                    "TriumphMkII_NavalCannon.tdcad",
                    "TriumphMkII_HellGun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "tunguska_flagship",
                DisplayName = "Tunguska Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Tunguska Flagship/Tunguska.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 859.5,
                HullLengthMeters = 859.5,
                RawLduLength = 1730.25,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(42.2, 30.412, 173.025),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 173.025 CAD units -> 859.5 m overall length x 209.62 m beam x 151.06 m height. Preserves 10 modular submodel(s).",
                Submodels =
                [
                    "Tunguska_Array.tdcad",
                    "Tunguska_Engine_Right.tdcad",
                    "Tunguska_Engine_Left.tdcad",
                    "Tunguska_Hull_Bottom.tdcad",
                    "Tunguska_Hull_Top.tdcad",
                    "Tunguska_Bridge.tdcad",
                    "Tunguska_NeutronCannon.tdcad",
                    "Tunguska_NavalCannon.tdcad",
                    "Tunguska_NeutronCannon_L.tdcad",
                    "Tunguska_NeutronCannon_R.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "tupolev_gunboat",
                DisplayName = "Tupolev Class Gunboat",
                Role = "Gunboat",
                RelativeModelPath = "Starships/Tupolev Class Gunboat/Tupolev.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 240.9,
                HullLengthMeters = 240.9,
                RawLduLength = 485,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(10, 8.2, 48.5),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 48.5 CAD units -> 240.9 m overall length x 49.67 m beam x 40.73 m height. Preserves 2 modular submodel(s). Skips missing legacy unofficial part X596.DAT.",
                Submodels =
                [
                    "Tupolev_Hull_Middle.tdcad",
                    "Tupolev_Hull_Side.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "typhoon_mk2_frigate",
                DisplayName = "Typhoon Mk II Class Heavy Frigate",
                Role = "Heavy Frigate",
                RelativeModelPath = "Starships/Typhoon Mk II Class Heavy Frigate/TyphoonMkII.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 347.7,
                HullLengthMeters = 347.7,
                RawLduLength = 700,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(21.2, 16.8, 70),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 70 CAD units -> 347.7 m overall length x 105.3 m beam x 83.45 m height. Preserves 8 modular submodel(s).",
                Submodels =
                [
                    "TyphoonMkII_Engine_Left.tdcad",
                    "TyphoonMkII_Hull_Top.tdcad",
                    "TyphoonMkII_Engine_Right.tdcad",
                    "TyphoonMkII_Hull_Bottom.tdcad",
                    "TyphoonMkII_NeutronCannon.tdcad",
                    "TyphoonMkII_NeutronCannon_R.tdcad",
                    "TyphoonMkII_NeutronCannon_L.tdcad",
                    "TyphoonMkII_NavalCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "ueda_frigate",
                DisplayName = "Ueda Class Frigate",
                Role = "Frigate",
                RelativeModelPath = "Starships/Ueda Class Frigate/Ueda.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 603,
                HullLengthMeters = 603,
                RawLduLength = 1214,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(29.6, 28, 121.4),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Ships). Measures 121.4 CAD units -> 603 m overall length x 147.03 m beam x 139.08 m height. Preserves 6 modular submodel(s).",
                Submodels =
                [
                    "Ueda_Hull_Bottom.tdcad",
                    "Ueda_Hull_Top.tdcad",
                    "Ueda_NeutronCannon_L.tdcad",
                    "Ueda_NeutronCannon_R.tdcad",
                    "Ueda_NeutronCannon.tdcad",
                    "Ueda_NavalCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "mercury_transport",
                DisplayName = "Mercury Class Transport",
                Role = "Transport",
                RelativeModelPath = "Starships/Mercury Class Transport/Mercury.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 493.7,
                HullLengthMeters = 493.7,
                RawLduLength = 994,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(28.2, 24, 99.4),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 99.4 CAD units -> 493.7 m overall length x 140.08 m beam x 119.21 m height. Preserves 6 modular submodel(s).",
                Submodels =
                [
                    "Mercury_Bridge.tdcad",
                    "Mercury_Engine.tdcad",
                    "Mercury_Hull_Bottom.tdcad",
                    "Mercury_Hull_Side_Left.tdcad",
                    "Mercury_Hull_Side_Right.tdcad",
                    "Mercury_Hull_Top.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "acheron_flagship",
                DisplayName = "Acheron Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Acheron Flagship/Acheron.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 1001.4,
                HullLengthMeters = 1001.4,
                RawLduLength = 2016,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(46.4, 40.2, 201.6),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 201.6 CAD units -> 1001.4 m overall length x 230.48 m beam x 199.68 m height. Preserves 12 modular submodel(s). Skips missing legacy unofficial part X902.DAT.",
                Submodels =
                [
                    "Acheron_Hull_Center.tdcad",
                    "Acheron_Hull_Bottom.tdcad",
                    "Acheron_Hull_Side_Right.tdcad",
                    "Acheron_Hull_Side_Left.tdcad",
                    "Acheron_Hull_Top.tdcad",
                    "Acheron_Bridge.tdcad",
                    "Acheron_NeutronCannon_L.tdcad",
                    "Acheron_NeutronCannon_R.tdcad",
                    "Acheron_NeutronCannon.tdcad",
                    "Acheron_Turret.tdcad",
                    "Acheron_HellGun.tdcad",
                    "Acheron_NavalCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "alaska_carrier",
                DisplayName = "Alaska Class Heavy Carrier",
                Role = "Heavy Carrier",
                RelativeModelPath = "Starships/Alaska Class Heavy Carrier/Alaska.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 526.5,
                HullLengthMeters = 526.5,
                RawLduLength = 1060,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(49.6, 31.2, 106),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 106 CAD units -> 526.5 m overall length x 246.37 m beam x 154.98 m height. Preserves 7 modular submodel(s).",
                Submodels =
                [
                    "Alaska_Hellgun.tdcad",
                    "Alaska_FighterBay_Right.tdcad",
                    "Alaska_FighterBay_Left.tdcad",
                    "Alaska_ShuttleBay.tdcad",
                    "Alaska_NeutronCannon.tdcad",
                    "Alaska_Bridge.tdcad",
                    "Alaska_Cannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "alaska_carrier_old",
                DisplayName = "Alaska Class Heavy Carrier (Original)",
                Role = "Heavy Carrier",
                RelativeModelPath = "Starships/Alaska Class Heavy Carrier/Alaska_Old.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 526.5,
                HullLengthMeters = 526.5,
                RawLduLength = 1060,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(49.6, 25.8, 106),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 106 CAD units -> 526.5 m overall length x 246.37 m beam x 128.15 m height. Original monolithic prototype variant.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "ares_flagship",
                DisplayName = "Ares Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Ares Flagship/Ares.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 935.8,
                HullLengthMeters = 935.8,
                RawLduLength = 1884,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(39.2, 38.4, 188.4),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 188.4 CAD units -> 935.8 m overall length x 194.71 m beam x 190.74 m height. Preserves 16 modular submodel(s). Substitutes 6558.dat for 6558A.DAT.",
                Submodels =
                [
                    "Ares_Turret_Barrel.tdcad",
                    "Ares_Hull_Bottom.tdcad",
                    "Ares_Turret_Base.tdcad",
                    "Ares_Hull_Side.tdcad",
                    "Ares_Hull_Deck_Bottom.tdcad",
                    "Ares_Engine.tdcad",
                    "Ares_Hull_Top.tdcad",
                    "Ares_Hull_SensorArray_Bottom.tdcad",
                    "Ares_Hull_SensorArray_Top.tdcad",
                    "Ares_Hull_Deck_Top.tdcad",
                    "Ares_Bridge.tdcad",
                    "Ares_NeutronCannon_L.tdcad",
                    "Ares_NeutronCannon_R.tdcad",
                    "Ares_NeutronCannon.tdcad",
                    "Ares_NavalCannon.tdcad",
                    "Ares_Hellgun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "avalon_mk2_flagship",
                DisplayName = "Avalon Mk II Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Avalon Mk II Flagship/AvalonMkII.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 1986.9,
                HullLengthMeters = 1986.9,
                RawLduLength = 4000,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(85.2, 49, 400),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 400 CAD units -> 1986.9 m overall length x 423.21 m beam x 243.39 m height. Preserves 15 modular submodel(s). Skips missing legacy unofficial part x902.dat.",
                Submodels =
                [
                    "AvalonMkII_Hull_Hanger_Bottom.tdcad",
                    "AvalonMkII_Hull_Back_Side_Top.tdcad",
                    "AvalonMkII_Hull_Back_Bottom.tdcad",
                    "AvalonMkII_Engine.tdcad",
                    "AvalonMkII_Hull_Back_Side.tdcad",
                    "AvalonMkII_Hull_Front_Bottom.tdcad",
                    "AvalonMkII_Hull_Hanger_Top.tdcad",
                    "AvalonMkII_Hull_Front_Top.tdcad",
                    "AvalonMkII_Hull_Back_Top.tdcad",
                    "AvalonMkII_Bridge.tdcad",
                    "AvalonMkII_NeutronCannon.tdcad",
                    "AvalonMkII_NavalCannon.tdcad",
                    "AvalonMkII_Hellgun.tdcad",
                    "AvalonMkII_NeutronCannon_A.tdcad",
                    "AvalonMkII_NeutronCannon_B.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "avalon_mk2_flagship_b",
                DisplayName = "Avalon Mk II Flagship (Angled Wings)",
                Role = "Flagship",
                RelativeModelPath = "Starships/Avalon Mk II Flagship/AvalonMkII_B.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 1986.9,
                HullLengthMeters = 1986.9,
                RawLduLength = 4000,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(122.059, 49, 400),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 400 CAD units -> 1986.9 m overall length x 606.29 m beam x 243.39 m height. Preserves 15 modular submodel(s). Angled wing variant. Skips missing legacy unofficial part x902.dat.",
                Submodels =
                [
                    "AvalonMkII_Hull_Hanger_Bottom.tdcad",
                    "AvalonMkII_Hull_Back_Side_Top.tdcad",
                    "AvalonMkII_Hull_Back_Bottom.tdcad",
                    "AvalonMkII_Engine.tdcad",
                    "AvalonMkII_Hull_Back_Side.tdcad",
                    "AvalonMkII_Hull_Front_Bottom.tdcad",
                    "AvalonMkII_Hull_Hanger_Top.tdcad",
                    "AvalonMkII_Hull_Front_Top.tdcad",
                    "AvalonMkII_Hull_Back_Top.tdcad",
                    "AvalonMkII_Bridge.tdcad",
                    "AvalonMkII_NeutronCannon.tdcad",
                    "AvalonMkII_NavalCannon.tdcad",
                    "AvalonMkII_Hellgun.tdcad",
                    "AvalonMkII_NeutronCannon_A.tdcad",
                    "AvalonMkII_NeutronCannon_B.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "bastion_flagship",
                DisplayName = "Bastion Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Bastion Flagship/Bastion.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 668.6,
                HullLengthMeters = 668.6,
                RawLduLength = 1346,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(39.6, 33, 134.6),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 134.6 CAD units -> 668.6 m overall length x 196.7 m beam x 163.92 m height. Preserves 16 modular submodel(s).",
                Submodels =
                [
                    "Bastion_WeaponHull_Left.tdcad",
                    "Bastion_WeaponHull_Right.tdcad",
                    "Bastion_Hull_Front.tdcad",
                    "Bastion_Hull_Rear.tdcad",
                    "Bastion_Engine_Right.tdcad",
                    "Bastion_Engine_Left.tdcad",
                    "Bastion_Bridge.tdcad",
                    "Bastion_Column_B.tdcad",
                    "Bastion_MassDriver.tdcad",
                    "Bastion_NeutronCannon.tdcad",
                    "Bastion_Hellgun.tdcad",
                    "Bastion_Column_A.tdcad",
                    "Bastion_NeutronCannon_A.tdcad",
                    "Bastion_NeutronCannon_B.tdcad",
                    "Bastion_Column_C.tdcad",
                    "Bastion_NavalCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "chimera_flagship",
                DisplayName = "Chimera Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Chimera Flagship/Chimera.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 949.7,
                HullLengthMeters = 949.7,
                RawLduLength = 1912,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(52, 36.812, 191.2),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 191.2 CAD units -> 949.7 m overall length x 258.29 m beam x 182.85 m height. Preserves 13 modular submodel(s).",
                Submodels =
                [
                    "Chimera_Engine.tdcad",
                    "Chimera_Hull_Front_Bottom.tdcad",
                    "Chimera_Hull_Hanger_Bottom.tdcad",
                    "Chimera_Hull_Back_Top.tdcad",
                    "Chimera_Hull_Hanger_Top.tdcad",
                    "Chimera_Hull_Back_Bottom.tdcad",
                    "Chimera_Hull_Front_Top.tdcad",
                    "Chimera_Bridge.tdcad",
                    "Chimera_NavalCannon.tdcad",
                    "Chimera_NeutronCannon.tdcad",
                    "Chimera_Hellgun.tdcad",
                    "Chimera_NeutronCannon_L.tdcad",
                    "Chimera_NeutronCannon_R.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "defender_defense_platform",
                DisplayName = "Defender Class Defense Platform",
                Role = "Defense Platform",
                RelativeModelPath = "Starships/Defender Class Defense Platform/Defender.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 87.4,
                HullLengthMeters = 87.4,
                RawLduLength = 176,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(17.6, 22.4, 17.6),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 17.6 CAD units -> 87.4 m overall length x 87.42 m beam x 111.27 m height. Preserves 2 modular submodel(s).",
                Submodels =
                [
                    "Defender_Hull.tdcad",
                    "Defender_NeutronCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "eagle_heavy_destroyer",
                DisplayName = "Eagle Class Heavy Destroyer",
                Role = "Heavy Destroyer",
                RelativeModelPath = "Starships/Eagle Class Heavy Destroyer/Eagle.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 610,
                HullLengthMeters = 610,
                RawLduLength = 1227.96,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(29.6, 26.4, 122.796),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 122.796 CAD units -> 610 m overall length x 147.03 m beam x 131.13 m height. Preserves 10 modular submodel(s).",
                Submodels =
                [
                    "Eagle_Engine_B.tdcad",
                    "Eagle_Hull_A.tdcad",
                    "Eagle_Hull_B.tdcad",
                    "Eagle_Engine_A.tdcad",
                    "Eagle_Hull_C.tdcad",
                    "Eagle_Column.tdcad",
                    "Eagle_NeutronCannon.tdcad",
                    "Eagle_NavalCannon.tdcad",
                    "Eagle_NeutronCannon_A.tdcad",
                    "Eagle_NeutronCannon_B.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "hermes_flagship",
                DisplayName = "Hermes Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Hermes Flagship/Hermes.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 258.3,
                HullLengthMeters = 258.3,
                RawLduLength = 520,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(17.4, 9.8, 52),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 52 CAD units -> 258.3 m overall length x 86.43 m beam x 48.68 m height. Preserves 4 modular submodel(s).",
                Submodels =
                [
                    "Hermes_Side_Left.tdcad",
                    "Hermes_Hull.tdcad",
                    "Hermes_Side_Right.tdcad",
                    "Hermes_NeutronCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "indomitable_cruiser",
                DisplayName = "Indomitable Class Light Cruiser",
                Role = "Light Cruiser",
                RelativeModelPath = "Starships/Indomitable Class Light Cruiser/Indomitable.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 402.3,
                HullLengthMeters = 402.3,
                RawLduLength = 810,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(24.1, 23.2, 81),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 81 CAD units -> 402.3 m overall length x 119.71 m beam x 115.24 m height. Preserves 8 modular submodel(s).",
                Submodels =
                [
                    "Indomitable_Hull_B.tdcad",
                    "Indomitable_Engine.tdcad",
                    "Indomitable_Hull_A.tdcad",
                    "Indomitable_Bridge.tdcad",
                    "Indomitable_NeutronCannon_A.tdcad",
                    "Indomitable_NeutronCannon_B.tdcad",
                    "Indomitable_NeutronCannon.tdcad",
                    "Indomitable_NavalCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "liberty_battlecruiser",
                DisplayName = "Liberty Class Battlecruiser",
                Role = "Battlecruiser",
                RelativeModelPath = "Starships/Liberty Class Battlecruiser/Liberty.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 302,
                HullLengthMeters = 302,
                RawLduLength = 608,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(19.6, 19.2, 60.8),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 60.8 CAD units -> 302 m overall length x 97.36 m beam x 95.37 m height. Preserves 7 modular submodel(s).",
                Submodels =
                [
                    "Liberty_Hull_Center.tdcad",
                    "Liberty_Hull_Side_A.tdcad",
                    "Liberty_Hull_Bottom.tdcad",
                    "Liberty_Hull_Side_B.tdcad",
                    "Liberty_Hull_Top.tdcad",
                    "Liberty_NeutronCannon.tdcad",
                    "Liberty_MainCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "marshall_corvette",
                DisplayName = "Marshall Class Corvette",
                Role = "Corvette",
                RelativeModelPath = "Starships/Marshall Class Corvette/Marshall.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 162.9,
                HullLengthMeters = 162.9,
                RawLduLength = 328,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(10, 11.2, 32.8),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 32.8 CAD units -> 162.9 m overall length x 49.67 m beam x 55.63 m height. Preserves 4 modular submodel(s).",
                Submodels =
                [
                    "Marshall_Engine.tdcad",
                    "Marshall_Side.tdcad",
                    "Marshall_Body.tdcad",
                    "Marshall_NeutronCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "phalanx_cruiser",
                DisplayName = "Phalanx Class Medium Cruiser",
                Role = "Medium Cruiser",
                RelativeModelPath = "Starships/Phalanx Class Medium Cruiser/Phalanx.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 490.8,
                HullLengthMeters = 490.8,
                RawLduLength = 988,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(28, 24, 98.8),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 98.8 CAD units -> 490.8 m overall length x 139.08 m beam x 119.21 m height. Preserves 12 modular submodel(s). Skips missing legacy unofficial part x464.dat.",
                Submodels =
                [
                    "Phalanx_Hull_B.tdcad",
                    "Phalanx_Hangar.tdcad",
                    "Phalanx_Engine.tdcad",
                    "Phalanx_Hull_A.tdcad",
                    "Phalanx_Bridge.tdcad",
                    "Phalanx_NeutronCannon.tdcad",
                    "Phalanx_NavalCannon.tdcad",
                    "Phalanx_NeutronCannon_A.tdcad",
                    "Phalanx_NeutronCannon_B.tdcad",
                    "Phalanx_Hull_C.tdcad",
                    "Phalanx_Hull_D.tdcad",
                    "Phalanx_Hellgun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "protector_frigate",
                DisplayName = "Protector Class Light Frigate",
                Role = "Light Frigate",
                RelativeModelPath = "Starships/Protector Class Light Frigate/Protector.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 321.9,
                HullLengthMeters = 321.9,
                RawLduLength = 647.97,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(38.8, 14.4, 64.797),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 64.797 CAD units -> 321.9 m overall length x 192.73 m beam x 71.53 m height. Preserves 8 modular submodel(s).",
                Submodels =
                [
                    "Protector_Engine_Left.tdcad",
                    "Protector_Engine_Right.tdcad",
                    "Protector_Hull.tdcad",
                    "Protector_Hull_B.tdcad",
                    "Protector_Bridge.tdcad",
                    "Protector_NeutronCannon.tdcad",
                    "Protector_NeutronCannon_A.tdcad",
                    "Protector_NeutronCannon_B.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "sakura_flagship",
                DisplayName = "Sakura Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Sakura Flagship/Sakura.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 753,
                HullLengthMeters = 753,
                RawLduLength = 1516,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(30, 27.2, 151.6),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 151.6 CAD units -> 753 m overall length x 149.02 m beam x 135.11 m height. Preserves 10 modular submodel(s). Skips missing legacy unofficial part X902.DAT.",
                Submodels =
                [
                    "Sakura_Engine.tdcad",
                    "Sakura_Hull_Top.tdcad",
                    "Sakura_Hull_Bottom.tdcad",
                    "Sakura_Bridge.tdcad",
                    "Sakura_Hull_Side_Right.tdcad",
                    "Sakura_Hull_Side_Left.tdcad",
                    "Sakura_NeutronCannon_L.tdcad",
                    "Sakura_NeutronCannon_R.tdcad",
                    "Sakura_NeutronCannon.tdcad",
                    "Sakura_NavalCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "singular_will_flagship",
                DisplayName = "Singular Will Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Singular Will Flagship/SingularWill.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 1042.1,
                HullLengthMeters = 1042.1,
                RawLduLength = 2098,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(45.8, 37.6, 209.8),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 209.8 CAD units -> 1042.1 m overall length x 227.5 m beam x 186.77 m height. Preserves 13 modular submodel(s).",
                Submodels =
                [
                    "SingularWill_Engine_Right.tdcad",
                    "SingularWill_Engine_Left.tdcad",
                    "SingularWill_Hull_Top.tdcad",
                    "SingularWill_Hull_Bottom.tdcad",
                    "SingularWill_Bridge.tdcad",
                    "SingularWill_NeutronCannon.tdcad",
                    "SingularWill_NavalCannon.tdcad",
                    "SingularWill_NeutronCannon_R.tdcad",
                    "SingularWill_NeutronCannon_L.tdcad",
                    "SingularWill_Hellgun.tdcad",
                    "SingularWill_Cannon.tdcad",
                    "SingularWill_Cannon_Barrel_Right.tdcad",
                    "SingularWill_Cannon_Barrel_Left.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "startide_ii_flagship",
                DisplayName = "Startide II Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Startide II Flagship/Startide.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 635.8,
                HullLengthMeters = 635.8,
                RawLduLength = 1280,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(26, 25.8, 128),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 128 CAD units -> 635.8 m overall length x 129.15 m beam x 128.15 m height. Preserves 11 modular submodel(s).",
                Submodels =
                [
                    "Startide_Hanger.tdcad",
                    "Startide_Hull_Right.tdcad",
                    "Startide_Hull_Left.tdcad",
                    "Startide_Hull_Bottom.tdcad",
                    "Startide_Hull_Top.tdcad",
                    "Startide_Bridge.tdcad",
                    "Startide_NeutronCannon.tdcad",
                    "Startide_Hellgun.tdcad",
                    "Startide_NeutronCannon_R.tdcad",
                    "Startide_NeutronCannon_L.tdcad",
                    "Startide_NavalCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "triumph_flagship",
                DisplayName = "Triumph Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Triumph Flagship/Triumph.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 547.4,
                HullLengthMeters = 547.4,
                RawLduLength = 1102,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(45.6, 33.6, 110.2),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 110.2 CAD units -> 547.4 m overall length x 226.5 m beam x 166.9 m height. Preserves 6 modular submodel(s).",
                Submodels =
                [
                    "Triumph_NavalCannon_B.tdcad",
                    "Triumph_Hellgun.tdcad",
                    "Triumph_NeutronCannon.tdcad",
                    "Triumph_Earthquake.tdcad",
                    "Triumph_NavalCannon.tdcad",
                    "Triumph_Bridge.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "typhoon_frigate",
                DisplayName = "Typhoon Class Heavy Frigate",
                Role = "Heavy Frigate",
                RelativeModelPath = "Starships/Typhoon Class Heavy Frigate/Typhoon.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 298,
                HullLengthMeters = 298,
                RawLduLength = 600,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(18.3, 15.2, 60),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 60 CAD units -> 298 m overall length x 90.9 m beam x 75.5 m height. Preserves 1 modular submodel(s).",
                Submodels =
                [
                    "Typhoon_NeutronCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "typhoon_frigate_old",
                DisplayName = "Typhoon Class Heavy Frigate (Original)",
                Role = "Heavy Frigate",
                RelativeModelPath = "Starships/Typhoon Class Heavy Frigate/Typhoon_Old.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 377.5,
                HullLengthMeters = 377.5,
                RawLduLength = 760,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(18.4, 13.6, 76),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 76 CAD units -> 377.5 m overall length x 91.4 m beam x 67.55 m height. Original monolithic prototype variant.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "aeneas_flagship",
                DisplayName = "Aeneas Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Aeneas Flagship/Aeneas.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 1029.2,
                HullLengthMeters = 1029.2,
                RawLduLength = 2072,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(57.2, 36, 207.2),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 207.2 CAD units -> 1029.2 m overall length x 284.12 m beam x 178.82 m height. Preserves 10 modular submodel(s). Skips missing legacy unofficial part X902.DAT.",
                Submodels =
                [
                    "Aeneas_Hull_Center.tdcad",
                    "Aeneas_Engine.tdcad",
                    "Aeneas_Hull_Side.tdcad",
                    "Aeneas_Hull_Bottom.tdcad",
                    "Aeneas_Hull_Top.tdcad",
                    "Aeneas_Bridge.tdcad",
                    "Aeneas_NeutronCannon.tdcad",
                    "Aeneas_NavalCannon.tdcad",
                    "Aeneas_NeutronCannon_L.tdcad",
                    "Aeneas_NeutronCannon_R.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "allegiance_flagship",
                DisplayName = "Allegiance Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Allegiance Flagship/Allegiance.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 2737.9,
                HullLengthMeters = 2737.9,
                RawLduLength = 5512,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(74.4, 85, 551.2),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 551.2 CAD units -> 2737.9 m overall length x 369.56 m beam x 422.21 m height. Preserves 20 modular submodel(s). Substitutes 4150.dat for 4150P104.DAT; skips missing legacy unofficial part X902.DAT.",
                Submodels =
                [
                    "Allegiance_Bridge_Bottom.tdcad",
                    "Allegiance_Engine_Bottom.tdcad",
                    "Allegiance_Stern_Bottom.tdcad",
                    "Allegiance_Engine_Nozzel.tdcad",
                    "Allegiance_Hanger_Bottom.tdcad",
                    "Allegiance_Stern_Hatch.tdcad",
                    "Allegiance_Engine_Top.tdcad",
                    "Allegiance_Hanger_Top.tdcad",
                    "Allegiance_Stern_Top.tdcad",
                    "Allegiance_Bow_Top.tdcad",
                    "Allegiance_Bow_Bottom.tdcad",
                    "Allegiance_Engine_Side.tdcad",
                    "Allegiance_Deck_Bottom.tdcad",
                    "Allegiance_Stern_Side.tdcad",
                    "Allegiance_Deck_Top.tdcad",
                    "Allegiance_Deck_Hanger.tdcad",
                    "Allegiance_Bridge_Top.tdcad",
                    "Allegiance_NeutronCannon.tdcad",
                    "Allegiance_NavalCannon.tdcad",
                    "Allegiance_HellGun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "eagle_mk2_heavy_destroyer",
                DisplayName = "Eagle Mk II Class Heavy Destroyer",
                Role = "Heavy Destroyer",
                RelativeModelPath = "Starships/Eagle Mk II Class Heavy Destroyer/EagleMkII.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 629.8,
                HullLengthMeters = 629.8,
                RawLduLength = 1268,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(29.6, 24.8, 126.8),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 126.8 CAD units -> 629.8 m overall length x 147.03 m beam x 123.19 m height. Preserves 7 modular submodel(s).",
                Submodels =
                [
                    "EagleMkII_Hull_Side_Right.tdcad",
                    "EagleMkII_Hull_Side_Left.tdcad",
                    "EagleMkII_Hull_Bottom.tdcad",
                    "EagleMkII_Hull_Top.tdcad",
                    "EagleMkII_Bridge.tdcad",
                    "EagleMkII_NeutronCannon.tdcad",
                    "EagleMkII_NavalCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "judicator_mk2_flagship",
                DisplayName = "Judicator Mk II Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Judicator Mk II Flagship/JudicatorMkII.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 902,
                HullLengthMeters = 902,
                RawLduLength = 1816,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(49.6, 29.612, 181.6),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 181.6 CAD units -> 902 m overall length x 246.37 m beam x 147.09 m height. Preserves 14 modular submodel(s). Skips missing legacy unofficial part X902.DAT.",
                Submodels =
                [
                    "JudicatorMkII_Hull_Back_Bottom.tdcad",
                    "JudicatorMkII_Hull_Front_Bottom.tdcad",
                    "JudicatorMkII_Hull_Hanger.tdcad",
                    "JudicatorMkII_Hull_Back_Side.tdcad",
                    "JudicatorMkII_Hull_Back_Top.tdcad",
                    "JudicatorMkII_Hull_Front_Top.tdcad",
                    "JudicatorMkII_Bridge.tdcad",
                    "JudicatorMkII_NeutronCannon.tdcad",
                    "JudicatorMkII_HellGun.tdcad",
                    "JudicatorMkII_NeutronCannon_A.tdcad",
                    "JudicatorMkII_NeutronCannon_B.tdcad",
                    "JudicatorMkII_NavalCannon.tdcad",
                    "JudicatorMkII_Hull_Front_Side_Right.tdcad",
                    "JudicatorMkII_Hull_Front_Side_Left.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "liberator_carrier",
                DisplayName = "Liberator Class Medium Carrier",
                Role = "Medium Carrier",
                RelativeModelPath = "Starships/Liberator Class Medium Carrier/Liberator.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 611.9,
                HullLengthMeters = 611.9,
                RawLduLength = 1231.96,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(27.2, 23, 123.196),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 123.196 CAD units -> 611.9 m overall length x 135.11 m beam x 114.25 m height. Preserves 8 modular submodel(s). Skips missing legacy unofficial part X902.DAT.",
                Submodels =
                [
                    "Liberator_Engine_Right.tdcad",
                    "Liberator_Engine_Left.tdcad",
                    "Liberator_Hull_Top.tdcad",
                    "Liberator_Hull_Bottom.tdcad",
                    "Liberator_Bridge.tdcad",
                    "Liberator_NeutronCannon_R.tdcad",
                    "Liberator_NeutronCannon_L.tdcad",
                    "Liberator_NeutronCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "minerva_destroyer",
                DisplayName = "Minerva Class Medium Destroyer",
                Role = "Medium Destroyer",
                RelativeModelPath = "Starships/Minerva Class Medium Destroyer/Minerva.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 560.3,
                HullLengthMeters = 560.3,
                RawLduLength = 1128,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(24, 25.6, 112.8),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 112.8 CAD units -> 560.3 m overall length x 119.21 m beam x 127.16 m height. Preserves 5 modular submodel(s).",
                Submodels =
                [
                    "Minerva_Hull_Bottom.tdcad",
                    "Minerva_Hull_Top.tdcad",
                    "Minerva_Bridge.tdcad",
                    "Minerva_NeutronCannon.tdcad",
                    "Minerva_NavalCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "monarch_flagship",
                DisplayName = "Monarch Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Monarch Flagship/Monarch.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 774.9,
                HullLengthMeters = 774.9,
                RawLduLength = 1560,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(40.8, 27.2, 156),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 156 CAD units -> 774.9 m overall length x 202.66 m beam x 135.11 m height. Preserves 12 modular submodel(s).",
                Submodels =
                [
                    "Monarch_Engine.tdcad",
                    "Monarch_Front_Bottom.tdcad",
                    "Monarch_Back.tdcad",
                    "Monarch_Hanger.tdcad",
                    "Monarch_Deck_Bottom.tdcad",
                    "Monarch_Front_Top.tdcad",
                    "Monarch_Side_Right.tdcad",
                    "Monarch_Side_Left.tdcad",
                    "Monarch_Deck_Top.tdcad",
                    "Monarch_Bridge.tdcad",
                    "Monarch_NeutronCannon.tdcad",
                    "Monarch_NavalCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "nechushtan_flagship",
                DisplayName = "Nechushtan Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Nechushtan Flagship/Nechushtan.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 949.7,
                HullLengthMeters = 949.7,
                RawLduLength = 1912,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(29.6, 39.2, 191.2),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 191.2 CAD units -> 949.7 m overall length x 147.03 m beam x 194.71 m height. Preserves 10 modular submodel(s). Skips missing legacy unofficial part X902.DAT.",
                Submodels =
                [
                    "Nechushtan_Hull_Center.tdcad",
                    "Nechushtan_Hull_Top_Front.tdcad",
                    "Nechushtan_Hull_Side.tdcad",
                    "Nechushtan_Bridge.tdcad",
                    "Nechushtan_Hull_Bottom_Front.tdcad",
                    "Nechushtan_Hull_Bottom_Back.tdcad",
                    "Nechushtan_NavalCannon.tdcad",
                    "Nechushtan_NeutronCannon.tdcad",
                    "Nechushtan_NeutronCannon_L.tdcad",
                    "Nechushtan_NeutronCannon_R.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "phalanx_mk2_cruiser",
                DisplayName = "Phalanx Mk II Class Medium Cruiser",
                Role = "Medium Cruiser",
                RelativeModelPath = "Starships/Phalanx Mk II Class Medium Cruiser/PhalanxMkII.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 549.9,
                HullLengthMeters = 549.9,
                RawLduLength = 1107,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(28, 24, 110.7),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 110.7 CAD units -> 549.9 m overall length x 139.08 m beam x 119.21 m height. Preserves 12 modular submodel(s).",
                Submodels =
                [
                    "PhalanxMkII_Hull_Front.tdcad",
                    "PhalanxMkII_Hull_Bottom.tdcad",
                    "PhalanxMkII_Engine.tdcad",
                    "PhalanxMkII_Hull_Top.tdcad",
                    "PhalanxMkII_Bridge.tdcad",
                    "PhalanxMkII_NeutronCannon.tdcad",
                    "PhalanxMkII_NavalCannon.tdcad",
                    "PhalanxMkII_Hull_Side_Right.tdcad",
                    "PhalanxMkII_Hull_Side_Left.tdcad",
                    "PhalanxMkII_NeutronCannon_R.tdcad",
                    "PhalanxMkII_NeutronCannon_L.tdcad",
                    "PhalanxMkII_HellGun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "scipio_destroyer",
                DisplayName = "Scipio Class Destroyer",
                Role = "Destroyer",
                RelativeModelPath = "Starships/Scipio Class Destroyer/Scipio.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 357.6,
                HullLengthMeters = 357.6,
                RawLduLength = 720,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(13.6, 13.4, 72),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 72 CAD units -> 357.6 m overall length x 67.55 m beam x 66.56 m height. Preserves 3 modular submodel(s). Skips missing legacy unofficial part X596.DAT.",
                Submodels =
                [
                    "Scipio_Hull_Side.tdcad",
                    "Scipio_Hull_Middle.tdcad",
                    "Scipio_NeutronCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "thyrsus_flagship",
                DisplayName = "Thyrsus Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Thyrsus Flagship/Thyrsus.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 615.9,
                HullLengthMeters = 615.9,
                RawLduLength = 1240,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(31.2, 22.4, 124),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 124 CAD units -> 615.9 m overall length x 154.98 m beam x 111.27 m height. Preserves 8 modular submodel(s).",
                Submodels =
                [
                    "Thyrsus_Hull_Bottom.tdcad",
                    "Thyrsus_Hangar.tdcad",
                    "Thyrsus_Hull_Side.tdcad",
                    "Thyrsus_Engines.tdcad",
                    "Thyrsus_Hull_Top.tdcad",
                    "Thyrsus_NeutronCannon.tdcad",
                    "Thyrsus_HellGun.tdcad",
                    "Thyrsus_NavalAutocannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "victory_flagship",
                DisplayName = "Victory Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Victory Flagship/Victory.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 971.6,
                HullLengthMeters = 971.6,
                RawLduLength = 1956.12,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(58.4, 32.805, 195.612),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn Exodus Wars). Measures 195.612 CAD units -> 971.6 m overall length x 290.09 m beam x 162.95 m height. Preserves 7 modular submodel(s). Skips missing legacy unofficial part X902.DAT.",
                Submodels =
                [
                    "Victory_Hull_Side.tdcad",
                    "Victory_Hull_Bottom.tdcad",
                    "Victory_Hull_Top.tdcad",
                    "Victory_NeutronCannon.tdcad",
                    "Victory_NavalCannon.tdcad",
                    "Victory_NeutronCannon_R.tdcad",
                    "Victory_NeutronCannon_L.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "avalon_flagship",
                DisplayName = "Avalon Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Avalon Flagship/Avalon.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 1980.9,
                HullLengthMeters = 1980.9,
                RawLduLength = 3988,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(93.2, 58.6, 398.8),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD). Measures 398.8 CAD units -> 1980.9 m overall length x 462.94 m beam x 291.08 m height. Preserves 15 modular submodel(s). Skips missing legacy unofficial parts 214.dat and x902.dat.",
                Submodels =
                [
                    "Avalon_Hull_Back_Side_Top.tdcad",
                    "Avalon_Hull_Back_Bottom.tdcad",
                    "Avalon_Engine.tdcad",
                    "Avalon_Hull_Back_Side.tdcad",
                    "Avalon_Hull_Hanger_Bottom.tdcad",
                    "Avalon_Hull_Front_Bottom.tdcad",
                    "Avalon_Hull_Hanger_Top.tdcad",
                    "Avalon_Hull_Front_Top.tdcad",
                    "Avalon_Hull_Back_Top.tdcad",
                    "Avalon_Bridge.tdcad",
                    "Avalon_NeutronCannon.tdcad",
                    "Avalon_NavalCannon.tdcad",
                    "Avalon_Hellgun.tdcad",
                    "Avalon_NeutronCannon_A.tdcad",
                    "Avalon_NeutronCannon_B.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "blodkorv",
                DisplayName = "Blodkorv (Type A Loadout)",
                Role = "Aerospace Bomber",
                RelativeModelPath = "Aerospace/Bombers/Blodkorv/Blodkorv.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 16.875,
                HullLengthMeters = 16.875,
                RawLduLength = 900,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(14.659, 3.15, 16.875),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale aerospace bomber imported from Aerospace/Bombers/Blodkorv at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha & Partisan AA Vehicle). Measures 16.875 m L x 14.659 m W x 3.15 m H. Preserves 7 modular submodel(s). Substitutes 3039.dat for printed slopes 3039pip1.dat and 3039prdr.dat.",
                Submodels =
                [
                    "Blodkorv_Hardpoint_TypeA.tdcad",
                    "Blodkorv_Wing_Right.tdcad",
                    "Blodkorv_Wing_Left.tdcad",
                    "Blodkorv_Body.tdcad",
                    "Blodkorv_Archer.tdcad",
                    "Blodkorv_Hardpoint_Basic.tdcad",
                    "Blodkorv_RotaryCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "blodkorv_b",
                DisplayName = "Blodkorv (Basic Hardpoints)",
                Role = "Aerospace Bomber",
                RelativeModelPath = "Aerospace/Bombers/Blodkorv/Blodkorv_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 16.875,
                HullLengthMeters = 16.875,
                RawLduLength = 900,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(14.659, 3.15, 16.875),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale aerospace bomber imported from Aerospace/Bombers/Blodkorv at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha & Partisan AA Vehicle). Measures 16.875 m L x 14.659 m W x 3.15 m H. Preserves 5 modular submodel(s). Substitutes 3039.dat for printed slopes 3039pip1.dat and 3039prdr.dat.",
                Submodels =
                [
                    "Blodkorv_Wing_Right.tdcad",
                    "Blodkorv_Hardpoint_Basic.tdcad",
                    "Blodkorv_Wing_Left.tdcad",
                    "Blodkorv_Body.tdcad",
                    "Blodkorv_RotaryCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "blodkorv_c",
                DisplayName = "Blodkorv (Type B Loadout)",
                Role = "Aerospace Bomber",
                RelativeModelPath = "Aerospace/Bombers/Blodkorv/Blodkorv_C.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 16.875,
                HullLengthMeters = 16.875,
                RawLduLength = 900,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(14.659, 3.15, 16.875),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale aerospace bomber imported from Aerospace/Bombers/Blodkorv at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha & Partisan AA Vehicle). Measures 16.875 m L x 14.659 m W x 3.15 m H. Preserves 7 modular submodel(s). Substitutes 3039.dat for printed slopes 3039pip1.dat and 3039prdr.dat.",
                Submodels =
                [
                    "Blodkorv_Hardpoint_TypeB.tdcad",
                    "Blodkorv_Wing_Right.tdcad",
                    "Blodkorv_Wing_Left.tdcad",
                    "Blodkorv_Body.tdcad",
                    "Blodkorv_Cobra.tdcad",
                    "Blodkorv_Hardpoint_Basic.tdcad",
                    "Blodkorv_RotaryCannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "blodkorv_d",
                DisplayName = "Blodkorv (Type C Loadout)",
                Role = "Aerospace Bomber",
                RelativeModelPath = "Aerospace/Bombers/Blodkorv/Blodkorv_D.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 16.875,
                HullLengthMeters = 16.875,
                RawLduLength = 900,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(14.659, 3.15, 16.875),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale aerospace bomber imported from Aerospace/Bombers/Blodkorv at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha & Partisan AA Vehicle). Measures 16.875 m L x 14.659 m W x 3.15 m H. Preserves 7 modular submodel(s). Substitutes 3039.dat for printed slopes 3039pip1.dat and 3039prdr.dat.",
                Submodels =
                [
                    "Blodkorv_Wing_Right.tdcad",
                    "Blodkorv_Hardpoint_TypeC.tdcad",
                    "Blodkorv_Wing_Left.tdcad",
                    "Blodkorv_Body.tdcad",
                    "Blodkorv_RotaryCannon.tdcad",
                    "Blodkorv_Splatter.tdcad",
                    "Blodkorv_Hardpoint_Basic.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "hammerhead_frigate",
                DisplayName = "Hammerhead Class Frigate",
                Role = "Frigate",
                RelativeModelPath = "Starships/Hammerhead Class Frigate/Hammerhead Class Frigate.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 476.9,
                HullLengthMeters = 476.9,
                RawLduLength = 960,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(44.111, 25.009, 96),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD). Measures 96 CAD units -> 476.9 m overall length x 219.11 m beam x 124.22 m height. Imported from MPD-formatted LDraw file with inlined submodels.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "sphynx_destroyer",
                DisplayName = "Sphynx Class Destroyer",
                Role = "Destroyer",
                RelativeModelPath = "Starships/Sphynx Class Destroyer/Sphynx Class Destroyer.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 302,
                HullLengthMeters = 302,
                RawLduLength = 608,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(25.6, 16, 60.8),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD). Measures 60.8 CAD units -> 302 m overall length x 127.16 m beam x 79.48 m height. Imported from LDraw model by Ryan Hepler.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "star_destroyer",
                DisplayName = "Imperial Star Destroyer",
                Role = "Star Destroyer",
                RelativeModelPath = "Starships/Star Destroyer/Star Destroyer.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 1624,
                HullLengthMeters = 1624,
                RawLduLength = 327,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(20.628, 16.2, 32.7),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "1/10th Avenger capital-starship scale (10.0000x relative scale in 0.10 CAD space; ~49.6636 m/CAD). Measures 32.7 CAD units -> 1624 m overall length x 1024.46 m beam x 804.55 m height. Imported from LEGO Star Wars MPD (4492) with inlined submodels.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "republic_attack_cruiser",
                DisplayName = "Republic Attack Cruiser",
                Role = "Attack Cruiser",
                RelativeModelPath = "Starships/Republic Attack Cruiser/Republic Attack Cruiser.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 1291,
                HullLengthMeters = 1291,
                RawLduLength = 260,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(12, 8.2, 26),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "1/10th Avenger capital-starship scale (10.0000x relative scale in 0.10 CAD space; ~49.6538 m/CAD). Measures 26 CAD units -> 1291 m overall length x 595.85 m beam x 407.16 m height. Imported from LEGO Star Wars MPD (30053) with inlined submodels.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "iron_hand_flagship",
                DisplayName = "Iron Hand Flagship",
                Role = "Flagship",
                RelativeModelPath = "Starships/Iron Hand Flagship/IronHand.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 1069.9,
                HullLengthMeters = 1069.9,
                RawLduLength = 2154,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(38.4, 35.6, 215.4),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn WIP). Measures 215.4 CAD units -> 1069.9 m overall length x 190.74 m beam x 176.83 m height. WIP militarized flagship variant sharing the same base hull as Methuselah Class Colony Ship (methuselah_colony_ship), plus two unmounted WIP HydraCannon submodels (IronHand_HydraCannon_Base.tdcad, IronHand_HydraCannon_Barrel.tdcad). Substitutes 3037.dat for 3037(1).DAT.",
                Submodels =
                [
                    "IronHand_Hull_Front_Bottom.tdcad",
                    "IronHand_Hull_Back_Bottom.tdcad",
                    "IronHand_Hull_Front_Side.tdcad",
                    "IronHand_Hull_Center.tdcad",
                    "IronHand_Hull_Back_Side.tdcad",
                    "IronHand_Hull_Front_Top.tdcad",
                    "IronHand_Hull_Back_Top.tdcad",
                    "IronHand_HydraCannon_Base.tdcad",
                    "IronHand_HydraCannon_Barrel.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "methuselah_colony_ship",
                DisplayName = "Methuselah Class Colony Ship",
                Role = "Colony Ship",
                RelativeModelPath = "Starships/Methuselah Class Colony Ship/Methuselah.tdcad",
                ScaleClass = ModelScaleClass.CapitalStarship,
                CanonicalLengthMeters = 1069.9,
                HullLengthMeters = 1069.9,
                RawLduLength = 2154,
                CadImportScale = 0.10,
                CadDimensions = new ModelDimensions3D(38.4, 35.6, 215.4),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Same capital-starship scale as Avenger Class Battlecruiser (1.0000x relative scale in 0.10 CAD space; ~4.9672 m/CAD; Justin Rahn WIP). Measures 215.4 CAD units -> 1069.9 m overall length x 190.74 m beam x 176.83 m height. Long-range generational colony ship sharing its base hull geometry with the WIP militarized Iron Hand Flagship (iron_hand_flagship). Preserves 7 modular submodel(s). Substitutes 3037.dat for 3037(1).DAT.",
                Submodels =
                [
                    "Methuselah_Hull_Front_Bottom.tdcad",
                    "Methuselah_Hull_Back_Bottom.tdcad",
                    "Methuselah_Hull_Front_Side.tdcad",
                    "Methuselah_Hull_Center.tdcad",
                    "Methuselah_Hull_Back_Side.tdcad",
                    "Methuselah_Hull_Front_Top.tdcad",
                    "Methuselah_Hull_Back_Top.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "skadi_vtol",
                DisplayName = "Skadi Swift Attack VTOL (MWDA)",
                Role = "Attack VTOL",
                RelativeModelPath = "Vehicles/VTOL/Skadi_VTOL/Skadi.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.125,
                HullLengthMeters = 10.125,
                RawLduLength = 540,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(11.614, 3.304, 10.125),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw VTOL aircraft imported from Vehicles/VTOL/Skadi_VTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Inlines custom chassis part 45705skadi.dat and preserves 1 modular submodel (Mechwarrior.tdcad). Measures 10.125 m L x 11.614 m W x 3.304 m H.",
                Submodels =
                [
                    "Mechwarrior.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "sprint_vtol",
                DisplayName = "Sprint Scout Helicopter (MWDA)",
                Role = "Scout Helicopter / VTOL",
                RelativeModelPath = "Vehicles/VTOL/Sprint/Sprint.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.732,
                HullLengthMeters = 12.732,
                RawLduLength = 679.04,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(12.375, 4.875, 12.732),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LDraw VTOL scout helicopter imported from Vehicles/VTOL/Sprint at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Substitutes 41862.dat for 41862a.dat, inlines numbered parts (41862, 43708, 43710, 43711), and preserves 1 modular submodel (MechwarriorZ.tdcad). Measures 12.732 m L x 12.375 m W x 4.875 m H.",
                Submodels =
                [
                    "MechwarriorZ.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "blackbird_lmvtol",
                DisplayName = "Blackbird Recon VTOL",
                Role = "Light Monitoring / Recon VTOL",
                RelativeModelPath = "Vehicles/VTOL/Blackbird-class_LMVTOL/Blackbird.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.562,
                HullLengthMeters = 9.562,
                RawLduLength = 509.97,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.875, 3.638, 9.562),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Blackbird-class_LMVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 9.562 m L x 7.875 m W x 3.638 m H. Preserves 4 modular submodel(s).",
                Submodels =
                [
                    "Blackbird_Camera.tdcad",
                    "Blackbird_Body.tdcad",
                    "Blackbird_Door.tdcad",
                    "Blackbird_Rotor.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "devlek_hbvtol",
                DisplayName = "Devlek Heavy Bomber VTOL",
                Role = "Heavy Bomber VTOL",
                RelativeModelPath = "Vehicles/VTOL/Devlek-class_HBVTOL/Devlek.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.706,
                HullLengthMeters = 10.706,
                RawLduLength = 570.99,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(9, 2.475, 10.706),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Devlek-class_HBVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 10.706 m L x 9 m W x 2.475 m H. Preserves 5 modular submodel(s).",
                Submodels =
                [
                    "Devlek_Engine_C.tdcad",
                    "Devlek_Hardpoint.tdcad",
                    "Devlek_Engine_B.tdcad",
                    "Devlek_Body.tdcad",
                    "Devlek_Engine_A.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "lightning_lavtol",
                DisplayName = "Lightning Attack VTOL",
                Role = "Light Attack VTOL",
                RelativeModelPath = "Vehicles/VTOL/Lightning_LAVTOL/Lightning.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 14.179,
                HullLengthMeters = 14.179,
                RawLduLength = 756.21,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.894, 3.131, 14.179),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Lightning_LAVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 14.179 m L x 6.894 m W x 3.131 m H. Preserves 7 modular submodel(s).",
                Submodels =
                [
                    "Lightning_Missile.tdcad",
                    "Lightning_LandingGear.tdcad",
                    "Lightning_ChinGun.tdcad",
                    "Lightning_Wing_Right.tdcad",
                    "Lightning_Wing_Left.tdcad",
                    "Lightning_Body.tdcad",
                    "Lightning_Rotor.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "lightning_lavtol_alarm",
                DisplayName = "Lightning Attack VTOL (ALARM Loadout)",
                Role = "Light Attack VTOL",
                RelativeModelPath = "Vehicles/VTOL/Lightning_LAVTOL/Lightning_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 14.179,
                HullLengthMeters = 14.179,
                RawLduLength = 756.21,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.894, 3.131, 14.179),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Lightning_LAVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 14.179 m L x 6.894 m W x 3.131 m H. Preserves 7 modular submodel(s). Equipped with ALARM anti-radiation missiles.",
                Submodels =
                [
                    "Lightning_LandingGear.tdcad",
                    "Lightning_ChinGun.tdcad",
                    "Lightning_ALARM.tdcad",
                    "Lightning_Wing_Right.tdcad",
                    "Lightning_Wing_Left.tdcad",
                    "Lightning_Body.tdcad",
                    "Lightning_Rotor.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "lightning_mk2_lavtol",
                DisplayName = "Lightning Mk II Attack VTOL",
                Role = "Light Attack VTOL",
                RelativeModelPath = "Vehicles/VTOL/Lightning_MkII_LAVTOL/LightningMkII.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 14.512,
                HullLengthMeters = 14.512,
                RawLduLength = 773.97,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.664, 2.831, 14.512),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Lightning_MkII_LAVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 14.512 m L x 6.664 m W x 2.831 m H. Preserves 6 modular submodel(s). Skips two Unknown placeholder lines in LightningMkII_Body.ldr.",
                Submodels =
                [
                    "LightningMkII_Hound.tdcad",
                    "LightningMkII_LandingGear.tdcad",
                    "LightningMkII_Gun.tdcad",
                    "LightningMkII_Wing_Left.tdcad",
                    "LightningMkII_Wing_Right.tdcad",
                    "LightningMkII_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "lightning_mk2_lavtol_alarm",
                DisplayName = "Lightning Mk II Attack VTOL (ALARM Loadout)",
                Role = "Light Attack VTOL",
                RelativeModelPath = "Vehicles/VTOL/Lightning_MkII_LAVTOL/LightningMkII_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 14.512,
                HullLengthMeters = 14.512,
                RawLduLength = 773.97,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.658, 2.831, 14.512),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Lightning_MkII_LAVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 14.512 m L x 6.658 m W x 2.831 m H. Preserves 6 modular submodel(s). Equipped with ALARM anti-radiation missiles. Skips two Unknown placeholder lines in LightningMkII_Body.ldr.",
                Submodels =
                [
                    "LightningMkII_LandingGear.tdcad",
                    "LightningMkII_Gun.tdcad",
                    "LightningMkII_Wing_Left.tdcad",
                    "LightningMkII_Wing_Right.tdcad",
                    "LightningMkII_ALARM.tdcad",
                    "LightningMkII_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "lightning_mk3_lavtol",
                DisplayName = "Lightning Mk III Attack VTOL",
                Role = "Light Attack VTOL",
                RelativeModelPath = "Vehicles/VTOL/Lightning_MkIII_LAVTOL/LightningMkIII.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 14.138,
                HullLengthMeters = 14.138,
                RawLduLength = 754.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.672, 3.022, 14.138),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Lightning_MkIII_LAVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 14.138 m L x 6.672 m W x 3.022 m H. Preserves 5 modular submodel(s).",
                Submodels =
                [
                    "LightningMkIII_Hound.tdcad",
                    "LightningMkIII_Gun.tdcad",
                    "LightningMkIII_Wing_Right.tdcad",
                    "LightningMkIII_Wing_Left.tdcad",
                    "LightningMkIII_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "lightning_mk3_lavtol_landed",
                DisplayName = "Lightning Mk III Attack VTOL (Landed)",
                Role = "Light Attack VTOL",
                RelativeModelPath = "Vehicles/VTOL/Lightning_MkIII_LAVTOL/LightningMkIII_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 14.138,
                HullLengthMeters = 14.138,
                RawLduLength = 754.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.301, 3.281, 14.138),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Lightning_MkIII_LAVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 14.138 m L x 6.301 m W x 3.281 m H. Preserves 5 modular submodel(s). Landed configuration with deployed landing gear.",
                Submodels =
                [
                    "LightningMkIII_LandingGear.tdcad",
                    "LightningMkIII_Gun.tdcad",
                    "LightningMkIII_Wing_Right.tdcad",
                    "LightningMkIII_Wing_Left.tdcad",
                    "LightningMkIII_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "mi889_arals_hmvtol",
                DisplayName = "Mi-889 Arals Transport Helicopter",
                Role = "Heavy Multi-Role VTOL Transport",
                RelativeModelPath = "Vehicles/VTOL/Mi-889_Arals_HMVTOL/Mi889.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 17.7,
                HullLengthMeters = 17.7,
                RawLduLength = 944,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(9.358, 5.906, 17.7),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Mi-889_Arals_HMVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 17.7 m L x 9.358 m W x 5.906 m H. Preserves 6 modular submodel(s). Substitutes 3020.dat for 3020A.DAT; skips missing legacy unofficial part X783.DAT.",
                Submodels =
                [
                    "Mi889_Body_Front.tdcad",
                    "Mi889_Body_Door.tdcad",
                    "Mi889_Body_Back.tdcad",
                    "Mi889_Body_Middle.tdcad",
                    "Mi889_Alkali.tdcad",
                    "Mi889_Body_Wing.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "peregrine_savtol",
                DisplayName = "Peregrine Strike VTOL (Systems VTOL)",
                Role = "Strike / Attack VTOL",
                RelativeModelPath = "Vehicles/VTOL/Peregrine-class_SAVTOL/Peregrine.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.375,
                HullLengthMeters = 9.375,
                RawLduLength = 500,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.412, 2.94, 9.375),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Peregrine-class_SAVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 9.375 m L x 6.412 m W x 2.94 m H. Preserves 6 modular submodel(s). Skips missing legacy unofficial part x462.dat.",
                Submodels =
                [
                    "Peregrine_Engine.tdcad",
                    "Peregrine_WeaponPod_Left.tdcad",
                    "Peregrine_WeaponPod_Right.tdcad",
                    "Peregrine_Hull.tdcad",
                    "Peregrine_Roof_B.tdcad",
                    "Peregrine_Roof_A.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "peregrine_savtol_landed",
                DisplayName = "Peregrine Strike VTOL (Systems VTOL, Landed)",
                Role = "Strike / Attack VTOL",
                RelativeModelPath = "Vehicles/VTOL/Peregrine-class_SAVTOL/Peregrine_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.375,
                HullLengthMeters = 9.375,
                RawLduLength = 500,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.431, 4.456, 9.375),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Peregrine-class_SAVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 9.375 m L x 6.431 m W x 4.456 m H. Preserves 8 modular submodel(s). Landed configuration with deployed landing gear. Skips missing legacy unofficial part x462.dat.",
                Submodels =
                [
                    "Peregrine_LandingGear_Front.tdcad",
                    "Peregrine_LandingGear_Rear.tdcad",
                    "Peregrine_Engine.tdcad",
                    "Peregrine_WeaponPod_Left.tdcad",
                    "Peregrine_WeaponPod_Right.tdcad",
                    "Peregrine_Hull.tdcad",
                    "Peregrine_Roof_B.tdcad",
                    "Peregrine_Roof_A.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "skycrane_hlvtol",
                DisplayName = "Skycrane Heavy Lift VTOL",
                Role = "Heavy Lift / Modular Utility VTOL",
                RelativeModelPath = "Vehicles/VTOL/Skycrane_HLVTOL/Skycrane.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 26.7,
                HullLengthMeters = 26.7,
                RawLduLength = 1424,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(13.519, 6.3, 26.7),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Skycrane_HLVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 26.7 m L x 13.519 m W x 6.3 m H. Preserves 8 modular submodel(s). Airframe with midship cargo support frame.",
                Submodels =
                [
                    "Skycrane_Cockpit.tdcad",
                    "Skycrane_Engine.tdcad",
                    "Skycrane_Rear.tdcad",
                    "Skycrane_MidSupport.tdcad",
                    "Skycrane_Engine_Propeller.tdcad",
                    "Skycrane_MidSupport_top.tdcad",
                    "Skycrane_MidSupport_bottom.tdcad",
                    "Skycrane_column.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "skycrane_hlvtol_landed",
                DisplayName = "Skycrane Heavy Lift VTOL (Landed)",
                Role = "Heavy Lift / Modular Utility VTOL",
                RelativeModelPath = "Vehicles/VTOL/Skycrane_HLVTOL/Skycrane_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 26.7,
                HullLengthMeters = 26.7,
                RawLduLength = 1424,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(13.5, 6.394, 26.7),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Skycrane_HLVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 26.7 m L x 13.5 m W x 6.394 m H. Preserves 9 modular submodel(s). Landed configuration with deployed landing gear.",
                Submodels =
                [
                    "Skycrane_landinggear.tdcad",
                    "Skycrane_Engine.tdcad",
                    "Skycrane_Cockpit.tdcad",
                    "Skycrane_Rear.tdcad",
                    "Skycrane_MidSupport.tdcad",
                    "Skycrane_Engine_Propeller.tdcad",
                    "Skycrane_MidSupport_top.tdcad",
                    "Skycrane_MidSupport_bottom.tdcad",
                    "Skycrane_column.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "skycrane_hlvtol_medevac",
                DisplayName = "Skycrane Heavy Lift VTOL (MedEvac Pod)",
                Role = "Heavy Lift Medical Evacuation VTOL",
                RelativeModelPath = "Vehicles/VTOL/Skycrane_HLVTOL/Skycrane_C.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 26.7,
                HullLengthMeters = 26.7,
                RawLduLength = 1424,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(13.519, 6.675, 26.7),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Skycrane_HLVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 26.7 m L x 13.519 m W x 6.675 m H. Preserves 12 modular submodel(s). Equipped with modular MedEvac ambulance pod.",
                Submodels =
                [
                    "Skycrane_Mid_MedEvac.tdcad",
                    "Skycrane_Cockpit.tdcad",
                    "Skycrane_Engine.tdcad",
                    "Skycrane_Rear.tdcad",
                    "Skycrane_Mid_MedEvac_Hull.tdcad",
                    "Skycrane_MidSupport.tdcad",
                    "Skycrane_Engine_Propeller.tdcad",
                    "Skycrane_Mid_MedEvac_Bed.tdcad",
                    "Skycrane_Mid_MedEvac_Door.tdcad",
                    "Skycrane_MidSupport_top.tdcad",
                    "Skycrane_MidSupport_bottom.tdcad",
                    "Skycrane_column.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "skycrane_hlvtol_troopdrop",
                DisplayName = "Skycrane Heavy Lift VTOL (Troop Drop Pod)",
                Role = "Heavy Lift Troop Transport VTOL",
                RelativeModelPath = "Vehicles/VTOL/Skycrane_HLVTOL/Skycrane_D.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 26.7,
                HullLengthMeters = 26.7,
                RawLduLength = 1424,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(13.519, 7.875, 26.7),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Skycrane_HLVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 26.7 m L x 13.519 m W x 7.875 m H. Preserves 11 modular submodel(s). Equipped with modular troop drop pod.",
                Submodels =
                [
                    "Skycrane_Mid_TroopDrop.tdcad",
                    "Skycrane_Cockpit.tdcad",
                    "Skycrane_Engine.tdcad",
                    "Skycrane_Rear.tdcad",
                    "Skycrane_Mid_TroopDrop_Hull.tdcad",
                    "Skycrane_MidSupport.tdcad",
                    "Skycrane_Engine_Propeller.tdcad",
                    "Skycrane_Mid_TroopDrop_PODS.tdcad",
                    "Skycrane_MidSupport_top.tdcad",
                    "Skycrane_MidSupport_bottom.tdcad",
                    "Skycrane_column.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "skycrane_hlvtol_gunship",
                DisplayName = "Skycrane Heavy Lift VTOL (Gunship Pod)",
                Role = "Heavy Gunship VTOL",
                RelativeModelPath = "Vehicles/VTOL/Skycrane_HLVTOL/Skycrane_E.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 26.7,
                HullLengthMeters = 26.7,
                RawLduLength = 1424,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(13.519, 7.125, 26.7),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Skycrane_HLVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 26.7 m L x 13.519 m W x 7.125 m H. Preserves 15 modular submodel(s). Equipped with modular heavy gunship weapons pod.",
                Submodels =
                [
                    "Skycrane_Mid_gunship.tdcad",
                    "Skycrane_Cockpit.tdcad",
                    "Skycrane_Engine.tdcad",
                    "Skycrane_Rear.tdcad",
                    "Skycrane_Mid_Gunship_Hull.tdcad",
                    "Skycrane_MidSupport.tdcad",
                    "Skycrane_Engine_Propeller.tdcad",
                    "Skycrane_Mid_Gunship_mountC.tdcad",
                    "Skycrane_Mid_gunship_mountB.tdcad",
                    "Skycrane_Mid_gunship_mountA.tdcad",
                    "Skycrane_MidSupport_top.tdcad",
                    "Skycrane_MidSupport_bottom.tdcad",
                    "Skycrane_Mid_gunship_gunB.tdcad",
                    "Skycrane_Mid_gunship_gunA.tdcad",
                    "Skycrane_column.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "skycrane_mk2_hlvtol",
                DisplayName = "Skycrane Mk II Heavy Lift VTOL",
                Role = "Heavy Lift / Modular Utility VTOL",
                RelativeModelPath = "Vehicles/VTOL/Skycrane_MkII_HLVTOL/SkycraneMkII.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 24.75,
                HullLengthMeters = 24.75,
                RawLduLength = 1320,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(10.838, 6.194, 24.75),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Skycrane_MkII_HLVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 24.75 m L x 10.838 m W x 6.194 m H. Preserves 7 modular submodel(s).",
                Submodels =
                [
                    "SkycraneMkII_Cockpit.tdcad",
                    "SkycraneMkII_Landinggear_A.tdcad",
                    "SkycraneMkII_Rear.tdcad",
                    "SkycraneMkII_Tail.tdcad",
                    "SkycraneMkII_Mid_Top.tdcad",
                    "SkycraneMkII_Mid_Bottom.tdcad",
                    "SkycraneMkII_Engine.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "skycrane_mk2_hlvtol_landed",
                DisplayName = "Skycrane Mk II Heavy Lift VTOL (Landed)",
                Role = "Heavy Lift / Modular Utility VTOL",
                RelativeModelPath = "Vehicles/VTOL/Skycrane_MkII_HLVTOL/SkycraneMkII_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 25.431,
                HullLengthMeters = 25.431,
                RawLduLength = 1356.32,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(10.8, 6.544, 25.431),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Skycrane_MkII_HLVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 25.431 m L x 10.8 m W x 6.544 m H. Preserves 7 modular submodel(s). Landed configuration with extended heavy landing gear.",
                Submodels =
                [
                    "SkycraneMkII_Cockpit.tdcad",
                    "SkycraneMkII_Landinggear_B.tdcad",
                    "SkycraneMkII_Rear.tdcad",
                    "SkycraneMkII_Tail.tdcad",
                    "SkycraneMkII_Mid_Top.tdcad",
                    "SkycraneMkII_Mid_Bottom.tdcad",
                    "SkycraneMkII_Engine.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "skycrane_mk2_hlvtol_medevac",
                DisplayName = "Skycrane Mk II Heavy Lift VTOL (MedEvac Pod)",
                Role = "Heavy Lift Medical Evacuation VTOL",
                RelativeModelPath = "Vehicles/VTOL/Skycrane_MkII_HLVTOL/SkycraneMkII_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 24.75,
                HullLengthMeters = 24.75,
                RawLduLength = 1320,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(10.838, 6.712, 24.75),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Skycrane_MkII_HLVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 24.75 m L x 10.838 m W x 6.712 m H. Preserves 9 modular submodel(s). Equipped with modular MedEvac pod.",
                Submodels =
                [
                    "SkycraneMkII_Cockpit.tdcad",
                    "SkycraneMkII_Landinggear_A.tdcad",
                    "SkycraneMkII_Rear.tdcad",
                    "SkycraneMkII_Tail.tdcad",
                    "SkycraneMkII_Mid_Top.tdcad",
                    "SkycraneMkII_Pod_MedEvac.tdcad",
                    "SkycraneMkII_Mid_Bottom.tdcad",
                    "SkycraneMkII_Engine.tdcad",
                    "SkycraneMkII_Pod_MedEvac_Door.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "skycrane_mk2_hlvtol_troop",
                DisplayName = "Skycrane Mk II Heavy Lift VTOL (Troop Pod)",
                Role = "Heavy Lift Troop Transport VTOL",
                RelativeModelPath = "Vehicles/VTOL/Skycrane_MkII_HLVTOL/SkycraneMkII_C.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 24.75,
                HullLengthMeters = 24.75,
                RawLduLength = 1320,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(10.838, 6.712, 24.75),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Skycrane_MkII_HLVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 24.75 m L x 10.838 m W x 6.712 m H. Preserves 9 modular submodel(s). Equipped with modular troop transport pod.",
                Submodels =
                [
                    "SkycraneMkII_Cockpit.tdcad",
                    "SkycraneMkII_Landinggear_A.tdcad",
                    "SkycraneMkII_Rear.tdcad",
                    "SkycraneMkII_Tail.tdcad",
                    "SkycraneMkII_Mid_Top.tdcad",
                    "SkycraneMkII_Pod_Troop.tdcad",
                    "SkycraneMkII_Mid_Bottom.tdcad",
                    "SkycraneMkII_Engine.tdcad",
                    "SkycraneMkII_Pod_Troop_Door.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "skycrane_mk2_hlvtol_cargo",
                DisplayName = "Skycrane Mk II Heavy Lift VTOL (Cargo Pod)",
                Role = "Heavy Lift Cargo VTOL",
                RelativeModelPath = "Vehicles/VTOL/Skycrane_MkII_HLVTOL/SkycraneMkII_D.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 24.75,
                HullLengthMeters = 24.75,
                RawLduLength = 1320,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(10.838, 6.712, 24.75),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Skycrane_MkII_HLVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 24.75 m L x 10.838 m W x 6.712 m H. Preserves 9 modular submodel(s). Equipped with modular external cargo pod.",
                Submodels =
                [
                    "SkycraneMkII_Cockpit.tdcad",
                    "SkycraneMkII_Landinggear_A.tdcad",
                    "SkycraneMkII_Rear.tdcad",
                    "SkycraneMkII_Tail.tdcad",
                    "SkycraneMkII_Mid_Top.tdcad",
                    "SkycraneMkII_Pod_Cargo.tdcad",
                    "SkycraneMkII_Mid_Bottom.tdcad",
                    "SkycraneMkII_Engine.tdcad",
                    "SkycraneMkII_Pod_Cargo_Pod.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "skycrane_mk3_hlvtol",
                DisplayName = "Skycrane Mk III Heavy Lift VTOL",
                Role = "Heavy Lift / Modular Utility VTOL",
                RelativeModelPath = "Vehicles/VTOL/Skycrane_MkIII_HLVTOL/SkycraneMkIII.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 25.162,
                HullLengthMeters = 25.162,
                RawLduLength = 1341.97,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(10.8, 4.131, 25.162),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Skycrane_MkIII_HLVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 25.162 m L x 10.8 m W x 4.131 m H. Preserves 6 modular submodel(s).",
                Submodels =
                [
                    "SkycraneMkIII_Landinggear_A.tdcad",
                    "SkycraneMkIII_Engine.tdcad",
                    "SkycraneMkIII_Back.tdcad",
                    "SkycraneMkIII_Front.tdcad",
                    "SkycraneMkIII_Mid.tdcad",
                    "SkycraneMkIII_Mid_Magnet.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "skycrane_mk3_hlvtol_landed",
                DisplayName = "Skycrane Mk III Heavy Lift VTOL (Landed)",
                Role = "Heavy Lift / Modular Utility VTOL",
                RelativeModelPath = "Vehicles/VTOL/Skycrane_MkIII_HLVTOL/SkycraneMkIII_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 25.994,
                HullLengthMeters = 25.994,
                RawLduLength = 1386.35,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(10.8, 4.481, 25.994),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Skycrane_MkIII_HLVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 25.994 m L x 10.8 m W x 4.481 m H. Preserves 6 modular submodel(s). Landed configuration with heavy landing gear.",
                Submodels =
                [
                    "SkycraneMkIII_Landinggear_B.tdcad",
                    "SkycraneMkIII_Back.tdcad",
                    "SkycraneMkIII_Front.tdcad",
                    "SkycraneMkIII_Engine.tdcad",
                    "SkycraneMkIII_Mid.tdcad",
                    "SkycraneMkIII_Mid_Magnet.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "skyhawk_mmvtol",
                DisplayName = "Skyhawk Medium Multi-Role VTOL",
                Role = "Medium Multi-Role VTOL",
                RelativeModelPath = "Vehicles/VTOL/Skyhawk_MMVTOL/Skyhawk.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 20.438,
                HullLengthMeters = 20.438,
                RawLduLength = 1090.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.775, 5.7, 20.438),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Skyhawk_MMVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 20.438 m L x 5.775 m W x 5.7 m H. Preserves 6 modular submodel(s). Armed roof-mount gun configuration.",
                Submodels =
                [
                    "Skyhawk_Body.tdcad",
                    "Skyhawk_GunMount.tdcad",
                    "Skyhawk_Roof.tdcad",
                    "Skyhawk_Skids.tdcad",
                    "Skyhawk_GunMount_Cannon.tdcad",
                    "Skyhawk_Rotor.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "skyhawk_mmvtol_cargo",
                DisplayName = "Skyhawk Medium Multi-Role VTOL (Cargo Pod)",
                Role = "Medium Transport VTOL",
                RelativeModelPath = "Vehicles/VTOL/Skyhawk_MMVTOL/Skyhawk_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 20.438,
                HullLengthMeters = 20.438,
                RawLduLength = 1090.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.35, 5.7, 20.438),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Skyhawk_MMVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 20.438 m L x 4.35 m W x 5.7 m H. Preserves 5 modular submodel(s). Equipped with underside cargo pod.",
                Submodels =
                [
                    "Skyhawk_Body.tdcad",
                    "Skyhawk_CargoPod.tdcad",
                    "Skyhawk_Roof.tdcad",
                    "Skyhawk_Skids.tdcad",
                    "Skyhawk_Rotor.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "skyhawk_mmvtol_gunship",
                DisplayName = "Skyhawk Medium Multi-Role VTOL (Gunship)",
                Role = "Medium Gunship VTOL",
                RelativeModelPath = "Vehicles/VTOL/Skyhawk_MMVTOL/Skyhawk_C.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 20.438,
                HullLengthMeters = 20.438,
                RawLduLength = 1090.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.15, 6.038, 20.438),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Skyhawk_MMVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 20.438 m L x 6.15 m W x 6.038 m H. Preserves 7 modular submodel(s). Equipped with gunpod and underwing hardpoint.",
                Submodels =
                [
                    "Skyhawk_Hardpoint.tdcad",
                    "Skyhawk_Body.tdcad",
                    "Skyhawk_Gunpod.tdcad",
                    "Skyhawk_Roof.tdcad",
                    "Skyhawk_Spacehound.tdcad",
                    "Skyhawk_Skids.tdcad",
                    "Skyhawk_Rotor.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "skyhawk_mk2_mmvtol",
                DisplayName = "Skyhawk Mk II Medium Multi-Role VTOL",
                Role = "Medium Multi-Role VTOL",
                RelativeModelPath = "Vehicles/VTOL/Skyhawk_MkII_MMVTOL/SkyhawkMkII.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 23.296,
                HullLengthMeters = 23.296,
                RawLduLength = 1242.45,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(17.344, 4.177, 23.296),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Skyhawk_MkII_MMVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 23.296 m L x 17.344 m W x 4.177 m H. Preserves 11 modular submodel(s). Substitutes 3069b.dat for 3069BP30.DAT.",
                Submodels =
                [
                    "SkyhawkMkII_Engine.tdcad",
                    "SkyhawkMkII_LandingGear_Front.tdcad",
                    "SkyhawkMkII_Gun.tdcad",
                    "SkyhawkMkII_LandingGear_Back.tdcad",
                    "SkyhawkMkII_Front.tdcad",
                    "SkyhawkMkII_Middle_A.tdcad",
                    "SkyhawkMkII_Back.tdcad",
                    "SkyhawkMkII_Door_Side.tdcad",
                    "SkyhawkMkII_Wing_Tip.tdcad",
                    "SkyhawkMkII_Wing_Right.tdcad",
                    "SkyhawkMkII_Wing_Left.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "skyhawk_mk2_mmvtol_a",
                DisplayName = "Skyhawk Mk II Medium Multi-Role VTOL (Variant A)",
                Role = "Medium Multi-Role VTOL",
                RelativeModelPath = "Vehicles/VTOL/Skyhawk_MkII_MMVTOL/SkyhawkMkII_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 23.296,
                HullLengthMeters = 23.296,
                RawLduLength = 1242.45,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.463, 6.007, 23.296),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Skyhawk_MkII_MMVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 23.296 m L x 7.463 m W x 6.007 m H. Preserves 11 modular submodel(s). Substitutes 3069b.dat for 3069BP30.DAT.",
                Submodels =
                [
                    "SkyhawkMkII_Door_Side.tdcad",
                    "SkyhawkMkII_LandingGear_Front.tdcad",
                    "SkyhawkMkII_LandingGear_Back.tdcad",
                    "SkyhawkMkII_Gun.tdcad",
                    "SkyhawkMkII_Front.tdcad",
                    "SkyhawkMkII_Middle_A.tdcad",
                    "SkyhawkMkII_Back.tdcad",
                    "SkyhawkMkII_Wing_Right.tdcad",
                    "SkyhawkMkII_Wing_Left.tdcad",
                    "SkyhawkMkII_Wing_Tip.tdcad",
                    "SkyhawkMkII_Engine.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "skyhawk_mk2_mmvtol_cargo",
                DisplayName = "Skyhawk Mk II Medium Multi-Role VTOL (Cargo Pod)",
                Role = "Medium Transport VTOL",
                RelativeModelPath = "Vehicles/VTOL/Skyhawk_MkII_MMVTOL/SkyhawkMkII_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 23.296,
                HullLengthMeters = 23.296,
                RawLduLength = 1242.45,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(17.344, 4.177, 23.296),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Skyhawk_MkII_MMVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 23.296 m L x 17.344 m W x 4.177 m H. Preserves 11 modular submodel(s). Equipped with underside cargo pod. Substitutes 3069b.dat for 3069BP30.DAT.",
                Submodels =
                [
                    "SkyhawkMkII_Engine.tdcad",
                    "SkyhawkMkII_LandingGear_Front.tdcad",
                    "SkyhawkMkII_Gun.tdcad",
                    "SkyhawkMkII_LandingGear_Back.tdcad",
                    "SkyhawkMkII_Pod_Cargo.tdcad",
                    "SkyhawkMkII_Front.tdcad",
                    "SkyhawkMkII_Middle_B.tdcad",
                    "SkyhawkMkII_Back.tdcad",
                    "SkyhawkMkII_Wing_Tip.tdcad",
                    "SkyhawkMkII_Wing_Right.tdcad",
                    "SkyhawkMkII_Wing_Left.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "skyhawk_mk2_mmvtol_gunship",
                DisplayName = "Skyhawk Mk II Medium Multi-Role VTOL (Gunship Pod)",
                Role = "Medium Gunship VTOL",
                RelativeModelPath = "Vehicles/VTOL/Skyhawk_MkII_MMVTOL/SkyhawkMkII_C.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 23.296,
                HullLengthMeters = 23.296,
                RawLduLength = 1242.45,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(17.344, 4.177, 23.296),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Skyhawk_MkII_MMVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 23.296 m L x 17.344 m W x 4.177 m H. Preserves 13 modular submodel(s). Equipped with modular gun pod. Substitutes 3069b.dat for 3069BP30.DAT.",
                Submodels =
                [
                    "SkyhawkMkII_Engine.tdcad",
                    "SkyhawkMkII_LandingGear_Front.tdcad",
                    "SkyhawkMkII_Gun.tdcad",
                    "SkyhawkMkII_LandingGear_Back.tdcad",
                    "SkyhawkMkII_Front.tdcad",
                    "SkyhawkMkII_Pod_Gun.tdcad",
                    "SkyhawkMkII_Middle_B.tdcad",
                    "SkyhawkMkII_Back.tdcad",
                    "SkyhawkMkII_Wing_Tip.tdcad",
                    "SkyhawkMkII_Wing_Right.tdcad",
                    "SkyhawkMkII_Wing_Left.tdcad",
                    "SkyhawkMkII_Pod_Gun_Side.tdcad",
                    "SkyhawkMkII_Rattler.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "werewolf_havtol",
                DisplayName = "Werewolf Heavy Attack VTOL (Type A)",
                Role = "Heavy Attack VTOL",
                RelativeModelPath = "Vehicles/VTOL/Werewolf_HAVTOL/Werewolf.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 19.804,
                HullLengthMeters = 19.804,
                RawLduLength = 1056.21,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(10.076, 3.881, 19.804),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Werewolf_HAVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 19.804 m L x 10.076 m W x 3.881 m H. Preserves 7 modular submodel(s). Type A pylon weapon hardpoint loadout. Substitutes 3039.dat for 3039pip1.dat.",
                Submodels =
                [
                    "Werewolf_LandingGear.tdcad",
                    "Werewolf_Gun.tdcad",
                    "Werewolf_HardPoint_TypeA.tdcad",
                    "Werewolf_Body.tdcad",
                    "Werewolf_Rotor.tdcad",
                    "Werewolf_Hound.tdcad",
                    "Werewolf_HardPoint.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "werewolf_havtol_b",
                DisplayName = "Werewolf Heavy Attack VTOL (Type B)",
                Role = "Heavy Attack VTOL",
                RelativeModelPath = "Vehicles/VTOL/Werewolf_HAVTOL/Werewolf_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 19.804,
                HullLengthMeters = 19.804,
                RawLduLength = 1056.21,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(10.076, 3.881, 19.804),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Werewolf_HAVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 19.804 m L x 10.076 m W x 3.881 m H. Preserves 7 modular submodel(s). Type B pylon weapon hardpoint loadout. Substitutes 3039.dat for 3039pip1.dat.",
                Submodels =
                [
                    "Werewolf_LandingGear.tdcad",
                    "Werewolf_Gun.tdcad",
                    "Werewolf_HardPoint_TypeB.tdcad",
                    "Werewolf_Body.tdcad",
                    "Werewolf_Rotor.tdcad",
                    "Werewolf_HardPoint.tdcad",
                    "Werewolf_ALARM.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "werewolf_mk2_havtol",
                DisplayName = "Werewolf Mk II Heavy Attack VTOL (Type A)",
                Role = "Heavy Attack VTOL",
                RelativeModelPath = "Vehicles/VTOL/Werewolf_MkII_HAVTOL/WerewolfMkII.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 19.388,
                HullLengthMeters = 19.388,
                RawLduLength = 1034.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.625, 3.731, 19.388),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Werewolf_MkII_HAVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 19.388 m L x 5.625 m W x 3.731 m H. Preserves 5 modular submodel(s). Type A weapon hardpoints. Skips missing legacy unofficial part x204.dat.",
                Submodels =
                [
                    "WerewolfMkII_LandingGear.tdcad",
                    "WerewolfMkII_Gun.tdcad",
                    "WerewolfMkII_HardPoint_TypeA.tdcad",
                    "WerewolfMkII_Body.tdcad",
                    "WerewolfMkII_Hound.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "werewolf_mk2_havtol_b",
                DisplayName = "Werewolf Mk II Heavy Attack VTOL (Type B)",
                Role = "Heavy Attack VTOL",
                RelativeModelPath = "Vehicles/VTOL/Werewolf_MkII_HAVTOL/WerewolfMkII_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 19.388,
                HullLengthMeters = 19.388,
                RawLduLength = 1034.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.625, 3.731, 19.388),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Werewolf_MkII_HAVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 19.388 m L x 5.625 m W x 3.731 m H. Preserves 5 modular submodel(s). Type B weapon hardpoints. Skips missing legacy unofficial part x204.dat.",
                Submodels =
                [
                    "WerewolfMkII_LandingGear.tdcad",
                    "WerewolfMkII_Gun.tdcad",
                    "WerewolfMkII_HardPoint_TypeB.tdcad",
                    "WerewolfMkII_Body.tdcad",
                    "WerewolfMkII_ALARM.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "werewolf_mk3_havtol",
                DisplayName = "Werewolf Mk III Heavy Attack VTOL",
                Role = "Heavy Attack VTOL",
                RelativeModelPath = "Vehicles/VTOL/Werewolf_MkIII_HAVTOL/WerewolfMkIII.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 19.012,
                HullLengthMeters = 19.012,
                RawLduLength = 1013.97,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.25, 3.675, 19.012),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Werewolf_MkIII_HAVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 19.012 m L x 5.25 m W x 3.675 m H. Preserves 3 modular submodel(s). Armed with Hound missile pods.",
                Submodels =
                [
                    "WerewolfMkIII_Hound.tdcad",
                    "WerewolfMkIII_Gun.tdcad",
                    "WerewolfMkIII_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "werewolf_mk3_havtol_landed",
                DisplayName = "Werewolf Mk III Heavy Attack VTOL (Landed)",
                Role = "Heavy Attack VTOL",
                RelativeModelPath = "Vehicles/VTOL/Werewolf_MkIII_HAVTOL/WerewolfMkIII_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 19.012,
                HullLengthMeters = 19.012,
                RawLduLength = 1013.97,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.25, 3.881, 19.012),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Werewolf_MkIII_HAVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 19.012 m L x 5.25 m W x 3.881 m H. Preserves 3 modular submodel(s). Landed configuration with deployed landing gear.",
                Submodels =
                [
                    "WerewolfMkIII_LandingGear.tdcad",
                    "WerewolfMkIII_Gun.tdcad",
                    "WerewolfMkIII_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "werewolf_mk3_havtol_alarm",
                DisplayName = "Werewolf Mk III Heavy Attack VTOL (ALARM Loadout)",
                Role = "Heavy Attack VTOL",
                RelativeModelPath = "Vehicles/VTOL/Werewolf_MkIII_HAVTOL/WerewolfMkIII_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 19.012,
                HullLengthMeters = 19.012,
                RawLduLength = 1013.97,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.25, 3.675, 19.012),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale VTOL aircraft (Justin Rahn Systems_VTOL) imported from Vehicles/VTOL/Werewolf_MkIII_HAVTOL at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 19.012 m L x 5.25 m W x 3.675 m H. Preserves 3 modular submodel(s). Armed with ALARM anti-radiation missiles.",
                Submodels =
                [
                    "WerewolfMkIII_Gun.tdcad",
                    "WerewolfMkIII_ALARM.tdcad",
                    "WerewolfMkIII_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "civveh_news_truck",
                DisplayName = "News Truck",
                Role = "Wheeled Broadcast News Truck",
                RelativeModelPath = "Vehicles/Wheeled/CivVeh_News_Truck/Newstruck.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.988,
                HullLengthMeters = 10.988,
                RawLduLength = 586.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.3, 4.519, 10.988),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/CivVeh_News_Truck at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 10.988 m L x 3.3 m W x 4.519 m H. Preserves 6 modular submodel(s).",
                Submodels =
                [
                    "Newstruck_Body.tdcad",
                    "Newstruck_Antenna_A.tdcad",
                    "Newstruck_Light.tdcad",
                    "Newstruck_Antenna_B.tdcad",
                    "Newstruck_Antenna_C.tdcad",
                    "Newstruck_Tire.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "civveh_news_truck_deployed",
                DisplayName = "News Truck (Deployed Antenna)",
                Role = "Wheeled Broadcast News Truck",
                RelativeModelPath = "Vehicles/Wheeled/CivVeh_News_Truck/Newstruck_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.5,
                HullLengthMeters = 10.5,
                RawLduLength = 560,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.3, 8.644, 10.5),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/CivVeh_News_Truck at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 10.5 m L x 3.3 m W x 8.644 m H. Preserves 6 modular submodel(s). Deployed broadcast antenna mast configuration.",
                Submodels =
                [
                    "Newstruck_Body.tdcad",
                    "Newstruck_Antenna_A.tdcad",
                    "Newstruck_Light.tdcad",
                    "Newstruck_Antenna_B.tdcad",
                    "Newstruck_Antenna_C.tdcad",
                    "Newstruck_Tire.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "civveh_toad",
                DisplayName = "Toad Heavy Off-Road Buggy",
                Role = "Wheeled Utility Buggy",
                RelativeModelPath = "Vehicles/Wheeled/CivVeh_Toad/Toad_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 15.825,
                HullLengthMeters = 15.825,
                RawLduLength = 844,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.8, 7.744, 15.825),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/CivVeh_Toad at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 15.825 m L x 7.8 m W x 7.744 m H. Preserves 3 modular submodel(s).",
                Submodels =
                [
                    "Toad_Tire.tdcad",
                    "Toad_Body_Bottom.tdcad",
                    "Toad_Body_Top.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "hett_acv",
                DisplayName = "HETT Armored Command Vehicle",
                Role = "8x8 Wheeled Modular Carrier",
                RelativeModelPath = "Vehicles/Wheeled/HETT_ACV/HETT.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.951,
                HullLengthMeters = 12.951,
                RawLduLength = 690.72,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.5, 4.988, 12.951),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/HETT_ACV at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 12.951 m L x 4.5 m W x 4.988 m H. Preserves 2 modular submodel(s). Base 8x8 heavy tactical truck chassis. Skips missing legacy unofficial part X902.DAT.",
                Submodels =
                [
                    "HETT_Tire.tdcad",
                    "HETT_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "hett_acv_a",
                DisplayName = "HETT Armored Command Vehicle (Variant A)",
                Role = "8x8 Wheeled Modular Carrier",
                RelativeModelPath = "Vehicles/Wheeled/HETT_ACV/HETT_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.985,
                HullLengthMeters = 12.985,
                RawLduLength = 692.53,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.5, 4.988, 12.985),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/HETT_ACV at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 12.985 m L x 4.5 m W x 4.988 m H. Preserves 3 modular submodel(s). Equipped with Module A. Skips missing legacy unofficial part X902.DAT.",
                Submodels =
                [
                    "HETT_Tire.tdcad",
                    "HETT_Module_A.tdcad",
                    "HETT_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "hett_acv_b",
                DisplayName = "HETT Armored Command Vehicle (Variant B)",
                Role = "8x8 Wheeled Modular Carrier",
                RelativeModelPath = "Vehicles/Wheeled/HETT_ACV/HETT_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.951,
                HullLengthMeters = 12.951,
                RawLduLength = 690.72,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.5, 4.988, 12.951),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/HETT_ACV at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 12.951 m L x 4.5 m W x 4.988 m H. Preserves 3 modular submodel(s). Equipped with Module B. Skips missing legacy unofficial part X902.DAT.",
                Submodels =
                [
                    "HETT_Tire.tdcad",
                    "HETT_Body.tdcad",
                    "HETT_Module_B.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "hett_acv_c",
                DisplayName = "HETT Armored Command Vehicle (Variant C)",
                Role = "8x8 Wheeled Modular Carrier",
                RelativeModelPath = "Vehicles/Wheeled/HETT_ACV/HETT_C.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.989,
                HullLengthMeters = 12.989,
                RawLduLength = 692.75,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.5, 5.906, 12.989),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/HETT_ACV at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 12.989 m L x 4.5 m W x 5.906 m H. Preserves 3 modular submodel(s). Equipped with Module C. Skips missing legacy unofficial part X902.DAT.",
                Submodels =
                [
                    "HETT_Tire.tdcad",
                    "HETT_Body.tdcad",
                    "HETT_Module_C.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "hett_acv_d",
                DisplayName = "HETT Armored Command Vehicle (Variant D)",
                Role = "8x8 Wheeled Modular Carrier",
                RelativeModelPath = "Vehicles/Wheeled/HETT_ACV/HETT_D.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.989,
                HullLengthMeters = 12.989,
                RawLduLength = 692.75,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.5, 5.813, 12.989),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/HETT_ACV at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 12.989 m L x 4.5 m W x 5.813 m H. Preserves 3 modular submodel(s). Equipped with Module D. Skips missing legacy unofficial part X902.DAT.",
                Submodels =
                [
                    "HETT_Tire.tdcad",
                    "HETT_Body.tdcad",
                    "HETT_Module_D.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "hett_acv_e",
                DisplayName = "HETT Armored Command Vehicle (Variant E)",
                Role = "8x8 Wheeled Modular Carrier",
                RelativeModelPath = "Vehicles/Wheeled/HETT_ACV/HETT_E.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.951,
                HullLengthMeters = 12.951,
                RawLduLength = 690.72,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.5, 4.988, 12.951),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/HETT_ACV at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 12.951 m L x 4.5 m W x 4.988 m H. Preserves 3 modular submodel(s). Equipped with Module E. Skips missing legacy unofficial part X902.DAT.",
                Submodels =
                [
                    "HETT_Tire.tdcad",
                    "HETT_Body.tdcad",
                    "HETT_Module_E.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "hett_acv_f",
                DisplayName = "HETT Armored Command Vehicle (Variant F)",
                Role = "8x8 Wheeled Modular Carrier",
                RelativeModelPath = "Vehicles/Wheeled/HETT_ACV/HETT_F.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 15.839,
                HullLengthMeters = 15.839,
                RawLduLength = 844.75,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.809, 5.981, 15.839),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/HETT_ACV at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 15.839 m L x 4.809 m W x 5.981 m H. Preserves 5 modular submodel(s). Equipped with crane/arm Module F. Skips missing legacy unofficial part X902.DAT.",
                Submodels =
                [
                    "HETT_Tire.tdcad",
                    "HETT_Body.tdcad",
                    "HETT_Module_F.tdcad",
                    "HETT_Module_F_Body.tdcad",
                    "HETT_Module_F_Arm.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "improvfv_guncart",
                DisplayName = "Improvised Fighting Gun Cart",
                Role = "Wheeled Improvised Weapon Cart",
                RelativeModelPath = "Vehicles/Wheeled/ImprovFV_GunCart/GunCart.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 5.906,
                HullLengthMeters = 5.906,
                RawLduLength = 314.99,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(2.625, 3.075, 5.906),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/ImprovFV_GunCart at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 5.906 m L x 2.625 m W x 3.075 m H. Preserves 3 modular submodel(s).",
                Submodels =
                [
                    "GunCart_Tire.tdcad",
                    "GunCart_Body.tdcad",
                    "GunCart_Gun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "improvfv_guntruck",
                DisplayName = "Improvised Gun Truck",
                Role = "Wheeled Improvised Gun Truck",
                RelativeModelPath = "Vehicles/Wheeled/ImprovFV_GunTruck/GunTruck.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.438,
                HullLengthMeters = 11.438,
                RawLduLength = 610.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.525, 3.094, 11.438),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/ImprovFV_GunTruck at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 11.438 m L x 4.525 m W x 3.094 m H. Preserves 2 modular submodel(s).",
                Submodels =
                [
                    "GunTruck_Tire.tdcad",
                    "GunTruck_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "improvfv_guntruck_aa",
                DisplayName = "Improvised Gun Truck (Anti-Air)",
                Role = "Wheeled Improvised AA Truck",
                RelativeModelPath = "Vehicles/Wheeled/ImprovFV_GunTruck/GunTruck_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.438,
                HullLengthMeters = 11.438,
                RawLduLength = 610.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.525, 4.144, 11.438),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/ImprovFV_GunTruck at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 11.438 m L x 4.525 m W x 4.144 m H. Preserves 3 modular submodel(s). Equipped with pintle twin anti-aircraft turret.",
                Submodels =
                [
                    "GunTruck_Tire.tdcad",
                    "GunTruck_Body.tdcad",
                    "GunTruck_RocketLauncher.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "improvfv_guntruck_rocket",
                DisplayName = "Improvised Gun Truck (Rocket)",
                Role = "Wheeled Improvised Rocket Truck",
                RelativeModelPath = "Vehicles/Wheeled/ImprovFV_GunTruck/GunTruck_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.388,
                HullLengthMeters = 13.388,
                RawLduLength = 714.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.525, 3.994, 13.388),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/ImprovFV_GunTruck at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 13.388 m L x 4.525 m W x 3.994 m H. Preserves 4 modular submodel(s). Equipped with bed-mounted rocket launcher.",
                Submodels =
                [
                    "GunTruck_Tire.tdcad",
                    "GunTruck_Body.tdcad",
                    "GunTruck_AntiAir_Base.tdcad",
                    "GunTruck_AntiAir_Gun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "improvfv_technical_1",
                DisplayName = "Improvised Technical (Type 1)",
                Role = "Wheeled Technical Gun Truck",
                RelativeModelPath = "Vehicles/Wheeled/ImprovFV_Technical/Technical_1.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.012,
                HullLengthMeters = 10.012,
                RawLduLength = 533.97,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.421, 3.244, 10.012),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/ImprovFV_Technical at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 10.012 m L x 4.421 m W x 3.244 m H. Preserves 4 modular submodel(s). Mounted light gun configuration.",
                Submodels =
                [
                    "Technical_Tire.tdcad",
                    "Technical_Body_Talegate.tdcad",
                    "Technical_Body.tdcad",
                    "Technical_RecoRifle.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "improvfv_technical_2",
                DisplayName = "Improvised Technical (Type 2)",
                Role = "Wheeled Technical Gun Truck",
                RelativeModelPath = "Vehicles/Wheeled/ImprovFV_Technical/Technical_2.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.35,
                HullLengthMeters = 10.35,
                RawLduLength = 552,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.421, 3.281, 10.35),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/ImprovFV_Technical at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 10.35 m L x 4.421 m W x 3.281 m H. Preserves 4 modular submodel(s). Mounted heavy machine gun configuration.",
                Submodels =
                [
                    "Technical_Tire.tdcad",
                    "Technical_Body_Talegate.tdcad",
                    "Technical_Body.tdcad",
                    "Technical_MachGun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "improvfv_technical_3",
                DisplayName = "Improvised Technical (Type 3)",
                Role = "Wheeled Technical Recoilless Rifle",
                RelativeModelPath = "Vehicles/Wheeled/ImprovFV_Technical/Technical_3.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.962,
                HullLengthMeters = 8.962,
                RawLduLength = 477.97,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.025, 3.281, 8.962),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/ImprovFV_Technical at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 8.962 m L x 5.025 m W x 3.281 m H. Preserves 4 modular submodel(s). Mounted recoilless rifle configuration.",
                Submodels =
                [
                    "Technical_Tire.tdcad",
                    "Technical_Body_Talegate.tdcad",
                    "Technical_Body.tdcad",
                    "Technical_Gun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "improvfv_van",
                DisplayName = "Improvised Armored Van",
                Role = "Wheeled Improvised Armored Van",
                RelativeModelPath = "Vehicles/Wheeled/ImprovFV_Van/Van.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.25,
                HullLengthMeters = 8.25,
                RawLduLength = 440,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.6, 3.169, 8.25),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/ImprovFV_Van at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 8.25 m L x 3.6 m W x 3.169 m H. Preserves 3 modular submodel(s).",
                Submodels =
                [
                    "Van_Body.tdcad",
                    "Van_Door.tdcad",
                    "Van_Tire.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "marauder_lwt",
                DisplayName = "Marauder Light Wheeled Tank",
                Role = "Wheeled Light Tank",
                RelativeModelPath = "Vehicles/Wheeled/Marauder_LWT/Marauder.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.681,
                HullLengthMeters = 8.681,
                RawLduLength = 462.99,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.05, 3.9, 8.681),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/Marauder_LWT at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 8.681 m L x 4.05 m W x 3.9 m H. Preserves 5 modular submodel(s).",
                Submodels =
                [
                    "Marauder_Tire.tdcad",
                    "Marauder_Body.tdcad",
                    "Marauder_Turret.tdcad",
                    "Marauder_Gun_Secondary.tdcad",
                    "Marauder_Gun_Main.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "peacemaker_joe_mk2_at",
                DisplayName = "Peacemaker Joe Mk II Anti-Tank Artillery",
                Role = "Towed Wheeled Anti-Tank Artillery Tractor",
                RelativeModelPath = "Vehicles/Wheeled/Peacemaker_Joe_MkII_AT/PeacemakerJoeMkII.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 38.85,
                HullLengthMeters = 38.85,
                RawLduLength = 2072,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.862, 5.23, 38.85),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/Peacemaker_Joe_MkII_AT at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 38.85 m L x 4.862 m W x 5.23 m H. Preserves 12 modular submodel(s). Tractor and towed anti-tank cannon trailer. Substitutes 4150.dat for 4150p104.dat; skips missing legacy unofficial part x204.dat.",
                Submodels =
                [
                    "PeacemakerJoeMkII_Trailer_Support_Left.tdcad",
                    "PeacemakerJoeMkII_Trailer_Support_Right.tdcad",
                    "PeacemakerJoeMkII_Trailer_Body.tdcad",
                    "PeacemakerJoeMkII_Trailer_Support_Foot.tdcad",
                    "PeacemakerJoeMkII_Cannon_Support.tdcad",
                    "PeacemakerJoeMkII_Tractor.tdcad",
                    "PeacemakerJoeMkII_Cannon_Base.tdcad",
                    "PeacemakerJoeMkII_Cannon.tdcad",
                    "PeacemakerJoeMkII_AAA.tdcad",
                    "PeacemakerJoeMkII_Tire.tdcad",
                    "PeacemakerJoeMkII_Cannon_Barrel.tdcad",
                    "PeacemakerJoeMkII_AAA_Rattler.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "peacemaker_joe_mk2_at_a",
                DisplayName = "Peacemaker Joe Mk II Anti-Air Artillery",
                Role = "Towed Wheeled Anti-Air Artillery Tractor",
                RelativeModelPath = "Vehicles/Wheeled/Peacemaker_Joe_MkII_AT/PeacemakerJoeMkII_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 39.307,
                HullLengthMeters = 39.307,
                RawLduLength = 2096.37,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(17.594, 23.934, 39.307),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/Peacemaker_Joe_MkII_AT at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 39.307 m L x 17.594 m W x 23.934 m H. Preserves 12 modular submodel(s). Tractor and towed Rattler AAA trailer. Substitutes 4150.dat for 4150p104.dat; skips missing legacy unofficial part x204.dat.",
                Submodels =
                [
                    "PeacemakerJoeMkII_Trailer_Support_Foot.tdcad",
                    "PeacemakerJoeMkII_Trailer_Support_Left.tdcad",
                    "PeacemakerJoeMkII_Trailer_Support_Right.tdcad",
                    "PeacemakerJoeMkII_Trailer_Body.tdcad",
                    "PeacemakerJoeMkII_Tractor.tdcad",
                    "PeacemakerJoeMkII_Cannon_Base.tdcad",
                    "PeacemakerJoeMkII_Cannon.tdcad",
                    "PeacemakerJoeMkII_Cannon_Support.tdcad",
                    "PeacemakerJoeMkII_AAA.tdcad",
                    "PeacemakerJoeMkII_Tire.tdcad",
                    "PeacemakerJoeMkII_Cannon_Barrel.tdcad",
                    "PeacemakerJoeMkII_AAA_Rattler.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "supplier_acv",
                DisplayName = "Supplier Armored Logistics Vehicle",
                Role = "Wheeled Armored Logistics Carrier",
                RelativeModelPath = "Vehicles/Wheeled/Supplier_ACV/Supplier.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 23.625,
                HullLengthMeters = 23.625,
                RawLduLength = 1260,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(9, 5.324, 23.625),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/Supplier_ACV at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 23.625 m L x 9 m W x 5.324 m H. Preserves 5 modular submodel(s).",
                Submodels =
                [
                    "Supplier_Tire.tdcad",
                    "Supplier_Body_Back.tdcad",
                    "Supplier_Body_Middle.tdcad",
                    "Supplier_Body_Front.tdcad",
                    "Supplier_Rack.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "uhett_acv",
                DisplayName = "UHETT Ultra-Heavy Armored Carrier",
                Role = "Wheeled Ultra-Heavy Tactical Carrier",
                RelativeModelPath = "Vehicles/Wheeled/UHETT_ACV/UHETT_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 28.5,
                HullLengthMeters = 28.5,
                RawLduLength = 1520,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.025, 5.213, 28.5),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Ground) imported from Vehicles/Wheeled/UHETT_ACV at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 28.5 m L x 5.025 m W x 5.213 m H. Preserves 7 modular submodel(s). Skips missing legacy unofficial part X902.DAT.",
                Submodels =
                [
                    "UHETT.tdcad",
                    "UHETT_Trailor_A.tdcad",
                    "UHETT_Trailor_A_Door_Bottom.tdcad",
                    "UHETT_Trailor_A_Door_Top.tdcad",
                    "UHETT_Body.tdcad",
                    "UHETT_Tire.tdcad",
                    "UHETT_Trailor_A_Table.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "armadillo_apc",
                DisplayName = "Armadillo APC",
                Role = "Tracked Armored Personnel Carrier",
                RelativeModelPath = "Vehicles/Tracked/Armadillo_APC/Armadillo.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 16.631,
                HullLengthMeters = 16.631,
                RawLduLength = 886.99,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.35, 6.563, 16.631),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Tracked ground vehicle (Justin Rahn Ground) imported from Vehicles/Tracked/Armadillo_APC at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 16.631 m L x 7.35 m W x 6.563 m H. Preserves 10 modular submodel(s).",
                Submodels =
                [
                    "Armadillo_Treads.tdcad",
                    "Armadillo_Door_Rear.tdcad",
                    "Armadillo_Door_Main.tdcad",
                    "Armadillo_Vent_Front.tdcad",
                    "Armadillo_Vent_Rear.tdcad",
                    "Armadillo_Hull.tdcad",
                    "Armadillo_Turret_Main.tdcad",
                    "Armadillo_Turret_SRM.tdcad",
                    "Armadillo_Door_Rear_Top.tdcad",
                    "Armadillo_Door_Main_Top.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "armadillo_mk2_apc",
                DisplayName = "Armadillo Mk II APC",
                Role = "Tracked Armored Personnel Carrier",
                RelativeModelPath = "Vehicles/Tracked/Armadillo_MkII_APC/ArmadilloMkII.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 20.051,
                HullLengthMeters = 20.051,
                RawLduLength = 1069.39,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.355, 7.575, 20.051),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Tracked ground vehicle (Justin Rahn Ground) imported from Vehicles/Tracked/Armadillo_MkII_APC at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 20.051 m L x 7.355 m W x 7.575 m H. Preserves 9 modular submodel(s).",
                Submodels =
                [
                    "ArmadilloMkII_Treads.tdcad",
                    "ArmadilloMkII_Door_Rear.tdcad",
                    "ArmadilloMkII_Door_Main.tdcad",
                    "ArmadilloMkII_Door_Main_Top.tdcad",
                    "ArmadilloMkII_EquipRack.tdcad",
                    "ArmadilloMkII_Hull.tdcad",
                    "ArmadilloMkII_Turret_Main.tdcad",
                    "ArmadilloMkII_Turret_SRM.tdcad",
                    "ArmadilloMkII_Door_Rear_Top.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "armadillo_mk3_apc",
                DisplayName = "Armadillo Mk III APC",
                Role = "Tracked Armored Personnel Carrier",
                RelativeModelPath = "Vehicles/Tracked/Armadillo_MkIII_APC/ArmadilloMkIII.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 20.039,
                HullLengthMeters = 20.039,
                RawLduLength = 1068.75,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.35, 6.562, 20.039),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Tracked ground vehicle (Justin Rahn Ground) imported from Vehicles/Tracked/Armadillo_MkIII_APC at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 20.039 m L x 7.35 m W x 6.562 m H. Preserves 8 modular submodel(s).",
                Submodels =
                [
                    "ArmadilloMkIII_Treads.tdcad",
                    "ArmadilloMkIII_Door_Side.tdcad",
                    "ArmadilloMkIII_EquipRack.tdcad",
                    "ArmadilloMkIII_Chassis.tdcad",
                    "ArmadilloMkIII_Door_Side_Top.tdcad",
                    "ArmadilloMkIII_Turret.tdcad",
                    "ArmadilloMkIII_Treads_Front.tdcad",
                    "ArmadilloMkIII_Rattler.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "dragon_htt",
                DisplayName = "Dragon Heavy Tracked Tank",
                Role = "Tracked Heavy Tank",
                RelativeModelPath = "Vehicles/Tracked/Dragon_HTT/Dragon.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.975,
                HullLengthMeters = 12.975,
                RawLduLength = 692,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.425, 3.862, 12.975),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Tracked ground vehicle (Justin Rahn Ground) imported from Vehicles/Tracked/Dragon_HTT at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 12.975 m L x 7.425 m W x 3.862 m H. Preserves 6 modular submodel(s).",
                Submodels =
                [
                    "Dragon_Cannon_Primary.tdcad",
                    "Dragon_Treads.tdcad",
                    "Dragon_Chassis.tdcad",
                    "Dragon_Chassis_Door.tdcad",
                    "Dragon_Cannon_Right.tdcad",
                    "Dragon_Cannon_Left.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "leopard_uhtt",
                DisplayName = "Leopard Ultra-Heavy Tracked Tank",
                Role = "Tracked Ultra-Heavy Main Battle Tank",
                RelativeModelPath = "Vehicles/Tracked/Leopard_UHTT/Leopard.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 16.5,
                HullLengthMeters = 16.5,
                RawLduLength = 880,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.425, 8.062, 16.5),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Tracked ground vehicle (Justin Rahn Ground) imported from Vehicles/Tracked/Leopard_UHTT at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 16.5 m L x 7.425 m W x 8.062 m H. Preserves 13 modular submodel(s). Substitutes 4150.dat for 4150P104.DAT.",
                Submodels =
                [
                    "Leopard_Treads_Complete.tdcad",
                    "Leopard_Chassis_Front.tdcad",
                    "Leopard_Chassis_Back.tdcad",
                    "Leopard_Gun_Left.tdcad",
                    "Leopard_Gun_Right.tdcad",
                    "Leopard_Gun_Main.tdcad",
                    "Leopard_Launcher_Right.tdcad",
                    "Leopard_Launcher_Left.tdcad",
                    "Leopard_Turret.tdcad",
                    "Leopard_Treads_Front.tdcad",
                    "Leopard_Rattler.tdcad",
                    "Leopard_Gun_Secondary.tdcad",
                    "Leopard_CommDish.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "puma_mk3_mtt",
                DisplayName = "Puma Mk III Medium Tracked Tank",
                Role = "Tracked Medium Main Battle Tank",
                RelativeModelPath = "Vehicles/Tracked/Puma_MkIII_MTT/PumaMkIII.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 14.851,
                HullLengthMeters = 14.851,
                RawLduLength = 792.05,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.7, 8.362, 14.851),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Tracked ground vehicle (Justin Rahn Ground) imported from Vehicles/Tracked/Puma_MkIII_MTT at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 14.851 m L x 5.7 m W x 8.362 m H. Preserves 13 modular submodel(s).",
                Submodels =
                [
                    "PumaMkIII_Treads.tdcad",
                    "PumaMkIII_Armor_Front.tdcad",
                    "PumaMkIII_Armor_Back_Right.tdcad",
                    "PumaMkIII_Armor_Back_Left.tdcad",
                    "PumaMkIII_Chassis.tdcad",
                    "PumaMkIII_Armor_Side.tdcad",
                    "PumaMkIII_Launcher.tdcad",
                    "PumaMkIII_Gun_Main.tdcad",
                    "PumaMkIII_Turret.tdcad",
                    "PumaMkIII_Treads_Front.tdcad",
                    "PumaMkIII_Rattler.tdcad",
                    "PumaMkIII_Gun_Secondary.tdcad",
                    "PumaMkIII_Dish.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "striker_lrm",
                DisplayName = "Striker Tracked LRM Carrier",
                Role = "Tracked LRM Missile Tank",
                RelativeModelPath = "Vehicles/Tracked/Striker_LRM/Striker.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.675,
                HullLengthMeters = 12.675,
                RawLduLength = 676,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.763, 5.625, 12.675),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Tracked ground vehicle (Justin Rahn Ground) imported from Vehicles/Tracked/Striker_LRM at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 12.675 m L x 4.763 m W x 5.625 m H. Preserves 5 modular submodel(s). Substitutes 4150.dat for 4150P104.DAT.",
                Submodels =
                [
                    "Striker_Treads.tdcad",
                    "Striker_Body.tdcad",
                    "Striker_Launcher.tdcad",
                    "Striker_Launcher_Cover.tdcad",
                    "Striker_Rocket.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "striker_lrm_open",
                DisplayName = "Striker Tracked LRM Carrier (Open Launcher)",
                Role = "Tracked LRM Missile Tank",
                RelativeModelPath = "Vehicles/Tracked/Striker_LRM/Striker_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.949,
                HullLengthMeters = 12.949,
                RawLduLength = 690.61,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.763, 6.742, 12.949),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Tracked ground vehicle (Justin Rahn Ground) imported from Vehicles/Tracked/Striker_LRM at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 12.949 m L x 4.763 m W x 6.742 m H. Preserves 5 modular submodel(s). Open launcher bays ready to fire. Substitutes 4150.dat for 4150P104.DAT.",
                Submodels =
                [
                    "Striker_Treads.tdcad",
                    "Striker_Body.tdcad",
                    "Striker_Launcher.tdcad",
                    "Striker_Launcher_Cover.tdcad",
                    "Striker_Rocket.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "civveh_emissary",
                DisplayName = "Emissary Hover Coach",
                Role = "Hover Civilian Coach / Armored Transport",
                RelativeModelPath = "Vehicles/Hover/CivVeh_Emissary/Emissary.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 14.4,
                HullLengthMeters = 14.4,
                RawLduLength = 768,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.99, 5.07, 14.4),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover ground vehicle (Justin Rahn Ground) imported from Vehicles/Hover/CivVeh_Emissary at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 14.4 m L x 4.99 m W x 5.07 m H. Preserves 3 modular submodel(s).",
                Submodels =
                [
                    "Emissary_Engine.tdcad",
                    "Emissary_Chassis.tdcad",
                    "Emissary_Lights.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "civveh_pursuer",
                DisplayName = "Pursuer Hover Patrol Cruiser",
                Role = "Hover Security Interceptor",
                RelativeModelPath = "Vehicles/Hover/CivVeh_Pursuer/Pursuer.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.012,
                HullLengthMeters = 10.012,
                RawLduLength = 533.97,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.75, 3.144, 10.012),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover ground vehicle (Justin Rahn Ground) imported from Vehicles/Hover/CivVeh_Pursuer at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 10.012 m L x 3.75 m W x 3.144 m H. Preserves 5 modular submodel(s).",
                Submodels =
                [
                    "Pursuer_Side_Right.tdcad",
                    "Pursuer_Engine.tdcad",
                    "Pursuer_Cage.tdcad",
                    "Pursuer_Side_Left.tdcad",
                    "Pursuer_Chassis.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "civveh_savior",
                DisplayName = "Savior Hover Fire Rescue",
                Role = "Hover Heavy Fire Rescue Craft",
                RelativeModelPath = "Vehicles/Hover/CivVeh_Savior/Savior.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.675,
                HullLengthMeters = 12.675,
                RawLduLength = 676,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.24, 4.076, 12.675),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover ground vehicle (Justin Rahn Ground) imported from Vehicles/Hover/CivVeh_Savior at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 12.675 m L x 4.24 m W x 4.076 m H. Preserves 4 modular submodel(s).",
                Submodels =
                [
                    "Savior_Engine.tdcad",
                    "Savior_Front.tdcad",
                    "Savior_Chassis.tdcad",
                    "Savior_Lights.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "civveh_suppresser",
                DisplayName = "Suppresser Hover Riot Control",
                Role = "Hover Riot Control Craft",
                RelativeModelPath = "Vehicles/Hover/CivVeh_Suppresser/Suppresser.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.675,
                HullLengthMeters = 12.675,
                RawLduLength = 676,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.24, 3.715, 12.675),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover ground vehicle (Justin Rahn Ground) imported from Vehicles/Hover/CivVeh_Suppresser at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 12.675 m L x 4.24 m W x 3.715 m H. Preserves 4 modular submodel(s).",
                Submodels =
                [
                    "Suppresser_Engine.tdcad",
                    "Suppresser_Front.tdcad",
                    "Suppresser_Chassis.tdcad",
                    "Suppresser_Nozzle.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "swat_rammer_mk2",
                DisplayName = "SWAT Rammer Mk II Hover Vehicle",
                Role = "Hover Armored Breaching Vehicle",
                RelativeModelPath = "Vehicles/Hover/CivVeh_SWAT_Rammer_Mk.II/SWATrammer.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 7.331,
                HullLengthMeters = 7.331,
                RawLduLength = 390.99,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.15, 3.307, 7.331),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover ground vehicle (Justin Rahn Ground) imported from Vehicles/Hover/CivVeh_SWAT_Rammer_Mk.II at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 7.331 m L x 3.15 m W x 3.307 m H. Preserves 3 modular submodel(s).",
                Submodels =
                [
                    "SWATrammer_Chassis.tdcad",
                    "SWATrammer_Door.tdcad",
                    "SWATrammer_Engine.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "civveh_truck_1001h",
                DisplayName = "Flatbed Hover Truck #1001H",
                Role = "Hover Utility Flatbed Hauler",
                RelativeModelPath = "Vehicles/Hover/CivVeh_Truck_#1001H/T1001H.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 17.362,
                HullLengthMeters = 17.362,
                RawLduLength = 925.97,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.65, 4.388, 17.362),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover ground vehicle (Justin Rahn Ground) imported from Vehicles/Hover/CivVeh_Truck_#1001H at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 17.362 m L x 4.65 m W x 4.388 m H. Preserves 2 modular submodel(s).",
                Submodels =
                [
                    "T1001H_Chassis.tdcad",
                    "T1001H_Engine.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "civveh_truck_1001h_container",
                DisplayName = "Hover Cargo Truck #1001H (Container)",
                Role = "Hover Cargo Container Hauler",
                RelativeModelPath = "Vehicles/Hover/CivVeh_Truck_#1001H/T1001H_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 17.362,
                HullLengthMeters = 17.362,
                RawLduLength = 925.97,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.1, 4.388, 17.362),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover ground vehicle (Justin Rahn Ground) imported from Vehicles/Hover/CivVeh_Truck_#1001H at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 17.362 m L x 5.1 m W x 4.388 m H. Preserves 4 modular submodel(s). Loaded with cargo container module.",
                Submodels =
                [
                    "T1001H_Chassis.tdcad",
                    "T1001H_Container.tdcad",
                    "T1001H_Container_Door.tdcad",
                    "T1001H_Engine.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "civveh_ultramedic",
                DisplayName = "Ultramedic Hover Ambulance",
                Role = "Hover Intensive-Care Ambulance",
                RelativeModelPath = "Vehicles/Hover/CivVeh_Ultramedic/Ultramedic.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.925,
                HullLengthMeters = 8.925,
                RawLduLength = 476,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.24, 3.359, 8.925),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover ground vehicle (Justin Rahn Ground) imported from Vehicles/Hover/CivVeh_Ultramedic at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 8.925 m L x 4.24 m W x 3.359 m H. Preserves 2 modular submodel(s).",
                Submodels =
                [
                    "Ultramedic_Engine.tdcad",
                    "Ultramedic_Chassis.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "florentine_hht",
                DisplayName = "Florentine Heavy Hover Tank",
                Role = "Heavy Hover Tank",
                RelativeModelPath = "Vehicles/Hover/Florentine_HHT/Florentine.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.75,
                HullLengthMeters = 12.75,
                RawLduLength = 680,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.963, 3.697, 12.75),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover ground vehicle (Justin Rahn Ground) imported from Vehicles/Hover/Florentine_HHT at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 12.75 m L x 5.963 m W x 3.697 m H. Preserves 4 modular submodel(s). Substitutes 3020.dat for 3020A.DAT; skips missing legacy unofficial part X596.DAT.",
                Submodels =
                [
                    "Florentine_Engine.tdcad",
                    "Florentine_Body.tdcad",
                    "Florentine_Gun_Main.tdcad",
                    "Florentine_Turret.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "macha_las",
                DisplayName = "Macha Light Hover Assault Skiff",
                Role = "Hover Assault Skiff",
                RelativeModelPath = "Vehicles/Hover/Macha_LAS/Macha.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 7.95,
                HullLengthMeters = 7.95,
                RawLduLength = 424,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.199, 2.794, 7.95),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover ground vehicle (Justin Rahn Ground) imported from Vehicles/Hover/Macha_LAS at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 7.95 m L x 4.199 m W x 2.794 m H. Preserves 2 modular submodel(s).",
                Submodels =
                [
                    "Macha_Body.tdcad",
                    "Macha_Cannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "thunderbolt_poc",
                DisplayName = "Thunderbolt Patrol Hovercraft",
                Role = "Hover Heavy Patrol Craft",
                RelativeModelPath = "Vehicles/Hover/Thunderbolt_PoC/Thunderbolt.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.05,
                HullLengthMeters = 10.05,
                RawLduLength = 536,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.1, 2.7, 10.05),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover ground vehicle (Justin Rahn Ground) imported from Vehicles/Hover/Thunderbolt_PoC at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 10.05 m L x 5.1 m W x 2.7 m H. Preserves 6 modular submodel(s).",
                Submodels =
                [
                    "Thunderbolt_Hull_Side_A.tdcad",
                    "Thunderbolt_Hull_Side_C.tdcad",
                    "Thunderbolt_Hull_Top.tdcad",
                    "Thunderbolt_Cannon_Left.tdcad",
                    "Thunderbolt_Cannon_Right.tdcad",
                    "Thunderbolt_Hull_Side_B.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "wolverine_mk2_lht",
                DisplayName = "Wolverine Mk II Light Hover Tank",
                Role = "Light Hover Tank",
                RelativeModelPath = "Vehicles/Hover/Wolverine_MkII_LHT/WolverineMkII.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.355,
                HullLengthMeters = 8.355,
                RawLduLength = 445.6,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.277, 3.351, 8.355),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover ground vehicle (Justin Rahn Ground) imported from Vehicles/Hover/Wolverine_MkII_LHT at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 8.355 m L x 5.277 m W x 3.351 m H. Preserves 5 modular submodel(s).",
                Submodels =
                [
                    "WolverineMkII_Engine.tdcad",
                    "WolverineMkII_Chassis.tdcad",
                    "WolverineMkIII_Rattler.tdcad",
                    "WolverineMkII_Fin.tdcad",
                    "WolverineMkII_Cannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "condor_htt",
                DisplayName = "Condor Heavy Tracked Tank",
                Role = "Heavy Tracked Tank",
                RelativeModelPath = "Vehicles/Tracked/Condor_HTT/Condor.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 16.496,
                HullLengthMeters = 16.496,
                RawLduLength = 879.79,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.7, 8.925, 16.496),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Tracked ground vehicle (Justin Rahn Retired Models) imported from Vehicles/Tracked/Condor_HTT at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 16.496 m L x 5.7 m W x 8.925 m H. Preserves 13 modular submodel(s). Substitutes 4150.dat for printed dish 4150p104.dat.",
                Submodels =
                [
                    "Condor_FA-Left.tdcad",
                    "Condor_FA-Right.tdcad",
                    "Condor_Chassis.tdcad",
                    "Condor_Armor.tdcad",
                    "Condor_Turret.tdcad",
                    "Condor_Treads.tdcad",
                    "Condor_BA-Left.tdcad",
                    "Condor_BA-Right.tdcad",
                    "Condor_SRM.tdcad",
                    "Condor_Gun.tdcad",
                    "Condor_MachineGun.tdcad",
                    "Condor_RangeFinder.tdcad",
                    "Condor_CommDish.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "condor_mk2_htt",
                DisplayName = "Condor Mk II Heavy Tracked Tank",
                Role = "Heavy Tracked Tank",
                RelativeModelPath = "Vehicles/Tracked/Condor_MkII_HTT/CondorMkII.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 18.325,
                HullLengthMeters = 18.325,
                RawLduLength = 977.33,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.45, 8.812, 18.325),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Tracked ground vehicle (Justin Rahn Retired Models) imported from Vehicles/Tracked/Condor_MkII_HTT at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 18.325 m L x 6.45 m W x 8.812 m H. Preserves 13 modular submodel(s).",
                Submodels =
                [
                    "CondorMkII_Treads_Complete.tdcad",
                    "CondorMkII_Armor_Side.tdcad",
                    "CondorMkII_Armor_Back_Left.tdcad",
                    "CondorMkII_Armor_Back_Right.tdcad",
                    "CondorMkII_Armor_Front_Left.tdcad",
                    "CondorMkII_Armor_Front_Right.tdcad",
                    "CondorMkII_Chassis.tdcad",
                    "CondorMkII_SRM.tdcad",
                    "CondorMkII_Gun_Main.tdcad",
                    "CondorMkII_Turret.tdcad",
                    "CondorMkII_Treads_Front.tdcad",
                    "CondorMkII_Gun_Secondary.tdcad",
                    "CondorMkII_CommDish.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "condor_mk3_htt",
                DisplayName = "Condor Mk III Heavy Tracked Tank",
                Role = "Heavy Tracked Tank",
                RelativeModelPath = "Vehicles/Tracked/Condor_MkIII_HTT/CondorMkIII.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 16.829,
                HullLengthMeters = 16.829,
                RawLduLength = 897.55,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.45, 8.362, 16.829),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Tracked ground vehicle (Justin Rahn Retired Models) imported from Vehicles/Tracked/Condor_MkIII_HTT at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 16.829 m L x 6.45 m W x 8.362 m H. Preserves 15 modular submodel(s).",
                Submodels =
                [
                    "CondorMkIII_Treads_Complete.tdcad",
                    "CondorMkIII_Armor_Side.tdcad",
                    "CondorMkIII_Armor_Back_Left.tdcad",
                    "CondorMkIII_Armor_Back_Right.tdcad",
                    "CondorMkIII_Armor_Front_Left.tdcad",
                    "CondorMkIII_Armor_Front_Right.tdcad",
                    "CondorMkIII_Chassis.tdcad",
                    "CondorMkIII_Gun_Main.tdcad",
                    "CondorMkIII_Launcher_Right.tdcad",
                    "CondorMkIII_Launcher_Left.tdcad",
                    "CondorMkIII_Turret.tdcad",
                    "CondorMkIII_Treads_Front.tdcad",
                    "CondorMkIII_Rattler.tdcad",
                    "CondorMkIII_Gun_Secondary.tdcad",
                    "CondorMkIII_CommDish.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "heavy_carrier_lrm",
                DisplayName = "Heavy LRM Carrier (Open)",
                Role = "Tracked LRM Carrier",
                RelativeModelPath = "Vehicles/Tracked/Heavy_Carrier_LRM/HeavyLRMCarrier.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.521,
                HullLengthMeters = 12.521,
                RawLduLength = 667.79,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.763, 6.498, 12.521),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Tracked ground vehicle (Justin Rahn Retired Models) imported from Vehicles/Tracked/Heavy_Carrier_LRM at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 12.521 m L x 4.763 m W x 6.498 m H. Preserves 5 modular submodel(s). Elevated/open missile launcher ready to fire. Substitutes 4150.dat for printed dish 4150p104.dat.",
                Submodels =
                [
                    "HeavyLRMCarrier_Body.tdcad",
                    "HeavyLRMCarrier_Missiles.tdcad",
                    "HeavyLRMCarrier_MissileDoor.tdcad",
                    "HeavyLRMCarrier_Treads.tdcad",
                    "HeavyLRMCarrier_Antenna.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "heavy_carrier_lrm_closed",
                DisplayName = "Heavy LRM Carrier (Closed)",
                Role = "Tracked LRM Carrier",
                RelativeModelPath = "Vehicles/Tracked/Heavy_Carrier_LRM/HeavyLRMCarrier_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.3,
                HullLengthMeters = 12.3,
                RawLduLength = 656,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.763, 5.4, 12.3),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Tracked ground vehicle (Justin Rahn Retired Models) imported from Vehicles/Tracked/Heavy_Carrier_LRM at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 12.3 m L x 4.763 m W x 5.4 m H. Preserves 5 modular submodel(s). Stowed/closed missile bay. Substitutes 4150.dat for printed dish 4150p104.dat.",
                Submodels =
                [
                    "HeavyLRMCarrier_Body.tdcad",
                    "HeavyLRMCarrier_Missiles.tdcad",
                    "HeavyLRMCarrier_MissileDoor.tdcad",
                    "HeavyLRMCarrier_Treads.tdcad",
                    "HeavyLRMCarrier_Antenna.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "puma_mtt",
                DisplayName = "Puma Medium Tracked Tank",
                Role = "Medium Tracked Tank",
                RelativeModelPath = "Vehicles/Tracked/Puma_MTT/Puma.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.338,
                HullLengthMeters = 12.338,
                RawLduLength = 658.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.95, 7.012, 12.338),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Tracked ground vehicle (Justin Rahn Retired Models) imported from Vehicles/Tracked/Puma_MTT at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 12.338 m L x 4.95 m W x 7.012 m H. Preserves 9 modular submodel(s).",
                Submodels =
                [
                    "Puma_Armor.tdcad",
                    "Puma_Tread.tdcad",
                    "Puma_Body.tdcad",
                    "Puma_SRM.tdcad",
                    "Puma_Turret.tdcad",
                    "Puma_Cannon.tdcad",
                    "Puma_Tread_A.tdcad",
                    "Puma_LRM.tdcad",
                    "Puma_Dish.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "puma_mk2_mtt",
                DisplayName = "Puma Mk II Medium Tracked Tank",
                Role = "Medium Tracked Tank",
                RelativeModelPath = "Vehicles/Tracked/Puma_MkII_MTT/PumaMkII.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.894,
                HullLengthMeters = 13.894,
                RawLduLength = 741.01,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.7, 8.662, 13.894),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Tracked ground vehicle (Justin Rahn Retired Models) imported from Vehicles/Tracked/Puma_MkII_MTT at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 13.894 m L x 5.7 m W x 8.662 m H. Preserves 12 modular submodel(s).",
                Submodels =
                [
                    "PumaMkII_Tread_A.tdcad",
                    "PumaMkII_Armor_Back_Right.tdcad",
                    "PumaMkII_Armor_Back_Left.tdcad",
                    "PumaMkII_Armor_Front.tdcad",
                    "PumaMkII_Chassis.tdcad",
                    "PumaMkII_Armor_Side.tdcad",
                    "PumaMkII_SRM.tdcad",
                    "PumaMkII_Turret.tdcad",
                    "PumaMkII_Cannon.tdcad",
                    "PumaMkII_Tread.tdcad",
                    "PumaMkII_LRM.tdcad",
                    "PumaMkII_Dish.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "medium_carrier_lrm",
                DisplayName = "Medium LRM Carrier (Open)",
                Role = "Wheeled LRM Carrier",
                RelativeModelPath = "Vehicles/Wheeled/Medium_Carrier_LRM/MediumLRMCarrier.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.455,
                HullLengthMeters = 10.455,
                RawLduLength = 557.6,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.013, 7.386, 10.455),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Retired Models) imported from Vehicles/Wheeled/Medium_Carrier_LRM at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 10.455 m L x 4.013 m W x 7.386 m H. Preserves 5 modular submodel(s). Elevated/open missile launcher ready to fire. Substitutes 4150.dat for printed dish 4150p104.dat.",
                Submodels =
                [
                    "MediumLRMCarrier_Tire.tdcad",
                    "MediumLRMCarrier_Body.tdcad",
                    "MediumLRMCarrier_Missiles.tdcad",
                    "MediumLRMCarrier_MissileDoor.tdcad",
                    "MediumLRMCarrier_Panel.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "medium_carrier_lrm_closed",
                DisplayName = "Medium LRM Carrier (Closed)",
                Role = "Wheeled LRM Carrier",
                RelativeModelPath = "Vehicles/Wheeled/Medium_Carrier_LRM/MediumLRMCarrier_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.05,
                HullLengthMeters = 10.05,
                RawLduLength = 536,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.013, 5.438, 10.05),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Retired Models) imported from Vehicles/Wheeled/Medium_Carrier_LRM at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 10.05 m L x 4.013 m W x 5.438 m H. Preserves 5 modular submodel(s). Stowed/closed missile bay. Substitutes 4150.dat for printed dish 4150p104.dat.",
                Submodels =
                [
                    "MediumLRMCarrier_Tire.tdcad",
                    "MediumLRMCarrier_Body.tdcad",
                    "MediumLRMCarrier_Missiles.tdcad",
                    "MediumLRMCarrier_MissileDoor.tdcad",
                    "MediumLRMCarrier_Panel.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "wolf_av",
                DisplayName = "Wolf Wheeled Armored Vehicle",
                Role = "Wheeled Armored Vehicle",
                RelativeModelPath = "Vehicles/Wheeled/Wolf_AV/Wolf.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.038,
                HullLengthMeters = 9.038,
                RawLduLength = 482.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.75, 6.15, 9.038),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Retired Models) imported from Vehicles/Wheeled/Wolf_AV at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 9.038 m L x 3.75 m W x 6.15 m H. Preserves 4 modular submodel(s).",
                Submodels =
                [
                    "Wolf_NeutronCannon.tdcad",
                    "Wolf_Chassis.tdcad",
                    "Wolf_Cannon.tdcad",
                    "Wolf_Turret.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "wolf_mk2_av",
                DisplayName = "Wolf Mk II Wheeled Armored Vehicle",
                Role = "Wheeled Armored Vehicle",
                RelativeModelPath = "Vehicles/Wheeled/Wolf_MkII_AV/WolfMkII.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.225,
                HullLengthMeters = 9.225,
                RawLduLength = 492,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.9, 5.925, 9.225),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled ground vehicle (Justin Rahn Retired Models) imported from Vehicles/Wheeled/Wolf_MkII_AV at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 9.225 m L x 3.9 m W x 5.925 m H. Preserves 4 modular submodel(s). Substitutes 4150.dat for printed dish 4150p104.dat.",
                Submodels =
                [
                    "WolfMkII_CommPod.tdcad",
                    "WolfMkII_Chassis.tdcad",
                    "WolfMkII_Turret.tdcad",
                    "WolfMkII_Cannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "snowspeeder",
                DisplayName = "Snowspeeder",
                Role = "Hover Airspeeder",
                RelativeModelPath = "Vehicles/Hover/Snowspeeder/Snowspeeder.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 5.3,
                HullLengthMeters = 5.3,
                RawLduLength = 1117.81,
                CadImportScale = 0.0047414,
                CadDimensions = new ModelDimensions3D(3.914, 1.617, 5.3),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Scaled UCS T-47 Airspeeder (LEGO 10129, highest-detail Snowspeeder) imported with inlined submodels at 0.0047414 m/LDU to match canonical ~5.3 m T-47 length (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 5.3 m L x 3.914 m W x 1.617 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "aat1_assault_tank",
                DisplayName = "AAT-1 Armored Assault Tank",
                Role = "Hover Assault Tank",
                RelativeModelPath = "Vehicles/Hover/AAT-1 Armored Assault Tank/AAT-1 Armored Assault Tank.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.75,
                HullLengthMeters = 9.75,
                RawLduLength = 185.6,
                CadImportScale = 0.05253233,
                CadDimensions = new ModelDimensions3D(8.405, 6.304, 9.75),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Scaled AAT-1 Armored Assault Tank (LEGO 30052 MINI) imported with inlined submodels at 0.05253233 m/LDU to match canonical ~9.75 m AAT-1 length (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 9.75 m L x 8.405 m W x 6.304 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "landspeeder",
                DisplayName = "Landspeeder",
                Role = "Hover Landspeeder",
                RelativeModelPath = "Vehicles/Hover/Landspeeder/Landspeeder.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 6.375,
                HullLengthMeters = 6.375,
                RawLduLength = 340,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.95, 2.1, 6.375),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover Landspeeder hull (LEGO 7110 X-34) imported from Vehicles/Hover/Landspeeder at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 6.375 m L x 4.95 m W x 2.1 m H (vehicle only, without minifigs).",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "landspeeder_diorama",
                DisplayName = "Landspeeder (With Minifigs)",
                Role = "Hover Landspeeder Diorama",
                RelativeModelPath = "Vehicles/Hover/Landspeeder/Landspeeder_Diorama.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.783,
                HullLengthMeters = 8.783,
                RawLduLength = 468.43,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.95, 2.325, 8.783),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover Landspeeder diorama (LEGO 7110 with Obi-Wan Kenobi & Luke Skywalker minifigs) imported from Vehicles/Hover/Landspeeder at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 8.783 m L x 4.95 m W x 2.325 m H. Preserves 3 modular submodel(s).",
                Submodels =
                [
                    "Landspeeder.tdcad",
                    "Minifig_ObiWanKenobi.tdcad",
                    "Minifig_LukeSkywalker.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "speeder_bike",
                DisplayName = "Speeder Bike",
                Role = "Hover Speeder Bike",
                RelativeModelPath = "Vehicles/Hover/Speeder Bikes/SpeederBike.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 1.5,
                HullLengthMeters = 1.5,
                RawLduLength = 80,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.765, 2.083, 1.5),
                ForwardAxis = "+X",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale 74-Z Hover Speeder Bike (LEGO 7128) imported from Vehicles/Hover/Speeder Bikes at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Oriented along +X (6.765 m overall X-axis bike length x 2.083 m H x 1.5 m Z-axis width; CanonicalLengthMeters aligns to Z-axis bound so RealMetersPerCadUnit == 1.0). Preserves 1 modular submodel(s).",
                Submodels =
                [
                    "SpeederBike_LandingGear.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "speeder_bikes_diorama",
                DisplayName = "Speeder Bikes (Endor Diorama)",
                Role = "Hover Speeder Bike Diorama",
                RelativeModelPath = "Vehicles/Hover/Speeder Bikes/SpeederBikes_Diorama.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.062,
                HullLengthMeters = 8.062,
                RawLduLength = 429.97,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(9.375, 3.3, 8.062),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Endor Speeder Bikes diorama (LEGO 7128 with two 74-Z Speeder Bikes, Endor tree scenery, Luke Skywalker & Scout Troopers) imported from Vehicles/Hover/Speeder Bikes at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 8.062 m L x 9.375 m W x 3.3 m H. Preserves 5 modular submodel(s) with custom Scout Trooper helmet 30369 inlined.",
                Submodels =
                [
                    "Minifig_LukeSkywalker.tdcad",
                    "Minifig_ScoutTrooper.tdcad",
                    "Endor_Scenery.tdcad",
                    "SpeederBike.tdcad",
                    "SpeederBike_LandingGear.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "all_terrain_vehicle",
                DisplayName = "All-Terrain Vehicle",
                Role = "Wheeled Space Rover",
                RelativeModelPath = "Vehicles/Wheeled/All-Terrain Vehicle/All-Terrain Vehicle.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 7.8,
                HullLengthMeters = 7.8,
                RawLduLength = 416,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.75, 6.019, 7.8),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled LEGO Space vehicle (LEGO 6927) imported from Vehicles/Wheeled/All-Terrain Vehicle with inlined submodels at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 7.8 m L x 3.75 m W x 6.019 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "mobile_ground_tracking_station",
                DisplayName = "Mobile Ground Tracking Station",
                Role = "Wheeled Space Radar Vehicle",
                RelativeModelPath = "Vehicles/Wheeled/Mobile Ground Tracking Station/Mobile Ground Tracking Station.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 6.525,
                HullLengthMeters = 6.525,
                RawLduLength = 348,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(2.498, 4.35, 6.525),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled LEGO Space vehicle (LEGO 894) imported from Vehicles/Wheeled/Mobile Ground Tracking Station with inlined submodels at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 6.525 m L x 2.498 m W x 4.35 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "mobile_lab",
                DisplayName = "Mobile Lab",
                Role = "Wheeled Space Laboratory",
                RelativeModelPath = "Vehicles/Wheeled/Mobile Lab/Mobile Lab.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.437,
                HullLengthMeters = 8.437,
                RawLduLength = 449.97,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(2.925, 5.403, 8.437),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled LEGO Space vehicle (LEGO 6901) imported from Vehicles/Wheeled/Mobile Lab with inlined submodels at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 8.437 m L x 2.925 m W x 5.403 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "radar_truck",
                DisplayName = "Radar Truck",
                Role = "Wheeled Space Radar Truck",
                RelativeModelPath = "Vehicles/Wheeled/Radar Truck/Radar Truck.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 3.964,
                HullLengthMeters = 3.964,
                RawLduLength = 211.41,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(1.688, 2.841, 3.964),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled LEGO Space vehicle (LEGO 889) imported from Vehicles/Wheeled/Radar Truck with inlined submodels at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 3.964 m L x 1.688 m W x 2.841 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "shovel_buggy",
                DisplayName = "Shovel Buggy",
                Role = "Wheeled Space Utility Buggy",
                RelativeModelPath = "Vehicles/Wheeled/Shovel Buggy/Shovel Buggy.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 5.288,
                HullLengthMeters = 5.288,
                RawLduLength = 282.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(1.688, 3.3, 5.288),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled LEGO Space vehicle (LEGO 6821) imported from Vehicles/Wheeled/Shovel Buggy with inlined submodels at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 5.288 m L x 1.688 m W x 3.3 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "space_buggy",
                DisplayName = "Space Buggy",
                Role = "Wheeled Space Buggy",
                RelativeModelPath = "Vehicles/Wheeled/Space Buggy/Space Buggy.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 2.513,
                HullLengthMeters = 2.513,
                RawLduLength = 134.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(1.5, 2.85, 2.513),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled LEGO Space vehicle (LEGO 886) imported from Vehicles/Wheeled/Space Buggy with inlined submodels at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 2.513 m L x 1.5 m W x 2.85 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "strata_scooter",
                DisplayName = "Strata Scooter",
                Role = "Wheeled Space Buggy",
                RelativeModelPath = "Vehicles/Wheeled/Strata Scooter/Strata Scooter.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 4.374,
                HullLengthMeters = 4.374,
                RawLduLength = 233.28,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3, 3.088, 4.374),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Wheeled LEGO Space vehicle (LEGO 6827) imported from Vehicles/Wheeled/Strata Scooter with inlined submodels at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 4.374 m L x 3 m W x 3.088 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "hovercraft",
                DisplayName = "Hovercraft",
                Role = "Hover Space Craft",
                RelativeModelPath = "Vehicles/Hover/Hovercraft/Hovercraft.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 7.585,
                HullLengthMeters = 7.585,
                RawLduLength = 404.53,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.25, 3.024, 7.585),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover LEGO Space vehicle (LEGO 6875) imported from Vehicles/Hover/Hovercraft with inlined submodels at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 7.585 m L x 5.25 m W x 3.024 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "rocket_sled",
                DisplayName = "Rocket Sled",
                Role = "Hover Space Sled",
                RelativeModelPath = "Vehicles/Hover/Rocket Sled/Rocket Sled.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 3.281,
                HullLengthMeters = 3.281,
                RawLduLength = 174.99,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(1.5, 3, 3.281),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover LEGO Space vehicle (LEGO 6801) imported from Vehicles/Hover/Rocket Sled with inlined submodels at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 3.281 m L x 1.5 m W x 3 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "space_scooter",
                DisplayName = "Space Scooter",
                Role = "Hover Space Scooter",
                RelativeModelPath = "Vehicles/Hover/Space Scooter/Space Scooter.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 4.275,
                HullLengthMeters = 4.275,
                RawLduLength = 228,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3, 2.25, 4.275),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover LEGO Space vehicle (LEGO 885) imported from Vehicles/Hover/Space Scooter with inlined submodels at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 4.275 m L x 3 m W x 2.25 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "two_man_scooter",
                DisplayName = "Two-Man Scooter",
                Role = "Hover Space Scooter",
                RelativeModelPath = "Vehicles/Hover/Two-Man Scooter/Two-Man Scooter.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 5.7,
                HullLengthMeters = 5.7,
                RawLduLength = 304,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.25, 2.55, 5.7),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Hover LEGO Space vehicle (LEGO 891) imported from Vehicles/Hover/Two-Man Scooter with inlined submodels at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 5.7 m L x 5.25 m W x 2.55 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "alpha1_rocket_base",
                DisplayName = "Alpha-1 Rocket Base",
                Role = "Space Rocket Base",
                RelativeModelPath = "Buildings/Alpha-1 Rocket Base/Alpha-1 Rocket Base.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12,
                HullLengthMeters = 12,
                RawLduLength = 640,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(13.121, 10.275, 12),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LEGO Space building (LEGO 920) imported from Buildings/Alpha-1 Rocket Base with inlined submodels at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha & existing Buildings). Measures 12 m L x 13.121 m W x 10.275 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "beta1_command_base",
                DisplayName = "Beta-1 Command Base",
                Role = "Space Command Base",
                RelativeModelPath = "Buildings/Beta-1 Command Base/Beta-1 Command Base.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.592,
                HullLengthMeters = 12.592,
                RawLduLength = 671.57,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(24.113, 8.817, 12.592),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LEGO Space building (LEGO 6970) imported from Buildings/Beta-1 Command Base with inlined submodels at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha & existing Buildings). Measures 12.592 m L x 24.113 m W x 8.817 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "robot_command_center",
                DisplayName = "Robot Command Center",
                Role = "Space Command Center",
                RelativeModelPath = "Buildings/Robot Command Center/Robot Command Center.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 5.325,
                HullLengthMeters = 5.325,
                RawLduLength = 284,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(9, 11.4, 5.325),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LEGO Space building (LEGO 6951) imported from Buildings/Robot Command Center with inlined submodels at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha & existing Buildings). Measures 5.325 m L x 9 m W x 11.4 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "space_command_center",
                DisplayName = "Space Command Center",
                Role = "Space Command Center",
                RelativeModelPath = "Buildings/Space Command Center/Space Command Center.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.445,
                HullLengthMeters = 12.445,
                RawLduLength = 663.73,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(12, 8.274, 12.445),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale LEGO Space building (LEGO 926) imported from Buildings/Space Command Center with inlined submodels at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha & existing Buildings). Measures 12.445 m L x 12 m W x 8.274 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "heavy_defense_turret",
                DisplayName = "Heavy Defense Turret",
                Role = "Heavy Defensive Turret",
                RelativeModelPath = "Buildings/Heavy_Defense_Turret/HeavyTurret.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 6.581,
                HullLengthMeters = 6.581,
                RawLduLength = 350.99,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.25, 6.9, 6.581),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale modular defense turret building (Justin Rahn Buildings) imported from Buildings/Heavy_Defense_Turret at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha & existing Buildings). Measures 6.581 m L x 5.25 m W x 6.9 m H. Preserves 5 modular submodel(s). Substitutes 4150.dat for printed dish 4150p104.dat.",
                Submodels =
                [
                    "HeavyTurret_Hatch.tdcad",
                    "HeavyTurret_Base.tdcad",
                    "HeavyTurret_Top.tdcad",
                    "HeavyTurret_Gun_Left.tdcad",
                    "HeavyTurret_Gun_Right.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "light_defense_turret",
                DisplayName = "Light Defense Turret",
                Role = "Light Defensive Turret",
                RelativeModelPath = "Buildings/Light_Defense_Turret/LightTurret.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 5.4,
                HullLengthMeters = 5.4,
                RawLduLength = 288,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(3.75, 3.9, 5.4),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale modular defense turret building (Justin Rahn Buildings) imported from Buildings/Light_Defense_Turret at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha & existing Buildings). Measures 5.4 m L x 3.75 m W x 3.9 m H. Preserves 3 modular submodel(s).",
                Submodels =
                [
                    "LightTurret_Base.tdcad",
                    "LightTurret_Top.tdcad",
                    "LightTurret_Gun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "medium_defense_turret",
                DisplayName = "Medium Defense Turret",
                Role = "Medium Defensive Turret",
                RelativeModelPath = "Buildings/Medium_Defense_Turret/MediumTurret.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 6,
                HullLengthMeters = 6,
                RawLduLength = 320,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.5, 4.585, 6),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale modular defense turret building (Justin Rahn Buildings) imported from Buildings/Medium_Defense_Turret at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha & existing Buildings). Measures 6 m L x 4.5 m W x 4.585 m H. Preserves 3 modular submodel(s).",
                Submodels =
                [
                    "MediumTurret_Base.tdcad",
                    "MediumTurret_Top.tdcad",
                    "MediumTurret_Gun.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "christmas_train",
                DisplayName = "Christmas Train",
                Role = "Rail Train",
                RelativeModelPath = "Vehicles/Rails/Christmas Train/Christmas Train.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.274,
                HullLengthMeters = 9.274,
                RawLduLength = 494.61,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.824, 3.285, 9.274),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Rail vehicle (LEGO 40138 Holiday Christmas Train) imported from Vehicles/Rails/Christmas Train with inlined submodels at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 9.274 m L x 6.824 m W x 3.285 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "blinder_lf",
                DisplayName = "Blinder Light Fighter",
                Role = "Light Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Blinder_LF/Blinder.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 6.3,
                HullLengthMeters = 6.3,
                RawLduLength = 336,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.746, 6.229, 6.3),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Light Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Blinder_LF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 6.3 m L x 5.746 m W x 6.229 m H. Preserves 5 modular submodel(s).",
                Submodels =
                [
                    "Blinder_Fin_Left.tdcad",
                    "Blinder_Fin_Right.tdcad",
                    "Blinder_Hardpoint_A.tdcad",
                    "Blinder_Body.tdcad",
                    "Blinder_Rattler.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "cougar_mf",
                DisplayName = "Cougar Medium Fighter (Armed)",
                Role = "Medium Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Cougar_MF/Cougar.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.8,
                HullLengthMeters = 10.8,
                RawLduLength = 576,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(15.218, 3.495, 10.8),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Medium Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Cougar_MF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 10.8 m L x 15.218 m W x 3.495 m H. Preserves 11 modular submodel(s).",
                Submodels =
                [
                    "Cougar_Intake.tdcad",
                    "Cougar_Wren.tdcad",
                    "Cougar_Wing_Inner_Left.tdcad",
                    "Cougar_Wing_Outer_Right.tdcad",
                    "Cougar_Wing_Inner_Right.tdcad",
                    "Cougar_LandingGear_Front.tdcad",
                    "Cougar_Wing_Outer_Left.tdcad",
                    "Cougar_LandingGear_Rear.tdcad",
                    "Cougar_Hound.tdcad",
                    "Cougar_Pilot.tdcad",
                    "Cougar_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "cougar_mf_clean",
                DisplayName = "Cougar Medium Fighter (Clean)",
                Role = "Medium Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Cougar_MF/Cougar_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.8,
                HullLengthMeters = 10.8,
                RawLduLength = 576,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(14.715, 3.75, 10.8),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Medium Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Cougar_MF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 10.8 m L x 14.715 m W x 3.75 m H. Preserves 9 modular submodel(s).",
                Submodels =
                [
                    "Cougar_Intake.tdcad",
                    "Cougar_Wing_Inner_Left.tdcad",
                    "Cougar_Wing_Outer_Right.tdcad",
                    "Cougar_Wing_Inner_Right.tdcad",
                    "Cougar_LandingGear_Front.tdcad",
                    "Cougar_Wing_Outer_Left.tdcad",
                    "Cougar_LandingGear_Rear.tdcad",
                    "Cougar_Pilot.tdcad",
                    "Cougar_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "coyote_mmf",
                DisplayName = "Coyote Medium Multi-Role Fighter (Armed)",
                Role = "Medium Multi-Role Fighter",
                RelativeModelPath = "Aerospace/Fighters/Coyote_MMF/Coyote.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.988,
                HullLengthMeters = 10.988,
                RawLduLength = 586.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(12.152, 3.701, 10.988),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Medium Multi-Role Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Coyote_MMF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 10.988 m L x 12.152 m W x 3.701 m H. Preserves 13 modular submodel(s).",
                Submodels =
                [
                    "Coyote_Intake.tdcad",
                    "Coyote_Hound.tdcad",
                    "Coyote_Apocalypse.tdcad",
                    "Coyote_Wing_Tip_Left.tdcad",
                    "Coyote_LandingGear_Front.tdcad",
                    "Coyote_LandingGear_Rear.tdcad",
                    "Coyote_Body.tdcad",
                    "Coyote_Wing_Tip_Right.tdcad",
                    "Coyote_Pilot.tdcad",
                    "Coyote_Tail_Bottom_Right.tdcad",
                    "Coyote_Tail_Top_Right.tdcad",
                    "Coyote_Tail_Top_Left.tdcad",
                    "Coyote_Tail_Bottom_Left.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "coyote_mmf_clean",
                DisplayName = "Coyote Medium Multi-Role Fighter (Clean)",
                Role = "Medium Multi-Role Fighter",
                RelativeModelPath = "Aerospace/Fighters/Coyote_MMF/Coyote_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 10.988,
                HullLengthMeters = 10.988,
                RawLduLength = 586.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(11.774, 3.847, 10.988),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Medium Multi-Role Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Coyote_MMF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 10.988 m L x 11.774 m W x 3.847 m H. Preserves 11 modular submodel(s).",
                Submodels =
                [
                    "Coyote_Intake.tdcad",
                    "Coyote_LandingGear_Front.tdcad",
                    "Coyote_Wing_Tip_Left.tdcad",
                    "Coyote_LandingGear_Rear.tdcad",
                    "Coyote_Body.tdcad",
                    "Coyote_Wing_Tip_Right.tdcad",
                    "Coyote_Pilot.tdcad",
                    "Coyote_Tail_Bottom_Right.tdcad",
                    "Coyote_Tail_Top_Right.tdcad",
                    "Coyote_Tail_Top_Left.tdcad",
                    "Coyote_Tail_Bottom_Left.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "cuttlefish_mf",
                DisplayName = "Cuttlefish Medium Fighter",
                Role = "Medium Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Cuttlefish_MF/Cuttlefish.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.737,
                HullLengthMeters = 12.737,
                RawLduLength = 679.31,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(9.975, 4.612, 12.737),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Medium Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Cuttlefish_MF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 12.737 m L x 9.975 m W x 4.612 m H. Preserves 7 modular submodel(s). Skips missing legacy unofficial part X377.DAT.",
                Submodels =
                [
                    "Cuttlefish_Body_Middle.tdcad",
                    "Cuttlefish_Cockpit.tdcad",
                    "Cuttlefish_Body_Bottom.tdcad",
                    "Cuttlefish_Body_Top.tdcad",
                    "Cuttlefish_Body_Side_Right.tdcad",
                    "Cuttlefish_Body_Side_Left.tdcad",
                    "Cuttlefish_Mshale'liga.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "f4_raven",
                DisplayName = "F-4 Raven Fighter (Armed)",
                Role = "Medium Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/F-4 Fighter - Raven/Raven.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.5,
                HullLengthMeters = 13.5,
                RawLduLength = 720,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(11.138, 3.81, 13.5),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Medium Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/F-4 Fighter - Raven at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 13.5 m L x 11.138 m W x 3.81 m H. Preserves 8 modular submodel(s).",
                Submodels =
                [
                    "Raven_Wren.tdcad",
                    "Raven_LandingGear_Rear.tdcad",
                    "Raven_Hound.tdcad",
                    "Raven_LandingGear_Front.tdcad",
                    "Raven_Pilot.tdcad",
                    "Raven_Wing_Right.tdcad",
                    "Raven_Body.tdcad",
                    "Raven_Wing_Left.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "f4_raven_clean",
                DisplayName = "F-4 Raven Fighter (Clean)",
                Role = "Medium Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/F-4 Fighter - Raven/Raven_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.5,
                HullLengthMeters = 13.5,
                RawLduLength = 720,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(11.138, 4.403, 13.5),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Medium Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/F-4 Fighter - Raven at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 13.5 m L x 11.138 m W x 4.403 m H. Preserves 6 modular submodel(s).",
                Submodels =
                [
                    "Raven_LandingGear_Front.tdcad",
                    "Raven_LandingGear_Rear.tdcad",
                    "Raven_Pilot.tdcad",
                    "Raven_Wing_Right.tdcad",
                    "Raven_Body.tdcad",
                    "Raven_Wing_Left.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "f700_lf",
                DisplayName = "F-700 Light Fighter (Armed)",
                Role = "Light Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/F-700_LF/F700.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.594,
                HullLengthMeters = 11.594,
                RawLduLength = 618.35,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.5, 2.906, 11.594),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Light Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/F-700_LF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 11.594 m L x 7.5 m W x 2.906 m H. Preserves 6 modular submodel(s).",
                Submodels =
                [
                    "F700_Seeker.tdcad",
                    "F700_LandingGear.tdcad",
                    "F700_Pilot.tdcad",
                    "F700_Body.tdcad",
                    "F700_Wing_Right.tdcad",
                    "F700_Wing_Left.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "f700_lf_clean",
                DisplayName = "F-700 Light Fighter (Clean)",
                Role = "Light Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/F-700_LF/F700_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.4,
                HullLengthMeters = 11.4,
                RawLduLength = 608,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.5, 3.662, 11.4),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Light Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/F-700_LF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 11.4 m L x 7.5 m W x 3.662 m H. Preserves 6 modular submodel(s).",
                Submodels =
                [
                    "F700_Seeker.tdcad",
                    "F700_LandingGear.tdcad",
                    "F700_Pilot.tdcad",
                    "F700_Body.tdcad",
                    "F700_Wing_Right.tdcad",
                    "F700_Wing_Left.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "f800_mf",
                DisplayName = "F-800 Medium Fighter",
                Role = "Medium Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/F-800_MF/F800.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.625,
                HullLengthMeters = 11.625,
                RawLduLength = 620,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.65, 3.9, 11.625),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Medium Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/F-800_MF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 11.625 m L x 7.65 m W x 3.9 m H. Preserves 2 modular submodel(s).",
                Submodels =
                [
                    "F800_Pilot.tdcad",
                    "F800_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "f800_mf_unmanned",
                DisplayName = "F-800 Medium Fighter (Unmanned)",
                Role = "Medium Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/F-800_MF/F800_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.625,
                HullLengthMeters = 11.625,
                RawLduLength = 620,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.65, 4.491, 11.625),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Medium Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/F-800_MF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 11.625 m L x 7.65 m W x 4.491 m H. Preserves 1 modular submodel(s).",
                Submodels =
                [
                    "F800_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "f900_hf",
                DisplayName = "F-900 Heavy Fighter (Armed)",
                Role = "Heavy Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/F-900_HF/F900.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.9,
                HullLengthMeters = 9.9,
                RawLduLength = 528,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(9.208, 3.75, 9.9),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Heavy Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/F-900_HF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 9.9 m L x 9.208 m W x 3.75 m H. Preserves 4 modular submodel(s).",
                Submodels =
                [
                    "F900_Side.tdcad",
                    "F900_Pilot.tdcad",
                    "F900_Sidearm.tdcad",
                    "F900_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "f900_hf_clean",
                DisplayName = "F-900 Heavy Fighter (Clean)",
                Role = "Heavy Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/F-900_HF/F900_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.9,
                HullLengthMeters = 9.9,
                RawLduLength = 528,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(8.775, 4.049, 9.9),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Heavy Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/F-900_HF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 9.9 m L x 8.775 m W x 4.049 m H. Preserves 2 modular submodel(s).",
                Submodels =
                [
                    "F900_Side.tdcad",
                    "F900_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "griffin_mf",
                DisplayName = "Griffin Medium Fighter",
                Role = "Medium Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Griffin_MF/Griffin.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.6,
                HullLengthMeters = 9.6,
                RawLduLength = 512,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.5, 2.804, 9.6),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Medium Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Griffin_MF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 9.6 m L x 7.5 m W x 2.804 m H. Preserves 2 modular submodel(s).",
                Submodels =
                [
                    "Griffin_Maul.tdcad",
                    "Griffin_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "hornet_mk2",
                DisplayName = "Hornet Mk II Fighter (Flight)",
                Role = "Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Hornet Mk.II/Hornet2.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 15.825,
                HullLengthMeters = 15.825,
                RawLduLength = 844,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(8.202, 2.888, 15.825),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Hornet Mk.II at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 15.825 m L x 8.202 m W x 2.888 m H. Preserves 8 modular submodel(s).",
                Submodels =
                [
                    "Hornet2_Cannon.tdcad",
                    "Hornet2_Hardpoint_B_Right.tdcad",
                    "Hornet2_Hardpoint_B_Left.tdcad",
                    "Hornet2_Hardpoint_A.tdcad",
                    "Hornet2_Body.tdcad",
                    "Hornet2_Wren.tdcad",
                    "Hornet2_Hardpoint.tdcad",
                    "Hornet2_Hound.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "hornet_mk2_landed",
                DisplayName = "Hornet Mk II Fighter (Landed)",
                Role = "Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Hornet Mk.II/Hornet2_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 15.825,
                HullLengthMeters = 15.825,
                RawLduLength = 844,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(8.202, 3.131, 15.825),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Hornet Mk.II at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 15.825 m L x 8.202 m W x 3.131 m H. Preserves 5 modular submodel(s).",
                Submodels =
                [
                    "Hornet2_Landinggear_Back.tdcad",
                    "Hornet2_Landinggear_Front.tdcad",
                    "Hornet2_Cannon.tdcad",
                    "Hornet2_Hardpoint.tdcad",
                    "Hornet2_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "leopard_hmf",
                DisplayName = "Leopard Heavy Multi-Role Fighter (Armed)",
                Role = "Heavy Multi-Role Fighter",
                RelativeModelPath = "Aerospace/Fighters/Leopard_HMF/Leopard.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 18.112,
                HullLengthMeters = 18.112,
                RawLduLength = 965.97,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(12.75, 4.642, 18.112),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Heavy Multi-Role Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Leopard_HMF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 18.112 m L x 12.75 m W x 4.642 m H. Preserves 8 modular submodel(s).",
                Submodels =
                [
                    "Leopard_Hound.tdcad",
                    "Leopard_Wren.tdcad",
                    "Leopard_LandingGear_Front.tdcad",
                    "Leopard_LandingGear_Back.tdcad",
                    "Leopard_Tail_Right.tdcad",
                    "Leopard_Tail_Left.tdcad",
                    "Leopard_Pilot.tdcad",
                    "Leopard_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "leopard_hmf_clean",
                DisplayName = "Leopard Heavy Multi-Role Fighter (Clean)",
                Role = "Heavy Multi-Role Fighter",
                RelativeModelPath = "Aerospace/Fighters/Leopard_HMF/Leopard_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 18.112,
                HullLengthMeters = 18.112,
                RawLduLength = 965.97,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(12.75, 5.048, 18.112),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Heavy Multi-Role Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Leopard_HMF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 18.112 m L x 12.75 m W x 5.048 m H. Preserves 6 modular submodel(s).",
                Submodels =
                [
                    "Leopard_LandingGear_Front.tdcad",
                    "Leopard_LandingGear_Back.tdcad",
                    "Leopard_Tail_Right.tdcad",
                    "Leopard_Tail_Left.tdcad",
                    "Leopard_Pilot.tdcad",
                    "Leopard_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "rapier_mk2",
                DisplayName = "Rapier Mk II Fighter (Armed)",
                Role = "Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Rapier Mk.II/Rapier2.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.75,
                HullLengthMeters = 9.75,
                RawLduLength = 520,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.952, 2.888, 9.75),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Rapier Mk.II at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 9.75 m L x 5.952 m W x 2.888 m H. Preserves 5 modular submodel(s).",
                Submodels =
                [
                    "Rapier2_Hardpoint_A.tdcad",
                    "Rapier2_Cannon.tdcad",
                    "Rapier2_Body.tdcad",
                    "Rapier2_Hound.tdcad",
                    "Rapier2_Hardpoint.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "rapier_mk2_landed",
                DisplayName = "Rapier Mk II Fighter (Landed)",
                Role = "Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Rapier Mk.II/Rapier2_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.75,
                HullLengthMeters = 9.75,
                RawLduLength = 520,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.952, 3.131, 9.75),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Rapier Mk.II at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 9.75 m L x 5.952 m W x 3.131 m H. Preserves 5 modular submodel(s).",
                Submodels =
                [
                    "Rapier2_Landingdear_Rear.tdcad",
                    "Rapier2_Landingdear_Front.tdcad",
                    "Rapier2_Hardpoint.tdcad",
                    "Rapier2_Cannon.tdcad",
                    "Rapier2_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "rapier_mk2_clean",
                DisplayName = "Rapier Mk II Fighter (Clean)",
                Role = "Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Rapier Mk.II/Rapier2_C.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.75,
                HullLengthMeters = 9.75,
                RawLduLength = 520,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.952, 2.588, 9.75),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Rapier Mk.II at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 9.75 m L x 5.952 m W x 2.588 m H. Preserves 3 modular submodel(s).",
                Submodels =
                [
                    "Rapier2_Hardpoint.tdcad",
                    "Rapier2_Cannon.tdcad",
                    "Rapier2_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "raven_mf",
                DisplayName = "Raven Medium Fighter (Armed)",
                Role = "Medium Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Raven_MF/Raven.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.625,
                HullLengthMeters = 11.625,
                RawLduLength = 620,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(9.9, 3.81, 11.625),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Medium Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Raven_MF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 11.625 m L x 9.9 m W x 3.81 m H. Preserves 8 modular submodel(s).",
                Submodels =
                [
                    "Raven_Wren.tdcad",
                    "Raven_LandingGear_Rear.tdcad",
                    "Raven_Hound.tdcad",
                    "Raven_LandingGear_Front.tdcad",
                    "Raven_Pilot.tdcad",
                    "Raven_Wing_Right.tdcad",
                    "Raven_Body.tdcad",
                    "Raven_Wing_Left.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "raven_mf_clean",
                DisplayName = "Raven Medium Fighter (Clean)",
                Role = "Medium Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Raven_MF/Raven_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.625,
                HullLengthMeters = 11.625,
                RawLduLength = 620,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(9.9, 4.403, 11.625),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Medium Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Raven_MF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 11.625 m L x 9.9 m W x 4.403 m H. Preserves 6 modular submodel(s).",
                Submodels =
                [
                    "Raven_LandingGear_Front.tdcad",
                    "Raven_LandingGear_Rear.tdcad",
                    "Raven_Pilot.tdcad",
                    "Raven_Wing_Right.tdcad",
                    "Raven_Body.tdcad",
                    "Raven_Wing_Left.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "raven_mk3_mf",
                DisplayName = "Raven Mk III Medium Fighter",
                Role = "Medium Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Raven_MkIII_MF/RavenMkIII.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11.475,
                HullLengthMeters = 11.475,
                RawLduLength = 612,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(9.996, 6, 11.475),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Medium Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Raven_MkIII_MF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 11.475 m L x 9.996 m W x 6 m H. Preserves 11 modular submodel(s). Skips missing legacy unofficial part X405.DAT.",
                Submodels =
                [
                    "RavenMkIII_Minigun.tdcad",
                    "RavenMkIII_Tail_Left.tdcad",
                    "RavenMkIII_Tail_Right.tdcad",
                    "RavenMkIII_Wingtip_Right.tdcad",
                    "RavenMkIII_Engine_Right.tdcad",
                    "RavenMkIII_Engine_Left.tdcad",
                    "RavenMkIII_Wingtip_Left.tdcad",
                    "RavenMkIII_Body.tdcad",
                    "RavenMkIII_Wing_Right.tdcad",
                    "RavenMkIII_Wing_Left.tdcad",
                    "RavenMkIII_Hound.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "seydlitz_mk2_mf",
                DisplayName = "Seydlitz Mk II Medium Fighter (Type A)",
                Role = "Medium Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Seydlitz_MkII_MF/Seydlitz.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.944,
                HullLengthMeters = 8.944,
                RawLduLength = 477.01,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(15.262, 3.397, 8.944),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Medium Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Seydlitz_MkII_MF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 8.944 m L x 15.262 m W x 3.397 m H. Preserves 10 modular submodel(s).",
                Submodels =
                [
                    "Seydlitz_Hardpoint_TypeA.tdcad",
                    "Seydlitz_InnerWing_Right.tdcad",
                    "Seydlitz_OuterWing_Left.tdcad",
                    "Seydlitz_OuterWing_Right.tdcad",
                    "Seydlitz_InnerWing_Left.tdcad",
                    "Seydlitz_Engine.tdcad",
                    "Seydlitz_Body.tdcad",
                    "Seydlitz_Hound.tdcad",
                    "Seydlitz_Intake.tdcad",
                    "Seydlitz_Cannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "seydlitz_mk2_mf_landed",
                DisplayName = "Seydlitz Mk II Medium Fighter (Landed)",
                Role = "Medium Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Seydlitz_MkII_MF/Seydlitz_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.944,
                HullLengthMeters = 8.944,
                RawLduLength = 477.01,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(14.68, 3.581, 8.944),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Medium Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Seydlitz_MkII_MF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 8.944 m L x 14.68 m W x 3.581 m H. Preserves 11 modular submodel(s).",
                Submodels =
                [
                    "Seydlitz_LandingGear_Rear.tdcad",
                    "Seydlitz_LandingGear_Front.tdcad",
                    "Seydlitz_Hardpoint_Basic.tdcad",
                    "Seydlitz_InnerWing_Right.tdcad",
                    "Seydlitz_OuterWing_Left.tdcad",
                    "Seydlitz_OuterWing_Right.tdcad",
                    "Seydlitz_InnerWing_Left.tdcad",
                    "Seydlitz_Engine.tdcad",
                    "Seydlitz_Body.tdcad",
                    "Seydlitz_Intake.tdcad",
                    "Seydlitz_Cannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "seydlitz_mk2_mf_type_b",
                DisplayName = "Seydlitz Mk II Medium Fighter (Type B)",
                Role = "Medium Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Seydlitz_MkII_MF/Seydlitz_C.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.944,
                HullLengthMeters = 8.944,
                RawLduLength = 477.01,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(15.262, 3.721, 8.944),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Medium Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Seydlitz_MkII_MF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 8.944 m L x 15.262 m W x 3.721 m H. Preserves 11 modular submodel(s).",
                Submodels =
                [
                    "Seydlitz_Hardpoint_TypeB.tdcad",
                    "Seydlitz_InnerWing_Right.tdcad",
                    "Seydlitz_OuterWing_Left.tdcad",
                    "Seydlitz_OuterWing_Right.tdcad",
                    "Seydlitz_InnerWing_Left.tdcad",
                    "Seydlitz_Engine.tdcad",
                    "Seydlitz_Body.tdcad",
                    "Seydlitz_Hound.tdcad",
                    "Seydlitz_Wren.tdcad",
                    "Seydlitz_Intake.tdcad",
                    "Seydlitz_Cannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "seydlitz_mk2_mf_type_c",
                DisplayName = "Seydlitz Mk II Medium Fighter (Type C)",
                Role = "Medium Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Seydlitz_MkII_MF/Seydlitz_D.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.944,
                HullLengthMeters = 8.944,
                RawLduLength = 477.01,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(15.262, 3.3, 8.944),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Medium Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Seydlitz_MkII_MF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 8.944 m L x 15.262 m W x 3.3 m H. Preserves 11 modular submodel(s).",
                Submodels =
                [
                    "Seydlitz_Hardpoint_TypeC.tdcad",
                    "Seydlitz_InnerWing_Right.tdcad",
                    "Seydlitz_OuterWing_Left.tdcad",
                    "Seydlitz_OuterWing_Right.tdcad",
                    "Seydlitz_InnerWing_Left.tdcad",
                    "Seydlitz_Engine.tdcad",
                    "Seydlitz_Body.tdcad",
                    "Seydlitz_Hound.tdcad",
                    "Seydlitz_WingCannon.tdcad",
                    "Seydlitz_Intake.tdcad",
                    "Seydlitz_Cannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "seydlitz_mk2_mf_basic",
                DisplayName = "Seydlitz Mk II Medium Fighter (Basic)",
                Role = "Medium Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Seydlitz_MkII_MF/Seydlitz_E.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.944,
                HullLengthMeters = 8.944,
                RawLduLength = 477.01,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(14.68, 3.3, 8.944),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Medium Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Seydlitz_MkII_MF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 8.944 m L x 14.68 m W x 3.3 m H. Preserves 9 modular submodel(s).",
                Submodels =
                [
                    "Seydlitz_Hardpoint_Basic.tdcad",
                    "Seydlitz_InnerWing_Right.tdcad",
                    "Seydlitz_OuterWing_Left.tdcad",
                    "Seydlitz_OuterWing_Right.tdcad",
                    "Seydlitz_InnerWing_Left.tdcad",
                    "Seydlitz_Engine.tdcad",
                    "Seydlitz_Body.tdcad",
                    "Seydlitz_Intake.tdcad",
                    "Seydlitz_Cannon.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "spacehawk_msf",
                DisplayName = "Spacehawk Medium Space Fighter",
                Role = "Medium Space Fighter",
                RelativeModelPath = "Aerospace/Fighters/Spacehawk_MSF/Spacehawk.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.013,
                HullLengthMeters = 13.013,
                RawLduLength = 694.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(8.85, 3.667, 13.013),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Medium Space Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Spacehawk_MSF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 13.013 m L x 8.85 m W x 3.667 m H. Preserves 5 modular submodel(s).",
                Submodels =
                [
                    "Spacehawk_Hound.tdcad",
                    "Spacehawk_Pilot.tdcad",
                    "Spacehawk_Wing_Left.tdcad",
                    "Spacehawk_Body.tdcad",
                    "Spacehawk_Wing_Right.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "templar_hmf",
                DisplayName = "Templar Heavy Multi-Role Fighter",
                Role = "Heavy Multi-Role Fighter",
                RelativeModelPath = "Aerospace/Fighters/Templar_HMF/Templar.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.6,
                HullLengthMeters = 12.6,
                RawLduLength = 672,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(8.25, 3.075, 12.6),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Heavy Multi-Role Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Templar_HMF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 12.6 m L x 8.25 m W x 3.075 m H. Preserves 3 modular submodel(s). Substitutes 3020.dat for 3020A.DAT.",
                Submodels =
                [
                    "Templar_Bullpup.tdcad",
                    "Templar_Maul.tdcad",
                    "Templar_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "tiger_hmf",
                DisplayName = "Tiger Heavy Multi-Role Fighter (Armed)",
                Role = "Heavy Multi-Role Fighter",
                RelativeModelPath = "Aerospace/Fighters/Tiger_HMF/Tiger.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 16.05,
                HullLengthMeters = 16.05,
                RawLduLength = 856,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(15.074, 3.747, 16.05),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Heavy Multi-Role Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Tiger_HMF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 16.05 m L x 15.074 m W x 3.747 m H. Preserves 9 modular submodel(s).",
                Submodels =
                [
                    "Tiger_Hound.tdcad",
                    "Tiger_Rattler.tdcad",
                    "Tiger_LandingGear.tdcad",
                    "Tiger_Wing_Tip_Left.tdcad",
                    "Tiger_Wing_Tip_Right.tdcad",
                    "Tiger_Body.tdcad",
                    "Tiger_Pilot.tdcad",
                    "Tiger_Tail_Right.tdcad",
                    "Tiger_Tail_Left.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "tiger_hmf_clean",
                DisplayName = "Tiger Heavy Multi-Role Fighter (Clean)",
                Role = "Heavy Multi-Role Fighter",
                RelativeModelPath = "Aerospace/Fighters/Tiger_HMF/Tiger_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 16.05,
                HullLengthMeters = 16.05,
                RawLduLength = 856,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(15.074, 4.63, 16.05),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Heavy Multi-Role Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Tiger_HMF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 16.05 m L x 15.074 m W x 4.63 m H. Preserves 7 modular submodel(s).",
                Submodels =
                [
                    "Tiger_LandingGear.tdcad",
                    "Tiger_Wing_Tip_Left.tdcad",
                    "Tiger_Wing_Tip_Right.tdcad",
                    "Tiger_Body.tdcad",
                    "Tiger_Pilot.tdcad",
                    "Tiger_Tail_Right.tdcad",
                    "Tiger_Tail_Left.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "wasp_lf",
                DisplayName = "Wasp Light Fighter",
                Role = "Light Aerospace Fighter",
                RelativeModelPath = "Aerospace/Fighters/Wasp_LF/Wasp.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 8.475,
                HullLengthMeters = 8.475,
                RawLduLength = 452,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6, 2.354, 8.475),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Light Aerospace Fighter (Justin Rahn Systems_Aerospace) imported from Aerospace/Fighters/Wasp_LF at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 8.475 m L x 6 m W x 2.354 m H. Preserves 2 modular submodel(s).",
                Submodels =
                [
                    "Wasp_Body.tdcad",
                    "Wasp_Maul.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "gyrfalcon_mb",
                DisplayName = "Gyrfalcon Medium Bomber",
                Role = "Medium Aerospace Bomber",
                RelativeModelPath = "Aerospace/Bombers/Gyrfalcon_MB/Gyrfalcon.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12,
                HullLengthMeters = 12,
                RawLduLength = 640,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(9, 3.825, 12),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Medium Aerospace Bomber (Justin Rahn Systems_Aerospace) imported from Aerospace/Bombers/Gyrfalcon_MB at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 12 m L x 9 m W x 3.825 m H. Preserves 7 modular submodel(s).",
                Submodels =
                [
                    "Gyrfalcon_Bomb.tdcad",
                    "Gyrfalcon_LandingGear_Rear.tdcad",
                    "Gyrfalcon_LandingGear_Front.tdcad",
                    "Gyrfalcon_Pilot.tdcad",
                    "Gyrfalcon_Wing_Right.tdcad",
                    "Gyrfalcon_Body.tdcad",
                    "Gyrfalcon_Wing_Left.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "ocelot_mb",
                DisplayName = "Ocelot Medium Bomber (Armed)",
                Role = "Medium Aerospace Bomber",
                RelativeModelPath = "Aerospace/Bombers/Ocelot_MB/Ocelot.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.788,
                HullLengthMeters = 12.788,
                RawLduLength = 682.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.875, 4.2, 12.788),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Medium Aerospace Bomber (Justin Rahn Systems_Aerospace) imported from Aerospace/Bombers/Ocelot_MB at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 12.788 m L x 7.875 m W x 4.2 m H. Preserves 7 modular submodel(s).",
                Submodels =
                [
                    "Ocelot_AWT.tdcad",
                    "Ocelot_LandingGear_Rear.tdcad",
                    "Ocelot_LandingGear_Front.tdcad",
                    "Ocelot_Pilot.tdcad",
                    "Ocelot_Body.tdcad",
                    "Ocelot_Wing_Left.tdcad",
                    "Ocelot_Wing_Right.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "ocelot_mb_clean",
                DisplayName = "Ocelot Medium Bomber (Clean)",
                Role = "Medium Aerospace Bomber",
                RelativeModelPath = "Aerospace/Bombers/Ocelot_MB/Ocelot_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.975,
                HullLengthMeters = 12.975,
                RawLduLength = 692,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.875, 4.403, 12.975),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Medium Aerospace Bomber (Justin Rahn Systems_Aerospace) imported from Aerospace/Bombers/Ocelot_MB at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 12.975 m L x 7.875 m W x 4.403 m H. Preserves 6 modular submodel(s).",
                Submodels =
                [
                    "Ocelot_LandingGear_Front.tdcad",
                    "Ocelot_LandingGear_Rear.tdcad",
                    "Ocelot_Pilot.tdcad",
                    "Ocelot_Body.tdcad",
                    "Ocelot_Wing_Left.tdcad",
                    "Ocelot_Wing_Right.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "beluga_ld",
                DisplayName = "Beluga Light Dropship",
                Role = "Light Dropship",
                RelativeModelPath = "Aerospace/Transports/Beluga_LD/Beluga.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 37.219,
                HullLengthMeters = 37.219,
                RawLduLength = 1985.01,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(14.25, 9.45, 37.219),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Light Dropship (Justin Rahn Systems_Aerospace) imported from Aerospace/Transports/Beluga_LD at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 37.219 m L x 14.25 m W x 9.45 m H. Preserves 14 modular submodel(s).",
                Submodels =
                [
                    "Beluga_Chingun.tdcad",
                    "Beluga_Pad.tdcad",
                    "Beluga_Hull.tdcad",
                    "Beluga_Engine_Left.tdcad",
                    "Beluga_Engine_Right.tdcad",
                    "Beluga_Door.tdcad",
                    "Beluga_Platform.tdcad",
                    "Beluga_Roof.tdcad",
                    "Beluga_Turret.tdcad",
                    "Beluga_Top.tdcad",
                    "Beluga_Tail.tdcad",
                    "Beluga_Turret_Base.tdcad",
                    "Beluga_Turret_Gun.tdcad",
                    "Beluga_Turret_Hatch.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "beluga_mk2_ld",
                DisplayName = "Beluga Mk II Light Dropship",
                Role = "Light Dropship",
                RelativeModelPath = "Aerospace/Transports/Beluga_MkII_LD/BelugaMkII.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 34.238,
                HullLengthMeters = 34.238,
                RawLduLength = 1826.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(14.55, 7.421, 34.238),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Light Dropship (Justin Rahn Systems_Aerospace) imported from Aerospace/Transports/Beluga_MkII_LD at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 34.238 m L x 14.55 m W x 7.421 m H. Preserves 13 modular submodel(s).",
                Submodels =
                [
                    "BelugaMkII_LandingGear_Engine.tdcad",
                    "BelugaMkII_LandingGear_Pad.tdcad",
                    "BelugaMkII_LandingGear_Leg.tdcad",
                    "BelugaMkII_Back.tdcad",
                    "BelugaMkII_Mid.tdcad",
                    "BelugaMkII_Front.tdcad",
                    "BelugaMkII_Gun.tdcad",
                    "BelugaMkII_FrontBack_Door.tdcad",
                    "BelugaMkII_Turret.tdcad",
                    "BelugaMkII_Mid_Magnet.tdcad",
                    "BelugaMkII_Turret_Base.tdcad",
                    "BelugaMkII_Turret_Gun.tdcad",
                    "BelugaMkII_Turret_Hatch.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "beluga_mk2_ld_a",
                DisplayName = "Beluga Mk II Light Dropship (Variant A)",
                Role = "Light Dropship",
                RelativeModelPath = "Aerospace/Transports/Beluga_MkII_LD/BelugaMkII_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 34.238,
                HullLengthMeters = 34.238,
                RawLduLength = 1826.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(14.55, 9.633, 34.238),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Light Dropship (Justin Rahn Systems_Aerospace) imported from Aerospace/Transports/Beluga_MkII_LD at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 34.238 m L x 14.55 m W x 9.633 m H. Preserves 13 modular submodel(s).",
                Submodels =
                [
                    "BelugaMkII_LandingGear_Pad.tdcad",
                    "BelugaMkII_LandingGear_Leg.tdcad",
                    "BelugaMkII_LandingGear_Engine.tdcad",
                    "BelugaMkII_Back.tdcad",
                    "BelugaMkII_Mid.tdcad",
                    "BelugaMkII_Front.tdcad",
                    "BelugaMkII_Gun.tdcad",
                    "BelugaMkII_FrontBack_Door.tdcad",
                    "BelugaMkII_Turret.tdcad",
                    "BelugaMkII_Mid_Magnet.tdcad",
                    "BelugaMkII_Turret_Base.tdcad",
                    "BelugaMkII_Turret_Gun.tdcad",
                    "BelugaMkII_Turret_Hatch.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "beluga_mk2_ld_troop",
                DisplayName = "Beluga Mk II Light Dropship (Troop Pod)",
                Role = "Light Dropship",
                RelativeModelPath = "Aerospace/Transports/Beluga_MkII_LD/BelugaMkII_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 34.238,
                HullLengthMeters = 34.238,
                RawLduLength = 1826.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(14.55, 8.396, 34.238),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Light Dropship (Justin Rahn Systems_Aerospace) imported from Aerospace/Transports/Beluga_MkII_LD at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 34.238 m L x 14.55 m W x 8.396 m H. Preserves 15 modular submodel(s).",
                Submodels =
                [
                    "BelugaMkII_LandingGear_Engine.tdcad",
                    "BelugaMkII_LandingGear_Pad.tdcad",
                    "BelugaMkII_LandingGear_Leg.tdcad",
                    "BelugaMkII_Pod_Troop.tdcad",
                    "BelugaMkII_Back.tdcad",
                    "BelugaMkII_Mid.tdcad",
                    "BelugaMkII_Front.tdcad",
                    "BelugaMkII_Pod_Troop_Door.tdcad",
                    "BelugaMkII_Gun.tdcad",
                    "BelugaMkII_FrontBack_Door.tdcad",
                    "BelugaMkII_Turret.tdcad",
                    "BelugaMkII_Mid_Magnet.tdcad",
                    "BelugaMkII_Turret_Base.tdcad",
                    "BelugaMkII_Turret_Gun.tdcad",
                    "BelugaMkII_Turret_Hatch.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "beluga_mk2_ld_medical",
                DisplayName = "Beluga Mk II Light Dropship (Medical Pod)",
                Role = "Light Dropship",
                RelativeModelPath = "Aerospace/Transports/Beluga_MkII_LD/BelugaMkII_C.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 34.238,
                HullLengthMeters = 34.238,
                RawLduLength = 1826.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(14.55, 8.546, 34.238),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Light Dropship (Justin Rahn Systems_Aerospace) imported from Aerospace/Transports/Beluga_MkII_LD at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 34.238 m L x 14.55 m W x 8.546 m H. Preserves 15 modular submodel(s).",
                Submodels =
                [
                    "BelugaMkII_LandingGear_Engine.tdcad",
                    "BelugaMkII_LandingGear_Pad.tdcad",
                    "BelugaMkII_LandingGear_Leg.tdcad",
                    "BelugaMkII_Pod_Medical.tdcad",
                    "BelugaMkII_Back.tdcad",
                    "BelugaMkII_Mid.tdcad",
                    "BelugaMkII_Front.tdcad",
                    "BelugaMkII_Pod_Medical_Door.tdcad",
                    "BelugaMkII_Gun.tdcad",
                    "BelugaMkII_FrontBack_Door.tdcad",
                    "BelugaMkII_Turret.tdcad",
                    "BelugaMkII_Mid_Magnet.tdcad",
                    "BelugaMkII_Turret_Base.tdcad",
                    "BelugaMkII_Turret_Gun.tdcad",
                    "BelugaMkII_Turret_Hatch.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "beluga_mk2_ld_vehicle",
                DisplayName = "Beluga Mk II Light Dropship (Vehicle Pod)",
                Role = "Light Dropship",
                RelativeModelPath = "Aerospace/Transports/Beluga_MkII_LD/BelugaMkII_D.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 34.238,
                HullLengthMeters = 34.238,
                RawLduLength = 1826.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(14.55, 9.896, 34.238),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Light Dropship (Justin Rahn Systems_Aerospace) imported from Aerospace/Transports/Beluga_MkII_LD at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 34.238 m L x 14.55 m W x 9.896 m H. Preserves 15 modular submodel(s).",
                Submodels =
                [
                    "BelugaMkII_LandingGear_Engine.tdcad",
                    "BelugaMkII_Pod_Vehicle.tdcad",
                    "BelugaMkII_LandingGear_Pad.tdcad",
                    "BelugaMkII_LandingGear_Leg.tdcad",
                    "BelugaMkII_Back.tdcad",
                    "BelugaMkII_Mid.tdcad",
                    "BelugaMkII_Front.tdcad",
                    "BelugaMkII_Pod_Vehicle_Door.tdcad",
                    "BelugaMkII_Gun.tdcad",
                    "BelugaMkII_FrontBack_Door.tdcad",
                    "BelugaMkII_Turret.tdcad",
                    "BelugaMkII_Mid_Magnet.tdcad",
                    "BelugaMkII_Turret_Base.tdcad",
                    "BelugaMkII_Turret_Gun.tdcad",
                    "BelugaMkII_Turret_Hatch.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "corsair_ls",
                DisplayName = "Corsair Light Shuttle",
                Role = "Light Shuttle",
                RelativeModelPath = "Aerospace/Transports/Corsair_LS/Corsair.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 16.139,
                HullLengthMeters = 16.139,
                RawLduLength = 860.75,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.3, 4.05, 16.139),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Light Shuttle (Justin Rahn Systems_Aerospace) imported from Aerospace/Transports/Corsair_LS at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 16.139 m L x 6.3 m W x 4.05 m H. Preserves 10 modular submodel(s).",
                Submodels =
                [
                    "Corsair_LandingGear.tdcad",
                    "Corsair_Engine_Left.tdcad",
                    "Corsair_Engine_Right.tdcad",
                    "Corsair_Cockpit.tdcad",
                    "Corsair_CargoBay.tdcad",
                    "Corsair_DockingCollar.tdcad",
                    "Corsair_Chaingun_B.tdcad",
                    "Corsair_Chaingun.tdcad",
                    "Corsair_CargoDoor_B.tdcad",
                    "Corsair_CargoDoor_A.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "corsair_ls_b",
                DisplayName = "Corsair Light Shuttle (Variant B)",
                Role = "Light Shuttle",
                RelativeModelPath = "Aerospace/Transports/Corsair_LS/Corsair_B.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 16.139,
                HullLengthMeters = 16.139,
                RawLduLength = 860.75,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.3, 4.05, 16.139),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Light Shuttle (Justin Rahn Systems_Aerospace) imported from Aerospace/Transports/Corsair_LS at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 16.139 m L x 6.3 m W x 4.05 m H. Preserves 10 modular submodel(s).",
                Submodels =
                [
                    "Corsair_LandingGear.tdcad",
                    "Corsair_Engine_Left.tdcad",
                    "Corsair_Engine_Right.tdcad",
                    "Corsair_Cockpit.tdcad",
                    "Corsair_CargoBay.tdcad",
                    "Corsair_DockingCollar.tdcad",
                    "Corsair_Chaingun_B.tdcad",
                    "Corsair_Chaingun.tdcad",
                    "Corsair_CargoDoor_B.tdcad",
                    "Corsair_CargoDoor_A.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "corsair_mk2_ls",
                DisplayName = "Corsair Mk II Light Shuttle (Gear A)",
                Role = "Light Shuttle",
                RelativeModelPath = "Aerospace/Transports/Corsair_MkII_LS/CorsairMkII.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.856,
                HullLengthMeters = 13.856,
                RawLduLength = 738.99,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(8.071, 4.069, 13.856),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Light Shuttle (Justin Rahn Systems_Aerospace) imported from Aerospace/Transports/Corsair_MkII_LS at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 13.856 m L x 8.071 m W x 4.069 m H. Preserves 4 modular submodel(s). Substitutes 6558.dat for 6558A.DAT.",
                Submodels =
                [
                    "CorsairMkII_Landinggear_A.tdcad",
                    "CorsairMkII_Engine.tdcad",
                    "CorsairMkII_Door.tdcad",
                    "CorsairMkII_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "corsair_mk2_ls_b",
                DisplayName = "Corsair Mk II Light Shuttle (Gear B)",
                Role = "Light Shuttle",
                RelativeModelPath = "Aerospace/Transports/Corsair_MkII_LS/CorsairMkII_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.856,
                HullLengthMeters = 13.856,
                RawLduLength = 738.99,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(8.071, 4.594, 13.856),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Light Shuttle (Justin Rahn Systems_Aerospace) imported from Aerospace/Transports/Corsair_MkII_LS at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 13.856 m L x 8.071 m W x 4.594 m H. Preserves 4 modular submodel(s). Substitutes 6558.dat for 6558A.DAT.",
                Submodels =
                [
                    "CorsairMkII_Landinggear_B.tdcad",
                    "CorsairMkII_Engine.tdcad",
                    "CorsairMkII_Door.tdcad",
                    "CorsairMkII_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "sirius_bts_engine",
                DisplayName = "Sirius Class Bulk Transport (Engine)",
                Role = "Bulk Transport Ship",
                RelativeModelPath = "Aerospace/Transports/Sirius-class_BTS/Sirius_Engine.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 15.747,
                HullLengthMeters = 15.747,
                RawLduLength = 839.84,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.825, 5.7, 15.747),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Bulk Transport Ship (Justin Rahn Systems_Aerospace) imported from Aerospace/Transports/Sirius-class_BTS at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 15.747 m L x 6.825 m W x 5.7 m H. Preserves 4 modular submodel(s).",
                Submodels =
                [
                    "Sirius_Engine_Bottom.tdcad",
                    "Sirius_Side.tdcad",
                    "Sirius_Support.tdcad",
                    "Sirius_Engine_Top.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "sirius_bts_caboose",
                DisplayName = "Sirius Class Bulk Transport (Caboose)",
                Role = "Bulk Transport Ship",
                RelativeModelPath = "Aerospace/Transports/Sirius-class_BTS/Sirius_Caboose.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.694,
                HullLengthMeters = 12.694,
                RawLduLength = 677.01,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(6.825, 6, 12.694),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Bulk Transport Ship (Justin Rahn Systems_Aerospace) imported from Aerospace/Transports/Sirius-class_BTS at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 12.694 m L x 6.825 m W x 6 m H. Preserves 5 modular submodel(s).",
                Submodels =
                [
                    "Sirius_Caboose_Bottom.tdcad",
                    "Sirius_Side.tdcad",
                    "Sirius_Support.tdcad",
                    "Sirius_Caboose_Back.tdcad",
                    "Sirius_Caboose_Top.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "sirius_pod_ammo",
                DisplayName = "Sirius Class Ammo Cargo Pod",
                Role = "Bulk Transport Cargo Pod",
                RelativeModelPath = "Aerospace/Transports/Sirius-class_Pods_BTS/Sirius_Pod_Ammo.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 15.188,
                HullLengthMeters = 15.188,
                RawLduLength = 810.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.772, 8.7, 15.188),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Bulk Transport Cargo Pod (Justin Rahn Systems_Aerospace) imported from Aerospace/Transports/Sirius-class_Pods_BTS at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 15.188 m L x 5.772 m W x 8.7 m H. Preserves 4 modular submodel(s).",
                Submodels =
                [
                    "Sirius_Pod_Ammo_Pod.tdcad",
                    "Sirius_Pod_Hull.tdcad",
                    "Sirius_Pod_Support.tdcad",
                    "Sirius_Pod_Ammo_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "sirius_pod_general",
                DisplayName = "Sirius Class General Cargo Pod",
                Role = "Bulk Transport Cargo Pod",
                RelativeModelPath = "Aerospace/Transports/Sirius-class_Pods_BTS/Sirius_Pod_General.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 15.188,
                HullLengthMeters = 15.188,
                RawLduLength = 810.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.772, 6.005, 15.188),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Bulk Transport Cargo Pod (Justin Rahn Systems_Aerospace) imported from Aerospace/Transports/Sirius-class_Pods_BTS at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 15.188 m L x 5.772 m W x 6.005 m H. Preserves 3 modular submodel(s).",
                Submodels =
                [
                    "Sirius_Pod_Hull.tdcad",
                    "Sirius_Pod_Support.tdcad",
                    "Sirius_Pod_General_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "sirius_pod_liquid",
                DisplayName = "Sirius Class Liquid Cargo Pod",
                Role = "Bulk Transport Cargo Pod",
                RelativeModelPath = "Aerospace/Transports/Sirius-class_Pods_BTS/Sirius_Pod_Liquid.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 15.188,
                HullLengthMeters = 15.188,
                RawLduLength = 810.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.772, 5.325, 15.188),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Bulk Transport Cargo Pod (Justin Rahn Systems_Aerospace) imported from Aerospace/Transports/Sirius-class_Pods_BTS at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 15.188 m L x 5.772 m W x 5.325 m H. Preserves 4 modular submodel(s).",
                Submodels =
                [
                    "Sirius_Pod_Liquid_Pod.tdcad",
                    "Sirius_Pod_Hull.tdcad",
                    "Sirius_Pod_Support.tdcad",
                    "Sirius_Pod_Liquid_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "sirius_pod_refrigerator",
                DisplayName = "Sirius Class Refrigerator Cargo Pod",
                Role = "Bulk Transport Cargo Pod",
                RelativeModelPath = "Aerospace/Transports/Sirius-class_Pods_BTS/Sirius_Pod_Refrigerator.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 15.188,
                HullLengthMeters = 15.188,
                RawLduLength = 810.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.772, 5.705, 15.188),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Bulk Transport Cargo Pod (Justin Rahn Systems_Aerospace) imported from Aerospace/Transports/Sirius-class_Pods_BTS at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 15.188 m L x 5.772 m W x 5.705 m H. Preserves 3 modular submodel(s).",
                Submodels =
                [
                    "Sirius_Pod_Hull.tdcad",
                    "Sirius_Pod_Support.tdcad",
                    "Sirius_Pod_Refrigerator_Body.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "sirius_pod_vehicle",
                DisplayName = "Sirius Class Vehicle Cargo Pod",
                Role = "Bulk Transport Cargo Pod",
                RelativeModelPath = "Aerospace/Transports/Sirius-class_Pods_BTS/Sirius_Pod_Vehicle.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 24.188,
                HullLengthMeters = 24.188,
                RawLduLength = 1290.03,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(5.772, 9.45, 24.188),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Bulk Transport Cargo Pod (Justin Rahn Systems_Aerospace) imported from Aerospace/Transports/Sirius-class_Pods_BTS at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 24.188 m L x 5.772 m W x 9.45 m H. Preserves 4 modular submodel(s).",
                Submodels =
                [
                    "Sirius_Pod_Hull.tdcad",
                    "Sirius_Pod_Support.tdcad",
                    "Sirius_Pod_Vehicle_Body.tdcad",
                    "Sirius_Pod_Vehicle_Door.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "t8_buffalo_ld",
                DisplayName = "T-8 Buffalo Light Dropship",
                Role = "Light Dropship",
                RelativeModelPath = "Aerospace/Transports/T-8_Buffalo_LD/T8Buffalo.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 17.63,
                HullLengthMeters = 17.63,
                RawLduLength = 940.27,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(9.15, 4.243, 17.63),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Light Dropship (Justin Rahn Systems_Aerospace) imported from Aerospace/Transports/T-8_Buffalo_LD at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 17.63 m L x 9.15 m W x 4.243 m H. Preserves 6 modular submodel(s). Substitutes 3020.dat for 3020A.DAT.",
                Submodels =
                [
                    "T8Buffalo_Gun.tdcad",
                    "T8Buffalo_Door_Front.tdcad",
                    "T8Buffalo_Body.tdcad",
                    "T8Buffalo_Pilot.tdcad",
                    "T8Buffalo_Side_Right.tdcad",
                    "T8Buffalo_Side_Left.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "t8_buffalo_ld_unmanned",
                DisplayName = "T-8 Buffalo Light Dropship (Unmanned)",
                Role = "Light Dropship",
                RelativeModelPath = "Aerospace/Transports/T-8_Buffalo_LD/T8Buffalo_A.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 17.967,
                HullLengthMeters = 17.967,
                RawLduLength = 958.24,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(9.15, 4.867, 17.967),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Light Dropship (Justin Rahn Systems_Aerospace) imported from Aerospace/Transports/T-8_Buffalo_LD at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 17.967 m L x 9.15 m W x 4.867 m H. Preserves 5 modular submodel(s). Substitutes 3020.dat for 3020A.DAT.",
                Submodels =
                [
                    "T8Buffalo_Door_Front.tdcad",
                    "T8Buffalo_Gun.tdcad",
                    "T8Buffalo_Body.tdcad",
                    "T8Buffalo_Side_Right.tdcad",
                    "T8Buffalo_Side_Left.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "roustabout_cws",
                DisplayName = "Roustabout Civilian Work Ship",
                Role = "Civilian Work Ship",
                RelativeModelPath = "Aerospace/Civilian/Roustabout_CWS/Roustabout.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 6.015,
                HullLengthMeters = 6.015,
                RawLduLength = 320.8,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(4.634, 4.271, 6.015),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Civilian Work Ship (Justin Rahn Systems_Aerospace) imported from Aerospace/Civilian/Roustabout_CWS at 0.01875 m/LDU (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 6.015 m L x 4.634 m W x 4.271 m H. Preserves 5 modular submodel(s).",
                Submodels =
                [
                    "Roustabout_Arm_B.tdcad",
                    "Roustabout_Engine.tdcad",
                    "Roustabout_Arm_A.tdcad",
                    "Roustabout_Body.tdcad",
                    "Roustabout_Arm_Hand.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "mtt_transport",
                DisplayName = "MTT Multi-Troop Transport",
                Role = "Hover Troop Transport",
                RelativeModelPath = "Vehicles/Hover/MTT Multi-Troop Transport/MTT Multi-Troop Transport.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 30.997,
                HullLengthMeters = 30.997,
                RawLduLength = 358,
                CadImportScale = 0.0865849,
                CadDimensions = new ModelDimensions3D(10.39, 11.083, 30.997),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Scaled Trade Federation MTT Multi-Troop Transport (LEGO 4491 MINI) imported with inlined submodels at 0.0865849 m/LDU to match canonical ~31.0 m MTT length (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 30.997 m L x 10.39 m W x 11.083 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "sebulba_podracer",
                DisplayName = "Sebulba's Podracer",
                Role = "Hover Podracer",
                RelativeModelPath = "Vehicles/Hover/Sebulba's Podracer/Sebulba's Podracer.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.47,
                HullLengthMeters = 9.47,
                RawLduLength = 224,
                CadImportScale = 0.04227679,
                CadDimensions = new ModelDimensions3D(7.631, 3.858, 9.47),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Scaled Sebulba's Plug-F Mammoth Split-X Podracer (extracted from LEGO 4485 MINI; mini Anakin duplicate discarded) imported with inlined engine submodels at 0.04227679 m/LDU to match canonical ~9.47 m length (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 9.47 m L x 7.631 m W x 3.858 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "anakin_podracer",
                DisplayName = "Anakin's Podracer",
                Role = "Hover Podracer",
                RelativeModelPath = "Vehicles/Hover/Anakin's Podracer/Anakin_Podracer.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.5,
                HullLengthMeters = 13.5,
                RawLduLength = 720,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(7.35, 3.3, 13.5),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Anakin's Radon-Ulzer 620C Podracer (LEGO 7131, vehicle only with power couplings and cables) imported from Vehicles/Hover/Anakin's Podracer at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 13.5 m L x 7.35 m W x 3.3 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "anakin_podracer_diorama",
                DisplayName = "Anakin's Podracer (Diorama)",
                Role = "Hover Podracer Diorama",
                RelativeModelPath = "Vehicles/Hover/Anakin's Podracer/Anakin_Podracer_Diorama.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 13.5,
                HullLengthMeters = 13.5,
                RawLduLength = 720,
                CadImportScale = 0.01875,
                CadDimensions = new ModelDimensions3D(11.448, 3.731, 13.5),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Minifig-scale Anakin's Podracer diorama (LEGO 7131 with Anakin Skywalker, Padme Naberrie, Pit Droid, Flagpole, and Anakin's Podracer) imported from Vehicles/Hover/Anakin's Podracer at 0.01875 m/LDU (1:1 meters; 1.0000x relative to Partisan AA Vehicle & F-16 Piranha). Measures 13.5 m L x 11.448 m W x 3.731 m H. Preserves 5 modular submodel(s).",
                Submodels =
                [
                    "Minifig_AnakinSkywalker.tdcad",
                    "Minifig_PadmeNaberrie.tdcad",
                    "Minifig_PitDroid.tdcad",
                    "Flagpole.tdcad",
                    "Anakin_Podracer.tdcad"
                ]
            },
            new ModelRegistryEntry
            {
                Id = "sw_at_at",
                DisplayName = "AT-AT Walker",
                Role = "All Terrain Armored Transport",
                RelativeModelPath = "Mechs/Assault/AT-AT/AT-AT.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 28.172,
                HullLengthMeters = 28.172,
                RawLduLength = 278,
                CadImportScale = 0.10133918,
                CadDimensions = new ModelDimensions3D(12.161, 22.497, 28.172),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw", WeightClass = "Assault" },
                LengthNotes = "Scaled Galactic Empire AT-AT Walker (LEGO 4489 MINI) imported with inlined submodels at 0.10133918 m/LDU to match canonical ~22.5 m AT-AT height (1:1 meters; 1.0000x relative to AS7-D Atlas & F-16 Piranha). Measures 28.172 m L x 12.161 m W x 22.497 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "sw_at_st",
                DisplayName = "AT-ST Walker",
                Role = "All Terrain Scout Transport",
                RelativeModelPath = "Mechs/Light/AT-ST/AT-ST.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 5.233,
                HullLengthMeters = 5.233,
                RawLduLength = 116.99,
                CadImportScale = 0.04472954,
                CadDimensions = new ModelDimensions3D(5.368, 8.601, 5.233),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw", WeightClass = "Light" },
                LengthNotes = "Scaled Galactic Empire AT-ST Walker (LEGO 30054 MINI) imported with inlined submodels at 0.04472954 m/LDU to match canonical ~8.6 m AT-ST height (1:1 meters; 1.0000x relative to AS7-D Atlas & F-16 Piranha). Measures 5.233 m L x 5.368 m W x 8.601 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "sw_at_te",
                DisplayName = "AT-TE Walker",
                Role = "All Terrain Tactical Enforcer",
                RelativeModelPath = "Mechs/Heavy/AT-TE/AT-TE.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 22.019,
                HullLengthMeters = 22.019,
                RawLduLength = 311.29,
                CadImportScale = 0.07073411,
                CadDimensions = new ModelDimensions3D(13.581, 13.335, 22.019),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw", WeightClass = "Heavy" },
                LengthNotes = "Scaled Galactic Republic AT-TE Walker (LEGO 20009 BrickMaster MINI; 4495 duplicate discarded) imported with inlined submodels at 0.07073411 m/LDU to match canonical ~22.02 m AT-TE length (1:1 meters; 1.0000x relative to AS7-D Atlas & F-16 Piranha). Measures 22.019 m L x 13.581 m W x 13.335 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "x_wing",
                DisplayName = "T-65B X-Wing Starfighter",
                Role = "Space Superiority Starfighter",
                RelativeModelPath = "Aerospace/Fighters/X-Wing/X-Wing.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 12.5,
                HullLengthMeters = 12.5,
                RawLduLength = 1301.33,
                CadImportScale = 0.00960553,
                CadDimensions = new ModelDimensions3D(10.651, 4.799, 12.5),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Scaled UCS Red Five T-65B X-Wing Starfighter (LEGO 10240, highest-detail X-Wing; S-foils in attack position) imported with inlined submodels at 0.00960553 m/LDU to match canonical 12.5 m T-65B length (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 12.5 m L x 10.651 m W x 4.799 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "y_wing",
                DisplayName = "BTL-A4 Y-Wing Starfighter",
                Role = "Assault Starfighter / Bomber",
                RelativeModelPath = "Aerospace/Bombers/Y-Wing/Y-Wing.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 16,
                HullLengthMeters = 16,
                RawLduLength = 1701.6,
                CadImportScale = 0.00940291,
                CadDimensions = new ModelDimensions3D(7.268, 2.408, 16),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Scaled UCS BTL-A4 Y-Wing Attack Starfighter (LEGO 10134, highest-detail Y-Wing) imported with inlined submodels at 0.00940291 m/LDU to match canonical 16.0 m BTL-A4 length (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 16 m L x 7.268 m W x 2.408 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "tie_advanced",
                DisplayName = "TIE Advanced x1",
                Role = "Superiority Starfighter",
                RelativeModelPath = "Aerospace/Fighters/TIE Advanced/TIE Advanced.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 9.199,
                HullLengthMeters = 9.199,
                RawLduLength = 393.98,
                CadImportScale = 0.02334867,
                CadDimensions = new ModelDimensions3D(10.46, 6.53, 9.199),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Scaled Darth Vader's TIE Advanced x1 Starfighter (extracted from LEGO 7150; 8028 MINI TIE Fighter discarded) imported with inlined submodels at 0.02334867 m/LDU to match canonical 9.2 m TIE Advanced x1 length (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 9.199 m L x 10.46 m W x 6.53 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "droid_fighter",
                DisplayName = "Vulture-Class Droid Starfighter",
                Role = "Droid Starfighter",
                RelativeModelPath = "Aerospace/Fighters/Droid Fighter/Droid Fighter.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 3.5,
                HullLengthMeters = 3.5,
                RawLduLength = 340,
                CadImportScale = 0.01029412,
                CadDimensions = new ModelDimensions3D(2.471, 0.906, 3.5),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Scaled Trade Federation Vulture-Class Droid Starfighter (LEGO 7111) imported with inlined submodels at 0.01029412 m/LDU to match canonical 3.5 m flight length (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 3.5 m L x 2.471 m W x 0.906 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "n1_naboo_fighter",
                DisplayName = "N-1 Naboo Starfighter",
                Role = "Starfighter",
                RelativeModelPath = "Aerospace/Fighters/N-1 Naboo Fighter/N-1 Naboo Fighter.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 11,
                HullLengthMeters = 11,
                RawLduLength = 744,
                CadImportScale = 0.01478495,
                CadDimensions = new ModelDimensions3D(8.871, 2.602, 11),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Scaled Naboo Royal N-1 Starfighter (extracted from LEGO 7141 ship hull + tail spire, excluding minifigs and support vehicle) imported with inlined submodels at 0.01478495 m/LDU to match canonical 11.0 m N-1 length (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 11 m L x 8.871 m W x 2.602 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "millennium_falcon",
                DisplayName = "Millennium Falcon (YT-1300f)",
                Role = "Corellian Light Freighter",
                RelativeModelPath = "Aerospace/Transports/Millennium Falcon/Millennium Falcon.tdcad",
                ScaleClass = ModelScaleClass.MinifigAircraft,
                CanonicalLengthMeters = 34.75,
                HullLengthMeters = 34.75,
                RawLduLength = 2059,
                CadImportScale = 0.01687723,
                CadDimensions = new ModelDimensions3D(25.243, 9.902, 34.75),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata { SourceFormat = "LDraw" },
                LengthNotes = "Scaled UCS Corellian YT-1300f Light Freighter Millennium Falcon (LEGO 10179) imported with inlined submodels and interior hollowing (exterior visibility culling) at 0.01687723 m/LDU to match canonical 34.75 m overall length (1:1 meters; 1.0000x relative to F-16 Piranha). Measures 34.75 m L x 25.243 m W x 9.902 m H.",
                Submodels = []
            },
            new ModelRegistryEntry
            {
                Id = "tribune_hoche",
                DisplayName = "Tribune Hoche (Baseline Undergarments)",
                Role = "Animated Character — Baseline Outfit",
                RelativeModelPath = "Characters/Tribune Hoche/TribuneHoche.tdcad",
                ScaleClass = ModelScaleClass.RealWorldMeters,
                CanonicalLengthMeters = 0.368,
                HullLengthMeters = 0.368,
                RawLduLength = null,
                CadImportScale = 1.0,
                CadDimensions = new ModelDimensions3D(1.428, 1.852, 0.368),
                ForwardAxis = "+Z",
                Status = "Imported",
                Metadata = new ModelMetadata
                {
                    HasCustomTextures = true,
                    SourceFormat = "WavefrontOBJ"
                },
                LengthNotes =
                    "Stylized 1990s-animation 3D character mesh (21,536 tris) with smooth stylized anatomy, flat-matched cel colors, and modular swappable 2D facial expression regions " +
                    "(hoche_face_eyes, hoche_face_nose, hoche_face_mouth, plus neutral/surprised/shouting alternates) in baseline black tank-top and briefs. Stands 1.852 m tall x 1.428 m arm span x 0.368 m depth at 1:1 meters.",
                Submodels = []
            },
            ..CreateBrickCommanderEntries()
        ]
    };

    private ModelRegistryEntry RequireEntry(string modelId) =>
        GetById(modelId) ?? throw new KeyNotFoundException($"Model '{modelId}' is not registered in the TDCAD model registry.");
}
