using System.Text.RegularExpressions;
using Tdcad.Core.Document;
using Tdcad.Core.Math;

namespace Tdcad.Core.Modes;

public enum KeelCurveStyle
{
    StraightNaval,
    CovenantArch,
    SwanSwoop,
    MantaWave,
    CrescentSpine
}

public enum OrganicRibProfile
{
    MonCalEllipsoid,   // Smooth organic oval with subtle bio-cruiser lobes
    CovenantTeardrop,  // Rounded bulbous crown tapering into a sweeping ventral keel
    MantaBioWing,      // Wide organic manta-ray cross-section with graceful swept lateral fins
    VorlonPetal,       // 6-lobed organic fluted bio-petal profile
    NautilusCarapace,  // Ribbed organic ovoid with dorsal ridge & recessed belly
    FacetedNaval       // Crisp armored octagonal warship ribs
}

public enum HullLongitudinalEnvelope
{
    OrganicSpindle,    // Classic smooth organic whale/spindle swell
    CovenantBulbBow,   // Bulbous forward prow, tapered neck, flaring stern
    MantaBroadMid,     // Swept wide organic manta beam peaking at midship
    MonCalBlistered,   // Undulating organic hull with rhythmic flank swells
    SpearheadCruiser   // Sharp prow expanding steadily toward a wide stern
}

public enum HullSkinStyle
{
    SmoothOrganic,        // Seamless continuous lofted QUAD hull plating
    OverlappingBioScales, // Flared overlapping carapace / bio-armor strakes
    ArmoredStrakeBands,   // Alternating hull/accent armor bands per station
    BioLuminescentVeins   // Organic skin interlaced with glowing bio-vein seams
}

public sealed class StarshipKeelSpec
{
    public double Length { get; set; } = 120.0;
    public int StationCount { get; set; } = 10;
    public KeelCurveStyle CurveStyle { get; set; } = KeelCurveStyle.CovenantArch;
    public double CamberHeight { get; set; } = 8.0;
    public double KeelWidth { get; set; } = 2.2;
    public double KeelDepth { get; set; } = 3.0;
    public bool IncludeDorsalSpine { get; set; } = true;
    public string KeelMaterial { get; set; } = "hull_dark";
    public string Layer { get; set; } = "keel_spine";
}

public sealed class StarshipRibSpec
{
    public OrganicRibProfile Profile { get; set; } = OrganicRibProfile.CovenantTeardrop;
    public HullLongitudinalEnvelope Envelope { get; set; } = HullLongitudinalEnvelope.CovenantBulbBow;
    public double MaxBeamWidth { get; set; } = 44.0;
    public double MaxHullHeight { get; set; } = 20.0;
    public double OrganicUndulation { get; set; } = 0.14;
    public bool PinchBow { get; set; } = false;
    public bool PinchStern { get; set; } = false;
    public double RibThickness { get; set; } = 0.75;
    public bool EmitRibPoints { get; set; } = true;
    public string RibMaterial { get; set; } = "hull_gray";
    public string Layer { get; set; } = "hull_ribs";
}

public sealed class StarshipSkinSpec
{
    public HullSkinStyle SkinStyle { get; set; } = HullSkinStyle.SmoothOrganic;
    public bool IncludeOrganicBlisters { get; set; } = true;
    public bool IncludeKeelFin { get; set; } = true;
    public bool IncludeHardpointMounts { get; set; } = true;
    public bool PackageSkinAsSubmodel { get; set; } = false;
    public string SubmodelName { get; set; } = "organic_hull_skin";
    public string HullMaterial { get; set; } = "armor_white";
    public string AccentMaterial { get; set; } = "hull_gray";
    public string BioGlowMaterial { get; set; } = "glow_cyan";
    public string Layer { get; set; } = "outer_hull";
}

public sealed class StarshipShipyardPreset
{
    public string DisplayName { get; init; } = "";
    public StarshipKeelSpec Keel { get; init; } = new();
    public StarshipRibSpec Ribs { get; init; } = new();
    public StarshipSkinSpec Skin { get; init; } = new();
}

public sealed record RibStationRing(
    int StationIndex,
    Vec3 Center,
    List<Vec3> Vertices);

public sealed record KeelBuildResult(
    List<Vec3> KeelStations,
    List<TdcadElement> Elements);

public sealed record RibBuildResult(
    List<RibStationRing> Rings,
    List<TdcadElement> Elements);

public sealed record SkinBuildResult(
    List<GeometryElement> SkinGeometry,
    List<PtElement> DerivedMounts,
    List<TdcadElement> AllElements);

