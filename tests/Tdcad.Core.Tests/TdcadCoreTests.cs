using System.Text;
using System.Text.Json;
using Tdcad.Core.Document;
using Tdcad.Core.Editing;
using Tdcad.Core.Export;
using Tdcad.Core.Greebling;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;
using Tdcad.Core.Scene;
using Xunit;

namespace Tdcad.Core.Tests;

public class TdcadCoreTests
{
    private const string SampleDoc = """
        # Test Sci-Fi Module
        UNIT meters
        MAT hull   COLOR #7A828C  ROUGH 0.40  METAL 0.70  TEXTURE "hull.png"  TILE 2 2
        MAT glass  COLOR #48C4FF  ALPHA 0.30
        LAYER outer CUTAWAY ALPHA 0.25
        BEGIN SUBMODEL fin
          BOX hull POS 0 0 0 SIZE 0.5 1 2
        END SUBMODEL
        PT   anchor1  1 2 3  // keep this comment
        LINE hull     0 0 0   4 0 0
        TRI  hull     0 0 0   2 0 0   1 2 0
        QUAD glass    0 0 0   2 0 0   2 2 0   0 2 0  LAYER outer
        BOX  hull     POS 0 0 0  SIZE 4 2 6  ROT 0 15 0  LAYER outer
        CYL  hull     POS 2 0 0  RAD 0.5 LEN 3 SEG 16
        REF  #fin     POS -3 0 0  ROT 0 90 0
        GREEBLE hull  POS 0 1 0  SIZE 3 0.2 3  STYLE panels  DENSITY 3  HEIGHT 0.2  SEED 77
        """;

    [Fact]
    public void Parser_ParsesAllElementsWithoutErrors()
    {
        var doc = TdcadParser.Parse(SampleDoc);

        Assert.Empty(doc.Diagnostics);
        Assert.Equal("meters", doc.Unit);
        Assert.True(doc.Materials.ContainsKey("hull"));
        Assert.Equal("hull.png", doc.Materials["hull"].TexturePath);
        Assert.Equal(0.30f, doc.Materials["glass"].Alpha, 2);
        Assert.True(doc.Layers["outer"].Cutaway);
        Assert.True(doc.Submodels.ContainsKey("fin"));
        Assert.Single(doc.Submodels["fin"]);
    }

    [Fact]
    public void Transform_TranslatePreservesCommentsAndUpdatesCoordinates()
    {
        var doc = TdcadParser.Parse(SampleDoc);
        int ptLine = doc.Lines.First(l => l.Element is PtElement).LineNumber;

        string moved = TransformService.TranslateLines(SampleDoc, doc, [ptLine], new Vec3(0.5, -1.0, 2.25));
        var reparsed = TdcadParser.Parse(moved);
        var pt = Assert.IsType<PtElement>(reparsed.GetLine(ptLine)!.Element);

        Assert.Equal(1.5, pt.Position.X, 4);
        Assert.Equal(1.0, pt.Position.Y, 4);
        Assert.Equal(5.25, pt.Position.Z, 4);
        Assert.Contains("// keep this comment", reparsed.GetLine(ptLine)!.RawText);
    }

    [Fact]
    public void SceneBuilder_BuildsTrianglesCutawayAndPicksFaces()
    {
        var doc = TdcadParser.Parse(SampleDoc);
        var scene = SceneBuilder.Build(doc);

        Assert.True(scene.Triangles.Count > 30);
        Assert.Single(scene.Points);
        Assert.Contains(scene.Triangles, t => t.IsCutaway && t.EffectiveAlpha <= 0.26f);

        // Ray straight toward the BOX / QUAD at origin from +Z
        var ray = new Ray(new Vec3(0.5, 0.5, 20), new Vec3(0, 0, -1));
        var hit = scene.Pick(ray);
        Assert.NotNull(hit);
        Assert.True(hit!.Distance > 0);
    }

    [Fact]
    public void GreebleGenerator_IsDeterministicAndBakeable()
    {
        var g = new GreebleElement
        {
            Material = "hull",
            Position = new Vec3(0, 2, 0),
            Size = new Vec3(4, 0.2, 4),
            Style = GreebleStyle.Scatter,
            Density = 4,
            Height = 0.2,
            Seed = 1234
        };

        var a = GreebleGenerator.BakeToWorldElements(g);
        var b = GreebleGenerator.BakeToWorldElements(g);

        Assert.NotEmpty(a);
        Assert.Equal(a.Count, b.Count);
    }

    [Fact]
    public void ExplodeLine_ConvertsBoxAndGreebleToEditableLines()
    {
        var doc = TdcadParser.Parse(SampleDoc);
        int boxLine = doc.Lines.First(l => l.SubmodelScope is null && l.Element is BoxElement).LineNumber;
        string explodedBox = TransformService.ExplodeLine(SampleDoc, doc, boxLine);
        var boxDoc = TdcadParser.Parse(explodedBox);
        Assert.Equal(7, boxDoc.Lines.Count(l => l.Element is QuadElement)); // 1 original + 6 from box

        int greebleLine = doc.Lines.First(l => l.Element is GreebleElement).LineNumber;
        string explodedGreeble = TransformService.ExplodeLine(SampleDoc, doc, greebleLine);
        var gDoc = TdcadParser.Parse(explodedGreeble);
        Assert.Empty(gDoc.Diagnostics);
        Assert.True(gDoc.Lines.Count > doc.Lines.Count);
    }

    [Fact]
    public void PipeBuilder_ConnectsWaypointsWithCylindersAndJoints()
    {
        var pipe = GreebleGenerator.BuildPipeRun(
            [new Vec3(0, 0, 0), new Vec3(3, 0, 0), new Vec3(3, 2, 0)],
            0.15,
            "hull");
        Assert.Equal(3, pipe.Count); // 2 cylinders + 1 elbow collar
    }

    [Fact]
    public void PovRayExporter_EmitsValidPovSceneWithMaterialsAndGeometry()
    {
        var doc = TdcadParser.Parse(SampleDoc);
        var scene = SceneBuilder.Build(doc);
        string pov = PovRayExporter.Export(scene);

        Assert.Contains("#version 3.7;", pov);
        Assert.Contains("camera {", pov);
        Assert.Contains("image_map", pov);
        Assert.Contains("rgbt", pov);
        Assert.Contains("triangle {", pov);
    }

    [Fact]
    public void GltfExporter_ProducesValidGlbBinary()
    {
        var doc = TdcadParser.Parse(SampleDoc);
        var scene = SceneBuilder.Build(doc);
        byte[] glb = GltfExporter.ExportGlb(scene);

        Assert.True(glb.Length > 100);
        // Check GLB magic "glTF" (0x46546C67) and version 2
        Assert.Equal(0x46546C67u, BitConverter.ToUInt32(glb, 0));
        Assert.Equal(2u, BitConverter.ToUInt32(glb, 4));
        Assert.Equal((uint)glb.Length, BitConverter.ToUInt32(glb, 8));

        // Verify JSON chunk parses cleanly
        int jsonLen = (int)BitConverter.ToUInt32(glb, 12);
        Assert.Equal(0x4E4F534Au, BitConverter.ToUInt32(glb, 16));
        string json = Encoding.UTF8.GetString(glb, 20, jsonLen);
        using var parsed = JsonDocument.Parse(json);
        Assert.Equal("2.0", parsed.RootElement.GetProperty("asset").GetProperty("version").GetString());
        Assert.True(parsed.RootElement.GetProperty("materials").GetArrayLength() >= 2);
    }
}
