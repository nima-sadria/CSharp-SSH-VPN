param([Parameter(Mandatory)][string]$Engine, [Parameter(Mandatory)][string]$WixTools,
      [string]$Output = "$PSScriptRoot\release")
$ErrorActionPreference = 'Stop'
$dist = Join-Path $Output 'portable'
New-Item -ItemType Directory -Force $dist | Out-Null
$dist = (Resolve-Path $dist).Path
$Output = (Resolve-Path $Output).Path
$WixTools = (Resolve-Path $WixTools).Path
if ((Get-FileHash "$Engine\sing-box.exe").Hash -ne 'A6537F3611A5B3859569D4669CC25668D6989D90B2345782E8B94754A7FD168C') { throw 'Expected official 1.14.12 windows-amd64' }
Copy-Item "$Engine\sing-box.exe" $dist
Copy-Item "$Engine\LICENSE" "$dist\sing-box-LICENSE.txt"
Copy-Item "$PSScriptRoot\Readme.txt" $dist
Push-Location $PSScriptRoot
try {
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /win32manifest:ssh-vpn\app.manifest /win32icon:ssh-vpn\vpn-icon.ico /r:System.Security.dll /r:System.Web.Extensions.dll "/out:$dist\SSH-VPN.exe" ssh-vpn\Program.cs ssh-vpn\Form1.cs ssh-vpn\AboutForm.cs ssh-vpn\SettingsForm.cs ssh-vpn\Profiles.cs ssh-vpn\Tunnel.cs ssh-vpn\Properties\AssemblyInfo.cs
    if ($LASTEXITCODE) { throw 'Compilation failed' }
    $version = [Reflection.AssemblyName]::GetAssemblyName("$dist\SSH-VPN.exe").Version.ToString(3)
    & "$WixTools\candle.exe" -nologo "-dDist=$dist" "-dVersion=$version" -out "$Output\Setup.wixobj" Setup.wxs
    if ($LASTEXITCODE) { throw 'WiX compile failed' }
    & "$WixTools\light.exe" -nologo -ext WixUIExtension -ext WixUtilExtension -cultures:en-us -spdb -sval -out "$Output\SSH-VPN-$version-x64.msi" "$Output\Setup.wixobj"
    if ($LASTEXITCODE) { throw 'MSI link failed' }
    Compress-Archive -Path "$dist\SSH-VPN.exe","$dist\sing-box.exe","$dist\Readme.txt","$dist\sing-box-LICENSE.txt" -DestinationPath "$Output\SSH-VPN-$version-portable.zip" -Force
} finally { Pop-Location }
