using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Tdcad.App.Rendering;
using Tdcad.Core.Document;
using Tdcad.Core.Export;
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

        AttachScrollableContentWithOkCancel(win, grid);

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

        AttachScrollableContentWithOkCancel(win, grid);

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

        AttachScrollableContentWithOkCancel(win, grid);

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

        AttachScrollableContentWithOkCancel(win, grid);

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

    public static BlenderExportOptions? ShowBlenderExportDialog(
        Window owner,
        string? savedBlenderPath,
        string? savedRenderEngine)
    {
        var win = CreateBaseDialog(owner, "Export Blender Scene (.blend)", 480, 420);
        var grid = new Grid { Margin = new Thickness(14) };
        for (int i = 0; i < 11; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var initialEngine = Enum.TryParse<BlenderRenderEngine>(savedRenderEngine, true, out var parsedEngine)
            ? parsedEngine
            : BlenderRenderEngine.Cycles;

        var engineCombo = new ComboBox
        {
            ItemsSource = new[] { "Cycles (Path Traced)", "EEVEE (Real-Time)" },
            SelectedIndex = initialEngine == BlenderRenderEngine.Eevee ? 1 : 0,
            Margin = new Thickness(0, 4, 0, 4)
        };
        AddRowControl(grid, 0, "Render Engine:", engineCombo);

        var splitLayerCb = new CheckBox
        {
            Content = "Organize TDCAD Layers into Blender Collections",
            IsChecked = true,
            Margin = new Thickness(0, 8, 0, 2)
        };
        Grid.SetRow(splitLayerCb, 1); Grid.SetColumn(splitLayerCb, 0); Grid.SetColumnSpan(splitLayerCb, 2);
        grid.Children.Add(splitLayerCb);

        var studioCb = new CheckBox
        {
            Content = "Include Active Camera, 3-Point Studio Lighting & Space World",
            IsChecked = true,
            Margin = new Thickness(0, 3, 0, 2)
        };
        Grid.SetRow(studioCb, 2); Grid.SetColumn(studioCb, 0); Grid.SetColumnSpan(studioCb, 2);
        grid.Children.Add(studioCb);

        var anchorsCb = new CheckBox
        {
            Content = "Include Anchor Points (PT Empties) & Explicit Lines (3D Curves)",
            IsChecked = true,
            Margin = new Thickness(0, 3, 0, 2)
        };
        Grid.SetRow(anchorsCb, 3); Grid.SetColumn(anchorsCb, 0); Grid.SetColumnSpan(anchorsCb, 2);
        grid.Children.Add(anchorsCb);

        var packTexCb = new CheckBox
        {
            Content = "Pack Textures into .blend File (Self-Contained)",
            IsChecked = true,
            Margin = new Thickness(0, 3, 0, 2)
        };
        Grid.SetRow(packTexCb, 4); Grid.SetColumn(packTexCb, 0); Grid.SetColumnSpan(packTexCb, 2);
        grid.Children.Add(packTexCb);

        var openCb = new CheckBox
        {
            Content = "Open Exported Scene in Blender After Export",
            IsChecked = false,
            Margin = new Thickness(0, 3, 0, 8)
        };
        Grid.SetRow(openCb, 5); Grid.SetColumn(openCb, 0); Grid.SetColumnSpan(openCb, 2);
        grid.Children.Add(openCb);

        string? detected = BlenderExporter.DetectBlenderExecutable(savedBlenderPath);

        var exePanel = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
        var browseBtn = new Button { Content = "Browse...", Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(6, 0, 0, 0) };
        DockPanel.SetDock(browseBtn, Dock.Right);
        var exeBox = new TextBox { Text = detected ?? savedBlenderPath ?? "" };
        exePanel.Children.Add(browseBtn);
        exePanel.Children.Add(exeBox);
        AddRowControl(grid, 6, "Blender Binary:", exePanel);

        var statusNote = new TextBlock
        {
            FontSize = 11.5,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 4)
        };
        Grid.SetRow(statusNote, 7); Grid.SetColumn(statusNote, 0); Grid.SetColumnSpan(statusNote, 2);
        grid.Children.Add(statusNote);

        void UpdateBlenderStatus()
        {
            string? resolved = BlenderExporter.DetectBlenderExecutable(exeBox.Text);
            if (!string.IsNullOrWhiteSpace(resolved))
            {
                bool wineHost = BlenderExporter.IsWineNativeUnixBlender(resolved);
                statusNote.Text = wineHost
                    ? $"✓ Detected host Linux Blender: {resolved} (will invoke directly from Wine)"
                    : $"✓ Detected Blender: {resolved}";
                statusNote.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x4A, 0xDE, 0x80));
            }
            else
            {
                statusNote.Text = "⚠ Blender executable not found. Select the Blender binary above to write .blend files, or save as a standalone .py script in the next dialog.";
                statusNote.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xFB, 0xBF, 0x24));
            }
        }

        UpdateBlenderStatus();
        exeBox.TextChanged += (_, _) => UpdateBlenderStatus();

        browseBtn.Click += (_, _) =>
        {
            var ofd = new OpenFileDialog
            {
                Title = "Locate Blender Executable",
                Filter = "Blender Executable (blender;blender.exe)|blender;blender.exe|All Files (*.*)|*.*"
            };
            if (ofd.ShowDialog(win) == true)
            {
                string picked = ofd.FileName;
                if (BlenderExporter.IsWineNativeUnixBlender(picked))
                    picked = BlenderExporter.TryConvertWindowsPathToUnix(picked);
                exeBox.Text = picked;
            }
        };

        AttachScrollableContentWithOkCancel(win, grid);

        if (win.ShowDialog() == true)
        {
            return new BlenderExportOptions
            {
                RenderEngine = engineCombo.SelectedIndex == 1 ? BlenderRenderEngine.Eevee : BlenderRenderEngine.Cycles,
                SplitObjectsByLayer = splitLayerCb.IsChecked == true,
                IncludeCameraAndLighting = studioCb.IsChecked == true,
                IncludeAnchorsAndLines = anchorsCb.IsChecked == true,
                PackTextures = packTexCb.IsChecked == true,
                OpenInBlenderAfterExport = openCb.IsChecked == true,
                BlenderExecutablePath = string.IsNullOrWhiteSpace(exeBox.Text) ? null : exeBox.Text.Trim()
            };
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

        AttachScrollableContentWithOkCancel(win, grid);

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

        AttachScrollableContentWithOkCancel(win, grid);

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

        AttachScrollableContentWithOkCancel(win, grid);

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

        AttachScrollableContentWithOkCancel(win, grid);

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

        AttachScrollableContentWithOkCancel(win, grid);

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

        AttachScrollableContentWithOkCancel(win, grid);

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

    public static (List<TdcadElement> Elements, string Status)? ShowVehiclePropulsionDialog(
        Window owner,
        IEnumerable<string> materialNames,
        Dictionary<string, Vec3> mounts,
        BBox existingBounds)
    {
        var win = CreateBaseDialog(owner, "Vehicle Propulsion & Running Gear Studio", 470, 520);
        var grid = new Grid { Margin = new Thickness(14) };
        for (int i = 0; i < 14; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(165) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var mats = materialNames.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (mats.Count == 0) mats.AddRange(["glow_cyan", "glow_amber", "hull_dark", "hull_gray"]);

        var typeCombo = new ComboBox
        {
            ItemsSource = Enum.GetValues<Core.Modes.VehiclePropulsionType>(),
            SelectedItem = Core.Modes.VehiclePropulsionType.TrackedWithAxles,
            Margin = new Thickness(0, 3, 0, 3)
        };
        AddRowControl(grid, 0, "Propulsion System:", typeCombo);

        var wheelsBox = AddLabeledTextBox(grid, 1, "Road Wheels / Axles:", "5");
        var rollersBox = AddLabeledTextBox(grid, 2, "Return Rollers (Treads):", "3");
        var radBox = AddLabeledTextBox(grid, 3, "Wheel Radius (m):", "0.42");
        var widthBox = AddLabeledTextBox(grid, 4, "Track / Tire Width (m):", "0.62");
        var sagBox = AddLabeledTextBox(grid, 5, "Top-Run Track Sag (m):", "0.05");
        var steerBox = AddLabeledTextBox(grid, 6, "Front Steer / Artic (°,m):", "0 0");

        var glowCombo = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("glow_cyan") ? "glow_cyan" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 7, "Hover/Grav/Mag Glow:", glowCombo);

        var axlesCb = new CheckBox { Content = "Include Transverse Axles & Hubs (Wheels / Treads)", IsChecked = true, Margin = new Thickness(0, 6, 0, 2) };
        Grid.SetRow(axlesCb, 8); Grid.SetColumn(axlesCb, 0); Grid.SetColumnSpan(axlesCb, 2);
        grid.Children.Add(axlesCb);

        var skirtsCb = new CheckBox { Content = "Include Armored Side Skirts / Wheel Fenders", IsChecked = true, Margin = new Thickness(0, 2, 0, 2) };
        Grid.SetRow(skirtsCb, 9); Grid.SetColumn(skirtsCb, 0); Grid.SetColumnSpan(skirtsCb, 2);
        grid.Children.Add(skirtsCb);

        var subLinkCb = new CheckBox { Content = "Use Inline #track_link_shoe Sub-Model for Treads", IsChecked = true, Margin = new Thickness(0, 2, 0, 4) };
        Grid.SetRow(subLinkCb, 10); Grid.SetColumn(subLinkCb, 0); Grid.SetColumnSpan(subLinkCb, 2);
        grid.Children.Add(subLinkCb);

        var hintText = new TextBlock
        {
            Text = "Tip: Pick 'TrackWheelsAndAxlesOnly' to place/rearrange wheels & axles first, then use 'Wrap Treads Around Existing Wheels'!",
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 4)
        };
        Grid.SetRow(hintText, 11); Grid.SetColumn(hintText, 0); Grid.SetColumnSpan(hintText, 2);
        grid.Children.Add(hintText);

        AttachScrollableContentWithOkCancel(win, grid);

        if (win.ShowDialog() == true)
        {
            var steerParts = steerBox.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            double steer = steerParts.Length >= 1 ? ParseD(steerParts[0], 0) : 0;
            double artic = steerParts.Length >= 2 ? ParseD(steerParts[1], 0) : 0;

            var spec = new Core.Modes.VehiclePropulsionSpec
            {
                Type = typeCombo.SelectedItem is Core.Modes.VehiclePropulsionType pt ? pt : Core.Modes.VehiclePropulsionType.TrackedWithAxles,
                RoadWheelsOrAxles = System.Math.Clamp((int)ParseD(wheelsBox.Text, 5), 2, 10),
                ReturnRollers = System.Math.Clamp((int)ParseD(rollersBox.Text, 3), 0, 5),
                WheelRadius = System.Math.Max(0.20, ParseD(radBox.Text, 0.42)),
                TrackOrTireWidth = System.Math.Max(0.22, ParseD(widthBox.Text, 0.62)),
                TopRunSag = System.Math.Clamp(ParseD(sagBox.Text, 0.05), 0.0, 0.25),
                FrontWheelSteerDeg = System.Math.Clamp(steer, -35, 35),
                SuspensionArticulation = System.Math.Clamp(artic, -0.25, 0.25),
                IncludeAxles = axlesCb.IsChecked == true,
                IncludeSideSkirtsOrFenders = skirtsCb.IsChecked == true,
                UseSubmodelTrackLink = subLinkCb.IsChecked == true,
                GlowMaterial = glowCombo.SelectedItem?.ToString() ?? "glow_cyan"
            };
            var (els, mob) = Core.Modes.VehiclePropulsionBuilder.Build(spec, mounts, existingBounds);
            return (els, mob.Summary);
        }
        return null;
    }

    public static Core.Modes.TreadWrapOptions? ShowWrapTreadsDialog(Window owner, int detectedWheelCount)
    {
        var win = CreateBaseDialog(owner, "Intelligent Tread Wrapper (Wrap Around Wheels)", 440, 370);
        var grid = new Grid { Margin = new Thickness(14) };
        for (int i = 0; i < 10; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(155) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var banner = new TextBlock
        {
            Text = detectedWheelCount >= 2
                ? $"✓ Detected {detectedWheelCount} wheel CYL elements — will compute outer-tangent convex hull & wrap segmented track links around every wheel!"
                : "No wheel CYL elements detected yet. Place wheels/axles first (or select wheel CYL lines) before wrapping treads.",
            FontSize = 11.5,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8)
        };
        Grid.SetRow(banner, 0); Grid.SetColumn(banner, 0); Grid.SetColumnSpan(banner, 2);
        grid.Children.Add(banner);

        var widthBox = AddLabeledTextBox(grid, 1, "Track Width (m):", "0.64");
        var thickBox = AddLabeledTextBox(grid, 2, "Link Thickness (m):", "0.11");
        var pitchBox = AddLabeledTextBox(grid, 3, "Link Pitch (m):", "0.28");
        var sagBox = AddLabeledTextBox(grid, 4, "Top-Run Sag (m):", "0.05");

        var subCb = new CheckBox { Content = "Use Inline #track_link_shoe Sub-Model (Recommended)", IsChecked = true, Margin = new Thickness(0, 6, 0, 2) };
        Grid.SetRow(subCb, 5); Grid.SetColumn(subCb, 0); Grid.SetColumnSpan(subCb, 2);
        grid.Children.Add(subCb);

        var skirtCb = new CheckBox { Content = "Also Add Armored Ballistic Side Skirts", IsChecked = false, Margin = new Thickness(0, 4, 0, 4) };
        Grid.SetRow(skirtCb, 6); Grid.SetColumn(skirtCb, 0); Grid.SetColumnSpan(skirtCb, 2);
        grid.Children.Add(skirtCb);

        AttachScrollableContentWithOkCancel(win, grid);

        if (win.ShowDialog() == true)
        {
            return new Core.Modes.TreadWrapOptions
            {
                TrackWidth = System.Math.Max(0.20, ParseD(widthBox.Text, 0.64)),
                LinkThickness = System.Math.Max(0.04, ParseD(thickBox.Text, 0.11)),
                LinkPitch = System.Math.Max(0.10, ParseD(pitchBox.Text, 0.28)),
                TopRunSag = System.Math.Clamp(ParseD(sagBox.Text, 0.05), 0.0, 0.25),
                UseSubmodelLink = subCb.IsChecked == true,
                IncludeSideSkirts = skirtCb.IsChecked == true
            };
        }
        return null;
    }

    public static List<TdcadElement>? ShowVehicleTurretDialog(
        Window owner,
        IEnumerable<string> materialNames,
        Vec3? turretMount)
    {
        var win = CreateBaseDialog(owner, "Vehicle Turret & Cannon Studio", 430, 415);
        var grid = new Grid { Margin = new Thickness(14) };
        for (int i = 0; i < 11; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(145) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var mats = materialNames.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (mats.Count == 0) mats.AddRange(["hull_gray", "hull_dark", "glow_cyan"]);

        var styleCombo = new ComboBox { ItemsSource = Enum.GetValues<Core.Modes.VehicleTurretStyle>(), SelectedItem = Core.Modes.VehicleTurretStyle.MainBattleCannon, Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 0, "Turret Style:", styleCombo);
        var bLen = AddLabeledTextBox(grid, 1, "Barrel Length (m):", "3.8");
        var elev = AddLabeledTextBox(grid, 2, "Gun Elevation (°):", "0");
        var yaw = AddLabeledTextBox(grid, 3, "Turret Yaw (°):", "0");
        var matCombo = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("hull_gray") ? "hull_gray" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 4, "Armor Material:", matCombo);

        var smokeCb = new CheckBox { Content = "Include Smoke Grenade Dischargers (2x3)", IsChecked = true, Margin = new Thickness(0, 6, 0, 2) };
        Grid.SetRow(smokeCb, 5); Grid.SetColumn(smokeCb, 0); Grid.SetColumnSpan(smokeCb, 2);
        grid.Children.Add(smokeCb);

        var pintleCb = new CheckBox { Content = "Include Roof Pintle MG Mount", IsChecked = true, Margin = new Thickness(0, 2, 0, 2) };
        Grid.SetRow(pintleCb, 6); Grid.SetColumn(pintleCb, 0); Grid.SetColumnSpan(pintleCb, 2);
        grid.Children.Add(pintleCb);

        var cupolaCb = new CheckBox { Content = "Include Commander Cupola & Periscope", IsChecked = true, Margin = new Thickness(0, 2, 0, 4) };
        Grid.SetRow(cupolaCb, 7); Grid.SetColumn(cupolaCb, 0); Grid.SetColumnSpan(cupolaCb, 2);
        grid.Children.Add(cupolaCb);

        AttachScrollableContentWithOkCancel(win, grid);

        if (win.ShowDialog() == true)
        {
            var spec = new Core.Modes.VehicleTurretSpec
            {
                Style = styleCombo.SelectedItem is Core.Modes.VehicleTurretStyle ts ? ts : Core.Modes.VehicleTurretStyle.MainBattleCannon,
                MountPos = turretMount ?? new Vec3(0, 1.55, 0.25),
                BarrelLength = System.Math.Max(1.2, ParseD(bLen.Text, 3.8)),
                GunElevationDeg = System.Math.Clamp(ParseD(elev.Text, 0), -12, 50),
                TurretYawDeg = ParseD(yaw.Text, 0),
                IncludeSmokeDischargers = smokeCb.IsChecked == true,
                IncludeRoofPintle = pintleCb.IsChecked == true,
                IncludeCupola = cupolaCb.IsChecked == true,
                ArmorMaterial = matCombo.SelectedItem?.ToString() ?? "hull_gray"
            };
            return Core.Modes.VehicleTurretAndDetailBuilder.BuildTurret(spec);
        }
        return null;
    }

    public static List<TdcadElement>? ShowVehicleArmorAndInteriorDialog(
        Window owner,
        Dictionary<string, Vec3> mounts)
    {
        var win = CreateBaseDialog(owner, "ERA Armor, Stowage & Crew Interior Studio", 440, 380);
        var grid = new Grid { Margin = new Thickness(14) };
        for (int i = 0; i < 10; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(155) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var glacisEraCb = new CheckBox { Content = "Sloped Front Glacis ERA Reactive Armor Bricks", IsChecked = true, Margin = new Thickness(0, 3, 0, 2) };
        Grid.SetRow(glacisEraCb, 0); Grid.SetColumn(glacisEraCb, 0); Grid.SetColumnSpan(glacisEraCb, 2);
        grid.Children.Add(glacisEraCb);

        var sideEraCb = new CheckBox { Content = "Hull Flank ERA Reactive Armor Tiles (L + R)", IsChecked = true, Margin = new Thickness(0, 2, 0, 4) };
        Grid.SetRow(sideEraCb, 1); Grid.SetColumn(sideEraCb, 0); Grid.SetColumnSpan(sideEraCb, 2);
        grid.Children.Add(sideEraCb);

        var colsBox = AddLabeledTextBox(grid, 2, "Glacis ERA Columns:", "5");
        var slopeBox = AddLabeledTextBox(grid, 3, "Glacis Slope (°):", "28");

        var stowCb = new CheckBox { Content = "Stowage Rack, Jerrycans, Tow Hooks & Mudguards", IsChecked = true, Margin = new Thickness(0, 8, 0, 2) };
        Grid.SetRow(stowCb, 4); Grid.SetColumn(stowCb, 0); Grid.SetColumnSpan(stowCb, 2);
        grid.Children.Add(stowCb);

        var crewCb = new CheckBox { Content = "Interior Crew Compartment (Driver/Gunner/Cmdr + Engine + Ammo)", IsChecked = true, Margin = new Thickness(0, 6, 0, 4) };
        Grid.SetRow(crewCb, 5); Grid.SetColumn(crewCb, 0); Grid.SetColumnSpan(crewCb, 2);
        grid.Children.Add(crewCb);

        var tip = new TextBlock
        {
            Text = "Tip: Toggle 'outer_hull' to Cutaway in Materials & Layers to inspect the interior crew & engine!",
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 4)
        };
        Grid.SetRow(tip, 6); Grid.SetColumn(tip, 0); Grid.SetColumnSpan(tip, 2);
        grid.Children.Add(tip);

        AttachScrollableContentWithOkCancel(win, grid);

        if (win.ShowDialog() == true)
        {
            var spec = new Core.Modes.VehicleEraAndStowageSpec
            {
                IncludeGlacisEra = glacisEraCb.IsChecked == true,
                IncludeSideEra = sideEraCb.IsChecked == true,
                EraColumns = System.Math.Clamp((int)ParseD(colsBox.Text, 5), 2, 9),
                GlacisSlopeDeg = System.Math.Clamp(ParseD(slopeBox.Text, 28), 0, 65),
                IncludeStowageAndHardware = stowCb.IsChecked == true,
                IncludeInteriorCrew = crewCb.IsChecked == true
            };
            var els = Core.Modes.VehicleTurretAndDetailBuilder.BuildEraAndStowage(spec, mounts);
            return els.Count > 0 ? els : null;
        }
        return null;
    }

    public static (List<TdcadElement> Elements, string Status)? ShowMechWeaponsDialog(
        Window owner,
        IEnumerable<string> materialNames,
        Dictionary<string, Vec3> mounts)
    {
        var win = CreateBaseDialog(owner, "Mech External Weapons Studio (BattleTech Loadouts)", 480, 490);
        var grid = new Grid();
        for (int i = 0; i < 11; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var mats = materialNames.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (mats.Count == 0) mats.AddRange(["hull_gray", "hull_dark", "accent_orange", "glow_cyan"]);

        var weapCombo = new ComboBox { ItemsSource = Enum.GetValues<Core.Modes.MechWeaponType>(), SelectedItem = Core.Modes.MechWeaponType.ShoulderLrmPod, Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 0, "Weapon System:", weapCombo);

        var slotCombo = new ComboBox { ItemsSource = Enum.GetValues<Core.Modes.MechMountSlot>(), SelectedItem = Core.Modes.MechMountSlot.ShouldersBoth, Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 1, "Hardpoint Slot:", slotCombo);

        var scaleBox = AddLabeledTextBox(grid, 2, "Weapon Scale (0.5–2.0):", "1.0");
        var pitchBox = AddLabeledTextBox(grid, 3, "Elevation Pitch (°):", "0");

        var armorMat = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("hull_gray") ? "hull_gray" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 4, "Housing Armor Mat:", armorMat);

        var gunMat = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("hull_dark") ? "hull_dark" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 5, "Barrel / Receiver Mat:", gunMat);

        var glowMat = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("glow_cyan") ? "glow_cyan" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 6, "Plasma / Laser Glow:", glowMat);

        var shieldCb = new CheckBox { Content = "Include Forearm Battle-Shield (for ArmoredBattleFist)", IsChecked = true, Margin = new Thickness(0, 6, 0, 4) };
        Grid.SetRow(shieldCb, 7); Grid.SetColumn(shieldCb, 0); Grid.SetColumnSpan(shieldCb, 2);
        grid.Children.Add(shieldCb);

        int mechMountCount = mounts.Keys.Count(k => k.StartsWith("mount_", StringComparison.OrdinalIgnoreCase));
        var tip = new TextBlock
        {
            Text = mechMountCount > 0
                ? $"Detected {mechMountCount} bolt-on hardpoint PT mounts — weapons will auto-snap cleanly onto shoulders, arms, or dorsal head!"
                : "No PT mounts detected yet — weapons will place at standard 11m BattleMech coordinates. Generate a Mech Chassis first for auto-snap!",
            FontSize = 11.5,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 4)
        };
        Grid.SetRow(tip, 8); Grid.SetColumn(tip, 0); Grid.SetColumnSpan(tip, 2);
        grid.Children.Add(tip);

        AttachScrollableContentWithOkCancel(win, grid);

        if (win.ShowDialog() == true)
        {
            var spec = new Core.Modes.MechWeaponSpec
            {
                WeaponType = weapCombo.SelectedItem is Core.Modes.MechWeaponType wt ? wt : Core.Modes.MechWeaponType.ShoulderLrmPod,
                MountSlot = slotCombo.SelectedItem is Core.Modes.MechMountSlot ms ? ms : Core.Modes.MechMountSlot.ShouldersBoth,
                Scale = System.Math.Clamp(ParseD(scaleBox.Text, 1.0), 0.4, 2.5),
                PitchDeg = System.Math.Clamp(ParseD(pitchBox.Text, 0.0), -45, 65),
                IncludeShieldOnFist = shieldCb.IsChecked == true,
                ArmorMaterial = armorMat.SelectedItem?.ToString() ?? "hull_gray",
                GunMaterial = gunMat.SelectedItem?.ToString() ?? "hull_dark",
                GlowMaterial = glowMat.SelectedItem?.ToString() ?? "glow_cyan"
            };
            var els = Core.Modes.MechWeaponAndArmorBuilder.BuildExternalWeapons(spec, mounts);
            return (els, $"Mounted {spec.WeaponType} on {spec.MountSlot} ({els.Count} lines)");
        }
        return null;
    }

    public static (List<TdcadElement> Elements, string Status)? ShowMechSystemsDialog(
        Window owner,
        IEnumerable<string> materialNames,
        Dictionary<string, Vec3> mounts)
    {
        var win = CreateBaseDialog(owner, "Internal Missile Bays, Jump Jets & Heatsinks", 480, 520);
        var grid = new Grid();
        for (int i = 0; i < 14; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(165) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var mats = materialNames.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (mats.Count == 0) mats.AddRange(["hull_gray", "hull_dark", "accent_orange", "glow_cyan"]);

        var baysHdr = new TextBlock { Text = "Internal Torso Missile Bays (Toggleable Open / Closed)", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 4) };
        Grid.SetRow(baysHdr, 0); Grid.SetColumn(baysHdr, 0); Grid.SetColumnSpan(baysHdr, 2);
        grid.Children.Add(baysHdr);

        var ltBayCb = new CheckBox { Content = "Left Torso Internal Missile Bay (mount_torso_L)", IsChecked = true, Margin = new Thickness(0, 2, 0, 2) };
        Grid.SetRow(ltBayCb, 1); Grid.SetColumn(ltBayCb, 0); Grid.SetColumnSpan(ltBayCb, 2);
        grid.Children.Add(ltBayCb);

        var rtBayCb = new CheckBox { Content = "Right Torso Internal Missile Bay (mount_torso_R)", IsChecked = true, Margin = new Thickness(0, 2, 0, 2) };
        Grid.SetRow(rtBayCb, 2); Grid.SetColumn(rtBayCb, 0); Grid.SetColumnSpan(rtBayCb, 2);
        grid.Children.Add(rtBayCb);

        var ctBayCb = new CheckBox { Content = "Center Torso Internal Missile Bay (mount_torso_center)", IsChecked = false, Margin = new Thickness(0, 2, 0, 4) };
        Grid.SetRow(ctBayCb, 3); Grid.SetColumn(ctBayCb, 0); Grid.SetColumnSpan(ctBayCb, 2);
        grid.Children.Add(ctBayCb);

        var tubesBox = AddLabeledTextBox(grid, 4, "Tubes per Bay (4–20):", "6");

        var sysHdr = new TextBlock { Text = "Dorsal Jump Jets, Heatsinks & Sensors", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 4) };
        Grid.SetRow(sysHdr, 5); Grid.SetColumn(sysHdr, 0); Grid.SetColumnSpan(sysHdr, 2);
        grid.Children.Add(sysHdr);

        var jetsCb = new CheckBox { Content = "Dorsal Jump-Jet Thruster Pack (mount_back_jets)", IsChecked = true, Margin = new Thickness(0, 2, 0, 2) };
        Grid.SetRow(jetsCb, 6); Grid.SetColumn(jetsCb, 0); Grid.SetColumnSpan(jetsCb, 2);
        grid.Children.Add(jetsCb);

        var jetCountBox = AddLabeledTextBox(grid, 7, "Jump Jet Nozzles (2/4):", "4");

        var hsCb = new CheckBox { Content = "Double Heatsink Radiator Fin Arrays (L + R)", IsChecked = true, Margin = new Thickness(0, 4, 0, 2) };
        Grid.SetRow(hsCb, 8); Grid.SetColumn(hsCb, 0); Grid.SetColumnSpan(hsCb, 2);
        grid.Children.Add(hsCb);

        var mastCb = new CheckBox { Content = "Tactical Radar / ECM Sensor Mast + Whip Antenna", IsChecked = true, Margin = new Thickness(0, 2, 0, 2) };
        Grid.SetRow(mastCb, 9); Grid.SetColumn(mastCb, 0); Grid.SetColumnSpan(mastCb, 2);
        grid.Children.Add(mastCb);

        var cageCb = new CheckBox { Content = "Reinforced Cockpit Roll-Cage & Brow Guard", IsChecked = true, Margin = new Thickness(0, 2, 0, 4) };
        Grid.SetRow(cageCb, 10); Grid.SetColumn(cageCb, 0); Grid.SetColumnSpan(cageCb, 2);
        grid.Children.Add(cageCb);

        var scaleBox = AddLabeledTextBox(grid, 11, "System Scale (0.5–2.0):", "1.0");
        var glowMat = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("glow_cyan") ? "glow_cyan" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 12, "Thruster Glow Mat:", glowMat);

        var tip = new TextBlock
        {
            Text = "Tip: Use 'Toggle Internal Missile Bays (Open ↔ Closed)' in Mode: Mechs to swing the torso bay doors open or sealed shut!",
            FontSize = 11.5,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 4)
        };
        Grid.SetRow(tip, 13); Grid.SetColumn(tip, 0); Grid.SetColumnSpan(tip, 2);
        grid.Children.Add(tip);

        AttachScrollableContentWithOkCancel(win, grid);

        if (win.ShowDialog() == true)
        {
            double sc = System.Math.Clamp(ParseD(scaleBox.Text, 1.0), 0.5, 2.2);
            var els = new List<TdcadElement>();
            var parts = new List<string>();

            if (ltBayCb.IsChecked == true || rtBayCb.IsChecked == true || ctBayCb.IsChecked == true)
            {
                var baySpec = new Core.Modes.MechInternalBaySpec
                {
                    IncludeLeftTorsoBay = ltBayCb.IsChecked == true,
                    IncludeRightTorsoBay = rtBayCb.IsChecked == true,
                    IncludeCenterTorsoBay = ctBayCb.IsChecked == true,
                    TubesPerBay = System.Math.Clamp((int)ParseD(tubesBox.Text, 6), 4, 20),
                    Scale = sc
                };
                els.AddRange(Core.Modes.MechWeaponAndArmorBuilder.BuildInternalMissileBays(baySpec, mounts));
                parts.Add($"Internal {baySpec.TubesPerBay}-tube missile bays");
            }

            if (jetsCb.IsChecked == true || hsCb.IsChecked == true || mastCb.IsChecked == true || cageCb.IsChecked == true)
            {
                var sysSpec = new Core.Modes.MechSystemsSpec
                {
                    IncludeJumpJets = jetsCb.IsChecked == true,
                    JumpJetNozzleCount = (int)ParseD(jetCountBox.Text, 4) <= 2 ? 2 : 4,
                    IncludeHeatsinkFins = hsCb.IsChecked == true,
                    IncludeSensorMast = mastCb.IsChecked == true,
                    IncludeCockpitRollCage = cageCb.IsChecked == true,
                    Scale = sc,
                    GlowMaterial = glowMat.SelectedItem?.ToString() ?? "glow_cyan"
                };
                els.AddRange(Core.Modes.MechWeaponAndArmorBuilder.BuildJumpJetsAndSystems(sysSpec, mounts));
                parts.Add("Mech dorsal systems");
            }

            return els.Count > 0 ? (els, $"Added {string.Join(" + ", parts)} ({els.Count} lines)") : null;
        }
        return null;
    }

    public static List<TdcadElement>? ShowMechConnectorDialog(
        Window owner,
        IEnumerable<string> materialNames,
        Vec3 pointA,
        Vec3 pointB)
    {
        var win = CreateBaseDialog(owner, "Route Hydraulic Piston / Armored Cable", 450, 360);
        var grid = new Grid();
        for (int i = 0; i < 8; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var mats = materialNames.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (mats.Count == 0) mats.AddRange(["hull_dark", "metal_chrome", "accent_orange"]);

        double dist = Vec3.Distance(pointA, pointB);
        var info = new TextBlock
        {
            Text = $"Spanning {dist:0.00} m from ({pointA.X:0.##}, {pointA.Y:0.##}, {pointA.Z:0.##}) → ({pointB.X:0.##}, {pointB.Y:0.##}, {pointB.Z:0.##})",
            FontSize = 11.5,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 6)
        };
        Grid.SetRow(info, 0); Grid.SetColumn(info, 0); Grid.SetColumnSpan(info, 2);
        grid.Children.Add(info);

        var modeCombo = new ComboBox
        {
            ItemsSource = new[] { "2-Stage Telescoping Hydraulic Piston", "Drooping Armored Power-Cable Bundle" },
            SelectedIndex = 0,
            Margin = new Thickness(0, 3, 0, 3)
        };
        AddRowControl(grid, 1, "Connector Type:", modeCombo);

        var radBox = AddLabeledTextBox(grid, 2, "Outer Radius (m):", "0.11");
        var droopBox = AddLabeledTextBox(grid, 3, "Cable Droop Sag (m):", "0.45");

        var barrelMat = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("hull_dark") ? "hull_dark" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 4, "Barrel / Conduit Mat:", barrelMat);

        var rodMat = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("metal_chrome") ? "metal_chrome" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 5, "Rod / Rib Accent Mat:", rodMat);

        AttachScrollableContentWithOkCancel(win, grid);

        if (win.ShowDialog() == true)
        {
            bool isCable = modeCombo.SelectedIndex == 1;
            double r = System.Math.Clamp(ParseD(radBox.Text, 0.11), 0.03, 0.5);
            double droop = System.Math.Clamp(ParseD(droopBox.Text, 0.45), 0.0, 2.5);
            return Core.Modes.MechWeaponAndArmorBuilder.BuildHydraulicOrCableConnector(
                pointA, pointB, isCable, r, droop,
                barrelMat.SelectedItem?.ToString() ?? "hull_dark",
                rodMat.SelectedItem?.ToString() ?? "metal_chrome");
        }
        return null;
    }

    public static (List<TdcadElement> Elements, string Status)? ShowStarshipEnginesAndBridgeDialog(
        Window owner,
        IEnumerable<string> materialNames,
        Dictionary<string, Vec3> mounts)
    {
        var win = CreateBaseDialog(owner, "Starship Engines & Command Bridge Studio", 480, 480);
        var grid = new Grid();
        for (int i = 0; i < 12; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(165) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var mats = materialNames.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (mats.Count == 0) mats.AddRange(["armor_white", "hull_gray", "hull_dark", "glow_cyan", "glow_amber"]);

        var addEngCb = new CheckBox { Content = "Generate Capital Propulsion Engines (mount_engines)", IsChecked = true, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 4) };
        Grid.SetRow(addEngCb, 0); Grid.SetColumn(addEngCb, 0); Grid.SetColumnSpan(addEngCb, 2);
        grid.Children.Add(addEngCb);

        var engStyle = new ComboBox { ItemsSource = Enum.GetValues<Core.Modes.StarshipEngineStyle>(), SelectedItem = Core.Modes.StarshipEngineStyle.IonClusterBank, Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 1, "Engine Architecture:", engStyle);

        var bankCols = AddLabeledTextBox(grid, 2, "Ion Cluster Cols x Rows:", "2 2");

        var addBridgeCb = new CheckBox { Content = "Generate Command Bridge Tower (mount_bridge)", IsChecked = true, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 4) };
        Grid.SetRow(addBridgeCb, 3); Grid.SetColumn(addBridgeCb, 0); Grid.SetColumnSpan(addBridgeCb, 2);
        grid.Children.Add(addBridgeCb);

        var bridgeStyle = new ComboBox { ItemsSource = Enum.GetValues<Core.Modes.StarshipBridgeStyle>(), SelectedItem = Core.Modes.StarshipBridgeStyle.TerracedImperialTower, Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 4, "Bridge Superstructure:", bridgeStyle);

        var scaleBox = AddLabeledTextBox(grid, 5, "Assembly Scale (0.5–2.5):", "1.0");
        var armorMat = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("armor_white") ? "armor_white" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 6, "Hull Armor Mat:", armorMat);
        var engGlow = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("glow_cyan") ? "glow_cyan" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 7, "Engine Plume Glow:", engGlow);
        var winGlow = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("glow_amber") ? "glow_amber" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 8, "Bridge Viewport Glow:", winGlow);

        AttachScrollableContentWithOkCancel(win, grid);

        if (win.ShowDialog() == true)
        {
            double s = System.Math.Clamp(ParseD(scaleBox.Text, 1.0), 0.4, 3.0);
            var els = new List<TdcadElement>();
            var tags = new List<string>();
            if (addEngCb.IsChecked == true)
            {
                var cr = bankCols.Text.Split([' ', ',', 'x', 'X'], StringSplitOptions.RemoveEmptyEntries);
                int cols = cr.Length > 0 ? System.Math.Clamp((int)ParseD(cr[0], 2), 1, 4) : 2;
                int rows = cr.Length > 1 ? System.Math.Clamp((int)ParseD(cr[1], 2), 1, 3) : 2;
                var eSpec = new Core.Modes.StarshipEngineSpec
                {
                    Style = engStyle.SelectedItem is Core.Modes.StarshipEngineStyle es ? es : Core.Modes.StarshipEngineStyle.IonClusterBank,
                    Scale = s,
                    Columns = cols,
                    Rows = rows,
                    ArmorMaterial = armorMat.SelectedItem?.ToString() ?? "armor_white",
                    GlowMaterial = engGlow.SelectedItem?.ToString() ?? "glow_cyan"
                };
                els.AddRange(Core.Modes.StarshipSystemsBuilder.BuildCapitalEngines(eSpec, mounts));
                tags.Add(eSpec.Style.ToString());
            }
            if (addBridgeCb.IsChecked == true)
            {
                var bSpec = new Core.Modes.StarshipBridgeSpec
                {
                    Style = bridgeStyle.SelectedItem is Core.Modes.StarshipBridgeStyle bs ? bs : Core.Modes.StarshipBridgeStyle.TerracedImperialTower,
                    Scale = s,
                    ArmorMaterial = armorMat.SelectedItem?.ToString() ?? "armor_white",
                    WindowMaterial = winGlow.SelectedItem?.ToString() ?? "glow_amber"
                };
                els.AddRange(Core.Modes.StarshipSystemsBuilder.BuildBridgeTower(bSpec, mounts));
                tags.Add(bSpec.Style.ToString());
            }
            return els.Count > 0 ? (els, $"Added {string.Join(" + ", tags)} ({els.Count} lines)") : null;
        }
        return null;
    }

    public static (List<TdcadElement> Elements, string Status)? ShowStarshipWeaponsDialog(
        Window owner,
        IEnumerable<string> materialNames,
        Dictionary<string, Vec3> mounts)
    {
        var win = CreateBaseDialog(owner, "Capital Turret Batteries & Spinal Weapons", 470, 430);
        var grid = new Grid();
        for (int i = 0; i < 10; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var mats = materialNames.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (mats.Count == 0) mats.AddRange(["hull_gray", "hull_dark", "glow_cyan"]);

        var styleCombo = new ComboBox { ItemsSource = Enum.GetValues<Core.Modes.StarshipTurretStyle>(), SelectedItem = Core.Modes.StarshipTurretStyle.QuadHeavyTurbolaser, Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 0, "Battery Type:", styleCombo);
        var scaleBox = AddLabeledTextBox(grid, 1, "Turret Scale (0.5–2.5):", "1.0");

        var dorsalCb = new CheckBox { Content = "Mount on Dorsal Turret Hardpoints (mount_dorsal_turret_1/2)", IsChecked = true, Margin = new Thickness(0, 6, 0, 2) };
        Grid.SetRow(dorsalCb, 2); Grid.SetColumn(dorsalCb, 0); Grid.SetColumnSpan(dorsalCb, 2);
        grid.Children.Add(dorsalCb);

        var broadCb = new CheckBox { Content = "Mount on Port & Starboard Broadsides (mount_broadside_L/R)", IsChecked = true, Margin = new Thickness(0, 2, 0, 2) };
        Grid.SetRow(broadCb, 3); Grid.SetColumn(broadCb, 0); Grid.SetColumnSpan(broadCb, 2);
        grid.Children.Add(broadCb);

        var ventCb = new CheckBox { Content = "Mount on Ventral Keel Hardpoint (mount_ventral_turret)", IsChecked = false, Margin = new Thickness(0, 2, 0, 4) };
        Grid.SetRow(ventCb, 4); Grid.SetColumn(ventCb, 0); Grid.SetColumnSpan(ventCb, 2);
        grid.Children.Add(ventCb);

        var armorMat = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("hull_gray") ? "hull_gray" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 5, "Turret Armor Mat:", armorMat);
        var glowMat = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("glow_cyan") ? "glow_cyan" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 6, "Weapon Glow Mat:", glowMat);

        var tip = new TextBlock
        {
            Text = "Tip: 'SpinalMacCannon' snaps directly into 'mount_prow_spine'. Enable Scale Guide to view live 3D turret firing arcs!",
            FontSize = 11.5,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 4)
        };
        Grid.SetRow(tip, 7); Grid.SetColumn(tip, 0); Grid.SetColumnSpan(tip, 2);
        grid.Children.Add(tip);

        AttachScrollableContentWithOkCancel(win, grid);

        if (win.ShowDialog() == true)
        {
            var spec = new Core.Modes.StarshipTurretSpec
            {
                Style = styleCombo.SelectedItem is Core.Modes.StarshipTurretStyle st ? st : Core.Modes.StarshipTurretStyle.QuadHeavyTurbolaser,
                Scale = System.Math.Clamp(ParseD(scaleBox.Text, 1.0), 0.4, 3.0),
                PlaceOnDorsalMounts = dorsalCb.IsChecked == true,
                PlaceOnBroadsides = broadCb.IsChecked == true,
                PlaceOnVentral = ventCb.IsChecked == true,
                ArmorMaterial = armorMat.SelectedItem?.ToString() ?? "hull_gray",
                GlowMaterial = glowMat.SelectedItem?.ToString() ?? "glow_cyan"
            };
            var els = Core.Modes.StarshipSystemsBuilder.BuildCapitalWeapons(spec, mounts);
            return els.Count > 0 ? (els, $"Installed {spec.Style} battery ({els.Count} lines)") : null;
        }
        return null;
    }

    public static (List<TdcadElement> Elements, string Status)? ShowStarshipWindowsAndRingsDialog(
        Window owner,
        IEnumerable<string> materialNames,
        BBox existingBounds,
        Dictionary<string, Vec3> mounts)
    {
        var win = CreateBaseDialog(owner, "Lit Window Strips, Hull Ribs & Rotating Habitat Ring", 490, 520);
        var grid = new Grid();
        for (int i = 0; i < 14; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var mats = materialNames.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (mats.Count == 0) mats.AddRange(["armor_white", "hull_dark", "glow_amber", "glow_cyan"]);

        double autoLen = existingBounds.IsValid && existingBounds.Size.Z > 15 ? existingBounds.Size.Z * 0.55 : 48.0;
        double autoHalfX = existingBounds.IsValid && existingBounds.Size.X > 8 ? existingBounds.Size.X * 0.48 : 14.0;

        var winCb = new CheckBox { Content = "Generate Lit Window Strips & Docking Airlocks", IsChecked = true, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 4) };
        Grid.SetRow(winCb, 0); Grid.SetColumn(winCb, 0); Grid.SetColumnSpan(winCb, 2);
        grid.Children.Add(winCb);

        var stripLenBox = AddLabeledTextBox(grid, 1, "Strip Length (m):", autoLen.ToString("0.#", CultureInfo.InvariantCulture));
        var halfBeamBox = AddLabeledTextBox(grid, 2, "Hull Wall Half-Width X:", autoHalfX.ToString("0.#", CultureInfo.InvariantCulture));
        var deckRowsBox = AddLabeledTextBox(grid, 3, "Deck Rows (1–8):", "3");
        var ribsCb = new CheckBox { Content = "Include Armored Exterior Hull Rib Cages", IsChecked = true, Margin = new Thickness(0, 2, 0, 6) };
        Grid.SetRow(ribsCb, 4); Grid.SetColumn(ribsCb, 0); Grid.SetColumnSpan(ribsCb, 2);
        grid.Children.Add(ribsCb);

        var ringCb = new CheckBox { Content = "Generate Rotating Centrifuge Habitat Ring", IsChecked = false, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 4) };
        Grid.SetRow(ringCb, 5); Grid.SetColumn(ringCb, 0); Grid.SetColumnSpan(ringCb, 2);
        grid.Children.Add(ringCb);

        var ringRadBox = AddLabeledTextBox(grid, 6, "Ring Radius (m):", "32");
        var ringSegBox = AddLabeledTextBox(grid, 7, "Ring Segments / Spokes:", "20 4");
        var ringPlaneCombo = new ComboBox
        {
            ItemsSource = new[] { "Vertical XY Ring (Around Ship Z Spine)", "Horizontal XZ Ring (Orbital Station)" },
            SelectedIndex = 0,
            Margin = new Thickness(0, 3, 0, 3)
        };
        AddRowControl(grid, 8, "Ring Orientation:", ringPlaneCombo);

        var hullMat = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("armor_white") ? "armor_white" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 9, "Ring / Rib Material:", hullMat);
        var glowMat = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("glow_amber") ? "glow_amber" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 10, "Lit Window Glow Mat:", glowMat);

        AttachScrollableContentWithOkCancel(win, grid);

        if (win.ShowDialog() == true)
        {
            var els = new List<TdcadElement>();
            var parts = new List<string>();
            if (winCb.IsChecked == true)
            {
                var wSpec = new Core.Modes.StarshipWindowStripSpec
                {
                    StripLength = System.Math.Max(10.0, ParseD(stripLenBox.Text, autoLen)),
                    HalfBeamX = System.Math.Max(3.0, ParseD(halfBeamBox.Text, autoHalfX)),
                    DeckRows = System.Math.Clamp((int)ParseD(deckRowsBox.Text, 3), 1, 8),
                    IncludeAirlocks = true,
                    IncludeHullRibs = ribsCb.IsChecked == true,
                    GlowMaterial = glowMat.SelectedItem?.ToString() ?? "glow_amber"
                };
                els.AddRange(Core.Modes.StarshipSystemsBuilder.BuildLitWindowStrips(wSpec));
                parts.Add($"{wSpec.DeckRows}-deck lit windows");
            }
            if (ringCb.IsChecked == true)
            {
                var ss = ringSegBox.Text.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries);
                int segs = ss.Length > 0 ? System.Math.Clamp((int)ParseD(ss[0], 20), 8, 36) : 20;
                int spokes = ss.Length > 1 ? System.Math.Clamp((int)ParseD(ss[1], 4), 2, 8) : 4;
                Vec3 center = mounts.TryGetValue(Core.Modes.StarshipHardpoints.HabitatRing, out var hc) ? hc : Vec3.Zero;
                var rSpec = new Core.Modes.StarshipRingSpec
                {
                    RingRadius = System.Math.Max(10.0, ParseD(ringRadBox.Text, 32)),
                    Segments = segs,
                    SpokeCount = spokes,
                    HorizontalPlane = ringPlaneCombo.SelectedIndex == 1,
                    Center = center,
                    HullMaterial = hullMat.SelectedItem?.ToString() ?? "armor_white",
                    GlowMaterial = glowMat.SelectedItem?.ToString() ?? "glow_amber"
                };
                els.AddRange(Core.Modes.StarshipSystemsBuilder.BuildHabitatRing(rSpec));
                parts.Add($"{rSpec.RingRadius:0}m habitat ring");
            }
            return els.Count > 0 ? (els, $"Added {string.Join(" + ", parts)} ({els.Count} lines)") : null;
        }
        return null;
    }

    public static (List<TdcadElement> Elements, string Status)? ShowHangarValidatorDialog(
        Window owner,
        string? currentDocumentDir,
        Vec3 hangarCenter,
        Vec3 bayInteriorSize)
    {
        var win = CreateBaseDialog(owner, "Cross-Mode Hangar Bay Validator (Import Fighter / Mech / Tank)", 510, 480);
        var grid = new Grid();
        for (int i = 0; i < 10; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var bayWBox = AddLabeledTextBox(grid, 0, "Bay Width X (m):", bayInteriorSize.X.ToString("0.#", CultureInfo.InvariantCulture));
        var bayHBox = AddLabeledTextBox(grid, 1, "Bay Height Y (m):", bayInteriorSize.Y.ToString("0.#", CultureInfo.InvariantCulture));
        var bayLBox = AddLabeledTextBox(grid, 2, "Bay Length Z (m):", bayInteriorSize.Z.ToString("0.#", CultureInfo.InvariantCulture));

        var presets = new (string Label, Vec3 Size)[]
        {
            ("Aerospace Fighter / X-Wing (14.0 × 3.5 × 16.0 m)", new Vec3(14.0, 3.5, 16.0)),
            ("Dropship / Shuttle (12.0 × 5.2 × 18.0 m)", new Vec3(12.0, 5.2, 18.0)),
            ("Heavy BattleMech (6.5 × 11.2 × 6.0 m)", new Vec3(6.5, 11.2, 6.0)),
            ("Main Battle Tank (3.6 × 2.6 × 7.0 m)", new Vec3(3.6, 2.6, 7.0))
        };

        var presetCombo = new ComboBox
        {
            ItemsSource = presets.Select(p => p.Label).ToList(),
            SelectedIndex = 0,
            Margin = new Thickness(0, 3, 0, 3)
        };
        AddRowControl(grid, 3, "Standard Craft Envelope:", presetCombo);

        string? selectedRefFile = null;
        string craftLabel = presets[0].Label;
        Vec3 craftSize = presets[0].Size;
        double craftMinY = 0.0;

        var browseBtn = new Button { Content = "Browse Saved .tdcad Craft (Aircraft / Mech / Tank)...", Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 6, 0, 4) };
        Grid.SetRow(browseBtn, 4); Grid.SetColumn(browseBtn, 0); Grid.SetColumnSpan(browseBtn, 2);
        grid.Children.Add(browseBtn);

        var fileLbl = new TextBlock { Text = "No external .tdcad selected (using standard craft envelope above).", FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) };
        Grid.SetRow(fileLbl, 5); Grid.SetColumn(fileLbl, 0); Grid.SetColumnSpan(fileLbl, 2);
        grid.Children.Add(fileLbl);

        var reportText = new TextBlock { FontSize = 12, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 6) };
        Grid.SetRow(reportText, 6); Grid.SetColumn(reportText, 0); Grid.SetColumnSpan(reportText, 2);
        grid.Children.Add(reportText);

        var insertCb = new CheckBox { Content = "Insert craft REF (or clearance envelope box) onto Hangar Bay floor", IsChecked = true, Margin = new Thickness(0, 4, 0, 4) };
        Grid.SetRow(insertCb, 7); Grid.SetColumn(insertCb, 0); Grid.SetColumnSpan(insertCb, 2);
        grid.Children.Add(insertCb);

        Core.Modes.StarshipHangarClearanceReport lastReport = Core.Modes.StarshipSystemsBuilder.ValidateHangarFit(craftLabel, bayInteriorSize, craftSize);

        void Recompute()
        {
            var baySz = new Vec3(
                System.Math.Max(4.0, ParseD(bayWBox.Text, bayInteriorSize.X)),
                System.Math.Max(3.0, ParseD(bayHBox.Text, bayInteriorSize.Y)),
                System.Math.Max(6.0, ParseD(bayLBox.Text, bayInteriorSize.Z)));
            lastReport = Core.Modes.StarshipSystemsBuilder.ValidateHangarFit(craftLabel, baySz, craftSize);
            reportText.Text = lastReport.Summary;
            reportText.Foreground = !lastReport.FitsCleanly
                ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(248, 113, 113))
                : (lastReport.IsTightFit
                    ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(251, 191, 36))
                    : new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(74, 222, 128)));
        }

        presetCombo.SelectionChanged += (_, _) =>
        {
            if (presetCombo.SelectedIndex >= 0 && presetCombo.SelectedIndex < presets.Length)
            {
                selectedRefFile = null;
                craftLabel = presets[presetCombo.SelectedIndex].Label;
                craftSize = presets[presetCombo.SelectedIndex].Size;
                craftMinY = 0.0;
                fileLbl.Text = "Using standard craft envelope.";
                Recompute();
            }
        };
        bayWBox.TextChanged += (_, _) => Recompute();
        bayHBox.TextChanged += (_, _) => Recompute();
        bayLBox.TextChanged += (_, _) => Recompute();

        browseBtn.Click += (_, _) =>
        {
            var ofd = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "TDCAD Models (*.tdcad)|*.tdcad|All files (*.*)|*.*",
                Title = "Select Aircraft, Mech, or Vehicle .tdcad Model to Dock in Hangar Bay",
                InitialDirectory = !string.IsNullOrWhiteSpace(currentDocumentDir) && System.IO.Directory.Exists(currentDocumentDir) ? currentDocumentDir : ""
            };
            if (ofd.ShowDialog(win) == true)
            {
                try
                {
                    string src = System.IO.File.ReadAllText(ofd.FileName);
                    var doc = Core.Parser.TdcadParser.Parse(src, ofd.FileName);
                    var scene = Core.Scene.SceneBuilder.Build(doc);
                    if (scene.TotalBounds.IsValid)
                    {
                        selectedRefFile = ofd.FileName;
                        craftLabel = System.IO.Path.GetFileName(ofd.FileName);
                        craftSize = scene.TotalBounds.Size;
                        craftMinY = scene.TotalBounds.Min.Y;
                        fileLbl.Text = $"Loaded '{craftLabel}' — Actual 3D Bounds: {craftSize.X:0.0}m W × {craftSize.Y:0.0}m H × {craftSize.Z:0.0}m L";
                        Recompute();
                    }
                    else
                    {
                        fileLbl.Text = "Selected file had no measurable 3D geometry.";
                    }
                }
                catch (Exception ex)
                {
                    fileLbl.Text = $"Could not read model: {ex.Message}";
                }
            }
        };

        Recompute();
        AttachScrollableContentWithOkCancel(win, grid);

        if (win.ShowDialog() == true)
        {
            var baySz = new Vec3(
                System.Math.Max(4.0, ParseD(bayWBox.Text, bayInteriorSize.X)),
                System.Math.Max(3.0, ParseD(bayHBox.Text, bayInteriorSize.Y)),
                System.Math.Max(6.0, ParseD(bayLBox.Text, bayInteriorSize.Z)));
            double floorY = hangarCenter.Y - baySz.Y * 0.5 + 0.25;
            var els = new List<TdcadElement>();

            if (insertCb.IsChecked == true)
            {
                if (!string.IsNullOrWhiteSpace(selectedRefFile))
                {
                    string target = selectedRefFile;
                    if (!string.IsNullOrWhiteSpace(currentDocumentDir))
                    {
                        try { target = System.IO.Path.GetRelativePath(currentDocumentDir, selectedRefFile).Replace('\\', '/'); } catch { }
                    }
                    els.Add(new RefElement
                    {
                        Target = target,
                        Layer = "hangar_bay",
                        Position = new Vec3(hangarCenter.X, floorY - craftMinY, hangarCenter.Z),
                        RotationDeg = Vec3.Zero
                    });
                }
                else
                {
                    els.Add(new BoxElement
                    {
                        Material = lastReport.FitsCleanly ? "glass_cyan" : "accent_orange",
                        Layer = "hangar_bay",
                        Position = new Vec3(hangarCenter.X, floorY + craftSize.Y * 0.5, hangarCenter.Z),
                        Size = craftSize
                    });
                }
            }
            return (els, lastReport.Summary);
        }
        return null;
    }

    public static Core.Modes.StarshipSkinSpec? ShowWrapHullAroundRibsDialog(
        Window owner,
        IEnumerable<string> materialNames,
        int detectedRibStations)
    {
        var win = CreateBaseDialog(owner, "Stage 3: Wrap Hull Plates Around Existing Ribs", 470, 420);
        var grid = new Grid();
        for (int i = 0; i < 10; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var mats = materialNames.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (mats.Count == 0) mats.AddRange(["armor_white", "hull_gray", "hull_dark", "accent_orange", "glow_cyan", "glow_amber"]);

        var statusLbl = new TextBlock
        {
            Text = detectedRibStations >= 2
                ? $"Detected {detectedRibStations} rib station ring(s) (PT rib_SS_VV) — watertight QUAD hull plates will wrap cleanly around your ribs!"
                : "No rib station rings (PT rib_SS_VV) found yet. Run 'Procedural Organic Shipyard -> 2. Set Ribs Only' first!",
            FontSize = 11.5,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 6)
        };
        Grid.SetRow(statusLbl, 0); Grid.SetColumn(statusLbl, 0); Grid.SetColumnSpan(statusLbl, 2);
        grid.Children.Add(statusLbl);

        var styleCombo = new ComboBox { ItemsSource = Enum.GetValues<Core.Modes.HullSkinStyle>(), SelectedItem = Core.Modes.HullSkinStyle.SmoothOrganic, Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 1, "Hull Plating Style:", styleCombo);

        var hullMat = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("armor_white") ? "armor_white" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 2, "Hull Armor Mat:", hullMat);

        var accentMat = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("hull_gray") ? "hull_gray" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 3, "Accent / Strake Mat:", accentMat);

        var glowMat = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("glow_cyan") ? "glow_cyan" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 4, "Bio-Vein Glow Mat:", glowMat);

        var blistersCb = new CheckBox { Content = "Add Organic Hull Blister Pods (Mon-Cal style)", IsChecked = true, Margin = new Thickness(0, 6, 0, 2) };
        Grid.SetRow(blistersCb, 5); Grid.SetColumn(blistersCb, 0); Grid.SetColumnSpan(blistersCb, 2);
        grid.Children.Add(blistersCb);

        var finCb = new CheckBox { Content = "Add Swept Ventral Stabilizer Keel Fin", IsChecked = true, Margin = new Thickness(0, 2, 0, 2) };
        Grid.SetRow(finCb, 6); Grid.SetColumn(finCb, 0); Grid.SetColumnSpan(finCb, 2);
        grid.Children.Add(finCb);

        var mountsCb = new CheckBox { Content = "Derive Bolt-On Starship Hardpoint Mounts (PT mount_*)", IsChecked = true, Margin = new Thickness(0, 2, 0, 2) };
        Grid.SetRow(mountsCb, 7); Grid.SetColumn(mountsCb, 0); Grid.SetColumnSpan(mountsCb, 2);
        grid.Children.Add(mountsCb);

        var submodelCb = new CheckBox { Content = "Package Hull Skin as Inline SUBMODEL", IsChecked = false, Margin = new Thickness(0, 2, 0, 4) };
        Grid.SetRow(submodelCb, 8); Grid.SetColumn(submodelCb, 0); Grid.SetColumnSpan(submodelCb, 2);
        grid.Children.Add(submodelCb);

        AttachScrollableContentWithOkCancel(win, grid);

        if (win.ShowDialog() == true)
        {
            return new Core.Modes.StarshipSkinSpec
            {
                SkinStyle = styleCombo.SelectedItem is Core.Modes.HullSkinStyle hs ? hs : Core.Modes.HullSkinStyle.SmoothOrganic,
                IncludeOrganicBlisters = blistersCb.IsChecked == true,
                IncludeKeelFin = finCb.IsChecked == true,
                IncludeHardpointMounts = mountsCb.IsChecked == true,
                PackageSkinAsSubmodel = submodelCb.IsChecked == true,
                HullMaterial = hullMat.SelectedItem?.ToString() ?? "armor_white",
                AccentMaterial = accentMat.SelectedItem?.ToString() ?? "hull_gray",
                BioGlowMaterial = glowMat.SelectedItem?.ToString() ?? "glow_cyan"
            };
        }
        return null;
    }

    public static (List<TdcadElement> Elements, string Status)? ShowCurvedArmorPlateDialog(
        Window owner,
        IEnumerable<string> materialNames,
        Dictionary<string, Vec3> mounts)
    {
        var win = CreateBaseDialog(owner, "Curved Armor Plate & Visor Contour Tool", 460, 440);
        var grid = new Grid();
        for (int i = 0; i < 10; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(165) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var mats = materialNames.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (mats.Count == 0) mats.AddRange(["armor_white", "glass_cyan", "hull_gray", "accent_orange"]);

        var presetCombo = new ComboBox
        {
            ItemsSource = new[] { "Curved Chest Cuirass", "Spherical Helmet Visor", "Domed Shoulder Pauldron", "Cylindrical Shin Greave" },
            SelectedIndex = 0,
            Margin = new Thickness(0, 3, 0, 3)
        };
        AddRowControl(grid, 0, "Contour Preset:", presetCombo);

        var radBox = AddLabeledTextBox(grid, 1, "Bend Radius (m):", "0.22");
        var sweepBox = AddLabeledTextBox(grid, 2, "Arc Sweep (°):", "130");
        var heightBox = AddLabeledTextBox(grid, 3, "Plate Height (m):", "0.34");
        var domeBox = AddLabeledTextBox(grid, 4, "Vertical Dome (0–0.8):", "0.18");
        var gridBox = AddLabeledTextBox(grid, 5, "QUAD Grid (Cols Rows):", "8 4");

        var matCombo = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("armor_white") ? "armor_white" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 6, "Plate Material:", matCombo);

        presetCombo.SelectionChanged += (_, _) =>
        {
            switch (presetCombo.SelectedIndex)
            {
                case 0: radBox.Text = "0.22"; sweepBox.Text = "130"; heightBox.Text = "0.34"; domeBox.Text = "0.18"; break;
                case 1: radBox.Text = "0.13"; sweepBox.Text = "155"; heightBox.Text = "0.13"; domeBox.Text = "0.42"; if (mats.Contains("glass_cyan")) matCombo.SelectedItem = "glass_cyan"; break;
                case 2: radBox.Text = "0.12"; sweepBox.Text = "165"; heightBox.Text = "0.18"; domeBox.Text = "0.45"; break;
                case 3: radBox.Text = "0.085"; sweepBox.Text = "180"; heightBox.Text = "0.36"; domeBox.Text = "0.0"; break;
            }
        };

        AttachScrollableContentWithOkCancel(win, grid);

        if (win.ShowDialog() == true)
        {
            var cr = gridBox.Text.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries);
            int cols = cr.Length > 0 ? System.Math.Clamp((int)ParseD(cr[0], 8), 2, 24) : 8;
            int rows = cr.Length > 1 ? System.Math.Clamp((int)ParseD(cr[1], 4), 1, 12) : 4;

            Vec3 center = presetCombo.SelectedIndex switch
            {
                1 when mounts.TryGetValue(Core.Modes.HumanAnatomicalMounts.HelmetVisor, out var hv) => hv + new Vec3(0, 0, -0.09),
                2 when mounts.TryGetValue(Core.Modes.HumanAnatomicalMounts.ShoulderRight, out var sr) => sr,
                3 when mounts.TryGetValue(Core.Modes.HumanAnatomicalMounts.ShinRight, out var sh) => sh,
                _ when mounts.TryGetValue(Core.Modes.HumanAnatomicalMounts.Sternum, out var st) => st + new Vec3(0, 0, -0.14),
                _ => new Vec3(0, 1.32, 0.0)
            };

            var spec = new Core.Modes.CurvedPlateSpec
            {
                Radius = System.Math.Max(0.05, ParseD(radBox.Text, 0.22)),
                ArcSweepDeg = System.Math.Clamp(ParseD(sweepBox.Text, 130), 15, 350),
                Height = System.Math.Max(0.05, ParseD(heightBox.Text, 0.34)),
                VerticalDomeCurve = System.Math.Clamp(ParseD(domeBox.Text, 0.18), 0, 0.85),
                Columns = cols,
                Rows = rows,
                Center = center,
                Material = matCombo.SelectedItem?.ToString() ?? "armor_white"
            };
            var els = Core.Modes.HumanScaleRigAndArmorBuilder.BuildCurvedArmorPlate(spec);
            return (els, $"Generated curved {cols}×{rows} QUAD contour plate ({els.Count} lines).");
        }
        return null;
    }

    public static (List<TdcadElement> Elements, string Status)? ShowInfantryWeaponDialog(
        Window owner,
        IEnumerable<string> materialNames,
        Dictionary<string, Vec3> mounts)
    {
        var win = CreateBaseDialog(owner, "Infantry Weapon Kitbasher Studio", 470, 470);
        var grid = new Grid();
        for (int i = 0; i < 11; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(165) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var mats = materialNames.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (mats.Count == 0) mats.AddRange(["hull_dark", "hull_gray", "glow_cyan"]);

        var layoutCombo = new ComboBox { ItemsSource = Enum.GetValues<Core.Modes.WeaponLayout>(), SelectedItem = Core.Modes.WeaponLayout.BullpupCarbine, Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 0, "Receiver Layout:", layoutCombo);

        var opticCombo = new ComboBox { ItemsSource = Enum.GetValues<Core.Modes.WeaponOpticType>(), SelectedItem = Core.Modes.WeaponOpticType.RedDotHolo, Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 1, "Top Optic:", opticCombo);

        var muzzleCombo = new ComboBox { ItemsSource = Enum.GetValues<Core.Modes.WeaponMuzzleType>(), SelectedItem = Core.Modes.WeaponMuzzleType.Suppressor, Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 2, "Muzzle Device:", muzzleCombo);

        var barrelBox = AddLabeledTextBox(grid, 3, "Barrel Length (m):", "0.42");
        var gripBox = AddLabeledTextBox(grid, 4, "Ergonomic Grip Angle (°):", "22");

        var railsCb = new CheckBox { Content = "Include Top Picatinny / Sci-Fi Accessory Rail", IsChecked = true, Margin = new Thickness(0, 5, 0, 2) };
        Grid.SetRow(railsCb, 5); Grid.SetColumn(railsCb, 0); Grid.SetColumnSpan(railsCb, 2);
        grid.Children.Add(railsCb);

        var underCb = new CheckBox { Content = "Include Tactical Foregrip & Underbarrel Laser", IsChecked = true, Margin = new Thickness(0, 2, 0, 4) };
        Grid.SetRow(underCb, 6); Grid.SetColumn(underCb, 0); Grid.SetColumnSpan(underCb, 2);
        grid.Children.Add(underCb);

        var bodyMat = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("hull_dark") ? "hull_dark" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 7, "Receiver Body Mat:", bodyMat);

        var glowMat = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("glow_cyan") ? "glow_cyan" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 8, "Optic / Rail Glow:", glowMat);

        var snapCb = new CheckBox { Content = "Snap grip near Right Hand mount (mount_wrist_R)", IsChecked = mounts.ContainsKey(Core.Modes.HumanAnatomicalMounts.WristRight), Margin = new Thickness(0, 4, 0, 4) };
        Grid.SetRow(snapCb, 9); Grid.SetColumn(snapCb, 0); Grid.SetColumnSpan(snapCb, 2);
        grid.Children.Add(snapCb);

        AttachScrollableContentWithOkCancel(win, grid);

        if (win.ShowDialog() == true)
        {
            Vec3 origin = (snapCb.IsChecked == true && mounts.TryGetValue(Core.Modes.HumanAnatomicalMounts.WristRight, out var wr))
                ? wr + new Vec3(0, 0.08, 0.14)
                : new Vec3(0, 1.22, 0.42);
            var spec = new Core.Modes.InfantryWeaponSpec
            {
                Layout = layoutCombo.SelectedItem is Core.Modes.WeaponLayout wl ? wl : Core.Modes.WeaponLayout.BullpupCarbine,
                Optic = opticCombo.SelectedItem is Core.Modes.WeaponOpticType wo ? wo : Core.Modes.WeaponOpticType.RedDotHolo,
                Muzzle = muzzleCombo.SelectedItem is Core.Modes.WeaponMuzzleType wm ? wm : Core.Modes.WeaponMuzzleType.Compensator,
                BarrelLength = System.Math.Clamp(ParseD(barrelBox.Text, 0.42), 0.14, 0.95),
                GripAngleDeg = System.Math.Clamp(ParseD(gripBox.Text, 22), 10, 36),
                IncludePicatinnyRails = railsCb.IsChecked == true,
                IncludeUnderbarrel = underCb.IsChecked == true,
                Origin = origin,
                BodyMaterial = bodyMat.SelectedItem?.ToString() ?? "hull_dark",
                GlowMaterial = glowMat.SelectedItem?.ToString() ?? "glow_cyan"
            };
            var els = Core.Modes.HumanScaleRigAndArmorBuilder.BuildInfantryWeapon(spec);
            return (els, $"Built {spec.Layout} with {spec.Optic} & {spec.Muzzle} ({els.Count} lines).");
        }
        return null;
    }

    public static (List<TdcadElement> Elements, string Status)? ShowArchDoorDialog(
        Window owner,
        IEnumerable<string> materialNames,
        Dictionary<string, Vec3> mounts)
    {
        var win = CreateBaseDialog(owner, "Doors, Bulkhead Airlocks & Blast Hatches", 460, 380);
        var grid = new Grid();
        for (int i = 0; i < 8; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var mats = materialNames.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        if (mats.Count == 0) mats.AddRange(["hull_gray", "hull_dark", "glow_cyan"]);

        var styleCombo = new ComboBox { ItemsSource = Enum.GetValues<Core.Modes.ArchDoorStyle>(), SelectedItem = Core.Modes.ArchDoorStyle.SlidingSciFiAirlock, Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 0, "Door / Airlock Style:", styleCombo);

        var widthBox = AddLabeledTextBox(grid, 1, "Opening Width (m):", "2.6");
        var heightBox = AddLabeledTextBox(grid, 2, "Opening Height (m):", "2.8");

        var doorMat = new ComboBox { ItemsSource = mats, SelectedItem = mats.Contains("hull_gray") ? "hull_gray" : mats[0], Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 3, "Blast Door Mat:", doorMat);

        styleCombo.SelectionChanged += (_, _) =>
        {
            if (styleCombo.SelectedItem is Core.Modes.ArchDoorStyle.VehicleMechGarageDoor)
            {
                widthBox.Text = "8.0"; heightBox.Text = "6.0";
            }
            else if (styleCombo.SelectedItem is Core.Modes.ArchDoorStyle.CircularPressureHatch)
            {
                widthBox.Text = "2.4"; heightBox.Text = "2.4";
            }
            else
            {
                widthBox.Text = "2.6"; heightBox.Text = "2.8";
            }
        };

        var tip = new TextBlock
        {
            Text = "Generates toggleable 'doors_open' & 'doors_closed' layers — use 'Toggle Doors & Airlocks (Open ↔ Closed)' in Mode: Buildings!",
            FontSize = 11.5,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 4)
        };
        Grid.SetRow(tip, 4); Grid.SetColumn(tip, 0); Grid.SetColumnSpan(tip, 2);
        grid.Children.Add(tip);

        AttachScrollableContentWithOkCancel(win, grid);

        if (win.ShowDialog() == true)
        {
            Vec3 pos = mounts.TryGetValue(Core.Modes.BuildingHardpoints.Entrance, out var en) ? en : new Vec3(0, 0, 8.0);
            var spec = new Core.Modes.ArchDoorSpec
            {
                Style = styleCombo.SelectedItem is Core.Modes.ArchDoorStyle ds ? ds : Core.Modes.ArchDoorStyle.SlidingSciFiAirlock,
                Width = System.Math.Max(1.0, ParseD(widthBox.Text, 2.6)),
                Height = System.Math.Max(2.0, ParseD(heightBox.Text, 2.8)),
                Position = pos,
                DoorMaterial = doorMat.SelectedItem?.ToString() ?? "hull_gray"
            };
            var els = Core.Modes.BuildingArchitectureBuilder.BuildDoorOrAirlock(spec);
            return (els, $"Installed {spec.Style} ({spec.Width:0.#}×{spec.Height:0.#}m) with Open/Closed layers.");
        }
        return null;
    }

    public static (List<TdcadElement> Elements, string Status)? ShowVerticalCirculationDialog(
        Window owner,
        IEnumerable<string> materialNames,
        Dictionary<string, Vec3> mounts)
    {
        var win = CreateBaseDialog(owner, "Staircases, Vehicle/Mech Ramps & Elevators", 460, 380);
        var grid = new Grid();
        for (int i = 0; i < 8; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var kindCombo = new ComboBox { ItemsSource = Enum.GetValues<Core.Modes.VerticalCirculationType>(), SelectedItem = Core.Modes.VerticalCirculationType.CodeStaircase, Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, 0, "Circulation Type:", kindCombo);

        var riseBox = AddLabeledTextBox(grid, 1, "Vertical Rise (m):", "4.0");
        var runBox = AddLabeledTextBox(grid, 2, "Horizontal Run (m):", "6.0");
        var widthBox = AddLabeledTextBox(grid, 3, "Width (m):", "2.2");

        var slopeHint = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 4) };
        Grid.SetRow(slopeHint, 4); Grid.SetColumn(slopeHint, 0); Grid.SetColumnSpan(slopeHint, 2);
        grid.Children.Add(slopeHint);

        void UpdateSlope()
        {
            double rise = System.Math.Max(0.5, ParseD(riseBox.Text, 4.0));
            double run = System.Math.Max(0.5, ParseD(runBox.Text, 6.0));
            double deg = System.Math.Atan2(rise, run) * 180.0 / System.Math.PI;
            slopeHint.Text = $"Calculated Pitch: {deg:0.#}°  |  Stairs ideal: 30°–37°, Vehicle ramps ideal: ≤15°, Mech ramps: ≤24°.";
        }
        riseBox.TextChanged += (_, _) => UpdateSlope();
        runBox.TextChanged += (_, _) => UpdateSlope();
        UpdateSlope();

        AttachScrollableContentWithOkCancel(win, grid);

        if (win.ShowDialog() == true)
        {
            Vec3 basePos = mounts.TryGetValue(Core.Modes.BuildingHardpoints.Stairwell, out var sw) ? sw : Vec3.Zero;
            var spec = new Core.Modes.VerticalCirculationSpec
            {
                Kind = kindCombo.SelectedItem is Core.Modes.VerticalCirculationType vk ? vk : Core.Modes.VerticalCirculationType.CodeStaircase,
                RiseHeight = System.Math.Max(1.0, ParseD(riseBox.Text, 4.0)),
                RunLength = System.Math.Max(1.5, ParseD(runBox.Text, 6.0)),
                Width = System.Math.Max(0.9, ParseD(widthBox.Text, 2.2)),
                BasePosition = basePos
            };
            var (els, summary) = Core.Modes.BuildingArchitectureBuilder.BuildVerticalCirculation(spec);
            return (els, summary);
        }
        return null;
    }

    public static (List<TdcadElement> Elements, string Status)? ShowCatwalkFacadeDialog(
        Window owner,
        Dictionary<string, Vec3> mounts)
    {
        var win = CreateBaseDialog(owner, "Catwalks, Solar Arrays & Exterior Facade Kits", 460, 390);
        var grid = new Grid();
        for (int i = 0; i < 8; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(165) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var catCb = new CheckBox { Content = "Generate Gridded Catwalk Deck, Railings & Support Struts", IsChecked = true, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 4) };
        Grid.SetRow(catCb, 0); Grid.SetColumn(catCb, 0); Grid.SetColumnSpan(catCb, 2);
        grid.Children.Add(catCb);

        var lenBox = AddLabeledTextBox(grid, 1, "Catwalk Length (m):", "12.0");
        var widBox = AddLabeledTextBox(grid, 2, "Catwalk Width (m):", "2.0");
        var elevBox = AddLabeledTextBox(grid, 3, "Elevation Y (m):", "4.0");

        var solarCb = new CheckBox { Content = "Include Rooftop Solar / Thermal Radiator Wing Array", IsChecked = true, Margin = new Thickness(0, 6, 0, 2) };
        Grid.SetRow(solarCb, 4); Grid.SetColumn(solarCb, 0); Grid.SetColumnSpan(solarCb, 2);
        grid.Children.Add(solarCb);

        var facadeCb = new CheckBox { Content = "Include Illuminated Vertical Curtain-Wall Facade Ribs", IsChecked = false, Margin = new Thickness(0, 2, 0, 4) };
        Grid.SetRow(facadeCb, 5); Grid.SetColumn(facadeCb, 0); Grid.SetColumnSpan(facadeCb, 2);
        grid.Children.Add(facadeCb);

        AttachScrollableContentWithOkCancel(win, grid);

        if (win.ShowDialog() == true)
        {
            Vec3 anchor = mounts.TryGetValue(Core.Modes.BuildingHardpoints.Catwalk, out var cw) ? cw : new Vec3(0, 0, 9.5);
            var spec = new Core.Modes.CatwalkFacadeSpec
            {
                IncludeCatwalk = catCb.IsChecked == true,
                CatwalkLength = System.Math.Max(3.0, ParseD(lenBox.Text, 12.0)),
                CatwalkWidth = System.Math.Max(1.0, ParseD(widBox.Text, 2.0)),
                CatwalkElevationY = System.Math.Max(0.5, ParseD(elevBox.Text, 4.0)),
                IncludeSolarRadiatorArray = solarCb.IsChecked == true,
                IncludeFacadeCurtainRibs = facadeCb.IsChecked == true,
                Anchor = anchor
            };
            var els = Core.Modes.BuildingArchitectureBuilder.BuildCatwalkAndFacade(spec);
            return els.Count > 0 ? (els, $"Inserted architectural catwalk/facade details ({els.Count} lines).") : null;
        }
        return null;
    }

    public static Core.Interop.LDraw.LDrawImportOptions? ShowImportLDrawDialog(
        Window owner,
        string defaultLDrawRoot)
    {
        var win = CreateBaseDialog(owner, "Import LDraw Model (.ldr / .mpd) to TDCAD", 490, 440);
        var grid = new Grid();
        for (int i = 0; i < 10; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(165) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var libBox = AddLabeledTextBox(grid, 0, "LDraw Library Folder:", defaultLDrawRoot);
        var scaleBox = AddLabeledTextBox(grid, 1, "Scale (m per LDU):", "0.10");

        var stripStudsCb = new CheckBox { Content = "Strip LEGO Studs, Logos & Underside Brick Cavities", IsChecked = true, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 2) };
        Grid.SetRow(stripStudsCb, 2); Grid.SetColumn(stripStudsCb, 0); Grid.SetColumnSpan(stripStudsCb, 2);
        grid.Children.Add(stripStudsCb);

        var weldCb = new CheckBox { Content = "Weld / Cull Hidden Internal Touching Brick Faces", IsChecked = true, Margin = new Thickness(0, 2, 0, 2) };
        Grid.SetRow(weldCb, 3); Grid.SetColumn(weldCb, 0); Grid.SetColumnSpan(weldCb, 2);
        grid.Children.Add(weldCb);

        var modMatCb = new CheckBox { Content = "Modernize Materials (Brushed Sci-Fi Armor / Gunmetal PBR)", IsChecked = true, Margin = new Thickness(0, 2, 0, 2) };
        Grid.SetRow(modMatCb, 4); Grid.SetColumn(modMatCb, 0); Grid.SetColumnSpan(modMatCb, 2);
        grid.Children.Add(modMatCb);

        var submodelsCb = new CheckBox { Content = "Package Sub-Models into Inline BEGIN SUBMODEL Blocks", IsChecked = false, Margin = new Thickness(0, 2, 0, 2) };
        Grid.SetRow(submodelsCb, 5); Grid.SetColumn(submodelsCb, 0); Grid.SetColumnSpan(submodelsCb, 2);
        grid.Children.Add(submodelsCb);

        var centerCb = new CheckBox { Content = "Center Imported Model on Origin (Y-Up, +Z Bow)", IsChecked = true, Margin = new Thickness(0, 2, 0, 4) };
        Grid.SetRow(centerCb, 6); Grid.SetColumn(centerCb, 0); Grid.SetColumnSpan(centerCb, 2);
        grid.Children.Add(centerCb);

        var tip = new TextBlock
        {
            Text = "Tip: Scale 0.10 m/LDU turns a 1280-LDU LEGO starship into a 128 m capital ship (0.0004 = real LEGO millimeters). Each .ldr sub-model gets its own toggleable LAYER!",
            FontSize = 11.5,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 4)
        };
        Grid.SetRow(tip, 7); Grid.SetColumn(tip, 0); Grid.SetColumnSpan(tip, 2);
        grid.Children.Add(tip);

        AttachScrollableContentWithOkCancel(win, grid);

        if (win.ShowDialog() == true)
        {
            return new Core.Interop.LDraw.LDrawImportOptions
            {
                LDrawLibraryRoot = libBox.Text.Trim(),
                LduToMeters = System.Math.Max(0.0001, ParseD(scaleBox.Text, 0.10)),
                StripLegoStuds = stripStudsCb.IsChecked == true,
                StripUndersideCavities = stripStudsCb.IsChecked == true,
                WeldInternalFaces = weldCb.IsChecked == true,
                ModernizeSciFiMaterials = modMatCb.IsChecked == true,
                PreserveSubmodelBlocks = submodelsCb.IsChecked == true,
                CenterModelOnOrigin = centerCb.IsChecked == true,
                KeepLayerPerSubmodel = true
            };
        }
        return null;
    }

    private static Window CreateBaseDialog(Window owner, string title, double width, double height)
    {
        double maxH = System.Math.Max(480, SystemParameters.WorkArea.Height * 0.86);
        double effectiveW = System.Math.Max(width + 40, 440);
        return new Window
        {
            Owner = owner,
            Title = title,
            Width = effectiveW,
            MinWidth = System.Math.Min(effectiveW, 400),
            MinHeight = 260,
            MaxHeight = maxH,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.CanResizeWithGrip
        };
    }

    private static TextBox AddLabeledTextBox(Grid grid, int row, string label, string initial)
    {
        var tb = new TextBox { Text = initial, Margin = new Thickness(0, 3, 0, 3) };
        AddRowControl(grid, row, label, tb);
        return tb;
    }

    private static void AddRowControl(Grid grid, int row, string label, UIElement ctrl)
    {
        var lbl = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 3, 8, 3) };
        Grid.SetRow(lbl, row); Grid.SetColumn(lbl, 0);
        grid.Children.Add(lbl);
        Grid.SetRow(ctrl, row); Grid.SetColumn(ctrl, 1);
        grid.Children.Add(ctrl);
    }

    private static void AttachScrollableContentWithOkCancel(Window win, Grid formGrid)
    {
        formGrid.Margin = new Thickness(14, 12, 14, 10);

        var root = new DockPanel { LastChildFill = true };

        // Pinned bottom OK / Cancel footer (never clipped or scrolled out of view)
        var footerBorder = new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 0),
            BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x2C, 0x35, 0x45)),
            Padding = new Thickness(14, 10, 14, 12)
        };
        var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var ok = new Button { Content = "OK", Width = 88, Padding = new Thickness(10, 5, 10, 5), IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "Cancel", Width = 88, Padding = new Thickness(10, 5, 10, 5), IsCancel = true };
        ok.Click += (_, _) => { win.DialogResult = true; win.Close(); };
        sp.Children.Add(ok);
        sp.Children.Add(cancel);
        footerBorder.Child = sp;
        DockPanel.SetDock(footerBorder, Dock.Bottom);
        root.Children.Add(footerBorder);

        var scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = formGrid
        };
        root.Children.Add(scroller);

        win.Content = root;
    }

    private static double ParseD(string s, double fallback = 0) =>
        double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fallback;
}
