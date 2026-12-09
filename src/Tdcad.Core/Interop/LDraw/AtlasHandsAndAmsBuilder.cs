using System.Globalization;
using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

/// <summary>Per-finger articulation state (0.0 = fully open splayed hand, 1.0 = tight clenched battle-fist).</summary>
public readonly record struct AtlasHandFingerPose(
    double IndexCurl  = 0.86,
    double MiddleCurl = 0.90,
    double RingCurl   = 0.93,
    double PinkyCurl  = 0.96,
    double ThumbCurl  = 0.82)
{
    public static readonly AtlasHandFingerPose ClenchedFist = new(0.88, 0.92, 0.95, 0.98, 0.85);
    public static readonly AtlasHandFingerPose RelaxedGrip  = new(0.45, 0.50, 0.55, 0.60, 0.42);
    public static readonly AtlasHandFingerPose OpenHand     = new(0.08, 0.10, 0.12, 0.15, 0.12);
}

public sealed record AtlasHandsAndAmsBuildReport(
    string AmsPath,
    string LeftHandPath,
    string RightHandPath,
    string TexturesDirectory,
    int NewTextureFilesGenerated,
    int AmsElements,
    int AmsRadarElements,
    int HandElementsPerSide);

/// <summary>
/// Builds the high-resolution, darker-metallic modernized Anti-Missile System (<c>AtlasMW4-AMS_Modernized.tdcad</c>)
/// and showcase articulated armored Battle-Fists (<c>AtlasMW4-LHand_Modernized.tdcad</c> and
/// <c>AtlasMW4-RHand_Modernized.tdcad</c>) for the 100-ton <b>AS7-D Atlas Assault BattleMech</b>.
/// <para>
/// <list type="bullet">
///   <item><b>Anti-Missile System (<c>AMS_Modernized</c>):</b> Dark charcoal-slate CIWS defense housing with amber caution striping, 5-barrel high-speed interceptor battery with perforated shrouds &amp; bronze recoil rings, dual ammo drum inspection caps, and an articulated top millimeter-wave tracking radar turret (<c>#atlas_ams_radar</c>) with glowing cyan optical sensor</item>
///   <item><b>Showcase Battle-Fists (<c>LHand_Modernized</c> &amp; <c>RHand_Modernized</c>):</b> Darker blackened gunmetal/titanium dorsal carapace (<c>atlas_hand_dark_armor.png</c>) with bright battle-worn strike ridges, 4 anatomically graduated 3-phalanx articulated fingers (12 exposed bronze knuckle hinge pins per hand) + 2-phalanx opposable armored thumb, driven by true hierarchical finger-curl kinematics (<see cref="AtlasHandFingerPose"/>)</item>
/// </list>
/// </para>
/// </summary>
public static class AtlasHandsAndAmsBuilder
{
    public const string AmsFileName       = "AtlasMW4-AMS_Modernized.tdcad";
    public const string LeftHandFileName  = "AtlasMW4-LHand_Modernized.tdcad";
    public const string RightHandFileName = "AtlasMW4-RHand_Modernized.tdcad";

    /// <summary>Exact local mount of <c>AMS_Modernized</c> on the outer-aft flank of <c>AtlasMW4-ULLeg_Modernized</c>.</summary>
    public static readonly Vec3 AmsMountInLeftUpperLeg = new(2.58, -0.35, -0.58);

    /// <summary>Exact world mounts of <c>LHand_Modernized</c> &amp; <c>RHand_Modernized</c> locked onto <c>LowerArm_Modernized</c> wrists.</summary>
    public static readonly Vec3 LeftHandMountInAtlas  = new( 4.3249, -2.7550, 0.9065);
    public static readonly Vec3 RightHandMountInAtlas = new(-4.3001, -2.7550, 0.9065);

