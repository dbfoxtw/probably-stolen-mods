using System;
using TMPro;
using UnityEngine.Localization.Settings;

namespace ProbablyStolenTooltipDelay
{
    /// <summary>從遊戲記憶體讀狀態（目前語言的字型、能不能按熱鍵），不碰存檔檔案。字型照物品速覽的 GameState（它又照交易所預覽）。</summary>
    static class GameState
    {
        /// <summary>
        /// 遊戲依語言挑的內文字型（FontLoader 的 Noto Sans 角色；中文是 NotoSansSC 動態字型）。
        /// 找不到時用 TMP 的預設字型，再沒有回 null（提示訊息照樣用元件原本的字型）。
        /// </summary>
        internal static TMP_FontAsset FindFont()
        {
            try
            {
                var loader = FontLoader.Instance;
                if (loader == null)
                    foreach (var l in UnityEngine.Resources.FindObjectsOfTypeAll<FontLoader>()) { loader = l; break; }
                var loc = LocalizationSettings.SelectedLocale;
                if (loader != null && loc != null)
                {
                    var f = loader.GetFontByRole(FontLoader.FontRole.Noto_Sans, loc);
                    if (f == null && loc.Identifier.Code.StartsWith("zh", StringComparison.Ordinal)) f = loader.simplifiedChineseFont;
                    if (f != null) return f;
                }
            }
            catch (Exception e) { TooltipDelayMod.LogOnce("取得遊戲字型", e); }
            var fallback = TMP_Settings.defaultFontAsset;
            return fallback != null ? fallback : null;
        }

        /// <summary>
        /// 儲物協調器這一幀正在挑選或幫組合錄鍵（MachineStorageCoordinator.IsBusy，Rev13、Rev16 都有；只讀兩個靜態欄位）。
        /// Hotkeys.Tick 每幀都讀（記「上一幀」用，見 CanAct）。讀不到時當成不忙（照樣動作），記一次。
        /// </summary>
        internal static bool CoordinatorBusy()
        {
            try { return MachineStorageCoordinator.IsBusy; }
            catch (Exception e) { TooltipDelayMod.LogOnce("判斷儲物協調器忙不忙（當成不忙）", e); return false; }
        }

        /// <summary>
        /// 熱鍵這一幀能不能動作（打字時、正在設定按鍵時不動作），reason 是除錯 log 用的原因。
        /// - 選項正在擷取按鍵，和擷取結束的那一幀（KeyBindHelper.SuppressHotkeys；官方指南要求，遊戲自己的快捷鍵也這樣）。
        /// - 打字中：StoreUIManager.IsAnyTyping()（店鋪畫面的 isTyping，加上 F8 主控台、EventSystem 選到有焦點的輸入框）。
        ///   是靜態方法、自己會看 Instance 是不是 null，所以主選單、突襲、飛船也能用。簡易待辦打字時也會讓它成立。
        /// - 儲物協調器正在挑選或幫組合錄鍵（coordinatorBusy：這一幀或上一幀的 MachineStorageCoordinator.IsBusy，Hotkeys 用 BusyLatch 記）：
        ///   錄鍵時遊戲不設 SuppressHotkeys、也不算打字中，不擋的話按下的鍵會同時被錄進協調器、又切換提示框。遊戲的圖釘鍵（ItemPinHelper）、
        ///   一鍵關窗也這樣擋。協調器收下按鍵的同一幀就結束錄鍵（StoreUIManager.Update → HandleInput → StopCapture），
        ///   我們的 Update 排在它後面時這一幀讀到的已經不忙，所以上一幀在忙也算（遊戲的圖釘鍵在同一個 Update 裡、排在它後面，不用這樣）。
        /// 其他時候（店裡、突襲、飛船、主選單）都能按：提示框在這些地方都會出現。
        /// </summary>
        internal static bool CanAct(bool coordinatorBusy, out string reason)
        {
            reason = null;
            try
            {
                if (KeyBindHelper.SuppressHotkeys || KeyBindHelper.IsCapturing) { reason = "選項正在設定按鍵"; return false; }
                if (StoreUIManager.IsAnyTyping()) { reason = "打字中"; return false; }
                if (coordinatorBusy) { reason = "儲物協調器正在挑選或設定按鍵（或上一幀還在）"; return false; }
            }
            catch (Exception e) { TooltipDelayMod.LogOnce("判斷能不能按熱鍵（照樣動作）", e); }
            return true;
        }
    }
}
