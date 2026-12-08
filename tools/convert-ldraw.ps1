<#
.SYNOPSIS
    Repeatable TDCAD script to convert LDraw parts/primitives (p/ and parts/) or LDraw models (.ldr/.mpd) to .tdcad.
.EXAMPLE
    .\tools\convert-ldraw.ps1 -Mode library -ForModel "Models\Avenger Class Battlecruiser\Avenger.ldr"
.EXAMPLE
    .\tools\convert-ldraw.ps1 -Mode library -Pattern "300*.dat"
.EXAMPLE
    .\tools\convert-ldraw.ps1 -Mode model -InputPath "Models\Avenger Class Battlecruiser\Avenger.ldr" -OutputPath "Models\Avenger Class Battlecruiser\Avenger_Imported.tdcad" -Scale 0.10
#>
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet("library", "model", "folder", "avenger-modernize", "avenger-engine", "avenger-hull-bottom", "avenger-hull-top", "avenger-missile", "avenger-bridge", "avenger-hellgun", "kirov-head", "kirov-spine", "kirov-top-bottomdeck", "kirov-side-decks", "kirov-rear", "piranha-hound", "piranha-wings", "piranha-body")]
    [string]$Mode,

    [string]$LDrawRoot = "ldraw",
    [string]$InputPath = "",
    [string]$OutputPath = "",
    [string]$ForModel = "",
    [string]$Pattern = "*.dat",
    [double]$Scale = 0.10,
    [int]$MaxCount = 0,
    [switch]$KeepStuds,
    [switch]$NoWeld,
    [switch]$Submodels,
    [switch]$PreserveRefs,
    [switch]$RawMaterials
)

$ErrorActionPreference = "Stop"
$cliArgs = @("run", "--project", "src/Tdcad.LDrawCli/Tdcad.LDrawCli.csproj", "--", $Mode, "--ldraw", $LDrawRoot, "--scale", $Scale.ToString([System.Globalization.CultureInfo]::InvariantCulture))

if ($Mode -eq "library") {
    $out = if ($OutputPath) { $OutputPath } elseif ($Mode -eq "folder") {
    if (-not $InputPath) { throw "Provide -InputPath <directory> for folder mode." }
    $cliArgs += @("--in", $InputPath)
    if ($OutputPath) { $cliArgs += @("--out", $OutputPath) }
} else { "ldraw_tdcad" }
    $cliArgs += @("--out", $out, "--pattern", $Pattern)
    if ($ForModel) { $cliArgs += @("--for-model", $ForModel) }
    if ($MaxCount -gt 0) { $cliArgs += @("--max", $MaxCount.ToString()) }
} elseif ($Mode -eq "avenger-engine" -or $Mode -eq "avenger-hull-bottom" -or $Mode -eq "avenger-hull-top" -or $Mode -eq "avenger-missile" -or $Mode -eq "avenger-bridge" -or $Mode -eq "avenger-hellgun" -or $Mode -eq "kirov-head" -or $Mode -eq "kirov-spine" -or $Mode -eq "kirov-top-bottomdeck" -or $Mode -eq "kirov-side-decks" -or $Mode -eq "kirov-rear" -or $Mode -eq "piranha-hound" -or $Mode -eq "piranha-wings" -or $Mode -eq "piranha-body") {
    if ($OutputPath) { $cliArgs += @("--dir", $OutputPath) }
} elseif ($Mode -eq "avenger-modernize") {
    if ($InputPath)  { $cliArgs += @("--in", $InputPath) }
    if ($OutputPath) { $cliArgs += @("--out", $OutputPath) }
} elseif ($Mode -eq "folder") {
    if (-not $InputPath) { throw "Provide -InputPath <directory> for folder mode." }
    $cliArgs += @("--in", $InputPath)
    if ($OutputPath) { $cliArgs += @("--out", $OutputPath) }
} else {
    if (-not $InputPath) { throw "Provide -InputPath <file.ldr> for model mode." }
    $cliArgs += @("--in", $InputPath)
    if ($OutputPath) { $cliArgs += @("--out", $OutputPath) }
}

if ($KeepStuds)    { $cliArgs += "--keep-studs" }
if ($NoWeld)       { $cliArgs += "--no-weld" }
if ($Submodels)    { $cliArgs += "--submodels" }
if ($PreserveRefs) { $cliArgs += "--preserve-refs" }
if ($RawMaterials) { $cliArgs += "--raw-materials" }

& dotnet @cliArgs
exit $LASTEXITCODE
