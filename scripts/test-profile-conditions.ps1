# Syntax-aware source extraction uses Roslyn shipped with the installed SDK, not a new dependency.
function Initialize-ProfileSyntax {
    if ('Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree' -as [type]) { return }

    $sdk = (& dotnet --list-sdks | Select-Object -Last 1)
    if ($sdk -notmatch '^(\S+) \[(.+)\]$') { throw 'Cannot locate SDK Roslyn.' }

    $compiler = Join-Path $Matches[2] "$($Matches[1])/Roslyn/bincore"
    Add-Type -Path "$compiler/Microsoft.CodeAnalysis.dll"
    Add-Type -Path "$compiler/Microsoft.CodeAnalysis.CSharp.dll"
}
