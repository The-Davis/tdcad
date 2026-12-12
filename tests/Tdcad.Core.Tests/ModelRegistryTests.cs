using Tdcad.Core.FilmStudio;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;
using Tdcad.Core.Scene;
using Xunit;

namespace Tdcad.Core.Tests;

public class ModelRegistryTests
{
    [Fact]
    public void WorkspaceModelRegistryJson_LoadsAvengerAndKirovWithValidPathsAndMatchingScale()
    {
        string? root = FindWorkspaceRoot();
        if (root is null) return;

        string modelsDir = Path.Combine(root, "Models");
        string regPath = Path.Combine(modelsDir, ModelRegistry.DefaultFileName);
        Assert.True(File.Exists(regPath), $"Expected workspace model registry at {regPath}");

        var reg = ModelRegistry.LoadFromFile(regPath);
        Assert.Equal("avenger_battlecruiser", reg.CanonicalAnchorId);

        var avenger = reg.GetById("avenger_battlecruiser");
        var kirov = reg.GetById("kirov_destroyer");
        Assert.NotNull(avenger);
        Assert.NotNull(kirov);

        Assert.Equal(665.0, avenger!.CanonicalLengthMeters, 2);
        Assert.Equal(ModelScaleClass.CapitalStarship, avenger.ScaleClass);
        Assert.Equal(ModelScaleClass.CapitalStarship, kirov!.ScaleClass);
        Assert.InRange(kirov.CanonicalLengthMeters, 470.0, 505.0);
        Assert.False(string.IsNullOrWhiteSpace(avenger.LengthNotes));
        Assert.False(string.IsNullOrWhiteSpace(kirov.LengthNotes));

        // Kirov and Avenger share the exact same capital-starship CAD scale (~1.000x relative)
        double kirovVsAvenger = reg.GetRelativeScaleFactor("kirov_destroyer", "avenger_battlecruiser");
        Assert.InRange(kirovVsAvenger, 0.99, 1.01);

        // Both registered .tdcad root files exist and parse cleanly with zero diagnostics
        var piranha = reg.GetById("f16_piranha");
        var piranhaLanded = reg.GetById("f16_piranha_landed");
        Assert.NotNull(piranha);
        Assert.NotNull(piranhaLanded);
        Assert.Equal(ModelScaleClass.MinifigAircraft, piranha!.ScaleClass);
        Assert.InRange(piranha.CanonicalLengthMeters, 14.0, 14.6);
        Assert.Equal(1.0, piranha.RealMetersPerCadUnit, 3);
        Assert.InRange(reg.GetRelativeScaleFactor("f16_piranha", "avenger_battlecruiser"), 0.195, 0.210);

        var partisan = reg.GetById("partisan_aa_vehicle");
        Assert.NotNull(partisan);
        Assert.Equal(ModelScaleClass.MinifigAircraft, partisan!.ScaleClass);
        Assert.InRange(partisan.CanonicalLengthMeters, 9.0, 9.15);
        Assert.Equal(1.0, partisan.RealMetersPerCadUnit, 3);
        Assert.Equal(1.0, reg.GetRelativeScaleFactor("partisan_aa_vehicle", "f16_piranha"), 3);

        var arrow4 = reg.GetById("arrow_iv_assault_vehicle");
        Assert.NotNull(arrow4);
        Assert.Equal(ModelScaleClass.MinifigAircraft, arrow4!.ScaleClass);
        Assert.InRange(arrow4.CanonicalLengthMeters, 10.0, 10.15);
        Assert.Equal(1.0, arrow4.RealMetersPerCadUnit, 3);
        Assert.Equal(1.0, reg.GetRelativeScaleFactor("arrow_iv_assault_vehicle", "partisan_aa_vehicle"), 3);

        var atlas = reg.GetById("atlas_mw4_mech");
        Assert.NotNull(atlas);
        Assert.Equal(ModelScaleClass.MinifigAircraft, atlas!.ScaleClass);
        Assert.InRange(atlas.CadDimensions.HeightY, 17.7, 17.95);
        Assert.Equal(1.0, atlas.RealMetersPerCadUnit, 3);
        Assert.Equal(1.0, reg.GetRelativeScaleFactor("atlas_mw4_mech", "arrow_iv_assault_vehicle"), 3);

        Assert.StartsWith("Starships/", avenger.RelativeModelPath);
        Assert.StartsWith("Starships/", kirov.RelativeModelPath);
        Assert.StartsWith("Aerospace/Fighters/", piranha.RelativeModelPath);
        Assert.StartsWith("Aerospace/Fighters/", piranhaLanded.RelativeModelPath);
        Assert.StartsWith("Vehicles/", partisan.RelativeModelPath);
        Assert.StartsWith("Vehicles/", arrow4.RelativeModelPath);
        Assert.StartsWith("Mechs/", atlas.RelativeModelPath);

        string[] allRegisteredIds =
        [
            "avenger_battlecruiser", "kirov_destroyer", "vigilant_frigate", "dauntless_destroyer",
            "atlas_carrier", "alexandrovna_corvette", "petrov_frigate",
            "f16_piranha", "f16_piranha_landed",
            "cheetah_fighter", "corsair_fighter", "f11_stuka",
            "f12_vampire", "f12_vampire_landed", "f09_valkyrie", "f09_valkyrie_landed",
            "sabutai_omnifighter", "sabutai_omnifighter_landed", "sholagar_fighter",
            "sparrowhawk_interceptor", "sparrowhawk_interceptor_landed", "stingray_fighter",
            "yak163_supercobra", "yak163_supercobra_landed", "neoframe_fighter",
            "partisan_aa_vehicle", "arrow_iv_assault_vehicle", "atlas_mw4_mech"
        ];
        foreach (string id in allRegisteredIds)
        {
            string absPath = reg.ResolveAbsoluteModelPath(id, modelsDir);
            Assert.True(File.Exists(absPath), $"Missing registered model file for {id}: {absPath}");
            var doc = TdcadParser.Parse(File.ReadAllText(absPath), absPath);
            Assert.Empty(doc.Diagnostics);
        }

        // Verify all newly converted & modernized minifig-scale aircraft entries match F-16 Piranha scale (1.0 m/CAD) & preserve REFs
        var expectedAircraftRefs = new (string Id, int ExpectedRootRefs, string ExpectedStatus)[]
        {
            ("cheetah_fighter", 0, "Imported"),
            ("corsair_fighter", 2, "Imported"),
            ("f11_stuka", 18, "Imported"),
            ("f12_vampire", 11, "Imported"),
            ("f12_vampire_landed", 7, "Imported"),
            ("f09_valkyrie", 16, "Modernized"),
            ("f09_valkyrie_landed", 10, "Modernized"),
            ("sabutai_omnifighter", 20, "Modernized"),
            ("sabutai_omnifighter_landed", 20, "Modernized"),
            ("sholagar_fighter", 1, "Imported"),
            ("sparrowhawk_interceptor", 16, "Modernized"),
            ("sparrowhawk_interceptor_landed", 18, "Modernized"),
            ("stingray_fighter", 0, "Imported"),
            ("yak163_supercobra", 12, "Imported"),
            ("yak163_supercobra_landed", 12, "Imported"),
            ("neoframe_fighter", 2, "Imported")
        };
        foreach (var (acId, expectedRefs, expectedStatus) in expectedAircraftRefs)
        {
            var entry = reg.GetById(acId);
            Assert.NotNull(entry);
            Assert.Equal(expectedStatus, entry!.Status);
            Assert.Equal(ModelScaleClass.MinifigAircraft, entry.ScaleClass);
            Assert.StartsWith("Aerospace/Fighters/", entry.RelativeModelPath);
            Assert.Equal(1.0, entry.RealMetersPerCadUnit, 3);
            Assert.Equal(1.0, reg.GetRelativeScaleFactor(acId, "f16_piranha"), 3);

            string acPath = reg.ResolveAbsoluteModelPath(acId, modelsDir);
            var acDoc = TdcadParser.Parse(File.ReadAllText(acPath), acPath);
            var refs = acDoc.Lines.Select(l => l.Element).OfType<Tdcad.Core.Document.RefElement>().Where(r => !r.IsInlineSubmodel).ToList();
            Assert.Equal(expectedRefs, refs.Count);
            foreach (var r in refs)
                Assert.EndsWith(".tdcad", r.Target, StringComparison.OrdinalIgnoreCase);
        }

        // Verify inlined custom parts in Cheetah & Sholagar were inlined cleanly and not emitted as standalone .tdcad files
        Assert.False(File.Exists(Path.Combine(modelsDir, "Aerospace", "Fighters", "Cheetah", "4284xx.tdcad")));
        Assert.False(File.Exists(Path.Combine(modelsDir, "Aerospace", "Fighters", "Cheetah", "4594xx.tdcad")));
        Assert.False(File.Exists(Path.Combine(modelsDir, "Aerospace", "Fighters", "Sholagar", "41883.tdcad")));

        // Verify all 5 starships match Avenger scale (~1.000x relative) and preserve external sub-model REFs
        var expectedSubmodelRefs = new (string Id, int ExpectedRootRefs, string ExpectedStatus)[]
        {
            ("vigilant_frigate", 3, "Imported"),
            ("dauntless_destroyer", 6, "Imported"),
            ("atlas_carrier", 40, "Modernized"),
            ("alexandrovna_corvette", 3, "Imported"),
            ("petrov_frigate", 7, "Imported")
        };
        foreach (var (shipId, expectedRootRefs, expectedStatus) in expectedSubmodelRefs)
        {
            var entry = reg.GetById(shipId);
            Assert.NotNull(entry);
            Assert.Equal(expectedStatus, entry!.Status);
            Assert.Equal(ModelScaleClass.CapitalStarship, entry.ScaleClass);
            Assert.StartsWith("Starships/", entry.RelativeModelPath);
            Assert.InRange(reg.GetRelativeScaleFactor(shipId, "avenger_battlecruiser"), 0.99, 1.01);

            string shipPath = reg.ResolveAbsoluteModelPath(shipId, modelsDir);
            var shipDoc = TdcadParser.Parse(File.ReadAllText(shipPath), shipPath);
            var refs = shipDoc.Lines.Select(l => l.Element).OfType<Tdcad.Core.Document.RefElement>().Where(r => !r.IsInlineSubmodel).ToList();
            Assert.Equal(expectedRootRefs, refs.Count);
            foreach (var r in refs)
                Assert.EndsWith(".tdcad", r.Target, StringComparison.OrdinalIgnoreCase);
        }

        // Verify Arrow-IVTank preserves 9 external sub-model REFs (1 chassis + 4 lower racks + 4 upper racks) and inlined 43898.dat
        string arrowPath = reg.ResolveAbsoluteModelPath("arrow_iv_assault_vehicle", modelsDir);
        string arrowText = File.ReadAllText(arrowPath);
        Assert.DoesNotContain("43898", arrowText, StringComparison.OrdinalIgnoreCase);
        var arrowDoc = TdcadParser.Parse(arrowText, arrowPath);
        Assert.Equal(9, arrowDoc.Lines.Select(l => l.Element).OfType<Tdcad.Core.Document.RefElement>().Count());

        // Verify AtlasMW4 preserves 14 root sub-model REFs + 3 nested sub-model REFs and inlines all 9 custom parts
        string atlasPath = reg.ResolveAbsoluteModelPath("atlas_mw4_mech", modelsDir);
        string atlasDir = Path.GetDirectoryName(atlasPath)!;
        var atlasDoc = TdcadParser.Parse(File.ReadAllText(atlasPath), atlasPath);
        Assert.Equal(14, atlasDoc.Lines.Select(l => l.Element).OfType<Tdcad.Core.Document.RefElement>().Count());
        foreach (string customPart in new[] { "1-8rin18", "30363as1", "30363bs1", "30363ps1", "30363ps2", "30535", "43710", "43711", "50950" })
        {
            Assert.False(File.Exists(Path.Combine(atlasDir, customPart + ".tdcad")), $"Custom part {customPart} should be inlined, not standalone .tdcad");
        }
        foreach (string tdcadFile in Directory.GetFiles(atlasDir, "AtlasMW4*.tdcad"))
        {
            var subDoc = TdcadParser.Parse(File.ReadAllText(tdcadFile), tdcadFile);
            Assert.Empty(subDoc.Diagnostics);
            foreach (var r in subDoc.Lines.Select(l => l.Element).OfType<Tdcad.Core.Document.RefElement>().Where(r => !r.IsInlineSubmodel))
            {
                Assert.StartsWith("AtlasMW4-", r.Target, StringComparison.OrdinalIgnoreCase);
                Assert.True(File.Exists(Path.Combine(atlasDir, r.Target)), $"Missing referenced Atlas sub-model {r.Target}");
            }
        }
    }

