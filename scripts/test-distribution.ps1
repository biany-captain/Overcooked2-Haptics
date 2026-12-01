param([string]$PluginDll = '')
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
if (!$PluginDll) { $PluginDll = Join-Path $repoRoot 'artifacts\OC2Haptic.dll' }
if (!(Test-Path -LiteralPath $PluginDll)) { throw 'Build artifacts/OC2Haptic.dll before testing distribution.' }
$cacheRoot = Join-Path $repoRoot '.cache'
$fixtureRoot = Join-Path $cacheRoot ('distribution-test-' + [guid]::NewGuid().ToString('N'))
$fixture = Join-Path $fixtureRoot 'workspace'
$failures = 0
$checks = 0
function Check-Distribution([string]$Name,[bool]$Passed) {
    $script:checks++
    if ($Passed) { Write-Output ('PASS ' + $Name) }
    else { $script:failures++; Write-Output ('FAIL ' + $Name) }
}
function Add-Fixture([string]$Relative) {
    $path = Join-Path $fixture $Relative
    New-Item -ItemType Directory -Path (Split-Path -Parent $path) -Force | Out-Null
    [IO.File]::WriteAllText($path,'synthetic packaging fixture; no private data')
}
try {
    New-Item -ItemType Directory -Path $fixture -Force | Out-Null
    # Copy public development inputs into isolation, then inject synthetic leaks.
    foreach ($folder in @('src','tests','scripts','docs','config','assets')) {
        $files = Get-ChildItem -LiteralPath (Join-Path $repoRoot $folder) -Recurse -File |
            Where-Object { $_.FullName -notmatch '\\(bin|obj|\.cache|__pycache__|superpowers|audio_wav|audio_ogg)\\' -and
                $_.Name -ne 'progress.md' -and $_.Name -notlike '.env*' }
        foreach ($file in $files) {
            $relative = $file.FullName.Substring($repoRoot.Length + 1)
            $destination = Join-Path $fixture $relative
            New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
            Copy-Item -LiteralPath $file.FullName -Destination $destination
        }
    }
    foreach ($name in @('README.md','CHANGELOG.md','NuGet.Config','.gitignore','.gitattributes','OC2Haptic.sln')) {
        $path = Join-Path $repoRoot $name
        if (Test-Path -LiteralPath $path) { Copy-Item -LiteralPath $path -Destination (Join-Path $fixture $name) }
    }
    $artifact = Join-Path $fixture 'artifacts'
    New-Item -ItemType Directory -Path $artifact -Force | Out-Null
    Copy-Item -LiteralPath $PluginDll -Destination (Join-Path $artifact 'OC2Haptic.dll')
    $injected = @('assets/audio/user-v1.7/original.MP3','assets/audio/source/render.ogg',
        'assets/audio/source/audio_wav/duplicate.wav','assets/audio/source/audio_ogg/duplicate.ogg',
        'assets/audio/source/.cache/trace.json','assets/audio/source/cache/trace.txt',
        'assets/audio/source/local.cfg','assets/audio/source/.env.local',
        'assets/audio/source/draft.tmp','assets/audio/source/draft.bak','assets/audio/source/test.zip',
        'config/personal.cfg','docs/evidence/private.log','docs/evidence/local.cfg','docs/evidence/.cache/trace.json',
        'src/OC2Haptic.Plugin/obj/intermediate.json',
        'src/OC2Haptic.Plugin/bin/private.exe','docs/progress.md','docs/superpowers/private.md')
    foreach ($path in $injected) { Add-Fixture $path }
    & (Join-Path $fixture 'scripts/package.ps1') -SkipBuild *> (Join-Path $fixtureRoot 'package-output.txt')
    $version = [Reflection.AssemblyName]::GetAssemblyName($PluginDll).Version.ToString(3) + '-alpha'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    foreach ($kind in @('runtime','source')) {
        $name = if ($kind -eq 'runtime') { "OC2Haptic-$version.zip" } else { "OC2Haptic-$version-source.zip" }
        $zip = [IO.Compression.ZipFile]::OpenRead((Join-Path $artifact $name))
        try {
            $entries = @($zip.Entries | Where-Object { $_.Name } | ForEach-Object { $_.FullName.Replace('\','/') })
            $audioPrefix = if ($kind -eq 'runtime') { 'BepInEx/plugins/OC2Haptic/audio/' } else { 'assets/audio/' }
            $audioLeaks = @($injected | Where-Object { $_.StartsWith('assets/audio/') } | ForEach-Object {
                $audioPrefix + $_.Substring('assets/audio/'.Length)
            })
            Check-Distribution "$kind excludes injected compressed audio caches and private files" (@($audioLeaks | Where-Object { $entries -contains $_ }).Count -eq 0)
            Check-Distribution "$kind retains14 WAV and12 MIDI assets" (
                @($entries | Where-Object { $_ -like ($audioPrefix+'*.wav') }).Count -eq 14 -and
                @($entries | Where-Object { $_ -like ($audioPrefix+'*.mid') }).Count -eq 12)
            Check-Distribution "$kind retains source license pack metadata and reproducible scripts" (
                $entries -contains ($audioPrefix+'SOURCES.md') -and
                $entries -contains ($audioPrefix+'licenses/GPL-2.0.txt') -and
                $entries -contains ($audioPrefix+'user-v1.7/SOURCES.md') -and
                $entries -contains ($audioPrefix+'turbo_swing/pack.ini') -and
                $entries -contains ($audioPrefix+'source/ultra-victory-v3/build_music.py'))
            $dlls = @($entries | Where-Object { $_ -like '*.dll' })
            Check-Distribution "$kind contains only the intended binary set" (
                ($kind -eq 'runtime' -and $dlls.Count -eq 1 -and $dlls[0] -eq 'BepInEx/plugins/OC2Haptic/OC2Haptic.dll') -or
                ($kind -eq 'source' -and $dlls.Count -eq 0))
            if ($kind -eq 'runtime') {
                $evidenceLeaks = @($injected | Where-Object { $_.StartsWith('docs/evidence/') })
                Check-Distribution 'runtime evidence excludes injected log cfg and cache files' (@($evidenceLeaks | Where-Object { $entries -contains $_ }).Count -eq 0)
            }
            if ($kind -eq 'source') {
                $sourceLeaks = @($injected | Where-Object { !$_.StartsWith('assets/audio/') })
                Check-Distribution 'source excludes injected build output and personal configuration' (@($sourceLeaks | Where-Object { $entries -contains $_ }).Count -eq 0)
                Check-Distribution 'source retains code config example build scripts and versioned presets' (
                    $entries -contains 'src/OC2Haptic.Plugin/HapticPlugin.cs' -and
                    $entries -contains 'config/OC2Haptic.cfg.example' -and
                    $entries -contains 'scripts/package.ps1' -and
                    $entries -contains 'scripts/distribution-files.ps1' -and
                    $entries -contains 'config/haptic_patterns_v1.6.json' -and
                    $entries -contains 'config/star_feedback_v1.7.json')
            }
        } finally { $zip.Dispose() }
    }
    Write-Output ("RESULT {0}/{1} distribution checks passed" -f ($checks-$failures),$checks)
    if ($failures) { throw 'Distribution regression failed.' }
} finally {
    if (Test-Path -LiteralPath $fixtureRoot) {
        $resolved = (Resolve-Path -LiteralPath $fixtureRoot).Path
        $allowed = [IO.Path]::GetFullPath($cacheRoot).TrimEnd('\') + '\'
        if (!$resolved.StartsWith($allowed,[StringComparison]::OrdinalIgnoreCase)) { throw 'Unexpected fixture cleanup path.' }
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
