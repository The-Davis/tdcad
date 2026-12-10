# TDCAD Film Studio Weapon, Mechanical, Vehicle & Audio Assets Catalog

Complete catalog of the catalogued, renamed, and PCM16-standardized weapon, propulsion, impact, mechanical actuator, cockpit UI, ambience, voice/droid, vehicle, and explosion audio assets under `Models/Audio/`.

> [!NOTE]
> **Provenance & Standards:**
> - **`Models/Audio/Weapons/Clan/`** (99 files) and **`Models/Audio/Weapons/InnerSphere/`** (76 unique files; 5 byte-identical duplicates of `is_cannon_reload_breech.wav` were removed) originate from the free / Creative Commons **ZData Sounds 3.1** MechWarrior 4 mod (originally in `NexusMods/ZData Sounds 3.1/`).
> - **`Models/Audio/Weapons/Spacecraft/`** (34 files), **`Models/Audio/Propulsion/`** (8 files), **`Models/Audio/Impacts/`** (24 files), **`Models/Audio/CockpitUI/`** (47 files), **`Models/Audio/Ambience/`** (17 files), **`Models/Audio/VoicesAndDroids/`** (25 files), **`Models/Audio/Vehicles/`** (17 files), **`Models/Audio/Mechanical/`** (33 files), and **`Models/Audio/Explosions/`** (24 files) contain PCM16-standardized WAVs consolidated from user audio drops (including lossless 8-bit->16-bit promotion, Ogg Vorbis->PCM16 WAV transcoding, and MD5 deduplication).
> - **`Models/Audio/Vehicles/`** includes `mech_stomp_heavy.wav` (formerly `mechwalk.wav`) and `tank_motor_treads_loop.wav` (formerly `rolintank.wav`), decoded from MP3-in-WAV (`fmt=85`) into standard 24,000 Hz stereo 16-bit PCM WAV (`fmt=1`), alongside `wheeled_vehicle_engine_loop.wav`, `wheeled_vehicle_engine_start.wav`, naval engines, and helicopter rotor stems.

---

## 1. Multi-Part Loop, Tail & Layered Assembly Recipes

Several weapons in this library are intentionally split into attack/charge, sustained loop, projectile/sweetener, and release tail stems so `FilmAudioSampleBank` and `FilmAudioSynthesizer` can sustain arbitrary animation lengths without abrupt cuts:

| Weapon / System | Assembly Recipe (Sequence & Layering) | Catalogued Clips (`Clan` / `InnerSphere`) |
|---|---|---|
| **Gauss Rifle / Heavy Railgun / Spinal MAC** | **5-Part Chain:** `charge_start` -> tiled `charge_hold_loop` -> simultaneous `fire_punch` + `discharge` + `sonic_boom` + `projectile_flight` -> delayed `+0.18 s..+0.55 s` `fire_tail` / `cooldown_tail` | Clan: `clan_gauss_charge_start.wav`, `clan_gauss_charge_hold_loop.wav`, `clan_gauss_discharge.wav`, `clan_gauss_fire_punch.wav`, `clan_gauss_sonic_boom_01..02.wav`, `clan_gauss_projectile_flight_01..03.wav`, `clan_gauss_fire_tail.wav`<br>IS: `is_gauss_charge_start.wav`, `is_gauss_charge_hold_loop.wav`, `is_gauss_discharge.wav`, `is_gauss_sonic_boom.wav`, `is_gauss_projectile_flight.wav`, `is_heavy_gauss_fire.wav`, `is_heavy_gauss_cooldown_tail.wav` |
| **Continuous Beam Laser** | **Loop + Tail:** Tile `clan_beam_laser_loop.wav` (4.00 s) with raised-cosine crossfades for beam duration -> crossfade `clan_beam_laser_tail.wav` (2.25 s) at beam shutoff | `Clan/clan_beam_laser_loop.wav`, `Clan/clan_beam_laser_tail.wav` *(one-shot variant: `InnerSphere/is_beam_laser_burn.wav`)* |
| **Rotary Minigun / Electro / GAU-20** | **Start -> Loop -> Tail:** `is_rotary_minigun_start.wav` (barrel spin-up/first rounds) -> tiled `is_rotary_minigun_loop.wav` (crossfaded via `TryMixLoopedBurstWithTail`) -> `is_rotary_minigun_tail.wav` (spin-down/tail) | `InnerSphere/is_rotary_minigun_start.wav`, `is_rotary_minigun_loop.wav`, `is_rotary_minigun_tail.wav` |
| **Rotary Autocannon (RAC/5)** | **Spin Loop + Burst:** Background `is_rac_barrel_spin_loop.wav` under `is_rac5_fire.wav` shots | `InnerSphere/is_rac_barrel_spin_loop.wav`, `is_rac5_fire.wav` |
| **Machine Guns (Ballistic / Muffled)** | **Loop + Tail (+ Casings):** Tile `*_mg_fire_loop.wav` or `*_mg_muffled_loop_*.wav` -> release with `*_mg_fire_tail*.wav`, optionally sprinkling `clan_shell_casing_drop_01..09.wav` | Clan: `clan_mg_fire_loop.wav`, `clan_mg_muffled_loop_01..02.wav`, `clan_mg_fire_tail_01..03.wav`<br>IS: `is_mg_fire_loop.wav`, `is_mg_muffled_loop_01..02.wav`, `is_mg_fire_tail.wav` |
| **Flamers** | **Loop + Tail:** Tile `*_flamer_loop.wav` -> cut cleanly with `*_flamer_tail.wav` | Clan: `clan_flamer_loop.wav` + `clan_flamer_tail.wav`<br>IS: `is_flamer_loop.wav` + `is_flamer_tail.wav` |
| **AMS / CIWS Point-Defense** | **Loop + MG Tail:** Tile `*_ams_ballistic_loop.wav` (or `is_ams_ballistic_thirdperson_loop.wav` / `*_ams_laser_loop.wav`) -> end burst with `is_mg_fire_tail.wav` | `is_ams_ballistic_loop.wav`, `is_ams_ballistic_thirdperson_loop.wav`, `is_ams_laser_loop.wav`, `clan_ams_ballistic_loop.wav`, `clan_ams_laser_loop.wav` |
| **PPC / Heavy Capacitor** | **Charge -> Fire + Sweetener -> Recharge:** `clan_ppc_charge.wav` -> `*_ppc_fire*.wav` + `clan_ppc_arc_sweetener.wav` -> `is_ppc_capacitor_recharge.wav` | `Clan/clan_ppc_charge.wav`, `clan_er_ppc_fire_01.wav`, `clan_ppc_arc_sweetener.wav`, `InnerSphere/is_heavy_ppc_fire.wav`, `is_ppc_capacitor_recharge.wav` |
| **Sustained Rocket / Missile Flight** | **Launch + Sustainer Loop + Passby:** `is_missile_launch_internal_01/02.wav` + `is_lrm_salvo_*`/`is_srm_salvo`/`clan_atm_launch_*` -> continuous `is_rocket_flight_trail_loop.wav` via `SampleLoopedEngine` -> `is_rocket_passby.wav` / `clan_rocket_passby_01..02.wav` | `is_rocket_flight_trail_loop.wav`, `is_rocket_passby.wav`, `clan_rocket_passby_01..02.wav` |
| **BattleMech & Tank Locomotion** | **Heavy Stomp & Continuous Tread Loop:** `Vehicles/mech_stomp_heavy.wav` aligned to footstrike; `Vehicles/tank_motor_treads_loop.wav` sampled continuously via `SampleLoopedEngine` scaled by RPM & speed | `Vehicles/mech_stomp_heavy.wav` (`2.07 s`), `Vehicles/tank_motor_treads_loop.wav` (`26.81 s`) |

---

## 2. Film Studio Model-to-Catalog SFX Mapping

Existing Film Studio directors in `FilmAudioSynthesizer.cs` automatically load and layer real WAV assets from `Weapons/`, `Mechanical/`, `Vehicles/`, `Explosions/`, `Aircraft Engines/`, and `Freesound/` by default (retaining procedural synthesis strictly as fallback when WAV folders are absent):

| Model / Director | Event / Telemetry Layer | Primary Catalogued WAVs Used |
|---|---|---|
| **Avenger Class Battlecruiser** (`AvengerShowcaseDirector`, `AvengerDestructionDirector`) | `SpinalMacCharge` | `is_gauss_charge_start.wav` -> tiled `is_gauss_charge_hold_loop.wav` + `is_system_activation_loop_01.wav` + `clan_ppc_charge.wav` |
| **Avenger Class Battlecruiser** | `SpinalMacBlast` | `TryMixGaussWeaponFire(isHeavyCapital: true)` (`is_heavy_gauss_fire.wav`, `clan_gauss_discharge.wav`, `clan_gauss_sonic_boom_01.wav`, `is_heavy_gauss_cooldown_tail.wav`) + `Explosions/EXPLOSIONBIG1.WAV` |
| **Avenger Class Battlecruiser** | `HellgunShot` & `HellgunGaussCrackle` | `TryMixGaussWeaponFire(isHeavyCapital: false)` (`clan_gauss_fire_punch.wav`, `clan_gauss_discharge.wav`, `clan_gauss_sonic_boom_01..02.wav`, `clan_gauss_projectile_flight_01..03.wav`, `clan_gauss_fire_tail.wav`); `clan_ppc_arc_sweetener.wav` |
| **Avenger Class Battlecruiser** | `PointDefenseShot`, `MissileLaunch`, `MissileBayDoorServo`, `ActiveMissilesCount` | `is_small_xpulse_laser_fire.wav` / `clan_laser_short_zap.wav`; `is_missile_launch_internal_01/02.wav` + `is_srm_salvo.wav` / `clan_atm_launch_01..02.wav`; `Mechanical/heavy_locking_arm_door.wav`; `is_rocket_flight_trail_loop.wav` |
| **Avenger Class Battlecruiser** *(Disabling & Destruction)* | `PowerDownSpool`, `PowerFlickerBuzz`, `HullImpactHit`, `HullBreachDecompression`, `MetalShearSnap`, `SecondaryExplosion`, `ReactorOverloadAlarm`, `ReactorBreachDetonation` | `is_heavy_gauss_cooldown_tail.wav` + `clan_beam_laser_tail.wav` + `is_rotary_minigun_tail.wav`; `clan_ppc_arc_sweetener.wav` + `EXPLOSIONSPARKS1.WAV`; `Impacts/hull_impact_01..03.wav` + `hull_metal_crunch_01..04.wav` + `EXPLOSIONSML1..8.WAV`; `clan_flamer_loop.wav` + `clan_flamer_tail.wav`; `SmallChain` / `CataclysmChain` + `reactor_core_detonation_01.wav` + `reactor_rolling_explosion.wav` + `explosion_distant_324277.wav`; `CockpitUI/alarm_danger_loop.wav` + `alarm_danger.wav` + `is_system_activation_loop_01.wav` |
| **F-16 Piranha** (`PiranhaShowcaseDirector`) | `Gau20CannonBurst`, `MissileLaunch`, `GearAndWingFoldServo`, `CanopySealServo`, `JetAfterburnerIgnite`, Afterburner Layer | `is_rotary_minigun_start.wav` -> `is_rotary_minigun_loop.wav` -> `is_rotary_minigun_tail.wav` + `is_rac5_fire.wav`; `is_missile_launch_internal_*` + `clan_atm_launch_*`; `landing_gear_retract.wav`; `cockpit_pod_open.wav` *(fallback `landing_gear_deploy.wav`)*; `clan_torpedo_heavy_missile_launch.wav` + `FLYBYXW.WAV`; `is_rocket_flight_trail_loop.wav` |
| **Partisan AA Vehicle** (`PartisanUrbanDirector`) | `isGroundVeh` Drive Bed, `DieselEngineRevSurge`, `TurretHydraulicSlew`, `QuadAutocannonRound`, `RadarTrackPing`, `HeadlightRelayClick`, `PiranhaAerialHit` | `Vehicles/wheeled_vehicle_engine_loop.wav`; `wheeled_vehicle_engine_start.wav` + `wheeled_vehicle_engine_loop.wav`; `Mechanical/turret_motor_start.wav` + `is_turret_slew_servo.wav`; `is_ac5_fire.wav` / `is_uac5_fire.wav`; `CockpitUI/target_track_ping.wav` + `target_lock_tone.wav`; `CockpitUI/switch_relay_click.wav` + `switch_button_01.wav`; `EXPLOSIONFIGHTER1.WAV` + `hull_metal_crunch_01..04.wav` |
| **Arrow IV Assault Vehicle** (`Arrow4SwampDirector`) | Continuous Treads, Swamp Ambience & Rocket Sustainer; `LauncherHydraulicElevate`, `BlastDoorOpenClank`, `Arrow4RocketLaunch`, `MissileFinDeploySnap`, `MissileTerminalDive`, `BuildingDemolitionBlast`, `SecondaryExplosion` | `Vehicles/tank_motor_treads_loop.wav`; `Ambience/outdoor_ambient_loop.wav`; `is_rocket_flight_trail_loop.wav`; `landing_gear_retract.wav`; `heavy_locking_arm_door.wav`; `clan_torpedo_heavy_missile_launch.wav` + `is_lrm_salvo_01..03.wav`; `is_shell_eject.wav` + `clan_weapon_reload_01.wav`; `is_rocket_passby.wav` + `clan_rocket_passby_01..02.wav`; `DemolitionChain` + `hull_metal_crunch_01..04.wav`; `SmallChain` |
| **AS7-D Atlas BattleMech** (`AtlasShowcaseDirector`) | Continuous Fusion Bed; `AtlasFootstepHeavy/Quick`, `AtlasAc20Cannon`, `AtlasMediumLaser`, `AtlasMissileSalvo`, `AtlasAmsCiwsBurst`, `AtlasMissileWarning` | `Aircraft Engines/ENGINEINTFALC.WAV`; `Vehicles/mech_stomp_heavy.wav` + `Freesound/mech_walk_557594.wav`; `is_ac20_fire.wav` + `is_lbx20_fire_01.wav`; `is_medium_laser_fire_01/02.wav` + `is_er_medium_laser_fire.wav`; `is_lrm_salvo_01..03.wav` / `is_srm_salvo.wav`; `is_ams_ballistic_loop.wav` -> `is_mg_fire_tail.wav`; `CockpitUI/alarm_missile_01..03.wav` |

