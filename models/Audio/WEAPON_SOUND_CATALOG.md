# TDCAD Film Studio Weapon, Mechanical & Vehicle Sound Catalog

Complete catalog of the catalogued, renamed, and PCM16-standardized weapon, mechanical actuator, structural damage, BattleMech, and tank audio assets under `Models/Audio/Weapons/`, `Models/Audio/Mechanical/`, and `Models/Audio/Vehicles/`.

> [!NOTE]
> **Provenance & License:**
> - **`Models/Audio/Weapons/Clan/`** (99 files) and **`Models/Audio/Weapons/InnerSphere/`** (76 unique files; 5 byte-identical duplicates of `is_cannon_reload_breech.wav` were removed) originate from the free / Creative Commons **ZData Sounds 3.1** MechWarrior 4 mod (originally in `NexusMods/ZData Sounds 3.1/`).
> - **`Models/Audio/Vehicles/`** (2 files) contains `mech_stomp_heavy.wav` (formerly root `mechwalk.wav`) and `tank_motor_treads_loop.wav` (formerly root `rolintank.wav`), decoded from MP3-in-WAV (`fmt=85`) into standard 24,000 Hz stereo 16-bit PCM WAV (`fmt=1`) so `FilmAudioSampleBank` reads them natively without external codecs.
> - **`Models/Audio/Mechanical/`** (8 files) contains mono PCM16 22,050 Hz actuator, locking-arm door, turret startup, and structural hull crunch WAVs renamed from `LANDINGGEARUP.WAV`, `LANDINGGEARDOWN.WAV`, `SYLOCKINGARM.WAV`, `TURRETMOTORSTART.WAV`, and `SYCRUNCH1..4.WAV`.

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

Existing Film Studio directors in `FilmAudioSynthesizer.cs` automatically load and layer these catalogued WAV assets (retaining procedural/Freesound fallbacks if files are removed):

| Model / Director | Event / Telemetry Layer | Primary Catalogued WAVs Used |
|---|---|---|
| **Avenger Class Battlecruiser** (`AvengerShowcaseDirector`, `AvengerDestructionDirector`) | `SpinalMacCharge` | `is_gauss_charge_start.wav` -> tiled `is_gauss_charge_hold_loop.wav` + `is_system_activation_loop_01.wav` + sub-harmonic sweep |
| **Avenger Class Battlecruiser** | `SpinalMacBlast` | `TryMixGaussWeaponFire(isHeavyCapital: true)`: `is_heavy_gauss_fire.wav` + `clan_gauss_discharge.wav` + `clan_gauss_sonic_boom_01.wav` + `is_heavy_gauss_cooldown_tail.wav` + seismic boom |
| **Avenger Class Battlecruiser** | `HellgunShot` & `HellgunGaussCrackle` | `TryMixGaussWeaponFire(isHeavyCapital: false)`: `clan_gauss_fire_punch.wav` + `clan_gauss_discharge.wav` + `clan_gauss_sonic_boom_01..02.wav` + `clan_gauss_projectile_flight_01..03.wav` + `clan_gauss_fire_tail.wav`; `clan_ppc_arc_sweetener.wav` |
| **Avenger Class Battlecruiser** | `PointDefenseShot`, `MissileLaunch`, `MissileBayDoorServo`, `HullImpactHit`, `MetalShearSnap` | `is_small_xpulse_laser_fire.wav` / `clan_laser_short_zap.wav`; `is_missile_launch_internal_01/02.wav` + `is_srm_salvo.wav` / `clan_atm_launch_01..02.wav`; `Mechanical/heavy_locking_arm_door.wav`; `Mechanical/hull_metal_crunch_01..04.wav` |
| **F-16 Piranha** (`PiranhaShowcaseDirector`) | `Gau20CannonBurst`, `MissileLaunch`, `GearAndWingFoldServo`, `CanopySealServo` | `TryMixLoopedBurstWithTail`: `is_rotary_minigun_start.wav` -> `is_rotary_minigun_loop.wav` -> `is_rotary_minigun_tail.wav` + `is_rac5_fire.wav`; `is_missile_launch_internal_*` + `clan_atm_launch_*`; `Mechanical/landing_gear_retract.wav`; `Mechanical/landing_gear_deploy.wav` |
| **Partisan AA Vehicle** (`PartisanUrbanDirector`) | `TurretHydraulicSlew` & `QuadAutocannonRound` | `Mechanical/turret_motor_start.wav` + `is_turret_slew_servo.wav`; randomized `is_ac5_fire.wav` / `is_uac5_fire.wav` / `is_ac2_fire_01..02.wav` |
| **Arrow IV Assault Vehicle** (`Arrow4SwampDirector`) | Continuous Tank Treads/Motor & Rocket Sustainer; `LauncherHydraulicElevate`, `BlastDoorOpenClank`, `Arrow4RocketLaunch`, `MissileTerminalDive` | `Vehicles/tank_motor_treads_loop.wav`; `is_rocket_flight_trail_loop.wav`; `Mechanical/landing_gear_retract.wav`; `Mechanical/heavy_locking_arm_door.wav`; `clan_torpedo_heavy_missile_launch.wav` + `is_lrm_salvo_01..03.wav`; `is_rocket_passby.wav` |
| **AS7-D Atlas BattleMech** (`AtlasShowcaseDirector`) | `AtlasFootstepHeavy/Quick`, `AtlasAc20Cannon`, `AtlasMediumLaser`, `AtlasMissileSalvo`, `AtlasAmsCiwsBurst` | `Vehicles/mech_stomp_heavy.wav` (layered w/ Freesound `mech_walk_557594.wav`); `is_ac20_fire.wav` + `is_lbx20_fire_01.wav`; `is_medium_laser_fire_01/02.wav` + `is_er_medium_laser_fire.wav`; `is_lrm_salvo_01..03.wav` / `is_srm_salvo.wav`; `TryMixLoopedBurstWithTail` (`is_ams_ballistic_loop.wav` -> `is_mg_fire_tail.wav`) + `is_ams_ballistic_thirdperson_loop.wav` |

