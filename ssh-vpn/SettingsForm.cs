using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.IO;

namespace ssh_vpn
{
    internal class Window : Form
    {
        protected static readonly Color Blue = Color.FromArgb(0, 98, 175);
        protected static readonly Color Muted = Color.FromArgb(83, 94, 107);
        protected Window(string title, int height)
        {
            SuspendLayout();
            DoubleBuffered = true;
            Text = title;
            Font = new Font("Segoe UI", 10);
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(422, height);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Color.FromArgb(244, 247, 251);
            ForeColor = Color.FromArgb(23, 34, 48);
            StartPosition = FormStartPosition.CenterScreen;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (var sky = new LinearGradientBrush(ClientRectangle, Color.White, Color.White, 48f))
            {
                sky.InterpolationColors = new ColorBlend {
                    Colors = new[] { Color.FromArgb(248,252,255), Color.FromArgb(214,235,255),
                        Color.FromArgb(236,233,255), Color.FromArgb(219,244,252) },
                    Positions = new[] { 0f, .38f, .72f, 1f }
                };
                e.Graphics.FillRectangle(sky, ClientRectangle);
            }
        }

        static void Surface(Graphics g, Rectangle bounds, float radius, Color top, Color bottom, Color border)
        {
            float d = radius * 2;
            using (var path = new GraphicsPath())
            using (var fill = new LinearGradientBrush(bounds, top, bottom, 80f))
            using (var edge = new Pen(border))
            {
                path.AddArc(1, 1, d, d, 180, 90);
                path.AddArc(bounds.Width - d - 1, 1, d, d, 270, 90);
                path.AddArc(bounds.Width - d - 1, bounds.Height - d - 1, d, d, 0, 90);
                path.AddArc(1, bounds.Height - d - 1, d, d, 90, 90);
                path.CloseFigure();
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }
        }

        protected sealed class GlassPanel : Panel
        {
            readonly bool accent;
            public GlassPanel(bool accent)
            {
                this.accent = accent;
                DoubleBuffered = true;
                BackColor = Color.Transparent;
            }
            protected override void OnPaintBackground(PaintEventArgs e)
            {
                base.OnPaintBackground(e);
                Surface(e.Graphics, ClientRectangle, Width / 30f, Color.FromArgb(224,255,255,255),
                    accent ? Color.FromArgb(155,155,211,255) : Color.FromArgb(175,255,255,255), Color.White);
            }
        }

        sealed class GlassButton : Button
        {
            public bool Primary;
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaintBackground(e);
                bool hover = Enabled && ClientRectangle.Contains(PointToClient(MousePosition));
                bool pressed = hover && MouseButtons == MouseButtons.Left;
                var top = Primary ? Color.FromArgb(29,144,231) : Color.White;
                var bottom = Primary ? Color.FromArgb(0,91,184) : Color.FromArgb(241,246,253);
                if (hover) bottom = Primary ? Color.FromArgb(0,113,207) : Color.FromArgb(217,236,255);
                Surface(e.Graphics, ClientRectangle, Height / 5f, pressed ? bottom : top, pressed ? top : bottom,
                    Primary ? Blue : Color.FromArgb(192,208,228));
                TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Enabled ? ForeColor : Color.Gray,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                if (Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -5, -5));
            }
        }

        protected Label Caption(Control parent, string text, int x, int y, int width, float size, Color color)
        {
            var label = new Label { Text = text, ForeColor = color, AutoEllipsis = true, UseMnemonic = false,
                Font = new Font("Segoe UI", size, size > 11 ? FontStyle.Bold : FontStyle.Regular),
                BackColor = Color.Transparent, Bounds = new Rectangle(x, y, width, (int)(size * 2.2)) };
            parent.Controls.Add(label);
            // WinForms may scale a fixed label's preferred width twice on high-DPI screens.
            Load += delegate { label.Width = (int)Math.Round(width * ClientSize.Width / 422.0); };
            return label;
        }

        protected Button ActionButton(Control parent, string text, int x, int y, int width, bool primary, EventHandler click)
        {
            var button = new GlassButton { Text = text, Primary = primary, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
                Bounds = new Rectangle(x, y, width, primary ? 42 : 34),
                BackColor = Color.Transparent, ForeColor = primary ? Color.White : ForeColor };
            button.FlatAppearance.MouseOverBackColor = Color.Transparent;
            button.FlatAppearance.MouseDownBackColor = Color.Transparent;
            button.Click += click;
            parent.Controls.Add(button);
            return button;
        }
    }

    internal sealed class SettingsForm : Window
    {
        public Account Result;
        TextBox Field(string label, string value, int x, int y, int width)
        {
            Caption(this, label, x, y, width, 10, Muted);
            var field = new TextBox { Text = value, Bounds = new Rectangle(x, y + 25, width, 28), AccessibleName = label };
            Controls.Add(field);
            return field;
        }

        public SettingsForm(Account original, bool creating) : base(creating ? "Add profile" : "Edit profile", 420)
        {
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            var name = Field("Profile name", original.Name, 22, 16, 378);
            var host = Field("SSH server", original.Host, 22, 83, 276);
            var port = Field("Port", original.Port.ToString(), 310, 83, 90);
            var user = Field("Username", original.User, 22, 150, 378);
            var password = Field("Password", original.Password, 22, 217, 378);
            password.UseSystemPasswordChar = true;
            var show = new CheckBox { Text = "Show password", Bounds = new Rectangle(22, 275, 180, 26) };
            show.CheckedChanged += delegate { password.UseSystemPasswordChar = !show.Checked; };
            Controls.Add(show);
            var udp = new CheckBox { Text = "Use imported Shadowsocks for VPN UDP", Checked = original.UdpHost != null,
                Visible = original.UdpHost != null, Bounds = new Rectangle(22, 309, 378, 27) };
            Controls.Add(udp);
            CancelButton = ActionButton(this, "Cancel", 175, 360, 104, false, delegate { Close(); });
            AcceptButton = ActionButton(this, "Save", 290, 356, 110, true, delegate {
                int number;
                Int32.TryParse(port.Text, out number);
                var account = new Account { Name = name.Text.Trim(), Host = host.Text.Trim(), Port = number,
                    User = user.Text.Trim(), Password = password.Text };
                if (account.Host == original.Host && account.Port == original.Port)
                {
                    account.Key = original.Key;
                    if (udp.Checked)
                    {
                        account.UdpHost = original.UdpHost;
                        account.UdpPort = original.UdpPort;
                        account.Method = original.Method;
                        account.UdpPassword = original.UdpPassword;
                    }
                }
                try { account.Validate(); }
                catch (InvalidDataException ex) { MessageBox.Show(this, ex.Message); return; }
                Result = account;
                DialogResult = DialogResult.OK;
            });
            ResumeLayout(true);
        }
    }
}
