using Tdcad.Core.Document;
using Tdcad.Core.Math;

namespace Tdcad.Core.Modes;

public enum HumanPosePreset
{
    StandingAPose,
    CombatRifleStance,
    KneelingAim,
    SprintingStride,
    SeatedInCockpit
}

public enum ArmorArchetype
{
    TacticalSpaceMarine,
    ReconExoSuit,
    HeavyJuggernaut,
    EvaZeroGSuit
}

public enum WeaponLayout
{
    ConventionalRifle,
    BullpupCarbine,
    HeavyPulseLmg,
    PrecisionRailSniper,
    SidearmPistol
}

public enum WeaponOpticType
{
    RedDotHolo,
    LongScope,
    IronSights
}

public enum WeaponMuzzleType
{
    FlashHider,
    Suppressor,
    Compensator
}

public sealed class HumanRigArmorSpec
{
    public double HeightMeters { get; set; } = 1.80;
    public HumanPosePreset Pose { get; set; } = HumanPosePreset.StandingAPose;
    public double WalkCyclePhaseDeg { get; set; } = 0.0; // Used for interactive animation scrubbing!
    public double PoseBlend { get; set; } = 1.0;

    public bool IncludeDummyMannequin { get; set; } = true;
    public bool IncludeBattleArmor { get; set; } = true;
    public ArmorArchetype ArmorStyle { get; set; } = ArmorArchetype.TacticalSpaceMarine;
    public double ArmorBulk { get; set; } = 1.0; // 0.7..1.45 armor thickness multiplier
    public double JointClearanceMargin { get; set; } = 0.025; // meters
    public bool IncludeBackpack { get; set; } = true;
    public bool IncludeAnatomicalMounts { get; set; } = true;

    public string ArmorMaterial { get; set; } = "armor_white";
    public string UnderSuitMaterial { get; set; } = "hull_dark";
    public string AccentMaterial { get; set; } = "accent_orange";
    public string VisorMaterial { get; set; } = "glass_cyan";
}

public sealed class CurvedPlateSpec
{
    public double Radius { get; set; } = 0.22;
    public double ArcSweepDeg { get; set; } = 130.0;
    public double Height { get; set; } = 0.34;
    public double VerticalDomeCurve { get; set; } = 0.18; // 0 = cylindrical (greave/forearm), >0 = spherical dome (visor/pauldron/cuirass)
    public int Columns { get; set; } = 8;
    public int Rows { get; set; } = 4;
    public Vec3 Center { get; set; } = new(0, 1.32, 0.08);
    public string Material { get; set; } = "armor_white";
    public string Layer { get; set; } = "armor_plates";
}

public sealed class InfantryWeaponSpec
{
    public WeaponLayout Layout { get; set; } = WeaponLayout.ConventionalRifle;
    public WeaponOpticType Optic { get; set; } = WeaponOpticType.RedDotHolo;
    public WeaponMuzzleType Muzzle { get; set; } = WeaponMuzzleType.Compensator;
    public double BarrelLength { get; set; } = 0.42;
    public double GripAngleDeg { get; set; } = 22.0; // Ergonomic pistol grip angle (15..32 deg)
    public bool IncludePicatinnyRails { get; set; } = true;
    public bool IncludeUnderbarrel { get; set; } = true;
    public Vec3 Origin { get; set; } = new(0, 1.24, 0.42);
    public string BodyMaterial { get; set; } = "hull_dark";
    public string AccentMaterial { get; set; } = "hull_gray";
    public string GlowMaterial { get; set; } = "glow_cyan";
    public string Layer { get; set; } = "weapons";
}

public static class HumanAnatomicalMounts
{
    public const string HelmetVisor = "mount_helmet_visor";
    public const string Sternum = "mount_sternum";
    public const string Backpack = "mount_backpack";
    public const string ShoulderLeft = "mount_shoulder_L";
    public const string ShoulderRight = "mount_shoulder_R";
    public const string WristLeft = "mount_wrist_L";
    public const string WristRight = "mount_wrist_R";
    public const string Waist = "mount_waist";
    public const string ThighLeft = "mount_thigh_L";
    public const string ThighRight = "mount_thigh_R";
    public const string ShinLeft = "mount_shin_L";
    public const string ShinRight = "mount_shin_R";

    public static Dictionary<string, Vec3> FindMounts(TdcadDocument doc) =>
        AircraftHardpoints.FindMounts(doc);
}

public sealed record HumanBoneSegment(
    string Name,
    Vec3 Start,
    Vec3 End,
    double Radius);

public sealed record JointClearanceStatus(
    string JointName,
    Vec3 Position,
    double MinClearanceMeters,
    string Status); // "CLEAR", "TIGHT", "PINCH"

public sealed record HumanClearanceReport(
    List<JointClearanceStatus> Joints,
    List<HumanBoneSegment> Bones,
    int PinchCount,
    int TightCount,
    string Summary);

public sealed record HumanRigBuildResult(
    List<GeometryElement> DummyGeometry,
    List<GeometryElement> ArmorGeometry,
    List<PtElement> MountPoints,
    List<TdcadElement> AllDocumentElements,
    HumanClearanceReport Clearance);

