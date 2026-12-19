using System;
using System.Collections.Generic;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 出門選背包的視窗（「選擇要攜帶的背包」，101-Rev6 查的）：
    /// 遊戲 ResponseList.CreateAfterhoursResponse 對每個背包另外建一個空物品當選項，只抄圖與價值，身上沒有玩家取的名稱，所以照規則不畫名稱。
    /// 這裡在它建好選項之後（Patches.cs 的 AfterhoursResponsePatch）照遊戲同樣的順序再拿一次背包，記下「選項物品 → 真正的背包」，
    /// ItemReader 讀名稱時（完整資訊的 Read、常駐的 ReadName）換成真正背包取的名稱，分類照「顯示箱子名稱」。只畫名稱，不畫背包的其他資訊與箱子上的圖示。
    /// 第一個選項「不帶背包出門」（假的塑膠袋）不在對應裡，不畫。
    /// 對應每次建視窗時整份換掉；選項物品在視窗關掉時被遊戲 Destroy（EmporiumEntry.HideResponseWindow），Prune 每幀看到就整份清掉；
    /// 換場景（ItemReader.Reset）也清掉，不留已銷毀物品的參照。GameItem 沒有覆寫 Equals／GetHashCode，字典照參照比。
    /// </summary>
    static class BackpackChoices
    {
        /// <summary>遊戲認背包的 tag（ResponseList.CreateAfterhoursResponse 找背包用的字，101-Rev5、Rev6 一樣）。</summary>
        const string BackpackTag = "BACKPACK_TAG";

        static readonly Dictionary<GameItem, GameItem> _map = new Dictionary<GameItem, GameItem>();
        /// <summary>配對時比圖用的委派（SameLook）：先存成欄位，每次建視窗不另外配置。</summary>
        static readonly Func<GameItem, GameItem, bool> _sameLook = SameLook;

        /// <summary>
        /// 選項物品的圖和背包一樣（遊戲 ResponseList.CreateAfterhoursResponse 用 SetSpriteAndShape(backpack.spriteAtlasPath, backpack.spritePath)
        /// 照背包抄，PrepChoice／TransformItemChoice 不改圖）：兩個路徑都一樣（字串照字元比）。
        /// </summary>
        static bool SameLook(GameItem choice, GameItem backpack) =>
            string.Equals(choice.spriteAtlasPath, backpack.spriteAtlasPath, StringComparison.Ordinal)
            && string.Equals(choice.spritePath, backpack.spritePath, StringComparison.Ordinal);

        /// <summary>
        /// 遊戲建好出門選背包的選項之後（AfterhoursResponsePatch 的 Postfix）：照同一個順序再拿一次自己的背包（EmporiumEntry.GetAllOwnedItemsByTag），
        /// 第 2 個選項起依序對到背包（Rules.PairBackpackChoices），每一對再比圖（SameLook：遊戲照背包抄的 spriteAtlasPath、spritePath，
        /// ResponseList.CreateAfterhoursResponse）。數量或圖對不上時（預期中的退路：遊戲改了排法、順序變了）不對應、照規則不畫名稱，
        /// LogOnce 各記一次（mod 沒有 Warning 等級只記一次的寫法，照舊用 LogOnce）。
        /// 只收畫面上的物品（GameItemElement）當鍵：mod 只對它們讀名稱。不丟例外（出錯 LogOnce、對應清空）。
        /// </summary>
        internal static void Record(StoreResponse response)
        {
            try
            {
                _map.Clear();
                var entry = EmporiumEntry.Instance;
                if (response == null || response.choices == null || entry == null) return;
                var choices = new List<GameItem>(response.choices.Count);
                foreach (var choice in response.choices) choices.Add(choice.Item1 as GameItemElement);
                var backpacks = entry.GetAllOwnedItemsByTag(BackpackTag);
                switch (Rules.PairBackpackChoices(choices, backpacks, _sameLook, _map))
                {
                    case ChoicePairing.CountMismatch:
                        ItemQuickInfoMod.LogOnce("對應出門選背包的選項（數量對不上，這個視窗不畫背包的名稱）",
                            new InvalidOperationException($"選項 {choices.Count} 個、背包 {backpacks?.Count ?? 0} 個，選項數不是背包數 + 1"));
                        break;
                    case ChoicePairing.LookMismatch:
                        ItemQuickInfoMod.LogOnce("對應出門選背包的選項（有一個選項的圖和照順序對到的背包不一樣，這個視窗不畫背包的名稱）",
                            new InvalidOperationException($"選項 {choices.Count} 個、背包 {backpacks?.Count ?? 0} 個，數量對得上但順序可能變了"));
                        break;
                    default:
                        ItemQuickInfoMod.DebugLog($"出門選背包：{_map.Count} 個選項對到背包");
                        break;
                }
            }
            catch (Exception e)
            {
                _map.Clear();
                ItemQuickInfoMod.LogOnce("對應出門選背包的選項", e);
            }
        }

        /// <summary>
        /// 這個物品是出門選背包視窗裡某個背包的選項時，回 true 與真正的背包。沒有對應時（幾乎一直是這樣）只看一次 Count，
        /// 每 0.25 秒對畫面上每個物品叫也不配置。
        /// </summary>
        internal static bool TryGet(GameItem item, out GameItem backpack)
        {
            backpack = null;
            return _map.Count > 0 && item != null && _map.TryGetValue(item, out backpack) && backpack != null;
        }

        /// <summary>
        /// 每幀（Runner.Tick）：選項物品已經被遊戲銷毀（視窗關掉了）就整份清掉，不留著已銷毀物品的參照。沒有對應時只看一次 Count。
        /// 同一個視窗的選項一起建、一起銷毀，看到一個銷毀了就全部清掉。
        /// </summary>
        internal static void Prune()
        {
            if (_map.Count == 0) return;
            foreach (var choice in _map.Keys)
                if (!(choice is GameItemElement el) || el.IsDestroyed())
                {
                    _map.Clear();
                    return;
                }
        }

        /// <summary>換場景、mod 停用：清掉對應（上一個場景的物品）。</summary>
        internal static void Reset() => _map.Clear();
    }
}
