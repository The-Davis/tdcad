using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Tdcad.Core.Math;
using Tdcad.Core.Modes;

namespace Tdcad.App.Dialogs;

public partial class FuselageGeneratorDialog : Window
{
    private bool _suppressUpdates;
    public FuselageBuildResult? Result { get; private set; }
    public FuselageSpec CurrentSpec { get; private set; } = FuselageSpec.FromArchetype(FuselageArchetype.AirSuperiority);

    private static readonly Brush HullFillBrush = new SolidColorBrush(Color.FromArgb(65, 56, 189, 248));
    private static readonly Brush HullStrokeBrush = new SolidColorBrush(Color.FromRgb(125, 211, 252));
    private static readonly Brush RibStrokeBrush = new SolidColorBrush(Color.FromArgb(115, 100, 155, 210));
    private static readonly Brush DatumStrokeBrush = new SolidColorBrush(Color.FromArgb(95, 148, 163, 184));
    private static readonly Brush GroundBrush = new SolidColorBrush(Color.FromArgb(150, 245, 158, 11));
    private static readonly Brush MountDotBrush = new SolidColorBrush(Color.FromRgb(56, 232, 255));
    private static readonly Brush MountLabelBrush = new SolidColorBrush(Color.FromRgb(224, 242, 254));
    private static readonly Brush BellyLineBrush = new SolidColorBrush(Color.FromRgb(245, 158, 11));

    public FuselageGeneratorDialog(Window owner, IEnumerable<string> materialNames)
    {
        Owner = owner;
        InitializeComponent();

        _suppressUpdates = true;
        SectionCombo.ItemsSource = Enum.GetValues<FuselageCrossSection>();
        NoseCombo.ItemsSource = Enum.GetValues<NoseConeStyle>();

        var mats = materialNames.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (mats.Count == 0) mats.AddRange(["armor_white", "hull_gray", "hull_dark"]);
        MainMatCombo.ItemsSource = mats;
        BellyMatCombo.ItemsSource = mats;
        RadomeMatCombo.ItemsSource = mats;
        _suppressUpdates = false;

        ApplySpecToControls(FuselageSpec.FromArchetype(FuselageArchetype.AirSuperiority));
        Loaded += (_, _) => RedrawPreviews();
    }

    private void ApplySpecToControls(FuselageSpec spec)
    {
        _suppressUpdates = true;
        CurrentSpec = spec;
        NameBox.Text = spec.Name;
        SectionCombo.SelectedItem = spec.CrossSection;
        NoseCombo.SelectedItem = spec.NoseStyle;
        LengthSlider.Value = spec.Length;
        WidthSlider.Value = spec.MaxWidth;
        HeightSlider.Value = spec.MaxHeight;
        NoseRatioSlider.Value = spec.NoseLengthRatio;
        TailWSlider.Value = spec.TailTaperWidth;
        TailHSlider.Value = spec.TailTaperHeight;
        DroopSlider.Value = spec.NoseDroop;
        SpineSlider.Value = spec.SpineRise;
        DatumYSlider.Value = spec.DatumY;
        TwoToneCheck.IsChecked = spec.TwoToneBelly;
        SubmodelCheck.IsChecked = spec.PackageAsSubmodel;

        SelectMaterial(MainMatCombo, spec.MainMaterial);
        SelectMaterial(BellyMatCombo, spec.BellyMaterial);
        SelectMaterial(RadomeMatCombo, spec.RadomeMaterial);

        MountCockpitCb.IsChecked = spec.Mounts.IncludeCockpit;
        MountDroidCb.IsChecked = spec.Mounts.IncludeDroidSocket;
        MountWingsCb.IsChecked = spec.Mounts.IncludeWings;
        MountTailCb.IsChecked = spec.Mounts.IncludeTail;
        MountEnginesCb.IsChecked = spec.Mounts.IncludeEngines;
        MountQuadEngCb.IsChecked = spec.Mounts.IncludeQuadEngines;
        MountIntakesCb.IsChecked = spec.Mounts.IncludeIntakes;
        MountGearCb.IsChecked = spec.Mounts.IncludeLandingGear;
        MountPylonsCb.IsChecked = spec.Mounts.IncludeOrdnancePylons;
        _suppressUpdates = false;

        UpdateSpecAndPreview();
    }

    private static void SelectMaterial(ComboBox combo, string preferred)
    {
        if (combo.ItemsSource is IEnumerable<string> items)
        {
            var match = items.FirstOrDefault(m => m.Equals(preferred, StringComparison.OrdinalIgnoreCase));
            combo.SelectedItem = match ?? items.FirstOrDefault();
        }
    }

