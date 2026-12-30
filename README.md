# SSH VPN 3.0

Windows x64 WinForms client for SSH forwarding and optional Shadowsocks UDP.
See Readme.txt for connection modes, profile storage and operational details.

## Build

For each release, update Version and Notes together in ssh-vpn/Properties/AssemblyInfo.cs.
About displays the embedded notes. The installer and archive names use the compiled assembly version.

On Windows with .NET Framework 4.8 and PowerShell, extract the following archives into separate directories.

- [sing-box 1.14.12 windows-amd64](https://github.com/SagerNet/sing-box/releases/download/v1.14.12/sing-box-1.14.12-windows-amd64.zip)
- [WiX 3.14.1](https://www.nuget.org/packages/WiX/3.14.1) from NuGet (extract the nupkg as ZIP)

Pass the directory containing sing-box.exe and the one containing candle.exe and light.exe.

    .\Build.ps1 -Engine C:\tools\sing-box-1.14.12-windows-amd64 -WixTools C:\tools\wix\tools

The release directory contains an unpacked client, a portable ZIP and an unsigned MSI.
Visual Studio builds of the solution also need the pinned engine next to the EXE.
When updating the engine, verify its release digest and update the executable digest in Build.ps1 and Tunnel.cs.

## Smoke checks

Run these from the source root in PowerShell after building. Local forwarding tests require Python with Paramiko and the Windows OpenSSH client. They use a temporary local SSH server and mock the HTTP response.

    $compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    & $compiler /nologo /codepage:65001 /platform:x64 /r:System.Security.dll /r:System.Web.Extensions.dll /out:Smoke.exe Smoke.cs ssh-vpn\Profiles.cs ssh-vpn\Tunnel.cs
    .\Smoke.exe
    foreach ($mode in 'proxy','vpn','udp') { & .\release\portable\sing-box.exe check -c "$mode.json" }
    & $compiler /nologo /platform:x64 /r:System.Security.dll /r:System.Web.Extensions.dll /out:LocalTest.exe LocalTest.cs ssh-vpn\Profiles.cs ssh-vpn\Tunnel.cs
    Copy-Item .\release\portable\sing-box.exe .
    python test_local.py

For a real VPN test use an isolated Windows machine, confirm the TUN adapter and IPv4/IPv6 routes, test DNS, TCP and optional UDP with an authorized server, then disconnect and verify route cleanup. Test proxy restoration with an existing manual proxy setting. Exit from the tray before uninstalling.
