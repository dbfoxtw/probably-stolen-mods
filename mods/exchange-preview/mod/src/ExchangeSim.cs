using System;
using System.Collections.Generic;
using System.Linq;

namespace ProbablyStolenExchangePreview
{
    /// <summary>垃圾桶裡的一件東西（模擬用）。Handle 是遊戲的 GameItem（離線測試時是 null）。</summary>
    sealed class SimItem
    {
        public string Id = "";
        public string Name = "";
        /// <summary>危險廢棄物：清潔服務不會清掉它（PlayerStore.ClearTrash 跳過 GeneralHelper.IsHazardousWaste）。</summary>
        public bool Hazardous;
        /// <summary>
        /// 遊戲的 PlayerStore.IsKeptInTrash 為真的（ExchangeReader.KeptInTrash）：清潔服務也不會清掉
        /// （遊戲 2026-10-31 的更新，PlayerStore.ClearTrash 跳過 IsKeptInTrash）。哪些算看遊戲版本：
        /// - Rev15 以前：走私者暗格（改進）（smuggler_bay_mod）本身，與直接放在它裡面的東西。
        /// - Rev16 起：再加上放在暗格裡任何一層的（暗格裡的容器裡的東西），與裡面任何一層裝著暗格的容器。
        /// 交易所照樣可能收走它們（GetRequiredItems 看整個垃圾桶，包含暗格裡面）。
        /// </summary>
        public bool Kept;
        /// <summary>純度（只有夢塵會讀，其他是 0）。</summary>
        public double Purity;
        /// <summary>
        /// 直接裝著它的那件東西（也在這份垃圾桶清單裡的）；直接放在垃圾桶裡的是 null。
        /// 容器（例如走私者暗格、一包營養果種子、背包）被交換收走或被清潔服務清掉時，裡面的東西跟著離開垃圾桶，模擬靠這個找出它們。
        /// </summary>
        public SimItem Parent;
        public object Handle;
        /// <summary>
        /// 拆開一疊鑰匙卡時（ExpandStacks）複本指向原本那件；原本那件與沒拆的是 null。
        /// 遊戲裡一疊是同一件 GameItem：加次 mod 數件數時一疊只算一件（ExchangeSim.CountMatching 用「原本那件或自己」去重）。
        /// </summary>
        public SimItem Origin;
        /// <summary>
        /// 現在上鎖的箱子（遊戲的 LockHelper.IsCurrentlyLocked：自己的、有 LOCKED_CONTAINER_TAG、LOCK_STATUS 是 true）：
        /// 物資箱、證物箱這類，打開過的不算。走私者暗格（改進）防呆看它（ExchangeSim.BayTaken）。
        /// </summary>
        public bool Locked;
        /// <summary>機器（遊戲的 IsGameItemType("MACHINE")）：裝在各欄（電池、模組、原料…）的東西掛在它下面。防呆看它。</summary>
        public bool Machine;
    }

    /// <summary>
    /// 走私者暗格（改進）防呆的一組（ExchangeSim.BayTaken）：暗格裡一個上鎖的箱子或機器，
    /// 與裡面今晚會被交易所收走的東西（照垃圾桶的順序）。
    /// </summary>
    sealed class SimBayGroup
    {
        public SimItem Container;
        public readonly List<SimItem> Items = new List<SimItem>();
    }

    /// <summary>交換的一個條件：Match 包著遊戲的 BarterCondition.IsItemValid；Label 是差一點時顯示的名稱。</summary>
    sealed class SimCondition
    {
        public string Label = "";
        public Func<SimItem, bool> Match;
    }

    /// <summary>一筆交換（ExchangeBarter）。Output 是給玩家看的產出描述。</summary>
    sealed class SimBarter
    {
        public string Id = "";
        public int Priority;
        public int PerNight = 1;
        /// <summary>本週促銷（ExchangeReader.AddPromos 加的，promotionalBarter 裡的）；false 是常駐（activeBarter）。加次 mod 照這個分次數與先後。</summary>
        public bool Promo;
        public string Output = "";
        /// <summary>
        /// 同一筆換 n 次（n ≥ 2）、合併成一行時產出的寫法（PreviewText.OutputTimes）。是 null 的照 Output 後面接 ×n；
        /// 一次就給好幾件或給數值的寫總數，不寫成「×2 ×3」「+25 ×3」：指揮鑰匙卡那筆一次給 2 張（PreviewText.CountOutput，
        /// 換 3 次寫「隨機鑰匙卡 ×6」），拾荒者信物那筆一次的黑市聲望照遊戲的倍率（PreviewText.RepOutput，普通難度一次 +25、換 3 次寫「+75」，
        /// 困難難度一次 +18.75、換 3 次寫「+56.25」，和夜間報告的加總一樣）。
        /// </summary>
        public Func<int, string> OutputFor;
        public List<SimCondition> Conditions = new List<SimCondition>();
    }

