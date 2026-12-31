using System;
using System.Collections.Generic;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 這一版認得的機器（identifier → 種類，MachineLogic.KindOf）。其他的（只看電、按按鈕才動、別的 mod 的機器）是 Other。
    /// TurboBooster（1.6.0）＝高級、超科技渦輪增壓器（有電池槽，mod 當機器畫）：沒有原因可判（Decide 照 Other 一律沒有），
    /// 另外有就緒的 ✓、沒裝電池的 💤、還要幾晚；1.5.0 以前算 Other。
    /// Recycler（回收機）、Deconstructor（拆解機）：1.8.1 算 Other（只修電），
    /// 這一版起有自己的原因（缺料 💤）；回收機另外有剩幾天。加在最後：其他的順序不動。
    /// AmmoPress（彈藥復裝機）、Repackager（再包裝機）：1.8.1 算 Other（只修電，靠 NothingToDo 把沒事做的晚上耗電算 0），
    /// 這一版起有自己的原因（缺彈頭等四種、沒有贓物）；彈藥復裝機另外有彈藥天數與清洗天數。
    /// </summary>
    enum MachineKind { Other, Purifier, MoistureFarm, Evaporator, Furnace, Printer, Desequencer, Hydroponic, DnaManipulator, Fridge, VendingMachine, VendingFountain, WineRack, Ras, TurboBooster, Recycler, Deconstructor, AmmoPress, Repackager }

    /// <summary>
    /// 不是機器、但有狀態圖示的物品（1.6.0 起的「非機器的圖示路線」，MachineLogic.OtherKindOf、OtherStatus；ItemReader.OtherStatus 讀、
    /// StoreScan.Build 算進箱子）：DisposableTurbo＝一次性渦輪增壓器（永遠能用，畫 ✓）；Fish＝魚、魚卵、魚苗（1.6.0 第 ② 段，
    /// 判斷在 FishRules.Icons，事實由 FishReader 讀、填進 OtherFacts；魚是照 identifier 對遊戲的 FishSpecies 認的，所以不在 OtherKindOf 裡，
    /// ItemReader.OtherKindOf 先問 FishReader）。
    /// 1.6.0 第 ③ 段：Rat＝老鼠（判斷在 RatRules.Icons）；Cage＝動物籠（自己的、耐久 &lt; 20 畫 ⚠）；MouseTrap＝捕鼠夾
    /// （自己的、格槽裡是老鼠畫 ✓）。三種都照 identifier 認（OtherKindOf），ItemReader.OtherKindOf 另外看遊戲的 tag
    /// （ANIMAL_ITEM_TAG、CAGE_TAG、MOUSE_TRAP_TAG）。動物籠、捕鼠夾有自己的視窗：自己的圖示算箱子上動物那一邊（ItemReader.WithBox）。
    /// 魚、老鼠、動物籠、捕鼠夾算在箱子上的動物那一邊、一次性渦輪增壓器算在機器那一邊（MachineLogic.IsAnimal）。
    /// 1.8.0 第 ② 段：MindReprogrammer＝心智重編程器（自己的、現在至少有一個特性按得下去時畫 ✓，ItemStatus.Mind，
    /// 跟著「顯示心智重編程器」、不跟「顯示渦輪增壓器就緒圖示」；照 identifier 認，ItemReader.OtherKindOf 另外看 MIND_REPROGRAMMER_TAG）。
    /// 決定 826～834：AutoButcher＝自動屠宰機（auto_butcher）、ChemFinisher＝化學製劑成型機（chem_finisher）。兩台有輸出區、沒有電池槽（mod 不當機器，
    /// 名稱照「顯示箱子名稱」），輸出區有東西、今晚會跑時 ✓（跟「顯示完成圖示」）；自己身上的 ✓ 是機器自己的圖示，不照「在箱子上顯示…」換算
    /// （ItemReader.WithBox 看 IsOutputMachine），在箱子上算機器那一邊。屠宰機另外看 AUTO_BUTCHER_TAG（ItemReader.OtherKindOf），壞掉的兩台都不算。
    /// 加種類＝加一個 OtherKind、在 OtherFacts 加要讀的事實、在 OtherStatus 加一個 case、在 IsAnimal 決定算哪一邊。加在最後。
    /// 水罐（PitcherStatus）、自製反應爐（ReactorStatus）在這條路以前就有，照舊各走各的。
    /// </summary>
    enum OtherKind { None, DisposableTurbo, Fish, Rat, Cage, MouseTrap, MindReprogrammer, AutoButcher, ChemFinisher }

    /// <summary>
    /// 非機器的物品判斷狀態圖示要的事實（ItemReader.OtherStatus 從遊戲讀；離線測試直接建）。值型別：常駐那條路每 0.25 秒每個物品讀一次，不配置。
    /// </summary>
    struct OtherFacts
    {
        /// <summary>自己的（GeneralHelper.IsItemOwned）：客人的東西不畫圖示。</summary>
        public bool Owned;
        /// <summary>魚（OtherKind.Fish）的 ⚠、✓（FishRules.Icons 算好的；不是自己的、死的、分配器裡的已經不畫 ⚠）。</summary>
        public bool FishWarning, FishDone;
        /// <summary>老鼠（OtherKind.Rat）的 ⚠（RatRules.Icons 算好的：生病、朊病毒病照設定；不是自己的、屍體、飼料分配器裡的已經不畫）。</summary>
        public bool RatWarning;
        /// <summary>動物籠（OtherKind.Cage）耐久低（RatRules.CageLow：自己的、耐久 &lt; 20）。</summary>
        public bool CageLow;
        /// <summary>捕鼠夾（OtherKind.MouseTrap）的格槽裡是老鼠（ANIMAL_ITEM_TAG；主線定的：死活都算，都是可以收的東西）。</summary>
        public bool TrapCaught;
        /// <summary>
        /// 心智重編程器（OtherKind.MindReprogrammer）現在至少有一個特性的按鈕按得下去（照遊戲 MindReprogrammerHelper.GetEditablePerks 逐一 CanApply，
        /// 冷卻 0、充能夠、有能改的特性；MindReader.Usable）。不是自己的不讀（一律 false）。
        /// </summary>
        public bool MindUsable;
        /// <summary>
        /// 自動屠宰機、化學製劑成型機（OtherKind.AutoButcher／ChemFinisher）今晚會跑（ReadContext.RunsTonight：自己的、在店裡各區），
        /// 和機器的 MachineFacts.RunsTonight 同一個條件：不會跑的（客人的、不在店裡的）不畫 ✓。
        /// </summary>
        public bool RunsTonight;
        /// <summary>
        /// 自動屠宰機、化學製劑成型機輸出區的成品數（和機器的成品數同一套，MachineRules.OutputCount、MachineLogic.OutputUnits；料斗不算）。
        /// 今晚不會跑時 ItemReader 不讀（是 0）。
        /// </summary>
        public int OutputCount;
    }

    /// <summary>
    /// 有進度的機器今晚的進度：None＝不顯示剩幾天；Working＝運作中（目前／目標讀機器的點數）；
    /// Starting＝就緒、東西放齊，今晚會開始（遊戲開始的那晚就先做一次，目前從 0 算、目標是開始時會設的）。
    /// Items＝回收機：沒有點數，剩幾天＝輸入格的件數 ÷ 每晚件數（MachineFacts.InputUnits、ItemsPerNight），加在最後。
    /// 今晚會不會真的動（電夠不夠、有沒有電池）另外看 Rules.StopsTonight。
    /// </summary>
    enum ProgressKind { None, Working, Starting, Items }

    /// <summary>
    /// 狀態圖示的第一個：今晚跑不跑得動。None＝正常會跑（不畫）；Warning＝⚠ 有事要做卻被卡住、要處理；
    /// Idle＝💤 要補東西才會跑。⚠ 和 💤 一次只會有一個。
    /// </summary>
    enum StatusIcon { None, Warning, Idle }

    /// <summary>
    /// 一個物品的狀態圖示：第一個（Icon：⚠／💤／不畫）與第二個（Done：✓ 有東西可以收）。預設值是什麼都沒有。
    /// 三個開關（IconSettings.Visible）、畫的位置與框在 LabelRenderer。
    /// </summary>
    readonly struct ItemStatus
    {
        public readonly StatusIcon Icon;
        public readonly bool Done;
        /// <summary>
        /// 💤 是因為輸入區沒放東西（空機器，MachineFacts.InputsEmpty）：「顯示閒置圖示」選空機器除外時不畫（IconSettings.Visible）。
        /// 只在 Icon 是 Idle 時才可能是 true。
        /// </summary>
        public readonly bool EmptyIdle;
        /// <summary>
        /// 渦輪增壓器可以用（一次性的一律、高級與超科技就緒時；自己的才算）：畫出來和 Done 是同一個 ✓，但跟著「顯示渦輪增壓器就緒圖示」
        /// （IconSettings.Visible 照它合成 ✓，回傳的不帶這個記號）。箱子上的圖示另外記台數（BoxSummary.Ready）。
        /// </summary>
        public readonly bool Ready;
        /// <summary>
        /// 心智重編程器現在用得上（1.8.0 第 ② 段，自己的、至少有一個特性按得下去）：畫出來和 Done、Ready 是同一個 ✓，
        /// 但跟著「顯示心智重編程器」（IconSettings.MindReprogrammer），不跟「顯示完成圖示」「顯示渦輪增壓器就緒圖示」：所以和 Ready 分開記
        /// （併進 Ready 的話，關掉增壓器的勾會連它一起關）。箱子上的圖示另外記台數（BoxSummary.Minds）。
        /// </summary>
        public readonly bool Mind;
        /// <summary>
        /// 模組編程器就緒（自己的、可用次數至少 1 次，一般版與超科技版一樣）：畫出來和 Done、Ready、Mind 是同一個 ✓，
        /// 但跟著「顯示模組編程器」（IconSettings.ProgrammerReady），不跟「顯示完成圖示」「顯示渦輪增壓器就緒圖示」：所以和 Ready 分開記
        /// （併進 Ready 的話，增壓器選「不顯示」會連它一起關，要兩個互不影響）。箱子上的圖示另外記台數（BoxSummary.Programmers）。
        /// </summary>
        public readonly bool Programmer;

        public ItemStatus(StatusIcon icon, bool done, bool emptyIdle = false, bool ready = false, bool mind = false, bool programmer = false)
        {
            Icon = icon;
            Done = done;
            EmptyIdle = icon == StatusIcon.Idle && emptyIdle;
            Ready = ready;
            Mind = mind;
            Programmer = programmer;
        }

        /// <summary>都沒有：不畫。</summary>
        public bool IsEmpty => Icon == StatusIcon.None && !Done && !Ready && !Mind && !Programmer;

        public bool Equals(ItemStatus o) => Icon == o.Icon && Done == o.Done && EmptyIdle == o.EmptyIdle && Ready == o.Ready && Mind == o.Mind && Programmer == o.Programmer;

        /// <summary>
        /// 除錯 log 用：警告、閒置（空機器的寫「閒置（空機器）」）、完成、就緒（渦輪增壓器）、可用（心智重編程器）、編程器就緒（模組編程器），
        /// 好幾個時用「＋」接起來；沒有是「無」。沒有就緒、可用、編程器就緒時和 1.5.0 的字一樣。
        /// </summary>
        public override string ToString()
        {
            string first = Icon == StatusIcon.Warning ? "警告" : Icon == StatusIcon.Idle ? (EmptyIdle ? "閒置（空機器）" : "閒置") : null;
            string s = first;
            if (Done) s = s == null ? "完成" : s + "＋完成";
            if (Ready) s = s == null ? "就緒" : s + "＋就緒";
            if (Mind) s = s == null ? "可用" : s + "＋可用";
            if (Programmer) s = s == null ? "編程器就緒" : s + "＋編程器就緒";
            return s ?? "無";
        }
    }

    /// <summary>水耕機的水裡的礦物質對種子的最佳範圍：Ok＝範圍內或不提醒（沒讀、填心果、水蘆葦）；Low＝太少；High＝太多。</summary>
    enum MineralLevel { Ok, Low, High }

    /// <summary>
    /// 一台水耕機的礦物質讀到的值與判斷（MachineLogic.CheckMineral；MachineRules 在「水培礦物質範圍警告」開著時讀）。預設值是沒讀（Measured 是 false、Ok）。
    /// Ratio＝礦物質 ÷ 水（萬分比，WaterHelper.GetContaminantPercentage）；Level、Range＝種子的最佳養分濃度的中心與半寬
    /// （HydroponicHelper.GetNutrimentLevel、GetNutrimentRange），範圍是 Level − Range～Level + Range。除錯 log（Rules.MineralNote）也用這幾個值。
    /// </summary>
    readonly struct MineralCheck
    {
        /// <summary>有種子、水罐裡有水（讀了比例與範圍）。</summary>
        public readonly bool Measured;
        /// <summary>填心果、水蘆葦：收成不看生長評分，不提醒（Result 一律 Ok）。</summary>
        public readonly bool Exempt;
        public readonly int Ratio, Level, Range;
        public readonly MineralLevel Result;

        public MineralCheck(bool measured, bool exempt, int ratio, int level, int range, MineralLevel result)
        {
            Measured = measured;
            Exempt = exempt;
            Ratio = ratio;
            Level = level;
            Range = range;
            Result = result;
        }

        /// <summary>範圍的下限、上限（萬分比）：剛好等於算範圍內。</summary>
        public int Min => Level - Range;
        public int Max => Level + Range;
    }

    /// <summary>
    /// 一個箱子裡的機器的狀態（全店快照的第 5 部分 StoreScan.BoxOf）：⚠、💤（不是空機器的、空機器的分開記）、✓ 各幾台、
    /// 一共幾台（含狀態是「無」的）。存的是原始的台數（還沒套三個開關與下拉）：換設定不用重建快照，畫的時候才由 IconSettings.BoxStatus 換算
    /// （「顯示閒置圖示」選空機器除外時只算 Idle，全部時兩個都算）。預設值是一台都沒有。
    /// 值型別：存在 Dictionary 裡，改的時候取出、Add、再放回去。
    /// Reactors 是裝在這個箱子裡、今晚會爆炸的自己的自製反應爐（2026-11-22 定：機器區、擴建機器區、超科技儲藏區都收機器，5×3 的反應爐
    /// 塞得進去）；和 Warning 分開記，「顯示反應爐」關著時 IconSettings.BoxStatus 不算它，換設定照樣不用重建快照。
    /// Ready（1.6.0）是可以用的渦輪增壓器（機器的高級、超科技就緒，和非機器的一次性），和 Done 分開記：
    /// 它跟著「顯示渦輪增壓器就緒圖示」（IconSettings.BoxStatus 套），不跟「顯示完成圖示」。
    /// Others 是非機器、算在機器那一邊的物品（一次性渦輪增壓器，1.8.0 起心智重編程器）有幾個有狀態（AddOther），不算進 Machines。
    /// Minds（1.8.0 第 ② 段）是用得上的自己的心智重編程器（ItemStatus.Mind），和 Ready 分開記：它跟著「顯示心智重編程器」
    /// （IconSettings.BoxStatus 套），換設定不用重建快照。
    /// Programmers是就緒的自己的模組編程器（ItemStatus.Programmer，機器，Add 時記），和 Ready 分開記：它跟著「顯示模組編程器」
    /// （IconSettings.BoxStatus 套），不跟增壓器的三選一，換設定不用重建快照。
    /// 動物那一邊（缸外今晚會死的魚、老鼠的 ⚠、動物籠的耐久低、捕鼠夾的 ✓、機器區裡循環水養殖系統的動物部分）另外記原始的台數
    /// （AnimalWarning、AnimalDone，AddAnimal、AddRasAnimal；Animals 是有動物狀態的非機器物品幾個，給除錯 log 與全店核對：
    /// 養殖系統的動物部分不算，那台已經在 Machines 裡），跟著「在箱子上顯示動物圖示」（IconSettings.AnimalBoxStatus），
    /// 不算進上面那幾個：機器那一邊的 IconSettings.BoxStatus 不看它們。
    /// </summary>
    struct BoxSummary
    {
        public int Warning, Idle, IdleEmpty, Done, Machines, Reactors, Ready, Others, Minds;
        public int AnimalWarning, AnimalDone, Animals;
        /// <summary>
        /// Ready 裡有幾個是一次性渦輪增壓器：「顯示渦輪增壓器就緒圖示」選「高級與超科技」時 IconSettings.BoxStatus 扣掉它們。
        /// 原始的台數（換設定不用重建快照）；AddOther 帶 disposableTurbo 時記。
        /// </summary>
        public int DisposableReady;
        /// <summary>就緒的自己的模組編程器幾台（ItemStatus.Programmer）。原始的台數（換設定不用重建快照）。</summary>
        public int Programmers;

        /// <summary>加一台今晚會爆炸的反應爐（只有今晚會爆炸的才記，不算進 Machines）。</summary>
        public void AddReactor() => Reactors++;

        /// <summary>加一台機器的狀態（⚠ 和 💤 一台只會有一個；💤 照 EmptyIdle 分兩種；渦輪增壓器就緒另外記 Ready）。</summary>
        public void Add(ItemStatus s)
        {
            Machines++;
            Count(s);
        }

        /// <summary>
        /// 加一個非機器、算在機器那一邊的物品的狀態（1.6.0 的非機器路線，StoreScan.Build；狀態是空的不用加）：一次性渦輪增壓器、
        /// 心智重編程器（1.8.0）、自動屠宰機與化學製劑成型機（直接放在機器區、背包這類箱子裡的，和裝在動物籠插槽裡的屠宰機，
        /// 動物籠是它所在的那一層箱子）。
        /// 台數照 Others 記，圖示照機器一樣算。disposableTurbo＝這是一次性渦輪增壓器：它的就緒另外記進 DisposableReady。
        /// </summary>
        public void AddOther(ItemStatus s, bool disposableTurbo = false)
        {
            Others++;
            Count(s);
            if (disposableTurbo && s.Ready) DisposableReady++;
        }

        /// <summary>
        /// 加一個非機器、算在動物那一邊的物品的狀態（StoreScan.Build，狀態是空的不用加）：魚、老鼠、動物籠、捕鼠夾，個數記 Animals。
        /// 只有 ⚠ 和 ✓：💤、就緒不會出在動物身上，不記。
        /// </summary>
        public void AddAnimal(ItemStatus s)
        {
            Animals++;
            CountAnimal(s);
        }

        /// <summary>
        /// 加機器區裡循環水養殖系統的動物部分（StoreScan.Build，那台的機器部分另外 Add）：⚠、✓ 照 AddAnimal 記，
        /// 但不算進 Animals——同一台已經在 Machines 裡，再算一個除錯 log 會把一台養殖系統寫成「機器 1 台、動物 1 個」。
        /// </summary>
        public void AddRasAnimal(ItemStatus s) => CountAnimal(s);

        /// <summary>
        /// 加機器區裡循環水養殖系統插槽裡的自動屠宰機的 ✓（StoreScan.Build，那台的機器部分另外 Add）：算機器那一邊（Done，
        /// 跟「在箱子上顯示機器圖示」），但不算進 Machines、Others——同一台養殖系統已經在 Machines 裡，屠宰機在 mod 裡是它的一部分（比照 AddRasAnimal）。
        /// </summary>
        public void AddRasButcher(ItemStatus s) => Count(s);

        /// <summary>
        /// 加箱子裡的一個動物籠（StoreScan.BuildBoxParts）：籠子上畫得出來的圖示都往外算一層。own＝籠子自己的（耐久低、飼料的 ⚠），
        /// inner＝籠子這個箱子的那一份（裡面的老鼠、今晚會死的魚、插槽裡的屠宰機…）。兩邊照舊分開，箱子上各自跟「在箱子上顯示動物圖示」「在箱子上顯示機器圖示」：
        /// - 動物那一邊：一個籠子只算一個（⚠、✓ 各最多一個），不是裡面有幾隻老鼠就算幾個，免得除錯 log 把一籠寫成「動物 30 個」。
        /// - 機器那一邊：籠子算一個（Others），各種圖示的台數照加（就緒的一次性增壓器要和 DisposableReady 一起加，IconSettings.BoxStatus 才扣得對）；
        ///   今晚會爆炸的反應爐照舊另外記 Reactors（原版的籠子不收機器，碰不到，只影響除錯 log 的台數）。
        /// 都沒有時什麼都不加，回傳 false（箱子表不用多一項）。
        /// </summary>
        public bool AddCage(ItemStatus own, BoxSummary inner)
        {
            bool warning = own.Icon == StatusIcon.Warning || inner.AnimalWarning > 0, done = own.Done || inner.AnimalDone > 0;
            if (warning || done) AddAnimal(new ItemStatus(warning ? StatusIcon.Warning : StatusIcon.None, done));
            bool machines = inner.MachineSideCount > 0;
            if (machines)
            {
                Others++;
                Warning += inner.Warning;
                Idle += inner.Idle;
                IdleEmpty += inner.IdleEmpty;
                Done += inner.Done;
                Ready += inner.Ready;
                DisposableReady += inner.DisposableReady;
                Minds += inner.Minds;
                Programmers += inner.Programmers;
                Reactors += inner.Reactors;
            }
            return warning || done || machines;
        }

        void CountAnimal(ItemStatus s)
        {
            if (s.Icon == StatusIcon.Warning) AnimalWarning++;
            if (s.Done) AnimalDone++;
        }

        /// <summary>
        /// 除錯 log 的機器那一邊一共幾台（Rules.BoxIconNote）：機器、今晚會爆炸的反應爐、有狀態的非機器物品（一次性渦輪增壓器）；
        /// 動物那一邊另外寫 Animals，免得一籠 30 隻老鼠寫成「機器 30 台」。
        /// </summary>
        public int MachineSideCount => Machines + Reactors + Others;

        /// <summary>動物那一邊有沒有任何東西（全店核對的字要不要接動物那一段）：養殖系統的動物部分只記 ⚠、✓，Animals 可能是 0。</summary>
        bool HasAnimalSide => Animals > 0 || AnimalWarning > 0 || AnimalDone > 0;

        void Count(ItemStatus s)
        {
            if (s.Icon == StatusIcon.Warning) Warning++;
            else if (s.Icon == StatusIcon.Idle)
            {
                if (s.EmptyIdle) IdleEmpty++;
                else Idle++;
            }
            if (s.Done) Done++;
            if (s.Ready) Ready++;
            if (s.Mind) Minds++;
            if (s.Programmer) Programmers++;
        }

        public bool Equals(BoxSummary o) =>
            Warning == o.Warning && Idle == o.Idle && IdleEmpty == o.IdleEmpty && Done == o.Done && Machines == o.Machines && Reactors == o.Reactors
            && Ready == o.Ready && Others == o.Others && Minds == o.Minds && AnimalWarning == o.AnimalWarning && AnimalDone == o.AnimalDone && Animals == o.Animals
            && DisposableReady == o.DisposableReady && Programmers == o.Programmers;

        /// <summary>
        /// 全店核對用：「警告 1、閒置 0、空機器 1、完成 2（3 台）」；有就緒的渦輪增壓器時「完成 2」後面接「、就緒 1」（其中有一次性的時再接「（一次性 1）」，決定 559），用得上的心智重編程器再接「、可用 1」，
        /// 就緒的模組編程器再接「、編程器就緒 1」，
        /// 有非機器的物品時括號裡接「、其他 1 個」，
        /// 有今晚會爆炸的反應爐時後面接「、今晚爆炸的反應爐 1」，有動物那一邊的狀態時最後接「、動物 3 個（警告 2、完成 1）」（沒有時和以前的字一樣）。
        /// 動物的個數和除錯 log 一樣不算養殖系統的動物部分：只有養殖系統的 ⚠ ✓ 時寫「、動物（警告 1、完成 0）」，警告、完成的個數含養殖系統的。
        /// </summary>
        public override string ToString() =>
            $"警告 {Warning}、閒置 {Idle}、空機器 {IdleEmpty}、完成 {Done}" + (Ready > 0 ? $"、就緒 {Ready}" : "") + (DisposableReady > 0 ? $"（一次性 {DisposableReady}）" : "") + (Minds > 0 ? $"、可用 {Minds}" : "")
            + (Programmers > 0 ? $"、編程器就緒 {Programmers}" : "")
            + $"（{Machines} 台" + (Others > 0 ? $"、其他 {Others} 個" : "") + "）"
            + (Reactors > 0 ? $"、今晚爆炸的反應爐 {Reactors}" : "")
            + (HasAnimalSide ? "、動物" + (Animals > 0 ? $" {Animals} 個" : "") + $"（警告 {AnimalWarning}、完成 {AnimalDone}）" : "");
    }

    /// <summary>
    /// 彈藥復裝機格子裡的一件東西（MachineRules.ReadAmmoPart 從遊戲讀、離線測試直接建）：挑下一發（MachineLogic.AmmoShortage）
    /// 與清洗的剩幾天（AmmoCleaningLeft）要的事實，欄位照遊戲 AmmoPressHelper 讀的 tag。值型別、全是簡單的值：常駐那條路每 0.25 秒每台讀一次，
    /// 放進重複用的清單不另外配置。不是零件（沒有 RELOAD_COMPONENT_TAG：料斗、別的東西）、不是自己的時候後面的欄位不讀（AmmoUsable 先擋掉）。
    /// </summary>
    struct AmmoPart
    {
        /// <summary>有 RELOAD_COMPONENT_TAG（AmmoPressHelper.IsComponent）。</summary>
        public bool Component;
        /// <summary>RELOAD_COMPONENT_KIND_STRING：projectile、powder、casing、primer、used_casing（MachineLogic.Ammo* 常數）。</summary>
        public string Kind;
        /// <summary>自己的（GeneralHelper.IsItemOwned）。</summary>
        public bool Owned;
        /// <summary>一次性的零件（RELOAD_COMPONENT_SINGLE_TAG）：剩幾次一律 1（AmmoUsesLeft）。</summary>
        public bool Single;
        /// <summary>CURRENT_USE_COUNT_INT（一次性的不看）。</summary>
        public int UseCount;
        /// <summary>口徑 RELOAD_COMPONENT_CALIBER_INT（彈頭、彈殼）。</summary>
        public int Caliber;
        /// <summary>彈頭不用底火（RELOAD_PROJECTILE_NO_PRIMER_TAG：榴彈這類）。</summary>
        public bool NoPrimer;
        /// <summary>彈頭一發要幾次火藥（RELOAD_PROJECTILE_POWDER_USES_INT，原始的；AmmoPowderUses 夾最少 1）。</summary>
        public int PowderUses;
        /// <summary>彈頭一發的功（RELOAD_PROJECTILE_WORK_INT，原始的；AmmoShortage、AmmoLoadDays 夾最少 1）。</summary>
        public int Work;
        /// <summary>用過彈殼有清洗後的 id（RELOAD_USED_CASING_CLEAN_ID_STRING 不是空的）。</summary>
        public bool HasCleanId;
        /// <summary>用過彈殼每次的功（RELOAD_USED_CASING_WORK_INT，原始的；AmmoCleaningWork 夾最少 1）。</summary>
        public int CleanWork;
        /// <summary>
        /// 彈頭有子彈的 id（RELOAD_PROJECTILE_AMMO_ID_STRING 不是空的）：遊戲 TryFindRound 要這個 id 不是空的、而且是存在的物品（DirectoryMaster.Has）才開始，
        /// 空的永遠做不成一發。存不存在那一半 mod 不查（不碰 DirectoryMaster），當作成立。
        /// </summary>
        public bool HasAmmoId;
        /// <summary>
        /// 格子順序（AmmoGridOrder）：modifiedShape 的 minX、minY；形狀是 null 時 HasShape 是 false。格子裡每一件都讀（料斗、別人的、不是零件的也是）：
        /// 遊戲的 InGridOrder 把整格一起排，不讀形狀的那件會讓排序比不出來（2026-12-13 只讀審查抓到）。
        /// </summary>
        public bool HasShape;
        public int MinX, MinY;
    }

    /// <summary>
    /// 判斷一台機器要的資料，都是簡單的值（MachineRules 從遊戲讀出來填；離線測試直接建）。
    /// 每台只用到自己那幾格，其他欄位不管。欄位的預設值是「什麼都沒有」。
    /// </summary>
    sealed class MachineFacts
    {
        /// <summary>
        /// 遊戲每晚會跑這台：自己的（IS_OWNED_TAG）而且在 PlayerStore.FindAllItem 的範圍（店裡各區）。
        /// 不會跑的只顯示電，不顯示原因與進度；今晚不扣電，電力收支只有收入。
        /// </summary>
        public bool RunsTonight = true;
        /// <summary>
        /// 機器的狀態字串：印表機、水耕機、DNA 編輯器是 MACHINE_STATE_TAG（STATE_READY／STATE_WORKING），
        /// 解序器是 DESEQUENCER_STATE_TAG（STATE_READY／STATE_DESEQUENCING）。
        /// </summary>
        public string State = "";

        /// <summary>
        /// 輸出區的成品數（堆疊數量加起來，料斗不算；MachineLogic.OutputSlot 的那一格）。狀態圖示的 ✓ 看它，
        /// 和「顯示成品數」開關無關：開關關掉時照樣讀。沒有輸出區的機器是 0。
        /// </summary>
        public int OutputCount;

        /// <summary>
        /// 輸入區沒放東西（空機器）：要放材料、容器、種子、魚的格子全空（電池槽、模組、輸出區、說明、循環水養殖系統的濾水器不算；
        /// 每台是哪幾格照遊戲的機器視窗，MachineRules.InputsEmpty）。這時的 💤 帶「空機器」的記號（ItemStatus.EmptyIdle），
        /// 「顯示閒置圖示」選空機器除外時不畫。今晚會跑、要畫狀態圖示時 MachineRules 才讀；不讀時是 false（照以前一律畫）。
        /// </summary>
        public bool InputsEmpty;

        /// <summary>
        /// 電池槽空著（MachineHelper.GetBatterySlot 的 childItem 是 null）：「忽略沒裝電池的冰箱」看它（MachineLogic.IgnoresFridge）。
        /// 放了東西就是 false，不管放的是電池（含電量 0 的）、電流轉換器、超科技能源單元，還是不是電源的東西（照理放不進去）。
        /// 不能用 MachineInfo.Power == PowerKind.Empty 代替：MachineRules.ReadPower 對放的不是電源也設 Empty。MachineRules.Read 一律填。
        /// </summary>
        public bool BatteryEmpty;

        // ── 渦輪增壓器──
        /// <summary>高級、超科技渦輪增壓器就緒（TURBO_READY_TAG）而且是自己的：狀態圖示加 ✓（ItemStatus.Ready），不看今晚會不會跑、不看電池。</summary>
        public bool TurboReady;

        // ── 模組編程器──
        /// <summary>
        /// 模組編程器（一般版、超科技版）就緒（MachineLogic.ModuleProgrammerReady：可用次數至少 1 次）而且是自己的：狀態圖示加 ✓
        /// （ItemStatus.Programmer），不看今晚會不會跑、不看電池，和 TurboReady 一樣。MachineRules 只對模組編程器填，其他機器一律 false。
        /// </summary>
        public bool ProgrammerReady;

        // ── 容器格（淨水器、水分收集器、蒸餾器）──
        public bool HasContainer;
        /// <summary>容器的液體總量與裡面的水（µl）。1.4.0 起靠成分判斷的原因一律照真實的成分（拿掉「水質看得到才判斷」）。</summary>
        public int ContainerTotal, ContainerWater;
        /// <summary>淨水器：這台的純度上限（MachinePurifier.GetMaxPurityCap，萬分比）、能被淨化去掉的雜質總量（µl）。</summary>
        public int PurifierCap;
        public long PurifierRemovable;
        /// <summary>水分收集器：容器剩下的空間（WaterHelper.GetFreeCapacity）。</summary>
        public int FreeCapacity;
        /// <summary>蒸餾器：MachineEvaporator.CanEvaporateContainer(容器)。</summary>
        public bool Evaporable;
        /// <summary>
        /// 容器的成分看不到：掃描器頁「要求有水質掃描器」勾著又沒有水質掃描器或成分光譜儀（ReadContext.CompositionKnown）。這時淨水器、蒸餾器
        /// 容器不空之後靠成分判斷的原因（已淨化完、沒有水或沒有會蒸發的液體的缺水）不判斷，照會運作算：沒有原因、沒有 💤 ✓，今晚的電力收支照算耗電
        /// （照 1.3.0 做法）。容器空了的缺水、沒容器照常（液量本來就看得到）。MachineRules.Fill 只在容器不空時填；水分收集器的 ✓ 不看它。
        /// </summary>
        public bool CompositionUnknown;

        // ── 熔爐 ──
        public bool OutputFitsIngot = true, OutputFitsScrap = true, BlastModule, JunkModule;
        /// <summary>
        /// 材料格裡廢金屬＋礦、垃圾的件數（101-Rev2 起照遊戲的 MaterialCompactorHelper.CountUnits：散裝的一個算 1 件、不看堆疊數量，
        /// 壓縮品照裡面的件數，MachineLogic.MaterialUnits；礦照舊數物品個數）。
        /// </summary>
        public int OreCount, JunkCount;

        // ── 印表機 ──
        public bool HasChip, HasRequiredItems, CanStart;
        /// <summary>
        /// 晶片有 PROGRESS_ITEM_TAG：遊戲 101-Rev2 起每晚要它才開始（MachinePrinter 153 行），空白的可編程晶片沒有、選了配方才有。
        /// 預設 true（一般的印表機晶片都有；同 OutputFitsIngot 的寫法，沒填的測試照舊）。沒晶片時不看。
        /// </summary>
        public bool ChipHasRecipe = true;

        /// <summary>
        /// 就緒的有進度機器今晚開始時的目標點數（印表機、解序器是晶片的 PROGRESS_ITEM_TARGET_TAG，水耕機是種子要的點數，
        /// DNA 編輯器是 PlanOperation 的 progress）。0＝讀不到（不顯示剩幾天）。
        /// </summary>
        public int StartTarget;

        // ── 解序器 ──
        public bool HasCard, OutputOccupied;
        /// <summary>
        /// 輸入格的卡能不能寫（遊戲 MachineDesequencer.CanWriteOn，101-Rev2）：駭客空白門卡（HACKED_KEYCARD_TAG）要晶片的門卡在它能寫的清單裡，
        /// 其他要是鑰匙卡（ACCESS_CARD）。1.8.0 以前叫 CardIsAccessCard、只看鑰匙卡。沒卡或沒晶片時不看（判斷順序先看那兩個）。
        /// </summary>
        public bool CardWritable;

        // ── 水耕機 ──
        public bool HasSeed, EnoughWater;
        /// <summary>
        /// 礦物質不在種子的範圍內：「水培礦物質範圍警告」開著時 MachineRules 照 CheckMineral 填，不管今晚會不會跑；
        /// 關著時一律 Ok。Status 在沒有別的圖示時把它算成 ⚠。
        /// </summary>
        public MineralLevel Mineral;

        // ── DNA 編輯器 ──
        /// <summary>MachineDnaManipulator.PlanOperation 不是 null；PlanBlocked＝它的 blockedReason 不是空的。</summary>
        public bool HasPlan, PlanBlocked;

        // ── 冰箱、販賣機、飲水機、酒架 ──
        /// <summary>今晚有東西可處理：冰箱兩區的物品數、販賣機的庫存數、飲水機不是空的水源數、酒架可熟成的酒數。</summary>
        public int UsableCount;

        // ── 循環養殖 ──
        public bool RasHasWater, RasHasLiveStock;
        /// <summary>4 個濾水器格裡的濾材；讀不到濾水器格時 null（不另外警告）。</summary>
        public FilterInfo Filters;

        // ── 回收機、拆解機──
        /// <summary>
        /// 今晚有東西可以處理（遊戲那晚才扣電）：回收機＝輸入格（儲存區 2）有料斗以外的東西（遊戲是第一件有配方的才扣電，mod 不能叫 FindRecipe，
        /// 輸入格又只放得進有配方的，所以這樣近似）；拆解機＝輸入格有自己的報廢機器（RUINED_MACHINE_V2_TAG，和遊戲的 MayEnterInput 同一個條件）；
        /// 再包裝機＝旁邊有碰到的自己的贓物（遊戲 RepackagerHelper.GetTargets 不是空的，MachineRules.RepackagerHasTargets）。
        /// 沒有就是缺料 💤（再包裝機是沒有贓物 💤；Decide）。拿不到輸入格時 MachineRules 填 true（當作有事做：寧可照算耗電，不說不扣，2026-12-08 審查定的）。其他機器不看。
        /// </summary>
        public bool HasInput;
        /// <summary>
        /// 回收機輸入格裡料斗以外的東西一共幾件（一件照 MachineLogic.RecyclerUnits）與每晚回收幾件（RecyclerItemsPerNight）：
        /// 剩幾天＝InputUnits ÷ ItemsPerNight 進一。只在「顯示進度」開著時讀（不然是 0，不顯示剩幾天）。
        /// 明寫初始值：離線測試只編這個檔、不編指派它們的 MachineRules.cs，不寫的話會有「從未指派」的警告（CS0649）。
        /// </summary>
        public int InputUnits = 0, ItemsPerNight = 0;

        // ── 彈藥復裝機──
        // 1.8.1 的「沒事做」（NothingToDo：再包裝機、彈藥復裝機沒事做的晚上耗電算 0）這一版拿掉了：兩台都有了自己的原因，
        // 有原因的晚上 Rules.TonightDraw 本來就不扣；彈藥復裝機「缺料卻會清洗」那晚照扣，另外看 CleanPending
        /// <summary>
        /// 開不了新的一發時缺哪一樣（MachineLogic.AmmoShortage 照遊戲 AmmoPressHelper.TryFindRound 算的）：NoProjectile、NoPowder、NoCasing、NoPrimer，
        /// 開得了是 None。只在不在裝一發（State 不是 STATE_WORKING）時填；在裝一發時遊戲不挑新的一發，沒有原因。
        /// 明寫初始值：離線測試只編這個檔、不編指派它的 MachineRules.cs（CS0649）。
        /// </summary>
        public Reason AmmoShortage = Reason.None;
        /// <summary>
        /// 今晚會清洗（遊戲 AmmoPressHelper.RunCleaning）：清洗中（AMMO_PRESS_CLEAN_OUTPUT_ID_STRING 不是空的，IsCleaning），
        /// 或清洗輸入格（6）有自己的、剩次數的、有清洗後 id 的用過彈殼（FindUsedCasing 找得到的，MachineLogic.AmmoCleanable）。
        /// 裝填缺料時這晚照樣扣電（Rules.TonightDraw 的 worksDespiteReason），狀態圖示不畫 💤（Status）；電不夠時 Judge 先把原因換成缺電、
        /// 缺哪一樣移到第二行原因，⚠ 是缺電的 IconOf 給的。
        /// </summary>
        public bool CleanPending = false;
        /// <summary>
        /// 清洗還要幾天（MachineLogic.AmmoCleaningDays）：今晚會清洗、「顯示進度」開著時 MachineRules 才算，其他是 0。
        /// MachineRules.Read 照抄到 MachineInfo.CleaningDays（Rules.MachineLines 今晚電夠就畫那行，剩 1 天也寫）。
        /// </summary>
        public long CleaningDays = 0;
        /// <summary>
        /// 彈藥天數（MachineLogic.AmmoLoadDays）：材料全部用完要幾晚。今晚會跑、裝填做得了（在裝一發，或 AmmoShortage 是 None）、
        /// 「顯示進度」開著時 MachineRules 才算，其他是 0。MachineRules.Read 照抄到 MachineInfo.AmmoDays。
        /// 明寫初始值：離線測試只編這個檔、不編指派它的 MachineRules.cs（CS0649）。
        /// </summary>
        public long AmmoDays = 0;

        // ── 原因最多 2／3 個時多讀的（1.14.0）──
        // 「顯示原因」選 1 個、只畫圖示的一輪、全店快照（Display 全關）時 MachineRules 不讀，留著預設值：預設值都是「不多寫」的那一邊，
        // 沒讀的事實不會冒出多的原因（MachineLogic.Reasons）
        /// <summary>
        /// 水耕機的水格確定不夠（沒種子時用）：沒有容器（遊戲 CanWater 要有容器，哪種種子都澆不了），或容器裡 0 ml。
        /// 沒種子時算不出一輪要多少水，所以只有這兩種才寫缺水。有種子時照舊看 EnoughWater。
        /// </summary>
        public bool WaterSlotDry = false;
        /// <summary>
        /// DNA 編輯器有能用的資料碟（沒種子時用；照遊戲 MachineDnaManipulator.PlanOperation 看碟的那一半）：輸入碟（2 格）寫過，
        /// 或輸出碟（4 格）是空白或寫過的。兩格都不行才多寫「缺資料碟」。預設 true（沒讀時不多寫）。
        /// </summary>
        public bool HasUsableDisk = true;
        /// <summary>
        /// 彈藥復裝機開不了新的一發時，第一個缺的（AmmoShortage）以外還缺的兩樣（MachineLogic.AmmoShortages 的第二、第三個），沒有是 None。
        /// 只在不在裝一發、AmmoShortage 不是 None、「顯示原因」選最多 2／3 個時填。
        /// </summary>
        public Reason AmmoShortage2 = Reason.None, AmmoShortage3 = Reason.None;
    }

    /// <summary>
    /// 一台機器今晚不會運作的原因，最多 3 個（1.14.0）：照加進來的先後，同一個原因只記一次，None 不記。
    /// 值型別、固定三格，每輪不配置清單（MachineInfo 也是三個欄位：Reason、SecondReason、ThirdReason）。
    /// </summary>
    struct ReasonList
    {
        public Reason A, B, C;
        public int Count;

        /// <summary>加一個原因：None、已經有的、滿 3 個時不加。</summary>
        public void Add(Reason r)
        {
            if (r == Reason.None || Count >= 3 || r == A || r == B || r == C) return;
            if (Count == 0) A = r;
            else if (Count == 1) B = r;
            else C = r;
            Count++;
        }

        /// <summary>第 i 個（0 起算），超出是 None。</summary>
        public Reason this[int i] => i == 0 ? A : i == 1 ? B : i == 2 ? C : Reason.None;
    }

    /// <summary>
    /// 每台機器今晚會不會動（機器裡的水與輸出區的格子）。不碰 Unity，離線測試也編這個檔。
    /// 照各機器每晚處理（onCycleEndSlotItemFunc）的判斷順序，取第一個擋住的原因。Decide 不看電：遊戲先看電的，這裡跳過電、照樣往下看，
    /// 別的原因優先（電量那行開著時紅字本來就看得到，先告訴你還缺什麼）；都沒有別的原因、電又不夠今晚用時才是缺電
    /// （WithPower，電那行照樣變紅）。門檻與順序照抄遊戲（出處寫在各方法），遊戲改了要跟著改。
    /// 狀態圖示的分類也在這裡（Status：原因＋事實 → ⚠／💤、✓）。
    /// </summary>
    static class MachineLogic
    {
        internal const string StateReady = "STATE_READY";
        internal const string StateWorking = "STATE_WORKING";
        internal const string StateDesequencing = "STATE_DESEQUENCING";

        /// <summary>熔爐一次要幾件廢金屬或礦（高爐模組 3 件），垃圾模組要幾件垃圾（MachineFurnace.Furnace 的每晚處理）。</summary>
        internal const int FurnaceOre = 2, FurnaceOreBlast = 3, FurnaceJunk = 6;

        /// <summary>熔爐數的材料（遊戲寫死的 identifier）：廢金屬、礦、垃圾。</summary>
        internal const string ScrapMetalId = "scrap_metal", OreId = "common_ore", JunkId = "junk";

        /// <summary>
        /// 壓縮品（101-Rev2 的壓縮工具做的，遊戲 MaterialCompactorHelper）的 tag 與件數 tag。這個檔不碰遊戲（離線測試也編），
        /// 自己寫和遊戲的常數同樣的字串。
        /// </summary>
        internal const string CompactedTag = "COMPACTED_MATERIAL_TAG", CompactedCountTag = "COMPACTED_MATERIAL_COUNT_INT";

        /// <summary>一個壓縮品最多幾件（MaterialCompactorHelper.MAX_STACK；GetCount 把 tag 的數夾在 1～這個數）。</summary>
        internal const int CompactedMax = 20;

        /// <summary>
        /// 材料 → 它的壓縮品的 identifier（MaterialCompactorHelper.KINDS 的 materialId → compactedId，101-Rev2）：廢金屬、垃圾（熔爐用的），
        /// 另外電子零件、電線、螺絲、印表機塑膠照抄（熔爐用不到，留著和遊戲的表一樣）。沒有壓縮品的材料回 null。
        /// </summary>
        internal static string CompactedIdOf(string materialId) => materialId switch
        {
            ScrapMetalId => "compacted_scrap_metal",
            JunkId => "compacted_junk",
            "common_electronic" => "common_electronic_tray",
            "wire" => "wire_spool",
            "nuts_metal" => "screw_box",
            "printer_plastic" => "filament_spool",
            _ => null,
        };

        /// <summary>
        /// 一個物品算幾件這種材料（照遊戲 MaterialCompactorHelper.UnitsOf，101-Rev2）：identifier 就是材料本身算 1 件（不看堆疊數量）；
        /// 是這種材料的壓縮品（identifier 是它的 compactedId，而且有 COMPACTED_MATERIAL_TAG）算裡面的件數，tag 的數夾在 1～20（GetCount）；
        /// 其他 0（沒有 tag 的同名物品也是 0）。compactedCount 只在是壓縮品時才用（呼叫端在 identifier 對、有 tag 時才讀，其他傳 0）。
        /// </summary>
        internal static int MaterialUnits(string materialId, string identifier, bool compactedTag, int compactedCount)
        {
            if (materialId == null || identifier == null) return 0;
            if (identifier == materialId) return 1;
            if (!compactedTag || identifier != CompactedIdOf(materialId)) return 0;
            return CompactedCount(compactedCount);
        }

        /// <summary>壓縮品裡有幾件（照遊戲 MaterialCompactorHelper.GetCount：COMPACTED_MATERIAL_COUNT_INT 夾在 1～20）。熔爐的件數與壓塊那行共用。</summary>
        internal static int CompactedCount(int raw) => raw < 1 ? 1 : raw > CompactedMax ? CompactedMax : raw;

        /// <summary>
        /// 是不是六種壓縮品之一（MaterialCompactorHelper.KINDS 的 compactedId，101-Rev2；和 CompactedIdOf 的表同一組）：廢金屬壓塊、垃圾壓塊、
        /// 電子元件托盤（普通）、螺絲盒、線纜捲軸、列印耗材捲軸。壓塊那行另外要有 COMPACTED_MATERIAL_TAG 才畫（呼叫端看）。
        /// </summary>
        internal static bool IsCompactedId(string identifier) => identifier switch
        {
            "compacted_scrap_metal" or "compacted_junk" or "common_electronic_tray" or "wire_spool" or "screw_box" or "filament_spool" => true,
            _ => false,
        };

        /// <summary>101-Rev2 的四台新機器的 identifier（FurnitureItemDirectory、RuinedMachineDirectory、ToolDirectory、ReloadDirectory 的 Add）。</summary>
        internal const string RecyclerId = "recycler", DeconstructorId = "deconstructor", RepackagerId = "repackager", AmmoPressId = "ammo_press";

        /// <summary>Module Programmer 一般版、超科技版的 identifier（ToolDirectory 30、31 行；ModuleProgrammerHelper.IDENTIFIER、HYPERTECH_IDENTIFIER）。</summary>
        internal const string ModuleProgrammerId = "module_programmer", ModuleProgrammerHypertechId = "module_programmer_hypertech";

        /// <summary>Module Programmer 一般版最多存多少充能（ModuleProgrammerHelper.MAX_ENERGY＝144＝6 次 × 24）。</summary>
        internal const int ModuleProgrammerMaxEnergy = 144;

        /// <summary>
        /// Module Programmer 今晚不充（遊戲 ModuleProgrammerHelper.ChargeForTheNight，101-Rev5 的 233～250 行）：一般版存滿 144 就直接回去、
        /// 不扣電；超科技版（MODULE_PROGRAMMER_HYPERTECH_TAG）沒有上限，照舊每晚充、扣電。charge＝MODULE_PROGRAMMER_CHARGE_INT 的數，
        /// 遊戲的 GetEnergy 先夾在 0 以上、一般版再夾在 144 以下，所以「夾完 ≥ 144」＝原本的數 ≥ 144。
        /// </summary>
        internal static bool ModuleProgrammerFull(bool hypertech, int charge) => !hypertech && charge >= ModuleProgrammerMaxEnergy;

        /// <summary>Module Programmer 改寫一次用掉多少充能＝一次可用次數（ModuleProgrammerHelper.REWRITE_COST；GetCharges 是 GetEnergy ÷ 24）。</summary>
        internal const int ModuleProgrammerChargeCost = 24;

        /// <summary>
        /// Module Programmer 就緒（照遊戲 ModuleProgrammerHelper.IsReady，101-Rev5 的 214～217 行：GetCharges ≥ 1）：可用次數至少 1 次就打勾，
        /// 一般版、超科技版同一個判斷。charge＝MODULE_PROGRAMMER_CHARGE_INT 的數；遊戲的 GetEnergy 先夾在 0 以上、一般版再夾在 144 以下，
        /// 夾完 ≥ 24 ＝原本的數 ≥ 24（上限 144 比 24 大，夾不夾都一樣），所以這裡不用分版本、也不用叫遊戲的 GetEnergy（那個經過 GetTagReadonly，會複製）。
        /// </summary>
        internal static bool ModuleProgrammerReady(int charge) => charge >= ModuleProgrammerChargeCost;

        /// <summary>Module Programmer 一般版最多幾次（ModuleProgrammerHelper.MAX_CHARGES＝6；一般版次數那行的分母，遊戲提示框也寫 6）。</summary>
        internal const int ModuleProgrammerMaxCharges = 6;

        /// <summary>
        /// Module Programmer 的可用次數（次數那行；照遊戲 ModuleProgrammerHelper.GetCharges，101-Rev5 的 199～212 行）：GetEnergy ÷ 24，
        /// GetEnergy＝充能夾在 0 以上，一般版再夾在 144 以下（超科技版沒有上限）。charge＝MODULE_PROGRAMMER_CHARGE_INT 的數；
        /// 是不是超科技版照遊戲看 tag（ModuleProgrammerHelper.IsHypertech），呼叫端給。
        /// </summary>
        internal static int ModuleProgrammerCharges(bool hypertech, int charge)
        {
            int energy = Math.Max(0, charge);
            if (!hypertech) energy = Math.Min(energy, ModuleProgrammerMaxEnergy);
            return energy / ModuleProgrammerChargeCost;
        }

        /// <summary>
        /// 是不是 Module Programmer（一般版或超科技版的 identifier）。MachineRules.ReadPower 只對這兩種讀充能、看存滿沒，
        /// MachineRules.Read 只對這兩種讀充能、看就緒沒；
        /// 是不是超科技版照遊戲看 tag（ModuleProgrammerHelper.IsHypertech），不看 identifier。
        /// </summary>
        internal static bool IsModuleProgrammer(string identifier) => identifier == ModuleProgrammerId || identifier == ModuleProgrammerHypertechId;

        /// <summary>
        /// 回收機每晚回收幾件（照抄遊戲 RecyclerHelper.GetItemsPerNight，101-Rev5 的 743～748 行）：
        /// round(4 ×(100＋性能加成)÷ 100，遠離零的四捨五入)，最少 1。performanceBonus＝機器的 TOTAL_PERCENTAGE_PERFORMANCE_BONUS_INT（模組的性能，%）。沒有隨機。
        /// </summary>
        internal static int RecyclerItemsPerNight(int performanceBonus) =>
            Math.Max(1, (int)Math.Round((double)(4 * (100 + performanceBonus)) / 100.0, MidpointRounding.AwayFromZero));

        /// <summary>
        /// 回收機輸入格裡的一個東西算幾件（照遊戲 RecyclerHelper.RunNight 851 行）：壓縮材料（六種之一、有 COMPACTED_MATERIAL_TAG，
        /// 遊戲的 KindOfCompacted）照裡面的件數（夾在 1～20，CompactedCount），其他照堆疊數量、最少 1。料斗由呼叫端先排除。
        /// compactedCount 只在 compacted 時才用。
        /// </summary>
        internal static int RecyclerUnits(bool compacted, int compactedCount, int unitCount) =>
            compacted ? CompactedCount(compactedCount) : Math.Max(1, unitCount);

        /// <summary>
        /// 輸出區的一個東西算幾個成品：進料斗、出料斗不算（0），其他照堆疊數量、最少 1（拆解機產出的壓塊一個算 1 個，
        /// 和格子裡看到的一樣，裡面幾件不算）。MachineRules.OutputCount 照它加。
        /// </summary>
        internal static int OutputUnits(bool hopper, int unitCount) => hopper ? 0 : Math.Max(1, unitCount);

        // ── 彈藥復裝機（1.8.1 的近似 AmmoPressIdle 由這一段取代）──

        /// <summary>彈藥復裝機零件的種類（AmmoPressHelper 的 KIND_*，RELOAD_COMPONENT_KIND_STRING 的值）。這個檔不碰遊戲，自己寫同樣的字串。</summary>
        internal const string AmmoProjectile = "projectile", AmmoPowder = "powder", AmmoCasing = "casing", AmmoPrimer = "primer", AmmoUsedCasing = "used_casing";

        // 每晚的點數不在這裡算：遊戲 101-Rev5 是 40＋10×速度升級、101-Rev6 改成 80＋…，一份 DLL 要兩條分支都對，
        // 所以由 MachineRules.AmmoSpeed 執行時叫遊戲的 AmmoPressHelper.GetSpeed，算好的值傳進 AmmoLoadDays、AmmoCleaningDays。

        /// <summary>
        /// 剩幾次（照遊戲 AmmoPressHelper.GetUsesLeft，101-Rev5 的 349～356 行）：一次性的零件（RELOAD_COMPONENT_SINGLE_TAG）一律 1，其他是 CURRENT_USE_COUNT_INT。
        /// </summary>
        internal static int AmmoUsesLeft(in AmmoPart p) => p.Single ? 1 : p.UseCount;

        /// <summary>
        /// 這個零件今晚拿得來用（照遊戲 AmmoPressHelper.IsUsable，741～748 行）：是這種零件（IsComponent：有 RELOAD_COMPONENT_TAG、種類字串一樣）、
        /// 是自己的、剩次數 &gt; 0。料斗沒有 RELOAD_COMPONENT_TAG，自然不算（不用另外排除）。
        /// </summary>
        internal static bool AmmoUsable(in AmmoPart p, string kind) => p.Component && p.Owned && kind == p.Kind && AmmoUsesLeft(p) > 0;

        /// <summary>
        /// 這種彈頭一發要幾次火藥（照遊戲 AmmoPressHelper.GetPowderUses，736～739 行）：RELOAD_PROJECTILE_POWDER_USES_INT，最少 1。
        /// </summary>
        internal static int AmmoPowderUses(int raw) => Math.Max(1, raw);

        /// <summary>
        /// 照遊戲的格子順序排（AmmoPressHelper.InGridOrder，762～776 行）：先比 modifiedShape 的 minY、再比 minX。整格一起排（料斗也在裡面，
        /// 料斗不受機器格子的放入規則限制），所以 ReadParts 對每一件都讀形狀。
        /// 比較要是完整的全序（AmmoCompare），插入排序遇到比不出來的才不會提早停下、把後面的彈頭擋在它後面（2026-12-13 只讀審查抓到：
        /// 沒讀形狀的料斗夾在兩件彈頭中間時，後面那件永遠排不到前面）。形狀是 null 的（格子裡的東西照理都有形狀）遊戲比不出來、順序不一定，
        /// 這裡一律排在有形狀的後面、彼此照原本的順序。遊戲用 List.Sort（不穩定的排序），同一個左上角的兩件誰先不一定；這裡用穩定的插入排序
        /// （一樣的照原本的順序），格子裡的東西照理不會有同一個左上角，遇到時只差在挑哪一發。排彈頭格與彈殼格：
        /// 彈殼的順序會影響扣哪一件（口徑 −1 的彈頭扣格子順序裡第一件可用的彈殼，遊戲 FindComponent，可能搶走另一種彈頭要的同口徑彈殼）；
        /// 火藥、底火只看「有沒有」與總數，順序不影響結果。
        /// 只在常駐重算時每台機器一次、格子最多十幾件，插入排序就夠。
        /// </summary>
        internal static void AmmoGridOrder(List<AmmoPart> parts)
        {
            for (int i = 1; i < parts.Count; i++)
            {
                var cur = parts[i];
                int j = i - 1;
                while (j >= 0 && AmmoCompare(parts[j], cur) > 0)
                {
                    parts[j + 1] = parts[j];
                    j--;
                }
                parts[j + 1] = cur;
            }
        }

        /// <summary>格子順序的全序：有形狀的在前、照 (minY, minX)；沒有形狀的在後、彼此一樣（穩定排序照原本的順序）。</summary>
        internal static int AmmoCompare(in AmmoPart a, in AmmoPart b)
        {
            if (a.HasShape != b.HasShape) return a.HasShape ? -1 : 1;
            if (!a.HasShape) return 0;
            int y = a.MinY.CompareTo(b.MinY);
            return y != 0 ? y : a.MinX.CompareTo(b.MinX);
        }

        /// <summary>
        /// 這件彈頭挑得上：可用（AmmoUsable）而且有子彈的 id（HasAmmoId）。遊戲對 id 是空的彈頭在火藥之後、彈殼之前跳過，
        /// 但它永遠做不成一發，原因與挑哪一發都當它不是可用的彈頭（只有它時寫缺彈頭）。
        /// </summary>
        internal static bool AmmoProjectileUsable(in AmmoPart p) => AmmoUsable(p, AmmoProjectile) && p.HasAmmoId;

        /// <summary>
        /// 彈藥復裝機開不了新的一發時缺哪一樣（照遊戲 AmmoPressHelper.TryFindRound，101-Rev5 的 680～734 行），開得了回 None、work 是那一發的功
        /// （StartRound 的 Mathf.Max(1, RELOAD_PROJECTILE_WORK_INT)；原本給剩幾天用，天數改由 AmmoLoadDays 算，現在只有離線測試讀它）。四個清單是彈頭（1）、火藥（2）、彈殼（3）、底火（4）四格的直接子物品，
        /// 料斗、別人的、剩 0 次的、種類不對的照樣放進來（AmmoUsable 自己排除）；projectiles 會被照格子順序排過（AmmoGridOrder）。
        /// 1. 火藥格裡可用的火藥剩幾次加起來；0 → 缺火藥（遊戲先看這個，彈頭格空的也是缺火藥）。
        /// 2. 彈頭格裡一個可用的彈頭都沒有 → 缺彈頭。
        /// 3. 照格子順序看每個可用的彈頭：要底火（沒有 RELOAD_PROJECTILE_NO_PRIMER_TAG）而底火格沒有可用的底火 → 卡在底火；火藥次數不夠這種彈頭（GetPowderUses）→ 卡在火藥；
        ///    彈殼格沒有同口徑（RELOAD_COMPONENT_CALIBER_INT 一樣；彈頭的口徑小於 0 時哪種都行，FindComponent 的 caliber &lt; 0）的可用彈殼 → 卡在彈殼；都過的就是今晚開始的那一發。
        /// 4. 一個都開不了：寫格子裡第一個可用的彈頭卡住的那一樣（底火 → 火藥 → 彈殼的順序）。火藥次數不夠算缺火藥、口徑不合算缺彈殼。
        /// 遊戲在火藥與彈殼之間另外看彈頭的 RELOAD_PROJECTILE_AMMO_ID_STRING：空的跳過（這裡照抄，AmmoProjectileUsable：當作不是可用的彈頭）；
        /// 不是空的再看是不是存在的物品（DirectoryMaster.Has），mod 不碰 DirectoryMaster（離線測試擋），遊戲自己做的彈頭都有存在的 id，這一半當作一律成立。
        /// </summary>
        internal static Reason AmmoShortage(List<AmmoPart> projectiles, List<AmmoPart> powders, List<AmmoPart> casings, List<AmmoPart> primers, out int work)
        {
            work = 0;
            long powder = 0;
            foreach (var p in powders)
                if (AmmoUsable(p, AmmoPowder)) powder += AmmoUsesLeft(p);
            if (powder <= 0) return Reason.NoPowder;
            bool primer = false;
            foreach (var p in primers)
                if (AmmoUsable(p, AmmoPrimer)) { primer = true; break; }
            AmmoGridOrder(projectiles);
            var first = Reason.None;
            foreach (var p in projectiles)
            {
                if (!AmmoProjectileUsable(p)) continue;
                Reason fail;
                if (!p.NoPrimer && !primer) fail = Reason.NoPrimer;
                else if (powder < AmmoPowderUses(p.PowderUses)) fail = Reason.NoPowder;
                else if (!HasCasing(casings, p.Caliber)) fail = Reason.NoCasing;
                else
                {
                    work = Math.Max(1, p.Work);
                    return Reason.None;
                }
                if (first == Reason.None) first = fail;
            }
            return first == Reason.None ? Reason.NoProjectile : first;
        }

        /// <summary>
        /// 彈藥復裝機開不了新的一發時缺的每一樣（1.14.0），最多 3 個；第一個一定和 AmmoShortage 一樣，開得了時是空的。
        /// 一步一步推「把前一個補好以後還會看到的」：算出一個原因（和 AmmoShortage 同一套挑法，AmmoFirst）→ 假設那一樣已經補齊 → 用同一套挑法再算一次，
        /// 開得了就停，不然加進清單：
        /// - 缺火藥 → 當作火藥無限；缺底火 → 當作有可用的底火；缺彈殼 → 當作剛剛卡住的那個彈頭的口徑有彈殼（彈頭的口徑小於 0 時是任何彈殼）。
        /// - 缺彈頭 → 補的是哪種彈頭不知道：彈殼格整格都沒有可用的彈殼時才加缺彈殼，底火、火藥不猜，停。
        /// 只寫確定缺的：例如左邊 .22、右邊 10mm 的彈頭、只有 10mm 的彈殼、火藥用完時只寫缺火藥（補了火藥今晚就做 10mm；2026-12-25 審查後改，
        /// 原本照格子順序第一個彈頭還缺什麼，會多寫缺彈殼）。不配置記憶體、不改清單裡的資料（之後 AmmoLoadDays 還要用）；
        /// projectiles 照 AmmoShortage 排過格子順序（AmmoGridOrder，排兩次結果不變）。
        /// </summary>
        internal static ReasonList AmmoShortages(List<AmmoPart> projectiles, List<AmmoPart> powders, List<AmmoPart> casings, List<AmmoPart> primers)
        {
            var list = new ReasonList();
            AmmoGridOrder(projectiles);
            long powder = 0;
            foreach (var p in powders)
                if (AmmoUsable(p, AmmoPowder)) powder += AmmoUsesLeft(p);
            bool primer = false;
            foreach (var p in primers)
                if (AmmoUsable(p, AmmoPrimer)) { primer = true; break; }
            var have = new AmmoAssume { Powder = powder, Primer = primer, Caliber1 = NoCaliber, Caliber2 = NoCaliber };
            for (int step = 0; step < 3; step++)
            {
                var r = AmmoFirst(projectiles, casings, have, out int stuckCaliber);
                if (r == Reason.None || list.Count > 0 && (r == list.A || r == list.B || r == list.C)) break;
                list.Add(r);
                switch (r)
                {
                    case Reason.NoPowder: have.Powder = long.MaxValue; break;
                    case Reason.NoPrimer: have.Primer = true; break;
                    case Reason.NoCasing:
                        if (stuckCaliber < 0) have.AnyCasing = true;
                        else if (have.Caliber1 == NoCaliber) have.Caliber1 = stuckCaliber;
                        else have.Caliber2 = stuckCaliber;
                        break;
                    case Reason.NoProjectile:
                        // 補的是哪種彈頭不知道：只有整格都沒有可用的彈殼才確定缺彈殼；底火不猜
                        if (!have.AnyCasing && have.Caliber1 == NoCaliber && !HasCasing(casings, -1)) list.Add(Reason.NoCasing);
                        return list;
                }
            }
            return list;
        }

        /// <summary>AmmoShortages 一步一步假設補齊的東西：火藥的總次數、有沒有底火、補了哪幾種口徑的彈殼（NoCaliber＝沒有）、任何口徑都有。</summary>
        struct AmmoAssume
        {
            public long Powder;
            public bool Primer, AnyCasing;
            public int Caliber1, Caliber2;
        }

        /// <summary>AmmoAssume 沒補口徑的記號（遊戲的口徑不會是這個值）。</summary>
        const int NoCaliber = int.MinValue;

        /// <summary>
        /// 照 AmmoShortage 同一套挑法、加上假設補齊的東西算第一個原因（AmmoShortages 用）：火藥總次數 0 → 缺火藥；照格子順序每個可用的彈頭看底火、火藥、彈殼，
        /// 第一個過的就是開得了（None）；都開不了時回格子裡第一個可用的彈頭卡住的那一樣，stuckCaliber＝那個彈頭的口徑；沒有可用的彈頭 → 缺彈頭。
        /// 不假設任何東西時結果和 AmmoShortage 一樣（離線測試亂數比對）。
        /// </summary>
        static Reason AmmoFirst(List<AmmoPart> projectiles, List<AmmoPart> casings, AmmoAssume have, out int stuckCaliber)
        {
            stuckCaliber = NoCaliber;
            if (have.Powder <= 0) return Reason.NoPowder;
            var first = Reason.None;
            foreach (var p in projectiles)
            {
                if (!AmmoProjectileUsable(p)) continue;
                Reason fail;
                if (!p.NoPrimer && !have.Primer) fail = Reason.NoPrimer;
                else if (have.Powder < AmmoPowderUses(p.PowderUses)) fail = Reason.NoPowder;
                else if (!HasCasing(casings, p.Caliber) && !Supplied(have, p.Caliber)) fail = Reason.NoCasing;
                else return Reason.None;
                if (first == Reason.None)
                {
                    first = fail;
                    stuckCaliber = p.Caliber;
                }
            }
            return first == Reason.None ? Reason.NoProjectile : first;
        }

        /// <summary>假設補齊的彈殼裡有沒有這個口徑能用的（口徑小於 0 的彈頭任何彈殼都行）。</summary>
        static bool Supplied(AmmoAssume have, int caliber) =>
            have.AnyCasing || (caliber < 0 ? have.Caliber1 != NoCaliber : caliber == have.Caliber1 || caliber == have.Caliber2);

        /// <summary>彈殼格有沒有這個口徑的可用彈殼（遊戲 FindComponent(casingGrid, "casing", caliber)：caliber &lt; 0 時不看口徑）。</summary>
        static bool HasCasing(List<AmmoPart> casings, int caliber)
        {
            foreach (var c in casings)
                if (AmmoUsable(c, AmmoCasing) && (caliber < 0 || c.Caliber == caliber)) return true;
            return false;
        }

        /// <summary>這是不是彈藥復裝機的四種缺料：Status 的「今晚會清洗就不畫 💤」只看這四種。</summary>
        internal static bool IsAmmoShortage(Reason r) => r == Reason.NoProjectile || r == Reason.NoPowder || r == Reason.NoCasing || r == Reason.NoPrimer;

        /// <summary>
        /// 清洗輸入格裡這件會被拿去洗（照遊戲 AmmoPressHelper.FindUsedCasing，958～968 行）：可用的用過彈殼（AmmoUsable(…, "used_casing")），
        /// 而且有清洗後的 id（RELOAD_USED_CASING_CLEAN_ID_STRING 不是空的）。沒有 id 的遊戲永遠不洗，剩幾天也不算它。
        /// </summary>
        internal static bool AmmoCleanable(in AmmoPart p) => AmmoUsable(p, AmmoUsedCasing) && p.HasCleanId;

        /// <summary>
        /// 洗一件用過彈殼要多少點數（照遊戲 AmmoPressHelper.GetCleaningWork，937～941 行）：max(1, 剩幾次) × max(1, RELOAD_USED_CASING_WORK_INT)。
        /// </summary>
        internal static long AmmoCleaningWork(in AmmoPart p) => (long)Math.Max(1, AmmoUsesLeft(p)) * Math.Max(1, p.CleanWork);

        /// <summary>
        /// 洗完全部還要多少點數：清洗中那一批剩的（cleaning 時 AMMO_PRESS_CLEAN_TARGET_INT − AMMO_PRESS_CLEAN_PROGRESS_INT，最少 0）
        /// ＋清洗輸入格裡每件會洗的（AmmoCleanable）的 AmmoCleaningWork。遊戲一晚洗完一批還有點數就接著洗下一批（RunCleaning 的迴圈），
        /// 所以剩幾天＝這個總數 ÷ 每晚點數進一（AmmoCleaningDays）。料斗晚上補料不預測。
        /// </summary>
        internal static long AmmoCleaningLeft(bool cleaning, int target, int progress, List<AmmoPart> usedCasings)
        {
            long left = cleaning ? Math.Max(0L, (long)target - progress) : 0L;
            foreach (var p in usedCasings)
                if (AmmoCleanable(p)) left += AmmoCleaningWork(p);
            return left;
        }

        /// <summary>
        /// 清洗還要幾天：work ÷ speed 進一；沒有要洗的（work ≤ 0）或速度 ≤ 0 時 0（不寫）。和 Rules.DaysLeft 不同：那個剩 0 也算 1 天
        /// （機器在做、今晚就完成），這裡 0 是「沒在洗」。speed 是遊戲 GetSpeed 的值（MachineRules.AmmoSpeed，裝填、清洗各有一份同樣多的點數，
        /// RunPressing、RunCleaning 各自 GetSpeed，不互搶）；問不到時是 0，天數不寫。
        /// </summary>
        internal static long AmmoCleaningDays(long work, int speed) => work <= 0 || speed <= 0 ? 0 : (work + speed - 1) / speed;

        /// <summary>
        /// 彈藥、清洗天數的上限：到這個數＝超過 99 天，資訊框寫「99+」（Strings.AmmoDaysText，照負的收支的還撐幾天 Rules.NightsCap）。
        /// 彈藥天數的模擬也照它停：累計的功超過 99 晚的點數就不再往下挑（AmmoLoadDays）。
        /// </summary>
        internal const int AmmoDaysCap = 100;

        /// <summary>
        /// 彈藥天數：材料全部用完要幾晚。照遊戲 AmmoPressHelper.RunPressing（101-Rev5 的 807～857 行，Rev6 一樣）：每晚的點數（speed，遊戲 GetSpeed 的值，
        /// MachineRules.AmmoSpeed 叫的，問不到時是 0，回 0 不寫）固定、沒有隨機，
        /// 做完一發剩的點數馬上接著開下一發，做到一半的進度留到隔天，產出放不下會溢到店裡（PlaceOrSpill → EmporiumTryAdd）、不會停，
        /// 所以全部天數＝總共的功 ÷ 每晚點數、進一（照今晚電夠算：電不夠時 Rules.MachineLines 不寫這行）。
        /// - 總共的功＝在裝一發（working，STATE_WORKING）時那一發剩的（target − current，最少 0）＋之後一發一發挑（照 TryFindRound，AmmoFindRound）、
        ///   照遊戲 StartRound 扣料（ConsumeUse：彈頭、彈殼各 1 次，火藥照彈頭要的次數，要底火的扣 1 次底火）到挑不出來為止的每一發的功（Mathf.Max(1, 功)）。
        /// - 火藥、底火只看可用的總次數（遊戲照格子順序扣，但之後挑的時候只看總數與「有沒有」）；彈殼照格子順序扣第一件合口徑的（遊戲 FindComponent），
        ///   彈頭扣挑到的那件。一次性的零件（RELOAD_COMPONENT_SINGLE_TAG）扣了就沒了（遊戲 Destroy）。
        /// - 在裝一發、之後一發都挑不出來、剩的是 0（目前已經 ≥ 目標）時算 1 天（今晚做完，同 Rules.DaysLeft）；不在裝一發又挑不出來時 0（不寫）。
        /// - 上限（Claude 定的）：累計的功超過 (AmmoDaysCap − 1) × speed 就停、回 AmmoDaysCap（寫 99+）。每一發至少 1 點，
        ///   每晚點數最多 180（101-Rev6 的 80＋10×10；Rev5 是 140），所以最多挑 99 × 180＋1 發就停；實際上彈頭格 4×4、一件 20 次，最多三百多發，每發 14 點以上。
        /// 料斗晚上補料不預測；電池中途沒電照樣寫（同其他機器）。
        /// 四個清單是 MachineRules 讀好的四格（料斗、別人的、剩 0 次的照樣在裡面，AmmoUsable 自己排除），**會被改掉**：彈頭、彈殼照格子順序排過，
        /// 挑到的零件剩幾次減掉（AmmoPart 是值型別，直接改清單裡那一格；不配置記憶體）。呼叫端讀完就清掉。
        /// </summary>
        internal static long AmmoLoadDays(bool working, int current, int target, List<AmmoPart> projectiles, List<AmmoPart> powders, List<AmmoPart> casings,
            List<AmmoPart> primers, int speed)
        {
            if (speed <= 0) return 0;
            long cap = (long)(AmmoDaysCap - 1) * speed;
            long work = working ? Math.Max(0L, (long)target - current) : 0L;
            long powder = 0, primer = 0;
            foreach (var p in powders)
                if (AmmoUsable(p, AmmoPowder)) powder += AmmoUsesLeft(p);
            foreach (var p in primers)
                if (AmmoUsable(p, AmmoPrimer)) primer += AmmoUsesLeft(p);
            AmmoGridOrder(projectiles);
            AmmoGridOrder(casings);
            bool any = working;
            while (work <= cap)
            {
                int pi = AmmoFindRound(projectiles, casings, powder, primer > 0, out int ci);
                if (pi < 0) break;
                var round = projectiles[pi];
                work += Math.Max(1, round.Work);
                powder -= AmmoPowderUses(round.PowderUses);
                if (!round.NoPrimer) primer--;
                projectiles[pi] = AmmoConsumed(round);
                casings[ci] = AmmoConsumed(casings[ci]);
                any = true;
            }
            if (!any) return 0;
            if (work > cap) return AmmoDaysCap;
            return work <= 0 ? 1 : (work + speed - 1) / speed;
        }

        /// <summary>
        /// 挑今晚的下一發（照遊戲 TryFindRound 成功的條件，AmmoShortage 同一套）：照格子順序（projectiles 要先排好）第一件可用的彈頭（AmmoProjectileUsable）、
        /// 要底火的有底火、火藥總次數夠這種彈頭（AmmoPowderUses）、彈殼格有合口徑的可用彈殼（照格子順序第一件，casings 要先排好）。
        /// 回傳彈頭在清單裡的位置（挑不到 −1），casing 是那件彈殼的位置。
        /// </summary>
        static int AmmoFindRound(List<AmmoPart> projectiles, List<AmmoPart> casings, long powder, bool primer, out int casing)
        {
            casing = -1;
            for (int i = 0; i < projectiles.Count; i++)
            {
                var p = projectiles[i];
                if (!AmmoProjectileUsable(p) || !p.NoPrimer && !primer || powder < AmmoPowderUses(p.PowderUses)) continue;
                for (int j = 0; j < casings.Count; j++)
                    if (AmmoUsable(casings[j], AmmoCasing) && (p.Caliber < 0 || casings[j].Caliber == p.Caliber))
                    {
                        casing = j;
                        return i;
                    }
            }
            return -1;
        }

        /// <summary>
        /// 扣一次（照遊戲 ConsumeUse）：一次性的零件扣了就沒了（遊戲 Destroy；這裡改成剩 0 次、不再是一次性），其他剩幾次減 1（遊戲 UseCountHelper.Use，最少 0）。
        /// </summary>
        internal static AmmoPart AmmoConsumed(AmmoPart p)
        {
            if (p.Single)
            {
                p.Single = false;
                p.UseCount = 0;
            }
            else p.UseCount = Math.Max(0, p.UseCount - 1);
            return p;
        }

        // ── 再包裝機降的熱度──

        /// <summary>再包裝機每碰到一邊降多少的基準、每次降溫升級多加多少、最多幾次升級、一件最多算幾邊（RepackagerHelper.HEAT_PER_SIDE、HEAT_UPGRADE_PER_SIDE、MAX_UPGRADES、MAX_SIDES_COUNTED）。</summary>
        internal const int RepackagerHeatPerSideBase = 8, RepackagerHeatPerUpgrade = 2, RepackagerMaxUpgrades = 4, RepackagerMaxSides = 4;

        /// <summary>
        /// 每碰到一邊每晚降多少（照遊戲 RepackagerHelper.GetHeatPerSide，101-Rev5 的 47～50 行）：8＋2×降溫升級（REPACKAGER_HEAT_UPGRADE_COUNT_INT，夾在 0～4）。
        /// </summary>
        internal static int RepackagerHeatPerSide(int heatUpgrades) =>
            RepackagerHeatPerSideBase + Math.Max(0, Math.Min(RepackagerMaxUpgrades, heatUpgrades)) * RepackagerHeatPerUpgrade;

        /// <summary>
        /// 一台再包裝機今晚對一件東西降多少熱度（照遊戲 RepackagerHelper.GetTargets、GetHeatReduction，166～185、161～164 行）：是贓物（STOLEN_TAG）、
        /// 是自己的、碰到的邊數 &gt; 0 時 min(邊數, 4) × RepackagerHeatPerSide，其他 0。只能拿同一格的東西來問（CountTouchingSides 用格子座標，
        /// 不同格子的比了沒有意義，遊戲的 FindAdjacentType 也只看同一格）：呼叫端 MachineRules.AddHeatDrops 只走再包裝機自己那一格的 childItems，
        /// 這裡不另外判斷（離線測試查原始碼）。相鄰（IsAdjacent）由呼叫端在這個 &gt; 0 之後才看（會複製清單）。
        /// </summary>
        internal static int RepackagerHeatDrop(bool stolen, bool owned, int touchingSides, int heatUpgrades) =>
            !stolen || !owned || touchingSides <= 0 ? 0 : Math.Min(touchingSides, RepackagerMaxSides) * RepackagerHeatPerSide(heatUpgrades);

        /// <summary>
        /// 再包裝機今晚會運作：自己的（遊戲 RunNight 開頭）、今晚會跑（在店裡各區）、電夠（powerStops＝Rules.PowerStopsTonight：
        /// 電那行紅字或電池槽沒有電源，和原因寫缺電同一個判斷）。有沒有贓物由呼叫端逐件看（沒有就不加任何數字）。
        /// </summary>
        internal static bool RepackagerWorksTonight(bool owned, bool runsTonight, bool powerStops) => owned && runsTonight && !powerStops;

        internal static MachineKind KindOf(string identifier) => identifier switch
        {
            "water_purifier" => MachineKind.Purifier,
            "moisture_farm" => MachineKind.MoistureFarm,
            "evaporator" => MachineKind.Evaporator,
            "furnace" => MachineKind.Furnace,
            "printer" => MachineKind.Printer,
            "desequencer" => MachineKind.Desequencer,
            "hydroponic" => MachineKind.Hydroponic,
            "plant_dna_manipulator" => MachineKind.DnaManipulator,
            "fridge" => MachineKind.Fridge,
            "vending_machine" => MachineKind.VendingMachine,
            "vending_fountain" => MachineKind.VendingFountain,
            "wine_rack" => MachineKind.WineRack,
            "ras" => MachineKind.Ras,
            TurboBoosterAdvId or TurboBoosterHypertechId => MachineKind.TurboBooster,
            RecyclerId => MachineKind.Recycler,
            DeconstructorId => MachineKind.Deconstructor,
            AmmoPressId => MachineKind.AmmoPress,
            RepackagerId => MachineKind.Repackager,
            _ => MachineKind.Other,
        };

        /// <summary>
        /// 非機器的物品有沒有狀態圖示（1.6.0 的非機器路線）：一次性渦輪增壓器（turbo_booster）；第 ③ 段的老鼠（rat）、
        /// 動物籠（animal_cage）、捕鼠夾（mouse_trap）（HusbandryDirectory 的 identifier）。其他是 None（照舊沒有圖示）。
        /// 只比 identifier，不配置（常駐那條路與全店快照每個物品都問）；遊戲的 tag 由 ItemReader.OtherKindOf 另外看。
        /// </summary>
        internal static OtherKind OtherKindOf(string identifier) => identifier switch
        {
            TurboBoosterId => OtherKind.DisposableTurbo,
            RatId => OtherKind.Rat,
            CageId => OtherKind.Cage,
            MouseTrapId => OtherKind.MouseTrap,
            MindReprogrammerId => OtherKind.MindReprogrammer,
            AutoButcherId => OtherKind.AutoButcher,
            ChemFinisherId => OtherKind.ChemFinisher,
            _ => OtherKind.None,
        };

        /// <summary>心智重編程器的 identifier（ToolDirectory 的 Add，Rev16 與 Rev13 一樣）。</summary>
        internal const string MindReprogrammerId = "mind_reprogrammer";

        /// <summary>
        /// 自動屠宰機（HusbandryDirectory 的 Add、MachineAutoButcher.IDENTIFIER）、化學製劑成型機（FurnitureItemDirectory 的 Add）的 identifier。
        /// </summary>
        internal const string AutoButcherId = "auto_butcher", ChemFinisherId = "chem_finisher";

        /// <summary>
        /// 自動屠宰機、化學製劑成型機：有輸出區、沒有電池槽的兩台。自己身上的 ✓ 是機器自己的圖示：跟「顯示完成圖示」，
        /// 不照「在箱子上顯示機器圖示」「在箱子上顯示動物圖示」換算（ItemReader.WithBox）；在別的箱子上算機器那一邊（IsAnimal 是 false）。
        /// </summary>
        internal static bool IsOutputMachine(OtherKind kind) => kind == OtherKind.AutoButcher || kind == OtherKind.ChemFinisher;

        /// <summary>
        /// 自動屠宰機插槽的儲存區編號（MachineHelper.GetBodyStorage）：動物籠 2（AnimalCage.GetButcherSlot，CreateCageWindow 的面板是籠子 0、分配器 1、屠宰機 2，
        /// 顯示順序另外排、不影響編號）、循環水養殖系統 5（MachineRAS.GetButcherSlot：0 電池、1 水、2 濾水器、3 分配器、4 魚缸、5 屠宰機）。
        /// 兩格都是 1×2 的 GridPixelElement，上面是包著單格的 MachineryIntake（MachineRules.PanelSlot 照順序找）。
        /// </summary>
        internal const int CageButcherStorage = 2, RasButcherStorage = 5;

        /// <summary>
        /// 這種非機器的物品在箱子上算動物那一邊（魚、老鼠、動物籠、捕鼠夾，跟著「在箱子上顯示動物圖示」）；不是的（一次性渦輪增壓器）
        /// 算機器那一邊、跟著「在箱子上顯示機器圖示」。
        /// </summary>
        internal static bool IsAnimal(OtherKind kind) => kind == OtherKind.Fish || kind == OtherKind.Rat || kind == OtherKind.Cage || kind == OtherKind.MouseTrap;

        /// <summary>老鼠、動物籠、捕鼠夾的 identifier（HusbandryDirectory 的 Add）。</summary>
        internal const string RatId = "rat", CageId = "animal_cage", MouseTrapId = "mouse_trap";

        /// <summary>
        /// 非機器的物品的狀態圖示（不碰 Unity；ItemReader.OtherStatus、StoreScan.Build 叫）：
        /// - 一次性渦輪增壓器：沒有狀態、永遠能用，自己的一律畫 ✓（ItemStatus.Ready，跟著「顯示渦輪增壓器就緒圖示」）；客人的不畫。
        /// - 魚：⚠ 與 ✓（鱘魚懷卵，跟著「顯示完成圖示」）照 FishRules.Icons 算好的；客人的不畫。沒有 💤。
        /// - 老鼠：⚠ 照 RatRules.Icons 算好的；客人的不畫。沒有 ✓、沒有 💤。
        /// - 動物籠：自己的、耐久 &lt; 20 時 ⚠（跟著「顯示警告圖示」）。
        /// - 捕鼠夾：自己的、格槽裡是老鼠時 ✓（跟著「顯示完成圖示」）。
        /// - 心智重編程器（1.8.0）：自己的、至少有一個特性按得下去時 ✓（ItemStatus.Mind，跟著「顯示心智重編程器」）；客人的不畫。
        /// - 自動屠宰機、化學製劑成型機：自己的、今晚會跑、輸出區有東西時 ✓（跟著「顯示完成圖示」）；不畫 ⚠、💤。
        /// 其他種類（None）沒有圖示。
        /// </summary>
        internal static ItemStatus OtherStatus(OtherKind kind, OtherFacts f)
        {
            switch (kind)
            {
                case OtherKind.DisposableTurbo: return f.Owned ? new ItemStatus(StatusIcon.None, false, false, true) : default;
                case OtherKind.Fish:
                    return f.Owned ? new ItemStatus(f.FishWarning ? StatusIcon.Warning : StatusIcon.None, f.FishDone) : default;
                case OtherKind.Rat: return f.Owned && f.RatWarning ? new ItemStatus(StatusIcon.Warning, false) : default;
                case OtherKind.Cage: return f.Owned && f.CageLow ? new ItemStatus(StatusIcon.Warning, false) : default;
                case OtherKind.MouseTrap: return f.Owned && f.TrapCaught ? new ItemStatus(StatusIcon.None, true) : default;
                case OtherKind.MindReprogrammer: return f.Owned && f.MindUsable ? new ItemStatus(StatusIcon.None, false, false, false, true) : default;
                case OtherKind.AutoButcher:
                case OtherKind.ChemFinisher: return f.Owned && f.RunsTonight && f.OutputCount > 0 ? new ItemStatus(StatusIcon.None, true) : default;
                default: return default;
            }
        }

        /// <summary>
        /// 機器裡那瓶水在第幾格（MachineHelper.GetBodyStorage 的編號）：淨水器、水分收集器、蒸餾器的容器格 2，
        /// 水耕機的水格 2（MachineHydroponic.GetWaterSlot），循環水養殖系統的水箱格 1（MachineRAS.GetWaterSlot，放 RAS_WATER_TANK_TAG 的專用水箱）。
        /// 沒有要顯示的水回 -1（自動售水機的三格水源不加）。
        /// </summary>
        internal static int WaterSlot(MachineKind kind) => kind switch
        {
            MachineKind.Purifier or MachineKind.MoistureFarm or MachineKind.Evaporator or MachineKind.Hydroponic => 2,
            MachineKind.Ras => 1,
            _ => -1,
        };

        /// <summary>有沒有機器裡那瓶水要顯示。</summary>
        internal static bool HoldsWater(MachineKind kind) => WaterSlot(kind) >= 0;

        /// <summary>
        /// 輸出區在第幾格（照 MachineHelper.GetBodyStorage 與各機器視窗建構時的面板順序，有電池槽的機器 0 都是電池）：熔爐 3、印表機 4、瓶子印表機 1、
        /// 解序器 4、DNA 編輯器 6（「輸出」那格，做完的資料碟退到這裡；4 是放空白資料碟的格）、水耕機 4。
        /// 決定 541：回收機 3、拆解機 3（MachineRecycler、MachineDeconstructor 的 CreateMachineInventoryWindow：0 電池、1 模組、2 輸入、3 產出、4 說明）、
        /// 彈藥復裝機 5（子彈的產出，MachineAmmoPress.OUTPUT_STORAGE_INDEX；清洗產出的 7 另外看 ExtraOutputSlot，兩格合計一個數）。
        /// 決定 826：沒有電池槽的兩台也列在這裡，mod 不當機器（不走 MachineRules.Read），由非機器的圖示路線讀（MachineRules.OwnOutput）：
        /// 自動屠宰機 0（MachineAutoButcher.GetOutputGrid：設定的分頁裡沒有儲存區，第一個就是 10×10 的輸出區）、
        /// 化學製劑成型機 2（MachineChemFinisher.CreateMachineInventoryWindow：0 模組、1 容器、2 輸出 6×4，控制那一欄只有按鈕與字）。沒有輸出區回 -1。
        /// </summary>
        internal static int OutputSlot(string identifier) => identifier switch
        {
            "furnace" => 3,
            "printer" => 4,
            "bottle_printer" => 1,
            "desequencer" => 4,
            "plant_dna_manipulator" => 6,
            "hydroponic" => 4,
            RecyclerId => 3,
            DeconstructorId => 3,
            AmmoPressId => 5,
            AutoButcherId => 0,
            ChemFinisherId => 2,
            _ => -1,
        };

        /// <summary>
        /// 第二個輸出區：彈藥復裝機的清洗產出 7（MachineAmmoPress.CLEAN_OUTPUT_STORAGE_INDEX，洗好的彈殼），和子彈的產出（OutputSlot）合計成一個成品數。
        /// 其他機器沒有，回 -1。
        /// </summary>
        internal static int ExtraOutputSlot(string identifier) => identifier == AmmoPressId ? 7 : -1;

        /// <summary>
        /// 在每晚的 early 那一輪（onCycleEndEarlySlotItemFunc）用電的機器：警報器 security_alarm（MachineAlarm.Alarme，
        /// early 裡 DrawPowerSource，一般那一輪是空的）。能量陣列、自製反應爐、循環水養殖系統、energy_credit_breeder 也在 early 充電，
        /// 和它的先後看 FindAllItem 的順序（breeder 放在警報器槽裡時一定是警報器先用電），所以「用電前一定充好的電」對它不成立，
        /// 紅字照遊戲原本的判斷（早充算 0，等於 CanDrawPowerSource）。2026-11-08 查正式版反編譯：early 那一輪用電的只有它；
        /// 在 late 那一輪（onCycleEndLateSlotItemFunc）用電的只有自動售水機 vending_fountain，那時 early 一定充完了，照一般的機器算。
        /// </summary>
        internal static bool DrawsPowerEarly(string identifier) => identifier == "security_alarm";

        /// <summary>Deal Maker、高級渦輪增壓器的 identifier（NightlyPowerUse 另外處理的兩台）。</summary>
        internal const string DealMakerId = "deal_maker", TurboBoosterAdvId = "turbo_booster_adv";

        /// <summary>
        /// 幻影投影機的 identifier（FurnitureItemDirectory 登記的）：放在垃圾場藏匿處裡時遊戲不啟用、不用電（MachineProjector 的每晚處理先看
        /// HiddenStashHelper.IsInStash），MachineRules.ReadPower 對它另外看。
        /// </summary>
        internal const string MirageProjectorId = "mirage_projector";

        /// <summary>一次性、超科技渦輪增壓器的 identifier（ToolDirectory）。</summary>
        internal const string TurboBoosterId = "turbo_booster", TurboBoosterHypertechId = "turbo_booster_hypertech";

        /// <summary>
        /// 渦輪增壓器每晚充多少的基準（MachineTurboBoosterAdv.POWER_USE＝高級每晚 +5、HYPERTECH_BASE_RATE＝超科技的充能速度 ≤ 0 時當 5；照抄遊戲寫死的數字）。
        /// </summary>
        internal const int TurboBaseRate = 5;

        /// <summary>
        /// 白天按次用電的機器（沒有 machinery_drawn_power，每晚不收錢；接電流轉換器時電那行寫用一次的價錢，Rules.PerUseEnergies）：
        /// 瓶子印表機、改造體掃描器。
        /// </summary>
        internal const string BottlePrinterId = "bottle_printer", AugScannerId = "aug_scanner";

        /// <summary>高級渦輪增壓器儲能到多少就不再充（MachineTurboBoosterAdv.POWER_TARGET，照抄遊戲寫死的數字）。</summary>
        internal const int TurboPowerTarget = 15;

        /// <summary>
        /// 機器今晚會運作時扣多少電。drawnPower＝machinery_drawn_power（MachineryHelper.GetMachinePowerUsage，
        /// 模組、冰箱與販賣機的大小會改它，讀現在的值），turboCharge＝高級渦輪增壓器的儲能（CURRENT_CHARGE_TAG），其他機器不用。
        /// - Deal Maker（deal_maker）：0。每晚不扣，白天有客人時按啟動才扣（正式版其實拿不到，以防萬一）。
        /// - 高級渦輪增壓器（turbo_booster_adv）：儲能 ≥ 15 時 0（每晚處理只把它設成準備好，不扣電），不然是 drawnPower
        ///   （遊戲寫死扣 5，和 tag 一樣）。
        /// - 其他：drawnPower。認得的機器、超科技渦輪增壓器（充能速度就是 tag）、警報系統、幻影投影機、別的 mod 的機器（和紅字、
        ///   遊戲提示框的假設一樣，當作每晚都扣）。沒有這個 tag 的（瓶子印表機、改造體掃描器）自然是 0。
        /// 今晚會不會真的運作另外看（Rules.TonightDraw）。負數當 0。
        /// </summary>
        internal static int NightlyPowerUse(string identifier, int drawnPower, int turboCharge)
        {
            if (drawnPower <= 0 || identifier == DealMakerId) return 0;
            if (identifier == TurboBoosterAdvId && turboCharge >= TurboPowerTarget) return 0;
            return drawnPower;
        }

        /// <summary>
        /// 電那行要不要判斷紅不紅：遊戲提示框的條件是機器有 machinery／machinery_drawn_power 標記（machineryTag）、
        /// 每晚耗電 &gt; 0；這裡把耗電換成今晚會扣的電（NightlyPowerUse），讓紅字＝今晚缺電。所以高級渦輪增壓器儲能滿 15 時
        /// （那晚遊戲不扣電，準備好以後拿去對機器用也不需要電池）不紅，電池槽空的時候也一樣；Deal Maker（每晚不扣，
        /// 正式版拿不到）照同一個原則一併不紅（實作時定的）。這兩台都和遊戲提示框的「能量不足」不一致。
        /// 夠不夠用照舊和 machinery_drawn_power 比（MachineRules.ReadPower）。
        /// </summary>
        internal static bool ChecksPower(bool machineryTag, string identifier, int drawnPower, int turboCharge) =>
            machineryTag && NightlyPowerUse(identifier, drawnPower, turboCharge) > 0;

        /// <summary>
        /// 加上缺電之後的原因：Decide 找不到別的原因（None）、今晚會跑（runsTonight，客人的、不在店裡各區的照舊不寫原因）、
        /// 電那行是紅字（insufficient，電不夠今晚用）時是缺電，其他照 Decide 的。原因照舊只有一行，別的原因優先。
        /// 電池槽空、機器每晚要用電時 insufficient 也成立（MachineRules.ReadPower），一樣寫缺電，不另外寫「沒電池」。
        /// 1.14.0「顯示原因」選最多 2／3 個時，第一個照舊是這裡的結果；缺電另外排在最後（Judge）。
        /// </summary>
        internal static Reason WithPower(Reason reason, bool runsTonight, bool insufficient) =>
            reason == Reason.None && runsTonight && insufficient ? Reason.NoPower : reason;

        /// <summary>
        /// 今晚不會動的原因（None＝會動或分不出來）與進度。不是今晚會跑的機器兩個都沒有。
        /// 不看電：缺電由呼叫端接著用 WithPower 補。有進度的機器在就緒、沒有原因時是 Starting（今晚會開始）：
        /// 電夠不夠另外看（Rules.StopsTonight）。
        /// </summary>
        internal static (Reason reason, ProgressKind progress) Decide(MachineKind kind, MachineFacts f)
        {
            if (!f.RunsTonight) return (Reason.None, ProgressKind.None);
            switch (kind)
            {
                case MachineKind.Purifier: return (Purifier(f), ProgressKind.None);
                case MachineKind.MoistureFarm:
                    // 照 onCycleEnd：容器有東西、剩下的空間不是 0（和 CanRunTonight 同一套，那個另外看電與擁有權）
                    if (!f.HasContainer) return (Reason.NoContainer, ProgressKind.None);
                    return (f.FreeCapacity == 0 ? Reason.OutputFull : Reason.None, ProgressKind.None);
                case MachineKind.Evaporator: return (Evaporator(f), ProgressKind.None);
                case MachineKind.Furnace:
                    return (FurnaceReason(f.OutputFitsIngot, f.OreCount, f.BlastModule, f.JunkModule, f.JunkCount, f.OutputFitsScrap), ProgressKind.None);
                case MachineKind.Printer: return Printer(f);
                case MachineKind.Desequencer: return Desequencer(f);
                case MachineKind.Hydroponic: return Hydroponic(f);
                case MachineKind.DnaManipulator: return Dna(f);
                case MachineKind.Fridge:
                case MachineKind.VendingMachine:
                case MachineKind.WineRack:
                    // 空的就直接結束、不耗電（冰箱、販賣機、酒架查過遊戲的每晚處理）
                    return (f.UsableCount == 0 ? Reason.NoInput : Reason.None, ProgressKind.None);
                case MachineKind.VendingFountain:
                    // 三格水源都空就不賣、不耗電；賣的是水，寫缺水
                    return (f.UsableCount == 0 ? Reason.NoWater : Reason.None, ProgressKind.None);
                case MachineKind.Ras:
                    // IsWorthRunning：有水、有活的魚，不然不耗電
                    if (!f.RasHasWater) return (Reason.NoWater, ProgressKind.None);
                    return (f.RasHasLiveStock ? Reason.None : Reason.NoInput, ProgressKind.None);
                case MachineKind.Recycler:
                    // RecyclerHelper.RunNight：輸入格沒有要回收的就不扣電（缺料 💤）；有的話寫剩幾天（ProgressKind.Items）
                    return f.HasInput ? (Reason.None, ProgressKind.Items) : (Reason.NoInput, ProgressKind.None);
                case MachineKind.Deconstructor:
                    // DeconstructorHelper.RunNight：輸入格沒有自己的報廢機器就不扣電（缺料 💤）；不寫進度（零件撬開才生成，總數事先不知道）
                    return (f.HasInput ? Reason.None : Reason.NoInput, ProgressKind.None);
                case MachineKind.AmmoPress: return AmmoPress(f);
                case MachineKind.Repackager:
                    // RepackagerHelper.RunNight：旁邊沒有碰到的自己的贓物（GetTargets 是空的）就不扣電（沒有贓物 💤）；沒有進度
                    return (f.HasInput ? Reason.None : Reason.NoStolen, ProgressKind.None);
                default: return (Reason.None, ProgressKind.None);
            }
        }

        /// <summary>
        /// 彈藥復裝機（AmmoPressHelper.RunPressing，101-Rev5 的 807～857 行）：在裝一發（STATE_WORKING）就接著做，沒有原因（Working）；
        /// 不然照遊戲挑新的一發（AmmoShortage，MachineRules 照 TryFindRound 的挑法算好）：挑不到寫缺哪一樣，挑得到今晚開始（Starting）。
        /// 彈藥天數不走一般機器的進度（材料全部用完要幾晚，MachineRules 照 AmmoLoadDays 算好放進 MachineFacts.AmmoDays）。
        /// 清洗另外看（CleanPending：裝填缺料、卻會清洗時原因照寫，Status 不畫 💤，電不夠時 Judge 換成缺電）。
        /// </summary>
        static (Reason, ProgressKind) AmmoPress(MachineFacts f)
        {
            if (f.State == StateWorking) return (Reason.None, ProgressKind.Working);
            if (f.AmmoShortage != Reason.None) return (f.AmmoShortage, ProgressKind.None);
            return (Reason.None, ProgressKind.Starting);
        }

        /// <summary>
        /// 循環水養殖系統今晚缺電（1.6.0 第 ② 段：缸裡的魚的窒息中，Claude 定的 1）：和資訊框的原因同一套（Decide＋WithPower），缸裡有活的
        /// （問這個的時候一定有：問的是缸裡的魚），所以＝今晚會跑、有水、電那行紅字。沒水時原因是缺水（魚寫「無水」或「水量不足」），不是缺電。
        /// </summary>
        internal static bool RasSuffocates(bool runsTonight, bool hasWater, bool insufficient)
        {
            var f = new MachineFacts { RunsTonight = runsTonight, RasHasWater = hasWater, RasHasLiveStock = true };
            return WithPower(Decide(MachineKind.Ras, f).reason, runsTonight, insufficient) == Reason.NoPower;
        }

        /// <summary>
        /// 狀態圖示：reason＝Decide 加上 WithPower 之後的原因（資訊框寫的那個），
        /// f＝同一份事實（OutputCount、循環水養殖系統的魚與濾材另外要讀，MachineRules 在要畫圖示時讀）。
        /// - 今晚不會跑的機器（客人的、不在店裡的）兩個都不畫，連 ✓ 也不畫。
        /// - 第一個圖示照原因分（IconOf）：⚠ 只留給真的卡住的（缺電、缺模組、無法開始、未選配方、放的卡不能寫、解序器與還有料的熔爐產出滿了、
        ///   水耕機種了種子但缺水），缺料、缺種子這類要補東西的是 💤。沒事做又沒電是 💤（Decide 的原因優先，
        ///   WithPower 只在沒有別的原因時才補缺電，順序本來就是這樣）。
        /// - 循環水養殖系統先看有沒有活魚（資訊框的原因照舊先看水）：沒有活魚 💤（不管有沒有水）；有活魚但缺水、缺電，
        ///   或濾材沒裝、加總 0是 ⚠。
        /// - ✓：輸出區有成品（料斗不算）；淨水器已淨化完、蒸餾器缺水（容器空或沒有可蒸發的）、水分收集器產出滿了
        ///   這三種同一個容器進出的做完時是 💤＋✓；水分收集器容器裡有水也打勾。
        ///   moistureFullOnly＝「水分收集器裝滿才打勾」（ReadContext.MoistureFarmFullOnly；必填，免得哪條路忘了給，照 ignoreFridges）：
        ///   開著時水分收集器只在產出滿了（Reason.OutputFull，一定和 💤 一起）才 ✓，容器裡有水但還沒滿不打勾；關著照決定 105。其他機器不看它。
        ///   蒸餾器的餾出液格不看：✓ 只看輸入的容器還有沒有會蒸發的液體（水、酒精、脂合劑，和遊戲蒸不蒸同一個判斷）。
        /// - 水耕機的礦物質：本來的第一個圖示是「不畫」（沒有原因）、礦物質範圍外（f.Mineral，設定開著才會有）→ ⚠。
        ///   本來就是 ⚠（缺水、缺電）或 💤（缺種子）的照舊，✓ 照舊（有成品就是 ⚠＋✓）。
        /// - 空機器：💤 而且輸入區全空（f.InputsEmpty）時帶「空機器」的記號（ItemStatus.EmptyIdle），畫不畫由「顯示閒置圖示」的三選一定
        ///   （IconSettings.Visible、BoxStatus）。放了一部分還缺一樣的（有容器但空了、有料不夠一爐、接著水罐沒種子、有水沒魚）不是空機器。
        /// - 回收機、拆解機：缺料是 💤，輸入格全空才帶空機器的記號（只放料斗算有放）；有料但缺電照舊 ⚠。
        ///   ✓ 照輸出區的成品數。
        /// - 彈藥復裝機：缺彈頭、缺火藥、缺彈殼、缺底火、今晚也不清洗是 💤；彈頭、火藥、彈殼、底火、清洗輸入五格全空（料斗算有放）
        ///   才帶空機器的記號。裝填缺料、但今晚會清洗（f.CleanPending）時不算閒置：不畫 💤（有做一邊就不畫）；電不夠時 Judge 已經把原因換成缺電
        ///   ，IconOf 照缺電 ⚠（這裡的 insufficient 只是保險）。✓ 是子彈與清洗兩個產出格合計。
        /// - 再包裝機：沒有贓物是 💤，而且算空機器（「顯示閒置圖示」選空機器除外時不畫）；有贓物、電不夠照舊缺電 ⚠。
        /// - 渦輪增壓器（1.6.0）：就緒（f.TurboReady）加 ✓ 的記號 Ready（跟著「顯示渦輪增壓器就緒圖示」，今晚不會跑的自己的也畫）；
        ///   電池槽空著而缺電的是 💤＋空機器的記號（不是 ⚠）；有裝電池但電不夠照舊 ⚠（就緒的超科技是 ⚠＋✓）。
        /// - 模組編程器（種類是 Other）：就緒（f.ProgrammerReady）加 ✓ 的記號 Programmer（跟著「顯示模組編程器」），
        ///   照增壓器：今晚不會跑的自己的也畫，缺電的 ⚠ 照樣 ⚠＋✓。
        /// insufficient＝電那行紅字（MachineInfo.Insufficient；必填，免得哪條路忘了給）：只有彈藥復裝機「缺料卻會清洗」那段看它，而且只是保險：
        /// 電不夠時 Judge 已經把原因換成缺電，走到那段的都是電夠、不畫圖示；⚠ 由缺電的 IconOf 給。其他機器的缺電已經在 reason 裡（WithPower）。
        /// </summary>
        internal static ItemStatus Status(MachineKind kind, MachineFacts f, Reason reason, bool moistureFullOnly, bool insufficient)
        {
            // 就緒的渦輪增壓器：自己的就畫 ✓（MachineRules 已經把擁有權算進 TurboReady），不看今晚會不會跑、不看電池，
            // 和一次性的一樣（OtherStatus）；不在店裡各區的自己的增壓器照樣打勾
            bool ready = kind == MachineKind.TurboBooster && f.TurboReady;
            // 就緒的模組編程器：照增壓器，擁有權 MachineRules 已經算進去（只對模組編程器填，不用再看種類）
            bool programmer = f.ProgrammerReady;
            if (!f.RunsTonight) return ready || programmer ? new ItemStatus(StatusIcon.None, false, false, ready, false, programmer) : default;
            bool done = f.OutputCount > 0;
            switch (kind)
            {
                case MachineKind.Purifier: done |= reason == Reason.MaxPurity; break;
                case MachineKind.MoistureFarm: done |= reason == Reason.OutputFull || !moistureFullOnly && f.HasContainer && f.ContainerWater > 0; break;
                case MachineKind.Evaporator: done |= reason == Reason.NoWater; break;
            }
            var icon = kind == MachineKind.Ras ? RasIcon(f, reason) : IconOf(kind, f, reason);
            if (kind == MachineKind.Hydroponic && icon == StatusIcon.None && f.Mineral != MineralLevel.Ok) icon = StatusIcon.Warning;
            bool empty = f.InputsEmpty;
            // 沒裝電池的渦輪增壓器：電池槽空著、缺電的（高級還沒就緒、超科技）當空機器的 💤，「顯示閒置圖示」預設的空機器除外不畫，
            // 收著備用的增壓器不會讓機器區一直亮 ⚠。資訊框照舊寫缺電（原因不變）；有裝電池但電不夠照舊 ⚠
            if (kind == MachineKind.TurboBooster && f.BatteryEmpty && icon == StatusIcon.Warning && reason == Reason.NoPower)
            {
                icon = StatusIcon.Idle;
                empty = true;
            }
            // 裝填缺料、但今晚會清洗：今晚在洗，不算閒置，不畫 💤；擋住清洗的只剩電（紅字）時 ⚠
            if (kind == MachineKind.AmmoPress && IsAmmoShortage(reason) && f.CleanPending)
                icon = insufficient ? StatusIcon.Warning : StatusIcon.None;
            // 再包裝機沒有贓物：它沒有放材料的格子，沒有贓物就是空機器（不用另外看格子）
            if (kind == MachineKind.Repackager && reason == Reason.NoStolen) empty = true;
            // 空機器的 💤：輸入區全空時帶記號，「顯示閒置圖示」選空機器除外時不畫（IconSettings.Visible）；⚠、✓ 照舊
            return new ItemStatus(icon, done, empty, ready, false, programmer);
        }

        /// <summary>收成不看生長評分的種子（填心果、水蘆葦；PlantList 的 FILLERWEED_SEED、HYDROREED_SEED）：礦物質不提醒。</summary>
        internal const string FillerweedSeed = "fillerweed_seed", HydroreedSeed = "hydroreed_seed";

        /// <summary>
        /// 水耕機的礦物質對種子的範圍（照遊戲 HydroponicHelper.HandleNutriment）：有種子、水罐裡有水（水 &gt; 0）、
        /// 不是填心果與水蘆葦（plantId＝HydroponicHelper.GetPlantId）時，比例（ratio，礦物質 ÷ 水的萬分比）&lt; level − range 是太少、
        /// &gt; level + range 是太多，剛好在邊界算範圍內（遊戲是嚴格的小於、大於）。沒種子、沒水時沒讀（Measured 是 false），
        /// 填心果、水蘆葦讀了但不提醒（Exempt，Result 一律 Ok；它們的下限是 0，本來也不會太少）。
        /// 呼叫端在沒種子、沒水時不用讀比例與範圍（傳 0）。
        /// </summary>
        internal static MineralCheck CheckMineral(bool hasSeed, bool hasWater, string plantId, int ratio, int level, int range)
        {
            if (!hasSeed || !hasWater) return default;
            bool exempt = plantId == FillerweedSeed || plantId == HydroreedSeed;
            var result = exempt ? MineralLevel.Ok
                : ratio < level - range ? MineralLevel.Low
                : ratio > level + range ? MineralLevel.High
                : MineralLevel.Ok;
            return new MineralCheck(true, exempt, ratio, level, range, result);
        }

        /// <summary>
        /// 「忽略沒裝電池的冰箱」：設定開著、是冰箱（identifier fridge）、電池槽空著（f.BatteryEmpty）。
        /// 電池槽空著的冰箱在遊戲裡本來就不會冰東西（冰箱每秒 PowerHelper.CanDrawPowerSource(電池, 1) 成立才冷藏），
        /// 拿來當倉庫用；販賣機這類同樣放得進格子的機器不算。
        /// </summary>
        internal static bool IgnoresFridge(MachineKind kind, MachineFacts f, bool ignoreFridges) =>
            ignoreFridges && kind == MachineKind.Fridge && f.BatteryEmpty;

        /// <summary>
        /// 判斷完填進 info（MachineRules.Read 讀好事實以後叫；不碰 Unity，離線測試直接叫）：原因＝Decide 加上 WithPower
        /// （Decide 不看電：沒有別的原因、今晚會跑、電那行紅字 info.Insufficient 才是缺電，「顯示電量」關掉時紅字看不到，
        /// 靠這行告訴你今晚不會動），icons（這一輪要畫狀態圖示，ReadContext.Icons）時照同一個原因算狀態圖示（Status）。
        /// ignoreFridges＝「忽略沒裝電池的冰箱」（ReadContext.IgnoreFridgesWithoutBattery；必填，免得哪條路忘了給）：成立時（IgnoresFridge）
        /// 沒有原因、沒有狀態圖示（⚠、💤 都不畫，閒置圖示的三選一選哪個都一樣；冰箱本來就沒有 ✓），全店快照的箱子表也就把它當成
        /// 沒有狀態的一台。info.Insufficient 不用清：電池槽空著時沒有電那行，Insufficient 另外只用在電池的紅字、今晚的電力收支
        /// （都只看有容量的電池，PowerKind.Battery）與剩幾天（冰箱沒有進度），原因已經清掉，缺電不會再冒出來。
        /// moistureFullOnly＝「水分收集器裝滿才打勾」（ReadContext.MoistureFarmFullOnly；必填，同上）：照樣交給 Status。
        /// maxReasons＝「顯示原因」最多寫幾個（1.14.0，Display.MaxReasons：不顯示 0、1 個 1、最多 2 個 2、最多 3 個 3；省略＝1，1.13.x 的樣子）：
        /// - 第一個（info.Reason）永遠和 1 個時一樣（Decide＋WithPower）：狀態圖示、剩幾天（Rules.StopsTonight）、扣不扣電、全店快照都只看它。
        /// - 2、3 個時接著寫「把前一個補好以後還會看到的」（Reasons，照判斷的順序、只寫確定缺的）；今晚會跑而且電不夠（Insufficient）時
        ///   缺電排最後、一定留位置：最多 N 個＝前 N−1 個原因＋缺電（沒有別的原因時本來就只有缺電）。
        /// - 彈藥復裝機今晚只有清洗要做而電不夠：照舊缺電在最上面、裝填缺哪一樣在下；1 個、最多 2 個都是這兩行，最多 3 個再加裝填還缺的第二樣。
        /// 回傳進度的狀態（MachineRules 照它讀點數）。
        /// </summary>
        internal static ProgressKind Judge(MachineInfo info, MachineKind kind, MachineFacts f, bool icons, bool ignoreFridges, bool moistureFullOnly, int maxReasons = 1)
        {
            info.SecondReason = Reason.None;
            info.ThirdReason = Reason.None;
            if (IgnoresFridge(kind, f, ignoreFridges))
            {
                info.Reason = Reason.None;
                info.Status = default;
                return ProgressKind.None;
            }
            var (first, progress) = Decide(kind, f);
            var reason = WithPower(first, f.RunsTonight, info.Insufficient);
            // 彈藥復裝機今晚只有清洗要做（裝填缺料、CleanPending）而電不夠：最上面一行「缺電」（整台共用），
            // 下面再一行裝填缺哪一樣（SecondReason）；圖示照缺電 ⚠（Status 的 IconOf）。裝填做得了而電不夠時 WithPower 本來就是缺電；
            // 今晚兩邊都沒事做時照舊只寫缺哪一樣、💤
            if (kind == MachineKind.AmmoPress && IsAmmoShortage(reason) && f.CleanPending && info.Insufficient)
            {
                info.SecondReason = reason;
                // 最多 3 個：缺電＋裝填缺的前兩樣（最多 2 個時是缺電＋1 樣，和 1 個一樣兩行）
                if (maxReasons >= 3) info.ThirdReason = Reasons(kind, f, reason).B;
                reason = Reason.NoPower;
            }
            else if (maxReasons >= 2 && first != Reason.None)
            {
                // 最多 2／3 個：第一個不動，後面接還缺的；電不夠時缺電排最後、留一格給它
                var more = Reasons(kind, f, first);
                bool power = f.RunsTonight && info.Insufficient;
                int room = Math.Min(maxReasons, 3) - (power ? 1 : 0);
                var shown = new ReasonList();
                shown.Add(first);
                for (int i = 1; i < room; i++) shown.Add(more[i]);
                if (power) shown.Add(Reason.NoPower);
                info.SecondReason = shown.B;
                info.ThirdReason = shown.C;
            }
            info.Reason = reason;
            if (icons) info.Status = Status(kind, f, reason, moistureFullOnly, info.Insufficient);
            return progress;
        }

        /// <summary>
        /// 「顯示原因」的四選一 → 最多寫幾個（1.14.0）：不顯示 0、1 個 1、最多 2 個 2、最多 3 個 3。Settings.ReadDisplay 填進 Display.MaxReasons。
        /// </summary>
        internal static int ReasonCount(MachineReasonMode mode) => mode switch
        {
            MachineReasonMode.Off => 0,
            MachineReasonMode.One => 1,
            MachineReasonMode.UpToTwo => 2,
            _ => 3,
        };

        /// <summary>
        /// 一台機器今晚不會運作的原因，最多 3 個（1.14.0，不含缺電，缺電由 Judge 排在最後）：first＝Decide 的原因（第一個，一定放第一個），
        /// 後面接「把前一個補好以後還會看到的」，照 Decide 的判斷順序，**只寫確定缺的**（推不出來的不猜）、同一個不重複。first 是 None 時回空的。
        /// - 印表機（就緒）：沒晶片、晶片沒選配方時只有它自己（不知道要什麼材料、模組）；有配方時缺料、缺模組各自看（缺料在前）。
        /// - 解序器（就緒）：缺鑰匙卡（沒卡）、缺晶片、有卡有晶片但寫不了（缺鑰匙卡）、產出滿了各自看；有卡沒晶片時寫不寫得了不猜。解序中只有產出滿了。
        /// - 水耕機：沒種子時，水格確定不夠（f.WaterSlotDry：沒容器或 0 ml）才加缺水（沒種子算不出一輪要多少水）。
        /// - DNA 編輯器（就緒、沒有計畫）：沒種子時，兩格資料碟都不能用（f.HasUsableDisk 不成立）才加缺資料碟。無法開始只有它自己。
        /// - 循環水養殖系統：缺水、缺料（沒有活的）各自看。
        /// - 熔爐：產出格放不下金屬錠時，材料不夠開一爐（HasFurnaceCharge 不成立）再加缺料。
        /// - 彈藥復裝機（不在裝一發）：MachineRules 照 AmmoShortages 算好的第二、第三個（f.AmmoShortage2、AmmoShortage3）。
        /// - 其他機器本來就只會有一個。
        /// </summary>
        internal static ReasonList Reasons(MachineKind kind, MachineFacts f, Reason first)
        {
            var list = new ReasonList();
            if (first == Reason.None) return list;
            list.Add(first);
            switch (kind)
            {
                case MachineKind.Printer:
                    if (f.State != StateReady || !f.HasChip || !f.ChipHasRecipe) break;
                    if (!f.HasRequiredItems) list.Add(Reason.NoInput);
                    if (!f.CanStart) list.Add(Reason.NoModule);
                    break;
                case MachineKind.Desequencer:
                    if (f.State != StateReady) break;
                    if (!f.HasCard) list.Add(Reason.NoCard);
                    if (!f.HasChip) list.Add(Reason.NoChip);
                    if (f.HasCard && f.HasChip && !f.CardWritable) list.Add(Reason.NoCard);
                    if (f.OutputOccupied) list.Add(Reason.OutputFull);
                    break;
                case MachineKind.Hydroponic:
                    if (!f.HasSeed && f.WaterSlotDry) list.Add(Reason.NoWater);
                    break;
                case MachineKind.DnaManipulator:
                    if (f.State == StateReady && !f.HasPlan && !f.HasSeed && !f.HasUsableDisk) list.Add(Reason.NoDisk);
                    break;
                case MachineKind.Ras:
                    if (!f.RasHasWater) list.Add(Reason.NoWater);
                    if (!f.RasHasLiveStock) list.Add(Reason.NoInput);
                    break;
                case MachineKind.Furnace:
                    if (!f.OutputFitsIngot && !HasFurnaceCharge(f.OreCount, f.BlastModule, f.JunkModule, f.JunkCount)) list.Add(Reason.NoInput);
                    break;
                case MachineKind.AmmoPress:
                    if (f.State == StateWorking) break;
                    list.Add(f.AmmoShortage2);
                    list.Add(f.AmmoShortage3);
                    break;
            }
            return list;
        }

        /// <summary>
        /// 水罐的狀態圖示：自己的水罐（GeneralHelper.IsItemOwned）裝了濾材、看得到的耐久加總是 0（FilterInfo.UsedUp）才 ⚠，
        /// 其他都不畫；水罐沒有 💤、✓。沒裝不畫：客人買水罐時裡面有濾材就不買（StoreClient.IsRefusingForFilterInside），
        /// 要賣的、剛買的水罐一定沒濾材，畫了會整片亮（資訊框照舊寫橘字「沒濾材」）。不是自己的照決定 110 不畫（資訊框照舊）。
        /// f 是 null（不是裝濾材的東西，或不是自己的、沒讀濾材）時不畫。
        /// </summary>
        internal static ItemStatus PitcherStatus(bool owned, FilterInfo f) =>
            owned && f != null && f.UsedUp ? new ItemStatus(StatusIcon.Warning, false) : default;

        /// <summary>
        /// 第一個圖示（循環水養殖系統以外）：原因 → ⚠／💤。
        /// - 缺電、缺模組（印表機）、無法開始（DNA 編輯器）、未選配方（印表機插著沒選配方的可編程晶片，晶片插著卻不會動）：⚠。
        /// - 產出滿了：熔爐要看材料夠不夠開一爐（HasFurnaceCharge；剩的不夠一錠是正常的結束，💤）、水分收集器是裝滿了（💤），
        ///   解序器（就緒或解序中）是 ⚠。
        /// - 缺鑰匙卡：解序器兩個分支共用這個字，輸入格有東西（HasCard）＝放的卡不能寫（不是鑰匙卡，或駭客空白門卡寫不了晶片的門卡）→ ⚠，空的 → 💤。
        /// - 缺水：水耕機（種了種子但水不夠一輪，作物停長）⚠；淨水器、蒸餾器、自動售水機 💤。
        /// - 其他原因（缺料、缺晶片、缺種子、缺資料碟、沒容器、已淨化完）：💤。沒有原因：不畫。
        /// </summary>
        static StatusIcon IconOf(MachineKind kind, MachineFacts f, Reason reason)
        {
            switch (reason)
            {
                case Reason.None: return StatusIcon.None;
                case Reason.NoPower:
                case Reason.NoModule:
                case Reason.Blocked:
                case Reason.NoRecipe:
                    return StatusIcon.Warning;
                case Reason.OutputFull:
                    if (kind == MachineKind.Furnace)
                        return HasFurnaceCharge(f.OreCount, f.BlastModule, f.JunkModule, f.JunkCount) ? StatusIcon.Warning : StatusIcon.Idle;
                    return kind == MachineKind.MoistureFarm ? StatusIcon.Idle : StatusIcon.Warning;
                case Reason.NoCard: return f.HasCard ? StatusIcon.Warning : StatusIcon.Idle;
                case Reason.NoWater: return kind == MachineKind.Hydroponic ? StatusIcon.Warning : StatusIcon.Idle;
                default: return StatusIcon.Idle;
            }
        }

        /// <summary>
        /// 循環水養殖系統的第一個圖示：沒有活魚 💤（不管有沒有水、濾材）；有活魚而且缺水（魚當晚就死）、缺電
        /// （WithPower 補的）、濾材沒裝或看得到的加總 0（RasFilterWarning；裝著的全都看不到耐久時只看「沒裝」）→ ⚠；其他不畫。
        /// 讀不到濾水器格（Filters 是 null）時不看濾材。紫外線燈不算濾材，只裝它時算沒裝。
        /// 缸用不到濾材（只養不怕髒水的魚，FilterInfo.NotNeeded）時濾材不算 ⚠ 的理由（RasFilterWarning 不成立），缺水、缺電照舊。
        /// </summary>
        static StatusIcon RasIcon(MachineFacts f, Reason reason)
        {
            if (!f.RasHasLiveStock) return StatusIcon.Idle;
            if (!f.RasHasWater || reason == Reason.NoPower || RasFilterWarning(f.Filters)) return StatusIcon.Warning;
            return StatusIcon.None;
        }

        /// <summary>
        /// 循環水養殖系統的濾材算不算 ⚠ 的理由：讀得到濾水器格，而且沒裝濾材、或看得到的耐久加總 0（FilterInfo.Warning）。
        /// 狀態圖示（RasIcon）與資訊框的行序（這時濾材那行移到原因後面、資訊框最上面；Rules.MachineLines）共用這一個條件，
        /// 兩邊不會一邊算 ⚠、一邊不算。null（讀不到濾水器格、不是循環水養殖系統）不算。
        /// 這裡只看濾材本身：有沒有活魚（沒有活魚時圖示是 💤）另外看，行序不看它（沒濾材的橘字、濾材 0 的紅字照樣要先看到）。
        /// 缸用不到濾材時不成立：FilterInfo.Warning 看 NotNeeded（MachineRules.Read 照 TankWasteOf 填的那一個），圖示與行序跟著一起變。
        /// </summary>
        internal static bool RasFilterWarning(FilterInfo filters) => filters != null && filters.Warning;

        /// <summary>
        /// 魚缸裡的活物對濾材的需要：一個一個加進來（AddStock），看最後是哪一種。
        /// </summary>
        internal enum TankWaste
        {
            /// <summary>沒有活物（空缸、只有死魚或食物）：照舊（圖示 💤，資訊框的濾材那行）。</summary>
            NoLiveStock,
            /// <summary>有活物，每一個都認得出種類、都不怕髒水（FishSpecies.ignoresWaste，現在只有陰溝羅非魚）：濾材用不到。</summary>
            WasteProofOnly,
            /// <summary>至少一個怕髒水，或認不出種類（別的 mod 加的魚，當成怕髒水）：照舊警告。後面不用再看。</summary>
            NeedsFilter,
        }

        /// <summary>
        /// 魚缸裡再加一個東西：live＝遊戲的 AquacultureHelper.IsLiveStock（活的成魚，或魚卵、魚苗的群；死魚不是），
        /// known＝認得出種類（FishReader.SpeciesOf 不是 null），ignoresWaste＝那個種類的 FishSpecies.ignoresWaste（認不出時不看）。
        /// 不是活物的不改；已經是 NeedsFilter 的一直是（呼叫端看到就可以停）。
        /// 認不出種類的當成怕髒水：遊戲水的檢查其實整個跳過它（ApplyWaterChecks 對種類是 null 的 continue），但別的 mod 加的魚怎麼算不一定，寧可照舊警告。
        /// </summary>
        internal static TankWaste AddStock(TankWaste soFar, bool live, bool known, bool ignoresWaste)
        {
            if (!live || soFar == TankWaste.NeedsFilter) return soFar;
            return known && ignoresWaste ? TankWaste.WasteProofOnly : TankWaste.NeedsFilter;
        }

        /// <summary>這缸用不到濾材（FilterInfo.NotNeeded）：有活物，而且全都不怕髒水。沒有活物、混養、有認不出種類的都不是。</summary>
        internal static bool FiltersNotNeeded(TankWaste t) => t == TankWaste.WasteProofOnly;

        /// <summary>
        /// 水耕機（MachineHydroponic 的每晚處理）：沒種子 → 不動（運作中也會被結束）；電不夠或水不夠一輪（private 的 CanWater）→ 不動。
        /// 產出不擋。都夠時：運作中就繼續；就緒就在今晚開始（HydroponicHelper.StartGrowing，接著同一晚 GrowOneCycle 先長一次）。
        /// </summary>
        static (Reason, ProgressKind) Hydroponic(MachineFacts f)
        {
            if (!f.HasSeed) return (Reason.NoSeed, ProgressKind.None);
            var progress = f.State == StateWorking ? ProgressKind.Working : ProgressKind.None;
            if (!f.EnoughWater) return (Reason.NoWater, progress);
            if (f.State == StateReady) progress = ProgressKind.Starting;
            return (Reason.None, progress);
        }

        /// <summary>
        /// 淨水器（MachinePurifier.WaterPurifier 的每晚處理）：容器格空 → 沒容器；容器空 → 缺水；
        /// 之後照遊戲淨化的方法算會不會去掉 0（PurifierReason）。1.4.0 起靠容器成分判斷的這幾種一律照真實的成分
        /// （拿掉「水質看得到才顯示」）；決定 636 起掃描器頁「要求有水質掃描器」勾著又沒有掃描器（f.CompositionUnknown）時
        /// 容器不空之後不判斷，照會運作算（照做法）。
        /// </summary>
        static Reason Purifier(MachineFacts f)
        {
            if (!f.HasContainer) return Reason.NoContainer;
            if (f.ContainerTotal <= 0) return Reason.NoWater;
            if (f.CompositionUnknown) return Reason.None;
            return PurifierReason(f.ContainerTotal, f.ContainerWater, f.PurifierCap, f.PurifierRemovable);
        }

        /// <summary>
        /// 淨水器今晚會不會淨化（容器不空之後；照遊戲淨化的方法算出會去掉 0 的情況）。遊戲去掉雜質的分法改過幾次：Rev16 以前是
        /// RemoveLargestFirst（先去掉量最多的）、101-Rev2 是 RemoveProportional（全部按比例）、101-Rev3 起是 RemoveOthersThenPurifierOnly
        /// （Rev4 的 MachinePurifier.cs 222 行：先按比例去掉重金屬與化學污染物以外的，再按比例去那兩種）。去掉 0 的條件（沒有水、
        /// 到純度上限、能去掉的雜質是 0）幾版都一樣，總共去掉的也都是 min(額度, 能去掉的總量)，所以這裡不用改，Rev13 也照用。
        /// 遊戲在去掉 0 時不耗電、不算運作：
        /// - 裡面根本沒有水（只有別的液體）：缺水。
        /// - 已經到這台的純度上限（雜質 ≤ 總量 ×(10000－上限)/10000），或剩下的雜質都不能被淨水器去掉：已淨化完。
        /// - 其他：會動。（今晚的額度 budget 是 0 時遊戲也去掉 0，只發生在效能加成 ≤ -100% 這種極端情況，不另外算。）
        /// cap＝MachinePurifier.GetMaxPurityCap（萬分比）；removable＝能被淨水器去掉（Liquid.canBeRemovedByPurifier）的雜質總量。
        /// </summary>
        internal static Reason PurifierReason(int total, int water, int cap, long removable)
        {
            if (total <= 0 || water <= 0) return Reason.NoWater;
            long allowed = (long)total * (10000 - cap) / 10000;
            long overCap = total - water - allowed;
            if (overCap <= 0) return Reason.MaxPurity;
            if (removable <= 0) return Reason.MaxPurity;
            return Reason.None;
        }

        /// <summary>
        /// 蒸餾器（MachineEvaporator）：容器格空 → 沒容器；容器空 → 缺水；不空但沒有會蒸發的液體（CanEvaporateContainer 不成立）
        /// → 缺水（1.4.0 起一律照真實的成分）。餾出液格不在判斷裡，沒有「產出滿了」。
        /// 決定 636：掃描器頁「要求有水質掃描器」勾著又沒有掃描器（f.CompositionUnknown）時容器不空的那個缺水不判斷，照會運作算。
        /// </summary>
        static Reason Evaporator(MachineFacts f)
        {
            if (!f.HasContainer) return Reason.NoContainer;
            if (f.ContainerTotal <= 0) return Reason.NoWater;
            if (f.CompositionUnknown) return Reason.None;
            return f.Evaporable ? Reason.None : Reason.NoWater;
        }

        /// <summary>
        /// 熔爐今晚會不會動（照 MachineFurnace 每晚處理的順序；電另外看）：
        /// 1. 產出格放不下金屬錠：整段都不跑 → 產出滿了。
        /// 2. 廢金屬＋礦（件數，不是堆疊數量；101-Rev2 起壓縮品照裡面的件數算，MaterialUnits）夠（2 件，高爐模組 3 件）→ 會動。
        /// 3. 不夠時，裝了垃圾模組：垃圾 ≥6 件（壓縮品同上）→ 產出格放得下廢金屬就會動，放不下 → 產出滿了。
        /// 4. 其他 → 缺料。
        /// </summary>
        internal static Reason FurnaceReason(bool outputFitsIngot, int oreCount, bool blastModule, bool junkModule, int junkCount, bool outputFitsScrap)
        {
            if (!outputFitsIngot) return Reason.OutputFull;
            if (oreCount >= (blastModule ? FurnaceOreBlast : FurnaceOre)) return Reason.None;
            if (junkModule && junkCount >= FurnaceJunk) return outputFitsScrap ? Reason.None : Reason.OutputFull;
            return Reason.NoInput;
        }

        /// <summary>
        /// 熔爐的材料夠不夠開一爐（產出格放不放得下另外看）：廢金屬＋礦夠（2 件，高爐模組 3 件），或裝了垃圾模組、垃圾 ≥6 件（件數同 FurnaceReason）。
        /// 產出滿了的時候用它分 ⚠ 與 💤（還有料但產出滿了才是卡住；剩的不夠一錠是正常的結束）。
        /// </summary>
        internal static bool HasFurnaceCharge(int oreCount, bool blastModule, bool junkModule, int junkCount) =>
            oreCount >= (blastModule ? FurnaceOreBlast : FurnaceOre) || junkModule && junkCount >= FurnaceJunk;

        /// <summary>熔爐材料格也收的兩種助熔劑（遊戲 MachineFurnace 的 mayInventoryAddItemFunc 與每晚處理找的 identifier）。</summary>
        internal const string FluxAgentId = "flux_agent", AdvancedFluxAgentId = "advanced_flux_agent";

        /// <summary>
        /// 熔爐的材料格算不算空機器：除了兩種助熔劑沒有別的東西時算空（一直放著助熔劑是常態，只放了它不算「玩家擺了料」）。
        /// 料斗照決定 183 算有放（料斗不算助熔劑）。items＝材料格裡每個東西的 identifier 與是不是料斗；空的也算空。
        /// 助熔劑不會被壓成壓塊（遊戲 MaterialCompactorHelper 只有廢金屬、垃圾那幾種），所以只比 identifier。
        /// 資訊框的原因照舊是缺料（FurnaceReason 本來就只數廢金屬、礦、垃圾）。
        /// </summary>
        internal static bool FurnaceLoadEmpty(IEnumerable<(string Id, bool Hopper)> items)
        {
            foreach (var (id, hopper) in items)
                if (hopper || (id != FluxAgentId && id != AdvancedFluxAgentId)) return false;
            return true;
        }

        /// <summary>
        /// 印表機（MachinePrinter.Printer 的每晚處理）：運作中就繼續（顯示進度）；就緒時依序要晶片、晶片有 PROGRESS_ITEM_TAG
        /// （101-Rev2 加的條件，MachinePrinter 153 行；沒選配方的可編程晶片沒有 → 未選配方）、材料齊（HasRequiredAdditionalItems）、
        /// CanStart（晶片要的金屬列印／CNC 模組；→ 缺模組）。都齊就在今晚開始（StartProgressTypeMachine 後接著
        /// ContinueProgressTypeMachine）。產出用 EmporiumTryAdd，不擋。
        /// Rev13 遊戲不看 PROGRESS_ITEM_TAG，但那一版的印表機晶片都有（ModuleDirectory 建的），沒有可編程晶片，結果一樣。
        /// </summary>
        static (Reason, ProgressKind) Printer(MachineFacts f)
        {
            if (f.State == StateWorking) return (Reason.None, ProgressKind.Working);
            if (f.State != StateReady) return (Reason.None, ProgressKind.None);
            if (!f.HasChip) return (Reason.NoChip, ProgressKind.None);
            if (!f.ChipHasRecipe) return (Reason.NoRecipe, ProgressKind.None);
            if (!f.HasRequiredItems) return (Reason.NoInput, ProgressKind.None);
            return f.CanStart ? (Reason.None, ProgressKind.Starting) : (Reason.NoModule, ProgressKind.None);
        }

        /// <summary>
        /// 解序器（MachineDesequencer）：解序中要產出格空著才繼續（顯示進度）；就緒時依序要：輸入有東西、晶片、輸入的卡能寫
        /// （CanWriteOn，101-Rev2：鑰匙卡 ACCESS_CARD，或晶片的門卡在駭客空白門卡能寫的清單裡；寫不了照舊是缺鑰匙卡）、產出格空著。
        /// 都齊就在今晚開始（StartProgressTypeMachine 後接著 ContinueProgressTypeMachine）。
        /// 駭客空白門卡寫完後可能留在輸入格（遊戲的 HACKED_KEYCARD_STAY_IN_INPUT_TAG），隔晚又會再寫一次，照遊戲就是今晚開始。
        /// </summary>
        static (Reason, ProgressKind) Desequencer(MachineFacts f)
        {
            if (f.State == StateDesequencing) return (f.OutputOccupied ? Reason.OutputFull : Reason.None, ProgressKind.Working);
            if (f.State != StateReady) return (Reason.None, ProgressKind.None);
            if (!f.HasCard) return (Reason.NoCard, ProgressKind.None);
            if (!f.HasChip) return (Reason.NoChip, ProgressKind.None);
            if (!f.CardWritable) return (Reason.NoCard, ProgressKind.None);
            return f.OutputOccupied ? (Reason.OutputFull, ProgressKind.None) : (Reason.None, ProgressKind.Starting);
        }

        /// <summary>
        /// DNA 編輯器（MachineDnaManipulator）：運作中就繼續（顯示進度）；就緒時 PlanOperation 是 null（沒事做）→ 沒種子是缺種子、
        /// 有種子是缺資料碟；有計畫但 blockedReason 不是空的 → 無法開始（詳細原因看遊戲的提示框）。
        /// 有計畫、沒被擋就在今晚開始（StartOperation 後接著 WorkOneCycle）。
        /// </summary>
        static (Reason, ProgressKind) Dna(MachineFacts f)
        {
            if (f.State == StateWorking) return (Reason.None, ProgressKind.Working);
            if (f.State != StateReady) return (Reason.None, ProgressKind.None);
            if (!f.HasPlan) return (f.HasSeed ? Reason.NoDisk : Reason.NoSeed, ProgressKind.None);
            return f.PlanBlocked ? (Reason.Blocked, ProgressKind.None) : (Reason.None, ProgressKind.Starting);
        }
    }
}
