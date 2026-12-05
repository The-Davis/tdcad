# TDCAD — Sci-Fi 3D Text CAD for Windows 11

A modern Windows 11 desktop 3D CAD application inspired by the classic **LDraw + MLCad** text-driven precision workflow, decoupled from LEGO geometry and purpose-built for sci-fi modeling, cutaway visualization, surface greebling, and rendering.

Built with **C# (.NET 10) + WPF (Windows 11 Fluent) + OpenTK (OpenGL 3.3 Core) + AvalonEdit**.

---

## Key Features

1. **Hand-Editable `.tdcad` Text Format (Two-Way Live Sync)**
   - Readable keyword lines: `PT`, `LINE`, `TRI`, `QUAD`, `BOX`, `WEDGE`, `CYL`, `REF` (external files or inline `BEGIN SUBMODEL` blocks), `GREEBLE`, `MAT`, and `LAYER`.
   - Edit lines directly inside the docked syntax-highlighted **Text / Lines** editor or in any external editor (VS Code, Notepad++) with live automatic reload that preserves your cameras.
2. **MLCad-Style Precision Keyboard Movement**
   - Independent per-axis **ΔX / ΔY / ΔZ** step controls and rotation step degrees (`Rot°`).
   - Instant presets: **F9** Coarse, **F10** Medium, **F11** Fine, **F12** Micro — plus on-the-fly **Shift (10×)** and **Ctrl (0.1×)** modifiers.
   - Viewport-aware **Arrow Keys + PageUp/PageDown** nudging, **Q / E** rotation, and **Ctrl+M** exact Numeric Transform entry.
3. **Multi-Viewport Quad Workspace + Detached Windows**
   - 4 independent viewports (`Top`, `Front`, `Right`, `Free 3D` by default), resizable splitters, single-viewport maximize, and **Pop-Out (`↗`)** into independent Windows 11 windows for multi-monitor setups.
   - Toggle each viewport independently between **10 fixed preprogrammed angles** (`Top`, `Bottom`, `Front`, `Back`, `Left`, `Right`, `IsoNE/NW/SE/SW` — rotation locked while zooming/panning) and **Free 3D Orbit**.
4. **Textures, Flat Colors, Transparency & Cutaways**
   - Import PNG/JPG/BMP textures with UV tiling, flat PBR colors, emissive glow, and per-material alpha transparency.
   - **One-click Layer Cutaway** transparency + **Interactive X/Y/Z Cutaway Section Clipping Plane** for inspecting ship interiors.
5. **Sci-Fi Greebling Toolkit**
   - **Stick-to-Face Workplane** (`Shift+Click` any surface face) to align new parts and greebles flush onto angled armor hulls.
   - Procedural **Armor Panels**, **Hull Ribs**, **Louver Vents**, **Tech Scatter**, and **Pipe/Conduit** generators — keep them as 1-line editable `GREEBLE` directives or **Explode / Bake** into individual editable lines.
   - Reusable inline sub-models and external `parts/*.tdcad` kitbash library.
6. **Rendering & Export**
   - **Built-in "Cool Render Mode"** per viewport (PBR metallic/roughness, Space Studio / Hangar Bay / Blueprint / Clay Model styles) + up to **4K PNG Snapshot** export (with optional transparent background).
   - Native **POV-Ray (`.pov`)** scene exporter.
   - Self-contained **glTF 2.0 Binary (`.glb`)** exporter (opens directly in **Blender Cycles/Eevee**, Windows 3D Viewer, and Unreal Engine) + Wavefront **OBJ/MTL**.

---

## Building & Running

Requires **.NET 10 SDK** on Windows 11:

```powershell
dotnet test
dotnet run --project src/Tdcad.App/Tdcad.App.csproj
```

On first launch, TDCAD creates and opens `samples/frigate_bow.tdcad` along with sample textures (`samples/textures/`) and reusable external parts (`samples/parts/`).