    sealed class SimAccepted
    {
        public SimBarter Barter;
        public List<SimItem> Taken;
        /// <summary>收走了卻什麼都不給（夢塵兩瓶純度合計不到 60）。</summary>
        public bool NoOutput;
        /// <summary>夢塵 ×2 的純度合計：每瓶截成整數再加總（其他交換是 0）。</summary>
        public int PuritySum;
        /// <summary>加強版夢塵（促銷，四瓶）的平均純度：不截整數（其他交換是 0）。</summary>
        public double PurityAverage;
        /// <summary>
        /// 多放的：符合這筆的條件、但每晚只成交一次（裝了加次 mod 是次數用完）所以沒被收走、今晚會被清掉的東西。
        /// 是 SimResult.Cleared 的一部分。加次 mod 讓同一筆成交好幾次時，記在那筆的第一個 SimAccepted 上。
        /// </summary>
        public readonly List<SimItem> Surplus = new List<SimItem>();
    }

    sealed class SimPartial
    {
        public SimBarter Barter;
        /// <summary>每個條件有沒有配到東西（和 Barter.Conditions 同順序）。</summary>
        public List<bool> Matched;
        /// <summary>配到的東西（不會被收走；用來把它們排除在「多放的」之外）。</summary>
        public List<SimItem> Taken;
    }

    /// <summary>
    /// 加次 mod 的件數算法擋住的一筆：條件全部配得到、次數也還沒用完，卻因為加次 mod 把一疊鑰匙卡算成一件、
    /// 「件數 ÷ 條件數」不夠一次（或換完件數沒變少被它的防呆停住）而換不到。只有 Stackable Keycards 也裝、垃圾桶裡有疊著的卡時才會出現。
    /// </summary>
    sealed class SimStackBlocked
    {
        public SimBarter Barter;
        /// <summary>
        /// 那時還在垃圾桶裡、符合這筆任一條件的全部（照垃圾桶順序；拆開的一疊照張數）。
        /// 不算多放、也不算差一點，但照樣會被清掉（Kept 的除外，SimResult.Cleared 照舊算）。
        /// </summary>
        public List<SimItem> Items;
    }

    /// <summary>
    /// 地下交易所加次（Nightly Exchange Trades，Workshop 上別人的 mod，manifest ID nightly_exchange_trades）的每晚次數。
    /// 照它 1.3.4 的設定：常駐 RegularTradesPerNight、促銷 TradesPerNight，讀的時候夾在 1～20；讀不到時用它的預設（常駐 1、促銷 3）。
    /// </summary>
    sealed class NightlyTrades
    {
        public const int DefaultRegular = 1, DefaultPromo = 3, Min = 1, Max = 20;
        public int Regular = DefaultRegular;
        public int Promo = DefaultPromo;

        /// <summary>照它讀設定時的範圍夾住。</summary>
        public static int Clamp(int v) => v < Min ? Min : v > Max ? Max : v;

        /// <summary>這筆交換每晚最多換幾次。</summary>
        public int LimitOf(SimBarter b) => Clamp(b.Promo ? Promo : Regular);

        /// <summary>快取鍵與 log 用：「常駐/促銷」。</summary>
        public override string ToString() => $"{Regular}/{Promo}";
    }