public static class HumanScaleRigAndArmorBuilder
{
    public static HumanRigBuildResult BuildRigAndArmor(HumanRigArmorSpec spec)
    {
        double s = System.Math.Clamp(spec.HeightMeters / 1.80, 0.5, 2.0);
        double bulk = System.Math.Clamp(spec.ArmorBulk, 0.65, 1.6);

        // 1. Solve Forward Kinematics articulated human skeleton for the chosen pose & animation phase!
        var (bones, joints) = SolveHumanPose(spec.Pose, spec.WalkCyclePhaseDeg, s);

        var dummyGeom = new List<GeometryElement>();
        var armorGeom = new List<GeometryElement>();
        var mounts = new List<PtElement>();

        // 2. Build articulated cutaway human dummy mannequin on 'ref_human'
        if (spec.IncludeDummyMannequin)
        {
            foreach (var b in bones)
                AddAlignedLimbBox(dummyGeom, b.Start, b.End, b.Radius * 2.0, b.Radius * 1.9, "glass_cyan", "ref_human");
        }

        // 3. Build bone-bound Battle Armor / Exosuit plates aligned cleanly to every posed bone!
        if (spec.IncludeBattleArmor)
        {
            BuildBoneBoundArmor(armorGeom, bones, joints, spec, s, bulk);
        }

        // 4. Anatomical Snap Anchors (PT mount_*)
        if (spec.IncludeAnatomicalMounts)
        {
            Vec3 GetJ(string k, Vec3 fb) => joints.TryGetValue(k, out var v) ? v : fb;
            Vec3 head = GetJ("head", new Vec3(0, 1.68 * s, 0));
            Vec3 chest = GetJ("chest", new Vec3(0, 1.30 * s, 0));
            Vec3 pelvis = GetJ("pelvis", new Vec3(0, 0.94 * s, 0));

            mounts.Add(new PtElement { Name = HumanAnatomicalMounts.HelmetVisor, Position = head + new Vec3(0, 0.02 * s, 0.13 * s) });
            mounts.Add(new PtElement { Name = HumanAnatomicalMounts.Sternum, Position = chest + new Vec3(0, 0.0, 0.15 * s) });
            mounts.Add(new PtElement { Name = HumanAnatomicalMounts.Backpack, Position = chest + new Vec3(0, 0.02 * s, -0.17 * s) });
            mounts.Add(new PtElement { Name = HumanAnatomicalMounts.ShoulderLeft, Position = GetJ("shoulder_L", new Vec3(-0.22 * s, 1.44 * s, 0)) });
            mounts.Add(new PtElement { Name = HumanAnatomicalMounts.ShoulderRight, Position = GetJ("shoulder_R", new Vec3( 0.22 * s, 1.44 * s, 0)) });
            mounts.Add(new PtElement { Name = HumanAnatomicalMounts.WristLeft, Position = GetJ("hand_L", new Vec3(-0.29 * s, 0.86 * s, 0.05 * s)) });
            mounts.Add(new PtElement { Name = HumanAnatomicalMounts.WristRight, Position = GetJ("hand_R", new Vec3( 0.29 * s, 0.86 * s, 0.05 * s)) });
            mounts.Add(new PtElement { Name = HumanAnatomicalMounts.Waist, Position = pelvis + new Vec3(0, 0, 0.12 * s) });
            mounts.Add(new PtElement { Name = HumanAnatomicalMounts.ThighLeft, Position = (GetJ("hip_L", pelvis) + GetJ("knee_L", Vec3.Zero)) * 0.5 });
            mounts.Add(new PtElement { Name = HumanAnatomicalMounts.ThighRight, Position = (GetJ("hip_R", pelvis) + GetJ("knee_R", Vec3.Zero)) * 0.5 });
            mounts.Add(new PtElement { Name = HumanAnatomicalMounts.ShinLeft, Position = (GetJ("knee_L", Vec3.Zero) + GetJ("ankle_L", Vec3.Zero)) * 0.5 });
            mounts.Add(new PtElement { Name = HumanAnatomicalMounts.ShinRight, Position = (GetJ("knee_R", Vec3.Zero) + GetJ("ankle_R", Vec3.Zero)) * 0.5 });
        }

        // 5. Joint Clearance / Pinching Heatmap Evaluation!
        var clearance = EvaluateJointClearance(bones, joints, armorGeom, spec.JointClearanceMargin, spec.ArmorBulk);

        // Assemble all document elements
        var all = new List<TdcadElement>();
        if (spec.IncludeDummyMannequin)
            all.Add(new LayerDef { Name = "ref_human", Hidden = false, Cutaway = true, Alpha = 0.26f });
        if (spec.IncludeBattleArmor)
            all.Add(new LayerDef { Name = "armor_plates", Hidden = false, Cutaway = false, Alpha = 0.25f });

        all.AddRange(dummyGeom);
        all.AddRange(armorGeom);
        all.AddRange(mounts);

        return new HumanRigBuildResult(dummyGeom, armorGeom, mounts, all, clearance);
    }

