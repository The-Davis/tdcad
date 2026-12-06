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

### 5. Starships Mode (Corvettes, Frigates, Capital Ships, Organic Cruisers & Stations — ~30 m to 500 m+) — ✅ Implemented
- **Starship Capital Hull & Multi-Deck Cutaway Planner:** 8 sci-fi archetypes (`WedgeDestroyer`, `NavalFrigate`, `HammerheadCorvette`, `CarrierHangarShip`, `SaucerExplorer`, `RotatingRingStation`, plus organic `MonCalOrganicCruiser` and `CovenantBioCruiser`) with configurable 2–10 deck levels (`3.0 m` deck pitch), longitudinal corridor spine, bulkheads, central elevator/reactor core shaft, embedded hangar bay (`hangar_bay`), live side/top blueprint preview, bolt-on `PT mount_*` hardpoints, and one-click **Toggle Outer Hull Cutaway**.
- **Procedural Organic & Naval Shipyard (Lay Keel → Set Ribs → Wrap Hull Plates):** True 3-stage drydock workflow supporting both step-by-step manual sculpting in the `.tdcad` document and 1-click full-ship builds:
  1. **Lay the Keel (`keel_spine` + `PT keel_00..N`):** Sculptable curved spines (`StraightNaval`, `CovenantArch`, `SwanSwoop`, `MantaWave`, `CrescentSpine`) with live camber control.
  2. **Set the Ribs (`hull_ribs` + `PT rib_SS_VV`):** 6 organic & architectural cross-section profiles (`MonCalEllipsoid`, `CovenantTeardrop`, `MantaBioWing`, `VorlonPetal`, `NautilusCarapace`, `FacetedNaval`) + 5 longitudinal swell envelopes (`OrganicSpindle`, `CovenantBulbBow`, `MantaBroadMid`, `MonCalBlistered`, `SpearheadCruiser`) that automatically follow user-edited keel points.
  3. **Wrap Hull Plates Around Ribs (`outer_hull`):** Reads sculpted rib rings straight from the document and wraps watertight curved `QUAD`/`TRI` plating in 4 styles (`SmoothOrganic`, `OverlappingBioScales`, `ArmoredStrakeBands`, `BioLuminescentVeins`) with optional organic blister pods, swept keel fins, and derived `PT mount_*` hardpoints.
- **Capital Engines & Command Bridge Studio:** `IonClusterBank`, `HeavyFusionBells`, `LinearWarpNacelles`, `RingDriveToroid`, and sculpted **`OrganicBioTendrils`** propulsion architectures + `TerracedImperialTower` (twin shield domes), `ArmoredCicCitadel`, `ObservationDome`, and **`OrganicSpireCrest`** command bridges auto-snapping onto `mount_engines` and `mount_bridge`.
- **Organic Material Palette & Construction Point Cleanup:** Seeds iridescent organic sci-fi materials (`bio_pearl`, `covenant_violet`, `bio_chitin`, `bio_glow_teal`) automatically and includes one-click **Clean Construction Points (`keel_*` / `rib_*`)** once hull skinning is finished.
- **Capital Turret Batteries & Spinal Weapons:** `QuadHeavyTurbolaser`, `TwinRailBattery`, `PointDefenseCluster`, `MissileVlsSiloBank`, and bow-mounted `SpinalMacCannon` auto-snapping onto dorsal, broadside, ventral, and prow spine hardpoints.
- **Procedural Lit Window Strips, Hull Ribs & Rotating Centrifuge Habitat Ring:** Generates recessed glowing porthole arrays across decks, docking airlocks, exterior hull rib cages, and multi-segment rotating habitat rings (both vertical XY around a ship spine and horizontal XZ orbital station rings) with radial elevator spokes.
- **Cross-Mode Hangar Bay Validator:** Browse and import any saved **Aircraft**, **Mech**, or **Vehicle** `.tdcad` file directly into `mount_hangar_bay` as a floor-aligned `REF` sub-model — computing exact 3D width/height/length clearance margins (`PASS` / `TIGHT FIT` / `COLLISION`) against the hangar interior!
- **Live 3D Tactical Overlay:** Dynamically renders 3.0 m deck rails, dorsal & broadside turret firing arcs, main thrust axis vector vs. Center-of-Mass alignment indicator, and the hangar bay clearance envelope.

---

### 6. Buildings & Sci-Fi Architecture Mode (Outposts, Bases, Megastructures & Interiors — ~3 m to 200 m+) *(Planned)*
**Target Scale & Workspace Calibration:**
- **Grid:** `1.0 m` architectural grid with major `4.0 m` structural bay lines (`Nudge Presets: 4.0 / 1.0 / 0.25 / 0.05 m`) so walls, floors, pillars, and doorways align cleanly on modular structural grids.
- **3D Reference Overlay:** Standing `1.8 m` human scale figure + `2.4 m` standard doorway frame + `3.5 m` / `4.0 m` story-height elevation ticks + optional `20 m` landing pad apron guide so rooms, corridors, and exteriors always feel architecturally believable.

**Planned Features:**
- **Modular Bay & Structural Frame Generator:** Define building footprint (`Columns × Rows × Stories`, configurable bay pitch `3.0 m` / `4.0 m` / `6.0 m`) to generate structural steel/concrete columns, floor slabs (`floor_1`, `floor_2`, ...), roof trusses, and exterior curtain/bunker walls on a cutaway-ready `outer_walls` layer.
- **Sci-Fi Architectural Archetypes:** Outpost Habitat Dome, Armored Bunker / Command Center, Modular Colony Corridor Kit, Orbital Tower / Skyscraper Module, and Starport Hangar / Landing Pad Complex (integrating directly with **Aircraft**, **Vehicle**, and **Mech** models via `REF`!).
- **Doors, Bulkhead Airlocks & Blast Hatches:** Parametric sliding sci-fi airlocks, circular pressure hatches, and oversized vehicle/mech garage bay doors with **Open ↔ Closed** layer toggles.
- **Vertical Circulation (Stairs, Ramps & Elevators):** Code-calibrated parametric staircases (auto-computing risers/treads between story heights with handrails), vehicle/mech access ramps (with live slope-angle readout), and glass/armored elevator shafts.
- **Catwalks, Balconies & Exterior Facades:** Modular gridded catwalks with safety railings, support struts, exterior solar/radiator arrays, recessed illuminated window facades, antenna spires, and rooftop HVAC/comms greeble clusters.
- **Multi-Floor Cutaway & Roof-Off Inspector:** One-click toggles to hide the roof or peel away individual stories (`Story 1..N`) to build and inspect multi-level interiors cleanly.
