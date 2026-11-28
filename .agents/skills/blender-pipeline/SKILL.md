---
name: blender-pipeline
description: Reliable Blender asset pipeline for optimized meshes, PBR texture maps, deformable rigs, animation clips and Unity imports.
---
# Blender production checklist

1. Define target Unity version/render pipeline, scale, axes, triangle budget, texel density, PBR map set, rig/clip list and source-file ownership.
2. Discover Blender executable and real MCP capabilities; request explicit approval for any install or MCP connection through tool-bootstrap.
3. Model with clean named collections and predictable origin, transforms and normals. Confirm silhouette and deformation-friendly topology.
4. UV with manageable islands, consistent texel density, padding, and intentional overlaps; bake maps only where toolchain actually supports it.
5. Create materials and texture assets with correct data/color spaces, packed/external paths and compatible exporter settings. Check result under representative lighting.
6. Rig using predictable bone names and roll/orientation, enforce normalized weights, test deforming poses, control hierarchy and clean rest transforms.
7. Animate with named actions/clips, chosen FPS/ranges, repeat behavior and baked output if constraints don't travel through export. Test each action.
8. Save editable `.blend`, export supported FBX/glTF, import into Unity when available to confirm mesh scale, material maps, skeletal mapping and clips.
9. Provide triangle/material/texture budgets, clip inventory, actual test results and unresolved differences between source/export.
