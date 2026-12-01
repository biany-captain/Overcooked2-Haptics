function Test-OC2DistributablePath {
    param([string]$RelativePath)
    $path = $RelativePath.Replace('\','/')
    if ($path -match '(^|/)(bin|obj|__pycache__|superpowers|\.git|\.cache|cache|tmp|temp|\.vs|\.vscode|\.idea|audio_wav|audio_ogg)(/|$)') { return $false }
    if ($path -match '(^|/)(progress\.md|\.env(\..*)?)$') { return $false }
    if ($path -match '\.(dll|exe|pdb|zip|nupkg|snupkg|log|pyc|tmp|bak|mp3|ogg|cfg|user|suo)$') { return $false }
    return $true
}

function Copy-OC2DistributableTree {
    param([string]$Source,[string]$Destination)
    foreach ($file in Get-ChildItem -LiteralPath $Source -Recurse -File) {
        $relative = $file.FullName.Substring($Source.TrimEnd('\','/').Length + 1)
        if (!(Test-OC2DistributablePath $relative)) { continue }
        $target = Join-Path $Destination $relative
        New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $target
    }
}
