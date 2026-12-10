using System.Globalization;
using System.Text;
using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Math;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Full-body articulated BattleMech joint state for the 100-ton <b>AS7-D Atlas Assault BattleMech</b>.
/// Covers pelvis root, 360° waist twist, 3-DOF ball-and-socket hips, knees, ankles, 3-DOF shoulders,
/// bicep yaw swivel, elbows, wrists, and per-finger battle-fist articulation.
/// </summary>
public sealed record AtlasMechPose
{
    // Pelvis Root
    public Vec3 PelvisOffset { get; init; } = Vec3.Zero;
    public double PelvisPitchDeg { get; init; }
    public double PelvisYawDeg { get; init; }
    public double PelvisRollDeg { get; init; }

    // Waist Twist / Torso
    public double TorsoPitchDeg { get; init; }
    public double TorsoYawDeg { get; init; }
    public double TorsoRollDeg { get; init; }

    // Left Leg (Hip Ball -> Knee -> Ankle)
    public double LeftHipPitchDeg { get; init; }   // Negative = thigh forward (+Z)
    public double LeftHipYawDeg { get; init; }     // Positive = turnout left (+X)
    public double LeftHipRollDeg { get; init; }    // Positive = splay outward left (+X)
    public double LeftKneePitchDeg { get; init; }  // Positive = bend shin backward (-Z)
    public double LeftAnklePitchDeg { get; init; }
    public double LeftAnkleYawDeg { get; init; }
    public double LeftAnkleRollDeg { get; init; }

    // Right Leg (Hip Ball -> Knee -> Ankle)
    public double RightHipPitchDeg { get; init; }  // Negative = thigh forward (+Z)
    public double RightHipYawDeg { get; init; }    // Negative = turnout right (-X)
    public double RightHipRollDeg { get; init; }   // Negative = splay outward right (-X)
    public double RightKneePitchDeg { get; init; } // Positive = bend shin backward (-Z)
    public double RightAnklePitchDeg { get; init; }
    public double RightAnkleYawDeg { get; init; }
    public double RightAnkleRollDeg { get; init; }

    // Left Arm (Shoulder -> Bicep Yaw -> Elbow -> Wrist -> 5-Finger Curl)
    public double LeftShoulderPitchDeg { get; init; }
    public double LeftShoulderYawDeg { get; init; }
    public double LeftShoulderRollDeg { get; init; }  // Positive = splay arm outward left (+X)
    public double LeftUpperArmYawDeg { get; init; }
    public double LeftElbowPitchDeg { get; init; }    // Positive = lower forearm downward from horizontal +Z
    public double LeftWristPitchDeg { get; init; }
    public double LeftWristYawDeg { get; init; }
    public double LeftWristRollDeg { get; init; }
    public AtlasHandFingerPose LeftFingers { get; init; } = AtlasHandFingerPose.ClenchedFist;

    // Right Arm (Shoulder -> Bicep Yaw -> Elbow -> Wrist -> 5-Finger Curl)
    public double RightShoulderPitchDeg { get; init; }
    public double RightShoulderYawDeg { get; init; }
    public double RightShoulderRollDeg { get; init; } // Negative = splay arm outward right (-X)
    public double RightUpperArmYawDeg { get; init; }
    public double RightElbowPitchDeg { get; init; }   // Positive = lower forearm downward from horizontal +Z
    public double RightWristPitchDeg { get; init; }
    public double RightWristYawDeg { get; init; }
    public double RightWristRollDeg { get; init; }
    public AtlasHandFingerPose RightFingers { get; init; } = AtlasHandFingerPose.ClenchedFist;

    /// <summary>When true, keeps both armored foot soles flush and level with the ground plane while respecting ankle yaw.</summary>
    public bool AutoLevelFeet { get; init; } = true;

    /// <summary>When true, translates the entire mech vertically so the lowest foot sole rests flush at <c>Y = 0</c>.</summary>
    public bool SnapLowestFootToGround { get; init; } = true;

