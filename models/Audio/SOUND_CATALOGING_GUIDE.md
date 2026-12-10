# TDCAD Film Studio Sound Cataloging & Integration Guide

Standard operating procedure (SOP) for auditing, standardizing, naming, documenting, wiring, and testing any new audio assets added to `Models/Audio/`.

---

## Stage 1 — Discovery, Header Inspection & Acoustic Profiling

Before moving or wiring any new `.wav` files, inspect every file's RIFF/WAVE header, duration, MD5 hash, and acoustic envelope using PowerShell so compressed codecs, duplicate clips, ramp-in intros, and tails are identified upfront:

```powershell
$files = Get-ChildItem "models\Audio" -File | Where-Object { $_.Extension -ieq ".wav" }
foreach ($f in $files) {
    $b = [IO.File]::ReadAllBytes($f.FullName)
    $fmt = [BitConverter]::ToUInt16($b, 20)
    $ch  = [BitConverter]::ToUInt16($b, 22)
    $sr  = [BitConverter]::ToInt32($b, 24)
    $bps = [BitConverter]::ToUInt16($b, 34)
    $pos = 12; $dataOff = 44; $dataLen = 0
    while ($pos + 8 -le $b.Length) {
        $cid = [Text.Encoding]::ASCII.GetString($b, $pos, 4)
        $csz = [BitConverter]::ToInt32($b, $pos + 4)
        if ($cid -eq "data") { $dataOff = $pos + 8; $dataLen = $csz; break }
        $pos += 8 + $csz + ($csz % 2)
    }
    $dur = if ($sr -gt 0 -and $ch -gt 0 -and $bps -gt 0 -and $fmt -eq 1) {
        $dataLen / ($sr * $ch * ($bps / 8.0))
    } else { 0 }
    # Compute peak, ZCR, and 4-quarter RMS envelope env=[q0/q1/q2/q3] for fmt=1 & bps=16
    $hash = (Get-FileHash $f.FullName -Algorithm MD5).Hash.Substring(0, 8)
    "{0,-32} fmt={1,2} ch={2} sr={3,5} bps={4,2} dur={5:F2}s md5={6}" -f $f.Name, $fmt, $ch, $sr, $bps, $dur, $hash
}
```

What to check in Stage 1 output:
- **`fmt` & `bps`**: `FilmAudioSampleBank.ReadPcm16Wav` requires uncompressed PCM16 (`fmt = 1`, `bps = 16`, `ch = 1` or `2`). Compressed wrappers such as MP3-in-WAV (`fmt = 85`) or ADPCM must go through Stage 2.
- **4-quarter envelope `env=[q0/q1/q2/q3]`**:
  - Steady energy across all 4 quarters (`[0.10/0.11/0.11/0.12]`) indicates a **loopable** bed (check `q0` vs `q1` to see whether the clip has a fade/ramp-in).
  - High `q0`, decaying `q1..q3` (`[0.41/0.22/0.08/0.02]`) indicates a **one-shot transient** or **release tail**.
- **MD5 deduplication**: Group identical MD5 hashes across raw drops (e.g., identical reload/shell-casing files) and consolidate them into one canonical stem.

---

## Stage 2 — Format Standardization (Transcoding Non-PCM16 WAVs, 8-Bit PCM & Ogg)

`FilmAudioSampleBank.ReadPcm16Wav` decodes any uncompressed sample rate directly (5.5 kHz, 11,025 Hz, 22,050 Hz, 32,000 Hz, 44,100 Hz, 48,000 Hz, etc.) and resamples dynamically at mix time in `TryMixSlice` / `SampleLoopedEngine`. You do **not** need to resample uncompressed `fmt = 1, bps = 16` clips.

Standardize any non-PCM16 drops before moving them:
1. **Compressed WAV wrappers** (e.g., `fmt = 85` MP3-in-WAV, like the original `mechwalk.wav` and `rolintank.wav`): transcode via Windows Media Foundation (`mfplat.dll` + `mfreadwrite.dll`, requesting `MFAudioFormat_PCM` 16-bit integer output and writing a clean 44-byte `RIFF`/`WAVE`/`fmt `/`data` header).
2. **Unsigned 8-bit PCM WAVs** (`fmt = 1, bps = 8`): decode frames via Python `wave`, promote losslessly to signed 16-bit PCM (`int16 = (b - 128) << 8`), and write a clean `bps = 16` WAV at native sample rate.
3. **Ogg Vorbis (`.ogg`) / non-WAV assets**: decode via `pygame.mixer` (`SDL_AUDIODRIVER=dummy`) to standard 22,050 Hz 16-bit PCM `.wav`.
4. **Verify & clean up**: Re-run Stage 1 on every standardized `.wav` to confirm `fmt = 1`, `bps = 16`, `ch = 1|2`, expected duration, and non-zero RMS/peak; delete the unstandardized source only after verification passes.

