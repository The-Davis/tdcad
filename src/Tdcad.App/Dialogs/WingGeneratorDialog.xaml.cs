using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Tdcad.Core.Math;
using Tdcad.Core.Modes;

namespace Tdcad.App.Dialogs;

public partial class WingGeneratorDialog : Window
{
    private readonly Vec3? _rightWingMount;
    private bool _suppressUpdates;
    public WingBuildResult? Result { get; private set; }
    public WingSpec CurrentSpec { get; private set; }

    private static readonly Brush WingFillBrush = new SolidColorBrush(Color.FromArgb(60, 56, 189, 248));
    private static readonly Brush WingStrokeBrush = new SolidColorBrush(Color.FromRgb(125, 211, 252));
    private static readonly Brush FuselageGhostBrush = new SolidColorBrush(Color.FromArgb(95, 148, 163, 184));
    private static readonly Brush EngineBrush = new SolidColorBrush(Color.FromRgb(251, 191, 36));
    private static readonly Brush CannonBrush = new SolidColorBrush(Color.FromRgb(249, 115, 22));
    private static readonly Brush AxisBrush = new SolidColorBrush(Color.FromArgb(90, 148, 163, 184));

    public WingGeneratorDialog(Window owner, IEnumerable<string> materialNames, Vec3? rightWingMount = null)
    {
        Owner = owner;
        _rightWingMount = rightWingMount;
        CurrentSpec = WingSpec.FromArchetype(WingArchetype.XWingAttack, rightWingMount);
        InitializeComponent();

        _suppressUpdates = true;
        LayoutCombo.ItemsSource = Enum.GetValues<WingLayout>();
        AirfoilCombo.ItemsSource = Enum.GetValues<AirfoilProfile>();
        var mats = materialNames.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (mats.Count == 0) mats.AddRange(["armor_white", "hull_gray", "hull_dark", "accent_orange", "glow_amber", "glow_cyan"]);
        WingMatCombo.ItemsSource = mats;
        AccentMatCombo.ItemsSource = mats;
        GlowMatCombo.ItemsSource = mats;
        _suppressUpdates = false;

        MountStatusText.Text = rightWingMount.HasValue
            ? $"✓ Auto-bolting wing hinges onto fuselage mount_wing_L/R at X=±{System.Math.Abs(rightWingMount.Value.X):0.##}, Y={rightWingMount.Value.Y:0.##}, Z={rightWingMount.Value.Z:0.##}"
            : "Tip: Generate a fuselage first to auto-snap wing roots onto mount_wing_L/R.";

        ApplySpecToControls(CurrentSpec);
        Loaded += (_, _) => RedrawPreviews();
    }

    private void ApplySpecToControls(WingSpec spec)
    {
        _suppressUpdates = true;
        CurrentSpec = spec;
        LayoutCombo.SelectedItem = spec.Layout;
        AirfoilCombo.SelectedItem = spec.Airfoil;
        NameBox.Text = spec.Name;
        LayerBox.Text = spec.Layer;
        SpanSlider.Value = spec.HalfSpan;
        RootChordSlider.Value = spec.RootChord;
        TipChordSlider.Value = spec.TipChord;
        SweepSlider.Value = spec.SweepBack;
        AngleSlider.Value = spec.AngleDeg;
        ThickSlider.Value = spec.RootThickness;
        GapSlider.Value = spec.RootVerticalGap;

        MidCrankCb.IsChecked = spec.UseMidCrank || spec.Layout == WingLayout.GullWing;
        OuterAngleSlider.Value = spec.OuterAngleDeg;
        FlapsCb.IsChecked = spec.IncludeFlapsAilerons;
        SlatsCb.IsChecked = spec.IncludeLeadingSlats;
        LerxCb.IsChecked = spec.IncludeLerx;
        DeflSlider.Value = spec.ControlDeflectionDeg;

        RootEnginesCb.IsChecked = spec.IncludeRootEngines;
        EngRadSlider.Value = spec.EngineRadius;
        TipCannonsCb.IsChecked = spec.IncludeWingtipCannons;
        CannonLenSlider.Value = spec.CannonLength;
        StripesCb.IsChecked = spec.IncludeSquadronStripes;
        SubmodelCheck.IsChecked = spec.PackageAsSubmodel;

        SelectMat(WingMatCombo, spec.WingMaterial);
        SelectMat(AccentMatCombo, spec.AccentMaterial);
        SelectMat(GlowMatCombo, spec.EngineGlowMaterial);
        _suppressUpdates = false;

        UpdateSpecAndPreview();
    }