    /// <summary>Clean neutral wide-stance standing reference pose.</summary>
    public static AtlasMechPose NeutralStanding => new()
    {
        LeftShoulderRollDeg = 8.0,
        RightShoulderRollDeg = -8.0,
        LeftElbowPitchDeg = 32.0,
        RightElbowPitchDeg = 32.0,
        LeftFingers = AtlasHandFingerPose.ClenchedFist,
        RightFingers = AtlasHandFingerPose.ClenchedFist
    };

    /// <summary>
    /// Iconic predatory battle-stance directly inspired by the classic AS7-D Atlas concept artwork:
    /// planted right anchor leg, widely splayed &amp; bent left stride leg, twisted forward-hunched torso
    /// aiming the right AC/20 &amp; glowing skull eyes at the target, and muscular downward-hanging armored
    /// arms with tightly clenched dark battle-fists.
    /// </summary>
    public static AtlasMechPose ConceptArtHero => new()
    {
        PelvisYawDeg = 12.0,
        PelvisPitchDeg = 3.0,
        PelvisRollDeg = -2.0,

        TorsoYawDeg = -14.0,
        TorsoPitchDeg = 5.0,
        TorsoRollDeg = 1.0,

        // Right leg (viewer's left): planted firmly forward-square anchor leg
        RightHipPitchDeg = -8.0,
        RightHipRollDeg = -5.0,
        RightHipYawDeg = -10.0,
        RightKneePitchDeg = 12.0,
        RightAnkleYawDeg = -10.0,

        // Left leg (viewer's right): wide, dramatic BattleMech stride splayed outward & bent!
        LeftHipPitchDeg = -22.0,
        LeftHipRollDeg = 18.0,
        LeftHipYawDeg = 22.0,
        LeftKneePitchDeg = 34.0,
        LeftAnkleYawDeg = 28.0,

        // Right arm (viewer's left): splayed boldly outward & hanging downward below AC/20
        RightShoulderPitchDeg = 10.0,
        RightShoulderRollDeg = -20.0,
        RightShoulderYawDeg = 4.0,
        RightUpperArmYawDeg = -14.0,
        RightElbowPitchDeg = 48.0,
        RightWristRollDeg = -14.0,
        RightWristPitchDeg = 6.0,
        RightFingers = AtlasHandFingerPose.ClenchedFist,

        // Left arm (viewer's right): heavy muscular hanging stance with dark clenched battle-fist
        LeftShoulderPitchDeg = 6.0,
        LeftShoulderRollDeg = 14.0,
        LeftShoulderYawDeg = -4.0,
        LeftUpperArmYawDeg = 10.0,
        LeftElbowPitchDeg = 56.0,
        LeftWristRollDeg = 12.0,
        LeftWristPitchDeg = 4.0,
        LeftFingers = AtlasHandFingerPose.ClenchedFist,

        AutoLevelFeet = true,
        SnapLowestFootToGround = true
    };
}

/// <summary>Resolved 3D world-space forward-kinematics transform for every articulated AS7-D Atlas bone.</summary>
public sealed record AtlasRigWorldState(
    Mat4 Pelvis,
    Mat4 Torso,
    Mat4 LeftUpperLeg,
    Mat4 LeftLowerLeg,
    Mat4 LeftFoot,
    Mat4 RightUpperLeg,
    Mat4 RightLowerLeg,
    Mat4 RightFoot,
    Mat4 LeftShoulder,
    Mat4 LeftUpperArm,
    Mat4 LeftLowerArm,
    Mat4 LeftHand,
    Mat4 RightShoulder,
    Mat4 RightUpperArm,
    Mat4 RightLowerArm,
    Mat4 RightHand,
    Vec3 Ac20MuzzleWorld,
    Vec3 LeftLaserMuzzleWorld,
    Vec3 RightLaserMuzzleWorld,
    Vec3 Lrm10LeftMuzzleWorld,
    Vec3 Lrm10RightMuzzleWorld,
    Vec3 Srm6MuzzleWorld,
    double LowestFootSoleY);

