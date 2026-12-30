using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Text;

namespace ProbablyStolenExchangePreview.Verify
{
    /// <summary>
    /// 離線測試（不用開遊戲）：模擬交換的規則、夢塵的純度提示、提示與夜間報告的文字、
    /// 語系檔（public/Localization 的每份 csv）與 Loc 的挑法、資料檔。任何一項失敗就回傳非 0。執行：dotnet run --project mod\verify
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

        /// <summary>零寬空白（U+200B）：手寫繁中的句子裡，名稱碰到漢字的那一側由 PreviewText.Fill 加。</summary>
        static readonly string Z = ((char)0x200B).ToString();

        static Dictionary<string, Dictionary<string, string>> _tables;
        /// <summary>public/Localization 的每份 csv（照遊戲的規則讀；第一次用到時讀）。</summary>
        static Dictionary<string, Dictionary<string, string>> Tables => _tables ??= LocTables();

        /// <summary>
        /// 照某份 csv 建 Strings（和遊戲裡 GameState.S 一樣：zh-Hant 標名稱的邊界，中日文補的空白用不斷行空白）。假的 Loc 一次只看一份 csv，
        /// 建完換回原本那份。
        /// </summary>
        static Strings L(string lang)
        {
            Tables.TryGetValue(lang, out var table);
            var old = Loc.Use(lang, table);
            try { return Strings.Build(lang == "zh-Hant", Strings.UsesNoBreakSpaces(lang)); }
            finally { Loc.Use(old.lang, old.table); }
        }

        static IEnumerable<FieldInfo> StringFields =>
            typeof(Strings).GetFields(BindingFlags.Public | BindingFlags.Instance).Where(f => f.FieldType == typeof(string));

        static int Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            // 整個測試固定在 InvariantCulture（遊戲開機時也固定成這個），系統是哪種文化結果都一樣。
            // 黑市聲望的數字（PreviewText.FormatRep）本來就一律用小數點；系統是逗號的文化時也一樣，那項在 RepNumbers 裡另外換文化測
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            Sim();
            Text();
            RepNumbers();
            NoBreakSpaces();
            Promos();
            StringsComplete();
            Localization();
            LocPickTest();
            Indicator();
            NotePlaces();
            Purity();
            Nightly();
            Rules101();
            Rules102();
            BayWarningTest();
            ValuablesTest();
            Store();
            ReportLogTest();
            Console.WriteLine($"離線測試：{_pass} 項通過、{_fail} 項失敗");
            return _fail == 0 ? 0 : 1;
        }

        // ── 模擬用的小工具 ──

        /// <summary>
        /// kept：遊戲的 IsKeptInTrash 為真的（遊戲裡由 ExchangeReader.KeptInTrash 呼叫遊戲的方法判定；這裡照情境手動給，註明照的是哪一版的規則）。
        /// Rev15 以前：走私者暗格（改進）本身與直接放在它裡面的東西；Rev16 起再加上放在暗格裡任何一層的、裡面任何一層裝著暗格的。
        /// 暗格本身與直接放在暗格裡的兩版都算，只用到這些的測試不分版本。
        /// parent：直接裝著它的容器（遊戲裡由 ExchangeReader.ToSims 接上）；清單順序照遊戲的廣度優先，容器排在裡面的東西前面。
        /// value：自己的預估價值（遊戲裡由 ExchangeReader.ToSims 讀，不含裡面的東西；值錢的東西用）。
        /// locked：上鎖的箱子（遊戲裡由 LockHelper.IsCurrentlyLocked 判定）。
        /// </summary>
        static SimItem I(string id, string name = null, bool hazard = false, double purity = 0, bool kept = false, SimItem parent = null,
            long value = 0, bool locked = false) =>
            new SimItem { Id = id, Name = name ?? id, Hazardous = hazard, Purity = purity, Kept = kept, Parent = parent, Value = value, Locked = locked };

        /// <summary>n 件同樣的東西，裝在 parent 裡（名稱是 tag＋編號，方便看收走的是哪幾件；parent 是 null 就是直接放在垃圾桶裡）。</summary>
        static List<SimItem> In(SimItem parent, string id, string tag, int n) =>
            Enumerable.Range(1, n).Select(i => I(id, $"{tag}{i}", parent: parent)).ToList();

        static string Names(IEnumerable<SimItem> items) => string.Join(",", items.Select(x => x.Name));

        static SimBarter Seed() => B("seed_barter", 2, "能量電池", Repeat(() => ByTag("seed", "種子"), 5));

        static SimCondition ById(string id, string label = null) => new SimCondition { Label = label ?? id, Match = x => x.Id == id };

        /// <summary>分類條件：測試裡用 id 的前綴當分類（ammo_*＝彈藥）。</summary>
        static SimCondition ByTag(string prefix, string label) => new SimCondition { Label = label, Match = x => x.Id.StartsWith(prefix) };

        static SimBarter B(string id, int priority, string output, params SimCondition[] conds) =>
            new SimBarter { Id = id, Priority = priority, Output = output, Conditions = conds.ToList() };

        static SimCondition[] Repeat(Func<SimCondition> make, int n) => Enumerable.Range(0, n).Select(_ => make()).ToArray();

        static List<string> Ids(IEnumerable<SimAccepted> a) => a.Select(x => x.Barter.Id).ToList();

        static SimBarter Bullet() => B("bullet_barter", 1, "隨機食物", Repeat(() => ByTag("ammo", "彈藥"), 2));
        static SimBarter Filter() => B("filter_barter", 1, "全新濾水器", Repeat(() => ById("water_filter", "濾水器"), 3));
        static SimBarter Smuggler() =>
            B("smuggler_barter", 10, "走私者暗格（改進）＋隨機附贈", new[] { ById("smuggler_bay") }.Concat(Repeat(() => ById("pink_injector"), 8)).ToArray());
        static SimBarter Immunivax() => B("immunivax_barter", 1, "免疫寧注射器", Repeat(() => ById("pink_injector"), 2));
        static SimBarter DreamDust() => B(ExchangeSim.DreamDustBarterId, 2, "隨機合法商品", Repeat(() => ById("dream_dust"), 2));
        static SimBarter ImprovedDreamDust() => B("improved_dream_dust_barter", 4, "隨機醫療用品", Repeat(() => ById("dream_dust"), 4));

        static void Sim()
        {
            // 1. 基本：彈藥兩個成交，報紙會被清掉
            var r = ExchangeSim.Run(new[] { I("ammo_10mm"), I("newspaper"), I("ammo_22") }, new[] { Bullet() });
            Eq(string.Join(",", Ids(r.Accepted)), "bullet_barter", "彈藥×2 成交");
            Eq(string.Join(",", r.Accepted[0].Taken.Select(x => x.Id)), "ammo_10mm,ammo_22", "收走的是兩個彈藥");
            Eq(string.Join(",", r.Cleared.Select(x => x.Id)), "newspaper", "其餘的會被清掉");

            // 2. 只有一個彈藥：差一點，彈藥本身也會被清掉
            r = ExchangeSim.Run(new[] { I("ammo_10mm") }, new[] { Bullet() });
            Eq(r.Accepted.Count, 0, "彈藥×1 不成交");
            Eq(r.Partial.Count, 1, "彈藥×1 列為差一點");
            Eq(string.Join(",", r.Partial[0].Matched), "True,False", "差一點：配到第一個條件");
            Eq(r.Cleared.Count, 1, "彈藥×1 會被清掉");

            // 3. 每筆每晚最多一次：四個彈藥只換一次，另外兩個被清掉
            r = ExchangeSim.Run(new[] { I("ammo_a"), I("ammo_b"), I("ammo_c"), I("ammo_d") }, new[] { Bullet() });
            Eq(r.Accepted.Count, 1, "彈藥×4 只成交一次");
            Eq(r.Cleared.Count, 2, "彈藥×4 剩兩個被清掉");

            // 4. 優先序互搶：走私者暗格（10）先拿 8 支注射器，免疫寧（1）只剩 1 支
            var items = new List<SimItem> { I("smuggler_bay") };
            items.AddRange(Enumerable.Range(0, 9).Select(_ => I("pink_injector")));
            r = ExchangeSim.Run(items, new[] { Immunivax(), Smuggler() });
            Eq(string.Join(",", Ids(r.Accepted)), "smuggler_barter", "注射器×9：只有走私者暗格成交");
            Eq(r.Partial.Count, 1, "注射器×9：免疫寧差一點");
            Eq(r.Partial[0].Barter.Id, "immunivax_barter", "差一點的是免疫寧");
            Eq(r.Cleared.Count, 1, "注射器×9：剩 1 支被清掉");
            items.Add(I("pink_injector"));
            r = ExchangeSim.Run(items, new[] { Immunivax(), Smuggler() });
            Eq(string.Join(",", Ids(r.Accepted)), "smuggler_barter,immunivax_barter", "注射器×10：兩筆都成交，走私者暗格先");

            // 5. 加強版夢塵（4）比一般夢塵（2）先拿
            r = ExchangeSim.Run(Enumerable.Range(0, 5).Select(_ => I("dream_dust", purity: 50)).ToList(), new[] { DreamDust(), ImprovedDreamDust() });
            Eq(string.Join(",", Ids(r.Accepted)), "improved_dream_dust_barter", "夢塵×5：加強版成交");
            Eq(r.Partial.Count == 1 ? r.Partial[0].Barter.Id : "", ExchangeSim.DreamDustBarterId, "夢塵×5：一般版差一點");

            // 6. 夢塵純度：每瓶截成整數再加總，不到 60 收走但不給
            r = ExchangeSim.Run(new[] { I("dream_dust", purity: 29.9), I("dream_dust", purity: 30.9) }, new[] { DreamDust() });
            Eq(r.Accepted[0].PuritySum, 59, "純度 29.9＋30.9 截成 29＋30");
            Check(r.Accepted[0].NoOutput, "純度合計 59：什麼都不給");
            r = ExchangeSim.Run(new[] { I("dream_dust", purity: 30), I("dream_dust", purity: 30) }, new[] { DreamDust() });
            Check(!r.Accepted[0].NoOutput, "純度合計 60：照常給");
            r = ExchangeSim.Run(new[] { I("dream_dust", purity: 99), I("dream_dust", purity: 99), I("dream_dust", purity: 99), I("dream_dust", purity: 99) }, new[] { ImprovedDreamDust() });
            Check(!r.Accepted[0].NoOutput, "加強版夢塵：每一級都有東西，不會收走卻不給");

            // 7. 危險廢棄物不會被清掉
            r = ExchangeSim.Run(new[] { I("toxic", hazard: true), I("newspaper") }, new[] { Bullet() });
            Eq(string.Join(",", r.Cleared.Select(x => x.Id)), "newspaper", "危險廢棄物不算在會被清掉裡");

            // 8. 相同優先序：照遊戲清單的順序（遊戲 16 筆以下是插入排序，不換順序）
            var first = B("first", 1, "甲", ById("x"));
            var second = B("second", 1, "乙", ById("x"));
            r = ExchangeSim.Run(new[] { I("x") }, new[] { first, second });
            Eq(string.Join(",", Ids(r.Accepted)), "first", "同優先序：清單前面的先拿");

            // 9. 每個條件挑「第一個」符合的：垃圾桶順序決定收走哪一個
            r = ExchangeSim.Run(new[] { I("water_filter", "舊"), I("water_filter", "新"), I("water_filter", "另一個"), I("water_filter", "第四個") }, new[] { Filter() });
            Eq(string.Join(",", r.Accepted[0].Taken.Select(x => x.Name)), "舊,新,另一個", "濾水器照垃圾桶順序收走前三個");

            // 10. 每晚上限 0 的交換不成交
            var zero = Bullet();
            zero.PerNight = 0;
            r = ExchangeSim.Run(new[] { I("ammo_a"), I("ammo_b") }, new[] { zero });
            Eq(r.Accepted.Count, 0, "每晚上限 0 不成交");

            // 11. 空的垃圾桶
            r = ExchangeSim.Run(new List<SimItem>(), new[] { Bullet(), Filter() });
            Check(r.Accepted.Count == 0 && r.Partial.Count == 0 && r.Cleared.Count == 0, "空的垃圾桶：什麼都沒有");

            // 12. 走私者暗格（改進）（遊戲 2026-10-31 的更新）：暗格本身和直接放在裡面的東西留在垃圾桶（Rev15 以前與 Rev16 都是），不會被清掉；交易所照樣收得走。
            // 遊戲的垃圾桶順序是一層一層往下（FindAllChildrenType 是廣度優先），暗格裡的東西排在垃圾桶直接放的後面
            r = ExchangeSim.Run(new[] { I("newspaper"), I("smuggler_bay_mod", kept: true), I("bottle", kept: true) }, new[] { Bullet() });
            Eq(string.Join(",", r.Cleared.Select(x => x.Id)), "newspaper", "走私者暗格（改進）與裡面的東西不算在會被清掉裡");
            r = ExchangeSim.Run(new[] { I("newspaper"), I("smuggler_bay_mod", kept: true), I("ammo_a", kept: true), I("ammo_b", kept: true), I("ammo_c", kept: true) },
                new[] { Bullet() });
            Eq(string.Join(",", r.Accepted[0].Taken.Select(x => x.Id)), "ammo_a,ammo_b", "走私者暗格（改進）裡的彈藥照樣被交易所收走");
            Eq(string.Join(",", r.Cleared.Select(x => x.Id)), "newspaper", "收剩的彈藥留在暗格裡，不會被清掉");
            r = ExchangeSim.Run(new[] { I("smuggler_bay_mod", kept: true), I("ammo_a", kept: true) }, new[] { Bullet() });
            Check(r.Partial.Count == 1 && r.Cleared.Count == 0, "暗格裡只有一個彈藥：列為差一點，但不會被清掉");

            Surplus();
            Containers();
            KeycardStack();
        }

        // ── Stackable Keycards──

        const string MedCard = "一次性鑰匙卡（醫療）";

        /// <summary>醫療艙物資箱（促銷，優先序 8）：醫療鑰匙卡 ×4。</summary>
        static SimBarter MedCrate() => B("med_crate_barter", 8, "醫療艙物資箱", Repeat(() => ById("med_keycard", MedCard), 4));

        /// <summary>
        /// 垃圾桶裡的一件東西照 ExchangeReader.ToSims 拆開：ExchangeSim.StackCount 算張數、ExchangeSim.ExpandStacks 拆
        /// （和正式程式走同一份，不在這裡另寫一份拆法）。loaded 是 Stackable Keycards 有沒有載入。
        /// </summary>
        static List<SimItem> Stack(string id, string name, int unitCount, bool loaded, SimItem parent = null) =>
            ExchangeSim.ExpandStacks(new[] { I(id, name, parent: parent) }, new[] { ExchangeSim.StackCount(id, unitCount, loaded) });

        /// <summary>f 有丟出 T（剛好是 T，不算子類別）。</summary>
        static bool Throws<T>(Action f) where T : Exception
        {
            try { f(); return false; }
            catch (Exception e) { return e.GetType() == typeof(T); }
        }

        /// <summary>
        /// Stackable Keycards 有載入時，疊著的鑰匙卡一張算一件（它換掉的 GetRequiredItems 一疊可以配給同一筆的好幾個條件，
        /// Accept 只切掉用掉的張數）。
        /// 拆成好幾個 SimItem 之後 Run 不用改；沒載入時照原版一疊算一件。
        /// </summary>
        static void KeycardStack()
        {
            // 拆幾個：只有它載入、認得的 6 種、張數 2 以上才拆
            Eq(ExchangeSim.StackCount("med_keycard", 4, true), 4, "拆開：醫療鑰匙卡 4 張");
            Eq(ExchangeSim.StackCount("med_keycard", 4, false), 1, "拆開：它沒載入時一疊算一件");
            Eq(ExchangeSim.StackCount("med_keycard", 1, true), 1, "拆開：1 張就是 1 件");
            Eq(ExchangeSim.StackCount("med_keycard", 0, true), 1, "拆開：張數 0 也算 1 件（不讓東西消失）");
            Eq(ExchangeSim.StackCount("med_keycard", -1, true), 1, "拆開：張數是負的也算 1 件");
            Eq(ExchangeSim.StackCount("ammo_10mm", 5, true), 1, "拆開：不是鑰匙卡的照樣 1 件");
            Eq(ExchangeSim.StackCount(null, 5, true), 1, "拆開：沒有 id 的 1 件");
            Eq(ExchangeSim.StackCount("", 5, true), 1, "拆開：id 是空字串的 1 件");
            Eq(ExchangeSim.StackCount("MED_KEYCARD", 3, true), 1, "拆開：id 大小寫要一樣（遊戲的 identifier 比對分大小寫）");
            foreach (var id in new[] { "cmd_keycard", "sec_keycard", "med_keycard", "eng_keycard", "ser_keycard", "blank_keycard" })
                Eq(ExchangeSim.StackCount(id, 3, true), 3, $"拆開：{id} 認得");
            Eq(ExchangeSim.StackableKeycardIds.Count, 6, "認得的卡是 6 種（照 Stackable Keycards 1.0.6）");
            // 上限（防呆）：別的 mod 或壞掉的存檔讓張數變很大時照 100 算
            Eq(ExchangeSim.MaxStackCount, 100, "上限是 100");
            Eq(ExchangeSim.StackCount("med_keycard", 100, true), 100, "上限：100 張照算");
            Eq(ExchangeSim.StackCount("med_keycard", 101, true), 100, "上限：101 張照 100 算");
            Eq(ExchangeSim.StackCount("med_keycard", int.MaxValue, true), 100, "上限：極大值照 100 算");
            Eq(ExchangeSim.StackCount("med_keycard", int.MaxValue, false), 1, "上限：它沒載入時極大值也是 1");
            Eq(Stack("med_keycard", MedCard, int.MaxValue, true).Count, 100, "上限：極大值拆成 100 個");

            ExpandStacksTest();

            var s = L("zh-Hant");

            // 有載入：一疊 4 張就夠醫療艙物資箱那筆，提示合併計數
            var r = ExchangeSim.Run(Stack("med_keycard", MedCard, 4, true), new[] { MedCrate() });
            Eq(string.Join(",", Ids(r.Accepted)), "med_crate_barter", "一疊 4 張（有載入）：醫療艙物資箱成交");
            Eq(r.Cleared.Count, 0, "一疊 4 張（有載入）：沒有會被清掉的");
            var lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = r });
            Eq(string.Join("|", lines.Select(l => l.Text)), $"地下交易所・今晚|{MedCard}\u00A0×4\u00A0→\u00A0醫療艙物資箱", "一疊 4 張（有載入）：提示合併計數");

            // 沒載入：同一疊照原版算 1 件，差一點 1/4（和以前一樣）
            r = ExchangeSim.Run(Stack("med_keycard", MedCard, 4, false), new[] { MedCrate() });
            Eq(r.Accepted.Count, 0, "一疊 4 張（沒載入）：不成交");
            Eq(PreviewText.PartialText(s, r.Partial[0]), $"{MedCard}\u00A01/4（還差\u00A03\u00A0個\u00A0→\u00A0醫療艙物資箱）", "一疊 4 張（沒載入）：差一點 1/4");
            Eq(r.Cleared.Count, 1, "一疊 4 張（沒載入）：一疊算 1 件會被清掉");

            // 有載入：一疊 3 張差一點，提示整份照張數（差一點 3/4、差一點的 ×3 會被清掉）
            r = ExchangeSim.Run(Stack("med_keycard", MedCard, 3, true), new[] { MedCrate() });
            lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = r });
            Eq(string.Join("|", lines.Select(l => l.Text)),
                $"地下交易所・今晚|沒有可換的|{MedCard}\u00A03/4（還差\u00A01\u00A0個\u00A0→\u00A0醫療艙物資箱）|差一點的{Z}{MedCard}\u00A0×3\u00A0會被清掉",
                "一疊 3 張（有載入）：提示照張數");
            Eq(string.Join(",", lines.Select(l => l.Tone)), "Header,Normal,Partial,Warn", "一疊 3 張（有載入）：提示的顏色");

            // 有載入：一疊 5 張，收走 4 張，剩的 1 張是多放的、會被清掉
            r = ExchangeSim.Run(Stack("med_keycard", MedCard, 5, true), new[] { MedCrate() });
            Eq(string.Join(",", Ids(r.Accepted)), "med_crate_barter", "一疊 5 張：成交");
            Eq(r.Accepted[0].Taken.Count, 4, "一疊 5 張：收走 4 張");
            Eq(r.Cleared.Count, 1, "一疊 5 張：剩 1 張會被清掉");
            Eq(r.Accepted[0].Surplus.Count, 1, "一疊 5 張：剩的那張是多放的");

            // 有載入：散的和一疊的混著放，照垃圾桶的順序挑（散1、一疊 2 張、散2 湊滿 4 張；後面那疊 3 張多放）
            var items = new List<SimItem> { I("med_keycard", "散1") };
            items.AddRange(Stack("med_keycard", "疊A", 2, true));
            items.Add(I("med_keycard", "散2"));
            items.AddRange(Stack("med_keycard", "疊B", 3, true));
            r = ExchangeSim.Run(items, new[] { MedCrate() });
            Eq(Names(r.Accepted[0].Taken), "散1,疊A,疊A,散2", "混著放：照垃圾桶的順序收走 4 張");
            Eq(Names(r.Accepted[0].Surplus), "疊B,疊B,疊B", "混著放：後面那疊 3 張是多放的");
            // 先放一疊 3 張、後面散的：一疊用完再用散的
            items = Stack("med_keycard", "疊", 3, true);
            items.Add(I("med_keycard", "散"));
            items.Add(I("med_keycard", "散後"));
            r = ExchangeSim.Run(items, new[] { MedCrate() });
            Eq(Names(r.Accepted[0].Taken), "疊,疊,疊,散", "一疊在前：一疊 3 張用完再用散的");
            Eq(Names(r.Cleared), "散後", "一疊在前：最後那張散的會被清掉");

            // 有載入：兩筆搶同一種卡（優先序高的先），一疊收剩的張數留給下一筆
            var low = B("low_card_barter", 1, "測試產出", Repeat(() => ById("med_keycard", MedCard), 2));
            r = ExchangeSim.Run(Stack("med_keycard", MedCard, 5, true), new[] { low, MedCrate() });
            Eq(string.Join(",", Ids(r.Accepted)), "med_crate_barter", "一疊 5 張、兩筆：醫療艙物資箱先拿 4 張");
            Eq(string.Join(",", r.Partial.Select(p => p.Barter.Id)), "low_card_barter", "一疊 5 張、兩筆：剩 1 張給下一筆，差一點");
            r = ExchangeSim.Run(Stack("med_keycard", MedCard, 6, true), new[] { low, MedCrate() });
            Eq(string.Join(",", Ids(r.Accepted)), "med_crate_barter,low_card_barter", "一疊 6 張、兩筆：兩筆都成交");

            // 有載入：不是那 6 種的東西，張數 2 以上照樣算 1 件
            r = ExchangeSim.Run(Stack("ammo_10mm", "10毫米彈藥", 5, true), new[] { Bullet() });
            Eq(r.Accepted.Count, 0, "彈藥一疊 5（有載入）：照樣算 1 件、不成交");
            Eq(PreviewText.PartialText(s, r.Partial[0]), "彈藥\u00A01/2（還差\u00A01\u00A0個\u00A0→\u00A0隨機食物）", "彈藥一疊 5（有載入）：差一點 1/2");

            // 拆出來的都接上同一個上層：收走背包時一起不見；放在走私者暗格（改進）裡的照樣留著
            var bag = I("backpack", "背包");
            items = new List<SimItem> { bag };
            items.AddRange(Stack("med_keycard", MedCard, 3, true, parent: bag));
            r = ExchangeSim.Run(items, new[] { B("bag_barter", 9, "測試產出", ById("backpack")) });
            Eq(r.Cleared.Count, 3, "背包裡一疊 3 張：背包被收走，3 張跟著不見");
            var bay = I("smuggler_bay_mod", "走私者暗格（改進）", kept: true);
            items = new List<SimItem> { bay };
            items.AddRange(Stack("med_keycard", MedCard, 3, true, parent: bay).Select(x => { x.Kept = true; return x; }));
            r = ExchangeSim.Run(items, new[] { MedCrate() });
            Check(r.Accepted.Count == 0 && r.Partial.Count == 1 && r.Cleared.Count == 0, "暗格裡一疊 3 張：差一點 3/4、不會被清掉");
            Eq(PreviewText.PartialText(s, r.Partial[0]), $"{MedCard}\u00A03/4（還差\u00A01\u00A0個\u00A0→\u00A0醫療艙物資箱）", "暗格裡一疊 3 張：差一點照張數算");
        }

        /// <summary>ExchangeSim.ExpandStacks（ExchangeReader.ToSims 拆疊用的那一步）本身：順序、照抄的欄位、物件分開、張數的防呆。</summary>
        static void ExpandStacksTest()
        {
            var bag = I("backpack", "背包");
            var hBag = new object();
            var hCard = new object();
            var hNews = new object();
            bag.Handle = hBag;
            var card = new SimItem { Id = "med_keycard", Name = MedCard, Hazardous = true, Kept = true, Purity = 12.5, Parent = bag, Handle = hCard, Locked = true, Machine = true,
                Value = 46 };
            var news = new SimItem { Id = "newspaper", Name = "報紙", Handle = hNews };
            var items = new List<SimItem> { bag, card, news };

            var r = ExchangeSim.ExpandStacks(items, new[] { 1, 3, 1 });
            Eq(r.Count, 5, "拆疊：1＋3＋1 共 5 個");
            Eq(Names(r), $"背包,{MedCard},{MedCard},{MedCard},報紙", "拆疊：複本緊接在原本那件後面");
            Check(ReferenceEquals(r[0], bag) && ReferenceEquals(r[1], card) && ReferenceEquals(r[4], news), "拆疊：原本那幾件是同一個物件");
            Check(!ReferenceEquals(r[2], card) && !ReferenceEquals(r[3], card) && !ReferenceEquals(r[2], r[3]), "拆疊：複本是各自分開的物件");
            for (int i = 2; i <= 3; i++)
            {
                var c = r[i];
                Check(c.Id == "med_keycard" && c.Name == MedCard && c.Hazardous && c.Kept && c.Purity == 12.5, $"拆疊：第 {i} 個複本的 Id、Name、Hazardous、Kept、Purity 照抄");
                // 2.6.0 的走私者暗格（改進）防呆用到的兩個欄位
                Check(c.Locked && c.Machine, $"拆疊：第 {i} 個複本的 Locked、Machine 照抄");
                Check(ReferenceEquals(c.Parent, bag), $"拆疊：第 {i} 個複本的 Parent 照抄");
                Check(ReferenceEquals(c.Handle, hCard), $"拆疊：第 {i} 個複本的 Handle 照抄");
                Check(ReferenceEquals(c.Origin, card), $"拆疊：第 {i} 個複本的 Origin 指向原本那件");
                // 2.8.0 值錢的東西：整疊的價格分給每張，餘數放在原本那件
                Eq(c.Value, 15L, $"拆疊：第 {i} 個複本分到整疊的 1/3");
            }
            Eq(card.Value, 16L, "拆疊：除不盡的餘數放在原本那件");
            Eq(r.Skip(1).Take(3).Sum(x => x.Value), 46L, "拆疊：三張加起來等於整疊");
            Check(!ReferenceEquals(items, r) && items.Count == 3, "拆疊：回傳新清單，原清單不變");
            // 除得盡、整疊 0：每張一樣
            var even = new SimItem { Id = "blank_keycard", Value = 45 };
            Check(ExchangeSim.ExpandStacks(new[] { even }, new[] { 3 }).All(x => x.Value == 15), "拆疊：整疊 45、3 張各 15");
            var free = new SimItem { Id = "blank_keycard" };
            Check(ExchangeSim.ExpandStacks(new[] { free }, new[] { 2 }).All(x => x.Value == 0), "拆疊：整疊 0 時每張 0");
            Eq(ExchangeSim.ExpandStacks(new[] { new SimItem { Value = 7 } }, new[] { 1 })[0].Value, 7L, "拆疊：沒拆的價格不變");

            // 張數 1 不加複本；0 與負數當 1
            card.Value = 46;
            r = ExchangeSim.ExpandStacks(items, new[] { 1, 1, 1 });
            Check(r.Count == 3 && r.Zip(items, ReferenceEquals).All(x => x), "拆疊：張數都是 1 時原樣");
            r = ExchangeSim.ExpandStacks(items, new[] { 0, -1, int.MinValue });
            Check(r.Count == 3 && r.Zip(items, ReferenceEquals).All(x => x), "拆疊：張數 0 與負數當 1");
            Eq(ExchangeSim.ExpandStacks(new SimItem[0], new int[0]).Count, 0, "拆疊：空清單");

            // 長度不同丟 ArgumentException
            Check(Throws<ArgumentException>(() => ExchangeSim.ExpandStacks(items, new[] { 1, 1 })), "拆疊：counts 比較短丟 ArgumentException");
            Check(Throws<ArgumentException>(() => ExchangeSim.ExpandStacks(items, new[] { 1, 1, 1, 1 })), "拆疊：counts 比較長丟 ArgumentException");
        }

        /// <summary>
        /// 交換收走容器時裡面的東西：
        /// ExchangeBarter.Accept 銷毀容器，裡面沒被收走的東西跟著離開垃圾桶，後面的交換看不到、今晚就沒了（危險廢棄物也一樣），
        /// 多放的只算帶走它的那筆；清潔服務清掉的容器也一樣，裡面的危險廢棄物跟著不見。
        /// 同一筆之內照樣可以挑到容器和裡面的東西。清單順序照遊戲的廣度優先：容器在前、裡面的在後。
        /// </summary>
        static void Containers()
        {
            // 13. 一包營養果種子（本身也有 SEED 標籤，算一顆種子）裡 9 顆：收走包＋前 4 顆，剩下 5 顆跟著包不見，是種子那筆多放的
            var pack = I("seed_packet", "種子包");
            var items = new List<SimItem> { pack };
            items.AddRange(In(pack, "seed_nutrifruit", "種子", 9));
            var r = ExchangeSim.Run(items, new[] { Seed() });
            Eq(string.Join(",", Ids(r.Accepted)), "seed_barter", "種子包裡 9 顆：成交");
            Eq(Names(r.Accepted[0].Taken), "種子包,種子1,種子2,種子3,種子4", "種子包裡 9 顆：包算一顆，收走包＋前 4 顆");
            Eq(Names(r.Cleared), "種子5,種子6,種子7,種子8,種子9", "種子包裡 9 顆：剩下 5 顆跟著包不見");
            Eq(Names(r.Accepted[0].Surplus), "種子5,種子6,種子7,種子8,種子9", "種子包裡 9 顆：剩下 5 顆是多放的");

            // 包裡 3 顆：差一點 4/5，包和 3 顆都會被清掉
            pack = I("seed_packet", "種子包");
            items = new List<SimItem> { pack };
            items.AddRange(In(pack, "seed_nutrifruit", "種子", 3));
            r = ExchangeSim.Run(items, new[] { Seed() });
            Check(r.Accepted.Count == 0 && r.Partial.Count == 1, "種子包裡 3 顆：差一點");
            Eq(r.Partial[0].Matched.Count(m => m), 4, "種子包裡 3 顆：配到 4/5（包本身算一顆）");
            Eq(Names(r.Cleared), "種子包,種子1,種子2,種子3", "種子包裡 3 顆：包和種子都會被清掉");

            // 5 個空的包：包本身就算種子
            r = ExchangeSim.Run(Enumerable.Range(0, 5).Select(_ => I("seed_packet")).ToList(), new[] { Seed() });
            Eq(string.Join(",", Ids(r.Accepted)), "seed_barter", "空的種子包\u00A0×5：成交");
            Eq(r.Cleared.Count, 0, "空的種子包\u00A0×5：全部收走");

            // 14. 走私者暗格裡 10 支注射器（垃圾桶直接放的只有暗格）：走私者暗格收走暗格＋8 支，剩的 2 支跟著暗格不見，
            // 免疫寧看不到它們，不成交、也不是差一點；那 2 支是走私者暗格那筆多放的
            // （遊戲裡暗格 5×5、注射器佔 1×4，最多放 6 支；這裡只驗規則，放得下的放法是下面的外 5 裡 5）
            var bay = I("smuggler_bay", "暗格");
            items = new List<SimItem> { bay };
            items.AddRange(In(bay, "pink_injector", "注射器", 10));
            r = ExchangeSim.Run(items, new[] { Immunivax(), Smuggler() });
            Eq(string.Join(",", Ids(r.Accepted)), "smuggler_barter", "暗格裡 10 支：只有走私者暗格成交");
            Eq(r.Partial.Count, 0, "暗格裡 10 支：免疫寧不是差一點");
            Eq(Names(r.Cleared), "注射器9,注射器10", "暗格裡 10 支：剩的 2 支跟著暗格不見");
            Eq(Names(r.Accepted[0].Surplus), "注射器9,注射器10", "暗格裡 10 支：剩的 2 支是走私者暗格那筆多放的");

            // 暗格外面 5 支、裡面 5 支（遊戲裡放得下）：外面的排在裡面的前面，先被挑走；裡面剩 2 支跟著不見
            bay = I("smuggler_bay", "暗格");
            items = new List<SimItem> { bay };
            items.AddRange(In(null, "pink_injector", "外", 5));
            items.AddRange(In(bay, "pink_injector", "裡", 5));
            r = ExchangeSim.Run(items, new[] { Immunivax(), Smuggler() });
            Eq(string.Join(",", Ids(r.Accepted)), "smuggler_barter", "外 5 裡 5：只有走私者暗格成交");
            Eq(Names(r.Accepted[0].Taken), "暗格,外1,外2,外3,外4,外5,裡1,裡2,裡3", "外 5 裡 5：收走暗格＋外面 5 支＋裡面 3 支");
            Eq(r.Partial.Count, 0, "外 5 裡 5：免疫寧不是差一點");
            Eq(Names(r.Cleared), "裡4,裡5", "外 5 裡 5：裡面剩的 2 支跟著暗格不見");
            Eq(Names(r.Accepted[0].Surplus), "裡4,裡5", "外 5 裡 5：剩的 2 支是走私者暗格那筆多放的");

            // 暗格裡的危險廢棄物：清潔服務不清，但暗格被收走時跟著不見；垃圾桶直接放的照舊不算
            bay = I("smuggler_bay", "暗格");
            items = new List<SimItem> { bay, I("toxic", "外面的廢棄物", hazard: true) };
            items.AddRange(In(bay, "pink_injector", "注射器", 8));
            items.Add(I("toxic", "暗格裡的廢棄物", hazard: true, parent: bay));
            r = ExchangeSim.Run(items, new[] { Smuggler() });
            Eq(Names(r.Cleared), "暗格裡的廢棄物", "暗格裡的危險廢棄物跟著暗格不見，外面的照舊留著");
            Eq(r.Surplus().Count, 0, "危險廢棄物不符合條件，不算多放");

            // 走私者暗格（改進）放在被收走的暗格裡：它和裡面的東西清潔服務不清，但跟著暗格不見。
            // 遊戲裡做不到（走私者暗格不收暗格（改進），ContainerHelper.InitSmugglerBay），這裡只測程式的規則：跟著容器不見的不看 Kept
            bay = I("smuggler_bay", "暗格");
            var mod = I("smuggler_bay_mod", "暗格（改進）", kept: true, parent: bay);
            items = new List<SimItem> { bay, mod };
            items.AddRange(In(bay, "pink_injector", "注射器", 8));
            items.Add(I("bottle", "空瓶", kept: true, parent: mod));
            r = ExchangeSim.Run(items, new[] { Smuggler() });
            Eq(Names(r.Cleared), "暗格（改進）,空瓶", "暗格（改進）與裡面的東西跟著被收走的暗格不見");

            // 多層：暗格裡放一包種子、包裡 5 顆。走私者暗格先成交，種子包和種子跟著不見，種子那筆看不到、不是差一點
            bay = I("smuggler_bay", "暗格");
            pack = I("seed_packet", "種子包", parent: bay);
            items = new List<SimItem> { bay, pack };
            items.AddRange(In(bay, "pink_injector", "注射器", 8));
            items.AddRange(In(pack, "seed_nutrifruit", "種子", 5));
            r = ExchangeSim.Run(items, new[] { Immunivax(), Smuggler(), Seed() });
            Eq(string.Join(",", Ids(r.Accepted)), "smuggler_barter", "暗格裡的種子包：只有走私者暗格成交");
            Eq(r.Partial.Count, 0, "暗格裡的種子包：種子那筆不是差一點");
            Eq(Names(r.Cleared), "種子包,種子1,種子2,種子3,種子4,種子5", "暗格裡的種子包：包和包裡的種子都跟著不見");
            Eq(r.Surplus().Count, 0, "暗格裡的種子包：種子那筆沒成交，不算多放");

            // 15. 容器沒被收走時照舊：背包（不是任何條件）裡的彈藥照樣被收走，背包照舊被清掉；多的那個照舊是多放的
            var bag = I("backpack", "背包");
            items = new List<SimItem> { bag };
            items.AddRange(In(bag, "ammo_10mm", "彈藥", 3));
            r = ExchangeSim.Run(items, new[] { Bullet() });
            Eq(Names(r.Accepted[0].Taken), "彈藥1,彈藥2", "背包裡的彈藥照樣被收走");
            Eq(Names(r.Cleared), "背包,彈藥3", "背包沒被收走：背包和多的彈藥照舊被清掉");
            Eq(Names(r.Accepted[0].Surplus), "彈藥3", "背包裡多的彈藥照舊是多放的");

            // 16. 清潔服務清掉的容器裡的危險廢棄物跟著不見（PlayerStore.ClearTrash 銷毀外面的容器，整個子樹離開垃圾桶）：
            // 只有每一層上層也都是清潔服務不清的，才會留在垃圾桶
            // 背包（不是任何條件）被清掉：裡面的危險廢棄物跟著不見；垃圾桶直接放的照舊留著
            bag = I("backpack", "背包");
            items = new List<SimItem> { bag, I("toxic", "外面的廢棄物", hazard: true), I("toxic", "背包裡的廢棄物", hazard: true, parent: bag) };
            r = ExchangeSim.Run(items, new[] { Bullet() });
            Eq(Names(r.Cleared), "背包,背包裡的廢棄物", "背包被清掉：裡面的危險廢棄物跟著不見，外面的照舊留著");

            // 沒成交的走私者暗格（只有 3 支注射器，差一點）：暗格被清掉，裡面的危險廢棄物跟著不見；差一點那筆配到的注射器不算多放
            bay = I("smuggler_bay", "暗格");
            items = new List<SimItem> { bay, I("toxic", "外面的廢棄物", hazard: true) };
            items.AddRange(In(bay, "pink_injector", "注射器", 3));
            items.Add(I("toxic", "暗格裡的廢棄物", hazard: true, parent: bay));
            r = ExchangeSim.Run(items, new[] { Smuggler() });
            Check(r.Accepted.Count == 0 && r.Partial.Count == 1, "暗格裡 3 支：走私者暗格差一點");
            Eq(Names(r.Cleared), "暗格,注射器1,注射器2,注射器3,暗格裡的廢棄物", "沒成交的暗格被清掉：裡面的危險廢棄物跟著不見，外面的照舊留著");
            Eq(r.Surplus().Count, 0, "沒成交的暗格：沒有多放的");

            // 走私者暗格（改進）（Kept，直接放在垃圾桶）裡的危險廢棄物、Kept 的東西：上層也是不清的，照舊留著（直接放在暗格裡，兩版都 Kept）
            mod = I("smuggler_bay_mod", "暗格（改進）", kept: true);
            items = new List<SimItem> { I("newspaper", "報紙"), mod, I("toxic", "暗格（改進）裡的廢棄物", hazard: true, kept: true, parent: mod),
                I("bottle", "空瓶", kept: true, parent: mod) };
            r = ExchangeSim.Run(items, new[] { Bullet() });
            Eq(Names(r.Cleared), "報紙", "暗格（改進）裡的危險廢棄物與東西照舊留著");

            // Rev15 以前：暗格（改進）裡的背包裡的危險廢棄物：背包本身 Kept（直接放在暗格（改進）裡），每一層都不清，照舊留著；
            // 背包裡的報紙不 Kept（往上只找到背包就停），照樣被清掉。
            // 遊戲裡做不到（暗格（改進）不收背包，ContainerHelper.InitSmugglerBay 拒收 BACKPACK_TAG），這裡和下面的 Rev16 對照只測規則
            mod = I("smuggler_bay_mod", "暗格（改進）", kept: true);
            bag = I("backpack", "背包", kept: true, parent: mod);
            items = new List<SimItem> { mod, bag, I("toxic", "背包裡的廢棄物", hazard: true, parent: bag), I("newspaper", "背包裡的報紙", parent: bag) };
            r = ExchangeSim.Run(items, new[] { Bullet() });
            Eq(Names(r.Cleared), "背包裡的報紙", "Rev15 以前：暗格（改進）裡的背包：危險廢棄物留著、報紙被清掉");
            // Rev16 對照：往上任何一層是暗格就 Kept，背包裡的東西也都留著
            mod = I("smuggler_bay_mod", "暗格（改進）", kept: true);
            bag = I("backpack", "背包", kept: true, parent: mod);
            items = new List<SimItem> { mod, bag, I("toxic", "背包裡的廢棄物", hazard: true, kept: true, parent: bag), I("newspaper", "背包裡的報紙", kept: true, parent: bag) };
            r = ExchangeSim.Run(items, new[] { Bullet() });
            Eq(r.Cleared.Count, 0, "Rev16：暗格（改進）裡的背包：危險廢棄物與報紙都留著");

            // Rev16：暗格（改進）裡的物資箱裡的東西都 Kept，只清外面的報紙
            mod = I("smuggler_bay_mod", "暗格（改進）", kept: true);
            var crate = I("sec_box", "物資箱", kept: true, parent: mod);
            items = new List<SimItem> { I("newspaper", "外面的報紙"), mod, crate, I("newspaper", "箱子裡的報紙", kept: true, parent: crate),
                I("toxic", "箱子裡的廢棄物", hazard: true, kept: true, parent: crate) };
            r = ExchangeSim.Run(items, new[] { Bullet() });
            Eq(Names(r.Cleared), "外面的報紙", "Rev16：暗格（改進）裡的物資箱：箱子裡的東西都留著");
            // Rev15 以前對照：物資箱直接放在暗格裡（Kept），箱子裡的報紙不 Kept 被清掉；危險廢棄物的上層（箱子、暗格）都留著，所以也留著
            mod = I("smuggler_bay_mod", "暗格（改進）", kept: true);
            crate = I("sec_box", "物資箱", kept: true, parent: mod);
            items = new List<SimItem> { I("newspaper", "外面的報紙"), mod, crate, I("newspaper", "箱子裡的報紙", parent: crate),
                I("toxic", "箱子裡的廢棄物", hazard: true, parent: crate) };
            r = ExchangeSim.Run(items, new[] { Bullet() });
            Eq(Names(r.Cleared), "外面的報紙,箱子裡的報紙", "Rev15 以前：暗格（改進）裡的物資箱：箱子裡的報紙被清、危險廢棄物留著");

            // Rev16：裝著暗格（改進）的背包本身 Kept（留著），暗格與暗格裡的東西也留著；背包裡其他東西不 Kept，照樣被清掉。
            // 遊戲裡做不到（背包不收暗格（改進）：ContainerHelper.InitContainerItem 拒收帶 CONTAINER_TAG、又沒有可巢狀標籤的東西），
            // 這裡和下面的 Rev15 以前對照、背包裡的彈藥只測規則（Rev16 的「裡面任何一層裝著暗格」那條）。
            // 背包裡的危險廢棄物因為背包留著，也留著。清單照廣度優先：背包、背包裡的（暗格、報紙、廢棄物）、暗格裡的
            bag = I("backpack", "背包", kept: true);
            mod = I("smuggler_bay_mod", "暗格（改進）", kept: true, parent: bag);
            items = new List<SimItem> { bag, mod, I("newspaper", "背包裡的報紙", parent: bag), I("toxic", "背包裡的廢棄物", hazard: true, parent: bag),
                I("bottle", "暗格裡的空瓶", kept: true, parent: mod) };
            r = ExchangeSim.Run(items, new[] { Bullet() });
            Eq(Names(r.Cleared), "背包裡的報紙", "Rev16：裝著暗格（改進）的背包：只清背包裡的報紙");
            // Rev15 以前對照：背包不 Kept 被清掉，裡面的暗格（改進）、暗格裡的東西與危險廢棄物跟著不見
            bag = I("backpack", "背包");
            mod = I("smuggler_bay_mod", "暗格（改進）", kept: true, parent: bag);
            items = new List<SimItem> { bag, mod, I("newspaper", "背包裡的報紙", parent: bag), I("toxic", "背包裡的廢棄物", hazard: true, parent: bag),
                I("bottle", "暗格裡的空瓶", kept: true, parent: mod) };
            r = ExchangeSim.Run(items, new[] { Bullet() });
            Eq(Names(r.Cleared), "背包,暗格（改進）,背包裡的報紙,背包裡的廢棄物,暗格裡的空瓶", "Rev15 以前：裝著暗格（改進）的背包被清掉，裡面全部跟著不見");

            // Rev16：暗格（改進）裡的物資箱裡的彈藥 Kept：交易所照樣收走 2 發，收剩的留著，不會被清掉、不算多放
            mod = I("smuggler_bay_mod", "暗格（改進）", kept: true);
            crate = I("sec_box", "物資箱", kept: true, parent: mod);
            items = new List<SimItem> { I("newspaper", "報紙"), mod, crate };
            items.AddRange(In(crate, "ammo_10mm", "彈藥", 3).Select(x => { x.Kept = true; return x; }));
            r = ExchangeSim.Run(items, new[] { Bullet() });
            Eq(Names(r.Accepted[0].Taken), "彈藥1,彈藥2", "Rev16：暗格（改進）裡的物資箱裡的彈藥照樣被收走");
            Eq(Names(r.Cleared), "報紙", "Rev16：暗格（改進）裡的物資箱：收剩的彈藥留著");
            Eq(r.Surplus().Count, 0, "Rev16：暗格（改進）裡的物資箱：收剩的彈藥不算多放");
            // Rev15 以前對照：箱子裡的彈藥不 Kept，收剩的被清掉、是多放的
            mod = I("smuggler_bay_mod", "暗格（改進）", kept: true);
            crate = I("sec_box", "物資箱", kept: true, parent: mod);
            items = new List<SimItem> { I("newspaper", "報紙"), mod, crate };
            items.AddRange(In(crate, "ammo_10mm", "彈藥", 3));
            r = ExchangeSim.Run(items, new[] { Bullet() });
            Eq(Names(r.Accepted[0].Taken), "彈藥1,彈藥2", "Rev15 以前：暗格（改進）裡的物資箱裡的彈藥照樣被收走");
            Eq(Names(r.Cleared), "報紙,彈藥3", "Rev15 以前：暗格（改進）裡的物資箱：收剩的彈藥被清掉");
            Eq(Names(r.Surplus()), "彈藥3", "Rev15 以前：暗格（改進）裡的物資箱：收剩的彈藥是多放的");

            // Rev16：裝著暗格（改進）的背包裡的彈藥不 Kept：交易所收走 2 發，收剩的被清掉、是多放的；背包和暗格留著
            // （遊戲裡做不到，背包不收暗格（改進），見上面；這裡只測規則）
            bag = I("backpack", "背包", kept: true);
            mod = I("smuggler_bay_mod", "暗格（改進）", kept: true, parent: bag);
            items = new List<SimItem> { bag, mod };
            items.AddRange(In(bag, "ammo_10mm", "彈藥", 3));
            r = ExchangeSim.Run(items, new[] { Bullet() });
            Eq(Names(r.Accepted[0].Taken), "彈藥1,彈藥2", "Rev16：裝著暗格（改進）的背包裡的彈藥照樣被收走");
            Eq(Names(r.Cleared), "彈藥3", "Rev16：裝著暗格（改進）的背包：背包和暗格留著，收剩的彈藥被清掉");
            Eq(Names(r.Surplus()), "彈藥3", "Rev16：裝著暗格（改進）的背包：收剩的彈藥是多放的");

            // Rev16：暗格（改進）裡的一包營養果種子（包本身也有 SEED 標籤，算一顆）裡 9 顆，包和種子都 Kept（往上一層是暗格）。
            // 種子那筆收走包＋前 4 顆；剩下 5 顆雖然 Kept，但跟著被收走的包離開垃圾桶，會沒掉，而且是種子那筆多放的
            // （跟著容器不見的不看 Kept，見 ExchangeSim.Run）；暗格本身照舊留著
            mod = I("smuggler_bay_mod", "暗格（改進）", kept: true);
            pack = I("seed_packet", "種子包", kept: true, parent: mod);
            items = new List<SimItem> { mod, pack };
            items.AddRange(In(pack, "seed_nutrifruit", "種子", 9).Select(x => { x.Kept = true; return x; }));
            r = ExchangeSim.Run(items, new[] { Seed() });
            Eq(string.Join(",", Ids(r.Accepted)), "seed_barter", "Rev16：暗格（改進）裡的種子包裡 9 顆：成交");
            Eq(Names(r.Accepted[0].Taken), "種子包,種子1,種子2,種子3,種子4", "Rev16：暗格（改進）裡的種子包裡 9 顆：收走包＋前 4 顆");
            Eq(Names(r.Cleared), "種子5,種子6,種子7,種子8,種子9", "Rev16：暗格（改進）裡的種子包裡 9 顆：剩下 5 顆 Kept 也跟著包不見，暗格本身留著");
            Eq(Names(r.Accepted[0].Surplus), "種子5,種子6,種子7,種子8,種子9", "Rev16：暗格（改進）裡的種子包裡 9 顆：剩下 5 顆是種子那筆多放的");

            // 17. 跟著容器不見的，只算帶走它的那筆多放的：暗格裡 8 支注射器＋2 發彈藥、外面 2 發彈藥，走私者暗格與彈藥兩筆都成交。
            // 暗格裡的 2 發跟著暗格不見，但彈藥那筆一晚換兩次也拿不到它們，不是多放的
            bay = I("smuggler_bay", "暗格");
            items = new List<SimItem> { bay };
            items.AddRange(In(null, "ammo_10mm", "外面的彈藥", 2));
            items.AddRange(In(bay, "pink_injector", "注射器", 8));
            items.AddRange(In(bay, "ammo_10mm", "暗格裡的彈藥", 2));
            r = ExchangeSim.Run(items, new[] { Bullet(), Smuggler() });
            Eq(string.Join(",", Ids(r.Accepted)), "smuggler_barter,bullet_barter", "暗格裡有彈藥：兩筆都成交，走私者暗格先");
            Eq(Names(r.Accepted[1].Taken), "外面的彈藥1,外面的彈藥2", "暗格裡有彈藥：彈藥那筆收走外面的 2 發");
            Eq(Names(r.Cleared), "暗格裡的彈藥1,暗格裡的彈藥2", "暗格裡有彈藥：暗格裡的 2 發跟著暗格不見");
            Eq(r.Surplus().Count, 0, "暗格裡有彈藥：不是任何一筆多放的");
        }

        /// <summary>多放的：符合成交那筆的條件、沒被收走、會被清掉的；差一點那筆配到的不算。</summary>
        static void Surplus()
        {
            // 四個彈藥：換走兩個，多放兩個；報紙不是多放的
            var r = ExchangeSim.Run(new[] { I("ammo_a"), I("ammo_b"), I("ammo_c"), I("newspaper"), I("ammo_d") }, new[] { Bullet() });
            Eq(string.Join(",", r.Accepted[0].Surplus.Select(x => x.Id)), "ammo_c,ammo_d", "彈藥×4：多放兩個");
            Eq(r.Cleared.Count, 3, "彈藥×4＋報紙：清掉三件（多放的也算在裡面）");
            Eq(r.Surplus().Count, 2, "全部多放的");

            // 剛好兩個：沒有多放
            r = ExchangeSim.Run(new[] { I("ammo_a"), I("ammo_b") }, new[] { Bullet() });
            Eq(r.Surplus().Count, 0, "彈藥×2：沒有多放");

            // 危險廢棄物不會被清掉，不算多放
            r = ExchangeSim.Run(new[] { I("ammo_a"), I("ammo_b"), I("ammo_toxic", hazard: true) }, new[] { Bullet() });
            Eq(r.Surplus().Count, 0, "多出來的是危險廢棄物：不會被清掉，不算多放");

            // 走私者暗格（改進）裡多出來的不會被清掉，不算多放；暗格外面的照算
            r = ExchangeSim.Run(new[] { I("ammo_a"), I("ammo_b"), I("ammo_d"), I("smuggler_bay_mod", kept: true), I("ammo_c", kept: true) }, new[] { Bullet() });
            Eq(string.Join(",", r.Accepted[0].Surplus.Select(x => x.Id)), "ammo_d", "多出來的兩個：暗格裡的不算多放，外面的照算");

            // 走私者暗格拿走 8 支注射器後剩 1 支：那是免疫寧差一點（1/2），不算多放
            var items = new List<SimItem> { I("smuggler_bay") };
            items.AddRange(Enumerable.Range(0, 9).Select(_ => I("pink_injector")));
            r = ExchangeSim.Run(items, new[] { Immunivax(), Smuggler() });
            Eq(r.Surplus().Count, 0, "注射器×9：剩的那支是免疫寧差一點，不算多放");
            // 11 支：兩筆都成交，剩 1 支多放，記在先成交的走私者暗格
            items.AddRange(Enumerable.Range(0, 2).Select(_ => I("pink_injector")));
            r = ExchangeSim.Run(items, new[] { Immunivax(), Smuggler() });
            Eq(string.Join(",", Ids(r.Accepted)), "smuggler_barter,immunivax_barter", "注射器×11：兩筆都成交");
            Eq(r.Accepted[0].Surplus.Count, 1, "注射器×11：多放 1 支，記在先成交的那筆");
            Eq(r.Accepted[1].Surplus.Count, 0, "注射器×11：不重複記");

            // 加強版夢塵促銷：5 瓶是一般夢塵差一點；7 瓶兩筆都成交、多放 1 瓶
            r = ExchangeSim.Run(Enumerable.Range(0, 5).Select(_ => I("dream_dust", purity: 50)).ToList(), new[] { DreamDust(), ImprovedDreamDust() });
            Eq(r.Surplus().Count, 0, "夢塵×5：剩的那瓶是差一點，不算多放");
            r = ExchangeSim.Run(Enumerable.Range(0, 7).Select(_ => I("dream_dust", purity: 50)).ToList(), new[] { DreamDust(), ImprovedDreamDust() });
            Eq(r.Surplus().Count, 1, "夢塵×7：多放 1 瓶");
        }

        static void Text()
        {
            var s = L("zh-Hant");
            Eq(PreviewText.Group(s, new[] { "A", "B", "A" }), "A\u00A0×2、B", "合併同名");
            Eq(PreviewText.Group(L("en"), new[] { "A", "A" }), "A\u00A0x2", "英文的數量");

            // 會成交＋差一點＋會被清掉（2.8.0 起差一點的自己一行，便宜的空瓶不提）
            var r = ExchangeSim.Run(new[] { I("ammo_a", "10毫米彈藥"), I("ammo_b", "10毫米彈藥"), I("water_filter", "濾水器"), I("water_filter", "濾水器"), I("bottle", "空瓶") },
                new[] { Bullet(), Filter() });
            var lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = r });
            Eq(string.Join("|", lines.Select(l => l.Text)),
                $"地下交易所・今晚|10毫米彈藥\u00A0×2\u00A0→\u00A0隨機食物|濾水器\u00A02/3（還差\u00A01\u00A0個\u00A0→\u00A0全新濾水器）|差一點的{Z}濾水器\u00A0×2\u00A0會被清掉", "提示：會成交（差一點的會被清掉）");
            Eq(string.Join(",", lines.Select(l => l.Tone)), "Header,Good,Partial,Warn", "提示：會成交的顏色");

            // 只有差一點的：差一點的那行；英文
            r = ExchangeSim.Run(new[] { I("ammo_a", "10毫米彈藥") }, new[] { Bullet() });
            lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = r });
            Eq(lines.Last().Text, $"差一點的10毫米彈藥{Z}會被清掉", "提示：只有差一點的");
            lines = PreviewText.Tooltip(L("en"), new PreviewInput { JanitorialOn = true, Result = r });
            Eq(lines.Last().Text, "10毫米彈藥 from incomplete trades will be cleared", "提示：只有差一點的（英文）");

            // 沒有可換的：便宜的報紙不提；值錢的列出來
            r = ExchangeSim.Run(new[] { I("newspaper", "報紙") }, new[] { Bullet() });
            lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = r });
            Eq(string.Join("|", lines.Select(l => l.Text)), "地下交易所・今晚|沒有可換的", "提示：沒有可換的、只有便宜的");
            r = ExchangeSim.Run(new[] { I("newspaper", "報紙"), I("water_filter", "濾水器", value: 40) }, new List<SimBarter>());
            lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = r });
            Eq(string.Join("|", lines.Select(l => l.Text)), $"地下交易所・今晚|沒有可換的|值錢的{Z}濾水器{Z}會被清掉", "提示：沒有可換的、值錢的列出來");
            Eq(string.Join(",", lines.Select(l => l.Tone)), "Header,Normal,Warn", "提示：值錢的是橘字");

            // 走私者暗格（改進）和裡面的東西留著：值錢的也不列；只剩它們時不說會被清掉
            r = ExchangeSim.Run(new[] { I("ammo_a", "10毫米彈藥"), I("ammo_b", "10毫米彈藥"), I("newspaper", "報紙"), I("smuggler_bay_mod", "走私者暗格（改進）", kept: true, value: 900), I("bottle", "空瓶", kept: true, value: 50) },
                new[] { Bullet() });
            lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = r });
            Eq(string.Join("|", lines.Select(l => l.Text)), "地下交易所・今晚|10毫米彈藥\u00A0×2\u00A0→\u00A0隨機食物", "提示：走私者暗格（改進）與裡面值錢的不算會被清掉");
            r = ExchangeSim.Run(new[] { I("smuggler_bay_mod", "走私者暗格（改進）", kept: true), I("bottle", "空瓶", kept: true) }, new[] { Bullet() });
            lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = r });
            Eq(string.Join("|", lines.Select(l => l.Text)), "地下交易所・今晚|沒有可換的", "提示：只有走私者暗格（改進）時不說會被清掉");
            // 差一點的彈藥在暗格裡：留著，沒有「差一點的會被清掉」那行
            r = ExchangeSim.Run(new[] { I("newspaper", "報紙"), I("smuggler_bay_mod", "走私者暗格（改進）", kept: true), I("ammo_a", "10毫米彈藥", kept: true) },
                new[] { Bullet() });
            lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = r });
            Check(lines.Last().Tone == Tone.Partial && lines.All(l => !l.Text.StartsWith("差一點的")), "提示：差一點的東西在暗格裡，不說會被清掉");
            // Rev16：暗格（改進）裡的物資箱裡的彈藥 Kept：收剩的留著，沒有多放那行，也不說會被清掉
            var tBay = I("smuggler_bay_mod", "走私者暗格（改進）", kept: true);
            var tCrate = I("sec_box", "治安部物資箱", kept: true, parent: tBay);
            r = ExchangeSim.Run(new[] { I("newspaper", "報紙"), tBay, tCrate, I("ammo_a", "10毫米彈藥", kept: true, parent: tCrate),
                I("ammo_b", "10毫米彈藥", kept: true, parent: tCrate), I("ammo_c", "10毫米彈藥", kept: true, parent: tCrate) }, new[] { Bullet() });
            lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = r });
            Eq(string.Join("|", lines.Select(l => l.Text)), "地下交易所・今晚|10毫米彈藥\u00A0×2\u00A0→\u00A0隨機食物",
                "提示（Rev16）：暗格（改進）裡的物資箱裡收剩的彈藥不算多放、不算在會被清掉裡");
            // 裝著暗格（改進）的背包：Rev16 背包本身留著，只清外面的報紙和背包裡的報紙；Rev15 以前背包被清掉，裡面全部跟著不見
            // （暗格裡值錢的空瓶 30 也跟著不見，所以列出來）。
            // 遊戲裡做不到（背包不收暗格（改進）：ContainerHelper.InitContainerItem 拒收帶 CONTAINER_TAG、又沒有可巢狀標籤的東西），這裡只測規則。
            // 清單照廣度優先：報紙、背包、背包裡的（暗格、報紙）、暗格裡的空瓶
            List<SimItem> BagWithBay(bool rev16)
            {
                var b = I("backpack", "背包", kept: rev16);
                var m = I("smuggler_bay_mod", "走私者暗格（改進）", kept: true, parent: b);
                return new List<SimItem> { I("newspaper", "報紙"), b, m, I("newspaper", "報紙", parent: b), I("bottle", "空瓶", kept: true, parent: m, value: 30) };
            }
            lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = ExchangeSim.Run(BagWithBay(true), new[] { Bullet() }) });
            Eq(string.Join("|", lines.Select(l => l.Text)), "地下交易所・今晚|沒有可換的", "提示（Rev16）：裝著暗格（改進）的背包留著，裡面值錢的不列");
            lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = ExchangeSim.Run(BagWithBay(false), new[] { Bullet() }) });
            Eq(string.Join("|", lines.Select(l => l.Text)), $"地下交易所・今晚|沒有可換的|值錢的{Z}空瓶{Z}會被清掉", "提示（Rev15 以前）：裝著暗格（改進）的背包被清掉，裡面值錢的列出來");

            // Rev16：實機測試布置的情境（本週促銷清空，只有常駐的）。清單照廣度優先，同一層照放進去的順序
            // （物品欄拖進垃圾桶時先暗格、再外面那包）：暗格（改進）、外面的種子包；暗格裡的物資箱、暗格裡的種子包；外面包裡的 2 顆；
            // 物資箱裡的彈藥 3 發、奧克西莫注射器 2 支；暗格裡那包的 3 顆。暗格以下全部 Kept，外面那包和包裡的不 Kept。
            // 彈藥那筆收走箱子裡 2 發，收剩的 1 發留著、不算多放；走私者暗格那筆差一點，配到的注射器留著，所以沒有「差一點的會被清掉」；
            // 會被清掉的只有外面那包和包裡 2 顆（便宜的，不提）。
            var kBay = I("smuggler_bay_mod", "走私者暗格（改進）", kept: true);
            var kOutPack = I("seed_packet", "一包營養果種子");
            var kCrate = I("sec_box", "治安部物資箱", kept: true, parent: kBay);
            var kInPack = I("seed_packet", "一包營養果種子", kept: true, parent: kBay);
            var kItems = new List<SimItem> { kBay, kOutPack, kCrate, kInPack };
            kItems.AddRange(Enumerable.Range(0, 2).Select(_ => I("seed_nutrifruit", "營養果種子", parent: kOutPack)));
            kItems.AddRange(Enumerable.Range(0, 3).Select(_ => I("ammo_10mm", "10毫米彈藥", kept: true, parent: kCrate)));
            kItems.AddRange(Enumerable.Range(0, 2).Select(_ => I("pink_injector", "奧克西莫注射器", kept: true, parent: kCrate)));
            kItems.AddRange(Enumerable.Range(0, 3).Select(_ => I("seed_nutrifruit", "營養果種子", kept: true, parent: kInPack)));
            var kSm = Smuggler();
            kSm.Conditions[0].Label = "走私者暗格";
            foreach (var c in kSm.Conditions.Skip(1)) c.Label = "奧克西莫注射器";
            r = ExchangeSim.Run(kItems, new[] { Bullet(), kSm });
            Eq(string.Join(",", Ids(r.Accepted)), "bullet_barter", "Rev16 實機情境：只有彈藥那筆成交");
            Eq(r.Accepted[0].Taken.Count, 2, "Rev16 實機情境：彈藥那筆收走箱子裡 2 發");
            Eq(string.Join(",", r.Partial.Select(p => p.Barter.Id)), "smuggler_barter", "Rev16 實機情境：走私者暗格那筆差一點");
            Eq(r.Partial[0].Matched.Count(m => m), 2, "Rev16 實機情境：走私者暗格那筆配到 2 支注射器（暗格 0/1）");
            Check(r.Cleared.SequenceEqual(new[] { kOutPack, kItems[4], kItems[5] }), "Rev16 實機情境：只清外面那包和包裡 2 顆");
            Eq(r.Surplus().Count, 0, "Rev16 實機情境：沒有多放的");
            lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = r });
            Eq(string.Join("|", lines.Select(l => l.Text)),
                "地下交易所・今晚|10毫米彈藥\u00A0×2\u00A0→\u00A0隨機食物|走私者暗格\u00A00/1、奧克西莫注射器\u00A02/8（還差\u00A07\u00A0個\u00A0→\u00A0走私者暗格（改進）＋隨機附贈）",
                "提示（Rev16 實機情境）：沒有多放的，差一點的留在暗格裡不說會被清掉");
            Eq(string.Join(",", lines.Select(l => l.Tone)), "Header,Good,Partial", "提示（Rev16 實機情境）的顏色");

            // 今晚沒用清潔服務：照樣預覽，灰色，不說會被清掉
            r = ExchangeSim.Run(new[] { I("ammo_a", "10毫米彈藥"), I("ammo_b", "10毫米彈藥"), I("newspaper", "報紙") }, new[] { Bullet() });
            lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = false, Result = r });
            Eq(string.Join("|", lines.Select(l => l.Text)), "地下交易所・今晚|今晚沒有使用清潔服務，不會交換|10毫米彈藥\u00A0×2\u00A0→\u00A0隨機食物", "提示：今晚沒用清潔服務");
            Eq(string.Join(",", lines.Select(l => l.Tone)), "Header,Warn,Dim", "提示：今晚沒用清潔服務的顏色");
            // 清潔服務還沒開放（正式版 Fence 開局的第 1～9 天）：警告換一句，其餘照「沒用」灰色預覽
            lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = false, JanitorialLocked = true, Result = r });
            Eq(string.Join("|", lines.Select(l => l.Text)), "地下交易所・今晚|還沒有清潔服務，不會交換|10毫米彈藥\u00A0×2\u00A0→\u00A0隨機食物", "提示：清潔服務還沒開放");
            Eq(string.Join(",", lines.Select(l => l.Tone)), "Header,Warn,Dim", "提示：清潔服務還沒開放的顏色");

            // 被禁用：不交換，值錢的照樣列
            r = ExchangeSim.Run(new[] { I("ammo_a", value: 20), I("toxic", hazard: true, value: 90) }, new List<SimBarter>());
            lines = PreviewText.Tooltip(s, new PreviewInput { Distrusted = true, Rep = -97, Threshold = -40, BannedText = "（遊戲的說明）", JanitorialOn = true, Result = r });
            Eq(string.Join("|", lines.Select(l => l.Text)), "地下交易所|（遊戲的說明）|黑市聲望\u00A0-97（需要高於\u00A0-40）|值錢的ammo_a\u00A0會被清掉", "提示：被禁用");
            Eq(lines.Last().Tone, Tone.Warn, "提示：被禁用時值錢的是橘字");
            lines = PreviewText.Tooltip(s, new PreviewInput { Distrusted = true, Rep = -97, Threshold = -40, JanitorialOn = true, Result = r, ValuablesMin = 21 });
            Eq(lines.Count, 3, "提示：被禁用、沒有值錢的時不加行");
            lines = PreviewText.Tooltip(s, new PreviewInput { Distrusted = true, Rep = -97, Threshold = -40, JanitorialOn = false, Result = r });
            Eq(lines.Count, 3, "提示：被禁用、沒用清潔服務時不說會被清掉");
            Eq(lines[1].Text, s.BannedShort, "提示：遊戲字串讀不到時用 mod 的說明");

            // 夢塵純度不夠
            r = ExchangeSim.Run(new[] { I("dream_dust", "一小瓶「夢塵」", purity: 20), I("dream_dust", "一小瓶「夢塵」", purity: 25) }, new[] { DreamDust() });
            lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = r });
            Eq(lines[1].Text, "一小瓶「夢塵」\u00A0×2：純度合計\u00A045，不到\u00A060，會被收走但換不到東西", "提示：夢塵純度不夠");
            Eq(lines[1].Tone, Tone.Warn, "提示：夢塵純度不夠是警告色");

            // 差一點，條件有兩種
            var items = new List<SimItem> { I("smuggler_bay", "走私者暗格") };
            items.AddRange(Enumerable.Range(0, 3).Select(_ => I("pink_injector", "奧克西莫注射器")));
            var sm = Smuggler();
            sm.Conditions[0].Label = "走私者暗格";
            foreach (var c in sm.Conditions.Skip(1)) c.Label = "奧克西莫注射器";
            r = ExchangeSim.Run(items, new[] { sm });
            Eq(PreviewText.PartialText(s, r.Partial[0]), "走私者暗格\u00A01/1、奧克西莫注射器\u00A03/8（還差\u00A05\u00A0個\u00A0→\u00A0走私者暗格（改進）＋隨機附贈）", "差一點：條件有兩種");

            // 夜間報告
            var deals = new List<NightDeal>
            {
                new NightDeal { BarterId = "bullet_barter", Taken = { "10毫米彈藥", "10毫米彈藥" }, Outputs = { "「泥炭」合成肉" } },
                new NightDeal { BarterId = "sec_crate_barter", Taken = { "鑰匙卡", "鑰匙卡", "鑰匙卡" }, Outputs = { "治安部物資箱" } },
            };
            Eq(PreviewText.Report(s, deals, "黑市聲望"), "地下交易所在垃圾桶裡留下了：「泥炭」合成肉、治安部物資箱。", "報告：只寫留下了什麼");
            deals.Add(new NightDeal { BarterId = "bm_rep_barter", Taken = { "拾荒者信物" }, RepDelta = 25 });
            Eq(PreviewText.Report(s, deals, "黑市聲望"), "地下交易所在垃圾桶裡留下了：「泥炭」合成肉、治安部物資箱（黑市聲望\u00A0+25）。", "報告：東西加聲望");
            Eq(PreviewText.Report(s, new[] { new NightDeal { BarterId = "bm_rep_barter", RepDelta = 24.6 } }, "黑市聲望"), "地下交易所：黑市聲望\u00A0+24.6。", "報告：只換到聲望（照兩位小數寫，不捨成整數）");
            Eq(PreviewText.Report(s, new[] { new NightDeal { BarterId = ExchangeSim.DreamDustBarterId, Taken = { "夢塵", "夢塵" }, NoOutput = true } }, "黑市聲望"),
                $"地下交易所收走了{Z}夢塵\u00A0×2，但純度不夠，什麼也沒留下。", "報告：純度不夠");
            Eq(PreviewText.Report(s, new[] { new NightDeal { BarterId = "bm_rep_barter", Taken = { "拾荒者信物" }, NoOutput = true } }, "黑市聲望"),
                $"地下交易所收走了{Z}拾荒者信物，什麼也沒留下。", "報告：聲望到頂（不是純度的句子）");
            Eq(PreviewText.Report(s, new[] { new NightDeal { BarterId = "x", Outputs = { "甲" }, Destroyed = { "乙" } } }, "黑市聲望"),
                $"地下交易所在垃圾桶裡留下了：甲。垃圾桶放不下，乙{Z}被銷毀了。", "報告：放不下被銷毀（兩句直接接）");
            Check(PreviewText.Report(s, new List<NightDeal>(), "黑市聲望") == null, "報告：沒成交就不加行");
            Eq(PreviewText.Report(L("en"), new[] { new NightDeal { Outputs = { "Peat", "Peat" } } }, "Blackmarket Reputation"),
                "The Underground Exchange left in the trash can: Peat\u00A0x2.", "報告：英文");
            Eq(PreviewText.ReportLine(s, "地下交易所：黑市聲望\u00A0+25。", "6E3F78", "88948A"),
                "<color=#6E3F78>地下交易所：黑市聲望\u00A0+25。</color><size=80%><color=#88948A>（交易所預覽\u00A0mod）</color></size>", "報告：句尾加 mod 標示");
            Check(PreviewText.ReportLine(L("en"), "x", "a", "b").EndsWith("<color=#b> (Exchange Preview mod)</color></size>"), "報告：英文的標示前面空一格");

            // 多放的：放在差一點後面、「差一點的會被清掉」前面
            r = ExchangeSim.Run(new[] { I("ammo_a", "10毫米彈藥"), I("ammo_b", "10毫米彈藥"), I("ammo_c", "10毫米彈藥"), I("ammo_d", "10毫米彈藥"),
                I("water_filter", "濾水器"), I("newspaper", "報紙") }, new[] { Bullet(), Filter() });
            lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = r });
            Eq(string.Join("|", lines.Select(l => l.Text)),
                $"地下交易所・今晚|10毫米彈藥\u00A0×2\u00A0→\u00A0隨機食物|濾水器\u00A01/3（還差\u00A02\u00A0個\u00A0→\u00A0全新濾水器）|多放的10毫米彈藥\u00A0×2\u00A0會被清掉（每晚只換一次）|差一點的{Z}濾水器{Z}會被清掉", "提示：多放的");
            Eq(string.Join(",", lines.Select(l => l.Tone)), "Header,Good,Partial,Warn,Warn", "提示：多放的是警告色");
            // 只有多放的：沒有「差一點的」那行
            r = ExchangeSim.Run(new[] { I("ammo_a", "甲彈"), I("ammo_b", "甲彈"), I("ammo_c", "乙彈") }, new[] { Bullet() });
            lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = r });
            Eq(string.Join("|", lines.Select(l => l.Text)), $"地下交易所・今晚|甲彈\u00A0×2\u00A0→\u00A0隨機食物|多放的{Z}乙彈{Z}會被清掉（每晚只換一次）", "提示：只有多放的、名稱結尾是中文不補空白（前後加零寬空白）");
            // 今晚沒用清潔服務：照樣列、灰色
            lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = false, Result = r });
            Eq(string.Join(",", lines.Select(l => l.Tone)), "Header,Warn,Dim,Dim", "提示：沒用清潔服務時多放的也變灰");
            Eq(string.Join("|", PreviewText.Tooltip(L("en"), new PreviewInput { JanitorialOn = true, Result = r }).Skip(2).Select(l => l.Text)),
                "Extra 乙彈 will be cleared (one trade per night)", "提示：英文的多放");

            // 英文不用「→」（正式版的英文字型沒有這個字）：會成交與差一點都寫「for」
            // （差一點那行的名稱是條件的標籤，測試用的 Filter() 標成「濾水器」；產出也是測試用的中文）
            r = ExchangeSim.Run(new[] { I("ammo_a", "10mm Ammunition"), I("ammo_b", "10mm Ammunition"), I("water_filter", "Water Filter") }, new[] { Bullet(), Filter() });
            var enLines = PreviewText.Tooltip(L("en"), new PreviewInput { JanitorialOn = true, Result = r }).Select(l => l.Text).ToList();
            Eq(enLines[1], "10mm Ammunition\u00A0x2 for 隨機食物", "提示：英文會成交的那行用 for");
            Eq(enLines[2], "濾水器 1/3 (2 more for 全新濾水器)", "提示：英文差一點的那行用 for");
            Check(enLines.All(t => !t.Contains('→')), "提示：英文沒有「→」");

            // 中英混排：清單以英數字結尾、後面直接接中文才補空白
            Eq(PreviewText.Fill(false, false, "多放的{0}會被清掉", "彈藥\u00A0×2"), "多放的彈藥\u00A0×2 會被清掉", "補空白：×2 後面接中文");
            Eq(PreviewText.Fill(false, false, "多放的{0}會被清掉", "彈藥"), "多放的彈藥會被清掉", "補空白：中文結尾不補");
            Eq(PreviewText.Fill(false, false, "Extra {0} will", "Ammo\u00A0x2"), "Extra Ammo\u00A0x2 will", "補空白：英文本來就有空白");
            Eq(PreviewText.Fill(false, false, "{0}。", "A\u00A0x2"), "A\u00A0x2。", "補空白：後面是標點不補");

            // 結束一天的提醒
            Eq(PreviewText.Reminder(s, new[] { "治安部物資箱", "「泥炭」合成肉" }, null), $"交易所換來的{Z}治安部物資箱、「泥炭」合成肉{Z}還在垃圾桶裡，今晚會被清掉", "提醒");
            Eq(PreviewText.Reminder(s, new[] { "治安部物資箱" }, new[] { "彈藥", "彈藥" }),
                $"交易所換來的{Z}治安部物資箱{Z}還在垃圾桶裡，今晚會被清掉\n多放的{Z}彈藥\u00A0×2\u00A0今晚也會被清掉（每晚只換一次）", "提醒：兩種都有，第二行說「也會」");
            Eq(PreviewText.Reminder(s, new string[0], new[] { "彈藥", "彈藥" }), $"多放的{Z}彈藥\u00A0×2\u00A0今晚會被清掉（每晚只換一次）", "提醒：只有多放的");
            Check(PreviewText.Reminder(s, new string[0], new string[0]) == null, "提醒：都沒有就是 null");
            Eq(PreviewText.BannedBlock(s, -97, -40, 16, 12),
                "<size=16>地下交易所不跟你交易</size>\n<size=12>黑市聲望\u00A0<nobr>-97</nobr>（需要高於\u00A0<nobr>-40</nobr>）</size>", "清單紅字：只用短句，數字不從減號斷行");
            Check(PreviewText.BannedBlock(L("en"), -97, -40, 16, 12).StartsWith("<size=16>The Underground Exchange won't trade with you</size>"),
                "清單紅字：英文用 mod 自己的話");
        }

        /// <summary>
        /// 中文、日文的句子裡沒有半形空白：遊戲的提示框在寬度內最後一個半形空白斷行，
        /// 中日文改用不斷行空白（csv 的值與程式補的都是），才會照中文的習慣填滿一行再切。西文照舊用半形空白。
        /// 情境照 Text()、Purity()、Promos() 的，涵蓋提示的每種行、夜間報告、結束一天的提醒、清單紅字。
        /// </summary>
        static void NoBreakSpaces()
        {
            const string Nbsp = " ";
            foreach (var lang in new[] { "zh", "zh-Hant", "ja" })
                Check(Strings.UsesNoBreakSpaces(lang) && L(lang).NoBreakSpaces && L(lang).Space == Nbsp, $"{lang}：補的空白用不斷行空白");
            foreach (var lang in LocPick.Western)
                Check(!Strings.UsesNoBreakSpaces(lang) && !L(lang).NoBreakSpaces && L(lang).Space == " ", $"{lang}：補的空白照舊是半形空白");

            // Fill 在「×2」後面接非 ASCII 字母時補的空白：中日文是不斷行空白，英文是半形空白
            Eq(PreviewText.Fill(false, true, "多放的{0}會被清掉", "彈藥 ×2"), "多放的彈藥 ×2 會被清掉", "補空白：中日文補不斷行空白");
            Eq(PreviewText.Fill(false, true, "多放的{0}會被清掉", "彈藥"), "多放的彈藥會被清掉", "補空白：中日文、中文結尾照樣不補");
            var ja = L("ja");
            Eq(PreviewText.Fill(ja, ja.SurplusLine, "弾薬 ×2"), "余分な弾薬 ×2 は回収される（取引は1晩に1回）", "補空白：日文的「×2」後面接假名補不斷行空白");
            Eq(PreviewText.Fill(L("en"), "多放的{0}會", "Ammo x2"), "多放的Ammo x2 會", "補空白：英文的這份補半形空白");

            foreach (var lang in new[] { "zh", "zh-Hant", "ja" })
                foreach (var t in Sentences(L(lang), "黑市聲望"))
                    Check(!t.Contains(' '), $"{lang}：句子裡沒有半形空白（「{t.Replace(Nbsp, "·")}」）");

            // 西文照舊：名稱和「2/3」之間、聲望和數字之間、句子裡的單字之間都是半形空白
            var en = L("en");
            var enAll = Sentences(en, "Blackmarket Reputation");
            Check(enAll.Any(t => t.StartsWith("濾水器 1/3 (")), "英文：差一點的名稱和 1/3 之間是半形空白");
            Check(enAll.Any(t => t.Contains("Blackmarket Reputation +25")), "英文：聲望和數字之間是半形空白");
            Check(enAll.Any(t => t.Contains(" from incomplete trades")), "英文：句子裡的單字之間是半形空白");
            Check(enAll.All(t => !t.Contains(" ") || t.Contains(" x")), "英文：不斷行空白只在數量（x2）前面");
        }

        /// <summary>給 NoBreakSpaces 檢查的句子：提示的每種行、夜間報告（含 mod 標示）、結束一天的提醒、清單紅字。repLabel 是遊戲的「黑市聲望」。</summary>
        static List<string> Sentences(Strings s, string repLabel)
        {
            var all = new List<string>();
            void Add(IEnumerable<Line> lines) => all.AddRange(lines.Select(l => l.Text).Where(t => t.Length > 0));

            // 會成交＋差一點＋多放的＋差一點的會被清掉＋值錢的（超過 3 種，接件數）
            var r = ExchangeSim.Run(new[] { I("ammo_a", "10毫米彈藥"), I("ammo_b", "10毫米彈藥"), I("ammo_c", "10毫米彈藥"), I("ammo_d", "10毫米彈藥"),
                I("water_filter", "濾水器"), I("newspaper", "報紙"), I("v1", "撬棍", value: 90), I("v2", "繃帶", value: 18), I("v3", "代乳", value: 16),
                I("v4", "線纜", value: 17), I("v4", "線纜", value: 17) }, new[] { Bullet(), Filter() });
            var on = new PreviewInput { JanitorialOn = true, Result = r };
            var promos = new List<SimBarter>
            {
                B("sec_crate_barter", 3, "治安部物資箱", Repeat(() => ById("sec_keycard", "一次性鑰匙卡（治安）"), 3)),
                B("bm_rep_barter", 1, repLabel + s.Space + "+25", ById("scav_token", "拾荒者信物")),
            };
            Add(PreviewText.TooltipFull(s, on, promos));
            // 只有差一點的、沒有可換的
            Add(PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = ExchangeSim.Run(new[] { I("ammo_a", "10毫米彈藥") }, new[] { Bullet() }) }));
            // 沒用清潔服務、清潔服務還沒開放
            Add(PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = false, Result = r }));
            Add(PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = false, JanitorialLocked = true, Result = r }));
            // 被禁用
            var bannedRun = ExchangeSim.Run(new[] { I("ammo_a"), I("toxic", hazard: true) }, new List<SimBarter>());
            Add(PreviewText.Tooltip(s, new PreviewInput { Distrusted = true, Rep = -97, Threshold = -40, JanitorialOn = true, Result = bannedRun }));
            // 夢塵：純度不夠、常駐的純度提示、加強版的純度提示（最高級與下一級）
            Add(PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true,
                Result = ExchangeSim.Run(new[] { I("dream_dust", "一小瓶「夢塵」", purity: 20), I("dream_dust", "一小瓶「夢塵」", purity: 25) }, new[] { DreamDust() }) }));
            Add(PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true,
                Result = ExchangeSim.Run(new[] { I("dream_dust", "一小瓶「夢塵」", purity: 42), I("dream_dust", "一小瓶「夢塵」", purity: 43) }, new[] { DreamDust() }) }));
            Add(PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true,
                Result = ExchangeSim.Run(Enumerable.Range(0, 5).Select(_ => I("dream_dust", "一小瓶「夢塵」", purity: 72)).ToList(), new[] { DreamDust(), ImprovedDreamDust() }) }));
            Add(PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true,
                Result = ExchangeSim.Run(Enumerable.Range(0, 4).Select(_ => I("dream_dust", "一小瓶「夢塵」", purity: 99)).ToList(), new[] { ImprovedDreamDust() }) }));
            Add(PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true,
                Result = ExchangeSim.Run(new[] { I("dream_dust", "一小瓶「夢塵」", purity: 65), I("dream_dust", "一小瓶「夢塵」", purity: 65) }, new[] { DreamDust() }) }));

            // 夜間報告：東西加聲望、只換到聲望、純度不夠、聲望到頂、放不下被銷毀；句尾的 mod 標示
            var deals = new List<NightDeal>
            {
                new NightDeal { BarterId = "bullet_barter", Taken = { "10毫米彈藥", "10毫米彈藥" }, Outputs = { "「泥炭」合成肉", "「泥炭」合成肉" } },
                new NightDeal { BarterId = "bm_rep_barter", Taken = { "拾荒者信物" }, RepDelta = 25 },
                new NightDeal { BarterId = ExchangeSim.DreamDustBarterId, Taken = { "夢塵", "夢塵" }, NoOutput = true },
                new NightDeal { BarterId = "x", Destroyed = { "乙" } },
            };
            all.Add(PreviewText.ReportLine(s, PreviewText.Report(s, deals, repLabel), "6E3F78", "88948A"));
            all.Add(PreviewText.Report(s, new[] { new NightDeal { BarterId = "bm_rep_barter", RepDelta = 25 } }, repLabel));
            all.Add(PreviewText.Report(s, new[] { new NightDeal { BarterId = "bm_rep_barter", Taken = { "拾荒者信物" }, NoOutput = true } }, repLabel));
            // 結束一天的提醒（換來的、多放的、差一點的）與值錢的那行（兩種說法）
            all.AddRange(PreviewText.Reminder(s, new[] { "治安部物資箱" }, new[] { "彈藥", "彈藥" }, null, false, new[] { "濾水器" }).Split('\n'));
            all.Add(PreviewText.Reminder(s, null, null, null, false, new[] { "濾水器" }));
            var vals = ExchangeSim.Valuables(r, 16, null);
            all.Add(PreviewText.ValuablesReminder(s, vals, false));
            all.Add(PreviewText.ValuablesReminder(s, vals, true));
            // 地下交易所加次：合併的成交行、多放的（次數用完）、本週促銷的次數、疊著換不到、夢塵最低的純度、提醒的三種
            var card = "一次性鑰匙卡（治安）";
            var secNightly = P(B("sec_crate_barter", 3, "治安部物資箱", Repeat(() => ById("sec_keycard", card), 3)));
            var nt = new NightlyTrades();
            Add(PreviewText.TooltipFull(s, new PreviewInput { JanitorialOn = true,
                Result = ExchangeSim.Run(N("sec_keycard", card, 10).Concat(N("ammo_a", "10毫米彈藥", 3)).ToList(), new List<SimBarter> { Bullet(), secNightly }, nt) }, promos));
            Add(PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true,
                Result = ExchangeSim.Run(Stack("sec_keycard", card, 3, true), new List<SimBarter> { secNightly }, nt) }));
            Add(PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true,
                Result = ExchangeSim.Run(new[] { 20.0, 20, 25, 25, 50, 50, 70, 70 }.Select(x => I("dream_dust", "一小瓶「夢塵」", purity: x)).ToList(), new List<SimBarter> { DreamDust() }, NT(regular: 4)) }));
            Add(PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true,
                Result = ExchangeSim.Run(new[] { 99.0, 99, 99, 99, 72, 72, 72, 72 }.Select(x => I("dream_dust", "一小瓶「夢塵」", purity: x)).ToList(), new List<SimBarter> { P(ImprovedDreamDust()) }, nt) }));
            all.AddRange(PreviewText.Reminder(s, new[] { "治安部物資箱" }, new[] { "彈藥", "彈藥" }, new[] { card, card, card }, true).Split('\n'));
            // 遊戲 101：成交行接駭客門卡那段、加次那行（卡名用中文，只查格式字串本身的空白）
            var sec101 = P(B("sec_crate_barter", 2, "治安部物資箱", Repeat(() => KC("sec_keycard", card), 3)));
            Add(PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, LockName = LockNameHant,
                Result = ExchangeSim.Run(new List<SimItem> { H("LOCK_ID_SEC=3", "駭客卡"), I("sec_keycard", card) }, new[] { sec101 }, null, true) }));
            Add(PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true,
                Result = ExchangeSim.Run(new List<SimItem> { H("LOCK_ID_SEC=3", "駭客卡") }, new List<SimBarter> { sec101 }, nt, true) }));
            // 走私者暗格（改進）防呆：兩組、組內合併計數
            all.Add(PreviewText.BayWarning(s, new List<(string, IEnumerable<string>)>
            {
                ("治安部物資箱", new[] { card, card, card, "模組" }),
                ("熔爐", new[] { "模組", "模組" }),
            }));
            // 清單紅字
            all.Add(PreviewText.BannedBlock(s, -97, -40, 16, 12));
            return all;
        }

        /// <summary>
        /// 本週促銷：一筆一行「條件 → 產出」、紫色標題＋白字、
        /// 提示的順序（今晚 → 空一行 → 促銷 → mod 標示）、什麼時候列。
        /// 條件的名稱與產出照遊戲裡 ExchangeReader 給的（物品名稱是遊戲的字串表），這裡直接寫。
        /// </summary>
        static void Promos()
        {
            var s = L("zh-Hant");
            var en = L("en");
            // 遊戲 promotionalBarter 的順序：加強版夢塵、治安部物資箱、……、黑市聲望
            List<SimBarter> Week(bool english) => new List<SimBarter>
            {
                B("improved_dream_dust_barter", 4, english ? "random medical supplies" : "隨機醫療用品",
                    Repeat(() => ById("dream_dust", english ? "Vial of \"Dream Dust\"" : "一小瓶「夢塵」"), 4)),
                B("sec_crate_barter", 3, english ? "Security Department Supply Crate" : "治安部物資箱",
                    Repeat(() => ById("sec_keycard", english ? "Disposable Keycard (Security)" : "一次性鑰匙卡（治安）"), 3)),
                B("bm_rep_barter", 1, english ? "Blackmarket Reputation +25" : "黑市聲望\u00A0+25",
                    ById("scav_token", english ? "Scavenger's Token" : "拾荒者信物")),
            };

            var promo = PreviewText.Promos(s, Week(false));
            Eq(string.Join("|", promo.Select(l => l.Text)),
                "本週促銷|一小瓶「夢塵」\u00A0×4\u00A0→\u00A0隨機醫療用品|一次性鑰匙卡（治安）\u00A0×3\u00A0→\u00A0治安部物資箱|拾荒者信物\u00A0→\u00A0黑市聲望\u00A0+25", "促銷：一筆一行、同名合併計數、照遊戲的順序");
            Eq(string.Join(",", promo.Select(l => l.Tone)), "Header,Normal,Normal,Normal", "促銷：標題紫色、三筆白字");
            Eq(promo[0].Tone, Tone.Header, "促銷：標題和「地下交易所・今晚」同色");
            Check(PreviewText.Promos(s, new List<SimBarter>()).Count == 0, "促銷：沒有本週促銷就沒有這段（不加標題）");
            Check(PreviewText.Promos(s, null).Count == 0, "促銷：null 也不加");

            var enPromo = PreviewText.Promos(en, Week(true)).Select(l => l.Text).ToList();
            Eq(enPromo[0], "This week's promotions", "促銷：英文標題");
            Eq(enPromo[2], "Disposable Keycard (Security)\u00A0x3 for Security Department Supply Crate", "促銷：英文合併計數的那筆用 for");
            Eq(enPromo[3], "Scavenger's Token for Blackmarket Reputation +25", "促銷：英文單件的那筆");
            Check(enPromo.All(t => !t.Contains('→')), "促銷：英文沒有「→」");
            Check(en.PromoHeader.All(c => c < 128) && en.CfgPromos.All(c => c < 128) && en.CfgPromosTip.All(c => c < 128),
                "促銷：英文的新字串只用 ASCII（正式版英文字型缺符號）");

            // 提示整體的順序：今晚那段 → 空一行 → 促銷 → mod 標示
            var r = ExchangeSim.Run(new[] { I("ammo_a", "10毫米彈藥"), I("ammo_b", "10毫米彈藥") }, new[] { Bullet() });
            var on = new PreviewInput { JanitorialOn = true, Result = r };
            var lines = PreviewText.TooltipFull(s, on, Week(false));
            Eq(string.Join("|", lines.Select(l => l.Text)),
                "地下交易所・今晚|10毫米彈藥\u00A0×2\u00A0→\u00A0隨機食物||本週促銷|一小瓶「夢塵」\u00A0×4\u00A0→\u00A0隨機醫療用品|一次性鑰匙卡（治安）\u00A0×3\u00A0→\u00A0治安部物資箱|拾荒者信物\u00A0→\u00A0黑市聲望\u00A0+25|交易所預覽（mod）",
                "提示：今晚 → 空一行 → 促銷 → mod 標示");
            Eq(string.Join(",", lines.Select(l => l.Tone)), "Header,Good,Blank,Header,Normal,Normal,Normal,Dim", "提示：促銷那段的顏色與空行");
            Eq(lines.Count(l => l.Tone == Tone.Blank), 1, "提示：只空一行");
            Check(PreviewText.ShowPromos(on, Week(false)), "有本週促銷：列、加寬");

            // 設定關掉（呼叫端傳 null）、沒有本週促銷：今晚那段後面直接接 mod 標示，不空行、不加寬
            lines = PreviewText.TooltipFull(s, on, null);
            Eq(string.Join("|", lines.Select(l => l.Text)), "地下交易所・今晚|10毫米彈藥\u00A0×2\u00A0→\u00A0隨機食物|交易所預覽（mod）", "提示：設定關掉時不列促銷");
            lines = PreviewText.TooltipFull(s, on, new List<SimBarter>());
            Check(lines.All(l => l.Tone != Tone.Blank) && lines.Last().Text == s.TooltipTag, "提示：沒有本週促銷時不空行、mod 標示照樣在最後");
            Check(!PreviewText.ShowPromos(on, null) && !PreviewText.ShowPromos(on, new List<SimBarter>()), "沒有列促銷時不加寬");

            // 被禁止交易：不列（不會交換）、不加寬
            r = ExchangeSim.Run(new[] { I("ammo_a") }, new List<SimBarter>());
            var banned = new PreviewInput { Distrusted = true, Rep = -97, Threshold = -40, JanitorialOn = true, Result = r };
            lines = PreviewText.TooltipFull(s, banned, Week(false));
            Check(lines.All(l => l.Text != s.PromoHeader && l.Tone != Tone.Blank), "提示：被禁止交易時不列促銷");
            Eq(lines.Last().Text, s.TooltipTag, "提示：被禁止交易時 mod 標示照樣在最後");
            Check(!PreviewText.ShowPromos(banned, Week(false)), "被禁止交易時不加寬");

            // 今晚沒用清潔服務、清潔服務還沒開放：照樣列，白字不變灰
            r = ExchangeSim.Run(new[] { I("ammo_a", "10毫米彈藥"), I("ammo_b", "10毫米彈藥") }, new[] { Bullet() });
            foreach (var locked in new[] { false, true })
            {
                var off = new PreviewInput { JanitorialOn = false, JanitorialLocked = locked, Result = r };
                lines = PreviewText.TooltipFull(s, off, Week(false));
                Eq(string.Join(",", lines.Select(l => l.Tone)), "Header,Warn,Dim,Blank,Header,Normal,Normal,Normal,Dim",
                    locked ? "提示：清潔服務還沒開放時促銷照樣列、白字" : "提示：今晚沒用清潔服務時促銷照樣列、白字");
                Check(PreviewText.ShowPromos(off, Week(false)), locked ? "清潔服務還沒開放時照樣加寬" : "今晚沒用清潔服務時照樣加寬");
            }

            // 篩選與順序：照遊戲 promotionalBarter 的順序，只留本週的；本週的 id 是隨機抽的順序，不照它排
            var gameOrder = new List<string> { "improved_dream_dust_barter", "sec_crate_barter", "med_crate_barter", "eng_crate_barter",
                "seed_barter", "bm_rep_barter", "immunivax_barter" };
            var weekIds = new List<string> { "bm_rep_barter", "improved_dream_dust_barter", "sec_crate_barter" };
            Eq(string.Join(",", ExchangeSim.ActivePromos(gameOrder, x => x, weekIds)),
                "improved_dream_dust_barter,sec_crate_barter,bm_rep_barter", "促銷：照遊戲清單的順序，不照本週 id 抽出來的順序");
            Eq(string.Join(",", ExchangeSim.ActivePromos(new List<string> { "seed_barter", null, "bm_rep_barter" }, x => x,
                    new List<string> { "bm_rep_barter", "not_in_game_barter" })),
                "bm_rep_barter", "促銷：清單裡的 null 跳過、本週 id 不在遊戲清單裡的不列");
            Check(ExchangeSim.ActivePromos(gameOrder, x => x, new List<string>()).Count == 0
                && ExchangeSim.ActivePromos(gameOrder, x => x, null).Count == 0
                && ExchangeSim.ActivePromos<string>(null, x => x, weekIds).Count == 0, "促銷：本週沒有、或讀不到清單時是空的");

            // 同一筆促銷上面已經是差一點的：下面照樣列三筆
            var week = Week(false);
            r = ExchangeSim.Run(new[] { I("sec_keycard", "一次性鑰匙卡（治安）"), I("sec_keycard", "一次性鑰匙卡（治安）") }, week);
            lines = PreviewText.TooltipFull(s, new PreviewInput { JanitorialOn = true, Result = r }, week);
            Check(lines.Any(l => l.Tone == Tone.Partial && l.Text.StartsWith("一次性鑰匙卡（治安）\u00A02/3")), "促銷：上面有差一點的治安鑰匙卡");
            Eq(lines.SkipWhile(l => l.Tone != Tone.Blank).Skip(1).Count(l => l.Tone == Tone.Normal), 3, "促銷：上面已經出現的那筆，下面照樣列（三筆）");
            // 同一筆今晚會成交時也一樣
            r = ExchangeSim.Run(Enumerable.Range(0, 3).Select(_ => I("sec_keycard", "一次性鑰匙卡（治安）")).ToList(), week);
            lines = PreviewText.TooltipFull(s, new PreviewInput { JanitorialOn = true, Result = r }, week);
            Check(lines.Any(l => l.Tone == Tone.Good && l.Text.StartsWith("一次性鑰匙卡（治安）\u00A0×3\u00A0→\u00A0治安部物資箱")), "促銷：上面有今晚會成交的治安鑰匙卡");
            Eq(lines.SkipWhile(l => l.Tone != Tone.Blank).Skip(1).Count(l => l.Tone == Tone.Normal), 3, "促銷：今晚會成交的那筆，下面照樣列（三筆）");

            // 英文、簡中的整份順序與標題
            var bulletTwo = ExchangeSim.Run(new[] { I("ammo_a", "10mm Ammunition"), I("ammo_b", "10mm Ammunition") },
                new[] { B("bullet_barter", 1, "random food", Repeat(() => ByTag("ammo", "Ammunition"), 2)) });
            lines = PreviewText.TooltipFull(en, new PreviewInput { JanitorialOn = true, Result = bulletTwo }, Week(true));
            Eq(string.Join("|", lines.Select(l => l.Text)),
                "Underground Exchange · tonight|10mm Ammunition\u00A0x2 for random food||This week's promotions|Vial of \"Dream Dust\"\u00A0x4 for random medical supplies|"
                + "Disposable Keycard (Security)\u00A0x3 for Security Department Supply Crate|Scavenger's Token for Blackmarket Reputation +25|Exchange Preview (mod)",
                "提示（英文）：今晚 → 空一行 → 促銷 → mod 標示");
            var hans = L("zh");
            Eq(hans.PromoHeader, "本周促销", "促銷：簡中標題");
            lines = PreviewText.TooltipFull(hans, new PreviewInput { JanitorialOn = true, Result = r }, week);
            Eq(string.Join(",", lines.Select(l => l.Tone)), "Header,Good,Blank,Header,Normal,Normal,Normal,Dim", "提示（簡中）：促銷那段的顏色與空行");
            Eq(lines[3].Text, "本周促销", "提示（簡中）：促銷的標題");
            Eq(lines.Last().Text, hans.TooltipTag, "提示（簡中）：mod 標示在最後");
        }

        /// <summary>
        /// public/Localization 的每份 csv（之後加的語言也自動算進來）建出來的字串都填了：Strings.Build 用到的 key 那份都有、
        /// 不是空的、格式化不會丟例外（漏了 {0} 之類的）。
        /// 手寫繁中沒有簡體字（繁中 mod 才不會再轉）、簡中沒有繁體字。
        /// </summary>
        static void StringsComplete()
        {
            Check(Tables.ContainsKey("en") && Tables.ContainsKey("zh") && Tables.ContainsKey("zh-Hant"), "有 en、zh、zh-Hant 三份 csv");
            foreach (var lang in Tables.Keys.OrderBy(k => k, StringComparer.Ordinal))
            {
                Loc.Missing.Clear();
                var s = L(lang);
                foreach (var f in StringFields)
                {
                    var v = (string)f.GetValue(s);
                    Check(!string.IsNullOrEmpty(v), $"{lang}.{f.Name} 沒填");
                    try { string.Format(v ?? "", "a", "b"); }
                    catch (FormatException) { Check(false, $"{lang}.{f.Name} 的格式不對：{v}"); }
                }
                Check(Loc.Missing.Count == 0, $"{lang}.csv 有 Strings.Build 用到的每個 key（少了：{string.Join("、", Loc.Missing)}）");
                // fmt.more_count 只能是 total 或 rest（不認得的當 rest，但寫錯多半是翻譯時把它也翻了）；中文、日文是 total
                Check(s.MoreCount == "total" || s.MoreCount == "rest", $"{lang}.fmt.more_count 是 total 或 rest：{s.MoreCount}");
                Eq(s.MoreCountsTotal, lang == "zh" || lang == "zh-Hant" || lang == "ja", $"{lang}：fmt.more 的件數寫總數（中文、日文）或剩下的（其他）");
            }
            // 2.8.0 拿掉「其餘 N 件」後沒有照數字挑單複數的欄位了（Loc.Plural 跟著拿掉）
            Check(!typeof(Strings).GetFields(BindingFlags.Public | BindingFlags.Instance).Any(f => f.FieldType == typeof(Func<int, string>)), "Strings 沒有單複數的欄位");

            var hant = L("zh-Hant");
            var hans = L("zh");
            Check(!hant.Header.Any(c => "们这时会过还说个里么为后对没换获见".Contains(c)), "繁中字串沒有簡體字（繁中 mod 才不會再轉）");
            // 2.0.0 起新加的句子（純度、設定視窗、本週促銷）：繁中沒有簡體字、簡中沒有繁體字
            var newFields = StringFields.Where(f => f.Name.StartsWith("Purity") || f.Name.StartsWith("Cfg") || f.Name.StartsWith("Promo")).ToList();
            // 純度 5 個、設定 7 組 14 個、本週促銷的標題 1 個；2.5.0 加了地下交易所加次用的純度 5 個、本週促銷的標題 1 個；
            // 2.6.0 加了走私者暗格（改進）防呆的設定 1 組 2 個；2.8.0 加了值錢東西的設定 2 組 4 個
            Check(newFields.Count == 32, $"純度、設定與促銷的字串有 32 個（實際 {newFields.Count}）");
            // 2.5.0 地下交易所加次用的其他句子（多放的、疊著換不到、提醒）也查
            var nightlyNames = new[] { "SurplusLineNightly", "StackedBlocked", "ReminderSurplusNightly", "ReminderSurplusAlsoNightly", "ReminderStacked", "ReminderStackedAlso" };
            newFields.AddRange(StringFields.Where(f => nightlyNames.Contains(f.Name)));
            Check(newFields.Count == 38, $"加上加次 mod 的句子共 38 個（實際 {newFields.Count}）");
            // 2.6.0 走私者暗格（改進）防呆的句子
            newFields.AddRange(StringFields.Where(f => f.Name == "Bay" || f.Name == "BayIn" || f.Name == "BaySep"));
            Check(newFields.Count == 41, $"加上暗格防呆的句子共 41 個（實際 {newFields.Count}）");
            // 2.8.0 差一點的、值錢的
            var valuableNames = new[] { "PartialCleared", "Valuables", "ReminderPartial", "ReminderPartialAlso", "ReminderValuables", "ReminderValuablesAlso", "More" };
            newFields.AddRange(StringFields.Where(f => valuableNames.Contains(f.Name)));
            Check(newFields.Count == 48, $"加上值錢的東西的句子共 48 個（實際 {newFields.Count}）");
            const string simplifiedOnly = "们这会过还说个里么为后对没换获见纯级标显红声间报写进结画洁东贴纸条灯盖状闪开单笔销丢变宽";
            const string traditionalOnly = "們這會過還說個裡麼為後對沒換獲見純級標顯紅聲間報寫進結畫潔東貼紙條燈蓋狀閃開單筆銷丟變寬";
            foreach (var f in newFields)
            {
                var t = (string)f.GetValue(hant);
                var c = t.FirstOrDefault(simplifiedOnly.Contains);
                Check(c == default(char), $"zh-Hant.{f.Name} 有簡體字「{c}」：{t}");
                var h = (string)f.GetValue(hans);
                c = h.FirstOrDefault(traditionalOnly.Contains);
                Check(c == default(char), $"zh.{f.Name} 有繁體字「{c}」：{h}");
            }
        }

        /// <summary>
        /// 2.2.0 的多語系：csv 的 key 與佔位符各語言一樣、2.8.0 的英文、簡中、繁中定稿、
        /// 手寫繁中句子裡名稱旁的零寬空白（簡中、英文不加）、同一行兩句的接法、西文的字串沒有箭頭。
        /// 8 種語言齊不齊、缺字由根目錄的 tools/locale_check.py 查。
        /// </summary>
        static void Localization()
        {
            if (!Tables.TryGetValue("en", out var en)) return;
            // 單複數組的字形換成 base 再比 key；四個字形都要拿掉，ru、pl 的 few、many 才對得到 base
            string[] suffixes = { "one", "few", "many", "other" };
            string Base(string k)
            {
                foreach (var sfx in suffixes)
                    if (k.Length > sfx.Length + 1 && k.EndsWith("." + sfx, StringComparison.Ordinal)) return k.Substring(0, k.Length - sfx.Length - 1);
                return k;
            }
            string Keys(Dictionary<string, string> tb) => string.Join(",", tb.Keys.Select(Base).Distinct().OrderBy(k => k, StringComparer.Ordinal));
            foreach (var (lang, tb) in Tables)
                if (lang != "en") Eq(Keys(tb), Keys(en), $"{lang} 的 key 和英文一樣");
            // 2.8.0 拿掉的「其餘 N 件」三條，每份 csv 都不留
            foreach (var (lang, tb) in Tables)
            {
                var left = tb.Keys.Where(k => Base(k) == "tip.others_cleared" || Base(k) == "tip.all_cleared" || k == "tip.partial_included").ToList();
                Check(left.Count == 0, $"{lang} 沒有拿掉的 key（還有：{string.Join("、", left)}）");
            }
            // 佔位符：單複數組的每個字形和 en 的 .other 比，其他照同一個 key
            static string Holes(string v) => string.Join(",", System.Text.RegularExpressions.Regex.Matches(v, @"\{\d+\}").Select(m => m.Value).OrderBy(x => x));
            foreach (var (lang, tb) in Tables)
                foreach (var (k, v) in tb)
                {
                    var enKey = Base(k) != k ? Base(k) + ".other" : k;
                    if (en.TryGetValue(enKey, out var ev)) Eq(Holes(v), Holes(ev), $"{lang} 的 {k} 佔位符和英文的 {enKey} 一樣");
                }
            // 西文字型（英、德、法、西、俄、波蘭文共用）沒有箭頭：有的語言才查（之後加的翻譯也算）
            foreach (var lang in LocPick.Western)
                if (Tables.TryGetValue(lang, out var tb))
                    foreach (var (k, v) in tb)
                        Check(!v.Contains('→') && !v.Contains('←'), $"{lang} 的 {k} 沒有箭頭（西文字型沒有這個字）：{v}");

            var enS = L("en");
            var hans = L("zh");
            var hant = L("zh-Hant");
            // 2.8.0 的英文、簡中、繁中定稿（定稿）
            var finals = new (string Key, string En, string Zh, string Hant)[]
            {
                ("tip.partial_cleared", "{0} from incomplete trades will be cleared", "差一点的{0}会被清掉", "差一點的{0}會被清掉"),
                ("tip.valuables", "Valuables will be cleared: {0}", "值钱的{0}会被清掉", "值錢的{0}會被清掉"),
                ("remind.partial", "{0} from incomplete trades will be cleared tonight", "差一点的{0}今晚会被清掉", "差一點的{0}今晚會被清掉"),
                ("remind.partial_also", "{0} from incomplete trades will also be cleared tonight", "差一点的{0}今晚也会被清掉", "差一點的{0}今晚也會被清掉"),
                ("remind.valuables", "Valuables will be cleared tonight: {0}", "值钱的{0}今晚会被清掉", "值錢的{0}今晚會被清掉"),
                ("remind.valuables_also", "Valuables will also be cleared tonight: {0}", "值钱的{0}今晚也会被清掉", "值錢的{0}今晚也會被清掉"),
                ("fmt.more", "{0} and {1} more", "{0}\u00A0等\u00A0{1}\u00A0件", "{0}\u00A0等\u00A0{1}\u00A0件"),
                ("fmt.more_count", "rest", "total", "total"),
                ("cfg.valuables", "Valuables reminder", "值钱东西的提醒", "值錢東西的提醒"),
                ("cfg.valuables_tip", "On the End of Day screen, warn when the Janitorial Service will clear valuables in the trash can",
                    "结束一天的画面，清洁服务会清掉垃圾桶里值钱的东西时提醒", "結束一天的畫面，清潔服務會清掉垃圾桶裡值錢的東西時提醒"),
                ("cfg.valuables_min", "Minimum value for valuables", "值钱东西的最低价格", "值錢東西的最低價格"),
                ("cfg.valuables_min_tip", "Items with an Est. Value of this or more count as valuables, in the trash can tooltip and on the End of Day screen\n0 = everything counts",
                    "预估价值在这个数字以上才算值钱，垃圾桶提示和结束一天都照这个\n0＝全部都算", "預估價值在這個數字以上才算值錢，垃圾桶提示和結束一天都照這個\n0＝全部都算"),
                ("cfg.reminder_tip", "On the End of Day screen, warn when the Janitorial Service will clear items from the Exchange still in the trash can, extra items the Exchange won't take, or items from incomplete trades",
                    "结束一天的画面，清洁服务会清掉还在垃圾桶里的交易所换来的东西、多放的或差一点的东西时提醒",
                    "結束一天的畫面，清潔服務會清掉還在垃圾桶裡的交易所換來的東西、多放的或差一點的東西時提醒"),
            };
            foreach (var (key, fe, fz, fh) in finals)
            {
                Eq(en.TryGetValue(key, out var ve) ? ve : null, fe, $"英文定稿：{key}");
                Eq(Tables["zh"].TryGetValue(key, out var vz) ? vz : null, fz, $"簡中定稿：{key}");
                Eq(Tables["zh-Hant"].TryGetValue(key, out var vh) ? vh : null, fh, $"繁中定稿：{key}");
            }
            Check(finals.All(f => f.En.All(c => c < 128)), "2.8.0 的英文字串只用 ASCII（正式版英文字型缺符號）");
            // 提示（英文）：差一點的、值錢的
            var r = ExchangeSim.Run(new[] { I("ammo_a", "Ammo"), I("paper", "Paper"), I("crowbar", "Crowbar", value: 40) }, new[] { Bullet() });
            Eq(string.Join("|", PreviewText.Tooltip(enS, new PreviewInput { JanitorialOn = true, Result = r }).Skip(3).Select(l => l.Text)),
                "Ammo from incomplete trades will be cleared|Valuables will be cleared: Crowbar", "提示（英文）：差一點的、值錢的");
            r = ExchangeSim.Run(new[] { I("ammo_a", value: 20), I("toxic", hazard: true) }, new List<SimBarter>());
            Eq(PreviewText.Tooltip(enS, new PreviewInput { Distrusted = true, Rep = -97, Threshold = -40, JanitorialOn = true, Result = r }).Last().Text,
                "Valuables will be cleared: ammo_a", "提示（英文）：被禁用時值錢的");

            // 零寬空白：只在手寫繁中、名稱的頭尾是漢字而且緊貼漢字的那一側
            Check(hant.MarkNameEdges && !hans.MarkNameEdges && !enS.MarkNameEdges, "只有 zh-Hant 標名稱的邊界");
            Eq(PreviewText.Fill(hant, hant.SurplusLine, "撬棍"), $"多放的{Z}撬棍{Z}會被清掉（每晚只換一次）", "零寬空白：名稱前後都是漢字");
            Eq(PreviewText.Fill(hant, hant.SurplusLine, "撬棍\u00A0×2"), $"多放的{Z}撬棍\u00A0×2\u00A0會被清掉（每晚只換一次）", "零寬空白：×2 結尾照舊補空白（不斷行）、後面不加零寬空白");
            Eq(PreviewText.Report(hant, new[] { new NightDeal { Outputs = { "撬棍" } } }, "黑市聲望"), "地下交易所在垃圾桶裡留下了：撬棍。", "零寬空白：冒號與句號旁不加");
            Eq(PreviewText.Report(hant, new[] { new NightDeal { BarterId = ExchangeSim.DreamDustBarterId, Taken = { "撬棍" }, NoOutput = true } }, "黑市聲望"),
                $"地下交易所收走了{Z}撬棍，但純度不夠，什麼也沒留下。", "零寬空白：收走了＋名稱");
            Eq(PreviewText.Report(hant, new[] { new NightDeal { Destroyed = { "撬棍" } } }, "黑市聲望"), $"垃圾桶放不下，撬棍{Z}被銷毀了。", "零寬空白：名稱＋被銷毀了");
            Eq(PreviewText.Fill(hant, hant.Adjective, "全新", "濾水器"), $"全新{Z}濾水器", "零寬空白：兩個遊戲名詞緊貼在一起（全新＋濾水器）");
            Eq(PreviewText.Fill(hant, hant.ReportRepOnly, "黑市聲望 +25"), "地下交易所：黑市聲望 +25。", "零寬空白：全形冒號後不加");
            Eq(PreviewText.Fill(hant, hant.PartialCleared, "濾水器"), $"差一點的{Z}濾水器{Z}會被清掉", "零寬空白：差一點的");
            Eq(PreviewText.Fill(hant, hant.Valuables, "撬棍"), $"值錢的{Z}撬棍{Z}會被清掉", "零寬空白：值錢的");
            Eq(PreviewText.Fill(hant, hant.ReminderSurplusAlso, "撬棍"), $"多放的{Z}撬棍{Z}今晚也會被清掉（每晚只換一次）", "零寬空白：提醒的也會");
            Eq(PreviewText.Fill(true, true, "{0}會", "撬棍"), $"撬棍{Z}會", "零寬空白：格式開頭不加");
            Eq(PreviewText.Fill(true, true, "會{0}", "撬棍"), $"會{Z}撬棍", "零寬空白：格式結尾不加");
            Eq(PreviewText.Fill(true, true, "的{0}會", "「泥炭」合成肉"), $"的「泥炭」合成肉{Z}會", "零寬空白：名稱開頭是標點不加");
            Eq(PreviewText.Fill(true, true, "の{0}", "撬棍"), "の撬棍", "零寬空白：假名不是漢字");
            Eq(PreviewText.Fill(true, true, "的{0}會", "10毫米彈藥"), $"的10毫米彈藥{Z}會", "零寬空白：數字開頭不加");
            var ext = char.ConvertFromUtf32(0x20000);
            Eq(PreviewText.Fill(true, true, "的{0}", ext), $"的{Z}{ext}", "零寬空白：擴充 B 的字（代理字元）也算漢字");
            Eq(PreviewText.Fill(true, true, "{0}{1}", "", "撬棍"), "撬棍", "零寬空白：空的名稱跳過");
            // 格式有 {{ 或 {0:N0} 這種寫法時照 string.Format（不補空白、不加零寬空白）；佔位符比參數多時和 string.Format 一樣丟例外
            // （2.2.0 審查時提的：退回的路徑沒測，之後改切割的迴圈才擋得住）
            Eq(PreviewText.Fill(true, true, "的{{x}}{0}會", "撬棍"), "的{x}撬棍會", "Fill：{{ 照 string.Format、不加零寬空白");
            Eq(PreviewText.Fill(true, true, "{0:N0}件", "5"), "5件", "Fill：{0:N0} 照 string.Format");
            bool fillThrew = false;
            try { PreviewText.Fill(false, false, "{1}", "a"); }
            catch (FormatException) { fillThrew = true; }
            Check(fillThrew, "Fill：佔位符比參數多時丟 FormatException");
            // 簡中與英文的同樣句子不加
            Eq(PreviewText.Fill(hans, hans.SurplusLine, "撬棍"), "多放的撬棍会被清掉（每晚只换一次）", "簡中：不加零寬空白");
            Eq(PreviewText.Fill(hans, hans.Adjective, "全新", "滤水器"), "全新滤水器", "簡中：全新＋濾水器不加");
            Eq(PreviewText.Fill(enS, enS.Adjective, "New", "Water Filter"), "New Water Filter", "英文：形容詞＋名稱");
            var hansReport = PreviewText.Report(hans, new[] { new NightDeal { BarterId = ExchangeSim.DreamDustBarterId, Taken = { "撬棍" }, NoOutput = true, Destroyed = { "撬棍" } } }, "黑市声望");
            Check(!hansReport.Contains(Z), $"簡中的報告不含零寬空白：{hansReport}");
            Eq(hansReport, "地下交易所收走了撬棍，但纯度不够，什么也没留下。垃圾桶放不下，撬棍被销毁了。", "簡中的報告");
            var enText = string.Join("|", PreviewText.Reminder(enS, new[] { "Crowbar" }, new[] { "Crowbar" }),
                PreviewText.Report(enS, new[] { new NightDeal { BarterId = ExchangeSim.DreamDustBarterId, Taken = { "Crowbar" }, NoOutput = true } }, "x"));
            Check(!enText.Contains(Z), $"英文的提醒與報告不含零寬空白：{enText}");

            // 同一行的兩句（fmt.sentences）：英文中間一個空白、中文直接接
            Eq(PreviewText.Report(enS, new[] { new NightDeal { BarterId = "x", Outputs = { "Peat" }, Destroyed = { "Rock" } } }, "Blackmarket Reputation"),
                "The Underground Exchange left in the trash can: Peat. The trash can was full. Destroyed: Rock.", "報告（英文）：兩句中間一個空白");
            Eq(PreviewText.Report(enS, new[]
                {
                    new NightDeal { BarterId = "x", Outputs = { "Peat" } },
                    new NightDeal { BarterId = "bm_rep_barter", Taken = { "Token" }, NoOutput = true, Destroyed = { "Rock" } },
                }, "Blackmarket Reputation"),
                "The Underground Exchange left in the trash can: Peat. The Underground Exchange took Token and left nothing. The trash can was full. Destroyed: Rock.",
                "報告（英文）：三句兩兩接");
            Eq(PreviewText.Report(hant, new[] { new NightDeal { BarterId = "x", Outputs = { "甲" }, Destroyed = { "乙" } } }, "黑市聲望"),
                $"地下交易所在垃圾桶裡留下了：甲。垃圾桶放不下，乙{Z}被銷毀了。", "報告（繁中）：兩句直接接");
        }

        /// <summary>
        /// Loc 的挑法（LocPick，照簡易待辦）：最長字串模式在西文裡挑最寬的（多行比各行寬度的總和、同寬照 en、de、fr、es、ru、pl 取前面的、
        /// 不在西文清單的不看、全沒有回傳 null）；中文時要三個條件都成立才用 zh-Hant；單複數的字形（CLDR 的整數規則）；
        /// Format 照遊戲的 GetLocalized。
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

            // 單複數的字形
            void Cat(string lang, int n, string want) => Eq(LocPick.PluralCategory(lang, n), want, $"{lang ?? "null"} 的 {n}");
            Cat("en", 0, "other");
            Cat("en", 1, "one");
            Cat("en", 2, "other");
            Cat("de", 1, "one");
            Cat("de", 2, "other");
            Cat("es", 1, "one");
            Cat("es", 0, "other");
            Cat("fr", 0, "one");
            Cat("fr", 1, "one");
            Cat("fr", 2, "other");
            Cat("ru", 1, "one");
            Cat("ru", 2, "few");
            Cat("ru", 4, "few");
            Cat("ru", 5, "many");
            Cat("ru", 11, "many");
            Cat("ru", 12, "many");
            Cat("ru", 14, "many");
            Cat("ru", 21, "one");
            Cat("ru", 22, "few");
            Cat("ru", 25, "many");
            Cat("ru", 101, "one");
            Cat("ru", 111, "many");
            Cat("ru", 112, "many");
            Cat("pl", 1, "one");
            Cat("pl", 2, "few");
            Cat("pl", 4, "few");
            Cat("pl", 5, "many");
            Cat("pl", 12, "many");
            Cat("pl", 21, "many");
            Cat("pl", 22, "few");
            Cat("pl", 25, "many");
            Cat("pl", 112, "many");
            Cat("ja", 1, "other");
            Cat("zh", 1, "other");
            Cat("zh-Hant", 1, "other");
            Cat(null, 1, "other");
            Cat("", 1, "other");
            Eq(LocPick.PluralKey("tip.others_cleared", "few"), "tip.others_cleared.few", "單複數組的 key");
            Eq(LocPick.PluralKey("tip.all_cleared", LocPick.PluralCategory("en", 1)), "tip.all_cleared.one", "英文 1 件查 tip.all_cleared.one");

            Eq(LocPick.Format("{0} of {1}", new object[] { 1, 3 }), "1 of 3", "有參數就代入");
            Eq(LocPick.Format("Keep {braces}", new object[0]), "Keep {braces}", "沒有參數不格式化（大括號原樣）");
            Eq(LocPick.Format("Keep {braces}", null), "Keep {braces}", "參數是 null 也不格式化");
            Eq(LocPick.Format("Bad {0", new object[] { 1 }), "Bad {0", "格式寫壞了回傳原字串");
            Eq(LocPick.Format(null, new object[] { 1 }), null, "沒有文字回傳 null");
        }

        /// <summary>垃圾桶標示：狀態優先順序、可交易的定義、設定值、文字、位置換算。</summary>
        static void Indicator()
        {
            Eq(IndicatorLogic.Decide(false, true, true, true, true), IndicatorState.Hidden, "交易所沒解鎖：不顯示");
            Eq(IndicatorLogic.Decide(true, true, true, false, false), IndicatorState.Pickup, "待收貨優先於禁止交易");
            Eq(IndicatorLogic.Decide(true, false, true, true, false), IndicatorState.Pickup, "待收貨優先於可交易");
            Eq(IndicatorLogic.Decide(true, false, true, true, true), IndicatorState.Pickup, "待收貨優先於多放了");
            Eq(IndicatorLogic.Decide(true, true, false, false, false), IndicatorState.Banned, "禁止交易");
            Eq(IndicatorLogic.Decide(true, false, false, true, true), IndicatorState.Surplus, "多放了優先於可交易");
            Eq(IndicatorLogic.Decide(true, false, false, true, false), IndicatorState.Ready, "可交易");
            Eq(IndicatorLogic.Decide(true, false, false, false, true), IndicatorState.None, "沒有可交易就不算多放了");
            Eq(IndicatorLogic.Decide(true, false, false, false, false), IndicatorState.None, "無交易");

            var r = ExchangeSim.Run(new[] { I("dream_dust", purity: 10), I("dream_dust", purity: 10) }, new[] { DreamDust() });
            Check(!IndicatorLogic.AnyReady(r), "夢塵純度不夠：換不到東西，不算可交易");
            r = ExchangeSim.Run(new[] { I("ammo_a"), I("ammo_b") }, new[] { Bullet() });
            Check(IndicatorLogic.AnyReady(r), "彈藥×2：可交易");
            Check(!IndicatorLogic.AnySurplus(r), "彈藥×2：沒有多放");
            Check(!IndicatorLogic.AnyReady(null), "沒有結果：不算可交易");
            Check(!IndicatorLogic.AnySurplus(null), "沒有結果：不算多放");
            r = ExchangeSim.Run(new[] { I("ammo_a"), I("ammo_b"), I("ammo_c") }, new[] { Bullet() });
            Check(IndicatorLogic.AnySurplus(r), "彈藥×3：多放了");
            r = ExchangeSim.Run(new[] { I("dream_dust", purity: 10), I("dream_dust", purity: 10), I("dream_dust", purity: 10) }, new[] { DreamDust() });
            Check(!IndicatorLogic.AnySurplus(r), "夢塵純度不夠那筆的多放：不亮多放了");

            // 紙條（容量計下面）和 LED（蓋子上）可以同時開：兩塊不能重疊
            var note = IndicatorLogic.NoteTexture;
            var glow = IndicatorLogic.Glow;
            Check(glow.Y1 <= note.Y0 || note.Y1 <= glow.Y0 || glow.X1 <= note.X0 || note.X1 <= glow.X0, "紙條和 LED 不重疊");

            Eq(IndicatorLogic.Label(L("zh-Hant"), IndicatorState.Banned), "禁止交易", "繁中：禁止交易");
            Eq(IndicatorLogic.Label(L("en"), IndicatorState.Ready), "Ready", "英文：Ready（英文 2）");
            Eq(IndicatorLogic.Label(L("zh"), IndicatorState.Pickup), "待收货", "簡中：待收货");
            Eq(IndicatorLogic.Label(L("zh-Hant"), IndicatorState.Surplus), "多放了", "繁中：多放了");
            Eq(IndicatorLogic.Label(L("en"), IndicatorState.Surplus), "Too many", "英文：Too many");

            // 位置：紙張 x 18～68、y 63～84（圖 96×144，y 往下）→ 錨點（y 往上）
            var a = IndicatorLogic.Anchors(IndicatorLogic.Paper, 96, 144);
            Check(Math.Abs(a.minX - 18 / 96f) < 1e-5 && Math.Abs(a.maxX - 68 / 96f) < 1e-5, "紙張的左右錨點");
            Check(Math.Abs(a.minY - (1 - 84 / 144f)) < 1e-5 && Math.Abs(a.maxY - (1 - 63 / 144f)) < 1e-5, "紙張的上下錨點");
            // 容量計（y 52～56）在紙條上面，不能重疊
            Check(IndicatorLogic.NoteTexture.Y0 > 56, "紙條不蓋到容量計");
            // 保持比例：框比圖寬，圖置中、左右留白
            var d = IndicatorLogic.Drawn(200, 144, 96, 144, true);
            Check(Math.Abs(d.x0 - 0.26f) < 1e-3 && Math.Abs(d.x1 - 0.74f) < 1e-3 && d.y0 == 0 && d.y1 == 1, "保持比例時圖置中");
            Check(IndicatorLogic.Drawn(200, 144, 96, 144, false) == (0f, 0f, 1f, 1f), "沒保持比例時撐滿");
            // Unity 的 PreserveSpriteAspectRatio 依 pivot 分配空出來的部分：pivot 在左下時圖貼左下
            d = IndicatorLogic.Drawn(200, 144, 96, 144, true, 0f, 0f);
            Check(Math.Abs(d.x0) < 1e-5 && Math.Abs(d.x1 - 0.48f) < 1e-3, "保持比例、pivot 在左：圖貼左邊");
            d = IndicatorLogic.Drawn(96, 288, 96, 144, true, 0.5f, 1f);
            Check(Math.Abs(d.y0 - 0.5f) < 1e-5 && Math.Abs(d.y1 - 1f) < 1e-5 && d.x0 == 0 && d.x1 == 1, "保持比例、框比圖高、pivot 在上：圖貼上面");
        }

        /// <summary>
        /// 垃圾桶紙條的三種位置：舊設定（開關）怎麼轉、Front 和 2.3.0 一模一樣、Counter＝Front 往上 71、
        /// Lid 每列的位置與斜度表（和示意圖 trash_note_place.py 的 slanted_note 一格一格比）、不蓋到燈；設定說明 9 種語言都列了四個選項。
        /// </summary>
        static void NotePlaces()
        {
            // 下拉選單的值（名稱與順序）：存進玩家的設定檔，定了不能改
            Eq(string.Join(",", Enum.GetNames(typeof(NotePlace))), "Off,Front,Lid,Counter", "紙條位置的選項與順序");

            // 舊設定（2.3.0 以前是開關，存 true／false）
            Eq(IndicatorLogic.OldNoteValue("false"), (NotePlace?)NotePlace.Off, "舊值 false → Off");
            Eq(IndicatorLogic.OldNoteValue(" False "), (NotePlace?)NotePlace.Off, "舊值 False（前後空白、大寫）→ Off");
            Eq(IndicatorLogic.OldNoteValue("true"), (NotePlace?)NotePlace.Front, "舊值 true → Front");
            Eq(IndicatorLogic.OldNoteValue("TRUE"), (NotePlace?)NotePlace.Front, "舊值 TRUE → Front");
            Eq(IndicatorLogic.OldNoteValue("Lid"), (NotePlace?)null, "新值 Lid：不轉");
            Eq(IndicatorLogic.OldNoteValue(""), (NotePlace?)null, "空的：不轉");
            Eq(IndicatorLogic.OldNoteValue(null), (NotePlace?)null, "null：不轉");

            // Front：版面照舊，每一格和 2.3.0 的 TrashIndicator.PaperSprite 的規則一樣
            var front = IndicatorLogic.Layout(NotePlace.Front);
            Eq(front.Texture.ToString(), "(18,61,69,85)", "Front 的貼圖範圍");
            Eq(front.Text.ToString(), "(20,63,66,84)", "Front 的字框");
            Eq(front.Slant, 0f, "Front 的字不斜");
            Eq(IndicatorLogic.Paper.ToString(), "(18,63,68,84)", "Front 的紙張");
            Eq(IndicatorLogic.Tape.ToString(), "(37,61,48,65)", "Front 的膠帶");
            Eq(IndicatorLogic.Layout(NotePlace.Off).Place, NotePlace.Front, "Off 的版面給 Front 的（呼叫端不建紙條）");
            int frontDiff = 0, frontCount = 0;
            for (int gy = front.Texture.Y0; gy < front.Texture.Y1; gy++)
                for (int gx = front.Texture.X0; gx < front.Texture.X1; gx++)
                {
                    frontCount++;
                    var (oldKind, oldTape) = OldFrontPixel(gx, gy);
                    var k = IndicatorLogic.NotePixelAt(NotePlace.Front, gx, gy, out bool tape);
                    if (k != oldKind || tape != oldTape) frontDiff++;
                }
            Check(frontCount == 51 * 24 && frontDiff == 0, $"Front 的每一格和 2.3.0 一樣（{frontCount} 格，不一樣的 {frontDiff} 格）");

            // Counter：Front 整塊往上 71，像素一樣、只是位置不同
            var counter = IndicatorLogic.Layout(NotePlace.Counter);
            Eq(counter.Texture.ToString(), "(18,-10,69,14)", "Counter 的貼圖範圍");
            Eq(counter.Text.ToString(), "(20,-8,66,13)", "Counter 的字框");
            Eq(counter.Slant, 0f, "Counter 的字不斜");
            Eq(IndicatorLogic.Paper.MoveY(IndicatorLogic.CounterDy).ToString(), "(18,-8,68,13)", "Counter 的紙張");
            Eq(IndicatorLogic.Tape.MoveY(IndicatorLogic.CounterDy).ToString(), "(37,-10,48,-6)", "Counter 的膠帶");
            int counterDiff = 0;
            for (int gy = counter.Texture.Y0 - 2; gy < counter.Texture.Y1 + 2; gy++)
                for (int gx = counter.Texture.X0 - 2; gx < counter.Texture.X1 + 2; gx++)
                {
                    var k = IndicatorLogic.NotePixelAt(NotePlace.Counter, gx, gy, out bool tape);
                    var f = IndicatorLogic.NotePixelAt(NotePlace.Front, gx, gy + 71, out bool fTape);
                    if (k != f || tape != fTape) counterDiff++;
                }
            Check(counterDiff == 0, $"Counter 的每一格＝Front 往上 71（不一樣的 {counterDiff} 格）");
            var glow = IndicatorLogic.Glow;
            var ct = counter.Texture;
            Check(glow.Y1 <= ct.Y0 || ct.Y1 <= glow.Y0 || glow.X1 <= ct.X0 || ct.X1 <= glow.X0, "Counter 的紙條和 LED 不重疊");
            // 在垃圾桶圖上方：錨點大於 1 是預期的
            var ca = IndicatorLogic.Anchors(counter.Texture, 96, 144);
            Check(Math.Abs(ca.maxY - (1 + 10 / 144f)) < 1e-5 && Math.Abs(ca.minY - (1 - 14 / 144f)) < 1e-5, $"Counter 的上下錨點（上緣超出圖 10 像素）：{ca.minY}～{ca.maxY}");

            // Lid：斜度表＝round(0.3×k)、銀行家捨入（和示意圖的 Python round 一樣）
            Eq(IndicatorLogic.LidRise.Length, IndicatorLogic.LidH, "Lid 的斜度表有 20 列");
            for (int k = 0; k < IndicatorLogic.LidRise.Length; k++)
                Eq(IndicatorLogic.LidRise[k], (int)Math.Round(0.3 * k), $"Lid 的斜度表第 {k} 列＝Math.Round(0.3×{k})");
            Eq(string.Join(",", IndicatorLogic.LidRise), "0,0,1,1,1,2,2,2,2,3,3,3,4,4,4,4,5,5,5,6", "Lid 的斜度表");
            Eq(IndicatorLogic.LidShift(0), 6, "Lid 最上一列右移 6");
            Eq(IndicatorLogic.LidShift(1), 5, "Lid 第二列右移 5");
            Eq(IndicatorLogic.LidShift(19), 0, "Lid 最下一列不移");
            var lid = IndicatorLogic.Layout(NotePlace.Lid);
            Eq(lid.Texture.ToString(), "(25,10,74,33)", "Lid 的貼圖範圍");
            Eq(lid.Text.ToString(), "(27,12,65,32)", "Lid 的字框");
            Eq(lid.Slant, 0.3f, "Lid 的字斜 0.3");
            for (int r = 0; r < IndicatorLogic.LidH; r++)
            {
                int y = 12 + r, x0 = 25 + IndicatorLogic.LidShift(r), want = r == 19 ? 1 : 0;
                bool ok = IndicatorLogic.NotePixelAt(NotePlace.Lid, x0 - 1, y, out _) != NotePixel.Paper
                       && IndicatorLogic.NotePixelAt(NotePlace.Lid, x0 + 42, y, out _) != NotePixel.Paper
                       && Enumerable.Range(x0, 42).All(x => IndicatorLogic.NotePixelAt(NotePlace.Lid, x, y, out _) == (r == 19 ? NotePixel.Edge : NotePixel.Paper));
                Check(ok, $"Lid 第 {r} 列（y {y}）的紙張在 x {x0}～{x0 + 41}{(want == 1 ? "、底邊色" : "")}");
                Eq(IndicatorLogic.NotePixelAt(NotePlace.Lid, x0 + 42, y + 1, out _), NotePixel.Shadow, $"Lid 第 {r} 列的右側影子在 ({x0 + 42},{y + 1})");
            }
            Check(Enumerable.Range(26, 42).All(x => IndicatorLogic.NotePixelAt(NotePlace.Lid, x, 32, out _) == NotePixel.Shadow)
                  && IndicatorLogic.NotePixelAt(NotePlace.Lid, 25, 32, out _) == NotePixel.Clear
                  && IndicatorLogic.NotePixelAt(NotePlace.Lid, 68, 32, out _) == NotePixel.Clear, "Lid 的底下影子在 y 32、x 26～67");
            foreach (var (ty, tx0) in new[] { (10, 47), (11, 47), (12, 47), (13, 46) })
            {
                bool ok = true;
                for (int x = 20; x < 80; x++)
                {
                    IndicatorLogic.NotePixelAt(NotePlace.Lid, x, ty, out bool tape);
                    if (tape != (x >= tx0 && x < tx0 + 11)) ok = false;
                }
                Check(ok, $"Lid 的膠帶在 y {ty}、x {tx0}～{tx0 + 10}");
            }
            Check(Enumerable.Range(20, 60).All(x => { IndicatorLogic.NotePixelAt(NotePlace.Lid, x, 9, out bool a); IndicatorLogic.NotePixelAt(NotePlace.Lid, x, 14, out bool b); return !a && !b; }),
                "Lid 的膠帶只在 y 10～13");
            // 有東西的格子剛好填滿貼圖範圍；燈（Led）上面什麼都沒有
            int bx0 = int.MaxValue, by0 = int.MaxValue, bx1 = int.MinValue, by1 = int.MinValue;
            for (int gy = 0; gy < 60; gy++)
                for (int gx = 0; gx < 96; gx++)
                {
                    var k = IndicatorLogic.NotePixelAt(NotePlace.Lid, gx, gy, out bool tape);
                    if (k == NotePixel.Clear && !tape) continue;
                    bx0 = Math.Min(bx0, gx); by0 = Math.Min(by0, gy); bx1 = Math.Max(bx1, gx + 1); by1 = Math.Max(by1, gy + 1);
                }
            Eq($"({bx0},{by0},{bx1},{by1})", lid.Texture.ToString(), "Lid 畫到的範圍＝貼圖範圍");
            var led = IndicatorLogic.Led;
            bool ledClear = true;
            for (int gy = led.Y0; gy < led.Y1; gy++)
                for (int gx = led.X0; gx < led.X1; gx++)
                    if (IndicatorLogic.NotePixelAt(NotePlace.Lid, gx, gy, out bool tape) != NotePixel.Clear || tape) ledClear = false;
            Check(ledClear && (led.Y0 >= lid.Texture.Y1 || led.Y1 <= lid.Texture.Y0 || led.X1 <= lid.Texture.X0 || led.X0 >= lid.Texture.X1),
                "Lid 的紙條與影子不蓋到蓋子上的燈");
            // 和示意圖的 slanted_note(img, 25, 12, 42, 20) 一格一格比（膠帶的顏色照 TrashIndicator 疊色，這裡只比位置）
            int mockDiff = 0;
            var mock = MockLidPixels();
            for (int gy = 0; gy < 60; gy++)
                for (int gx = 0; gx < 96; gx++)
                {
                    var k = IndicatorLogic.NotePixelAt(NotePlace.Lid, gx, gy, out bool tape);
                    mock.TryGetValue((gx, gy), out var m);
                    bool mTape = m.tape;
                    if (tape != mTape || (!tape && k != m.kind)) mockDiff++;
                }
            Check(mockDiff == 0, $"Lid 的每一格和示意圖一樣（不一樣的 {mockDiff} 格）");
            // 字斜過去以後還在紙上：下緣不移、上緣右移 0.3×20＝6
            var lt = lid.Text;
            float top = lt.Height * lid.Slant;
            Check(lt.X0 >= 25 + IndicatorLogic.LidShift(19) && lt.X1 <= 25 + IndicatorLogic.LidShift(19) + 42
                  && lt.X0 + top >= 25 + IndicatorLogic.LidShift(0) && lt.X1 + top <= 25 + IndicatorLogic.LidShift(0) + 42,
                "Lid 的字斜過去以後，上緣、下緣都在紙張裡");

            // 剪切係數：一個像素在兩個方向一樣長時就是 0.3；被拉扁時照比例換
            var text = lid.Text; // 38×20
            Check(Math.Abs(IndicatorLogic.ShearFactor(0.3f, 38f, 20f, text) - 0.3f) < 1e-6, "剪切係數：像素是正方形時＝0.3");
            Check(Math.Abs(IndicatorLogic.ShearFactor(0.3f, 76f, 20f, text) - 0.6f) < 1e-6, "剪切係數：寬拉成兩倍時＝0.6");
            Eq(IndicatorLogic.ShearFactor(0f, 38f, 20f, text), 0f, "剪切係數：不斜時是 0");
            Eq(IndicatorLogic.ShearFactor(0.3f, 0f, 20f, text), 0f, "剪切係數：框是空的時是 0");

            // 設定說明：每種語言都列了四個選項（下拉選單的值不翻譯），一個選項一行、行數和英文一樣
            if (Tables.TryGetValue("en", out var en) && en.TryGetValue("cfg.note_tip", out var enTip))
            {
                int lines = enTip.Split('\n').Length;
                Eq(lines, 6, "英文的紙條說明 6 行");
                foreach (var (lang, tb) in Tables)
                {
                    if (!tb.TryGetValue("cfg.note_tip", out var tip)) { Check(false, $"{lang} 沒有 cfg.note_tip"); continue; }
                    var ls = tip.Split('\n');
                    Eq(ls.Length, lines, $"{lang} 的紙條說明行數和英文一樣");
                    string[] opts = { "Off", "Front", "Lid", "Counter" };
                    for (int i = 0; i < opts.Length; i++)
                        Check(ls.Length > i + 1 && ls[i + 1].StartsWith(opts[i], StringComparison.Ordinal), $"{lang} 的紙條說明第 {i + 2} 行是 {opts[i]}：{(ls.Length > i + 1 ? ls[i + 1] : "")}");
                    Check(opts.All(o => tip.Contains(o)), $"{lang} 的紙條說明有 Off、Front、Lid、Counter");
                }
            }
            else Check(false, "en.csv 有 cfg.note_tip");
        }

        /// <summary>2.3.0 的 TrashIndicator.PaperSprite 怎麼決定每一格（照抄，Front 的回歸測試用）。</summary>
        static (NotePixel kind, bool tape) OldFrontPixel(int gx, int gy)
        {
            var p = new PixelRect(18, 63, 68, 84);
            var tape = new PixelRect(37, 61, 48, 65);
            bool inPaper = gx >= p.X0 && gx < p.X1 && gy >= p.Y0 && gy < p.Y1;
            bool inShadow = gx >= p.X0 + 1 && gx <= p.X1 && gy >= p.Y0 + 1 && gy <= p.Y1;
            bool inTape = gx >= tape.X0 && gx < tape.X1 && gy >= tape.Y0 && gy < tape.Y1;
            var c = NotePixel.Clear;
            if (inShadow) c = NotePixel.Shadow;
            if (inPaper) c = gy == p.Y1 - 1 ? NotePixel.Edge : NotePixel.Paper;
            return (c, inTape);
        }

        /// <summary>
        /// 斜貼紙條示意圖的 slanted_note(img, 25, 12, 42, 20) 照它的畫法（一列一列畫、後畫的蓋掉先畫的）換成垃圾桶圖的格子：
        /// row －2～20，每列右移 round(0.3×(19－row))（row 夾在 0～19）；row 20 是底下影子，0～19 先畫右側影子（下一列）再畫紙，row＜2 畫膠帶。
        /// </summary>
        static Dictionary<(int x, int y), (NotePixel kind, bool tape)> MockLidPixels()
        {
            const int x0 = 25, y0 = 12, w = 42, h = 20;
            var g = new Dictionary<(int, int), (NotePixel, bool)>();
            int Shift(int row) => (int)Math.Round(0.3 * (h - 1 - row), MidpointRounding.ToEven);
            for (int row = -2; row <= h; row++)
            {
                int s = Shift(Math.Min(Math.Max(row, 0), h - 1));
                int y = y0 + row;
                if (row == h)
                {
                    for (int x = s + 1; x <= s + w; x++) g[(x0 + x, y)] = (NotePixel.Shadow, false);
                    continue;
                }
                if (row >= 0)
                {
                    g[(x0 + s + w, y + 1)] = (NotePixel.Shadow, false);
                    for (int x = s; x < s + w; x++) g[(x0 + x, y)] = (row == h - 1 ? NotePixel.Edge : NotePixel.Paper, false);
                }
                int tx = s + (w - 11) / 2 + 1;
                if (row < 2)
                    for (int x = tx; x < tx + 11; x++) g[(x0 + x, y)] = (NotePixel.Clear, true);
            }
            return g;
        }

        /// <summary>
        /// 夢塵的純度提示：常駐兩瓶看每瓶截整數後的合計（120 以上掉落較好），
        /// 促銷四瓶看不截整數的平均（門檻 30、45、60、80、90、99，&gt;=）。只寫門檻、不列每一級給什麼。
        /// </summary>
        static void Purity()
        {
            var s = L("zh-Hant");
            var en = L("en");
            var hans = L("zh");

            // 下一級的門檻：判斷用原始的 double
            var cases = new (double avg, int? next)[]
            {
                (0, 30), (29.99, 30), (30, 45), (44.999, 45), (45, 60), (59.75, 60), (60, 80), (79.99, 80),
                (80, 90), (89.9, 90), (90, 99), (98.999, 99), (99, null), (100, null),
            };
            foreach (var (avg, next) in cases)
                Eq(ExchangeSim.NextImprovedTier(avg), next, $"加強版夢塵：平均 {avg} 的下一級");

            // 加強版：模擬算出平均（不截整數）
            SimResult Improved(params double[] p) =>
                ExchangeSim.Run(p.Select(x => I("dream_dust", "一小瓶「夢塵」", purity: x)).ToList(), new[] { ImprovedDreamDust() });
            var r = Improved(70.5, 70.5, 70.5, 70.4);
            Check(Math.Abs(r.Accepted[0].PurityAverage - 70.475) < 1e-9, $"加強版夢塵：平均不截整數（實際 {r.Accepted[0].PurityAverage}）");
            Eq(r.Accepted[0].PuritySum, 0, "加強版夢塵：不算合計");
            // 每瓶 29.9：截整數的話平均 29，不截是 29.9，都還不到 30
            Eq(PreviewText.PurityNote(s, Improved(29.9, 29.9, 29.9, 29.9).Accepted[0]), "（平均純度\u00A029，30\u00A0以上更好）", "加強版：不到 30");
            // 平均剛好 30（29.5 與 30.5 混著；截整數再平均的話只有 29.5）：已經是第二級
            Eq(PreviewText.PurityNote(s, Improved(29.5, 30.5, 29.5, 30.5).Accepted[0]), "（平均純度\u00A030，45\u00A0以上更好）", "加強版：剛好 30");
            Eq(PreviewText.PurityNote(s, Improved(72, 72, 72, 72).Accepted[0]), "（平均純度\u00A072，80\u00A0以上更好）", "加強版：72");
            // 79.75 捨去成 79：不會顯示成「80，80 以上更好」
            Eq(PreviewText.PurityNote(s, Improved(79.75, 79.75, 79.75, 79.75).Accepted[0]), "（平均純度\u00A079，80\u00A0以上更好）", "加強版：79.75 捨去小數");
            Eq(PreviewText.PurityNote(s, Improved(80, 80, 80, 80).Accepted[0]), "（平均純度\u00A080，90\u00A0以上更好）", "加強版：剛好 80");
            Eq(PreviewText.PurityNote(s, Improved(89.9, 90, 90, 90).Accepted[0]), "（平均純度\u00A089，90\u00A0以上更好）", "加強版：差一點到 90");
            Eq(PreviewText.PurityNote(s, Improved(90, 90, 90, 90).Accepted[0]), "（平均純度\u00A090，99\u00A0以上更好）", "加強版：剛好 90");
            Eq(PreviewText.PurityNote(s, Improved(98.9, 99, 99, 99).Accepted[0]), "（平均純度\u00A098，99\u00A0以上更好）", "加強版：差一點到 99");
            Eq(PreviewText.PurityNote(s, Improved(99, 99, 99, 99).Accepted[0]), "（平均純度\u00A099，最高級）", "加強版：剛好 99 是最高級");
            Eq(PreviewText.PurityNote(s, Improved(100, 100, 98, 100).Accepted[0]), "（平均純度\u00A099，最高級）", "加強版：平均 99.5");
            Eq(PreviewText.PurityNote(en, Improved(72, 72, 72, 72).Accepted[0]), " (average purity 72, 80+ is better)", "加強版：英文");
            Eq(PreviewText.PurityNote(en, Improved(99, 99, 99, 99).Accepted[0]), " (average purity 99, top tier)", "加強版：英文最高級");
            Eq(PreviewText.PurityNote(hans, Improved(72, 72, 72, 72).Accepted[0]), "（平均纯度\u00A072，80\u00A0以上更好）", "加強版：簡中");

            // 常駐兩瓶：每瓶截整數再加總；不到 60 另有警告（不加純度提示）
            SimResult Regular(params double[] p) =>
                ExchangeSim.Run(p.Select(x => I("dream_dust", "一小瓶「夢塵」", purity: x)).ToList(), new[] { DreamDust() });
            Eq(PreviewText.PurityNote(s, Regular(29.9, 30.9).Accepted[0]), "", "常駐：合計 59 收走不給，不加純度提示");
            Eq(PreviewText.PurityNote(s, Regular(30, 30).Accepted[0]), "（純度合計\u00A060，120\u00A0以上更好）", "常駐：剛好 60");
            Eq(PreviewText.PurityNote(s, Regular(42.7, 42.9).Accepted[0]), "（純度合計\u00A084，120\u00A0以上更好）", "常駐：每瓶截整數");
            Eq(PreviewText.PurityNote(s, Regular(59.9, 60.9).Accepted[0]), "（純度合計\u00A0119，120\u00A0以上更好）", "常駐：119（59.9＋60.9 截成 59＋60）");
            Eq(PreviewText.PurityNote(s, Regular(60, 60).Accepted[0]), "（純度合計\u00A0120，最高級）", "常駐：剛好 120 是最高級");
            Eq(PreviewText.PurityNote(s, Regular(65, 65).Accepted[0]), "（純度合計\u00A0130，最高級）", "常駐：130");
            Eq(PreviewText.PurityNote(en, Regular(42, 43).Accepted[0]), " (total purity 85, 120+ is better)", "常駐：英文");
            Eq(PreviewText.PurityNote(hans, Regular(65, 65).Accepted[0]), "（纯度合计\u00A0130，最高级）", "常駐：簡中最高級");

            // 其他交換不加
            r = ExchangeSim.Run(new[] { I("ammo_a"), I("ammo_b") }, new[] { Bullet() });
            Eq(PreviewText.PurityNote(s, r.Accepted[0]), "", "其他交換不加純度提示");

            // 整行：接在產出後面；差一點那行不加
            r = ExchangeSim.Run(Enumerable.Range(0, 5).Select(_ => I("dream_dust", "一小瓶「夢塵」", purity: 72)).ToList(), new[] { DreamDust(), ImprovedDreamDust() });
            var lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = r });
            Eq(string.Join("|", lines.Select(l => l.Text)),
                $"地下交易所・今晚|一小瓶「夢塵」\u00A0×4\u00A0→\u00A0隨機醫療用品（平均純度\u00A072，80\u00A0以上更好）|dream_dust\u00A01/2（還差\u00A01\u00A0個\u00A0→\u00A0隨機合法商品）|差一點的{Z}一小瓶「夢塵」會被清掉",
                "提示：加強版夢塵的整行，差一點的常駐不加");
            lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = Regular(42.7, 42.9) });
            Eq(lines[1].Text, "一小瓶「夢塵」\u00A0×2\u00A0→\u00A0隨機合法商品（純度合計\u00A084，120\u00A0以上更好）", "提示：常駐夢塵的整行");
            Eq(lines[1].Tone, Tone.Good, "提示：常駐夢塵會成交是綠色");
            lines = PreviewText.Tooltip(en, new PreviewInput { JanitorialOn = true, Result = Improved(99, 99, 99, 99) });
            Eq(lines[1].Text, "一小瓶「夢塵」\u00A0x4 for 隨機醫療用品 (average purity 99, top tier)", "提示：英文的整行（名稱與產出是測試用的）");
        }

        // ── 走私者暗格（改進）防呆──

        const string SecBox = "治安部物資箱";
        const string MedBox = "醫療艙物資箱";

        /// <summary>模組那筆（測試用）：模組 ×3。</summary>
        /// <summary>測試用的模組交換（3 個換 1 個）：只拿來測防呆的規則，條件數不必和遊戲一樣（遊戲的 module_barter 是兩個換一個）。</summary>
        static SimBarter ModuleBarter() => B("module_barter", 1, "測試產出", Repeat(() => ByTag("module", "模組"), 3));

        /// <summary>走私者暗格（改進）（Kept：兩版的 IsKeptInTrash 都算暗格本身）。</summary>
        static SimItem Bay(SimItem parent = null) => I(ExchangeSim.SmugglerBayModId, "走私者暗格（改進）", kept: true, parent: parent);

        /// <summary>上鎖的箱子或機器（kept：照情境給；暗格裡直接放的兩版都算 Kept）。</summary>
        static SimItem Box(string id, string name, SimItem parent, bool kept, bool locked = true, bool machine = false)
        {
            var x = I(id, name, kept: kept, parent: parent);
            x.Locked = locked;
            x.Machine = machine;
            return x;
        }

        /// <summary>n 件東西裝在 parent 裡；kept 照情境給（Rev16：暗格裡任何一層都 Kept；Rev13：只有直接放在暗格裡的）。</summary>
        static List<SimItem> Kept(SimItem parent, string id, string name, int n, bool kept) =>
            Enumerable.Range(0, n).Select(_ => I(id, name, kept: kept, parent: parent)).ToList();

        /// <summary>BayTaken 的分組換成「容器名稱：東西名稱,…」（比對用）。</summary>
        static string BaySig(IEnumerable<SimBayGroup> groups) =>
            string.Join(" | ", groups.Select(g => g.Container.Name + "：" + Names(g.Items)));

        /// <summary>BayTaken 的分組換成 PreviewText.BayWarning 的輸入（和 EndOfDayReminder.Collect 一樣）。</summary>
        static List<(string Container, IEnumerable<string> Items)> BayNames(IEnumerable<SimBayGroup> groups) =>
            groups.Select(g => (g.Container.Name, (IEnumerable<string>)g.Items.Select(x => x.Name).ToList())).ToList();

        /// <summary>
        /// 今晚會被清掉的值錢東西與差一點的（2.8.0，ExchangeSim.Valuables、PartialCleared，PreviewText.ValuableList、
        /// Tooltip、Reminder、ValuablesReminder）：門檻的邊界、容器加總、上鎖的箱子、走私者暗格（改進）、已經列在別行的不重複、
        /// 一疊鑰匙卡、清單的寫法（3 種、件數、排序）、提示與結束一天的行序。
        /// </summary>
        static void ValuablesTest()
        {
            var hant = L("zh-Hant");
            var en = L("en");
            SimResult Clear(params SimItem[] items) => ExchangeSim.Run(items, new List<SimBarter>());
            string Picked(SimResult r, long min, ICollection<SimItem> listed = null) =>
                string.Join(",", ExchangeSim.Valuables(r, min, listed).Select(v => $"{v.Item.Name}={v.Value}"));

            // 1. 門檻的邊界：15 不列、16 列；0 全部都算（價格 0 的報紙也是）；負數當 0
            var r = Clear(I("toothpaste", "牙膏", value: 15), I("milk", "代乳", value: 16), I("newspaper", "報紙"));
            Eq(Picked(r, 16), "代乳=16", "值錢：15 不列、16 列");
            Eq(Picked(r, 0), "牙膏=15,代乳=16,報紙=0", "值錢：門檻 0 全部都算");
            Eq(Picked(r, -5), "牙膏=15,代乳=16,報紙=0", "值錢：門檻是負的當 0");
            Eq(ExchangeSim.DefaultValuablesMin, 16, "值錢：預設的門檻是 16");
            Eq(new PreviewInput().ValuablesMin, 16L, "值錢：提示的門檻預設照設定的預設");
            Eq(Picked(r, 17), "", "值錢：門檻 17 時 16 也不列");

            // 2. 打開過的空物資箱 15 裝一件 1 元的雜物：容器自己的價格不加進去，不列
            var crate = I("opened_crate", "打開過的物資箱", value: 15);
            r = Clear(crate, I("junk", "雜物", parent: crate, value: 1));
            Eq(Picked(r, 16), "", "值錢：空物資箱 15＋1 元雜物不列");

            // 3. 滿的紅魔鬼啤酒箱（箱 1、8 瓶各 18）：門檻 20 列箱子一件（裡面加起來 144），門檻 16 列啤酒 ×8、不列箱子
            var beerBox = I("beer_crate", "紅魔鬼啤酒箱", value: 1);
            var beerItems = new List<SimItem> { beerBox };
            beerItems.AddRange(Enumerable.Range(0, 8).Select(_ => I("beer", "紅魔鬼啤酒", parent: beerBox, value: 18)));
            r = ExchangeSim.Run(beerItems, new List<SimBarter>());
            Eq(Picked(r, 20), "紅魔鬼啤酒箱=144", "值錢：滿的啤酒箱（門檻 20）列箱子、不列啤酒");
            Eq(Picked(r, 16), string.Join(",", Enumerable.Repeat("紅魔鬼啤酒=18", 8)), "值錢：滿的啤酒箱（門檻 16）列啤酒、不列箱子");
            Eq(PreviewText.ValuableList(hant, ExchangeSim.Valuables(r, 16, null)), "紅魔鬼啤酒\u00A0×8", "值錢：啤酒 ×8 合併計數");

            // 4. 一瓶淨水錠（瓶 1＋9 錠各 6）：裡面加起來 54，列瓶子
            var bottle = I("purify_bottle", "淨水錠", value: 1);
            var tabs = new List<SimItem> { bottle };
            tabs.AddRange(Enumerable.Range(0, 9).Select(_ => I("purify_tab", "淨水錠片", parent: bottle, value: 6)));
            r = ExchangeSim.Run(tabs, new List<SimBarter>());
            Eq(Picked(r, 16), "淨水錠=54", "值錢：淨水錠瓶列瓶子");

            // 5. 兩層容器只列一次：裡層的到門檻就列裡層，外層不再算它；裡層不到時連同裡層自己的價格往外加，只列外層
            var bag = I("backpack", "背包");
            var inner = I("box", "盒子", parent: bag, value: 1);
            var two = new List<SimItem> { bag, inner };
            two.AddRange(Enumerable.Range(0, 8).Select(_ => I("bolt", "螺栓", parent: inner, value: 3)));
            r = ExchangeSim.Run(two, new List<SimBarter>());
            Eq(Picked(r, 16), "盒子=24", "值錢：兩層容器，裡層到門檻只列裡層");
            bag = I("backpack", "背包");
            inner = I("box", "盒子", parent: bag, value: 2);
            two = new List<SimItem> { bag, inner, I("rope", "繩子", parent: bag, value: 5) };
            two.AddRange(Enumerable.Range(0, 3).Select(_ => I("bolt", "螺栓", parent: inner, value: 4)));
            r = ExchangeSim.Run(two, new List<SimBarter>());
            Eq(Picked(r, 16), "背包=19", "值錢：兩層容器，裡層 2＋12 不到，往外加上繩子 5 列背包一次");

            // 6. 容器自己值錢時照價格列，裡面便宜的不加總、也不往外加；裡面自己值錢的照樣列
            var outer = I("backpack", "背包");
            var toolbox = I("toolbox", "工具箱", parent: outer, value: 50);
            var tb = new List<SimItem> { outer, toolbox, I("crowbar", "撬棍", parent: toolbox, value: 30) };
            tb.AddRange(Enumerable.Range(0, 5).Select(_ => I("screw", "螺絲", parent: toolbox, value: 4)));
            r = ExchangeSim.Run(tb, new List<SimBarter>());
            Eq(Picked(r, 16), "工具箱=50,撬棍=30", "值錢：容器自己值錢時不加總裡面便宜的、也不往外加");

            // 7. 裝著留下的東西（101 起的駭客門卡）的背包不會被清掉：不能寫背包會被清掉，裡面便宜的不提，值錢的照列
            var keptBag = I("backpack", "背包", kept: true);
            var withCard = new List<SimItem> { keptBag, I("hacked_blank_keycard", "駭客門卡", kept: true, parent: keptBag, value: 80),
                I("medkit", "急救包", parent: keptBag, value: 40) };
            withCard.AddRange(Enumerable.Range(0, 5).Select(_ => I("bandage", "繃帶片", parent: keptBag, value: 5)));
            r = ExchangeSim.Run(withCard, new List<SimBarter>());
            Eq(Picked(r, 16), "急救包=40", "值錢：留下的背包不列名稱，裡面便宜的不提");

            // 8. 上鎖的箱子只看箱子：裡面不列、也不加進箱子
            var locked = I("sec_box", "治安部物資箱", locked: true, value: 60);
            r = Clear(locked, I("gun", "手槍", parent: locked, value: 300), I("ammo", "彈藥", parent: locked, value: 10));
            Eq(Picked(r, 16), "治安部物資箱=60", "值錢：上鎖的箱子只列箱子");
            Eq(Picked(r, 0), "治安部物資箱=60", "值錢：門檻 0 時上鎖的箱子裡面也不列");
            var cheapLock = I("sec_box", "治安部物資箱", locked: true, value: 10);
            var deeper = I("pouch", "小包", parent: cheapLock);
            r = Clear(cheapLock, deeper, I("gun", "手槍", parent: deeper, value: 300));
            Eq(Picked(r, 16), "", "值錢：上鎖的箱子便宜時，裡面（任何一層）值錢的也不列、不加總");

            // 9. 走私者暗格（改進）與裡面的東西不清：值錢的不列，差一點的也不列；濾水器一個在暗格、一個在外面，只列外面那個
            var bay = I("smuggler_bay_mod", "走私者暗格（改進）", kept: true, value: 500);
            r = ExchangeSim.Run(new[] { bay, I("water_filter", "濾水器", kept: true, parent: bay, value: 40), I("gold", "金條", kept: true, parent: bay, value: 900) },
                new[] { Filter() });
            Eq(Picked(r, 16), "", "值錢：走私者暗格（改進）和裡面的東西不列");
            Check(ExchangeSim.PartialCleared(r).Count == 0, "差一點的：在走私者暗格（改進）裡的不列");
            var outside = I("water_filter", "濾水器", value: 40);
            bay = I("smuggler_bay_mod", "走私者暗格（改進）", kept: true);
            r = ExchangeSim.Run(new[] { outside, bay, I("water_filter", "濾水器", kept: true, parent: bay, value: 40) }, new[] { Filter() });
            Check(ExchangeSim.PartialCleared(r).SequenceEqual(new[] { outside }), "差一點的：一個在暗格、一個在外面，只列外面那個");
            var lines = PreviewText.Tooltip(hant, new PreviewInput { JanitorialOn = true, Result = r });
            Eq(string.Join("|", lines.Skip(2).Select(l => l.Text)), $"濾水器\u00A02/3（還差\u00A01\u00A0個\u00A0→\u00A0全新濾水器）|差一點的{Z}濾水器{Z}會被清掉",
                "提示：差一點的只列外面那個，值錢的不重複");
            // 沒改進的走私者暗格會被清掉：暗格與裡面值錢的照列
            var plain = I("smuggler_bay", "走私者暗格", value: 100);
            r = Clear(plain, I("gold", "金條", parent: plain, value: 900), I("ammo", "彈藥", parent: plain, value: 5));
            Eq(Picked(r, 16), "走私者暗格=100,金條=900", "值錢：沒改進的走私者暗格與裡面值錢的照列");

            // 10. 已經列在別行的不重複：多放的、疊著的、差一點的（Tooltip 的 listed）；listed 是 null 或空的照價格列
            r = ExchangeSim.Run(new[] { I("ammo_a", "彈藥", value: 20), I("ammo_b", "彈藥", value: 20), I("ammo_c", "彈藥", value: 20), I("ammo_d", "彈藥", value: 20),
                I("water_filter", "濾水器", value: 40), I("crowbar", "撬棍", value: 30) }, new[] { Bullet(), Filter() });
            lines = PreviewText.Tooltip(hant, new PreviewInput { JanitorialOn = true, Result = r });
            Eq(string.Join("|", lines.Skip(3).Select(l => l.Text)),
                $"多放的{Z}彈藥\u00A0×2\u00A0會被清掉（每晚只換一次）|差一點的{Z}濾水器{Z}會被清掉|值錢的{Z}撬棍{Z}會被清掉", "提示：多放的、差一點的不在值錢的那行重複");
            Eq(string.Join(",", lines.Select(l => l.Tone)), "Header,Good,Partial,Warn,Warn,Warn", "提示：多放的、差一點的、值錢的都是橘字");
            // 已經列在別行的（ExchangeSim.Listed，EndOfDayReminder.Collect 與 Tooltip 都用它）：
            // 交易所東西的提醒開著時扣掉紫字的四種（換來的、多放的、疊著的、差一點的），關掉時紫字不出現、一件都不扣
            var outA = I("crate", "治安部物資箱", value: 200);
            var stackA = I("sec_keycard", SecCard, value: 30);
            var on4 = ExchangeSim.Listed(true, new[] { outA }, r.Surplus(), new[] { stackA }, ExchangeSim.PartialCleared(r));
            Check(on4.SetEquals(new[] { outA, stackA }.Concat(r.Surplus()).Concat(ExchangeSim.PartialCleared(r))), "已經列在別行的：提醒開著時四種都扣");
            Eq(on4.Count, 5, "已經列在別行的：換來的 1、多放的 2、疊著的 1、差一點的 1");
            Check(ExchangeSim.Listed(false, new[] { outA }, r.Surplus(), new[] { stackA }, ExchangeSim.PartialCleared(r)).Count == 0, "已經列在別行的：提醒關掉時都不扣");
            Check(ExchangeSim.Listed(true, null, new SimItem[] { null }).Count == 0 && ExchangeSim.Listed(true, null).Count == 0, "已經列在別行的：null 的清單與項目略過");
            Eq(Picked(r, 16, ExchangeSim.Listed(false, r.Surplus(), ExchangeSim.PartialCleared(r))), "彈藥=20,彈藥=20,濾水器=40,撬棍=30", "值錢：交易所東西的提醒關掉時多放的、差一點的照價格列");
            Eq(Picked(r, 16, ExchangeSim.Listed(true, r.Surplus(), ExchangeSim.PartialCleared(r))), "撬棍=30", "值錢：交易所東西的提醒開著時扣掉紫字列過的");
            // 清潔服務沒開：不會清，兩行都不列
            lines = PreviewText.Tooltip(hant, new PreviewInput { JanitorialOn = false, Result = r });
            Check(lines.All(l => !l.Text.StartsWith("差一點的") && !l.Text.StartsWith("值錢的")), "提示：清潔服務沒開時不列差一點的、值錢的");
            lines = PreviewText.Tooltip(hant, new PreviewInput { JanitorialOn = false, JanitorialLocked = true, Result = r });
            Check(lines.All(l => !l.Text.StartsWith("差一點的") && !l.Text.StartsWith("值錢的")), "提示：清潔服務還沒開放時不列差一點的、值錢的");
            // 被禁止交易、清潔服務沒開：不列值錢的
            r = Clear(I("crowbar", "撬棍", value: 30));
            lines = PreviewText.Tooltip(hant, new PreviewInput { Distrusted = true, Rep = -97, Threshold = -40, JanitorialOn = false, Result = r });
            Eq(lines.Count, 3, "提示：被禁止交易、清潔服務沒開時不列值錢的");
            lines = PreviewText.Tooltip(hant, new PreviewInput { Distrusted = true, Rep = -97, Threshold = -40, JanitorialOn = true, Result = r });
            Eq(lines.Last().Text, $"值錢的{Z}撬棍{Z}會被清掉", "提示：被禁止交易時照樣列值錢的");
            // 門檻照 PreviewInput 傳進去的
            Eq(PreviewText.Tooltip(hant, new PreviewInput { JanitorialOn = true, Result = r, ValuablesMin = 31 }).Count, 2, "提示：門檻 31 時撬棍 30 不列");

            // 11. 同一件是兩筆的差一點只算一次：1 瓶夢塵同時是加強版 1/4、普通 1/2
            r = ExchangeSim.Run(new[] { I("dream_dust", "一小瓶「夢塵」", purity: 50) }, new[] { DreamDust(), ImprovedDreamDust() });
            Eq(r.Partial.Count, 2, "差一點的：1 瓶夢塵是兩筆的差一點");
            Eq(ExchangeSim.PartialCleared(r).Count, 1, "差一點的：同一瓶只算一次");
            Eq(PreviewText.Tooltip(hant, new PreviewInput { JanitorialOn = true, Result = r }).Last().Text, $"差一點的{Z}一小瓶「夢塵」會被清掉", "提示：同一瓶不寫 ×2");
            // 差一點的扣掉疊著換不到的（它們自己有一行）、照垃圾桶的順序
            var a1 = I("a", "甲");
            var a2 = I("b", "乙");
            var a3 = I("c", "丙");
            var manual = new SimResult();
            manual.Cleared.AddRange(new[] { a1, a2, a3 });
            manual.Partial.Add(new SimPartial { Barter = Bullet(), Matched = new List<bool> { true, false }, Taken = new List<SimItem> { a3, a1 } });
            manual.Partial.Add(new SimPartial { Barter = Filter(), Matched = new List<bool> { true, false, false }, Taken = new List<SimItem> { a2 } });
            manual.StackBlocked.Add(new SimStackBlocked { Barter = Filter(), Items = new List<SimItem> { a2 } });
            Check(ExchangeSim.PartialCleared(manual).SequenceEqual(new[] { a1, a3 }), "差一點的：扣掉疊著換不到的、照垃圾桶的順序");
            Check(ExchangeSim.PartialCleared(null).Count == 0 && ExchangeSim.Valuables(null, 16, null).Count == 0, "差一點的、值錢的：沒有結果時是空的");

            // 12. 一疊 3 張空白鑰匙卡（Stackable Keycards 讓整疊是 45）：門檻 16 整疊算值錢、每張算一件；被收走 2 張時只看剩下的 1 張（15）
            const string Blank = "空白鑰匙卡";
            List<SimItem> BlankStack() => ExchangeSim.ExpandStacks(new[] { I("blank_keycard", Blank, value: 45) }, new[] { ExchangeSim.StackCount("blank_keycard", 3, true) });
            r = ExchangeSim.Run(BlankStack(), new List<SimBarter>());
            Eq(PreviewText.ValuableList(hant, ExchangeSim.Valuables(r, 16, null)), $"{Blank}\u00A0×3", "值錢：一疊 3 張整疊 45，列 ×3");
            var twoBlank = B("blank_barter", 1, "測試產出", Repeat(() => ById("blank_keycard", Blank), 2));
            r = ExchangeSim.Run(BlankStack(), new[] { twoBlank });
            Eq(r.Accepted.Count, 1, "值錢：一疊收走 2 張");
            Eq(r.Cleared.Count, 1, "值錢：剩 1 張會被清掉");
            Eq(Picked(r, 16, new HashSet<SimItem>()), "", "值錢：一疊被收走一部分時只看剩下的（15 不列）");

            // 13. 清單的寫法：同名合併、照單件的價格由高到低（同價照垃圾桶的順序），3 種以內不寫件數
            r = Clear(I("milk", "代乳", value: 16), I("crowbar", "撬棍", value: 90), I("cable", "線纜", value: 17), I("cable", "線纜", value: 17));
            Eq(PreviewText.ValuableList(hant, ExchangeSim.Valuables(r, 16, null)), "撬棍、線纜\u00A0×2、代乳", "清單：3 種、照價格排、同名合併");
            Eq(PreviewText.ValuableList(en, ExchangeSim.Valuables(r, 16, null)), "撬棍, 線纜\u00A0x2, 代乳", "清單（英文）：3 種不寫件數");
            r = Clear(I("x1", "甲", value: 20), I("x2", "乙", value: 20), I("x3", "丙", value: 20));
            Eq(PreviewText.ValuableList(hant, ExchangeSim.Valuables(r, 16, null)), "甲、乙、丙", "清單：同價照垃圾桶的順序");
            // 4 種：中文、日文寫總數，其他語言寫剩下的；容器加總的用總和排
            var box4 = I("beer_crate", "紅魔鬼啤酒箱", value: 1);
            var four = new List<SimItem> { I("milk", "代乳", value: 16), box4, I("crowbar", "撬棍", value: 90), I("cable", "線纜", value: 17), I("cable", "線纜", value: 17), I("bandage", "繃帶", value: 18) };
            four.AddRange(Enumerable.Range(0, 8).Select(_ => I("beer", "紅魔鬼啤酒", parent: box4, value: 10)));
            r = ExchangeSim.Run(four, new List<SimBarter>());
            var vals = ExchangeSim.Valuables(r, 16, null);
            Eq(string.Join(",", vals.Select(v => v.Item.Name)), "代乳,紅魔鬼啤酒箱,撬棍,線纜,線纜,繃帶", "清單：挑出來的照垃圾桶的順序");
            Eq(PreviewText.ValuableList(hant, vals), "撬棍、紅魔鬼啤酒箱、繃帶\u00A0等\u00A06\u00A0件", "清單：5 種列 3 種、中文寫總數（容器加總的照總和 80 排）");
            Eq(PreviewText.ValuableList(L("zh"), vals), "撬棍、紅魔鬼啤酒箱、繃帶\u00A0等\u00A06\u00A0件", "清單（簡中）：寫總數");
            Eq(PreviewText.ValuableList(en, vals), "撬棍, 紅魔鬼啤酒箱, 繃帶 and 3 more", "清單（英文）：寫剩下的件數");
            r = Clear(I("a", "A", value: 40), I("b", "B", value: 30), I("b", "B", value: 30), I("c", "C", value: 20), I("d", "D", value: 16));
            vals = ExchangeSim.Valuables(r, 16, null);
            Eq(PreviewText.ValuableList(hant, vals), "A、B\u00A0×2、C\u00A0等\u00A05\u00A0件", "清單：4 種、總數含合併計數的");
            Eq(PreviewText.ValuableList(en, vals), "A, B\u00A0x2, C and 1 more", "清單（英文）：4 種、剩下 1 件");
            Eq(PreviewText.Fill(hant, hant.Valuables, PreviewText.ValuableList(hant, vals)), $"值錢的A、B\u00A0×2、C\u00A0等\u00A05\u00A0件{Z}會被清掉", "清單代進句子");
            Eq(PreviewText.Fill(en, en.Valuables, PreviewText.ValuableList(en, vals)), "Valuables will be cleared: A, B\u00A0x2, C and 1 more", "清單代進句子（英文）");
            // 同名的取最高的價格排（耐久不同）
            r = Clear(I("a", "A", value: 30), I("k", "K", value: 20), I("k", "K", value: 50));
            Eq(PreviewText.ValuableList(hant, ExchangeSim.Valuables(r, 16, null)), "K\u00A0×2、A", "清單：同名的照最高的價格排");
            Check(PreviewText.ValuableList(hant, new List<SimValuable>()) == null && PreviewText.ValuableList(hant, null) == null, "清單：沒有東西是 null");
            Eq(PreviewText.MaxValuableKinds, 3, "清單：最多列 3 種");
            // fmt.more_count 不認得的值當 rest
            var odd = L("en");
            odd.MoreCount = "Total ";
            Check(odd.MoreCountsTotal, "fmt.more_count：不分大小寫、去空白");
            odd.MoreCount = "gesamt";
            Check(!odd.MoreCountsTotal, "fmt.more_count：不認得的當 rest");
            Eq(PreviewText.ValuableList(odd, vals), "A, B\u00A0x2, C and 1 more", "fmt.more_count：不認得的照剩下的件數寫");

            // 14. 結束一天：紫字的順序（換來的、多放的、疊著的、差一點的）、第二行以後「也會」；值錢的那行上面有紫字時「也會」
            Eq(PreviewText.Reminder(hant, null, null, null, false, new[] { "濾水器" }), $"差一點的{Z}濾水器{Z}今晚會被清掉", "提醒：只有差一點的");
            Eq(PreviewText.Reminder(hant, new[] { "治安部物資箱" }, new[] { "彈藥", "彈藥" }, new[] { SecCard }, false, new[] { "濾水器", "濾水器" }),
                $"交易所換來的{Z}治安部物資箱{Z}還在垃圾桶裡，今晚會被清掉\n多放的{Z}彈藥\u00A0×2\u00A0今晚也會被清掉（每晚只換一次）\n疊著的{Z}{SecCard}今晚也會被清掉（拆開再放）\n差一點的{Z}濾水器\u00A0×2\u00A0今晚也會被清掉",
                "提醒：四種的順序與「也會」");
            Eq(PreviewText.Reminder(en, null, null, null, false, new[] { "Water Filter" }), "Water Filter from incomplete trades will be cleared tonight", "提醒（英文）：只有差一點的");
            Eq(PreviewText.Reminder(en, new[] { "Crate" }, null, null, false, new[] { "Water Filter" }).Split('\n')[1], "Water Filter from incomplete trades will also be cleared tonight",
                "提醒（英文）：差一點的在第二行說 also");
            r = Clear(I("crowbar", "撬棍", value: 30));
            vals = ExchangeSim.Valuables(r, 16, null);
            Eq(PreviewText.ValuablesReminder(hant, vals, false), $"值錢的{Z}撬棍{Z}今晚會被清掉", "提醒：值錢的（上面沒有紫字）");
            Eq(PreviewText.ValuablesReminder(hant, vals, true), $"值錢的{Z}撬棍{Z}今晚也會被清掉", "提醒：值錢的（上面有紫字）");
            Eq(PreviewText.ValuablesReminder(en, vals, false), "Valuables will be cleared tonight: 撬棍", "提醒（英文）：值錢的");
            Eq(PreviewText.ValuablesReminder(en, vals, true), "Valuables will also be cleared tonight: 撬棍", "提醒（英文）：值錢的（also）");
            Check(PreviewText.ValuablesReminder(hant, new List<SimValuable>(), true) == null, "提醒：沒有值錢的是 null");

            // 16. 上鎖的箱子裡的東西不列進差一點的（玩家看不到裡面，箱子自己照價格列）；上面那行「N/M（還差…）」照舊
            var lockBox = I("sec_box", "治安部物資箱", locked: true, value: 60);
            r = ExchangeSim.Run(new[] { lockBox, I("water_filter", "濾水器", parent: lockBox, value: 40) }, new[] { Filter() });
            Eq(r.Partial.Count, 1, "上鎖的箱子：裡面的濾水器照樣配到差一點");
            Check(ExchangeSim.PartialCleared(r).Count == 0, "上鎖的箱子：裡面差一點的不列");
            lines = PreviewText.Tooltip(hant, new PreviewInput { JanitorialOn = true, Result = r });
            Eq(string.Join("|", lines.Skip(2).Select(l => l.Text)), $"濾水器\u00A01/3（還差\u00A02\u00A0個\u00A0→\u00A0全新濾水器）|值錢的{Z}治安部物資箱{Z}會被清掉",
                "提示：上鎖的箱子裡差一點的不列，箱子照價格列，N/M 那行照舊");
            // 結束一天：紫字沒有差一點的，值錢的列箱子（照 EndOfDayReminder.Collect 的組法）
            var pc = ExchangeSim.PartialCleared(r);
            Check(PreviewText.Reminder(hant, null, null, null, false, pc.Select(x => x.Name).ToList()) == null, "提醒：上鎖的箱子裡差一點的不列");
            Eq(PreviewText.ValuablesReminder(hant, ExchangeSim.Valuables(r, 16, ExchangeSim.Listed(true, pc)), false), $"值錢的{Z}治安部物資箱{Z}今晚會被清掉", "提醒：箱子照價格列");
            // 打開過的（Locked=false）照列
            var openBox = I("sec_box", "治安部物資箱", value: 15);
            var inOpen = I("water_filter", "濾水器", parent: openBox, value: 40);
            r = ExchangeSim.Run(new[] { openBox, inOpen }, new[] { Filter() });
            Check(ExchangeSim.PartialCleared(r).SequenceEqual(new[] { inOpen }), "打開過的箱子：裡面差一點的照列");
            Eq(PreviewText.Tooltip(hant, new PreviewInput { JanitorialOn = true, Result = r }).Last().Text, $"差一點的{Z}濾水器{Z}會被清掉", "提示：打開過的箱子裡差一點的照列、值錢的不重複");
            // 箱子裡一個、外面一個：只列外面的
            lockBox = I("sec_box", "治安部物資箱", locked: true, value: 60);
            var outFilter = I("water_filter", "濾水器", value: 40);
            r = ExchangeSim.Run(new[] { lockBox, outFilter, I("water_filter", "濾水器", parent: lockBox, value: 40) }, new[] { Filter() });
            Check(ExchangeSim.PartialCleared(r).SequenceEqual(new[] { outFilter }), "上鎖的箱子：箱子裡一個、外面一個，只列外面的");
            lines = PreviewText.Tooltip(hant, new PreviewInput { JanitorialOn = true, Result = r });
            Eq(string.Join("|", lines.Skip(3).Select(l => l.Text)), $"差一點的{Z}濾水器{Z}會被清掉|值錢的{Z}治安部物資箱{Z}會被清掉", "提示：只列外面的濾水器，箱子照價格列");

            // 21. 結束一天的紫字四種（WillBeCleared）：換來的箱子還上鎖時只列箱子，裡面的（任何一層）不列、也不會跑到別行
            var got = I("sec_box", "治安部物資箱", locked: true, value: 60);
            var pouch = I("pouch", "小包", parent: got, value: 5);
            var food = I("cat_bar", "貓咪巧克力棒", value: 15);
            var myAmmo = Enumerable.Range(0, 3).Select(_ => I("ammo_10mm", "10毫米彈藥", value: 20)).ToList();
            var myFilter = I("water_filter", "濾水器", value: 40);
            var night = new List<SimItem> { got, food, pouch, I("taser", "電擊槍", parent: got, value: 200), I("ammo_10mm", "10毫米彈藥", parent: got, value: 20),
                I("water_filter", "濾水器", parent: pouch, value: 40) };
            var fresh = new HashSet<SimItem>(night); // 晚上放完產出後新出現的每一件都算換來的，箱子裡的也是（NightReport）
            var all = myAmmo.Concat(new[] { myFilter }).Concat(night).ToList();
            r = ExchangeSim.Run(all, new[] { Bullet(), Filter() });
            Eq(string.Join(",", r.Accepted.Select(x => x.Barter.Id)), "bullet_barter", "紫字：彈藥成交、濾水器差一點");
            var purple = ExchangeSim.WillBeCleared(r, fresh.Contains);
            Eq(Names(purple.Outputs), "治安部物資箱,貓咪巧克力棒", "紫字：換來的箱子還上鎖時只列箱子");
            Eq(Names(purple.Surplus), "10毫米彈藥", "紫字：多放的只有自己放的那個，箱子裡的不會跑過來");
            Eq(Names(purple.Partial), "濾水器", "紫字：差一點的只有自己放的那個");
            Check(purple.Partial.SequenceEqual(new[] { myFilter }), "紫字：差一點的是外面那個濾水器");
            Eq(Picked(r, 16, ExchangeSim.Listed(true, purple.Outputs, purple.Surplus, purple.Stacked, purple.Partial)), "", "紫字：箱子裡值錢的不會跑到值錢的那行");
            // 沒有上鎖（打開過）：裡面的照列
            got.Locked = false;
            r = ExchangeSim.Run(all, new[] { Bullet(), Filter() });
            Eq(Names(ExchangeSim.WillBeCleared(r, fresh.Contains).Outputs), "治安部物資箱,貓咪巧克力棒,小包,電擊槍,10毫米彈藥,濾水器", "紫字：打開過的箱子裡的照列");
            got.Locked = true;
            // 沒有換來的：全部照多放的、差一點的列；會被收走的、清潔服務不清的不算
            r = ExchangeSim.Run(myAmmo.Concat(new[] { myFilter }).ToList(), new[] { Bullet(), Filter() });
            purple = ExchangeSim.WillBeCleared(r, _ => false);
            Eq($"{Names(purple.Outputs)}|{Names(purple.Surplus)}|{Names(purple.Partial)}", "|10毫米彈藥|濾水器", "紫字：沒有換來的");
            r = ExchangeSim.Run(new[] { I("sec_box", "治安部物資箱", locked: true, kept: true), I("ammo_10mm", "10毫米彈藥"), I("ammo_10mm", "10毫米彈藥") }, new[] { Bullet() });
            Eq(Names(ExchangeSim.WillBeCleared(r, _ => true).Outputs), "", "紫字：換來的會留著或又被收走的不列");
            // 疊著換不到的：會被清掉的才列，換來的只列在換來的
            var s1 = I("b", "乙");
            var s2 = I("c", "丙");
            var s3 = I("d", "丁");
            var stackRes = new SimResult();
            stackRes.Cleared.AddRange(new[] { s1, s2 });
            stackRes.StackBlocked.Add(new SimStackBlocked { Barter = Filter(), Items = new List<SimItem> { s1, s2, s3 } });
            purple = ExchangeSim.WillBeCleared(stackRes, x => x == s2);
            Eq($"{Names(purple.Outputs)}|{Names(purple.Stacked)}", "丙|乙", "紫字：疊著換不到的，留著的與換來的不列");
            var none = ExchangeSim.WillBeCleared(null, _ => true);
            Check(none.Outputs.Count + none.Surplus.Count + none.Stacked.Count + none.Partial.Count == 0, "紫字：沒有結果時是空的");

            // 17. 跟著被收走的容器不見：走私者暗格成交，裡面貴的照列，暗格的名稱與裡面便宜的（加起來也到門檻）不列
            var sBay = I("smuggler_bay", "走私者暗格", value: 100);
            var gone = new List<SimItem> { sBay };
            gone.AddRange(Enumerable.Range(0, 8).Select(_ => I("pink_injector", "奧克西莫注射器")));
            gone.Add(I("gold", "金條", parent: sBay, value: 900));
            gone.AddRange(Enumerable.Range(0, 4).Select(_ => I("scrap", "廢金屬", parent: sBay, value: 5)));
            r = ExchangeSim.Run(gone, new[] { Smuggler() });
            Eq(string.Join(",", Ids(r.Accepted)), "smuggler_barter", "跟著容器不見：走私者暗格成交");
            Eq(r.Cleared.Count, 5, "跟著容器不見：裡面 5 件跟著不見");
            Eq(Picked(r, 16), "金條=900", "值錢：跟著容器不見的只列貴的，不列暗格、不加總便宜的");

            // 18. 容器已經列在別行（差一點的走私者暗格）：裡面便宜的不提（加起來到門檻也一樣），貴的照列，暗格不重複
            sBay = I("smuggler_bay", "走私者暗格", value: 100);
            var part = new List<SimItem> { sBay, I("pink_injector", "奧克西莫注射器"), I("pink_injector", "奧克西莫注射器"),
                I("gold", "金條", parent: sBay, value: 900) };
            part.AddRange(Enumerable.Range(0, 4).Select(_ => I("scrap", "廢金屬", parent: sBay, value: 5)));
            r = ExchangeSim.Run(part, new[] { Smuggler() });
            Check(ExchangeSim.PartialCleared(r).Contains(sBay), "容器已列在別行：暗格是差一點的");
            lines = PreviewText.Tooltip(hant, new PreviewInput { JanitorialOn = true, Result = r });
            Eq(lines.Last().Text, $"值錢的{Z}金條{Z}會被清掉", "提示：差一點的暗格裡便宜的不提、貴的照列、暗格不重複");
            Eq(Picked(r, 16, ExchangeSim.Listed(true, ExchangeSim.PartialCleared(r))), "金條=900", "值錢：容器已列在別行時只列裡面貴的");

            // 19. 一疊卡只有一部分在 listed（例如多放 1 張）：只加總剩下的
            List<SimItem> Stack3(long total) => ExchangeSim.ExpandStacks(new[] { I("blank_keycard", Blank, value: total) }, new[] { 3 });
            var st3 = Stack3(45);
            r = ExchangeSim.Run(st3, new List<SimBarter>());
            Eq(Picked(r, 16, new HashSet<SimItem> { st3[2] }), $"{Blank}=15,{Blank}=15", "值錢：一疊扣掉 1 張，剩 30 照列 2 張");
            Eq(Picked(r, 16, new HashSet<SimItem> { st3[1], st3[2] }), "", "值錢：一疊扣掉 2 張，剩 15 不列（不把扣掉的算進去）");

            // 20. 一疊便宜的卡裝在容器裡：整疊不到門檻時算進容器加總
            var holder = I("card_case", "卡夾", value: 1);
            var inCase = new List<SimItem> { holder, I("note", "便條", parent: holder, value: 5) };
            inCase.AddRange(ExchangeSim.ExpandStacks(new[] { I("blank_keycard", Blank, parent: holder, value: 12) }, new[] { 3 }));
            r = ExchangeSim.Run(inCase, new List<SimBarter>());
            Eq(Picked(r, 16), "卡夾=17", "值錢：容器裡一疊 12 的卡＋便條 5，列容器");

            // 15. 提示的行序：成交 → 差一點 → 多放的 → 差一點的會被清掉 → 值錢的 → 空一行、本週促銷 → mod 標示
            r = ExchangeSim.Run(new[] { I("ammo_a", "彈藥"), I("ammo_b", "彈藥"), I("ammo_c", "彈藥"), I("water_filter", "濾水器"), I("crowbar", "撬棍", value: 30) },
                new[] { Bullet(), Filter() });
            var full = PreviewText.TooltipFull(hant, new PreviewInput { JanitorialOn = true, Result = r }, new List<SimBarter> { Filter() });
            Eq(string.Join(",", full.Select(l => l.Tone)), "Header,Good,Partial,Warn,Warn,Warn,Blank,Header,Normal,Dim", "提示：整份的行序");
            Check(full[4].Text.StartsWith("差一點的") && full[5].Text.StartsWith("值錢的"), "提示：差一點的在值錢的前面");
        }

        /// <summary>
        /// 走私者暗格（改進）防呆（ExchangeSim.BayTaken、PreviewText.BayWarning）：暗格裡上鎖的箱子、機器裡的東西今晚會被交易所收走，
        /// 而且沒被收走的話清潔服務不會清它（照各版遊戲的 IsKeptInTrash：Rev16 暗格裡任何一層、Rev13 只有直接放在暗格裡的），才列出來。
        /// </summary>
        static void BayWarningTest()
        {
            var hant = L("zh-Hant");
            var hans = L("zh");
            var en = L("en");

            // 1. Rev16：暗格 → 上鎖的治安部物資箱 → 治安卡 ×3（都 Kept），本週有治安部物資箱那筆 → 列出
            var bay = Bay();
            var box = Box("sec_box", SecBox, bay, kept: true);
            var items = new List<SimItem> { bay, box };
            items.AddRange(Kept(box, "sec_keycard", SecCard, 3, true));
            var r = ExchangeSim.Run(items, new[] { SecCrate() });
            var g = ExchangeSim.BayTaken(r, items);
            Eq(BaySig(g), $"{SecBox}：{SecCard},{SecCard},{SecCard}", "暗格（Rev16）：上鎖的箱子裡被收走的 3 張");
            Check(ReferenceEquals(g[0].Container, box), "暗格（Rev16）：容器是那個箱子");
            Eq(PreviewText.BayWarning(hant, BayNames(g)), $"交易所今晚會從走私者暗格（改進）收走東西：{SecBox}{Z}裡的{Z}{SecCard}{Nb}×3", "暗格（Rev16）：繁中整行");

            // 2. Rev13：同樣的擺法，箱子裡的卡不是 Kept（本來就會被清掉，被換走反而是撿到）→ 不列
            bay = Bay();
            box = Box("sec_box", SecBox, bay, kept: true);
            items = new List<SimItem> { bay, box };
            items.AddRange(Kept(box, "sec_keycard", SecCard, 3, false));
            r = ExchangeSim.Run(items, new[] { SecCrate() });
            Eq(r.Accepted.Count, 1, "暗格（Rev13）：照樣成交");
            Eq(ExchangeSim.BayTaken(r, items).Count, 0, "暗格（Rev13）：箱子裡的卡本來就會被清掉，不列");
            Check(PreviewText.BayWarning(hant, BayNames(ExchangeSim.BayTaken(r, items))) == null, "暗格（Rev13）：沒有這行");

            // 3. 暗格裡的機器裝 3 個模組（都 Kept）→ 列出；只有 2 個湊不滿 → 不列
            bay = Bay();
            var furnace = Box("furnace", "熔爐", bay, kept: true, locked: false, machine: true);
            items = new List<SimItem> { bay, furnace };
            items.AddRange(Kept(furnace, "module_a", "模組", 3, true));
            r = ExchangeSim.Run(items, new[] { ModuleBarter() });
            Eq(BaySig(ExchangeSim.BayTaken(r, items)), "熔爐：模組,模組,模組", "暗格裡的機器：3 個模組被收走，列出");
            items = new List<SimItem> { bay, furnace };
            items.AddRange(Kept(furnace, "module_a", "模組", 2, true));
            r = ExchangeSim.Run(items, new[] { ModuleBarter() });
            Check(r.Accepted.Count == 0 && ExchangeSim.BayTaken(r, items).Count == 0, "暗格裡的機器：只有 2 個模組（湊不滿）不列");

            // 4. 箱子、機器直接放在垃圾桶裡（不在暗格裡）：今晚本來就會連同裡面的東西被清掉，不列
            box = Box("sec_box", SecBox, null, kept: false);
            items = new List<SimItem> { box };
            items.AddRange(Kept(box, "sec_keycard", SecCard, 3, false));
            r = ExchangeSim.Run(items, new[] { SecCrate() });
            Check(r.Accepted.Count == 1 && ExchangeSim.BayTaken(r, items).Count == 0, "上鎖的箱子直接放在垃圾桶：不列");
            // 就算裡面的東西清潔服務不清（危險廢棄物）也一樣：容器不在暗格裡
            box = Box("sec_box", SecBox, null, kept: false);
            items = new List<SimItem> { box, I("module_toxic", "有毒模組", hazard: true, parent: box), I("module_b", "模組", parent: box), I("module_c", "模組", parent: box) };
            r = ExchangeSim.Run(items, new[] { ModuleBarter() });
            Check(r.Accepted.Count == 1 && ExchangeSim.BayTaken(r, items).Count == 0, "上鎖的箱子直接放在垃圾桶（裡面有危險廢棄物）：不列");
            var machine = Box("furnace", "熔爐", null, kept: false, locked: false, machine: true);
            items = new List<SimItem> { machine };
            items.AddRange(Kept(machine, "module_a", "模組", 3, false));
            r = ExchangeSim.Run(items, new[] { ModuleBarter() });
            Check(r.Accepted.Count == 1 && ExchangeSim.BayTaken(r, items).Count == 0, "機器直接放在垃圾桶：不列");
            // 只靠「容器在暗格裡」（InsideBay）擋的：箱子與裡面的東西都是清潔服務不清的（StaysInTrash 成立），但上層沒有暗格 → 不列
            // （遊戲裡幾乎碰不到，審查時發現上面幾項都是 StaysInTrash 先擋掉，這條沒有測試釘住）
            box = Box("sec_box", SecBox, null, kept: true);
            items = new List<SimItem> { box };
            items.AddRange(Kept(box, "sec_keycard", SecCard, 3, true));
            r = ExchangeSim.Run(items, new[] { SecCrate() });
            Check(r.Accepted.Count == 1 && ExchangeSim.BayTaken(r, items).Count == 0, "上鎖的箱子不在暗格裡（裡面的東西清潔服務不清）：不列");

            // Rev13 的機器：熔爐直接放在暗格裡（Kept），模組欄裡的模組不是 Kept（Rev13 只留直接放在暗格裡的）→ 照樣成交、不列
            bay = Bay();
            furnace = Box("furnace", "熔爐", bay, kept: true, locked: false, machine: true);
            items = new List<SimItem> { bay, furnace };
            items.AddRange(Kept(furnace, "module_a", "模組", 3, false));
            r = ExchangeSim.Run(items, new[] { ModuleBarter() });
            Check(r.Accepted.Count == 1 && ExchangeSim.BayTaken(r, items).Count == 0, "暗格裡的機器（Rev13）：模組本來就會被清掉，不列");

            // 5. 暗格裡打開過的箱子（不是上鎖的）→ 不列；直接放在暗格裡的東西被收走 → 不列
            bay = Bay();
            box = Box("sec_box", SecBox, bay, kept: true, locked: false);
            items = new List<SimItem> { bay, box };
            items.AddRange(Kept(box, "sec_keycard", SecCard, 3, true));
            r = ExchangeSim.Run(items, new[] { SecCrate() });
            Check(r.Accepted.Count == 1 && ExchangeSim.BayTaken(r, items).Count == 0, "暗格裡打開過的箱子：不列");
            bay = Bay();
            items = new List<SimItem> { bay };
            items.AddRange(Kept(bay, "sec_keycard", SecCard, 3, true));
            r = ExchangeSim.Run(items, new[] { SecCrate() });
            Check(r.Accepted.Count == 1 && ExchangeSim.BayTaken(r, items).Count == 0, "直接放在暗格裡的東西：不列");
            // 暗格裡打開過的種子包（不是上鎖的箱子、也不是機器）放在上鎖的箱子裡：最近的一層上鎖的箱子當容器
            bay = Bay();
            box = Box("sec_box", SecBox, bay, kept: true);
            var pouch = Box("seed_pack", "種子包", box, kept: true, locked: false);
            items = new List<SimItem> { bay, box, pouch };
            items.AddRange(Kept(pouch, "sec_keycard", SecCard, 3, true));
            r = ExchangeSim.Run(items, new[] { SecCrate() });
            Eq(BaySig(ExchangeSim.BayTaken(r, items)), $"{SecBox}：{SecCard},{SecCard},{SecCard}", "上鎖的箱子裡的種子包裡的：算最近的上鎖的箱子");
            // 跟著被收走的容器一起不見的不另外列：暗格裡上鎖的後勤服務部物資箱裡一包 9 顆種子，
            // 種子那筆收走包＋前 4 顆，剩下 5 顆跟著包不見；橘字只列被收走的包與 4 顆
            bay = Bay();
            box = Box("service_box", "後勤服務部物資箱", bay, kept: true);
            var packet = I("seed_packet", "種子包", kept: true, parent: box);
            items = new List<SimItem> { bay, box, packet };
            items.AddRange(Kept(packet, "seed_nutrifruit", "種子", 9, true));
            r = ExchangeSim.Run(items, new[] { Seed() });
            Eq(r.Accepted[0].Taken.Count, 5, "暗格箱子裡的種子包：收走包＋前 4 顆");
            Eq(BaySig(ExchangeSim.BayTaken(r, items)), "後勤服務部物資箱：種子包,種子,種子,種子,種子", "暗格箱子裡的種子包：跟著包不見的 5 顆不另外列");

            // 6. 同一筆收走暗格箱子裡的和外面的：只列箱子裡的
            bay = Bay();
            box = Box("sec_box", SecBox, bay, kept: true);
            var outside = new List<SimItem> { I("sec_keycard", "外1"), I("sec_keycard", "外2") };
            items = new List<SimItem>(outside) { bay, box };
            items.AddRange(new[] { I("sec_keycard", "內1", kept: true, parent: box), I("sec_keycard", "內2", kept: true, parent: box) });
            r = ExchangeSim.Run(items, new[] { SecCrate() });
            Eq(Names(r.Accepted[0].Taken), "外1,外2,內1", "外面 2 張、箱子裡 2 張：照順序收走外面 2 張和裡面 1 張");
            Eq(BaySig(ExchangeSim.BayTaken(r, items)), $"{SecBox}：內1", "外面與箱子裡一起收走：只列箱子裡的");

            // 7. 兩個同名的箱子合併成一組、不同容器的順序（照垃圾桶的順序）、組內同名合併計數
            bay = Bay();
            var boxA = Box("sec_box", SecBox, bay, kept: true);
            var boxB = Box("med_box", MedBox, bay, kept: true);
            var boxC = Box("sec_box", SecBox, bay, kept: true);
            items = new List<SimItem> { bay, boxA, boxB, boxC,
                I("sec_keycard", SecCard, kept: true, parent: boxA), I("module_a", "模組", kept: true, parent: boxA),
                I("module_a", "模組", kept: true, parent: boxB),
                I("sec_keycard", SecCard, kept: true, parent: boxC), I("sec_keycard", SecCard, kept: true, parent: boxC), I("module_a", "模組", kept: true, parent: boxC) };
            r = ExchangeSim.Run(items, new[] { SecCrate(), ModuleBarter() });
            g = ExchangeSim.BayTaken(r, items);
            Eq(BaySig(g), $"{SecBox}：{SecCard},模組 | {MedBox}：模組 | {SecBox}：{SecCard},{SecCard},模組", "三個箱子：照垃圾桶的順序、每組照垃圾桶的順序");
            Check(ReferenceEquals(g[0].Container, boxA) && ReferenceEquals(g[1].Container, boxB) && ReferenceEquals(g[2].Container, boxC), "三個箱子：分組是各自的箱子");
            Eq(PreviewText.BayWarning(hant, BayNames(g)),
                $"交易所今晚會從走私者暗格（改進）收走東西：{SecBox}{Z}裡的{Z}{SecCard}{Nb}×3、模組{Nb}×2；{MedBox}{Z}裡的{Z}模組",
                "三個箱子：同名的箱子合併成一組、組內同名合併計數");
            // 容器排在裡面的東西後面時（清單不照廣度優先）照樣照容器在清單裡的位置排
            var late = Box("sec_box", "後面的箱子", bay, kept: true);
            furnace = Box("furnace", "熔爐", bay, kept: true, locked: false, machine: true);
            items = new List<SimItem> { bay, I("module_a", "模組", kept: true, parent: late), furnace,
                I("module_a", "模組", kept: true, parent: furnace), I("module_a", "模組", kept: true, parent: furnace), late };
            r = ExchangeSim.Run(items, new[] { ModuleBarter() });
            Eq(BaySig(ExchangeSim.BayTaken(r, items)), "熔爐：模組,模組 | 後面的箱子：模組", "容器的順序照容器自己在清單裡的位置");

            // 8. 地下交易所加次：同一筆換好幾次（促銷 3 次），收走的全部算；剩下的不列
            bay = Bay();
            box = Box("sec_box", SecBox, bay, kept: true);
            items = new List<SimItem> { bay, box };
            items.AddRange(Kept(box, "sec_keycard", SecCard, 7, true));
            r = ExchangeSim.Run(items, new[] { SecCrate() }, NT());
            Eq(r.Accepted.Count, 2, "加次：7 張換 2 次");
            g = ExchangeSim.BayTaken(r, items);
            Eq(g.Count == 1 ? g[0].Items.Count : -1, 6, "加次：兩次收走的 6 張都列，剩的 1 張不列");
            Eq(PreviewText.BayWarning(hant, BayNames(g)), $"交易所今晚會從走私者暗格（改進）收走東西：{SecBox}{Z}裡的{Z}{SecCard}{Nb}×6", "加次：繁中整行 ×6");
            // Stackable Keycards：箱子裡一疊 3 張，照原版規則一疊照張數換 → 列 ×3；加次的件數算法擋住（一疊算一件）→ 換不到、不列
            bay = Bay();
            box = Box("sec_box", SecBox, bay, kept: true);
            items = new List<SimItem> { bay, box };
            items.AddRange(Stack("sec_keycard", SecCard, 3, true, parent: box).Select(x => { x.Kept = true; return x; }));
            r = ExchangeSim.Run(items, new[] { SecCrate() });
            Eq(BaySig(ExchangeSim.BayTaken(r, items)), $"{SecBox}：{SecCard},{SecCard},{SecCard}", "疊著的卡（原版規則）：照張數列");
            r = ExchangeSim.Run(items, new[] { SecCrate() }, NT());
            Check(r.Accepted.Count == 0 && ExchangeSim.BayTaken(r, items).Count == 0, "疊著的卡（加次）：一疊算一件換不到，不列");

            // 暗格放在別的容器裡（理論上，Rev16 的規則）：上層任何一層有暗格都算
            var outer = I("box_dispenser", "輸出格", kept: true);
            bay = Bay(outer);
            box = Box("sec_box", SecBox, bay, kept: true);
            items = new List<SimItem> { outer, bay, box };
            items.AddRange(Kept(box, "sec_keycard", SecCard, 3, true));
            r = ExchangeSim.Run(items, new[] { SecCrate() });
            Eq(ExchangeSim.BayTaken(r, items).Count, 1, "暗格在別的容器裡：照樣算");

            // 沒有成交、null
            Eq(ExchangeSim.BayTaken(ExchangeSim.Run(items, new List<SimBarter>()), items).Count, 0, "沒有成交：空的");
            Eq(ExchangeSim.BayTaken(null, items).Count, 0, "結果是 null：空的");
            Eq(ExchangeSim.BayTaken(r, null).Count, 0, "清單是 null：空的");

            // 9. 三語照 csv 組出來的整行；只有一組時沒有分隔符
            var exHant = new List<(string, IEnumerable<string>)>
            {
                (SecBox, new[] { SecCard, SecCard, SecCard, "模組" }),
                ("熔爐", new[] { "模組", "模組" }),
            };
            Eq(PreviewText.BayWarning(hant, exHant),
                $"交易所今晚會從走私者暗格（改進）收走東西：{SecBox}{Z}裡的{Z}{SecCard}{Nb}×3、模組；熔爐{Z}裡的{Z}模組{Nb}×2", "整行（繁中）");
            var exHans = new List<(string, IEnumerable<string>)>
            {
                ("治安部物资箱", new[] { "一次性钥匙卡（治安）", "一次性钥匙卡（治安）", "一次性钥匙卡（治安）", "模组" }),
                ("熔炉", new[] { "模组", "模组" }),
            };
            Eq(PreviewText.BayWarning(hans, exHans), $"交易所今晚会从走私者暗格（改进）收走东西：治安部物资箱里的一次性钥匙卡（治安）{Nb}×3、模组；熔炉里的模组{Nb}×2", "整行（簡中）");
            var exEn = new List<(string, IEnumerable<string>)>
            {
                ("Security Department Supply Crate", new[] { "Disposable Keycard (Security)", "Disposable Keycard (Security)", "Disposable Keycard (Security)", "Module" }),
                ("Furnace", new[] { "Module", "Module" }),
            };
            Eq(PreviewText.BayWarning(en, exEn),
                $"Tonight the Exchange will take items from your Smuggler's Bay (Modified): in the Security Department Supply Crate, Disposable Keycard (Security){Nb}x3, Module; in the Furnace, Module{Nb}x2",
                "整行（英文）");
            Eq(PreviewText.BayWarning(en, exEn.Take(1)),
                $"Tonight the Exchange will take items from your Smuggler's Bay (Modified): in the Security Department Supply Crate, Disposable Keycard (Security){Nb}x3, Module",
                "整行（英文）：只有一組時沒有分隔符");
            Eq(PreviewText.BayWarning(hant, exHant.Skip(1)), $"交易所今晚會從走私者暗格（改進）收走東西：熔爐{Z}裡的{Z}模組{Nb}×2", "整行（繁中）：只有一組");
            Check(PreviewText.BayWarning(hant, new List<(string, IEnumerable<string>)>()) == null, "整行：沒有組就是 null");
            Check(PreviewText.BayWarning(hant, null) == null, "整行：null 就是 null");
            Check(PreviewText.BayWarning(hant, new List<(string, IEnumerable<string>)> { (SecBox, new string[0]) }) == null, "整行：組裡沒有東西就是 null");
            // 每種語言都組得出來（佔位符對得上、不丟例外），名稱都在裡面
            foreach (var lang in Tables.Keys.OrderBy(k => k, StringComparer.Ordinal))
            {
                var t = PreviewText.BayWarning(L(lang), exEn);
                Check(t != null && t.Contains("Security Department Supply Crate") && t.Contains("Furnace") && t.Contains("Module"), $"{lang}：暗格防呆的整行組得出來：{t}");
            }
        }

        // ── 地下交易所加次（Nightly Exchange Trades）──

        /// <summary>不斷行空白（U+00A0）：中日文的句子裡由 csv 與 PreviewText.Fill 放的。</summary>
        static readonly string Nb = ((char)0x00A0).ToString();
        const string SecCard = "一次性鑰匙卡（治安）";
        const string CmdCard = "一次性鑰匙卡（指揮）";

        /// <summary>加次 mod 的次數（常駐、促銷）；預設和它的一樣（1、3）。</summary>
        static NightlyTrades NT(int regular = 1, int promo = 3) => new NightlyTrades { Regular = regular, Promo = promo };

        /// <summary>標成本週促銷（遊戲裡由 ExchangeReader.AddPromos 標）。</summary>
        static SimBarter P(SimBarter b) { b.Promo = true; return b; }

        /// <summary>治安部物資箱（促銷，優先序 3）：治安鑰匙卡 ×3。</summary>
        static SimBarter SecCrate() => P(B("sec_crate_barter", 3, "治安部物資箱", Repeat(() => ById("sec_keycard", SecCard), 3)));

        /// <summary>指揮鑰匙卡那筆（常駐）：指揮鑰匙卡 ×1 → 隨機鑰匙卡 ×2（產出的寫法照 ExchangeReader.Add）。</summary>
        static SimBarter CmdBarter()
        {
            var b = B("commandKeycardBarter", 1, "隨機鑰匙卡" + Nb + "×2", ById("cmd_keycard", CmdCard));
            b.OutputFor = PreviewText.CountOutput(L("zh-Hant"), "隨機鑰匙卡", 2);
            return b;
        }

        static List<SimItem> N(string id, string name, int n) => Enumerable.Range(0, n).Select(_ => I(id, name)).ToList();

        /// <summary>
        /// 實機那三晚的交換清單（常駐照 activeBarter 的順序、本週促銷照 promotionalBarter 的順序：治安部物資箱、種子、免疫寧），
        /// 順序照 ExchangeReader.Barters（先常駐、再促銷）。
        /// </summary>
        static List<SimBarter> RealWeek() => new List<SimBarter>
        {
            Filter(), DreamDust(), CmdBarter(), Bullet(), Smuggler(),
            SecCrate(), P(Seed()), P(Immunivax()),
        };

        /// <summary>結果的摘要（比較兩次模擬是不是一樣用）。</summary>
        static string Sig(SimResult r) => string.Join(" | ",
            string.Join(",", r.Accepted.Select(a => $"{a.Barter.Id}:{Names(a.Taken)}:{Names(a.Surplus)}:{a.NoOutput}:{a.PuritySum}:{a.PurityAverage}")),
            string.Join(",", r.Partial.Select(p => $"{p.Barter.Id}:{Names(p.Taken)}:{string.Join("", p.Matched.Select(m => m ? 1 : 0))}")),
            Names(r.Cleared),
            r.StackBlocked.Count.ToString());

        /// <summary>
        /// 地下交易所加次有跑時的模擬與文字：
        /// 促銷先、常駐後、不看優先序；每筆最多換它的次數、不超過件數 ÷ 條件數（一疊卡算一件）；換完件數沒變少就停。
        /// 實機三晚的案例照 2026-11-29 的實機確認。
        /// </summary>
        static void Nightly()
        {
            NightlyNullSame();
            NightlyRealNights();
            NightlyOrder();
            NightlyCounts();
            NightlyStacks();
            NightlyContainers();
            NightlyText();
            NightlyIndicator();
            NightlyCsv();
            NightlyReview();
        }

        /// <summary>
        /// 規則是 null 時和以前一模一樣（Promo 也不看）：照原版的規則寫死期望值（優先序由大到小、每筆一晚最多一次、
        /// 成交後剩下符合條件的算多放、記在第一筆成交上），不帶參數與明寫 null 都要對。
        /// </summary>
        static void NightlyNullSame()
        {
            string R(string name, int n) => string.Join(",", Enumerable.Repeat(name, n));
            var inj8 = R("針", 8);
            var cases = new List<(string what, Func<List<SimItem>> items, Func<List<SimBarter>> barters, string expected)>
            {
                ("彈藥×4", () => new List<SimItem> { I("ammo_a"), I("ammo_b"), I("ammo_c"), I("newspaper"), I("ammo_d") }, () => new List<SimBarter> { Bullet() },
                    "bullet_barter:ammo_a,ammo_b:ammo_c,ammo_d:False:0:0 |  | ammo_c,newspaper,ammo_d | 0"),
                // 暗格（優先 10）先拿 8 支，免疫寧拿剩的 2 支；免疫寧標成促銷也不影響
                ("注射器×10", () => new[] { I("smuggler_bay") }.Concat(N("pink_injector", "針", 10)).ToList(), () => new List<SimBarter> { P(Immunivax()), Smuggler() },
                    $"smuggler_barter:smuggler_bay,{inj8}::False:0:0,immunivax_barter:針,針::False:0:0 |  |  | 0"),
                // 加強版（優先 4）先拿 4 瓶、一般夢塵拿 2 瓶，剩的 1 瓶記在先成交的加強版
                ("夢塵×7", () => N("dream_dust", "瓶", 7).Select(x => { x.Purity = 50; return x; }).ToList(), () => new List<SimBarter> { DreamDust(), P(ImprovedDreamDust()) },
                    $"improved_dream_dust_barter:{R("瓶", 4)}:瓶:False:0:50,dream_dust_barter:瓶,瓶::False:100:0 |  | 瓶 | 0"),
                ("治安卡×7", () => N("sec_keycard", SecCard, 7), () => new List<SimBarter> { SecCrate() },
                    $"sec_crate_barter:{R(SecCard, 3)}:{R(SecCard, 4)}:False:0:0 |  | {R(SecCard, 4)} | 0"),
                ("實機第一晚", () => new[] { I("smuggler_bay") }.Concat(N("pink_injector", "針", 8)).Concat(N("sec_keycard", SecCard, 7)).ToList(), RealWeek,
                    $"smuggler_barter:smuggler_bay,{inj8}::False:0:0,sec_crate_barter:{R(SecCard, 3)}:{R(SecCard, 4)}:False:0:0 |  | {R(SecCard, 4)} | 0"),
                ("一疊 3 張醫療卡（有載入）", () => Stack("med_keycard", MedCard, 3, true), () => new List<SimBarter> { MedCrate() },
                    $" | med_crate_barter:{R(MedCard, 3)}:1110 | {R(MedCard, 3)} | 0"),
            };
            foreach (var (what, items, barters, expected) in cases)
            {
                var a = ExchangeSim.Run(items(), barters());
                var b = ExchangeSim.Run(items(), barters(), null);
                Eq(Sig(a), expected, $"加次：規則不帶參數時照原版（{what}）");
                Eq(Sig(b), expected, $"加次：規則 null 時照原版（{what}）");
                Check(a.Nightly == null && b.Nightly == null && a.StackBlocked.Count == 0 && b.Exhausted.Count == 0, $"加次：規則 null 時沒有規則、沒有疊著換不到的（{what}）");
            }
            // 以前的寫法：每筆一晚最多一次，照優先序（暗格先拿注射器）
            var r = ExchangeSim.Run(new[] { I("smuggler_bay") }.Concat(N("pink_injector", "針", 10)).ToList(), new List<SimBarter> { P(Immunivax()), Smuggler() }, null);
            Eq(string.Join(",", Ids(r.Accepted)), "smuggler_barter,immunivax_barter", "加次：規則 null 時照優先序、Promo 不影響");
        }

        /// <summary>實機那三晚（促銷 3 次、常駐 1 次，本週促銷是治安部物資箱、種子、免疫寧）。</summary>
        static void NightlyRealNights()
        {
            // 第一晚：暗格 1＋注射器 8＋治安卡 7 → 治安部物資箱 2 次（剩 1 張）、免疫寧 3 次（剩 2 支）、走私者暗格湊不到
            var items = new[] { I("smuggler_bay", "暗格") }.Concat(N("pink_injector", "針", 8)).Concat(N("sec_keycard", SecCard, 7)).ToList();
            var r = ExchangeSim.Run(items, RealWeek(), NT());
            Eq(string.Join(",", Ids(r.Accepted)), "sec_crate_barter,sec_crate_barter,immunivax_barter,immunivax_barter,immunivax_barter", "實機第一晚：成交（促銷先）");
            Eq(string.Join(",", r.Partial.Select(p => p.Barter.Id)), "sec_crate_barter,smuggler_barter", "實機第一晚：差一點的是治安部物資箱與走私者暗格");
            Eq(string.Join(",", r.Partial[0].Matched), "True,False,False", "實機第一晚：治安部物資箱差一點 1/3");
            Eq(r.Partial[1].Matched.Count(m => m), 3, "實機第一晚：走私者暗格配到暗格＋2 支");
            Eq(string.Join(",", r.Cleared.Select(x => x.Id)), "smuggler_bay,pink_injector,pink_injector,sec_keycard", "實機第一晚：暗格、2 支、1 張被清掉");
            Check(ReferenceEquals(r.Cleared[1], items[7]) && ReferenceEquals(r.Cleared[2], items[8]), "實機第一晚：剩的是最後 2 支注射器");
            Eq(r.Surplus().Count, 0, "實機第一晚：沒有多放的（剩的都是差一點）");
            Eq(r.StackBlocked.Count, 0, "實機第一晚：沒有疊著換不到的");
            Check(ReferenceEquals(r.Nightly, null) == false && r.Nightly.Promo == 3, "實機第一晚：結果記著照哪個規則算");

            // 第二晚：暗格 1＋注射器 14 → 免疫寧 3 次（6 支）、走私者暗格 1 次（暗格＋8 支），什麼都不剩
            items = new[] { I("smuggler_bay", "暗格") }.Concat(N("pink_injector", "針", 14)).ToList();
            r = ExchangeSim.Run(items, RealWeek(), NT());
            Eq(string.Join(",", Ids(r.Accepted)), "immunivax_barter,immunivax_barter,immunivax_barter,smuggler_barter", "實機第二晚：免疫寧 3 次、走私者暗格 1 次");
            Eq(r.Accepted.Where(a => a.Barter.Id == "immunivax_barter").Sum(a => a.Taken.Count), 6, "實機第二晚：免疫寧拿 6 支");
            Eq(r.Accepted.Last().Taken.Count, 9, "實機第二晚：走私者暗格拿暗格＋8 支");
            Check(r.Cleared.Count == 0 && r.Partial.Count == 0 && r.Surplus().Count == 0, "實機第二晚：什麼都不剩");

            // 第三晚（Stackable Keycards 也裝）：一疊 3 張治安卡 → 不換，3 張被清掉
            r = ExchangeSim.Run(Stack("sec_keycard", SecCard, 3, true), RealWeek(), NT());
            Eq(r.Accepted.Count, 0, "實機第三晚：一疊 3 張治安卡不換");
            Eq(r.StackBlocked.Count, 1, "實機第三晚：疊著換不到一筆");
            Eq(r.StackBlocked[0].Barter.Id, "sec_crate_barter", "實機第三晚：疊著換不到的是治安部物資箱");
            Eq(r.StackBlocked[0].Items.Count, 3, "實機第三晚：疊著的 3 張");
            Eq(r.Cleared.Count, 3, "實機第三晚：3 張被清掉");
            Check(r.Partial.Count == 0 && r.Surplus().Count == 0, "實機第三晚：不算差一點、也不算多放");
        }

        /// <summary>順序：促銷先於常駐、不看優先序。</summary>
        static void NightlyOrder()
        {
            // 免疫寧（促銷、優先 1）先拿暗格要的注射器；原版是暗格（優先 10）先
            var items = new[] { I("smuggler_bay") }.Concat(N("pink_injector", "針", 10)).ToList();
            var r = ExchangeSim.Run(items, new List<SimBarter> { Smuggler(), P(Immunivax()) }, NT());
            Eq(string.Join(",", Ids(r.Accepted)), "immunivax_barter,immunivax_barter,immunivax_barter", "順序：免疫寧（促銷）先拿 6 支");
            Eq(string.Join(",", r.Partial.Select(p => p.Barter.Id)), "smuggler_barter", "順序：走私者暗格只剩暗格＋4 支，差一點");
            Eq(r.Partial[0].Matched.Count(m => m), 5, "順序：走私者暗格配到 5/9");
            // 同樣是常駐：照清單的順序，不看優先序
            var low = B("low", 1, "甲", ById("x"));
            var high = B("high", 9, "乙", ById("x"));
            r = ExchangeSim.Run(new[] { I("x") }, new List<SimBarter> { low, high }, NT());
            Eq(string.Join(",", Ids(r.Accepted)), "low", "順序：常駐照清單順序、不看優先序");
            r = ExchangeSim.Run(new[] { I("x") }, new List<SimBarter> { low, high });
            Eq(string.Join(",", Ids(r.Accepted)), "high", "順序：原版照優先序（對照）");
            // 促銷之間也照清單順序
            r = ExchangeSim.Run(new[] { I("x") }, new List<SimBarter> { P(B("p_low", 1, "甲", ById("x"))), P(B("p_high", 9, "乙", ById("x"))) }, NT());
            Eq(string.Join(",", Ids(r.Accepted)), "p_low", "順序：促銷照清單順序、不看優先序");
            // 加強版夢塵（促銷）先拿 4 瓶，一般夢塵（常駐）拿剩的 2 瓶
            var vials = Enumerable.Range(1, 6).Select(i => I("dream_dust", $"瓶{i}", purity: 50)).ToList();
            r = ExchangeSim.Run(vials, new List<SimBarter> { DreamDust(), P(ImprovedDreamDust()) }, NT());
            Eq(string.Join(",", Ids(r.Accepted)), "improved_dream_dust_barter,dream_dust_barter", "順序：加強版夢塵（促銷）先");
            Eq(Names(r.Accepted[0].Taken), "瓶1,瓶2,瓶3,瓶4", "順序：加強版拿前 4 瓶");
            Eq(Names(r.Accepted[1].Taken), "瓶5,瓶6", "順序：一般夢塵拿剩的 2 瓶");
        }

        /// <summary>次數：每筆最多換它的次數，次數用完剩的是多放；沒用完、湊不滿是差一點。</summary>
        static void NightlyCounts()
        {
            // 促銷 3 次：治安卡 10 張 → 換 3 次、多放 1 張（次數用完）
            var r = ExchangeSim.Run(N("sec_keycard", SecCard, 10), new List<SimBarter> { SecCrate() }, NT());
            Eq(r.Accepted.Count, 3, "次數：治安卡 10 張換 3 次");
            Check(r.Accepted.All(a => a.Taken.Count == 3), "次數：每次 3 張");
            Eq(r.Partial.Count, 0, "次數：治安卡 10 張沒有差一點（次數用完）");
            Eq(r.Surplus().Count, 1, "次數：治安卡 10 張多放 1 張");
            Eq(r.Accepted[0].Surplus.Count, 1, "次數：多放的記在那筆第一次成交上");
            Eq(r.Cleared.Count, 1, "次數：治安卡 10 張清掉 1 張");
            // 7 張 → 換 2 次、差一點 1/3
            r = ExchangeSim.Run(N("sec_keycard", SecCard, 7), new List<SimBarter> { SecCrate() }, NT());
            Eq(r.Accepted.Count, 2, "次數：治安卡 7 張換 2 次");
            Eq(r.Partial.Count, 1, "次數：治安卡 7 張差一點");
            Eq(string.Join(",", r.Partial[0].Matched), "True,False,False", "次數：治安卡 7 張差一點 1/3");
            Eq(r.Surplus().Count, 0, "次數：治安卡 7 張沒有多放");
            // 9 張 → 換 3 次，剛好
            r = ExchangeSim.Run(N("sec_keycard", SecCard, 9), new List<SimBarter> { SecCrate() }, NT());
            Check(r.Accepted.Count == 3 && r.Cleared.Count == 0 && r.Partial.Count == 0, "次數：治安卡 9 張換 3 次、什麼都不剩");
            // 常駐 1 次：彈藥 4 發 → 換 1 次、多放 2 發
            r = ExchangeSim.Run(N("ammo_10mm", "彈", 4), new List<SimBarter> { Bullet() }, NT(regular: 1));
            Check(r.Accepted.Count == 1 && r.Surplus().Count == 2, "次數：常駐 1 次，彈藥 4 發換 1 次、多放 2 發");
            // 常駐 2 次：換 2 次
            r = ExchangeSim.Run(N("ammo_10mm", "彈", 4), new List<SimBarter> { Bullet() }, NT(regular: 2));
            Check(r.Accepted.Count == 2 && r.Surplus().Count == 0 && r.Cleared.Count == 0, "次數：常駐 2 次，彈藥 4 發換 2 次");
            r = ExchangeSim.Run(N("ammo_10mm", "彈", 5), new List<SimBarter> { Bullet() }, NT(regular: 2));
            Check(r.Accepted.Count == 2 && r.Surplus().Count == 1 && r.Partial.Count == 0, "次數：常駐 2 次，彈藥 5 發換 2 次、多放 1 發");
            r = ExchangeSim.Run(N("ammo_10mm", "彈", 5), new List<SimBarter> { Bullet() }, NT(regular: 3));
            Check(r.Accepted.Count == 2 && r.Surplus().Count == 0 && r.Partial.Count == 1, "次數：常駐 3 次，彈藥 5 發換 2 次、差一點 1/2");
            // 常駐、促銷各用各的次數
            r = ExchangeSim.Run(N("ammo_10mm", "彈", 6).Concat(N("sec_keycard", SecCard, 9)).ToList(), new List<SimBarter> { Bullet(), SecCrate() }, NT(regular: 2, promo: 1));
            Eq(string.Join(",", Ids(r.Accepted)), "sec_crate_barter,bullet_barter,bullet_barter", "次數：促銷 1 次、常駐 2 次各用各的");
            // 不看遊戲的每晚上限（加次 mod 自己算次數；PerNight 0 照樣換）
            var zero = Bullet();
            zero.PerNight = 0;
            r = ExchangeSim.Run(N("ammo_10mm", "彈", 2), new List<SimBarter> { zero }, NT());
            Eq(r.Accepted.Count, 1, "次數：不看遊戲的每晚上限");
            // 夾在 1～20
            Eq(NightlyTrades.Clamp(0), 1, "次數：0 夾成 1");
            Eq(NightlyTrades.Clamp(-5), 1, "次數：負的夾成 1");
            Eq(NightlyTrades.Clamp(25), 20, "次數：25 夾成 20");
            Eq(NightlyTrades.Clamp(7), 7, "次數：7 照用");
            r = ExchangeSim.Run(N("ammo_10mm", "彈", 50), new List<SimBarter> { Bullet() }, NT(regular: 50));
            Check(r.Accepted.Count == 20 && r.Surplus().Count == 10, "次數：設 50 照 20 算（換 20 次、多放 10 發）");
            r = ExchangeSim.Run(N("ammo_10mm", "彈", 4), new List<SimBarter> { Bullet() }, NT(regular: 0));
            Eq(r.Accepted.Count, 1, "次數：設 0 照 1 算");
            Eq(new NightlyTrades().ToString(), "1/3", "次數：預設常駐 1、促銷 3");

            // 件數上限（混合條件：暗格＋8 支注射器，件數 ÷ 9）
            List<SimItem> Bays(int bays, int inj) =>
                Enumerable.Range(1, bays).Select(i => I("smuggler_bay", $"暗格{i}")).Concat(N("pink_injector", "針", inj)).ToList();
            r = ExchangeSim.Run(Bays(1, 8), new List<SimBarter> { Smuggler() }, NT(regular: 1));
            Eq(r.Accepted.Count, 1, "件數：暗格＋8 支換 1 次");
            r = ExchangeSim.Run(Bays(1, 7), new List<SimBarter> { Smuggler() }, NT(regular: 3));
            Check(r.Accepted.Count == 0 && r.Partial.Count == 1 && r.Partial[0].Matched.Count(m => m) == 8, "件數：暗格＋7 支不換、差一點 8/9");
            r = ExchangeSim.Run(Bays(1, 16), new List<SimBarter> { Smuggler() }, NT(regular: 2));
            Eq(r.Accepted.Count, 1, "件數：暗格 1＋16 支（17÷9＝1）換 1 次");
            Check(r.Partial.Count == 1 && !r.Partial[0].Matched[0] && r.Partial[0].Matched.Count(m => m) == 8, "件數：暗格 1＋16 支剩 8 支，差暗格");
            Eq(r.Surplus().Count, 0, "件數：暗格 1＋16 支剩的不是多放（次數沒用完）");
            r = ExchangeSim.Run(Bays(2, 16), new List<SimBarter> { Smuggler() }, NT(regular: 2));
            Check(r.Accepted.Count == 2 && r.Cleared.Count == 0, "件數：暗格 2＋16 支（18÷9＝2）換 2 次");
            Eq(Names(r.Accepted[1].Taken.Take(1)), "暗格2", "件數：第二次用第二個暗格");
            r = ExchangeSim.Run(Bays(2, 15), new List<SimBarter> { Smuggler() }, NT(regular: 2));
            Check(r.Accepted.Count == 1 && r.Partial.Count == 1 && r.Partial[0].Matched.Count(m => m) == 8, "件數：暗格 2＋15 支（17÷9＝1）換 1 次、差一點 8/9");
            r = ExchangeSim.Run(Bays(2, 16), new List<SimBarter> { Smuggler() }, NT(regular: 1));
            Check(r.Accepted.Count == 1 && r.Surplus().Count == 9, "件數：常駐 1 次時暗格 2＋16 支換 1 次、多放暗格＋8 支");
            Check(ExchangeSim.Run(Bays(5, 40), new List<SimBarter> { Smuggler() }, NT(regular: 3)).Accepted.Count == 3, "件數：次數比件數少時照次數");
        }

        /// <summary>和 Stackable Keycards 一起：加次 mod 把一疊算一件。</summary>
        static void NightlyStacks()
        {
            // 一疊 3 張治安卡：1÷3＝0 次，整筆跳過；疊著換不到、會被清掉
            var r = ExchangeSim.Run(Stack("sec_keycard", SecCard, 3, true), new List<SimBarter> { SecCrate() }, NT());
            Check(r.Accepted.Count == 0 && r.StackBlocked.Count == 1 && r.StackBlocked[0].Items.Count == 3, "疊卡：一疊 3 張治安卡換不到");
            Check(r.Partial.Count == 0 && r.Surplus().Count == 0 && r.Cleared.Count == 3, "疊卡：一疊 3 張治安卡不算差一點、多放，會被清掉");
            // 一疊 5 張：一樣換不到
            r = ExchangeSim.Run(Stack("sec_keycard", SecCard, 5, true), new List<SimBarter> { SecCrate() }, NT());
            Check(r.Accepted.Count == 0 && r.StackBlocked.Count == 1 && r.StackBlocked[0].Items.Count == 5 && r.Cleared.Count == 5, "疊卡：一疊 5 張治安卡換不到、5 張被清掉");
            // 一疊 2 張＋散的 1 張：件數 2÷3＝0，配得滿（疊的配兩個條件）→ 疊著換不到
            var items = Stack("sec_keycard", SecCard, 2, true);
            items.Add(I("sec_keycard", SecCard));
            r = ExchangeSim.Run(items, new List<SimBarter> { SecCrate() }, NT());
            Check(r.Accepted.Count == 0 && r.StackBlocked.Count == 1 && r.StackBlocked[0].Items.Count == 3, "疊卡：一疊 2 張＋散的 1 張換不到");
            // 3 張分開放：正常換
            r = ExchangeSim.Run(N("sec_keycard", SecCard, 3), new List<SimBarter> { SecCrate() }, NT());
            Check(r.Accepted.Count == 1 && r.StackBlocked.Count == 0 && r.Cleared.Count == 0, "疊卡：3 張分開放正常換");
            // 一疊 3 張指揮卡、常駐 1 次：換 1 次、多放 2 張
            r = ExchangeSim.Run(Stack("cmd_keycard", CmdCard, 3, true), new List<SimBarter> { CmdBarter() }, NT(regular: 1));
            Check(r.Accepted.Count == 1 && r.Surplus().Count == 2 && r.StackBlocked.Count == 0, "疊卡：一疊 3 張指揮卡、常駐 1 次：換 1 次、多放 2 張");
            // 常駐 3 次：換 1 次（換完件數還是 1，被防呆停住）、疊著換不到 2 張
            r = ExchangeSim.Run(Stack("cmd_keycard", CmdCard, 3, true), new List<SimBarter> { CmdBarter() }, NT(regular: 3));
            Eq(r.Accepted.Count, 1, "疊卡：一疊 3 張指揮卡、常駐 3 次：只換 1 次");
            Check(r.StackBlocked.Count == 1 && r.StackBlocked[0].Items.Count == 2, "疊卡：一疊 3 張指揮卡、常駐 3 次：疊著換不到 2 張");
            Check(r.Surplus().Count == 0 && r.Cleared.Count == 2, "疊卡：剩的 2 張不算多放、會被清掉");
            // 3 張指揮卡分開放、常駐 3 次：換 3 次
            r = ExchangeSim.Run(N("cmd_keycard", CmdCard, 3), new List<SimBarter> { CmdBarter() }, NT(regular: 3));
            Check(r.Accepted.Count == 3 && r.StackBlocked.Count == 0 && r.Cleared.Count == 0, "疊卡：3 張指揮卡分開放換 3 次");
            // 沒裝 Stackable Keycards（不拆）：一疊照原版算 1 張，差一點，不出現疊著換不到
            r = ExchangeSim.Run(Stack("sec_keycard", SecCard, 3, false), new List<SimBarter> { SecCrate() }, NT());
            Check(r.Accepted.Count == 0 && r.Partial.Count == 1 && r.StackBlocked.Count == 0 && r.Cleared.Count == 1, "疊卡：沒裝 Stackable Keycards 時一疊算 1 張、差一點");
            Eq(string.Join(",", r.Partial[0].Matched), "True,False,False", "疊卡：沒裝時差一點 1/3");
            // 放在走私者暗格（改進）裡的一疊：換不到，但不會被清掉
            var bay = I("smuggler_bay_mod", "走私者暗格（改進）", kept: true);
            items = new List<SimItem> { bay };
            items.AddRange(Stack("sec_keycard", SecCard, 3, true, parent: bay).Select(x => { x.Kept = true; return x; }));
            r = ExchangeSim.Run(items, new List<SimBarter> { SecCrate() }, NT());
            Check(r.StackBlocked.Count == 1 && r.Cleared.Count == 0, "疊卡：暗格（改進）裡的一疊換不到、但不會被清掉");
            // 拆出來的複本指向原本那張（件數用它去重）
            var stack = Stack("sec_keycard", SecCard, 3, true);
            Check(stack[0].Origin == null && ReferenceEquals(stack[1].Origin, stack[0]) && ReferenceEquals(stack[2].Origin, stack[0]), "疊卡：複本的 Origin 指向原本那張");
            // 和疊卡無關的情況一律不會出現疊著換不到
            var cases = new List<(List<SimItem> items, List<SimBarter> barters, NightlyTrades nt)>
            {
                (N("sec_keycard", SecCard, 7), new List<SimBarter> { SecCrate() }, NT()),
                (N("ammo_10mm", "彈", 5), new List<SimBarter> { Bullet() }, NT(regular: 3)),
                (new[] { I("smuggler_bay") }.Concat(N("pink_injector", "針", 17)).ToList(), RealWeek(), NT(regular: 5, promo: 5)),
                (N("dream_dust", "瓶", 9), new List<SimBarter> { DreamDust(), P(ImprovedDreamDust()) }, NT(regular: 4, promo: 4)),
                (N("cmd_keycard", CmdCard, 2), new List<SimBarter> { CmdBarter() }, NT(regular: 5)),
            };
            foreach (var (it, bs, nt) in cases)
                Eq(ExchangeSim.Run(it, bs, nt).StackBlocked.Count, 0, $"疊卡：沒有疊著的卡就沒有疊著換不到（{bs[0].Id}，{nt}）");
        }

        /// <summary>容器：收走的容器裡的東西跟著不見，後面的看不到（照 Containers 的風格）。</summary>
        static void NightlyContainers()
        {
            // 走私者暗格裡 10 支注射器（垃圾桶直接放的只有暗格）：免疫寧（促銷）先拿暗格裡的 6 支，走私者暗格只剩暗格＋4 支，差一點；都會被清掉
            var bay = I("smuggler_bay", "暗格");
            var items = new List<SimItem> { bay };
            items.AddRange(In(bay, "pink_injector", "針", 10));
            var r = ExchangeSim.Run(items, new List<SimBarter> { Smuggler(), P(Immunivax()) }, NT());
            Eq(string.Join(",", Ids(r.Accepted)), "immunivax_barter,immunivax_barter,immunivax_barter", "容器：免疫寧拿暗格裡的 6 支");
            Eq(Names(r.Accepted.SelectMany(a => a.Taken)), "針1,針2,針3,針4,針5,針6", "容器：照垃圾桶的順序拿");
            Check(r.Partial.Count == 1 && r.Partial[0].Barter.Id == "smuggler_barter" && r.Partial[0].Matched.Count(m => m) == 5, "容器：走私者暗格差一點 5/9");
            Eq(Names(r.Cleared), "暗格,針7,針8,針9,針10", "容器：暗格和剩的 4 支會被清掉");
            Eq(r.Surplus().Count, 0, "容器：剩的是差一點，不是多放");
            // 原版（對照）：暗格先拿暗格＋8 支，剩的 2 支跟著暗格不見、是走私者暗格多放的
            r = ExchangeSim.Run(items, new List<SimBarter> { Smuggler(), P(Immunivax()) });
            Eq(string.Join(",", Ids(r.Accepted)), "smuggler_barter", "容器（原版）：只有走私者暗格成交");
            Eq(Names(r.Surplus()), "針9,針10", "容器（原版）：剩的 2 支是多放的");
            // 暗格裡 16 支：免疫寧 6 支、走私者暗格拿暗格＋8 支，剩的 2 支跟著暗格不見
            items = new List<SimItem> { bay };
            items.AddRange(In(bay, "pink_injector", "針", 16));
            r = ExchangeSim.Run(items, new List<SimBarter> { Smuggler(), P(Immunivax()) }, NT());
            Eq(string.Join(",", Ids(r.Accepted)), "immunivax_barter,immunivax_barter,immunivax_barter,smuggler_barter", "容器：暗格裡 16 支，兩筆都成交");
            Eq(Names(r.Cleared), "針15,針16", "容器：剩的 2 支跟著暗格不見");
            Eq(Names(r.Accepted.Last().Surplus), "針15,針16", "容器：跟著暗格不見的算帶走它的那筆多放的");
            // 促銷收走的容器裡的東西，後面的常駐看不到：背包（測試用的促銷收背包）裡 2 發彈藥，彈藥那筆換不到
            var bag = I("backpack", "背包");
            items = new List<SimItem> { bag };
            items.AddRange(In(bag, "ammo_10mm", "彈", 2));
            r = ExchangeSim.Run(items, new List<SimBarter> { Bullet(), P(B("bag_barter", 0, "測試產出", ById("backpack"))) }, NT());
            Eq(string.Join(",", Ids(r.Accepted)), "bag_barter", "容器：促銷先收走背包，彈藥那筆看不到裡面的彈藥");
            Eq(Names(r.Cleared), "彈1,彈2", "容器：背包裡的彈藥跟著不見");
            Eq(r.Surplus().Count, 0, "容器：背包裡的彈藥不是收背包那筆的條件，不算多放");
            // 原版（對照）：彈藥那筆優先序高，先收走背包裡的彈藥
            r = ExchangeSim.Run(items, new List<SimBarter> { Bullet(), P(B("bag_barter", 0, "測試產出", ById("backpack"))) });
            Eq(string.Join(",", Ids(r.Accepted)), "bullet_barter,bag_barter", "容器（原版）：彈藥先換、背包再被收走");
            // 種子包（自己也算一顆）裡 9 顆、促銷 3 次：收走包＋4 顆，剩的 5 顆跟著包不見，件數變 0 就停
            var pack = I("seed_pack", "種子包");
            items = new List<SimItem> { pack };
            items.AddRange(In(pack, "seed_berry", "種", 9));
            r = ExchangeSim.Run(items, new List<SimBarter> { P(Seed()) }, NT());
            Eq(r.Accepted.Count, 1, "容器：種子包被收走後只換 1 次");
            Check(r.Partial.Count == 0 && r.Cleared.Count == 5, "容器：種子包裡剩的 5 顆跟著不見");
        }

        /// <summary>提示與提醒的字：繁中、英文各驗一次。</summary>
        static void NightlyText()
        {
            var s = L("zh-Hant");
            var en = L("en");
            string Text(Strings ss, SimResult r) => string.Join("|", PreviewText.Tooltip(ss, new PreviewInput { JanitorialOn = true, Result = r }).Select(l => l.Text));
            string Tones(Strings ss, SimResult r) => string.Join(",", PreviewText.Tooltip(ss, new PreviewInput { JanitorialOn = true, Result = r }).Select(l => l.Tone));
            var arrow = $"{Nb}→{Nb}";

            // 同一筆換好幾次合併成一行：收走的合併計數、產出 ×次數
            var r = ExchangeSim.Run(N("sec_keycard", SecCard, 6), new List<SimBarter> { SecCrate() }, NT());
            Eq(Text(s, r), $"地下交易所・今晚|{SecCard}{Nb}×6{arrow}治安部物資箱{Nb}×2", "文字：換 2 次合併成一行（×6 → ×2）");
            Eq(Tones(s, r), "Header,Good", "文字：合併的那行是綠色");
            var enCrate = P(B("sec_crate_barter", 3, "Security Department Supply Crate", Repeat(() => ById("sec_keycard", "Disposable Keycard (Security)"), 3)));
            r = ExchangeSim.Run(N("sec_keycard", "Disposable Keycard (Security)", 6), new List<SimBarter> { enCrate }, NT());
            Eq(Text(en, r), $"Underground Exchange · tonight|Disposable Keycard (Security){Nb}x6 for Security Department Supply Crate{Nb}x2", "文字（英文）：換 2 次合併成一行");
            // 只換一次的照舊（不加 ×1）
            r = ExchangeSim.Run(N("sec_keycard", SecCard, 3), new List<SimBarter> { SecCrate() }, NT());
            Eq(Text(s, r), $"地下交易所・今晚|{SecCard}{Nb}×3{arrow}治安部物資箱", "文字：只換一次照舊");
            // 一次給 2 張的那筆：換 3 次寫總張數
            r = ExchangeSim.Run(N("cmd_keycard", CmdCard, 3), new List<SimBarter> { CmdBarter() }, NT(regular: 3));
            Eq(Text(s, r), $"地下交易所・今晚|{CmdCard}{Nb}×3{arrow}隨機鑰匙卡{Nb}×6", "文字：指揮鑰匙卡換 3 次寫隨機鑰匙卡 ×6");
            Eq(PreviewText.OutputTimes(s, CmdBarter(), 1), "隨機鑰匙卡" + Nb + "×2", "文字：指揮鑰匙卡換 1 次照 Output");

            // 加強版夢塵換好幾次：括號寫最低的平均
            List<SimItem> Vials(params double[] p) => p.Select(x => I("dream_dust", "一小瓶「夢塵」", purity: x)).ToList();
            var improved = new List<SimBarter> { P(ImprovedDreamDust()) };
            r = ExchangeSim.Run(Vials(72, 72, 72, 72, 52, 52, 52, 52), improved, NT());
            Eq(Text(s, r), $"地下交易所・今晚|一小瓶「夢塵」{Nb}×8{arrow}隨機醫療用品{Nb}×2（平均純度最低{Nb}52，60{Nb}以上更好）", "文字：加強版夢塵換 2 次寫最低的平均");
            Eq(Text(en, r).Split('|')[1], $"一小瓶「夢塵」{Nb}x8 for 隨機醫療用品{Nb}x2 (lowest average purity 52, 60+ is better)", "文字（英文）：加強版夢塵最低的平均");
            r = ExchangeSim.Run(Vials(99, 99, 99, 99, 99, 100, 99, 99), improved, NT());
            Eq(Text(s, r).Split('|')[1], $"一小瓶「夢塵」{Nb}×8{arrow}隨機醫療用品{Nb}×2（平均純度最低{Nb}99，最高級）", "文字：加強版夢塵最低的也是最高級");
            Eq(Text(en, r).Split('|')[1], $"一小瓶「夢塵」{Nb}x8 for 隨機醫療用品{Nb}x2 (lowest average purity 99, top tier)", "文字（英文）：加強版夢塵最高級");
            r = ExchangeSim.Run(Vials(85, 85, 85, 85, 79.75, 79.75, 79.75, 79.75), improved, NT());
            Eq(Text(s, r).Split('|')[1], $"一小瓶「夢塵」{Nb}×8{arrow}隨機醫療用品{Nb}×2（平均純度最低{Nb}79，80{Nb}以上更好）", "文字：加強版夢塵最低的平均捨去小數");

            // 普通夢塵換好幾次：括號寫最低的合計
            var dust = new List<SimBarter> { DreamDust() };
            r = ExchangeSim.Run(Vials(50, 50, 70, 70, 65, 65), dust, NT(regular: 3));
            Eq(Text(s, r), $"地下交易所・今晚|一小瓶「夢塵」{Nb}×6{arrow}隨機合法商品{Nb}×3（純度合計最低{Nb}100，120{Nb}以上更好）", "文字：普通夢塵換 3 次寫最低的合計");
            Eq(Text(en, r).Split('|')[1], $"一小瓶「夢塵」{Nb}x6 for 隨機合法商品{Nb}x3 (lowest total purity 100, 120+ is better)", "文字（英文）：普通夢塵最低的合計");
            r = ExchangeSim.Run(Vials(60, 60, 65, 65), dust, NT(regular: 2));
            Eq(Text(s, r).Split('|')[1], $"一小瓶「夢塵」{Nb}×4{arrow}隨機合法商品{Nb}×2（純度合計最低{Nb}120，最高級）", "文字：普通夢塵最低的也是最高級");
            Eq(Text(en, r).Split('|')[1], $"一小瓶「夢塵」{Nb}x4 for 隨機合法商品{Nb}x2 (lowest total purity 120, top tier)", "文字（英文）：普通夢塵最高級");
            // 有一次純度不夠：換得到的那幾次一行綠字，不夠的那次另外一行橘字（只有一次照舊的寫法）
            r = ExchangeSim.Run(Vials(20, 20, 50, 50, 40, 40), dust, NT(regular: 3));
            Eq(Text(s, r), $"地下交易所・今晚|一小瓶「夢塵」{Nb}×4{arrow}隨機合法商品{Nb}×2（純度合計最低{Nb}80，120{Nb}以上更好）|一小瓶「夢塵」{Nb}×2：純度合計{Nb}40，不到{Nb}60，會被收走但換不到東西",
                "文字：普通夢塵有一次純度不夠");
            Eq(Tones(s, r), "Header,Good,Warn", "文字：純度不夠那行是橘色");
            // 兩次純度不夠、一次換得到：換得到的只有一次照單次的寫法；不夠的寫最低的合計
            r = ExchangeSim.Run(Vials(20, 20, 25, 25, 50, 50), dust, NT(regular: 3));
            Eq(Text(s, r), $"地下交易所・今晚|一小瓶「夢塵」{Nb}×2{arrow}隨機合法商品（純度合計{Nb}100，120{Nb}以上更好）|一小瓶「夢塵」{Nb}×4：純度合計最低{Nb}40，不到{Nb}60，會被收走但換不到東西",
                "文字：普通夢塵有兩次純度不夠");
            Eq(Text(en, r).Split('|')[2], $"一小瓶「夢塵」{Nb}x4: lowest total purity 40 is below 60: taken, nothing given", "文字（英文）：兩次純度不夠");
            // 全部純度不夠：只有橘字那行，沒有「沒有可換的」
            r = ExchangeSim.Run(Vials(20, 20, 25, 25), dust, NT(regular: 2));
            Eq(Text(s, r), $"地下交易所・今晚|一小瓶「夢塵」{Nb}×4：純度合計最低{Nb}40，不到{Nb}60，會被收走但換不到東西", "文字：普通夢塵全部純度不夠");
            Eq(Tones(s, r), "Header,Warn", "文字：全部純度不夠只有橘字");

            // 多放的：裝了加次 mod 寫「次數用完」；沒裝照舊
            var ammo = new[] { I("ammo_a", "甲彈"), I("ammo_b", "甲彈"), I("ammo_c", "乙彈") };
            r = ExchangeSim.Run(ammo, new List<SimBarter> { Bullet() }, NT());
            Eq(Text(s, r), $"地下交易所・今晚|甲彈{Nb}×2{arrow}隨機食物|多放的{Z}乙彈{Z}會被清掉（次數用完）", "文字：多放的（次數用完）");
            Eq(Text(en, r).Split('|')[2], "Extra 乙彈 will be cleared (no trades left)", "文字（英文）：多放的（no trades left）");
            r = ExchangeSim.Run(ammo, new List<SimBarter> { Bullet() });
            Eq(Text(s, r).Split('|')[2], $"多放的{Z}乙彈{Z}會被清掉（每晚只換一次）", "文字：沒裝照舊（每晚只換一次）");
            // 疊著換不到的會被清掉，但已經有自己那行，值錢的那行不重複列

            // 本週促銷的標題：裝了寫每晚的次數
            var week = new List<SimBarter> { SecCrate() };
            var weekEn = new List<SimBarter> { enCrate };
            r = ExchangeSim.Run(N("ammo_10mm", "彈", 2), new List<SimBarter> { Bullet() }, NT(promo: 3));
            var full = PreviewText.TooltipFull(s, new PreviewInput { JanitorialOn = true, Result = r }, week);
            Check(full.Any(l => l.Tone == Tone.Header && l.Text == $"本週促銷（每晚{Nb}3{Nb}次）"), "文字：本週促銷（每晚 3 次）");
            full = PreviewText.TooltipFull(en, new PreviewInput { JanitorialOn = true, Result = r }, weekEn);
            Check(full.Any(l => l.Tone == Tone.Header && l.Text == "This week's promotions (3 per night)"), "文字（英文）：This week's promotions (3 per night)");
            r = ExchangeSim.Run(N("ammo_10mm", "彈", 2), new List<SimBarter> { Bullet() }, NT(promo: 5));
            full = PreviewText.TooltipFull(s, new PreviewInput { JanitorialOn = true, Result = r }, week);
            Check(full.Any(l => l.Text == $"本週促銷（每晚{Nb}5{Nb}次）"), "文字：本週促銷照設定的次數");
            r = ExchangeSim.Run(N("ammo_10mm", "彈", 2), new List<SimBarter> { Bullet() });
            full = PreviewText.TooltipFull(s, new PreviewInput { JanitorialOn = true, Result = r }, week);
            Check(full.Any(l => l.Text == "本週促銷") && !full.Any(l => l.Text.StartsWith("本週促銷（")), "文字：沒裝照舊（本週促銷）");
            Eq(PreviewText.Promos(s, week, NT(promo: 25))[0].Text, $"本週促銷（每晚{Nb}20{Nb}次）", "文字：本週促銷的次數也夾在 20");
            Eq(PreviewText.Promos(s, week)[0].Text, "本週促銷", "文字：Promos 不給規則照舊");

            // 疊著換不到：每筆一行橘字；值錢的那行不重複列它們
            var secStack = Stack("sec_keycard", SecCard, 3, true);
            foreach (var x in secStack) x.Value = 30;
            r = ExchangeSim.Run(secStack, new List<SimBarter> { SecCrate() }, NT());
            Eq(Text(s, r), $"地下交易所・今晚|沒有可換的|疊著的{Z}{SecCard}{Nb}×3{Nb}換不到（拆開再放）", "文字：疊著換不到（值錢也不重複列）");
            Eq(Tones(s, r), "Header,Normal,Warn", "文字：疊著換不到是橘色");
            r = ExchangeSim.Run(Stack("sec_keycard", "Disposable Keycard (Security)", 3, true), new List<SimBarter> { enCrate }, NT());
            Eq(Text(en, r).Split('|')[2], $"Stacked Disposable Keycard (Security){Nb}x3 can't be traded (unstack them first)", "文字（英文）：疊著換不到");
            r = ExchangeSim.Run(Stack("cmd_keycard", CmdCard, 3, true), new List<SimBarter> { CmdBarter() }, NT(regular: 3));
            Eq(Text(s, r), $"地下交易所・今晚|{CmdCard}{arrow}隨機鑰匙卡{Nb}×2|疊著的{Z}{CmdCard}{Nb}×2{Nb}換不到（拆開再放）", "文字：一疊指揮卡換 1 次、剩的疊著換不到");
            // 沒用清潔服務時灰色
            var off = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = false, Result = r });
            Check(off.Where(l => l.Text.StartsWith("疊著的")).All(l => l.Tone == Tone.Dim), "文字：沒用清潔服務時疊著換不到也變灰");

            // 結束一天的提醒：換來的 → 多放的 → 疊著的，第二句以後「也會」
            var sec3 = new[] { SecCard, SecCard, SecCard };
            Eq(PreviewText.Reminder(s, new[] { "治安部物資箱" }, new[] { "彈藥", "彈藥" }, sec3, true),
                $"交易所換來的{Z}治安部物資箱{Z}還在垃圾桶裡，今晚會被清掉\n多放的{Z}彈藥{Nb}×2{Nb}今晚也會被清掉（次數用完）\n疊著的{Z}{SecCard}{Nb}×3{Nb}今晚也會被清掉（拆開再放）",
                "提醒：三種都有");
            Eq(PreviewText.Reminder(s, new string[0], new[] { "彈藥", "彈藥" }, sec3, true),
                $"多放的{Z}彈藥{Nb}×2{Nb}今晚會被清掉（次數用完）\n疊著的{Z}{SecCard}{Nb}×3{Nb}今晚也會被清掉（拆開再放）", "提醒：多放的＋疊著的");
            Eq(PreviewText.Reminder(s, new[] { "治安部物資箱" }, null, sec3, true),
                $"交易所換來的{Z}治安部物資箱{Z}還在垃圾桶裡，今晚會被清掉\n疊著的{Z}{SecCard}{Nb}×3{Nb}今晚也會被清掉（拆開再放）", "提醒：換來的＋疊著的");
            Eq(PreviewText.Reminder(s, null, null, sec3, true), $"疊著的{Z}{SecCard}{Nb}×3{Nb}今晚會被清掉（拆開再放）", "提醒：只有疊著的");
            Eq(PreviewText.Reminder(s, new string[0], new[] { "彈藥", "彈藥" }, null, true), $"多放的{Z}彈藥{Nb}×2{Nb}今晚會被清掉（次數用完）", "提醒：裝了加次 mod 只有多放的");
            Eq(PreviewText.Reminder(s, new[] { "治安部物資箱" }, new[] { "彈藥" }, new string[0], true),
                $"交易所換來的{Z}治安部物資箱{Z}還在垃圾桶裡，今晚會被清掉\n多放的{Z}彈藥{Z}今晚也會被清掉（次數用完）", "提醒：裝了加次 mod，換來的＋多放的");
            Eq(PreviewText.Reminder(s, new string[0], new[] { "彈藥", "彈藥" }), $"多放的{Z}彈藥{Nb}×2{Nb}今晚會被清掉（每晚只換一次）", "提醒：沒裝照舊");
            Check(PreviewText.Reminder(s, null, null, new string[0], true) == null, "提醒：都沒有就是 null");
            var enCard = "Disposable Keycard (Security)";
            Eq(PreviewText.Reminder(en, new[] { "Security Department Supply Crate" }, new[] { "Ammo", "Ammo" }, new[] { enCard, enCard, enCard }, true),
                $"Exchange items left in the trash can will be cleared tonight: Security Department Supply Crate\nExtra Ammo{Nb}x2 will also be cleared tonight (no trades left)\nStacked {enCard}{Nb}x3 will also be cleared tonight (unstack them first)",
                "提醒（英文）：三種都有");
            Eq(PreviewText.Reminder(en, null, null, new[] { enCard }, true), $"Stacked {enCard} will be cleared tonight (unstack them first)", "提醒（英文）：只有疊著的");
            Eq(PreviewText.Reminder(en, null, new[] { "Ammo" }, null, true), "Extra Ammo will be cleared tonight (no trades left)", "提醒（英文）：裝了加次 mod 只有多放的");

            // 簡中也接得上
            var hans = L("zh");
            Eq(hans.SurplusLineNightly, "多放的{0}会被清掉（次数用完）", "簡中：多放的（次數用完）");
            Eq(hans.PromoHeaderNightly, $"本周促销（每晚{Nb}{{0}}{Nb}次）", "簡中：本週促銷的標題");
            Eq(hans.StackedBlocked, "叠着的{0}换不到（拆开再放）", "簡中：疊著換不到");
        }

        /// <summary>紙條：多次成交時「可交易／多放了」的判斷；只有疊著換不到時是無交易。</summary>
        static void NightlyIndicator()
        {
            var r = ExchangeSim.Run(N("ammo_10mm", "彈", 4), new List<SimBarter> { Bullet() }, NT(regular: 2));
            Check(IndicatorLogic.AnyReady(r) && !IndicatorLogic.AnySurplus(r), "紙條：換 2 次剛好是可交易、沒有多放");
            r = ExchangeSim.Run(N("ammo_10mm", "彈", 5), new List<SimBarter> { Bullet() }, NT(regular: 2));
            Check(IndicatorLogic.AnyReady(r) && IndicatorLogic.AnySurplus(r), "紙條：換 2 次還剩 1 發是多放了");
            r = ExchangeSim.Run(N("ammo_10mm", "彈", 5), new List<SimBarter> { Bullet() }, NT(regular: 3));
            Check(IndicatorLogic.AnyReady(r) && !IndicatorLogic.AnySurplus(r), "紙條：次數沒用完、剩的是差一點，不算多放了");
            // 夢塵換兩次、第一次純度不夠、第二次換得到，再多一瓶：多放的記在第一次（純度不夠）上，照樣亮多放了
            r = ExchangeSim.Run(new[] { 10.0, 10, 50, 50, 50 }.Select(p => I("dream_dust", "瓶", purity: p)).ToList(), new List<SimBarter> { DreamDust() }, NT(regular: 2));
            Check(r.Accepted.Count == 2 && r.Accepted[0].NoOutput && !r.Accepted[1].NoOutput, "紙條：夢塵第一次純度不夠、第二次換得到");
            Check(r.Accepted[0].Surplus.Count == 1, "紙條：多放的那瓶記在第一次上");
            Check(IndicatorLogic.AnyReady(r) && IndicatorLogic.AnySurplus(r), "紙條：同一筆有換得到的那次，多放了照亮");
            // 兩次都純度不夠：不算可交易、也不亮多放了
            r = ExchangeSim.Run(new[] { 10.0, 10, 10, 10, 10 }.Select(p => I("dream_dust", "瓶", purity: p)).ToList(), new List<SimBarter> { DreamDust() }, NT(regular: 2));
            Check(!IndicatorLogic.AnyReady(r) && !IndicatorLogic.AnySurplus(r), "紙條：夢塵全部純度不夠，不算可交易、不亮多放了");
            // 只有疊著換不到：無交易
            r = ExchangeSim.Run(Stack("sec_keycard", SecCard, 3, true), new List<SimBarter> { SecCrate() }, NT());
            Check(!IndicatorLogic.AnyReady(r) && !IndicatorLogic.AnySurplus(r), "紙條：只有疊著換不到時不是可交易、不是多放了");
            Eq(IndicatorLogic.Decide(true, false, false, IndicatorLogic.AnyReady(r), IndicatorLogic.AnySurplus(r)), IndicatorState.None, "紙條：只有疊著換不到時是無交易");
            // 一疊指揮卡換 1 次、剩的疊著換不到：可交易，不是多放了
            r = ExchangeSim.Run(Stack("cmd_keycard", CmdCard, 3, true), new List<SimBarter> { CmdBarter() }, NT(regular: 3));
            Check(IndicatorLogic.AnyReady(r) && !IndicatorLogic.AnySurplus(r), "紙條：一疊指揮卡換 1 次、剩的疊著換不到：可交易");
            r = ExchangeSim.Run(Stack("cmd_keycard", CmdCard, 3, true), new List<SimBarter> { CmdBarter() }, NT(regular: 1));
            Check(IndicatorLogic.AnyReady(r) && IndicatorLogic.AnySurplus(r), "紙條：一疊指揮卡、常駐 1 次：多放了");
        }

        /// <summary>9 種語言的 csv 都有新的 key。</summary>
        static void NightlyCsv()
        {
            string[] keys =
            {
                "tip.surplus_nightly", "remind.surplus_nightly", "remind.surplus_also_nightly", "tip.stacked_blocked", "remind.stacked_blocked",
                "remind.stacked_blocked_also", "tip.promo_header_nightly", "tip.purity_avg_min_next", "tip.purity_avg_min_max",
                "tip.purity_sum_min_next", "tip.purity_sum_min_max", "tip.purity_fail_min",
            };
            foreach (var lang in new[] { "en", "zh", "zh-Hant", "ru", "de", "ja", "fr", "es", "pl" })
            {
                Check(Tables.TryGetValue(lang, out var tb), $"csv：有 {lang}.csv");
                if (tb == null) continue;
                foreach (var k in keys)
                    Check(tb.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v), $"csv：{lang} 有 {k}");
                // 設定說明拿掉了「每晚只換一次」那部分
                Check(tb.TryGetValue("cfg.reminder_tip", out var tip) && !tip.Contains("一次") && !tip.Contains("one trade") && !tip.Contains("1回")
                    && !tip.Contains("einmal") && !tip.Contains("un échange par") && !tip.Contains("un intercambio por") && !tip.Contains("jedną wymianę") && !tip.Contains("одного обмена"),
                    $"csv：{lang} 的 cfg.reminder_tip 拿掉了每晚一次");
            }
            Check(Tables["es"]["cfg.list_warning_tip"].Contains("en la directiva del mercado clandestino"), "csv：西文 cfg.list_warning_tip 句中的遊戲名詞改小寫");
            // 2.8.0 補上差一點的
            Eq(L("en").CfgReminderTip, "On the End of Day screen, warn when the Janitorial Service will clear items from the Exchange still in the trash can, extra items the Exchange won't take, or items from incomplete trades", "csv：英文 cfg.reminder_tip");
            Check(L("en").SurplusLineNightly.All(c => c < 128) && L("en").StackedBlocked.All(c => c < 128) && L("en").PromoHeaderNightly.All(c => c < 128),
                "csv：英文的新字串只用 ASCII（正式版英文字型缺符號）");
        }

        /// <summary>
        /// 審查後的修正：照加次 mod 的規則時，多放的只算給用完次數的那幾筆（SimResult.Exhausted）；
        /// 拾荒者信物換好幾次寫總數；夜間報告同一筆沒留下東西的合成一句；同一筆既成交又差一點的提示。
        /// </summary>
        static void NightlyReview()
        {
            var s = L("zh-Hant");
            var en = L("en");
            string Text(Strings ss, SimResult r) => string.Join("|", PreviewText.Tooltip(ss, new PreviewInput { JanitorialOn = true, Result = r }).Select(l => l.Text));
            string Tones(SimResult r) => string.Join(",", PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = r }).Select(l => l.Tone));
            IndicatorState Note(SimResult r) => IndicatorLogic.Decide(true, false, false, IndicatorLogic.AnyReady(r), IndicatorLogic.AnySurplus(r));
            var arrow = $"{Nb}→{Nb}";

            // A：常駐 2 次，走私者暗格 1＋注射器 20 → 換 1 次（第二次沒暗格），差一點配到 8 支，另外 4 支不是多放（只用了 1/2 次）
            var items = new[] { I("smuggler_bay", "暗格") }.Concat(N("pink_injector", "針", 20)).ToList();
            var r = ExchangeSim.Run(items, new List<SimBarter> { Smuggler() }, NT(regular: 2));
            Eq(r.Accepted.Count, 1, "沒用完次數 A：走私者暗格換 1 次");
            Check(r.Partial.Count == 1 && !r.Partial[0].Matched[0] && r.Partial[0].Taken.Count == 8, "沒用完次數 A：差一點（缺暗格、配到 8 支）");
            Eq(r.Cleared.Count, 12, "沒用完次數 A：剩 12 支會被清掉");
            Eq(r.Surplus().Count, 0, "沒用完次數 A：剩的不算多放");
            Check(!r.Exhausted.Contains(r.Accepted[0].Barter), "沒用完次數 A：不算用完次數");
            Eq(Note(r), IndicatorState.Ready, "沒用完次數 A：紙條是可交易、不是多放了");
            Eq(Text(s, r), $"地下交易所・今晚|暗格、針{Nb}×8{arrow}走私者暗格（改進）＋隨機附贈|smuggler_bay{Nb}0/1、pink_injector{Nb}8/8（還差{Nb}1{Nb}個{arrow}走私者暗格（改進）＋隨機附贈）|差一點的{Z}針{Nb}×8{Nb}會被清掉",
                "沒用完次數 A：提示沒有「次數用完」");
            // 對照：常駐 1 次時剩的 12 支是多放的（次數用完）
            r = ExchangeSim.Run(items, new List<SimBarter> { Smuggler() }, NT(regular: 1));
            Check(r.Surplus().Count == 12 && r.Exhausted.Count == 1, "沒用完次數 A（對照）：常駐 1 次時剩的 12 支是多放的");
            Eq(Note(r), IndicatorState.Surplus, "沒用完次數 A（對照）：紙條是多放了");

            // B：促銷 3 次，一包營養果種子（包裡 9 顆）→ 換 1 次（包＋4 顆），剩 5 顆跟著包不見，不是多放（只用了 1/3 次）
            var pack = I("seed_pack", "種子包");
            items = new List<SimItem> { pack };
            items.AddRange(In(pack, "seed_berry", "種", 9));
            r = ExchangeSim.Run(items, new List<SimBarter> { P(Seed()) }, NT());
            Eq(r.Accepted.Count, 1, "沒用完次數 B：種子換 1 次");
            Eq(Names(r.Cleared), "種5,種6,種7,種8,種9", "沒用完次數 B：剩 5 顆跟著包不見");
            Eq(r.Surplus().Count, 0, "沒用完次數 B：跟著包不見的不算多放");
            Eq(Note(r), IndicatorState.Ready, "沒用完次數 B：紙條是可交易");
            Eq(Text(s, r), $"地下交易所・今晚|種子包、種1、種2、種3、種4{arrow}能量電池", "沒用完次數 B：提示沒有「次數用完」");
            // 對照：促銷 1 次時跟著包不見的 5 顆是種子那筆多放的
            r = ExchangeSim.Run(items, new List<SimBarter> { P(Seed()) }, NT(promo: 1));
            Eq(r.Accepted[0].Surplus.Count, 5, "沒用完次數 B（對照）：促銷 1 次時跟著包不見的是多放的");
            // 原版照舊（每晚一次，成交了就算用完）
            r = ExchangeSim.Run(items, new List<SimBarter> { Seed() });
            Eq(r.Accepted[0].Surplus.Count, 5, "沒用完次數 B（原版）：跟著包不見的是多放的");

            // 條件重疊：沒用完次數的那筆（甲，促銷 3 次，要 y＋x）先成交，用完次數的那筆（乙，常駐 1 次，要 x）後成交，
            // 剩的 x 兩筆都符合：多放歸給用完次數的乙，不是先成交的甲
            var both = new List<SimBarter> { B("x_barter", 1, "乙", ById("x")), P(B("xy_barter", 1, "甲", ById("y"), ById("x"))) };
            r = ExchangeSim.Run(new[] { I("y", "y"), I("x", "x1"), I("x", "x2"), I("x", "x3") }, both, NT(regular: 1, promo: 3));
            Eq(string.Join(",", Ids(r.Accepted)), "xy_barter,x_barter", "條件重疊：甲先換 1 次、乙換 1 次");
            Eq(Names(r.Accepted[1].Taken), "x2", "條件重疊：乙拿走甲差一點配到的那個");
            Check(r.Accepted[0].Surplus.Count == 0 && Names(r.Accepted[1].Surplus) == "x3", "條件重疊：剩的 x3 是用完次數的乙多放的");
            Check(!r.Exhausted.Contains(both[1]) && r.Exhausted.Contains(both[0]), "條件重疊：只有乙用完次數");
            // 兩筆都沒用完：不算多放
            r = ExchangeSim.Run(new[] { I("y", "y"), I("x", "x1"), I("x", "x2"), I("x", "x3") }, both, NT(regular: 3, promo: 3));
            Check(r.Surplus().Count == 0 && r.Exhausted.Count == 0, "條件重疊：兩筆都沒用完次數時沒有多放");

            // 拾荒者信物換好幾次：寫黑市聲望的總數
            SimBarter Rep(Strings ss, string label, string token)
            {
                var b = P(B("bm_rep_barter", 1, PreviewText.RepOutput(ss, label, 25)(1), ById("scav_token", token)));
                b.OutputFor = PreviewText.RepOutput(ss, label, 25);
                return b;
            }
            r = ExchangeSim.Run(N("scav_token", "拾荒者信物", 3), new List<SimBarter> { Rep(s, "黑市聲望", "拾荒者信物") }, NT());
            Eq(Text(s, r), $"地下交易所・今晚|拾荒者信物{Nb}×3{arrow}黑市聲望{Nb}+75", "拾荒者信物換 3 次：黑市聲望 +75");
            r = ExchangeSim.Run(N("scav_token", "拾荒者信物", 1), new List<SimBarter> { Rep(s, "黑市聲望", "拾荒者信物") }, NT());
            Eq(Text(s, r), $"地下交易所・今晚|拾荒者信物{arrow}黑市聲望{Nb}+25", "拾荒者信物換 1 次照舊 +25");
            r = ExchangeSim.Run(N("scav_token", "Scavenger's Token", 2), new List<SimBarter> { Rep(en, "Blackmarket Reputation", "Scavenger's Token") }, NT());
            Eq(Text(en, r).Split('|')[1], $"Scavenger's Token{Nb}x2 for Blackmarket Reputation +50", "拾荒者信物換 2 次（英文）：+50");
            Eq(PreviewText.CountOutput(s, "隨機鑰匙卡", 2)(3), $"隨機鑰匙卡{Nb}×6", "指揮鑰匙卡換 3 次：×6");

            // 夜間報告：同一筆換好幾次、每次都沒留下東西的合成一句
            var dd = ExchangeSim.DreamDustBarterId;
            var deals = new List<NightDeal>
            {
                new NightDeal { BarterId = dd, Taken = { "Dream Dust", "Dream Dust" }, NoOutput = true },
                new NightDeal { BarterId = "bm_rep_barter", Taken = { "Scavenger's Token" }, NoOutput = true },
                new NightDeal { BarterId = dd, Taken = { "Dream Dust", "Dream Dust" }, NoOutput = true },
            };
            Eq(PreviewText.Report(en, deals, "Blackmarket Reputation"),
                $"The Underground Exchange took Dream Dust{Nb}x4, but the purity was too low and left nothing. The Underground Exchange took Scavenger's Token and left nothing.",
                "夜間報告：普通夢塵兩次都純度不夠合成一句");
            var zhDeals = new List<NightDeal>
            {
                new NightDeal { BarterId = dd, Taken = { "一小瓶「夢塵」", "一小瓶「夢塵」" }, NoOutput = true },
                new NightDeal { BarterId = dd, Taken = { "一小瓶「夢塵」", "一小瓶「夢塵」" }, NoOutput = true },
                new NightDeal { BarterId = dd, Taken = { "一小瓶「夢塵」", "一小瓶「夢塵」" }, NoOutput = true },
            };
            Eq(PreviewText.Report(s, zhDeals, "黑市聲望"), PreviewText.Fill(s, s.ReportNothing, $"一小瓶「夢塵」{Nb}×6"), "夜間報告（繁中）：三次合成一句、合併計數");
            Eq(PreviewText.Report(s, zhDeals.Take(1).ToList(), "黑市聲望"), PreviewText.Fill(s, s.ReportNothing, $"一小瓶「夢塵」{Nb}×2"), "夜間報告（繁中）：只有一次照舊");

            // 同一筆既成交又差一點：普通夢塵 5 瓶、常駐 3 次 → 換 2 次＋差一點 1/2
            r = ExchangeSim.Run(new[] { 50.0, 50, 70, 70, 40 }.Select(x => I("dream_dust", "一小瓶「夢塵」", purity: x)).ToList(), new List<SimBarter> { DreamDust() }, NT(regular: 3));
            Check(r.Accepted.Count == 2 && r.Partial.Count == 1 && r.Surplus().Count == 0, "夢塵 5 瓶、常駐 3 次：換 2 次、差一點");
            Eq(Text(s, r), $"地下交易所・今晚|一小瓶「夢塵」{Nb}×4{arrow}隨機合法商品{Nb}×2（純度合計最低{Nb}100，120{Nb}以上更好）|dream_dust{Nb}1/2（還差{Nb}1{Nb}個{arrow}隨機合法商品）|差一點的{Z}一小瓶「夢塵」會被清掉",
                "夢塵 5 瓶、常駐 3 次：提示");
            Eq(Tones(r), "Header,Good,Partial,Warn", "夢塵 5 瓶、常駐 3 次：提示的顏色");
        }

        // ── 遊戲 101：兩輪交換與駭客門卡──

        const string Hacked = "Hacked Blank Keycard";

        /// <summary>駭客門卡：次數照遊戲的字串寫（ExchangeSim.ParseCharges 解析）。101 的 IsKeptInTrash 算它不清，所以預設 kept。</summary>
        static SimItem H(string charges, string name = Hacked, bool kept = true, SimItem parent = null) =>
            new SimItem { Id = "hacked_blank_keycard", Name = name, Kept = kept, Parent = parent, Charges = ExchangeSim.ParseCharges(charges) };

        /// <summary>鑰匙卡條件（遊戲裡由 ExchangeReader.ToSimBarter 設 LockId）。</summary>
        static SimCondition KC(string id, string label) =>
            new SimCondition { Label = label, Match = x => x.Id == id, LockId = ExchangeSim.LockIdOf(id) };

        /// <summary>101 的三筆鑰匙卡交換（優先序照遊戲：醫療 8、治安 2、指揮 1）。</summary>
        static SimBarter Med101() => P(B("med_crate_barter", 8, "醫療艙物資箱", Repeat(() => KC("med_keycard", MedCard), 4)));
        static SimBarter Sec101() => P(B("sec_crate_barter", 2, "治安部物資箱", Repeat(() => KC("sec_keycard", SecCard), 3)));
        static SimBarter Cmd101()
        {
            var b = B("commandKeycardBarter", 1, "隨機鑰匙卡" + Nb + "×2", KC("cmd_keycard", CmdCard));
            b.OutputFor = PreviewText.CountOutput(L("zh-Hant"), "隨機鑰匙卡", 2);
            return b;
        }

        /// <summary>一筆成交扣的次數：「卡名:門禁」接起來。</summary>
        static string Ch(SimAccepted a) => string.Join(",", a.Charges.Select(c => $"{c.Card.Name}:{c.LockId}"));

        /// <summary>測試用的門禁名稱：門禁 → 鑰匙卡的繁中名稱 → 括號裡的字（遊戲裡是 ExchangeReader.LockName）。</summary>
        static string LockNameHant(string lockId)
        {
            var names = new Dictionary<string, string>
            {
                { "LOCK_ID_MED", MedCard }, { "LOCK_ID_SEC", SecCard }, { "LOCK_ID_COMMAND", CmdCard },
            };
            return names.TryGetValue(lockId, out var n) ? PreviewText.LockShortName(n) : lockId;
        }

        static void Rules101()
        {
            Rules101Parse();
            Rules101Sim();
            Rules101Nightly();
            Rules101Text();
        }

        /// <summary>次數字串的解析（照 HackedKeycardHelper.GetAllCharges）、門禁對照、門禁短名稱。</summary>
        static void Rules101Parse()
        {
            string D(Dictionary<string, int> d) => string.Join(";", d.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"{kv.Key}={kv.Value}"));
            Eq(D(ExchangeSim.ParseCharges("LOCK_ID_MED=2;LOCK_ID_SEC=1")), "LOCK_ID_MED=2;LOCK_ID_SEC=1", "次數：一般");
            Eq(D(ExchangeSim.ParseCharges("LOCK_ID_MED=2;LOCK_ID_SEC=1;LOCK_ID_MED=3")), "LOCK_ID_MED=5;LOCK_ID_SEC=1", "次數：同一個門禁加總");
            Eq(D(ExchangeSim.ParseCharges("LOCK_ID_MED=0;LOCK_ID_SEC=-1;LOCK_ID_ENG=1")), "LOCK_ID_ENG=1", "次數：0 與負數不算");
            Eq(D(ExchangeSim.ParseCharges("=3;LOCK_ID_MED;LOCK_ID_SEC=x;;LOCK_ID_ENG=2;A=B=4;LOCK_ID_SCI= 2")), "A=B=4;LOCK_ID_ENG=2;LOCK_ID_SCI=2",
                "次數：壞掉的段落跳過（沒有門禁、沒有＝、不是數字、空段）；門禁取最後一個＝前面（int.TryParse 容許前後空白，同遊戲）");
            Check(ExchangeSim.ParseCharges("") != null && ExchangeSim.ParseCharges("").Count == 0, "次數：空字串是空的字典");
            Check(ExchangeSim.ParseCharges(null) != null && ExchangeSim.ParseCharges(null).Count == 0, "次數：null 是空的字典");

            Eq(ExchangeSim.LockIdOf("med_keycard"), "LOCK_ID_MED", "門禁：醫療鑰匙卡");
            Eq(ExchangeSim.LockIdOf("cmd_keycard"), ExchangeSim.LockIdCommand, "門禁：指揮鑰匙卡");
            Eq(ExchangeSim.LockIdOf("blank_keycard"), null, "門禁：空白卡不是鑰匙卡條件");
            Eq(ExchangeSim.LockIdOf(null), null, "門禁：null");
            Eq(ExchangeSim.KeycardOfLock("LOCK_ID_SEC"), "sec_keycard", "門禁反查：治安");
            Eq(ExchangeSim.KeycardOfLock("LOCK_ID_XYZ"), null, "門禁反查：不認得的");
            Eq(ExchangeSim.KeycardLockIds.Count, 7, "門禁：7 種鑰匙卡");

            Eq(PreviewText.LockShortName("Disposable Keycard (Medical)"), "Medical", "門禁名稱：英文的半形括號");
            Eq(PreviewText.LockShortName("一次性钥匙卡（医疗）"), "医疗", "門禁名稱：中文的全形括號");
            Eq(PreviewText.LockShortName("Одноразовая ключ-карта медработника"), "Одноразовая ключ-карта медработника", "門禁名稱：沒有括號用原本的名稱（俄文）");
            Eq(PreviewText.LockShortName(""), "", "門禁名稱：空字串");
            Eq(PreviewText.LockShortName("Carte jetable ( santé )"), "santé", "門禁名稱：去掉括號裡前後的空白");
            Eq(PreviewText.LockShortName("A (x) B (y)"), "y", "門禁名稱：最後一對括號");
            Eq(PreviewText.LockShortName("卡（）"), "卡（）", "門禁名稱：括號裡是空的用原本的名稱");
            Eq(PreviewText.LockShortName("卡)"), "卡)", "門禁名稱：只有右括號用原本的名稱");
        }

        /// <summary>兩輪的模擬（Run101、FindPayment）。</summary>
        static void Rules101Sim()
        {
            // (1) 只有駭客門卡（治安 3 次）→ 治安部物資箱成交、扣治安 ×3，沒有收走真物品
            var r = ExchangeSim.Run(new[] { H("LOCK_ID_SEC=3") }, new[] { Sec101() }, null, true);
            Eq(string.Join(",", Ids(r.Accepted)), "sec_crate_barter", "101 (1)：只有駭客門卡也換得到");
            Eq(Ch(r.Accepted[0]), $"{Hacked}:LOCK_ID_SEC,{Hacked}:LOCK_ID_SEC,{Hacked}:LOCK_ID_SEC", "101 (1)：扣治安 ×3");
            Eq(r.Accepted[0].Taken.Count, 0, "101 (1)：沒有收走真物品");
            Check(r.Partial.Count == 0 && r.Cleared.Count == 0, "101 (1)：沒有差一點、卡留著（不清）");

            // (2) 真的治安卡 1 張＋駭客治安 3 次 → 收真卡 1、扣 2 次（真卡優先）
            var items = new List<SimItem> { H("LOCK_ID_SEC=3"), I("sec_keycard", SecCard) };
            r = ExchangeSim.Run(items, new[] { Sec101() }, null, true);
            Eq(Names(r.Accepted[0].Taken), SecCard, "101 (2)：收走真卡 1 張（排在後面也先用）");
            Eq(Ch(r.Accepted[0]), $"{Hacked}:LOCK_ID_SEC,{Hacked}:LOCK_ID_SEC", "101 (2)：扣治安 ×2");
            Eq(items[0].Charges["LOCK_ID_SEC"], 3, "101 (2)：模擬不改卡上的次數");

            // (3) 真醫療 2＋駭客（醫療 1、指揮 2），清單有醫療物資箱與指揮那筆：
            // 第一輪醫療湊不滿（不准萬用）、指揮那筆扣指揮 1；第二輪醫療用真 2＋醫療 1＋指揮 1
            items = new List<SimItem> { I("med_keycard", MedCard), H("LOCK_ID_MED=1;LOCK_ID_COMMAND=2"), I("med_keycard", MedCard) };
            r = ExchangeSim.Run(items, new[] { Cmd101(), Med101() }, null, true);
            Eq(string.Join(",", Ids(r.Accepted)), "commandKeycardBarter,med_crate_barter", "101 (3)：成交照實際順序（第一輪指揮、第二輪醫療）");
            Eq(Ch(r.Accepted[0]), $"{Hacked}:LOCK_ID_COMMAND", "101 (3)：指揮那筆扣指揮 1");
            Eq(r.Accepted[1].Taken.Count, 2, "101 (3)：醫療收走真卡 2 張");
            Eq(Ch(r.Accepted[1]), $"{Hacked}:LOCK_ID_MED,{Hacked}:LOCK_ID_COMMAND", "101 (3)：醫療扣醫療 1＋指揮 1（萬用）");
            Check(r.Partial.Count == 0 && r.Cleared.Count == 0, "101 (3)：沒有差一點、沒有會被清掉的");
            // 對照：指揮只有 1 次時，第一輪被指揮那筆用掉，第二輪醫療湊不滿 → 差一點 3/4（真 2＋醫療 1）
            r = ExchangeSim.Run(new List<SimItem> { I("med_keycard", MedCard), H("LOCK_ID_MED=1;LOCK_ID_COMMAND=1"), I("med_keycard", MedCard) },
                new[] { Cmd101(), Med101() }, null, true);
            Eq(string.Join(",", Ids(r.Accepted)), "commandKeycardBarter", "101 (3')：指揮 1 次只夠指揮那筆");
            Eq(string.Join(",", r.Partial.Select(p => p.Barter.Id)), "med_crate_barter", "101 (3')：醫療差一點");
            Eq(string.Join(",", r.Partial[0].Matched), "True,True,True,False", "101 (3')：醫療配到 3/4（次數也算）");
            Eq(r.Partial[0].Taken.Count, 2, "101 (3')：差一點的 Taken 只放真物品");
            Eq(Names(r.Cleared), $"{MedCard},{MedCard}", "101 (3')：差一點的真卡會被清掉");

            // (4) 只有指揮 3 次、清單有治安物資箱與指揮那筆 → 指揮那筆第一輪成交（扣 1），治安第二輪只剩 2 次 → 差一點 2/3
            r = ExchangeSim.Run(new[] { H("LOCK_ID_COMMAND=3") }, new[] { Sec101(), Cmd101() }, null, true);
            Eq(string.Join(",", Ids(r.Accepted)), "commandKeycardBarter", "101 (4)：指揮那筆成交");
            Eq(string.Join(",", r.Partial.Select(p => p.Barter.Id)), "sec_crate_barter", "101 (4)：治安差一點");
            Eq(string.Join(",", r.Partial[0].Matched), "True,True,False", "101 (4)：治安配到 2/3（指揮萬用的次數）");
            Eq(r.Partial[0].Taken.Count, 0, "101 (4)：差一點沒有真物品");
            // 沒有指揮那筆時，第二輪萬用 3 次全給治安
            r = ExchangeSim.Run(new[] { H("LOCK_ID_COMMAND=3") }, new[] { Sec101() }, null, true);
            Eq(Ch(r.Accepted.Single()), $"{Hacked}:LOCK_ID_COMMAND,{Hacked}:LOCK_ID_COMMAND,{Hacked}:LOCK_ID_COMMAND", "101 (4')：第二輪用指揮萬用換到治安物資箱");

            // (5) 不同門禁的真卡、次數幫不上忙；也不算差一點
            r = ExchangeSim.Run(new[] { I("med_keycard", MedCard), I("med_keycard", MedCard), I("med_keycard", MedCard), H("LOCK_ID_MED=3;LOCK_ID_ENG=2") },
                new[] { Sec101() }, null, true);
            Check(r.Accepted.Count == 0 && r.Partial.Count == 0, "101 (5)：醫療卡與醫療、工程的次數換不到治安物資箱，也不算差一點");
            Eq(r.Cleared.Count, 3, "101 (5)：真的醫療卡會被清掉、駭客門卡不清");

            // (6) 兩張駭客門卡照垃圾桶的順序用：前一張不夠才用下一張
            items = new List<SimItem> { H("LOCK_ID_SEC=1", "甲卡"), H("LOCK_ID_SEC=5", "乙卡") };
            r = ExchangeSim.Run(items, new[] { Sec101() }, null, true);
            Eq(Ch(r.Accepted.Single()), "甲卡:LOCK_ID_SEC,乙卡:LOCK_ID_SEC,乙卡:LOCK_ID_SEC", "101 (6)：照垃圾桶的順序用");
            // 收走的容器裡的卡跟著不見：背包被收走後，後面的交換找不到裡面的卡
            var bag = I("bag_x", "背包");
            r = ExchangeSim.Run(new List<SimItem> { bag, H("LOCK_ID_SEC=3", parent: bag) },
                new[] { B("bag_barter", 9, "測試產出", ById("bag_x")), Sec101() }, null, true);
            Eq(string.Join(",", Ids(r.Accepted)), "bag_barter", "101 (6')：容器被收走，裡面的駭客門卡跟著不見");

            // (7) 駭客門卡 Kept（101 的 IsKeptInTrash）時不在 Cleared；不 Kept（假設）時照樣清
            r = ExchangeSim.Run(new[] { H("LOCK_ID_SEC=1"), I("newspaper", "報紙") }, new[] { Sec101() }, null, true);
            Eq(Names(r.Cleared), "報紙", "101 (7)：駭客門卡 Kept 不清");
            r = ExchangeSim.Run(new[] { H("LOCK_ID_SEC=1", kept: false), I("newspaper", "報紙") }, new[] { Sec101() }, null, true);
            Eq(Names(r.Cleared), $"{Hacked},報紙", "101 (7')：不 Kept 時照樣清");
            Check(r.Surplus().Count == 0, "101 (7')：駭客門卡不算多放");

            // (8) rules101 是 false（Rev13）：同樣的輸入照舊，駭客門卡的次數不算
            r = ExchangeSim.Run(new[] { H("LOCK_ID_SEC=3") }, new[] { Sec101() });
            Check(r.Accepted.Count == 0 && r.Partial.Count == 0, "101 (8)：Rev13 只有駭客門卡換不到、也不算差一點");
            r = ExchangeSim.Run(new List<SimItem> { H("LOCK_ID_SEC=3"), I("sec_keycard", SecCard) }, new[] { Sec101() }, null, false);
            Eq(string.Join(",", r.Partial.Select(p => string.Join("", p.Matched.Select(m => m ? 1 : 0)))), "100", "101 (8)：Rev13 真卡 1 張是差一點 1/3");
            Check(r.Accepted.Count == 0 && r.NightlyHacked.Count == 0, "101 (8)：Rev13 沒有成交、沒有加次的那行");

            // 沒有駭客門卡時，兩輪和一輪的結果一樣（每晚上限都是 1；照原版寫死期望值的那幾種情況）
            var cases = new List<(string what, Func<List<SimItem>> items, Func<List<SimBarter>> barters)>
            {
                ("彈藥×4", () => new List<SimItem> { I("ammo_a"), I("ammo_b"), I("ammo_c"), I("newspaper"), I("ammo_d") }, () => new List<SimBarter> { Bullet() }),
                ("注射器×10", () => new[] { I("smuggler_bay") }.Concat(N("pink_injector", "針", 10)).ToList(), () => new List<SimBarter> { P(Immunivax()), Smuggler() }),
                ("夢塵×7", () => N("dream_dust", "瓶", 7).Select(x => { x.Purity = 50; return x; }).ToList(), () => new List<SimBarter> { DreamDust(), P(ImprovedDreamDust()) }),
                ("治安卡×7", () => N("sec_keycard", SecCard, 7), () => new List<SimBarter> { Sec101() }),
                ("實機第一晚", () => new[] { I("smuggler_bay") }.Concat(N("pink_injector", "針", 8)).Concat(N("sec_keycard", SecCard, 7)).ToList(), RealWeek),
                ("一疊 3 張醫療卡（有載入）", () => Stack("med_keycard", MedCard, 3, true), () => new List<SimBarter> { Med101() }),
                ("差一點＋多放", () => new List<SimItem> { I("water_filter", "濾水器"), I("ammo_a"), I("ammo_b"), I("ammo_c") }, () => new List<SimBarter> { Bullet(), Filter() }),
                // 會互搶的：優先序高的差一點、低的第一輪就成交拿走一部分（差一點要照它輪到時的狀態，不是第二輪的）
                ("夢塵×3、加強版差一點", () => N("dream_dust", "瓶", 3).Select(x => { x.Purity = 50; return x; }).ToList(), () => new List<SimBarter> { DreamDust(), P(ImprovedDreamDust()) }),
                ("暗格＋注射器×7、免疫寧", () => new[] { I("smuggler_bay") }.Concat(N("pink_injector", "針", 7)).ToList(), () => new List<SimBarter> { Smuggler(), P(Immunivax()) }),
                ("暗格＋注射器×2、免疫寧", () => new[] { I("smuggler_bay") }.Concat(N("pink_injector", "針", 2)).ToList(), () => new List<SimBarter> { Smuggler(), P(Immunivax()) }),
                ("只有注射器×2、免疫寧", () => N("pink_injector", "針", 2), () => new List<SimBarter> { Smuggler(), P(Immunivax()) }),
                ("醫療卡×3、指揮卡×1", () => N("med_keycard", MedCard, 3).Concat(N("cmd_keycard", CmdCard, 1)).ToList(), () => new List<SimBarter> { Med101(), Cmd101() }),
            };
            foreach (var (what, mk, bs) in cases)
            {
                Eq(Sig(ExchangeSim.Run(mk(), bs(), null, true)), Sig(ExchangeSim.Run(mk(), bs())), $"101：沒有駭客門卡時和原版一樣（{what}）");
                Eq(Sig(ExchangeSim.Run(mk(), bs(), null, true, false)), Sig(ExchangeSim.Run(mk(), bs())), $"102：沒有駭客門卡時和原版一樣（{what}）");
            }

            // (a) 3 瓶夢塵＋加強版（促銷）＋一般夢塵：加強版差一點 3/4（第一輪輪到它時），不是第二輪剩下的 1/4
            var vials = N("dream_dust", "瓶", 3).Select(x => { x.Purity = 50; return x; }).ToList();
            r = ExchangeSim.Run(vials, new List<SimBarter> { DreamDust(), P(ImprovedDreamDust()) }, null, true);
            Eq(string.Join(",", Ids(r.Accepted)), "dream_dust_barter", "101 (a)：一般夢塵成交");
            Eq(string.Join(",", r.Partial.Select(p => p.Barter.Id)), "improved_dream_dust_barter", "101 (a)：加強版差一點");
            Eq(r.Partial[0].Matched.Count(m => m), 3, "101 (a)：加強版 3/4（和 100 一樣）");
            Check(r.Partial[0].Taken.SequenceEqual(vials), "101 (a)：差一點的 Taken 是那 3 瓶");
            // (b) 走私者暗格＋7 支注射器＋免疫寧（促銷）：暗格那筆 8/9（不是免疫寧拿走 2 支後的 6/9）
            r = ExchangeSim.Run(new[] { I("smuggler_bay") }.Concat(N("pink_injector", "針", 7)).ToList(), new List<SimBarter> { Smuggler(), P(Immunivax()) }, null, true);
            Eq(string.Join(",", Ids(r.Accepted)), "immunivax_barter", "101 (b)：免疫寧成交");
            Eq(r.Partial.Single().Matched.Count(m => m), 8, "101 (b)：走私者暗格 8/9（和 100 一樣）");
            // (c) 只有 2 支注射器：走私者那行照樣在（2/9），和 100 一樣
            r = ExchangeSim.Run(N("pink_injector", "針", 2), new List<SimBarter> { Smuggler(), P(Immunivax()) }, null, true);
            Eq(string.Join(",", r.Partial.Select(p => $"{p.Barter.Id}:{p.Matched.Count(m => m)}")), "smuggler_barter:2", "101 (c)：只有 2 支注射器時走私者那行照樣在");
            // 第二輪配到的比第一輪多（指揮萬用補上）才用第二輪的：(4) 的治安第一輪 0/3、第二輪 2/3 → 2/3（上面已測）；
            // 第一輪同門禁的次數配到 2、第二輪也是 2：照第一輪的
            r = ExchangeSim.Run(new[] { H("LOCK_ID_SEC=2") }, new[] { Sec101() }, null, true);
            Eq(string.Join(",", r.Partial.Single().Matched), "True,True,False", "101：第一輪與第二輪一樣多時照第一輪");
        }

        /// <summary>(9) 地下交易所加次＋101：照它只算真物品，另外記下用不到的駭客門卡。</summary>
        static void Rules101Nightly()
        {
            var card = H("LOCK_ID_SEC=3");
            var items = new List<SimItem> { card }.Concat(N("sec_keycard", SecCard, 3)).ToList();
            var r = ExchangeSim.Run(items, new List<SimBarter> { Sec101() }, NT(), true);
            Eq(string.Join(",", Ids(r.Accepted)), "sec_crate_barter", "101＋加次：只用真卡換一次");
            Eq(r.Accepted[0].Charges.Count, 0, "101＋加次：不扣駭客門卡的次數");
            Check(r.NightlyHacked.Count == 1 && ReferenceEquals(r.NightlyHacked[0], card), "101＋加次：記下用不到的駭客門卡");
            // 和 rules101 是 false 的結果一樣（只差那一行）
            Eq(Sig(r), Sig(ExchangeSim.Run(items, new List<SimBarter> { Sec101() }, NT())), "101＋加次：模擬和 100 一樣只算真物品");
            // 只有駭客門卡：加次 mod 一次也不換
            r = ExchangeSim.Run(new[] { card }, new List<SimBarter> { Sec101() }, NT(), true);
            Check(r.Accepted.Count == 0 && r.NightlyHacked.Count == 1, "101＋加次：只有駭客門卡換不到，照樣記下");
            // 指揮的門禁：今晚有任何鑰匙卡條件就算用得上
            r = ExchangeSim.Run(new[] { H("LOCK_ID_COMMAND=1") }, new List<SimBarter> { Sec101() }, NT(), true);
            Eq(r.NightlyHacked.Count, 1, "101＋加次：指揮的次數算用得上");
            // 對不上的門禁、沒有鑰匙卡交換、次數用光：不記
            r = ExchangeSim.Run(new[] { H("LOCK_ID_SCI=2") }, new List<SimBarter> { Sec101() }, NT(), true);
            Eq(r.NightlyHacked.Count, 0, "101＋加次：門禁對不上不記");
            r = ExchangeSim.Run(new[] { H("LOCK_ID_COMMAND=2") }, new List<SimBarter> { Bullet() }, NT(), true);
            Eq(r.NightlyHacked.Count, 0, "101＋加次：今晚沒有鑰匙卡條件不記");
            r = ExchangeSim.Run(new[] { H("LOCK_ID_SEC=0") }, new List<SimBarter> { Sec101() }, NT(), true);
            Eq(r.NightlyHacked.Count, 0, "101＋加次：沒有次數不記");
            r = ExchangeSim.Run(new[] { H("LOCK_ID_SEC=1"), H("LOCK_ID_MED=1", "乙卡") }, new List<SimBarter> { Med101(), Sec101() }, NT(), true);
            Eq(Names(r.NightlyHacked), $"{Hacked},乙卡", "101＋加次：兩張照垃圾桶的順序");
            r = ExchangeSim.Run(new[] { H("LOCK_ID_SEC=3") }, new List<SimBarter> { Sec101() }, NT(), false);
            Eq(r.NightlyHacked.Count, 0, "101＋加次：Rev13 不記");
        }

        // ── 遊戲 102：指揮的門禁不再是萬用──

        static SimResult Run102(IList<SimItem> items, IEnumerable<SimBarter> barters, NightlyTrades nightly = null) =>
            ExchangeSim.Run(items, barters, nightly, true, false);

        static void Rules102()
        {
            Rules102Sim();
            RulesOracle();
            Rules102Text();
        }

        /// <summary>只跑一輪、指揮只能付指揮鑰匙卡那筆；同門禁的次數照樣能付。</summary>
        static void Rules102Sim()
        {
            // (1) 玩家會丟卡的那種：真醫療 3＋指揮 2 次。101 換得到醫療艙物資箱，102 不成交、3 張真卡會被清掉
            List<SimItem> Med3Cmd2() => N("med_keycard", MedCard, 3).Append(H("LOCK_ID_COMMAND=2")).ToList();
            var r = ExchangeSim.Run(Med3Cmd2(), new[] { Cmd101(), Med101() }, null, true);
            Eq(string.Join(",", Ids(r.Accepted)), "commandKeycardBarter,med_crate_barter", "102 (1) 對照：101 用指揮補上，換得到");
            r = Run102(Med3Cmd2(), new[] { Cmd101(), Med101() });
            Eq(string.Join(",", Ids(r.Accepted)), "commandKeycardBarter", "102 (1)：只有指揮那筆成交");
            Eq(Ch(r.Accepted[0]), $"{Hacked}:LOCK_ID_COMMAND", "102 (1)：指揮那筆照樣用存的指揮付");
            Eq(string.Join(",", r.Partial.Select(p => $"{p.Barter.Id}:{p.Matched.Count(m => m)}")), "med_crate_barter:3", "102 (1)：醫療差一點 3/4，指揮不算進去");
            Eq(Names(r.Cleared), $"{MedCard},{MedCard},{MedCard}", "102 (1)：3 張真卡會被清掉");

            // (2) 只有指揮：別種鑰匙卡的交換換不到，也不算差一點
            r = Run102(new[] { H("LOCK_ID_COMMAND=3") }, new[] { Sec101() });
            Check(r.Accepted.Count == 0 && r.Partial.Count == 0, "102 (2)：指揮 3 次換不到治安物資箱、不算差一點");
            r = Run102(new[] { H("LOCK_ID_COMMAND=5") }, new[] { Sec101(), Med101(), Cmd101() });
            Eq(string.Join(",", Ids(r.Accepted)), "commandKeycardBarter", "102 (2')：指揮 5 次只有指揮那筆成交");
            Eq(r.Accepted[0].Charges.Count, 1, "102 (2')：只扣 1 次");
            Eq(r.Partial.Count, 0, "102 (2')：其他的不算差一點");

            // (3) 同門禁的次數照樣能付、真卡優先
            r = Run102(new List<SimItem> { H("LOCK_ID_SEC=3"), I("sec_keycard", SecCard) }, new[] { Sec101() });
            Eq(Names(r.Accepted.Single().Taken), SecCard, "102 (3)：真卡先用");
            Eq(Ch(r.Accepted[0]), $"{Hacked}:LOCK_ID_SEC,{Hacked}:LOCK_ID_SEC", "102 (3)：不夠的扣治安 ×2");
            // 同門禁加指揮：治安 2＋指揮 1 湊不滿，差一點 2/3
            r = Run102(new[] { H("LOCK_ID_SEC=2;LOCK_ID_COMMAND=1") }, new[] { Sec101() });
            Check(r.Accepted.Count == 0, "102 (3')：治安 2＋指揮 1 換不到");
            Eq(string.Join(",", r.Partial.Single().Matched), "True,True,False", "102 (3')：差一點 2/3");
            Eq(r.Partial[0].Taken.Count, 0, "102 (3')：差一點的 Taken 不放駭客門卡");

            // (4) 差一點照優先序、是它輪到時的狀態
            r = Run102(new List<SimItem> { I("sec_keycard", SecCard), I("med_keycard", MedCard) }, new[] { Sec101(), Med101(), Cmd101() });
            Eq(string.Join(",", r.Partial.Select(p => p.Barter.Id)), "med_crate_barter,sec_crate_barter", "102 (4)：差一點照優先序");

            // (5) rules101 是 false（Rev13）時不看 commandWildcard
            Eq(Sig(ExchangeSim.Run(Med3Cmd2(), new[] { Cmd101(), Med101() }, null, false, false)), Sig(ExchangeSim.Run(Med3Cmd2(), new[] { Cmd101(), Med101() })),
                "102 (5)：Rev13 不看指揮萬用");

            // (6) 加次 mod：指揮的次數只有今晚有指揮鑰匙卡那筆時才算用得上
            r = Run102(new[] { H("LOCK_ID_COMMAND=1") }, new List<SimBarter> { Sec101() }, NT());
            Eq(r.NightlyHacked.Count, 0, "102＋加次：沒有指揮那筆時，指揮的次數用不上、不寫");
            r = Run102(new[] { H("LOCK_ID_COMMAND=1") }, new List<SimBarter> { Sec101(), Cmd101() }, NT());
            Eq(r.NightlyHacked.Count, 1, "102＋加次：有指揮那筆時照樣寫");
            r = Run102(new[] { H("LOCK_ID_SEC=1") }, new List<SimBarter> { Sec101() }, NT());
            Eq(r.NightlyHacked.Count, 1, "102＋加次：同門禁的照樣寫");
        }

        /// <summary>
        /// 照遊戲反編譯另外寫一份 HandleExchange（只有鑰匙卡條件、真卡與駭客門卡），亂數出垃圾桶，和模擬比成交的順序、收走的卡與扣的次數。
        /// 101 跑兩輪、FindPayment 有指揮萬用那段；102 跑一輪、沒有那段。
        /// </summary>
        static void RulesOracle()
        {
            var rnd = new Random(1022);
            var ids = new[] { "med_keycard", "sec_keycard", "cmd_keycard" };
            var locks = new[] { "LOCK_ID_MED", "LOCK_ID_SEC", "LOCK_ID_COMMAND" };
            int bad101 = 0, bad102 = 0, differ = 0;
            for (int round = 0; round < 3000; round++)
            {
                var items = new List<SimItem>();
                int n = rnd.Next(1, 12);
                for (int i = 0; i < n; i++)
                {
                    if (rnd.Next(3) == 0)
                        items.Add(H(string.Join(";", locks.Select(l => $"{l}={rnd.Next(4)}")), $"駭{i}"));
                    else items.Add(I(ids[rnd.Next(ids.Length)], $"卡{i}"));
                }
                var barters = new[] { Cmd101(), Sec101(), Med101() };
                string Mine(bool wild) => string.Join("|", ExchangeSim.Run(items, barters, null, true, wild).Accepted.Select(a => $"{a.Barter.Id}:{Names(a.Taken)}:{Ch(a)}"));
                string want101 = GameNight(items, barters, true), want102 = GameNight(items, barters, false);
                if (Mine(true) != want101) bad101++;
                if (Mine(false) != want102) bad102++;
                if (want101 != want102) differ++;
            }
            Eq(bad101, 0, "對照組：101 的 3000 晚，成交、收走的卡、扣的次數都一樣");
            Eq(bad102, 0, "對照組：102 的 3000 晚，成交、收走的卡、扣的次數都一樣");
            Check(differ > 300, $"對照組：兩版結果不同的夠多才測得到（{differ} 晚）");
        }

        /// <summary>遊戲的一晚：HandleExchange → TryAccept → FindPayment → FindStoredAccess（wildcard101 是 101 的兩輪與指揮萬用）。</summary>
        static string GameNight(List<SimItem> trash, IEnumerable<SimBarter> barters, bool wildcard101)
        {
            var log = new List<string>();
            var items = new List<SimItem>(trash);
            var charges = trash.Where(x => x.Charges != null).ToDictionary(x => x, x => new Dictionary<string, int>(x.Charges));
            var counter = barters.ToDictionary(b => b, b => b.PerNight);
            var sorted = barters.OrderByDescending(b => b.Priority).ToList();
            foreach (var allow in wildcard101 ? new[] { false, true } : new[] { false })
                foreach (var b in sorted)
                {
                    if (counter[b] <= 0) continue;
                    var used = new List<SimItem>();
                    var paid = new List<(SimItem card, string id)>();
                    (SimItem, string) Stored(string id)
                    {
                        foreach (var x in items)
                            if (x.Charges != null && (charges[x].TryGetValue(id, out int c) ? c : 0) > paid.Count(q => q.card == x && q.id == id)) return (x, id);
                        return (null, null);
                    }
                    bool ok = true;
                    foreach (var c in b.Conditions)
                    {
                        var real = items.FirstOrDefault(x => !used.Contains(x) && c.Match(x));
                        if (real != null) { used.Add(real); continue; }
                        var hit = Stored(c.LockId);
                        if (hit.Item1 == null && allow && c.LockId != "LOCK_ID_COMMAND") hit = Stored("LOCK_ID_COMMAND");
                        if (hit.Item1 == null) { ok = false; break; }
                        paid.Add(hit);
                    }
                    if (!ok) continue;
                    counter[b]--;
                    foreach (var x in used) items.Remove(x);
                    foreach (var (card, id) in paid) charges[card][id]--;
                    log.Add($"{b.Id}:{Names(used)}:{string.Join(",", paid.Select(q => $"{q.card.Name}:{q.id}"))}");
                }
            return string.Join("|", log);
        }

        /// <summary>102 的提示，與夜間報告列出遊戲另外送的東西（ExchangeSim.Extras 挑出來，NightReport.AddExtras 記在今晚最後一筆上）。</summary>
        static void Rules102Text()
        {
            var s = L("zh-Hant");

            // 交貨清單裡不是任何一筆產出的：照清單的順序、同一件只算一次；比的是物件本身，同名的不算同一件
            object box = new object(), gift = new object(), card = new object(), other = new object();
            Check(ExchangeSim.Extras(new[] { box, gift, card }, new[] { box, card }).SequenceEqual(new[] { gift }), "另外送的：夾在兩筆產出中間也挑得出來");
            Check(ExchangeSim.Extras(new[] { box, card }, new[] { box, card }).Count == 0, "另外送的：都是產出時沒有");
            Check(ExchangeSim.Extras(new[] { gift, null, gift, other }, new object[0]).SequenceEqual(new[] { gift, other }), "另外送的：重複的只算一次、null 跳過");
            Check(ExchangeSim.Extras(new object[0], new[] { box }).Count == 0, "另外送的：清單是空的");

            var arrow = $"{Nb}→{Nb}";
            var r = Run102(N("med_keycard", MedCard, 3).Append(H("LOCK_ID_COMMAND=2")).ToList(), new[] { Cmd101(), Med101() });
            var lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = r, LockName = LockNameHant });
            Eq(string.Join("|", lines.Select(l => l.Text)),
                $"地下交易所・今晚|{Hacked}[扣{Z}指揮]{arrow}隨機鑰匙卡{Nb}×2|{MedCard}{Nb}3/4（還差{Nb}1{Nb}個{arrow}醫療艙物資箱）|差一點的{Z}{MedCard}{Nb}×3{Nb}會被清掉",
                "102 文字：指揮只付指揮那筆，醫療差一點、3 張會被清掉");

            Eq(PreviewText.Report(s, new[]
                {
                    new NightDeal { BarterId = "med_crate_barter", Outputs = { "醫療艙物資箱" } },
                    new NightDeal { BarterId = "sec_crate_barter", Outputs = { "治安部物資箱", "禮物（小）" } },
                }, "黑市聲望"),
                "地下交易所在垃圾桶裡留下了：醫療艙物資箱、治安部物資箱、禮物（小）。", "102 報告：另外送的東西列在最後");
            Eq(PreviewText.Report(s, new[] { new NightDeal { BarterId = "bm_rep_barter", Taken = { "拾荒者信物" }, RepDelta = 25, Outputs = { "禮物（小）" } } }, "黑市聲望"),
                $"地下交易所在垃圾桶裡留下了：禮物（小）（黑市聲望{Nb}+25）。", "102 報告：只換到聲望、另外送了東西");
            Eq(PreviewText.Report(s, new[] { new NightDeal { BarterId = "med_crate_barter", Outputs = { "醫療艙物資箱" }, Destroyed = { "禮物（小）" } } }, "黑市聲望"),
                PreviewText.Fill(s, s.ReportLeft, "醫療艙物資箱") + PreviewText.Fill(s, s.ReportDestroyed, "禮物（小）"), "102 報告：另外送的放不下");
            // 今晚只有純度不夠的夢塵成交、又送了東西：兩句並列（2026-12-22 決定不另外處理）
            Eq(PreviewText.Report(s, new[] { new NightDeal { BarterId = ExchangeSim.DreamDustBarterId, Taken = { "夢塵", "夢塵" }, NoOutput = true, Outputs = { "禮物（小）" } } }, "黑市聲望"),
                PreviewText.Fill(s, s.ReportLeft, "禮物（小）") + PreviewText.Fill(s, s.ReportNothing, $"夢塵{Nb}×2"), "102 報告：夢塵純度不夠那晚另外送了東西");
        }

        /// <summary>提示的文字：成交行接駭客門卡那段、加次那行橘字。</summary>
        static void Rules101Text()
        {
            var s = L("zh-Hant");
            var en = L("en");
            string Text(Strings ss, SimResult r, Func<string, string> lockName = null) =>
                string.Join("|", PreviewText.Tooltip(ss, new PreviewInput { JanitorialOn = true, Result = r, LockName = lockName }).Select(l => l.Text));
            string Tones(SimResult r) => string.Join(",", PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = r }).Select(l => l.Tone));
            var arrow = $"{Nb}→{Nb}";

            // 真物品＋駭客段，同名的門禁合併計數
            var r = ExchangeSim.Run(new List<SimItem> { H("LOCK_ID_SEC=3"), I("sec_keycard", SecCard) }, new[] { Sec101() }, null, true);
            Eq(Text(s, r, LockNameHant), $"地下交易所・今晚|{SecCard}、{Hacked}[扣{Z}治安{Nb}×2]{arrow}治安部物資箱", "101 文字：真卡＋駭客門卡[扣治安 ×2]");
            Eq(Tones(r), "Header,Good", "101 文字：成交行是綠色");
            Eq(Text(s, r), $"地下交易所・今晚|{SecCard}、{Hacked}[扣LOCK_ID_SEC{Nb}×2]{arrow}治安部物資箱", "101 文字：沒給門禁名稱時寫門禁 id");
            var enSec = P(B("sec_crate_barter", 2, "Security Department Supply Crate", Repeat(() => KC("sec_keycard", "Disposable Keycard (Security)"), 3)));
            r = ExchangeSim.Run(new List<SimItem> { H("LOCK_ID_SEC=3"), I("sec_keycard", "Disposable Keycard (Security)") }, new[] { enSec }, null, true);
            Eq(Text(en, r, id => PreviewText.LockShortName(id == "LOCK_ID_SEC" ? "Disposable Keycard (Security)" : id)),
                $"Underground Exchange · tonight|Disposable Keycard (Security), {Hacked} (uses Security{Nb}x2) for Security Department Supply Crate", "101 文字（英文）：真卡＋駭客門卡");

            // 多種門禁（萬用）、第一輪與第二輪各一行
            r = ExchangeSim.Run(new List<SimItem> { I("med_keycard", MedCard), H("LOCK_ID_MED=1;LOCK_ID_COMMAND=2"), I("med_keycard", MedCard) },
                new[] { Cmd101(), Med101() }, null, true);
            Eq(Text(s, r, LockNameHant), $"地下交易所・今晚|{Hacked}[扣{Z}指揮]{arrow}隨機鑰匙卡{Nb}×2|{MedCard}{Nb}×2、{Hacked}[扣{Z}醫療、指揮]{arrow}醫療艙物資箱",
                "101 文字：指揮萬用與多種門禁");

            // 兩張同名的駭客門卡：每張一段，同樣的段再合併計數
            r = ExchangeSim.Run(new List<SimItem> { H("LOCK_ID_SEC=1"), H("LOCK_ID_SEC=1"), H("LOCK_ID_SEC=1") }, new[] { Sec101() }, null, true);
            Eq(Text(s, r, LockNameHant), $"地下交易所・今晚|{Hacked}[扣{Z}治安]{Nb}×3{arrow}治安部物資箱", "101 文字：三張同名的卡各扣 1 次");

            // HackedParts 直接測：照第一次出現的順序、每張一段
            var a = new SimItem { Name = "甲卡" };
            var b = new SimItem { Name = "乙卡" };
            var parts = PreviewText.HackedParts(s, new[] { (a, "LOCK_ID_MED"), (b, "LOCK_ID_SEC"), (a, "LOCK_ID_MED"), (a, ExchangeSim.LockIdCommand) }, LockNameHant);
            Eq(string.Join("|", parts), $"甲卡[扣{Z}醫療{Nb}×2、指揮]|乙卡[扣{Z}治安]", "101 文字：HackedParts 每張一段、門禁合併計數");
            Eq(PreviewText.HackedParts(s, null, LockNameHant).Count, 0, "101 文字：沒有次數是空的");

            // 遊戲 VERSION 101-REV5 起中文、日文、法文的卡名本身以括號結尾：扣的門禁用半形方括號，不會兩組括號連在一起（2.7.1）
            var hant = new SimItem { Name = "空白鑰匙卡（已破解）" };
            Eq(string.Join("|", PreviewText.HackedParts(s, new[] { (hant, "LOCK_ID_MED"), (hant, "LOCK_ID_MED") }, LockNameHant)),
                $"空白鑰匙卡（已破解）[扣{Z}醫療{Nb}×2]", "101 文字：繁中的卡名以括號結尾，扣的門禁用方括號");
            var hans = new SimItem { Name = "空白钥匙卡（已破解）" };
            Eq(string.Join("|", PreviewText.HackedParts(L("zh"), new[] { (hans, "LOCK_ID_MED") }, id => "医疗")),
                "空白钥匙卡（已破解）[扣医疗]", "101 文字：簡中的卡名以括號結尾，扣的門禁用方括號");
            var ja = new SimItem { Name = "ハッキング済みカードキー（空白）" };
            Eq(string.Join("|", PreviewText.HackedParts(L("ja"), new[] { (ja, "LOCK_ID_MED") }, id => "医療")),
                "ハッキング済みカードキー（空白）[医療を消費]", "101 文字：日文的卡名以括號結尾，扣的門禁用方括號");
            var fr = new SimItem { Name = "Carte piratée (vierge)" };
            Eq(string.Join("|", PreviewText.HackedParts(L("fr"), new[] { (fr, "LOCK_ID_MED") }, id => "santé")),
                "Carte piratée (vierge) [utilise santé]", "101 文字：法文的卡名以括號結尾，扣的門禁用方括號");
            Eq(string.Join("|", PreviewText.HackedParts(L("ja"), new[] { (ja, "LOCK_ID_MED"), (ja, "LOCK_ID_MED") }, id => "医療")),
                $"ハッキング済みカードキー（空白）[医療{Nb}×2{Nb}を消費]", "101 文字：日文帶計數，×2 和「を」之間是不斷行空白");
            Eq(string.Join("|", PreviewText.HackedParts(L("fr"), new[] { (fr, "LOCK_ID_MED"), (fr, "LOCK_ID_MED") }, id => "santé")),
                $"Carte piratée (vierge) [utilise santé{Nb}x2]", "101 文字：法文帶計數，x2 後面直接接方括號");

            // 加次那行橘字：放在疊著換不到那幾行之後，名稱合併
            var nt = NT();
            r = ExchangeSim.Run(new List<SimItem> { H("LOCK_ID_SEC=3"), H("LOCK_ID_SEC=1") }, new List<SimBarter> { Sec101() }, nt, true);
            Eq(Text(s, r), $"地下交易所・今晚|沒有可換的|{Hacked}{Nb}×2{Nb}存的權限不會拿來付（地下交易所加次只數真的鑰匙卡）", "101 文字：加次那行（繁中）");
            Eq(Tones(r), "Header,Normal,Warn", "101 文字：加次那行是橘字");
            Eq(Text(en, r).Split('|').Last(), $"{Hacked}{Nb}x2: stored access won't be used (Nightly Exchange Trades counts real keycards only)", "101 文字：加次那行（英文）");
            Eq(string.Join(",", PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = false, Result = r }).Select(l => l.Tone)), "Header,Warn,Dim,Dim",
                "101 文字：沒用清潔服務時加次那行是灰色");
            // 疊著換不到的那行在前
            r = ExchangeSim.Run(Stack("sec_keycard", SecCard, 3, true).Concat(new[] { H("LOCK_ID_SEC=3") }).ToList(), new List<SimBarter> { Sec101() }, nt, true);
            var lines = PreviewText.Tooltip(s, new PreviewInput { JanitorialOn = true, Result = r }).Select(l => l.Text).ToList();
            int hackedAt = lines.FindIndex(t => t.StartsWith(Hacked));
            Check(hackedAt > 0 && lines[hackedAt - 1].StartsWith("疊著的") && hackedAt == lines.Count - 1,
                $"101 文字：加次那行緊接在疊著換不到之後，疊著的不再列進會被清掉（{string.Join(" / ", lines)}）");

            // 英文的新字串只用 ASCII（正式版英文字型缺符號）
            Check(en.HackedPaid.All(c => c < 128) && en.HackedNightly.All(c => c < 128), "101 文字：英文的新字串只用 ASCII");
            // 各語言都有兩個 key，hacked_paid 有 {0}、{1}、hacked_nightly 有 {0}
            foreach (var lang in new[] { "en", "zh", "zh-Hant", "ru", "de", "ja", "fr", "es", "pl" })
            {
                Check(Tables.TryGetValue(lang, out var tb) && tb.TryGetValue("tip.hacked_paid", out var paid) && paid.Contains("{0}") && paid.Contains("{1}"),
                    $"101 csv：{lang} 的 tip.hacked_paid 有 {{0}}、{{1}}");
                Check(Tables.TryGetValue(lang, out tb) && tb.TryGetValue("tip.hacked_nightly", out var nightly) && nightly.Contains("{0}")
                    && (lang.StartsWith("zh") || nightly.Contains("Nightly")), $"101 csv：{lang} 的 tip.hacked_nightly 有 {{0}}、mod 名稱寫英文");
            }
        }

        /// <summary>
        /// 拾荒者信物的黑市聲望：每次的量照遊戲的倍率（遊戲裡由 ExchangeReader.BmRepEach 算，這裡直接給），
        /// 寫法是最多兩位小數、0.5 進位、結尾的 0 不寫；夜間報告的聲望與「什麼也沒留下」用同一種捨入。
        /// </summary>
        static void RepNumbers()
        {
            var s = L("zh-Hant");
            var en = L("en");
            Eq(PreviewText.FormatRep(25), "25", "聲望：普通難度 25");
            Eq(PreviewText.FormatRep(37.5), "37.5", "聲望：舒適難度 37.5");
            Eq(PreviewText.FormatRep(18.75), "18.75", "聲望：困難難度 18.75");
            Eq(PreviewText.FormatRep(12.5), "12.5", "聲望：挑戰難度 12.5（結尾的 0 不寫）");
            Eq(PreviewText.FormatRep(9.375), "9.38", "聲望：困難＋Blabbermouth 9.375 → 9.38（0.5 進位，不是銀行家捨入）");
            Eq(PreviewText.FormatRep(56.25), "56.25", "聲望：困難換 3 次 56.25");
            Eq(PreviewText.FormatRep(-12.5), "-12.5", "聲望：負數");
            // 夜間報告的差額是兩個大的聲望值相減，會帶浮點雜訊：(57.2875 + 9.375) - 57.2875 是 9.374999999999993，
            // 照樣要寫 9.38（和提示一樣）。用變數組，免得編譯器先算成常數
            double repBefore = 57.2875, repEach = 9.375;
            double noisy = (repBefore + repEach) - repBefore;
            Check(noisy != 9.375, "聲望：測試前提（相減真的帶雜訊）");
            Eq(PreviewText.FormatRep(noisy), "9.38", "聲望：相減帶雜訊的 9.375 也寫 9.38");
            Check(!PreviewText.IsNoOutput(0, noisy), "聲望：相減帶雜訊的差額不算沒留下");

            Eq(PreviewText.RepOutput(s, "黑市聲望", 25)(1), $"黑市聲望{Nb}+25", "聲望的產出：普通難度照舊 +25");
            Eq(PreviewText.RepOutput(s, "黑市聲望", 25)(3), $"黑市聲望{Nb}+75", "聲望的產出：普通難度換 3 次 +75");
            Eq(PreviewText.RepOutput(s, "黑市聲望", 18.75)(1), $"黑市聲望{Nb}+18.75", "聲望的產出：困難難度 +18.75");
            Eq(PreviewText.RepOutput(s, "黑市聲望", 18.75)(3), $"黑市聲望{Nb}+56.25", "聲望的產出：困難難度換 3 次 +56.25");
            Eq(PreviewText.RepOutput(s, "黑市聲望", 12.5)(1), $"黑市聲望{Nb}+12.5", "聲望的產出：挑戰難度 +12.5");
            Eq(PreviewText.RepOutput(s, "黑市聲望", 9.375)(1), $"黑市聲望{Nb}+9.38", "聲望的產出：困難＋Blabbermouth +9.38");
            Eq(PreviewText.RepOutput(s, "黑市聲望", 9.375)(3), $"黑市聲望{Nb}+28.13", "聲望的產出：困難＋Blabbermouth 換 3 次，先加總再捨入（28.125 → 28.13）");
            Eq(PreviewText.RepOutput(en, "Blackmarket Reputation", 12.5)(1), "Blackmarket Reputation +12.5", "聲望的產出（英文）：半形空白");

            // 一律用小數點：CurrentCulture 是小數點為逗號的文化（例如德文系統）時也一樣（遊戲開機時固定成 InvariantCulture，
            // 遊戲裡本來就是點；這項確定不靠那個設定）
            var old = CultureInfo.CurrentCulture;
            try
            {
                var comma = (CultureInfo)CultureInfo.InvariantCulture.Clone();
                comma.NumberFormat.NumberDecimalSeparator = ",";
                CultureInfo.CurrentCulture = comma;
                Eq(PreviewText.FormatRep(18.75), "18.75", "聲望：系統是逗號的文化時也寫小數點");
            }
            finally { CultureInfo.CurrentCulture = old; }

            // 夜間報告：「什麼也沒留下」和報告寫的聲望同一種捨入：原本 0.01～0.5 的差額兩邊都不寫，那筆從報告消失
            Check(!PreviewText.IsNoOutput(0, 0.25), "沒留下：差額 0.25 不算（報告寫得出來）");
            Check(PreviewText.IsNoOutput(0, 0.004), "沒留下：差額 0.004 算（捨入後是 0）");
            Check(PreviewText.IsNoOutput(0, 0), "沒留下：沒產出也沒聲望");
            Check(!PreviewText.IsNoOutput(1, 0), "沒留下：有產出就不算");
            NightDeal Token(double delta) => new NightDeal
            {
                BarterId = "bm_rep_barter",
                Taken = { "拾荒者信物" },
                RepDelta = delta,
                NoOutput = PreviewText.IsNoOutput(0, delta),
            };
            Eq(PreviewText.Report(s, new[] { Token(0.25) }, "黑市聲望"), $"地下交易所：黑市聲望{Nb}+0.25。", "報告：快到上限時的零頭 0.25 照寫");
            Eq(PreviewText.Report(s, new[] { Token(0.004) }, "黑市聲望"), $"地下交易所收走了{Z}拾荒者信物，什麼也沒留下。", "報告：差額 0.004 算什麼也沒留下");
            Eq(PreviewText.Report(s, new[] { Token(18.75) }, "黑市聲望"), $"地下交易所：黑市聲望{Nb}+18.75。", "報告：困難難度 +18.75");
            Eq(PreviewText.Report(s, new[] { Token(9.375), Token(9.375), Token(9.375) }, "黑市聲望"), $"地下交易所：黑市聲望{Nb}+28.13。", "報告：幾次的總和再捨入");
            Eq(PreviewText.Report(s, new[] { Token(noisy), Token(noisy), Token(noisy) }, "黑市聲望"), $"地下交易所：黑市聲望{Nb}+28.13。",
                "報告：相減帶雜訊的三次，總和和提示一樣是 +28.13");
            Eq(PreviewText.Report(s, new[] { Token(0.3), Token(0), Token(0) }, "黑市聲望"),
                $"地下交易所：黑市聲望{Nb}+0.3。地下交易所收走了{Z}拾荒者信物{Nb}×2，什麼也沒留下。", "報告：加次 mod 一晚 3 次、只有第一次加到聲望（到頂）");
            Eq(PreviewText.Report(s, new[] { new NightDeal { BarterId = "x", RepDelta = -12.5 } }, "黑市聲望"), $"地下交易所：黑市聲望{Nb}-12.5。", "報告：聲望變少寫負號");
        }

        /// <summary>資料檔：用記憶體裡的「檔案」測（遊戲裡是 ModHelper 的 ModData）。</summary>
        static void Store()
        {
            var warns = new List<string>();
            var files = new Dictionary<string, string>();
            var store = new SlotStore(n => files.TryGetValue(n, out var t) ? t : null, (n, t) => files[n] = t, warns.Add);

            // 沒有檔案：新的一份
            var r = store.Load(3, "run-a");
            Check(r.Slot == 3 && r.RunId == "run-a" && r.Tracked.Count == 0 && r.ReportDay == null, "沒有檔案時給新的一份");
            Eq(SlotStore.FileName(3), "slot_3.json", "檔名");

            // 存了再讀回來
            r.ReportDay = 42;
            r.ReportText = "地下交易所在垃圾桶裡留下了：治安部物資箱。";
            r.Tracked.Add(new TrackedItem { Id = 25354, Day = 42, Name = "治安部物資箱" });
            store.Save(r);
            var back = store.Load(3, "run-a");
            Check(back.ReportDay == 42 && back.ReportText == r.ReportText && back.Tracked.Count == 1 && back.Tracked[0].Id == 25354, "存了再讀回來一樣");
            Check(files["slot_3.json"].Contains("治安部物資箱"), "資料檔裡的中文照原樣寫");
            Check(files["slot_3.json"].Contains("\"runId\": \"run-a\"") && files["slot_3.json"].Contains("\"tracked\""), "欄位名稱照舊（runId、tracked）");
            Check(!files["slot_3.json"].Contains("Extra"), "沒有多寫 Extra 欄位");

            // 沒有報告時不寫 reportDay（null 不寫）
            store.Save(new SlotRecord { Slot = 4, RunId = "x" });
            Check(!files["slot_4.json"].Contains("reportDay"), "沒有報告時不寫 reportDay");

            // 同一槽開了新遊戲：重來
            var other = store.Load(3, "run-b");
            Check(other.RunId == "run-b" && other.Tracked.Count == 0 && other.ReportDay == null, "runID 不同就重來");

            // 回到比記錄早的一天：拿掉「未來」的資料
            back.Tracked.Add(new TrackedItem { Id = 1, Day = 40 });
            Check(back.DropFuture(41), "回到第 41 天：有改");
            Check(back.ReportDay == null && back.ReportText == null && back.Tracked.Count == 1 && back.Tracked[0].Id == 1, "回到第 41 天：第 42 天的報告與追蹤拿掉");
            Check(!back.DropFuture(41), "再拿一次：沒改");

            // 拿出垃圾桶的不再追蹤
            back.Tracked.Add(new TrackedItem { Id = 2, Day = 40 });
            Check(back.KeepOnly(new HashSet<int> { 2, 99 }), "拿出來的：有改");
            Check(back.Tracked.Count == 1 && back.Tracked[0].Id == 2, "只留還在垃圾桶裡的");

            // 不認得的欄位原樣保留（新版 mod 加的欄位，用舊版時不丟）
            files["slot_5.json"] = "{\"version\":1,\"slot\":5,\"runId\":\"r\",\"future\":{\"x\":1},\"tracked\":[]}";
            var ext = store.Load(5, "r");
            store.Save(ext);
            Check(files["slot_5.json"].Contains("\"future\""), "不認得的欄位存回去");

            // tracked 是 null：當成空的
            files["slot_6.json"] = "{\"version\":1,\"slot\":6,\"runId\":\"r\",\"tracked\":null}";
            Check(store.Load(6, "r").Tracked.Count == 0, "tracked 是 null：當成空的");

            // 壞掉的檔：重來，原內容備份成 .bad
            files["slot_7.json"] = "{ 這不是 JSON";
            var bad = store.Load(7, "r");
            Check(bad.Tracked.Count == 0 && files.TryGetValue("slot_7.json.bad", out var b) && b == "{ 這不是 JSON" && warns.Count == 1, "壞檔：重來、備份、警告");

            // 讀檔本身失敗：重來、警告，不丟例外
            var broken = new SlotStore(_ => throw new InvalidOperationException("讀不到"), (_, _) => { }, warns.Add);
            Check(broken.Load(1, "r").Tracked.Count == 0 && warns.Count == 2, "讀檔失敗：重來、警告");

            // tracked 裡有 null 項目：拿掉那幾項、記一行警告，其他照用；DropFuture、KeepOnly 不再丟例外
            var nullWarns = new List<string>();
            var nullStore = new SlotStore(n => files.TryGetValue(n, out var t) ? t : null, (n, t) => files[n] = t, nullWarns.Add);
            files["slot_8.json"] = "{\"version\":1,\"slot\":8,\"runId\":\"r\",\"reportDay\":40,\"reportText\":\"x\",\"tracked\":[null,{\"id\":5,\"day\":40,\"name\":\"甲\"},null]}";
            var withNull = nullStore.Load(8, "r");
            Check(withNull.Tracked.Count == 1 && withNull.Tracked[0].Id == 5 && withNull.ReportDay == 40, "tracked 有 null：只剩 1 筆，報告照留");
            Check(nullWarns.Count == 1 && nullWarns[0].Contains("有 2 項"), "tracked 有 null：記一行警告（拿掉 2 項）");
            bool threw = false;
            try
            {
                Check(!withNull.DropFuture(40), "tracked 有 null：DropFuture 照常（沒有未來的）");
                Check(!withNull.KeepOnly(new HashSet<int> { 5 }) && withNull.Tracked.Count == 1, "tracked 有 null：KeepOnly 照常（還在）");
            }
            catch (Exception) { threw = true; }
            Check(!threw, "tracked 有 null：DropFuture、KeepOnly 不丟例外");
            // 記 log 出錯不能讓整份資料被當成壞檔重來
            var throwingWarn = new SlotStore(n => files.TryGetValue(n, out var t) ? t : null, (n, t) => files[n] = t, _ => throw new InvalidOperationException("log 壞了"));
            var kept = throwingWarn.Load(8, "r");
            Check(kept.Tracked.Count == 1 && kept.ReportDay == 40 && !files.ContainsKey("slot_8.json.bad"), "tracked 有 null、記 log 出錯：照樣只拿掉 null，不當成壞檔");

            DaySaves();
            RereadFails();
            NightSaves();
        }

        /// <summary>
        /// 遊戲白天的存檔（SlotRecord.SetTakenOut、TakenOutAfterLoad、FinishNight）：照遊戲裡的順序存檔、讀檔，每次讀檔都從資料檔重讀一份
        /// （ExchangePreviewMod.OnGameSaved、OnGameLoaded，NightReport.OnNightLate）。每份存檔的識別是那時玩了幾秒，讀備份時是 null（DaySave.LoadedAt）。
        /// </summary>
        static void DaySaves()
        {
            var files = new Dictionary<string, string>();
            bool writeFails = false;
            var store = new SlotStore(n => files.TryGetValue(n, out var t) ? t : null,
                (n, t) => { if (writeFails) throw new InvalidOperationException("鎖住"); files[n] = t; }, _ => { });
            string Ids(IEnumerable<int> ids) => string.Join(",", ids);
            // 讀第 day 天、玩了 at 秒的那份存檔（備份是 null）：回傳資料與「當成拿出來過的」
            (SlotRecord rec, HashSet<int> taken) LoadSave(double? at, int day = 6)
            {
                var x = store.Load(9, "r");
                x.DropFuture(day);
                return (x, new HashSet<int>(x.TakenOutAfterLoad(at)));
            }
            // 遊戲的存檔寫成了：和遊戲裡一樣走 SlotStore.OnGameSaved（ExchangePreviewMod.OnGameSaved）
            void GameSaves(SlotRecord x, HashSet<int> taken, double at)
            {
                try { store.OnGameSaved(x, taken, at); } catch (InvalidOperationException) { /* 遊戲裡 ExchangePreviewMod.Write 接住、記一行 */ }
            }

            // 第 5 天換來 10；第 5 天晚上又換來 11、12、13，第 6 天早上的存檔玩了 1000 秒（晚上的結果等這份存檔寫成才寫，NightPending）
            var r = store.Load(9, "r");
            r.Tracked.Add(new TrackedItem { Id = 10, Day = 5, Name = "物10" });
            r.FinishNight(5, new HashSet<int> { 10, 11, 12, 13 }, new HashSet<int>(), new[] { 11, 12, 13 }.Select(id => (id, "物" + id)), "x", true);
            Check(!store.SaveAfterNight(r) && !files.ContainsKey("slot_9.json"), "夜間服務跑完、等遊戲存檔：還不寫");
            GameSaves(r, new HashSet<int>(), 1000);
            Check(files.ContainsKey("slot_9.json") && !r.NightPending, "晚上的存檔寫成：昨晚的結果整份寫進去");
            Check(!files["slot_9.json"].Contains("takenOut"), "白天存檔：沒有拿出來過的時不多寫欄位");
            Check(!r.SetTakenOut(new HashSet<int>(), 1000), "白天存檔：沒有拿出來過、上次也沒記，不用寫檔");

            // 白天：12、11 拿出來過（12 又放回去），99 不是追蹤中的；存檔 S1（1200 秒）
            GameSaves(r, new HashSet<int> { 12, 99, 11 }, 1200);
            Eq(Ids(r.TakenOut), "11,12", "白天存檔：只記追蹤中的，照追蹤的順序");
            Eq(r.Tracked.Count, 4, "白天存檔：追蹤的清單不動");
            Eq(Ids(LoadSave(1200).taken), "11,12", "讀白天的存檔：拿出來過的接上，不會重新算待收貨");
            Eq(LoadSave(1200.01).taken.Count, 0, "讀白天的存檔：識別差一點點就不是同一份");
            float odd = 1234.5678f;
            GameSaves(r, new HashSet<int> { 12, 11 }, odd);
            Eq(Ids(LoadSave(odd).taken), "11,12", "讀白天的存檔：遊戲的秒數是 float，寫進資料檔再讀回來完全一樣");
            GameSaves(r, new HashSet<int> { 12, 11 }, 1200);
            Eq(LoadSave(1000).taken.Count, 0, "讀早上的備份：不接，照樣提醒");
            Eq(Ids(LoadSave(1200).taken), "11,12", "讀過早上的備份後，再讀白天的存檔照樣接得上");
            Eq(r.TakenOutAfterLoad(null).Count, 0, "讀不到識別：不接");

            // 從早上的備份重玩，拿出 13、存檔 S2（1300 秒）：S1 被遊戲搬進備份，讀它不能接到 S2 的
            var (again, takenAgain) = LoadSave(1000);
            takenAgain.Add(13);
            GameSaves(again, takenAgain, 1300);
            Eq(Ids(LoadSave(1300).taken), "13", "從早上重玩再存檔：讀最新的只有這次拿出來過的");
            Eq(LoadSave(1200).taken.Count, 0, "讀被搬進備份的白天的存檔：不接別條時間線的，照樣提醒");
            Eq(LoadSave(null).taken.Count, 0, "讀備份：秒數剛好一樣（自動存檔的時間幾乎固定）也不接");

            // 資料檔寫失敗：檔案裡還是 S2 的，讀新的那份不接；下一次存檔照樣寫得進去
            var (locked, takenLocked) = LoadSave(1300);
            takenLocked.Add(12);
            writeFails = true;
            GameSaves(locked, takenLocked, 1400);
            writeFails = false;
            Eq(LoadSave(1400).taken.Count, 0, "資料檔寫失敗：讀那份不接（多提醒一次），不會接到別份的");
            GameSaves(locked, takenLocked, 1500);
            Eq(Ids(LoadSave(1500).taken), "12,13", "資料檔寫失敗之後，下一次存檔照樣記下");
            // 從早上重玩、什麼都沒拿出來就存檔：清掉；清掉時寫失敗也不會接錯
            var (clean, none) = LoadSave(1000);
            writeFails = true;
            GameSaves(clean, none, 1600);
            writeFails = false;
            Eq(LoadSave(1600).taken.Count, 0, "清掉時寫失敗：讀新的那份不接上次的");
            (clean, none) = LoadSave(1000);
            GameSaves(clean, none, 1700);
            Check(!files["slot_9.json"].Contains("takenOut"), "沒拿出來就存檔：清掉上次記的");

            // 只是讀較早一天的備份看一下，再讀回最新的：報告與追蹤都還在
            var (older, _) = LoadSave(500, day: 5);
            Check(older.Tracked.Count == 1 && older.ReportDay == null, "讀第 5 天的備份：第 6 天的報告與追蹤不算");
            var latest = LoadSave(1700).rec;
            Check(latest.Tracked.Count == 4 && latest.ReportDay == 6, "看過第 5 天的備份，再讀回最新的：報告與追蹤都還在");

            // 讀第 5 天的備份、停久了遊戲自動存檔：只換 takenOut，第 6 天的報告與追蹤不能跟著沒了
            var sixth = files["slot_9.json"];
            var (six, takenSix) = LoadSave(1700);
            takenSix.Add(11);
            GameSaves(six, takenSix, 1750); // 第 6 天記過 takenOut
            var (five, takenFive) = LoadSave(null, day: 5);
            Check(five.FutureDropped && takenFive.Count == 0, "讀第 5 天的備份：記得拿掉過未來的");
            GameSaves(five, takenFive, 600); // 什麼都沒拿也會寫檔：清掉上次記的
            latest = LoadSave(null).rec;
            Check(latest.Tracked.Count == 4 && latest.ReportDay == 6 && latest.TakenOut == null, "第 5 天沒拿東西、存檔：第 6 天的報告與追蹤都還在");
            takenFive.Add(10);
            GameSaves(five, takenFive, 700);
            latest = LoadSave(null).rec;
            Check(latest.Tracked.Count == 4 && latest.ReportDay == 6, "第 5 天拿出東西、存檔：第 6 天的報告與追蹤都還在");
            Eq(Ids(LoadSave(700, day: 5).taken), "10", "讀回第 5 天剛存的那份：拿出來過的接得上");
            Check(!files["slot_9.json"].Contains("utureDropped"), "FutureDropped 不寫進檔案");
            // 從第 5 天睡一晚：從這天玩下去了，整份換掉
            five.FinishNight(5, new HashSet<int> { 10 }, takenFive, new (int, string)[0], null, true);
            Check(!five.FutureDropped && five.Tracked.Count == 0, "從第 5 天睡一晚：之後整份寫回去");
            files["slot_9.json"] = sixth; // 下面接著用第 6 天的

            // 睡一晚：拿出來過的、被清掉的不再追蹤，白天記的清掉
            var (night, takenNight) = LoadSave(1700);
            takenNight.Add(12);
            GameSaves(night, takenNight, 1800);
            night.FinishNight(6, new HashSet<int> { 10, 11, 12 }, takenNight, new (int, string)[0], null, true);
            GameSaves(night, new HashSet<int>(), 1900);
            Eq(Ids(night.Tracked.Select(t => t.Id)), "10,11", "睡一晚：拿出來過的 12、被清掉的 13 不再追蹤");
            Check(!files["slot_9.json"].Contains("takenOut"), "睡一晚：白天存檔時記的清掉");
            Eq(LoadSave(1800).taken.Count, 0, "睡一晚之後再讀昨天那份：不接");

            // 舊版 mod 寫的檔沒有這兩個欄位；只有編號、沒有識別的（手改過）也不接
            files["slot_10.json"] = "{\"version\":1,\"slot\":10,\"runId\":\"r\",\"tracked\":[{\"id\":5,\"day\":40,\"name\":\"甲\"}]}";
            var legacy = store.Load(10, "r");
            Check(legacy.TakenOut == null && legacy.TakenOutAfterLoad(0).Count == 0 && legacy.Tracked.Count == 1, "舊版寫的檔：沒有這兩個欄位照樣讀");
            legacy.TakenOut = new List<int> { 5 };
            Eq(legacy.TakenOutAfterLoad(0).Count, 0, "只有編號、沒有識別：不接");
        }

        /// <summary>
        /// 讀較早一天的備份、白天存檔時重讀資料檔失敗（SlotStore.SaveTakenOut）：讀不了、壞檔、檔案不見了、是別場遊戲的，
        /// 都不寫、記一行，原本的報告與追蹤不能被空白的一份蓋掉；之後讀得到了照樣寫得進去。
        /// </summary>
        static void RereadFails()
        {
            var files = new Dictionary<string, string>();
            var warns = new List<string>();
            bool readThrows = false;
            var store = new SlotStore(n =>
                {
                    if (readThrows) throw new InvalidOperationException("鎖住");
                    return files.TryGetValue(n, out var t) ? t : null;
                },
                (n, t) => files[n] = t, warns.Add);
            const string F = "slot_9.json";

            // 第 6 天的資料檔：第 6 天的報告，追蹤 10（第 5 天換的）、11（第 5 天晚上換的）
            var six = new SlotRecord { Slot = 9, RunId = "r", ReportDay = 6, ReportText = "第六天" };
            six.Tracked.Add(new TrackedItem { Id = 10, Day = 5, Name = "物10" });
            six.Tracked.Add(new TrackedItem { Id = 11, Day = 6, Name = "物11" });
            store.Save(six);
            var orig = files[F];

            // 讀第 5 天的備份、拿出 10 之後遊戲白天存檔
            var five = store.Load(9, "r");
            five.DropFuture(5);
            Check(five.FutureDropped, "重讀失敗：讀的是第 5 天的備份");
            var taken = new HashSet<int> { 10 };

            void Fails(string what, string content)
            {
                int w = warns.Count;
                bool wrote = true, threw = false;
                try { wrote = store.OnGameSaved(five, taken, 600); }
                catch (Exception) { threw = true; }
                readThrows = false;
                Check(!threw && !wrote, $"重讀失敗（{what}）：不寫、不丟例外");
                Check(content == null ? !files.ContainsKey(F) : files.TryGetValue(F, out var now) && now == content, $"重讀失敗（{what}）：資料檔一個字都不變");
                Check(!files.ContainsKey(F + ".bad"), $"重讀失敗（{what}）：不寫 .bad");
                Check(warns.Count == w + 1 && warns[w].Contains(F), $"重讀失敗（{what}）：記一行");
            }

            readThrows = true;
            Fails("讀不了", orig);
            files[F] = "{ 這不是 JSON";
            Fails("壞檔", "{ 這不是 JSON");
            files.Remove(F);
            Fails("檔案不見了", null);
            var otherRun = orig.Replace("\"runId\": \"r\"", "\"runId\": \"r2\"");
            Check(otherRun != orig, "重讀失敗：別場遊戲的檔換得到 runId");
            files[F] = otherRun;
            Fails("別場遊戲的", otherRun);

            // 記 log 出錯：照樣不寫、不丟例外
            files[F] = orig;
            var badLog = new SlotStore(_ => throw new InvalidOperationException("鎖住"), (n, t) => files[n] = t, _ => throw new InvalidOperationException("log 壞了"));
            bool logThrew = false, logWrote = true;
            try { logWrote = badLog.SaveTakenOut(five); } catch (Exception) { logThrew = true; }
            Check(!logThrew && !logWrote && files[F] == orig, "重讀失敗、記 log 出錯：照樣不寫、不丟例外");

            // 之後讀得到了：照樣寫得進去，第 6 天的報告與追蹤還在
            Check(store.OnGameSaved(five, taken, 700), "重讀失敗之後讀得到了：寫得進去");
            var latest = store.Load(9, "r");
            Check(latest.ReportDay == 6 && latest.ReportText == "第六天" && string.Join(",", latest.Tracked.Select(t => t.Id)) == "10,11",
                "重讀失敗之後讀得到了：第 6 天的報告與追蹤還在");
            Check(latest.TakenOut != null && string.Join(",", latest.TakenOut) == "10" && latest.TakenOutAt == 700, "重讀失敗之後讀得到了：記下這次拿出來過的");

            // TryLoad 本身：成功時給讀到的那份，失敗時 r 是 null
            Check(store.TryLoad(9, "r", out var ok, out var okWhy) && ok != null && ok.ReportDay == 6 && okWhy == null, "TryLoad：讀得到");
            Check(!store.TryLoad(9, "r2", out var none, out var why) && none == null && why != null, "TryLoad：別場遊戲的讀不到、說得出原因");
        }

        /// <summary>
        /// 晚上的資料等遊戲的存檔寫成才寫（SlotRecord.FinishNight、NightPending，SlotStore.SaveAfterNight、OnGameSaved）：
        /// 照遊戲裡的順序 夜間服務跑完（NightReport.OnNightLate 叫 FinishNight、SaveAfterNight）→ 遊戲存檔（寫成了才叫 OnGameSaved，DaySave）
        /// → 讀檔（記憶體那份丟掉、從資料檔重讀）。
        /// 測不到、靠實機測試的：DaySave 接不接得上存檔通知（Connected）、OnGameSaved 有沒有在遊戲的存檔寫成時被叫到、
        /// OnNightLate 從遊戲讀到的垃圾桶與產出對不對。
        /// </summary>
        static void NightSaves()
        {
            var files = new Dictionary<string, string>();
            bool writeFails = false;
            int writes = 0;
            var store = new SlotStore(n => files.TryGetValue(n, out var t) ? t : null,
                (n, t) => { if (writeFails) throw new InvalidOperationException("鎖住"); writes++; files[n] = t; }, _ => { });
            const string F = "slot_9.json";
            string Ids(IEnumerable<int> ids) => string.Join(",", ids);
            string Tracked(SlotRecord x) => Ids(x.Tracked.Select(t => t.Id));
            // 夜間服務跑完（和 OnNightLate 一樣叫 FinishNight、SaveAfterNight）：垃圾桶裡有 inTrash 與這晚換來的 fresh；
            // wait＝接上了存檔通知（DaySave.Connected）。回傳 SaveAfterNight 有沒有馬上寫
            bool NightW(SlotRecord x, int day, bool wait, int[] inTrash, int[] taken, params int[] fresh)
            {
                x.FinishNight(day, new HashSet<int>(inTrash.Concat(fresh)), new HashSet<int>(taken), fresh.Select(id => (id, "物" + id)),
                    "第" + (day + 1) + "天", wait);
                try { return store.SaveAfterNight(x); }
                catch (InvalidOperationException) { return false; /* 遊戲裡 ExchangePreviewMod.Write 接住、記一行 */ }
            }
            void Night(SlotRecord x, int day, int[] inTrash, int[] taken, params int[] fresh)
            {
                int before = writes;
                Check(!NightW(x, day, true, inTrash, taken, fresh) && writes == before && x.NightPending, $"第 {day} 天晚上、等遊戲存檔：不寫、旗標設上");
            }
            bool Saves(SlotRecord x, int[] taken, double at)
            {
                try { return store.OnGameSaved(x, new HashSet<int>(taken), at); }
                catch (InvalidOperationException) { return false; /* 遊戲裡 ExchangePreviewMod.Write 接住、記一行 */ }
            }

            // 第 5 天早上的資料檔：第 5 天的報告，追蹤 10
            var r = store.Load(9, "r");
            r.Tracked.Add(new TrackedItem { Id = 10, Day = 5, Name = "物10" });
            r.ReportDay = 5;
            r.ReportText = "第5天";
            store.Save(r);
            var day5 = files[F];

            // 第 5 天晚上：10 被清掉，換來 11、12
            Night(r, 5, new int[0], new int[0], 11, 12);
            Eq(files[F], day5, "晚上：遊戲存檔之前資料檔不變");
            var reread = store.Load(9, "r");
            Check(reread.ReportDay == 5 && Tracked(reread) == "10" && !reread.NightPending, "晚上：遊戲存檔之前重讀，拿到的是前一份（追蹤還在）");
            Check(Saves(r, new int[0], 1000) && !r.NightPending, "晚上的存檔寫成：整份寫、旗標清掉");
            var back = store.Load(9, "r");
            Check(back.ReportDay == 6 && back.ReportText == "第6天" && Tracked(back) == "11,12", "晚上的存檔寫成：第 6 天的報告與追蹤");
            Check(!files[F].Contains("ightPending"), "NightPending 不寫進檔案");
            int w = writes;
            Check(!Saves(r, new int[0], 1100) && writes == w, "白天存檔、沒有要記的東西：照舊不寫檔");

            // 第 6 天晚上：換來 13，資料檔寫失敗 → 旗標留著，下一次存檔補上
            Night(r, 6, new[] { 11, 12 }, new int[0], 13);
            writeFails = true;
            Check(!Saves(r, new int[0], 1200) && r.NightPending, "資料檔寫失敗：旗標留著");
            writeFails = false;
            Eq(store.Load(9, "r").ReportDay, (int?)6, "資料檔寫失敗：檔案還是前一份");
            Check(Saves(r, new int[0], 1300) && !r.NightPending, "資料檔寫失敗之後，下一次存檔補上");
            back = store.Load(9, "r");
            Check(back.ReportDay == 7 && Tracked(back) == "11,12,13", "資料檔寫失敗之後補上：第 7 天的報告與追蹤");

            // 第 7 天晚上：換來 14，遊戲那次存檔沒寫成（不叫 OnGameSaved）；白天拿出 12，白天的存檔寫成
            Night(r, 7, new[] { 11, 12, 13 }, new int[0], 14);
            Eq(store.Load(9, "r").ReportDay, (int?)7, "晚上的存檔沒寫成：資料檔還是前一份");
            Check(Saves(r, new[] { 12, 99 }, 1500) && !r.NightPending, "晚上沒寫成、白天的存檔寫成：整份寫");
            back = store.Load(9, "r");
            Check(back.ReportDay == 8 && back.ReportText == "第8天" && Tracked(back) == "11,12,13,14", "晚上沒寫成、白天才寫成：報告與追蹤都對");
            Check(back.TakenOut != null && Ids(back.TakenOut) == "12" && back.TakenOutAt == 1500, "晚上沒寫成、白天才寫成：拿出來過的也對");
            Eq(Ids(back.TakenOutAfterLoad(1500)), "12", "晚上沒寫成、白天才寫成：讀回那份接得上");

            // 讀較早一天的備份（第 6 天），從那天睡一晚再存檔：整份換掉
            var old = store.Load(9, "r");
            old.DropFuture(6);
            Check(old.FutureDropped && Tracked(old) == "11,12", "讀第 6 天的備份：之後才換到的不算");
            Night(old, 6, new[] { 11 }, new int[0], 20);
            Check(!old.FutureDropped, "從較早一天睡一晚：之後整份寫回去");
            Check(Saves(old, new int[0], 2000), "從較早一天睡一晚、存檔寫成：寫");
            back = store.Load(9, "r");
            Check(back.ReportDay == 7 && Tracked(back) == "11,20" && back.TakenOut == null, "從較早一天睡一晚、存檔寫成：整份換掉");

            // 睡一晚、還沒存檔就讀檔（或回主選單）：記憶體那份丟掉，資料檔還是前一份、和讀回來的存檔對得上
            var cur = store.Load(9, "r");
            Night(cur, 7, new[] { 11, 20 }, new[] { 20 }, 21);
            var fresh = store.Load(9, "r");
            Check(!fresh.NightPending && fresh.ReportDay == 7 && Tracked(fresh) == "11,20", "睡一晚、沒存檔就讀檔：資料檔還是前一份");

            // 沒接上存檔通知（101-Rev5 以前）：夜間服務跑完就整份寫，不留旗標；接著的存檔沒有要記的東西就不再寫
            var noHook = store.Load(9, "r");
            int w2 = writes;
            Check(NightW(noHook, 7, false, new[] { 11, 20 }, new int[0], 22) && writes == w2 + 1 && !noHook.NightPending, "沒接上存檔通知：夜間服務跑完就寫");
            back = store.Load(9, "r");
            Check(back.ReportDay == 8 && back.ReportText == "第8天" && Tracked(back) == "11,20,22", "沒接上存檔通知：寫進去的是這晚的報告與追蹤");
            // 寫失敗：只記一行（Write），也不留旗標（和以前一樣，等下一晚整份寫）
            var noHook2 = store.Load(9, "r");
            writeFails = true;
            Check(!NightW(noHook2, 8, false, new[] { 11, 20, 22 }, new int[0], 23) && !noHook2.NightPending, "沒接上存檔通知、寫失敗：不留旗標");
            writeFails = false;
            Eq(store.Load(9, "r").ReportDay, (int?)8, "沒接上存檔通知、寫失敗：檔案還是前一份");

            // FinishNight 本身：編號 0、已經在追蹤的、同一晚重複的跳過；已經在追蹤的照舊（名稱、天數不換）
            var dup = new SlotRecord { Slot = 1, RunId = "r" };
            dup.Tracked.Add(new TrackedItem { Id = 5, Day = 3, Name = "舊" });
            dup.FinishNight(4, new HashSet<int> { 5, 6 }, new HashSet<int>(), new[] { (0, "零"), (5, "新名"), (6, "甲"), (6, "甲") }, "報告", true);
            Eq(Tracked(dup), "5,6", "FinishNight：編號 0 與已經在追蹤的跳過");
            Check(dup.Tracked[0].Name == "舊" && dup.Tracked[0].Day == 3 && dup.Tracked[1].Day == 5, "FinishNight：已經在追蹤的不換，新的是隔天");
            Check(dup.ReportDay == 5 && dup.ReportText == "報告" && dup.NightPending, "FinishNight：報告是隔天的，等遊戲存檔");
            dup.FinishNight(5, new HashSet<int> { 5, 6 }, new HashSet<int> { 6 }, new (int, string)[0], null, false);
            Check(Tracked(dup) == "5" && dup.ReportDay == 6 && dup.ReportText == null && !dup.NightPending,
                "FinishNight：拿出來過的不再追蹤，這晚沒換到東西清掉上一晚的報告，不等存檔");
        }

        /// <summary>
        /// 早上報告那一行在遊戲報告清單裡的進出（ReportLog）。NightReport 的攔截叫的是同樣的函式：
        /// 早上 InitPanel（前置 ReportLog.Before 進 nightLogs → 遊戲抄進 shownNightLogs、畫、Clear → Finalizer ReportLog.After 兩份），
        /// 讀白天的存檔 RestoreShownReport（前置 Before 進 shownNightLogs → 畫 → Finalizer After）；要不要加那一行看 SlotRecord.ReportTextFor。
        /// 測不到、靠實機測試的：Harmony 有沒有掛上（Prepare、TargetMethod）、反射拿不拿得到 shownNightLogs 與 RestoreShownReport、
        /// 遊戲畫報告與存檔的時機和這裡模擬的一樣。
        /// </summary>
        static void ReportLogTest()
        {
            const string P = ReportLog.Purple, G = ReportLog.TagGray;
            string J(IEnumerable<string> xs) => xs == null ? "null" : string.Join("|", xs);

            // 每種語言的那一行都認得（只看格式、不看文字）
            Check(Tables.Count > 0, "那一行：有語系檔可以測");
            foreach (var lang in Tables.Keys)
            {
                var s = L(lang);
                var text = PreviewText.Report(s, new[] { new NightDeal { BarterId = "x", Outputs = { "甲", "甲" }, RepDelta = 5 } }, "rep");
                Check(ReportLog.IsOurs(PreviewText.ReportLine(s, text, P, G)), $"那一行（{lang}）：認得");
                Check(ReportLog.IsOurs(PreviewText.ReportLine(s, "", P, G)), $"那一行（{lang}，內容是空的）：認得");
            }
            // 遊戲的行不認
            foreach (var g in new[] { "店面已被打掃乾淨。", "<color=#cc7755>甲</color>", "<color=#9c3738>乙</color>", "<color=#6E3F78>同一個紫色、沒有標示</color>",
                "<color=#6E3F78>別的灰色</color><size=80%><color=#000000>（標示）</color></size>", "<color=#88948A>灰色開頭</color></size>", "", null })
                Check(!ReportLog.IsOurs(g), $"遊戲的行不認：{g ?? "null"}");
            // ReportLine 的輸出照舊（2.7.2 存的行和現在的一樣認得）
            Eq(PreviewText.ReportLine(L("en"), "x", P, G), "<color=#6E3F78>x</color><size=80%><color=#88948A> (Exchange Preview mod)</color></size>", "那一行：格式不變");

            var clean = "店面已被打掃乾淨。";
            var cleanEn = "Storefront has been cleaned.";
            var game0 = "<color=#cc7755>甲</color>";
            var game2 = "<color=#9c3738>乙</color>";
            var game = new List<string> { game0, clean, game2 };
            var zh = PreviewText.ReportLine(L("zh-Hant"), "地下交易所在垃圾桶裡留下了：甲。", P, G);
            var en = PreviewText.ReportLine(L("en"), "The Underground Exchange left in the trash can: A.", P, G);

            // Put 的三種位置
            var logs = new List<string>(game);
            Eq(ReportLog.Put(logs, zh, clean), 2, "Put：接在「店面已被打掃乾淨」後面");
            Eq(J(logs), J(new[] { game0, clean, zh, game2 }), "Put：接在後面、其他順序不變");
            Eq(ReportLog.Put(logs, zh, clean), 2, "Put：重複叫，位置一樣");
            Eq(logs.Count(ReportLog.IsOurs), 1, "Put：重複叫也只有一行");
            var switched = new List<string> { game0, cleanEn, en, game2 };
            Eq(ReportLog.Put(switched, zh, clean), 2, "Put：換過語言（找不到「店面已被打掃乾淨」），放回原本的位置");
            Eq(J(switched), J(new[] { game0, cleanEn, zh, game2 }), "Put：換過語言，舊的換成新的");
            var first = new List<string> { en, game0, game2 };
            Eq(ReportLog.Put(first, zh, clean), 0, "Put：換過語言、原本在最前面，照樣放回最前面");
            var plain = new List<string> { game0, game2 };
            Eq(ReportLog.Put(plain, zh, clean), 2, "Put：都沒有，加在最後");
            Eq(J(plain), J(new[] { game0, game2, zh }), "Put：都沒有，加在最後、其他順序不變");
            var noClean = new List<string> { game0, game2 };
            Eq(ReportLog.Put(noClean, zh, null), 2, "Put：讀不到「店面已被打掃乾淨」的字，加在最後");
            var twice = new List<string> { game0, en, clean, zh, game2 };
            Eq(ReportLog.Put(twice, zh, clean), 2, "Put：原本有兩行，接在後面");
            Eq(J(twice), J(new[] { game0, clean, zh, game2 }), "Put：原本有兩行，只剩一行");
            bool threw = false;
            try
            {
                Eq(ReportLog.Put(null, zh, clean), -1, "Put：清單是 null");
                Eq(ReportLog.Remove(null), 0, "Remove：清單是 null");
            }
            catch (Exception) { threw = true; }
            Check(!threw, "清單是 null：不丟例外");
            var rm = new List<string> { en, game0, zh, clean, en };
            Eq(ReportLog.Remove(rm), 3, "Remove：拿掉所有我們的行");
            Eq(J(rm), J(new[] { game0, clean }), "Remove：遊戲的行照留、順序不變");

            // 要不要加那一行（SlotRecord.ReportTextFor；NightReport.TodayLine 再用 ReportLine 包起來）
            var rec = new SlotRecord { ReportDay = 6, ReportText = "地下交易所在垃圾桶裡留下了：甲。" };
            Eq(rec.ReportTextFor(6, true), rec.ReportText, "要加的行：報告是今天的");
            Eq(rec.ReportTextFor(5, true), null, "要加的行：報告是明天的（讀了較早的存檔）不加");
            Eq(rec.ReportTextFor(7, true), null, "要加的行：報告是昨天的不加");
            Eq(rec.ReportTextFor(6, false), null, "要加的行：設定關著不加");
            Eq(new SlotRecord { ReportDay = 6, ReportText = "" }.ReportTextFor(6, true), null, "要加的行：內容是空的不加");
            Eq(new SlotRecord { ReportDay = 6 }.ReportTextFor(6, true), null, "要加的行：這晚沒換到東西不加");
            Eq(new SlotRecord { ReportText = "x" }.ReportTextFor(6, true), null, "要加的行：沒有天數不加");
            // 和 NightReport.TodayLine 一樣：有內容才包成那一行
            string Line(SlotRecord x, int today, bool on)
            {
                var t = x.ReportTextFor(today, on);
                return t == null ? null : PreviewText.ReportLine(L("zh-Hant"), t, P, G);
            }
            Eq(Line(rec, 6, true), zh, "要加的行：包成的那一行和早上的一樣");

            // 早上：前置插進 nightLogs → 遊戲抄一份、畫、Clear → Finalizer 兩份都拿掉
            var night = new List<string>(game);
            Eq(ReportLog.Before(ref night, Line(rec, 6, true), clean, out int oldMorning), 2, "早上：接在「店面已被打掃乾淨」後面");
            Eq(oldMorning, 0, "早上：原本沒有我們的行");
            var shown = new List<string>(night);
            var drawn = new List<string>(night);
            night.Clear();
            var (rmShown, rmNight) = ReportLog.After(shown, night);
            Check(rmShown == 1 && rmNight == 0, "早上：排好後從 shownNightLogs 拿掉一行");
            Eq(J(shown), J(game), "早上：遊戲要存的那份和原本一樣、順序不變");
            Eq(J(drawn), J(new[] { game0, clean, zh, game2 }), "早上：畫的時候有那一行");
            // 中途丟例外（還沒抄、還沒 Clear）：Finalizer 照樣跑，nightLogs 也乾淨
            var thrown = new List<string>(game);
            ReportLog.Before(ref thrown, zh, clean, out _);
            var (_, rmThrown) = ReportLog.After(null, thrown); // 101 沒有 shownNightLogs
            Check(rmThrown == 1 && J(thrown) == J(game), "早上丟例外：nightLogs 也乾淨");
            // 不用加（設定關著等）：只清不加，清單參考不換
            var off = new List<string> { game0, clean, zh, game2 };
            var offRef = off;
            Eq(ReportLog.Before(ref off, Line(rec, 6, false), clean, out int oldOff), -1, "早上不用加：沒放");
            Check(oldOff == 1 && J(off) == J(game) && ReferenceEquals(off, offRef), "早上不用加：清單裡我們的行拿掉、清單參考不換");

            // 讀白天的存檔：前置 Before（line 是今天該有的那一行，不用補是 null）→ 畫 → Finalizer After。回傳畫完後要存的那份；
            // created：Before 換了清單（NightReport.RestorePrefix 這時才指派回遊戲）
            List<string> Restore(List<string> saved, string line, out List<string> painted, out bool created)
            {
                var list = saved == null ? null : new List<string>(saved);
                var before = list;
                ReportLog.Before(ref list, line, clean, out _);
                created = !ReferenceEquals(list, before);
                painted = list == null ? new List<string>() : new List<string>(list);
                ReportLog.After(list, null);
                return list;
            }
            List<string> Restore2(List<string> saved, string line, out List<string> painted) => Restore(saved, line, out painted, out _);
            var want = J(new[] { game0, clean, zh, game2 });
            var after = Restore(game, Line(rec, 6, true), out var p1, out var created1);
            Check(!created1, "讀 2.7.3 存的：清單不換");
            Eq(J(p1), want, "讀 2.7.3 存的（沒有我們的行）：補回一行，位置和早上一樣");
            Eq(J(after), J(game), "讀 2.7.3 存的：畫完一行都不剩");
            after = Restore2(new List<string> { game0, clean, zh, game2 }, zh, out var p2);
            Eq(J(p2), want, "讀 2.7.2 存的（同語言）：只有一行、位置一樣");
            Eq(J(after), J(game), "讀 2.7.2 存的（同語言）：畫完一行都不剩");
            var savedEn = new List<string> { game0, cleanEn, en, game2 };
            after = Restore2(savedEn, zh, out var p3);
            Eq(J(p3), J(new[] { game0, cleanEn, zh, game2 }), "讀 2.7.2 存的（別種語言）：換成現在的那一行，放回原本的位置");
            Eq(J(after), J(new[] { game0, cleanEn, game2 }), "讀 2.7.2 存的（別種語言）：畫完一行都不剩");
            foreach (var (what, line) in new[] { ("報告不是今天的", Line(rec, 7, true)), ("讀了較早的存檔", Line(rec, 5, true)), ("設定關著", Line(rec, 6, false)),
                ("內容是空的", Line(new SlotRecord { ReportDay = 6, ReportText = "" }, 6, true)) })
            {
                after = Restore2(new List<string> { game0, clean, zh, game2 }, line, out var p4);
                Eq(p4.Count(ReportLog.IsOurs), 0, $"讀檔、{what}：畫的時候沒有我們的行");
                Eq(J(after), J(game), $"讀檔、{what}：只清不加");
            }
            after = Restore(null, zh, out var p5, out var created5);
            Eq(J(p5), J(new[] { zh }), "存檔裡的清單是 null：建一個新的放那一行");
            Check(created5 && after.Count == 0, "存檔裡的清單是 null：換成新的（要指派回遊戲），畫完一行都不剩");
            Eq(J(Restore(null, null, out _, out var created6)), "null", "存檔裡的清單是 null、不用補：不丟例外");
            Check(!created6, "存檔裡的清單是 null、不用補：不建新的");
        }

        /// <summary>讀 Localization\*.csv（照檔名，不分大小寫，和遊戲的 LoadedMod.Localization 一樣）；找不到資料夾時記一項失敗、回傳空的。</summary>
        static Dictionary<string, Dictionary<string, string>> LocTables()
        {
            var tables = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            var dir = FindLocalizationDir();
            Check(dir != null, "找得到 Localization（public/Localization 或 Localization）");
            if (dir == null) return tables;
            foreach (var path in Directory.GetFiles(dir, "*.csv").OrderBy(x => x, StringComparer.Ordinal))
                tables[Path.GetFileNameWithoutExtension(path)] = ReadCsv(path);
            return tables;
        }

        /// <summary>往上找 mod 的資料夾（有 mod/verify 的那層）：私人 repo 的 csv 在 public/Localization，公開 repo 在 Localization。</summary>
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
        /// 照遊戲的 ModLoader 讀 Localization\*.csv（照簡易待辦的 verify）：空白行與 # 開頭的行略過；key 是第一個逗號之前（去空白）；
        /// 值（ParseCsvValue）去頭尾空白、頭尾都是 " 就拿掉並把 "" 換成 "，字面的 \n 換成換行。重複的 key、沒有逗號、空 key 算失敗。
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
