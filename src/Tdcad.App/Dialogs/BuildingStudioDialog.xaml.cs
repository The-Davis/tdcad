using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Tdcad.Core.Modes;

namespace Tdcad.App.Dialogs;

public partial class BuildingStudioDialog : Window
{
    private bool _suppress;
    private BuildingArchetype _archetype = BuildingArchetype.ArmoredCommandBunker;

    public BuildingBuildResult? Result { get; private set; }
    public BuildingSpec CurrentSpec { get; private set; } = BuildingSpec.FromArchetype(BuildingArchetype.ArmoredCommandBunker);

    public BuildingStudioDialog(IEnumerable<string> availableMaterials)
    {
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height * 0.90;
        MaxWidth = SystemParameters.WorkArea.Width * 0.95;

        _suppress = true;
        var mats = availableMaterials.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (mats.Count == 0) mats.AddRange(["armor_white", "hull_gray", "hull_dark", "accent_orange", "glass_cyan", "glow_cyan"]);
        WallMatCombo.ItemsSource = mats;
        StructMatCombo.ItemsSource = mats;
        AccentMatCombo.ItemsSource = mats;
        _suppress = false;

        ApplySpec(BuildingSpec.FromArchetype(BuildingArchetype.ArmoredCommandBunker));
    }

    private void ApplySpec(BuildingSpec s)
    {
        _suppress = true;
        _archetype = s.Archetype;
        BaysXSlider.Value = s.BaysX;
        BaysZSlider.Value = s.BaysZ;
        PitchSlider.Value = s.BayPitch;
        StoriesSlider.Value = s.Stories;
        StoryHSlider.Value = s.StoryHeight;
        InteriorCb.IsChecked = s.IncludeInteriorColumnsAndSlabs;
        GlassCb.IsChecked = s.IncludeGlassWindows;
        RoofCommsCb.IsChecked = s.IncludeRooftopCommsAndHvac;
        PadCb.IsChecked = s.IncludeLandingApron;

        SelectMat(WallMatCombo, s.WallMaterial);
        SelectMat(StructMatCombo, s.StructuralMaterial);
        SelectMat(AccentMatCombo, s.AccentMaterial);
        _suppress = false;
        RefreshPreview();
    }

    private static void SelectMat(ComboBox cb, string preferred)
    {
        if (cb.ItemsSource is IEnumerable<string> list)
            cb.SelectedItem = list.FirstOrDefault(m => string.Equals(m, preferred, StringComparison.OrdinalIgnoreCase)) ?? list.FirstOrDefault();
    }

    private BuildingSpec ReadSpec() => new()
    {
        Name = $"bldg_{_archetype.ToString().ToLowerInvariant()}",
        Archetype = _archetype,
        BaysX = (int)System.Math.Round(BaysXSlider.Value),
        BaysZ = (int)System.Math.Round(BaysZSlider.Value),
        BayPitch = PitchSlider.Value,
        Stories = (int)System.Math.Round(StoriesSlider.Value),
        StoryHeight = StoryHSlider.Value,
        IncludeInteriorColumnsAndSlabs = InteriorCb.IsChecked == true,
        IncludeGlassWindows = GlassCb.IsChecked == true,
        IncludeRooftopCommsAndHvac = RoofCommsCb.IsChecked == true,
        IncludeLandingApron = PadCb.IsChecked == true,
        WallMaterial = WallMatCombo.SelectedItem?.ToString() ?? "hull_gray",
        StructuralMaterial = StructMatCombo.SelectedItem?.ToString() ?? "hull_dark",
        AccentMaterial = AccentMatCombo.SelectedItem?.ToString() ?? "accent_orange"
    };

