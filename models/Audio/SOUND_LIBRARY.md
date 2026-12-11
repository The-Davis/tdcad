# TDCAD Film Studio Sound Library Guide

Reference catalog for WAV audio assets in `Models/Audio/` and canonical engine sound profile assignments for TDCAD starships, aircraft, and vehicles. For onboarding new WAV drops, see the [Sound Cataloging Guide](SOUND_CATALOGING_GUIDE.md).

---

## 1. Aircraft & Starship Engine Naming Conventions (`Models/Audio/Aircraft Engines/`)

All 17 clips in `Models/Audio/Aircraft Engines/` are **mono PCM16, 22,050 Hz** WAV recordings:

- **`ENGINEINT<CODE>.WAV`** — Continuous ambient / interior-looped drive bed (has an initial ~0.25 s ramp-in; `FilmAudioSampleBank.SampleLoopedEngine` skips the ramp-in and applies a raised-cosine crossfade across the loop wrap point).
- **`FLYBY<CODE>.WAV`** — Close camera pass-by whoosh (mono source, panned toward event `Pan`).
- **`FLYBY<CODE>3D.WAV`** — Extended flyby recording tailored for 3D stereo pass-bys (`TryMixEngineFlyby` sweeps L/R pan across `-0.86..+0.86` with a ±0.35 ms interaural Haas delay).
- **`FLY.WAV`** — Short generic aerial pass accent (`1.210 s`).

### Engine WAV Inventory (`Models/Audio/Aircraft Engines/`)

| File | Category | Format | Duration | Acoustic Profile (`ZCR`, `RMS` / `Peak`) | Character & Notes |
|---|---|---|---:|---:|---|
| `ENGINEINTAW.WAV` | Ambient | PCM16 22,050 Hz Mono | `2.462 s` | `608 Hz`, `0.104 / 0.400` | Bright, high-RPM sleek interceptor turbine whine |
| `ENGINEINTXW.WAV` | Ambient | PCM16 22,050 Hz Mono | `2.547 s` | `275 Hz`, `0.136 / 0.427` | Balanced, punchy tactical superiority drive |
| `ENGINEINTYW.WAV` | Ambient | PCM16 22,050 Hz Mono | `3.595 s` | `325 Hz`, `0.102 / 0.415` | Gritty, resonant heavy strike / raider drive |
| `ENGINEINTAG.WAV` | Ambient | PCM16 22,050 Hz Mono | `3.114 s` | `285 Hz`, `0.107 / 0.465` | Deep, thick assault fighter roar |
| `ENGINEINTCORT.WAV` | Ambient | PCM16 22,050 Hz Mono | `3.298 s` | `235 Hz`, `0.124 / 0.528` | Deep capital warship reactor/thruster rumble |
| `ENGINEINTFALC.WAV` | Ambient | PCM16 22,050 Hz Mono | `3.526 s` | `225 Hz`, `0.124 / 0.526` | Warm sub-bass escort & heavy transport drive |
| `FLYBYAW.WAV` / `FLYBYAW3D.WAV` | Flyby | PCM16 22,050 Hz Mono | `1.228 s` / `4.412 s` | `1318` / `600 Hz`, `0.148` / `0.124` | Razor-sharp high-speed interceptor Doppler snap |
| `FLYBYXW.WAV` / `FLYBYXW3D.WAV` | Flyby | PCM16 22,050 Hz Mono | `3.065 s` / `4.435 s` | `491` / `433 Hz`, `0.162` / `0.164` | Classic multi-role fighter whoosh & roar |
| `FLYBYYW.WAV` / `FLYBYYW3D.WAV` | Flyby | PCM16 22,050 Hz Mono | `2.926 s` / `4.418 s` | `624` / `557 Hz`, `0.146` / `0.139` | Heavy twin-thruster strike bomber sweep |
| `FLYBYAG.WAV` / `FLYBYAG3D.WAV` | Flyby | PCM16 22,050 Hz Mono | `1.683 s` / `3.204 s` | `460` / `379 Hz`, `0.186` / `0.126` | Heavy-tonnage assault fighter growl pass |
| `FLYBYCORT.WAV` / `FLYBYCORT3D.WAV` | Flyby | PCM16 22,050 Hz Mono | `1.382 s` / `3.439 s` | `2507` / `775 Hz`, `0.173` / `0.145` | Massive capital warship sub-light flyby wash |
| `FLY.WAV` | Flyby Accent | PCM16 22,050 Hz Mono | `1.210 s` | `1670 Hz`, `0.069 / 0.505` | Short crisp aerial pass accent |

