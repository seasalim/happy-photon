[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/test-profile-common.ps1"
$fixtures = Join-Path $PSScriptRoot 'fixtures/test-profile'

function Assert-Equal($Actual, $Expected, [string] $Label) {
    if ($Actual -ne $Expected) { throw "${Label}: expected '$Expected', got '$Actual'." }
}

$samples = @(Get-Content "$fixtures/samples.txt" | ForEach-Object { $_ | ConvertFrom-Json })
$tests = @(Read-ProfileTrx $fixtures)
$join = Get-ProfileAttribution $samples $tests
Assert-Equal $join.hosts[0].g4Passed $true 'G4 passing fixture'
Assert-Equal $join.hosts[0].attributedShare 1 'G4 full coverage'
Assert-Equal ($join.classes | Where-Object class -eq Fixture.A).growthBytes 30 'A hand-computed growth'
Assert-Equal ($join.classes | Where-Object class -eq Fixture.B).growthBytes 70 'B hand-computed growth'
$extra = [pscustomobject]@{ host = 'HappyPhoton.Tests'; class = 'Fixture.C'; name = 'Fixture.C.Three'
    outcome = 'Passed'; start = $tests[0].start; end = $tests[1].end }
$over = Get-ProfileAttribution $samples (@($tests) + $extra)
Assert-Equal $over.hosts[0].overBoundCount 1 'Bound overlap'
Assert-Equal $over.hosts[0].g4Passed $false 'G4 overlap fails'
$uncovered = @($samples) + [pscustomobject]@{ utc = '2026-10-14T00:00:03Z'; instance = '1'; host = 'HappyPhoton.Tests'; pagedBytes = 250 }
$under = Get-ProfileAttribution $uncovered $tests
Assert-Equal $under.hosts[0].attributedShare 0.8 'Uncovered lifetime sample retained'
Assert-Equal $under.hosts[0].g4Passed $false 'G4 coverage fails'
Assert-Equal $under.hosts[0].unattributedGrowthBytes 70 'Unattributed growth retained'
$large = @(foreach ($index in 0..2) {
    [pscustomobject]@{
        utc = ([DateTimeOffset]::Parse('2026-10-14T00:00:00Z').AddSeconds($index)).ToString('o')
        instance = 'large'; host = 'HappyPhoton.Tests'; pagedBytes = @([long]9e9, [long]0, [long]10e9)[$index]
    }
})
$largeGrowth = Get-ProfileAttribution $large @()
Assert-Equal $largeGrowth.hosts[0].unattributedGrowthBytes ([long]10e9) 'Int64 growth and decline beyond Int32 range'
$headlessSamples = $samples | ConvertTo-Json | ConvertFrom-Json
$headlessTests = $tests | ConvertTo-Json | ConvertFrom-Json

foreach ($row in @($headlessSamples) + @($headlessTests)) {
    $row.host = 'HappyPhoton.Headless.Tests'
}

$headless = Get-ProfileAttribution $headlessSamples $headlessTests
Assert-Equal $headless.hosts[0].overBoundCount 1 'Headless bound is one'

# measure-suite.ps1 is Windows-only (job accounting), so its lifecycle fixtures are too; attribution is portable.
if (-not $IsWindows) {
    Write-Host 'Test profile fixtures passed: attribution data (sampler lifecycle needs Windows).'
    return
}

. "$PSScriptRoot/check-test-profile-sampler-fixtures.ps1"
Write-Host 'Test profile fixtures passed: attribution data and sampler lifecycle.'