    public static AtlasHandsAndAmsBuildReport BuildHandsAndAms(
        string atlasModelDir,
        bool updateParentFiles = true,
        AtlasHandFingerPose? fingerPose = null)
    {
        Directory.CreateDirectory(atlasModelDir);
        string texDir = Path.Combine(atlasModelDir, "textures");
        int newTex = IndustrialTextureGenerator.GenerateAtlasHandsAndAmsTextures(texDir);

        var pose = fingerPose ?? AtlasHandFingerPose.ClenchedFist;

        string amsPath = Path.Combine(atlasModelDir, AmsFileName);
        var (amsSrc, amsEls, radarEls) = BuildAmsTdcad();
        File.WriteAllText(amsPath, amsSrc, Encoding.UTF8);

        string leftPath = Path.Combine(atlasModelDir, LeftHandFileName);
        var (leftSrc, handEls) = BuildHandTdcad(isLeft: true, pose);
        File.WriteAllText(leftPath, leftSrc, Encoding.UTF8);

        string rightPath = Path.Combine(atlasModelDir, RightHandFileName);
        var (rightSrc, _) = BuildHandTdcad(isLeft: false, pose);
        File.WriteAllText(rightPath, rightSrc, Encoding.UTF8);

        if (updateParentFiles)
        {
            UpdateUpperLegAmsRef(Path.Combine(atlasModelDir, AtlasUpperLegBuilder.LeftUpperLegFileName));
            UpdateRootAtlasHandRefs(Path.Combine(atlasModelDir, "AtlasMW4.tdcad"));
        }

        return new AtlasHandsAndAmsBuildReport(
            amsPath,
            leftPath,
            rightPath,
            texDir,
            newTex,
            amsEls,
            radarEls,
            handEls);
    }

    /// <summary>Generates a custom finger-posed hand file (used by <see cref="FilmStudio.AtlasMechRig"/>).</summary>
    public static void WritePosedHand(string outputPath, bool isLeft, AtlasHandFingerPose pose)
    {
        var (src, _) = BuildHandTdcad(isLeft, pose);
        File.WriteAllText(outputPath, src, Encoding.UTF8);
    }

