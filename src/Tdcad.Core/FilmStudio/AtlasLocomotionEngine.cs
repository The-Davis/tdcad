using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Math;

namespace Tdcad.Core.FilmStudio;

/// <summary>
/// Desired world-space placement and orientation for a single AS7-D Atlas foot passed to <see cref="AtlasLegIkSolver"/>.
/// </summary>
public readonly record struct AtlasFootTarget(
    double WorldX,
    double WorldZ,
    double ClearanceY,
    double FootYawDeg,
    double FootPitchDeg = 0.0,
    double FootRollDeg = 0.0);

/// <summary>
/// Evaluated ground-contact telemetry for one Atlas foot after forward-kinematics verification.
/// </summary>
public readonly record struct AtlasFootContactState(
    Vec3 AnkleWorld,
    Vec3 SoleCenterWorld,
    double LowestSoleY,
    double GroundY,
    double ClearanceMeters,
    bool IsGrounded,
    bool JustTouchedDown,
    double VerticalVelocityMps,
    double FootYawDeg);

/// <summary>
/// Complete output of an analytical IK + ground-detection solve: joint-angle pose, FK world transforms,
/// and per-foot ground contact state.
/// </summary>
public sealed record AtlasIkSolveResult(
    AtlasMechPose Pose,
    AtlasRigWorldState WorldState,
    AtlasFootContactState LeftFoot,
    AtlasFootContactState RightFoot);

/// <summary>
/// Single timed footstep specification consumed by <see cref="AtlasGaitController"/>.
/// </summary>
public readonly record struct AtlasFootstepPlan(
    bool IsLeft,
    double TargetX,
    double TargetZ,
    double TargetYawDeg,
    double StepStartTime,
    double StepDuration,
    double LiftHeightMeters);

/// <summary>
/// Per-frame desired leg/pelvis/arm target produced by <see cref="AtlasGaitController"/> before IK resolution.
/// </summary>
public sealed record AtlasGaitFrameState(
    AtlasFootTarget LeftFoot,
    AtlasFootTarget RightFoot,
    double PelvisBaseX,
    double PelvisBaseY,
    double PelvisBaseZ,
    double PelvisPitchDeg,
    double PelvisYawDeg,
    double PelvisRollDeg,
    double TorsoPitchDeg,
    double TorsoYawDeg,
    double TorsoRollDeg,
    double LeftShoulderPitchDeg,
    double LeftShoulderRollDeg,
    double LeftElbowPitchDeg,
    double RightShoulderPitchDeg,
    double RightShoulderRollDeg,
    double RightElbowPitchDeg,
    bool InCombatStance,
    double LeftFootVelY,
    double RightFootVelY);

/// <summary>
/// Canonical BattleTech 100.0-ton lumped-mass distribution for the AS7-D Atlas Assault BattleMech,
/// driving static center-of-mass weight transfer and inertial impact impulses.
/// </summary>
public static class AtlasChassisMassModel
{
    public const double TorsoAndWeaponsTons = 42.0;
    public const double PelvisAndGyroTons   = 14.0;
    public const double LeftArmTons         = 7.0;
    public const double RightArmTons        = 7.0;
    public const double LeftLegTons         = 15.0;
    public const double RightLegTons        = 15.0;
    public const double TotalMassTons       = TorsoAndWeaponsTons + PelvisAndGyroTons + LeftArmTons + RightArmTons + LeftLegTons + RightLegTons; // 100.0 t
    public const double UpperBodyFraction   = (TorsoAndWeaponsTons + PelvisAndGyroTons + LeftArmTons + RightArmTons) / TotalMassTons;         // 0.70

    /// <summary>
    /// Computes the horizontal center-of-mass pelvis X position shifted toward whichever foot carries
    /// the majority of the 70-ton upper chassis during single-support stride phases.
    /// </summary>
    public static double ComputeStaticComShiftX(
        double leftFootX,
        double rightFootX,
        double leftSupportWeight01,
        double rightSupportWeight01)
    {
        double wL = System.Math.Clamp(leftSupportWeight01, 0.0, 1.0);
        double wR = System.Math.Clamp(rightSupportWeight01, 0.0, 1.0);
        double wSum = wL + wR;
        if (wSum <= 1e-6)
            return 0.5 * (leftFootX + rightFootX);

        double bias = (wL - wR) / wSum; // +1 = all weight over Left, -1 = all weight over Right
        double midX = 0.5 * (leftFootX + rightFootX);
        double halfSpan = 0.5 * (leftFootX - rightFootX);
        // Shift CoM toward planted leg scaled by upper-body mass fraction (0.70), keeping strong heavy authority
        return midX + halfSpan * bias * UpperBodyFraction * 0.62;
    }
}