> [!NOTE]
> There is no dedicated `FLYBYFALC.WAV` or `FLYBYFALC3D.WAV` in `Models/Audio/Aircraft Engines/`. When `EngineSoundProfile.CapitalEscortFalc` triggers a close flyby, `FilmAudioSampleBank.GetFlybyEngineSampleName` automatically pairs `ENGINEINTFALC.WAV` with `FLYBYCORT3D.WAV` / `FLYBYCORT.WAV` pitched down by `0.88×`.

---

## 2. Starship Engine Assignments (Capital Ships — `CORT` & `FALC`)

| Registry ID | Ship Class | Role & Canonical Length | Engine Profile (`EngineSoundProfile`) | Ambient Clip | Flyby Clip | Pitch Trim | Wiring Status |
|---|---|---|---|---|---|---:|---|
| `avenger_battlecruiser` | **Avenger Class Battlecruiser** | Battlecruiser (`665.0 m`) | `CapitalWarshipCort` (`CORT`) | `ENGINEINTCORT.WAV` | `FLYBYCORT3D.WAV` | `1.00×` *(flyby `0.95×`)* | Wired (`AvengerShowcaseDirector`, `AvengerDestructionDirector`) |
| `atlas_carrier` | **Atlas Class Carrier** | Fleet Carrier (`776.9 m`) | `CapitalWarshipCort` (`CORT`) | `ENGINEINTCORT.WAV` | `FLYBYCORT3D.WAV` | `0.94×` *(heavy 6-nacelle mass)* | Registered in `ResolveEngineProfileForModelId` |
| `kirov_destroyer` | **Kirov Class Destroyer** | Destroyer (`477.9 m`) | `CapitalWarshipCort` (`CORT`) | `ENGINEINTCORT.WAV` | `FLYBYCORT3D.WAV` | `1.00×` | Registered in `ResolveEngineProfileForModelId` |
| `dauntless_destroyer` | **Dauntless Class Destroyer** | Destroyer (`452.0 m`) | `CapitalWarshipCort` (`CORT`) | `ENGINEINTCORT.WAV` | `FLYBYCORT3D.WAV` | `1.02×` | Registered in `ResolveEngineProfileForModelId` |
| `petrov_frigate` | **Petrov Class Frigate** | Frigate (`488.8 m`) | `CapitalEscortFalc` (`FALC`) | `ENGINEINTFALC.WAV` | `FLYBYCORT3D.WAV` | `0.88×` *(flyby trim)* | Registered in `ResolveEngineProfileForModelId` |
| `vigilant_frigate` | **Vigilant Class Frigate** | Frigate (`410.3 m`) | `CapitalEscortFalc` (`FALC`) | `ENGINEINTFALC.WAV` | `FLYBYCORT3D.WAV` | `0.88×` *(flyby trim)* | Registered in `ResolveEngineProfileForModelId` |
| `alexandrovna_corvette` | **Alexandrovna Class Corvette** | Corvette (`230.0 m`) | `CapitalEscortFalc` (`FALC`) | `ENGINEINTFALC.WAV` | `FLYBYCORT3D.WAV` | `1.05×` ambient / `0.88×` flyby | Registered in `ResolveEngineProfileForModelId` |
| `mercury_transport` *(unconverted)* | **Mercury Class Transport** | Heavy Transport (`~507.7 m` calc.) | `CapitalEscortFalc` (`FALC`) | `ENGINEINTFALC.WAV` | `FLYBYCORT3D.WAV` | `0.88×` | Registered in `ResolveEngineProfileForModelId` |

**Capital Assignment Rationale:**
- Heavy front-line combatants (`Avenger`, `Atlas`, `Kirov`, `Dauntless`) take **`CORT`** (`ENGINEINTCORT.WAV` / `FLYBYCORT3D.WAV`) for commanding warship propulsion gravitas.
- Escort frigates, corvettes, and freighters (`Petrov`, `Vigilant`, `Alexandrovna`, `Mercury`) take **`FALC`** (`ENGINEINTFALC.WAV`) for a warm sub-bass escort/freighter thrum distinct from capital ships of the line.

---

## 3. Small Aircraft & Fighter Engine Assignments (`AW`, `XW`, `YW`, `AG`)

