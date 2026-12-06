using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Tdcad.Core.Math;
using Tdcad.Core.Modes;

namespace Tdcad.App.Dialogs;

public partial class MechChassisDialog : Window
{
    private bool _suppress;
    private readonly DispatcherTimer _walkTimer;
    private bool _isPlaying;

    public MechBuildResult? Result { get; private set; }

    public MechChassisDialog(IEnumerable<string> availableMaterials)
    {
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height * 0.90;
        MaxWidth = SystemParameters.WorkArea.Width * 0.95;

        _walkTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        _walkTimer.Tick += (_, _) =>
        {
            double next = (StridePhaseSlider.Value + 6.0) % 360.0;
            StridePhaseSlider.Value = next;
        };
        Closed += (_, _) => _walkTimer.Stop();

        _suppress = true;
        LegConfigCombo.ItemsSource = Enum.GetValues<MechLegConfig>();
        var mats = availableMaterials.ToList();
        if (mats.Count == 0) mats.AddRange(["hull_gray", "hull_dark", "armor_white", "accent_orange", "glass_cyan"]);
        ArmorMatCombo.ItemsSource = mats;
        FrameMatCombo.ItemsSource = mats;
        AccentMatCombo.ItemsSource = mats;
        _suppress = false;

        ApplySpec(MechChassisSpec.FromArchetype(MechArchetype.HeavyOmniMech));
    }

    private void ApplySpec(MechChassisSpec s)
    {
        _suppress = true;
        LegConfigCombo.SelectedItem = s.LegConfig;
        SpiderLegsSlider.Value = s.SpiderLegCount;
        SpiderLegsSlider.IsEnabled = s.LegConfig == MechLegConfig.SpiderMultiLeg;
        PelvisSlider.Value = s.PelvisHeight;
        StanceSlider.Value = s.StanceRadius;
        TorsoWSlider.Value = s.TorsoWidth;
        TorsoDSlider.Value = s.TorsoDepth;
        TorsoHSlider.Value = s.TorsoHeight;
        StridePhaseSlider.Value = s.StridePhaseDeg;
        StrideAmpSlider.Value = s.StrideAmplitude;
        TwistSlider.Value = s.TorsoTwistDeg;
        PitchSlider.Value = s.TorsoPitchDeg;
        ArmsCb.IsChecked = s.IncludeArms;
        HydraulicsCb.IsChecked = s.IncludeHydraulics;
        ShroudsCb.IsChecked = s.IncludeArmorShrouds;
        SubmodelCb.IsChecked = s.PackageAsSubmodel;

        SelectMat(ArmorMatCombo, s.ArmorMaterial);
        SelectMat(FrameMatCombo, s.FrameMaterial);
        SelectMat(AccentMatCombo, s.AccentMaterial);
        _suppress = false;
        RefreshPreview();
    }

    private static void SelectMat(ComboBox cb, string preferred)
    {
        if (cb.ItemsSource is IEnumerable<string> list)
        {
            var match = list.FirstOrDefault(m => string.Equals(m, preferred, StringComparison.OrdinalIgnoreCase));
            cb.SelectedItem = match ?? list.FirstOrDefault();
        }
    }

    private MechChassisSpec ReadSpec()
    {
        var legCfg = LegConfigCombo.SelectedItem is MechLegConfig lc ? lc : MechLegConfig.DigitigradeBiped;
        return new MechChassisSpec
        {
            Name = $"mech_{legCfg.ToString().ToLowerInvariant()}",
            LegConfig = legCfg,
            SpiderLegCount = (int)System.Math.Round(SpiderLegsSlider.Value),
            PelvisHeight = PelvisSlider.Value,
            StanceRadius = StanceSlider.Value,
            TorsoWidth = TorsoWSlider.Value,
            TorsoDepth = TorsoDSlider.Value,
            TorsoHeight = TorsoHSlider.Value,
            TotalHeight = PelvisSlider.Value + TorsoHSlider.Value + 2.2,
            StridePhaseDeg = StridePhaseSlider.Value,
            StrideAmplitude = StrideAmpSlider.Value,
            TorsoTwistDeg = TwistSlider.Value,
            TorsoPitchDeg = PitchSlider.Value,
            IncludeArms = ArmsCb.IsChecked == true,
            IncludeHydraulics = HydraulicsCb.IsChecked == true,
            IncludeArmorShrouds = ShroudsCb.IsChecked == true,
            PackageAsSubmodel = SubmodelCb.IsChecked == true,
            ArmorMaterial = ArmorMatCombo.SelectedItem?.ToString() ?? "hull_gray",
            FrameMaterial = FrameMatCombo.SelectedItem?.ToString() ?? "hull_dark",
            AccentMaterial = AccentMatCombo.SelectedItem?.ToString() ?? "accent_orange"
        };
    }

