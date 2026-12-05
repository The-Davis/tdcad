using Tdcad.Core.Document;
using Tdcad.Core.Math;

namespace Tdcad.Core.Modes;

public enum FuselageCrossSection
{
    StealthChine,
    Elliptical,
    Octagonal,
    BoxHull
}

public enum NoseConeStyle
{
    SharpPoint,
    ChiselStealth,
    BluntSensor
}

public enum FuselageArchetype
{
    AirSuperiority,
    Interceptor,
    SpaceViper,
    HeavyGunship
}

public sealed record FuselageStation(
    string Name,
    double Z,
    double Width,
    double Height,
    double CenterY);

public sealed class FuselageMountOptions
{
    public bool IncludeCockpit { get; set; } = true;
    public bool IncludeWings { get; set; } = true;
    public bool IncludeTail { get; set; } = true;
    public bool IncludeEngines { get; set; } = true;
    public bool IncludeIntakes { get; set; } = true;
    public bool IncludeLandingGear { get; set; } = true;
    public bool IncludeOrdnancePylons { get; set; } = true;
}

public sealed class FuselageSpec
{
    public string Name { get; set; } = "fighter_fuselage";
    public FuselageArchetype Archetype { get; set; } = FuselageArchetype.AirSuperiority;
    public FuselageCrossSection CrossSection { get; set; } = FuselageCrossSection.StealthChine;
    public NoseConeStyle NoseStyle { get; set; } = NoseConeStyle.SharpPoint;

    public double Length { get; set; } = 15.5;
    public double MaxWidth { get; set; } = 3.2;
    public double MaxHeight { get; set; } = 1.55;
    public double NoseLengthRatio { get; set; } = 0.34;   // 0.18..0.52
    public double TailTaperWidth { get; set; } = 0.68;    // 0.30..1.05 (wide for twin engine, narrow for single)
    public double TailTaperHeight { get; set; } = 0.62;   // 0.35..1.00
    public double NoseDroop { get; set; } = -0.35;        // vertical offset of nose tip relative to datum
    public double SpineRise { get; set; } = 0.22;         // dorsal spine rise behind cockpit
    public double DatumY { get; set; } = 1.50;            // centerline Y height above ground (Y=0)

    public string MainMaterial { get; set; } = "armor_white";
    public string BellyMaterial { get; set; } = "hull_dark";
    public string RadomeMaterial { get; set; } = "hull_gray";
    public string Layer { get; set; } = "outer_hull";
    public bool TwoToneBelly { get; set; } = true;
    public bool PackageAsSubmodel { get; set; } = false;

    public FuselageMountOptions Mounts { get; set; } = new();

    public static FuselageSpec FromArchetype(FuselageArchetype archetype) => archetype switch
    {
        FuselageArchetype.AirSuperiority => new FuselageSpec
        {
            Name = "fuselage_stealth",
            Archetype = archetype,
            CrossSection = FuselageCrossSection.StealthChine,
            NoseStyle = NoseConeStyle.SharpPoint,
            Length = 15.6,
            MaxWidth = 3.3,
            MaxHeight = 1.50,
            NoseLengthRatio = 0.34,
            TailTaperWidth = 0.72,
            TailTaperHeight = 0.60,
            NoseDroop = -0.32,
            SpineRise = 0.20,
            DatumY = 1.50,
            MainMaterial = "hull_gray",
            BellyMaterial = "hull_dark",
            RadomeMaterial = "hull_dark"
        },
        FuselageArchetype.Interceptor => new FuselageSpec
        {
            Name = "fuselage_interceptor",
            Archetype = archetype,
            CrossSection = FuselageCrossSection.Elliptical,
            NoseStyle = NoseConeStyle.SharpPoint,
            Length = 14.8,
            MaxWidth = 2.1,
            MaxHeight = 1.45,
            NoseLengthRatio = 0.38,
            TailTaperWidth = 0.56,
            TailTaperHeight = 0.68,
            NoseDroop = -0.25,
            SpineRise = 0.16,
            DatumY = 1.45,
            MainMaterial = "armor_white",
            BellyMaterial = "hull_gray",
            RadomeMaterial = "hull_dark"
        },
        FuselageArchetype.SpaceViper => new FuselageSpec
        {
            Name = "fuselage_viper",
            Archetype = archetype,
            CrossSection = FuselageCrossSection.Octagonal,
            NoseStyle = NoseConeStyle.ChiselStealth,
            Length = 12.8,
            MaxWidth = 2.6,
            MaxHeight = 1.60,
            NoseLengthRatio = 0.42,
            TailTaperWidth = 0.82,
            TailTaperHeight = 0.78,
            NoseDroop = -0.20,
            SpineRise = 0.28,
            DatumY = 1.40,
            MainMaterial = "armor_white",
            BellyMaterial = "hull_dark",
            RadomeMaterial = "accent_orange"
        },
        FuselageArchetype.HeavyGunship => new FuselageSpec
        {
            Name = "fuselage_gunship",
            Archetype = archetype,
            CrossSection = FuselageCrossSection.BoxHull,
            NoseStyle = NoseConeStyle.BluntSensor,
            Length = 17.4,
            MaxWidth = 4.2,
            MaxHeight = 2.40,
            NoseLengthRatio = 0.24,
            TailTaperWidth = 0.74,
            TailTaperHeight = 0.68,
            NoseDroop = -0.45,
            SpineRise = 0.25,
            DatumY = 1.85,
            MainMaterial = "hull_gray",
            BellyMaterial = "hull_dark",
            RadomeMaterial = "hull_dark"
        },
        _ => new FuselageSpec()
    };
}

