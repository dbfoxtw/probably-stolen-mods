using System;
using System.Collections.Generic;

namespace ProbablyStolenCompactorTooltip
{
    /// <summary>
    /// 提示要加的那一行：數量行（Count）或沒空位的警告行。
    /// 不碰 Unity 與遊戲型別，mod/verify 連結這個檔離線測（3 塊以上只靠離線測試驗）。
    /// </summary>
    readonly struct TooltipLine
    {
        /// <summary>true＝「垃圾：沒有空位」那行；false＝數量行。</summary>
        internal readonly bool Warning;
        /// <summary>數量行的數字（「垃圾：5/20」的 5）。</summary>
        internal readonly int Count;

        TooltipLine(bool warning, int count)
        {
            Warning = warning;
            Count = count;
        }

        internal static TooltipLine CountLine(int count) => new TooltipLine(false, count);
        internal static TooltipLine WarningLine() => new TooltipLine(true, 0);

        public override string ToString() => Warning ? "警告" : Count.ToString();
    }

    /// <summary>
    /// 挑出提示要寫的那一行（一律只顯示一行，只有三種樣子）：
    /// - 沒空位：只寫「垃圾：沒有空位」。
    /// - 有沒滿的同種壓塊：只寫格子順序第一塊沒滿的（下一個會壓進去的那塊；遊戲壓的時候就是找這塊），滿的不寫。
    /// - 都沒有（還沒有這種壓塊，或同種的都滿了但還有空的 3×3）：寫「0/20」，下一個會壓進新的一塊。
    /// 3 塊以上（把格子加大的 mod）也照這三種。
    /// </summary>
    static class TooltipLines
    {
        /// <summary>
        /// counts：照格子順序的每塊數量；max：一塊的上限；noRoom：這種材料沒有空位放。
        /// 壓傳工具格子裡這種的壓塊與遊戲 HasRoom 的結果；併入傳排除被指那塊的壓塊與 MergeHasRoom 的結果。手動加、併壓塊用 PickAddByHand。
        /// </summary>
        internal static TooltipLine Pick(IList<int> counts, int max, bool noRoom)
        {
            if (noRoom) return TooltipLine.WarningLine();
            if (counts != null)
                foreach (int c in counts)
                    if (c < max) return TooltipLine.CountLine(c);
            return TooltipLine.CountLine(0);
        }

        /// <summary>
        /// 手動加、併壓塊：只看被指的那一塊。已經滿了（n >= max）就是「沒有空位」，否則寫那塊的數量。
        /// </summary>
        internal static TooltipLine PickAddByHand(int n, int max) =>
            n >= max ? TooltipLine.WarningLine() : TooltipLine.CountLine(n);

        /// <summary>
        /// 併入時有沒有空位：照遊戲 CanTakeIn 的前兩段，最後一段只看位置。
        /// 不直接呼叫 CanTakeIn：它沒有別塊沒滿時走 GraphUtils.CanAccept，還看工具收不收這個東西（只收自己的）、
        /// 拿不拿得出來，不是自己的壓塊在空的工具上也會說放不下；而且它找空位時會把格子裡的東西照位置重新排序，
        /// 只是組提示就改到遊戲「下一塊壓進哪裡」的順序；放不下時還要多試一輪所有位置。
        /// - others：工具格子裡同種的壓塊數量（照格子順序，不算被指的那塊）。有一塊沒滿（小於 max）→ 有空位（遊戲 GetPackedWithRoom）。
        /// - 沒有，targetInGrid（被指的那塊就在工具的格子裡）→ 沒有空位：遊戲不讓工具併入自己格子裡的壓塊。
        /// - 沒有，被指的在外面 → freeBlock()：有沒有空的 3×3。只有走到這一步才呼叫（找空格要掃整個格子，前兩步決定的不用找）。
        /// </summary>
        internal static bool MergeHasRoom(IList<int> others, int max, bool targetInGrid, Func<bool> freeBlock)
        {
            if (others != null)
                foreach (int c in others)
                    if (c < max) return true;
            if (targetInGrid) return false;
            return freeBlock != null && freeBlock();
        }
    }
}
