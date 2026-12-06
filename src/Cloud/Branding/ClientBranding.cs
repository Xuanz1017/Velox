using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;

namespace PaviseApp
{
    // 白标客户端启动读取同目录 branding.json；没有就当普通 VELOX
    internal sealed class ClientBranding
    {
        private static ClientBranding current;
        private static readonly object Gate = new object();

        internal string AppName = "VELOX";
        internal string ProductLine = "FRAME GUARD";
        internal string AccentColor = "";
        internal string AboutText = "";
        internal string Douyin = "";
        internal string WebsiteUrl = "";
        internal string DouyinUrl = "";
        internal string SupportQrUrl = "";
        internal string InstanceKey = "";
        internal string ConfigUrl = "";
        internal int Revision;

        internal bool IsCustom
        {
            get { return !string.IsNullOrEmpty(InstanceKey); }
        }

        internal static ClientBranding Current
        {
            get
            {
                lock (Gate)
                {
                    if (current == null) current = Load();
                    return current;
                }
            }
        }

        internal static string FilePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "branding.json"); }
        }

        private static ClientBranding Load()
        {
            ClientBranding branding = new ClientBranding();
            try
            {
                if (!File.Exists(FilePath)) return branding;
                string json = File.ReadAllText(FilePath);
                branding.AppName = Pick(ReadString(json, "appName"), "VELOX");
                branding.ProductLine = Pick(ReadString(json, "productLine"), "FRAME GUARD");
                branding.AccentColor = ReadString(json, "accentColor") ?? "";
                branding.AboutText = ReadString(json, "aboutText") ?? "";
                branding.Douyin = ReadString(json, "douyinHandle") ?? "";
                branding.WebsiteUrl = ReadString(json, "websiteUrl") ?? "";
                branding.DouyinUrl = ReadString(json, "douyinUrl") ?? "";
                branding.SupportQrUrl = ReadString(json, "supportQrUrl") ?? "";
                branding.InstanceKey = ReadString(json, "instanceKey") ?? "";
                branding.ConfigUrl = ReadString(json, "configUrl") ?? "";
                branding.Revision = ReadInt(json, "revision");
            }
            catch
            {
                // 品牌文件坏了不能拖垮启动，退回默认
            }
            return branding;
        }

        // 阻塞最多 2 秒拉一次远端配置，失败用上次缓存，绝不阻塞主界面
        internal void SyncFeatureConfig()
        {
            if (string.IsNullOrEmpty(ConfigUrl) || string.IsNullOrEmpty(InstanceKey)) return;
            string cachePath = ClientFeatureGate.CachePath(InstanceKey);
            if (File.Exists(cachePath)) ClientFeatureGate.LoadCache(cachePath);

            try
            {
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(ConfigUrl);
                request.Timeout = 2000;
                request.ReadWriteTimeout = 2000;
                request.Method = "GET";
                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                using (StreamReader reader = new StreamReader(response.GetResponseStream()))
                {
                    string body = reader.ReadToEnd();
                    if (body.Length > 0 && body.IndexOf("\"features\"", StringComparison.Ordinal) >= 0)
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(cachePath));
                        File.WriteAllText(cachePath, body);
                        ClientFeatureGate.LoadJson(body);
                    }
                }
            }
            catch
            {
                // 离线：沿用缓存或全部默认
            }
        }

        private static string Pick(string value, string fallback)
        {
            return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        }

        internal static string ReadString(string json, string name)
        {
            Match match = Regex.Match(json, "\"" + name + "\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"");
            if (!match.Success) return null;
            try { return Regex.Unescape(match.Groups[1].Value); }
            catch { return match.Groups[1].Value; }
        }

        private static int ReadInt(string json, string name)
        {
            Match match = Regex.Match(json, "\"" + name + "\"\\s*:\\s*(\\d+)");
            int value;
            return match.Success && int.TryParse(match.Groups[1].Value, out value) ? value : 0;
        }
    }

    // 功能开关：以后台下发为准，缺省按客户端默认
    internal static class ClientFeatureGate
    {
        private static readonly object Sync = new object();
        private static readonly Dictionary<string, bool> Overrides = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private static bool loaded;

        internal static string CachePath(string instanceKey)
        {
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VeloxAuto");
            return Path.Combine(root, "cloud-" + instanceKey + ".json");
        }

        internal static void LoadCache(string path)
        {
            try
            {
                if (File.Exists(path)) LoadJson(File.ReadAllText(path));
            }
            catch
            {
            }
        }

        internal static void LoadJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            MatchCollection matches = Regex.Matches(json,
                "\"key\"\\s*:\\s*\"([^\"]+)\"[^}]*?\"enabled\"\\s*:\\s*(true|false)",
                RegexOptions.Singleline | RegexOptions.IgnoreCase);
            lock (Sync)
            {
                Overrides.Clear();
                foreach (Match match in matches)
                {
                    Overrides[match.Groups[1].Value.Trim()] = string.Equals(match.Groups[2].Value, "true", StringComparison.OrdinalIgnoreCase);
                }
                loaded = true;
            }
        }

        internal static bool IsEnabled(string featureKey, bool fallback = true)
        {
            if (string.IsNullOrEmpty(featureKey)) return true;
            lock (Sync)
            {
                bool value;
                if (loaded && Overrides.TryGetValue(featureKey, out value)) return value;
            }
            return fallback;
        }

        // 页面与功能键的映射，后台按这个关
        internal static string FeatureFor(PageId page)
        {
            switch (page)
            {
                case PageId.Overview: return "overview";
                case PageId.Library: return "gameLibrary";
                case PageId.Whitelist: return "processRules";
                case PageId.Policy: return "environment";
                case PageId.Audit: return "diagnostics";
                case PageId.Icc: return "icc";
                case PageId.Download: return "download";
                case PageId.Settings: return "settings";
                default: return "";
            }
        }
    }
}