/// <summary>
/// 2nd-order damped spring-damper modeling 100-ton hydraulic knee-bend vertical squash,
/// torso pitch/roll inertial whip on footstrike, and weapon recoil absorption while feet remain planted.
/// </summary>
public sealed class AtlasSuspensionDynamics
{
    public double PelvisDropY { get; private set; }
    public double PelvisVelY { get; private set; }
    public double TorsoPitchLagDeg { get; private set; }
    public double TorsoPitchVelDeg { get; private set; }
    public double TorsoRollLagDeg { get; private set; }
    public double TorsoRollVelDeg { get; private set; }

    public void Reset()
    {
        PelvisDropY = 0.0;
        PelvisVelY = 0.0;
        TorsoPitchLagDeg = 0.0;
        TorsoPitchVelDeg = 0.0;
        TorsoRollLagDeg = 0.0;
        TorsoRollVelDeg = 0.0;
    }

    /// <summary>Injects downward 100-ton hydraulic compression and upper-torso nod upon foot touchdown.</summary>
    public void ApplyFootImpact(double impactSpeedMps, bool isLeftFoot)
    {
        double scale = System.Math.Clamp(impactSpeedMps / 4.2, 0.45, 1.45) * (AtlasChassisMassModel.TotalMassTons / 100.0);
        PelvisVelY -= 3.15 * scale;
        TorsoPitchVelDeg += 26.0 * scale;
        TorsoRollVelDeg += (isLeftFoot ? 1.0 : -1.0) * 14.0 * scale;
    }

    /// <summary>Applies directional heavy weapon recoil to the upper torso and IK knee suspension.</summary>
    public void ApplyWeaponRecoil(double pitchKickDeg, double rollKickDeg, double downwardDropImpulseMps)
    {
        TorsoPitchVelDeg += pitchKickDeg;
        TorsoRollVelDeg += rollKickDeg;
        PelvisVelY -= downwardDropImpulseMps;
    }

    /// <summary>Advances the damped spring-damper simulation by <paramref name="dt"/> seconds.</summary>
    public void Step(double dt)
    {
        if (dt <= 0.0) return;

        // Vertical hydraulic knee suspension (omega = 9.5 rad/s, zeta = 0.72 -> heavy settle without bouncy oscillation)
        const double omegaY = 9.5;
        const double zetaY  = 0.72;
        double accY = -omegaY * omegaY * PelvisDropY - 2.0 * zetaY * omegaY * PelvisVelY;
        PelvisVelY += accY * dt;
        PelvisDropY = System.Math.Clamp(PelvisDropY + PelvisVelY * dt, -0.75, 0.18);

        // Upper-torso pitch/roll inertia (42t torso + arms rocking against waist gyro dampers)
        const double omegaRot = 8.4;
        const double zetaRot  = 0.68;
        double accP = -omegaRot * omegaRot * TorsoPitchLagDeg - 2.0 * zetaRot * omegaRot * TorsoPitchVelDeg;
        TorsoPitchVelDeg += accP * dt;
        TorsoPitchLagDeg = System.Math.Clamp(TorsoPitchLagDeg + TorsoPitchVelDeg * dt, -14.0, 14.0);

        double accR = -omegaRot * omegaRot * TorsoRollLagDeg - 2.0 * zetaRot * omegaRot * TorsoRollVelDeg;
        TorsoRollVelDeg += accR * dt;
        TorsoRollLagDeg = System.Math.Clamp(TorsoRollLagDeg + TorsoRollVelDeg * dt, -10.0, 10.0);
    }
}

/// <summary>
/// Exact 3D closed-form 2-bone analytical Inverse Kinematics solver and ground-hit detector
/// for the articulated <b>AS7-D Atlas</b> legs.
/// </summary>
public static class AtlasLegIkSolver
{
    public const double MinReachMeters      = 4.75;
    public const double MaxReachMeters      = 7.96;
    public const double GroundContactEps    = 0.025;
    public const double MinKneePitchDeg     = 4.6;
    public const double MaxKneePitchDeg     = 114.0;