    public static (List<HumanBoneSegment> Bones, Dictionary<string, Vec3> Joints) SolveHumanPose(
        HumanPosePreset pose,
        double walkPhaseDeg,
        double s = 1.0)
    {
        double phase = walkPhaseDeg * System.Math.PI / 180.0;
        double sw = System.Math.Sin(phase);
        double cw = System.Math.Cos(phase);

        // Default Standing A-Pose joint angles (degrees): pitch (+ forward), roll (+ outward)
        double pelvisY = 0.94 * s;
        double torsoPitch = 0, torsoYaw = 0;
        double lHipP = 0, lKneeP = 0, rHipP = 0, rKneeP = 0;
        double lShP = 0, lShRoll = 14, lElbP = 8;
        double rShP = 0, rShRoll = 14, rElbP = 8;

        switch (pose)
        {
            case HumanPosePreset.CombatRifleStance:
                pelvisY = 0.87 * s;
                torsoPitch = 10; torsoYaw = -16;
                lHipP = 22; lKneeP = -28;
                rHipP = -18; rKneeP = -18;
                lShP = 54; lShRoll = 18; lElbP = 68;
                rShP = 42; rShRoll = 22; rElbP = 88;
                break;

            case HumanPosePreset.KneelingAim:
                pelvisY = 0.56 * s;
                torsoPitch = 12; torsoYaw = -12;
                lHipP = 82; lKneeP = -86;
                rHipP = -14; rKneeP = -96;
                lShP = 58; lShRoll = 16; lElbP = 64;
                rShP = 45; rShRoll = 20; rElbP = 84;
                break;

            case HumanPosePreset.SprintingStride:
                pelvisY = (0.89 + 0.04 * System.Math.Abs(cw)) * s;
                torsoPitch = 18; torsoYaw = sw * 14;
                lHipP = sw * 42 + 6; lKneeP = -System.Math.Max(8, -cw * 58 + 22);
                rHipP = -sw * 42 + 6; rKneeP = -System.Math.Max(8, cw * 58 + 22);
                lShP = -sw * 48; lShRoll = 12; lElbP = 76;
                rShP = sw * 48; rShRoll = 12; rElbP = 76;
                break;

            case HumanPosePreset.SeatedInCockpit:
                pelvisY = 0.50 * s;
                torsoPitch = -12; torsoYaw = 0;
                lHipP = 88; lKneeP = -82;
                rHipP = 88; rKneeP = -82;
                lShP = 48; lShRoll = 10; lElbP = 38;
                rShP = 48; rShRoll = 10; rElbP = 38;
                break;

            default: // StandingAPose (still responds subtly if user scrubs WalkPhaseDeg!)
                if (System.Math.Abs(walkPhaseDeg) > 0.5)
                {
                    lHipP = sw * 18; lKneeP = -System.Math.Max(0, -cw * 24);
                    rHipP = -sw * 18; rKneeP = -System.Math.Max(0, cw * 24);
                    lShP = -sw * 20; rShP = sw * 20;
                }
                break;
        }

        Vec3 DirFromPitchYawRoll(double pitchDeg, double yawDeg, double rollDeg, Vec3 localAxis)
        {
            var m = Mat4.RotationY(yawDeg) * Mat4.RotationX(-pitchDeg) * Mat4.RotationZ(rollDeg);
            return m.TransformDirection(localAxis).Normalized();
        }

        var joints = new Dictionary<string, Vec3>(StringComparer.OrdinalIgnoreCase);
        var bones = new List<HumanBoneSegment>();

        Vec3 pelvis = new(0, pelvisY, 0);
        Vec3 spineDir = DirFromPitchYawRoll(-torsoPitch, torsoYaw, 0, Vec3.UnitY);
        Vec3 chest = pelvis + spineDir * (0.36 * s);
        Vec3 neck = chest + spineDir * (0.18 * s);
        Vec3 head = neck + spineDir * (0.18 * s);

        Vec3 torsoRight = Mat4.RotationY(torsoYaw).TransformDirection(Vec3.UnitX).Normalized();
        Vec3 shL = neck - torsoRight * (0.21 * s) - spineDir * (0.04 * s);
        Vec3 shR = neck + torsoRight * (0.21 * s) - spineDir * (0.04 * s);

        Vec3 hipL = pelvis - Vec3.UnitX * (0.11 * s);
        Vec3 hipR = pelvis + Vec3.UnitX * (0.11 * s);

        // Arms (Left = -X, Right = +X)
        Vec3 lUpperDir = DirFromPitchYawRoll(lShP, torsoYaw, -lShRoll, -Vec3.UnitY);
        Vec3 elbL = shL + lUpperDir * (0.30 * s);
        Vec3 lForeDir = DirFromPitchYawRoll(lShP + lElbP, torsoYaw, -lShRoll * 0.4, -Vec3.UnitY);
        Vec3 handL = elbL + lForeDir * (0.28 * s);

        Vec3 rUpperDir = DirFromPitchYawRoll(rShP, torsoYaw, rShRoll, -Vec3.UnitY);
        Vec3 elbR = shR + rUpperDir * (0.30 * s);
        Vec3 rForeDir = DirFromPitchYawRoll(rShP + rElbP, torsoYaw, rShRoll * 0.4, -Vec3.UnitY);
        Vec3 handR = elbR + rForeDir * (0.28 * s);

        // Legs
        Vec3 lThighDir = DirFromPitchYawRoll(lHipP, 0, -3, -Vec3.UnitY);
        Vec3 kneeL = hipL + lThighDir * (0.43 * s);
        Vec3 lShinDir = DirFromPitchYawRoll(lHipP + lKneeP, 0, -2, -Vec3.UnitY);
        Vec3 ankleL = kneeL + lShinDir * (0.42 * s);
        Vec3 footL = ankleL + new Vec3(0, -0.05 * s, 0.16 * s);

        Vec3 rThighDir = DirFromPitchYawRoll(rHipP, 0, 3, -Vec3.UnitY);
        Vec3 kneeR = hipR + rThighDir * (0.43 * s);
        Vec3 rShinDir = DirFromPitchYawRoll(rHipP + rKneeP, 0, 2, -Vec3.UnitY);
        Vec3 ankleR = kneeR + rShinDir * (0.42 * s);
        Vec3 footR = ankleR + new Vec3(0, -0.05 * s, 0.16 * s);

        // Shift whole rig vertically so the lowest foot rests cleanly on ground Y=0!
        double minY = System.Math.Min(ankleL.Y, ankleR.Y) - 0.06 * s;
        Vec3 shift = new(0, -minY, 0);
        Vec3 S(Vec3 p) => p + shift;

        pelvis = S(pelvis); chest = S(chest); neck = S(neck); head = S(head);
        shL = S(shL); shR = S(shR); elbL = S(elbL); elbR = S(elbR); handL = S(handL); handR = S(handR);
        hipL = S(hipL); hipR = S(hipR); kneeL = S(kneeL); kneeR = S(kneeR); ankleL = S(ankleL); ankleR = S(ankleR);
        footL = S(footL); footR = S(footR);

        joints["pelvis"] = pelvis; joints["chest"] = chest; joints["neck"] = neck; joints["head"] = head;
        joints["shoulder_L"] = shL; joints["shoulder_R"] = shR;
        joints["elbow_L"] = elbL; joints["elbow_R"] = elbR;
        joints["hand_L"] = handL; joints["hand_R"] = handR;
        joints["hip_L"] = hipL; joints["hip_R"] = hipR;
        joints["knee_L"] = kneeL; joints["knee_R"] = kneeR;
        joints["ankle_L"] = ankleL; joints["ankle_R"] = ankleR;

        bones.Add(new("pelvis", pelvis - new Vec3(0, 0.06 * s, 0), pelvis + new Vec3(0, 0.08 * s, 0), 0.15 * s));
        bones.Add(new("chest", pelvis + new Vec3(0, 0.08 * s, 0), neck, 0.17 * s));
        bones.Add(new("head", neck + new Vec3(0, 0.02 * s, 0), head + new Vec3(0, 0.08 * s, 0), 0.10 * s));
        bones.Add(new("upper_arm_L", shL, elbL, 0.052 * s));
        bones.Add(new("forearm_L", elbL, handL, 0.044 * s));
        bones.Add(new("upper_arm_R", shR, elbR, 0.052 * s));
        bones.Add(new("forearm_R", elbR, handR, 0.044 * s));
        bones.Add(new("thigh_L", hipL, kneeL, 0.072 * s));
        bones.Add(new("shin_L", kneeL, ankleL, 0.056 * s));
        bones.Add(new("foot_L", ankleL + new Vec3(0, -0.02 * s, -0.04 * s), footL, 0.05 * s));
        bones.Add(new("thigh_R", hipR, kneeR, 0.072 * s));
        bones.Add(new("shin_R", kneeR, ankleR, 0.056 * s));
        bones.Add(new("foot_R", ankleR + new Vec3(0, -0.02 * s, -0.04 * s), footR, 0.05 * s));

        return (bones, joints);
    }

