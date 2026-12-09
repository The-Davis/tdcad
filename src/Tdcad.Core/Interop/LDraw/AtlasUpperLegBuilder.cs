using System.Globalization;
using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;

namespace Tdcad.Core.Interop.LDraw;

public sealed record AtlasUpperLegBuildReport(
    string LeftUpperLegPath,
    string RightUpperLegPath,
    string TexturesDirectory,
    int NewTextureFilesGenerated,
    int LeftTotalElements,
    int RightTotalElements,
    int HipJointElements,
    double WideStanceHalfSpacingMeters);

/// <summary>
/// Builds the high-resolution, concept-art metallic modernized upper leg assemblies
/// (<c>AtlasMW4-ULLeg_Modernized.tdcad</c> and <c>AtlasMW4-URLeg_Modernized.tdcad</c>) for the
/// 100-ton <b>AS7-D Atlas Assault BattleMech</b>, complete with articulated ball-and-socket hip joints
/// and wide BattleMech stance alignment.
/// <para>
/// Authored cleanly upright (Y-up = thigh vertical, +Z = forward X-braced thigh shield) with local origin
/// <c>(0, 0, 0)</c> locked dead-center on the <b>spherical hip ball joint</b> so pitching, yawing, or
/// splaying the thigh rotates naturally inside its armored socket cup:
/// <list type="bullet">
///   <item><b>Articulated Ball-and-Socket Hip Joint (<c>#atlas_hip_ball_socket</c>):</b> Forged chrome-steel spherical ball (<c>R = 0.56 m</c>), cutaway bolted socket cup with bronze spherical bearing race, corrugated femur-neck bellows, and 3 hydraulic hip-pitch/abduction actuators</item>
///   <item><b>Signature Concept-Art Front Thigh Shield:</b> Forward-raked weathered desert-khaki chamfered armor frame surrounding a recessed dark blue-slate panel with 3D forged-steel diagonal X-bracing, corner bolts, and twin quadriceps shock dampers</item>
///   <item><b>Wide-Stance Alignment (+0.85 m outboard per leg = 5.075 m center-to-center):</b> Shifts the coherent upper leg + lower leg + foot chain outward in <c>AtlasMW4.tdcad</c> with 0.000 m joint error from hip ball to knee rotor to ankle gear</item>
///   <item><b>Asymmetric Industrial Flanks &amp; Rear Hamstring Bay:</b> Recessed 5-slat cooling louvers, twin rear hamstring hydraulic cylinders, dual 6-fin heat-sink stacks, curved braided hydraulic flex-hoses, left-thigh armored AMS hardpoint pylon, and right-thigh auxiliary coolant/reactive armor pod</item>
/// </list>
/// </para>
/// </summary>
public static class AtlasUpperLegBuilder
{
    public const string LeftUpperLegFileName  = "AtlasMW4-ULLeg_Modernized.tdcad";
    public const string RightUpperLegFileName = "AtlasMW4-URLeg_Modernized.tdcad";

    /// <summary>Outward lateral shift applied per leg (m) relative to the narrow original LEGO stance.</summary>
    public const double WideStanceShiftPerSide = 0.85;

    /// <summary>Lateral distance from the hip ball center (origin) out to the thigh/knee centerline (m).</summary>
    public const double FemurLateralOffset = 1.16;

    /// <summary>Vertical drop from hip ball center (Y = 0) down to the knee pitch axle (m).</summary>
    public const double HipToKneeDropY = 4.5925;

    // Exact coherent wide-stance world mounts in AtlasMW4.tdcad (centerline X_mid = -0.0064):
    //   Left Leg centerline  X = +1.6811 + 0.85 = +2.5311  (Hip Ball X = +1.3711, Knee = (+2.5311, -9.2425, -2.3735))
    //   Right Leg centerline X = -1.6939 - 0.85 = -2.5439  (Hip Ball X = -1.3839, Knee = (-2.5439, -9.2425, -2.3735))
    public static readonly Vec3 LeftUpperLegMountInAtlas  = new( 1.3711,  -4.6500, -2.3735);
    public static readonly Vec3 RightUpperLegMountInAtlas = new(-1.3839,  -4.6500, -2.3735);

    public static readonly Vec3 LeftLowerLegWideMountInAtlas  = new( 2.5311, -12.5925, -2.3935);
    public static readonly Vec3 RightLowerLegWideMountInAtlas = new(-2.5439, -12.5925, -2.3935);

    public static readonly Vec3 LeftFootWideMountInAtlas  = new( 1.4061, -12.7125, -1.1735);
    public static readonly Vec3 RightFootWideMountInAtlas = new(-3.6689, -12.7125, -1.1735);

    public static AtlasUpperLegBuildReport BuildBothUpperLegs(string atlasModelDir, bool updateRootAtlas = true)
    {
        Directory.CreateDirectory(atlasModelDir);
        string texDir = Path.Combine(atlasModelDir, "textures");
        int newTex = IndustrialTextureGenerator.GenerateAtlasUpperLegTextures(texDir);

        // Preserve external AMS submodel reference on Left Upper Leg (preferring modernized AMS!)
        bool hasModernAms = File.Exists(Path.Combine(atlasModelDir, AtlasHandsAndAmsBuilder.AmsFileName));
        bool hasAmsSubmodel = hasModernAms || File.Exists(Path.Combine(atlasModelDir, "AtlasMW4-AMS.tdcad"));

        string leftPath = Path.Combine(atlasModelDir, LeftUpperLegFileName);
        var (leftSrc, leftEls, hipEls) = BuildUpperLegTdcad(isLeft: true, includeAmsRef: hasAmsSubmodel, useModernAms: hasModernAms);
        File.WriteAllText(leftPath, leftSrc, Encoding.UTF8);

        string rightPath = Path.Combine(atlasModelDir, RightUpperLegFileName);
        var (rightSrc, rightEls, _) = BuildUpperLegTdcad(isLeft: false, includeAmsRef: false);
        File.WriteAllText(rightPath, rightSrc, Encoding.UTF8);

        if (updateRootAtlas)
            UpdateRootAtlasForWideStance(Path.Combine(atlasModelDir, "AtlasMW4.tdcad"));

        return new AtlasUpperLegBuildReport(
            leftPath,
            rightPath,
            texDir,
            newTex,
            leftEls,
            rightEls,
            hipEls,
            WideStanceHalfSpacingMeters: 2.5375);
    }