> [!NOTE]
> **Remaining Procedural Tire Effects:** Only the two rubber tire skid events (`TireCornerChirp` and `TireScreechBrakeHalt`) in `PartisanUrbanDirector`, plus subtle dynamic mud splatter transients in `Arrow4SwampDirector`, remain procedural because `Models/Audio/` does not yet contain rubber tire-screech WAV assets.

---

## 3. Vehicles & Rotorcraft Catalog (`Models/Audio/Vehicles/`, 17 Files)

| Catalog Filename | Original File | Format | Duration | Role | Recommended Use |
|---|---|---|---:|---|---|
| `mech_stomp_heavy.wav` | `mechwalk.wav` *(transcoded from MP3-in-WAV `fmt=85`)* | PCM16 24,000 Hz Stereo | `2.07 s` | One-shot | Heavy BattleMech footstrike / concrete-shaking stomp |
| `tank_motor_treads_loop.wav` | `rolintank.wav` *(transcoded from MP3-in-WAV `fmt=85`)* | PCM16 24,000 Hz Stereo | `26.81 s` | Loop | Armored tracked tank engine roar, steel track clatter, and squealing metal bogies |
| `wheeled_vehicle_engine_loop.wav` | `car_engine.wav` | PCM16 44,100 Hz Mono | `3.30 s` | Loop | Wheeled armored carrier / 6x6 ground-vehicle continuous engine loop (`isGroundVeh`) |
| `wheeled_vehicle_engine_start.wav` | `car_engine_start.wav` | PCM16 44,100 Hz Mono | `1.77 s` | Start | Wheeled vehicle starter crank & engine rev (`DieselEngineRevSurge`) |
| `naval_ship_engine_loop.wav` | `ship_engine.wav` | PCM16 44,100 Hz Mono | `1.33 s` | Loop | Heavy diesel / marine patrol vessel continuous engine loop |
| `naval_ship_engine_start.wav` | `ship_engine_start.wav` | PCM16 44,100 Hz Mono | `2.70 s` | Start | Heavy marine / diesel vessel engine startup |
| `helicopter_rotor_loop.wav` | `heli.wav` | PCM16 48,000 Hz Mono | `6.65 s` | Loop | Standard helicopter rotor blade & turbine continuous loop |
| `helicopter_heavy_rotor_loop.wav` | `heliheavy.wav` | PCM16 44,100 Hz Stereo | `2.73 s` | Loop | Heavy transport VTOL / helicopter rotor slap loop |
| `helicopter_heavy_rotor_low_loop.wav` | `heliheavylow.wav` | PCM16 44,100 Hz Stereo | `2.73 s` | Loop | Distant / low-pass heavy helicopter rotor loop |
| `helicopter_light_rotor_loop.wav` | `helilight.wav` | PCM16 44,100 Hz Stereo | `7.84 s` | Loop | Light scout helicopter high-RPM rotor loop |
| `helicopter_light_rotor_low_loop.wav` | `helilightlow.wav` | PCM16 44,100 Hz Stereo | `7.84 s` | Loop | Distant / muffled light helicopter rotor loop |
| `helicopter_medium_rotor_loop.wav` | `helimedium.wav` | PCM16 44,100 Hz Stereo | `5.69 s` | Loop | Medium utility / attack VTOL rotor loop |
| `helicopter_medium_rotor_low_loop.wav` | `helimediumlow.wav` | PCM16 44,100 Hz Stereo | `5.69 s` | Loop | Distant / muffled medium helicopter rotor loop |
| `helicopter_turbine_start.wav` | `helistart.wav` | PCM16 44,100 Hz Stereo | `29.83 s` | Start | Helicopter turboshaft ignition & rotor spool-up sequence |
| `helicopter_turbine_start_low.wav` | `helistartlow.wav` | PCM16 44,100 Hz Stereo | `29.83 s` | Start | Distant / cockpit-muffled helicopter turbine spool-up |
| `helicopter_turbine_shutdown.wav` | `helistop.wav` | PCM16 44,100 Hz Stereo | `79.81 s` | Tail | Full helicopter turbine & rotor coast-down shutdown |
| `helicopter_turbine_shutdown_low.wav` | `helistoplow.wav` | PCM16 44,100 Hz Stereo | `79.81 s` | Tail | Distant / muffled helicopter turbine shutdown |

---

## 3b. Mechanical, Landing Gear, Doors & Structural Hull Crunch (`Models/Audio/Mechanical/`, 33 Files)

| Catalog Filename | Original File | Format | Duration | Role | Recommended Animation Uses |
|---|---|---|---:|---|---|
| `landing_gear_retract.wav` | `LANDINGGEARUP.WAV` | PCM16 22,050 Hz Mono | `2.55 s` | Actuator | Aircraft landing gear retraction & wing fold (`GearAndWingFoldServo`); heavier pitched hydraulic actuator for Arrow IV rocket tube elevation (`LauncherHydraulicElevate`) |
| `landing_gear_deploy.wav` | `LANDINGGEARDOWN.WAV` | PCM16 22,050 Hz Mono | `2.61 s` | Actuator | Landing gear extension; aircraft canopy fallback closure actuator |
| `heavy_locking_arm_door.wav` | `SYLOCKINGARM.WAV` | PCM16 22,050 Hz Mono | `2.10 s` | Actuator | Armored blast door swing & heavy steel lock (`BlastDoorOpenClank`); Avenger VLS & lateral missile bay doors (`MissileBayDoorServo`) |
| `turret_motor_start.wav` | `TURRETMOTORSTART.WAV` | PCM16 22,050 Hz Mono | `0.43 s` | Start | Turret drive motor engage transient (`TurretHydraulicSlew`), crossfaded into `Weapons/InnerSphere/is_turret_slew_servo.wav` |
| `hull_metal_crunch_01.wav` | `SYCRUNCH1.WAV` | PCM16 22,050 Hz Mono | `6.01 s` | One-shot | Heavy structural bulkhead crunch, keel snap, and sheared nacelle/bridge metal tearing (`MetalShearSnap`, `HullImpactHit`) |
| `hull_metal_crunch_02.wav` | `SYCRUNCH2.WAV` | PCM16 22,050 Hz Mono | `6.04 s` | One-shot | Heavy hull deformation & shearing alloy crunch (variant 2) |
| `hull_metal_crunch_03.wav` | `SYCRUNCH3.WAV` | PCM16 22,050 Hz Mono | `4.73 s` | One-shot | Sustained armored plate buckle & tearing metal crunch (variant 3) |
| `hull_metal_crunch_04.wav` | `SYCRUNCH4.WAV` | PCM16 22,050 Hz Mono | `5.90 s` | One-shot | Long structural groan & grinding metal collapse (variant 4) |
| `bulkhead_door_open.wav` | `DOOR-1B.WAV` | PCM16 22,050 Hz Mono | `1.64 s` | Actuator | Pneumatic starship bulkhead door open hiss & slide |
| `bulkhead_door_close.wav` | `DR-CLS-1.WAV` | PCM16 22,050 Hz Mono | `1.27 s` | Actuator | Pneumatic starship bulkhead door close & seal |
| `ejection_seat_launch.wav` | `EJECTED.WAV` | PCM16 22,050 Hz Mono | `1.63 s` | One-shot | Cockpit canopy blow & rocket ejection seat fire |
| `boarding_hatch_enter.wav` | `ENTERSHIP.WAV` | PCM16 22,050 Hz Mono | `0.85 s` | Actuator | Airlock / cockpit hatch mechanical latch |
| `hangar_crane_hoist_01.wav` | `HANGARCRANE1.WAV` | PCM16 22,050 Hz Mono | `4.01 s` | Actuator | Overhead hangar gantry crane servo traverse (variant 1) |
| `hangar_crane_hoist_02.wav` | `HANGARCRANE2.WAV` | PCM16 22,050 Hz Mono | `1.33 s` | Actuator | Overhead hangar gantry crane servo traverse (variant 2) |
| `shuttle_wing_flaps_fold.wav` | `IMPERIALSHUTTLEFLAPS.WAV` | PCM16 22,050 Hz Mono | `3.54 s` | Actuator | Heavy folding wing / stabilizer hydraulic sweep |
| `armored_panel_actuate.wav` | `PANELARM.WAV` | PCM16 22,050 Hz Mono | `0.58 s` | Actuator | Cockpit / weapon bay armored hatch slide |
| `cockpit_pod_open.wav` | `PODOPEN.WAV` | PCM16 22,050 Hz Mono | `2.15 s` | Actuator | Fighter canopy / escape pod pneumatic open & lock (`CanopySealServo`) |
| `sfoil_wing_actuate.wav` | `S-FOIL.WAV` | PCM16 22,050 Hz Mono | `3.63 s` | Actuator | Variable-geometry X-wing / S-foil hydraulic spread |
| `shipyard_metal_bang.wav` | `SYBANG.WAV` | PCM16 22,050 Hz Mono | `2.42 s` | One-shot | Heavy shipyard / structural girder clang |
| `shipyard_compactor_loop.wav` | `SYCOMPACTORTRACTOR.WAV` | PCM16 22,050 Hz Mono | `2.02 s` | Loop | Heavy industrial compactor & hydraulic rumble loop |
| `shipyard_dispenser_whine.wav` | `SYDISPENSERWHINE.WAV` | PCM16 22,050 Hz Mono | `1.65 s` | Actuator | Cargo hoist / automated loader electric whine |
| `shipyard_door_lock.wav` | `SYDOORLOCK.WAV` | PCM16 22,050 Hz Mono | `2.03 s` | Actuator | Massive hangar blast-door deadbolt lock slam |
| `hangar_blast_doors_heavy_01.wav` | `SYDOORS1.WAV` | PCM16 22,050 Hz Mono | `5.94 s` | Actuator | Carrier hangar retracting armored garage doors (variant 1) |
| `hangar_blast_doors_heavy_02.wav` | `SYDOORS2.WAV` | PCM16 22,050 Hz Mono | `9.65 s` | Actuator | Carrier hangar retracting armored garage doors (variant 2) |
| `shipyard_metal_groan_01.wav` | `SYMETALGURGLE1.WAV` | PCM16 22,050 Hz Mono | `4.90 s` | One-shot | Warping hull / stressed bulkhead metal groan (variant 1) |
| `shipyard_metal_groan_02.wav` | `SYMETALGURGLE2.WAV` | PCM16 22,050 Hz Mono | `4.52 s` | One-shot | Warping hull / stressed bulkhead metal groan (variant 2) |
| `shipyard_metal_ring.wav` | `SYRING.WAV` | PCM16 22,050 Hz Mono | `2.16 s` | One-shot | Resonant structural steel impact ring |
| `scrap_metal_clatter_01.wav` | `SYSCRAP1.WAV` | PCM16 22,050 Hz Mono | `2.60 s` | One-shot | Sheared armor plates & debris clatter (variant 1) |
| `scrap_metal_clatter_02.wav` | `SYSCRAP2.WAV` | PCM16 22,050 Hz Mono | `2.72 s` | One-shot | Sheared armor plates & debris clatter (variant 2) |
| `scrap_metal_clatter_03.wav` | `SYSCRAP3.WAV` | PCM16 22,050 Hz Mono | `2.11 s` | One-shot | Sheared armor plates & debris clatter (variant 3) |
| `scrap_metal_clatter_04.wav` | `SYSCRAP4.WAV` | PCM16 22,050 Hz Mono | `2.79 s` | One-shot | Sheared armor plates & debris clatter (variant 4) |
| `pneumatic_arm_swish.wav` | `SYSWISH.WAV` | PCM16 22,050 Hz Mono | `2.43 s` | Actuator | Heavy pneumatic manipulator / bay door sweep |
| `shipyard_tractor_hum_loop.wav` | `SYTRACTOR.WAV` | PCM16 22,050 Hz Mono | `0.66 s` | Loop | Hangar dock cradle / magnetic clamp hum loop |