    private static void BuildBoneBoundArmor(
        List<GeometryElement> g,
        List<HumanBoneSegment> bones,
        Dictionary<string, Vec3> joints,
        HumanRigArmorSpec spec,
        double s,
        double bulk)
    {
        double styleScale = spec.ArmorStyle switch
        {
            ArmorArchetype.HeavyJuggernaut => 1.32,
            ArmorArchetype.ReconExoSuit => 0.84,
            ArmorArchetype.EvaZeroGSuit => 1.06,
            _ => 1.08
        };
        double b = bulk * styleScale;
        const string layer = "armor_plates";

        var boneMap = bones.ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);

        // 1. Chest Cuirass & Backplate bound to chest bone
        if (boneMap.TryGetValue("chest", out var chest))
        {
            AddAlignedLimbBox(g, chest.Start, chest.End, 0.44 * s * b, 0.28 * s * b, spec.ArmorMaterial, layer);
            // Sloped pectoral chest plate & sternum badge
            Vec3 mid = (chest.Start + chest.End) * 0.5;
            g.Add(new WedgeElement { Material = spec.ArmorMaterial, Layer = layer, Position = mid + new Vec3(0, 0.04 * s, 0.14 * s * b), Size = new Vec3(0.36 * s * b, 0.22 * s, 0.09 * s * b) });
            g.Add(new BoxElement { Material = spec.AccentMaterial, Layer = layer, Position = mid + new Vec3(0, 0.06 * s, 0.18 * s * b), Size = new Vec3(0.14 * s, 0.07 * s, 0.03 * s) });

            if (spec.ArmorStyle == ArmorArchetype.HeavyJuggernaut)
                g.Add(new CylElement { Material = spec.ArmorMaterial, Layer = layer, Position = chest.End + new Vec3(0, 0.03 * s, 0), Radius = 0.21 * s * b, Length = 0.12 * s, Segments = 14 });

            // Dorsal Power Pack / EVA Thruster Pack
            if (spec.IncludeBackpack)
            {
                Vec3 packPos = mid + new Vec3(0, 0.04 * s, -0.22 * s * b);
                g.Add(new BoxElement { Material = spec.UnderSuitMaterial, Layer = layer, Position = packPos, Size = new Vec3(0.32 * s * b, 0.36 * s, 0.16 * s * b) });
                foreach (double side in new[] { -0.14 * s * b, 0.14 * s * b })
                    g.Add(new CylElement { Material = spec.ArmorMaterial, Layer = layer, Position = packPos + new Vec3(side, 0.10 * s, -0.05 * s), Radius = 0.065 * s * b, Length = 0.18 * s, Segments = 12, RotationDeg = new Vec3(24, 0, 0) });
            }
        }

