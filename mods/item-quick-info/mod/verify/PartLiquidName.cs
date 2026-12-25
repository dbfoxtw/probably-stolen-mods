using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 1.12.0 液體名稱：
    /// - 主成分挑哪一種（MainLiquidPick.MainIndex）：平手時清單前面的贏，水在第一個，和水一樣多算水；兩種非水平手取前面的。
    /// - 純度那行的字（Rules.LiquidLine、AddWater）：純度前／後／不顯示 × 純度的位數 × 純度關著時名稱單獨一行、空容器不寫、成分看不到（PurityHidden）不寫、
    ///   認不得的識別值退回遊戲的名稱、機器裡的液體一樣寫、跟著「顯示機器裡的液體」。
    /// - 放不下時拆兩行（Rules.SplitLiquidNames）：一格寬三行、兩格寬一行、兩位小數的長短名在兩格寬也拆、純度後的順序、不牽連同一框有前綴的行（熱度）、
    ///   拆出來的名稱那段照「長文字換行」換、純度那段不換、量不到寬時不拆。
    /// - 短名表：9 份 csv 都剛好 41 個 key、照 Rules.LiquidIds、en／zh／zh-Hant 逐字照決定 714、遊戲的名稱放得下就照抄（build/game-text 讀得到時）、
    ///   同一個語言裡不重複、字寬 ≤ 14.65（chip_font_widths.json 讀得到時）、識別值和遊戲的 Liquid.cs 一樣（反編譯讀得到時）。
    /// - 設定（ShowLiquidName）：選項、預設、位置、存讀名稱、壞值、恢復預設；說明的例子跟著目前的「顯示純度」、和資訊框畫的字一樣；9 種語言的新字與兩個改過的說明。
    /// - 碰 Unity 那一半的原始碼：ReadWater 記主成分、LabelRenderer 在選完排法、排行之前拆、Init 給說明讀顯示純度的方法、說明指到時才組。
    /// 預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void PartLiquidName()
        {
            MainPickTest();
            LiquidLineTest();
            LiquidWaterLines();
            LiquidMachineLines();
            LiquidSplitTest();
            LiquidStringsTest();
            LiquidCsvTable();
            LiquidWidthsTest();
            LiquidNameSettings();
            LiquidNameTips();
            LiquidNameWords();
            LiquidNameSource();
        }

        /// <summary>一瓶 250ml、純度 98.52% 的液體（主成分是 id、遊戲的名稱 gameName）。</summary>
        static WaterInfo Bottle(string id, string gameName = null, int purity = 9852, int ul = 250000) =>
            new WaterInfo { VolumeUl = ul, CapacityUl = 250000, ExactVolume = true, Purity = purity, MainId = id, MainName = gameName };

        /// <summary>主成分挑哪一種（純度算的那一種；平手）。</summary>
        static void MainPickTest()
        {
            MainLiquidPick Pick(params int[] parts)
            {
                var p = new MainLiquidPick();
                foreach (var part in parts) p.Add(part);
                return p;
            }
            var p1 = Pick(100, 100);
            Check(p1.HasMain && p1.MainIndex == 0 && p1.Ratio == 5000, "水和重金屬一樣多：算水（清單第一個）、50.0%");
            Eq(Pick(0, 50, 50).MainIndex, 1, "兩種非水平手：取清單前面的（第 2 個）");
            Eq(Pick(10, 20, 20, 5).MainIndex, 1, "水 10、兩種 20 平手：取前面的那種");
            Eq(Pick(10, 20, 30).MainIndex, 2, "最多的在最後：第 3 個");
            Eq(Pick(30, 0, 70).MainIndex, 2, "小瓶酒精（水 30、酒精 70）：酒精");
            Eq(Pick(70, 0, 30).MainIndex, 0, "水最多：水");
            Check(!Pick().HasMain && !Pick(0, 0, 0).HasMain, "空的：沒有主成分");
            Eq(Pick(0, 0, 0).Count, 3, "加了幾種：3");
            var all = new MainLiquidPick();
            for (int i = 0; i < 41; i++) all.Add(i == 40 ? 5 : 0);
            Check(all.HasMain && all.MainIndex == 40 && all.Count == 41, "41 種裡只有火藥（最後一種）：第 41 個");
        }

        /// <summary>純度那行的組法（Rules.LiquidLine）。</summary>
        static void LiquidLineTest()
        {
            var before = Rules.LiquidLine("水", "98.5%", LiquidNameMode.BeforePurity, true).Value;
            Check(before.Text == "水 98.5%" && before.Short == before.Text && before.Prefix == null && before.Kind == LineKind.LiquidNameBefore
                && before.ValueHead == "水" && before.ValueTail == "98.5%" && before.Color == LineColor.White && before.IsLiquidPair && !before.Wraps && !before.RichText,
                "純度前：「水 98.5%」，上段名稱、下段純度，沒有前綴、白字、本身不換行（拆了才換，第一段審查後改）");
            Check(!before.NameWraps && Rules.LiquidLine("Acetone", "98.5%", LiquidNameMode.BeforePurity, false).Value.NameWraps,
                "1.13.0 起拆開時名稱那段換不換行記在 NameWraps：短名表的不換、認不得的全名才換");
            var after = Rules.LiquidLine("水", "98.5%", LiquidNameMode.AfterPurity, true).Value;
            Check(after.Text == "98.5% 水" && after.Kind == LineKind.LiquidNameAfter && after.ValueHead == "98.5%" && after.ValueTail == "水" && after.Prefix == null,
                "純度後：「98.5% 水」，上段純度、下段名稱");
            var off = Rules.LiquidLine("水", "98.5%", LiquidNameMode.Off, true).Value;
            Check(off.Text == "98.5%" && off.Kind == LineKind.Normal && !off.IsLiquidPair && !off.Wraps, "不顯示名稱：照舊只有「98.5%」");
            foreach (var mode in new[] { LiquidNameMode.BeforePurity, LiquidNameMode.AfterPurity })
            {
                var only = Rules.LiquidLine("Acetone", null, mode, false).Value;
                Check(only.Text == "Acetone" && only.Kind == LineKind.Normal && only.Wraps && only.Prefix == null, $"{mode}、純度關著、認不得的液體：名稱單獨一行、照長文字換行");
                var onlyShort = Rules.LiquidLine("Water", null, mode, true).Value;
                Check(onlyShort.Text == "Water" && onlyShort.Kind == LineKind.Normal && !onlyShort.Wraps && onlyShort.Prefix == null,
                    $"{mode}、純度關著、短名表的液體：名稱單獨一行、不換行（1.13.0，大字時伸出去，不切成 Wat／er）");
                Check(!Rules.LiquidLine(null, null, mode, true).HasValue && !Rules.LiquidLine("", null, mode, false).HasValue, $"{mode}：名稱、純度都沒有時沒有這行");
                Eq(Rules.LiquidLine(null, "98.5%", mode, false).Value.Text, "98.5%", $"{mode}、沒有名稱（認不得又沒有遊戲名稱）：只寫純度");
            }
            Check(!Rules.LiquidLine("水", null, LiquidNameMode.Off, true).HasValue, "名稱、純度都不顯示：沒有這行");
            Check(Rules.HasLiquidPair(new List<Line> { new Line("x"), before }) && !Rules.HasLiquidPair(new List<Line> { new Line("x"), off }), "HasLiquidPair 只認同一行的那種");
        }

        /// <summary>單獨的液體容器（Rules.WaterLines → AddWater）。</summary>
        static void LiquidWaterLines()
        {
            var w = Bottle("water", "Water");
            Eq(Join(Rules.WaterLines(HantL, w, new Display { WaterGrade = false })), "水 98.5% / 250ml", "預設（純度前、小數一位）：水 98.5%（水也寫）");
            Eq(Join(Rules.WaterLines(EnL, w, new Display { WaterGrade = false })), "Water 98.5% / 250ml", "英文：Water 98.5%");
            Eq(Join(Rules.WaterLines(HansL, w, new Display { WaterGrade = false })), "水 98.5% / 250ml", "簡中：水 98.5%");
            Eq(Join(Rules.WaterLines(HantL, w, new Display { WaterGrade = false, LiquidName = LiquidNameMode.AfterPurity })), "98.5% 水 / 250ml", "純度後：98.5% 水");
            Eq(Join(Rules.WaterLines(HantL, w, new Display { WaterGrade = false, LiquidName = LiquidNameMode.Off })), "98.5% / 250ml", "不顯示名稱：和 1.11.1 一樣");
            foreach (var (f, text) in new[] { (PurityFormat.Whole, "98%"), (PurityFormat.TwoDecimals, "98.52%") })
            {
                Eq(Join(Rules.WaterLines(EnL, w, new Display { WaterGrade = false, WaterPurity = f })), $"Water {text} / 250ml", $"純度前、{f}：位數照顯示純度");
                Eq(Join(Rules.WaterLines(EnL, w, new Display { WaterGrade = false, WaterPurity = f, LiquidName = LiquidNameMode.AfterPurity })), $"{text} Water / 250ml", $"純度後、{f}");
            }
            foreach (var mode in new[] { LiquidNameMode.BeforePurity, LiquidNameMode.AfterPurity })
                Eq(Join(Rules.WaterLines(HantL, w, new Display { WaterGrade = false, WaterPurity = PurityFormat.Off, LiquidName = mode })), "水 / 250ml", $"純度關著、{mode}：名稱單獨一行（前後沒有差別）");
            Eq(Join(Rules.WaterLines(HantL, w, new Display { WaterGrade = false, WaterPurity = PurityFormat.Off, LiquidName = LiquidNameMode.Off })), "250ml", "名稱、純度都不顯示：只剩液量");
            Eq(Join(Rules.WaterLines(HantL, w, new Display { WaterGrade = false, WaterPurity = PurityFormat.Off, WaterVolume = WaterVolumeMode.Off })), "水", "只開名稱：只有名稱");
            // 空的容器不寫
            var empty = new WaterInfo { VolumeUl = 0, CapacityUl = 250000, ExactVolume = true };
            Eq(Join(Rules.WaterLines(HantL, empty, new Display { WaterGrade = false })), "0ml", "空瓶：不寫名稱也不寫純度");
            Eq(Join(Rules.WaterLines(HantL, empty, new Display { WaterGrade = false, WaterPurity = PurityFormat.Off })), "0ml", "空瓶、純度關著：也不寫名稱");
            Eq(Rules.WaterLines(HantL, empty, new Display { WaterGrade = false, WaterVolume = WaterVolumeMode.ExceptEmpty }).Count, 0, "空瓶、空容器除外：整個沒有");
            // 成分看不到（「要求有水質掃描器」勾著又沒有）：名稱也不寫
            var hidden = Bottle("water", "Water");
            hidden.PurityHidden = true;
            foreach (var mode in new[] { LiquidNameMode.BeforePurity, LiquidNameMode.AfterPurity })
            {
                Eq(Join(Rules.WaterLines(HantL, hidden, new Display { WaterGrade = false, LiquidName = mode })), "250ml", $"成分看不到、{mode}：名稱、純度都不寫");
                Eq(Join(Rules.WaterLines(HantL, hidden, new Display { WaterGrade = false, LiquidName = mode, WaterPurity = PurityFormat.Off })), "250ml", $"成分看不到、純度關著、{mode}：名稱也不寫");
            }
            // 其他液體：短名表
            Eq(Join(Rules.WaterLines(HantL, Bottle("microbe", "Microbes", 7000), new Display { WaterGrade = false })), "微生物 70.0% / 250ml", "微生物（識別值 microbe，字串 key 是 liquid_microbes）");
            Eq(Join(Rules.WaterLines(EnL, Bottle("alcohol", "Alcohol", 7000), new Display { WaterGrade = false, LiquidName = LiquidNameMode.AfterPurity })), "70.0% Alc. / 250ml",
                "Workshop 玩家要的寫法（純度後）：70.0% Alc.");
            Eq(Join(Rules.WaterLines(HansL, Bottle("alcohol", "酒精", 10000), new Display { WaterGrade = false, LiquidName = LiquidNameMode.AfterPurity })), "100% 酒精 / 250ml", "簡中：100% 酒精");
            Eq(Join(Rules.WaterLines(HantL, Bottle("black_powder", "Gunpowder"), new Display { WaterGrade = false })), "火藥 98.5% / 250ml", "101 新的火藥（識別值 black_powder）");
            // 認不得的液體寫遊戲的名稱
            Eq(Join(Rules.WaterLines(HantL, Bottle("modded_acetone", "Acetone"), new Display { WaterGrade = false })), "Acetone 98.5% / 250ml", "認不得的識別值：寫遊戲的名稱（停在啟動時的語言）");
            Eq(Join(Rules.WaterLines(HantL, Bottle("modded_acetone", "Acetone"), new Display { WaterGrade = false, WaterPurity = PurityFormat.Off })), "Acetone / 250ml", "認不得、純度關著：遊戲的名稱單獨一行");
            Eq(Join(Rules.WaterLines(HantL, Bottle("modded_acetone", null), new Display { WaterGrade = false })), "98.5% / 250ml", "認不得又沒有遊戲的名稱：只寫純度");
            Eq(Join(Rules.WaterLines(HantL, Bottle("modded_acetone", ""), new Display { WaterGrade = false, WaterPurity = PurityFormat.Off })), "250ml", "認不得、沒有名稱、純度關著：只剩液量");
            Eq(Join(Rules.WaterLines(HantL, Bottle("Water", "Water"), new Display { WaterGrade = false })), "Water 98.5% / 250ml", "識別值分大小寫（照遊戲）：Water 認不得，寫遊戲的名稱");
            // 濾材在最上面：濾材、那一行、液量
            var one = new FilterInfo();
            one.Add(400, 400);
            Eq(Join(Rules.WaterLines(HantL, Bottle("water", "Water"), new Display { WaterGrade = false }, one)), "濾材 400 / 水 98.5% / 250ml", "水罐：濾材、名稱與純度、液量");
            Eq(Display.AllOff().LiquidName, LiquidNameMode.Off, "全關的一份：液體名稱也關");
            Eq(new Display { WaterGrade = false }.LiquidName, LiquidNameMode.BeforePurity, "Display 的預設：純度前");
        }

        /// <summary>機器裡的液體（一樣寫，跟著「顯示機器裡的液體」）。</summary>
        static void LiquidMachineLines()
        {
            var m = new MachineInfo { Power = PowerKind.Battery, Energy = 87, Water = Bottle("water", "Water", 9950, 4000000) };
            m.Water.CapacityUl = 4000000;
            Eq(Join(Rules.MachineLines(HantL, m, new Display { WaterGrade = false })), "水 99.5% / 4000ml / 87kJ", "淨水器裡的水：水 99.5%");
            Eq(Join(Rules.MachineLines(HantL, m, new Display { WaterGrade = false, LiquidName = LiquidNameMode.AfterPurity })), "99.5% 水 / 4000ml / 87kJ", "純度後");
            Eq(Join(Rules.MachineLines(HantL, m, new Display { WaterGrade = false, MachineWater = false })), "87kJ", "關「顯示機器裡的液體」：名稱也不寫");
            Eq(Join(Rules.MachineLines(HantL, m, new Display { WaterGrade = false, WaterPurity = PurityFormat.Off, WaterVolume = WaterVolumeMode.Off })), "水 / 87kJ", "機器裡只開名稱");
        }

        /// <summary>假的量字：一個字 2.5 單位（「水 98.5%」7 個字＝17.5，比一格寬的 14.65 寬；「Water 98.5%」11 個字＝27.5，兩格寬 30.65 放得下）。</summary>
        static float FakeWidth(string s) => s.Length * 2.5f;

        /// <summary>和 LabelRenderer.FillInfo 同一個順序：選排法、拆液體那行、排成一行一行。</summary>
        static List<Line> LayOut(List<Line> lines, float available)
        {
            var form = Rules.ChooseForm(lines, available, FakeWidth);
            if (Rules.HasLiquidPair(lines)) lines = Rules.SplitLiquidNames(lines, available, (s, rich) => FakeWidth(s));
            return Rules.Rows(lines, form);
        }

        /// <summary>放不下時拆兩行（SplitLiquidNames 只看那一行，不經過 ChooseForm）。</summary>
        static void LiquidSplitTest()
        {
            const float One = 16f - 2f * 0.675f, Two = 32f - 2f * 0.675f;
            var w = Bottle("water", "Water");
            Eq(Join(LayOut(Rules.WaterLines(HantL, w, new Display { WaterGrade = false }), One)), "水 / 98.5% / 250ml", "一格寬（小瓶 1x2）：名稱自己一行，三行（純度前：名稱在上）");
            Eq(Join(LayOut(Rules.WaterLines(HantL, w, new Display { WaterGrade = false, LiquidName = LiquidNameMode.AfterPurity }), One)), "98.5% / 水 / 250ml", "一格寬、純度後：名稱在純度下面");
            Eq(Join(LayOut(Rules.WaterLines(EnL, w, new Display { WaterGrade = false }), Two)), "Water 98.5% / 250ml", "兩格寬：同一行");
            Eq(Join(LayOut(Rules.WaterLines(EnL, Bottle("synaprest", "Synaprest"), new Display { WaterGrade = false, WaterPurity = PurityFormat.TwoDecimals }), Two)), "Synap. / 98.52% / 250ml",
                "兩格寬、兩位小數、長的短名（Synap. 98.52% 放不下）：照同一條規則拆");
            Eq(Join(LayOut(Rules.WaterLines(EnL, Bottle("synaprest", "Synaprest"), new Display { WaterGrade = false }), Two)), "Synap. 98.5% / 250ml", "兩格寬、一位小數：放得下");
            // 剛好等寬算放得下：「Water 98.5%」27.5
            Eq(Join(LayOut(Rules.WaterLines(EnL, w, new Display { WaterGrade = false }), 27.5f)), "Water 98.5% / 250ml", "剛好等寬：不拆");
            Eq(Join(LayOut(Rules.WaterLines(EnL, w, new Display { WaterGrade = false }), 27.4f)), "Water / 98.5% / 250ml", "窄一點：拆");
            // 量不到物品寬（無限大）：不拆
            var lines = Rules.WaterLines(HantL, w, new Display { WaterGrade = false });
            Check(ReferenceEquals(Rules.SplitLiquidNames(lines, float.PositiveInfinity, (s, r) => FakeWidth(s)), lines), "量不到物品寬：不拆、回原本那份");
            Check(ReferenceEquals(Rules.SplitLiquidNames(lines, Two, (s, r) => FakeWidth(s)), lines), "放得下：回原本那份（不配置）");
            // 拆出來的兩段：短名表的名稱那段不換行（1.13.0，1.12.0 是照長文字換行），純度那段不換；顏色白
            var split = Rules.SplitLiquidNames(Rules.WaterLines(HantL, w, new Display { WaterGrade = false }), One, (s, r) => FakeWidth(s));
            Check(split[0].Text == "水" && !split[0].Wraps && split[0].Kind == LineKind.Normal && split[1].Text == "98.5%" && !split[1].Wraps && split.All(l => l.Color == LineColor.White),
                "拆開：短名表的名稱那段不換行、純度那段不換、都白字");
            var splitAfter = Rules.SplitLiquidNames(Rules.WaterLines(HantL, w, new Display { WaterGrade = false, LiquidName = LiquidNameMode.AfterPurity }), One, (s, r) => FakeWidth(s));
            Check(splitAfter[0].Text == "98.5%" && !splitAfter[0].Wraps && splitAfter[1].Text == "水" && !splitAfter[1].Wraps, "純度後拆開：純度在上、名稱在下，都不換行（短名）");
            var splitUnknown = Rules.SplitLiquidNames(Rules.WaterLines(EnL, Bottle("modded_mix", "Acid Rain Mix"), new Display { WaterGrade = false, LiquidName = LiquidNameMode.AfterPurity }), One, (s, r) => FakeWidth(s));
            Check(splitUnknown[0].Text == "98.5%" && !splitUnknown[0].Wraps && splitUnknown[1].Text == "Acid Rain Mix" && splitUnknown[1].Wraps,
                "純度後拆開、認不得的液體：名稱在下、照長文字換行");
            // 認不得的液體的長名稱：拆開以後名稱照長文字換行，「98.52%」（6 個字 15，比 14.65 寬）不從中間斷
            var longName = LayOut(Rules.WaterLines(EnL, Bottle("modded_mix", "Acid Rain Mix"), new Display { WaterGrade = false, WaterPurity = PurityFormat.TwoDecimals }), One);
            Eq(Join(longName), "Acid Rain Mix / 98.52% / 250ml", "認不得的長名稱：拆兩行（還沒換行）");
            Eq(Join(Rules.WithWrappedLines(longName, One, (s, r) => FakeWidth(s))), "Acid / Rain / Mix / 98.52% / 250ml", "長文字換行開著：名稱那段換行、純度伸出去不斷");
            // 不牽連同一框有前綴的行：贓物的熱度照舊只換短、不拆
            var stolen = Rules.WithExtras(Rules.WaterLines(HantL, w, new Display { WaterGrade = false }), HantL, new ItemExtras { Stolen = true, Heat = 45 }, new Display { WaterGrade = false });
            Eq(Join(stolen), "熱度 45% / 水 98.5% / 250ml", "贓物的小瓶：熱度在最上面");
            Eq(Join(LayOut(stolen, One)), "熱 45% / 水 / 98.5% / 250ml", "一格寬：熱度照決定 48 換短（不拆兩行），只有液體那行拆");
            Eq(Rules.ChooseForm(new List<Line> { Rules.LiquidLine("Synap.", "98.52%", LiquidNameMode.BeforePurity, true).Value }, One, FakeWidth), LabelForm.Normal,
                "液體那行不觸發 ChooseForm（沒有前綴、長短一樣）");
            Eq(Join(Rules.Rows(Rules.WaterLines(HantL, w, new Display { WaterGrade = false }), LabelForm.Split)), "水 98.5% / 250ml", "Rows 的拆兩行不拆液體那行（只拆有前綴的）");
        }

        /// <summary>Strings 的短名表與查法。</summary>
        static void LiquidStringsTest()
        {
            var csvs = AllCsvs();
            Eq(Rules.LiquidIds.Length, 41, "短名表 41 種（101 起多了木炭、硝石、硫磺、火藥、催化菌種）");
            Eq(Rules.LiquidIds.Distinct().Count(), 41, "識別值不重複");
            for (int i = 0; i < Rules.LiquidIds.Length; i++) Eq(Rules.LiquidIndex(Rules.LiquidIds[i]), i, $"LiquidIndex({Rules.LiquidIds[i]})");
            foreach (var bad in new[] { null, "", "Water", "WATER", "liquid_water", "microbes", "gunpowder" })
                Eq(Rules.LiquidIndex(bad), -1, $"LiquidIndex 認不得「{bad ?? "null"}」");
            try
            {
                foreach (var l in AllLangs)
                {
                    var s = LangStrings.For(l);
                    Eq(s.Liquids.Length, 41, $"{l} 的 Strings.Liquids 41 個");
                    for (int i = 0; i < 41; i++)
                        Eq(s.Liquids[i], csvs[l]["info_liquid_" + Rules.LiquidIds[i]], $"{l} 第 {i + 1} 種（{Rules.LiquidIds[i]}）照 csv");
                    Eq(s.LiquidName("water", "Water"), csvs[l]["info_liquid_water"], $"{l} 水：短名表的字（不用遊戲的名稱）");
                    Eq(s.LiquidName("modded", "Foo"), "Foo", $"{l} 認不得：遊戲的名稱");
                    Check(s.LiquidName("modded", null) == null && s.LiquidName("modded", "") == null && s.LiquidName(null, null) == null, $"{l} 認不得又沒有名稱：null");
                    Check(ReferenceEquals(s.Liquids, s.Short.Liquids), $"{l} 長短兩份共用同一張表（不跟前綴長短換）");
                }
            }
            finally
            {
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>9 份 csv 的短名表：剛好 41 個 key、en／zh／zh-Hant 逐字、同一個語言不重複、遊戲的名稱放得下就照抄。</summary>
        static void LiquidCsvTable()
        {
            var csvs = AllCsvs();
            var want = new HashSet<string>(Rules.LiquidIds.Select(id => "info_liquid_" + id));
            foreach (var l in AllLangs)
            {
                // 1.14.0 的水的等級（info_liquid_grade_*）另外算，不在短名表裡
                var keys = csvs[l].Keys.Where(k => k.StartsWith("info_liquid_", StringComparison.Ordinal) && !k.StartsWith("info_liquid_grade_", StringComparison.Ordinal)).ToList();
                Check(keys.Count == 41 && want.SetEquals(keys), $"{l}.csv 剛好有 41 個 info_liquid_*，和 Rules.LiquidIds 一樣");
                var names = Rules.LiquidIds.Select(id => csvs[l].TryGetValue("info_liquid_" + id, out var v) ? v : null).ToList();
                Check(names.All(n => !string.IsNullOrWhiteSpace(n) && n == n.Trim() && !n.Contains('\n')), $"{l} 每個短名都有字、一行");
                Eq(names.Distinct().Count(), 41, $"{l} 41 個短名不重複（看得出是哪一種）");
            }
            // 決定 714 的表（英、簡、繁），順序照 Rules.LiquidIds
            string en = "Water,Metal,Org.W,Plastic,Micro.,Chem.,Phys.,Minrl.,DC M.,DC E.,Plant,Alc.,Caff.,Prot.,Fat/Oil,Starch,Sugar,Coffee,Horm.,Zyan.,NM E.,NM M.,Chlor.,Synap.,"
                + "Phant.,N-Me.,Reduc.,Acid,Base,Stabil.,Debris,Lipob.,Stero.,Immu.,WineE.,Nomo.,Char,Saltp.,Catal.,Sulfur,Gunp.";
            string zh = "水,重金属,有机废,微塑料,微生物,化学污,物理污,矿物质,梦帽糊,梦帽萃,植物质,酒精,咖啡因,蛋白质,油脂,淀粉,糖,咖啡糊,避孕素,山奈德,梦魇萃,梦魇糊,氯,赛纳普,"
                + "芬太,羟甲碱,还原剂,酸,碱,稳定剂,碎屑,脂合剂,类固醇,免疫,果酿萃,奥克莫,木炭,硝石,催化菌,硫磺,火药";
            string hant = "水,重金屬,有機廢,微塑膠,微生物,化學汙,物理汙,礦物質,夢帽糊,夢帽萃,植物質,酒精,咖啡因,蛋白質,油脂,澱粉,糖,咖啡糊,避孕素,山奈德,夢魘萃,夢魘糊,氯,賽納普,"
                + "芬太,羥甲鹼,還原劑,酸,鹼,穩定劑,碎屑,脂合劑,類固醇,免疫,果釀萃,奧克莫,木炭,硝石,催化菌,硫磺,火藥";
            foreach (var (l, table) in new[] { ("en", en), ("zh", zh), ("zh-Hant", hant) })
            {
                var t = table.Split(',');
                Eq(t.Length, 41, $"{l} 決定 714 的表 41 個");
                for (int i = 0; i < 41 && i < t.Length; i++)
                    Eq(csvs[l]["info_liquid_" + Rules.LiquidIds[i]], t[i], $"{l} {Rules.LiquidIds[i]} 照決定 714");
            }
            // 遊戲的 Liquid.cs（反編譯讀得到時）：識別值與順序和 Liquid.Liquids 一樣
            string decompiled = Path.GetFullPath(Path.Combine(SourceDir(), "..", "..", "..", "..", "build", "decompiled-1.0", "Assembly-CSharp", "Liquid.cs"));
            if (File.Exists(decompiled))
            {
                var ids = Regex.Matches(File.ReadAllText(decompiled), @"\.SetIdentifier\(""([a-z_]+)""\)").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
                Eq(string.Join(",", ids), string.Join(",", Rules.LiquidIds), "識別值與順序和遊戲的 Liquid.InitLiquid 一樣（反編譯）");
            }
            else Console.WriteLine("（沒有反編譯的 Liquid.cs：識別值不和遊戲核對）");
        }

        /// <summary>
        /// 短名的字寬：照遊戲字型量（tools/chip_widths.py --write 的 chip_font_widths.json），中字級 4.5，9 份 csv 的 info_liquid_* 都要 ≤ 一格寬 14.65
        /// （16 − 兩邊內距；液體容器旁邊沒有別的框蓋住，和晶片的 15.425 不同）。遊戲的名稱放得下就照抄（build/game-text 讀得到時；中文用日文字型估）。讀不到 json 時跳過。
        /// </summary>
        static void LiquidWidthsTest()
        {
            string path = Path.Combine(SourceDir(), "chip_font_widths.json");
            if (!File.Exists(path)) { Console.WriteLine("（沒有 chip_font_widths.json：液體短名的字寬不量；在私人 repo 跑 tools/chip_widths.py --write 產生）"); return; }
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            Dictionary<string, double> Tab(string name) => doc.RootElement.GetProperty(name).EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetDouble());
            var western = Tab("western");
            var japanese = Tab("japanese");
            float size = Rules.FontSize(TextSize.Medium);
            double available = 16.0 - 2.0 * size * Rules.PaddingRatio;
            Eq(Math.Round(available, 3), 14.65, "液體短名的上限 14.65（一格 16 − 兩邊內距 0.675×2）");
            if (doc.RootElement.TryGetProperty("groups", out var groups) && groups.TryGetProperty("liquids", out var g))
                Check(g.GetProperty("prefix").GetString() == "info_liquid_" && g.GetProperty("pads").GetInt32() == 2 && g.GetProperty("slack").GetDouble() == 0.0,
                    "工具的液體那組：info_liquid_、扣兩邊內距、沒有容差");
            else Check(false, "chip_font_widths.json 有 groups.liquids（重跑 tools/chip_widths.py --write）");
            var csvs = AllCsvs();
            double Width(string lang, string text, out List<char> missing)
            {
                bool west = lang != "ja" && !lang.StartsWith("zh", StringComparison.Ordinal);
                var tab = west ? western : japanese;
                missing = west ? text.Where(ch => !tab.ContainsKey(ch.ToString())).Distinct().ToList() : new List<char>();
                return text.Sum(ch => tab.TryGetValue(ch.ToString(), out var v) ? v : 1.0) * size;
            }
            foreach (var l in AllLangs)
                foreach (var id in Rules.LiquidIds)
                {
                    string key = "info_liquid_" + id, text = csvs[l][key];
                    double w = Width(l, text, out var missing);
                    if (missing.Count > 0) { Check(false, $"{l} {key}「{text}」有表裡沒有的字 {string.Concat(missing)}：重跑 tools/chip_widths.py --write"); continue; }
                    Check(w <= available + 0.001, $"{l} {key}「{text}」寬 {w:0.00}，上限 14.65（{(l.StartsWith("zh", StringComparison.Ordinal) ? "；中文用日文字型估" : "")}）");
                }
            // 遊戲的名稱放得下就照抄；繁中沒有遊戲的檔（照繁中 mod 的用詞）
            string gameText = Path.GetFullPath(Path.Combine(SourceDir(), "..", "..", "..", "..", "build", "game-text"));
            string decompiled = Path.GetFullPath(Path.Combine(SourceDir(), "..", "..", "..", "..", "build", "decompiled-1.0", "Assembly-CSharp", "Liquid.cs"));
            if (!Directory.Exists(gameText) || !File.Exists(decompiled)) { Console.WriteLine("（沒有 build/game-text 或反編譯：不核對遊戲的名稱）"); return; }
            // 識別值 → 遊戲的字串 key（7 種不同：microbe→liquid_microbes…），照 Liquid.cs 的寫法抓
            var keyOf = Regex.Matches(File.ReadAllText(decompiled), @"GetLocalizedMechanic(?:OrDefault)?\(""(liquid_[a-z_]+)""[^;]*;\s*\w+\.SetIdentifier\(""([a-z_]+)""\)")
                .Cast<Match>().ToDictionary(m => m.Groups[2].Value, m => m.Groups[1].Value);
            Eq(keyOf.Count, 41, "反編譯抓到 41 種液體的字串 key");
            Check(keyOf.TryGetValue("black_powder", out var bp) && bp == "liquid_gunpowder" && keyOf.TryGetValue("microbe", out var mb) && mb == "liquid_microbes",
                "識別值和字串 key 不同的（black_powder→liquid_gunpowder、microbe→liquid_microbes）");
            foreach (var l in new[] { "en", "zh", "ru", "de", "ja", "fr", "es", "pl" })
            {
                var mech = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(gameText, l, "Mechanic.json")));
                foreach (var id in Rules.LiquidIds)
                {
                    if (!keyOf.TryGetValue(id, out var gk) || !mech.TryGetValue(gk, out var game) || string.IsNullOrEmpty(game)) continue;
                    double w = Width(l, game, out var missing);
                    if (missing.Count == 0 && w <= available + 0.001)
                        Eq(csvs[l]["info_liquid_" + id], game, $"{l} {id}：遊戲的名稱「{game}」放得下（{w:0.00}），照抄");
                    else
                        Check(csvs[l]["info_liquid_" + id] != game, $"{l} {id}：遊戲的名稱「{game}」放不下（{w:0.00}），要縮");
                }
            }
        }

        /// <summary>設定：三選一、預設純度前、液體頁「顯示純度」下面、存名稱、壞值、恢復預設、不影響全店快照。</summary>
        static void LiquidNameSettings()
        {
            var def = SettingDefs.ShowLiquidName;
            Check(def.IsChoice && def.Key == "ShowLiquidName" && def.Page == SettingPage.Water, "顯示液體名稱：下拉、液體頁、key 定了不改");
            Eq(string.Join(",", def.Choices), "Off,BeforePurity,AfterPurity", "選項存的名稱");
            Eq(def.Default, (int)LiquidNameMode.BeforePurity, "預設純度前");
            Eq(def.Index, SettingDefs.ShowWaterPurity.Index + 1, "排在顯示純度下面");
            Check(def.OldTrue < 0 && def.OldFalse < 0, "新的 key，沒有以前的開關值要搬");
            Check(!SettingDefs.AffectsSnapshot(def), "不影響全店快照（只多資訊框的字）");
            Check(SettingDefs.TipReadsSettings(def) && SettingDefs.All.Count(SettingDefs.TipReadsSettings) == 2 && SettingDefs.TipReadsSettings(SettingDefs.ShowWaterGrade),
                "說明跟著別的設定的：它（例子照顯示純度的位數）與 1.14.0 的顯示水的等級");
            var problems = new List<string>();
            Eq(SettingValues.Parse(new Dictionary<string, string>(), problems).Get(def), 1, "舊的 settings.json 沒有這個 key：預設純度前");
            Eq(problems.Count, 0, "沒有 key：不算問題");
            Eq(SettingValues.Parse(new Dictionary<string, string> { ["ShowLiquidName"] = "AfterPurity" }, problems).Get(def), 2, "讀 AfterPurity");
            Eq(SettingValues.Parse(new Dictionary<string, string> { ["ShowLiquidName"] = " off " }, problems).Get(def), 0, "不分大小寫、去空白：off");
            Eq(problems.Count, 0, "讀得懂的不記問題");
            Eq(SettingValues.Parse(new Dictionary<string, string> { ["ShowLiquidName"] = "true" }, problems).Get(def), 1, "true（不是以前的開關）：讀不懂、用預設");
            Eq(SettingValues.Parse(new Dictionary<string, string> { ["ShowLiquidName"] = "2" }, problems).Get(def), 1, "數字：讀不懂、用預設");
            Eq(problems.Count, 2, "壞值各記一個問題");
            var v = new SettingValues();
            v.Set(def, (int)LiquidNameMode.AfterPurity);
            var written = v.Entries().First(e => e.key == "ShowLiquidName");
            Check(written.kind == SettingKind.Choice && written.name == "AfterPurity", "寫出名稱 AfterPurity");
            Eq(SettingValues.Parse(v.Entries().ToDictionary(e => e.key, e => e.name), problems).Get(def), 2, "寫出、讀回");
            Check(!v.PageIsDefault(SettingPage.Water) && v.ResetPage(SettingPage.Water) == 1 && v.Get(def) == 1, "恢復液體頁的預設：回到純度前");
            var notes = new List<string>();
            Eq(SettingValues.FromOldConfig(new Dictionary<string, string> { ["ShowWaterPurity"] = "true" }, problems, notes).Get(def), 1, "從 1.3.0 以前的 ModConfig 搬：預設純度前");
        }

        /// <summary>說明：{0}、{1} 是純度前、純度後資訊框實際畫的字，位數跟著目前的「顯示純度」（不顯示時照一位小數）。</summary>
        static void LiquidNameTips()
        {
            var csvs = AllCsvs();
            var saved = Tips.PurityNow;
            try
            {
                foreach (var l in AllLangs)
                {
                    var s = LangStrings.For(l);
                    string water = csvs[l]["info_liquid_water"];
                    foreach (var (format, text) in new[] { (PurityFormat.Whole, "98%"), (PurityFormat.OneDecimal, "98.5%"), (PurityFormat.TwoDecimals, "98.52%"), (PurityFormat.Off, "98.5%") })
                    {
                        Tips.PurityNow = () => format;
                        string tip = SettingDefs.ShowLiquidName.Tip(s);
                        Eq(tip, csvs[l]["cfg_liquid_name_tip"].Replace("{0}", water + " " + text).Replace("{1}", text + " " + water),
                            $"{l} 顯示純度＝{format}：例子是「{water} {text}」「{text} {water}」");
                        Check(!tip.Contains('{'), $"{l} {format}：說明填完");
                        // 和資訊框畫的字一樣（同一瓶 98.52% 的水，純度照說明用的位數）
                        var d = new Display { WaterGrade = false, WaterPurity = format == PurityFormat.Off ? PurityFormat.OneDecimal : format };
                        string box = Rules.WaterLines(s, Bottle("water", "Water"), d)[0].Text;
                        d.LiquidName = LiquidNameMode.AfterPurity;
                        string boxAfter = Rules.WaterLines(s, Bottle("water", "Water"), d)[0].Text;
                        Check(tip.Contains(box) && tip.Contains(boxAfter), $"{l} {format}：說明的例子和資訊框畫的「{box}」「{boxAfter}」一樣");
                    }
                    Tips.PurityNow = null;
                    Eq(SettingDefs.ShowLiquidName.Tip(s), csvs[l]["cfg_liquid_name_tip"].Replace("{0}", water + " 98.5%").Replace("{1}", "98.5% " + water), $"{l} 沒給讀法：照一位小數");
                }
                Tips.PurityNow = () => PurityFormat.OneDecimal;
                Eq(Tips.LiquidName(LangStrings.For(Lang.En)),
                    "Show which liquid is the main component. Long names are shortened. Not shown for empty containers.\nOff = don't show\nBefore purity = Water 98.5%\nAfter purity = 98.5% Water",
                    "en 說明填好");
                Eq(Tips.LiquidName(LangStrings.For(Lang.ZhHant)), "顯示主要成分是哪種液體。名稱太長時用簡稱。空的容器不顯示。\n不顯示＝不顯示液體名稱\n純度前＝水 98.5%\n純度後＝98.5% 水",
                    "zh-Hant 說明填好");
                Tips.PurityNow = () => PurityFormat.TwoDecimals;
                Eq(Tips.LiquidName(LangStrings.For(Lang.ZhHans)), "显示主要成分是哪种液体。名称太长时用简称。空的容器不显示。\n不显示＝不显示液体名称\n纯度前＝水 98.52%\n纯度后＝98.52% 水",
                    "zh 說明填好（兩位小數）");
            }
            finally
            {
                Tips.PurityNow = saved;
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>9 種語言的新字與兩個改過的說明：en／zh／zh-Hant 逐字、6 種語言翻好、佔位符、選項那幾行和下拉的字一樣。</summary>
        static void LiquidNameWords()
        {
            var csvs = AllCsvs();
            var finals = new (string key, string en, string zh, string hant)[]
            {
                ("cfg_liquid_name", "Show liquid name", "显示液体名称", "顯示液體名稱"),
                ("cfg_liquid_name_tip",
                    "Show which liquid is the main component. Long names are shortened. Not shown for empty containers.\nOff = don't show\nBefore purity = {0}\nAfter purity = {1}",
                    "显示主要成分是哪种液体。名称太长时用简称。空的容器不显示。\n不显示＝不显示液体名称\n纯度前＝{0}\n纯度后＝{1}",
                    "顯示主要成分是哪種液體。名稱太長時用簡稱。空的容器不顯示。\n不顯示＝不顯示液體名稱\n純度前＝{0}\n純度後＝{1}"),
                ("opt_before_purity", "Before purity", "纯度前", "純度前"),
                ("opt_after_purity", "After purity", "纯度后", "純度後"),
                ("cfg_machine_water_tip", "Show the liquid inside a machine. Its lines also follow Show liquid volume, Show purity and Show liquid name.",
                    "显示机器里面的液体。这几行另外按“显示液体量”“显示纯度”“显示液体名称”三个设置显示。",
                    "顯示機器裡面的液體。這幾行另外按「顯示液體量」「顯示純度」「顯示液體名稱」三個設定顯示。"),
            };
            foreach (var (key, en, zh, hant) in finals)
            {
                Eq(csvs["en"][key], en, $"en {key} 的定稿");
                Eq(csvs["zh"][key], zh, $"zh {key} 的定稿");
                Eq(csvs["zh-Hant"][key], hant, $"zh-Hant {key} 的定稿");
                if (key != "cfg_machine_water_tip") CheckTranslated(csvs, key, en);
            }
            Check(csvs["en"]["cfg_require_aquascan_tip"].Contains("such as liquid purity and names"), "en 要求有水質掃描器：例如液體純度與名稱");
            Check(csvs["zh"]["cfg_require_aquascan_tip"].Contains("例如液体纯度与名称") && csvs["zh-Hant"]["cfg_require_aquascan_tip"].Contains("例如液體純度與名稱"),
                "中文 要求有水質掃描器：例如液體純度與名稱");
            foreach (var l in AllLangs)
            {
                var rows = csvs[l]["cfg_liquid_name_tip"].Split('\n');
                string sep = OptionSep(l);
                Check(rows.Length == 4 && rows[1].StartsWith(csvs[l]["opt_dont_show"] + sep, StringComparison.Ordinal)
                    && rows[2].StartsWith(csvs[l]["opt_before_purity"] + sep + "{0}", StringComparison.Ordinal)
                    && rows[3].StartsWith(csvs[l]["opt_after_purity"] + sep + "{1}", StringComparison.Ordinal),
                    $"{l} 液體名稱說明的三行選項和下拉的字一樣、{{0}} 純度前、{{1}} 純度後");
                Check(csvs[l]["cfg_require_aquascan_tip"] != null && csvs[l]["cfg_require_aquascan_tip"].Contains("{0}"), $"{l} 要求有水質掃描器的說明照樣有 {{0}}");
            }
            try
            {
                foreach (var l in AllLangs)
                {
                    LangStrings.For(l);
                    Eq(SettingDefs.ShowLiquidName.Label(), csvs[l]["cfg_liquid_name"], $"{l} 設定的名稱");
                    Eq(string.Join("｜", SettingDefs.ShowLiquidName.ChoiceLabels.Select(f => f())),
                        string.Join("｜", csvs[l]["opt_dont_show"], csvs[l]["opt_before_purity"], csvs[l]["opt_after_purity"]), $"{l} 下拉的三個字");
                }
            }
            finally
            {
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>碰 Unity 那一半的原始碼。</summary>
        static void LiquidNameSource()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Code(string raw) => Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", "");
            string Src(string name) => Code(File.ReadAllText(Path.Combine(root, "mod", "src", name)));
            string reader = Src("ItemReader.cs"), renderer = Src("LabelRenderer.cs"), rules = Src("Rules.cs"), mod = Src("ItemQuickInfoMod.cs"), settings = Src("Settings.cs"),
                ui = Src("SettingsUI.cs");
            // ReadWater：主成分是純度算的那一種（MainIndex），記遊戲的 identifier 與 displayName
            string read = Body(reader, "internal static WaterInfo ReadWater(GameItem c)");
            Check(read.Contains("var main = pick.HasMain ? liquids[pick.MainIndex] : null;") && read.Contains("MainId = main != null ? main.identifier : null,")
                && read.Contains("MainName = main != null ? main.displayName : null,"), "ReadWater：記主成分的 identifier 與 displayName（照 Liquid.Liquids 的順序 Add）");
            Check(read.Contains("for (int i = 0; i < liquids.Count; i++) pick.Add(TagInt(c, liquids[i].currentPart));"), "ReadWater：照遊戲的清單順序加（平手時前面的贏）");
            // AddWater：名稱照設定、經 Strings.LiquidName；條件和純度一樣
            string add = Body(rules, "static void AddWater(List<Line> lines, Strings s, WaterInfo w, Display d)");
            Check(add.Contains("if (w.VolumeUl > 0 && !w.PurityHidden)") && add.Contains("LiquidNameText(s, w, d.WaterGrade)") && add.Contains("LiquidLine(name, purity, d.LiquidName, LiquidIndex(w.MainId) >= 0)"),
                "AddWater：空容器、成分看不到時都不寫；名稱經 Rules.LiquidNameText（Strings.LiquidName 換語言時才建的表；1.14.0 起水的等級）");
            // LabelRenderer：選完排法以後、排行之前拆；量字的閉包在小方法裡
            string fill = Body(renderer, "static void FillInfo(");
            int choose = fill.IndexOf("form = ChooseFormFor(", StringComparison.Ordinal);
            int split = fill.IndexOf("if (Rules.HasLiquidPair(lines))", StringComparison.Ordinal);
            int rows = fill.IndexOf("Rules.Rows(lines, form)", StringComparison.Ordinal);
            Check(choose > 0 && split > choose && rows > split, "FillInfo：選排法 → 拆液體那行 → 排成一行一行（有這種行才叫）");
            Check(fill.Contains("var split = SplitLiquidFor(layer, lines, available, style);") && fill.Contains("if (!ReferenceEquals(split, lines)) wraps = true;")
                && fill.IndexOf("if (!ReferenceEquals(split, lines)) wraps = true;", StringComparison.Ordinal) < fill.IndexOf("if (measured && style.WrapNames && wraps) rows = WrapInfoLines(", StringComparison.Ordinal),
                "FillInfo：真的拆了（回傳新的清單）才讓 WrapInfoLines 換拆出來的名稱那段（液體那行本身不標 Wraps，第一段審查後改）");
            Check(!fill.Contains("=>"), "FillInfo 本體沒有 lambda");
            Check(renderer.Contains("Rules.SplitLiquidNames(lines, available, (s, rich) => MeasureWidth(layer, s, style.Font, style.InfoSize, rich));"), "SplitLiquidFor：資訊框的字級量");
            // 設定與說明
            Check(settings.Contains("LiquidName = (LiquidNameMode)Get(SettingDefs.ShowLiquidName),"), "ReadDisplay：顯示液體名稱");
            Check(mod.Contains("Tips.PurityNow = () => (PurityFormat)Settings.Get(SettingDefs.ShowWaterPurity);"), "Init：說明的例子讀目前的顯示純度");
            Check(ui.Contains("if (SettingDefs.TipReadsSettings(d)) TMPIconHover.CustomLinks[id] = () => TipOf(d, words);"), "SettingsUI：跟著別的設定的說明指到 ⓘ 時才組");
            // 液體名稱不讀遊戲的字串表（1.4.0 第⑥段的做法拿掉了）：短名在 mod 的 csv
            Check(!Src("Strings.cs").Contains("GameText") && !Src("GameState.cs").Contains("MechanicText"), "短名不查遊戲的字串表（csv 的 info_liquid_*）");
        }
    }
}