    private void PresetOmni_Click(object sender, RoutedEventArgs e) => ApplySpec(MechChassisSpec.FromArchetype(MechArchetype.HeavyOmniMech));
    private void PresetAssault_Click(object sender, RoutedEventArgs e) => ApplySpec(MechChassisSpec.FromArchetype(MechArchetype.AssaultHumanoid));
    private void PresetQuad_Click(object sender, RoutedEventArgs e) => ApplySpec(MechChassisSpec.FromArchetype(MechArchetype.QuadBattleMech));
    private void PresetSpider_Click(object sender, RoutedEventArgs e) => ApplySpec(MechChassisSpec.FromArchetype(MechArchetype.ArachnidSpider));
    private void PresetTripod_Click(object sender, RoutedEventArgs e) => ApplySpec(MechChassisSpec.FromArchetype(MechArchetype.SuperheavyTripod));

    private void PresetLoader_Click(object sender, RoutedEventArgs e)
    {
        var s = MechChassisSpec.FromArchetype(MechArchetype.AssaultHumanoid);
        s.Name = "mech_industrial_loader";
        s.LegConfig = MechLegConfig.IndustrialLoader;
        s.PelvisHeight = 3.8;
        s.StanceRadius = 1.6;
        s.TorsoWidth = 2.6;
        s.TorsoDepth = 2.5;
        s.TorsoHeight = 2.4;
        s.ArmorMaterial = "accent_orange";
        s.FrameMaterial = "hull_dark";
        ApplySpec(s);
    }

