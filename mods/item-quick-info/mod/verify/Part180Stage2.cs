using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 1.8.0 第 ② 段：食物的熱量、音樂卡帶的曲名、狀態與「已有」、
    /// 心智重編程器的行與 ✓、物品頁的四個新設定、9 種語言的字，和碰 Unity 那一半的原始碼。預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void Part180Stage2()
        {
            Stage2Calories();
            Stage2CassetteParse();
            Stage2CassetteHave();
            Stage2CassetteLines();
            Stage2CassetteWords();
            Stage2Mind();
            Stage2MindIcons();
            Stage2MindPerks();
            Stage2Settings();
            Stage2Tips();
            Stage2Source();
        }

        /// <summary>熱量那行：數字＋單位不空格、不加千位分隔，白字、一行、不換行、沒有前綴（不拆兩行）。</summary>
        static void Stage2Calories()
        {
            foreach (var (kcal, unit, want) in new (long, string, string)[]
            {
                (1200, "kcal", "1200kcal"), (144, "kcal", "144kcal"), (12000, "kcal", "12000kcal"), (5000, "cal", "5000cal"), (800, "ккал", "800ккал"), (0, "kcal", "0kcal"),
            })
            {
                var line = FeedRules.CalorieLine(kcal, unit);
                Eq(line.Text, want, $"熱量 {kcal}{unit}");
                Check(line.Short == line.Text && line.Prefix == null && line.Color == LineColor.White && !line.Wraps && line.Kind == LineKind.Normal && !line.RichText,
                    $"熱量 {want}：白字、沒有前綴、長短一樣、不換行（一格寬放不下就伸出去）");
            }
            Eq(FeedRules.CalorieLine(1200, FeedRules.UnitFor("zh", "千卡")).Text, "1200kcal", "中文也寫 kcal");
            Eq(FeedRules.CalorieLine(1200, FeedRules.UnitFor("fr", "cal")).Text, "1200cal", "法文照遊戲的 cal");
            Check(new Display().Calories && !Display.AllOff().Calories, "Display：熱量預設開、全關的一份是關");
        }

        /// <summary>曲目怎麼認：identifier 的 42 種、認不得的不畫（不猜）、曲名的 key 與英文。</summary>
        static void Stage2CassetteParse()
        {
            var keys = new[] { "perseverance", "datasphere", "high_stakes", "stardust", "afterglow", "spaceflight", "dark_matter",
                "a_bao_a_qu", "the_wailing", "long_star_river", "deluge", "spellsinger", "golden_lotus", "junkyard_jockey" };
            int n = 0;
            for (int t = 1; t <= 14; t++)
            {
                foreach (var (suffix, cond) in new[] { ("", CassetteCondition.Pristine), ("l", CassetteCondition.Damaged), ("d", CassetteCondition.Corrupted) })
                {
                    string id = "cassette" + t + suffix;
                    bool ok = CassetteRules.TryParse(id, out int track, out var condition);
                    Check(ok && track == t && condition == cond, $"{id}：第 {t} 首、{cond}");
                    n++;
                }
                Eq(CassetteRules.TrackKey(t), "item_cassette_track_" + keys[t - 1], $"第 {t} 首的遊戲字串 key（MiscItemDirectory 91～132 行）");
            }
            Eq(n, 42, "14 首 × 3 種狀態＝42 種");
            Eq(CassetteRules.TrackCount, 14, "14 首");
            Eq(CassetteRules.SecondAlbumFirst, 8, "第二張專輯從第 8 首開始（遊戲對它用 GetLocalizedOrDefault）");
            foreach (var id in new[] { "cassette0", "cassette15", "cassette1x", "cassette1ld", "Cassette1", "cassette", "cassette01", "cassette_player", "track1", "", null })
                Check(!CassetteRules.TryParse(id, out _, out _), $"{id ?? "null"}：認不得（不猜，卡帶的行都不畫）");
            Check(CassetteRules.TrackKey(0) == null && CassetteRules.TrackKey(15) == null && CassetteRules.TrackFallback(0) == null && CassetteRules.TrackFallback(15) == null, "範圍外的曲目沒有 key、沒有英文");
            Eq((CassetteRules.TrackFallback(1), CassetteRules.TrackFallback(12), CassetteRules.TrackFallback(14)), ("Perseverance", "Spellsinger Radio Edition", "Junkyard Jockey"), "曲名的英文");
            Check((int)CassetteCondition.Pristine < (int)CassetteCondition.Damaged && (int)CassetteCondition.Damaged < (int)CassetteCondition.Corrupted, "狀態從好到壞：完好 < 受損 < 損壞");
            Eq(string.Join(",", Enum.GetNames(typeof(CassetteHaveMode))), "Off,SameOrBetter,SameCondition", "「已有」的選項存的名稱與下拉的順序（不要改）");
            // 曲名的英文和遊戲的英文字串表一樣（讀得到 build/game-text 時）
            string gameText = Path.GetFullPath(Path.Combine(SourceDir(), "..", "..", "..", "..", "build", "game-text"));
            var en = GameTable(gameText, "en", "Item");
            if (en == null) { Console.WriteLine("（沒有 build/game-text：曲名的英文只比上面的例子）"); return; }
            for (int t = 1; t <= 14; t++)
                Eq(CassetteRules.TrackFallback(t), en.TryGetValue(CassetteRules.TrackKey(t), out var v) ? v : null, $"第 {t} 首的英文和遊戲的英文字串表一樣");
        }

        /// <summary>遊戲字串表的一張表（build/game-text/&lt;code&gt;/&lt;table&gt;.json，key → 字）；讀不到回 null。</summary>
        static Dictionary<string, string> GameTable(string gameText, string code, string table)
        {
            string path = Path.Combine(gameText, code, table + ".json");
            if (!File.Exists(path)) return null;
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
            var d = new Dictionary<string, string>();
            foreach (var p in doc.RootElement.EnumerateObject())
                if (p.Value.ValueKind == System.Text.Json.JsonValueKind.String) d[p.Name] = p.Value.GetString();
            return d;
        }

        /// <summary>「已有」的兩種算法：同首同狀態、更好的、更差的、只有自己一卷、客人的卡帶、別首、不顯示。</summary>
        static void Stage2CassetteHave()
        {
            const CassetteCondition P = CassetteCondition.Pristine, D = CassetteCondition.Damaged, C = CassetteCondition.Corrupted;
            const CassetteHaveMode Better = CassetteHaveMode.SameOrBetter, Same = CassetteHaveMode.SameCondition, Off = CassetteHaveMode.Off;
            // 店裡：第 3 首完好 1、受損 1；第 5 首損壞 1；第 7 首受損 2
            var counts = new CassetteCounts();
            counts.Add(3, P);
            counts.Add(3, D);
            counts.Add(5, C);
            counts.Add(7, D);
            counts.Add(7, D);
            counts.Add(0, P);   // 範圍外不收
            counts.Add(15, D);
            Eq(counts.Total, 5, "卷數：範圍外的不收");
            Eq((counts.Count(3, P), counts.Count(3, D), counts.Count(3, C), counts.Count(7, D), counts.Count(99, P)), (1, 1, 0, 2, 0), "每首、每種狀態各幾卷");
            // 決定 487 起只問客人賣的卡帶（不在 counts 裡），不扣掉自己
            var cases = new (int track, CassetteCondition cond, CassetteHaveMode mode, bool want, string what)[]
            {
                (3, C, Better, true, "客人的第 3 首損壞，店裡有完好、受損：一樣或更好 → 已有"),
                (3, D, Better, true, "客人的第 3 首受損，店裡有完好、受損：一樣或更好 → 已有"),
                (3, P, Better, true, "客人的第 3 首完好，店裡有完好：已有"),
                (3, C, Same, false, "客人的第 3 首損壞：同一狀態 → 店裡沒有損壞的"),
                (3, D, Same, true, "客人的第 3 首受損：同一狀態 → 已有"),
                (5, P, Better, false, "客人的第 5 首完好，店裡只有損壞的（更差的不算）：沒有（值得升級）"),
                (5, D, Better, false, "客人的第 5 首受損，店裡只有損壞的：沒有"),
                (5, C, Better, true, "客人的第 5 首損壞，店裡有一卷損壞的：已有"),
                (7, D, Same, true, "客人的第 7 首受損，店裡有兩卷：已有"),
                (1, P, Better, false, "別首（第 1 首）店裡沒有：沒有"),
                (3, P, Off, false, "不顯示：一律不寫"),
            };
            foreach (var (track, cond, mode, want, what) in cases)
                Eq(CassetteRules.StoreHas(counts, track, cond, mode), want, what);
            Check(!CassetteRules.StoreHas(null, 3, P, Better), "沒有卷數（數不出來）：沒有");
            Check(!CassetteRules.StoreHas(new CassetteCounts(), 3, P, Better), "店裡沒有卡帶：沒有");
            Stage2CassetteTrash();
        }

        /// <summary>
        /// 垃圾桶裡今晚會清掉的不算（2026-12-06 審查後加；CassetteRules.Trashed）：垃圾桶底下全部都算清掉，
        /// 夾層（smuggler_bay_mod）本身與夾層底下的留著；沒有要清掉的回 null。假的節點：名稱＋底下有哪些。
        /// </summary>
        static void Stage2CassetteTrash()
        {
            var tree = new Dictionary<string, List<string>>
            {
                ["夾層"] = new List<string> { "夾層裡的卡帶", "夾層裡的箱子", "箱子裡的卡帶" },
                ["箱子"] = new List<string> { "箱子裡的卡帶2" },
            };
            List<string> Under(string x) => tree.TryGetValue(x, out var v) ? v : new List<string>();
            bool IsKept(string x) => x == "夾層";
            string Show(HashSet<string> set) => set == null ? "null" : string.Join(",", set.OrderBy(x => x, StringComparer.Ordinal));
            // 垃圾桶底下：一卷卡帶、一個箱子（裡面一卷）、一個夾層（裡面一卷、一個箱子、箱子裡一卷）
            var under = new List<string> { "卡帶", "箱子", "箱子裡的卡帶2", "夾層", "夾層裡的卡帶", "夾層裡的箱子", "箱子裡的卡帶" };
            Eq(Show(CassetteRules.Trashed(under, IsKept, Under)), Show(new HashSet<string> { "卡帶", "箱子", "箱子裡的卡帶2" }),
                "垃圾桶底下的都算清掉（箱子裡的也是），夾層與夾層底下的（多層也是，照 Rev16 的 IsKeptInTrash）留著");
            Eq(Show(CassetteRules.Trashed(new List<string> { "卡帶", null }, IsKept, Under)), "卡帶", "清單裡有 null：跳過");
            Check(CassetteRules.Trashed(new List<string>(), IsKept, Under) == null, "垃圾桶是空的：null（照舊全部都算）");
            Check(CassetteRules.Trashed<string>(null, IsKept, Under) == null, "拿不到垃圾桶底下的（null）：null");
            Check(CassetteRules.Trashed(new List<string> { "夾層", "夾層裡的卡帶" }, IsKept, Under) == null, "垃圾桶裡只有夾層與它裡面的：沒有要清掉的，null");
            Eq(Show(CassetteRules.Trashed(new List<string> { "夾層", "卡帶" }, IsKept, _ => null)), "卡帶", "夾層底下拿到 null：只留夾層本身");
            // 數卡帶時把清掉的扣掉：自己唯一的那卷丟進垃圾桶 → 客人賣同一首時不寫「已有」（買下剛好補上晚上被清掉的那卷）
            var trashed = CassetteRules.Trashed(new List<string> { "垃圾桶裡的第 3 首" }, IsKept, Under);
            var counts = new CassetteCounts();
            foreach (var x in new[] { "垃圾桶裡的第 3 首" })
                if (trashed == null || !trashed.Contains(x)) counts.Add(3, CassetteCondition.Pristine);
            Check(!CassetteRules.StoreHas(counts, 3, CassetteCondition.Pristine, CassetteHaveMode.SameOrBetter),
                "自己唯一的那卷在垃圾桶：客人賣同一首時不寫「已有」");
            // 垃圾桶外面還有一卷受損的（2026-12-06 審查後補）：沒丟掉的那卷照算
            var trashed2 = CassetteRules.Trashed(new List<string> { "垃圾桶裡的第 3 首完好" }, IsKept, Under);
            var counts2 = new CassetteCounts();
            foreach (var (x, cond) in new[] { ("垃圾桶裡的第 3 首完好", CassetteCondition.Pristine), ("物品欄的第 3 首受損", CassetteCondition.Damaged) })
                if (trashed2 == null || !trashed2.Contains(x)) counts2.Add(3, cond);
            Check(CassetteRules.StoreHas(counts2, 3, CassetteCondition.Damaged, CassetteHaveMode.SameOrBetter),
                "垃圾桶外面有一卷受損的：客人賣受損的那卷算「已有」");
            Check(!CassetteRules.StoreHas(counts2, 3, CassetteCondition.Pristine, CassetteHaveMode.SameOrBetter),
                "垃圾桶外面只有受損的（完好的在垃圾桶）：客人賣完好的那卷不算（一樣或更好）");
        }

        /// <summary>資訊框的三行：由上往下已有（灰）、狀態（白）、曲名（白、換行；貼底）；兩個設定各自獨立。</summary>
        static void Stage2CassetteLines()
        {
            string Show(List<Line> lines) => lines == null ? "null" : string.Join(" / ", lines.Select(l => l.ToString()));
            var all = new Display();
            var three = CassetteRules.Lines(EnL, all, "Perseverance", CassetteCondition.Damaged, true);
            Eq(Show(three), "Have one（Grey） / Damaged / Perseverance", "三行的順序與顏色（已有灰、狀態白、曲名白）");
            Check(!three[0].Wraps && !three[1].Wraps && three[2].Wraps, "曲名照「長文字換行」換行（Line.Wrapping，和 DNA 資料碟的特性一樣），狀態、已有不換行");
            Check(three.All(l => l.Prefix == null && l.Short == l.Text && l.Kind == LineKind.Normal && !l.RichText), "三行都沒有前綴、長短一樣、沒有格式標籤");
            Eq(Show(CassetteRules.Lines(EnL, all, "Perseverance", CassetteCondition.Pristine, false)), "Pristine / Perseverance", "沒有另一卷：只有狀態、曲名（「已有」不寫）");
            Eq(Show(CassetteRules.Lines(EnL, new Display { CassetteTracks = false }, null, CassetteCondition.Corrupted, true)), "Have one（Grey）", "曲名關、已有開：只寫「已有」");
            Check(CassetteRules.Lines(EnL, new Display { CassetteTracks = false }, null, CassetteCondition.Corrupted, false) == null, "曲名關、沒有另一卷：沒有行");
            Eq(Show(CassetteRules.Lines(EnL, all, null, CassetteCondition.Corrupted, false)), "Corrupted", "曲名拿不到（null）：只寫狀態");
            Eq(Show(CassetteRules.Lines(HantL, all, "毅力", CassetteCondition.Pristine, true)), "已有（Grey） / 完好 / 毅力", "繁中：已有 / 完好 / 毅力");
            Eq(Show(CassetteRules.Lines(HansL, all, "毅力", CassetteCondition.Corrupted, true)), "已有（Grey） / 损坏 / 毅力", "簡中：已有 / 损坏 / 毅力");
            Check(new Display().CassetteTracks && new Display().CassetteHave == CassetteHaveMode.SameOrBetter, "Display：曲名預設開、已有預設一樣或更好");
            Check(!Display.AllOff().CassetteTracks && Display.AllOff().CassetteHave == CassetteHaveMode.Off, "全關的一份：曲名關、已有不顯示");
            Eq(CassetteRules.ConditionText(EnL, (CassetteCondition)3), null, "範圍外的狀態沒有字");
        }

        /// <summary>
        /// 狀態的字與「已有」：9 種語言的 csv 逐字是定稿；狀態照遊戲的字去掉前面的空白與括號（讀得到 build/game-text 就比），
        /// 只有俄文的完好是 mod 自己的短字；西文每個都在兩格寬一行（約 12 個字母）以內。
        /// 遊戲的字夾在名稱後面的括號裡，俄德法是小寫；資訊框上狀態字自己一行，照 mod 其他單獨的字首字大寫（翻譯檢查後改），
        /// 所以和遊戲比時首字不分大小寫。
        /// </summary>
        static void Stage2CassetteWords()
        {
            var want = new Dictionary<string, string[]>
            {
                ["en"] = new[] { "Pristine", "Damaged", "Corrupted", "Have one" },
                ["zh"] = new[] { "完好", "受损", "损坏", "已有" },
                ["zh-Hant"] = new[] { "完好", "受損", "損壞", "已有" },
                ["ru"] = new[] { "Безупречная", "Повреждённая", "Испорченная", "Уже есть" },
                ["de"] = new[] { "Tadellos", "Beschädigt", "Defekt", "Vorhanden" },
                ["ja"] = new[] { "使用感なし", "破損", "損傷", "同曲あり" },
                ["fr"] = new[] { "Comme neuve", "Abîmée", "Corrompue", "Déjà en stock" },
                ["es"] = new[] { "Prístina", "Averiada", "Dañada", "Ya tienes" },
                ["pl"] = new[] { "Bez skazy", "Uszkodzona", "Zepsuta", "Już masz" },
            };
            var keys = new[] { "info_cassette_pristine", "info_cassette_damaged", "info_cassette_corrupted", "info_cassette_have_one" };
            var gameKeys = new[] { "item_cassette_pristine", "item_cassette_damaged", "item_cassette_corrupted" };
            string gameText = Path.GetFullPath(Path.Combine(SourceDir(), "..", "..", "..", "..", "build", "game-text"));
            bool haveGame = Directory.Exists(gameText);
            string Strip(string raw) => raw?.Trim().TrimStart('(', '（').TrimEnd(')', '）').Trim();
            string FirstUpper(string w) => string.IsNullOrEmpty(w) ? w : char.ToUpperInvariant(w[0]) + w.Substring(1);
            foreach (var (lang, words) in want)
            {
                var csv = ReadCsv(Path.Combine(Loc.LocalizationDir, lang + ".csv"));
                for (int i = 0; i < keys.Length; i++)
                {
                    Eq(csv.TryGetValue(keys[i], out var v) ? v : null, words[i], $"{lang}.csv {keys[i]}");
                    Check(words[i].Trim() == words[i] && !words[i].Contains('(') && !words[i].Contains('（') && !words[i].Contains('{'), $"{lang} {keys[i]}：沒有括號、佔位符與頭尾空白");
                    if (lang != "zh" && lang != "zh-Hant" && lang != "ja") Check(words[i].Length <= 13, $"{lang} {keys[i]}「{words[i]}」：約 12 個字母以內（兩格寬一行）");
                }
                var s = LangStrings.For(lang);
                Eq(string.Join(",", s.CassetteConditions), string.Join(",", words.Take(3)), $"{lang} Strings 取得到三種狀態（照 CassetteCondition 的順序）");
                Eq(s.HaveOne, words[3], $"{lang} Strings 取得到「已有」");
                Eq(s.Short.HaveOne, words[3], $"{lang} 短的那份也一樣（WithLongPrefixes 不換）");
                if (!haveGame) continue;
                // 繁中照繁中 mod 的譯文（遊戲沒有繁中的字串表），不和遊戲比
                if (lang == "zh-Hant") continue;
                var table = GameTable(gameText, lang, "Item");
                if (table == null) { Check(false, $"{lang} 讀得到遊戲的 Item.json"); continue; }
                for (int i = 0; i < 3; i++)
                {
                    string game = Strip(table.TryGetValue(gameKeys[i], out var g) ? g : null);
                    if (lang == "ru" && i == 0)
                    {
                        // 俄文的完好放不下：mod 自己的短字，不等於遊戲的長原字
                        Eq(game, "в безупречном состоянии", "ru 遊戲的完好是長原字（遊戲更新改了字時回來看還要不要短字）");
                        Check(words[i] != game && words[i].Length < game.Length, "ru 完好是 mod 自己的短字、比遊戲原字短");
                    }
                    else Eq(FirstUpper(words[i]), FirstUpper(game), $"{lang} {keys[i]} 和遊戲的 {gameKeys[i]} 去掉括號一樣（首字不分大小寫）");
                }
            }
            if (!haveGame) Console.WriteLine("（沒有 build/game-text：卡帶的狀態字只比清單）");
            Loc.Use(Lang.En);
            LangStrings.For(Lang.En);
        }

        /// <summary>心智重編程器的行：充能、冷卻 &gt; 0 時剩幾天（長短照前綴長短），冷卻 0 時沒有天數；充能那行的格式。</summary>
        static void Stage2Mind()
        {
            string Show(List<Line> lines) => string.Join(" / ", lines.Select(l => l.Text + "|" + l.Short + (l.Color == LineColor.White ? "" : "（" + l.Color + "）")));
            Eq(Show(Rules.MindLines(EnL, "Charge: 3", 0)), "Charge: 3|Charge: 3", "冷卻 0：只有充能（不另外寫就緒）");
            Eq(Show(Rules.MindLines(EnL, "Charge: 0", 10)), "10 days|10d / Charge: 0|Charge: 0", "冷卻 10 天：充能在上、天數在下，長「10 days」短「10d」");
            Eq(Show(Rules.MindLines(EnL, "Charge: 2", 1)), "1 day|1d / Charge: 2|Charge: 2", "剩 1 天（明天早上冷卻完）：單數");
            Eq(Show(Rules.MindLines(HantL, "充能：3", 5)), "剩5天|5天 / 充能：3|充能：3", "繁中：充能：3 / 剩5天（短的 5天）");
            Eq(Show(Rules.MindLines(HansL, "充能：3", 5)), "剩5天|5天 / 充能：3|充能：3", "簡中");
            Eq(Show(Rules.MindLines(EnL, null, 5)), "5 days|5d", "充能的字拿不到（照理不會）：只寫天數");
            Check(Rules.MindLines(EnL, "Charge: 3", -1).Count == 1, "冷卻是負的（照理不會）：沒有天數");
            Check(Rules.MindLines(EnL, "Charge: 3", 5).All(l => l.Color == LineColor.White && !l.Wraps && l.Prefix == null), "兩行都是白字、不換行、沒有前綴");
            // 充能那行的格式：遊戲的字代一個記號數字取回來、切兩段
            foreach (var (formatted, before, after) in new[]
            {
                ("Charge: 12345", "Charge: ", ""), ("充能：12345", "充能：", ""), ("Charge : 12345", "Charge : ", ""), ("Заряд: 12345", "Заряд: ", ""), ("12345 charge", "", " charge"),
            })
            {
                Check(Rules.MindChargeParts(formatted, "12345", out var b, out var a) && b == before && a == after, $"切兩段「{formatted}」");
                Eq(Rules.MindChargeText(b, a, 7), before + "7" + after, $"接數字「{formatted}」");
            }
            foreach (var bad in new[] { "mech_mind_reprogrammer_charge", "", null, "Charge: {0}" })
                Check(!Rules.MindChargeParts(bad, "12345", out _, out _), $"找不到記號（「{bad ?? "null"}」：字串表還沒載入、回 key）：不收");
            Eq(Rules.MindChargeText(Rules.MindChargeFallback, "", 3), "Charge: 3", "拿不到遊戲的字時用英文的 Charge: 3");
            Eq(Rules.MindChargeText(null, null, 12), "12", "前後段是 null 也不出錯");
            // 讀得到 build/game-text 時：8 種語言的 mech_mind_reprogrammer_charge 代記號數字都切得出來
            string gameText = Path.GetFullPath(Path.Combine(SourceDir(), "..", "..", "..", "..", "build", "game-text"));
            if (!Directory.Exists(gameText)) { Console.WriteLine("（沒有 build/game-text：充能的字只比上面的例子）"); return; }
            foreach (var code in new[] { "en", "zh", "ru", "de", "ja", "fr", "es", "pl" })
            {
                var table = GameTable(gameText, code, "Mechanic");
                string raw = table != null && table.TryGetValue("mech_mind_reprogrammer_charge", out var v) ? v : null;
                Check(raw != null && raw.Contains("{0}"), $"{code} 遊戲有 mech_mind_reprogrammer_charge、有 {{0}}");
                if (raw == null) continue;
                Check(Rules.MindChargeParts(raw.Replace("{0}", "12345"), "12345", out var b, out var a) && b.Length > 0, $"{code} 充能的字切得出來：「{b}」「{a}」");
            }
        }

        /// <summary>心智重編程器的 ✓：自己的、用得上才畫，跟著「顯示心智重編程器」、不跟完成與增壓器；箱子上的 ✓。</summary>
        static void Stage2MindIcons()
        {
            const OtherKind M = OtherKind.MindReprogrammer;
            var usable = MachineLogic.OtherStatus(M, new OtherFacts { Owned = true, MindUsable = true });
            Check(usable.Mind && !usable.Done && !usable.Ready && usable.Icon == StatusIcon.None && !usable.IsEmpty, "自己的、用得上：Mind 的記號（不併進 Done、Ready）");
            Eq(usable.ToString(), "可用", "除錯 log 的字：可用");
            Check(MachineLogic.OtherStatus(M, new OtherFacts { Owned = false, MindUsable = true }).IsEmpty, "客人的：不畫");
            Check(MachineLogic.OtherStatus(M, new OtherFacts { Owned = true, MindUsable = false }).IsEmpty, "自己的、冷卻中或充能不夠：不畫");
            Check(!MachineLogic.IsAnimal(M), "算在箱子上的機器那一邊");
            Eq(MachineLogic.OtherKindOf("mind_reprogrammer"), M, "identifier mind_reprogrammer 走非機器的路");
            Check(!usable.Equals(default) && !usable.Equals(new ItemStatus(StatusIcon.None, false, false, true)) && !usable.Equals(new ItemStatus(StatusIcon.None, true)),
                "Equals 分得出 Mind（和就緒、完成不一樣）");
            Eq(new ItemStatus(StatusIcon.Warning, true, false, true, true).ToString(), "警告＋完成＋就緒＋可用", "除錯 log 的字：全部接起來");

            // 畫出來（Visible）：只看「顯示心智重編程器」
            string V(IconSettings cfg, ItemStatus s) => cfg.Visible(s).ToString();
            Eq(V(new IconSettings(), usable), "完成", "預設：畫 ✓");
            Eq(V(new IconSettings { MindReprogrammer = false }, usable), "無", "顯示心智重編程器關掉：不畫");
            Eq(V(new IconSettings { TurboReady = false }, usable), "完成", "增壓器就緒圖示關掉：照樣 ✓（不跟增壓器）");
            Eq(V(new IconSettings { Done = false }, usable), "完成", "顯示完成圖示關掉：照樣 ✓（不跟完成）");
            Check(!new IconSettings().Visible(usable).Mind, "Visible 回的不帶 Mind 的記號");
            var onlyMind = new IconSettings { Warning = false, Idle = IdleIconMode.Off, Done = false, TurboReady = false, MindReprogrammer = true };
            Check(onlyMind.AnySwitch && onlyMind.WithFullInfo, "只開顯示心智重編程器：照樣算圖示");
            Check(new IconSettings { Mode = StatusIconMode.Always, Warning = false, Idle = IdleIconMode.Off, Done = false, TurboReady = false }.WithoutKey, "Always、只開心智重編程器：常駐");
            Check(!new IconSettings { Mode = StatusIconMode.Off }.WithFullInfo, "狀態圖示不顯示：不畫");
            Check(new IconSettings().MindReprogrammer, "IconSettings：顯示心智重編程器預設開");
            // Switched、Merge 帶著記號
            Check(new IconSettings().Switched(usable).Mind && !new IconSettings { MindReprogrammer = false }.Switched(usable).Mind, "Switched：照開關帶著 Mind");
            Check(IconSettings.Merge(usable, default).Mind && IconSettings.Merge(default, usable).Mind, "Merge：任何一份有就帶著");
            Check(FishRules.MergeIntoRas(new ItemStatus(StatusIcon.None, false, false, false, true), 1, 0).Mind, "MergeIntoRas 也帶著（照理養殖系統不會有）");

            // 箱子：AddOther、Minds 另外記、照「在箱子上顯示機器圖示」的 ✓ 那一類
            var box = new BoxSummary();
            box.AddOther(usable);
            Eq((box.Others, box.Minds, box.Ready, box.Done, box.Machines), (1, 1, 0, 0, 0), "箱子：心智重編程器算 Others、Minds 1");
            Eq(box.MachineSideCount, 1, "除錯 log：算在機器那一邊一個");
            Eq(box.ToString(), "警告 0、閒置 0、空機器 0、完成 0、可用 1（0 台、其他 1 個）", "全店核對的字多「可用」");
            var box2 = new BoxSummary();
            box2.AddOther(new ItemStatus(StatusIcon.None, false, false, true));
            Check(!box.Equals(box2), "箱子：只差 Minds、Ready 也算不一樣");
            string Drawn(IconSettings cfg, BoxSummary b) => cfg.Visible(cfg.BoxStatus(b)).ToString();
            Eq(new IconSettings().BoxStatus(box).ToString(), "可用", "箱子：換算完帶 Mind 的記號（不併進 Done、Ready）");
            Eq(Drawn(new IconSettings(), box), "完成", "箱子：用得上的心智重編程器 → ✓");
            Eq(Drawn(new IconSettings { MindReprogrammer = false }, box), "無", "箱子：顯示心智重編程器關掉 → 不畫（換設定不用重建快照）");
            Eq(Drawn(new IconSettings { TurboReady = false, Done = false }, box), "完成", "箱子：完成、增壓器都關，心智重編程器開 → 照樣 ✓");
            foreach (var mode in new[] { ContainerIconMode.Off, ContainerIconMode.WarningOnly, ContainerIconMode.WarningAndIdle })
                Eq(Drawn(new IconSettings { Containers = mode }, box), "無", $"箱子：在箱子上顯示機器圖示是 {mode} → 沒有 ✓");
            Check(onlyMind.ShowsContainers && !new IconSettings { Warning = false, Idle = IdleIconMode.Off, Done = false, TurboReady = false, Containers = ContainerIconMode.WarningAndIdle }.ShowsContainers,
                "箱子要不要查：只開心智重編程器、下拉全部 → 查；下拉不是全部 → 不查");
            Check(!new IconSettings { Warning = false, Idle = IdleIconMode.Off, Done = false, TurboReady = false, MindReprogrammer = false }.ShowsContainers, "全關：不查");
            // 混在一起：⚠ 的機器＋用得上的心智重編程器
            var mixed = new BoxSummary();
            mixed.Add(new ItemStatus(StatusIcon.Warning, false));
            mixed.AddOther(usable);
            Eq(Drawn(new IconSettings(), mixed), "警告＋完成", "箱子：⚠ 的機器＋心智重編程器 → ⚠＋✓");
            Eq(Drawn(new IconSettings { MindReprogrammer = false }, mixed), "警告", "箱子：顯示心智重編程器關掉 → 只剩 ⚠");
        }

        /// <summary>物品頁的四個新設定：順序、種類、預設、key、讀寫、不影響快照、不跟狀態圖示變灰、Settings 讀進 Display／IconSettings。</summary>
        static void Stage2Settings()
        {
            var all = SettingDefs.All;
            var items = all.Where(d => d.Page == SettingPage.Items).Select(d => d.Key).ToList();
            Eq(string.Join(",", items.Skip(items.Count - 4)), "ShowWineValue,ShowCalories,ShowCassetteTracks,ShowCassetteHaveOne",
                "物品頁：酒的價值後面依序是熱量、卡帶的曲名、卡帶的「已有」（物品頁最後；心智重編程器搬到機器頁）");
            Eq(items.Count, 14, "物品頁 14 列（頁區固定 7 列高、超過的捲動）");
            Eq(SettingDefs.ShowMindReprogrammer.Page, SettingPage.Machines, "顯示心智重編程器在機器頁");
            var calories = SettingDefs.ShowCalories;
            var tracks = SettingDefs.ShowCassetteTracks;
            var have = SettingDefs.ShowCassetteHaveOne;
            var mind = SettingDefs.ShowMindReprogrammer;
            Check(calories.IsToggle && calories.Default == 1 && calories.Key == "ShowCalories", "顯示熱量：開關、預設開");
            Check(tracks.IsToggle && tracks.Default == 1 && tracks.Key == "ShowCassetteTracks", "顯示音樂卡帶的曲名：開關、預設開");
            Check(have.IsChoice && have.Key == "ShowCassetteHaveOne" && have.NameOf(have.Default) == "SameOrBetter" && string.Join(",", have.Choices) == "Off,SameOrBetter,SameCondition",
                "顯示音樂卡帶的「已有」：三選一、預設一樣或更好");
            Check(mind.IsToggle && mind.Default == 1 && mind.Key == "ShowMindReprogrammer", "顯示心智重編程器：開關、預設開");
            foreach (var d in new[] { calories, tracks, have, mind })
            {
                Check(!SettingDefs.AffectsSnapshot(d), $"{d.Key} 不影響全店快照（快照存原始的卷數、台數）");
                Check(SettingDeps.IsEnabled(d, x => x.Key == "StatusIcons" ? (int)StatusIconMode.Off : x.Default), $"{d.Key} 不跟「狀態圖示」變灰（也管行）");
            }
            // 舊的檔沒有這四個 key：用預設、不記 log；讀得回來；讀不懂記一行
            var problems = new List<string>();
            var v = SettingValues.Parse(new Dictionary<string, string> { ["KeyMode"] = "Hold" }, problems);
            Check(v.On(calories) && v.On(tracks) && v.Get(have) == (int)CassetteHaveMode.SameOrBetter && v.On(mind) && problems.Count == 0, "1.7.0 的檔（沒有這四個 key）：預設、不記 log");
            v = SettingValues.Parse(new Dictionary<string, string>
            {
                ["ShowCalories"] = "false", ["ShowCassetteTracks"] = "False", ["ShowCassetteHaveOne"] = " samecondition ", ["ShowMindReprogrammer"] = "false",
            }, problems);
            Check(!v.On(calories) && !v.On(tracks) && v.Get(have) == (int)CassetteHaveMode.SameCondition && !v.On(mind) && problems.Count == 0, "讀得回來（不分大小寫、去空白）");
            v = SettingValues.Parse(new Dictionary<string, string> { ["ShowCassetteHaveOne"] = "Always" }, problems);
            Check(v.Get(have) == (int)CassetteHaveMode.SameOrBetter, "讀不懂：預設");
            Eq(string.Join("、", problems), "ShowCassetteHaveOne＝Always", "讀不懂：記一行");
            var sv = new SettingValues();
            sv.Set(have, (int)CassetteHaveMode.Off);
            sv.Set(mind, 0);
            Eq(sv.Entries().First(x => x.key == have.Key).name, "Off", "寫出 Off");
            Eq(sv.Entries().First(x => x.key == mind.Key).name, "false", "寫出 false");
            Eq(sv.ResetPage(SettingPage.Items), 1, "恢復物品頁：「已有」回到預設（心智重編程器在機器頁）");
            Eq(sv.ResetPage(SettingPage.Machines), 1, "恢復機器頁：心智重編程器回到預設");
            var old = SettingDefs.All.Where(x => !new[] { "ShowCalories", "ShowCassetteTracks", "ShowCassetteHaveOne", "ShowMindReprogrammer" }.Contains(x.Key))
                .ToDictionary(x => x.Key, x => x.NameOf(x.Default));
            problems.Clear();
            var fromOld = SettingValues.FromOldConfig(old, problems, new List<string>());
            Check(fromOld.On(calories) && fromOld.On(tracks) && fromOld.Get(have) == (int)CassetteHaveMode.SameOrBetter && fromOld.On(mind) && problems.Count == 0, "從舊 ModConfig 搬（沒有這四個 key）：預設");
            // Settings 讀進 Display、IconSettings、ReadContext（碰 Unity 那一半的原始碼）
            string settings = File.ReadAllText(Path.Combine(SourceDir(), "..", "src", "Settings.cs"));
            Check(settings.Contains("Calories = On(SettingDefs.ShowCalories),") && settings.Contains("CassetteTracks = On(SettingDefs.ShowCassetteTracks),")
                && settings.Contains("CassetteHave = (CassetteHaveMode)Get(SettingDefs.ShowCassetteHaveOne),"), "Settings.ReadDisplay 讀熱量、卡帶的兩個");
            Check(settings.Contains("MindReprogrammer = On(SettingDefs.ShowMindReprogrammer),") && settings.Contains("internal static bool ShowMindReprogrammer => On(SettingDefs.ShowMindReprogrammer);"),
                "Settings：IconSettings 與 ReadContext 都照顯示心智重編程器");
        }

        /// <summary>
        /// 四個設定的名稱與說明：en、zh、zh-Hant 逐字是定稿（例子照資訊框的字填），9 種語言都有字、沒有殘留的佔位符；
        /// 例子拿不到遊戲的字時用英文。
        /// </summary>
        static void Stage2Tips()
        {
            var oldTrack = Tips.TrackExample;
            var oldCharge = Tips.MindCharge;
            var oldUnit = Tips.FeedUnit;
            try
            {
                // 照 Init 的接法給假的遊戲字（CassetteReader.TrackName(1)、MindReader.ChargeText、FeedReader.UnitText）
                Tips.TrackExample = () => Loc.Code == "en" ? "Perseverance" : Loc.Code != null && Loc.Code.StartsWith("zh", StringComparison.Ordinal) ? "毅力" : "Wytrwałość";
                Tips.MindCharge = n => (Loc.Code != null && Loc.Code.StartsWith("zh", StringComparison.Ordinal) ? "充能：" : "Charge: ") + n;
                Tips.FeedUnit = () => FeedRules.UnitFor(Loc.Code, Loc.Code == "zh" ? "千卡" : "kcal");
                var finals = new (string lang, string[] labels, string[] tips, string[] options)[]
                {
                    ("en",
                        new[] { "Show calories", "Show Music Cassette tracks", "Show \"Have one\" on Music Cassettes", "Show Mind Reprogrammer" },
                        new[]
                        {
                            "Show how many calories food and animal feed have, for example 1200kcal.",
                            "Show the track and condition of a Music Cassette, for example Perseverance and Damaged.",
                            "Mark a Music Cassette a customer is selling with Have one when your store already has the same track.\nOff = don't show\nSame or better = a copy in the same or better condition counts\nSame condition = only a copy in the same condition counts, for collecting every condition",
                            "Show a Mind Reprogrammer's charge, for example Charge: 3, and how many days of cooldown are left, for example 5 days. Shows a check mark when the cooldown is over and it has enough charge to use.",
                        },
                        new[] { "Off", "Same or better", "Same condition" }),
                    ("zh",
                        new[] { "显示热量", "显示音乐磁带的曲名", "显示音乐磁带的“已有”", "显示心智重编程器" },
                        new[]
                        {
                            "显示食物和饲料的热量，例如1200kcal。",
                            "显示音乐磁带的曲名和状态，例如毅力、受损。",
                            "客人卖的音乐磁带，店里已经有同一首时标出已有。\n不显示＝不显示\n一样或更好＝有状态一样或更好的就算\n同一状态＝要状态一样才算，适合三种状态都要收集的时候",
                            "显示心智重编程器的充能，例如充能：3，和冷却还剩几天，例如剩5天。冷却结束、充能也够用时显示对勾。",
                        },
                        new[] { "不显示", "一样或更好", "同一状态" }),
                    ("zh-Hant",
                        new[] { "顯示熱量", "顯示音樂卡帶的曲名", "顯示音樂卡帶的「已有」", "顯示心智重編程器" },
                        new[]
                        {
                            "顯示食物和飼料的熱量，例如1200kcal。",
                            "顯示音樂卡帶的曲名和狀態，例如毅力、受損。",
                            "客人賣的音樂卡帶，店裡已經有同一首時標出已有。\n不顯示＝不顯示\n一樣或更好＝有狀態一樣或更好的就算\n同一狀態＝要狀態一樣才算，適合三種狀態都要收集的時候",
                            "顯示心智重編程器的充能，例如充能：3，和冷卻還剩幾天，例如剩5天。冷卻結束、充能也夠用時顯示勾號。",
                        },
                        new[] { "不顯示", "一樣或更好", "同一狀態" }),
                };
                var defs = new[] { SettingDefs.ShowCalories, SettingDefs.ShowCassetteTracks, SettingDefs.ShowCassetteHaveOne, SettingDefs.ShowMindReprogrammer };
                foreach (var (lang, labels, tips, options) in finals)
                {
                    Loc.Use(lang);
                    var s = LangStrings.For(lang);
                    for (int i = 0; i < defs.Length; i++)
                    {
                        Eq(defs[i].Label(), labels[i], $"{lang} {defs[i].Key} 名稱的定稿");
                        Eq(defs[i].Tip(s), tips[i], $"{lang} {defs[i].Key} 說明的定稿");
                    }
                    Eq(string.Join("|", SettingDefs.ShowCassetteHaveOne.ChoiceLabels.Select(f => f())), string.Join("|", options), $"{lang} 「已有」的三個選項");
                    // 名稱引號裡的字和資訊框的「已有」一樣
                    Check(labels[2].Contains(s.HaveOne), $"{lang} 「已有」的名稱引號裡是資訊框的字「{s.HaveOne}」");
                }
                // 9 種語言：名稱、說明有字、沒有殘留的佔位符；說明的例子用的是那個語言的資訊框字
                foreach (var lang in new[] { "en", "zh", "zh-Hant", "ru", "de", "ja", "fr", "es", "pl" })
                {
                    Loc.Use(lang);
                    var s = LangStrings.For(lang);
                    foreach (var d in defs)
                    {
                        string label = d.Label(), tip = d.Tip(s);
                        Check(!string.IsNullOrWhiteSpace(label) && !label.StartsWith("cfg_", StringComparison.Ordinal), $"{lang} {d.Key} 名稱：{label}");
                        Check(!string.IsNullOrWhiteSpace(tip) && !tip.StartsWith("cfg_", StringComparison.Ordinal) && !tip.Contains('{') && !tip.Contains('}'), $"{lang} {d.Key} 說明有字、沒有佔位符");
                    }
                    Check(SettingDefs.ShowCassetteTracks.Tip(s).Contains(s.CassetteConditions[(int)CassetteCondition.Damaged]), $"{lang} 曲名的說明裡的狀態是資訊框的「受損」");
                    Check(SettingDefs.ShowCassetteHaveOne.Tip(s).Contains(s.HaveOne), $"{lang} 「已有」的說明裡是資訊框的字");
                    Check(SettingDefs.ShowMindReprogrammer.Tip(s).Contains(s.DaysText(5)), $"{lang} 心智重編程器的說明裡是資訊框的剩幾天（長的）");
                    Check(SettingDefs.ShowCassetteHaveOne.ChoiceLabels.All(f => !string.IsNullOrWhiteSpace(f()) && !f().StartsWith("opt_", StringComparison.Ordinal)), $"{lang} 「已有」的選項都有字");
                    // 說明裡的選項名稱和下拉的字一樣（選項一個一行「選項＝意思」）
                    string haveTip = SettingDefs.ShowCassetteHaveOne.Tip(s);
                    foreach (var f in SettingDefs.ShowCassetteHaveOne.ChoiceLabels)
                        Check(haveTip.Contains("\n" + f() + " =") || haveTip.Contains("\n" + f() + "＝"), $"{lang} 「已有」的說明列了選項「{f()}」");
                }
                // 拿不到遊戲的字：英文
                Loc.Use(Lang.En);
                Tips.TrackExample = null;
                Tips.MindCharge = null;
                Check(Tips.CassetteTracks(EnL).Contains("for example Perseverance and Damaged"), "沒給曲名：Perseverance");
                Check(Tips.MindReprogrammer(EnL).Contains("for example Charge: 3,"), "沒給充能的字：Charge: 3");
                Tips.TrackExample = () => throw new InvalidOperationException("測試");
                Tips.MindCharge = _ => throw new InvalidOperationException("測試");
                Check(Tips.CassetteTracks(EnL).Contains("Perseverance") && Tips.MindReprogrammer(EnL).Contains("Charge: 3"), "取遊戲的字出錯：照樣有說明（英文的例子）");
                Tips.TrackExample = () => "";
                Tips.MindCharge = _ => null;
                Check(Tips.CassetteTracks(EnL).Contains("Perseverance") && Tips.MindReprogrammer(EnL).Contains("Charge: 3"), "取到空的：英文的例子");
            }
            finally
            {
                Tips.TrackExample = oldTrack;
                Tips.MindCharge = oldCharge;
                Tips.FeedUnit = oldUnit;
                Loc.Use(Lang.En);
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>
        /// ✓ 的特性要不要交給遊戲的 CanApply（2026-12-06 審查後改；Rules.MindPerkWorthAsking）：照遊戲視窗 RebuildList 跳過沒生效的非正面特性，
        /// 充能不到點數（|cost|）的也跳過。特性與點數照遊戲 StartingPerkList 裡能改的 16 個（Rev16）。
        /// </summary>
        static void Stage2MindPerks()
        {
            foreach (var (active, positive, cost, charge, want, what) in new (bool, bool, int, int, bool, string)[]
            {
                (false, false, 0, 0, false, "沒生效的 NEUTRAL（careful_scavenger）、0 點、充能 0：視窗沒有那一列 → 不算（原本 CanApply 回 true，充能 0 也打勾）"),
                (false, false, 0, 5, false, "沒生效的 NEUTRAL、充能 5：一樣不算（不看充能）"),
                (false, true, 2, 3, true, "沒生效的 POSITIVE（alert）2 點、充能 3：交給 CanApply"),
                (false, true, 2, 2, true, "沒生效的 POSITIVE 2 點、充能剛好 2：交給 CanApply"),
                (false, true, 2, 1, false, "沒生效的 POSITIVE 2 點、充能 1：不夠，不叫 CanApply"),
                (true, false, -1, 1, true, "生效中的 NEGATIVE（nicotine_addiction）-1 點、充能 1：交給 CanApply（點數取絕對值）"),
                (true, false, -3, 2, false, "生效中的 NEGATIVE（awful_negotiator）-3 點、充能 2：不夠"),
                (true, false, -4, 4, true, "生效中的 NEGATIVE（ascetic）-4 點、充能 4：交給 CanApply"),
                (true, false, 0, 0, true, "生效中的 careful_scavenger（0 點）、充能 0：交給 CanApply（拿掉不花充能，遊戲的按鈕按得下去）"),
                (false, false, -1, 9, false, "沒生效的 NEGATIVE、充能 9：視窗沒有那一列 → 不算"),
                (true, true, 1, 0, false, "生效中的 POSITIVE（short_sleeper）1 點、充能 0：拿掉也要 1 點，不夠"),
                (true, true, 1, 1, true, "生效中的 POSITIVE 1 點、充能 1：交給 CanApply"),
            })
                Eq(Rules.MindPerkWorthAsking(active, positive, cost, charge), want, what);
        }

        /// <summary>碰 Unity 那一半的原始碼：熱量接在本來的行後面、卡帶與心智重編程器的分支、全店的卡帶、ReadContext 與快照、Init、Rev13 的讀法。</summary>
        static void Stage2Source()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Src(string name) => File.ReadAllText(Path.Combine(root, "mod", "src", name));
            string Code(string raw) => Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", "");
            string reader = Code(Src("ItemReader.cs"));
            // 熱量：Read 裡、ReadBody 之後、WithExtras 之前；開關、tag、魚那條路不加
            string read = Body(reader, "internal static List<Line> Read(GameItem item, ReadContext ctx, out ItemStatus status)");
            int bodyAt = read.IndexOf("var body = ReadBody(item, ctx, out status, out var cage);", StringComparison.Ordinal);
            int calAt = read.IndexOf("if (ctx.D.Calories && item.IsTag(CalorieTag) && FishReader.SpeciesOf(item) == null)", StringComparison.Ordinal);
            int extrasAt = read.IndexOf("return Rules.WithExtras(body, ctx.S, ReadExtras(item, ctx.D, cage), ctx.D);", StringComparison.Ordinal);
            Check(bodyAt > 0 && calAt > bodyAt && extrasAt > calAt, "熱量那行：本來的行（含取過的名稱）後面、熱度這些前面");
            Check(read.Contains("body.Add(FeedRules.CalorieLine(TagInt(item, CalorieTag), FeedReader.UnitText()));"), "熱量：TagInt 讀當下的 tag、單位和飼料分配器同一個（FeedReader.UnitText）");
            Check(reader.Contains("const string CalorieTag = \"CALORIE_VALUE_TAG\";"), "熱量的 tag 是 FoodItemHelper.CALORIE_VALUE_TAG");
            // 卡帶：魚的分支前面、else if；「已有」從快照拿
            string body = Body(reader, "static List<Line> ReadBody(GameItem item, ReadContext ctx, out ItemStatus status, out CageFacts? cage)");
            int cassetteAt = body.IndexOf("else if (CassetteReader.TryRead(item, out int cassetteTrack, out var cassetteCondition))", StringComparison.Ordinal);
            int fishAt = body.IndexOf("else if (FishReader.SpeciesOf(item) is FishSpecies species)", StringComparison.Ordinal);
            Check(cassetteAt > 0 && fishAt > cassetteAt, "ReadBody：卡帶的分支（else if，在魚前面）");
            string cassette = cassetteAt > 0 && fishAt > cassetteAt ? body.Substring(cassetteAt, fishAt - cassetteAt) : "";
            Check(cassette.Contains("bool have = haveMode != CassetteHaveMode.Off && CassetteRules.AsksHaveOne(GeneralHelper.IsItemOwned(item), haveMode)")
                && cassette.Contains("&& ctx.HaveCassette(cassetteTrack, cassetteCondition, haveMode);")
                && cassette.Contains("CassetteReader.TrackName(cassetteTrack)") && cassette.Contains("body = CassetteRules.Lines("),
                "ReadBody：「已有」不顯示、自己的卡帶時不碰快照、曲名照語言取遊戲的字");
            Check(reader.Contains("internal bool HaveCassette(int track, CassetteCondition condition, CassetteHaveMode mode) =>")
                && reader.Contains("Snapshot().HasCassette(track, condition, mode);"), "ReadContext.HaveCassette 從這一輪的快照拿");
            string scan = Code(Src("StoreScan.cs"));
            string has = Body(scan, "internal bool HasCassette(int track, CassetteCondition condition, CassetteHaveMode mode)");
            Check(has.Contains("if (_cassettes == null)") && has.Contains("_cassettes = CassetteReader.Collect(_all);") && has.Contains("_cassettes = new CassetteCollection();"),
                "StoreScan：全店的卡帶第一次問到才數、跟著這一份（出錯當作沒有）");
            Check(!Body(scan, "void BuildBoxParts(bool perf, long t, ref long statusTicks, ref long boxTicks)").Contains("_cassettes"), "箱子每 2 秒的更新不丟卡帶");
            string cr = Code(Src("CassetteReader.cs"));
            string collect = Body(cr, "internal static CassetteCollection Collect(List<GameItem> store)");
            Check(collect.Contains("var entry = EmporiumEntry.Instance;") && collect.Contains("if (entry != null)") && collect.Contains("foreach (var item in player.FindAllChildItems()) c.TryAdd(item);"),
                "Collect：全店清單＋卡帶播放器的兩格（EmporiumEntry 用 != null 判斷）");
            Check(collect.Contains("var trashed = entry != null ? TrashedItems(entry) : null;")
                && collect.Contains("if (trashed == null || !trashed.Contains(item)) c.TryAdd(item);"),
                "Collect：清單裡垃圾桶底下今晚會清掉的不算，一份快照只找一次、拿不到時照舊（2026-12-06 審查後加）");
            string trash = Body(cr, "static HashSet<GameItem> TrashedItems(EmporiumEntry entry)");
            Check(trash.Contains("var trashcan = entry.trashcan;") && trash.Contains("if (trashcan == null) return null;")
                && trash.Contains("CassetteRules.Trashed(GraphUtils.FindAllChildrenType<GameItem>(trashcan),")
                && trash.Contains("x => x.IsID(SmugglerBayMod), x => GraphUtils.FindAllChildrenType<GameItem>(x));")
                && cr.Contains("const string SmugglerBayMod = \"smuggler_bay_mod\";"),
                "TrashedItems：照 ClearTrash 從 trashcan 往下找、扣掉夾層（smuggler_bay_mod）裡的");
            Check(trash.Contains("catch (Exception e)") && trash.Contains("ItemQuickInfoMod.LogOnce(\"找垃圾桶裡的物品\", e);") && trash.Contains("return null;"),
                "TrashedItems：出錯 LogOnce、回 null（照舊全部都算）");
            Check(cr.Contains("!GeneralHelper.IsItemOwned(item)") && cr.Contains("if (_items.Add(item)) Counts.Add(track, condition);"), "Collect：只算自己的、同一個物品只算一次");
            string tryAdd = Body(cr, "internal void TryAdd(GameItem item)");
            Check(tryAdd.Contains("|| item.IsTag(BehindLockTag)") && !tryAdd.Contains("!item.IsTag(BehindLockTag)")
                && cr.Contains("const string BehindLockTag = \"ITEM_BEHIND_LOCK_TAG\";")
                && tryAdd.IndexOf("item.IsTag(BehindLockTag)", StringComparison.Ordinal) < tryAdd.IndexOf("if (_items.Add(item))", StringComparison.Ordinal),
                "Collect：鎖在箱子裡的卡帶不算（沒開的證物箱，照遊戲與 HasOwnConverter 跳過 ITEM_BEHIND_LOCK_TAG）");
            // 決定 514：箱子上的圖示也不算鎖在箱子裡的（機器、反應爐、其他物品三段都在記到箱子前跳過；機器自己的狀態照算）
            string boxParts = Body(scan, "void BuildBoxParts(bool perf, long t, ref long statusTicks, ref long boxTicks)");
            int statusLoop = boxParts.IndexOf("foreach (var kv in _status)", StringComparison.Ordinal);
            int reactorLoop = boxParts.IndexOf("ReactorHelper.IsReactor(item)", StringComparison.Ordinal);
            int otherLoop = boxParts.IndexOf("var kind = ItemReader.OtherKindOf(item);", StringComparison.Ordinal);
            Check(statusLoop > 0 && reactorLoop > statusLoop && otherLoop > reactorLoop
                && boxParts.IndexOf("if (item.IsTag(BehindLockTag)) continue;", statusLoop, StringComparison.Ordinal) is int s1 && s1 > statusLoop && s1 < reactorLoop
                && s1 < boxParts.IndexOf("var box = ctx.ParentOf(item.parentInventory);", statusLoop, StringComparison.Ordinal)
                && boxParts.IndexOf("|| item.IsTag(BehindLockTag) ||", reactorLoop, StringComparison.Ordinal) is int s2 && s2 > reactorLoop && s2 < otherLoop
                && boxParts.Contains("if (kind == OtherKind.None || item.IsTag(BehindLockTag)) continue;")
                && !boxParts.Contains("!item.IsTag(BehindLockTag)"),
                "BuildBoxParts：箱子上的圖示跳過鎖在箱子裡的（機器、反應爐、其他物品三段）");
            Check(Regex.Matches(boxParts, @"BehindLockTag").Count == 3, "BuildBoxParts：只有記到箱子的三段跳過，機器自己的狀態（_status）照算");
            Check(!cr.Contains("_items.Contains(item)") && cr.Contains("internal bool Has(int track, CassetteCondition condition, CassetteHaveMode mode) => CassetteRules.StoreHas(Counts, track, condition, mode);"),
                "「已有」只問客人賣的：不扣掉自己");
            Check(cr.Contains("const string CassetteTag = \"CASSETTE_TAG\";") && cr.Contains("CassetteRules.TryParse(item.identifier, out track, out condition) && item.IsTag(CassetteTag)"),
                "認卡帶：identifier＋CASSETTE_TAG");
            string trackName = Body(cr, "internal static string TrackName(int track)");
            Check(trackName.Contains("LocHelper.GetLocalizedOrDefault(\"Item\", key, CassetteRules.TrackFallback(track))") && trackName.Contains(": LocHelper.GetLocalizedItem(key);")
                && trackName.Contains("track >= CassetteRules.SecondAlbumFirst"), "曲名照遊戲的取法：第二張專輯 GetLocalizedOrDefault、第一張 GetLocalizedItem");
            Check(trackName.Contains("string.Equals(name, key, StringComparison.Ordinal)) return CassetteRules.TrackFallback(track);") && trackName.Contains("if (code != null) _names[track] = name;"),
                "曲名：取到 key 本身時不存、照語言快取");
            // 物品進出、擁有權的攔截照舊（播放器的兩格是 GameGridInventory；買下客人的卡帶經過 SetItemOwned）
            string patches = Src("Patches.cs");
            Check(patches.Contains("AccessTools.DeclaredMethod(typeof(GameGridInventory), \"UncheckedAccept\"") && patches.Contains("AccessTools.DeclaredMethod(typeof(GameGridInventory), \"Expel\"")
                && patches.Contains("AccessTools.DeclaredMethod(typeof(GeneralHelper), \"SetItemOwned\""), "播放器的兩格放進拿出、買下都有攔（快照重建）");

            // 心智重編程器：ReadBody 的分支、OtherStatus 的開關、Facts、OtherKindOf 看 tag
            int cageAt = body.IndexOf("if (other == OtherKind.Cage)", StringComparison.Ordinal);
            int mindAt = body.IndexOf("else if (other == OtherKind.MindReprogrammer)", StringComparison.Ordinal);
            int generalAt = body.IndexOf("else if (other != OtherKind.None) status = OtherStatus(item, other, ctx);", StringComparison.Ordinal);
            Check(cageAt > 0 && mindAt > cageAt && generalAt > mindAt, "ReadBody：心智重編程器在動物籠與其他非機器的物品之間");
            string mindBranch = mindAt > 0 && generalAt > mindAt ? body.Substring(mindAt, generalAt - mindAt) : "";
            Check(mindBranch.Contains("if (ctx.MindReprogrammer) body = Rules.MindLines(ctx.S, MindReader.ChargeText(MindReader.Charge(item)), MindReader.Cooldown(item));")
                && mindBranch.Contains("status = OtherStatus(item, other, ctx);"), "ReadBody：行跟著 ctx.MindReprogrammer（照顯示反應爐），✓ 走非機器的路");
            Check(reader.Contains("ctx.Icons && (kind != OtherKind.MindReprogrammer || ctx.MindReprogrammer) ? MachineLogic.OtherStatus(kind, Facts(item, kind, ctx)) : default;"),
                "OtherStatus：顯示心智重編程器關著不讀（常駐那條路也走這裡）");
            Check(reader.Contains("return new OtherFacts { Owned = mindOwned, MindUsable = mindOwned && MindReader.Usable(item) };"), "Facts：自己的才問按不按得下去（全店快照的箱子也走這裡）");
            Check(reader.Contains("case OtherKind.MindReprogrammer: return MindReader.IsMindReprogrammer(item) ? kind : OtherKind.None;"), "OtherKindOf：identifier 對了還要有 MIND_REPROGRAMMER_TAG");
            Check(reader.Contains("public bool MindReprogrammer;"), "ReadContext 有 MindReprogrammer");
            Check(Regex.IsMatch(Body(reader, "internal static void Reset()"), @"MindReader\.Reset\(\);"), "換場景：丟掉存著的特性清單");
            string runner = Src("Runner.cs");
            Eq(Regex.Matches(runner, @"new ReadContext\s*\{[^}]*\bMindReprogrammer = Settings\.ShowMindReprogrammer,[^}]*\}").Count, 2,
                "Runner：完整資訊與常駐的圖示兩條路都給顯示心智重編程器（常駐那條路的 Display 是全關的一份）");
            Check(!Regex.IsMatch(Body(Src("StoreScan.cs"), "void BuildBoxParts(bool perf, long t, ref long statusTicks, ref long boxTicks)"), @"MindReprogrammer\s*="),
                "全店快照不給（存原始的台數，IconSettings.BoxStatus 套開關）");
            string mr = Code(Src("MindReader.cs"));
            string usable = Body(mr, "internal static bool Usable(GameItem item)");
            Check(usable.Contains("if (item == null || Cooldown(item) > 0 || !PlayerStore.HasInstance) return false;")
                && usable.Contains("_perks ??= MindReprogrammerHelper.GetEditablePerks();")
                && usable.Contains("int charge = Charge(item);")
                && Regex.IsMatch(usable, @"if \(perk != null\s*&& Rules\.MindPerkWorthAsking\(StartingPerk\.IsPerkActive\(perk\.id\), perk\.type == StartingPerk\.StartingPerkType\.POSITIVE, perk\.cost, charge\)\s*&& MindReprogrammerHelper\.CanApply\(item, perk\)\) return true;"),
                "Usable：冷卻中先回去、沒有店不問；GetEditablePerks 每個先過 MindPerkWorthAsking（照 RebuildList 過濾、充能預先跳過），過了才 CanApply（2026-12-06 審查後改）");
            Check(!Regex.IsMatch(usable, @"perk != null && MindReprogrammerHelper\.CanApply"), "Usable：不再直接逐一 CanApply（careful_scavenger 讓充能 0 的也打勾）");
            Check(usable.Contains("catch (Exception e) { ItemQuickInfoMod.LogOnce("), "Usable：出錯 LogOnce、當作不能用");
            Check(mr.Contains("ItemReader.TagInt(item, ChargeTag)") && mr.Contains("ItemReader.TagInt(item, CooldownTag)") && !mr.Contains("GetCharge(") && !mr.Contains("GetCooldown("),
                "充能、冷卻用 TagInt 讀（Rev13 有退路、不配置；不叫走 GetTagReadonly 的 GetCharge、GetCooldown）");
            Check(mr.Contains("const string Tag = \"MIND_REPROGRAMMER_TAG\", ChargeTag = \"MIND_REPROGRAMMER_CHARGE_INT\", CooldownTag = \"MIND_REPROGRAMMER_COOLDOWN_DAYS_INT\";"),
                "三個 tag 照遊戲的 MindReprogrammerHelper");
            string charge = Body(mr, "internal static string ChargeText(int charge)");
            Check(charge.Contains("LocHelper.GetLocalizedMechanic(ChargeKey, ChargeSentinel)") && charge.Contains("if (code != null)") && mr.Contains("const string ChargeKey = \"mech_mind_reprogrammer_charge\";"),
                "充能那行：遊戲的 mech_mind_reprogrammer_charge、照語言快取");
            // Init 把例子的取法交給 Tips
            string init = Src("ItemQuickInfoMod.cs");
            Check(init.Contains("Tips.TrackExample = () => CassetteReader.TrackName(1);") && init.Contains("Tips.MindCharge = MindReader.ChargeText;"), "Init：曲名與充能的例子由遊戲給");
            // 全部的 src 都不直接叫 Rev15 才有的 ReadTag*（照 Part8Source 的規則；新檔也一樣）
            foreach (var name in new[] { "CassetteReader.cs", "CassetteRules.cs", "MindReader.cs" })
                Check(!Regex.IsMatch(Code(Src(name)), @"\bReadTag(Int|String|Float)\b|\bTryGetTag\b"), $"{name} 不直接叫 Rev15 才有的 ReadTag*、TryGetTag");
            // CassetteRules 不碰 Unity、不碰遊戲的型別（離線測試也編）
            string rules = Code(Src("CassetteRules.cs"));
            Check(!rules.Contains("UnityEngine") && !rules.Contains("GameItem") && !rules.Contains("LocHelper"), "CassetteRules 不碰 Unity、不碰遊戲的型別");
        }
    }
}
