# Garry's Mod / Source Engine Character Import Guide

TDCAD supports native high-detail smooth-shaded character and prop meshes via the `MESH` command and includes a pure-C# Source Engine importer (`Tdcad.Core.Interop.SourceEngine`) with zero external dependencies.

---

## 1. Where Garry's Mod & Steam Workshop Models Live

- **Base Garry's Mod & Half-Life 2 VPKs**:
  - `C:\Program Files (x86)\Steam\steamapps\common\GarrysMod\garrysmod\garrysmod_dir.vpk`
  - `C:\Program Files (x86)\Steam\steamapps\common\GarrysMod\garrysmod\fallbacks_dir.vpk`
  - `C:\Program Files (x86)\Steam\steamapps\common\GarrysMod\sourceengine\hl2_misc_dir.vpk` (models, VMTs)
  - `C:\Program Files (x86)\Steam\steamapps\common\GarrysMod\sourceengine\hl2_textures_dir.vpk` (VTFs)
- **Steam Workshop Addons**:
  - `C:\Program Files (x86)\Steam\steamapps\workshop\content\4000\<workshop_id>\`
  - Newer addons ship as uncompressed `.gma` archives; older addons ship as LZMA-compressed `*_legacy.bin` packages. TDCAD reads `.vpk`, `.gma`, `_legacy.bin`, and unpacked folders natively.

---

## 2. Discovering Available Models (`source-scan`)

Build `Tdcad.LDrawCli` once (or run via `dotnet run --project src/Tdcad.LDrawCli -- ...`):

```powershell
dotnet build src\Tdcad.LDrawCli\Tdcad.LDrawCli.csproj
$cli = "src\Tdcad.LDrawCli\bin\Debug\net10.0\Tdcad.LDrawCli.exe"

# Search across base VPKs and all 88+ Workshop folders:
& $cli source-scan --filter "marine" --max 25
& $cli source-scan --filter "citizen" --max 25
```

Custom Steam paths can be supplied with `--gmod <path>` and `--workshop <path>`.

---

## 3. Importing a Model (CLI & TDCAD GUI)

### Option A — Command Line (`source-import`)

```powershell
# 1. Base HL2 / GMod VPK model:
& $cli source-import `
  --model "models/humans/group03/male_07.mdl" `
  --out "models\Characters\Citizen Rebel Male" `
  --name "CitizenRebelMale"

# 2. Workshop .gma addon model:
& $cli source-import `
  --model "models/player/rda/rda_flight_pilot.mdl" `
  --archive "C:\Program Files (x86)\Steam\steamapps\workshop\content\4000\3843070079\gmpublisher.gma" `
  --out "models\Characters\RDA Flight Pilot" `
  --name "RDAFlightPilot"

# 3. Workshop model depending on a shared texture/head pack (--mount can be repeated):
& $cli source-import `
  --model "models/valk/halo4/unsc/characters/fleetofficer/fleet_male_01.mdl" `
  --archive "C:\Program Files (x86)\Steam\steamapps\workshop\content\4000\3017276625\temp.gma" `
  --mount "C:\Program Files (x86)\Steam\steamapps\workshop\content\4000\2956202041\temp.gma" `
  --out "models\Characters\UNSC Fleet Officer" `
  --name "UNSCFleetOfficer"

# 4. Legacy LZMA-compressed Workshop addon (*_legacy.bin):
& $cli source-import `
  --model "models/npc/marine.mdl" `
  --archive "C:\Program Files (x86)\Steam\steamapps\workshop\content\4000\1104005219\851597095577612396_legacy.bin" `
  --out "models\Characters\Lambda Marine" `
  --name "LambdaMarine"
