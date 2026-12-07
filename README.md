# TDCAD — Sci-Fi 3D Text CAD for Windows 11

A modern Windows 11 desktop 3D CAD application inspired by the classic **LDraw + MLCad** text-driven precision workflow, decoupled from LEGO geometry and purpose-built for sci-fi modeling, scale-aware parametric studios, cutaway visualization, surface greebling, and rendering.

Built with **C# (.NET 10) + WPF (Windows 11 Fluent) + OpenTK (OpenGL 3.3 Core) + AvalonEdit**.

---

## Core Workspace Features

1. **Hand-Editable `.tdcad` Text Format (Two-Way Live Sync)**
   - Readable keyword lines: `PT`, `LINE`, `TRI`, `QUAD`, `BOX`, `WEDGE`, `CYL`, `REF` (external files or inline `BEGIN SUBMODEL` blocks), `GREEBLE`, `MAT`, and `LAYER`.
   - Bidirectional selection sync between the syntax-highlighted **Text / Lines** editor and all 3D viewports, plus automatic reload when editing in external editors (VS Code, Notepad++).
2. **MLCad-Style Precision Keyboard Movement & Live Bilateral Symmetry**
   - Independent per-axis **ΔX / ΔY / ΔZ** step controls and rotation step degrees (`Rot°`), calibrated automatically to the active Design Mode.
   - Instant presets (**F9**–**F12**), **Shift (10×)** / **Ctrl (0.1×)** modifiers, viewport-aware **Arrow Keys + PageUp/PageDown** nudging, **Q / E** rotation, **Ctrl+M** Numeric Transform, and a global **Live Symmetry (X)** toggle that mirrors edits across `X = 0`.
3. **Multi-Viewport Quad Workspace + Detached Windows**
   - 4 independent viewports (`Top`, `Front`, `Right`, `Free 3D`), resizable splitters, single-viewport maximize, and **Pop-Out (`↗`)** into independent Windows 11 windows for multi-monitor setups.
   - Switch each viewport independently between **10 fixed orthographic angles** and **Free 3D Orbit**.
4. **Textures, Flat Colors, Transparency & Cutaways**
   - Import PNG/JPG/BMP textures with UV tiling, flat PBR metallic/roughness materials, emissive glow, organic/alien material palettes, and per-material alpha transparency.
   - **One-click Layer Cutaway** transparency + **Interactive X/Y/Z Cutaway Section Clipping Plane** for inspecting interiors.
5. **Sci-Fi Greebling Toolkit**
   - **Stick-to-Face Workplane** (`Shift+Click` any surface face) to align new parts and greebles flush onto angled armor hulls.
   - Procedural **Armor Panels**, **Hull Ribs**, **Louver Vents**, **Tech Scatter**, and **Pipe/Conduit** generators — editable as 1-line `GREEBLE` directives or baked into individual lines.
   - Reusable inline sub-models and external `parts/*.tdcad` kitbash library.
6. **Rendering & Export**
   - **Built-in "Cool Render Mode"** per viewport (PBR metallic/roughness, Space Studio / Hangar Bay / Blueprint / Clay Model styles) + up to **4K PNG Snapshot** export (with optional transparent background).
   - Native **Blender (`.blend`)** (Collections per layer, Principled BSDF PBR materials with packed textures & HDR emissive, `PT` anchor empties, `LINE` curves, active camera & 3-point studio lighting; works seamlessly with host Linux Blender under Wine or native Windows Blender), **POV-Ray (`.pov`)**, self-contained **glTF 2.0 Binary (`.glb`)**, and Wavefront **OBJ/MTL** exporters.

---

## 6 Scale-Aware Design Modes

Every Design Mode calibrates the workspace grid, `F9`–`F12` nudge presets, non-destructive 3D Scale Guide overlay, and interactive parametric studios — while outputting 100% hand-editable `.tdcad` text lines and bolt-on `PT mount_*` hardpoints:

1. **Human Scale Mode** *(0.1 m grid — Battle Armor, Exosuits & Infantry Weapons)*
   - **Articulated Human Rig, Battle Armor & Joint Clearance Studio:** 5 poses (A-Pose, Combat Rifle, Kneeling Aim, Sprinting Stride, Seated Cockpit), 4 bone-bound armor archetypes, live walk/aim animation loop, 12 anatomical `PT mount_*` sockets, and a live **3D Joint Clearance Heatmap** (`CLEAR` / `TIGHT` / `PINCH`).
   - **Curved Armor Plate & Visor Contour Tool** (`QUAD` grids bent over cylindrical/spherical contours) & **Infantry Weapon Kitbasher** (Conventional, Bullpup, Pulse LMG, Rail Sniper, Pistol with rails, optics, suppressors & ergonomic grip angle).
2. **Vehicles Mode** *(0.5 m grid — Tanks, APCs, Hovertanks & Ground Craft)*
   - **Vehicle Hull & Chassis Generator** (MBT, APC, Scout Buggy, Hovertank, Mobile Artillery) with live blueprint preview and approach/departure angle analysis.
   - **Propulsion & Running Gear Studio:** Tracked + Axles, **Wheels-First → Intelligent Tread Wrapper** (exact circle-tangent convex hull + catenary sag), Wheeled Tires + Axles, Skirted Hover, Mag-Lev, Anti-Gravity, and Repulsor Lift.
   - **Turret & Cannon Studio** (3D traverse ring & gun elevation arc overlay), **ERA Reactive Armor**, stowage racks, and cutaway crew/engine interiors.