---

## 4. Clan Weapons Catalog (`Models/Audio/Weapons/Clan/`, 99 Files)

### 4.1 Ballistic & LB-X / Ultra / ProtoMech Autocannons (26 Files)

| Catalog Filename | Original Filename | Format | Duration | Role | Recommended Use |
|---|---|---|---:|---|---|
| `clan_ac2_fire_01.wav` | `AC2_2.wav` | PCM16 44,100 Hz St | `1.77 s` | One-shot | Clan AC/2 or light rapid autocannon shot (variant 1) |
| `clan_ac2_fire_02.wav` | `AC2_3.wav` | PCM16 44,100 Hz St | `1.86 s` | One-shot | Clan AC/2 or light rapid autocannon shot (variant 2) |
| `clan_ac2_fire_03.wav` | `AC2_4.wav` | PCM16 44,100 Hz St | `1.93 s` | One-shot | Clan AC/2 or light rapid autocannon shot (variant 3) |
| `clan_ac5_fire_01.wav` | `AC5_1.wav` | PCM16 26,178 Hz St | `1.01 s` | One-shot | Clan AC/5 medium cannon shot (variant 1) |
| `clan_ac5_fire_02.wav` | `AC5_2.wav` | PCM16 44,100 Hz St | `1.01 s` | One-shot | Clan AC/5 medium cannon shot (variant 2) |
| `clan_ac5_fire_03.wav` | `AC5_3.wav` | PCM16 27,834 Hz St | `0.61 s` | One-shot | Crisp AC/5 rapid-fire shot (variant 3) |
| `clan_ac8_fire_01.wav` | `Clan AC8 Sept.wav` | PCM16 44,100 Hz St | `1.88 s` | One-shot | Mid-heavy Class-8 ballistic cannon shot |
| `clan_ac10_fire_01.wav` | `AC10_1.wav` | PCM16 28,165 Hz St | `1.81 s` | One-shot | Heavy AC/10 cannon fire (variant 1) |
| `clan_ac10_fire_02.wav` | `AC10_2.wav` | PCM16 29,971 Hz St | `1.89 s` | One-shot | Heavy AC/10 cannon fire (variant 2) |
| `clan_ac10_fire_heavy_03.wav` | `AC10_3.wav` | PCM16 44,100 Hz St | `5.05 s` | One-shot | Heavy AC/10 with extended metallic echo tail |
| `clan_cannon_fire_internal.wav` | `canonfire_internal2.wav` | PCM16 22,050 Hz St | `0.57 s` | One-shot | Muffled cockpit/hull-internal cannon thump layer |
| `clan_uac2_fire.wav` | `UAC2.wav` | PCM16 44,100 Hz St | `0.73 s` | One-shot | Ultra AC/2 high-velocity rapid round |
| `clan_uac_light_fire.wav` | `UAC3.wav` | PCM16 44,100 Hz St | `0.82 s` | One-shot | Light Ultra autocannon burst |
| `clan_uac5_fire.wav` | `UAC5_new.wav` | PCM16 44,100 Hz St | `1.38 s` | One-shot | Clan Ultra AC/5 double-tap cannon |
| `clan_uac10_fire.wav` | `CUAC10.wav` | PCM16 34,107 Hz St | `0.79 s` | One-shot | Clan Ultra AC/10 punchy burst |
| `clan_uac20_fire_01.wav` | `CUAC20_2.wav` | PCM16 44,100 Hz St | `1.15 s` | One-shot | Clan Ultra AC/20 heavy salvo |
| `clan_uac20_fire_raw_02.wav` | `UAC20 raw.wav` | PCM16 44,100 Hz St | `1.76 s` | One-shot | Uncompressed heavy UAC/20 slam |
| `clan_pac2_4_fire.wav` | `CLAN_PAC2_4_MIX-St.wav` | PCM16 48,000 Hz St | `2.48 s` | One-shot | ProtoMech AC/2–4 twin-round mix |
| `clan_pac8_fire.wav` | `CLAN_PAC8_MIX-St.wav` | PCM16 48,000 Hz St | `2.65 s` | One-shot | ProtoMech AC/8 heavy cannon mix |
| `clan_lbx10_fire.wav` | `LBX10.wav` | PCM16 44,100 Hz St | `2.22 s` | One-shot | LB 10-X flak/slug shotgun cannon blast |
| `clan_lbx_cluster_fire_01.wav` | `ClanLBX7_2019.wav` | PCM16 44,100 Hz St | `1.58 s` | One-shot | LB-X cluster blast (variant 1) |
| `clan_lbx_cluster_fire_02.wav` | `ClanLBX8_2019.wav` | PCM16 44,100 Hz St | `1.57 s` | One-shot | LB-X cluster blast (variant 2) |
| `clan_lbx_cluster_fire_03.wav` | `ClanLBX9_2019.wav` | PCM16 44,100 Hz St | `1.58 s` | One-shot | LB-X cluster blast (variant 3) |
| `clan_lbx_heavy_fire_01.wav` | `IS_LBX_1.wav` | PCM16 44,100 Hz St | `3.47 s` | One-shot | Heavy LB-X long-reverb cannon discharge (variant 1) |
| `clan_lbx_heavy_fire_02.wav` | `IS_LBX_2.wav` | PCM16 44,100 Hz St | `3.47 s` | One-shot | Heavy LB-X long-reverb cannon discharge (variant 2) |
| `clan_lbx20_fire.wav` | `sfx_lbx20_usfire.wav` | PCM16 22,050 Hz Mono | `3.95 s` | One-shot | Massive LB 20-X shotgun cannon thunder |

### 4.2 Gauss Rifles & Railguns (12 Files)

| Catalog Filename | Original Filename | Format | Duration | Role | Recommended Use |
|---|---|---|---:|---|---|
| `clan_gauss_charge_start.wav` | `gausscharge1_sept6.wav` | PCM16 32,000 Hz St | `1.06 s` | Charge Start | Initial capacitor ramp-up leading into `clan_gauss_charge_hold_loop.wav` |
| `clan_gauss_charge_hold_loop.wav` | `gausshold2_sept6.wav` | PCM16 32,000 Hz St | `1.98 s` | Loop | Sustained Gauss / Hellgun charged capacitor hum while holding fire |
| `clan_gauss_discharge.wav` | `gaussdischarge1_sept6.wav` | PCM16 32,000 Hz St | `1.03 s` | One-shot | Core electromagnetic coil discharge transient on trigger release |
| `clan_gauss_sonic_boom_01.wav` | `Gauss1.wav` | PCM16 33,884 Hz St | `2.95 s` | One-shot | Supersonic slug atmospheric/vacuum shock crack (variant 1) |
| `clan_gauss_sonic_boom_02.wav` | `Gauss2.wav` | PCM16 31,145 Hz St | `2.90 s` | One-shot | Supersonic slug shock crack (variant 2) |
| `clan_gauss_projectile_flight_01.wav` | `Gauss Sweet 2.wav` | PCM16 44,100 Hz St | `1.45 s` | Sweetener | Hypersonic projectile flight zip sweetener (variant 1) |
| `clan_gauss_projectile_flight_02.wav` | `Gauss Sweet 3.wav` | PCM16 44,100 Hz St | `1.67 s` | Sweetener | Hypersonic projectile flight zip sweetener (variant 2) |
| `clan_gauss_projectile_flight_03.wav` | `Gauss Sweet 4.wav` | PCM16 44,100 Hz St | `1.71 s` | Sweetener | Hypersonic projectile flight zip sweetener (variant 3) |
| `clan_gauss_fire_punch.wav` | `GUASS_FIRE_MIX-St_1.wav` | PCM16 48,000 Hz St | `0.32 s` | One-shot | Tight high-impact Gauss firing transient punch |
| `clan_gauss_fire_tail.wav` | `GUASS_TAIL_MIX-St.wav` | PCM16 48,000 Hz St | `1.51 s` | Tail | Post-shot electromagnetic ringdown & barrel resonance tail |
| `clan_heavy_gauss_fire.wav` | `Guass_Heavy_Fire2_TP.wav` | PCM16 44,100 Hz St | `6.35 s` | One-shot | Heavy Gauss / capital MAC cannon thunder with deep tail |
| `clan_ap_gauss_fire.wav` | `CLAN_AP_GAUSS_MIX-St.wav` | PCM16 48,000 Hz St | `1.87 s` | One-shot | Light rapid Anti-Personnel Gauss snap |

### 4.3 PPC, ER PPC & Plasma Cannons (6 Files)

| Catalog Filename | Original Filename | Format | Duration | Role | Recommended Use |
|---|---|---|---:|---|---|
| `clan_ppc_charge.wav` | `PPC New CHarge.wav` | PCM16 22,424 Hz St | `2.27 s` | Charge Start | Rising particle accelerator capacitor pre-charge |
| `clan_ppc_fire_01.wav` | `ppc.wav` | PCM16 32,000 Hz St | `2.77 s` | One-shot | Standard Clan PPC bolt whip & thunder crack |
| `clan_er_ppc_fire_01.wav` | `CPPC_DEC2018_2.wav` | PCM16 44,100 Hz St | `3.28 s` | One-shot | Clan ER PPC high-energy whip & thunder *(ideal for Sabutai wing ER PPCs)* |
| `clan_ppc_arc_sweetener.wav` | `PPcSWEET.wav` | PCM16 44,100 Hz St | `0.85 s` | Sweetener | High-voltage electrical ion crackle / barrel arc layer |
| `clan_ppc_fire_internal.wav` | `ppc_internal13.wav` | PCM16 44,100 Hz St | `0.99 s` | One-shot | Muffled cockpit/internal PPC discharge thump |
| `clan_plasma_cannon_fire.wav` | `CLAN_PLASMA_MIX-St.wav` | PCM16 48,000 Hz St | `3.05 s` | One-shot | Superheated plasma cannon bolt launch & sizzle |

### 4.4 Lasers, Pulse Lasers & Continuous Beam Lasers (20 Files)

