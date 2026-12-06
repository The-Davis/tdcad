# TDCAD — Design Modes Roadmap

TDCAD's **Design Modes** adapt the workspace grid, keyboard nudge precision (`F9`–`F12`), non-destructive 3D scale reference overlays, and specialized geometry generators to the scale and engineering conventions of what you are building.

All mode helpers generate standard, hand-editable `.tdcad` text lines so you never lose manual control.

---

## Completed Milestone: Aircraft Mode (Full Workbench)
All 6 planned Aircraft Mode pillars are now implemented with standard, hand-editable `.tdcad` geometry and auto-snapping `PT mount_*` hardpoints:

1. **Parametric Wing & Airfoil Studio** *(Implemented)*
   - Multi-section wing lofting (root → mid-crank → tip) supporting **swept**, **delta**, **forward-swept**, **gull-wing**, and **biplane / X-Wing S-Foils** (Attack/Cruise spread) layouts.
   - True **NACA cambered**, **diamond supersonic**, and **wedge flat** airfoil cross-sections.
   - Automatic **ailerons, flaps, leading-edge slats** (with configurable deflection angles), **LERX root strakes**, inboard S-Foil engines, wingtip laser cannons, and squadron stripes.
2. **Cross-Section Fuselage Loft Builder** *(Implemented)*
   - Longitudinal station lofter with **StealthChine**, **HexStarfighter (X-Class)**, **Elliptical**, **Octagonal**, and **BoxHull** cross-sections + live 3-view blueprint preview.
   - Parametric nose cones: **OgiveCurve**, **SharpPoint (Conical)**, **ChiselStealth**, and **BluntSensor** + auto-generated bolt-on `PT mount_*` sockets.
3. **Canopy & Cockpit Ergonomics** *(Implemented)*
   - Multi-segment **Bubble**, **Framed Stealth**, and **Tandem Two-Seat** canopy generator with automatic transverse frame ribs, ejection seat(s)/HUD, and optional astromech droid dome.
   - **Seated Pilot Sight-Line Cone:** dynamically anchored to `mount_cockpit` inside the 3D Scale Guide overlay (`0°` HUD, `-12°/-15°` over-nose landing check, `±55°` sill vision, `+35°` upward view).
4. **Intakes, Engines & Control Surfaces** *(Implemented)*
   - **DSI (Diverterless Supersonic)**, **Caret Stealth**, and **Box Ram** intakes (side flanks, ventral belly, or dorsal spine).
   - **Circular Variable-Geometry** and **Stealth 2D Rectangular Paddle** thrust-vectoring nozzles (Single, Twin, or Quad) with pitch vectoring and afterburner plumes.
   - **Twin-Cant**, **V-Tail**, **H-Tail**, and **Single Center Fin** stabilizers + horizontal stabilators, **Forward Canards**, and **Ventral Stability Strakes**.
5. **Ordnance Pylons, Hardpoints & Landing Gear** *(Implemented)*
   - Auto-snapping underwing & centerline weapon pylons with `PT mount_ordnance_*` sockets + **Air-to-Air Missiles**, **Drop Tanks**, **Gun Pods**, and **Sensor Pods**.
   - **Tricycle** and **Quad VTOL Skid** landing gear with **Retracted / Deployed** layer toggle (`landing_gear_deployed` vs. `landing_gear_retracted`) and belly ground-clearance / tail-strike pitch validation.
6. **Live Bilateral Symmetry Mode (X-Mirror)** *(Implemented)*
   - Global **Live Symmetry (X)** toggle: translating, rotating, deleting, or inserting off-center parts automatically updates/creates their mirrored twin across `X = 0`.

---

## Mode-by-Mode Roadmaps

### 1. Human Scale Mode (Battle Armor, Weapons, Drones — ~0.1 m to 2.5 m)
**POC Implemented:** 0.1 m grid, fine nudge presets (`0.1 / 0.05 / 0.01 / 0.002 m`), 1.80 m holographic human dummy overlay, editable cutaway human mannequin layer, battle armor starter kit, 0.86 m pulse rifle blank.