public static class StarshipKeelRibSkinBuilder
{
    public const string KeelPointPrefix = "keel_";
    public const string RibPointPrefix = "rib_";
    private static readonly Regex KeelPtRegex = new(@"^keel_(\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RibPtRegex = new(@"^rib_(\d+)_(\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static StarshipShipyardPreset GetPreset(string key) => key switch
    {
        "moncal" => new StarshipShipyardPreset
        {
            DisplayName = "Mon Calamari Bio-Cruiser",
            Keel = new StarshipKeelSpec { Length = 140, StationCount = 11, CurveStyle = KeelCurveStyle.MantaWave, CamberHeight = 3.5, KeelWidth = 2.6, KeelDepth = 3.2 },
            Ribs = new StarshipRibSpec { Profile = OrganicRibProfile.MonCalEllipsoid, Envelope = HullLongitudinalEnvelope.MonCalBlistered, MaxBeamWidth = 42, MaxHullHeight = 20, OrganicUndulation = 0.22, PinchBow = false, PinchStern = false },
            Skin = new StarshipSkinSpec { SkinStyle = HullSkinStyle.SmoothOrganic, IncludeOrganicBlisters = true, IncludeKeelFin = false, HullMaterial = "bio_pearl", AccentMaterial = "hull_gray", BioGlowMaterial = "bio_glow_teal" }
        },
        "covenant" => new StarshipShipyardPreset
        {
            DisplayName = "Covenant Arch Cruiser",
            Keel = new StarshipKeelSpec { Length = 135, StationCount = 11, CurveStyle = KeelCurveStyle.CovenantArch, CamberHeight = 11.0, KeelWidth = 2.2, KeelDepth = 3.0 },
            Ribs = new StarshipRibSpec { Profile = OrganicRibProfile.CovenantTeardrop, Envelope = HullLongitudinalEnvelope.CovenantBulbBow, MaxBeamWidth = 46, MaxHullHeight = 22, OrganicUndulation = 0.10, PinchBow = false, PinchStern = true },
            Skin = new StarshipSkinSpec { SkinStyle = HullSkinStyle.BioLuminescentVeins, IncludeOrganicBlisters = false, IncludeKeelFin = true, HullMaterial = "covenant_violet", AccentMaterial = "hull_dark", BioGlowMaterial = "bio_glow_teal" }
        },
        "manta" => new StarshipShipyardPreset
        {
            DisplayName = "Manta Leviathan Bio-Ship",
            Keel = new StarshipKeelSpec { Length = 118, StationCount = 10, CurveStyle = KeelCurveStyle.SwanSwoop, CamberHeight = 7.5, KeelWidth = 2.0, KeelDepth = 2.4 },
            Ribs = new StarshipRibSpec { Profile = OrganicRibProfile.MantaBioWing, Envelope = HullLongitudinalEnvelope.MantaBroadMid, MaxBeamWidth = 78, MaxHullHeight = 16, OrganicUndulation = 0.16, PinchBow = true, PinchStern = true },
            Skin = new StarshipSkinSpec { SkinStyle = HullSkinStyle.OverlappingBioScales, IncludeOrganicBlisters = true, IncludeKeelFin = true, HullMaterial = "bio_chitin", AccentMaterial = "bio_pearl", BioGlowMaterial = "glow_amber" }
        },
        "vorlon" => new StarshipShipyardPreset
        {
            DisplayName = "Vorlon Fluted Bio-Dreadnought",
            Keel = new StarshipKeelSpec { Length = 110, StationCount = 10, CurveStyle = KeelCurveStyle.CrescentSpine, CamberHeight = 6.5, KeelWidth = 2.0, KeelDepth = 2.6 },
            Ribs = new StarshipRibSpec { Profile = OrganicRibProfile.VorlonPetal, Envelope = HullLongitudinalEnvelope.OrganicSpindle, MaxBeamWidth = 38, MaxHullHeight = 32, OrganicUndulation = 0.18, PinchBow = true, PinchStern = true },
            Skin = new StarshipSkinSpec { SkinStyle = HullSkinStyle.BioLuminescentVeins, IncludeOrganicBlisters = false, IncludeKeelFin = true, HullMaterial = "bio_chitin", AccentMaterial = "hull_dark", BioGlowMaterial = "glow_amber" }
        },
        _ => new StarshipShipyardPreset
        {
            DisplayName = "Naval Ribbed Cruiser (Faceted)",
            Keel = new StarshipKeelSpec { Length = 120, StationCount = 9, CurveStyle = KeelCurveStyle.StraightNaval, CamberHeight = 0.0, KeelWidth = 2.6, KeelDepth = 3.4 },
            Ribs = new StarshipRibSpec { Profile = OrganicRibProfile.FacetedNaval, Envelope = HullLongitudinalEnvelope.SpearheadCruiser, MaxBeamWidth = 38, MaxHullHeight = 18, OrganicUndulation = 0.0, PinchBow = true, PinchStern = false },
            Skin = new StarshipSkinSpec { SkinStyle = HullSkinStyle.ArmoredStrakeBands, IncludeOrganicBlisters = false, IncludeKeelFin = true, HullMaterial = "armor_white", AccentMaterial = "hull_gray", BioGlowMaterial = "glow_cyan" }
        }
    };

    /// <summary>
    /// Standard organic/alien sci-fi materials seeded cleanly for Mon Cal, Covenant, Manta &amp; Vorlon hulls.
    /// </summary>
    public static List<MaterialDef> BuildOrganicMaterialPalette() =>
    [
        new() { Name = "bio_pearl",       Color = new Color4(0.89f, 0.84f, 0.77f, 1.0f), Roughness = 0.34f, Metallic = 0.18f },
        new() { Name = "covenant_violet", Color = new Color4(0.43f, 0.31f, 0.62f, 1.0f), Roughness = 0.24f, Metallic = 0.72f },
        new() { Name = "bio_chitin",      Color = new Color4(0.62f, 0.45f, 0.26f, 1.0f), Roughness = 0.38f, Metallic = 0.45f },
        new() { Name = "bio_glow_teal",   Color = new Color4(0.14f, 1.00f, 0.82f, 1.0f), Roughness = 0.20f, Metallic = 0.10f, Emissive = 3.4f }
    ];

    /// <summary>
    /// Removes temporary procedural shipyard construction points (`PT keel_*` and `PT rib_*`) from document source
    /// while preserving all hull geometry, layers, materials, and `PT mount_*` hardpoints!
    /// </summary>
    public static (string CleanedSource, int RemovedCount) RemoveConstructionPointsFromSource(string source)
    {
        var lines = source.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var kept = new List<string>(lines.Length);
        int removed = 0;

        foreach (string line in lines)
        {
            string trimmed = line.TrimStart();
            if (trimmed.StartsWith("PT ", StringComparison.OrdinalIgnoreCase))
            {
                var parts = trimmed.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2 && (KeelPtRegex.IsMatch(parts[1]) || RibPtRegex.IsMatch(parts[1])))
                {
                    removed++;
                    continue;
                }
            }
            kept.Add(line);
        }

        return (string.Join(Environment.NewLine, kept), removed);
    }

    // =========================================================================
    // STAGE 1: LAY THE KEEL
    // =========================================================================

    public static List<Vec3> ComputeKeelCurve(StarshipKeelSpec spec)
    {
        int n = System.Math.Clamp(spec.StationCount, 4, 20);
        double L = System.Math.Max(24.0, spec.Length);
        double cam = spec.CamberHeight;
        var pts = new List<Vec3>(n);

        // Stations run Bow (+Z) -> Stern (-Z)
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)(n - 1); // 0 = bow, 1 = stern
            double z = L * (0.5 - t);
            double y = spec.CurveStyle switch
            {
                KeelCurveStyle.CovenantArch =>
                    // Graceful elevated forward hump tapering gently down mid-aft
                    cam * (System.Math.Sin(t * System.Math.PI) * 0.72 + System.Math.Sin(t * 2.0 * System.Math.PI) * 0.38),
                KeelCurveStyle.SwanSwoop =>
                    // High proud bow prow, sweeping S-curve through midbody
                    cam * System.Math.Cos(t * 1.5 * System.Math.PI) * 0.65,
                KeelCurveStyle.MantaWave =>
                    // Gentle biomimetic dorsal undulation
                    cam * System.Math.Sin(t * 2.0 * System.Math.PI) * 0.55,
                KeelCurveStyle.CrescentSpine =>
                    // Upward curved crescent bowl (high bow & stern, lower belly midship)
                    cam * ((2.0 * t - 1.0) * (2.0 * t - 1.0) - 0.5),
                _ => 0.0
            };
            pts.Add(new Vec3(0, y, z));
        }
        return pts;
    }

    public static KeelBuildResult LayKeel(StarshipKeelSpec spec)
    {
        var stations = ComputeKeelCurve(spec);
        var els = new List<TdcadElement>
        {
            new LayerDef { Name = spec.Layer, Hidden = false, Cutaway = false, Alpha = 0.25f }
        };

        // Structural keel spine beams between consecutive stations
        for (int i = 0; i < stations.Count - 1; i++)
        {
            AddStructuralBeam(els, stations[i], stations[i + 1], spec.KeelWidth, spec.KeelDepth, spec.KeelMaterial, spec.Layer);
            if (spec.IncludeDorsalSpine)
            {
                Vec3 off = new(0, spec.KeelDepth * 1.15, 0);
                AddStructuralBeam(els, stations[i] + off, stations[i + 1] + off, spec.KeelWidth * 0.62, spec.KeelDepth * 0.55, spec.KeelMaterial, spec.Layer);
            }
        }

        // Keel station nodal bulkheads + editable PT keel_0..N anchors
        for (int i = 0; i < stations.Count; i++)
        {
            Vec3 p = stations[i];
            els.Add(new BoxElement
            {
                Material = spec.KeelMaterial,
                Layer = spec.Layer,
                Position = p,
                Size = new Vec3(spec.KeelWidth * 1.35, spec.KeelDepth * 1.35, spec.KeelWidth * 1.1)
            });
            els.Add(new PtElement { Name = $"{KeelPointPrefix}{i:00}", Position = p });
        }

        return new KeelBuildResult(stations, els);
    }

    /// <summary>
    /// Reads existing `PT keel_00..N` stations straight from the active `.tdcad` document
    /// so user-edited/sculpted keels drive Stage 2 rib generation!
    /// </summary>
    public static List<Vec3> DetectKeelStations(TdcadDocument doc)
    {
        var found = new SortedDictionary<int, Vec3>();
        foreach (var line in doc.Lines)
        {
            if (line.SubmodelScope is not null) continue;
            if (line.Element is PtElement pt)
            {
                var m = KeelPtRegex.Match(pt.Name.Trim());
                if (m.Success && int.TryParse(m.Groups[1].Value, out int idx))
                    found[idx] = pt.Position;
            }
        }
        return found.Values.ToList();
    }

    // =========================================================================
    // STAGE 2: SET THE RIBS ON THE KEEL
    // =========================================================================

    /// <summary>
    /// Returns a 16-vertex CCW cross-section ring (X in [-0.5, 0.5], Y in [-0.5, 0.5])
    /// viewed from +Z looking toward -Z so every organic &amp; architectural profile lofts cleanly.
    /// </summary>
    public static List<Vec2> GetNormalizedRibRing(OrganicRibProfile profile, double organicPhase = 0.0, double undulation = 0.0)
    {
        const int count = 16;
        var ring = new List<Vec2>(count);

        for (int i = 0; i < count; i++)
        {
            // Angle starts at top crown (pi/2) going CCW around +Z: (x = cos(a), y = sin(a))
            double ang = (System.Math.PI * 0.5) + i * (2.0 * System.Math.PI / count);
            double c = System.Math.Cos(ang);
            double s = System.Math.Sin(ang);
            double rx, ry;

            switch (profile)
            {
                case OrganicRibProfile.MonCalEllipsoid:
                {
                    // Smooth organic ovoid with subtle multi-harmonic Mon Calamari fullness
                    double lobe = 1.0 + undulation * 0.45 * System.Math.Cos(3.0 * ang + organicPhase);
                    rx = 0.50 * c * lobe;
                    ry = 0.48 * s * (1.0 + 0.08 * System.Math.Sin(2.0 * ang));
                    break;
                }

                case OrganicRibProfile.CovenantTeardrop:
                {
                    // Broad bulbous rounded upper dome (s > 0) narrowing into an elegant curved ventral keel (s < 0)!
                    double widthMod = s >= 0 ? (1.0 + 0.14 * s) : (1.0 + 0.52 * s);
                    rx = 0.50 * c * System.Math.Max(0.24, widthMod);
                    ry = s >= 0 ? 0.46 * System.Math.Pow(s, 0.88) : -0.54 * System.Math.Pow(-s, 0.92);
                    break;
                }

                case OrganicRibProfile.MantaBioWing:
                {
                    // Graceful wide cambered manta wing flanks tapering to thin organic lateral tips!
                    double absC = System.Math.Abs(c);
                    double wingPinch = System.Math.Pow(1.0 - absC * 0.82, 0.72);
                    rx = 0.50 * System.Math.Sign(c) * System.Math.Pow(absC, 0.75);
                    ry = 0.48 * s * wingPinch + 0.08 * (1.0 - absC) * (1.0 - absC);
                    break;
                }

                case OrganicRibProfile.VorlonPetal:
                {
                    // Iconic 6-lobed organic fluted petal bio-hull!
                    double flute = 0.80 + 0.22 * System.Math.Cos(6.0 * (ang - System.Math.PI * 0.5));
                    rx = 0.50 * c * flute;
                    ry = 0.50 * s * flute;
                    break;
                }

                case OrganicRibProfile.NautilusCarapace:
                {
                    // High ridged organic shell crown + armored side shoulders + tucked concave belly
                    double ridge = s > 0.75 ? 1.15 : 1.0;
                    double bellyTuck = s < -0.5 ? 0.72 : 1.0;
                    rx = 0.50 * c * (1.0 + 0.12 * System.Math.Cos(4.0 * ang));
                    ry = 0.46 * s * ridge * bellyTuck;
                    break;
                }

                default: // FacetedNaval (crisp armored octagonal-chined warship ribs)
                {
                    double oct = 1.0 / System.Math.Max(System.Math.Abs(c) + System.Math.Abs(s) * 0.42, System.Math.Abs(s) + System.Math.Abs(c) * 0.42);
                    double clamped = System.Math.Min(1.08, oct * 0.88);
                    rx = 0.48 * c * clamped;
                    ry = 0.48 * s * clamped;
                    break;
                }
            }

            ring.Add(new Vec2(rx, ry));
        }

        return ring;
    }

    public static (double WidthScale, double HeightScale) EvaluateEnvelope(
        HullLongitudinalEnvelope env,
        double t,
        double undulation,
        bool pinchBow,
        bool pinchStern)
    {
        t = System.Math.Clamp(t, 0.0, 1.0);
        double w, h;

        switch (env)
        {
            case HullLongitudinalEnvelope.CovenantBulbBow:
            {
                // Bulbous rounded forward head around t=0.24, graceful waist around t=0.58, strong stern drive pod at t=0.82!
                double bowBulb = System.Math.Exp(-System.Math.Pow((t - 0.24) / 0.22, 2.0)) * 0.96;
                double sternPod = System.Math.Exp(-System.Math.Pow((t - 0.80) / 0.24, 2.0)) * 0.82;
                double baseEnv = System.Math.Sin(t * System.Math.PI) * 0.46;
                w = System.Math.Clamp(System.Math.Max(bowBulb, sternPod) + baseEnv * 0.35, 0.14, 1.05);
                h = System.Math.Clamp(0.45 + 0.55 * System.Math.Sin(t * System.Math.PI) + bowBulb * 0.18, 0.18, 1.05);
                break;
            }

            case HullLongitudinalEnvelope.MantaBroadMid:
            {
                double sinT = System.Math.Sin(t * System.Math.PI);
                w = System.Math.Pow(sinT, 0.55) * (0.72 + 0.34 * System.Math.Exp(-System.Math.Pow((t - 0.46) / 0.24, 2.0)));
                h = System.Math.Pow(sinT, 0.65) * 0.95;
                break;
            }

            case HullLongitudinalEnvelope.MonCalBlistered:
            {
                double sinT = System.Math.Pow(System.Math.Sin(t * System.Math.PI), 0.58);
                double wave = 1.0 + undulation * 0.55 * System.Math.Sin(t * 5.0 * System.Math.PI);
                w = sinT * wave;
                h = sinT * (1.0 + undulation * 0.35 * System.Math.Cos(t * 4.0 * System.Math.PI));
                break;
            }

            case HullLongitudinalEnvelope.SpearheadCruiser:
            {
                w = 0.12 + 0.88 * System.Math.Pow(t, 0.72);
                h = 0.20 + 0.80 * System.Math.Pow(System.Math.Sin(t * System.Math.PI * 0.75 + 0.12), 0.7);
                break;
            }

            default: // OrganicSpindle
            {
                double s = System.Math.Pow(System.Math.Sin(t * System.Math.PI), 0.64);
                w = s;
                h = s;
                break;
            }
        }

        // Apply optional bow/stern pinches or rounded blunt caps
        if (t < 0.001)
        {
            w = pinchBow ? 0.04 : System.Math.Max(0.18, w * 0.45);
            h = pinchBow ? 0.04 : System.Math.Max(0.18, h * 0.45);
        }
        else if (t > 0.999)
        {
            w = pinchStern ? 0.05 : System.Math.Max(0.28, w * 0.65);
            h = pinchStern ? 0.05 : System.Math.Max(0.26, h * 0.65);
        }

        return (System.Math.Clamp(w, 0.03, 1.15), System.Math.Clamp(h, 0.03, 1.15));
    }

    public static RibBuildResult SetRibsOnKeel(IReadOnlyList<Vec3> keelStations, StarshipRibSpec spec)
    {
        var rings = new List<RibStationRing>();
        var els = new List<TdcadElement>
        {
            new LayerDef { Name = spec.Layer, Hidden = false, Cutaway = false, Alpha = 0.25f }
        };

        if (keelStations.Count < 2)
            return new RibBuildResult(rings, els);

        int n = keelStations.Count;
        double thick = System.Math.Clamp(spec.RibThickness, 0.2, 3.0);

        for (int s = 0; s < n; s++)
        {
            double t = s / (double)(n - 1);
            Vec3 center = keelStations[s];

            // Tangent pointing bow (+Z) so ribs tilt naturally perpendicular to curved keels!
            Vec3 fwd = s == 0
                ? (keelStations[0] - keelStations[1]).Normalized()
                : (s == n - 1
                    ? (keelStations[n - 2] - keelStations[n - 1]).Normalized()
                    : (keelStations[s - 1] - keelStations[s + 1]).Normalized());
            if (fwd.LengthSquared < 1e-6) fwd = Vec3.UnitZ;

            Vec3 right = Vec3.Cross(Vec3.UnitY, fwd).Normalized();
            if (right.LengthSquared < 1e-6) right = Vec3.UnitX;
            Vec3 up = Vec3.Cross(fwd, right).Normalized();

            var (wScale, hScale) = EvaluateEnvelope(spec.Envelope, t, spec.OrganicUndulation, spec.PinchBow, spec.PinchStern);
            double w = spec.MaxBeamWidth * wScale;
            double h = spec.MaxHullHeight * hScale;

            var norm2D = GetNormalizedRibRing(spec.Profile, t * 4.5, spec.OrganicUndulation);
            var worldVerts = new List<Vec3>(norm2D.Count);
            for (int v = 0; v < norm2D.Count; v++)
            {
                Vec3 pt = center + right * (norm2D[v].X * w) + up * (norm2D[v].Y * h);
                worldVerts.Add(pt);
            }

            rings.Add(new RibStationRing(s, center, worldVerts));

            // Visible curved rib structural frame segments on layer `hull_ribs`
            for (int v = 0; v < worldVerts.Count; v++)
            {
                Vec3 a = worldVerts[v];
                Vec3 b = worldVerts[(v + 1) % worldVerts.Count];
                AddStructuralBeam(els, a, b, thick, thick, spec.RibMaterial, spec.Layer);
            }

            // Internal horizontal deck cross-brace inside larger midship ribs
            if (w > 8.0 && worldVerts.Count >= 16)
                AddStructuralBeam(els, worldVerts[4], worldVerts[12], thick * 0.8, thick * 0.8, spec.RibMaterial, spec.Layer);

            // Emit hand-editable PT rib_SS_VV contour anchors for Stage 3 wrapping!
            if (spec.EmitRibPoints)
            {
                for (int v = 0; v < worldVerts.Count; v++)
                    els.Add(new PtElement { Name = $"{RibPointPrefix}{s:00}_{v:00}", Position = worldVerts[v] });
            }
        }

        return new RibBuildResult(rings, els);
    }

    /// <summary>
    /// Reads existing `PT rib_SS_VV` rib rings straight from the active `.tdcad` document
    /// so user-tweaked ribs are skinned accurately in Stage 3!
    /// </summary>
    public static List<RibStationRing> DetectRibRingsFromDocument(TdcadDocument doc)
    {
        var grouped = new SortedDictionary<int, SortedDictionary<int, Vec3>>();
        foreach (var line in doc.Lines)
        {
            if (line.SubmodelScope is not null) continue;
            if (line.Element is PtElement pt)
            {
                var m = RibPtRegex.Match(pt.Name.Trim());
                if (m.Success &&
                    int.TryParse(m.Groups[1].Value, out int stIdx) &&
                    int.TryParse(m.Groups[2].Value, out int vIdx))
                {
                    if (!grouped.TryGetValue(stIdx, out var ringMap))
                    {
                        ringMap = new SortedDictionary<int, Vec3>();
                        grouped[stIdx] = ringMap;
                    }
                    ringMap[vIdx] = pt.Position;
                }
            }
        }

        var rings = new List<RibStationRing>();
        foreach (var (stIdx, vMap) in grouped)
        {
            if (vMap.Count < 3) continue;
            var verts = vMap.Values.ToList();
            Vec3 center = Vec3.Zero;
            foreach (var v in verts) center += v;
            center /= verts.Count;
            rings.Add(new RibStationRing(stIdx, center, verts));
        }
        return rings;
    }

    // =========================================================================
    // STAGE 3: WRAP HULL PLATES AROUND RIBS
    // =========================================================================

    public static SkinBuildResult WrapHullPlates(IReadOnlyList<RibStationRing> rings, StarshipSkinSpec spec)
    {
        var skinGeom = new List<GeometryElement>();
        var mounts = new List<PtElement>();
        var all = new List<TdcadElement>
        {
            new LayerDef { Name = spec.Layer, Hidden = false, Cutaway = false, Alpha = 0.22f }
        };

        if (rings.Count < 2)
            return new SkinBuildResult(skinGeom, mounts, all);

        int ringCount = rings.Min(r => r.Vertices.Count);
        if (ringCount < 3)
            return new SkinBuildResult(skinGeom, mounts, all);

        // 1. Skin watertight QUAD plates between every adjacent pair of ribs!
        for (int s = 0; s < rings.Count - 1; s++)
        {
            var rA = rings[s];
            var rB = rings[s + 1];

            for (int i = 0; i < ringCount; i++)
            {
                int next = (i + 1) % ringCount;
                Vec3 a0 = rA.Vertices[i];
                Vec3 a1 = rA.Vertices[next];
                Vec3 b0 = rB.Vertices[i];
                Vec3 b1 = rB.Vertices[next];

                // Overlapping Bio-Scales: flare the trailing edge of each strake outward slightly!
                if (spec.SkinStyle == HullSkinStyle.OverlappingBioScales)
                {
                    Vec3 out0 = (b0 - rB.Center).Normalized();
                    Vec3 out1 = (b1 - rB.Center).Normalized();
                    double flare = System.Math.Max(0.25, (b0 - rB.Center).Length * 0.055);
                    b0 += out0 * flare;
                    b1 += out1 * flare;
                }

                string mat = SelectPlateMaterial(spec, s, i, ringCount);
                skinGeom.Add(new QuadElement
                {
                    Material = mat,
                    Layer = spec.Layer,
                    P1 = a0,
                    P2 = b0,
                    P3 = b1,
                    P4 = a1
                });
            }
        }

        // 2. Watertight Bow & Stern End Caps (smooth organic nose dome + stern transom)
        var bowRing = rings[0];
        Vec3 bowFwd = (bowRing.Center - rings[1].Center).Normalized();
        double bowRadius = bowRing.Vertices.Average(v => Vec3.Distance(v, bowRing.Center));
        Vec3 bowTip = bowRing.Center + bowFwd * System.Math.Max(1.2, bowRadius * 0.55);
        for (int i = 0; i < ringCount; i++)
        {
            int next = (i + 1) % ringCount;
            skinGeom.Add(new TriElement
            {
                Material = spec.HullMaterial,
                Layer = spec.Layer,
                P1 = bowTip,
                P2 = bowRing.Vertices[i],
                P3 = bowRing.Vertices[next]
            });
        }

        var sternRing = rings[^1];
        Vec3 sternAft = (sternRing.Center - rings[^2].Center).Normalized();
        double sternRadius = sternRing.Vertices.Average(v => Vec3.Distance(v, sternRing.Center));
        Vec3 sternTip = sternRing.Center + sternAft * System.Math.Max(0.8, sternRadius * 0.35);
        for (int i = 0; i < ringCount; i++)
        {
            int next = (i + 1) % ringCount;
            skinGeom.Add(new TriElement
            {
                Material = spec.AccentMaterial,
                Layer = spec.Layer,
                P1 = sternTip,
                P2 = sternRing.Vertices[next],
                P3 = sternRing.Vertices[i]
            });
        }

        // 3. Optional Organic Blister Pods (signature Mon Calamari / bio-cruiser asymmetric/symmetric organic hull domes!)
        if (spec.IncludeOrganicBlisters && rings.Count >= 5)
        {
            int[] blisterStations = [rings.Count / 3, rings.Count / 2, (rings.Count * 2) / 3];
            int[] flankIndices = [2, 5, ringCount - 5, ringCount - 2];
            for (int bi = 0; bi < blisterStations.Length; bi++)
            {
                var st = rings[System.Math.Clamp(blisterStations[bi], 1, rings.Count - 2)];
                double spanLen = Vec3.Distance(rings[System.Math.Max(0, blisterStations[bi] - 1)].Center, rings[System.Math.Min(rings.Count - 1, blisterStations[bi] + 1)].Center) * 0.42;
                foreach (int fi in flankIndices)
                {
                    if ((bi + fi) % 2 != 0) continue; // Organic rhythmic distribution!
                    Vec3 surfPt = st.Vertices[fi % ringCount];
                    Vec3 outward = (surfPt - st.Center).Normalized();
                    double rPod = System.Math.Clamp((surfPt - st.Center).Length * 0.22, 1.4, 5.2);
                    skinGeom.Add(new CylElement
                    {
                        Material = (bi % 2 == 0) ? spec.HullMaterial : spec.AccentMaterial,
                        Layer = spec.Layer,
                        Position = surfPt + outward * (rPod * 0.28),
                        Radius = rPod,
                        Length = System.Math.Max(rPod * 2.4, spanLen),
                        Segments = 14,
                        RotationDeg = new Vec3(90, 0, 0)
                    });
                }
            }
        }

        // 4. Optional Swept Organic Dorsal/Ventral Keel Fin
        if (spec.IncludeKeelFin && rings.Count >= 4)
        {
            int fStart = rings.Count / 3;
            int fEnd = rings.Count - 2;
            double finLen = Vec3.Distance(rings[fStart].Center, rings[fEnd].Center);
            Vec3 mid = (rings[fStart].Center + rings[fEnd].Center) * 0.5;
            double minY = rings.Skip(fStart).Take(fEnd - fStart + 1).Min(r => r.Vertices.Min(v => v.Y));
            double finH = System.Math.Clamp(finLen * 0.16, 3.0, 12.0);
            skinGeom.Add(new WedgeElement
            {
                Material = spec.AccentMaterial,
                Layer = spec.Layer,
                Position = new Vec3(mid.X, minY - finH * 0.36, mid.Z),
                Size = new Vec3(System.Math.Clamp(finLen * 0.04, 1.2, 3.4), finH, finLen * 0.85),
                RotationDeg = new Vec3(0, 180, 180)
            });
        }

        // 5. Derive Bolt-On Starship Hardpoint PT Mounts directly from the sculpted hull!
        if (spec.IncludeHardpointMounts)
        {
            var midRing = rings[rings.Count / 2];
            var aftRing = rings[(rings.Count * 2) / 3];
            var fwdRing = rings[System.Math.Max(1, rings.Count / 3)];

            double topAftY = aftRing.Vertices.Max(v => v.Y);
            double topFwdY = fwdRing.Vertices.Max(v => v.Y);
            double botMidY = midRing.Vertices.Min(v => v.Y);
            double minX = midRing.Vertices.Min(v => v.X);
            double maxX = midRing.Vertices.Max(v => v.X);

            mounts.Add(new PtElement { Name = StarshipHardpoints.Bridge, Position = new Vec3(aftRing.Center.X, topAftY, aftRing.Center.Z) });
            mounts.Add(new PtElement { Name = StarshipHardpoints.Engines, Position = sternTip });
            mounts.Add(new PtElement { Name = StarshipHardpoints.HangarBay, Position = new Vec3(midRing.Center.X, (midRing.Center.Y + botMidY) * 0.5, midRing.Center.Z) });
            mounts.Add(new PtElement { Name = StarshipHardpoints.ProwSpine, Position = bowTip });
            mounts.Add(new PtElement { Name = StarshipHardpoints.DorsalTurret1, Position = new Vec3(fwdRing.Center.X, topFwdY, fwdRing.Center.Z) });
            mounts.Add(new PtElement { Name = StarshipHardpoints.DorsalTurret2, Position = new Vec3(midRing.Center.X, midRing.Vertices.Max(v => v.Y), midRing.Center.Z) });
            mounts.Add(new PtElement { Name = StarshipHardpoints.VentralTurret, Position = new Vec3(midRing.Center.X, botMidY, midRing.Center.Z) });
            mounts.Add(new PtElement { Name = StarshipHardpoints.BroadsideLeft, Position = new Vec3(minX, midRing.Center.Y, midRing.Center.Z) });
            mounts.Add(new PtElement { Name = StarshipHardpoints.BroadsideRight, Position = new Vec3(maxX, midRing.Center.Y, midRing.Center.Z) });
            mounts.Add(new PtElement { Name = StarshipHardpoints.HabitatRing, Position = midRing.Center });
        }

        if (spec.PackageSkinAsSubmodel)
        {
            string sm = Sanitize(spec.SubmodelName, "organic_hull_skin");
            all.Add(new SubmodelBegin { Name = sm });
            all.AddRange(skinGeom);
            all.Add(new SubmodelEnd());
            all.Add(new RefElement { Target = "#" + sm, Layer = spec.Layer, Position = Vec3.Zero, RotationDeg = Vec3.Zero });
        }
        else
        {
            all.AddRange(skinGeom);
        }
        all.AddRange(mounts);

        return new SkinBuildResult(skinGeom, mounts, all);
    }

    /// <summary>
    /// Runs all 3 stages together (Lay Keel -> Set Ribs -> Wrap Hull Plates) for 1-click organic ship building
    /// or live Shipyard Studio preview!
    /// </summary>
    public static (KeelBuildResult Keel, RibBuildResult Ribs, SkinBuildResult Skin, List<TdcadElement> CombinedElements)
        BuildCompleteShipyard(StarshipKeelSpec keelSpec, StarshipRibSpec ribSpec, StarshipSkinSpec skinSpec)
    {
        var keel = LayKeel(keelSpec);
        var ribs = SetRibsOnKeel(keel.KeelStations, ribSpec);
        var skin = WrapHullPlates(ribs.Rings, skinSpec);

        var combined = new List<TdcadElement>();
        combined.AddRange(keel.Elements);
        combined.AddRange(ribs.Elements);
        combined.AddRange(skin.AllElements);
        return (keel, ribs, skin, combined);
    }

    private static string SelectPlateMaterial(StarshipSkinSpec spec, int stationIdx, int ringIdx, int ringCount)
    {
        return spec.SkinStyle switch
        {
            HullSkinStyle.ArmoredStrakeBands => (stationIdx % 2 == 0) ? spec.HullMaterial : spec.AccentMaterial,
            HullSkinStyle.BioLuminescentVeins =>
                (ringIdx == ringCount / 4 || ringIdx == (3 * ringCount) / 4)
                    ? spec.BioGlowMaterial
                    : ((stationIdx % 2 == 0) ? spec.HullMaterial : spec.AccentMaterial),
            HullSkinStyle.OverlappingBioScales => (ringIdx % 2 == 0) ? spec.HullMaterial : spec.AccentMaterial,
            _ => spec.HullMaterial
        };
    }

    private static void AddStructuralBeam(List<TdcadElement> els, Vec3 a, Vec3 b, double w, double h, string mat, string layer)
    {
        Vec3 delta = b - a;
        double len = delta.Length;
        if (len < 0.05) return;
        Vec3 dir = delta / len;
        Vec3 refV = System.Math.Abs(dir.Y) < 0.9 ? Vec3.UnitY : Vec3.UnitX;
        Vec3 right = Vec3.Cross(refV, dir).Normalized();
        Vec3 up = Vec3.Cross(dir, right).Normalized();
        Vec3 rot = Mat4.FromBasis((a + b) * 0.5, right, up, dir).ExtractEulerDeg();

        els.Add(new BoxElement
        {
            Material = mat,
            Layer = layer,
            Position = (a + b) * 0.5,
            Size = new Vec3(w, h, len * 1.03),
            RotationDeg = rot
        });
    }

    private static string Sanitize(string s, string fallback)
    {
        var chars = s.Trim().Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_').ToArray();
        string cleaned = new string(chars).Trim('_');
        return string.IsNullOrWhiteSpace(cleaned) ? fallback : cleaned;
    }
}