public sealed record FuselageBuildResult(
    List<FuselageStation> Stations,
    List<GeometryElement> GeometryElements,
    List<PtElement> MountPoints,
    List<TdcadElement> AllDocumentElements);

/// <summary>
/// Resolves standard bolt-on mount point anchors (PT mount_*) from any TdcadDocument
/// so wings, cockpits, tails, engines, intakes, and landing gear can snap directly onto the fuselage.
/// </summary>
public static class AircraftHardpoints
{
    public const string NoseTip = "mount_nose_tip";
    public const string Cockpit = "mount_cockpit";
    public const string WingLeft = "mount_wing_L";
    public const string WingRight = "mount_wing_R";
    public const string IntakeLeft = "mount_intake_L";
    public const string IntakeRight = "mount_intake_R";
    public const string TailCenter = "mount_tail_center";
    public const string TailLeft = "mount_tail_L";
    public const string TailRight = "mount_tail_R";
    public const string EngineCenter = "mount_engine_center";
    public const string EngineLeft = "mount_engine_L";
    public const string EngineRight = "mount_engine_R";
    public const string GearNose = "mount_gear_nose";
    public const string GearMainLeft = "mount_gear_main_L";
    public const string GearMainRight = "mount_gear_main_R";
    public const string PylonCenter = "mount_pylon_center";

    public static Dictionary<string, Vec3> FindMounts(TdcadDocument doc)
    {
        var map = new Dictionary<string, Vec3>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in doc.Lines)
        {
            if (line.SubmodelScope is not null) continue;
            if (line.Element is PtElement pt)
                map[pt.Name] = pt.Position;
        }
        return map;
    }

    public static bool TryGet(TdcadDocument doc, string mountName, out Vec3 pos) =>
        FindMounts(doc).TryGetValue(mountName, out pos);
}

public static class AircraftFuselageBuilder
{
    /// <summary>
    /// Computes the ordered longitudinal cross-section stations from nose (+Z) to tail (-Z).
    /// Exposed publicly so UI dialogs can render a live Side/Top/Section preview before inserting!
    /// </summary>
    public static List<FuselageStation> BuildStations(FuselageSpec spec)
    {
        double len = System.Math.Max(4.0, spec.Length);
        double w = System.Math.Max(0.6, spec.MaxWidth);
        double h = System.Math.Max(0.4, spec.MaxHeight);
        double noseRatio = System.Math.Clamp(spec.NoseLengthRatio, 0.16, 0.52);
        double tailW = System.Math.Clamp(spec.TailTaperWidth, 0.25, 1.10);
        double tailH = System.Math.Clamp(spec.TailTaperHeight, 0.30, 1.05);

        double zNose = len * 0.5;
        double zTail = -len * 0.5;
        double noseLen = len * noseRatio;
        double bodyLen = len - noseLen;

        double zRadomeMid = zNose - noseLen * 0.45;
        double zCockpitFwd = zNose - noseLen;
        double zCockpitAft = zCockpitFwd - bodyLen * 0.24;
        double zMidBody = zCockpitFwd - bodyLen * 0.52;
        double zEngineDeck = zCockpitFwd - bodyLen * 0.80;

        double y0 = spec.DatumY;
        double tipW = spec.NoseStyle switch
        {
            NoseConeStyle.SharpPoint => 0.0,
            NoseConeStyle.ChiselStealth => w * 0.26,
            NoseConeStyle.BluntSensor => w * 0.32,
            _ => 0.0
        };
        double tipH = spec.NoseStyle switch
        {
            NoseConeStyle.SharpPoint => 0.0,
            NoseConeStyle.ChiselStealth => h * 0.12,
            NoseConeStyle.BluntSensor => h * 0.34,
            _ => 0.0
        };

        return
        [
            new("NoseTip",    zNose,       tipW,        tipH,         y0 + spec.NoseDroop),
            new("RadomeMid",  zRadomeMid,  w * 0.48,    h * 0.56,     y0 + spec.NoseDroop * 0.45),
            new("CockpitFwd", zCockpitFwd, w * 0.78,    h * 0.84,     y0),
            new("CockpitAft", zCockpitAft, w * 0.96,    h * 1.00,     y0 + spec.SpineRise * 0.65),
            new("MidBody",    zMidBody,    w * 1.00,    h * 0.98,     y0 + spec.SpineRise),
            new("EngineDeck", zEngineDeck, w * (0.5 + tailW * 0.45), h * (0.5 + tailH * 0.42), y0 + spec.SpineRise * 0.45),
            new("TailEnd",    zTail,       w * tailW,   h * tailH,    y0)
        ];
    }

