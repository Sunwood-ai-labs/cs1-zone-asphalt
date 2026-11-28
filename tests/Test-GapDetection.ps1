[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$GamePath
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$managed = Join-Path (Resolve-Path -LiteralPath $GamePath).Path 'Cities_Data/Managed'
[Reflection.Assembly]::LoadFile((Resolve-Path "$managed/UnityEngine.dll").Path) | Out-Null
[Reflection.Assembly]::LoadFile((Resolve-Path "$managed/ColossalManaged.dll").Path) | Out-Null
[Reflection.Assembly]::LoadFile((Resolve-Path "$managed/Assembly-CSharp.dll").Path) | Out-Null
[Reflection.Assembly]::LoadFile((Resolve-Path (Join-Path $root '.build/nuget/CitiesHarmony.Harmony.dll')).Path) | Out-Null
$mod=[Reflection.Assembly]::LoadFile((Resolve-Path (Join-Path $root 'dist/ZoneAsphalt/ZoneAsphalt.dll')).Path)
$type=$mod.GetType('ZoneAsphalt.AsphaltTerrain',$true)
$boundary=$type.GetNestedType('Boundary',[Reflection.BindingFlags]::NonPublic)
$method=$type.GetMethod('BoundedByPaving',[Reflection.BindingFlags]'Static, NonPublic')
function Assert-Case([string]$Label, [bool]$Expected, [object[]]$Boundaries) {
    $mask=[Array]::CreateInstance($boundary,121)
    foreach($item in $Boundaries) {
        $mask.SetValue([Enum]::Parse($boundary,$item[2]),[int]($item[0]+11*$item[1]))
    }
    $actual=$method.Invoke($null,[object[]]@($mask,5,5,11,11))
    if($actual -ne $Expected){ throw "$Label returned $actual, expected $Expected" }
    Write-Output "PASS $Label"
}
Assert-Case 'zoned strip against paving' $true @(@(2,5,'ZonedPaving'),@(8,5,'Paving'))
Assert-Case 'zoned diagonal strip' $true @(@(4,4,'ZonedPaving'),@(7,7,'Paving'))
Assert-Case 'nearby deck and zoned pavement' $true @(@(5,5,'ElevatedRoad'),@(8,5,'ZonedPaving'))
Assert-Case 'deck without zones' $false @(@(5,5,'ElevatedRoad'),@(8,5,'Paving'))
Assert-Case 'unbounded grass' $false @(,@(3,5,'ZonedPaving'))
Assert-Case 'wide separation' $false @(@(0,5,'ZonedPaving'),@(10,5,'Paving'))
Assert-Case 'existing pavement without zoning' $false @(@(3,5,'Paving'),@(6,5,'Paving'))
