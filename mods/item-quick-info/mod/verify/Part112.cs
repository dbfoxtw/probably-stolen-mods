using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 1.12.0 第二段：
    /// - 自學習演算法的模組寫會長的那項 +0（ModuleRules.Growth、PickBonus 的 growth）：性能、超頻有負值、長出數值以後、選「數值」與「數值＋效果」、
    ///   別的模組三項 0 照舊不畫、兩項以上會長時的平手、節點照舊；判斷要效果 id 是自學習（只看上限會被別的 mod 拿掉效果後的殘留騙到）。
    /// - 違禁品等級（Rules.ContrabandLevelOf／ContrabandShown／ContrabandLine、WithExtras）：四級與 NONE、沒有 tag、下拉四種選法、長短前綴與一格寬拆兩行、
    ///   和熱度同時有的行序（原因 → 熱度 → 違禁品 → 其他）、顏色是遊戲提示框的淺紅。
    /// - 密碼解序器晶片（ModuleRules.CryptoChip*、MachineInfo.DesequencerChip）：六種＋認不得的、晶片上的行序（違禁品在上、種類在下）、
    ///   解序器資訊框那行的位置（進度下面、收支上面）與沒裝晶片、設定關掉兩處都不寫。
    /// - 垃圾桶看清潔服務（CassetteRules.ClearsTrashTonight）：啟用／沒啟用／讀不到；碰遊戲那一半看原始碼。
    /// - 舊設定檔的液體名稱（SettingValues.Parse）。
    /// - 兩個新設定的預設、存讀、頁面與順序；說明的例子和資訊框畫的字一樣；9 個 csv 的新 key 與佔位符；字寬照 chip_font_widths.json。
    /// 預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void Part112()
        {
            LearningGrowthTest();
            LearningLinesTest();
            ContrabandRulesTest();
            ContrabandLinesTest();
            ContrabandNoAlloc();
            CryptoChipTest();
            DesequencerMachineTest();
            TrashJanitorTest();
            LiquidNameMigration735();
            Settings112();
            Tips112();
            Words112();
            Widths112();
            Source112();
        }

        const string Learning = "MODULE_EFFECT_LEARNING_ALGORITHM";

        /// <summary>上限的三個數字（Eq 比較用）。</summary>
        static string G(ModuleGrowth g) => $"{g.Performance}/{g.Efficiency}/{g.Quality}";

        /// <summary>自學習會長哪幾項（ModuleRules.Growth）：效果 id 是自學習、上限 &gt; 0 的那幾項，上限也記著。</summary>
        static void LearningGrowthTest()
        {
            Eq(ModuleRules.EffectIds[ModuleRules.LearningIndex], Learning, "LearningIndex 指到自學習演算法");
            Check(ModuleRules.IsLearning(Learning) && !ModuleRules.IsLearning(null) && !ModuleRules.IsLearning("") && !ModuleRules.IsLearning("module_effect_learning_algorithm")
                && !ModuleRules.IsLearning("MODULE_EFFECT_PREMIUM"), "IsLearning：只認遊戲的 id（分大小寫）");
            Eq(G(ModuleRules.Growth(Learning, null, 32, 0, 0)), "32/0/0", "性能模組（16/0/0 → 上限 32/0/0）：會長性能");
            Eq(G(ModuleRules.Growth(null, Learning, 0, 32, 0)), "0/32/0", "效果 2 是自學習也算（效率模組）");
            Eq(G(ModuleRules.Growth("MODULE_EFFECT_RECEIVER", Learning, 0, 0, 16)), "0/0/16", "效果 1 是別的、效果 2 是自學習：品質模組");
            Eq(G(ModuleRules.Growth(Learning, null, 72, 0, 0)), "72/0/0", "超頻（36/−44/0）：負的那項沒有上限，只長性能");
            Eq(G(ModuleRules.Growth(Learning, null, 16, 50, 0)), "16/50/0", "優化模組（8/25/−16，模組編程器寫上自學習）：兩項都長，上限 16、50");
            Check(!ModuleRules.Growth(Learning, null, 0, 0, 0).Any, "自學習但上限都是 0（基礎值沒有正的）：不長");
            Eq(G(ModuleRules.Growth(Learning, null, -5, 0, 0)), "0/0/0", "上限是負的：不算");
            Check(!ModuleRules.Growth(null, null, 32, 0, 0).Any,
                "效果被拿掉了、上限還留著（別的 mod 用 RemoveEffectFromModule，上限 tag 沒清）：不是自學習，不長");
            Check(!ModuleRules.Growth("", "", 32, 0, 0).Any, "效果清成空字串（遊戲拿掉效果的寫法）：不是自學習");
            Check(!ModuleRules.Growth("MODULE_EFFECT_PREMIUM", "MODULE_EFFECT_TOP_MOUNT", 32, 0, 0).Any, "別的效果：不長");
            Check(!ModuleGrowth.None.Any && !default(ModuleGrowth).Any, "None／default：都不長");
            var g = new ModuleGrowth(16, 50, 0);
            Check(g.Max(ModuleStat.Performance) == 16 && g.Max(ModuleStat.Efficiency) == 50 && g.Max(ModuleStat.Quality) == 0 && g.Any, "Max 照項目拿上限");
        }

        /// <summary>自學習的加成那行：+0 白字、贏過負的、長出數值以後照舊、並列時取上限大的、兩種模式都畫、其他照舊。</summary>
        static void LearningLinesTest()
        {
            var perf = new ModuleGrowth(32, 0, 0);
            Eq(ModuleRules.BonusLine(EnL, 0, 0, 0, perf)?.Text, "Perf +0%", "性能模組還沒長：Perf +0%（0 也加 +）");
            Eq(ModuleRules.BonusLine(EnL, 0, 0, 0, perf)?.Color, LineColor.White, "+0% 白字");
            Eq(ModuleRules.BonusLine(EnL, 0, 0, 0, perf)?.Kind, LineKind.ModuleBonus, "種類照舊是 ModuleBonus（資訊框擺到那一塊）");
            Eq(ModuleRules.BonusLine(HantL, 0, 0, 0, perf)?.Text, "性能 +0%", "繁中：性能 +0%");
            var overclock = new ModuleGrowth(72, 0, 0);
            Eq(ModuleRules.BonusLine(EnL, 0, -44, 0, overclock)?.Text, "Perf +0%", "超頻 0/−44/0：寫會長的那項 Perf +0%（0 贏過負的）");
            Eq(ModuleRules.BonusLine(HansL, 0, -44, 0, overclock)?.Text, "性能 +0%", "簡中超頻：性能 +0%");
            Eq(ModuleRules.BonusLine(EnL, 0, -44, 0)?.Text, "Eff -44%", "沒有 growth（不是自學習的超頻被削成 0，照理不會有）：照舊寫最大的那項 -44");
            Eq(ModuleRules.BonusLine(EnL, 1, -44, 0, overclock)?.Text, "Perf +1%", "運作一次以後：Perf +1%（照原本的規則）");
            Eq(ModuleRules.BonusLine(EnL, 5, 0, 0, perf)?.Text, "Perf +5%", "長到 5：Perf +5%");
            Eq(ModuleRules.BonusLine(EnL, -16, 0, 0, new ModuleGrowth(0, 64, 0))?.Text, "Eff +0%", "環保（−16/32/0）還沒長：Eff +0%（贏過 −16）");
            Eq(ModuleRules.BonusLine(EnL, -8, -15, 0, new ModuleGrowth(0, 0, 50))?.Text, "Qual +0%", "精煉（−8/−15/25）還沒長：Qual +0%");
            // 決定 737：優化模組（8/25/−16）寫上自學習，上限性能 16、效率 50；每晚兩項各 +1，性能到 16 停、效率長到 50
            var stream = new ModuleGrowth(16, 50, 0);
            foreach (var (p, e, want) in new[] { (0, 0, "Eff +0%"), (1, 1, "Eff +1%"), (5, 5, "Eff +5%"), (16, 16, "Eff +16%"), (16, 17, "Eff +17%"), (16, 50, "Eff +50%") })
                Eq(ModuleRules.BonusLine(EnL, p, e, -16, stream)?.Text, want, $"優化模組 {p}/{e}/−16：兩項並列時取上限大的效率，一路都寫效率、不會跳");
            Eq(ModuleRules.BonusLine(EnL, 6, 5, -16, stream)?.Text, "Perf +6%", "相鄰效果讓性能比效率大（寫目前值）：照舊取最大的");
            Eq(ModuleRules.BonusLine(EnL, 5, 6, -16, stream)?.Text, "Eff +6%", "效率比較大：效率");
            Eq(ModuleRules.BonusLine(EnL, 0, 0, 0, new ModuleGrowth(32, 32, 0))?.Text, "Perf +0%", "兩項上限一樣大、都是 0：照決定 201 取性能");
            Eq(ModuleRules.BonusLine(EnL, 3, 3, 0, new ModuleGrowth(32, 32, 0))?.Text, "Perf +3%", "上限一樣大、並列 3：取性能");
            Eq(ModuleRules.BonusLine(EnL, 0, 0, 0, new ModuleGrowth(0, 20, 20))?.Text, "Eff +0%", "效率、品質上限一樣大：取效率");
            Eq(ModuleRules.BonusLine(EnL, 0, 0, 0, new ModuleGrowth(0, 20, 30))?.Text, "Qual +0%", "效率、品質都會長、品質上限大：取品質");
            Eq(ModuleRules.BonusLine(EnL, 0, 2, 0, new ModuleGrowth(32, 32, 0))?.Text, "Eff +2%", "效率先長到 2：效率贏（不並列時取最大的）");
            Eq(ModuleRules.BonusLine(EnL, 4, 4, 0, new ModuleGrowth(0, 8, 0))?.Text, "Eff +4%", "並列時會長的贏過不會長的（不會長的上限算 0）");
            Eq(ModuleRules.BonusLine(EnL, 4, 4, 0)?.Text, "Perf +4%", "不是自學習的並列：照決定 201 取性能（和 1.11.x 一樣）");
            Eq(ModuleRules.BonusLine(EnL, 0, 0, 3, perf)?.Text, "Qual +3%", "會長的是性能、但品質有 +3（相鄰效果之類）：照最大的寫品質");
            Check(!ModuleRules.BonusLine(EnL, 0, 0, 0).HasValue, "報廢、空白這類三項都 0、不是自學習：照舊不畫");
            Check(ModuleRules.PickBonus(0, 0, 0, out var st, out int v, perf) && st == ModuleStat.Performance && v == 0, "PickBonus：會長的那項 0 也是候選");
            Check(!ModuleRules.PickBonus(0, 0, 0, out _, out _), "PickBonus：沒有 growth 時三項 0 照舊回 false");
            // 兩種模式都畫；「數值＋效果」時效果名稱「自學習」在上、加成在下
            var learnLine = ModuleRules.EffectLine(EnL, Learning, null);
            Eq(Join(ModuleRules.Lines(EnL, new Display { ModuleBonus = ModuleBonusMode.Values }, 0, 0, 0, learnLine, null, perf)), "Perf +0%", "選「數值」：只有 Perf +0%");
            Eq(Join(ModuleRules.Lines(EnL, All, 0, 0, 0, learnLine, null, perf)), "Learning / Perf +0%", "選「數值＋效果」：Learning、Perf +0%");
            Eq(Join(ModuleRules.Lines(HantL, All, 0, -44, 0, ModuleRules.EffectLine(HantL, Learning, null), null, overclock)), "自學習 / 性能 +0%", "繁中超頻：自學習、性能 +0%");
            Eq(Join(ModuleRules.Lines(HantL, All, 0, 0, -16, ModuleRules.EffectLine(HantL, Learning, null), null, stream)), "自學習 / 效率 +0%", "繁中優化模組：自學習、效率 +0%");
            Check(ModuleRules.Lines(EnL, new Display { ModuleBonus = ModuleBonusMode.Off }, 0, 0, 0, learnLine, null, perf) == null, "「顯示模組加成」不顯示：照舊不畫");
            Eq(Join(ModuleRules.Lines(EnL, All, 0, 0, 0, learnLine, null)), "Learning", "1.11.x 的樣子（沒有 growth）：只有效果名稱");
            Check(ModuleRules.Lines(EnL, new Display { ModuleBonus = ModuleBonusMode.Values }, 0, 0, 0) == null, "別的模組三項都 0：照舊沒有行");
            Check(ModuleRules.NodeLines(EnL, All, 0, 0, 0) == null, "節點照舊：三項 0 不畫（節點不會有自學習）");
            // 說明的例子照舊
            Check(Tips.ModuleBonus(EnL).Contains("Perf +16%"), "顯示模組加成的說明照舊是 Perf +16%");
        }

        /// <summary>違禁品的等級與設定的選法。</summary>
        static void ContrabandRulesTest()
        {
            Eq(string.Join(",", Rules.ContrabandLevelIds), "CONTRABAND_LEVEL_LOW,CONTRABAND_LEVEL_MID,CONTRABAND_LEVEL_HIGH,CONTRABAND_LEVEL_CRITICAL", "四個等級照遊戲 ContrabandHelper 的常數");
            Eq(Rules.ContrabandLevelOf("CONTRABAND_LEVEL_LOW"), 1, "低＝1");
            Eq(Rules.ContrabandLevelOf("CONTRABAND_LEVEL_MID"), 2, "中＝2");
            Eq(Rules.ContrabandLevelOf("CONTRABAND_LEVEL_HIGH"), 3, "高＝3");
            Eq(Rules.ContrabandLevelOf("CONTRABAND_LEVEL_CRITICAL"), 4, "極高＝4");
            foreach (var bad in new[] { "CONTRABAND_LEVEL_NONE", null, "", "contraband_level_high", "CONTRABAND_LEVEL_EXTREME", " CONTRABAND_LEVEL_HIGH" })
                Eq(Rules.ContrabandLevelOf(bad), 0, $"「{bad ?? "null"}」：不寫（NONE、沒有 tag、認不得的）");
            var want = new Dictionary<ContrabandMode, string>
            {
                [ContrabandMode.Off] = "----", [ContrabandMode.All] = "LMHC", [ContrabandMode.MidAndUp] = "-MHC", [ContrabandMode.HighAndUp] = "--HC",
            };
            foreach (var kv in want)
            {
                string got = string.Concat(Enumerable.Range(1, 4).Select(l => Rules.ContrabandShown(l, kv.Key) ? "LMHC"[l - 1] : '-'));
                Eq(got, kv.Value, $"{kv.Key} 寫哪幾級");
                Check(!Rules.ContrabandShown(0, kv.Key) && !Rules.ContrabandShown(5, kv.Key) && !Rules.ContrabandShown(-1, kv.Key), $"{kv.Key}：0 與範圍外不寫");
            }
            Eq(new Display().Contraband, ContrabandMode.All, "Display 預設全部");
            Eq(Display.AllOff().Contraband, ContrabandMode.Off, "全關的那份（常駐那條路）：不顯示（按住鍵才畫）");
            Eq(string.Join(",", Enum.GetNames(typeof(ContrabandMode))), "Off,All,MidAndUp,HighAndUp", "四選一的順序與存的名稱");
        }

        static ItemExtras Contra(int level, int heat = -1) => heat >= 0 ? new ItemExtras { Contraband = level, Stolen = true, Heat = heat } : new ItemExtras { Contraband = level };

        /// <summary>每行的字與顏色（白字只寫字）。</summary>
        static string Show112(List<Line> lines) => lines == null ? "null" : string.Join(" / ", lines.Select(l => l.ToString()));

        /// <summary>違禁品那行的字、顏色、長短前綴、拆兩行、行序。</summary>
        static void ContrabandLinesTest()
        {
            var en = Rules.ContrabandLine(EnL, 3).Value;
            Check(en.Text == "Contra High" && en.Short == "C High" && en.Prefix == "C" && en.Value == "High" && en.Color == LineColor.GameRed && en.Kind == LineKind.Normal && !en.Wraps,
                "英文：長 Contra High、短 C High，拆兩行是 C／High，遊戲提示框的淺紅（GameRed）");
            Eq(Rules.ContrabandLine(En, 4)?.Text, "C Crit", "英文短前綴的設定：C Crit");
            Eq(Rules.ContrabandLine(HantL, 3)?.Text, "違禁 高", "繁中：違禁 高");
            Eq(Rules.ContrabandLine(Hant, 4)?.Text, "禁 極", "繁中短：禁 極（極高寫一個字）");
            Eq(Rules.ContrabandLine(HansL, 4)?.Text, "违禁 极", "簡中：违禁 极");
            Eq(Rules.ContrabandLine(HansL, 1)?.Text, "违禁 低", "簡中：违禁 低");
            Eq(Rules.ContrabandLine(EnL, 1)?.Text + "|" + Rules.ContrabandLine(EnL, 2)?.Text, "Contra Low|Contra Mid", "英文低、中");
            Check(!Rules.ContrabandLine(EnL, 0).HasValue && !Rules.ContrabandLine(EnL, 5).HasValue, "0、範圍外：沒有那行");
            foreach (var l in new[] { 1, 2, 3, 4 }) Eq(Rules.ContrabandLine(EnL, l)?.Color, LineColor.GameRed, $"第 {l} 級也是同一個顏色（四級一樣）");
            // ExtraLines 只照 x.Contraband 與設定（ReadExtras 已經照設定篩過；這裡再照設定看一次，Display 關掉時不寫）
            Eq(Show112(Rules.ExtraLines(EnL, Contra(3), All)), "Contra High（GameRed）", "只有違禁品：一行");
            Eq(Show112(Rules.ExtraLines(EnL, Contra(3), new Display { Contraband = ContrabandMode.Off })), "", "設定不顯示：沒有");
            Eq(Show112(Rules.ExtraLines(EnL, Contra(1), new Display { Contraband = ContrabandMode.MidAndUp })), "", "中級以上：低不寫");
            Eq(Show112(Rules.ExtraLines(EnL, Contra(2), new Display { Contraband = ContrabandMode.HighAndUp })), "", "高級以上：中不寫");
            Eq(Show112(Rules.ExtraLines(EnL, Contra(4), new Display { Contraband = ContrabandMode.HighAndUp })), "Contra Crit（GameRed）", "高級以上：極高寫");
            // 行序：原因 → 熱度 → 違禁品 → 其他
            var x = Contra(3, 45);
            x.HasDurability = true;
            x.Durability = 320;
            x.DurabilityMax = 400;
            Eq(Show112(Rules.WithExtras(new List<Line> { Line.Reason("No input"), new Line("3 days") }, EnL, x, All)),
                "No input（Orange） / Heat 45%（Red） / Contra High（GameRed） / 3 days / Dur 320", "原因 → 熱度 → 違禁品 → 本來的行 → 耐久");
            Eq(Show112(Rules.WithExtras(new List<Line> { new Line("3 days") }, EnL, Contra(2), All)), "Contra Mid（GameRed） / 3 days", "沒有熱度：違禁品在熱度的位置（最上面）");
            Eq(Show112(Rules.WithExtras(Rules.WithName("Gun A", true, new List<Line> { new Line("Good") }), EnL, Contra(3, 10), All)),
                "Gun A（Name） / Heat 10%（Red） / Contra High（GameRed） / Good", "名稱 → 熱度 → 違禁品 → 本來的行");
            Eq(Show112(Rules.WithExtras(null, EnL, Contra(4, 5), All)), "Heat 5%（Red） / Contra Crit（GameRed）", "沒有本來的行（只有任何物品都有的）：熱度、違禁品");
            Eq(Show112(Rules.WithExtras(new List<Line> { new Line("x") }, EnL, Contra(3, 10), new Display { StolenHeat = false })), "Contra High（GameRed） / x",
                "熱度關著：違禁品照樣在最上面");
            Eq(Show112(Rules.WithExtras(new List<Line> { new Line("x") }, EnL, Contra(3, 10), new Display { Contraband = ContrabandMode.Off })), "Heat 10%（Red） / x",
                "違禁品關著：照 1.11.x（只有熱度）");
            Eq(Show112(Rules.WithExtras(new List<Line> { new Line("x") }, EnL, Contra(0, 10), All)), "Heat 10%（Red） / x", "不是違禁品（0）：只有熱度");
            var body = new List<Line> { new Line("x") };
            Check(ReferenceEquals(Rules.WithExtras(body, EnL, Contra(3), All), body), "有違禁品時照舊改原本的 body（不另外配置）");
            // 一格寬（和熱度一樣）：放不下時整框換短、還放不下拆兩行（FakeWidth：每個字 2.5 寬；一格可用 14.65）
            const float One = 16f - 2f * 0.675f, Two = 32f - 2f * 0.675f;
            var only = new List<Line> { Rules.ContrabandLine(EnL, 3).Value };
            Eq(Rules.ChooseForm(only, Two, FakeWidth), LabelForm.Normal, "兩格寬：Contra High 放得下（11 字 27.5 < 30.65）");
            Eq(Rules.ChooseForm(only, One, FakeWidth), LabelForm.Split, "一格寬：短的 C High 也放不下，拆兩行");
            Eq(Join(Rules.Rows(only, LabelForm.Split)), "C / High", "拆兩行：短前綴、等級各一行");
            Eq(Rules.ChooseForm(new List<Line> { Rules.ContrabandLine(HantL, 3).Value }, One, FakeWidth), LabelForm.Normal, "繁中「違禁 高」（4 字）放得下一格");
            var both = Rules.WithExtras(null, EnL, Contra(3, 45), All);
            var form = Rules.ChooseForm(both, One, FakeWidth);
            Eq(form, LabelForm.Split, "熱度＋違禁品在一格寬：一起拆");
            Eq(Join(Rules.Rows(both, form)), "H / 45% / C / High", "拆開的順序：熱度兩行、違禁品兩行");
        }

        /// <summary>
        /// 第二段審查後的效能（違禁品很多）：違禁品那行用 Strings 換語言時組好的字（每次拿到同一個字串物件，不插值）；
        /// ItemExtras 重用一份，Reset 把每個欄位都清掉；WithExtras 有本來的行時直接插進去。
        /// </summary>
        static void ContrabandNoAlloc()
        {
            foreach (var s in new[] { EnL, En, HantL, Hant, HansL })
                for (int level = 1; level <= 4; level++)
                {
                    var a = Rules.ContrabandLine(s, level).Value;
                    var b = Rules.ContrabandLine(s, level).Value;
                    Check(ReferenceEquals(a.Text, b.Text) && ReferenceEquals(a.Short, b.Short) && ReferenceEquals(a.Prefix, b.Prefix) && ReferenceEquals(a.Value, b.Value),
                        $"第 {level} 級：兩次拿到的是同一組字串（換語言時組好的，不每次插值）");
                    Eq(a.Text, s.Contraband + " " + s.ContrabandLevels[level - 1], $"第 {level} 級整行的字照這一份的前綴");
                    Eq(a.Short, s.Short.Contraband + " " + s.ContrabandLevels[level - 1], $"第 {level} 級短的照短前綴");
                    var p = Line.Prefixed(s.Contraband, s.Short.Contraband, s.ContrabandLevels[level - 1], LineColor.GameRed);
                    Check(a.Text == p.Text && a.Short == p.Short && a.Prefix == p.Prefix && a.Value == p.Value && a.Color == p.Color && a.Kind == p.Kind && a.Wraps == p.Wraps
                        && a.RichText == p.RichText && a.IsReason == p.IsReason && a.ValueTail == null, $"第 {level} 級和 Line.Prefixed 組出來的一模一樣");
                }
            // 換語言再換回來：照新的語言重組
            try
            {
                var de = LangStrings.For("de");
                Eq(Rules.ContrabandLine(de, 3)?.Text, de.Contraband + " " + de.ContrabandLevels[2], "德文：照德文的前綴與等級");
            }
            finally
            {
                LangStrings.For(Lang.En);
            }
            // ItemExtras.Reset：每個欄位都回到初始值（加欄位忘了清的話這裡會抓到）
            var x = new ItemExtras();
            foreach (var f in typeof(ItemExtras).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public))
            {
                object v = f.FieldType == typeof(bool) ? true : f.FieldType == typeof(int) ? 7 : f.FieldType == typeof(double) ? 7.5 : f.FieldType == typeof(string) ? "x" : null;
                Check(v != null, $"ItemExtras.{f.Name} 的型別測得到（{f.FieldType.Name}）");
                if (v != null) f.SetValue(x, v);
            }
            x.Reset();
            foreach (var f in typeof(ItemExtras).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public))
            {
                object def = f.FieldType.IsValueType ? Activator.CreateInstance(f.FieldType) : null;
                Check(Equals(f.GetValue(x), def), $"ItemExtras.Reset 清掉 {f.Name}");
            }
            // WithExtras：有本來的行時直接插（結果和 ExtraLines 的順序一樣）
            var extras = Contra(3, 20);
            extras.HasUses = true;
            extras.UsesLeft = 2;
            var body = new List<Line> { Line.Reason("No input"), new Line("x") };
            var expected = new List<Line> { Line.Reason("No input") };
            expected.AddRange(Rules.ExtraLines(EnL, extras, All).Take(2));
            expected.Add(new Line("x"));
            expected.AddRange(Rules.ExtraLines(EnL, extras, All).Skip(2));
            Eq(Show112(Rules.WithExtras(body, EnL, extras, All)), Show112(expected), "WithExtras 直接插：原因、熱度、違禁品、本來的行、使用次數（和 ExtraLines 的順序一樣）");
            Check(Rules.WithExtras(null, EnL, new ItemExtras(), All) == null, "沒有本來的行、也沒有任何一行：照舊回 null");
            var empty = new List<Line> { new Line("x") };
            Check(ReferenceEquals(Rules.WithExtras(empty, EnL, new ItemExtras(), All), empty) && empty.Count == 1, "有本來的行、沒有附加的：原樣回去");
        }

        /// <summary>密碼解序器晶片：六種＋認不得的、晶片上的行與行序。</summary>
        static void CryptoChipTest()
        {
            Eq(string.Join(",", ModuleRules.CryptoChipIds), "crypto_module_cmd,crypto_module_sec,crypto_module_med,crypto_module_eng,crypto_module_sup,crypto_module_ser",
                "六種照遊戲 ModuleDirectory 的 identifier（指揮、治安、醫療、工程、補給、服務）");
            for (int i = 0; i < 6; i++) Eq(ModuleRules.CryptoChipIndex(ModuleRules.CryptoChipIds[i]), i, $"CryptoChipIndex({ModuleRules.CryptoChipIds[i]})");
            foreach (var bad in new[] { null, "", "CRYPTO_MODULE_CMD", "crypto_module_rsc", "cmd_keycard", "printer_chip_rds" })
                Eq(ModuleRules.CryptoChipIndex(bad), -1, $"認不得「{bad ?? "null"}」（別的 mod 加的晶片不畫）");
            var table = new (Strings s, string want)[]
            {
                (EnL, "Cmd,Sec,Med,Eng,Sup,Svc"), (HansL, "指挥,治安,医疗,工程,补给,服务"), (HantL, "指揮,治安,醫療,工程,補給,服務"),
            };
            foreach (var (s, want) in table)
            {
                Eq(string.Join(",", Enumerable.Range(0, 6).Select(i => ModuleRules.CryptoChipText(s, i))), want, $"六種的字：{want}");
                Check(ReferenceEquals(s.CryptoChips, s.Short.CryptoChips), "長短兩份共用同一張表（不跟前綴長短換）");
            }
            Check(ModuleRules.CryptoChipText(EnL, -1) == null && ModuleRules.CryptoChipText(EnL, 6) == null && !ModuleRules.CryptoChipLine(EnL, -1).HasValue, "認不得：沒有那行");
            var line = ModuleRules.CryptoChipLine(HantL, 0).Value;
            Check(line.Text == "指揮" && line.Short == "指揮" && line.Prefix == null && line.Color == LineColor.White && line.Kind == LineKind.Normal && !line.Wraps,
                "晶片上那行：白字、沒有前綴、長短一樣、不換行");
            // 晶片上的行序：違禁品那行在上、種類貼最下面；名稱照「顯示其他物品名稱」在最前面
            List<Line> Chip(int i) => new List<Line> { ModuleRules.CryptoChipLine(HantL, i).Value };
            Eq(Show112(Rules.WithExtras(Chip(0), HantL, Contra(4), All)), "違禁 極（GameRed） / 指揮", "指揮晶片（極高）：違禁 極、指揮（違禁品在上，前的原則）");
            Eq(Show112(Rules.WithExtras(Chip(5), HantL, Contra(1, 30), All)), "熱度 30%（Red） / 違禁 低（GameRed） / 服務", "偷來的服務晶片：熱度、違禁品、種類");
            Eq(Show112(Rules.WithExtras(Rules.WithName("備用", true, Chip(1)), HantL, Contra(3), All)), "備用（Name） / 違禁 高（GameRed） / 治安", "取過名的：名稱在最前面");
            Eq(Show112(Rules.WithExtras(Chip(2), HantL, Contra(2), new Display { Contraband = ContrabandMode.HighAndUp })), "醫療", "高級以上：醫療（中）只剩種類");
        }

        /// <summary>解序器的資訊框：晶片種類那行在進度下面、收支上面；沒裝、認不得、設定關掉都不寫。</summary>
        static void DesequencerMachineTest()
        {
            MachineInfo Deseq(string chip, Reason reason = Reason.None, int output = 0) => new MachineInfo
            {
                HasProgress = reason == Reason.None, ProgressCurrent = 40, ProgressTarget = 100, ProgressSpeed = 24, Reason = reason,
                Power = PowerKind.Battery, Energy = 87, TonightNet = 5, OutputCount = output, DesequencerChip = chip,
            };
            Eq(Join(Rules.MachineLines(HantL, Deseq("指揮"), All)), "剩3天 / 指揮 / +5kJ / 87kJ", "解序中：進度、指揮、收支、電");
            Eq(Join(Rules.MachineLines(EnL, Deseq("Cmd"), All)), "3 days / Cmd / +5kJ / 87kJ", "英文：3 days、Cmd");
            Eq(Join(Rules.MachineLines(HantL, Deseq("治安", output: 1), All)), "剩3天 / 治安 / 成品 1 / +5kJ / 87kJ", "產出格有門卡：種類緊接進度、成品在它下面（Claude 定的）");
            Eq(Join(Rules.MachineLines(HantL, Deseq(null, Reason.NoChip), All)), "缺晶片 / +5kJ / 87kJ", "沒裝晶片：不寫那行（原因寫缺晶片）");
            Eq(Join(Rules.MachineLines(HantL, Deseq("指揮", Reason.NoCard), All)), "缺鑰匙卡 / 指揮 / +5kJ / 87kJ", "裝了晶片、缺卡：原因、指揮、收支、電");
            Eq(Join(Rules.MachineLines(HantL, Deseq("指揮"), new Display { DesequencerChipType = false })), "剩3天 / +5kJ / 87kJ", "設定關掉：解序器上不寫");
            Eq(Join(Rules.MachineLines(HantL, Deseq("指揮"), new Display { MachineProgress = false, MachineReason = false })), "指揮 / +5kJ / 87kJ",
                "不跟「顯示進度」「顯示原因」");
            Eq(Join(Rules.MachineLines(HantL, Deseq(""), All)), "剩3天 / +5kJ / 87kJ", "空字串：不寫");
            // 解序器本身是違禁品（中）：違禁品那行插在原因下面
            Eq(Show112(Rules.WithExtras(Rules.MachineLines(HantL, Deseq("指揮", Reason.NoCard), All), HantL, Contra(2), All)),
                "缺鑰匙卡（Orange） / 違禁 中（GameRed） / 指揮 / +5kJ（Green） / 87kJ", "解序器的資訊框：原因、違禁品、種類、收支、電");
            Check(new Display().DesequencerChipType && !Display.AllOff().DesequencerChipType, "Display：預設開、全關的那份是關");
            Check(new MachineInfo().DesequencerChip == null, "MachineInfo 預設沒有晶片");
            // 決定 738：解序中寫機器自己記的門卡（會寫哪種），沒在解序時寫晶片格的晶片
            Eq(string.Join(",", ModuleRules.CryptoKeycardIds), "cmd_keycard,sec_keycard,med_keycard,eng_keycard,sup_keycard,ser_keycard",
                "六種晶片寫的門卡（ModuleDirectory 的 DESEQUENCER_TARGET_ID_TAG），順序和 CryptoChipIds 一樣");
            for (int i = 0; i < 6; i++) Eq(ModuleRules.CryptoKeycardIndex(ModuleRules.CryptoKeycardIds[i]), i, $"CryptoKeycardIndex({ModuleRules.CryptoKeycardIds[i]})");
            foreach (var bad in new[] { null, "", "CMD_KEYCARD", "rsc_keycard", "crypto_module_cmd", "blank_keycard" })
                Eq(ModuleRules.CryptoKeycardIndex(bad), -1, $"門卡認不得「{bad ?? "null"}」：不寫");
            Check(ModuleRules.IsDesequencing("STATE_DESEQUENCING") && !ModuleRules.IsDesequencing("STATE_READY") && !ModuleRules.IsDesequencing(null)
                && !ModuleRules.IsDesequencing("") && !ModuleRules.IsDesequencing("state_desequencing"), "IsDesequencing：只認 STATE_DESEQUENCING（分大小寫）");
            const string Working = "STATE_DESEQUENCING", Ready = "STATE_READY";
            Eq(ModuleRules.DesequencerChipIndex(Working, "cmd_keycard", 0), 0, "解序中、晶片格還是指揮晶片：指揮");
            Eq(ModuleRules.DesequencerChipIndex(Working, "cmd_keycard", 5), 0, "解序中換成服務晶片：照舊寫指揮（機器記的那份，做完寫的是指揮卡）");
            Eq(ModuleRules.DesequencerChipIndex(Working, "sec_keycard", -1), 1, "解序中拿走晶片：照舊寫治安");
            Eq(ModuleRules.DesequencerChipIndex(Working, "modded_keycard", 2), -1, "解序中、機器記的門卡認不得（別的 mod 的晶片）：不寫（不退回晶片格）");
            Eq(ModuleRules.DesequencerChipIndex(Working, null, 2), -1, "解序中、機器沒記門卡：不寫");
            Eq(ModuleRules.DesequencerChipIndex(Ready, "cmd_keycard", 3), 3, "沒在解序（就緒）：寫晶片格的晶片（機器上留著上次的門卡不管）");
            Eq(ModuleRules.DesequencerChipIndex(Ready, "cmd_keycard", -1), -1, "沒在解序、沒裝晶片：不寫（原因寫缺晶片）");
            Eq(ModuleRules.DesequencerChipIndex(null, null, 4), 4, "讀不到狀態（舊的機器）：照晶片格");
            Eq(ModuleRules.CryptoChipText(HantL, ModuleRules.DesequencerChipIndex(Working, "eng_keycard", 0)), "工程", "解序中寫工程卡：資訊框寫「工程」");
        }

        /// <summary>垃圾桶看清潔服務（TODO 的 bug；CassetteRules.ClearsTrashTonight）：只有啟用中才扣。</summary>
        static void TrashJanitorTest()
        {
            Check(CassetteRules.ClearsTrashTonight(true), "清潔服務啟用中（解鎖、勾了）：今晚清垃圾桶，扣掉");
            Check(!CassetteRules.ClearsTrashTonight(false), "沒啟用（沒解鎖或沒勾）：不清，不扣");
            Check(!CassetteRules.ClearsTrashTonight(null), "讀不到（找不到服務、遊戲拿掉了成員）：不扣（Claude 定的，照晶片助手）");
        }

        /// <summary>舊設定檔的液體名稱：沒有 ShowLiquidName、有 ShowWaterPurity 而且是不顯示時，液體名稱也不顯示。</summary>
        static void LiquidNameMigration735()
        {
            var name = SettingDefs.ShowLiquidName;
            int Read(Dictionary<string, string> raw, List<string> problems = null) => SettingValues.Parse(raw, problems ?? new List<string>()).Get(name);
            Eq(Read(new Dictionary<string, string> { ["ShowWaterPurity"] = "Off" }), (int)LiquidNameMode.Off, "沒有 key＋純度不顯示：液體名稱不顯示");
            Eq(Read(new Dictionary<string, string> { ["ShowWaterPurity"] = " off " }), (int)LiquidNameMode.Off, "純度 off（不分大小寫、去空白）：也推");
            Eq(Read(new Dictionary<string, string> { ["ShowWaterPurity"] = "false" }), (int)LiquidNameMode.Off, "純度是以前開關的 false（讀成不顯示）：也推");
            foreach (var p in new[] { "Whole", "OneDecimal", "TwoDecimals", "true" })
                Eq(Read(new Dictionary<string, string> { ["ShowWaterPurity"] = p }), (int)LiquidNameMode.BeforePurity, $"沒有 key＋純度 {p}：預設純度前");
            var problems = new List<string>();
            Eq(Read(new Dictionary<string, string> { ["ShowWaterPurity"] = "bogus" }, problems), (int)LiquidNameMode.BeforePurity, "純度是壞值（退回預設一位小數）：預設純度前");
            Eq(problems.Count, 1, "壞值照舊記一個問題");
            Eq(Read(new Dictionary<string, string>()), (int)LiquidNameMode.BeforePurity, "兩個都沒寫：預設純度前");
            Eq(Read(new Dictionary<string, string> { ["ShowWaterPurity"] = "Off", ["ShowLiquidName"] = "AfterPurity" }), (int)LiquidNameMode.AfterPurity, "有 key：照它自己的值（純度後）");
            Eq(Read(new Dictionary<string, string> { ["ShowWaterPurity"] = "Off", ["ShowLiquidName"] = "BeforePurity" }), (int)LiquidNameMode.BeforePurity,
                "有 key（純度前、純度不顯示）：照它自己的值，不推");
            Eq(Read(new Dictionary<string, string> { ["ShowWaterPurity"] = "Whole", ["ShowLiquidName"] = "Off" }), (int)LiquidNameMode.Off, "有 key 是不顯示：照它");
            Eq(Read(new Dictionary<string, string> { ["ShowWaterPurity"] = "Off", ["ShowLiquidName"] = "  " }), (int)LiquidNameMode.Off, "ShowLiquidName 是空白（算沒寫）：照純度推");
            problems.Clear();
            Eq(Read(new Dictionary<string, string> { ["ShowWaterPurity"] = "Off", ["ShowLiquidName"] = "bogus" }, problems), (int)LiquidNameMode.BeforePurity,
                "ShowLiquidName 有寫但是壞值：退回預設（有 key 就不推）");
            var v = SettingValues.Parse(new Dictionary<string, string> { ["ShowWaterPurity"] = "Off" }, new List<string>());
            Eq(v.Get(SettingDefs.ShowWaterPurity), (int)PurityFormat.Off, "純度照舊是不顯示");
            Check(v.Entries().Any(e => e.key == "ShowLiquidName" && e.name == "Off"), "存回去時寫 ShowLiquidName＝Off（下次照它自己的值）");
            var notes = new List<string>();
            Eq(SettingValues.FromOldConfig(new Dictionary<string, string> { ["ShowWaterPurity"] = "false" }, new List<string>(), notes).Get(name), (int)LiquidNameMode.Off,
                "從 1.3.0 以前的 ModConfig 搬：純度 false → 液體名稱也不顯示");
            // 液量也關著時「顯示機器裡的液體」照舊是灰的（三個都不顯示）：照舊的推法，這裡只看三個值
            var all3 = SettingValues.Parse(new Dictionary<string, string> { ["ShowWaterPurity"] = "Off", ["ShowWaterVolume"] = "Off" }, new List<string>());
            Check(all3.Get(SettingDefs.ShowWaterVolume) == 0 && all3.Get(SettingDefs.ShowWaterPurity) == (int)PurityFormat.Off && all3.Get(name) == (int)LiquidNameMode.Off,
                "液量、純度都關的舊設定檔：液體名稱也關（三個都不顯示）");
        }

        /// <summary>兩個新設定：種類、key、預設、頁面與順序、存讀、恢復預設、不影響全店快照。</summary>
        static void Settings112()
        {
            var c = SettingDefs.ShowContrabandLevel;
            Check(c.IsChoice && c.Key == "ShowContrabandLevel" && c.Page == SettingPage.Items, "顯示違禁品等級：下拉、物品頁、key 定了不改");
            Eq(string.Join(",", c.Choices), "Off,All,MidAndUp,HighAndUp", "存的名稱");
            Eq(c.Default, (int)ContrabandMode.All, "預設全部");
            Eq(c.Index, SettingDefs.ShowStolenHeat.Index + 1, "排在顯示贓物熱度正下面");
            Check(c.OldTrue < 0 && c.OldFalse < 0, "新的 key，沒有以前的開關值要搬");
            var d = SettingDefs.ShowDesequencerChipType;
            Check(d.IsToggle && d.Default == 1 && d.Key == "ShowDesequencerChipType" && d.Page == SettingPage.Items, "顯示密碼解序器晶片種類：開關、預設開、key 定了不改");
            Eq(d.Index, SettingDefs.ShowSpecialModuleNames.Index + 1, "排在顯示特殊模組名稱正下面");
            foreach (var def in new[] { c, d })
            {
                Check(!SettingDefs.AffectsSnapshot(def), $"{def.Key}：不影響全店快照（只管資訊框的字）");
                Check(!SettingDefs.TipReadsSettings(def), $"{def.Key}：說明不跟別的設定（建列的時候組好）");
            }
            var problems = new List<string>();
            Eq(SettingValues.Parse(new Dictionary<string, string>(), problems).Get(c), 1, "舊的 settings.json 沒有 key：全部");
            Check(SettingValues.Parse(new Dictionary<string, string>(), problems).On(d), "沒有 key：開");
            Eq(problems.Count, 0, "沒有 key：不算問題");
            Eq(SettingValues.Parse(new Dictionary<string, string> { ["ShowContrabandLevel"] = "HighAndUp" }, problems).Get(c), 3, "讀 HighAndUp");
            Eq(SettingValues.Parse(new Dictionary<string, string> { ["ShowContrabandLevel"] = " midandup " }, problems).Get(c), 2, "不分大小寫、去空白");
            Check(!SettingValues.Parse(new Dictionary<string, string> { ["ShowDesequencerChipType"] = "false" }, problems).On(d), "讀 false：關");
            Eq(problems.Count, 0, "讀得懂的不記問題");
            Eq(SettingValues.Parse(new Dictionary<string, string> { ["ShowContrabandLevel"] = "true" }, problems).Get(c), 1, "true（不是以前的開關）：讀不懂、用預設");
            Eq(problems.Count, 1, "壞值記一個問題");
            var v = new SettingValues();
            v.Set(c, (int)ContrabandMode.MidAndUp);
            v.Set(d, 0);
            var raw = v.Entries().ToDictionary(e => e.key, e => e.kind == SettingKind.Toggle ? (e.value != 0 ? "true" : "false") : e.name);
            Eq(raw["ShowContrabandLevel"], "MidAndUp", "寫出名稱 MidAndUp");
            Eq(raw["ShowDesequencerChipType"], "false", "寫出 false");
            var back = SettingValues.Parse(raw, problems);
            Check(back.Get(c) == 2 && !back.On(d), "寫出、讀回");
            Check(!v.PageIsDefault(SettingPage.Items) && v.ResetPage(SettingPage.Items) == 2 && v.Get(c) == 1 && v.On(d), "恢復物品頁的預設：兩個都回去");
            // 設定 → Display（原始碼：Settings.ReadDisplay）
            string settings = File.ReadAllText(Path.Combine(SourceDir(), "..", "src", "Settings.cs"));
            Check(settings.Contains("Contraband = (ContrabandMode)Get(SettingDefs.ShowContrabandLevel),") && settings.Contains("DesequencerChipType = On(SettingDefs.ShowDesequencerChipType),"),
                "Settings.ReadDisplay：兩個新設定");
        }

        /// <summary>說明：例子由 Tips 用資訊框同一個組法填，9 種語言都填得完、和資訊框畫的字一樣。</summary>
        static void Tips112()
        {
            var csvs = AllCsvs();
            try
            {
                foreach (var l in AllLangs)
                {
                    var s = LangStrings.For(l);
                    string sh = csvs[l]["info_contraband_short"] + " " + csvs[l]["info_contraband_high"];
                    string lo = csvs[l]["info_contraband_long"] + " " + csvs[l]["info_contraband_high"];
                    string tip = SettingDefs.ShowContrabandLevel.Tip(s);
                    Eq(tip, csvs[l]["cfg_contraband_level_tip"].Replace("{0}", sh).Replace("{1}", lo), $"{l} 違禁品等級的說明：短「{sh}」長「{lo}」");
                    Check(!tip.Contains('{'), $"{l} 違禁品等級的說明填完");
                    Check(tip.Contains(Rules.ContrabandLine(s.Short, 3).Value.Text) && tip.Contains(Rules.ContrabandLine(s, 3).Value.Text), $"{l} 例子和資訊框畫的字一樣");
                    string chip = SettingDefs.ShowDesequencerChipType.Tip(s);
                    Eq(chip, csvs[l]["cfg_desequencer_chip_type_tip"].Replace("{0}", csvs[l]["info_crypto_chip_cmd"]), $"{l} 晶片種類的說明：例子是指揮晶片的字");
                    Check(!chip.Contains('{') && chip.Contains(ModuleRules.CryptoChipLine(s, 0).Value.Text), $"{l} 晶片種類的說明填完、和資訊框畫的字一樣");
                }
                Eq(Tips.ContrabandLevel(LangStrings.For(Lang.En)),
                    "Show how serious a piece of contraband is.\nOff = don't show\nAll = all four levels\nMid and up = skip Low\nHigh and up = only High and Critical\nShort: C High\nLong: Contra High",
                    "en 違禁品等級的說明");
                Eq(Tips.ContrabandLevel(LangStrings.For(Lang.ZhHant)),
                    "顯示違禁品的等級。\n不顯示＝不顯示違禁品等級\n全部＝四個等級都顯示\n中級以上＝不顯示低級\n高級以上＝只顯示高級和高危級\n短：禁 高\n長：違禁 高", "zh-Hant 違禁品等級的說明");
                Eq(Tips.ContrabandLevel(LangStrings.For(Lang.ZhHans)),
                    "显示违禁品的等级。\n不显示＝不显示违禁品等级\n全部＝四个等级都显示\n中级以上＝不显示低级\n高级以上＝只显示高级和高危级\n短：禁 高\n长：违禁 高", "zh 違禁品等級的說明");
                Eq(Tips.DesequencerChipType(LangStrings.For(Lang.En)),
                    "Show which type a Cryptographic Desequencer Chip is, for example Cmd, on the chip and on the Cryptographic Desequencer it's in. While desequencing, the Desequencer shows which keycard it's making.",
                    "en 晶片種類的說明（補解序中那句）");
                Eq(Tips.DesequencerChipType(LangStrings.For(Lang.ZhHant)),
                    "顯示密碼解序器晶片是哪一種，例如指揮；晶片上和裝著它的密碼解序器上都會寫。正在解序時，密碼解序器上寫的是正在做哪一種鑰匙卡。", "zh-Hant 晶片種類的說明");
                Eq(Tips.DesequencerChipType(LangStrings.For(Lang.ZhHans)),
                    "显示密码解序器芯片是哪一种，例如指挥；芯片上和装着它的密码解序器上都会写。正在解序时，密码解序器上写的是正在做哪一种钥匙卡。", "zh 晶片種類的說明");
            }
            finally
            {
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>9 種語言的新字：en／zh／zh-Hant 逐字、6 種語言翻好、佔位符、說明的選項那幾行和下拉的字一樣、資訊框的字。</summary>
        static void Words112()
        {
            var csvs = AllCsvs();
            var finals = new (string key, string en, string zh, string hant)[]
            {
                ("cfg_contraband_level", "Show contraband level", "显示违禁品等级", "顯示違禁品等級"),
                ("cfg_contraband_level_tip",
                    "Show how serious a piece of contraband is.\nOff = don't show\nAll = all four levels\nMid and up = skip Low\nHigh and up = only High and Critical\nShort: {0}\nLong: {1}",
                    "显示违禁品的等级。\n不显示＝不显示违禁品等级\n全部＝四个等级都显示\n中级以上＝不显示低级\n高级以上＝只显示高级和高危级\n短：{0}\n长：{1}",
                    "顯示違禁品的等級。\n不顯示＝不顯示違禁品等級\n全部＝四個等級都顯示\n中級以上＝不顯示低級\n高級以上＝只顯示高級和高危級\n短：{0}\n長：{1}"),
                ("opt_mid_and_up", "Mid and up", "中级以上", "中級以上"),
                ("opt_high_and_up", "High and up", "高级以上", "高級以上"),
                ("cfg_desequencer_chip_type", "Show Desequencer chip type", "显示密码解序器芯片种类", "顯示密碼解序器晶片種類"),
                ("cfg_desequencer_chip_type_tip",
                    "Show which type a Cryptographic Desequencer Chip is, for example {0}, on the chip and on the Cryptographic Desequencer it's in. While desequencing, the Desequencer shows which keycard it's making.",
                    "显示密码解序器芯片是哪一种，例如{0}；芯片上和装着它的密码解序器上都会写。正在解序时，密码解序器上写的是正在做哪一种钥匙卡。",
                    "顯示密碼解序器晶片是哪一種，例如{0}；晶片上和裝著它的密碼解序器上都會寫。正在解序時，密碼解序器上寫的是正在做哪一種鑰匙卡。"),
            };
            foreach (var (key, en, zh, hant) in finals)
            {
                Eq(csvs["en"][key], en, $"en {key} 的定稿");
                Eq(csvs["zh"][key], zh, $"zh {key} 的定稿");
                Eq(csvs["zh-Hant"][key], hant, $"zh-Hant {key} 的定稿");
                CheckTranslated(csvs, key, en);
            }
            // 資訊框的字：en／zh／zh-Hant 逐字
            var info = new (string key, string en, string zh, string hant)[]
            {
                ("info_contraband_short", "C", "禁", "禁"), ("info_contraband_long", "Contra", "违禁", "違禁"),
                ("info_contraband_low", "Low", "低", "低"), ("info_contraband_mid", "Mid", "中", "中"),
                ("info_contraband_high", "High", "高", "高"), ("info_contraband_critical", "Crit", "极", "極"),
                ("info_crypto_chip_cmd", "Cmd", "指挥", "指揮"), ("info_crypto_chip_sec", "Sec", "治安", "治安"), ("info_crypto_chip_med", "Med", "医疗", "醫療"),
                ("info_crypto_chip_eng", "Eng", "工程", "工程"), ("info_crypto_chip_sup", "Sup", "补给", "補給"), ("info_crypto_chip_ser", "Svc", "服务", "服務"),
            };
            foreach (var (key, en, zh, hant) in info)
            {
                Eq(csvs["en"][key], en, $"en {key}");
                Eq(csvs["zh"][key], zh, $"zh {key}");
                Eq(csvs["zh-Hant"][key], hant, $"zh-Hant {key}");
            }
            string[] chipKeys = { "cmd", "sec", "med", "eng", "sup", "ser" }, levelKeys = { "low", "mid", "high", "critical" };
            foreach (var l in AllLangs)
            {
                var c = csvs[l];
                foreach (var k in finals.Select(f => f.key).Concat(info.Select(i => i.key)))
                    Check(c.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v) && v == v.Trim(), $"{l} 有 {k}、有字、前後沒有空白");
                foreach (var k in info.Select(i => i.key)) Check(!c[k].Contains('\n') && !c[k].Contains(' '), $"{l} {k} 一行、不含空白");
                Eq(chipKeys.Select(k => c["info_crypto_chip_" + k]).Distinct().Count(), 6, $"{l} 六種晶片的字不重複（看得出是哪一種）");
                Eq(levelKeys.Select(k => c["info_contraband_" + k]).Distinct().Count(), 4, $"{l} 四個等級的字不重複");
                Check(c["info_contraband_short"] != c["info_contraband_long"], $"{l} 違禁品的長短前綴不一樣");
                // 前綴不撞字（第二段翻譯檢查後補：法文原本的 C 和零件的 C 一樣）：違禁品的短前綴不和同一個 csv 其他短前綴一樣，長的不和其他長前綴一樣。
                // 比的範圍（複審後補）：info_prefix_*_short／_long，加上同一個資訊框會和違禁品那行並排的另外兩種：
                // 槍的六項 info_gun_stat_*_short／_long（槍是違禁品），和不分長短、兩種寫法都用的 info_prefix_*（神經核心的加成前綴、槍的大小）
                foreach (var (suffix, mine) in new[] { ("_short", c["info_contraband_short"]), ("_long", c["info_contraband_long"]) })
                {
                    bool Other(string key) =>
                        key.StartsWith("info_prefix_", StringComparison.Ordinal)
                            && (key.EndsWith(suffix, StringComparison.Ordinal) || !key.EndsWith("_short", StringComparison.Ordinal) && !key.EndsWith("_long", StringComparison.Ordinal))
                        || key.StartsWith("info_gun_stat_", StringComparison.Ordinal) && key.EndsWith(suffix, StringComparison.Ordinal);
                    var same = c.Where(kv => Other(kv.Key) && kv.Value == mine).Select(kv => kv.Key).ToList();
                    Check(same.Count == 0, $"{l} 違禁品的{(suffix == "_short" ? "短" : "長")}前綴「{mine}」不和其他前綴撞字{(same.Count > 0 ? "：" + string.Join("、", same) : "")}");
                }
                Check(c.Keys.Count(k => k.StartsWith("info_prefix_", StringComparison.Ordinal) && k.EndsWith("_short", StringComparison.Ordinal)) >= 8, $"{l} 比得到其他短前綴（成品、熱度、使用次數…）");
                // 說明的選項那幾行和下拉的字一樣；最後兩行是短、長的例子
                var rows = c["cfg_contraband_level_tip"].Split('\n');
                string sep = OptionSep(l);
                Check(rows.Length == 7 && rows[1].StartsWith(c["opt_dont_show"] + sep, StringComparison.Ordinal) && rows[2].StartsWith(c["opt_all"] + sep, StringComparison.Ordinal)
                    && rows[3].StartsWith(c["opt_mid_and_up"] + sep, StringComparison.Ordinal) && rows[4].StartsWith(c["opt_high_and_up"] + sep, StringComparison.Ordinal)
                    && rows[5].EndsWith("{0}", StringComparison.Ordinal) && rows[6].EndsWith("{1}", StringComparison.Ordinal),
                    $"{l} 違禁品等級說明：四個選項那行和下拉的字一樣，{{0}} 短、{{1}} 長");
                Check(c["cfg_desequencer_chip_type_tip"].Contains("{0}") && !c["cfg_desequencer_chip_type_tip"].Contains("{1}"), $"{l} 晶片種類的說明只有 {{0}}");
            }
            try
            {
                foreach (var l in AllLangs)
                {
                    LangStrings.For(l);
                    var c = csvs[l];
                    Eq(SettingDefs.ShowContrabandLevel.Label(), c["cfg_contraband_level"], $"{l} 違禁品等級的名稱");
                    Eq(string.Join("｜", SettingDefs.ShowContrabandLevel.ChoiceLabels.Select(f => f())),
                        string.Join("｜", c["opt_dont_show"], c["opt_all"], c["opt_mid_and_up"], c["opt_high_and_up"]), $"{l} 下拉的四個字（不顯示、全部沿用現有的字）");
                    Eq(SettingDefs.ShowDesequencerChipType.Label(), c["cfg_desequencer_chip_type"], $"{l} 晶片種類的名稱");
                    var s = LangStrings.For(l);
                    Eq(string.Join(",", s.ContrabandLevels), string.Join(",", levelKeys.Select(k => c["info_contraband_" + k])), $"{l} Strings.ContrabandLevels 照 csv");
                    Eq(s.Contraband + "|" + s.Short.Contraband, c["info_contraband_long"] + "|" + c["info_contraband_short"], $"{l} 前綴長短照 csv（WithLongPrefixes 換）");
                    Eq(string.Join(",", s.CryptoChips), string.Join(",", chipKeys.Select(k => c["info_crypto_chip_" + k])), $"{l} Strings.CryptoChips 照 csv");
                }
            }
            finally
            {
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>
        /// 字寬（照 tools/chip_widths.py --write 的 chip_font_widths.json，中字級 4.5）：違禁品的前綴與四個等級各自 ≤ 一格寬 14.65（拆兩行時各自一行），
        /// 密碼解序器晶片的字 ≤ 15.425（照印表機晶片）。讀不到 json 時跳過。
        /// </summary>
        static void Widths112()
        {
            string path = Path.Combine(SourceDir(), "chip_font_widths.json");
            if (!File.Exists(path)) { Console.WriteLine("（沒有 chip_font_widths.json：違禁品、密碼解序器晶片的字寬不量；在私人 repo 跑 tools/chip_widths.py --write 產生）"); return; }
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            Dictionary<string, double> Tab(string name) => doc.RootElement.GetProperty(name).EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetDouble());
            var western = Tab("western");
            var japanese = Tab("japanese");
            float size = Rules.FontSize(TextSize.Medium);
            double pad = size * Rules.PaddingRatio;
            var csvs = AllCsvs(); // 讀一次就好：ReadCsv 每讀一份都逐行檢查格式
            foreach (var (group, prefix, pads, slack, limit) in new[] { ("contraband", "info_contraband_", 2, 0.0, 14.65), ("crypto", "info_crypto_chip_", 1, 0.1, 15.425) })
            {
                if (doc.RootElement.TryGetProperty("groups", out var groups) && groups.TryGetProperty(group, out var g))
                    Check(g.GetProperty("prefix").GetString() == prefix && g.GetProperty("pads").GetInt32() == pads && Math.Abs(g.GetProperty("slack").GetDouble() - slack) < 1e-9,
                        $"工具的 {group} 那組：{prefix}、扣 {pads} 邊內距、容差 {slack}");
                else Check(false, $"chip_font_widths.json 有 groups.{group}（重跑 tools/chip_widths.py --write）");
                double available = 16.0 - pads * pad + slack;
                Eq(Math.Round(available, 3), limit, $"{group} 的上限 {limit}");
                foreach (var l in AllLangs)
                {
                    bool west = l != "ja" && !l.StartsWith("zh", StringComparison.Ordinal);
                    var tab = west ? western : japanese;
                    foreach (var kv in csvs[l].Where(kv => kv.Key.StartsWith(prefix, StringComparison.Ordinal)))
                    {
                        var missing = west ? kv.Value.Where(ch => !tab.ContainsKey(ch.ToString())).Distinct().ToList() : new List<char>();
                        if (missing.Count > 0) { Check(false, $"{l} {kv.Key}「{kv.Value}」有表裡沒有的字 {string.Concat(missing)}：重跑 tools/chip_widths.py --write"); continue; }
                        double w = kv.Value.Sum(ch => tab.TryGetValue(ch.ToString(), out var v) ? v : 1.0) * size;
                        Check(w <= available + 0.001, $"{l} {kv.Key}「{kv.Value}」寬 {w:0.00}，上限 {limit}");
                    }
                }
            }
        }

        /// <summary>碰 Unity 那一半的原始碼：讀 tag、晶片與解序器、垃圾桶看清潔服務。</summary>
        static void Source112()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Code(string raw) => Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", "");
            string Src(string name) => Code(File.ReadAllText(Path.Combine(root, "mod", "src", name)));
            string reader = Src("ItemReader.cs"), machine = Src("MachineRules.cs"), cassette = Src("CassetteReader.cs"), tips = Src("Tips.cs");
            // 自學習：上限的 tag 照遊戲的常數，用 TagInt 讀（不配置、不建 tag）；兩種模式都讀效果 id
            Check(reader.Contains("const string LearningMaxPerformanceTag = \"LEARNING_ALGO_MAX_PERFORMANCE_INT\";")
                && reader.Contains("const string LearningMaxEfficiencyTag = \"LEARNING_ALGO_MAX_EFFICIENCY_INT\";")
                && reader.Contains("const string LearningMaxQualityTag = \"LEARNING_ALGO_MAX_QUALITY_INT\";"), "自學習的上限 tag 照遊戲 ModuleEffectHelper 的常數");
            string growth = Body(reader, "static ModuleGrowth LearningGrowth(GameItem item, string id1, string id2)");
            Check(growth.Contains("if (!ModuleRules.IsLearning(id1) && !ModuleRules.IsLearning(id2)) return ModuleGrowth.None;")
                && growth.Contains("TagInt(item, LearningMaxPerformanceTag)") && !growth.Contains("GetTagReadonly")
                && growth.IndexOf("IsLearning", StringComparison.Ordinal) < growth.IndexOf("TagInt(", StringComparison.Ordinal),
                "LearningGrowth：先看效果 id（大部分的模組不讀上限），上限用 TagInt 讀");
            string body = Body(reader, "static List<Line> ReadBody(GameItem item, ReadContext ctx, out ItemStatus status, out CageFacts? cage)");
            Check(body.Contains("effect1, effect2, LearningGrowth(item, id1, id2));"), "ReadBody：模組那支把 growth 交給 ModuleRules.Lines");
            int node = body.IndexOf("else if (IsNode(item))", StringComparison.Ordinal);
            Check(node > 0 && !body.Substring(node, body.IndexOf("else if (ctx.D.SpecialModuleNames && IsSpecialModule(item))", StringComparison.Ordinal) - node).Contains("LearningGrowth"),
                "節點那支不讀自學習（照舊）");
            // 違禁品：CONTRABAND_ITEM_TAG → CONTRABAND_LEVEL（TagString），照設定篩
            Check(reader.Contains("const string ContrabandTag = \"CONTRABAND_ITEM_TAG\";") && reader.Contains("const string ContrabandLevelTag = \"CONTRABAND_LEVEL\";"),
                "違禁品的 tag 照遊戲 ContrabandHelper 的常數");
            string extras = Body(reader, "static ItemExtras ReadExtras(GameItem item, ReadContext ctx, CageFacts? cage)");
            Check(extras.Contains("if (d.Contraband != ContrabandMode.Off && item.IsTag(ContrabandTag))")
                && extras.Contains("int level = Rules.ContrabandLevelOf(TagString(item, ContrabandLevelTag));")
                && extras.Contains("if (Rules.ContrabandShown(level, d.Contraband))") && extras.Contains("x.Contraband = level;")
                && !extras.Contains("GetTagReadonly(ContrabandLevelTag)"), "ReadExtras：設定關著不讀；先看 CONTRABAND_ITEM_TAG 再用 TagString 讀等級；照設定寫得出來才填");
            Check(!extras.Contains("new ItemExtras()") && Regex.Matches(extras, @"x \?\?= FreshExtras\(\);").Count == 7
                && Body(reader, "static ItemExtras FreshExtras()").Contains("_extras.Reset();"), "ReadExtras：重用同一份 ItemExtras（每次清乾淨），不 new（第二段審查後）");
            // 密碼解序器晶片：設定關著連判斷都不做；identifier＋DESEQUENCER_TARGET_ID_TAG
            int special = body.IndexOf("else if (ctx.D.SpecialModuleNames && IsSpecialModule(item))", StringComparison.Ordinal);
            int crypto = body.IndexOf("else if (ctx.D.DesequencerChipType && CryptoChipIndex(item) is int crypto && crypto >= 0)", StringComparison.Ordinal);
            int dna = body.IndexOf("else if (item.IsTag(DnaDiskTag))", StringComparison.Ordinal);
            Check(special > 0 && crypto > special && dna > crypto && body.Contains("body = OneLine(ModuleRules.CryptoChipLine(ctx.S, crypto));"),
                "ReadBody：密碼解序器晶片在特殊模組後面（else if），設定關著連判斷都不做");
            string index = Body(reader, "internal static int CryptoChipIndex(GameItem item)");
            Check(index.Contains("int i = ModuleRules.CryptoChipIndex(item.identifier);") && index.Contains("return i >= 0 && item.IsTag(DesequencerTargetTag) ? i : -1;")
                && reader.Contains("const string DesequencerTargetTag = \"DESEQUENCER_TARGET_ID_TAG\";"), "CryptoChipIndex：identifier 先比，才看 DESEQUENCER_TARGET_ID_TAG");
            string read = Body(machine, "internal static MachineInfo Read(GameItem m, ReadContext ctx)");
            int deseq = read.IndexOf("if (kind == MachineKind.Desequencer && ctx.D.DesequencerChipType) info.DesequencerChip = DesequencerChip(m, ctx.S);", StringComparison.Ordinal);
            Check(deseq > 0 && deseq < read.IndexOf("if (kind == MachineKind.Other && !net && !noPower && !icons) return info;", StringComparison.Ordinal),
                "MachineRules.Read：解序器那行在提早回去的前面讀（不看今晚會不會跑）");
            string chipOf = Body(machine, "static string DesequencerChip(GameItem m, Strings s)");
            Check(chipOf.Contains("string state = ItemReader.TagString(m, DesequencerStateTag);") && chipOf.Contains("bool working = ModuleRules.IsDesequencing(state);")
                && chipOf.Contains("working ? ItemReader.TagString(m, DesequencerTargetTag) : null") && chipOf.Contains("working ? -1 : ItemReader.CryptoChipIndex(SlotItem(m, 2))")
                && !chipOf.Contains("GetTagReadonly") && machine.Contains("const string DesequencerStateTag = \"DESEQUENCER_STATE_TAG\";"),
                "DesequencerChip：解序中讀機器記的門卡、不讀晶片格；沒在解序時讀 2 號格；用 TagString（不配置）");
            // 垃圾桶看清潔服務
            string trash = Body(cassette, "internal static HashSet<GameItem> TrashedItems(EmporiumEntry entry)");
            Check(trash.Contains("if (!CassetteRules.ClearsTrashTonight(JanitorActive())) return null;")
                && trash.IndexOf("ClearsTrashTonight", StringComparison.Ordinal) < trash.IndexOf("var trashcan = entry.trashcan;", StringComparison.Ordinal),
                "TrashedItems：先看清潔服務，今晚不清就不扣（不找垃圾桶）");
            string active = Body(cassette, "static bool? JanitorActive()");
            Check(active.Contains("if (_janitorFailed) return null;") && active.Contains("try { return GameJanitorActive(); }") && active.Contains("_janitorFailed = true;")
                && active.Contains("ItemQuickInfoMod.LogOnce("), "JanitorActive：遊戲的呼叫包在 try 裡、出錯記一次、之後不再叫");
            string game = Body(cassette, "static bool? GameJanitorActive()");
            Check(game.Contains("var service = StoreService.GetJanitorialService();") && game.Contains("return service == null ? (bool?)null : service.IsActive();"),
                "GameJanitorActive：照遊戲 HandleJanitorial 的條件（IsActive：解鎖、勾了）");
            Check(Regex.IsMatch(cassette, @"\[MethodImpl\(MethodImplOptions\.NoInlining\)\]\s*static bool\? GameJanitorActive\(\)"), "GameJanitorActive 不內聯（JIT 的例外才接得到）");
            Check(Regex.Matches(cassette, @"GameJanitorActive\(\)").Count == 2, "只有 JanitorActive 叫 GameJanitorActive");
            Check(Src("FirearmReader.cs").Contains("CassetteReader.TrashedItems(entry)"),
                "印表機晶片的「已有」照舊用同一個 TrashedItems（一起修好）");
            // 說明的例子用資訊框同一個組法
            Check(tips.Contains("Rules.ContrabandLine(s.Short, ExampleContraband)") && tips.Contains("Rules.ContrabandLine(s, ExampleContraband)")
                && tips.Contains("ModuleRules.CryptoChipText(s, 0)"), "Tips：例子和資訊框同一個組法");
        }
    }
}