| Code | Enum Value | Acoustic Signature | Assigned Fighters (Registry ID, Dimensions & Role) | Ambient / Flyby Clips | Wiring Status |
|---|---|---|---|---|---|
| **`AW`** | `SmallInterceptorAW` | High-ZCR (`608 Hz`) sleek turbine + sharp Doppler snap (`FLYBYAW3D`) | - **`sparrowhawk_interceptor`** — SPR-H5 Sparrowhawk Interceptor (`12.11 m × 13.02 m span`, Light Interceptor)<br>- **`cheetah_fighter`** — Cheetah Light Aerospace Fighter (`8.63 m × 6.75 m span`, Light Aerospace Fighter)<br>- **`f12_vampire`** — F-12 Vampire Fighter (`13.50 m × 7.50 m span`, Interceptor / Multi-Role Fighter) | `ENGINEINTAW.WAV` / `FLYBYAW3D.WAV` *(and `FLYBYAW.WAV`)* | `sparrowhawk_interceptor` wired in `FighterDestructionDirector`; all 3 mapped in `ResolveEngineProfileForModelId` |
| **`XW`** | `SmallSuperiorityXW` | Balanced (`275 Hz`) full-bodied turbine + classic supersonic roar (`FLYBYXW3D`) | - **`f16_piranha`** — F-16 Piranha Superiority Fighter (`14.30 m × 14.16 m span`, Space/Air Superiority)<br>- **`f09_valkyrie`** — F-09 Valkyrie Carrier Fighter (`11.05 m × 12.24 m span`, Carrier Superiority)<br>- **`corsair_fighter`** — Corsair Aerospace Fighter (`13.28 m × 12.94 m span`, Medium Aerospace Fighter)<br>- **`yak163_supercobra`** — Yak-163 Supercobra (`14.85 m × 11.25 m span`, Multi-Role/Strike Fighter) | `ENGINEINTXW.WAV` / `FLYBYXW3D.WAV` *(and `FLYBYXW.WAV`)* | `f16_piranha` wired in `PiranhaShowcaseDirector`, `FighterDestructionDirector`, and `PartisanUrbanDirector`; `f09_valkyrie` wired in `FighterDestructionDirector` (`valkyrie_explosion`); all 4 mapped in `ResolveEngineProfileForModelId` |
| **`YW`** | `SmallStrikeYW` | Gritty (`325 Hz`) resonant twin-engine rumble (`FLYBYYW3D`) | - **`f11_stuka`** — F-11 Stuka Heavy Fighter (`16.05 m × 15.07 m span`, Heavy Strike Fighter)<br>- **`sholagar_fighter`** — Sholagar Light Aerospace Fighter (`13.05 m × 7.50 m span`, Saucer Strike/Raider) | `ENGINEINTYW.WAV` / `FLYBYYW3D.WAV` *(and `FLYBYYW.WAV`)* | Mapped in `ResolveEngineProfileForModelId` |
| **`AG`** | `SmallHeavyAssaultAG` | Deep (`285 Hz`) heavy assault growl (`FLYBYAG3D`) | - **`sabutai_omnifighter`** — Clan Sabutai Heavy OmniFighter (`12.35 m × 12.66 m span`, Heavy OmniFighter)<br>- **`stingray_fighter`** — Stingray Heavy Aerospace Fighter (`13.65 m × 13.50 m span`, Heavy Aerospace Fighter) | `ENGINEINTAG.WAV` / `FLYBYAG3D.WAV` *(and `FLYBYAG.WAV`)* | `sabutai_omnifighter` wired in `FighterDestructionDirector`; both mapped in `ResolveEngineProfileForModelId` |

---

## 4. Other Audio Libraries in `Models/Audio/`

