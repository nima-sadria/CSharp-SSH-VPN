using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Security.Principal;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ssh_vpn
{
    internal sealed class Form1 : Window
    {
        readonly Profiles profiles;
        readonly ComboBox picker;
        readonly Label status, detail, hint;
        readonly Button toggle;
        readonly Panel card;
        readonly RadioButton vpn, proxy;
        readonly NotifyIcon tray;
        readonly Icon trayIcon;
        readonly ToolStripMenuItem trayToggle;
        readonly Timer tick = new Timer { Interval = 1000 };
        readonly Stopwatch uptime = new Stopwatch();
        Tunnel tunnel;
        bool busy, closing, probing;

        Account Selected { get { return picker.SelectedItem as Account; } }

        public Form1(Profiles data, bool autoConnect) : base("SSH VPN", 483)
        {
            profiles = data;
            Caption(this, "SSH VPN", 20, 15, 270, 17, ForeColor);
            ActionButton(this, "About", 316, 16, 86, false, ShowAbout);
            var banner = new GlassPanel(true) { Bounds = new Rectangle(20, 65, 382, 83) };
            Controls.Add(banner);
            status = Caption(banner, "Disconnected", 16, 10, 350, 14, Blue);
            detail = Caption(banner, "", 17, 47, 349, 10, Muted);
            card = new GlassPanel(false) { Bounds = new Rectangle(20, 160, 382, 244) };
            Controls.Add(card);
            Caption(card, "SSH profile", 15, 9, 300, 10, Muted);
            picker = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "SSH profile",
                Bounds = new Rectangle(16, 38, 350, 30) };
            card.Controls.Add(picker);
            ActionButton(card, "+ Add", 16, 76, 80, false, delegate { Edit(new Account(), true); });
            ActionButton(card, "Import", 104, 76, 84, false, Import);
            ActionButton(card, "Edit", 196, 76, 76, false, delegate { if (Selected != null) Edit(Selected, false); });
            ActionButton(card, "Remove", 280, 76, 86, false, Remove);
            Caption(card, "Connection mode", 15, 127, 350, 10, Muted);
            proxy = new RadioButton { Text = "System proxy", Bounds = new Rectangle(16, 153, 165, 28), Checked = !data.Vpn };
            vpn = new RadioButton { Text = "VPN (TUN)", Bounds = new Rectangle(198, 153, 165, 28), Checked = data.Vpn };
            card.Controls.AddRange(new Control[] { proxy, vpn });
            hint = Caption(card, "", 15, 190, 350, 9, Muted);
            hint.Height = 48;
            toggle = ActionButton(this, "Connect", 20, 420, 382, true, Toggle);
            AcceptButton = toggle;
            var menu = new ContextMenuStrip();
            menu.Items.Add("Open SSH VPN", null, delegate { Reveal(); });
            trayToggle = new ToolStripMenuItem("Connect", null, Toggle);
            menu.Items.Add(trayToggle);
            menu.Items.Add("About", null, ShowAbout);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, delegate { closing = true; Close(); });
            trayIcon = LoadTrayIcon();
            tray = new NotifyIcon { Icon = trayIcon, Text = "SSH VPN", Visible = true, ContextMenuStrip = menu };
            tray.DoubleClick += delegate { Reveal(); };
            Resize += delegate { if (WindowState == FormWindowState.Minimized) Hide(); };
            picker.SelectedIndexChanged += delegate { UpdateState(); };
            vpn.CheckedChanged += delegate { UpdateState(); };
            tick.Tick += MonitorConnection;
            Reload();
            if (autoConnect && vpn.Checked && Elevated()) Shown += Toggle;
            ResumeLayout(true);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHDefExtractIcon(string file, int index, uint flags, out IntPtr large, IntPtr small, uint size);

        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr icon);

        Icon LoadTrayIcon()
        {
            IntPtr handle;
            uint pixels = (uint)SystemInformation.SmallIconSize.Width;
            if (SHDefExtractIcon(Application.ExecutablePath, 0, 0, out handle, IntPtr.Zero, pixels) != 0 ||
                handle == IntPtr.Zero) return (Icon)Icon.Clone();
            try { return (Icon)Icon.FromHandle(handle).Clone(); }
            finally { DestroyIcon(handle); }
        }

        void ShowAbout(object sender, EventArgs args)
        {
            Reveal();
            using (var dialog = new AboutForm()) dialog.ShowDialog(this);
        }

        void Reveal()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        void Reload()
        {
            picker.Items.Clear();
            picker.Items.AddRange(profiles.Items.ToArray());
            if (picker.Items.Count > 0) picker.SelectedIndex = Math.Max(0, Math.Min(profiles.Index, picker.Items.Count - 1));
            UpdateState();
        }

        void UpdateState()
        {
            bool active = tunnel != null;
            card.Enabled = !busy && !active;
            toggle.Enabled = trayToggle.Enabled = !busy;
            trayToggle.Text = toggle.Text = busy ? "Connecting…" : active ? "Disconnect" : Selected == null ? "Add profile" : "Connect";
            status.Text = busy ? "Connecting…" : active ? "Connected" : "Disconnected";
            status.ForeColor = active && !busy ? Color.FromArgb(10, 113, 68) : Blue;
            tray.Text = "SSH VPN · " + status.Text;
            detail.Text = Selected == null ? "Add a user or import a sing-box JSON file." : Selected.User + " @ " + Selected.Host;
            hint.Text = !vpn.Checked ? "For apps using Windows proxy settings." :
                Selected != null && Selected.UdpHost != null ? "System-wide TCP + DNS via SSH, UDP via Shadowsocks. Requires administrator access." :
                "System-wide TCP + DNS via SSH. Other UDP is blocked. Requires administrator access.";
        }

        void Import(object sender, EventArgs args)
        {
            using (var dialog = new OpenFileDialog { Filter = "sing-box configuration|*.json" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try { Edit(Account.Import(File.ReadAllText(dialog.FileName)), true); }
                catch (Exception) { MessageBox.Show(this, "Choose a valid sing-box JSON with an SSH password profile."); }
            }
        }

        void Edit(Account account, bool add)
        {
            using (var dialog = new SettingsForm(account, add))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                int index = add ? profiles.Items.Count : picker.SelectedIndex;
                var updated = new System.Collections.Generic.List<Account>(profiles.Items);
                if (add) updated.Add(dialog.Result);
                else updated[index] = dialog.Result;
                Commit(updated, index);
            }
        }

        void Remove(object sender, EventArgs args)
        {
            if (Selected == null || MessageBox.Show(this, "Remove " + Selected.Name + " from this PC?", "Remove profile",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            var updated = new System.Collections.Generic.List<Account>(profiles.Items);
            updated.RemoveAt(picker.SelectedIndex);
            Commit(updated, Math.Max(0, picker.SelectedIndex - 1));
        }

        void Commit(System.Collections.Generic.List<Account> items, int index)
        {
            var next = new Profiles { Items = items, Index = index, Vpn = vpn.Checked };
            try { next.Save(); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message); return; }
            profiles.Items = items;
            profiles.Index = index;
            Reload();
        }

        static bool Elevated()
        {
            return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
        }

        async void Toggle(object sender, EventArgs args)
        {
            if (busy || closing) return;
            if (tunnel != null) { Stop(); return; }
            if (Selected == null) { Reveal(); Edit(new Account(), true); return; }
            busy = true;
            UpdateState();
            var account = Selected;
            bool useVpn = vpn.Checked;
            try
            {
                account.Validate();
                profiles.Index = picker.SelectedIndex;
                profiles.Vpn = useVpn;
                profiles.Save();
                if (useVpn && !Elevated())
                {
                    Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--connect") { UseShellExecute = true, Verb = "runas" });
                    closing = true;
                    return;
                }
                var ip = await Task.Run(() => Tunnel.Resolve(account.Host));
                if (String.IsNullOrWhiteSpace(account.Key))
                {
                    string key = await Task.Run(() => Tunnel.Scan(ip, account.Port));
                    if (closing) return;
                    Reveal();
                    if (MessageBox.Show(this, account.Host + "\n" + Tunnel.Fingerprint(key) +
                        "\n\nVerify this fingerprint with the server owner. Trust and save it?", "New SSH server",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                    account.Key = key;
                    profiles.Save();
                }
                if (closing) return;
                tunnel = new Tunnel();
                await Task.Run(() => tunnel.Start(account, useVpn, ip));
                if (!useVpn) SystemProxy.Enable(tunnel.Port);
                uptime.Restart();
                tick.Start();
            }
            catch (Exception ex)
            {
                Stop();
                if (!closing) { Reveal(); MessageBox.Show(this, ex.Message, "Connection failed"); }
            }
            finally
            {
                busy = false;
                UpdateState();
                if (closing) Close();
            }
        }

        async void MonitorConnection(object sender, EventArgs args)
        {
            var current = tunnel;
            if (current == null) return;
            detail.Text = uptime.Elapsed.ToString(@"hh\:mm\:ss") + "    " + Selected.Host;
            bool ok = current.Running;
            if (ok && !probing && (int)uptime.Elapsed.TotalSeconds % 60 == 0)
            {
                probing = true;
                ok = await Task.Run(() => current.Probe());
                probing = false;
            }
            if (ok || tunnel != current) return;
            Stop();
            tray.ShowBalloonTip(4000, "SSH VPN", "Tunnel lost. Disconnected.", ToolTipIcon.Warning);
        }

        void Stop()
        {
            tick.Stop();
            if (tunnel != null) tunnel.Dispose();
            tunnel = null;
            try { SystemProxy.Restore(); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Check Windows proxy settings"); }
            UpdateState();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && !closing && (busy || tunnel != null))
            {
                Hide();
                e.Cancel = true;
                tray.ShowBalloonTip(3000, "SSH VPN", "Use the tray menu to disconnect or exit.", ToolTipIcon.Info);
                return;
            }
            closing = true;
            if (busy && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; return; }
            Stop();
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                tick.Dispose();
                if (tray != null) tray.Dispose();
                if (trayIcon != null) trayIcon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
