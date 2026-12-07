# TDCAD Model & Film Studio Scale Conversion Guide

## Canonical Anchor — Avenger Class Battlecruiser
- **Canonical Real-World Length:** **`665.0 m`**
- **Original LDraw (`Avenger.ldr`) Dimensions:** `240.00 W × 274.00 H × 1302.00 L` LDU (`65.10` LEGO studs long; `1 stud = 20 LDU`)
- **Modernized CAD (`Avenger_Modernized.tdcad`, imported at `0.10` units/LDU):** `24.0 W × 34.3 H × 130.2 L` units

---

## 1. Starship Scale Conversion Formula (Capital Ships)

Using the Avenger (`1302.0 LDU = 665.0 m`) as the canonical starship ruler:

$$k_{\text{starship}} = \frac{665.0\text{ m}}{1302.0\text{ LDU}} \approx 0.51075269\text{ m/LDU}$$

- **Per LEGO Stud (`20 LDU`):**
  $$1\text{ stud} = 20 \times 0.51075269 = 10.21505\text{ m/stud}$$
- **Physical LEGO Scale Ratio** (`1 LDU = 0.4 mm`):
  $$\text{Scale} \approx 1 : 1277 \quad (\approx 1 : 1280)$$
- **For Any New Starship `.ldr` Model (Length $L_{\text{LDU}}$ or Studs $S$):**
  - Real-world length in meters:
    $$L_{\text{meters}} = L_{\text{LDU}} \times 0.51075269 \quad \text{or} \quad L_{\text{meters}} = S \times 10.21505$$
  - Direct 1:1 real-meter LDraw CLI import flag:
    `--scale 0.510753`
  - Scaling an existing `0.10`-unit CAD model (like `Avenger_Modernized.tdcad`) into 1:1 real-meter Film Studio space:
    $$\text{ScaleMultiplier} = \frac{665.0}{130.2} \approx 5.107527$$

### Calculated Fleet Lengths (From Measured `Models\Unconverted\` LDU Bounds)

| Starship Model | Raw LDraw Length (LDU) | Length (Studs) | Calculated Canonical Length (`m`) | Calculated Beam (`m`) |
|---|---:|---:|---:|---:|
| **Avenger Class Battlecruiser** *(anchor)* | `1302.00` | `65.1` | **`665.0 m`** | `122.6 m` |
| **Mercury Class Transport** | `994.00` | `49.7` | **`507.7 m`** | `143.0 m` |
| **Petrov Frigate** | `984.12` | `49.2` | **`502.6 m`** | `81.7 m` |
| **Kirov Class Dreadnaught / Destroyer** | `980.00` | `49.0` | **`500.5 m`** | `191.0 m` |
| **Vigilant Class Frigate** | `826.00` | `41.3` | **`421.9 m`** | `110.3 m` |
| **Alexandrovna Corvette** | `463.12` | `23.2` | **`236.5 m`** | `51.1 m` |

---

## 2. Aircraft / Carrier Fighter Scale Conversion (Minifig Scale)

Fighters and aircraft were originally built at **LEGO minifigure scale** (`1 minifig ≈ 96 LDU ≈ 1.80 m` human), NOT capital-ship scale:

$$k_{\text{minifig}} = \frac{1.80\text{ m}}{96\text{ LDU}} = 0.01875\text{ m/LDU} = 0.375\text{ m/stud} \quad (\approx 1 : 47)$$

Or, if a specific fighter has a known canonical real-world length $L_{\text{known}}$:

$$k_{\text{custom}} = \frac{L_{\text{known}}}{L_{\text{LDU}}}$$

### Reference Fighter Sizes at Minifig Scale (`0.01875 m/LDU`)

| Fighter Model | Raw LDU (`W × H × L`) | Calculated Length (`m`) | Calculated Wingspan (`m`) | Ratio vs. 665m Avenger |
|---|---|---:|---:|---:|
| **F-09 Carrier Fighter — Valkyrie** | `648.1 × 197.4 × 586.0` | **`11.0 m`** | `12.2 m` | `1 : 60.5` |
| **F-11 Heavy Fighter — Stuka** | `804.0 × 204.3 × 856.0` | **`16.1 m`** | `15.1 m` | `1 : 41.4` |

---

## 3. Model Registry (`Models\model_registry.json`) & Multi-Scale Scene Composition
Registered models, their measured CAD dimensions, canonical real-world lengths, and length notes are maintained in **`Models\model_registry.json`** and accessed programmatically via `ModelRegistry` (`src/Tdcad.Core/FilmStudio/ModelRegistry.cs`) or via CLI:
```powershell
dotnet run --project src/Tdcad.LDrawCli -- registry list
dotnet run --project src/Tdcad.LDrawCli -- registry measure --in "Models\MyShip\MyShip.tdcad"
```

### Currently Registered Modernized Models
| Registry ID | Model | Scale Class | Measured CAD (`W × H × L`) | Canonical Real Length | Relative Scale vs. Avenger |
|---|---|---|---:|---:|---:|
| `avenger_battlecruiser` *(anchor)* | **Avenger Class Battlecruiser** | `CapitalStarship` | `28.88 × 42.25 × 133.88` | **`665.0 m`** | `1.0000×` |
| `kirov_destroyer` | **Kirov Class Destroyer** | `CapitalStarship` | `34.86 × 24.16 × 96.21` | **`477.9 m`** *(~439 m hull)* | `1.0000×` |

When composing multi-scale renders or Film Studio battles, use `ModelRegistry`:
- `registry.GetRealWorldScaleFactor(modelId)` → uniform multiplier to bring any registered `.tdcad` model to **1:1 real-world meters**.
- `registry.GetRelativeScaleFactor(modelId, referenceModelId)` → exact uniform multiplier to place `modelId` into `referenceModelId`'s native CAD space (e.g., `1.0000×` for Kirov beside Avenger, or `~0.037×` for a minifig-scale fighter beside Avenger/Kirov).
- `registry.FormatCombinedRefLine(modelId, pos, rot, referenceModelId)` → emits a ready-to-paste `REF ... POS ... ROT ... SCALE ...` line for combined `.tdcad` scenes.