| Catalog Filename | Original Filename | Format | Duration | Role | Recommended Use |
|---|---|---|---:|---|---|
| `clan_large_laser_fire.wav` | `CLAN Large1.wav` | PCM16 44,100 Hz St | `1.76 s` | One-shot | Clan ER Large Laser *(ideal for Sabutai nose ER Large Laser)* |
| `clan_medium_laser_fire.wav` | `CLAN Medium1.wav` | PCM16 44,100 Hz St | `1.42 s` | One-shot | Clan ER Medium Laser beam |
| `clan_small_laser_fire.wav` | `MW4 - WEAPON Laser Small.wav` | PCM16 22,050 Hz Mono | `1.01 s` | One-shot | Clan ER Small Laser |
| `clan_micro_laser_fire.wav` | `clan micro.wav` | PCM16 44,100 Hz St | `1.15 s` | One-shot | Ultra-high-pitch Clan Micro Laser |
| `clan_heavy_large_laser_fire.wav` | `C_Heavy Large Laser Pew.wav` | PCM16 44,100 Hz St | `1.80 s` | One-shot | Heavy Large Laser deep high-output beam |
| `clan_heavy_medium_laser_fire.wav` | `C_Heavy Medium Laser Pew.wav` | PCM16 44,100 Hz St | `1.69 s` | One-shot | Heavy Medium Laser beam |
| `clan_heavy_small_laser_fire.wav` | `C_Heavy Small Laser.wav` | PCM16 44,100 Hz St | `2.07 s` | One-shot | Heavy Small Laser beam |
| `clan_large_pulse_laser_fire_01.wav` | `CLPL New1.wav` | PCM16 44,100 Hz St | `2.64 s` | One-shot | Clan Large Pulse Laser pulsing zap (variant 1) |
| `clan_large_pulse_laser_fire_02.wav` | `CLPL New2.wav` | PCM16 44,100 Hz St | `2.64 s` | One-shot | Clan Large Pulse Laser pulsing zap (variant 2) |
| `clan_large_pulse_laser_fire_03.wav` | `2018LPL.wav` | PCM16 44,100 Hz St | `1.13 s` | One-shot | Tight Clan Large Pulse Laser burst |
| `clan_medium_pulse_laser_fire_01.wav` | `CMPL3.wav` | PCM16 44,100 Hz St | `1.41 s` | One-shot | Clan Medium Pulse Laser *(Sabutai nose/ventral pulse lasers)* |
| `clan_medium_pulse_laser_fire_02.wav` | `CMPL3 3.wav` | PCM16 44,100 Hz St | `1.52 s` | One-shot | Clan Medium Pulse Laser (variant 2) |
| `clan_pulse_laser_fire_03.wav` | `clan pulse4.wav` | PCM16 32,000 Hz St | `1.04 s` | One-shot | General Clan Pulse Laser burst |
| `clan_pulse_laser_internal.wav` | `Pulse Clan INT.wav` | PCM16 44,100 Hz St | `1.32 s` | One-shot | Internal cockpit Clan Pulse Laser layer |
| `clan_medium_pulse_laser_internal.wav` | `Pulse Clan medium INT.wav` | PCM16 44,100 Hz St | `1.08 s` | One-shot | Internal cockpit Medium Pulse Laser layer |
| `clan_laser_internal_01.wav` | `Laser INT.wav` | PCM16 44,100 Hz St | `1.32 s` | One-shot | Internal laser hum layer (variant 1) |
| `clan_laser_internal_02.wav` | `laser_internal1.wav` | PCM16 44,100 Hz St | `0.72 s` | One-shot | Internal laser hum layer (variant 2) |
| `clan_laser_short_zap.wav` | `laser1_8.wav` | PCM16 44,100 Hz St | `0.46 s` | One-shot | Ultra-snappy short pulse laser / PD zap |
| `clan_beam_laser_loop.wav` | `CLAN_BEAM_LOOP_MIX-St.wav` | PCM16 48,000 Hz St | `4.00 s` | Loop | Sustained continuous cutting laser beam — pair with `clan_beam_laser_tail.wav` |
| `clan_beam_laser_tail.wav` | `CLAN_BEAM_END_MIX-St.wav` | PCM16 48,000 Hz St | `2.25 s` | Tail | Beam laser shutoff power-down tail |

### 4.5 Missiles, ATMs, SRMs, Torpedoes & Rocket Pass-Bys (9 Files)

| Catalog Filename | Original Filename | Format | Duration | Role | Recommended Use |
|---|---|---|---:|---|---|
| `clan_atm_launch_01.wav` | `ATM NEB1.wav` | PCM16 44,100 Hz St | `1.81 s` | One-shot | Advanced Tactical Missile salvo launch (variant 1) |
| `clan_atm_launch_02.wav` | `ATM NEB2.wav` | PCM16 44,100 Hz St | `1.70 s` | One-shot | Advanced Tactical Missile salvo launch (variant 2) |
| `clan_atm_launch_sweetener.wav` | `ATMNEW_Sweet.wav` | PCM16 44,100 Hz St | `1.81 s` | Sweetener | High-thrust booster crackle overlay for missile salvos |
| `clan_srm_salvo_01.wav` | `NEWSRM1.wav` | PCM16 44,100 Hz St | `2.40 s` | One-shot | Clan Streak/SRM ripple salvo (variant 1) |
| `clan_srm_salvo_02.wav` | `NEWSRM2.wav` | PCM16 44,100 Hz St | `2.40 s` | One-shot | Clan Streak/SRM ripple salvo (variant 2) |
| `clan_missile_launch_internal.wav` | `missilefire_internal2.wav` | PCM16 44,100 Hz St | `0.78 s` | One-shot | Tube-ejection thump layer |
| `clan_torpedo_heavy_missile_launch.wav` | `SW01_Weapons_Explosive_ProtonTorpedoLauncher_Torpedo_Close_VAR_0.wav` | PCM16 44,100 Hz St | `2.01 s` | One-shot | Heavy proton torpedo / Arrow IV heavy rocket ignition |
| `clan_rocket_passby_01.wav` | `SW01_Weapons_Projectiles_GenericRocket_PassBy_VAR_01 2 0 0.wav` | PCM16 44,100 Hz St | `0.99 s` | One-shot | Rocket / heavy missile Doppler pass-by whoosh (variant 1) |
| `clan_rocket_passby_02.wav` | `SW01_Weapons_Projectiles_GenericRocket_PassBy_VAR_01 4 0 0.wav` | PCM16 44,100 Hz St | `1.08 s` | One-shot | Rocket / heavy missile Doppler pass-by whoosh (variant 2) |

### 4.6 Machine Guns, AMS, Flamers, Reloads, Shell Casings & System Loops (26 Files)

| Catalog Filename | Original Filename | Format | Duration | Role | Recommended Use |
|---|---|---|---:|---|---|
| `clan_mg_fire_loop.wav` | `New_MG 2.wav` | PCM16 44,100 Hz St | `2.16 s` | Loop | Continuous machine gun burst — end with `clan_mg_fire_tail_01..03.wav` |
| `clan_mg_muffled_loop_01.wav` | `C_MG4 Muffle.wav` | PCM16 44,100 Hz St | `1.75 s` | Loop | Distant / hull-damped machine gun loop (variant 1) |
| `clan_mg_muffled_loop_02.wav` | `C_MG5 Muffle.wav` | PCM16 44,100 Hz St | `1.53 s` | Loop | Distant / hull-damped machine gun loop (variant 2) |
| `clan_mg_fire_tail_01.wav` | `CLan MG end.wav` | PCM16 15,510 Hz St | `1.72 s` | Tail | Machine gun burst stop echo tail (low-mid thump) |
| `clan_mg_fire_tail_02.wav` | `machinegunfiretail.wav` | PCM16 44,100 Hz St | `0.88 s` | Tail | Crisp machine gun / AMS stop decay tail |
| `clan_mg_fire_tail_03.wav` | `mgtail.wav` | PCM16 44,100 Hz St | `0.69 s` | Tail | Short punchy ballistic stop tail |
| `clan_ams_ballistic_loop.wav` | `AMS3.wav` | PCM16 37,678 Hz St | `0.69 s` | Loop | High-rate ballistic Anti-Missile System CIWS loop |
| `clan_ams_laser_loop.wav` | `laserams.wav` | PCM16 44,100 Hz St | `0.87 s` | Loop | Laser Anti-Missile System rapid zap loop |
| `clan_flamer_loop.wav` | `Flamer.wav` | PCM16 33,182 Hz St | `2.07 s` | Loop | Continuous plasma/napalm flamer jet — end with `clan_flamer_tail.wav` |
| `clan_flamer_tail.wav` | `FlamerStop.wav` | PCM16 33,825 Hz St | `0.32 s` | Tail | Flamer valve cutoff puff |
| `clan_weapon_reload_01.wav` | `reload.wav` | PCM16 44,100 Hz St | `0.94 s` | One-shot | Mechanical breech/magazine reload clack (variant 1) |
| `clan_weapon_reload_02.wav` | `reload_1PITCH.wav` | PCM16 44,100 Hz St | `1.16 s` | One-shot | Mechanical reload clack (pitched variant 2) |
| `clan_weapon_reload_03.wav` | `reload_2.wav` | PCM16 44,100 Hz St | `1.21 s` | One-shot | Mechanical reload clack (variant 3) |
| `clan_weapon_reload_04.wav` | `reload_5.wav` | PCM16 44,100 Hz St | `1.22 s` | One-shot | Mechanical reload clack (variant 4) |
| `clan_shell_casing_drop_01.wav` | `SC1.wav` | PCM16 5,588 Hz St | `1.19 s` | One-shot | Heavy spent brass shell casing clatter (01) |
| `clan_shell_casing_drop_02.wav` | `SC2.wav` | PCM16 9,070 Hz St | `1.22 s` | One-shot | Heavy spent brass shell casing clatter (02) |
| `clan_shell_casing_drop_03.wav` | `SC3.wav` | PCM16 10,023 Hz St | `1.45 s` | One-shot | Heavy spent brass shell casing clatter (03) |
| `clan_shell_casing_drop_04.wav` | `SC4.wav` | PCM16 10,866 Hz St | `0.88 s` | One-shot | Spent shell casing clink (04) |
| `clan_shell_casing_drop_05.wav` | `SC5.wav` | PCM16 15,763 Hz St | `0.76 s` | One-shot | Spent shell casing clink (05) |
| `clan_shell_casing_drop_06.wav` | `SC6.wav` | PCM16 13,234 Hz St | `2.10 s` | One-shot | Rolling shell casing rattle (06) |
| `clan_shell_casing_drop_07.wav` | `SC7.wav` | PCM16 18,552 Hz St | `0.93 s` | One-shot | Spent shell casing clink (07) |
| `clan_shell_casing_drop_08.wav` | `SC8.wav` | PCM16 10,866 Hz St | `1.70 s` | One-shot | Spent shell casing clatter (08) |
| `clan_shell_casing_drop_09.wav` | `SC9.wav` | PCM16 18,863 Hz St | `0.93 s` | One-shot | Spent shell casing clink (09) |
| `clan_system_activation_loop_01.wav` | `Utilities-Mine or System activation-05.wav` | PCM16 52,406 Hz St | `5.58 s` | Loop | Weapon power-up / reactor/charge utility hum (01) |
| `clan_system_activation_loop_02.wav` | `Utilities-Mine or System activation-06.wav` | PCM16 48,774 Hz St | `4.51 s` | Loop | Weapon power-up / utility hum (02) |
| `clan_system_activation_loop_03.wav` | `Utilities-Mine or System activation-07.wav` | PCM16 52,406 Hz St | `4.43 s` | Loop | Weapon power-up / utility hum (03) |

---

## 5. Inner Sphere Weapons Catalog (`Models/Audio/Weapons/InnerSphere/`, 76 Unique Files)

> [!NOTE]
> Five files in the original `IS nuova cartella/` folder (`relaod.wav`, `relaod_2.wav`, `relaod_3.wav`, `Rotaryshell.wav`, `rotary_jammed_FX.wav`) were MD5-identical (`F1D3B3B8`) to `CannonReload2.wav` and were consolidated into **`is_cannon_reload_breech.wav`**.

### 5.1 Autocannons, Rotary & LB-X Ballistics (17 Files)