    private void PresetBunker_Click(object s, RoutedEventArgs e) => ApplySpec(BuildingSpec.FromArchetype(BuildingArchetype.ArmoredCommandBunker));
    private void PresetDome_Click(object s, RoutedEventArgs e) => ApplySpec(BuildingSpec.FromArchetype(BuildingArchetype.ColonyHabitatDome));
    private void PresetCorridor_Click(object s, RoutedEventArgs e) => ApplySpec(BuildingSpec.FromArchetype(BuildingArchetype.ModularColonyCorridor));
    private void PresetTower_Click(object s, RoutedEventArgs e) => ApplySpec(BuildingSpec.FromArchetype(BuildingArchetype.OrbitalTowerModule));
    private void PresetStarport_Click(object s, RoutedEventArgs e) => ApplySpec(BuildingSpec.FromArchetype(BuildingArchetype.StarportHangarComplex));

    private void AnyParam_Changed(object s, EventArgs e)
    {
        if (_suppress || !IsLoaded) return;
        RefreshPreview();
    }

    private void PreviewCanvas_SizeChanged(object s, SizeChangedEventArgs e) => RefreshPreview();

    private void RefreshPreview()
    {
        if (!IsLoaded) return;
        CurrentSpec = ReadSpec();

        BaysXVal.Text = $"{CurrentSpec.BaysX}";
        BaysZVal.Text = $"{CurrentSpec.BaysZ}";
        PitchVal.Text = $"{CurrentSpec.BayPitch:0.#}m";
        StoriesVal.Text = $"{CurrentSpec.Stories}";
        StoryHVal.Text = $"{CurrentSpec.StoryHeight:0.#}m";

        var built = BuildingArchitectureBuilder.Build(CurrentSpec);
        SummaryText.Text = $"{CurrentSpec.Archetype}: {built.TotalWidth:0.#}m × {built.TotalDepth:0.#}m × {built.TotalHeight:0.#}m H | {built.GeometryElements.Count} parts | {CurrentSpec.Stories} story layer(s)";

        DrawElevation(CurrentSpec, built);
        DrawFloorplan(CurrentSpec, built);
    }

    private void DrawElevation(BuildingSpec spec, BuildingBuildResult built)
    {
        ElevCanvas.Children.Clear();
        double w = ElevCanvas.ActualWidth;
        double h = ElevCanvas.ActualHeight;
        if (w < 40 || h < 40) return;

        double maxX = System.Math.Max(built.TotalWidth + 8.0, 20.0);
        double maxY = System.Math.Max(built.TotalHeight + 6.0, 12.0);
        double scale = System.Math.Min((w - 44) / maxX, (h - 46) / maxY);
        double cx = w * 0.5;
        double groundPy = h - 22;

        // Ground line
        ElevCanvas.Children.Add(new Line
        {
            X1 = 10, Y1 = groundPy, X2 = w - 10, Y2 = groundPy,
            Stroke = new SolidColorBrush(Color.FromRgb(245, 158, 11)),
            StrokeThickness = 1.4,
            StrokeDashArray = [5, 3]
        });

        // Main building elevation block (or dome silhouette)
        if (spec.Archetype == BuildingArchetype.ColonyHabitatDome)
        {
            double rw = built.TotalWidth * 0.94 * scale;
            double rh = built.TotalHeight * 1.15 * scale;
            var dome = new Ellipse
            {
                Width = rw, Height = rh * 1.6,
                Fill = new SolidColorBrush(Color.FromArgb(46, 56, 189, 248)),
                Stroke = new SolidColorBrush(Color.FromRgb(125, 211, 252)),
                StrokeThickness = 1.6
            };
            Canvas.SetLeft(dome, cx - rw * 0.5);
            Canvas.SetTop(dome, groundPy - rh);
            ElevCanvas.Children.Add(dome);
        }
        else
        {
            var rect = new Rectangle
            {
                Width = built.TotalWidth * scale,
                Height = built.TotalHeight * scale,
                Fill = new SolidColorBrush(Color.FromArgb(46, 56, 189, 248)),
                Stroke = new SolidColorBrush(Color.FromRgb(125, 211, 252)),
                StrokeThickness = 1.6
            };
            Canvas.SetLeft(rect, cx - rect.Width * 0.5);
            Canvas.SetTop(rect, groundPy - rect.Height);
            ElevCanvas.Children.Add(rect);
        }

        // Story floor lines (green dashed)
        for (int st = 1; st < spec.Stories; st++)
        {
            double py = groundPy - st * spec.StoryHeight * scale;
            ElevCanvas.Children.Add(new Line
            {
                X1 = cx - built.TotalWidth * 0.5 * scale, Y1 = py,
                X2 = cx + built.TotalWidth * 0.5 * scale, Y2 = py,
                Stroke = new SolidColorBrush(Color.FromRgb(74, 222, 128)),
                StrokeThickness = 1.2,
                StrokeDashArray = [4, 3]
            });
        }

        // 1.8m human scale figure standing right next to building!
        double humanPxX = cx - (built.TotalWidth * 0.5 + 2.2) * scale;
        double humanH = System.Math.Max(5.0, 1.80 * scale);
        ElevCanvas.Children.Add(new Line
        {
            X1 = humanPxX, Y1 = groundPy, X2 = humanPxX, Y2 = groundPy - humanH,
            Stroke = new SolidColorBrush(Color.FromRgb(251, 191, 36)),
            StrokeThickness = 3.0
        });
    }