    private static void UpdateUpperLegAmsRef(string ulLegPath)
    {
        if (!File.Exists(ulLegPath)) return;
        var lines = File.ReadAllLines(ulLegPath);
        var outLines = new List<string>(lines.Length);
        foreach (string raw in lines)
        {
            if (raw.Contains("REF AtlasMW4-AMS.tdcad ", StringComparison.OrdinalIgnoreCase) ||
                raw.Contains($"REF {AmsFileName} ", StringComparison.OrdinalIgnoreCase))
            {
                outLines.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "REF {0} POS {1:0.####} {2:0.####} {3:0.####} LAYER atlasmw4_ams",
                    AmsFileName, AmsMountInLeftUpperLeg.X, AmsMountInLeftUpperLeg.Y, AmsMountInLeftUpperLeg.Z));
                continue;
            }
            outLines.Add(raw);
        }
        File.WriteAllText(ulLegPath, string.Join(Environment.NewLine, outLines) + Environment.NewLine, Encoding.UTF8);
    }

    private static void UpdateRootAtlasHandRefs(string rootPath)
    {
        if (!File.Exists(rootPath)) return;
        var lines = File.ReadAllLines(rootPath);
        var outLines = new List<string>(lines.Length);
        foreach (string raw in lines)
        {
            if (raw.Contains("REF AtlasMW4-LHand.tdcad ", StringComparison.OrdinalIgnoreCase) ||
                raw.Contains($"REF {LeftHandFileName} ", StringComparison.OrdinalIgnoreCase))
            {
                outLines.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "REF {0} POS {1:0.####} {2:0.####} {3:0.####} LAYER atlasmw4_lhand",
                    LeftHandFileName, LeftHandMountInAtlas.X, LeftHandMountInAtlas.Y, LeftHandMountInAtlas.Z));
                continue;
            }
            if (raw.Contains("REF AtlasMW4-RHand.tdcad ", StringComparison.OrdinalIgnoreCase) ||
                raw.Contains($"REF {RightHandFileName} ", StringComparison.OrdinalIgnoreCase))
            {
                outLines.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "REF {0} POS {1:0.####} {2:0.####} {3:0.####} LAYER atlasmw4_rhand",
                    RightHandFileName, RightHandMountInAtlas.X, RightHandMountInAtlas.Y, RightHandMountInAtlas.Z));
                continue;
            }
            outLines.Add(raw);
        }
        File.WriteAllText(rootPath, string.Join(Environment.NewLine, outLines) + Environment.NewLine, Encoding.UTF8);
    }

    // =========================================================================
    // PART A: EYE-CATCHING DARK-METALLIC ANTI-MISSILE SYSTEM (AtlasMW4-AMS)
    // =========================================================================
    private static (string Source, int TotalElements, int RadarElements) BuildAmsTdcad()
    {
        const string layerHull    = "atlas_ams_hull";
        const string layerBarrels = "atlas_ams_barrels";
        const string layerRadar   = "atlas_ams_radar";

        var doc = new TdcadDocument { Unit = "meters" };
        void AddMat(string name, Color4 col, float rough, float metal, float emissive = 0f, string? tex = null)
        {
            var m = new MaterialDef { Name = name, Color = col, Roughness = rough, Metallic = metal, Emissive = emissive, TexturePath = tex };
            doc.Materials[name] = m;
            doc.Lines.Add(new DocumentLine { Element = m });
        }

        AddMat("am_dark",   new Color4(0.96f, 0.97f, 0.99f, 1f), 0.36f, 0.78f, 0f, "textures/atlas_ams_dark_steel.png");
        AddMat("am_slate",  new Color4(0.92f, 0.94f, 0.98f, 1f), 0.40f, 0.72f, 0f, "textures/atlas_armor_slate.png");
        AddMat("am_gear",   new Color4(0.94f, 0.94f, 0.96f, 1f), 0.34f, 0.86f, 0f, "textures/atlas_mech_gear_steel.png");
        AddMat("am_louver", new Color4(0.94f, 0.95f, 0.98f, 1f), 0.42f, 0.74f, 0f, "textures/atlas_shin_louver.png");
        AddMat("am_steel",  new Color4(0.34f, 0.36f, 0.40f, 1f), 0.28f, 0.88f);
        AddMat("am_iron",   new Color4(0.14f, 0.15f, 0.17f, 1f), 0.48f, 0.82f);
        AddMat("am_bore",   new Color4(0.05f, 0.05f, 0.06f, 1f), 0.88f, 0.20f);
        AddMat("am_chrome", new Color4(0.84f, 0.87f, 0.92f, 1f), 0.12f, 0.96f);
        AddMat("am_bronze", new Color4(0.68f, 0.48f, 0.26f, 1f), 0.26f, 0.88f);
        AddMat("am_cyan",   new Color4(0.18f, 0.88f, 1.00f, 1f), 0.12f, 0.10f, 2.20f);
        AddMat("am_amber",  new Color4(1.00f, 0.62f, 0.12f, 1f), 0.14f, 0.10f, 1.80f);

        foreach (string l in new[] { layerHull, layerBarrels, layerRadar })
        {
            doc.Layers[l] = new LayerDef { Name = l };
            doc.Lines.Add(new DocumentLine { Element = doc.Layers[l] });
        }

        int totalEls = 0, radarEls = 0;
        void AddRoot(GeometryElement el, string layer = layerHull)
        {
            el.Layer = layer;
            doc.Lines.Add(new DocumentLine { Element = el });
            totalEls++;
        }

        // 1. ARTICULATED TOP MILLIMETER-WAVE TRACKING RADAR & EO SENSOR (#atlas_ams_radar)
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "atlas_ams_radar" } });
        void AddRadar(GeometryElement el)
        {
            el.Layer = layerRadar;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "atlas_ams_radar" });
            radarEls++;
        }
        AddRadar(new CylElement { Material = "am_gear",   Position = new Vec3(0, 0.06, 0), Radius = 0.26, Length = 0.14, Segments = 18 });
        AddRadar(new CylElement { Material = "am_bronze", Position = new Vec3(0, 0.15, 0), Radius = 0.22, Length = 0.06, Segments = 18 });
        AddRadar(new BoxElement { Material = "am_iron",   Position = new Vec3(0, 0.30, -0.02), Size = new Vec3(0.38, 0.26, 0.34) });
        // Angled millimeter-wave phased-array radar face + glowing cyan optical missile-tracker eye!
        AddRadar(new BoxElement { Material = "am_slate",  Position = new Vec3(0, 0.36,  0.14), Size = new Vec3(0.42, 0.26, 0.08), RotationDeg = new Vec3(-18, 0, 0) });
        AddRadar(new CylElement { Material = "am_steel",  Position = new Vec3(0.10, 0.34, 0.18), Radius = 0.075, Length = 0.08, Segments = 14, RotationDeg = new Vec3(72, 0, 0) });
        AddRadar(new CylElement { Material = "am_cyan",   Position = new Vec3(0.10, 0.35, 0.22), Radius = 0.052, Length = 0.04, Segments = 14, RotationDeg = new Vec3(72, 0, 0) });
        AddRadar(new CylElement { Material = "am_amber",  Position = new Vec3(-0.12, 0.38, 0.18), Radius = 0.036, Length = 0.04, Segments = 10, RotationDeg = new Vec3(72, 0, 0) });
        // Mini targeting whip antenna atop radar turret
        AddRadar(new CylElement { Material = "am_chrome", Position = new Vec3(-0.14, 0.58, -0.10), Radius = 0.012, Length = 0.36, Segments = 8, RotationDeg = new Vec3(-12, 0, 8) });
        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        AddRoot(new RefElement { Target = "#atlas_ams_radar", Position = new Vec3(0.06, 0.78, -0.08) }, layerRadar);

        // 2. DARK CHARCOAL-STEEL ARMORED AMMO FEED DRUM & CIWS DEFENSE HOUSING
        // Main dark metallic magazine hull (`atlas_ams_dark_steel.png`)
        AddRoot(new BoxElement { Material = "am_dark",  Position = new Vec3( 0.06, 0.00, -0.14), Size = new Vec3(0.76, 1.50, 1.18) }, layerHull);
        // Chamfered top, bottom & rear armor cowls
        AddRoot(new BoxElement { Material = "am_slate", Position = new Vec3( 0.06, 0.74, -0.16), Size = new Vec3(0.68, 0.14, 1.06) }, layerHull);
        AddRoot(new BoxElement { Material = "am_iron",  Position = new Vec3( 0.06, -0.76, -0.14), Size = new Vec3(0.68, 0.14, 1.04) }, layerHull);
        AddRoot(new BoxElement { Material = "am_dark",  Position = new Vec3( 0.06, 0.00, -0.76), Size = new Vec3(0.66, 1.32, 0.16) }, layerHull);
        // Inner mounting rail clamping straight onto AtlasMW4-ULLeg's hardpoint pylon (-X side!)
        AddRoot(new BoxElement { Material = "am_steel", Position = new Vec3(-0.34, 0.00, -0.10), Size = new Vec3(0.14, 1.24, 0.86) }, layerHull);

        // Outer-flank circular armored ammo drum hatch + recessed cooling louver vent!
        AddRoot(new CylElement { Material = "am_gear",   Position = new Vec3(0.45, -0.22, -0.20), Radius = 0.34, Length = 0.12, Segments = 20, RotationDeg = new Vec3(0, 0, 90) }, layerHull);
        AddRoot(new CylElement { Material = "am_bronze", Position = new Vec3(0.50, -0.22, -0.20), Radius = 0.22, Length = 0.08, Segments = 18, RotationDeg = new Vec3(0, 0, 90) }, layerHull);
        AddRoot(new CylElement { Material = "am_chrome", Position = new Vec3(0.54, -0.22, -0.20), Radius = 0.07, Length = 0.06, Segments = 6,  RotationDeg = new Vec3(0, 0, 90) }, layerHull);
        AddRoot(new BoxElement { Material = "am_louver", Position = new Vec3(0.46,  0.40, -0.20), Size = new Vec3(0.06, 0.48, 0.74) }, layerHull);

        // 3. 5-BARREL HIGH-SPEED INTERCEPTOR BATTERY (+Z Forward!)
        AddRoot(new BoxElement { Material = "am_iron",   Position = new Vec3(0.06, 0.02, 0.48), Size = new Vec3(0.54, 1.42, 0.18) }, layerBarrels);
        // Twin vertical gleaming chrome barrel-stabilizer rails flanking the 5-barrel bank (top & bottom tie-rods!)
        foreach (int bSide in new[] { -1, 1 })
        {
            AddRoot(new CylElement { Material = "am_chrome", Position = new Vec3(0.06 + bSide * 0.22,  0.54, 0.76), Radius = 0.024, Length = 0.54, Segments = 10, RotationDeg = new Vec3(90, 0, 0) }, layerBarrels);
            AddRoot(new CylElement { Material = "am_chrome", Position = new Vec3(0.06 + bSide * 0.22, -0.50, 0.76), Radius = 0.024, Length = 0.54, Segments = 10, RotationDeg = new Vec3(90, 0, 0) }, layerBarrels);
            AddRoot(new BoxElement { Material = "am_steel",  Position = new Vec3(0.06 + bSide * 0.22,  0.02, 0.94), Size = new Vec3(0.07, 1.32, 0.07) }, layerBarrels);
        }
        // 5 Machined Interceptor Barrels w/ Perforated Shrouds, Bronze Collars & Flash Suppressors!
        for (int b = 0; b < 5; b++)
        {
            double by = 0.54 - b * 0.26;
            AddRoot(new CylElement { Material = "am_steel",  Position = new Vec3(0.06, by, 0.72), Radius = 0.095, Length = 0.42, Segments = 16, RotationDeg = new Vec3(90, 0, 0) }, layerBarrels);
            AddRoot(new CylElement { Material = "am_iron",   Position = new Vec3(0.06, by, 0.96), Radius = 0.074, Length = 0.44, Segments = 16, RotationDeg = new Vec3(90, 0, 0) }, layerBarrels);
            AddRoot(new CylElement { Material = "am_bronze", Position = new Vec3(0.06, by, 0.86), Radius = 0.104, Length = 0.05, Segments = 16, RotationDeg = new Vec3(90, 0, 0) }, layerBarrels);
            AddRoot(new CylElement { Material = "am_gear",   Position = new Vec3(0.06, by, 1.18), Radius = 0.092, Length = 0.12, Segments = 14, RotationDeg = new Vec3(90, 0, 0) }, layerBarrels);
            AddRoot(new CylElement { Material = "am_bore",   Position = new Vec3(0.06, by, 1.23), Radius = 0.062, Length = 0.05, Segments = 12, RotationDeg = new Vec3(90, 0, 0) }, layerBarrels);
        }

        // Rigging Anchors
        AddRoot(new PtElement { Name = "ams_mount_origin",  Position = Vec3.Zero }, layerHull);
        AddRoot(new PtElement { Name = "ams_radar_pivot",   Position = new Vec3(0.06, 0.78, -0.08) }, layerRadar);
        AddRoot(new PtElement { Name = "ams_battery_muzzle",Position = new Vec3(0.06, 0.02,  1.26) }, layerBarrels);

        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# AS7-D ATLAS ASSAULT BATTLEMECH — MODERNIZED ANTI-MISSILE SYSTEM (AMS)");
        sb.AppendLine("# Dark Charcoal-Steel CIWS Defense Pod | 5-Barrel Interceptor Battery + Radar");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var line in doc.Lines)
        {
            if (line.Element is null) continue;
            string indent = line.SubmodelScope is not null ? "  " : "";
            sb.AppendLine(TdcadSerializer.SerializeElement(line.Element, indent: indent));
        }
        return (sb.ToString(), totalEls, radarEls);
    }

    // =========================================================================
    // PART B: SHOWCASE DARK-METALLIC ARTICULATED BATTLE-FISTS (LHand & RHand)
    // =========================================================================
    private static (string Source, int TotalElements) BuildHandTdcad(bool isLeft, AtlasHandFingerPose pose)
    {
        double s = isLeft ? 1.0 : -1.0; // +1 = Left (+X outer dorsal carapace, -X inner palm), -1 = Right mirror!

        string layerPalm    = isLeft ? "atlas_lhand_palm"    : "atlas_rhand_palm";
        string layerFingers = isLeft ? "atlas_lhand_fingers" : "atlas_rhand_fingers";
        string layerMech    = isLeft ? "atlas_lhand_mech"    : "atlas_rhand_mech";

        var doc = new TdcadDocument { Unit = "meters" };
        void AddMat(string name, Color4 col, float rough, float metal, float emissive = 0f, string? tex = null)
        {
            var m = new MaterialDef { Name = name, Color = col, Roughness = rough, Metallic = metal, Emissive = emissive, TexturePath = tex };
            doc.Materials[name] = m;
            doc.Lines.Add(new DocumentLine { Element = m });
        }

        // Darker, high-contrast Battle-Fist PBR Palette (stands out dramatically against khaki gauntlets!)
        AddMat("af_dark",    new Color4(0.95f, 0.96f, 0.98f, 1f), 0.36f, 0.78f, 0f, "textures/atlas_hand_dark_armor.png");
        AddMat("af_knuckle", new Color4(0.96f, 0.97f, 0.99f, 1f), 0.32f, 0.84f, 0f, "textures/atlas_hand_knuckle_steel.png");
        AddMat("af_gear",    new Color4(0.92f, 0.93f, 0.96f, 1f), 0.34f, 0.86f, 0f, "textures/atlas_mech_gear_steel.png");
        AddMat("af_slate",   new Color4(0.74f, 0.77f, 0.82f, 1f), 0.40f, 0.74f, 0f, "textures/atlas_armor_slate.png");
        AddMat("af_steel",   new Color4(0.32f, 0.34f, 0.38f, 1f), 0.28f, 0.88f);
        AddMat("af_iron",    new Color4(0.14f, 0.15f, 0.17f, 1f), 0.48f, 0.82f);
        AddMat("af_chrome",  new Color4(0.84f, 0.87f, 0.92f, 1f), 0.12f, 0.96f);
        AddMat("af_bronze",  new Color4(0.68f, 0.48f, 0.26f, 1f), 0.26f, 0.88f);

        foreach (string l in new[] { layerPalm, layerFingers, layerMech })
        {
            doc.Layers[l] = new LayerDef { Name = l };
            doc.Lines.Add(new DocumentLine { Element = doc.Layers[l] });
        }

        int totalEls = 0;
        void AddRoot(GeometryElement el, string layer = "")
        {
            el.Layer = string.IsNullOrEmpty(layer) ? layerPalm : layer;
            doc.Lines.Add(new DocumentLine { Element = el });
            totalEls++;
        }

        // 1. FORGED WRIST BALL-JOINT & CARPUS DRIVE COLLAR (Origin (0,0,0) = exact wrist pivot!)
        AddRoot(new CylElement { Material = "af_gear",   Position = new Vec3(0, 0, 0.08), Radius = 0.58, Length = 0.24, Segments = 24, RotationDeg = new Vec3(90, 0, 0) }, layerMech);
        AddRoot(new CylElement { Material = "af_bronze", Position = new Vec3(0, 0, 0.22), Radius = 0.50, Length = 0.10, Segments = 20, RotationDeg = new Vec3(90, 0, 0) }, layerMech);
        AddRoot(new BoxElement { Material = "af_iron",   Position = new Vec3(0, 0, 0.72), Size = new Vec3(0.86, 1.48, 0.98) }, layerMech);

        // 2. DARK METALLIC DORSAL METACARPAL CARAPACE (+s*X Outer Back of Hand) & SERRATED PALM (-s*X)
        // Main faceted dark charcoal-gunmetal back-of-hand armor shield (`atlas_hand_dark_armor.png`)
        AddRoot(new BoxElement
        {
            Material = "af_dark",
            Position = new Vec3(s * 0.48, 0.00, 0.78),
            Size = new Vec3(0.28, 1.56, 1.06),
            RotationDeg = new Vec3(0, s * 5, 0)
        }, layerPalm);
        // Sculpted chamfered top (radial) & bottom (ulnar pinky-blade) hand edge guards!
        AddRoot(new BoxElement { Material = "af_dark",    Position = new Vec3(s * 0.10, -0.82, 0.76), Size = new Vec3(0.76, 0.20, 1.04), RotationDeg = new Vec3(0, 0, -s * 12) }, layerPalm);
        AddRoot(new BoxElement { Material = "af_knuckle", Position = new Vec3(s * 0.42, -0.84, 0.84), Size = new Vec3(0.24, 0.18, 0.92), RotationDeg = new Vec3(0, 0, -s * 24) }, layerPalm);
        AddRoot(new BoxElement { Material = "af_dark",    Position = new Vec3(s * 0.16,  0.80, 0.68), Size = new Vec3(0.68, 0.18, 0.86), RotationDeg = new Vec3(0, 0,  s * 12) }, layerPalm);

        // Raised Forged Knuckle Strike-Guard Crest + 4 Individual Chamfered Knuckle Spikes (`Z = +1.26`)!
        AddRoot(new BoxElement { Material = "af_knuckle", Position = new Vec3(s * 0.56, 0.00, 1.24), Size = new Vec3(0.22, 1.54, 0.24), RotationDeg = new Vec3(0, s * 14, 0) }, layerPalm);

        // Inner Palm Serrated Melee Impact Plate (-s*X) + 4 Steel Grip Ribs
        AddRoot(new BoxElement { Material = "af_iron",  Position = new Vec3(-s * 0.44, 0.00, 0.76), Size = new Vec3(0.16, 1.38, 0.92) }, layerPalm);
        for (int g = 0; g < 4; g++)
        {
            double gy = 0.48 - g * 0.32;
            AddRoot(new BoxElement { Material = "af_steel", Position = new Vec3(-s * 0.52, gy, 0.78), Size = new Vec3(0.06, 0.14, 0.76) }, layerMech);
        }

        // 3. FOUR ANATOMICALLY GRADUATED 3-PHALANX ARTICULATED ARMORED FINGERS!
        //    (Index, Middle, Ring, Pinky — true 3-joint forward kinematics curling inward around Y!)
        var fingers = new (string Name, double Y, double W, double L1, double L2, double L3, double Curl)[]
        {
            ("index",  0.56, 0.30, 0.56, 0.44, 0.34, pose.IndexCurl),
            ("middle", 0.19, 0.32, 0.62, 0.48, 0.36, pose.MiddleCurl),
            ("ring",  -0.18, 0.30, 0.57, 0.44, 0.34, pose.RingCurl),
            ("pinky", -0.54, 0.26, 0.48, 0.38, 0.30, pose.PinkyCurl)
        };

        foreach (var f in fingers)
        {
            double curl = System.Math.Clamp(f.Curl, 0.0, 1.0);
            // Dorsal armored hydraulic tendon rib leading out to this finger's MCP knuckle!
            AddRoot(new BoxElement { Material = "af_steel",   Position = new Vec3(s * 0.64, f.Y, 0.72), Size = new Vec3(0.07, 0.14, 0.86) }, layerMech);
            // Proud armored knuckle striker boss at Z = +1.30
            AddRoot(new BoxElement { Material = "af_knuckle", Position = new Vec3(s * 0.62, f.Y, 1.30), Size = new Vec3(0.18, f.W * 0.92, 0.22), RotationDeg = new Vec3(0, s * 22, 0) }, layerPalm);

            // Joint 1 (MCP Knuckle): curls 10..84 deg inward toward -s*X!
            double a1 = (10.0 + curl * 74.0) * System.Math.PI / 180.0;
            // Joint 2 (PIP Mid-Joint): additional 12..88 deg inward!
            double a2 = a1 + (12.0 + curl * 76.0) * System.Math.PI / 180.0;
            // Joint 3 (DIP Fingertip): additional 10..68 deg inward!
            double a3 = a2 + (10.0 + curl * 58.0) * System.Math.PI / 180.0;

            Vec3 p0 = new(s * 0.28, f.Y, 1.24);
            Vec3 p1 = EmitFingerPhalanx(el => AddRoot(el, layerFingers), p0, f.L1, f.W, 0.28, a1, s, isDistal: false);
            Vec3 p2 = EmitFingerPhalanx(el => AddRoot(el, layerFingers), p1, f.L2, f.W * 0.94, 0.25, a2, s, isDistal: false);
            _       = EmitFingerPhalanx(el => AddRoot(el, layerFingers), p2, f.L3, f.W * 0.86, 0.22, a3, s, isDistal: true);
        }

        // 4. HEAVY ARTICULATED 2-PHALANX OPPOSABLE BATTLE-THUMB (+Y, -s*X inner-upper palm!)
        double tCurl = System.Math.Clamp(pose.ThumbCurl, 0.0, 1.0);
        // Massive bronze-pinned thumb saddle ball-joint mount at upper-inner palm (sleek tucked collar)
        Vec3 thumbBase = new(-s * 0.24, 0.70, 0.58);
        AddRoot(new BoxElement { Material = "af_dark",   Position = new Vec3(-s * 0.16, 0.72, 0.56), Size = new Vec3(0.42, 0.38, 0.46), RotationDeg = new Vec3(0, 0, s * 22) }, layerPalm);
        AddRoot(new CylElement { Material = "af_bronze", Position = thumbBase, Radius = 0.135, Length = 0.34, Segments = 14, RotationDeg = new Vec3(0, 0, s * 45) }, layerMech);

        // Thumb swings forward (+Z), slightly downward (-Y) and curls inward (-s*X -> +s*X across front of clenched fingers!)
        Vec3 tDir1 = new Vec3(-s * (0.48 - tCurl * 0.22), 0.12 - tCurl * 0.24, 0.88).Normalized();
        Vec3 thumbMid = thumbBase + tDir1 * 0.58;
        EmitArmoredThumbSegment(el => AddRoot(el, layerFingers), thumbBase, thumbMid, width: 0.34, thick: 0.30, isTip: false);

        Vec3 tDir2 = new Vec3(s * (0.18 + tCurl * 0.54), -0.44 - tCurl * 0.30, 0.62 - tCurl * 0.34).Normalized();
        Vec3 thumbTip = thumbMid + tDir2 * 0.48;
        EmitArmoredThumbSegment(el => AddRoot(el, layerFingers), thumbMid, thumbTip, width: 0.30, thick: 0.26, isTip: true);

        // Rigging Anchor Points
        AddRoot(new PtElement { Name = "wrist_attach_pivot", Position = Vec3.Zero }, layerMech);
        AddRoot(new PtElement { Name = "palm_grip_center",   Position = new Vec3(-s * 0.36, 0.00, 1.38) }, layerPalm);
        AddRoot(new PtElement { Name = "knuckle_impact_crest", Position = new Vec3(s * 0.68, 0.00, 1.34) }, layerPalm);

        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine($"# AS7-D ATLAS ASSAULT BATTLEMECH — MODERNIZED {(isLeft ? "LEFT BATTLE-FIST (LHand)" : "RIGHT BATTLE-FIST (RHand)")}");
        sb.AppendLine("# Origin (0,0,0) = Wrist Pivot | Dark Charcoal-Titanium Armor + 12 Bronze Knuckles");
        sb.AppendLine("# 4x 3-Phalanx Articulated Fingers + Opposable 2-Phalanx Armored Battle-Thumb");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var line in doc.Lines)
        {
            if (line.Element is null) continue;
            string indent = line.SubmodelScope is not null ? "  " : "";
            sb.AppendLine(TdcadSerializer.SerializeElement(line.Element, indent: indent));
        }
        return (sb.ToString(), totalEls);
    }

    /// <summary>
    /// Emits one articulated armored finger phalanx curving inward toward the palm (<c>-s * X</c>) around local Y,
    /// with an exposed machined bronze knuckle hinge pin, dark titanium dorsal plate, and serrated inner grip pad.
    /// </summary>
    private static Vec3 EmitFingerPhalanx(
        Action<GeometryElement> emit,
        Vec3 jointStart,
        double length,
        double widthY,
        double thickness,
        double curlAngleRad,
        double sideSign,
        bool isDistal)
    {
        // Forward direction in XZ plane: angle 0 = +Z, angle pi/2 = -sideSign * X (curling inward!)
        double dx = -sideSign * System.Math.Sin(curlAngleRad);
        double dz =  System.Math.Cos(curlAngleRad);
        Vec3 dir = new(dx, 0.0, dz);
        Vec3 dorsalOut = new(sideSign * dz, 0.0, sideSign * (-dx)); // Outward normal (away from palm)
        Vec3 mid = jointStart + dir * (length * 0.5);
        Vec3 end = jointStart + dir * length;

        // RotationY maps local +Z -> (sin(ry), 0, cos(ry)): so ry = atan2(dx, dz) = -sideSign * curlAngleDeg!
        double ryDeg = System.Math.Atan2(dx, dz) * 180.0 / System.Math.PI;

        // Exposed machined bronze knuckle hinge pin at jointStart (aligned along Y!)
        emit(new CylElement { Material = "af_bronze", Position = jointStart, Radius = thickness * 0.44, Length = widthY * 1.12, Segments = 12 });
        emit(new CylElement { Material = "af_chrome", Position = jointStart, Radius = thickness * 0.18, Length = widthY * 1.18, Segments = 6 });

        // Dark forged structural phalanx core
        emit(new BoxElement
        {
            Material = "af_iron",
            Position = mid,
            Size = new Vec3(thickness * 0.82, widthY * 0.88, length * 0.94),
            RotationDeg = new Vec3(0, ryDeg, 0)
        });
        // Sculpted darker titanium dorsal finger armor plate (`atlas_hand_knuckle_steel.png`)
        emit(new BoxElement
        {
            Material = "af_knuckle",
            Position = mid + dorsalOut * (thickness * 0.24),
            Size = new Vec3(thickness * 0.52, widthY, length * 0.98),
            RotationDeg = new Vec3(0, ryDeg, 0)
        });
        // Inner dark steel serrated grip pad
        emit(new BoxElement
        {
            Material = "af_steel",
            Position = mid - dorsalOut * (thickness * 0.34),
            Size = new Vec3(thickness * 0.22, widthY * 0.78, length * 0.72),
            RotationDeg = new Vec3(0, ryDeg, 0)
        });

        if (isDistal)
        {
            // Armored chisel fingertip striker cap
            emit(new BoxElement
            {
                Material = "af_knuckle",
                Position = end - dir * 0.04,
                Size = new Vec3(thickness * 0.74, widthY * 0.84, 0.12),
                RotationDeg = new Vec3(0, ryDeg, 0)
            });
        }

        return end;
    }

    private static void EmitArmoredThumbSegment(
        Action<GeometryElement> emit,
        Vec3 a,
        Vec3 b,
        double width,
        double thick,
        bool isTip)
    {
        Vec3 delta = b - a;
        double len = delta.Length;
        if (len < 1e-4) return;
        Vec3 dir = delta / len;
        Vec3 rot = CylinderRotationFromDir(dir);
        Vec3 mid = (a + b) * 0.5;

        emit(new CylElement { Material = "af_bronze",  Position = a,   Radius = thick * 0.50, Length = width * 1.05, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
        emit(new BoxElement { Material = "af_iron",    Position = mid, Size = new Vec3(width * 0.86, len * 0.94, thick * 0.84), RotationDeg = rot });
        emit(new BoxElement { Material = "af_knuckle", Position = mid, Size = new Vec3(width,        len * 0.88, thick * 0.64), RotationDeg = rot });
        if (isTip)
            emit(new BoxElement { Material = "af_knuckle", Position = b - dir * 0.04, Size = new Vec3(width * 0.82, 0.14, thick * 0.76), RotationDeg = rot });
    }

    private static Vec3 CylinderRotationFromDir(Vec3 unitDir)
    {
        double dy = System.Math.Clamp(unitDir.Y, -1.0, 1.0);
        double rx = System.Math.Acos(dy) * 180.0 / System.Math.PI;
        double sinRx = System.Math.Sqrt(System.Math.Max(0.0, 1.0 - dy * dy));
        double ry = (sinRx > 1e-5) ? System.Math.Atan2(unitDir.X, unitDir.Z) * 180.0 / System.Math.PI : 0.0;
        return new Vec3(rx, ry, 0.0);
    }
}
