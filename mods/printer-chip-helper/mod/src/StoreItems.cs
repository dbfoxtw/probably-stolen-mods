using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProbablyStolenPrinterChipHelper
{
    /// <summary>
    /// 店裡自己的物品（「已有這個配方」與「店裡已有幾個產物」共用的一份）：全店清單（PlayerStore.FindAllItem：店裡各區往下找
    /// 全部的物品、只留自己的；3D 印表機的晶片格是印表機底下的格子，插著的晶片也在裡面），扣掉垃圾桶今晚會清掉的（TrashedItems），
    /// 加上垃圾場藏匿處停放的（HiddenStashHelper.GetParkedItems）；兩份都跳過鎖著的箱子裡的、不是自己的。
    /// 收一次要走全店、新建好幾個清單（約 3600 個物品的店 3.4 ms，評估報告「店裡有幾個產物」），所以結果留 1 秒；
    /// 每次重收 Version 加一，用這份清單算東西的人（RecipeCheck.RecipeSet、ProductStock 的數量）照版本號決定要不要重算。
    /// 不攔截物品進出：代價是數字最多晚 1 秒。過期後 Runner 每幀的 Tick 放掉清單，不留遊戲物件的參照。
    /// </summary>
    static class StoreItems
    {
        /// <summary>
        /// 自己的物品（遊戲 GeneralHelper.IsItemOwned 就是看這個 tag）。直接看 tag、不叫 GeneralHelper：和 RecipeCheck 的第一段同一個判斷，
        /// 停放區的物品不一定是自己的（全店清單本來就只留自己的，兩邊一起判斷）。
        /// </summary>
        const string OwnedTag = "IS_OWNED_TAG";
        /// <summary>沒開的戰利品箱裡的東西：算進去等於透露箱子內容（物品速覽理由），遊戲自己算價值也跳過。</summary>
        const string BehindLockTag = "ITEM_BEHIND_LOCK_TAG";
        /// <summary>夾層（遊戲 PlayerStore.IsKeptInTrash 認的 identifier；垃圾桶裡它本身與它底下的東西每晚不清）。</summary>
        const string SmugglerBayMod = "smuggler_bay_mod";
        /// <summary>
        /// 收集的結果留多久（秒，Time.unscaledTime）：提示框每幀重組，FindAllItem 每次走全店、新建好幾個清單，不能每幀叫。
        /// 一秒內店裡的物品變了（買進、丟掉）最多晚一秒跟上；要用時才收，過期才重收。
        /// </summary>
        const float CacheSeconds = 1f;

        /// <summary>上次收集的結果；null＝還沒收、上次收的時候出錯（一秒後再試）、或過期後被 Tick 放掉了。</summary>
        static List<GameItem> _items;
        /// <summary>上次收集的時間（Time.unscaledTime）；還沒收過時是負無限大，第一次一定收。</summary>
        static float _collectedAt = float.NegativeInfinity;
        /// <summary>每次收集成功就加一（從 1 開始）：用這份清單算出來的結果照它判斷還能不能用（0＝還沒收過）。</summary>
        internal static int Version { get; private set; }
        /// <summary>除錯 log 上次記的數量與清潔服務的狀態：和這次都一樣就不記，滑鼠停著時不會每秒洗版（花的時間每次都不同，不拿來比）。</summary>
        static int _loggedCount = -1, _loggedSkipped = -1;
        static Janitor _loggedJanitor = (Janitor)(-1);
        /// <summary>「清潔服務啟用、但找不到垃圾桶」的警告記過了沒（只記一次）。</summary>
        static bool _noTrashcanWarned;

        /// <summary>收集時清潔服務的狀態（除錯 log 用，實機測試靠它分辨垃圾桶那一步是哪一種情況）。</summary>
        enum Janitor
        {
            /// <summary>找不到清潔服務、或查的時候出錯：垃圾桶不扣。</summary>
            Unknown,
            /// <summary>沒解鎖或打烊時沒勾：今晚不清垃圾桶，不扣。</summary>
            Inactive,
            /// <summary>啟用中：今晚會清垃圾桶，扣掉會清掉的。</summary>
            Active,
            /// <summary>啟用中，但拿不到垃圾桶（EmporiumEntry.trashcan 是 null）：不扣，記一次警告。</summary>
            NoTrashcan,
        }

        /// <summary>
        /// 這一刻店裡自己的物品：上次收的還沒過一秒就直接用；過期才重收。不在店鋪畫面（沒有 EmporiumEntry、PlayerStore，主選單等）時回 null
        /// （用的人什麼都不寫，也不留結果）。重收之前先記下時間、清掉舊的：收集出錯時（例外往外丟，由呼叫的那一項 LogOnce）一秒內不再試，
        /// 滑鼠停著時不會每幀走全店、每幀丟例外。遊戲拿掉了用到的成員（MissingMemberException、TypeLoadException）時也往外丟，
        /// 由呼叫的那一項關掉自己（「已有這個配方」與「店裡已有幾個」各自判斷）。
        /// 回傳的清單不要改：同一秒內兩邊共用同一份。
        /// </summary>
        internal static List<GameItem> Current()
        {
            var entry = EmporiumEntry.Instance;
            // PlayerStore.Instance 在沒有時會新建一個，先看 HasInstance（主選單等不能替遊戲建）
            if (entry == null || !PlayerStore.HasInstance) return null;
            float now = Time.unscaledTime;
            if (now - _collectedAt < CacheSeconds) return _items;
            _collectedAt = now;
            _items = null;
            double started = Time.realtimeSinceStartupAsDouble;
            var items = Collect(entry, out var janitor, out int skipped);
            _items = items;
            Version++;
            if (PrinterChipHelperMod.Debug && (items.Count != _loggedCount || janitor != _loggedJanitor || skipped != _loggedSkipped))
            {
                _loggedCount = items.Count;
                _loggedJanitor = janitor;
                _loggedSkipped = skipped;
                double ms = (Time.realtimeSinceStartupAsDouble - started) * 1000.0;
                PrinterChipHelperMod.Log.Msg($"店裡的物品：重新收集，自己的 {_loggedCount} 個、花 {ms:0.0} ms；"
                    + $"垃圾桶：{JanitorText(janitor)}，扣掉 {skipped} 個物品");
            }
            return _items;
        }

        /// <summary>
        /// Runner 每幀叫：過期了就放掉清單（不留遊戲物件的參照；離開店鋪畫面後物品被銷毀，清單不會一直抓著它們）。
        /// 只比一次時間，不碰遊戲的東西。下次要用時 Current 照樣重收。
        /// </summary>
        internal static void Tick()
        {
            if (_items != null && Time.unscaledTime - _collectedAt >= CacheSeconds) _items = null;
        }

        static string JanitorText(Janitor janitor)
        {
            switch (janitor)
            {
                case Janitor.Active: return "清潔服務啟用（今晚會清的扣掉）";
                case Janitor.Inactive: return "清潔服務沒啟用（不扣）";
                case Janitor.NoTrashcan: return "清潔服務啟用，但找不到垃圾桶（不扣）";
                default: return "查不到清潔服務（不扣）";
            }
        }

        /// <summary>
        /// 收集（照物品速覽）：全店清單扣掉垃圾桶今晚會清掉的，加上垃圾場藏匿處停放的（離開垃圾場時停到店裡看不到的地方，
        /// 全店清單不含，遊戲判斷「有沒有」時也另外加這份）。停放區沒有垃圾桶，不用扣。人在垃圾場時藏匿處擺在地上，全店清單本來就有，停放區是空的。
        /// janitor、skipped 給除錯 log：清潔服務的狀態、全店清單裡實際扣掉幾個物品。
        /// </summary>
        static List<GameItem> Collect(EmporiumEntry entry, out Janitor janitor, out int skipped)
        {
            janitor = Janitor.Unknown;
            skipped = 0;
            var store = PlayerStore.Instance.FindAllItem();
            var result = new List<GameItem>(store != null ? store.Count : 0);
            if (store != null)
            {
                var trashed = TrashedItems(entry, out janitor);
                foreach (var item in store)
                {
                    if (trashed != null && trashed.Contains(item)) skipped++;
                    else Add(result, item);
                }
            }
            var parked = HiddenStashHelper.GetParkedItems();
            if (parked != null)
                foreach (var item in parked) Add(result, item);
            return result;
        }

        /// <summary>一個物品算不算：自己的、不在鎖著的箱子裡（ITEM_BEHIND_LOCK_TAG）。每種物品都收（晶片、產物、其他），用的人自己挑。</summary>
        static void Add(List<GameItem> list, GameItem item)
        {
            if (item == null || item.IsTag(BehindLockTag) || !item.IsTag(OwnedTag)) return;
            list.Add(item);
        }

        /// <summary>
        /// 垃圾桶底下今晚會被清掉的物品（算法在 ChipRules.Trashed）：照遊戲 PlayerStore.ClearTrash，從 EmporiumEntry.trashcan 往下找全部的物品
        /// （同一個 GraphUtils.FindAllChildrenType；全店清單是從裝它的 trashInvWindow 找的），扣掉夾層本身與它底下的。
        /// 只有清潔服務啟用中（StoreService.IsActive：解鎖了、打烊時的服務畫面也勾了）才扣：遊戲夜裡只從 PlayerStore.HandleJanitorial 清垃圾桶，
        /// 沒解鎖時直接回去、沒勾時只加髒亂度，兩個都成立才 ClearTrash。沒請清潔服務時丟進垃圾桶的東西還在店裡，
        /// 照扣的話玩家會因為「還沒有這個配方」買到重複的。清潔服務找不到（null）時也不扣。
        /// StoreService.GetJanitorialService 是在 PlayerStore.Instance.storeService 裡照 id 找（店鋪畫面時遊戲已經建好這份清單）。
        /// 拿不到垃圾桶（null）或出錯時回 null：照舊全部都算（照物品速覽：少扣垃圾桶比整行不寫好）。出錯 LogOnce；
        /// 垃圾桶是 null 時狀態記成 NoTrashcan、記一次警告，除錯 log 才不會寫成「今晚會清的扣掉」（GPT 審查 2026-12-21-0218-release #4）。
        /// 遊戲開店時就建好垃圾桶（EmporiumEntry.AddAlwayItems），在店鋪畫面時照理碰不到。
        /// 遊戲拿掉了用到的成員（MissingMemberException、TypeLoadException）時照樣往外丟，由呼叫的那一項關掉自己。
        /// 晶片、瓶子、配件裡面不裝夾層與駭過的門卡，遊戲「裡面有這兩種的外層容器也不清」那條碰不到（別的 mod 加了能裝東西的產物才會差）。
        /// </summary>
        static HashSet<GameItem> TrashedItems(EmporiumEntry entry, out Janitor janitor)
        {
            janitor = Janitor.Unknown;
            try
            {
                var service = StoreService.GetJanitorialService();
                if (service == null) return null;
                if (!service.IsActive())
                {
                    janitor = Janitor.Inactive;
                    return null;
                }
                var trashcan = entry.trashcan;
                if (trashcan == null)
                {
                    janitor = Janitor.NoTrashcan;
                    if (!_noTrashcanWarned)
                    {
                        _noTrashcanWarned = true;
                        PrinterChipHelperMod.Log.Warning("清潔服務啟用中，但找不到垃圾桶：「已有這個配方」與「店裡已有」先不扣垃圾桶裡今晚會清掉的");
                    }
                    return null;
                }
                janitor = Janitor.Active;
                return ChipRules.Trashed(GraphUtils.FindAllChildrenType<GameItem>(trashcan),
                    x => x.IsID(SmugglerBayMod), x => GraphUtils.FindAllChildrenType<GameItem>(x));
            }
            catch (Exception e) when (!(e is MissingMemberException || e is TypeLoadException))
            {
                PrinterChipHelperMod.LogOnce("找垃圾桶裡的物品", e);
                return null;
            }
        }
    }
}
