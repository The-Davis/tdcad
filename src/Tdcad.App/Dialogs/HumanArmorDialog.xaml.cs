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

public partial class HumanArmorDialog : Window
{
    private bool _suppress;
    private HumanPosePreset _pose = HumanPosePreset.StandingAPose;
    private readonly DispatcherTimer _animTimer;
    private bool _isPlaying;

    public HumanRigBuildResult? Result { get; private set; }

    public HumanArmorDialog(IEnumerable<string> availableMaterials)
    {
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height * 0.90;
        MaxWidth = SystemParameters.WorkArea.Width * 0.95;

        _animTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        _animTimer.Tick += (_, _) => PhaseSlider.Value = (PhaseSlider.Value + 7.0) % 360.0;
        Closed += (_, _) => _animTimer.Stop();

        _suppress = true;
        ArmorStyleCombo.ItemsSource = Enum.GetValues<ArmorArchetype>();
        ArmorStyleCombo.SelectedItem = ArmorArchetype.TacticalSpaceMarine;

        var mats = availableMaterials.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (mats.Count == 0) mats.AddRange(["armor_white", "hull_gray", "hull_dark", "accent_orange", "glass_cyan"]);
        ArmorMatCombo.ItemsSource = mats;
        AccentMatCombo.ItemsSource = mats;
        VisorMatCombo.ItemsSource = mats;

        SelectMat(ArmorMatCombo, "armor_white");
        SelectMat(AccentMatCombo, "accent_orange");
        SelectMat(VisorMatCombo, "glass_cyan");
        _suppress = false;

        Loaded += (_, _) => RefreshPreview();
    }

    private static void SelectMat(ComboBox cb, string preferred)
    {
        if (cb.ItemsSource is IEnumerable<string> list)
            cb.SelectedItem = list.FirstOrDefault(m => string.Equals(m, preferred, StringComparison.OrdinalIgnoreCase)) ?? list.FirstOrDefault();
    }

    private HumanRigArmorSpec ReadSpec() => new()
    {
        Pose = _pose,
        WalkCyclePhaseDeg = PhaseSlider.Value,
        HeightMeters = HeightSlider.Value,
        ArmorBulk = BulkSlider.Value,
        JointClearanceMargin = MarginSlider.Value / 100.0,
        ArmorStyle = ArmorStyleCombo.SelectedItem is ArmorArchetype a ? a : ArmorArchetype.TacticalSpaceMarine,
        IncludeDummyMannequin = DummyCb.IsChecked == true,
        IncludeBattleArmor = ArmorCb.IsChecked == true,
        IncludeBackpack = PackCb.IsChecked == true,
        IncludeAnatomicalMounts = MountsCb.IsChecked == true,
        ArmorMaterial = ArmorMatCombo.SelectedItem?.ToString() ?? "armor_white",
        AccentMaterial = AccentMatCombo.SelectedItem?.ToString() ?? "accent_orange",
        VisorMaterial = VisorMatCombo.SelectedItem?.ToString() ?? "glass_cyan"
    };

    private void PoseStand_Click(object s, RoutedEventArgs e) { _pose = HumanPosePreset.StandingAPose; RefreshPreview(); }
    private void PoseCombat_Click(object s, RoutedEventArgs e) { _pose = HumanPosePreset.CombatRifleStance; RefreshPreview(); }
    private void PoseKneel_Click(object s, RoutedEventArgs e) { _pose = HumanPosePreset.KneelingAim; RefreshPreview(); }
    private void PoseSprint_Click(object s, RoutedEventArgs e) { _pose = HumanPosePreset.SprintingStride; RefreshPreview(); }
    private void PoseSeated_Click(object s, RoutedEventArgs e) { _pose = HumanPosePreset.SeatedInCockpit; RefreshPreview(); }

    private void Play_Click(object s, RoutedEventArgs e)
    {
        _isPlaying = !_isPlaying;
        if (_isPlaying)
        {
            if (_pose == HumanPosePreset.StandingAPose) _pose = HumanPosePreset.SprintingStride;
            PlayBtn.Content = "⏸ Pause";
            _animTimer.Start();
        }
        else
        {
            PlayBtn.Content = "▶ Play Loop";
            _animTimer.Stop();
        }
        RefreshPreview();
    }

