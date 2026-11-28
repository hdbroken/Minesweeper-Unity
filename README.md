# Codex Game Agents — portable template

Reusable English-language specialist agents and project Skills for Unity, Blockbench voxel art, 2D art and Blender 3D. No third-party MCP installation is bundled or performed.

## Contents
- `AGENTS.md`: project-wide behavior, agent routing, Unity editor-first policy and approvals.
- `.codex/agents/*.toml`: four role-focused Codex subagent instructions.
- `.agents/skills/*/SKILL.md`: five domain/operations skills plus a Microsoft C# code-style skill.
- `templates/unity-csharp.editorconfig`: optional style enforcement starter. **Merge deliberately** with existing `.editorconfig`; do not overwrite.
- `templates/mcp-proposal.md`: permission template for additional tools.

## Install into any project
Copy `AGENTS.md`, `.codex/`, and `.agents/` into the target repository's root. Merge `AGENTS.md` and any existing folders when present. Keep `templates/` as reusable reference. Review supported agent configuration and Skills paths for your installed Codex version. Restart/reload Codex if needed.

Optional: copy or merge the C# rules from `templates/unity-csharp.editorconfig` into the target project's `.editorconfig`; ensure no contradictory `root=true` files accidentally override local policy. Unity language/compiler versions can lag behind recent .NET tooling; prefer Unity Editor compilation validation.

## Invocations
- "Use unity_expert to build the level in saved Unity scenes and reusable prefabs, following Microsoft's C# conventions; no runtime scene construction."
- "Use voxel_artist to build a textured Blockbench asset with editable source and Unity export."
- "Use game_artist_2d to create a coherent sprite sheet and Unity import instructions."
- "Use blender_artist for an optimized textured, rigged and animated character; validate the exports."
- "Check required MCPs and Skills first; ask me before installing or configuring any missing dependencies."

If Codex lacks subagent support, follow the corresponding TOML developer_instructions directly. Agent config does not itself install or grant access to apps, tools or MCP endpoints. Not all hosts expose Unity or DCC editing tools; do not misrepresent missing capabilities.

## Unity asset rule
All initial game objects, cameras, lights, UI, components and serialized references belong in persistent scenes/prefabs. Prefabs for reusable objects, scenes for composition. No bootstrapping scene assembly in Awake/Start. Creating instances of already-authored prefabs during runtime is an opt-in exception requiring approval for the individual case.

## Quality assurance
C# code quality is not achieved by a prompt alone. Use compatible Editor compilation, EditMode/PlayMode tests, lint/analyzers and actual prefab/scene inspection. Art deliverables must be actual editable sources and verified exports when tools permit. Always report limitations.

## Official references
- Codex subagents: https://developers.openai.com/codex/subagents
- Skills: https://developers.openai.com/codex/skills
- MCP: https://developers.openai.com/codex/mcp
- Microsoft conventions: https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions
- Microsoft naming: https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/identifier-names
- Microsoft naming rules in EditorConfig: https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/naming-rules