    private void DrawFloorplan(BuildingSpec spec, BuildingBuildResult built)
    {
        PlanCanvas.Children.Clear();
        double w = PlanCanvas.ActualWidth;
        double h = PlanCanvas.ActualHeight;
        if (w < 40 || h < 40) return;

        double span = System.Math.Max(built.TotalWidth, built.TotalDepth) + 8.0;
        double scale = System.Math.Min((w - 44) / span, (h - 46) / span);
        double cx = w * 0.5;
        double cy = h * 0.54;

        Point ToPx(double x, double z) => new(cx + x * scale, cy + z * scale);

        // Building perimeter footprint
        var box = new Rectangle
        {
            Width = built.TotalWidth * scale,
            Height = built.TotalDepth * scale,
            Fill = new SolidColorBrush(Color.FromArgb(42, 56, 189, 248)),
            Stroke = new SolidColorBrush(Color.FromRgb(125, 211, 252)),
            StrokeThickness = 1.6
        };
        Canvas.SetLeft(box, cx - box.Width * 0.5);
        Canvas.SetTop(box, cy - box.Height * 0.5);
        PlanCanvas.Children.Add(box);

        // Modular bay grid lines
        var gridBrush = new SolidColorBrush(Color.FromArgb(95, 148, 163, 184));
        for (int ix = 1; ix < spec.BaysX; ix++)
        {
            double x = -built.TotalWidth * 0.5 + ix * spec.BayPitch;
            Point a = ToPx(x, -built.TotalDepth * 0.5);
            Point b = ToPx(x,  built.TotalDepth * 0.5);
            PlanCanvas.Children.Add(new Line { X1 = a.X, Y1 = a.Y, X2 = b.X, Y2 = b.Y, Stroke = gridBrush, StrokeThickness = 1 });
        }
        for (int iz = 1; iz < spec.BaysZ; iz++)
        {
            double z = -built.TotalDepth * 0.5 + iz * spec.BayPitch;
            Point a = ToPx(-built.TotalWidth * 0.5, z);
            Point b = ToPx( built.TotalWidth * 0.5, z);
            PlanCanvas.Children.Add(new Line { X1 = a.X, Y1 = a.Y, X2 = b.X, Y2 = b.Y, Stroke = gridBrush, StrokeThickness = 1 });
        }

        // Architectural mount dots (orange)
        foreach (var mp in built.MountPoints)
        {
            Point p = ToPx(mp.Position.X, mp.Position.Z);
            var dot = new Ellipse { Width = 7, Height = 7, Fill = new SolidColorBrush(Color.FromRgb(251, 146, 60)), Stroke = Brushes.White, StrokeThickness = 0.8 };
            Canvas.SetLeft(dot, p.X - 3.5);
            Canvas.SetTop(dot, p.Y - 3.5);
            PlanCanvas.Children.Add(dot);
        }
    }

    private void Insert_Click(object s, RoutedEventArgs e)
    {
        CurrentSpec = ReadSpec();
        Result = BuildingArchitectureBuilder.Build(CurrentSpec);
        DialogResult = true;
    }
}
