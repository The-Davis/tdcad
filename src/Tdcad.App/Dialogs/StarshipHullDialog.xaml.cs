using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Modes;

namespace Tdcad.App.Dialogs;

public partial class StarshipHullDialog : Window
{
    private bool _suppress;
    private StarshipArchetype _currentArchetype = StarshipArchetype.NavalFrigate;

    public StarshipBuildResult? Result { get; private set; }
    public StarshipHullSpec CurrentSpec { get; private set; } = StarshipHullSpec.FromArchetype(StarshipArchetype.NavalFrigate);

    public StarshipHullDialog(IEnumerable<string> availableMaterials)
    {
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height * 0.90;
        MaxWidth = SystemParameters.WorkArea.Width * 0.95;

        _suppress = true;
        var mats = availableMaterials
            .Concat(StarshipKeelRibSkinBuilder.BuildOrganicMaterialPalette().Select(m => m.Name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x)
            .ToList();
        if (mats.Count == 0) mats.AddRange(["armor_white", "hull_gray", "hull_dark", "accent_orange", "glow_amber", "glow_cyan"]);
        HullMatCombo.ItemsSource = mats;
        WinGlowCombo.ItemsSource = mats;
        EngGlowCombo.ItemsSource = mats;
        _suppress = false;

        ApplySpec(StarshipHullSpec.FromArchetype(StarshipArchetype.NavalFrigate));
    }

    private void ApplySpec(StarshipHullSpec s)
    {
        _suppress = true;
        _currentArchetype = s.Archetype;
        LenSlider.Value = s.Length;
        BeamSlider.Value = s.BeamWidth;
        HeightSlider.Value = s.HullHeight;
        DecksSlider.Value = s.DeckCount;
        DeckHSlider.Value = s.DeckHeight;
        HangarCb.IsChecked = s.IncludeHangarBay;
        HangarWSlider.Value = s.HangarWidth;
        HangarHSlider.Value = s.HangarHeight;
        HangarLSlider.Value = s.HangarLength;
        InteriorCb.IsChecked = s.IncludeMultiDeckInterior;
        WindowsCb.IsChecked = s.IncludeLitWindows;
        BridgeCb.IsChecked = s.IncludeBridgeSuperstructure;
        EnginesCb.IsChecked = s.IncludeEngineCluster;
        SubmodelCb.IsChecked = s.PackageOuterHullAsSubmodel;

        SelectMat(HullMatCombo, s.HullMaterial);
        SelectMat(WinGlowCombo, s.WindowGlowMaterial);
        SelectMat(EngGlowCombo, s.EngineGlowMaterial);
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

    private StarshipHullSpec ReadSpec() => new()
    {
        Name = $"starship_{_currentArchetype.ToString().ToLowerInvariant()}",
        Archetype = _currentArchetype,
        Length = LenSlider.Value,
        BeamWidth = BeamSlider.Value,
        HullHeight = HeightSlider.Value,
        DeckCount = (int)System.Math.Round(DecksSlider.Value),
        DeckHeight = DeckHSlider.Value,
        IncludeHangarBay = HangarCb.IsChecked == true,
        HangarWidth = HangarWSlider.Value,
        HangarHeight = HangarHSlider.Value,
        HangarLength = HangarLSlider.Value,
        IncludeMultiDeckInterior = InteriorCb.IsChecked == true,
        IncludeLitWindows = WindowsCb.IsChecked == true,
        IncludeBridgeSuperstructure = BridgeCb.IsChecked == true,
        IncludeEngineCluster = EnginesCb.IsChecked == true,
        PackageOuterHullAsSubmodel = SubmodelCb.IsChecked == true,
        HullMaterial = HullMatCombo.SelectedItem?.ToString() ?? "armor_white",
        WindowGlowMaterial = WinGlowCombo.SelectedItem?.ToString() ?? "glow_amber",
        EngineGlowMaterial = EngGlowCombo.SelectedItem?.ToString() ?? "glow_cyan"
    };

    private void PresetWedge_Click(object sender, RoutedEventArgs e) => ApplySpec(StarshipHullSpec.FromArchetype(StarshipArchetype.WedgeDestroyer));
    private void PresetFrigate_Click(object sender, RoutedEventArgs e) => ApplySpec(StarshipHullSpec.FromArchetype(StarshipArchetype.NavalFrigate));
    private void PresetCorvette_Click(object sender, RoutedEventArgs e) => ApplySpec(StarshipHullSpec.FromArchetype(StarshipArchetype.HammerheadCorvette));
    private void PresetCarrier_Click(object sender, RoutedEventArgs e) => ApplySpec(StarshipHullSpec.FromArchetype(StarshipArchetype.CarrierHangarShip));
    private void PresetSaucer_Click(object sender, RoutedEventArgs e) => ApplySpec(StarshipHullSpec.FromArchetype(StarshipArchetype.SaucerExplorer));
    private void PresetStation_Click(object sender, RoutedEventArgs e) => ApplySpec(StarshipHullSpec.FromArchetype(StarshipArchetype.RotatingRingStation));
    private void PresetMonCal_Click(object sender, RoutedEventArgs e) => ApplySpec(StarshipHullSpec.FromArchetype(StarshipArchetype.MonCalOrganicCruiser));
    private void PresetCovenant_Click(object sender, RoutedEventArgs e) => ApplySpec(StarshipHullSpec.FromArchetype(StarshipArchetype.CovenantBioCruiser));

    private void AnyParam_Changed(object sender, EventArgs e)
    {
        if (_suppress || !IsLoaded) return;
        RefreshPreview();
    }

    private void PreviewCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => RefreshPreview();

    private void RefreshPreview()
    {
        if (!IsLoaded) return;
        CurrentSpec = ReadSpec();

        LenVal.Text = $"{CurrentSpec.Length:0}m";
        BeamVal.Text = $"{CurrentSpec.BeamWidth:0}m";
        HeightVal.Text = $"{CurrentSpec.HullHeight:0}m";
        DecksVal.Text = $"{CurrentSpec.DeckCount}";
        DeckHVal.Text = $"{CurrentSpec.DeckHeight:0.0}m";
        HangarWVal.Text = $"{CurrentSpec.HangarWidth:0.0}m";
        HangarHVal.Text = $"{CurrentSpec.HangarHeight:0.0}m";
        HangarLVal.Text = $"{CurrentSpec.HangarLength:0}m";

        var built = StarshipHullBuilder.Build(CurrentSpec);
        string thrustTag = built.ThrustOffsetMeters <= 2.5
            ? $"Thrust Aligned (Δ{built.ThrustOffsetMeters:0.1}m)"
            : $"Thrust Offset Δ{built.ThrustOffsetMeters:0.1}m";
        SummaryText.Text = $"{CurrentSpec.Archetype}: {built.GeometryElements.Count} parts | {CurrentSpec.DeckCount} decks | {built.MountPoints.Count} mounts | {thrustTag}";

        if (built.HangarBay != null)
        {
            var fighterFit = StarshipSystemsBuilder.ValidateHangarFit("15m Fighter", built.HangarBay.InteriorSize, new Vec3(14, 3.5, 16));
            var mechFit = StarshipSystemsBuilder.ValidateHangarFit("11m Mech", built.HangarBay.InteriorSize, new Vec3(6.5, 11.2, 6.0));
            HangarFitHint.Foreground = fighterFit.FitsCleanly
                ? new SolidColorBrush(Color.FromRgb(74, 222, 128))
                : new SolidColorBrush(Color.FromRgb(251, 146, 60));
            HangarFitHint.Text = $"Fighter (14×3.5×16m): {(fighterFit.FitsCleanly ? "FITS" : "TOO SMALL")}  |  BattleMech (6.5×11.2×6m): {(mechFit.FitsCleanly ? "FITS" : "NEEDS ≥11.2m H")}";
        }
        else
        {
            HangarFitHint.Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184));
            HangarFitHint.Text = "Hangar bay disabled.";
        }

        DrawSideProfile(CurrentSpec, built);
        DrawTopPlanform(CurrentSpec, built);
    }