**Roadmap:**
- **Articulated Human Rig & Pose Library:** Switch the reference dummy between standing A-pose, combat rifle stance, kneeling, sprinting, and seated-in-cockpit poses.
- **Skeletal Rigging & Armor Attachment:** Bind `.tdcad` armor groups/sub-models to dummy bones (`chest`, `upper_arm_L`, `forearm_L`, `thigh_L`, etc.) and play simple walk/aim animation loops to check for pinching or armor clipping.
- **Joint Clearance Heatmap:** Highlight armor polygons that come within a configurable clearance margin of moving joints.
- **Anatomical Snap Anchors:** Pre-placed `PT` sockets at shoulders, sternum, waist, wrists, helmet visor, and backpack mount.
- **Curved Plate & Visor Contour Tool:** Bend flat `QUAD` grids around cylindrical/spherical limb contours cleanly.
- **Infantry Weapon Kitbasher:** Parametric Picatinny/sci-fi rails, optics, suppressors, magazines, bullpup vs. conventional receivers, and ergonomic grip-angle guides.

---

### 2. Vehicles Mode (Tanks, APCs, Ground Craft — ~3 m to 14 m) *(Implemented!)*
- **Vehicle Hull & Chassis Generator:** 5 archetypes (`MainBattleTank`, `ArmoredPersonnelCarrier`, `ScoutBuggy`, `Hovertank`, `MobileArtillery`) with sloped glacis, side sponsons, live blueprint preview, approach/departure angle calculation, and bolt-on `PT mount_*` sockets.
- **Full Propulsion & Running Gear Studio:**
  - **Tracked with Axles** & **Wheels-First + Axles Only** workflow: place/reposition road wheels, sprockets, idlers, return rollers, and transverse axles first, then run **Wrap Treads Around Existing Wheels** (exact 2D circle-tangent convex hull in `(Z, Y)` + catenary top-run sag + inline `#track_link_shoe` sub-model + optional side skirts).
  - **Wheeled with Axles** (4×4–12×12 tires, transverse axles, differentials, shock struts, fenders, front steering & suspension articulation preview).
  - **Skirted Hover** (segmented flex skirt, ventral plenum, twin stern shrouded fans), **Mag-Lev** (superconducting skis + induction coils), **Anti-Gravity** (4 armored grav-field projector pods), and **Repulsor Lift** (underslung repulsor plates + angled stabilizer vanes).
  - Live **Mobility & Terrain Slope Clearance Report** (belly clearance, approach, departure, breakover angles).
- **Turret & Cannon Studio + 3D Traverse/Gun Arc Overlay:** `MainBattleCannon`, `TwinAutocannon`, `RailgunLance`, `MissileArtillery`, and `ReconRemote` with elevation/yaw, cupola, roof pintle MG, and smoke dischargers — paired with a dynamic 360° turret traverse ring, `-10°/+25°` gun depression/elevation arc, and `30°` slope guides in the Scale Guide overlay.
- **ERA Armor, Stowage & Crew Interior Cutaway:** Sloped front/side ERA reactive armor tiles, rear stowage rack + jerrycans + tow hooks + mudguards, cutaway-ready `interior` crew compartment (driver, gunner, commander, ammo drum, rear powerpack engine), and one-click **Toggle Hull Cutaway**.

---

### 3. Mechs Mode (Bipedal, Quadruped, Spider & Tripod Walkers — ~6 m to 20 m) — ✅ Implemented
- **Mech Chassis, IK Rigging & Walk-Cycle Studio:**
  - Full analytical 3D 2-bone Inverse Kinematics (IK) leg posing supporting **6 walker configurations**: `DigitigradeBiped` (chicken-walker), `HumanoidBiped`, `QuadrupedWalker` (4-leg BattleMech), `SpiderMultiLeg` (4–8 independent radially splayed legs), `TripodWalker` (3-leg radial superheavy), and `IndustrialLoader`.
  - 5 one-click BattleTech-inspired archetypes (`HeavyOmniMech`, `AssaultHumanoid`, `QuadBattleMech`, `ArachnidSpider`, `SuperheavyTripod`) plus Industrial Loader preset.
  - **Live Animated Walk-Cycle & Torso-Twist Previewer:** Scrub stride phase (`0–360°`), stride amplitude, waist twist (`-60°..+60°`), and torso pitch (`-18°..+18°`), or press **Play Walk** to watch the live side IK skeleton and top footprint polygon animate in real time!
  - Automatic bolt-on `PT mount_*` hardpoint sockets (`mount_head`, `mount_torso_center`, `mount_torso_L/R`, `mount_shoulder_L/R`, `mount_arm_L/R`, `mount_back_jets`, `mount_foot_0..N`).