    sealed class SimResult
    {
        public readonly List<SimAccepted> Accepted = new List<SimAccepted>();
        public readonly List<SimPartial> Partial = new List<SimPartial>();
        /// <summary>加次 mod 的件數算法擋住的（只有照加次 mod 的規則跑、垃圾桶裡有疊著的卡時才有），每筆一個。</summary>
        public readonly List<SimStackBlocked> StackBlocked = new List<SimStackBlocked>();
        /// <summary>這次照哪個加次 mod 的規則跑的；null＝照原版（提示的「次數用完」、本週促銷的次數看這個）。</summary>
        public NightlyTrades Nightly;
        /// <summary>
        /// 照加次 mod 的規則跑時，今晚真的用完次數的那幾筆（RunNightly 記）。多放的只算給它們：同一筆成交過、次數卻沒用完的
        /// （缺別的條件、收走的容器帶走了剩下的），剩下的東西不是「次數用完」才沒換到，只算在其餘會被清掉的裡面。
        /// </summary>
        public readonly HashSet<SimBarter> Exhausted = new HashSet<SimBarter>();
        /// <summary>
        /// 今晚會沒掉的（照垃圾桶的順序，包含多放的）：
        /// - 沒被收走的，用清潔服務的話會被清掉；危險廢棄物與 Kept 的（走私者暗格（改進）那類）不清，
        ///   但只限每一層上層也都是不清的（例如背包裡的危險廢棄物跟著背包被清掉）。
        /// - 被收走的容器裡面沒被收走的東西，危險廢棄物也一樣，都跟著容器離開垃圾桶。
        /// </summary>
        public readonly List<SimItem> Cleared = new List<SimItem>();

        /// <summary>所有成交的交換多放的東西，依成交順序。</summary>
        public List<SimItem> Surplus() => Accepted.SelectMany(a => a.Surplus).ToList();
    }

    /// <summary>
    /// 照遊戲的 ExchangeManager.HandleExchange 模擬一晚的交換：
    /// - 依 priority 由大到小，一筆一筆來；每筆每晚最多成交一次。
    ///   地下交易所加次 mod 有跑時換成它的順序與次數（Run 的 nightly 參數、RunNightly），下面其他幾點照舊。
    /// - 每個條件依序在垃圾桶裡找第一個還沒被這筆挑走、而且符合條件的東西（ExchangeBarter.GetRequiredItems）。
    /// - 全部條件都配到就成交，那幾件被收走（Accept 立刻銷毀），後面的交換看不到它們。
    /// - ExchangeBarter.Accept 銷毀容器時，裡面的東西跟著離開垃圾桶（容器從格子上拿掉，整個子樹從垃圾桶的圖上斷開；
    ///   Rev8 另外把裡面的東西一一銷毀，結果一樣）：後面的交換看不到、清潔服務也碰不到，今晚就沒了，
    ///   所以危險廢棄物也算會沒掉。
    ///   同一筆交換之內不受影響：GetRequiredItems 在銷毀前一次挑完，可以同時挑到容器和裡面的東西（例如一包營養果種子和包裡的種子）。
    /// - 剩下的都會被清潔服務清掉，除了危險廢棄物與 Kept 的（走私者暗格（改進）那類，見 SimItem.Kept），而且要連上層一起看：
    ///   上層被清掉的話，裡面不清的東西也跟著不見（見 StaysInTrash）。
    /// - 會沒掉的東西裡，符合某筆成交的條件、又不是差一點那筆配到的，是「多放的」；跟著收走的容器不見的，
    ///   只看帶走它的那筆：多放的是「每晚只換一次才沒換到」的東西，別筆再換幾次也拿不到容器裡的（見 Run 最後）。
    /// - 夢塵的兩筆另外算純度（產出看純度，見 ExchangeList 的 DreamDustBarter、ImprovedDreamDustRewards）。
    /// 遊戲用 List.Sort（introsort），但 16 筆以下是插入排序、相同優先序不換順序；交換最多 14 筆，所以用穩定排序就和遊戲一致。
    /// </summary>
    static class ExchangeSim
    {
        /// <summary>夢塵交換：兩瓶純度合計不到這個數就什麼都不給（ExchangeList 的 DreamDustBarter lambda）。</summary>
        public const int DreamDustMinPurity = 60;
        /// <summary>夢塵交換：純度合計到這個數以上，掉落較好。</summary>
        public const int DreamDustBetterPurity = 120;
        public const string DreamDustBarterId = "dream_dust_barter";
        public const string ImprovedDreamDustBarterId = "improved_dream_dust_barter";
        /// <summary>走私者暗格（改進）的 id（ExchangeReader 照抄的舊規則、防呆的 BayTaken 都看它）。</summary>
        public const string SmugglerBayModId = "smuggler_bay_mod";
        /// <summary>
        /// 加強版夢塵：四瓶平均純度的分級門檻（ExchangeList.ImprovedDreamDustRewards，平均 &gt;= 門檻就進那一級；不到 30 也有東西）。
        /// </summary>
        public static readonly int[] ImprovedDreamDustTiers = { 30, 45, 60, 80, 90, 99 };

