using UnityEngine;

namespace ProbablyStolenTooltipDelay
{
    /// <summary>
    /// 兩個熱鍵：「隱藏／顯示提示框」與「開關提示框延遲」，各自切換，按下時畫面上方中央短暫顯示一行字（Toast）。
    /// 鍵在 mod 設定的文字欄（Settings），預設空白＝不使用；打字時、正在設定按鍵時（遊戲選項、儲物協調器）不動作（GameState.CanAct）。
    /// 店裡、突襲、飛船、主選單都能按。切過的狀態只在 TooltipGate（記憶體），重開遊戲回到「顯示、延遲開」。
    /// </summary>
    static class Hotkeys
    {
        /// <summary>儲物協調器「這一幀或上一幀」在忙（GameState.CanAct 的說明）。</summary>
        static readonly BusyLatch _coordinatorBusy = new BusyLatch();

        /// <summary>
        /// 每幀（照視窗群組的 Keys.Pressed）：先記下儲物協調器忙不忙（要在下一行提早結束之前記，沒按鍵的幀也要更新「上一幀」）；
        /// 這一幀沒有按鍵按下就結束；選項正在擷取按鍵（和擷取結束的那一幀，KeyBindHelper.SuppressHotkeys）時一律沒有。
        /// 有的話讀一次左右 Ctrl／Shift／Alt，修飾鍵完全相同、主要的鍵 GetKeyDown 才算。
        /// </summary>
        internal static void Tick()
        {
            bool coordinatorBusy = _coordinatorBusy.Update(GameState.CoordinatorBusy());
            if (!Input.anyKeyDown) return; // 平常每幀到這裡就結束
            if (KeyBindHelper.SuppressHotkeys) return;
            Settings.RefreshKeys();
            var hideKey = Settings.HideKey;
            var delayKey = Settings.DelayKey;
            if (hideKey == null && delayKey == null) return;
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) || Input.GetKey(KeyCode.AltGr);
            bool hide = Pressed(hideKey, ctrl, shift, alt);
            bool delay = Pressed(delayKey, ctrl, shift, alt);
            if (!hide && !delay) return;
            if (!GameState.CanAct(coordinatorBusy, out var reason))
            {
                TooltipDelayMod.DebugLog($"按了 {(hide ? hideKey : delayKey).Hotkey.Display()}，但{reason}，不動作");
                return;
            }
            if (hide) ToggleHidden();
            if (delay) ToggleDelay();
        }

        static bool Pressed(Settings.Key key, bool ctrl, bool shift, bool alt) =>
            key != null && key.Hotkey.ModifiersMatch(ctrl, shift, alt) && Input.GetKeyDown(key.Code);

        /// <summary>
        /// 切換隱藏。之後兩個攔截一律擋，操作說明（owner 是 null 的）照樣顯示。切成隱藏的那一刻：
        /// - 店裡的物件：顯示中的是它時藏一次（TooltipManagerPatch.HideShownObject）。TooltipContainer 只在滑鼠移入時每幀叫，
        ///   我們擋掉之後不會再有人叫 SetAndShowTooltip，不藏的話舊的會留到滑鼠移出。
        /// - 物品：這裡不藏，交給 ItemTooltipPatch。OverlayHandler 的提示框也給拖曳、再點一次啟動、拿著物品用在別的東西上的回饋用，
        ///   直接 HideTooltip() 會把拖曳中的操作提示收掉，而拖曳的提示只在滑鼠移動（或滾輪捲動容器）時重畫（ItemMouseDragHandler.Drag），
        ///   滑鼠不動就一直不見（1.0.0 的錯）。物品提示框不用這裡藏：InputActionManager.Update 每幀都叫
        ///   ItemTooltipHandler.OnEventUpdate（滑鼠不動也叫；只有排在前面的動作回饋作用中、或 handler 被停用時不叫，
        ///   那時畫面上的不是物品提示框，或已經被 OnEventReset 藏了），下一次叫到時規則回答「進入等待」，ItemTooltipPatch 藏一次：
        ///   延遲開著時是因為隱藏前在顯示（或換了新目標）；延遲用不到時（延遲關掉或設成 0）攔截每幀都忘掉記著的目標
        ///   （TooltipGate.BypassItems），滑鼠下的東西一定算新目標，連按兩下、按完延遲關馬上按隱藏也一樣會藏。
        ///   最多晚一幀（看 mod 的 Update 排在 InputActionManager 前面還是後面）。
        /// </summary>
        static void ToggleHidden()
        {
            var gate = TooltipDelayMod.Gate;
            gate.Hidden = !gate.Hidden;
            if (gate.Hidden) TooltipManagerPatch.HideShownObject();
            TooltipDelayMod.DebugLog(gate.Hidden ? "熱鍵：隱藏提示框" : "熱鍵：顯示提示框");
            Toast.Show(gate.Hidden ? Loc.Get("msg_hidden") : Loc.Get("msg_shown"));
        }

        /// <summary>
        /// 切換延遲。切回「開」時括號裡是設定的延遲秒數，小數點和遊戲一樣每種語言都用點（TooltipGate.FormatSeconds）。
        /// 切回延遲時，店裡的物件：滑鼠停著的那個已經停超過延遲就照樣顯示，停的時間還不夠就先藏起來、等滿再出現。
        /// 物品：延遲關著時不找目標（ItemTooltipPatch，省一次 raycast），不知道停了多久，滑鼠下的那個先藏起來、重新等。
        /// </summary>
        static void ToggleDelay()
        {
            var gate = TooltipDelayMod.Gate;
            gate.DelayOff = !gate.DelayOff;
            TooltipDelayMod.DebugLog(gate.DelayOff ? "熱鍵：延遲關" : $"熱鍵：延遲開（{Settings.Delay} 秒）");
            Toast.Show(gate.DelayOff
                ? Loc.Get("msg_delay_off")
                : Loc.Get("msg_delay_on", TooltipGate.FormatSeconds(Settings.Delay)));
        }
    }
}
