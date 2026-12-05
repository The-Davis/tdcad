using System.Globalization;
using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Math;
using Tdcad.Core.Scene;

namespace Tdcad.Core.Export;

public sealed record CameraExportInfo(Vec3 Eye, Vec3 Target, Vec3 Up, double FovDeg = 45.0, bool Orthographic = false);

public static class PovRayExporter
{
    private static string F(double v) => v.ToString("0.#####", CultureInfo.InvariantCulture);
    private static string V3(Vec3 v) => $"<{F(v.X)}, {F(v.Y)}, {F(v.Z)}>";
    private static string V2(Vec2 v) => $"<{F(v.X)}, {F(v.Y)}>";

    public static string Export(BuiltScene scene, CameraExportInfo? camera = null, string? sourceBaseDir = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine("// Exported by TDCAD for POV-Ray 3.7+");
        sb.AppendLine("#version 3.7;");
        sb.AppendLine("global_settings { assumed_gamma 1.0 radiosity { pretrace_start 0.08 pretrace_end 0.02 count 80 recursion_limit 2 } }");
        sb.AppendLine("#include \"colors.inc\"");
        sb.AppendLine();

        // Camera (POV-Ray is left-handed by default; setting right -x*image_width/image_height matches right-handed CAD coordinates!)
        Vec3 center = scene.TotalBounds.IsValid ? scene.TotalBounds.Center : Vec3.Zero;
        double rad = scene.TotalBounds.IsValid ? System.Math.Max(2.0, scene.TotalBounds.Radius) : 5.0;
        var cam = camera ?? new CameraExportInfo(center + new Vec3(rad * 1.9, rad * 1.35, rad * 2.1), center, Vec3.UnitY, 45.0);

        sb.AppendLine("camera {");
        if (cam.Orthographic) sb.AppendLine("  orthographic");
        sb.AppendLine($"  location {V3(cam.Eye)}");
        sb.AppendLine($"  look_at  {V3(cam.Target)}");
        sb.AppendLine($"  sky      {V3(cam.Up)}");
        sb.AppendLine("  right    -x * image_width / image_height");
        sb.AppendLine($"  angle    {F(cam.FovDeg)}");
        sb.AppendLine("}");
        sb.AppendLine();

        // Sci-fi 3-point space lighting + subtle dark sky sphere
        sb.AppendLine("sky_sphere {");
        sb.AppendLine("  pigment { gradient y color_map { [0.0 rgb <0.03, 0.04, 0.07>] [0.5 rgb <0.06, 0.08, 0.13>] [1.0 rgb <0.02, 0.03, 0.06>] } }");
        sb.AppendLine("}");
        sb.AppendLine($"light_source {{ {V3(center + new Vec3(rad * 4, rad * 5, rad * 4))} color rgb <1.15, 1.12, 1.05> }}");
        sb.AppendLine($"light_source {{ {V3(center + new Vec3(-rad * 4, rad * 2, -rad * 3))} color rgb <0.35, 0.48, 0.68> shadowless }}");
        sb.AppendLine($"light_source {{ {V3(center + new Vec3(0, -rad * 4, rad * 2))} color rgb <0.22, 0.25, 0.30> shadowless }}");
        sb.AppendLine();

        // Declare textures/materials
        sb.AppendLine("// === Materials ===");
        var matAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int idx = 0;
        foreach (var (name, mat) in scene.Materials)
        {
            string id = SanitizeId(name, idx++);
            matAliases[name] = id;
            EmitMaterial(sb, id, mat, sourceBaseDir);
        }
        sb.AppendLine();

        // Group triangles by (materialName, effectiveAlpha) into mesh2 or mesh blocks
        sb.AppendLine("// === Model Geometry ===");
        sb.AppendLine("union {");
        var groups = scene.Triangles.GroupBy(t => (t.MaterialName, AlphaBucket: (int)System.Math.Round(t.EffectiveAlpha * 100)));
        foreach (var grp in groups)
        {
            var mat = scene.Materials.TryGetValue(grp.Key.MaterialName, out var m) ? m : new MaterialDef();
            string matId = matAliases.TryGetValue(grp.Key.MaterialName, out var alias) ? alias : SanitizeId("default", 0);
            float alpha = grp.Key.AlphaBucket / 100f;

            sb.AppendLine("  mesh {");
            foreach (var tri in grp)
            {
                // Skip degenerate triangles
                if (Vec3.Cross(tri.P1 - tri.P0, tri.P2 - tri.P0).LengthSquared < 1e-12) continue;
                sb.AppendLine($"    triangle {{ {V3(tri.P0)}, {V3(tri.P1)}, {V3(tri.P2)} uv_vectors {V2(tri.Uv0)}, {V2(tri.Uv1)}, {V2(tri.Uv2)} }}");
            }
            if (System.Math.Abs(alpha - mat.Alpha) > 0.02f)
            {
                // Cutaway layer override alpha
                float transmit = System.Math.Clamp(1f - alpha, 0f, 0.95f);
                sb.AppendLine($"    texture {{ pigment {{ rgbt <{F(mat.Color.R)}, {F(mat.Color.G)}, {F(mat.Color.B)}, {F(transmit)}> }} finish {{ ambient 0.15 diffuse 0.65 specular 0.35 }} }}");
            }
            else
            {
                sb.AppendLine($"    texture {{ {matId} }}");
            }
            sb.AppendLine("  }");
        }

        // Export explicit LINE elements as thin glowing/colored cylinders
        double lineRad = System.Math.Max(0.015, rad * 0.004);
        foreach (var ln in scene.Lines.Where(l => l.IsExplicitLine))
        {
            if (Vec3.Distance(ln.P0, ln.P1) < 1e-5) continue;
            string matId = matAliases.TryGetValue(ln.MaterialName, out var alias) ? alias : SanitizeId("default", 0);
            sb.AppendLine($"  cylinder {{ {V3(ln.P0)}, {V3(ln.P1)}, {F(lineRad)} texture {{ {matId} }} }}");
        }

        sb.AppendLine("}");
        return sb.ToString();
    }