    private void DrawSideProfile(StarshipHullSpec spec, StarshipBuildResult built)
    {
        SideCanvas.Children.Clear();
        double w = SideCanvas.ActualWidth;
        double h = SideCanvas.ActualHeight;
        if (w < 40 || h < 40) return;

        double spanZ = System.Math.Max(spec.Length * 1.18, 60.0);
        double spanY = System.Math.Max(spec.HullHeight * 2.2, 32.0);
        double scale = System.Math.Min((w - 44) / spanZ, (h - 46) / spanY);
        double cx = w * 0.5;
        double cy = h * 0.56;

        Point ToPx(double z, double y) => new(cx + z * scale, cy - y * scale);

        // Draw hull boxes/cyls/wedges projected onto Z-Y
        foreach (var el in built.GeometryElements)
        {
            if (el.Layer.Equals("interior", StringComparison.OrdinalIgnoreCase)) continue;
            var (pos, sz) = ApproxCenterAndSize(el);
            bool isOuter = el.Layer.Equals("outer_hull", StringComparison.OrdinalIgnoreCase);
            var rect = new Rectangle
            {
                Width = System.Math.Max(2, sz.Z * scale),
                Height = System.Math.Max(2, sz.Y * scale),
                Fill = new SolidColorBrush(isOuter ? Color.FromArgb(42, 56, 189, 248) : Color.FromArgb(60, 148, 163, 184)),
                Stroke = new SolidColorBrush(isOuter ? Color.FromArgb(170, 125, 211, 252) : Color.FromArgb(140, 203, 213, 225)),
                StrokeThickness = isOuter ? 1.1 : 0.8
            };
            Point p = ToPx(pos.Z, pos.Y);
            Canvas.SetLeft(rect, p.X - rect.Width * 0.5);
            Canvas.SetTop(rect, p.Y - rect.Height * 0.5);
            SideCanvas.Children.Add(rect);
        }

        // Green dashed 3m multi-deck level lines
        if (spec.IncludeMultiDeckInterior)
        {
            double startY = -((spec.DeckCount - 1) * spec.DeckHeight) * 0.5;
            for (int d = 0; d < spec.DeckCount; d++)
            {
                double dy = startY + d * spec.DeckHeight;
                Point a = ToPx(-spec.Length * 0.34, dy);
                Point b = ToPx(spec.Length * 0.34, dy);
                SideCanvas.Children.Add(new Line
                {
                    X1 = a.X, Y1 = a.Y, X2 = b.X, Y2 = b.Y,
                    Stroke = new SolidColorBrush(Color.FromRgb(74, 222, 128)),
                    StrokeThickness = 1.2,
                    StrokeDashArray = [4, 3]
                });
            }
        }

        // Cyan Hangar Bay outline
        if (built.HangarBay != null)
        {
            var hb = built.HangarBay;
            var rect = new Rectangle
            {
                Width = System.Math.Max(6, hb.InteriorSize.Z * scale),
                Height = System.Math.Max(6, hb.InteriorSize.Y * scale),
                Fill = new SolidColorBrush(Color.FromArgb(48, 34, 211, 238)),
                Stroke = new SolidColorBrush(Color.FromRgb(34, 211, 238)),
                StrokeThickness = 1.6,
                StrokeDashArray = [4, 2]
            };
            Point hp = ToPx(hb.Center.Z, hb.Center.Y);
            Canvas.SetLeft(rect, hp.X - rect.Width * 0.5);
            Canvas.SetTop(rect, hp.Y - rect.Height * 0.5);
            SideCanvas.Children.Add(rect);
        }

        // Thrust axis vector & CoM marker
        Point t0 = ToPx(built.ThrustOrigin.Z - 6, built.ThrustOrigin.Y);
        Point t1 = ToPx(spec.Length * 0.54, built.ThrustOrigin.Y);
        SideCanvas.Children.Add(new Line
        {
            X1 = t0.X, Y1 = t0.Y, X2 = t1.X, Y2 = t1.Y,
            Stroke = new SolidColorBrush(Color.FromRgb(251, 191, 36)),
            StrokeThickness = 1.4,
            StrokeDashArray = [6, 3]
        });
        Point comPx = ToPx(built.CenterOfMass.Z, built.CenterOfMass.Y);
        var comDot = new Ellipse { Width = 8, Height = 8, Fill = new SolidColorBrush(Color.FromRgb(251, 191, 36)), Stroke = Brushes.White, StrokeThickness = 1.0 };
        Canvas.SetLeft(comDot, comPx.X - 4);
        Canvas.SetTop(comDot, comPx.Y - 4);
        SideCanvas.Children.Add(comDot);
    }