/// <summary>
/// Hierarchical 3D Forward-Kinematics Rigging &amp; Posing Engine for the modernized 100-ton
/// <b>AS7-D Atlas Assault BattleMech</b>.
/// <para>
/// Chains every articulated BattleMech sub-model with exact 0.000 m joint continuity from Pelvis →
/// 3-DOF Hip Ball → Knee Rotor → Ankle Gear → Ground, and Pelvis → Waist Turntable → Torso →
/// 3-DOF Shoulder → Bicep Swivel → Elbow Rotor → Forearm Gauntlet → Wrist → Articulated Battle-Fist.
/// </para>
/// </summary>
public static class AtlasMechRig
{
    public const string HeroPoseFileName = "AtlasMW4_HeroPose.tdcad";

    public const double NeutralPelvisHeightY = 9.5625;

    // Exact local joint offsets matching our modernized builders to 0.0001 m!
    public static readonly Vec3 PelvisToTorsoWaist      = new(0.0, AtlasHipsBuilder.WaistTurntableTopY, 0.04);
    public static readonly Vec3 PelvisToLeftHipBall     = new( AtlasHipsBuilder.HipBallHalfSpacingX, 0.0, 0.0);
    public static readonly Vec3 PelvisToRightHipBall    = new(-AtlasHipsBuilder.HipBallHalfSpacingX, 0.0, 0.0);

    public static readonly Vec3 LeftHipToKnee           = new( AtlasUpperLegBuilder.FemurLateralOffset, -AtlasUpperLegBuilder.HipToKneeDropY, 0.0);
    public static readonly Vec3 RightHipToKnee          = new(-AtlasUpperLegBuilder.FemurLateralOffset, -AtlasUpperLegBuilder.HipToKneeDropY, 0.0);
    public static readonly Vec3 LowerLegAnkleToKnee     = AtlasLowerLegBuilder.KneePivotLocal; // (0, +3.35, +0.02)
    public static readonly Vec3 FootOriginToAnkle       = new(1.125, 0.12, -1.22);

    /// <summary>The four ground-contact points along the foot sole in Foot local space.</summary>
    public static readonly Vec3[] SoleContactLocalPoints =
    [
        new(1.125, AtlasFootBuilder.GroundY,  2.20),
        new(1.125, AtlasFootBuilder.GroundY, -3.35),
        new(0.000, AtlasFootBuilder.GroundY,  1.80),
        new(2.250, AtlasFootBuilder.GroundY,  1.80)
    ];

    private static readonly Vec3 TorsoToLeftShoulder     = new( 3.28, 4.35, 0.18);
    private static readonly Vec3 TorsoToRightShoulder    = new(-3.28, 4.35, 0.18);
    private static readonly Vec3 LeftShoulderToUpperArm  = AtlasArmBuilder.LeftUpperArmMountInShoulder;  // (+0.96, -0.94, 0)
    private static readonly Vec3 RightShoulderToUpperArm = AtlasArmBuilder.RightUpperArmMountInShoulder; // (-0.96, -0.94, 0)
    private static readonly Vec3 LeftUpperArmToElbow     = new( 0.0913, -AtlasArmBuilder.UpperArmElbowDropY, 0.0);
    private static readonly Vec3 RightUpperArmToElbow    = new(-0.0537, -AtlasArmBuilder.UpperArmElbowDropY, 0.0);
    private static readonly Vec3 LowerArmOriginToElbow   = new(0.0, -1.05, 0.22);
    private static readonly Vec3 LowerArmOriginToWrist   = new(0.0, -1.18, 3.28);