    /// <summary>
    /// Returns the normalized 2D cross-section ring (X in [-0.5, 0.5], Y in [-0.5, 0.5])
    /// wound counter-clockwise when viewed from +Z looking toward -Z.
    /// Every cross-section uses a consistent ring vertex count per profile so adjacent stations loft cleanly!
    /// </summary>
    public static List<Vec2> GetNormalizedRing(FuselageCrossSection style)
    {
        switch (style)
        {
            case FuselageCrossSection.StealthChine:
                // 8-vertex crisp stealth chined profile (wide sharp side chines, flat radar-deflecting belly, faceted top)
                return
                [
                    new( 0.00,  0.50), // 0 top ridge
                    new(-0.30,  0.34), // 1 upper left shoulder
                    new(-0.50, -0.05), // 2 left sharp chine
                    new(-0.34, -0.44), // 3 lower left belly edge
                    new( 0.00, -0.50), // 4 belly centerline
                    new( 0.34, -0.44), // 5 lower right belly edge
                    new( 0.50, -0.05), // 6 right sharp chine
                    new( 0.30,  0.34)  // 7 upper right shoulder
                ];

            case FuselageCrossSection.Octagonal:
                return
                [
                    new( 0.22,  0.50),
                    new(-0.22,  0.50),
                    new(-0.50,  0.20),
                    new(-0.50, -0.20),
                    new(-0.24, -0.50),
                    new( 0.24, -0.50),
                    new( 0.50, -0.20),
                    new( 0.50,  0.20)
                ];

            case FuselageCrossSection.BoxHull:
                // Rugged gunship / dropship beveled tactical box
                return
                [
                    new( 0.36,  0.50),
                    new(-0.36,  0.50),
                    new(-0.50,  0.32),
                    new(-0.50, -0.34),
                    new(-0.38, -0.50),
                    new( 0.38, -0.50),
                    new( 0.50, -0.34),
                    new( 0.50,  0.32)
                ];

            case FuselageCrossSection.Elliptical:
            default:
            {
                const int n = 12;
                var ring = new List<Vec2>(n);
                for (int i = 0; i < n; i++)
                {
                    // Start at top (pi/2) going CCW toward -X (+pi/2 .. +5pi/2)
                    double ang = System.Math.PI * 0.5 + 2.0 * System.Math.PI * i / n;
                    ring.Add(new Vec2(System.Math.Cos(ang) * 0.5, System.Math.Sin(ang) * 0.5));
                }
                return ring;
            }
        }
    }

