using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace PaviseApp
{
    internal partial class PanelForm : Form
    {
        private DBPanel pageIcc;
        private Panel iccChipHost;
        private Label iccDeviceValue;
        private Label iccCurrentValue;
        private Label iccStatus;
        private Label iccBindingValue;
        private Toggle iccAutoApply;
        private PillButton iccApplyButton;
        private PillButton iccRestoreButton;
        private IccProfileEntry iccSelectedEntry;
        private readonly List<IccProfileChip> iccChips = new List<IccProfileChip>();

        private static string IccText(string zh, string en)
        {
            return PerformancePolicy.Text(zh, en);
        }

        // 底部导航「ICC 滤镜」页 左侧状态 右侧配置列表 下方导入 全部复用控制台卡片
        private void BuildIccPage()
        {
            Native.Dark(pageIcc);
            CardLabel(pageIcc, IccText("ICC 滤镜", "ICC filter"), 30, 16, 420, 34, 17f, true, Theme.Fg).Name = "iccTitle";
            CardLabel(pageIcc, IccText("点选配置即可即时生效；绑定程序后仅在它运行时套用，退出自动还原。",
                    "Pick a profile to apply it instantly; reset to the Windows default whenever you want."),
                30, 54, ContentW - 60, 22, 8.4f, false, Theme.Dim).Name = "iccSub";

            int cardTop = 88;
            int cardHeight = 336;

            RoundPanel device = MakeConsolePanel(pageIcc, 30, cardTop, 470, cardHeight, true);
            device.Name = "iccDevice";
            CardLabel(device, "DEVICE // COLOR", 20, 15, 300, 20, 7.6f, true, Theme.Faint).Name = "iccDeviceHeading";
            CardLabel(device, IccText("显示器", "Display"), 20, 44, 200, 18, 8f, false, Theme.Dim).Name = "iccDeviceLabel";
            iccDeviceValue = CardLabel(device, IccColorProfiles.DisplaySummary(), 20, 64, 430, 24, 9f, true, Theme.Fg);
            iccDeviceValue.Name = "iccDeviceValue";
            CardLabel(device, IccText("当前配置", "Active profile"), 20, 96, 200, 18, 8f, false, Theme.Dim).Name = "iccCurrentLabel";
            iccCurrentValue = CardLabel(device, "", 20, 116, 430, 24, 9f, true, Theme.Fg);
            iccCurrentValue.Name = "iccCurrentValue";

            iccAutoApply = new Toggle();
            iccAutoApply.Name = "iccAutoApply";
            iccAutoApply.Checked = IccColorProfiles.AutoApply;
            iccAutoApply.SetBounds(Theme.S(20), Theme.S(156), Theme.S(46), Theme.S(26));
            iccAutoApply.CheckedChanged += delegate
            {
                IccColorProfiles.AutoApply = iccAutoApply.Checked;
                SetIccStatus(iccAutoApply.Checked
                    ? IccText("已开启：下次启动自动应用当前配置。", "On: the current profile is applied at every launch.")
                    : IccText("已关闭：仅在手动点击时应用。", "Off: profiles are applied only when you click."));
            };
            device.Controls.Add(iccAutoApply);
            CardLabel(device, IccText("启动时自动应用", "Apply at startup"), 74, 158, 260, 22, 8.6f, false, Theme.Fg).Name = "iccAutoApplyLabel";

            iccApplyButton = new PillButton(IccText("应用滤镜", "Apply"), BtnKind.Primary);
            iccApplyButton.Name = "iccApply";
            iccApplyButton.SetBounds(Theme.S(20), Theme.S(198), Theme.S(132), Theme.S(34));
            iccApplyButton.Click += delegate { OnIccApply(); };
            device.Controls.Add(iccApplyButton);

            iccRestoreButton = new PillButton(IccText("还原系统默认", "Reset"), BtnKind.Normal);
            iccRestoreButton.Name = "iccRestore";
            iccRestoreButton.SetBounds(Theme.S(164), Theme.S(198), Theme.S(152), Theme.S(34));
            iccRestoreButton.Click += delegate { OnIccRestore(); };
            device.Controls.Add(iccRestoreButton);

            CardLabel(device, IccText("程序绑定", "Process binding"), 20, 246, 200, 18, 8f, false, Theme.Dim).Name = "iccBindingLabel";
            iccBindingValue = CardLabel(device, IccColorProfiles.BindingSummary, 20, 266, 430, 22, 8.8f, true, Theme.Fg);
            iccBindingValue.Name = "iccBindingValue";

            PillButton bindButton = new PillButton(IccText("选择游戏", "Pick game"), BtnKind.Normal);
            bindButton.Name = "iccBindPick";
            bindButton.SetBounds(Theme.S(20), Theme.S(294), Theme.S(118), Theme.S(32));
            bindButton.Click += delegate { OnIccPickBound(); };
            device.Controls.Add(bindButton);

            PillButton unbindButton = new PillButton(IccText("清除绑定", "Clear"), BtnKind.Normal);
            unbindButton.Name = "iccBindClear";
            unbindButton.SetBounds(Theme.S(150), Theme.S(294), Theme.S(110), Theme.S(32));
            unbindButton.Click += delegate { OnIccClearBinding(); };
            device.Controls.Add(unbindButton);

            int rightWidth = ContentW - 520;
            RoundPanel profiles = MakeConsolePanel(pageIcc, 520, cardTop, rightWidth, cardHeight, false);
            profiles.Name = "iccProfiles";
            CardLabel(profiles, "PROFILES // ICC", 20, 15, 300, 20, 7.6f, true, Theme.Faint).Name = "iccProfilesHeading";

            iccChipHost = new Panel();
            iccChipHost.Name = "iccChipHost";
            iccChipHost.BackColor = Color.Transparent;
            iccChipHost.AutoScroll = true;
            iccChipHost.SetBounds(Theme.S(16), Theme.S(40), Theme.S(rightWidth - 32), Theme.S(cardHeight - 56));
            profiles.Controls.Add(iccChipHost);

            int bottomTop = cardTop + cardHeight + 12;
            RoundPanel import = MakeConsolePanel(pageIcc, 30, bottomTop, ContentW, ContentW > 0 ? 132 : 132, false);
            import.Name = "iccImport";
            CardLabel(import, "IMPORT // SOURCE", 20, 15, 300, 20, 7.6f, true, Theme.Faint).Name = "iccImportHeading";
            CardLabel(import, IccText("支持 .icc / .icm。导入后文件会复制到本地配置目录，原文件可随意删除。",
                    "Supports .icc / .icm. Files are copied into the local profile folder, so the originals can be deleted."),
                20, 42, ContentW - 260, 20, 8.2f, false, Theme.Dim).Name = "iccImportHint";

            PillButton importButton = new PillButton(IccText("导入 ICC 文件夹", "Import folder"), BtnKind.Primary);
            importButton.Name = "iccImportFolder";
            importButton.SetBounds(Theme.S(20), Theme.S(74), Theme.S(168), Theme.S(34));
            importButton.Click += delegate { OnIccImport(); };
            import.Controls.Add(importButton);

            PillButton openFolder = new PillButton(IccText("打开配置目录", "Open folder"), BtnKind.Normal);
            openFolder.Name = "iccOpenFolder";
            openFolder.SetBounds(Theme.S(200), Theme.S(74), Theme.S(150), Theme.S(34));
            openFolder.Click += delegate { OnIccOpenFolder(); };
            import.Controls.Add(openFolder);

            iccStatus = CardLabel(import, "", 380, 80, ContentW - 400, 22, 8.2f, false, Theme.Dim);
            iccStatus.Name = "iccStatus";

            RefreshIccProfiles();
            IccColorProfiles.EnsureBindingWatch();
            ThreadPool.QueueUserWorkItem(delegate { IccColorProfiles.ApplyOnStartup(); });
        }

        private void RefreshIccProfiles()
        {
            if (iccChipHost == null) return;
            iccChipHost.SuspendLayout();
            foreach (IccProfileChip chip in iccChips) { iccChipHost.Controls.Remove(chip); chip.Dispose(); }
            iccChips.Clear();

            List<IccProfileEntry> entries = IccColorProfiles.List();
            string selected = IccColorProfiles.SelectedProfile;
            int columns = 4;
            int gap = 8;
            int width = Math.Max(Theme.S(90), (iccChipHost.ClientSize.Width - gap * (columns - 1) - Theme.S(4)) / columns);
            int height = Theme.S(38);
            for (int i = 0; i < entries.Count; i++)
            {
                IccProfileEntry entry = entries[i];
                IccProfileChip chip = new IccProfileChip(entry);
                chip.Selected = !string.IsNullOrEmpty(selected) && string.Equals(selected, entry.Path, StringComparison.OrdinalIgnoreCase);
                chip.Picked = delegate(IccProfileChip picked) { SelectIccChip(picked); };
                chip.SetBounds((i % columns) * (width + gap), (i / columns) * (height + gap), width, height);
                iccChipHost.Controls.Add(chip);
                iccChips.Add(chip);
            }
            if (entries.Count == 0)
            {
                Label empty = CardLabel(iccChipHost, IccText("还没有 ICC 配置，点下方「导入 ICC 文件夹」。", "No profiles yet. Use \"Import folder\" below."),
                    4, 4, Math.Max(1, iccChipHost.ClientSize.Width - 12), 24, 8.4f, false, Theme.Dim);
                empty.Name = "iccEmptyHint";
            }
            iccChipHost.ResumeLayout();
            SyncIccSelection();
        }

        private void SelectIccChip(IccProfileChip picked)
        {
            iccSelectedEntry = picked == null ? null : picked.Entry;
            foreach (IccProfileChip chip in iccChips) chip.Selected = chip == picked;
            foreach (IccProfileChip chip in iccChips) chip.Invalidate();
            SyncIccSelection();
            if (picked == null) return;
            if (IccColorProfiles.BindingConfigured)
            {
                IccColorProfiles.BoundProfile = picked.Entry.Path;
                SetIccStatus(IccText("已绑定：", "Bound: ") + IccColorProfiles.BoundProcess + IccText(" 运行时自动套用。", " applies while it runs."));
                return;
            }
            OnIccApply();
        }

        private void SyncIccSelection()
        {
            if (iccCurrentValue == null) return;
            string selected = IccColorProfiles.SelectedProfile;
            if (string.IsNullOrEmpty(selected)) iccCurrentValue.Text = IccText("未应用（系统默认）", "Not applied (Windows default)");
            else iccCurrentValue.Text = IccColorProfiles.DisplayNameFor(selected);
            if (iccApplyButton != null) iccApplyButton.Enabled = iccSelectedEntry != null;
            if (iccBindingValue != null) iccBindingValue.Text = IccColorProfiles.BindingSummary;
        }

        // 指定游戏运行时才套用 退出后自动还原
        private void OnIccPickBound()
        {
            if (iccSelectedEntry == null)
            {
                SetIccStatus(IccText("先在右侧选一个 ICC 配置，再绑定游戏。", "Pick a profile on the right first, then bind a game."));
                return;
            }
            List<GameProfile> profiles = new List<GameProfile>();
            try
            {
                if (gameMode != null) profiles.AddRange(gameMode.GetProfiles());
            }
            catch
            {
            }
            using (IccGamePickDialog dialog = new IccGamePickDialog(profiles, IccGamePickDialog.RunningSnapshot()))
            {
                if (ShowDim(dialog) != DialogResult.OK || dialog.Selected == null) return;
                IccColorProfiles.BoundProcess = string.Join(";", dialog.Selected.Processes.ToArray());
                IccColorProfiles.BoundProfile = iccSelectedEntry.Path;
                IccColorProfiles.BoundName = dialog.Selected.Name;
                IccColorProfiles.EnsureBindingWatch();
                SyncIccSelection();
                SetIccStatus(IccText("已绑定「", "Bound to ") + dialog.Selected.Name + IccText("」，它启动时自动套用，退出后还原。", " — applies while it runs, resets after exit."));
            }
        }

        private void OnIccClearBinding()
        {
            IccColorProfiles.BoundProcess = "";
            IccColorProfiles.BoundProfile = "";
            IccColorProfiles.BoundName = "";
            SyncIccSelection();
            SetIccStatus(IccText("已清除绑定，恢复全局模式。", "Binding cleared; back to global mode."));
        }

        private void SetIccStatus(string message)
        {
            if (iccStatus == null) return;
            iccStatus.Text = message ?? "";
        }

        private void OnIccApply()
        {
            if (iccSelectedEntry == null)
            {
                SetIccStatus(IccText("先在上方选择一个配置。", "Pick a profile above first."));
                return;
            }
            IccProfileEntry entry = iccSelectedEntry;
            SetIccStatus(IccText("正在应用…", "Applying…"));
            ThreadPool.QueueUserWorkItem(delegate
            {
                string error;
                bool ok = IccColorProfiles.Apply(entry, out error);
                PostIcc(delegate
                {
                    SyncIccSelection();
                    SetIccStatus(ok
                        ? IccText("已应用：", "Applied: ") + entry.Name
                        : (error ?? IccText("应用失败。", "Apply failed.")));
                });
            });
        }

        private void OnIccRestore()
        {
            SetIccStatus(IccText("正在还原…", "Resetting…"));
            ThreadPool.QueueUserWorkItem(delegate
            {
                string error;
                bool ok = IccColorProfiles.Restore(out error);
                PostIcc(delegate
                {
                    iccSelectedEntry = null;
                    foreach (IccProfileChip chip in iccChips) chip.Selected = false;
                    foreach (IccProfileChip chip in iccChips) chip.Invalidate();
                    SyncIccSelection();
                    SetIccStatus(ok
                        ? IccText("已还原为系统默认。", "Restored the Windows default.")
                        : (error ?? IccText("还原失败。", "Reset failed.")));
                });
            });
        }

        private void OnIccImport()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = IccText("选择包含 .icc / .icm 的文件夹", "Pick a folder containing .icc / .icm files");
                dialog.ShowNewFolderButton = false;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                string folder = dialog.SelectedPath;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string error;
                    int added = IccColorProfiles.Import(folder, out error);
                    PostIcc(delegate
                    {
                        RefreshIccProfiles();
                        if (!string.IsNullOrEmpty(error)) { SetIccStatus(error); return; }
                        SetIccStatus(added > 0
                            ? IccText("已导入 ", "Imported ") + added + IccText(" 个配置。", " profile(s).")
                            : IccText("没有新增文件（可能已存在）。", "Nothing new (already imported)."));
                    });
                });
            }
        }

        private void OnIccOpenFolder()
        {
            try
            {
                Directory.CreateDirectory(IccColorProfiles.StoreDirectory);
                Process.Start(new ProcessStartInfo(IccColorProfiles.StoreDirectory) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                SetIccStatus(ex.Message);
            }
        }

        private void PostIcc(Action action)
        {
            if (IsDisposed || Disposing) return;
            try
            {
                if (InvokeRequired) BeginInvoke((MethodInvoker)delegate { if (!IsDisposed && !Disposing) action(); });
                else action();
            }
            catch (InvalidOperationException) { }
        }
    }
}