    private static void SelectMat(ComboBox combo, string preferred)
    {
        if (combo.ItemsSource is IEnumerable<string> items)
            combo.SelectedItem = items.FirstOrDefault(m => m.Equals(preferred, StringComparison.OrdinalIgnoreCase)) ?? items.FirstOrDefault();
    }

    private void PresetXAttack_Click(object s, RoutedEventArgs e) => ApplySpecToControls(WingSpec.FromArchetype(WingArchetype.XWingAttack, _rightWingMount));
    private void PresetXCruise_Click(object s, RoutedEventArgs e) => ApplySpecToControls(WingSpec.FromArchetype(WingArchetype.XWingCruise, _rightWingMount));
    private void PresetStealth_Click(object s, RoutedEventArgs e) => ApplySpecToControls(WingSpec.FromArchetype(WingArchetype.StealthSwept, _rightWingMount));
    private void PresetDelta_Click(object s, RoutedEventArgs e) => ApplySpecToControls(WingSpec.FromArchetype(WingArchetype.DeltaInterceptor, _rightWingMount));
    private void PresetForward_Click(object s, RoutedEventArgs e) => ApplySpecToControls(WingSpec.FromArchetype(WingArchetype.ForwardSwept, _rightWingMount));
    private void PresetGull_Click(object s, RoutedEventArgs e) => ApplySpecToControls(WingSpec.FromArchetype(WingArchetype.GullWingCranked, _rightWingMount));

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
        var layout = LayoutCombo.SelectedItem is WingLayout wl ? wl : WingLayout.XWingSFoils;
        var airfoil = AirfoilCombo.SelectedItem is AirfoilProfile ap ? ap : AirfoilProfile.DiamondSupersonic;
        AngleLabel.Text = layout == WingLayout.XWingSFoils ? "S-Foil Angle (°):" : (layout == WingLayout.GullWing ? "Inner Angle (°):" : "Dihedral (°):");

        double rootChord = RootChordSlider.Value;
        double rootX = _rightWingMount.HasValue ? System.Math.Max(0.25, System.Math.Abs(_rightWingMount.Value.X)) : CurrentSpec.RootX;
        double rootY = _rightWingMount.HasValue ? _rightWingMount.Value.Y : CurrentSpec.RootY;
        double rootLeadZ = _rightWingMount.HasValue ? _rightWingMount.Value.Z + rootChord * 0.45 : CurrentSpec.RootLeadZ;

        CurrentSpec = new WingSpec
        {
            Name = string.IsNullOrWhiteSpace(NameBox.Text) ? "wings" : NameBox.Text.Trim(),
            Layer = string.IsNullOrWhiteSpace(LayerBox.Text) ? "wings" : LayerBox.Text.Trim(),
            Layout = layout,
            Airfoil = airfoil,
            HalfSpan = System.Math.Max(rootX + 1.0, SpanSlider.Value),
            RootChord = rootChord,
            TipChord = TipChordSlider.Value,
            SweepBack = SweepSlider.Value,
            AngleDeg = AngleSlider.Value,
            RootThickness = ThickSlider.Value,
            TipThickness = System.Math.Max(0.03, ThickSlider.Value * 0.5),
            RootVerticalGap = GapSlider.Value,
            UseMidCrank = MidCrankCb.IsChecked == true || layout == WingLayout.GullWing,
            OuterAngleDeg = OuterAngleSlider.Value,
            IncludeFlapsAilerons = FlapsCb.IsChecked == true,
            IncludeLeadingSlats = SlatsCb.IsChecked == true,
            IncludeLerx = LerxCb.IsChecked == true,
            ControlDeflectionDeg = DeflSlider.Value,
            RootX = rootX,
            RootY = rootY,
            RootLeadZ = rootLeadZ,
            IncludeRootEngines = RootEnginesCb.IsChecked == true,
            EngineRadius = EngRadSlider.Value,
            EngineLength = System.Math.Max(1.6, rootChord * 1.05),
            IncludeWingtipCannons = TipCannonsCb.IsChecked == true,
            CannonLength = CannonLenSlider.Value,
            IncludeSquadronStripes = StripesCb.IsChecked == true,
            PackageAsSubmodel = SubmodelCheck.IsChecked == true,
            WingMaterial = WingMatCombo.SelectedItem?.ToString() ?? "armor_white",
            EdgeMaterial = "hull_dark",
            AccentMaterial = AccentMatCombo.SelectedItem?.ToString() ?? "accent_orange",
            EngineGlowMaterial = GlowMatCombo.SelectedItem?.ToString() ?? "glow_amber"
        };