    private static readonly double LowerLegLength =
        System.Math.Sqrt(AtlasMechRig.LowerLegAnkleToKnee.Y * AtlasMechRig.LowerLegAnkleToKnee.Y
                       + AtlasMechRig.LowerLegAnkleToKnee.Z * AtlasMechRig.LowerLegAnkleToKnee.Z);

    private static readonly double KneeZeroBiasRad =
        System.Math.Atan2(AtlasMechRig.LowerLegAnkleToKnee.Z, AtlasMechRig.LowerLegAnkleToKnee.Y);

    /// <summary>
    /// Samples the maximum ground elevation underneath all four corners of the Atlas foot sole
    /// centered at (<paramref name="footX"/>, <paramref name="footZ"/>) with <paramref name="footYawDeg"/>.
    /// </summary>
    public static double SampleFootGroundY(
        double footX,
        double footZ,
        double footYawDeg,
        Func<double, double, double> sampleGroundY)
    {
        double rad = footYawDeg * System.Math.PI / 180.0;
        double c = System.Math.Cos(rad);
        double s = System.Math.Sin(rad);

        double maxGround = double.NegativeInfinity;
        foreach (Vec3 solePt in AtlasMechRig.SoleContactLocalPoints)
        {
            double lx = solePt.X - AtlasMechRig.FootOriginToAnkle.X;
            double lz = solePt.Z - AtlasMechRig.FootOriginToAnkle.Z;
            double wx = footX + lx * c + lz * s;
            double wz = footZ - lx * s + lz * c;
            double g = sampleGroundY(wx, wz);
            if (g > maxGround) maxGround = g;
        }
        return double.IsNegativeInfinity(maxGround) ? sampleGroundY(footX, footZ) : maxGround;
    }

    /// <summary>
    /// Computes the minimum Y offset of the four foot sole contact corners relative to the ankle pivot
    /// under foot pitch and roll (equals <c>-1.620 m</c> when flat).
    /// </summary>
    public static double ComputeMinSoleOffsetBelowAnkle(double footPitchDeg, double footRollDeg)
    {
        Mat4 rot = Mat4.FromEulerDeg(new Vec3(footPitchDeg, 0.0, footRollDeg));
        double minY = double.PositiveInfinity;
        foreach (Vec3 solePt in AtlasMechRig.SoleContactLocalPoints)
        {
            Vec3 rel = solePt - AtlasMechRig.FootOriginToAnkle;
            double y = rot.TransformDirection(rel).Y;
            if (y < minY) minY = y;
        }
        return minY;
    }

