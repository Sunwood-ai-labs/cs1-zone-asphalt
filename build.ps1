[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$GamePath,

    [ValidateSet("All", "ZoneAsphalt", "DualRoadAccess")]
    [string]$Mod = "All"
)

$ErrorActionPreference = 'Stop'
$managed = Join-Path (Resolve-Path -LiteralPath $GamePath).Path 'Cities_Data/Managed'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v3.5/csc.exe'
if (!(Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw 'Enable .NET Framework 3.5 in Windows Features to get the C# compiler.'
}

$gameAssemblies = @('ICities', 'Assembly-CSharp', 'Assembly-CSharp-firstpass', 'ColossalManaged', 'UnityEngine')
$references = foreach ($name in $gameAssemblies) {
    (Resolve-Path -LiteralPath (Join-Path $managed "$name.dll")).Path
}

$cache = Join-Path $PSScriptRoot '.build/nuget'
New-Item -ItemType Directory -Path $cache -Force | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Get-Dependency([string]$Name, [string]$Version, [string]$Sha256) {
    $id = $Name.ToLowerInvariant()
    $package = "$id.$Version"
    $archive = Join-Path $cache "$package.nupkg"
    if (!(Test-Path -LiteralPath $archive -PathType Leaf)) {
        $url = "https://api.nuget.org/v3-flatcontainer/$id/$Version/$package.nupkg"
        $download = "$archive.$([guid]::NewGuid().ToString('N')).tmp"
        curl.exe --fail --silent --show-error --max-time 30 $url -o $download
        if ($LASTEXITCODE -ne 0) { throw "Failed to download $Name $Version." }
        if ((Get-FileHash -LiteralPath $download -Algorithm SHA256).Hash -ne $Sha256) {
            throw "Unexpected package hash for $Name $Version."
        }
        Move-Item -LiteralPath $download -Destination $archive
    }
    if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $Sha256) {
        throw "Unexpected cached package hash for $Name $Version at $archive."
    }

    $library = Join-Path $cache "$Name.dll"
    $zip = [IO.Compression.ZipFile]::OpenRead($archive)
    try {
        [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry("lib/net35/$Name.dll"), $library, $true)
    } finally {
        $zip.Dispose()
    }
    return $library
}

$api = Get-Dependency 'CitiesHarmony.API' '2.2.0' '883FA5D1B6FFC9A50276A9B5D32B4ADB5DABF36EBC0A40380A209855BE425DBB'
$harmony = Get-Dependency 'CitiesHarmony.Harmony' '2.2.2' '99A228082D750650CC85D854585CE31558A5A0A282FA87AF765E601CEE082891'

$dist = Join-Path $PSScriptRoot 'dist'
$modNames = if ($Mod -eq 'All') { 'ZoneAsphalt', 'DualRoadAccess' } else { $Mod }
foreach ($name in $modNames) {
    $stagedMod = Join-Path $dist $name
    New-Item -ItemType Directory -Path $stagedMod -Force | Out-Null
    $dll = Join-Path $stagedMod "$name.dll"
    $sourcePath = Join-Path $PSScriptRoot "mods/$name/src"
    $sources = Get-ChildItem -LiteralPath $sourcePath -Filter '*.cs' -File | Sort-Object Name
    if (!$sources) { throw "No C# sources found for $name." }

    $arguments = @('/nologo', '/target:library', '/optimize+', "/out:$dll")
    $arguments += ($references + @($api, $harmony)) | ForEach-Object { "/reference:$_" }
    $arguments += $sources.FullName
    & $compiler @arguments
    if ($LASTEXITCODE -ne 0) { throw "$name compilation failed." }

    Copy-Item -LiteralPath $api, (Join-Path $PSScriptRoot 'LICENSE'),
        (Join-Path $PSScriptRoot 'THIRD-PARTY-NOTICES.txt') -Destination $stagedMod
    $releaseZip = Join-Path $dist "$name.zip"
    $zipFiles = "$name.dll", 'CitiesHarmony.API.dll', 'LICENSE', 'THIRD-PARTY-NOTICES.txt'
    Compress-Archive -LiteralPath ($zipFiles | ForEach-Object { Join-Path $stagedMod $_ }) -DestinationPath $releaseZip -Force
    Get-FileHash -LiteralPath $releaseZip -Algorithm SHA256
}
