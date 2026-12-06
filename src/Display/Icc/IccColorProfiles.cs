using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace PaviseApp
{
    internal sealed class IccProfileEntry
    {
        internal string Name;
        internal string Path;
    }

    // ICC 滤镜：把第三方 icc/icm 关联到显示器并即时生效 支持一键还原系统默认
    internal static class IccColorProfiles
    {
        internal const string AutoApplySetting = "IccAutoApplyV1";
        internal const string SelectedSetting = "IccSelectedProfileV1";
        internal const string BoundProcessSetting = "IccBoundProcessV1";
        internal const string BoundProfileSetting = "IccBoundProfileV1";
        private const int ScopeCurrentUser = 1;
        private const string IndexFile = "index.txt";
        private static readonly object BindingSync = new object();
        private static System.Threading.Timer bindingTimer;
        private static int bindingApplied;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DISPLAY_DEVICE
        {
            internal int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            internal string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            internal string DeviceString;
            internal int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            internal string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            internal string DeviceKey;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplayDevices(string device, uint index, ref DISPLAY_DEVICE info, uint flags);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr window);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr window, IntPtr dc);

        // 安装接口只有 ANSI 版 所以落库文件名统一用 ASCII
        [DllImport("mscms.dll", EntryPoint = "InstallColorProfile", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern bool InstallColorProfile(string machine, string path);

        [DllImport("mscms.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool WcsAssociateColorProfileWithDevice(int scope, string profile, string device);

        [DllImport("mscms.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool WcsDisassociateColorProfileFromDevice(int scope, string profile, string device);

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetICMProfile(IntPtr dc, string fileName);

        internal static string StoreDirectory
        {
            get
            {
                string root = string.IsNullOrEmpty(Paths.Data)
                    ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VeloxAuto")
                    : Paths.Data;
                return Path.Combine(root, "icc");
            }
        }

        internal static string SelectedProfile
        {
            get { return Settings.LoadStr(SelectedSetting, ""); }
            set { Settings.SaveStr(SelectedSetting, value ?? ""); }
        }

        internal static bool AutoApply
        {
            get { return Settings.Load(AutoApplySetting, false); }
            set { Settings.Save(AutoApplySetting, value); }
        }

        // 绑定进程名（不含扩展名）空值表示全局生效
        internal static string BoundProcess
        {
            get { return Settings.LoadStr(BoundProcessSetting, ""); }
            set { Settings.SaveStr(BoundProcessSetting, value ?? ""); }
        }

        internal static string BoundProfile
        {
            get { return Settings.LoadStr(BoundProfileSetting, ""); }
            set { Settings.SaveStr(BoundProfileSetting, value ?? ""); }
        }

        // 绑定的游戏显示名 便于界面展示
        internal static string BoundName
        {
            get { return Settings.LoadStr("IccBoundNameV1", ""); }
            set { Settings.SaveStr("IccBoundNameV1", value ?? ""); }
        }

        internal static bool BindingConfigured
        {
            get { return !string.IsNullOrEmpty(BoundProcess) && !string.IsNullOrEmpty(BoundProfile); }
        }

        internal static string BindingSummary
        {
            get
            {
                if (string.IsNullOrEmpty(BoundProcess)) return PerformancePolicy.Text("不指定（全局生效）", "Global (no binding)");
                string name = BoundName;
                if (!string.IsNullOrEmpty(name)) return name;
                return BoundProcess.Replace(";", " / ") + ".exe";
            }
        }

        // 绑定监视：目标进程运行时套用配置 退出后自动还原
        internal static void EnsureBindingWatch()
        {
            lock (BindingSync)
            {
                if (bindingTimer != null) return;
                bindingTimer = new System.Threading.Timer(delegate { BindingTick(); }, null, 4000, 2000);
            }
        }

        private static bool IsProcessRunning(string processName)
        {
            System.Diagnostics.Process[] items = null;
            try
            {
                items = System.Diagnostics.Process.GetProcessesByName(processName);
                return items != null && items.Length > 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (items != null)
                {
                    foreach (System.Diagnostics.Process item in items)
                    {
                        try { item.Dispose(); } catch { }
                    }
                }
            }
        }

        internal static string DisplayNameFor(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            try
            {
                foreach (IccProfileEntry entry in List())
                {
                    if (string.Equals(entry.Path, path, StringComparison.OrdinalIgnoreCase)) return entry.Name;
                }
            }
            catch
            {
            }
            return Path.GetFileNameWithoutExtension(path);
        }

        internal static bool IsAnyRunning(string joinedNames)
        {
            if (string.IsNullOrEmpty(joinedNames)) return false;
            foreach (string raw in joinedNames.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string name = raw.Trim();
                if (name.Length == 0) continue;
                if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
                if (IsProcessRunning(name)) return true;
            }
            return false;
        }

        private static void BindingTick()
        {
            try
            {
                if (!BindingConfigured)
                {
                    bindingApplied = 0;
                    return;
                }
                string processName = BoundProcess;
                string profile = BoundProfile;
                bool running = IsAnyRunning(processName);
                if (running && bindingApplied == 0 && File.Exists(profile))
                {
                    string error;
                    if (Apply(new IccProfileEntry { Name = Path.GetFileNameWithoutExtension(profile), Path = profile }, out error)) bindingApplied = 1;
                    return;
                }
                if (!running && bindingApplied == 1)
                {
                    string error;
                    Restore(true, out error);
                    bindingApplied = 0;
                }
            }
            catch
            {
            }
        }

        internal static string SystemDefaultProfile
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "spool", "drivers", "color", "sRGB Color Space Profile.icm");
            }
        }

        private static Dictionary<string, string> ReadIndex()
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string file = Path.Combine(StoreDirectory, IndexFile);
                if (!File.Exists(file)) return map;
                foreach (string line in File.ReadAllLines(file, Encoding.UTF8))
                {
                    int split = line.IndexOf('\t');
                    if (split <= 0 || split >= line.Length - 1) continue;
                    string name = line.Substring(0, split);
                    string fileName = line.Substring(split + 1);
                    if (!map.ContainsKey(fileName)) map.Add(fileName, name);
                }
            }
            catch
            {
            }
            return map;
        }

        private static void WriteIndex(Dictionary<string, string> map)
        {
            try
            {
                List<string> lines = new List<string>();
                foreach (KeyValuePair<string, string> pair in map) lines.Add(pair.Value + "\t" + pair.Key);
                Directory.CreateDirectory(StoreDirectory);
                File.WriteAllLines(Path.Combine(StoreDirectory, IndexFile), lines.ToArray(), new UTF8Encoding(false));
            }
            catch
            {
            }
        }

        internal static List<IccProfileEntry> List()
        {
            List<IccProfileEntry> entries = new List<IccProfileEntry>();
            try
            {
                string directory = StoreDirectory;
                if (!Directory.Exists(directory)) return entries;
                Dictionary<string, string> names = ReadIndex();
                foreach (string file in Directory.GetFiles(directory))
                {
                    string extension = Path.GetExtension(file);
                    if (!string.Equals(extension, ".icc", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(extension, ".icm", StringComparison.OrdinalIgnoreCase)) continue;
                    string fileName = Path.GetFileName(file);
                    string display;
                    if (!names.TryGetValue(fileName, out display) || string.IsNullOrEmpty(display))
                        display = Path.GetFileNameWithoutExtension(file);
                    entries.Add(new IccProfileEntry { Name = display, Path = file });
                }
            }
            catch
            {
            }
            entries.Sort(delegate(IccProfileEntry a, IccProfileEntry b) { return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); });
            return entries;
        }

        // 导入目录下所有 icc/icm 以 ASCII 文件名复制进本地库 显示名保留原样
        internal static int Import(string sourceDirectory, out string error)
        {
            error = null;
            int added = 0;
            try
            {
                if (!Directory.Exists(sourceDirectory)) { error = PerformancePolicy.Text("目录不存在。", "The folder does not exist."); return 0; }
                Directory.CreateDirectory(StoreDirectory);
                Dictionary<string, string> names = ReadIndex();
                foreach (string file in Directory.GetFiles(sourceDirectory))
                {
                    string extension = Path.GetExtension(file);
                    if (!string.Equals(extension, ".icc", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(extension, ".icm", StringComparison.OrdinalIgnoreCase)) continue;
                    string display = Path.GetFileNameWithoutExtension(file).Trim();
                    if (display.Length == 0) display = "profile";
                    string targetName = "p_" + Hash(display + "|" + new FileInfo(file).Length).Substring(0, 10) + extension.ToLowerInvariant();
                    string target = Path.Combine(StoreDirectory, targetName);
                    if (File.Exists(target)) continue;
                    File.Copy(file, target, false);
                    names[targetName] = display;
                    added++;
                }
                WriteIndex(names);
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
            return added;
        }

        internal static string Hash(string value)
        {
            using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(value ?? ""));
                StringBuilder builder = new StringBuilder();
                for (int i = 0; i < 8; i++) builder.Append(bytes[i].ToString("x2"));
                return builder.ToString();
            }
        }

        internal static string DisplaySummary()
        {
            List<string> names = ActiveDisplays();
            if (names.Count == 0) return PerformancePolicy.Text("未检测到显示器", "No display detected");
            List<string> labels = new List<string>();
            foreach (string device in names)
            {
                string friendly = FriendlyName(device);
                labels.Add(string.IsNullOrEmpty(friendly) ? device : friendly);
            }
            return string.Join(" / ", labels.ToArray());
        }

        internal static List<string> ActiveDisplays()
        {
            List<string> result = new List<string>();
            for (uint index = 0; index < 8; index++)
            {
                DISPLAY_DEVICE device = new DISPLAY_DEVICE();
                device.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
                if (!EnumDisplayDevices(null, index, ref device, 0)) break;
                if ((device.StateFlags & 0x1) == 0) continue;
                if (string.IsNullOrEmpty(device.DeviceName)) continue;
                result.Add(device.DeviceName);
            }
            return result;
        }

        private static string FriendlyName(string deviceName)
        {
            DISPLAY_DEVICE device = new DISPLAY_DEVICE();
            device.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
            if (!EnumDisplayDevices(deviceName, 0, ref device, 0)) return "";
            return device.DeviceString;
        }

        private static string ShortDevice(string deviceName)
        {
            return deviceName == null ? "" : deviceName.Replace("\\\\.\\", "");
        }

        internal static bool Apply(IccProfileEntry entry, out string error)
        {
            error = null;
            if (entry == null || !File.Exists(entry.Path))
            {
                error = PerformancePolicy.Text("ICC 文件不存在，请重新导入。", "The ICC file is missing; import it again.");
                return false;
            }
            List<string> displays = ActiveDisplays();
            if (displays.Count == 0)
            {
                error = PerformancePolicy.Text("未检测到活动显示器。", "No active display detected.");
                return false;
            }
            bool installed = InstallColorProfile(null, entry.Path);
            bool associated = false;
            foreach (string display in displays)
            {
                if (WcsAssociateColorProfileWithDevice(ScopeCurrentUser, entry.Path, ShortDevice(display))) associated = true;
            }
            bool session = SetIcmOnScreen(entry.Path);
            if (!associated && !session)
            {
                error = PerformancePolicy.Text("应用失败，请确认显示器已连接。", "Apply failed. Make sure the display is connected.")
                    + (installed ? "" : " (install)");
                return false;
            }
            SelectedProfile = entry.Path;
            return true;
        }

        private static bool SetIcmOnScreen(string profilePath)
        {
            IntPtr dc = GetDC(IntPtr.Zero);
            if (dc == IntPtr.Zero) return false;
            try { return SetICMProfile(dc, profilePath); }
            catch { return false; }
            finally { ReleaseDC(IntPtr.Zero, dc); }
        }

        internal static bool Restore(out string error)
        {
            return Restore(false, out error);
        }

        internal static bool Restore(bool keepSelection, out string error)
        {
            error = null;
            List<string> displays = ActiveDisplays();
            string selected = SelectedProfile;
            bool detached = false;
            if (!string.IsNullOrEmpty(selected) && File.Exists(selected))
            {
                foreach (string display in displays)
                {
                    if (WcsDisassociateColorProfileFromDevice(ScopeCurrentUser, selected, ShortDevice(display))) detached = true;
                }
            }
            string fallback = SystemDefaultProfile;
            bool session = File.Exists(fallback) && SetIcmOnScreen(fallback);
            if (!keepSelection) SelectedProfile = "";
            if (!detached && !session)
            {
                error = PerformancePolicy.Text("还原失败，系统默认色彩配置不可用。", "Reset failed; the Windows default color profile is unavailable.");
                return false;
            }
            return true;
        }

        internal static void ApplyOnStartup()
        {
            try
            {
                // 绑定进程模式交给监视线程 启动时不做全局套用
                if (BindingConfigured) { EnsureBindingWatch(); return; }
                if (!AutoApply) return;
                string selected = SelectedProfile;
                if (string.IsNullOrEmpty(selected) || !File.Exists(selected)) return;
                string error;
                Apply(new IccProfileEntry { Name = Path.GetFileNameWithoutExtension(selected), Path = selected }, out error);
            }
            catch
            {
            }
        }
    }
}
