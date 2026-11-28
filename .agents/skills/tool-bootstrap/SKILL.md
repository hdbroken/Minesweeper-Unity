---
name: tool-bootstrap
description: Detect missing local applications, verified MCP servers and additional Skills, and obtain informed approval before installation.
---
# Safe tool discovery and setup

## Discover
1. Identify capability requested and test what actually exists: installed executable/version, `codex mcp list` if available, connected MCP tools/resources and existing Skills. Tool names vary across providers; do not fabricate them.
2. Separate these: a Skill document (instructions), an application (Unity/Blender/Blockbench/editor), an MCP client configuration and the actual running MCP server/plugin.
3. If missing, identify candidate vendor/maintainer, official repository/download, install process, compatibility with OS/versions, licensing, security considerations and maintenance status. Inspect readme/release and configuration instructions. Do not assume any third-party MCP is official.

## Ask before taking action
Present: tool name + publisher + URL, reason, scope (project/user/global), commands and files that will change, downloads/network/permission/credentials, alternatives and rollback plan. Ask for explicit YES approval. Await answer; no installation or config edits until approved. Do not bypass denied approvals.

## After approval
Install from reviewed sources only, use pinned version/checksum where appropriate, avoid arbitrary pipe-to-shell scripts, do not echo secrets, limit permissions, keep a changelog and use project-scoped config when possible. Any elevated privileges or additional steps beyond the approved plan need fresh permission.

## Verify and fallback
Check executable version/MCP handshake, enumerate actual functions, smoke-test with harmless operation, ensure Skill frontmatter/path is recognized by active Codex version, and report success/failure accurately. If blocked, offer reproducible manual steps rather than falsely claiming integration.
