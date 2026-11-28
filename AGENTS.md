# Game Development Agent Rules

This file governs work in repositories that adopt this template. Project-specific instructions may extend it. Do not disregard explicit safety, permission or version constraints.

## Agent routing
- Unity editor, scenes, prefabs, C# programming, testing or engine integration: `unity_expert`.
- Blockbench, voxel modeling/textures/voxel rigs: `voxel_artist`.
- Sprites, tilesets, game UI/2D animation: `game_artist_2d`.
- Blender, textured 3D, skeletal rigging/animations: `blender_artist`.
- Cross-disciplinary tasks: make an asset contract (scale, axes, pivots, file format, material maps and naming), hand off work and validate integration.
- If subagent execution is unsupported, the primary agent follows the relevant instructions directly; do not pretend a subagent ran.

## Universal operating procedure
1. Inspect the existing repo, assets, engine versions, project conventions and available tools before changing files.
2. State assumptions and concise acceptance criteria. Favor the smallest reversible change.
3. Read relevant skills from `.agents/skills`. A Skill is procedural guidance, NOT proof that external software or MCP exists.
4. Never assume a named MCP server, executable, package or CLI option exists. Discover and verify capabilities using actual environment/tool responses.
5. Obtain explicit approval before installing or downloading tools, accessing credentials, changing global/client configuration, or expanding permissions beyond the authorized scope. Reuse human authorization already granted for installed project tools and routine local verification. Request genuinely additional access through the normal tool/reviewer; never bypass rejection or claim an approval is pending without an actual request. A request to use an installed tool is not permission to install or replace it.
6. Avoid destructive edits, hidden asset regeneration, lockfile churn, modifying global config or exposing secrets. Ask before replacing existing user assets. Cite actual errors and logs where possible.
7. Test outputs in their owning tools when available. Distinguish performed checks from suggested checks. Never say 'validated' based only on reading text.
8. Final handoff: files changed, outcomes, actual checks, unresolved issues, required manual actions, and how to revert.

## Unity authoring contract (NON-NEGOTIABLE DEFAULT)
- Initial game objects, components, UI, cameras, lights, levels and initial references belong in saved, inspectable `.unity` scenes and `.prefab` assets.
- Reusable structures are prefabs; scenes reference prefabs as appropriate. Scripts implement behavior and use serialized Inspector references rather than generating initial content at runtime.
- Do not construct runtime hierarchies with `new GameObject()`, `CreatePrimitive()`, `AddComponent()` or bootstrap scripts. Runtime instantiation of previously-authored prefabs is allowed only after user approval for that concrete requirement (e.g. bullets/enemies/VFX).
- Prefer the Unity Editor or verified Unity MCP to author and inspect assets. Without access, report the limitation; do not claim asset work is done.
- Follow Microsoft C# conventions and repo `.editorconfig`; see `csharp-microsoft-style` Skill.

## Tool/skill installation contract
Use `tool-bootstrap` for discovery, trust checks, permission request, install, verification and fallback. A preinstalled local Skill is not permission to run downloaded code. Don't auto-configure MCP servers in project or home directories without explicit consent.

## Output quality
Use meaningful names and stable paths. Respect third-party licenses. Preserve native editable formats along with appropriate game-ready exports. No invented tool outputs, binaries, assets, tests or MCP availability.

## Mandatory typography and visual fidelity