    /// <summary>
    /// Solves exact 3D hip/knee/ankle angles to place both feet at <paramref name="leftTarget"/> and
    /// <paramref name="rightTarget"/> on top of terrain sampled by <paramref name="sampleGroundY"/>,
    /// clamping pelvis height safely inside leg reach and reporting ground hit-detection events.
    /// </summary>
    public static AtlasIkSolveResult Solve(
        AtlasFootTarget leftTarget,
        AtlasFootTarget rightTarget,
        Vec3 pelvisWorldPos,
        double pelvisPitchDeg,
        double pelvisYawDeg,
        double pelvisRollDeg,
        AtlasMechPose upperBodyTemplate,
        Func<double, double, double> sampleGroundY,
        bool prevLeftGrounded = true,
        bool prevRightGrounded = true,
        double leftVertVelMps = 0.0,
        double rightVertVelMps = 0.0)
    {
        double leftGroundY  = SampleFootGroundY(leftTarget.WorldX,  leftTarget.WorldZ,  leftTarget.FootYawDeg,  sampleGroundY);
        double rightGroundY = SampleFootGroundY(rightTarget.WorldX, rightTarget.WorldZ, rightTarget.FootYawDeg, sampleGroundY);

        double leftMinSoleOffset  = ComputeMinSoleOffsetBelowAnkle(leftTarget.FootPitchDeg,  leftTarget.FootRollDeg);
        double rightMinSoleOffset = ComputeMinSoleOffsetBelowAnkle(rightTarget.FootPitchDeg, rightTarget.FootRollDeg);

        Vec3 leftAnkleWorld = new(
            leftTarget.WorldX,
            leftGroundY + System.Math.Max(0.0, leftTarget.ClearanceY) - leftMinSoleOffset,
            leftTarget.WorldZ);

        Vec3 rightAnkleWorld = new(
            rightTarget.WorldX,
            rightGroundY + System.Math.Max(0.0, rightTarget.ClearanceY) - rightMinSoleOffset,
            rightTarget.WorldZ);

        // Ensure pelvis Y never lifts hip balls past MaxReachMeters from either planted/swinging ankle
        Mat4 pelvisRot = Mat4.FromEulerDeg(new Vec3(pelvisPitchDeg, pelvisYawDeg, pelvisRollDeg));
        Vec3 leftHipOffsetW  = pelvisRot.TransformDirection(AtlasMechRig.PelvisToLeftHipBall);
        Vec3 rightHipOffsetW = pelvisRot.TransformDirection(AtlasMechRig.PelvisToRightHipBall);

        double safePelvisY = pelvisWorldPos.Y;
        safePelvisY = ClampPelvisYForReach(safePelvisY, pelvisWorldPos, leftHipOffsetW,  leftAnkleWorld);
        safePelvisY = ClampPelvisYForReach(safePelvisY, pelvisWorldPos, rightHipOffsetW, rightAnkleWorld);
        Vec3 finalPelvisPos = new(pelvisWorldPos.X, safePelvisY, pelvisWorldPos.Z);

        // Solve Left & Right legs analytically in Pelvis-local space
        var (lHipPitch, lHipYaw, lHipRoll, lKneePitch, lAnklePitch, lAnkleYaw, lAnkleRoll) = SolveLegAngles(
            isLeft: true,
            finalPelvisPos, pelvisRot, pelvisYawDeg,
            leftAnkleWorld, leftTarget);

        var (rHipPitch, rHipYaw, rHipRoll, rKneePitch, rAnklePitch, rAnkleYaw, rAnkleRoll) = SolveLegAngles(
            isLeft: false,
            finalPelvisPos, pelvisRot, pelvisYawDeg,
            rightAnkleWorld, rightTarget);

        AtlasMechPose solvedPose = upperBodyTemplate with
        {
            PelvisOffset = new Vec3(
                finalPelvisPos.X,
                finalPelvisPos.Y - AtlasMechRig.NeutralPelvisHeightY,
                finalPelvisPos.Z),
            PelvisPitchDeg = pelvisPitchDeg,
            PelvisYawDeg   = pelvisYawDeg,
            PelvisRollDeg  = pelvisRollDeg,

            LeftHipPitchDeg  = lHipPitch,
            LeftHipYawDeg    = lHipYaw,
            LeftHipRollDeg   = lHipRoll,
            LeftKneePitchDeg = lKneePitch,
            LeftAnklePitchDeg = lAnklePitch,
            LeftAnkleYawDeg   = lAnkleYaw,
            LeftAnkleRollDeg  = lAnkleRoll,

            RightHipPitchDeg  = rHipPitch,
            RightHipYawDeg    = rHipYaw,
            RightHipRollDeg   = rHipRoll,
            RightKneePitchDeg = rKneePitch,
            RightAnklePitchDeg = rAnklePitch,
            RightAnkleYawDeg   = rAnkleYaw,
            RightAnkleRollDeg  = rAnkleRoll,

            AutoLevelFeet = true,
            SnapLowestFootToGround = false
        };

        AtlasRigWorldState worldState = AtlasMechRig.Evaluate(solvedPose, groundY: 0.0);

        double lSoleMinY = AtlasMechRig.ComputeFootLowestSoleY(worldState.LeftFoot);
        double rSoleMinY = AtlasMechRig.ComputeFootLowestSoleY(worldState.RightFoot);

        double lClear = lSoleMinY - leftGroundY;
        double rClear = rSoleMinY - rightGroundY;

        bool lGrounded = lClear <= GroundContactEps;
        bool rGrounded = rClear <= GroundContactEps;

        var leftContact = new AtlasFootContactState(
            worldState.LeftLowerLeg.TransformPoint(Vec3.Zero),
            AtlasMechRig.ComputeFootSoleCenter(worldState.LeftFoot),
            lSoleMinY,
            leftGroundY,
            lClear,
            lGrounded,
            JustTouchedDown: !prevLeftGrounded && lGrounded,
            VerticalVelocityMps: leftVertVelMps,
            FootYawDeg: leftTarget.FootYawDeg);

        var rightContact = new AtlasFootContactState(
            worldState.RightLowerLeg.TransformPoint(Vec3.Zero),
            AtlasMechRig.ComputeFootSoleCenter(worldState.RightFoot),
            rSoleMinY,
            rightGroundY,
            rClear,
            rGrounded,
            JustTouchedDown: !prevRightGrounded && rGrounded,
            VerticalVelocityMps: rightVertVelMps,
            FootYawDeg: rightTarget.FootYawDeg);

        return new AtlasIkSolveResult(solvedPose, worldState, leftContact, rightContact);
    }

