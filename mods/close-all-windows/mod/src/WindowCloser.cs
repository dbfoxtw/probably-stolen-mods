using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ProbablyStolenCloseAllWindows
{
    /// <summary>
    /// 一鍵關閉：照設定的三組範圍，把開著的東西各關一次（先拍快照再關，沒有迴圈，不會關不完卡住）。
    /// 每個都個別包例外：某個視窗的關閉回呼出錯，其他的照樣關。
    /// 會把東西開回來的先關、再拍快照：交通地圖（第 0 步）回店時遊戲把出門前的視窗與面板開回來，營業結束畫面（第 2 步）
    /// 關掉時把睡前收起來的面板開回來，開回來的再照範圍關。
    /// 除錯模式下把每個開著的視窗與面板、歸到哪一組、關不關寫進 log：只有實機才看得到的事（可不可移動、
    /// 固定格子、早上自動打開的日曆、停靠、文件面板）就靠這份清單。
    /// </summary>
    static class WindowCloser
    {
        internal static void CloseAll()
        {
            var scope = Settings.Scope;
            var log = CloseAllWindowsMod.Debug ? new StringBuilder($"一鍵關閉（{scope}）：\n") : null;
            int closed = 0, locked = 0, failed = 0;

            void Try(string what, Action close)
            {
                try { close(); closed++; }
                catch (Exception e)
                {
                    failed++;
                    CloseAllWindowsMod.Log.Warning($"關 {what} 失敗：{e.Message}");
                }
            }

            var ui = StoreUIManager.Instance;

            // 0. 交通地圖（算「其他」）：在拍視窗清單之前照 ESC 關（StoreUIManager.ResolveEscape 那段）。遊戲的 MapUIManager.CloseUI
            //    會叫 EmporiumEntry.OnArriveStore 再 RestoreStoreUIAfterReturn，同一幀把出門前開著的視窗、面板開回來，第 1～4 步再照範圍關
            //    （同營業結束畫面的做法，鎖住的留著，沒勾「關文件」時文件留著）。條件照 ResolveEscape：移動中、黑幕中不關（Esc 也不關）。
            //    範圍不含「其他」時不動作：地圖開著時店裡的視窗本來就被遊戲收掉了（OnLeaveStore），按了沒反應是對的
            if (TransitUI.IsOpen)
            {
                var map = MapUIManager.Instance;
                if (map == null)
                    log?.AppendLine("  交通地圖 → 找不到 MapUIManager，不關");
                else if (!scope.Others)
                    log?.AppendLine("  交通地圖 → 不關（範圍不含其他）");
                else if (map.IsInTransit)
                    log?.AppendLine("  交通地圖 → 移動中，不關");
                else if (ui != null && ui.blackscreen != null && ui.blackscreen.gameObject.activeSelf)
                    log?.AppendLine("  交通地圖 → 黑幕中，不關");
                else
                {
                    log?.AppendLine("  交通地圖 → 關（回店；開回來的視窗與面板下面照範圍關）");
                    Try("交通地圖", () => map.CloseUI());
                }
            }

            // 1. 格子視窗：和 ESC 一樣只看 canMove。有所屬物品的是箱子機器；對話選項、右鍵選單這類沒有的算「其他」
            foreach (var w in GameWindows.VisibleWindows())
            {
                if (!w.canMove)
                {
                    log?.AppendLine($"  格子 「{Title(w)}」 不可移動（店裡固定的），不關");
                    continue;
                }
                var owner = GameWindows.OwnerItem(w);
                var cat = Rules.WindowCategory(owner != null);
                bool isLocked = owner != null && Locks.IsLockedWindow(w);
                bool close = Rules.ShouldClose(cat, isLocked, scope) && w.IsVisible();
                if (isLocked) locked++;
                log?.AppendLine($"  格子 「{Title(w)}」 {cat}{Owner(owner)}{(Innate(ui, w) ? " 固定" : "")} 焦點={w.focusStamp} closeCallback={(w.closeCallback != null ? "有" : "無")}{(isLocked ? " 鎖住" : "")} → {(close ? "關" : "不關")}");
                if (close) Try($"視窗「{Title(w)}」", () => WindowsHandler.CloseWindow(w));
            }

            // 2. 營業結束畫面（算「其他」）：在拍紙張面板的快照之前先關。用遊戲自己的關法，遮罩才會一起拿掉。
            //    遊戲 REV10 起關它時照 Esc 把睡前收起來的面板與視窗開回來（Rules.EndOfDayRestorePaperUI），
            //    第 3、4 步再照範圍關掉：範圍含文件時同一幀開了又關、看起來沒跳回來；不含文件時文件留著。
            //    「結束這一天」的黑畫面進行中不關：遊戲會在黑畫面中間自己關它。
            var eod = EndOfDayUIManager.Instance;
            if (scope.Others && eod != null && eod.UI != null && eod.UI.activeSelf)
            {
                if (GameWindows.EndOfDayInProgress())
                    log?.AppendLine("  營業結束 → 結束這一天進行中，不關");
                else
                {
                    log?.AppendLine($"  營業結束 → 關（restorePaperUI={Rules.EndOfDayRestorePaperUI}，REV10 起才有差）");
                    Try("營業結束", () => GameWindows.CloseEndOfDay(eod, Rules.EndOfDayRestorePaperUI));
                }
            }

            // 3. 紙張面板：文件物品打開的算「文件」，其他算「其他」；其他 mod 的視窗下面另外處理
            var modRoots = GameWindows.ModWindowRoots();
            var home = ui != null && ui.paperUICanvasObject != null ? ui.paperUICanvasObject.transform : null;
            foreach (var go in GameWindows.OpenPanels())
            {
                if (modRoots.Contains(go.GetInstanceID())) continue;
                if (GameWindows.IsEndOfDay(go)) continue; // 第 2 步處理過（還開著的話是不關或關不掉）
                var cat = Rules.PanelCategory(go.name, DocumentTracker.IsDocument(go));
                bool close = Rules.ShouldClose(cat, false, scope);
                log?.AppendLine($"  面板 {go.name} {cat}{(home != null && go.transform.parent != null && go.transform.parent != home ? " 停靠中" : "")} 焦點={Stamp(go)} → {(close ? "關" : "不關")}");
                if (close) Try($"面板 {go.name}", () => GameWindows.ClosePanel(go));
            }

            // Wild 的人脈網：正式版改成官方 UI 框架的視窗（沒設 closeOnEscape，下面的其他 mod 視窗抓不到），ESC 會關它
            if (WildNetworkUI.IsOpen)
            {
                log?.AppendLine($"  Wild 的人脈網 → {(scope.Others ? "關" : "不關")}");
                if (scope.Others) Try("Wild 的人脈網", WildNetworkUI.Close);
            }

            // 4. 其他 mod 用官方介面框架做、允許 ESC 關的視窗（遊戲自己 paper 層的漏斗、儲物協調器、鑑定清單也是這種）
            foreach (var mw in GameWindows.ModWindows())
            {
                log?.AppendLine($"  其他 mod 的視窗 {mw.id}（{mw.layerId}） → {(scope.Others ? "關" : "不關")}");
                // 關之前再看一次還開著沒：前一個視窗的 onClose 可能連帶關了它，Close() 重複叫會再跑一次它的 onClose（2026-10-29 審查發現）
                if (scope.Others && mw.IsAlive && mw.IsVisible) Try($"其他 mod 的視窗 {mw.id}", () => mw.Close());
            }

            if (log != null)
            {
                log.Append($"  共關了 {closed} 個，鎖住沒關 {locked} 個{(failed > 0 ? $"，失敗 {failed} 個" : "")}");
                CloseAllWindowsMod.Log.Msg(log.ToString());
            }
        }

        static string Title(PixelWindow w)
        {
            try { return w.titleString ?? ""; }
            catch { return "?"; }
        }

        static bool Innate(StoreUIManager ui, PixelWindow w)
        {
            try { return ui != null && ui.IsInnateWindow(w); }
            catch { return false; }
        }

        static string Owner(GameItem item)
        {
            if (item == null) return "";
            try
            {
                var types = new List<string>();
                if (item.itemTypes != null)
                    foreach (var t in item.itemTypes) types.Add(t);
                return $" #{item.uniqueId} [{string.Join(",", types)}]";
            }
            catch { return " #?"; }
        }

        static long Stamp(GameObject go)
        {
            try { return PaperPanelFocusStamp.GetStamp(go); }
            catch { return -1; }
        }
    }
}
