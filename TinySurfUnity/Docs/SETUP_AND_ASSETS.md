# Tiny Surf (Unity URP) — Folder Structure & Free Asset Setup Guide

## 1. Project Folder Structure
```text
TinySurfUnity/
├── Assets/
│   ├── Art/
│   │   ├── Character/        # Mixamo Humanoid FBX + textures + hair cards
│   │   ├── Skateboard/       # Wooden deck, trucks, wheels, rope, glider wing
│   │   ├── Foliage/          # 8+ plants/trees (Oak, Willow, Fern, Reeds, LilyPad, Sunflower, TallGrass, Rock, Root)
│   │   └── Textures/         # Poly Haven wood, brick, grass, water ripple normal maps
│   ├── Audio/
│   │   ├── Loops/            # Wood wheels, water rush, wind, birds/nature
│   │   └── SFX/              # Board jump knock, water splash, wood land thud
│   ├── Prefabs/              # Pooled obstacles, gems, ramps, logs, lily pads, foliage
│   ├── Scenes/
│   │   └── TinySurf_Main.unity
│   ├── Scripts/
│   │   ├── Audio/            # SurfAudioController.cs
│   │   ├── Camera/           # SurfCameraController.cs
│   │   ├── Character/        # RiderAnimatorController.cs, SkateboardVisuals.cs
│   │   ├── Core/             # GameManager.cs, ObjectPool.cs, QualitySettingsManager.cs
│   │   ├── Environment/      # EnvironmentScatterer.cs, ZoneLightingController.cs
│   │   ├── Gameplay/         # CollectiblesAndObstacles.cs
│   │   ├── Input/            # SurfInputHandler.cs
│   │   ├── Physics/          # SurfBoardPhysics.cs
│   │   └── Water/            # WaterWakeAndSplash.cs
│   └── Shaders/
│       ├── TinySurf_SkinSSS.shader
│       ├── TinySurf_Water.shader
│       └── TinySurf_WetWood.shader
└── Docs/
    ├── SETUP_AND_ASSETS.md
    └── BUILD_WEBGL_ANDROID.md
```

---

## 2. Free Assets to Import & Where to Place Them

### A. Character & Animations — **Mixamo** (`mixamo.com`, Free, Royalty-Free)
1. Download a realistic clothed child/youth character as **FBX for Unity (.fbx)** with **Humanoid** rig.
   - Import into `Assets/Art/Character/`.
   - In Inspector → **Rig** → Animation Type: **Humanoid** → Apply.
   - Assign `TinySurf/URP/SkinSSS` to the skin material; configure hair card material with **Alpha Clipping** enabled (`URP/Lit` or `URP/Simple Lit`).
2. Download animations (In-Place where applicable) into `Assets/Art/Character/Animations/`:
   - `IdleBalance` (e.g., *Skateboarding Idle* / *Balancing*)
   - `CarveLeft` / `CarveRight` (blend tree driven by `Steer` float `-1..1`)
   - `Crouch` (*Crouch Idle*)
   - `Jump`, `Airborne` (*Falling Idle*), `Land` (*Hard Landing*), `Glide` (*Floating / Hang Gliding*), `Wobble`, `Fall`
3. Create an **Animator Controller** with **IK Pass** checked on Layer 0 so `RiderAnimatorController.OnAnimatorIK` locks both feet to `leftFootTarget` and `rightFootTarget` on the board.

### B. Surface Textures & Skybox — **Poly Haven** (`polyhaven.com`, CC0)
Import into `Assets/Art/Textures/`:
- **Wooden Skateboard Deck**: *Wood Planks* or *Fine Wood* (Albedo + Normal) → assign to `TinySurf/URP/WetWood`.
- **Brick Tunnel**: *Red Brick* / *Mossy Brick* (Albedo + Normal + Roughness) → assign to tunnel arch mesh.
- **Manicured Grass & Soil**: *Grass* / *Forest Ground* textures → assign to spline road/terrain shader.
- **Overcast Skybox**: Any *Overcast Meadow / Park* HDRI → convert to Cubemap and assign in **Window → Rendering → Lighting → Skybox Material**.
- **Water Ripple Normal Map**: Seamless water normal map (from Poly Haven or Unity Standard Assets) → assign to `TinySurf/URP/Water` (`_NormalMap`).

### C. Macro Plants, Trees & Rocks (8+ Assets) — **Quaternius** (`quaternius.com`, CC0) & **Poly Haven**
Import into `Assets/Art/Foliage/` (enable **GPU Instancing** on all foliage materials and set up **LOD Groups**):
1. `OakTree` (Quaternius Nature Pack)
2. `WillowTree` (Quaternius Nature Pack)
3. `Fern` (Poly Haven / Quaternius)
4. `Reeds` (Quaternius) — mark `waterEdgeOnly = true` in `EnvironmentScatterer`
5. `LilyPad` (Quaternius) — mark `waterEdgeOnly = true`
6. `Sunflower` (Quaternius)
7. `TallGrass` (Mesh + GPU Instanced Material for `EnvironmentScatterer.grassMesh`)
8. `Rock` (Poly Haven / Quaternius)
9. `Root` (Quaternius / Poly Haven)

### D. Audio — **Freesound.org** (CC0) & **Pixabay** (Royalty-Free)
Import into `Assets/Audio/Loops/` and `Assets/Audio/SFX/`:
- `wheels_wood_loop.wav` (Freesound: skateboard rolling on wood/concrete)
- `water_rush_loop.wav` (Freesound/Pixabay: fast stream / wake rush)
- `wind_loop.wav` (Pixabay: soft wind)
- `birds_nature_loop.wav` (Pixabay: garden birds & leaves)
- `board_jump_knock.wav` (Freesound: wood skateboard ollie pop)
- `water_splash.wav` (Freesound: splash burst)
- `land_wood_thud.wav` (Freesound: board landing on wood)

---

## 3. Scene Wiring Checklist (`TinySurf_Main.unity`)
1. **URP Asset**: Enable **Depth Texture** (`Opaque Texture` optional) so `TinySurf_Water.shader` depth-based color and shoreline foam work.
2. **Track**: Create `Track` GameObject with `TrackSpline` + `WaterSurfaceSampler` + child control point Transforms forming a smooth curve across 0–3200m.
3. **Player**: Create `PlayerRoot` with `SurfBoardPhysics`, `SkateboardVisuals`, `WaterWakeAndSplash`, and child `Rider` (`Animator` + `RiderAnimatorController`) + `Skateboard` mesh + `HangGliderWing` mesh.
4. **Camera**: Main Camera with `SurfCameraController` + `UniversalAdditionalCameraData` (Post Processing enabled).
5. **Post-Processing Volume**: Global Volume with `Bloom`, `ColorAdjustments`, and `DepthOfField` (Bokeh/Gaussian for macro look) wired to `ZoneLightingController`.
6. **UI Canvas**: Add Left / Right / Jump touch buttons wired to `SurfInputHandler.SetTouchLeft`, `SetTouchRight`, `SetTouchJump` via `EventTrigger` (`PointerDown` = `true`, `PointerUp` = `false`).
