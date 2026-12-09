using Tdcad.Core.Export;
using Tdcad.Core.Math;

namespace Tdcad.App.Rendering;

public enum ViewPreset
{
    Top,
    Bottom,
    Front,
    Back,
    Right,
    Left,
    IsoNE,
    IsoNW,
    IsoSE,
    IsoSW,
    Free
}

public enum DisplayMode
{
    ShadedEdges,
    Textured,
    Wireframe,
    CutawayXRay,
    CoolRender
}

public enum CoolRenderStyle
{
    SpaceStudio,
    GroundOutdoor,
    HangarBay,
    Blueprint,
    ClayModel
}

public sealed class ViewportCamera
{
    public ViewPreset Preset { get; private set; } = ViewPreset.Free;
    public DisplayMode DisplayMode { get; set; } = DisplayMode.ShadedEdges;
    public CoolRenderStyle CoolStyle { get; set; } = CoolRenderStyle.SpaceStudio;
    public bool IsPerspective { get; set; } = false;

    public Vec3 Target { get; set; } = Vec3.Zero;
    public double Distance { get; set; } = 16.0;
    public double YawDeg { get; set; } = 38.0;
    public double PitchDeg { get; set; } = 26.0;
    public double FovDeg { get; set; } = 42.0;

    public bool CanOrbit => Preset == ViewPreset.Free;

    public void SetPreset(ViewPreset preset)
    {
        Preset = preset;
        switch (preset)
        {
            case ViewPreset.Top:
                YawDeg = 0; PitchDeg = 89.9; IsPerspective = false;
                break;
            case ViewPreset.Bottom:
                YawDeg = 0; PitchDeg = -89.9; IsPerspective = false;
                break;
            case ViewPreset.Front:
                YawDeg = 0; PitchDeg = 0; IsPerspective = false;
                break;
            case ViewPreset.Back:
                YawDeg = 180; PitchDeg = 0; IsPerspective = false;
                break;
            case ViewPreset.Right:
                YawDeg = 90; PitchDeg = 0; IsPerspective = false;
                break;
            case ViewPreset.Left:
                YawDeg = -90; PitchDeg = 0; IsPerspective = false;
                break;
            case ViewPreset.IsoNE:
                YawDeg = 45; PitchDeg = 35.264; IsPerspective = false;
                break;
            case ViewPreset.IsoNW:
                YawDeg = -45; PitchDeg = 35.264; IsPerspective = false;
                break;
            case ViewPreset.IsoSE:
                YawDeg = 135; PitchDeg = 35.264; IsPerspective = false;
                break;
            case ViewPreset.IsoSW:
                YawDeg = -135; PitchDeg = 35.264; IsPerspective = false;
                break;
            case ViewPreset.Free:
                // Keep current yaw/pitch so switching to Free is seamless!
                if (System.Math.Abs(PitchDeg) > 85) PitchDeg = 28;
                IsPerspective = true;
                break;
        }
    }

    public void GetCameraVectors(out Vec3 eye, out Vec3 forward, out Vec3 right, out Vec3 up)
    {
        double yaw = YawDeg * System.Math.PI / 180.0;
        double pitch = System.Math.Clamp(PitchDeg, -89.95, 89.95) * System.Math.PI / 180.0;

        double cp = System.Math.Cos(pitch);
        double sp = System.Math.Sin(pitch);
        double cy = System.Math.Cos(yaw);
        double sy = System.Math.Sin(yaw);

        // Eye sits at offset from Target along spherical direction (+Z at yaw=0, pitch=0)
        Vec3 offsetDir = new(cp * sy, sp, cp * cy);
        eye = Target + offsetDir * Distance;
        forward = (-offsetDir).Normalized();

        Vec3 worldUp = System.Math.Abs(PitchDeg) > 89.0
            ? (PitchDeg > 0 ? -Vec3.UnitZ : Vec3.UnitZ)
            : Vec3.UnitY;

        right = Vec3.Cross(forward, worldUp).Normalized();
        if (right.LengthSquared < 1e-8) right = Vec3.UnitX;
        up = Vec3.Cross(right, forward).Normalized();
    }

    public Mat4 GetViewMatrix()
    {
        GetCameraVectors(out var eye, out _, out _, out var up);
        return Mat4.LookAt(eye, Target, up);
    }

    public double OrthoHalfHeight => System.Math.Max(0.2, Distance * 0.45);

    public Mat4 GetProjectionMatrix(double aspect)
    {
        aspect = System.Math.Max(0.1, aspect);
        double zNear = IsPerspective ? System.Math.Max(0.05, Distance * 0.004) : -Distance * 12.0;
        double zFar = System.Math.Max(400.0, Distance * 30.0);

        if (IsPerspective)
            return Mat4.Perspective(FovDeg, aspect, zNear, zFar);

        double hh = OrthoHalfHeight;
        double hw = hh * aspect;
        return Mat4.Orthographic(-hw, hw, -hh, hh, zNear, zFar);
    }

