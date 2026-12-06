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
    public void Catalog_ProvidesAllSixModesWithDistinctScalesAndOverlays()
    {
        Assert.Equal(6, DesignModeCatalog.All.Count);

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
    [InlineData(FuselageArchetype.StarfighterX)]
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
        var hullBounds = BBox.Empty;
        foreach (var t in scene.Triangles)
        {
            hullBounds.Expand(t.P0);
            hullBounds.Expand(t.P1);
            hullBounds.Expand(t.P2);
        }
        Assert.Equal(spec.Length, hullBounds.Size.Z, 1);
        Assert.Equal(spec.MaxWidth, hullBounds.Size.X, 1);

        var mounts = AircraftHardpoints.FindMounts(doc);
        Assert.True(mounts.ContainsKey(AircraftHardpoints.Cockpit));
        Assert.True(mounts.ContainsKey(AircraftHardpoints.WingLeft));
        Assert.True(mounts.ContainsKey(AircraftHardpoints.WingRight));
        Assert.True(mounts.ContainsKey(AircraftHardpoints.EngineRight));
        Assert.True(mounts.ContainsKey(AircraftHardpoints.GearNose));
        if (spec.Mounts.IncludeTail)
            Assert.True(mounts.ContainsKey(AircraftHardpoints.TailLeft));
        if (spec.Mounts.IncludeDroidSocket)
            Assert.True(mounts.ContainsKey(AircraftHardpoints.DroidSocket));
        if (spec.Mounts.IncludeQuadEngines)
            Assert.True(mounts.ContainsKey(AircraftHardpoints.EngineUpperRight));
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

    [Fact]
    public void XWingAssembly_FullHexFuselageSFoilsQuadEnginesCannonsAndDroidBuildsCleanly()
    {
        // 1. Generate X-Class Hex Starfighter fuselage
        var fuseSpec = FuselageSpec.FromArchetype(FuselageArchetype.StarfighterX);
        var fuse = AircraftFuselageBuilder.Build(fuseSpec);
        string fuseText = string.Join(Environment.NewLine, fuse.AllDocumentElements.Select(e => TdcadSerializer.SerializeElement(e)));
        var fuseDoc = TdcadParser.Parse(fuseText);
        Assert.Empty(fuseDoc.Diagnostics);

        var mounts = AircraftHardpoints.FindMounts(fuseDoc);
        Assert.True(mounts.ContainsKey(AircraftHardpoints.DroidSocket));
        Assert.True(mounts.ContainsKey(AircraftHardpoints.WingRight));

        // 2. Bolt on S-Foils in Attack Position (4 wings + 4 inboard engines + 4 wingtip laser cannons!)
        var attackSpec = WingSpec.FromArchetype(WingArchetype.XWingAttack, mounts[AircraftHardpoints.WingRight]);
        var attackWings = AircraftWingBuilder.Build(attackSpec);
        Assert.Equal(4, attackWings.Previews.Count);
        Assert.Equal(4, attackWings.MountPoints.Count);
        Assert.All(attackWings.Previews, p =>
        {
            Assert.NotNull(p.EngineCenter);
            Assert.NotNull(p.CannonEnd);
        });

        // Verify upper and lower wingtips spread vertically in Attack mode vs flat in Cruise mode
        double attackSpreadY = attackWings.Previews.Max(p => p.TipLead.Y) - attackWings.Previews.Min(p => p.TipLead.Y);
        var cruiseSpec = WingSpec.FromArchetype(WingArchetype.XWingCruise, mounts[AircraftHardpoints.WingRight]);
        var cruiseWings = AircraftWingBuilder.Build(cruiseSpec);
        double cruiseSpreadY = cruiseWings.Previews.Max(p => p.TipLead.Y) - cruiseWings.Previews.Min(p => p.TipLead.Y);
        Assert.True(attackSpreadY > cruiseSpreadY + 1.5);

        // 3. Bolt on Faceted Starfighter Canopy + Astromech Droid + Landing Gear
        var canopyAndDroid = DesignModeHelpers.BuildFacetedStarfighterCanopy(
            mounts[AircraftHardpoints.Cockpit],
            mounts[AircraftHardpoints.DroidSocket]);
        var gear = DesignModeHelpers.BuildBoltOnLandingGear(
            mounts[AircraftHardpoints.GearNose],
            mounts[AircraftHardpoints.GearMainLeft],
            mounts[AircraftHardpoints.GearMainRight]);

        var fullElements = fuse.AllDocumentElements
            .Concat(attackWings.AllDocumentElements)
            .Concat(canopyAndDroid)
            .Concat(gear);
        string fullText = string.Join(Environment.NewLine, fullElements.Select(e => TdcadSerializer.SerializeElement(e)));

        var fullDoc = TdcadParser.Parse(fullText);
        Assert.Empty(fullDoc.Diagnostics);
        var scene = SceneBuilder.Build(fullDoc);
        Assert.True(scene.Triangles.Count > 500);
        // Full span should be ~11m+ across X and ~12.6m long across Z
        Assert.True(scene.TotalBounds.Size.X > 10.0);
        Assert.True(scene.TotalBounds.Size.Z >= 12.5);
    }

    [Theory]
    [InlineData(WingArchetype.XWingAttack)]
    [InlineData(WingArchetype.XWingCruise)]
    [InlineData(WingArchetype.StealthSwept)]
    [InlineData(WingArchetype.DeltaInterceptor)]
    [InlineData(WingArchetype.ForwardSwept)]
    [InlineData(WingArchetype.GullWingCranked)]
    public void WingBuilder_AllArchetypesBuildWithoutDiagnostics(WingArchetype archetype)
    {
        var spec = WingSpec.FromArchetype(archetype);
        var built = AircraftWingBuilder.Build(spec);
        string text = string.Join(Environment.NewLine, built.AllDocumentElements.Select(e => TdcadSerializer.SerializeElement(e)));
        var doc = TdcadParser.Parse(text);
        Assert.Empty(doc.Diagnostics);
        var scene = SceneBuilder.Build(doc);
        Assert.True(scene.Triangles.Count > 10);
    }

    [Fact]
    public void AircraftSuite_CanopiesIntakesNozzlesTailsOrdnanceAndVtolGearAllRoundTripCleanly()
    {
        // Build Ogive stealth fuselage to populate all standard mount points
        var fuseSpec = FuselageSpec.FromArchetype(FuselageArchetype.AirSuperiority);
        fuseSpec.NoseStyle = NoseConeStyle.OgiveCurve;
        fuseSpec.Mounts.IncludeDroidSocket = true;
        fuseSpec.Mounts.IncludeQuadEngines = true;
        var fuse = AircraftFuselageBuilder.Build(fuseSpec);
        string fuseText = string.Join(Environment.NewLine, fuse.AllDocumentElements.Select(e => TdcadSerializer.SerializeElement(e)));
        var fuseDoc = TdcadParser.Parse(fuseText);
        Assert.Empty(fuseDoc.Diagnostics);
        var mounts = AircraftHardpoints.FindMounts(fuseDoc);

        // 1. All 3 canopy styles + sight-line cone
        foreach (var style in Enum.GetValues<CanopyStyle>())
        {
            var cSpec = CanopySpec.FromStyle(style, mounts[AircraftHardpoints.Cockpit], mounts[AircraftHardpoints.DroidSocket]);
            var els = AircraftCanopyBuilder.Build(cSpec);
            string txt = string.Join(Environment.NewLine, els.Select(e => TdcadSerializer.SerializeElement(e)));
            var doc = TdcadParser.Parse(txt);
            Assert.Empty(doc.Diagnostics);
            Assert.True(SceneBuilder.Build(doc).Triangles.Count > 20);
        }

        var overlay = DesignModeCatalog.BuildReferenceOverlay(DesignMode.Aircraft, mounts[AircraftHardpoints.Cockpit]);
        Assert.True(overlay.Lines.Count >= 20);

        // 2. All Intake styles & placements
        foreach (var iStyle in Enum.GetValues<IntakeStyle>())
        foreach (var iPlace in Enum.GetValues<IntakePlacement>())
        {
            var els = AircraftPropulsionAndTailBuilder.BuildIntakes(new IntakeSpec { Style = iStyle, Placement = iPlace }, mounts);
            var doc = TdcadParser.Parse(string.Join(Environment.NewLine, els.Select(e => TdcadSerializer.SerializeElement(e))));
            Assert.Empty(doc.Diagnostics);
        }

        // 3. Both Nozzle styles & all Engine layouts
        foreach (var nStyle in Enum.GetValues<NozzleStyle>())
        foreach (var eLayout in Enum.GetValues<EngineMountLayout>())
        {
            var els = AircraftPropulsionAndTailBuilder.BuildNozzles(new NozzleSpec { Style = nStyle, Layout = eLayout, VectorPitchDeg = 12 }, mounts);
            var doc = TdcadParser.Parse(string.Join(Environment.NewLine, els.Select(e => TdcadSerializer.SerializeElement(e))));
            Assert.Empty(doc.Diagnostics);
        }

        // 4. All 4 Tail styles + Canards + Ventral Strakes
        foreach (var tStyle in Enum.GetValues<TailStyle>())
        {
            var els = AircraftPropulsionAndTailBuilder.BuildTailAndStabilizers(new TailSpec
            {
                Style = tStyle,
                IncludeHorizStabilators = true,
                IncludeCanards = true,
                IncludeVentralStrakes = true
            }, mounts);
            var doc = TdcadParser.Parse(string.Join(Environment.NewLine, els.Select(e => TdcadSerializer.SerializeElement(e))));
            Assert.Empty(doc.Diagnostics);
        }

        // 5. All 4 Ordnance stores & both Landing Gear styles + Clearance check
        foreach (var oType in Enum.GetValues<OrdnanceType>())
        {
            var els = AircraftOrdnanceAndGearBuilder.BuildOrdnancePylons(new OrdnanceSpec { Loadout = oType }, mounts);
            var doc = TdcadParser.Parse(string.Join(Environment.NewLine, els.Select(e => TdcadSerializer.SerializeElement(e))));
            Assert.Empty(doc.Diagnostics);
        }

        var fuseScene = SceneBuilder.Build(fuseDoc);
        foreach (var gStyle in Enum.GetValues<LandingGearStyle>())
        {
            var (els, report) = AircraftOrdnanceAndGearBuilder.BuildLandingGear(new LandingGearSpec { Style = gStyle }, mounts, fuseScene.TotalBounds);
            var doc = TdcadParser.Parse(string.Join(Environment.NewLine, els.Select(e => TdcadSerializer.SerializeElement(e))));
            Assert.Empty(doc.Diagnostics);
            Assert.True(doc.Layers.ContainsKey("landing_gear_deployed"));
            Assert.True(doc.Layers.ContainsKey("landing_gear_retracted"));
            Assert.True(report.BellyClearanceMeters > 0.2);
            Assert.True(report.MaxTailStrikePitchDeg > 0);
        }
    }

    [Fact]
    public void LiveBilateralSymmetry_MovesRotatesDeletesAndInsertsMirroredTwins()
    {
        var src = """
            BOX hull_gray POS  2.0 1.0 -1.0 SIZE 1 1 2 ROT 5 10 15
            BOX hull_gray POS -2.0 1.0 -1.0 SIZE 1 1 2 ROT 5 -10 -15
            BOX hull_gray POS  0.0 1.0  0.0 SIZE 2 1 4
            """;
        var doc = TdcadParser.Parse(src);

        // Moving line 1 (+X) by (+0.5, +0.2, -0.3) must automatically move line 2 (-X) by (-0.5, +0.2, -0.3)!
        string moved = TransformService.TranslateLinesSymmetricX(src, doc, [1], new Vec3(0.5, 0.2, -0.3));
        var movedDoc = TdcadParser.Parse(moved);
        var b1 = Assert.IsType<BoxElement>(movedDoc.GetLine(1)!.Element);
        var b2 = Assert.IsType<BoxElement>(movedDoc.GetLine(2)!.Element);
        Assert.Equal(2.5, b1.Position.X, 4);
        Assert.Equal(-2.5, b2.Position.X, 4);
        Assert.Equal(1.2, b2.Position.Y, 4);
        Assert.Equal(-1.3, b2.Position.Z, 4);

        // Rotating line 1 by (0, +15, 0) must rotate twin line 2 by (0, -15, 0)
        string rotated = TransformService.RotateLinesSymmetricX(moved, movedDoc, [1], new Vec3(0, 15, 0));
        var rotDoc = TdcadParser.Parse(rotated);
        var rb1 = Assert.IsType<BoxElement>(rotDoc.GetLine(1)!.Element);
        var rb2 = Assert.IsType<BoxElement>(rotDoc.GetLine(2)!.Element);
        Assert.Equal(25.0, rb1.RotationDeg.Y, 4);
        Assert.Equal(-25.0, rb2.RotationDeg.Y, 4);

        // Deleting line 1 must also delete twin line 2 while keeping centerline line 3
        string deleted = TransformService.DeleteLinesSymmetricX(rotated, rotDoc, [1]);
        var delDoc = TdcadParser.Parse(deleted);
        Assert.Single(delDoc.GetMainGeometryLines());

        // Inserting an off-center element expands with its mirror; centerline element stays single
        var expanded = TransformService.ExpandOffCenterWithMirrorX(
        [
            new BoxElement { Material = "hull_gray", Position = new Vec3(3.0, 1.0, 0), Size = Vec3.One },
            new BoxElement { Material = "hull_gray", Position = new Vec3(0.0, 1.0, 0), Size = Vec3.One }
        ]);
        Assert.Equal(3, expanded.Count);
    }

    [Theory]
    [InlineData(VehicleArchetype.MainBattleTank)]
    [InlineData(VehicleArchetype.ArmoredPersonnelCarrier)]
    [InlineData(VehicleArchetype.ScoutBuggy)]
    [InlineData(VehicleArchetype.Hovertank)]
    [InlineData(VehicleArchetype.MobileArtillery)]
    public void VehicleHullBuilder_AllArchetypesGenerateValidSlopedHullsAndMounts(VehicleArchetype archetype)
    {
        var spec = VehicleHullSpec.FromArchetype(archetype);
        var built = VehicleHullBuilder.Build(spec);

        Assert.NotEmpty(built.GeometryElements);
        Assert.True(built.ApproachAngleDeg > 10 && built.ApproachAngleDeg < 85);
        Assert.True(built.DepartureAngleDeg > 10 && built.DepartureAngleDeg < 85);

        string text = string.Join(Environment.NewLine, built.AllDocumentElements.Select(e => TdcadSerializer.SerializeElement(e)));
        var doc = TdcadParser.Parse(text);
        Assert.Empty(doc.Diagnostics);
        Assert.True(SceneBuilder.Build(doc).Triangles.Count >= 30);

        var mounts = VehicleHardpoints.FindMounts(doc);
        Assert.True(mounts.ContainsKey(VehicleHardpoints.Turret));
        Assert.True(mounts.ContainsKey(VehicleHardpoints.PropulsionLeft));
        Assert.True(mounts.ContainsKey(VehicleHardpoints.PropulsionRight));
        Assert.True(mounts.ContainsKey(VehicleHardpoints.Glacis));
        Assert.True(mounts.ContainsKey(VehicleHardpoints.InteriorDriver));
    }

    [Theory]
    [InlineData(VehiclePropulsionType.TrackedWithAxles)]
    [InlineData(VehiclePropulsionType.TrackWheelsAndAxlesOnly)]
    [InlineData(VehiclePropulsionType.WheeledWithAxles)]
    [InlineData(VehiclePropulsionType.SkirtedHover)]
    [InlineData(VehiclePropulsionType.MagLev)]
    [InlineData(VehiclePropulsionType.AntiGravity)]
    [InlineData(VehiclePropulsionType.RepulsorLift)]
    public void VehiclePropulsionBuilder_AllSevenSystemsBuildCleanlyWithMobilityReport(VehiclePropulsionType type)
    {
        var hull = VehicleHullBuilder.Build(VehicleHullSpec.FromArchetype(VehicleArchetype.MainBattleTank));
        var hullDoc = TdcadParser.Parse(string.Join(Environment.NewLine, hull.AllDocumentElements.Select(e => TdcadSerializer.SerializeElement(e))));
        var mounts = VehicleHardpoints.FindMounts(hullDoc);
        var hullBounds = SceneBuilder.Build(hullDoc).TotalBounds;

        var (els, mobility) = VehiclePropulsionBuilder.Build(new VehiclePropulsionSpec { Type = type }, mounts, hullBounds);
        string text = string.Join(Environment.NewLine, els.Select(e => TdcadSerializer.SerializeElement(e)));
        var doc = TdcadParser.Parse(text);

        Assert.Empty(doc.Diagnostics);
        Assert.True(SceneBuilder.Build(doc).Triangles.Count > 20);
        Assert.True(mobility.BellyClearanceMeters > 0);
        Assert.True(mobility.ApproachAngleDeg > 0);
    }

    [Fact]
    public void VehicleTreadWrapper_DetectsPrePlacedWheelsAndWrapsTreadsIntelligently()
    {
        // Step 1: Place ONLY track wheels + axles first (including raised front idler & rear drive sprocket)
        var wheelSpec = new VehiclePropulsionSpec
        {
            Type = VehiclePropulsionType.TrackWheelsAndAxlesOnly,
            RoadWheelsOrAxles = 5,
            ReturnRollers = 3,
            IncludeAxles = true
        };
        var wheelsOnly = VehiclePropulsionBuilder.BuildTrackWheelsAndAxles(wheelSpec, out var created);
        Assert.Equal((5 + 2 + 3) * 2, created.Count); // 5 road + 2 sprocket/idler + 3 return rollers per side!

        string wheelsText = string.Join(Environment.NewLine, wheelsOnly.Select(e => TdcadSerializer.SerializeElement(e)));
        var wheelsDoc = TdcadParser.Parse(wheelsText);
        Assert.Empty(wheelsDoc.Diagnostics);

        // Step 2: Detect wheels from the parsed document (automatically excluding transverse axles!)
        var detected = VehiclePropulsionBuilder.DetectWheelsFromDocument(wheelsDoc);
        Assert.True(detected.Count >= 14); // All wheel cylinders detected on both L and R flanks

        // Step 3: Intelligently wrap segmented treads around those detected wheels!
        var wrapped = VehiclePropulsionBuilder.WrapTreadsAroundWheels(detected, new TreadWrapOptions
        {
            UseSubmodelLink = true,
            TopRunSag = 0.06,
            IncludeSideSkirts = true
        });
        string combined = wheelsText + Environment.NewLine + string.Join(Environment.NewLine, wrapped.Select(e => TdcadSerializer.SerializeElement(e)));
        var combinedDoc = TdcadParser.Parse(combined);
        Assert.Empty(combinedDoc.Diagnostics);
        Assert.True(combinedDoc.Submodels.ContainsKey("track_link_shoe"));

        var scene = SceneBuilder.Build(combinedDoc);
        Assert.True(scene.Triangles.Count > 400);
        // Wrapped tread bottom links should reach near ground Y=0
        Assert.InRange(scene.TotalBounds.Min.Y, -0.08, 0.15);
    }

    [Fact]
    public void VehicleTurretsEraStowageInteriorAndOverlayAllRoundTripCleanly()
    {
        var hull = VehicleHullBuilder.Build(VehicleHullSpec.FromArchetype(VehicleArchetype.MainBattleTank));
        var hullDoc = TdcadParser.Parse(string.Join(Environment.NewLine, hull.AllDocumentElements.Select(e => TdcadSerializer.SerializeElement(e))));
        var mounts = VehicleHardpoints.FindMounts(hullDoc);

        foreach (var style in Enum.GetValues<VehicleTurretStyle>())
        {
            var turret = VehicleTurretAndDetailBuilder.BuildTurret(new VehicleTurretSpec
            {
                Style = style,
                MountPos = mounts[VehicleHardpoints.Turret],
                GunElevationDeg = 8,
                TurretYawDeg = 20
            });
            var doc = TdcadParser.Parse(string.Join(Environment.NewLine, turret.Select(e => TdcadSerializer.SerializeElement(e))));
            Assert.Empty(doc.Diagnostics);
            Assert.True(SceneBuilder.Build(doc).Triangles.Count > 20);
        }

        var details = VehicleTurretAndDetailBuilder.BuildEraAndStowage(new VehicleEraAndStowageSpec
        {
            IncludeGlacisEra = true,
            IncludeSideEra = true,
            IncludeStowageAndHardware = true,
            IncludeInteriorCrew = true
        }, mounts);
        var detDoc = TdcadParser.Parse(string.Join(Environment.NewLine, details.Select(e => TdcadSerializer.SerializeElement(e))));
        Assert.Empty(detDoc.Diagnostics);
        Assert.True(detDoc.Layers.ContainsKey("era_armor"));
        Assert.True(detDoc.Layers.ContainsKey("stowage"));
        Assert.True(detDoc.Layers.ContainsKey("interior"));

        var overlay = DesignModeCatalog.BuildReferenceOverlay(DesignMode.Vehicles, mounts[VehicleHardpoints.Turret]);
        Assert.True(overlay.Lines.Count > 60); // Envelope + crewman + traverse ring + gun arc + slope lines
    }

    [Fact]
    public void MechChassisAllArchetypesAndLegConfigsRoundTripWithValidStability()
    {
        foreach (var archetype in Enum.GetValues<MechArchetype>())
        {
            var spec = MechChassisSpec.FromArchetype(archetype);
            var built = MechChassisBuilder.Build(spec);

            Assert.NotEmpty(built.GeometryElements);
            Assert.NotEmpty(built.LegSkeletons);
            Assert.True(built.Stability.IsStaticallyStable, $"Neutral {archetype} should be statically stable: {built.Stability.Summary}");
            Assert.True(built.Stability.FootprintPolygonXZ.Count >= 4);

            string text = string.Join(Environment.NewLine, built.AllDocumentElements.Select(e => TdcadSerializer.SerializeElement(e)));
            var doc = TdcadParser.Parse(text);
            Assert.Empty(doc.Diagnostics);

            var mounts = MechHardpoints.FindMounts(doc);
            Assert.True(mounts.ContainsKey(MechHardpoints.Head));
            Assert.True(mounts.ContainsKey(MechHardpoints.ShoulderLeft));
            Assert.True(mounts.ContainsKey(MechHardpoints.ShoulderRight));
            Assert.True(mounts.ContainsKey(MechHardpoints.BackJets));

            var feet = MechHardpoints.FindFootMounts(doc);
            Assert.Equal(built.LegSkeletons.Count, feet.Count);

            var scene = SceneBuilder.Build(doc);
            Assert.True(scene.Triangles.Count > 200);
        }
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(8)]
    public void SpiderMechGeneratesIndependentMultiLegConfigsAndRespondsToWalkCycle(int legCount)
    {
        var neutralSpec = MechChassisSpec.FromArchetype(MechArchetype.ArachnidSpider);
        neutralSpec.SpiderLegCount = legCount;
        neutralSpec.StrideAmplitude = 0.0;
        var neutral = MechChassisBuilder.Build(neutralSpec);

        Assert.Equal(legCount, neutral.LegSkeletons.Count);
        Assert.True(neutral.Stability.IsStaticallyStable);

        var walkingSpec = MechChassisSpec.FromArchetype(MechArchetype.ArachnidSpider);
        walkingSpec.SpiderLegCount = legCount;
        walkingSpec.StrideAmplitude = 1.1;
        walkingSpec.StridePhaseDeg = 75.0;
        walkingSpec.TorsoTwistDeg = 25.0;
        var walking = MechChassisBuilder.Build(walkingSpec);

        Assert.Equal(legCount, walking.LegSkeletons.Count);
        // Active walk cycle should visibly displace foot/knee IK positions
        bool anyMoved = false;
        for (int i = 0; i < legCount; i++)
        {
            if (Vec3.Distance(neutral.LegSkeletons[i].Foot, walking.LegSkeletons[i].Foot) > 0.1)
            {
                anyMoved = true;
                break;
            }
        }
        Assert.True(anyMoved, "Walk cycle stride amplitude should displace IK foot targets.");
    }

    [Fact]
    public void MechStabilitySolverDetectsUnbalancedCgOutsideFootprint()
    {
        var feet = new List<Vec3>
        {
            new(-1.5, 0, 0),
            new(1.5, 0, 0)
        };
        var balanced = MechChassisBuilder.AnalyzeStability(new Vec3(0, 6.0, 0), feet);
        Assert.True(balanced.IsStaticallyStable);
        Assert.True(balanced.StabilityMarginMeters > 0);

        var tippingForward = MechChassisBuilder.AnalyzeStability(new Vec3(0, 6.0, 4.5), feet);
        Assert.False(tippingForward.IsStaticallyStable);
        Assert.True(tippingForward.StabilityMarginMeters < 0);
    }

    [Fact]
    public void MechWeaponsInternalBaysSystemsHydraulicsAndOverlayRoundTripCleanly()
    {
        var chassis = MechChassisBuilder.Build(MechChassisSpec.FromArchetype(MechArchetype.HeavyOmniMech));
        var chassisDoc = TdcadParser.Parse(string.Join(Environment.NewLine, chassis.AllDocumentElements.Select(e => TdcadSerializer.SerializeElement(e))));
        var mounts = MechHardpoints.FindMounts(chassisDoc);

        // All 6 BattleTech external weapons
        foreach (var wt in Enum.GetValues<MechWeaponType>())
        {
            var weapEls = MechWeaponAndArmorBuilder.BuildExternalWeapons(new MechWeaponSpec
            {
                WeaponType = wt,
                MountSlot = wt == MechWeaponType.ShoulderLrmPod ? MechMountSlot.ShouldersBoth : MechMountSlot.ArmsBoth
            }, mounts);
            var doc = TdcadParser.Parse(string.Join(Environment.NewLine, weapEls.Select(e => TdcadSerializer.SerializeElement(e))));
            Assert.Empty(doc.Diagnostics);
            Assert.True(SceneBuilder.Build(doc).Triangles.Count > 40);
        }

        // Toggleable internal torso missile bays (open & closed layers)
        var bayEls = MechWeaponAndArmorBuilder.BuildInternalMissileBays(new MechInternalBaySpec
        {
            IncludeLeftTorsoBay = true,
            IncludeRightTorsoBay = true,
            IncludeCenterTorsoBay = true,
            TubesPerBay = 6
        }, mounts);
        var bayDoc = TdcadParser.Parse(string.Join(Environment.NewLine, bayEls.Select(e => TdcadSerializer.SerializeElement(e))));
        Assert.Empty(bayDoc.Diagnostics);
        Assert.True(bayDoc.Layers.ContainsKey("mech_bays_open"));
        Assert.True(bayDoc.Layers.ContainsKey("mech_bays_closed"));
        Assert.False(bayDoc.Layers["mech_bays_open"].Hidden);
        Assert.True(bayDoc.Layers["mech_bays_closed"].Hidden);

        // Dorsal jump jets, heatsinks, sensor mast & cockpit roll-cage
        var sysEls = MechWeaponAndArmorBuilder.BuildJumpJetsAndSystems(new MechSystemsSpec(), mounts);
        var sysDoc = TdcadParser.Parse(string.Join(Environment.NewLine, sysEls.Select(e => TdcadSerializer.SerializeElement(e))));
        Assert.Empty(sysDoc.Diagnostics);
        Assert.True(SceneBuilder.Build(sysDoc).Triangles.Count > 100);

        // Hydraulic piston & drooping armored power-cable bundle connectors
        var pistonEls = MechWeaponAndArmorBuilder.BuildHydraulicOrCableConnector(new Vec3(-1, 5, 0), new Vec3(-1.4, 2.2, 0.8), isCableBundle: false);
        var cableEls = MechWeaponAndArmorBuilder.BuildHydraulicOrCableConnector(new Vec3(-1.5, 8, -0.5), new Vec3(1.5, 7.5, -0.5), isCableBundle: true);
        Assert.Empty(TdcadParser.Parse(string.Join(Environment.NewLine, pistonEls.Select(e => TdcadSerializer.SerializeElement(e)))).Diagnostics);
        Assert.Empty(TdcadParser.Parse(string.Join(Environment.NewLine, cableEls.Select(e => TdcadSerializer.SerializeElement(e)))).Diagnostics);

        // 3D Mech stability overlay adds CG plumb line, crosshairs, and footprint polygon
        var baseOverlay = DesignModeCatalog.BuildReferenceOverlay(DesignMode.Mechs);
        var stabilityOverlay = DesignModeCatalog.BuildReferenceOverlay(DesignMode.Mechs, null, chassis.Stability);
        Assert.True(stabilityOverlay.Lines.Count > baseOverlay.Lines.Count + 20);
    }

    [Fact]
    public void StarshipAllSixArchetypesBuildMultiDeckCutawaysAndMountsCleanly()
    {
        foreach (var archetype in Enum.GetValues<StarshipArchetype>())
        {
            var spec = StarshipHullSpec.FromArchetype(archetype);
            var built = StarshipHullBuilder.Build(spec);

            Assert.NotEmpty(built.GeometryElements);
            Assert.NotNull(built.HangarBay);

            string text = string.Join(Environment.NewLine, built.AllDocumentElements.Select(e => TdcadSerializer.SerializeElement(e)));
            var doc = TdcadParser.Parse(text);
            Assert.Empty(doc.Diagnostics);

            Assert.True(doc.Layers.ContainsKey("outer_hull"));
            Assert.True(doc.Layers.ContainsKey("interior"));
            Assert.True(doc.Layers.ContainsKey("hangar_bay"));

            var mounts = StarshipHardpoints.FindMounts(doc);
            Assert.True(mounts.ContainsKey(StarshipHardpoints.Bridge));
            Assert.True(mounts.ContainsKey(StarshipHardpoints.Engines));
            Assert.True(mounts.ContainsKey(StarshipHardpoints.HangarBay));
            Assert.True(mounts.ContainsKey(StarshipHardpoints.DorsalTurret1));
            Assert.True(mounts.ContainsKey(StarshipHardpoints.BroadsideLeft));

            var scene = SceneBuilder.Build(doc);
            Assert.True(scene.Triangles.Count > 300);
        }
    }

    [Fact]
    public void StarshipEnginesBridgesWeaponsWindowsRingsAndOverlayRoundTripCleanly()
    {
        var hull = StarshipHullBuilder.Build(StarshipHullSpec.FromArchetype(StarshipArchetype.NavalFrigate));
        var hullDoc = TdcadParser.Parse(string.Join(Environment.NewLine, hull.AllDocumentElements.Select(e => TdcadSerializer.SerializeElement(e))));
        var mounts = StarshipHardpoints.FindMounts(hullDoc);

        foreach (var engStyle in Enum.GetValues<StarshipEngineStyle>())
        {
            var els = StarshipSystemsBuilder.BuildCapitalEngines(new StarshipEngineSpec { Style = engStyle }, mounts);
            var doc = TdcadParser.Parse(string.Join(Environment.NewLine, els.Select(e => TdcadSerializer.SerializeElement(e))));
            Assert.Empty(doc.Diagnostics);
            Assert.True(SceneBuilder.Build(doc).Triangles.Count > 40);
        }

        foreach (var bStyle in Enum.GetValues<StarshipBridgeStyle>())
        {
            var els = StarshipSystemsBuilder.BuildBridgeTower(new StarshipBridgeSpec { Style = bStyle }, mounts);
            var doc = TdcadParser.Parse(string.Join(Environment.NewLine, els.Select(e => TdcadSerializer.SerializeElement(e))));
            Assert.Empty(doc.Diagnostics);
            Assert.True(SceneBuilder.Build(doc).Triangles.Count > 24);
        }

        foreach (var tStyle in Enum.GetValues<StarshipTurretStyle>())
        {
            var els = StarshipSystemsBuilder.BuildCapitalWeapons(new StarshipTurretSpec { Style = tStyle, PlaceOnVentral = true }, mounts);
            var doc = TdcadParser.Parse(string.Join(Environment.NewLine, els.Select(e => TdcadSerializer.SerializeElement(e))));
            Assert.Empty(doc.Diagnostics);
            Assert.True(SceneBuilder.Build(doc).Triangles.Count > 24);
        }

        var winEls = StarshipSystemsBuilder.BuildLitWindowStrips(new StarshipWindowStripSpec { DeckRows = 4, IncludeAirlocks = true, IncludeHullRibs = true });
        Assert.Empty(TdcadParser.Parse(string.Join(Environment.NewLine, winEls.Select(e => TdcadSerializer.SerializeElement(e)))).Diagnostics);

        var ringVert = StarshipSystemsBuilder.BuildHabitatRing(new StarshipRingSpec { HorizontalPlane = false, Segments = 16, SpokeCount = 4 });
        var ringHoriz = StarshipSystemsBuilder.BuildHabitatRing(new StarshipRingSpec { HorizontalPlane = true, Segments = 18, SpokeCount = 3 });
        Assert.Empty(TdcadParser.Parse(string.Join(Environment.NewLine, ringVert.Select(e => TdcadSerializer.SerializeElement(e)))).Diagnostics);
        Assert.Empty(TdcadParser.Parse(string.Join(Environment.NewLine, ringHoriz.Select(e => TdcadSerializer.SerializeElement(e)))).Diagnostics);

        var hullScene = SceneBuilder.Build(hullDoc);
        var overlayInfo = new StarshipOverlayInfo(
            hullScene.TotalBounds,
            hull.CenterOfMass,
            mounts[StarshipHardpoints.Engines],
            mounts[StarshipHardpoints.HangarBay],
            hull.HangarBay!.InteriorSize,
            [mounts[StarshipHardpoints.DorsalTurret1], mounts[StarshipHardpoints.BroadsideLeft], mounts[StarshipHardpoints.BroadsideRight]],
            hull.ThrustOffsetMeters);
        var overlay = DesignModeCatalog.BuildReferenceOverlay(DesignMode.Starships, null, null, overlayInfo);
        Assert.True(overlay.Lines.Count > 60);
        Assert.NotEmpty(overlay.GhostBoxes);
    }

    [Fact]
    public void CrossModeHangarValidatorChecksRealBattleMechAndFighterClearances()
    {
        var carrier = StarshipHullBuilder.Build(StarshipHullSpec.FromArchetype(StarshipArchetype.CarrierHangarShip));
        Vec3 bay = carrier.HangarBay!.InteriorSize; // 28 x 14 x 52 m

        // Real generated Heavy OmniMech fits inside Fleet Carrier bay!
        var mech = MechChassisBuilder.Build(MechChassisSpec.FromArchetype(MechArchetype.HeavyOmniMech));
        var mechDoc = TdcadParser.Parse(string.Join(Environment.NewLine, mech.AllDocumentElements.Select(e => TdcadSerializer.SerializeElement(e))));
        var mechBounds = SceneBuilder.Build(mechDoc).TotalBounds;

        var mechFit = StarshipSystemsBuilder.ValidateHangarFit("HeavyOmniMech", bay, mechBounds.Size);
        Assert.True(mechFit.FitsCleanly, mechFit.Summary);

        // Standard 14x3.5x16m fighter fits cleanly
        var fighterFit = StarshipSystemsBuilder.ValidateHangarFit("AerospaceFighter", bay, new Vec3(14.0, 3.5, 16.0));
        Assert.True(fighterFit.FitsCleanly);
        Assert.False(fighterFit.IsTightFit);

        // Oversized 60m corvette fails with collision!
        var tooBig = StarshipSystemsBuilder.ValidateHangarFit("Corvette", bay, new Vec3(24.0, 12.0, 68.0));
        Assert.False(tooBig.FitsCleanly);
        Assert.Contains("COLLISION", tooBig.Summary);
    }

    [Fact]
    public void ProceduralShipyardThreeStageKeelRibSkinWorkflowRoundTripsThroughDocument()
    {
        // Stage 1: Lay curving organic keel and parse from .tdcad text
        var keelSpec = new StarshipKeelSpec
        {
            Length = 130.0,
            StationCount = 9,
            CurveStyle = KeelCurveStyle.CovenantArch,
            CamberHeight = 10.0
        };
        var keel = StarshipKeelRibSkinBuilder.LayKeel(keelSpec);
        string keelSrc = string.Join(Environment.NewLine, keel.Elements.Select(e => TdcadSerializer.SerializeElement(e)));
        var keelDoc = TdcadParser.Parse(keelSrc);
        Assert.Empty(keelDoc.Diagnostics);

        var detectedKeel = StarshipKeelRibSkinBuilder.DetectKeelStations(keelDoc);
        Assert.Equal(9, detectedKeel.Count);

        // Stage 2: Set organic ribs along detected keel and parse from .tdcad text
        var ribSpec = new StarshipRibSpec
        {
            Profile = OrganicRibProfile.CovenantTeardrop,
            Envelope = HullLongitudinalEnvelope.CovenantBulbBow,
            MaxBeamWidth = 44.0,
            MaxHullHeight = 20.0,
            EmitRibPoints = true
        };
        var ribs = StarshipKeelRibSkinBuilder.SetRibsOnKeel(detectedKeel, ribSpec);
        string ribSrc = string.Join(Environment.NewLine, ribs.Elements.Select(e => TdcadSerializer.SerializeElement(e)));
        var ribDoc = TdcadParser.Parse(keelSrc + Environment.NewLine + ribSrc);
        Assert.Empty(ribDoc.Diagnostics);

        var detectedRings = StarshipKeelRibSkinBuilder.DetectRibRingsFromDocument(ribDoc);
        Assert.Equal(9, detectedRings.Count);
        Assert.All(detectedRings, r => Assert.Equal(16, r.Vertices.Count));

        // Stage 3: Wrap watertight organic hull plates around detected rib rings
        var skinSpec = new StarshipSkinSpec
        {
            SkinStyle = HullSkinStyle.BioLuminescentVeins,
            IncludeOrganicBlisters = true,
            IncludeKeelFin = true,
            IncludeHardpointMounts = true
        };
        var skin = StarshipKeelRibSkinBuilder.WrapHullPlates(detectedRings, skinSpec);
        string fullSrc = keelSrc + Environment.NewLine + ribSrc + Environment.NewLine +
                         string.Join(Environment.NewLine, skin.AllElements.Select(e => TdcadSerializer.SerializeElement(e)));
        var fullDoc = TdcadParser.Parse(fullSrc);
        Assert.Empty(fullDoc.Diagnostics);

        Assert.True(fullDoc.Layers.ContainsKey("keel_spine"));
        Assert.True(fullDoc.Layers.ContainsKey("hull_ribs"));
        Assert.True(fullDoc.Layers.ContainsKey("outer_hull"));

        var mounts = StarshipHardpoints.FindMounts(fullDoc);
        Assert.True(mounts.ContainsKey(StarshipHardpoints.Bridge));
        Assert.True(mounts.ContainsKey(StarshipHardpoints.Engines));
        Assert.True(mounts.ContainsKey(StarshipHardpoints.HangarBay));

        var scene = SceneBuilder.Build(fullDoc);
        Assert.True(scene.Triangles.Count > 400);

        // Verify RemoveConstructionPointsFromSource strips keel_*/rib_* while preserving mount_* hardpoints!
        var (cleanedSrc, removedCount) = StarshipKeelRibSkinBuilder.RemoveConstructionPointsFromSource(fullSrc);
        Assert.Equal(9 + 9 * 16, removedCount);
        var cleanedDoc = TdcadParser.Parse(cleanedSrc);
        Assert.Empty(cleanedDoc.Diagnostics);
        Assert.Empty(StarshipKeelRibSkinBuilder.DetectKeelStations(cleanedDoc));
        Assert.Empty(StarshipKeelRibSkinBuilder.DetectRibRingsFromDocument(cleanedDoc));
        Assert.True(StarshipHardpoints.FindMounts(cleanedDoc).ContainsKey(StarshipHardpoints.Bridge));
        Assert.True(StarshipHardpoints.FindMounts(cleanedDoc).ContainsKey(StarshipHardpoints.Engines));

        // Verify Organic Material Palette serializes & parses cleanly
        var organicMats = StarshipKeelRibSkinBuilder.BuildOrganicMaterialPalette();
        string matSrc = string.Join(Environment.NewLine, organicMats.Select(m => TdcadSerializer.SerializeElement(m)));
        var matDoc = TdcadParser.Parse(matSrc);
        Assert.Empty(matDoc.Diagnostics);
        Assert.True(matDoc.Materials.ContainsKey("bio_pearl"));
        Assert.True(matDoc.Materials.ContainsKey("covenant_violet"));
        Assert.True(matDoc.Materials.ContainsKey("bio_chitin"));
        Assert.True(matDoc.Materials.ContainsKey("bio_glow_teal"));
    }

    [Fact]
    public void ProceduralShipyardAllOrganicProfilesAndSkinStylesGenerateValidGeometry()
    {
        foreach (string presetKey in new[] { "moncal", "covenant", "manta", "vorlon", "naval" })
        {
            var preset = StarshipKeelRibSkinBuilder.GetPreset(presetKey);
            var (_, _, skin, combined) = StarshipKeelRibSkinBuilder.BuildCompleteShipyard(preset.Keel, preset.Ribs, preset.Skin);
            Assert.NotEmpty(skin.SkinGeometry);
            string src = string.Join(Environment.NewLine, combined.Select(e => TdcadSerializer.SerializeElement(e)));
            var doc = TdcadParser.Parse(src);
            Assert.Empty(doc.Diagnostics);
            Assert.True(SceneBuilder.Build(doc).Triangles.Count > 300);
        }

        // Verify all 6 rib profiles & all 4 skin styles individually
        var keelPts = StarshipKeelRibSkinBuilder.ComputeKeelCurve(new StarshipKeelSpec { StationCount = 6 });
        foreach (var profile in Enum.GetValues<OrganicRibProfile>())
        {
            var ribs = StarshipKeelRibSkinBuilder.SetRibsOnKeel(keelPts, new StarshipRibSpec { Profile = profile });
            foreach (var style in Enum.GetValues<HullSkinStyle>())
            {
                var skin = StarshipKeelRibSkinBuilder.WrapHullPlates(ribs.Rings, new StarshipSkinSpec { SkinStyle = style });
                Assert.True(skin.SkinGeometry.Count >= 80);
            }
        }
    }

    [Fact]
    public void HumanScaleAllPosesArmorArchetypesCurvedPlatesWeaponsAndHeatmapRoundTripCleanly()
    {
        foreach (var pose in Enum.GetValues<HumanPosePreset>())
        {
            var built = HumanScaleRigAndArmorBuilder.BuildRigAndArmor(new HumanRigArmorSpec
            {
                Pose = pose,
                WalkCyclePhaseDeg = 60.0,
                ArmorStyle = ArmorArchetype.TacticalSpaceMarine
            });
            Assert.NotEmpty(built.DummyGeometry);
            Assert.NotEmpty(built.ArmorGeometry);
            Assert.Equal(12, built.MountPoints.Count);
            Assert.NotEmpty(built.Clearance.Joints);

            string src = string.Join(Environment.NewLine, built.AllDocumentElements.Select(e => TdcadSerializer.SerializeElement(e)));
            var doc = TdcadParser.Parse(src);
            Assert.Empty(doc.Diagnostics);
            Assert.True(SceneBuilder.Build(doc).Triangles.Count > 200);

            var overlay = DesignModeCatalog.BuildReferenceOverlay(DesignMode.HumanScale, null, null, null, built.Clearance);
            Assert.True(overlay.Lines.Count > 40);
        }

        foreach (var armor in Enum.GetValues<ArmorArchetype>())
        {
            var res = HumanScaleRigAndArmorBuilder.BuildRigAndArmor(new HumanRigArmorSpec { ArmorStyle = armor });
            string src = string.Join(Environment.NewLine, res.AllDocumentElements.Select(e => TdcadSerializer.SerializeElement(e)));
            Assert.Empty(TdcadParser.Parse(src).Diagnostics);
        }

        // Curved Armor Plate & Visor Contour QUAD grid
        var plateEls = HumanScaleRigAndArmorBuilder.BuildCurvedArmorPlate(new CurvedPlateSpec { Columns = 8, Rows = 4, VerticalDomeCurve = 0.35 });
        var plateDoc = TdcadParser.Parse(string.Join(Environment.NewLine, plateEls.Select(e => TdcadSerializer.SerializeElement(e))));
        Assert.Empty(plateDoc.Diagnostics);
        Assert.Equal(64, SceneBuilder.Build(plateDoc).Triangles.Count); // 8*4 quads = 32 quads = 64 tris

        // All 5 Infantry Weapon Kitbasher layouts
        foreach (var layout in Enum.GetValues<WeaponLayout>())
        {
            var weapEls = HumanScaleRigAndArmorBuilder.BuildInfantryWeapon(new InfantryWeaponSpec
            {
                Layout = layout,
                Optic = WeaponOpticType.LongScope,
                Muzzle = WeaponMuzzleType.Suppressor,
                GripAngleDeg = 24
            });
            var wDoc = TdcadParser.Parse(string.Join(Environment.NewLine, weapEls.Select(e => TdcadSerializer.SerializeElement(e))));
            Assert.Empty(wDoc.Diagnostics);
            Assert.True(SceneBuilder.Build(wDoc).Triangles.Count > 60);
        }
    }

    [Fact]
    public void BuildingAllArchetypesDoorsCirculationAndCatwalksRoundTripCleanly()
    {
        foreach (var archetype in Enum.GetValues<BuildingArchetype>())
        {
            var spec = BuildingSpec.FromArchetype(archetype);
            var built = BuildingArchitectureBuilder.Build(spec);
            Assert.NotEmpty(built.GeometryElements);
            Assert.True(built.TotalWidth > 0 && built.TotalDepth > 0 && built.TotalHeight > 0);

            string src = string.Join(Environment.NewLine, built.AllDocumentElements.Select(e => TdcadSerializer.SerializeElement(e)));
            var doc = TdcadParser.Parse(src);
            Assert.Empty(doc.Diagnostics);
            Assert.True(doc.Layers.ContainsKey("outer_walls"));
            Assert.True(doc.Layers.ContainsKey("roof"));
            Assert.True(doc.Layers.ContainsKey("story_1"));

            var mounts = BuildingHardpoints.FindMounts(doc);
            Assert.True(mounts.ContainsKey(BuildingHardpoints.Entrance));
            Assert.True(mounts.ContainsKey(BuildingHardpoints.Roof));
            Assert.True(mounts.ContainsKey(BuildingHardpoints.LandingPad));
            Assert.True(SceneBuilder.Build(doc).Triangles.Count > 150);
        }

        // Doors & Airlocks with Open / Closed toggleable layers
        foreach (var doorStyle in Enum.GetValues<ArchDoorStyle>())
        {
            var els = BuildingArchitectureBuilder.BuildDoorOrAirlock(new ArchDoorSpec { Style = doorStyle });
            var doc = TdcadParser.Parse(string.Join(Environment.NewLine, els.Select(e => TdcadSerializer.SerializeElement(e))));
            Assert.Empty(doc.Diagnostics);
            Assert.True(doc.Layers.ContainsKey("doors_open"));
            Assert.True(doc.Layers.ContainsKey("doors_closed"));
            Assert.False(doc.Layers["doors_open"].Hidden);
            Assert.True(doc.Layers["doors_closed"].Hidden);
        }

        // Stairs, Ramps & Glass Elevators
        foreach (var circKind in Enum.GetValues<VerticalCirculationType>())
        {
            var (els, summary) = BuildingArchitectureBuilder.BuildVerticalCirculation(new VerticalCirculationSpec { Kind = circKind });
            Assert.False(string.IsNullOrWhiteSpace(summary));
            var doc = TdcadParser.Parse(string.Join(Environment.NewLine, els.Select(e => TdcadSerializer.SerializeElement(e))));
            Assert.Empty(doc.Diagnostics);
            Assert.True(SceneBuilder.Build(doc).Triangles.Count > 30);
        }

        // Catwalks, Solar Arrays & Facade Ribs
        var catEls = BuildingArchitectureBuilder.BuildCatwalkAndFacade(new CatwalkFacadeSpec
        {
            IncludeCatwalk = true,
            IncludeSolarRadiatorArray = true,
            IncludeFacadeCurtainRibs = true
        });
        var catDoc = TdcadParser.Parse(string.Join(Environment.NewLine, catEls.Select(e => TdcadSerializer.SerializeElement(e))));
        Assert.Empty(catDoc.Diagnostics);
        Assert.True(SceneBuilder.Build(catDoc).Triangles.Count > 100);
    }
}
