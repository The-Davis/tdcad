using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Tdcad.App.Services;

/// <summary>
/// Generates starter sci-fi sample models, sub-model parts, and procedural PNG textures
/// so TDCAD launches with a rich, immediately editable showcase scene.
/// </summary>
public static class SampleAssets
{
    public static string EnsureSampleWorkspace(string rootDir)
    {
        string samplesDir = Path.Combine(rootDir, "samples");
        string texDir = Path.Combine(samplesDir, "textures");
        string partsDir = Path.Combine(samplesDir, "parts");
        Directory.CreateDirectory(texDir);
        Directory.CreateDirectory(partsDir);

        string hullTex = Path.Combine(texDir, "hull_panel.png");
        if (!File.Exists(hullTex))
            GenerateHullPanelPng(hullTex, 512, 512);

        string hazardTex = Path.Combine(texDir, "hazard_stripe.png");
        if (!File.Exists(hazardTex))
            GenerateHazardStripePng(hazardTex, 512, 512);

        string thrusterPath = Path.Combine(partsDir, "thruster_pod.tdcad");
        if (!File.Exists(thrusterPath))
            File.WriteAllText(thrusterPath, ThrusterPodTdcad);

        string dishPath = Path.Combine(partsDir, "sensor_dish.tdcad");
        if (!File.Exists(dishPath))
            File.WriteAllText(dishPath, SensorDishTdcad);

        string samplePath = Path.Combine(samplesDir, "frigate_bow.tdcad");
        if (!File.Exists(samplePath))
            File.WriteAllText(samplePath, FrigateSampleTdcad);

        return samplePath;
    }

