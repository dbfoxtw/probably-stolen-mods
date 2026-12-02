using System;
using HarmonyLib;
using UnityEngine;

namespace ProbablyStolenTooltipDelay
{
    // 攔截都用 [HarmonyPatch] 屬性：遊戲的 mod 載入器在 Init 之前就用自己的 Harmony（id 是 mod.dbfoxtw.tooltip-delay）PatchAll。
    // 目標用 typeof＋方法名：遊戲的掃描只檢查屬性的目標是不是 mod 載入器自己的類別，不算 reflection-external；
    // 目標不存在時 PatchAll 會丟例外、整個 mod 不能啟用，由 check 的「官方掃描」離線確認都找得到。
    // PatchAll 在 Init 之前，每個攔截先看 TooltipDelayMod.Ready；攔截裡的例外都接住、記一次，放行遊戲原本的方法（退回原版）。
    // 不攔 OverlayHandler.ShowTooltip 本身：拿不到目標（只有組好的字），而且會連動作回饋一起延遲。

    static class Patches
    {
        /// <summary>預期掛上的方法數（TooltipDelayMod.LogPatches 比對）：下面每個類別一個方法。</summary>
        internal const int Expected = 2;

        /// <summary>除錯 log 用：滑鼠下的東西是什麼（物品記 identifier，其他記型別）。</summary>
        internal static string Describe(object target)
        {
            if (target == null) return "（無）";
            try
            {
                if (target is GameItem item) return $"{target.GetType().Name} {item.identifier}";
                if (target is Component c && c != null) return $"{target.GetType().Name}「{c.name}」";
            }
            catch { }
            return target.GetType().Name;
        }

        /// <summary>除錯模式：換了新目標時記一行，同一個目標不重複記（滑鼠停著時遊戲偶爾跳一幀也不會洗版）。</summary>
        internal static void LogNewTarget(Channel ch, object target, Answer a, ref object lastLogged)
        {
            if (!TooltipDelayMod.Debug || !a.NewTarget || ReferenceEquals(lastLogged, target)) return;
            lastLogged = target;
            var gate = TooltipDelayMod.Gate;
            string mode = gate.Hidden ? "（隱藏中，不顯示）" : gate.DelayOff ? "（延遲關著，立刻顯示）" : "";
            TooltipDelayMod.Log.Msg($"{ch.Name}：{Describe(target)}，等 {a.Wait} 秒{(a.Chained ? "（連續顯示）" : "")}{mode}");
        }
    }

    /// <summary>
    /// ① 物品、機器、格子、像素視窗的按鈕：ItemTooltipHandler.OnEventUpdate 每幀對滑鼠位置找 TooltipListener，
    /// 有就顯示、沒有就藏。照原方法的條件自己找一次目標，規則說還不能顯示就跳過原方法（回傳 false，和原方法一樣）。
    /// - 過場、沒有目標、目標沒有提示、正在拖面板：放行，原方法自己會藏（或什麼都不做）。
    /// - 舊的提示框只在「進入等待」的那一刻藏一次（Answer.EnterWait），不每幀藏：同一個提示框也給再點一次啟動、拿著物品要用在別的東西上、
    ///   拖曳的回饋用。那三個 handler 在場景裡的優先順序比這個高（2000、1500、1000 對 0），作用中 OnEventUpdate 回傳 true，
    ///   InputActionManager 就不再往下叫，這個方法那幾幀根本不跑。
    /// - 跳過原方法時，私有的 currentTooltipListener 與 held 快取（Rev16）不會更新，影響很小：currentTooltipListener 只用在
    ///   OnEventReset 判斷要不要藏，等待中提示框本來就藏著；held 快取最多沿用 0.25 秒，而且要和這一次的目標是同一個才用。
    /// 時間到之後放行，原方法自己再找一次目標；不自己顯示，免得照抄原方法的寬度規則、遊戲改了跟不上。
    /// 所以延遲開著時，除了跳過原方法的那幾幀，每幀都是兩次 raycast（我們一次、原方法一次）：顯示中、滑鼠在空處或沒有提示的東西上都是。
    /// 延遲用不到時（熱鍵關掉延遲、或「延遲」是 0，而且沒有隱藏）不找目標、直接放行，每幀只有原方法那一次。
    /// 這段時間規則沒被問到、不知道停了多久，所以每幀都忘掉記著的目標（TooltipGate.BypassItems）：切成隱藏、或切回延遲時，
    /// 滑鼠下的東西一定算新目標，舊的提示框藏一次、重新等（最後一次放行早就過了，所以多半是等第一段「延遲」）。
    /// 不忘的話 0.1 秒內切換會接著捷徑之前的舊回答算，不藏、提示框凍在畫面上。
    /// </summary>
    [HarmonyPatch(typeof(ItemTooltipHandler), "OnEventUpdate")]
    static class ItemTooltipPatch
    {
        static object _lastLogged;

