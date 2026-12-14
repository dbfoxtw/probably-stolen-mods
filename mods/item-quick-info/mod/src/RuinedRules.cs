using System.Collections.Generic;
using System.Globalization;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 報廢機器哪一處還沒打開（照遊戲 HasUnopenedSection 的順序；一次最多一處）：None＝都打開了；NeverOpened＝整台沒打開過
    /// （零件還沒生成）；InternalSealed＝內部還封著；CacheSealed＝暗格的蓋板還在。
    /// </summary>
    enum RuinedSealed { None, NeverOpened, InternalSealed, CacheSealed }

    /// <summary>
    /// 刷卡器要的卡（遊戲 LockHelper 的 LOCK_ID_*，RuinedMachineHelper.GetKeycardName 認得的七種）：
    /// 服務（SER）、工程（ENG）、醫療（MED）、治安（SEC）、指揮（CMD）、研發（卡面 RSC，LOCK_ID_SCI）、補給（SUP），認不得的寫通用的鑰匙卡（Generic）。
    /// 宣告順序就是資訊框裡卡名那幾行由上往下的順序（Claude 定的：照遊戲自動版面 CACHE_LOCKS 的順序，後面接另外兩種與認不得的），
    /// 也是 Strings.RuinedCards 的順序。卡名那幾行用位元遮罩記（第 i 種是 1 &lt;&lt; i），同一種不重複、不配置。
    /// </summary>
    enum RuinedCard { Ser, Eng, Med, Sec, Cmd, Rsc, Sup, Generic }

    /// <summary>
    /// 報廢機器（101 的 Ruined Machine）。不碰 Unity、不碰遊戲的型別（離線測試也編這個檔）：
    /// 哪一處還沒打開、一件東西算不算零件、資訊框的行。從遊戲讀的那一半（tag、三個格子）在 ItemReader.ReadRuined。
    /// tag 全用字串寫（遊戲的常數在 101 才有的類別裡，不碰它），離線測試核對拼法。
    /// </summary>
    static class RuinedRules
    {
        /// <summary>報廢機器本身（遊戲建報廢機器時 EnableTag）；mod 認報廢機器只看這個。</summary>
        internal const string MachineTag = "RUINED_MACHINE_V2_TAG";
        /// <summary>外部的零件生成過（第一次打開視窗，或 Deconstructor 第一晚處理時）。沒有＝整台沒打開過。</summary>
        internal const string PopulatedTag = "RUINED_MACHINE_POPULATED_TAG";
        /// <summary>內部打開了（撬開外部的檢修蓋板）。</summary>
        internal const string RevealedTag = "RUINED_MACHINE_REVEALED_TAG";
        /// <summary>暗格打開了（撬開內部那塊檢修蓋板）。</summary>
        internal const string CacheRevealedTag = "RUINED_CACHE_REVEALED_TAG";
        /// <summary>零件（螺絲、結構板、電線、防拆、刷卡器、檢修蓋板、補強填板…都有）。沒有這個的是戰利品、模組、電池這些。</summary>
        internal const string ComponentTag = "RUINED_COMPONENT_TAG";
        /// <summary>已經拆掉的零件（撬掉的蓋板、拆掉的螺絲留下的框還在格子裡）。</summary>
        internal const string RemovedTag = "RUINED_REMOVED_TAG";
        /// <summary>補強填板：拆不掉（Deconstructor 也跳過）。</summary>
        internal const string ReinforcedTag = "RUINED_REINFORCED_PANEL_TAG";
        /// <summary>刷卡器：上鎖時 LOCK_STATUS 的 bool 是 true（遊戲 IsLockedSwiper）；用門卡打開後留在原地、不算零件。</summary>
        internal const string CardSwiperTag = "RUINED_CARD_SWIPER_TAG";
        internal const string LockStatusTag = "LOCK_STATUS";
        /// <summary>刷卡器要哪張卡（字串 tag，遊戲 SetCardSwiperLock 寫的 LOCK_ID_*；遊戲的刷卡器提示框也讀它，GetKeycardName）。</summary>
        internal const string LockIdTag = "LOCK_ID";
        /// <summary>檢修蓋板：內部格裡還沒撬掉的那一塊蓋著暗格。</summary>
        internal const string AccessPanelTag = "RUINED_ACCESS_PANEL_TAG";
        /// <summary>機器視窗裡三個格子的 identifier（遊戲 CreateRuinedMachineWindow；三個 panel 依序是外部、內部、暗格）。</summary>
        internal const string ExternalGridId = "rm_external_grid", InternalGridId = "rm_internal_grid", CacheGridId = "rm_cache_grid";

        /// <summary>
        /// 哪一處還沒打開（照遊戲 HasUnopenedSection 的順序）：沒有 POPULATED → 整台沒打開過；沒有 REVEALED → 內部還封著；
        /// 有 CACHE_REVEALED → 都打開了；內部格找不到 → 都打開了（遊戲也這樣算）；內部格裡有還沒拆的檢修蓋板 → 暗格還封著；其他 → 都打開了。
        /// accessPanelLeft＝內部格的直接子物品裡有 RUINED_ACCESS_PANEL_TAG、沒有 RUINED_REMOVED_TAG 的（內部格找不到時不看）。
        /// </summary>
        internal static RuinedSealed SealedOf(bool populated, bool revealed, bool cacheRevealed, bool internalGridFound, bool accessPanelLeft)
        {
            if (!populated) return RuinedSealed.NeverOpened;
            if (!revealed) return RuinedSealed.InternalSealed;
            if (cacheRevealed || !internalGridFound) return RuinedSealed.None;
            return accessPanelLeft ? RuinedSealed.CacheSealed : RuinedSealed.None;
        }

        /// <summary>
        /// 一件東西算不算還沒拆的零件（照遊戲 Deconstructor 挑零件的 GetAutoPartRank ≥ 0 的範圍）：
        /// 不是零件（戰利品、模組、電池這些，Deconstructor 也會拿）→ 算；已拆的 → 不算；補強填板（拆不掉）→ 不算；
        /// 刷卡器上鎖才算（Deconstructor 直接打開它；打開了的留在原地、不再拿）；其他零件（螺絲、結構板、電線、防拆、夾具、檢修蓋板…）→ 算。
        /// 一件算 1 個、不看堆疊數量（Deconstructor 一次拿走一整件），所以這裡只回算不算。
        /// swiperLocked 只在 cardSwiper 時有意義（呼叫端只對刷卡器讀 LOCK_STATUS）。
        /// </summary>
        internal static bool CountsAsPart(bool component, bool removed, bool reinforced, bool cardSwiper, bool swiperLocked)
        {
            if (!component) return true;
            if (removed || reinforced) return false;
            if (cardSwiper) return swiperLocked;
            return true;
        }

        /// <summary>
        /// LOCK_ID 的字串 → 哪張卡（遊戲 GetKeycardName 的 switch：七種，其他（空字串、別的 mod 的鎖）是通用的鑰匙卡）。只比字串、不配置。
        /// </summary>
        internal static RuinedCard CardOf(string lockId) => lockId switch
        {
            "LOCK_ID_SER" => RuinedCard.Ser,
            "LOCK_ID_ENG" => RuinedCard.Eng,
            "LOCK_ID_MED" => RuinedCard.Med,
            "LOCK_ID_SEC" => RuinedCard.Sec,
            "LOCK_ID_COMMAND" => RuinedCard.Cmd,
            "LOCK_ID_SCI" => RuinedCard.Rsc,
            "LOCK_ID_SUP" => RuinedCard.Sup,
            _ => RuinedCard.Generic,
        };

        /// <summary>卡名的位元遮罩加一種卡（同一種加兩次不變）。</summary>
        internal static int AddCard(int cards, RuinedCard card) => cards | 1 << (int)card;

        /// <summary>卡名的字（Strings.RuinedCards 照 RuinedCard 的順序）。</summary>
        internal static string CardText(Strings s, RuinedCard card) => s.RuinedCards[(int)card];

        /// <summary>
        /// 資訊框的行：由上往下「未開」那行（有才寫；淡藍 NameBlue、沒有前綴、長短一樣）、卡名（上鎖的刷卡器要的卡，
        /// 每種一行、照 RuinedCard 的順序；淡藍、沒有前綴，和「暗格未開」同色：講的是同一件事）、零件那行 `零件 12`
        /// （有前綴，照耐久度、使用次數的寫法跟著前綴長短、換短與拆兩行；白字）。零件那行固定在最下面：資訊框從左下角往上長，
        /// 有沒有上面幾行，零件那行都在同一個高度。整台沒打開過時只有「未打開」一行（零件還沒生成，數出來是 0 會誤導；也沒有看得到的刷卡器）。
        /// 都打開、零件 0 時照寫 `零件 0`（Deconstructor 下一晚把整台拆成材料）。
        /// cards＝已經打開、看得到的格子裡還上鎖的刷卡器要的卡（AddCard 的位元遮罩；0＝沒有）。放在拆解機裡的也照寫。
        /// 自動版面一台最多一把刷卡器，但手做的版面（RuinedMachineLayouts）可能不同，所以不假設只有一種。
        /// </summary>
        internal static List<Line> Lines(Strings s, RuinedSealed sealedPart, int parts, int cards = 0)
        {
            var lines = new List<Line>(3);
            string sealedText = SealedText(s, sealedPart);
            if (sealedText != null) lines.Add(new Line(sealedText, LineColor.NameBlue));
            if (sealedPart != RuinedSealed.NeverOpened)
                for (int i = 0; i <= (int)RuinedCard.Generic; i++)
                    if ((cards & 1 << i) != 0) lines.Add(new Line(CardText(s, (RuinedCard)i), LineColor.NameBlue));
            if (sealedPart != RuinedSealed.NeverOpened)
            {
                if (parts < 0) parts = 0;
                lines.Add(Line.Prefixed(s.Parts, s.Short.Parts, parts.ToString(CultureInfo.InvariantCulture)));
            }
            return lines;
        }

        /// <summary>「未開」那行的字；都打開了回 null。</summary>
        internal static string SealedText(Strings s, RuinedSealed sealedPart) => sealedPart switch
        {
            RuinedSealed.NeverOpened => s.RuinedUnopened,
            RuinedSealed.InternalSealed => s.RuinedInternalSealed,
            RuinedSealed.CacheSealed => s.RuinedCacheSealed,
            _ => null,
        };
    }
}
