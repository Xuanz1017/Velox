using System;
using System.Drawing;
using System.Windows.Forms;

namespace PaviseApp
{
    internal partial class PanelForm : Form
    {
        // 底部导航「下载应用」页 复用控制台卡片与胶囊按钮 保持与其它页同一套视觉
        private void BuildDownloadPage()
        {
            Native.Dark(pageDownload);
            bool custom = ClientBranding.Current.IsCustom;
            string brandName = custom ? ClientBranding.Current.AppName : "VELOX";
            bool hasNotice = custom && !string.IsNullOrEmpty(ClientBranding.Current.NoticeText);
            CardLabel(pageDownload, hasNotice
                    ? (string.IsNullOrEmpty(ClientBranding.Current.NoticeTitle) ? Lang.Text("公告", "Notice") : ClientBranding.Current.NoticeTitle)
                    : Lang.T("contact.download"),
                30, 16, 420, 34, 17f, true, Theme.Fg).Name = "downloadTitle";
            CardLabel(pageDownload, hasNotice
                    ? Lang.Text("服务商发布的最新消息。", "Latest message from your provider.")
                    : Lang.Text("应用列表暂未接入，后续会在这里上架。", "No apps yet. New releases will be listed here."),
                30, 54, ContentW - 60, 22, 8.4f, false, Theme.Dim).Name = "downloadSub";

            int cardHeight = 180;
            RoundPanel sources = MakeConsolePanel(pageDownload, 30, 88, ContentW, cardHeight, true);
            sources.Name = "downloadSources";
            CardLabel(sources, brandName.ToUpperInvariant() + (hasNotice ? " // NOTICE" : " // DOWNLOAD"),
                20, 15, ContentW - 40, 20, 7.6f, true, Theme.Faint).Name = "downloadSourcesHeading";
            if (hasNotice)
            {
                Label notice = CardLabel(sources, ClientBranding.Current.NoticeText, 20, 44, ContentW - 40, 118, 9f, false, Theme.Fg);
                notice.Name = "downloadNotice";
                notice.AutoEllipsis = false;
            }
            else
            {
                Label empty = CardLabel(sources, Lang.Text("暂无应用", "No apps yet"), 20, 64, ContentW - 40, 30, 13f, true, Theme.Dim);
                empty.Name = "downloadEmpty";
                empty.TextAlign = ContentAlignment.MiddleCenter;
                Label emptyHint = CardLabel(sources, Lang.Text("新增应用会统一展示在这个列表里。", "New apps will appear in this list."),
                    20, 100, ContentW - 40, 22, 8.2f, false, Theme.Faint);
                emptyHint.Name = "downloadEmptyHint";
                emptyHint.TextAlign = ContentAlignment.MiddleCenter;
            }

            int infoTop = 88 + cardHeight + 12;
            RoundPanel info = MakeConsolePanel(pageDownload, 30, infoTop, ContentW, 118, false);
            info.Name = "downloadInfo";
            CardLabel(info, Lang.Text("当前构建", "THIS BUILD").ToUpperInvariant(), 20, 15, 200, 20, 7.6f, true, Theme.Faint).Name = "downloadInfoHeading";
            AccentLabel(info, App.VersionTag, 20, 38, 240, 34, 18f, true).Name = "downloadVersion";
            CardLabel(info, "WINDOWS x64", 20, 78, 240, 20, 8f, false, Theme.Dim).Name = "downloadPlatform";
            string hint = custom
                ? Lang.Text("这个版本由服务商发布。升级前请先退出程序，安装包会覆盖同名程序，配置与游戏库保留。",
                    "This build is published by your provider. Quit the app before upgrading; settings and game library are kept.")
                : Lang.Text("升级前请先退出正在运行的 Velox，安装包会覆盖同名程序，配置与游戏库保留。",
                    "Quit Velox before upgrading; the installer overwrites the executable and keeps your settings and game library.");
            CardLabel(info, hint, 300, 38, ContentW - 340, 62, 8.2f, false, Theme.Dim).Name = "downloadHint";

            // 白标版：更新入口指向服务商的下载页，不再连官方源
            if (custom && !string.IsNullOrEmpty(ClientBranding.Current.UpdateUrl))
            {
                PillButton update = new PillButton(Lang.Text("前往下载", "Open download"), BtnKind.Primary);
                update.SetBounds(Theme.S(ContentW - 190), Theme.S(infoTop + 128), Theme.S(150), Theme.S(34));
                update.Name = "downloadBrandUpdate";
                update.Click += delegate { OpenBrandUpdatePage(); };
                pageDownload.Controls.Add(update);
            }
        }