    private static void EmitMaterial(StringBuilder sb, string id, MaterialDef mat, string? sourceBaseDir)
    {
        float transmit = System.Math.Clamp(1f - mat.Alpha, 0f, 0.98f);
        sb.AppendLine($"#declare {id} = texture {{");
        if (!string.IsNullOrWhiteSpace(mat.TexturePath))
        {
            string texFile = mat.TexturePath.Replace('\\', '/');
            if (sourceBaseDir is not null && !Path.IsPathRooted(mat.TexturePath))
            {
                string abs = Path.GetFullPath(Path.Combine(sourceBaseDir, mat.TexturePath));
                if (File.Exists(abs)) texFile = abs.Replace('\\', '/');
            }
            string ext = Path.GetExtension(texFile).TrimStart('.').ToLowerInvariant();
            string povType = ext switch
            {
                "jpg" or "jpeg" => "jpeg",
                "tga" => "tga",
                "bmp" => "sys",
                _ => "png"
            };
            sb.AppendLine("  uv_mapping");
            sb.AppendLine($"  pigment {{ image_map {{ {povType} \"{texFile}\" }} scale <{F(1.0 / System.Math.Max(0.01, mat.Tile.X))}, {F(1.0 / System.Math.Max(0.01, mat.Tile.Y))}, 1> }}");
        }
        else if (transmit > 0.01f)
        {
            sb.AppendLine($"  pigment {{ rgbt <{F(mat.Color.R)}, {F(mat.Color.G)}, {F(mat.Color.B)}, {F(transmit)}> }}");
        }
        else
        {
            sb.AppendLine($"  pigment {{ rgb <{F(mat.Color.R)}, {F(mat.Color.G)}, {F(mat.Color.B)}> }}");
        }

        float spec = System.Math.Clamp(0.15f + (1f - mat.Roughness) * 0.75f, 0.05f, 0.95f);
        float rough = System.Math.Clamp(mat.Roughness * 0.25f, 0.005f, 0.4f);
        float refl = mat.Metallic * (1f - mat.Roughness) * 0.45f;

        sb.Append($"  finish {{ diffuse {F(0.75 - refl * 0.4)} specular {F(spec)} roughness {F(rough)}");
        if (mat.Metallic > 0.35f) sb.Append(" metallic");
        if (refl > 0.03f) sb.Append($" reflection {{ {F(refl)} }}");
        if (mat.Emissive > 0.01f) sb.Append($" emission {F(System.Math.Min(2.5f, mat.Emissive * 0.5f))}");
        sb.AppendLine(" }");
        sb.AppendLine("};");
    }

    private static string SanitizeId(string name, int fallbackIdx)
    {
        var sb = new StringBuilder("Mat_");
        foreach (char c in name)
            sb.Append(char.IsLetterOrDigit(c) ? c : '_');
        if (sb.Length == 4) sb.Append(fallbackIdx);
        return sb.ToString();
    }
}