| Catalog Filename | Original Filename | Format | Duration | Role | Recommended Use |
|---|---|---|---:|---|---|
| `is_ac2_fire_01.wav` | `AC2_1.wav` | PCM16 44,100 Hz St | `1.64 s` | One-shot | Light AC/2 or quad-AA rapid round (variant 1) |
| `is_ac2_fire_02.wav` | `AC2_2.wav` | PCM16 44,100 Hz St | `1.77 s` | One-shot | Light AC/2 or quad-AA rapid round (variant 2) |
| `is_ac5_fire.wav` | `AC5.wav` | PCM16 44,100 Hz St | `1.02 s` | One-shot | Standard IS AC/5 *(Partisan 30mm quad-autocannon rounds)* |
| `is_ac10_fire_01.wav` | `AC10.wav` | PCM16 44,100 Hz St | `1.23 s` | One-shot | Standard IS AC/10 cannon shot (variant 1) |
| `is_ac10_fire_02.wav` | `IS AC10.wav` | PCM16 44,100 Hz St | `2.59 s` | One-shot | Heavy resonant IS AC/10 shot (variant 2) |
| `is_ac10_fire_heavy_03.wav` | `AC10_3.wav` | PCM16 44,100 Hz St | `5.05 s` | One-shot | AC/10 long metallic echo discharge |
| `is_ac20_fire.wav` | `AC20.wav` | PCM16 44,100 Hz St | `2.29 s` | One-shot | Massive IS AC/20 siege cannon *(Atlas BattleMech AC/20)* |
| `is_heavy_ballistic_cannon_fire.wav` | `balljune3_2.wav` | PCM16 44,100 Hz St | `2.15 s` | One-shot | Heavy ballistic cannon / artillery shot |
| `is_uac2_fire.wav` | `UAC1.wav` | PCM16 44,100 Hz St | `0.73 s` | One-shot | Ultra AC/2 punchy snap |
| `is_uac5_fire.wav` | `UAC5_new.wav` | PCM16 44,100 Hz St | `1.38 s` | One-shot | Ultra AC/5 rapid twin-tap |
| `is_uac10_fire.wav` | `UAC10_new.wav` | PCM16 44,100 Hz St | `1.45 s` | One-shot | Ultra AC/10 heavy twin-tap |
| `is_uac20_fire.wav` | `UAC20_new.wav` | PCM16 44,100 Hz St | `2.29 s` | One-shot | Ultra AC/20 massive breech slam |
| `is_rac5_fire.wav` | `RAC5.wav` | PCM16 44,100 Hz St | `1.13 s` | One-shot | Rotary AC/5 high-cadence shot — layer with `is_rac_barrel_spin_loop.wav` |
| `is_rac_barrel_spin_loop.wav` | `RAC_Spin2.wav` | PCM16 44,100 Hz St | `4.85 s` | Loop | Continuous electric rotary barrel whir |
| `is_lbx10_fire.wav` | `LBX10.wav` | PCM16 44,100 Hz St | `2.22 s` | One-shot | IS LB 10-X cluster cannon |
| `is_lbx20_fire_01.wav` | `LB20.wav` | PCM16 44,100 Hz St | `3.19 s` | One-shot | IS LB 20-X heavy blast *(layered under Atlas AC/20)* |
| `is_lbx20_fire_02.wav` | `sfx_lbx20_usfire.wav` | PCM16 22,050 Hz Mono | `3.95 s` | One-shot | Alternate LB 20-X thunder |

### 5.2 Gauss & Heavy Gauss Rifles (7 Files)

| Catalog Filename | Original Filename | Format | Duration | Role | Recommended Use |
|---|---|---|---:|---|---|
| `is_gauss_charge_start.wav` | `gausscharge1_sept6.wav` | PCM16 32,000 Hz St | `1.06 s` | Charge Start | Gauss / Spinal MAC capacitor charge initiation |
| `is_gauss_charge_hold_loop.wav` | `gausshold2_sept6.wav` | PCM16 32,000 Hz St | `1.98 s` | Loop | Sustained Gauss charge hold loop |
| `is_gauss_discharge.wav` | `gaussdischarge1_sept6.wav` | PCM16 32,000 Hz St | `1.03 s` | One-shot | Railgun electromagnetic coil fire transient |
| `is_gauss_sonic_boom.wav` | `GAUSS2.wav` | PCM16 44,100 Hz St | `4.69 s` | One-shot | Long supersonic Gauss crack & valley echo |
| `is_gauss_projectile_flight.wav` | `Gauss Sweet 1.wav` | PCM16 44,100 Hz St | `1.59 s` | Sweetener | High-speed nickel-iron slug flight zip |
| `is_heavy_gauss_fire.wav` | `Guass_Heavy_Fire2_TP.wav` | PCM16 44,100 Hz St | `6.35 s` | One-shot | Colossal Heavy Gauss / Avenger Spinal MAC detonation core |
| `is_heavy_gauss_cooldown_tail.wav` | `Gauss_HeavyCooldown.wav` | PCM16 44,100 Hz St | `4.03 s` | Tail | Post-fire Heavy Gauss / Spinal MAC capacitor bleed & magnetic cool-down |

### 5.3 PPCs & Capacitors (6 Files)

| Catalog Filename | Original Filename | Format | Duration | Role | Recommended Use |
|---|---|---|---:|---|---|
| `is_light_ppc_fire.wav` | `L_PPC.wav` | PCM16 44,100 Hz St | `1.93 s` | One-shot | Light PPC snappy ion discharge |
| `is_snub_ppc_fire.wav` | `Snub_PPC2.wav` | PCM16 44,100 Hz St | `2.50 s` | One-shot | Snub-Nose PPC close-range wide plasma crack |
| `is_ppc_fire.wav` | `New PPC.wav` | PCM16 44,100 Hz St | `2.53 s` | One-shot | Standard IS PPC discharge |
| `is_heavy_ppc_fire.wav` | `HPPC 2.0.wav` | PCM16 44,100 Hz St | `3.30 s` | One-shot | Heavy PPC booming ion thunder |
| `is_ppc_fire_internal.wav` | `ppc_internal4.wav` | PCM16 44,100 Hz St | `1.02 s` | One-shot | Muffled internal PPC thump |
| `is_ppc_capacitor_recharge.wav` | `PPC_Recharge.wav` | PCM16 34,653 Hz St | `3.54 s` | Tail / Charge | Rising PPC capacitor recharge whine post-shot |

### 5.4 Lasers, Binary Lasers & X-Pulse Lasers (15 Files)

| Catalog Filename | Original Filename | Format | Duration | Role | Recommended Use |
|---|---|---|---:|---|---|
| `is_large_laser_fire.wav` | `IS Laser Large.wav` | PCM16 44,100 Hz St | `1.43 s` | One-shot | IS Large Laser / Sparrowhawk Twin Heavy Nose Laser |
| `is_medium_laser_fire_01.wav` | `IS Laser Medium.wav` | PCM16 44,100 Hz St | `1.43 s` | One-shot | IS Medium Laser *(Atlas & Sparrowhawk wing lasers)* |
| `is_medium_laser_fire_02.wav` | `Mediumlaser_update.wav` | PCM16 44,100 Hz St | `1.58 s` | One-shot | Updated IS Medium Laser (variant 2) |
| `is_er_medium_laser_fire.wav` | `ERML.wav` | PCM16 44,100 Hz St | `1.07 s` | One-shot | Bright crisp ER Medium Laser |
| `is_heavy_medium_laser_fire.wav` | `sfx_hvlasermed_usfire.wav` | PCM16 22,050 Hz Mono | `1.33 s` | One-shot | Heavy-output Medium Laser burn |
| `is_beam_laser_burn.wav` | `a_mLHcCCWi.wav` | PCM16 32,062 Hz St | `1.49 s` | One-shot | Focused cutting laser beam |
| `is_binary_laser_fire_01.wav` | `binary better.wav` | PCM16 48,000 Hz St | `3.24 s` | One-shot | Binary Laser Cannon heavy twin-core beam (variant 1) |
| `is_binary_laser_fire_02.wav` | `binaryyyyyy.wav` | PCM16 48,000 Hz St | `6.40 s` | One-shot | Binary Laser Cannon extended burn (variant 2) |
| `is_medium_pulse_laser_fire.wav` | `ISMPLNEW.wav` | PCM16 44,100 Hz St | `0.92 s` | One-shot | IS Medium Pulse Laser rapid burst |
| `is_pulse_laser_fire.wav` | `Pulse_update.wav` | PCM16 32,000 Hz St | `1.01 s` | One-shot | General IS Pulse Laser burst |
| `is_large_pulse_laser_internal.wav` | `Pulse IS INT large.wav` | PCM16 44,100 Hz St | `0.81 s` | One-shot | Internal Large Pulse Laser hum |
| `is_laser_internal.wav` | `Laser INT IS.wav` | PCM16 44,100 Hz St | `1.23 s` | One-shot | Internal IS laser beam layer |
| `is_large_xpulse_laser_fire.wav` | `LARGE X PLUSE_MIX-St.wav` | PCM16 48,000 Hz St | `1.24 s` | One-shot | Extended-Range Large Pulse Laser |
| `is_medium_xpulse_laser_fire.wav` | `MED X PLUSE_MIX-St.wav` | PCM16 48,000 Hz St | `0.74 s` | One-shot | Extended-Range Medium Pulse Laser |
| `is_small_xpulse_laser_fire.wav` | `SMALL X PLUSE_MIX-St.wav` | PCM16 48,000 Hz St | `1.16 s` | One-shot | Small X-Pulse Laser *(Avenger rapid Point Defense cannon bursts)* |

### 5.5 LRMs, MRMs, SRMs & Rocket Flight Loops (13 Files)

| Catalog Filename | Original Filename | Format | Duration | Role | Recommended Use |
|---|---|---|---:|---|---|
| `is_lrm_salvo_01.wav` | `IS LRM 1.wav` | PCM16 44,100 Hz St | `3.14 s` | One-shot | Long-Range Missile ripple salvo (variant 1) |
| `is_lrm_salvo_02.wav` | `IS LRM 2.wav` | PCM16 44,100 Hz St | `3.44 s` | One-shot | Long-Range Missile ripple salvo (variant 2) |
| `is_lrm_salvo_03.wav` | `IS LRM 3.wav` | PCM16 44,100 Hz St | `3.23 s` | One-shot | Long-Range Missile ripple salvo (variant 3) |
| `is_mrm_salvo_01.wav` | `MRM1.wav` | PCM16 44,100 Hz St | `1.81 s` | One-shot | Medium-Range Missile rapid salvo (variant 1) |
| `is_mrm_salvo_02.wav` | `MRM2.wav` | PCM16 44,100 Hz St | `1.77 s` | One-shot | Medium-Range Missile rapid salvo (variant 2) |
| `is_mrm_salvo_03.wav` | `MRM3.wav` | PCM16 44,100 Hz St | `1.91 s` | One-shot | Medium-Range Missile rapid salvo (variant 3) |
| `is_srm_salvo.wav` | `SRM_NEW2.wav` | PCM16 44,100 Hz St | `2.92 s` | One-shot | Short-Range Missile salvo *(Atlas SRM-6 / Avenger VLS)* |
| `is_missile_salvo_short.wav` | `missiles.wav` | PCM16 44,100 Hz St | `1.61 s` | One-shot | Compact 4-tube missile volley |
| `is_missile_salvo_long.wav` | `missiles_2.wav` | PCM16 44,100 Hz St | `4.59 s` | One-shot | Extended multi-rack missile ripple |
| `is_missile_launch_internal_01.wav` | `missilefire_internal6.wav` | PCM16 44,100 Hz St | `0.78 s` | One-shot | Missile rack ignition thump (variant 1) |
| `is_missile_launch_internal_02.wav` | `missilefire_internal10.wav` | PCM16 44,100 Hz St | `0.64 s` | One-shot | Missile rack ignition thump (variant 2) |
| `is_rocket_passby.wav` | `SW01_Weapons_Projectiles_GenericRocket_PassBy_VAR_01 3 0 0.wav` | PCM16 44,100 Hz St | `1.11 s` | One-shot | Missile / Arrow IV terminal dive pass-by whoosh |
| `is_rocket_flight_trail_loop.wav` | `SW01_Weapons_Projectiles_GenericRocket_TrailLoop_VAR_01 0 0 0.wav` | PCM16 44,100 Hz St | `6.55 s` | Loop | Continuous solid-rocket sustainer burn *(Arrow IV aerial chase)* |

### 5.6 Machine Guns, Rotary Minigun, AMS, Flamers, Reloads & Utilities (18 Files)

