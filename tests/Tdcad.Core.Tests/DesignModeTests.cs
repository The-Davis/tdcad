using Tdcad.Core.Document;
using Tdcad.Core.Editing;
using Tdcad.Core.Math;
using Tdcad.Core.Modes;
using Tdcad.Core.Parser;
using Tdcad.Core.Scene;
using Xunit;

namespace Tdcad.Core.Tests;

public class DesignModeTests
{
    [Fact]
    public void Catalog_ProvidesAllFiveModesWithDistinctScalesAndOverlays()
    {
        Assert.Equal(5, DesignModeCatalog.All.Count);

        var human = DesignModeCatalog.Get(DesignMode.HumanScale);
        var ship = DesignModeCatalog.Get(DesignMode.Starships);
        Assert.True(human.GridSpacing < ship.GridSpacing);
        Assert.Equal(4, human.NudgePresets.Length);

        foreach (var profile in DesignModeCatalog.All)
        {
            var overlay = DesignModeCatalog.BuildReferenceOverlay(profile.Mode);
            Assert.NotEmpty(overlay.Lines);
            Assert.NotEmpty(profile.RoadmapHighlights);
        }
    }

    [Fact]
    public void ModeHelpers_GenerateValidSerializableGeometryForEveryMode()
    {
        var allBatches = new List<List<TdcadElement>>
        {
            DesignModeHelpers.BuildHumanMannequinCutaway(),
            DesignModeHelpers.BuildBattleArmorStarter(),
            DesignModeHelpers.BuildInfantryRifleBlank(),
            DesignModeHelpers.BuildTankTreadAssembly(roadWheels: 6, symmetricPair: true, includeSkirts: true),
            DesignModeHelpers.BuildArmoredWheelPair(axles: 3),
            DesignModeHelpers.BuildTankTurret(),
            DesignModeHelpers.BuildMechLegPair(),
            DesignModeHelpers.BuildMechCockpitTorso(),
            DesignModeHelpers.BuildMechMissilePod(new Vec3(2, 8, 0)),
            DesignModeHelpers.BuildSweptWingPair(halfSpan: 7.0, sweepBack: 3.5),
            DesignModeHelpers.BuildFighterFuselage(),
            DesignModeHelpers.BuildTwinTailFins(),
            DesignModeHelpers.BuildAfterburnerNacellePair(),
            DesignModeHelpers.BuildStarshipDeckSection(decks: 3),
            DesignModeHelpers.BuildBridgeTower(),
            DesignModeHelpers.BuildEngineBank(),
            DesignModeHelpers.BuildCapitalTurret(new Vec3(0, 5, 0))
        };

        foreach (var batch in allBatches)
        {
            Assert.NotEmpty(batch);
            string text = string.Join(Environment.NewLine, batch.Select(e => TdcadSerializer.SerializeElement(e)));
            var doc = TdcadParser.Parse(text);
            Assert.Empty(doc.Diagnostics);

            var scene = SceneBuilder.Build(doc);
            Assert.True(scene.Triangles.Count > 0, "Expected helper batch to produce renderable triangles.");
        }
    }

    [Fact]
    public void TransformService_MirrorX_FlipsPositionAndPreservesNormals()
    {
        var src = """
            BOX armor_white POS 2.5 1.0 -0.5 SIZE 1 1 2 ROT 10 20 30
            QUAD armor_white 1 0 0   3 0 0   3 2 0   1 2 0
            """;
        var doc = TdcadParser.Parse(src);
        string mirrored = TransformService.MirrorLinesX(src, doc, [1, 2]);
        var reparsed = TdcadParser.Parse(mirrored);

        Assert.Empty(reparsed.Diagnostics);
        var boxes = reparsed.Lines.Select(l => l.Element).OfType<BoxElement>().ToList();
        Assert.Equal(2, boxes.Count);
        Assert.Equal(-2.5, boxes[1].Position.X, 4);
        Assert.Equal(1.0, boxes[1].Position.Y, 4);
        Assert.Equal(-20.0, boxes[1].RotationDeg.Y, 4);
        Assert.Equal(-30.0, boxes[1].RotationDeg.Z, 4);

        var quads = reparsed.Lines.Select(l => l.Element).OfType<QuadElement>().ToList();
        Assert.Equal(2, quads.Count);
        Assert.Equal(-1.0, quads[1].P1.X, 4);
        Assert.Equal(-3.0, quads[1].P3.X, 4);
    }
}
