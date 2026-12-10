using System.Globalization;
using System.Text;
using Tdcad.Core.Document;
using Tdcad.Core.Scene;

namespace Tdcad.Core.Export;

public static class ObjExporter
{
    private static string F(double v) => v.ToString("0.#####", CultureInfo.InvariantCulture);

    public static (string ObjContent, string MtlContent) Export(BuiltScene scene, string mtlFileName = "model.mtl")
    {
        var obj = new StringBuilder();
        var mtl = new StringBuilder();

        obj.AppendLine("# Exported by TDCAD");
        obj.AppendLine($"mtllib {mtlFileName}");

        mtl.AppendLine("# Exported by TDCAD");
        foreach (var (name, mat) in scene.Materials)
        {
            mtl.AppendLine($"newmtl {name}");
            mtl.AppendLine($"Kd {F(mat.Color.R)} {F(mat.Color.G)} {F(mat.Color.B)}");
            mtl.AppendLine($"Ks {F(0.2 + (1 - mat.Roughness) * 0.6)} {F(0.2 + (1 - mat.Roughness) * 0.6)} {F(0.2 + (1 - mat.Roughness) * 0.6)}");
            mtl.AppendLine($"d {F(mat.Alpha)}");
            if (!string.IsNullOrWhiteSpace(mat.TexturePath))
                mtl.AppendLine($"map_Kd {mat.TexturePath}");
            mtl.AppendLine();
        }

        int vIndex = 1;
        string? activeMat = null;
        foreach (var tri in scene.Triangles)
        {
            if (activeMat != tri.MaterialName)
            {
                activeMat = tri.MaterialName;
                obj.AppendLine($"usemtl {activeMat}");
            }
            obj.AppendLine($"v {F(tri.P0.X)} {F(tri.P0.Y)} {F(tri.P0.Z)}");
            obj.AppendLine($"v {F(tri.P1.X)} {F(tri.P1.Y)} {F(tri.P1.Z)}");
            obj.AppendLine($"v {F(tri.P2.X)} {F(tri.P2.Y)} {F(tri.P2.Z)}");

            obj.AppendLine($"vt {F(tri.Uv0.X)} {F(tri.Uv0.Y)}");
            obj.AppendLine($"vt {F(tri.Uv1.X)} {F(tri.Uv1.Y)}");
            obj.AppendLine($"vt {F(tri.Uv2.X)} {F(tri.Uv2.Y)}");

            obj.AppendLine($"vn {F(tri.Normal0.X)} {F(tri.Normal0.Y)} {F(tri.Normal0.Z)}");
            obj.AppendLine($"vn {F(tri.Normal1.X)} {F(tri.Normal1.Y)} {F(tri.Normal1.Z)}");
            obj.AppendLine($"vn {F(tri.Normal2.X)} {F(tri.Normal2.Y)} {F(tri.Normal2.Z)}");

            int a = vIndex, b = vIndex + 1, c = vIndex + 2;
            obj.AppendLine($"f {a}/{a}/{a} {b}/{b}/{b} {c}/{c}/{c}");
            vIndex += 3;
        }

        return (obj.ToString(), mtl.ToString());
    }
}