        static bool Prefix(ref bool __result)
        {
            if (!TooltipDelayMod.Ready) return true;
            try
            {
                var gate = TooltipDelayMod.Gate;
                if (gate.BypassItems(Settings.Delay)) return true;
                if (PlayerStore.HasInstance && PlayerStore.Instance.cinematicMode) return true;
                var listener = RenderHandler.RaycastElement<TooltipListener>(Input.mousePosition);
                if (listener == null || !listener.HasTooltip() || UIDragHandler.isDraggingAnyUI) return true;
                var a = gate.Ask(gate.Items, listener, Time.unscaledTime, Time.frameCount, Settings.Delay, Settings.NextDelay);
                Patches.LogNewTarget(gate.Items, listener, a, ref _lastLogged);
                if (a.Show) return true;
                if (a.EnterWait)
                {
                    var overlay = OverlayHandler.current;
                    if (overlay != null) overlay.HideTooltip();
                }
                __result = false;
                return false;
            }
            catch (Exception e)
            {
                TooltipDelayMod.LogOnce("物品提示框的延遲（這一幀照原版顯示）", e);
                return true;
            }
        }
    }

    /// <summary>
    /// ② 店裡的物件（睡袋、霰彈槍、門、電腦、日曆、鈴…）：TooltipContainer.Update 在滑鼠移入後每幀呼叫
    /// SetAndShowTooltip(文字, this)。owner 是 TooltipContainer 的才延遲；其他的照原版：③ 只在移入時呼叫一次的
    /// （平板、ⓘ、模組清單、議價按鈕；擋掉就不會再叫）、owner 是 null 的操作說明（圖釘、漏斗、儲物協調器挑選時，
    /// 一個參數的 SetAndShowTooltip 也是轉呼叫這個）。
    /// 規則照 owner 分開計時（TooltipGate.Objects）：父子兩個物件都掛 TooltipContainer 時同一幀兩個都會叫，各自停滿延遲就放行。
    /// 滑鼠移出物件時 TooltipContainer.OnPointerExit 自己會藏，換目標時不用另外藏。
    /// 規則說「進入等待」時（例如關掉延遲時停在物件上，再把延遲開回來、停的時間還不夠），顯示中的是這個 owner 就藏一次：
    /// 不藏的話舊的提示框留在畫面上、內容不再更新。
    /// 也記下最後放行的是誰（_shownOwner）：藏的時候只在目前顯示的就是那個物件時才藏（HideIfShown）。
    /// </summary>
    [HarmonyPatch(typeof(TooltipManager), nameof(TooltipManager.SetAndShowTooltip), typeof(string), typeof(Component))]
    static class TooltipManagerPatch
    {
        static object _lastLogged;
        /// <summary>最後一次放行的 owner（任何型別，含 null）：之後 SetAndShowTooltip 都經過這裡，所以顯示中的就是它。</summary>
        static Component _shownOwner;
        static bool _hasShown;

        static bool Prefix(Component owner)
        {
            if (!TooltipDelayMod.Ready) return true;
            try
            {
                if (!(owner is TooltipContainer))
                {
                    Pass(owner);
                    return true;
                }
                var gate = TooltipDelayMod.Gate;
                var a = gate.Ask(gate.Objects, owner, Time.unscaledTime, Time.frameCount, Settings.Delay, Settings.NextDelay);
                Patches.LogNewTarget(gate.Objects, owner, a, ref _lastLogged);
                if (!a.Show)
                {
                    if (a.EnterWait) HideIfShown(owner);
                    return false;
                }
                Pass(owner);
                return true;
            }
            catch (Exception e)
            {
                TooltipDelayMod.LogOnce("店裡物件提示框的延遲（這一次照原版顯示）", e);
                return true;
            }
        }

        static void Pass(Component owner)
        {
            _shownOwner = owner;
            _hasShown = true;
        }

        /// <summary>切成隱藏的那一刻（Hotkeys）：目前顯示的是店裡的物件時藏起來（HideIfShown）。</summary>
        internal static void HideShownObject()
        {
            if (_hasShown && _shownOwner is TooltipContainer) HideIfShown(_shownOwner);
        }

        /// <summary>
        /// 提示框開著、而且最後放行的就是 owner 時，藏起來。遊戲的 HideTooltip(owner) 在顯示中的 owner 是 null 時也會藏
        /// （例如圖釘模式的操作說明），傳進去的 owner 被銷毀了（== null）也會藏，所以先自己確認，不直接叫。
        /// 比 owner 用參考相等（ReferenceEquals），不靠 Unity 物件的 ==。
        /// 物件被刪掉了不用管：TooltipManager.Update 發現 owner 不見了自己會收起來。
        /// </summary>
        static void HideIfShown(Component owner)
        {
            if (!_hasShown || !ReferenceEquals(_shownOwner, owner) || owner == null) return;
            var tm = TooltipManager._instance;
            if (tm == null) return;
            var go = tm.tooltipGameobject;
            if (go == null || !go.activeSelf) return;
            tm.HideTooltip(owner);
        }
    }
}
