using System;
using System.IO;
using ssh_vpn;
class Smoke
{
    static void Main(string[] args)
    {
        if (args.Length == 2)
        {
            var imported = Account.Import(File.ReadAllText(args[0]));
            var info = new System.Diagnostics.ProcessStartInfo(args[1], "check -c stdin") {
                UseShellExecute = false, RedirectStandardInput = true, RedirectStandardError = true
            };
            using (var process = System.Diagnostics.Process.Start(info))
            {
                var bytes = System.Text.Encoding.UTF8.GetBytes(Tunnel.Config(imported, true, 18002,
                    "192.0.2.1", imported.UdpHost == null ? null : "192.0.2.2"));
                process.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
                process.StandardInput.Close();
                process.StandardError.ReadToEnd();
                process.WaitForExit();
                if (process.ExitCode != 0) throw new Exception("Import validation failed");
                Console.WriteLine("Imported VPN config valid, UDP: " + (imported.UdpHost != null));
            }
            return;
        }
        var a = Account.Import(@"{""outbounds"":[{""type"":""ssh"",""user"":""alice"",""password"":""سلام"",""server"":""example.com"",""host_key"":[""ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIE3S4A3e2h19H4jOlLQ0wSpELh6U9Q/qJslK/6DWFWNv""]},{""type"":""shadowsocks"",""server"":""example.com"",""server_port"":8388,""method"":""aes-256-gcm"",""password"":""sample""}]}");
        var profiles = new Profiles();
        profiles.Items.Add(a);
        if (Profiles.Decode(Profiles.Encode(profiles)).Items[0].Password != "سلام") throw new Exception();
        File.WriteAllText("proxy.json", Tunnel.Config(a,false,18002,"192.0.2.1",null));
        File.WriteAllText("vpn.json", Tunnel.Config(a,true,18002,"192.0.2.1",null));
        File.WriteAllText("udp.json", Tunnel.Config(a,true,18002,"192.0.2.1","192.0.2.2"));
        Console.WriteLine("Import and DPAPI OK");
    }
}