- **Center-of-Gravity & Support Footprint Stability Indicator:** Computes mass-weighted 3D CG and 2D convex-hull ground support polygon, visualizing balance live both in the Studio preview and in the 3D viewport Scale Guide overlay (green when stable, red/amber when unbalanced, with vertical CG plumb line & ground target reticle).
- **External BattleTech Weapons Studio:** `ShoulderLrmPod` (15-tube ear pod), `RotaryAutocannon` (6-barrel Gatling RAC), `ParticleCannonPpc` (twin-shroud plasma PPC), `GaussRifle` (electromagnetic rail cannon), `DualLaserPod`, and `ArmoredBattleFist` (articulated gauntlet + wrist lasers + forearm battle-shield) with automatic hardpoint snapping (`ShouldersBoth`, `ArmsBoth`, individual L/R, or `DorsalHead`).
- **Internal Missile Bays, Jump Jets & Heatsinks:** Recessed LT/RT/CT internal missile banks on toggleable `mech_bays_open` (hinged open doors + warheads) and `mech_bays_closed` (flush sealed armor) layers with one-click **Toggle Internal Missile Bays (Open ↔ Closed)**, plus 2×/4× dorsal jump-jet thruster packs, double heatsink radiator fins, ECM/radar mast, and cockpit roll-cage.
- **Dynamic Hydraulic Pistons & Cable Auto-Routing:** Built-in telescoping leg hydraulic actuators plus an interactive **Route Hydraulic Piston / Armored Cable** tool that connects any two selected points/elements with a 2-stage telescoping hydraulic cylinder or catenary drooping armored power-cable bundle.

---

### 4. Aircraft Mode (Aerospace Fighters, Dropships, VTOLs — ~8 m to 30 m)
**POC Implemented:** 1.0 m grid, 14×16 m fighter envelope with fuselage datum line, 30°/45° wing-sweep guides, and 1.8 m seated pilot silhouette; parametric swept wing pair generator, fighter fuselage + bubble canopy blank, canted twin tail fins, twin afterburner nacelles.

*(See **Next PR Focus: Aircraft Mode** above for the full Phase 2 feature plan.)*

---

### 5. Starships Mode (Corvettes, Frigates, Capital Ships, Stations — ~30 m to 500 m+)
**POC Implemented:** 5.0 m grid, coarse capital nudge steps (`5 / 1 / 0.25 / 0.05 m`), 60 m hull envelope + 3 m deck-level guide rails + 14 m fighter scale silhouette overlay; 3-deck cutaway modular hull section, command bridge tower, 2×2 capital engine bank, twin-barrel capital turret.

**Roadmap:**
- **Multi-Deck Cutaway Planner:** Define deck levels (`Deck 1..N`) with automatic bulkheads, corridor spines, elevator shafts, and named cutaway view presets.
- **Cross-Mode Hangar Validator:** Import your saved **Aircraft** or **Mech** `.tdcad` files directly as `REF` sub-models inside a starship hangar bay to verify realistic bay clearances.
- **Procedural Lit Window Strips & Hull Markings:** Generate recessed glowing porthole arrays, docking airlocks, and registration stripes along curved/angled hull walls to immediately convey massive scale.
- **Radial & Linear Hull Rib Arrays:** `ARRAY RADIAL` for rotating centrifuge habitat rings, spinal superstructures, and circular space stations.
- **Turret Firing Arcs & Thrust Axis Indicator:** Visualize dorsal/ventral/broadside coverage cones and verify main thruster alignment with the ship's center of mass.

---

### Future 6th Mode Idea: Buildings & Sci-Fi Architecture
- Modular wall/floor/column snapping on standard architectural grids (`3.0 m` / `4.0 m` bay modules), stair & ramp slope helpers, airlock door frames, catwalk & railing generators, and multi-floor interior cutaway presets.
