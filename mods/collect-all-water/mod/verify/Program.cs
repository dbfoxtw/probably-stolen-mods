using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ProbablyStolenCollectAllWater.Verify
{
    /// <summary>
    /// 離線測試（不用開遊戲）：四種水的設定與水質門檻、水源開關（含水塔 mod、淨水塔 mod 的、蒸發器的）、水培系統的兩個下拉（種類與最低水質）、水容器歸哪一層與水源總數、按鈕文字、能不能收、
    /// 收的順序，
    /// 以及 mod 的 Localization\en.csv、zh.csv（用和遊戲一樣的解析規則讀）、介面字串挑語言（LocPick，2.6.0 起）、
    /// 收水快捷鍵的鍵名解析、撞鍵時留水質低的、四個設定的 key、多選時擋不擋（Hotkey、GradeKeys、Rules.MultiSelectBlocks，2.7.0 起）、
    /// 容量不到 1 毫升的不算水容器（Rules.HasCollectableCapacity，2.7.1 起）、種子格讀到的東西 → 植物 ID（Rules.SeedPlantIdOf，2.7.1 起）。
    /// 任何一項失敗就回傳非 0。執行：dotnet run --project mod\verify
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

        static int Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            Grades();
            Purity();
            Switches();
            Hydroponic();
            Layers();
            SourceCounting();
            Labels();
            Collecting();
            Order();
            Localization();
            LocPickTest();
            HotkeyTest();
            GradeKeysTest();
            MultiSelectTest();
            Console.WriteLine($"離線測試：{_pass} 項通過、{_fail} 項失敗");
            return _fail == 0 ? 0 : 1;
        }

        /// <summary>
        /// Loc 的挑法（LocPick）：最長字串模式在西文裡挑最寬的（多行比各行寬度的總和、同寬照 en、de、fr、es、ru、pl 取前面的、
        /// 不在西文清單的不看、全沒有回傳 null）；中文時要三個條件都成立才用 zh-Hant；Format 照遊戲的 GetLocalized。
        /// </summary>
        static void LocPickTest()
        {
            Func<string, float> len = s => s.Length;
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "Next tab", ["de"] = "Nächster Tab", ["fr"] = "Onglet suivant" }, len),
                "fr", "挑最寬的");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "abcd", ["ru"] = "abcd", ["pl"] = "abcd" }, len), "en", "同寬取 en");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["pl"] = "abc", ["es"] = "abc" }, len), "es", "同寬照順序（es 在 pl 前面）");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "short\nshort", ["de"] = "a much longer line\nx" }, len), "de",
                "多行比各行寬度的總和（de 18＋1 比 en 5＋5 寬）");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "aaaaaaaaaa\nb", ["de"] = "aaaaaa\naaaaaa" }, len), "de",
                "多行不看最寬的一行：de 6＋6 比 en 10＋1 寬");
            Eq(LocPick.Widest(new Dictionary<string, string>
                {
                    ["en"] = new string('a', 500) + "\n" + new string('a', 100),
                    ["de"] = new string('a', 480) + "\n" + new string('a', 450),
                }, len), "de", "說明框折行後 de 比較高：en 500＋100、de 480＋450 挑 de");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "ab\ncd", ["de"] = "abcd" }, len), "en",
                "多行的總和同寬也照順序取 en");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "ab", ["ja"] = "とても長い日本語の文字列", ["zh"] = "很长很长很长很长" }, len), "en",
                "日文、中文不在西文清單，不看");
            Eq(LocPick.Widest(new Dictionary<string, string>(), len), null, "全都沒有回傳 null");
            Eq(LocPick.Widest(null, len), null, "沒有字典回傳 null");
            // 寬度照寬度函式量，不是字數
            Func<string, float> wide = s => s.Sum(c => c == 'W' ? 3f : 1f);
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "iiii", ["de"] = "WWW" }, wide), "de", "照寬度函式量，不是字數");
            Eq(LocPick.TotalWidth("a\nbbb\ncc", len), 6f, "各行寬度的總和（換行不量）");

            Check(LocPick.UseZhHant("zh", true, true), "中文、繁中 mod 有跑、有 key：用 zh-Hant");
            Check(LocPick.UseZhHant("zh-Hans", true, true), "zh 開頭的 code 都算中文");
            Check(!LocPick.UseZhHant("zh", false, true), "繁中 mod 沒跑：不用");
            Check(!LocPick.UseZhHant("zh", true, false), "zh-Hant.csv 沒有這個 key：不用");
            Check(!LocPick.UseZhHant("en", true, true), "不是中文：不用");
            Check(!LocPick.UseZhHant("ja", true, true), "日文：不用");
            Check(!LocPick.UseZhHant(null, true, true), "還沒有語言：不用");
            Check(!LocPick.UseZhHant("", true, true), "語言是空字串：不用");

            Eq(LocPick.Format("{0} of {1}", new object[] { 1, 3 }), "1 of 3", "有參數就代入");
            Eq(LocPick.Format("Keep {braces}", new object[0]), "Keep {braces}", "沒有參數不格式化（大括號原樣）");
            Eq(LocPick.Format("Keep {braces}", null), "Keep {braces}", "參數是 null 也不格式化");
            Eq(LocPick.Format("Bad {0", new object[] { 1 }), "Bad {0", "格式寫壞了回傳原字串");
            Eq(LocPick.Format(null, new object[] { 1 }), null, "沒有文字回傳 null");
        }

        /// <summary>四種水：順序是品質從差到好，只有幽靈水預設開，識別值與設定的鍵不重複。</summary>
        static void Grades()
        {
            Eq(string.Join("|", Rules.Grades.Select(g => g.Id)), "Ghostwater|Basewater|High Quality Water|Pure Water", "選單順序（品質從差到好）");
            Eq(string.Join("|", Rules.Grades.Where(g => g.DefaultOn).Select(g => g.Id)), "Ghostwater", "預設只開幽靈水");
            Eq(Rules.Grades.Select(g => g.ConfigKey).Distinct().Count(), Rules.Grades.Length, "設定的鍵不重複");
            Eq(string.Join("|", Rules.Grades.Select(g => g.ConfigKey)), "CollectGhostwater|CollectBasewater|CollectHighQualityWater|CollectPureWater",
                "設定的鍵沿用 Demo 版");
            Check(Rules.Grades.All(g => g.ConfigKey.All(char.IsLetter)), "設定的鍵只有英文字母");
            Check(Rules.Grades.All(g => g.NameKey.StartsWith("mech_condition_")), "水名都用遊戲字串表的 mech_condition_*");
            Check(Rules.Grades.All(g => !g.Id.Contains("Gutterflow") && !g.Id.Contains("Rustwater")), "沒有溝渠水、鐵鏽水");
            // 收水快捷鍵（2.7.0）：四種水各一欄，照右鍵選單的順序；key 存進玩家的設定檔，之後不能改
            Eq(string.Join("|", Rules.Grades.Select(g => g.HotkeyConfigKey)), "HotkeyGhostwater|HotkeyBasewater|HotkeyHighQualityWater|HotkeyPureWater",
                "快捷鍵的 key 與順序（幽靈水、基礎水、優質水、純水）");
            Check(Rules.Grades.All(g => g.HotkeyConfigKey.All(char.IsLetter)), "快捷鍵的 key 只有英文字母");
            var allKeys = Rules.Grades.Select(g => g.ConfigKey).Concat(Rules.Grades.Select(g => g.HotkeyConfigKey))
                .Concat(Rules.AllSwitches.Select(s => s.ConfigKey)).Concat(new[] { Rules.HydroponicKindConfigKey, Rules.HydroponicQualityConfigKey }).ToList();
            Eq(allKeys.Distinct().Count(), allKeys.Count, "快捷鍵的 key 不和其他設定的 key 重複");
        }

        // ── 收水快捷鍵（2.7.0） ──

        /// <summary>
        /// 模擬 mod 裡的 Settings.Resolve（那邊用 Unity 的 KeyCode 列舉）：認得的 KeyCode 名稱（大小寫不拘）回傳正式的寫法，
        /// 修飾鍵本身、滑鼠鍵、不存在的回傳 null（照視窗分頁的離線測試）。滑鼠側鍵由 Hotkey.Parse 自己處理、不經過這裡。
        /// </summary>
        static readonly string[] KnownKeys = Enumerable.Range(0, 10).Select(i => "Alpha" + i)
            .Concat(Enumerable.Range(0, 10).Select(i => "Keypad" + i))
            .Concat(Enumerable.Range(1, 15).Select(i => "F" + i))
            .Concat(Enumerable.Range('A', 26).Select(c => ((char)c).ToString()))
            .Concat(new[] { "Tab", "Backspace", "BackQuote", "Insert", "Home", "PageUp", "PageDown", "Delete", "Escape", "Space" })
            .ToArray();

        static string Resolve(string name) => KnownKeys.FirstOrDefault(k => string.Equals(k, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>故意放水的 resolve：連 Unity 的滑鼠名稱 Mouse0～Mouse6 也收，確認 Hotkey.Parse 不把玩家寫的「Mouse＋數字」交給它。</summary>
        static string LeakyResolve(string name)
        {
            for (int i = 0; i <= 6; i++)
                if (string.Equals(name, "Mouse" + i, StringComparison.OrdinalIgnoreCase)) return "Mouse" + i;
            return Resolve(name);
        }

        static Hotkey P(string s, out string error) => Hotkey.Parse(s, Resolve, out error);

        /// <summary>鍵名解析：說明的例子 C、Shift+C，組合鍵、修飾鍵完全相同才算、滑鼠側鍵 Mouse4～Mouse7、不收的滑鼠鍵、空字串、亂寫。</summary>
        static void HotkeyTest()
        {
            var h = P("C", out var err);
            Check(h != null && err == null && !h.Ctrl && !h.Shift && !h.Alt && h.Key == "C", "C（說明的例子）讀得懂、沒有修飾鍵");
            Eq(h?.Display(), "C", "C 給玩家看的寫法");
            h = P("Shift+C", out err);
            Check(h != null && err == null && !h.Ctrl && h.Shift && !h.Alt && h.Key == "C", "Shift+C（說明的例子）只有 Shift、主要的鍵是 C");
            Eq(h?.Display(), "Shift+C", "Shift+C 給玩家看的寫法");
            Eq(P("c", out _)?.Key, "C", "大小寫不拘：c 是 C");
            Eq(P("shift + c", out _)?.ToString(), "Shift+C", "加號旁可以有空白、大小寫不拘");
            h = P("Ctrl+Alt+F6", out err);
            Check(h != null && err == null && h.Ctrl && !h.Shift && h.Alt && h.Key == "F6", "Ctrl+Alt+F6：兩個修飾鍵加 F6");
            Eq(P("Alt+Ctrl+F6", out _)?.ToString(), P("Ctrl+Alt+F6", out _)?.ToString(), "修飾鍵的順序不拘，正式寫法相同");
            Check(P("control+shift+alt+pagedown", out err) is Hotkey all && all.Ctrl && all.Shift && all.Alt && all.Key == "PageDown",
                "三個修飾鍵都加、control 也算 Ctrl、KeyCode 名稱照正式寫法");
            Eq(P("Strg+C", out _)?.ToString(), "Ctrl+C", "Strg（德文鍵盤的 Ctrl）也算 Ctrl，正式寫法是 Ctrl");
            Eq(P("3", out _)?.Key, "Alpha3", "單一個數字是上排的數字鍵");
            Eq(P("Num3", out _)?.Display(), "Num3", "Num3 是小鍵盤、照原樣顯示");
            Eq(P("Num3", out _)?.Key, "Keypad3", "Num3 是 Unity 的 Keypad3");

            // 修飾鍵要完全相同才算
            var c = P("C", out _);
            var sc = P("Shift+C", out _);
            Check(c.ModifiersMatch(false, false, false), "單按 C 時 C 成立");
            Check(!c.ModifiersMatch(false, true, false), "按著 Shift 時 C 不成立");
            Check(!c.ModifiersMatch(true, false, false), "按著 Ctrl 時 C 不成立");
            Check(sc.ModifiersMatch(false, true, false), "按著 Shift 時 Shift+C 成立");
            Check(!sc.ModifiersMatch(false, false, false), "單按 C 時 Shift+C 不成立");
            Check(!sc.ModifiersMatch(true, true, false), "按著 Ctrl+Shift 時 Shift+C 不成立");
            Check(!sc.ModifiersMatch(false, true, true), "多按了 Alt 時 Shift+C 不成立");

            // 空字串＝不使用、不警告；亂寫＝不使用、警告
            Check(P("", out err) == null && err == null, "空的＝不使用，不警告");
            Check(P("   ", out err) == null && err == null, "只有空白＝不使用，不警告");
            Check(P(null, out err) == null && err == null, "null＝不使用，不警告");
            foreach (var bad in new[] { "Shift+", "Shift", "Win+C", "Ctrl+Cc", "C+Shift", "LeftControl", "Ctrl+LeftShift", "收水", "+", "Ctrl++C" })
                Check(P(bad, out err) == null && err != null, $"「{bad}」寫錯：不使用、有警告");

            // 滑鼠側鍵：遊戲按鍵綁定的名稱 Mouse4～Mouse7＝Unity 的 Mouse3～Mouse6
            for (int n = 4; n <= 7; n++)
            {
                var m = P("Mouse" + n, out var e);
                Check(m != null && e == null, $"Mouse{n} 收下");
                Eq(m?.Key, "Mouse" + (n - 1), $"Mouse{n} 對到 Unity 的 KeyCode.Mouse{n - 1}");
                Eq(m?.Display(), "Mouse" + n, $"Mouse{n} 給玩家看的是遊戲的名稱");
            }
            Eq(P("mouse 5", out _)?.Key, "Mouse4", "大小寫與空白不拘：mouse 5");
            var cm = P("Ctrl+Mouse5", out err);
            Check(cm != null && err == null && cm.Ctrl && cm.Key == "Mouse4", "Ctrl+Mouse5：Ctrl 加 Unity 的 Mouse4");
            Eq(cm?.Display(), "Ctrl+Mouse5", "Ctrl+Mouse5 給玩家看的是遊戲的名稱");
            Check(!P("Mouse5", out _).ModifiersMatch(true, false, false), "按著 Ctrl 時單獨的 Mouse5 不成立");
            // 左鍵、右鍵、中鍵與更後面的編號不收（右鍵是遊戲的選單鍵、左鍵是拿東西）
            foreach (var bad in new[] { "Mouse0", "Mouse1", "Mouse2", "Mouse3", "Mouse8", "mouse 3", "Shift+Mouse1", "Mouse99999999999" })
            {
                Check(P(bad, out err) == null && err != null, $"{bad} 不收、有警告");
                Check(err != null && err.Contains("只收側鍵") && err.Contains("Mouse4～Mouse7"), $"{bad} 的警告寫明只收側鍵 Mouse4～Mouse7");
            }
            Check(Hotkey.Parse("Mouse3", LeakyResolve, out err) == null && err != null, "Mouse3（遊戲的中鍵）不會被當成 Unity 的 KeyCode.Mouse3 收下");
            Check(Hotkey.Parse("Mouse1", LeakyResolve, out err) == null && err != null, "Mouse1 不會被當成 Unity 的右鍵收下");
            Eq(Hotkey.Parse("Mouse4", LeakyResolve, out _)?.Key, "Mouse3", "Mouse4 照遊戲的名稱換算，不是 Unity 的 Mouse4");
            Check(P("MouseLeft", out err) == null && err != null && !err.Contains("只收側鍵"), "MouseLeft 不是遊戲的名稱：一般的「不是可以用的按鍵」");
        }

        static GradeKeys G(params string[] raws) => GradeKeys.Build(Rules.Grades, raws, Resolve);

        /// <summary>
        /// 四個設定讀成按鍵（Settings.RefreshHotkeys 用的 GradeKeys.Build）：預設全空、寫錯的那一欄不使用並警告、
        /// 兩種水設成同一個鍵（鍵與修飾鍵都一樣）時只留水質低的（Claude 決定的），修飾鍵不同不算重複。
        /// </summary>
        static void GradeKeysTest()
        {
            var k = G("", "", "", "");
            Check(k.Keys.Length == 4 && k.Keys.All(x => x == null) && k.Warnings.Count == 0, "預設四個都空：都不使用、不警告");
            k = G();
            Check(k.Keys.Length == 4 && k.Keys.All(x => x == null) && k.Warnings.Count == 0, "沒有值（null 或少給）當作空的");
            k = G("C", "V", "Shift+C", "Mouse5");
            Eq(string.Join("|", k.Keys.Select(x => x?.ToString())), "C|V|Shift+C|Mouse4", "四個都設、不同的鍵：都有效");
            Eq(k.Warnings.Count, 0, "四個都設、不同的鍵：不警告");
            k = G("C", "", "", "");
            Check(k.Keys[0]?.ToString() == "C" && k.Keys.Skip(1).All(x => x == null) && k.Warnings.Count == 0, "只設幽靈水：其他不使用、不警告");

            // 寫錯的那一欄當作不使用，警告寫出是哪一欄
            k = G("C", "Ctrl+Nope", "", "Mouse1");
            Check(k.Keys[0] != null && k.Keys[1] == null && k.Keys[3] == null, "寫錯的兩欄不使用，寫對的照用");
            Eq(k.Warnings.Count, 2, "寫錯的兩欄各警告一次");
            Check(k.Warnings.Any(w => w.StartsWith("HotkeyBasewater")) && k.Warnings.Any(w => w.StartsWith("HotkeyPureWater")), "警告寫出是哪一欄（設定的 key）");

            // 撞鍵：只留水質比較低的
            k = G("C", "C", "", "");
            Check(k.Keys[0]?.ToString() == "C" && k.Keys[1] == null, "幽靈水與基礎水都設 C：只有幽靈水有效");
            Check(k.Warnings.Count == 1 && k.Warnings[0].StartsWith("HotkeyBasewater") && k.Warnings[0].Contains("HotkeyGhostwater"),
                "撞鍵警告一次，寫在水質高的那欄、說明和哪一欄撞");
            k = G("", "Shift+C", "shift+c", "SHIFT + C");
            Check(k.Keys[0] == null && k.Keys[1]?.ToString() == "Shift+C" && k.Keys[2] == null && k.Keys[3] == null,
                "基礎水、優質水、純水都是 Shift+C（寫法不同）：只有基礎水有效");
            Eq(k.Warnings.Count, 2, "三欄撞鍵：水質高的兩欄各警告一次");
            Check(k.Warnings.All(w => w.Contains("HotkeyBasewater")), "兩個警告都說和基礎水撞");
            k = G("", "", "Mouse4", "mouse 4");
            Check(k.Keys[2]?.Key == "Mouse3" && k.Keys[3] == null && k.Warnings.Count == 1, "Mouse4 和 mouse 4 算同一個鍵：只有優質水有效");
            k = G("C", "Shift+C", "Ctrl+C", "Ctrl+Shift+C");
            Check(k.Keys.All(x => x != null) && k.Warnings.Count == 0, "同一個 C、修飾鍵不同：不算重複，四個都有效");
            k = G("Nope", "C", "C", "");
            Check(k.Keys[0] == null && k.Keys[1]?.ToString() == "C" && k.Keys[2] == null && k.Warnings.Count == 2,
                "幽靈水寫錯不算數：基礎水與優質水撞，留基礎水");
            k = G("", "", "F6", "F6");
            Check(k.Keys[2] != null && k.Keys[3] == null, "優質水與純水撞：留優質水");

            // 照水質門檻挑、不靠傳進來的順序：反過來給（純水在前）也是留水質低的
            var reversed = Rules.Grades.Reverse().ToArray();
            k = GradeKeys.Build(reversed, new[] { "C", "", "", "C" }, Resolve); // 純水、優質水、基礎水、幽靈水
            Check(k.Keys[0] == null && k.Keys[3]?.ToString() == "C", "順序反過來給：純水與幽靈水撞，留幽靈水（看門檻、不看位置）");
            Check(k.Warnings.Count == 1 && k.Warnings[0].StartsWith("HotkeyPureWater"), "順序反過來給：警告寫在純水那欄");
        }

        /// <summary>多選時擋不擋（Rules.MultiSelectBlocks，照一鍵關窗）：拉框、準備拖、拖一組都要按著多選的鍵，那時擋；選好、放開以後照常。</summary>
        static void MultiSelectTest()
        {
            Check(Rules.MultiSelectBlocks(true, true), "有選取、按著多選的鍵（拉框、拖一組）：擋");
            Check(!Rules.MultiSelectBlocks(true, false), "選好、放開了：照常");
            Check(!Rules.MultiSelectBlocks(false, true), "沒有選取（一般的左鍵按著）：照常");
            Check(!Rules.MultiSelectBlocks(false, false), "什麼都沒有：照常");
        }

        /// <summary>
        /// 水質 → 哪一種水：門檻照遊戲的 WaterFeatureHelper.WATER_PURITIES（9990、9900、9800、9600），
        /// 低於幽靈水（鐵鏽水、溝渠水）與空的（遊戲回傳 0）不屬於任何按鈕。
        /// </summary>
        static void Purity()
        {
            string Of(int purity) => Rules.GradeOf(purity)?.Id ?? "（無）";
            Eq(string.Join(",", new[] { Rules.PurityPure, Rules.PurityHighQuality, Rules.PurityBase, Rules.PurityGhost }), "9990,9900,9800,9600",
                "門檻和遊戲的 WATER_PURITIES 一樣");
            Eq(Of(0), "（無）", "空的（0）");
            Eq(Of(-1), "（無）", "負數");
            Eq(Of(9000), "（無）", "鐵鏽水（9000）");
            Eq(Of(9599), "（無）", "9599 還不到幽靈水");
            Eq(Of(9600), "Ghostwater", "9600 是幽靈水");
            Eq(Of(9799), "Ghostwater", "9799 是幽靈水");
            Eq(Of(9800), "Basewater", "9800 是基礎水");
            Eq(Of(9899), "Basewater", "9899 是基礎水");
            Eq(Of(9900), "High Quality Water", "9900 是優質水");
            Eq(Of(9989), "High Quality Water", "9989 是優質水");
            Eq(Of(9990), "Pure Water", "9990 是純水");
            Eq(Of(10000), "Pure Water", "10000（全是水）是純水");
            Check(Rules.Grades.Select(g => g.MinPurity).Distinct().Count() == Rules.Grades.Length, "每種水的門檻不重複");
            Check(Rules.Grades.Zip(Rules.Grades.Skip(1), (a, b) => a.MinPurity < b.MinPurity).All(x => x), "選單順序（品質從差到好）和門檻的高低一致");
        }

        /// <summary>
        /// 水源開關：Water sources 的八個（2.1.0 的七個鍵不動，玩家的設定檔要相容；2.3.0 的蒸發器插在淨水器後面）
        /// 只有水分收集器預設開；Mod water sources 的水塔、淨水塔都預設開；兩份合起來每個水源剛好一個開關、鍵不重複（也不和四種水的鍵重複）。
        /// </summary>
        static void Switches()
        {
            Eq(string.Join("|", Rules.Switches.Select(s => s.ConfigKey)),
                "SourceMoistureFarms|SourcePurifiers|SourceEvaporators|SourceVendingFountain|SourceFridges|SourceInventory|SourceDisplayCase|SourceTrashCan",
                "水源開關的鍵與順序（蒸發器在淨水器後面）");
            Eq(string.Join("|", Rules.Switches.Select(s => s.Source)), "MoistureFarm|Purifier|Evaporator|VendingFountain|Fridge|Inventory|DisplayCase|TrashCan",
                "水源開關對應的水源");
            Eq(string.Join("|", Rules.Switches.Select(s => s.LabelKey)),
                "cfg_src_farm|cfg_src_purifier|cfg_src_evaporator|cfg_src_fountain|cfg_src_fridge|cfg_src_inventory|cfg_src_showcase|cfg_src_trash", "水源開關的文字 key");
            Eq(string.Join("|", Rules.Switches.Where(s => s.DefaultOn).Select(s => s.Source)), "MoistureFarm", "Water sources 只有水分收集器預設開");
            Check(Rules.Switches.All(s => s.ModIds == null), "Water sources 的開關都是遊戲本身的水源（沒有 ModIds）");
            // 蒸發器：預設關；在淨水器的下一筆，Settings.Init 定義完「收淨水器」與水培系統的兩個下拉後就是它
            var evaporator = Rules.Switches.Single(s => s.Source == Rules.Source.Evaporator);
            Check(!evaporator.DefaultOn, "收蒸發器預設關");
            Eq(evaporator.ConfigKey, "SourceEvaporators", "收蒸發器的鍵");
            Eq(evaporator.LabelKey, "cfg_src_evaporator", "收蒸發器的文字 key");
            Eq(Array.IndexOf(Rules.Switches, evaporator), Array.FindIndex(Rules.Switches, s => s.Source == Rules.HydroponicSettingAfter) + 1,
                "收蒸發器緊接在水培系統的下拉跟著的那個開關（收淨水器）後面，設定視窗裡排在兩個下拉下面");

            // Mod water sources：水塔在前、淨水塔接在後面；水塔的鍵 2.5.0 改名時不動（玩家的設定檔）
            Eq(string.Join("|", Rules.ModSwitches.Select(s => s.ConfigKey)), "SourceWaterTowers|SourcePurifyTowers", "mod 水源開關的鍵與順序");
            Eq(string.Join("|", Rules.ModSwitches.Select(s => s.Source)), "WaterTower|PurifyTower", "mod 水源開關對應的水源");
            Eq(string.Join("|", Rules.ModSwitches.Select(s => s.LabelKey)), "cfg_src_watertower|cfg_src_purifytower", "mod 水源開關的文字 key");
            Check(Rules.ModSwitches.All(s => s.DefaultOn), "水塔、淨水塔都預設開");
            Check(Rules.ModSwitches.All(s => s.ModIds != null && s.ModIds.Length > 0), "mod 水源開關都有要偵測的 mod");
            Eq(string.Join("|", Rules.WaterTowerModIds), "watertower|watertowerplus", "偵測的水塔 mod ID（WaterTower、WaterTowerPlus 的 manifest ID）");
            Check(ReferenceEquals(Rules.ModSwitches[0].ModIds, Rules.WaterTowerModIds), "水塔的開關偵測兩個水塔 mod");
            Eq(string.Join("|", Rules.PurifyTowerModIds), "purify_tower", "偵測的淨水塔 mod ID（manifest ID）");
            var purifyTower = Rules.ModSwitches.Single(s => s.Source == Rules.Source.PurifyTower);
            Eq(purifyTower.ConfigKey, "SourcePurifyTowers", "收淨水塔的鍵");
            Eq(purifyTower.LabelKey, "cfg_src_purifytower", "收淨水塔的文字 key");
            Check(purifyTower.DefaultOn, "收淨水塔預設開");
            Check(ReferenceEquals(purifyTower.ModIds, Rules.PurifyTowerModIds), "淨水塔的開關偵測淨水塔 mod");
            Eq(Array.IndexOf(Rules.ModSwitches, purifyTower), Array.FindIndex(Rules.ModSwitches, s => s.Source == Rules.Source.WaterTower) + 1,
                "收淨水塔接在水塔後面");
            Check(Rules.ModSwitches.All(s => s.MissingKey == s.LabelKey + "_missing"), "沒偵測到時的 key 是名稱加 _missing");
            // mod 水源（收水順序整組）就是 ModSwitches 裡的那幾個；只比集合，開關在設定視窗的先後和收水順序無關
            Eq(string.Join("|", Enum.GetValues(typeof(Rules.Source)).Cast<Rules.Source>().Where(Rules.IsModSource).OrderBy(s => (int)s)),
                string.Join("|", Rules.ModSwitches.Select(s => s.Source).OrderBy(s => (int)s)), "IsModSource 和 ModSwitches 的水源一致");

            // 兩份合起來
            var all = Rules.AllSwitches.ToList();
            Eq(all.Count, Rules.Switches.Length + Rules.ModSwitches.Length, "全部的開關＝Water sources＋Mod water sources");
            Eq(string.Join("|", all.Take(Rules.Switches.Length).Select(s => s.ConfigKey)), string.Join("|", Rules.Switches.Select(s => s.ConfigKey)),
                "全部的開關先列 Water sources（設定視窗的順序）");
            Eq(all.Count + 1, Enum.GetValues(typeof(Rules.Source)).Length, "開關比水源少一個（水培系統是下拉）");
            Eq(all.Select(s => s.Source).Distinct().Count(), all.Count, "每個開關對應不同的水源");
            Check(all.All(s => s.Source != Rules.Source.Hydroponic), "水培系統沒有開關（設定是兩個下拉）");
            Check(Enum.GetValues(typeof(Rules.Source)).Cast<Rules.Source>().All(x => x == Rules.Source.Hydroponic || all.Any(s => s.Source == x)),
                "水培系統以外的水源都有開關（水分收集器、水塔也有）");
            Eq(string.Join("|", all.Where(s => s.DefaultOn).Select(s => s.Source)), "MoistureFarm|WaterTower|PurifyTower", "預設開的只有水分收集器、水塔與淨水塔");
            var keys = Rules.Grades.Select(g => g.ConfigKey).Concat(all.Select(s => s.ConfigKey))
                .Append(Rules.HydroponicKindConfigKey).Append(Rules.HydroponicQualityConfigKey).ToList();
            Eq(keys.Distinct().Count(), keys.Count, "設定的鍵不重複（四種水＋十個水源開關＋水培系統的兩個下拉）");
            Check(keys.Contains("SourceWaterTowers"), "設定的鍵含水塔");
            Check(keys.Contains("SourcePurifyTowers"), "設定的鍵含淨水塔");
            Check(keys.Contains("SourceEvaporators"), "設定的鍵含蒸發器");
            Check(keys.All(k => k.All(char.IsLetter)), "設定的鍵只有英文字母");
            Eq(all.Select(s => s.LabelKey).Append(Rules.HydroponicKindLabelKey).Append(Rules.HydroponicQualityLabelKey).Distinct().Count(), all.Count + 2,
                "水源開關（與水培系統的兩個下拉）的文字 key 不重複");
            Check(all.All(s => s.TipKey == s.LabelKey + "_tip"), "說明的 key 是名稱加 _tip");

            // 沒偵測到 mod 時的名稱：兩個開關共用「（未检测到这个 mod）」
            Eq(Rules.DefaultModMissingLabel, "{0} (mod not detected)", "退回用的英文樣板");
            Eq(Rules.MissingLabel("{0}（未检测到这个 mod）", "cfg_src_watertower_missing", "收 Water Tower"), "收 Water Tower（未检测到这个 mod）", "中文：加註");
            Eq(Rules.MissingLabel("{0} (mod not detected)", "cfg_src_watertower_missing", "Collect from Water Tower"),
                "Collect from Water Tower (mod not detected)", "英文：加註");
            Eq(Rules.MissingLabel("{0}（未检测到这个 mod）", "cfg_src_purifytower_missing", "收“水塔：净水自动化”"), "收“水塔：净水自动化”（未检测到这个 mod）",
                "中文：淨水塔加註");
            Eq(Rules.MissingLabel("cfg_src_watertower_missing", "cfg_src_watertower_missing", "收 Water Tower"), "收 Water Tower (mod not detected)",
                "查不到 key（GetLocalized 回傳 key 本身）：退回英文樣板");
            Eq(Rules.MissingLabel("cfg_src_purifytower_missing", "cfg_src_purifytower_missing", "Collect from Water Tower: Purification Automation"),
                "Collect from Water Tower: Purification Automation (mod not detected)", "淨水塔查不到 key：退回英文樣板");
            Eq(Rules.MissingLabel(null, "cfg_src_watertower_missing", "收 Water Tower"), "收 Water Tower (mod not detected)", "樣板是 null：退回英文");
            Eq(Rules.MissingLabel("  ", "cfg_src_watertower_missing", "收 Water Tower"), "收 Water Tower (mod not detected)", "樣板只有空白：退回英文");
            Eq(Rules.MissingLabel("{0（未检测到这个 mod）", "cfg_src_watertower_missing", "收 Water Tower"), "收 Water Tower (mod not detected)", "樣板的大括號沒關：退回英文");
            Eq(Rules.MissingLabel("{1}（未检测到）", "cfg_src_watertower_missing", "收 Water Tower"), "收 Water Tower (mod not detected)", "樣板的佔位符寫錯：退回英文");
            Eq(Rules.MissingLabel("{0}（未检测到这个 mod）", "cfg_src_watertower_missing", null), "?（未检测到这个 mod）", "名稱查不到也不會出錯");
        }

        /// <summary>
        /// 水培系統：植物 ID 與作物輸出格的種子的認法、兩個下拉（種類、最低水質）的選項與預設、不認得的值、
        /// 五個種類 × 種子格的情形 × 水格的容器有沒有固定算不算、最低水質 × 水種（三種門檻 × 四種水，幽靈水永遠不算）、兩個下拉放在 Water sources 的「收淨水器」後面。
        /// </summary>
        static void Hydroponic()
        {
            // 植物 ID：只認水培蘆葦（GetPlantId 讀 PLANT_ID_STRING，種子格空著或不是種子時回傳空字串）
            Check(Rules.IsHydroreed("hydroreed_seed"), "水培蘆葦的植物 ID 算");
            Check(!Rules.IsHydroreed(""), "種子格空著（空字串）不是水培蘆葦");
            Check(!Rules.IsHydroreed(null), "null 不是水培蘆葦");
            Check(!Rules.IsHydroreed("nutrifruit_seed"), "別的作物（營養果）不是水培蘆葦");
            Check(!Rules.IsHydroreed("HYDROREED_SEED"), "大小寫不同不算（遊戲的 ID 是小寫）");
            Check(!Rules.IsHydroreed("hydroreed"), "產物識別值（hydroreed）不是植物 ID");
            Eq(Rules.HydroreedPlantId, "hydroreed_seed", "植物 ID 照遊戲的 PlantList.HYDROREED_SEED");
            // 作物輸出格的種子：看物品識別值（HarvestHydroreed 用 OutputById("hydroreed_seed")）
            Eq(Rules.HydroreedSeedItemId, "hydroreed_seed", "作物輸出的種子識別值照遊戲的 OutputById(\"hydroreed_seed\")");
            Check(Rules.IsHydroreedSeedItem("hydroreed_seed"), "作物輸出格裡的水培蘆葦種子算");
            Check(!Rules.IsHydroreedSeedItem("hydroreed_filter"), "作物輸出格裡的水培蘆葦濾芯不算");
            Check(!Rules.IsHydroreedSeedItem("nutrifruit_seed"), "作物輸出格裡別的種子不算");
            Check(!Rules.IsHydroreedSeedItem(null), "識別值是 null 不算");

            // 種類的下拉：選項（英文，存進設定檔）、預設 Off、鍵與文字 key
            Eq(string.Join("|", Rules.HydroponicKinds), "Off|Hydroreed|Hydroreed (incl. harvested)|Pinned|All", "種類下拉的選項與順序（Pinned 在 harvested 和 All 中間）");
            Eq(Rules.HydroponicPinned, "Pinned", "Pinned 的字面（存進設定檔，發布後不改）");
            Eq(Rules.HydroponicKindDefault, "Off", "種類預設 Off");
            Check(Rules.HydroponicKinds.Contains(Rules.HydroponicKindDefault), "種類的預設值在選項裡");
            Eq(Rules.HydroponicKinds.Distinct().Count(), Rules.HydroponicKinds.Length, "種類的選項不重複");
            Eq(Rules.HydroponicKindConfigKey, "SourceHydroponics", "種類的設定鍵");
            Eq(Rules.HydroponicKindLabelKey, "cfg_src_hydroponic", "種類的文字 key");
            Eq(Rules.HydroponicKindTipKey, Rules.HydroponicKindLabelKey + "_tip", "種類說明的 key 是名稱加 _tip");
            // 最低水質的下拉：選項、預設基礎水以上
            Eq(string.Join("|", Rules.HydroponicQualities), "Basewater or better|High-Quality Water or better|Pure Water", "最低水質下拉的選項與順序");
            Eq(Rules.HydroponicQualityDefault, "Basewater or better", "最低水質預設基礎水以上");
            Check(Rules.HydroponicQualities.Contains(Rules.HydroponicQualityDefault), "最低水質的預設值在選項裡");
            Eq(Rules.HydroponicQualities.Distinct().Count(), Rules.HydroponicQualities.Length, "最低水質的選項不重複");
            Eq(Rules.HydroponicQualityConfigKey, "HydroponicMinQuality", "最低水質的設定鍵");
            Eq(Rules.HydroponicQualityLabelKey, "cfg_src_hydroponic_quality", "最低水質的文字 key");
            Eq(Rules.HydroponicQualityTipKey, Rules.HydroponicQualityLabelKey + "_tip", "最低水質說明的 key 是名稱加 _tip");
            Check(Rules.HydroponicKindConfigKey.All(char.IsLetter) && Rules.HydroponicQualityConfigKey.All(char.IsLetter), "兩個設定鍵只有英文字母");
            Check(Rules.HydroponicKindConfigKey != "SourceHydroreed" && Rules.HydroponicKindLabelKey != "cfg_src_hydroreed", "舊的單一下拉的鍵換掉了");
            Eq(Rules.HydroponicSettingAfter, Rules.Source.Purifier, "兩個下拉放在「收淨水器」後面");
            Check(Rules.Switches.Any(s => s.Source == Rules.HydroponicSettingAfter), "「收淨水器」在 Water sources 段落裡（下拉跟著它定義）");

            // 不認得的值：種類當 Off、最低水質當預設
            foreach (var k in Rules.HydroponicKinds) Eq(Rules.HydroponicKindOf(k), k, $"種類「{k}」照原樣");
            foreach (var bad in new[] { null, "", "off", "hydroreed", "All ", "Basewater or better", "SourceHydroreed", "pinned", "Pin" })
                Eq(Rules.HydroponicKindOf(bad), "Off", $"不認得的種類「{bad ?? "null"}」當 Off");
            foreach (var q in Rules.HydroponicQualities) Eq(Rules.HydroponicQualityOf(q), q, $"最低水質「{q}」照原樣");
            foreach (var bad in new[] { null, "", "Off", "pure water", "Hydroreed" })
                Eq(Rules.HydroponicQualityOf(bad), "Basewater or better", $"不認得的最低水質「{bad ?? "null"}」當預設");
            // 開沒開：種類不是 Off
            Check(!Rules.HydroponicOn("Off"), "Off：沒開");
            Check(Rules.HydroponicOn("Hydroreed") && Rules.HydroponicOn("Hydroreed (incl. harvested)") && Rules.HydroponicOn("All"), "Off 以外：開");
            Check(Rules.HydroponicOn("Pinned"), "Pinned：開");
            Check(!Rules.HydroponicOn(null) && !Rules.HydroponicOn("garbage"), "不認得的種類：沒開");
            Check(!Rules.HydroponicOn(Rules.HydroponicKindDefault), "預設沒開");

            // 種類 × 種子格的情形 × 水格的容器有沒有固定：種著蘆葦、種別的、空著＋作物輸出有蘆葦種子、空著＋沒有、讀不到（null），
            // 每種各一個沒固定、一個有固定。Pinned 只看固定、不看作物；其他種類不看固定（waterPinned 只在 Pinned 時有作用）
            var cases = new (string what, string plant, bool output, bool pinned)[]
            {
                ("種著水培蘆葦", "hydroreed_seed", false, false),
                ("種別的作物", "nutrifruit_seed", false, false),
                ("空著、作物輸出有水培蘆葦種子", "", true, false),
                ("空著、作物輸出沒有", "", false, false),
                ("讀不到種子格", null, false, false),
                ("種著水培蘆葦、水格的容器有固定", "hydroreed_seed", false, true),
                ("種別的作物、水格的容器有固定", "nutrifruit_seed", false, true),
                ("空著、作物輸出有水培蘆葦種子、水格的容器有固定", "", true, true),
                ("空著、作物輸出沒有、水格的容器有固定", "", false, true),
                ("讀不到種子格、水格的容器有固定", null, false, true),
            };
            var truth = new Dictionary<string, bool[]>
            {
                ["Off"] = new[] { false, false, false, false, false, false, false, false, false, false },
                ["Hydroreed"] = new[] { true, false, false, false, false, true, false, false, false, false },
                ["Hydroreed (incl. harvested)"] = new[] { true, false, true, false, false, true, false, true, false, false },
                ["Pinned"] = new[] { false, false, false, false, false, true, true, true, true, true },
                ["All"] = new[] { true, true, true, true, true, true, true, true, true, true },
                ["garbage"] = new[] { false, false, false, false, false, false, false, false, false, false },
            };
            Check(Rules.HydroponicKinds.All(truth.ContainsKey), "每個種類都在真值表裡");
            foreach (var kv in truth)
                for (int i = 0; i < cases.Length; i++)
                    Eq(Rules.HydroponicQualifies(kv.Key, cases[i].plant, cases[i].output, cases[i].pinned), kv.Value[i], $"種類「{kv.Key}」、{cases[i].what}");
            // 種著東西時作物輸出格的內容不影響（Scan 也不會去讀）
            Check(!Rules.HydroponicQualifies("Hydroreed (incl. harvested)", "nutrifruit_seed", true, false), "種別的作物、作物輸出有蘆葦種子：還是不算");
            Check(!Rules.HydroponicQualifies("Hydroreed", "", true, false), "種類 Hydroreed：空著、作物輸出有蘆葦種子也不算");
            // Pinned：固定＝算（種什麼都算）、沒固定＝不算（就算種著蘆葦）；水格沒有水容器時 Scan 傳 false，不算
            Check(!Rules.HydroponicQualifies("Pinned", "hydroreed_seed", false, false), "Pinned：種著水培蘆葦、沒固定，不算");
            Check(!Rules.HydroponicQualifies("Pinned", "hydroreed_seed", true, false), "Pinned：種著蘆葦、作物輸出也有種子、沒固定，還是不算");
            Check(Rules.HydroponicQualifies("Pinned", "", false, true), "Pinned：空著、有固定，算");
            // 其他種類不受 waterPinned 影響
            Check(!Rules.HydroponicQualifies("Hydroreed", "nutrifruit_seed", false, true), "Hydroreed：沒種蘆葦，有固定也不算");
            Check(!Rules.HydroponicQualifies("Off", "hydroreed_seed", false, true), "Off：有固定也不算");
            Check(Rules.HydroponicQualifies("All", "nutrifruit_seed", false, false) && Rules.HydroponicQualifies("All", "nutrifruit_seed", false, true), "All：不管固定都算");
            // 什麼時候看水格的固定：只有 Pinned（Scan 這時才先讀水格、不讀種子格）
            Check(Rules.HydroponicByPin("Pinned"), "Pinned：看水格的容器有沒有固定");
            foreach (var k in new[] { "Off", "Hydroreed", "Hydroreed (incl. harvested)", "All", "garbage", null, "pinned" })
                Check(!Rules.HydroponicByPin(k), $"種類「{k ?? "null"}」：不看固定");
            // 什麼時候才讀作物輸出格：只有 incl. harvested 而且種子格空著
            Check(Rules.HydroponicNeedsOutput("Hydroreed (incl. harvested)", ""), "incl. harvested、空著：讀作物輸出");
            Check(!Rules.HydroponicNeedsOutput("Hydroreed (incl. harvested)", "hydroreed_seed"), "incl. harvested、種著：不讀");
            Check(!Rules.HydroponicNeedsOutput("Hydroreed (incl. harvested)", "nutrifruit_seed"), "incl. harvested、種別的：不讀");
            Check(!Rules.HydroponicNeedsOutput("Hydroreed (incl. harvested)", null), "incl. harvested、讀不到種子格：不讀");
            foreach (var k in new[] { "Off", "Hydroreed", "Pinned", "All", "garbage" })
                Check(!Rules.HydroponicNeedsOutput(k, ""), $"種類「{k}」、空著：不讀作物輸出");

            // 種子格讀到的東西 → 植物 ID（Rules.SeedPlantIdOf，GPT 審查 2026-12-05-0550-full #3）：只有格子讀得到、裡面沒有物品才是空著（""）；
            // 格子讀不到、放的物品沒有植物 ID 都是 null（以前 GetPlantId 回傳空字串，被當成空著）
            Eq(Rules.SeedPlantIdOf(true, false, null), "", "讀得到、沒有物品：空著");
            Eq(Rules.SeedPlantIdOf(true, false, ""), "", "讀得到、沒有物品（植物 ID 傳空字串也一樣）：空著");
            Eq(Rules.SeedPlantIdOf(true, true, "hydroreed_seed"), "hydroreed_seed", "種著水培蘆葦：植物 ID");
            Eq(Rules.SeedPlantIdOf(true, true, "nutrifruit_seed"), "nutrifruit_seed", "種著別的：植物 ID");
            Eq(Rules.SeedPlantIdOf(true, true, ""), null, "有物品、沒有植物 ID：讀不到");
            Eq(Rules.SeedPlantIdOf(true, true, null), null, "有物品、植物 ID 是 null：讀不到");
            Eq(Rules.SeedPlantIdOf(false, false, null), null, "格子不是 GameSlotInventory：讀不到");
            Eq(Rules.SeedPlantIdOf(false, true, "hydroreed_seed"), null, "格子讀不到時不管其他參數：讀不到");
            // 接到 HydroponicQualifies：正常空著的種子格照舊能認「收成後空著＋作物輸出有種子」；讀不到與沒有植物 ID 的只有 All 算
            string empty = Rules.SeedPlantIdOf(true, false, null), unreadable = Rules.SeedPlantIdOf(false, false, null), noId = Rules.SeedPlantIdOf(true, true, "");
            Check(Rules.HydroponicNeedsOutput("Hydroreed (incl. harvested)", empty), "空著：incl. harvested 會讀作物輸出");
            Check(Rules.HydroponicQualifies("Hydroreed (incl. harvested)", empty, true, false), "空著＋作物輸出有蘆葦種子：incl. harvested 算");
            Check(!Rules.HydroponicQualifies("Hydroreed (incl. harvested)", empty, false, false), "空著＋作物輸出沒有：incl. harvested 不算");
            foreach (var (what, plant) in new[] { ("格子讀不到", unreadable), ("物品沒有植物 ID", noId) })
            {
                Check(!Rules.HydroponicNeedsOutput("Hydroreed (incl. harvested)", plant), $"{what}：不讀作物輸出");
                Check(!Rules.HydroponicQualifies("Hydroreed", plant, true, false), $"{what}：Hydroreed 不算");
                Check(!Rules.HydroponicQualifies("Hydroreed (incl. harvested)", plant, true, false), $"{what}、作物輸出有蘆葦種子：incl. harvested 不算");
                Check(Rules.HydroponicQualifies("All", plant, false, false), $"{what}：All 算");
            }

            // 最低水質 → 門檻
            Eq(Rules.HydroponicMinPurity("Basewater or better"), Rules.PurityBase, "基礎水以上");
            Eq(Rules.HydroponicMinPurity("High-Quality Water or better"), Rules.PurityHighQuality, "優質水以上");
            Eq(Rules.HydroponicMinPurity("Pure Water"), Rules.PurityPure, "純水");
            Eq(Rules.HydroponicMinPurity(null), Rules.PurityBase, "null 當預設（基礎水以上）");
            Eq(Rules.HydroponicMinPurity("Off"), Rules.PurityBase, "不認得的值（舊下拉的 Off）當預設");
            Eq(Rules.HydroponicMinPurity("basewater or better"), Rules.PurityBase, "不認得的值（大小寫不同）當預設");
            Check(Rules.HydroponicQualities.All(q => Rules.HydroponicMinPurity(q) > Rules.PurityGhost), "每個選項的門檻都在幽靈水以上");

            // 最低水質 × 水種：四種水各取一個典型的水質（Off 以外的種類都用同一個門檻）
            var waters = new[] { ("Ghostwater", 9700), ("Basewater", 9850), ("High Quality Water", 9950), ("Pure Water", 9995) };
            string Of(int purity, string quality) => Rules.HydroponicGrade(purity, Rules.HydroponicMinPurity(quality))?.Id ?? "（不收）";
            var expected = new Dictionary<string, string[]>
            {
                // 每個選項下四種水的結果（幽靈水、基礎水、優質水、純水）
                ["Basewater or better"] = new[] { "（不收）", "Basewater", "High Quality Water", "Pure Water" },
                ["High-Quality Water or better"] = new[] { "（不收）", "（不收）", "High Quality Water", "Pure Water" },
                ["Pure Water"] = new[] { "（不收）", "（不收）", "（不收）", "Pure Water" },
            };
            foreach (var q in Rules.HydroponicQualities)
                for (int i = 0; i < waters.Length; i++)
                    Eq(Of(waters[i].Item2, q), expected[q][i], $"最低水質「{q}」時 {waters[i].Item1}（{waters[i].Item2}）");
            foreach (var q in Rules.HydroponicQualities)
            {
                Eq(Of(9000, q), "（不收）", $"最低水質「{q}」時鐵鏽水不收");
                Eq(Of(0, q), "（不收）", $"最低水質「{q}」時空的不收");
                Eq(Of(Rules.PurityGhost, q), "（不收）", $"最低水質「{q}」時幽靈水（9600）不收");
            }
            // 邊界：剛好到門檻
            Eq(Of(Rules.PurityBase, "Basewater or better"), "Basewater", "剛好 9800：基礎水以上收");
            Eq(Of(Rules.PurityBase - 1, "Basewater or better"), "（不收）", "9799（幽靈水）：基礎水以上不收");
            Eq(Of(Rules.PurityHighQuality - 1, "High-Quality Water or better"), "（不收）", "9899（基礎水）：優質水以上不收");
            Eq(Of(Rules.PurityHighQuality, "High-Quality Water or better"), "High Quality Water", "剛好 9900：優質水以上收");
            Eq(Of(Rules.PurityPure, "Pure Water"), "Pure Water", "剛好 9990：純水收");
            Eq(Of(10000, "Pure Water"), "Pure Water", "10000：純水收");
            // 幽靈水永遠不算（就算門檻被寫成幽靈水或更低）
            Eq(Rules.HydroponicGrade(9700, Rules.PurityGhost)?.Id ?? "（不收）", "（不收）", "門檻是幽靈水時幽靈水也不算");
            Eq(Rules.HydroponicGrade(9700, 1)?.Id ?? "（不收）", "（不收）", "門檻很低時幽靈水也不算");
            Eq(Rules.HydroponicGrade(9850, 0)?.Id ?? "（不收）", "（不收）", "門檻是 0 當不收（保險）");
            Eq(Rules.HydroponicGrade(9850, -1)?.Id ?? "（不收）", "（不收）", "門檻是負數當不收（保險）");
            // 到門檻時和一般水源算的水種一樣（按鈕不會因為來源不同而對到別的水）
            foreach (var (_, purity) in waters)
                if (Rules.HydroponicGrade(purity, Rules.PurityBase) is Rules.Grade g)
                    Check(ReferenceEquals(g, Rules.GradeOf(purity)), $"水質 {purity}：水培系統算的水種和 GradeOf 一樣");
        }

        /// <summary>
        /// 水容器歸哪一層（Rules.LayerOf）：自動售水機 ＞ 水塔的蓄水箱 ＞ 淨水塔的淨水壺 ＞ 水分收集器的容器格 ＞ 淨水器的容器格 ＞ 冰箱 ＞
        /// 水培系統的水格 ＞ 蒸發器的餾出液格 ＞ 其他機器裡（不收）＞ 櫃台上（不收）＞ 垃圾桶 ＞ 展示櫃 ＞ 物品欄。Where 的布林照 WaterSources.Scan 實際會同時成立的組合給
        /// （例如容器格裡的容器也在那台機器的子孫裡，售水機裡的也在售水機本身的子孫裡）。
        /// </summary>
        static void Layers()
        {
            string Of(Rules.Where w, bool fountainOn)
            {
                var layer = Rules.LayerOf(w, fountainOn, out var skip);
                if (layer == null) return "不收：" + skip;
                Check(skip == null, $"歸到 {layer} 時沒有不收的理由");
                return layer.ToString();
            }
            string Skip(string why) => "不收：" + why;

            // 物品欄：什麼都不在
            Eq(Of(new Rules.Where(), false), "Inventory", "什麼都不在：物品欄");
            Eq(Of(new Rules.Where(), true), "Inventory", "什麼都不在（售水機開著也一樣）：物品欄");

            // 水分收集器、淨水器的容器格（也在那台機器的子孫裡）、冰箱兩區
            var farmSlot = new Rules.Where { InFarmSlot = true, InMachine = true, InMachineButFountain = true };
            var purifierSlot = new Rules.Where { InPurifierSlot = true, InMachine = true, InMachineButFountain = true };
            var fridge = new Rules.Where { InFridge = true, InMachine = true, InMachineButFountain = true };
            Eq(Of(farmSlot, false), "MoistureFarm", "水分收集器容器格裡的：水分收集器那層");
            Eq(Of(purifierSlot, false), "Purifier", "淨水器容器格裡的：淨水器那層");
            Eq(Of(fridge, false), "Fridge", "冰箱裡的：冰箱那層");
            // 不看開關：水分收集器的開關關著、物品欄開著時，容器格裡的照樣歸水分收集器（呼叫的一方再看開關，不會掉到物品欄被收走）
            Eq(Of(farmSlot, true), "MoistureFarm", "水分收集器容器格裡的不看開關，不會掉到物品欄");
            Eq(Rules.LayerOf(farmSlot, false, out _) == Rules.Source.Inventory, false, "水分收集器容器格裡的不是物品欄");

            // 自動售水機（外層優先）
            var fountainDirect = new Rules.Where { InFountain = true, InMachine = true };
            var fountainFarm = new Rules.Where { InFountain = true, InFarmSlot = true, InMachine = true, InMachineButFountain = true };
            var fountainPurifier = new Rules.Where { InFountain = true, InPurifierSlot = true, InMachine = true, InMachineButFountain = true };
            var fountainOther = new Rules.Where { InFountain = true, InMachine = true, InMachineButFountain = true };
            Eq(Of(fountainDirect, true), "VendingFountain", "售水機開著：直接放在水箱的算自動售水機");
            Eq(Of(fountainFarm, true), "VendingFountain", "售水機開著：裡面的水分收集器容器算自動售水機（不看水分收集器的開關）");
            Eq(Of(fountainPurifier, true), "VendingFountain", "售水機開著：裡面的淨水器容器算自動售水機");
            Eq(Of(fountainOther, true), Skip(Rules.SkipFountainMachine), "售水機開著：裡面其他機器裡的不收");
            Eq(Of(fountainOther with { OnCounter = true, InShowcase = true }, true), Skip(Rules.SkipFountainMachine),
                "售水機裡其他機器裡的不收（其他布林不影響）");
            foreach (var (w, what) in new[] { (fountainDirect, "直接放的"), (fountainFarm, "水分收集器容器"), (fountainPurifier, "淨水器容器"), (fountainOther, "其他機器裡的") })
                Eq(Of(w, false), Skip(Rules.SkipFountainOff), $"售水機關著：{what}不收");
            // 售水機裡只算「售水機本身以外的機器」：只在售水機本身的子孫裡（InMachine）不算其他機器
            Eq(Of(new Rules.Where { InFountain = true, InMachine = true, InMachineButFountain = false }, true), "VendingFountain",
                "售水機裡只看售水機本身以外的機器（InMachineButFountain）");

            // 其他機器裡：不收，就算也在櫃台上、展示櫃、垃圾桶裡
            var otherMachine = new Rules.Where { InMachine = true, InMachineButFountain = true };
            Eq(Of(otherMachine, true), Skip(Rules.SkipOtherMachine), "其他機器裡的不收");
            Eq(Of(otherMachine with { OnCounter = true }, true), Skip(Rules.SkipOtherMachine), "櫃台上的其他機器裡的：照其他機器不收");
            Eq(Of(otherMachine with { InShowcase = true }, true), Skip(Rules.SkipOtherMachine), "展示櫃裡的其他機器裡的：不收");
            Eq(Of(otherMachine with { InTrash = true }, true), Skip(Rules.SkipOtherMachine), "垃圾桶裡的其他機器裡的：不收");
            // 不在售水機裡時看的是 InMachine（所有機器的子孫），不是 InMachineButFountain
            Eq(Of(new Rules.Where { InMachine = true }, true), Skip(Rules.SkipOtherMachine), "不在售水機裡時看所有機器的子孫");

            // 櫃台上：不收，但櫃台上的機器照機器那層
            Eq(Of(new Rules.Where { OnCounter = true }, true), Skip(Rules.SkipCounter), "櫃台上的不收");
            Eq(Of(new Rules.Where { OnCounter = true, InShowcase = true, InTrash = true }, true), Skip(Rules.SkipCounter), "櫃台排在垃圾桶、展示櫃前面");
            Eq(Of(farmSlot with { OnCounter = true }, true), "MoistureFarm", "櫃台上的水分收集器容器格裡的：水分收集器那層");
            Eq(Of(purifierSlot with { OnCounter = true }, true), "Purifier", "櫃台上的淨水器容器格裡的：淨水器那層");
            Eq(Of(fridge with { OnCounter = true }, true), "Fridge", "櫃台上的冰箱裡的：冰箱那層");

            // 垃圾桶、展示櫃：直接放的歸那層，放在裡面的機器照機器那層
            Eq(Of(new Rules.Where { InTrash = true }, true), "TrashCan", "垃圾桶裡的：垃圾桶");
            Eq(Of(new Rules.Where { InShowcase = true }, true), "DisplayCase", "展示櫃裡的：展示櫃");
            Eq(Of(new Rules.Where { InTrash = true, InShowcase = true }, true), "TrashCan", "垃圾桶排在展示櫃前面");
            Eq(Of(farmSlot with { InShowcase = true }, true), "MoistureFarm", "展示櫃裡的水分收集器容器：水分收集器那層");
            Eq(Of(purifierSlot with { InTrash = true }, true), "Purifier", "垃圾桶裡的淨水器容器：淨水器那層");
            Eq(Of(fridge with { InShowcase = true }, true), "Fridge", "展示櫃裡的冰箱裡的：冰箱那層");

            // 水塔：塔裡的蓄水箱也在塔（機器）的子孫裡；塔放在櫃台上、展示櫃、垃圾桶裡時照機器那層，蓄水箱還是水塔
            var tank = new Rules.Where { InTowerTank = true, InMachine = true, InMachineButFountain = true };
            Eq(Of(tank, false), "WaterTower", "塔裡的蓄水箱：水塔那層");
            Eq(Of(tank, true), "WaterTower", "塔裡的蓄水箱（售水機的開關不影響）：水塔那層");
            Eq(Of(tank with { OnCounter = true }, true), "WaterTower", "櫃台上的塔裡的蓄水箱：水塔那層");
            Eq(Of(tank with { InShowcase = true }, true), "WaterTower", "展示櫃裡的塔裡的蓄水箱：水塔那層");
            Eq(Of(tank with { InTrash = true }, true), "WaterTower", "垃圾桶裡的塔裡的蓄水箱：水塔那層");
            Eq(Of(tank with { InFarmSlot = true, InPurifierSlot = true, InFridge = true }, true), "WaterTower", "水塔排在水分收集器、淨水器、冰箱前面");
            // 塔裡不是蓄水箱的（取水槽、濾芯格裡的容器）：在其他機器裡，不收（水塔Plus 的取水槽 2.1.0 會被當成物品欄，一起修掉）
            var towerOther = new Rules.Where { InMachine = true, InMachineButFountain = true };
            Eq(Of(towerOther, true), Skip(Rules.SkipOtherMachine), "塔的取水槽、濾芯格裡的容器：在其他機器裡，不收");
            Eq(Of(towerOther with { OnCounter = true }, true), Skip(Rules.SkipOtherMachine), "櫃台上的塔的取水槽裡的：照其他機器不收");
            // 塔工作區裡的水分收集器、淨水器自己的容器：照它們自己那層（2.1.0 就是這樣）
            Eq(Of(farmSlot, true), "MoistureFarm", "塔工作區裡水分收集器的容器：水分收集器那層");
            Eq(Of(purifierSlot, true), "Purifier", "塔工作區裡淨水器的容器：淨水器那層");
            // 塔的子孫裡的蓄水箱算不算這座塔的（Rules.IsTowerTank）：最近的上層物品是塔才算，找不到時照算。
            // 塔外面單獨的蓄水箱（F9 生出來的）根本不在塔的子孫裡，Scan 不會問這個，照一般水容器歸層；那段要碰遊戲的物品，只能實機測
            Check(Rules.IsTowerTank(true, true), "上層物品是這座塔（蓄水箱格、取水槽）：算塔的蓄水箱");
            Check(!Rules.IsTowerTank(true, false), "上層物品是別台機器（塔工作區裡水分收集器的容器格）：不算塔的蓄水箱");
            Check(Rules.IsTowerTank(false, false), "找不到上層物品：照算，免得整座塔收不到");
            // 不算塔的蓄水箱時 Scan 不設 InTowerTank，備用蓄水箱照它所在的容器格歸層
            Eq(Of(farmSlot, true), "MoistureFarm", "塔工作區裡水分收集器容器格裡的備用蓄水箱：水分收集器那層");
            // 自動售水機仍是最外層（塔放不進售水機，這裡只確認順序照寫的）
            Eq(Of(tank with { InFountain = true }, false), Skip(Rules.SkipFountainOff), "自動售水機排在水塔前面");

            // 淨水塔：塔裡的淨水壺也在塔（機器）的子孫裡；塔放在其他機器裡、櫃台上、展示櫃、垃圾桶裡時淨水壺還是淨水塔
            var jug = new Rules.Where { InPurifyTowerJug = true, InMachine = true, InMachineButFountain = true };
            Eq(Of(jug, false), "PurifyTower", "淨水塔裡的淨水壺：淨水塔那層");
            Eq(Of(jug, true), "PurifyTower", "淨水塔裡的淨水壺（售水機的開關不影響）：淨水塔那層");
            Eq(Of(jug with { OnCounter = true }, true), "PurifyTower", "櫃台上的淨水塔裡的淨水壺：淨水塔那層（機器優先）");
            Eq(Of(jug with { InShowcase = true }, true), "PurifyTower", "展示櫃裡的淨水塔裡的淨水壺：淨水塔那層");
            Eq(Of(jug with { InTrash = true }, true), "PurifyTower", "垃圾桶裡的淨水塔裡的淨水壺：淨水塔那層");
            Eq(Of(jug with { InShowcase = true, OnCounter = true, InTrash = true }, true), "PurifyTower", "淨水壺排在櫃台、垃圾桶、展示櫃前面");
            Eq(Of(jug with { InFarmSlot = true, InPurifierSlot = true, InFridge = true, InHydroponicSlot = true, InEvaporatorSlot = true }, true), "PurifyTower",
                "淨水塔排在水分收集器、淨水器、冰箱、水培系統、蒸發器前面（只確認順序照寫的）");
            Eq(Of(jug with { InTowerTank = true }, true), "WaterTower", "水塔的蓄水箱排在淨水壺前面（只確認順序照寫的）");
            // 自動售水機那層照舊優先（塔放不進售水機，這裡只確認順序照寫的）
            Eq(Of(jug with { InFountain = true }, false), Skip(Rules.SkipFountainOff), "自動售水機排在淨水塔前面（售水機關著）");
            Eq(Of(jug with { InFountain = true }, true), Skip(Rules.SkipFountainMachine), "自動售水機排在淨水塔前面（售水機開著，裡面其他機器裡的不收）");
            // 待淨化壺、取水槽、工作區裡直接放的容器、工作區淨水器的容器格（淨水器不記進 InPurifierSlot）：在其他機器裡，不收
            var purifyTowerOther = new Rules.Where { InMachine = true, InMachineButFountain = true };
            Eq(Of(purifyTowerOther, true), Skip(Rules.SkipOtherMachine), "淨水塔的待淨化壺、取水槽、工作區的容器與淨水器的容器格：在其他機器裡，不收");
            Eq(Of(purifyTowerOther with { OnCounter = true }, true), Skip(Rules.SkipOtherMachine), "櫃台上的淨水塔裡其他的容器：照其他機器不收");
            Eq(Of(purifyTowerOther with { InShowcase = true }, true), Skip(Rules.SkipOtherMachine), "展示櫃裡的淨水塔裡其他的容器：照其他機器不收");
            // 工作區的淨水器不收是 Scan 不把它的容器記進 InPurifierSlot，在碰遊戲的那一半，離線測不到，由實機測試確認

            // 水培系統：符合種類的水培系統，水格裡的容器（也在水培的子孫裡）歸水培系統那層；
            // 不符合種類的（種類是 Off 時全部）、水格以外的格子 Scan 不設 InHydroponicSlot，照舊是「其他機器裡」
            var hydro = new Rules.Where { InHydroponicSlot = true, InMachine = true, InMachineButFountain = true };
            Eq(Of(hydro, false), "Hydroponic", "水培系統水格裡的：水培系統那層");
            Eq(Of(hydro, true), "Hydroponic", "水培系統水格裡的（售水機的開關不影響）：水培系統那層");
            Eq(Of(hydro with { OnCounter = true }, true), "Hydroponic", "櫃台上的水培系統水格裡的：水培系統那層（機器優先）");
            Eq(Of(hydro with { InShowcase = true }, true), "Hydroponic", "展示櫃裡的水培系統水格裡的：水培系統那層");
            Eq(Of(hydro with { InTrash = true }, true), "Hydroponic", "垃圾桶裡的水培系統水格裡的：水培系統那層");
            Eq(Of(otherMachine, true), Skip(Rules.SkipOtherMachine), "不符合種類的水培水格裡的（不設 InHydroponicSlot）：在其他機器裡，不收");
            Eq(Of(hydro with { InFountain = true }, true), Skip(Rules.SkipFountainMachine), "自動售水機排在水培系統前面（售水機裡的其他機器不收）");
            Eq(Of(hydro with { InFountain = true }, false), Skip(Rules.SkipFountainOff), "售水機關著：裡面的不收");
            Eq(Of(hydro with { InFridge = true }, true), "Fridge", "冰箱排在水培系統前面（只確認順序照寫的）");
            Eq(Of(hydro with { InTowerTank = true }, true), "WaterTower", "水塔排在水培系統前面（只確認順序照寫的）");

            // 蒸發器：餾出液格裡的容器（也在蒸發器的子孫裡）歸蒸發器那層；
            // 輸入格（容器格）裡的 Scan 不設 InEvaporatorSlot，照舊是「其他機器裡」
            var still = new Rules.Where { InEvaporatorSlot = true, InMachine = true, InMachineButFountain = true };
            Eq(Of(still, false), "Evaporator", "蒸發器餾出液格裡的：蒸發器那層");
            Eq(Of(still, true), "Evaporator", "蒸發器餾出液格裡的（售水機的開關不影響）：蒸發器那層");
            Eq(Of(still with { OnCounter = true }, true), "Evaporator", "櫃台上的蒸發器餾出液格裡的：蒸發器那層（機器優先）");
            Eq(Of(still with { InShowcase = true }, true), "Evaporator", "展示櫃裡的蒸發器餾出液格裡的：蒸發器那層");
            Eq(Of(still with { InTrash = true }, true), "Evaporator", "垃圾桶裡的蒸發器餾出液格裡的：蒸發器那層");
            Eq(Of(otherMachine, true), Skip(Rules.SkipOtherMachine), "蒸發器輸入格裡的（不設 InEvaporatorSlot）：在其他機器裡，不收");
            Eq(Of(otherMachine with { OnCounter = true }, true), Skip(Rules.SkipOtherMachine), "櫃台上的蒸發器輸入格裡的：照其他機器不收");
            Eq(Of(still with { InFountain = true }, true), Skip(Rules.SkipFountainMachine), "自動售水機排在蒸發器前面（售水機裡的其他機器不收）");
            Eq(Of(still with { InFountain = true }, false), Skip(Rules.SkipFountainOff), "售水機關著：裡面的不收");
            Eq(Of(still with { InHydroponicSlot = true }, true), "Hydroponic", "水培系統排在蒸發器前面（只確認順序照寫的）");
            Eq(Of(still with { InFridge = true }, true), "Fridge", "冰箱排在蒸發器前面（只確認順序照寫的）");
            Eq(Of(still with { InPurifierSlot = true }, true), "Purifier", "淨水器排在蒸發器前面（只確認順序照寫的）");

            // 機器那幾層之間的優先順序（同一個容器不會同時在兩台機器的容器格，這裡只確認順序照寫的）
            Eq(Of(new Rules.Where { InFarmSlot = true, InPurifierSlot = true, InFridge = true, InMachine = true }, true), "MoistureFarm", "水分收集器 ＞ 淨水器 ＞ 冰箱");
            Eq(Of(new Rules.Where { InPurifierSlot = true, InFridge = true, InMachine = true }, true), "Purifier", "淨水器 ＞ 冰箱");

            // 不收的理由不重複、不是空的（除錯 log 分得出來）
            var reasons = new[] { Rules.SkipFountainOff, Rules.SkipFountainMachine, Rules.SkipOtherMachine, Rules.SkipCounter };
            Eq(reasons.Distinct().Count(), reasons.Length, "不收的理由不重複");
            Check(reasons.All(r => !string.IsNullOrWhiteSpace(r)), "不收的理由不是空的");
        }

        /// <summary>
        /// 水源總數（Rules.SourceCount）：只算開著的；機器算台數（水塔、淨水塔算座數、水培系統算符合種類的台數、蒸發器算台數）、自動售水機有就算 1、
        /// 物品欄／展示櫃／垃圾桶算水容器個數。
        /// </summary>
        static void SourceCounting()
        {
            // 參數：水分收集器 3 台、淨水器 2 台、水塔 8 座、淨水塔 11 座、水培系統 7 台、蒸發器 9 台、冰箱 1 台、有售水機、物品欄 4 個、展示櫃 5 個、垃圾桶 6 個
            int Count(Func<Rules.Source, bool> isOn, bool hasFountain = true) => Rules.SourceCount(3, 2, 8, 11, 7, 9, 1, hasFountain, 4, 5, 6, isOn);
            Func<Rules.Source, bool> Only(params Rules.Source[] on) => s => on.Contains(s);

            Eq(Count(_ => false), 0, "全關是 0");
            Eq(Count(_ => true), 3 + 2 + 8 + 11 + 7 + 9 + 1 + 1 + 4 + 5 + 6, "全開：每種都算");
            Eq(Count(Only(Rules.Source.MoistureFarm)), 3, "只開水分收集器：算台數");
            Eq(Count(s => s != Rules.Source.MoistureFarm), 2 + 8 + 11 + 7 + 9 + 1 + 1 + 4 + 5 + 6, "水分收集器的開關關著：不算它的台數");
            Eq(Count(Only(Rules.Source.Purifier)), 2, "只開淨水器：算台數");
            Eq(Count(Only(Rules.Source.WaterTower)), 8, "只開水塔：算座數");
            Eq(Count(s => s != Rules.Source.WaterTower), 3 + 2 + 11 + 7 + 9 + 1 + 1 + 4 + 5 + 6, "水塔的開關關著：不算它的座數");
            Eq(Rules.SourceCount(0, 0, 1, 0, 0, 0, 0, false, 0, 0, 0, Only(Rules.Source.WaterTower)), 1, "只有一座塔（開著）：1，按鈕寫水量");
            Eq(Rules.SourceCount(0, 0, 1, 0, 0, 0, 0, false, 0, 0, 0, _ => false), 0, "只有一座塔但開關關著：0，按鈕寫沒有水源");
            // 淨水塔：開關開著時一座算 1，不管淨水壺有沒有水；關著不算；和水塔的開關各算各的
            Eq(Count(Only(Rules.Source.PurifyTower)), 11, "只開淨水塔：算座數");
            Eq(Count(s => s != Rules.Source.PurifyTower), 3 + 2 + 8 + 7 + 9 + 1 + 1 + 4 + 5 + 6, "淨水塔的開關關著：不算它的座數");
            Eq(Count(Only(Rules.Source.WaterTower, Rules.Source.PurifyTower)), 8 + 11, "兩個 mod 水源都開：座數相加");
            Eq(Rules.SourceCount(0, 0, 0, 1, 0, 0, 0, false, 0, 0, 0, Only(Rules.Source.PurifyTower)), 1, "只有一座淨水塔（開著）：1，按鈕寫水量");
            Eq(Rules.SourceCount(0, 0, 0, 1, 0, 0, 0, false, 0, 0, 0, _ => false), 0, "只有一座淨水塔但開關關著：0，按鈕寫沒有水源");
            Eq(Rules.SourceCount(0, 0, 0, 1, 0, 0, 0, false, 0, 0, 0, Only(Rules.Source.WaterTower)), 0, "只有一座淨水塔、只開水塔的開關：0（不互相影響）");
            Eq(Rules.SourceCount(0, 0, 1, 0, 0, 0, 0, false, 0, 0, 0, Only(Rules.Source.PurifyTower)), 0, "只有一座水塔、只開淨水塔的開關：0（不互相影響）");
            Eq(Count(Only(Rules.Source.Hydroponic)), 7, "只開水培系統：算符合種類的台數");
            Eq(Count(s => s != Rules.Source.Hydroponic), 3 + 2 + 8 + 11 + 9 + 1 + 1 + 4 + 5 + 6, "水培系統的種類是 Off：不算它的台數");
            Eq(Rules.SourceCount(0, 0, 0, 0, 1, 0, 0, false, 0, 0, 0, Only(Rules.Source.Hydroponic)), 1, "只有一台符合的水培系統（種類不是 Off）：1，按鈕寫水量");
            Eq(Rules.SourceCount(0, 0, 0, 0, 1, 0, 0, false, 0, 0, 0, _ => false), 0, "只有一台水培系統但種類是 Off：0，按鈕寫沒有水源");
            // 種類 → 開沒開 → 算不算台數（Settings.IsOn(Hydroponic) 是 Rules.HydroponicOn(種類)）
            foreach (var kind in Rules.HydroponicKinds)
            {
                Func<Rules.Source, bool> isOn = s => s == Rules.Source.Hydroponic && Rules.HydroponicOn(kind);
                Eq(Rules.SourceCount(0, 0, 0, 0, 2, 0, 0, false, 0, 0, 0, isOn), kind == "Off" ? 0 : 2, $"種類「{kind}」：水培系統 2 台算 {(kind == "Off" ? 0 : 2)}");
            }
            Eq(Count(Only(Rules.Source.Evaporator)), 9, "只開蒸發器：算台數");
            Eq(Count(s => s != Rules.Source.Evaporator), 3 + 2 + 8 + 11 + 7 + 1 + 1 + 4 + 5 + 6, "蒸發器的開關關著：不算它的台數");
            Eq(Rules.SourceCount(0, 0, 0, 0, 0, 1, 0, false, 0, 0, 0, Only(Rules.Source.Evaporator)), 1, "只有一台蒸發器（開著）：1，按鈕寫水量");
            Eq(Rules.SourceCount(0, 0, 0, 0, 0, 1, 0, false, 0, 0, 0, _ => false), 0, "只有一台蒸發器但開關關著：0，按鈕寫沒有水源");
            Eq(Count(Only(Rules.Source.Fridge)), 1, "只開冰箱：算台數");
            Eq(Count(Only(Rules.Source.VendingFountain)), 1, "售水機開著而且有機器：算 1");
            Eq(Count(Only(Rules.Source.VendingFountain), hasFountain: false), 0, "售水機開著但還沒有機器：0");
            Eq(Count(_ => true, hasFountain: false), 3 + 2 + 8 + 11 + 7 + 9 + 1 + 4 + 5 + 6, "全開但沒有售水機：不算售水機");
            Eq(Count(Only(Rules.Source.Inventory)), 4, "只開物品欄：算水容器個數");
            Eq(Count(Only(Rules.Source.DisplayCase)), 5, "只開展示櫃：算水容器個數");
            Eq(Count(Only(Rules.Source.TrashCan)), 6, "只開垃圾桶：算水容器個數");
            Eq(Count(Only(Rules.Source.MoistureFarm, Rules.Source.Inventory)), 3 + 4, "水分收集器加物品欄");
            Eq(Rules.SourceCount(0, 0, 0, 0, 0, 0, 0, false, 0, 0, 0, _ => true), 0, "全開但什麼都沒有是 0（按鈕寫沒有水源）");
            Eq(Rules.KindOf(Count(_ => false)), Rules.LabelKind.NoSource, "全關：按鈕寫沒有水源");
            Eq(Rules.KindOf(Rules.SourceCount(0, 0, 0, 0, 0, 0, 0, true, 0, 0, 0, Only(Rules.Source.VendingFountain))), Rules.LabelKind.Amount,
                "只開售水機、有機器：寫水量");
            // 預設：開關照 DefaultOn，水培系統照種類下拉的預設（Off）
            bool DefaultOn(Rules.Source s) => s == Rules.Source.Hydroponic
                ? Rules.HydroponicOn(Rules.HydroponicKindDefault)
                : Rules.AllSwitches.First(x => x.Source == s).DefaultOn;
            Eq(Count(DefaultOn), 3 + 8 + 11, "預設（水分收集器、水塔、淨水塔開，水培系統 Off、蒸發器關）：算水分收集器的台數與兩種塔的座數");
        }

        /// <summary>按鈕文字：樣板來自 Localization 的 button，查不到或寫壞時退回英文。</summary>
        static void Labels()
        {
            const string zh = "收集{0} ({1}ml)";
            const string en = "Collect {0} ({1}ml)";
            Eq(Rules.Label(zh, "幽靈水", 12400), "收集幽靈水 (12400ml)", "中文");
            Eq(Rules.Label(en, "Ghostwater", 12400), "Collect Ghostwater (12400ml)", "英文");
            Eq(Rules.Label(zh, "優質水", 0), "收集優質水 (0ml)", "沒水時照樣顯示 0ml");
            Eq(Rules.Label(zh, "  純水 ", 500), "收集純水 (500ml)", "水名前後的空白去掉");
            Eq(Rules.Label(en, null, 1), "Collect ? (1ml)", "水名查不到也不會出錯");
            Eq(Rules.Label(zh, "   ", 1), "收集? (1ml)", "水名只有空白時用 ?");
            Eq(Rules.Label(null, "Ghostwater", 3), "Collect Ghostwater (3ml)", "樣板是 null：退回英文");
            Eq(Rules.Label("", "Ghostwater", 3), "Collect Ghostwater (3ml)", "樣板是空字串：退回英文");
            Eq(Rules.Label("  ", "Ghostwater", 3), "Collect Ghostwater (3ml)", "樣板只有空白：退回英文");
            Eq(Rules.Label("button", "Ghostwater", 3), "Collect Ghostwater (3ml)", "查不到 key（GetLocalized 回傳 key 本身）：退回英文");
            Eq(Rules.Label("收集{0} ({2}ml)", "幽靈水", 3), "Collect 幽靈水 (3ml)", "樣板的佔位符寫錯：退回英文");
            Eq(Rules.Label("收集{0 ({1}ml)", "幽靈水", 3), "Collect 幽靈水 (3ml)", "樣板的大括號沒關：退回英文");
            Eq(Rules.Label("{1}ml {0}", "Basewater", 7), "7ml Basewater", "樣板可以換順序");

            // 按鈕文字只有兩種：有水源寫水量，一個都沒有（水源開關全關也是）寫沒有水源
            Eq(Enum.GetValues(typeof(Rules.LabelKind)).Length, 2, "按鈕文字只有兩種");
            Eq(Rules.KindOf(3), Rules.LabelKind.Amount, "有水源：寫水量");
            Eq(Rules.KindOf(1), Rules.LabelKind.Amount, "只有一個水源：寫水量");
            Eq(Rules.KindOf(0), Rules.LabelKind.NoSource, "沒有水源：寫沒有水源");
            Eq(Rules.KindOf(-1), Rules.LabelKind.NoSource, "負數當沒有水源");
            Eq(Rules.KeyOf(Rules.LabelKind.Amount), "button", "水量的 key");
            Eq(Rules.KeyOf(Rules.LabelKind.NoSource), "button_no_source", "沒有水源的 key");
            Eq(Rules.Label(Rules.LabelKind.NoSource, "收集{0} (没有水源)", "幽靈水", 0), "收集幽靈水 (没有水源)", "中文：沒有水源");
            Eq(Rules.Label(Rules.LabelKind.NoSource, "button_no_source", "Ghostwater", 0), "Collect Ghostwater (no water sources)",
                "查不到 button_no_source：退回英文");
            Eq(Rules.Label(Rules.LabelKind.NoSource, null, "Ghostwater", 0), "Collect Ghostwater (no water sources)", "沒有水源的樣板是 null：退回英文");
            Eq(Rules.Label(Rules.LabelKind.NoSource, "收集{0 (没有水源)", "幽靈水", 0), "Collect 幽靈水 (no water sources)",
                "沒有水源的樣板大括號沒關：退回英文");
            Eq(Rules.Label(Rules.LabelKind.NoSource, "收集{2}", "幽靈水", 0), "Collect 幽靈水 (no water sources)", "沒有水源的樣板佔位符寫錯：退回英文");
            Eq(Rules.Label(Rules.LabelKind.Amount, "button", "Ghostwater", 5), "Collect Ghostwater (5ml)", "查不到 button（帶 kind 的寫法）：退回英文");
        }

        /// <summary>變灰的條件、份數換算毫升、剩不到 1 毫升算滿。</summary>
        static void Collecting()
        {
            Check(Rules.CanCollect(false, 1), "沒滿、有水：可以按");
            Check(!Rules.CanCollect(true, 12400), "滿了：灰");
            Check(!Rules.CanCollect(false, 0), "集水器都沒水：灰");
            Check(!Rules.CanCollect(true, 0), "滿了又沒水：灰");

            // 0.1.0 實機測試的數字：6 台各自捨去後相加是 17679，先加份數再換算才和實際搬的對得上
            // 先加份數再換算：共 17681500 份 → 17682；各自先捨去再相加是 17679（0.1.0 實機測試的落差）
            Eq(Rules.ToMl(3150400L + 3000700L + 2000000L + 3200500L + 3429600L + 2900300L), 17682, "先加份數再換算毫升");
            // 四捨五入，和正式版水容器的提示框（ToString("F0")）一樣
            Eq(Rules.ToMl(1939850), 1940, "1939.85ml 顯示 1940（2.3.0 實機測試的水培那瓶）");
            Eq(Rules.ToMl(1939499), 1939, "1939.499ml 顯示 1939");
            Eq(Rules.ToMl(1939500), 1940, "0.5 進位");
            Eq(Rules.ToMl(5999999), 6000, "差 1 份才滿也顯示 6000");
            Eq(Rules.ToMl(499), 0, "不到 0.5ml 是 0");
            Eq(Rules.ToMl(500), 1, "0.5ml 是 1");
            Check(!Rules.CanCollect(false, Rules.ToMl(499)), "只有 0.499ml：灰");
            Check(Rules.CanCollect(false, Rules.ToMl(600)), "有 0.6ml：可以按");
            Eq(Rules.ToMl(-5), 0, "負數當 0");
            Eq(Rules.ToMl(3_000_000_000_000L), int.MaxValue, "毫升超過 int 不會溢位");
            Check(Rules.IsFull(0), "剛好滿");
            Check(Rules.IsFull(1), "差 1 份（顯示 5999／6000ml）也算滿");
            Check(Rules.IsFull(999), "差不到 1 毫升算滿");
            Check(!Rules.IsFull(1000), "差 1 毫升還沒滿");

            // 容量不到 1 毫升的液體容器不算水容器：101-Rev2 的 Pipette 是 50／100 份，IsFull 永遠算它滿；
            // 遊戲原本 1 ml、5 ml 的小容器（1000、5000 份）、水塔的 600 L 蓄水箱照舊算
            Check(!Rules.HasCollectableCapacity(0), "容量 0 份：不算");
            Check(!Rules.HasCollectableCapacity(50), "Pipette 50 份（0.05 ml）：不算");
            Check(!Rules.HasCollectableCapacity(100), "Pipette 100 份（0.1 ml）：不算");
            Check(!Rules.HasCollectableCapacity(999), "999 份：不算");
            Check(Rules.HasCollectableCapacity(1000), "1 ml 的小容器 1000 份：算");
            Check(Rules.HasCollectableCapacity(5000), "5 ml 的小容器 5000 份：算");
            Check(Rules.HasCollectableCapacity(600000), "600000 份：算");
            Check(Rules.HasCollectableCapacity(600_000_000), "水塔的蓄水箱 600 L：算");
            // 算得進來的容器空著時不會一開始就算滿（容量不到 1 毫升的才會）
            foreach (long cap in new long[] { 50, 100, 999, 1000, 5000 })
                Eq(Rules.IsFull(cap), !Rules.HasCollectableCapacity(cap), $"容量 {cap} 份、空著：算滿的剛好是不算水容器的");
        }

        /// <summary>
        /// 收的順序（改了開關的順序與名稱，收的順序不變）：水分收集器 → 淨水器 → mod 水源（水塔、淨水塔整組）→
        /// 水培系統 → 蒸發器 → 垃圾桶 → 物品欄 → 冰箱 → 自動售水機 → 展示櫃；蒸發器以前水多的先、後五層水少的先；
        /// mod 水源組內不分 mod、水多的先；同層同量照原順序；沒水的不收。
        /// </summary>
        static void Order()
        {
            Eq(string.Join(",", Enum.GetValues(typeof(Rules.Source)).Cast<Rules.Source>()),
                "MoistureFarm,Purifier,WaterTower,PurifyTower,Hydroponic,Evaporator,TrashCan,Inventory,Fridge,VendingFountain,DisplayCase",
                "層級的順序（mod 水源在淨水器之後，水培系統在 mod 水源之後，蒸發器在水培系統之後、垃圾桶之前）");
            // mod 水源整組：同一個名次，在淨水器之後、水培系統之前；列舉裡連在一起
            Eq(Rules.OrderRank(Rules.Source.PurifyTower), Rules.OrderRank(Rules.Source.WaterTower), "淨水塔和水塔同一個名次");
            var modSources = Enum.GetValues(typeof(Rules.Source)).Cast<Rules.Source>().Where(Rules.IsModSource).ToList();
            Eq(string.Join("|", modSources), "WaterTower|PurifyTower", "mod 水源是水塔與淨水塔");
            Check(modSources.All(s => Rules.OrderRank(s) > Rules.OrderRank(Rules.Source.Purifier) && Rules.OrderRank(s) < Rules.OrderRank(Rules.Source.Hydroponic)),
                "mod 水源在淨水器之後、水培系統之前（原本水塔的位置）");
            Check(modSources.Zip(modSources.Skip(1), (a, b) => (int)b - (int)a == 1).All(x => x), "mod 水源在列舉裡連在一起");
            Check(Enum.GetValues(typeof(Rules.Source)).Cast<Rules.Source>().Where(s => !Rules.IsModSource(s)).All(s => Rules.OrderRank(s) == (int)s),
                "mod 水源以外的名次就是列舉的順序");
            Check(Enum.GetValues(typeof(Rules.Source)).Cast<Rules.Source>().Where(s => !Rules.IsModSource(s))
                .All(s => modSources.All(m => Rules.OrderRank(s) != Rules.OrderRank(m))), "其他水源不和 mod 水源同名次");
            Check(Rules.FullestFirst(Rules.Source.PurifyTower), "淨水塔水多的先");
            Eq(Rules.SourceName(Rules.Source.PurifyTower), "淨水塔", "淨水塔的 log 名稱");
            Check(Rules.Source.WaterTower < Rules.Source.Hydroponic && Rules.Source.Hydroponic < Rules.Source.TrashCan, "水培系統在水塔之後、垃圾桶之前");
            Check(Rules.Source.Hydroponic < Rules.Source.Evaporator && Rules.Source.Evaporator < Rules.Source.TrashCan, "蒸發器在水培系統之後、垃圾桶之前");
            Check(Rules.Source.Hydroponic < Rules.Source.Inventory && Rules.Source.Hydroponic < Rules.Source.DisplayCase, "水培系統在物品欄、展示櫃之前");
            Eq(Rules.SourceName(Rules.Source.Hydroponic), "水培系統", "水培系統的 log 名稱");
            Eq(Rules.SourceName(Rules.Source.Evaporator), "蒸發器", "蒸發器的 log 名稱");
            Check(Enum.GetValues(typeof(Rules.Source)).Cast<Rules.Source>().All(x => Rules.SourceName(x) != x.ToString()), "每個水源都有 log 用的中文名稱");
            Eq(Rules.SourceName(Rules.Source.Inventory), "物品欄", "物品欄的 log 名稱");
            Eq(Rules.SourceName(Rules.Source.WaterTower), "水塔", "水塔的 log 名稱");
            Check(Rules.FullestFirst(Rules.Source.MoistureFarm) && Rules.FullestFirst(Rules.Source.Purifier) && Rules.FullestFirst(Rules.Source.WaterTower)
                && Rules.FullestFirst(Rules.Source.Hydroponic) && Rules.FullestFirst(Rules.Source.Evaporator), "水分收集器、淨水器、水塔、水培系統、蒸發器水多的先");
            Check(new[] { Rules.Source.TrashCan, Rules.Source.Inventory, Rules.Source.Fridge, Rules.Source.VendingFountain, Rules.Source.DisplayCase }
                .All(s => !Rules.FullestFirst(s)), "其他五層水少的先");

            // 一層之內
            var farms = Rules.CollectOrder(new[]
            {
                ("a", Rules.Source.MoistureFarm, 3000L), ("b", Rules.Source.MoistureFarm, 10000L), ("c", Rules.Source.MoistureFarm, 0L),
                ("d", Rules.Source.MoistureFarm, 10000L), ("e", Rules.Source.MoistureFarm, 500L),
            });
            Eq(string.Join(",", farms), "b,d,a,e", "水分收集器：最滿的先、一樣滿照原順序、沒水的不收");
            var inventory = Rules.CollectOrder(new[]
            {
                ("a", Rules.Source.Inventory, 3000L), ("b", Rules.Source.Inventory, 10000L), ("c", Rules.Source.Inventory, 0L),
                ("d", Rules.Source.Inventory, 500L), ("e", Rules.Source.Inventory, 500L),
            });
            Eq(string.Join(",", inventory), "d,e,a,b", "物品欄：最少的先、一樣少照原順序、沒水的不收");

            // 跨層：給的順序故意打亂
            var mixed = Rules.CollectOrder(new[]
            {
                ("show", Rules.Source.DisplayCase, 100L),
                ("fountain", Rules.Source.VendingFountain, 100L),
                ("fridgeBig", Rules.Source.Fridge, 9000L),
                ("fridgeSmall", Rules.Source.Fridge, 200L),
                ("inv", Rules.Source.Inventory, 100L),
                ("trash", Rules.Source.TrashCan, 50000L),
                ("purSmall", Rules.Source.Purifier, 1000L),
                ("towerSmall", Rules.Source.WaterTower, 500L),
                ("purBig", Rules.Source.Purifier, 8000L),
                ("towerEmpty", Rules.Source.WaterTower, 0L),
                ("towerBig", Rules.Source.WaterTower, 600000000L),
                ("hydroSmall", Rules.Source.Hydroponic, 300L),
                ("hydroBig", Rules.Source.Hydroponic, 50000000L),
                ("hydroEmpty", Rules.Source.Hydroponic, 0L),
                ("stillSmall", Rules.Source.Evaporator, 24000L),
                ("stillEmpty", Rules.Source.Evaporator, 0L),
                ("stillBig", Rules.Source.Evaporator, 146000L),
                ("farmEmpty", Rules.Source.MoistureFarm, 0L),
                ("farm", Rules.Source.MoistureFarm, 1L),
            });
            Eq(string.Join(",", mixed), "farm,purBig,purSmall,towerBig,towerSmall,hydroBig,hydroSmall,stillBig,stillSmall,trash,inv,fridgeSmall,fridgeBig,fountain,show",
                "跨層照層級（水塔在淨水器之後，水培系統在水塔之後，蒸發器在水培系統之後、垃圾桶之前），層內照各自的方向（水塔、水培系統、蒸發器水多的先）");

            // mod 水源整組：水塔 5000、淨水塔 8000、水塔 3000 → 8000、5000、3000，不分 mod；整組在淨水器之後、水培系統之前
            var modGroup = Rules.CollectOrder(new[]
            {
                ("hydro", Rules.Source.Hydroponic, 90000L),
                ("tower5000", Rules.Source.WaterTower, 5000L),
                ("purify8000", Rules.Source.PurifyTower, 8000L),
                ("tower3000", Rules.Source.WaterTower, 3000L),
                ("purifyEmpty", Rules.Source.PurifyTower, 0L),
                ("pur", Rules.Source.Purifier, 1L),
                ("farm", Rules.Source.MoistureFarm, 2L),
                ("inv", Rules.Source.Inventory, 100L),
            });
            Eq(string.Join(",", modGroup), "farm,pur,purify8000,tower5000,tower3000,hydro,inv",
                "mod 水源整組水多的先、不分 mod（淨水塔 8000 → 水塔 5000 → 水塔 3000），整組在淨水器之後、水培系統之前；沒水的不收");
            // 同量照原順序（穩定排序），不分 mod
            var modTie = Rules.CollectOrder(new[]
            {
                ("purifyA", Rules.Source.PurifyTower, 4000L),
                ("towerA", Rules.Source.WaterTower, 4000L),
                ("purifyB", Rules.Source.PurifyTower, 4000L),
                ("towerB", Rules.Source.WaterTower, 4000L),
            });
            Eq(string.Join(",", modTie), "purifyA,towerA,purifyB,towerB", "mod 水源同量照原順序（不先排水塔、再排淨水塔）");
            // 只有淨水塔時，位置和以前的水塔一樣
            var purifyOnly = Rules.CollectOrder(new[]
            {
                ("still", Rules.Source.Evaporator, 100L),
                ("purify", Rules.Source.PurifyTower, 100L),
                ("pur", Rules.Source.Purifier, 100L),
                ("hydro", Rules.Source.Hydroponic, 100L),
            });
            Eq(string.Join(",", purifyOnly), "pur,purify,hydro,still", "淨水塔在淨水器之後、水培系統之前");
            Eq(Rules.CollectOrder(Array.Empty<(string, Rules.Source, long)>()).Count, 0, "沒有水源");
            Eq(Rules.CollectOrder(new[] { ("x", Rules.Source.Inventory, -5L), ("y", Rules.Source.MoistureFarm, -1L) }).Count, 0, "負數當沒水");
        }

        /// <summary>
        /// mod 的 Localization\*.csv：每份（en、zh 和 6 種翻譯）的 key 和 en 一樣、要的 key 都在、佔位符齊全、string.Format 代入不出錯、
        /// 沒偵測到 mod 的名稱代入後以名稱開頭、淨水塔說明兩行、下拉說明一個選項一行、沒有 BOM 的 LF；寫死英文或中文字的規則只對 en、zh 跑；
        /// zh.csv 是簡體（遊戲的中文只有簡中，繁中玩家由繁中 mod 轉）。
        /// </summary>
        static void Localization()
        {
            var dir = FindLocalizationDir();
            Check(dir != null, "找得到 Localization（public/Localization 或 Localization）");
            if (dir == null) return;
            var en = ReadCsv(Path.Combine(dir, "en.csv"));
            Check(File.Exists(Path.Combine(dir, "zh.csv")), "有 zh.csv");
            var zh = File.Exists(Path.Combine(dir, "zh.csv")) ? ReadCsv(Path.Combine(dir, "zh.csv")) : new Dictionary<string, string>();
            // 資料夾裡的每份 csv（en、zh 和 6 種翻譯）：沒有寫死某個語言的字的規則都對每份各自檢查
            var tables = Directory.GetFiles(dir, "*.csv").OrderBy(p => p, StringComparer.Ordinal)
                .Select(p => (name: Path.GetFileName(p), table: ReadCsv(p))).ToArray();
            foreach (var (name, table) in tables)
                if (name != "en.csv")
                    Eq(string.Join(",", table.Keys.OrderBy(k => k, StringComparer.Ordinal)), string.Join(",", en.Keys.OrderBy(k => k, StringComparer.Ordinal)),
                        $"en.csv 和 {name} 的 key 一樣");
            // 每個 key 要的佔位符：{0} 水名、{1} 毫升；水源開關的名稱與說明沒有佔位符（GetLocalized 不帶參數，不代入）；
            // mod 水源開關沒偵測到 mod 時的樣板（_missing）只有 {0}（原本的名稱）
            // 2.7.0 起收水快捷鍵的 cfg_hotkey、cfg_hotkey_tip 也是（四種水共用一組，代入水名）
            var withName = new[] { "button", "button_no_source", "cfg_collect", "cfg_collect_tip", "cfg_hotkey", "cfg_hotkey_tip" };
            var plain = Rules.AllSwitches.SelectMany(s => new[] { s.LabelKey, s.TipKey })
                .Concat(new[] { Rules.HydroponicKindLabelKey, Rules.HydroponicKindTipKey, Rules.HydroponicQualityLabelKey, Rules.HydroponicQualityTipKey }).ToArray();
            var missing = Rules.AllSwitches.Where(s => s.ModIds != null).Select(s => s.MissingKey).ToArray();
            Check(missing.Contains("cfg_src_watertower_missing"), "水塔有沒偵測到時的 key");
            Check(missing.Contains("cfg_src_purifytower_missing"), "淨水塔有沒偵測到時的 key");
            foreach (var (name, table) in tables)
            {
                foreach (var key in withName)
                {
                    if (!table.TryGetValue(key, out var v)) { Check(false, $"{name} 有 {key}"); continue; }
                    Check(v.Contains("{0}"), $"{name} 的 {key} 有 {{0}}（水名）");
                    if (key == "button") Check(v.Contains("{1}"), $"{name} 的 button 有 {{1}}（毫升）");
                    else Check(!v.Contains("{1}"), $"{name} 的 {key} 沒有 {{1}}");
                    string formatted = null;
                    try { formatted = string.Format(v, "Ghostwater", 12400); }
                    catch (FormatException e) { Check(false, $"{name} 的 {key} 代入時出錯：{e.Message}"); }
                    if (formatted != null) Check(!formatted.Contains("{") && !formatted.Contains("}"), $"{name} 的 {key} 代入後沒有剩下大括號");
                }
                foreach (var key in plain)
                {
                    if (!table.TryGetValue(key, out var v)) { Check(false, $"{name} 有 {key}"); continue; }
                    Check(v.Length > 0, $"{name} 的 {key} 不是空的");
                    Check(!v.Contains("{") && !v.Contains("}"), $"{name} 的 {key} 沒有大括號（照字面顯示）");
                }
                foreach (var key in missing)
                {
                    if (!table.TryGetValue(key, out var v)) { Check(false, $"{name} 有 {key}"); continue; }
                    Check(v.Contains("{0}"), $"{name} 的 {key} 有 {{0}}（原本的名稱）");
                    Check(!v.Contains("{1}"), $"{name} 的 {key} 沒有 {{1}}");
                    var label = table.TryGetValue(key.Substring(0, key.Length - "_missing".Length), out var l) ? l : "?";
                    var formatted = Rules.MissingLabel(v, key, label);
                    Check(formatted.StartsWith(label) && formatted.Length > label.Length, $"{name} 的 {key} 代入後是名稱加註（{formatted}）");
                    Check(!formatted.Contains("{") && !formatted.Contains("}"), $"{name} 的 {key} 代入後沒有剩下大括號");
                }
                var expected = withName.Concat(plain).Concat(missing).OrderBy(k => k, StringComparer.Ordinal);
                Eq(string.Join(",", table.Keys.OrderBy(k => k, StringComparer.Ordinal)), string.Join(",", expected), $"{name} 剛好是程式用到的 key");
            }
            foreach (var kind in Enum.GetValues(typeof(Rules.LabelKind)).Cast<Rules.LabelKind>())
                if (en.TryGetValue(Rules.KeyOf(kind), out var enLabel))
                    Eq(enLabel, Rules.DefaultOf(kind), $"en.csv 的 {Rules.KeyOf(kind)} 和程式退回用的英文一樣");
            foreach (var key in missing)
                if (en.TryGetValue(key, out var enMissing))
                    Eq(enMissing, Rules.DefaultModMissingLabel, $"en.csv 的 {key} 和程式退回用的英文一樣");
            // mod 水源開關的文字：照拍板的字，一字不改
            var modTexts = new (string key, string en, string zh)[]
            {
                ("cfg_src_watertower", "Collect from Water Tower", "收 Water Tower"),
                ("cfg_src_watertower_tip",
                    "The tanks of the Water Tower mod, including WaterTowerPlus from the same series. Water still being purified is collected too.",
                    "Water Tower mod（含同系列的 WaterTowerPlus）的蓄水箱。净化中的水也会被收走。"),
                ("cfg_src_watertower_missing", "{0} (mod not detected)", "{0}（未检测到这个 mod）"),
                ("cfg_src_purifytower", "Collect from Water Tower: Purification Automation", "收“水塔：净水自动化”"),
                ("cfg_src_purifytower_tip",
                    "The Tower Clean Jug in the tower; the Tower Raw Jug and the purifiers in the work area are not taken.\nAlso turn on the matching water under Right-click menu.",
                    "塔里的“水塔·净水壶”；待净化壶和工作区里的净水器不收。\n也要打开右键菜单里对应水质的按钮。"),
                ("cfg_src_purifytower_missing", "{0} (mod not detected)", "{0}（未检测到这个 mod）"),
            };
            foreach (var (key, enText, zhText) in modTexts)
            {
                Eq(en.TryGetValue(key, out var e) ? e : null, enText, $"en.csv 的 {key}");
                Eq(zh.TryGetValue(key, out var z) ? z : null, zhText, $"zh.csv 的 {key}");
            }
            // 收水快捷鍵的字：英文、簡中照定稿一字不差；說明解析後兩行、第二行是例子，鍵名 C、Shift+C 每種語言都不翻
            var hotkeyTexts = new (string key, string en, string zh)[]
            {
                ("cfg_hotkey", "Hotkey: Collect {0}", "收集{0}的快捷键"),
                ("cfg_hotkey_tip",
                    "Point at a water container and press this key to collect {0}, even if its right-click button is off.\nE.g. C or Shift+C; empty = not used",
                    "鼠标指着水容器按这个键就收集{0}，右键的按钮关着也能用。\n例如 C 或 Shift+C；留空＝不使用"),
            };
            foreach (var (key, enText, zhText) in hotkeyTexts)
            {
                Eq(en.TryGetValue(key, out var e) ? e : null, enText, $"en.csv 的 {key}");
                Eq(zh.TryGetValue(key, out var z) ? z : null, zhText, $"zh.csv 的 {key}");
            }
            foreach (var (name, table) in tables)
            {
                if (table.TryGetValue("cfg_hotkey_tip", out var ht))
                {
                    var lines = ht.Split('\n');
                    Check(lines.Length == 2 && !ht.Contains("\\n"), $"{name} 的 cfg_hotkey_tip 解析後是兩行");
                    Check(lines.Length == 2 && Regex.IsMatch(lines[1], @"(?<![A-Za-z+])C(?![A-Za-z+])") && lines[1].Contains("Shift+C") && !lines[1].Contains("{0}"),
                        $"{name} 的 cfg_hotkey_tip 第二行是例子，鍵名 C、Shift+C 照原樣");
                    Check(lines.Length == 2 && lines[0].Contains("{0}"), $"{name} 的 cfg_hotkey_tip 第一行有水名");
                }
                if (table.TryGetValue("cfg_hotkey", out var hl))
                    Check(!hl.Contains("\n"), $"{name} 的 cfg_hotkey 是一行");
            }
            // 俄文、波蘭文的水名放在冒號後面那種不用變格的位置
            foreach (var lang in new[] { "ru.csv", "pl.csv" })
                foreach (var (name, table) in tables.Where(t => t.name == lang))
                    if (table.TryGetValue("cfg_hotkey", out var v)) Check(v.EndsWith(": {0}"), $"{name} 的 cfg_hotkey 寫成「…: {{0}}」");
            // 淨水塔的說明分兩行（CSV 的 \n 解析成換行）；翻譯也照兩行
            foreach (var (name, table) in tables)
                if (table.TryGetValue("cfg_src_purifytower_tip", out var pt))
                    Check(pt.Split('\n').Length == 2 && !pt.Contains("\\n"), $"{name} 的 cfg_src_purifytower_tip 解析後是兩行");
            if (zh.TryGetValue("cfg_src_watertower", out var zhTower) && zh.TryGetValue("cfg_src_watertower_missing", out var zhMissing))
                Eq(Rules.MissingLabel(zhMissing, "cfg_src_watertower_missing", zhTower), "收 Water Tower（未检测到这个 mod）", "zh.csv：沒偵測到水塔 mod 時的名稱");
            if (zh.TryGetValue("cfg_src_purifytower", out var zhPurify) && zh.TryGetValue("cfg_src_purifytower_missing", out var zhPurifyMissing))
                Eq(Rules.MissingLabel(zhPurifyMissing, "cfg_src_purifytower_missing", zhPurify), "收“水塔：净水自动化”（未检测到这个 mod）",
                    "zh.csv：沒偵測到淨水塔 mod 時的名稱");
            if (en.TryGetValue("cfg_src_purifytower", out var enPurify) && en.TryGetValue("cfg_src_purifytower_missing", out var enPurifyMissing))
                Eq(Rules.MissingLabel(enPurifyMissing, "cfg_src_purifytower_missing", enPurify), "Collect from Water Tower: Purification Automation (mod not detected)",
                    "en.csv：沒偵測到淨水塔 mod 時的名稱");
            // 水培系統的兩個下拉：名稱照拍板的文字；中文的說明寫英文選項的對照（下拉照字面顯示英文）
            if (en.TryGetValue(Rules.HydroponicKindLabelKey, out var enHydro)) Eq(enHydro, "Collect from Hydroponic Systems", "en.csv：水培系統種類的名稱");
            if (zh.TryGetValue(Rules.HydroponicKindLabelKey, out var zhHydro)) Eq(zhHydro, "收水培系统的水", "zh.csv：水培系統種類的名稱");
            if (en.TryGetValue(Rules.HydroponicQualityLabelKey, out var enQuality)) Eq(enQuality, "Hydroponics minimum quality", "en.csv：水培最低水質的名稱");
            if (zh.TryGetValue(Rules.HydroponicQualityLabelKey, out var zhQuality)) Eq(zhQuality, "水培的最低水质", "zh.csv：水培最低水質的名稱");
            if (zh.TryGetValue(Rules.HydroponicKindTipKey, out var zhKindTip))
            {
                foreach (var c in Rules.HydroponicKinds)
                    Check(zhKindTip.Contains(c + "＝"), $"zh.csv 水培系統種類的說明有選項「{c}」的中文對照");
                foreach (var w in new[] { "水培芦苇", "作物输出", "「固定」" })
                    Check(zhKindTip.Contains(w), $"zh.csv 水培系統種類的說明有「{w}」");
                // 說明分行：一個選項一行
                foreach (var c in Rules.HydroponicKinds)
                    Check(zhKindTip.Contains("\n" + c + "＝"), $"zh.csv 水培系統種類的說明裡「{c}」自己一行");
            }
            if (en.TryGetValue(Rules.HydroponicKindTipKey, out var enKindTip))
            {
                foreach (var c in Rules.HydroponicKinds)
                    Check(enKindTip.Contains("\n" + c + " ="), $"en.csv 水培系統種類的說明裡「{c}」自己一行");
                // Pinned 那行要寫遊戲右鍵選單按鈕的名稱（英文 handler_btn_pin＝Pin）
                Check(enKindTip.Contains("right-click > Pin"), "en.csv 水培系統種類的說明有「right-click > Pin」");
            }
            // 翻譯（en、zh 以外）的兩個下拉說明也是一個選項一行：下拉照字面顯示英文的選項名，所以每行開頭是英文選項名，
            // 後面接「 =」或「＝」（西文照 en、日文照 zh 的寫法）。en 的水質說明沒有對照（選項本身就是英文），不在這裡比
            foreach (var (name, table) in tables.Where(t => t.name != "en.csv" && t.name != "zh.csv"))
                foreach (var (key, options) in new[] { (Rules.HydroponicKindTipKey, Rules.HydroponicKinds), (Rules.HydroponicQualityTipKey, Rules.HydroponicQualities) })
                    if (table.TryGetValue(key, out var optTip))
                        foreach (var c in options)
                            Check(optTip.Contains("\n" + c + " =") || optTip.Contains("\n" + c + "＝"), $"{name} 的 {key} 裡選項「{c}」自己一行");
            if (zh.TryGetValue(Rules.HydroponicQualityTipKey, out var zhQualityTip))
            {
                foreach (var c in Rules.HydroponicQualities)
                    Check(zhQualityTip.Contains("\n" + c + "＝"), $"zh.csv 水培最低水質的說明裡選項「{c}」的中文對照自己一行");
                foreach (var w in new[] { "基础水以上", "优质水以上", "纯水", "幽灵水" })
                    Check(zhQualityTip.Contains(w), $"zh.csv 水培最低水質的說明有「{w}」");
            }
            // 說明不寫遊戲本身的行為（作物沒水會怎樣、化學蒸出來的酒精；固定的物品整理、卸下時留在原位）與「按鈕默認關」
            foreach (var (table, name) in new[] { (zh, "zh.csv"), (en, "en.csv") })
                foreach (var key in new[] { Rules.HydroponicKindTipKey, Rules.HydroponicQualityTipKey, "cfg_src_evaporator_tip" })
                    if (table.TryGetValue(key, out var t))
                        foreach (var w in new[] { "不会死", "暂停生长", "酒精", "默认关", "整理", "卸下", "卸载", "原位",
                            "die", "pause", "alcohol", "off by default", "sort", "unload", "stays put" })
                            Check(!t.Contains(w), $"{name} 的 {key} 沒有「{w}」");
            Check(!en.Keys.Concat(zh.Keys).Any(k => k.StartsWith("cfg_src_hydroreed")), "舊的 cfg_src_hydroreed* 拿掉了");
            // 蒸發器：名稱照拍板的文字，說明用遊戲的格子名稱（餾出液、容器）
            if (en.TryGetValue("cfg_src_evaporator", out var enStill)) Eq(enStill, "Collect from Evaporators", "en.csv：蒸發器的名稱");
            if (zh.TryGetValue("cfg_src_evaporator", out var zhStill)) Eq(zhStill, "收蒸发器", "zh.csv：蒸發器的名稱");
            if (en.TryGetValue("cfg_src_evaporator_tip", out var enStillTip))
                Check(enStillTip.Contains("Distillate slot") && enStillTip.Contains("Container slot"), "en.csv 蒸發器的說明用遊戲的格子名稱（Distillate、Container）");
            if (zh.TryGetValue("cfg_src_evaporator_tip", out var zhStillTip))
                Check(zhStillTip.Contains("馏出液格") && zhStillTip.Contains("容器格"), "zh.csv 蒸發器的說明用遊戲的格子名稱（馏出液、容器）");
            if (en.TryGetValue("cfg_collect_tip", out var tip))
                Check(tip.Contains("\"Collect {0}\""), "en.csv 說明裡的雙引號照遊戲的規則解開（\"\" → \"）");
            if (en.TryGetValue("cfg_src_farm_tip", out var farmTip))
                Check(farmTip.Contains("don't count") && !farmTip.StartsWith("\"") && !farmTip.EndsWith("\""), "en.csv 有引號包起來的值照遊戲的規則拿掉頭尾的引號");

            // 常見的繁體字（們這說時會個來過裡顯滿與標的繁體寫法）：zh.csv 一個都不能有
            const string traditional = "們這說時會個來過裡顯滿與標";
            var raw = File.ReadAllText(Path.Combine(dir, "zh.csv"), Encoding.UTF8);
            // 「格里」：OpenCC（繁中 mod 用的 s2tw）把它當成一個詞（人名的「格里」），「水格里」轉不成「水格裡」
            // （2026-11-06 實機看到），寫成「格中」
            Check(!raw.Contains("格里"), "zh.csv 沒有「格里」（OpenCC 轉不成「格裡」，改寫成「格中」）");
            var found = string.Concat(raw.Where(c => traditional.IndexOf(c) >= 0).Distinct());
            Eq(found, "", "zh.csv 是簡體（沒有常見的繁體字）");
            Check(zh.Values.Any(v => v.Contains("收集")), "zh.csv 是中文");
            foreach (var (name, _) in tables)
            {
                var bytes = File.ReadAllBytes(Path.Combine(dir, name));
                Check(!(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF), $"{name} 是沒有 BOM 的 UTF-8（照繁中 mod 的格式）");
                Check(Array.IndexOf(bytes, (byte)13) < 0, $"{name} 的換行是 LF");
            }
        }

        /// <summary>
        /// 從程式所在的位置往上找 mod 的根目錄（有 mod/verify 的那層；dotnet run 的工作資料夾不一定是 mod 資料夾），
        /// CSV 在它的 public/Localization（私人 repo）或 Localization（公開 repo：同步時拿掉 public/ 這一層，和 modkit 的 OfficialMod.templates 一樣）。
        /// </summary>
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
        /// 照遊戲的 ModLoader 讀 Localization\*.csv：空白行與 # 開頭的行略過；key 是第一個逗號之前（去空白）；
        /// 值（ParseCsvValue）去頭尾空白、頭尾都是 " 就拿掉並把 "" 換成 "，\n 換成換行。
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
                if (comma < 0) { Check(false, $"{Path.GetFileName(path)} 第 {lineNo} 行沒有逗號"); continue; }
                var key = line.Substring(0, comma).Trim();
                if (key.Length == 0) { Check(false, $"{Path.GetFileName(path)} 第 {lineNo} 行的 key 是空的"); continue; }
                Check(!d.ContainsKey(key), $"{Path.GetFileName(path)} 的 {key} 沒有重複");
                var v = line.Substring(comma + 1).Trim();
                if (v.Length >= 2 && v.StartsWith("\"") && v.EndsWith("\"")) v = v.Substring(1, v.Length - 2).Replace("\"\"", "\"");
                d[key] = v.Replace("\\n", "\n");
            }
            return d;
        }
    }
}
