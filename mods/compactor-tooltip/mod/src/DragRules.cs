namespace ProbablyStolenCompactorTooltip
{
    /// <summary>拖曳時每次遊戲跑完 Drag 之後要做的事（DragRules.Decide 的答案）。</summary>
    enum DragAction
    {
        /// <summary>什麼都不做：照原版（遊戲留著的舊字也不動）。</summary>
        Nothing,
        /// <summary>畫面上不是（或不再是）我們補的提示：清掉記號，不動畫面。</summary>
        ClearMark,
        /// <summary>遊戲沒組提示、目標是五種情況之一：自己補一個提示（紅字＋我們的那一行）。</summary>
        ShowOwn,
        /// <summary>遊戲沒組提示、也不是五種情況，畫面上卻是我們先前補的：收掉，免得留著過期的字。</summary>
        HideOwn,
    }

    /// <summary>
    /// 拖曳時要不要自己補提示。不碰 Unity 與遊戲型別，mod/verify 連結這個檔離線測。
    /// 遊戲的 ItemMouseDragHandler.Drag 遇到不能用的東西（四種提示都不是）時什麼都不叫，提示框停在上一次的字；
    /// 我們只在「遊戲沒組提示」時補，遊戲自己組了就讓遊戲的提示照原版，我們只在它是綠字（UseItemOnOtherItem）時加行。
    /// </summary>
    static class DragRules
    {
        /// <summary>
        /// dragging：拖曳中（ItemMouseDragHandler.IsDraggingItem）；gameBuilt：這次 Drag 遊戲有沒有組提示（不管哪一種）；
        /// situation：手上與目標是五種情況之一（壓、併入、拆零件、手動加、併壓塊），而且遊戲說不能用（MayTarget && CanTarget 不成立；能用卻沒組提示時不補，紅字才和遊戲一致）；ownShown：畫面上是不是我們補的提示。
        /// </summary>
        internal static DragAction Decide(bool dragging, bool gameBuilt, bool situation, bool ownShown)
        {
            // 拖曳結束（遊戲 EndDrag 自己會收提示框）或遊戲自己組了提示：畫面上已經不是我們的了
            if (!dragging || gameBuilt) return ownShown ? DragAction.ClearMark : DragAction.Nothing;
            if (situation) return DragAction.ShowOwn;
            return ownShown ? DragAction.HideOwn : DragAction.Nothing;
        }
    }
}