| Catalog Filename | Original Filename | Format | Duration | Role | Recommended Use |
|---|---|---|---:|---|---|
| `is_mg_fire_loop.wav` | `IS MG.wav` | PCM16 44,100 Hz St | `3.61 s` | Loop | Continuous MG fire — end with `is_mg_fire_tail.wav` |
| `is_mg_muffled_loop_01.wav` | `C_MG1 Muffle.wav` | PCM16 44,100 Hz St | `1.48 s` | Loop | Muffled/distant MG fire loop (variant 1) |
| `is_mg_muffled_loop_02.wav` | `C_MG3 Muffle.wav` | PCM16 44,100 Hz St | `1.53 s` | Loop | Muffled/distant MG fire loop (variant 2) |
| `is_mg_fire_tail.wav` | `machinegunfiretail.wav` | PCM16 44,100 Hz St | `0.88 s` | Tail | Crisp MG / AMS burst stop echo tail |
| `is_rotary_minigun_start.wav` | `Future Weapons 2 - Electro Gun - minigun_start_2.wav` | PCM16 56,765 Hz St | `1.71 s` | Start | GAU-20 / Electro Minigun barrel spin-up & burst start |
| `is_rotary_minigun_loop.wav` | `Future Weapons 2 - Electro Gun - minigun_loop_2.wav` | PCM16 58,218 Hz St | `1.78 s` | Loop | GAU-20 / Electro Minigun sustained high-RPM loop |
| `is_rotary_minigun_tail.wav` | `Future Weapons 2 - Electro Gun - minigun_stop_2.wav` | PCM16 55,312 Hz St | `2.14 s` | Tail | GAU-20 / Electro Minigun spin-down tail |
| `is_ams_ballistic_loop.wav` | `AMS3.wav` | PCM16 37,678 Hz St | `0.69 s` | Loop | Ballistic AMS / CIWS close-in burst loop *(Atlas AMS)* |
| `is_ams_ballistic_thirdperson_loop.wav` | `amsTP.wav` | PCM16 38,962 Hz St | `0.69 s` | Loop | Exterior/3rd-person AMS CIWS layer |
| `is_ams_laser_loop.wav` | `laserams.wav` | PCM16 44,100 Hz St | `0.87 s` | Loop | Laser AMS burst loop |
| `is_flamer_loop.wav` | `Flamer2.wav` | PCM16 34,466 Hz St | `2.07 s` | Loop | Continuous flamer jet — end with `is_flamer_tail.wav` |
| `is_flamer_tail.wav` | `FlamerStop.wav` | PCM16 33,825 Hz St | `0.32 s` | Tail | Flamer shutoff puff |
| `is_cannon_reload_breech.wav` | `CannonReload2.wav` *(also consolidated `relaod*.wav`, `Rotaryshell.wav`, `rotary_jammed_FX.wav`)* | PCM16 44,100 Hz St | `2.12 s` | One-shot | Heavy ballistic cannon breech cycle & shell load |
| `is_missile_reload.wav` | `lrm_srm_reload.wav` | PCM16 44,100 Hz St | `1.57 s` | One-shot | Missile rack hydraulic reload click |
| `is_shell_eject.wav` | `eject.wav` | PCM16 44,100 Hz St | `0.78 s` | One-shot | Autocannon spent casing ejection snap |
| `is_turret_slew_servo.wav` | `turret9.wav` | PCM16 44,100 Hz St | `1.65 s` | One-shot / Loop | Electric-hydraulic turret rotation servo *(Partisan AA turret slew)* |
| `is_system_activation_loop_01.wav` | `Utilities-Mine or System activation-05.wav` | PCM16 52,406 Hz St | `5.58 s` | Loop | Weapon capacitor / Spinal MAC activation charge hum (01) |
| `is_system_activation_loop_02.wav` | `Utilities-Mine or System activation-07.wav` | PCM16 52,406 Hz St | `4.43 s` | Loop | Weapon capacitor / activation charge hum (02) |

---

## 6. Spacecraft Weapons Catalog (`Models/Audio/Weapons/Spacecraft/`, 34 Files)

| Catalog Filename | Original File | Format | Duration | Role | Recommended Use |
|---|---|---|---:|---|---|
| `space_bomb_launch.wav` | `BOMBFIRE.WAV` | PCM16 22,050 Hz Mono | `1.62 s` | One-shot | Proton / heavy space bomb bay drop & ignition |
| `chaff_countermeasure_loop.wav` | `CHAFFLOOP.WAV` | PCM16 11,025 Hz Mono | `0.62 s` | Loop | Decoy chaff cloud static hiss loop (PCM16 standardized) |
| `chaff_countermeasure_start.wav` | `CHAFFSTART.WAV` | PCM16 11,025 Hz Mono | `1.32 s` | Start | Chaff dispenser burst discharge start (PCM16 standardized) |
| `decoy_beam_fire.wav` | `DECOYFIRE.WAV` | PCM16 22,050 Hz Mono | `1.46 s` | One-shot | Sensor decoy projector pulse discharge |
| `decoy_beam_loop.wav` | `DECOYLOOP.WAV` | PCM16 22,050 Hz Mono | `0.74 s` | Loop | Active sensor decoy modulation loop |
| `superlaser_energy_pulse.wav` | `DSENERGYPULSE.WAV` | PCM16 22,050 Hz Mono | `1.23 s` | One-shot | Capital superlaser / axial energy condenser pulse |
| `heavy_laser_internal.wav` | `DSLASERINT.WAV` | PCM16 22,050 Hz Mono | `1.38 s` | One-shot | Heavy emplacement laser cockpit-internal blast |
| `heavy_tractor_beam_loop.wav` | `DSTRACTORBEAM.WAV` | PCM16 22,050 Hz Mono | `1.66 s` | Loop | Capital starship heavy tractor projector loop |
| `energy_beam_fire.wav` | `ENERGYFIRE.WAV` | PCM16 22,050 Hz Mono | `1.24 s` | One-shot | Sustained particle / energy beam projector fire |
| `energy_beam_loop_01.wav` | `ENERGYLOOP1.WAV` | PCM16 22,050 Hz Mono | `0.72 s` | Loop | Active energy beam hum loop (variant 1) |
| `energy_beam_loop_02.wav` | `ENERGYLOOP2.WAV` | PCM16 22,050 Hz Mono | `1.30 s` | Loop | Active energy beam hum loop (variant 2) |
| `countermeasure_flare_fire.wav` | `FLAREFIRE.WAV` | PCM16 22,050 Hz Mono | `1.43 s` | One-shot | IR countermeasure flare ejection pop & sizzle |
| `ion_cannon_fire.wav` | `IONCANNON.WAV` | PCM16 22,050 Hz Mono | `0.96 s` | One-shot | Fighter ion cannon disabling pulse |
| `ion_cannon_starship_fire.wav` | `IONCANNONSTARSHIP.WAV` | PCM16 22,050 Hz Mono | `1.78 s` | One-shot | Corvette/frigate ion cannon salvo |
| `ion_cannon_turbo_fire.wav` | `IONCANNONTURBO.WAV` | PCM16 22,050 Hz Mono | `2.32 s` | One-shot | Capital heavy ion battery discharge |
| `ecm_jammer_fire.wav` | `JAMFIRE.WAV` | PCM16 22,050 Hz Mono | `2.16 s` | One-shot | Electronic countermeasures jammer sweep burst |
| `ecm_jammer_hit_loop.wav` | `JAMHITLOOP.WAV` | PCM16 22,050 Hz Mono | `0.52 s` | Loop | Jammed sensor interference crackle loop |
| `ecm_jammer_lock.wav` | `JAMLOCK.WAV` | PCM16 22,050 Hz Mono | `0.89 s` | One-shot | ECM lock-on disruption warble |
| `ecm_jammer_loop.wav` | `JAMLOOP.WAV` | PCM16 22,050 Hz Mono | `2.00 s` | Loop | Continuous radar jamming noise bed |
| `mag_pulse_warhead_fire.wav` | `MAGPULSEFIRE.WAV` | PCM16 22,050 Hz Mono | `0.96 s` | One-shot | EMP / mag-pulse torpedo launch |
| `concussion_missile_fire.wav` | `MISSILEFIRE.WAV` | PCM16 22,050 Hz Mono | `1.33 s` | One-shot | Spacecraft concussion missile launch whoosh |
| `ordnance_rearm_heavy.wav` | `REARMBIG.WAV` | PCM16 22,050 Hz Mono | `1.14 s` | One-shot | Heavy capital/bomber ordnance bay rearm |
| `ordnance_rearm_light.wav` | `REARMSMALL.WAV` | PCM16 22,050 Hz Mono | `0.57 s` | One-shot | Fighter ordnance rack rearm click & clunk |
| `ordnance_reload_heavy.wav` | `RELOADBIG.WAV` | PCM16 22,050 Hz Mono | `1.02 s` | One-shot | Heavy launcher magazine reload cycling |
| `ordnance_reload_light.wav` | `RELOADSMALL.WAV` | PCM16 22,050 Hz Mono | `1.05 s` | One-shot | Light launcher tube reload click |
| `heavy_rocket_fire.wav` | `ROCKETFIRE.WAV` | PCM16 22,050 Hz Mono | `1.04 s` | One-shot | Heavy unguided space rocket ignition |
| `proton_torpedo_fire.wav` | `TORPEDOFIRE.WAV` | PCM16 22,050 Hz Mono | `1.99 s` | One-shot | Proton torpedo tube launch & shriek |
| `tractor_beam_fire.wav` | `TRACTORFIRE.WAV` | PCM16 22,050 Hz Mono | `2.38 s` | One-shot | Tractor beam projector engage sweep |
| `tractor_hull_groan_01.wav` | `TRACTORGROAN1.WAV` | PCM16 22,050 Hz Mono | `2.82 s` | One-shot | Hull structural stress groan under tractor beam (variant 1) |
| `tractor_hull_groan_02.wav` | `TRACTORGROAN2.WAV` | PCM16 22,050 Hz Mono | `3.46 s` | One-shot | Hull structural stress groan under tractor beam (variant 2) |
| `tractor_hull_groan_03.wav` | `TRACTORGROAN3.WAV` | PCM16 22,050 Hz Mono | `1.41 s` | One-shot | Hull structural stress groan under tractor beam (variant 3) |
| `tractor_beam_hit.wav` | `TRACTORHIT.WAV` | PCM16 22,050 Hz Mono | `1.73 s` | One-shot | Tractor beam grapple lock impact |
| `tractor_beam_lock_loop.wav` | `TRACTORLOCK.WAV` | PCM16 22,050 Hz Mono | `1.17 s` | Loop | Tractor beam held target thrumming loop |
| `tractor_beam_loop.wav` | `TRACTORLOOP.WAV` | PCM16 22,050 Hz Mono | `1.17 s` | Loop | Active tractor beam emitter loop |

---

## 7. Propulsion & Thrusters Catalog (`Models/Audio/Propulsion/`, 8 Files)

| Catalog Filename | Original File | Format | Duration | Role | Recommended Use |
|---|---|---|---:|---|---|
| `starship_engine_wash_loop.wav` | `ENGINEWASH.WAV` | PCM16 22,050 Hz Mono | `2.09 s` | Loop | Starship close-pass / sub-light exhaust wash bed |
| `capital_drive_engine_loop.wav` | `IMPERIALSENGINELOOP.WAV` | PCM16 22,050 Hz Mono | `2.56 s` | Loop | Capital warship heavy thruster interior loop |
| `shuttle_blastoff.wav` | `IMPERIALSHUTTLEBLASTOFF.WAV` | PCM16 22,050 Hz Mono | `5.85 s` | One-shot | Shuttle / dropship vertical liftoff thruster blast |
| `shuttle_engine_shutdown.wav` | `IMPERIALSHUTTLESHUTDOWN.WAV` | PCM16 22,050 Hz Mono | `8.31 s` | Tail | Shuttle / dropship landing engine power-down tail |
| `shuttle_takeoff.wav` | `IMPERIALSHUTTLETAKEOFF.WAV` | PCM16 22,050 Hz Mono | `3.64 s` | One-shot | Shuttle / dropship thruster ignition takeoff |
| `freighter_takeoff_spool.wav` | `MFTAKEOFF.WAV` | PCM16 22,050 Hz Mono | `13.54 s` | One-shot | Heavy freighter / corellian drive spool-up takeoff |
| `reactor_drive_accel.wav` | `DSACCELERATION.WAV` | PCM16 22,050 Hz Mono | `1.51 s` | One-shot | High-output reactor / trench drive acceleration sweep |
| `reactor_drive_decel.wav` | `DSDECELERATION.WAV` | PCM16 22,050 Hz Mono | `2.22 s` | One-shot | High-output reactor / sub-light drive deceleration sweep |

---

## 8. Additional Explosions Catalog (`Models/Audio/Explosions/`, 8 New + 16 Core = 24 Files)

