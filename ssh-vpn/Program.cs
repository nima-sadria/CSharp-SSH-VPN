using System;
using System.Threading;
using System.Windows.Forms;

namespace ssh_vpn
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool resume = args.Length == 1 && args[0] == "--connect";
            using (var mutex = new Mutex(false, @"Local\Sadria.SshVpn"))
            {
                try
                {
                    if (!mutex.WaitOne(resume ? 10000 : 0))
                    {
                        MessageBox.Show("SSH VPN is already running. Open it from the taskbar tray.");
                        return;
                    }
                }
                catch (AbandonedMutexException) { }
                try
                {
                    SystemProxy.Restore();
                    Application.Run(new Form1(Profiles.Load(), resume));
                }
                catch (Exception ex) { MessageBox.Show(ex.Message, "SSH VPN"); }
                finally { mutex.ReleaseMutex(); }
            }
        }
    }
}
