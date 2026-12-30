using ssh_vpn;
using System;
using System.Windows.Forms;
using System.Drawing;
class UiTest
{
    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var data = new Profiles { Vpn = true };
        data.Items.Add(new Account { Name = "London", Host = "vpn.example.com", User = "nima", UdpHost = "example.com" });
        foreach (int percent in new[] { 0, 100, 150, 175 })
        using (var form = new Form1(data, false))
        {
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-5000, -5000);
            form.ShowInTaskbar = false;
            form.Show();
            Application.DoEvents();
            if (percent == 0)
            {
                using (var timer = new Timer { Interval = 250 })
                {
                    timer.Tick += delegate {
                        timer.Stop();
                        var about = (AboutForm)form.OwnedForms[0];
                        using (var preview = new Bitmap(about.Width, about.Height))
                        {
                            about.DrawToBitmap(preview, new Rectangle(Point.Empty, about.Size));
                            preview.Save("About.png");
                        }
                        about.Close();
                    };
                    timer.Start();
                    foreach (Control item in form.Controls)
                        if (item.Text == "About") ((Button)item).PerformClick();
                    if (timer.Enabled) throw new Exception("About did not open");
                }
            }
            float factor = (422f * percent / 100) / form.ClientSize.Width;
            if (percent != 0 && Math.Abs(factor - 1) > .01)
            {
                form.Scale(new SizeF(factor, factor));
                ScaleFonts(form, factor);
            }
            foreach (Control group in form.Controls)
            foreach (Control child in group.Controls)
            {
                if (child.Right > group.ClientSize.Width) throw new Exception("Clipped: " + child.Text);
                if (!(child is ComboBox)) continue;
                foreach (Control sibling in group.Controls)
                    if (sibling != child && sibling.Bounds.IntersectsWith(child.Bounds))
                        throw new Exception("Profile selector overlaps " + sibling.Text);
            }
            using (var bitmap = new Bitmap(form.Width, form.Height))
            {
                form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
                bitmap.Save("preview" + percent + ".png");
            }
        }
    }

    static void ScaleFonts(Control parent, float factor)
    {
        foreach (Control child in parent.Controls) ScaleFonts(child, factor);
        parent.Font = new Font(parent.Font.FontFamily, parent.Font.Size * factor, parent.Font.Style);
    }
}