        /// <summary>加強版夢塵的下一級門檻；已經是最高級（99 以上）回傳 null。判斷用原始的 double，不先截整數。</summary>
        public static int? NextImprovedTier(double average)
        {
            foreach (var t in ImprovedDreamDustTiers)
                if (average < t) return t;
            return null;
        }

        /// <summary>
        /// Stackable Keycards（可叠钥匙卡，Workshop 上別人的 mod，manifest ID keycard_stack）讓它疊在一起的卡：
        /// 5 種鑰匙卡＋空白卡。照它 1.0.6 的 ID 清單抄的（1.0.7 對過沒變），它改了清單要跟著改。
        /// </summary>
        public static readonly HashSet<string> StackableKeycardIds = new HashSet<string>
        {
            "cmd_keycard", "sec_keycard", "med_keycard", "eng_keycard", "ser_keycard", "blank_keycard",
        };

        /// <summary>
        /// 垃圾桶裡的一件東西要拆成幾個 SimItem。
        /// Stackable Keycards 有載入時，它換掉的 GetRequiredItems 讓一疊卡（上面那幾種、unitCount &gt; 1）配給同一筆的好幾個條件，
        /// 一張算一個，Accept 也只切掉用掉的張數；拆成 unitCount 個、排在原本的位置，Run 照順序挑第一個沒用過的，結果就和它一樣。
        /// 它沒載入時（例如玩家沒先拆開就移除它），遊戲照原版一疊只算一件，這裡也是 1；其他東西一律 1（原版不看張數）。
        /// 張數超過 MaxStackCount 時照 MaxStackCount 算。
        /// </summary>
        public static int StackCount(string id, int unitCount, bool keycardStackLoaded) =>
            keycardStackLoaded && unitCount > 1 && id != null && StackableKeycardIds.Contains(id) ? Math.Min(unitCount, MaxStackCount) : 1;

        /// <summary>
        /// 一疊最多拆成幾個（防呆）：Stackable Keycards 自己每疊最多 5 張，正常玩到不了這裡。
        /// 別的 mod 或壞掉的存檔讓 unitCount 變成好幾千時，拆開的件數和 Run 的計算量會跟著暴增，
        /// 滑鼠移到垃圾桶上就卡住；照這個數算，預測會不準，但不會卡。
        /// </summary>
        public const int MaxStackCount = 100;

        /// <summary>
        /// 把一疊拆成好幾個 SimItem（ExchangeReader.ToSims 用，counts[i] 是 StackCount 算出的張數）：回傳新清單，
        /// items[i] 後面緊接 counts[i] - 1 個複本，順序照原清單（Run 照順序挑第一個沒用過的，一疊的張數要連在原本的位置）。
        /// 複本照抄全部欄位，Parent、Handle 也一樣：拆出來的都是同一件 GameItem，遊戲的條件比對、追蹤的編號照樣對得上；
        /// 物件本身要分開，Run 才會把它們當成不同的幾張（used、remaining 比的是物件）。
        /// 會拆的只有鑰匙卡，卡不是容器，不會有東西把複本當成上層，所以上層只接原本那個就夠。
        /// counts[i] 小於 1 一律當 1（不讓東西消失）。兩個清單長度不同丟 ArgumentException。
        /// </summary>
        public static List<SimItem> ExpandStacks(IList<SimItem> items, IList<int> counts)
        {
            if (items == null) throw new ArgumentNullException(nameof(items));
            if (counts == null) throw new ArgumentNullException(nameof(counts));
            if (items.Count != counts.Count)
                throw new ArgumentException($"items 有 {items.Count} 件、counts 有 {counts.Count} 個，長度要一樣", nameof(counts));
            var result = new List<SimItem>(items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                result.Add(items[i]);
                for (int k = 1; k < counts[i]; k++) result.Add(Copy(items[i]));
            }
            return result;
        }

