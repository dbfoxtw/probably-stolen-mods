using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ProbablyStolenCompactorTooltip.Verify
{
    /// <summary>
    /// 離線測試（不用開遊戲）：挑出提示要寫的那一行（TooltipLines.Pick，3 塊以上原版遇不到，只靠這裡驗）、
    /// 併入時有沒有空位（TooltipLines.MergeHasRoom）、拖曳時要不要自己補提示（DragRules）、介面字串挑語言（LocPick）、9 個語系檔的 key 一致（tools/locale_check.py 在根目錄的 check 也會查，這裡先擋）。
    /// 任何一項失敗就回傳非 0。執行：dotnet run --project mod\verify -c Release
    /// </summary>
    static class Program
    {
        static int _fail, _pass;

        static void Check(bool ok, string what)
        {
            if (ok) _pass++;
            else { _fail++; Console.WriteLine("失敗：" + what); }
        }

        static void Eq<T>(T actual, T expected, string what) =>
            Check(EqualityComparer<T>.Default.Equals(actual, expected), $"{what}：預期「{expected}」，實際「{actual}」");

        const int Max = 20;
        /// <summary>不斷行空白（法文冒號前的空白）；寫成碼位，原始檔裡看得出來。</summary>
        static readonly char Nbsp = (char)0xA0;

        static int Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            PickTest();
            MergeHasRoomTest();
            DragRulesTest();
            LocPickTest();
            CsvTest();
            Console.WriteLine($"離線測試：{_pass} 項通過、{_fail} 項失敗");
            return _fail == 0 ? 0 : 1;
        }

        /// <summary>挑出的那一行寫成「5」或「警告」，比對用。</summary>
        static string Pick(bool noRoom, params int[] counts) => TooltipLines.Pick(counts, Max, noRoom).ToString();

        /// <summary>
        /// 一律只顯示一行，只有三種樣子。沒空位 → 只寫警告；有沒滿的 → 格子順序第一塊沒滿的；
        /// 都沒有（還沒有這種壓塊，或同種的都滿了但有空位）→ 0。回傳的是一個值，結果一定只有一行。
        /// </summary>
        static void PickTest()
        {
            // 壓、併入（noRoom：壓是遊戲 HasRoom 的反面，併入是 MergeHasRoom 的反面）
            Eq(Pick(false), "0", "沒有壓塊、有空位：0/20");
            Eq(Pick(true), "警告", "沒有壓塊、沒空位：只寫沒有空位（不寫 0/20）");
            Eq(TooltipLines.Pick(null, Max, false).ToString(), "0", "清單是 null 當成 0 塊");
            Eq(Pick(false, 5), "5", "一塊沒滿");
            Eq(Pick(false, 20, 5), "5", "滿的在前：只寫沒滿的那塊");
            Eq(Pick(false, 5, 20), "5", "滿的在後：只寫沒滿的那塊");
            Eq(Pick(false, 3, 5), "3", "兩塊都沒滿：寫格子順序第一塊（下一個會壓進去的）");
            Eq(Pick(false, 20), "0", "一塊滿、還有空位：0/20（下一個壓進新的一塊）");
            Eq(Pick(true, 20), "警告", "一塊滿、沒空位：沒有空位");
            Eq(Pick(true, 20, 20), "警告", "兩塊都滿、沒空位：沒有空位");
            Eq(Pick(false, 20, 20, 20, 7), "7", "3 塊以上：只寫第一塊沒滿的");
            Eq(Pick(false, 20, 20, 20), "0", "3 塊以上都滿、還有空位：0/20");
            Eq(Pick(true, 5, 20), "警告", "noRoom 優先（遊戲說沒空位就只寫警告）");
            var p = TooltipLines.Pick(new[] { 20, 12 }, Max, false);
            Check(!p.Warning && p.Count == 12, "數量行的 Warning 是 false、Count 是那塊的數量");

            // 手動加：只看被指的那一塊，已經滿了就是沒有空位（PickAddByHand）
            Eq(TooltipLines.PickAddByHand(12, Max).ToString(), "12", "手動加：沒滿的那塊寫 12/20");
            Eq(TooltipLines.PickAddByHand(19, Max).ToString(), "19", "手動加：差一個滿的那塊寫 19/20");
            Eq(TooltipLines.PickAddByHand(20, Max).ToString(), "警告", "手動加：那塊已經 20/20 寫沒有空位");
        }

        /// <summary>
        /// 併入的有沒有空位（MergeHasRoom）：別塊有沒滿的 → 有；沒有、被指的在工具格子裡 → 沒有；
        /// 沒有、在外面 → 看有沒有空的 3×3。找空格（freeBlock）只在走到最後一步才呼叫。
        /// </summary>
        static void MergeHasRoomTest()
        {
            int calls = 0;
            Func<bool> free = () => { calls++; return true; };
            Func<bool> full = () => { calls++; return false; };
            Func<bool> mustNot = () => throw new InvalidOperationException("不該找空格");

            bool Room(int[] others, bool inGrid, Func<bool> freeBlock)
            {
                try { return TooltipLines.MergeHasRoom(others, Max, inGrid, freeBlock); }
                catch (InvalidOperationException)
                {
                    Check(false, $"MergeHasRoom([{string.Join(", ", others ?? new int[0])}], inGrid={inGrid}) 呼叫了找空格");
                    return false;
                }
            }

            // 別塊有沒滿的：有空位，不找空格（不管被指的在不在格子裡）
            Check(Room(new[] { 5 }, false, mustNot), "別塊沒滿、被指的在外面：有空位");
            Check(Room(new[] { 5 }, true, mustNot), "別塊沒滿、被指的在格子裡：有空位（併進別塊）");
            Check(Room(new[] { 20, 12 }, false, mustNot), "別塊一滿一沒滿：有空位");
            Check(Room(new[] { 20, 20, 20, 7 }, false, mustNot), "3 塊以上、有一塊沒滿：有空位，不找空格");
            Check(Room(new[] { 19 }, false, mustNot), "別塊 19/20（差一個滿）：有空位，不找空格");

            // 沒有別塊沒滿、被指的在工具格子裡：沒有空位，不找空格
            Check(!Room(new int[0], true, mustNot), "沒有別塊、被指的在格子裡：沒有空位");
            Check(!Room(null, true, mustNot), "清單是 null、被指的在格子裡：沒有空位");
            Check(!Room(new[] { 20 }, true, mustNot), "別塊都滿、被指的在格子裡：沒有空位");
            Check(!Room(new[] { 20, 20, 20 }, true, mustNot), "3 塊以上都滿、被指的在格子裡：沒有空位");

            // 被指的在外面、沒有別塊沒滿：照有沒有空的 3×3，而且只找一次
            calls = 0;
            Check(Room(new int[0], false, free) && calls == 1, "沒有別塊、在外面、有空格：有空位（找一次空格）");
            calls = 0;
            Check(!Room(new int[0], false, full) && calls == 1, "沒有別塊、在外面、沒有空格：沒有空位");
            calls = 0;
            Check(Room(new[] { 20 }, false, free) && calls == 1, "別塊都滿、在外面、有空格：有空位");
            calls = 0;
            Check(!Room(new[] { 20, 20 }, false, full) && calls == 1, "兩塊都滿、在外面、沒有空格：沒有空位");
            calls = 0;
            Check(Room(new[] { 20, 20, 20 }, false, free) && calls == 1, "3 塊以上都滿、在外面、有空格：有空位");
            calls = 0;
            Check(!Room(new[] { 20, 20, 20 }, false, full) && calls == 1, "3 塊以上都滿、在外面、沒有空格：沒有空位");
            Check(!TooltipLines.MergeHasRoom(new int[0], Max, false, null), "沒有找空格的委派：當成沒有空位");

            // 接 Pick：寫出來的那一行（不是自己的壓塊、工具空的也寫數量）
            // mustNot 被呼叫時記成失敗、不讓例外穿出 Main（後面的測試照樣跑完、印出總數）
            string Line(int[] others, bool inGrid, Func<bool> freeBlock) =>
                TooltipLines.Pick(others, Max, !Room(others, inGrid, freeBlock)).ToString();
            Eq(Line(new int[0], false, free), "0", "空的工具、外面的壓塊、有空格：0/20（不是警告）");
            Eq(Line(new[] { 20 }, false, free), "0", "別塊都滿、外面、有空格：0/20（不是警告）");
            Eq(Line(new[] { 20 }, false, full), "警告", "別塊都滿、外面、沒有空格：沒有空位");
            Eq(Line(new[] { 20 }, true, free), "警告", "別塊都滿、被指的在格子裡：沒有空位（不會寫成 0/20）");
            Eq(Line(new[] { 20, 12 }, true, mustNot), "12", "被指的在格子裡、別塊有沒滿的：寫那塊");
            Eq(Line(new[] { 20, 20, 20, 7 }, false, mustNot), "7", "3 塊以上：寫第一塊沒滿的");
            Eq(Line(new[] { 20, 20, 20 }, false, free), "0", "3 塊以上都滿、有空格：0/20");
        }

        /// <summary>
        /// 拖曳時的補提示：遊戲沒組提示、目標是三種情況之一、而且遊戲說不能用才補；畫面上是我們補的、這次又不該補就收掉；
        /// 遊戲自己組了提示或拖曳結束只清記號（不動畫面，遊戲留著的舊字照原版）。
        /// </summary>
        static void DragRulesTest()
        {
            // 參數：dragging, gameBuilt, situation, ownShown
            Eq(DragRules.Decide(true, false, true, false), DragAction.ShowOwn, "遊戲沒組、三種情況：自己補");
            Eq(DragRules.Decide(true, false, true, true), DragAction.ShowOwn, "已經是我們的、又是三種情況：重補（數字可能變了）");
            Eq(DragRules.Decide(true, false, false, true), DragAction.HideOwn, "遊戲沒組、不是三種情況、畫面上是我們的：收掉");
            Eq(DragRules.Decide(true, false, false, false), DragAction.Nothing, "遊戲沒組、不是三種情況、畫面上不是我們的：照原版");
            Eq(DragRules.Decide(true, true, true, true), DragAction.ClearMark, "遊戲組了提示：只清記號（綠字那條另外加行）");
            Eq(DragRules.Decide(true, true, false, false), DragAction.Nothing, "遊戲組了提示、沒有記號：什麼都不做");
            Eq(DragRules.Decide(false, false, true, true), DragAction.ClearMark, "拖曳結束：只清記號（遊戲自己收提示框）");
            Eq(DragRules.Decide(false, false, false, false), DragAction.Nothing, "沒在拖曳、沒有記號：什麼都不做");
        }

        /// <summary>Loc 的挑法（LocPick，照提示框延遲的測試）：最寬的西文、中文三個條件都成立才用 zh-Hant、Format 照遊戲。</summary>
        static void LocPickTest()
        {
            Func<string, float> len = s => s.Length;
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "Junk: no room", ["de"] = "Junk: kein Platz" }, len), "de", "挑最寬的");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "abcd", ["ru"] = "abcd" }, len), "en", "同寬取 en");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["ja"] = "とても長い日本語" }, len), null, "不在西文清單的不看");
            Check(LocPick.UseZhHant("zh", true, true), "中文、繁中 mod 有跑、有 key：用 zh-Hant");
            Check(!LocPick.UseZhHant("zh", false, true), "繁中 mod 沒跑：不用 zh-Hant");
            Check(!LocPick.UseZhHant("zh", true, false), "zh-Hant.csv 沒有這個 key：不用");
            Check(!LocPick.UseZhHant("en", true, true), "不是中文：不用");
            Eq(LocPick.Format("{0}: no room", new object[] { "Junk" }), "Junk: no room", "Format 代入材料名稱");
            Eq(LocPick.Format("a {0", new object[] { "x" }), "a {0", "格式壞了回傳原字串");
            Eq(LocPick.Format("{0}", null), "{0}", "沒有參數原樣回傳");
        }

        /// <summary>
        /// 語系檔：9 個檔（8 種語言＋手寫繁中）的 key 和 en.csv 一樣；每個值都有 {0}；英、簡、繁照定稿；法文冒號前是不斷行空白。
        /// 照遊戲的解析規則讀（ModLoader.LoadLocalization：# 開頭是註解、第一個逗號分 key 和值、值去掉前後空白）。
        /// </summary>
        static void CsvTest()
        {
            var dir = FindLocalization();
            if (dir == null)
            {
                Check(false, "找不到語系檔（public/Localization 或 Localization，要有 en.csv；從 verify 的輸出資料夾與目前資料夾往上找）");
                return;
            }
            string[] langs = { "en", "zh", "ru", "de", "ja", "fr", "es", "pl", "zh-Hant" };
            var tables = new Dictionary<string, Dictionary<string, string>>();
            foreach (var lang in langs)
            {
                var path = Path.Combine(dir, lang + ".csv");
                if (!File.Exists(path))
                {
                    Check(false, $"{lang}.csv 不存在");
                    continue;
                }
                tables[lang] = ReadCsv(path);
            }
            if (!tables.TryGetValue("en", out var en)) return;
            Eq(en.Count, 1, "en.csv 有 1 個 key");
            Check(en.ContainsKey("no_room"), "en.csv 有 no_room");
            foreach (var kv in tables)
            {
                var missing = en.Keys.Except(kv.Value.Keys).ToList();
                var extra = kv.Value.Keys.Except(en.Keys).ToList();
                Check(missing.Count == 0 && extra.Count == 0,
                    $"{kv.Key}.csv 的 key 和 en.csv 一樣（少：{string.Join(",", missing)}；多：{string.Join(",", extra)}）");
                foreach (var v in kv.Value)
                    Check(v.Value.Contains("{0}"), $"{kv.Key}.csv 的 {v.Key} 有 {{0}}");
            }
            Eq(en["no_room"], "{0}: no room", "英文的沒空位");
            Eq(LocPick.Format(en["no_room"], new object[] { "Junk" }), "Junk: no room", "英文代入材料名稱");
            if (tables.TryGetValue("zh", out var zh)) Eq(zh["no_room"], "{0}：没有空位", "簡中的沒空位");
            if (tables.TryGetValue("zh-Hant", out var zt)) Eq(zt["no_room"], "{0}：沒有空位", "繁中的沒空位");
            if (tables.TryGetValue("fr", out var fr) && fr.TryGetValue("no_room", out var frv))
            {
                Check(frv.Contains(Nbsp), "法文的沒空位有不斷行空白");
                Eq(frv, "{0}" + Nbsp + ": plus de place", "法文的沒空位");
            }
        }

        static Dictionary<string, string> ReadCsv(string path)
        {
            var d = new Dictionary<string, string>();
            foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                int comma = line.IndexOf(',');
                if (comma <= 0)
                {
                    Check(false, $"{Path.GetFileName(path)} 有沒有逗號或空 key 的行：{line}");
                    continue;
                }
                var key = line.Substring(0, comma).Trim();
                Check(!d.ContainsKey(key), $"{Path.GetFileName(path)} 的 {key} 重複");
                d[key] = line.Substring(comma + 1).Trim();
            }
            return d;
        }

        /// <summary>
        /// 語系檔的資料夾（照提示框延遲）：從 verify 的輸出資料夾與目前資料夾往上找 mod 的根目錄（有 mod/verify 的那層），
        /// 私人 repo 在 public/Localization，公開 repo 把 public/ 攤平、在 mod 根目錄的 Localization/，兩個都找，以有 en.csv 的為準。
        /// </summary>
        static string FindLocalization()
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
    }
}
