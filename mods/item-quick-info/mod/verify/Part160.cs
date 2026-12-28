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
    /// 決定 808～816 的還沒開始發酵的酒瓶（缺什麼、分數、設定、說明、字寬、原始碼）也放這裡（WinePrep808 起的幾個），和酒的價值放在一起；
    /// 決定 818～823 的發酵中的等級（WineGrade818 起的三個；說明在 Tips160）也是。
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
            WineGrade818();
            WineModes824();
            WineValueSettings824();
            WineGradeTexts818();
            WineGradeSource818();
            WinePrep808();
            WinePrepScore808();
            WinePrepSettings808();
            WinePrepTips808();
            WinePrepSource808();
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

        /// <summary>酒瓶測試預設用的「價值和等級」（三個選項各自的行在 WineModes824）。</summary>
        const WineValueMode Vg = WineValueMode.ValueAndGrade;

        /// <summary>酒的價值：釀好、難以下嚥、發酵中的天數（在等級下面，等級另外在 WineGrade818）、空瓶，與預估價值的字。</summary>
        static void Wine276()
        {
            WineInfo Finished(long v, bool has = true) => new WineInfo { State = Rules.WineFinished, Value = v, HasValue = has };
            WineInfo Fermenting(int rem, int power, bool score = true) => new WineInfo { State = Rules.WineFermenting, Remaining = rem, YeastPower = power, HasScore = score, Score = 6 };
            Eq(Rules.ValueText(175), "175" + Rules.CreditIcon, "預估價值：數字後面緊接信用點圖示");
            Eq(Rules.ValueText(0), "0" + Rules.CreditIcon, "0 照寫");
            var good = Rules.WineLines(EnL, Finished(175), Vg);
            Check(good != null && good.Count == 1 && good[0].Text == "175" + Rules.CreditIcon && good[0].Color == LineColor.White && good[0].Kind == LineKind.Rich && good[0].Prefix == null,
                "釀好：一行 175₡、白字、打開格式標籤、沒有前綴（不寫等級）");
            var zero = Rules.WineLines(EnL, Finished(0), Vg);
            Check(zero != null && zero.Count == 1 && zero[0].Text == "0" + Rules.CreditIcon && zero[0].Color == LineColor.Red, "難以下嚥：0₡ 紅字");
            Eq(ShowPrep(Rules.WineLines(EnL, Finished(44), Vg)), "44" + Rules.CreditIcon + "［White］", "陰光莓果釀照寫");
            Eq(ShowPrep(Rules.WineLines(EnL, Finished(1234), Vg)), "1234" + Rules.CreditIcon + "［White］", "陳化多天的照寫，不寫天數");
            Check(Rules.WineLines(EnL, Finished(175, false), Vg) == null, "讀不到價值（不在遊戲裡）：不寫");
            // 發酵中：照遊戲提示框的剩 N 天，寫在等級（第一行）下面
            var days = new (int rem, int power, long d)[] { (4, 1, 4), (4, 2, 2), (5, 2, 3), (1, 1, 1), (4, 0, 4), (4, -1, 4), (0, 1, 1), (-2, 1, 1), (12, 5, 3) };
            foreach (var (rem, power, d) in days)
                Eq(Rules.WineDays(rem, power), d, $"發酵剩 {rem}、酵母 {power}：{d} 天");
            Eq(Rules.WineLines(EnL, Fermenting(4, 1), Vg)[1].Text, "4 days", "發酵中：4 days");
            Eq(Rules.WineLines(EnL, Fermenting(1, 1), Vg)[1].Text, "1 day", "發酵中：1 day（今晚釀好）");
            Eq(Rules.WineLines(HantL, Fermenting(3, 1), Vg)[1].Text, "剩3天", "繁中：剩3天");
            var ferm = Rules.WineLines(EnL, Fermenting(4, 1), Vg)[1];
            Check(ferm.Short == "4d" && ferm.Color == LineColor.White && ferm.Kind == LineKind.Normal, "發酵中：短的 4d、白字（不寫價值）");
            Check(Rules.WineLines(EnL, Fermenting(4, 1, false), Vg) == null, "沒有酒的分數（遊戲提示框也不寫）：等級、天數都不寫");
            Check(Rules.WineLines(EnL, new WineInfo { State = 0, Value = 100, HasValue = true }, Vg) == null, "空瓶：不畫");
            Check(Rules.WineLines(EnL, new WineInfo { State = 3 }, Vg) == null && Rules.WineLines(EnL, null, Vg) == null, "認不得的狀態、null：不畫");
            Check(new Display().WineValue == WineValueMode.ValueAndGrade && Display.AllOff().WineValue == WineValueMode.Off, "Display：預設價值和等級、全關的不顯示");
            // 發酵中的天數是長短不同的行：放不下時換短
            Eq(Rules.ChooseForm(new List<Line> { ferm }, 3f, s => s.Length), LabelForm.Short, "發酵中放不下：換短");
        }

        // ── 發酵中的酒的等級──

        /// <summary>
        /// 發酵中寫等級：每個分數邊界的字與顏色（en、zh-Hant；邊界照遊戲 GetWineQualityTier，預期值自己寫）、第二行照舊是天數、
        /// 假酒不看分數、沒有分數不寫、釀好與狀態 0 不變、等級那行不牽動長短與熱度的位置。
        /// </summary>
        static void WineGrade818()
        {
            WineInfo Ferm(int score, bool fake = false, int rem = 4, int power = 2) =>
                new WineInfo { State = Rules.WineFermenting, HasScore = true, Score = score, Counterfeit = fake, Remaining = rem, YeastPower = power };
            // (分數, 第幾級, 英文, 繁中, 顏色)
            var tiers = new (int score, int index, string en, string hant, LineColor color)[]
            {
                (9, 0, "Master", "瓊漿", LineColor.Green), (7, 0, "Master", "瓊漿", LineColor.Green), (6, 0, "Master", "瓊漿", LineColor.Green),
                (5, 1, "Resrv.", "臻品", LineColor.White), (4, 2, "Prod.", "量產", LineColor.White), (3, 2, "Prod.", "量產", LineColor.White),
                (2, 3, "Home", "手工", LineColor.Orange), (1, 4, "Bucket", "劣釀", LineColor.Orange),
                (0, 5, "Bad", "難喝", LineColor.Red), (-1, 5, "Bad", "難喝", LineColor.Red), (-4, 5, "Bad", "難喝", LineColor.Red),
            };
            // 和遊戲的 WineHelper.GetWineQualityTier 核對（反編譯讀得到時；遊戲是 5 最好、0 最差，mod 的順序反過來）
            string decompiled = Path.GetFullPath(Path.Combine(SourceDir(), "..", "..", "..", "..", "build", "decompiled-1.0", "Assembly-CSharp", "WineHelper.cs"));
            if (File.Exists(decompiled))
            {
                string text = File.ReadAllText(decompiled);
                int start = text.IndexOf("public static int GetWineQualityTier(GameItem item)", StringComparison.Ordinal);
                int end = start < 0 ? -1 : text.IndexOf("public static", start + 10, StringComparison.Ordinal);
                Check(start >= 0 && end > start, "反編譯的 WineHelper.cs 找得到 GetWineQualityTier");
                if (start >= 0 && end > start)
                {
                    string body = text.Substring(start, end - start);
                    Check(body.Contains("GetTagReadonly(\"WINE_SCORE_INT\")"), "遊戲的等級照 WINE_SCORE_INT（GetTagReadonly，所以 mod 不叫它）");
                    var steps = new List<(bool atLeast, int value, int tier)>();
                    foreach (Match m in Regex.Matches(body, @"if \(num (>=|==) (-?\d+)\)\s*\{\s*return (\d+);"))
                        steps.Add((m.Groups[1].Value == ">=", int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)));
                    foreach (Match m in Regex.Matches(body, @"(?<![\w])(-?\d+) => (\d+),"))
                        steps.Add((false, int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)));
                    var other = Regex.Match(body, @"_ => (\d+)");
                    Check(steps.Count == 5 && other.Success, $"反編譯抓到 5 個邊界與其他（抓到 {steps.Count} 個）");
                    if (steps.Count == 5 && other.Success)
                    {
                        int GameTier(int score)
                        {
                            foreach (var (atLeast, value, tier) in steps)
                                if (atLeast ? score >= value : score == value) return tier;
                            return int.Parse(other.Groups[1].Value);
                        }
                        for (int score = -8; score <= 12; score++)
                            Eq(Rules.WineGradeIndex(score), 5 - GameTier(score), $"分數 {score}：和遊戲的 GetWineQualityTier 同一級（反編譯）");
                    }
                }
            }
            else Console.WriteLine("（沒有反編譯的 WineHelper.cs：酒的等級的邊界不和遊戲核對）");
            foreach (var (score, index, en, hant, color) in tiers)
            {
                Eq(Rules.WineGradeIndex(score), index, $"分數 {score} 是第 {index} 級");
                Eq(ShowPrep(Rules.WineLines(EnL, Ferm(score), Vg)), $"{en}［{color}］ / 2 days［White］", $"en 分數 {score}：{en}、第二行天數");
                Eq(ShowPrep(Rules.WineLines(HantL, Ferm(score), Vg)), $"{hant}［{color}］ / 剩2天［White］", $"zh-Hant 分數 {score}：{hant}、第二行天數");
                Eq(Rules.WineGradeLine(EnL, score, false).Color, Rules.WineScoreColor(score), $"分數 {score} 的顏色和釀酒前的分數同一套");
            }
            // 假酒：發酵中的分數沒有意義，不管幾分都寫假酒、淺紅（違禁品那行的 GameRed）
            foreach (var score in new[] { 7, 3, 0, -4 })
            {
                Eq(ShowPrep(Rules.WineLines(EnL, Ferm(score, fake: true), Vg)), "Fake［GameRed］ / 2 days［White］", $"en 假酒（分數 {score}）：Fake、淺紅、第二行天數");
                Eq(ShowPrep(Rules.WineLines(HantL, Ferm(score, fake: true), Vg)), "假酒［GameRed］ / 剩2天［White］", $"zh-Hant 假酒（分數 {score}）");
            }
            // 等級那行：一般的行（沒有前綴、長短一樣、不換行、不是原因、不打開格式標籤）
            foreach (var l in new[] { Rules.WineLines(EnL, Ferm(6), Vg)[0], Rules.WineLines(EnL, Ferm(6, fake: true), Vg)[0] })
                Check(l.Prefix == null && l.Short == l.Text && !l.Wraps && !l.IsReason && l.Kind == LineKind.Normal && !l.RichText, $"「{l.Text}」是一般的行");
            // 短前綴的那份：等級一樣、天數是短的
            Eq(ShowPrep(Rules.WineLines(Hant, Ferm(5), Vg)), "臻品［White］ / " + Hant.DaysText(2) + "［White］", "短前綴的那份：等級一樣");
            // 沒有分數（遊戲提示框也不寫）：兩行都不寫；假酒也一樣
            Check(Rules.WineLines(EnL, new WineInfo { State = Rules.WineFermenting, Score = 6, Remaining = 4, YeastPower = 1 }, Vg) == null
                && Rules.WineLines(EnL, new WineInfo { State = Rules.WineFermenting, Counterfeit = true, Remaining = 4, YeastPower = 1 }, Vg) == null, "沒有 WINE_SCORE_INT：不寫");
            // 釀好、狀態 0 不變（分數、假酒的欄位就算有值也不寫等級）
            Eq(ShowPrep(Rules.WineLines(EnL, new WineInfo { State = Rules.WineFinished, Value = 175, HasValue = true, HasScore = true, Score = 6 }, Vg)),
                "175" + Rules.CreditIcon + "［White］", "釀好：照舊只寫價值");
            Eq(ShowPrep(Rules.WineLines(EnL, new WineInfo { State = Rules.WineFinished, Value = 44, HasValue = true, Counterfeit = true }, Vg)),
                "44" + Rules.CreditIcon + "［White］", "釀好的假酒：照舊只寫 44₡");
            Check(Rules.WineLines(EnL, new WineInfo { State = Rules.WineNotStarted, HasScore = true, Score = 6 }, Vg) == null, "狀態 0：照舊不畫");
            // 熱度插在最上面（等級不是原因）
            Eq(Rules.HeatIndex(Rules.WineLines(EnL, Ferm(6), Vg)), 0, "等級不是原因：熱度在最上面");
            // 等級那行不牽動長短：等級放不下、天數長的放得下 → 照舊長的；天數長的放不下才換短（量法：一個字寬 1）
            var wide = Rules.WineLines(EnL, Ferm(1, rem: 1, power: 1), Vg); // Bucket／1 day
            Check(wide[0].Text == "Bucket" && wide[1].Text == "1 day" && wide[0].Text.Length > 5.5f && wide[1].Text.Length <= 5.5f, "前提：可用寬 5.5 時 Bucket 放不下、1 day 放得下");
            Eq(Rules.ChooseForm(wide, 5.5f, s => s.Length), LabelForm.Normal, "等級（Bucket）比框寬、天數「1 day」放得下：天數照舊是長的");
            Eq(Rules.ChooseForm(wide, 1f, s => s.Length), LabelForm.Short, "天數長的放不下：照舊換短（是天數觸發的）");
            Eq(Rules.ChooseForm(new List<Line> { wide[0] }, 1f, s => s.Length), LabelForm.Normal, "只有等級那行：不管多寬都不換短、不拆");
            Loc.Use(Lang.En);
            LangStrings.For(Lang.En);
        }

        /// <summary>
        /// 「顯示酒的價值和等級」三選一的行：三個選項 × 發酵中（一般、假酒、沒有分數）、釀好（一般、假酒）、狀態 0、null。
        /// 只有價值和等級寫等級（假酒算等級那一行）；價值的天數那行和價值和等級的第二行一樣。預期值自己寫。
        /// </summary>
        static void WineModes824()
        {
            Eq(string.Join(",", Enum.GetNames(typeof(WineValueMode))), "Off,Value,ValueAndGrade", "三選一的名稱（存的名稱、下拉選單的順序）");
            WineInfo Ferm(bool fake = false, bool score = true) =>
                new WineInfo { State = Rules.WineFermenting, HasScore = score, Score = 6, Counterfeit = fake, Remaining = 4, YeastPower = 2 };
            string v175 = "175" + Rules.CreditIcon + "［White］", v44 = "44" + Rules.CreditIcon + "［White］";
            // (說明, 瓶子, 不顯示, 價值, 價值和等級)
            var cases = new (string what, WineInfo w, string off, string value, string grade)[]
            {
                ("發酵中", Ferm(), "null", "2 days［White］", "Master［Green］ / 2 days［White］"),
                ("發酵中的假酒（「假酒」算等級那一行）", Ferm(fake: true), "null", "2 days［White］", "Fake［GameRed］ / 2 days［White］"),
                ("發酵中、沒有分數", Ferm(score: false), "null", "null", "null"),
                ("發酵中的假酒、沒有分數", Ferm(fake: true, score: false), "null", "null", "null"),
                ("釀好", new WineInfo { State = Rules.WineFinished, Value = 175, HasValue = true, HasScore = true, Score = 6 }, "null", v175, v175),
                ("釀好的假酒", new WineInfo { State = Rules.WineFinished, Value = 44, HasValue = true, Counterfeit = true }, "null", v44, v44),
                ("釀好、讀不到價值", new WineInfo { State = Rules.WineFinished, HasScore = true, Score = 6 }, "null", "null", "null"),
                ("狀態 0", new WineInfo { State = Rules.WineNotStarted, HasScore = true, Score = 6 }, "null", "null", "null"),
                ("null", null, "null", "null", "null"),
            };
            foreach (var (what, w, off, value, grade) in cases)
            {
                Eq(ShowPrep(Rules.WineLines(EnL, w, WineValueMode.Off)), off, $"不顯示：{what}");
                Eq(ShowPrep(Rules.WineLines(EnL, w, WineValueMode.Value)), value, $"價值：{what}");
                Eq(ShowPrep(Rules.WineLines(EnL, w, WineValueMode.ValueAndGrade)), grade, $"價值和等級：{what}");
            }
            // 繁中
            Eq(ShowPrep(Rules.WineLines(HantL, Ferm(), WineValueMode.Value)), "剩2天［White］", "zh-Hant 價值：發酵中只有天數");
            Eq(ShowPrep(Rules.WineLines(HantL, Ferm(fake: true), WineValueMode.Value)), "剩2天［White］", "zh-Hant 價值：假酒也只有天數");
            Eq(ShowPrep(Rules.WineLines(HantL, Ferm(fake: true), WineValueMode.ValueAndGrade)), "假酒［GameRed］ / 剩2天［White］", "zh-Hant 價值和等級：假酒");
            // 價值的天數那行就是價值和等級的第二行（長短、顏色、種類一樣；1.14.0 開著時的樣子）
            var only = Rules.WineLines(EnL, Ferm(), WineValueMode.Value)[0];
            var second = Rules.WineLines(EnL, Ferm(), WineValueMode.ValueAndGrade)[1];
            Check(only.Text == second.Text && only.Short == second.Short && only.Short == "2d" && only.Color == second.Color && only.Kind == second.Kind && only.Prefix == null,
                "價值的天數那行和價值和等級的第二行一樣（長的 2 days、短的 2d）");
            // 要不要讀分數與假酒（ItemReader.ReadWine 的 grade）
            Check(!Rules.WineShowsGrade(WineValueMode.Off) && !Rules.WineShowsGrade(WineValueMode.Value) && Rules.WineShowsGrade(WineValueMode.ValueAndGrade),
                "只有價值和等級才讀分數與假酒、寫等級");
            // 選價值時，就算 ReadWine 沒讀分數（Score 0、不是假酒）也只寫天數
            Eq(ShowPrep(Rules.WineLines(EnL, new WineInfo { State = Rules.WineFermenting, HasScore = true, Remaining = 4, YeastPower = 2 }, WineValueMode.Value)),
                "2 days［White］", "價值：沒讀分數也不寫等級");
            Loc.Use(Lang.En);
            LangStrings.For(Lang.En);
        }

        /// <summary>
        /// 「顯示酒的價值和等級」這個設定：三選一、預設價值和等級、key 與位置照舊、以前開關的 true／false（settings.json 與 1.3.0 以前的 ModConfig）、
        /// 名稱讀寫來回、壞值、沒有 key、恢復預設、不影響快照、不變灰、選項的字與 csv 的位置。說明在 Tips160。
        /// </summary>
        static void WineValueSettings824()
        {
            var d = SettingDefs.ShowWineValue;
            Check(d.IsChoice && d.Key == "ShowWineValue" && d.Page == SettingPage.Items, "顯示酒的價值和等級：下拉、key 照舊、物品頁");
            Eq(string.Join(",", d.Choices), "Off,Value,ValueAndGrade", "存的名稱");
            Eq(d.NameOf(d.Default), "ValueAndGrade", "預設價值和等級（更新後就看得到等級）");
            Eq(d.OldTrue, (int)WineValueMode.ValueAndGrade, "舊的 true → 價值和等級");
            Eq(d.OldFalse, (int)WineValueMode.Off, "舊的 false → 不顯示");
            Eq(d.Index, SettingDefs.ShowWinePrep.Index + 1, "位置不變：顯示釀酒前的狀態下面");
            var problems = new List<string>();
            foreach (var (raw, want) in new[] { ("true", WineValueMode.ValueAndGrade), ("false", WineValueMode.Off), (" True ", WineValueMode.ValueAndGrade), ("FALSE", WineValueMode.Off),
                ("Off", WineValueMode.Off), ("value", WineValueMode.Value), (" ValueAndGrade ", WineValueMode.ValueAndGrade) })
                Eq(SettingValues.Parse(new Dictionary<string, string> { ["ShowWineValue"] = raw }, problems).Get(d), (int)want, $"settings.json 存「{raw}」→ {want}");
            Eq(problems.Count, 0, "以前的 true／false 與三個名稱都讀得懂、不記問題");
            Check(d.IsOldToggleValue("true") && d.IsOldToggleValue(" false ") && !d.IsOldToggleValue("Value"), "true／false 認得出是以前開關的值");
            foreach (var bad in new[] { "2", "Grade", "yes" })
            {
                problems.Clear();
                Eq(SettingValues.Parse(new Dictionary<string, string> { ["ShowWineValue"] = bad }, problems).Get(d), (int)WineValueMode.ValueAndGrade, $"壞值「{bad}」：退回預設");
                Eq(string.Join("、", problems), "ShowWineValue＝" + bad, $"壞值「{bad}」：記一行");
            }
            problems.Clear();
            Eq(SettingValues.Parse(new Dictionary<string, string>(), problems).Get(d), (int)WineValueMode.ValueAndGrade, "沒有這個 key（1.5.0 以前）：預設價值和等級");
            // 1.3.0 以前的 ModConfig 搬過來：照理沒有這個 key（1.6.0 才加），萬一有 true／false 也讀得懂、記一行轉換
            foreach (var (raw, want) in new[] { ("true", WineValueMode.ValueAndGrade), ("false", WineValueMode.Off) })
            {
                problems.Clear();
                var notes = new List<string>();
                var old = SettingValues.FromOldConfig(new Dictionary<string, string> { ["ShowWineValue"] = raw }, problems, notes);
                Eq(old.Get(d), (int)want, $"舊的 ModConfig 的 {raw} → {want}");
                Check(problems.Count == 0 && notes.Count(n => n.Contains("顯示酒的價值") && n.Contains(want.ToString())) == 1, $"舊的 ModConfig 的 {raw}：不算問題、記一行轉換");
            }
            // 寫出讀回：寫名稱，不再寫 true／false
            foreach (WineValueMode m in Enum.GetValues(typeof(WineValueMode)))
            {
                var v = new SettingValues();
                v.Set(d, (int)m);
                var written = v.Entries().First(e => e.key == "ShowWineValue");
                Check(written.kind == SettingKind.Choice && written.name == m.ToString(), $"{m}：寫出名稱 {m}");
                problems.Clear();
                var back = SettingValues.Parse(v.Entries().ToDictionary(e => e.key, e => e.kind == SettingKind.Toggle ? (e.value != 0 ? "true" : "false") : e.name), problems);
                Check(back.Get(d) == (int)m && problems.Count == 0, $"{m}：寫出、讀回");
            }
            var r = new SettingValues();
            r.Set(d, (int)WineValueMode.Value);
            r.ResetPage(SettingPage.Items);
            Eq(r.Get(d), (int)WineValueMode.ValueAndGrade, "恢復物品頁的預設：回到價值和等級");
            Check(!SettingDefs.AffectsSnapshot(d) && !SettingDefs.TipReadsSettings(d), "只管資訊框的字：不丟快照、說明不跟著別的設定");
            foreach (int x in new[] { 0, 1, 2 }) Check(SettingDeps.IsEnabled(d, _ => x), $"不變灰（其他設定是 {x}）");
            Eq(new Display().WineValue, WineValueMode.ValueAndGrade, "Display 的預設：價值和等級");
            Loc.Use(Lang.En);
            Eq(string.Join("／", d.ChoiceLabels.Select(f => f())), Loc.Get("opt_dont_show") + "／Value／Value and grade", "選項的字：不顯示沿用 opt_dont_show");
            // csv：兩個選項接在 opt_wine_missing_score 後面（9 種語言）
            foreach (var l in AllLangs)
            {
                var keys = File.ReadAllLines(Path.Combine(Loc.LocalizationDir, l + ".csv")).Where(x => x.Length > 0 && x[0] != '#')
                    .Select(x => x.Substring(0, x.IndexOf(',') < 0 ? x.Length : x.IndexOf(','))).ToList();
                int At(string k) => keys.IndexOf(k);
                Check(At("opt_wine_value") == At("opt_wine_missing_score") + 1 && At("opt_wine_value_grade") == At("opt_wine_value") + 1, $"{l} 兩個選項接在 opt_wine_missing_score 後面");
            }
        }

        /// <summary>
        /// 等級的短詞：9 種語言照定稿的表、同一個語言裡六個等級不重複、七個 key 接在 info_wine_ready 後面、Strings 照 csv，
        /// 字寬照 chip_font_widths.json 的酒的等級那組（上限 15.425，照印表機晶片；讀不到 json 時跳過）。
        /// </summary>
        static void WineGradeTexts818()
        {
            string[] keys = { "master", "reserve", "production", "homebrew", "bucket", "undrinkable", "fake" };
            var table = new Dictionary<string, string[]>
            {
                ["en"] = new[] { "Master", "Resrv.", "Prod.", "Home", "Bucket", "Bad", "Fake" },
                ["zh"] = new[] { "琼浆", "臻品", "量产", "手工", "劣酿", "难喝", "假酒" },
                ["zh-Hant"] = new[] { "瓊漿", "臻品", "量產", "手工", "劣釀", "難喝", "假酒" },
                ["ru"] = new[] { "Особ.", "Выд.", "Масс.", "Дом.", "Борм.", "Негод.", "Подд." },
                ["de"] = new[] { "Meist.", "Reserv", "Prod.", "Selbst.", "Eimer", "Untrin.", "Fälsch." },
                ["ja"] = new[] { "マスタ", "レゼル", "市販", "自家製", "バケツ", "飲不可", "偽物" },
                ["fr"] = new[] { "Gr. cru", "Réserv", "Table", "Artis.", "Piquet.", "Imbuv.", "Frelaté" },
                ["es"] = new[] { "Gran", "Reserv", "Cosec.", "Casero", "Garraf.", "Imbeb.", "Falso" },
                ["pl"] = new[] { "Mistrz", "Reserv", "Prod.", "Dom.", "Cienk.", "Niepij.", "Fałsz." },
            };
            string locDir = Loc.LocalizationDir;
            var csvs = AllCsvs();
            try
            {
                foreach (var l in AllLangs)
                {
                    var words = keys.Select(k => csvs[l].TryGetValue("info_wine_grade_" + k, out var v) ? v : null).ToArray();
                    Eq(string.Join("／", words), string.Join("／", table[l]), $"{l} 七個短詞照定稿的表");
                    Eq(words.Take(6).Distinct().Count(), 6, $"{l} 六個等級不重複");
                    Check(!words.Take(6).Contains(words[6]), $"{l} 假酒和等級不重複");
                    // 位置：接在 info_wine_ready 後面、照上面的順序
                    var order = File.ReadAllLines(Path.Combine(locDir, l + ".csv")).Where(x => x.Length > 0 && x[0] != '#')
                        .Select(x => x.Substring(0, x.IndexOf(',') < 0 ? x.Length : x.IndexOf(','))).ToList();
                    int at = order.IndexOf("info_wine_ready");
                    Check(at >= 0 && keys.Select((k, i) => order.IndexOf("info_wine_grade_" + k) == at + 1 + i).All(x => x), $"{l} 七個 key 照順序接在 info_wine_ready 後面");
                    // Strings 照 csv（順序照 Rules.WineGradeIndex）；短前綴的那份一樣
                    var s = LangStrings.For(l);
                    Eq(string.Join("／", s.WineGrades.Append(s.WineFake)), string.Join("／", table[l]), $"{l} Strings.WineGrades、WineFake 照 csv");
                    Eq(string.Join("／", s.Short.WineGrades.Append(s.Short.WineFake)), string.Join("／", table[l]), $"{l} 短前綴的那份一樣（沒有前綴）");
                    Eq(Rules.WineGradeLine(s, 6, false).Text + "／" + Rules.WineGradeLine(s, 6, true).Text, table[l][0] + "／" + table[l][6], $"{l} 資訊框的瓊漿、假酒就是 csv 的字");
                }
            }
            finally
            {
                Loc.Use(Lang.En);
                LangStrings.For(Lang.En);
            }
            WineGradeWidths818(csvs);
        }

        /// <summary>
        /// 字寬（tools/chip_widths.py --write 的 chip_font_widths.json，中字級 4.5）：info_wine_grade_* 每個都 ≤ 15.425（一格 16 − 一邊內距 ＋ 容差 0.1，
        /// 照印表機晶片：瓶子排在一起時右邊那瓶的資訊框只蓋住我們的右內距）。讀不到 json 時跳過。
        /// </summary>
        static void WineGradeWidths818(Dictionary<string, Dictionary<string, string>> csvs)
        {
            string path = Path.Combine(SourceDir(), "chip_font_widths.json");
            if (!File.Exists(path)) { Console.WriteLine("（沒有 chip_font_widths.json：酒的等級的字寬不量；在私人 repo 跑 tools/chip_widths.py --write 產生）"); return; }
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.TryGetProperty("groups", out var groups) && groups.TryGetProperty("wine_grades", out var g))
                Check(g.GetProperty("prefix").GetString() == "info_wine_grade_" && g.GetProperty("pads").GetInt32() == 1 && Math.Abs(g.GetProperty("slack").GetDouble() - 0.1) < 1e-9,
                    "工具的酒的等級那組：info_wine_grade_、扣一邊內距、容差 0.1");
            else Check(false, "chip_font_widths.json 有 groups.wine_grades（重跑 tools/chip_widths.py --write）");
            var tabs = WidthTables();
            float size = Rules.FontSize(TextSize.Medium);
            double available = 16.0 - size * Rules.PaddingRatio + 0.1;
            Eq(Math.Round(available, 3), 15.425, "酒的等級的上限 15.425（照印表機晶片）");
            foreach (var l in AllLangs)
                foreach (var kv in csvs[l].Where(kv => kv.Key.StartsWith("info_wine_grade_", StringComparison.Ordinal)))
                {
                    double w = TextWidth(tabs, l, kv.Value, size, out string missing);
                    if (missing.Length > 0) { Check(false, $"{l} {kv.Key}「{kv.Value}」有表裡沒有的字 {missing}：重跑 tools/chip_widths.py --write"); continue; }
                    Check(w <= available + 0.001, $"{l} {kv.Key}「{kv.Value}」寬 {w:0.00}，上限 15.425{(l.StartsWith("zh", StringComparison.Ordinal) ? "（中文用日文字型估）" : "")}");
                }
        }

        // ── 還沒開始發酵的酒瓶──

        /// <summary>
        /// 一瓶還沒開始發酵的酒瓶（µl）：waterUl 是 −1 時液體全部是水。items 照有沒有放東西自己算（莓或酵母有一個就是有）。
        /// berryScores 是每顆莓的 BERRY_CONDITION_INT（照遊戲的規則換成加分，和 ReadWinePrep 一樣經過 Rules.BerryWineScore）。
        /// </summary>
        static WinePrepInfo Prep(int volumeUl, int[] berries = null, bool yeast = false, bool illegal = false, int waterUl = -1, int baseScore = 0, bool hidden = false)
        {
            berries ??= Array.Empty<int>();
            return new WinePrepInfo
            {
                VolumeUl = volumeUl, WaterUl = waterUl < 0 ? volumeUl : waterUl,
                HasItems = berries.Length > 0 || yeast || illegal,
                Berries = berries.Length, BerryScore = berries.Sum(Rules.BerryWineScore),
                // 合成酵母本身也是酵母（遊戲的物品同時有 WINE_YEAST_TAG 與 WINE_YEAST_ILLEGAL_TAG）
                Yeast = yeast || illegal, IllegalYeast = illegal, BaseScore = baseScore, ScoreHidden = hidden,
            };
        }

        /// <summary>資訊框的行寫成一串（字［顏色、原因／換行］），比對用。null 寫 null。</summary>
        static string ShowPrep(List<Line> lines) => lines == null ? "null"
            : string.Join(" / ", lines.Select(l => $"{l.Text}［{l.Color}{(l.IsReason ? "、原因" : "")}{(l.Wraps ? "、換行" : "")}］"));

        /// <summary>
        /// 缺什麼：每種狀態 × 三個選項的行、字、顏色、原因行（靠它把熱度插在下面）、換行；748／749ml 的邊界與 µl 的捨去；
        /// 合成酵母只看水；Display 的預設與全關。預期值照遊戲 TryStartFermentation 的條件自己寫。
        /// </summary>
        static void WinePrep808()
        {
            Eq(string.Join(",", Enum.GetNames(typeof(WinePrepMode))), "Off,Missing,MissingAndScore", "三選一的名稱（存的名稱、下拉選單的順序）");
            const string NoWater = "No water［Orange、原因、換行］", NoBerry = "No berry［Orange、原因、換行］", Ready = "Ready［Green］"; // 換行：決定 817
            int[] one = { 1 }; // 一顆正常的莓
            // (說明, 瓶子, 缺料的行, 缺料和分數的行)
            var cases = new (string what, WinePrepInfo p, string missing, string withScore)[]
            {
                ("全空（沒液體、沒放東西）：不畫", Prep(0), "null", "null"),
                ("只有水（裝滿、沒放東西）：缺莓", Prep(750000), NoBerry, NoBerry),
                ("只放莓（沒水）：缺水", Prep(0, one), NoWater, NoWater),
                ("只放酵母（沒水、沒莓）：缺水、缺莓兩行，水在上", Prep(0, yeast: true), NoWater + " / " + NoBerry, NoWater + " / " + NoBerry),
                ("水不夠又沒莓：兩行", Prep(500000), NoWater + " / " + NoBerry, NoWater + " / " + NoBerry),
                ("748ml＋莓：缺水", Prep(748000, one), NoWater, NoWater),
                ("748.999ml（µl 除 1000 捨去是 748）＋莓：缺水", Prep(748999, one), NoWater, NoWater),
                ("剛好 749ml＋莓：不缺（遊戲的 FERMENTATION_MIN_ML；1＋純水 1）", Prep(749000, one), Ready, "+2［Orange］"),
                ("裝滿 750ml＋一顆正常的莓：不缺（1＋純水 1＝+2，下面另外算）", Prep(750000, one), Ready, "+2［Orange］"),
                ("沒有酵母不算缺：照樣可釀", Prep(750000, new[] { 2, 2 }), Ready, "+6［Green］"),
                ("合成酵母＋裝滿水：可釀、不寫分數", Prep(750000, illegal: true), Ready, Ready),
                ("合成酵母、沒水：只缺水，不寫缺莓", Prep(0, illegal: true), NoWater, NoWater),
                ("合成酵母、水不夠：只缺水", Prep(748999, illegal: true), NoWater, NoWater),
                ("合成酵母＋莓＋裝滿水：可釀（莓沒有作用，不寫分數）", Prep(750000, new[] { 2, 2 }, illegal: true), Ready, Ready),
                ("合成酵母＋莓、沒水：只缺水", Prep(0, new[] { 2 }, illegal: true), NoWater, NoWater),
            };
            foreach (var (what, p, missing, withScore) in cases)
            {
                Eq(ShowPrep(Rules.WinePrepLines(EnL, p, WinePrepMode.Missing)), missing, $"缺料：{what}");
                Eq(ShowPrep(Rules.WinePrepLines(EnL, p, WinePrepMode.MissingAndScore)), withScore, $"缺料和分數：{what}");
                Check(Rules.WinePrepLines(EnL, p, WinePrepMode.Off) == null, $"不顯示：{what}：不畫");
                // 要不要問成分看不看得到：只有真的要寫分數的那幾種
                Eq(Rules.WinePrepWritesScore(p, WinePrepMode.MissingAndScore), withScore.StartsWith("+", StringComparison.Ordinal) || withScore.StartsWith("-", StringComparison.Ordinal)
                    || withScore.StartsWith("0［", StringComparison.Ordinal), $"要寫分數才問掃描器：{what}");
                Check(!Rules.WinePrepWritesScore(p, WinePrepMode.Missing) && !Rules.WinePrepWritesScore(p, WinePrepMode.Off), $"缺料、不顯示一律不問掃描器：{what}");
            }
            Check(Rules.WinePrepLines(EnL, null, WinePrepMode.MissingAndScore) == null && !Rules.WinePrepWritesScore(null, WinePrepMode.MissingAndScore), "null：不畫、不問");
            // 原因行和名稱、熱度的位置：熱度插在缺水、缺莓下面；可釀、分數不是原因，熱度在它們上面
            Eq(Rules.HeatIndex(Rules.WinePrepLines(EnL, Prep(0, yeast: true), WinePrepMode.Missing)), 2, "缺水、缺莓兩行都是原因：熱度插在第 3 行");
            Eq(Rules.HeatIndex(Rules.WinePrepLines(EnL, Prep(750000, one), WinePrepMode.MissingAndScore)), 0, "分數不是原因：熱度在最上面");
            // 沒有前綴、長短一樣
            foreach (var l in Rules.WinePrepLines(EnL, Prep(0, yeast: true), WinePrepMode.Missing).Concat(Rules.WinePrepLines(EnL, Prep(750000, one), WinePrepMode.Missing)))
                Check(l.Prefix == null && l.Short == l.Text, $"「{l.Text}」沒有前綴、長短一樣");
            // 繁中、簡中、日文的字
            Eq(ShowPrep(Rules.WinePrepLines(HantL, Prep(0, yeast: true), WinePrepMode.Missing)), "缺水［Orange、原因、換行］ / 缺莓［Orange、原因、換行］", "繁中：缺水、缺莓");
            Eq(ShowPrep(Rules.WinePrepLines(HantL, Prep(750000, one), WinePrepMode.Missing)), "可釀［Green］", "繁中：可釀");
            Eq(ShowPrep(Rules.WinePrepLines(HansL, Prep(750000, one), WinePrepMode.Missing)), "可酿［Green］", "簡中：可酿");
            Eq(ShowPrep(Rules.WinePrepLines(Hant, Prep(0), WinePrepMode.Missing)), "null", "短前綴的那份也一樣（全空不畫）");
            Eq(string.Join("／", Hant.WineNoBerry, Hant.WineReady), "缺莓／可釀", "短前綴的那份的字一樣（沒有前綴）");
            // Display：預設缺料、全關的不顯示；和酒的價值各自一個欄位
            Check(new Display().WinePrep == WinePrepMode.Missing && Display.AllOff().WinePrep == WinePrepMode.Off, "Display：預設缺料、全關的不顯示");
            Check(new Display { WinePrep = WinePrepMode.Off }.WineValue == WineValueMode.ValueAndGrade && new Display { WineValue = WineValueMode.Off }.WinePrep != WinePrepMode.Off,
                "兩個設定各管各的（Display 是兩個欄位）");
            // 釀好的不變、發酵中的另外在 WineGrade818：WineLines 對狀態 0 照舊不畫
            Eq(Rules.WineNotStarted, 0, "WINE_CONTAINER_STATE 0 是還沒開始發酵");
            Check(Rules.WineLines(EnL, new WineInfo { State = Rules.WineNotStarted }, Vg) == null, "WineLines 對狀態 0 照舊不畫（「顯示釀酒前的狀態」不顯示時和以前一樣）");
            Eq(Rules.WineLines(EnL, new WineInfo { State = Rules.WineFinished, Value = 175, HasValue = true }, Vg)[0].Text, "175" + Rules.CreditIcon, "釀好的照舊");
            Eq(Rules.WineLines(EnL, new WineInfo { State = Rules.WineFermenting, Remaining = 4, YeastPower = 2, HasScore = true }, Vg)[1].Text, "2 days", "發酵中的天數照舊（在等級下面）");
            Loc.Use(Lang.En);
            LangStrings.For(Lang.En);
        }

        /// <summary>
        /// 分數：每種莓的加分、1／2／3 顆、酵母、六種水質與 35% 以下、主成分不是水、負分、瓶子原本的分數、顏色的邊界、
        /// 字在不同系統語系下一樣、掃描器沒過時改寫可釀。預期值照遊戲 StartFermentation 的算式手算、寫死。
        /// </summary>
        static void WinePrepScore808()
        {
            // 每顆莓（BERRY_CONDITION_INT，負的先 +1）
            foreach (var (condition, score) in new[] { (2, 2), (1, 1), (-1, 0), (-2, -1), (0, 0), (3, 3) })
                Eq(Rules.BerryWineScore(condition), score, $"品級 {condition} 的莓：加 {score}");
            // 水質：水佔全部的萬分比（純水 1、優質水 1、基礎水 0、幽靈水 −1、鐵鏽水 −2、溝渠水 −3，3500 以下也是 −3）
            var water = new (int waterUl, int totalUl, int score, string what)[]
            {
                (750000, 750000, 1, "純水 100%"), (749250, 750000, 1, "純水 99.90%（9990）"), (749249, 750000, 1, "優質水 99.89%"),
                (742500, 750000, 1, "優質水 99.00%（9900）"), (742499, 750000, 0, "基礎水 98.99%"), (735000, 750000, 0, "基礎水 98.00%（9800）"),
                (734999, 750000, -1, "幽靈水 97.99%"), (720000, 750000, -1, "幽靈水 96.00%（9600）"), (719999, 750000, -2, "鐵鏽水 95.99%"),
                (675000, 750000, -2, "鐵鏽水 90.00%（9000）"), (674999, 750000, -3, "溝渠水 89.99%"), (262500, 750000, -3, "溝渠水 35.00%（3500）"),
                (262499, 750000, -3, "35% 以下（遊戲也算最後一級）"), (0, 750000, -3, "一滴水都沒有"), (0, 0, -3, "空的（遊戲的純度是 0）"),
                // 主成分不是水：酒精 700ml、水 50ml，主成分的比例 93.3%（照主成分算會是鐵鏽水 −2），水只佔 6.7%：溝渠水 −3
                (50000, 750000, -3, "酒精比水多：看水的比例，不是主成分"),
                // 水比酒精多：一樣看水（99.5% 的水＋0.5% 的酒精是優質水）
                (746250, 750000, 1, "水 99.5%、酒精 0.5%：優質水"),
            };
            foreach (var (w, t, s, what) in water) Eq(Rules.WineWaterScore(w, t), s, $"水質的加分：{what}");
            // 酒精比水多時，主成分的比例（MainLiquidPick.Ratio）和水的比例不一樣，確定沒有用錯
            var pick = new MainLiquidPick();
            pick.Add(50000);
            pick.Add(700000);
            Check(pick.Ratio >= 9000 && Rules.WaterGradeIndex(pick.Ratio) == 4, "對照：照主成分算是鐵鏽水那一級（所以要另外算水的比例）");

            // 整瓶的分數：遊戲 StartFermentation 的算式手算（瓶子原本的分數＋每顆莓＋2 顆以上 +1＋有酵母 +1＋水質）
            const int Premium = 746250; // 750ml 裡 99.5% 是水：優質水
            var totals = new (WinePrepInfo p, int score, string what)[]
            {
                (Prep(750000, new[] { 2, 2 }, yeast: true, waterUl: Premium), 7, "兩顆較小＋酵母＋優質水：2+2+1+1+1"),
                (Prep(750000, new[] { 2, 2, 2 }, waterUl: Premium), 8, "三顆較小＋優質水、沒酵母：2+2+2+1+1"),
                (Prep(750000, new[] { -2 }, waterUl: 300000), -4, "一顆發黴＋溝渠水：-1-3"),
                (Prep(750000, new[] { 1 }), 2, "一顆正常＋純水：1+1（一顆沒有 +1）"),
                (Prep(750000, new[] { 1, 1 }), 4, "兩顆正常＋純水：1+1+1+1"),
                (Prep(750000, new[] { 1, 1, 1 }), 5, "三顆正常＋純水：1+1+1+1+1（3 顆也只多 1）"),
                (Prep(750000, new[] { 1 }, yeast: true), 3, "一顆正常＋酵母＋純水"),
                (Prep(750000, new[] { -1, -1 }, waterUl: 738750), 1, "兩顆未熟（0）＋基礎水：0+0+1+0"),
                (Prep(750000, new[] { 2, -2 }, yeast: true, waterUl: 720000), 2, "較小＋發黴＋酵母＋幽靈水：2-1+1+1-1"),
                (Prep(750000, new[] { -2, -2 }, waterUl: 675000), -3, "兩顆發黴＋鐵鏽水：-1-1+1-2"),
                (Prep(750000, new[] { 1 }, baseScore: 3), 5, "瓶子原本就有 3 分：3+1+1"),
                (Prep(750000, new[] { 1 }, baseScore: -2), 0, "瓶子原本是 -2：-2+1+1＝0"),
                (Prep(750000, new[] { -2 }, waterUl: 50000), -4, "酒精比水多（水 6.7%）：-1-3"),
            };
            foreach (var (p, score, what) in totals)
            {
                Eq(Rules.WinePrepScore(p), score, $"分數：{what}");
                var lines = Rules.WinePrepLines(EnL, p, WinePrepMode.MissingAndScore);
                string text = score > 0 ? "+" + score : score.ToString(System.Globalization.CultureInfo.InvariantCulture);
                Check(lines != null && lines.Count == 1 && lines[0].Text == text && !lines[0].IsReason && !lines[0].Wraps, $"資訊框寫 {text}：{what}");
                Eq(ShowPrep(Rules.WinePrepLines(EnL, p, WinePrepMode.Missing)), "Ready［Green］", $"缺料：寫可釀不寫分數：{what}");
            }

            // 字：+7、0、-2（ASCII 的負號），和螢光莓的釀酒加分一樣
            foreach (var (score, text) in new[] { (7, "+7"), (1, "+1"), (0, "0"), (-2, "-2"), (-10, "-10"), (12, "+12") })
                Eq(Rules.WineScoreText(score), text, $"分數 {score} 寫 {text}");
            Eq(Rules.WineScoreText(2), Rules.BerryLine(EnL, 2, 0, BerryQualityMode.WineScore).Value.Text, "和螢光莓的「釀酒加分」+2 同一個樣子");
            Eq(Rules.WineScoreText(-1), Rules.BerryLine(EnL, -2, 0, BerryQualityMode.WineScore).Value.Text, "和螢光莓的「釀酒加分」-1 同一個樣子");
            // 系統語系的負號、數字不一樣時也照寫 ASCII（sv-SE 的負號是 U+2212、ar 的數字可能不同、fr-FR 有不換行空白）
            var prev = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                foreach (var name in new[] { "sv-SE", "fr-FR", "de-DE", "ar-SA", "fa-IR" })
                {
                    System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo(name);
                    Eq(Rules.WineScoreText(-2) + "|" + Rules.WineScoreText(7) + "|" + Rules.WineScoreText(0), "-2|+7|0", $"{name}：分數照寫 ASCII");
                    Eq(ShowPrep(Rules.WinePrepLines(EnL, Prep(750000, new[] { -2 }, waterUl: 300000), WinePrepMode.MissingAndScore)), "-4［Red］", $"{name}：資訊框的負分");
                }
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = prev; }

            // 顏色的邊界（照釀出來的等級）：+6 以上綠、+3～+5 白、+1～+2 橘、0 以下紅
            foreach (var (score, color) in new[] { (9, LineColor.Green), (6, LineColor.Green), (5, LineColor.White), (3, LineColor.White), (2, LineColor.Orange), (1, LineColor.Orange),
                (0, LineColor.Red), (-1, LineColor.Red), (-4, LineColor.Red) })
                Eq(Rules.WineScoreColor(score), color, $"分數 {score} 的顏色");
            Eq(Rules.WinePrepLines(EnL, Prep(750000, new[] { 2, 2 }), WinePrepMode.MissingAndScore)[0].Color, LineColor.Green, "資訊框的顏色跟著分數（+6 綠）");
            Eq(Rules.WinePrepLines(EnL, Prep(750000, new[] { -1 }, waterUl: 742499), WinePrepMode.MissingAndScore)[0].Color, LineColor.Red, "資訊框的顏色跟著分數（0 紅）");

            // 掃描器沒過：改寫可釀；缺料時照樣寫缺什麼（不看 ScoreHidden）
            Eq(ShowPrep(Rules.WinePrepLines(EnL, Prep(750000, new[] { 2, 2 }, yeast: true, waterUl: Premium, hidden: true), WinePrepMode.MissingAndScore)),
                "Ready［Green］", "成分看不到：分數改寫可釀");
            Eq(ShowPrep(Rules.WinePrepLines(EnL, Prep(500000, new[] { 2 }, hidden: true), WinePrepMode.MissingAndScore)), "No water［Orange、原因、換行］", "成分看不到：缺水照寫");
            Eq(ShowPrep(Rules.WinePrepLines(EnL, Prep(750000, hidden: true), WinePrepMode.MissingAndScore)), "No berry［Orange、原因、換行］", "成分看不到：缺莓照寫");
        }

        /// <summary>
        /// 「顯示釀酒前的狀態」這個設定：位置（螢光莓的品質和酒的價值中間）、三選一、預設缺料、讀寫來回、壞值、舊檔沒有 key、恢復預設、不影響快照、不變灰。
        /// 總數與物品頁的列數在各段的設定測試（92 個、物品頁 20 列）。
        /// </summary>
        static void WinePrepSettings808()
        {
            var prep = SettingDefs.ShowWinePrep;
            Check(prep.IsChoice && prep.Page == SettingPage.Items && prep.Key == "ShowWinePrep" && prep.NameOf(prep.Default) == "Missing", "顯示釀酒前的狀態：三選一、預設缺料、物品頁");
            Eq(prep.Index, SettingDefs.ShowBerryQuality.Index + 1, "排在顯示螢光莓的品質下面");
            Eq(SettingDefs.ShowWineValue.Index, prep.Index + 1, "下面是顯示酒的價值和等級");
            Check(!SettingDefs.AffectsSnapshot(prep) && !SettingDefs.TipReadsSettings(prep), "不影響全店快照、說明不跟著別的設定");
            foreach (int v in new[] { 0, 1, 2 })
                Check(SettingDeps.IsEnabled(prep, d => v), $"不變灰（其他設定是 {v}）");
            Check(SettingDeps.IsEnabled(SettingDefs.ShowWineValue, d => ReferenceEquals(d, prep) ? 0 : d.Default), "顯示酒的價值和等級不跟著它變灰");
            Loc.Use(Lang.En);
            Eq(string.Join("／", prep.ChoiceLabels.Select(f => f())), Loc.Get("opt_dont_show") + "／Missing／Missing and score", "選項的字：不顯示沿用 opt_dont_show");

            // 讀：沒寫（舊的 settings.json、舊的 ModConfig）用預設、不記問題
            var problems = new List<string>();
            var notes = new List<string>();
            Eq(SettingValues.Parse(new Dictionary<string, string> { ["ShowWineValue"] = "false" }, problems).Get(prep), (int)WinePrepMode.Missing, "舊的 settings.json 沒有這個 key：缺料");
            Eq(problems.Count, 0, "沒寫不算問題");
            Eq(SettingValues.FromOldConfig(new Dictionary<string, string> { ["ShowUseCount"] = "false" }, problems, notes).Get(prep), (int)WinePrepMode.Missing, "舊的 ModConfig 搬過來：缺料");
            Check(problems.Count == 0 && notes.Count == 0, "舊的 ModConfig 沒有這個 key：不記問題、不記轉換");
            // 讀寫來回：三個名稱都讀得懂、寫出去是名稱
            foreach (var name in new[] { "Off", "Missing", "MissingAndScore" })
            {
                problems.Clear();
                var x = SettingValues.Parse(new Dictionary<string, string> { ["ShowWinePrep"] = name, ["ShowWineValue"] = "false" }, problems);
                Check(problems.Count == 0 && prep.NameOf(x.Get(prep)) == name && x.Get(SettingDefs.ShowWineValue) == (int)WineValueMode.Off, $"讀得懂 {name}（酒的價值照自己的值）");
                var written = x.Entries().ToDictionary(e => e.key, e => e.kind == SettingKind.Toggle ? (e.value != 0 ? "true" : "false") : e.name);
                Eq(written["ShowWinePrep"], name, $"{name} 寫出去是名稱");
                Eq(SettingValues.Parse(written, problems).Get(prep), x.Get(prep), $"{name} 寫出讀回一樣");
            }
            problems.Clear();
            Eq(SettingValues.Parse(new Dictionary<string, string> { ["ShowWinePrep"] = "missingandscore" }, problems).Get(prep), (int)WinePrepMode.MissingAndScore, "不分大小寫");
            // 壞值：退回預設、記一行
            foreach (var bad in new[] { "2", "true", "Score", "Ready" })
            {
                problems.Clear();
                Eq(SettingValues.Parse(new Dictionary<string, string> { ["ShowWinePrep"] = bad }, problems).Get(prep), (int)WinePrepMode.Missing, $"壞值「{bad}」：退回缺料");
                Eq(string.Join("、", problems), "ShowWinePrep＝" + bad, $"壞值「{bad}」：記一行");
            }
            // 恢復物品頁的預設
            var r = new SettingValues();
            r.Set(prep, (int)WinePrepMode.Off);
            Eq(r.ResetPage(SettingPage.Items), 1, "恢復物品頁：顯示釀酒前的狀態回到預設");
            Eq(r.Get(prep), (int)WinePrepMode.Missing, "恢復以後是缺料");
            // Settings.ReadDisplay 讀進 Display.WinePrep（原始碼在 WinePrepSource808）
        }

        /// <summary>
        /// 名稱、選項、說明、瓶子上的字：en、zh、zh-Hant 照定稿，6 種語言有翻、佔位符和行數照英文；說明的例子和資訊框的字一樣、
        /// 選項那三行用下拉選單上的字；中文與日文瓶子上的字中字級放得進一格寬。
        /// </summary>
        static void WinePrepTips808()
        {
            var finals = new (string key, string en, string zh, string hant)[]
            {
                ("cfg_wine_prep", "Show wine status before fermenting", "显示酿酒前的状态", "顯示釀酒前的狀態"),
                ("cfg_wine_prep_tip",
                    "Show what a wine bottle still needs before you start fermenting.\nOff = don't show\nMissing = for example {0} or {1}; {2} when nothing is missing\nMissing and score = show the wine score instead of {2}, for example {3}",
                    "酒瓶开始发酵前，显示还缺什么。\n不显示＝不显示\n缺料＝例如{0}、{1}；都不缺时显示{2}\n缺料和分数＝都不缺时改成显示酿酒分数，例如 {3}",
                    "酒瓶開始發酵前，顯示還缺什麼。\n不顯示＝不顯示\n缺料＝例如{0}、{1}；都不缺時顯示{2}\n缺料和分數＝都不缺時改成顯示釀酒分數，例如 {3}"),
                ("opt_wine_missing", "Missing", "缺料", "缺料"),
                ("opt_wine_missing_score", "Missing and score", "缺料和分数", "缺料和分數"),
                ("info_wine_no_berry", "No berry", "缺莓", "缺莓"),
                ("info_wine_ready", "Ready", "可酿", "可釀"),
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
            // 缺水沿用機器的原因（不另外開 key）
            foreach (var l in langs) Check(!csvs[l].ContainsKey("info_wine_no_water"), $"{l} 沒有另外的缺水（沿用 info_reason_no_water）");
            // 位置：設定在 cfg_berry_quality_tip 和 cfg_wine_value 中間，選項接在 opt_berry_wine_score 後面，瓶子上的字接在 info_berry_moldy 後面
            foreach (var l in langs)
            {
                var keys = File.ReadAllLines(Path.Combine(locDir, l + ".csv")).Where(x => x.Length > 0 && x[0] != '#').Select(x => x.Substring(0, x.IndexOf(',') < 0 ? x.Length : x.IndexOf(','))).ToList();
                int At(string k) => keys.IndexOf(k);
                Check(At("cfg_wine_prep") == At("cfg_berry_quality_tip") + 1 && At("cfg_wine_prep_tip") == At("cfg_wine_prep") + 1 && At("cfg_wine_value") == At("cfg_wine_prep_tip") + 1,
                    $"{l} 設定的兩條在螢光莓的品質和酒的價值中間");
                Check(At("opt_wine_missing") == At("opt_berry_wine_score") + 1 && At("opt_wine_missing_score") == At("opt_wine_missing") + 1, $"{l} 選項接在螢光莓的選項後面");
                Check(At("info_wine_no_berry") == At("info_berry_moldy") + 1 && At("info_wine_ready") == At("info_wine_no_berry") + 1, $"{l} 瓶子上的字接在螢光莓的詞後面");
            }

            try
            {
                foreach (var lang in langs)
                {
                    var s = LangStrings.For(lang);
                    Loc.Use(lang);
                    var tip = Tips.WinePrep(s);
                    // 例子和資訊框畫的字一樣：{0} 缺水、{1} 缺莓、{2} 可釀（資訊框真的組出來的行），{3} 分數 +7
                    string noWater = Rules.WinePrepLines(s, Prep(0, new[] { 1 }), WinePrepMode.Missing)[0].Text;
                    string noBerry = Rules.WinePrepLines(s, Prep(750000), WinePrepMode.Missing)[0].Text;
                    string ready = Rules.WinePrepLines(s, Prep(750000, new[] { 1 }), WinePrepMode.Missing)[0].Text;
                    string score = Rules.WinePrepLines(s, Prep(750000, new[] { 2, 2 }, yeast: true, waterUl: 746250), WinePrepMode.MissingAndScore)[0].Text;
                    Eq(score, "+7", $"{lang} 例子的那瓶資訊框寫 +7");
                    Check(noWater == s.NoWater && noBerry == s.WineNoBerry && ready == s.WineReady, $"{lang} 資訊框的缺水、缺莓、可釀就是 Strings 的字");
                    Check(tip.Contains(noWater) && tip.Contains(noBerry) && tip.Contains(ready) && tip.Contains("+7") && !tip.Contains('{'), $"{lang} 說明的例子和資訊框一樣、沒有殘留的佔位符");
                    var rows = tip.Split('\n');
                    string sep = OptionSep(lang);
                    var labels = SettingDefs.ShowWinePrep.ChoiceLabels.Select(f => f()).ToArray();
                    Check(rows.Length == 4 && labels.Select((o, i) => rows[i + 1].StartsWith(o + sep, StringComparison.Ordinal)).All(x => x), $"{lang} 說明：選項各一行（{string.Join("／", labels)}）");
                    Eq(labels[0], Loc.Get("opt_dont_show"), $"{lang} 不顯示和其他下拉共用一個字");
                    Eq(SettingDefs.ShowWinePrep.Tip(s), tip, $"{lang} 設定的說明就是 Tips.WinePrep");
                }
                Loc.Use(Lang.En);
                Eq(Tips.WinePrep(EnL), "Show what a wine bottle still needs before you start fermenting.\nOff = don't show\nMissing = for example No water or No berry; Ready when nothing is missing\n"
                    + "Missing and score = show the wine score instead of Ready, for example +7", "en 的說明");
                Loc.Use(Lang.ZhHant);
                Eq(Tips.WinePrep(HantL), "酒瓶開始發酵前，顯示還缺什麼。\n不顯示＝不顯示\n缺料＝例如缺水、缺莓；都不缺時顯示可釀\n缺料和分數＝都不缺時改成顯示釀酒分數，例如 +7", "zh-Hant 的說明");
                Loc.Use(Lang.ZhHans);
                Eq(Tips.WinePrep(HansL), "酒瓶开始发酵前，显示还缺什么。\n不显示＝不显示\n缺料＝例如缺水、缺莓；都不缺时显示可酿\n缺料和分数＝都不缺时改成显示酿酒分数，例如 +7", "zh 的說明");
            }
            finally
            {
                Loc.Use(Lang.En);
                LangStrings.For(Lang.En);
            }

            // 字寬（chip_font_widths.json；拿不到就略過）：中文與日文瓶子上的字中字級放得進一格寬（酒瓶 1×4）。
            // 其他語言的缺水、缺莓從空白換行、可釀不換行，下面另外查不會從字母中間切開
            var tabs = WidthTables();
            if (tabs.western == null) return;
            float size = Rules.FontSize(TextSize.Medium), available = 16f - 2f * size * Rules.PaddingRatio;
            foreach (var l in new[] { "zh", "zh-Hant", "ja" })
                foreach (var key in new[] { "info_reason_no_water", "info_wine_no_berry", "info_wine_ready" })
                {
                    string text = csvs[l][key];
                    double w = TextWidth(tabs, l, text, size, out _);
                    Check(w <= available + 0.0001, $"{l} {key}「{text}」寬 {w:0.00}，上限 {available:0.00}（一格寬、中字級）");
                }
            // 換行：9 種語言 × 三種字級，照資訊框真的組出來的行換。缺水、缺莓每一段都是完整的詞（中日文沒有空白，可以逐字換）；可釀、分數一律一行
            foreach (var sz in new[] { TextSize.Medium, TextSize.Large, TextSize.ExtraLarge })
                foreach (var code in langs)
                {
                    var s = LangStrings.For(code);
                    float fs = Rules.FontSize(sz), room = 16f - 2f * fs * Rules.PaddingRatio;
                    List<Line> Wrapped(WinePrepInfo p, WinePrepMode mode) =>
                        Rules.WithWrappedLines(Rules.WinePrepLines(s, p, mode), room, (x, _) => (float)TextWidth(tabs, code, x, fs, out var _));
                    var missing = Wrapped(Prep(0, yeast: true), WinePrepMode.Missing);
                    Check(missing.All(l => l.IsReason && l.Color == LineColor.Orange), $"{code} {sz}：換行以後每一段還是橘字的原因");
                    var words = (s.NoWater + " " + s.WineNoBerry).Split(' ');
                    if (code != "ja" && !code.StartsWith("zh", StringComparison.Ordinal))
                    {
                        Eq(string.Join(" ", missing.Select(l => l.Text)), string.Join(" ", words), $"{code} {sz}：缺水、缺莓從空白換行，一個詞不切開");
                        if (sz == TextSize.Medium) Eq(missing.Count, 4, $"{code} 中字：兩個原因各換成兩行（{string.Join("／", missing.Select(l => l.Text))}）");
                    }
                    Eq(Wrapped(Prep(750000, new[] { 1 }), WinePrepMode.Missing).Count, 1, $"{code} {sz}：可釀「{s.WineReady}」不切開");
                    Eq(Wrapped(Prep(750000, new[] { 2, 2 }, yeast: true), WinePrepMode.MissingAndScore).Count, 1, $"{code} {sz}：分數一行");
                }
            Loc.Use(Lang.En);
            LangStrings.For(Lang.En);
        }

        /// <summary>
        /// 碰 Unity 那一半只讀原始碼查：不顯示時不讀、狀態 0 才走新的路、發酵中與釀好照舊跟酒的價值；原料格只讀一次 childItems、
        /// 不叫 FindAllChildrenType 與 GetTagReadonly、不改 ReadWater；只在要寫分數時才問掃描器（沒勾時 CompositionKnown 不碰全店，PartScanners 查）；設定讀進 Display。
        /// </summary>
        static void WinePrepSource808()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Code(string raw) => Regex.Replace(Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", ""), @"""(?:[^""\\\n]|\\.)*""", @"""""");
            string Src(string name) => File.ReadAllText(Path.Combine(root, "mod", "src", name));
            string reader = Src("ItemReader.cs");
            // 分派：不顯示時連狀態都不讀；狀態 0 才走新的路，其他（發酵中、釀好）照舊只看「顯示酒的價值和等級」
            Check(Regex.IsMatch(reader, @"if \(ctx\.D\.WinePrep != WinePrepMode\.Off && TagInt\(item, WineStateTag\) == Rules\.WineNotStarted\) body = ReadWinePrep\(item, ctx\);\s*"
                + @"else if \(ctx\.D\.WineValue != WineValueMode\.Off\) body = Rules\.WineLines\(ctx\.S, ReadWine\(item, Rules\.WineShowsGrade\(ctx\.D\.WineValue\)\), ctx\.D\.WineValue\);"),
                "酒瓶：顯示釀酒前的狀態不是不顯示、狀態 0 才讀新的；其他照舊跟著顯示酒的價值和等級");
            Eq(Regex.Matches(Code(reader), @"\bReadWinePrep\(").Count, 2, "ReadWinePrep 只有定義和酒瓶那一處");
            string prep = Body(reader, "static List<Line> ReadWinePrep(GameItem item, ReadContext ctx)");
            string prepCode = Code(prep);
            Check(prep.Length > 0, "找得到 ReadWinePrep");
            Check(prep.Contains("if (!(MachineHelper.GetBodyStorage(item, 0) is GameGridInventory grid)) return null;"), "原料格：GetBodyStorage(瓶子, 0) 的 GameGridInventory，拿不到不畫");
            Eq(Regex.Matches(prepCode, @"\.childItems\b").Count, 1, "原料格的 childItems 只讀一次（每次讀都複製一份清單）");
            Check(prep.Contains("var items = grid.childItems;"), "childItems 存起來再走");
            Check(!Regex.IsMatch(prepCode, @"\bFindAllChildrenType\b|\bFindAllChildItems\b|\bGetTagReadonly\b|\bReadWater\(|\bforeach\b"),
                "不叫 FindAllChildrenType、GetTagReadonly、ReadWater，也不用 foreach（照索引走）");
            Check(prep.Contains("int part = TagInt(item, liquids[i].currentPart);") && prep.Contains("if (Rules.LiquidIndex(liquids[i].identifier) == 0) p.WaterUl += part;"),
                "液體照 ReadWater 一種一種 TagInt 讀，水另外記");
            Check(prep.Contains("if (child.IsTag(WineIngredientTag))") && prep.Contains("p.BerryScore += Rules.BerryWineScore(TagInt(child, BerryConditionTag));")
                && prep.Contains("if (child.IsTag(WineYeastItemTag)) p.Yeast = true;") && prep.Contains("if (child.IsTag(WineIllegalYeastTag)) p.IllegalYeast = true;"),
                "原料：螢光莓看 WINE_INGREDIENT_TAG（和遊戲一樣）、品級用 TagInt、酵母與合成酵母用 IsTag");
            Check(reader.Contains("const string WineIngredientTag = \"WINE_INGREDIENT_TAG\", WineYeastItemTag = \"WINE_YEAST_TAG\", WineIllegalYeastTag = \"WINE_YEAST_ILLEGAL_TAG\";"),
                "三個 tag 照遊戲 WineHelper 的常數");
            Check(prep.Contains("var p = new WinePrepInfo { BaseScore = TagInt(item, WineScoreTag) };"), "瓶子原本的分數用 TagInt 讀");
            // 掃描器：要寫分數才問，問完才組行
            int ask = prep.IndexOf("if (Rules.WinePrepWritesScore(p, ctx.D.WinePrep)) p.ScoreHidden = !ctx.CompositionKnown();", StringComparison.Ordinal);
            int lines = prep.IndexOf("return Rules.WinePrepLines(ctx.S, p, ctx.D.WinePrep);", StringComparison.Ordinal);
            Check(ask > 0 && lines > ask, "要寫分數時才問成分看不看得到（沒勾的玩家不多拿全店快照），問完才組行");
            Eq(Regex.Matches(prepCode, @"\bCompositionKnown\(").Count, 1, "ReadWinePrep 只在那一處問");
            // ReadWater 不動：照舊不收酒瓶
            Check(reader.Contains("if (c == null || !c.IsTag(LiquidTag) || c.IsTag(WineTag)) return null;"), "ReadWater 照舊不收酒瓶");
            // 設定讀進 Display
            Check(Src("Settings.cs").Contains("WinePrep = (WinePrepMode)Get(SettingDefs.ShowWinePrep),"), "Settings.ReadDisplay 讀顯示釀酒前的狀態");
            // 字：key 寫字面字串
            string strings = Src("Strings.cs");
            Check(strings.Contains("WineNoBerry = Loc.Get(\"info_wine_no_berry\"),") && strings.Contains("WineReady = Loc.Get(\"info_wine_ready\"),"), "Strings：缺莓、可釀的 key 寫字面字串");
            // 狀態圖示不畫：ReadWinePrep 不碰 status
            Check(!Regex.IsMatch(prepCode, @"\bstatus\b|StatusIcon"), "ReadWinePrep 不畫狀態圖示");
        }

        /// <summary>
        /// 碰 Unity 那一半只讀原始碼查：ReadWine 只在發酵中、選價值和等級時讀分數（TagInt）與合成酵母（IsTag）、不叫會 Clone 的 GetTagReadonly
        /// 與用它的 GetWineQualityTier、不看水質掃描器（CompositionKnown）；Strings 的 key 寫字面字串；舊的 WineLine 拿掉了。
        /// </summary>
        static void WineGradeSource818()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Code(string raw) => Regex.Replace(Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", ""), @"""(?:[^""\\\n]|\\.)*""", @"""""");
            string Src(string name) => File.ReadAllText(Path.Combine(root, "mod", "src", name));
            string reader = Src("ItemReader.cs");
            string wine = Body(reader, "static WineInfo ReadWine(GameItem item, bool grade)");
            Check(wine.Length > 0, "找得到 ReadWine");
            int fermenting = wine.IndexOf("if (w.State == Rules.WineFermenting)", StringComparison.Ordinal);
            int finished = wine.IndexOf("else if (w.State == Rules.WineFinished", StringComparison.Ordinal);
            int gradeAt = wine.IndexOf("if (grade)", StringComparison.Ordinal);
            int score = wine.IndexOf("w.Score = TagInt(item, WineScoreTag);", StringComparison.Ordinal);
            int fake = wine.IndexOf("w.Counterfeit = item.IsTag(WineCounterfeitTag);", StringComparison.Ordinal);
            Check(fermenting > 0 && finished > fermenting && score > fermenting && score < finished && fake > fermenting && fake < finished,
                "ReadWine：分數用 TagInt、合成酵母用 IsTag，只在發酵中讀（釀好的不讀）");
            Check(gradeAt > fermenting && score > gradeAt && fake > gradeAt && Regex.IsMatch(wine, @"if \(grade\)\s*\{\s*w\.Score = TagInt\(item, WineScoreTag\);\s*w\.Counterfeit = item\.IsTag\(WineCounterfeitTag\);\s*\}"),
                "ReadWine：只在要寫等級時（選價值和等級）才讀分數的數字與假酒的 tag");
            Eq(Regex.Matches(Code(reader), @"\bReadWine\(").Count, 2, "ReadWine 只有定義和酒瓶那一處");
            Check(Regex.IsMatch(Src("Rules.cs"), @"internal static bool WineShowsGrade\(WineValueMode mode\) => mode == WineValueMode\.ValueAndGrade;"), "只有價值和等級寫等級");
            Check(reader.Contains("WineScoreTag = \"WINE_SCORE_INT\", WineCounterfeitTag = \"WINE_COUNTERFEIT_TAG\";"), "合成酵母的 tag 照遊戲 WineHelper 的常數");
            Check(!Regex.IsMatch(Code(wine), @"\bGetTagReadonly\b|\bGetWineQualityTier\b|\bCompositionKnown\b|\bReadTag"),
                "ReadWine 不叫 GetTagReadonly、GetWineQualityTier（會 Clone），也不看水質掃描器");
            string all = string.Concat(Directory.GetFiles(Path.Combine(root, "mod", "src"), "*.cs").Select(f => Code(File.ReadAllText(f))));
            Check(!Regex.IsMatch(all, @"\bGetWineQualityTier\b"), "mod 不叫遊戲的 GetWineQualityTier（等級照 Rules.WineGradeIndex）");
            Check(!Regex.IsMatch(all, @"\bWineLine\b"), "舊的 WineLine 拿掉了（改成 WineLines）");
            // 字：key 寫字面字串（tools/locale_check.py 靠它比對 csv）
            string strings = Src("Strings.cs");
            foreach (var k in new[] { "master", "reserve", "production", "homebrew", "bucket", "undrinkable" })
                Check(strings.Contains($"Loc.Get(\"info_wine_grade_{k}\"),"), $"Strings：info_wine_grade_{k} 寫字面字串");
            Check(strings.Contains("WineFake = Loc.Get(\"info_wine_grade_fake\"),"), "Strings：假酒的 key 寫字面字串");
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
            Check(wine.IsChoice && wine.NameOf(wine.Default) == "ValueAndGrade" && wine.Page == SettingPage.Items && wine.Key == "ShowWineValue",
                "酒的價值和等級：決定 824 起三選一、預設價值和等級（1.6.0～1.14.0 是開關、預設開）、物品頁");
            Eq(wine.Index, berry.Index + 2, "排在螢光莓後面（1.6.0 時是物品頁最後；中間隔著顯示釀酒前的狀態）");
            Eq(SettingDefs.All.Last(d => d.Page == SettingPage.Items).Key, "ShowCassetteHaveOne", "物品頁最後是顯示音樂卡帶的「已有」（把心智重編程器搬到機器頁；1.6.0 時是酒的價值）");
            Eq(SettingDefs.All.Count(d => d.Page == SettingPage.Items), 20, "物品頁 20 個（加顯示釀酒前的狀態；1.14.0 加模組的字；加特殊模組名稱，1.8.0 第 ② 段加三個，加顯示報廢機器狀態，1.12.0 第二段加兩個，1.13.0 第二段加顯示哪些模組效果；頁區固定 9 列高、超過的捲動）");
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
            Check(problems.Count == 0 && !v.On(turbo) && !v.On(left) && !v.On(dna) && (WineValueMode)v.Get(wine) == WineValueMode.Off && (BerryQualityMode)v.Get(berry) == BerryQualityMode.WineScore,
                "讀得懂關掉的值（以前開關的 false 讀成不顯示）與不分大小寫的選項");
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
                // 決定 820、824：名稱改成價值和等級（key 照舊），三選一的選項與說明
                ("cfg_wine_value", "Show wine value and grade", "显示酒的价值和等级", "顯示酒的價值和等級"),
                ("cfg_wine_value_tip",
                    "Show the value of finished wine and the grade of fermenting wine.\nOff = don't show\nValue = the estimated value of finished wine, for example {0}, and how many days a fermenting wine still needs\nValue and grade = also the grade of a fermenting wine, for example {1}; wine made with synthetic yeast shows {2}",
                    "显示酿好的酒的价值和发酵中的酒的等级。\n不显示＝不显示\n价值＝酿好的酒的预估价值，例如{0}；发酵中的酒还要几天\n价值和等级＝发酵中的酒另外显示等级，例如{1}；用合成酵母酿的显示{2}",
                    "顯示釀好的酒的價值和發酵中的酒的等級。\n不顯示＝不顯示\n價值＝釀好的酒的預估價值，例如{0}；發酵中的酒還要幾天\n價值和等級＝發酵中的酒另外顯示等級，例如{1}；用合成酵母釀的顯示{2}"),
                ("opt_wine_value", "Value", "价值", "價值"),
                ("opt_wine_value_grade", "Value and grade", "价值和等级", "價值和等級"),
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
                    Check(wineTip.Contains(Rules.WineLines(s, new WineInfo { State = Rules.WineFinished, Value = 175, HasValue = true }, Vg)[0].Text) && !wineTip.Contains('{'),
                        $"{lang} 酒的說明：例子是資訊框的 175₡");
                    // 決定 820：{1} 是分數 6 那瓶發酵中的等級（瓊漿）、{2} 是假酒，都是資訊框真的組出來的行
                    var grade = Rules.WineLines(s, new WineInfo { State = Rules.WineFermenting, HasScore = true, Score = 6, Remaining = 4, YeastPower = 1 }, Vg)[0].Text;
                    var fakeWine = Rules.WineLines(s, new WineInfo { State = Rules.WineFermenting, HasScore = true, Score = 6, Counterfeit = true, Remaining = 4, YeastPower = 1 }, Vg)[0].Text;
                    Check(grade == s.WineGrades[0] && fakeWine == s.WineFake && wineTip.Contains(grade) && wineTip.Contains(fakeWine), $"{lang} 酒的說明：等級的例子是資訊框的「{grade}」、假酒是「{fakeWine}」");
                    Eq(SettingDefs.ShowWineValue.Tip(s), wineTip, $"{lang} 設定的說明就是 Tips.WineValue");
                    // 決定 824：一句＋三個選項各一行，選項那幾行開頭是下拉選單上的字（不顯示沿用 opt_dont_show）
                    var wineRows = wineTip.Split('\n');
                    var wineLabels = SettingDefs.ShowWineValue.ChoiceLabels.Select(f => f()).ToArray();
                    Check(wineRows.Length == 4 && wineLabels.Length == 3 && wineLabels.Select((o, i) => wineRows[i + 1].StartsWith(o + OptionSep(lang), StringComparison.Ordinal)).All(x => x),
                        $"{lang} 酒的說明：選項各一行（{string.Join("／", wineLabels)}）");
                    Eq(wineLabels[0], Loc.Get("opt_dont_show"), $"{lang} 酒的不顯示和其他下拉共用一個字");
                    Check(wineRows[2].Contains(Rules.ValueText(175)) && wineRows[3].Contains(grade) && wineRows[3].Contains(fakeWine), $"{lang} 酒的說明：175₡ 在價值那行、等級與假酒在價值和等級那行");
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
                Eq(Tips.WineValue(EnL), "Show the value of finished wine and the grade of fermenting wine.\nOff = don't show\nValue = the estimated value of finished wine, for example 175" + Rules.CreditIcon
                    + ", and how many days a fermenting wine still needs\nValue and grade = also the grade of a fermenting wine, for example Master; wine made with synthetic yeast shows Fake",
                    "en 酒的說明（例子是 175₡、Master、Fake）");
                Loc.Use(Lang.ZhHant);
                Eq(Tips.BerryQuality(HantL), "顯示每顆螢光莓的品質。\n不顯示＝不顯示\n品質＝發酵指南裡的說法，例如較小\n釀酒加分＝對酒的加分，+2 到 -1", "zh-Hant 螢光莓的說明");
                Eq(Tips.WineValue(HantL), "顯示釀好的酒的價值和發酵中的酒的等級。\n不顯示＝不顯示\n價值＝釀好的酒的預估價值，例如175" + Rules.CreditIcon
                    + "；發酵中的酒還要幾天\n價值和等級＝發酵中的酒另外顯示等級，例如瓊漿；用合成酵母釀的顯示假酒", "zh-Hant 酒的說明");
                Loc.Use(Lang.ZhHans);
                Eq(Tips.WineValue(HansL), "显示酿好的酒的价值和发酵中的酒的等级。\n不显示＝不显示\n价值＝酿好的酒的预估价值，例如175" + Rules.CreditIcon
                    + "；发酵中的酒还要几天\n价值和等级＝发酵中的酒另外显示等级，例如琼浆；用合成酵母酿的显示假酒", "zh 酒的說明");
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
            Check(reader.Contains("else if (ctx.D.WineValue != WineValueMode.Off) body = Rules.WineLines(ctx.S, ReadWine(item, Rules.WineShowsGrade(ctx.D.WineValue)), ctx.D.WineValue);"),
                "酒：不顯示時不讀");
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
                && settings.Contains("BerryQuality = (BerryQualityMode)Get(SettingDefs.ShowBerryQuality),") && settings.Contains("WineValue = (WineValueMode)Get(SettingDefs.ShowWineValue),"),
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