        SpanVal.Text = CurrentSpec.HalfSpan.ToString("0.0", CultureInfo.InvariantCulture);
        RootChordVal.Text = CurrentSpec.RootChord.ToString("0.0", CultureInfo.InvariantCulture);
        TipChordVal.Text = CurrentSpec.TipChord.ToString("0.0", CultureInfo.InvariantCulture);
        SweepVal.Text = CurrentSpec.SweepBack.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture);
        AngleVal.Text = CurrentSpec.AngleDeg.ToString("0.#°", CultureInfo.InvariantCulture);
        ThickVal.Text = CurrentSpec.RootThickness.ToString("0.00", CultureInfo.InvariantCulture);
        GapVal.Text = CurrentSpec.RootVerticalGap.ToString("0.00", CultureInfo.InvariantCulture);
        OuterAngleVal.Text = CurrentSpec.OuterAngleDeg.ToString("0.#°", CultureInfo.InvariantCulture);
        DeflVal.Text = CurrentSpec.ControlDeflectionDeg.ToString("0.#°", CultureInfo.InvariantCulture);
        EngRadVal.Text = CurrentSpec.EngineRadius.ToString("0.00", CultureInfo.InvariantCulture);
        CannonLenVal.Text = CurrentSpec.CannonLength.ToString("0.0", CultureInfo.InvariantCulture);

        RedrawPreviews();
    }

    private void RedrawPreviews()
    {
        var built = AircraftWingBuilder.Build(CurrentSpec);
        int wingCount = CurrentSpec.Layout == WingLayout.Monoplane ? 2 : 4;
        SummaryText.Text = $"{wingCount} wings ({built.GeometryElements.Count} elements, {built.MountPoints.Count} wingtip mounts) on layer '{CurrentSpec.Layer}'";

        DrawFrontView(built);
        DrawTopView(built);
    }

    private void DrawFrontView(WingBuildResult built)
    {
        FrontCanvas.Children.Clear();
        double cw = FrontCanvas.ActualWidth;
        double ch = FrontCanvas.ActualHeight;
        if (cw < 40 || ch < 40) return;

        double maxSpan = CurrentSpec.HalfSpan + 0.8;
        double maxHalfH = System.Math.Max(2.2, CurrentSpec.HalfSpan * System.Math.Sin(System.Math.Abs(CurrentSpec.AngleDeg) * System.Math.PI / 180.0) + 1.4);
        double scale = System.Math.Min((cw - 48) / (maxSpan * 2.0), (ch - 48) / (maxHalfH * 2.0));
        double cx = cw * 0.5;
        double cy = ch * 0.54;
        double baseY = CurrentSpec.RootY;

        Point Map(double x, double y) => new(cx + x * scale, cy - (y - baseY) * scale);

        // Axes & fuselage center silhouette
        FrontCanvas.Children.Add(new Line { X1 = 16, Y1 = cy, X2 = cw - 16, Y2 = cy, Stroke = AxisBrush, StrokeDashArray = [4, 4] });
        FrontCanvas.Children.Add(new Line { X1 = cx, Y1 = 22, X2 = cx, Y2 = ch - 12, Stroke = AxisBrush, StrokeDashArray = [4, 4] });

        double fw = CurrentSpec.RootX * 2.0 * scale;
        double fh = System.Math.Max(0.9, CurrentSpec.RootX * 1.4) * scale;
        var fuseRect = new Rectangle { Width = fw, Height = fh, Stroke = FuselageGhostBrush, StrokeDashArray = [3, 3], StrokeThickness = 1.2 };
        Canvas.SetLeft(fuseRect, cx - fw * 0.5);
        Canvas.SetTop(fuseRect, cy - fh * 0.5);
        FrontCanvas.Children.Add(fuseRect);

        foreach (var p in built.Previews)
        {
            var r = Map(p.RootLead.X, p.RootLead.Y);
            var t = Map(p.TipLead.X, p.TipLead.Y);
            if (p.CrankLead is { } cl)
            {
                var c = Map(cl.X, cl.Y);
                FrontCanvas.Children.Add(new Line { X1 = r.X, Y1 = r.Y, X2 = c.X, Y2 = c.Y, Stroke = WingStrokeBrush, StrokeThickness = 3.2 });
                FrontCanvas.Children.Add(new Line { X1 = c.X, Y1 = c.Y, X2 = t.X, Y2 = t.Y, Stroke = WingStrokeBrush, StrokeThickness = 3.2 });
            }
            else
            {
                FrontCanvas.Children.Add(new Line { X1 = r.X, Y1 = r.Y, X2 = t.X, Y2 = t.Y, Stroke = WingStrokeBrush, StrokeThickness = 3.2 });
            }

            if (p.EngineCenter is { } ec)
            {
                var ep = Map(ec.X, ec.Y);
                double er = System.Math.Max(4, p.EngineRadius * scale);
                var ell = new Ellipse { Width = er * 2, Height = er * 2, Stroke = EngineBrush, StrokeThickness = 1.8, Fill = new SolidColorBrush(Color.FromArgb(45, 251, 191, 36)) };
                Canvas.SetLeft(ell, ep.X - er);
                Canvas.SetTop(ell, ep.Y - er);
                FrontCanvas.Children.Add(ell);
            }

            if (p.CannonEnd is { } ce)
            {
                var cp = Map(ce.X, ce.Y);
                var dot = new Ellipse { Width = 7, Height = 7, Fill = CannonBrush };
                Canvas.SetLeft(dot, cp.X - 3.5);
                Canvas.SetTop(dot, cp.Y - 3.5);
                FrontCanvas.Children.Add(dot);
            }
        }
    }

    private void DrawTopView(WingBuildResult built)
    {
        TopCanvas.Children.Clear();
        double cw = TopCanvas.ActualWidth;
        double ch = TopCanvas.ActualHeight;
        if (cw < 40 || ch < 40) return;

        double minZ = built.Previews.Min(p => System.Math.Min(p.RootTrail.Z, p.TipTrail.Z)) - 1.2;
        double maxZ = built.Previews.Max(p => System.Math.Max(p.RootLead.Z, p.CannonEnd?.Z ?? p.TipLead.Z)) + 0.8;
        double spanZ = System.Math.Max(3.0, maxZ - minZ);
        double maxX = CurrentSpec.HalfSpan + 0.8;

        double scale = System.Math.Min((cw - 48) / (maxX * 2.0), (ch - 48) / spanZ);
        double cx = cw * 0.5;
        double midZ = (minZ + maxZ) * 0.5;
        double cy = ch * 0.54;

        Point Map(double x, double z) => new(cx + x * scale, cy - (z - midZ) * scale);

        TopCanvas.Children.Add(new Line { X1 = cx, Y1 = 22, X2 = cx, Y2 = ch - 12, Stroke = AxisBrush, StrokeDashArray = [4, 4] });

        foreach (var p in built.Previews)
        {
            var poly = new Polygon { Fill = WingFillBrush, Stroke = WingStrokeBrush, StrokeThickness = 1.6 };
            poly.Points.Add(Map(p.RootLead.X, p.RootLead.Z));
            if (p.CrankLead is { } cl) poly.Points.Add(Map(cl.X, cl.Z));
            poly.Points.Add(Map(p.TipLead.X, p.TipLead.Z));
            poly.Points.Add(Map(p.TipTrail.X, p.TipTrail.Z));
            if (p.CrankTrail is { } ct) poly.Points.Add(Map(ct.X, ct.Z));
            poly.Points.Add(Map(p.RootTrail.X, p.RootTrail.Z));
            TopCanvas.Children.Add(poly);

            if (p.EngineCenter is { } ec)
            {
                double halfL = CurrentSpec.EngineLength * 0.5;
                var a = Map(ec.X - p.EngineRadius, ec.Z + halfL);
                var b = Map(ec.X + p.EngineRadius, ec.Z - halfL);
                var rect = new Rectangle
                {
                    Width = System.Math.Max(4, System.Math.Abs(b.X - a.X)),
                    Height = System.Math.Max(8, System.Math.Abs(b.Y - a.Y)),
                    Stroke = EngineBrush,
                    StrokeThickness = 1.5,
                    Fill = new SolidColorBrush(Color.FromArgb(40, 251, 191, 36))
                };
                Canvas.SetLeft(rect, System.Math.Min(a.X, b.X));
                Canvas.SetTop(rect, System.Math.Min(a.Y, b.Y));
                TopCanvas.Children.Add(rect);
            }

            if (p.CannonStart is { } cs && p.CannonEnd is { } ce)
            {
                var p1 = Map(cs.X, cs.Z);
                var p2 = Map(ce.X, ce.Z);
                TopCanvas.Children.Add(new Line { X1 = p1.X, Y1 = p1.Y, X2 = p2.X, Y2 = p2.Y, Stroke = CannonBrush, StrokeThickness = 2.4 });
            }
        }
    }

    private void Insert_Click(object sender, RoutedEventArgs e)
    {
        Result = AircraftWingBuilder.Build(CurrentSpec);
        DialogResult = true;
        Close();
    }
}
