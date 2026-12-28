$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw 'The Windows .NET Framework compiler is missing.' }
$testExe = Join-Path ([IO.Path]::GetTempPath()) ('OpenZVK-RepairTest-' + [guid]::NewGuid().ToString('N') + '.exe')
try {
    & $compiler '/nologo' '/target:exe' ('/out:' + $testExe) '/r:System.Net.Http.dll' '/r:System.Web.Extensions.dll' '/r:System.IO.Compression.dll' '/r:System.IO.Compression.FileSystem.dll' (Join-Path $PSScriptRoot 'installer/UpdateCore.cs') (Join-Path $PSScriptRoot 'installer/InstallerRepairTest.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Installer repair test compilation failed.' }
    & $testExe
    if ($LASTEXITCODE -ne 0) { throw 'Installer repair regression test failed.' }
} finally {
    Remove-Item -LiteralPath $testExe -ErrorAction SilentlyContinue
}
