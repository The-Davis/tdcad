using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Tdcad.Core.Modes;

namespace Tdcad.App.Dialogs;

public partial class VehicleHullDialog : Window
{
    private bool _suppressUpdates;
    public VehicleHullBuildResult? Result { get; private set; }
    public VehicleHullSpec CurrentSpec { get; private set; } = VehicleHullSpec.FromArchetype(VehicleArchetype.MainBattleTank);

    private static readonly Brush HullFillBrush = new SolidColorBrush(Color.FromArgb(65, 56, 189, 248));
    private static readonly Brush HullStrokeBrush = new SolidColorBrush(Color.FromRgb(125, 211, 252));
    private static readonly Brush GroundBrush = new SolidColorBrush(Color.FromArgb(160, 245, 158, 11));
    private static readonly Brush MountDotBrush = new SolidColorBrush(Color.FromRgb(56, 232, 255));
    private static readonly Brush MountLabelBrush = new SolidColorBrush(Color.FromRgb(224, 242, 254));

    public VehicleHullDialog(Window owner, IEnumerable<string> materialNames)
    {
        Owner = owner;
        InitializeComponent();

        _suppressUpdates = true;
        var mats = materialNames.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (mats.Count == 0) mats.AddRange(["hull_gray", "hull_dark", "armor_white"]);
        MainMatCombo.ItemsSource = mats;
        TrimMatCombo.ItemsSource = mats;
        _suppressUpdates = false;

        ApplySpecToControls(CurrentSpec);
        Loaded += (_, _) => RedrawPreviews();
    }

    private void ApplySpecToControls(VehicleHullSpec spec)
    {
        _suppressUpdates = true;
        CurrentSpec = spec;
        LenSlider.Value = spec.Length;
        WidthSlider.Value = spec.Width;
        HeightSlider.Value = spec.HullHeight;
        ClearSlider.Value = spec.GroundClearance;
        GlacisSlider.Value = spec.FrontGlacisLength;
        TurretZSlider.Value = spec.TurretOffsetZ;
        TopWSlider.Value = spec.UpperDeckWidthRatio;
        SponsonsCb.IsChecked = spec.IncludeSideSponsons;
        SubmodelCb.IsChecked = spec.PackageAsSubmodel;

        SelectMat(MainMatCombo, spec.MainMaterial);
        SelectMat(TrimMatCombo, spec.TrimMaterial);

        MountTurretCb.IsChecked = spec.Mounts.IncludeTurret;
        MountPropCb.IsChecked = spec.Mounts.IncludePropulsion;
        MountGlacisCb.IsChecked = spec.Mounts.IncludeGlacisEra;
        MountStowCb.IsChecked = spec.Mounts.IncludeStowage;
        MountCrewCb.IsChecked = spec.Mounts.IncludeInteriorCrew;
        _suppressUpdates = false;

        UpdateSpecAndPreview();
    }

    private static void SelectMat(ComboBox combo, string preferred)
    {
        if (combo.ItemsSource is IEnumerable<string> items)
            combo.SelectedItem = items.FirstOrDefault(m => m.Equals(preferred, StringComparison.OrdinalIgnoreCase)) ?? items.FirstOrDefault();
    }

    private void PresetMbt_Click(object s, RoutedEventArgs e) => ApplySpecToControls(VehicleHullSpec.FromArchetype(VehicleArchetype.MainBattleTank));
    private void PresetApc_Click(object s, RoutedEventArgs e) => ApplySpecToControls(VehicleHullSpec.FromArchetype(VehicleArchetype.ArmoredPersonnelCarrier));
    private void PresetScout_Click(object s, RoutedEventArgs e) => ApplySpecToControls(VehicleHullSpec.FromArchetype(VehicleArchetype.ScoutBuggy));
    private void PresetHover_Click(object s, RoutedEventArgs e) => ApplySpecToControls(VehicleHullSpec.FromArchetype(VehicleArchetype.Hovertank));
    private void PresetArty_Click(object s, RoutedEventArgs e) => ApplySpecToControls(VehicleHullSpec.FromArchetype(VehicleArchetype.MobileArtillery));

