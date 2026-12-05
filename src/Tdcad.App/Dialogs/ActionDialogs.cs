using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Tdcad.App.Rendering;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Scene;

namespace Tdcad.App.Dialogs;

public static class ActionDialogs
{
    public static bool ShowNumericTransform(Window owner, out Vec3 deltaPos, out Vec3 deltaRot)
    {
        deltaPos = Vec3.Zero;
        deltaRot = Vec3.Zero;

        var win = CreateBaseDialog(owner, "Numeric Transform (Keyboard Entry)", 360, 290);
        var grid = new Grid { Margin = new Thickness(14) };
        for (int i = 0; i < 8; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var dx = AddLabeledTextBox(grid, 0, "Move ΔX:", "0");
        var dy = AddLabeledTextBox(grid, 1, "Move ΔY:", "0");
        var dz = AddLabeledTextBox(grid, 2, "Move ΔZ:", "0");
        var rx = AddLabeledTextBox(grid, 3, "Rotate ΔX (°):", "0");
        var ry = AddLabeledTextBox(grid, 4, "Rotate ΔY (°):", "0");
        var rz = AddLabeledTextBox(grid, 5, "Rotate ΔZ (°):", "0");

        AddOkCancel(grid, 7, win);
        win.Content = grid;

        if (win.ShowDialog() == true)
        {
            deltaPos = new Vec3(ParseD(dx.Text), ParseD(dy.Text), ParseD(dz.Text));
            deltaRot = new Vec3(ParseD(rx.Text), ParseD(ry.Text), ParseD(rz.Text));
            return true;
        }
        return false;
    }

    public static MaterialDef? ShowMaterialEditor(Window owner, MaterialDef? existing, string? baseDir)
    {
        var mat = (existing?.Clone() as MaterialDef) ?? new MaterialDef { Name = "custom_mat" };

        var win = CreateBaseDialog(owner, existing is null ? "New Material / Texture" : $"Edit Material: {existing.Name}", 450, 420);
        var grid = new Grid { Margin = new Thickness(14) };
        for (int i = 0; i < 11; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var nameBox = AddLabeledTextBox(grid, 0, "Name:", mat.Name);
        var colorBox = AddLabeledTextBox(grid, 1, "Color (#RRGGBB):", mat.Color.ToHexRgb());
        var alphaBox = AddLabeledTextBox(grid, 2, "Alpha (0–1):", mat.Alpha.ToString("0.##", CultureInfo.InvariantCulture));
        var roughBox = AddLabeledTextBox(grid, 3, "Roughness (0–1):", mat.Roughness.ToString("0.##", CultureInfo.InvariantCulture));
        var metalBox = AddLabeledTextBox(grid, 4, "Metallic (0–1):", mat.Metallic.ToString("0.##", CultureInfo.InvariantCulture));
        var emissiveBox = AddLabeledTextBox(grid, 5, "Emissive (0–5):", mat.Emissive.ToString("0.##", CultureInfo.InvariantCulture));

        // Texture row with Browse button
        var texLabel = new TextBlock { Text = "Texture Image:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 8, 4) };
        Grid.SetRow(texLabel, 6); Grid.SetColumn(texLabel, 0);
        grid.Children.Add(texLabel);

        var texPanel = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
        var browseBtn = new Button { Content = "Browse...", Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(6, 0, 0, 0) };
        DockPanel.SetDock(browseBtn, Dock.Right);
        var texBox = new TextBox { Text = mat.TexturePath ?? "" };
        texPanel.Children.Add(browseBtn);
        texPanel.Children.Add(texBox);
        Grid.SetRow(texPanel, 6); Grid.SetColumn(texPanel, 1);
        grid.Children.Add(texPanel);

        browseBtn.Click += (_, _) =>
        {
            var ofd = new OpenFileDialog
            {
                Title = "Import Texture Image",
                Filter = "Image Files (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|All Files (*.*)|*.*"
            };
            if (!string.IsNullOrWhiteSpace(baseDir) && Directory.Exists(baseDir))
                ofd.InitialDirectory = baseDir;
            if (ofd.ShowDialog(win) == true)
            {
                string chosen = ofd.FileName;
                if (!string.IsNullOrWhiteSpace(baseDir))
                {
                    try { chosen = Path.GetRelativePath(baseDir, chosen).Replace('\\', '/'); } catch { }
                }
                texBox.Text = chosen;
            }
        };

        var tileU = AddLabeledTextBox(grid, 7, "Tile U / V:", $"{mat.Tile.X.ToString("0.##", CultureInfo.InvariantCulture)} {mat.Tile.Y.ToString("0.##", CultureInfo.InvariantCulture)}");

        var cutawayCb = new CheckBox { Content = "Cutaway / Transparent Ghost Material", IsChecked = mat.IsCutaway, Margin = new Thickness(0, 8, 0, 4) };
        Grid.SetRow(cutawayCb, 8); Grid.SetColumn(cutawayCb, 1);
        grid.Children.Add(cutawayCb);

        AddOkCancel(grid, 10, win);
        win.Content = grid;

        if (win.ShowDialog() == true)
        {
            string cleanName = nameBox.Text.Trim().Replace(' ', '_');
            if (string.IsNullOrWhiteSpace(cleanName)) cleanName = "custom_mat";
            Color4.TryParseHex(colorBox.Text.Trim(), out var col);

            var tileParts = tileU.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            double tu = tileParts.Length >= 1 ? ParseD(tileParts[0], 1) : 1;
            double tv = tileParts.Length >= 2 ? ParseD(tileParts[1], 1) : tu;

            return new MaterialDef
            {
                Name = cleanName,
                Color = col,
                Alpha = System.Math.Clamp((float)ParseD(alphaBox.Text, 1), 0f, 1f),
                Roughness = System.Math.Clamp((float)ParseD(roughBox.Text, 0.45), 0.04f, 1f),
                Metallic = System.Math.Clamp((float)ParseD(metalBox.Text, 0.35), 0f, 1f),
                Emissive = System.Math.Max(0f, (float)ParseD(emissiveBox.Text, 0)),
                TexturePath = string.IsNullOrWhiteSpace(texBox.Text) ? null : texBox.Text.Trim(),
                Tile = new Vec2(tu, tv),
                IsCutaway = cutawayCb.IsChecked == true
            };
        }
        return null;
    }

    public static (GreebleElement Element, bool BakeToLines)? ShowGreebleDialog(
        Window owner,
        IEnumerable<string> materialNames,
        FacePickHit? workplane)
    {
        var win = CreateBaseDialog(owner, "Greeble Surface Generator", 420, 430);
        var grid = new Grid { Margin = new Thickness(14) };
        for (int i = 0; i < 12; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var mats = materialNames.ToList();
        if (mats.Count == 0) mats.Add("hull_gray");

        var styleCombo = new ComboBox { ItemsSource = Enum.GetValues<GreebleStyle>(), SelectedItem = GreebleStyle.Panels, Margin = new Thickness(0, 4, 0, 4) };
        AddRowControl(grid, 0, "Greeble Style:", styleCombo);

        var matCombo = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("hull_gray") ? "hull_gray" : mats[0], Margin = new Thickness(0, 4, 0, 4) };
        AddRowControl(grid, 1, "Base Material:", matCombo);

        var accCombo = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("hull_dark") ? "hull_dark" : mats[0], Margin = new Thickness(0, 4, 0, 4) };
        AddRowControl(grid, 2, "Accent Material:", accCombo);

        var sizeBox = AddLabeledTextBox(grid, 3, "Patch Size (W D):", "4.0 3.0");
        var densityBox = AddLabeledTextBox(grid, 4, "Density (1–16):", "4");
        var heightBox = AddLabeledTextBox(grid, 5, "Relief Height:", "0.22");

        var seedPanel = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
        var rollBtn = new Button { Content = "🎲 Roll", Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(6, 0, 0, 0) };
        DockPanel.SetDock(rollBtn, Dock.Right);
        var seedBox = new TextBox { Text = Random.Shared.Next(1, 9999).ToString(CultureInfo.InvariantCulture) };
        seedPanel.Children.Add(rollBtn);
        seedPanel.Children.Add(seedBox);
        AddRowControl(grid, 6, "Random Seed:", seedPanel);
        rollBtn.Click += (_, _) => seedBox.Text = Random.Shared.Next(1, 9999).ToString(CultureInfo.InvariantCulture);

        var stickCb = new CheckBox
        {
            Content = workplane is not null
                ? $"Stick to Picked Face ({workplane.HitPoint.X:0.##}, {workplane.HitPoint.Y:0.##}, {workplane.HitPoint.Z:0.##})"
                : "No picked face (Shift+Click a surface first to stick to face)",
            IsChecked = workplane is not null,
            IsEnabled = workplane is not null,
            Margin = new Thickness(0, 6, 0, 4)
        };
        Grid.SetRow(stickCb, 7); Grid.SetColumn(stickCb, 0); Grid.SetColumnSpan(stickCb, 2);
        grid.Children.Add(stickCb);

        var bakeCb = new CheckBox
        {
            Content = "Bake into explicit editable BOX/CYL/WEDGE lines (instead of 1 GREEBLE line)",
            IsChecked = false,
            Margin = new Thickness(0, 4, 0, 6)
        };
        Grid.SetRow(bakeCb, 8); Grid.SetColumn(bakeCb, 0); Grid.SetColumnSpan(bakeCb, 2);
        grid.Children.Add(bakeCb);

        AddOkCancel(grid, 10, win);
        win.Content = grid;

        if (win.ShowDialog() == true)
        {
            var szParts = sizeBox.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            double w = szParts.Length >= 1 ? ParseD(szParts[0], 4.0) : 4.0;
            double d = szParts.Length >= 2 ? ParseD(szParts[1], w) : w;
            double h = System.Math.Max(0.02, ParseD(heightBox.Text, 0.22));
            int dens = System.Math.Clamp((int)ParseD(densityBox.Text, 4), 1, 16);
            int seed = (int)ParseD(seedBox.Text, 42);

            Vec3 pos = Vec3.Zero;
            Vec3 rot = Vec3.Zero;
            if (stickCb.IsChecked == true && workplane is not null)
            {
                pos = workplane.HitPoint;
                rot = Core.Editing.TransformService.ComputeFaceAlignedEulerDeg(workplane);
            }

            var el = new GreebleElement
            {
                Material = matCombo.SelectedItem?.ToString() ?? "hull_gray",
                AccentMaterial = accCombo.SelectedItem?.ToString() ?? "hull_dark",
                Position = pos,
                Size = new Vec3(w, h, d),
                RotationDeg = rot,
                Style = styleCombo.SelectedItem is GreebleStyle gs ? gs : GreebleStyle.Panels,
                Density = dens,
                Height = h,
                Seed = seed
            };
            return (el, bakeCb.IsChecked == true);
        }
        return null;
    }

    public static (int Width, int Height, CoolRenderStyle Style, bool TransparentBg)? ShowSnapshotDialog(Window owner, CoolRenderStyle currentStyle)
    {
        var win = CreateBaseDialog(owner, "Cool Render HD Snapshot (.PNG)", 380, 270);
        var grid = new Grid { Margin = new Thickness(14) };
        for (int i = 0; i < 6; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var resCombo = new ComboBox
        {
            ItemsSource = new[] { "1920 x 1080 (Full HD)", "2560 x 1440 (QHD)", "3840 x 2160 (4K UHD)" },
            SelectedIndex = 0,
            Margin = new Thickness(0, 4, 0, 4)
        };
        AddRowControl(grid, 0, "Resolution:", resCombo);

        var styleCombo = new ComboBox { ItemsSource = Enum.GetValues<CoolRenderStyle>(), SelectedItem = currentStyle, Margin = new Thickness(0, 4, 0, 4) };
        AddRowControl(grid, 1, "Render Style:", styleCombo);

        var transpCb = new CheckBox { Content = "Transparent Background (Alpha PNG)", Margin = new Thickness(0, 8, 0, 4) };
        Grid.SetRow(transpCb, 2); Grid.SetColumn(transpCb, 1);
        grid.Children.Add(transpCb);

        AddOkCancel(grid, 4, win);
        win.Content = grid;

        if (win.ShowDialog() == true)
        {
            (int w, int h) = resCombo.SelectedIndex switch
            {
                1 => (2560, 1440),
                2 => (3840, 2160),
                _ => (1920, 1080)
            };
            var st = styleCombo.SelectedItem is CoolRenderStyle cs ? cs : currentStyle;
            return (w, h, st, transpCb.IsChecked == true);
        }
        return null;
    }

    public static List<TdcadElement>? ShowTankTreadDialog(Window owner)
    {
        var win = CreateBaseDialog(owner, "Tank Tread Assembly Helper", 390, 390);
        var grid = new Grid { Margin = new Thickness(14) };
        for (int i = 0; i < 10; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(145) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var lenBox = AddLabeledTextBox(grid, 0, "Track Length (m):", "5.8");
        var hBox = AddLabeledTextBox(grid, 1, "Track Height (m):", "1.05");
        var wBox = AddLabeledTextBox(grid, 2, "Track Width (m):", "0.62");
        var spanBox = AddLabeledTextBox(grid, 3, "Half-Span X (m):", "1.45");
        var wheelsBox = AddLabeledTextBox(grid, 4, "Road Wheels (2–10):", "5");

        var symCb = new CheckBox { Content = "Generate Symmetric Pair (Left + Right)", IsChecked = true, Margin = new Thickness(0, 6, 0, 2) };
        Grid.SetRow(symCb, 5); Grid.SetColumn(symCb, 0); Grid.SetColumnSpan(symCb, 2);
        grid.Children.Add(symCb);

        var skirtCb = new CheckBox { Content = "Include Armored Side Skirts", IsChecked = true, Margin = new Thickness(0, 4, 0, 6) };
        Grid.SetRow(skirtCb, 6); Grid.SetColumn(skirtCb, 0); Grid.SetColumnSpan(skirtCb, 2);
        grid.Children.Add(skirtCb);

        AddOkCancel(grid, 8, win);
        win.Content = grid;

        if (win.ShowDialog() == true)
        {
            return Core.Modes.DesignModeHelpers.BuildTankTreadAssembly(
                trackLength: System.Math.Max(1.5, ParseD(lenBox.Text, 5.8)),
                trackHeight: System.Math.Max(0.4, ParseD(hBox.Text, 1.05)),
                trackWidth: System.Math.Max(0.2, ParseD(wBox.Text, 0.62)),
                halfTrackSpan: System.Math.Max(0.4, ParseD(spanBox.Text, 1.45)),
                roadWheels: System.Math.Clamp((int)ParseD(wheelsBox.Text, 5), 2, 10),
                symmetricPair: symCb.IsChecked == true,
                includeSkirts: skirtCb.IsChecked == true);
        }
        return null;
    }

    public static List<TdcadElement>? ShowSweptWingDialog(Window owner, IEnumerable<string> materialNames, Vec3? rightWingMount = null)
    {
        var win = CreateBaseDialog(owner, "Aerospace Swept Wing Pair Helper", 420, 415);
        var grid = new Grid { Margin = new Thickness(14) };
        for (int i = 0; i < 11; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(145) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var mats = materialNames.ToList();
        if (mats.Count == 0) mats.Add("armor_white");

        var spanBox = AddLabeledTextBox(grid, 0, "Half-Span (m):", "6.5");
        var rootBox = AddLabeledTextBox(grid, 1, "Root Chord (m):", "4.8");
        var tipBox = AddLabeledTextBox(grid, 2, "Tip Chord (m):", "1.6");
        var sweepBox = AddLabeledTextBox(grid, 3, "Sweep Back (m):", "3.2");
        var dihBox = AddLabeledTextBox(grid, 4, "Dihedral Angle (°):", "4.0");
        var matCombo = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("armor_white") ? "armor_white" : mats[0], Margin = new Thickness(0, 4, 0, 4) };
        AddRowControl(grid, 5, "Wing Material:", matCombo);

        var snapNote = new TextBlock
        {
            Text = rightWingMount.HasValue
                ? $"✓ Auto-bolting wing roots to fuselage mount_wing_L/R at X=±{System.Math.Abs(rightWingMount.Value.X):0.##}, Y={rightWingMount.Value.Y:0.##}"
                : "Tip: Generate a fuselage with Wing Mounts to auto-snap wing roots.",
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 4)
        };
        Grid.SetRow(snapNote, 6); Grid.SetColumn(snapNote, 0); Grid.SetColumnSpan(snapNote, 2);
        grid.Children.Add(snapNote);

        AddOkCancel(grid, 9, win);
        win.Content = grid;

        if (win.ShowDialog() == true)
        {
            double rootChord = System.Math.Max(0.5, ParseD(rootBox.Text, 4.8));
            double rootX = rightWingMount.HasValue ? System.Math.Abs(rightWingMount.Value.X) : 1.15;
            double rootY = rightWingMount.HasValue ? rightWingMount.Value.Y : 1.45;
            double rootLeadZ = rightWingMount.HasValue ? rightWingMount.Value.Z + rootChord * 0.45 : 1.8;

            return Core.Modes.DesignModeHelpers.BuildSweptWingPair(
                halfSpan: System.Math.Max(rootX + 1.0, ParseD(spanBox.Text, 6.5)),
                rootChord: rootChord,
                tipChord: System.Math.Max(0.3, ParseD(tipBox.Text, 1.6)),
                sweepBack: ParseD(sweepBox.Text, 3.2),
                dihedralDeg: System.Math.Clamp(ParseD(dihBox.Text, 4.0), -25.0, 35.0),
                rootX: rootX,
                rootY: rootY,
                rootLeadZ: rootLeadZ,
                wingMat: matCombo.SelectedItem?.ToString() ?? "armor_white");
        }
        return null;
    }

    public static List<TdcadElement>? ShowCanopyStudioDialog(
        Window owner,
        IEnumerable<string> materialNames,
        Vec3? cockpitMount,
        Vec3? droidMount)
    {
        var win = CreateBaseDialog(owner, "Canopy & Cockpit Studio", 430, 440);
        var grid = new Grid { Margin = new Thickness(14) };
        for (int i = 0; i < 12; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var mats = materialNames.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (mats.Count == 0) mats.AddRange(["glass_cyan", "hull_dark", "armor_white"]);

        var styleCombo = new ComboBox { ItemsSource = Enum.GetValues<Core.Modes.CanopyStyle>(), SelectedItem = Core.Modes.CanopyStyle.BubbleMultiSegment, Margin = new Thickness(0, 4, 0, 4) };
        AddRowControl(grid, 0, "Canopy Style:", styleCombo);

        var lenBox = AddLabeledTextBox(grid, 1, "Length (m):", "3.3");
        var wBox = AddLabeledTextBox(grid, 2, "Width (m):", "1.18");
        var hBox = AddLabeledTextBox(grid, 3, "Height (m):", "0.74");
        var ribsBox = AddLabeledTextBox(grid, 4, "Frame Ribs (0–5):", "2");

        var glassCombo = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("glass_cyan") ? "glass_cyan" : mats[0], Margin = new Thickness(0, 4, 0, 4) };
        AddRowControl(grid, 5, "Glass Material:", glassCombo);

        var seatsCb = new CheckBox { Content = "Include Ejection Seat(s) & HUD Glass", IsChecked = true, Margin = new Thickness(0, 6, 0, 2) };
        Grid.SetRow(seatsCb, 6); Grid.SetColumn(seatsCb, 0); Grid.SetColumnSpan(seatsCb, 2);
        grid.Children.Add(seatsCb);

        var droidCb = new CheckBox { Content = "Include Astromech / Utility Droid Dome Behind Canopy", IsChecked = droidMount.HasValue, Margin = new Thickness(0, 4, 0, 4) };
        Grid.SetRow(droidCb, 7); Grid.SetColumn(droidCb, 0); Grid.SetColumnSpan(droidCb, 2);
        grid.Children.Add(droidCb);

        var note = new TextBlock
        {
            Text = cockpitMount.HasValue
                ? $"✓ Auto-snapping to mount_cockpit ({cockpitMount.Value.X:0.##}, {cockpitMount.Value.Y:0.##}, {cockpitMount.Value.Z:0.##}). Enable 'Show Scale Guide' to inspect Pilot Sight-Line Cone!"
                : "Tip: Enable 'Show Scale Guide' to inspect the Seated Pilot Sight-Line Cone over the nose.",
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 4)
        };
        Grid.SetRow(note, 8); Grid.SetColumn(note, 0); Grid.SetColumnSpan(note, 2);
        grid.Children.Add(note);

        styleCombo.SelectionChanged += (_, _) =>
        {
            if (styleCombo.SelectedItem is Core.Modes.CanopyStyle st)
            {
                var def = Core.Modes.CanopySpec.FromStyle(st, cockpitMount, droidMount);
                lenBox.Text = def.Length.ToString("0.##", CultureInfo.InvariantCulture);
                wBox.Text = def.Width.ToString("0.##", CultureInfo.InvariantCulture);
                hBox.Text = def.Height.ToString("0.##", CultureInfo.InvariantCulture);
                ribsBox.Text = def.FrameRibCount.ToString(CultureInfo.InvariantCulture);
            }
        };

        AddOkCancel(grid, 10, win);
        win.Content = grid;

        if (win.ShowDialog() == true)
        {
            var spec = new Core.Modes.CanopySpec
            {
                Style = styleCombo.SelectedItem is Core.Modes.CanopyStyle st ? st : Core.Modes.CanopyStyle.BubbleMultiSegment,
                MountPos = cockpitMount ?? new Vec3(0, 2.20, 2.0),
                DroidMountPos = droidMount,
                Length = System.Math.Max(1.6, ParseD(lenBox.Text, 3.3)),
                Width = System.Math.Max(0.6, ParseD(wBox.Text, 1.18)),
                Height = System.Math.Max(0.35, ParseD(hBox.Text, 0.74)),
                FrameRibCount = System.Math.Clamp((int)ParseD(ribsBox.Text, 2), 0, 5),
                IncludePilotSeats = seatsCb.IsChecked == true,
                IncludeDroidDome = droidCb.IsChecked == true,
                GlassMaterial = glassCombo.SelectedItem?.ToString() ?? "glass_cyan"
            };
            return Core.Modes.AircraftCanopyBuilder.Build(spec);
        }
        return null;
    }

    public static List<TdcadElement>? ShowIntakesAndNozzlesDialog(
        Window owner,
        IEnumerable<string> materialNames,
        Dictionary<string, Vec3> mounts)
    {
        var win = CreateBaseDialog(owner, "Intakes & Vectoring Nozzles Studio", 440, 470);
        var grid = new Grid { Margin = new Thickness(14) };
        for (int i = 0; i < 13; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(145) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var mats = materialNames.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (mats.Count == 0) mats.AddRange(["hull_gray", "hull_dark", "glow_cyan", "glow_amber"]);

        var addIntakesCb = new CheckBox { Content = "Generate Air Intakes", IsChecked = true, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 4) };
        Grid.SetRow(addIntakesCb, 0); Grid.SetColumn(addIntakesCb, 0); Grid.SetColumnSpan(addIntakesCb, 2);
        grid.Children.Add(addIntakesCb);

        var intakeStyle = new ComboBox { ItemsSource = Enum.GetValues<Core.Modes.IntakeStyle>(), SelectedItem = Core.Modes.IntakeStyle.CaretStealth, Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 1, "Intake Style:", intakeStyle);
        var intakePlace = new ComboBox { ItemsSource = Enum.GetValues<Core.Modes.IntakePlacement>(), SelectedItem = Core.Modes.IntakePlacement.SideFlanks, Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 2, "Intake Placement:", intakePlace);
        var intakeLen = AddLabeledTextBox(grid, 3, "Intake Length (m):", "3.2");

        var addNozzlesCb = new CheckBox { Content = "Generate Variable-Geometry Vectoring Nozzles", IsChecked = true, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 4) };
        Grid.SetRow(addNozzlesCb, 4); Grid.SetColumn(addNozzlesCb, 0); Grid.SetColumnSpan(addNozzlesCb, 2);
        grid.Children.Add(addNozzlesCb);

        var nozzleStyle = new ComboBox { ItemsSource = Enum.GetValues<Core.Modes.NozzleStyle>(), SelectedItem = Core.Modes.NozzleStyle.Stealth2DPaddles, Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 5, "Nozzle Type:", nozzleStyle);
        var engLayout = new ComboBox { ItemsSource = Enum.GetValues<Core.Modes.EngineMountLayout>(), SelectedItem = Core.Modes.EngineMountLayout.TwinPair, Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 6, "Engine Layout:", engLayout);
        var vecPitch = AddLabeledTextBox(grid, 7, "Vector Pitch (°):", "0");
        var glowCombo = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("glow_cyan") ? "glow_cyan" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 8, "Afterburner Glow:", glowCombo);

        var plumeCb = new CheckBox { Content = "Include Glowing Afterburner Plume", IsChecked = true, Margin = new Thickness(0, 6, 0, 4) };
        Grid.SetRow(plumeCb, 9); Grid.SetColumn(plumeCb, 0); Grid.SetColumnSpan(plumeCb, 2);
        grid.Children.Add(plumeCb);

        AddOkCancel(grid, 11, win);
        win.Content = grid;

        if (win.ShowDialog() == true)
        {
            var result = new List<TdcadElement>();
            if (addIntakesCb.IsChecked == true)
            {
                var iSpec = new Core.Modes.IntakeSpec
                {
                    Style = intakeStyle.SelectedItem is Core.Modes.IntakeStyle s ? s : Core.Modes.IntakeStyle.CaretStealth,
                    Placement = intakePlace.SelectedItem is Core.Modes.IntakePlacement p ? p : Core.Modes.IntakePlacement.SideFlanks,
                    Length = System.Math.Max(1.0, ParseD(intakeLen.Text, 3.2))
                };
                result.AddRange(Core.Modes.AircraftPropulsionAndTailBuilder.BuildIntakes(iSpec, mounts));
            }
            if (addNozzlesCb.IsChecked == true)
            {
                var nSpec = new Core.Modes.NozzleSpec
                {
                    Style = nozzleStyle.SelectedItem is Core.Modes.NozzleStyle ns ? ns : Core.Modes.NozzleStyle.CircularVectoring,
                    Layout = engLayout.SelectedItem is Core.Modes.EngineMountLayout el ? el : Core.Modes.EngineMountLayout.TwinPair,
                    VectorPitchDeg = System.Math.Clamp(ParseD(vecPitch.Text, 0), -22, 22),
                    IncludeAfterburnerPlume = plumeCb.IsChecked == true,
                    GlowMaterial = glowCombo.SelectedItem?.ToString() ?? "glow_cyan"
                };
                result.AddRange(Core.Modes.AircraftPropulsionAndTailBuilder.BuildNozzles(nSpec, mounts));
            }
            return result.Count > 0 ? result : null;
        }
        return null;
    }

    public static List<TdcadElement>? ShowTailAndCanardsDialog(
        Window owner,
        IEnumerable<string> materialNames,
        Dictionary<string, Vec3> mounts)
    {
        var win = CreateBaseDialog(owner, "Tail Stabilizers, Canards & Strakes", 420, 380);
        var grid = new Grid { Margin = new Thickness(14) };
        for (int i = 0; i < 10; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var mats = materialNames.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (mats.Count == 0) mats.Add("hull_gray");

        var tailStyle = new ComboBox { ItemsSource = Enum.GetValues<Core.Modes.TailStyle>(), SelectedItem = Core.Modes.TailStyle.TwinCant, Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 0, "Tail Layout:", tailStyle);
        var finH = AddLabeledTextBox(grid, 1, "Fin Height (m):", "2.2");
        var cantDeg = AddLabeledTextBox(grid, 2, "Cant / V-Angle (°):", "22");
        var matCombo = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("hull_gray") ? "hull_gray" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 3, "Main Material:", matCombo);

        var horizCb = new CheckBox { Content = "Include Horizontal Stabilators (for Twin/Single)", IsChecked = true, Margin = new Thickness(0, 6, 0, 2) };
        Grid.SetRow(horizCb, 4); Grid.SetColumn(horizCb, 0); Grid.SetColumnSpan(horizCb, 2);
        grid.Children.Add(horizCb);

        var canardsCb = new CheckBox { Content = "Include Forward Canards (L + R)", IsChecked = false, Margin = new Thickness(0, 4, 0, 2) };
        Grid.SetRow(canardsCb, 5); Grid.SetColumn(canardsCb, 0); Grid.SetColumnSpan(canardsCb, 2);
        grid.Children.Add(canardsCb);

        var strakesCb = new CheckBox { Content = "Include Ventral Stability Strakes (L + R)", IsChecked = false, Margin = new Thickness(0, 4, 0, 4) };
        Grid.SetRow(strakesCb, 6); Grid.SetColumn(strakesCb, 0); Grid.SetColumnSpan(strakesCb, 2);
        grid.Children.Add(strakesCb);

        AddOkCancel(grid, 8, win);
        win.Content = grid;

        if (win.ShowDialog() == true)
        {
            var spec = new Core.Modes.TailSpec
            {
                Style = tailStyle.SelectedItem is Core.Modes.TailStyle ts ? ts : Core.Modes.TailStyle.TwinCant,
                FinHeight = System.Math.Max(0.8, ParseD(finH.Text, 2.2)),
                CantDeg = System.Math.Clamp(ParseD(cantDeg.Text, 22), 0, 62),
                IncludeHorizStabilators = horizCb.IsChecked == true,
                IncludeCanards = canardsCb.IsChecked == true,
                IncludeVentralStrakes = strakesCb.IsChecked == true,
                MainMaterial = matCombo.SelectedItem?.ToString() ?? "hull_gray"
            };
            return Core.Modes.AircraftPropulsionAndTailBuilder.BuildTailAndStabilizers(spec, mounts);
        }
        return null;
    }

    public static (List<TdcadElement> Elements, string Status)? ShowOrdnanceAndGearDialog(
        Window owner,
        Dictionary<string, Vec3> mounts,
        BBox existingBounds)
    {
        var win = CreateBaseDialog(owner, "Ordnance Pylons & Landing Gear Studio", 450, 430);
        var grid = new Grid { Margin = new Thickness(14) };
        for (int i = 0; i < 11; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(145) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var addOrdCb = new CheckBox { Content = "Generate Weapon Pylons & Ordnance", IsChecked = true, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 4) };
        Grid.SetRow(addOrdCb, 0); Grid.SetColumn(addOrdCb, 0); Grid.SetColumnSpan(addOrdCb, 2);
        grid.Children.Add(addOrdCb);

        var ordType = new ComboBox { ItemsSource = Enum.GetValues<Core.Modes.OrdnanceType>(), SelectedItem = Core.Modes.OrdnanceType.AirToAirMissiles, Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 1, "Ordnance Store:", ordType);

        var wingPylonsCb = new CheckBox { Content = "Underwing Pylon Pair (L + R)", IsChecked = true, Margin = new Thickness(18, 2, 0, 2) };
        Grid.SetRow(wingPylonsCb, 2); Grid.SetColumn(wingPylonsCb, 0); Grid.SetColumnSpan(wingPylonsCb, 2);
        grid.Children.Add(wingPylonsCb);

        var centerPylonCb = new CheckBox { Content = "Centerline Belly Pylon", IsChecked = true, Margin = new Thickness(18, 2, 0, 6) };
        Grid.SetRow(centerPylonCb, 3); Grid.SetColumn(centerPylonCb, 0); Grid.SetColumnSpan(centerPylonCb, 2);
        grid.Children.Add(centerPylonCb);

        var addGearCb = new CheckBox { Content = "Generate Landing Gear (Retracted & Deployed Layers)", IsChecked = true, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 4) };
        Grid.SetRow(addGearCb, 4); Grid.SetColumn(addGearCb, 0); Grid.SetColumnSpan(addGearCb, 2);
        grid.Children.Add(addGearCb);

        var gearStyle = new ComboBox { ItemsSource = Enum.GetValues<Core.Modes.LandingGearStyle>(), SelectedItem = Core.Modes.LandingGearStyle.Tricycle, Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 5, "Gear Configuration:", gearStyle);

        var wheelRad = AddLabeledTextBox(grid, 6, "Wheel Radius (m):", "0.34");

        var (_, previewReport) = Core.Modes.AircraftOrdnanceAndGearBuilder.BuildLandingGear(new Core.Modes.LandingGearSpec(), mounts, existingBounds);
        var clearanceText = new TextBlock
        {
            Text = previewReport.Summary,
            FontSize = 11.5,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 4)
        };
        Grid.SetRow(clearanceText, 7); Grid.SetColumn(clearanceText, 0); Grid.SetColumnSpan(clearanceText, 2);
        grid.Children.Add(clearanceText);