    private void DrawTopPlanform(StarshipHullSpec spec, StarshipBuildResult built)
    {
        TopCanvas.Children.Clear();
        double w = TopCanvas.ActualWidth;
        double h = TopCanvas.ActualHeight;
        if (w < 40 || h < 40) return;

        double spanZ = System.Math.Max(spec.Length * 1.18, 60.0);
        double spanX = System.Math.Max(spec.BeamWidth * 1.25, 40.0);
        double scale = System.Math.Min((w - 44) / spanZ, (h - 46) / spanX);
        double cx = w * 0.5;
        double cy = h * 0.54;

        // Top planform: Bow (+Z) → Right, Starboard (+X) → Down
        Point ToPx(double z, double x) => new(cx + z * scale, cy + x * scale);

        // Centerline datum
        TopCanvas.Children.Add(new Line
        {
            X1 = 12, Y1 = cy, X2 = w - 12, Y2 = cy,
            Stroke = new SolidColorBrush(Color.FromArgb(60, 148, 163, 184)),
            StrokeThickness = 1.0
        });

        foreach (var el in built.GeometryElements)
        {
            if (el.Layer.Equals("interior", StringComparison.OrdinalIgnoreCase)) continue;
            var (pos, sz) = ApproxCenterAndSize(el);
            bool isOuter = el.Layer.Equals("outer_hull", StringComparison.OrdinalIgnoreCase);

            if (el is WedgeElement && spec.Archetype == StarshipArchetype.WedgeDestroyer && sz.Z > spec.Length * 0.4)
            {
                // Draw true triangular destroyer dagger outline!
                var tri = new Polygon
                {
                    Fill = new SolidColorBrush(Color.FromArgb(46, 56, 189, 248)),
                    Stroke = new SolidColorBrush(Color.FromRgb(125, 211, 252)),
                    StrokeThickness = 1.5
                };
                tri.Points.Add(ToPx(pos.Z + sz.Z * 0.5, pos.X));
                tri.Points.Add(ToPx(pos.Z - sz.Z * 0.5, pos.X - sz.X * 0.5));
                tri.Points.Add(ToPx(pos.Z - sz.Z * 0.5, pos.X + sz.X * 0.5));
                TopCanvas.Children.Add(tri);
                continue;
            }

            if (el is CylElement cyl && System.Math.Abs(cyl.RotationDeg.X) < 10 && cyl.Radius > 6.0)
            {
                // Circular saucer / spire top view
                var ell = new Ellipse
                {
                    Width = cyl.Radius * 2.0 * scale,
                    Height = cyl.Radius * 2.0 * scale,
                    Fill = new SolidColorBrush(Color.FromArgb(44, 56, 189, 248)),
                    Stroke = new SolidColorBrush(Color.FromRgb(125, 211, 252)),
                    StrokeThickness = 1.4
                };
                Point p = ToPx(pos.Z, pos.X);
                Canvas.SetLeft(ell, p.X - ell.Width * 0.5);
                Canvas.SetTop(ell, p.Y - ell.Height * 0.5);
                TopCanvas.Children.Add(ell);
                continue;
            }

            var rect = new Rectangle
            {
                Width = System.Math.Max(2, sz.Z * scale),
                Height = System.Math.Max(2, sz.X * scale),
                Fill = new SolidColorBrush(isOuter ? Color.FromArgb(36, 56, 189, 248) : Color.FromArgb(50, 148, 163, 184)),
                Stroke = new SolidColorBrush(isOuter ? Color.FromArgb(160, 125, 211, 252) : Color.FromArgb(120, 203, 213, 225)),
                StrokeThickness = isOuter ? 1.0 : 0.7
            };
            Point rp = ToPx(pos.Z, pos.X);
            Canvas.SetLeft(rect, rp.X - rect.Width * 0.5);
            Canvas.SetTop(rect, rp.Y - rect.Height * 0.5);
            TopCanvas.Children.Add(rect);
        }

        // Cyan Hangar Bay top footprint
        if (built.HangarBay != null)
        {
            var hb = built.HangarBay;
            var rect = new Rectangle
            {
                Width = System.Math.Max(6, hb.InteriorSize.Z * scale),
                Height = System.Math.Max(6, hb.InteriorSize.X * scale),
                Fill = new SolidColorBrush(Color.FromArgb(46, 34, 211, 238)),
                Stroke = new SolidColorBrush(Color.FromRgb(34, 211, 238)),
                StrokeThickness = 1.6,
                StrokeDashArray = [4, 2]
            };
            Point hp = ToPx(hb.Center.Z, hb.Center.X);
            Canvas.SetLeft(rect, hp.X - rect.Width * 0.5);
            Canvas.SetTop(rect, hp.Y - rect.Height * 0.5);
            TopCanvas.Children.Add(rect);
        }

        // Orange Hardpoint Mount dots
        foreach (var mp in built.MountPoints)
        {
            Point p = ToPx(mp.Position.Z, mp.Position.X);
            var dot = new Ellipse { Width = 6, Height = 6, Fill = new SolidColorBrush(Color.FromRgb(251, 146, 60)), Stroke = Brushes.White, StrokeThickness = 0.8 };
            Canvas.SetLeft(dot, p.X - 3);
            Canvas.SetTop(dot, p.Y - 3);
            TopCanvas.Children.Add(dot);
        }
    }