    private static double ClampPelvisYForReach(double currentPelvisY, Vec3 pelvisXZ, Vec3 hipOffsetW, Vec3 ankleW)
    {
        double hipX = pelvisXZ.X + hipOffsetW.X;
        double hipZ = pelvisXZ.Z + hipOffsetW.Z;
        double dx = ankleW.X - hipX;
        double dz = ankleW.Z - hipZ;
        double horizSq = dx * dx + dz * dz;
        double maxDropSq = System.Math.Max(1.0, MaxReachMeters * MaxReachMeters - horizSq);
        double maxVertDrop = System.Math.Sqrt(maxDropSq);
        double maxAllowedPelvisY = ankleW.Y + maxVertDrop - hipOffsetW.Y;
        return System.Math.Min(currentPelvisY, maxAllowedPelvisY);
    }

    private static (double HipPitch, double HipYaw, double HipRoll, double KneePitch, double AnklePitch, double AnkleYaw, double AnkleRoll) SolveLegAngles(
        bool isLeft,
        Vec3 pelvisWorldPos,
        Mat4 pelvisRot,
        double pelvisYawDeg,
        Vec3 ankleWorldPos,
        AtlasFootTarget footTarget)
    {
        // Transform target ankle position into hip-ball local space (Pelvis R^T * delta - HipBallOffset)
        Vec3 deltaW = ankleWorldPos - pelvisWorldPos;
        Vec3 inPelvis = InverseRotate(pelvisRot, deltaW);
        Vec3 hipBallLocal = isLeft ? AtlasMechRig.PelvisToLeftHipBall : AtlasMechRig.PelvisToRightHipBall;
        Vec3 t = inPelvis - hipBallLocal;

        double ux = isLeft ? AtlasUpperLegBuilder.FemurLateralOffset : -AtlasUpperLegBuilder.FemurLateralOffset;
        const double l1 = AtlasUpperLegBuilder.HipToKneeDropY;
        double l2 = LowerLegLength;
        Vec3 v = -AtlasMechRig.LowerLegAnkleToKnee; // (0, -3.35, -0.02)

        double d = t.Length;
        if (d < MinReachMeters && d > 1e-6)
        {
            t = t * (MinReachMeters / d);
            d = MinReachMeters;
        }
        else if (d > MaxReachMeters)
        {
            t = t * (MaxReachMeters / d);
            d = MaxReachMeters;
        }

        // Law of cosines in leg Y-Z plane after accounting for constant lateral femur offset u_x
        double minAngRad = (MinKneePitchDeg * System.Math.PI / 180.0) + KneeZeroBiasRad;
        double maxAngRad = (MaxKneePitchDeg * System.Math.PI / 180.0) + KneeZeroBiasRad;
        double cosMin = System.Math.Cos(maxAngRad);
        double cosMax = System.Math.Cos(minAngRad);

        double rawCos = (d * d - ux * ux - l1 * l1 - l2 * l2) / (2.0 * l1 * l2);
        double clampedCos = System.Math.Clamp(rawCos, cosMin, cosMax);
        double kneeRad = System.Math.Acos(clampedCos) - KneeZeroBiasRad;
        double kneeDeg = kneeRad * 180.0 / System.Math.PI;

        double cK = System.Math.Cos(kneeRad);
        double sK = System.Math.Sin(kneeRad);
        double py = -l1 + v.Y * cK - v.Z * sK;
        double pz =       v.Y * sK + v.Z * cK;

        double legYawDeg = System.Math.Clamp(WrapAngleDeg(footTarget.FootYawDeg - pelvisYawDeg), -42.0, 42.0);
        Vec3 tRot = Mat4.RotationY(-legYawDeg).TransformDirection(t);

        double rYZ = System.Math.Sqrt(py * py + pz * pz);
        double qz = System.Math.Clamp(tRot.Z, -0.992 * rYZ, 0.992 * rYZ);
        double qy = -System.Math.Sqrt(System.Math.Max(1e-9, rYZ * rYZ - qz * qz));

        double alphaRad = WrapAngleRad(System.Math.Atan2(qz, qy) - System.Math.Atan2(pz, py));
        double gammaRad = WrapAngleRad(System.Math.Atan2(tRot.Y, tRot.X) - System.Math.Atan2(qy, ux));

        const double radToDeg = 180.0 / System.Math.PI;
        Mat4 hipMat = Mat4.RotationY(legYawDeg)
                    * Mat4.RotationZ(gammaRad * radToDeg)
                    * Mat4.RotationX(alphaRad * radToDeg);
        Vec3 hipEuler = AtlasMechRig.ExtractEulerDegZYX(hipMat);

        double ankleYawDeg = WrapAngleDeg(footTarget.FootYawDeg - pelvisYawDeg);
        return (hipEuler.X, hipEuler.Y, hipEuler.Z, kneeDeg, footTarget.FootPitchDeg, ankleYawDeg, footTarget.FootRollDeg);
    }