    [Fact]
    public void ModelRegistry_ComputesAccurateCrossScaleFactorsForMinifigAircraftAndRealMeterModels()
    {
        var reg = ModelRegistry.CreateBuiltInDefault();

        // Register a hypothetical minifig-scale carrier fighter (11.0 m real, 58.6 CAD units at 0.10 LDU)
        reg.AddOrUpdate(new ModelRegistryEntry
        {
            Id = "f09_valkyrie",
            DisplayName = "F-09 Valkyrie Carrier Fighter",
            Role = "Carrier Fighter",
            RelativeModelPath = "Fighters/Valkyrie.tdcad",
            ScaleClass = ModelScaleClass.MinifigAircraft,
            CanonicalLengthMeters = 11.0,
            RawLduLength = 586.0,
            CadImportScale = 0.10,
            CadDimensions = new ModelDimensions3D(64.8, 19.7, 58.6),
            LengthNotes = "Minifig-scale carrier fighter (11.0 m real length)."
        });

        // Register a hypothetical 1:1 real-meter orbital station module (100.0 m real, 100.0 CAD units)
        reg.AddOrUpdate(new ModelRegistryEntry
        {
            Id = "orbital_drydock",
            DisplayName = "Orbital Drydock",
            Role = "Station",
            RelativeModelPath = "Stations/Drydock.tdcad",
            ScaleClass = ModelScaleClass.RealWorldMeters,
            CanonicalLengthMeters = 100.0,
            CadImportScale = 1.0,
            CadDimensions = new ModelDimensions3D(40.0, 30.0, 100.0),
            LengthNotes = "Authored directly 1:1 in meters."
        });

        // Fighter placed into Avenger space should scale down so its CAD length = 11.0 / 665.0 * 133.878 ≈ 2.214 units!
        double fighterInAvenger = reg.GetRelativeScaleFactor("f09_valkyrie", "avenger_battlecruiser");
        double fighterScaledLen = 58.6 * fighterInAvenger;
        double expectedRatio = 11.0 / 665.0;
        Assert.InRange(fighterScaledLen / 133.878, expectedRatio - 0.0005, expectedRatio + 0.0005);

        // Real-meter station placed into real-world 1:1 space should have scale = 1.0
        Assert.Equal(1.0, reg.GetRealWorldScaleFactor("orbital_drydock"), 5);

        // FormatCombinedRefLine omits SCALE when 1:1 (Kirov in Avenger space) and emits SCALE when cross-scale!
        string kirovRef = reg.FormatCombinedRefLine("kirov_destroyer", new Vec3(60, 0, -20), Vec3.Zero, referenceModelId: "avenger_battlecruiser");
        Assert.Contains("Starships/Kirov Class Destroyer/Kirov.tdcad", kirovRef);
        Assert.Contains("POS 60 0 -20", kirovRef);

        string fighterRef = reg.FormatCombinedRefLine("f09_valkyrie", new Vec3(20, 5, 10), new Vec3(0, 15, 0), referenceModelId: "avenger_battlecruiser", layer: "fighters");
        Assert.Contains("SCALE ", fighterRef);
        Assert.Contains("ROT 0 15 0", fighterRef);
        Assert.Contains("LAYER fighters", fighterRef);
    }

