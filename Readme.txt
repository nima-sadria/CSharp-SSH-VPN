SSH VPN 3.0 | Windows x64, .NET Framework 4.8

Extract the entire portable folder or install the MSI. Launch SSH-VPN.exe.
Add a password-based SSH account or import a trusted sing-box JSON containing
an SSH outbound. The first SSH key and first optional Shadowsocks outbound
are used. Disable UDP in Edit if that server does not relay UDP.
For manual accounts install Windows OpenSSH Client and verify the key
fingerprint before connecting. The SSH server must allow TCP forwarding.

System proxy applies to proxy-aware apps. VPN needs administrator access with
the same Windows account. It routes TCP and DNS (Cloudflare DoH over SSH)
through TUN. General UDP requires the optional Shadowsocks service.
The client checks SSH forwarding to www.msftconnecttest.com:80 on connection
and once a minute. If blocked, connection checks can fail.
Minimize to tray. Right-click the tray icon for Disconnect or Exit.
After an abnormal exit reopen the client to restore previous proxy settings.

Both editions share encrypted profiles in %LOCALAPPDATA%\Sadria\SSH VPN.
They are bound to your Windows account. First launch copies legacy settings
from HKCU\ssh_vpn. The legacy application's original values remain there.

Uses unmodified sing-box 1.14.12, GPL-3.0-or-later.
Source and build instructions: https://github.com/SagerNet/sing-box/tree/v1.14.12
Release: https://github.com/SagerNet/sing-box/releases/tag/v1.14.12
License: https://www.gnu.org/licenses/gpl-3.0.txt
