using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ProbablyStolenPrinterChipHelper
{
    /// <summary>
    /// 在新選單的搜尋框打字時，擋掉遊戲不看打字的鍵：
    /// - 空白鍵：StoreUIManager.Update 的 KeyBindHelper.GetKeyDown("advance_dialogue")，和客人對話時會推進對話。
    /// - Esc，遊戲有三條路會收到：
    ///   1. StoreUIManager.Update 的 KeyBindHelper.GetBackDown() → ResolveEscape（收起最上層的視窗或打開遊戲選單）；
    ///      CustomUIManager.HandleEscape 也先叫 GetBackDown（再看 IsTextFieldFocused）。
    ///   2. InputActionManager.UpdateKeys 看 StoreUIManager.IsAnyTyping（→ IsTextFieldFocused）是 false 時，把 Esc 交給 QuickChooseHandler
    ///      （cancelKey），它直接叫 StoreUIManager.ResolveEscape，不經過 GetBackDown。
    ///   TMP 的輸入框按 Esc 時在同一幀先結束編輯、失去焦點（EventSystem 的 Update 裡），所以那一幀遊戲看 IsTextFieldFocused 已經是 false，
    ///   第 2 條路照樣收起選單（1.0.0 實機測試第 22 步的 bug：只擋了 GetBackDown）。
    /// 照簡易待辦的做法（mods/todo 的 InputBlocker）：
    /// - GetKeyDown、GetBackDown 的 Prefix：打字中（含失去焦點後的那一幀）回 false。
    /// - IsTextFieldFocused 的 Postfix：打字中（含失去焦點後的那一幀）也算遊戲的「正在打字」，這一幀按了滑鼠鍵時不改（點別處離開搜尋框的那一下
    ///   不能被當成打字吃掉）。第 2 條路就不會把 Esc 交出去，看遊戲打字判斷的 mod 也跟著不動作。
    /// - ResolveEscape 的 Prefix（保護）：打字中回 false、不跑原版（__result＝true：這一下 Esc 已經用在結束編輯，照遊戲「處理掉了」的語意）。
    /// **只看我們自己的搜尋框**，別的輸入框照原版。簡易待辦也 patch GetKeyDown、GetBackDown、IsTextFieldFocused：Harmony 把兩邊疊起來，
    /// 各自只在自己的輸入框打字時改結果（Prefix 都回 false、Postfix 都只把 false 改成 true），不互相干擾。
    /// 失去焦點後多擋一幀：TMP 的輸入框可能在同一幀先處理 Esc（結束編輯、失去焦點），遊戲之後才讀 Esc，只看這一刻的焦點會漏掉那一下
    /// （簡易待辦的 InputRules.Typing 同一個理由）。所以 Runner 每幀記一次（NewFrame）。
    /// </summary>
    static class SearchKeys
    {
        /// <summary>空白鍵推進對話的綁定 id（StoreUIManager.Update）。</summary>
        const string AdvanceDialogue = "advance_dialogue";

        static int _frame = -1, _lastFocusFrame = -100;
        static bool _typing, _mouseDown, _failed, _mouseFailed;

        // 除錯（mod 資料夾的 debug）：Esc 那一幀每條路被問幾次、擋了幾次，下一幀寫一行 log（實機確認是哪條路收到 Esc）
        static int _escFrame = -1;
        static bool _escTyping, _escFocused;
        static int _escBackAsked, _escBackBlocked, _escResolveCalls, _escResolveBlocked, _escFocusOverridden;
        static long _blockedTotal;

        /// <summary>Runner 每幀叫一次：確保每幀都記錄一次焦點，「失去焦點後多擋一幀」才不會因為某一幀沒有查詢而失效。</summary>
        internal static void NewFrame() => Refresh();

        static void Refresh()
        {
            int f = Time.frameCount;
            if (f == _frame) return;
            _frame = f;
            if (PrinterChipHelperMod.Debug) FlushEscLog(f);
            bool focused = false;
            try { focused = ChipMenu.SearchFocused(); }
            catch (Exception e)
            {
                if (!_failed) PrinterChipHelperMod.LogOnce("判斷搜尋框有沒有焦點", e);
                _failed = true;
            }
            if (focused) _lastFocusFrame = f;
            _typing = f - _lastFocusFrame <= 1;

            // 這一幀有沒有按下任一個滑鼠鍵（IsTextFieldFocused 的 Postfix 用；簡易待辦 InputRules.OverrideTextFieldFocused 同一個理由）。
            // 只在打字中才讀；讀不到就當成沒按（最多是點走搜尋框時那一下被吃掉，不會漏擋鍵盤）
            _mouseDown = false;
            if (_typing)
            {
                try
                {
                    for (int b = 0; b <= 6 && !_mouseDown; b++) _mouseDown = Input.GetMouseButtonDown(b);
                }
                catch (Exception e)
                {
                    _mouseDown = false;
                    if (!_mouseFailed) PrinterChipHelperMod.LogOnce("讀取滑鼠按下", e);
                    _mouseFailed = true;
                }
            }

            if (PrinterChipHelperMod.Debug)
            {
                bool esc = false;
                try { esc = Input.GetKeyDown(KeyCode.Escape); }
                catch (Exception) { }
                if (esc)
                {
                    _escFrame = f;
                    _escTyping = _typing;
                    _escFocused = focused;
                    _escBackAsked = _escBackBlocked = _escResolveCalls = _escResolveBlocked = _escFocusOverridden = 0;
                }
            }
        }

        /// <summary>除錯模式：上一個按了 Esc 的幀結束後，寫一行那一幀的統計。</summary>
        static void FlushEscLog(int frame)
        {
            if (_escFrame < 0 || frame <= _escFrame) return;
            PrinterChipHelperMod.DebugLog($"Esc（第 {_escFrame} 幀）：搜尋框焦點 {(_escFocused ? "有" : "沒有")}、判斷成打字中 {(_escTyping ? "是" : "否")}；"
                + $"GetBackDown 被問 {_escBackAsked} 次（擋 {_escBackBlocked}）、ResolveEscape 被叫 {_escResolveCalls} 次（擋 {_escResolveBlocked}）、"
                + $"IsTextFieldFocused 改成正在打字 {_escFocusOverridden} 次；目前一共擋了 {_blockedTotal} 次"
                + (_escResolveCalls > _escResolveBlocked
                    ? (_escBackAsked > _escBackBlocked ? "（ResolveEscape 放行：GetBackDown 有放行，可能是 StoreUIManager.Update）"
                                                       : "（ResolveEscape 放行：GetBackDown 都擋了，是 QuickChooseHandler 那條路）")
                    : ""));
            _escFrame = -1;
        }

        static bool EscThisFrame => PrinterChipHelperMod.Debug && _escFrame == _frame;

        static bool Typing()
        {
            if (!PrinterChipHelperMod.Ready) return false;
            Refresh();
            return _typing;
        }

        /// <summary>KeyBindHelper.GetKeyDown(id) 的 prefix：打字中、id 是推進對話、而且綁的是鍵盤鍵（不是滑鼠鍵）時回 false。</summary>
        internal static bool KeyDown(string id, ref bool result)
        {
            try
            {
                if (id != AdvanceDialogue || !Typing()) return true;
                var key = KeyBindHelper.Get(id);
                if (key >= KeyCode.Mouse0 && key <= KeyCode.Mouse6) return true;
                result = false;
                return false;
            }
            catch (Exception e)
            {
                PrinterChipHelperMod.LogOnce("打字時擋空白鍵", e);
                return true;
            }
        }

        /// <summary>KeyBindHelper.GetBackDown 的 prefix：打字中回 false（Esc 只結束編輯，TMP 的輸入框自己處理；不收選單、不開遊戲選單）。</summary>
        internal static bool BackDown(ref bool result)
        {
            try
            {
                bool typing = Typing();
                if (EscThisFrame) _escBackAsked++;
                if (!typing) return true;
                if (EscThisFrame)
                {
                    _escBackBlocked++;
                    _blockedTotal++;
                }
                result = false;
                return false;
            }
            catch (Exception e)
            {
                PrinterChipHelperMod.LogOnce("打字時擋 Esc", e);
                return true;
            }
        }

        /// <summary>
        /// StoreUIManager.IsTextFieldFocused 的 postfix：我們的搜尋框打字中（含失去焦點後的那一幀）、而且這一幀沒按滑鼠鍵時，改成 true。
        /// 原本就是 true（搜尋框還有焦點，或別的輸入框）時不動。
        /// </summary>
        internal static void TextFieldFocused(ref bool result)
        {
            try
            {
                if (result || !Typing() || _mouseDown) return;
                result = true;
                if (EscThisFrame) _escFocusOverridden++;
            }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("打字時算成遊戲的「正在打字」", e); }
        }

        /// <summary>
        /// StoreUIManager.ResolveEscape 的 prefix（保護）：打字中不跑原版（不收選單、不開遊戲選單），__result＝true（這一下 Esc 處理掉了：
        /// 遊戲的 ResolveEscape 回 true 表示用掉了這一下，QuickChooseHandler 拿它當「這一幀的輸入處理完了」）。
        /// </summary>
        internal static bool ResolveEscape(ref bool result)
        {
            try
            {
                bool typing = Typing();
                if (EscThisFrame) _escResolveCalls++;
                if (!typing) return true;
                if (EscThisFrame) _escResolveBlocked++;
                _blockedTotal++;
                result = true;
                return false;
            }
            catch (Exception e)
            {
                PrinterChipHelperMod.LogOnce("打字時擋 ResolveEscape", e);
                return true;
            }
        }
    }

    /// <summary>
    /// KeyBindHelper.GetKeyDown(string)。目標用 Prepare＋TargetMethod 找、找不到就略過（Init 記一次警告，只是打字時不擋空白鍵）：
    /// 寫在屬性上的話，遊戲改了這個方法時 PatchAll 丟例外、整個 mod 不能啟用。參數照位置綁（__0）。
    /// </summary>
    [HarmonyPatch]
    static class AdvanceKeyPatch
    {
        internal static MethodInfo Target;

        static MethodInfo Find()
        {
            try { return AccessTools.Method(typeof(KeyBindHelper), "GetKeyDown", new[] { typeof(string) }); }
            catch (Exception) { return null; }
        }

        static bool Prepare()
        {
            try { Target = Find(); }
            catch (Exception) { Target = null; }
            return Target != null;
        }

        static MethodBase TargetMethod() => Target ?? Find();

        static bool Prefix(string __0, ref bool __result) => SearchKeys.KeyDown(__0, ref __result);
    }

    /// <summary>KeyBindHelper.GetBackDown()。寫法同 AdvanceKeyPatch。</summary>
    [HarmonyPatch]
    static class BackKeyPatch
    {
        internal static MethodInfo Target;

        static MethodInfo Find()
        {
            try { return AccessTools.Method(typeof(KeyBindHelper), "GetBackDown", Type.EmptyTypes); }
            catch (Exception) { return null; }
        }

        static bool Prepare()
        {
            try { Target = Find(); }
            catch (Exception) { Target = null; }
            return Target != null;
        }

        static MethodBase TargetMethod() => Target ?? Find();

        static bool Prefix(ref bool __result) => SearchKeys.BackDown(ref __result);
    }

    /// <summary>
    /// StoreUIManager.IsTextFieldFocused()（靜態，回傳 bool）的 Postfix。寫法同 AdvanceKeyPatch；回傳型別不是 bool 時也當成找不到
    /// （__result 綁不上的話 PatchAll 丟例外）。找不到時打字時按 Esc 照樣可能走 QuickChooseHandler 那條路（ResolveEscape 的保護還在）。
    /// </summary>
    [HarmonyPatch]
    static class TextFieldFocusedPatch
    {
        internal static MethodInfo Target;

        static MethodInfo Find()
        {
            try
            {
                var m = AccessTools.Method(typeof(StoreUIManager), "IsTextFieldFocused", Type.EmptyTypes);
                return m != null && m.ReturnType == typeof(bool) ? m : null;
            }
            catch (Exception) { return null; }
        }

        static bool Prepare()
        {
            try { Target = Find(); }
            catch (Exception) { Target = null; }
            return Target != null;
        }

        static MethodBase TargetMethod() => Target ?? Find();

        static void Postfix(ref bool __result) => SearchKeys.TextFieldFocused(ref __result);
    }

    /// <summary>StoreUIManager.ResolveEscape()（回傳 bool）的 Prefix。寫法同 TextFieldFocusedPatch。</summary>
    [HarmonyPatch]
    static class ResolveEscapePatch
    {
        internal static MethodInfo Target;

        static MethodInfo Find()
        {
            try
            {
                var m = AccessTools.Method(typeof(StoreUIManager), "ResolveEscape", Type.EmptyTypes);
                return m != null && m.ReturnType == typeof(bool) ? m : null;
            }
            catch (Exception) { return null; }
        }

        static bool Prepare()
        {
            try { Target = Find(); }
            catch (Exception) { Target = null; }
            return Target != null;
        }

        static MethodBase TargetMethod() => Target ?? Find();

        static bool Prefix(ref bool __result) => SearchKeys.ResolveEscape(ref __result);
    }
}
