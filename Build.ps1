$ErrorActionPreference = 'Stop'

$source = Join-Path $PSScriptRoot 'src'
$compiler = Join-Path ([Runtime.InteropServices.RuntimeEnvironment]::GetRuntimeDirectory()) 'csc.exe'
$output = Join-Path $PSScriptRoot 'ThirdsOverlay.exe'
$sources = Get-ChildItem -LiteralPath $source -Filter '*.cs' -File

& $compiler /nologo /target:winexe /platform:anycpu /optimize+ /warn:4 /codepage:65001 `
    "/out:$output" "/win32manifest:$source\ThirdsOverlay.manifest" `
    "/win32icon:$source\ThirdsOverlay.ico" `
    /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Xml.Linq.dll `
    $sources.FullName
if ($LASTEXITCODE -ne 0) {
    throw 'The C# compiler could not build ThirdsOverlay.'
}

Copy-Item -LiteralPath (Join-Path $source 'ThirdsOverlay.exe.config') -Destination ($output + '.config') -Force
Write-Output $output
