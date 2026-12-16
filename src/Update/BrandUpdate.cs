using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;

namespace PaviseApp
{
    // 白标客户端自更新：服务商在后台发布的版本由服务端下发安装包地址与 SHA256，
    // 这里下载、校验、解包，退出后由脚本覆盖程序并重启（不依赖官方签名源）。
    internal static class BrandUpdate
    {
        internal static bool IsAvailable()
        {
            ClientBranding brand = ClientBranding.Current;
            return brand.IsCustom
                && !string.IsNullOrEmpty(brand.LatestVersion)
                && !string.IsNullOrEmpty(brand.UpdatePackageUrl)
                && UpdateChecker.IsNewer(brand.LatestVersion, App.Version);
        }

        internal static void Begin(IWin32Window owner)
        {
            ClientBranding brand = ClientBranding.Current;
            if (!IsAvailable())
            {
                OpenDownloadPage(owner);
                return;
            }
            if (!CanWriteInstallDirectory())
            {
                PaviseDialog.Warn(owner, brand.AppName, Lang.Text(
                    "当前安装目录没有写入权限，无法自动更新。请用管理员身份运行，或到下载页手动安装。",
                    "The install folder is not writable, so the automatic update cannot run. Run as administrator or install manually from the download page."));
                OpenDownloadPage(owner);
                return;
            }
            bool go = PaviseDialog.Confirm(owner, brand.AppName + " · " + Lang.Text("更新到 ", "Update to ") + brand.LatestVersion,
                Lang.Text("将下载新版本并自动重启完成安装。配置、游戏库和后台下发的文案都会保留。",
                    "The new build will be downloaded and installed after an automatic restart. Settings, game library and server-side text are kept."),
                DlgKind.Info);
            if (!go) return;
            using (BrandUpdateWindow window = new BrandUpdateWindow(brand))
            {
                window.ShowDialog(owner);
            }
        }

        internal static void OpenDownloadPage(IWin32Window owner)
        {
            string target = ClientBranding.Current.UpdateUrl;
            if (string.IsNullOrEmpty(target)) target = ClientBranding.Current.WebsiteUrl;
            if (string.IsNullOrEmpty(target))
            {
                PaviseDialog.Info(owner, ClientBranding.Current.AppName, Lang.Text(
                    "服务商还没有配置下载页，请联系服务商获取新版本。",
                    "Your provider has not set a download page yet. Contact them for the new build."));
                return;
            }
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
            catch { }
        }

        private static bool CanWriteInstallDirectory()
        {
            try
            {
                string probe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".velox-write-test");
                File.WriteAllText(probe, "1");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }

        internal static string StagingRoot
        {
            get { return Path.Combine(Path.GetTempPath(), "VeloxBrandUpdate"); }
        }

        internal static void CleanStaging()
        {
            try
            {
                if (Directory.Exists(StagingRoot)) Directory.Delete(StagingRoot, true);
            }
            catch
            {
            }
        }

        internal static string Download(string url, string destination, Action<long, long> progress, Func<bool> cancelled)
        {
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.Timeout = 30000;
            request.ReadWriteTimeout = 30000;
            request.UserAgent = "VeloxBrandUpdate";
            using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
            using (Stream input = response.GetResponseStream())
            using (FileStream output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                long total = response.ContentLength;
                byte[] buffer = new byte[81920];
                long received = 0;
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (cancelled != null && cancelled()) throw new OperationCanceledException();
                    output.Write(buffer, 0, read);
                    received += read;
                    if (progress != null) progress(received, total);
                }
                return destination;
            }
        }

        // 路径中出现这些字符会破坏 cmd / PowerShell 的单引号拼接
        private static bool ContainsScriptBreakingChar(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            return value.IndexOfAny(new char[] { '\'', '"', '\r', '\n', '`', '%' }) >= 0;
        }