    public static FuselageBuildResult Build(FuselageSpec spec)
    {
        var stations = BuildStations(spec);
        var normRing = GetNormalizedRing(spec.CrossSection);
        int ringCount = normRing.Count;

        // Compute 3D vertices for each station ring
        var rings = new List<Vec3[]>(stations.Count);
        foreach (var st in stations)
        {
            var pts = new Vec3[ringCount];
            for (int i = 0; i < ringCount; i++)
            {
                pts[i] = new Vec3(
                    normRing[i].X * st.Width,
                    st.CenterY + normRing[i].Y * st.Height,
                    st.Z);
            }
            rings.Add(pts);
        }

        var geom = new List<GeometryElement>();

        // 1. Loft between each consecutive pair of stations
        for (int s = 0; s < stations.Count - 1; s++)
        {
            var stA = stations[s];
            var stB = stations[s + 1];
            var rA = rings[s];
            var rB = rings[s + 1];
            bool isPointTip = s == 0 && spec.NoseStyle == NoseConeStyle.SharpPoint;
            bool isRadome = s == 0;

            for (int i = 0; i < ringCount; i++)
            {
                int next = (i + 1) % ringCount;
                double avgNormY = (normRing[i].Y + normRing[next].Y) * 0.5;
                string mat = ChoosePanelMaterial(spec, isRadome, avgNormY);

                if (isPointTip)
                {
                    // Converge cleanly to single nose tip point (outward normal facing forward/outward)
                    Vec3 tip = new(0, stA.CenterY, stA.Z);
                    geom.Add(new TriElement
                    {
                        Material = mat,
                        Layer = spec.Layer,
                        P1 = tip,
                        P2 = rB[i],
                        P3 = rB[next]
                    });
                }
                else
                {
                    // Quad panel between front station rA and aft station rB
                    geom.Add(new QuadElement
                    {
                        Material = mat,
                        Layer = spec.Layer,
                        P1 = rA[i],
                        P2 = rB[i],
                        P3 = rB[next],
                        P4 = rA[next]
                    });
                }
            }
        }

        // 2. Nose cap if blunt/chisel (non-point)
        if (spec.NoseStyle != NoseConeStyle.SharpPoint)
        {
            var frontRing = rings[0];
            Vec3 frontCenter = new(0, stations[0].CenterY, stations[0].Z);
            for (int i = 0; i < ringCount; i++)
            {
                int next = (i + 1) % ringCount;
                geom.Add(new TriElement
                {
                    Material = spec.RadomeMaterial,
                    Layer = spec.Layer,
                    P1 = frontCenter,
                    P2 = frontRing[next],
                    P3 = frontRing[i]
                });
            }
        }

        // 3. Aft engine bulkhead cap at tail station
        var tailRing = rings[^1];
        Vec3 tailCenter = new(0, stations[^1].CenterY, stations[^1].Z);
        for (int i = 0; i < ringCount; i++)
        {
            int next = (i + 1) % ringCount;
            geom.Add(new TriElement
            {
                Material = spec.BellyMaterial,
                Layer = spec.Layer,
                P1 = tailCenter,
                P2 = tailRing[i],
                P3 = tailRing[next]
            });
        }

        // 4. Compute exact surface-hugging bolt-on hardpoint sockets (PT elements)
        var mounts = BuildMountPoints(spec, stations);

        // 5. Assemble document element list (either raw editable lines or tidy inline SUBMODEL + REF + outer mounts)
        var allElements = new List<TdcadElement>();
        if (spec.PackageAsSubmodel)
        {
            string smName = SanitizeIdentifier(spec.Name, "fighter_fuselage");
            allElements.Add(new SubmodelBegin { Name = smName });
            allElements.AddRange(geom);
            allElements.Add(new SubmodelEnd());
            allElements.Add(new RefElement
            {
                Target = $"#{smName}",
                Position = Vec3.Zero,
                Layer = spec.Layer
            });
        }
        else
        {
            allElements.AddRange(geom);
        }

        // Mount points always live in the main model scope so AircraftHardpoints can discover them immediately!
        allElements.AddRange(mounts);

        return new FuselageBuildResult(stations, geom, mounts, allElements);
    }