    /// <summary>Evaluates the exact hierarchical forward kinematics for any <see cref="AtlasMechPose"/>.</summary>
    public static AtlasRigWorldState Evaluate(AtlasMechPose pose, double groundY = 0.0)
    {
        var raw = EvaluateInternal(pose, verticalShiftY: 0.0);
        if (!pose.SnapLowestFootToGround)
            return raw;

        double deltaY = groundY - raw.LowestFootSoleY;
        return EvaluateInternal(pose, verticalShiftY: deltaY);
    }

    private static AtlasRigWorldState EvaluateInternal(AtlasMechPose pose, double verticalShiftY)
    {
        // 1. Pelvis Root
        Vec3 rootPos = new(pose.PelvisOffset.X, pose.PelvisOffset.Y + NeutralPelvisHeightY + verticalShiftY, pose.PelvisOffset.Z);
        Mat4 mPelvis = Mat4.FromTRS(rootPos, new Vec3(pose.PelvisPitchDeg, pose.PelvisYawDeg, pose.PelvisRollDeg), Vec3.One);

        // 2. Left Leg Chain: Pelvis -> Hip Ball -> Knee -> Ankle -> Foot
        Mat4 mLeftHip = mPelvis
            * Mat4.Translation(PelvisToLeftHipBall)
            * Mat4.FromEulerDeg(new Vec3(pose.LeftHipPitchDeg, pose.LeftHipYawDeg, pose.LeftHipRollDeg));

        Mat4 mLeftKneePivot = mLeftHip
            * Mat4.Translation(LeftHipToKnee)
            * Mat4.RotationX(pose.LeftKneePitchDeg);

        Mat4 mLeftLowerLeg = mLeftKneePivot * Mat4.Translation(-LowerLegAnkleToKnee);
        Mat4 mLeftFoot = ComputeFootMatrix(mLeftLowerLeg, pose.AutoLevelFeet,
            pose.LeftAnklePitchDeg, pose.LeftAnkleYawDeg, pose.LeftAnkleRollDeg,
            pelvisYawDeg: pose.PelvisYawDeg);

        // 3. Right Leg Chain: Pelvis -> Hip Ball -> Knee -> Ankle -> Foot
        Mat4 mRightHip = mPelvis
            * Mat4.Translation(PelvisToRightHipBall)
            * Mat4.FromEulerDeg(new Vec3(pose.RightHipPitchDeg, pose.RightHipYawDeg, pose.RightHipRollDeg));

        Mat4 mRightKneePivot = mRightHip
            * Mat4.Translation(RightHipToKnee)
            * Mat4.RotationX(pose.RightKneePitchDeg);

        Mat4 mRightLowerLeg = mRightKneePivot * Mat4.Translation(-LowerLegAnkleToKnee);
        Mat4 mRightFoot = ComputeFootMatrix(mRightLowerLeg, pose.AutoLevelFeet,
            pose.RightAnklePitchDeg, pose.RightAnkleYawDeg, pose.RightAnkleRollDeg,
            pelvisYawDeg: pose.PelvisYawDeg);

        // 4. Waist Twist -> Torso
        Mat4 mTorso = mPelvis
            * Mat4.Translation(PelvisToTorsoWaist)
            * Mat4.FromEulerDeg(new Vec3(pose.TorsoPitchDeg, pose.TorsoYawDeg, pose.TorsoRollDeg));

        // 5. Left Arm Chain: Torso -> Shoulder -> Bicep Yaw -> Elbow -> LowerArm -> Wrist -> Hand
        Mat4 mLeftShoulder = mTorso
            * Mat4.Translation(TorsoToLeftShoulder)
            * Mat4.FromEulerDeg(new Vec3(pose.LeftShoulderPitchDeg, pose.LeftShoulderYawDeg, pose.LeftShoulderRollDeg));

        Mat4 mLeftUpperArm = mLeftShoulder
            * Mat4.Translation(LeftShoulderToUpperArm)
            * Mat4.RotationY(pose.LeftUpperArmYawDeg);

        Mat4 mLeftElbowPivot = mLeftUpperArm
            * Mat4.Translation(LeftUpperArmToElbow)
            * Mat4.RotationX(pose.LeftElbowPitchDeg);

        Mat4 mLeftLowerArm = mLeftElbowPivot * Mat4.Translation(-LowerArmOriginToElbow);

        Mat4 mLeftHand = mLeftLowerArm
            * Mat4.Translation(LowerArmOriginToWrist)
            * Mat4.FromEulerDeg(new Vec3(pose.LeftWristPitchDeg, pose.LeftWristYawDeg, pose.LeftWristRollDeg));

        // 6. Right Arm Chain: Torso -> Shoulder -> Bicep Yaw -> Elbow -> LowerArm -> Wrist -> Hand
        Mat4 mRightShoulder = mTorso
            * Mat4.Translation(TorsoToRightShoulder)
            * Mat4.FromEulerDeg(new Vec3(pose.RightShoulderPitchDeg, pose.RightShoulderYawDeg, pose.RightShoulderRollDeg));

        Mat4 mRightUpperArm = mRightShoulder
            * Mat4.Translation(RightShoulderToUpperArm)
            * Mat4.RotationY(pose.RightUpperArmYawDeg);

        Mat4 mRightElbowPivot = mRightUpperArm
            * Mat4.Translation(RightUpperArmToElbow)
            * Mat4.RotationX(pose.RightElbowPitchDeg);

        Mat4 mRightLowerArm = mRightElbowPivot * Mat4.Translation(-LowerArmOriginToElbow);

        Mat4 mRightHand = mRightLowerArm
            * Mat4.Translation(LowerArmOriginToWrist)
            * Mat4.FromEulerDeg(new Vec3(pose.RightWristPitchDeg, pose.RightWristYawDeg, pose.RightWristRollDeg));

        // Measure lowest ground-contact sole point across both feet (sole sits at Foot local Y = -1.500)
        double lowestSoleY = System.Math.Min(
            ComputeFootLowestSoleY(mLeftFoot),
            ComputeFootLowestSoleY(mRightFoot));

        // World weapon muzzle coordinates ready for Film Studio VFX & firing choreography!
        Vec3 ac20Muzzle       = mTorso.TransformPoint(new Vec3(-2.42, 1.92, 3.70));
        Vec3 lrm10LeftMuzzle  = mTorso.TransformPoint(new Vec3( 1.98, 3.84, 2.18));
        Vec3 lrm10RightMuzzle = mTorso.TransformPoint(new Vec3(-1.98, 3.84, 2.18));
        Vec3 srm6Muzzle       = mTorso.TransformPoint(new Vec3( 2.48, 1.92, 2.38));
        Vec3 leftLaserMuzzle  = mLeftLowerArm.TransformPoint(new Vec3(0.0, 0.44, 3.60));
        Vec3 rightLaserMuzzle = mRightLowerArm.TransformPoint(new Vec3(0.0, 0.44, 3.60));

        return new AtlasRigWorldState(
            mPelvis, mTorso,
            mLeftHip, mLeftLowerLeg, mLeftFoot,
            mRightHip, mRightLowerLeg, mRightFoot,
            mLeftShoulder, mLeftUpperArm, mLeftLowerArm, mLeftHand,
            mRightShoulder, mRightUpperArm, mRightLowerArm, mRightHand,
            ac20Muzzle, leftLaserMuzzle, rightLaserMuzzle,
            lrm10LeftMuzzle, lrm10RightMuzzle, srm6Muzzle,
            lowestSoleY);
    }

