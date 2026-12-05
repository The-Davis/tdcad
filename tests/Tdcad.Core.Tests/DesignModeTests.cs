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

    [Theory]
    [InlineData(FuselageArchetype.AirSuperiority)]
    [InlineData(FuselageArchetype.Interceptor)]
    [InlineData(FuselageArchetype.SpaceViper)]
    [InlineData(FuselageArchetype.HeavyGunship)]
    public void FuselageBuilder_AllArchetypesLoftCleanlyWithExpectedDimensionsAndMounts(FuselageArchetype archetype)
    {
        var spec = FuselageSpec.FromArchetype(archetype);
        var built = AircraftFuselageBuilder.Build(spec);

        Assert.Equal(7, built.Stations.Count);
        Assert.NotEmpty(built.GeometryElements);
        Assert.True(built.MountPoints.Count >= 10);

        string text = string.Join(Environment.NewLine, built.AllDocumentElements.Select(e => TdcadSerializer.SerializeElement(e)));
        var doc = TdcadParser.Parse(text);
        Assert.Empty(doc.Diagnostics);

        var scene = SceneBuilder.Build(doc);
        Assert.True(scene.Triangles.Count >= 40);
        Assert.Equal(spec.Length, scene.TotalBounds.Size.Z, 1);
        Assert.Equal(spec.MaxWidth, scene.TotalBounds.Size.X, 1);

        var mounts = AircraftHardpoints.FindMounts(doc);
        Assert.True(mounts.ContainsKey(AircraftHardpoints.Cockpit));
        Assert.True(mounts.ContainsKey(AircraftHardpoints.WingLeft));
        Assert.True(mounts.ContainsKey(AircraftHardpoints.WingRight));
        Assert.True(mounts.ContainsKey(AircraftHardpoints.TailLeft));
        Assert.True(mounts.ContainsKey(AircraftHardpoints.EngineRight));
        Assert.True(mounts.ContainsKey(AircraftHardpoints.GearNose));
    }

    [Fact]
    public void FuselageBuilder_SubmodelPackagingAndFullBoltOnAssemblyWorksEndToEnd()
    {
        var spec = FuselageSpec.FromArchetype(FuselageArchetype.AirSuperiority);
        spec.PackageAsSubmodel = true;
        var built = AircraftFuselageBuilder.Build(spec);

        string fuselageText = string.Join(Environment.NewLine, built.AllDocumentElements.Select(e => TdcadSerializer.SerializeElement(e)));
        var doc = TdcadParser.Parse(fuselageText);
        Assert.Empty(doc.Diagnostics);
        Assert.Single(doc.Submodels);

        var mounts = AircraftHardpoints.FindMounts(doc);
        var cockpit = DesignModeHelpers.BuildBoltOnCockpit(mounts[AircraftHardpoints.Cockpit]);
        var wings = DesignModeHelpers.BuildSweptWingPair(
            rootX: System.Math.Abs(mounts[AircraftHardpoints.WingRight].X),
            rootY: mounts[AircraftHardpoints.WingRight].Y,
            rootLeadZ: mounts[AircraftHardpoints.WingRight].Z + 2.0);
        var tails = DesignModeHelpers.BuildTwinTailFins(rightTailMount: mounts[AircraftHardpoints.TailRight]);
        var engines = DesignModeHelpers.BuildAfterburnerNacellePair(rightEngineMount: mounts[AircraftHardpoints.EngineRight]);
        var gear = DesignModeHelpers.BuildBoltOnLandingGear(
            mounts[AircraftHardpoints.GearNose],
            mounts[AircraftHardpoints.GearMainLeft],
            mounts[AircraftHardpoints.GearMainRight]);

        var allBoltOns = cockpit.Concat(wings).Concat(tails).Concat(engines).Concat(gear);
        string fullText = fuselageText + Environment.NewLine +
            string.Join(Environment.NewLine, allBoltOns.Select(e => TdcadSerializer.SerializeElement(e)));

        var fullDoc = TdcadParser.Parse(fullText);
        Assert.Empty(fullDoc.Diagnostics);

        var fullScene = SceneBuilder.Build(fullDoc);
        Assert.True(fullScene.Triangles.Count > 200);
        // Landing gear should reach cleanly to ground Y = 0
        Assert.InRange(fullScene.TotalBounds.Min.Y, -0.05, 0.05);
    }
}