    private void PresetAirSup_Click(object s, RoutedEventArgs e) => ApplySpecToControls(FuselageSpec.FromArchetype(FuselageArchetype.AirSuperiority));
    private void PresetStarfighterX_Click(object s, RoutedEventArgs e) => ApplySpecToControls(FuselageSpec.FromArchetype(FuselageArchetype.StarfighterX));
    private void PresetInterceptor_Click(object s, RoutedEventArgs e) => ApplySpecToControls(FuselageSpec.FromArchetype(FuselageArchetype.Interceptor));
    private void PresetViper_Click(object s, RoutedEventArgs e) => ApplySpecToControls(FuselageSpec.FromArchetype(FuselageArchetype.SpaceViper));
    private void PresetGunship_Click(object s, RoutedEventArgs e) => ApplySpecToControls(FuselageSpec.FromArchetype(FuselageArchetype.HeavyGunship));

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
        CurrentSpec = new FuselageSpec
        {
            Name = string.IsNullOrWhiteSpace(NameBox.Text) ? "fighter_fuselage" : NameBox.Text.Trim(),
            CrossSection = SectionCombo.SelectedItem is FuselageCrossSection cs ? cs : FuselageCrossSection.StealthChine,
            NoseStyle = NoseCombo.SelectedItem is NoseConeStyle ns ? ns : NoseConeStyle.SharpPoint,
            Length = LengthSlider.Value,
            MaxWidth = WidthSlider.Value,
            MaxHeight = HeightSlider.Value,
            NoseLengthRatio = NoseRatioSlider.Value,
            TailTaperWidth = TailWSlider.Value,
            TailTaperHeight = TailHSlider.Value,
            NoseDroop = DroopSlider.Value,
            SpineRise = SpineSlider.Value,
            DatumY = DatumYSlider.Value,
            MainMaterial = MainMatCombo.SelectedItem?.ToString() ?? "hull_gray",
            BellyMaterial = BellyMatCombo.SelectedItem?.ToString() ?? "hull_dark",
            RadomeMaterial = RadomeMatCombo.SelectedItem?.ToString() ?? "hull_dark",
            TwoToneBelly = TwoToneCheck.IsChecked == true,
            PackageAsSubmodel = SubmodelCheck.IsChecked == true,
            Mounts = new FuselageMountOptions
            {
                IncludeCockpit = MountCockpitCb.IsChecked == true,
                IncludeDroidSocket = MountDroidCb.IsChecked == true,
                IncludeWings = MountWingsCb.IsChecked == true,
                IncludeTail = MountTailCb.IsChecked == true,
                IncludeEngines = MountEnginesCb.IsChecked == true,
                IncludeQuadEngines = MountQuadEngCb.IsChecked == true,
                IncludeIntakes = MountIntakesCb.IsChecked == true,
                IncludeLandingGear = MountGearCb.IsChecked == true,
                IncludeOrdnancePylons = MountPylonsCb.IsChecked == true
            }
        };