        AddOkCancel(grid, 9, win);
        win.Content = grid;

        if (win.ShowDialog() == true)
        {
            var els = new List<TdcadElement>();
            string status = "";
            if (addOrdCb.IsChecked == true)
            {
                var oSpec = new Core.Modes.OrdnanceSpec
                {
                    Loadout = ordType.SelectedItem is Core.Modes.OrdnanceType ot ? ot : Core.Modes.OrdnanceType.AirToAirMissiles,
                    IncludeUnderwingPair = wingPylonsCb.IsChecked == true,
                    IncludeCenterline = centerPylonCb.IsChecked == true
                };
                els.AddRange(Core.Modes.AircraftOrdnanceAndGearBuilder.BuildOrdnancePylons(oSpec, mounts));
                status = $"Added {oSpec.Loadout} pylons";
            }
            if (addGearCb.IsChecked == true)
            {
                var gSpec = new Core.Modes.LandingGearSpec
                {
                    Style = gearStyle.SelectedItem is Core.Modes.LandingGearStyle gs ? gs : Core.Modes.LandingGearStyle.Tricycle,
                    WheelRadius = System.Math.Max(0.16, ParseD(wheelRad.Text, 0.34)),
                    IncludeRetractedBayDoors = true
                };
                var (gearEls, report) = Core.Modes.AircraftOrdnanceAndGearBuilder.BuildLandingGear(gSpec, mounts, existingBounds);
                els.AddRange(gearEls);
                status = string.IsNullOrEmpty(status) ? report.Summary : $"{status} + {report.Summary}";
            }
            return els.Count > 0 ? (els, status) : null;
        }
        return null;
    }

    private static Window CreateBaseDialog(Window owner, string title, double width, double height) => new()
    {
        Owner = owner,
        Title = title,
        Width = width,
        Height = height,
        WindowStartupLocation = WindowStartupLocation.CenterOwner,
        ResizeMode = ResizeMode.NoResize
    };

    private static TextBox AddLabeledTextBox(Grid grid, int row, string label, string initial)
    {
        var tb = new TextBox { Text = initial, Margin = new Thickness(0, 4, 0, 4) };
        AddRowControl(grid, row, label, tb);
        return tb;
    }

    private static void AddRowControl(Grid grid, int row, string label, UIElement ctrl)
    {
        var lbl = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 8, 4) };
        Grid.SetRow(lbl, row); Grid.SetColumn(lbl, 0);
        grid.Children.Add(lbl);
        Grid.SetRow(ctrl, row); Grid.SetColumn(ctrl, 1);
        grid.Children.Add(ctrl);
    }

    private static void AddOkCancel(Grid grid, int row, Window win)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        var ok = new Button { Content = "OK", Width = 80, IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "Cancel", Width = 80, IsCancel = true };
        ok.Click += (_, _) => { win.DialogResult = true; win.Close(); };
        sp.Children.Add(ok);
        sp.Children.Add(cancel);
        Grid.SetRow(sp, row); Grid.SetColumn(sp, 0); Grid.SetColumnSpan(sp, 2);
        grid.Children.Add(sp);
    }

    private static double ParseD(string s, double fallback = 0) =>
        double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fallback;
}