---

## Stage 3 — Folder Taxonomy & Naming Conventions

Never leave loose `.wav` or `.ogg` files directly under `Models/Audio/`. Place every clip into its canonical category directory and rename it to lowercase `snake_case`:

| Directory | Contents | Examples |
|---|---|---|
| `Models/Audio/Aircraft Engines/` | Ongoing ambient engine drives & close camera flyby sweeps (retains original `ENGINEINT*` / `FLYBY*` naming convention) | `ENGINEINTXW.WAV`, `FLYBYXW3D.WAV` |
| `Models/Audio/Explosions/` | Primary, secondary, spark, starship, reactor detonation & demolition explosion stems (`AllExplosionSamples`) | `EXPLOSIONBIG1.WAV`, `explosion_cinema_deep.wav`, `reactor_core_detonation_01.wav` |
| `Models/Audio/Weapons/Clan/` | Clan energy, ballistic, Gauss, missile, flamer, AMS, and reload stems (`clan_*`) | `clan_gauss_charge_start.wav`, `clan_beam_laser_loop.wav` |
| `Models/Audio/Weapons/InnerSphere/` | Inner Sphere autocannon, RAC/GAU, Gauss, PPC, laser, missile, and turret slew stems (`is_*`) | `is_rotary_minigun_start.wav`, `is_ac20_fire.wav`, `is_turret_slew_servo.wav` |
| `Models/Audio/Weapons/Spacecraft/` | Spacecraft ion/laser cannons, proton torpedoes, rockets, missiles, ECM/chaff, flares, ordnance reload, and tractor beams | `proton_torpedo_fire.wav`, `ecm_jammer_loop.wav`, `tractor_beam_fire.wav` |
| `Models/Audio/Propulsion/` | Starship & shuttle takeoff, blastoff, engine wash, drive acceleration/deceleration, and capital drive loops | `starship_engine_wash_loop.wav`, `shuttle_takeoff.wav`, `reactor_drive_accel.wav` |
| `Models/Audio/Impacts/` | Hull, shield, cockpit-instrument, ion, laser, turbolaser, collision, metal crash, and tree impact hits | `hull_impact_01.wav`, `shield_impact_01.wav`, `metal_crash_01.wav` |
| `Models/Audio/Mechanical/` | Landing gear actuators, bulkhead/hangar/blast doors, S-foils, cranes, turret startup motors, and metal crunch/scrap | `landing_gear_retract.wav`, `cockpit_pod_open.wav`, `hull_metal_crunch_01.wav` |
| `Models/Audio/Vehicles/` | Ground mech stomp, tracked tank, wheeled 6x6 engine, naval engine, and helicopter rotor/turbine stems | `mech_stomp_heavy.wav`, `tank_motor_treads_loop.wav`, `wheeled_vehicle_engine_loop.wav` |
| `Models/Audio/CockpitUI/` | Cockpit alarms, missile/proximity alerts, target track/lock pings, relay switches, power notches, and UI chimes | `target_track_ping.wav`, `switch_relay_click.wav`, `alarm_danger_loop.wav` |
| `Models/Audio/Ambience/` | Outdoor wind/wetland, ocean waves, rain, fire/steam, interior hum, and hangar bay ambient loops | `outdoor_ambient_loop.wav`, `rain_ambience_loop.wav`, `hangar_ambience_00.wav` |
| `Models/Audio/VoicesAndDroids/` | Cockpit warning/status voice callouts, astromech/hangar droid vocalizations, and pilot distress yells | `cockpit_warn_pull_up.wav`, `astromech_chirp_01.wav`, `hangar_droid_01.wav` |
| `Models/Audio/Freesound/` | Attributed CC0 Freesound SFX with numeric ID suffix + `CREDITS.md` | `mech_walk_557594.wav`, `ac20_boom_853281.wav` |

Standard role suffixes for renamed files:
- **Faction prefix**: `clan_` (`Weapons/Clan/`), `is_` (`Weapons/InnerSphere/`), or neutral subsystem name (`Mechanical/`, `Vehicles/`).
- **Lifecycle / role suffix**:
  - `_fire` (one-shot weapon firing)
  - `_start` (spin-up / motor ignition transient)
  - `_loop` (continuous seamless burst or sustained drive)
  - `_tail` (decay, barrel spin-down, or valve shutoff)
  - `_charge_start` / `_charge_hold_loop` / `_discharge` (multi-stage capacitor weapons)
  - `_internal` / `_muffled` (cockpit or distant attenuated layer)
  - `_sweetener` (optional transient/flight layer mixed with another clip)
  - `_01`, `_02`, ... (numbered variations of the same effect)
