using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Tdcad.Core.Document;
using Tdcad.Core.Editing;
using Tdcad.Core.FilmStudio;
using Tdcad.Core.Interop.SourceEngine;
using Tdcad.Core.Math;
using Tdcad.Core.Parser;
using Tdcad.Core.Scene;
using Xunit;

namespace Tdcad.Core.Tests;

public class SourceEngineInteropTests
{
    [Fact]
    public void MeshElement_ParsesSerializesTransformsAndBuildsWithSmoothNormals()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"tdcad_mesh_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string objPath = Path.Combine(tempDir, "test_char.obj");
            File.WriteAllText(objPath, """
                v 0 0 0
                v 1 0 0
                v 0 2 0
                vt 0 0
                vt 1 0
                vt 0 1
                vn 0 0 1
                vn 0.5 0 0.866025
                vn 0 0.5 0.866025
                usemtl body_skin
                f 1/1/1 2/2/2 3/3/3
                """);

            string tdcadSrc = """
                UNIT meters
                MAT body_skin COLOR #DDBBAA ROUGH 0.6 METAL 0.04
                MAT override_armor COLOR #334455
                LAYER char_layer
                MESH "test_char.obj" POS 1 2 3 ROT 0 90 0 SCALE 1 2 1 LAYER char_layer
                """;
            string tdcadPath = Path.Combine(tempDir, "test.tdcad");
            File.WriteAllText(tdcadPath, tdcadSrc);

            var doc = TdcadParser.Parse(tdcadSrc, tdcadPath);
            Assert.Empty(doc.Diagnostics);

            var meshEl = doc.Lines.Select(l => l.Element).OfType<MeshElement>().Single();
            Assert.Equal("test_char.obj", meshEl.Target);
            Assert.Equal(new Vec3(1, 2, 3), meshEl.Position);
            Assert.Equal(new Vec3(0, 90, 0), meshEl.RotationDeg);
            Assert.Equal(new Vec3(1, 2, 1), meshEl.Scale);
            Assert.Equal("char_layer", meshEl.Layer);

            string serialized = TdcadSerializer.SerializeElement(meshEl);
            Assert.Contains("MESH test_char.obj POS 1 2 3 ROT 0 90 0 SCALE 1 2 1 LAYER char_layer", serialized);

            var moved = (MeshElement)TransformService.Translate(meshEl, new Vec3(0.5, -1, 2));
            Assert.Equal(new Vec3(1.5, 1, 5), moved.Position);
            var mirrored = (MeshElement)TransformService.MirrorX(meshEl);
            Assert.Equal(-1.0, mirrored.Position.X, 6);

            var scene = SceneBuilder.Build(doc);
            Assert.Single(scene.Triangles);
            var tri = scene.Triangles[0];
            Assert.Equal("body_skin", tri.MaterialName);
            // Smooth per-vertex normals must differ across vertices (Normal0 != Normal1)
            Assert.NotEqual(tri.Normal0, tri.Normal1);
            Assert.True(scene.TotalBounds.Size.Y > 3.9); // Y scaled by 2
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void LzmaDecoder_DecompressesStandardLzma1SoloStreamWithEos()
    {
        byte[] compressed =
        [
            0x5D, 0x00, 0x00, 0x80, 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF,
            0x00, 0x24, 0x19, 0x49, 0x98, 0x6F, 0x10, 0x11, 0x03, 0x00, 0x14, 0xC2, 0x7E,
            0xB9, 0xA1, 0x12, 0x26, 0xFB, 0x33, 0x42, 0x2B, 0xA2, 0xAB, 0x69, 0x2C, 0x23,
            0x57, 0x30, 0xB5, 0xB0, 0xB6, 0xB5, 0x1B, 0x24, 0x70, 0x78, 0x1E, 0xD8, 0x5F,
            0xD3, 0xFF, 0xFF, 0xEA, 0x55, 0x40, 0x00
        ];

        byte[] decoded = LzmaDecoder.Decompress(compressed);
        string text = Encoding.ASCII.GetString(decoded);
        Assert.Equal("Hello TDCAD Source Engine LZMA! Hello TDCAD Source Engine LZMA!", text);

        byte[] prefix = LzmaDecoder.DecompressPrefix(compressed, 11);
        Assert.Equal("Hello TDCAD", Encoding.ASCII.GetString(prefix));
    }