        internal static string Sha256Of(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                byte[] hash = sha.ComputeHash(stream);
                var text = new System.Text.StringBuilder(hash.Length * 2);
                foreach (byte b in hash) text.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return text.ToString();
            }
        }

        // 校验安装包并写一个等待本进程退出后再解包覆盖的脚本
        internal static string PrepareInstall(string zipPath, string expectedSha, string newVersion)
        {
            // 服务端必须下发 SHA-256：缺失时拒绝安装，避免未校验的包直接覆盖程序目录
            if (string.IsNullOrEmpty(expectedSha))
                throw new InvalidDataException(Lang.Text("服务端未提供安装包校验值，已中止。", "The server did not provide a package checksum; the update was stopped."));
            string actual = Sha256Of(zipPath);
            if (!string.Equals(actual, expectedSha, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(Lang.Text("安装包校验失败，已中止。", "The downloaded package failed verification."));

            string installDirectory = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            string exeName = Path.GetFileName(Application.ExecutablePath);
            // 安装脚本会把路径拼进 PowerShell 单引号字符串，路径含引号或换行时拒绝执行
            if (ContainsScriptBreakingChar(zipPath) || ContainsScriptBreakingChar(installDirectory) || ContainsScriptBreakingChar(exeName))
                throw new InvalidDataException(Lang.Text("安装路径包含不支持的字符，已中止。", "The install path contains unsupported characters; the update was stopped."));
            string script = Path.Combine(Path.GetTempPath(), "VeloxBrandUpdate_apply.cmd");
            int pid = Process.GetCurrentProcess().Id;
            string body =
                "@echo off\r\n" +
                "setlocal\r\n" +
                ":wait\r\n" +
                "tasklist /FI \"PID eq " + pid.ToString(CultureInfo.InvariantCulture) + "\" | find \"" + pid.ToString(CultureInfo.InvariantCulture) + "\" >nul\r\n" +
                "if not errorlevel 1 (\r\n" +
                "  timeout /t 1 /nobreak >nul\r\n" +
                "  goto wait\r\n" +
                ")\r\n" +
                "powershell.exe -NoProfile -ExecutionPolicy Bypass -Command \"Expand-Archive -LiteralPath '" + zipPath + "' -DestinationPath '" + installDirectory + "' -Force\"\r\n" +
                "start \"\" \"" + Path.Combine(installDirectory, exeName) + "\"\r\n" +
                "timeout /t 5 /nobreak >nul\r\n" +
                "rmdir /s /q \"" + StagingRoot + "\"\r\n" +
                "(goto) 2>nul & del \"%~f0\"\r\n";
            File.WriteAllText(script, body, System.Text.Encoding.Default);
            return script;
        }

        internal static void RunScriptAndExit(string scriptPath)
        {
            ProcessStartInfo start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"))
            {
                Arguments = "/c \"" + scriptPath + "\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = Path.GetTempPath()
            };
            Process.Start(start);
            Application.Exit();
        }
    }

    // 下载/校验进度窗口：沿用控制台的深色卡片与品牌色
    internal sealed class BrandUpdateWindow : Form
    {
        private readonly ClientBranding brand;
        private readonly Label title;
        private readonly Label detail;
        private readonly ProgressBar bar;
        private readonly PillButton cancel;
        private readonly PillButton restart;
        private readonly ManualResetEvent stop = new ManualResetEvent(false);
        private string scriptPath;
        private string failure;

        internal BrandUpdateWindow(ClientBranding brand)
        {
            this.brand = brand;
            Text = brand.AppName + " " + Lang.Text("更新", "Update");
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = Theme.Bg;
            ForeColor = Theme.Fg;
            Font = Theme.UI(9.6f, false);
            ClientSize = new Size(Theme.S(520), Theme.S(196));

            title = new Label
            {
                Text = Lang.Text("正在下载 ", "Downloading ") + brand.LatestVersion,
                ForeColor = Theme.Fg,
                Font = Theme.UI(11f, true),
                BackColor = Color.Transparent,
                Bounds = new Rectangle(Theme.S(24), Theme.S(22), Theme.S(472), Theme.S(26))
            };
            detail = new Label
            {
                Text = Lang.Text("准备中…", "Preparing…"),
                ForeColor = Theme.Dim,
                Font = Theme.UI(8.8f, false),
                BackColor = Color.Transparent,
                Bounds = new Rectangle(Theme.S(24), Theme.S(52), Theme.S(472), Theme.S(22))
            };
            bar = new ProgressBar
            {
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Style = ProgressBarStyle.Marquee,
                Bounds = new Rectangle(Theme.S(24), Theme.S(84), Theme.S(472), Theme.S(10))
            };
            cancel = new PillButton(Lang.Text("取消", "Cancel"), BtnKind.Normal);
            cancel.Bg = Theme.Card;
            cancel.SetBounds(Theme.S(292), Theme.S(128), Theme.S(96), Theme.S(34));
            cancel.Click += delegate
            {
                stop.Set();
                Close();
            };
            restart = new PillButton(Lang.Text("重启更新", "Restart"), BtnKind.Primary);
            restart.SetBounds(Theme.S(400), Theme.S(128), Theme.S(96), Theme.S(34));
            restart.Visible = false;
            restart.Click += delegate
            {
                if (string.IsNullOrEmpty(scriptPath)) return;
                BrandUpdate.RunScriptAndExit(scriptPath);
            };
            Controls.AddRange(new Control[] { title, detail, bar, cancel, restart });
            Shown += delegate { BeginDownload(); };
        }

        private void BeginDownload()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                string zip = Path.Combine(BrandUpdate.StagingRoot, "package.zip");
                try
                {
                    BrandUpdate.CleanStaging();
                    Directory.CreateDirectory(BrandUpdate.StagingRoot);
                    BrandUpdate.Download(brand.UpdatePackageUrl, zip,
                        delegate(long received, long total) { Post(received, total); },
                        delegate { return stop.WaitOne(0); });
                    PostStatus(Lang.Text("正在校验安装包…", "Verifying the package…"));
                    scriptPath = BrandUpdate.PrepareInstall(zip, brand.UpdateSha256, brand.LatestVersion);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception ex)
                {
                    failure = ex.Message;
                }
                if (IsDisposed) return;
                try { BeginInvoke(new Action(Finish)); } catch { }
            });
        }

        private void Post(long received, long total)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(delegate
                {
                    if (total > 0)
                    {
                        bar.Style = ProgressBarStyle.Continuous;
                        bar.Value = (int)Math.Min(100, received * 100 / total);
                        detail.Text = Bytes(received) + " / " + Bytes(total);
                    }
                    else
                    {
                        detail.Text = Bytes(received);
                    }
                }));
            }
            catch
            {
            }
        }

        private void PostStatus(string text)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(delegate { detail.Text = text; })); } catch { }
        }

        private void Finish()
        {
            if (!string.IsNullOrEmpty(failure))
            {
                title.Text = Lang.Text("更新未完成", "Update did not finish");
                detail.Text = failure;
                bar.Style = ProgressBarStyle.Continuous;
                bar.Value = 0;
                cancel.Text = Lang.Text("关闭", "Close");
                return;
            }
            title.Text = Lang.Text("已下载 ", "Downloaded ") + brand.LatestVersion;
            detail.Text = Lang.Text("点「重启更新」后程序会关闭，覆盖并自动重新启动。", "Choose Restart to close, replace and relaunch automatically.");
            bar.Style = ProgressBarStyle.Continuous;
            bar.Value = 100;
            cancel.Visible = false;
            restart.Visible = true;
        }

        private static string Bytes(long size)
        {
            if (size >= 1048576L) return (size / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
            if (size >= 1024L) return (size / 1024.0).ToString("0", CultureInfo.InvariantCulture) + " KB";
            return size.ToString(CultureInfo.InvariantCulture) + " B";
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            stop.Set();
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                stop.Set();
                stop.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

