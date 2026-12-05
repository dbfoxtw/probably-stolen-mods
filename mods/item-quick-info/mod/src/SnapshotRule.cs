namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 全店快照（StoreSnapshot）為什麼重建。照判斷的順序排（SnapshotRule.RebuildReason 第一個成立的就是它）；
    /// 效能 log 的全店那段照這個順序列次數。加種類時 Period.ScanReasonCount 跟著改、PerfLog.ScanReasonName 補名稱。
    /// </summary>
    enum ScanReason
    {
        /// <summary>還沒有快照：剛換場景、剛啟動。</summary>
        First,
        /// <summary>物品進出儲存區（攔截的計數）和快照建的時候不一樣。</summary>
        ItemsMoved,
        /// <summary>快照建好之後，會一次改變很多店裡狀態的遊戲事件（ModHook）來過。</summary>
        GameEvent,
        /// <summary>快照建好之後，有在儲存區裡的物品擁有權真的變了（攔 GeneralHelper.SetItemOwned 的計數；買賣、偷來的東西）。</summary>
        Ownership,
        /// <summary>電力服務的解鎖或勾選和快照建的時候不一樣（快照記下 StoreService.GetPowerService 的 unlocked、isUsing，用的時候比）。</summary>
        PowerService,
        /// <summary>快照建好之後反應爐升級樹選了節點、或反應爐升級過（攔 ReactorUpgradeGraph.Spend、ReactorHelper.Upgrade 的計數）。</summary>
        Reactor,
        /// <summary>
        /// 快照建好之後有在儲存區裡的活魚變成死魚（攔 AquacultureHelper.OnFishDead 的計數）：白天用刀殺電鰻只改標記、沒有物品進出。
        /// 另開一種、不併進別的（Claude 定的）：只影響除錯的 log，分得出是殺魚觸發的。
        /// </summary>
        FishDeath,
        /// <summary>快照建好已經 SnapshotRule.MaxAge 秒：保險的上限，抓還是攔不到的變化。</summary>
        TooOld,
    }

    /// <summary>
    /// 全店快照要不要重建、箱子那兩段要不要另外更新。不碰 Unity：StoreSnapshot 把現在的狀態餵進來，離線測試測每個原因與先後。
    /// </summary>
    static class SnapshotRule
    {
        /// <summary>
        /// 快照最多用幾秒（Time.unscaledTime）。決定 410 起攔齊了會改變全店資料的變化（物品進出、遊戲事件、擁有權、電力服務、反應爐升級；加魚死亡），
        /// 這個只是保險的上限（時是 2 秒）；log 的原因名稱「超過 10 秒」跟著它（離線測試核對）。
        /// </summary>
        internal const float MaxAge = 10f;

        /// <summary>
        /// 箱子上的圖示最多晚幾秒：箱子裡的機器只改 tag 的變化（倒水、拿成品）攔不齊，
        /// 快照的「全店機器的狀態」與「箱子」兩段超過這麼久就另外重算一次（只在那一輪要用箱子時）。
        /// </summary>
        internal const float BoxMaxAge = 2f;

        /// <summary>
        /// 要不要重建、為什麼：照 第一次 → 物品變動 → 遊戲事件 → 擁有權 → 電力服務 → 反應爐升級 → 魚死亡→ 超過上限 的順序，第一個成立的就是原因；
        /// 都不成立回 null（用現在這份）。age 是快照建好幾秒了（沒有快照時不看），剛好等於 maxAge 也算超過。
        /// 攔得到的變化排在前面（原本的順序接著加），上限排最後：它只是保險。
        /// </summary>
        internal static ScanReason? RebuildReason(bool hasSnapshot, bool movesChanged, bool eventSeen, bool ownedChanged, bool powerChanged,
                                                  bool reactorChanged, bool fishDied, float age, float maxAge)
        {
            if (!hasSnapshot) return ScanReason.First;
            if (movesChanged) return ScanReason.ItemsMoved;
            if (eventSeen) return ScanReason.GameEvent;
            if (ownedChanged) return ScanReason.Ownership;
            if (powerChanged) return ScanReason.PowerService;
            if (reactorChanged) return ScanReason.Reactor;
            if (fishDied) return ScanReason.FishDeath;
            if (age >= maxAge) return ScanReason.TooOld;
            return null;
        }

        /// <summary>
        /// 箱子那兩段要不要另外更新：快照照設定沒建那兩段（hasBoxes 是 false：建的時候畫不出箱子的圖示，之後設定改了）一定要；
        /// 不然看那兩段建好（或上次更新）幾秒了，剛好等於 maxAge 也算。呼叫端只在這一輪要用箱子、快照不用重建時問。
        /// </summary>
        internal static bool BoxesStale(bool hasBoxes, float boxAge, float maxAge) => !hasBoxes || boxAge >= maxAge;

        /// <summary>
        /// 電力服務變了沒：快照建的時候讀到了（known）、現在也讀得到（readNow），而且解鎖或勾選不一樣。
        /// 任何一邊讀不到都當作沒變（靠 10 秒的上限）。
        /// </summary>
        internal static bool PowerChanged(bool known, bool unlocked, bool isUsing, bool readNow, bool unlockedNow, bool isUsingNow) =>
            known && readNow && (unlocked != unlockedNow || isUsing != isUsingNow);

        /// <summary>
        /// 擁有權的攔截要不要算一次變化（GeneralHelper.SetItemOwned 的 prefix）：物品在儲存區裡（inInventory），而且狀態真的會變
        /// （現在的 IS_OWNED_TAG 和要設的不一樣）。新建的物品、選單選項也會叫 SetItemOwned，那些不在儲存區裡，不算。
        /// </summary>
        internal static bool CountsOwnership(bool inInventory, bool ownedNow, bool own) => inInventory && ownedNow != own;

        /// <summary>
        /// 魚死亡的攔截要不要算一次變化（AquacultureHelper.OnFishDead 的 prefix）：物品在儲存區裡（inInventory），而且呼叫前還沒死
        /// （沒有 FISH_IS_DEAD_TAG；遊戲自己也只在還沒死時改）。已經死了的（遊戲不會改什麼）、不在儲存區裡的不算。
        /// </summary>
        internal static bool CountsFishDeath(bool inInventory, bool deadNow) => inInventory && !deadNow;

        /// <summary>
        /// 除錯模式在遊戲事件觸發時寫的一行（下面那條；StoreSnapshot.Seen）：「遊戲事件 OnShutterOpenedLate：下次用到全店時重建快照」。
        /// 買網路升級寫出升級的 id（「遊戲事件 OnNetworkUpgradeUnlocked（升級 power_hijack）：…」）；快照建好之後已經有物品進出（movedSince）時
        /// 接「（之後也有物品進出）」：那時下一次重建的原因會記成「物品變動」，看這行才知道事件也來過。
        /// </summary>
        internal static string EventLine(string name, string upgrade, bool movedSince)
        {
            string id = upgrade != null ? $"（升級 {upgrade}）" : "";
            string moved = movedSince ? "（之後也有物品進出）" : "";
            return $"遊戲事件 {name}{id}：下次用到全店時重建快照{moved}";
        }
    }
}
