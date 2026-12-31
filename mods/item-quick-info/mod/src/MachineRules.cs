using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 從遊戲讀一台機器的電、今晚的電力收支、進度、輸出區的成品數、循環水養殖系統的濾材、水耕機的礦物質、判斷要的資料、狀態圖示。
    /// 判斷的順序本身在 MachineLogic（不碰 Unity、離線測試）；這裡只負責照遊戲的儲存區與唯讀方法填 MachineFacts。
    /// 只讀：不呼叫會改物品、會建立物品的方法（遊戲判斷熔爐產出格時會建一個金屬錠來試，這裡改用格子有沒有空位，見 Fits）。
    /// 儲存區的編號照機器視窗建構時面板的順序（MachineHelper.GetBodyStorage；0 電池、1 模組…，每台不同，寫在各方法）。
    /// </summary>
    static class MachineRules
    {
        /// <summary>機器的資料（含玩家取的名稱）；沒有電池槽（不是標準的機器視窗）回 null，交給 ItemReader 當箱子處理。</summary>
        internal static MachineInfo Read(GameItem m, ReadContext ctx)
        {
            var battery = MachineHelper.GetBatterySlot(m);
            if (battery == null) return null;
            var info = new MachineInfo { Name = GeneralHelper.GetCustomName(m) };
            var kind = MachineLogic.KindOf(m.identifier);
            // 高級、超科技渦輪增壓器的儲能與就緒：判紅（高級滿 15 不扣電）、還要幾晚、存了幾次、✓ 都用這一次讀的
            var turbo = kind == MachineKind.TurboBooster ? ReadTurbo(m) : null;
            info.Turbo = turbo;
            var power = ReadPower(m, battery, info, ctx, turbo);
            // 這一輪要畫狀態圖示：判斷用的事實照樣讀，就算原因、進度、成品數、收支的開關都關掉
            bool icons = ctx.Icons;
            // 機器裡的水：淨水器、水分收集器、蒸餾器的容器格，水耕機的水格，循環水養殖系統的水箱。
            // 只用來畫那兩行（1.4.0 起原因不再看水質看不看得到），開關關掉時不讀
            int waterSlot = MachineLogic.WaterSlot(kind);
            if (waterSlot >= 0 && ctx.D.MachineWater)
            {
                info.Water = ItemReader.ReadWater(SlotItem(m, waterSlot));
                // 掃描器頁「要求有水質掃描器」勾著又沒有掃描器時不寫純度那行（和單獨的液體容器同一個判斷）
                ItemReader.HidePurity(info.Water, ctx);
            }
            // 輸出區的成品數：和機器裡的水一樣，不管今晚會不會跑都讀（客人的機器也顯示），只看開關；
            // 狀態圖示的 ✓ 也看它，要畫圖示時開關關掉也讀（Rules.MachineLines 照開關決定畫不畫那行）
            int outputCount = 0;
            if (ctx.D.MachineOutput || icons)
            {
                int outputSlot = MachineLogic.OutputSlot(m.identifier);
                if (outputSlot >= 0) outputCount = OutputCount(Body(m, outputSlot) as GameInventory);
                // 彈藥復裝機的清洗產出：和子彈的產出合計成一個數
                int extraSlot = MachineLogic.ExtraOutputSlot(m.identifier);
                if (extraSlot >= 0) outputCount = (int)Math.Min((long)outputCount + OutputCount(Body(m, extraSlot) as GameInventory), int.MaxValue);
            }
            info.OutputCount = outputCount;
            // 循環水養殖系統插槽裡的自動屠宰機：成品數那行照「顯示輸出區的成品數」，不管今晚會不會跑、是誰的都寫（和上面的成品數一樣），
            // 所以放在下面幾個提早回去的前面；外面的 ✓ 在下面判斷（今晚會跑才畫）。數字另外存（ButcherOutput），不併進 OutputCount
            // （那是養殖系統自己的 ✓，只跟「顯示完成圖示」）。這一輪的設定畫不出外面的 ✓（ShowsHostedDone）時，只為了圖示就不讀（全店快照沒有設定，照樣讀）；
            // 只為了圖示時今晚不會跑的養殖系統也不讀（ctx.RunsTonight 下面建 facts 時本來就會問）
            GameItem butcher = null;
            int butcherCount = 0;
            bool butcherIcon = icons && kind == MachineKind.Ras && (ctx.IconSet == null || ctx.IconSet.ShowsHostedDone);
            if (kind == MachineKind.Ras && (ctx.D.MachineOutput || butcherIcon && ctx.RunsTonight(m)))
            {
                butcher = HostedButcher(m, MachineLogic.RasButcherStorage);
                if (butcher != null) butcherCount = OwnOutput(butcher);
                if (ctx.D.MachineOutput) info.ButcherOutput = butcherCount;
            }
            // 循環水養殖系統的濾材：那一行照「顯示耐久度」，不管今晚會不會跑都讀（和機器裡的水一樣）；狀態圖示也看它
            FilterInfo filters = null;
            if (kind == MachineKind.Ras && (ctx.D.Durability || icons))
            {
                filters = RasFilters(m);
                // 只養不怕髒水的魚的缸用不到濾材：在這裡判斷一次、記在 FilterInfo 上，狀態圖示（facts.Filters）與資訊框（info.Filters）
                // 是同一個物件。濾材正常、全都看不到耐久時結果不會變（StockMatters），不走魚缸。
                // 「顯示耐久度」關掉時只有狀態圖示用得到，圖示只畫今晚會跑的機器：今晚不會跑的（客人的、不在店裡各區的）也不走魚缸
                // （省一份 childItems 的新清單；RunsTonight 下面建 facts 時本來就會問，沒有新的副作用）
                if (filters != null && filters.StockMatters && (ctx.D.Durability || ctx.RunsTonight(m)))
                    filters.NotNeeded = MachineLogic.FiltersNotNeeded(TankWasteOf(m, ctx));
                info.Filters = filters;
            }
            // 循環水養殖系統的飼料（1.6.0 第 ④ 段）：「顯示飼料」不是不顯示時，不管今晚會不會跑都寫（遊戲沒電也照樣餵，
            // TickTank；客人的也寫字，和濾材一樣），所以放在下面幾個提早回去的前面。⚠ 在下面合併（今晚會跑才畫）
            if (kind == MachineKind.Ras && ctx.D.Feed != FeedMode.Off) FeedReader.RasLines(m, info, ctx);
            // 水耕機的礦物質：「水培礦物質範圍警告」開著時，不管今晚會不會跑都讀（客人的水耕機也寫橘字，和濾材、機器裡的水一樣），
            // 所以放在下面幾個提早回去的前面；狀態圖示的 ⚠ 由 MachineLogic.Status 看 facts.Mineral（今晚會跑才畫）。
            // 掃描器頁的「要求有植物分析儀」「要求有水質掃描器」各管一半，勾著又沒有時當作關掉（ctx.MineralShown：勾著才問全店）
            if (kind == MachineKind.Hydroponic && ctx.MineralShown()) info.Mineral = ReadMineral(m, ctx);
            // 模組編程器：充能只對模組編程器、要寫次數那行或要畫圖示時讀一次（ItemReader.TagInt：不建 tag、不配置；不叫遊戲的
            // GetEnergy／GetCharges／IsReady，那幾個經過 GetTagReadonly 會複製），次數那行與下面的就緒 ✓ 共用。
            // 次數那行（「充能 3/6」，超科技版「充能 8」）照「顯示模組編程器」（ctx.D.ModuleProgrammer；只畫圖示的那一輪是全關的一份，不組字），
            // 不管今晚會不會跑、是不是自己的都寫（它身上存的事實），所以放在下面幾個提早回去的前面。是不是超科技版照遊戲看 tag
            bool programmer = MachineLogic.IsModuleProgrammer(m.identifier);
            int programmerCharge = programmer && (ctx.D.ModuleProgrammer || icons) ? ItemReader.TagInt(m, ModuleProgrammerHelper.CHARGE_INT) : 0;
            if (programmer && ctx.D.ModuleProgrammer)
            {
                bool hypertech = ModuleProgrammerHelper.IsHypertech(m);
                info.ProgrammerCharges = Rules.ProgrammerChargeValue(hypertech, MachineLogic.ModuleProgrammerCharges(hypertech, programmerCharge));
            }
            // 3D 印表機插著的晶片（1.11.0 第二段）：跟「顯示3D印表機晶片名稱」（只畫圖示的那一輪是全關的一份，不讀），不看今晚會不會跑、
            // 是不是自己的（它身上存的事實），所以放在下面幾個提早回去的前面。晶片格是 3 號（下面 Fill 的 Printer 那段）；瓶子印表機沒有晶片，不是 MachineKind.Printer
            if (kind == MachineKind.Printer && ctx.D.ChipNames) info.ChipName = FirearmReader.PrinterChipText(SlotItem(m, 3), ctx.S);
            // 密碼解序器那行（1.12.0）：解序中寫會寫哪種門卡、沒在解序時寫晶片格裡的晶片（DesequencerChip）。跟「顯示密碼解序器晶片種類」
            // （只畫圖示的那一輪是全關的一份，不讀），不看今晚會不會跑、是不是自己的，所以和印表機的晶片一樣放在下面幾個提早回去的前面
            if (kind == MachineKind.Desequencer && ctx.D.DesequencerChipType) info.DesequencerChip = DesequencerChip(m, ctx.S);
            // 今晚的電力收支：電池槽裡是有容量的電池才有，要知道今晚會不會跑、有沒有原因（會不會扣電）
            bool net = ctx.D.MachineTonightNet && info.Power == PowerKind.Battery;
            // 缺電：原因那行開著、電那行紅字時，要知道今晚會不會跑才知道寫不寫
            bool noPower = ctx.D.MachineReason && info.Insufficient;
            // 只看電的、按按鈕才動的、別的 mod 的機器：只有電那一行（和成品數、收支、缺電）；不用的判斷資料不讀。
            // 收支開著、可能缺電、或要畫圖示（缺電的 ⚠、輸出區的 ✓）時照樣往下：今晚不會跑（客人的、不在店裡各區）的不扣電、不寫缺電、
            // 不畫圖示（Decide 對 Other 一律回 None，所以紅字就是缺電；進度照舊沒有）。其他時候不多查 RunsTonight
            if (kind == MachineKind.Other && !net && !noPower && !icons) return info;
            // 原因、進度、收支、圖示都不要時不用判斷。進度開著時原因一定判斷（原因那行關掉也是）：今晚不會動時不顯示剩幾天（Rules.StopsTonight）；
            // 收支開著時也一定判斷（有原因的今晚不扣電），原因那行照開關顯示或不顯示
            if (!ctx.D.MachineReason && !ctx.D.MachineProgress && !net && !icons) return info;
            var facts = new MachineFacts { RunsTonight = ctx.RunsTonight(m), OutputCount = outputCount, Filters = filters, Mineral = info.Mineral.Result };
            // 電池槽空著：「忽略沒裝電池的冰箱」看它。照 ReadPower 判斷電池槽空的同一個條件（childItem 是 null），
            // 不看 info.Power：放的不是電源時 ReadPower 也設 PowerKind.Empty，那種算「有東西」、照舊不忽略
            facts.BatteryEmpty = battery.childItem == null;
            if (turbo != null)
            {
                // 就緒的 ✓只畫自己的：不看今晚會不會跑，所以擁有權另外看（RunsTonight 只涵蓋店裡各區的）
                facts.TurboReady = turbo.Ready && GeneralHelper.IsItemOwned(m);
                // 還要幾晚只在今晚會充時寫（客人的、不在店裡的不寫）
                turbo.RunsTonight = facts.RunsTonight;
            }
            // 模組編程器就緒的 ✓：照增壓器只畫自己的、不看今晚會不會跑，所以擁有權另外看。充能是上面讀好的那一次。
            // 上面兩個提早回去的都要 !icons 才成立，要畫圖示時一定走到這裡；MachineLogic.Status 在今晚不會跑時也留著這個 ✓。
            // 畫不畫照「顯示模組編程器」（IconSettings.ProgrammerReady 在 Visible、BoxStatus 篩；全店快照存原始的台數）
            if (icons && programmer)
                facts.ProgrammerReady = MachineLogic.ModuleProgrammerReady(programmerCharge) && GeneralHelper.IsItemOwned(m);
            // 被忽略的冰箱不讀格子：Judge 反正把原因與圖示清掉（冰箱的 Fill 會讀兩個格子、配置清單）
            if (facts.RunsTonight && !MachineLogic.IgnoresFridge(kind, facts, ctx.IgnoreFridgesWithoutBattery)) Fill(kind, m, facts, ctx);
            // 事實 → 原因（Decide＋缺電的 WithPower）與狀態圖示：不碰 Unity 的那一步在 MachineLogic.Judge（離線測試直接叫它）
            // 「顯示原因」最多 2／3 個（1.14.0）：Judge 照 MaxReasons 填第二、第三個；只畫圖示的一輪、全店快照（全關的一份是 0）、選 1 個時和以前一樣
            var progress = MachineLogic.Judge(info, kind, facts, icons, ctx.IgnoreFridgesWithoutBattery, ctx.MoistureFarmFullOnly, ctx.D.MaxReasons);
            // 空機器：只有 💤 要不要帶「空機器」的記號用得到，所以判出 💤 才去看輸入區（今晚會跑的每台機器每 0.25 秒都判斷一次，
            // 讀格子會配置記憶體），看完照同一個原因重算圖示（Status 照 facts.InputsEmpty 帶記號）。💤 只會出在今晚會跑的機器上（Status）。
            // 常駐的圖示、全店快照（箱子上的圖示、全店核對）都走這裡，結果一樣
            if (icons && info.Status.Icon == StatusIcon.Idle && InputsEmpty(kind, m))
            {
                facts.InputsEmpty = true;
                info.Status = MachineLogic.Status(kind, facts, info.Reason, ctx.MoistureFarmFullOnly, info.Insufficient);
            }
            // 循環水養殖系統裡動物的部分：缸裡的魚的 ⚠ ✓ 另外存在 AnimalStatus（原始的），info.Status 只有機器自己的部分；
            // 畫的時候照「在箱子上顯示動物圖示」換算再合併（IconSettings.WithAnimals），全店快照算進箱子表的動物台數（機器區跟著）。今晚不會跑的照舊不畫
            if (icons && kind == MachineKind.Ras && facts.RunsTonight) info.AnimalStatus = WithFish(m, info, ctx);
            // 飼料：今晚有魚吃不到時動物的部分 ⚠（有 ⚠ 就是 ⚠）；全店快照讀的也是這裡，機器區跟著。今晚不會跑的照舊不畫
            if (icons && kind == MachineKind.Ras && facts.RunsTonight && FeedReader.RasWarns(m, ctx)) info.AnimalStatus = FishRules.MergeIntoRas(info.AnimalStatus, 1, 0);
            // 插槽裡的自動屠宰機的 ✓：屠宰機自己的判斷（自己的、今晚會跑、輸出區有東西；MachineLogic.OtherStatus），原始的另外存（ButcherStatus），
            // 畫的時候照機器那一邊換算（IconSettings.WithButcher），全店快照算進箱子表機器那一邊（AddRasButcher）。今晚不會跑的養殖系統照舊不畫
            if (butcherIcon && butcher != null && facts.RunsTonight)
                info.ButcherStatus = MachineLogic.OtherStatus(OtherKind.AutoButcher, OutputFacts(butcher, butcherCount, ctx));
            if (net)
            {
                // 有原因的晚上不扣電（回收機、拆解機缺料，再包裝機沒有贓物，彈藥復裝機缺哪一樣都是；1.8.1 的「沒事做」NothingToDo 這一版拿掉）。
                // 例外是彈藥復裝機裝填缺料、但今晚會清洗（facts.CleanPending）：遊戲清洗那段照扣電。
                // Module Programmer 一般版存滿在 ReadPower 就把耗電算 0、不判紅了（power.Use 是 0）
                int draw = Rules.TonightDraw(facts.RunsTonight, info.Reason, info.Insufficient, power.Use, facts.CleanPending);
                bool drawFirst = MachineLogic.DrawsPowerEarly(m.identifier);
                info.TonightNet = Rules.TonightNet(info.Energy, power.Max, power.Income, draw, drawFirst);
                // 負的時候接著寫還撐幾天：假設之後每晚的收入、耗電都和今晚一樣，用同一組數字往後算。
                // 高級渦輪增壓器充滿就不再扣電：電撐得到充滿時不寫天數（Rules.TurboNights；turbo 是 null 的照舊）
                if (info.TonightNet < 0) info.NightsLeft = Rules.TurboNights(turbo, Rules.NightsLeft(info.Energy, power.Max, power.Income, draw, drawFirst));
            }
            // 進度只給那一行用：開關關掉時不讀點數（只畫圖示的那一輪也是）
            if (!ctx.D.MachineProgress) return info;
            // 彈藥復裝機：彈藥天數（材料全部用完要幾晚）、清洗天數兩行，FillAmmoPress 算好（今晚會跑時才有），
            // 不走下面一般機器的剩幾天（目前這一發的進度）
            if (kind == MachineKind.AmmoPress)
            {
                info.AmmoDays = facts.AmmoDays;
                info.CleaningDays = facts.CleaningDays;
                return info;
            }
            if (progress == ProgressKind.Working)
            {
                var (current, target) = MachineProgressHelper.GetProgress(m);
                info.HasProgress = true;
                info.ProgressCurrent = current;
                info.ProgressTarget = target;
            }
            else if (progress == ProgressKind.Starting && facts.StartTarget > 0)
            {
                // 今晚開始：遊戲開始時目前歸 0、目標設成 StartTarget，同一晚接著加一次每晚點數
                info.HasProgress = true;
                info.ProgressCurrent = 0;
                info.ProgressTarget = facts.StartTarget;
            }
            else if (progress == ProgressKind.Items && facts.InputUnits > 0 && facts.ItemsPerNight > 0)
            {
                // 回收機：沒有點數，把件數當目標、每晚件數當速度，剩幾天照同一個 Rules.DaysLeft 算（目前 0：件數 ÷ 每晚件數進一，最少 1）
                info.HasProgress = true;
                info.ProgressCurrent = 0;
                info.ProgressTarget = facts.InputUnits;
                info.ProgressSpeed = facts.ItemsPerNight;
                return info;
            }
            if (info.HasProgress)
            {
                // 每晚加多少點（ContinueProgressTypeMachine 讀的同一個 tag）。模組會改它：就緒時模組格沒鎖、玩家換模組會跟著變，
                // 解序器運作中也不鎖，劣化、學習演算法、超頻模組每晚做完也會改效能，所以剩幾天是照「現在的」點數算
                info.ProgressSpeed = m.GetTagReadonly(MachineProgressHelper.CURRENT_PROCESSING_SPEED_TAG).GetInt();
            }
            return info;
        }

        /// <summary>
        /// 高級、超科技渦輪增壓器：儲能 CURRENT_CHARGE_TAG、就緒 TURBO_READY_TAG（IsTag，不配置）、
        /// 每晚充多少（高級固定 5；超科技是 HYPERTECH_CHARGE_RATE_TAG，≤ 0 當 5，和遊戲 GetHypertechChargeRate 同一個規則）。
        /// 數字用 ItemReader.TagInt 讀：新的增壓器沒有 CURRENT_CHARGE_TAG（第一次充能才建），1.5.0 以前用 GetTagReadonly 讀會在物品上建一個空的（遊戲提示框也一樣，無害），
        /// ReadTagInt 不建、不配置。三個 tag 名稱是遊戲的常數（const，編進 mod）。
        /// RunsTonight 等判斷完才填（Read）。
        /// </summary>
        static TurboInfo ReadTurbo(GameItem m)
        {
            bool hyper = m.identifier == MachineLogic.TurboBoosterHypertechId;
            int rate = hyper ? ItemReader.TagInt(m, MachineTurboBoosterAdv.HYPERTECH_CHARGE_RATE_TAG) : MachineLogic.TurboBaseRate;
            return new TurboInfo
            {
                Kind = hyper ? TurboKind.Hypertech : TurboKind.Advanced,
                Charge = ItemReader.TagInt(m, MachineTurboBoosterAdv.CURRENT_CHARGE_TAG),
                Ready = m.IsTag(MachineTurboBoosterAdv.TURBO_READY_TAG),
                Rate = rate > 0 ? rate : MachineLogic.TurboBaseRate,
            };
        }

        /// <summary>
        /// 輸出區的成品數：直接放在輸出區的物品，堆疊數量（unitCount）加起來；進料斗、出料斗（HopperHelper.IsHopper，
        /// 遊戲認料斗的 tag）不算（一件算幾個在 MachineLogic.OutputUnits）。單格的有東西就是那一格的數量。
        /// 拆解機產出的壓塊一個算 1 個（和格子裡看到的一樣，裡面幾件不算）。
        /// </summary>
        static int OutputCount(GameInventory inv)
        {
            if (inv == null) return 0;
            long n = 0;
            foreach (var it in inv.childItems)
                if (it != null) n += MachineLogic.OutputUnits(HopperHelper.IsHopper(it), it.unitCount);
            return (int)Math.Min(n, int.MaxValue);
        }

        /// <summary>
        /// 沒有電池槽、有輸出區的自動屠宰機與化學製劑成型機輸出區的成品數：MachineLogic.OutputSlot 那一格，和機器的成品數同一套（OutputCount，料斗不算）。
        /// 沒有那一格（不是這兩台、遊戲改了排法）是 0。GetBodyStorage 收集儲存區、childItems 都會新建清單：呼叫端只在用得到時叫。
        /// </summary>
        internal static int OwnOutput(GameItem m)
        {
            int slot = MachineLogic.OutputSlot(m.identifier);
            return slot >= 0 ? OutputCount(Body(m, slot) as GameInventory) : 0;
        }

        /// <summary>
        /// 動物籠（MachineLogic.CageButcherStorage）、循環水養殖系統（RasButcherStorage）插槽裡的自動屠宰機；沒裝、裝的不是屠宰機（ItemReader.OtherKindOf：
        /// identifier＋AUTO_BUTCHER_TAG、沒壞）回 null。插槽照 PanelSlot 找（不配置）：遊戲的 AnimalCage.GetButcherSlot、MachineRAS.GetButcherSlot 走 children、
        /// 每次配置，找不到（遊戲改了排法）才叫它們（照飼料分配器的 DispenserSlot、FeedReader.CageSlot）。
        /// </summary>
        internal static GameItem HostedButcher(GameItem host, int storage)
        {
            var slot = PanelSlot(host, storage)
                ?? (storage == MachineLogic.CageButcherStorage ? AnimalCage.GetButcherSlot(host) : MachineRAS.GetButcherSlot(host));
            var b = slot?.childItem;
            return b != null && ItemReader.OtherKindOf(b) == OtherKind.AutoButcher ? b : null;
        }

        /// <summary>
        /// 自動屠宰機、化學製劑成型機判斷 ✓ 要的事實（MachineLogic.OtherStatus）：自己的、今晚會跑（ctx.RunsTonight：在店裡各區）、輸出區的成品數。
        /// count 是已經讀好的成品數（-1＝還沒讀：今晚會跑時才讀，客人的、不在店裡的不讀）。ItemReader.Facts、養殖系統插槽裡的屠宰機（Read）共用。
        /// </summary>
        internal static OtherFacts OutputFacts(GameItem m, int count, ReadContext ctx)
        {
            bool owned = GeneralHelper.IsItemOwned(m);
            bool runs = owned && ctx.RunsTonight(m);
            return new OtherFacts { Owned = owned, RunsTonight = runs, OutputCount = !runs ? 0 : count >= 0 ? count : OwnOutput(m) };
        }

        /// <summary>
        /// 電那一行：電池槽裡的東西。電量那行關掉時也照樣讀：紅色的條件（電不夠今晚用）用來寫缺電、
        /// 藏剩幾天，沒有電源也用來藏剩幾天。電那行只寫有容量的電池與有錢可寫的電流轉換器（Rules.AddPower）；
        /// 其他（電池槽空、超科技能源單元、別的 mod 的容量 0 電源、轉換器今晚沒電）不寫那行，這裡照樣算紅字的條件（Insufficient）。
        /// 紅色的條件照遊戲 MachineryHelper.CreateMachineryTooltip → CreatePowerInsufficientTooltip：機器有 machinery／machinery_drawn_power 標記、
        /// 每晚耗電 &gt; 0 才判斷，但耗電換成今晚會扣的電（MachineLogic.ChecksPower：高級渦輪增壓器儲能滿 15、Deal Maker 不判斷，紅字＝今晚缺電，Module Programmer 一般版存滿 144 也不判斷）；沒放東西 → 紅；放的是電源 → 電流轉換器看今晚有沒有電（ReadConverter），超科技能源單元看
        /// HypertechBatteryHelper.CanSupply，別的 mod 的容量 0 電源看 PowerHelper.CanDrawPowerSource，
        /// 其他電池照 CanDrawPowerSource 的比較，但電量用「現在＋今晚機器用電前一定會充進來的」（PowerReader 的 Early；
        /// 遊戲的提示框照樣寫能量不足時這裡不紅；在 early 那一輪就用電的機器 MachineLogic.DrawsPowerEarly 早充算 0，照遊戲原本的判斷）；
        /// 夠不夠用照舊和 machinery_drawn_power 比。放的不是電源（照理放不進去）→ 遊戲不警告。
        /// 今晚的電力收支要的值另外回傳（Read 在判斷完原因後交給 Rules.TonightDraw、TonightNet）：容量（Max）、
        /// 今晚會充進這顆電池的（Income，PowerReader 的 Early；機器電池槽裡的電池 Total 和 Early 一樣，充能器只充放在它裡面的電池）、
        /// 今晚會運作時扣多少電（Use，MachineLogic.NightlyPowerUse）。Income 一律是真正的早充：在 early 那一輪用電的機器只有「判斷夠不夠用」的早充算 0，收入照算。
        /// 用得到充電表的電量那行（紅字）、原因（缺電看紅字）、進度（剩幾天藏不藏看紅字）、機器的今晚收支都關掉、也不畫狀態圖示（缺電的 ⚠ 看紅字）時
        /// 不建表（看不到，紅字只看現在的電量）。
        /// </summary>
        static (int Max, long Income, int Use) ReadPower(GameItem m, GameSlotInventory slot, MachineInfo info, ReadContext ctx, TurboInfo turboInfo,
            bool forceCharge = false)
        {
            int draw = m.GetTagReadonly("machinery_drawn_power").GetInt();
            // 渦輪增壓器的儲能（高級滿 15 就不扣電；MachineLogic.NightlyPowerUse 只看高級的）：Read 已經讀好（ReadTurbo），判紅與收支共用這一次。
            // 其他機器是 0
            int turbo = turboInfo != null ? turboInfo.Charge : 0;
            int use = MachineLogic.NightlyPowerUse(m.identifier, draw, turbo);
            bool check = MachineLogic.ChecksPower(m.IsTag("machinery") || m.IsTag("machinery_drawn_power"), m.identifier, draw, turbo);
            // Module Programmer 一般版存滿 144（遊戲 ModuleProgrammerHelper.ChargeForTheNight 直接回去、不扣電）：今晚會扣的電是 0，
            // 和儲能滿 15 的高級渦輪增壓器同一個原則：收支不扣、電那行不紅，所以不寫缺電、不畫 ⚠（電池槽空的也一樣）。超科技版沒有上限，照舊。
            // 只對 Module Programmer 讀充能（ItemReader.TagInt，不建 tag）
            if (MachineLogic.IsModuleProgrammer(m.identifier)
                && MachineLogic.ModuleProgrammerFull(ModuleProgrammerHelper.IsHypertech(m), ItemReader.TagInt(m, ModuleProgrammerHelper.CHARGE_INT)))
            {
                use = 0;
                check = false;
            }
            // 垃圾場藏匿處裡的幻影投影機：遊戲 MachineProjector 的每晚處理先看 HiddenStashHelper.IsInStash，
            // 在藏匿處裡就不啟用、不用電，所以今晚會扣的電是 0：收支不算、不判缺電、不畫 ⚠（同上面存滿的 Module Programmer）。不另外寫原因（很少遇到）。
            // 遊戲每晚也跑停放的、自己的物品（FindAllNightItems），停放時 IsInStash 一樣是 true；只是停放的不在全店清單與畫面上，mod 不讀。
            // IsInStash 往上走父節點、每一層都 new 清單：先比 identifier，再看全店清單裡有沒有藏匿處（ctx.StashInStore），都成立才叫
            if (m.identifier == MachineLogic.MirageProjectorId && ctx.StashInStore && HiddenStashHelper.IsInStash(m))
            {
                use = 0;
                check = false;
            }
            var b = slot.childItem;
            if (b == null)
            {
                info.Power = PowerKind.Empty;
                info.Insufficient = check;
                return (0, 0, use);
            }
            if (!b.IsTag("power_source_item"))
            {
                info.Power = PowerKind.Empty;
                return (0, 0, use);
            }
            // 容量用來分辨有容量的電池與容量 0 的電源（轉換器、超科技能源單元）、算今晚充到哪裡為止；kJ 時不顯示，
            // 「電量單位」選 % 時電那行拿它算比例（1.14.0，info.Capacity）
            int max = b.GetTagReadonly("power_source_item_max_energy").GetInt();
            int energy = b.GetTagReadonly("power_source_item_energy").GetInt();
            var d = ctx.D;
            // 原因那行也要：缺電看紅字，紅字要算進早充，不然「顯示電量」關掉時會誤報缺電
            // forceCharge：魚的窒息中（RasSuffocates）不管開關都要算進早充（和養殖系統本身的缺電一致）
            var charge = forceCharge || d.MachinePower || d.MachineReason || d.MachineProgress || d.MachineTonightNet || ctx.Icons ? ctx.ChargeOf(b) : default;
            // 判斷夠不夠用的早充：在 early 那一輪用電的機器算 0（照遊戲原本的判斷），收入不跟著歸零
            long earlyForCheck = MachineLogic.DrawsPowerEarly(m.identifier) ? 0 : charge.Early;
            bool ok;
            if (CurrentConverterHelper.IsCurrentConverter(b))
            {
                info.Power = PowerKind.Converter;
                ok = ReadConverter(m, b, draw, info, ctx);
            }
            else if (HypertechBatteryHelper.IsHypertechBattery(b))
            {
                // 超科技能源單元：不儲電、不收錢，電那行一律不寫；供不了今晚的耗電時紅字的條件成立（缺電、⚠）。
                // 遊戲的 CanHostDraw 是找機器裡的超科技單元（FindAllChildItems：遞迴、每次新建清單）再 CanSupply(那顆, machinery_drawn_power)；
                // 這裡直接拿電池槽那顆比同一個量。白天按次用電的機器（每晚耗電 0）用一次的量供不供得了不看（沒電源時點開機器就看得到）
                info.Power = PowerKind.NoStorage;
                ok = HypertechBatteryHelper.CanSupply(b, draw);
            }
            else if (max > 0)
            {
                info.Power = PowerKind.Battery;
                info.Energy = energy;
                info.Capacity = max;
                ok = Rules.EnoughAfterEarly(energy, max, earlyForCheck, draw);
            }
            else
            {
                // 別的 mod 的容量 0 電源：照遊戲自己的判斷（PowerHelper.CanDrawPowerSource 會轉給那種電源的規則），和超科技一樣不寫電那行
                info.Power = PowerKind.NoStorage;
                ok = PowerHelper.CanDrawPowerSource(b, draw);
            }
            info.Insufficient = check && !ok;
            return (max, charge.Early, use);
        }

        /// <summary>
        /// 缸裡的魚今晚窒息（1.6.0 第 ② 段，Claude 定的 1）：照這台養殖系統自己的判斷，原因是缺電（MachineLogic.RasSuffocates：今晚會跑、有水、
        /// 電那行紅字；紅字算進早充，所以電鰻自己發的電、能量陣列這些今晚會充的都算），不用遊戲 WillSuffocateTonight 的「現在電池夠不夠」
        /// （MachineHelper.CanPower）。這樣魚的 ⚠ 和養殖系統本身的缺電一定一致。沒有電池槽（不是標準的機器）的當作不窒息。
        /// FishReader 每台每輪最多叫一次（缸的事實存在 ReadContext）；MachineRules.Read 讀到養殖系統時直接用自己判斷出的原因（SeedTank），不叫這裡。
        /// </summary>
        internal static bool RasSuffocates(GameItem ras, bool hasWater, ReadContext ctx)
        {
            var battery = MachineHelper.GetBatterySlot(ras);
            if (battery == null) return false;
            var info = new MachineInfo();
            ReadPower(ras, battery, info, ctx, null, true);
            return MachineLogic.RasSuffocates(ctx.RunsTonight(ras), hasWater, info.Insufficient);
        }

        /// <summary>
        /// 循環水養殖系統裡動物的部分：先把這一缸的事實照這台的判斷填進這一輪的快取（缺電＝原因是缺電），
        /// 再對缸裡每一隻（含魚卵、魚苗）照 FishRules.Icons 數 ⚠、✓，回傳原始的 ⚠ ✓（FishRules.MergeIntoRas 併到什麼都沒有的一份上；機器自己的部分不在這裡）。
        /// 魚造成的 ⚠ 不加原因行（Claude 定的 4）。缸的物品清單（childItems，每次新建）照格子一輪拿一次（ReadContext.ItemsOf，整缸的事實與飼料共用）；
        /// 每隻魚的讀法和畫那隻魚時一樣（FishReader.Read）。
        /// 這一輪有給圖示的設定、而且動物那一邊照設定一定畫不出來（IconSettings.ShowsAnimals）時不數魚：缸的事實照樣先填
        /// （SeedTank：畫缸裡的魚時用的是這台判斷出的缺電，順便填快取的那一步不省，免得魚的窒息中和養殖系統的缺電不一致）。全店快照（沒有設定）照樣數。
        /// </summary>
        static ItemStatus WithFish(GameItem m, MachineInfo info, ReadContext ctx)
        {
            var grid = MachineRAS.GetTankGrid(m);
            if (grid == null) return default;
            FishReader.SeedTank(grid, m, ctx, info.Reason == Reason.NoPower);
            if (ctx.IconSet != null && !ctx.IconSet.ShowsAnimals) return default;
            int warnings = 0, done = 0;
            foreach (var stock in ctx.ItemsOf(grid))
            {
                var species = FishReader.SpeciesOf(stock);
                if (species == null) continue;
                var icons = FishRules.Icons(FishReader.Read(stock, species, ctx, true, false, out var tank), tank);
                if (icons.Icon == StatusIcon.Warning) warnings++;
                if (icons.Done) done++;
            }
            return FishRules.MergeIntoRas(default, warnings, done);
        }

        /// <summary>
        /// 電池槽裡是電流轉換器：今晚有沒有電（回傳值；紅字＝每晚耗電的機器沒電）與電那行的錢（info.PowerCost，不含信用點圖示）。
        /// - 有每晚耗電（machinery_drawn_power &gt; 0，CurrentConverterHelper.GetHostUsage）：有電＝開著、沒停電、服務今晚會啟用
        ///   （ReadContext.ConverterServiceTonight，照打烊時的 UpdateServiceCost 預測；剛買第一顆的那天也算有電）。有電時寫今晚的電費＝耗電 × 遊戲的費率
        ///   （GetRate：含電子元件升級、王爾德的電力劫持；Rules.Credits 捨去到兩位小數）。今晚不會跑也照寫（遊戲照收）；不扣反應爐的存電
        ///   （照遊戲轉換器提示框的原價：扣了不好算，存電夠時還會變成 0）。
        /// - 白天按次用電（瓶子印表機、改造體掃描器，沒有每晚耗電）：白天遊戲的 CanSupply 不看服務（只看開著、沒停電、付得起），
        ///   每晚又不用電，所以服務沒啟用照樣寫用一次的價錢（遊戲的 ToCredits，每次各自進位；瓶子印表機寫已經解鎖的幾種）；關著或停電時不寫電那行、
        ///   不紅（和這類機器電池槽空著一樣，今晚沒有東西會因為沒電而停）。白天的也不扣反應爐的存電（和每晚的同一個原則）。
        /// 其他沒有每晚耗電、也不是上面兩台的（別的 mod 的機器）沒有能寫的價錢，不寫電那行。
        /// 每晚耗電的機器今晚沒電時也不寫（PowerCost 是 null），紅字的條件照舊成立（缺電、⚠）。
        /// 放在垃圾場藏匿處裡的轉換器（機器整台放在藏匿處裡）當作沒電：遊戲 CurrentConverterHelper.CanSupply 在藏匿處裡回 false
        /// （白天、晚上都是），所以每晚耗電的機器照上面的沒電處理，白天按次用電的照「關著或停電」不寫電那行。不另外寫原因。
        /// 停放的藏匿處裡的轉換器 IsInStash 一樣是 true（遊戲每晚也跑停放的、自己的物品），只是停放的物品不在全店清單與畫面上，mod 不讀它們。
        /// HiddenStashHelper.IsInStash 往上走父節點、每一層都 new 清單，所以只在全店清單裡有藏匿處時（ctx.StashInStore）才叫；平常一律當作不在藏匿處。
        /// </summary>
        static bool ReadConverter(GameItem m, GameItem converter, int draw, MachineInfo info, ReadContext ctx)
        {
            bool powered = CurrentConverterHelper.IsOn(converter) && !CurrentConverterHelper.IsBlackedOut()
                && !(ctx.StashInStore && HiddenStashHelper.IsInStash(converter));
            // 錢只給電那行用（「顯示機器電量」）：只畫圖示的那一輪（Display 全關）、全店快照重建時不組字串；今晚有沒有電（紅字、缺電、⚠）照舊判斷
            bool text = ctx.D.MachinePower;
            if (draw > 0)
            {
                bool tonight = powered && ctx.ConverterServiceTonight();
                if (tonight && text) info.PowerCost = Rules.Credits(CurrentConverterHelper.GetHostUsage(m), CurrentConverterHelper.GetRate(converter));
                return tonight;
            }
            if (powered && text)
            {
                var uses = PerUseEnergies(m);
                if (uses.Count > 0)
                {
                    float rate = CurrentConverterHelper.GetRate(converter);
                    var credits = new List<int>(uses.Count);
                    foreach (int kj in uses) credits.Add(CurrentConverterHelper.ToCredits(kj, rate));
                    info.PowerCost = Rules.CreditList(credits);
                }
            }
            return true; // 沒有每晚耗電：今晚不會因為沒電而停（不紅；ChecksPower 本來也不判斷）
        }

        /// <summary>
        /// 白天按次用電的機器用一次要多少電（Rules.PerUseEnergies；量與解鎖照遊戲的常數與方法）。其他機器是空的。
        /// 解鎖只有瓶子印表機才讀（其他機器傳 false，Rules.PerUseEnergies 本來就只在瓶子印表機看這兩個）：IsNormalUnlocked、IsLargeUnlocked 走 GetTagReadonly，
        /// 不存在的 tag 會被 TagSystem.GetTag 先建進字典，在別的機器上叫會多出一個沒啟用的空 tag（GPT 審查 2026-12-03 #2）。
        /// </summary>
        static List<int> PerUseEnergies(GameItem m)
        {
            bool printer = m.identifier == MachineLogic.BottlePrinterId;
            return Rules.PerUseEnergies(m.identifier,
                printer && MachineBottlePrinter.IsNormalUnlocked(m), printer && MachineBottlePrinter.IsLargeUnlocked(m),
                MachineBottlePrinter.SMALL_PRINT_COST, MachineBottlePrinter.NORMAL_PRINT_COST, MachineBottlePrinter.LARGE_PRINT_COST,
                AugScanner.ACTIVATION_COST);
        }

        /// <summary>照機器種類填判斷要的資料（各機器的儲存區編號照遊戲的機器視窗，判斷照各機器每晚的處理）。</summary>
        static void Fill(MachineKind kind, GameItem m, MachineFacts f, ReadContext ctx)
        {
            switch (kind)
            {
                case MachineKind.Purifier:
                {
                    // 0 電池、1 模組、2 容器、3 說明
                    var bottle = Container(m, f);
                    if (bottle == null || f.ContainerTotal <= 0) return;
                    // 掃描器頁「要求有水質掃描器」勾著又沒有掃描器：容器不空之後的「已淨化完」「缺水」不判斷（照會運作算），上限與雜質不用讀
                    if (!ctx.CompositionKnown())
                    {
                        f.CompositionUnknown = true;
                        return;
                    }
                    f.PurifierCap = MachinePurifier.GetMaxPurityCap(MachineryHelper.GetCurrentQualityBonus(m));
                    foreach (var liquid in Liquid.Liquids)
                        if (liquid.identifier != "water" && liquid.canBeRemovedByPurifier)
                        {
                            int part = bottle.GetTagReadonly(liquid.currentPart).GetInt();
                            if (part > 0) f.PurifierRemovable += part;
                        }
                    return;
                }
                case MachineKind.MoistureFarm:
                {
                    // 0 電池、1 模組、2 容器
                    var bottle = Container(m, f);
                    if (bottle != null) f.FreeCapacity = WaterHelper.GetFreeCapacity(bottle);
                    return;
                }
                case MachineKind.Evaporator:
                {
                    // 0 電池、1 模組、2 容器、3 餾出液、4 說明。餾出液格不讀：✓ 只看輸入的容器
                    var bottle = Container(m, f);
                    if (bottle == null) return;
                    // 掃描器頁「要求有水質掃描器」勾著又沒有掃描器：容器不空時的「缺水」（沒有會蒸發的液體）不判斷，照會運作算；容器空了照常
                    if (f.ContainerTotal > 0 && !ctx.CompositionKnown())
                    {
                        f.CompositionUnknown = true;
                        return;
                    }
                    f.Evaporable = MachineEvaporator.CanEvaporateContainer(bottle);
                    return;
                }
                case MachineKind.Furnace:
                {
                    // 0 電池、1 模組、2 材料、3 產出、4 說明。材料數的是件數（101-Rev2 的 MachineFurnace 78～80、135～136 行）：
                    // 廢金屬、垃圾照 MaterialCompactorHelper.CountUnits（散裝一個 1 件、壓縮品照裡面的件數，CountUnits），礦照舊數物品個數
                    var modules = Inv(m, 1);
                    var input = Inv(m, 2);
                    var output = Body(m, 3) as GameGridInventory;
                    f.OreCount = CountUnits(input, MachineLogic.ScrapMetalId) + CountIds(input, MachineLogic.OreId);
                    f.JunkCount = CountUnits(input, MachineLogic.JunkId);
                    f.BlastModule = HasId(modules, "furnace_module_blast");
                    f.JunkModule = HasId(modules, "furnace_module_junk");
                    f.OutputFitsIngot = Fits(output, "metal_ingot");
                    f.OutputFitsScrap = Fits(output, "scrap_metal");
                    return;
                }
                case MachineKind.Printer:
                {
                    // 0 電池、1 模組、2 材料、3 晶片、4 產出、5 說明
                    f.State = MachineProgressHelper.GetMachineState(m) ?? "";
                    var chip = SlotItem(m, 3);
                    f.HasChip = chip != null;
                    if (chip == null) return;
                    // 沒選配方的可編程晶片：遊戲 101-Rev2 起要 PROGRESS_ITEM_TAG 才開始（MachinePrinter 153 行），判到這裡就停，
                    // 不對它叫 HasRequiredAdditionalItems、CanStart（它沒有要的材料與標記，算出來沒意義），也沒有目標點數
                    f.ChipHasRecipe = chip.IsTag(MachineProgressHelper.PROGRESS_ITEM_TAG);
                    if (!f.ChipHasRecipe) return;
                    f.HasRequiredItems = MachineProgressHelper.HasRequiredAdditionalItems(chip, Children(Inv(m, 2)));
                    f.CanStart = PrinterCanStart(chip, m, Inv(m, 1));
                    f.StartTarget = ChipTarget(chip);
                    return;
                }
                case MachineKind.Desequencer:
                {
                    // 0 電池、1 模組、2 晶片、3 輸入（鑰匙卡）、4 產出
                    f.State = m.GetTagReadonly("DESEQUENCER_STATE_TAG").GetString() ?? "";
                    var card = SlotItem(m, 3);
                    f.HasCard = card != null;
                    var chip = SlotItem(m, 2);
                    f.HasChip = chip != null;
                    // 卡能不能寫（101-Rev2 的 CanWriteOn）：沒卡、沒晶片時判斷順序先停在那兩個，不用算
                    f.CardWritable = card != null && chip != null && CanWriteOn(card, chip);
                    f.OutputOccupied = SlotItem(m, 4) != null;
                    if (chip != null) f.StartTarget = ChipTarget(chip);
                    return;
                }
                case MachineKind.Hydroponic:
                {
                    // 0 電池、1 模組、2 水、3 種子、4 產出、5 說明。水夠不夠照抄遊戲 private 的 CanWater；
                    // 每輪用水量會配置記憶體（GetStatMultiplier），存在快照裡（ctx.SeedOf）
                    f.State = MachineProgressHelper.GetMachineState(m) ?? "";
                    var seed = SlotItem(m, 3);
                    f.HasSeed = seed != null;
                    if (seed == null)
                    {
                        // 沒種子時的缺水（1.14.0）：只在「顯示原因」最多 2／3 個時看，只寫確定不夠的（沒容器，或容器裡 0 ml）。
                        // 原版的 7 種種子每輪最少 20 ml（水蘆葦）；但 DNA 編輯器疊很多級「耐旱」時一輪可以是 0 ml（2026-12-25 查 PlantGeneticsHelper），那種 0 ml 也澆得了
                        if (ctx.D.MaxReasons >= 2)
                        {
                            var dry = SlotItem(m, 2);
                            f.WaterSlotDry = dry == null || WaterHelper.GetCurrentCapacityML(dry) <= 0;
                        }
                        return;
                    }
                    var w = SlotItem(m, 2);
                    f.EnoughWater = w != null && WaterHelper.GetCurrentCapacityML(w) >= ctx.SeedOf(seed).WaterUse;
                    if (f.State == MachineLogic.StateReady) f.StartTarget = SeedTarget(seed);
                    return;
                }
                case MachineKind.DnaManipulator:
                {
                    // 0 電池、1 模組、2 輸入資料碟、3 種子、4 輸出資料碟；PlanOperation 遊戲的提示框也叫（唯讀）
                    f.State = MachineProgressHelper.GetMachineState(m) ?? "";
                    if (f.State != MachineLogic.StateReady) return;
                    f.HasSeed = SlotItem(m, 3) != null;
                    // 沒種子時的缺資料碟（1.14.0）：只在「顯示原因」最多 2／3 個時看。照 PlanOperation 看碟的那一半（遊戲 204～255 行）：
                    // 輸入碟寫過的、或輸出碟是空白或寫過的才算有能用的碟（PlanOperation 沒種子時直接回 null，不看碟，所以自己看）
                    if (!f.HasSeed && ctx.D.MaxReasons >= 2)
                    {
                        var input = SlotItem(m, 2);
                        var output = SlotItem(m, 4);
                        f.HasUsableDisk = PlantGeneticsHelper.IsWrittenDisk(input) || PlantGeneticsHelper.IsBlankDisk(output) || PlantGeneticsHelper.IsWrittenDisk(output);
                    }
                    var plan = MachineDnaManipulator.PlanOperation(m);
                    f.HasPlan = plan != null;
                    f.PlanBlocked = plan != null && !string.IsNullOrEmpty(plan.blockedReason);
                    // 開始時的目標：StartOperation 傳給 StartProgressTypeMachine(machine, plan.progress) 的
                    if (plan != null) f.StartTarget = plan.progress;
                    return;
                }
                case MachineKind.Fridge:
                    // 0 電池、1 冷藏、2 冷凍（沒有模組格）
                    f.UsableCount = Children(Inv(m, 1)).Count + Children(Inv(m, 2)).Count;
                    return;
                case MachineKind.VendingMachine:
                    // 0 電池、1 庫存
                    f.UsableCount = Children(VendingMachineHelper.GetVendingInventory(m)).Count;
                    return;
                case MachineKind.VendingFountain:
                    // 0 電池、1～3 三種水
                    for (int i = 1; i <= 3; i++)
                        if (Body(m, i) is GameSlotInventory slot && !VendingFountainHelper.IsSourceEmpty(slot)) f.UsableCount++;
                    return;
                case MachineKind.WineRack:
                {
                    // 0 電池、1 模組、2 酒
                    var wine = Inv(m, 2);
                    f.UsableCount = wine == null ? 0 : GraphUtils.FindAllChildrenType<GameItem>(wine, MachineWineRack.CanAgeWine).Count;
                    return;
                }
                case MachineKind.Ras:
                    // 0 電池、1 水箱、2 濾水器（4 格，RasFilters）、3 飼料分配器、4 魚缸。濾材在 Read 已經讀好（Filters）
                    f.RasHasWater = MachineRAS.HasWater(m);
                    f.RasHasLiveStock = MachineRAS.HasLiveStock(m);
                    return;
                case MachineKind.Recycler:
                    FillRecycler(m, f, ctx);
                    return;
                case MachineKind.AmmoPress:
                    FillAmmoPress(m, f, ctx);
                    return;
                case MachineKind.Repackager:
                    // 只有電池槽：旁邊沒有碰到的自己的贓物就是沒有贓物（遊戲 RunNight 那晚不扣電）
                    f.HasInput = RepackagerHasTargets(m);
                    return;
                case MachineKind.Deconstructor:
                {
                    // 0 電池、1 模組、2 輸入、3 產出、4 說明。遊戲 DeconstructorHelper.RunNight 對輸入格第一個自己的、有 RUINED_MACHINE_V2_TAG 的東西
                    // （MayEnterInput）一定扣電，沒有就不扣；料斗沒有這個 tag，自然不算。拿不到輸入格當作有事做（寧可照算耗電）
                    var input = Inv(m, 2);
                    if (input == null) { f.HasInput = true; return; }
                    foreach (var it in input.childItems)
                        if (it != null && GeneralHelper.IsItemOwned(it) && it.IsTag(RuinedMachineTag)) { f.HasInput = true; return; }
                    return;
                }
            }
        }

        /// <summary>
        /// 回收機（0 電池、1 模組、2 輸入、3 產出、4 說明）：輸入格裡有沒有料斗以外的東西（HasInput），「顯示進度」開著時另外數件數與每晚件數。
        /// 遊戲 RecyclerHelper.RunNight 是第一件有配方（FindRecipe）的才扣電，沒有配方的跳過。mod 不叫 FindRecipe（第一次叫會建配方表，
        /// 過程中建物品再銷毀），輸入格又只放得進有配方的（MayEnterInput），
        /// 只有玩家自己的料斗不受這個限制（HopperHelper.MayBypassGridRules）、每晚被跳過，所以「料斗以外有東西」＝今晚會動。
        /// 件數照遊戲 851 行（MachineLogic.RecyclerUnits：壓縮材料照裡面的件數、其他照堆疊數量），全用字串認壓縮材料（和熔爐的 CountUnits 一樣）；
        /// 每晚件數照抄 GetItemsPerNight（MachineLogic.RecyclerItemsPerNight），性能加成用 ItemReader.TagInt 讀（遊戲的 GetCurrentPerformanceBonus 走
        /// GetTagReadonly，每次複製一份；值一樣）。料斗晚上補料不預測（已知限制）。拿不到輸入格當作有事做（寧可照算耗電），不寫剩幾天。
        /// </summary>
        static void FillRecycler(GameItem m, MachineFacts f, ReadContext ctx)
        {
            var input = Inv(m, 2);
            if (input == null) { f.HasInput = true; return; }
            bool count = ctx.D.MachineProgress;
            long units = 0;
            foreach (var it in input.childItems)
            {
                if (it == null || HopperHelper.IsHopper(it)) continue;
                f.HasInput = true;
                // 剩幾天只給那一行用：開關關掉時看到一件就夠了
                if (!count) return;
                bool packed = MachineLogic.IsCompactedId(it.identifier) && it.IsTag(MachineLogic.CompactedTag);
                units += MachineLogic.RecyclerUnits(packed, packed ? ItemReader.TagInt(it, MachineLogic.CompactedCountTag) : 0, it.unitCount);
            }
            if (!f.HasInput) return;
            f.InputUnits = (int)Math.Min(units, int.MaxValue);
            f.ItemsPerNight = MachineLogic.RecyclerItemsPerNight(ItemReader.TagInt(m, ModuleHelper.TOTAL_PERCENTAGE_PERFORMANCE_BONUS_INT));
        }

        /// <summary>
        /// 解序器輸入格的卡能不能寫（照遊戲 MachineDesequencer.CanWriteOn，101-Rev2 的 221～228 行）：駭客空白門卡（HACKED_KEYCARD_TAG，
        /// HackedKeycardHelper.IsHackedKeycard）要晶片的 DESEQUENCER_TARGET_ID_TAG（要寫的門卡 identifier）在它能寫的清單裡（HackedKeycardWritable）；
        /// 其他要是鑰匙卡（ACCESS_CARD；駭客卡是 TOOL 類，不是 ACCESS_CARD）。tag 名稱是遊戲的常數，自己寫字串。
        /// </summary>
        static bool CanWriteOn(GameItem card, GameItem chip) =>
            card.IsTag(HackedKeycardTag) ? HackedKeycardWritable(chip) : card.IsGameItemType("ACCESS_CARD");

        /// <summary>
        /// 解序器資訊框那行的字（判斷在 ModuleRules.DesequencerChipIndex）：機器的狀態（MachineDesequencer.DESEQUENCER_STATE_TAG）是解序中時，
        /// 讀機器自己記的門卡（DESEQUENCER_TARGET_ID_TAG：開始解序時從晶片抄過來的；晶片格沒有鎖，解序中換掉、拿走晶片都不影響要寫的門卡），
        /// 晶片格不讀；沒在解序時讀晶片格（2 號：0 電池、1 模組、2 晶片、3 輸入、4 產出）的晶片。都用 ItemReader.TagString 讀（不配置、不建 tag）。
        /// 認不得（別的 mod 的晶片或門卡）、沒裝回 null（不寫那行）。
        /// </summary>
        static string DesequencerChip(GameItem m, Strings s)
        {
            string state = ItemReader.TagString(m, DesequencerStateTag);
            bool working = ModuleRules.IsDesequencing(state);
            int index = ModuleRules.DesequencerChipIndex(state, working ? ItemReader.TagString(m, DesequencerTargetTag) : null,
                working ? -1 : ItemReader.CryptoChipIndex(SlotItem(m, 2)));
            return ModuleRules.CryptoChipText(s, index);
        }

        /// <summary>解序器的狀態（MachineDesequencer.DESEQUENCER_STATE_TAG：STATE_READY／STATE_DESEQUENCING）。</summary>
        const string DesequencerStateTag = "DESEQUENCER_STATE_TAG";

        /// <summary>駭客空白門卡的 tag（HackedKeycardHelper.HACKED_KEYCARD_TAG）與晶片上要寫的門卡（DESEQUENCER_TARGET_ID_TAG；解序中的解序器本身也記一份）。</summary>
        const string HackedKeycardTag = "HACKED_KEYCARD_TAG", DesequencerTargetTag = "DESEQUENCER_TARGET_ID_TAG";

        /// <summary>
        /// 駭客空白門卡能不能寫這片晶片的門卡（遊戲 HackedKeycardHelper.GetKeycardLockId(門卡 identifier) != null：查靜態字典 KeycardLockIds，
        /// 101-Rev5 的 142～153 行，只讀）。字典是遊戲的資料，不抄（遊戲加門卡時跟著變）。
        /// 晶片上的門卡 identifier 用 ItemReader.TagString 讀（不建 tag；遊戲是 GetTagReadonly(...).GetString()，沒有時是 null／""，查字典都是 null）。
        /// 1.8.1 為了同時支援 100-Rev13，把這個呼叫包在不內聯的小方法、接 TypeLoadException；預設分支也是 101 以後拿掉了。
        /// </summary>
        static bool HackedKeycardWritable(GameItem chip) =>
            HackedKeycardHelper.GetKeycardLockId(ItemReader.TagString(chip, DesequencerTargetTag)) != null;

        /// <summary>Deconstructor 收的壞掉的機器（DeconstructorHelper.MayEnterInput 看的 tag）。</summary>
        const string RuinedMachineTag = "RUINED_MACHINE_V2_TAG";

        /// <summary>
        /// Repackager 今晚有沒有東西可以降熱度（遊戲 RepackagerHelper.RunNight，187～203 行：GetTargets(tool) 是空的就不扣電）。
        /// 結果和遊戲的 RepackagerHelper.GetTargets(tool).Count &gt; 0 一樣（101-Rev2 的 166～186 行），只是不建整份清單：同一格裡的別件物品、
        /// 是贓物（StolenHelper.IsStolenItem）、是自己的（GeneralHelper.IsItemOwned）、和 tool 相鄰（GameItem.IsAdjacent，和 GetTargets 走的
        /// FindAdjacentType 同一個判斷）、碰到的邊數（RepackagerHelper.CountTouchingSides，public）&gt; 0，有一件就是有事做（條件都沒有副作用，順序不影響結果）。
        /// 不叫 GetTargets（GPT 發布審查 #3）：格子的 childItems 每次讀都複製一份清單（GameGridInventory 56 行），GetTargets 對同一格
        /// 每件物品叫 IsAdjacent、每次又讀兩次 childItems（445、449 行），一次約 2N² 個參考，我們每次重算（狀態圖示一直顯示時約 0.25 秒）都叫。
        /// 這裡只讀一次清單，不配置的條件先看（贓物、自己的、CountTouchingSides 只看形狀），最後才看會複製清單的 IsAdjacent，找到第一件就停：
        /// Repackager 旁邊常常擺著贓物，碰到的才會走到 IsAdjacent（2026-12-09 只讀審查後）。
        /// 1.8.1 為了同時支援 100-Rev13 包在不內聯的小方法、接 TypeLoadException，決定 528 拿掉。
        /// 1.8.1 只用來把沒事做的晚上耗電算 0；這一版起是再包裝機的原因「沒有贓物」（Fill）。
        /// 贓物身上的綠字另外在 AddHeatDrops 照同一組條件算（那邊要每一件的邊數，不能找到一件就停）。
        /// </summary>
        static bool RepackagerHasTargets(GameItem tool)
        {
            if (tool == null || tool.parentInventory == null) return false;
            foreach (var item in tool.parentInventory.childItems)
                if (item != null && item != tool && StolenHelper.IsStolenItem(item) && GeneralHelper.IsItemOwned(item)
                    && RepackagerHelper.CountTouchingSides(tool, item) > 0 && tool.IsAdjacent(item))
                    return true;
            return false;
        }

        /// <summary>
        /// 彈藥復裝機的 tag（AmmoPressHelper、MachineProgressHelper 的常數；這裡寫字串，和 Deconstructor 的 RuinedMachineTag 一樣）：
        /// 狀態、清洗中的產出 id、清洗的目標與進度、每晚點數的副本（CURRENT_PROCESSING_SPEED_TAG，只在叫不到 GetSpeed 時讀，AmmoSpeed）、
        /// 在裝的那一發的進度與目標（MachineProgressHelper.GetProgress 讀的）；零件的 tag（IsComponent、GetUsesLeft、GetCaliber、彈頭與用過彈殼的欄位）。
        /// </summary>
        const string StateTag = "MACHINE_STATE_TAG", AmmoCleanOutputTag = "AMMO_PRESS_CLEAN_OUTPUT_ID_STRING", AmmoCleanTargetTag = "AMMO_PRESS_CLEAN_TARGET_INT",
            AmmoCleanProgressTag = "AMMO_PRESS_CLEAN_PROGRESS_INT", ProcessingSpeedTag = "CURRENT_PROCESSING_SPEED_TAG",
            ProgressCurrentTag = "MACHINE_PROGRESS_CURRENT_TAG", ProgressTargetTag = "MACHINE_PROGRESS_TARGET_TAG";
        const string ComponentTag = "RELOAD_COMPONENT_TAG", ComponentKindTag = "RELOAD_COMPONENT_KIND_STRING", ComponentSingleTag = "RELOAD_COMPONENT_SINGLE_TAG",
            UseCountTag = "CURRENT_USE_COUNT_INT", CaliberTag = "RELOAD_COMPONENT_CALIBER_INT", NoPrimerTag = "RELOAD_PROJECTILE_NO_PRIMER_TAG",
            PowderUsesTag = "RELOAD_PROJECTILE_POWDER_USES_INT", ProjectileWorkTag = "RELOAD_PROJECTILE_WORK_INT", AmmoIdTag = "RELOAD_PROJECTILE_AMMO_ID_STRING",
            CleanIdTag = "RELOAD_USED_CASING_CLEAN_ID_STRING", CleanWorkTag = "RELOAD_USED_CASING_WORK_INT";

        /// <summary>
        /// 讀彈藥復裝機格子時重複用的清單（每台每輪清空再填，不每次配置；只在主執行緒讀物品）。AmmoPart 只放數字與遊戲的種類字串，
        /// 不留遊戲物件的參照；讀完照樣清掉。
        /// </summary>
        static readonly List<AmmoPart> _projectiles = new List<AmmoPart>(), _powders = new List<AmmoPart>(), _casings = new List<AmmoPart>(),
            _primers = new List<AmmoPart>(), _usedCasings = new List<AmmoPart>();

        /// <summary>
        /// 彈藥復裝機（0 電池、1 彈頭、2 火藥、3 彈殼、4 底火、5 產出、6 清洗輸入、7 清洗產出，MachineAmmoPress 的 *_STORAGE_INDEX）。
        /// - 狀態（MACHINE_STATE_TAG，ItemReader.TagString：不複製）；不在裝一發時照遊戲 TryFindRound 的挑法算缺哪一樣（MachineLogic.AmmoShortage）。
        /// - 彈藥天數：「顯示進度」開著、裝填做得了（在裝一發，或挑得到今晚開始的一發）時，照遊戲扣料一發一發模擬到材料用完（MachineLogic.AmmoLoadDays）；
        ///   在裝一發時那一發的進度用 TagInt 讀 MACHINE_PROGRESS_CURRENT_TAG／TARGET_TAG（不走 GetProgress 的 GetTagReadonly）。所以在裝一發時也要讀四格。
        /// - 清洗：只在裝填缺料（要知道今晚會不會清洗：💤、缺電與扣電）或「顯示進度」開著（清洗天數）時讀：清洗中（IsCleaning）、
        ///   清洗輸入格有會洗的用過彈殼（AmmoCleanable）就是今晚會清洗（CleanPending）；進度開著時再算洗完要幾天。
        /// - 兩邊的每晚點數叫遊戲的 GetSpeed（AmmoSpeed：101-Rev5 與 Rev6 的值不同；只在進度開著時叫一次）。
        /// 拿不到五個格子之一（遊戲以後改了面板順序）時當作有事做：沒有原因、照算耗電、不寫天數（照 2026-12-08 審查後的「寧可多算耗電」）。
        /// 除了 GetSpeed（只讀一個 int tag、不配置），不叫 AmmoPressHelper（TryFindRound 每次建清單、還叫 DirectoryMaster；GetTagReadonly 每次複製），全用字串讀 tag。
        /// 四格讀進重複用的靜態清單（值型別），模擬直接改清單裡的剩幾次，用完清掉：不配置記憶體。
        /// </summary>
        static void FillAmmoPress(GameItem m, MachineFacts f, ReadContext ctx)
        {
            var projectile = Inv(m, 1);
            var powder = Inv(m, 2);
            var casing = Inv(m, 3);
            var primer = Inv(m, 4);
            var clean = Inv(m, 6);
            if (projectile == null || powder == null || casing == null || primer == null || clean == null) return;
            f.State = ItemReader.TagString(m, StateTag);
            bool working = f.State == MachineLogic.StateWorking;
            bool progress = ctx.D.MachineProgress;
            int speed = progress ? AmmoSpeed(m) : 0;
            // 不在裝一發時要挑下一發（原因）；要寫彈藥天數時在裝一發也要讀四格（之後的每一發）
            if (!working || progress)
            {
                ReadParts(projectile, _projectiles);
                ReadParts(powder, _powders);
                ReadParts(casing, _casings);
                ReadParts(primer, _primers);
                if (!working) f.AmmoShortage = MachineLogic.AmmoShortage(_projectiles, _powders, _casings, _primers, out _);
                // 「顯示原因」最多 2／3 個（1.14.0）：同一份四格再看還缺哪幾樣（第一個和 AmmoShortage 一樣）；要在 AmmoLoadDays 之前（它會改剩幾次）
                if (!working && f.AmmoShortage != Reason.None && ctx.D.MaxReasons >= 2)
                {
                    var more = MachineLogic.AmmoShortages(_projectiles, _powders, _casings, _primers);
                    f.AmmoShortage2 = more.B;
                    f.AmmoShortage3 = more.C;
                }
                if (progress && f.AmmoShortage == Reason.None)
                    f.AmmoDays = MachineLogic.AmmoLoadDays(working, working ? ItemReader.TagInt(m, ProgressCurrentTag) : 0, working ? ItemReader.TagInt(m, ProgressTargetTag) : 0,
                        _projectiles, _powders, _casings, _primers, speed);
                _projectiles.Clear();
                _powders.Clear();
                _casings.Clear();
                _primers.Clear();
            }
            // 裝填開得了（或在裝一發）時清洗不影響原因、圖示、扣電：只有要寫清洗天數時才讀清洗輸入格
            if (f.AmmoShortage == Reason.None && !progress) return;
            bool cleaning = ItemReader.TagString(m, AmmoCleanOutputTag).Length > 0;
            ReadParts(clean, _usedCasings);
            bool pending = cleaning;
            foreach (var p in _usedCasings)
                if (MachineLogic.AmmoCleanable(p)) { pending = true; break; }
            f.CleanPending = pending;
            if (progress && pending)
            {
                long left = MachineLogic.AmmoCleaningLeft(cleaning, ItemReader.TagInt(m, AmmoCleanTargetTag), ItemReader.TagInt(m, AmmoCleanProgressTag), _usedCasings);
                f.CleaningDays = MachineLogic.AmmoCleaningDays(left, speed);
            }
            _usedCasings.Clear();
        }

        /// <summary>
        /// 叫遊戲的 GetSpeed 出過錯（AmmoSpeed）：之後這個工作階段不再叫，直接讀 tag（例外很貴：按住時資訊框每 0.25 秒重算，每台都會問；
        /// 常駐圖示與全店快照用全關的 Display，「顯示進度」關著，不問）。
        /// </summary>
        static bool _ammoSpeedFailed;

        /// <summary>
        /// 彈藥復裝機每晚的點數：叫遊戲的 AmmoPressHelper.GetSpeed（101-Rev5 是 40＋10×速度升級、101-Rev6 改成 80＋…；遊戲每晚裝填、清洗
        /// 與讀檔、升級時的 ApplyUpgrades 都用它）。它只讀一個 int tag（ReadTagInt，不配置）。
        /// 叫不到或出錯（以後遊戲改了這個方法）時 LogOnce、之後不再叫，改讀機器的 CURRENT_PROCESSING_SPEED_TAG（遊戲建造時設成基準值、讀檔與升級時用 GetSpeed 重寫；
        /// 彈藥復裝機沒有模組格，所以和 GetSpeed 一樣）；那個也讀不到（0）時回 0，彈藥與清洗的天數不寫（AmmoLoadDays、AmmoCleaningDays 對 speed ≤ 0 回 0）。
        /// 不自己留 40 或 80 當退路：猜錯一條分支就是錯的天數。
        /// </summary>
        static int AmmoSpeed(GameItem m)
        {
            if (!_ammoSpeedFailed)
            {
                try { return GameAmmoSpeed(m); }
                catch (Exception e)
                {
                    _ammoSpeedFailed = true;
                    ItemQuickInfoMod.LogOnce("取遊戲的彈藥復裝機每晚點數（之後改讀機器的 CURRENT_PROCESSING_SPEED_TAG）", e);
                }
            }
            return Math.Max(0, ItemReader.TagInt(m, ProcessingSpeedTag));
        }

        /// <summary>
        /// 遊戲的 GetSpeed 單獨放一個不內聯的方法：遊戲以後拿掉或改了它（MissingMethodException）、拿掉整個 AmmoPressHelper（TypeLoadException）
        /// 或改成不公開（MethodAccessException）時，JIT 編這個方法才丟，丟在 AmmoSpeed 的 try 裡接得到（catch 要接 Exception，不能只接其中一種；
        /// 寫在同一個方法裡，例外在 JIT 編 AmmoSpeed 時就丟、try 接不到；ItemReader.PrecisionName 的註解同一件事）。只准 AmmoSpeed 叫它（離線測試查）。
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static int GameAmmoSpeed(GameItem m) => AmmoPressHelper.GetSpeed(m);

        /// <summary>
        /// 一個格子的直接子物品讀成 AmmoPart（照遊戲 AmmoPressHelper.InGridOrder 拿的同一層：grid.childItems，每次新建一份清單，一格讀一次）。
        /// 先看不配置的 IsTag、種類字串與擁有權，不是零件、不是自己的（遊戲 IsUsable 一定不成立）後面的 tag 不讀；料斗沒有 RELOAD_COMPONENT_TAG，自然排除。
        /// 數字與字串用 ItemReader.TagInt／TagString（不複製、不建 tag；遊戲的 GetTagReadonly 讀到的值一樣）。
        /// 形狀每一件都讀（料斗、別人的、不是零件的也是）：遊戲的 InGridOrder 把整格一起排，少了誰的形狀，排序就比不出來（MachineLogic.AmmoGridOrder；
        /// 2026-12-13 只讀審查抓到料斗夾在兩件彈頭中間時排錯）。modifiedShape 是屬性，不配置。
        /// </summary>
        static void ReadParts(GameInventory inv, List<AmmoPart> into)
        {
            into.Clear();
            foreach (var it in inv.childItems)
            {
                if (it == null) continue;
                var p = new AmmoPart { Component = it.IsTag(ComponentTag) };
                var shape = it.modifiedShape;
                if (shape != null)
                {
                    p.HasShape = true;
                    p.MinX = shape.minX;
                    p.MinY = shape.minY;
                }
                if (p.Component)
                {
                    p.Kind = ItemReader.TagString(it, ComponentKindTag);
                    p.Owned = GeneralHelper.IsItemOwned(it);
                }
                if (p.Component && p.Owned)
                {
                    p.Single = it.IsTag(ComponentSingleTag);
                    if (!p.Single) p.UseCount = ItemReader.TagInt(it, UseCountTag);
                    switch (p.Kind)
                    {
                        case MachineLogic.AmmoProjectile:
                            p.Caliber = ItemReader.TagInt(it, CaliberTag);
                            p.NoPrimer = it.IsTag(NoPrimerTag);
                            p.PowderUses = ItemReader.TagInt(it, PowderUsesTag);
                            p.Work = ItemReader.TagInt(it, ProjectileWorkTag);
                            // 子彈的 id 是空的永遠做不成一發（TryFindRound 的 text.Length != 0）；存不存在（DirectoryMaster.Has）不查
                            p.HasAmmoId = ItemReader.TagString(it, AmmoIdTag).Length > 0;
                            break;
                        case MachineLogic.AmmoCasing:
                            p.Caliber = ItemReader.TagInt(it, CaliberTag);
                            break;
                        case MachineLogic.AmmoUsedCasing:
                            p.HasCleanId = ItemReader.TagString(it, CleanIdTag).Length > 0;
                            p.CleanWork = ItemReader.TagInt(it, CleanWorkTag);
                            break;
                    }
                }
                into.Add(p);
            }
        }

        /// <summary>再包裝機降溫升級的次數（RepackagerHelper.HEAT_UPGRADE_COUNT_INT；遊戲 GetHeatUpgrades 走 GetTagReadonly，這裡用 TagInt 讀，值一樣）。</summary>
        const string RepackagerHeatUpgradeTag = "REPACKAGER_HEAT_UPGRADE_COUNT_INT";

        /// <summary>
        /// 一台再包裝機今晚會降的熱度加進表（StoreScan.HeatDropOf 建表時對全店每台再包裝機叫一次）：
        /// 今晚會運作（MachineLogic.RepackagerWorksTonight：自己的、今晚會跑、電夠，和電那行紅字、原因寫缺電是同一個判斷：ReadPower 照算早充，
        /// 同 RasSuffocates 的 forceCharge）才算；有沒有贓物不用另外看，沒有就什麼都不加。
        /// 照遊戲 RepackagerHelper.RunNight／GetTargets（101-Rev5 的 166～203 行）：同一格（tool.parentInventory）的直接子物品裡，自己的贓物、碰到的邊數 &gt; 0、
        /// 相鄰（GameItem.IsAdjacent，和 GetTargets 走的 FindAdjacentType 同一個判斷）的，每件加 min(邊數, 4) ×（8＋2×降溫升級）（MachineLogic.RepackagerHeatDrop）。
        /// CountTouchingSides 用的是格子座標（modifiedShape），不同格子的東西不能比，所以只走這台自己那一格；格子的清單只讀一次（childItems 每次複製），
        /// 不配置的條件先看，會複製兩份清單的 IsAdjacent 最後才看（只有碰到的才走到，同 RepackagerHasTargets）。
        /// </summary>
        internal static void AddHeatDrops(GameItem tool, ReadContext ctx, Dictionary<GameItem, int> drops)
        {
            if (tool == null) return;
            var grid = tool.parentInventory;
            var battery = MachineHelper.GetBatterySlot(tool);
            if (grid == null || battery == null) return;
            var power = new MachineInfo();
            ReadPower(tool, battery, power, ctx, null, true);
            if (!MachineLogic.RepackagerWorksTonight(GeneralHelper.IsItemOwned(tool), ctx.RunsTonight(tool), Rules.PowerStopsTonight(power))) return;
            int upgrades = ItemReader.TagInt(tool, RepackagerHeatUpgradeTag);
            foreach (var item in grid.childItems)
            {
                // 大部分的東西不是贓物：先看不配置的 tag，是自己的贓物才數邊（CountTouchingSides 逐格比形狀）
                if (item == null || item == tool || !StolenHelper.IsStolenItem(item) || !GeneralHelper.IsItemOwned(item)) continue;
                int drop = MachineLogic.RepackagerHeatDrop(true, true, RepackagerHelper.CountTouchingSides(tool, item), upgrades);
                if (drop <= 0 || !tool.IsAdjacent(item)) continue;
                drops.TryGetValue(item, out int sum);
                drops[item] = sum + drop;
            }
        }

        /// <summary>
        /// 輸入區沒放東西（空機器）：要放材料、容器、種子、魚的格子全空。電池槽（0）、模組（1）、輸出區、說明不算；
        /// 每台是哪幾格照遊戲的機器視窗（MachineHelper.GetBodyStorage 的編號，和 Fill 讀的格子一樣）：
        /// 淨水器、水分收集器、蒸餾器＝容器格 2；熔爐＝材料格 2（只放了助熔劑也算空，MachineLogic.FurnaceLoadEmpty）；印表機＝材料 2、晶片 3；解序器＝晶片 2、輸入 3（鑰匙卡）；
        /// 水耕機＝水 2、種子 3；DNA 編輯器＝輸入資料碟 2、種子 3、空白資料碟 4；冰箱＝冷藏 1、冷凍 2；販賣機＝庫存（GetVendingInventory）；
        /// 飲水機＝三種水 1～3（放了空瓶也算有放）；酒架＝酒格 2（放了不能熟成的酒也算有放）；回收機、拆解機＝輸入格 2（只放料斗算有放）；
        /// 循環水養殖系統＝水箱格 1、飼料分配器（MachineRAS.GetDispenserSlot，儲存區 3 是包著它的格子）、魚缸 4（GetTankGrid）；
        /// 彈藥復裝機＝彈頭 1、火藥 2、彈殼 3、底火 4、清洗輸入 6（產出 5、清洗產出 7 不算）。
        /// 再包裝機沒有放東西的格子，沒有贓物就是空機器，在 MachineLogic.Status 照原因帶記號，不走這裡（回 false）。
        /// 循環水養殖系統的濾水器格（2）像模組、不是要補的材料，不算；自動屠宰機的格（5）也不算。料斗也算有放（玩家擺好了的機器）。
        /// 其他只看電的機器沒有 💤，回 false。Read 只在判出 💤 時才叫（讀格子會配置記憶體）；有一格有東西就不再看後面的。
        /// </summary>
        static bool InputsEmpty(MachineKind kind, GameItem m)
        {
            switch (kind)
            {
                case MachineKind.Purifier:
                case MachineKind.MoistureFarm:
                case MachineKind.Evaporator:
                case MachineKind.WineRack:
                case MachineKind.Recycler:
                case MachineKind.Deconstructor:
                    return Empty(Body(m, 2));
                case MachineKind.Furnace:
                    return FurnaceEmpty(Body(m, 2));
                case MachineKind.Printer:
                case MachineKind.Desequencer:
                case MachineKind.Hydroponic:
                    return Empty(Body(m, 2)) && Empty(Body(m, 3));
                case MachineKind.DnaManipulator:
                    return Empty(Body(m, 2)) && Empty(Body(m, 3)) && Empty(Body(m, 4));
                case MachineKind.Fridge:
                    return Empty(Body(m, 1)) && Empty(Body(m, 2));
                case MachineKind.VendingMachine:
                    return Empty(VendingMachineHelper.GetVendingInventory(m));
                case MachineKind.VendingFountain:
                    return Empty(Body(m, 1)) && Empty(Body(m, 2)) && Empty(Body(m, 3));
                case MachineKind.AmmoPress:
                    return Empty(Body(m, 1)) && Empty(Body(m, 2)) && Empty(Body(m, 3)) && Empty(Body(m, 4)) && Empty(Body(m, 6));
                case MachineKind.Ras:
                    return Empty(MachineRAS.GetWaterSlot(m)) && Empty(DispenserSlot(m)) && Empty(MachineRAS.GetTankGrid(m));
                default:
                    return false;
            }
        }

        /// <summary>
        /// 一個儲存區裡沒有直接放東西（沒有這一格、不是放物品的儲存區也算空）。單格看 childItem（不配置；遊戲的 childItems 每次新建清單）；
        /// 格子型（GameGridInventory 這類）只有 childItems 讀得到裡面的東西（每次新建清單，遊戲沒有不配置的公開讀法），
        /// 好在只有判出 💤 的機器才讀到這裡。
        /// </summary>
        static bool Empty(GraphNodeStorage storage)
        {
            if (storage is GameSlotInventory slot) return slot.childItem == null;
            return !(storage is GameInventory inv) || inv.childItems.Count == 0;
        }

        /// <summary>
        /// 熔爐的材料格：除了兩種助熔劑沒有別的東西才算空（MachineLogic.FurnaceLoadEmpty；料斗算有放）。
        /// 沒有這一格、不是放物品的儲存區也算空（同 Empty）。childItems 每次新建清單，和 Empty 一樣只有判出 💤 才讀到這裡。
        /// </summary>
        static bool FurnaceEmpty(GraphNodeStorage storage) =>
            !(storage is GameInventory inv) || MachineLogic.FurnaceLoadEmpty(Load(inv.childItems));

        /// <summary>格子裡每個東西的 identifier 與是不是料斗（HopperHelper.IsHopper），給 MachineLogic.FurnaceLoadEmpty 用。</summary>
        static IEnumerable<(string Id, bool Hopper)> Load(List<GameItem> items)
        {
            foreach (var it in items)
                if (it != null) yield return (it.identifier, HopperHelper.IsHopper(it));
        }

        /// <summary>
        /// 循環水養殖系統的飼料分配器那一格，和遊戲 MachineRAS.GetDispenserSlot 找的同一格：儲存區 3 是 1×2 的 GridPixelElement
        /// （上面是包著單格的 MachineryIntake、下面是按鈕；MachineRAS.CreateRAS），遊戲經過 GridPixelElement.children 找第一個單格，
        /// children 每次新建清單，這裡直接照順序看格子裡的元件（PanelSlot）。找不到（遊戲改了排法）才叫遊戲的。
        /// 1.6.0 第 ④ 段的飼料（FeedReader）也用它認插槽裡的分配器。
        /// </summary>
        internal static GameSlotInventory DispenserSlot(GameItem m) => PanelSlot(m, 3) ?? MachineRAS.GetDispenserSlot(m);

        /// <summary>
        /// 一個 GridPixelElement 儲存區裡的第一個單格（直接放的，或 MachineryIntake 包著的；照順序看格子裡的元件，GetElement 不配置）；
        /// 不是 GridPixelElement、找不到時 null。循環水養殖系統的分配器格（儲存區 3）與動物籠的分配器格（儲存區 1，FeedReader）是同一種結構。
        /// </summary>
        internal static GameSlotInventory PanelSlot(GameItem m, int index)
        {
            if (Body(m, index) is GridPixelElement grid)
                for (int y = 0; y < grid.gridHeight; y++)
                    for (int x = 0; x < grid.gridWidth; x++)
                    {
                        var e = grid.GetElement(x, y);
                        if (e is GameSlotInventory slot) return slot;
                        if (e is MachineryIntake intake && intake.content is GameSlotInventory inner) return inner;
                    }
            return null;
        }

        /// <summary>水罐裡的水那個 tag（Liquid.GetCurrentPartFromId("water")，µl）。</summary>
        const string WaterPartTag = "CURRENT_PART_WATER";

        /// <summary>
        /// 水耕機的礦物質：種子格（3）有種子、水格（2）有液體容器而且裡面的水 &gt; 0 時，讀遊戲判斷用的比例
        /// （WaterHelper.GetContaminantPercentage(水罐, "mineral")：礦物質 ÷ 水的萬分比）與種子的範圍（HydroponicHelper.GetNutrimentLevel ± GetNutrimentRange），
        /// 判斷交給 MachineLogic.CheckMineral（照遊戲 HandleNutriment，邊界算範圍內）。沒種子、沒水時不讀比例與範圍（沒讀）。唯讀。
        /// 範圍（GetNutrimentRange）每次會配置一批記憶體（GetStatMultiplier → GetTraits），從快照存的表拿（ctx.SeedOf）；
        /// 中心（GetNutrimentLevel）與比例不配置，照舊每次直接叫。
        /// </summary>
        static MineralCheck ReadMineral(GameItem m, ReadContext ctx)
        {
            var seed = SlotItem(m, 3);
            var water = SlotItem(m, 2);
            bool hasWater = water != null && water.IsTag("LIQUID_CONTAINER_TAG") && ItemReader.TagInt(water, WaterPartTag) > 0;
            if (seed == null || !hasWater) return MachineLogic.CheckMineral(seed != null, hasWater, null, 0, 0, 0);
            return MachineLogic.CheckMineral(true, true, HydroponicHelper.GetPlantId(seed), WaterHelper.GetContaminantPercentage(water, "mineral"),
                HydroponicHelper.GetNutrimentLevel(seed), ctx.SeedOf(seed).NutrimentRange);
        }

        /// <summary>
        /// 印表機、解序器的晶片開始時的目標點數：StartProgressTypeMachine(machine, 晶片) 讀的 PROGRESS_ITEM_TARGET_TAG。
        /// 晶片沒有 PROGRESS_ITEM_TAG 時遊戲不設目標（照舊用上一次的），這裡算不出來，回 0（不顯示剩幾天）。
        /// </summary>
        static int ChipTarget(GameItem chip) =>
            chip.IsTag(MachineProgressHelper.PROGRESS_ITEM_TAG) ? chip.GetTagReadonly(MachineProgressHelper.PROGRESS_ITEM_TARGET_TAG).GetInt() : 0;

        /// <summary>
        /// 水耕機種下去時的目標點數：HydroponicHelper.StartGrowing → StartGrowCycle 把種子的 PROGRESS_ITEM_TARGET_TAG 設成
        /// GetRequiredProgress(種子)（已含基因的 GROWTH_SPEED），再交給 StartProgressTypeMachine。StartGrowing 先把多年生植物的
        /// PERENNIAL_ESTABLISHED_INT 設成 0 才算目標，所以已經長成過的多年生植物重新種下時照完整的點數算、不是再結果的點數
        /// （GetRequiredProgress 現在會算成再結果的，這裡照抄它的算法、跳過再結果那段）。種子沒有 PROGRESS_ITEM_TAG 時回 0（遊戲不設目標）。
        /// </summary>
        static int SeedTarget(GameItem seed)
        {
            if (!seed.IsTag(MachineProgressHelper.PROGRESS_ITEM_TAG)) return 0;
            if (!HydroponicHelper.IsPerennialEstablished(seed)) return HydroponicHelper.GetRequiredProgress(seed);
            var plant = HydroponicHelper.GetPlant(seed);
            int work = plant != null ? plant.requiredProgress
                : seed.IsTag("REQUIRED_PROGRESS") ? seed.GetTagReadonly("REQUIRED_PROGRESS").GetInt() : 10;
            float multiplier = PlantGeneticsHelper.GetStatMultiplier(seed, "GROWTH_SPEED");
            return Math.Max(1, Mathf.RoundToInt((float)work / multiplier));
        }

        /// <summary>容器格（2）的東西，順便填容器的總量、裡面的水。</summary>
        static GameItem Container(GameItem m, MachineFacts f)
        {
            var bottle = SlotItem(m, 2);
            f.HasContainer = bottle != null;
            if (bottle == null) return null;
            f.ContainerTotal = WaterHelper.GetTotalVolume(bottle);
            f.ContainerWater = bottle.GetTagReadonly(Liquid.GetCurrentPartFromId("water")).GetInt();
            return bottle;
        }

        /// <summary>
        /// 循環水養殖系統的濾材：儲存區 2 是濾水器那一區（MachineRAS.CreateRAS 的 4×1 GridPixelElement；GetBodyStorage 把整個格子
        /// 算成一個儲存區），裡面 4 個單格（GetElement(x, y)，掛 RAS_FILTER_SLOT_TAG）。每晚有電時照順序各過濾一次（AquacultureHelper.TickTank）。
        /// 每格的東西照 ItemReader.AddFilter 加進加總（沒有耐久的紫外線燈不算，耐久看不到的算有裝、不進加總）。找不到濾水器格（遊戲改了排法）回 null：不畫那行、不另外警告，
        /// 免得每台都誤報「沒濾材」。
        /// </summary>
        static FilterInfo RasFilters(GameItem m)
        {
            if (!(Body(m, 2) is GridPixelElement grid)) return null;
            FilterInfo f = null;
            for (int y = 0; y < grid.gridHeight; y++)
                for (int x = 0; x < grid.gridWidth; x++)
                {
                    if (!(grid.GetElement(x, y) is GameSlotInventory slot) || !slot.IsTag(MachineRAS.RAS_FILTER_SLOT_TAG)) continue;
                    f ??= new FilterInfo();
                    ItemReader.AddFilter(f, slot.childItem);
                }
            return f;
        }

        /// <summary>
        /// 魚缸裡的活物對濾材的需要（判斷在不碰 Unity 的 MachineLogic.AddStock，這裡只讀）：魚缸的格子（MachineRAS.GetTankGrid，儲存區 4）裡
        /// 每個東西照遊戲的 AquacultureHelper.IsLiveStock（只用 IsTag：活的成魚，或魚卵、魚苗的群）看是不是活物，活物再照 identifier 查種類
        /// （FishReader.SpeciesOf，不讀字串 tag、不配置）與 FishSpecies.ignoresWaste。遇到第一個怕髒水（或認不出種類）的就停。
        /// 物品清單走這一輪的快取（ReadContext.ItemsOf：遊戲的 childItems 每次新建一份，和整缸的事實、合併缸裡的魚、飼料共用同一份），不另外建清單。
        /// 讀不到魚缸的格子時當作沒有活物（照舊警告）。
        /// </summary>
        static MachineLogic.TankWaste TankWasteOf(GameItem m, ReadContext ctx)
        {
            var t = MachineLogic.TankWaste.NoLiveStock;
            var grid = MachineRAS.GetTankGrid(m);
            if (grid == null) return t;
            var items = ctx.ItemsOf(grid);
            for (int i = 0; i < items.Count; i++)
            {
                var stock = items[i];
                if (stock == null) continue;
                bool live = AquacultureHelper.IsLiveStock(stock);
                var sp = live ? FishReader.SpeciesOf(stock) : null;
                t = MachineLogic.AddStock(t, live, sp != null, sp != null && sp.ignoresWaste);
                if (t == MachineLogic.TankWaste.NeedsFilter) break;
            }
            return t;
        }

        /// <summary>
        /// 照遊戲 MachineProgressHelper.CanStart(晶片, 印表機)：晶片要的機器標記都要有。印表機的「Metal Printing Module」「CNC Module」
        /// 標記是每晚開頭才從模組格同步（MachinePrinter.SyncModuleTags），白天裝上模組時標記還沒變，所以這兩個照模組格現在有沒有
        /// printer_module_metal／printer_module_cnc 算（和今晚實際的結果一樣），其他標記照機器現在的。
        /// </summary>
        static bool PrinterCanStart(GameItem chip, GameItem printer, GameInventory modules)
        {
            foreach (var tag in MachineProgressHelper.GetRequiredMachineTags(chip))
            {
                bool has = tag == "Metal Printing Module" ? HasModule(modules, "printer_module_metal")
                         : tag == "CNC Module" ? HasModule(modules, "printer_module_cnc")
                         : printer.IsTag(tag);
                if (!has) return false;
            }
            return true;
        }

        /// <summary>模組格裡有沒有這種模組（SyncModuleTags 看的是模組格的直接子物品，用 IsID）。</summary>
        static bool HasModule(GameInventory modules, string id)
        {
            foreach (var it in Children(modules))
                if (it.IsID(id)) return true;
            return false;
        }

        // ── 儲存區 ──

        static GraphNodeStorage Body(GameItem m, int index) => MachineHelper.GetBodyStorage(m, index);

        /// <summary>單格儲存區裡的東西；那一格不是單格（或不存在）時 null。</summary>
        static GameItem SlotItem(GameItem m, int index) => (Body(m, index) as GameSlotInventory)?.childItem;

        static GameInventory Inv(GameItem m, int index) => Body(m, index) as GameInventory;

        static List<GameItem> Children(GameInventory inv) => inv?.childItems ?? new List<GameItem>();

        static int CountIds(GameInventory inv, string id) =>
            inv == null ? 0 : GraphUtils.FindAllChildrenType<GameItem>(inv, x => x.identifier == id).Count;

        /// <summary>
        /// 這種材料有幾件（照遊戲 MaterialCompactorHelper.CountUnits(FindAllChildrenType(格子, IsMaterialOrPacked), 材料)，101-Rev2）：
        /// 找法和遊戲一樣（FindAllChildrenType），每個照 MachineLogic.MaterialUnits 算：散裝 1 件，壓縮品讀 COMPACTED_MATERIAL_COUNT_INT（ItemReader.TagInt）。
        /// 先只挑 identifier 是材料或它的壓縮品的，其他的不讀 tag。全用字串，不叫 MaterialCompactorHelper（它的 GetCount 走 GetTagReadonly，每次複製一份）。
        /// </summary>
        static int CountUnits(GameInventory inv, string materialId)
        {
            if (inv == null) return 0;
            string packedId = MachineLogic.CompactedIdOf(materialId);
            int n = 0;
            foreach (var it in GraphUtils.FindAllChildrenType<GameItem>(inv, x => x.identifier == materialId || x.identifier == packedId))
            {
                bool packed = it.identifier != materialId && it.IsTag(MachineLogic.CompactedTag);
                n += MachineLogic.MaterialUnits(materialId, it.identifier, packed, packed ? ItemReader.TagInt(it, MachineLogic.CompactedCountTag) : 0);
            }
            return n;
        }

        static bool HasId(GameInventory inv, string id) =>
            inv != null && GraphUtils.FindChildType<GameItem>(inv, x => x.identifier == id) != null;

        /// <summary>
        /// 產出格放不放得下一個這種物品。遊戲是建一個新物品來試（GraphUtils.CanAccept），那會用掉一個物品編號，這裡不做；
        /// 改看格子有沒有空格（GameGridInventory.HasFreeCell），或裡面有同種、還能疊的。物品比一格大時可能誤判成放得下（已知的限制）。
        /// 讀不到格子當作放得下（不亂報「產出滿了」）。
        /// </summary>
        static bool Fits(GameGridInventory grid, string id)
        {
            if (grid == null) return true;
            if (grid.HasFreeCell()) return true;
            foreach (var it in grid.childItems)
                if (it.identifier == id && it.MaxNumAdd() > 0) return true;
            return false;
        }
    }
}
