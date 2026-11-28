---
name: game-art-2d
description: Workflow for coherent game sprites, tilesets, UI graphics and frame-by-frame animations with Unity-ready exports.
---
# 2D game art pipeline

1. Define art direction, gameplay size, camera resolution, PPU, palette, layering, alpha, lighting and reference constraints.
2. Choose pixel/vector/painted workflow deliberately. Find supported editor/MCP features; consult tool-bootstrap before installing missing tools.
3. Establish a style sheet: proportions, line weights, contrast, palette, highlights/shadows and naming. Validate silhouettes at actual on-screen size.
4. Produce editable source where available and clean lossless transparent exports. Pixel art uses nearest-neighbor resampling; no accidental antialiasing or stray pixels.
5. For animation specify per-frame size, counts, clip names, FPS, loop and pivot consistency; verify spritesheet boundaries.
6. For tilesets specify grid, edge transitions, variant naming and collision metadata where requested; check seams.
7. For Unity handoff document Sprite import type, slicing, pixels-per-unit, filter mode, compression, atlas grouping, animation mapping and UI 9-slice when applicable.
8. Supply source/export paths, constraints, screenshots only if genuinely rendered, and checks performed.