| Catalog Filename | Original File | Format | Duration | Role | Recommended Use |
|---|---|---|---:|---|---|
| `explosion_cinema_deep.wav` | `explosion.wav` | PCM16 44,100 Hz Stereo | `4.93 s` | One-shot | Deep wide-stereo cinematic concussion explosion |
| `explosion_heavy_blast_01.wav` | `explosion_1.wav` | PCM16 22,050 Hz Mono | `8.84 s` | One-shot | Massive high-energy fireball blast (variant 1) |
| `explosion_heavy_blast_02.wav` | `explosion_2.wav` | PCM16 22,050 Hz Mono | `6.86 s` | One-shot | Massive high-energy fireball blast (variant 2) |
| `explosion_heavy_blast_03.wav` | `explosion_3.wav` | PCM16 22,050 Hz Mono | `4.11 s` | One-shot | Massive high-energy fireball blast (variant 3) |
| `reactor_core_detonation_01.wav` | `DSCOREEXPLOSION1.WAV` | PCM16 22,050 Hz Mono | `6.13 s` | One-shot | Cataclysmic main reactor breach detonation (variant 1, `ReactorBreachDetonation`) |
| `reactor_core_detonation_02.wav` | `DSCOREEXPLOSION2.WAV` | PCM16 22,050 Hz Mono | `2.92 s` | One-shot | Cataclysmic main reactor breach detonation (variant 2) |
| `reactor_core_detonation_03.wav` | `DSCOREEXPLOSION3.WAV` | PCM16 22,050 Hz Mono | `4.50 s` | One-shot | Cataclysmic main reactor breach detonation (variant 3) |
| `reactor_rolling_explosion.wav` | `DSROLLEXPLOSION.WAV` | PCM16 22,050 Hz Mono | `3.94 s` | One-shot | Sustained rolling secondary reactor detonation shockwave (`ReactorBreachDetonation`) |

---

## 9. Impacts & Collisions Catalog (`Models/Audio/Impacts/`, 24 Files)

| Catalog Filename | Original File | Format | Duration | Role | Recommended Use |
|---|---|---|---:|---|---|
| `hull_collision_01.wav` | `COLLISION1.WAV` | PCM16 22,050 Hz Mono | `0.86 s` | One-shot | Heavy hull-to-hull / asteroid scraping collision (variant 1) |
| `hull_collision_02.wav` | `COLLISION2.WAV` | PCM16 22,050 Hz Mono | `1.30 s` | One-shot | Heavy hull-to-hull / ground collision crunch (variant 2) |
| `metal_crash_01.wav` | `crash_1.wav` | PCM16 44,100 Hz Stereo | `0.97 s` | One-shot | Sharp metallic airframe / vehicle crash impact (variant 1) |
| `metal_crash_02.wav` | `crash_2.wav` | PCM16 44,100 Hz Stereo | `3.09 s` | One-shot | Multi-stage shattering metal crash (variant 2) |
| `metal_crash_03.wav` | `crash_3.wav` | PCM16 44,100 Hz Stereo | `5.80 s` | One-shot | Extended heavy debris & metal wrecking crash (variant 3) |
| `reactor_core_hit_01.wav` | `DSHITCORE1.WAV` | PCM16 22,050 Hz Mono | `2.20 s` | One-shot | Deep internal reactor / bulkhead penetration hit (variant 1) |
| `reactor_core_hit_02.wav` | `DSHITCORE2.WAV` | PCM16 22,050 Hz Mono | `2.51 s` | One-shot | Deep internal reactor / bulkhead penetration hit (variant 2) |
| `hull_impact_01.wav` | `HITHULL1.WAV` | PCM16 22,050 Hz Mono | `0.86 s` | One-shot | Armored hull ordnance / kinetic strike (`HullImpactHit`, variant 1) |
| `hull_impact_02.wav` | `HITHULL2.WAV` | PCM16 22,050 Hz Mono | `1.16 s` | One-shot | Armored hull ordnance / kinetic strike (`HullImpactHit`, variant 2) |
| `hull_impact_03.wav` | `HITHULL3.WAV` | PCM16 22,050 Hz Mono | `1.07 s` | One-shot | Armored hull ordnance / kinetic strike (`HullImpactHit`, variant 3) |
| `cockpit_instruments_hit_01.wav` | `HITINSTRUMENTS1.WAV` | PCM16 22,050 Hz Mono | `0.74 s` | One-shot | Cockpit console overload / spark hit (variant 1) |
| `cockpit_instruments_hit_02.wav` | `HITINSTRUMENTS2.WAV` | PCM16 22,050 Hz Mono | `0.96 s` | One-shot | Cockpit console overload / spark hit (variant 2) |
| `shield_impact_01.wav` | `HITSHIELD1.WAV` | PCM16 22,050 Hz Mono | `1.26 s` | One-shot | Energy shield absorption / deflection flash (variant 1) |
| `shield_impact_02.wav` | `HITSHIELD2.WAV` | PCM16 22,050 Hz Mono | `1.44 s` | One-shot | Energy shield absorption / deflection flash (variant 2) |
| `shield_impact_03.wav` | `HITSHIELD3.WAV` | PCM16 22,050 Hz Mono | `1.53 s` | One-shot | Energy shield absorption / deflection flash (variant 3) |
| `system_damage_hit_01.wav` | `HITSYSTEM1.WAV` | PCM16 22,050 Hz Mono | `1.18 s` | One-shot | Subsystem critical impact & short-circuit hit (variant 1) |
| `system_damage_hit_02.wav` | `HITSYSTEM2.WAV` | PCM16 22,050 Hz Mono | `1.11 s` | One-shot | Subsystem critical impact & short-circuit hit (variant 2) |
| `ion_hull_impact_01.wav` | `IONIMPACTHULL1.WAV` | PCM16 22,050 Hz Mono | `1.20 s` | One-shot | Ion cannon hull electrical surge hit (variant 1) |
| `ion_hull_impact_02.wav` | `IONIMPACTHULL2.WAV` | PCM16 22,050 Hz Mono | `1.36 s` | One-shot | Ion cannon hull electrical surge hit (variant 2) |
| `laser_hull_impact.wav` | `LASERIMPACTHULL1.WAV` | PCM16 22,050 Hz Mono | `0.64 s` | One-shot | Light/fighter laser hull scorch impact |
| `turbolaser_hull_impact.wav` | `LASERTURBOIMPACTHULL1.WAV` | PCM16 22,050 Hz Mono | `0.93 s` | One-shot | Heavy turbolaser armor hull strike |
| `shield_deflect_external_01.wav` | `OTHERSHIELD1.WAV` | PCM16 22,050 Hz Mono | `0.62 s` | One-shot | External ship deflector shield splash (variant 1) |
| `shield_deflect_external_02.wav` | `OTHERSHIELD2.WAV` | PCM16 22,050 Hz Mono | `0.62 s` | One-shot | External ship deflector shield splash (variant 2) |
| `foliage_tree_impact.wav` | `treehit.wav` | PCM16 44,100 Hz Stereo | `0.64 s` | One-shot | Woodland / swamp timber and foliage impact crunch |

---

## 10. Cockpit UI, Radar & Alarms Catalog (`Models/Audio/CockpitUI/`, 47 Files)

| Catalog Filename | Original File | Format | Duration | Role | Recommended Use |
|---|---|---|---:|---|---|
| `alarm_general.wav` | `ALARM.WAV` | PCM16 22,050 Hz Mono | `0.37 s` | One-shot | General cockpit master caution alert |
| `alarm_pulse_01.wav` | `ALARM00.WAV` | PCM16 22,050 Hz Mono | `0.26 s` | One-shot | Cockpit warning pulse chirp (variant 1) |
| `alarm_pulse_02.wav` | `ALARM03.WAV` | PCM16 22,050 Hz Mono | `0.18 s` | One-shot | Cockpit warning pulse chirp (variant 2) |
| `alarm_danger.wav` | `ALARMDANGER.WAV` | PCM16 22,050 Hz Mono | `0.21 s` | One-shot | Critical reactor / hull danger tone (`ReactorOverloadAlarm`) |
| `alarm_eject_loop.wav` | `ALARMEJECT.WAV` | PCM16 22,050 Hz Mono | `1.89 s` | Loop | Repeated bailout / eject klaxon alert |
| `alarm_ejected_chime.wav` | `ALARMEJECTED.WAV` | PCM16 22,050 Hz Mono | `0.34 s` | One-shot | Ejection sequence confirmed warning beep |
| `alarm_missile_01.wav` | `ALARMMISSILE1.WAV` | PCM16 22,050 Hz Mono | `0.61 s` | One-shot | Incoming missile lock warning alert (`AtlasMissileWarning`, variant 1) |
| `alarm_missile_02.wav` | `ALARMMISSILE2.WAV` | PCM16 22,050 Hz Mono | `0.12 s` | One-shot | Incoming missile lock warning chirp (`AtlasMissileWarning`, variant 2) |
| `alarm_missile_03.wav` | `ALARMMISSILE3.WAV` | PCM16 22,050 Hz Mono | `0.54 s` | One-shot | Urgent terminal missile approach alarm (`AtlasMissileWarning`, variant 3) |
| `alarm_proximity.wav` | `ALARMPROXIMITY.WAV` | PCM16 22,050 Hz Mono | `0.23 s` | One-shot | Terrain / collision proximity warning chirp |
| `alarm_countdown_01.wav` | `ALARMTIME1.WAV` | PCM16 22,050 Hz Mono | `1.34 s` | One-shot | Timer / mission critical countdown alarm (variant 1) |
| `alarm_countdown_02.wav` | `ALARMTIME2.WAV` | PCM16 22,050 Hz Mono | `0.72 s` | One-shot | Timer / mission critical countdown alarm (variant 2) |
| `cockpit_beep_01.wav` | `BEEP1.WAV` | PCM16 22,050 Hz Mono | `0.06 s` | One-shot | Short crisp cockpit MFD beep (variant 1) |
| `cockpit_beep_02.wav` | `BEEP3.WAV` | PCM16 22,050 Hz Mono | `0.21 s` | One-shot | Two-tone telemetry confirmation beep (variant 2) |
| `switch_button_01.wav` | `BUTTON1.WAV` | PCM16 22,050 Hz Mono | `0.12 s` | One-shot | Physical console push-button press (`HeadlightRelayClick`) |
| `switch_button_02.wav` | `BUTTON2.WAV` | PCM16 22,050 Hz Mono | `0.12 s` | One-shot | Physical console push-button release |
| `switch_relay_click.wav` | `CLICK1.WAV` | PCM16 22,050 Hz Mono | `0.02 s` | One-shot | Crisp electrical toggle / relay snap (`HeadlightRelayClick`) |
| `ui_config_tick.wav` | `CONFIG.WAV` | PCM16 22,050 Hz Mono | `0.02 s` | One-shot | Instrument configuration tick |
| `alarm_danger_loop.wav` | `DANGER-2.WAV` | PCM16 22,050 Hz Mono | `0.46 s` | Loop | Continuous danger / reactor critical klaxon (`ReactorOverloadAlarm`) |
| `homing_beacon_loop.wav` | `HOMINGBEACON.WAV` | PCM16 22,050 Hz Mono | `2.69 s` | Loop | Navigation / distress homing beacon ping |
| `iff_identify_chime.wav` | `IDENTIFY.WAV` | PCM16 22,050 Hz Mono | `0.29 s` | One-shot | IFF transponder target identification chime |
| `ui_info_chime.wav` | `info.wav` | PCM16 44,100 Hz Stereo | `0.28 s` | One-shot | Clean HUD informational notification chime |
| `ui_blip_short.wav` | `JEWEL.WAV` | PCM16 22,050 Hz Mono | `0.02 s` | One-shot | Minimalist radar / UI micro-blip |
| `console_logon_chime.wav` | `LOGONC.WAV` | PCM16 11,025 Hz Mono | `0.67 s` | One-shot | Targeting / flight computer boot chime (PCM16 standardized) |
| `ui_menu_confirm.wav` | `menuhit.wav` | PCM16 22,050 Hz Mono | `0.35 s` | One-shot | UI menu selection confirm click |
| `ui_menu_option.wav` | `menuoption.wav` | PCM16 22,050 Hz Mono | `0.07 s` | One-shot | UI menu cursor step tick |
| `ui_menu_rotate.wav` | `menurotate.wav` | PCM16 44,100 Hz Stereo | `0.42 s` | One-shot | Subtle 3D hangar camera / turntable menu hum |
| `comm_message_incoming.wav` | `MESSAGE4.WAV` | PCM16 10,989 Hz Mono | `2.80 s` | One-shot | Tactical data-link incoming message alert (PCM16 standardized) |
| `comm_radio_chime.wav` | `PLAYERCOMM.WAV` | PCM16 22,050 Hz Mono | `0.62 s` | One-shot | Squadron voice-channel open chime |
| `comm_urgent_alert.wav` | `PLAYERURGENT.WAV` | PCM16 22,050 Hz Mono | `0.36 s` | One-shot | Urgent command-net radio Priority chime |
| `power_level_0.wav` | `SETPOWERLEVEL0.WAV` | PCM16 22,050 Hz Mono | `0.18 s` | One-shot | Shield / engine power allocation notch 0 |
| `power_level_1.wav` | `SETPOWERLEVEL1.WAV` | PCM16 22,050 Hz Mono | `0.10 s` | One-shot | Shield / engine power allocation notch 1 |
| `power_level_2.wav` | `SETPOWERLEVEL2.WAV` | PCM16 22,050 Hz Mono | `0.25 s` | One-shot | Shield / engine power allocation notch 2 |
| `power_level_3.wav` | `SETPOWERLEVEL3.WAV` | PCM16 22,050 Hz Mono | `0.35 s` | One-shot | Shield / engine power allocation notch 3 |
| `power_level_4.wav` | `SETPOWERLEVEL4.WAV` | PCM16 22,050 Hz Mono | `0.44 s` | One-shot | Shield / engine power allocation notch 4 (max) |
| `ui_settings_click.wav` | `SETTINGS.WAV` | PCM16 11,025 Hz Mono | `0.11 s` | One-shot | Cockpit settings switch click (PCM16 standardized) |
| `radio_static_burst.wav` | `STATIC1.WAV` | PCM16 22,050 Hz Mono | `2.51 s` | One-shot | Damaged comms / transmission static squelch |
| `objective_complete_chime.wav` | `SYCOMPLETE.WAV` | PCM16 22,050 Hz Mono | `1.67 s` | One-shot | Mission primary objective completion chime |
| `subgoal_complete_chime.wav` | `SYSUBGOAL.WAV` | PCM16 22,050 Hz Mono | `1.64 s` | One-shot | Waypoint / subgoal completion chime |
| `target_acquire_01.wav` | `TARGET4.WAV` | PCM16 22,050 Hz Mono | `0.28 s` | One-shot | HUD target acquire box chirp (variant 1) |
| `target_acquire_02.wav` | `TARGET5.WAV` | PCM16 11,025 Hz Mono | `0.38 s` | One-shot | HUD target acquire box chirp (variant 2, PCM16 standardized) |
| `target_lined_up_beep.wav` | `TARGETLINEDUP.WAV` | PCM16 22,050 Hz Mono | `0.07 s` | One-shot | Boresight alignment confirmation beep |
| `target_lock_tone.wav` | `TARGETLOCK.WAV` | PCM16 22,050 Hz Mono | `0.27 s` | One-shot | Weapon / missile radar lock achieved tone (`RadarTrackPing`) |
| `target_select_beep.wav` | `TARGETSELECT.WAV` | PCM16 22,050 Hz Mono | `0.09 s` | One-shot | HUD cycle/select target beep |
| `target_track_ping.wav` | `TARGETTRACK.WAV` | PCM16 22,050 Hz Mono | `0.06 s` | One-shot | Active radar tracking sweep ping (`RadarTrackPing`) |
| `console_text_scroll_01.wav` | `TEXT.WAV` | PCM16 22,050 Hz Mono | `0.76 s` | One-shot | Cockpit tactical readout teletype scroll (variant 1) |
| `console_text_scroll_02.wav` | `TEXT-5.WAV` | PCM16 10,989 Hz Mono | `1.80 s` | One-shot | Cockpit tactical readout teletype scroll (variant 2, PCM16 standardized) |