    private static Mat4 ComputeFootMatrix(
        Mat4 mLowerLeg,
        bool autoLevel,
        double anklePitchDeg,
        double ankleYawDeg,
        double ankleRollDeg,
        double pelvisYawDeg)
    {
        if (autoLevel)
        {
            // Plant foot sole dead-flat on horizontal ground while rotating cleanly around world Y!
            Vec3 ankleWorld = mLowerLeg.TransformPoint(Vec3.Zero);
            return Mat4.Translation(ankleWorld)
                * Mat4.RotationY(pelvisYawDeg + ankleYawDeg)
                * Mat4.FromEulerDeg(new Vec3(anklePitchDeg, 0.0, ankleRollDeg))
                * Mat4.Translation(-FootOriginToAnkle);
        }

        return mLowerLeg
            * Mat4.FromEulerDeg(new Vec3(anklePitchDeg, ankleYawDeg, ankleRollDeg))
            * Mat4.Translation(-FootOriginToAnkle);
    }

    /// <summary>Computes the lowest Y coordinate across the four ground-contact points of the foot sole.</summary>
    public static double ComputeFootLowestSoleY(Mat4 mFoot)
    {
        double minY = double.PositiveInfinity;
        foreach (var p in SoleContactLocalPoints)
        {
            double y = mFoot.TransformPoint(p).Y;
            if (y < minY) minY = y;
        }
        return minY;
    }

