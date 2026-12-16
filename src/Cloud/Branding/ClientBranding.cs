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
        internal string ContactText = "";
        internal string NoticeTitle = "";
        internal string NoticeText = "";
        internal string UpdateUrl = "";
        internal string LatestVersion = "";
        internal string ReleaseNotes = "";
        internal string UpdatePackageUrl = "";
        internal string UpdateSha256 = "";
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
                branding.ContactText = ReadString(json, "contactText") ?? "";
                branding.NoticeTitle = ReadString(json, "noticeTitle") ?? "";
                branding.NoticeText = ReadString(json, "noticeText") ?? "";
                branding.UpdateUrl = ReadString(json, "updateUrl") ?? "";
                branding.LatestVersion = ReadString(json, "latestVersion") ?? "";
                branding.ReleaseNotes = ReadString(json, "releaseNotes") ?? "";
                branding.UpdatePackageUrl = ReadString(json, "updatePackageUrl") ?? "";
                branding.UpdateSha256 = ReadString(json, "updateSha256") ?? "";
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
            if (File.Exists(cachePath))
            {
                try
                {
                    string cached = File.ReadAllText(cachePath);
                    // 离线时也要用上次下发的文案，不能退回打包时的旧值
                    ApplyRemote(cached);
                    ClientFeatureGate.LoadJson(cached);
                }
                catch
                {
                }
            }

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
                        ApplyRemote(body);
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

        // 后台下发的文案覆盖打包时写死的值；空值不覆盖，保持打包内容
        private void ApplyRemote(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            string value = ReadString(json, "appName");
            if (!string.IsNullOrWhiteSpace(value)) AppName = value.Trim();
            value = ReadString(json, "productLine");
            if (!string.IsNullOrWhiteSpace(value)) ProductLine = value.Trim();
            value = ReadString(json, "accentColor");
            if (!string.IsNullOrWhiteSpace(value)) AccentColor = value.Trim();
            value = ReadString(json, "aboutText");
            if (!string.IsNullOrWhiteSpace(value)) AboutText = value.Trim();
            value = ReadString(json, "douyinHandle");
            if (!string.IsNullOrWhiteSpace(value)) Douyin = value.Trim();
            value = ReadString(json, "websiteUrl");
            if (!string.IsNullOrWhiteSpace(value)) WebsiteUrl = value.Trim();
            value = ReadString(json, "douyinUrl");
            if (!string.IsNullOrWhiteSpace(value)) DouyinUrl = value.Trim();
            value = ReadString(json, "supportQrUrl");
            if (!string.IsNullOrWhiteSpace(value)) SupportQrUrl = value.Trim();
            value = ReadString(json, "contactText");
            if (!string.IsNullOrWhiteSpace(value)) ContactText = value.Trim();
            value = ReadString(json, "updateUrl");
            if (!string.IsNullOrWhiteSpace(value)) UpdateUrl = value.Trim();
            // 发布更新：后台撤下版本号时客户端也不再提示
            string latest = ReadString(json, "latestVersion");
            LatestVersion = latest == null ? LatestVersion : latest.Trim();
            string notes = ReadString(json, "releaseNotes");
            if (notes != null) ReleaseNotes = notes;
            string package = ReadString(json, "updatePackageUrl");
            UpdatePackageUrl = package == null ? UpdatePackageUrl : package.Trim();
            string packageSha = ReadString(json, "updateSha256");
            UpdateSha256 = packageSha == null ? UpdateSha256 : packageSha.Trim();
            // 公告允许被清空：后台清掉公告后客户端也不该继续显示旧内容
            string notice = ReadString(json, "noticeText");
            if (notice != null) NoticeText = NoticeTextOf(json);
            string title = ReadString(json, "noticeTitle");
            if (title != null) NoticeTitle = title.Trim();
            value = ReadString(json, "clientPageUrl");
            if (!string.IsNullOrWhiteSpace(value) && string.IsNullOrEmpty(UpdateUrl)) UpdateUrl = value.Trim();
        }

        private static string NoticeTextOf(string json)
        {
            string text = ReadString(json, "noticeText");
            return text == null ? "" : text.Trim();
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