    private void AnyParam_Changed(object s, EventArgs e)
    {
        if (_suppress || !IsLoaded) return;
        RefreshPreview();
    }

    private void PreviewCanvas_SizeChanged(object s, SizeChangedEventArgs e) => RefreshPreview();

    private void RefreshPreview()
    {
        if (!IsLoaded) return;
        var spec = ReadSpec();
        PhaseVal.Text = $"{spec.WalkCyclePhaseDeg:0}°";
        HeightVal.Text = $"{spec.HeightMeters:0.00}m";
        BulkVal.Text = $"{spec.ArmorBulk:0.00}x";
        MarginVal.Text = $"{spec.JointClearanceMargin * 100:0.#}cm";

        var built = HumanScaleRigAndArmorBuilder.BuildRigAndArmor(spec);
        SummaryText.Foreground = built.Clearance.PinchCount > 0
            ? new SolidColorBrush(Color.FromRgb(248, 113, 113))
            : (built.Clearance.TightCount > 0
                ? new SolidColorBrush(Color.FromRgb(251, 191, 36))
                : new SolidColorBrush(Color.FromRgb(74, 222, 128)));
        SummaryText.Text = $"{spec.Pose} | {built.ArmorGeometry.Count} armor parts | {built.Clearance.Summary}";

        DrawRigCanvas(FrontCanvas, built.Clearance, isSide: false, spec.HeightMeters);
        DrawRigCanvas(SideCanvas, built.Clearance, isSide: true, spec.HeightMeters);
    }

    private static void DrawRigCanvas(Canvas canvas, HumanClearanceReport report, bool isSide, double heightM)
    {
        canvas.Children.Clear();
        double w = canvas.ActualWidth;
        double h = canvas.ActualHeight;
        if (w < 40 || h < 40) return;

        double spanY = System.Math.Max(2.1, heightM * 1.2);
        double scale = System.Math.Min((w - 36) / 1.45, (h - 56) / spanY);
        double cx = w * 0.5;
        double groundY = h - 22;

        Point ToPx(Vec3 p) => new(cx + (isSide ? p.Z : p.X) * scale, groundY - p.Y * scale);

        // Ground line
        canvas.Children.Add(new Line
        {
            X1 = 10, Y1 = groundY, X2 = w - 10, Y2 = groundY,
            Stroke = new SolidColorBrush(Color.FromRgb(245, 158, 11)),
            StrokeThickness = 1.2,
            StrokeDashArray = [4, 3]
        });

        // Draw bones
        var boneBrush = new SolidColorBrush(Color.FromRgb(56, 189, 248));
        foreach (var b in report.Bones)
        {
            Point a = ToPx(b.Start);
            Point c = ToPx(b.End);
            canvas.Children.Add(new Line
            {
                X1 = a.X, Y1 = a.Y, X2 = c.X, Y2 = c.Y,
                Stroke = boneBrush,
                StrokeThickness = System.Math.Clamp(b.Radius * scale * 1.15, 3.0, 14.0),
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });
        }

        // Draw Joint Clearance Heatmap dots!
        foreach (var j in report.Joints)
        {
            Color col = j.Status switch
            {
                "PINCH" => Color.FromRgb(248, 113, 113),
                "TIGHT" => Color.FromRgb(251, 191, 36),
                _ => Color.FromRgb(74, 222, 128)
            };
            Point jp = ToPx(j.Position);
            double r = j.Status == "PINCH" ? 13 : 9;
            var ring = new Ellipse
            {
                Width = r, Height = r,
                Fill = new SolidColorBrush(Color.FromArgb(140, col.R, col.G, col.B)),
                Stroke = new SolidColorBrush(col),
                StrokeThickness = 1.8
            };
            Canvas.SetLeft(ring, jp.X - r * 0.5);
            Canvas.SetTop(ring, jp.Y - r * 0.5);
            canvas.Children.Add(ring);
        }
    }

    private void Insert_Click(object s, RoutedEventArgs e)
    {
        _animTimer.Stop();
        Result = HumanScaleRigAndArmorBuilder.BuildRigAndArmor(ReadSpec());
        DialogResult = true;
    }
}