        LengthVal.Text = CurrentSpec.Length.ToString("0.0", CultureInfo.InvariantCulture);
        WidthVal.Text = CurrentSpec.MaxWidth.ToString("0.0", CultureInfo.InvariantCulture);
        HeightVal.Text = CurrentSpec.MaxHeight.ToString("0.00", CultureInfo.InvariantCulture);
        NoseRatioVal.Text = CurrentSpec.NoseLengthRatio.ToString("0.00", CultureInfo.InvariantCulture);
        TailWVal.Text = CurrentSpec.TailTaperWidth.ToString("0.00", CultureInfo.InvariantCulture);
        TailHVal.Text = CurrentSpec.TailTaperHeight.ToString("0.00", CultureInfo.InvariantCulture);
        DroopVal.Text = CurrentSpec.NoseDroop.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture);
        SpineVal.Text = CurrentSpec.SpineRise.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture);
        DatumYVal.Text = CurrentSpec.DatumY.ToString("0.00", CultureInfo.InvariantCulture);

        RedrawPreviews();
    }

    private void RedrawPreviews()
    {
        var built = AircraftFuselageBuilder.Build(CurrentSpec);
        SummaryText.Text = $"{built.GeometryElements.Count} lofted panels + {built.MountPoints.Count} bolt-on mount sockets ({CurrentSpec.CrossSection}, {CurrentSpec.NoseStyle})";

        DrawTopPlanform(built);
        DrawSideProfile(built);
        DrawCrossSection();
    }

    private void DrawTopPlanform(FuselageBuildResult built)
    {
        TopCanvas.Children.Clear();
        double cw = TopCanvas.ActualWidth;
        double ch = TopCanvas.ActualHeight;
        if (cw < 40 || ch < 40) return;

        var sts = built.Stations;
        double minZ = sts.Min(s => s.Z);
        double maxZ = sts.Max(s => s.Z);
        double maxW = System.Math.Max(1.0, sts.Max(s => s.Width));

        double padX = 28, padY = 26;
        double scale = System.Math.Min((cw - padX * 2) / System.Math.Max(1.0, maxZ - minZ), (ch - padY * 2) / (maxW * 1.45));
        double midZ = (minZ + maxZ) * 0.5;
        double cx = cw * 0.5;
        double cy = ch * 0.54;

        Point Map(double z, double x) => new(cx + (z - midZ) * scale, cy + x * scale);

        // Centerline
        TopCanvas.Children.Add(new Line
        {
            X1 = 14, Y1 = cy, X2 = cw - 14, Y2 = cy,
            Stroke = DatumStrokeBrush, StrokeThickness = 1, StrokeDashArray = [4, 4]
        });

        // Outer hull silhouette polygon
        var poly = new Polygon { Fill = HullFillBrush, Stroke = HullStrokeBrush, StrokeThickness = 1.6 };
        foreach (var st in sts) poly.Points.Add(Map(st.Z, -st.Width * 0.5));
        for (int i = sts.Count - 1; i >= 0; i--) poly.Points.Add(Map(sts[i].Z, sts[i].Width * 0.5));
        TopCanvas.Children.Add(poly);

        // Station cross-ribs
        foreach (var st in sts)
        {
            if (st.Width < 0.05) continue;
            var p1 = Map(st.Z, -st.Width * 0.5);
            var p2 = Map(st.Z, st.Width * 0.5);
            TopCanvas.Children.Add(new Line { X1 = p1.X, Y1 = p1.Y, X2 = p2.X, Y2 = p2.Y, Stroke = RibStrokeBrush, StrokeThickness = 1 });
        }

        // Bolt-on mount dots
        foreach (var m in built.MountPoints)
        {
            var pt = Map(m.Position.Z, m.Position.X);
            DrawMountDot(TopCanvas, pt, ShortMountLabel(m.Name));
        }
    }

    private void DrawSideProfile(FuselageBuildResult built)
    {
        SideCanvas.Children.Clear();
        double cw = SideCanvas.ActualWidth;
        double ch = SideCanvas.ActualHeight;
        if (cw < 40 || ch < 40) return;

        var sts = built.Stations;
        double minZ = sts.Min(s => s.Z);
        double maxZ = sts.Max(s => s.Z);
        double maxY = System.Math.Max(2.5, sts.Max(s => s.CenterY + s.Height * 0.5) + 0.6);
        double minY = -0.25;

        double padX = 28, padY = 24;
        double scale = System.Math.Min((cw - padX * 2) / System.Math.Max(1.0, maxZ - minZ), (ch - padY * 2) / (maxY - minY));
        double midZ = (minZ + maxZ) * 0.5;
        double cx = cw * 0.5;
        double baseY = ch - padY - (-minY) * scale;

        Point Map(double z, double y) => new(cx + (z - midZ) * scale, baseY - y * scale);

        // Ground line Y = 0
        double groundScreenY = Map(0, 0).Y;
        SideCanvas.Children.Add(new Line
        {
            X1 = 14, Y1 = groundScreenY, X2 = cw - 14, Y2 = groundScreenY,
            Stroke = GroundBrush, StrokeThickness = 1.2, StrokeDashArray = [5, 4]
        });

        // Side hull polygon
        var poly = new Polygon { Fill = HullFillBrush, Stroke = HullStrokeBrush, StrokeThickness = 1.6 };
        foreach (var st in sts) poly.Points.Add(Map(st.Z, st.CenterY + st.Height * 0.5));
        for (int i = sts.Count - 1; i >= 0; i--) poly.Points.Add(Map(sts[i].Z, sts[i].CenterY - sts[i].Height * 0.5));
        SideCanvas.Children.Add(poly);

        // Station vertical ribs
        foreach (var st in sts)
        {
            if (st.Height < 0.05) continue;
            var p1 = Map(st.Z, st.CenterY + st.Height * 0.5);
            var p2 = Map(st.Z, st.CenterY - st.Height * 0.5);
            SideCanvas.Children.Add(new Line { X1 = p1.X, Y1 = p1.Y, X2 = p2.X, Y2 = p2.Y, Stroke = RibStrokeBrush, StrokeThickness = 1 });
        }

        // Bolt-on mount dots (filter out duplicate L/R overlaps in side view by skipping _L)
        foreach (var m in built.MountPoints)
        {
            if (m.Name.EndsWith("_L", StringComparison.OrdinalIgnoreCase)) continue;
            var pt = Map(m.Position.Z, m.Position.Y);
            DrawMountDot(SideCanvas, pt, ShortMountLabel(m.Name));
        }
    }

    private void DrawCrossSection()
    {
        SectionCanvas.Children.Clear();
        double cw = SectionCanvas.ActualWidth;
        double ch = SectionCanvas.ActualHeight;
        if (cw < 40 || ch < 40) return;

        var ring = AircraftFuselageBuilder.GetNormalizedRing(CurrentSpec.CrossSection);
        double w = CurrentSpec.MaxWidth;
        double h = CurrentSpec.MaxHeight;
        double scale = System.Math.Min((cw - 64) / System.Math.Max(0.8, w), (ch - 48) / System.Math.Max(0.6, h));
        double cx = cw * 0.5;
        double cy = ch * 0.55;

        // Crosshairs
        SectionCanvas.Children.Add(new Line { X1 = 20, Y1 = cy, X2 = cw - 20, Y2 = cy, Stroke = DatumStrokeBrush, StrokeThickness = 1, StrokeDashArray = [3, 4] });
        SectionCanvas.Children.Add(new Line { X1 = cx, Y1 = 22, X2 = cx, Y2 = ch - 14, Stroke = DatumStrokeBrush, StrokeThickness = 1, StrokeDashArray = [3, 4] });

        var poly = new Polygon { Fill = HullFillBrush, Stroke = HullStrokeBrush, StrokeThickness = 2.0 };
        foreach (var p in ring)
            poly.Points.Add(new Point(cx + p.X * w * scale, cy - p.Y * h * scale));
        SectionCanvas.Children.Add(poly);

        // Highlight belly segments in amber if TwoToneBelly is checked
        if (CurrentSpec.TwoToneBelly)
        {
            for (int i = 0; i < ring.Count; i++)
            {
                int next = (i + 1) % ring.Count;
                if ((ring[i].Y + ring[next].Y) * 0.5 < -0.10)
                {
                    SectionCanvas.Children.Add(new Line
                    {
                        X1 = cx + ring[i].X * w * scale,
                        Y1 = cy - ring[i].Y * h * scale,
                        X2 = cx + ring[next].X * w * scale,
                        Y2 = cy - ring[next].Y * h * scale,
                        Stroke = BellyLineBrush,
                        StrokeThickness = 2.5
                    });
                }
            }
        }
    }

    private static void DrawMountDot(Canvas canvas, Point pt, string label)
    {
        var dot = new Ellipse { Width = 7, Height = 7, Fill = MountDotBrush };
        Canvas.SetLeft(dot, pt.X - 3.5);
        Canvas.SetTop(dot, pt.Y - 3.5);
        canvas.Children.Add(dot);

        if (!string.IsNullOrEmpty(label))
        {
            var tb = new TextBlock { Text = label, FontSize = 9, Foreground = MountLabelBrush };
            Canvas.SetLeft(tb, pt.X + 5);
            Canvas.SetTop(tb, pt.Y - 7);
            canvas.Children.Add(tb);
        }
    }

    private static string ShortMountLabel(string name) => name switch
    {
        AircraftHardpoints.Cockpit => "cockpit",
        AircraftHardpoints.DroidSocket => "droid",
        AircraftHardpoints.WingRight => "wing",
        AircraftHardpoints.IntakeRight => "intake",
        AircraftHardpoints.TailCenter => "tail",
        AircraftHardpoints.EngineCenter => "eng",
        AircraftHardpoints.EngineUpperRight => "quad",
        AircraftHardpoints.GearNose => "gear",
        AircraftHardpoints.GearMainRight => "gear",
        AircraftHardpoints.PylonCenter => "pylon",
        _ => ""
    };

    private void Insert_Click(object sender, RoutedEventArgs e)
    {
        Result = AircraftFuselageBuilder.Build(CurrentSpec);
        DialogResult = true;
        Close();
    }
}
