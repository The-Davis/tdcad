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

public enum ShipyardBuildAction
{
    None,
    LayKeelOnly,
    SetRibsOnly,
    BuildFullShip
}

public partial class StarshipShipyardDialog : Window
{
    private bool _suppress;
    private readonly IReadOnlyList<Vec3> _existingDocKeel;

    public ShipyardBuildAction ChosenAction { get; private set; } = ShipyardBuildAction.None;
    public List<TdcadElement> OutputElements { get; private set; } = [];
    public string OutputStatus { get; private set; } = "";

    public StarshipShipyardDialog(IEnumerable<string> availableMaterials, IReadOnlyList<Vec3>? existingDocKeel = null)
    {
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height * 0.90;
        MaxWidth = SystemParameters.WorkArea.Width * 0.95;
        _existingDocKeel = existingDocKeel ?? [];

        _suppress = true;
        KeelCurveCombo.ItemsSource = Enum.GetValues<KeelCurveStyle>();
        RibProfileCombo.ItemsSource = Enum.GetValues<OrganicRibProfile>();
        EnvelopeCombo.ItemsSource = Enum.GetValues<HullLongitudinalEnvelope>();
        SkinStyleCombo.ItemsSource = Enum.GetValues<HullSkinStyle>();

        var mats = availableMaterials
            .Concat(StarshipKeelRibSkinBuilder.BuildOrganicMaterialPalette().Select(m => m.Name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x)
            .ToList();
        if (mats.Count == 0) mats.AddRange(["armor_white", "hull_gray", "hull_dark", "accent_orange", "glow_cyan", "glow_amber"]);
        HullMatCombo.ItemsSource = mats;
        AccentMatCombo.ItemsSource = mats;
        GlowMatCombo.ItemsSource = mats;

        if (_existingDocKeel.Count >= 2)
        {
            UseDocKeelCb.Visibility = Visibility.Visible;
            UseDocKeelCb.Content = $"Follow {_existingDocKeel.Count} existing keel stations in document (PT keel_*)";
            UseDocKeelCb.IsChecked = true;
        }
        _suppress = false;

        ApplyPreset(StarshipKeelRibSkinBuilder.GetPreset("covenant"));
    }

    private void ApplyPreset(StarshipShipyardPreset p)
    {
        _suppress = true;
        KeelCurveCombo.SelectedItem = p.Keel.CurveStyle;
        LenSlider.Value = p.Keel.Length;
        StationsSlider.Value = p.Keel.StationCount;
        CamberSlider.Value = p.Keel.CamberHeight;
        DorsalSpineCb.IsChecked = p.Keel.IncludeDorsalSpine;

        RibProfileCombo.SelectedItem = p.Ribs.Profile;
        EnvelopeCombo.SelectedItem = p.Ribs.Envelope;
        BeamSlider.Value = p.Ribs.MaxBeamWidth;
        HeightSlider.Value = p.Ribs.MaxHullHeight;
        UndulSlider.Value = p.Ribs.OrganicUndulation;
        PinchBowCb.IsChecked = p.Ribs.PinchBow;
        PinchSternCb.IsChecked = p.Ribs.PinchStern;
        EmitRibPtsCb.IsChecked = p.Ribs.EmitRibPoints;

        SkinStyleCombo.SelectedItem = p.Skin.SkinStyle;
        BlistersCb.IsChecked = p.Skin.IncludeOrganicBlisters;
        KeelFinCb.IsChecked = p.Skin.IncludeKeelFin;
        MountsCb.IsChecked = p.Skin.IncludeHardpointMounts;
        SubmodelCb.IsChecked = p.Skin.PackageSkinAsSubmodel;

        SelectMat(HullMatCombo, p.Skin.HullMaterial);
        SelectMat(AccentMatCombo, p.Skin.AccentMaterial);
        SelectMat(GlowMatCombo, p.Skin.BioGlowMaterial);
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

    private (StarshipKeelSpec Keel, StarshipRibSpec Ribs, StarshipSkinSpec Skin) ReadSpecs()
    {
        var keel = new StarshipKeelSpec
        {
            CurveStyle = KeelCurveCombo.SelectedItem is KeelCurveStyle kc ? kc : KeelCurveStyle.CovenantArch,
            Length = LenSlider.Value,
            StationCount = (int)System.Math.Round(StationsSlider.Value),
            CamberHeight = CamberSlider.Value,
            IncludeDorsalSpine = DorsalSpineCb.IsChecked == true
        };
        var ribs = new StarshipRibSpec
        {
            Profile = RibProfileCombo.SelectedItem is OrganicRibProfile rp ? rp : OrganicRibProfile.CovenantTeardrop,
            Envelope = EnvelopeCombo.SelectedItem is HullLongitudinalEnvelope env ? env : HullLongitudinalEnvelope.CovenantBulbBow,
            MaxBeamWidth = BeamSlider.Value,
            MaxHullHeight = HeightSlider.Value,
            OrganicUndulation = UndulSlider.Value,
            PinchBow = PinchBowCb.IsChecked == true,
            PinchStern = PinchSternCb.IsChecked == true,
            EmitRibPoints = EmitRibPtsCb.IsChecked == true,
            RibMaterial = AccentMatCombo.SelectedItem?.ToString() ?? "hull_gray"
        };
        var skin = new StarshipSkinSpec
        {
            SkinStyle = SkinStyleCombo.SelectedItem is HullSkinStyle ss ? ss : HullSkinStyle.SmoothOrganic,
            IncludeOrganicBlisters = BlistersCb.IsChecked == true,
            IncludeKeelFin = KeelFinCb.IsChecked == true,
            IncludeHardpointMounts = MountsCb.IsChecked == true,
            PackageSkinAsSubmodel = SubmodelCb.IsChecked == true,
            HullMaterial = HullMatCombo.SelectedItem?.ToString() ?? "armor_white",
            AccentMaterial = AccentMatCombo.SelectedItem?.ToString() ?? "hull_gray",
            BioGlowMaterial = GlowMatCombo.SelectedItem?.ToString() ?? "glow_cyan"
        };
        return (keel, ribs, skin);
    }

    private List<Vec3> GetActiveKeelStations(StarshipKeelSpec keelSpec) =>
        (UseDocKeelCb.IsChecked == true && _existingDocKeel.Count >= 2)
            ? _existingDocKeel.ToList()
            : StarshipKeelRibSkinBuilder.ComputeKeelCurve(keelSpec);

    private void PresetMonCal_Click(object sender, RoutedEventArgs e) => ApplyPreset(StarshipKeelRibSkinBuilder.GetPreset("moncal"));
    private void PresetCovenant_Click(object sender, RoutedEventArgs e) => ApplyPreset(StarshipKeelRibSkinBuilder.GetPreset("covenant"));
    private void PresetManta_Click(object sender, RoutedEventArgs e) => ApplyPreset(StarshipKeelRibSkinBuilder.GetPreset("manta"));
    private void PresetVorlon_Click(object sender, RoutedEventArgs e) => ApplyPreset(StarshipKeelRibSkinBuilder.GetPreset("vorlon"));
    private void PresetNaval_Click(object sender, RoutedEventArgs e) => ApplyPreset(StarshipKeelRibSkinBuilder.GetPreset("naval"));

    private void AnyParam_Changed(object sender, EventArgs e)
    {
        if (_suppress || !IsLoaded) return;
        RefreshPreview();
    }

    private void PreviewCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => RefreshPreview();

    private void RefreshPreview()
    {
        if (!IsLoaded) return;
        var (keelSpec, ribSpec, skinSpec) = ReadSpecs();

        LenVal.Text = $"{keelSpec.Length:0}m";
        StationsVal.Text = $"{keelSpec.StationCount}";
        CamberVal.Text = $"{keelSpec.CamberHeight:+0.#;-0.#;0}m";
        BeamVal.Text = $"{ribSpec.MaxBeamWidth:0}m";
        HeightVal.Text = $"{ribSpec.MaxHullHeight:0}m";
        UndulVal.Text = $"{ribSpec.OrganicUndulation:0.00}";

        var keelPts = GetActiveKeelStations(keelSpec);
        var ribs = StarshipKeelRibSkinBuilder.SetRibsOnKeel(keelPts, ribSpec);
        var skin = StarshipKeelRibSkinBuilder.WrapHullPlates(ribs.Rings, skinSpec);

        SummaryText.Text = $"{keelPts.Count} keel stations | {ribs.Rings.Count} ribs | {skin.SkinGeometry.Count} lofted hull plates ({ribSpec.Profile})";

        DrawSideView(keelPts, ribs.Rings);
        DrawTopView(ribs.Rings);
        DrawSectionView(ribSpec);
    }

    private void DrawSideView(List<Vec3> keelPts, List<RibStationRing> rings)
    {
        SideCanvas.Children.Clear();
        double w = SideCanvas.ActualWidth;
        double h = SideCanvas.ActualHeight;
        if (w < 40 || h < 40 || rings.Count < 2) return;

        double minZ = rings.Min(r => r.Vertices.Min(v => v.Z));
        double maxZ = rings.Max(r => r.Vertices.Max(v => v.Z));
        double minY = rings.Min(r => r.Vertices.Min(v => v.Y));
        double maxY = rings.Max(r => r.Vertices.Max(v => v.Y));
        double spanZ = System.Math.Max(20, maxZ - minZ);
        double spanY = System.Math.Max(12, maxY - minY);

        double scale = System.Math.Min((w - 50) / spanZ, (h - 50) / spanY);
        double midZ = (minZ + maxZ) * 0.5;
        double midY = (minY + maxY) * 0.5;
        Point ToPx(double z, double y) => new(w * 0.5 + (z - midZ) * scale, h * 0.54 - (y - midY) * scale);

        // Filled lofted upper/lower hull skin silhouette
        var hullPoly = new Polygon
        {
            Fill = new SolidColorBrush(Color.FromArgb(46, 56, 189, 248)),
            Stroke = new SolidColorBrush(Color.FromRgb(125, 211, 252)),
            StrokeThickness = 1.8
        };
        foreach (var r in rings)
            hullPoly.Points.Add(ToPx(r.Center.Z, r.Vertices.Max(v => v.Y)));
        for (int i = rings.Count - 1; i >= 0; i--)
            hullPoly.Points.Add(ToPx(rings[i].Center.Z, rings[i].Vertices.Min(v => v.Y)));
        SideCanvas.Children.Add(hullPoly);

        // Vertical rib frames (green)
        var ribBrush = new SolidColorBrush(Color.FromArgb(170, 74, 222, 128));
        foreach (var r in rings)
        {
            Point top = ToPx(r.Center.Z, r.Vertices.Max(v => v.Y));
            Point bot = ToPx(r.Center.Z, r.Vertices.Min(v => v.Y));
            SideCanvas.Children.Add(new Line { X1 = top.X, Y1 = top.Y, X2 = bot.X, Y2 = bot.Y, Stroke = ribBrush, StrokeThickness = 1.4 });
        }

        // Keel spine curve (bright amber) + station dots
        var keelPoly = new Polyline
        {
            Stroke = new SolidColorBrush(Color.FromRgb(251, 191, 36)),
            StrokeThickness = 2.6
        };
        foreach (var kp in keelPts)
        {
            Point p = ToPx(kp.Z, kp.Y);
            keelPoly.Points.Add(p);
            var dot = new Ellipse { Width = 6, Height = 6, Fill = new SolidColorBrush(Color.FromRgb(251, 191, 36)), Stroke = Brushes.White, StrokeThickness = 0.8 };
            Canvas.SetLeft(dot, p.X - 3);
            Canvas.SetTop(dot, p.Y - 3);
            SideCanvas.Children.Add(dot);
        }
        SideCanvas.Children.Add(keelPoly);
    }

    private void DrawTopView(List<RibStationRing> rings)
    {
        TopCanvas.Children.Clear();
        double w = TopCanvas.ActualWidth;
        double h = TopCanvas.ActualHeight;
        if (w < 40 || h < 40 || rings.Count < 2) return;

        double minZ = rings.Min(r => r.Vertices.Min(v => v.Z));
        double maxZ = rings.Max(r => r.Vertices.Max(v => v.Z));
        double minX = rings.Min(r => r.Vertices.Min(v => v.X));
        double maxX = rings.Max(r => r.Vertices.Max(v => v.X));
        double spanZ = System.Math.Max(20, maxZ - minZ);
        double spanX = System.Math.Max(14, maxX - minX);

        double scale = System.Math.Min((w - 40) / spanZ, (h - 46) / spanX);
        double midZ = (minZ + maxZ) * 0.5;
        double midX = (minX + maxX) * 0.5;
        Point ToPx(double z, double x) => new(w * 0.5 + (z - midZ) * scale, h * 0.55 + (x - midX) * scale);

        var hullPoly = new Polygon
        {
            Fill = new SolidColorBrush(Color.FromArgb(46, 56, 189, 248)),
            Stroke = new SolidColorBrush(Color.FromRgb(125, 211, 252)),
            StrokeThickness = 1.6
        };
        foreach (var r in rings) hullPoly.Points.Add(ToPx(r.Center.Z, r.Vertices.Max(v => v.X)));
        for (int i = rings.Count - 1; i >= 0; i--) hullPoly.Points.Add(ToPx(rings[i].Center.Z, rings[i].Vertices.Min(v => v.X)));
        TopCanvas.Children.Add(hullPoly);

        var ribBrush = new SolidColorBrush(Color.FromArgb(165, 74, 222, 128));
        foreach (var r in rings)
        {
            Point a = ToPx(r.Center.Z, r.Vertices.Min(v => v.X));
            Point b = ToPx(r.Center.Z, r.Vertices.Max(v => v.X));
            TopCanvas.Children.Add(new Line { X1 = a.X, Y1 = a.Y, X2 = b.X, Y2 = b.Y, Stroke = ribBrush, StrokeThickness = 1.3 });
        }
    }

    private void DrawSectionView(StarshipRibSpec ribSpec)
    {
        SectionCanvas.Children.Clear();
        double w = SectionCanvas.ActualWidth;
        double h = SectionCanvas.ActualHeight;
        if (w < 40 || h < 40) return;

        var norm = StarshipKeelRibSkinBuilder.GetNormalizedRibRing(ribSpec.Profile, 1.5, ribSpec.OrganicUndulation);
        double scale = System.Math.Min((w - 36) / System.Math.Max(10, ribSpec.MaxBeamWidth), (h - 44) / System.Math.Max(8, ribSpec.MaxHullHeight));
        double cx = w * 0.5;
        double cy = h * 0.55;

        var poly = new Polygon
        {
            Fill = new SolidColorBrush(Color.FromArgb(52, 74, 222, 128)),
            Stroke = new SolidColorBrush(Color.FromRgb(74, 222, 128)),
            StrokeThickness = 2.0
        };
        foreach (var v in norm)
            poly.Points.Add(new Point(cx + v.X * ribSpec.MaxBeamWidth * scale, cy - v.Y * ribSpec.MaxHullHeight * scale));
        SectionCanvas.Children.Add(poly);

        // Keel center marker
        var keelDot = new Ellipse { Width = 7, Height = 7, Fill = new SolidColorBrush(Color.FromRgb(251, 191, 36)) };
        Canvas.SetLeft(keelDot, cx - 3.5);
        Canvas.SetTop(keelDot, cy - 3.5);
        SectionCanvas.Children.Add(keelDot);
    }

    private void LayKeelOnly_Click(object sender, RoutedEventArgs e)
    {
        var (keelSpec, _, _) = ReadSpecs();
        var keel = StarshipKeelRibSkinBuilder.LayKeel(keelSpec);
        ChosenAction = ShipyardBuildAction.LayKeelOnly;
        OutputElements = keel.Elements;
        OutputStatus = $"Stage 1: Laid {keelSpec.CurveStyle} keel ({keel.KeelStations.Count} editable PT keel_* stations). Nudge any keel point, then run Stage 2!";
        DialogResult = true;
    }

    private void SetRibsOnly_Click(object sender, RoutedEventArgs e)
    {
        var (keelSpec, ribSpec, _) = ReadSpecs();
        var keelPts = GetActiveKeelStations(keelSpec);
        var ribs = StarshipKeelRibSkinBuilder.SetRibsOnKeel(keelPts, ribSpec);
        ChosenAction = ShipyardBuildAction.SetRibsOnly;
        OutputElements = ribs.Elements;
        OutputStatus = $"Stage 2: Set {ribs.Rings.Count} {ribSpec.Profile} ribs along keel. Sculpt any PT rib_* point, then run 'Wrap Hull Plates Around Existing Ribs'!";
        DialogResult = true;
    }

    private void BuildFull_Click(object sender, RoutedEventArgs e)
    {
        var (keelSpec, ribSpec, skinSpec) = ReadSpecs();
        // Suppress 176+ temporary rib anchor dots on 1-click full ship builds so the viewport stays clean!
        ribSpec.EmitRibPoints = false;
        var keelPts = GetActiveKeelStations(keelSpec);
        var els = new List<TdcadElement>();
        if (!(UseDocKeelCb.IsChecked == true && _existingDocKeel.Count >= 2))
            els.AddRange(StarshipKeelRibSkinBuilder.LayKeel(keelSpec).Elements);

        var ribs = StarshipKeelRibSkinBuilder.SetRibsOnKeel(keelPts, ribSpec);
        var skin = StarshipKeelRibSkinBuilder.WrapHullPlates(ribs.Rings, skinSpec);
        els.AddRange(ribs.Elements);
        els.AddRange(skin.AllElements);

        ChosenAction = ShipyardBuildAction.BuildFullShip;
        OutputElements = els;
        OutputStatus = $"Built procedural {ribSpec.Profile} starship ({keelPts.Count} keel stations, {ribs.Rings.Count} ribs, {skin.SkinGeometry.Count} hull plates).";
        DialogResult = true;
    }
}
