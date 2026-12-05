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

### 2. Vehicles Mode (Tanks, APCs, Ground Craft — ~3 m to 14 m)
**POC Implemented:** 0.5 m grid, 3.6×2.6×7.0 m vehicle envelope + ground clearance box + 1.8 m standing crewman overlay, parametric tank tread assembly generator (track loop, sprocket, idler, road wheels, side skirts), 6×6 wheel/axle set, sloped tank turret & main cannon.

**Roadmap:**
- **Interactive Track Path & Tensioner:** Click/drag wheel & idler positions and automatically wrap segmented individual track links (`REF` instances) cleanly around the convex hull with configurable sag.
- **Suspension & Terrain Slope Visualizer:** Preview wheel articulation over uneven terrain and verify approach/departure angles and belly ground clearance.
- **Turret Traverse & Gun Depression Arcs:** Visual fan overlays showing turret sweep clearance (catching hull-deck collisions) and gun elevation/depression limits.
- **Sloped Reactive Armor (ERA) & Stowage Generators:** Tile angled ERA bricks flush along sloped glacis plates, add tow hooks, smoke grenade dischargers, mudguards, and roof pintle mounts.
- **Interior Crew Cutaway Templates:** Drop driver, gunner, commander seats, engine block, and ammo rack blocks on an `interior` layer for classic cutaway vehicle illustrations.
- **Hover / Grav-Skirt Helper:** Ventral thruster plenum and armored hover skirts for grav-tanks.

---

### 3. Mechs Mode (Bipedal & Quadrupedal Walkers — ~6 m to 20 m)
**POC Implemented:** 1.0 m grid, 10 m digitigrade mech skeleton overlay + 1.8 m pilot figure at foot, digitigrade leg pair generator, armored cockpit torso with shoulder `PT` hardpoints, 9-tube shoulder missile pod.

**Roadmap:**
- **Live Inverse Kinematics (IK) Leg Posing:** Drag foot targets and pelvis height; thigh/knee/ankle sub-models rotate automatically — supporting **humanoid**, **digitigrade (chicken-walker)**, and **quadruped/spider** leg layouts.
- **Center-of-Gravity & Stability Polygon:** Projects the mech's mass centroid onto the ground plane inside its foot polygon so poses look physically plausible.
- **Dynamic Hydraulic Pistons & Cable Routing:** Attach piston endpoints to two separate limbs so cylinders telescope automatically as you pose the mech.
- **Hardpoint Weapon Socket Library:** Snap shoulder cannons, rotary autocannons, energy shields, jump jets, and cockpit hatches onto named `PT` hardpoints.
- **Walk-Cycle & Torso-Twist Previewer:** Scrub a simple stride/twist timeline to inspect mechanical range of motion before finalizing armor shrouds.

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
