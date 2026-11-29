[CmdletBinding()]
param([string]$OutputPath = (Join-Path $PSScriptRoot '.build/site'))

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$destination = [IO.Path]::GetFullPath($OutputPath)
New-Item -ItemType Directory -Path $destination -Force | Out-Null
$photos = Join-Path $destination 'screenshots'
New-Item -ItemType Directory -Path $photos -Force | Out-Null

Get-ChildItem -LiteralPath (Join-Path $root 'site') | Copy-Item -Destination $destination -Recurse -Force

$manifestPath = Join-Path $root 'screenshots/manifest.json'
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
foreach ($shot in $manifest) {
    if ($shot.file -notmatch '^[a-z][a-z0-9-]*\.jpg$') { throw "Unexpected screenshot name $($shot.file)." }
    $source = Join-Path $root "screenshots/$($shot.file)"
    if ((Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ne $shot.sha256) {
        throw "Screenshot digest differs for $($shot.file)."
    }
    Copy-Item -LiteralPath $source -Destination $photos -Force
}

foreach ($relative in @('index.html', 'ja/index.html')) {
    $html = Get-Content -LiteralPath (Join-Path $destination $relative) -Raw
    if ($html -notmatch '<h1>' -or $html -notmatch 'screenshots/header\.jpg' -or $html -notmatch 'releases/download/.+\.zip') {
        throw "The hero or download link is missing from $relative."
    }

    $sourceUrl = [uri]"https://local.test/$relative"
    $references = [regex]::Matches($html, '(?:href|src)="([^"]+)"')
    foreach ($match in $references) {
        $reference = $match.Groups[1].Value
        if ($reference.StartsWith('https://')) { continue }
        $target = [uri]::new($sourceUrl, $reference)
        if ($target.Host -ne $sourceUrl.Host) { throw "Unexpected local link $reference." }
        $path = $target.AbsolutePath.TrimStart('/')
        if (!$path -or $path.EndsWith('/')) { $path += 'index.html' }
        $file = Join-Path $destination $path
        if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Broken site link $reference in $relative." }
        if ($target.Fragment) {
            $anchor = [regex]::Escape($target.Fragment.Substring(1))
            if ((Get-Content -LiteralPath $file -Raw) -notmatch ('id="' + $anchor + '"')) {
                throw "Missing anchor $reference in $relative."
            }
        }
    }
}
Write-Output "Pages artifact checked at $destination"