    [Fact]
    public void ModelRegistry_RoundTripsCleanlyThroughJsonFile()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"tdcad_reg_{Guid.NewGuid():N}.json");
        try
        {
            var original = ModelRegistry.CreateBuiltInDefault();
            original.SaveToFile(tempPath);

            string rawJson = File.ReadAllText(tempPath);
            Assert.Contains("\"+Z\"", rawJson); // Clean unescaped forward axis

            var loaded = ModelRegistry.LoadFromFile(tempPath);
            Assert.Equal(original.CanonicalAnchorId, loaded.CanonicalAnchorId);
            Assert.Equal(original.Models.Count, loaded.Models.Count);
            Assert.Equal(original.GetById("kirov_destroyer")!.LengthNotes, loaded.GetById("kirov_destroyer")!.LengthNotes);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    [Fact]
    public void WorkspaceModelRegistryJson_ValidatesAllConvertedMinifigBuildings()
    {
        string? root = FindWorkspaceRoot();
        if (root is null) return;

        string modelsDir = Path.Combine(root, "Models");
        string regPath = Path.Combine(modelsDir, ModelRegistry.DefaultFileName);
        var reg = ModelRegistry.LoadFromFile(regPath);

        string[] buildingIds =
        [
            "air_control_tower", "bt_gun_turret", "bt_missile_turret", "clan_admin_building",
            "command_center", "component_warehouse", "container_stack", "elemental_barracks",
            "farmhouse", "fighter_hangar", "gas_tank", "gate_control",
            "hazmat_tank_and_sphere", "heavy_gate", "heavy_wall_segment", "heavy_wall_corner",
            "heavy_wall_end", "heavy_wall_t_piece", "house_with_pool", "hpg_station",
            "hq_building", "large_gate_control", "main_power_generator", "mechbay",
            "mechwarrior_barracks", "mission_control", "orbital_power_uplink", "perimeter_alarm",
            "primus_palace", "resource_bunker", "service_vehicle", "support_building",
            "turret_control", "underground_bunker", "vehicle_hangar",
            "rec_construction_yard", "rec_corporate_factory", "rec_corporate_headquarters",
            "rec_warship_development_center", "spire_of_truth",
            "modular_cafe_corner", "modular_green_grocer", "modular_market_street", "modular_fire_brigade"
        ];

        foreach (string id in buildingIds)
        {
            var entry = reg.GetById(id);
            Assert.NotNull(entry);
            Assert.Equal(ModelScaleClass.MinifigAircraft, entry!.ScaleClass);
            Assert.StartsWith("Buildings/", entry.RelativeModelPath);
            Assert.Equal("Imported", entry.Status);
            Assert.Equal(0.01875, entry.CadImportScale, 5);
            Assert.Equal(1.0, entry.RealMetersPerCadUnit, 3);
            Assert.Equal(1.0, reg.GetRelativeScaleFactor(id, "atlas_mw4_mech"), 3);
            Assert.True(entry.CadDimensions.WidthX > 0.01 && entry.CadDimensions.HeightY > 0.01 && entry.CadDimensions.LengthZ > 0.01);

            string absPath = reg.ResolveAbsoluteModelPath(id, modelsDir);
            Assert.True(File.Exists(absPath), $"Missing building model {id}: {absPath}");
            var doc = TdcadParser.Parse(File.ReadAllText(absPath), absPath);
            Assert.Empty(doc.Diagnostics);

            string folderDir = Path.GetDirectoryName(absPath)!;
            foreach (string subFile in entry.Submodels)
                Assert.True(File.Exists(Path.Combine(folderDir, subFile)), $"Missing declared submodel {subFile} for {id}");

            foreach (var r in doc.Lines.Select(l => l.Element).OfType<Tdcad.Core.Document.RefElement>().Where(r => !r.IsInlineSubmodel))
                Assert.True(File.Exists(Path.Combine(folderDir, r.Target)), $"Missing REF target {r.Target} for {id}");
        }

        string buildingsDir = Path.Combine(modelsDir, "Buildings");
        Assert.False(File.Exists(Path.Combine(buildingsDir, "Air Control Tower", "3144x.tdcad")));
        Assert.False(File.Exists(Path.Combine(buildingsDir, "Command Center", "43708.tdcad")));
        Assert.False(File.Exists(Path.Combine(buildingsDir, "HPG", "42060.tdcad")));
        Assert.False(File.Exists(Path.Combine(buildingsDir, "HQ", "2454dg.tdcad")));
        Assert.False(File.Exists(Path.Combine(buildingsDir, "Service Vehicle", "s8.tdcad")));
        Assert.False(File.Exists(Path.Combine(buildingsDir, "Underground Bunker", "6187x.tdcad")));

        Assert.Empty(Directory.GetFiles(buildingsDir, "*.zip", SearchOption.AllDirectories));
        string modularDir = Path.Combine(buildingsDir, "Modular Buildings");
        Assert.True(Directory.Exists(modularDir));
        foreach (string prefix in new[] { "10182*", "10185*", "10190*", "10197*" })
            Assert.Empty(Directory.GetFiles(modularDir, prefix));
    }

    [Fact]
    public void ModelRegistry_SchemaV2Metadata_AccurateForAllExistingModels()
    {
        var reg = ModelRegistry.CreateBuiltInDefault();
        Assert.Equal(2, reg.SchemaVersion);
        Assert.Equal(777, reg.Models.Count);

        foreach (var entry in reg.Models)
        {
            Assert.NotNull(entry.Metadata);
            Assert.Equal(entry.Status == "Modernized", entry.Metadata.IsModernized);
        }

        void Check(string id, bool mod, bool weap, bool destr, bool anim, bool skel, string sourceFmt)
        {
            var e = reg.GetById(id);
            Assert.NotNull(e);
            Assert.Equal(mod, e!.Metadata.IsModernized);
            Assert.Equal(weap, e.Metadata.RiggedWithWeapons);
            Assert.Equal(destr, e.Metadata.RiggedForDestruction);
            Assert.Equal(anim, e.Metadata.RiggedForAnimation);
            Assert.Equal(skel, e.Metadata.HasSkeletalRig);
            Assert.Equal(sourceFmt, e.Metadata.SourceFormat);
        }

        Check("avenger_battlecruiser",   true,  true,  true,  true,  false, "LDraw");
        Check("kirov_destroyer",         true,  true,  true,  true,  false, "LDraw");
        Check("atlas_carrier",           true,  false, false, true,  false, "LDraw");
        Check("f16_piranha",             true,  true,  true,  true,  false, "LDraw");
        Check("f09_valkyrie",            true,  true,  true,  true,  false, "LDraw");
        Check("sabutai_omnifighter",     true,  true,  true,  true,  false, "LDraw");
        Check("sparrowhawk_interceptor", true,  true,  true,  true,  false, "LDraw");
        Check("partisan_aa_vehicle",     true,  true,  false, true,  false, "LDraw");
        Check("arrow_iv_assault_vehicle",true,  true,  false, true,  false, "LDraw");
        Check("atlas_mw4_mech",          true,  true,  false, true,  false, "LDraw");
        Check("hre_fighter_pilot",       true,  false, false, true,  true,  "SourceEngine");
        Check("bt_hetzer",               false, false, false, true,  true,  "SourceEngine");
        Check("bt_demolisher",           false, false, false, false, false, "SourceEngine");
        Check("mw5_dire_wolf",           false, false, false, true,  true,  "SourceEngine");
        Check("zerg_zergling",           false, false, false, true,  true,  "SourceEngine");
        Check("air_control_tower",       false, false, false, false, false, "LDraw");

        var destructible = reg.FilterByMetadata(riggedForDestruction: true);
        Assert.Equal(10, destructible.Count);
        var modernized = reg.FilterByMetadata(isModernized: true);
        Assert.Equal(15, modernized.Count);
        var armed = reg.FilterByMetadata(riggedWithWeapons: true);
        Assert.Equal(13, armed.Count);
    }

    [Fact]
    public void WorkspaceModelRegistryJson_ValidatesAllConvertedMinifigVehicles()
    {
        string? root = FindWorkspaceRoot();
        if (root is null) return;

        string modelsDir = Path.Combine(root, "Models");
        string regPath = Path.Combine(modelsDir, ModelRegistry.DefaultFileName);
        var reg = ModelRegistry.LoadFromFile(regPath);
        Assert.Equal(2, reg.SchemaVersion);

        string[] vehicleIds =
        [
            "alacorn_tank", "ammo_truck_mc", "aod_bishop_transport", "aod_cizin",
            "bulldog_tank", "cardinal_transport", "centipede_scout", "chevalier_tank",
            "condor_hover_tank", "giggins_apc", "glory_heavy_tank", "hadur_support_vehicle",
            "harasser_hover_platform", "jedgar_hover_tank_lego", "jes_iii_missile_carrier",
            "long_tom_artillery", "lrm_carrier_lego", "lrm_carrier_mw4",
            "mars_assault_vehicle", "mobile_hq", "nacon_scout", "pegasus_scout_tank",
            "pegasus_mwda_hover_tank", "peregrine_vtol", "pilum_heavy_tank",
            "saracen_hover_tank", "savannah_master", "saxon_apc",
            "vehicle_service_vehicle", "shandra_acv", "skanda_vtol",
            "sm1_tank_destroyer", "sortek_assault_craft", "striker_light_tank",
            "swiftwind_scout_car", "tamerlane_tank", "tokugawa_heavy_tank",
            "towed_arrow_iv", "von_luckner_tank", "warrior_vtol", "zibler_fast_strike",
            "skadi_vtol", "sprint_vtol"
        ];

        foreach (string id in vehicleIds)
        {
            var entry = reg.GetById(id);
            Assert.NotNull(entry);
            Assert.Equal(ModelScaleClass.MinifigAircraft, entry!.ScaleClass);
            Assert.StartsWith("Vehicles/", entry.RelativeModelPath);
            Assert.Equal("Imported", entry.Status);
            Assert.False(entry.Metadata.IsModernized);
            Assert.Equal("LDraw", entry.Metadata.SourceFormat);
            Assert.Equal(0.01875, entry.CadImportScale, 5);
            Assert.Equal(1.0, entry.RealMetersPerCadUnit, 3);
            Assert.Equal(1.0, reg.GetRelativeScaleFactor(id, "partisan_aa_vehicle"), 3);
            Assert.True(entry.CadDimensions.WidthX > 0.01 && entry.CadDimensions.HeightY > 0.01 && entry.CadDimensions.LengthZ > 0.01);

            string absPath = reg.ResolveAbsoluteModelPath(id, modelsDir);
            Assert.True(File.Exists(absPath), $"Missing vehicle model {id}: {absPath}");
            var doc = TdcadParser.Parse(File.ReadAllText(absPath), absPath);
            Assert.Empty(doc.Diagnostics);

            string folderDir = Path.GetDirectoryName(absPath)!;
            foreach (string subFile in entry.Submodels)
                Assert.True(File.Exists(Path.Combine(folderDir, subFile)), $"Missing declared submodel {subFile} for {id}");

            foreach (var r in doc.Lines.Select(l => l.Element).OfType<Tdcad.Core.Document.RefElement>().Where(r => !r.IsInlineSubmodel))
            {
                string refPath = Path.Combine(folderDir, r.Target);
                Assert.True(File.Exists(refPath), $"Missing REF target {r.Target} for {id}");
                var subDoc = TdcadParser.Parse(File.ReadAllText(refPath), refPath);
                Assert.Empty(subDoc.Diagnostics);
            }
        }

        string vehiclesDir = Path.Combine(modelsDir, "Vehicles");
        Assert.Empty(Directory.GetFiles(vehiclesDir, "LEGO_*.zip", SearchOption.AllDirectories));

        // Verify numbered/custom parts were inlined cleanly and not emitted as standalone .tdcad files
        Assert.False(File.Exists(Path.Combine(vehiclesDir, "VTOL", "AoD_BishopTransport", "41769.tdcad")));
        Assert.False(File.Exists(Path.Combine(vehiclesDir, "VTOL", "AoD_BishopTransport", "50746.tdcad")));
        Assert.False(File.Exists(Path.Combine(vehiclesDir, "VTOL", "AoD_BishopTransport", "s8.tdcad")));
        Assert.False(File.Exists(Path.Combine(vehiclesDir, "Wheeled", "GigginsAPC", "43722.tdcad")));
        Assert.False(File.Exists(Path.Combine(vehiclesDir, "Hover", "Hadur", "30536x.dat.tdcad")));
        Assert.False(File.Exists(Path.Combine(vehiclesDir, "Wheeled", "JESIII", "Slope33.tdcad")));
        Assert.False(File.Exists(Path.Combine(vehiclesDir, "Tracked", "Mars", "wheel.tdcad")));
        Assert.False(File.Exists(Path.Combine(vehiclesDir, "Wheeled", "Nacon_Scout", "npeghole.tdcad")));
        Assert.False(File.Exists(Path.Combine(vehiclesDir, "Hover", "Pegasus_MWDA", "connect6.tdcad")));
        Assert.False(File.Exists(Path.Combine(vehiclesDir, "Wheeled", "Pilum", "x464.tdcad")));
        Assert.False(File.Exists(Path.Combine(vehiclesDir, "Tracked", "LongTomArty", "45729.tdcad")));
        Assert.False(File.Exists(Path.Combine(vehiclesDir, "Wheeled", "ServiceVehicle", "s8.tdcad")));
        Assert.False(File.Exists(Path.Combine(vehiclesDir, "VTOL", "Skadi_VTOL", "45705skadi.tdcad")));
        Assert.False(File.Exists(Path.Combine(vehiclesDir, "VTOL", "Sprint", "43708.tdcad")));
        Assert.False(File.Exists(Path.Combine(vehiclesDir, "VTOL", "Sprint", "41862.tdcad")));
    }

    [Fact]
    public void WorkspaceModelRegistryJson_ValidatesAllJustinRahnGroundVehicles()
    {
        string? root = FindWorkspaceRoot();
        if (root is null) return;

        string modelsDir = Path.Combine(root, "Models");
        string regPath = Path.Combine(modelsDir, ModelRegistry.DefaultFileName);
        var reg = ModelRegistry.LoadFromFile(regPath);
        Assert.Equal(2, reg.SchemaVersion);
        Assert.Equal(777, reg.Models.Count);

        string[] justinVehicleIds =
        [
            "archer_am", "av200_ac", "av400_ac", "av401_ac", "av412_ac", "av423_ac", "av500_ac",
            "badger_av", "buccaneer_av", "civveh_fire_engine", "mash_ambulance", "mash_ambulance_b",
            "mash_surgery_truck", "mash_surgery_truck_deployed", "spaceport_patrol_car", "spaceport_patrol_car_open",
            "dagger_av", "enforcer_ac", "guppy_av", "paladin_ifv", "repair_rig_acv", "tatar_av", "uv10_uv",
            "bear_mav", "bear_mav_cargo", "bear_mav_apc", "chevalier_apc", "swat_rammer",
            "ferret_acv", "hammer_htt", "schwert_htt", "spartan_apc",
            "dasher_av", "falco_ac", "sentinel_ac", "siglio_ac", "skywatcher_aas",
            "stinger_hht", "targe_apc", "uv20_uv", "wolverine_lht",
            "swat_van", "kiyoweafrit_has", "little_joe_at",
            "blackbird_lmvtol", "devlek_hbvtol",
            "lightning_lavtol", "lightning_lavtol_alarm",
            "lightning_mk2_lavtol", "lightning_mk2_lavtol_alarm",
            "lightning_mk3_lavtol", "lightning_mk3_lavtol_landed",
            "mi889_arals_hmvtol",
            "peregrine_savtol", "peregrine_savtol_landed",
            "skycrane_hlvtol", "skycrane_hlvtol_landed", "skycrane_hlvtol_medevac", "skycrane_hlvtol_troopdrop", "skycrane_hlvtol_gunship",
            "skycrane_mk2_hlvtol", "skycrane_mk2_hlvtol_landed", "skycrane_mk2_hlvtol_medevac", "skycrane_mk2_hlvtol_troop", "skycrane_mk2_hlvtol_cargo",
            "skycrane_mk3_hlvtol", "skycrane_mk3_hlvtol_landed",
            "skyhawk_mmvtol", "skyhawk_mmvtol_cargo", "skyhawk_mmvtol_gunship",
            "skyhawk_mk2_mmvtol", "skyhawk_mk2_mmvtol_a", "skyhawk_mk2_mmvtol_cargo", "skyhawk_mk2_mmvtol_gunship",
            "werewolf_havtol", "werewolf_havtol_b",
            "werewolf_mk2_havtol", "werewolf_mk2_havtol_b",
            "werewolf_mk3_havtol", "werewolf_mk3_havtol_landed", "werewolf_mk3_havtol_alarm",
            "civveh_news_truck", "civveh_news_truck_deployed", "civveh_toad",
            "hett_acv", "hett_acv_a", "hett_acv_b", "hett_acv_c", "hett_acv_d", "hett_acv_e", "hett_acv_f",
            "improvfv_guncart", "improvfv_guntruck", "improvfv_guntruck_aa", "improvfv_guntruck_rocket",
            "improvfv_technical_1", "improvfv_technical_2", "improvfv_technical_3", "improvfv_van",
            "marauder_lwt", "peacemaker_joe_mk2_at", "peacemaker_joe_mk2_at_a", "supplier_acv", "uhett_acv",
            "armadillo_apc", "armadillo_mk2_apc", "armadillo_mk3_apc",
            "dragon_htt", "leopard_uhtt", "puma_mk3_mtt", "striker_lrm", "striker_lrm_open",
            "civveh_emissary", "civveh_pursuer", "civveh_savior", "civveh_suppresser",
            "swat_rammer_mk2", "civveh_truck_1001h", "civveh_truck_1001h_container", "civveh_ultramedic",
            "florentine_hht", "macha_las", "thunderbolt_poc", "wolverine_mk2_lht",
            "condor_htt", "condor_mk2_htt", "condor_mk3_htt",
            "heavy_carrier_lrm", "heavy_carrier_lrm_closed",
            "puma_mtt", "puma_mk2_mtt",
            "medium_carrier_lrm", "medium_carrier_lrm_closed",
            "wolf_av", "wolf_mk2_av"
        ];

        foreach (string id in justinVehicleIds)
        {
            var entry = reg.GetById(id);
            Assert.NotNull(entry);
            Assert.Equal(ModelScaleClass.MinifigAircraft, entry!.ScaleClass);
            Assert.StartsWith("Vehicles/", entry.RelativeModelPath);
            Assert.Equal("Imported", entry.Status);
            Assert.False(entry.Metadata.IsModernized);
            Assert.Equal("LDraw", entry.Metadata.SourceFormat);
            Assert.Equal(0.01875, entry.CadImportScale, 5);
            Assert.Equal(1.0, entry.RealMetersPerCadUnit, 3);
            Assert.Equal(1.0, reg.GetRelativeScaleFactor(id, "partisan_aa_vehicle"), 3);
            Assert.True(entry.CadDimensions.WidthX > 0.01 && entry.CadDimensions.HeightY > 0.01 && entry.CadDimensions.LengthZ > 0.01);

            string absPath = reg.ResolveAbsoluteModelPath(id, modelsDir);
            Assert.True(File.Exists(absPath), $"Missing vehicle model {id}: {absPath}");
            var doc = TdcadParser.Parse(File.ReadAllText(absPath), absPath);
            Assert.Empty(doc.Diagnostics);

            string folderDir = Path.GetDirectoryName(absPath)!;
            foreach (string subFile in entry.Submodels)
                Assert.True(File.Exists(Path.Combine(folderDir, subFile)), $"Missing declared submodel {subFile} for {id}");

            foreach (var r in doc.Lines.Select(l => l.Element).OfType<Tdcad.Core.Document.RefElement>().Where(r => !r.IsInlineSubmodel))
            {
                string refPath = Path.Combine(folderDir, r.Target);
                Assert.True(File.Exists(refPath), $"Missing REF target {r.Target} for {id}");
                var subDoc = TdcadParser.Parse(File.ReadAllText(refPath), refPath);
                Assert.Empty(subDoc.Diagnostics);
            }
        }

        string[] justinCharacterIds =
        [
            "risf_crimson_guard", "risf_infantry", "risf_infantry_a", "risf_marine", "risf_marine_a"
        ];

        foreach (string id in justinCharacterIds)
        {
            var entry = reg.GetById(id);
            Assert.NotNull(entry);
            Assert.Equal(ModelScaleClass.MinifigAircraft, entry!.ScaleClass);
            Assert.StartsWith("Characters/", entry.RelativeModelPath);
            Assert.Equal("Imported", entry.Status);
            Assert.False(entry.Metadata.IsModernized);
            Assert.Equal("LDraw", entry.Metadata.SourceFormat);
            Assert.Equal(0.01875, entry.CadImportScale, 5);
            Assert.Equal(1.0, entry.RealMetersPerCadUnit, 3);
            Assert.True(entry.CadDimensions.WidthX > 0.01 && entry.CadDimensions.HeightY > 0.01 && entry.CadDimensions.LengthZ > 0.01);

            string absPath = reg.ResolveAbsoluteModelPath(id, modelsDir);
            Assert.True(File.Exists(absPath), $"Missing character model {id}: {absPath}");
            var doc = TdcadParser.Parse(File.ReadAllText(absPath), absPath);
            Assert.Empty(doc.Diagnostics);

            string folderDir = Path.GetDirectoryName(absPath)!;
            foreach (string subFile in entry.Submodels)
                Assert.True(File.Exists(Path.Combine(folderDir, subFile)), $"Missing declared submodel {subFile} for {id}");

            foreach (var r in doc.Lines.Select(l => l.Element).OfType<Tdcad.Core.Document.RefElement>().Where(r => !r.IsInlineSubmodel))
            {
                string refPath = Path.Combine(folderDir, r.Target);
                Assert.True(File.Exists(refPath), $"Missing REF target {r.Target} for {id}");
                var subDoc = TdcadParser.Parse(File.ReadAllText(refPath), refPath);
                Assert.Empty(subDoc.Diagnostics);
            }
        }

        foreach (var (id, expectedLength) in new[] { ("star_destroyer", 1624.0), ("republic_attack_cruiser", 1291.0) })
        {
            var entry = reg.GetById(id);
            Assert.NotNull(entry);
            Assert.Equal(ModelScaleClass.CapitalStarship, entry!.ScaleClass);
            Assert.StartsWith("Starships/", entry.RelativeModelPath);
            Assert.Equal("Imported", entry.Status);
            Assert.False(entry.Metadata.IsModernized);
            Assert.Equal("LDraw", entry.Metadata.SourceFormat);
            Assert.Equal(0.10, entry.CadImportScale, 4);
            Assert.Equal(expectedLength, entry.CanonicalLengthMeters, 1);
            Assert.InRange(reg.GetRelativeScaleFactor(id, "avenger_battlecruiser"), 9.9, 10.1);
            Assert.True(entry.CadDimensions.WidthX > 0.01 && entry.CadDimensions.HeightY > 0.01 && entry.CadDimensions.LengthZ > 0.01);

            string absPath = reg.ResolveAbsoluteModelPath(id, modelsDir);
            Assert.True(File.Exists(absPath), $"Missing starship model {id}: {absPath}");
            var doc = TdcadParser.Parse(File.ReadAllText(absPath), absPath);
            Assert.Empty(doc.Diagnostics);
        }

        string[] bomberIds = ["blodkorv", "blodkorv_b", "blodkorv_c", "blodkorv_d"];
        foreach (string id in bomberIds)
        {
            var entry = reg.GetById(id);
            Assert.NotNull(entry);
            Assert.Equal(ModelScaleClass.MinifigAircraft, entry!.ScaleClass);
            Assert.StartsWith("Aerospace/Bombers/", entry.RelativeModelPath);
            Assert.Equal("Imported", entry.Status);
            Assert.False(entry.Metadata.IsModernized);
            Assert.Equal("LDraw", entry.Metadata.SourceFormat);
            Assert.Equal(0.01875, entry.CadImportScale, 5);
            Assert.Equal(1.0, entry.RealMetersPerCadUnit, 3);
            Assert.Equal(1.0, reg.GetRelativeScaleFactor(id, "f16_piranha"), 3);
            Assert.True(entry.CadDimensions.WidthX > 0.01 && entry.CadDimensions.HeightY > 0.01 && entry.CadDimensions.LengthZ > 0.01);

            string absPath = reg.ResolveAbsoluteModelPath(id, modelsDir);
            Assert.True(File.Exists(absPath), $"Missing bomber model {id}: {absPath}");
            var doc = TdcadParser.Parse(File.ReadAllText(absPath), absPath);
            Assert.Empty(doc.Diagnostics);

            string folderDir = Path.GetDirectoryName(absPath)!;
            foreach (string subFile in entry.Submodels)
                Assert.True(File.Exists(Path.Combine(folderDir, subFile)), $"Missing declared submodel {subFile} for {id}");

            foreach (var r in doc.Lines.Select(l => l.Element).OfType<Tdcad.Core.Document.RefElement>().Where(r => !r.IsInlineSubmodel))
            {
                string refPath = Path.Combine(folderDir, r.Target);
                Assert.True(File.Exists(refPath), $"Missing REF target {r.Target} for {id}");
                var subDoc = TdcadParser.Parse(File.ReadAllText(refPath), refPath);
                Assert.Empty(subDoc.Diagnostics);
            }
        }
    }

    [Fact]
    public void WorkspaceModelRegistryJson_ValidatesAllJustinRahnStarships()
    {
        string? root = FindWorkspaceRoot();
        if (root is null) return;

        string modelsDir = Path.Combine(root, "Models");
        string regPath = Path.Combine(modelsDir, ModelRegistry.DefaultFileName);
        var reg = ModelRegistry.LoadFromFile(regPath);
        Assert.Equal(2, reg.SchemaVersion);
        Assert.Equal(777, reg.Models.Count);

        string[] starshipIds =
        [
            "alaska_mk2_carrier", "alpha_omega_battleship", "asclepius_hospital_ship", "aztec_mk2_cruiser",
            "bastion_mk2_flagship", "broktai_cruiser_destroyer", "caspia_frigate", "cossack_frigate",
            "crab_heavy_cruiser", "crawfish_corvette", "eclipse_flagship", "gardien_frigate",
            "grappler_tug", "grappler_tug_open", "guardian_frigate", "hammerhead_cruiser",
            "indomitable_mk2_cruiser", "alien_mothership", "provider_mk2_logistics", "repulse_corvette",
            "saucer_destroyer", "shrimp_destroyer", "sovereign_battleship", "squid_battleship",
            "trenchant_corvette", "triumph_mk2_flagship", "tunguska_flagship", "tupolev_gunboat",
            "typhoon_mk2_frigate", "ueda_frigate", "mercury_transport",
            "acheron_flagship", "alaska_carrier", "alaska_carrier_old", "ares_flagship",
            "avalon_mk2_flagship", "avalon_mk2_flagship_b", "bastion_flagship", "chimera_flagship",
            "defender_defense_platform", "eagle_heavy_destroyer", "hermes_flagship", "indomitable_cruiser",
            "liberty_battlecruiser", "marshall_corvette", "phalanx_cruiser", "protector_frigate",
            "sakura_flagship", "singular_will_flagship", "startide_ii_flagship", "triumph_flagship",
            "typhoon_frigate", "typhoon_frigate_old",
            "aeneas_flagship", "allegiance_flagship", "eagle_mk2_heavy_destroyer", "judicator_mk2_flagship",
            "liberator_carrier", "minerva_destroyer", "monarch_flagship", "nechushtan_flagship",
            "phalanx_mk2_cruiser", "scipio_destroyer", "thyrsus_flagship", "victory_flagship",
            "avalon_flagship",
            "hammerhead_frigate", "sphynx_destroyer",
            "iron_hand_flagship", "methuselah_colony_ship"
        ];

        foreach (string id in starshipIds)
        {
            var entry = reg.GetById(id);
            Assert.NotNull(entry);
            Assert.Equal(ModelScaleClass.CapitalStarship, entry!.ScaleClass);
            Assert.StartsWith("Starships/", entry.RelativeModelPath);
            Assert.Equal("Imported", entry.Status);
            Assert.False(entry.Metadata.IsModernized);
            Assert.Equal("LDraw", entry.Metadata.SourceFormat);
            Assert.Equal(0.10, entry.CadImportScale, 4);
            Assert.InRange(reg.GetRelativeScaleFactor(id, "avenger_battlecruiser"), 0.99, 1.01);
            Assert.True(entry.CadDimensions.WidthX > 0.01 && entry.CadDimensions.HeightY > 0.01 && entry.CadDimensions.LengthZ > 0.01);

            string absPath = reg.ResolveAbsoluteModelPath(id, modelsDir);
            Assert.True(File.Exists(absPath), $"Missing starship model {id}: {absPath}");
            var doc = TdcadParser.Parse(File.ReadAllText(absPath), absPath);
            Assert.Empty(doc.Diagnostics);

            string folderDir = Path.GetDirectoryName(absPath)!;
            foreach (string subFile in entry.Submodels)
                Assert.True(File.Exists(Path.Combine(folderDir, subFile)), $"Missing declared submodel {subFile} for {id}");

            foreach (var r in doc.Lines.Select(l => l.Element).OfType<Tdcad.Core.Document.RefElement>().Where(r => !r.IsInlineSubmodel))
            {
                string refPath = Path.Combine(folderDir, r.Target);
                Assert.True(File.Exists(refPath), $"Missing REF target {r.Target} for {id}");
                var subDoc = TdcadParser.Parse(File.ReadAllText(refPath), refPath);
                Assert.Empty(subDoc.Diagnostics);
            }
        }

        foreach (var (id, expectedLength) in new[] { ("star_destroyer", 1624.0), ("republic_attack_cruiser", 1291.0) })
        {
            var entry = reg.GetById(id);
            Assert.NotNull(entry);
            Assert.Equal(ModelScaleClass.CapitalStarship, entry!.ScaleClass);
            Assert.StartsWith("Starships/", entry.RelativeModelPath);
            Assert.Equal("Imported", entry.Status);
            Assert.False(entry.Metadata.IsModernized);
            Assert.Equal("LDraw", entry.Metadata.SourceFormat);
            Assert.Equal(0.10, entry.CadImportScale, 4);
            Assert.Equal(expectedLength, entry.CanonicalLengthMeters, 1);
            Assert.InRange(reg.GetRelativeScaleFactor(id, "avenger_battlecruiser"), 9.9, 10.1);
            Assert.True(entry.CadDimensions.WidthX > 0.01 && entry.CadDimensions.HeightY > 0.01 && entry.CadDimensions.LengthZ > 0.01);

            string absPath = reg.ResolveAbsoluteModelPath(id, modelsDir);
            Assert.True(File.Exists(absPath), $"Missing starship model {id}: {absPath}");
            var doc = TdcadParser.Parse(File.ReadAllText(absPath), absPath);
            Assert.Empty(doc.Diagnostics);
        }

        string[] bomberIds = ["blodkorv", "blodkorv_b", "blodkorv_c", "blodkorv_d"];
        foreach (string id in bomberIds)
        {
            var entry = reg.GetById(id);
            Assert.NotNull(entry);
            Assert.Equal(ModelScaleClass.MinifigAircraft, entry!.ScaleClass);
            Assert.StartsWith("Aerospace/Bombers/", entry.RelativeModelPath);
            Assert.Equal("Imported", entry.Status);
            Assert.False(entry.Metadata.IsModernized);
            Assert.Equal("LDraw", entry.Metadata.SourceFormat);
            Assert.Equal(0.01875, entry.CadImportScale, 5);
            Assert.Equal(1.0, entry.RealMetersPerCadUnit, 3);
            Assert.Equal(1.0, reg.GetRelativeScaleFactor(id, "f16_piranha"), 3);
            Assert.True(entry.CadDimensions.WidthX > 0.01 && entry.CadDimensions.HeightY > 0.01 && entry.CadDimensions.LengthZ > 0.01);

            string absPath = reg.ResolveAbsoluteModelPath(id, modelsDir);
            Assert.True(File.Exists(absPath), $"Missing bomber model {id}: {absPath}");
            var doc = TdcadParser.Parse(File.ReadAllText(absPath), absPath);
            Assert.Empty(doc.Diagnostics);

            string folderDir = Path.GetDirectoryName(absPath)!;
            foreach (string subFile in entry.Submodels)
                Assert.True(File.Exists(Path.Combine(folderDir, subFile)), $"Missing declared submodel {subFile} for {id}");

            foreach (var r in doc.Lines.Select(l => l.Element).OfType<Tdcad.Core.Document.RefElement>().Where(r => !r.IsInlineSubmodel))
            {
                string refPath = Path.Combine(folderDir, r.Target);
                Assert.True(File.Exists(refPath), $"Missing REF target {r.Target} for {id}");
                var subDoc = TdcadParser.Parse(File.ReadAllText(refPath), refPath);
                Assert.Empty(subDoc.Diagnostics);
            }
        }
    }

    [Fact]
    public void WorkspaceModelRegistryJson_ValidatesStarWarsHoverVehicles()
    {
        string? root = FindWorkspaceRoot();
        if (root is null) return;

        string modelsDir = Path.Combine(root, "Models");
        string regPath = Path.Combine(modelsDir, ModelRegistry.DefaultFileName);
        var reg = ModelRegistry.LoadFromFile(regPath);
        Assert.Equal(2, reg.SchemaVersion);
        Assert.Equal(777, reg.Models.Count);

        string[] swHoverIds =
        [
            "snowspeeder",
            "aat1_assault_tank",
            "landspeeder",
            "landspeeder_diorama",
            "speeder_bike",
            "speeder_bikes_diorama",
            "mtt_transport",
            "sebulba_podracer",
            "anakin_podracer",
            "anakin_podracer_diorama"
        ];

        foreach (string id in swHoverIds)
        {
            var entry = reg.GetById(id);
            Assert.NotNull(entry);
            Assert.Equal(ModelScaleClass.MinifigAircraft, entry!.ScaleClass);
            Assert.StartsWith("Vehicles/Hover/", entry.RelativeModelPath);
            Assert.Equal("Imported", entry.Status);
            Assert.False(entry.Metadata.IsModernized);
            Assert.Equal("LDraw", entry.Metadata.SourceFormat);
            Assert.Equal(1.0, entry.RealMetersPerCadUnit, 3);
            Assert.Equal(1.0, reg.GetRelativeScaleFactor(id, "partisan_aa_vehicle"), 3);
            Assert.True(entry.CadDimensions.WidthX > 0.01 && entry.CadDimensions.HeightY > 0.01 && entry.CadDimensions.LengthZ > 0.01);

            string absPath = reg.ResolveAbsoluteModelPath(id, modelsDir);
            Assert.True(File.Exists(absPath), $"Missing hover vehicle model {id}: {absPath}");
            var doc = TdcadParser.Parse(File.ReadAllText(absPath), absPath);
            Assert.Empty(doc.Diagnostics);

            string folderDir = Path.GetDirectoryName(absPath)!;
            foreach (string subFile in entry.Submodels)
                Assert.True(File.Exists(Path.Combine(folderDir, subFile)), $"Missing declared submodel {subFile} for {id}");

            foreach (var r in doc.Lines.Select(l => l.Element).OfType<Tdcad.Core.Document.RefElement>().Where(r => !r.IsInlineSubmodel))
            {
                string refPath = Path.Combine(folderDir, r.Target);
                Assert.True(File.Exists(refPath), $"Missing REF target {r.Target} for {id}");
                var subDoc = TdcadParser.Parse(File.ReadAllText(refPath), refPath);
                Assert.Empty(subDoc.Diagnostics);
            }
        }

        var snowspeeder = reg.GetById("snowspeeder")!;
        Assert.Equal("Snowspeeder", snowspeeder.DisplayName);
        Assert.Equal(5.3, snowspeeder.CanonicalLengthMeters, 1);

        var aat1 = reg.GetById("aat1_assault_tank")!;
        Assert.Equal(9.75, aat1.CanonicalLengthMeters, 1);

        var mtt = reg.GetById("mtt_transport")!;
        Assert.Equal(31.0, mtt.CanonicalLengthMeters, 1);

        var sebulba = reg.GetById("sebulba_podracer")!;
        Assert.Equal(9.47, sebulba.CanonicalLengthMeters, 1);
    }

    [Fact]
    public void WorkspaceModelRegistryJson_ValidatesClassicSpaceVehicles()
    {
        string? root = FindWorkspaceRoot();
        if (root is null) return;

        string modelsDir = Path.Combine(root, "Models");
        string regPath = Path.Combine(modelsDir, ModelRegistry.DefaultFileName);
        var reg = ModelRegistry.LoadFromFile(regPath);
        Assert.Equal(2, reg.SchemaVersion);
        Assert.Equal(777, reg.Models.Count);

        string[] wheeledIds =
        [
            "all_terrain_vehicle",
            "mobile_ground_tracking_station",
            "mobile_lab",
            "radar_truck",
            "shovel_buggy",
            "space_buggy",
            "strata_scooter"
        ];

        string[] hoverIds =
        [
            "hovercraft",
            "rocket_sled",
            "space_scooter",
            "two_man_scooter"
        ];

        foreach (string id in wheeledIds.Concat(hoverIds))
        {
            var entry = reg.GetById(id);
            Assert.NotNull(entry);
            Assert.Equal(ModelScaleClass.MinifigAircraft, entry!.ScaleClass);
            string expectedPrefix = wheeledIds.Contains(id) ? "Vehicles/Wheeled/" : "Vehicles/Hover/";
            Assert.StartsWith(expectedPrefix, entry.RelativeModelPath);
            Assert.Equal("Imported", entry.Status);
            Assert.False(entry.Metadata.IsModernized);
            Assert.Equal("LDraw", entry.Metadata.SourceFormat);
            Assert.Equal(0.01875, entry.CadImportScale, 5);
            Assert.Equal(1.0, entry.RealMetersPerCadUnit, 3);
            Assert.Equal(1.0, reg.GetRelativeScaleFactor(id, "partisan_aa_vehicle"), 3);
            Assert.True(entry.CadDimensions.WidthX > 0.01 && entry.CadDimensions.HeightY > 0.01 && entry.CadDimensions.LengthZ > 0.01);

            string absPath = reg.ResolveAbsoluteModelPath(id, modelsDir);
            Assert.True(File.Exists(absPath), $"Missing Classic Space vehicle model {id}: {absPath}");
            var doc = TdcadParser.Parse(File.ReadAllText(absPath), absPath);
            Assert.Empty(doc.Diagnostics);
        }
    }

    [Fact]
    public void WorkspaceModelRegistryJson_ValidatesJustinRahnAndSpaceBuildings()
    {
        string? root = FindWorkspaceRoot();
        if (root is null) return;

        string modelsDir = Path.Combine(root, "Models");
        string regPath = Path.Combine(modelsDir, ModelRegistry.DefaultFileName);
        var reg = ModelRegistry.LoadFromFile(regPath);
        Assert.Equal(2, reg.SchemaVersion);
        Assert.Equal(777, reg.Models.Count);

        string[] buildingIds =
        [
            "alpha1_rocket_base",
            "beta1_command_base",
            "robot_command_center",
            "space_command_center",
            "heavy_defense_turret",
            "light_defense_turret",
            "medium_defense_turret"
        ];

        foreach (string id in buildingIds)
        {
            var entry = reg.GetById(id);
            Assert.NotNull(entry);
            Assert.Equal(ModelScaleClass.MinifigAircraft, entry!.ScaleClass);
            Assert.StartsWith("Buildings/", entry.RelativeModelPath);
            Assert.Equal("Imported", entry.Status);
            Assert.False(entry.Metadata.IsModernized);
            Assert.Equal("LDraw", entry.Metadata.SourceFormat);
            Assert.Equal(0.01875, entry.CadImportScale, 5);
            Assert.Equal(1.0, entry.RealMetersPerCadUnit, 3);
            Assert.Equal(1.0, reg.GetRelativeScaleFactor(id, "f16_piranha"), 3);
            Assert.True(entry.CadDimensions.WidthX > 0.01 && entry.CadDimensions.HeightY > 0.01 && entry.CadDimensions.LengthZ > 0.01);

            string absPath = reg.ResolveAbsoluteModelPath(id, modelsDir);
            Assert.True(File.Exists(absPath), $"Missing building model {id}: {absPath}");
            var doc = TdcadParser.Parse(File.ReadAllText(absPath), absPath);
            Assert.Empty(doc.Diagnostics);

            string folderDir = Path.GetDirectoryName(absPath)!;
            foreach (string subFile in entry.Submodels)
                Assert.True(File.Exists(Path.Combine(folderDir, subFile)), $"Missing declared submodel {subFile} for {id}");

            foreach (var r in doc.Lines.Select(l => l.Element).OfType<Tdcad.Core.Document.RefElement>().Where(r => !r.IsInlineSubmodel))
            {
                string refPath = Path.Combine(folderDir, r.Target);
                Assert.True(File.Exists(refPath), $"Missing REF target {r.Target} for {id}");
                var subDoc = TdcadParser.Parse(File.ReadAllText(refPath), refPath);
                Assert.Empty(subDoc.Diagnostics);
            }
        }
    }

    [Fact]
    public void WorkspaceModelRegistryJson_ValidatesRailVehicles()
    {
        string? root = FindWorkspaceRoot();
        if (root is null) return;

        string modelsDir = Path.Combine(root, "Models");
        string regPath = Path.Combine(modelsDir, ModelRegistry.DefaultFileName);
        var reg = ModelRegistry.LoadFromFile(regPath);
        Assert.Equal(2, reg.SchemaVersion);
        Assert.Equal(777, reg.Models.Count);

        var entry = reg.GetById("christmas_train");
        Assert.NotNull(entry);
        Assert.Equal(ModelScaleClass.MinifigAircraft, entry!.ScaleClass);
        Assert.StartsWith("Vehicles/Rails/", entry.RelativeModelPath);
        Assert.Equal("Imported", entry.Status);
        Assert.False(entry.Metadata.IsModernized);
        Assert.Equal("LDraw", entry.Metadata.SourceFormat);
        Assert.Equal(0.01875, entry.CadImportScale, 5);
        Assert.Equal(1.0, entry.RealMetersPerCadUnit, 3);
        Assert.Equal(1.0, reg.GetRelativeScaleFactor("christmas_train", "partisan_aa_vehicle"), 3);
        Assert.True(entry.CadDimensions.WidthX > 0.01 && entry.CadDimensions.HeightY > 0.01 && entry.CadDimensions.LengthZ > 0.01);

        string absPath = reg.ResolveAbsoluteModelPath("christmas_train", modelsDir);
        Assert.True(File.Exists(absPath), $"Missing rail vehicle model: {absPath}");
        var doc = TdcadParser.Parse(File.ReadAllText(absPath), absPath);
        Assert.Empty(doc.Diagnostics);
    }

    [Fact]
    public void WorkspaceModelRegistryJson_ValidatesJustinRahnSystemsAerospace()
    {
        string? root = FindWorkspaceRoot();
        if (root is null) return;

        string modelsDir = Path.Combine(root, "Models");
        string regPath = Path.Combine(modelsDir, ModelRegistry.DefaultFileName);
        var reg = ModelRegistry.LoadFromFile(regPath);
        Assert.Equal(2, reg.SchemaVersion);
        Assert.Equal(777, reg.Models.Count);

        var groups = new (string Prefix, string[] Ids)[]
        {
            ("Aerospace/Fighters/", [
                "blinder_lf", "cougar_mf", "cougar_mf_clean", "coyote_mmf", "coyote_mmf_clean", "cuttlefish_mf",
                "f4_raven", "f4_raven_clean", "f700_lf", "f700_lf_clean", "f800_mf", "f800_mf_unmanned",
                "f900_hf", "f900_hf_clean", "griffin_mf", "hornet_mk2", "hornet_mk2_landed",
                "leopard_hmf", "leopard_hmf_clean", "rapier_mk2", "rapier_mk2_landed", "rapier_mk2_clean",
                "raven_mf", "raven_mf_clean", "raven_mk3_mf",
                "seydlitz_mk2_mf", "seydlitz_mk2_mf_landed", "seydlitz_mk2_mf_type_b", "seydlitz_mk2_mf_type_c", "seydlitz_mk2_mf_basic",
                "spacehawk_msf", "templar_hmf", "tiger_hmf", "tiger_hmf_clean", "wasp_lf"
            ]),
            ("Aerospace/Bombers/", [
                "gyrfalcon_mb", "ocelot_mb", "ocelot_mb_clean"
            ]),
            ("Aerospace/Transports/", [
                "beluga_ld", "beluga_mk2_ld", "beluga_mk2_ld_a", "beluga_mk2_ld_troop", "beluga_mk2_ld_medical", "beluga_mk2_ld_vehicle",
                "corsair_ls", "corsair_ls_b", "corsair_mk2_ls", "corsair_mk2_ls_b",
                "sirius_bts_engine", "sirius_bts_caboose",
                "sirius_pod_ammo", "sirius_pod_general", "sirius_pod_liquid", "sirius_pod_refrigerator", "sirius_pod_vehicle",
                "t8_buffalo_ld", "t8_buffalo_ld_unmanned"
            ]),
            ("Aerospace/Civilian/", [
                "roustabout_cws"
            ])
        };

        foreach (var (prefix, ids) in groups)
        {
            foreach (string id in ids)
            {
                var entry = reg.GetById(id);
                Assert.NotNull(entry);
                Assert.Equal(ModelScaleClass.MinifigAircraft, entry!.ScaleClass);
                Assert.StartsWith(prefix, entry.RelativeModelPath);
                Assert.Equal("Imported", entry.Status);
                Assert.False(entry.Metadata.IsModernized);
                Assert.Equal("LDraw", entry.Metadata.SourceFormat);
                Assert.Equal(0.01875, entry.CadImportScale, 5);
                Assert.Equal(1.0, entry.RealMetersPerCadUnit, 3);
                Assert.Equal(1.0, reg.GetRelativeScaleFactor(id, "f16_piranha"), 3);
                Assert.True(entry.CadDimensions.WidthX > 0.01 && entry.CadDimensions.HeightY > 0.01 && entry.CadDimensions.LengthZ > 0.01);

                string absPath = reg.ResolveAbsoluteModelPath(id, modelsDir);
                Assert.True(File.Exists(absPath), $"Missing aerospace model {id}: {absPath}");
                var doc = TdcadParser.Parse(File.ReadAllText(absPath), absPath);
                Assert.Empty(doc.Diagnostics);

                string folderDir = Path.GetDirectoryName(absPath)!;
                foreach (string subFile in entry.Submodels)
                    Assert.True(File.Exists(Path.Combine(folderDir, subFile)), $"Missing declared submodel {subFile} for {id}");

                foreach (var r in doc.Lines.Select(l => l.Element).OfType<Tdcad.Core.Document.RefElement>().Where(r => !r.IsInlineSubmodel))
                {
                    string refPath = Path.Combine(folderDir, r.Target);
                    Assert.True(File.Exists(refPath), $"Missing REF target {r.Target} for {id}");
                    var subDoc = TdcadParser.Parse(File.ReadAllText(refPath), refPath);
                    Assert.Empty(subDoc.Diagnostics);
                }
            }
        }
    }

    [Fact]
    public void WorkspaceWeaponsSubmodels_ParseCleanlyAndResolveRefs()
    {
        string? root = FindWorkspaceRoot();
        if (root is null) return;

        string weaponsDir = Path.Combine(root, "Models", "Weapons");
        var expectedCounts = new (string Folder, int Count)[]
        {
            ("Capitalship", 12),
            ("Missiles", 22),
            ("Special", 2)
        };

        foreach (var (folder, expectedCount) in expectedCounts)
        {
            string dir = Path.Combine(weaponsDir, folder);
            Assert.True(Directory.Exists(dir), $"Missing weapons subfolder: {dir}");

            string[] files = Directory.GetFiles(dir, "*.tdcad");
            Assert.Equal(expectedCount, files.Length);

            foreach (string file in files)
            {
                var doc = TdcadParser.Parse(File.ReadAllText(file), file);
                Assert.Empty(doc.Diagnostics);

                foreach (var r in doc.Lines.Select(l => l.Element).OfType<Tdcad.Core.Document.RefElement>().Where(r => !r.IsInlineSubmodel))
                {
                    string refPath = Path.Combine(dir, r.Target);
                    Assert.True(File.Exists(refPath), $"Missing REF target {r.Target} in {file}");
                    var subDoc = TdcadParser.Parse(File.ReadAllText(refPath), refPath);
                    Assert.Empty(subDoc.Diagnostics);
                }
            }
        }
    }

    [Fact]
    public void WorkspaceModelRegistryJson_ValidatesStarWarsMechs()
    {
        string? root = FindWorkspaceRoot();
        if (root is null) return;

        string modelsDir = Path.Combine(root, "Models");
        string regPath = Path.Combine(modelsDir, ModelRegistry.DefaultFileName);
        var reg = ModelRegistry.LoadFromFile(regPath);
        Assert.Equal(2, reg.SchemaVersion);
        Assert.Equal(777, reg.Models.Count);

        string[] walkerIds = ["sw_at_at", "sw_at_st", "sw_at_te"];
        foreach (string id in walkerIds)
        {
            var entry = reg.GetById(id);
            Assert.NotNull(entry);
            Assert.Equal(ModelScaleClass.MinifigAircraft, entry!.ScaleClass);
            Assert.StartsWith("Mechs/", entry.RelativeModelPath);
            Assert.Equal("Imported", entry.Status);
            Assert.False(entry.Metadata.IsModernized);
            Assert.Equal("LDraw", entry.Metadata.SourceFormat);
            Assert.Equal(1.0, entry.RealMetersPerCadUnit, 3);
            Assert.Equal(1.0, reg.GetRelativeScaleFactor(id, "atlas_mw4_mech"), 3);
            Assert.True(entry.CadDimensions.WidthX > 0.01 && entry.CadDimensions.HeightY > 0.01 && entry.CadDimensions.LengthZ > 0.01);

            string absPath = reg.ResolveAbsoluteModelPath(id, modelsDir);
            Assert.True(File.Exists(absPath), $"Missing Star Wars walker model {id}: {absPath}");
            var doc = TdcadParser.Parse(File.ReadAllText(absPath), absPath);
            Assert.Empty(doc.Diagnostics);
        }

        Assert.Equal(22.5, reg.GetById("sw_at_at")!.CadDimensions.HeightY, 1);
        Assert.Equal(8.6, reg.GetById("sw_at_st")!.CadDimensions.HeightY, 1);
        Assert.Equal(22.02, reg.GetById("sw_at_te")!.CanonicalLengthMeters, 1);
    }

    [Fact]
    public void WorkspaceModelRegistryJson_ValidatesStarWarsAerospace()
    {
        string? root = FindWorkspaceRoot();
        if (root is null) return;

        string modelsDir = Path.Combine(root, "Models");
        string regPath = Path.Combine(modelsDir, ModelRegistry.DefaultFileName);
        var reg = ModelRegistry.LoadFromFile(regPath);
        Assert.Equal(2, reg.SchemaVersion);
        Assert.Equal(777, reg.Models.Count);

        var entry = reg.GetById("x_wing");
        Assert.NotNull(entry);
        Assert.Equal(ModelScaleClass.MinifigAircraft, entry!.ScaleClass);
        Assert.StartsWith("Aerospace/Fighters/", entry.RelativeModelPath);
        Assert.Equal("Imported", entry.Status);
        Assert.False(entry.Metadata.IsModernized);
        Assert.Equal("LDraw", entry.Metadata.SourceFormat);
        Assert.Equal(1.0, entry.RealMetersPerCadUnit, 3);
        Assert.Equal(1.0, reg.GetRelativeScaleFactor("x_wing", "f16_piranha"), 3);
        Assert.Equal(12.5, entry.CanonicalLengthMeters, 1);

        string absPath = reg.ResolveAbsoluteModelPath("x_wing", modelsDir);
        Assert.True(File.Exists(absPath), $"Missing Star Wars fighter model: {absPath}");
        var doc = TdcadParser.Parse(File.ReadAllText(absPath), absPath);
        Assert.Empty(doc.Diagnostics);

        var ywing = reg.GetById("y_wing");
        Assert.NotNull(ywing);
        Assert.Equal(ModelScaleClass.MinifigAircraft, ywing!.ScaleClass);
        Assert.StartsWith("Aerospace/Bombers/", ywing.RelativeModelPath);
        Assert.Equal("Imported", ywing.Status);
        Assert.False(ywing.Metadata.IsModernized);
        Assert.Equal("LDraw", ywing.Metadata.SourceFormat);
        Assert.Equal(1.0, ywing.RealMetersPerCadUnit, 3);
        Assert.Equal(1.0, reg.GetRelativeScaleFactor("y_wing", "f16_piranha"), 3);
        Assert.Equal(16.0, ywing.CanonicalLengthMeters, 1);

        string ywingPath = reg.ResolveAbsoluteModelPath("y_wing", modelsDir);
        Assert.True(File.Exists(ywingPath), $"Missing Star Wars bomber model: {ywingPath}");
        var ywingDoc = TdcadParser.Parse(File.ReadAllText(ywingPath), ywingPath);
        Assert.Empty(ywingDoc.Diagnostics);

        var tie = reg.GetById("tie_advanced");
        Assert.NotNull(tie);
        Assert.Equal(ModelScaleClass.MinifigAircraft, tie!.ScaleClass);
        Assert.StartsWith("Aerospace/Fighters/", tie.RelativeModelPath);
        Assert.Equal("Imported", tie.Status);
        Assert.False(tie.Metadata.IsModernized);
        Assert.Equal("LDraw", tie.Metadata.SourceFormat);
        Assert.Equal(1.0, tie.RealMetersPerCadUnit, 3);
        Assert.Equal(1.0, reg.GetRelativeScaleFactor("tie_advanced", "f16_piranha"), 3);
        Assert.Equal(9.2, tie.CanonicalLengthMeters, 1);

        string tiePath = reg.ResolveAbsoluteModelPath("tie_advanced", modelsDir);
        Assert.True(File.Exists(tiePath), $"Missing Star Wars TIE model: {tiePath}");
        var tieDoc = TdcadParser.Parse(File.ReadAllText(tiePath), tiePath);
        Assert.Empty(tieDoc.Diagnostics);

        foreach (var (id, prefix, expectedLen) in new[]
        {
            ("droid_fighter", "Aerospace/Fighters/", 3.5),
            ("n1_naboo_fighter", "Aerospace/Fighters/", 11.0),
            ("millennium_falcon", "Aerospace/Transports/", 34.75)
        })
        {
            var e = reg.GetById(id);
            Assert.NotNull(e);
            Assert.Equal(ModelScaleClass.MinifigAircraft, e!.ScaleClass);
            Assert.StartsWith(prefix, e.RelativeModelPath);
            Assert.Equal("Imported", e.Status);
            Assert.False(e.Metadata.IsModernized);
            Assert.Equal("LDraw", e.Metadata.SourceFormat);
            Assert.Equal(1.0, e.RealMetersPerCadUnit, 3);
            Assert.Equal(1.0, reg.GetRelativeScaleFactor(id, "f16_piranha"), 3);
            Assert.Equal(expectedLen, e.CanonicalLengthMeters, 1);

            string p = reg.ResolveAbsoluteModelPath(id, modelsDir);
            Assert.True(File.Exists(p), $"Missing Star Wars aerospace model {id}: {p}");
            var d = TdcadParser.Parse(File.ReadAllText(p), p);
            Assert.Empty(d.Diagnostics);
        }
    }

    [Fact]
    public void WorkspaceModelRegistryJson_ValidatesTribuneHoche()
    {
        string? root = FindWorkspaceRoot();
        if (root is null) return;

        string modelsDir = Path.Combine(root, "Models");
        string regPath = Path.Combine(modelsDir, ModelRegistry.DefaultFileName);
        var reg = ModelRegistry.LoadFromFile(regPath);
        Assert.Equal(2, reg.SchemaVersion);
        Assert.Equal(777, reg.Models.Count);

        var entry = reg.GetById("tribune_hoche");
        Assert.NotNull(entry);
        Assert.Equal(ModelScaleClass.RealWorldMeters, entry!.ScaleClass);
        Assert.Equal("Characters/Tribune Hoche/TribuneHoche.tdcad", entry.RelativeModelPath);
        Assert.True(entry.Metadata.HasCustomTextures);
        Assert.Equal("WavefrontOBJ", entry.Metadata.SourceFormat);
        Assert.InRange(entry.CadDimensions.HeightY, 1.80, 1.90);

        string absPath = reg.ResolveAbsoluteModelPath("tribune_hoche", modelsDir);
        Assert.True(File.Exists(absPath), $"Missing character model: {absPath}");
        var doc = TdcadParser.Parse(File.ReadAllText(absPath), absPath);
        Assert.Empty(doc.Diagnostics);

        var scene = SceneBuilder.Build(doc);
        Assert.True(scene.Triangles.Count > 5_000, $"Expected sculpted character mesh > 5k tris, got {scene.Triangles.Count}");
        Assert.True(scene.Materials.ContainsKey("hoche_skin"));
        Assert.True(scene.Materials.ContainsKey("hoche_hair"));
        Assert.True(scene.Materials.ContainsKey("hoche_torso"));
        Assert.True(scene.Materials.ContainsKey("hoche_face_eyes"));
        Assert.True(scene.Materials.ContainsKey("hoche_face_nose"));
        Assert.True(scene.Materials.ContainsKey("hoche_face_mouth"));

        string texDir = Path.Combine(Path.GetDirectoryName(absPath)!, "textures");
        foreach (string texName in new[]
        {
            "torso_undergarments.png",
            "face_eyes_scowl.png",
            "face_eyes_neutral.png",
            "face_eyes_surprised.png",
            "face_nose_default.png",
            "face_mouth_frown.png",
            "face_mouth_neutral.png",
            "face_mouth_shouting.png"
        })
        {
            Assert.True(File.Exists(Path.Combine(texDir, texName)), $"Missing character texture: {texName}");
        }
    }

    [Fact]
    public void WorkspaceModelRegistryJson_ValidatesBrickCommanderMechsAndWeightClasses()
    {
        string? root = FindWorkspaceRoot();
        if (root is null) return;

        string modelsDir = Path.Combine(root, "Models");
        string regPath = Path.Combine(modelsDir, ModelRegistry.DefaultFileName);
        var reg = ModelRegistry.LoadFromFile(regPath);
        Assert.Equal(777, reg.Models.Count);
        Assert.Equal(ModelRegistry.CreateBuiltInDefault().Models.Count, reg.Models.Count);

        string[] validWeightClasses = ["Light", "Medium", "Heavy", "Assault"];
        var mechEntries = reg.Models.Where(m => m.RelativeModelPath.StartsWith("Mechs/", StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.Equal(314, mechEntries.Count); // 15 existing + 299 BrickCommander Mechs

        foreach (var entry in mechEntries)
        {
            string[] parts = entry.RelativeModelPath.Split('/');
            Assert.True(parts.Length >= 4, $"Expected Mechs/<WeightClass>/<Model>/<File>.tdcad, got {entry.RelativeModelPath}");
            string folderWc = parts[1];
            Assert.Contains(folderWc, validWeightClasses);
            Assert.Equal(folderWc, entry.Metadata.WeightClass);

            if (!entry.Id.StartsWith("sw_", StringComparison.OrdinalIgnoreCase))
            {
                Assert.NotNull(entry.Metadata.MassTons);
                double tons = entry.Metadata.MassTons!.Value;
                Assert.True(tons > 0);
                string expectedWc = tons <= 35 ? "Light" : tons <= 55 ? "Medium" : tons <= 75 ? "Heavy" : "Assault";
                Assert.Equal(expectedWc, folderWc);
            }
        }

        var bcEntries = reg.Models.Where(m => m.Id.StartsWith("bc_", StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.Equal(300, bcEntries.Count);

        foreach (var entry in bcEntries)
        {
            Assert.True(entry.CadDimensions.WidthX > 0.01 && entry.CadDimensions.HeightY > 0.01 && entry.CadDimensions.LengthZ > 0.01,
                $"Degenerate dimensions for {entry.Id}");
            string absPath = reg.ResolveAbsoluteModelPath(entry.Id, modelsDir);
            Assert.True(File.Exists(absPath), $"Missing BrickCommander model {entry.Id}: {absPath}");
            string dir = Path.GetDirectoryName(absPath)!;
            var doc = TdcadParser.Parse(File.ReadAllText(absPath), absPath);
            Assert.Empty(doc.Diagnostics);
            foreach (var r in doc.Lines.Select(l => l.Element).OfType<Tdcad.Core.Document.RefElement>().Where(r => !r.IsInlineSubmodel))
            {
                string refPath = Path.Combine(dir, r.Target);
                Assert.True(File.Exists(refPath), $"Missing REF target '{r.Target}' in {entry.Id}");
            }
        }

        var kanazuchi = reg.GetById("bc_kanazuchi_battle_armor");
        Assert.NotNull(kanazuchi);
        Assert.Equal("Characters/Kanazuchi Battle Armor/Kanazuchi.tdcad", kanazuchi!.RelativeModelPath);
        Assert.Equal(2.0, kanazuchi.Metadata.MassTons);
    }

    private static string? FindWorkspaceRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && dir is not null; i++)
        {
            if (File.Exists(Path.Combine(dir.FullName, "tdcad.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }
        return null;
    }
}