| Directory / File | Contents & Usage |
|---|---|
| **`Models/Audio/Weapons/Clan/`** & **`InnerSphere/`** | 175 renamed PCM16 weapon WAVs from ZData Sounds 3.1 (Gauss 5-part chains, continuous beam loop/tail, rotary minigun start/loop/tail, ACs, UACs, LB-X, PPCs, lasers, missiles, flamers, AMS, reloads, shell casings). Full reference in [Weapon Sound Catalog](WEAPON_SOUND_CATALOG.md). |
| **`Models/Audio/Weapons/Spacecraft/`** | 34 spacecraft cannon, ion cannon, proton torpedo, rocket, concussion missile, mag-pulse, bomb, decoy, ECM jammer, chaff, countermeasure flare, ordnance reload/rearm, and tractor beam PCM16 WAVs. Full catalog in [Weapon Sound Catalog](WEAPON_SOUND_CATALOG.md). |
| **`Models/Audio/Vehicles/`** | 17 PCM16 ground, tracked, naval & VTOL vehicle WAVs: `mech_stomp_heavy.wav`, `tank_motor_treads_loop.wav`, `wheeled_vehicle_engine_loop.wav` & `wheeled_vehicle_engine_start.wav` (wired to `PartisanUrbanDirector`), `naval_ship_engine_*`, and 11 `helicopter_*` rotor/turbine stems. |
| **`Models/Audio/Mechanical/`** | 33 mono PCM16 22,050 Hz actuator, hangar/blast door, S-foil/flap, ejection, crane, shipyard, turret motor, and structural metal crunch/scrap WAVs (`landing_gear_retract.wav`, `landing_gear_deploy.wav`, `heavy_locking_arm_door.wav`, `turret_motor_start.wav`, `cockpit_pod_open.wav`, `hull_metal_crunch_01.wav`–`hull_metal_crunch_04.wav`, etc.). Full catalog in [Weapon Sound Catalog](WEAPON_SOUND_CATALOG.md). |
| **`Models/Audio/Explosions/`** | 24 explosion stems: 16 core/chained presets (`EXPLOSIONSML1..8.WAV`, `EXPLOSIONSPARKS1.WAV`, `EXPLOSIONSTARSHIP1..2.WAV`, `EXPLOSIONBIG1.WAV`, `EXPLOSIONBREAK1.WAV`, `EXPLOSIONCONTAINER1.WAV`, `EXPLOSIONFIGHTER1.WAV`, `EXPLOSIONFREIGHTER1.WAV`) plus 8 heavy/reactor detonation WAVs (`explosion_cinema_deep.wav`, `explosion_heavy_blast_01..03.wav`, `reactor_core_detonation_01..03.wav`, `reactor_rolling_explosion.wav`). |
| **`Models/Audio/Propulsion/`** | 8 starship & shuttle propulsion WAVs: `starship_engine_wash_loop.wav`, `capital_drive_engine_loop.wav`, shuttle/freighter takeoffs & shutdowns, and `reactor_drive_accel.wav` / `reactor_drive_decel.wav`. |
| **`Models/Audio/Impacts/`** | 24 hull, shield, cockpit-instrument, ion, laser, turbolaser, collision, metal crash, and foliage/tree impact WAVs (`hull_impact_01..03.wav` wired into `HullImpactHit`). |
| **`Models/Audio/CockpitUI/`** | 47 cockpit alarm, target track/lock, relay switch, power-allocation, UI menu, console logon/text, and comm-chime WAVs (`switch_relay_click.wav`, `switch_button_01.wav`, `target_track_ping.wav`, `target_lock_tone.wav`, `alarm_danger.wav`, `alarm_danger_loop.wav`, `alarm_missile_01..03.wav` wired into Film Studio). |
| **`Models/Audio/Ambience/`** | 17 environmental ambience, weather, fire/steam, interior hum, and hangar bay deck beds (`outdoor_ambient_loop.wav`, `ocean_waves_loop.wav`, `rain_ambience_loop.wav`, `fire_burn_loop.wav`, `hangar_ambience_00..09.wav`, etc.). |
| **`Models/Audio/VoicesAndDroids/`** | 25 cockpit Bitchin' Betty callouts, astromech droid chirps/alerts, hangar service droids, and pilot yell WAVs. |
| **`Models/Audio/Freesound/`** | Curated CC0 combat & mech SFX used alongside `Weapons/` & `Vehicles/` (`ac20_boom_853281.wav`, `ams_autocannon_162259.wav`, `ams_minigun_500304.wav`, `explosion_close_757038.wav`, `explosion_distant_324277.wav`, `laser_blast_567308.wav`, `laser_ion_814049.wav`, `mech_servo_875419.wav`, `mech_walk_557594.wav`, `missile_launch_854476.wav`, `missile_warning_882940.wav`). Attribution documented in [Freesound CREDITS](Freesound/CREDITS.md). |

---

## 5. Film Studio Code Integration Reference

- **Resolve profile programmatically by model ID** (`src/Tdcad.Core/FilmStudio/FilmAudioSampleBank.cs`):
  ```csharp
  EngineSoundProfile profile = FilmAudioSampleBank.ResolveEngineProfileForModelId("sparrowhawk_interceptor");
  ```
- **Drive continuous ambient engine sound per frame** (`FilmAudioTelemetry`):
  ```csharp
  _audioTelemetry.Add(new FilmAudioTelemetry(
      TimeSeconds: t,
      EngineThrottle: throttle01,
      EngineAcceleration01: accel01,
      EnginePulseRateHz: pulseRateHz,
      EngineCameraProximity: prox,
      EngineStereoPan: stereoPan,
      SpinalMacCharge01: 0f,
      ActiveMissilesCount: missiles.Count,
      IsAtmosphericJet: inAtmo,
      Afterburner01: afterburner01,
      EngineProfile: EngineSoundProfile.SmallInterceptorAW));
  ```
- **Trigger a close camera flyby pass** (`FilmAudioEvent`):
  ```csharp
  _audioEvents.Add(new FilmAudioEvent(
      TimeSeconds: t,
      Kind: FilmAudioEventKind.SonicFlybyWhoosh,
      Intensity: 0.95f,
      Pan: 0.15f, // positive sweeps L->R; negative sweeps R->L in 3D mode
      PitchScale: 1.0f,
      DurationSeconds: 1.8,
      EngineProfile: EngineSoundProfile.SmallInterceptorAW,
      Prefer3DStereoFlyby: true));
  ```
- **Automatic fallback**: If `Models/Audio/Aircraft Engines/` is absent or incomplete on a machine, `FilmAudioSynthesizer` seamlessly falls back to procedural turbine/fusion engine and Doppler flyby synthesis without throwing.
