# Student 4 — Urban Semantic Mapping and Visualization

**Project:** Autonomous Driving in an Urban Environment (Unity 2022.3.62f3, URP)
**Module folder:** `Assets/TeleopStudentModules/Modules/04_SemanticPerception/`
**Scene objects:** `04_UrbanSemantic` (logic) and the `04` panel inside `StudentUI_Canvas` (UI)

The module builds a simple semantic representation of the city around the `Pilot_Car`.
It uses the known Unity objects and their names (ground truth), not a perception or ML pipeline,
as allowed by the project README.

---

## 1. Features

| README task | Implementation |
|---|---|
| Define semantic categories | `Road`, `Sidewalk`, `Building`, `StaticObject`, `Vehicle`, `Pedestrian`, `EgoVehicle` |
| Assign labels / colors | Automatic labeling at start + semantic color view (key **V**) |
| Local semantic map | Top-down minimap that follows the `Pilot_Car` (80 × 80 m), always in semantic colors |
| Static vs dynamic | Objects with a movement script are dynamic (red); everything else is static |
| Enable / disable layers | Clickable legend buttons on the minimap, or keys **1–4** |

Panel 04 also lists the nearest labeled objects with their distance to the car, filtered by the
**STATIC / MOVING** buttons (starter-kit panel, now fed by the automatic labels).

---

## 2. Controls (Play mode, click the Game view first)

| Input | Action |
|---|---|
| **V** | Main view: normal ↔ semantic colors |
| **N** | Show / hide the minimap (and its legend) |
| **1 / 2 / 3 / 4** (top row or numpad) | Toggle Roads / Buildings / Static / Moving layers |
| Legend buttons on the minimap | Same as keys 1–4 (button fades when the layer is OFF) |
| STATIC / MOVING buttons (panel 04) | Filter the object list |
| Arrow keys (or ZQSD on AZERTY) | Drive the `Pilot_Car` (provided controller) |

> N is used instead of M because M is in a different place on AZERTY keyboards.

---

## 3. Semantic categories and colors

| Category | Color | Source |
|---|---|---|
| Road | dark gray | Ground texture: dark asphalt / yellow lines |
| Sidewalk | light gray | Ground texture: light concrete |
| Building | blue | `city_map` parts named `Filler_*`, `LM_*`, `Projects*`, `FFactory*` |
| Static object | green | Lamps, stop lights, parked car, standing pedestrians, other props |
| Moving object | red | Objects with `StreetRouteMover` or `WalkingPedestrian` |
| Ego vehicle | white | `Pilot_Car` (+ cyan marker on the minimap) |

---

## 4. Scripts

| File | Role |
|---|---|
| `SemanticTag.cs` | `SemanticCategory` enum + small component storing the category and `isDynamic` of one object |
| `SemanticAutoLabeler.cs` | Labels the whole scene at start (name rules for `city_map`, movement scripts for actors); also adds the starter-kit `SemanticSceneLabel` so objects appear in panel 04 |
| `SemanticColorizer.cs` | Stores original materials, builds semantic materials once, switches with **V**; exposes `SetMaterials()` |
| `SemanticGround.shader` | Unlit shader for the ground mesh: classifies each pixel as road or sidewalk by brightness and saturation of the original texture |
| `SemanticMinimap.cs` | Orthographic camera above the car → `MinimapRT` → RawImage; swaps to semantic materials only while this camera renders |
| `SemanticLayerController.cs` | Shows / hides layers in both views (renderer on/off), keys 1–4 and legend buttons |

Starter-kit files used (not modified): `SemanticPerceptionModule.cs`, `SemanticSceneLabel.cs`, `SceneTeleopDataSource.cs`.

---

## 5. How it works

1. **Labeling (Awake).** `SemanticAutoLabeler` runs before other scripts. Each direct child of
   `city_map` is classified by its name prefix (editable in the Inspector). Cars and pedestrians are
   found anywhere in the scene by name; they are dynamic if they have a movement script.
2. **Semantic view.** `SemanticColorizer` caches every renderer's original materials and a matching
   array of unlit semantic materials, so switching is a simple array swap.
3. **Road vs sidewalk.** The city ground (`BD_ConcreteBlock1`) is a single mesh with roads painted on
   its texture. `SemanticGround.shader` re-reads that texture: dark or saturated pixels → road,
   light pixels → sidewalk (threshold adjustable live: *Asphalt Threshold*).
4. **Minimap.** Using URP `beginCameraRendering` / `endCameraRendering`, semantic materials are applied
   only during the minimap camera's render, so the main view can stay normal at the same time.
5. **Layers.** Hiding a layer disables the renderers of its objects (physics and logic are untouched),
   so it affects the main view and the minimap together.

---

## 6. Scene setup

- `04_UrbanSemantic/SemanticAutoLabeler`: `SemanticAutoLabeler`, `SemanticColorizer`,
  `SemanticMinimap`, `SemanticLayerController`
- `04_UrbanSemantic/SemanticMinimapCamera`: orthographic camera, Output Texture = `MinimapRT`, no Audio Listener
- `04` panel → `SemanticMinimapImage` (RawImage, `MinimapRT`) with children `LayerButtons` (4 buttons),
  `MinimapTitle`, `EgoMarker`
- `SharedData` → *Scene Teleop Data Source* → **Husky Root = `Pilot_Car`** (needed for distances; shared with the team)

---

## 7. Integration notes

- **New vehicles / pedestrians** (e.g. Student 2 traffic) are labeled automatically if their name
  contains `Car` / `Pedestrian` or they use `StreetRouteMover` / `WalkingPedestrian`.
- **New city parts:** add their name prefix to *Building / Road / Sidewalk Prefixes* in the Inspector (no code change).
- The module only reads the scene; it never moves objects or changes physics.
- Pedestrian safety zones are left to Student 3 (Pedestrian Awareness module).

---
- **Prefabs** (`04_SemanticPerception/Prefabs/`):
  - `04_UrbanSemantic` — logic (labeler, colorizer, minimap, layer controller, minimap camera)
  - `SemanticMinimapImage` — minimap UI; place it inside the panel 04 of `StudentUI_Canvas`
    (Pos X 250, Pos Y -15, 240 × 240)
- **After dropping both prefabs into a scene, re-link:**
  - *Semantic Minimap → Minimap Image* = `SemanticMinimapImage`
  - *Semantic Layer Controller → Road / Building / Static / Moving Button* = `BtnRoad` / `BtnBuilding` / `BtnStatic` / `BtnMoving`
  - *SharedData → Scene Teleop Data Source → Husky Root* = `Pilot_Car` 
## 8. Testing

| Test | Result |
|---|---|
| Labels created at start, no console errors | OK |
| Semantic view on / off (V) | OK |
| Minimap follows the car while driving; N hides / shows it | OK |
| Each layer toggles in both views; all OFF → all ON restores everything | OK |
| STATIC / MOVING list filters | OK |
| Duplicated `Moving Car` is labeled moving automatically | OK |

---

## 9. Limitations

- Labels come from object names and scripts (ground truth), not from sensor perception.
- Roads and sidewalks share one mesh; the split is a texture heuristic, so cracks or shadows can be
  misclassified in small spots.
- Objects whose names do not match any rule are treated as *StaticObject* (listed in the Console).
- Frame rate in the Editor depends on the Game-view resolution (4 cameras render each frame);
  Full HD is recommended.