        /// <summary>拆開一疊時的另一張：全部欄位照抄，名稱也不用再查一次。</summary>
        static SimItem Copy(SimItem s) => new SimItem
        {
            Id = s.Id,
            Name = s.Name,
            Hazardous = s.Hazardous,
            Kept = s.Kept,
            Purity = s.Purity,
            Parent = s.Parent,
            Handle = s.Handle,
            Origin = s.Origin ?? s,
            Locked = s.Locked,
            Machine = s.Machine,
        };

        /// <summary>
        /// 本週促銷的篩選與順序：照遊戲 promotionalBarter 的順序走，只留 id 在 activePromotionalBarterIds 的。
        /// 不照 activePromotionalBarterIds 的順序：那是每週隨機抽出來的順序，每週都不一樣。null 的跳過。
        /// </summary>
        public static List<T> ActivePromos<T>(IList<T> all, Func<T, string> id, ICollection<string> active) where T : class
        {
            var result = new List<T>();
            if (all == null || active == null) return result;
            foreach (var b in all)
                if (b != null && active.Contains(id(b))) result.Add(b);
            return result;
        }

        /// <summary>
        /// 模擬一晚。nightly 是 null 時照原版（見類別的說明）；不是 null 時照地下交易所加次 mod 的換法（RunNightly）。
        /// 之後算會沒掉的、多放的那段兩邊一樣。
        /// </summary>
        public static SimResult Run(IList<SimItem> trash, IEnumerable<SimBarter> barters, NightlyTrades nightly = null)
        {
            var result = new SimResult { Nightly = nightly };
            var remaining = new List<SimItem>(trash);
            // 收走的容器裡、自己沒被收走的東西：跟著容器離開垃圾桶。值是收走那個容器的成交（同一件只會被帶走一次）
            var goneWithContainer = new Dictionary<SimItem, SimAccepted>();
            if (nightly != null) RunNightly(result, remaining, goneWithContainer, barters, nightly);
            else
                foreach (var b in barters.OrderByDescending(x => x.Priority)) // OrderBy 是穩定排序
                {
                    if (b.Conditions.Count == 0) continue;
                    var taken = Match(b, remaining, out var matched);
                    if (taken.Count == b.Conditions.Count && b.PerNight > 0)
                        Accept(result, b, taken, remaining, goneWithContainer);
                    else if (taken.Count > 0)
                        result.Partial.Add(new SimPartial { Barter = b, Matched = matched, Taken = taken });
                }
            // 差一點的那筆配到的東西算「差一點」，不算多放（例如加強版夢塵拿走 4 瓶後，一般夢塵 1/2 的那瓶）；
            // 加次 mod 的件數算法擋住的也一樣（疊著的卡：拆開再放就換得到，不是次數用完）
            var partialItems = new HashSet<SimItem>(result.Partial.SelectMany(p => p.Taken).Concat(result.StackBlocked.SelectMany(x => x.Items)));
            var left = new HashSet<SimItem>(remaining);
            // 照原本垃圾桶的順序走，跟著容器不見的才會排在它原本的位置
            foreach (var item in trash)
            {
                var gone = goneWithContainer.TryGetValue(item, out var carrier);
                if (!gone)
                {
                    if (!left.Contains(item)) continue; // 交換收走的
                    // 清潔服務不清的留在垃圾桶：不算會被清掉，也就不算多放
                    if (StaysInTrash(item)) continue;
                }
                result.Cleared.Add(item);
                if (partialItems.Contains(item)) continue;
                SimAccepted owner;
                if (gone)
                {
                    // 跟著容器不見的，只有帶走它的那筆可能是「每晚只換一次」才沒換到（暗格裡收剩的注射器、種子包裡收剩的種子）；
                    // 別筆的條件符合也不算（暗格裡的彈藥：彈藥那筆一晚換兩次也拿不到），只算在其餘會被清掉的裡面。
                    // 照加次 mod 的規則時，帶走它的那筆還要用完次數才算（沒用完的話，是容器沒了才換不到，不是次數用完）
                    owner = carrier.Barter.Conditions.Any(c => c.Match(item)) && CountsSurplus(result, carrier.Barter) ? carrier : null;
                }
                else
                {
                    // 記在第一筆條件符合的成交上（照成交順序）；照加次 mod 的規則時只看用完次數的那幾筆
                    owner = result.Accepted.FirstOrDefault(a => CountsSurplus(result, a.Barter) && a.Barter.Conditions.Any(c => c.Match(item)));
                }
                owner?.Surplus.Add(item);
            }
            return result;
        }

