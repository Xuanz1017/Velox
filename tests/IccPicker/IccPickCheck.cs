using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PaviseApp
{
    internal static class IccPickCheck
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        internal static int Main()
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            List<GameProfile> profiles = new List<GameProfile>();
            string[] seeds = new string[]
            {
                "反恐精英 2|cs2",
                "无畏契约|VALORANT-Win64-Shipping",
                "绝地求生|TslGame",
                "英雄联盟|League of Legends",
                "赛博朋克 2077|Cyberpunk2077"
            };
            foreach (string seed in seeds)
            {
                string[] parts = seed.Split('|');
                GameProfile profile = new GameProfile();
                profile.Name = parts[0];
                profile.ExecutablePath = parts[1] + ".exe";
                profile.Entries.Add(parts[1]);
                profiles.Add(profile);
            }
            IccGamePickDialog dialog = new IccGamePickDialog(profiles, new List<string> { "cs2", "chrome", "explorer" });
            dialog.StartPosition = FormStartPosition.Manual;
            dialog.Location = new Point(80, 80);
            dialog.Show();
            Application.DoEvents();
            System.Threading.Thread.Sleep(700);
            Application.DoEvents();
            System.Text.StringBuilder report = new System.Text.StringBuilder();
            report.AppendLine("client=" + dialog.ClientSize.Width + "x" + dialog.ClientSize.Height + " scale=" + Theme.S(100));
            foreach (Control control in dialog.Controls)
            {
                report.AppendLine(control.GetType().Name + " " + control.Name + " " + control.Left + "," + control.Top + " " + control.Width + "x" + control.Height + " visible=" + control.Visible);
            }
            System.IO.File.WriteAllText("pick.txt", report.ToString());
            Rectangle bounds = dialog.Bounds;
            using (Bitmap bitmap = new Bitmap(bounds.Width, bounds.Height))
            {
                using (Graphics graphics = Graphics.FromImage(bitmap))
                {
                    graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
                }
                bitmap.Save("pick.png");
            }
            dialog.Close();
            return 0;
        }
    }
}