        // 服务商公告：内容变了才弹一次，读过的记在设置里
        private void QueueBrandNotice()
        {
            try
            {
                ClientBranding brand = ClientBranding.Current;
                if (!brand.IsCustom || string.IsNullOrEmpty(brand.InstanceKey)) return;
                string text = brand.NoticeText;
                if (string.IsNullOrEmpty(text)) return;
                string stamp = (brand.NoticeTitle + "|" + text).GetHashCode().ToString("X8");
                if (Settings.LoadStr("BrandNoticeSeen", "") == stamp) return;
                Settings.SaveStr("BrandNoticeSeen", stamp);
                Timer timer = new Timer();
                timer.Interval = 1200;
                timer.Tick += delegate
                {
                    timer.Stop();
                    timer.Dispose();
                    if (IsDisposed || Disposing) return;
                    string title = string.IsNullOrEmpty(brand.NoticeTitle) ? brand.AppName : brand.NoticeTitle;
                    PaviseDialog.Info(this, title, text);
                };
                timer.Start();
            }
            catch
            {
            }
        }

        // 服务商在后台发布的版本：本机版本更低就提示一次，内容变了再提示
        private void QueueReleaseNotice()
        {
            try
            {
                ClientBranding brand = ClientBranding.Current;
                if (!brand.IsCustom || string.IsNullOrEmpty(brand.LatestVersion)) return;
                if (!UpdateChecker.IsNewer(brand.LatestVersion, App.Version)) return;
                if (Settings.LoadStr("BrandReleaseSeen", "") == brand.LatestVersion) return;
                string notes = string.IsNullOrEmpty(brand.ReleaseNotes)
                    ? Lang.Text("服务商已发布新版本，建议尽快更新。", "Your provider released a new version. Please update when you can.")
                    : brand.ReleaseNotes + (BrandUpdate.IsAvailable()
                        ? "\n\n" + Lang.Text("点「立即更新」会下载并在重启后自动完成安装。", "Choose Update now to download and install after a restart.")
                        : "\n\n" + Lang.Text("点「前往更新」打开下载页。", "Choose Update now to open the download page."));
                Timer timer = new Timer();
                timer.Interval = 1600;
                timer.Tick += delegate
                {
                    timer.Stop();
                    timer.Dispose();
                    if (IsDisposed || Disposing) return;
                    string title = brand.AppName + " " + Lang.Text("发现新版本", "New version") + " " + brand.LatestVersion;
                    PaviseDialog.ShowWithSecondaryAction(this, title, notes,
                        Lang.Text("立即更新", "Update now"),
                        Lang.Text("下载页打不开，请手动访问官网", "Download page failed, open the website"),
                        delegate
                        {
                            // 服务端下发了安装包才能自动更新，否则退回下载页
                            if (BrandUpdate.IsAvailable())
                            {
                                BrandUpdate.Begin(this);
                                return true;
                            }
                            return OpenBrandUpdateUrl();
                        }, 640);
                    // 弹过再记，避免弹窗失败后永远不再提示
                    Settings.SaveStr("BrandReleaseSeen", brand.LatestVersion);
                };
                timer.Start();
            }
            catch
            {
            }
        }

        private void AddDownloadRow(RoundPanel card, int index, string title, string detail, string buttonText, string url, bool primary, int rowTop, int rowHeight)
        {
            int y = rowTop + index * rowHeight;
            CardLabel(card, title, 20, y, 260, 22, 9.4f, true, Theme.Fg);
            CardLabel(card, detail, 20, y + 24, ContentW - 260, 20, 7.8f, false, Theme.Dim);

            PillButton button = new PillButton(buttonText, primary ? BtnKind.Primary : BtnKind.Normal);
            button.SetBounds(Theme.S(ContentW - 160), Theme.S(y + 6), Theme.S(120), Theme.S(32));
            string target = url;
            button.Enabled = !string.IsNullOrEmpty(target);
            button.Cursor = (button.Enabled ? Cursors.Hand : Cursors.Default);
            button.Click += delegate
            {
                if (!string.IsNullOrEmpty(target))
                {
                    OpenExternal(target);
                }
            };
            card.Controls.Add(button);
        }
    }
}
