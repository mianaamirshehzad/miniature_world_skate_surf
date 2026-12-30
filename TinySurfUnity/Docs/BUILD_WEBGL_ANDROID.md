# Tiny Surf (Unity URP) — WebGL & Android Build & Test Guide

## 1. Performance Settings for 60 FPS (Mobile & WebGL)
- **URP Pipeline Asset**:
  - HDR: Enabled (for soft bloom), MSAA: **2x** (or Disabled on Low tier).
  - Shadow Resolution: **1024** (Main Light only, 2 cascades max).
  - **Depth Texture**: Enabled (required for `TinySurf_Water.shader`).
- **Baking & Instancing**:
  - Bake static lightmaps for the **Brick Tunnel** (`Baked Global Illumination` + `Subtractive` or `Shadowmask`).
  - Enable **Enable GPU Instancing** on all foliage, gem, and obstacle materials.
  - Use `LODGroup` (LOD0 100%, LOD1 45%, Culled at 75m) on Oak/Willow trees and rocks.
- **Quality Tiers** (`QualitySettingsManager.cs`):
  - `Low`: 35% grass density, reduced water ripple strength, DoF & Bloom disabled.
  - `Medium` (Default): 70% grass density, Bloom + DoF enabled.
  - `High`: 100% grass density, full water normals & post-processing.

---

## 2. WebGL Export Settings
1. **File → Build Settings → WebGL → Switch Platform**.
2. **Player Settings → Publishing Settings**:
   - Compression Format: **Brotli** (fallback: Gzip if host does not serve `Content-Encoding: br`).
   - Decompression Fallback: **Checked**.
3. **Player Settings → Other Settings**:
   - Color Space: **Linear** (WebGL 2.0).
   - Auto Graphics API: **WebGL 2.0 only** (required for `DrawMeshInstanced` and URP Depth Texture).
   - Strip Engine Code: **Checked** (`Managed Stripping Level: Medium`).

---

## 3. Android Export Settings
1. **File → Build Settings → Android → Switch Platform**.
2. **Player Settings → Other Settings**:
   - Scripting Backend: **IL2CPP**.
   - Target Architectures: **ARM64** (and ARMv7 if supporting older 32-bit devices).
   - Graphics APIs: **Vulkan** + **OpenGLES3**.
   - Minimum API Level: **Android 7.0 (API 24)**.
3. **Texture Compression**: Set Android build texture compression to **ASTC**.

---

## 4. Stage-by-Stage Verification Checklist
- **Stage 1 (Grey-Box Physics)**: Press Play, steer with `A/D` or arrows, jump with `Space`. Verify 4-point spring-damper ride height, slower lateral grip & drag on water, planing vs sinking below `minPlaningSpeed`, `0.1s` coyote time, and respawn at last pond when missing water.
- **Stage 2 (Character & Board)**: Verify Mixamo Humanoid transitions (`Idle`, `Carve`, `Crouch`, `Jump`, `Airborne`, `Land`, `Glide`, `Wobble`, `Fall`), Foot IK locking feet to deck, wheel spin, and wood darkening (`_Wetness`) on water.
- **Stage 3 (Environment)**: Ride through all 4 spline zones (`ManicuredGrass` → `WildGarden` → `BrickTunnel` → `PondsAndRiver`) and confirm seamless fog/lighting/exposure blending and 8+ pooled/instanced foliage assets.
- **Stage 4 (Water & Audio)**: Verify depth-colored reflective water, wake trail, landing splash bursts, speed-scaled water-rush pitch/volume, board jump knocks, and tunnel `AudioReverbZone` echo.
- **Stage 5 (Polish & Targets)**: Test `QualitySettingsManager` Low/Medium/High tiers, verify 60 fps in Unity Profiler, and export WebGL + Android builds.
