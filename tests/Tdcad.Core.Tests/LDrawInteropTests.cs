using Tdcad.Core.Interop.LDraw;
using Tdcad.Core.Parser;
using Tdcad.Core.Scene;
using Xunit;

namespace Tdcad.Core.Tests;

public class LDrawInteropTests
{
    [Fact]
    public void ColorTable_DecodesDirectRgbTranslucentAndDitheredLegacyCodes()
    {
        var table = new LDrawColorTable();

        // 0x029BC29B = 43762331 (opaque 24-bit RGB #9BC29B)
        var opaque = table.Resolve(43762331);
        Assert.Equal(1.0f, opaque.Alpha);
        Assert.InRange(opaque.Color.R, 0.59f, 0.62f);
        Assert.InRange(opaque.Color.G, 0.75f, 0.77f);

        // 0x03C8C9EE = 63490542 (translucent bridge glass #C8C9EE)
        var trans = table.Resolve(63490542);
        Assert.True(trans.Alpha < 0.6f);
        Assert.InRange(trans.Color.B, 0.92f, 0.95f);

        // 0x049A99A9 = 77240745 (classic 12-bit dithered olive-sage #99AA99)
        var dith = table.Resolve(77240745);
        Assert.Equal(1.0f, dith.Alpha);
        Assert.InRange(dith.Color.R, 0.58f, 0.62f);
        Assert.InRange(dith.Color.G, 0.65f, 0.68f);

        var scifiMat = table.ToMaterialDef(dith, modernizeSciFi: true);
        Assert.True(scifiMat.Metallic >= 0.5f);
    }

    [Fact]
    public void Converter_StripsStudsJoinsAdjacentBricksAndConvertsLibraryBatch()
    {
        string tmpRoot = Path.Combine(Path.GetTempPath(), "tdcad_ldraw_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            string pDir = Path.Combine(tmpRoot, "p");
            string partsDir = Path.Combine(tmpRoot, "parts");
            string outDir = Path.Combine(tmpRoot, "out_lib");
            Directory.CreateDirectory(pDir);
            Directory.CreateDirectory(partsDir);

            // Minimal stud primitive
            File.WriteAllText(Path.Combine(pDir, "stud.dat"), """
                0 Stud
                4 16 -6 -4 -6 6 -4 -6 6 -4 6 -6 -4 6
                """);

            // Standard rectangular 1x1 Brick referencing stud.dat
            File.WriteAllText(Path.Combine(partsDir, "testbrick.dat"), """
                0 Brick 1 x 1
                1 16 0 0 0 1 0 0 0 1 0 0 0 1 stud.dat
                4 16 -10 0 -10 10 0 -10 10 0 10 -10 0 10
                4 16 -10 24 10 10 24 10 10 24 -10 -10 24 -10
                4 16 -10 0 -10 -10 24 -10 10 24 -10 10 0 -10
                4 16 10 0 10 10 24 10 -10 24 10 -10 0 10
                4 16 -10 0 10 -10 24 10 -10 24 -10 -10 0 -10
                4 16 10 0 -10 10 24 -10 10 24 10 10 0 10
                """);

            // Model with 2 side-by-side touching bricks (should join into 1 single BOX!)
            string modelPath = Path.Combine(tmpRoot, "two_bricks.ldr");
            File.WriteAllText(modelPath, """
                0 Two Bricks
                1 7 0 0 0 1 0 0 0 1 0 0 0 1 testbrick.dat
                1 7 20 0 0 1 0 0 0 1 0 0 0 1 testbrick.dat
                """);

            var opts = new LDrawImportOptions
            {
                LDrawLibraryRoot = tmpRoot,
                LduToMeters = 0.1,
                StripLegoStuds = true,
                JoinAdjacentBlocks = true,
                WeldInternalFaces = true
            };

            var (src, els, rep) = LDrawConverter.ConvertModelToTdcad(modelPath, opts);
            Assert.True(rep.StudsStripped >= 2);
            Assert.Empty(rep.MissingParts);

            // Two touching 2m x 2.4m x 2m bricks should have merged into ONE 4m x 2.4m x 2m BOX!
            var boxes = els.OfType<Tdcad.Core.Document.BoxElement>().ToList();
            Assert.Single(boxes);
            Assert.InRange(boxes[0].Size.X, 3.95, 4.05);
            Assert.InRange(boxes[0].Size.Y, 2.35, 2.45);
            Assert.InRange(boxes[0].Size.Z, 1.95, 2.05);

            var parsed = TdcadParser.Parse(src);
            Assert.Empty(parsed.Diagnostics);
            Assert.Equal(12, SceneBuilder.Build(parsed).Triangles.Count);

            // Repeatable batch library conversion test
            var batchRep = LDrawConverter.ConvertLibraryPartsAndPrimitives(tmpRoot, outDir);
            Assert.Equal(1, batchRep.PrimitivesConverted);
            Assert.Equal(1, batchRep.PartsConverted);
            Assert.Equal(0, batchRep.FailedCount);
            Assert.True(File.Exists(Path.Combine(outDir, "p", "stud.tdcad")));
            Assert.True(File.Exists(Path.Combine(outDir, "parts", "testbrick.tdcad")));
        }
        finally
        {
            if (Directory.Exists(tmpRoot))
                Directory.Delete(tmpRoot, recursive: true);
        }
    }

    [Fact]
    public void AvengerModernizer_ProducesValidZeroDiagnosticSciFiBattlecruiserWhenModelPresent()
    {
        // Locate workspace root (works regardless of test bin working directory)
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        string? wsRoot = null;
        for (int i = 0; i < 8 && dir is not null; i++)
        {
            if (File.Exists(Path.Combine(dir.FullName, "tdcad.slnx")))
            {
                wsRoot = dir.FullName;
                break;
            }
            dir = dir.Parent;
        }
        if (wsRoot is null) return;

        string avengerPath = Path.Combine(wsRoot, "Models", "Avenger Class Battlecruiser", "Avenger.ldr");
        string ldrawRoot = Path.Combine(wsRoot, "ldraw");
        if (!File.Exists(avengerPath) || !Directory.Exists(ldrawRoot)) return;

        var (src, rep) = AvengerModernizer.Modernize(avengerPath, ldrawRoot, scale: 0.10);
        Assert.Equal(2, rep.HellgunTurretsUpgraded);
        Assert.True(rep.BroadsideBatteriesUpgraded >= 16);
        Assert.True(rep.MissileBaysUpgraded >= 6);
        Assert.Equal(6, rep.EngineNacellesUpgraded);

        var parsed = TdcadParser.Parse(src);
        Assert.Empty(parsed.Diagnostics);
        Assert.True(parsed.Layers.ContainsKey("avenger_bridge"));
        Assert.True(parsed.Layers.ContainsKey("avenger_engines"));
        Assert.True(parsed.Layers.ContainsKey("avenger_hellgun"));
        Assert.True(parsed.Layers.ContainsKey("missile_bays_open"));
        Assert.True(parsed.Layers.ContainsKey("missile_bays_closed"));
    }
}