---

## 11. Environmental & Hangar Ambience Catalog (`Models/Audio/Ambience/`, 17 Files)

| Catalog Filename | Original File | Format | Duration | Role | Recommended Use |
|---|---|---|---:|---|---|
| `outdoor_ambient_loop.wav` | `ambient.ogg` | PCM16 22,050 Hz Stereo | `155.00 s` | Loop | Outdoor breeze, foliage & wetland ambience bed (`Arrow4SwampDirector`, transcoded from Ogg Vorbis) |
| `ocean_waves_loop.wav` | `waves.ogg` | PCM16 22,050 Hz Mono | `73.01 s` | Loop | Coastal / ocean surf wave ambience bed (transcoded from Ogg Vorbis) |
| `rain_ambience_loop.wav` | `rain.wav` | PCM16 48,000 Hz Stereo | `6.44 s` | Loop | Steady atmospheric rainfall ambience bed |
| `fire_burn_loop.wav` | `fire.wav` | PCM16 22,050 Hz Mono | `3.86 s` | Loop | Burning wreckage / hull fire crackle loop |
| `interior_hum_01.wav` | `H1.WAV` | PCM16 22,050 Hz Mono | `1.43 s` | Loop | Quiet starship bridge / bulkhead ambient drone |
| `hangar_ambience_00.wav` | `HNGRAMB0.WAV` | PCM16 22,050 Hz Mono | `4.59 s` | Loop | Capital ship hangar bay atmospheric deck ambience |
| `hangar_ambience_01.wav` | `HNGRAMB1.WAV` | PCM16 22,050 Hz Mono | `4.82 s` | One-shot | Hangar PA / distant crane & repair deck chime (1) |
| `hangar_ambience_02.wav` | `HNGRAMB2.WAV` | PCM16 22,050 Hz Mono | `4.28 s` | One-shot | Hangar welder / cargo deck activity bed (2) |
| `hangar_ambience_03.wav` | `HNGRAMB3.WAV` | PCM16 22,050 Hz Mono | `4.33 s` | One-shot | Hangar flight-deck crew & hoist bed (3) |
| `hangar_ambience_04.wav` | `HNGRAMB4.WAV` | PCM16 22,050 Hz Mono | `6.31 s` | One-shot | Hangar distant tool & intercom chatter bed (4) |
| `hangar_ambience_05.wav` | `HNGRAMB5.WAV` | PCM16 22,050 Hz Mono | `3.03 s` | One-shot | Hangar pneumatic hiss & lift bed (5) |
| `hangar_ambience_06.wav` | `HNGRAMB6.WAV` | PCM16 22,050 Hz Mono | `2.40 s` | One-shot | Hangar deck door & cart pass bed (6) |
| `hangar_ambience_07.wav` | `HNGRAMB7.WAV` | PCM16 22,050 Hz Mono | `4.39 s` | One-shot | Hangar docking cradle & servo bed (7) |
| `hangar_ambience_08.wav` | `HNGRAMB8.WAV` | PCM16 22,050 Hz Mono | `4.99 s` | One-shot | Hangar launch bay alert & tech deck bed (8) |
| `hangar_ambience_09.wav` | `HNGRAMB9.WAV` | PCM16 22,050 Hz Mono | `5.01 s` | One-shot | Hangar wide echoing bay ambience bed (9) |
| `lava_sizzle_hit.wav` | `SYHITLAVA.WAV` | PCM16 22,050 Hz Mono | `3.11 s` | One-shot | Thermal / molten slag splash sizzle |
| `steam_sizzle_loop.wav` | `SYSOFTSIZZLE.WAV` | PCM16 22,050 Hz Mono | `4.52 s` | Loop | Damaged coolant / steam line soft hiss loop |

---

## 12. Voices & Droids Catalog (`Models/Audio/VoicesAndDroids/`, 25 Files)

| Catalog Filename | Original File | Format | Duration | Role | Recommended Use |
|---|---|---|---:|---|---|
| `pilot_scream_fall.wav` | `AAAAAA.WAV` | PCM16 11,025 Hz Mono | `1.48 s` | One-shot | Pilot falling / distress yell (PCM16 standardized) |
| `hangar_droid_01.wav` | `HANGARDROID1.WAV` | PCM16 22,050 Hz Mono | `1.85 s` | One-shot | Hangar service droid vocalization (1) |
| `hangar_droid_02.wav` | `HANGARDROID2.WAV` | PCM16 22,050 Hz Mono | `2.01 s` | One-shot | Hangar service droid vocalization (2) |
| `hangar_droid_03.wav` | `HANGARDROID3.WAV` | PCM16 22,050 Hz Mono | `1.14 s` | One-shot | Hangar service droid vocalization (3) |
| `hangar_droid_04.wav` | `HANGARDROID4.WAV` | PCM16 22,050 Hz Mono | `1.18 s` | One-shot | Hangar service droid vocalization (4) |
| `astromech_chirp_01.wav` | `R2A.WAV` | PCM16 10,989 Hz Mono | `0.85 s` | One-shot | Astromech droid short chirp (1, PCM16 standardized) |
| `astromech_chirp_02.wav` | `R2B.WAV` | PCM16 10,989 Hz Mono | `1.04 s` | One-shot | Astromech droid warble (2, PCM16 standardized) |
| `astromech_chirp_03.wav` | `R2C.WAV` | PCM16 10,989 Hz Mono | `0.84 s` | One-shot | Astromech droid acknowledgement chirp (3, PCM16 standardized) |
| `astromech_chirp_04.wav` | `R2D.WAV` | PCM16 10,989 Hz Mono | `0.89 s` | One-shot | Astromech droid confirmation trill (4, PCM16 standardized) |
| `astromech_danger.wav` | `R2DANGER.WAV` | PCM16 22,050 Hz Mono | `1.11 s` | One-shot | Astromech urgent danger squeal |
| `astromech_happy.wav` | `R2HAPPY.WAV` | PCM16 22,050 Hz Mono | `1.54 s` | One-shot | Astromech cheerful celebration whistle |
| `astromech_hit.wav` | `R2HIT.WAV` | PCM16 22,050 Hz Mono | `1.71 s` | One-shot | Astromech stunned electrical shriek on hit |
| `astromech_idle_01.wav` | `R2IDLE1.WAV` | PCM16 22,050 Hz Mono | `0.64 s` | One-shot | Astromech idle chatter (1) |
| `astromech_idle_02.wav` | `R2IDLE2.WAV` | PCM16 22,050 Hz Mono | `0.94 s` | One-shot | Astromech idle chatter (2) |
| `astromech_idle_03.wav` | `R2IDLE3.WAV` | PCM16 22,050 Hz Mono | `1.14 s` | One-shot | Astromech idle chatter (3) |
| `astromech_idle_04.wav` | `R2IDLE4.WAV` | PCM16 22,050 Hz Mono | `1.67 s` | One-shot | Astromech idle chatter (4) |
| `astromech_repair.wav` | `R2REPAIR.WAV` | PCM16 22,050 Hz Mono | `1.00 s` | One-shot | Astromech field repair / arc tool chatter |
| `astromech_warn.wav` | `R2WARN.WAV` | PCM16 22,050 Hz Mono | `1.20 s` | One-shot | Astromech warning warble |
| `cockpit_voice_engine_start.wav` | `voice_enginestart.wav` | PCM16 44,100 Hz Stereo | `1.11 s` | Voice | Cockpit voice callout: engine start |
| `cockpit_voice_engine_stop.wav` | `voice_enginestop.wav` | PCM16 44,100 Hz Stereo | `1.38 s` | Voice | Cockpit voice callout: engine stop |
| `cockpit_voice_hover_off.wav` | `voice_hover off.wav` | PCM16 44,100 Hz Stereo | `1.47 s` | Voice | Cockpit voice callout: hover off |
| `cockpit_voice_hover_on.wav` | `voice_hover on.wav` | PCM16 44,100 Hz Stereo | `1.72 s` | Voice | Cockpit voice callout: hover on |
| `cockpit_voice_rope.wav` | `voice_rope.wav` | PCM16 44,100 Hz Stereo | `1.17 s` | Voice | Cockpit voice callout: hoist / sling rope |
| `cockpit_warn_angle.wav` | `warnangle.wav` | PCM16 44,100 Hz Stereo | `1.76 s` | Voice | Betty warning voice: angle of attack limit |
| `cockpit_warn_pull_up.wav` | `warnpullup.wav` | PCM16 44,100 Hz Stereo | `2.05 s` | Voice | Betty warning voice: terrain pull up |