    private static void UpdateRootAtlasForWideStance(string rootPath)
    {
        if (!File.Exists(rootPath)) return;
        var lines = File.ReadAllLines(rootPath);
        var outLines = new List<string>(lines.Length);
        int lowerLegIdx = 0;
        int footIdx = 0;

        foreach (string raw in lines)
        {
            if (raw.Contains("REF AtlasMW4-ULLeg.tdcad ", StringComparison.OrdinalIgnoreCase) ||
                raw.Contains($"REF {LeftUpperLegFileName} ", StringComparison.OrdinalIgnoreCase))
            {
                outLines.Add(FormatRef(LeftUpperLegFileName, LeftUpperLegMountInAtlas, "atlasmw4_ulleg"));
                continue;
            }
            if (raw.Contains("REF AtlasMW4-URLeg.tdcad ", StringComparison.OrdinalIgnoreCase) ||
                raw.Contains($"REF {RightUpperLegFileName} ", StringComparison.OrdinalIgnoreCase))
            {
                outLines.Add(FormatRef(RightUpperLegFileName, RightUpperLegMountInAtlas, "atlasmw4_urleg"));
                continue;
            }
            if (raw.Contains("REF AtlasMW4-LowerLeg.tdcad ", StringComparison.OrdinalIgnoreCase) ||
                raw.Contains($"REF {AtlasLowerLegBuilder.LowerLegFileName} ", StringComparison.OrdinalIgnoreCase))
            {
                Vec3 pos = (lowerLegIdx == 0) ? LeftLowerLegWideMountInAtlas : RightLowerLegWideMountInAtlas;
                outLines.Add(FormatRef(AtlasLowerLegBuilder.LowerLegFileName, pos, "atlasmw4_lowerleg"));
                lowerLegIdx++;
                continue;
            }
            if (raw.Contains("REF AtlasMW4-Foot.tdcad ", StringComparison.OrdinalIgnoreCase) ||
                raw.Contains($"REF {AtlasFootBuilder.FootFileName} ", StringComparison.OrdinalIgnoreCase))
            {
                Vec3 pos = (footIdx == 0) ? LeftFootWideMountInAtlas : RightFootWideMountInAtlas;
                outLines.Add(FormatRef(AtlasFootBuilder.FootFileName, pos, "atlasmw4_foot"));
                footIdx++;
                continue;
            }
            outLines.Add(raw);
        }

        File.WriteAllText(rootPath, string.Join(Environment.NewLine, outLines) + Environment.NewLine, Encoding.UTF8);
    }

    private static string FormatRef(string target, Vec3 pos, string layer) =>
        string.Format(
            CultureInfo.InvariantCulture,
            "REF {0} POS {1:0.####} {2:0.####} {3:0.####} LAYER {4}",
            target, pos.X, pos.Y, pos.Z, layer);

