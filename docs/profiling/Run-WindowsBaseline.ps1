param([string]$Revision = 'ee707a9', [ValidateRange(1,20)][int]$Repetitions = 3)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path "$PSScriptRoot/../..").Path
Push-Location $repo
try {
    $source = (git rev-parse --verify "$Revision^{commit}").Trim()
    if ($LASTEXITCODE) { throw "Invalid revision $Revision" }
    $run = Join-Path $repo ("Logs/wvp-" + [guid]::NewGuid().ToString('N').Substring(0,8))
    $project = Join-Path $run 'p'
    New-Item -ItemType Directory $project | Out-Null
    Write-Host "Diagnostic output: $run"

    function Get-ProductionState {
        $profile = Join-Path (Split-Path $env:LOCALAPPDATA) 'LocalLow/DefaultCompany/Minesweeper'
        $files = @(Get-ChildItem -LiteralPath $profile -File -Recurse -Force -ErrorAction SilentlyContinue |
            Sort-Object FullName | ForEach-Object {
                [ordered]@{ path=$_.FullName.Substring($profile.Length); length=$_.Length
                    mtime=$_.LastWriteTimeUtc.Ticks; hash=(Get-FileHash -LiteralPath $_.FullName).Hash }
            })
        $keys = @('HKCU:\Software\DefaultCompany\Minesweeper', 'HKCU:\Software\Unity\UnityEditor\DefaultCompany\Minesweeper')
        $prefs = @(foreach ($path in $keys) {
            $key = Get-Item -LiteralPath $path -ErrorAction SilentlyContinue
            if ($null -eq $key) { 'missing'; continue }
            $serialized = @(foreach ($name in ($key.GetValueNames() | Sort-Object)) {
                [ordered]@{ name=$name; kind=$key.GetValueKind($name).ToString(); value=$key.GetValue($name) }
            }) | ConvertTo-Json -Compress -Depth 8
            $sha = [Security.Cryptography.SHA256]::Create()
            try { [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes([string]$serialized))) }
            finally { $sha.Dispose(); $key.Dispose() }
        })
        [ordered]@{ profileExists=(Test-Path -LiteralPath $profile); files=$files; prefs=$prefs
            inputs=@(git status --porcelain -- Assets Packages ProjectSettings); head=(git rev-parse HEAD).Trim()
        } | ConvertTo-Json -Compress -Depth 8
    }

    $before = Get-ProductionState
    $before | Set-Content "$run/production-before.json"
    $env:WINDOWS_VISUAL_PROBE_OUTPUT = $run
    try {
        git archive --format=tar --output="$run/source.tar" $source Assets Packages ProjectSettings
        if ($LASTEXITCODE) { throw 'git archive failed' }
        tar -xf "$run/source.tar" -C $project
        if ($LASTEXITCODE) { throw 'tar extraction failed' }
        Remove-Item -LiteralPath "$run/source.tar"
        # The diagnostic renderer needs debug shader variants that production strips.
        $urpGlobals = "$project/Assets/UniversalRenderPipelineGlobalSettings.asset"
        $globals = [IO.File]::ReadAllText($urpGlobals)
        if ($globals -notmatch 'm_StripRuntimeDebugShaders: [01]') { throw 'URP debug stripping setting missing' }
        [IO.File]::WriteAllText($urpGlobals, ($globals -replace 'm_StripRuntimeDebugShaders: 1',
            'm_StripRuntimeDebugShaders: 0'))
        Copy-Item "$PSScriptRoot/WindowsVisualProbe.cs" "$project/Assets/WindowsVisualProbe.cs"
        New-Item -ItemType Directory "$project/Assets/Editor/WindowsVisualProbe" | Out-Null
        Copy-Item "$PSScriptRoot/BuildWindowsVisualProbe.cs" "$project/Assets/Editor/WindowsVisualProbe/"
        $version = (Get-Content "$project/ProjectSettings/ProjectVersion.txt" -TotalCount 1).Split(' ')[1]
        unity run $project --editor-version $version --timeout 1500 --no-tail --log-file "$run/editor.log" -- -buildTarget StandaloneWindows64 -executeMethod BuildWindowsVisualProbe.Run
        if ($LASTEXITCODE -or !(Test-Path "$run/build.txt")) { throw "Diagnostic build failed. See $run/editor.log" }

        $exe = Join-Path $run 'player/MinesweeperProbe.exe'
        $pe = [IO.File]::ReadAllBytes($exe)
        $machine = [BitConverter]::ToUInt16($pe, [BitConverter]::ToInt32($pe, 0x3c) + 4)
        if ($machine -ne 0x8664) { throw "Unexpected PE machine $machine" }

        $trials = @(for ($index = 1; $index -le $Repetitions; $index++) {
            $sample = Join-Path $run "trial-$index"
            New-Item -ItemType Directory $sample | Out-Null
            $env:WINDOWS_VISUAL_PROBE_SAMPLE = $sample
            $watch = [Diagnostics.Stopwatch]::StartNew()
            $playerArgs = @('-screen-width','390','-screen-height','844','-screen-fullscreen','0','-force-d3d11',
                '-logFile',('"{0}/player.log"' -f $sample))
            # The Player must present frames for the render counters to advance.
            $player = Start-Process -FilePath $exe -PassThru -ArgumentList $playerArgs
            if (!$player.WaitForExit(180000)) {
                $player.Kill()
                throw "Diagnostic Player timeout PID $($player.Id)"
            }
            if ($player.ExitCode -ne 0) { throw "Diagnostic Player failed. See $sample" }
            $result = Get-Content "$sample/samples.json" -Raw | ConvertFrom-Json
            $result | Add-Member -NotePropertyName processMs -NotePropertyValue $watch.Elapsed.TotalMilliseconds
            if ($result.scenes.Count -ne 4 -or $result.overdraw.Count -ne 5 -or !$result.development) {
                throw "Incomplete diagnostic result in $sample"
            }
            foreach ($scene in $result.scenes) {
                if ($scene.idle.Count -ne 30 -or $scene.layoutMs.Count -ne 12 -or
                    ($scene.idle | Where-Object { $_.draws -le 0 -or $_.setPass -le 0 })) {
                    throw "Invalid frame or layout samples for $($scene.scene) in $sample"
                }
                if ($scene.workingSetBytes -le 0 -or $scene.privateBytes -le 0) {
                    throw "Process memory unavailable for $($scene.scene) in $sample"
                }
            }
            if ($result.product -notlike 'Minesweeper Visual Probe *' -or
                (Split-Path $result.persistentPath -Leaf) -ne $result.product) {
                throw 'Unexpected persistent data namespace'
            }
            $result
        })
    }
    finally {
        $after = Get-ProductionState
        $after | Set-Content "$run/production-after.json"
        Remove-Item Env:WINDOWS_VISUAL_PROBE_OUTPUT,Env:WINDOWS_VISUAL_PROBE_SAMPLE -ErrorAction SilentlyContinue
    }
    if ($before -cne $after) { throw 'Production state changed during diagnostic run' }
    [ordered]@{ revision=$source; build=(Get-Content "$run/build.txt"); architecture='x64'; graphics='D3D11'
        backend='Mono'; diagnosticExeSha256=(Get-FileHash $exe).Hash; productionStateUnchanged=$true
        trials=$trials } | ConvertTo-Json -Depth 15 | Set-Content "$run/results.json"

    $scratch = (Resolve-Path -LiteralPath $project).Path
    $expectedScratch = Join-Path (Resolve-Path -LiteralPath $run).Path 'p'
    if ($scratch -cne $expectedScratch) { throw "Unexpected generated project path: $scratch" }
    Remove-Item -LiteralPath $scratch -Recurse -Force
}
finally {
    Pop-Location
}