        /// <summary>這筆的成交能不能收多放的：原版一律可以（每晚一次，成交了就是用完）；照加次 mod 的規則時要用完次數（SimResult.Exhausted）。</summary>
        static bool CountsSurplus(SimResult result, SimBarter b) => result.Nightly == null || result.Exhausted.Contains(b);

        /// <summary>
        /// 照地下交易所加次 mod（1.3.4）的 HandleExchange 前置換完整晚：
        /// - 先本週促銷、再常駐，各照傳進來的順序（ExchangeReader.Barters 是 activeBarter、promotionalBarter 的順序）；不看 Priority。
        ///   所以走私者暗格（常駐、優先 10）和免疫寧（促銷、優先 1）搶奧克西莫注射器時，裝了它是免疫寧先拿。
        /// - 每筆最多換它設定的次數（NightlyTrades.LimitOf），不看 PerNight（遊戲的 barterCounterPerNight 它不動，我們讀的還是 1）。
        /// - 迴圈前先算一次 k ＝ min(次數, 件數 ÷ 條件數)，件數是 CountMatching（符合這筆任一條件的「遊戲物品」有幾件，一疊卡算一件）。
        /// - 每次：配得到（原版的 GetRequiredItems，CanAccept）→ 件數還夠條件數 → 成交 → 成交後件數沒變少就停（它的防呆）。
        /// 一筆跑完：次數用完的記進 SimResult.Exhausted，剩下符合條件的照多放算（後段；例如治安卡 10 張、促銷 3 次：換 3 次、多放 1 張）。
        /// 次數還沒用完就再配一次：配到一部分是差一點（7 張：換 2 次、差一點 1/3）；
        /// 全部配得到卻沒換，就是件數算法擋住的（SimStackBlocked）。沒疊的話件數一定夠
        /// （每件只配一個條件，配得滿就至少有條件數那麼多件，每次成交也一定少掉條件數那麼多件），所以只有 Stackable Keycards
        /// 也裝、垃圾桶裡有一疊卡時才會出現：一疊 3 張治安卡 1÷3＝0 次整筆跳過；一疊 3 張指揮卡換一次後件數還是 1，被防呆停住。
        /// 它的 patch 實際上掛了兩次（HandleExchange 前置跑兩遍），但第一遍的結尾把所有交換的 currentBarterCounter 歸零，
        /// 第二遍每筆的 CanAccept 都不成立、一次也換不到，結果和只跑一遍一樣，這裡不用管。
        /// （不是靠它照每晚成交計數扣掉已換的次數：例如一疊 3 張指揮卡、常駐 3 次，第一遍被防呆停在 1 次，照計數第二遍還能再試。）
        /// </summary>
        static void RunNightly(SimResult result, List<SimItem> remaining, Dictionary<SimItem, SimAccepted> goneWithContainer,
            IEnumerable<SimBarter> barters, NightlyTrades nightly)
        {
            var list = barters.ToList();
            foreach (var b in list.Where(x => x.Promo).Concat(list.Where(x => !x.Promo)))
            {
                int conds = b.Conditions.Count;
                if (conds == 0) continue;
                int limit = nightly.LimitOf(b);
                int done = 0;
                int k = Math.Min(limit, CountMatching(b, remaining) / conds);
                for (int j = 0; j < k; j++)
                {
                    var taken = Match(b, remaining, out _);
                    if (taken.Count != conds) break; // CanAccept（次數在 k 以內一定還有）
                    int before = CountMatching(b, remaining);
                    if (before < conds) break;
                    Accept(result, b, taken, remaining, goneWithContainer);
                    done++;
                    if (CountMatching(b, remaining) >= before) break;
                }
                // 次數用完：剩下的照多放算（後段），湊不湊得滿都一樣（再多也換不了），和原版成交後剩下的一樣
                if (done >= limit)
                {
                    result.Exhausted.Add(b);
                    continue;
                }
                // 次數還沒用完：再配一次，配到一部分是差一點；全部配得到卻沒換，是件數算法擋住的
                var left = Match(b, remaining, out var matched);
                if (left.Count == conds)
                    result.StackBlocked.Add(new SimStackBlocked
                    {
                        Barter = b,
                        Items = remaining.Where(x => b.Conditions.Any(c => c.Match(x))).ToList(),
                    });
                else if (left.Count > 0)
                    result.Partial.Add(new SimPartial { Barter = b, Matched = matched, Taken = left });
            }
        }

