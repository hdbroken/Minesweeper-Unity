---
name: blockbench-voxel
description: Production process for editable Blockbench models, pixel textures, animated voxel assets and engine exports.
---
# Blockbench voxel asset workflow

1. Read tool-bootstrap. Confirm which Blockbench application/version or MCP tools actually exist; inspect supported model formats and export functionality.
2. Confirm silhouette, game camera, cube units, pivot, texture atlas size, palette, animation list and performance constraints.
3. Build clean named cubes/groups/bones; favor purposeful proportions and editability. UV unwrap to pixel grid and check texture seams, palette consistency and filtering.
4. Save native editable `.bbmodel` when supported; if unavailable, disclose alternative source format.
5. For animations, verify bone structure, keyframes, clip name, loop frame and export support. Validate each clip rather than merely naming it.
6. Export appropriate Unity-compatible formats only if actually supported; check transforms, pixelated look and texture assignment in destination tool where possible.
7. Hand off source, exported mesh/texture, scale/pivot/clip metadata and observed checks. Never assert a Blockbench MCP was used unless verified.
