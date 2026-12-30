using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Linq;
using System.Diagnostics;
using System.Text;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ssh_vpn
{
    internal static class SystemProxy
    {
        const string Internet = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
        const string Backup = @"Software\Sadria\SSH VPN\ProxyBackup";
        [DllImport("wininet.dll")]
        static extern bool InternetSetOption(IntPtr handle, int option, IntPtr value, int size);
        static void Refresh()
        {
            InternetSetOption(IntPtr.Zero, 39, IntPtr.Zero, 0);
            InternetSetOption(IntPtr.Zero, 37, IntPtr.Zero, 0);
        }

        public static void Enable(int port)
        {
            using (var settings = Registry.CurrentUser.OpenSubKey(Internet, true))
            using (var backup = Registry.CurrentUser.CreateSubKey(Backup))
            {
                string endpoint = "127.0.0.1:" + port;
                foreach (string name in new[] { "ProxyServer", "ProxyEnable" })
                    if (settings.GetValue(name) != null) backup.SetValue(name, settings.GetValue(name));
                backup.SetValue("Endpoint", endpoint);
                backup.Flush();
                settings.SetValue("ProxyServer", endpoint);
                settings.SetValue("ProxyEnable", 1);
            }
            Refresh();
        }

        public static void Restore()
        {
            using (var backup = Registry.CurrentUser.OpenSubKey(Backup))
            {
                if (backup == null) return;
                using (var settings = Registry.CurrentUser.OpenSubKey(Internet, true))
                {
                    if (backup.GetValue("Endpoint") != null &&
                        Object.Equals(settings.GetValue("ProxyServer"), backup.GetValue("Endpoint")))
                    {
                        foreach (string name in new[] { "ProxyServer", "ProxyEnable" })
                        {
                            var value = backup.GetValue(name);
                            if (value == null) settings.DeleteValue(name, false);
                            else settings.SetValue(name, value);
                        }
                        Refresh();
                    }
                }
            }
            Registry.CurrentUser.DeleteSubKey(Backup, false);
        }
    }

    internal sealed class Tunnel : IDisposable
    {
        Process core;
        IntPtr job;
        string error;
        public int Port { get; private set; }
        public bool Running { get { return core != null && !core.HasExited; } }

        public static string Config(Account a, bool vpn, int port, string host, string udpHost)
        {
            var inputs = new List<object> { new { type = "mixed", listen = "127.0.0.1", listen_port = port } };
            var outputs = new List<object> { new { type = "ssh", tag = "secure", server = host,
                server_port = a.Port, user = a.User, password = a.Password, host_key = new[] { a.Key } } };
            var rules = new List<object>();
            var config = new Dictionary<string,object>();
            if (vpn)
            {
                inputs.Add(new { type = "tun", tag = "vpn", interface_name = "SadriaVPN",
                    address = new[] { "172.29.253.1/30", "fd76:756e:1::1/126" },
                    auto_route = true, strict_route = true, stack = "system", mtu = 1400 });
                config["dns"] = new { servers = new[] { new { type = "https", server = "1.1.1.1",
                    tag = "dns", detour = "secure", tls = new { enabled = true, server_name = "cloudflare-dns.com" } } } };
                rules.Add(new { port = 53, action = "hijack-dns" });
                if (udpHost != null)
                {
                    outputs.Add(new { type = "shadowsocks", tag = "datagrams", server = udpHost,
                        server_port = a.UdpPort, method = a.Method, password = a.UdpPassword });
                    rules.Add(new { network = "udp", outbound = "datagrams" });
                }
                else rules.Add(new { network = "udp", action = "reject" });
            }
            config["log"] = new { level = "error", disabled = false };
            config["inbounds"] = inputs;
            config["outbounds"] = outputs;
            config["route"] = new { auto_detect_interface = true, rules = rules, final = "secure" };
            return new JavaScriptSerializer().Serialize(config);
        }

        public static string Resolve(string host)
        {
            var addresses = Dns.GetHostAddresses(host);
            return addresses.OrderBy(ip => ip.AddressFamily == AddressFamily.InterNetwork ? 0 : 1).First().ToString();
        }

        public static string Scan(string ip, int port)
        {
            var scanner = Path.Combine(Environment.SystemDirectory, "OpenSSH", "ssh.exe");
            if (!File.Exists(scanner)) throw new IOException("Install Windows OpenSSH Client to verify a new server key.");
            // Windows ssh-keyscan can fail negotiation with newer OpenSSH servers.
            // Collect only a candidate public key, before the user confirms its fingerprint.
            string directory = Path.GetTempPath();
            string file = Path.GetRandomFileName();
            string path = Path.Combine(directory, file);
            var args = "-F none -N -T -o BatchMode=yes -o ConnectTimeout=7 -o PreferredAuthentications=none " +
                "-o IdentityAgent=none -o GlobalKnownHostsFile=none -o UserKnownHostsFile=" + file +
                " -o StrictHostKeyChecking=accept-new -p " + port + " hostkey-probe@" + IPAddress.Parse(ip);
            var info = new ProcessStartInfo(scanner, args) { UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardError = true, WorkingDirectory = directory };
            using (File.Open(path, FileMode.CreateNew, FileAccess.Write)) { }
            try
            {
                using (var process = Process.Start(info))
                {
                    var errors = process.StandardError.ReadToEndAsync();
                    if (!process.WaitForExit(12000)) { process.Kill(); throw new TimeoutException("SSH key lookup timed out."); }
                    foreach (var line in File.ReadLines(path))
                    {
                        var parts = line.Trim().Split(' ');
                        if (parts.Length >= 3 && !line.StartsWith("#")) return parts[1] + " " + parts[2];
                    }
                    if (errors.Result.Contains("no matching"))
                        throw new IOException("SSH negotiation failed. Check OpenSSH compatibility.");
                    throw new IOException("Cannot obtain the SSH host key. Check the server address and port.");
                }
            }
            finally { File.Delete(path); }
        }

        public static string Fingerprint(string key)
        {
            using (var sha = SHA256.Create())
                return "SHA256:" + Convert.ToBase64String(sha.ComputeHash(Convert.FromBase64String(key.Split(' ')[1]))).TrimEnd('=');
        }

        // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE keeps the adapter from outliving the UI.
        [DllImport("kernel32.dll")] static extern IntPtr CreateJobObject(IntPtr attributes, string name);
        [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job, int kind, byte[] data, int length);
        [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

        public void Start(Account account, bool vpn, string ip)
        {
            string udp = vpn && account.UdpHost != null ? Resolve(account.UdpHost) : null;
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            var exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "sing-box.exe");
            using (var sha = SHA256.Create())
            using (var file = File.OpenRead(exe))
                if (BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "") !=
                    "A6537F3611A5B3859569D4669CC25668D6989D90B2345782E8B94754A7FD168C")
                    throw new IOException("Unexpected engine version. Restore sing-box.exe from this release.");
            job = CreateJobObject(IntPtr.Zero, null);
            var limits = new byte[144]; // x64 JOBOBJECT_EXTENDED_LIMIT_INFORMATION
            limits[17] = 0x20;
            if (!SetInformationJobObject(job, 9, limits, limits.Length)) throw new IOException("Cannot create process job.");
            var info = new ProcessStartInfo(exe, "run -c stdin") { UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardError = true, WorkingDirectory = Path.GetDirectoryName(exe) };
            core = Process.Start(info);
            if (!AssignProcessToJobObject(job, core.Handle)) throw new IOException("Cannot supervise tunnel.");
            core.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) {
                if (e.Data != null) error = e.Data;
            };
            core.BeginErrorReadLine();
            var bytes = Encoding.UTF8.GetBytes(Config(account, vpn, Port, ip, udp));
            core.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
            core.StandardInput.Close();
            for (int i = 0; i < 80; i++)
            {
                if (core.WaitForExit(100)) break;
                using (var check = new TcpClient())
                {
                    try { check.Connect(IPAddress.Loopback, Port); }
                    catch (SocketException) { continue; }
                }
                if (Probe()) return;
                break;
            }
            var reason = error ?? "";
            if (reason.Contains("authenticate")) throw new IOException("SSH authentication failed. Check username and password.");
            if (reason.Contains("host key")) throw new IOException("SSH host key mismatch. Verify the server key.");
            throw new IOException("Tunnel check failed. Check SSH forwarding, server reachability and access to www.msftconnecttest.com:80.");
        }

        public bool Probe()
        {
            try
            {
                using (var client = new TcpClient())
                {
                    client.Connect(IPAddress.Loopback, Port);
                    client.ReceiveTimeout = 12000;
                    using (var stream = client.GetStream())
                    {
                        var request = Encoding.ASCII.GetBytes("CONNECT www.msftconnecttest.com:80 HTTP/1.1\r\nHost: www.msftconnecttest.com:80\r\n\r\n");
                        stream.Write(request, 0, request.Length);
                        using (var reader = new StreamReader(stream))
                        {
                            var response = reader.ReadLine();
                            if (response == null || !response.Contains(" 200 ")) return false;
                            string header;
                            do { header = reader.ReadLine(); } while (!String.IsNullOrEmpty(header));
                            if (header == null) return false;
                            // The local CONNECT acknowledgement precedes SSH authentication.
                            var probe = Encoding.ASCII.GetBytes("HEAD /connecttest.txt HTTP/1.1\r\nHost: www.msftconnecttest.com\r\nConnection: close\r\n\r\n");
                            stream.Write(probe, 0, probe.Length);
                            var reply = reader.ReadLine();
                            return reply != null && reply.StartsWith("HTTP/", StringComparison.Ordinal);
                        }
                    }
                }
            }
            catch (IOException) { return false; }
            catch (SocketException) { return false; }
        }

        public void Dispose()
        {
            if (job != IntPtr.Zero) { CloseHandle(job); job = IntPtr.Zero; }
            if (core != null)
            {
                if (!core.WaitForExit(1500)) core.Kill();
                core.Dispose();
                core = null;
            }
        }
    }
}
