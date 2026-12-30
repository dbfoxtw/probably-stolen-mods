using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace ProbablyStolenExchangePreview
{
    /// <summary>交易所與清潔服務今晚的狀態（只讀遊戲記憶體）。</summary>
    sealed class ExchangeState
    {
        /// <summary>遊戲已經載入店鋪（PlayerStore 與 ExchangeManager 都在）。</summary>
        public bool Ready;
        public bool Unlocked, Distrusted, JanitorialOn;
        /// <summary>
        /// 清潔服務還沒開放（一般開局第 10 天清道夫來介紹才開放）。正常玩遇不到「交易所開了、清潔服務沒開放」：
        /// Fence 開局解鎖交易所，但也強制跳過開場、清潔服務一開始就開放；sawyer_crew 特性也直接開放。
        /// 程式留著當保險；萬一遇到，交易所「開放」卻不會交換（HandleJanitorial 整段跳過）。
        /// </summary>
        public bool JanitorialLocked;
        public int Rep, Threshold;
    }

    /// <summary>
    /// 讀遊戲的交易所與垃圾桶，組成 ExchangeSim 的輸入。
    /// 條件比對直接呼叫遊戲的 BarterCondition.IsItemValid，垃圾桶內容用遊戲同一個方法取，順序就和晚上實際交換一致。
    /// 全部是唯讀呼叫，不改遊戲狀態。
    /// </summary>
    static class ExchangeReader
    {
        internal const string TrashcanId = "trashcan";
        internal const string DistrustPerk = "BM_DISTRUSTED";
        internal const string JanitorialId = "JANITORIAL_SERVICE";
        const string DreamDustId = "dream_dust";

        internal static ExchangeState ReadState()
        {
            var st = new ExchangeState();
            var em = Exchange();
            if (em == null) return st;
            st.Ready = true;
            st.Unlocked = em.isExchangeUnlocked;
            st.Distrusted = StoreReputation.IsPerkUnlocked(DistrustPerk);
            st.Rep = StoreReputation.GetBMReputation();
            var perk = StoreReputation.GetPerkByID(DistrustPerk);
            st.Threshold = perk != null ? perk.perkThreshold : -40;
            // PlayerStore.HandleJanitorial：沒解鎖整段跳過；有解鎖但沒勾只累積垃圾。兩者都不交換、不清垃圾桶
            var jan = StoreService.GetJanitorialService();
            st.JanitorialOn = jan != null && jan.unlocked && jan.isUsing;
            st.JanitorialLocked = jan == null || !jan.unlocked;
            return st;
        }

        /// <summary>遊戲的交易所；還沒有 PlayerStore（主選單）時回傳 null，不讓 PlayerStore.Instance 順手建一個新的。</summary>
        static ExchangeManager Exchange() => PlayerStore.HasInstance ? PlayerStore.Instance.exchangeManager : null;

        /// <summary>
        /// 垃圾桶裡的東西：GraphUtils.FindAllChildrenType&lt;GameItem&gt;(垃圾桶)，和 ExchangeBarter.GetRequiredItems、
        /// PlayerStore.ClearTrash 用的同一個方法，所以順序一樣（誰先被挑走看這個順序）。取不到回傳 null。
        /// </summary>
        internal static List<GameItem> TrashItems()
        {
            var entry = EmporiumEntry.Instance; // MonoBehaviour：用 == null（含已銷毀），不用 ?.
            if (entry == null) return null;
            var can = entry.trashcan;
            if (can == null) return null;
            var list = GraphUtils.FindAllChildrenType<GameItem>(can, null, null);
            var result = new List<GameItem>();
            if (list == null) return result;
            for (int i = 0; i < list.Count; i++)
            {
                var it = list[i];
                if (it != null) result.Add(it);
            }
            return result;
        }

        internal static string Name(GameItem item)
        {
            try { return item.GetDisplayName(false) ?? item.identifier ?? "?"; }
            catch { return "?"; }
        }

        /// <summary>
        /// 整份垃圾桶清單（TrashItems）轉成模擬的輸入，順序照原清單，並接上 SimItem.Parent
        /// （交換收走容器時，裡面的東西跟著不見，見 ExchangeSim）。
        /// name 是 false 時不取名稱與價格（垃圾桶標示只要判定，不用顯示的文字，省掉遊戲的本地化查詢與算價格）。
        /// Stackable Keycards 有載入時，疊著的鑰匙卡一張拆成一個 SimItem、連續排在原本的位置（ExchangeSim.StackCount、ExpandStacks）；
        /// 垃圾桶標示與提示都走這裡，一起照張數算。
        /// </summary>
        internal static List<SimItem> ToSims(List<GameItem> trash, bool name)
        {
            var result = new List<SimItem>(trash.Count);
            // GameItem 沒有覆寫 Equals／GetHashCode，是參考相等（遊戲自己也用 HashSet<GameItem>）
            var byItem = new Dictionary<GameItem, SimItem>(trash.Count);
            foreach (var item in trash)
            {
                var sim = ToSim(item, name);
                result.Add(sim);
                byItem[item] = sim;
            }
            foreach (var item in trash)
            {
                // 往上找到第一層 GameItem 就停（要的是直接裝著它的那件）；直接放在垃圾桶裡的找到垃圾桶本身，不在清單裡 → null
                var parent = GraphUtils.FindParentType<GameItem>(item, null, null);
                if (parent != null && byItem.TryGetValue(parent, out var p)) byItem[item].Parent = p;
            }
            // 每次呼叫查一次（同 ZhHantModLoaded）：只是掃一遍 mod 清單，不受兩個 mod 載入的先後影響
            bool stacks = GameState.KeycardStackLoaded();
            // 先接好 Parent 再拆：複本照抄 Parent；上層對到原本那個就好，會拆的只有鑰匙卡，卡不是容器
            var counts = new List<int>(trash.Count);
            foreach (var item in trash) counts.Add(ExchangeSim.StackCount(item.identifier, item.unitCount, stacks));
            return ExchangeSim.ExpandStacks(result, counts);
        }

        static SimItem ToSim(GameItem item, bool name) => new SimItem
        {
            Id = item.identifier ?? "",
            Name = name ? Name(item) : "",
            Hazardous = GeneralHelper.IsHazardousWaste(item),
            Kept = KeptInTrash(item),
            // 純度只有夢塵的兩筆交換會看（常駐的兩瓶看合計、促銷的四瓶看平均）
            Purity = item.identifier == DreamDustId ? ChemicalProductHelper.GetPurity(item) : 0,
            Handle = item,
            // 走私者暗格（改進）防呆用（ExchangeSim.BayTaken）
            Locked = ContainerFlag(item, true),
            Machine = ContainerFlag(item, false),
            // 遊戲 101 的駭客門卡存的門禁次數（Rev13 沒有這個標籤，一律 null）
            Charges = HackedCharges(item),
            // 值錢的東西只在要顯示文字時用：垃圾桶標示不讀，省掉遊戲算價格的工夫
            Value = name ? ItemValue(item) : 0,
        };

        /// <summary>讀物品的價格出過錯了沒：警告只記一次（提示每 0.5 秒重讀）。</summary>
        static bool _valueWarned;

        /// <summary>
        /// 這件東西自己的預估價值（SimItem.Value）：遊戲提示框「預估價值」的 GetCurrentValue（GameItemElement.GetTooltipBasic），
        /// 但 withChild 是 false、不含裡面的東西（容器裡的由 ExchangeSim.Valuables 另外加總）。
        /// 會隨耐久、市場事件、裝的液體變，和玩家在提示框看到的一樣。
        /// 疊著的東西（一疊鑰匙卡）提示框不印「預估價值」，印「單件以物易物價值」與「以物易物總價值」（GetTooltipBasic 在
        /// GetValue（乘 unitCount）和 GetCurrentValue 不同時走另一條）。Stackable Keycards 載入時它讓 GetCurrentValue 變成整疊的價格，
        /// 我們讀到的就是那個總價值，不能再乘張數（拆開後由 ExchangeSim.ExpandStacks 分）；它沒載入、卡還疊著時讀到的是一張的價格
        /// （提示框照樣印單件與總價），模擬也只把一疊當一件。出錯時當 0、log 記一次；負數當 0。
        /// </summary>
        static long ItemValue(GameItem item)
        {
            try
            {
                long v = item.GetCurrentValue(false, false, true, false, 0L);
                return v < 0 ? 0 : v;
            }
            catch (Exception e)
            {
                if (!_valueWarned)
                {
                    _valueWarned = true;
                    try { ExchangePreviewMod.Log.Warning($"讀物品的預估價值出錯，這件當成 0（只記這一次）：{e.GetType().Name}：{e.Message}"); }
                    catch { }
                }
                return 0;
            }
        }

        /// <summary>駭客門卡的標籤與存次數的標籤（遊戲 101-Rev4 的 HackedKeycardHelper.HACKED_KEYCARD_TAG、HACKED_KEYCARD_CHARGES_STRING）。</summary>
        const string HackedKeycardTag = "HACKED_KEYCARD_TAG", HackedChargesTag = "HACKED_KEYCARD_CHARGES_STRING";
        /// <summary>讀駭客門卡的次數出過錯了沒：警告只記一次（提示每 0.5 秒重讀）。</summary>
        static bool _chargesWarned;

        /// <summary>
        /// 駭客門卡存的門禁次數（SimItem.Charges）：不是駭客門卡回傳 null。判斷照遊戲 101-Rev4 的 HackedKeycardHelper
        /// （IsHackedKeycard＝IsTag(HACKED_KEYCARD_TAG)，IsTag 只查字典、不改東西），但不呼叫它：Rev13 沒有 HackedKeycardHelper，
        /// Mono 編譯到引用它的方法就丟例外。
        /// 次數字串要完全唯讀地讀：遊戲自己的 GetAllCharges 用 GetTagReadonly，它呼叫 modifiedState.GetTag，標籤不在時
        /// TagSystem.InitTagString 會先在卡的 modifiedState 加一筆停用的 TagState。還沒存過門禁的駭客門卡放進垃圾桶，
        /// 提示一重算就被 mod 改了卡的狀態（GPT 審查 2026-12-10-2129-release #1）。所以直接看 modifiedState.dict（TagSystem 的公開屬性，
        /// Rev13 與 101 都有）有沒有這個標籤：沒有就當成沒有次數（空的字典）；有就讀那個 TagState 的 GetString()（只回傳欄位，不用 Clone）。
        /// 不用 ReadTagString、TryGetTag：只有 101 有，Rev13 上 JIT 這個方法時就丟例外。
        /// 解析在 ExchangeSim.ParseCharges（離線測試）。出錯時當成沒有次數（是駭客門卡就給空的字典），log 記一次。
        /// </summary>
        static Dictionary<string, int> HackedCharges(GameItem item)
        {
            bool hacked = false;
            try
            {
                hacked = item.IsTag(HackedKeycardTag);
                if (!hacked) return null;
                var state = item.modifiedState;
                var dict = state != null ? state.dict : null;
                if (dict == null || !dict.TryGetValue(HackedChargesTag, out var tag) || tag == null) return new Dictionary<string, int>();
                return ExchangeSim.ParseCharges(tag.GetString());
            }
            catch (Exception e)
            {
                if (!_chargesWarned)
                {
                    _chargesWarned = true;
                    try { ExchangePreviewMod.Log.Warning($"讀駭客門卡的門禁次數出錯，這件當成沒有次數（只記這一次）：{e.GetType().Name}：{e.Message}"); }
                    catch { }
                }
                return hacked ? new Dictionary<string, int>() : null;
            }
        }

        /// <summary>讀上鎖的箱子、機器出過錯了沒：警告只記一次（提示每 0.5 秒重讀）。</summary>
        static bool _containerFlagWarned;

        /// <summary>
        /// locked 是 true 時：現在上鎖的箱子（遊戲的 LockHelper.IsCurrentlyLocked，打開過的不算；Rev13、Rev16 的內容一樣）；
        /// false 時：機器（遊戲判斷機器用的 IsGameItemType("MACHINE")，MachineryHelper 與各個 Machine*.cs 用 SetGameItemType 設，存檔也存著）。
        /// 只用在防呆，出錯時當成不是（不讓垃圾桶提示、紙條整個壞掉），log 記一次。
        /// </summary>
        static bool ContainerFlag(GameItem item, bool locked)
        {
            try { return locked ? LockHelper.IsCurrentlyLocked(item) : item.IsGameItemType("MACHINE"); }
            catch (Exception e)
            {
                if (!_containerFlagWarned)
                {
                    _containerFlagWarned = true;
                    try { ExchangePreviewMod.Log.Warning($"讀{(locked ? "箱子有沒有上鎖" : "是不是機器")}出錯，這件當成不是（只記這一次）：{e.GetType().Name}：{e.Message}"); }
                    catch { }
                }
                return false;
            }
        }

        /// <summary>遊戲的 PlayerStore.IsKeptInTrash 包成的委派；找不到時是 null（一律走 KeptInTrashCopied）。</summary>
        static Func<GameItem, bool> _gameKept;
        /// <summary>找過遊戲的方法了沒（不管找到沒有都只找一次）。</summary>
        static bool _keptRuleChecked;
        /// <summary>呼叫遊戲的方法出錯過：只用來讓警告只記一次，不停用遊戲的方法。</summary>
        static bool _keptCallFailed;

        /// <summary>
        /// 找遊戲的 PlayerStore.IsKeptInTrash（只找一次），在 log 記一行走哪條路：mod 載入時（ExchangePreviewMod.Init）呼叫，
        /// 實機測試看 Player.log 就知道這一版遊戲用的是哪套規則；KeptInTrash 第一次用到時還沒找過也會自己找（防呆）。
        /// 用 AccessTools.Method 帶參數型別（遊戲以後加多載時不會丟 AmbiguousMatchException），確認是 static、回傳 bool 才包成委派：
        /// 滑鼠提示每次刷新都要對垃圾桶裡每件東西呼叫，委派比每次 MethodInfo.Invoke 省。
        /// 不用 AccessTools.MethodDelegate&lt;T&gt;：泛型引數 Func&lt;…&gt; 是外部型別，官方掃描可能把它算成 reflection-external；
        /// typeof 指向遊戲自己型別的 AccessTools.Method 掃描直接放行（繁中 mod 的 MissingTranslations 也這樣用）。
        /// 全部在 Unity 主執行緒，不用鎖；出錯一律吞掉當成找不到，不讓 mod 載入失敗。
        /// </summary>
        internal static void InitKeptRule()
        {
            if (_keptRuleChecked) return;
            _keptRuleChecked = true;
            string why = "";
            try
            {
                var m = AccessTools.Method(typeof(PlayerStore), "IsKeptInTrash", new[] { typeof(GameItem) });
                if (m == null) why = "沒有這個方法";
                else if (!m.IsStatic || m.ReturnType != typeof(bool)) why = $"簽名變了（static={m.IsStatic}，回傳 {m.ReturnType.Name}）";
                else _gameKept = (Func<GameItem, bool>)Delegate.CreateDelegate(typeof(Func<GameItem, bool>), m);
            }
            catch (Exception e)
            {
                _gameKept = null;
                why = $"{e.GetType().Name}：{e.Message}";
            }
            try
            {
                if (_gameKept != null) ExchangePreviewMod.Log.Msg("清潔服務不清的東西：照遊戲的 PlayerStore.IsKeptInTrash");
                else ExchangePreviewMod.Log.Warning($"找不到遊戲的 PlayerStore.IsKeptInTrash（{why}），清潔服務不清的東西照 mod 照抄的舊規則（Rev15 以前：走私者暗格（改進）本身與直接放在裡面的東西）");
            }
            catch { }
        }

        /// <summary>
        /// 清潔服務不清的（危險廢棄物以外）：照遊戲的 PlayerStore.IsKeptInTrash（private，用反射呼叫，見 InitKeptRule；
        /// 對 Assembly-CSharp 的反射不算 reflection-external），所以哪一版遊戲都照它自己的規則，以後再改也自動跟上：
        /// - Rev15 以前：走私者暗格（改進）（smuggler_bay_mod）本身，或直接放在它裡面的東西（FindParentType 往上找到第一層 GameItem 就停，
        ///   放在暗格裡的容器留著、容器裡的東西照樣被清掉）。
        /// - Rev16 起：暗格本身；往上任何一層是暗格的（暗格裡的容器裡的東西也算）；裡面任何一層裝著暗格的
        ///   （某個容器裡裝著暗格：那個容器本身留著，容器裡其他東西照樣被清掉）。最後這條正常玩幾乎碰不到：
        ///   暗格（改進）放不進背包、物資箱、儲藏區這類會出現在垃圾桶裡的容器（各自的放入檢查都拒收它），
        ///   只有除錯用的 box_dispenser 輸出格收得下；真正有影響的是「往上任何一層是暗格」那條。
        /// - 101 起：「自己是暗格」「裡面任何一層裝著暗格」兩條的暗格換成 IsNeverCleared＝走私者暗格（改進）或駭客門卡
        ///   （hacked_blank_keycard）。所以駭客門卡本身留著，裡面任何一層裝著它的容器也留著（容器裡其他東西照樣被清掉）。
        ///   這條在 101 碰得到：駭客門卡沒有 CONTAINER_TAG、BACKPACK_TAG，背包、開過的物資箱這類一般容器
        ///   （InitContainerItem 只對帶這兩個標籤的看 IsNestingAllowed）、走私者暗格三種（InitSmugglerBay 只拒收各種儲藏區與暗格、
        ///   背包、籠子）都收得下它。
        /// - 102 起：IsNeverCleared 再加上聖誕季的禮物（XmasHelper.IsGift），留在垃圾桶不清。
        /// 找不到方法、或這次呼叫丟例外時，這次退回 KeptInTrashCopied（照抄的 Rev15 以前的規則）。方法名是字串，
        /// 遊戲改名時會默默退回舊規則，要看 log 那一行（InitKeptRule）。呼叫失敗不永久停用：例外可能只跟某件東西有關。
        ///
        /// 模擬的 Kept 是白天（滑鼠提示時、交換之前）算的，遊戲是在交換之後的 ClearTrash 才算，結果還是一樣：
        /// 往上找的兩條不受交換影響（上層被收走的話，它早就跟著容器離開垃圾桶，ExchangeSim 另外處理）；
        /// 只有「裡面裝著暗格」這條可能因為交換收走了裡面的暗格而變，但正常玩不會發生：沒有任何一筆交換的條件收 smuggler_bay_mod
        /// （它的標籤是 CONTAINER_TAG、ITEM_HIDDEN_TAG、SYSTEM_TAG、SYSTEM_TAG_UTILITY、IMPORTANT_TAG，類型 STORAGE，條件的 id 與標籤都對不上），
        /// 會被收走的容器也裝不了它（走私者暗格 smuggler_bay 由 ContainerHelper.InitSmugglerBay 拒收、一包營養果種子只收 SEED、
        /// 彈藥盒 ammo_box 只收 AMMUNITION）。
        /// 101 的駭客門卡也一樣：沒有任何一筆交換的條件收它（id 不同，標籤是 HACKED_KEYCARD_TAG、IMPORTANT_TAG）；
        /// 會被收走、又裝得下它的容器只有走私者暗格 smuggler_bay（smuggler_barter 收走），但它被收走時整個連同裡面的卡一起離開垃圾桶，
        /// ExchangeSim 照「跟著容器不見」算（goneWithContainer，一律算會沒掉，不看 Kept），暗格本身是收走的、不在剩下的裡面，
        /// 白天算的 Kept 用不到；沒被收走時照白天算的留著（暗格與卡都 Kept，暗格裡其他東西照樣清）。暗格放不進別的會留在垃圾桶的容器
        /// （一般容器只收 NESTABLE_DEVICE_TAG、STORABLE_PACKAGE_TAG 的容器，它都沒有；暗格類拒收它；儲藏區拒收 STORAGE），
        /// 所以不會有「外層容器因為裡面的暗格（連同卡）被收走，晚上就不再算留著」的情況。
        /// 所以 ExchangeSim.Run 與 StaysInTrash 不用分版本（以上是 101-Rev4 的反編譯查的；102 的禮物也不符合任何一筆交換的條件）。
        /// </summary>
        static bool KeptInTrash(GameItem item)
        {
            if (!_keptRuleChecked) InitKeptRule();
            var game = _gameKept;
            if (game == null) return KeptInTrashCopied(item);
            try { return game(item); }
            catch (Exception e)
            {
                if (!_keptCallFailed)
                {
                    _keptCallFailed = true;
                    ExchangePreviewMod.Log.Warning($"呼叫遊戲的 PlayerStore.IsKeptInTrash 出錯，這次照 mod 照抄的舊規則（只記這一次）：{e.GetType().Name}：{e.Message}");
                }
                return KeptInTrashCopied(item);
            }
        }

        /// <summary>
        /// KeptInTrash 的退路：照抄遊戲 2026-10-31 更新加的 IsKeptInTrash（Rev6～Rev15 的規則）：走私者暗格（改進）本身，或直接放在它裡面的東西。
        /// FindParentType 往上找到第一層 GameItem 就停，所以放在暗格裡的容器會留著、容器裡的東西照樣被清掉，和當時的遊戲一樣。
        /// 遊戲用 IsID（identifier.Equals），這裡用 == 比對，identifier 是 null 時不會丟例外。
        /// </summary>
        static bool KeptInTrashCopied(GameItem item) =>
            item.identifier == ExchangeSim.SmugglerBayModId
            || GraphUtils.FindParentType<GameItem>(item, p => p.identifier == ExchangeSim.SmugglerBayModId, null) != null;

        /// <summary>清潔服務不清的（危險廢棄物，與 KeptInTrash 為真的走私者暗格（改進）那類），和模擬的 Hazardous、Kept 同一套判斷。</summary>
        internal static bool NotCleared(GameItem item) => GeneralHelper.IsHazardousWaste(item) || KeptInTrash(item);

        /// <summary>
        /// 今晚會處理的交換，順序同 ExchangeManager.HandleExchange：先 activeBarter（常駐），
        /// 再 promotionalBarter 裡 id 在 activePromotionalBarterIds 的（本週促銷）。排序交給 ExchangeSim。
        /// </summary>
        /// <remarks>text 是 false 時不組產出與條件名稱（垃圾桶標示用，見 ToSims）。</remarks>
        internal static List<SimBarter> Barters(Strings s, bool text = true)
        {
            var result = new List<SimBarter>();
            var em = Exchange();
            if (em == null) return result;
            var active = em.activeBarter;
            if (active != null)
                for (int i = 0; i < active.Count; i++) Add(result, active[i], s, text, false);
            AddPromos(result, em, s, text);
            return result;
        }

        /// <summary>
        /// 本週的促銷（垃圾桶提示列出來），帶產出與條件的名稱。
        /// 順序照 promotionalBarter（ExchangeManager.Init 加進去的順序），只留 id 在 activePromotionalBarterIds 的。
        /// 沒有 PlayerStore 或這週沒有促銷時回傳空清單。
        /// </summary>
        internal static List<SimBarter> WeeklyPromos(Strings s)
        {
            var result = new List<SimBarter>();
            var em = Exchange();
            if (em != null) AddPromos(result, em, s, true);
            return result;
        }

        /// <summary>
        /// 快取鍵用的本週促銷 id（activePromotionalBarterIds 照原順序接起來）：每週一重抽、換存檔時會變。
        /// 只讀 id，不組文字（提示每幀重組，組文字要查遊戲的字串表）。
        /// </summary>
        internal static string WeeklyPromoKey()
        {
            var em = Exchange();
            var ids = em != null ? em.activePromotionalBarterIds : null;
            return ids == null ? "" : string.Join(",", ids);
        }

        static void AddPromos(List<SimBarter> result, ExchangeManager em, Strings s, bool text)
        {
            // 篩選與順序放在 ExchangeSim（不碰 Unity，離線測試測得到）
            foreach (var b in ExchangeSim.ActivePromos(em.promotionalBarter, x => x.identifier, em.activePromotionalBarterIds))
                Add(result, b, s, text, true);
        }

        /// <summary>promo：這筆是本週促銷（加次 mod 促銷、常駐的次數不一樣，促銷先換；SimBarter.Promo）。</summary>
        static void Add(List<SimBarter> result, ExchangeBarter b, Strings s, bool text, bool promo)
        {
            if (b == null) return;
            result.Add(ToSimBarter(b, s, text, promo));
        }

        /// <summary>遊戲的一筆交換轉成模擬的輸入（Add；夜間報告的除錯 log 算這筆付了什麼時也用，見 PaidNames）。</summary>
        static SimBarter ToSimBarter(ExchangeBarter b, Strings s, bool text, bool promo)
        {
            var sb = new SimBarter { Id = b.identifier ?? "", Priority = b.priority, PerNight = b.barterCounterPerNight, Promo = promo };
            sb.Output = text ? OutputOf(sb.Id, s) : "";
            // 換好幾次合併成一行時寫總數（SimBarter.OutputFor）：指揮鑰匙卡那筆一次 2 張、拾荒者信物那筆一次的黑市聲望照遊戲的倍率（BmRepEach）
            if (text && sb.Id == "commandKeycardBarter") sb.OutputFor = PreviewText.CountOutput(s, s.RandomKeycard, 2);
            else if (text && sb.Id == "bm_rep_barter") sb.OutputFor = PreviewText.RepOutput(s, RepLabel(), BmRepEach());
            var conds = b.conditions;
            if (conds != null)
                for (int i = 0; i < conds.Count; i++)
                {
                    var c = conds[i];
                    if (c == null) continue;
                    sb.Conditions.Add(new SimCondition
                    {
                        Label = text ? LabelOf(c, s) : "",
                        Match = x => x.Handle is GameItem g && c.IsItemValid(g),
                        // 遊戲 101 的 ExchangeBarter.GetKeycardLockId：指定物品是鑰匙卡、沒有指定標籤的條件才能用駭客門卡付。
                        // 兩版都設（不看 Rules101）：Rev13 的模擬不看它
                        LockId = string.IsNullOrEmpty(c.requiredItemTag) ? ExchangeSim.LockIdOf(c.requiredItemId) : null,
                    });
                }
            return sb;
        }

        /// <summary>差一點與本週促銷顯示的條件名稱：指定物品用遊戲的物品名稱，指定分類用 mod 的字串。</summary>
        static string LabelOf(BarterCondition c, Strings s)
        {
            var id = c.requiredItemId;
            if (!string.IsNullOrEmpty(id)) return Item(id);
            return c.requiredItemTag switch
            {
                "AMMUNITION" => s.TagAmmo,
                "MODULE" => s.TagModule,
                "POISON" => s.TagPoison,
                "SEED" => s.TagSeed,
                var t => t ?? "?",
            };
        }

        /// <summary>
        /// 每筆交換給玩家看的產出（隨機的寫得和交易所清單一樣籠統）。
        /// 產出寫在遊戲的 lambda 裡、沒有資料可讀，所以照 id 對照；正式版加了新的交換就顯示「？」。
        /// </summary>
        internal static string OutputOf(string id, Strings s) => id switch
        {
            // 「全新」和「濾水器」都是遊戲名詞、中文緊貼在一起：手寫繁中時中間要隔開，繁中 mod 才分得出兩個詞（PreviewText.Fill）
            "filter_barter" => PreviewText.Fill(s, s.Adjective, UI("ui_exchange_new", "New"), Item("water_filter")),
            "module_barter" => s.RandomModule,
            "dream_dust_barter" => UI("ui_exchange_random_legal_goods", "Random Legal Goods"),
            // 產出照四瓶的平均純度分級，提示另外在後面寫平均純度與下一級的門檻（PreviewText.PurityNote）
            "improved_dream_dust_barter" => s.RandomMedical,
            // 給 2 張（遊戲的交易所清單寫「隨機 ×2」）
            "commandKeycardBarter" => s.RandomKeycard + string.Format(s.Times, 2),
            "poison_barter" or "seed_barter" => Item("energy_credit"),
            "bullet_barter" => s.RandomFood,
            "smuggler_barter" => Item("smuggler_bay_mod"),
            "sec_crate_barter" => Item("sec_box"),
            "med_crate_barter" => Item("med_box"),
            "eng_crate_barter" => Item("eng_box"),
            // 中日文用不斷行空白（Strings.Space）：提示框不會把「+25」單獨換到下一行。數字照遊戲的倍率（BmRepEach）
            "bm_rep_barter" => PreviewText.RepOutput(s, RepLabel(), BmRepEach())(1),
            "immunivax_barter" => Item("large_purple_injector"),
            _ => s.Unknown,
        };

        internal static string RepLabel() => UI("ui_exchange_bm_rep", "Blackmarket Reputation");

        /// <summary>拾荒者信物那筆每換一次，遊戲傳給 ModBMReputation 的黑市聲望（ExchangeList 寫死的 25）。</summary>
        const double BmRepBase = 25;
        /// <summary>讀難度與開局特性出過錯了沒：警告只記一次（提示每 0.5 秒重讀）。</summary>
        static bool _bmRepWarned;

        /// <summary>
        /// 拾荒者信物那筆每換一次實際加多少黑市聲望。遊戲的 StoreReputation.ModReputation 對正的黑市聲望
        /// 先在開局特性 Blabbermouth（StartingPerk.IsBlabbermouth）時 ×0.5，再 ×這場遊戲難度的 reputationGainMultiplier
        /// （舒適 1.5、普通 1、困難 0.75、挑戰 0.5），這裡照同樣的順序乘（float 轉 double，和遊戲一樣）。
        /// 不模擬上限 ±200：到頂時照樣寫（換了照樣收走信物，只是聲望加不上去）。
        /// 兩個都是遊戲公開的靜態成員（Rev13、Rev16 都有），直接呼叫、不用反射。
        /// 兩個都會碰 PlayerStore.Instance：還沒有 PlayerStore（主選單）時不呼叫、回傳 25，不讓它順手建一個新的
        /// （呼叫端只在交易所讀得到時才用到這裡，正常不會走到）。讀不到（難度是 null、丟例外）時回傳 25，log 記一次。
        /// Difficulty、DifficultyRules 是一般的 C# 類別（不是 Unity 物件），照一般的 null 判斷。
        /// </summary>
        internal static double BmRepEach()
        {
            if (!PlayerStore.HasInstance) return BmRepBase;
            try
            {
                var difficulty = Difficulty.Current;
                var rules = difficulty != null ? difficulty.rules : null;
                if (rules == null)
                {
                    WarnBmRep("讀不到這場遊戲的難度");
                    return BmRepBase;
                }
                double each = BmRepBase;
                if (StartingPerk.IsBlabbermouth()) each *= 0.5;
                return each * (double)rules.reputationGainMultiplier;
            }
            catch (Exception e)
            {
                WarnBmRep($"{e.GetType().Name}：{e.Message}");
                return BmRepBase;
            }
        }

        static void WarnBmRep(string why)
        {
            if (_bmRepWarned) return;
            _bmRepWarned = true;
            try { ExchangePreviewMod.Log.Warning($"讀難度或開局特性出錯，拾荒者信物的黑市聲望照普通難度的 +25 寫（只記這一次）：{why}"); }
            catch { }
        }

        /// <summary>遊戲字串表的物品名稱（目前語言；中文是簡中，畫面上由繁中 mod 轉成繁體）。讀不到就用 id。</summary>
        internal static string Item(string id)
        {
            var key = $"item_{id}_name";
            return Loc(key, () => LocHelper.GetLocalizedItem(key), id);
        }

        internal static string UI(string key, string fallback) => Loc(key, () => LocHelper.GetLocalizedUI(key), fallback);

        internal static string Mechanic(string key, string fallback) => Loc(key, () => LocHelper.GetLocalizedMechanic(key), fallback);

        internal static string RepPerk(string key, string fallback) => Loc(key, () => LocHelper.GetLocalizedRepPerkTable(key), fallback);

        static string Loc(string key, Func<string> get, string fallback)
        {
            try
            {
                var t = get();
                // 找不到 key 時遊戲可能回傳空字串或 key 本身
                return string.IsNullOrEmpty(t) || t == key ? fallback : t;
            }
            catch { return fallback; }
        }

        /// <summary>
        /// 模擬今晚：交易所沒解鎖或被禁用時不交換（PlayerStore.HandleJanitorial 跳過 HandleExchange），
        /// 只算清潔服務會清掉哪些。nightly 是 ReadNightlyTrades 讀到的地下交易所加次的次數（null＝它沒跑，照原版）。
        /// 交換的規則照這一版遊戲（Rules101：101 起可以用駭客門卡付；CommandWildcard：101 兩輪、指揮當萬用，102 起一輪、沒有萬用）。
        /// 提示、紙條、結束一天的提醒、除錯 log 都走這裡。
        /// </summary>
        internal static SimResult Run(ExchangeState st, List<SimItem> items, Strings s, NightlyTrades nightly, bool text = true) =>
            ExchangeSim.Run(items, st.Ready && st.Unlocked && !st.Distrusted ? Barters(s, text) : new List<SimBarter>(), nightly, Rules101, CommandWildcard);

        /// <summary>模擬今晚的交換（除錯 log、提醒用；加次 mod 的次數這裡讀）。取不到垃圾桶回傳 null。</summary>
        internal static SimResult Simulate(ExchangeState st, Strings s, out List<SimItem> items)
        {
            items = null;
            var trash = TrashItems();
            if (trash == null) return null;
            items = ToSims(trash, true);
            return Run(st, items, s, ReadNightlyTrades());
        }

        // ── 遊戲 101、102 的交換規則（駭客門卡、兩輪與指揮萬用） ──

        /// <summary>遊戲的 ExchangeBarter.TryAccept(bool)（101 起才有）；找不到是 null。</summary>
        static MethodInfo _tryAccept;
        /// <summary>找過了沒（不管找到沒有都只找一次）。</summary>
        static bool _rulesChecked;
        /// <summary>找不到的原因（InitRules 記進 log 用）。</summary>
        static string _rulesWhy = "";

        /// <summary>
        /// 遊戲的 ExchangeBarter.TryAccept(bool)：101 起交易所用它交換（101 跑兩輪、102 一輪）。
        /// Rev13 沒有，回傳 null。夜間報告的攔截（Patches.cs 的 TryAcceptPatch）在 Prepare／TargetMethod 用它：
        /// [HarmonyPatch] 屬性寫死方法名的話，Rev13 上 PatchAll 找不到目標、整個 mod 不能啟用；程式裡也不能直接呼叫它
        /// （Mono 編譯到含它的方法就丟 MissingMethodException）。PatchAll 在 Init 之前，所以第一次用到時才找。
        /// </summary>
        internal static MethodInfo TryAcceptMethod
        {
            get
            {
                FindTryAccept();
                return _tryAccept;
            }
        }

        /// <summary>這一版遊戲照 101 起的規則交換（有 TryAccept(bool)）；Rev13 是 false。模擬與夜間報告照這個分。</summary>
        internal static bool Rules101 => TryAcceptMethod != null;

        /// <summary>遊戲 102-Rev1 的 GAME_VERSION：從這版起交易所只跑一輪，指揮的門禁不能代替別種鑰匙卡。</summary>
        const string NoWildcardVersion = "1.0.2.1";
        static bool _commandWildcard;
        /// <summary>看過版本了沒（只看一次：遊戲執行中版本不會變）。</summary>
        static bool _wildcardChecked;
        /// <summary>看版本出的錯（InitRules 記進 log 用）；沒出錯是 null。</summary>
        static string _wildcardWhy;

        /// <summary>
        /// 指揮的門禁在這一版遊戲能不能代替別種鑰匙卡：101 可以（第二輪，兩輪的第二輪就是為了它），102-Rev1 起不行、也只剩一輪；
        /// Rev13 沒有駭客門卡，是 false（模擬不看）。
        /// 只能看版本：102 的 TryAccept(bool)、FindPayment(bool) 簽名都沒變，只是不再理會 allowCommandWildcard。
        /// 看版本用官方的 ModHelper.IsGameVersionAtLeast（100-Rev14 起就有，101、102 都有）；讀不到時當成不行：
        /// 以後的遊戲拿掉這個方法才會讀不到，那時一定是 102 以後，而且少報一筆成交比多報好（多報的話，玩家照提示放的卡會被清掉）。
        /// </summary>
        internal static bool CommandWildcard
        {
            get
            {
                if (!_wildcardChecked)
                {
                    _wildcardChecked = true;
                    // Rev13 沒有 IsGameVersionAtLeast，也用不到：不叫
                    if (Rules101)
                    {
                        try { _commandWildcard = !IsNoWildcardVersion(); }
                        catch (Exception e)
                        {
                            _commandWildcard = false;
                            _wildcardWhy = $"{e.GetType().Name}：{e.Message}";
                        }
                    }
                }
                return _commandWildcard;
            }
        }

        /// <summary>
        /// 只包一個遊戲 API 的呼叫。NoInlining：API 不見時，Mono 是在編譯含有那個呼叫的方法時丟 MissingMethodException，
        /// 單獨一個方法、不併進 CommandWildcard，例外才會落在它的 try 裡面。
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool IsNoWildcardVersion() => ModHelper.IsGameVersionAtLeast(NoWildcardVersion);

        /// <summary>log 用的遊戲版本，NoInlining 的原因同 IsNoWildcardVersion。</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static string GameVersion() => ModHelper.GetGameVersion();

        /// <summary>
        /// 找遊戲的 TryAccept（只找一次，不丟例外）。寫法照 InitKeptRule：AccessTools.Method 帶參數型別（以後加多載不會丟
        /// AmbiguousMatchException），typeof 指向遊戲自己的型別，官方掃描直接放行；確認是 instance、回傳 bool 才算數。
        /// 這裡不寫 log：PatchAll（Init 之前）就會用到，那時 log 還沒接上。
        /// </summary>
        static void FindTryAccept()
        {
            if (_rulesChecked) return;
            _rulesChecked = true;
            try
            {
                var m = AccessTools.Method(typeof(ExchangeBarter), "TryAccept", new[] { typeof(bool) });
                if (m == null) _rulesWhy = "沒有 ExchangeBarter.TryAccept(bool)";
                else if (m.IsStatic || m.ReturnType != typeof(bool)) _rulesWhy = $"ExchangeBarter.TryAccept 的簽名不同（static={m.IsStatic}，回傳 {m.ReturnType.Name}）";
                else _tryAccept = m;
            }
            catch (Exception e)
            {
                _tryAccept = null;
                _rulesWhy = $"{e.GetType().Name}：{e.Message}";
            }
        }

        /// <summary>在 log 記一行這一版遊戲照哪套交換規則（ExchangePreviewMod.Init 呼叫；實機測試看 Player.log 就知道）。</summary>
        internal static void InitRules()
        {
            FindTryAccept();
            try
            {
                if (_tryAccept == null)
                {
                    ExchangePreviewMod.Log.Msg($"交換規則：每筆一次（{_rulesWhy}，照 100 的 ExchangeBarter.Accept）");
                    return;
                }
                bool wildcard = CommandWildcard;
                string version;
                try { version = GameVersion(); }
                catch { version = "讀不到"; }
                ExchangePreviewMod.Log.Msg($"交換規則（遊戲版本 {version}）：鑰匙卡條件可以用駭客門卡的次數付；" +
                    (wildcard ? "101 的兩輪，第二輪指揮的門禁可以代替別種鑰匙卡" : "102 起的一輪，指揮的門禁不能代替別種鑰匙卡"));
                if (_wildcardWhy != null) ExchangePreviewMod.Log.Warning($"看遊戲版本出錯，照 102 的規則算：{_wildcardWhy}");
            }
            catch { }
        }

        /// <summary>
        /// 門禁 id 給玩家看的短名稱（垃圾桶提示的成交行，PreviewInput.LockName）：門禁 → 對應的鑰匙卡（ExchangeSim.KeycardOfLock）
        /// → 遊戲目前語言的物品名稱 → 最後一對括號裡的字（PreviewText.LockShortName，例如「醫療」）；名稱沒有括號（俄文）時用完整的名稱。
        /// 不認得的門禁寫門禁 id 本身。
        /// </summary>
        internal static string LockName(string lockId)
        {
            var keycard = ExchangeSim.KeycardOfLock(lockId);
            return keycard == null ? lockId ?? "?" : PreviewText.LockShortName(Item(keycard));
        }

        /// <summary>
        /// 夜間報告的除錯 log（[實際]）用，遊戲 101 起：這筆這次付款會收走什麼。真物品一件一個名稱（Stackable Keycards 的一疊照用掉的張數），
        /// 後面接駭客門卡扣的次數，寫成提示同樣的「卡名[扣門禁]」（PreviewText.HackedParts）。
        /// 不用遊戲的 GetRequiredItems：它不看駭客門卡，Stackable Keycards 1.0.9 起也不再改它，一疊只回傳一件；
        /// 不反射遊戲的 FindPayment／Payment（Rev13 沒有），照模擬的 ExchangeSim.FindPayment 從目前的垃圾桶算。
        /// 遊戲的卡上已經扣掉這晚前面成交的次數，所以不用另外記已扣的。
        /// wildcard 是遊戲傳給 TryAccept 的 allowCommandWildcard；Accept（別的 mod 直接叫的）是 null，101 的 Accept 裡面傳 true。
        /// 102 起遊戲不理會這個參數，一律當成 false。垃圾桶讀不到、付不出來時回傳空的清單（付不出來就不會成交，這筆會被丟掉）。
        /// </summary>
        internal static List<string> PaidNames(ExchangeBarter barter, bool? wildcard, Strings s)
        {
            var result = new List<string>();
            var trash = TrashItems();
            if (trash == null) return result;
            var pay = ExchangeSim.FindPayment(ToSimBarter(barter, s, false, false), ToSims(trash, true), CommandWildcard && (wildcard ?? true), null,
                out _, out bool complete);
            if (!complete) return result;
            foreach (var x in pay.Items) result.Add(x.Name);
            result.AddRange(PreviewText.HackedParts(s, pay.Charges, LockName));
            return result;
        }

        // ── 地下交易所加次 ──

        /// <summary>它的兩個設定的 key（它 1.3.4 的 General 段）。</summary>
        const string NightlyRegularKey = "RegularTradesPerNight", NightlyPromoKey = "TradesPerNight";
        /// <summary>上次記進 log 的規則（「off」＝它沒跑；一開始當成沒跑，沒裝它的玩家不記）。</summary>
        static string _nightlyLogged = "off";
        /// <summary>讀它的設定出過問題了沒：警告只記一次（提示每 0.5 秒重讀，不擋會洗版）。</summary>
        static bool _nightlyWarned;

        /// <summary>
        /// 地下交易所加次這次有跑時，回傳它現在的每晚次數；沒跑回傳 null（照原版）。每次算都重讀：
        /// 玩家在 mod 設定視窗改了，下次滑鼠移上去就照新的。次數用遊戲公開的 ModConfig.Find(它的 ID).Get(key).BoxedValue
        /// （它用 ModConfig.For 定義成 int；不用反射），照它讀的時候一樣夾在 1～20。讀不到（還沒定義、型別不對、丟例外）時
        /// 那個值用它的預設（常駐 1、促銷 3）照它的規則算，log 記一次警告。偵測到它、或次數變了，log 記一行照什麼算。
        /// </summary>
        internal static NightlyTrades ReadNightlyTrades()
        {
            if (!GameState.NightlyTradesLoaded())
            {
                LogNightly("off", "地下交易所加次沒有在跑：交換照原版算");
                return null;
            }
            ModConfig cfg = null;
            string why = null;
            try { cfg = ModConfig.Find(GameState.NightlyTradesModId); }
            catch (Exception e) { why = $"{e.GetType().Name}：{e.Message}"; }
            if (cfg == null && why == null) why = "找不到它的設定";
            var r = new NightlyTrades
            {
                Regular = ReadCount(cfg, NightlyRegularKey, NightlyTrades.DefaultRegular, ref why),
                Promo = ReadCount(cfg, NightlyPromoKey, NightlyTrades.DefaultPromo, ref why),
            };
            if (why != null && !_nightlyWarned)
            {
                _nightlyWarned = true;
                try { ExchangePreviewMod.Log.Warning($"讀地下交易所加次的設定出問題，讀不到的照它的預設（常駐 {NightlyTrades.DefaultRegular}、促銷 {NightlyTrades.DefaultPromo}）算（只記這一次）：{why}"); }
                catch { }
            }
            LogNightly(r.ToString(), $"地下交易所加次有在跑：照它的順序與次數算（常駐每筆每晚 {r.Regular} 次、促銷 {r.Promo} 次）");
            return r;
        }

        /// <summary>讀一個次數：讀不到用 def、原因接到 why（只留第一個）。ModConfig 與 ConfigEntry 是一般的 C# 類別（不是 Unity 物件），照一般的 null 判斷。</summary>
        static int ReadCount(ModConfig cfg, string key, int def, ref string why)
        {
            if (cfg == null) return def;
            try
            {
                var e = cfg.Get(key);
                if (e == null) { why ??= $"沒有 {key}"; return def; }
                var v = e.BoxedValue;
                if (v is int n) return NightlyTrades.Clamp(n);
                why ??= $"{key} 的型別是 {(v == null ? "null" : v.GetType().Name)}，不是 int";
            }
            catch (Exception ex) { why ??= $"讀 {key}：{ex.GetType().Name}：{ex.Message}"; }
            return def;
        }

        /// <summary>規則和上次記的不一樣才記一行。</summary>
        static void LogNightly(string key, string text)
        {
            if (key == _nightlyLogged) return;
            _nightlyLogged = key;
            try { ExchangePreviewMod.Log.Msg(text); }
            catch { }
        }
    }
}
