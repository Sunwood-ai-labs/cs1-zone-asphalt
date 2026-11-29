[CmdletBinding()]
param([switch]$CheckPackages)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    $files = @(git ls-files)
    if ($LASTEXITCODE -ne 0 -or !$files) { throw 'Could not read the repository file list.' }
    foreach ($path in $files) {
        if ($path -match '(?i)\.(dll|exe|crp|zip|nupkg)$' -or $path -match '^(\.build|dist)/') {
            throw "Unexpected tracked build or game file $path."
        }
        if ($path.EndsWith('.ps1')) {
            $tokens = $null
            $errors = $null
            [System.Management.Automation.Language.Parser]::ParseFile(
                (Join-Path $root $path), [ref]$tokens, [ref]$errors) | Out-Null
            if ($errors) { throw "PowerShell parse errors in ${path}: $errors" }
        }
        if ($path.EndsWith('.md')) {
            $markdown = Get-Content -LiteralPath $path -Raw
            $pattern = '\]\((?<destination>[^)]+)\)'
            foreach ($link in [regex]::Matches($markdown, $pattern)) {
                $target = $link.Groups['destination'].Value
                if ($target -match '^([a-z]+:|#)') { continue }
                $relative = ($target -split '#', 2)[0]
                $folder = Split-Path (Join-Path $root $path) -Parent
                if (!(Test-Path -LiteralPath (Join-Path $folder $relative))) {
                    throw "Missing link target $target in $path."
                }
            }
        }
    }

    $manifest = Get-Content -LiteralPath 'screenshots/manifest.json' -Raw | ConvertFrom-Json
    $expectedShots = @($manifest | ForEach-Object { "screenshots/$($_.file)" })
    $trackedShots = @($files | Where-Object { $_ -like 'screenshots/*.jpg' })
    if (!$expectedShots -or (Compare-Object $expectedShots $trackedShots)) { throw 'Screenshot index differs from the tracked images.' }
    foreach ($shot in $manifest) {
        $path = Join-Path 'screenshots' $shot.file
        if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $shot.sha256) {
            throw "Screenshot digest differs for $path."
        }
    }
    Write-Output "PASS screenshot inventory and digests"
    foreach ($mod in @('ZoneAsphalt')) {
        $source = "src/"
        if (!($files | Where-Object { $_.StartsWith($source) -and $_.EndsWith('.cs') })) {
            throw "Missing tracked source for $mod."
        }
        if (!$CheckPackages) { continue }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path "dist/$mod.zip").Path)
        try {
            $expected = @("$mod.dll", 'CitiesHarmony.API.dll', 'LICENSE', 'THIRD-PARTY-NOTICES.txt')
            $entries = @($archive.Entries | Select-Object -ExpandProperty FullName)
            if (Compare-Object $expected $entries -CaseSensitive) { throw "Unexpected ZIP payload for $mod." }
            $dll = $archive.GetEntry("$mod.dll")
            $zipHash = Get-FileHash -InputStream ($stream = $dll.Open()) -Algorithm SHA256
            $stream.Dispose()
            if ($zipHash.Hash -ne (Get-FileHash "dist/$mod/$mod.dll" -Algorithm SHA256).Hash) {
                throw "Packaged DLL differs from the built DLL for $mod."
            }
            Write-Output "PASS $mod.zip payload and DLL SHA-256"
        } finally {
            $archive.Dispose()
        }
    }
    Write-Output 'PASS repository paths, Markdown links and PowerShell syntax'
} finally {
    Pop-Location
}
