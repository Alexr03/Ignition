# Builds Ignition.exe into the package's folder (next to bin\). Needs the .NET SDK (6 or later).
#   powershell -ExecutionPolicy Bypass -File launcher\build.ps1
#   -Arial builds a preview that always uses Arial (as on a PC without Helvetica Now) into out-arial\, not copied.
param([switch]$Arial)
$ErrorActionPreference = 'Stop'
$src = $PSScriptRoot
$root = Split-Path -Parent $src

# The launcher's icon: icon.ico (made from mark.png); larp.exe's own if it is missing.
$ico = Join-Path $src 'icon.ico'
if (-not (Test-Path $ico)) {
    Add-Type -AssemblyName System.Drawing
    $icon = [System.Drawing.Icon]::ExtractAssociatedIcon((Join-Path $root 'bin\larp.exe'))
    if ($icon) { $fs = [IO.File]::Create($ico); $icon.Save($fs); $fs.Close() }
}

if ($Arial) {
    $out = Join-Path $src 'out-arial'
    dotnet build (Join-Path $src 'Launcher.csproj') -c Release -o $out --nologo -v quiet "-p:DefineConstants=FORCE_ARIAL" "-p:IntermediateOutputPath=obj/arial/"
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
    Write-Host "built $(Join-Path $out 'Ignition.exe') (Arial preview)"
    exit 0
}
$out = Join-Path $src 'out'
dotnet build (Join-Path $src 'Launcher.csproj') -c Release -o $out --nologo -v quiet
if ($LASTEXITCODE) { exit $LASTEXITCODE }

# Signing. A signed exe builds up a reputation with Microsoft's cloud check, so downloads stop being blocked as new and
# unknown. Two ways, set in the environment before building:
#   IGNITION_SIGN_CERT      the thumbprint of a code-signing certificate in your certificate store (Cert:\CurrentUser\My)
#   IGNITION_SIGN_DLIB and  Azure Trusted Signing: the path of its Azure.CodeSigning.Dlib.dll and of its metadata.json
#   IGNITION_SIGN_METADATA  (Endpoint, CodeSigningAccountName, CertificateProfileName)
# Without either, the exe stays unsigned and the build says so.
$exe = Join-Path $out 'Ignition.exe'
$signArgs = $null
if ($env:IGNITION_SIGN_CERT) {
    $signArgs = @('/sha1', $env:IGNITION_SIGN_CERT.Replace(' ', ''))
} elseif ($env:IGNITION_SIGN_DLIB -and $env:IGNITION_SIGN_METADATA) {
    $signArgs = @('/dlib', $env:IGNITION_SIGN_DLIB, '/dmdf', $env:IGNITION_SIGN_METADATA)
}
if ($signArgs) {
    $signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue |
        Sort-Object FullName | Select-Object -Last 1
    if (-not $signtool) { throw 'signtool.exe is missing. Install the Windows SDK.' }
    & $signtool.FullName sign /fd SHA256 /tr 'http://timestamp.acs.microsoft.com' /td SHA256 @signArgs $exe
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
    Write-Host "signed $exe"
} else {
    Write-Warning 'Ignition.exe is not signed. Set IGNITION_SIGN_CERT, or IGNITION_SIGN_DLIB and IGNITION_SIGN_METADATA (see build.ps1).'
}
Copy-Item (Join-Path $out 'Ignition.exe') (Join-Path $root 'Ignition.exe') -Force
Write-Host "built $(Join-Path $root 'Ignition.exe')"
