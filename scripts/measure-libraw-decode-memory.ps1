[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $FixturePath,

    [Parameter(Mandatory = $true)]
    [string] $PublishDirectory,

    [Parameter(Mandatory = $true)]
    [string] $ResultsPath,

    [ValidateRange(1, [int]::MaxValue)]
    [int] $Runs = 3,

    [ValidateSet("win-x64")]
    [string] $RuntimeIdentifier = "win-x64"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

if (-not $IsWindows) {
    throw "Run the $RuntimeIdentifier LibRaw memory measurement on Windows."
}

$fixture = [System.IO.Path]::GetFullPath($FixturePath)
if (-not (Test-Path -LiteralPath $fixture -PathType Leaf)) {
    throw "RAW fixture was not found at '$fixture'."
}

$publishDir = [System.IO.Path]::GetFullPath($PublishDirectory)
$resultsFile = [System.IO.Path]::GetFullPath($ResultsPath)
$resultsDir = Split-Path -Parent $resultsFile

if (-not [string]::IsNullOrWhiteSpace($resultsDir) -and -not (Test-Path -LiteralPath $resultsDir)) {
    $null = New-Item -ItemType Directory -Path $resultsDir -Force
}

$project = Join-Path $PSScriptRoot "libraw-single-file-smoke/LibRawSingleFileSmoke.csproj"

dotnet restore $project --locked-mode
if ($LASTEXITCODE -ne 0) {
    throw "Single-file smoke restore failed."
}

dotnet publish $project --configuration Release --runtime $RuntimeIdentifier `
    --self-contained true --no-restore --output $publishDir
if ($LASTEXITCODE -ne 0) {
    throw "Single-file smoke publish failed."
}

$executable = Join-Path $publishDir "LibRawSingleFileSmoke.exe"
$lines = [System.Collections.Generic.List[string]]::new()
$peaks = [System.Collections.Generic.List[long]]::new()

for ($run = 1; $run -le $Runs; $run++) {
    $output = @(& $executable $fixture "--measure-full-decode")
    if ($LASTEXITCODE -ne 0) {
        throw "Single-file smoke decode failed on run $run with exit code $LASTEXITCODE."
    }

    $jsonLine = ($output | Where-Object { -not [string]::IsNullOrWhiteSpace($_) } | Select-Object -Last 1)
    if ([string]::IsNullOrWhiteSpace($jsonLine)) {
        throw "Single-file smoke decode produced no JSON output on run $run."
    }

    $parsed = $jsonLine | ConvertFrom-Json
    $lines.Add($jsonLine.Trim())
    $peaks.Add([long]$parsed.peakPrivateBytes)
}

[System.IO.File]::WriteAllLines($resultsFile, $lines, [System.Text.UTF8Encoding]::new($false))

$sorted = @($peaks | Sort-Object)
$mid = [int][Math]::Floor($sorted.Count / 2)
$median = if ($sorted.Count % 2 -eq 1) {
    $sorted[$mid]
} else {
    [long][Math]::Round(($sorted[$mid - 1] + $sorted[$mid]) / 2.0)
}

Write-Host "Median peakPrivateBytes ($Runs run(s)): $median"