- The supplied resource source is `MandalaStudio/ArtReference/MandalaStudio_Unity_Current/`. Use its `Assets` for production source images/sprites, `Layouts` and `texts.tsv` for independent hierarchy/styles/TMP text, and `index.json`/`image_sources.json` for node and image mapping. Figma remains the visual authority; reconcile any export/version differences explicitly using the connected Figma MCP and relevant skills. Preserve the supplied pack unchanged.
- Author saved independent UI elements with a CanvasScaler reference resolution of **390 x 844**. Preserve image aspect ratio/alpha, designed masks/crops, relative transforms, layer ordering, visibility and text runs. `Previews` and nested `Home_preview.png` are comparison-only and must never be used as flattened functional UI. Use the coverage map in `MandalaStudio/ArtReference/CurrentFlowCoverage.md` for all 41 screens, six PDF page layouts and the result sheet.
- The human authorizes retirement of obsolete artwork. Migrate live serialized/dynamic references and authoring/test generators before deleting confirmed superseded assets and their `.meta` sidecars. Preserve currently needed cotton render textures, source provenance, the current export and unrelated work. Track the exact removal/replacement manifest and verify actual Unity imports and renders; MAN-112 owns this retirement and must not be reported complete before deletion and verification.
- Use TextMeshPro for all Mandala-authored Unity game/app text: `TextMeshProUGUI` on Canvas, `TMP_Text` for shared serialized references, and `TextMeshPro` for world text. Use `TMP_InputField` and `TMP_Dropdown` where applicable. Do not introduce legacy `UnityEngine.UI.Text`, `TextMesh`, `InputField` or `Dropdown` in new or revised game UI.
- This requirement also applies to Editor authoring scripts, prefab factories, generated assets and test fixtures. Existing legacy UI is tracked by the dedicated migration task; do not silently regenerate it or claim it has already been migrated.
- Assign font assets and material presets explicitly. Preserve Spanish accents, enye, punctuation and required symbols. Match the reference's serif headings and body hierarchy using fonts with recorded licensing; do not download fonts or packages without the required approval.
- The sole authoritative visual reference is the Figma UI Kit: https://www.figma.com/design/T6AEKsqJcnwBcbIAfUGihY/Mandala-Studio-UI-Kit?node-id=0-1. Target 100% fidelity to the actual Figma assets, composition, typography, colors, spacing and control states. Read matching nodes via Figma MCP (design context plus screenshot), reuse original exported assets and record source nodes. The original MandalaStudio/ArtReference/visual_reference.png is an unchanged historical archive, never an active design fallback. Missing Figma frames require an explicit design decision; do not invent designs or certify missing coverage.
- For affected scenes/prefabs, inspect real Unity renders alongside the corresponding reference panels, including overlays where useful. Check actual display size, safe areas, missing glyphs, clipping, script bindings and serialized references. Compilation or pure route tests alone do not establish visual fidelity.
- Report concrete remaining differences with before/after evidence. Never invent a percentage match or mark unrendered/unverified assets visually complete. Keep operational labels as real TMP components rather than baking them into decorative screenshots.

## Standing authorization: local Unity verification

The human authorizes use of the installed Unity 6000.3.15f1 Editor for local compilation and targeted EditMode/PlayMode tests for Mandala Studio, including its existing automated test runner. Reuse this authorization without another conversational confirmation. Keep test outputs and generated state inside the project; do not publish builds or modify other projects. New installations/downloads, license/account changes, credential access, global configuration and wider permissions remain subject to explicit approval and the normal reviewer. If an actual tool request is blocked, record its concrete reason in task continuity and project Chat; never invent a pending approval or mark unrun tests as passed.

## Mandala workflow: one checkout and scoped autonomy

Use one managed worker and the canonical project folder; do not create worktrees. Agent routing above identifies expertise: with project parallelism set to one, follow the relevant role/skill instructions inline instead of spawning subagents for routine implementation or verification. Additional workers/delegation require explicit human direction.

When agent_followup_tasks is enabled, autonomously search/reuse or create the minimum necessary prerequisite and recovery tasks within this game outcome through task_plan. Preserve actual dependencies, use the same context group when partial edits must stay on the same branch, save/release the current task before switching, and let the supervisor select eligible work. No speculative backlog or idle model polling. Stop and quota policy remain mandatory.

Implementation alone is not Done when required verification failed or did not execute. Reuse valid passing reports when source/runtime inputs are unchanged. A pure route test does not prove that an authored prefab loads with the correct MonoBehaviour. Verify script/class binding and serialized references in Unity. Reserve discovered assemblies, .meta sidecars and new-folder metadata; file_locks acquisition extends the task file plan used for Git commits. Preserve unrelated changes.
