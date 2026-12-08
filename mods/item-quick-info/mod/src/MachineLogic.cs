namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 這一版認得的機器（identifier → 種類，MachineLogic.KindOf）。其他的（只看電、按按鈕才動、別的 mod 的機器）是 Other。
    /// TurboBooster（1.6.0）＝高級、超科技渦輪增壓器（有電池槽，mod 當機器畫）：沒有原因可判（Decide 照 Other 一律沒有），
    /// 另外有就緒的 ✓、沒裝電池的 💤、還要幾晚；1.5.0 以前算 Other。
    /// </summary>
    enum MachineKind { Other, Purifier, MoistureFarm, Evaporator, Furnace, Printer, Desequencer, Hydroponic, DnaManipulator, Fridge, VendingMachine, VendingFountain, WineRack, Ras, TurboBooster }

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
    /// 加種類＝加一個 OtherKind、在 OtherFacts 加要讀的事實、在 OtherStatus 加一個 case、在 IsAnimal 決定算哪一邊。加在最後。
    /// 水罐（PitcherStatus）、自製反應爐（ReactorStatus）在這條路以前就有，照舊各走各的。
    /// </summary>
    enum OtherKind { None, DisposableTurbo, Fish, Rat, Cage, MouseTrap, MindReprogrammer }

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
    }

    /// <summary>
    /// 有進度的機器今晚的進度：None＝不顯示剩幾天；Working＝運作中（目前／目標讀機器的點數）；
    /// Starting＝就緒、東西放齊，今晚會開始（遊戲開始的那晚就先做一次，目前從 0 算、目標是開始時會設的）。
    /// 今晚會不會真的動（電夠不夠、有沒有電池）另外看 Rules.StopsTonight。
    /// </summary>
    enum ProgressKind { None, Working, Starting }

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

        public ItemStatus(StatusIcon icon, bool done, bool emptyIdle = false, bool ready = false, bool mind = false)
        {
            Icon = icon;
            Done = done;
            EmptyIdle = icon == StatusIcon.Idle && emptyIdle;
            Ready = ready;
            Mind = mind;
        }

        /// <summary>都沒有：不畫。</summary>
        public bool IsEmpty => Icon == StatusIcon.None && !Done && !Ready && !Mind;

        public bool Equals(ItemStatus o) => Icon == o.Icon && Done == o.Done && EmptyIdle == o.EmptyIdle && Ready == o.Ready && Mind == o.Mind;

        /// <summary>
        /// 除錯 log 用：警告、閒置（空機器的寫「閒置（空機器）」）、完成、就緒（渦輪增壓器）、可用（心智重編程器），好幾個時用「＋」接起來；沒有是「無」。
        /// 沒有就緒、可用時和 1.5.0 的字一樣。
        /// </summary>
        public override string ToString()
        {
            string first = Icon == StatusIcon.Warning ? "警告" : Icon == StatusIcon.Idle ? (EmptyIdle ? "閒置（空機器）" : "閒置") : null;
            string s = first;
            if (Done) s = s == null ? "完成" : s + "＋完成";
            if (Ready) s = s == null ? "就緒" : s + "＋就緒";
            if (Mind) s = s == null ? "可用" : s + "＋可用";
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
    /// 動物那一邊（缸外今晚會死的魚、老鼠的 ⚠、動物籠的耐久低、捕鼠夾的 ✓、機器區裡循環水養殖系統的動物部分）另外記原始的台數
    /// （AnimalWarning、AnimalDone，AddAnimal、AddRasAnimal；Animals 是有動物狀態的非機器物品幾個，給除錯 log 與全店核對：
    /// 養殖系統的動物部分不算，那台已經在 Machines 裡），跟著「在箱子上顯示動物圖示」（IconSettings.AnimalBoxStatus），
    /// 不算進上面那幾個：機器那一邊的 IconSettings.BoxStatus 不看它們。
    /// </summary>
    struct BoxSummary
    {
        public int Warning, Idle, IdleEmpty, Done, Machines, Reactors, Ready, Others, Minds;
        public int AnimalWarning, AnimalDone, Animals;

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
        /// 心智重編程器（1.8.0）。
        /// 台數照 Others 記，圖示照機器一樣算。
        /// </summary>
        public void AddOther(ItemStatus s)
        {
            Others++;
            Count(s);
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
        }

        public bool Equals(BoxSummary o) =>
            Warning == o.Warning && Idle == o.Idle && IdleEmpty == o.IdleEmpty && Done == o.Done && Machines == o.Machines && Reactors == o.Reactors
            && Ready == o.Ready && Others == o.Others && Minds == o.Minds && AnimalWarning == o.AnimalWarning && AnimalDone == o.AnimalDone && Animals == o.Animals;

        /// <summary>
        /// 全店核對用：「警告 1、閒置 0、空機器 1、完成 2（3 台）」；有就緒的渦輪增壓器時「完成 2」後面接「、就緒 1」，用得上的心智重編程器再接「、可用 1」，
        /// 有非機器的物品時括號裡接「、其他 1 個」，
        /// 有今晚會爆炸的反應爐時後面接「、今晚爆炸的反應爐 1」，有動物那一邊的狀態時最後接「、動物 3 個（警告 2、完成 1）」（沒有時和以前的字一樣）。
        /// 動物的個數和除錯 log 一樣不算養殖系統的動物部分：只有養殖系統的 ⚠ ✓ 時寫「、動物（警告 1、完成 0）」，警告、完成的個數含養殖系統的。
        /// </summary>
        public override string ToString() =>
            $"警告 {Warning}、閒置 {Idle}、空機器 {IdleEmpty}、完成 {Done}" + (Ready > 0 ? $"、就緒 {Ready}" : "") + (Minds > 0 ? $"、可用 {Minds}" : "")
            + $"（{Machines} 台" + (Others > 0 ? $"、其他 {Others} 個" : "") + "）"
            + (Reactors > 0 ? $"、今晚爆炸的反應爐 {Reactors}" : "")
            + (HasAnimalSide ? "、動物" + (Animals > 0 ? $" {Animals} 個" : "") + $"（警告 {AnimalWarning}、完成 {AnimalDone}）" : "");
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

        // ── 101-Rev2 的四台新機器──
        /// <summary>
        /// Recycler、Deconstructor、Repackager、Ammo Reloading Press（遊戲還沒有中文名稱）今晚沒事做（MachineRules.NothingToDoTonight；遊戲那晚不扣電）：只用來把今晚的耗電算成 0
        /// （Rules.TonightDraw），原因、進度、狀態圖示都照 Other 不變。只在要算今晚的電力收支、今晚會跑時讀；其他機器一律 false。
        /// </summary>
        public bool NothingToDo;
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
        /// 壓縮品（101-Rev2 的壓縮工具做的，遊戲 MaterialCompactorHelper）的 tag 與件數 tag。遊戲的常數（const）在 Rev13 沒有這個類別，
        /// 這裡自己寫同樣的字串（舊版沒有壓縮品，判斷自然不成立）。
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
            return compactedCount < 1 ? 1 : compactedCount > CompactedMax ? CompactedMax : compactedCount;
        }

        /// <summary>101-Rev2 的四台新機器的 identifier（FurnitureItemDirectory、RuinedMachineDirectory、ToolDirectory、ReloadDirectory 的 Add）。</summary>
        internal const string RecyclerId = "recycler", DeconstructorId = "deconstructor", RepackagerId = "repackager", AmmoPressId = "ammo_press";

        /// <summary>
        /// Ammo Reloading Press 今晚確定沒事做（遊戲 AmmoPressHelper.RunNightWithCleaning，101-Rev2）。遊戲每晚最多扣一次電，
        /// 扣在「裝填」或「清洗」第一次真的要做的時候（TryDrawCyclePower），兩邊都沒事做就不扣。這裡是保守的近似：確定沒事做才回 true。
        /// - working：MACHINE_STATE_TAG 是 STATE_WORKING（正在裝一發，今晚會接著做、扣電）。
        /// - cleaning：AMMO_PRESS_CLEAN_OUTPUT_ID_STRING 不是空的（正在清洗彈殼，今晚會接著做、扣電）。
        /// - 開一發新的（TryFindRound）要彈頭、火藥、彈殼都有，要底火的彈頭還要有底火：projectile、powder、casing 是那三格有沒有料斗以外的東西，
        ///   primerReady＝底火格有東西、或彈頭格裡有不用底火的彈頭（RELOAD_PROJECTILE_NO_PRIMER_TAG）。口徑對不對、剩幾次、是不是自己的不看
        ///   （都有東西但口徑不合時照舊當作會扣電）。
        /// - usedCasing：清洗輸入格有料斗以外的東西（FindUsedCasing 會找到的；同上不看細節）。料斗晚上補料不預測（送料的進料斗順序設在機器之前時少算一晚）。
        /// </summary>
        internal static bool AmmoPressIdle(bool working, bool cleaning, bool projectile, bool powder, bool casing, bool primerReady, bool usedCasing) =>
            !working && !cleaning && !(projectile && powder && casing && primerReady) && !usedCasing;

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
            _ => OtherKind.None,
        };

        /// <summary>心智重編程器的 identifier（ToolDirectory 的 Add，Rev16 與 Rev13 一樣）。</summary>
        internal const string MindReprogrammerId = "mind_reprogrammer";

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
        /// 輸出區在第幾格（照 MachineHelper.GetBodyStorage 與各機器視窗建構時的面板順序，0 都是電池）。只列有電池槽的機器
        /// （機器標籤只畫在有電池槽的，化學製劑成型機、自動屠宰機沒有電池槽）：熔爐 3、印表機 4、瓶子印表機 1、箱子販賣機 1、
        /// 解序器 4、DNA 編輯器 6（「輸出」那格，做完的資料碟退到這裡；4 是放空白資料碟的格）、水耕機 4。沒有輸出區回 -1。
        /// </summary>
        internal static int OutputSlot(string identifier) => identifier switch
        {
            "furnace" => 3,
            "printer" => 4,
            "bottle_printer" => 1,
            "box_dispenser" => 1,
            "desequencer" => 4,
            "plant_dna_manipulator" => 6,
            "hydroponic" => 4,
            _ => -1,
        };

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

        /// <summary>一次性、超科技渦輪增壓器的 identifier（ToolDirectory）。</summary>
        internal const string TurboBoosterId = "turbo_booster", TurboBoosterHypertechId = "turbo_booster_hypertech";

        /// <summary>
        /// 渦輪增壓器每晚充多少的基準（MachineTurboBoosterAdv.POWER_USE＝高級每晚 +5、HYPERTECH_BASE_RATE＝超科技的充能速度 ≤ 0 時當 5；照抄遊戲寫死的數字）。
        /// </summary>
        internal const int TurboBaseRate = 5;

        /// <summary>
        /// 白天按次用電的機器（沒有 machinery_drawn_power，每晚不收錢；接電流轉換器時電那行寫用一次的價錢，Rules.PerUseEnergies）：
        /// 瓶子印表機、改造體掃描器、箱子販賣機。
        /// </summary>
        internal const string BottlePrinterId = "bottle_printer", AugScannerId = "aug_scanner", BoxDispenserId = "box_dispenser";

        /// <summary>箱子販賣機按一次用多少電（kJ）：遊戲在按鈕的處理裡寫死 1（MachineBoxDispenser，沒有常數），照抄。</summary>
        internal const int BoxDispenserUse = 1;

        /// <summary>高級渦輪增壓器儲能到多少就不再充（MachineTurboBoosterAdv.POWER_TARGET，照抄遊戲寫死的數字）。</summary>
        internal const int TurboPowerTarget = 15;

        /// <summary>
        /// 機器今晚會運作時扣多少電。drawnPower＝machinery_drawn_power（MachineryHelper.GetMachinePowerUsage，
        /// 模組、冰箱與販賣機的大小會改它，讀現在的值），turboCharge＝高級渦輪增壓器的儲能（CURRENT_CHARGE_TAG），其他機器不用。
        /// - Deal Maker（deal_maker）：0。每晚不扣，白天有客人時按啟動才扣（正式版其實拿不到，以防萬一）。
        /// - 高級渦輪增壓器（turbo_booster_adv）：儲能 ≥ 15 時 0（每晚處理只把它設成準備好，不扣電），不然是 drawnPower
        ///   （遊戲寫死扣 5，和 tag 一樣）。
        /// - 其他：drawnPower。認得的機器、超科技渦輪增壓器（充能速度就是 tag）、警報系統、幻影投影機、別的 mod 的機器（和紅字、
        ///   遊戲提示框的假設一樣，當作每晚都扣）。沒有這個 tag 的（瓶子印表機、箱子販賣機、改造體掃描器）自然是 0。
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
                default: return (Reason.None, ProgressKind.None);
            }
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
        /// - 渦輪增壓器（1.6.0）：就緒（f.TurboReady）加 ✓ 的記號 Ready（跟著「顯示渦輪增壓器就緒圖示」，今晚不會跑的自己的也畫）；
        ///   電池槽空著而缺電的是 💤＋空機器的記號（不是 ⚠）；有裝電池但電不夠照舊 ⚠（就緒的超科技是 ⚠＋✓）。
        /// </summary>
        internal static ItemStatus Status(MachineKind kind, MachineFacts f, Reason reason, bool moistureFullOnly)
        {
            // 就緒的渦輪增壓器：自己的就畫 ✓（MachineRules 已經把擁有權算進 TurboReady），不看今晚會不會跑、不看電池，
            // 和一次性的一樣（OtherStatus）；不在店裡各區的自己的增壓器照樣打勾
            bool ready = kind == MachineKind.TurboBooster && f.TurboReady;
            if (!f.RunsTonight) return ready ? new ItemStatus(StatusIcon.None, false, false, true) : default;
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
            // 空機器的 💤：輸入區全空時帶記號，「顯示閒置圖示」選空機器除外時不畫（IconSettings.Visible）；⚠、✓ 照舊
            return new ItemStatus(icon, done, empty, ready);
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
        /// 回傳進度的狀態（MachineRules 照它讀點數）。
        /// </summary>
        internal static ProgressKind Judge(MachineInfo info, MachineKind kind, MachineFacts f, bool icons, bool ignoreFridges, bool moistureFullOnly)
        {
            if (IgnoresFridge(kind, f, ignoreFridges))
            {
                info.Reason = Reason.None;
                info.Status = default;
                return ProgressKind.None;
            }
            var (reason, progress) = Decide(kind, f);
            reason = WithPower(reason, f.RunsTonight, info.Insufficient);
            info.Reason = reason;
            if (icons) info.Status = Status(kind, f, reason, moistureFullOnly);
            return progress;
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
        /// （拿掉「水質看得到才顯示」）。
        /// </summary>
        static Reason Purifier(MachineFacts f)
        {
            if (!f.HasContainer) return Reason.NoContainer;
            if (f.ContainerTotal <= 0) return Reason.NoWater;
            return PurifierReason(f.ContainerTotal, f.ContainerWater, f.PurifierCap, f.PurifierRemovable);
        }

        /// <summary>
        /// 淨水器今晚會不會淨化（容器不空之後；照遊戲淨化的方法算出會去掉 0 的情況）。101-Rev2 起遊戲改成按比例淨化（MachinePurifier 的 private
        /// RemoveProportional，141、220 行；Rev16 以前是 RemoveLargestFirst，先去掉量最多的），去掉多少的分法變了，
        /// 去掉 0 的條件（沒有水、到純度上限、能去掉的雜質是 0）兩版一樣，所以這裡不用改，Rev13 也照用。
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
        /// </summary>
        static Reason Evaporator(MachineFacts f)
        {
            if (!f.HasContainer) return Reason.NoContainer;
            if (f.ContainerTotal <= 0) return Reason.NoWater;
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