    private static (string Source, int TotalElements, int HipJointElements) BuildUpperLegTdcad(bool isLeft, bool includeAmsRef, bool useModernAms = false)
    {
        double s  = isLeft ? 1.0 : -1.0;        // +1 = Left (+X outboard), -1 = Right (-X outboard)
        double cx = s * FemurLateralOffset;     // Thigh & knee centerline X
        double kneeY = -HipToKneeDropY;         // -4.5925 m (exact lock to LowerLeg knee axle!)

        string layerArmor  = isLeft ? "atlas_ulleg_armor"  : "atlas_urleg_armor";
        string layerHip    = isLeft ? "atlas_ulleg_hip"    : "atlas_urleg_hip";
        string layerMech   = isLeft ? "atlas_ulleg_mech"   : "atlas_urleg_mech";
        string layerXPanel = isLeft ? "atlas_ulleg_xpanel" : "atlas_urleg_xpanel";
        const string layerAms = "atlasmw4_ams";

        var doc = new TdcadDocument { Unit = "meters" };
        void AddMat(string name, Color4 col, float rough, float metal, float emissive = 0f, string? tex = null)
        {
            var m = new MaterialDef { Name = name, Color = col, Roughness = rough, Metallic = metal, Emissive = emissive, TexturePath = tex };
            doc.Materials[name] = m;
            doc.Lines.Add(new DocumentLine { Element = m });
        }

        // Cohesive Concept-Art Metallic AS7-D Atlas PBR Palette (matches Foot & LowerLeg!)
        AddMat("au_khaki",   new Color4(0.98f, 0.97f, 0.95f, 1f), 0.44f, 0.54f, 0f, "textures/atlas_armor_khaki.png");
        AddMat("au_umber",   new Color4(0.96f, 0.95f, 0.93f, 1f), 0.50f, 0.50f, 0f, "textures/atlas_armor_umber.png");
        AddMat("au_slate",   new Color4(0.96f, 0.97f, 0.99f, 1f), 0.40f, 0.68f, 0f, "textures/atlas_armor_slate.png");
        AddMat("au_gear",    new Color4(0.96f, 0.96f, 0.98f, 1f), 0.34f, 0.84f, 0f, "textures/atlas_mech_gear_steel.png");
        AddMat("au_thigh",   new Color4(0.98f, 0.97f, 0.95f, 1f), 0.45f, 0.54f, 0f, "textures/atlas_thigh_armor.png");
        AddMat("au_xpanel",  new Color4(0.97f, 0.98f, 0.99f, 1f), 0.38f, 0.68f, 0f, "textures/atlas_thigh_xpanel.png");
        AddMat("au_socket",  new Color4(0.96f, 0.97f, 0.99f, 1f), 0.32f, 0.86f, 0f, "textures/atlas_hip_socket.png");
        AddMat("au_louver",  new Color4(0.96f, 0.96f, 0.98f, 1f), 0.42f, 0.72f, 0f, "textures/atlas_shin_louver.png");

        // Machined Metals, Chrome Piston Rods, Forged Bronze Bushings & Dark Internal Myomer Steel
        AddMat("au_steel",   new Color4(0.42f, 0.44f, 0.48f, 1f), 0.28f, 0.88f);
        AddMat("au_iron",    new Color4(0.19f, 0.20f, 0.22f, 1f), 0.46f, 0.80f);
        AddMat("au_chrome",  new Color4(0.86f, 0.88f, 0.92f, 1f), 0.12f, 0.96f);
        AddMat("au_bronze",  new Color4(0.66f, 0.48f, 0.27f, 1f), 0.28f, 0.88f);
        AddMat("au_hose",    new Color4(0.14f, 0.14f, 0.16f, 1f), 0.72f, 0.35f);

        foreach (string l in new[] { layerArmor, layerHip, layerMech, layerXPanel, layerAms })
        {
            doc.Layers[l] = new LayerDef { Name = l };
            doc.Lines.Add(new DocumentLine { Element = doc.Layers[l] });
        }

        int totalEls = 0, hipEls = 0;
        void AddRoot(GeometryElement el, string layer = "")
        {
            el.Layer = string.IsNullOrEmpty(layer) ? layerArmor : layer;
            doc.Lines.Add(new DocumentLine { Element = el });
            totalEls++;
        }

        // =====================================================================
        // 1. ARTICULATED BALL-AND-SOCKET HIP JOINT (#atlas_hip_ball_socket)
        //    Origin (0, 0, 0) = exact center of spherical forged hip ball!
        //    Visibly bridges from pelvis flank (-s*0.44) out to thigh core (+s*0.86),
        //    supporting full 3-DOF pitch, yaw & wide-stance abduction!
        // =====================================================================
        doc.Lines.Add(new DocumentLine { Element = new SubmodelBegin { Name = "atlas_hip_ball_socket" } });
        void AddHip(GeometryElement el)
        {
            el.Layer = layerHip;
            doc.Lines.Add(new DocumentLine { Element = el, SubmodelScope = "atlas_hip_ball_socket" });
            hipEls++;
        }

        // 1a. Massive forged hardened-steel spherical hip ball + equatorial bearing races
        EmitUvSphere(AddHip, "au_steel", Vec3.Zero, radius: 0.56, latSegs: 14, lonSegs: 24);
        AddHip(new CylElement    { Material = "au_bronze", Position = Vec3.Zero, Radius = 0.576, Length = 0.08, Segments = 28, RotationDeg = new Vec3(0, 0, 90) });
        AddHip(new CylElement    { Material = "au_iron",   Position = Vec3.Zero, Radius = 0.568, Length = 0.14, Segments = 28, RotationDeg = new Vec3(0, 0, 90) });
        AddHip(new CylElement    { Material = "au_chrome", Position = new Vec3(s * 0.22, 0, 0), Radius = 0.50, Length = 0.06, Segments = 24, RotationDeg = new Vec3(0, 0, 90) });

        // 1b. Heavy cutaway pelvis-side socket cup, bronze liner lip & bolted mounting flange
        //     Offset slightly inward (-s*0.34) so the outer hemisphere of the spherical ball gleams visibly!
        AddHip(new CylElement    { Material = "au_gear",   Position = new Vec3(-s * 0.34, 0, 0), Radius = 0.72, Length = 0.32, Segments = 24, RotationDeg = new Vec3(0, 0, 90) });
        AddHip(new CylElement    { Material = "au_slate",  Position = new Vec3(-s * 0.16, 0, 0), Radius = 0.68, Length = 0.10, Segments = 24, RotationDeg = new Vec3(0, 0, 90) });
        AddHip(new CylElement    { Material = "au_bronze", Position = new Vec3(-s * 0.10, 0, 0), Radius = 0.62, Length = 0.06, Segments = 24, RotationDeg = new Vec3(0, 0, 90) });
        AddHip(new CylElement    { Material = "au_iron",   Position = new Vec3(-s * 0.52, 0, 0), Radius = 0.78, Length = 0.10, Segments = 24, RotationDeg = new Vec3(0, 0, 90) });

        // Textured concentric hip socket housing faceplates (`atlas_hip_socket.png`)
        EmitTexturedDiscX(AddHip, "au_socket", x: -s * 0.575, radius: 0.75, segs: 24, facePosX: !isLeft);
        EmitTexturedDiscX(AddHip, "au_socket", x: -s * 0.108, radius: 0.67, segs: 24, facePosX: isLeft);

        // 12 radial chrome hex bolts + 6 forged socket gusset ribs around socket retaining ring
        for (int k = 0; k < 12; k++)
        {
            double rad = k * 30.0 * System.Math.PI / 180.0;
            double by = System.Math.Sin(rad) * 0.66;
            double bz = System.Math.Cos(rad) * 0.66;
            AddHip(new CylElement
            {
                Material = "au_chrome",
                Position = new Vec3(-s * 0.12, by, bz),
                Radius = 0.036,
                Length = 0.14,
                Segments = 6,
                RotationDeg = new Vec3(0, 0, 90)
            });

            if (k % 2 == 0)
            {
                double gy = System.Math.Sin(rad) * 0.74;
                double gz = System.Math.Cos(rad) * 0.74;
                AddHip(new BoxElement
                {
                    Material = "au_steel",
                    Position = new Vec3(-s * 0.34, gy, gz),
                    Size = new Vec3(0.30, 0.09, 0.12),
                    RotationDeg = new Vec3(k * 30.0, 0, 0)
                });
            }
        }

        // Upper armored mud-deflector arch overhanging the hip ball joint
        AddHip(new BoxElement
        {
            Material = "au_slate",
            Position = new Vec3(s * 0.02, 0.76, 0.0),
            Size = new Vec3(0.76, 0.12, 1.06),
            RotationDeg = new Vec3(0, 0, s * 10.0)
        });
        AddHip(new BoxElement
        {
            Material = "au_thigh",
            Position = new Vec3(s * 0.08, 0.85, 0.0),
            Size = new Vec3(0.58, 0.09, 0.90),
            RotationDeg = new Vec3(0, 0, s * 10.0)
        });

        // 1c. Forged femur neck shaft & 4 corrugated actuator dust-boot bellows bridging ball -> thigh core
        AddHip(new CylElement { Material = "au_steel",  Position = new Vec3(s * 0.50, 0, 0), Radius = 0.30, Length = 0.88, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });
        AddHip(new CylElement { Material = "au_bronze", Position = new Vec3(s * 0.32, 0, 0), Radius = 0.38, Length = 0.09, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });
        for (int b = 0; b < 4; b++)
        {
            double bx = s * (0.43 + b * 0.105);
            AddHip(new CylElement
            {
                Material = (b % 2 == 0) ? "au_iron" : "au_gear",
                Position = new Vec3(bx, 0, 0),
                Radius = (b % 2 == 0) ? 0.37 : 0.34,
                Length = 0.068,
                Segments = 20,
                RotationDeg = new Vec3(0, 0, 90)
            });
        }
        // Outboard thigh-side heavy bronze/steel mounting collar where femur neck enters thigh block
        AddHip(new CylElement { Material = "au_bronze", Position = new Vec3(s * 0.86, 0, 0), Radius = 0.44, Length = 0.12, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });
        AddHip(new CylElement { Material = "au_gear",   Position = new Vec3(s * 0.94, 0, 0), Radius = 0.50, Length = 0.14, Segments = 20, RotationDeg = new Vec3(0, 0, 90) });

        // 1d. 3 Heavy 3-DOF Hip-Articulation Hydraulic Actuators (Fore Flexor, Aft Extensor, Upper Abduction!)
        AddHydraulicPiston(AddHip,
            new Vec3(-s * 0.22,  0.26,  0.62),
            new Vec3( s * 0.92, -0.22,  0.62),
            barrelRadius: 0.095, rodRadius: 0.056, barrelFraction: 0.54);
        AddHydraulicPiston(AddHip,
            new Vec3(-s * 0.22,  0.22, -0.62),
            new Vec3( s * 0.92, -0.24, -0.62),
            barrelRadius: 0.095, rodRadius: 0.056, barrelFraction: 0.54);
        AddHydraulicPiston(AddHip,
            new Vec3(-s * 0.20,  0.66,  0.00),
            new Vec3( s * 0.98,  0.86,  0.00),
            barrelRadius: 0.105, rodRadius: 0.062, barrelFraction: 0.52);

        doc.Lines.Add(new DocumentLine { Element = new SubmodelEnd() });

        // Instantiate articulated hip ball-and-socket at local origin (0, 0, 0)
        AddRoot(new RefElement { Target = "#atlas_hip_ball_socket", Position = Vec3.Zero }, layerHip);

        // =====================================================================
        // 2. FORGED FEMORAL ENDOSKELETON CORE & KNEE CLEVIS YOKE
        //    Structural steel spine linking Hip Yoke (cx, 0, 0) -> Knee Pivot (cx, -4.5925, 0)
        // =====================================================================
        // Main heavy central steel femur box-girder + dual lateral I-beam flanges
        AddRoot(new BoxElement { Material = "au_iron",  Position = new Vec3(cx, -1.65, -0.10), Size = new Vec3(1.42, 3.85, 1.56) }, layerMech);
        AddRoot(new BoxElement { Material = "au_gear",  Position = new Vec3(cx, -0.15,  0.00), Size = new Vec3(1.62, 1.48, 1.72) }, layerMech);
        AddRoot(new BoxElement { Material = "au_steel", Position = new Vec3(cx, -3.55, -0.04), Size = new Vec3(1.22, 1.15, 1.24) }, layerMech);

        // Exposed structural steel rib collars stepping down the lower femur toward the knee
        foreach (double ry in new[] { -2.85, -3.28, -3.72 })
        {
            AddRoot(new BoxElement { Material = "au_steel", Position = new Vec3(cx, ry, -0.04), Size = new Vec3(1.36, 0.12, 1.38) }, layerMech);
        }

        // Forged Double-Cheek Lower Knee Clevis Fork (straddles LowerLeg's knee bridge cleanly & locks to knee_pivot!)
        AddRoot(new BoxElement { Material = "au_iron",   Position = new Vec3(cx, kneeY + 0.56, -0.02), Size = new Vec3(1.34, 0.62, 0.92) }, layerMech);
        AddRoot(new CylElement { Material = "au_steel",  Position = new Vec3(cx, kneeY,         0.00), Radius = 0.36, Length = 1.98, Segments = 20, RotationDeg = new Vec3(0, 0, 90) }, layerMech);
        AddRoot(new CylElement { Material = "au_bronze", Position = new Vec3(cx, kneeY,         0.00), Radius = 0.42, Length = 1.52, Segments = 20, RotationDeg = new Vec3(0, 0, 90) }, layerMech);

        // Twin heavy slate-steel clevis cheek arms clamping down onto the knee axle (inside the #atlas_knee_rotor drums at ±1.05!)
        foreach (int kSide in new[] { -1, 1 })
        {
            double kx = cx + kSide * 0.80;
            AddRoot(new BoxElement
            {
                Material = "au_slate",
                Position = new Vec3(kx, kneeY + 0.58, -0.04),
                Size = new Vec3(0.22, 1.12, 0.78)
            }, layerMech);
            AddRoot(new CylElement
            {
                Material = "au_gear",
                Position = new Vec3(kx, kneeY, 0.00),
                Radius = 0.44,
                Length = 0.24,
                Segments = 20,
                RotationDeg = new Vec3(0, 0, 90)
            }, layerMech);
            // Forged bronze knee-clevis lock-pin boss
            AddRoot(new CylElement
            {
                Material = "au_bronze",
                Position = new Vec3(kx + kSide * 0.06, kneeY + 0.52, -0.04),
                Radius = 0.10,
                Length = 0.22,
                Segments = 12,
                RotationDeg = new Vec3(0, 0, 90)
            }, layerMech);
        }

        // =====================================================================
        // 3. SIGNATURE CONCEPT-ART FRONT THIGH ARMOR SHIELD & X-BRACED PANEL (+Z)
        //    Massive beveled weathered desert-khaki shield raked forward (+4 deg:
        //    top slightly proud, tapering athletically down toward the knee!),
        //    framing the iconic recessed dark slate X-braced battle plate!
        // =====================================================================
        const double shieldRakeDeg = 4.0;
        double shieldTan = System.Math.Tan(shieldRakeDeg * System.Math.PI / 180.0);

        // Primary forward thigh armor backing block
        AddRoot(new BoxElement
        {
            Material = "au_thigh",
            Position = new Vec3(cx, -1.05, 0.98),
            Size = new Vec3(2.14, 2.74, 0.44),
            RotationDeg = new Vec3(shieldRakeDeg, 0, 0)
        }, layerArmor);

        // Chamfered top & bottom perimeter bezel flanges around the front shield (clean large-panel au_thigh!)
        AddRoot(new BoxElement
        {
            Material = "au_thigh",
            Position = new Vec3(cx, 0.28, 1.12),
            Size = new Vec3(2.18, 0.28, 0.34),
            RotationDeg = new Vec3(-18, 0, 0)
        }, layerArmor);
        AddRoot(new BoxElement
        {
            Material = "au_umber",
            Position = new Vec3(cx, -2.38, 1.00),
            Size = new Vec3(2.14, 0.28, 0.34),
            RotationDeg = new Vec3(22, 0, 0)
        }, layerArmor);

        // Twin heavy chamfered weathered-steel side rails framing the X-panel shield
        foreach (int fSide in new[] { -1, 1 })
        {
            AddRoot(new BoxElement
            {
                Material = "au_thigh",
                Position = new Vec3(cx + fSide * 0.96, -1.05, 1.10),
                Size = new Vec3(0.28, 2.66, 0.32),
                RotationDeg = new Vec3(shieldRakeDeg, fSide * 14, 0)
            }, layerArmor);
            // Corner armor gusset bosses (top & bottom, aligned strictly with shield rake!)
            foreach (double gy in new[] { 0.14, -2.20 })
            {
                double gz = 1.21 + (gy + 1.05) * shieldTan;
                AddRoot(new BoxElement
                {
                    Material = "au_slate",
                    Position = new Vec3(cx + fSide * 0.91, gy, gz),
                    Size = new Vec3(0.24, 0.20, 0.14),
                    RotationDeg = new Vec3(shieldRakeDeg, 0, 0)
                }, layerXPanel);
                AddRoot(new CylElement
                {
                    Material = "au_chrome",
                    Position = new Vec3(cx + fSide * 0.91, gy, gz + 0.07),
                    Radius = 0.038,
                    Length = 0.06,
                    Segments = 6,
                    RotationDeg = new Vec3(90 + shieldRakeDeg, 0, 0)
                }, layerXPanel);
            }
        }

        // Recessed Iconic Dark Blue-Slate X-Braced Front Thigh Panel (`atlas_thigh_xpanel.png`)
        AddRoot(new BoxElement
        {
            Material = "au_xpanel",
            Position = new Vec3(cx, -1.05, 1.18),
            Size = new Vec3(1.66, 2.16, 0.16),
            RotationDeg = new Vec3(shieldRakeDeg, 0, 0)
        }, layerXPanel);

        // Deep dark recessed channel frame bordering the X-panel
        AddRoot(new BoxElement { Material = "au_iron", Position = new Vec3(cx,  0.04, 1.24), Size = new Vec3(1.64, 0.10, 0.14), RotationDeg = new Vec3(shieldRakeDeg, 0, 0) }, layerXPanel);
        AddRoot(new BoxElement { Material = "au_iron", Position = new Vec3(cx, -2.14, 1.09), Size = new Vec3(1.64, 0.10, 0.14), RotationDeg = new Vec3(shieldRakeDeg, 0, 0) }, layerXPanel);

        // Physical 3D Forged-Steel Crossed Diagonal X-Brace Ribs seated cleanly INSIDE the recessed slate bay!
        AddRoot(new BoxElement
        {
            Material = "au_slate",
            Position = new Vec3(cx, -1.05, 1.26),
            Size = new Vec3(0.19, 2.14, 0.08),
            RotationDeg = new Vec3(shieldRakeDeg, 0, 36)
        }, layerXPanel);
        AddRoot(new BoxElement
        {
            Material = "au_slate",
            Position = new Vec3(cx, -1.05, 1.26),
            Size = new Vec3(0.19, 2.14, 0.08),
            RotationDeg = new Vec3(shieldRakeDeg, 0, -36)
        }, layerXPanel);
        // Central forged junction boss + bronze anchor cap
        AddRoot(new BoxElement
        {
            Material = "au_steel",
            Position = new Vec3(cx, -1.05, 1.29),
            Size = new Vec3(0.30, 0.32, 0.07),
            RotationDeg = new Vec3(shieldRakeDeg, 0, 0)
        }, layerXPanel);
        AddRoot(new CylElement
        {
            Material = "au_bronze",
            Position = new Vec3(cx, -1.05, 1.32),
            Radius = 0.072,
            Length = 0.06,
            Segments = 8,
            RotationDeg = new Vec3(90 + shieldRakeDeg, 0, 0)
        }, layerXPanel);

        // 10 perimeter chrome bolts along the left & right X-panel bevel strips
        for (int b = 0; b < 5; b++)
        {
            double frac = (b / 4.0) - 0.5;
            double by = -1.05 + frac * 1.84;
            double bz = 1.26 + frac * 1.84 * shieldTan;
            foreach (int fSide in new[] { -1, 1 })
            {
                AddRoot(new CylElement
                {
                    Material = "au_chrome",
                    Position = new Vec3(cx + fSide * 0.74, by, bz),
                    Radius = 0.028,
                    Length = 0.05,
                    Segments = 6,
                    RotationDeg = new Vec3(90 + shieldRakeDeg, 0, 0)
                }, layerXPanel);
            }
        }

        // Lower Forward Mud-Scuffed Bronze-Umber Thigh Apron (tapers back cleanly behind LowerLeg kneecap!)
        AddRoot(new BoxElement
        {
            Material = "au_umber",
            Position = new Vec3(cx, -2.92, 0.86),
            Size = new Vec3(1.86, 0.92, 0.34),
            RotationDeg = new Vec3(18, 0, 0)
        }, layerArmor);
        AddRoot(new BoxElement
        {
            Material = "au_slate",
            Position = new Vec3(cx, -3.52, 0.66),
            Size = new Vec3(1.52, 0.50, 0.26),
            RotationDeg = new Vec3(22, 0, 0)
        }, layerArmor);
        // Twin front-lower knee-guard vertical steel bumper ribs
        foreach (int fSide in new[] { -1, 1 })
        {
            AddRoot(new BoxElement
            {
                Material = "au_steel",
                Position = new Vec3(cx + fSide * 0.62, -2.95, 1.00),
                Size = new Vec3(0.14, 0.84, 0.14),
                RotationDeg = new Vec3(18, 0, 0)
            }, layerArmor);
        }

        // Twin Exposed Forward-Lateral Quadriceps Hydraulic Shock Absorbers (thigh block -> knee bridge!)
        foreach (int fSide in new[] { -1, 1 })
        {
            AddHydraulicPiston(
                el => AddRoot(el, layerMech),
                new Vec3(cx + fSide * 0.82, -2.35, 0.68),
                new Vec3(cx + fSide * 0.76, -4.18, 0.40),
                barrelRadius: 0.090, rodRadius: 0.052, barrelFraction: 0.56);
        }

        // =====================================================================
        // 4. UPPER THIGH HIP-GUARD CREST & TOP ARMOR COWL (Y = +0.35 .. +1.24)
        //    Heavy beveled weathered-steel cap (au_thigh) with chamfered slate
        //    corner plates, tie-down U-shackles & recessed maintenance hatch!
        // =====================================================================
        AddRoot(new BoxElement
        {
            Material = "au_thigh",
            Position = new Vec3(cx, 0.72, 0.04),
            Size = new Vec3(2.04, 0.62, 1.98)
        }, layerArmor);
        // Front-upper sculpted slate corner bevel brackets eliminating boxy brow look
        foreach (int fSide in new[] { -1, 1 })
        {
            AddRoot(new BoxElement
            {
                Material = "au_slate",
                Position = new Vec3(cx + fSide * 0.88, 0.70, 0.96),
                Size = new Vec3(0.36, 0.48, 0.26),
                RotationDeg = new Vec3(0, fSide * 22, 0)
            }, layerArmor);
        }
        // Sloped front-top & rear-top beveled glacis plates
        AddRoot(new BoxElement
        {
            Material = "au_thigh",
            Position = new Vec3(cx, 0.96, 0.58),
            Size = new Vec3(1.88, 0.24, 0.92),
            RotationDeg = new Vec3(18, 0, 0)
        }, layerArmor);
        AddRoot(new BoxElement
        {
            Material = "au_umber",
            Position = new Vec3(cx, 0.94, -0.58),
            Size = new Vec3(1.88, 0.24, 0.92),
            RotationDeg = new Vec3(-18, 0, 0)
        }, layerArmor);
        // Top armored crown hatch + forged slate lip + twin crane lifting U-shackles
        AddRoot(new BoxElement { Material = "au_slate", Position = new Vec3(cx, 1.09,  0.00), Size = new Vec3(1.42, 0.14, 1.08) }, layerArmor);
        AddRoot(new BoxElement { Material = "au_thigh", Position = new Vec3(cx, 1.18,  0.00), Size = new Vec3(1.06, 0.08, 0.78) }, layerArmor);
        AddRoot(new BoxElement { Material = "au_steel", Position = new Vec3(cx, 1.23,  0.22), Size = new Vec3(0.46, 0.05, 0.09) }, layerMech);
        foreach (int uSide in new[] { -1, 1 })
        {
            double ux = cx + uSide * 0.76;
            AddRoot(new BoxElement { Material = "au_steel", Position = new Vec3(ux, 1.18,  0.34), Size = new Vec3(0.08, 0.18, 0.08) }, layerMech);
            AddRoot(new BoxElement { Material = "au_steel", Position = new Vec3(ux, 1.18, -0.34), Size = new Vec3(0.08, 0.18, 0.08) }, layerMech);
            AddRoot(new BoxElement { Material = "au_steel", Position = new Vec3(ux, 1.25,  0.00), Size = new Vec3(0.08, 0.07, 0.74) }, layerMech);
        }

        // =====================================================================
        // 5. OUTER & INNER LATERAL THIGH ARMOR COWLS + 5-SLAT COOLING LOUVERS
        //    Outer flank (+s*X): tiered weathered armor, recessed 5-slat louvers,
        //    heavy knee-guard skirt, plus AMS pylon (Left) or Coolant Pod (Right)
        // =====================================================================
        double outerX = cx + s * 1.02;
        double innerX = cx - s * 0.92;

        // 5a. Outer Flank Multi-Tiered Weathered Armor Cowls (upper khaki -> lower umber)
        AddRoot(new BoxElement
        {
            Material = "au_thigh",
            Position = new Vec3(outerX, -0.45, -0.02),
            Size = new Vec3(0.32, 2.38, 1.98),
            RotationDeg = new Vec3(0, 0, -s * 4)
        }, layerArmor);
        AddRoot(new BoxElement
        {
            Material = "au_umber",
            Position = new Vec3(outerX - s * 0.06, -2.56, -0.02),
            Size = new Vec3(0.28, 1.88, 1.72),
            RotationDeg = new Vec3(0, 0, s * 6)
        }, layerArmor);
        // Sculpted angled hip-shoulder outer bevel flare at top-outer thigh
        AddRoot(new BoxElement
        {
            Material = "au_khaki",
            Position = new Vec3(outerX + s * 0.04, 0.78, -0.02),
            Size = new Vec3(0.34, 0.64, 1.76),
            RotationDeg = new Vec3(0, 0, s * 22)
        }, layerArmor);

        // Recessed Outer Flank 5-Slat Cooling Louver Bay (`atlas_shin_louver.png` + 5 physical slats!)
        AddRoot(new BoxElement
        {
            Material = "au_louver",
            Position = new Vec3(outerX + s * 0.14, -2.28, -0.04),
            Size = new Vec3(0.10, 1.38, 0.98)
        }, layerArmor);
        // Slate perimeter louver bezel rails
        AddRoot(new BoxElement { Material = "au_slate", Position = new Vec3(outerX + s * 0.16, -1.56, -0.04), Size = new Vec3(0.12, 0.10, 1.08) }, layerArmor);
        AddRoot(new BoxElement { Material = "au_slate", Position = new Vec3(outerX + s * 0.16, -3.00, -0.04), Size = new Vec3(0.12, 0.10, 1.08) }, layerArmor);
        for (int v = 0; v < 5; v++)
        {
            double vy = -1.78 - v * 0.25;
            AddRoot(new BoxElement
            {
                Material = "au_steel",
                Position = new Vec3(outerX + s * 0.19, vy, -0.04),
                Size = new Vec3(0.10, 0.09, 0.88),
                RotationDeg = new Vec3(0, 0, -s * 28)
            }, layerMech);
        }

        // Raised outer diagonal armor stiffener straps & circular femoral inspection boss
        AddRoot(new BoxElement
        {
            Material = "au_slate",
            Position = new Vec3(outerX + s * 0.17, -0.35, 0.56),
            Size = new Vec3(0.08, 1.72, 0.16),
            RotationDeg = new Vec3(14, 0, 0)
        }, layerArmor);
        AddRoot(new CylElement
        {
            Material = "au_gear",
            Position = new Vec3(outerX + s * 0.18, 0.02, -0.04),
            Radius = 0.34,
            Length = 0.12,
            Segments = 20,
            RotationDeg = new Vec3(0, 0, 90)
        }, layerMech);
        AddRoot(new CylElement
        {
            Material = "au_bronze",
            Position = new Vec3(outerX + s * 0.23, 0.02, -0.04),
            Radius = 0.18,
            Length = 0.08,
            Segments = 16,
            RotationDeg = new Vec3(0, 0, 90)
        }, layerMech);

        // 5b. Asymmetric Outer-Thigh Equipment Mount:
        //     - Left Upper Leg: Armored AMS Hardpoint Pylon + external REF AtlasMW4-AMS.tdcad
        //     - Right Upper Leg: Armored Auxiliary Hydraulic Accumulator & Reactive Armor Pod
        if (isLeft)
        {
            // Heavy slate/steel AMS hardpoint mount rail on outer-aft upper left thigh
            AddRoot(new BoxElement { Material = "au_slate",  Position = new Vec3(outerX + 0.22, -0.35, -0.58), Size = new Vec3(0.24, 1.32, 0.78) }, layerMech);
            AddRoot(new BoxElement { Material = "au_steel",  Position = new Vec3(outerX + 0.34, -0.35, -0.58), Size = new Vec3(0.10, 1.12, 0.62) }, layerMech);
            AddRoot(new CylElement { Material = "au_bronze", Position = new Vec3(outerX + 0.34,  0.12, -0.58), Radius = 0.09, Length = 0.22, Segments = 12, RotationDeg = new Vec3(0, 0, 90) }, layerMech);
            AddRoot(new CylElement { Material = "au_bronze", Position = new Vec3(outerX + 0.34, -0.82, -0.58), Radius = 0.09, Length = 0.22, Segments = 12, RotationDeg = new Vec3(0, 0, 90) }, layerMech);
            if (includeAmsRef)
            {
                if (useModernAms)
                {
                    AddRoot(new RefElement
                    {
                        Target = AtlasHandsAndAmsBuilder.AmsFileName,
                        Position = AtlasHandsAndAmsBuilder.AmsMountInLeftUpperLeg
                    }, layerAms);
                }
                else
                {
                    // Mounted snug onto armored hardpoint pylon, matching original ROT 90 0 0 orientation
                    AddRoot(new RefElement
                    {
                        Target = "AtlasMW4-AMS.tdcad",
                        Position = new Vec3(outerX + 0.62, -0.35, -0.32),
                        RotationDeg = new Vec3(90, 0, 0)
                    }, layerAms);
                }
            }
        }
        else
        {
            // Right Upper Leg: Armored Auxiliary Hydraulic Accumulator Canisters & Reactive Plate
            AddRoot(new BoxElement { Material = "au_slate",  Position = new Vec3(outerX - 0.22, -0.35, -0.56), Size = new Vec3(0.24, 1.38, 0.84) }, layerArmor);
            AddRoot(new BoxElement { Material = "au_khaki",  Position = new Vec3(outerX - 0.34, -0.35, -0.56), Size = new Vec3(0.12, 1.16, 0.68) }, layerArmor);
            foreach (double cz in new[] { -0.34, -0.78 })
            {
                AddRoot(new CylElement { Material = "au_gear",   Position = new Vec3(outerX - 0.30, -0.35, cz), Radius = 0.14, Length = 1.24, Segments = 16 }, layerMech);
                AddRoot(new CylElement { Material = "au_bronze", Position = new Vec3(outerX - 0.30,  0.24, cz), Radius = 0.16, Length = 0.10, Segments = 16 }, layerMech);
                AddRoot(new CylElement { Material = "au_bronze", Position = new Vec3(outerX - 0.30, -0.94, cz), Radius = 0.16, Length = 0.10, Segments = 16 }, layerMech);
            }
        }

        // 5c. Inner Flank Armor Cowl (below the hip ball joint, facing pelvis centerline!)
        AddRoot(new BoxElement
        {
            Material = "au_umber",
            Position = new Vec3(innerX, -2.05, -0.02),
            Size = new Vec3(0.26, 2.52, 1.66),
            RotationDeg = new Vec3(0, 0, -s * 5)
        }, layerArmor);
        AddRoot(new BoxElement
        {
            Material = "au_slate",
            Position = new Vec3(innerX - s * 0.10, -1.95, 0.02),
            Size = new Vec3(0.10, 1.68, 1.18),
            RotationDeg = new Vec3(0, 0, -s * 5)
        }, layerArmor);
        // Inner-flank femoral adductor hydraulic damper
        AddHydraulicPiston(
            el => AddRoot(el, layerMech),
            new Vec3(innerX - s * 0.06, -0.72, -0.26),
            new Vec3(cx - s * 0.78,     -3.85, -0.26),
            barrelRadius: 0.085, rodRadius: 0.050, barrelFraction: 0.54);

        // =====================================================================
        // 6. HEAVY INDUSTRIAL REAR THIGH / HAMSTRING ASSEMBLY (-Z)
        //    Split weathered clamshell armor, twin rear hamstring hydraulic dampers,
        //    dual 6-fin forged heat-sink radiator stacks & braided flex-hoses!
        // =====================================================================
        // Upper rear weathered khaki/umber beveled armor hood
        AddRoot(new BoxElement
        {
            Material = "au_thigh",
            Position = new Vec3(cx, -0.18, -0.96),
            Size = new Vec3(1.98, 1.48, 0.38),
            RotationDeg = new Vec3(8, 0, 0)
        }, layerArmor);

        // Split lower rear clamshell flank guards exposing the central rear hamstring actuator bay
        foreach (int rSide in new[] { -1, 1 })
        {
            AddRoot(new BoxElement
            {
                Material = "au_umber",
                Position = new Vec3(cx + rSide * 0.68, -2.18, -0.92),
                Size = new Vec3(0.60, 2.48, 0.30),
                RotationDeg = new Vec3(-6, -rSide * 10, 0)
            }, layerArmor);
            AddRoot(new BoxElement
            {
                Material = "au_slate",
                Position = new Vec3(cx + rSide * 0.68, -3.48, -0.76),
                Size = new Vec3(0.48, 0.44, 0.22),
                RotationDeg = new Vec3(-18, 0, 0)
            }, layerArmor);

            // Twin Heavy Rear Hamstring Hydraulic Dampers (hip rear trunnion -> rear knee yoke!)
            AddHydraulicPiston(
                el => AddRoot(el, layerMech),
                new Vec3(cx + rSide * 0.34, -0.82, -0.94),
                new Vec3(cx + rSide * 0.42, -4.12, -0.64),
                barrelRadius: 0.115, rodRadius: 0.068, barrelFraction: 0.55);

            // Armored Braided Hydraulic Flex-Hose looping smoothly along rear inner/outer calf recess
            AddSegmentedHose(
                el => AddRoot(el, layerMech),
                [
                    new Vec3(cx + rSide * 0.20, -0.88, -1.08),
                    new Vec3(cx + rSide * 0.28, -1.72, -1.24),
                    new Vec3(cx + rSide * 0.30, -2.68, -1.16),
                    new Vec3(cx + rSide * 0.26, -3.56, -0.88)
                ],
                radius: 0.048);
        }

        // Central Rear Heat-Sink Radiator Spine (dual stacked 6-fin bronze-steel radiator banks)
        AddRoot(new BoxElement { Material = "au_iron", Position = new Vec3(cx, -2.05, -0.88), Size = new Vec3(0.36, 2.35, 0.24) }, layerMech);
        for (int f = 0; f < 6; f++)
        {
            double fy = -1.18 - f * 0.34;
            AddRoot(new BoxElement
            {
                Material = (f % 2 == 0) ? "au_bronze" : "au_steel",
                Position = new Vec3(cx, fy, -1.04),
                Size = new Vec3(0.32, 0.07, 0.22),
                RotationDeg = new Vec3(-14, 0, 0)
            }, layerMech);
        }

        // =====================================================================
        // 7. RIGGING & ARTICULATION ANCHOR POINTS
        // =====================================================================
        AddRoot(new PtElement { Name = "hip_ball_pivot",       Position = Vec3.Zero }, layerHip);
        AddRoot(new PtElement { Name = "knee_pivot",           Position = new Vec3(cx, kneeY, 0.0) }, layerMech);
        AddRoot(new PtElement { Name = "thigh_front_x_center", Position = new Vec3(cx, -1.05, 1.32) }, layerXPanel);
        AddRoot(new PtElement { Name = "thigh_outer_flank",    Position = new Vec3(outerX + s * 0.24, -1.10, 0.0) }, layerArmor);

        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine($"# AS7-D ATLAS ASSAULT BATTLEMECH — MODERNIZED {(isLeft ? "UPPER LEFT LEG (ULLeg)" : "UPPER RIGHT LEG (URLeg)")}");
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "# Origin (0,0,0) = hip_ball_pivot | Knee Pivot = ({0:0.###}, {1:0.####}, 0)", cx, kneeY));
        sb.AppendLine("# Concept-Art Weathered Metallic Khaki / Bronze-Umber / Slate-Steel PBR Suite");
        sb.AppendLine("# Wide-Stance Ball-and-Socket Hip Joint (#atlas_hip_ball_socket) Ready for 3-DOF Rigging");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();
        foreach (var line in doc.Lines)
        {
            if (line.Element is null) continue;
            string indent = line.SubmodelScope is not null ? "  " : "";
            sb.AppendLine(TdcadSerializer.SerializeElement(line.Element, indent: indent));
        }
        return (sb.ToString(), totalEls, hipEls);
    }

    /// <summary>
    /// Emits a realistic 2-stage hydraulic cylinder (gunmetal barrel + bronze gland collar + polished chrome piston rod
    /// + bronze end clevis pins) spanning strictly from <paramref name="start"/> to <paramref name="end"/>.
    /// </summary>
    private static void AddHydraulicPiston(
        Action<GeometryElement> emit,
        Vec3 start,
        Vec3 end,
        double barrelRadius,
        double rodRadius,
        double barrelFraction = 0.55)
    {
        Vec3 delta = end - start;
        double totalLen = delta.Length;
        if (totalLen < 1e-4) return;
        Vec3 dir = delta / totalLen;
        Vec3 rot = CylinderRotationFromDir(dir);

        double barrelLen = totalLen * barrelFraction;
        double rodLen = totalLen * (1.0 - barrelFraction) + 0.14;

        Vec3 barrelMid = start + dir * (barrelLen * 0.5);
        Vec3 collarPos = start + dir * barrelLen;
        Vec3 rodMid    = start + dir * (totalLen - rodLen * 0.5);

        emit(new CylElement { Material = "au_gear",   Position = barrelMid, Radius = barrelRadius,        Length = barrelLen, Segments = 14, RotationDeg = rot });
        emit(new CylElement { Material = "au_bronze", Position = collarPos, Radius = barrelRadius * 1.18, Length = 0.09,      Segments = 14, RotationDeg = rot });
        emit(new CylElement { Material = "au_chrome", Position = rodMid,    Radius = rodRadius,           Length = rodLen,    Segments = 12, RotationDeg = rot });

        // Forged bronze clevis pins at both attachment joints
        emit(new CylElement { Material = "au_bronze", Position = start, Radius = barrelRadius * 1.08, Length = barrelRadius * 2.1, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
        emit(new CylElement { Material = "au_bronze", Position = end,   Radius = barrelRadius * 0.94, Length = barrelRadius * 1.9, Segments = 12, RotationDeg = new Vec3(0, 0, 90) });
    }

    private static void AddSegmentedHose(Action<GeometryElement> emit, Vec3[] pts, double radius)
    {
        for (int i = 0; i < pts.Length - 1; i++)
        {
            Vec3 a = pts[i];
            Vec3 b = pts[i + 1];
            Vec3 d = b - a;
            double len = d.Length;
            if (len < 1e-4) continue;
            Vec3 rot = CylinderRotationFromDir(d / len);
            emit(new CylElement
            {
                Material = "au_hose",
                Position = (a + b) * 0.5,
                Radius = radius,
                Length = len + radius * 0.8,
                Segments = 10,
                RotationDeg = rot
            });
            // Metallic hose clamp collar at intermediate elbow joints
            if (i > 0)
                emit(new CylElement { Material = "au_steel", Position = a, Radius = radius * 1.32, Length = radius * 1.4, Segments = 10, RotationDeg = rot });
        }
    }

    /// <summary>
    /// Emits a smooth UV-mapped spherical mesh (lat/lon quads + polar caps) for true forged ball-and-socket joints.
    /// </summary>
    private static void EmitUvSphere(Action<GeometryElement> emit, string mat, Vec3 center, double radius, int latSegs, int lonSegs)
    {
        Vec3 PointAt(int lat, int lon)
        {
            double phi = (lat / (double)latSegs) * System.Math.PI;
            double theta = (lon / (double)lonSegs) * 2.0 * System.Math.PI;
            double sp = System.Math.Sin(phi);
            double cp = System.Math.Cos(phi);
            return new Vec3(
                center.X + radius * sp * System.Math.Cos(theta),
                center.Y + radius * cp,
                center.Z + radius * sp * System.Math.Sin(theta));
        }

        for (int lat = 0; lat < latSegs; lat++)
        {
            double v0 = lat / (double)latSegs;
            double v1 = (lat + 1) / (double)latSegs;
            for (int lon = 0; lon < lonSegs; lon++)
            {
                double u0 = lon / (double)lonSegs;
                double u1 = (lon + 1) / (double)lonSegs;
                int lonNext = (lon + 1) % lonSegs;

                Vec3 p00 = PointAt(lat, lon);
                Vec3 p01 = PointAt(lat, lonNext);
                Vec3 p10 = PointAt(lat + 1, lon);
                Vec3 p11 = PointAt(lat + 1, lonNext);

                if (lat == 0)
                {
                    emit(new TriElement
                    {
                        Material = mat,
                        P1 = p00, P2 = p11, P3 = p10,
                        HasExplicitUv = true,
                        Uv1 = new(u0, v0), Uv2 = new(u1, v1), Uv3 = new(u0, v1)
                    });
                }
                else if (lat == latSegs - 1)
                {
                    emit(new TriElement
                    {
                        Material = mat,
                        P1 = p00, P2 = p01, P3 = p10,
                        HasExplicitUv = true,
                        Uv1 = new(u0, v0), Uv2 = new(u1, v0), Uv3 = new(u0, v1)
                    });
                }
                else
                {
                    emit(new QuadElement
                    {
                        Material = mat,
                        P1 = p00, P2 = p01, P3 = p11, P4 = p10,
                        HasExplicitUv = true,
                        Uv1 = new(u0, v0), Uv2 = new(u1, v0), Uv3 = new(u1, v1), Uv4 = new(u0, v1)
                    });
                }
            }
        }
    }

    /// <summary>
    /// Computes exact Euler degrees <c>(rx, ry, 0)</c> for <c>R = Rz * Ry * Rx</c> that maps local <c>+Y</c>
    /// onto unit direction <paramref name="unitDir"/>.
    /// </summary>
    private static Vec3 CylinderRotationFromDir(Vec3 unitDir)
    {
        double dy = System.Math.Clamp(unitDir.Y, -1.0, 1.0);
        double rx = System.Math.Acos(dy) * 180.0 / System.Math.PI;
        double sinRx = System.Math.Sqrt(System.Math.Max(0.0, 1.0 - dy * dy));
        double ry = (sinRx > 1e-5) ? System.Math.Atan2(unitDir.X, unitDir.Z) * 180.0 / System.Math.PI : 0.0;
        return new Vec3(rx, ry, 0.0);
    }

    /// <summary>
    /// Emits a planar textured disc normal to ±X so circular actuator faceplates map cleanly across [0..1] UVs.
    /// </summary>
    private static void EmitTexturedDiscX(Action<GeometryElement> emit, string mat, double x, double radius, int segs, bool facePosX)
    {
        Vec3 center = new(x, 0, 0);
        Vec2 uvCenter = new(0.5, 0.5);
        for (int i = 0; i < segs; i++)
        {
            double a0 = (i / (double)segs) * 2.0 * System.Math.PI;
            double a1 = ((i + 1) / (double)segs) * 2.0 * System.Math.PI;
            double c0 = System.Math.Cos(a0), s0 = System.Math.Sin(a0);
            double c1 = System.Math.Cos(a1), s1 = System.Math.Sin(a1);

            Vec3 p0 = new(x, s0 * radius, c0 * radius);
            Vec3 p1 = new(x, s1 * radius, c1 * radius);
            Vec2 uv0 = new(0.5 + c0 * 0.49, 0.5 + s0 * 0.49);
            Vec2 uv1 = new(0.5 + c1 * 0.49, 0.5 + s1 * 0.49);

            emit(new TriElement
            {
                Material = mat,
                P1 = center,
                P2 = facePosX ? p1 : p0,
                P3 = facePosX ? p0 : p1,
                HasExplicitUv = true,
                Uv1 = uvCenter,
                Uv2 = facePosX ? uv1 : uv0,
                Uv3 = facePosX ? uv0 : uv1
            });
        }
    }
}