    /// <summary>
    /// Pans the model within the viewport without shifting the viewing angle.
    /// dxPixels/dyPixels are mouse deltas in screen coordinates.
    /// </summary>
    public void PanPixels(double dxPixels, double dyPixels, double viewportWidth, double viewportHeight)
    {
        if (viewportHeight < 1) return;
        GetCameraVectors(out _, out _, out var right, out var up);
        double worldHeight = IsPerspective
            ? 2.0 * Distance * System.Math.Tan(FovDeg * System.Math.PI / 360.0)
            : OrthoHalfHeight * 2.0;
        double unitsPerPixel = worldHeight / viewportHeight;
        Target += (-right * dxPixels + up * dyPixels) * unitsPerPixel;
    }

    /// <summary>
    /// Zooms in or out without shifting the viewing angle.
    /// </summary>
    public void ZoomByWheel(double wheelDelta)
    {
        double factor = wheelDelta > 0 ? 0.87 : 1.15;
        Distance = System.Math.Clamp(Distance * factor, 0.35, 600.0);
    }

    /// <summary>
    /// Orbits only when the viewport is in Free mode.
    /// </summary>
    public void OrbitPixels(double dxPixels, double dyPixels)
    {
        if (!CanOrbit) return;
        YawDeg -= dxPixels * 0.42;
        PitchDeg = System.Math.Clamp(PitchDeg + dyPixels * 0.42, -89.0, 89.0);
    }

    public void FrameBounds(BBox bounds)
    {
        if (!bounds.IsValid)
        {
            Target = Vec3.Zero;
            Distance = 14.0;
            return;
        }
        Target = bounds.Center;
        double r = System.Math.Max(1.0, bounds.Radius);
        Distance = r * 2.7;
    }

    public Ray ScreenPointToRay(double x, double y, double width, double height)
    {
        double ndcX = (2.0 * x / System.Math.Max(1.0, width)) - 1.0;
        double ndcY = 1.0 - (2.0 * y / System.Math.Max(1.0, height));
        double aspect = width / System.Math.Max(1.0, height);
        GetCameraVectors(out var eye, out var forward, out var right, out var up);

        if (IsPerspective)
        {
            double tanHalf = System.Math.Tan(FovDeg * System.Math.PI / 360.0);
            Vec3 dir = (forward + right * (ndcX * aspect * tanHalf) + up * (ndcY * tanHalf)).Normalized();
            return new Ray(eye, dir);
        }
        else
        {
            double hh = OrthoHalfHeight;
            double hw = hh * aspect;
            Vec3 origin = eye + right * (ndcX * hw) + up * (ndcY * hh);
            return new Ray(origin, forward);
        }
    }

    /// <summary>
    /// Returns world-aligned cardinal axes matching this viewport's Right, Up, and Depth-toward-viewer directions
    /// for intuitive MLCad-style keyboard nudging.
    /// </summary>
    public (Vec3 RightAxis, Vec3 UpAxis, Vec3 DepthAxis) GetCardinalNudgeAxes()
    {
        GetCameraVectors(out _, out var forward, out var right, out var up);
        Vec3 r = SnapToCardinal(right);
        Vec3 u = SnapToCardinal(up);
        // Ensure u is orthogonal to r
        if (System.Math.Abs(Vec3.Dot(r, u)) > 0.5)
            u = SnapToCardinal(up - r * Vec3.Dot(up, r));
        Vec3 d = SnapToCardinal(-forward);
        if (System.Math.Abs(Vec3.Dot(d, r)) > 0.5 || System.Math.Abs(Vec3.Dot(d, u)) > 0.5)
            d = Vec3.Cross(r, u).Normalized();
        return (r, u, d);
    }

    private static Vec3 SnapToCardinal(Vec3 v)
    {
        double ax = System.Math.Abs(v.X), ay = System.Math.Abs(v.Y), az = System.Math.Abs(v.Z);
        if (ax >= ay && ax >= az) return v.X >= 0 ? Vec3.UnitX : -Vec3.UnitX;
        if (ay >= ax && ay >= az) return v.Y >= 0 ? Vec3.UnitY : -Vec3.UnitY;
        return v.Z >= 0 ? Vec3.UnitZ : -Vec3.UnitZ;
    }

    public CameraExportInfo ToExportInfo()
    {
        GetCameraVectors(out var eye, out _, out _, out var up);
        return new CameraExportInfo(eye, Target, up, FovDeg, !IsPerspective);
    }
}
