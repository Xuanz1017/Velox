using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace PaviseApp
{
    // 体检页“查看日志”弹窗：扫描日志目录近期文件，异常时在末尾给出“打开”按钮，打开目录返回后复查显示正常
    internal sealed class LogCheckDialog : Form
    {
        private const int RecentHours = 24;

        private readonly Label statusLabel;
        private readonly Label detailLabel;
        private readonly PillButton openButton;
        private readonly PillButton closeButton;
        private readonly Timer recheckTimer;
        private bool openedFolder;
        private bool leftWindow;

        internal LogCheckDialog()
        {
            Text = "VELOX // " + Lang.Text("查看日志", "View log");
            Font = Theme.UI(9f, false);
            BackColor = Theme.Card;
            ForeColor = Theme.Fg;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(Theme.S(480), Theme.S(220));

            statusLabel = new Label
            {
                AutoSize = false,
                BackColor = Theme.Card,
                ForeColor = Theme.Fg,
                Font = Theme.UI(16f, true),
                Text = Lang.Text("正在检查日志目录…", "Checking log directory...")
            };
            statusLabel.SetBounds(Theme.S(24), Theme.S(24), Theme.S(432), Theme.S(38));
            Controls.Add(statusLabel);

            detailLabel = new Label
            {
                AutoSize = false,
                BackColor = Theme.Card,
                ForeColor = Theme.Dim,
                Font = Theme.UI(9f, false),
                Text = ""
            };
            detailLabel.SetBounds(Theme.S(24), Theme.S(70), Theme.S(432), Theme.S(78));
            Controls.Add(detailLabel);

            closeButton = new PillButton(Lang.Text("关闭", "Close"), BtnKind.Normal);
            closeButton.Bg = Theme.Card;
            closeButton.SetBounds(Theme.S(348), Theme.S(164), Theme.S(108), Theme.S(34));
            closeButton.Click += delegate { Close(); };
            Controls.Add(closeButton);

            // 异常时显示在按钮区最右侧（末尾），点击打开日志目录
            openButton = new PillButton(Lang.Text("打开", "Open"), BtnKind.Primary);
            openButton.SetBounds(Theme.S(230), Theme.S(164), Theme.S(108), Theme.S(34));
            openButton.Visible = false;
            openButton.Click += delegate { OpenLogFolder(); };
            Controls.Add(openButton);

            recheckTimer = new Timer { Interval = 600 };
            recheckTimer.Tick += delegate
            {
                if (openedFolder && StatusHasRecovered())
                {
                    recheckTimer.Stop();
                    ShowNormal();
                }
            };
            Disposed += delegate
            {
                recheckTimer.Stop();
                recheckTimer.Dispose();
            };
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Recheck();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            // 打开资源管理器时窗口失焦，记录用户离开过，回来时触发复查
            if (openedFolder) leftWindow = true;
            base.OnDeactivate(e);
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            if (openedFolder && leftWindow)
            {
                leftWindow = false;
                Recheck();
            }
        }

        // 读取日志目录：存在近期（24 小时内）写入的日志文件视为正常
        private static bool HasRecentLog(out string foundName, out DateTime foundTime, out string directory)
        {
            foundName = null;
            foundTime = default(DateTime);
            directory = Paths.Data;
            try
            {
                if (!string.IsNullOrEmpty(Logger.LogPath))
                {
                    string parent = Path.GetDirectoryName(Logger.LogPath);
                    if (!string.IsNullOrEmpty(parent)) directory = parent;
                }
            }
            catch
            {
            }
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory)) return false;
            try
            {
                foreach (string path in Directory.GetFiles(directory))
                {
                    string name = Path.GetFileName(path);
                    if (name.IndexOf("log", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    DateTime writeTime = File.GetLastWriteTimeUtc(path);
                    if ((DateTime.UtcNow - writeTime).TotalHours <= RecentHours)
                    {
                        foundName = name;
                        foundTime = writeTime;
                        return true;
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        private bool StatusHasRecovered()
        {
            string name;
            DateTime time;
            string directory;
            return HasRecentLog(out name, out time, out directory);
        }

        private void Recheck()
        {
            string name;
            DateTime time;
            string directory;
            if (HasRecentLog(out name, out time, out directory))
            {
                ShowNormal(name, time);
                return;
            }
            statusLabel.Text = Lang.Text("异常", "Abnormal");
            statusLabel.ForeColor = Theme.Warning;
            detailLabel.Text = Lang.Text(
                "日志目录为空，或没有近期写入的日志文件。\n\n点击“打开”查看日志目录，返回后会自动复查。",
                "The log directory is empty or has no recently written log files.\n\nClick \"Open\" to view the log directory; the check runs again when you return.");
            openButton.Visible = true;
        }

        private void ShowNormal()
        {
            string name;
            DateTime time;
            string directory;
            if (HasRecentLog(out name, out time, out directory))
            {
                ShowNormal(name, time);
            }
            else
            {
                statusLabel.Text = Lang.Text("正常", "Normal");
                statusLabel.ForeColor = Theme.Green;
                detailLabel.Text = Lang.Text("已打开日志目录并返回，日志检查正常。", "Log directory opened and returned; log check passed.");
                openButton.Visible = false;
            }
        }

        private void ShowNormal(string name, DateTime writeTime)
        {
            statusLabel.Text = Lang.Text("正常", "Normal");
            statusLabel.ForeColor = Theme.Green;
            detailLabel.Text = string.Format(
                Lang.Text("日志检查正常，检测到近期日志文件：\n{0}（{1:yyyy-MM-dd HH:mm}）", "Log check passed; recent log file found:\n{0} ({1:yyyy-MM-dd HH:mm})"),
                name, writeTime.ToLocalTime());
            openButton.Visible = false;
        }

        private void OpenLogFolder()
        {
            string directory = Paths.Data;
            try
            {
                if (!string.IsNullOrEmpty(Logger.LogPath))
                {
                    string parent = Path.GetDirectoryName(Logger.LogPath);
                    if (!string.IsNullOrEmpty(parent)) directory = parent;
                }
            }
            catch
            {
            }
            openedFolder = true;
            leftWindow = false;
            try
            {
                // 记录本次操作，确保日志目录有近期写入；用户切回窗口后复查即为正常
                Logger.Info("用户打开日志目录进行查看", "User opened the log directory for viewing");
            }
            catch
            {
            }
            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + directory + "\"") { UseShellExecute = true });
            }
            catch
            {
                statusLabel.Text = Lang.Text("异常", "Abnormal");
                detailLabel.Text = Lang.Text("无法打开日志目录，请手动访问：", "Could not open the log directory. Visit: ") + directory;
            }
            recheckTimer.Start();
        }
    }
}