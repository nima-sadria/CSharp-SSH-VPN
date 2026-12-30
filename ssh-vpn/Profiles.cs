using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace ssh_vpn
{
    public sealed class Account
    {
        public string Name, Host, User, Password, Key, UdpHost, Method, UdpPassword;
        public int Port = 22, UdpPort;
        public override string ToString() { return Name; }

        public void Validate()
        {
            if (String.IsNullOrWhiteSpace(Name) || String.IsNullOrWhiteSpace(User) ||
                String.IsNullOrEmpty(Password) || !Valid(Host, Port))
                throw new InvalidDataException("Enter a name, valid server, port, username and password.");
            if (UdpHost != null && (!Valid(UdpHost, UdpPort) ||
                String.IsNullOrEmpty(Method) || String.IsNullOrEmpty(UdpPassword)))
                throw new InvalidDataException("Invalid Shadowsocks settings.");
        }

        static bool Valid(string host, int port)
        {
            return !String.IsNullOrEmpty(host) && host[0] != '-' && port > 0 && port <= 65535 &&
                Uri.CheckHostName(host) != UriHostNameType.Unknown;
        }

        public static Account Import(string json)
        {
            var data = new JavaScriptSerializer().Deserialize<Subscription>(json);
            var account = new Account();
            if (data == null || data.outbounds == null) throw new InvalidDataException("Missing outbounds.");
            foreach (var entry in data.outbounds)
            {
                if (entry == null) continue;
                if (entry.type == "ssh" && account.Host == null)
                {
                    account.Host = entry.server;
                    account.Port = entry.server_port == 0 ? 22 : entry.server_port;
                    account.User = entry.user;
                    account.Name = entry.user + " @ " + entry.server;
                    account.Password = entry.password;
                    var keys = entry.host_key as System.Collections.IEnumerable;
                    if (entry.host_key is string) account.Key = (string)entry.host_key;
                    else if (keys != null)
                        foreach (var key in keys) { account.Key = key as string; break; }
                }
                if (entry.type == "shadowsocks" && account.UdpHost == null)
                {
                    account.UdpHost = entry.server;
                    account.UdpPort = entry.server_port;
                    account.Method = entry.method;
                    account.UdpPassword = entry.password;
                }
            }
            if (account.Host == null) throw new InvalidDataException("Choose a sing-box JSON with an SSH outbound.");
            account.Validate();
            return account;
        }

        public class Subscription { public Entry[] outbounds { get; set; } }
        public class Entry
        {
            public string type, server, user, password, method;
            public object host_key;
            public int server_port;
        }
    }

    public sealed class Profiles
    {
        public List<Account> Items = new List<Account>();
        public int Index;
        public bool Vpn;
        internal static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sadria", "SSH VPN");
        static readonly string FileName = Path.Combine(Folder, "profiles.dat");

        internal static byte[] Encode(Profiles data)
        {
            var bytes = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(data));
            return ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser);
        }

        internal static Profiles Decode(byte[] data)
        {
            var bytes = ProtectedData.Unprotect(data, null, DataProtectionScope.CurrentUser);
            return new JavaScriptSerializer().Deserialize<Profiles>(Encoding.UTF8.GetString(bytes));
        }

        public static Profiles Load()
        {
            if (File.Exists(FileName)) return Decode(File.ReadAllBytes(FileName));
            var profiles = new Profiles();
            using (var key = Registry.CurrentUser.OpenSubKey("ssh_vpn"))
            {
                if (key == null) return profiles;
                int port;
                if (!Int32.TryParse(Convert.ToString(key.GetValue("port")), out port)) port = 22;
                var previous = new Account { Name = "Previous connection", Host = key.GetValue("ip") as string,
                    User = key.GetValue("username") as string, Password = key.GetValue("password") as string, Port = port };
                if (!String.IsNullOrWhiteSpace(previous.Host) && !String.IsNullOrWhiteSpace(previous.User)
                    && !String.IsNullOrEmpty(previous.Password) && port > 0 && port <= 65535)
                {
                    profiles.Items.Add(previous);
                    profiles.Save();
                }
            }
            return profiles;
        }

        public void Save()
        {
            Directory.CreateDirectory(Folder);
            string temp = FileName + ".tmp";
            File.WriteAllBytes(temp, Encode(this));
            if (File.Exists(FileName)) File.Replace(temp, FileName, null);
            else File.Move(temp, FileName);
        }
    }
}
