using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 1.14.0（分四段做；這個檔四段共用）。
    /// 第 1 段：液體量單位、電量單位：
    /// - 液量選 L 時的寫法（Rules.VolumeText／Liters）：先四捨五入成整數 ml，滿 1000 ml 換公升、最多一位小數、無條件捨去、尾巴的 0 不寫；不到 1 公升、滴管照寫 ml。
    /// - 電量選 % 時的寫法（Rules.ChargeText／ChargePercent）：無條件捨去、充滿才 100%、有電不到 1% 寫 1%、乘 100 不溢位。
    /// - 單獨的電池、充能器、電池槽裡那顆不加前綴；機器的電那行選 % 時加「電力」（短「電」），跟著「每行開頭的字」換長短、放不下照決定 48；紅字不變；
    ///   選 kJ 時每一種行和 1.13.x 一樣；今晚的收支、今晚會充多少、反應爐、電流轉換器的錢不變。
    /// - 兩個設定的位置、預設、存讀、變灰、不丟快照；9 種語言的字、說明的例子和資訊框的字一樣。
    /// 第 2 段：不會運作的原因 1～3 個（Part114Reasons）：設定的搬移、第一個永遠和 1 個時一樣（亂數的事實比對整個 Judge）、每台機器多寫什麼、
    /// 缺電排最後留位置、彈藥復裝機的清洗＋缺電、AmmoShortages、資訊框的行與熱度、9 種語言、碰 Unity 那一半的原始碼。
    /// 第 3 段：資訊框左上角、名稱的下方與左上角（Part114Positions）：設定與舊名稱、每種組合的位置與角、閃的圖示寬與充能器的名稱框高、
    /// 模組左上角（48 種方向）、像素對齊、下方閃圖示和上方鏡射、預設值和 1.13.1 一樣、9 種語言、碰 Unity 那一半的原始碼。
    /// 第 4 段：水的等級、模組的字、模組效果不切字（Part114GradeAndModules）：等級的門檻、資訊框的行、設定、說明、9 種語言與字寬；
    /// 縮寫的行與顏色、一般和 1.13.1 一樣、縮寫的字寬與不重複、說明的對照；只從空白斷；碰 Unity 那一半的原始碼。
    /// 預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void Part114()
        {
            LiterText114();
            LiterLines114();
            ChargePercent114();
            BatteryLines114();
            MachinePower114();
            MachinePowerFit114();
            UnitSettings114();
            OldSettingsFile113();
            Words114();
            Tips114();
            Source114();
            // 第 2 段：不會運作的原因 1～3 個
            Part114Reasons();
            // 第 3 段：資訊框左上角、名稱的下方與左上角
            Part114Positions();
            // 第 4 段：水的等級、模組的字、模組效果不切字
            Part114GradeAndModules();
        }

        static readonly string Z = Rules.Zwsp.ToString();
        static readonly Display Liter = new Display { VolumeUnit = LiquidVolumeUnit.Liter, LiquidName = LiquidNameMode.Off };
        static readonly Display Percent = new Display { ChargeUnit = BatteryChargeUnit.Percent };

        /// <summary>液量的字：每一種邊界；ml 時和 1.13.x 一樣。</summary>
        static void LiterText114()
        {
            const int Jug = 6000000;
            var cases = new (int ul, int cap, string ml, string liter, string what)[]
            {
                (999400, Jug, "999" + Z + "ml", "999" + Z + "ml", "999.4 ml：四捨五入是 999，照寫 ml"),
                (999500, Jug, "1000" + Z + "ml", "1L", "999.5 ml：四捨五入是 1000，換成 1L（ml 寫 1000ml，兩種不矛盾）"),
                (1000000, Jug, "1000" + Z + "ml", "1L", "1000 ml：1L"),
                (1099000, Jug, "1099" + Z + "ml", "1L", "1099 ml：捨去成 1L（尾巴的 0 不寫）"),
                (1100000, Jug, "1100" + Z + "ml", "1.1L", "1100 ml：1.1L"),
                (3850000, Jug, "3850" + Z + "ml", "3.8L", "3850 ml：3.8L"),
                (9999000, Jug, "9999" + Z + "ml", "9.9L", "9999 ml：捨去成 9.9L（不進位成 10L）"),
                (12345000, 20000000, "12345" + Z + "ml", "12.3L", "12345 ml：12.3L"),
                (19999000, 20000000, "19999" + Z + "ml", "19.9L", "19999 ml：19.9L"),
                (20000000, 20000000, "20000" + Z + "ml", "20L", "20000 ml：20L（尾巴的 0 不寫）"),
                (19999499, 20000000, "19999" + Z + "ml", "19.9L", "19999.499 ml：四捨五入 19999"),
                (19999500, 20000000, "20000" + Z + "ml", "20L", "19999.5 ml：四捨五入 20000 → 20L"),
                (0, Jug, "0" + Z + "ml", "0" + Z + "ml", "空的：0ml（含零寬空格）"),
                (-5, Jug, "0" + Z + "ml", "0" + Z + "ml", "負數當 0"),
                (250000, 250000, "250" + Z + "ml", "250" + Z + "ml", "250 ml 的瓶子：不到 1 公升照寫 ml"),
                (100, 100, "0.10" + Z + "ml", "0.10" + Z + "ml", "容量 0.1 ml 的滴管：照舊兩位小數的 ml"),
                (50, 50, "0.05" + Z + "ml", "0.05" + Z + "ml", "容量 0.05 ml 的滴管：照舊兩位小數的 ml"),
                (0, 100, "0.00" + Z + "ml", "0.00" + Z + "ml", "空的滴管"),
                (2000000, 0, "2000" + Z + "ml", "2L", "容量 0（別的 mod 的容器，不知道多大）：照整數的 ml 算，滿 1 公升也換 L"),
                (int.MaxValue, 0, "2147484" + Z + "ml", "2147.4L", "int 上限：不溢位"),
            };
            foreach (var (ul, cap, ml, liter, what) in cases)
            {
                Eq(Rules.VolumeText(ul, cap, LiquidVolumeUnit.Ml), ml, "ml：" + what);
                Eq(Rules.VolumeText(ul, cap, LiquidVolumeUnit.Liter), liter, "L：" + what);
                Eq(Rules.VolumeText(ul, cap), ml, "沒給單位＝ml（1.13.x 的寫法）：" + what);
            }
            foreach (long ml in new long[] { 1000, 1001, 1099, 1100, 1999, 3850, 9999, 10000, 10050, 19999, 20000, 123456 })
            {
                string t = Rules.Liters(ml);
                Check(t.EndsWith("L", StringComparison.Ordinal) && t.All(c => c < 128) && !t.Contains(Z) && !t.EndsWith(".0L", StringComparison.Ordinal),
                    $"{ml} ml → {t}：ASCII、沒有零寬空格、尾巴沒有 .0");
                // 捨去：寫出來的公升數 ≤ 真的、差不到 0.1 公升
                var m = Regex.Match(t, @"^(\d+)(?:\.(\d))?L$");
                Check(m.Success, $"{t} 的格式是整數或一位小數");
                long tenths = long.Parse(m.Groups[1].Value) * 10 + (m.Groups[2].Success ? long.Parse(m.Groups[2].Value) : 0);
                Check(tenths * 100 <= ml && ml - tenths * 100 < 100, $"{ml} ml → {t}：無條件捨去到 0.1 公升");
            }
            Eq(Rules.RoundedMl(999499), 999L, "四捨五入：999.499 → 999");
            Eq(Rules.RoundedMl(999500), 1000L, "四捨五入：999.5 → 1000（.5 進位，和 Ml 一樣）");
            Eq(string.Join(",", Enum.GetNames(typeof(LiquidVolumeUnit))), "Ml,Liter", "LiquidVolumeUnit 的順序就是下拉的順序");
        }

        /// <summary>液體兩行與機器裡的液體：選 L 時液量那行換字，估計的字、純度、名稱不變。</summary>
        static void LiterLines114()
        {
            Eq(Join(Rules.WaterLines(EnL, Water(3850000, 9852), Liter)), "98.5% / 3.8L", "選 L：3850ml → 3.8L，純度照舊");
            Eq(Join(Rules.WaterLines(EnL, Water(3850000, 9852), NoLiquidName)), "98.5% / 3850ml", "預設 ml：和 1.13.x 一樣");
            Eq(Join(Rules.WaterLines(EnL, Water(750000, 9852), Liter)), "98.5% / 750ml", "選 L、不到 1 公升：照寫 ml");
            Eq(Join(Rules.WaterLines(EnL, Water(3800000, 9852, exact: false), Liter)), "98.5% / Almost full", "沒有刻度的估計：不管單位");
            Eq(Join(Rules.WaterLines(HantL, Water(3800000, 9852, exact: false), Liter)), Join(Rules.WaterLines(HantL, Water(3800000, 9852, exact: false), NoLiquidName)), "繁中的估計：兩種單位一樣");
            Eq(Join(Rules.WaterLines(EnL, Water(0, 0), Liter)), "0ml", "空的：0ml");
            Eq(Rules.WaterLines(EnL, Water(0, 0), new Display { VolumeUnit = LiquidVolumeUnit.Liter, WaterVolume = WaterVolumeMode.ExceptEmpty, LiquidName = LiquidNameMode.Off }).Count, 0,
                "空容器除外：空的照舊不寫（單位不影響有沒有這行）");
            Eq(Rules.WaterLines(EnL, Water(3850000, 9852), new Display { VolumeUnit = LiquidVolumeUnit.Liter, WaterVolume = WaterVolumeMode.Off, LiquidName = LiquidNameMode.Off }).Count, 1,
                "不顯示液量：只剩純度（單位沒有作用）");
            var line = Rules.WaterLines(EnL, Water(3850000, 9852), Liter).Last();
            Check(line.Prefix == null && line.Text == line.Short && line.Color == LineColor.White && line.Kind == LineKind.Normal, "公升那行和 ml 一樣：沒有前綴、長短一樣、白字");
            var m = RunningMachine();
            m.Water = Water(3850000, 9901, cap: 20000000);
            Eq(Join(Rules.MachineLines(EnL, m, Liter)), "99.0% / 3.8L / 3 days / 87kJ", "機器裡的液體也照單位（同一個 AddWater）");
            Eq(Join(Rules.MachineLines(EnL, m, NoLiquidName)), "99.0% / 3850ml / 3 days / 87kJ", "機器裡的液體預設 ml");
        }

        /// <summary>電量的百分比：捨去、充滿才 100、有電不到 1 寫 1、不溢位；容量不知道時寫 kJ。</summary>
        static void ChargePercent114()
        {
            var cases = new (int e, int cap, int want, string what)[]
            {
                (0, 100, 0, "沒電：0"),
                (-3, 100, 0, "負的當 0"),
                (1, 1000, 1, "1/1000（0.1%）：有電就寫 1"),
                (9, 1000, 1, "9/1000（0.9%）：1"),
                (10, 1000, 1, "10/1000：1"),
                (19, 1000, 1, "19/1000（1.9%）：捨去成 1"),
                (999, 1000, 99, "999/1000（99.9%）：捨去成 99，沒滿不寫 100"),
                (1000, 1000, 100, "滿：100"),
                (1200, 1000, 100, "超過容量：100"),
                (41, 100, 41, "41/100"),
                (1, 250, 1, "1/250（0.4%）：1"),
                (5, 250, 2, "5/250：2"),
                (249, 250, 99, "249/250：99"),
                (int.MaxValue - 1, int.MaxValue, 99, "大數：乘 100 用 long，不溢位"),
                (int.MaxValue / 2, int.MaxValue, 49, "大數的一半：49"),
                (int.MaxValue, int.MaxValue, 100, "int 上限的滿：100"),
                (1, int.MaxValue, 1, "大容量、1kJ：1"),
            };
            foreach (var (e, cap, want, what) in cases) Eq(Rules.ChargePercent(e, cap), want, what);
            Eq(Rules.ChargeText(41, 100, BatteryChargeUnit.Percent), "41%", "% 的字");
            Eq(Rules.ChargeText(41, 100, BatteryChargeUnit.Kilojoule), "41kJ", "kJ 的字（和 Rules.Kj 一樣）");
            Eq(Rules.ChargeText(41, 0, BatteryChargeUnit.Percent), "41kJ", "容量 0（不知道）：選 % 也寫 kJ");
            Eq(Rules.ChargeText(41, -1, BatteryChargeUnit.Percent), "41kJ", "容量負的：寫 kJ");
            Check(Rules.ChargeText(1, 1000, BatteryChargeUnit.Percent).All(c => c < 128), "% 的字只用 ASCII");
            Eq(string.Join(",", Enum.GetNames(typeof(BatteryChargeUnit))), "Kilojoule,Percent", "BatteryChargeUnit 的順序就是下拉的順序");
        }

        /// <summary>單獨的電池、電池槽裡那顆、充能器：不加前綴；今晚會充多少、收支照舊寫 kJ。</summary>
        static void BatteryLines114()
        {
            Eq(Colored(Rules.BatteryLines(41, Percent, 4, 100)), "+4kJ（Green） / 41%", "單獨的電池選 %：41%、今晚會充多少照舊 +4kJ");
            Eq(Colored(Rules.BatteryLines(41, All, 4, 100)), "+4kJ（Green） / 41kJ", "單獨的電池選 kJ：和 1.13.x 一樣");
            Eq(Colored(Rules.BatteryLines(41, All, 4)), Colored(Rules.BatteryLines(41, All, 4, 100)), "kJ 時有沒有給容量都一樣");
            Eq(Join(Rules.BatteryLines(41, Percent, 0)), "41kJ", "沒給容量（0）：選 % 也寫 kJ");
            Eq(Join(Rules.BatteryLines(0, Percent, 0, 250)), "0%", "沒電：0%");
            Eq(Join(Rules.BatteryLines(250, Percent, 0, 250)), "100%", "滿：100%");
            var one = Rules.BatteryLines(41, Percent, 0, 100)[0];
            Check(one.Prefix == null && one.Text == one.Short && one.Color == LineColor.White, "單獨的電池：沒有前綴、長短一樣、白字");
            Eq(Rules.BatteryLines(41, new Display { ChargeUnit = BatteryChargeUnit.Percent, BatteryCharge = false }, 0, 100).Count, 0, "關掉顯示電池電量：沒有那行");

            // 電池槽裡那顆：收支照舊 kJ、不寫天數，電量照單位
            var up = new MachineInfo { Power = PowerKind.Battery, Energy = 40, Capacity = 100, TonightNet = 4 };
            var down = new MachineInfo { Power = PowerKind.Battery, Energy = 87, Capacity = 250, TonightNet = -8, NightsLeft = 10 };
            Eq(Colored(Rules.SlotBatteryLines(40, Percent, up, 100)), "+4kJ（Green） / 40%", "槽裡的電池選 %：收支 +4kJ、電量 40%");
            Eq(Colored(Rules.SlotBatteryLines(87, Percent, down, 250)), "-8kJ（Orange） / 34%", "槽裡的電池選 %：負的收支照舊 -8kJ（不寫天數）、87/250 捨去 34%");
            Eq(Colored(Rules.SlotBatteryLines(87, All, down, 250)), "-8kJ（Orange） / 87kJ", "槽裡的電池選 kJ：和 1.13.x 一樣");
            Eq(Colored(Rules.SlotBatteryLines(87, All, down)), "-8kJ（Orange） / 87kJ", "沒給容量的舊呼叫：一樣");
            Check(Rules.SlotBatteryLines(40, Percent, up, 100).All(l => l.Prefix == null), "槽裡的電池：不加前綴（前綴只在機器的資訊框）");

            // 充能器：每顆照單位、沒有前綴、種類照舊
            var pct = Rules.RechargerLines(new[] { 250, 100, 63, 0 }, Percent, new[] { 250, 250, 250, 250 });
            Eq(Join(pct), "100% / 40% / 25% / 0%", "充能器選 %：每顆照自己的容量");
            Check(pct.All(l => l.Kind == LineKind.RechargerBattery && l.Prefix == null && l.Color == LineColor.White), "充能器選 %：種類照舊（兩顆一行用）、沒有前綴、白字");
            Eq(Join(Rules.RechargerLines(new[] { 250, 100 }, All, new[] { 250, 250 })), "250kJ / 100kJ", "充能器選 kJ：和 1.13.x 一樣");
            Eq(Join(Rules.RechargerLines(new[] { 250, 100 }, All)), "250kJ / 100kJ", "沒給容量的舊呼叫：一樣");
            Eq(Join(Rules.RechargerLines(new[] { 250, 100, 63 }, Percent, new[] { 250, 1000 })), "100% / 10% / 63kJ", "容量比電池少：多的那顆寫 kJ（不會讀錯格）");
            Eq(Join(Rules.RechargerLines(new[] { 250, 100 }, Percent, null)), "250kJ / 100kJ", "沒給容量：寫 kJ");
            Eq(Join(Rules.RechargerLines(new[] { 1, 2, 3, 4, 5 }, Percent, new[] { 100, 100, 100, 100, 100 })), "1% / 2% / 3% / 4%", "最多 4 顆");
            Check(Rules.RechargerLines(new[] { 250 }, new Display { BatteryCharge = false, ChargeUnit = BatteryChargeUnit.Percent }, new[] { 250 }) == null, "關掉顯示電池電量：沒有電池的行");
            // 兩顆一行照舊接得起來
            var rows = Rules.Rows(pct, LabelForm.Normal);
            var paired = Rules.PairRechargerRows(rows, 4.5f, 6f, 0.4f, 0f, 32f, 20f, s => s.Length * 2f);
            Eq(Join(paired), "100% 40% / 25% 0%", "充能器選 %：放不下時照舊兩顆一行");
        }

        /// <summary>機器的電那行：選 % 加前綴、長短對、紅字不變；kJ 時每一種行和以前一樣。</summary>
        static void MachinePower114()
        {
            MachineInfo Bat(int e, int cap, bool insufficient = false, int net = 0, int nights = 0) =>
                new MachineInfo { Power = PowerKind.Battery, Energy = e, Capacity = cap, Insufficient = insufficient, TonightNet = net, NightsLeft = nights };
            var d = new Display { ChargeUnit = BatteryChargeUnit.Percent, LiquidName = LiquidNameMode.Off };
            foreach (var (s, want, what) in new[]
            {
                (EnL, "Pwr 41%", "英文長"), (En, "E 41%", "英文短"), (HantL, "電力 41%", "繁中長"), (Hant, "電 41%", "繁中短"), (HansL, "电力 41%", "簡中長"), (Hans, "电 41%", "簡中短"),
            })
            {
                var lines = Rules.MachineLines(s, Bat(41, 100), d);
                Eq(Join(lines), want, $"{what}：選 % 時電那行加前綴");
                var l = lines.Last();
                Eq(l.Value, "41%", $"{what}：數值是 41%");
                Eq(l.Prefix, s.Short.Power, $"{what}：拆兩行時第一行是短前綴");
                Eq(l.Short, s.Short.Power + " 41%", $"{what}：短的寫法");
                Eq(l.Color, LineColor.White, $"{what}：白字");
                Eq(Colored(Rules.MachineLines(s, Bat(0, 100, insufficient: true), d)), s.Power + " 0%（Red）", $"{what}：不夠今晚用時紅字（條件不變）");
            }
            // 紅字的條件和 kJ 一樣（每晚耗電 0 的剩 0 是白字）
            Eq(Colored(Rules.MachineLines(EnL, Bat(0, 100), d)), "Pwr 0%", "剩 0 但不判斷缺電：白字");
            Eq(Colored(Rules.MachineLines(EnL, Bat(0, 100), NoLiquidName)), "0kJ", "kJ：剩 0 但不判斷缺電，白字（和 1.13.x 一樣）");
            Eq(Colored(Rules.MachineLines(EnL, Bat(2, 100, insufficient: true), NoLiquidName)), "2kJ（Red）", "kJ：紅字照舊");
            // 今晚的收支照舊 kJ、收支在電上面
            Eq(Colored(Rules.MachineLines(EnL, Bat(87, 250, net: -8, nights: 10), d)), "-8kJ (10d)（Orange） / Pwr 34%", "收支照舊 -8kJ (10d)，電那行 34%");
            Eq(Colored(Rules.MachineLines(EnL, Bat(40, 100, net: 4), d)), "+4kJ（Green） / Pwr 40%", "正的收支照舊 +4kJ");
            Eq(Colored(Rules.MachineLines(EnL, Bat(87, 250, net: -8, nights: 10), NoLiquidName)), "-8kJ (10d)（Orange） / 87kJ", "kJ：和 1.13.x 一樣、沒有前綴");
            // 容量不知道：選 % 也寫 kJ、不加前綴
            Eq(Join(Rules.MachineLines(EnL, Bat(41, 0), d)), "41kJ", "電池容量 0（不知道）：寫 kJ、沒有前綴");
            // 其他電源不管單位
            var conv = new MachineInfo { Power = PowerKind.Converter, PowerCost = "5.6" };
            Eq(Join(Rules.MachineLines(EnL, conv, d)), "-5.6" + C, "電流轉換器的錢：選 % 也不變");
            Eq(Rules.MachineLines(EnL, new MachineInfo { Power = PowerKind.Empty, Insufficient = true }, d).Count, 0, "電池槽空：沒有電那行");
            Eq(Rules.MachineLines(EnL, new MachineInfo { Power = PowerKind.NoStorage }, d).Count, 0, "超科技能源單元：沒有電那行");
            Eq(Join(Rules.SlotConverterLines(d, conv)), "-5.6" + C, "電池槽裡的電流轉換器：選 % 也不變");
            // 反應爐照舊 120/250kJ
            Eq(Join(Rules.ReactorLines(EnL, new ReactorInfo { Integrity = 60, MaxIntegrity = 100, Energy = 120, MaxEnergy = 250 })), "Integrity 60/100 / 120/250kJ", "反應爐：存的電照舊 120/250kJ");
            // 關掉顯示電量：沒有電那行（選 % 也一樣）
            Eq(Rules.MachineLines(EnL, Bat(41, 100), new Display { ChargeUnit = BatteryChargeUnit.Percent, MachinePower = false, LiquidName = LiquidNameMode.Off }).Count, 0, "關掉顯示電量：沒有電那行");

            // kJ 時每一種行和以前一樣：同一台機器，預設的 Display 和明寫 kJ 的組出一模一樣的行（字、長短、前綴、顏色、種類）
            string Dump(List<Line> ls) => string.Join("｜", ls.Select(l => $"{l.Text}¦{l.Short}¦{l.Prefix}¦{l.Value}¦{l.Color}¦{l.Kind}¦{l.IsReason}"));
            var machines = new[]
            {
                RunningMachine(), Bat(41, 100), Bat(0, 100, insufficient: true), Bat(87, 250, net: -8, nights: 10), Bat(40, 100, net: 4), conv,
                new MachineInfo { Reason = Reason.NoInput, Power = PowerKind.Battery, Energy = 12, Capacity = 100, OutputCount = 3 },
            };
            foreach (var m in machines)
                foreach (var s in new[] { EnL, En, HantL, Hant })
                {
                    var kj = new Display { ChargeUnit = BatteryChargeUnit.Kilojoule, LiquidName = LiquidNameMode.Off };
                    Eq(Dump(Rules.MachineLines(s, m, kj)), Dump(Rules.MachineLines(s, m, NoLiquidName)), $"kJ 和預設一樣：{Join(Rules.MachineLines(s, m, NoLiquidName))}");
                    Check(Rules.MachineLines(s, m, kj).All(l => !l.Text.Contains(s.Power + " ")), $"kJ 時沒有電的前綴：{Join(Rules.MachineLines(s, m, kj))}");
                }
            // 1.13.x 的寫法（照舊的預期值）
            Eq(Join(Rules.MachineLines(EnL, RunningMachine(), NoLiquidName)), "99.0% / 4000ml / 3 days / 87kJ", "kJ：整個標籤和 1.13.x 一樣");
            Eq(Join(Rules.MachineLines(HantL, RunningMachine(), NoLiquidName)), "99.0% / 4000ml / 剩3天 / 87kJ", "kJ：繁中長和 1.13.x 一樣");
            // 前綴和純度分得出來：同一框的純度 99.0% 沒有前綴、電那行有
            var withWater = RunningMachine();
            withWater.Capacity = 100;
            Eq(Join(Rules.MachineLines(HantL, withWater, d)), "99.0% / 4000ml / 剩3天 / 電力 87%", "同一框有純度時：電那行有前綴，看得出不是純度");
        }

        /// <summary>機器的電那行放不下時：長的放不下換短的，短的也放不下拆成前綴、數值兩行。</summary>
        static void MachinePowerFit114()
        {
            var m = new MachineInfo { Power = PowerKind.Battery, Energy = 41, Capacity = 100 };
            var d = new Display { ChargeUnit = BatteryChargeUnit.Percent, LiquidName = LiquidNameMode.Off };
            float W(string s) => s.Length * 3f;
            List<Line> Lay(Strings s, float width)
            {
                var lines = Rules.MachineLines(s, m, d);
                return Rules.Rows(lines, Rules.ChooseForm(lines, width, W));
            }
            Eq(Join(Lay(EnL, 30f)), "Pwr 41%", "放得下（21）：長前綴");
            Eq(Join(Lay(EnL, 18f)), "E 41%", "長的放不下（21 > 18）、短的放得下（15）：換短前綴");
            Eq(Join(Lay(EnL, 12f)), "E / 41%", "短的也放不下（15 > 12）：拆成前綴、數值兩行");
            Eq(Join(Lay(En, 30f)), "E 41%", "「每行開頭的字」選短：短前綴");
        }

        /// <summary>兩個設定：位置、種類、預設、選項的字、存讀來回、壞值、變灰、不丟快照、恢復預設、Display。</summary>
        static void UnitSettings114()
        {
            var lu = SettingDefs.LiquidVolumeUnit;
            var bu = SettingDefs.BatteryChargeUnit;
            Check(lu.IsChoice && lu.Key == "LiquidVolumeUnit" && lu.Page == SettingPage.Water, "液體量單位：下拉、key LiquidVolumeUnit、液體頁");
            Eq(lu.Index, SettingDefs.ShowWaterVolume.Index + 1, "液體量單位在「顯示液體量」正下面");
            Eq(string.Join(",", lu.Choices), "Ml,Liter", "液體量單位存的名稱");
            Eq(lu.NameOf(lu.Default), "Ml", "液體量單位預設 ml（更新後畫面不變）");
            Check(bu.IsChoice && bu.Key == "BatteryChargeUnit" && bu.Page == SettingPage.Batteries, "電量單位：下拉、key BatteryChargeUnit、電池頁");
            Eq(SettingDefs.All.First(x => x.Page == SettingPage.Batteries).Key, "BatteryChargeUnit", "電量單位在電池頁最上面");
            Eq(string.Join(",", bu.Choices), "Kilojoule,Percent", "電量單位存的名稱");
            Eq(bu.NameOf(bu.Default), "Kilojoule", "電量單位預設 kJ（更新後畫面不變）");
            Check(lu.OldTrue < 0 && bu.OldTrue < 0, "兩個都是新設定，不收以前開關的 true／false");

            var problems = new List<string>();
            foreach (var (d, raw, want) in new[] { (lu, "Liter", 1), (lu, " ml ", 0), (lu, "LITER", 1), (bu, "Percent", 1), (bu, " kilojoule ", 0), (bu, "percent", 1) })
                Eq(SettingValues.Parse(new Dictionary<string, string> { [d.Key] = raw }, problems).Get(d), want, $"{d.Key} 讀「{raw}」");
            Eq(problems.Count, 0, "名稱都讀得懂（不分大小寫、去空白）");
            foreach (var (d, raw) in new[] { (lu, "L"), (lu, "true"), (bu, "%"), (bu, "1") })
                Eq(SettingValues.Parse(new Dictionary<string, string> { [d.Key] = raw }, problems).Get(d), d.Default, $"{d.Key} 壞值「{raw}」：退回預設");
            Eq(problems.Count, 4, "壞值各記一個問題");
            problems.Clear();
            var none = SettingValues.Parse(new Dictionary<string, string>(), problems);
            Check(none.Get(lu) == 0 && none.Get(bu) == 0 && problems.Count == 0, "沒有這兩個 key（1.13.x 以前）：預設、不記 log");
            foreach (var (d, value, name) in new[] { (lu, 1, "Liter"), (bu, 1, "Percent"), (lu, 0, "Ml"), (bu, 0, "Kilojoule") })
            {
                var v = new SettingValues();
                v.Set(d, value);
                var written = v.Entries().First(e => e.key == d.Key);
                Check(written.kind == SettingKind.Choice && written.name == name, $"{d.Key}＝{name}：寫出名稱");
                var back = SettingValues.Parse(v.Entries().ToDictionary(e => e.key, e => e.kind == SettingKind.Toggle ? (e.value != 0 ? "true" : "false") : e.name), problems);
                Eq(back.Get(d), value, $"{d.Key}＝{name}：寫出、讀回");
            }
            Eq(problems.Count, 0, "寫出的都讀得回來");

            // 變灰：「顯示液體量」不顯示時液體量單位變灰；電量單位一律能用
            foreach (WaterVolumeMode mode in Enum.GetValues(typeof(WaterVolumeMode)))
            {
                var v = new SettingValues();
                v.Set(SettingDefs.ShowWaterVolume, (int)mode);
                v.Set(lu, 1);
                Eq(SettingDeps.IsEnabled(lu, v.Get), mode != WaterVolumeMode.Off, $"顯示液體量＝{mode}：液體量單位{(mode != WaterVolumeMode.Off ? "能用" : "變灰")}");
                Eq(v.Get(lu), 1, $"顯示液體量＝{mode}：值照留");
            }
            var all0 = new SettingValues();
            foreach (var d in new[] { SettingDefs.ShowBatteryCharge, SettingDefs.ShowBatteryTonightCharge, SettingDefs.ShowMachinePower, SettingDefs.ShowWaterVolume })
                all0.Set(d, 0);
            Check(SettingDeps.IsEnabled(bu, all0.Get), "電量單位：顯示電池電量、顯示電量都關也能用（跨兩頁，不變灰）");
            Check(SettingDeps.IsEnabled(SettingDefs.ShowWaterVolume, all0.Get), "控制的那列自己一律能用");
            Check(!SettingDefs.AffectsSnapshot(lu) && !SettingDefs.AffectsSnapshot(bu), "只管資訊框的字：不丟全店快照");
            Check(!SettingDefs.TipReadsSettings(lu) && !SettingDefs.TipReadsSettings(bu), "說明的例子不跟著別的設定");

            // 恢復預設跟著各自的頁
            var r = new SettingValues();
            r.Set(lu, 1);
            r.Set(bu, 1);
            Eq(r.ResetPage(SettingPage.Water), 1, "恢復液體頁的預設：改了一個");
            Check(r.Get(lu) == 0 && r.Get(bu) == 1, "液體頁只管液體量單位");
            Eq(r.ResetPage(SettingPage.Batteries), 1, "恢復電池頁的預設：改了一個");
            Check(r.Get(bu) == 0 && r.PageIsDefault(SettingPage.Batteries), "電池頁回到預設");

            // Display：預設與全關的一份都是 1.13.x 的寫法
            Eq(new Display().VolumeUnit, LiquidVolumeUnit.Ml, "Display 預設 ml");
            Eq(new Display().ChargeUnit, BatteryChargeUnit.Kilojoule, "Display 預設 kJ");
            Eq(Display.AllOff().VolumeUnit, LiquidVolumeUnit.Ml, "全關的一份：ml（沒有液量那行，用不到）");
            Eq(Display.AllOff().ChargeUnit, BatteryChargeUnit.Kilojoule, "全關的一份：kJ（沒有電那行，用不到）");
        }

        /// <summary>1.13.1 的 settings.json（沒有兩個新 key）讀進來：不記問題、新的用預設、其他值照舊。</summary>
        static void OldSettingsFile113()
        {
            var v113 = new SettingValues();
            v113.Set(SettingDefs.ShowWaterVolume, (int)WaterVolumeMode.ExceptEmpty);
            v113.Set(SettingDefs.ShowBatteryCharge, 0);
            var raw = v113.Entries().Where(e => e.key != "LiquidVolumeUnit" && e.key != "BatteryChargeUnit" && e.key != "InfoBoxPosition"
                && e.key != "ShowWaterGrade" && e.key != "ModuleText" && e.key != "ShowWinePrep")
                .ToDictionary(e => e.key, e => e.kind == SettingKind.Toggle ? (e.value != 0 ? "true" : "false") : e.name);
            Eq(raw.Count, 86, "1.13.1 的設定檔：86 個 key");
            var problems = new List<string>();
            var read = SettingValues.Parse(raw, problems);
            Eq(problems.Count, 0, "1.13.1 的設定檔：不記問題");
            Check(read.Get(SettingDefs.LiquidVolumeUnit) == 0 && read.Get(SettingDefs.BatteryChargeUnit) == 0, "新的兩個：預設 ml、kJ");
            Check(read.Get(SettingDefs.ShowWaterVolume) == (int)WaterVolumeMode.ExceptEmpty && !read.On(SettingDefs.ShowBatteryCharge), "其他值照舊");
        }

        /// <summary>9 種語言的字：en／zh／zh-Hant 逐字、6 種語言翻好、選項的字 9 種一樣、電的前綴是決定 189 拿掉的那組。</summary>
        static void Words114()
        {
            var csvs = AllCsvs();
            var finals = new (string key, string en, string zh, string hant)[]
            {
                ("cfg_liquid_volume_unit", "Liquid volume unit", "液体量单位", "液體量單位"),
                ("cfg_liquid_volume_unit_tip", "The unit for liquid volume. ml = for example {0}. L = for example {1}, rounded down; less than 1L still shows in ml.",
                    "液体量用哪个单位写。ml＝例如 {0}；L＝例如 {1}，不进位，不到 1L 的照写 ml。", "液體量用哪個單位寫。ml＝例如 {0}；L＝例如 {1}，不進位，不到 1L 的照寫 ml。"),
                ("cfg_battery_charge_unit", "Battery charge unit", "电量单位", "電量單位"),
                ("cfg_battery_charge_unit_tip",
                    "The unit for battery charge, including batteries in machines and Rechargers. kJ = energy left, for example {0}. % = share of the capacity, for example {1}, shown as \"{2}\" on machines. Tonight's charge and net energy stay in kJ.",
                    "电池的电量用哪个单位写，机器和充能器里的也算。kJ＝剩下的能量，例如 {0}；%＝剩下的电占容量多少，例如 {1}，机器上写成“{2}”。今晚会充多少电、今晚的电力收支照旧写 kJ。",
                    "電池的電量用哪個單位寫，機器和充能器裡的也算。kJ＝剩下的能量，例如 {0}；%＝剩下的電佔容量多少，例如 {1}，機器上寫成「{2}」。今晚會充多少電、今晚的電力收支照舊寫 kJ。"),
            };
            foreach (var (key, en, zh, hant) in finals)
            {
                Eq(csvs["en"][key], en, $"en {key} 的定稿");
                Eq(csvs["zh"][key], zh, $"zh {key} 的定稿");
                Eq(csvs["zh-Hant"][key], hant, $"zh-Hant {key} 的定稿");
                CheckTranslated(csvs, key, en);
            }
            var units = new[] { ("opt_unit_ml", "ml"), ("opt_unit_liter", "L"), ("opt_unit_kj", "kJ"), ("opt_unit_percent", "%") };
            // 電的前綴：決定 189 拿掉的那組（git 683913c5 之前的 csv）
            var power = new Dictionary<string, (string sh, string lo)>
            {
                ["en"] = ("E", "Pwr"), ["zh"] = ("电", "电力"), ["zh-Hant"] = ("電", "電力"), ["de"] = ("St", "Strom"), ["fr"] = ("É", "Éner"),
                ["es"] = ("E", "Ener"), ["ja"] = ("電", "電力"), ["pl"] = ("E", "Ener."), ["ru"] = ("Э", "Энерг."),
            };
            foreach (var l in AllLangs)
            {
                var c = csvs[l];
                foreach (var (key, _, _, _) in finals)
                    Check(c.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) && v == v.Trim() && !v.Contains('\n'), $"{l} 有 {key}、一行、前後沒有空白");
                foreach (var (key, want) in units) Eq(c.TryGetValue(key, out var u) ? u : null, want, $"{l} {key}：單位符號 9 種語言一樣");
                Eq((c["info_prefix_power_short"], c["info_prefix_power_long"]), power[l], $"{l} 電的前綴是決定 189 拿掉的那組（德文的短前綴改成 St：S 和違禁品撞字，密碼解序器的框兩行都有）");
                Check(c["info_prefix_power_short"] != c["info_prefix_power_long"], $"{l} 電的前綴長短不一樣");
                // 同一台機器的框裡會一起出現的前綴（成品、熱度、使用次數、耐久度、濾材、充能）不撞字；德文的短前綴和違禁品的「S」一樣（已知、回報過）
                foreach (var suffix in new[] { "_short", "_long" })
                {
                    string mine = c["info_prefix_power" + suffix];
                    var same = new[] { "output", "heat", "uses", "durability", "filter", "charge", "parts", "integrity" }
                        .Select(k => "info_prefix_" + k + suffix).Where(k => c.TryGetValue(k, out var x) && x == mine).ToList();
                    Check(same.Count == 0, $"{l} 電的{suffix}前綴「{mine}」不和其他前綴撞字{(same.Count > 0 ? "：" + string.Join("、", same) : "")}");
                }
                // 說明裡的單位寫法和選項一樣（ml、L、kJ、%）
                Check(c["cfg_liquid_volume_unit_tip"].Contains("ml") && c["cfg_liquid_volume_unit_tip"].Contains("1L"), $"{l} 液體量單位的說明寫 ml 與 1L");
                Check(c["cfg_battery_charge_unit_tip"].Contains("kJ") && c["cfg_battery_charge_unit_tip"].Contains("%"), $"{l} 電量單位的說明寫 kJ 與 %");
                Eq(Regex.Matches(c["cfg_battery_charge_unit_tip"], @"\{\d\}").Count, 3, $"{l} 電量單位的說明 {{0}}～{{2}} 各一次");
                Eq(Regex.Matches(c["cfg_liquid_volume_unit_tip"], @"\{\d\}").Count, 2, $"{l} 液體量單位的說明 {{0}}、{{1}} 各一次");
            }
            Check(csvs["de"]["info_contraband_short"] != csvs["de"]["info_prefix_power_short"], "德文電和違禁品的短前綴不一樣（密碼解序器的框兩行都有）");
            try
            {
                foreach (var l in AllLangs)
                {
                    LangStrings.For(l);
                    var c = csvs[l];
                    Eq(SettingDefs.LiquidVolumeUnit.Label(), c["cfg_liquid_volume_unit"], $"{l} 液體量單位的名稱");
                    Eq(SettingDefs.BatteryChargeUnit.Label(), c["cfg_battery_charge_unit"], $"{l} 電量單位的名稱");
                    Eq(string.Join("｜", SettingDefs.LiquidVolumeUnit.ChoiceLabels.Select(f => f())), "ml｜L", $"{l} 液體量單位的下拉");
                    Eq(string.Join("｜", SettingDefs.BatteryChargeUnit.ChoiceLabels.Select(f => f())), "kJ｜%", $"{l} 電量單位的下拉");
                }
            }
            finally
            {
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>說明的例子：和資訊框同一個組法填，英文、中文填完和定稿一字不差；機器的例子和那個語言的長前綴一樣。</summary>
        static void Tips114()
        {
            var csvs = AllCsvs();
            try
            {
                foreach (var l in AllLangs)
                {
                    var s = LangStrings.For(l);
                    string liq = SettingDefs.LiquidVolumeUnit.Tip(s), bat = SettingDefs.BatteryChargeUnit.Tip(s);
                    Eq(liq, csvs[l]["cfg_liquid_volume_unit_tip"].Replace("{0}", "3850" + Z + "ml").Replace("{1}", "3.8L"), $"{l} 液體量單位的說明：{{0}}＝3850ml（夾零寬空格）、{{1}}＝3.8L");
                    Eq(bat, csvs[l]["cfg_battery_charge_unit_tip"].Replace("{0}", "41kJ").Replace("{1}", "41%").Replace("{2}", s.Power + " 41%"),
                        $"{l} 電量單位的說明：{{0}}＝41kJ、{{1}}＝41%、{{2}}＝長前綴＋41%");
                    Check(!liq.Contains('{') && !bat.Contains('{'), $"{l} 兩個說明都填完");
                    // 例子和資訊框畫的字一樣
                    Check(liq.Contains(Rules.VolumeText(3850000, 6000000, LiquidVolumeUnit.Ml)) && liq.Contains(Rules.VolumeText(3850000, 6000000, LiquidVolumeUnit.Liter)), $"{l} 液量的例子和資訊框同一個組法");
                    var machine = Rules.MachineLines(s, new MachineInfo { Power = PowerKind.Battery, Energy = 41, Capacity = 100 }, new Display { ChargeUnit = BatteryChargeUnit.Percent });
                    Check(bat.Contains(machine.Last().Text), $"{l} 機器的例子「{machine.Last().Text}」和資訊框上的一樣");
                }
                string Plain(string t) => t.Replace(Z, "");
                Eq(Plain(Tips.LiquidVolumeUnit(LangStrings.For(Lang.En))), "The unit for liquid volume. ml = for example 3850ml. L = for example 3.8L, rounded down; less than 1L still shows in ml.", "en 液體量單位");
                Eq(Plain(Tips.LiquidVolumeUnit(LangStrings.For(Lang.ZhHans))), "液体量用哪个单位写。ml＝例如 3850ml；L＝例如 3.8L，不进位，不到 1L 的照写 ml。", "zh 液體量單位");
                Eq(Plain(Tips.LiquidVolumeUnit(LangStrings.For(Lang.ZhHant))), "液體量用哪個單位寫。ml＝例如 3850ml；L＝例如 3.8L，不進位，不到 1L 的照寫 ml。", "zh-Hant 液體量單位");
                Eq(Tips.BatteryChargeUnit(LangStrings.For(Lang.En)),
                    "The unit for battery charge, including batteries in machines and Rechargers. kJ = energy left, for example 41kJ. % = share of the capacity, for example 41%, shown as \"Pwr 41%\" on machines. Tonight's charge and net energy stay in kJ.",
                    "en 電量單位");
                Eq(Tips.BatteryChargeUnit(LangStrings.For(Lang.ZhHans)),
                    "电池的电量用哪个单位写，机器和充能器里的也算。kJ＝剩下的能量，例如 41kJ；%＝剩下的电占容量多少，例如 41%，机器上写成“电力 41%”。今晚会充多少电、今晚的电力收支照旧写 kJ。",
                    "zh 電量單位");
                Eq(Tips.BatteryChargeUnit(LangStrings.For(Lang.ZhHant)),
                    "電池的電量用哪個單位寫，機器和充能器裡的也算。kJ＝剩下的能量，例如 41kJ；%＝剩下的電佔容量多少，例如 41%，機器上寫成「電力 41%」。今晚會充多少電、今晚的電力收支照舊寫 kJ。",
                    "zh-Hant 電量單位");
            }
            finally
            {
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>碰 Unity 那一半的原始碼：設定給 Display、電池與充能器傳容量、機器記容量、電那行的前綴、排版快取照行的字。</summary>
        static void Source114()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Code(string raw) => Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", "");
            string Src(string name) => Code(File.ReadAllText(Path.Combine(root, "mod", "src", name)));
            string settings = Src("Settings.cs"), reader = Src("ItemReader.cs"), machine = Src("MachineRules.cs"), rules = Src("Rules.cs"), renderer = Src("LabelRenderer.cs"), runner = Src("Runner.cs");
            Check(settings.Contains("VolumeUnit = (LiquidVolumeUnit)Get(SettingDefs.LiquidVolumeUnit),") && settings.Contains("ChargeUnit = (BatteryChargeUnit)Get(SettingDefs.BatteryChargeUnit),"),
                "ReadDisplay：兩個單位");
            Check(reader.Contains("body = Rules.SlotBatteryLines(energy, ctx.D, m, max);") && reader.Contains("body = Rules.BatteryLines(energy, ctx.D, tonight, max);"),
                "ReadBody：單獨的電池、電池槽裡那顆都傳這顆的容量");
            string rech = Body(reader, "static List<int> RechargerEnergies(GameItem recharger)");
            Check(rech.Contains("_rechargerCapacity.Clear();") && rech.Contains("_rechargerCapacity.Add(max);") && rech.Contains("_rechargerEnergy.Add(b.GetTagReadonly(EnergyTag).GetInt());")
                && rech.IndexOf("_rechargerEnergy.Clear();", StringComparison.Ordinal) >= 0, "RechargerEnergies：電量與容量一起記、每台重設");
            Check(reader.Contains("body = Rules.RechargerLines(RechargerEnergies(item), ctx.D, _rechargerCapacity);"), "充能器：容量跟著電量傳（RechargerEnergies 先跑完才讀容量）");
            Check(Regex.IsMatch(machine, @"info\.Power = PowerKind\.Battery;\s*info\.Energy = energy;\s*info\.Capacity = max;"), "MachineRules：有容量的電池記容量");
            string add = Body(rules, "static void AddPower(List<Line> lines, MachineInfo m, Display d, Strings s)");
            Check(add.Contains("Line.Prefixed(s.Power, s.Short.Power, ChargeText(m.Energy, m.Capacity, d.ChargeUnit), color)") && add.Contains("lines.Add(new Line(Kj(m.Energy), color));"),
                "AddPower：選 % 時加前綴（長短照 Strings），kJ 照舊沒有前綴");
            Check(Body(rules, "static void AddWater(List<Line> lines, Strings s, WaterInfo w, Display d)").Contains("VolumeText(w.VolumeUl, w.CapacityUl, d.VolumeUnit)"), "AddWater：液量照單位");
            // 改了設定下一輪重算就換上：每輪從 Settings 讀一份 Display，排版快取的 Key 照每一行的字與短的字（單位不同，字就不同）
            Check(runner.Contains("D = Settings.ReadDisplay(),"), "Runner：每輪重算讀一份新的 Display（店內設定改了下一輪生效）");
            string key = Body(renderer, "static string Key(List<Line> lines, LabelStyle style, float scale, float itemWidth, float itemHeight, float nameHeight, out bool recharger, out bool wraps)");
            Check(key.Contains(".Append(l.Text).Append('\\u0001').Append(l.Short).Append('\\u0001').Append(l.Prefix).Append('\\u0001').Append(l.Value);"),
                "排版快取的 Key 記每行的字、短的字、前綴、數值：換單位不用另外清快取");
        }
        // ── 第 2 段：不會運作的原因 1～3 個──

        /// <summary>第 2 段的測試（Part114 叫）。</summary>
        static void Part114Reasons()
        {
            ReasonSetting114();
            ReasonFirstSame114();
            ReasonCases114();
            ReasonPower114();
            AmmoShortages114();
            ReasonLines114();
            ReasonWords114();
            ReasonSource114();
        }

        /// <summary>Judge 一次，回「原因1 / 原因2 / 原因3」（None 不寫）。</summary>
        static string Reasons114(MachineKind kind, MachineFacts f, int max, bool insufficient = false, bool ignoreFridges = false)
        {
            var info = new MachineInfo { Insufficient = insufficient, Power = PowerKind.Battery, Energy = 5, Capacity = 100 };
            MachineLogic.Judge(info, kind, f, true, ignoreFridges, false, max);
            return string.Join(" / ", new[] { info.Reason, info.SecondReason, info.ThirdReason }.Where(r => r != Reason.None));
        }

        /// <summary>設定：開關改四選一、key 不變、位置不變、舊的 true／false、四個名稱、壞值、Display 的兩個值。</summary>
        static void ReasonSetting114()
        {
            var d = SettingDefs.ShowMachineReason;
            Eq(string.Join(",", Enum.GetNames(typeof(MachineReasonMode))), "Off,One,UpToTwo,UpToThree", "MachineReasonMode 的順序就是下拉的順序");
            Check(d.IsChoice && d.Key == "ShowMachineReason" && d.Page == SettingPage.Machines, "顯示原因：下拉、key 照舊、機器頁");
            Eq(d.Index, SettingDefs.ShowMachineTonightNet.Index + 1, "位置不變：今晚的電力收支下面");
            Eq(d.NameOf(d.Default), "One", "預設 1 個（等於以前的開）");
            Check(d.OldTrue == (int)MachineReasonMode.One && d.OldFalse == (int)MachineReasonMode.Off, "舊的 true → 1 個、false → 不顯示（更新後畫面不變）");
            var problems = new List<string>();
            foreach (var (raw, want) in new[] { ("true", MachineReasonMode.One), ("false", MachineReasonMode.Off), (" TRUE ", MachineReasonMode.One), ("Off", MachineReasonMode.Off),
                ("one", MachineReasonMode.One), ("UpToTwo", MachineReasonMode.UpToTwo), (" uptothree ", MachineReasonMode.UpToThree) })
                Eq(SettingValues.Parse(new Dictionary<string, string> { ["ShowMachineReason"] = raw }, problems).Get(d), (int)want, $"讀「{raw}」→ {want}");
            Eq(problems.Count, 0, "舊的開關值與四個名稱都讀得懂、不記問題");
            Check(d.IsOldToggleValue("false") && !d.IsOldToggleValue("One"), "true／false 認得出是以前開關的值");
            foreach (var bad in new[] { "2", "UpTo2", "Three" })
                Eq(SettingValues.Parse(new Dictionary<string, string> { ["ShowMachineReason"] = bad }, problems).Get(d), (int)MachineReasonMode.One, $"壞值「{bad}」：退回預設 1 個");
            Eq(problems.Count, 3, "壞值各記一個問題");
            foreach (MachineReasonMode m in Enum.GetValues(typeof(MachineReasonMode)))
            {
                var v = new SettingValues();
                v.Set(d, (int)m);
                var written = v.Entries().First(e => e.key == "ShowMachineReason");
                Check(written.kind == SettingKind.Choice && written.name == m.ToString(), $"{m}：寫出名稱");
                var back = SettingValues.Parse(v.Entries().ToDictionary(e => e.key, e => e.kind == SettingKind.Toggle ? (e.value != 0 ? "true" : "false") : e.name), problems);
                Eq(back.Get(d), (int)m, $"{m}：寫出、讀回");
            }
            Eq(string.Join(",", Enum.GetValues(typeof(MachineReasonMode)).Cast<MachineReasonMode>().Select(MachineLogic.ReasonCount)), "0,1,2,3", "最多幾個：不顯示 0、1 個 1、最多 2 個 2、最多 3 個 3");
            Check(new Display().MachineReason && new Display().MaxReasons == 1, "Display 的預設：顯示、1 個");
            Check(!Display.AllOff().MachineReason && Display.AllOff().MaxReasons == 0, "全關的一份：不顯示、0 個（只畫圖示的一輪、全店快照不多讀）");
            Check(!SettingDefs.AffectsSnapshot(d) && SettingDeps.IsEnabled(d, x => 0), "只管資訊框的字：不丟快照、不變灰");
            var r = new SettingValues();
            r.Set(d, (int)MachineReasonMode.UpToThree);
            r.ResetPage(SettingPage.Machines);
            Eq(r.Get(d), (int)MachineReasonMode.One, "恢復機器頁的預設：回到 1 個");
        }

        /// <summary>
        /// 第一個永遠和 1 個時一樣：每一種機器亂數產生很多組事實（固定種子），四種模式的 Reason、Status、進度都和 1 個時一樣；
        /// 1 個時的第二行和 1.13.x 一樣（只有彈藥復裝機的清洗＋缺電那種有）；多的原因不重複、不和第一個一樣、缺電只在最後。
        /// </summary>
        static void ReasonFirstSame114()
        {
            var rnd = new Random(768);
            string[] states = { "", MachineLogic.StateReady, MachineLogic.StateWorking, MachineLogic.StateDesequencing };
            Reason[] ammo = { Reason.None, Reason.NoProjectile, Reason.NoPowder, Reason.NoCasing, Reason.NoPrimer };
            bool B() => rnd.Next(2) == 0;
            int bad = 0, checkedCount = 0;
            foreach (MachineKind kind in Enum.GetValues(typeof(MachineKind)))
                for (int n = 0; n < 3000; n++)
                {
                    MachineFacts F() => new MachineFacts();
                    var seed = rnd.Next();
                    MachineFacts Make()
                    {
                        var r2 = new Random(seed);
                        bool b() => r2.Next(2) == 0;
                        var f = F();
                        f.RunsTonight = r2.Next(5) != 0;
                        f.State = states[r2.Next(states.Length)];
                        f.HasContainer = b(); f.ContainerTotal = r2.Next(3) * 1000; f.ContainerWater = r2.Next(2) * 1000; f.PurifierCap = 9900; f.PurifierRemovable = r2.Next(2);
                        f.FreeCapacity = r2.Next(2); f.Evaporable = b(); f.CompositionUnknown = r2.Next(4) == 0;
                        f.OutputFitsIngot = b(); f.OutputFitsScrap = b(); f.BlastModule = b(); f.JunkModule = b(); f.OreCount = r2.Next(4); f.JunkCount = r2.Next(2) * 6;
                        f.HasChip = b(); f.HasRequiredItems = b(); f.CanStart = b(); f.ChipHasRecipe = b(); f.StartTarget = r2.Next(2) * 50;
                        f.HasCard = b(); f.OutputOccupied = b(); f.CardWritable = b();
                        f.HasSeed = b(); f.EnoughWater = b(); f.WaterSlotDry = b(); f.HasPlan = b(); f.PlanBlocked = b(); f.HasUsableDisk = b();
                        f.UsableCount = r2.Next(2); f.RasHasWater = b(); f.RasHasLiveStock = b(); f.HasInput = b(); f.BatteryEmpty = b();
                        f.AmmoShortage = ammo[r2.Next(ammo.Length)]; f.AmmoShortage2 = ammo[r2.Next(ammo.Length)]; f.AmmoShortage3 = ammo[r2.Next(ammo.Length)];
                        f.CleanPending = b(); f.OutputCount = r2.Next(2); f.TurboReady = b(); f.ProgrammerReady = b(); f.InputsEmpty = b();
                        return f;
                    }
                    bool insufficient = B(), ignore = B(), moisture = B();
                    var baseInfo = new MachineInfo { Insufficient = insufficient };
                    var baseProgress = MachineLogic.Judge(baseInfo, kind, Make(), true, ignore, moisture);
                    var oneInfo = new MachineInfo { Insufficient = insufficient };
                    var oneProgress = MachineLogic.Judge(oneInfo, kind, Make(), true, ignore, moisture, 1);
                    // 1 個：和沒給 maxReasons（1.13.x 的呼叫）一模一樣，第三行一定沒有
                    if (oneInfo.Reason != baseInfo.Reason || oneInfo.SecondReason != baseInfo.SecondReason || oneInfo.ThirdReason != Reason.None
                        || !oneInfo.Status.Equals(baseInfo.Status) || oneProgress != baseProgress) bad++;
                    foreach (int max in new[] { 0, 2, 3 })
                    {
                        var info = new MachineInfo { Insufficient = insufficient };
                        var progress = MachineLogic.Judge(info, kind, Make(), true, ignore, moisture, max);
                        checkedCount++;
                        if (info.Reason != baseInfo.Reason || !info.Status.Equals(baseInfo.Status) || progress != baseProgress) { bad++; continue; }
                        var all = new[] { info.Reason, info.SecondReason, info.ThirdReason };
                        int count = all.Count(x => x != Reason.None);
                        // 中間不留空、不重複、不超過上限（彈藥復裝機清洗＋缺電那種 1、2 個時照舊兩行）
                        if (info.SecondReason == Reason.None && info.ThirdReason != Reason.None) bad++;
                        if (all.Where(x => x != Reason.None).Distinct().Count() != count) bad++;
                        bool ammoClean = kind == MachineKind.AmmoPress && info.Reason == Reason.NoPower && MachineLogic.IsAmmoShortage(info.SecondReason);
                        if (count > Math.Max(max, ammoClean ? 2 : 1) && max != 0) bad++;
                        if (max <= 1 && (info.SecondReason != baseInfo.SecondReason || info.ThirdReason != Reason.None)) bad++;
                        // 缺電（第一個以外）只能在最後一個
                        if (!ammoClean && (info.SecondReason == Reason.NoPower && info.ThirdReason != Reason.None)) bad++;
                    }
                }
            Eq(bad, 0, "亂數的事實：四種模式的第一個原因、狀態圖示、進度都和 1 個時一樣，多的原因不重複、不留空、缺電在最後");
            Check(checkedCount == Enum.GetValues(typeof(MachineKind)).Length * 3000 * 3, "每種機器都跑了 3000 組 × 三種模式");
        }

        /// <summary>每一台機器會多寫什麼：照判斷的順序、只寫確定缺的。</summary>
        static void ReasonCases114()
        {
            string R(MachineKind k, MachineFacts f, int max = 3) => Reasons114(k, f, max);
            string ready = MachineLogic.StateReady;
            // 印表機
            Eq(R(MachineKind.Printer, new MachineFacts { State = ready, HasChip = false, HasRequiredItems = false, CanStart = false }), "NoChip", "印表機沒晶片：只有缺晶片（不知道要什麼材料、模組）");
            Eq(R(MachineKind.Printer, new MachineFacts { State = ready, HasChip = true, ChipHasRecipe = false }), "NoRecipe", "晶片未選配方：只有未選配方");
            Eq(R(MachineKind.Printer, new MachineFacts { State = ready, HasChip = true, HasRequiredItems = false, CanStart = false }), "NoInput / NoModule", "缺料又缺模組：兩個都寫，缺料在前");
            Eq(R(MachineKind.Printer, new MachineFacts { State = ready, HasChip = true, HasRequiredItems = true, CanStart = false }), "NoModule", "只缺模組");
            Eq(R(MachineKind.Printer, new MachineFacts { State = ready, HasChip = true, HasRequiredItems = false, CanStart = false }, 2), "NoInput / NoModule", "最多 2 個：一樣兩個");
            Eq(R(MachineKind.Printer, new MachineFacts { State = ready, HasChip = true, HasRequiredItems = false, CanStart = false }, 1), "NoInput", "1 個：只有第一個");
            Eq(R(MachineKind.Printer, new MachineFacts { State = MachineLogic.StateWorking }), "", "運作中：沒有原因");
            // 解序器
            Eq(R(MachineKind.Desequencer, new MachineFacts { State = ready, HasCard = false, HasChip = false, OutputOccupied = true }), "NoCard / NoChip / OutputFull", "解序器沒卡、沒晶片、產出滿：三個照順序");
            Eq(R(MachineKind.Desequencer, new MachineFacts { State = ready, HasCard = false, HasChip = false, OutputOccupied = true }, 2), "NoCard / NoChip", "最多 2 個：前兩個");
            Eq(R(MachineKind.Desequencer, new MachineFacts { State = ready, HasCard = true, HasChip = false, CardWritable = false, OutputOccupied = true }), "NoChip / OutputFull", "有卡沒晶片：寫不寫得了不猜");
            Eq(R(MachineKind.Desequencer, new MachineFacts { State = ready, HasCard = true, HasChip = true, CardWritable = false, OutputOccupied = true }), "NoCard / OutputFull", "有卡有晶片但寫不了：缺鑰匙卡、產出滿了");
            Eq(R(MachineKind.Desequencer, new MachineFacts { State = ready, HasCard = false, HasChip = true, OutputOccupied = false }), "NoCard", "只缺卡");
            Eq(R(MachineKind.Desequencer, new MachineFacts { State = MachineLogic.StateDesequencing, OutputOccupied = true, HasCard = false, HasChip = false }), "OutputFull", "解序中：只有產出滿了");
            // 水耕機
            Eq(R(MachineKind.Hydroponic, new MachineFacts { HasSeed = false, WaterSlotDry = true }), "NoSeed / NoWater", "沒種子、水格沒容器或 0 ml：缺種子、缺水");
            Eq(R(MachineKind.Hydroponic, new MachineFacts { HasSeed = false, WaterSlotDry = false }), "NoSeed", "沒種子、水格有水：算不出夠不夠，不寫缺水");
            Eq(R(MachineKind.Hydroponic, new MachineFacts { HasSeed = true, EnoughWater = false, WaterSlotDry = true }), "NoWater", "有種子缺水：照舊一個");
            // DNA 編輯器
            Eq(R(MachineKind.DnaManipulator, new MachineFacts { State = ready, HasPlan = false, HasSeed = false, HasUsableDisk = false }), "NoSeed / NoDisk", "沒種子、沒能用的碟：缺種子、缺資料碟");
            Eq(R(MachineKind.DnaManipulator, new MachineFacts { State = ready, HasPlan = false, HasSeed = false, HasUsableDisk = true }), "NoSeed", "沒種子、有碟：只有缺種子");
            Eq(R(MachineKind.DnaManipulator, new MachineFacts { State = ready, HasPlan = false, HasSeed = true, HasUsableDisk = false }), "NoDisk", "有種子沒計畫：照舊缺資料碟");
            Eq(R(MachineKind.DnaManipulator, new MachineFacts { State = ready, HasPlan = true, PlanBlocked = true, HasSeed = true, HasUsableDisk = false }), "Blocked", "無法開始：只有它自己");
            Eq(R(MachineKind.DnaManipulator, new MachineFacts { State = ready, HasPlan = false, HasSeed = false }), "NoSeed", "沒讀碟（預設當作有）：不多寫");
            // 循環水養殖系統
            Eq(R(MachineKind.Ras, new MachineFacts { RasHasWater = false, RasHasLiveStock = false }), "NoWater / NoInput", "缺水又沒有活的：缺水、缺料");
            Eq(R(MachineKind.Ras, new MachineFacts { RasHasWater = true, RasHasLiveStock = false }), "NoInput", "有水沒有活的：缺料");
            Eq(R(MachineKind.Ras, new MachineFacts { RasHasWater = false, RasHasLiveStock = true }), "NoWater", "有活的缺水：缺水");
            // 熔爐
            Eq(R(MachineKind.Furnace, new MachineFacts { OutputFitsIngot = false, OreCount = 0 }), "OutputFull / NoInput", "產出放不下錠、材料不夠一爐：產出滿了、缺料");
            Eq(R(MachineKind.Furnace, new MachineFacts { OutputFitsIngot = false, OreCount = 2 }), "OutputFull", "產出放不下、材料夠：只有產出滿了");
            Eq(R(MachineKind.Furnace, new MachineFacts { OutputFitsIngot = false, OreCount = 2, BlastModule = true }), "OutputFull / NoInput", "高爐模組要 3 件、只有 2 件：也缺料");
            Eq(R(MachineKind.Furnace, new MachineFacts { OutputFitsIngot = false, JunkModule = true, JunkCount = 6 }), "OutputFull", "垃圾模組有 6 件垃圾：材料夠");
            Eq(R(MachineKind.Furnace, new MachineFacts { OutputFitsIngot = true, OutputFitsScrap = false, JunkModule = true, JunkCount = 6 }), "OutputFull", "廢金屬放不下的產出滿了：材料夠，不多寫");
            Eq(R(MachineKind.Furnace, new MachineFacts { OutputFitsIngot = true, OreCount = 0 }), "NoInput", "只缺料");
            // 只會有一個的
            foreach (var (k, f, want) in new (MachineKind, MachineFacts, string)[]
            {
                (MachineKind.Purifier, new MachineFacts { HasContainer = false }, "NoContainer"),
                (MachineKind.MoistureFarm, new MachineFacts { HasContainer = true, FreeCapacity = 0 }, "OutputFull"),
                (MachineKind.Evaporator, new MachineFacts { HasContainer = true, ContainerTotal = 0 }, "NoWater"),
                (MachineKind.Fridge, new MachineFacts { UsableCount = 0 }, "NoInput"),
                (MachineKind.VendingMachine, new MachineFacts { UsableCount = 0 }, "NoInput"),
                (MachineKind.WineRack, new MachineFacts { UsableCount = 0 }, "NoInput"),
                (MachineKind.VendingFountain, new MachineFacts { UsableCount = 0 }, "NoWater"),
                (MachineKind.Recycler, new MachineFacts { HasInput = false }, "NoInput"),
                (MachineKind.Deconstructor, new MachineFacts { HasInput = false }, "NoInput"),
                (MachineKind.Repackager, new MachineFacts { HasInput = false }, "NoStolen"),
            })
                Eq(R(k, f), want, $"{k}：本來就只會有一個");
            // 彈藥復裝機：MachineRules 算好的第二、第三個
            Eq(R(MachineKind.AmmoPress, new MachineFacts { AmmoShortage = Reason.NoPowder, AmmoShortage2 = Reason.NoProjectile, AmmoShortage3 = Reason.NoCasing }),
                "NoPowder / NoProjectile / NoCasing", "彈藥復裝機：第二、第三個照算好的");
            Eq(R(MachineKind.AmmoPress, new MachineFacts { State = MachineLogic.StateWorking, AmmoShortage = Reason.NoPowder, AmmoShortage2 = Reason.NoCasing }), "", "在裝一發：沒有原因");
            // 今晚不會跑、忽略的冰箱：一個都不寫
            Eq(R(MachineKind.Ras, new MachineFacts { RunsTonight = false, RasHasWater = false }), "", "今晚不會跑（客人的、不在店裡的）：沒有原因");
            Eq(Reasons114(MachineKind.Fridge, new MachineFacts { UsableCount = 0, BatteryEmpty = true }, 3, insufficient: true, ignoreFridges: true), "", "忽略沒裝電池的冰箱：一個都不寫（缺電也不寫）");
        }

        /// <summary>缺電排最後、一定留位置；彈藥復裝機的清洗＋缺電照舊缺電在最上面。</summary>
        static void ReasonPower114()
        {
            string ready = MachineLogic.StateReady;
            MachineFacts Three() => new MachineFacts { State = ready, HasCard = false, HasChip = false, OutputOccupied = true };
            Eq(Reasons114(MachineKind.Desequencer, Three(), 1, insufficient: true), "NoCard", "1 個：有別的原因就不寫缺電（照舊）");
            Eq(Reasons114(MachineKind.Desequencer, Three(), 2, insufficient: true), "NoCard / NoPower", "最多 2 個：第一個＋缺電");
            Eq(Reasons114(MachineKind.Desequencer, Three(), 3, insufficient: true), "NoCard / NoChip / NoPower", "最多 3 個：前兩個＋缺電");
            Eq(Reasons114(MachineKind.Desequencer, Three(), 3), "NoCard / NoChip / OutputFull", "電夠：三個都是別的原因");
            Eq(Reasons114(MachineKind.Fridge, new MachineFacts { UsableCount = 0 }, 3, insufficient: true), "NoInput / NoPower", "只有一個原因＋缺電");
            Eq(Reasons114(MachineKind.Printer, new MachineFacts { State = MachineLogic.StateWorking }, 3, insufficient: true), "NoPower", "運作中：只可能有缺電");
            Eq(Reasons114(MachineKind.Fridge, new MachineFacts { UsableCount = 1 }, 3, insufficient: true), "NoPower", "沒有別的原因：缺電（和 1 個一樣）");
            Eq(Reasons114(MachineKind.Ras, new MachineFacts { RunsTonight = false, RasHasWater = false }, 3, insufficient: true), "", "今晚不會跑：缺電也不寫");
            // 彈藥復裝機：今晚只有清洗要做、電不夠
            MachineFacts Clean() => new MachineFacts { AmmoShortage = Reason.NoPowder, AmmoShortage2 = Reason.NoCasing, AmmoShortage3 = Reason.NoPrimer, CleanPending = true };
            Eq(Reasons114(MachineKind.AmmoPress, Clean(), 1, insufficient: true), "NoPower / NoPowder", "清洗＋缺電、1 個：照舊兩行（缺電在最上面）");
            Eq(Reasons114(MachineKind.AmmoPress, Clean(), 2, insufficient: true), "NoPower / NoPowder", "最多 2 個：缺電＋1 個（和 1 個一樣）");
            Eq(Reasons114(MachineKind.AmmoPress, Clean(), 3, insufficient: true), "NoPower / NoPowder / NoCasing", "最多 3 個：缺電＋2 個");
            Eq(Reasons114(MachineKind.AmmoPress, Clean(), 0, insufficient: true), "NoPower / NoPowder", "不顯示：Judge 照樣填（Rules 不畫）");
            Eq(Reasons114(MachineKind.AmmoPress, Clean(), 3), "NoPowder / NoCasing / NoPrimer", "清洗、電夠：照一般的三個");
            // 狀態圖示照舊只看第一個
            var a = new MachineInfo { Insufficient = true };
            var b = new MachineInfo { Insufficient = true };
            MachineLogic.Judge(a, MachineKind.Desequencer, Three(), true, false, false, 1);
            MachineLogic.Judge(b, MachineKind.Desequencer, Three(), true, false, false, 3);
            Check(a.Status.Equals(b.Status), "狀態圖示只看第一個：最多 3 個和 1 個一樣");
            Check(Rules.StopsTonight(b) && Rules.TonightDraw(true, b.Reason, true, 4, false) == Rules.TonightDraw(true, a.Reason, true, 4, false), "剩幾天、今晚扣不扣電照第一個");
        }

        /// <summary>彈藥復裝機缺的每一樣：第一個一定和 AmmoShortage 一樣；只寫確定缺的。</summary>
        static void AmmoShortages114()
        {
            string S(List<AmmoPart> pr, List<AmmoPart> pw, List<AmmoPart> ca, List<AmmoPart> pm)
            {
                var l = MachineLogic.AmmoShortages(pr, pw, ca, pm);
                return string.Join(" / ", new[] { l.A, l.B, l.C }.Where(r => r != Reason.None));
            }
            Eq(S(L(), L(), L(), L()), "NoPowder / NoProjectile / NoCasing", "全空：缺火藥、缺彈頭、整格沒有彈殼（底火不猜）");
            Eq(S(L(), L(), L(AP(Cas)), L()), "NoPowder / NoProjectile", "全空但有彈殼：不寫缺彈殼");
            Eq(S(L(), L(AP(Powd)), L(), L()), "NoProjectile / NoCasing", "有火藥沒彈頭、沒彈殼");
            Eq(S(L(AP(Proj)), L(), L(AP(Cas)), L()), "NoPowder / NoPrimer", "沒火藥：第一個是缺火藥，再看那個彈頭缺底火");
            Eq(S(L(AP(Proj, caliber: 9)), L(), L(AP(Cas, caliber: 22)), L(AP(Prim))), "NoPowder / NoCasing", "沒火藥、口徑不合：缺火藥、缺彈殼");
            Eq(S(L(AP(Proj)), L(AP(Powd, uses: 1)), L(), L()), "NoPrimer / NoPowder / NoCasing", "有彈頭：底火、火藥（次數不夠）、彈殼照順序");
            Eq(S(L(AP(Proj, noPrimer: true)), L(AP(Powd, uses: 1)), L(AP(Cas)), L()), "NoPowder", "不用底火的彈頭只缺火藥");
            Eq(S(L(AP(Proj)), L(AP(Powd)), L(AP(Cas)), L(AP(Prim))), "", "都齊：開得了，沒有原因");
            // 2026-12-25 審查後：一步一步推（補了前一個以後還會看到的）。補了底火，x 1 的 .22 就做得成，口徑 9 缺的彈殼不算確定缺
            Eq(S(L(AP(Proj, x: 1), AP(Proj, x: 0, caliber: 9)), L(AP(Powd)), L(AP(Cas)), L()), "NoPrimer", "補了底火 .22 就做得成：只寫缺底火");
            Eq(S(L(AP(Proj, x: 0), AP(Proj, x: 1, caliber: 10)), L(), L(AP(Cas, caliber: 10)), L(AP(Prim))), "NoPowder", "左 .22、右 10mm、只有 10mm 的彈殼、火藥用完：只寫缺火藥（補了就做 10mm）");
            Eq(S(L(AP(Proj, x: 0), AP(Proj, x: 1, caliber: 10)), L(), L(AP(Cas, caliber: 9)), L()), "NoPowder / NoPrimer / NoCasing", "火藥、底火、彈殼都缺：照順序三個");
            Eq(S(L(AP(Proj, caliber: -1)), L(AP(Powd)), L(), L(AP(Prim))), "NoCasing", "口徑小於 0 的彈頭、沒有任何彈殼：缺彈殼");
            Eq(S(L(AP(Proj, caliber: 9), AP(Proj, x: 1)), L(AP(Powd)), L(AP(Cas)), L(AP(Prim))), "", "第一個開不了、第二個開得了：今晚開始");
            Eq(S(L(AP(Proj, ammoId: false)), L(AP(Powd)), L(), L()), "NoProjectile / NoCasing", "沒有子彈 id 的彈頭不算可用");
            // 亂數：第一個一定和 AmmoShortage 一樣，開得了時是空的
            var rnd = new Random(576);
            int bad = 0, stepped = 0;
            // 真的補好一樣（測試用）：火藥加一大堆、加一個可用的底火、照格子順序第一個卡在彈殼的彈頭的口徑加一個彈殼（口徑小於 0 時給 22）
            void Supply(Reason r, List<AmmoPart> pr, List<AmmoPart> pw, List<AmmoPart> ca, List<AmmoPart> pm)
            {
                if (r == Reason.NoPowder) { pw.Add(AP(Powd, uses: 100000)); return; }
                if (r == Reason.NoPrimer) { pm.Add(AP(Prim)); return; }
                if (r != Reason.NoCasing) return;
                var sorted = pr.ToList();
                MachineLogic.AmmoGridOrder(sorted);
                var stuck = sorted.First(p => MachineLogic.AmmoProjectileUsable(p));
                ca.Add(AP(Cas, caliber: stuck.Caliber < 0 ? 22 : stuck.Caliber));
            }
            for (int n = 0; n < 20000; n++)
            {
                List<AmmoPart> Grid(string kind)
                {
                    var g = new List<AmmoPart>();
                    int c = rnd.Next(3);
                    for (int i = 0; i < c; i++)
                        g.Add(AP(rnd.Next(6) == 0 ? Powd : kind, uses: rnd.Next(3), owned: rnd.Next(5) != 0, caliber: rnd.Next(2) == 0 ? 22 : rnd.Next(3) == 0 ? -1 : 9,
                            noPrimer: rnd.Next(3) == 0, powder: rnd.Next(1, 4), x: rnd.Next(3), y: rnd.Next(3), ammoId: rnd.Next(6) != 0, single: rnd.Next(4) == 0));
                    return g;
                }
                var pr = Grid(Proj); var pw = Grid(Powd); var ca = Grid(Cas); var pm = Grid(Prim);
                var first = MachineLogic.AmmoShortage(pr.ToList(), pw.ToList(), ca.ToList(), pm.ToList(), out _);
                var (pr0, pw0, ca0, pm0) = (pr.ToList(), pw.ToList(), ca.ToList(), pm.ToList());
                var list = MachineLogic.AmmoShortages(pr0, pw0, ca0, pm0);
                if (list.A != first) bad++;
                var all = new[] { list.A, list.B, list.C }.Where(r => r != Reason.None).ToList();
                if (all.Distinct().Count() != all.Count || all.Count != list.Count || all.Any(r => !MachineLogic.IsAmmoShortage(r))) bad++;
                // 不改清單裡的資料（之後 AmmoLoadDays 還要用）
                if (!pw0.SequenceEqual(pw) || !ca0.SequenceEqual(ca) || !pm0.SequenceEqual(pm) || pr0.Count != pr.Count) bad++;
                // 把前一個真的補好以後再叫 AmmoShortage：結果要等於下一個（沒有下一個時是開得了或缺彈頭以後不猜的那種）
                var (pr1, pw1, ca1, pm1) = (pr.ToList(), pw.ToList(), ca.ToList(), pm.ToList());
                for (int k = 0; k < all.Count; k++)
                {
                    var r = all[k];
                    if (r == Reason.NoProjectile) break; // 補的是哪種彈頭不知道，後面照規則另外判斷
                    Supply(r, pr1, pw1, ca1, pm1);
                    var next = MachineLogic.AmmoShortage(pr1.ToList(), pw1.ToList(), ca1.ToList(), pm1.ToList(), out _);
                    var want = k + 1 < all.Count ? all[k + 1] : Reason.None;
                    if (next != want) { bad++; break; }
                }
                stepped++;
            }
            Eq(bad, 0, $"亂數的四格（{stepped} 組）：第一個和 AmmoShortage 一樣、開得了時是空的、不重複、都是四種缺料、不改清單；把前一個補好再算一次就是下一個");
        }

        /// <summary>資訊框的行：最多三行原因、都是原因行（橘字）、熱度插在全部原因下面；不顯示時一行都沒有。</summary>
        static void ReasonLines114()
        {
            var m = new MachineInfo { Reason = Reason.NoCard, SecondReason = Reason.NoChip, ThirdReason = Reason.NoPower, Power = PowerKind.Battery, Energy = 0, Capacity = 100, Insufficient = true };
            var lines = Rules.MachineLines(EnL, m, NoLiquidName);
            Eq(Colored(lines), "No card（Orange） / No chip（Orange） / No power（Orange） / 0kJ（Red）", "三行原因（橘字）在最上面、電那行照舊");
            Check(lines.Take(3).All(l => l.IsReason), "三行都是原因行");
            Eq(Join(Rules.WithExtras(lines, EnL, Heat(45), NoLiquidName)), "No card / No chip / No power / Heat 45% / 0kJ", "熱度插在全部原因下面");
            Eq(Rules.MachineLines(EnL, m, new Display { MachineReason = false, MachinePower = false, LiquidName = LiquidNameMode.Off }).Count, 0, "不顯示：一行原因都沒有");
            Eq(Join(Rules.MachineLines(HantL, m, NoLiquidName)), "缺鑰匙卡 / 缺晶片 / 缺電 / 0kJ", "繁中");
            // 水耕機的礦物質、飼料的原因照舊排在全部原因後面
            var h = new MachineInfo { Power = PowerKind.Empty, Reason = Reason.NoSeed, SecondReason = Reason.NoWater, Mineral = new MineralCheck(true, false, 1, 50, 10, MineralLevel.Low) };
            var hl = Rules.MachineLines(EnL, h, NoLiquidName);
            Eq(Join(hl), "No seed / No water / " + EnL.MineralLow, "礦物質在兩行原因後面");
        }

        /// <summary>9 種語言的字：三個新選項、說明的四行、下拉的字。</summary>
        static void ReasonWords114()
        {
            var csvs = AllCsvs();
            var finals = new (string key, string en, string zh, string hant)[]
            {
                ("opt_reason_one", "1 reason", "1 个", "1 個"),
                ("opt_reason_up_to_two", "Up to 2", "最多 2 个", "最多 2 個"),
                ("opt_reason_up_to_three", "Up to 3", "最多 3 个", "最多 3 個"),
                ("cfg_machine_reason_tip",
                    "Show a short reason in orange when a machine won't run tonight, for example {0}, {1} or {2}.\nOff = don't show\n1 reason = only the first one; fix it to see the next\nUp to 2, Up to 3 = several missing things at once",
                    "机器今晚不会运作时，用橙色显示简短的原因，例如{0}、{1}、{2}。\n不显示＝不显示原因\n1 个＝只写第一个，补好了再写下一个\n最多 2 个、最多 3 个＝同时缺好几样时一起写",
                    "機器今晚不會運作時，用橘色顯示簡短的原因，例如{0}、{1}、{2}。\n不顯示＝不顯示原因\n1 個＝只寫第一個，補好了再寫下一個\n最多 2 個、最多 3 個＝同時缺好幾樣時一起寫"),
            };
            foreach (var (key, en, zh, hant) in finals)
            {
                Eq(csvs["en"][key], en, $"en {key} 的定稿");
                Eq(csvs["zh"][key], zh, $"zh {key} 的定稿");
                Eq(csvs["zh-Hant"][key], hant, $"zh-Hant {key} 的定稿");
                CheckTranslated(csvs, key, en);
            }
            try
            {
                foreach (var l in AllLangs)
                {
                    var s = LangStrings.For(l);
                    var c = csvs[l];
                    string sep = OptionSep(l), join = l.StartsWith("zh", StringComparison.Ordinal) || l == "ja" ? "、" : ", ";
                    var rows = c["cfg_machine_reason_tip"].Split('\n');
                    Check(rows.Length == 4 && rows[0].Contains("{0}") && rows[0].Contains("{2}")
                        && rows[1].StartsWith(c["opt_dont_show"] + sep, StringComparison.Ordinal)
                        && rows[2].StartsWith(c["opt_reason_one"] + sep, StringComparison.Ordinal)
                        && rows[3].StartsWith(c["opt_reason_up_to_two"] + join + c["opt_reason_up_to_three"] + sep, StringComparison.Ordinal),
                        $"{l} 原因的說明：第一句、三個選項的行（開頭和下拉的字一樣，最多 2 個、最多 3 個合寫）");
                    Eq(string.Join("｜", SettingDefs.ShowMachineReason.ChoiceLabels.Select(f => f())),
                        string.Join("｜", c["opt_dont_show"], c["opt_reason_one"], c["opt_reason_up_to_two"], c["opt_reason_up_to_three"]), $"{l} 下拉的四個字");
                    string tip = SettingDefs.ShowMachineReason.Tip(s);
                    Check(!tip.Contains('{') && tip.Contains(s.NoPower), $"{l} 說明填完、例子有缺電");
                    foreach (var k in new[] { "opt_reason_one", "opt_reason_up_to_two", "opt_reason_up_to_three" })
                        Check(c[k] == c[k].Trim() && !c[k].Contains('\n'), $"{l} {k} 一行、前後沒有空白");
                }
            }
            finally
            {
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>碰 Unity 那一半：多讀的事實只在最多 2／3 個時讀、Judge 拿設定、ReadDisplay。</summary>
        static void ReasonSource114()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Code(string raw) => Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", "");
            string Src(string name) => Code(File.ReadAllText(Path.Combine(root, "mod", "src", name)));
            string rules = Src("MachineRules.cs"), settings = Src("Settings.cs"), logic = Src("MachineLogic.cs");
            Check(settings.Contains("MachineReason = Get(SettingDefs.ShowMachineReason) != (int)MachineReasonMode.Off,")
                && settings.Contains("MaxReasons = MachineLogic.ReasonCount((MachineReasonMode)Get(SettingDefs.ShowMachineReason)),"), "ReadDisplay：不是不顯示、最多幾個");
            Check(rules.Contains("ctx.IgnoreFridgesWithoutBattery, ctx.MoistureFarmFullOnly, ctx.D.MaxReasons);"), "MachineRules.Read：Judge 拿最多幾個");
            string fill = Body(rules, "static void Fill(MachineKind kind, GameItem m, MachineFacts f, ReadContext ctx)");
            Check(Regex.IsMatch(fill, @"if \(ctx\.D\.MaxReasons >= 2\)\s*\{\s*var dry = SlotItem\(m, 2\);\s*f\.WaterSlotDry = dry == null \|\| WaterHelper\.GetCurrentCapacityML\(dry\) <= 0;"),
                "水耕機沒種子：最多 2／3 個時才讀水格（沒容器或 0 ml）");
            Check(fill.Contains("if (!f.HasSeed && ctx.D.MaxReasons >= 2)")
                && fill.Contains("f.HasUsableDisk = PlantGeneticsHelper.IsWrittenDisk(input) || PlantGeneticsHelper.IsBlankDisk(output) || PlantGeneticsHelper.IsWrittenDisk(output);"),
                "DNA 編輯器沒種子：最多 2／3 個時才看碟（照 PlanOperation）");
            Check(Body(rules, "static void FillAmmoPress(GameItem m, MachineFacts f, ReadContext ctx)").Contains("if (!working && f.AmmoShortage != Reason.None && ctx.D.MaxReasons >= 2)"),
                "彈藥復裝機：最多 2／3 個、開不了時才多算");
            Check(Regex.Matches(rules, @"MaxReasons").Count == 4, "MachineRules 只有這四處看最多幾個（三個多讀的、Judge）");
            Check(!Regex.IsMatch(Body(logic, "internal static ReasonList Reasons(MachineKind kind, MachineFacts f, Reason first)"), @"new\s+List"), "Reasons 不配置清單（ReasonList 是值型別）");
        }
        // ── 第 3 段：資訊框左上角、名稱的下方與左上角──

        /// <summary>第 3 段的測試（Part114 叫）。</summary>
        static void Part114Positions()
        {
            PositionSettings114();
            PlaceOf114();
            IconsAndHeights114();
            ModuleTopLeft114();
            PixelTopLeft114();
            DodgeMirror114();
            PositionDefaults114();
            PositionWords114();
            PositionSource114();
        }

        /// <summary>設定：資訊框位置的位置、預設、存讀；名稱位置兩個的新選項、舊的名稱照讀、舊設定的搬法不變。</summary>
        static void PositionSettings114()
        {
            var d = SettingDefs.InfoBoxPosition;
            Check(d.IsChoice && d.Key == "InfoBoxPosition" && d.Page == SettingPage.General, "資訊框位置：下拉、key InfoBoxPosition、一般頁");
            Eq(d.Index, SettingDefs.InfoBoxOpacity.Index - 1, "資訊框位置在「資訊框不透明度」正上面");
            Eq(string.Join(",", d.Choices), "BottomLeft,TopLeft", "存的名稱");
            Eq(d.NameOf(d.Default), "BottomLeft", "預設左下角（1.13.x 的樣子）");
            Check(d.OldTrue < 0, "新設定，不收開關的值");
            var problems = new List<string>();
            foreach (var (raw, want) in new[] { ("TopLeft", 1), (" bottomleft ", 0), ("TOPLEFT", 1) })
                Eq(SettingValues.Parse(new Dictionary<string, string> { ["InfoBoxPosition"] = raw }, problems).Get(d), want, $"讀「{raw}」");
            Eq(problems.Count, 0, "名稱都讀得懂");
            Eq(SettingValues.Parse(new Dictionary<string, string> { ["InfoBoxPosition"] = "Top" }, problems).Get(d), 0, "壞值：退回預設左下角");
            Eq(problems.Count, 1, "壞值記一個問題");
            problems.Clear();
            Check(SettingValues.Parse(new Dictionary<string, string>(), problems).Get(d) == 0 && problems.Count == 0, "沒有這個 key（1.13.x 以前）：預設、不記 log");
            Check(!SettingDefs.AffectsSnapshot(d) && SettingDeps.IsEnabled(d, x => 0), "不丟快照、不變灰");
            var r = new SettingValues();
            r.Set(d, 1);
            r.ResetPage(SettingPage.General);
            Eq(r.Get(d), 0, "恢復一般頁的預設：左下角");
            foreach (var (def, value, name) in new[] { (d, 1, "TopLeft"), (SettingDefs.NamePosition, (int)NamePosition.Bottom, "Bottom"),
                (SettingDefs.IdleNamePosition, (int)IdleNamePosition.TopLeft, "TopLeft"), (SettingDefs.IdleNamePosition, (int)IdleNamePosition.Bottom, "Bottom") })
            {
                var v = new SettingValues();
                v.Set(def, value);
                var written = v.Entries().First(e => e.key == def.Key);
                Check(written.name == name, $"{def.Key}＝{name}：寫出名稱");
                var back = SettingValues.Parse(v.Entries().ToDictionary(e => e.key, e => e.kind == SettingKind.Toggle ? (e.value != 0 ? "true" : "false") : e.name), problems);
                Eq(back.Get(def), value, $"{def.Key}＝{name}：寫出、讀回");
            }
            // 1.13.x 存的名稱照讀（存的是名稱，enum 插了新值、位置變了也一樣）
            foreach (var (key, raw, want) in new[] { ("NamePosition", "Top", (int)NamePosition.Top), ("NamePosition", "InfoBox", (int)NamePosition.InfoBox),
                ("IdleNamePosition", "Top", (int)IdleNamePosition.Top), ("IdleNamePosition", "Center", (int)IdleNamePosition.Center), ("IdleNamePosition", "BottomLeft", (int)IdleNamePosition.BottomLeft) })
            {
                var def = SettingDefs.All.First(x => x.Key == key);
                Eq(SettingValues.Parse(new Dictionary<string, string> { [key] = raw }, problems).Get(def), want, $"1.13.x 的 {key}＝{raw} 照讀");
            }
            Eq(problems.Count, 0, "舊的名稱都讀得懂");
            Eq((NamePosition)SettingDefs.NamePosition.Default, NamePosition.Top, "名稱位置（顯示時）預設照舊上方");
            Eq((IdleNamePosition)SettingDefs.IdleNamePosition.Default, IdleNamePosition.Top, "名稱位置（未顯示時）預設照舊上方");
            // 舊設定的搬法照舊
            var notes = new List<string>();
            var old = SettingValues.FromOldConfig(new Dictionary<string, string> { ["NamePosition"] = "Label" }, problems, notes);
            Check(old.Get(SettingDefs.NamePosition) == (int)NamePosition.InfoBox && old.Get(SettingDefs.IdleNamePosition) == (int)IdleNamePosition.BottomLeft,
                "1.0.x 的 Label：照舊轉成 InfoBox、未顯示時 BottomLeft（不是新插的 TopLeft）");
        }

        /// <summary>這一輪名稱畫在哪、資訊框貼哪個角：每一種組合。</summary>
        static void PlaceOf114()
        {
            foreach (IdleNamePosition idle in Enum.GetValues(typeof(IdleNamePosition)))
                foreach (NamePosition shown in Enum.GetValues(typeof(NamePosition)))
                    foreach (InfoBoxPosition pos in Enum.GetValues(typeof(InfoBoxPosition)))
                    {
                        var full = Rules.NamePlaceOf(ShowState.Full, idle, shown);
                        var names = Rules.NamePlaceOf(ShowState.Names, idle, shown);
                        var wantFull = shown switch { NamePosition.Bottom => NamePlace.Bottom, NamePosition.InfoBox => NamePlace.InfoBox, _ => NamePlace.Top };
                        var wantNames = idle switch
                        {
                            IdleNamePosition.Center => NamePlace.Center,
                            IdleNamePosition.Bottom => NamePlace.Bottom,
                            IdleNamePosition.TopLeft => NamePlace.InfoBox,
                            IdleNamePosition.BottomLeft => NamePlace.InfoBox,
                            _ => NamePlace.Top,
                        };
                        string what = $"未顯示時 {idle}、顯示時 {shown}、資訊框 {pos}";
                        Eq(full, wantFull, $"完整資訊（{what}）：照顯示時");
                        Eq(names, wantNames, $"只畫名稱（{what}）：照未顯示時");
                        Eq(Rules.InfoCornerOf(ShowState.Full, idle, pos), pos, $"完整資訊（{what}）：資訊框照「資訊框位置」");
                        Eq(Rules.InfoCornerOf(ShowState.Names, idle, pos), idle == IdleNamePosition.TopLeft ? InfoBoxPosition.TopLeft : InfoBoxPosition.BottomLeft,
                            $"只畫名稱（{what}）：照名稱自己的角，不看資訊框位置");
                    }
            // 決定 770：兩個狀態選得到同一個位置（按 Tab 時名稱不跳）
            foreach (var (idle, shown, pos, what) in new[]
            {
                (IdleNamePosition.Top, NamePosition.Top, InfoBoxPosition.BottomLeft, "上方＋上方"),
                (IdleNamePosition.Bottom, NamePosition.Bottom, InfoBoxPosition.TopLeft, "下方＋下方"),
                (IdleNamePosition.BottomLeft, NamePosition.InfoBox, InfoBoxPosition.BottomLeft, "左下角＋資訊框（左下）"),
                (IdleNamePosition.TopLeft, NamePosition.InfoBox, InfoBoxPosition.TopLeft, "左上角＋資訊框（左上）"),
            })
                Check(Rules.NamePlaceOf(ShowState.Names, idle, shown) == Rules.NamePlaceOf(ShowState.Full, idle, shown)
                    && (Rules.NamePlaceOf(ShowState.Full, idle, shown) != NamePlace.InfoBox || Rules.InfoCornerOf(ShowState.Names, idle, pos) == Rules.InfoCornerOf(ShowState.Full, idle, pos)),
                    $"{what}：按 Tab 前後名稱在同一個位置（名稱在資訊框裡時角也一樣）");
            Eq(Rules.InfoCornerOf(ShowState.None, IdleNamePosition.TopLeft, InfoBoxPosition.BottomLeft), InfoBoxPosition.TopLeft, "不畫的狀態照名稱自己的角（用不到）");
            // 名稱在資訊框裡、資訊框在左上：行的順序不變，名稱照舊是第一行
            var info = new List<Line>();
            var lines = new List<Line> { new Line("Tank", LineColor.Name), Line.Reason("No power"), new Line("98.5%") };
            Check(!Rules.SplitName(lines, NamePlace.InfoBox, info).HasValue && Join(info) == "Tank / No power / 98.5%", "資訊框在左上：行的順序不變（名稱、原因、其他）");
            var bottomName = Rules.SplitName(lines, NamePlace.Bottom, info);
            Check(bottomName.HasValue && bottomName.Value.Text == "Tank" && Join(info) == "No power / 98.5%", "下方：名稱另外一個框");
        }

        /// <summary>名稱要閃的圖示寬（上方閃右上、下方閃右下）、充能器算進去的名稱框高（資訊框往名稱那一邊長時才算）。</summary>
        static void IconsAndHeights114()
        {
            var status = new ItemStatus(StatusIcon.Warning, true);
            var top = new IconSettings { Position = StatusIconPosition.TopRight };
            var bottom = new IconSettings { Position = StatusIconPosition.BottomRight };
            float two = IconArt.FrameWidth(true);
            foreach (NamePlace place in Enum.GetValues(typeof(NamePlace)))
            {
                Eq(Rules.NameIconsWidth(status, top, place), place == NamePlace.Top ? two : 0f, $"{place}、圖示在右上：{(place == NamePlace.Top ? "閃" : "不閃")}");
                Eq(Rules.NameIconsWidth(status, bottom, place), place == NamePlace.Bottom ? two : 0f, $"{place}、圖示在右下：{(place == NamePlace.Bottom ? "閃" : "不閃")}");
                Eq(Rules.NameIconsWidth(default, top, place), 0f, $"{place}、沒有圖示：0");
            }
            Eq(Rules.NameIconsWidth(status, top, NamePlace.Top), Rules.TopIconsWidth(status, top), "上方：和以前的 TopIconsWidth 一樣");
            Eq(Rules.NameIconsWidth(new ItemStatus(StatusIcon.Idle, false), bottom, NamePlace.Bottom), IconArt.FrameWidth(false), "一個圖示的寬");
            Eq(Rules.NameIconsWidth(status, null, NamePlace.Top), 0f, "沒有設定：0");
            // 重新換行：上方、下方都可以
            foreach (NamePlace place in Enum.GetValues(typeof(NamePlace)))
                foreach (InfoBoxPosition corner in Enum.GetValues(typeof(InfoBoxPosition)))
                {
                    // 2026-12-25 審查後：名稱在資訊框的對邊才斷窄（同一邊時斷窄的名稱剛好落在資訊框上）
                    bool want = place == NamePlace.Top && corner == InfoBoxPosition.BottomLeft || place == NamePlace.Bottom && corner == InfoBoxPosition.TopLeft;
                    Eq(Rules.RewrapsAroundIcons(true, true, place, true, 12f, corner), want, $"{place}、資訊框 {corner}：{(want ? "重新換行" : "照決定 145")}");
                    Eq(Rules.NameOppositeInfo(place, corner), want, $"{place}、資訊框 {corner}：對邊");
                    Eq(Rules.NameBoxHeightFor(place, corner, 5f) > 0f, want, $"{place}、資訊框 {corner}：充能器算名稱框的高和斷窄同一個判斷");
                }
            // 充能器的兩顆一行：名稱框在資訊框的對邊才算它的高
            foreach (NamePlace place in Enum.GetValues(typeof(NamePlace)))
                foreach (InfoBoxPosition pos in Enum.GetValues(typeof(InfoBoxPosition)))
                {
                    bool want = place == NamePlace.Top && pos == InfoBoxPosition.BottomLeft || place == NamePlace.Bottom && pos == InfoBoxPosition.TopLeft;
                    Eq(Rules.NameBoxHeightFor(place, pos, 7.5f), want ? 7.5f : 0f, $"名稱 {place}、資訊框 {pos}：{(want ? "算名稱框的高" : "不算")}");
                }
            // 兩種對邊的組合排出來的電池一樣（同一個高、同一個判斷）
            var rows = Rules.Rows(Rules.RechargerLines(new[] { 250, 100, 63, 0 }, All), LabelForm.Normal);
            var a = Rules.PairRechargerRows(rows, 4.5f, 6f, 0.4f, Rules.NameBoxHeightFor(NamePlace.Top, InfoBoxPosition.BottomLeft, 7f), 32f, 25f, s => s.Length * 2f);
            var b = Rules.PairRechargerRows(rows, 4.5f, 6f, 0.4f, Rules.NameBoxHeightFor(NamePlace.Bottom, InfoBoxPosition.TopLeft, 7f), 32f, 25f, s => s.Length * 2f);
            var c = Rules.PairRechargerRows(rows, 4.5f, 6f, 0.4f, 0f, 32f, 25f, s => s.Length * 2f);
            Check(Join(a) == Join(b) && Join(a) == "250kJ 100kJ / 63kJ 0kJ" && Join(c) == "250kJ / 100kJ / 63kJ / 0kJ",
                "充能器：上方名稱＋左下的資訊框、下方名稱＋左上的資訊框一樣兩顆一行；沒有名稱框時一顆一行放得下");
        }

        /// <summary>模組的資訊框在左上角：選哪一塊不變，對齊那一塊的左上角；六種形狀 × 四個方向 × 翻轉。</summary>
        static void ModuleTopLeft114()
        {
            var local = new Dictionary<string, string>
            {
                ["l"] = "###/..#", ["t"] = ".#/##/.#", ["c"] = "##/.#", ["s"] = "##/.#/##", ["h"] = "##/##/.#", ["square"] = "##/##",
            };
            int n = 0;
            foreach (var kv in local)
                for (int o = 0; o < 4; o++)
                    foreach (bool flipped in new[] { false, true })
                    {
                        var g = GlobalGrid(kv.Value, o, flipped, out int w, out int h);
                        Check(ModuleRules.LongestRow(g, w, h, out var blk), $"{kv.Key} {o}{(flipped ? " 翻轉" : "")}：選得出來");
                        // 物品外框：左下 (10, 20)、一格 16
                        float minX = 10f, minY = 20f, maxX = minX + 16f * w, maxY = minY + 16f * h;
                        ModuleRules.BlockCorner(minX, minY, maxX, maxY, blk, out float left, out float bottom, out float top, out float bw);
                        ModuleRules.BlockCorner(minX, minY, maxX, maxY, blk, out float left4, out float bottom4, out float bw4);
                        // 選到的那一塊（Draw 標 A）的最上面一列、最左一欄，獨立算一次
                        var drawn = Draw(g, w, h, blk, true).Split('/');
                        int firstRow = Array.FindIndex(drawn, r => r.Contains('A'));
                        int firstCol = drawn.Where(r => r.Contains('A')).Min(r => r.IndexOf('A'));
                        string what = $"{kv.Key} 方向 {o}{(flipped ? " 翻轉" : "")}";
                        Check(Near(top, maxY - 16f * firstRow) && Near(left, minX + 16f * firstCol), $"{what}：左上角是選到那一塊的左上角");
                        Check(Near(top - bottom, 16f * blk.Rows), $"{what}：上緣減下緣＝那一塊的高");
                        Check(Near(left, left4) && Near(bottom, bottom4) && Near(bw, bw4), $"{what}：四個 out 的多載和原本的左下角、寬一樣");
                        n++;
                    }
            Eq(n, 48, "6 種形狀 × 四個方向 × 翻轉");
            // 一般物品（非模組）：左上角就是物品外框的左上角（LabelRenderer.InfoCorner 的原始碼在 PositionSource114 查）
        }

        /// <summary>
        /// 左上角、下方名稱的像素對齊：對齊的是框的左下角（TextRules.Corner），框高本來是整數像素；
        /// 左上角時換算成左下角取整數再換回來，上緣也落在整數像素、離原本的位置不到半像素。1080p、1440p、768p、4K 與其他倍率。
        /// </summary>
        static void PixelTopLeft114()
        {
            var rnd = new Random(769);
            int bad = 0, count = 0;
            foreach (float scale in TextScales)
                for (int n = 0; n < 2000; n++)
                {
                    float origin = (float)(rnd.NextDouble() * 1000.0);
                    float iy = (float)(rnd.NextDouble() * 400.0 - 200.0);
                    float ih = TextRules.Snap((float)(rnd.NextDouble() * 40.0 + 3.0), scale);
                    // LabelRenderer.Place 的左上角：ib = Corner(iy − ih)，pivot 放在 ib + ih
                    float ib = TextRules.Corner(iy - ih, origin, scale);
                    float topY = ib + ih;
                    double bPx = origin + (double)ib * scale, tPx = origin + (double)topY * scale;
                    if (Math.Abs(bPx - Math.Round(bPx)) > 0.002 || Math.Abs(tPx - Math.Round(tPx)) > 0.002) bad++;
                    if (Math.Abs((topY - iy) * scale) > 0.5 + 0.002) bad++;
                    // 下方名稱：pivot 在下緣（below 0），下緣直接取整數
                    float y = TextRules.Corner(iy, origin, scale);
                    double yPx = origin + (double)y * scale;
                    if (Math.Abs(yPx - Math.Round(yPx)) > 0.002) bad++;
                    count++;
                }
            Eq(bad, 0, $"左上角的框、下方的名稱：框的上下緣都在整數像素、離原本的位置不到半像素（{count} 組）");
            Check(Px(TextRules.Snap(10.35f / 2f, S1080), S1080, 10), "框高是整數像素（1080p 中字一行 10 像素）");
        }

        /// <summary>
        /// 名稱在下方時閃右下角的圖示：把上方的幾何上下鏡射，結果一定對稱（同一個方式、同一個 x、離邊緣的距離一樣）；
        /// 放不下時移到圖示上面；被移動過又和資訊框疊到時資訊框在上。
        /// </summary>
        static void DodgeMirror114()
        {
            var rnd = new Random(770);
            int bad = 0;
            for (int n = 0; n < 20000; n++)
            {
                float minX = (float)(rnd.NextDouble() * 200 - 100), minY = (float)(rnd.NextDouble() * 200 - 100);
                float w = 16f * rnd.Next(1, 6), h = 16f * rnd.Next(1, 6);
                float name = (float)(rnd.NextDouble() * 80), icon = rnd.Next(3) == 0 ? 0f : IconArt.FrameWidth(rnd.Next(2) == 0);
                bool narrowed = rnd.Next(4) == 0;
                var dt = Rules.DodgeIcons(minX, minX + w, minY + h, name, icon, out float xt, out float yt, narrowed);
                var db = Rules.DodgeIcons(minX, minX + w, minY, name, icon, out float xb, out float yb, narrowed, true);
                if (dt != db || !Near(xt, xb) || !Near(minY + h - yt, yb - minY)) bad++;
                // 沒給方向＝上方，和以前一樣
                var d0 = Rules.DodgeIcons(minX, minX + w, minY + h, name, icon, out float x0, out float y0, narrowed, false);
                if (d0 != dt || !Near(x0, xt) || !Near(y0, yt)) bad++;
            }
            Eq(bad, 0, "亂數 2 萬組：下方和上方上下鏡射，結果對稱；方向給 false 和沒給一樣");
            // 幾何（三格寬 48、兩個圖示 22.5）：沒疊到、放得下置中、放不下移到圖示上面
            float frame = IconArt.FrameWidth(true);
            Eq(Rules.DodgeIcons(0f, 48f, 0f, 20f, IconArt.FrameWidth(false), out float x, out float y, false, true), NameDodge.None, "下方、短名稱、一個圖示：沒疊到");
            Check(Near(x, 24f) && Near(y, 0f), "下方、沒疊到：照常置中、下緣貼物品下緣");
            Eq(Rules.DodgeIcons(0f, 48f, 0f, 24f, frame, out x, out y, false, true), NameDodge.Left, "下方、疊到但左邊那段放得下：在左邊那段置中");
            float iconLeft = 48f - IconArt.Margin - frame;
            Check(Near(x, iconLeft * 0.5f) && Near(y, 0f), "下方、Left：在物品左緣到圖示框左緣之間置中，下緣照舊");
            Eq(Rules.DodgeIcons(0f, 48f, 0f, 40f, frame, out x, out y, false, true), NameDodge.Below, "下方、放不下：移開");
            Check(Near(x, 24f) && Near(y, IconArt.Margin + IconArt.FrameHeight + IconArt.Margin), "下方、放不下：移到圖示上面（下緣＝圖示框上緣再往上 Margin），水平照常置中");
            Eq(Rules.DodgeIcons(0f, 48f, 0f, 40f, 0f, out x, out y, false, true), NameDodge.None, "下方、沒有圖示：不動");
            // 被移動過又和資訊框疊到時資訊框在上（鏡射）：下方的名稱移到圖示上面，疊到左下的資訊框
            float nb = IconArt.Margin + IconArt.FrameHeight + IconArt.Margin;
            Check(Rules.InfoAboveName(Rules.NameMoved(NameDodge.Below, false), 4f, 44f, nb, nb + 7f, 0f, 30f, 0f, 20f), "下方移到圖示上面、疊到左下的資訊框：資訊框在上");
            Check(!Rules.InfoAboveName(Rules.NameMoved(NameDodge.None, false), 4f, 44f, 0f, 7f, 0f, 30f, 0f, 20f), "下方照常置中、疊到資訊框：名稱在上");
            // 一上一下互不影響：名稱在下方、圖示在右上 → 沒有要閃的寬
            Eq(Rules.NameIconsWidth(new ItemStatus(StatusIcon.Warning, true), new IconSettings { Position = StatusIconPosition.TopRight }, NamePlace.Bottom), 0f, "下方名稱、右上圖示：互不影響");
            // 換行的判斷只看水平，上下兩個方向一樣
            Eq(Rules.KeepsNameLines(false, true, 48f, 40f, frame), false, "放不下、要重新換行（上下一樣，只看水平）");
        }

        /// <summary>預設值（資訊框左下、名稱上方）時每個結果和 1.13.1 一樣。</summary>
        static void PositionDefaults114()
        {
            Eq(Rules.InfoCornerOf(ShowState.Full, IdleNamePosition.Top, InfoBoxPosition.BottomLeft), InfoBoxPosition.BottomLeft, "預設：資訊框左下角");
            Eq(Rules.NamePlaceOf(ShowState.Full, IdleNamePosition.Top, NamePosition.Top), NamePlace.Top, "預設：名稱上方");
            var shown = new ItemStatus(StatusIcon.Warning, true);
            var top = new IconSettings();
            foreach (NamePlace place in new[] { NamePlace.Top, NamePlace.Center, NamePlace.InfoBox })
            {
                // 1.13.1 傳的是 TopIconsWidth，Top 以外用不到；新的寫法 Top 一樣、其他是 0（不影響）
                Eq(Rules.NameIconsWidth(shown, top, place) == Rules.TopIconsWidth(shown, top), place == NamePlace.Top, $"{place}：Top 和 1.13.1 一樣，其他用不到");
                Eq(Rules.RewrapsAroundIcons(true, true, place, true, 12f), place == NamePlace.Top, $"{place}：重新換行和 1.13.1 一樣");
            }
            Eq(Rules.NameBoxHeightFor(NamePlace.Top, InfoBoxPosition.BottomLeft, 9f), 9f, "預設：上緣名稱框的高照舊算進充能器");
            Eq(Rules.NameBoxHeightFor(NamePlace.Center, InfoBoxPosition.BottomLeft, 9f), 0f, "Center：照舊 0");
        }

        /// <summary>9 種語言：資訊框位置的名稱與說明、下方、名稱位置說明多的行、下拉的字。</summary>
        static void PositionWords114()
        {
            var csvs = AllCsvs();
            var finals = new (string key, string en, string zh, string hant)[]
            {
                ("cfg_info_box_position", "Info box position", "信息框位置", "資訊框位置"),
                ("cfg_info_box_position_tip", "Which corner of the item the info box goes in. If it overlaps names or icons, adjust their positions in their own settings.",
                    "信息框贴在物品的哪个角。如果和名称、图标叠到，可以到相关设置调整。", "資訊框貼在物品的哪個角。若和名稱、圖示疊到，可以到相關設定調整。"),
                ("opt_bottom", "Bottom", "下方", "下方"),
                ("cfg_name_position_tip", "Where names are shown while the key shows the info.\nTop = centered at the top of the item\nBottom = centered at the bottom of the item\nInfo box = first line of the info box",
                    "按键显示信息时，名称显示的位置。\n上方＝物品上方置中\n下方＝物品下方置中\n信息框＝显示在信息框的第一行",
                    "按鍵顯示資訊時，名稱顯示的位置。\n上方＝物品上方置中\n下方＝物品下方置中\n資訊框＝顯示在資訊框的第一行"),
                ("cfg_idle_name_position_tip",
                    "Where names are shown when only names are on screen, without the key. Needs Always show names on.\nTop = centered at the top of the item\nCenter = middle of the item\nBottom = centered at the bottom of the item\nTop left = top-left corner of the item\nBottom left = bottom-left corner of the item",
                    "没按键、只显示名称时，名称显示的位置。要先打开“总是显示名称”才有作用。\n上方＝物品上方置中\n置中＝物品正中央\n下方＝物品下方置中\n左上角＝物品左上角\n左下角＝物品左下角",
                    "沒按鍵、只顯示名稱時，名稱顯示的位置。要先打開「總是顯示名稱」才有作用。\n上方＝物品上方置中\n置中＝物品正中央\n下方＝物品下方置中\n左上角＝物品左上角\n左下角＝物品左下角"),
            };
            foreach (var (key, en, zh, hant) in finals)
            {
                Eq(csvs["en"][key], en, $"en {key} 的定稿");
                Eq(csvs["zh"][key], zh, $"zh {key} 的定稿");
                Eq(csvs["zh-Hant"][key], hant, $"zh-Hant {key} 的定稿");
                CheckTranslated(csvs, key, en);
            }
            try
            {
                foreach (var l in AllLangs)
                {
                    LangStrings.For(l);
                    var c = csvs[l];
                    Eq(SettingDefs.InfoBoxPosition.Label(), c["cfg_info_box_position"], $"{l} 資訊框位置的名稱");
                    Eq(string.Join("｜", SettingDefs.InfoBoxPosition.ChoiceLabels.Select(f => f())), c["opt_bottom_left"] + "｜" + c["opt_top_left"], $"{l} 資訊框位置的下拉：左下角、左上角（現成的字）");
                    Eq(string.Join("｜", SettingDefs.NamePosition.ChoiceLabels.Select(f => f())), string.Join("｜", c["opt_top"], c["opt_bottom"], c["opt_info_box"]), $"{l} 名稱位置（顯示時）的下拉");
                    Eq(string.Join("｜", SettingDefs.IdleNamePosition.ChoiceLabels.Select(f => f())),
                        string.Join("｜", c["opt_top"], c["opt_center"], c["opt_bottom"], c["opt_top_left"], c["opt_bottom_left"]), $"{l} 名稱位置（未顯示時）的下拉");
                    Check(!c["cfg_info_box_position_tip"].Contains('\n') && !c["cfg_info_box_position_tip"].Contains('{'), $"{l} 資訊框位置的說明：一句、沒有佔位符");
                    Check(c["opt_bottom"] != c["opt_top"] && c["opt_bottom"] != c["opt_bottom_left"], $"{l} 下方和上方、左下角分得出來");
                }
            }
            finally
            {
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>碰 Unity 那一半的原始碼：pivot、角的換算、閃圖示的方向、充能器的高、Runner、Settings。</summary>
        static void PositionSource114()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Code(string raw) => Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", "");
            string Src(string name) => Code(File.ReadAllText(Path.Combine(root, "mod", "src", name)));
            string renderer = Src("LabelRenderer.cs"), runner = Src("Runner.cs"), settings = Src("Settings.cs");
            Check(renderer.Contains("InfoBoxPosition infoCorner = InfoBoxPosition.BottomLeft)"), "LabelStyle 沒給角時是左下角（1.13.x 的呼叫照舊）");
            Check(renderer.Contains("NamePlace.Bottom => new Vector2(0.5f, 0f),") && renderer.Contains("static Vector2 InfoPivot(bool top) => top ? new Vector2(0f, 1f) : Vector2.zero;"),
                "pivot：下方名稱 (0.5,0)、左上的資訊框 (0,1)");
            string put = Body(renderer, "internal static bool Put(GameItemElement item, List<Line> lines, LabelStyle style, float iconWidth)");
            Check(put.Contains("label.InfoTop = style.InfoCorner == InfoBoxPosition.TopLeft;") && put.Contains("SetPivot(label.Info, InfoPivot(label.InfoTop));")
                && put.Contains("label.Info ??= NewBox(layer, InfoPivot(label.InfoTop));"), "Put：每一輪照角設資訊框的 pivot（沒變不設）");
            Check(Body(renderer, "static void SetPivot(Box box, Vector2 p)").Contains("if (box.Rt.pivot != p) box.Rt.pivot = p;"), "SetPivot：沒變不設（改 pivot 會讓畫布重排）");
            string corner = Body(renderer, "static void InfoCorner(Label label, float minX, float minY, float maxX, float maxY, out float x, out float y)");
            Check(corner.Contains("y = label.InfoTop ? maxY : minY;"), "一般物品：左上角是物品外框的左上角");
            string place = Body(renderer, "static void Place(Layer layer, Label label)");
            Check(place.Contains("bool bottom = label.Place == NamePlace.Bottom;") && place.Contains("if (label.InfoTop)") && place.Contains("ih = label.Info.Rt.sizeDelta.y;"),
                "Place：下方名稱、左上的資訊框（左上角時才多讀框高）");
            Check(!place.Contains("=>") && Regex.Replace(place, @"new Vector3\(", "").IndexOf("new ", StringComparison.Ordinal) < 0, "Place：照舊不配置");
            Check(runner.Contains("Rules.NameIconsWidth(shown, icons, style.Place)") && runner.Contains("Rules.NameIconsWidth(status, icons, style.Place)")
                && !runner.Contains("TopIconsWidth"), "Runner：兩條路都照名稱位置給要閃的圖示寬");
            Check(settings.Contains("internal static InfoBoxPosition InfoBoxPosition => (InfoBoxPosition)Get(SettingDefs.InfoBoxPosition);"), "Settings：資訊框位置每輪讀");
        }
        // ── 第 4 段：水的等級、模組的字、模組效果不切字──

        /// <summary>第 4 段的測試（Part114 叫）。</summary>
        static void Part114GradeAndModules()
        {
            WaterGradeRules114();
            WaterGradeLines114();
            WaterGradeSettings114();
            WaterGradeTips114();
            WaterGradeWords114();
            ModuleAbbrLines114();
            ModuleTextSettings114();
            ModuleTextWords114();
            ModuleAbbrWidths114();
            KeepWords114();
            GradeModuleSource114();
        }

        static WaterInfo WaterOf(int purity, string id = "water", int ul = 250000, int cap = 250000, string name = null) =>
            new WaterInfo { VolumeUl = ul, CapacityUl = cap, ExactVolume = true, Purity = purity, MainId = id, MainName = name };

        /// <summary>等級的門檻（照遊戲 WATER_PURITIES，≥ 就算）。</summary>
        static void WaterGradeRules114()
        {
            Eq(string.Join(",", Rules.WaterPurities), "9990,9900,9800,9600,9000,3500", "門檻照遊戲 WaterFeatureHelper.WATER_PURITIES");
            foreach (var (purity, want) in new[] { (10000, 0), (9990, 0), (9989, 1), (9900, 1), (9899, 2), (9800, 2), (9799, 3), (9600, 3), (9599, 4), (9000, 4), (8999, 5), (3500, 5), (3499, -1), (0, -1), (-5, -1) })
                Eq(Rules.WaterGradeIndex(purity), want, $"萬分比 {purity} → 第 {want} 級");
            // 遊戲的 WaterFeatureHelper.cs（反編譯讀得到時）：門檻和 WATER_PURITIES 一樣
            string decompiled = Path.GetFullPath(Path.Combine(SourceDir(), "..", "..", "..", "..", "build", "decompiled-1.0", "Assembly-CSharp", "WaterFeatureHelper.cs"));
            if (File.Exists(decompiled))
            {
                var m = Regex.Match(File.ReadAllText(decompiled), @"WATER_PURITIES\s*=\s*new int\[\d+\]\s*\{([^}]*)\}");
                Check(m.Success, "反編譯的 WaterFeatureHelper.cs 找得到 WATER_PURITIES");
                if (m.Success)
                    Eq(string.Join(",", m.Groups[1].Value.Split(',').Select(x => x.Trim())), string.Join(",", Rules.WaterPurities), "門檻和遊戲的 WATER_PURITIES 一樣（反編譯）");
            }
            else Console.WriteLine("（沒有反編譯的 WaterFeatureHelper.cs：等級的門檻不和遊戲核對）");
            // 和寫出來的純度一致：99.9% 一定是純水，99.8% 是優質水
            Check(Rules.PurityText(9990, PurityFormat.OneDecimal) == "99.9%" && Rules.WaterGradeIndex(9990) == 0
                && Rules.PurityText(9989, PurityFormat.OneDecimal) == "99.8%" && Rules.WaterGradeIndex(9989) == 1, "等級和純度那行同一個萬分比，不會矛盾");
        }

        /// <summary>資訊框：只換水的名稱；看得到的條件、位置、只有名稱、拆兩行、機器裡的液體都照液體名稱。</summary>
        static void WaterGradeLines114()
        {
            var d = new Display();
            Check(d.WaterGrade, "Display 預設開");
            Eq(Join(Rules.WaterLines(EnL, WaterOf(9720), d)), "Ghost 97.2% / 250ml", "英文：幽靈水 Ghost 97.2%");
            Eq(Join(Rules.WaterLines(HantL, WaterOf(9720), d)), "幽靈水 97.2% / 250ml", "繁中：幽靈水");
            Eq(Join(Rules.WaterLines(HansL, WaterOf(9720), d)), "幽灵水 97.2% / 250ml", "簡中：幽灵水");
            foreach (var (purity, en, hant) in new[] { (9995, "Pure", "純水"), (9950, "HQ", "優質水"), (9852, "BaseW", "基礎水"), (9720, "Ghost", "幽靈水"), (9100, "Rust", "鐵鏽水"), (5000, "Gutter", "溝渠水") })
            {
                Check(Join(Rules.WaterLines(EnL, WaterOf(purity), d)).StartsWith(en + " ", StringComparison.Ordinal), $"英文 {purity}：{en}");
                Check(Join(Rules.WaterLines(HantL, WaterOf(purity), d)).StartsWith(hant + " ", StringComparison.Ordinal), $"繁中 {purity}：{hant}");
            }
            Eq(Join(Rules.WaterLines(EnL, WaterOf(3499), d)), "Water 34.9% / 250ml", "35% 以下：照舊寫水");
            Eq(Join(Rules.WaterLines(EnL, WaterOf(9720), new Display { WaterGrade = false })), "Water 97.2% / 250ml", "關掉：照舊寫水（1.13.x 的樣子）");
            Eq(Join(Rules.WaterLines(EnL, WaterOf(9720, "alcohol"), d)), "Alc. 97.2% / 250ml", "其他液體：照舊寫自己的名稱");
            Eq(Join(Rules.WaterLines(EnL, WaterOf(9720, "modded_x", name: "Acetone"), d)), "Acetone 97.2% / 250ml", "認不得的液體：照舊");
            Eq(Join(Rules.WaterLines(EnL, WaterOf(9720), new Display { LiquidName = LiquidNameMode.AfterPurity })), "97.2% Ghost / 250ml", "純度後");
            Eq(Join(Rules.WaterLines(EnL, WaterOf(9720), new Display { WaterPurity = PurityFormat.Off })), "Ghost / 250ml", "純度關著：等級單獨一行");
            Eq(Join(Rules.WaterLines(EnL, WaterOf(9720), new Display { LiquidName = LiquidNameMode.Off })), "97.2% / 250ml", "液體名稱不顯示：等級也不寫");
            var hidden = WaterOf(9720);
            hidden.PurityHidden = true;
            Eq(Join(Rules.WaterLines(EnL, hidden, d)), "250ml", "要求有水質掃描器又沒有：名稱、等級都不寫");
            Eq(Join(Rules.WaterLines(EnL, WaterOf(0, ul: 0), d)), "0ml", "空的：不寫");
            // 水罐（有濾材）、有熱度的瓶子：行序和寫「水」時一樣，只有名稱的字不同
            var filter = new FilterInfo();
            filter.Add(400, 400);
            var noGrade = new Display { WaterGrade = false };
            Eq(Join(Rules.WaterLines(HantL, WaterOf(9720), d, filter)), "濾材 400 / 幽靈水 97.2% / 250ml", "水罐：濾材、等級與純度、液量");
            Eq(Join(Rules.WaterLines(HantL, WaterOf(9720), noGrade, filter)), "濾材 400 / 水 97.2% / 250ml", "水罐：關掉時同一個行序、寫水");
            var heat = new ItemExtras { Stolen = true, Heat = 45 };
            Eq(Join(Rules.WithExtras(Rules.WaterLines(HantL, WaterOf(9720), d), HantL, heat, d)), "熱度 45% / 幽靈水 97.2% / 250ml", "有熱度的瓶子：熱度在最上面、等級那行照舊");
            Eq(Join(Rules.WithExtras(Rules.WaterLines(HantL, WaterOf(9720), noGrade), HantL, heat, noGrade)), "熱度 45% / 水 97.2% / 250ml", "有熱度的瓶子：關掉時同一個行序");
            // 機器裡的液體（同一個 AddWater）
            var m = RunningMachine();
            m.Water = WaterOf(9950, cap: 4000000, ul: 4000000);
            Eq(Join(Rules.MachineLines(HantL, m, d)), "優質水 99.5% / 4000ml / 剩3天 / 87kJ", "機器裡的液體：優質水");
            // 一格寬：名稱與純度拆兩行，名稱那段不換行（短名表的字）
            var lines = Rules.WaterLines(HantL, WaterOf(9720), d);
            var split = Rules.SplitLiquidNames(lines, 14.65f, (x, r) => x.Length * 4.5f);
            Eq(Join(split), "幽靈水 / 97.2% / 250ml", "一格寬：幽靈水、97.2%、250ml 三行（行數和寫「水」時一樣）");
            Check(!split[0].Wraps, "等級那段不換行（短名）");
            Check(Rules.WaterLines(EnL, WaterOf(9720), d)[0].Kind == Rules.WaterLines(EnL, WaterOf(9720), new Display { WaterGrade = false })[0].Kind, "行的種類和寫「水」時一樣");
        }

        /// <summary>設定：開關、預設開、位置、變灰、存讀。</summary>
        static void WaterGradeSettings114()
        {
            var d = SettingDefs.ShowWaterGrade;
            Check(d.IsToggle && d.Key == "ShowWaterGrade" && d.Page == SettingPage.Water && d.Default == 1, "顯示水的等級：開關、液體頁、預設開");
            Eq(d.Index, SettingDefs.ShowLiquidName.Index + 1, "在「顯示液體名稱」正下面");
            var problems = new List<string>();
            Check(SettingValues.Parse(new Dictionary<string, string>(), problems).On(d) && problems.Count == 0, "沒有這個 key（1.13.x 以前）：預設開、不記 log");
            Check(!SettingValues.Parse(new Dictionary<string, string> { ["ShowWaterGrade"] = "false" }, problems).On(d) && problems.Count == 0, "讀 false");
            foreach (LiquidNameMode mode in Enum.GetValues(typeof(LiquidNameMode)))
            {
                var v = new SettingValues();
                v.Set(SettingDefs.ShowLiquidName, (int)mode);
                Eq(SettingDeps.IsEnabled(d, v.Get), mode != LiquidNameMode.Off, $"顯示液體名稱＝{mode}：{(mode != LiquidNameMode.Off ? "能用" : "變灰")}");
            }
            Check(!SettingDefs.AffectsSnapshot(d) && SettingDefs.TipReadsSettings(d), "不丟快照；說明跟著別的設定");
            Check(!Display.AllOff().WaterGrade, "全關的一份：關");
        }

        /// <summary>說明：{0} 照資訊框的組法、跟著顯示純度與顯示液體名稱；液體名稱的例子也跟著這個開關。</summary>
        static void WaterGradeTips114()
        {
            var keepPurity = Tips.PurityNow;
            try
            {
                Tips.PurityNow = () => PurityFormat.OneDecimal;
                Tips.LiquidNameNow = () => LiquidNameMode.BeforePurity;
                Tips.WaterGradeNow = () => true;
                LangStrings.For(Lang.En);
                Eq(Tips.WaterGrade(LangStrings.For(Lang.En)),
                    "When the main component is water, show its grade instead of \"Water\", for example Ghost 97.2%. Other liquids keep their names.\nPure = Pure Water\nHQ = High-Quality Water\nBaseW = Basewater\nGhost = Ghostwater\nRust = Rustwater\nGutter = Gutterflow",
                    "en 顯示水的等級");
                Eq(Tips.WaterGrade(LangStrings.For(Lang.ZhHant)), "主要成分是水時，把「水」換成水的等級，例如 幽靈水 97.2%。其他液體照樣寫名稱。", "zh-Hant 顯示水的等級");
                Eq(Tips.WaterGrade(LangStrings.For(Lang.ZhHans)), "主要成分是水时，把“水”换成水的等级，例如 幽灵水 97.2%。其他液体照样写名称。", "zh 顯示水的等級");
                Tips.PurityNow = () => PurityFormat.TwoDecimals;
                Tips.LiquidNameNow = () => LiquidNameMode.AfterPurity;
                Check(Tips.WaterGrade(LangStrings.For(Lang.En)).Contains("for example 97.20% Ghost."), "例子跟著顯示純度（兩位）與顯示液體名稱（純度後）");
                Tips.LiquidNameNow = () => LiquidNameMode.Off;
                Tips.PurityNow = () => PurityFormat.Off;
                Check(Tips.WaterGrade(LangStrings.For(Lang.En)).Contains("for example Ghost 97.2%."), "名稱、純度不顯示時照純度前、小數一位");
                // 液體名稱的例子跟著這個開關（9852 是基礎水）
                Tips.PurityNow = () => PurityFormat.OneDecimal;
                Check(Tips.LiquidName(LangStrings.For(Lang.En)).Contains("BaseW 98.5%") && Tips.LiquidName(LangStrings.For(Lang.En)).Contains("98.5% BaseW"), "液體名稱的例子：開著時寫等級");
                Tips.WaterGradeNow = () => false;
                Check(Tips.LiquidName(LangStrings.For(Lang.En)).Contains("Water 98.5%"), "液體名稱的例子：關著時寫水");
                foreach (var l in AllLangs)
                {
                    Tips.WaterGradeNow = () => true;
                    var s = LangStrings.For(l);
                    string tip = Tips.WaterGrade(s);
                    Check(!tip.Contains('{') && tip.Contains(s.WaterGrades[3] + " 97.2%"), $"{l} 說明填完、例子是那個語言的幽靈水");
                }
            }
            finally
            {
                Tips.PurityNow = keepPurity;
                Tips.LiquidNameNow = null;
                Tips.WaterGradeNow = null;
                LangStrings.For(Lang.En);
            }
        }

        static readonly string[] GradeKeys114 = { "pure_water", "high_quality_water", "basewater", "ghostwater", "rustwater", "gutterflow" };

        /// <summary>9 種語言的等級短名：英、中照定稿；放得下一格寬（中字級，遊戲字型）；不和同語言的液體短名撞；說明的對照和短名一致。</summary>
        static void WaterGradeWords114()
        {
            var csvs = AllCsvs();
            var want = new Dictionary<string, string>
            {
                ["en"] = "Pure,HQ,BaseW,Ghost,Rust,Gutter", ["zh"] = "纯水,优质水,基础水,幽灵水,铁锈水,沟渠水", ["zh-Hant"] = "純水,優質水,基礎水,幽靈水,鐵鏽水,溝渠水",
                ["de"] = "Prem.,QualW,Basis,Geist,Dreck,Kloake", ["fr"] = "Pure,Raffin.,EauB.,Spect.,Rouille,Égout", ["es"] = "Pura,Clara,A.base,Espect,Herru.,A.rrón",
                ["ja"] = "純水,高品質,ベース,幽霊,錆水,ガター", ["pl"] = "Czysta,Wys.j.,Podst.,Widm.,Rdza,Kanal.", ["ru"] = "ЧистВ.,КачВ.,Станд.,Призр,Техн.,Сточн.",
            };
            foreach (var (key, en, zh, hant) in new[]
            {
                ("cfg_water_grade", "Show water grade", "显示水的等级", "顯示水的等級"),
                ("cfg_water_grade_tip", "When the main component is water, show its grade instead of \"Water\", for example {0}. Other liquids keep their names.\nPure = Pure Water\nHQ = High-Quality Water\nBaseW = Basewater\nGhost = Ghostwater\nRust = Rustwater\nGutter = Gutterflow",
                    "主要成分是水时，把“水”换成水的等级，例如 {0}。其他液体照样写名称。", "主要成分是水時，把「水」換成水的等級，例如 {0}。其他液體照樣寫名稱。"),
            })
            {
                Eq(csvs["en"][key], en, $"en {key} 的定稿");
                Eq(csvs["zh"][key], zh, $"zh {key} 的定稿");
                Eq(csvs["zh-Hant"][key], hant, $"zh-Hant {key} 的定稿");
            }
            foreach (var l in AllLangs)
            {
                var c = csvs[l];
                var grades = GradeKeys114.Select(k => c.TryGetValue("info_liquid_grade_" + k, out var g) ? g : null).ToList();
                Eq(string.Join(",", grades), want[l], $"{l} 等級的短名");
                Eq(grades.Distinct().Count(), 6, $"{l} 六個等級不一樣");
                var liquids = Rules.LiquidIds.Select(id => c["info_liquid_" + id]).ToList();
                foreach (var g in grades)
                    Check(!liquids.Contains(g), $"{l} 等級「{g}」不和液體的短名撞（例如鹼的 Base）");
                Check(c["cfg_water_grade"] != c["cfg_liquid_name"] && !c["cfg_water_grade"].Contains('\n'), $"{l} 名稱一行");
                var rows = c["cfg_water_grade_tip"].Split('\n');
                Check(rows[0].Contains("{0}") && !string.Join("\n", rows.Skip(1)).Contains('{'), $"{l} 說明的 {{0}} 在第一句");
                if (l.StartsWith("zh", StringComparison.Ordinal)) { Eq(rows.Length, 1, $"{l} 中文是全名，不寫對照"); continue; }
                // 對照：一個等級一行「短名＝全名」，順序照等級；和全名一樣的不寫（日文的純水）
                string sep = l == "ja" ? "＝" : " = ";
                var mapped = rows.Skip(1).Select(r => r.Substring(0, Math.Max(0, r.IndexOf(sep, StringComparison.Ordinal)))).ToList();
                Check(rows.Skip(1).All(r => r.Contains(sep)), $"{l} 對照每行都是「短名{sep}全名」");
                Check(mapped.SequenceEqual(grades.Where(g => mapped.Contains(g))) && mapped.Count >= 5 && mapped.All(g => grades.Contains(g)), $"{l} 對照的短名和 csv 的等級一致、照順序");
            }
            // 字寬（一格寬 16 − 兩邊內距＝14.65，中字級）：照遊戲字型量
            var tabs = WidthTables();
            if (tabs.western == null) return;
            float size = Rules.FontSize(TextSize.Medium), available = 16f - 2f * size * Rules.PaddingRatio;
            foreach (var l in AllLangs)
                foreach (var k in GradeKeys114)
                {
                    string text = csvs[l]["info_liquid_grade_" + k];
                    double w = TextWidth(tabs, l, text, size, out string missing);
                    Check(missing.Length == 0, $"{l} 等級「{text}」的字都在字寬表裡{(missing.Length > 0 ? "：缺 " + missing + "（重跑 tools/chip_widths.py --write）" : "")}");
                    Check(w <= available + 0.0001, $"{l} 等級「{text}」寬 {w:0.00}，上限 {available:0.00}（一格寬、中字級）");
                }
        }

        /// <summary>chip_font_widths.json 的兩張字寬表（字級 1；tools/chip_widths.py 產生，公開 repo 沒有）。</summary>
        static (Dictionary<string, double> western, Dictionary<string, double> japanese) WidthTables()
        {
            string path = Path.Combine(SourceDir(), "chip_font_widths.json");
            if (!File.Exists(path)) { Console.WriteLine("（沒有 chip_font_widths.json：等級與模組縮寫的字寬不量）"); return (null, null); }
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
            Dictionary<string, double> Tab(string name) => doc.RootElement.GetProperty(name).EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetDouble());
            return (Tab("western"), Tab("japanese"));
        }

        /// <summary>一行字的寬：西文照西文表（缺的字回在 missing），中日文照日文表（表裡沒有的照全形 1.0；中文用日文字型估，同 ChipWidthsTest）。</summary>
        static double TextWidth((Dictionary<string, double> western, Dictionary<string, double> japanese) tabs, string lang, string text, float size, out string missing)
        {
            bool cjk = lang == "ja" || lang.StartsWith("zh", StringComparison.Ordinal);
            var tab = cjk ? tabs.japanese : tabs.western;
            missing = cjk ? "" : string.Concat(text.Where(ch => !tab.ContainsKey(ch.ToString())).Distinct());
            return text.Sum(ch => tab.TryGetValue(ch.ToString(), out var v) ? v : 1.0) * size;
        }

        static readonly string Blue = FishRules.Hex(LineColor.NameBlue), WhiteHex = FishRules.Hex(LineColor.White), OrangeHex = FishRules.Hex(LineColor.Orange);

        /// <summary>縮寫的行：0／1／2 個效果、顏色、負的加成、+0%、節點、沒勾的效果、只有效果；一般和 1.13.1 一樣。</summary>
        static void ModuleAbbrLines114()
        {
            var abbr = new Display { ModuleText = ModuleTextMode.Abbreviated };
            Line? E(string id, bool a = true) => ModuleRules.EffectLine(EnL, id, null, a);
            const string SM = "MODULE_EFFECT_SIDE_MOUNT", DE = "MODULE_EFFECT_DEGRADING", TM = "MODULE_EFFECT_TOP_MOUNT", LA = "MODULE_EFFECT_LEARNING_ALGORITHM";
            string Show(List<Line> ls) => ls == null ? "null" : string.Join(" / ", ls.Select(l => $"{l.Text}［{l.Color}、{l.Kind}{(l.RichText ? "、rich" : "")}］"));
            // 效果的字與顏色
            Check(E(SM).Value.Text == "SM" && E(SM).Value.Color == LineColor.NameBlue && E(SM).Value.Kind == LineKind.ModuleEffect && !E(SM).Value.Wraps, "縮寫的效果：SM、淡藍、ModuleEffect、不換行");
            Check(E(DE).Value.Text == "De" && E(DE).Value.Color == LineColor.Orange, "退化：De、橘");
            Check(E("MODULE_EFFECT_INFERIOR").Value.Color == LineColor.Orange && E("MODULE_EFFECT_OVERVOLTED").Value.Color == LineColor.Orange, "劣質、過載照舊橘");
            Check(ModuleRules.EffectLine(EnL, "MODDED", "Shiny", true).Value.Text == "Shiny" && ModuleRules.EffectLine(EnL, "MODDED", "Shiny", true).Value.Color == LineColor.NameBlue, "認不得的效果：遊戲的名稱、淡藍");
            Check(!ModuleRules.EffectLine(EnL, "", "x", true).HasValue, "沒有效果：null");
            // 0 個效果
            Eq(Show(ModuleRules.Lines(EnL, abbr, 16, 0, 0)), "Pe +16%［White、ModuleBonus］", "沒有效果：一行 Pe +16%");
            var pe = ModuleRules.Lines(EnL, abbr, 16, 0, 0)[0];
            Check(pe.Prefix == "Pe" && pe.Value == "+16%", "Pe +16% 照舊有前綴（放不下拆）");
            Eq(Show(ModuleRules.Lines(EnL, abbr, -5, -9, -20)), "Pe -5%［Orange、ModuleBonus］", "負的加成：橘");
            Eq(Show(ModuleRules.Lines(EnL, abbr, 0, 0, 25)), "Qu +25%［White、ModuleBonus］", "品質：Qu");
            Eq(Show(ModuleRules.Lines(EnL, abbr, 0, 12, 0)), "Ef +12%［White、ModuleBonus］", "效率：Ef");
            Eq(Show(ModuleRules.NodeLines(EnL, abbr, 16, 0, 0)), "Pe +16%［White、ModuleBonus］", "節點：一樣");
            // 1 個效果
            Eq(Show(ModuleRules.Lines(EnL, abbr, 90, 0, 0, E(SM))),
                $"<color=#{Blue}>SM</color> <color=#{WhiteHex}>Pe</color>［White、ModuleEffect、rich］ / +90%［White、ModuleBonus］", "一個效果：SM Pe／+90%，效果淡藍、加成的名稱和數字同色");
            Eq(Show(ModuleRules.Lines(EnL, abbr, -7, 0, 0, E(DE))),
                $"<color=#{OrangeHex}>De</color> <color=#{OrangeHex}>Pe</color>［White、ModuleEffect、rich］ / -7%［Orange、ModuleBonus］", "一個壞效果＋負的加成：都橘");
            Eq(Show(ModuleRules.Lines(EnL, abbr, 0, 0, 0, E(LA), null, new ModuleGrowth(30, 0, 0))),
                $"<color=#{Blue}>Le</color> <color=#{WhiteHex}>Pe</color>［White、ModuleEffect、rich］ / +0%［White、ModuleBonus］", "自學習的 +0% 照舊");
            Eq(Show(ModuleRules.Lines(EnL, abbr, 90, 0, 0, null, E(SM))), Show(ModuleRules.Lines(EnL, abbr, 90, 0, 0, E(SM))), "效果在第二格：一樣");
            // 2 個效果
            Eq(Show(ModuleRules.Lines(EnL, abbr, 32, 0, 0, E(DE), E(TM))),
                $"<color=#{OrangeHex}>De</color> <color=#{Blue}>TM</color>［White、ModuleEffect、rich］ / Pe +32%［White、ModuleBonus］", "兩個效果：De TM／Pe +32%");
            // 只有效果、沒有加成
            Eq(Show(ModuleRules.Lines(EnL, abbr, 0, 0, 0, E(SM))), "SM［NameBlue、ModuleEffect］", "只有一個效果：一行");
            Eq(Show(ModuleRules.Lines(EnL, abbr, 0, 0, 0, E(SM), E(DE))), $"<color=#{Blue}>SM</color> <color=#{OrangeHex}>De</color>［White、ModuleEffect、rich］", "只有兩個效果：一行");
            Check(ModuleRules.Lines(EnL, abbr, 0, 0, 0) == null, "什麼都沒有：null");
            // 選「數值」：效果不寫，加成照縮寫
            Eq(Show(ModuleRules.Lines(EnL, new Display { ModuleText = ModuleTextMode.Abbreviated, ModuleBonus = ModuleBonusMode.Values }, 16, 0, 0, E(SM))), "Pe +16%［White、ModuleBonus］", "選「數值」：只有 Pe +16%");
            Check(ModuleRules.Lines(EnL, new Display { ModuleText = ModuleTextMode.Abbreviated, ModuleBonus = ModuleBonusMode.Off }, 16, 0, 0) == null, "不顯示：null");
            // 繁中：側掛 性／+90%
            Line? H(string id) => ModuleRules.EffectLine(HantL, id, null, true);
            Eq(Join(ModuleRules.Lines(HantL, abbr, 90, 0, 0, H(SM))), $"<color=#{Blue}>側掛</color> <color=#{WhiteHex}>性</color> / +90%", "繁中：側掛 性／+90%");
            Eq(Join(ModuleRules.Lines(HantL, abbr, 32, 0, 0, H(DE), H(TM))), $"<color=#{OrangeHex}>退化</color> <color=#{Blue}>頂掛</color> / 性 +32%", "繁中：退化 頂掛／性 +32%");
            // 一般：和 1.13.1 一樣
            var normal = new Display();
            Eq(Show(ModuleRules.Lines(EnL, normal, 90, 0, 0, E(SM, false), E(DE, false))),
                "Side Mount［White、ModuleEffect］ / Degrading［Orange、ModuleEffect］ / Perf +90%［White、ModuleBonus］", "一般：1.13.1 的寫法（效果一個一行、加成在最下面）");
            Check(E(SM, false).Value.Wraps && ModuleRules.EffectLine(EnL, SM, null).Value.Text == "Side Mount", "一般的效果照舊照「長文字換行」、沒給參數＝一般");
            // 資訊框擺到那一塊：有模組的行（ModuleBonus 或 ModuleEffect）照舊在
            foreach (var ls in new[] { ModuleRules.Lines(EnL, abbr, 90, 0, 0, E(SM)), ModuleRules.Lines(EnL, abbr, 16, 0, 0), ModuleRules.Lines(EnL, abbr, 0, 0, 0, E(SM)) })
                Check(ls.All(l => l.Kind == LineKind.ModuleBonus || l.Kind == LineKind.ModuleEffect), "縮寫的每一行都是模組的行（資訊框貼選到的那一塊）");
            // 熱度、名稱照舊接
            Eq(Join(Rules.WithExtras(Rules.WithName("Mod A", true, ModuleRules.Lines(EnL, abbr, 16, 0, 0)), EnL, Heat(45), abbr)), "Mod A / Heat 45% / Pe +16%", "取過名、有熱度：照舊接在前面");
        }

        /// <summary>設定：下拉、位置、預設、變灰、存讀。</summary>
        static void ModuleTextSettings114()
        {
            var d = SettingDefs.ModuleText;
            Check(d.IsChoice && d.Key == "ModuleText" && d.Page == SettingPage.Items, "模組的字：下拉、物品頁");
            Eq(d.Index, SettingDefs.ModuleEffectsShown.Index + 1, "在「顯示哪些模組效果」正下面");
            Eq(string.Join(",", d.Choices), "Normal,Abbreviated", "存的名稱");
            Eq(d.NameOf(d.Default), "Normal", "預設一般");
            var problems = new List<string>();
            Eq(SettingValues.Parse(new Dictionary<string, string> { ["ModuleText"] = "abbreviated" }, problems).Get(d), 1, "讀名稱");
            Check(SettingValues.Parse(new Dictionary<string, string>(), problems).Get(d) == 0 && problems.Count == 0, "沒有這個 key：預設、不記 log");
            foreach (ModuleBonusMode mode in Enum.GetValues(typeof(ModuleBonusMode)))
            {
                var v = new SettingValues();
                v.Set(SettingDefs.ShowModuleBonus, (int)mode);
                Eq(SettingDeps.IsEnabled(d, v.Get), mode != ModuleBonusMode.Off, $"顯示模組加成＝{mode}：{(mode != ModuleBonusMode.Off ? "能用（選數值時加成的名稱也縮）" : "變灰")}");
            }
            Check(!SettingDefs.AffectsSnapshot(d) && new Display().ModuleText == ModuleTextMode.Normal, "不丟快照；Display 預設一般");
        }

        static readonly string[] AbbrKeys114 = { "performance", "efficiency", "quality", "premium", "inferior", "receiver", "top_mount", "side_mount", "overvolted", "degrading", "learning_algorithm", "negative_feedback" };

        /// <summary>9 種語言的縮寫與說明。</summary>
        static void ModuleTextWords114()
        {
            var csvs = AllCsvs();
            var finals = new (string key, string en, string zh, string hant)[]
            {
                ("cfg_module_text", "Module text", "模组的字", "模組的字"),
                ("opt_module_text_normal", "Normal", "一般", "一般"),
                ("opt_module_text_abbreviated", "Abbreviated", "缩写", "縮寫"),
            };
            foreach (var (key, en, zh, hant) in finals)
            {
                Eq(csvs["en"][key], en, $"en {key} 的定稿");
                Eq(csvs["zh"][key], zh, $"zh {key} 的定稿");
                Eq(csvs["zh-Hant"][key], hant, $"zh-Hant {key} 的定稿");
            }
            Eq(string.Join(",", AbbrKeys114.Select(k => csvs["en"]["info_module_abbr_" + k])), "Pe,Ef,Qu,Pr,In,Re,TM,SM,Ov,De,Le,NF", "英文的縮寫（Side Mount 是 SM）");
            Eq(string.Join(",", AbbrKeys114.Select(k => csvs["zh-Hant"]["info_module_abbr_" + k])), "性,效,質,優質,劣質,接收,頂掛,側掛,過載,退化,自學,負饋", "繁中的縮寫");
            Eq(string.Join(",", AbbrKeys114.Select(k => csvs["zh"]["info_module_abbr_" + k])), "性,效,质,优质,劣质,接收,顶挂,侧挂,过载,退化,自学,负馈", "簡中的縮寫");
            var keepPurity = Tips.PurityNow;
            try
            {
                foreach (var l in AllLangs)
                {
                    var c = csvs[l];
                    var abbrs = AbbrKeys114.Select(k => c.TryGetValue("info_module_abbr_" + k, out var a) ? a : null).ToList();
                    Check(abbrs.All(a => !string.IsNullOrWhiteSpace(a) && a == a.Trim() && !a.Contains(' ')), $"{l} 12 個縮寫都有字、沒有空白");
                    Eq(abbrs.Distinct().Count(), 12, $"{l} 12 個縮寫都不一樣");
                    bool zh = l.StartsWith("zh", StringComparison.Ordinal);
                    if (l == "ja") Check(abbrs.All(a => a.Length >= 1 && a.Length <= 2), "ja 每個 1～2 個字");
                    else if (!zh) Check(abbrs.All(a => a.Length >= 2 && a.Length <= 3), $"{l} 每個 2～3 個字母");
                    // 說明：第一句、一般、縮寫、對照四行；選項那兩行開頭和下拉的字一樣；對照照縮寫的順序、只用 csv 的縮寫
                    var rows = c["cfg_module_text_tip"].Split('\n');
                    string sep = OptionSep(l);
                    Check(rows.Length == 4 && rows[1].StartsWith(c["opt_module_text_normal"] + sep, StringComparison.Ordinal)
                        && rows[2].StartsWith(c["opt_module_text_abbreviated"] + sep, StringComparison.Ordinal), $"{l} 模組的字的說明：四行，選項那兩行開頭和下拉的字一樣");
                    string itemSep = zh ? "，" : l == "ja" ? "、" : ", ";
                    var lefts = rows[3].Split(new[] { itemSep }, StringSplitOptions.None).Select(x => x.Substring(0, Math.Max(0, x.IndexOf(sep, StringComparison.Ordinal)))).ToList();
                    Check(lefts.All(x => abbrs.Contains(x)) && lefts.SequenceEqual(abbrs.Where(a => lefts.Contains(a))), $"{l} 對照的縮寫和 csv 一致、照順序：{rows[3]}");
                    Check(lefts.Count >= (zh ? 8 : l == "ja" ? 8 : 12), $"{l} 對照列出和遊戲名稱不一樣的縮寫");
                    var s = LangStrings.For(l);
                    string tip = Tips.ModuleText(s);
                    Check(!tip.Contains('{') && tip.Contains(s.ModuleEffects[4]) && tip.Contains(s.ModuleEffectAbbrs[4] + " " + s.ModuleAbbrs[0] + " +16%"), $"{l} 說明的例子照資訊框的字");
                    Eq(string.Join("｜", SettingDefs.ModuleText.ChoiceLabels.Select(f => f())), c["opt_module_text_normal"] + "｜" + c["opt_module_text_abbreviated"], $"{l} 下拉的字");
                }
                Eq(Tips.ModuleText(LangStrings.For(Lang.En)),
                    "How module bonuses and effects are written.\nNormal = for example Side Mount, Perf +16%\nAbbreviated = for example SM Pe +16%\nPe = Performance, Ef = Efficiency, Qu = Quality, Pr = Premium, In = Inferior, Re = Receiver, TM = Top Mount, SM = Side Mount, Ov = Overcharged, De = Degrading, Le = Learning Algorithm, NF = Negative Feedback",
                    "en 模組的字");
                Eq(Tips.ModuleText(LangStrings.For(Lang.ZhHant)),
                    "模組的加成和效果怎麼寫。\n一般＝例如 側邊掛載、性能 +16%\n縮寫＝例如 側掛 性 +16%\n性＝性能，效＝效率，質＝品質，接收＝接收器，頂掛＝頂部掛載，側掛＝側邊掛載，自學＝自學習演算法，負饋＝負回饋", "zh-Hant 模組的字");
                Eq(Tips.ModuleText(LangStrings.For(Lang.ZhHans)),
                    "模组的加成和效果怎么写。\n一般＝例如 侧边挂载、性能 +16%\n缩写＝例如 侧挂 性 +16%\n性＝性能，效＝效率，质＝质量，接收＝接收器，顶挂＝顶部挂载，侧挂＝侧边挂载，自学＝自学习算法，负馈＝负反馈", "zh 模組的字");
            }
            finally
            {
                Tips.PurityNow = keepPurity;
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>
        /// 縮寫的字寬：大字（6）、兩格寬可用 30.2（32 − 兩邊內距）：任兩個效果同一行、任一個效果＋加成的名稱、加成的名稱＋「 +112%」都放得下；
        /// 兩行的框高不超過一格 16。9 種語言，照遊戲字型量。
        /// </summary>
        static void ModuleAbbrWidths114()
        {
            float size = Rules.FontSize(TextSize.Large);
            float available = 32f - 2f * size * Rules.PaddingRatio;
            Eq(Math.Round(available, 2), 30.2, "可用寬 30.2（兩格 32 − 兩邊內距）");
            var two = new List<Line> { new Line("SM Pe"), new Line("+90%") };
            Check(Rules.BoxHeight(two, size, size, size * Rules.PaddingRatio) <= 16f + 0.001f, $"兩行的框高 {Rules.BoxHeight(two, size, size, size * Rules.PaddingRatio):0.00} 不超過一格 16");
            var tabs = WidthTables();
            if (tabs.western == null) return;
            var csvs = AllCsvs();
            foreach (var l in AllLangs)
            {
                var c = csvs[l];
                var bonus = AbbrKeys114.Take(3).Select(k => c["info_module_abbr_" + k]).ToList();
                var effects = AbbrKeys114.Skip(3).Select(k => c["info_module_abbr_" + k]).ToList();
                double worst = 0;
                string worstText = "", missingAll = "";
                void Try(string text)
                {
                    double w = TextWidth(tabs, l, text, size, out string missing);
                    missingAll += missing;
                    if (w > worst) { worst = w; worstText = text; }
                }
                foreach (var a in effects)
                {
                    foreach (var b in effects) Try(a + " " + b);
                    foreach (var p in bonus) Try(a + " " + p);
                }
                foreach (var p in bonus) Try(p + " +112%");
                Check(missingAll.Length == 0, $"{l} 縮寫的字都在字寬表裡{(missingAll.Length > 0 ? "：缺 " + string.Concat(missingAll.Distinct()) : "")}");
                Check(worst <= available + 0.0001, $"{l} 縮寫最寬的一行「{worstText}」寬 {worst:0.00}，上限 {available:0.00}");
            }
        }

        /// <summary>「一般」時模組效果的單字不從中間切開；其他換行的行不變。</summary>
        static void KeepWords114()
        {
            Func<string, float> m = x => x.Length * 4f;
            Eq(string.Join("|", Rules.WrapName("Overcharged", 32f, m, true)), "Overcharged", "一個詞比一行寬：整個伸出去");
            Eq(string.Join("|", Rules.WrapName("Overcharged", 32f, m)), "Overchar|ged", "名稱這類照舊從中間斷");
            Eq(string.Join("|", Rules.WrapName("N. Feedback Loop", 32f, m, true)), "N.|Feedback|Loop", "有空白時從空白斷");
            Eq(string.Join("|", Rules.WrapName("Neg. Superlongword", 32f, m, true)), "Neg.|Superlongword", "長詞自己一行、伸出去");
            Eq(string.Join("|", Rules.WrapName("自學習演算法", 12f, x => x.Length * 4f, true)), "自學習|演算法", "中日文照舊任兩個字之間能斷");
            Func<string, bool, float> mr = (x, r) => x.Length * 4f;
            var dna = new List<Line> { Line.Wrapping("Overcharged", LineColor.White) };
            Eq(string.Join("|", Rules.WithWrappedLines(dna, 32f, mr).Select(l => l.Text)), "Overchar|ged", "DNA 資料碟這類（不是模組效果）照舊從中間斷");
            var effect = new List<Line> { ModuleRules.EffectLine(EnL, "MODULE_EFFECT_DEGRADING", null).Value };
            Eq(string.Join("|", Rules.WithWrappedLines(effect, 32f, mr).Select(l => l.Text)), "Degrading", "模組效果：Degrading 不切");
        }

        /// <summary>碰 Unity 那一半的原始碼：設定給 Display、讀效果傳縮寫、Tips 的讀法。</summary>
        static void GradeModuleSource114()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Code(string raw) => Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", "");
            string Src(string name) => Code(File.ReadAllText(Path.Combine(root, "mod", "src", name)));
            string settings = Src("Settings.cs"), mod = Src("ItemQuickInfoMod.cs"), reader = Src("ItemReader.cs"), rules = Src("Rules.cs");
            Check(settings.Contains("WaterGrade = On(SettingDefs.ShowWaterGrade),") && settings.Contains("ModuleText = (ModuleTextMode)Get(SettingDefs.ModuleText),"), "ReadDisplay：兩個新設定");
            Check(mod.Contains("Tips.LiquidNameNow = () => (LiquidNameMode)Settings.Get(SettingDefs.ShowLiquidName);") && mod.Contains("Tips.WaterGradeNow = () => Settings.Get(SettingDefs.ShowWaterGrade) != 0;"),
                "Init：說明的例子讀目前的設定");
            Check(reader.Contains("bool abbr = ctx.D.ModuleText == ModuleTextMode.Abbreviated;"), "ReadBody：照「模組的字」組效果的行");
            Check(Body(rules, "static void AddWater(List<Line> lines, Strings s, WaterInfo w, Display d)").Contains("LiquidNameText(s, w, d.WaterGrade)"), "AddWater：名稱經 LiquidNameText（等級）");
            Check(!rules.Contains("GetWaterIndex") && !Src("ItemReader.cs").Contains("GetWaterIndex"), "不叫遊戲的 GetWaterIndex（低於 35% 會記 LogError）");
        }
    }
}