    private static Vec3 InverseRotate(Mat4 r, Vec3 v) => new(
        r.M00 * v.X + r.M10 * v.Y + r.M20 * v.Z,
        r.M01 * v.X + r.M11 * v.Y + r.M21 * v.Z,
        r.M02 * v.X + r.M12 * v.Y + r.M22 * v.Z);

    private static double WrapAngleRad(double rad)
    {
        while (rad >  System.Math.PI) rad -= 2.0 * System.Math.PI;
        while (rad < -System.Math.PI) rad += 2.0 * System.Math.PI;
        return rad;
    }

    private static double WrapAngleDeg(double deg)
    {
        while (deg >  180.0) deg -= 360.0;
        while (deg < -180.0) deg += 360.0;
        return deg;
    }
}

/// <summary>
/// Footstep-locked bipedal walk and dynamic combat stance sequencer for the 100-ton AS7-D Atlas.
/// Guarantees zero sliding on stance feet and drives natural 100-ton double-support CoM weight shifts,
/// heel-first slams, crouch transitions, and upper-body counter-rotation.
/// </summary>
public sealed class AtlasGaitController
{
    private readonly IReadOnlyList<AtlasFootstepPlan> _steps;
    private readonly AtlasFootTarget _leftInitial;
    private readonly AtlasFootTarget _rightInitial;

    public AtlasGaitController(
        AtlasFootTarget leftInitial,
        AtlasFootTarget rightInitial,
        IReadOnlyList<AtlasFootstepPlan> steps)
    {
        _leftInitial = leftInitial;
        _rightInitial = rightInitial;
        _steps = steps;
    }