        /// <summary>
        /// 加次 mod 的 CountMatching：剩下的東西裡符合這筆任一條件的「遊戲物品」有幾件，一件只算一次。
        /// 拆開的一疊鑰匙卡（ExpandStacks 的複本）在遊戲裡是同一件，用「原本那件或自己」去重，一疊算一件。
        /// </summary>
        static int CountMatching(SimBarter b, List<SimItem> remaining)
        {
            var seen = new HashSet<SimItem>();
            foreach (var x in remaining)
                if (b.Conditions.Any(c => c.Match(x))) seen.Add(x.Origin ?? x);
            return seen.Count;
        }

        /// <summary>
        /// 照 ExchangeBarter.GetRequiredItems 配一次：每個條件依序在 remaining 裡找第一個還沒被這筆挑走、而且符合的。
        /// 回傳配到的（可能比條件少）；matched 是每個條件有沒有配到（和 Conditions 同順序）。
        /// </summary>
        static List<SimItem> Match(SimBarter b, List<SimItem> remaining, out List<bool> matched)
        {
            var used = new HashSet<SimItem>();
            var taken = new List<SimItem>();
            matched = new List<bool>();
            foreach (var c in b.Conditions)
            {
                SimItem hit = null;
                foreach (var item in remaining)
                {
                    if (used.Contains(item) || !c.Match(item)) continue;
                    hit = item;
                    break;
                }
                matched.Add(hit != null);
                if (hit == null) continue;
                used.Add(hit);
                taken.Add(hit);
            }
            return taken;
        }

        /// <summary>成交一次（ExchangeBarter.Accept）：記一筆 SimAccepted（夢塵的純度），收走的與收走的容器裡的東西從 remaining 拿掉。</summary>
        static void Accept(SimResult result, SimBarter b, List<SimItem> taken, List<SimItem> remaining, Dictionary<SimItem, SimAccepted> goneWithContainer)
        {
            var a = new SimAccepted { Barter = b, Taken = taken };
            if (b.Id == DreamDustBarterId)
            {
                // 遊戲把每瓶的純度（double）截成整數再加總
                a.PuritySum = taken.Sum(x => (int)x.Purity);
                a.NoOutput = a.PuritySum < DreamDustMinPurity;
            }
            else if (b.Id == ImprovedDreamDustBarterId && taken.Count > 0)
            {
                // 遊戲把每瓶的純度（double）照收走的順序加總，再除以瓶數，不截整數；每一級都有東西，不會收走卻不給
                a.PurityAverage = taken.Sum(x => x.Purity) / taken.Count;
            }
            result.Accepted.Add(a);
            foreach (var t in taken) remaining.Remove(t);
            // 收走的是容器時，裡面的東西（多層也算，例如暗格裡的種子包裡的種子）跟著不見，後面的交換看不到
            var takenSet = new HashSet<SimItem>(taken);
            remaining.RemoveAll(x =>
            {
                if (!InsideAny(x, takenSet)) return false;
                goneWithContainer.Add(x, a);
                return true;
            });
        }

        /// <summary>
        /// 清潔服務會不會留下它：自己是危險廢棄物或走私者暗格（改進）那類（Kept），而且每一層上層也都會留下。
        /// PlayerStore.ClearTrash 只跳過危險廢棄物與 IsKeptInTrash 的，其他的一件件 Destroy；外面的容器（背包、湊不滿的走私者暗格）
        /// 被銷毀時，裡面的東西跟著離開垃圾桶（GameItemElement.Destroy 把容器 Expel 掉、整個子樹斷開；Rev8 另外 DestroyContentWindow），
        /// 所以危險廢棄物放在會被清掉的容器裡也一樣沒了。
        /// 只用在還在垃圾桶裡的東西：它的上層一定也還在（上層被收走的話，它早就跟著容器不見），所以只看 Parent 鏈就好。
        /// Rev16 起 Kept 的東西每一層上層也一定 Kept（上層裡面裝著那個暗格，或上層本身、更上層就是暗格），對 Kept 的來說和只看自己一樣；
        /// Rev15 以前不一定（例如暗格（改進）放在會被清掉的容器裡，暗格跟著容器不見；這只是理論上，正常玩暗格（改進）放不進
        /// 會出現在垃圾桶裡的容器，見 ExchangeReader.KeptInTrash）。照 Parent 鏈算兩版都對，不用分版本。
        /// 走私者暗格（改進）防呆（BayTaken）也用它判斷「沒被收走的話清潔服務會不會清」，所以是 internal。
        /// </summary>
        internal static bool StaysInTrash(SimItem item) =>
            (item.Hazardous || item.Kept) && (item.Parent == null || StaysInTrash(item.Parent));

