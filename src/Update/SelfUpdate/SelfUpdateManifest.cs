using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace PaviseApp
{
    internal sealed class SelfUpdatePackage
    {
        internal string Version, Sha256, ManifestText, MinVersion;
        internal long Size;
        internal string[] DownloadUrls;
    }

    internal sealed class SelfUpdateProgress
    {
        internal string Stage;
        internal long Received, Total;
    }

    // 签名精确覆盖解码后的原始内容字节 不能规范化 JSON 格式
    internal static class SelfUpdateManifest
    {
        internal const int UpdaterProtocol = 1;
        internal const int MaxManifestBytes = 65536;
        internal const long MaxExecutableBytes = 134217728;
        internal const string OfficialHost = "github.com";
        internal const string FallbackHost = "raw.githubusercontent.com";
        internal const string ReleaseRepository = "Xuanz1017/Velox";
        internal const string TrustedPublicKeyXml = "<RSAKeyValue><Modulus>wbT+ok/b9ZPVFh7yIA0kFbLo4h6hgljCVmXLWaxdqWe34LWwmKi9mxh/axvqH5Dr2vTFR4NsyyBkPVlUZTeiAJKBl4aPDlw8/mv61OnPQmc99+mNGK2prq2B5qStmFp0O7GwTmMJ3/NIb+NNy9Bjt0lyIzPr20Toz3zfTYf2AnLe+xLXmQipC80edDEJmiDP02bPaMG58kaFRySkiQRZEKsNcdMVbmRDQkyTCFqyVdK6PtEPhFYLoiSSS4kmdxuFBE5nF2gi/iQh5G9H9vU+O1nTLnEcSwzIF/Yv3oKjIkKSE5T4kB6A15MeI94Ko3zWf4stZStCcwcEitMoQwd9FjCwS+O/aY84ed1cEAOyoQ65TNLfvCnSl2AxTNWAx7kTWAKh3HqtsG+YuOyo74kSCTAkh3JRgbWCLZGDN2GXPJN3DJNoeUh4W7c1b3/A/j6QKX+nSl5b4WpO75ocyc0Wb8/06/QD1RMSZVdBA9RD6Sgz0qvXL5k2B9Qj5KLv/jGR</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";

#if PAVISE_SELFTEST
        // 隔离测试使用临时签名密钥 发布构建不包含此钩子
        internal static string FixturePublicKeyXml;
#endif

        internal static SelfUpdatePackage ParseAndVerify(string manifestText)
        {
#if PAVISE_SELFTEST
            if (FixturePublicKeyXml != null) return ParseAndVerify(manifestText, FixturePublicKeyXml, DateTime.UtcNow);
#endif
            return ParseAndVerify(manifestText, TrustedPublicKeyXml, DateTime.UtcNow);
        }

        // 事务受理时已验过有效期 安装和启动确认只验签名和内容 免得清单在中途过期把装好的更新卡住
        internal static SelfUpdatePackage ParseAndVerifyAccepted(string manifestText)
        {
#if PAVISE_SELFTEST
            if (FixturePublicKeyXml != null) return ParseAndVerify(manifestText, FixturePublicKeyXml, DateTime.MinValue);
#endif
            return ParseAndVerify(manifestText, TrustedPublicKeyXml, DateTime.MinValue);
        }

#if PAVISE_SELFTEST
        internal
#else
        private
#endif
        static SelfUpdatePackage ParseAndVerify(string manifestText, string publicKey, DateTime utcNow)
        {
            if (string.IsNullOrEmpty(manifestText) || Encoding.UTF8.GetByteCount(manifestText) > MaxManifestBytes)
                throw Invalid(Lang.Text("更新清单为空或超过大小限制。", "The update manifest is empty or exceeds the size limit."));
            Dictionary<string, object> envelope = JsonObject(manifestText);
            RequireFields(envelope, new string[] { "payload", "signature" });
            byte[] payload = Base64(Text(envelope, "payload"), Lang.Text("更新清单载荷编码无效。", "The update manifest payload encoding is invalid."));
            byte[] signature = Base64(Text(envelope, "signature"), Lang.Text("更新清单签名编码无效。", "The update manifest signature encoding is invalid."));
            if (payload.Length == 0 || payload.Length > MaxManifestBytes / 2 || signature.Length != 384)
                throw Invalid(Lang.Text("更新清单载荷或签名长度无效。", "The update manifest payload or signature length is invalid."));
            try
            {
                using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider())
                {
                    rsa.PersistKeyInCsp = false;
                    rsa.FromXmlString(publicKey);
                    if (rsa.KeySize != 3072 || !rsa.VerifyData(payload, CryptoConfig.MapNameToOID("SHA256"), signature))
                        throw Invalid(Lang.Text("更新清单签名校验失败，请使用官方备用下载。", "Update manifest signature verification failed. Use the official backup download."));
                }
            }
            catch (CryptographicException) { throw Invalid(Lang.Text("更新清单签名校验失败，请使用官方备用下载。", "Update manifest signature verification failed. Use the official backup download.")); }
            string payloadText;
            try { payloadText = new UTF8Encoding(false, true).GetString(payload); }
            catch (DecoderFallbackException) { throw Invalid(Lang.Text("更新清单不是有效的 UTF-8。", "The update manifest is not valid UTF-8.")); }
            Dictionary<string, object> values = JsonObject(payloadText);
            string[] baseFields = new string[] { "schema", "version", "size", "sha256", "minUpdater", "expiresUtc", "urls" };
            foreach (string field in baseFields) if (!values.ContainsKey(field)) throw Invalid(Lang.Text("更新清单缺少字段：", "The update manifest is missing a field: ") + field);
            long schema = Number(values, "schema");
            if (schema != 1 && schema != 2) throw Invalid(Lang.Text("不支持此更新清单格式。", "This update manifest format is not supported."));
            string minVersion = "";
            if (schema == 1)
            {
                RequireFields(values, baseFields);
            }
            else
            {
                // schema 2 增加 minVersion 低于该版本的客户端必须更新后才能继续使用
                RequireFields(values, new string[] { "schema", "version", "size", "sha256", "minUpdater", "expiresUtc", "urls", "minVersion" });
                minVersion = Text(values, "minVersion");
                if (!IsCanonicalVersion(minVersion)) throw Invalid(Lang.Text("更新最低版本号无效。", "The minimum supported version is invalid."));
            }
            long minUpdater = Number(values, "minUpdater");
            if (minUpdater < 1 || minUpdater > UpdaterProtocol) throw Invalid(Lang.Text("当前更新器无法安装此版本，请使用官方备用下载。", "This updater cannot install this version. Use the official backup download."));
            string version = Text(values, "version");
            if (!IsCanonicalVersion(version)) throw Invalid(Lang.Text("更新版本号无效。", "The update version number is invalid."));
            long size = Number(values, "size");
            if (size < 1 || size > MaxExecutableBytes) throw Invalid(Lang.Text("更新程序大小无效或超过限制。", "The update file size is invalid or exceeds the limit."));
            string hash = Text(values, "sha256");
            if (!IsHash(hash)) throw Invalid(Lang.Text("更新程序校验值无效。", "The update checksum is invalid."));
            DateTime expires;
            if (!DateTime.TryParseExact(Text(values, "expiresUtc"), "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out expires) || expires <= utcNow.ToUniversalTime())
                throw Invalid(Lang.Text("更新清单已过期或有效期无效，请稍后重试或使用官方备用下载。", "The update manifest has expired or its validity period is invalid. Try again later or use the official backup download."));
            List<object> entries = values["urls"] as List<object>;
            if (entries == null || entries.Count < 1 || entries.Count > 6) throw Invalid(Lang.Text("更新下载地址数量无效。", "The number of update download URLs is invalid."));
            List<string> urls = new List<string>();
            foreach (object entry in entries)
            {
                string url = entry as string;
                if (!IsAllowedPackageUrl(url, version) || urls.Contains(url)) throw Invalid(Lang.Text("更新下载地址无效或不受信任。", "An update download URL is invalid or untrusted."));
                urls.Add(url);
            }
            return new SelfUpdatePackage { Version = version, Size = size, Sha256 = hash, DownloadUrls = urls.ToArray(), ManifestText = manifestText, MinVersion = minVersion };
        }

        // 当前版本低于清单声明的最低支持版本时必须更新
        internal static bool RequiresUpdate(SelfUpdatePackage package, string currentVersion)
        {
            if (package == null || string.IsNullOrEmpty(package.MinVersion) || !IsCanonicalVersion(currentVersion)) return false;
            return new Version(currentVersion).CompareTo(new Version(package.MinVersion)) < 0;
        }

        internal static bool IsCanonicalVersion(string value)
        {
            Version version;
            return value != null && System.Version.TryParse(value, out version) && version.Revision >= 0 && version.ToString(4) == value;
        }

        private static bool IsHash(string value)
        {
            if (value == null || value.Length != 64) return false;
            foreach (char c in value) if (!(c >= '0' && c <= '9') && !(c >= 'a' && c <= 'f')) return false;
            return true;
        }

        internal static bool IsHttpsUrl(string value, out Uri uri)
        {
            uri = null;
            if (value == null || value != value.Trim()) return false;
            foreach (char c in value) if (char.IsControl(c) || c == ' ') return false;
            return value.Length <= 4096 && Uri.TryCreate(value, UriKind.Absolute, out uri)
                && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo)
                && string.IsNullOrEmpty(uri.Fragment) && !uri.Host.EndsWith(".", StringComparison.Ordinal);
        }

        internal static bool IsAllowedPackageUrl(string value, string version)
        {
            Uri uri;
            if (!IsCanonicalVersion(version) || !IsHttpsUrl(value, out uri) || !string.IsNullOrEmpty(uri.Query)) return false;
            if (uri.Host == OfficialHost || uri.Host == FallbackHost)
                return uri.AbsolutePath == "/updates/" + version + "/Velox.exe";
            return uri.Host == "github.com" && uri.AbsolutePath == "/" + ReleaseRepository + "/releases/download/v" + version + "/Velox.exe";
        }

        internal static bool IsAllowedRedirect(Uri initial, Uri next)
        {
            Uri checkedUri;
            if (initial == null || next == null || !IsHttpsUrl(next.AbsoluteUri, out checkedUri)) return false;
            if (initial.Host == OfficialHost || initial.Host == FallbackHost)
                return (next.Host == OfficialHost || next.Host == FallbackHost) && next.AbsolutePath == initial.AbsolutePath && string.IsNullOrEmpty(next.Query);
            if (initial.Host != "github.com") return false;
            if (next.Host == "github.com") return next.AbsolutePath == initial.AbsolutePath && string.IsNullOrEmpty(next.Query);
            // 仅允许 GitHub 文档列明的发布资产域名 不放宽到整个 githubusercontent.com 通配域
            // 参考 https://docs.github.com/en/actions/reference/runners/github-hosted-runners#communication-requirements-for-github-hosted-runners

            return next.Host == "release-assets.githubusercontent.com" || next.Host == "objects.githubusercontent.com"
                || next.Host == "github-releases.githubusercontent.com";
        }

        private static InvalidDataException Invalid(string message) { return new InvalidDataException(message); }
        private static byte[] Base64(string value, string message)
        {
            try
            {
                byte[] bytes = Convert.FromBase64String(value);
                if (Convert.ToBase64String(bytes) != value) throw Invalid(message);
                return bytes;
            }
            catch (FormatException) { throw Invalid(message); }
        }
        private static Dictionary<string, object> JsonObject(string text)
        {
            Dictionary<string, object> result = new JsonReader(text).Read() as Dictionary<string, object>;
            if (result == null) throw Invalid(Lang.Text("更新清单必须为 JSON 对象。", "The update manifest must be a JSON object."));
            return result;
        }
        private static void RequireFields(Dictionary<string, object> values, string[] fields)
        {
            if (values.Count != fields.Length) throw Invalid(Lang.Text("更新清单字段无效或重复。", "The update manifest fields are invalid or duplicated."));
            foreach (string field in fields) if (!values.ContainsKey(field)) throw Invalid(Lang.Text("更新清单缺少字段：", "The update manifest is missing a field: ") + field);
        }
        private static string Text(Dictionary<string, object> values, string field)
        {
            string value = values[field] as string;
            if (value == null) throw Invalid(Lang.Text("更新清单字段类型无效：", "Invalid update manifest field type: ") + field);
            return value;
        }
        private static long Number(Dictionary<string, object> values, string field)
        {
            object value = values[field];
            if (!(value is long)) throw Invalid(Lang.Text("更新清单字段类型无效：", "Invalid update manifest field type: ") + field);
            return (long)value;
        }

        // 使用小型严格 JSON 读取器 不依赖外部序列化库 拒绝重复键和尾随数据
        private sealed class JsonReader
        {
            private readonly string text;
            private int position;
            internal JsonReader(string value) { text = value; }
            internal object Read()
            {
                object value = Value(0); White();
                if (position != text.Length) throw Invalid(Lang.Text("更新清单含多余内容。", "The update manifest has trailing content."));
                return value;
            }
            private object Value(int depth)
            {
                White();
                if (depth > 4 || position >= text.Length) throw Invalid(Lang.Text("更新清单 JSON 无效。", "The update manifest JSON is invalid."));
                char c = text[position];
                if (c == '"') return String();
                if (c == '{')
                {
                    position++; White();
                    Dictionary<string, object> result = new Dictionary<string, object>(StringComparer.Ordinal);
                    if (Take('}')) return result;
                    do
                    {
                        White(); string key = String(); White(); Need(':');
                        if (result.ContainsKey(key)) throw Invalid(Lang.Text("更新清单含重复字段。", "The update manifest has duplicate fields."));
                        result.Add(key, Value(depth + 1)); White();
                        if (Take('}')) return result;
                        Need(',');
                    } while (true);
                }
                if (c == '[')
                {
                    position++; White(); List<object> result = new List<object>();
                    if (Take(']')) return result;
                    do
                    {
                        if (result.Count >= 32) throw Invalid(Lang.Text("更新清单数组过大。", "An update manifest array is too large."));
                        result.Add(Value(depth + 1)); White();
                        if (Take(']')) return result;
                        Need(',');
                    } while (true);
                }
                int start = position;
                if (c == '-') position++;
                if (position >= text.Length || text[position] < '0' || text[position] > '9') throw Invalid(Lang.Text("更新清单 JSON 值无效。", "An update manifest JSON value is invalid."));
                if (text[position] == '0') position++;
                else while (position < text.Length && text[position] >= '0' && text[position] <= '9') position++;
                long number;
                if (!long.TryParse(text.Substring(start, position - start), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out number))
                    throw Invalid(Lang.Text("更新清单数字无效。", "An update manifest number is invalid."));
                return number;
            }
            private string String()
            {
                Need('"'); StringBuilder value = new StringBuilder();
                while (position < text.Length)
                {
                    char c = text[position++];
                    if (c == '"') return value.ToString();
                    if (c < 32) throw Invalid(Lang.Text("更新清单字符串含控制字符。", "An update manifest string contains control characters."));
                    if (c == '\\')
                    {
                        if (position >= text.Length) break;
                        c = text[position++];
                        switch (c)
                        {
                            case '"': case '\\': case '/': value.Append(c); break;
                            case 'b': value.Append('\b'); break;
                            case 'f': value.Append('\f'); break;
                            case 'n': value.Append('\n'); break;
                            case 'r': value.Append('\r'); break;
                            case 't': value.Append('\t'); break;
                            case 'u':
                                int code;
                                if (position + 4 > text.Length || !int.TryParse(text.Substring(position, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out code))
                                    throw Invalid(Lang.Text("更新清单 Unicode 转义无效。", "An update manifest Unicode escape is invalid."));
                                value.Append((char)code); position += 4; break;
                            default: throw Invalid(Lang.Text("更新清单转义无效。", "An update manifest escape is invalid."));
                        }
                    }
                    else value.Append(c);
                }
                throw Invalid(Lang.Text("更新清单字符串未结束。", "An update manifest string is unterminated."));
            }
            private void White() { while (position < text.Length && (text[position] == ' ' || text[position] == '\t' || text[position] == '\r' || text[position] == '\n')) position++; }
            private bool Take(char c) { if (position < text.Length && text[position] == c) { position++; return true; } return false; }
            private void Need(char c) { if (!Take(c)) throw Invalid(Lang.Text("更新清单 JSON 结构无效。", "The update manifest JSON structure is invalid.")); }
        }
    }
}