    private static List<PtElement> BuildMountPoints(FuselageSpec spec, List<FuselageStation> stations)
    {
        var mounts = new List<PtElement>();
        var stNose = stations[0];
        var stRadome = stations[1];
        var stCockpitFwd = stations[2];
        var stCockpitAft = stations[3];
        var stMid = stations[4];
        var stEng = stations[5];
        var stTail = stations[6];

        mounts.Add(new PtElement { Name = AircraftHardpoints.NoseTip, Position = new Vec3(0, stNose.CenterY, stNose.Z) });

        if (spec.Mounts.IncludeCockpit)
        {
            double z = (stCockpitFwd.Z + stCockpitAft.Z) * 0.5;
            double topY = ((stCockpitFwd.CenterY + stCockpitFwd.Height * 0.5) +
                           (stCockpitAft.CenterY + stCockpitAft.Height * 0.5)) * 0.5;
            mounts.Add(new PtElement { Name = AircraftHardpoints.Cockpit, Position = new Vec3(0, topY, z) });
        }

        if (spec.Mounts.IncludeWings)
        {
            // Place wing root sockets right on the mid-body left/right chine flank
            double chineY = spec.CrossSection == FuselageCrossSection.StealthChine
                ? stMid.CenterY - stMid.Height * 0.05
                : stMid.CenterY;
            double wingX = stMid.Width * 0.48;
            double wingZ = (stCockpitAft.Z + stMid.Z) * 0.5;
            mounts.Add(new PtElement { Name = AircraftHardpoints.WingLeft, Position = new Vec3(-wingX, chineY, wingZ) });
            mounts.Add(new PtElement { Name = AircraftHardpoints.WingRight, Position = new Vec3(wingX, chineY, wingZ) });
        }

        if (spec.Mounts.IncludeIntakes)
        {
            double intakeX = stCockpitFwd.Width * 0.48;
            double intakeY = stCockpitFwd.CenterY - stCockpitFwd.Height * 0.08;
            mounts.Add(new PtElement { Name = AircraftHardpoints.IntakeLeft, Position = new Vec3(-intakeX, intakeY, stCockpitFwd.Z) });
            mounts.Add(new PtElement { Name = AircraftHardpoints.IntakeRight, Position = new Vec3(intakeX, intakeY, stCockpitFwd.Z) });
        }

        if (spec.Mounts.IncludeTail)
        {
            double z = (stEng.Z + stTail.Z) * 0.5;
            double topY = ((stEng.CenterY + stEng.Height * 0.48) + (stTail.CenterY + stTail.Height * 0.48)) * 0.5;
            double tailSideX = (stEng.Width + stTail.Width) * 0.20;
            mounts.Add(new PtElement { Name = AircraftHardpoints.TailCenter, Position = new Vec3(0, topY, z) });
            mounts.Add(new PtElement { Name = AircraftHardpoints.TailLeft, Position = new Vec3(-tailSideX, topY - 0.05, z) });
            mounts.Add(new PtElement { Name = AircraftHardpoints.TailRight, Position = new Vec3(tailSideX, topY - 0.05, z) });
        }

        if (spec.Mounts.IncludeEngines)
        {
            mounts.Add(new PtElement { Name = AircraftHardpoints.EngineCenter, Position = new Vec3(0, stTail.CenterY, stTail.Z) });
            double engSepX = stTail.Width * 0.26;
            mounts.Add(new PtElement { Name = AircraftHardpoints.EngineLeft, Position = new Vec3(-engSepX, stTail.CenterY, stTail.Z) });
            mounts.Add(new PtElement { Name = AircraftHardpoints.EngineRight, Position = new Vec3(engSepX, stTail.CenterY, stTail.Z) });
        }

        if (spec.Mounts.IncludeLandingGear)
        {
            double noseGearY = stRadome.CenterY - stRadome.Height * 0.48;
            double mainGearY = stMid.CenterY - stMid.Height * 0.48;
            double mainGearX = stMid.Width * 0.34;
            mounts.Add(new PtElement { Name = AircraftHardpoints.GearNose, Position = new Vec3(0, noseGearY, stRadome.Z) });
            mounts.Add(new PtElement { Name = AircraftHardpoints.GearMainLeft, Position = new Vec3(-mainGearX, mainGearY, stMid.Z) });
            mounts.Add(new PtElement { Name = AircraftHardpoints.GearMainRight, Position = new Vec3(mainGearX, mainGearY, stMid.Z) });
        }

        if (spec.Mounts.IncludeOrdnancePylons)
        {
            double bellyY = stMid.CenterY - stMid.Height * 0.50;
            mounts.Add(new PtElement { Name = AircraftHardpoints.PylonCenter, Position = new Vec3(0, bellyY, stMid.Z) });
        }

        return mounts;
    }

    private static string ChoosePanelMaterial(FuselageSpec spec, bool isRadome, double avgNormY)
    {
        if (isRadome) return spec.RadomeMaterial;
        if (spec.TwoToneBelly && avgNormY < -0.10) return spec.BellyMaterial;
        return spec.MainMaterial;
    }

    private static string SanitizeIdentifier(string name, string fallback)
    {
        var chars = name.Trim().Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_').ToArray();
        string s = new string(chars).Trim('_');
        return string.IsNullOrWhiteSpace(s) ? fallback : s;
    }
}
