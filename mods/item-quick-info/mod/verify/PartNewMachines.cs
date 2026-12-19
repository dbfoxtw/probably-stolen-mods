using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 101 的新機器：回收機、拆解機的缺料 💤 與空機器（全空、只有料斗、有料）、原因優先（沒料又沒電寫缺料）、
    /// 回收機的件數、每晚件數與剩幾天（壓塊、堆疊、進一、性能加成的四捨五入）、回收機、拆解機、彈藥復裝機的成品數與 ✓（兩格合計、料斗不算）、
    /// Module Programmer 一般版存滿時今晚的耗電 0（超科技版不看上限）、今晚的電力收支，和碰 Unity 那一半的原始碼。預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void PartNewMachines()
        {
            NewMachineKinds();
            NewMachineReasons();
            NewMachineIcons();
            RecyclerCounts();
            RecyclerDaysLines();
            NewMachineOutputs();
            ModuleProgrammerPower();
            NewMachineTonightNet();
            NewMachineSource();
        }

        /// <summary>identifier → 種類：回收機、拆解機、彈藥復裝機、再包裝機有自己的種類，Module Programmer 照舊是 Other。</summary>
        static void NewMachineKinds()
        {
            Eq(MachineLogic.KindOf("recycler"), MachineKind.Recycler, "recycler：回收機");
            Eq(MachineLogic.KindOf("deconstructor"), MachineKind.Deconstructor, "deconstructor：拆解機");
            Eq(MachineLogic.KindOf("ammo_press"), MachineKind.AmmoPress, "ammo_press：彈藥復裝機");
            Eq(MachineLogic.KindOf("repackager"), MachineKind.Repackager, "repackager：再包裝機");
            foreach (var id in new[] { "module_programmer", "module_programmer_hypertech" })
                Eq(MachineLogic.KindOf(id), MachineKind.Other, $"{id}：照舊是 Other");
            Eq(MachineLogic.ModuleProgrammerId + "," + MachineLogic.ModuleProgrammerHypertechId, "module_programmer,module_programmer_hypertech",
                "Module Programmer 的兩個 identifier（ModuleProgrammerHelper.IDENTIFIER、HYPERTECH_IDENTIFIER）");
            Eq(MachineLogic.ModuleProgrammerMaxEnergy, 144, "一般版的上限 144（ModuleProgrammerHelper.MAX_ENERGY）");
            // 兩台都沒有水、沒有第二個輸出區
            foreach (var k in new[] { MachineKind.Recycler, MachineKind.Deconstructor })
                Check(!MachineLogic.HoldsWater(k), $"{k}：沒有機器裡的水");
        }

        /// <summary>
        /// 原因：輸入格沒有東西可以處理是缺料；有的話回收機寫剩幾天（ProgressKind.Items）、拆解機不寫進度。
        /// 原因優先：沒料又沒電寫缺料，不寫缺電；有料又沒電才是缺電。今晚不會跑的（客人的）沒有原因。
        /// </summary>
        static void NewMachineReasons()
        {
            var Re = MachineKind.Recycler;
            var De = MachineKind.Deconstructor;
            Decide(Re, new MachineFacts(), Reason.NoInput, ProgressKind.None, "回收機輸入格沒東西（或只有料斗）：缺料");
            Decide(Re, new MachineFacts { HasInput = true }, Reason.None, ProgressKind.Items, "回收機有料：今晚會動、寫剩幾天");
            Decide(De, new MachineFacts(), Reason.NoInput, ProgressKind.None, "拆解機沒有自己的報廢機器：缺料");
            Decide(De, new MachineFacts { HasInput = true }, Reason.None, ProgressKind.None, "拆解機有報廢機器：今晚會動、不寫進度");
            foreach (var k in new[] { Re, De })
            {
                Decide(k, new MachineFacts { RunsTonight = false, HasInput = true }, Reason.None, ProgressKind.None, $"{k} 今晚不會跑：沒有原因與進度");
                var noInput = new MachineInfo { Insufficient = true };
                MachineLogic.Judge(noInput, k, new MachineFacts(), true, false, false);
                Eq(noInput.Reason, Reason.NoInput, $"{k} 沒料又沒電：寫缺料（原因優先），不寫缺電");
                var withInput = new MachineInfo { Insufficient = true };
                MachineLogic.Judge(withInput, k, new MachineFacts { HasInput = true }, true, false, false);
                Eq(withInput.Reason, Reason.NoPower, $"{k} 有料、電不夠：缺電");
                var ok = new MachineInfo();
                MachineLogic.Judge(ok, k, new MachineFacts { HasInput = true }, true, false, false);
                Eq(ok.Reason, Reason.None, $"{k} 有料、電夠：沒有原因");
            }
            Eq(LangStrings.For("zh-Hant").ReasonText(Reason.NoInput), "缺料", "缺料是現成的字（繁中）");
            Eq(LangStrings.For("en").ReasonText(Reason.NoInput), "No input", "缺料是現成的字（英文）");
        }

        /// <summary>
        /// 狀態圖示：缺料 💤；輸入格全空（InputsEmpty）才帶空機器的記號，只放料斗照決定 183 算有放（一般的 💤）；
        /// 有料不畫、有料又缺電 ⚠、沒料又沒電照樣 💤；輸出區有成品 ✓。「顯示閒置圖示」的三選一、箱子上的圖示照舊套。
        /// </summary>
        static void NewMachineIcons()
        {
            foreach (var k in new[] { MachineKind.Recycler, MachineKind.Deconstructor })
            {
                Icon(k, new MachineFacts { InputsEmpty = true }, Idle, false, $"{k} 輸入格全空：💤");
                Icon(k, new MachineFacts(), Idle, false, $"{k} 只放料斗（不是空機器）：💤");
                Icon(k, new MachineFacts { HasInput = true }, NoIcon, false, $"{k} 有料：不畫");
                Icon(k, new MachineFacts { HasInput = true }, Warn, false, $"{k} 有料、缺電：⚠", insufficient: true);
                Icon(k, new MachineFacts { InputsEmpty = true }, Idle, false, $"{k} 全空又沒電：💤", insufficient: true);
                Icon(k, new MachineFacts(), Idle, false, $"{k} 只放料斗又沒電：💤", insufficient: true);
                Icon(k, new MachineFacts { HasInput = true, OutputCount = 3 }, NoIcon, true, $"{k} 有料、產出格有東西：✓");
                Icon(k, new MachineFacts { InputsEmpty = true, OutputCount = 3 }, Idle, true, $"{k} 做完了、產出格有東西：💤＋✓");
                Icon(k, new MachineFacts { HasInput = true, OutputCount = 3 }, Warn, true, $"{k} 有料、缺電、產出格有東西：⚠＋✓", insufficient: true);

                var empty = MachineLogic.Status(k, new MachineFacts { InputsEmpty = true }, Reason.NoInput, false, false);
                var hopper = MachineLogic.Status(k, new MachineFacts(), Reason.NoInput, false, false);
                Check(empty.EmptyIdle && !hopper.EmptyIdle, $"{k}：全空帶空機器的記號，只放料斗不帶");
                var except = new IconSettings { Idle = IdleIconMode.ExceptEmpty };
                var all = new IconSettings { Idle = IdleIconMode.All };
                var off = new IconSettings { Idle = IdleIconMode.Off };
                Eq(except.Visible(empty).ToString(), "無", $"{k} 全空、空機器除外（預設）：不畫");
                Eq(except.Visible(hopper).ToString(), "閒置", $"{k} 只放料斗、空機器除外：照畫 💤");
                Eq(all.Visible(empty).ToString(), "閒置", $"{k} 全空、全部：畫 💤");
                Eq(off.Visible(hopper).ToString(), "無", $"{k} 只放料斗、不顯示：不畫");
                // 有料又缺電的 ⚠ 不受閒置的三選一影響
                var warn = new MachineInfo { Insufficient = true };
                MachineLogic.Judge(warn, k, new MachineFacts { HasInput = true }, true, false, false);
                Eq(except.Visible(warn.Status).ToString(), "警告", $"{k} 有料、缺電：⚠ 照畫");
                // 箱子：全空的那台記在空機器、只放料斗的記在閒置
                var box = new BoxSummary();
                box.Add(empty);
                box.Add(hopper);
                Eq((box.Idle, box.IdleEmpty, box.Machines), (1, 1, 2), $"{k} 放在機器區：空機器與閒置分開記");
                Eq(except.BoxStatus(box).ToString(), "閒置", $"{k} 放在機器區、空機器除外：只有只放料斗的那台讓箱子 💤");
                var onlyEmpty = new BoxSummary();
                onlyEmpty.Add(empty);
                Eq(except.BoxStatus(onlyEmpty).ToString(), "無", $"{k} 機器區裡只有全空的：空機器除外時箱子不畫");
                // 今晚不會跑（客人的）：什麼都不畫
                Check(MachineLogic.Status(k, new MachineFacts { RunsTonight = false, InputsEmpty = true, OutputCount = 4 }, Reason.NoInput, false, false).IsEmpty,
                    $"{k} 今晚不會跑：連 ✓ 也不畫");
            }
            // 彈藥復裝機：✓ 是兩格合計的成品數；今晚開得了新的一發（沒有原因）時照舊，缺料的圖示在 PartAmmoRepack
            Icon(MachineKind.AmmoPress, new MachineFacts { OutputCount = 2 }, NoIcon, true, "彈藥復裝機開得了、產出格有東西：✓");
            Icon(MachineKind.AmmoPress, new MachineFacts { OutputCount = 2 }, Warn, true, "彈藥復裝機開得了、產出格有東西、缺電：⚠＋✓", insufficient: true);
        }

        /// <summary>
        /// 回收機的件數與每晚件數（照遊戲 RecyclerHelper.RunNight 851 行與 GetItemsPerNight 743～748 行）：
        /// 壓塊照裡面的件數（夾 1～20），其他照堆疊數量、最少 1；每晚 round(4 ×(100＋性能)÷ 100，遠離零)，最少 1。
        /// </summary>
        static void RecyclerCounts()
        {
            foreach (var (compacted, count, unit, want, what) in new (bool, int, int, int, string)[]
            {
                (true, 7, 1, 7, "壓塊 7 件"),
                (true, 20, 1, 20, "壓塊 20 件（上限）"),
                (true, 25, 1, 20, "壓塊的數超過 20：夾在 20"),
                (true, 0, 1, 1, "壓塊的數 0：夾在 1"),
                (true, 3, 9, 3, "壓塊照裡面的件數、不看堆疊數量"),
                (false, 0, 5, 5, "一疊 5 個：5 件"),
                (false, 99, 1, 1, "不是壓塊（沒有 tag 的同名物品也是）：不看件數 tag，照堆疊數量"),
                (false, 0, 0, 1, "堆疊數量 0：最少 1"),
                (false, 0, -3, 1, "堆疊數量負數：最少 1"),
            })
                Eq(MachineLogic.RecyclerUnits(compacted, count, unit), want, $"回收機的一件：{what}");

            foreach (var (bonus, want) in new[]
            {
                (0, 4), (10, 4), (12, 4), (13, 5), (25, 5), (37, 5), (38, 6), (50, 6), (100, 8), (-25, 3),
                (-50, 2), (-62, 2), (-63, 1), (-75, 1), (-100, 1), (-200, 1),
            })
                Eq(MachineLogic.RecyclerItemsPerNight(bonus), want, $"性能加成 {bonus}%：每晚 {want} 件（4×(100＋加成)/100 四捨五入，最少 1）");
            // 遠離零的四捨五入：4×(100＋加成) 是 4 的倍數，除以 100 不會剛好是 .5；邊界在 .48／.52
            Eq((int)Math.Round(4 * (100 + 12) / 100.0, MidpointRounding.AwayFromZero), 4, "4.48 → 4（核對預期值的算法）");
            Eq((int)Math.Round(4 * (100 + 13) / 100.0, MidpointRounding.AwayFromZero), 5, "4.52 → 5（核對預期值的算法）");
        }

        /// <summary>
        /// 回收機的剩幾天：MachineRules 把件數當目標、每晚件數當速度，Rules.DaysLeft 進一、最少 1；字照印表機的剩幾天（沒有新字）；
        /// 今晚不會動（缺電、電池槽空）時不寫（Rules.StopsTonight）。
        /// </summary>
        static void RecyclerDaysLines()
        {
            foreach (var (units, perNight, want) in new[] { (9, 4, 3L), (8, 4, 2L), (4, 4, 1L), (5, 4, 2L), (1, 4, 1L), (1, 1, 1L), (40, 1, 40L), (20, 6, 4L) })
                Eq(Rules.DaysLeft(0, units, perNight), (long?)want, $"{units} 件、每晚 {perNight} 件：剩 {want} 天");
            // 兩個壓塊 20＋5 件、一疊 3 個 → 28 件，性能 0 每晚 4 件 → 7 天
            int sum = MachineLogic.RecyclerUnits(true, 20, 1) + MachineLogic.RecyclerUnits(true, 5, 1) + MachineLogic.RecyclerUnits(false, 0, 3);
            Eq(sum, 28, "兩個壓塊（20、5）＋一疊 3 個：28 件");
            Eq(Rules.DaysLeft(0, sum, MachineLogic.RecyclerItemsPerNight(0)), (long?)7L, "28 件、每晚 4 件：剩 7 天");
            var info = new MachineInfo { HasProgress = true, ProgressCurrent = 0, ProgressTarget = 9, ProgressSpeed = 4, Power = PowerKind.Battery, Energy = 50 };
            var progressOnly = new Display { MachinePower = false };
            Eq(Join(Rules.MachineLines(HantL, info, progressOnly)), "剩3天", "繁中：剩3天（9 件、每晚 4 件）");
            Eq(Join(Rules.MachineLines(EnL, info, progressOnly)), "3 days", "英文：3 days");
            info.Insufficient = true;
            info.Reason = Reason.NoPower;
            Eq(Join(Rules.MachineLines(HantL, info, progressOnly)), "缺電", "缺電：不寫剩幾天（今晚不會動）");
            var noBattery = new MachineInfo { HasProgress = true, ProgressTarget = 9, ProgressSpeed = 4, Power = PowerKind.Empty };
            Eq(Join(Rules.MachineLines(HantL, noBattery, new Display { MachinePower = false, MachineReason = false })), "", "電池槽空：不寫剩幾天");
            Eq(Join(Rules.MachineLines(HantL, new MachineInfo { HasProgress = true, ProgressTarget = 9, ProgressSpeed = 4, Power = PowerKind.Battery, Energy = 50 },
                new Display { MachinePower = false, MachineProgress = false })), "", "「顯示進度」關掉：不寫");
        }

        /// <summary>
        /// 成品數：回收機、拆解機的產出格 3，彈藥復裝機的子彈產出 5＋清洗產出 7 合計；料斗不算；一件照堆疊數量
        /// （拆解機的壓塊一個算 1 個，裡面幾件不算）。0 個不寫，有東西就 ✓（NewMachineIcons）。
        /// </summary>
        static void NewMachineOutputs()
        {
            foreach (var (id, slot, extra) in new[] { ("recycler", 3, -1), ("deconstructor", 3, -1), ("ammo_press", 5, 7), ("repackager", -1, -1),
                ("module_programmer", -1, -1), ("furnace", 3, -1), ("printer", 4, -1) })
            {
                Eq(MachineLogic.OutputSlot(id), slot, $"{id} 的輸出區");
                Eq(MachineLogic.ExtraOutputSlot(id), extra, $"{id} 的第二個輸出區");
            }
            Eq(MachineLogic.OutputUnits(true, 1), 0, "進料斗、出料斗：不算");
            Eq(MachineLogic.OutputUnits(true, 5), 0, "料斗不管堆疊數量都不算");
            Eq(MachineLogic.OutputUnits(false, 7), 7, "一疊 7 個：7");
            Eq(MachineLogic.OutputUnits(false, 1), 1, "拆解機產出的壓塊（unitCount 1）：1 個");
            Eq(MachineLogic.OutputUnits(false, 0), 1, "堆疊數量 0：最少 1");
            // 彈藥復裝機兩格合計：子彈格 10 發＋一個出料斗，清洗產出格 6 個彈殼＋1 個 → 17
            int bullets = MachineLogic.OutputUnits(false, 10) + MachineLogic.OutputUnits(true, 1);
            int cleaned = MachineLogic.OutputUnits(false, 6) + MachineLogic.OutputUnits(false, 1);
            Eq(bullets + cleaned, 17, "彈藥復裝機：子彈 10＋清洗 7、料斗不算 → 17");
            Eq(Join(Rules.MachineLines(HantL, new MachineInfo { OutputCount = 17, Power = PowerKind.Empty }, new Display())), "成品 17", "彈藥復裝機的成品數寫一個數");
            Eq(Join(Rules.MachineLines(HantL, new MachineInfo { OutputCount = 0, Power = PowerKind.Empty }, new Display())), "", "0 個不寫");
        }

        /// <summary>
        /// Module Programmer（遊戲 ModuleProgrammerHelper.ChargeForTheNight）：一般版存滿 144（6 次）時不充、不扣電，今晚的耗電算 0；
        /// 143 照扣；超科技版沒有上限，存多少都照扣。決定 569 起存滿也不判紅（MachineRules.ReadPower 把 use 算 0、check 關掉）：
        /// 電不夠也不寫缺電、不畫 ⚠；沒滿的照舊。
        /// </summary>
        static void ModuleProgrammerPower()
        {
            Check(MachineLogic.ModuleProgrammerFull(false, 144), "一般版 144：存滿、今晚不充");
            Check(MachineLogic.ModuleProgrammerFull(false, 200), "一般版超過 144（遊戲夾在 144）：存滿");
            Check(!MachineLogic.ModuleProgrammerFull(false, 143), "一般版 143：今晚照充");
            Check(!MachineLogic.ModuleProgrammerFull(false, 0), "一般版 0：今晚照充");
            Check(!MachineLogic.ModuleProgrammerFull(false, -5), "一般版負數（遊戲夾在 0）：今晚照充");
            Check(!MachineLogic.ModuleProgrammerFull(true, 144), "超科技版 144：沒有上限，照充");
            Check(!MachineLogic.ModuleProgrammerFull(true, 100000), "超科技版存很多：照充");
            Check(MachineLogic.IsModuleProgrammer("module_programmer") && MachineLogic.IsModuleProgrammer("module_programmer_hypertech"), "兩種 Module Programmer 都認得");
            Check(!MachineLogic.IsModuleProgrammer("turbo_booster_adv") && !MachineLogic.IsModuleProgrammer("") && !MachineLogic.IsModuleProgrammer(null), "其他機器不是");
            // ReadPower 的那一段：存滿 → use 0、不判紅；接著照 Read 的流程走 Judge 與 TonightDraw
            foreach (var (hyper, charge, drawn, insufficientIfChecked, wantDraw, wantNoPower, what) in new (bool, int, int, bool, int, bool, string)[]
            {
                (false, 144, 24, false, 0, false, "一般版存滿、電夠：不扣、沒有原因"),
                (false, 144, 24, true, 0, false, "一般版存滿、電不夠：不扣、不寫缺電"),
                (false, 200, 24, true, 0, false, "一般版超過 144、電不夠：同存滿"),
                (false, 143, 24, false, 24, false, "一般版 143、電夠：扣 24"),
                (false, 143, 24, true, 0, true, "一般版 143、電不夠：缺電、不扣"),
                (true, 144, 48, false, 48, false, "超科技版 144、電夠：照扣 48"),
                (true, 100000, 48, true, 0, true, "超科技版存很多、電不夠：照舊缺電"),
            })
            {
                int use = MachineLogic.NightlyPowerUse(hyper ? MachineLogic.ModuleProgrammerHypertechId : MachineLogic.ModuleProgrammerId, drawn, 0);
                bool check = MachineLogic.ChecksPower(true, hyper ? MachineLogic.ModuleProgrammerHypertechId : MachineLogic.ModuleProgrammerId, drawn, 0);
                if (MachineLogic.ModuleProgrammerFull(hyper, charge)) { use = 0; check = false; }
                var info = new MachineInfo { Insufficient = check && insufficientIfChecked };
                MachineLogic.Judge(info, MachineKind.Other, new MachineFacts { RunsTonight = true }, true, false, false);
                Eq(Rules.TonightDraw(true, info.Reason, info.Insufficient, use), wantDraw, what + "：今晚扣的電");
                Check((info.Reason == Reason.NoPower) == wantNoPower && (info.Status.Icon == Warn) == wantNoPower, what + "：缺電與 ⚠");
            }
            // 收支：存滿、電池 50/100
            Eq(Rules.TonightNet(50, 100, 0, 0, false), 0, "一般版存滿：收支 0（不顯示）");
            Eq(Rules.TonightNet(50, 100, 4, 0, false), 4, "一般版存滿、貼著能量陣列：+4");
            Eq(Rules.TonightNet(50, 100, 0, 24, false), -24, "一般版 143：-24");
            Eq(Rules.NightsLeft(50, 100, 0, 24, false), 2, "一般版 143、電池 50：還撐 2 晚");
        }

        /// <summary>
        /// 今晚的電力收支：回收機、拆解機有了原因以後，沒料的晚上照樣不扣電（有原因，TonightDraw 不扣）；有料、電夠才扣；
        /// 有料、電不夠（缺電）不扣。還撐幾天照同一組數字。
        /// </summary>
        static void NewMachineTonightNet()
        {
            foreach (var k in new[] { MachineKind.Recycler, MachineKind.Deconstructor })
            {
                foreach (var (facts, insufficient, use, want, what) in new (MachineFacts, bool, int, int, string)[]
                {
                    (new MachineFacts(), false, 6, 0, "沒料：不扣"),
                    (new MachineFacts { InputsEmpty = true }, false, 6, 0, "全空：不扣"),
                    (new MachineFacts { HasInput = true }, false, 6, 6, "有料、電夠：扣 6"),
                    (new MachineFacts { HasInput = true }, true, 6, 0, "有料、電不夠：不扣（缺電）"),
                    (new MachineFacts { HasInput = true, RunsTonight = false }, false, 6, 0, "今晚不會跑（客人的）：不扣"),
                })
                {
                    var info = new MachineInfo { Insufficient = insufficient };
                    MachineLogic.Judge(info, k, facts, true, false, false);
                    int draw = Rules.TonightDraw(facts.RunsTonight, info.Reason, info.Insufficient, use, facts.CleanPending);
                    Eq(draw, want, $"{k} {what}");
                }
                var on = new MachineInfo();
                MachineLogic.Judge(on, k, new MachineFacts { HasInput = true }, true, false, false);
                int d = Rules.TonightDraw(true, on.Reason, false, 12, false);
                Eq(Rules.TonightNet(30, 100, 0, d, false), -12, $"{k} 有料、每晚 12：-12");
                Eq(Rules.NightsLeft(30, 100, 0, d, false), 2, $"{k} 有料、電池 30、每晚 12：還撐 2 晚");
                var idle = new MachineInfo();
                MachineLogic.Judge(idle, k, new MachineFacts(), true, false, false);
                Eq(Rules.TonightNet(30, 100, 2, Rules.TonightDraw(true, idle.Reason, false, 12, false), false), 2, $"{k} 沒料、貼著能量陣列：+2");
            }
        }

        /// <summary>碰 Unity 那一半只讀原始碼查：輸入格怎麼讀（料斗、拿不到格子）、件數與每晚件數的讀法、不叫 FindRecipe、成品數兩格合計、空機器的格子。</summary>
        static void NewMachineSource()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Code(string raw) => Regex.Replace(Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", ""), @"""(?:[^""\\\n]|\\.)*""", @"""""");
            string rules = File.ReadAllText(Path.Combine(root, "mod", "src", "MachineRules.cs"));
            string fill = Body(rules, "static void Fill(MachineKind kind, GameItem m, MachineFacts f, ReadContext ctx)");
            Check(fill.Contains("case MachineKind.Recycler:\n                    FillRecycler(m, f, ctx);\n                    return;"), "Fill：回收機交給 FillRecycler");
            Check(fill.Contains("case MachineKind.Deconstructor:") && fill.Contains("var input = Inv(m, 2);\n                    if (input == null) { f.HasInput = true; return; }")
                && fill.Contains("if (it != null && GeneralHelper.IsItemOwned(it) && it.IsTag(RuinedMachineTag)) { f.HasInput = true; return; }"),
                "Fill：拆解機看輸入格（2）有沒有自己的報廢機器，拿不到格子當作有事做");
            string recycler = Body(rules, "static void FillRecycler(GameItem m, MachineFacts f, ReadContext ctx)");
            Check(recycler.Contains("var input = Inv(m, 2);\n            if (input == null) { f.HasInput = true; return; }"), "FillRecycler：輸入格是 2，拿不到當作有事做");
            Check(recycler.Contains("if (it == null || HopperHelper.IsHopper(it)) continue;\n                f.HasInput = true;"), "FillRecycler：料斗不算有料");
            Check(recycler.Contains("bool count = ctx.D.MachineProgress;") && recycler.Contains("if (!count) return;"), "FillRecycler：「顯示進度」關掉時看到一件就停、不數件數");
            Check(recycler.Contains("bool packed = MachineLogic.IsCompactedId(it.identifier) && it.IsTag(MachineLogic.CompactedTag);")
                && recycler.Contains("units += MachineLogic.RecyclerUnits(packed, packed ? ItemReader.TagInt(it, MachineLogic.CompactedCountTag) : 0, it.unitCount);"),
                "FillRecycler：壓塊照遊戲的 KindOfCompacted（六種之一＋tag），件數經 TagInt");
            Check(recycler.Contains("f.ItemsPerNight = MachineLogic.RecyclerItemsPerNight(ItemReader.TagInt(m, ModuleHelper.TOTAL_PERCENTAGE_PERFORMANCE_BONUS_INT));"),
                "FillRecycler：每晚件數照抄 GetItemsPerNight，性能加成經 TagInt（不配置）");
            // 只讀：不叫會建物品的 FindRecipe（第一次叫會建配方表、過程中建物品再銷毀），也不叫 RecyclerHelper
            foreach (var f in Directory.GetFiles(Path.Combine(root, "mod", "src"), "*.cs"))
            {
                string code = Code(File.ReadAllText(f));
                string name = Path.GetFileName(f);
                // DirectoryMaster 只准 FirearmReader.Temp 叫（1.11.0 第二段，晶片做的東西與彈頭的子彈，每個 identifier 查一次、快取；PartFirearms 另外核對）
                int allowed = name == "FirearmReader.cs" ? 2 : 0;
                Check(!Regex.IsMatch(code, @"\bFindRecipe\b|\bRecyclerHelper\b") && Regex.Matches(code, @"\bDirectoryMaster\b").Count == allowed,
                    $"{name}：不叫 RecyclerHelper.FindRecipe、DirectoryMaster（會建物品；FirearmReader 的 Temp 例外）");
            }
            // 成品數：第二個輸出區合計
            string read = Body(rules, "internal static MachineInfo Read(GameItem m, ReadContext ctx)");
            Check(read.Contains("int extraSlot = MachineLogic.ExtraOutputSlot(m.identifier);\n                if (extraSlot >= 0) outputCount = (int)Math.Min((long)outputCount + OutputCount(Body(m, extraSlot) as GameInventory), int.MaxValue);"),
                "Read：彈藥復裝機的清洗產出和子彈產出合計");
            Check(Body(rules, "static int OutputCount(GameInventory inv)").Contains("if (it != null) n += MachineLogic.OutputUnits(HopperHelper.IsHopper(it), it.unitCount);"),
                "OutputCount：一件照 MachineLogic.OutputUnits（料斗不算）");
            // 剩幾天：件數當目標、每晚件數當速度，不讀 CURRENT_PROCESSING_SPEED_TAG
            Check(read.Contains("else if (progress == ProgressKind.Items && facts.InputUnits > 0 && facts.ItemsPerNight > 0)")
                && read.Contains("info.ProgressTarget = facts.InputUnits;\n                info.ProgressSpeed = facts.ItemsPerNight;\n                return info;"),
                "Read：回收機的剩幾天用件數與每晚件數");
            // 空機器：輸入格 2（料斗算有放，照 Empty）
            string empty = Body(rules, "static bool InputsEmpty(MachineKind kind, GameItem m)");
            Check(empty.Contains("case MachineKind.Recycler:\n                case MachineKind.Deconstructor:\n                    return Empty(Body(m, 2));"),
                "InputsEmpty：回收機、拆解機看輸入格 2（料斗算有放）");
            // Module Programmer：ReadPower 在判紅之前把存滿的耗電算 0、不判紅
            string power = Body(rules, "static (int Max, long Income, int Use) ReadPower(");
            string mpBlock = "if (MachineLogic.IsModuleProgrammer(m.identifier)\n                && MachineLogic.ModuleProgrammerFull(ModuleProgrammerHelper.IsHypertech(m), ItemReader.TagInt(m, ModuleProgrammerHelper.CHARGE_INT)))\n            {\n                use = 0;\n                check = false;\n            }\n";
            Check(power.Contains(mpBlock) && power.IndexOf(mpBlock, StringComparison.Ordinal) < power.IndexOf("var b = slot.childItem;", StringComparison.Ordinal),
                "ReadPower：Module Programmer 存滿時 use 0、check false，在看電池槽之前（電池槽空的也不紅）");
        }
    }
}