    /// <summary>Evaluates foot targets, CoM-shifted pelvis position, and counter-swinging upper-body pose at time <paramref name="t"/>.</summary>
    public AtlasGaitFrameState Evaluate(
        double t,
        double combatCrouchBlend01 = 0.0,
        AtlasSuspensionDynamics? suspension = null,
        AtlasMechPose? combatPoseOverlay = null)
    {
        AtlasFootTarget curL = _leftInitial;
        AtlasFootTarget curR = _rightInitial;

        bool activeStepFound = false;
        bool activeIsLeft = false;
        double activeU = 0.0;
        AtlasFootstepPlan activePlan = default;
        AtlasFootTarget swingOrigin = default;

        for (int i = 0; i < _steps.Count; i++)
        {
            var st = _steps[i];
            double endT = st.StepStartTime + st.StepDuration;
            if (t >= endT)
            {
                var finished = new AtlasFootTarget(st.TargetX, st.TargetZ, 0.0, st.TargetYawDeg, 0.0, 0.0);
                if (st.IsLeft) curL = finished;
                else curR = finished;
            }
            else if (t >= st.StepStartTime)
            {
                activeStepFound = true;
                activeIsLeft = st.IsLeft;
                activePlan = st;
                activeU = System.Math.Clamp((t - st.StepStartTime) / System.Math.Max(1e-4, st.StepDuration), 0.0, 1.0);
                swingOrigin = st.IsLeft ? curL : curR;
                break;
            }
            else
            {
                break;
            }
        }

        double leftVelY = 0.0;
        double rightVelY = 0.0;
        double weightOnLeft = 0.5;
        double weightOnRight = 0.5;
        double swingPulse = 0.0; // signed: + = left swinging forward, - = right swinging forward

        if (activeStepFound)
        {
            var (swungTarget, velY) = EvaluateSwingTrajectory(swingOrigin, activePlan, activeU);
            if (activeIsLeft)
            {
                curL = swungTarget;
                leftVelY = velY;
            }
            else
            {
                curR = swungTarget;
                rightVelY = velY;
            }

            // Commit 100-ton weight laterally onto the planted anchor foot during 0.00..0.88!
            double transferIn  = SmoothStep(0.00, 0.22, activeU);
            double transferOut = SmoothStep(0.84, 1.00, activeU);
            double singleSupport = System.Math.Clamp(transferIn * (1.0 - transferOut), 0.0, 1.0);
            if (activeIsLeft)
            {
                weightOnRight = 0.5 + 0.5 * singleSupport;
                weightOnLeft  = 1.0 - weightOnRight;
                swingPulse = System.Math.Sin(activeU * System.Math.PI);
            }
            else
            {
                weightOnLeft  = 0.5 + 0.5 * singleSupport;
                weightOnRight = 1.0 - weightOnLeft;
                swingPulse = -System.Math.Sin(activeU * System.Math.PI);
            }
        }

        // Static CoM pelvis X over loaded foot + mid-stride Z tracking between ankles
        double crouch = System.Math.Clamp(combatCrouchBlend01, 0.0, 1.0);
        double pelvisX = AtlasChassisMassModel.ComputeStaticComShiftX(curL.WorldX, curR.WorldX, weightOnLeft, weightOnRight);
        double pelvisZ = 0.5 * (curL.WorldZ + curR.WorldZ);

        // Combat crouch lowers pelvis deeply (~ -0.82 m) so wide splayed stance settles forcefully!
        double strideWidthDrop = activeStepFound ? 0.34 * System.Math.Sin(activeU * System.Math.PI) : 0.0;
        double crouchDrop = crouch * 0.82;
        double dynDrop = suspension?.PelvisDropY ?? 0.0;
        double pelvisY = AtlasMechRig.NeutralPelvisHeightY - 0.34 - strideWidthDrop - crouchDrop + dynDrop;

        // Heavy inertial pelvis/torso counter-rotation & dynamic combat overlay
        double walkPelvisYaw   = -swingPulse * 6.5;
        double walkPelvisRoll  = (weightOnRight - weightOnLeft) * 4.5;
        double walkTorsoYaw    =  swingPulse * 8.5;
        double walkTorsoPitch  = 3.5 + System.Math.Abs(swingPulse) * 2.5;
        double walkArmSwingL   = -swingPulse * 14.0;
        double walkArmSwingR   =  swingPulse * 14.0;

        var ov = combatPoseOverlay ?? AtlasMechPose.ConceptArtHero;
        double wC = crouch;
        double suspPitch = suspension?.TorsoPitchLagDeg ?? 0.0;
        double suspRoll  = suspension?.TorsoRollLagDeg  ?? 0.0;

        double pelvisPitch = Lerp(2.5, ov.PelvisPitchDeg, wC);
        double pelvisYaw   = Lerp(walkPelvisYaw, ov.PelvisYawDeg, wC);
        double pelvisRoll  = Lerp(walkPelvisRoll, ov.PelvisRollDeg, wC);

        double torsoPitch = Lerp(walkTorsoPitch, ov.TorsoPitchDeg, wC) + suspPitch;
        double torsoYaw   = Lerp(walkTorsoYaw,   ov.TorsoYawDeg,   wC);
        double torsoRoll  = Lerp(-walkPelvisRoll * 0.45, ov.TorsoRollDeg, wC) + suspRoll;

        double lShPitch = Lerp(walkArmSwingL + 4.0, ov.LeftShoulderPitchDeg, wC);
        double lShRoll  = Lerp(12.0, ov.LeftShoulderRollDeg, wC);
        double lElb     = Lerp(48.0 - swingPulse * 6.0, ov.LeftElbowPitchDeg, wC);

        double rShPitch = Lerp(walkArmSwingR + 4.0, ov.RightShoulderPitchDeg, wC);
        double rShRoll  = Lerp(-12.0, ov.RightShoulderRollDeg, wC);
        double rElb     = Lerp(48.0 + swingPulse * 6.0, ov.RightElbowPitchDeg, wC);

        return new AtlasGaitFrameState(
            curL, curR,
            pelvisX, pelvisY, pelvisZ,
            pelvisPitch, pelvisYaw, pelvisRoll,
            torsoPitch, torsoYaw, torsoRoll,
            lShPitch, lShRoll, lElb,
            rShPitch, rShRoll, rElb,
            InCombatStance: wC > 0.5 && !activeStepFound,
            LeftFootVelY: leftVelY,
            RightFootVelY: rightVelY);
    }

