using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 模組編程器：就緒的門檻（照遊戲 ModuleProgrammerHelper.IsReady：充能 ≥ 24）、可用次數（照 GetCharges：一般版夾在 144）、
    /// 次數那行（mod 的「充能 3/6」前綴寫法：長短、拆兩行、在收支與電上面、0 次也寫、開關關掉不寫）、狀態圖示的組合（只有 ✓、⚠＋✓、今晚不會跑的自己的照樣 ✓、
    /// 客人的不畫）、和增壓器的設定互不影響（物品本身與箱子）、箱子表存原始的台數、「顯示模組編程器」（預設開、沒有 key 讀成開、機器頁增壓器下面、
    /// 不跟「狀態圖示」變灰）、9 種語言的字，和碰 Unity 那一半的原始碼。預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void PartModuleProgrammer()
        {
            ProgrammerReadyThreshold();
            ProgrammerChargeCount();
            ProgrammerChargeWords();
            ProgrammerChargeLine();
            ProgrammerReadyStatus();
            ProgrammerReadyIndependence();
            ProgrammerReadyBoxes();
            ProgrammerSetting();
            ProgrammerSettingWords();
            ProgrammerSource();
        }

        /// <summary>門檻：MODULE_PROGRAMMER_CHARGE_INT ≥ 24（REWRITE_COST）就是就緒，一般版、超科技版一樣；負數（遊戲夾在 0）不是。</summary>
        static void ProgrammerReadyThreshold()
        {
            Eq(MachineLogic.ModuleProgrammerChargeCost, 24, "改寫一次用掉的充能（ModuleProgrammerHelper.REWRITE_COST）");
            foreach (var (charge, want, what) in new (int, bool, string)[]
            {
                (23, false, "23：不到 1 次"),
                (24, true, "24：剛好 1 次"),
                (25, true, "25：1 次"),
                (0, false, "0：沒有"),
                (-1, false, "負數（遊戲夾在 0）：沒有"),
                (-100, false, "很小的負數：沒有"),
                (143, true, "一般版 143：5 次"),
                (144, true, "一般版存滿 144：6 次"),
                (500, true, "一般版超過 144（遊戲夾在 144）：照樣就緒"),
                (100000, true, "超科技版存很多：就緒"),
                (int.MaxValue, true, "int 的上限：就緒"),
            })
                Eq(MachineLogic.ModuleProgrammerReady(charge), want, $"模組編程器充能 {what}");
        }

        /// <summary>可用次數（照遊戲 GetCharges＝GetEnergy ÷ 24，GetEnergy 夾在 0 以上、一般版再夾在 144 以下）。</summary>
        static void ProgrammerChargeCount()
        {
            Eq(MachineLogic.ModuleProgrammerMaxCharges, 6, "一般版最多 6 次（ModuleProgrammerHelper.MAX_CHARGES）");
            foreach (var (hyper, charge, want, what) in new (bool, int, int, string)[]
            {
                (false, 0, 0, "一般版 0：0 次"),
                (false, 23, 0, "一般版 23：0 次（無條件捨去）"),
                (false, 24, 1, "一般版 24：1 次"),
                (false, 72, 3, "一般版 72：3 次"),
                (false, 143, 5, "一般版 143：5 次"),
                (false, 144, 6, "一般版 144：6 次（存滿）"),
                (false, 200, 6, "一般版超過 144：夾在 6 次"),
                (false, 100000, 6, "一般版很大：夾在 6 次"),
                (false, -5, 0, "一般版負數：0 次"),
                (true, -5, 0, "超科技版負數：0 次"),
                (true, 0, 0, "超科技版 0：0 次"),
                (true, 144, 6, "超科技版 144：6 次"),
                (true, 192, 8, "超科技版 192：8 次（沒有上限）"),
                (true, 24000, 1000, "超科技版存很多：1000 次"),
                (true, int.MaxValue, int.MaxValue / 24, "超科技版 int 的上限：不溢位"),
            })
                Eq(MachineLogic.ModuleProgrammerCharges(hyper, charge), want, $"可用次數：{what}");
            // 就緒和次數 ≥ 1 一致（遊戲 IsReady＝GetCharges ≥ 1）
            foreach (int c in new[] { -24, 0, 23, 24, 47, 48, 144, 145, 1000 })
                foreach (bool h in new[] { false, true })
                    Eq(MachineLogic.ModuleProgrammerReady(c), MachineLogic.ModuleProgrammerCharges(h, c) >= 1, $"就緒＝次數至少 1（{(h ? "超科技" : "一般")} {c}）");
        }

        /// <summary>
        /// 次數那行的數值：一般版「次數/6」、超科技版只寫次數，0 照寫；那行是「充能 3/6」（Rules.ChargeLine，跟著前綴長短）。
        /// 1.8.x 取遊戲字（mech_module_programmer_charge）切開的做法決定 599 拿掉。
        /// </summary>
        static void ProgrammerChargeWords()
        {
            Eq(Rules.ProgrammerChargeValue(false, 3), "3/6", "一般版 3 次：3/6");
            Eq(Rules.ProgrammerChargeValue(false, 0), "0/6", "一般版 0 次也寫：0/6");
            Eq(Rules.ProgrammerChargeValue(false, 6), "6/6", "一般版存滿：6/6");
            Eq(Rules.ProgrammerChargeValue(true, 8), "8", "超科技版沒有上限：只寫 8");
            Eq(Rules.ProgrammerChargeValue(true, 0), "0", "超科技版 0 次也寫");
            Eq(Rules.ProgrammerChargeValue(true, 1000), "1000", "超科技版很多次");
            Eq(Rules.ChargeLine(HantL, "3/6").Text, "充能 3/6", "繁中長：充能 3/6");
            Eq(Rules.ChargeLine(HantL, "3/6").Short, "充 3/6", "繁中長的短寫法：充 3/6");
            Eq(Rules.ChargeLine(Hant, "3/6").Text, "充 3/6", "繁中短：充 3/6");
            Eq(Rules.ChargeLine(HansL, "3/6").Text, "充能 3/6", "簡中長（同字形）");
            Eq(Rules.ChargeLine(EnL, "3/6").Text, "Charge 3/6", "英文長：Charge 3/6");
            Eq(Rules.ChargeLine(En, "8").Text, "Chg 8", "英文短：Chg 8");
            var line = Rules.ChargeLine(EnL, "3/6");
            Check(line.Prefix == "Chg" && line.Value == "3/6" && line.Color == LineColor.White && !line.Wraps && !line.RichText, "有前綴（拆兩行：Chg／3/6）、白字、不換行、沒有格式標籤");
            // 放不下時照決定 48：長的放不下換短、短的也放不下拆兩行
            var lines = new List<Line> { line };
            Eq(Rules.ChooseForm(lines, 100f, s => s.Length), LabelForm.Normal, "放得下：照設定");
            Eq(Rules.ChooseForm(lines, 8f, s => s.Length), LabelForm.Short, "Charge 3/6（10）放不下、Chg 3/6（7）放得下：換短");
            Eq(Rules.ChooseForm(lines, 5f, s => s.Length), LabelForm.Split, "Chg 3/6 也放不下：拆兩行");
            Eq(string.Join(" / ", Rules.Rows(lines, LabelForm.Split).Select(l => l.Text)), "Chg / 3/6", "拆兩行：Chg／3/6");
        }

        /// <summary>
        /// 次數那行的位置：和剩幾天、成品數同一層，在收支、電上面，電那行照舊在最下面；0 次也寫；「顯示模組編程器」關掉（Display.ModuleProgrammer）不寫；
        /// 只畫圖示的那一輪（Display.AllOff）不寫；沒有數值（其他機器）不寫。白字、「充能」前綴跟著前綴長短。
        /// </summary>
        static void ProgrammerChargeLine()
        {
            MachineInfo Info(string charges) => new MachineInfo { ProgrammerCharges = charges, OutputCount = 2, Power = PowerKind.Battery, Energy = 50, TonightNet = 4 };
            Eq(Join(Rules.MachineLines(HantL, Info("3/6"), new Display())), "成品 2 / 充能 3/6 / +4kJ / 50kJ", "成品下面、收支與電上面（電貼底）");
            Eq(Join(Rules.MachineLines(HantL, Info("0/6"), new Display())), "成品 2 / 充能 0/6 / +4kJ / 50kJ", "0 次也寫");
            Eq(Join(Rules.MachineLines(Hant, Info("3/6"), new Display())), "成 2 / 充 3/6 / +4kJ / 50kJ", "短前綴：充 3/6");
            Eq(Join(Rules.MachineLines(EnL, new MachineInfo { ProgrammerCharges = "8", Power = PowerKind.Battery, Energy = 50 }, new Display())),
                "Charge 8 / 50kJ", "超科技版、沒有收支：Charge 8 在電上面");
            Eq(Join(Rules.MachineLines(HantL, Info("3/6"), new Display { ModuleProgrammer = false })), "成品 2 / +4kJ / 50kJ", "「顯示模組編程器」關掉：不寫");
            Eq(Join(Rules.MachineLines(HantL, Info(null), new Display())), "成品 2 / +4kJ / 50kJ", "其他機器（沒有數值）：照舊");
            Check(!Display.AllOff().ModuleProgrammer && new Display().ModuleProgrammer, "全關的一份不寫（只畫圖示的那一輪不組字），預設開");
            var info = Info("3/6");
            info.Reason = Reason.NoPower;
            info.Insufficient = true;
            Eq(Join(Rules.MachineLines(HantL, info, new Display())), "缺電 / 成品 2 / 充能 3/6 / 50kJ", "缺電時照寫（原因在上、收支不寫）");
            var line = Rules.MachineLines(HantL, new MachineInfo { ProgrammerCharges = "3/6", Power = PowerKind.Empty }, new Display()).Single();
            Check(line.Color == LineColor.White && line.Prefix == "充" && line.Value == "3/6" && !line.Wraps, "白字、有前綴（拆兩行時「充」「3/6」）、不換行");
            Eq(line.Short, "充 3/6", "放不下時換短：充 3/6");
        }

        /// <summary>
        /// 狀態圖示：模組編程器是 Other。就緒（ProgrammerReady，MachineRules 已經算進擁有權）只有 ✓；缺電時 ⚠＋✓；今晚不會跑的自己的照樣 ✓；
        /// 客人的（ProgrammerReady 是 false）不畫。帶的是 Programmer 的記號，不是增壓器的 Ready、也不是 Done。
        /// </summary>
        static void ProgrammerReadyStatus()
        {
            ItemStatus Judge(MachineFacts f, bool insufficient)
            {
                var info = new MachineInfo { Insufficient = insufficient };
                MachineLogic.Judge(info, MachineKind.Other, f, true, false, false);
                return info.Status;
            }
            var cfg = new IconSettings();

            var alone = Judge(new MachineFacts { ProgrammerReady = true }, false);
            Check(alone.Programmer && !alone.Ready && !alone.Done && !alone.Mind && alone.Icon == NoIcon, "就緒、電夠：只有模組編程器的 ✓ 記號");
            Eq(alone.ToString(), "編程器就緒", "除錯 log 的字");
            Eq(cfg.Visible(alone).ToString(), "完成", "畫出來是 ✓");

            var warn = Judge(new MachineFacts { ProgrammerReady = true }, true);
            Check(warn.Icon == Warn && warn.Programmer, "就緒、缺電：⚠＋✓（照就緒的超科技增壓器）");
            Eq(cfg.Visible(warn).ToString(), "警告＋完成", "⚠＋✓ 畫出來");
            Eq(warn.ToString(), "警告＋編程器就緒", "⚠＋✓ 的除錯 log");

            var tonight = Judge(new MachineFacts { RunsTonight = false, ProgrammerReady = true }, true);
            Check(tonight.Programmer && tonight.Icon == NoIcon, "今晚不會跑（不在店裡各區）的自己的：照樣 ✓、不寫缺電的 ⚠");
            Eq(cfg.Visible(tonight).ToString(), "完成", "今晚不會跑的自己的：畫 ✓");

            Check(Judge(new MachineFacts { RunsTonight = false }, true).IsEmpty, "客人的（今晚不會跑、ProgrammerReady 是 false）：什麼都不畫");
            Check(Judge(new MachineFacts(), false).IsEmpty, "沒就緒、電夠：什麼都不畫");
            var notReadyWarn = Judge(new MachineFacts(), true);
            Check(notReadyWarn.Icon == Warn && !notReadyWarn.Programmer, "沒就緒、缺電：只有 ⚠");

            // 一般版存滿 144、電不夠：ReadPower 不判紅（那段由 PartNewMachines.NewMachineSource 的原始碼比對蓋到），
            // 所以 Judge 收到的是不紅；這裡只驗證不紅時沒有 ⚠、就緒照樣 ✓
            var full = Judge(new MachineFacts { ProgrammerReady = MachineLogic.ModuleProgrammerReady(144) }, false);
            Check(full.Icon == NoIcon && full.Programmer, "不紅（一般版存滿時 ReadPower 給的）：不畫 ⚠，照樣 ✓");

            var direct = MachineLogic.Status(MachineKind.Other, new MachineFacts { ProgrammerReady = true, InputsEmpty = true }, Reason.None, false, false);
            Check(direct.Programmer && !direct.EmptyIdle, "Status 直接叫：帶著 ✓ 的記號");
            var turbo = MachineLogic.Status(MachineKind.TurboBooster, new MachineFacts { TurboReady = true, RunsTonight = false }, Reason.None, false, false);
            Check(turbo.Ready && !turbo.Programmer, "就緒的增壓器照舊是 Ready 的記號");
            Check(!MachineLogic.Status(MachineKind.Other, new MachineFacts { TurboReady = true }, Reason.None, false, false).Ready, "TurboReady 只在增壓器的種類才算（照舊）");
        }

        /// <summary>
        /// 和增壓器的設定互不影響：增壓器選「不顯示」不會拿掉模組編程器的 ✓，「顯示模組編程器」關掉也不會拿掉增壓器的 ✓；
        /// 也不跟「顯示完成圖示」「顯示心智重編程器」。
        /// </summary>
        static void ProgrammerReadyIndependence()
        {
            var prog = new ItemStatus(NoIcon, false, false, false, false, true);
            var turbo = new ItemStatus(NoIcon, false, false, true);
            var turboOff = new IconSettings { TurboReady = false, DisposableTurbo = false, ProgrammerReady = true };
            var progOff = new IconSettings { ProgrammerReady = false };
            Eq(turboOff.Visible(prog).ToString(), "完成", "增壓器選不顯示、模組編程器開：模組編程器照樣 ✓");
            Eq(turboOff.Visible(turbo).ToString(), "無", "增壓器選不顯示：增壓器不打勾（照舊）");
            Eq(progOff.Visible(prog).ToString(), "無", "模組編程器關：模組編程器不打勾");
            Eq(progOff.Visible(turbo).ToString(), "完成", "模組編程器關、增壓器全部：增壓器照樣 ✓");
            Eq(new IconSettings { TurboReady = true, DisposableTurbo = false }.Visible(prog).ToString(), "完成", "增壓器選高級與超科技：模組編程器照樣 ✓");
            Eq(new IconSettings { Done = false }.Visible(prog).ToString(), "完成", "完成圖示關：照樣 ✓（不跟完成）");
            Eq(new IconSettings { MindReprogrammer = false }.Visible(prog).ToString(), "完成", "心智重編程器關：照樣 ✓");
            Eq(new IconSettings { ProgrammerReady = false }.Visible(new ItemStatus(Warn, false, false, false, false, true)).ToString(), "警告", "模組編程器關、⚠＋✓：只剩 ⚠");
            Check(!new IconSettings().Visible(prog).Programmer, "Visible 回的不帶 Programmer 的記號（合成 ✓）");
            Check(new IconSettings().Switched(prog).Programmer && !progOff.Switched(prog).Programmer && turboOff.Switched(prog).Programmer,
                "Switched：照模組編程器的開關帶著 Programmer，不看增壓器");
            Check(IconSettings.Merge(prog, default).Programmer && IconSettings.Merge(default, prog).Programmer, "Merge：任何一份有就帶著");
            Check(FishRules.MergeIntoRas(prog, 1, 0).Programmer, "MergeIntoRas：記號照帶（照理不會出在養殖系統上）");
            Check(new ItemStatus(NoIcon, false, false, false, false, true).Equals(prog) && !prog.Equals(turbo), "Equals 比 Programmer");
            Check(!prog.IsEmpty, "只有 Programmer 也不是空的");

            var only = new IconSettings { Warning = false, Idle = IdleIconMode.Off, Done = false, TurboReady = false, MindReprogrammer = false, ProgrammerReady = true };
            Check(only.AnySwitch && only.WithFullInfo, "只開顯示模組編程器：照樣算圖示");
            Check(new IconSettings { Mode = StatusIconMode.Always, Warning = false, Idle = IdleIconMode.Off, Done = false, TurboReady = false, MindReprogrammer = false }.WithoutKey,
                "Always、只開顯示模組編程器：常駐");
            Check(only.ShowsContainers, "只開顯示模組編程器、箱子全部：要查箱子");
            Check(!new IconSettings { Warning = false, Idle = IdleIconMode.Off, Done = false, TurboReady = false, MindReprogrammer = false, ProgrammerReady = true,
                Containers = ContainerIconMode.WarningAndIdle }.ShowsContainers, "只開顯示模組編程器、箱子只到警告和閒置：不查（✓ 畫不出來）");
            Check(!new IconSettings { Warning = false, Idle = IdleIconMode.Off, Done = false, TurboReady = false, MindReprogrammer = false, ProgrammerReady = false }.AnySwitch,
                "全關：不畫");
        }

        /// <summary>
        /// 箱子：模組編程器是機器（StoreScan 用 Add 記），就緒的另外記 Programmers（原始的台數，換設定不用重建快照）；
        /// 箱子上的 ✓ 照「顯示模組編程器」，和增壓器互不影響；「在箱子上顯示機器圖示」選全部才畫 ✓；機器區跟著算。
        /// </summary>
        static void ProgrammerReadyBoxes()
        {
            var prog = new ItemStatus(NoIcon, false, false, false, false, true);
            var progWarn = new ItemStatus(Warn, false, false, false, false, true);
            var turbo = new ItemStatus(NoIcon, false, false, true);
            string Drawn(IconSettings c, BoxSummary b) => c.Visible(c.ContainerStatus(b)).ToString();

            var onlyProg = new BoxSummary();
            onlyProg.Add(prog);
            Eq((onlyProg.Programmers, onlyProg.Machines, onlyProg.Ready, onlyProg.Done, onlyProg.Others), (1, 1, 0, 0, 0), "放一台就緒的模組編程器：算一台機器、Programmers 1，不算增壓器的 Ready、不算完成");
            Eq(Drawn(new IconSettings(), onlyProg), "完成", "預設：箱子 ✓");
            Eq(Drawn(new IconSettings { TurboReady = false, DisposableTurbo = false }, onlyProg), "完成", "增壓器選不顯示：箱子照樣 ✓");
            Eq(Drawn(new IconSettings { ProgrammerReady = false }, onlyProg), "無", "顯示模組編程器關：箱子不打勾");
            Eq(Drawn(new IconSettings { Done = false }, onlyProg), "完成", "完成圖示關：箱子照樣 ✓");
            Eq(Drawn(new IconSettings { Containers = ContainerIconMode.WarningAndIdle }, onlyProg), "無", "箱子選警告和閒置：✓ 拿掉");
            Eq(Drawn(new IconSettings { Containers = ContainerIconMode.WarningOnly }, onlyProg), "無", "箱子選只有警告：✓ 拿掉");
            Eq(Drawn(new IconSettings { Containers = ContainerIconMode.Off }, onlyProg), "無", "箱子不顯示：什麼都沒有");
            Check(new IconSettings().BoxStatus(onlyProg).Programmer, "BoxStatus 照它自己的記號回（Programmer）");

            var both = new BoxSummary();
            both.Add(prog);
            both.Add(turbo);
            Eq((both.Programmers, both.Ready, both.Machines), (1, 1, 2), "增壓器、模組編程器各一台：分開記");
            var turboOffBox = new IconSettings { TurboReady = false, DisposableTurbo = false }.BoxStatus(both);
            Check(turboOffBox.Programmer && !turboOffBox.Ready, "增壓器選不顯示、模組編程器開：箱子只剩模組編程器的記號");
            var progOffBox = new IconSettings { ProgrammerReady = false }.BoxStatus(both);
            Check(progOffBox.Ready && !progOffBox.Programmer, "模組編程器關、增壓器全部：箱子只剩增壓器的記號");
            Eq(Drawn(new IconSettings { TurboReady = false, ProgrammerReady = false }, both), "無", "兩個都關：箱子不打勾");
            var onlyTurbo = new BoxSummary();
            onlyTurbo.Add(turbo);
            Eq(Drawn(new IconSettings { ProgrammerReady = false }, onlyTurbo), "完成", "模組編程器關：只放增壓器的箱子照樣 ✓（增壓器不受影響）");
            Eq(Drawn(new IconSettings { TurboReady = false }, onlyTurbo), "無", "增壓器選不顯示：只放增壓器的箱子不打勾（照舊）");

            var warnBox = new BoxSummary();
            warnBox.Add(progWarn);
            Eq((warnBox.Warning, warnBox.Programmers), (1, 1), "缺電的就緒模組編程器：⚠ 與就緒各記一次");
            Eq(Drawn(new IconSettings(), warnBox), "警告＋完成", "箱子 ⚠＋✓");
            Eq(Drawn(new IconSettings { ProgrammerReady = false }, warnBox), "警告", "模組編程器關：箱子只剩 ⚠");

            Check(onlyProg.ToString().Contains("、編程器就緒 1"), $"全店核對的字寫出就緒的模組編程器：{onlyProg}");
            var plain = new BoxSummary();
            plain.Add(default);
            Check(!plain.ToString().Contains("編程器"), "沒有就緒的模組編程器時和以前的字一樣");
            Check(!plain.Equals(onlyProg), "Programmers 不同時比得出差別");
            Check(!SettingDefs.AffectsSnapshot(SettingDefs.ShowModuleProgrammer), "換「顯示模組編程器」不用重建全店快照（存原始的台數）");
        }

        /// <summary>
        /// 「顯示模組編程器」：開關、預設開、機器頁增壓器下面、key、沒有 key 讀成開、壞值退回預設、恢復預設；
        /// 也管資訊框的行，所以和心智重編程器一樣不跟「狀態圖示」變灰。
        /// </summary>
        static void ProgrammerSetting()
        {
            var d = SettingDefs.ShowModuleProgrammer;
            Check(d.IsToggle && d.Default == 1 && d.Page == SettingPage.Machines && d.Key == "ShowModuleProgrammer", "開關、預設開、機器頁、key ShowModuleProgrammer");
            Eq(d.Index, SettingDefs.ShowTurboReadyIcon.Index + 1, "排在顯示渦輪增壓器就緒圖示下面");
            Eq(SettingDefs.ShowMindReprogrammer.Index, d.Index + 1, "後面接顯示心智重編程器");
            Eq(new SettingValues().Get(d), 1, "新的設定：開");
            Check(new IconSettings().ProgrammerReady && new Display().ModuleProgrammer, "IconSettings、Display 預設開");

            var problems = new List<string>();
            var missing = SettingValues.Parse(new Dictionary<string, string> { ["ShowTurboReadyIcon"] = "Off" }, problems);
            Check(missing.Get(d) == 1 && problems.Count == 0, "舊的 settings.json 沒有這個 key：讀成開、不算問題");
            Eq(missing.Get(SettingDefs.ShowTurboReadyIcon), (int)TurboReadyMode.Off, "同一份裡增壓器選不顯示不影響它");
            problems.Clear();
            var off = SettingValues.Parse(new Dictionary<string, string> { ["ShowModuleProgrammer"] = "false" }, problems);
            Check(off.Get(d) == 0 && off.Get(SettingDefs.ShowTurboReadyIcon) == (int)TurboReadyMode.All && problems.Count == 0, "關掉：讀成關，增壓器照預設全部");
            problems.Clear();
            var bad = SettingValues.Parse(new Dictionary<string, string> { ["ShowModuleProgrammer"] = "maybe" }, problems);
            Check(bad.Get(d) == 1 && problems.Count == 1, "壞值：退回預設（開）、記一行");
            var old = SettingValues.FromOldConfig(new Dictionary<string, string> { ["ShowUseCount"] = "false" }, new List<string>(), new List<string>());
            Eq(old.Get(d), 1, "1.3.0 以前的 ModConfig 沒有這個 key：開");

            var r = new SettingValues();
            r.Set(d, 0);
            Eq(r.ResetPage(SettingPage.Machines), 1, "恢復機器頁：顯示模組編程器回到開");
            Eq(r.Get(d), 1, "恢復後是開");

            // 也管資訊框的行：「狀態圖示」選不顯示時照樣能用（照心智重編程器）
            Check(!SettingDeps.IconDependents.Contains(d), "不在跟著「狀態圖示」變灰的那組");
            foreach (StatusIconMode mode in Enum.GetValues(typeof(StatusIconMode)))
            {
                var v = new SettingValues();
                v.Set(SettingDefs.StatusIcons, (int)mode);
                v.Set(SettingDefs.ShowTurboReadyIcon, (int)TurboReadyMode.Off);
                Check(SettingDeps.IsEnabled(d, v.Get), $"狀態圖示＝{mode}、增壓器不顯示：顯示模組編程器照樣能用");
            }
        }

        /// <summary>
        /// 9 種語言都有名稱與說明（繁中、簡中、英文照定稿；另外 6 種翻好），說明都有 {0}，填的是次數那行的例子（一般版 3 次），
        /// 說明裡寫遊戲的「就緒」。
        /// </summary>
        static void ProgrammerSettingWords()
        {
            var csvs = AllCsvs();
            foreach (var l in AllLangs)
            {
                Check(csvs[l].TryGetValue("cfg_module_programmer", out var name) && !string.IsNullOrWhiteSpace(name) && !name.Contains('{'), $"{l}.csv 有 cfg_module_programmer、沒有佔位符");
                Check(csvs[l].TryGetValue("cfg_module_programmer_tip", out var tip) && tip.Contains("{0}") && !tip.Contains("{1}"), $"{l}.csv 有 cfg_module_programmer_tip、有 {{0}}");
            }
            foreach (var key in new[] { "cfg_module_programmer", "cfg_module_programmer_tip" }) CheckTranslated(csvs, key, csvs["en"][key]);
            // 中文的說明 2026-12-14 改成「充能」的說法（資訊框寫「充能 3/6」，說明的用詞跟著一致）
            var want = new Dictionary<string, (string name, string tip)>
            {
                ["zh-Hant"] = ("顯示模組編程器", "顯示模組編程器的充能（還能改寫幾次），例如{0}。狀態是「就緒」（至少能改寫1次）時顯示勾號，放著它的箱子也一樣（要打開「狀態圖示」）。"),
                ["zh"] = ("显示模组编程器", "显示模组编程器的充能（还能改写几次），例如{0}。状态是“就绪”（至少能改写1次）时显示对勾，放着它的箱子也一样（要打开“状态图标”）。"),
                ["en"] = ("Show Module Programmer",
                    "Show a Module Programmer's charges, for example {0}. Shows a check mark when its status is Ready (at least 1 charge), and so do boxes holding it (needs Status icons)."),
            };
            foreach (var (l, (name, tip)) in want)
            {
                Eq(csvs[l]["cfg_module_programmer"], name, $"{l} 名稱的定稿");
                Eq(csvs[l]["cfg_module_programmer_tip"], tip, $"{l} 說明的定稿");
            }
            foreach (var (l, ready) in new[] { ("de", "„Bereit“"), ("es", "«¡Todo listo!»"), ("fr", "« machine prête »"), ("ja", "「準備完了」"), ("pl", "„Gotowe”"), ("ru", "«Готово»") })
            {
                Check(csvs[l]["cfg_module_programmer_tip"].Contains(ready), $"{l} 說明寫遊戲的就緒 {ready}");
                Check(csvs[l]["cfg_turbo_ready_icon_tip"].Contains(ready), $"{l} 增壓器的說明也是同一個字 {ready}");
            }
            // 說明的 {0}：資訊框同一個組法的「充能 3/6」（長前綴的那份），不碰遊戲
            try
            {
                foreach (var l in AllLangs)
                {
                    var s = LangStrings.For(l);
                    Eq(SettingDefs.ShowModuleProgrammer.Label(), csvs[l]["cfg_module_programmer"], $"{l} 設定視窗的名稱取 csv 的字");
                    string tip = SettingDefs.ShowModuleProgrammer.Tip(s);
                    Eq(tip, csvs[l]["cfg_module_programmer_tip"].Replace("{0}", csvs[l]["info_prefix_charge_long"] + " 3/6"), $"{l} 說明的 {{0}} 是一般版 3 次的例子（資訊框的字）");
                }
                LangStrings.For(Lang.En);
                Check(Tips.ModuleProgrammer(EnL).Contains("for example Charge 3/6."), "英文的例子：Charge 3/6");
                Check(Tips.ModuleProgrammer(LangStrings.For("zh-Hant")).Contains("例如充能 3/6。"), "繁中的例子：充能 3/6");
                LangStrings.For(Lang.En);
            }
            finally
            {
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>
        /// 碰 Unity 那一半只讀原始碼查：MachineRules.Read 在提早回去的前面讀一次充能（TagInt），次數那行只看「顯示模組編程器」（不看圖示、今晚會不會跑、擁有權），
        /// 就緒的 ✓ 在建 facts 之後、Judge 之前（要畫圖示、是自己的）；不叫遊戲的 GetEnergy、GetCharges、IsReady；次數那行是 mod 自己的字（ProgrammerReader 拿掉了）；
        /// ReadDisplay、ReadIcons、AlwaysIcons 讀「顯示模組編程器」。
        /// </summary>
        static void ProgrammerSource()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Code(string raw) => Regex.Replace(Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", ""), @"""(?:[^""\\\n]|\\.)*""", @"""""");
            string Src(string name) => File.ReadAllText(Path.Combine(root, "mod", "src", name));
            string read = Body(Src("MachineRules.cs"), "internal static MachineInfo Read(GameItem m, ReadContext ctx)");
            const string charge = "bool programmer = MachineLogic.IsModuleProgrammer(m.identifier);\n"
                + "            int programmerCharge = programmer && (ctx.D.ModuleProgrammer || icons) ? ItemReader.TagInt(m, ModuleProgrammerHelper.CHARGE_INT) : 0;\n"
                + "            if (programmer && ctx.D.ModuleProgrammer)\n"
                + "            {\n"
                + "                bool hypertech = ModuleProgrammerHelper.IsHypertech(m);\n"
                + "                info.ProgrammerCharges = Rules.ProgrammerChargeValue(hypertech, MachineLogic.ModuleProgrammerCharges(hypertech, programmerCharge));\n"
                + "            }";
            const string ready = "if (icons && programmer)\n"
                + "                facts.ProgrammerReady = MachineLogic.ModuleProgrammerReady(programmerCharge) && GeneralHelper.IsItemOwned(m);";
            int at = read.IndexOf(charge, StringComparison.Ordinal), rd = read.IndexOf(ready, StringComparison.Ordinal);
            Check(at > 0, "Read：只對模組編程器、要寫次數那行或要畫圖示時讀一次充能；次數那行只看「顯示模組編程器」，超科技版看 tag");
            Check(rd > 0, "Read：就緒的 ✓ 用同一次讀的充能，要畫圖示、是自己的才算");
            int early1 = read.IndexOf("if (kind == MachineKind.Other && !net && !noPower && !icons) return info;", StringComparison.Ordinal);
            int early2 = read.IndexOf("if (!ctx.D.MachineReason && !ctx.D.MachineProgress && !net && !icons) return info;", StringComparison.Ordinal);
            int facts = read.IndexOf("var facts = new MachineFacts {", StringComparison.Ordinal);
            int judge = read.IndexOf("var progress = MachineLogic.Judge(info, kind, facts, icons,", StringComparison.Ordinal);
            Check(at > 0 && early1 > at && early2 > early1 && facts > early2 && rd > facts && judge > rd,
                "Read：次數那行在兩個提早回去前面（客人的、今晚不會跑的、不畫圖示時也寫）；✓ 在建 facts 後、Judge 前");
            Eq(Regex.Matches(read, @"\bfacts\.ProgrammerReady\b").Count, 1, "Read：facts.ProgrammerReady 只填一次");
            Eq(Regex.Matches(read, @"ModuleProgrammerHelper\.CHARGE_INT").Count, 1, "Read：充能只讀一次");
            foreach (var f in Directory.GetFiles(Path.Combine(root, "mod", "src"), "*.cs"))
            {
                string code = Code(File.ReadAllText(f));
                Check(!Regex.IsMatch(code, @"ModuleProgrammerHelper\.(GetEnergy|GetCharges|IsReady)\b"),
                    $"{Path.GetFileName(f)}：不叫 ModuleProgrammerHelper 的 GetEnergy、GetCharges、IsReady（經過 GetTagReadonly，會複製）");
            }
            Check(!File.Exists(Path.Combine(root, "mod", "src", "ProgrammerReader.cs")), "ProgrammerReader 拿掉了（次數那行不再取遊戲的字）");
            foreach (var f in Directory.GetFiles(Path.Combine(root, "mod", "src"), "*.cs"))
                Check(!File.ReadAllText(f).Contains("mech_module_programmer_charge"), $"{Path.GetFileName(f)}：不再取遊戲的 mech_module_programmer_charge*");
            string settings = Code(Src("Settings.cs"));
            Check(settings.Contains("ModuleProgrammer = On(SettingDefs.ShowModuleProgrammer),"), "ReadDisplay 讀顯示模組編程器（次數那行）");
            Check(settings.Contains("ProgrammerReady = On(SettingDefs.ShowModuleProgrammer),"), "ReadIcons 讀顯示模組編程器（✓）");
            Check(settings.Contains("|| On(SettingDefs.ShowModuleProgrammer));"), "AlwaysIcons 也算它（和 AnySwitch 一樣）");
            Check(!Src("ItemQuickInfoMod.cs").Contains("Tips.ProgrammerCharge"), "Init：說明的例子不用由遊戲給（Tips 照資訊框的組法）");
        }
    }
}
