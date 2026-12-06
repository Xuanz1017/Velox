using System;
using System.Collections.Generic;

namespace PaviseApp
{
    // 离线验证：导入 ICC 目录 → 列出 → 实际应用 → 还原
    internal static class IccChecks
    {
        internal static int Main(string[] args)
        {
            Paths.Init();
            Lang.Init();
            string source = args.Length > 0 ? args[0] : @"D:\vxlt\xwechat_files\wxid_n3h153fzuixr22_c359\msg\file\2026-12";
            string error;
            int added = IccColorProfiles.Import(source, out error);
            Console.WriteLine("imported=" + added + " error=" + (error ?? "-"));
            List<IccProfileEntry> entries = IccColorProfiles.List();
            Console.WriteLine("displays=" + IccColorProfiles.DisplaySummary());
            Console.WriteLine("profiles=" + entries.Count);
            if (entries.Count == 0) return 1;
            IccProfileEntry target = entries[0];
            foreach (IccProfileEntry entry in entries)
            {
                if (entry.Name.IndexOf("暗 冷色", StringComparison.Ordinal) >= 0) target = entry;
            }
            Console.WriteLine("target=" + target.Name + " file=" + System.IO.Path.GetFileName(target.Path));
            bool applied = IccColorProfiles.Apply(target, out error);
            Console.WriteLine("apply=" + applied + " error=" + (error ?? "-"));
            Console.WriteLine("selected=" + (IccColorProfiles.SelectedProfile == "" ? "(none)" : System.IO.Path.GetFileName(IccColorProfiles.SelectedProfile)));
            bool restored = IccColorProfiles.Restore(out error);
            Console.WriteLine("restore=" + restored + " error=" + (error ?? "-"));
            return applied && restored ? 0 : 2;
        }
    }
}