    /// <summary>Computes the world-space center of the foot sole pressure patch.</summary>
    public static Vec3 ComputeFootSoleCenter(Mat4 mFoot) =>
        mFoot.TransformPoint(new Vec3(AtlasFootBuilder.Cx, AtlasFootBuilder.GroundY, -0.55));

    /// <summary>
    /// Exports a fully rigged, independently posed <c>.tdcad</c> assembly (such as <c>AtlasMW4_HeroPose.tdcad</c>)
    /// using our modernized sub-models, standalone articulated shoulder pauldrons, and custom finger-posed hands!
    /// </summary>
    public static string ExportPosedAtlasAssembly(
        string atlasModelDir,
        AtlasMechPose pose,
        string outputFileName = HeroPoseFileName,
        double groundY = 0.0)
    {
        Directory.CreateDirectory(atlasModelDir);

        // Emit independent shoulder-pauldron-only submodels (without hard-baked child ULArm/URArm) for full arm posing!
        const string lShoulderRigFile = "AtlasMW4-LShoulder_Rigged.tdcad";
        const string rShoulderRigFile = "AtlasMW4-RShoulder_Rigged.tdcad";
        AtlasShoulderBuilder.WriteStandaloneShoulderOnly(Path.Combine(atlasModelDir, lShoulderRigFile), isLeft: true);
        AtlasShoulderBuilder.WriteStandaloneShoulderOnly(Path.Combine(atlasModelDir, rShoulderRigFile), isLeft: false);

        // Emit custom finger-posed Battle-Fists if fingers differ from default clenched fist (or always cleanly update!)
        string lHandFile = AtlasHandsAndAmsBuilder.LeftHandFileName;
        string rHandFile = AtlasHandsAndAmsBuilder.RightHandFileName;
        if (pose.LeftFingers != AtlasHandFingerPose.ClenchedFist || pose.RightFingers != AtlasHandFingerPose.ClenchedFist)
        {
            lHandFile = "AtlasMW4-LHand_Posed.tdcad";
            rHandFile = "AtlasMW4-RHand_Posed.tdcad";
            AtlasHandsAndAmsBuilder.WritePosedHand(Path.Combine(atlasModelDir, lHandFile), isLeft: true, pose.LeftFingers);
            AtlasHandsAndAmsBuilder.WritePosedHand(Path.Combine(atlasModelDir, rHandFile), isLeft: false, pose.RightFingers);
        }

        var state = Evaluate(pose, groundY);
        var sb = new StringBuilder();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# AS7-D ATLAS ASSAULT BATTLEMECH — FULL KINEMATIC RIGGED POSE");
        sb.AppendLine("# Generated by AtlasMechRig (Pelvis -> Hips/Knees/Ankles & Torso/Shoulders/Elbows/Wrists/Fingers)");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("UNIT meters");
        sb.AppendLine();

        string[] layers =
        [
            "atlas_rig_hips", "atlas_rig_torso",
            "atlas_rig_lleg", "atlas_rig_rleg",
            "atlas_rig_larm", "atlas_rig_rarm"
        ];
        foreach (string l in layers) sb.AppendLine($"LAYER {l}");
        sb.AppendLine();

        void EmitRef(string target, Mat4 m, string layer)
        {
            Vec3 pos = new(m.M03, m.M13, m.M23);
            Vec3 rot = ExtractEulerDegZYX(m);
            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "REF {0} POS {1:0.####} {2:0.####} {3:0.####} ROT {4:0.###} {5:0.###} {6:0.###} LAYER {7}",
                target, pos.X, pos.Y, pos.Z, rot.X, rot.Y, rot.Z, layer));
        }

        EmitRef(AtlasHipsBuilder.HipsFileName,          state.Pelvis,        "atlas_rig_hips");
        EmitRef(AtlasTorsoBuilder.TorsoFileName,        state.Torso,         "atlas_rig_torso");

        EmitRef(AtlasUpperLegBuilder.LeftUpperLegFileName,  state.LeftUpperLeg,  "atlas_rig_lleg");
        EmitRef(AtlasLowerLegBuilder.LowerLegFileName,      state.LeftLowerLeg,  "atlas_rig_lleg");
        EmitRef(AtlasFootBuilder.FootFileName,              state.LeftFoot,      "atlas_rig_lleg");

        EmitRef(AtlasUpperLegBuilder.RightUpperLegFileName, state.RightUpperLeg, "atlas_rig_rleg");
        EmitRef(AtlasLowerLegBuilder.LowerLegFileName,      state.RightLowerLeg, "atlas_rig_rleg");
        EmitRef(AtlasFootBuilder.FootFileName,              state.RightFoot,     "atlas_rig_rleg");

        EmitRef(lShoulderRigFile,                       state.LeftShoulder,  "atlas_rig_larm");
        EmitRef(AtlasArmBuilder.LeftUpperArmFileName,   state.LeftUpperArm,  "atlas_rig_larm");
        EmitRef(AtlasArmBuilder.LowerArmFileName,       state.LeftLowerArm,  "atlas_rig_larm");
        EmitRef(lHandFile,                              state.LeftHand,      "atlas_rig_larm");

        EmitRef(rShoulderRigFile,                       state.RightShoulder, "atlas_rig_rarm");
        EmitRef(AtlasArmBuilder.RightUpperArmFileName,  state.RightUpperArm, "atlas_rig_rarm");
        EmitRef(AtlasArmBuilder.LowerArmFileName,       state.RightLowerArm, "atlas_rig_rarm");
        EmitRef(rHandFile,                              state.RightHand,     "atlas_rig_rarm");

        string outPath = Path.Combine(atlasModelDir, outputFileName);
        File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
        return outPath;
    }

    /// <summary>
    /// Extracts exact Euler degrees <c>(rx, ry, rz)</c> matching <c>Mat4.FromEulerDeg(v) = Rz(rz) * Ry(ry) * Rx(rx)</c>.
    /// </summary>
    public static Vec3 ExtractEulerDegZYX(Mat4 m)
    {
        double sinY = System.Math.Clamp(-m.M20, -1.0, 1.0);
        double ry = System.Math.Asin(sinY);
        double cosY = System.Math.Cos(ry);
        double rx, rz;
        if (System.Math.Abs(cosY) > 1e-6)
        {
            rx = System.Math.Atan2(m.M21, m.M22);
            rz = System.Math.Atan2(m.M10, m.M00);
        }
        else
        {
            rx = System.Math.Atan2(-m.M12, m.M11);
            rz = 0.0;
        }
        const double radToDeg = 180.0 / System.Math.PI;
        return new Vec3(rx * radToDeg, ry * radToDeg, rz * radToDeg);
    }
}
