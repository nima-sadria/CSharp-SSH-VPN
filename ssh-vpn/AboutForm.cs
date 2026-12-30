using System;
using System.Drawing;
using System.Windows.Forms;

namespace ssh_vpn
{
    internal sealed class AboutForm : Window
    {
        public AboutForm() : base("About SSH VPN", 404)
        {
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            var version = typeof(AboutForm).Assembly.GetName().Version.ToString(3);
            Caption(this, "SSH VPN", 20, 16, 205, 17, ForeColor);
            var number = Caption(this, "Version " + version, 234, 22, 166, 10, Blue);
            number.TextAlign = ContentAlignment.MiddleRight;

            var summary = new GlassPanel(true) { Bounds = new Rectangle(20, 65, 382, 120) };
            Controls.Add(summary);
            Caption(summary, "SSH tunneling for Windows", 14, 12, 352, 12, Blue);
            Caption(summary, "Use a system proxy or route TCP and DNS through a VPN. Import sing-box profiles, manage SSH accounts and connect from the system tray.",
                14, 44, 352, 10, ForeColor).Height = 72;

            var updates = new GlassPanel(false) { Bounds = new Rectangle(20, 197, 382, 142) };
            Controls.Add(updates);
            Caption(updates, "What’s new", 14, 12, 352, 12, ForeColor);
            var notes = new Panel { Bounds = new Rectangle(14, 44, 354, 87),
                AutoScroll = true, BackColor = Color.Transparent };
            updates.Controls.Add(notes);
            var text = new Label { Text = Release.Notes, AutoSize = true, UseMnemonic = false,
                ForeColor = Muted, BackColor = Color.Transparent };
            notes.Controls.Add(text);
            Load += delegate {
                text.MaximumSize = new Size(notes.ClientSize.Width - SystemInformation.VerticalScrollBarWidth, 0);
            };
            CancelButton = AcceptButton = ActionButton(this, "Close", 298, 350, 104, true, delegate { Close(); });
            ResumeLayout(true);
        }
    }
}