---

## 3. Vehicles & BattleMech Catalog (`Models/Audio/Vehicles/`, 2 Files)

| Catalog Filename | Original File | Format | Duration | Role | Recommended Use |
|---|---|---|---:|---|---|
| `mech_stomp_heavy.wav` | `mechwalk.wav` *(transcoded from MP3-in-WAV `fmt=85`)* | PCM16 24,000 Hz Stereo | `2.07 s` | One-shot | Heavy BattleMech footstrike / concrete-shaking stomp |
| `tank_motor_treads_loop.wav` | `rolintank.wav` *(transcoded from MP3-in-WAV `fmt=85`)* | PCM16 24,000 Hz Stereo | `26.81 s` | Loop | Armored tracked tank engine roar, steel track clatter, and squealing metal bogies |

---

## 3b. Mechanical, Landing Gear, Doors & Structural Hull Crunch (`Models/Audio/Mechanical/`, 8 Files)

| Catalog Filename | Original File | Format | Duration | Role | Recommended Animation Uses |
|---|---|---|---:|---|---|
| `landing_gear_retract.wav` | `LANDINGGEARUP.WAV` | PCM16 22,050 Hz Mono | `2.55 s` | Actuator | Aircraft landing gear retraction & wing fold (`GearAndWingFoldServo`); heavier pitched hydraulic actuator for Arrow IV rocket tube elevation (`LauncherHydraulicElevate`) |
| `landing_gear_deploy.wav` | `LANDINGGEARDOWN.WAV` | PCM16 22,050 Hz Mono | `2.61 s` | Actuator | Landing gear extension; aircraft canopy pneumatic closure & seal actuator (`CanopySealServo`, pitched `1.28x`) |
| `heavy_locking_arm_door.wav` | `SYLOCKINGARM.WAV` | PCM16 22,050 Hz Mono | `2.10 s` | Actuator | Armored blast door swing & heavy steel lock (`BlastDoorOpenClank`); Avenger VLS & lateral missile bay doors (`MissileBayDoorServo`); future Atlas carrier retractable garage bay doors |
| `turret_motor_start.wav` | `TURRETMOTORSTART.WAV` | PCM16 22,050 Hz Mono | `0.43 s` | Start | Turret drive motor engage transient (`TurretHydraulicSlew`), crossfaded into `Weapons/InnerSphere/is_turret_slew_servo.wav` |
| `hull_metal_crunch_01.wav` | `SYCRUNCH1.WAV` | PCM16 22,050 Hz Mono | `6.01 s` | One-shot | Heavy structural bulkhead crunch, keel snap, and sheared nacelle/bridge metal tearing (`MetalShearSnap`, `HullImpactHit`) |
| `hull_metal_crunch_02.wav` | `SYCRUNCH2.WAV` | PCM16 22,050 Hz Mono | `6.04 s` | One-shot | Heavy hull deformation & shearing alloy crunch (variant 2) |
| `hull_metal_crunch_03.wav` | `SYCRUNCH3.WAV` | PCM16 22,050 Hz Mono | `4.73 s` | One-shot | Sustained armored plate buckle & tearing metal crunch (variant 3) |
| `hull_metal_crunch_04.wav` | `SYCRUNCH4.WAV` | PCM16 22,050 Hz Mono | `5.90 s` | One-shot | Long structural groan & grinding metal collapse (variant 4) |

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