3. **Mechs Mode** *(1.0 m grid — BattleTech-Style Bipeds, Quads, Spiders & Tripods)*
   - **Mech Chassis, Analytical 2-Bone IK & Live Walk-Cycle Studio:** 6 walker configs (Digitigrade Biped, Humanoid Biped, Quadruped, 4–8 Leg Spider, Superheavy Tripod, Industrial Loader) with animated walk-cycle preview, waist twist/pitch, and a live **3D Center-of-Gravity & Support Footprint Stability Overlay**.
   - **External BattleTech Weapons Studio** (Shoulder LRM-15 Pods, 6-Barrel Rotary Autocannons, PPCs, Gauss Rifles, Dual Lasers, BattleFist + Shield), **Internal Torso Missile Bays** (one-click **Open ↔ Closed** toggle), Jump Jets, Double Heatsinks, and a **Hydraulic Piston / Drooping Cable Router**.
4. **Aircraft Mode** *(1.0 m grid — Fighters, Interceptors, X-Wings & Dropships)*
   - **Cross-Section Fuselage Loft Builder** (Stealth Chine, Hex Starfighter, Elliptical, Octagonal, Box Hull + Ogive/Sharp/Chisel/Blunt noses) & **Parametric Wing / Airfoil Studio** (NACA/Diamond/Wedge airfoils, swept/delta/forward-swept/gull-wing/biplane **X-Wing S-Foils**, flaps/ailerons/slats, wingtip cannons).
   - **Canopy Studio** (with live 3D **Seated Pilot Sight-Line Cone**), **Intakes & Thrust-Vectoring Nozzles**, **Tails/Canards/Strakes**, and **Ordnance Pylons + Retractable Landing Gear** (**Deployed ↔ Retracted** toggle).
5. **Starships Mode** *(5.0 m grid — Capital Ships, Organic Bio-Cruisers & Space Stations)*
   - **Starship Capital Hull & Multi-Deck Cutaway Planner:** 8 archetypes (Wedge Destroyer, Naval Frigate, Hammerhead Corvette, Fleet Carrier, Saucer Explorer, Rotating Ring Station, Mon Cal Organic Cruiser, Covenant Bio-Cruiser) with 2–10 cutaway decks (`3.0 m` pitch), embedded hangar bays, and live 3D turret firing arcs & thrust-axis alignment overlay.
   - **3-Stage Procedural Organic & Naval Shipyard (`Lay Keel → Set Ribs → Wrap Hull Plates`):** Sculptable curved keel spines, 6 organic & naval rib profiles (Mon Cal, Covenant Teardrop, Manta Wing, Vorlon 6-Petal, Nautilus, Faceted Naval), watertight curved `QUAD` plating styles, organic material palette, and construction-point cleanup.
   - **Capital Engines** (including sculpted **Organic Bio-Tendrils**), **Command Bridges**, **Turret Batteries & Spinal MAC**, **Lit Window Strips & Rotating Centrifuge Habitat Rings**, and the **Cross-Mode Hangar Bay Validator** to dock and clearance-check saved Aircraft, Mech, or Vehicle `.tdcad` files inside your hangar!
6. **Buildings & Architecture Mode** *(1.0 m grid / 4.0 m bays — Outposts, Bunkers, Towers & Starports)*
   - **Modular Building Planner:** 5 archetypes (Armored Command Bunker, Colony Habitat Dome, Modular Colony Corridor, Orbital Tower, Starport Hangar Complex) on configurable `Bays X × Bays Z × Stories` grids with per-story layers, **Roof-Off Inspector**, and **Exterior Walls Cutaway**.
   - **Doors, Bulkhead Airlocks & Blast Hatches** (**Open ↔ Closed** toggle), **Code Staircases / Vehicle-Mech Ramps / Glass Elevators**, **Catwalks, Solar Arrays & Curtain-Wall Facades**, and **Park Saved Craft on Landing Pad** (`mount_landing_pad`).

---

## Building & Running

Requires **.NET 10 SDK** on Windows 11:

```powershell
dotnet test
dotnet run --project src/Tdcad.App/Tdcad.App.csproj
```

On first launch, TDCAD creates and opens `samples/frigate_bow.tdcad` along with sample textures (`samples/textures/`) and reusable external parts (`samples/parts/`).

### Building & Running on Linux (via Wine)

Requires **.NET 10 SDK**, **Wine**, and **winetricks** (e.g. `paru -S wine winetricks` on Arch Linux):

```bash
dotnet test
./run-wine.sh            # Initializes .wine/, publishes self-contained win-x64, and launches via Wine
./run-wine.sh --no-build # Re-launch without rebuilding
./run-wine.sh --debug    # Build & run Debug configuration
```

When `WGL_NV_DX_interop` is unavailable (such as under Wine), viewports automatically fall back to an offscreen OpenGL 3.3 Core FBO renderer (`OffscreenGlHost`) backed by a WPF `WriteableBitmap`. Set `TDCAD_GL_FALLBACK=1` to force this path manually.

