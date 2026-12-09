namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Source LEGO / LDraw authoring scale class for models imported into TDCAD &amp; Film Studio.
/// Ensures capital starships, carrier fighters, vehicles, and buildings render at accurate
/// relative sizes when combined in multi-ship Film Studio scenes.
/// </summary>
public enum ModelScaleClass
{
    /// <summary>
    /// Exodus Wars / micro-scale capital starships calibrated against the canonical
    /// Avenger Class Battlecruiser (1302 LDU = 65.1 studs = 665.0 meters).
    /// </summary>
    CapitalStarship,

    /// <summary>
    /// Standard LEGO minifigure-scale aircraft, fighters, and vehicles
    /// (1 minifig = 96 LDU = 1.80 meters -> 0.01875 m/LDU = 0.375 m/stud).
    /// </summary>
    MinifigAircraft,

    /// <summary>
    /// Model is already authored 1:1 in real-world meters.
    /// </summary>
    RealWorldMeters
}

/// <summary>
/// Canonical real-world scale conversion rules for TDCAD LDraw imports and Film Studio scenes.
/// Anchored to the Avenger Class Battlecruiser = 665.0 meters real-world length.
/// </summary>
public static class ScaleConversionRules
{
    /// <summary>1 LEGO stud pitch = 20 LDraw Units (LDU).</summary>
    public const double LduPerLegoStud = 20.0;

    /// <summary>1 physical LDraw Unit = 0.4 mm = 0.0004 real meters.</summary>
    public const double PhysicalMetersPerLdu = 0.0004;

    /// <summary>Canonical real-world length of the Avenger Class Battlecruiser (meters).</summary>
    public const double AvengerCanonicalLengthMeters = 665.0;

    /// <summary>Measured raw LDraw length of Models\Starships\Avenger Class Battlecruiser\Avenger.ldr (LDU).</summary>
    public const double AvengerRawLduLength = 1302.0;

    /// <summary>Current length of Avenger_Modernized.tdcad built at 0.10 CAD units/LDU.</summary>
    public const double AvengerModernizedCadLength = 130.2;

    /// <summary>
    /// Exact starship conversion factor from raw LDU directly to real-world meters:
    /// 665.0 m / 1302.0 LDU ≈ 0.510752688 m/LDU (~1:1277 physical LEGO scale).
    /// </summary>
    public const double StarshipLduToMeters = AvengerCanonicalLengthMeters / AvengerRawLduLength;

    /// <summary>
    /// Exact starship conversion factor from LEGO studs to real-world meters:
    /// 20 * (665.0 / 1302.0) ≈ 10.21505376 m/stud.
    /// </summary>
    public const double StarshipStudToMeters = StarshipLduToMeters * LduPerLegoStud;

    /// <summary>
    /// Multiplier to scale a starship imported at the legacy 0.10 units/LDU CAD scale
    /// (such as Avenger_Modernized.tdcad) up to 1:1 real-world meters:
    /// 665.0 / 130.2 ≈ 5.10752688.
    /// </summary>
    public const double StarshipCad010ToRealMeters = AvengerCanonicalLengthMeters / AvengerModernizedCadLength;

    /// <summary>
    /// Physical LEGO model scale denominator for starships: ~1276.88 (i.e. ~1:1277).
    /// </summary>
    public const double StarshipPhysicalScaleRatio = StarshipLduToMeters / PhysicalMetersPerLdu;

    /// <summary>
    /// Standard LEGO minifigure scale for fighters/aircraft/vehicles:
    /// 1.80 m human / 96 LDU minifig height = 0.01875 m/LDU (0.375 m/stud, ~1:47 scale).
    /// </summary>
    public const double MinifigLduToMeters = 1.80 / 96.0;

    /// <summary>Standard LEGO minifigure scale per stud (0.375 m/stud).</summary>
    public const double MinifigStudToMeters = MinifigLduToMeters * LduPerLegoStud;

    /// <summary>
    /// Converts a raw LDraw measurement (in LDU) to real-world meters for a given scale class.
    /// </summary>
    public static double LduToRealMeters(double ldu, ModelScaleClass scaleClass) => scaleClass switch
    {
        ModelScaleClass.CapitalStarship => ldu * StarshipLduToMeters,
        ModelScaleClass.MinifigAircraft => ldu * MinifigLduToMeters,
        ModelScaleClass.RealWorldMeters => ldu,
        _ => ldu * StarshipLduToMeters
    };

    /// <summary>
    /// Computes the exact `--scale` (LduToMeters) flag for LDraw import when a model's canonical
    /// real-world length is known explicitly (e.g., an aircraft or custom starship spec).
    /// </summary>
    public static double ComputeLduToMetersForKnownLength(double rawLduLength, double canonicalLengthMeters)
    {
        if (rawLduLength <= 1e-6)
            throw new ArgumentOutOfRangeException(nameof(rawLduLength), "Raw LDU length must be positive.");
        if (canonicalLengthMeters <= 1e-6)
            throw new ArgumentOutOfRangeException(nameof(canonicalLengthMeters), "Canonical length must be positive.");
        return canonicalLengthMeters / rawLduLength;
    }

    /// <summary>
    /// Computes the uniform Film Studio world-space scale multiplier to bring any already-built
    /// .tdcad model (of length <paramref name="currentModelUnits"/>) to its exact 1:1 real-world length
    /// (in meters) for multi-ship / fighter-vs-capital-ship scenes.
    /// </summary>
    public static double ComputeRealMetersScaleFactor(double currentModelUnits, double canonicalLengthMeters)
    {
        if (currentModelUnits <= 1e-6)
            throw new ArgumentOutOfRangeException(nameof(currentModelUnits));
        return canonicalLengthMeters / currentModelUnits;
    }

    /// <summary>
    /// Computes the uniform scale multiplier to place another model (known canonical real-world meters
    /// &amp; current TDCAD length) accurately into Avenger-native 0.10-LDU scene space (where Avenger = 130.2 units).
    /// </summary>
    public static double ComputeAvengerSpaceScaleFactor(double currentModelUnits, double canonicalLengthMeters)
    {
        double targetUnitsInAvengerSpace = canonicalLengthMeters / StarshipCad010ToRealMeters;
        return targetUnitsInAvengerSpace / currentModelUnits;
    }
}