    private static (AtlasFootTarget Target, double VertVelMps) EvaluateSwingTrajectory(
        AtlasFootTarget origin,
        AtlasFootstepPlan plan,
        double u)
    {
        // Phase timing inside a single heavy BattleMech step:
        //   0.00..0.22: Double-support weight transfer onto stance foot (foot remains locked on concrete!)
        //   0.22..0.36: Toe-off peel & lift
        //   0.36..0.84: Hydraulic knee drive swing across stride
        //   0.84..1.00: Decisive heel-first downward slam onto ground at u = 0.96
        if (u <= 0.22)
        {
            double peel = SmoothStep(0.14, 0.22, u);
            return (origin with { ClearanceY = 0.0, FootPitchDeg = peel * 5.0 }, 0.0);
        }

        double swingU = System.Math.Clamp((u - 0.22) / (0.96 - 0.22), 0.0, 1.0);
        if (u >= 0.96)
        {
            // Settled firmly on concrete through the tail 4% while suspension absorbs impact!
            return (new AtlasFootTarget(plan.TargetX, plan.TargetZ, 0.0, plan.TargetYawDeg, 0.0, 0.0), 0.0);
        }

        double horizU = SmootherStep(0.0, 1.0, swingU);
        double wx = origin.WorldX + (plan.TargetX - origin.WorldX) * horizU;
        double wz = origin.WorldZ + (plan.TargetZ - origin.WorldZ) * horizU;
        double yaw = origin.FootYawDeg + WrapAngleDeg(plan.TargetYawDeg - origin.FootYawDeg) * horizU;

        // Asymmetric heavy vertical curve: deliberate rise, slight apex hang, authoritative downward slam
        double liftProfile = swingU < 0.45
            ? System.Math.Sin((swingU / 0.45) * (System.Math.PI * 0.5))
            : System.Math.Pow(System.Math.Cos(((swingU - 0.45) / 0.55) * (System.Math.PI * 0.5)), 0.85);
        double clearance = System.Math.Max(0.0, plan.LiftHeightMeters * liftProfile);

        // Foot pitch: +14 deg toes-down pushoff -> flat -> -10 deg heel-first slam -> 0 deg flat plant
        double pitchDeg = swingU < 0.22
            ? 5.0 + 9.0 * SmoothStep(0.0, 0.22, swingU)
            : swingU < 0.72
                ? 14.0 - 24.0 * SmoothStep(0.22, 0.72, swingU)
                : -10.0 * (1.0 - SmoothStep(0.72, 0.98, swingU));

        double durSwing = plan.StepDuration * (0.96 - 0.22);
        double vApprox = durSwing > 1e-4 && swingU >= 0.45
            ? -(plan.LiftHeightMeters * 1.4 / durSwing)
            : (durSwing > 1e-4 ? plan.LiftHeightMeters / durSwing : 0.0);

        return (new AtlasFootTarget(wx, wz, clearance, yaw, pitchDeg, 0.0), vApprox);
    }

    private static double Lerp(double a, double b, double u) => a + (b - a) * u;

    private static double SmoothStep(double e0, double e1, double x)
    {
        double t = System.Math.Clamp((x - e0) / System.Math.Max(1e-6, e1 - e0), 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }

    private static double SmootherStep(double e0, double e1, double x)
    {
        double t = System.Math.Clamp((x - e0) / System.Math.Max(1e-6, e1 - e0), 0.0, 1.0);
        return t * t * t * (t * (t * 6.0 - 15.0) + 10.0);
    }

    private static double WrapAngleDeg(double deg)
    {
        while (deg >  180.0) deg -= 360.0;
        while (deg < -180.0) deg += 360.0;
        return deg;
    }
}
