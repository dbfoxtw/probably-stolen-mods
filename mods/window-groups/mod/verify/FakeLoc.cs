using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ProbablyStolenWindowGroups
{
    /// <summary>
    /// 離線測試用的 Loc（mod 裡的 mod/src/Loc.cs 要遊戲的 ModLoader 與語言設定，這裡沒有）：照它的挑法改讀 public/Localization 的 csv，
    /// 讓 Strings.cs 原封不動在這裡跑，測到 csv 的字＋組句子＋LocPick 的挑法。沒有最長字串模式（那條路只在遊戲裡，主線實機看）。
    /// 語言用 Use 切：en、zh（繁中 mod 沒跑：用 zh.csv）、zh-Hant（遊戲是中文、繁中 mod 有跑：用 zh-Hant.csv），其他 code 照遊戲的查法
    /// （目前語言的 csv，沒有就英文）。
    /// </summary>
    static class Loc
    {
        /// <summary>LoadedMod.Localization 一樣：檔名（不分大小寫）→ key → 值。</summary>
        internal static readonly Dictionary<string, Dictionary<string, string>> Tables =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        /// <summary>讀 csv 時遇到的問題（Program 當成失敗列出來）。</summary>
        internal static readonly List<string> Problems = new List<string>();
        internal static string Dir;

        static string _code = "en";
        static bool _zhHantMod;

        /// <summary>切語言：zh-Hant＝遊戲是 zh、繁中 mod 有跑。</summary>
        internal static void Use(string lang)
        {
            Load();
            _zhHantMod = lang == "zh-Hant";
            _code = _zhHantMod ? "zh" : lang;
        }

        internal static string Get(string key, params object[] args)
        {
            Load();
            bool zhLocale = _code != null && _code.StartsWith("zh", StringComparison.Ordinal);
            string zh = null;
            bool hasZh = zhLocale && Tables.TryGetValue("zh-Hant", out var zt) && zt.TryGetValue(key, out zh);
            if (LocPick.UseZhHant(_code, zhLocale && _zhHantMod, hasZh)) return LocPick.Format(zh, args);
            return GameLocalized(key, args);
        }

        internal static string Plural(string key, int n, params object[] args)
        {
            Load();
            bool zhLocale = _code != null && _code.StartsWith("zh", StringComparison.Ordinal);
            string zh = null;
            bool hasZh = zhLocale && Tables.TryGetValue("zh-Hant", out var zt) && zt.TryGetValue(LocPick.PluralKey(key, "other"), out zh);
            if (LocPick.UseZhHant(_code, zhLocale && _zhHantMod, hasZh)) return LocPick.Format(zh, args);
            if (_code != null && Tables.TryGetValue(_code, out var cur)
                && cur.TryGetValue(LocPick.PluralKey(key, LocPick.PluralCategory(_code, n)), out var text)) return LocPick.Format(text, args);
            return GameLocalized(LocPick.PluralKey(key, LocPick.PluralCategory("en", n)), args);
        }

        /// <summary>
        /// 照 mod 的 Loc.TightAfterName：語言是中文、日文，而且群組名字（group_ref_named）真的出自那個語言的表
        /// （中文、繁中 mod 有跑、zh-Hant 有這條；不然目前語言那份有這條）。退回英文時照留空白，免得黏成 "Storage"saved。
        /// </summary>
        internal static bool TightAfterName()
        {
            Load();
            if (!LocPick.TightAfterName(_code)) return false;
            const string key = "group_ref_named";
            bool zhLocale = _code.StartsWith("zh", StringComparison.Ordinal);
            if (zhLocale && _zhHantMod && Tables.TryGetValue("zh-Hant", out var zt) && zt.ContainsKey(key)) return true;
            return Tables.TryGetValue(_code, out var cur) && cur.ContainsKey(key);
        }

        /// <summary>遊戲的 ModHelper.GetLocalized：目前語言的 csv，沒有就 en，都沒有回傳 key；沒有參數就原樣回傳。</summary>
        static string GameLocalized(string key, object[] args)
        {
            string text = null;
            if (_code != null && Tables.TryGetValue(_code, out var cur) && cur.TryGetValue(key, out var v)) text = v;
            else if (Tables.TryGetValue("en", out var en) && en.TryGetValue(key, out var e)) text = e;
            if (text == null) { Problems.Add($"程式用到的 key {key} 在 csv 找不到"); return key; }
            return LocPick.Format(text, args);
        }

        static void Load()
        {
            if (Dir != null) return;
            Dir = FindLocalizationDir() ?? "";
            if (Dir.Length == 0) { Problems.Add("找不到 Localization（public/Localization 或 Localization）"); return; }
            foreach (var path in Directory.GetFiles(Dir, "*.csv"))
                Tables[Path.GetFileNameWithoutExtension(path)] = ReadCsv(path);
        }

        static string FindLocalizationDir()
        {
            foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
                {
                    if (!Directory.Exists(Path.Combine(d.FullName, "mod", "verify"))) continue;
                    foreach (var p in new[] { Path.Combine(d.FullName, "public", "Localization"), Path.Combine(d.FullName, "Localization") })
                        if (File.Exists(Path.Combine(p, "en.csv"))) return p;
                }
            return null;
        }

        /// <summary>
        /// 照遊戲的 ModLoader 讀 Localization\*.csv（照視窗分頁的 verify）：空白行與 # 開頭的行略過；key 是第一個逗號之前（去空白）；
        /// 值（ParseCsvValue）去頭尾空白、頭尾都是 " 就拿掉並把 "" 換成 "，字面的 \n 換成換行。重複的 key、沒有逗號、空 key 算問題。
        /// </summary>
        static Dictionary<string, string> ReadCsv(string path)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            int lineNo = 0;
            foreach (var line in File.ReadAllLines(path, Encoding.UTF8))
            {
                lineNo++;
                if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#")) continue;
                int comma = line.IndexOf(',');
                if (comma < 0) { Problems.Add($"{Path.GetFileName(path)} 第 {lineNo} 行沒有逗號"); continue; }
                var key = line.Substring(0, comma).Trim();
                if (key.Length == 0) { Problems.Add($"{Path.GetFileName(path)} 第 {lineNo} 行的 key 是空的"); continue; }
                if (d.ContainsKey(key)) Problems.Add($"{Path.GetFileName(path)} 的 {key} 重複");
                var v = line.Substring(comma + 1).Trim();
                if (v.Length >= 2 && v.StartsWith("\"") && v.EndsWith("\"")) v = v.Substring(1, v.Length - 2).Replace("\"\"", "\"");
                d[key] = v.Replace("\\n", "\n");
            }
            return d;
        }
    }
}
