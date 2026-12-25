using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 1.6.0 第 ① 段：渦輪增壓器（✓ 與它的開關、沒裝電池的 💤、還要幾晚、存了幾次、高級的還撐幾天、箱子上的 ✓、
    /// 非機器的圖示路線）、藥瓶與種子包還剩幾個、DNA 資料碟的特性與次數、螢光莓的品質（三種寫法 × 品級 × 未熟／過熟、9 種語言的遊戲字）、
    /// 酒的價值與發酵天數、資訊框行的換行（Line.Wraps）、5 個新設定（順序、預設、讀寫、搬法）與說明（9 種語言、例子和資訊框一樣），
    /// 和它們碰 Unity 那一半的原始碼（TagString 的 Rev13 退路、GetCurrentValue 前的判斷、小容器的讀法、全店快照的非機器物品）。預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void Part160()
        {
            Turbo217();
            TurboIcons217();
            ItemsLeft230();
            DnaDisk238();
            Berry272();
            Wine276();
            WrapLines239();
            Settings160();
            Tips160();
            Source160();
        }

        static TurboInfo Adv(int charge, bool ready = false, bool runs = true) =>
            new TurboInfo { Kind = TurboKind.Advanced, Charge = charge, Ready = ready, Rate = MachineLogic.TurboBaseRate, RunsTonight = runs };

        static TurboInfo Hyper(int charge, int rate, bool ready = false, bool runs = true) =>
            new TurboInfo { Kind = TurboKind.Hypertech, Charge = charge, Ready = ready, Rate = rate, RunsTonight = runs };

        /// <summary>電池放得好好的、今晚會充的增壓器（電 41kJ，收支照給的）。</summary>
        static MachineInfo TurboMachine(TurboInfo t, int net = 0, int nights = 0) =>
            new MachineInfo { Turbo = t, Power = PowerKind.Battery, Energy = 41, TonightNet = net, NightsLeft = nights };

        /// <summary>渦輪增壓器的數字與資訊框的行。</summary>
        static void Turbo217()
        {
            // 種類
            Eq(MachineLogic.KindOf("turbo_booster_adv"), MachineKind.TurboBooster, "高級渦輪增壓器是 TurboBooster");
            Eq(MachineLogic.KindOf("turbo_booster_hypertech"), MachineKind.TurboBooster, "超科技渦輪增壓器是 TurboBooster");
            Eq(MachineLogic.KindOf("turbo_booster"), MachineKind.Other, "一次性的不是機器的種類（沒有電池槽）");
            Eq(MachineLogic.OtherKindOf("turbo_booster"), OtherKind.DisposableTurbo, "一次性渦輪增壓器走非機器的路");
            foreach (var id in new[] { "turbo_booster_adv", "turbo_booster_hypertech", "water_pitcher", "", null })
                Eq(MachineLogic.OtherKindOf(id), OtherKind.None, $"{id ?? "null"} 不是非機器的圖示");
            // 心智重編程器 1.8.0 第 ② 段起走非機器的路（1.6.0 時之後再說，這裡原本列在「不是」）
            Eq(MachineLogic.OtherKindOf("mind_reprogrammer"), OtherKind.MindReprogrammer, "mind_reprogrammer 1.8.0 起是非機器的圖示");
            Eq(Decide0(MachineKind.TurboBooster), Reason.None, "增壓器沒有別的原因（Decide 和 Other 一樣）");
            Check(!MachineLogic.HoldsWater(MachineKind.TurboBooster) && MachineLogic.OutputSlot("turbo_booster_adv") < 0, "增壓器沒有水、沒有輸出區");

            // 還要幾晚
            Eq(Rules.TurboDays(Adv(0)), 3L, "高級儲能 0：3 晚");
            Eq(Rules.TurboDays(Adv(5)), 2L, "高級儲能 5：2 晚");
            Eq(Rules.TurboDays(Adv(10)), 1L, "高級儲能 10：1 晚（今晚充好、明天早上就緒）");
            Eq(Rules.TurboDays(Adv(-5)), 3L, "負的儲能當 0");
            var hyper = new (int charge, int rate, long days)[]
            {
                (0, 5, 3), (5, 5, 2), (10, 5, 1), (14, 5, 1), (0, 10, 2), (5, 10, 1), (0, 15, 1), (0, 20, 1), (14, 100, 1),
                (7, 4, 2), (16, 5, 3), (30, 5, 3), (44, 5, 1), (0, 0, 3), (0, -3, 3), (3, 6, 2),
            };
            foreach (var (charge, rate, days) in hyper)
                Eq(Rules.TurboDays(Hyper(charge, rate)), days, $"超科技儲能 {charge}、速度 {rate}：{days} 晚（儲能 mod 15，速度 ≤ 0 當 5）");
            // 存了幾次
            foreach (var (charge, stored) in new[] { (0, 0), (14, 0), (15, 1), (29, 1), (30, 2), (44, 2), (45, 3), (-1, 0) })
                Eq(Rules.TurboStored(Hyper(charge, 5, true)), stored, $"超科技儲能 {charge}：存 {stored} 次");
            Eq(Rules.TurboStored(Adv(15, true)), 0, "高級不算次數");

            // 資訊框（跟著顯示進度；放在剩幾天的位置）
            Eq(Join(Rules.MachineLines(EnL, TurboMachine(Adv(5)), All)), "2 days / 41kJ", "高級沒就緒、今晚會充：2 days");
            Eq(Join(Rules.MachineLines(En, TurboMachine(Adv(5)), All)), "2d / 41kJ", "短前綴：2d");
            Eq(Join(Rules.MachineLines(HantL, TurboMachine(Adv(10)), All)), "剩1天 / 41kJ", "繁中：剩1天");
            Eq(Join(Rules.MachineLines(HansL, TurboMachine(Adv(0)), All)), "剩3天 / 41kJ", "簡中：剩3天");
            Eq(Join(Rules.MachineLines(EnL, TurboMachine(Adv(5)), new Display { MachineProgress = false })), "41kJ", "顯示進度關掉：不寫");
            Eq(Join(Rules.MachineLines(EnL, TurboMachine(Adv(5, runs: false)), All)), "41kJ", "客人的、不在店裡的：不寫");
            var insufficient = TurboMachine(Adv(5));
            insufficient.Insufficient = true;
            insufficient.Reason = Reason.NoPower;
            Eq(Join(Rules.MachineLines(EnL, insufficient, All)), "No power / 41kJ", "今晚缺電：不寫天數（寫缺電、紅字）");
            var empty = new MachineInfo { Turbo = Adv(5), Power = PowerKind.Empty, Insufficient = true, Reason = Reason.NoPower };
            Eq(Join(Rules.MachineLines(EnL, empty, All)), "No power", "沒裝電池：照舊寫缺電、不寫天數");
            Eq(Join(Rules.MachineLines(EnL, TurboMachine(Adv(15, true)), All)), "41kJ", "高級就緒：不寫");
            Eq(Join(Rules.MachineLines(EnL, TurboMachine(Hyper(10, 5)), All)), "1 day / 41kJ", "超科技沒就緒：1 day（單數）");
            Eq(Join(Rules.MachineLines(EnL, TurboMachine(Hyper(15, 5, true)), All)), "41kJ", "超科技存 1 次：只有 ✓、不寫");
            // 存 2 次以上寫「充能 2」（取代「×2」，和模組編程器、心智重編程器同一個前綴）
            Eq(Join(Rules.MachineLines(EnL, TurboMachine(Hyper(30, 5, true)), All)), "Charge 2 / 41kJ", "超科技存 2 次：Charge 2");
            Eq(Join(Rules.MachineLines(En, TurboMachine(Hyper(30, 5, true)), All)), "Chg 2 / 41kJ", "短前綴：Chg 2");
            Eq(Join(Rules.MachineLines(HantL, TurboMachine(Hyper(30, 5, true)), All)), "充能 2 / 41kJ", "繁中長：充能 2");
            Eq(Join(Rules.MachineLines(Hant, TurboMachine(Hyper(30, 5, true)), All)), "充 2 / 41kJ", "繁中短：充 2");
            Eq(Join(Rules.MachineLines(EnL, TurboMachine(Hyper(47, 5, true)), All)), "Charge 3 / 41kJ", "超科技存 3 次：Charge 3（不寫下一次的天數）");
            Eq(Join(Rules.MachineLines(EnL, TurboMachine(Hyper(30, 5, true, runs: false)), All)), "Charge 2 / 41kJ", "次數是存著的事實：今晚不會跑也寫");
            var stored2 = Rules.MachineLines(HantL, TurboMachine(Hyper(30, 5, true)), All)[0];
            Check(stored2.Prefix == "充" && stored2.Value == "2" && stored2.Short == "充 2" && stored2.Color == LineColor.White,
                "充能那行有前綴：放不下時照決定 48 換短（充 2）、拆兩行（充／2），白字");
            Check(Rules.MachineLines(EnL, TurboMachine(Hyper(30, 5, true)), All).All(l => !l.Text.Contains("×")), "不再寫 ×2");
            Eq(Join(Rules.MachineLines(EnL, TurboMachine(Hyper(30, 5, true)), new Display { MachineProgress = false })), "41kJ", "次數也跟著顯示進度");
            // 就緒的超科技電不夠：照寫缺電、充能 2 照寫
            var hyperShort = TurboMachine(Hyper(30, 5, true));
            hyperShort.Insufficient = true;
            hyperShort.Reason = Reason.NoPower;
            Eq(Join(Rules.MachineLines(EnL, hyperShort, All)), "No power / Charge 2 / 41kJ", "就緒的超科技缺電：缺電、Charge 2");
            // 其他機器不受影響
            Eq(Join(Rules.MachineLines(EnL, new MachineInfo { Power = PowerKind.Battery, Energy = 41 }, All)), "41kJ", "沒有 Turbo 的機器照舊");
            // 和收支一起：天數在電那行前面、收支後面寫還撐幾天
            Eq(Join(Rules.MachineLines(EnL, TurboMachine(Adv(0), -5, 2), All)), "3 days / -5kJ (2d) / 41kJ", "高級撐不到充滿：照寫還撐幾天");

            // 高級的還撐幾天
            Eq(Rules.TurboNights(Adv(0), 3), 0, "高級儲能 0、撐 3 晚：撐得到充滿，不寫");
            Eq(Rules.TurboNights(Adv(0), 2), 2, "高級儲能 0、撐 2 晚：撐不到，照寫");
            Eq(Rules.TurboNights(Adv(0), Rules.NightsCap), 0, "高級撐 99+ 晚：不寫");
            Eq(Rules.TurboNights(Adv(10), 1), 0, "高級儲能 10、撐 1 晚：剛好撐到，不寫");
            Eq(Rules.TurboNights(Adv(5), 1), 1, "高級儲能 5、撐 1 晚：撐不到（要 2 晚），照寫");
            Eq(Rules.TurboNights(Adv(0), 0), 0, "0 照舊是 0");
            Eq(Rules.TurboNights(Hyper(0, 5), 3), 3, "超科技一直扣：照寫");
            Eq(Rules.TurboNights(Adv(15, true), 4), 4, "高級就緒（照理收支不會是負的）：不動");
            Eq(Rules.TurboNights(null, 7), 7, "其他機器：照舊");
            // 和 NightsLeft 接起來：儲能 10、電池 250kJ、沒收入 → 照每晚扣是 50 晚，撐得到充滿，不寫
            int n250 = Rules.NightsLeft(250, 250, 0, 5, false);
            Eq(n250, 50, "NightsLeft：250kJ 每晚 5 → 50 晚");
            Eq(Rules.TurboNights(Adv(10), n250), 0, "決定 225 的例子：-5kJ (50天) 不再寫天數");
            int n10 = Rules.NightsLeft(10, 250, 0, 5, false);
            Eq(n10, 2, "NightsLeft：10kJ 每晚 5 → 2 晚");
            Eq(Rules.TurboNights(Adv(0), n10), 2, "儲能 0、電池 10kJ：兩晚後停在 10，照寫 (2天)");
            Eq(Join(Rules.MachineLines(EnL, TurboMachine(Adv(10), -5, Rules.TurboNights(Adv(10), n250)), All)), "1 day / -5kJ / 41kJ", "撐得到充滿：只寫 -5kJ");
        }

        static Reason Decide0(MachineKind kind) => MachineLogic.Decide(kind, new MachineFacts()).reason;

        /// <summary>
        /// 渦輪增壓器的狀態圖示：經過和 MachineRules.Read 同一個 Judge；✓ 與它的開關、沒裝電池的 💤、非機器的一次性、箱子上的 ✓、
        /// IconSettings 的組合。
        /// </summary>
        static void TurboIcons217()
        {
            var T = MachineKind.TurboBooster;
            // 判斷完的狀態（raw，還沒套開關）：insufficient＝ReadPower 算的紅字（電池槽空、要扣電時成立）
            ItemStatus Raw(bool ready, bool batteryEmpty, bool insufficient, bool runs = true, MachineKind kind = MachineKind.TurboBooster)
            {
                var info = new MachineInfo { Insufficient = insufficient };
                MachineLogic.Judge(info, kind, new MachineFacts { RunsTonight = runs, BatteryEmpty = batteryEmpty, TurboReady = ready }, true, false, false);
                return info.Status;
            }
            var all = new IconSettings { Idle = IdleIconMode.All };
            var except = new IconSettings();
            var noTurbo = new IconSettings { TurboReady = false };
            var onlyTurbo = new IconSettings { Warning = false, Idle = IdleIconMode.Off, Done = false };
            var cases = new (string what, ItemStatus st, string raw, string except, string all, string noTurbo, string onlyTurbo)[]
            {
                // 高級還沒就緒、沒裝電池（缺電）：💤 空機器
                ("高級沒就緒、沒電池", Raw(false, true, true), "閒置（空機器）", "無", "閒置", "無", "無"),
                // 有電池但電不夠：照舊 ⚠
                ("高級沒就緒、電不夠", Raw(false, false, true), "警告", "警告", "警告", "警告", "無"),
                ("高級沒就緒、電夠", Raw(false, false, false), "無", "無", "無", "無", "無"),
                // 高級就緒：不判電、✓ 跟著增壓器的開關
                ("高級就緒、沒電池", Raw(true, true, false), "就緒", "完成", "完成", "無", "完成"),
                ("高級就緒、有電池", Raw(true, false, false), "就緒", "完成", "完成", "無", "完成"),
                // 超科技就緒、沒電池：💤 空機器＋✓
                ("超科技就緒、沒電池", Raw(true, true, true), "閒置（空機器）＋就緒", "完成", "閒置＋完成", "無", "完成"),
                // 超科技就緒、電不夠：⚠＋✓
                ("超科技就緒、電不夠", Raw(true, false, true), "警告＋就緒", "警告＋完成", "警告＋完成", "警告", "完成"),
                ("超科技沒就緒、沒電池", Raw(false, true, true), "閒置（空機器）", "無", "閒置", "無", "無"),
                // 客人的：MachineRules 把 TurboReady 算成 false（擁有權不在 Judge 裡，只能由下面的原始碼檢查看），今晚也不會跑：什麼都沒有
                ("TurboReady 是 false、今晚不會跑（客人的）", Raw(false, false, true, runs: false), "無", "無", "無", "無", "無"),
                // 自己的、不在店裡各區的就緒增壓器：✓ 照畫（不看今晚會不會跑）
                ("自己的、不在店裡的就緒增壓器", Raw(true, true, true, runs: false), "就緒", "完成", "完成", "無", "完成"),
                // 其他機器電池槽空、缺電：照舊 ⚠（只有增壓器改成 💤）
                ("其他機器沒電池", Raw(false, true, true, kind: MachineKind.Other), "警告", "警告", "警告", "警告", "無"),
                ("其他機器的 TurboReady 不算", Raw(true, false, false, kind: MachineKind.Other), "無", "無", "無", "無", "無"),
            };
            foreach (var (what, st, raw, ex, al, nt, ot) in cases)
            {
                Eq(st.ToString(), raw, $"{what}：判斷完的狀態");
                Eq(except.Visible(st).ToString(), ex, $"{what}：預設（閒置空機器除外）");
                Eq(all.Visible(st).ToString(), al, $"{what}：閒置全部");
                Eq(noTurbo.Visible(st).ToString(), nt, $"{what}：增壓器就緒圖示關掉");
                Eq(onlyTurbo.Visible(st).ToString(), ot, $"{what}：只開增壓器就緒圖示");
                Check(!except.Visible(st).Ready && !except.Visible(st).EmptyIdle, $"{what}：Visible 回的不帶 Ready、空機器的記號");
            }
            // 沒裝電池的 💤：資訊框照舊寫缺電（原因不變）
            var emptyInfo = new MachineInfo { Insufficient = true };
            MachineLogic.Judge(emptyInfo, T, new MachineFacts { BatteryEmpty = true }, true, false, false);
            Eq(emptyInfo.Reason, Reason.NoPower, "沒電池的增壓器：原因照舊是缺電");
            var noIcons = new MachineInfo { Insufficient = true };
            MachineLogic.Judge(noIcons, T, new MachineFacts { BatteryEmpty = true, TurboReady = true }, false, false, false);
            Check(noIcons.Status.IsEmpty, "這一輪不畫圖示（icons 是 false）：狀態是空的");

            // ItemStatus 的 Ready
            var ready = new ItemStatus(NoIcon, false, false, true);
            Check(!ready.IsEmpty && ready.Ready && !ready.Done, "只有 Ready：不是空的");
            Check(!ready.Equals(default) && !ready.Equals(new ItemStatus(NoIcon, true)) && ready.Equals(new ItemStatus(NoIcon, false, false, true)), "Equals 分得出 Ready");
            Eq(new ItemStatus(Warn, true, false, true).ToString(), "警告＋完成＋就緒", "除錯 log 的字：警告＋完成＋就緒");
            Eq(new ItemStatus(NoIcon, true, false, true).ToString(), "完成＋就緒", "除錯 log 的字：完成＋就緒");
            Eq(Rules.TopIconsWidth(except.Visible(ready), except), 12f, "只有增壓器的 ✓：圖示框 12（名稱照樣閃）");
            Eq(Rules.TopIconsWidth(except.Visible(new ItemStatus(Warn, false, false, true)), except), 22.5f, "⚠＋增壓器的 ✓：兩個 22.5");

            // 非機器的一次性
            Eq(MachineLogic.OtherStatus(OtherKind.DisposableTurbo, new OtherFacts { Owned = true }).ToString(), "就緒", "一次性、自己的：✓");
            Check(MachineLogic.OtherStatus(OtherKind.DisposableTurbo, new OtherFacts { Owned = false }).IsEmpty, "一次性、客人的：不畫");
            Check(MachineLogic.OtherStatus(OtherKind.None, new OtherFacts { Owned = true }).IsEmpty, "不是非機器的圖示：沒有");

            // IconSettings：開關組合
            Check(new IconSettings().TurboReady, "增壓器就緒圖示預設開");
            Check(onlyTurbo.AnySwitch && onlyTurbo.WithFullInfo && !onlyTurbo.WithoutKey, "只開增壓器就緒圖示：照樣算圖示（WithKey）");
            Check(new IconSettings { Mode = StatusIconMode.Always, Warning = false, Idle = IdleIconMode.Off, Done = false }.WithoutKey, "Always、只開增壓器：常駐");
            Check(!new IconSettings { Warning = false, Idle = IdleIconMode.Off, Done = false, TurboReady = false, MindReprogrammer = false, ProgrammerReady = false }.AnySwitch, "全關（1.8.0 起連心智重編程器，連模組編程器的 ✓）：不畫");

            // 箱子
            var b = new BoxSummary();
            b.Add(new ItemStatus(NoIcon, false, false, true));
            Eq((b.Machines, b.Ready, b.Done, b.Others), (1, 1, 0, 0), "箱子：就緒的高級增壓器算一台機器、Ready 1");
            b.AddOther(MachineLogic.OtherStatus(OtherKind.DisposableTurbo, new OtherFacts { Owned = true }));
            Eq((b.Machines, b.Ready, b.Others), (1, 2, 1), "箱子：一次性的算 Others、Ready 再加 1");
            Eq(b.ToString(), "警告 0、閒置 0、空機器 0、完成 0、就緒 2（1 台、其他 1 個）", "箱子：全店核對的描述多就緒與其他");
            var c = b;
            c.AddOther(default);
            Check(!c.Equals(b), "箱子：只差 Others 也算不一樣（全店核對分得出來）");
            var d = new BoxSummary();
            d.Add(default);
            var d2 = new BoxSummary();
            d2.Add(new ItemStatus(NoIcon, false, false, true));
            Check(!d.Equals(d2), "箱子：只差 Ready 也算不一樣");
            string Drawn(IconSettings cfg, BoxSummary box) => cfg.Visible(cfg.BoxStatus(box)).ToString();
            Eq(new IconSettings().BoxStatus(b).ToString(), "就緒", "箱子：換算完的增壓器 ✓ 帶 Ready 的記號（不併進 Done）");
            Eq(Drawn(new IconSettings(), b), "完成", "箱子：有就緒的增壓器 → 畫 ✓");
            Eq(Drawn(noTurbo, b), "無", "箱子：增壓器就緒圖示關掉 → 不畫");
            Eq(Drawn(new IconSettings { Done = false }, b), "完成", "箱子：顯示完成圖示關掉、增壓器開著 → 照樣 ✓（Runner 再過 Visible 也不會拿掉）");
            Eq(Drawn(new IconSettings { Containers = ContainerIconMode.WarningAndIdle }, b), "無", "箱子：警告和閒置 → 沒有 ✓");
            // 收著沒電池、沒就緒的高級增壓器的機器區：預設不亮
            var bay = new BoxSummary();
            bay.Add(Raw(false, true, true));
            Eq(Drawn(new IconSettings(), bay), "無", "機器區裡沒電池的增壓器：預設不亮（空機器的 💤）");
            Eq(Drawn(all, bay), "閒置", "閒置選全部：💤");

            // 每種組合：下拉 4 × 開關（警告、閒置、完成、增壓器）16 × 箱子裡有沒有（⚠、💤、✓、就緒）16＝1024；預期另外寫
            int n = 0;
            foreach (ContainerIconMode mode in Enum.GetValues(typeof(ContainerIconMode)))
                for (int sw = 0; sw < 16; sw++)
                    for (int has = 0; has < 16; has++)
                    {
                        bool sW = (sw & 8) != 0, sI = (sw & 4) != 0, sD = (sw & 2) != 0, sT = (sw & 1) != 0;
                        bool hW = (has & 8) != 0, hI = (has & 4) != 0, hD = (has & 2) != 0, hT = (has & 1) != 0;
                        var box = new BoxSummary();
                        if (hW) box.Add(new ItemStatus(Warn, false));
                        if (hI) box.Add(new ItemStatus(Idle, false));
                        if (hD) box.Add(new ItemStatus(NoIcon, true));
                        if (hT) box.AddOther(new ItemStatus(NoIcon, false, false, true));
                        string allowed = mode switch { ContainerIconMode.Off => "", ContainerIconMode.WarningOnly => "W", ContainerIconMode.WarningAndIdle => "WI", _ => "WID" };
                        string first = hW && sW && allowed.Contains('W') ? "警告" : !(hW && sW) && hI && sI && allowed.Contains('I') ? "閒置" : null;
                        bool done = (hD && sD || hT && sT) && allowed.Contains('D');
                        string expected = first == null ? (done ? "完成" : "無") : done ? first + "＋完成" : first;
                        var cfg = new IconSettings { Warning = sW, Idle = IdleOf(sI), Done = sD, TurboReady = sT, Containers = mode, MindReprogrammer = false, ProgrammerReady = false };
                        var got = cfg.BoxStatus(box);
                        string where = $"{mode}、開關（警告 {sW}、閒置 {sI}、完成 {sD}、增壓器 {sT}）、裡面（⚠ {hW}、💤 {hI}、✓ {hD}、就緒 {hT}）";
                        // Runner 照樣再過一次 Visible：畫出來的照預期
                        Eq(cfg.Visible(got).ToString(), expected, $"箱子：{where}");
                        Check(got.Done == (hD && sD && allowed.Contains('D')) && got.Ready == (hT && sT && allowed.Contains('D')) && !cfg.Visible(got).Ready,
                            $"箱子：換算完 ✓ 各自帶來源的記號、畫的時候合成一個（{where}）");
                        n++;
                    }
            Eq(n, 1024, "箱子：增壓器的組合一共 1024 種");
            // 要不要查：下拉 4 × 開關 16
            int shows = 0;
            var samples = new List<BoxSummary>();
            foreach (var (w, i, dd, t) in new[] { (true, false, false, false), (false, true, false, false), (false, false, true, false), (false, false, false, true), (true, true, true, true) })
            {
                var s = new BoxSummary();
                if (w) s.Add(new ItemStatus(Warn, false));
                if (i) s.Add(new ItemStatus(Idle, false));
                if (dd) s.Add(new ItemStatus(NoIcon, true));
                if (t) s.AddOther(new ItemStatus(NoIcon, false, false, true));
                samples.Add(s);
            }
            foreach (ContainerIconMode mode in Enum.GetValues(typeof(ContainerIconMode)))
                for (int sw = 0; sw < 16; sw++)
                {
                    bool sW = (sw & 8) != 0, sI = (sw & 4) != 0, sD = (sw & 2) != 0, sT = (sw & 1) != 0;
                    bool expected = mode switch
                    {
                        ContainerIconMode.Off => false,
                        ContainerIconMode.WarningOnly => sW,
                        ContainerIconMode.WarningAndIdle => sW || sI,
                        _ => sW || sI || sD || sT,
                    };
                    var cfg = new IconSettings { Warning = sW, Idle = IdleOf(sI), Done = sD, TurboReady = sT, Containers = mode, MindReprogrammer = false, ProgrammerReady = false };
                    string where = $"{mode}、開關（警告 {sW}、閒置 {sI}、完成 {sD}、增壓器 {sT}）";
                    Eq(cfg.ShowsContainers, expected, $"箱子：要不要查（{where}）");
                    bool anyDrawn = samples.Any(s => !cfg.BoxStatus(s).Equals(default(ItemStatus)));
                    Eq(anyDrawn, cfg.ShowsContainers, $"箱子：不查的組合一定畫不出來、要查的至少一種畫得出來（{where}）");
                    if (expected) shows++;
                }
            Eq(shows, 0 + 8 + 12 + 15, "箱子：要查的組合一共 35 種（只有警告 8、警告和閒置 12、全部 15）");
        }

        /// <summary>藥瓶與種子包還剩幾個。</summary>
        static void ItemsLeft230()
        {
            foreach (var id in new[] { "water_tablet_container", "nutrient_tablet_container", "nutrifruit_seed_packet", "water_test_container" })
                Check(SmallContainers.IsCounted(id), $"{id} 寫還剩幾個");
            foreach (var id in new[] { "beerCase", "water_tablet", "nutrifruit_seed", "toolbox", "storage_bay", "", null })
                Check(!SmallContainers.IsCounted(id), $"{id ?? "null"} 不寫（照 identifier 的白名單）");
            Check(SmallContainers.SkipsSpent("water_test_container") && !SmallContainers.SkipsSpent("water_tablet_container") && !SmallContainers.SkipsSpent("nutrifruit_seed_packet"),
                "只有試劑盒扣掉用過的（IS_SPENT）");
            // 滿的時候放得下幾個（審查抓到的：試劑盒的視窗 10×2＝20 格，試紙 1×2，滿的是 10 張）
            Eq(SmallContainers.Capacity("water_test_container", 20), 10, "試劑盒：20 格 → 10 張");
            Eq(SmallContainers.Capacity("water_tablet_container", 9), 9, "一瓶淨水錠：1×9 → 9");
            Eq(SmallContainers.Capacity("nutrient_tablet_container", 9), 9, "水培營養片藥瓶：1×9 → 9");
            Eq(SmallContainers.Capacity("nutrifruit_seed_packet", 9), 9, "一包營養果種子：3×3 → 9");            var cases = new (int left, int cap, string text, LineColor color)[]
            {
                (5, 9, "5/9", LineColor.White), (9, 9, "9/9", LineColor.White), (0, 9, "0/9", LineColor.Red), (1, 9, "1/9", LineColor.White),
                (10, 10, "10/10", LineColor.White), (5, 10, "5/10", LineColor.White), (0, 10, "0/10", LineColor.Red), (-2, 9, "0/9", LineColor.Red),
            };
            foreach (var (left, cap, text, color) in cases)
            {
                var l = Rules.ItemsLeftLine(left, cap);
                Check(l.HasValue, $"{left}/{cap} 有那行");
                if (!l.HasValue) continue;
                Eq(l.Value.Text, text, $"{left}/{cap} 的字");
                Eq(l.Value.Color, color, $"{left}/{cap} 的顏色（空的紅字）");
                Check(l.Value.Prefix == null && l.Value.Short == l.Value.Text && !l.Value.Wraps, $"{left}/{cap}：沒有前綴、長短一樣、不換行");
            }
            Check(!Rules.ItemsLeftLine(0, 0).HasValue && !Rules.ItemsLeftLine(3, -1).HasValue, "格數 0 以下：不畫");
            Check(new Display().ItemsLeft && !Display.AllOff().ItemsLeft, "Display：還剩幾個預設開、全關的關");
            // 一格寬的瓶子也放得下：不觸發換短、拆兩行
            Eq(Rules.ChooseForm(new List<Line> { Rules.ItemsLeftLine(5, 9).Value }, 1f, s => s.Length), LabelForm.Normal, "5/9 放不下也不換短、不拆");
        }

        /// <summary>DNA 資料碟：特性那行的顏色與換行、次數那行、兩個開關、空白碟不畫。</summary>
        static void DnaDisk238()
        {
            Eq(Join(Rules.DnaLines(EnL, "Hardy", false, 3, All)), "Hardy / Uses 3", "英文：特性＋Uses 3");
            Eq(Join(Rules.DnaLines(En, "Hardy", false, 3, All)), "Hardy / U 3", "短前綴：U 3");
            Eq(Join(Rules.DnaLines(HantL, "生命力頑強", false, 3, All)), "生命力頑強 / 剩餘 3", "繁中：剩餘 3");
            Eq(Join(Rules.DnaLines(HansL, "生命力顽强", false, 3, All)), "生命力顽强 / 剩余 3", "簡中：剩余 3");
            var lines = Rules.DnaLines(EnL, "Hardy", false, 3, All);
            Eq(lines[0].Color, LineColor.GameGreen, "其他特性：遊戲提示框的綠");
            Check(lines[0].Wraps && lines[0].Prefix == null && !lines[0].IsName, "特性那行：換行、沒有前綴、不是名稱行");
            Check(!lines[1].Wraps && lines[1].Prefix != null && lines[1].Color == LineColor.White, "次數那行：使用次數的前綴、白字、不換行");
            Eq(Rules.DnaLines(EnL, "Frail", true, 1, All)[0].Color, LineColor.GameRed, "負面特性：遊戲提示框的紅");
            Eq(Join(Rules.DnaLines(EnL, "Frail", true, 1, All)), "Frail / Uses 1", "剩 1 也寫");
            Eq(Join(Rules.DnaLines(EnL, "Frail", true, 0, All)), "Frail / Uses 1", "次數照遊戲 Math.Max(1, …)：0 寫 1、不會紅");
            Eq(Join(Rules.DnaLines(EnL, "Hardy", false, 12, All)), "Hardy / Uses 12", "兩位數");
            Check(Rules.DnaLines(EnL, null, false, 3, All) == null && Rules.DnaLines(EnL, "", false, 3, All) == null, "空白碟、找不到的特性：不畫");
            Eq(Join(Rules.DnaLines(EnL, "Hardy", false, 3, new Display { DnaTrait = false })), "Uses 3", "特性關掉：只剩次數（次數跟著顯示使用次數）");
            Eq(Join(Rules.DnaLines(EnL, "Hardy", false, 3, new Display { UseCount = false })), "Hardy", "使用次數關掉：只剩特性");
            Eq(Rules.DnaLines(EnL, "Hardy", false, 3, new Display { DnaTrait = false, UseCount = false }).Count, 0, "兩個都關：沒有行");
            Check(new Display().DnaTrait && !Display.AllOff().DnaTrait, "Display：DNA 資料碟的特性預設開、全關的關");
            // 特性那行不觸發換短、拆兩行（只有次數那行會）
            var dna = Rules.DnaLines(EnL, "Coffee Bean Mush Production", false, 3, All);
            Eq(Rules.ChooseForm(dna, 4f, s => s.Length), LabelForm.Short, "特性那行太長不算：次數那行 Uses 3（6）放不下才換短");
            Eq(Rules.ChooseForm(dna, 7f, s => s.Length), LabelForm.Normal, "Uses 3 放得下：照舊，特性那行另外換行");
            // 遊戲提示框的兩色的值（LabelRenderer）照 RenderHandler.ColorPalette：在 Source160 查
        }

        /// <summary>螢光莓的品質：四種品級 × 未熟／過熟 × 三種寫法的字與顏色、9 種語言照遊戲的字。</summary>
        static void Berry272()
        {
            Eq(string.Join(",", Enum.GetNames(typeof(BerryQualityMode))), "Off,Quality,WineScore", "三選一的名稱（存的名稱、下拉選單的順序）");
            var cases = new (int condition, int variant, string word, string score, LineColor color)[]
            {
                (2, 0, "Small", "+2", LineColor.Green),
                (2, 2, "Small", "+2", LineColor.Green),
                (1, 1, "Normal", "+1", LineColor.White),
                (-1, 0, "Underripe", "0", LineColor.Orange),
                (-1, 1, "Underripe", "0", LineColor.Orange),
                (-1, 2, "Overripe", "0", LineColor.Orange),
                (-1, 3, "Underripe", "0", LineColor.Orange),
                (-2, 2, "Moldy", "-1", LineColor.Red),
            };
            foreach (var (condition, variant, word, score, color) in cases)
            {
                var q = Rules.BerryLine(EnL, condition, variant, BerryQualityMode.Quality);
                var w = Rules.BerryLine(EnL, condition, variant, BerryQualityMode.WineScore);
                Check(q.HasValue && w.HasValue, $"品級 {condition}、圖 {variant}：兩種寫法都有那行");
                if (!q.HasValue || !w.HasValue) continue;
                Eq(q.Value.Text, word, $"品級 {condition}、圖 {variant}：品質的詞");
                Eq(w.Value.Text, score, $"品級 {condition}、圖 {variant}：釀酒加分");
                Eq(q.Value.Color, color, $"品級 {condition}、圖 {variant}：品質的顏色");
                Eq(w.Value.Color, color, $"品級 {condition}、圖 {variant}：釀酒加分的顏色和品質一樣");
                Check(q.Value.Wraps && w.Value.Wraps && q.Value.Prefix == null, $"品級 {condition}：放不下照長名稱換行的規則換、沒有前綴");
                Check(!Rules.BerryLine(EnL, condition, variant, BerryQualityMode.Off).HasValue, $"品級 {condition}：不顯示時沒有那行");
            }
            foreach (int bad in new[] { 0, 3, -3, 99 })
                Check(!Rules.BerryLine(EnL, bad, 0, BerryQualityMode.Quality).HasValue && !Rules.BerryLine(EnL, bad, 0, BerryQualityMode.WineScore).HasValue,
                    $"認不得的品級 {bad}：不畫");
            Eq(Rules.BerryLine(HantL, -1, 2, BerryQualityMode.Quality).Value.Text, "過熟", "繁中：過熟（手寫繁中）");
            Eq(Rules.BerryLine(Hant, 2, 0, BerryQualityMode.Quality).Value.Text, "較小", "短前綴的那份也一樣（沒有前綴）");
            Check(new Display().BerryQuality == BerryQualityMode.Quality && Display.AllOff().BerryQuality == BerryQualityMode.Off, "Display：品質預設、全關的不顯示");

            // 9 種語言的五個詞：照遊戲 UI.json（book_wine_p3_s4、s1、s2、s3；過熟從 book_wine_p2_body3 抽），長短兩份一樣
            var words = new (string lang, string small, string normal, string under, string over, string moldy)[]
            {
                ("en", "Small", "Normal", "Underripe", "Overripe", "Moldy"),
                ("zh", "较小", "正常", "未熟", "过熟", "发霉"),
                ("zh-Hant", "較小", "正常", "未熟", "過熟", "發黴"),
                ("ru", "Маленькая", "Нормальная", "Недозревшая", "Перезревшая", "Заплесневелая"),
                ("de", "Klein", "Normal", "Unreif", "Überreif", "Schimmlig"),
                ("ja", "小さい", "通常", "熟していない", "熟しすぎた", "カビあり"),
                ("fr", "Petits grains", "Normale", "Cueillie trop tôt", "Trop mûre", "Partiellement moisie"),
                ("es", "Pequeña", "Normal", "Verde", "Demasiado madura", "Picada"),
                ("pl", "Małe", "Normalne", "Niedojrzałe", "Przejrzałe", "Spleśniałe"),
            };
            foreach (var (lang, small, normal, under, over, moldy) in words)
            {
                var s = LangStrings.For(lang);
                Eq(string.Join("／", s.BerrySmall, s.BerryNormal, s.BerryUnderripe, s.BerryOverripe, s.BerryMoldy),
                    string.Join("／", small, normal, under, over, moldy), $"{lang} 螢光莓的五個詞照遊戲的字");
                Eq(string.Join("／", s.Short.BerrySmall, s.Short.BerryOverripe), string.Join("／", small, over), $"{lang} 短前綴的那份一樣");
                Eq(new[] { s.BerrySmall, s.BerryNormal, s.BerryUnderripe, s.BerryOverripe, s.BerryMoldy }.Distinct().Count(), 5, $"{lang} 五個詞不重複");
            }
            Loc.Use(Lang.En);
            LangStrings.For(Lang.En);
        }

        /// <summary>酒的價值：釀好、難以下嚥、發酵中的天數、空瓶，與預估價值的字。</summary>
        static void Wine276()
        {
            WineInfo Finished(long v, bool has = true) => new WineInfo { State = Rules.WineFinished, Value = v, HasValue = has };
            WineInfo Fermenting(int rem, int power, bool score = true) => new WineInfo { State = Rules.WineFermenting, Remaining = rem, YeastPower = power, HasScore = score };
            Eq(Rules.ValueText(175), "175" + Rules.CreditIcon, "預估價值：數字後面緊接信用點圖示");
            Eq(Rules.ValueText(0), "0" + Rules.CreditIcon, "0 照寫");
            var good = Rules.WineLine(EnL, Finished(175));
            Check(good.HasValue && good.Value.Text == "175" + Rules.CreditIcon && good.Value.Color == LineColor.White && good.Value.Kind == LineKind.Rich && good.Value.Prefix == null,
                "釀好：175₡、白字、打開格式標籤、沒有前綴");
            var zero = Rules.WineLine(EnL, Finished(0));
            Check(zero.HasValue && zero.Value.Text == "0" + Rules.CreditIcon && zero.Value.Color == LineColor.Red, "難以下嚥：0₡ 紅字");
            Eq(Rules.WineLine(EnL, Finished(44)).Value.Text, "44" + Rules.CreditIcon, "陰光莓果釀照寫");
            Eq(Rules.WineLine(EnL, Finished(1234)).Value.Text, "1234" + Rules.CreditIcon, "陳化多天的照寫，不寫天數");
            Check(!Rules.WineLine(EnL, Finished(175, false)).HasValue, "讀不到價值（不在遊戲裡）：不寫");
            // 發酵中：照遊戲提示框的剩 N 天
            var days = new (int rem, int power, long d)[] { (4, 1, 4), (4, 2, 2), (5, 2, 3), (1, 1, 1), (4, 0, 4), (4, -1, 4), (0, 1, 1), (-2, 1, 1), (12, 5, 3) };
            foreach (var (rem, power, d) in days)
                Eq(Rules.WineDays(rem, power), d, $"發酵剩 {rem}、酵母 {power}：{d} 天");
            Eq(Rules.WineLine(EnL, Fermenting(4, 1)).Value.Text, "4 days", "發酵中：4 days");
            Eq(Rules.WineLine(EnL, Fermenting(1, 1)).Value.Text, "1 day", "發酵中：1 day（今晚釀好）");
            Eq(Rules.WineLine(HantL, Fermenting(3, 1)).Value.Text, "剩3天", "繁中：剩3天");
            var ferm = Rules.WineLine(EnL, Fermenting(4, 1)).Value;
            Check(ferm.Short == "4d" && ferm.Color == LineColor.White && ferm.Kind == LineKind.Normal, "發酵中：短的 4d、白字（不寫價值）");
            Check(!Rules.WineLine(EnL, Fermenting(4, 1, false)).HasValue, "沒有酒的分數（遊戲提示框也不寫）：不寫");
            Check(!Rules.WineLine(EnL, new WineInfo { State = 0, Value = 100, HasValue = true }).HasValue, "空瓶：不畫");
            Check(!Rules.WineLine(EnL, new WineInfo { State = 3 }).HasValue && !Rules.WineLine(EnL, null).HasValue, "認不得的狀態、null：不畫");
            Check(new Display().WineValue && !Display.AllOff().WineValue, "Display：酒的價值預設開、全關的關");
            // 發酵中的天數是長短不同的行：放不下時換短
            Eq(Rules.ChooseForm(new List<Line> { ferm }, 3f, s => s.Length), LabelForm.Short, "發酵中放不下：換短");
        }

        /// <summary>資訊框行的換行（Line.Wraps）。</summary>
        static void WrapLines239()
        {
            Func<string, bool, float> len = (s, rich) => s.Length;
            var trait = Line.Wrapping("Produktion von Traumkappenbrei", LineColor.GameGreen);
            var uses = Line.Prefixed("Uses", "U", "3");
            var rows = new List<Line> { trait, uses };
            var wrapped = Rules.WithWrappedLines(rows, 12f, len);
            Eq(string.Join("|", wrapped.Select(l => l.Text)), "Produktion|von|Traumkappenb|rei|Uses 3", "德文的長特性：從空白斷、太長的詞從中間斷，次數那行照舊");
            Check(wrapped.Take(4).All(l => l.Color == LineColor.GameGreen && !l.Wraps && l.Prefix == null), "斷好的每一段：同一個顏色、不再換、沒有前綴");
            Check(wrapped[4].Prefix == "U" && wrapped[4].Text == "Uses 3", "其他行原封不動");
            Check(ReferenceEquals(Rules.WithWrappedLines(rows, 40f, len), rows), "放得下：直接回原本的清單（不配置）");
            var noWrap = new List<Line> { new Line("Produktion von Traumkappenbrei"), uses };
            Check(ReferenceEquals(Rules.WithWrappedLines(noWrap, 5f, len), noWrap), "沒有要換的行：不換（一般的行照舊伸出去）");
            Eq(string.Join("|", Rules.WithWrappedLines(new List<Line> { uses, Line.Wrapping("產出咖啡豆糊", LineColor.GameGreen) }, 4f, len).Select(l => l.Text)),
                "Uses 3|產出咖啡|豆糊", "中文逐字斷、排在原本那行的位置");
            Eq(Rules.WithWrappedLines(new List<Line> { trait }, 30f, len).Count, 1, "剛好等寬：一行");
            // 名稱行不歸它（名稱另外照 WithWrappedName）
            var name = new Line("A very long custom name", LineColor.Name);
            Eq(Rules.WithWrappedLines(new List<Line> { name }, 4f, len).Count, 1, "名稱行不在這裡換");
            // 有格式標籤的行照打開的狀態量
            var rich = Line.Wrapping("<sprite name=\"c\"> long long", LineColor.White, LineKind.Rich);
            Func<string, bool, float> richLen = (s, r) => r ? 1f : s.Length;
            Eq(Rules.WithWrappedLines(new List<Line> { rich }, 5f, richLen).Count, 1, "Rich 的行照打開格式標籤量（量到的是圖示的寬）");
            // 有沒有要換的行
            Check(Rules.HasWrappingLine(rows) && !Rules.HasWrappingLine(noWrap) && !Rules.HasWrappingLine(new List<Line> { name }), "HasWrappingLine");
            // Wraps 跟著 Rows（排法）走
            foreach (LabelForm form in Enum.GetValues(typeof(LabelForm)))
                Check(Rules.Rows(rows, form)[0].Wraps, $"{form}：Rows 排好的特性那行照舊要換");
            Check(trait.WithText("x").Wraps && !trait.Piece("x").Wraps, "WithText 帶著 Wraps、Piece 不帶");
            Check(!new Line("x").Wraps && !Line.Of("x", LineColor.White, LineKind.Rich).Wraps && !Line.Prefixed("a", "b", "c").Wraps, "其他行預設不換");
        }

        /// <summary>5 個新設定：分頁、順序、種類、預設、讀寫來回、缺 key、壞值、搬法、恢復一頁。</summary>
        static void Settings160()
        {
            var turbo = SettingDefs.ShowTurboReadyIcon;
            // 決定 366：和在箱子上顯示機器圖示一起搬到機器頁；決定 486 搬到「顯示反應爐」下面，key 照舊
            Check(turbo.IsChoice && turbo.NameOf(turbo.Default) == "All" && turbo.Page == SettingPage.Machines && turbo.Key == "ShowTurboReadyIcon",
                "增壓器就緒圖示：決定 559 起三選一、預設全部（1.6.0～1.8.1 是開關、預設開）、機器頁");
            Eq(turbo.Index, SettingDefs.ShowReactor.Index + 1, "排在顯示反應爐下面");
            Eq(SettingDefs.ShowModuleProgrammer.Index, turbo.Index + 1, "後面接顯示模組編程器");
            Eq(SettingDefs.ShowMindReprogrammer.Index, turbo.Index + 2, "再接顯示心智重編程器");
            var left = SettingDefs.ShowItemsLeft;
            Check(left.IsToggle && left.Default == 1 && left.Page == SettingPage.Items && left.Key == "ShowItemsLeft", "還剩幾個：開關、預設開、物品頁");
            Eq(left.Index, SettingDefs.ShowUseCount.Index + 1, "排在顯示使用次數後面");
            Eq(SettingDefs.ShowRuinedMachineStatus.Index, left.Index + 1, "後面接顯示報廢機器狀態");
            Eq(SettingDefs.ShowDurability.Index, left.Index + 2, "再後面是耐久度");
            var dna = SettingDefs.ShowDnaTrait;
            Check(dna.IsToggle && dna.Default == 1 && dna.Page == SettingPage.Items && dna.Key == "ShowDnaTrait", "DNA 資料碟的特性：開關、預設開、物品頁");
            Eq(dna.Index, SettingDefs.ShowSpecialModuleNames.Index + 2, "排在特殊模組名稱後面（之前是模組加成；1.12.0 第二段起中間隔著顯示密碼解序器晶片種類）");
            var berry = SettingDefs.ShowBerryQuality;
            Check(berry.IsChoice && berry.Page == SettingPage.Items && berry.Key == "ShowBerryQuality" && berry.NameOf(berry.Default) == "Quality", "螢光莓的品質：三選一、預設品質、物品頁");
            Eq(berry.Index, dna.Index + 1, "排在 DNA 資料碟後面");
            var wine = SettingDefs.ShowWineValue;
            Check(wine.IsToggle && wine.Default == 1 && wine.Page == SettingPage.Items && wine.Key == "ShowWineValue", "酒的價值：開關、預設開、物品頁");
            Eq(wine.Index, berry.Index + 1, "排在螢光莓後面（物品頁最後）");
            Eq(SettingDefs.All.Last(d => d.Page == SettingPage.Items).Key, "ShowCassetteHaveOne", "物品頁最後是顯示音樂卡帶的「已有」（把心智重編程器搬到機器頁；1.6.0 時是酒的價值）");
            Eq(SettingDefs.All.Count(d => d.Page == SettingPage.Items), 19, "物品頁 19 個（1.14.0 加模組的字；加特殊模組名稱，1.8.0 第 ② 段加三個，加顯示報廢機器狀態，1.12.0 第二段加兩個，1.13.0 第二段加顯示哪些模組效果；頁區固定 9 列高、超過的捲動）");
            // 分頁數與 window.tab：第 ② 段加動物頁變 9 頁、0～8（Part160Fish 的 AnimalSettings 測）
            var news = new[] { turbo, left, dna, berry, wine };
            foreach (var d in news) Check(!SettingDefs.AffectsSnapshot(d), $"{d.Key} 不影響全店快照（箱子表存原始台數，畫的時候才換算）");

            // 讀：沒寫（1.5.0 的 settings.json、舊的 ModConfig）用預設、不記問題
            var problems = new List<string>();
            var v = SettingValues.Parse(new Dictionary<string, string> { ["ShowUseCount"] = "false" }, problems);
            foreach (var d in news) Eq(v.Get(d), d.Default, $"沒寫 {d.Key}：預設");
            Eq(problems.Count, 0, "沒寫不算問題");
            var notes = new List<string>();
            var old = SettingValues.FromOldConfig(new Dictionary<string, string> { ["ShowUseCount"] = "false", ["ShowTurboReadyIcon"] = "", ["ShowBerryQuality"] = "" }, problems, notes);
            foreach (var d in news) Eq(old.Get(d), d.Default, $"舊的 ModConfig 搬過來：{d.Key} 用預設");
            Check(problems.Count == 0 && notes.Count == 0, "舊的 ModConfig 沒有這幾個 key：不記問題、不記轉換");
            // 讀寫來回
            var raw = new Dictionary<string, string>
            {
                ["ShowTurboReadyIcon"] = "false", ["ShowItemsLeft"] = "False", ["ShowDnaTrait"] = " false ", ["ShowBerryQuality"] = "winescore", ["ShowWineValue"] = "false",
            };
            v = SettingValues.Parse(raw, problems);
            Check(problems.Count == 0 && !v.On(turbo) && !v.On(left) && !v.On(dna) && !v.On(wine) && (BerryQualityMode)v.Get(berry) == BerryQualityMode.WineScore,
                "讀得懂關掉的值與不分大小寫的選項");
            var written = v.Entries().ToDictionary(e => e.key, e => e.kind == SettingKind.Toggle ? (e.value != 0 ? "true" : "false") : e.name);
            Eq(written["ShowBerryQuality"], "WineScore", "寫出去的是選項的名稱");
            var back = SettingValues.Parse(written, problems);
            foreach (var d in news) Eq(back.Get(d), v.Get(d), $"{d.Key} 寫出讀回一樣");
            foreach (var name in new[] { "Off", "Quality", "WineScore" })
            {
                problems.Clear();
                var x = SettingValues.Parse(new Dictionary<string, string> { ["ShowBerryQuality"] = name }, problems);
                Check(problems.Count == 0 && berry.NameOf(x.Get(berry)) == name, $"ShowBerryQuality 讀得懂 {name}");
            }
            // 壞值：退回預設、記一行
            problems.Clear();
            var bad = SettingValues.Parse(new Dictionary<string, string> { ["ShowBerryQuality"] = "1", ["ShowItemsLeft"] = "maybe", ["ShowBerryQuality2"] = "x" }, problems);
            Check((BerryQualityMode)bad.Get(berry) == BerryQualityMode.Quality && bad.On(left), "壞值退回預設（選項不收數字）");
            Eq(string.Join("、", problems), "ShowItemsLeft＝maybe、ShowBerryQuality＝1", "壞值各記一行（照設定的順序）");
            // 恢復一頁
            var r = new SettingValues();
            r.Set(turbo, 0);
            r.Set(left, 0);
            r.Set(berry, (int)BerryQualityMode.Off);
            Eq(r.ResetPage(SettingPage.Items), 2, "恢復物品頁：還剩幾個、螢光莓回到預設");
            Check(!r.On(turbo), "恢復物品頁不動機器頁");
            Eq(r.ResetPage(SettingPage.Icons), 0, "恢復狀態圖示頁：增壓器就緒圖示不在這頁了");
            Check(!r.On(turbo), "恢復狀態圖示頁不動增壓器就緒圖示");
            Eq(r.ResetPage(SettingPage.Machines), 1, "恢復機器頁：增壓器就緒圖示回到開（「恢復預設」跟著它所在的頁）");
            Check(r.PageIsDefault(SettingPage.Items) && r.PageIsDefault(SettingPage.Machines), "兩頁都回到預設");
        }

        /// <summary>由 AI 從英文定稿翻的 6 種語言（1.6.0 第 ⑤ 段翻好）。</summary>
        static readonly string[] Translated6 = { "ru", "de", "ja", "fr", "es", "pl" };

        /// <summary>
        /// 1.6.0 的新字在 6 種語言翻好了（第 ⑤ 段）：值和英文不一樣（表示翻了）、佔位符 {0}、{1}… 的集合和英文一樣、行數和英文一樣（說明的換行照英文分）。
        /// 不寫死譯文（翻譯會再改），只看規則。例外：info_prefix_hp 每種語言都是 HP（定案）；info_gene_* 是一兩個字母的縮寫、可能剛好和英文同字
        /// （I、F、L），這兩類不比「和英文不一樣」（縮寫另有 7 個互不相同、不含空白、不撞 HP 與熱度短前綴的檢查，在 RatStrings）。
        /// </summary>
        /// <summary>
        /// 那個語言本來就和英文同字的（主線核對過遊戲字串表）：法文的老鼠遊戲自己就寫 Rats（NewGame/rancher_gear2）；
        /// 西文零件的短前綴也是 P（遊戲的 piezas，mech_deconstructor_tooltip_capacity）。
        /// </summary>
        // de 的通用鑰匙卡照遊戲德文的卡名用 Keycard（Einweg-Keycard），和英文同字
        static readonly (string lang, string key)[] SameAsEnglish = { ("fr", "ui_tab_rats"), ("es", "info_prefix_parts_short"), ("de", "info_ruined_card_generic") };

        static void CheckTranslated(Dictionary<string, Dictionary<string, string>> csvs, string key, string en)
        {
            string Holders(string v) => string.Join(",", Regex.Matches(v, @"\{\d+\}").Cast<Match>().Select(m => m.Value).Distinct().OrderBy(x => x, StringComparer.Ordinal));
            foreach (var l in Translated6)
            {
                if (!csvs[l].TryGetValue(key, out var v)) { Check(false, $"{l} 有 {key}"); continue; }
                if (key == "info_prefix_hp") Eq(v, "HP", $"{l} info_prefix_hp 每種語言都是 HP");
                else if (SameAsEnglish.Contains((l, key))) Check(v == en, $"{l} {key} 本來就和英文同字");
                else if (!key.StartsWith("info_gene_", StringComparison.Ordinal)) Check(v != en, $"{l} {key} 翻好了（和英文不一樣）");
                Eq(Holders(v), Holders(en), $"{l} {key} 的佔位符集合和英文一樣");
                Eq(v.Split('\n').Length, en.Split('\n').Length, $"{l} {key} 的行數和英文一樣");
            }
        }

        /// <summary>說明裡選項那一行的分隔：中文與日文用全形的＝，其他用 " = "（和 Program.cs 的下拉說明檢查一樣）。</summary>
        static string OptionSep(string lang) => lang.StartsWith("zh", StringComparison.Ordinal) || lang == "ja" ? "＝" : " = ";

        /// <summary>新設定的名稱與說明：en、zh、zh-Hant 照定稿，6 種語言翻好了，9 種語言填得進去、例子和資訊框畫的字一樣。</summary>
        static void Tips160()
        {
            var finals = new (string key, string en, string zh, string hant)[]
            {
                ("cfg_turbo_ready_icon", "Show Turbo Booster ready icon", "显示涡轮增压器就绪图标", "顯示渦輪增壓器就緒圖示"),
                ("cfg_turbo_ready_icon_tip",
                    // 決定 368：最後加「要打開狀態圖示」（搬到機器頁以後看不出它跟著狀態圖示）
                    "Show a check mark on Turbo Boosters that are ready to use: Advanced and Hypertech ones when their status is Ready. Disposable ones have no status; with All they always show it, and so do boxes holding them (needs Status icons).",
                    "涡轮增压器可以使用时显示对勾：高级、超科技涡轮增压器在状态是“就绪”时显示；一次性涡轮增压器没有状态，选“全部”时一直显示，放着它的箱子也一样（要打开“状态图标”）。",
                    "渦輪增壓器可以使用時顯示勾號：高級、超科技渦輪增壓器在狀態是「就緒」時顯示；一次性渦輪增壓器沒有狀態，選「全部」時一直顯示，放著它的箱子也一樣（要打開「狀態圖示」）。"),
                ("cfg_items_left", "Show how many are left", "显示还剩几个", "顯示還剩幾個"),
                // 決定 534：加上壓塊與報廢機器（2026-12-12）；決定 563 拿掉報廢機器（另開「顯示報廢機器狀態」）、加上壓塊機
                ("cfg_items_left_tip",
                    "Show how many are left in small containers such as a Bottle of Water Purification Tablets (for example 5/9), in compacted materials such as Compacted Scrap Metal (12/20), and what is inside a compactor such as a Scrap Compactor (Scrap 25/40).",
                    "显示一瓶净水药片这类小容器里还剩几个（例如 5/9）、废金属压块这类压块里有几份（例如 12/20），以及废料压块机这类压块机里放了什么（例如 废金属 25/40）。",
                    "顯示一瓶淨水錠這類小容器裡還剩幾個（例如 5/9）、廢金屬壓塊這類壓塊裡有幾份（例如 12/20），以及廢料壓塊機這類壓塊機裡放了什麼（例如 廢金屬 25/40）。"),
                ("cfg_dna_trait", "Show DNA Data Disk traits", "显示DNA数据盘的特性", "顯示DNA資料碟的特性"),
                ("cfg_dna_trait_tip", "Show the trait on a DNA Data Disk, for example {0}.", "显示DNA数据盘上的特性，例如{0}。", "顯示DNA資料碟上的特性，例如{0}。"),
                ("cfg_berry_quality", "Show BloomBerry quality", "显示荧光莓的品质", "顯示螢光莓的品質"),
                ("cfg_berry_quality_tip",
                    "Show each BloomBerry's quality.\nOff = don't show\nQuality = the words from the Fermenting Guide, for example {0}\nWine score = how much it adds to the wine, from +2 to -1",
                    "显示每颗荧光莓的品质。\n不显示＝不显示\n品质＝发酵指南里的说法，例如{0}\n酿酒加分＝对酒的加分，+2 到 -1",
                    "顯示每顆螢光莓的品質。\n不顯示＝不顯示\n品質＝發酵指南裡的說法，例如{0}\n釀酒加分＝對酒的加分，+2 到 -1"),
                ("opt_berry_quality", "Quality", "品质", "品質"),
                ("opt_berry_wine_score", "Wine score", "酿酒加分", "釀酒加分"),
                ("cfg_wine_value", "Show wine value", "显示酒的价值", "顯示酒的價值"),
                ("cfg_wine_value_tip", "Show the estimated value of finished wine, for example {0}, and how many days a fermenting wine still needs.",
                    "显示酿好的酒的预估价值，例如{0}；发酵中的酒显示还要几天。", "顯示釀好的酒的預估價值，例如{0}；發酵中的酒顯示還要幾天。"),
            };
            string locDir = Loc.LocalizationDir;
            var langs = new[] { "en", "zh", "zh-Hant", "ru", "de", "ja", "fr", "es", "pl" };
            var csvs = langs.ToDictionary(l => l, l => ReadCsv(Path.Combine(locDir, l + ".csv")));
            foreach (var (key, e, z, h) in finals)
            {
                Eq(csvs["en"].TryGetValue(key, out var ve) ? ve : null, e, $"en {key} 的定稿");
                Eq(csvs["zh"].TryGetValue(key, out var vz) ? vz : null, z, $"zh {key} 的定稿");
                Eq(csvs["zh-Hant"].TryGetValue(key, out var vh) ? vh : null, h, $"zh-Hant {key} 的定稿");
                CheckTranslated(csvs, key, e);
            }

            // 填好的說明：例子和資訊框畫的字一樣、沒有殘留的佔位符（9 種語言）
            var oldExample = Tips.TraitExample;
            try
            {
                foreach (var lang in langs)
                {
                    var s = LangStrings.For(lang);
                    Loc.Use(lang);
                    string fake = "TRAIT-" + lang;
                    Tips.TraitExample = () => fake;
                    var dnaTip = Tips.DnaTrait(s);
                    Check(dnaTip.Contains(fake) && !dnaTip.Contains('{'), $"{lang} DNA 資料碟的說明：{{0}} 是遊戲給的特性名稱");
                    var berryTip = Tips.BerryQuality(s);
                    Check(berryTip.Contains(Rules.BerryLine(s, 2, 0, BerryQualityMode.Quality).Value.Text) && !berryTip.Contains('{'),
                        $"{lang} 螢光莓的說明：例子是資訊框的「較小」");
                    Check(berryTip.Contains("+2") && berryTip.Contains("-1"), $"{lang} 螢光莓的說明：釀酒加分寫 +2 到 -1（ASCII 的負號，和資訊框一樣）");
                    Eq(berryTip.Split('\n').Length, 4, $"{lang} 螢光莓的說明：一句＋三個選項各一行");
                    var wineTip = Tips.WineValue(s);
                    Check(wineTip.Contains(Rules.WineLine(s, new WineInfo { State = Rules.WineFinished, Value = 175, HasValue = true }).Value.Text) && !wineTip.Contains('{'),
                        $"{lang} 酒的說明：例子是資訊框的 175₡");
                    var leftTip = SettingDefs.ShowItemsLeft.Tip(s);
                    Check(leftTip.Contains(Rules.ItemsLeftLine(5, 9).Value.Text), $"{lang} 還剩幾個的說明：例子是資訊框的 5/9");
                    Check(leftTip.Contains(Rules.CompactedLine(12).Text), $"{lang} 還剩幾個的說明：壓塊的例子是資訊框的 12/20");
                    Check(!SettingDefs.ShowTurboReadyIcon.Tip(s).Contains('{'), $"{lang} 增壓器就緒圖示的說明沒有佔位符");
                }
                // 選項那三行用這個語言自己下拉選單上的字（9 種語言）
                foreach (var lang in langs)
                {
                    var s = LangStrings.For(lang);
                    Loc.Use(lang);
                    var rows = Tips.BerryQuality(s).Split('\n');
                    string sep = OptionSep(lang);
                    var labels = SettingDefs.ShowBerryQuality.ChoiceLabels.Select(f => f()).ToArray();
                    Check(rows.Length == 4 && labels.Select((o, i) => rows[i + 1].StartsWith(o + sep)).All(x => x), $"{lang} 螢光莓的說明：選項各一行（{string.Join("／", labels)}）");
                    Eq(labels[0], Loc.Get("opt_dont_show"), $"{lang} 不顯示和顯示純度共用一個字");
                }
                // 遊戲給的特性名稱
                Loc.Use(Lang.ZhHans);
                Tips.TraitExample = () => "生命力顽强";
                Eq(Tips.DnaTrait(HansL), "显示DNA数据盘上的特性，例如生命力顽强。", "zh DNA 資料碟的說明");
                Loc.Use(Lang.En);
                Tips.TraitExample = null;
                Eq(Tips.DnaTrait(EnL), "Show the trait on a DNA Data Disk, for example Hardy.", "沒給遊戲的名稱：用英文的 Hardy");
                Tips.TraitExample = () => null;
                Eq(Tips.DnaTrait(EnL), "Show the trait on a DNA Data Disk, for example Hardy.", "登記裡沒有 hardy：用英文的 Hardy");
                Tips.TraitExample = () => throw new InvalidOperationException("測試");
                Eq(Tips.DnaTrait(EnL), "Show the trait on a DNA Data Disk, for example Hardy.", "取遊戲的名稱出錯：照樣有說明");
                Tips.TraitExample = () => "Hardy";
                Eq(Tips.BerryQuality(EnL), "Show each BloomBerry's quality.\nOff = don't show\nQuality = the words from the Fermenting Guide, for example Small\nWine score = how much it adds to the wine, from +2 to -1",
                    "en 螢光莓的說明（例子是 Small）");
                Eq(Tips.WineValue(EnL), "Show the estimated value of finished wine, for example 175" + Rules.CreditIcon + ", and how many days a fermenting wine still needs.",
                    "en 酒的說明（例子是 175₡）");
                Loc.Use(Lang.ZhHant);
                Eq(Tips.BerryQuality(HantL), "顯示每顆螢光莓的品質。\n不顯示＝不顯示\n品質＝發酵指南裡的說法，例如較小\n釀酒加分＝對酒的加分，+2 到 -1", "zh-Hant 螢光莓的說明");
            }
            finally
            {
                Tips.TraitExample = oldExample;
                Loc.Use(Lang.En);
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>碰 Unity 那一半只讀原始碼查。</summary>
        static void Source160()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Src(string name) => File.ReadAllText(Path.Combine(root, "mod", "src", name));
            string Code(string raw) => Regex.Replace(Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", ""), @"""(?:[^""\\\n]|\\.)*""", @"""""");
            string reader = Src("ItemReader.cs");
            string readerCode = Code(reader);
            // 還剩幾個的格數照一顆佔幾格換算（審查抓到的試劑盒 20 格 → 10 張）
            Check(readerCode.Contains("capacity = SmallContainers.Capacity(item.identifier, capacity);"), "ItemsLeft 照一顆佔幾格換算格數");

            // TagString（照 TagInt）：直接叫遊戲的 ReadTagString（拿掉 Rev13／14 的退路），null 當 ""
            Check(Regex.IsMatch(readerCode, @"internal static string TagString\(GameItem item, string tag\) => item\.ReadTagString\(tag\) \?\? """";"),
                "TagString：直接叫 ReadTagString、null 當空字串（沒有退路）");
            // DNA 資料碟：特性 id 經 TagString、登記查字典；遊戲會配置的 GetDiskUses／GetDiskRank／GetDiskTrait 不叫；displayName 只在快取裡讀
            Check(reader.Contains("var trait = PlantTraitRegistry.Get(TagString(item, DnaTraitTag));") && reader.Contains("const string DnaDiskTag = \"DNA_DISK_TAG\", DnaTraitTag = \"DNA_DISK_TRAIT_STRING\", DnaUsesTag = \"DNA_DISK_USES_INT\";")
                && reader.Contains("int uses = item.IsTag(DnaUsesTag) ? System.Math.Max(1, TagInt(item, DnaUsesTag)) : 1;"), "DNA 資料碟：特性 id 用 TagString、次數照遊戲的規則用 TagInt");
            Check(!Regex.IsMatch(readerCode, @"\bGetDisk(Uses|Rank|Trait)\b"), "DNA 資料碟：不叫遊戲會配置的 GetDiskUses／GetDiskRank／GetDiskTrait");
            Eq(Regex.Matches(readerCode, @"\.displayName\b").Count, 3, "displayName 只在三處讀：特性名稱在 TraitName 的快取裡，認不得的模組效果在 GameEffectName，液體的主成分在 ReadWater（1.12.0，只存遊戲那份字串，認不得的液體才用）");
            Check(readerCode.Contains("MainName = main != null ? main.displayName : null,"), "液體的 displayName 只在 ReadWater 存遊戲那份字串");
            Check(Regex.Matches(readerCode, @"\bname = trait\.displayName;").Count == 1 && Regex.Matches(readerCode, @"\be\.displayName\b").Count == 1,
                "特性的 displayName 只在 TraitName 讀（另一處是模組效果的 e.displayName）");
            Check(reader.Contains("if (!string.Equals(code, _traitNamesCode, System.StringComparison.Ordinal))") && reader.Contains("_traitNames.Clear();"), "特性名稱照語言快取（換語言整份清掉）");
            Check(Src("ItemQuickInfoMod.cs").Contains("Tips.TraitExample = ItemReader.ExampleTraitName;"), "Init：說明的特性例子由遊戲給");
            // 酒：GetCurrentValue 前先看在遊戲裡（StoreStation.Instance 會自己建實例、不會是 null，所以看 PlayerStore.HasInstance）
            int allValues = 0;
            foreach (var f in Directory.GetFiles(Path.Combine(root, "mod", "src"), "*.cs"))
                allValues += Regex.Matches(Code(File.ReadAllText(f)), @"\bGetCurrentValue\b").Count;
            Eq(allValues, 1, "mod 只在一個地方叫 GetCurrentValue");
            Check(Regex.IsMatch(readerCode, @"else if \(w\.State == Rules\.WineFinished && PlayerStore\.HasInstance\)\s*\{\s*w\.Value = item\.GetCurrentValue\(\);\s*w\.HasValue = true;"),
                "酒：釀好、而且在遊戲裡（PlayerStore.HasInstance）才叫 GetCurrentValue");
            Check(reader.Contains("if (ctx.D.WineValue) body = OneLine(Rules.WineLine(ctx.S, ReadWine(item)));"), "酒：開關關掉不讀");
            // 小容器：物品自己的視窗的格子（GetBodyStorage 對它們回 null）、試劑盒扣掉用過的
            string itemsLeft = Body(reader, "static bool ItemsLeft(");
            Check(itemsLeft.Contains("if (window == null || !(window.childElement is GameGridInventory grid)) return false;") && itemsLeft.Contains("if (shape.Get(x, y) == 0) capacity++;")
                && itemsLeft.Contains("!(skipSpent && child.IsTag(SpentTag))") && !itemsLeft.Contains("GetBodyStorage"), "小容器：視窗的格子、數空格、試劑盒扣掉用過的");
            Check(reader.Contains("const string SpentTag = \"IS_SPENT\";"), "用過的試紙是 IS_SPENT");
            Check(reader.Contains("if (ctx.D.ItemsLeft && ItemsLeft(item, out int left, out int capacity)) body = OneLine(Rules.ItemsLeftLine(left, capacity));"), "小容器：開關關掉不讀");
            // 非機器的圖示路線：兩條路與全店快照用同一個判斷
            string readStatus = Body(reader, "internal static ItemStatus ReadStatus(");
            int otherAt = readStatus.IndexOf("var other = OtherKindOf(item);", StringComparison.Ordinal), boxAt = readStatus.IndexOf("if (item.contentWindow != null) return IsRuinedMachine(item) ? default : BoxStatus(item, ctx);", StringComparison.Ordinal);
            Check(otherAt > 0 && boxAt > otherAt, "常駐那條路：非機器的圖示在箱子前面");
            Check(Body(reader, "static List<Line> ReadBody(").Contains("if (other != OtherKind.None) status = OtherStatus(item, other, ctx);"), "完整資訊那條路：非機器的圖示");
            Check(reader.Contains("if (!ctx.Icons || kind == OtherKind.MindReprogrammer && !ctx.MindReprogrammer) return default;")
                && reader.Contains("return MachineLogic.OtherStatus(kind, Facts(item, kind, ctx));") && reader.Contains("return new OtherFacts { Owned = GeneralHelper.IsItemOwned(item) };"),
                "非機器的圖示：狀態圖示關著不讀、一次性增壓器的事實只有擁有權（魚另外讀，Part160Fish）");
            Check(reader.Contains("ctx.BoxMachines = box.MachineSideCount;") && reader.Contains("ctx.BoxAnimals = box.Animals;"),
                "除錯 log 的台數：機器那一邊（含非機器的物品）與動物那一邊分開數");
            string scan = Src("StoreScan.cs");
            Check(scan.Contains("var kind = ItemReader.OtherKindOf(item);") && scan.Contains(": MachineLogic.OtherStatus(kind, ItemReader.Facts(item, kind, ctx));")
                && scan.Contains("sum.AddOther(st, kind == OtherKind.DisposableTurbo);"), "全店快照：非機器的物品算到裝它的箱子（魚另外走 FishReader.BoxStatus，Part160Fish）");
            int boxTicks = scan.IndexOf("if (perf) Lap(t, ref boxTicks);", StringComparison.Ordinal), addOther = scan.IndexOf("sum.AddOther(st, kind == OtherKind.DisposableTurbo);", StringComparison.Ordinal);
            Check(addOther > 0 && boxTicks > addOther, "全店快照：非機器的物品算在箱子那一段的時間裡");
            // 增壓器：儲能與速度用 TagInt、就緒用 IsTag、擁有權另外看
            string rules = Src("MachineRules.cs");
            string readTurbo = Body(rules, "static TurboInfo ReadTurbo(");
            Check(readTurbo.Contains("ItemReader.TagInt(m, MachineTurboBoosterAdv.HYPERTECH_CHARGE_RATE_TAG)") && readTurbo.Contains("Charge = ItemReader.TagInt(m, MachineTurboBoosterAdv.CURRENT_CHARGE_TAG),")
                && readTurbo.Contains("Ready = m.IsTag(MachineTurboBoosterAdv.TURBO_READY_TAG),") && !readTurbo.Contains("GetHypertechChargeRate"), "ReadTurbo：TagInt 與 IsTag，不叫會配置的遊戲方法");
            Check(!Regex.IsMatch(Code(rules), @"GetTagReadonly\(MachineTurboBoosterAdv\.CURRENT_CHARGE_TAG\)"), "高級的儲能不再用 GetTagReadonly 讀");
            Check(rules.Contains("int turbo = turboInfo != null ? turboInfo.Charge : 0;"), "ReadPower：判紅與收支用 ReadTurbo 讀的儲能");
            Check(rules.Contains("facts.TurboReady = turbo.Ready && GeneralHelper.IsItemOwned(m);") && rules.Contains("turbo.RunsTonight = facts.RunsTonight;"), "Read：✓ 看擁有權、天數看今晚會不會跑");
            string read = Body(rules, "internal static MachineInfo Read(GameItem m, ReadContext ctx)");
            int turboAt = read.IndexOf("var turbo = kind == MachineKind.TurboBooster ? ReadTurbo(m) : null;", StringComparison.Ordinal), powerAt = read.IndexOf("var power = ReadPower(m, battery, info, ctx, turbo);", StringComparison.Ordinal);
            Check(turboAt > 0 && powerAt > turboAt, "Read：先讀增壓器再讀電");
            // 設定
            string settings = Src("Settings.cs");
            Check(settings.Contains("ItemsLeft = On(SettingDefs.ShowItemsLeft),") && settings.Contains("DnaTrait = On(SettingDefs.ShowDnaTrait),")
                && settings.Contains("BerryQuality = (BerryQualityMode)Get(SettingDefs.ShowBerryQuality),") && settings.Contains("WineValue = On(SettingDefs.ShowWineValue),"),
                "Settings.ReadDisplay 讀 4 個物品頁的新設定");
            Check(settings.Contains("TurboReady = On(SettingDefs.ShowTurboReadyIcon),") && settings.Contains("|| On(SettingDefs.ShowTurboReadyIcon) || On(SettingDefs.ShowMindReprogrammer) || On(SettingDefs.ShowModuleProgrammer));"),
                "Settings：圖示的設定與 AlwaysIcons 都算增壓器就緒圖示");
            // 顏色：遊戲提示框的 LightGreen、LightRed（RenderHandler.ColorPalette 8035658、12615037）
            string renderer = Src("LabelRenderer.cs");
            Check(renderer.Contains("static readonly Color32 GameGreen = new Color32(122, 157, 74, 255);") && renderer.Contains("static readonly Color32 GameRed = new Color32(192, 125, 125, 255);")
                && renderer.Contains("LineColor.GameGreen => GameGreen,") && renderer.Contains("LineColor.GameRed => GameRed,"), "DNA 資料碟的兩色照遊戲提示框");
            Eq((8035658 >> 16 & 255, 8035658 >> 8 & 255, 8035658 & 255), (122, 157, 74), "LightGreen 8035658 當 RGB 讀是 (122,157,74)");
            Eq((12615037 >> 16 & 255, 12615037 >> 8 & 255, 12615037 & 255), (192, 125, 125), "LightRed 12615037 當 RGB 讀是 (192,125,125)");
            // 換行的行：長名稱換行開著、有那種行才換（建量字的閉包），量法包在小方法裡
            string fillInfo = Body(renderer, "static void FillInfo(");
            Check(fillInfo.Contains("if (measured && style.WrapNames && wraps) rows = WrapInfoLines(layer, rows, itemWidth - 2f * pad, style.Font, style.InfoSize);"),
                "FillInfo：長名稱換行開著、有要換的行才換（往上長）");
            int wrapAt = fillInfo.IndexOf("WrapInfoLines(", StringComparison.Ordinal), nameAt = fillInfo.IndexOf("var rows = Rules.WithWrappedName(", StringComparison.Ordinal),
                pairAt = fillInfo.IndexOf("PairRechargerFor(", StringComparison.Ordinal);
            Check(nameAt > 0 && wrapAt > nameAt && pairAt > wrapAt, "FillInfo：名稱換行 → 資訊行換行 → 兩顆一行");
            Check(Regex.IsMatch(renderer, @"static List<Line> WrapInfoLines\([^)]*\)\s*=>\s*Rules\.WithWrappedLines\(rows, available, \(s, rich\) => MeasureWidth\(layer, s, font, size, rich\)\);"),
                "WrapInfoLines：用資訊框的字級量、Rich 的行打開格式標籤量");
            // 設定視窗的頁區固定 9 列高、超過的頁在捲動區裡捲（取代「照最高的那頁」，最高的那頁只剩沒有捲動區時的退路）
            string ui = Src("SettingsUI.cs"), uiCode = Regex.Replace(Regex.Replace(ui, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", "");
            Check(ui.Contains("const int PageRows = 9;") && ui.Contains("const float PageAreaHeight = PageRows * RowHeight + (PageRows - 1) * Spacing;"),
                "頁區：9 × 列高 ＋ 8 × 間距（和左邊 11 個分頁一樣高；捲軸留的空間照實際的捲軸量，Window358 測）");
            Check(uiCode.Contains("b.BeginScroll(PageAreaHeight);") && uiCode.Contains("_scroll = b.CurrentContainer != null ? b.CurrentContainer.GetComponentInParent<ScrollRect>() : null;"),
                "頁區用框架的捲動區（BeginScroll）");
            string area = Body(uiCode, "static void LayoutPageArea(");
            Check(area.Contains("le.minHeight = le.preferredHeight = PageAreaHeight;") && area.Contains("le.minHeight = le.preferredHeight = Mathf.Ceil(PageAreaHeight + extra);"),
                "頁區固定 9 列高（prefab 的邊距補上，viewport 剛好 9 列）");
            Check(uiCode.Contains("if (_scroll != null) LayoutPageArea(content);") && uiCode.Contains("else LayoutTallestPage(content);"), "沒有捲動區時才照最高的那頁（退路）");
            string select = Body(uiCode, "static void SelectPage(");
            Check(select.Contains("_scroll.verticalNormalizedPosition = 1f;") && select.IndexOf("LayoutRebuilder.ForceRebuildLayoutImmediate(_scroll.content);", StringComparison.Ordinal)
                < select.IndexOf("_scroll.verticalNormalizedPosition = 1f;", StringComparison.Ordinal), "換頁（打開、換語言重建）時先排好再捲回最上面");
            string setup = Body(uiCode, "static void SetupScroll(");
            Check(setup.Contains("sc.horizontal = false;") && setup.Contains("sc.scrollSensitivity = ScrollSensitivity;") && setup.Contains("if (sc.verticalScrollbarVisibility == ScrollRect.ScrollbarVisibility.Permanent)") && setup.Contains("sc.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;")
                && setup.Contains("group.padding = new RectOffset(0, 0, 0, 0);") && setup.Contains("ItemQuickInfoMod.DebugLog(") && setup.Contains("SettingsSkin.ScrollView("),
                "捲動區：只捲直的、滾輪一格約一列、用不到時藏捲軸、內距歸 0、除錯 log 原本的值、照下拉清單的捲軸上色");
            Check(ui.Contains("const float ScrollSensitivity = RowHeight + Spacing;"), "滾輪一格＝一列的高（遊戲的舊輸入模組一格 scrollDelta 約 1）");
            string build = Body(uiCode, "static void Build(");
            Check(build.IndexOf("SetupScroll();", StringComparison.Ordinal) > 0 && build.IndexOf("SetupScroll();", StringComparison.Ordinal) < build.IndexOf("BuildRow(b, d, words);", StringComparison.Ordinal),
                "捲動區的外觀在建列之前套（ScrollView 走過底下全部的 Image，列建好以後套會把按鈕也拿掉顏色）");
            // 滾輪：視窗上照舊不交給遊戲（倉庫不捲）；捲動區的捲動是 EventSystem 的 OnScroll，不經過 UpdateMouseScroll
            string patches = Src("Patches.cs");
            Check(patches.Contains("UpdateMouseScroll") && uiCode.Contains("internal static bool BlocksScroll()"), "滾輪照舊擋住遊戲的 UpdateMouseScroll（倉庫不捲）");
            foreach (var f in new[] { "SettingsUI.cs", "SettingsSkin.cs" })
                Check(!Regex.Replace(Src(f), @"//.*", "").Contains("IScrollHandler"), $"{f} 沒有自己的 IScrollHandler（列上的東西不擋住捲動往上傳到 ScrollRect）");
            string skin = Regex.Replace(Src("SettingsSkin.cs"), @"//.*", "");
            string view = Body(skin, "internal static void ScrollView(");
            Check(view.Contains("mask.showMaskGraphic = false;") && view.Contains("Flat(img, new Color(1f, 1f, 1f, 0f));") && view.Contains("foreach (var bar in bars) ScrollbarLook(bar);"),
                "捲動區的外觀：遮罩只藏圖（不用 alpha 0）、其他底圖透明、捲軸照下拉清單");
            string look = Body(skin, "static void ScrollbarLook(");
            Check(look.Contains("Flat(track, ListTrack);") && look.Contains("Sliced(handle, MachineryStyle.ButtonNormal, Color.white);"), "捲軸：深色的槽＋米色按鈕圖的把手（下拉清單與頁區共用）");
            Check(Body(skin, "internal static void Dropdown(").Contains("ScrollbarLook(template.GetComponentInChildren<Scrollbar>(true));"), "下拉清單的捲軸也走同一個 ScrollbarLook");
        }

        /// <summary>原始碼裡從 signature 開始的那個方法（到下一個同層的 }）。找不到回空字串。</summary>
        static string Body(string code, string signature)
        {
            int start = code.IndexOf(signature, StringComparison.Ordinal);
            if (start < 0) return "";
            int open = code.IndexOf('{', start);
            int arrow = code.IndexOf("=>", start, StringComparison.Ordinal);
            if (open < 0) return "";
            int depth = 0;
            for (int i = open; i < code.Length; i++)
            {
                if (code[i] == '{') depth++;
                else if (code[i] == '}' && --depth == 0) return code.Substring(start, i - start + 1);
            }
            return arrow >= 0 ? code.Substring(start) : "";
        }
    }
}
