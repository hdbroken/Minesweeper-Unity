---
name: unity-workflow
description: Unity engineer workflow for scene- and prefab-first editor authoring, Microsoft C# conventions, SOLID and validation.
---
# Unity editor-first delivery process

1. Read `AGENTS.md` and `csharp-microsoft-style`. Identify Unity version, installed render/input pipelines, asset layout, assembly definitions, scenes and build target.
2. Specify acceptance criteria and design the smallest set of pre-authored scenes and reusable prefabs; document prefab/scene dependency structure and naming.
3. Write behavior C# with SOLID applied pragmatically, Microsoft conventions, lifecycle safety, serializable private Inspector references and no hidden runtime world-construction.
4. Via verified Unity Editor or MCP, create/modify and SAVE `.unity` and `.prefab` assets. Keep reusable objects as prefabs; assign components and serialized references in Inspector. Preserve links and overrides.
5. Forbidden by default: `new GameObject()`, `GameObject.CreatePrimitive()`, `AddComponent()`, runtime UI/camera/hierarchy creation, bootstrapping gameplay scenes using C#. Runtime `Instantiate` of existing prefabs requires explicit scenario-specific approval and preferably pooling.
6. Inspect hierarchy, missing scripts, missing prefab links, serialized reference slots, render pipeline/material assignment, prefab overrides and scene in build settings when relevant.
7. For batch mode: detect installed Unity executable/version and verify CLI flags before use. Confirm user approval for tool installation or global config changes. A registered MCP name alone does not prove commands exist.
8. Execute available compile/Editor tests/PlayMode tests/build and check logs. If the editor cannot be run, state precisely which scene/prefab requirements remain unverified; never report completion as fully integrated.
9. Deliver file list, saved scene and prefab locations, validation results, warnings, any runtime-spawn approval and handoff instructions.