    private static (Vec3 Pos, Vec3 Size) ApproxCenterAndSize(GeometryElement el)
    {
        switch (el)
        {
            case BoxElement b: return (b.Position, b.Size);
            case WedgeElement w: return (w.Position, w.Size);
            case CylElement c when System.Math.Abs(c.RotationDeg.X) > 45: return (c.Position, new Vec3(c.Radius * 2, c.Radius * 2, c.Length));
            case CylElement c when System.Math.Abs(c.RotationDeg.Z) > 45: return (c.Position, new Vec3(c.Length, c.Radius * 2, c.Radius * 2));
            case CylElement c: return (c.Position, new Vec3(c.Radius * 2, c.Length, c.Radius * 2));
            case QuadElement q:
            {
                var bb = BBox.Empty;
                bb.Expand(q.P1); bb.Expand(q.P2); bb.Expand(q.P3); bb.Expand(q.P4);
                return (bb.Center, bb.Size);
            }
            case TriElement t:
            {
                var bb = BBox.Empty;
                bb.Expand(t.P1); bb.Expand(t.P2); bb.Expand(t.P3);
                return (bb.Center, bb.Size);
            }
            default:
                return (Vec3.Zero, Vec3.One);
        }
    }

    private void Insert_Click(object sender, RoutedEventArgs e)
    {
        CurrentSpec = ReadSpec();
        Result = StarshipHullBuilder.Build(CurrentSpec);
        DialogResult = true;
    }
}