```

Useful flags:
- `--skin <index>`: Selects alternate Source skin family (for example, navy vs olive uniforms).
- `--bodygroups "Hat=1,Glasses=1"`: Chooses submodels per bodygroup (defaults to `0` for each bodygroup; some hats/helmets default to empty submodel `0`).
- `--yaw <deg>`: Optional facing rotation around `+Y` (default aligns Source `-Y` forward to TDCAD `+Z` forward).
- `--scale <metersPerUnit>`: Default `0.0254` (1 Source inch = 0.0254 m), placing human characters directly at 1:1 meters (~1.84 m tall), matching all `MinifigAircraft`, `Vehicles`, `Mechs`, and `Buildings` assets.
- `--no-normals`: Skips exporting `*_normal.png` bump textures.

### Option B — TDCAD Desktop App GUI

1. Open **File → Import Source Engine / GMod Model (.mdl / .gma / .vpk)...**
2. Click **Browse Archive...** to pick any `.gma`, `_legacy.bin`, or `.vpk` file (or keep the default `hl2_misc_dir.vpk`).
3. Use **Filter Models** to pick the `.mdl`, verify Character Name and Output Directory (under `models/Characters/`), and click **OK**.
4. TDCAD converts the model, loads `<Name>.tdcad` into the editor/viewport, and frames the character.

You can also insert any existing `.obj` mesh into another TDCAD scene via **Insert → External Mesh File (.obj) (MESH)...**:

```tdcad
MESH "RDAFlightPilot.obj" POS 0 0 0 ROT 0 0 0 SCALE 1 1 1
```

---

## 3B. Folder Routing Guidelines (Where to Put Imported Models)

Route imported Source Engine models by category under `models\`:

| Model Category | Output Folder | Examples |
|---|---|---|
| Human NPCs & Battle Armor | `models\Characters\<Name>\` | Citizen Rebel, RDA Pilot/Marine/Scientist, UNSC Officer/Trooper, Mobile Infantry, Guardsman, SC2 Marine, Clan Elemental |
| Alien Bio-Forms (Zerg) | `models\Aliens\Zerg\<Name>\` | Zergling, Baneling, Roach, Hydralisk, Mutalisk, Ultralisk |
| Alien Bio-Forms (Tyranids) | `models\Aliens\Tyranids\<Name>\` | Hormagaunt, Termagant, Tyranid Warrior, Lictor, Carnifex, Hive Tyrant, Zoanthrope, Genestealer |
| BattleMechs & Walkers | `models\Mechs\<Name>\` | Dire Wolf, Ebon Jaguar, Mad Dog, Summoner, Stormcrow, Timber Wolf, Atlas MWO, Awesome, Catapult, Dragon, Raven |
| Ground Armor & Vehicles | `models\Vehicles\<Name>\` | Demolisher, Patton Tank, Rommel Tank, Hetzer, LRM Carrier, J. Edgar Hover Tank |
| Aerospace & Aircraft | `models\Aircraft\<Name>\` | Jagatai, Kirghiz |

Always give each new mesh its own descriptive folder (e.g. `models\Mechs\Atlas MWO\`) so it never collides with existing LEGO/LDraw modernized models (such as `models\Mechs\Atlas\`).

---

## 4. Generated Folder Layout

Each imported character folder (`models\Characters\<CharacterName>\`) contains:

| File | Purpose |
|---|---|
| `<Name>.tdcad` | Human-readable TDCAD wrapper with `MAT` declarations (`TEXTURE "textures/..."`), `LAYER character_mesh`, and `MESH "<Name>.obj"` |
| `<Name>.obj` + `<Name>.mtl` | Smooth-shaded triangle mesh (`v`, `vt`, `vn`, grouped by bodygroup & material) in TDCAD 1:1 meters (`+Y` up, `+Z` forward, feet at `Y = 0`) |
| `textures/*.png` | Extracted diffuse RGBA PNGs (opaque alpha enforced unless `.vmt` uses `$translucent` or `$alphatest`, with `eyes` iris composited) plus `*_normal.png` bump maps |
| `<Name>.rig.json` | Future skeletal rigging & animation manifest (bone hierarchy, bind matrices, per-vertex skin weights, bodygroups, skins, sequences) |

---

## 5. Retexturing & Creating Uniform/Color Variants

Because materials and UVs live in clean `.tdcad` + PNG files:

- **Live Texture Editing**: Open any `textures/<mat>.png` in an image editor (Photoshop, GIMP, Krita, Paint.NET) and save over it. TDCAD's texture manager checks file timestamps automatically and hot-reloads in the viewport.
- **Non-Destructive Material Variants**: Copy `<Name>.tdcad` to `<Name>_Camo.tdcad` (pointing at the same `<Name>.obj`) and change the `MAT <name> TEXTURE "textures/..."` lines to reference new PNGs (or edit `ROUGH`, `METAL`, `EMISSIVE`, `COLOR`):

```tdcad
MAT pilot_00 COLOR #FFFFFF ROUGH 0.55 METAL 0.04 TEXTURE "textures/pilot_00_desert.png"
MESH "RDAFlightPilot.obj" POS 0 0 0 LAYER character_mesh
```

- **Re-importing an Alternate Skin Family**: Run `source-import --skin 1` (or `2`, `3`, ...) into a variant folder or examine `skinCount` in `<Name>.rig.json`.

---

## 6. Future Rigging & Animation Support (`*.rig.json`)

Every import writes `<Name>.rig.json` aligned **1-to-1** with the vertices (`v` lines `1..N`) in `<Name>.obj`:

- `bones[]`: Full skeleton hierarchy (`index`, `name`, `parentIndex`, `flags`, `localPosMeters`, `localQuatXyzw`, `worldBindPosMeters`, `worldBindMatrixRowMajor16`). Standard ValveBiped names (`ValveBiped.Bip01_Pelvis`, `Spine1`, `Head1`, `L_Thigh`, `L_Calf`, `L_Foot`, `L_UpperArm`, `L_Forearm`, `L_Hand`, etc.) match across HL2 and Workshop NPCs.
- `vertexSkinning`: `vertexCount`, `bonesPerVertex` (`3`), `boneIndices` (length `3 * N`), and `boneWeights` (length `3 * N`) matching `<Name>.obj` vertex order cleanly for Linear Blend Skinning (LBS) or Dual-Quaternion Skinning without needing to re-import from `.mdl`.
- `bodygroups[]` & `sequences[]`: Available submodel slots and animation sequence catalog extracted from StudioMDL headers.

---

## 7. Registering New Characters in `ModelRegistry`

After importing a new character, add its entry to `src\Tdcad.Core\FilmStudio\ModelRegistry.cs` (`ScaleClass = ModelScaleClass.RealWorldMeters`, `CadImportScale = 1.0`, measured `CadDimensions` in meters, `CanonicalLengthMeters = CadDimensions.LengthZ`) and run:

```powershell
dotnet run --project src\Tdcad.LDrawCli -- registry init --models-dir models
```

---

## 8. Troubleshooting

- **`Missing Materials` warning on import**: Many Workshop packs share heads, uniforms, or weapons from another Workshop dependency addon (such as `[UMP] Shared` packs). Use `source-scan --filter "<missing_folder_keyword>"` to locate the dependency `.gma`, then re-run `source-import` with `--mount "<dependency.gma>"`.
- **Optional helmet/gear missing**: Check `bodygroups` in `<Name>.rig.json` and pass `--bodygroups "<GroupName>=1"` if submodel `0` is blank.
- **VTF/VMT quirks**: Source diffuse alpha often carries phong/specularity masks rather than transparency, so TDCAD strips alpha to opaque unless `.vmt` specifies `$translucent 1` or `$alphatest 1`. `EyeRefract` (`$iris`) and `eyes` (`$basetexture` + `$iris`) shaders are both supported automatically.
