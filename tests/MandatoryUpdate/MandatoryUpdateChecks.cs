using System;
using System.IO;

namespace PaviseApp
{
    // 仅供离线验证：读取已签名的 stable.json 打印最低支持版本与判定结果
    internal static class MandatoryUpdateChecks
    {
        internal static int Main(string[] args)
        {
            if (args.Length < 2)
            {
                Console.WriteLine("usage: mandatory-check.exe <stable.json> <currentVersion>");
                return 2;
            }
            try
            {
                SelfUpdatePackage package = SelfUpdateManifest.ParseAndVerify(File.ReadAllText(args[0]));
                Console.WriteLine("version=" + package.Version);
                Console.WriteLine("minVersion=" + (string.IsNullOrEmpty(package.MinVersion) ? "(none)" : package.MinVersion));
                Console.WriteLine("required_for_" + args[1] + "=" + SelfUpdateManifest.RequiresUpdate(package, args[1]).ToString().ToLowerInvariant());
                return 0;
            }
            catch (Exception error)
            {
                Console.WriteLine("failed=" + error.GetType().FullName);
                try { Console.WriteLine("detail=" + error.Message); } catch { }
                try { Console.WriteLine("inner=" + (error.InnerException == null ? "" : error.InnerException.GetType().FullName)); } catch { }
                return 1;
            }
        }
    }
}
