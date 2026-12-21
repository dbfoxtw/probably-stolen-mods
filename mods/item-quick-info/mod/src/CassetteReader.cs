using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 從遊戲讀音樂卡帶（1.8.0 第 ② 段）：認卡帶（identifier＋CASSETTE_TAG）、
    /// 曲名照語言取遊戲的字（快取）、全店自己的卡帶（全店快照第一次問「已有」時數，StoreScan.HasCassette）。
    /// 不碰 Unity 的那一半（identifier 的對照、「已有」的算法、資訊框的行）在 CassetteRules。
    /// GameItem、HashSet 是一般的 C# 物件，可以用 ?. 與 ??=；EmporiumEntry 是 Unity 物件，照 == null 判斷。
    /// </summary>
    static class CassetteReader
    {
        /// <summary>遊戲認卡帶的 tag（CassetteHelper.CASSETTE_TAG，Rev16 與 Rev13 一樣）。</summary>
        const string CassetteTag = "CASSETTE_TAG";

        /// <summary>
        /// 這個物品是遊戲認得的哪一首、哪個狀態的卡帶（CassetteRules.TryParse 照 identifier 查表；identifier 對了還要有 CASSETTE_TAG，
        /// 別的 mod 同名的物品不算）。認不得的卡帶回 false（不猜，主線定的）。不配置。
        /// </summary>
        internal static bool TryRead(GameItem item, out int track, out CassetteCondition condition)
        {
            track = 0;
            condition = CassetteCondition.Pristine;
            return item != null && CassetteRules.TryParse(item.identifier, out track, out condition) && item.IsTag(CassetteTag);
        }

        /// <summary>曲名的快取（第 i 首在 i；0 號不用）與建的時候的遊戲語言。</summary>
        static string[] _names;
        static string _namesCode;

        /// <summary>
        /// 第幾首的曲名（遊戲的字，照語言快取，資訊框每 0.25 秒都問）：照遊戲 MiscItemDirectory 的取法，第一張專輯用 GetLocalizedItem，
        /// 第二張（8～14）用 GetLocalizedOrDefault、拿不到時是英文（遊戲給的預設字）。中文時繁中 mod 會把畫出來的字轉成繁體（資訊框與設定說明都經過它），這裡不用分。
        /// 取到的是 key 本身（字串表還沒載入）、空的或出錯時這一次用英文（CassetteRules.TrackFallback）、不存，下一輪再取（照 FishReader.StatusText）。
        /// 範圍外回 null。「顯示音樂卡帶的曲名」說明的例子也從這裡拿（ItemQuickInfoMod.Init 交給 Tips.TrackExample）。
        /// </summary>
        internal static string TrackName(int track)
        {
            string key = CassetteRules.TrackKey(track);
            if (key == null) return null;
            string code = GameState.LocaleCode();
            if (_names == null || !string.Equals(code, _namesCode, StringComparison.Ordinal))
            {
                _names = new string[CassetteRules.TrackCount + 1];
                _namesCode = code;
            }
            if (_names[track] != null) return _names[track];
            string name = null;
            try
            {
                name = track >= CassetteRules.SecondAlbumFirst
                    ? LocHelper.GetLocalizedOrDefault("Item", key, CassetteRules.TrackFallback(track))
                    : LocHelper.GetLocalizedItem(key);
            }
            catch (Exception e) { ItemQuickInfoMod.LogOnce("取遊戲的曲名", e); }
            if (string.IsNullOrEmpty(name) || string.Equals(name, key, StringComparison.Ordinal)) return CassetteRules.TrackFallback(track);
            if (code != null) _names[track] = name;
            return name;
        }

        /// <summary>
        /// 數店裡自己的卡帶（全店快照的清單 PlayerStore.FindAllItem 加上卡帶播放器 EmporiumEntry.cassettePlayer 的兩格；快照的清單不含播放器）。
        /// 兩邊都只收自己的（GeneralHelper.IsItemOwned；播放器的兩格本來就只收自己的卡帶）、遊戲認得的卡帶（TryRead），同一個物品只算一次；
        /// 鎖在箱子裡的不算（CassetteCollection.TryAdd）。
        /// 清單裡垃圾桶底下今晚會被清掉的不算（2026-12-06 審查後加：TrashedItems；快照的清單本身不動，其他用途照舊）。
        /// 垃圾場藏匿處停放的（parked：StoreScan.ParkedItems，HiddenStashHelper.GetParkedItems）也算：遊戲判斷店裡有沒有時
        /// （不再賣進階化學手冊這些）與 101-Rev3 起自己的卡帶「已有」（CassetteHelper.GetOwnedCassetteIds）都加這一份自己的。條件和清單那份一樣（TryAdd）；
        /// 停放區沒有垃圾桶，不用扣垃圾桶的。人在垃圾場時藏匿處擺在地上、在全店清單裡，停放區是空的。
        /// 不在店鋪畫面（沒有 EmporiumEntry）時只有清單那一份（照理是空的）。全店快照第一次問到才叫（StoreScan.HasCassette），跟著快照一起丟。
        /// 出錯由呼叫端接住。
        /// </summary>
        internal static CassetteCollection Collect(List<GameItem> store, List<GameItem> parked)
        {
            var c = new CassetteCollection();
            var entry = EmporiumEntry.Instance;
            if (store != null)
            {
                var trashed = entry != null ? TrashedItems(entry) : null;
                foreach (var item in store)
                    if (trashed == null || !trashed.Contains(item)) c.TryAdd(item);
            }
            if (parked != null)
                foreach (var item in parked) c.TryAdd(item);
            if (entry != null)
            {
                var player = entry.cassettePlayer;
                if (player != null)
                    foreach (var item in player.FindAllChildItems()) c.TryAdd(item);
            }
            return c;
        }

        /// <summary>夾層（遊戲 PlayerStore.IsKeptInTrash 認的 identifier；垃圾桶裡它本身與裡面的東西每晚不清）。</summary>
        const string SmugglerBayMod = "smuggler_bay_mod";

        /// <summary>
        /// 垃圾桶底下今晚會被清掉的物品（2026-12-06 審查後加；算法在 CassetteRules.Trashed）：照遊戲 PlayerStore.ClearTrash，
        /// 從 EmporiumEntry.trashcan 往下找全部的物品（同一個 GraphUtils.FindAllChildrenType；全店清單是從裝它的 trashInvWindow 找的），扣掉夾層裡的。
        /// 1.12.0 起只有清潔服務今晚會清垃圾桶才扣（CassetteRules.ClearsTrashTonight；遊戲夜裡只從 PlayerStore.HandleJanitorial 清，
        /// 服務沒解鎖時直接回去、沒勾時只加髒亂度，兩個都成立（StoreService.IsActive）才 ClearTrash）：以前一律扣，沒請清潔服務的玩家
        /// 丟進垃圾桶的卡帶、晶片還在店裡，「已有」卻不算（照晶片助手 1.1.0 的 RecipeCheck.TrashedItems 修）。
        /// 卡帶的「已有」（Collect）與印表機晶片的「已有」（FirearmReader.CollectChips）都用這裡，一份快照各叫一次。
        /// 回 null＝一件都不扣（照舊全部都算）：清潔服務今晚不清、讀不到清潔服務（找不到、遊戲拿掉了用到的成員，JanitorActive）、拿不到垃圾桶、出錯（LogOnce）。
        /// </summary>
        internal static HashSet<GameItem> TrashedItems(EmporiumEntry entry)
        {
            try
            {
                if (!CassetteRules.ClearsTrashTonight(JanitorActive())) return null;
                var trashcan = entry.trashcan;
                if (trashcan == null) return null;
                return CassetteRules.Trashed(GraphUtils.FindAllChildrenType<GameItem>(trashcan),
                    x => x.IsID(SmugglerBayMod), x => GraphUtils.FindAllChildrenType<GameItem>(x));
            }
            catch (Exception e)
            {
                ItemQuickInfoMod.LogOnce("找垃圾桶裡的物品", e);
                return null;
            }
        }

        /// <summary>讀清潔服務出錯過（遊戲拿掉了用到的成員）：之後不再叫，一律當作讀不到（不扣垃圾桶）。</summary>
        static bool _janitorFailed;

        /// <summary>
        /// 清潔服務今晚會不會清垃圾桶（StoreService.GetJanitorialService().IsActive()：解鎖了、打烊時的服務畫面也勾了）；讀不到回 null（CassetteRules.ClearsTrashTonight 當作不清）。
        /// 遊戲的呼叫放在不內聯的 GameJanitorActive：遊戲以後拿掉或改了 GetJanitorialService、IsActive（MissingMethodException）、整個 StoreService
        /// （TypeLoadException）時，JIT 編那個方法才丟，丟在這裡的 try 裡接得到（寫在同一個方法裡的話 JIT 編這個方法時就丟、try 接不到；
        /// MachineRules.GameAmmoSpeed 同一件事）。出錯記一次 log、之後不再叫。
        /// </summary>
        static bool? JanitorActive()
        {
            if (_janitorFailed) return null;
            try { return GameJanitorActive(); }
            catch (Exception e)
            {
                _janitorFailed = true;
                ItemQuickInfoMod.LogOnce("讀清潔服務（之後「已有」不扣垃圾桶裡的）", e);
                return null;
            }
        }

        /// <summary>
        /// 遊戲的清潔服務今晚啟用嗎（StoreService.GetJanitorialService：在 PlayerStore.Instance.storeService 照 id 找，店鋪畫面時已經建好；找不到回 null）。
        /// 只准 JanitorActive 叫它（理由見那裡）。StoreService 是一般的 C# 物件（不是 Unity 物件），照一般的 null 判斷。
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool? GameJanitorActive()
        {
            var service = StoreService.GetJanitorialService();
            return service == null ? (bool?)null : service.IsActive();
        }
    }

    /// <summary>
    /// 店裡自己的卡帶（CassetteReader.Collect 建）：每首、每種狀態的卷數（CassetteCounts）與算進去的是哪幾個物品（同一個物品只算一次：
    /// 全店清單和播放器的兩格可能重複）。
    /// </summary>
    sealed class CassetteCollection
    {
        internal readonly CassetteCounts Counts = new CassetteCounts();
        readonly HashSet<GameItem> _items = new HashSet<GameItem>();

        /// <summary>
        /// 是遊戲認得的、自己的卡帶就算一卷（同一個物品只算一次）。**鎖在箱子裡的不算**：沒開的戰利品箱
        /// （客人在櫃台上賣的；證物箱 PreBuiltItemHelper.FillEvidence 基礎 15%、服務箱 FillService 基礎 20%（都乘上箱子的幸運倍率，LuckRoll）放一卷損壞的卡帶）裡的東西有 ITEM_BEHIND_LOCK_TAG。
        /// 鎖著的箱子裡有什麼，玩家最多用遊戲的 X 光掃描器看到黑色的輪廓（名稱一律「Scanned Item」，看不出是哪一首、什麼狀態），算進去的話，客人賣同一首時的「已有」等於透露箱子的內容；
        /// 沒掃描過的箱子開箱時遊戲還可能整箱重抽
        /// （TryRefillForBetterLuck），那卷不一定留得下來。遊戲自己算價值、賣出檢查、找電流轉換器也都跳過這個標記
        /// （StoreScan.HasOwnConverter 照做）。用普通鑰匙卡開鎖會用掉那張卡（LockHelper.TryOpenLock 先 key.Destroy() → Expel，經過物品進出的攔截），
        /// 同一幀拿掉標記，下一輪重建快照就算進去；駭客空白門卡（HackedKeycardHelper.UseOnLock）只扣卡上的次數、改 tag，
        /// LockHelper.UnlockContainer 的 DisableChildBehindLock 也只改 tag，不經過物品進出，要等快照過了上限才算進去（最多晚 10 秒）。
        /// </summary>
        internal void TryAdd(GameItem item)
        {
            if (item == null || !CassetteReader.TryRead(item, out int track, out var condition) || item.IsTag(BehindLockTag)
                || !GeneralHelper.IsItemOwned(item)) return;
            if (_items.Add(item)) Counts.Add(track, condition);
        }

        /// <summary>鎖在箱子裡的物品（遊戲 LockHelper.ITEM_BEHIND_LOCK_TAG，Rev16 與 Rev13 一樣；StoreScan 找轉換器用同一個字）。</summary>
        const string BehindLockTag = "ITEM_BEHIND_LOCK_TAG";

        /// <summary>
        /// 店裡有沒有同一首算「已有」（CassetteRules.StoreHas）：只問客人賣的卡帶（CassetteRules.AsksHaveOne），它不在這份裡，不用扣掉自己。
        /// </summary>
        internal bool Has(int track, CassetteCondition condition, CassetteHaveMode mode) => CassetteRules.StoreHas(Counts, track, condition, mode);

        /// <summary>一共幾卷（除錯用）。</summary>
        internal int Total => Counts.Total;
    }
}
