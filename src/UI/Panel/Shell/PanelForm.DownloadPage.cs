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
            CardLabel(pageDownload, Lang.T("contact.download"), 30, 16, 420, 34, 17f, true, Theme.Fg).Name = "downloadTitle";
            CardLabel(pageDownload, Lang.Text("应用列表暂未接入，后续会在这里上架。", "No apps yet. New releases will be listed here."),
                30, 54, ContentW - 60, 22, 8.4f, false, Theme.Dim).Name = "downloadSub";

            int cardHeight = 180;
            RoundPanel sources = MakeConsolePanel(pageDownload, 30, 88, ContentW, cardHeight, true);
            sources.Name = "downloadSources";
            string downloadBrand = ClientBranding.Current.IsCustom ? ClientBranding.Current.AppName.ToUpperInvariant() : "VELOX";
            CardLabel(sources, downloadBrand + " // DOWNLOAD", 20, 15, ContentW - 40, 20, 7.6f, true, Theme.Faint).Name = "downloadSourcesHeading";
            Label empty = CardLabel(sources, Lang.Text("暂无应用", "No apps yet"), 20, 64, ContentW - 40, 30, 13f, true, Theme.Dim);
            empty.Name = "downloadEmpty";
            empty.TextAlign = ContentAlignment.MiddleCenter;
            Label emptyHint = CardLabel(sources, Lang.Text("新增应用会统一展示在这个列表里。", "New apps will appear in this list."),
                20, 100, ContentW - 40, 22, 8.2f, false, Theme.Faint);
            emptyHint.Name = "downloadEmptyHint";
            emptyHint.TextAlign = ContentAlignment.MiddleCenter;

            int infoTop = 88 + cardHeight + 12;
            RoundPanel info = MakeConsolePanel(pageDownload, 30, infoTop, ContentW, 118, false);
            info.Name = "downloadInfo";
            CardLabel(info, Lang.Text("当前构建", "THIS BUILD").ToUpperInvariant(), 20, 15, 200, 20, 7.6f, true, Theme.Faint).Name = "downloadInfoHeading";
            AccentLabel(info, App.VersionTag, 20, 38, 240, 34, 18f, true).Name = "downloadVersion";
            CardLabel(info, "WINDOWS x64", 20, 78, 240, 20, 8f, false, Theme.Dim).Name = "downloadPlatform";
            CardLabel(info, Lang.Text("升级前请先退出正在运行的 Velox，安装包会覆盖同名程序，配置与游戏库保留。",
                    "Quit Velox before upgrading; the installer overwrites the executable and keeps your settings and game library."),
                300, 38, ContentW - 340, 62, 8.2f, false, Theme.Dim).Name = "downloadHint";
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
