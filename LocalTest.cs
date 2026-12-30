using System;
using ssh_vpn;
class LocalTest
{
    static void Main(string[] args)
    {
        var account = new Account { Name="test", Host="127.0.0.1", Port=Int32.Parse(args[0]), User="alice", Password="sample" };
        account.Key = Tunnel.Scan(account.Host, account.Port);
        Console.WriteLine(Tunnel.Fingerprint(account.Key));
        using (var tunnel = new Tunnel())
        {
            tunnel.Start(account, false, account.Host);
            Console.WriteLine("SSH forwarding OK");
        }
        account.Password = "incorrect";
        ExpectRejection(account, "bad password");
        account.Password = "sample";
        account.Key = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIE3S4A3e2h19H4jOlLQ0wSpELh6U9Q/qJslK/6DWFWNv";
        ExpectRejection(account, "wrong host key");
    }

    static void ExpectRejection(Account account, string scenario)
    {
        using (var tunnel = new Tunnel())
        {
            try { tunnel.Start(account, false, account.Host); }
            catch (System.IO.IOException) { Console.WriteLine("Rejected " + scenario); return; }
            throw new Exception("Accepted " + scenario);
        }
    }
}
