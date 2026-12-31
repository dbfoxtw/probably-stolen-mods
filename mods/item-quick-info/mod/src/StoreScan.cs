using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 一份全店資料：PlayerStore.FindAllItem 的清單、今晚會跑的機器（清單的 HashSet）、今晚的充電表（PowerReader.Build）、
    /// 全店每台機器的狀態圖示（給看不到的機器用：箱子、全店核對），和每個箱子裡的機器的狀態（BoxOf：箱子上的圖示）。
    /// 由 Build 一次建好（不再各自用到才建）；平常只有 StoreSnapshot 存的那一份（快照），ReadContext 第一次要用到時向它拿。
    /// 決定 410 起：照設定畫不出箱子的圖示時（IconSettings.DrawsBoxes 不成立）不建後兩個部分（HasBoxes 是 false）；
    /// 後兩個部分（全店機器的狀態、箱子）可以另外重算（RefreshBoxes：箱子上的圖示每 2 秒更新，沿用這一份的清單、會跑的、充電表）。
    /// 除錯模式（Perf.On）時每個部分各自計時（依序建、不重疊），配置量讀得到時也記；Perf.On 是 false 時不取時間戳。
    /// 放開鍵時的全店核對（Check）也在這裡：重新算一份、和快照比。
    /// GameItem、HashSet、Dictionary 是一般的 C# 物件，可以用 ?. 與 ??=。
    /// </summary>
    sealed class StoreScan
    {
        List<GameItem> _all;
        HashSet<GameItem> _runs;
        Dictionary<GameItem, TonightCharge> _charges;
        // 後兩個部分（HasBoxes 是 false 時是 null）
        Dictionary<GameItem, ItemStatus> _status;
        // 循環水養殖系統裡動物的部分（MachineInfo.AnimalStatus，原始的）：只存不是空的；建箱子表時算進那台所在箱子的動物台數
        Dictionary<GameItem, ItemStatus> _rasAnimals;
        // 循環水養殖系統插槽裡的自動屠宰機的 ✓（MachineInfo.ButcherStatus，原始的）：只存不是空的；建箱子表時算進那台所在箱子的機器那一邊
        Dictionary<GameItem, ItemStatus> _rasButchers;
        Dictionary<GameItem, BoxSummary> _boxes;
        // 種子的最佳範圍與每輪用水量（SeedOf）：第一次問到才建，跟著這一份丟掉
        Dictionary<GameItem, SeedStats> _seeds;

        /// <summary>這一份為什麼建（StoreSnapshot.Get 填；全店核對重新算的那份不看）。</summary>
        public ScanReason Reason;
        /// <summary>五個部分各自花的時間（時間戳的差；Perf.On 時才記，不然是 0）。沒建後兩個部分時那兩個是 0。</summary>
        public long ListTicks, RunsTicks, ChargesTicks, StatusTicks, BoxTicks;
        /// <summary>建這一份配置了多少位元組（Perf.On 而且 GC.GetAllocatedBytesForCurrentThread 讀得到時才記，Perf.AllocWorks）。</summary>
        public long AllocBytes;
        /// <summary>建好的時間（Time.unscaledTime）：快照超過 SnapshotRule.MaxAge 秒就重建，所以玩家的版本也記。</summary>
        public float BuiltAt;
        /// <summary>
        /// 開始建的時候的計數（ItemMoves.Count；加 StoreChanges 的擁有權、反應爐，加魚死亡）：之後計數不一樣就是有那種變化。
        /// </summary>
        public int Moves, Owned, Reactor, Fish;
        /// <summary>
        /// 開始建的時候電力服務的解鎖與勾選（PowerKnown 是讀不讀得到）：用快照的時候和現在的比，不一樣就重建（SnapshotRule.PowerChanged）。
        /// </summary>
        public bool PowerKnown, PowerUnlocked, PowerUsing;
        /// <summary>
        /// 有沒有後兩個部分（全店機器的狀態、箱子；照設定畫不出箱子的圖示時不建），和那兩個部分建好（或上次 RefreshBoxes）的時間。
        /// </summary>
        public bool HasBoxes;
        public float BoxesAt;
        /// <summary>最近一次 RefreshBoxes 兩個部分各自花的時間與配置（Perf.On 時才記）：Perf 從這裡拿箱子更新的時間。</summary>
        public long UpStatusTicks, UpBoxTicks, UpAllocBytes;

        /// <summary>五個部分加起來。</summary>
        public long TotalTicks => ListTicks + RunsTicks + ChargesTicks + StatusTicks + BoxTicks;

        /// <summary>
        /// 建一份全店資料：清單 → 會跑的 → 充電表 → 全店每台機器的狀態 → 箱子，依序一次建完（狀態圖示要問前兩個部分、箱子要用機器的狀態，所以排在後面）。
        /// boxes 是 false（照設定畫不出箱子的圖示）時後兩個部分不建；全店核對重新算的那份一律建。
        /// 每個部分讀壞了都當作空的、LogOnce，不會丟出去。Perf.On 時每個部分各自計時。
        /// 清單：店裡各區的視窗往下找、有 IS_OWNED_TAG 的（EndNight 就是對這份清單呼叫每晚處理）。不在店鋪畫面（沒有 EmporiumEntry）時是空的。
        /// 開始建的時候記下計數與電力服務：建的期間要是又有變化，下一次照樣會重建。
        /// 後兩個部分在 BuildBoxParts（RefreshBoxes 也叫它）。
        /// </summary>
        internal static StoreScan Build(ScanReason reason, bool boxes)
        {
            var s = new StoreScan { Reason = reason, Moves = ItemMoves.Count, Owned = StoreChanges.Owned, Reactor = StoreChanges.Reactor, Fish = StoreChanges.Fish };
            s.PowerKnown = StoreSnapshot.ReadPower(out s.PowerUnlocked, out s.PowerUsing);
            bool perf = Perf.On;
            long a0 = perf ? Perf.Alloc() : 0;
            long t = perf ? Perf.Now() : 0;

            s._all = new List<GameItem>();
            try
            {
                if (PlayerStore.HasInstance && EmporiumEntry.Instance != null) s._all = PlayerStore.Instance.FindAllItem();
            }
            catch (Exception e) { ItemQuickInfoMod.LogOnce("找店裡的物品", e); }
            if (perf) t = Lap(t, ref s.ListTicks);

            s._runs = new HashSet<GameItem>(s._all);
            if (perf) t = Lap(t, ref s.RunsTicks);

            try { s._charges = PowerReader.Build(s._all, () => s.StashInStore); }
            catch (Exception e)
            {
                // 算不出來時當作都不會充（紅字照現在的電量，和原本一樣）
                ItemQuickInfoMod.LogOnce("算今晚的充電", e);
                s._charges = new Dictionary<GameItem, TonightCharge>();
            }
            if (perf) t = Lap(t, ref s.ChargesTicks);

            if (boxes) s.BuildBoxParts(perf, t, ref s.StatusTicks, ref s.BoxTicks);
            s.BuiltAt = Time.unscaledTime;
            s.BoxesAt = s.BuiltAt;
            if (perf) s.AllocBytes = Perf.Alloc() - a0;
            return s;
        }

        /// <summary>
        /// 箱子上的圖示每 2 秒的更新：只重算後兩個部分（全店機器的狀態、箱子），沿用這一份的清單、會跑的、充電表與種子的表
        /// （箱子裡的機器只改 tag 的變化攔不齊，最多晚 SnapshotRule.BoxMaxAge 秒）。照設定沒建過那兩個部分的（HasBoxes 是 false）第一次問到箱子時也走這裡補建。
        /// Perf.On 時兩個部分各自計時、記配置，放在 UpStatusTicks、UpBoxTicks、UpAllocBytes（不動建的時候的時間）。
        /// </summary>
        internal void RefreshBoxes()
        {
            bool perf = Perf.On;
            long a0 = perf ? Perf.Alloc() : 0;
            long t = perf ? Perf.Now() : 0;
            BuildBoxParts(perf, t, ref UpStatusTicks, ref UpBoxTicks);
            BoxesAt = Time.unscaledTime;
            if (perf) UpAllocBytes = Perf.Alloc() - a0;
        }

        /// <summary>
        /// 後兩個部分（Build 與 RefreshBoxes 共用；t 是開始的時間戳，perf 時兩個部分的時間記進 statusTicks、boxTicks）：
        /// 機器狀態：清單裡 ItemReader.IsMachine 的每台用 MachineRules.Read 讀狀態圖示，ctx 和常駐那條路的圖示一樣（全關的 Display、Icons 開著），
        /// Scan 是這一份（不會再去拿快照）。「水培礦物質範圍警告」「忽略沒裝電池的冰箱」照設定給（改這兩個設定時 Settings 丟掉快照；
        /// 被忽略的冰箱讀到的狀態是「無」，下一部分照樣算進箱子的台數）。每台各自接住例外、讀壞的跳過（沒有那台的狀態）。
        /// 箱子：上一部分讀到狀態的每台機器（含狀態是「無」的，才數得到一共幾台）找它裝在哪個物品裡：遊戲的 GetParentItem
        /// （所在的 inventory 往上找到的第一個物品；超科技儲藏區看不到的分頁只是 SetActive 關掉，往上的連結還在，照理照樣找到），
        /// 照格子快取（ctx.ParentOf，同一個機器區裡的機器共用一次，GetParentItem 每次都配置）。那個物品本身不是機器
        /// （ItemReader.IsMachine）、也不是報廢機器（ItemReader.IsRuinedMachine）才記進表：冰箱、販賣機這類本身是機器的容器照舊只畫自己的，
        /// 報廢機器裡的東西哪個箱子都不算。只算直接那一層、不再往上找（別的 mod 的容器套好幾層時，只畫在最裡面那層）；
        /// 例外是動物籠：籠子那一份整份往外算一層（BoxSummary.AddCage）。每台各自接住例外、讀壞的跳過。
        /// </summary>
        void BuildBoxParts(bool perf, long t, ref long statusTicks, ref long boxTicks)
        {
            _status = new Dictionary<GameItem, ItemStatus>();
            _rasAnimals = new Dictionary<GameItem, ItemStatus>();
            _rasButchers = new Dictionary<GameItem, ItemStatus>();
            // 礦物質、忽略沒裝電池的冰箱照設定讀：水耕機範圍外的 ⚠、被忽略的冰箱沒有狀態都照樣反映到箱子上的圖示；
            // 老鼠的生病、朊病毒病當不當 ⚠（1.6.0 第 ③ 段）也照設定，箱子裡老鼠的 ⚠ 和老鼠自己身上的一樣；
            // 「顯示飼料」（第 ④ 段）也照設定：循環水養殖系統今晚有魚吃不到的 ⚠ 和畫它自己時一樣，機器區跟著；
            // 「水分收集器裝滿才打勾」（1.8.0）也照設定：水分收集器的 ✓ 和畫它自己時一樣，箱子上的 ✓ 跟著。
            // 掃描器頁的「要求有水質掃描器」「要求有植物分析儀」也照設定：淨水器、蒸發器的 💤＋✓、水耕機的 ⚠ 和畫它自己時一樣，擁有的掃描器問這一份自己（Scan = this）。
            // 全店核對重新算的那份也走這裡，同一個設定
            var ctx = new ReadContext
            {
                D = Display.AllOff(), Icons = true, Scan = this, MineralWarning = Settings.MineralWarning,
                IgnoreFridgesWithoutBattery = Settings.IgnoreFridgesWithoutBattery, RatDisease = Settings.RatDisease, RatPrion = Settings.RatPrion,
                Feed = Settings.Feed, MoistureFarmFullOnly = Settings.MoistureFarmFullOnly,
                RequireAquaScan = Settings.RequireAquaScan, RequirePlantAnalyser = Settings.RequirePlantAnalyser,
            };
            foreach (var item in _all)
            {
                try
                {
                    if (item == null || !ItemReader.IsMachine(item)) continue;
                    var m = MachineRules.Read(item, ctx);
                    // 機器的狀態只存機器自己的部分；循環水養殖系統裡動物的部分另外存，箱子表算在動物那一邊
                    _status[item] = m != null ? m.Status : default;
                    if (m != null && !m.AnimalStatus.IsEmpty) _rasAnimals[item] = m.AnimalStatus;
                    if (m != null && !m.ButcherStatus.IsEmpty) _rasButchers[item] = m.ButcherStatus;
                }
                catch (Exception e) { ItemQuickInfoMod.LogOnce($"全店機器的狀態 {item?.identifier}", e); }
            }
            if (perf) t = Lap(t, ref statusTicks);

            // 箱子上的圖示不算鎖在箱子裡的（和卡帶的同一條規則）：買下還沒開的戰利品箱，裡面的東西有
            // ITEM_BEHIND_LOCK_TAG（遊戲 LockHelper.SetChildBehindLock 只標第一層，箱子上的圖示也只算第一層）。鎖著的箱子裡有什麼，
            // 玩家最多用遊戲的 X 光掃描器看到黑色的輪廓（名稱一律「Scanned Item」），算進去的話箱子上的 ✓ 💤 ⚠ 等於透露內容與狀態（工程箱的一次性渦輪增壓器會畫 ✓）。
            // 下面三段都在記到箱子前跳過；機器自己的狀態（_status）照算，和遊戲每晚的處理一樣（遊戲不跳過鎖著的），鎖著的那幾台現在只有全店核對用得到。
            // 開鎖時：普通的一次性鑰匙卡會被用掉（key.Destroy() → Expel），經過物品進出的攔截，下一輪就跟上；駭客空白門卡（HackedKeycardHelper.UseOnLock）
            // 只扣次數、改 tag（LockHelper.UnlockContainer 的 DisableChildBehindLock 也只改 tag），不是物品進出：這兩段每 2 秒另外重算（RefreshBoxes，
            // SnapshotRule.BoxMaxAge）時重新看 tag，最多晚 2 秒；快照本身（清單、擁有的掃描器 Scanners）要等超過上限（MaxAge 10 秒）或有別的變化（不另外攔）。
            // 直接裝著它的是報廢機器時（ItemReader.IsRuinedMachine）三段也都不記：報廢機器不算箱子、不畫任何圖示，
            // 裡面的東西（撬開的戰利品，例如一次性渦輪增壓器）也不往外算到裝著報廢機器的箱子（只算直接那一層）
            _boxes = new Dictionary<GameItem, BoxSummary>();
            foreach (var kv in _status)
            {
                var item = kv.Key;
                try
                {
                    if (item.IsTag(BehindLockTag)) continue;
                    var box = ctx.ParentOf(item.parentInventory);
                    if (box == null || ItemReader.IsMachine(box) || ItemReader.IsRuinedMachine(box)) continue;
                    _boxes.TryGetValue(box, out var sum);
                    sum.Add(kv.Value);
                    // 機器區裡的循環水養殖系統（主線定的）：機器的部分照上面算一台機器，動物的部分只記動物那一邊的 ⚠ ✓
                    // （AddRasAnimal：不重複算成一台機器，也不再算成一個動物）
                    if (_rasAnimals.TryGetValue(item, out var animal)) sum.AddRasAnimal(animal);
                    // 插槽裡的自動屠宰機的 ✓：算機器那一邊的 ✓，但不多算一台（AddRasButcher）。屠宰機自己在下面「其他物品」那段
                    // 找到的箱子是這台養殖系統（本身是機器，不記），不會重複
                    if (_rasButchers.TryGetValue(item, out var butcher)) sum.AddRasButcher(butcher);
                    _boxes[box] = sum;
                }
                catch (Exception e) { ItemQuickInfoMod.LogOnce($"全店箱子裡的機器 {item?.identifier}", e); }
            }
            // 今晚會爆炸的自己的反應爐也記到裝它的箱子（2026-11-22 定：機器區、擴建機器區、超科技儲藏區都收機器，反應爐塞得進去）。
            // 原始的台數照記，「顯示反應爐」由 IconSettings.BoxStatus 套（換設定不用重建）；只算直接那一層，和機器一樣（箱子也照格子快取找）
            foreach (var item in _all)
            {
                try
                {
                    if (item == null || !ReactorHelper.IsReactor(item) || item.IsTag(BehindLockTag) || !GeneralHelper.IsItemOwned(item)
                        || !ReactorHelper.WillExplodeNextNight(item)) continue;
                    var box = ctx.ParentOf(item.parentInventory);
                    if (box == null || ItemReader.IsMachine(box) || ItemReader.IsRuinedMachine(box)) continue;
                    _boxes.TryGetValue(box, out var sum);
                    sum.AddReactor();
                    _boxes[box] = sum;
                }
                catch (Exception e) { ItemQuickInfoMod.LogOnce($"全店箱子裡的反應爐 {item?.identifier}", e); }
            }
            // 非機器的物品的狀態（1.6.0 的非機器路線，MachineLogic.OtherStatus）：一次性渦輪增壓器的 ✓ 也算到裝它的箱子（機器那一邊 AddOther），
            // 魚、老鼠、動物籠、捕鼠夾算動物那一邊（AddAnimal：跟著「在箱子上顯示動物圖示」，MachineLogic.IsAnimal）。
            // 判斷和畫那個物品自己時同一個（ItemReader.Facts）。魚（第 ② 段，主線定）只算今晚會死的：放在缸外的活成魚、魚苗
            // 只加 ⚠（FishReader.BoxStatus → FishRules.BoxStatus）；缸外懷卵的鱘魚的 ✓、缸外的魚卵（缸外不會死，HP 低畫的 ⚠ 也是）不算，
            // 飼料分配器裡等著混合的魚分配器不算。缸裡的魚直接跳過（它們合併到養殖系統，在上面機器那一部分的 MachineRules.Read）。
            // 只算直接那一層、本身是機器的箱子不記，和機器一樣；魚的箱子照格子快取找（ctx.ParentOf，判斷分配器時已經找過那一格）。
            // 1.6.0 第 ③ 段：老鼠的 ⚠ 全部算到直接裝它的箱子（動物籠、背包、一般箱子、捕鼠夾都算），動物籠自己的耐久低 ⚠、
            // 捕鼠夾抓到老鼠的 ✓也一樣 AddOther。一籠好幾十隻，箱子也照格子快取找（ParentOf）。
            // 自動屠宰機、化學製劑成型機算機器那一邊（AddOther）：直接放在機器區、背包這類箱子裡的記到那個箱子；
            // 裝在動物籠插槽裡的屠宰機，往上找到的第一個物品就是那個籠子（遊戲 MachineAutoButcher.GetHost 也這樣找），所以記到籠子上
            // （籠子上的 ✓ 跟「在箱子上顯示機器圖示」）；裝在循環水養殖系統插槽裡的找到的是養殖系統（本身是機器，不記），在上面機器那一部分另外算。
            // 飼料分配器裡等著混合的老鼠分配器不算：RatRules.Icons 對牠回空的，下面 st.IsEmpty 就跳過。
            // 只比 identifier，大部分的物品到這裡就跳過
            List<(GameItem, GameItem, ItemStatus)> cages = null;
            foreach (var item in _all)
            {
                try
                {
                    if (item == null) continue;
                    var kind = ItemReader.OtherKindOf(item);
                    if (kind == OtherKind.None || item.IsTag(BehindLockTag)) continue;
                    bool fish = kind == OtherKind.Fish;
                    if (fish && FishReader.InTank(item)) continue;
                    var st = fish ? FishReader.BoxStatus(item, ctx) : MachineLogic.OtherStatus(kind, ItemReader.Facts(item, kind, ctx));
                    // 動物籠自己沒有圖示也先往下找箱子：在箱子裡的，籠子裡的東西也要往外算（下面）
                    if (st.IsEmpty && kind != OtherKind.Cage) continue;
                    var box = ctx.ParentOf(item.parentInventory);
                    if (box == null || ItemReader.IsMachine(box) || ItemReader.IsRuinedMachine(box)) continue;
                    // 動物籠放在機器區、擴建機器區、超科技儲藏區裡（ShipSystemDirectory 只擋背包與儲藏類，收得下籠子）：籠子上畫得出來的圖示都往外算到那個箱子，
                    // 和機器區裡的養殖系統一樣：籠子自己的耐久低、飼料的 ⚠，和裡面的老鼠、魚、插槽裡的屠宰機（清單走完才算齊，先記下來、下面 AddCage 一起算）。
                    // 只有動物籠這樣：其他箱子照舊只算直接那一層。飼料的 ⚠ 要模擬那群老鼠今晚吃什麼，大部分的籠子直接放在店裡，所以在箱子裡的才算
                    if (kind == OtherKind.Cage)
                    {
                        if (st.Icon != StatusIcon.Warning && FeedReader.BoxedCageWarns(item, ctx)) st = new ItemStatus(StatusIcon.Warning, st.Done);
                        (cages ??= new List<(GameItem, GameItem, ItemStatus)>()).Add((item, box, st));
                        continue;
                    }
                    _boxes.TryGetValue(box, out var sum);
                    if (MachineLogic.IsAnimal(kind)) sum.AddAnimal(st);
                    // 一次性渦輪增壓器的就緒另外記（「高級與超科技」時畫的時候扣掉，換設定不用重建快照）
                    else sum.AddOther(st, kind == OtherKind.DisposableTurbo);
                    _boxes[box] = sum;
                }
                catch (Exception e) { ItemQuickInfoMod.LogOnce($"全店箱子裡的其他物品 {item?.identifier}", e); }
            }
            // 箱子裡的動物籠：上面整份清單走完，每個籠子裡的東西才算齊
            if (cages != null)
                foreach (var (cage, box, own) in cages)
                {
                    _boxes.TryGetValue(cage, out var inner);
                    _boxes.TryGetValue(box, out var sum);
                    if (sum.AddCage(own, inner)) _boxes[box] = sum;
                }
            if (perf) Lap(t, ref boxTicks);
            HasBoxes = true;
        }

        /// <summary>從 t 到現在的時間戳記進 ticks，回傳現在（下一個部分從這裡算）。</summary>
        static long Lap(long t, ref long ticks)
        {
            long now = Perf.Now();
            ticks = now - t;
            return now;
        }

        /// <summary>遊戲每晚會跑這台機器：在 FindAllItem 裡（讀不到時都當作不會跑：只顯示電）。</summary>
        internal bool RunsTonight(GameItem machine) => machine != null && _runs.Contains(machine);

        /// <summary>這顆電池今晚會充進多少（充電表裡沒有的是 0）。</summary>
        internal TonightCharge ChargeOf(GameItem battery) =>
            battery != null && _charges.TryGetValue(battery, out var c) ? c : default;

        /// <summary>這台機器建這一份（或上次 RefreshBoxes）時讀到的狀態圖示；不是機器、不在清單裡、讀壞了、沒建那一部分的回 false。</summary>
        internal bool StatusOf(GameItem machine, out ItemStatus status)
        {
            status = default;
            return machine != null && _status != null && _status.TryGetValue(machine, out status);
        }

        /// <summary>這個箱子裡的機器的狀態（台數）；表裡沒有的（沒裝機器、本身是機器、不在全店清單裡的機器）、沒建那一部分的回 false。</summary>
        internal bool BoxOf(GameItem box, out BoxSummary summary)
        {
            summary = default;
            return box != null && _boxes != null && _boxes.TryGetValue(box, out summary);
        }

        /// <summary>
        /// 水耕機裡這顆種子的最佳範圍（HydroponicHelper.GetNutrimentRange，礦物質那行）與每輪用水量（GetWaterUsePerCycle，今晚水夠不夠）。
        /// 兩個都走 PlantGeneticsHelper.GetStatMultiplier → GetTraits：每次建一個清單、每種特性組一次字串，一顆種子約 25 個小物件，
        /// 而完整資訊、常駐的圖示、快照重建每 0.25 秒對每台有種子的水耕機各叫一次，所以存在這一份裡：同一顆種子第一次問到才叫遊戲的方法，
        /// 之後查表、不配置。跟著這一份的壽命：快照重建（物品進出、遊戲事件含睡覺、超過上限；箱子每 2 秒的更新不丟）、換場景、mod 停用、改「水培礦物質範圍警告」或「忽略沒裝電池的冰箱」時一起丟。
        /// 種子的特性只在搬動（DNA 編輯器，會有物品進出）或過夜（睡覺的事件）時才變，所以用不到過期的值。
        /// 全店核對重新算的那份有自己的表，不碰快照的：快照的表過期時核對看得出來。
        /// </summary>
        internal SeedStats SeedOf(GameItem seed)
        {
            _seeds ??= new Dictionary<GameItem, SeedStats>();
            if (_seeds.TryGetValue(seed, out var stats)) return stats;
            stats = new SeedStats(HydroponicHelper.GetNutrimentRange(seed), HydroponicHelper.GetWaterUsePerCycle(seed));
            _seeds[seed] = stats;
            return stats;
        }

        // 店裡有沒有自己的電流轉換器（HasOwnConverter）：第一次問到才掃，跟著這一份丟掉
        bool? _ownConverter;

        /// <summary>
        /// 店裡有沒有自己的電流轉換器（電流轉換器的服務還沒介紹過時，打烊時遊戲靠這個自動解鎖並勾選）：照遊戲
        /// CurrentConverterHelper.UpdateServiceCost 的掃法，全店清單（FindAllItem）裡是轉換器、沒有 ITEM_BEHIND_LOCK_TAG、是自己的。
        /// 只有服務還沒介紹過才問（ReadContext.ConverterServiceTonight），所以第一次問到才掃、存起來。買進轉換器後快照照舊會重建、重新掃
        /// （搬進店裡是物品進出；只改擁有權的買法經過擁有權的攔截）。
        /// </summary>
        internal bool HasOwnConverter
        {
            get
            {
                if (_ownConverter.HasValue) return _ownConverter.Value;
                bool found = false;
                foreach (var item in _all)
                    if (item != null && CurrentConverterHelper.IsCurrentConverter(item) && !item.IsTag(BehindLockTag) && GeneralHelper.IsItemOwned(item))
                    {
                        found = true;
                        break;
                    }
                _ownConverter = found;
                return found;
            }
        }

        // 全店清單裡有沒有垃圾場藏匿處（StashInStore）：第一次問到才掃，跟著這一份丟掉
        bool? _stashInStore;

        /// <summary>
        /// 全店清單（_all，FindAllItem）裡有沒有垃圾場藏匿處（HiddenStashHelper.IsStash：看 HIDDEN_STASH_TAG，不配置）。決定 677 的四種
        /// （電流轉換器、幻影投影機、能量陣列、充能器）只有這個是 true 時才叫 HiddenStashHelper.IsInStash：它走 FindParentWithIdentifier，
        /// 每往上一層讀 parents 都 new 一個清單（一次約 20～30 個），平常人在店裡、店裡沒有藏匿處時答案一定是 false。
        /// 人在垃圾場時藏匿處擺在地上（afterhourWindow，全店清單有）；放在店裡任何一區（例如用開發工具放在檯面上）也在清單裡；
        /// 停放時（stashHolderElement）不在清單，那時停放的物品也不在清單與畫面上，mod 不讀它們。停放、擺回地上都經過物品進出的攔截，
        /// 快照跟著重建，這個值不會過時。第一次問到才掃一遍清單、存起來（PowerReader.Build 建充電表時、ReadContext.StashInStore）。
        /// 只看自己的（全店清單只有自己的）：別人的藏匿處裡放著自己的機器這種情況不管（照理碰不到）。
        /// </summary>
        internal bool StashInStore
        {
            get
            {
                if (_stashInStore.HasValue) return _stashInStore.Value;
                bool found = false;
                foreach (var item in _all)
                    if (item != null && HiddenStashHelper.IsStash(item))
                    {
                        found = true;
                        break;
                    }
                _stashInStore = found;
                return found;
            }
        }

        // 垃圾場藏匿處停放的物品（ParkedItems）：第一次問到才拿，跟著這一份丟掉
        List<GameItem> _parked;

        /// <summary>
        /// 垃圾場藏匿處停放在店裡看不到的地方的物品（藏匿處本身與裡面的東西，遊戲 HiddenStashHelper.GetParkedItems：EmporiumEntry.stashHolderElement
        /// 往下找全部的物品，每次 new 一個清單、走整個停放區）。卡帶的「已有」（HasCassette）、掃描器的「擁有」（Scanners）照遊戲每晚處理與 101-Rev6 的
        /// IsPlayerOwnThisItem 多算這一份（晶片的「已有」HasChip 也用它，1.11.0 第二段）；擁有權、鎖著的箱子這些各自照舊判斷。
        /// 離開垃圾場時遊戲把藏匿處停放到這裡（HiddenStashHelper.Park），到垃圾場再擺回地上（afterhourInventory，那時全店清單 FindAllItem 本來就包含，
        /// 停放區是空的），兩邊不會同時有。藏匿處本身不會被清掉。
        /// 停放、擺回地上都是 GameGridInventory 的 Expel／UncheckedAccept（Park、PlaceOnGround），經過物品進出的攔截（GridAcceptPatch、GridExpelPatch），
        /// 快照下一輪就重建、這一份跟著丟掉；停放時玩家拿不到藏匿處，裡面的東西只有每晚處理會動（之後有睡覺的遊戲事件，快照照樣重建），
        /// 其他漏掉的變化照快照的上限（SnapshotRule.MaxAge 10 秒）跟上，不另外攔。
        /// 第一次問到才拿、存起來（不每 0.25 秒走停放區）。沒有 EmporiumEntry、停放區還沒建時是空的（遊戲 GetParkedItems 自己回空清單）；
        /// 出錯時當作沒有（照舊只算全店清單）、LogOnce。HiddenStashHelper.GetParkedItems 101-Rev5 就有。
        /// </summary>
        internal List<GameItem> ParkedItems
        {
            get
            {
                if (_parked != null) return _parked;
                try { _parked = EmporiumEntry.Instance != null ? HiddenStashHelper.GetParkedItems() : null; }
                catch (Exception e) { ItemQuickInfoMod.LogOnce("找垃圾場藏匿處停放的物品", e); }
                _parked ??= new List<GameItem>();
                return _parked;
            }
        }

        // 店裡擁有哪幾種掃描器（Scanners）：第一次問到才掃，跟著這一份丟掉
        ScannerSet? _scanners;

        /// <summary>
        /// 店裡擁有哪幾種掃描器（掃描器頁的四格「要求有＜工具＞」看它）：照 HasOwnConverter 的掃法，全店清單（FindAllItem，只有自己的）裡
        /// identifier 是四種之一（ScannerRules.KindOf，只比字串）、沒有 ITEM_BEHIND_LOCK_TAG（服務類戰利品箱有機會裝著水質掃描器：基礎 15%、乘上箱子的幸運倍率，PreBuiltItemHelper.LuckRoll；買下還沒打開的不算，
        /// 不然買下那一刻純度就冒出來、等於透露箱子內容）、是自己的。放在箱子裡也算。垃圾場藏匿處停放的（ParkedItems）也算，
        /// 同樣的條件（照 101-Rev6 的 IsPlayerOwnThisItem）；人在垃圾場時藏匿處擺在地上，全店清單本來就有。
        /// 只有勾選開著、真的遇到要判斷的東西時才問（ReadContext.ScannersIf），所以第一次問到才掃、一次掃完四種存起來（四種都找到就停）。
        /// 買到、賣掉、搬進搬出掃描器時快照照舊會重建、重新掃（物品進出；只改擁有權的買法經過擁有權的攔截）。打開鎖著的箱子：普通的一次性鑰匙卡
        /// 會被用掉（物品進出，下一輪就跟上）；駭客空白門卡（HackedKeycardHelper.UseOnLock）只扣次數、改 tag，不是物品進出，箱子裡的掃描器要等快照超過上限
        /// （SnapshotRule.MaxAge 10 秒）或有別的變化才算進去（不另外攔）。
        /// 不在店鋪畫面時清單是空的，當作都沒有（遊戲的場景裡一直有 EmporiumEntry，外出時也在）。
        /// </summary>
        internal ScannerSet Scanners
        {
            get
            {
                if (_scanners.HasValue) return _scanners.Value;
                var found = AddScanners(_all, ScannerSet.None);
                // 藏匿處停放的：全店清單裡四種都找到了就不用拿
                if (found != ScannerSet.All) found = AddScanners(ParkedItems, found);
                _scanners = found;
                return found;
            }
        }

        /// <summary>
        /// items 裡擁有的掃描器加進 found（Scanners 的掃法：先比 identifier、跳過已經有的、鎖著的與不是自己的，四種都找到就停）。
        /// 全店清單與藏匿處停放的那份各叫一次。
        /// </summary>
        static ScannerSet AddScanners(List<GameItem> items, ScannerSet found)
        {
            foreach (var item in items)
            {
                if (item == null) continue;
                var kind = ScannerRules.KindOf(item.identifier);
                if (kind == ScannerSet.None || (found & kind) != 0 || item.IsTag(BehindLockTag) || !GeneralHelper.IsItemOwned(item)) continue;
                found |= kind;
                if (found == ScannerSet.All) break;
            }
            return found;
        }

        /// <summary>鎖在箱子裡的物品（遊戲 UpdateServiceCost 跳過的那種；箱子上的圖示也跳過）。</summary>
        const string BehindLockTag = "ITEM_BEHIND_LOCK_TAG";

        // 自己的贓物今晚被再包裝機降多少熱度（HeatDropOf）：第一次問到才建，跟著這一份丟掉
        Dictionary<GameItem, int> _heatDrops;

        /// <summary>
        /// 這件自己的贓物今晚貼著的再包裝機會降多少熱度（好幾台加起來、還沒夾在熱度以下；Rules.HeatDropShown 夾）；沒有是 0。
        /// 表在這一份裡第一次問到才建（BuildHeatDrops），之後查表：資訊框每 0.25 秒重算，畫面上每件贓物都問一次，不能每次各自走格子
        /// （格子的 childItems 每次複製一份）。建法是只走全店的再包裝機（通常沒幾台），每台只走自己那一格一次（MachineRules.AddHeatDrops）。
        /// 跟著這一份的壽命（同 HasCassette、SeedOf）：搬動物品（贓物、再包裝機、電池進出都經過物品進出的攔截）、買下東西（擁有權）、睡覺（遊戲事件）、
        /// 超過上限（SnapshotRule.MaxAge）時快照重建、表跟著丟掉重算；箱子每 2 秒的更新不丟（只改 tag 的變化：升級的次數、電池的電量，最多晚上限那幾秒）。
        /// 建表時出錯當作都沒有（不寫綠字）、LogOnce。ctx 是第一次問的那一輪的（它的 Scan 就是這一份：ReadContext.HeatDropOf 經過 Snapshot 才問到這裡），
        /// 建表只用它問今晚會不會跑、充電表、電流轉換器的服務，都是這一份或這一輪共用的結果，換一輪問也一樣；不另外建 ReadContext
        /// （建 ReadContext 的地方只有三個、都照設定給，離線測試釘著）。
        /// </summary>
        internal int HeatDropOf(GameItem item, ReadContext ctx)
        {
            if (_heatDrops == null) BuildHeatDrops(ctx);
            return item != null && _heatDrops.TryGetValue(item, out int drop) ? drop : 0;
        }

        /// <summary>
        /// 建 HeatDropOf 的表：全店清單裡的再包裝機（identifier，和 MachineLogic.KindOf 同一個認法；只比字串，大部分的物品到這裡就跳過）
        /// 每台交給 MachineRules.AddHeatDrops。今晚會不會跑、充電表都問這一份（ctx.Scan 就是自己，不會再去拿快照）。
        /// 每台各自接住例外、讀壞的跳過。
        /// </summary>
        void BuildHeatDrops(ReadContext ctx)
        {
            var drops = new Dictionary<GameItem, int>();
            foreach (var item in _all)
            {
                try
                {
                    if (item == null || item.identifier != MachineLogic.RepackagerId) continue;
                    MachineRules.AddHeatDrops(item, ctx, drops);
                }
                catch (Exception e) { ItemQuickInfoMod.LogOnce("再包裝機今晚降的熱度", e); }
            }
            _heatDrops = drops;
        }

        // 店裡自己的卡帶（HasCassette）：第一次問到才數，跟著這一份丟掉
        CassetteCollection _cassettes;

        /// <summary>
        /// 店裡有沒有同一首算「已有」（1.8.0 第 ② 段，只問客人賣的卡帶）：全店自己的卡帶（這一份的清單＋卡帶播放器的兩格＋垃圾場藏匿處停放的（ParkedItems），CassetteReader.Collect）
        /// 第一次問到才數、存起來（不每 0.25 秒走全店），跟著這一份的壽命：快照重建（物品進出：播放器的兩格也是儲存區、有攔；擁有權：買下客人的卡帶，
        /// 遊戲事件；超過上限）、換場景、mod 停用時一起丟。箱子每 2 秒的更新不丟（只改 tag 的變化動不到卡帶）。
        /// 存的是每首、每種狀態的卷數（原始的），三選一在這裡才套：換「顯示音樂卡帶的「已有」」不用重建快照。數的時候出錯當作店裡沒有卡帶、LogOnce。
        /// </summary>
        internal bool HasCassette(int track, CassetteCondition condition, CassetteHaveMode mode)
        {
            if (_cassettes == null)
            {
                try { _cassettes = CassetteReader.Collect(_all, ParkedItems); }
                catch (Exception e)
                {
                    ItemQuickInfoMod.LogOnce("數店裡的音樂卡帶", e);
                    _cassettes = new CassetteCollection();
                }
            }
            return _cassettes.Has(track, condition, mode);
        }

        // 店裡自己的晶片（HasChip）：第一次問到才收集，跟著這一份丟掉
        ChipSet _chips;

        /// <summary>
        /// 店裡有沒有同一種晶片算「已有」（1.11.0 第二段，只問不是自己的晶片）：全店自己的晶片（這一份的清單，3D 印表機的晶片格在裡面；
        /// 加上垃圾場藏匿處停放的 ParkedItems；FirearmReader.CollectChips）與自己的可編程晶片記住的配方。同一種＝identifier 一樣。
        /// 第一次問到才收集、存起來，跟著這一份的壽命（同 HasCassette：插拔晶片、買下晶片是物品進出或擁有權，快照重建）。可編程晶片掃描新的配方、選配方只改 tag、
        /// 不是物品進出，要等快照超過上限（SnapshotRule.MaxAge 10 秒）或有別的變化才跟上（不另外攔）。
        /// 存的是原始的（實體與記住的配方分開），三選一在這裡才套：換設定不用重建快照。收集時出錯當作店裡沒有晶片、LogOnce。
        /// </summary>
        internal bool HasChip(string identifier, ChipHaveMode mode)
        {
            if (_chips == null)
            {
                try { _chips = FirearmReader.CollectChips(_all, ParkedItems); }
                catch (Exception e)
                {
                    ItemQuickInfoMod.LogOnce("收集店裡的印表機晶片", e);
                    _chips = new ChipSet();
                }
            }
            return _chips.Has(identifier, mode);
        }

        // 全店核對（除錯模式，Check）用的，第一次核對時才建、重複用，用完清掉（不留著遊戲物件的參照）：玩家的版本不配置
        static StoreCheckData _check;
        static HashSet<GameItem> _setOld, _setNew;
        static List<GameItem> _onlyOld, _onlyNew, _changed;
        static Func<TonightCharge, TonightCharge, bool> _sameCharge;
        static Func<BoxSummary, BoxSummary, bool> _sameBox;

        /// <summary>
        /// 全店核對（只在除錯模式，Perf.StopShowing 在放開鍵的那一幀、找節點核對之後叫）。回傳一行 log。
        /// 1. 重新算一份（Build：清單、會跑的、充電表、全店每台機器的狀態、箱子，各自計時）。這一份不碰快照，用完就丟。
        ///    這個時間就是快照重建一次大概要多久。
        /// 2. 還沒有快照（換場景以後畫面上一直沒有機器、電池，沒有一輪用到全店）：不比，只寫重新算一次的時間；
        ///    在任何畫面放開鍵都量得到全店重建一次的成本。
        /// 3. 和快照比：清單兩邊各自多的；充電表只在一邊的電池、兩邊都有但早充或全部不同的；
        ///    機器狀態：新清單裡的每台機器，新算的和快照存的比，快照裡沒有那台的狀態也算不同。比的是機器自己的部分：
        ///    循環水養殖系統裡動物的部分在下面箱子的動物台數裡比（放在店裡各區、不在箱子裡的那台本來就沒有看不到的地方用它）。
        ///    比的是「快照過期時，看不到的機器的狀態會不會判錯」。快照建好之後計數又變過、事件來過、電力服務變了（還沒輪到重建）也寫出來，
        ///    分得出是「還沒輪到重建」還是「漏了」。快照存的機器狀態是箱子那兩段建好（或上次每 2 秒更新）時的，那個時間也寫出來。
        ///    箱子：照充電表的寫法，只在一邊的箱子、兩邊都有但台數（⚠、💤、✓、一共幾台）不同的箱子。
        ///    快照照設定沒建機器狀態與箱子時這兩類不比（重新算的那份照樣建、照樣計時）。
        /// 放在放開的那一幀（和找節點核對同一個理由）：那一幀和下一幀不算進每幀的統計，「按住」的 GC 已經取過，下一段的基準在這之後才取。
        /// </summary>
        internal static string Check()
        {
            _check ??= new StoreCheckData();
            _setOld ??= new HashSet<GameItem>();
            _setNew ??= new HashSet<GameItem>();
            _onlyOld ??= new List<GameItem>();
            _onlyNew ??= new List<GameItem>();
            _changed ??= new List<GameItem>();
            _sameCharge ??= SameCharge;
            _sameBox ??= SameBox;
            var d = _check;
            d.Clear();
            try
            {
                // 1. 重新算一份（Build 自己在 Perf.On 時計時；核對只在量測時跑，Perf.On 一定是 true）。一律建箱子那兩段：看得到重建一次的完整成本
                var fresh = Build(ScanReason.First, true);
                var all = fresh._all;
                var charges = fresh._charges;
                d.ListCount = all.Count;
                d.ChargeCount = charges.Count;
                d.MachineCount = fresh._status.Count;
                d.BoxCount = fresh._boxes.Count;
                d.ListMs = Ms(fresh.ListTicks);
                d.RunsMs = Ms(fresh.RunsTicks);
                d.ChargesMs = Ms(fresh.ChargesTicks);
                d.StatusMs = Ms(fresh.StatusTicks);
                d.BoxMs = Ms(fresh.BoxTicks);

                // 2. 還沒有快照：只寫重新算一次的時間
                var snap = StoreSnapshot.Current;
                if (snap == null) return StoreCheck.Line(d);
                d.HasSnapshot = true;
                d.SnapshotAge = Time.unscaledTime - snap.BuiltAt;
                d.MovedSince = StoreSnapshot.MovedSince(snap);
                d.EventSince = StoreSnapshot.EventSeen;
                d.OwnedSince = StoreSnapshot.OwnedSince(snap);
                d.ReactorSince = StoreSnapshot.ReactorSince(snap);
                d.FishSince = StoreSnapshot.FishSince(snap);
                d.PowerSince = StoreSnapshot.PowerChanged(snap);
                d.SnapshotNoBoxes = !snap.HasBoxes;
                if (snap.HasBoxes && snap.BoxesAt > snap.BuiltAt) d.BoxAge = Time.unscaledTime - snap.BoxesAt;

                // 3. 和快照比
                var old = snap._all;
                d.OldListCount = old.Count;
                _setOld.UnionWith(old);
                _setNew.UnionWith(all);
                FindCheck.Missing(old, _setNew, _onlyOld);
                FindCheck.Missing(all, _setOld, _onlyNew);
                d.ListOnlyOldCount = _onlyOld.Count;
                d.ListOnlyNewCount = _onlyNew.Count;
                foreach (var x in _onlyOld) StoreCheckData.AddDesc(d.ListOnlyOld, IdOf(x));
                foreach (var x in _onlyNew) StoreCheckData.AddDesc(d.ListOnlyNew, IdOf(x));

                var oldCharges = snap._charges;
                d.OldChargeCount = oldCharges.Count;
                StoreCheck.MapDiff(oldCharges, charges, _sameCharge, _onlyOld, _onlyNew, _changed);
                d.ChargeOnlyOldCount = _onlyOld.Count;
                d.ChargeOnlyNewCount = _onlyNew.Count;
                d.ChargeChangedCount = _changed.Count;
                foreach (var x in _onlyOld) StoreCheckData.AddDesc(d.ChargeOnlyOld, IdOf(x));
                foreach (var x in _onlyNew) StoreCheckData.AddDesc(d.ChargeOnlyNew, IdOf(x));
                for (int i = 0; i < _changed.Count && d.ChargeChanged.Count < FindCheck.ListMax; i++)
                {
                    var x = _changed[i];
                    var a = oldCharges[x];
                    var b = charges[x];
                    d.ChargeChanged.Add(StoreCheck.ChargeText(IdOf(x), a.Early, a.Total, b.Early, b.Total));
                }

                // 快照照設定沒建機器狀態與箱子：那兩類不比（Line 寫「快照沒建機器狀態與箱子」）
                if (!snap.HasBoxes) return StoreCheck.Line(d);

                foreach (var kv in fresh._status)
                {
                    bool had = snap.StatusOf(kv.Key, out var before);
                    if (had && before.Equals(kv.Value)) continue;
                    d.MachineChangedCount++;
                    if (d.MachineChanged.Count < FindCheck.ListMax)
                        d.MachineChanged.Add(had ? StoreCheck.StatusText(IdOf(kv.Key), before, kv.Value) : StoreCheck.MissingStatusText(IdOf(kv.Key), kv.Value));
                }

                var oldBoxes = snap._boxes;
                var boxes = fresh._boxes;
                d.OldBoxCount = oldBoxes.Count;
                StoreCheck.MapDiff(oldBoxes, boxes, _sameBox, _onlyOld, _onlyNew, _changed);
                d.BoxOnlyOldCount = _onlyOld.Count;
                d.BoxOnlyNewCount = _onlyNew.Count;
                d.BoxChangedCount = _changed.Count;
                foreach (var x in _onlyOld) StoreCheckData.AddDesc(d.BoxOnlyOld, IdOf(x));
                foreach (var x in _onlyNew) StoreCheckData.AddDesc(d.BoxOnlyNew, IdOf(x));
                for (int i = 0; i < _changed.Count && d.BoxChanged.Count < FindCheck.ListMax; i++)
                {
                    var x = _changed[i];
                    d.BoxChanged.Add(StoreCheck.BoxText(IdOf(x), oldBoxes[x], boxes[x]));
                }
                return StoreCheck.Line(d);
            }
            finally
            {
                _setOld.Clear();
                _setNew.Clear();
                _onlyOld.Clear();
                _onlyNew.Clear();
                _changed.Clear();
            }
        }

        static bool SameCharge(TonightCharge a, TonightCharge b) => a.Early == b.Early && a.Total == b.Total;

        static bool SameBox(BoxSummary a, BoxSummary b) => a.Equals(b);

        static string IdOf(GameItem item) => item != null ? item.identifier : "null";

        static double Ms(long ticks) => ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
    }

    /// <summary>一顆種子的最佳範圍與每輪用水量（StoreScan.SeedOf 存的）。</summary>
    readonly struct SeedStats
    {
        /// <summary>礦物質的最佳範圍（HydroponicHelper.GetNutrimentRange：中心 ± 這個值，萬分比）。</summary>
        public readonly int NutrimentRange;
        /// <summary>每輪用多少水（HydroponicHelper.GetWaterUsePerCycle，ml）。</summary>
        public readonly int WaterUse;

        public SeedStats(int nutrimentRange, int waterUse)
        {
            NutrimentRange = nutrimentRange;
            WaterUse = waterUse;
        }
    }

    /// <summary>Runner 在要重算的那一幀之前先做了什麼（StoreSnapshot.Prepare）。</summary>
    enum PrepareKind
    {
        /// <summary>不用先做（還沒有快照、快照不用重建、箱子不用更新）。</summary>
        None,
        /// <summary>先重建了整份快照。</summary>
        Rebuilt,
        /// <summary>先更新了箱子那兩段。</summary>
        Boxes,
    }

    /// <summary>
    /// 全店快照：全店資料存成一份（StoreScan），不再每 0.25 秒走全店。只在某一輪真的要用到時（ReadContext 第一次問
    /// RunsTonight／ChargeOf／BoxOf）才檢查要不要重建，照 SnapshotRule.RebuildReason 的順序：還沒有 → 物品進出過（Patches.cs 的 8 個攔截數的
    /// ItemMoves.Count 和建的時候不同）→ 遊戲事件來過（ModHook，Subscribe 訂閱的那幾個）→ 擁有權變過（StoreChanges.Owned）→ 電力服務的解鎖或勾選變了
    /// （建的時候記下、用的時候比）→ 反應爐升級過（StoreChanges.Reactor）→ 活魚死過（StoreChanges.Fish）→ 超過 SnapshotRule.MaxAge（10）秒。
    /// 箱子那兩段另外每 SnapshotRule.BoxMaxAge（2）秒更新一次（RefreshBoxesIfStale，只在那一輪要用箱子時）。
    /// 重建（或箱子更新）照理在要重算的前一幀單獨做（Prepare，Runner 照上一輪有沒有用到全店猜），猜錯時在重算裡當場做（Get）。
    /// 換場景（Runner.Reset）與 mod 停用時丟掉，不留遊戲物件的參照。
    /// 這是正式的功能（不是量測），玩家的版本也跑；靜態欄位照 Perf 的寫法沒有初始值（沒有靜態建構式），第一次用到時才建。
    /// </summary>
    static class StoreSnapshot
    {
        static StoreScan _current;
        static bool _event;

        /// <summary>現在這份快照（還沒有、剛換場景是 null）。全店核對拿它來比，不會觸發重建。</summary>
        internal static StoreScan Current => _current;

        /// <summary>快照建好之後遊戲事件來過（下次 Get 會重建）。</summary>
        internal static bool EventSeen => _event;

        /// <summary>這份建好之後有物品進出過（計數不一樣；int 溢位繞回去也只看相不相等）。</summary>
        internal static bool MovedSince(StoreScan s) => s != null && s.Moves != ItemMoves.Count;

        /// <summary>這份建好之後有在儲存區裡的物品擁有權真的變了（OwnedPatch 的計數）。</summary>
        internal static bool OwnedSince(StoreScan s) => s != null && s.Owned != StoreChanges.Owned;

        /// <summary>這份建好之後反應爐升級樹選了節點、或反應爐升級過（ReactorSpendPatch、ReactorUpgradePatch 的計數）。</summary>
        internal static bool ReactorSince(StoreScan s) => s != null && s.Reactor != StoreChanges.Reactor;

        /// <summary>這份建好之後有在儲存區裡的活魚變成死魚（FishDeadPatch 的計數；白天用刀殺電鰻只改標記、沒有物品進出）。</summary>
        internal static bool FishSince(StoreScan s) => s != null && s.Fish != StoreChanges.Fish;

        /// <summary>電力服務的解鎖或勾選和這份建的時候不一樣（任何一邊讀不到都當作沒變，SnapshotRule.PowerChanged）。</summary>
        internal static bool PowerChanged(StoreScan s)
        {
            if (s == null || !s.PowerKnown) return false;
            bool readNow = ReadPower(out bool unlocked, out bool isUsing);
            return SnapshotRule.PowerChanged(s.PowerKnown, s.PowerUnlocked, s.PowerUsing, readNow, unlocked, isUsing);
        }

        /// <summary>
        /// 電力服務現在的解鎖與勾選（StoreService.GetPowerService，兩版都在 StoreService.cs:95）。讀不到（不在店裡、沒有這個服務、出錯）回 false，
        /// 呼叫端當作沒變、靠 10 秒的上限。只在快照建的時候與要用到全店的那一輪讀（服務清單走一遍、比字串，不配置）。
        /// </summary>
        internal static bool ReadPower(out bool unlocked, out bool isUsing)
        {
            unlocked = isUsing = false;
            try
            {
                if (!PlayerStore.HasInstance) return false;
                var service = StoreService.GetPowerService();
                if (service == null) return false;
                unlocked = service.unlocked;
                isUsing = service.isUsing;
                return true;
            }
            catch (Exception e)
            {
                ItemQuickInfoMod.LogOnce("讀電力服務（全店快照改成靠 10 秒的上限）", e);
                return false;
            }
        }

        /// <summary>現在這份要不要重建、為什麼（SnapshotRule.RebuildReason；null＝不用）。</summary>
        static ScanReason? ReasonFor(StoreScan cur)
        {
            if (cur == null) return ScanReason.First;
            float age = Time.unscaledTime - cur.BuiltAt;
            return SnapshotRule.RebuildReason(true, MovedSince(cur), _event, OwnedSince(cur), PowerChanged(cur), ReactorSince(cur), FishSince(cur), age, SnapshotRule.MaxAge);
        }

        /// <summary>
        /// 這一輪要用的快照：必要時先重建（rebuilt＝這一輪重建了，原因在回傳那份的 Reason）。同一輪的 ReadContext 拿到之後就留著用，
        /// 所以一輪最多重建一次。照設定畫不出箱子的圖示時不建箱子那兩段（DrawsBoxes）。
        /// </summary>
        internal static StoreScan Get(out bool rebuilt)
        {
            var cur = _current;
            var reason = ReasonFor(cur);
            if (reason == null)
            {
                rebuilt = false;
                return cur;
            }
            // 旗標先清、計數在 Build 一開始就記：建的期間要是又有事件、物品進出，下一次照樣會重建
            _event = false;
            _current = StoreScan.Build(reason.Value, DrawsBoxes());
            rebuilt = true;
            return _current;
        }

        /// <summary>
        /// 照現在的設定畫不畫得出箱子的圖示（IconSettings.DrawsBoxes）：畫不出來時快照不建「全店機器的狀態」與「箱子」兩段。
        /// 讀設定出錯時照舊建（和以前一樣）。
        /// </summary>
        static bool DrawsBoxes()
        {
            try { return Settings.ReadIcons().DrawsBoxes; }
            catch (Exception e)
            {
                ItemQuickInfoMod.LogOnce("讀狀態圖示的設定（全店快照照舊建箱子）", e);
                return true;
            }
        }

        /// <summary>箱子那兩段要不要另外更新（沒建、或建好已經 SnapshotRule.BoxMaxAge 秒）。</summary>
        static bool BoxesStale(StoreScan s) => SnapshotRule.BoxesStale(s.HasBoxes, Time.unscaledTime - s.BoxesAt, SnapshotRule.BoxMaxAge);

        /// <summary>
        /// 這一輪要用箱子時（ReadContext.BoxOf 第一次問到）：箱子那兩段太舊（或沒建）就另外重算，回傳有沒有重算。
        /// 這一輪剛重建的快照不會太舊（建的時候記了時間）。
        /// </summary>
        internal static bool RefreshBoxesIfStale(StoreScan s)
        {
            if (s == null || !BoxesStale(s)) return false;
            s.RefreshBoxes();
            return true;
        }

        /// <summary>
        /// 決定 411：要重算的那一幀之前先單獨做重建或箱子更新（Runner 照上一輪有沒有用到全店、箱子猜這一輪也會用到才叫）。
        /// 還沒有快照（讀檔、換場景後第一次、改了會影響快照的設定）時不先做、照舊在重算的同一幀建；要重建就先重建（Get），
        /// 不用重建但 boxes（上一輪用到箱子）而且箱子太舊就先更新箱子。scan 是重建的那份或更新了箱子的那份（Perf 拿它的時間）；沒做是 null。
        /// </summary>
        internal static PrepareKind Prepare(bool boxes, out StoreScan scan)
        {
            scan = null;
            var cur = _current;
            if (cur == null) return PrepareKind.None;
            if (ReasonFor(cur) != null)
            {
                scan = Get(out _);
                return PrepareKind.Rebuilt;
            }
            if (boxes && BoxesStale(cur))
            {
                cur.RefreshBoxes();
                scan = cur;
                return PrepareKind.Boxes;
            }
            return PrepareKind.None;
        }

        /// <summary>換場景、mod 停用：丟掉快照（上一個場景的物品，不留著參照），下一次用到時重建（原因是「第一次」）。</summary>
        internal static void Reset()
        {
            _current = null;
            _event = false;
        }

        /// <summary>
        /// 訂閱會一次改變很多店裡狀態的遊戲事件（都是遊戲處理完之後的 Late，或只有一個的升級事件）：讀檔、開關鐵捲門、睡覺（每晚處理完）、
        /// 起床、出門、回店、每晚的服務（付服務費、停電狀態）、買網路升級（電力劫持、王爾德的加倍）。客人、提示框、戰利品這些不用。
        /// 觸發時只設旗標，下一次 Get 重建（除錯模式另外寫一行是哪個事件，Seen）。每個事件各有自己的處理方法（才分得出是哪個）；
        /// 取消訂閱給的是同一個方法（委派照方法與目標比，拿得掉）。ItemQuickInfoMod.Init 叫；舊版遊戲少了某個事件時 JIT 這個方法就會丟例外（由 Init 接住、log），
        /// 這時快照照樣能用，只是遊戲事件之後要等超過上限才更新。
        /// </summary>
        internal static void Subscribe()
        {
            ModHook.OnGameLoadedLate += OnGameLoaded;
            ModHook.OnShutterOpenedLate += OnShutterOpened;
            ModHook.OnShutterClosedLate += OnShutterClosed;
            ModHook.OnGoingSleepLate += OnGoingSleep;
            ModHook.OnWakingUpLate += OnWakingUp;
            ModHook.OnLeavingStoreLate += OnLeavingStore;
            ModHook.OnReturningStoreLate += OnReturningStore;
            ModHook.OnHandlingNightlyServicesLate += OnNightlyServices;
            ModHook.OnNetworkUpgradeUnlocked += OnUpgradeUnlocked;
        }

        /// <summary>mod 停用（ItemQuickInfoMod.OnDisable）：取消 Subscribe 訂閱的事件。</summary>
        internal static void Unsubscribe()
        {
            ModHook.OnGameLoadedLate -= OnGameLoaded;
            ModHook.OnShutterOpenedLate -= OnShutterOpened;
            ModHook.OnShutterClosedLate -= OnShutterClosed;
            ModHook.OnGoingSleepLate -= OnGoingSleep;
            ModHook.OnWakingUpLate -= OnWakingUp;
            ModHook.OnLeavingStoreLate -= OnLeavingStore;
            ModHook.OnReturningStoreLate -= OnReturningStore;
            ModHook.OnHandlingNightlyServicesLate -= OnNightlyServices;
            ModHook.OnNetworkUpgradeUnlocked -= OnUpgradeUnlocked;
        }

        // 每個事件一個方法：除錯 log 寫得出是哪個（寫的名稱就是訂閱的那個 ModHook 事件）
        static void OnGameLoaded() => Seen("OnGameLoadedLate");
        static void OnShutterOpened() => Seen("OnShutterOpenedLate");
        static void OnShutterClosed() => Seen("OnShutterClosedLate");
        static void OnGoingSleep() => Seen("OnGoingSleepLate");
        static void OnWakingUp() => Seen("OnWakingUpLate");
        static void OnLeavingStore() => Seen("OnLeavingStoreLate");
        static void OnReturningStore() => Seen("OnReturningStoreLate");
        static void OnNightlyServices() => Seen("OnHandlingNightlyServicesLate");
        static void OnUpgradeUnlocked(string id) => Seen("OnNetworkUpgradeUnlocked", id);

        /// <summary>
        /// 遊戲事件來了：設旗標（下一次 Get 重建）。設旗標的行為和以前一樣。除錯模式（ItemQuickInfoMod.Debug，看的是 debug 標記；
        /// 量測版的 install.py --perf 會自動加 --debug，所以量測版也會寫）另外寫一行是哪個事件
        /// （SnapshotRule.EventLine）；快照建好之後已經有物品進出時註明，重建的原因被「物品變動」蓋過時也分得出事件來過。
        /// 玩家的版本只多一個 bool 判斷：事件名稱是字面的字串，不配置。
        /// </summary>
        static void Seen(string name, string upgrade = null)
        {
            _event = true;
            if (ItemQuickInfoMod.Debug) ItemQuickInfoMod.Log.Msg(SnapshotRule.EventLine(name, upgrade, MovedSince(_current)));
        }
    }
}