    private void AnyParam_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressUpdates || !IsLoaded) return;
        UpdateSpecAndPreview();
    }

    private void PreviewCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (IsLoaded) RedrawPreviews();
    }

    private void UpdateSpecAndPreview()
    {
        CurrentSpec = new VehicleHullSpec
        {
            Name = CurrentSpec.Name,
            Archetype = CurrentSpec.Archetype,
            Length = LenSlider.Value,
            Width = WidthSlider.Value,
            HullHeight = HeightSlider.Value,
            GroundClearance = ClearSlider.Value,
            FrontGlacisLength = GlacisSlider.Value,
            TurretOffsetZ = TurretZSlider.Value,
            UpperDeckWidthRatio = TopWSlider.Value,
            IncludeSideSponsons = SponsonsCb.IsChecked == true,
            PackageAsSubmodel = SubmodelCb.IsChecked == true,
            MainMaterial = MainMatCombo.SelectedItem?.ToString() ?? "hull_gray",
            TrimMaterial = TrimMatCombo.SelectedItem?.ToString() ?? "hull_dark",
            Mounts = new VehicleMountOptions
            {
                IncludeTurret = MountTurretCb.IsChecked == true,
                IncludePropulsion = MountPropCb.IsChecked == true,
                IncludeGlacisEra = MountGlacisCb.IsChecked == true,
                IncludeStowage = MountStowCb.IsChecked == true,
                IncludeInteriorCrew = MountCrewCb.IsChecked == true
            }
        };

        LenVal.Text = CurrentSpec.Length.ToString("0.0", CultureInfo.InvariantCulture);
        WidthVal.Text = CurrentSpec.Width.ToString("0.0", CultureInfo.InvariantCulture);
        HeightVal.Text = CurrentSpec.HullHeight.ToString("0.00", CultureInfo.InvariantCulture);
        ClearVal.Text = CurrentSpec.GroundClearance.ToString("0.00", CultureInfo.InvariantCulture);
        GlacisVal.Text = CurrentSpec.FrontGlacisLength.ToString("0.00", CultureInfo.InvariantCulture);
        TurretZVal.Text = CurrentSpec.TurretOffsetZ.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture);
        TopWVal.Text = CurrentSpec.UpperDeckWidthRatio.ToString("0.00", CultureInfo.InvariantCulture);

        RedrawPreviews();
    }

    private void RedrawPreviews()
    {
        var built = VehicleHullBuilder.Build(CurrentSpec);
        SummaryText.Text = $"{built.GeometryElements.Count} panels + {built.MountPoints.Count} mounts | Approach: {built.ApproachAngleDeg:0.#}° | Departure: {built.DepartureAngleDeg:0.#}°";

        DrawSide(built);
        DrawTop(built);
    }

    private void DrawSide(VehicleHullBuildResult built)
    {
        SideCanvas.Children.Clear();
        double cw = SideCanvas.ActualWidth, ch = SideCanvas.ActualHeight;
        if (cw < 40 || ch < 40) return;

        double len = CurrentSpec.Length;
        double topY = CurrentSpec.GroundClearance + CurrentSpec.HullHeight;
        double scale = System.Math.Min((cw - 60) / (len + 1.0), (ch - 52) / (topY + 1.2));
        double cx = cw * 0.5;
        double baseY = ch - 26;

        Point Map(double z, double y) => new(cx + z * scale, baseY - y * scale);

        SideCanvas.Children.Add(new Line { X1 = 16, Y1 = baseY, X2 = cw - 16, Y2 = baseY, Stroke = GroundBrush, StrokeThickness = 1.4, StrokeDashArray = [5, 4] });

        double zF = len * 0.5, zR = -len * 0.5;
        double fl = System.Math.Clamp(CurrentSpec.FrontGlacisLength, 0.4, len * 0.45);
        double rl = System.Math.Clamp(CurrentSpec.RearSlopeLength, 0.2, len * 0.30);
        double yB = CurrentSpec.GroundClearance;
        double yNose = yB + CurrentSpec.HullHeight * 0.44;
        double yRear = yB + CurrentSpec.HullHeight * 0.58;

        var poly = new Polygon { Fill = HullFillBrush, Stroke = HullStrokeBrush, StrokeThickness = 1.8 };
        poly.Points.Add(Map(zF, yNose));
        poly.Points.Add(Map(zF - fl, topY));
        poly.Points.Add(Map(zR + rl, topY));
        poly.Points.Add(Map(zR, yRear));
        poly.Points.Add(Map(zR + rl * 0.42, yB));
        poly.Points.Add(Map(zF - fl * 0.52, yB));
        SideCanvas.Children.Add(poly);

        foreach (var m in built.MountPoints)
        {
            if (m.Name.EndsWith("_L", StringComparison.OrdinalIgnoreCase)) continue;
            DrawMount(SideCanvas, Map(m.Position.Z, m.Position.Y), m.Name.Replace("mount_", ""));
        }
    }

    private void DrawTop(VehicleHullBuildResult built)
    {
        TopCanvas.Children.Clear();
        double cw = TopCanvas.ActualWidth, ch = TopCanvas.ActualHeight;
        if (cw < 40 || ch < 40) return;

        double len = CurrentSpec.Length, w = CurrentSpec.Width;
        double scale = System.Math.Min((cw - 60) / (len + 1.0), (ch - 52) / (w + 1.2));
        double cx = cw * 0.5, cy = ch * 0.54;

        Point Map(double z, double x) => new(cx + z * scale, cy + x * scale);

        double zF = len * 0.5, zR = -len * 0.5;
        var rect = new Polygon { Fill = HullFillBrush, Stroke = HullStrokeBrush, StrokeThickness = 1.8 };
        rect.Points.Add(Map(zF, -w * 0.44));
        rect.Points.Add(Map(zF,  w * 0.44));
        rect.Points.Add(Map(zR,  w * 0.48));
        rect.Points.Add(Map(zR, -w * 0.48));
        TopCanvas.Children.Add(rect);

        foreach (var m in built.MountPoints)
            DrawMount(TopCanvas, Map(m.Position.Z, m.Position.X), m.Name.Replace("mount_", ""));
    }

    private static void DrawMount(Canvas canvas, Point pt, string label)
    {
        var dot = new Ellipse { Width = 7, Height = 7, Fill = MountDotBrush };
        Canvas.SetLeft(dot, pt.X - 3.5);
        Canvas.SetTop(dot, pt.Y - 3.5);
        canvas.Children.Add(dot);

        var tb = new TextBlock { Text = label, FontSize = 9, Foreground = MountLabelBrush };
        Canvas.SetLeft(tb, pt.X + 5);
        Canvas.SetTop(tb, pt.Y - 7);
        canvas.Children.Add(tb);
    }

    private void Insert_Click(object sender, RoutedEventArgs e)
    {
        Result = VehicleHullBuilder.Build(CurrentSpec);
        DialogResult = true;
        Close();
    }
}