        // 2. Helmet + Visor bound to head bone
        if (boneMap.TryGetValue("head", out var head))
        {
            Vec3 hc = (head.Start + head.End) * 0.5;
            if (spec.ArmorStyle == ArmorArchetype.EvaZeroGSuit)
            {
                g.Add(new CylElement { Material = spec.VisorMaterial, Layer = layer, Position = hc, Radius = 0.145 * s * b, Length = 0.24 * s, Segments = 16 });
                g.Add(new CylElement { Material = spec.ArmorMaterial, Layer = layer, Position = hc - new Vec3(0, 0.12 * s, 0), Radius = 0.155 * s * b, Length = 0.06 * s, Segments = 16 });
            }
            else
            {
                g.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = layer, Position = hc, Size = new Vec3(0.22 * s * b, 0.25 * s * b, 0.25 * s * b) });
                g.Add(new BoxElement { Material = spec.VisorMaterial, Layer = layer, Position = hc + new Vec3(0, 0.02 * s, 0.115 * s * b), Size = new Vec3(0.18 * s * b, 0.09 * s, 0.05 * s) });
                g.Add(new WedgeElement { Material = spec.AccentMaterial, Layer = layer, Position = hc + new Vec3(0, 0.13 * s * b, 0.02 * s), Size = new Vec3(0.10 * s, 0.05 * s, 0.20 * s) });
            }
        }

        // 3. Pelvis Belt & Armored Tassets
        if (boneMap.TryGetValue("pelvis", out var pel))
        {
            Vec3 pc = (pel.Start + pel.End) * 0.5;
            g.Add(new BoxElement { Material = spec.UnderSuitMaterial, Layer = layer, Position = pc, Size = new Vec3(0.38 * s * b, 0.15 * s, 0.24 * s * b) });
            g.Add(new BoxElement { Material = spec.AccentMaterial, Layer = layer, Position = pc + new Vec3(0, 0.02 * s, 0.12 * s * b), Size = new Vec3(0.14 * s, 0.08 * s, 0.05 * s) });
        }

        // 4. Shoulder Pauldrons, Upper Arm & Forearm Gauntlets (Left & Right)
        foreach (string side in new[] { "L", "R" })
        {
            double sgn = side == "L" ? -1.0 : 1.0;
            if (joints.TryGetValue($"shoulder_{side}", out var sh))
            {
                double pSize = (spec.ArmorStyle == ArmorArchetype.HeavyJuggernaut ? 0.24 : 0.18) * s * b;
                g.Add(new BoxElement { Material = spec.ArmorMaterial, Layer = layer, Position = sh + new Vec3(sgn * 0.05 * s, 0.03 * s, 0), Size = new Vec3(pSize, pSize * 0.92, pSize * 1.10), RotationDeg = new Vec3(0, 0, sgn * -16) });
                g.Add(new BoxElement { Material = spec.AccentMaterial, Layer = layer, Position = sh + new Vec3(sgn * (0.05 * s + pSize * 0.45), 0.03 * s, 0), Size = new Vec3(0.025 * s, pSize * 0.72, pSize * 0.85), RotationDeg = new Vec3(0, 0, sgn * -16) });
            }
            if (boneMap.TryGetValue($"upper_arm_{side}", out var ua))
                AddAlignedLimbBox(g, Vec3.Lerp(ua.Start, ua.End, 0.18), Vec3.Lerp(ua.Start, ua.End, 0.84), 0.12 * s * b, 0.12 * s * b, spec.UnderSuitMaterial, layer);
            if (boneMap.TryGetValue($"forearm_{side}", out var fa))
                AddAlignedLimbBox(g, Vec3.Lerp(fa.Start, fa.End, 0.14), Vec3.Lerp(fa.Start, fa.End, 0.90), 0.115 * s * b, 0.12 * s * b, spec.ArmorMaterial, layer);
        }

        // 5. Thigh Cuisses, Knee Caps, Shin Greaves & Armored Sabaton Boots
        foreach (string side in new[] { "L", "R" })
        {
            if (boneMap.TryGetValue($"thigh_{side}", out var th))
                AddAlignedLimbBox(g, Vec3.Lerp(th.Start, th.End, 0.12), Vec3.Lerp(th.Start, th.End, 0.86), 0.175 * s * b, 0.185 * s * b, spec.ArmorMaterial, layer);
            if (joints.TryGetValue($"knee_{side}", out var kn))
                g.Add(new BoxElement { Material = spec.AccentMaterial, Layer = layer, Position = kn + new Vec3(0, 0, 0.095 * s * b), Size = new Vec3(0.11 * s * b, 0.11 * s * b, 0.06 * s) });
            if (boneMap.TryGetValue($"shin_{side}", out var shn))
                AddAlignedLimbBox(g, Vec3.Lerp(shn.Start, shn.End, 0.10), Vec3.Lerp(shn.Start, shn.End, 0.92), 0.15 * s * b, 0.165 * s * b, spec.ArmorMaterial, layer);
            if (boneMap.TryGetValue($"foot_{side}", out var ft))
                AddAlignedLimbBox(g, ft.Start, ft.End, 0.135 * s * b, 0.10 * s * b, spec.UnderSuitMaterial, layer);
        }
    }

    /// <summary>
    /// Evaluates armor-to-joint clearance across shoulders, elbows, hips, knees, and neck.
    /// Flags pinching/clipping when armor bulk or extreme pose angles crowd a joint!
    /// </summary>
    public static HumanClearanceReport EvaluateJointClearance(
        List<HumanBoneSegment> bones,
        Dictionary<string, Vec3> joints,
        List<GeometryElement> armorGeom,
        double clearanceMarginMeters,
        double armorBulk)
    {
        var results = new List<JointClearanceStatus>();
        string[] checkJoints = ["neck", "shoulder_L", "shoulder_R", "elbow_L", "elbow_R", "hip_L", "hip_R", "knee_L", "knee_R"];
        int pinches = 0, tights = 0;

        foreach (string jName in checkJoints)
        {
            if (!joints.TryGetValue(jName, out var jPos)) continue;

            double minDist = double.MaxValue;
            foreach (var el in armorGeom)
            {
                Vec3 c;
                double halfSpan;
                switch (el)
                {
                    case BoxElement bx:
                        c = bx.Position;
                        halfSpan = bx.Size.Length * 0.28;
                        break;
                    case WedgeElement wg:
                        c = wg.Position;
                        halfSpan = wg.Size.Length * 0.25;
                        break;
                    case CylElement cy:
                        c = cy.Position;
                        halfSpan = System.Math.Max(cy.Radius, cy.Length * 0.35);
                        break;
                    default:
                        continue;
                }
                double d = Vec3.Distance(jPos, c) - halfSpan;
                if (d < minDist) minDist = d;
            }

            // Account for armor bulk crowding on deep joint flexion
            double effectiveClearance = (minDist == double.MaxValue ? 0.10 : minDist) - System.Math.Max(0, (armorBulk - 1.15) * 0.08);
            string status;
            if (effectiveClearance < 0.0)
            {
                status = "PINCH";
                pinches++;
            }
            else if (effectiveClearance < clearanceMarginMeters)
            {
                status = "TIGHT";
                tights++;
            }
            else
            {
                status = "CLEAR";
            }
            results.Add(new JointClearanceStatus(jName, jPos, effectiveClearance, status));
        }

        string summary = pinches > 0
            ? $"Joint Clearance: {pinches} PINCHING, {tights} tight — reduce Armor Bulk or add joint relief!"
            : (tights > 0
                ? $"Joint Clearance: 0 pinches, {tights} tight margin(s) (<{clearanceMarginMeters * 100:0.#} cm)"
                : $"Joint Clearance: ALL {results.Count} JOINTS CLEAR (≥{clearanceMarginMeters * 100:0.#} cm)");

        return new HumanClearanceReport(results, bones, pinches, tights, summary);
    }

    /// <summary>
    /// Curved Armor Plate &amp; Visor Contour Tool: bends a configurable Columns × Rows QUAD grid
    /// smoothly around a cylindrical or spherical limb/helmet contour!
    /// </summary>
    public static List<TdcadElement> BuildCurvedArmorPlate(CurvedPlateSpec spec)
    {
        var els = new List<TdcadElement>
        {
            new LayerDef { Name = spec.Layer, Hidden = false, Cutaway = false, Alpha = 0.25f }
        };

        int cols = System.Math.Clamp(spec.Columns, 2, 24);
        int rows = System.Math.Clamp(spec.Rows, 1, 12);
        double R = System.Math.Max(0.05, spec.Radius);
        double sweepRad = System.Math.Clamp(spec.ArcSweepDeg, 15.0, 350.0) * System.Math.PI / 180.0;
        double dome = System.Math.Clamp(spec.VerticalDomeCurve, 0.0, 0.85);

        Vec3[,] grid = new Vec3[rows + 1, cols + 1];
        for (int r = 0; r <= rows; r++)
        {
            double v = (r / (double)rows) - 0.5; // -0.5 .. +0.5
            double y = spec.Center.Y + v * spec.Height;
            // Spherical dome tapering toward top/bottom edges
            double rMod = R * (1.0 - dome * (4.0 * v * v));
            for (int c = 0; c <= cols; c++)
            {
                double u = (c / (double)cols) - 0.5;
                double ang = u * sweepRad; // 0 = straight ahead (+Z)
                double x = spec.Center.X + System.Math.Sin(ang) * rMod;
                double z = spec.Center.Z + System.Math.Cos(ang) * rMod;
                grid[r, c] = new Vec3(x, y, z);
            }
        }

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                els.Add(new QuadElement
                {
                    Material = spec.Material,
                    Layer = spec.Layer,
                    P1 = grid[r, c],
                    P2 = grid[r, c + 1],
                    P3 = grid[r + 1, c + 1],
                    P4 = grid[r + 1, c]
                });
            }
        }

        return els;
    }

    /// <summary>
    /// Infantry Weapon Kitbasher: parametric conventional/bullpup/LMG/sniper/pistol receivers,
    /// Picatinny sci-fi rails, optics, suppressors/compensators, underbarrel attachments &amp; ergonomic grip angle!
    /// </summary>
    public static List<TdcadElement> BuildInfantryWeapon(InfantryWeaponSpec spec)
    {
        var els = new List<TdcadElement>
        {
            new LayerDef { Name = spec.Layer, Hidden = false, Cutaway = false, Alpha = 0.25f }
        };

        Vec3 o = spec.Origin;
        double bLen = System.Math.Clamp(spec.BarrelLength, 0.14, 0.95);
        double gripAng = System.Math.Clamp(spec.GripAngleDeg, 10.0, 36.0);
        bool isPistol = spec.Layout == WeaponLayout.SidearmPistol;
        bool isBullpup = spec.Layout == WeaponLayout.BullpupCarbine;
        bool isHeavy = spec.Layout == WeaponLayout.HeavyPulseLmg;
        bool isSniper = spec.Layout == WeaponLayout.PrecisionRailSniper;

        double recLen = isPistol ? 0.22 : (isBullpup ? 0.54 : (isHeavy ? 0.62 : (isSniper ? 0.56 : 0.44)));
        double recH = isPistol ? 0.055 : (isHeavy ? 0.125 : 0.095);
        double recW = isPistol ? 0.036 : (isHeavy ? 0.082 : 0.058);

        // Main Receiver
        els.Add(new BoxElement { Material = spec.BodyMaterial, Layer = spec.Layer, Position = o, Size = new Vec3(recW, recH, recLen) });
        // Handguard / Shroud
        double guardZ = recLen * 0.5 + bLen * 0.34;
        if (!isPistol)
            els.Add(new BoxElement { Material = spec.AccentMaterial, Layer = spec.Layer, Position = o + new Vec3(0, 0.004, guardZ), Size = new Vec3(recW * 0.92, recH * 0.78, bLen * 0.68) });

        // Buttstock (except pistol; bullpup has integrated compact rear stock)
        if (!isPistol)
        {
            double stockLen = isBullpup ? 0.14 : (isSniper ? 0.30 : 0.24);
            els.Add(new BoxElement { Material = spec.BodyMaterial, Layer = spec.Layer, Position = o + new Vec3(0, -0.015, -recLen * 0.5 - stockLen * 0.45), Size = new Vec3(recW * 0.85, recH * 1.08, stockLen) });
        }

        // Ergonomic Pistol Grip angled at GripAngleDeg
        double gripZ = isBullpup ? recLen * 0.16 : (isPistol ? -0.06 : -recLen * 0.26);
        els.Add(new BoxElement { Material = spec.BodyMaterial, Layer = spec.Layer, Position = o + new Vec3(0, -recH * 0.5 - 0.055, gripZ), Size = new Vec3(recW * 0.68, 0.125, 0.044), RotationDeg = new Vec3(-gripAng, 0, 0) });

        // Magazine (behind grip for Bullpup, forward for Conventional/Sniper, drum for LMG!)
        double magZ = isBullpup ? -recLen * 0.30 : (isPistol ? gripZ : recLen * 0.16);
        if (isHeavy)
            els.Add(new CylElement { Material = spec.AccentMaterial, Layer = spec.Layer, Position = o + new Vec3(0, -recH * 0.5 - 0.075, magZ), Radius = 0.078, Length = 0.11, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
        else if (!isPistol)
            els.Add(new BoxElement { Material = spec.AccentMaterial, Layer = spec.Layer, Position = o + new Vec3(0, -recH * 0.5 - 0.09, magZ), Size = new Vec3(recW * 0.62, 0.17, 0.065), RotationDeg = new Vec3(10, 0, 0) });

        // Barrel + Glowing Sci-Fi Accelerator Strip (for Rail Sniper / Pulse LMG)
        double barrelZ = recLen * 0.5 + bLen * 0.5;
        els.Add(new CylElement { Material = spec.BodyMaterial, Layer = spec.Layer, Position = o + new Vec3(0, 0.014, barrelZ), Radius = isHeavy ? 0.022 : 0.014, Length = bLen, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
        if (isSniper || isHeavy)
            els.Add(new BoxElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = o + new Vec3(0, 0.014, guardZ + 0.04), Size = new Vec3(recW + 0.008, 0.012, bLen * 0.62) });

        // Muzzle Attachment
        double muzzleZ = recLen * 0.5 + bLen;
        switch (spec.Muzzle)
        {
            case WeaponMuzzleType.Suppressor:
                els.Add(new CylElement { Material = spec.BodyMaterial, Layer = spec.Layer, Position = o + new Vec3(0, 0.014, muzzleZ + 0.095), Radius = 0.024, Length = 0.19, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
                break;
            case WeaponMuzzleType.Compensator:
                els.Add(new BoxElement { Material = spec.AccentMaterial, Layer = spec.Layer, Position = o + new Vec3(0, 0.014, muzzleZ + 0.035), Size = new Vec3(0.036, 0.036, 0.07) });
                break;
            default:
                els.Add(new CylElement { Material = spec.AccentMaterial, Layer = spec.Layer, Position = o + new Vec3(0, 0.014, muzzleZ + 0.025), Radius = 0.018, Length = 0.05, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
                break;
        }

        // Top Picatinny / Sci-Fi Rail
        if (spec.IncludePicatinnyRails)
        {
            double railLen = recLen + (isPistol ? 0.0 : bLen * 0.52);
            double railZ = isPistol ? 0.0 : bLen * 0.24;
            els.Add(new BoxElement { Material = spec.AccentMaterial, Layer = spec.Layer, Position = o + new Vec3(0, recH * 0.5 + 0.009, railZ), Size = new Vec3(0.024, 0.016, railLen) });
        }

        // Optic Attachment
        double opticY = recH * 0.5 + 0.042;
        switch (spec.Optic)
        {
            case WeaponOpticType.LongScope:
                els.Add(new CylElement { Material = spec.BodyMaterial, Layer = spec.Layer, Position = o + new Vec3(0, opticY + 0.01, 0.04), Radius = 0.024, Length = 0.30, Segments = 14, RotationDeg = new Vec3(90, 0, 0) });
                els.Add(new CylElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = o + new Vec3(0, opticY + 0.01, 0.195), Radius = 0.019, Length = 0.015, Segments = 12, RotationDeg = new Vec3(90, 0, 0) });
                break;
            case WeaponOpticType.RedDotHolo:
                els.Add(new BoxElement { Material = spec.BodyMaterial, Layer = spec.Layer, Position = o + new Vec3(0, opticY, 0.02), Size = new Vec3(0.042, 0.050, 0.088) });
                els.Add(new BoxElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = o + new Vec3(0, opticY + 0.006, 0.066), Size = new Vec3(0.028, 0.024, 0.008) });
                break;
            default:
                els.Add(new BoxElement { Material = spec.BodyMaterial, Layer = spec.Layer, Position = o + new Vec3(0, opticY - 0.012, -recLen * 0.32), Size = new Vec3(0.022, 0.024, 0.024) });
                els.Add(new BoxElement { Material = spec.BodyMaterial, Layer = spec.Layer, Position = o + new Vec3(0, opticY - 0.012, guardZ + bLen * 0.25), Size = new Vec3(0.016, 0.028, 0.018) });
                break;
        }

        // Underbarrel Tactical Foregrip / Micro-Launcher
        if (spec.IncludeUnderbarrel && !isPistol)
        {
            els.Add(new CylElement { Material = spec.BodyMaterial, Layer = spec.Layer, Position = o + new Vec3(0, -recH * 0.5 - 0.048, guardZ + 0.05), Radius = 0.018, Length = 0.095, Segments = 10 });
            els.Add(new CylElement { Material = spec.GlowMaterial, Layer = spec.Layer, Position = o + new Vec3(0, -recH * 0.45, guardZ + bLen * 0.28), Radius = 0.010, Length = 0.045, Segments = 10, RotationDeg = new Vec3(90, 0, 0) });
        }

        // Named Muzzle & Grip Anchor Points
        els.Add(new PtElement { Name = "mount_weapon_grip", Position = o + new Vec3(0, -recH * 0.5 - 0.05, gripZ) });
        els.Add(new PtElement { Name = "mount_weapon_muzzle", Position = o + new Vec3(0, 0.014, muzzleZ + 0.08) });

        return els;
    }

    /// <summary>
    /// Appends the live 3D Human Joint Clearance Heatmap (green/amber/red joint rings + posed bones)
    /// onto ReferenceOverlayData!
    /// </summary>
    public static void AppendHumanClearanceOverlay(ReferenceOverlayData d, HumanClearanceReport report)
    {
        // Draw articulated bone skeleton stick-lines
        foreach (var b in report.Bones)
            d.Lines.Add(new OverlayLine(b.Start, b.End, 0.30f, 0.90f, 1.0f, 0.85f));

        // Draw color-coded joint clearance heatmap markers!
        foreach (var j in report.Joints)
        {
            (float r, float g, float bl) = j.Status switch
            {
                "PINCH" => (1.00f, 0.25f, 0.22f),
                "TIGHT" => (1.00f, 0.78f, 0.20f),
                _ => (0.28f, 0.94f, 0.48f)
            };
            double rad = j.Status == "PINCH" ? 0.085 : 0.060;
            d.GhostBoxes.Add(new OverlayBox(j.Position, new Vec3(rad * 1.4, rad * 1.4, rad * 1.4), new Vec3(45, 45, 0), r, g, bl, 0.42f));
            d.Lines.Add(new OverlayLine(j.Position - Vec3.UnitX * rad, j.Position + Vec3.UnitX * rad, r, g, bl, 0.95f));
            d.Lines.Add(new OverlayLine(j.Position - Vec3.UnitY * rad, j.Position + Vec3.UnitY * rad, r, g, bl, 0.95f));
            d.Lines.Add(new OverlayLine(j.Position - Vec3.UnitZ * rad, j.Position + Vec3.UnitZ * rad, r, g, bl, 0.95f));
        }
    }

    private static void AddAlignedLimbBox(List<GeometryElement> g, Vec3 a, Vec3 b, double w, double d, string mat, string layer)
    {
        Vec3 delta = b - a;
        double len = delta.Length;
        if (len < 0.01) return;
        Vec3 dir = delta / len;
        Vec3 refV = System.Math.Abs(dir.Z) < 0.9 ? Vec3.UnitZ : Vec3.UnitX;
        Vec3 right = Vec3.Cross(dir, refV).Normalized();
        Vec3 fwd = Vec3.Cross(right, dir).Normalized();
        Vec3 rot = Mat4.FromBasis((a + b) * 0.5, right, dir, fwd).ExtractEulerDeg();

        g.Add(new BoxElement
        {
            Material = mat,
            Layer = layer,
            Position = (a + b) * 0.5,
            Size = new Vec3(w, len, d),
            RotationDeg = rot
        });
    }
}
