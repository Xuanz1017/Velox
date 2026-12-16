namespace PaviseApp
{
    internal static class App
    {
        public const string DisplayName = "VELOX AUTO";

        public const string Version = "0.0.0.2";

        public const string Author = "Velox";

        public const string AuthorEmail = "";

        // 当前维护者：新增功能与品牌信息由该署名承接，原作者署名保留在 NOTICE / AssemblyInfo
        public const string Maintainer = "Xx";

        // QQ 群模块保留，群号待配置；留空时界面显示“暂未开放”，不会复制或跳转
        public const string QqGroup = "";

        public const string QqGroup2 = "";

        public const string QqGroup3 = "";

        public const string QqGroup4 = "";

        public const string QqGroup5 = "";

        // 抖音号与主页链接绑定：链接优先用于跳转，只填号时回退到抖音站内搜索
        public const string Douyin = "x_0999914";

        public const string DouyinUrl = "https://www.douyin.com/user/MS4wLjABAAAAdljo2agfXcajeB8m2Wj01rVj1OJY9JnbFs1nSXSCPS4Dv-dpyOQ4lomN8R03UE1k";

        // 应用下载入口
        public const string DownloadUrl = "https://github.com/Xuanz1017/Velox/releases/latest";

        // 自有开源仓库；待配置，留空时关于页显示“待配置”且不可点击
        public const string GitHubUrl = "https://github.com/Xuanz1017/Velox";

        // 备用网盘下载地址；待配置
        public const string DownloadQuarkUrl = "";

        public static string DouyinProfileUrl
        {
            get
            {
                if (!string.IsNullOrEmpty(DouyinUrl))
                {
                    return DouyinUrl;
                }
                return string.IsNullOrEmpty(Douyin) ? "" : "https://www.douyin.com/search/" + System.Uri.EscapeDataString(Douyin) + "?type=user";
            }
        }

        public static string DownloadTarget
        {
            get
            {
                return string.IsNullOrEmpty(DownloadUrl) ? WebsiteUrl : DownloadUrl;
            }
        }

        public const string WebsiteUrl = "https://github.com/Xuanz1017/Velox";

        public const string WebsiteFallbackUrl = "";

        public const string VersionFeedUrl = "https://raw.githubusercontent.com/Xuanz1017/Velox/main/version.json";

        public const string VersionFeedFallbackUrl = "https://github.com/Xuanz1017/Velox/releases/latest/download/version.json";

        public const string RepoName = "Xuanz1017/Velox";

        public const string RepoUrl = "https://github.com/Xuanz1017/Velox";

        public const string ManualUpdateQuarkUrl = "";

        public const string ManualUpdateGithubUrl = "https://github.com/Xuanz1017/Velox/releases/latest";

        public static string ChangelogUrl
        {
            get
            {
                return "https://velox1.cn/" + (Lang.IsChineseUi(Lang.Cur) ? "" : "en/") + "changelog/#latest";
            }
        }

        public static string VersionTag
        {
            get
            {
                return "v" + Version;
            }
        }
    }
}
