using System;
using System.Collections.Generic;
using System.Reflection;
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

        /// <summary>
        /// 除錯模式：這個攔截點第一次被問到、而且除錯標記已經讀過時，印一次那個方法上所有 prefix 的先後（組字在 PrefixOrder）。除錯標記在第一個場景載入或第一幀才讀到，那時所有 mod 都載入完了；之後才掛上的 patch 不會反映。
        /// 正式版（沒有除錯標記）讀到標記後只把 done 設起來，之後每次只多看一個 static 旗標（呼叫的人先看 done）。
        /// 原方法從這個 mod 自己掛上的方法裡找（Harmony.GetPatchedMethods，LogPatches 也這樣列），不用 __originalMethod 參數：
        /// Harmony 每次呼叫都要替那個參數查一次 MethodBase，正式版也會付；也不另外用 GetMethod 查（protected 的 OnEventUpdate 要帶 BindingFlags）。
        /// 順序用 Harmony 公開的 PatchProcessor.GetSortedPatchMethods：產生替換方法時用的同一個排序（優先度、同分照註冊先後、before／after），
        /// 不自己照抄規則。排好的是 MethodInfo，由 PrefixOrder.Match 用 PatchMethod 對回 Patch 拿 owner 與優先度；對不回、或同一個方法
        /// 註冊了幾次而 owner／優先度不同時，那幾個位置標成不明（照 Harmony 的順序列）。
        /// 出錯只寫一行除錯 log，不影響攔截本身。遊戲換了 Harmony、用到的成員不見時，例外會在呼叫這個方法時（JIT）就丟出來，
        /// 這裡的 try 接不到，所以呼叫的人另外包一層、出錯時把 done 設起來。
        /// </summary>
        internal static void LogPrefixOrderOnce(ref bool done, string label, Type target, string method, Type ours)
        {
            if (done || !TooltipDelayMod.DebugChecked) return;
            done = true;
            if (!TooltipDelayMod.Debug) return;
            try
            {
                MethodBase original = null;
                foreach (var m in new Harmony(TooltipDelayMod.HarmonyId).GetPatchedMethods())
                    if (m.DeclaringType == target && m.Name == method)
                    {
                        original = m;
                        break;
                    }
                if (original == null)
                {
                    TooltipDelayMod.DebugLog($"{label}：這個 mod 掛上的方法裡找不到它，不列 prefix 的先後");
                    return;
                }
                var info = Harmony.GetPatchInfo(original);
                var list = new List<PrefixInfo>();
                if (info != null && info.Prefixes.Count > 0)
                {
                    var prefixes = new Patch[info.Prefixes.Count];
                    info.Prefixes.CopyTo(prefixes, 0);
                    // 只把 Harmony 的型別轉進去，對回哪一次註冊的規則在 PrefixOrder.Match（同一個方法註冊多次時的處理也在那裡）
                    var registered = new List<RegisteredPatch>();
                    foreach (var p in prefixes) registered.Add(new RegisteredPatch(p.PatchMethod, p.owner, p.priority));
                    var sorted = new List<SortedMethod>();
                    foreach (var pm in PatchProcessor.GetSortedPatchMethods(original, prefixes))
                    {
                        string name = pm == null ? "（找不到方法）" : $"{(pm.DeclaringType != null ? pm.DeclaringType.Name : "")}.{pm.Name}";
                        bool skips = pm != null && pm.ReturnType == typeof(bool);
                        bool isOurs = pm != null && pm.DeclaringType == ours;
                        sorted.Add(new SortedMethod(pm, name, skips, isOurs));
                    }
                    list = PrefixOrder.Match(sorted, registered);
                }
                foreach (var line in PrefixOrder.Describe(label, list)) TooltipDelayMod.DebugLog(line);
            }
            catch (Exception e) { TooltipDelayMod.DebugLog($"{label}：列出 prefix 的先後失敗：{e.Message}"); }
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
    /// 排第一（HarmonyPriority.First）：別的 mod 的 prefix 回傳 false 跳過原方法時，Harmony 也不叫排在它後面、
    /// 會影響原方法的 prefix（回傳 bool 的都算，我們也是）。沒被叫到的幀在規則看來是斷了，斷超過 0.1 秒就重新計時、藏提示框：
    /// 效能核心 0.5.2 的節流排在前面時，滑鼠停著不動提示框永遠出不來。
    /// 預設的優先度下誰先跑看載入順序（每台電腦不同），所以自己排第一；我們放行之後別的 mod 照樣可以節流。
    /// Priority.First 是 800：同樣 800（或更高）、比我們先載入的回傳 bool 的 prefix 仍會排在我們前面（同分照註冊先後），除錯 log 看得到。
    /// </summary>
    [HarmonyPatch(typeof(ItemTooltipHandler), "OnEventUpdate")]
    [HarmonyPriority(Priority.First)]
    static class ItemTooltipPatch
    {
        static object _lastLogged;
        /// <summary>除錯模式的 prefix 先後印過了（Patches.LogPrefixOrderOnce）。</summary>
        static bool _orderLogged;

        static bool Prefix(ref bool __result)
        {
            if (!TooltipDelayMod.Ready) return true;
            if (!_orderLogged)
            {
                // 另外包一層、不放進下面計時的 try：失敗時那邊會每幀走 catch、放行，延遲等於失效（LogPrefixOrderOnce 的註解）
                try
                {
                    Patches.LogPrefixOrderOnce(ref _orderLogged, "攔截 ① ItemTooltipHandler.OnEventUpdate", typeof(ItemTooltipHandler), "OnEventUpdate",
                        typeof(ItemTooltipPatch));
                }
                catch (Exception e)
                {
                    _orderLogged = true;
                    TooltipDelayMod.DebugLog($"攔截 ①：列出 prefix 的先後失敗：{e.Message}");
                }
            }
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
    /// 也記下顯示中的是誰（_shownOwner，Postfix 照遊戲實際的 tooltipOwner 記）：藏的時候只在目前顯示的就是那個物件時才藏（HideIfShown）。
    /// 排第一（HarmonyPriority.First）：理由和 ① 一樣，別的 mod 的 prefix 跳過原方法的幀我們不被叫到，計時會斷。
    /// 目前沒有已知的 mod 在這個方法上跳過原方法，先排好，免得以後有 mod 在這裡節流時壞在同一個地方。
    /// Priority.First 是 800：同樣 800（或更高）、比我們先載入的回傳 bool 的 prefix 仍會排在我們前面（同分照註冊先後），除錯 log 看得到。
    /// </summary>
    [HarmonyPatch(typeof(TooltipManager), nameof(TooltipManager.SetAndShowTooltip), typeof(string), typeof(Component))]
    [HarmonyPriority(Priority.First)]
    static class TooltipManagerPatch
    {
        static object _lastLogged;
        /// <summary>除錯模式的 prefix 先後印過了（Patches.LogPrefixOrderOnce）。</summary>
        static bool _orderLogged;
        /// <summary>上一次 SetAndShowTooltip 之後遊戲實際記的 owner（任何型別，含 null；Postfix 記）：提示框開著時顯示的就是它。</summary>
        static Component _shownOwner;
        static bool _hasShown;

        static bool Prefix(Component owner)
        {
            if (!TooltipDelayMod.Ready) return true;
            if (!_orderLogged)
            {
                // 另外包一層、不放進下面計時的 try（同攔截 ①）
                try
                {
                    Patches.LogPrefixOrderOnce(ref _orderLogged, "攔截 ② TooltipManager.SetAndShowTooltip(string, Component)", typeof(TooltipManager),
                        nameof(TooltipManager.SetAndShowTooltip), typeof(TooltipManagerPatch));
                }
                catch (Exception e)
                {
                    _orderLogged = true;
                    TooltipDelayMod.DebugLog($"攔截 ②：列出 prefix 的先後失敗：{e.Message}");
                }
            }
            try
            {
                if (!(owner is TooltipContainer)) return true;
                var gate = TooltipDelayMod.Gate;
                var a = gate.Ask(gate.Objects, owner, Time.unscaledTime, Time.frameCount, Settings.Delay, Settings.NextDelay);
                Patches.LogNewTarget(gate.Objects, owner, a, ref _lastLogged);
                if (!a.Show)
                {
                    if (a.EnterWait) HideIfShown(owner);
                    return false;
                }
                return true;
            }
            catch (Exception e)
            {
                TooltipDelayMod.LogOnce("店裡物件提示框的延遲（這一次照原版顯示）", e);
                return true;
            }
        }

        /// <summary>
        /// 每次 SetAndShowTooltip 之後，照遊戲實際記的 owner（TooltipManager 的私有欄位 tooltipOwner，Harmony 的 ___ 注入，一鍵關窗也這樣讀）
        /// 記下顯示中的是誰（_shownOwner）。不在 prefix 放行時就記（1.0.1 的寫法）：排在我們後面的別的 mod 的 bool prefix 回傳 false 時
        /// 原方法不跑，遊戲顯示的還是上一個 owner，我們記的卻換了；之後 HideIfShown 以為顯示的是它、叫遊戲的 HideTooltip(owner)，
        /// 遊戲在 tooltipOwner 是 null（例如圖釘的操作說明）時照樣藏，會把不該藏的藏掉（GPT 發布審查 2026-12-13 #1）。
        /// 1.0.2 排第一之後，排在我們後面的 mod 變多，所以改成看結果。
        /// 讀遊戲的欄位、不看 __runOriginal（1.0.2 審查後第二輪）：被節流的 mod 擋下時記的是遊戲還在顯示的上一個；別的 mod 自己接手顯示、
        /// 又照遊戲的寫法設了 tooltipOwner 時也對得上；我們自己擋下時記的也是遊戲現在的（等於原本的）。
        /// 原方法丟例外時 postfix 不跑：遊戲第一行就換了 owner，我們記的會落後到下一次呼叫（遊戲本身出錯才會遇到，不另外處理）。
        /// 出錯 LogOnce、不影響遊戲。
        /// </summary>
        static void Postfix(Component ___tooltipOwner)
        {
            if (!TooltipDelayMod.Ready) return;
            try
            {
                _shownOwner = ___tooltipOwner;
                _hasShown = true;
            }
            catch (Exception e) { TooltipDelayMod.LogOnce("記下店裡物件提示框顯示的是誰", e); }
        }

        /// <summary>切成隱藏的那一刻（Hotkeys）：目前顯示的是店裡的物件時藏起來（HideIfShown）。</summary>
        internal static void HideShownObject()
        {
            if (_hasShown && _shownOwner is TooltipContainer) HideIfShown(_shownOwner);
        }

        /// <summary>
        /// 提示框開著、而且顯示中的（Postfix 照遊戲的 tooltipOwner 記的）就是 owner 時，藏起來。遊戲的 HideTooltip(owner) 在顯示中的 owner 是 null 時也會藏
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