- Move all files via a 1:1 hashtable script checking `Test-Path` collisions and confirming zero leftover source files before deleting empty staging folders.

---

## Stage 4 — Identifying & Pairing Multi-Part Stems

Group related clips into reusable playback recipes before writing code:
1. **`Start -> Loop -> Tail` bursts**: Use `FilmAudioSampleBank.TryMixLoopedBurstWithTail` so arbitrary burst durations play the optional startup transient, tile the loop stem with raised-cosine overlap crossfades, and finish cleanly on the release tail (`is_rotary_minigun_start` -> `is_rotary_minigun_loop` -> `is_rotary_minigun_tail`).
2. **Multi-stage Gauss / Railgun chains**: Pair `charge_start` -> tiled `charge_hold_loop` during charge windows, then mix `fire_punch` + `discharge` + `sonic_boom` + `projectile_flight` + delayed `fire_tail` / `cooldown_tail` via `TryMixGaussWeaponFire`.
3. **Continuous loops with fade-in intros**: Use `FilmAudioSampleBank.SampleLoopedEngine`, which skips the initial ~0.25 s ramp-in and crossfades smoothly across loop wrap points (`ENGINEINT*`, `tank_motor_treads_loop.wav`, `is_rocket_flight_trail_loop.wav`).
4. **Chained explosion sequences**: Map impact and collapse beats to `TryMixChainedExplosions` presets (`SmallChain`, `SparksChain`, `CataclysmChain`, `DemolitionChain`).

---

## Stage 5 — Updating the Sound Registry Documentation

Whenever files are added, renamed, or wired:
1. Update **`Models/Audio/SOUND_LIBRARY.md`** Section 4 to reflect any new directories, file counts, and cross-links.
2. Update **`Models/Audio/WEAPON_SOUND_CATALOG.md`** with:
   - Exact new filename, original filename / source attribution, WAV format (`fmt`, sample rate, channels), duration (`0.00 s`), role tag (`One-shot`, `Loop`, `Tail`, `Start`, `Actuator`, `Charge`, `Sweetener`), and recommended animation uses.
   - Any new multi-part loop/tail assembly recipe in Section 1.
   - Updated model-to-SFX rows in Section 2 showing which `FilmAudioEventKind` / telemetry branch uses each asset.

---

## Stage 6 — Code Integration & Fallback Discipline

1. Expose directory resolvers and readonly sample name arrays in `src/Tdcad.Core/FilmStudio/FilmAudioSampleBank.cs` (using `ResolveAudioSubdirectory(...)` so paths resolve from both app execution directory and test bin directories).
2. Wire new WAVs into `src/Tdcad.Core/FilmStudio/FilmAudioSynthesizer.cs` using the appropriate helper (`TryMixSlice`, `TryMixLoopedBurstWithTail`, `TryMixGaussWeaponFire`, `TryMixChainedExplosions`, `SampleLoopedEngine`, or `TryMixEngineFlyby`).
3. **Fallback rule**: Never throw when an optional audio subdirectory or file is absent on a user machine. Return to the existing procedural (or Freesound fallback) code path when `Resolve*Directory()` returns `null` or `TryMix*` returns `false`.

---

## Stage 7 — Automated Verification & Testing

1. Add or update unit tests in `tests/Tdcad.Core.Tests/FilmStudioTests.cs` to:
   - Assert exact file counts in the target category directory and zero loose `.wav` files in `Models/Audio/`.
   - Iterate over **every single `.wav` file** in the category via `FilmAudioSampleBank.TryGetSample` and verify non-null decode, expected format/duration, and non-zero peak amplitude.
   - Verify documentation links/filenames exist in `SOUND_LIBRARY.md` and `WEAPON_SOUND_CATALOG.md`.
   - Synthesize stereo PCM16 audio for every affected `FilmAudioEventKind` / telemetry mode via `FilmAudioSynthesizer.SynthesizeStereoPcm16` and verify loud, non-silent output (`peak > 4_000`).
2. Run the full suite (`dotnet test tests\Tdcad.Core.Tests\Tdcad.Core.Tests.csproj --no-restore`) and verify **0 failures**.
3. Build `src\Tdcad.App\Tdcad.App.csproj` (into a scratch `OutDir` if the GUI `Tdcad.App.exe` is currently open) and confirm **0 warnings, 0 errors**.
