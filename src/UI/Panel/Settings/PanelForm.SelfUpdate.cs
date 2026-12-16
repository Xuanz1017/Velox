using System;
using System.Threading;
using System.Windows.Forms;

namespace PaviseApp
{
    internal partial class PanelForm
    {
        internal Action<UpdateDialog, string, SelfUpdatePackage> InstallSelfUpdate;

        internal string SelfUpdateAdmissionReason()
        {
            if (IsDisposed || Disposing || runtimeShutdownBusy || Volatile.Read(ref wipeBusy) != 0)
                return PerformancePolicy.Text("软件正在退出或维护，请完成后重新更新。", "The app is shutting down or under maintenance. Retry when it finishes.");
            if (gameMode != null && gameMode.IsActive)
                return PerformancePolicy.Text("请先退出游戏，再更新 Velox，避免中断本局守护。", "Leave the game before updating Velox to avoid interrupting the current guard session.");
            if (gameMode != null && gameMode.ProfileStoreSaveFailed)
                return PerformancePolicy.Text("游戏库保存未完成，请先处理保存问题；不会通过更新重置用户数据。", "The game library could not be saved. Resolve that issue first; updating will not reset user data.");
            if (Volatile.Read(ref auditBusy) != 0 || ShaderCleanupBusy || familyChangeBusy || rebarChangeBusy || lowLatencyChangeBusy || fullscreenOptimizationsChangeBusy || cfgChangeBusy
                || PrivacyControl.Busy || PerformanceTuning.EnvironmentBundleBusy())
                return PerformancePolicy.Text("检测、配置或维护操作仍在进行，请完成后重新更新。", "An inspection, configuration or maintenance operation is still running. Retry when it finishes.");
            return null;
        }

        private void OpenSoftwareUpdate()
        {
            if (SelfUpdateGate.IsBusy) { UpdateDialog.ActivateCurrent(); return; }
            if (UpdateDialog.IsOpen) { UpdateDialog.ActivateCurrent(); return; }
            // 白标版：官方安装包会替换掉定制品牌，更新走服务商的下载页
            if (ClientBranding.Current.IsCustom && !string.IsNullOrEmpty(ClientBranding.Current.InstanceKey))
            {
                OpenBrandUpdatePage();
                return;
            }
            string reason = SelfUpdateAdmissionReason();
            if (reason != null) { PaviseDialog.Warn(this, "VELOX", reason); return; }
            CancelAutoHide();
            CancelOutro();
            UpdateDialog.ShowFor(this, latestUpdate, InstallSelfUpdate);
        }

        internal void OpenBrandUpdatePage()
        {
            string brand = ClientBranding.Current.AppName;
            string target = ClientBranding.Current.UpdateUrl;
            if (string.IsNullOrEmpty(target)) target = ClientBranding.Current.WebsiteUrl;
            if (string.IsNullOrEmpty(target))
            {
                PaviseDialog.Info(this, brand, PerformancePolicy.Text(
                    "本客户端由服务商发布，更新请联系服务商获取新版本。",
                    "This client is published by your provider. Contact them for a new build."));
                return;
            }
            bool go = PaviseDialog.Confirm(this, brand + " · " + PerformancePolicy.Text("更新", "Update"),
                PerformancePolicy.Text("将在浏览器中打开服务商提供的下载页，下载后覆盖当前程序即可，配置与游戏库会保留。",
                    "The provider's download page will open in your browser. Installing over the current build keeps your settings."),
                DlgKind.Info);
            if (go) OpenExternal(target);
        }

        // 新版本弹窗里的「前往更新」：不再二次确认，直接打开下载页
        internal bool OpenBrandUpdateUrl()
        {
            string target = ClientBranding.Current.UpdateUrl;
            if (string.IsNullOrEmpty(target)) target = ClientBranding.Current.WebsiteUrl;
            if (string.IsNullOrEmpty(target)) return false;
            OpenExternal(target);
            return true;
        }

        // 强制更新 主界面直接锁定 只保留更新窗口
        internal void EnforceMandatoryUpdate(SelfUpdatePackage package)
        {
            if (IsDisposed || Disposing || UpdateDialog.IsOpen || SelfUpdateGate.IsBusy) return;
            if (!SelfUpdateManifest.RequiresUpdate(package, App.Version)) return;
            CancelAutoHide();
            CancelOutro();
            Enabled = false;
            ShowPanel();
            UpdateResult forced = new UpdateResult { Ok = true, Latest = package.Version, Newer = true };
            UpdateDialog.ShowFor(this, forced, InstallSelfUpdate, true);
        }
    }
}