    private static void GenerateHullPanelPng(string path, int w, int h)
    {
        int stride = w * 4;
        byte[] px = new byte[h * stride];

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                // Sci-fi brushed titanium plating with crisp panel seams and subtle rivets
                int cellX = x / 128;
                int cellY = y / 128;
                int lx = x % 128;
                int ly = y % 128;

                int shade = 132 + ((cellX * 17 + cellY * 29) % 24) - 12;
                int brush = ((x * 7 + y * 3) % 7) - 3;
                int v = shade + brush;

                // Panel seam grooves
                bool seam = lx < 3 || ly < 3 || lx > 125 || ly > 125 || (cellX % 2 == 0 && lx == 64);
                bool bevel = lx == 3 || ly == 3;
                if (seam) v -= 46;
                else if (bevel) v += 18;

                // Corner rivets
                bool rivet = (lx is >= 10 and <= 13 || lx is >= 114 and <= 117) &&
                             (ly is >= 10 and <= 13 || ly is >= 114 and <= 117);
                if (rivet) v -= 32;

                byte r = (byte)System.Math.Clamp(v - 6, 0, 255);
                byte g = (byte)System.Math.Clamp(v, 0, 255);
                byte b = (byte)System.Math.Clamp(v + 10, 0, 255);

                int idx = y * stride + x * 4;
                px[idx] = b;
                px[idx + 1] = g;
                px[idx + 2] = r;
                px[idx + 3] = 255;
            }
        }
        SaveBgraPng(path, w, h, px);
    }

    private static void GenerateHazardStripePng(string path, int w, int h)
    {
        int stride = w * 4;
        byte[] px = new byte[h * stride];

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool stripe = ((x + y) / 48) % 2 == 0;
                bool border = y < 18 || y > h - 18;
                byte r, g, b;
                if (border)
                {
                    r = 45; g = 50; b = 58;
                }
                else if (stripe)
                {
                    r = 228; g = 166; b = 32;
                }
                else
                {
                    r = 34; g = 38; b = 44;
                }

                int idx = y * stride + x * 4;
                px[idx] = b;
                px[idx + 1] = g;
                px[idx + 2] = r;
                px[idx + 3] = 255;
            }
        }
        SaveBgraPng(path, w, h, px);
    }

    private static void SaveBgraPng(string path, int w, int h, byte[] bgra)
    {
        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, bgra, w * 4);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(path);
        enc.Save(fs);
    }

    public const string ThrusterPodTdcad = """
        # Reusable External Sub-Model: Sci-Fi Ion Thruster Pod
        MAT pod_casing   COLOR #586372  ROUGH 0.42  METAL 0.72
        MAT pod_ring     COLOR #2B313B  ROUGH 0.35  METAL 0.85
        MAT ion_core     COLOR #38E0FF  ROUGH 0.12  METAL 0.0   EMISSIVE 3.8

        CYL pod_casing   POS 0 0 0      RAD 0.85  LEN 3.2   SEG 20  ROT 90 0 0
        CYL pod_ring     POS 0 0 -1.55  RAD 0.96  LEN 0.45  SEG 20  ROT 90 0 0
        CYL ion_core     POS 0 0 -1.72  RAD 0.68  LEN 0.25  SEG 20  ROT 90 0 0
        BOX pod_ring     POS 0 0.75 0.2 SIZE 0.35 0.6 2.2
        """;

    public const string SensorDishTdcad = """
        # Reusable Greeble Sub-Model: Deep-Space Sensor Array
        MAT dish_metal  COLOR #C4CEDB  ROUGH 0.35  METAL 0.65
        MAT dish_frame  COLOR #3D4654  ROUGH 0.50  METAL 0.75
        MAT beacon      COLOR #FF5E36  ROUGH 0.15  METAL 0.0   EMISSIVE 3.0

        BOX dish_frame  POS 0 0.15 0   SIZE 0.9 0.3 0.9
        CYL dish_frame  POS 0 0.65 0   RAD 0.14  LEN 0.8  SEG 12
        CYL dish_metal  POS 0 1.05 0   RAD 0.78  LEN 0.12 SEG 18  ROT 18 0 0
        CYL beacon      POS 0 1.38 0.1 RAD 0.08  LEN 0.45 SEG 10  ROT 18 0 0
        """;

    public const string FrigateSampleTdcad = """
        # TDCAD Sample — Orbital Corvette "Vanguard-IV"
        # Edit any coordinate line directly here or select in 3D and nudge with Arrow Keys!
        # Tip: Toggle Layer 'outer_hull' to Cutaway in the Materials & Layers tab to inspect the reactor core!
        UNIT meters

        # === Materials (Flat Colors, Imported Textures, Transparency, Emissive Glow) ===
        MAT hull_plated   COLOR #8D99A8  ROUGH 0.42  METAL 0.65  TEXTURE "textures/hull_panel.png"  TILE 2 2
        MAT hull_dark     COLOR #39424E  ROUGH 0.52  METAL 0.75
        MAT armor_trim    COLOR #DDE4EE  ROUGH 0.36  METAL 0.40
        MAT hazard_bay    COLOR #E8A620  ROUGH 0.45  METAL 0.25  TEXTURE "textures/hazard_stripe.png"  TILE 3 1
        MAT canopy_glass  COLOR #48C4FF  ALPHA 0.32  ROUGH 0.08  METAL 0.15
        MAT reactor_glow  COLOR #33E6FF  ROUGH 0.10  METAL 0.0   EMISSIVE 4.0
        MAT nav_amber     COLOR #FFB020  ROUGH 0.12  METAL 0.0   EMISSIVE 3.0

        # === Layers (Toggle Cutaway or Hidden for interior cutaway diagrams) ===
        LAYER outer_hull
        LAYER interior
        LAYER greebles

        # === Inline Sub-Model (MPD-style reusable part) ===
        BEGIN SUBMODEL wing_fin
          WEDGE armor_trim  POS 0 0 0      SIZE 0.35 1.8 4.4   ROT 0 0 0
          BOX   hull_dark   POS 0 -0.65 0  SIZE 0.42 0.35 3.6
          BOX   nav_amber   POS 0 0.72 -1.9 SIZE 0.45 0.2 0.45
        END SUBMODEL

        # === Anchor Points (PT elements) ===
        PT nose_hardpoint   0 0 9.0
        PT dorsal_mount     0 1.85 1.0

        # === Main Hull Spine & Nose (Outer Hull Layer) ===
        BOX   hull_plated   POS 0 0 0        SIZE 4.6 2.6 10.0  LAYER outer_hull
        WEDGE hull_plated   POS 0 0 7.0      SIZE 4.2 2.4 4.0   ROT 0 0 0   LAYER outer_hull
        WEDGE hull_dark     POS 0 -0.55 6.8  SIZE 3.8 1.2 3.8   ROT 180 0 0 LAYER outer_hull
        BOX   armor_trim    POS 0 1.45 -1.5  SIZE 3.2 0.9 5.5   LAYER outer_hull

        # === Textured Hazard Landing Bay Quad & Hand-Crafted Nose Triangles ===
        QUAD  hazard_bay    -2.2 -1.31 3.5   2.2 -1.31 3.5   2.2 -1.31 1.2   -2.2 -1.31 1.2  LAYER outer_hull
        TRI   armor_trim    -2.1 1.2 5.0   2.1 1.2 5.0   0 0.2 9.0  LAYER outer_hull
        LINE  reactor_glow  0 1.35 5.0   0 0.25 9.0

        # === Transparent Bridge Canopy (Cutaway-ready glass!) ===
        BOX   canopy_glass  POS 0 1.75 2.4   SIZE 2.6 0.95 2.6  ROT 12 0 0

        # === Interior Reactor & Deck Core (Visible when outer_hull is Cutaway or Clipped!) ===
        CYL   reactor_glow  POS 0 0 -0.5     RAD 0.85  LEN 5.2   SEG 20  ROT 90 0 0  LAYER interior
        CYL   hull_dark     POS 0 0 1.2      RAD 1.05  LEN 0.45  SEG 20  ROT 90 0 0  LAYER interior
        CYL   hull_dark     POS 0 0 -2.2     RAD 1.05  LEN 0.45  SEG 20  ROT 90 0 0  LAYER interior
        BOX   armor_trim    POS 0 -0.85 0.0  SIZE 3.6 0.22 8.2   LAYER interior

        # === External Sub-Model References (Thruster Pods & Sensor Dish) ===
        REF   "parts/thruster_pod.tdcad"  POS -2.85 0.1 -4.4  ROT 0 0 0
        REF   "parts/thruster_pod.tdcad"  POS  2.85 0.1 -4.4  ROT 0 0 0
        REF   "parts/thruster_pod.tdcad"  POS  0.0 -0.35 -5.4 ROT 0 0 0  SCALE 1.15 1.15 1.15
        REF   "parts/sensor_dish.tdcad"   POS  0.0  1.9  -2.2 ROT 0 25 0 LAYER greebles

        # === Inline Sub-Model Instances (Stabilizer Fins) ===
        REF   #wing_fin     POS -2.5 0.4 -2.2  ROT 0 0 24
        REF   #wing_fin     POS  2.5 0.4 -2.2  ROT 0 0 -24

        # === Procedural Sci-Fi Greeble Surfaces (Editable or Bakeable to Lines!) ===
        GREEBLE hull_plated POS 0 1.32 -1.2    SIZE 3.0 0.22 4.6  STYLE panels  DENSITY 4  HEIGHT 0.20  SEED 104  ACCENT hull_dark  LAYER greebles
        GREEBLE hull_dark   POS -2.32 0.0 0.8  SIZE 4.8 0.20 1.8  ROT 0 90 90   STYLE vents   DENSITY 4  HEIGHT 0.18  SEED 207  ACCENT armor_trim LAYER greebles
        GREEBLE hull_dark   POS  2.32 0.0 0.8  SIZE 4.8 0.20 1.8  ROT 0 -90 -90 STYLE vents   DENSITY 4  HEIGHT 0.18  SEED 207  ACCENT armor_trim LAYER greebles
        GREEBLE armor_trim  POS 0 -1.32 -1.6   SIZE 3.2 0.22 4.0  ROT 180 0 0   STYLE scatter DENSITY 4  HEIGHT 0.24  SEED 512  ACCENT hull_dark  LAYER greebles
        """;
}
