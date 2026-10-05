# Pixel Light 2D – Height Lit Sprites

Pixel-art height-map lighting for URP 2D (Unity 6, URP 17).

## Contents
| Part | Path |
|---|---|
| Shader graph `PixelLight2D/PixelHeightLit2D` (Sprite Custom Lit) | `Runtime/Shaders/PixelHeightLit2D.shadergraph` |
| Lighting functions (normals, banding, self-shadow raymarch, cavity) | `Runtime/Shaders/PixelHeightLighting.hlsl` |
| `HeightShadowLights2D` – feeds Point/Spot lights to the shader (Burst jobs) | `Runtime/HeightShadowLights2D.cs` |
| Height Map Generator window + painter | `Editor/` → **Tools ▸ Pixel Light ▸ Height Map Generator** |
| Asteroid demo | Package Manager ▸ Samples ▸ *Asteroid Demo* |

## Setup
1. Project must use URP with a **2D Renderer**.
2. Create a material with shader **PixelLight2D/PixelHeightLit2D** and put it on your `SpriteRenderer`.
3. Open **Tools ▸ Pixel Light ▸ Height Map Generator**, pick the sprite's albedo and the material, tune **Roundness** / bumps, paint if needed, then **Generate & Assign**. This writes `<albedo>_Height.png` next to the albedo and assigns `_HeightMap`.
4. Add **HeightShadowLights2D** to any one GameObject (e.g. the camera) to enable self-shadowing and cavity darkening.
   - Leave *Lights* empty to use every Point light in the loaded scenes (spot cones included). Lights spawned at runtime (pooled explosions, flashes) are picked up automatically; no component is needed on the lights.
   - Assign the *Global Light* so its colour is used as the unshadowed ambient.

## Tips
- Import the albedo as **Point** filter, **Uncompressed**, and keep the height map the **same size** as the albedo (the generator window warns when this is wrong).
- Match the sprite's Pixels Per Unit to your Pixel Perfect Camera's *Assets PPU* to avoid uneven pixel rows.
- `_HeightStrength` around half the dome radius in pixels gives a convincing 3D read.

## Limits
- Self-shadowing: Point lights only (including spot angles). Freeform/Sprite/Global lights light the sprite but don't cast height shadows.
- 16 shadowing lights per camera (nearest chosen per camera), up to 4 cameras for split screen.
