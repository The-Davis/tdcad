<#
.SYNOPSIS
    Launches TDCAD Film Studio to procedurally choreograph and render an MP4 movie
    (H.264 video + synthesized 44.1 kHz stereo AAC audio) of the modernized Avenger Class Battlecruiser.

.EXAMPLE
    .\tools\render-avenger-movie.ps1 -Duration 15 -Seed 42 -Output "Models\Avenger Class Battlecruiser\Avenger_Showcase_15s.mp4"
#>
param(
    [string]$Scenario = "avenger_showcase",
    [double]$Duration = 15.0,
    [int]$Seed = 0,
    [int]$Width = 1280,
    [int]$Height = 720,
    [int]$Fps = 30,
    [string]$Output = "",
    [string]$KeyframeDir = ""
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot
try {
    if ($Seed -eq 0) {
        $Seed = Get-Random -Minimum 100 -Maximum 999999
    }
    if ([string]::IsNullOrWhiteSpace($Output)) {
        $Output = Join-Path $repoRoot "Models\Avenger Class Battlecruiser\${Scenario}_seed${Seed}_${Duration}s.mp4"
    }
    elseif (-not [System.IO.Path]::IsPathRooted($Output)) {
        $Output = Join-Path $repoRoot $Output
    }

    $exe = Join-Path $repoRoot "src\Tdcad.App\bin\Debug\net10.0-windows\Tdcad.App.exe"
    if (-not (Test-Path $exe)) {
        Write-Host "Building TDCAD..."
        dotnet build tdcad.slnx
        if ($LASTEXITCODE -ne 0) { throw "dotnet build failed" }
    }

    Write-Host "Rendering ${Duration}s Film Studio scenario '$Scenario' (Seed=$Seed, ${Width}x${Height} @ ${Fps}fps) -> $Output"
    $kfArg = if ([string]::IsNullOrWhiteSpace($KeyframeDir)) { "-" } else { "`"$KeyframeDir`"" }
    $argList = @("--render-movie", "`"$Output`"", "$Duration", "$Seed", "$Width", "$Height", "$Fps", $kfArg, $Scenario)
    $proc = Start-Process -FilePath $exe -ArgumentList $argList -Wait -PassThru
    if ($proc.ExitCode -ne 0) {
        throw "TDCAD Film Studio exited with code $($proc.ExitCode)"
    }
    if (-not (Test-Path $Output)) {
        throw "Expected MP4 file was not created: $Output"
    }
    $lenMb = [Math]::Round((Get-Item $Output).Length / 1MB, 2)
    Write-Host "Done! Saved MP4 ($lenMb MB): $Output"
}
finally {
    Pop-Location
}
