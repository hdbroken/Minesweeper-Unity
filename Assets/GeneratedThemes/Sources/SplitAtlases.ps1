# Run against the open Editor. Uses the project-local source atlases and alpha-island boundaries.
$projectPath = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..'))
& unity command script eval --caller plugin --skill unity-cli --project-path $projectPath --format json --timeout 90 'GeneratedThemes.Editor.ThemeAtlasSlicer.RepairAll(); return "Complete sprites restored from source atlases.";'
if ($LASTEXITCODE -ne 0) { throw 'Unity atlas repair failed; inspect the CLI result.' }