    private void LegConfig_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_suppress) return;
        var legCfg = LegConfigCombo.SelectedItem is MechLegConfig lc ? lc : MechLegConfig.DigitigradeBiped;
        SpiderLegsSlider.IsEnabled = legCfg == MechLegConfig.SpiderMultiLeg;
        RefreshPreview();
    }

    private void PlayWalk_Click(object sender, RoutedEventArgs e)
    {
        _isPlaying = !_isPlaying;
        if (_isPlaying)
        {
            if (StrideAmpSlider.Value < 0.25) StrideAmpSlider.Value = 0.90;
            PlayWalkBtn.Content = "⏸ Pause";
            _walkTimer.Start();
        }
        else
        {
            PlayWalkBtn.Content = "▶ Play Walk";
            _walkTimer.Stop();
        }
    }

    private void ResetPose_Click(object sender, RoutedEventArgs e)
    {
        _isPlaying = false;
        PlayWalkBtn.Content = "▶ Play Walk";
        _walkTimer.Stop();
        _suppress = true;
        StridePhaseSlider.Value = 0;
        StrideAmpSlider.Value = 0;
        TwistSlider.Value = 0;
        PitchSlider.Value = 0;
        _suppress = false;
        RefreshPreview();
    }

    private void AnyParam_Changed(object sender, EventArgs e)
    {
        if (_suppress || !IsLoaded) return;
        RefreshPreview();
    }

    private void PreviewCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => RefreshPreview();

    private void RefreshPreview()
    {
        if (!IsLoaded) return;
        var spec = ReadSpec();

        SpiderLegsVal.Text = spec.SpiderLegCount.ToString();
        PelvisVal.Text = $"{spec.PelvisHeight:0.0}m";
        StanceVal.Text = $"{spec.StanceRadius:0.0}m";
        TorsoWVal.Text = $"{spec.TorsoWidth:0.0}m";
        TorsoDVal.Text = $"{spec.TorsoDepth:0.0}m";
        TorsoHVal.Text = $"{spec.TorsoHeight:0.0}m";
        StridePhaseVal.Text = $"{spec.StridePhaseDeg:0}°";
        StrideAmpVal.Text = $"{spec.StrideAmplitude:0.00}m";
        TwistVal.Text = $"{spec.TorsoTwistDeg:+0;-0;0}°";
        PitchVal.Text = $"{spec.TorsoPitchDeg:+0;-0;0}°";

        var built = MechChassisBuilder.Build(spec);
        bool stable = built.Stability.IsStaticallyStable;
        SummaryText.Foreground = stable
            ? new SolidColorBrush(Color.FromRgb(74, 222, 128))
            : new SolidColorBrush(Color.FromRgb(251, 146, 60));
        SummaryText.Text = $"{built.GeometryElements.Count} parts | {built.MountPoints.Count} mounts | {built.Stability.Summary}";

        DrawSideProfile(spec, built);
        DrawTopFootprint(spec, built);
    }

    private void DrawSideProfile(MechChassisSpec spec, MechBuildResult built)
    {
        SideCanvas.Children.Clear();
        double w = SideCanvas.ActualWidth;
        double h = SideCanvas.ActualHeight;
        if (w < 40 || h < 40) return;

        // World bounds: Z in [-maxZ, +maxZ], Y in [-0.6, maxY]
        double maxY = System.Math.Max(10.5, spec.PelvisHeight + spec.TorsoHeight + 3.4);
        double maxZ = System.Math.Max(5.5, spec.StanceRadius + spec.TorsoDepth * 0.7 + 2.0);
        double scale = System.Math.Min((w - 48) / (maxZ * 2.0), (h - 46) / (maxY + 1.0));
        double cx = w * 0.5;
        double groundPy = h - 22;

        Point ToPx(double z, double y) => new(cx + z * scale, groundPy - y * scale);

        // Ground line Y=0
        SideCanvas.Children.Add(new Line
        {
            X1 = 12, Y1 = groundPy, X2 = w - 12, Y2 = groundPy,
            Stroke = new SolidColorBrush(Color.FromRgb(245, 158, 11)),
            StrokeThickness = 1.4,
            StrokeDashArray = [5, 3]
        });

        // Torso & Pelvis silhouette
        double pelvisY = spec.PelvisHeight;
        double torsoY = pelvisY + 0.75 + spec.TorsoHeight * 0.5;
        var pelvisPt = ToPx(0, pelvisY);
        var torsoRect = new Rectangle
        {
            Width = System.Math.Max(10, spec.TorsoDepth * scale),
            Height = System.Math.Max(10, spec.TorsoHeight * scale),
            Fill = new SolidColorBrush(Color.FromArgb(60, 56, 189, 248)),
            Stroke = new SolidColorBrush(Color.FromRgb(125, 211, 252)),
            StrokeThickness = 1.6,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new RotateTransform(spec.TorsoPitchDeg)
        };
        var tCenter = ToPx(0, torsoY);
        Canvas.SetLeft(torsoRect, tCenter.X - torsoRect.Width * 0.5);
        Canvas.SetTop(torsoRect, tCenter.Y - torsoRect.Height * 0.5);
        SideCanvas.Children.Add(torsoRect);

        // Cockpit brow cue facing right (+Z)
        var headDot = ToPx(spec.TorsoDepth * 0.45, torsoY + spec.TorsoHeight * 0.25);
        var headEl = new Ellipse { Width = 9, Height = 9, Fill = new SolidColorBrush(Color.FromRgb(56, 189, 248)) };
        Canvas.SetLeft(headEl, headDot.X - 4.5);
        Canvas.SetTop(headEl, headDot.Y - 4.5);
        SideCanvas.Children.Add(headEl);

        // IK Legs (far legs dimmer, near legs bright)
        for (int i = 0; i < built.LegSkeletons.Count; i++)
        {
            var leg = built.LegSkeletons[i];
            bool nearSide = leg.Hip.X >= 0;
            byte alpha = nearSide ? (byte)245 : (byte)120;
            var boneBrush = new SolidColorBrush(Color.FromArgb(alpha, 56, 189, 248));
            var jointBrush = new SolidColorBrush(Color.FromArgb(alpha, 224, 242, 254));
            var pistonBrush = new SolidColorBrush(Color.FromArgb(alpha, 251, 191, 36));

            Point pHip = ToPx(leg.Hip.Z, leg.Hip.Y);
            Point pKnee = ToPx(leg.Knee.Z, leg.Knee.Y);
            Point pAnkle = ToPx(leg.Ankle.Z, leg.Ankle.Y);
            Point pFoot = ToPx(leg.Foot.Z, leg.Foot.Y);

            void Seg(Point a, Point b, Brush br, double thick) =>
                SideCanvas.Children.Add(new Line { X1 = a.X, Y1 = a.Y, X2 = b.X, Y2 = b.Y, Stroke = br, StrokeThickness = thick, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });

            Seg(pelvisPt, pHip, boneBrush, 2.0);
            Seg(pHip, pKnee, boneBrush, nearSide ? 4.0 : 2.6);
            Seg(pKnee, pAnkle, boneBrush, nearSide ? 3.5 : 2.3);
            Seg(pAnkle, pFoot, boneBrush, nearSide ? 3.0 : 2.0);

            if (leg.PistonStart.HasValue && leg.PistonEnd.HasValue)
            {
                Point ps = ToPx(leg.PistonStart.Value.Z, leg.PistonStart.Value.Y);
                Point pe = ToPx(leg.PistonEnd.Value.Z, leg.PistonEnd.Value.Y);
                Seg(ps, pe, pistonBrush, nearSide ? 2.2 : 1.4);
            }

            foreach (var jt in new[] { pHip, pKnee, pAnkle })
            {
                var dot = new Ellipse { Width = 6, Height = 6, Fill = jointBrush };
                Canvas.SetLeft(dot, jt.X - 3);
                Canvas.SetTop(dot, jt.Y - 3);
                SideCanvas.Children.Add(dot);
            }
            // Foot pad bar
            Seg(new Point(pFoot.X - 10, pFoot.Y), new Point(pFoot.X + 12, pFoot.Y), jointBrush, 3.0);
        }

        // Live CG Plumb Line!
        Vec3 cg = built.Stability.CenterOfGravity;
        Point pCg = ToPx(cg.Z, cg.Y);
        Point pCgGnd = ToPx(cg.Z, 0);
        var cgColor = built.Stability.IsStaticallyStable ? Color.FromRgb(74, 222, 128) : Color.FromRgb(248, 113, 113);
        var cgBrush = new SolidColorBrush(cgColor);
        SideCanvas.Children.Add(new Line
        {
            X1 = pCg.X, Y1 = pCg.Y, X2 = pCgGnd.X, Y2 = pCgGnd.Y,
            Stroke = cgBrush, StrokeThickness = 1.6, StrokeDashArray = [3, 2]
        });
        var cgMark = new Ellipse { Width = 10, Height = 10, Fill = cgBrush, Stroke = Brushes.White, StrokeThickness = 1.2 };
        Canvas.SetLeft(cgMark, pCg.X - 5);
        Canvas.SetTop(cgMark, pCg.Y - 5);
        SideCanvas.Children.Add(cgMark);
    }

    private void DrawTopFootprint(MechChassisSpec spec, MechBuildResult built)
    {
        TopCanvas.Children.Clear();
        double w = TopCanvas.ActualWidth;
        double h = TopCanvas.ActualHeight;
        if (w < 40 || h < 40) return;

        double span = System.Math.Max(6.5, spec.StanceRadius * 1.55 + spec.TorsoDepth * 0.65);
        double scale = System.Math.Min((w - 50) / (span * 2.0), (h - 46) / (span * 2.0));
        double cx = w * 0.5;
        double cy = h * 0.54;

        // Top view: X → Right, Z → Up (Forward!)
        Point ToPx(double x, double z) => new(cx + x * scale, cy - z * scale);

        // Subtle axes
        var axisBrush = new SolidColorBrush(Color.FromArgb(55, 148, 163, 184));
        TopCanvas.Children.Add(new Line { X1 = 10, Y1 = cy, X2 = w - 10, Y2 = cy, Stroke = axisBrush, StrokeThickness = 1 });
        TopCanvas.Children.Add(new Line { X1 = cx, Y1 = 22, X2 = cx, Y2 = h - 10, Stroke = axisBrush, StrokeThickness = 1 });

        bool stable = built.Stability.IsStaticallyStable;
        Color stabColor = stable ? Color.FromRgb(74, 222, 128) : Color.FromRgb(248, 113, 113);

        // Support Footprint Convex Hull Polygon!
        if (built.Stability.FootprintPolygonXZ.Count >= 3)
        {
            var poly = new Polygon
            {
                Fill = new SolidColorBrush(Color.FromArgb(48, stabColor.R, stabColor.G, stabColor.B)),
                Stroke = new SolidColorBrush(stabColor),
                StrokeThickness = 1.8
            };
            foreach (var v in built.Stability.FootprintPolygonXZ)
                poly.Points.Add(ToPx(v.X, v.Y));
            TopCanvas.Children.Add(poly);
        }

        // Torso outline rotated by TorsoTwistDeg + Forward Heading Arrow
        var torsoBox = new Rectangle
        {
            Width = System.Math.Max(10, spec.TorsoWidth * scale),
            Height = System.Math.Max(10, spec.TorsoDepth * scale),
            Fill = new SolidColorBrush(Color.FromArgb(45, 56, 189, 248)),
            Stroke = new SolidColorBrush(Color.FromRgb(125, 211, 252)),
            StrokeThickness = 1.4,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new RotateTransform(-spec.TorsoTwistDeg)
        };
        Canvas.SetLeft(torsoBox, cx - torsoBox.Width * 0.5);
        Canvas.SetTop(torsoBox, cy - torsoBox.Height * 0.5);
        TopCanvas.Children.Add(torsoBox);

        double yawRad = spec.TorsoTwistDeg * System.Math.PI / 180.0;
        double fwdLen = spec.TorsoDepth * 0.8 + 0.9;
        Point arrowTip = ToPx(System.Math.Sin(yawRad) * fwdLen, System.Math.Cos(yawRad) * fwdLen);
        TopCanvas.Children.Add(new Line { X1 = cx, Y1 = cy, X2 = arrowTip.X, Y2 = arrowTip.Y, Stroke = new SolidColorBrush(Color.FromRgb(56, 189, 248)), StrokeThickness = 2.0 });

        // Foot pads
        foreach (var leg in built.LegSkeletons)
        {
            Point pf = ToPx(leg.Foot.X, leg.Foot.Z);
            var pad = new Rectangle
            {
                Width = 14, Height = 18,
                Fill = new SolidColorBrush(Color.FromArgb(140, 56, 189, 248)),
                Stroke = Brushes.White,
                StrokeThickness = 1.0,
                RadiusX = 2, RadiusY = 2
            };
            Canvas.SetLeft(pad, pf.X - 7);
            Canvas.SetTop(pad, pf.Y - 9);
            TopCanvas.Children.Add(pad);
        }

        // Projected Center of Gravity Crosshair!
        Point cgPx = ToPx(built.Stability.CenterOfGravity.X, built.Stability.CenterOfGravity.Z);
        var cgBrush = new SolidColorBrush(stabColor);
        TopCanvas.Children.Add(new Line { X1 = cgPx.X - 10, Y1 = cgPx.Y, X2 = cgPx.X + 10, Y2 = cgPx.Y, Stroke = cgBrush, StrokeThickness = 2.0 });
        TopCanvas.Children.Add(new Line { X1 = cgPx.X, Y1 = cgPx.Y - 10, X2 = cgPx.X, Y2 = cgPx.Y + 10, Stroke = cgBrush, StrokeThickness = 2.0 });
        var cgRing = new Ellipse { Width = 14, Height = 14, Stroke = cgBrush, StrokeThickness = 1.8 };
        Canvas.SetLeft(cgRing, cgPx.X - 7);
        Canvas.SetTop(cgRing, cgPx.Y - 7);
        TopCanvas.Children.Add(cgRing);
    }

    private void Insert_Click(object sender, RoutedEventArgs e)
    {
        _walkTimer.Stop();
        Result = MechChassisBuilder.Build(ReadSpec());
        DialogResult = true;
    }
}