        /// <summary>
        /// 走私者暗格（改進）防呆：今晚會被交易所收走、放在暗格裡上鎖的箱子或機器裡的東西，照容器分組。
        /// 全部成立才算：
        /// 1. 被某筆成交收走（SimAccepted.Taken；加次 mod、Stackable Keycards 的規則 Run 已經照算）。跟著被收走的容器一起不見的不另外列。
        /// 2. 沒被收走的話清潔服務不會清它（StaysInTrash）：照遊戲自己的規則（Kept 來自 PlayerStore.IsKeptInTrash）。
        ///    Rev16 起暗格裡任何一層都不清，會列出；Rev13 暗格裡的箱子、機器裡的東西本來就會被清掉，被換走反而是撿到，不列。
        /// 3. 沿 Parent 往上最近的一層上鎖的箱子或機器（SimItem.Locked、Machine）當它的容器；沒有就不算
        ///    （直接放在暗格裡的、放在暗格裡打開過的箱子或種子包裡的是玩家自己裝的，看得到）。
        /// 4. 那個容器的上層（任何一層）有走私者暗格（改進）：箱子、機器直接放在垃圾桶裡的話，今晚本來就會連同裡面的東西被清掉。
        /// 容器照垃圾桶清單的順序，每組裡的東西也照垃圾桶的順序。沒有就回傳空的清單。
        /// </summary>
        public static List<SimBayGroup> BayTaken(SimResult result, IList<SimItem> trash)
        {
            var groups = new List<SimBayGroup>();
            if (result == null || trash == null) return groups;
            var taken = new HashSet<SimItem>(result.Accepted.SelectMany(a => a.Taken));
            if (taken.Count == 0) return groups;
            var byContainer = new Dictionary<SimItem, SimBayGroup>();
            foreach (var item in trash)
            {
                if (item == null || !taken.Contains(item) || !StaysInTrash(item)) continue;
                var box = NearestLockedOrMachine(item);
                if (box == null || !InsideBay(box)) continue;
                if (!byContainer.TryGetValue(box, out var g))
                {
                    g = new SimBayGroup { Container = box };
                    byContainer[box] = g;
                    groups.Add(g);
                }
                g.Items.Add(item);
            }
            // 容器照垃圾桶的順序（遊戲的清單是廣度優先，容器通常排在裡面的東西前面；不在清單裡的排最後，照出現的順序）
            var index = new Dictionary<SimItem, int>();
            for (int i = 0; i < trash.Count; i++)
                if (trash[i] != null && !index.ContainsKey(trash[i])) index[trash[i]] = i;
            int Pos(SimBayGroup g) => index.TryGetValue(g.Container, out var i) ? i : int.MaxValue;
            return groups.OrderBy(Pos).ToList(); // OrderBy 是穩定排序
        }

        /// <summary>沿 Parent 往上最近的一層上鎖的箱子或機器；沒有回傳 null。</summary>
        static SimItem NearestLockedOrMachine(SimItem item)
        {
            for (var p = item.Parent; p != null; p = p.Parent)
                if (p.Locked || p.Machine) return p;
            return null;
        }

        /// <summary>item 的上層（任何一層）有走私者暗格（改進）。</summary>
        static bool InsideBay(SimItem item)
        {
            for (var p = item.Parent; p != null; p = p.Parent)
                if (p.Id == SmugglerBayModId) return true;
            return false;
        }

        /// <summary>item 是不是裝在 containers 的某一件裡面（沿 Parent 往上，任何一層都算）。</summary>
        static bool InsideAny(SimItem item, HashSet<SimItem> containers)
        {
            for (var p = item.Parent; p != null; p = p.Parent)
                if (containers.Contains(p)) return true;
            return false;
        }
    }
}