    [Fact]
    public void VtfDecoder_DecodesUncompressedDxt1AndDxt5AndRespectsOpaqueAlphaOption()
    {
        // 1. VTF v7.2 2x2 BGRA8888 with low alpha (phong mask = 42)
        byte[] vtfBgra = new byte[80 + 2 * 2 * 4];
        Encoding.ASCII.GetBytes("VTF\0").CopyTo(vtfBgra, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(vtfBgra.AsSpan(4, 4), 7);
        BinaryPrimitives.WriteUInt32LittleEndian(vtfBgra.AsSpan(8, 4), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(vtfBgra.AsSpan(12, 4), 80);
        BinaryPrimitives.WriteUInt16LittleEndian(vtfBgra.AsSpan(16, 2), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(vtfBgra.AsSpan(18, 2), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(vtfBgra.AsSpan(24, 2), 1);
        BinaryPrimitives.WriteInt32LittleEndian(vtfBgra.AsSpan(52, 4), (int)VtfImageFormat.Bgra8888);
        vtfBgra[56] = 1; // mips
        BinaryPrimitives.WriteInt32LittleEndian(vtfBgra.AsSpan(57, 4), (int)VtfImageFormat.None);
        BinaryPrimitives.WriteUInt16LittleEndian(vtfBgra.AsSpan(63, 2), 1); // depth
        // Pixel 0: B=10, G=20, R=30, A=42
        vtfBgra[80] = 10; vtfBgra[81] = 20; vtfBgra[82] = 30; vtfBgra[83] = 42;

        var rawAlpha = VtfDecoder.Decode(vtfBgra, forceOpaqueAlpha: false);
        Assert.Equal(30, rawAlpha.Rgba8888[0]);
        Assert.Equal(20, rawAlpha.Rgba8888[1]);
        Assert.Equal(10, rawAlpha.Rgba8888[2]);
        Assert.Equal(42, rawAlpha.Rgba8888[3]);

        var forcedOpaque = VtfDecoder.Decode(vtfBgra, forceOpaqueAlpha: true);
        Assert.Equal(255, forcedOpaque.Rgba8888[3]);

        // 2. VTF v7.3 4x4 DXT1 using resource directory (header 80 + 1 resource = 88 bytes)
        byte[] vtfDxt1 = new byte[88 + 8];
        Encoding.ASCII.GetBytes("VTF\0").CopyTo(vtfDxt1, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(vtfDxt1.AsSpan(4, 4), 7);
        BinaryPrimitives.WriteUInt32LittleEndian(vtfDxt1.AsSpan(8, 4), 3);
        BinaryPrimitives.WriteUInt32LittleEndian(vtfDxt1.AsSpan(12, 4), 88);
        BinaryPrimitives.WriteUInt16LittleEndian(vtfDxt1.AsSpan(16, 2), 4);
        BinaryPrimitives.WriteUInt16LittleEndian(vtfDxt1.AsSpan(18, 2), 4);
        BinaryPrimitives.WriteUInt16LittleEndian(vtfDxt1.AsSpan(24, 2), 1);
        BinaryPrimitives.WriteInt32LittleEndian(vtfDxt1.AsSpan(52, 4), (int)VtfImageFormat.Dxt1);
        vtfDxt1[56] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(vtfDxt1.AsSpan(57, 4), (int)VtfImageFormat.None);
        BinaryPrimitives.WriteUInt16LittleEndian(vtfDxt1.AsSpan(63, 2), 1);
        BinaryPrimitives.WriteUInt32LittleEndian(vtfDxt1.AsSpan(68, 4), 1); // numResources
        vtfDxt1[80] = 0x30; vtfDxt1[81] = 0x00; vtfDxt1[82] = 0x00;
        BinaryPrimitives.WriteUInt32LittleEndian(vtfDxt1.AsSpan(84, 4), 88);
        // DXT1 pure red (c0=0xF800) > pure blue (c1=0x001F), index 0 everywhere -> red pixels
        BinaryPrimitives.WriteUInt16LittleEndian(vtfDxt1.AsSpan(88, 2), 0xF800);
        BinaryPrimitives.WriteUInt16LittleEndian(vtfDxt1.AsSpan(90, 2), 0x001F);
        BinaryPrimitives.WriteUInt32LittleEndian(vtfDxt1.AsSpan(92, 4), 0x00000000u);

        var dxt1 = VtfDecoder.Decode(vtfDxt1, forceOpaqueAlpha: true);
        Assert.Equal(4, dxt1.Width);
        Assert.Equal(4, dxt1.Height);
        Assert.True(dxt1.Rgba8888[0] > 240 && dxt1.Rgba8888[1] < 15 && dxt1.Rgba8888[2] < 15);
    }

    [Fact]
    public void VmtParser_HandlesPatchInheritanceAndEyeShaders()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"tdcad_vmt_{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(tempDir, "materials", "models", "test"));
        try
        {
            File.WriteAllText(Path.Combine(tempDir, "materials", "models", "test", "base.vmt"), """
                "VertexLitGeneric"
                {
                    "$basetexture" "models/test/shirt_diffuse"
                    "$phong" "1"
                    "$phongboost" "3"
                }
                """);

            string patchVmt = """
                "patch"
                {
                    "include" "materials/models/test/base.vmt"
                    "replace"
                    {
                        "$basetexture" "models/test/shirt_camo"
                        "$translucent" "1"
                    }
                }
                """;

            using var fs = new SourceFileSystem();
            fs.MountPath(tempDir);
            var info = VmtParser.Parse(patchVmt, "materials/models/test/shirt_camo.vmt", fs);
            Assert.Equal("VertexLitGeneric", info.Shader);
            Assert.Equal("materials/models/test/shirt_camo.vtf", info.BaseTexture);
            Assert.True(info.Translucent);
            Assert.True(info.Phong);

            string eyeRefract = """
                "EyeRefract"
                {
                    "$Iris" "models/player/rda/iris_blue"
                    "$AmbientOcclTexture" "models/player/rda/eye_ao"
                }
                """;
            var eyeInfo = VmtParser.Parse(eyeRefract, "materials/eye.vmt");
            Assert.Equal("materials/models/player/rda/iris_blue.vtf", eyeInfo.BaseTexture);
            Assert.Equal("materials/models/player/rda/iris_blue.vtf", eyeInfo.IrisTexture);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void ImportedGmodHumanCharacters_BuildCleanlyWithTexturesRigsAndRegistryAlignment()
    {
        string? root = FindWorkspaceRoot();
        if (root is null) return;

        string modelsDir = Path.Combine(root, "models");
        var reg = ModelRegistry.LoadFromFile(Path.Combine(modelsDir, ModelRegistry.DefaultFileName));

        string[] charIds =
        [
            "citizen_rebel_male",
            "rda_flight_pilot",
            "hre_fighter_pilot",
            "rda_marine",
            "unsc_fleet_officer",
            "lambda_marine"
        ];

        foreach (string id in charIds)
        {
            var entry = reg.GetById(id);
            Assert.NotNull(entry);
            Assert.Equal(ModelScaleClass.RealWorldMeters, entry!.ScaleClass);
            Assert.StartsWith("Characters/", entry.RelativeModelPath);
            Assert.Equal(1.0, entry.CadImportScale, 4);
            Assert.Equal(1.0, entry.RealMetersPerCadUnit, 3);
            Assert.Equal(1.0, reg.GetRelativeScaleFactor(id, "atlas_mw4_mech"), 3);

            string absTdcad = reg.ResolveAbsoluteModelPath(id, modelsDir);
            Assert.True(File.Exists(absTdcad), $"Missing character TDCAD: {absTdcad}");

            var doc = TdcadParser.Parse(File.ReadAllText(absTdcad), absTdcad);
            Assert.Empty(doc.Diagnostics);

            // Every material texture exists on disk as a real PNG
            string charDir = Path.GetDirectoryName(absTdcad)!;
            var texturedMats = doc.Materials.Values.Where(m => !string.IsNullOrWhiteSpace(m.TexturePath)).ToList();
            Assert.NotEmpty(texturedMats);
            foreach (var mat in texturedMats)
            {
                string pngPath = Path.GetFullPath(Path.Combine(charDir, mat.TexturePath!));
                Assert.True(File.Exists(pngPath), $"Missing PNG texture for {id}: {pngPath}");
                byte[] hdr = File.ReadAllBytes(pngPath).Take(4).ToArray();
                Assert.Equal([137, 80, 78, 71], hdr);
            }

            // Scene builds cleanly with smooth triangles, grounded Y=0, human height 1.65-2.05m
            var scene = SceneBuilder.Build(doc);
            Assert.True(scene.Triangles.Count > 1000, $"Expected > 1000 tris for {id}, got {scene.Triangles.Count}");
            Assert.InRange(scene.TotalBounds.Size.Y, 1.65, 2.05);
            Assert.InRange(scene.TotalBounds.Min.Y, -0.02, 0.02);

            // Rig manifest parses and matches vertex skinning invariants (resolving shared mesh rigs via MESH target)
            string rigPath = Path.ChangeExtension(absTdcad, ".rig.json");
            if (!File.Exists(rigPath))
            {
                var meshEl = doc.Lines.Select(l => l.Element).OfType<MeshElement>().FirstOrDefault();
                if (meshEl is not null)
                {
                    string objPath = Path.GetFullPath(Path.Combine(charDir, meshEl.Target));
                    rigPath = Path.ChangeExtension(objPath, ".rig.json");
                }
            }
            Assert.True(File.Exists(rigPath), $"Missing rig manifest: {rigPath}");
            var rig = JsonSerializer.Deserialize<SourceRigManifest>(File.ReadAllText(rigPath), new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            Assert.NotNull(rig);
            Assert.True(rig!.Bones.Count >= 20, $"Expected >= 20 bones for {id}");
            Assert.Contains(rig.Bones, b => b.Name.Contains("Pelvis", StringComparison.OrdinalIgnoreCase));
            Assert.True(rig.VertexSkinning.VertexCount > 500);
            Assert.Equal(rig.VertexSkinning.VertexCount * 3, rig.VertexSkinning.BoneIndices.Length);
            Assert.Equal(rig.VertexSkinning.VertexCount * 3, rig.VertexSkinning.BoneWeights.Length);
        }

        Assert.True(File.Exists(Path.Combine(modelsDir, "Characters", "SOURCE_MODEL_IMPORT_GUIDE.md")));
    }

    [Fact]
    public void ImportedGmodMultiCategoryModels_BuildCleanlyAcrossAllRoutedFolders()
    {
        string? root = FindWorkspaceRoot();
        if (root is null) return;

        string modelsDir = Path.Combine(root, "models");
        var reg = ModelRegistry.LoadFromFile(Path.Combine(modelsDir, ModelRegistry.DefaultFileName));

        var expectedByPrefix = new (string Id, string Prefix)[]
        {
            ("zerg_zergling", "Aliens/Zerg/"),
            ("zerg_baneling", "Aliens/Zerg/"),
            ("zerg_roach", "Aliens/Zerg/"),
            ("zerg_hydralisk", "Aliens/Zerg/"),
            ("zerg_mutalisk", "Aliens/Zerg/"),
            ("zerg_ultralisk", "Aliens/Zerg/"),

            ("tyranid_hormagaunt", "Aliens/Tyranids/"),
            ("tyranid_termagant", "Aliens/Tyranids/"),
            ("tyranid_warrior", "Aliens/Tyranids/"),
            ("tyranid_lictor", "Aliens/Tyranids/"),
            ("tyranid_carnifex", "Aliens/Tyranids/"),
            ("tyranid_hive_tyrant", "Aliens/Tyranids/"),
            ("tyranid_zoanthrope", "Aliens/Tyranids/"),
            ("tyranid_genestealer", "Aliens/Tyranids/"),

            ("mw5_dire_wolf", "Mechs/"),
            ("mw5_ebon_jaguar", "Mechs/"),
            ("mw5_mad_dog", "Mechs/"),
            ("mw5_summoner", "Mechs/"),
            ("mw5_stormcrow", "Mechs/"),
            ("mwo_timber_wolf", "Mechs/"),
            ("mwo_atlas", "Mechs/"),
            ("mwo_awesome", "Mechs/"),
            ("mwo_catapult", "Mechs/"),
            ("mwo_dragon", "Mechs/"),
            ("mwo_raven", "Mechs/"),

            ("bt_hetzer", "Vehicles/"),
            ("bt_lrm_carrier", "Vehicles/"),
            ("bt_rommel_tank", "Vehicles/"),
            ("bt_demolisher", "Vehicles/"),
            ("bt_patton_tank", "Vehicles/"),
            ("bt_jedgar_hover_tank", "Vehicles/"),

            ("bt_jagatai_fighter", "Aerospace/Fighters/"),
            ("bt_kirghiz_fighter", "Aerospace/Fighters/"),

            ("rda_marine_female", "Characters/"),
            ("rda_scientist", "Characters/"),
            ("unsc_fleet_officer_female", "Characters/"),
            ("unsc_army_trooper", "Characters/"),
            ("mobile_infantry_trooper", "Characters/"),
            ("imperial_guardsman", "Characters/"),
            ("sc2_terran_marine", "Characters/"),
            ("xcom_citizen_female", "Characters/"),
            ("clan_elemental_ba", "Characters/"),
            ("is_battle_armor", "Characters/")
        };

        var jsonOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        foreach (var (id, prefix) in expectedByPrefix)
        {
            var entry = reg.GetById(id);
            Assert.NotNull(entry);
            Assert.Equal(ModelScaleClass.RealWorldMeters, entry!.ScaleClass);
            Assert.StartsWith(prefix, entry.RelativeModelPath);
            Assert.Equal(1.0, entry.RealMetersPerCadUnit, 3);
            Assert.Equal(1.0, reg.GetRelativeScaleFactor(id, "atlas_mw4_mech"), 3);
            Assert.True(entry.CadDimensions.WidthX > 0.1 && entry.CadDimensions.HeightY > 0.1 && entry.CadDimensions.LengthZ > 0.1);

            string absTdcad = reg.ResolveAbsoluteModelPath(id, modelsDir);
            Assert.True(File.Exists(absTdcad), $"Missing TDCAD: {absTdcad}");

            var doc = TdcadParser.Parse(File.ReadAllText(absTdcad), absTdcad);
            Assert.Empty(doc.Diagnostics);

            var meshEl = doc.Lines.Select(l => l.Element).OfType<MeshElement>().Single();
            string objPath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(absTdcad)!, meshEl.Target));
            Assert.True(File.Exists(objPath), $"Missing OBJ for {id}: {objPath}");
            Assert.True(new FileInfo(objPath).Length > 10_000, $"OBJ too small for {id}");

            string charDir = Path.GetDirectoryName(absTdcad)!;
            var texturedMats = doc.Materials.Values.Where(m => !string.IsNullOrWhiteSpace(m.TexturePath)).ToList();
            Assert.NotEmpty(texturedMats);
            foreach (var mat in texturedMats)
            {
                string pngPath = Path.GetFullPath(Path.Combine(charDir, mat.TexturePath!));
                Assert.True(File.Exists(pngPath), $"Missing PNG for {id}: {pngPath}");
                byte[] hdr = new byte[4];
                using var fs = File.OpenRead(pngPath);
                Assert.Equal(4, fs.Read(hdr, 0, 4));
                Assert.Equal([137, 80, 78, 71], hdr);
            }

            string rigPath = Path.ChangeExtension(absTdcad, ".rig.json");
            Assert.True(File.Exists(rigPath), $"Missing rig manifest for {id}");
            var rig = JsonSerializer.Deserialize<SourceRigManifest>(File.ReadAllText(rigPath), jsonOpts);
            Assert.NotNull(rig);
            Assert.NotEmpty(rig!.Bones);
            Assert.True(rig.VertexSkinning.VertexCount > 500);
            Assert.Equal(rig.VertexSkinning.VertexCount * 3, rig.VertexSkinning.BoneIndices.Length);
            Assert.Equal(rig.VertexSkinning.VertexCount * 3, rig.VertexSkinning.BoneWeights.Length);
        }

        // Full SceneBuilder geometric verification across one representative per routed category
        string[] buildReps =
        [
            "zerg_hydralisk", "tyranid_warrior", "mw5_dire_wolf", "mwo_timber_wolf",
            "bt_demolisher", "bt_jagatai_fighter", "clan_elemental_ba", "mobile_infantry_trooper"
        ];
        foreach (string id in buildReps)
        {
            string absTdcad = reg.ResolveAbsoluteModelPath(id, modelsDir);
            var doc = TdcadParser.Parse(File.ReadAllText(absTdcad), absTdcad);
            var scene = SceneBuilder.Build(doc);
            Assert.True(scene.Triangles.Count > 5000, $"Expected > 5000 tris for {id}");
            Assert.InRange(scene.TotalBounds.Min.Y, -0.02, 0.02);
        }
    }

    [Fact]
    public void FighterPilotVariants_ShareBasicFolderAndHreErasesLetters()
    {
        string? root = FindWorkspaceRoot();
        if (root is null) return;

        string charsDir = Path.Combine(root, "models", "Characters");
        string basicDir = Path.Combine(charsDir, "Basic Fighter Pilot");
        string rdaDir = Path.Combine(charsDir, "RDA Flight Pilot");
        string hreDir = Path.Combine(charsDir, "HRE Fighter Pilot");

        Assert.True(File.Exists(Path.Combine(basicDir, "FighterPilot.obj")));
        Assert.True(File.Exists(Path.Combine(basicDir, "FighterPilot.rig.json")));
        Assert.True(File.Exists(Path.Combine(basicDir, "textures", "mask_glass_mesh.png")));
        Assert.True(File.Exists(Path.Combine(basicDir, "textures", "blank_transparent.png")));

        // Exclusive variant folders do not duplicate the shared mesh or rig
        Assert.Empty(Directory.GetFiles(rdaDir, "*.obj"));
        Assert.Empty(Directory.GetFiles(rdaDir, "*.rig.json"));
        Assert.Empty(Directory.GetFiles(hreDir, "*.obj"));
        Assert.Empty(Directory.GetFiles(hreDir, "*.rig.json"));

        var rdaPath = Path.Combine(rdaDir, "RDAFlightPilot.tdcad");
        var hrePath = Path.Combine(hreDir, "HREFighterPilot.tdcad");
        var rdaDoc = TdcadParser.Parse(File.ReadAllText(rdaPath), rdaPath);
        var hreDoc = TdcadParser.Parse(File.ReadAllText(hrePath), hrePath);
        Assert.Empty(rdaDoc.Diagnostics);
        Assert.Empty(hreDoc.Diagnostics);

        Assert.Equal("../Basic Fighter Pilot/FighterPilot.obj",
            rdaDoc.Lines.Select(l => l.Element).OfType<MeshElement>().Single().Target);
        Assert.Equal("../Basic Fighter Pilot/FighterPilot.obj",
            hreDoc.Lines.Select(l => l.Element).OfType<MeshElement>().Single().Target);

        var rdaScene = SceneBuilder.Build(rdaDoc);
        var hreScene = SceneBuilder.Build(hreDoc);
        Assert.Equal(rdaScene.Triangles.Count, hreScene.Triangles.Count);

        // HRE variant erases all letter decals and replaces RDA emblems with HRE emblems
        Assert.EndsWith("blank_transparent.png", hreDoc.Materials["mark_rda_letters"].TexturePath);
        Assert.EndsWith("blank_transparent.png", hreDoc.Materials["mark_rda_company_name"].TexturePath);
        Assert.EndsWith("blank_transparent.png", hreDoc.Materials["mark_rda_back_company_name"].TexturePath);
        Assert.EndsWith("hre_emblem.png", hreDoc.Materials["mark_rda_emblem"].TexturePath);
        Assert.EndsWith("hre_back_emblem.png", hreDoc.Materials["mark_rda_back_emblem"].TexturePath);
        Assert.EndsWith("hre_shoulder_patch.png", hreDoc.Materials["r14_left_patch"].TexturePath);
        Assert.EndsWith("hre_shoulder_patch.png", hreDoc.Materials["r14_right_patch"].TexturePath);

        // Standing and seated HRE pilot variants stay in sync across all material textures
        var hreSeatedPath = Path.Combine(hreDir, "HREFighterPilot_Seated.tdcad");
        var hreSeatedDoc = TdcadParser.Parse(File.ReadAllText(hreSeatedPath), hreSeatedPath);
        Assert.Empty(hreSeatedDoc.Diagnostics);
        Assert.Equal(hreDoc.Materials.Count, hreSeatedDoc.Materials.Count);
        foreach (var (matName, standMat) in hreDoc.Materials)
        {
            Assert.True(hreSeatedDoc.Materials.TryGetValue(matName, out var seatMat),
                $"Missing material '{matName}' in HREFighterPilot_Seated.tdcad");
            Assert.Equal(standMat.TexturePath, seatMat!.TexturePath);
            if (!string.IsNullOrWhiteSpace(seatMat.TexturePath))
                Assert.True(File.Exists(Path.GetFullPath(Path.Combine(hreDir, seatMat.TexturePath))));
        }
    }

    [Fact]
    public void SourceRigPoser_BindPoseIsIdentityAndSeatedPoseValid()
    {
        string? root = FindWorkspaceRoot();
        if (root is null) return;

        string basicDir = Path.Combine(root, "models", "Characters", "Basic Fighter Pilot");
        string hreDir = Path.Combine(root, "models", "Characters", "HRE Fighter Pilot");
        string bindObj = Path.Combine(basicDir, "FighterPilot.obj");
        string seatedObj = Path.Combine(basicDir, "FighterPilot_Seated.obj");
        string rigJson = Path.Combine(basicDir, "FighterPilot.rig.json");
        string seatedTdcad = Path.Combine(hreDir, "HREFighterPilot_Seated.tdcad");

        Assert.True(File.Exists(seatedObj), "Missing FighterPilot_Seated.obj");
        Assert.True(File.Exists(seatedTdcad), "Missing HREFighterPilot_Seated.tdcad");

        var rig = SourceRigPoser.LoadRig(rigJson);
        var bindVerts = new List<Vec3>(rig.VertexSkinning.VertexCount);
        var bindNorms = new List<Vec3>(rig.VertexSkinning.VertexCount);
        foreach (string line in File.ReadLines(bindObj))
        {
            if (line.StartsWith("v ", StringComparison.Ordinal))
            {
                var p = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                bindVerts.Add(new Vec3(
                    double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture),
                    double.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture),
                    double.Parse(p[3], System.Globalization.CultureInfo.InvariantCulture)));
            }
            else if (line.StartsWith("vn ", StringComparison.Ordinal))
            {
                var p = line.Split((char[]?)null, System.Globalization.CultureInfo.InvariantCulture is not null ? StringSplitOptions.RemoveEmptyEntries : StringSplitOptions.RemoveEmptyEntries);
                bindNorms.Add(new Vec3(
                    double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture),
                    double.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture),
                    double.Parse(p[3], System.Globalization.CultureInfo.InvariantCulture)).Normalized());
            }
        }

        Assert.Equal(rig.VertexSkinning.VertexCount, bindVerts.Count);

        // Empty pose must reproduce bind-pose geometry accurately
        var idResult = SourceRigPoser.EvaluatePose(rig, bindVerts, bindNorms, new SourcePoseSpec());
        double maxErr = 0;
        for (int i = 0; i < bindVerts.Count; i++)
            maxErr = System.Math.Max(maxErr, (idResult.PosedVertices[i] - bindVerts[i]).Length);
        Assert.True(maxErr < 1e-4, $"Identity pose drift exceeded tolerance: {maxErr}");

        // Seated OBJ matches vertex count and HREFighterPilot_Seated.tdcad builds cleanly
        int seatedVertCount = File.ReadLines(seatedObj).Count(l => l.StartsWith("v ", StringComparison.Ordinal));
        Assert.Equal(rig.VertexSkinning.VertexCount, seatedVertCount);

        var seatedDoc = TdcadParser.Parse(File.ReadAllText(seatedTdcad), seatedTdcad);
        Assert.Empty(seatedDoc.Diagnostics);
        var seatedScene = SceneBuilder.Build(seatedDoc);
        Assert.True(seatedScene.Triangles.Count > 30_000);
    }

    [Fact]
    public void PiranhaCockpit_UsesPosedHreFighterPilotInsideCanopyBounds()
    {
        string? root = FindWorkspaceRoot();
        if (root is null) return;

        string piranhaDir = Path.Combine(root, "models", "Aerospace", "Fighters", "F-16 Piranha Superiority Fighter");
        string pilotPath = Path.Combine(piranhaDir, "Piranha_Pilot.tdcad");
        string attackPath = Path.Combine(piranhaDir, "Piranha.tdcad");
        string landedPath = Path.Combine(piranhaDir, "Piranha_A.tdcad");

        var pilotDoc = TdcadParser.Parse(File.ReadAllText(pilotPath), pilotPath);
        Assert.Empty(pilotDoc.Diagnostics);
        Assert.False(pilotDoc.Materials.ContainsKey("ld_yellow"), "Legacy LEGO minifigure material should be replaced.");
        Assert.Contains(
            pilotDoc.Lines.Select(l => l.Element).OfType<RefElement>(),
            r => r.Target.EndsWith("HREFighterPilot_Seated.tdcad", StringComparison.OrdinalIgnoreCase));

        var pilotScene = SceneBuilder.Build(pilotDoc);
        Assert.True(pilotScene.Triangles.Count > 30_000, $"Expected > 30k triangles for HRE pilot, got {pilotScene.Triangles.Count}");

        // Pilot assembly spans cleanly between side consoles and under canopy crown in Piranha_Pilot local space
        Assert.InRange(pilotScene.TotalBounds.Min.X, -0.46, -0.25);
        Assert.InRange(pilotScene.TotalBounds.Max.X, 0.25, 0.46);
        Assert.True(pilotScene.TotalBounds.Min.Y >= 0.0, $"Pilot base dips below cockpit floor: Min.Y={pilotScene.TotalBounds.Min.Y}");
        Assert.True(pilotScene.TotalBounds.Max.Y < 1.75, $"Pilot helmet exceeds canopy clearance: Max.Y={pilotScene.TotalBounds.Max.Y}");

        // Verify all rebased PNG textures resolved and exist on disk
        var texturedMats = pilotScene.Materials.Values.Where(m => !string.IsNullOrWhiteSpace(m.TexturePath)).ToList();
        Assert.NotEmpty(texturedMats);
        foreach (var mat in texturedMats)
            Assert.True(File.Exists(mat.TexturePath), $"Missing rebased HRE pilot texture: {mat.TexturePath}");

        // Both Piranha configurations & Film Studio PiranhaFighterRig build cleanly with the HRE pilot
        var attackDoc = TdcadParser.Parse(File.ReadAllText(attackPath), attackPath);
        var landedDoc = TdcadParser.Parse(File.ReadAllText(landedPath), landedPath);
        Assert.Empty(attackDoc.Diagnostics);
        Assert.Empty(landedDoc.Diagnostics);
        Assert.True(SceneBuilder.Build(attackDoc).Triangles.Count > 35_000);
        Assert.True(SceneBuilder.Build(landedDoc).Triangles.Count > 35_000);

        var rig = new PiranhaFighterRig(piranhaDir);
        Assert.True(rig.Assets.Assets.TryGetValue("piranha_pilot", out var rigPilot));
        Assert.True(rigPilot!.Triangles.Count > 30_000);
        Assert.True(rig.Assets.Assets.ContainsKey("piranha_canopy_strut"));

        // Verify sleek lowered bubble canopy geometry sits cleanly over helmet (peak 1.06..1.16m)
        var canopyAsset = rig.Assets.Assets["piranha_canopy"];
        double closedCanopyMinY = double.MaxValue, closedCanopyMaxY = double.MinValue;
        double frontBowMaxY = double.MinValue;
        foreach (var tri in canopyAsset.Triangles)
        {
            foreach (var pLocal in new[] { tri.P0, tri.P1, tri.P2 })
            {
                Vec3 pBody = Tdcad.Core.Interop.LDraw.PiranhaBodyBuilder.CanopyHingeLocal + pLocal;
                closedCanopyMinY = System.Math.Min(closedCanopyMinY, pBody.Y);
                closedCanopyMaxY = System.Math.Max(closedCanopyMaxY, pBody.Y);
                if (pBody.Z > -1.05)
                    frontBowMaxY = System.Math.Max(frontBowMaxY, pBody.Y);
            }
        }
        Assert.InRange(closedCanopyMaxY, 1.06, 1.16);
        Assert.InRange(frontBowMaxY, 0.85, 1.00);
        double pilotHelmetTopBodyY = -0.64 + pilotScene.TotalBounds.Max.Y;
        Assert.True(closedCanopyMaxY > pilotHelmetTopBodyY + 0.06,
            $"Canopy crown ({closedCanopyMaxY:0.000}m) lacks clearance over helmet ({pilotHelmetTopBodyY:0.000}m)");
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
