using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace ProbablyStolenCompactorTooltip
{
    // 拖曳時的提示。拖曳走遊戲的 ItemMouseDragHandler.Drag，不經過 ItemSelectHandler：
    // - 能用時遊戲用 RichTextGenerator.UseItemOnOtherItem 組綠字：記下那次的手上、目標與 builder，Build 時照樣在最後加我們的那一行。
    // - 不能用時遊戲什麼都不叫（提示框停在上一次的字）：遊戲沒組提示、目標又是三種情況之一，就自己補一個提示（紅字＋我們的那一行）。
    // 兩個目標都用 Prepare＋TargetMethod（照繁中 mod 的 TextAnimatorPatch）：Drag 是 private、UseItemOnOtherItem 也可能改，
    // 寫在屬性上的話找不到時 PatchAll 丟例外、整個 mod 不能啟用；這樣找不到只少拖曳這部分，使用／裝備照樣有。
    // 目標用 typeof＋字面的名稱與參數型別找，參數型別寫死：簽名變了就不掛（不會綁錯 __0、__1、__4 那幾個位置的參數）。

    /// <summary>ItemMouseDragHandler.Drag(Vector3)：滑鼠移動、捲動時遊戲才叫（不是每幀），每次重組拖曳的提示。</summary>
    [HarmonyPatch]
    static class DragPatch
    {
        /// <summary>給 log 看的名稱。</summary>
        internal const string Target = "ItemMouseDragHandler.Drag(Vector3)";
        /// <summary>Prepare 找到目標了沒（Init 時沒找到就記一行警告；Prepare 跑的時候還沒有 log）。</summary>
        internal static bool Found;

        static MethodBase Find()
        {
            try { return AccessTools.Method(typeof(ItemMouseDragHandler), "Drag", new[] { typeof(Vector3) }); }
            catch (Exception) { return null; }
        }

        // 型別不見時載入型別的例外可能在 JIT Find 的時候丟出來（Find 裡面的 try 接不到），所以這裡再包一層（同繁中 mod）
        static bool Prepare()
        {
            try { Found = Find() != null; }
            catch (Exception) { Found = false; }
            return Found;
        }

        static MethodBase TargetMethod() => Find();

        /// <summary>
        /// 這個 patch 自己的關閉旗標（照 BuildPatch）：Missing*／TypeLoad 時設，之後 Prefix、Postfix 直接 return。
        /// 平常和 DragTooltip.Disabled 一起設；萬一 DragTooltip 型別本身載入失敗（讀它的 Disabled、呼叫它的方法就丟例外），
        /// 靠這個旗標停手。Harmony 會把 patch 方法丟出的例外 rethrow，遊戲的原方法跟著失敗，所以 patch 方法裡的例外一律接住。
        /// </summary>
        static bool _off;

        static void Prefix(ItemMouseDragHandler __instance)
        {
            if (!CompactorTooltipMod.Ready || _off) return;
            try
            {
                if (!DragTooltip.Disabled) DragTooltip.BeforeDrag(__instance);
            }
            catch (Exception e) when (e is MissingMemberException || e is TypeLoadException) { Off(e); }
            catch (Exception e) { CompactorTooltipMod.LogOnce("拖曳開始時的記錄", e); }
        }

        static void Postfix(ItemMouseDragHandler __instance)
        {
            if (!CompactorTooltipMod.Ready || _off) return;
            try
            {
                if (!DragTooltip.Disabled) DragTooltip.AfterDrag(__instance);
            }
            catch (Exception e) when (e is MissingMemberException || e is TypeLoadException) { Off(e); }
            catch (Exception e) { CompactorTooltipMod.LogOnce("拖曳時補提示", e); }
        }

        /// <summary>
        /// Drag 丟例外時 Postfix 不會跑；Finalizer 一定跑，「拖曳中」一定清掉（void：不改原本的例外）。
        /// 內容包 try：Finalizer 自己丟例外的話 Harmony 會往外丟，遊戲的 Drag 每次都失敗、整個拖曳壞掉。
        /// </summary>
        static void Finalizer()
        {
            try
            {
                if (!_off) DragTooltip.EndDragCall();
            }
            catch (Exception) { _off = true; }
        }

        /// <summary>關掉：先設自己的旗標，再試著設 DragTooltip.Disabled 與記警告（DragTooltip 載入失敗時那一步也會丟，接住只記一次）。</summary>
        static void Off(Exception e)
        {
            _off = true;
            try { DragTooltip.Disable(e); }
            catch (Exception e2) { CompactorTooltipMod.LogOnce("關掉拖曳的部分", e2); }
        }
    }

    /// <summary>RichTextGenerator.UseItemOnOtherItem：拖曳時能用的綠字（遊戲只有 Drag 這一處叫它）。Clear、組字、最後 Build。</summary>
    [HarmonyPatch]
    static class UseItemPatch
    {
        internal const string Target = "RichTextGenerator.UseItemOnOtherItem";
        internal static bool Found;

        static MethodBase Find()
        {
            try
            {
                return AccessTools.Method(typeof(RichTextGenerator), "UseItemOnOtherItem",
                    new[] { typeof(GameItem), typeof(GameItem), typeof(SlotMarker), typeof(bool), typeof(RichTextBuilder) });
            }
            catch (Exception) { return null; }
        }

        static bool Prepare()
        {
            try { Found = Find() != null; }
            catch (Exception) { Found = false; }
            return Found;
        }

        static MethodBase TargetMethod() => Find();

        // 參數照位置拿（__0 sourceItem、__1 targetItem、__4 customBuilder），不照名稱：遊戲改了參數名時，
        // 照名稱綁不上會讓整個 PatchAll 丟例外；位置與型別由 Find 寫死的參數型別保證
        /// <summary>
        /// 這個 patch 自己的關閉旗標（照 BuildPatch）：Missing*／TypeLoad 時設，之後 Prefix 直接 return。
        /// 平常和 DragTooltip.Disabled 一起設；萬一 DragTooltip 型別本身載入失敗（讀它的 Disabled、呼叫它的方法就丟例外），
        /// 靠這個旗標停手。Harmony 會把 patch 方法丟出的例外 rethrow，遊戲的原方法跟著失敗，所以 patch 方法裡的例外一律接住。
        /// </summary>
        static bool _off;

        static void Prefix(GameItem __0, GameItem __1, RichTextBuilder __4)
        {
            if (!CompactorTooltipMod.Ready || _off) return;
            try
            {
                if (!DragTooltip.Disabled) DragTooltip.BeforeUse(__0, __1, __4);
            }
            catch (Exception e) when (e is MissingMemberException || e is TypeLoadException) { Off(e); }
            catch (Exception e) { CompactorTooltipMod.LogOnce("拖曳時記下綠字的 builder", e); }
        }

        /// <summary>
        /// 不管成功或丟例外都清掉記下的 builder，之後別的 Build 不會誤中（void：不改原本的例外）。
        /// 內容包 try：Finalizer 自己丟例外的話 Harmony 會往外丟，遊戲拖曳時的綠字每次都失敗。
        /// </summary>
        static void Finalizer()
        {
            try
            {
                if (!_off) DragTooltip.AfterUse();
            }
            catch (Exception) { _off = true; }
        }

        /// <summary>關掉：同 DragPatch.Off。</summary>
        static void Off(Exception e)
        {
            _off = true;
            try { DragTooltip.Disable(e); }
            catch (Exception e2) { CompactorTooltipMod.LogOnce("關掉拖曳的部分", e2); }
        }
    }

    /// <summary>拖曳那條路的狀態與動作。</summary>
    static class DragTooltip
    {
        /// <summary>
        /// 拖曳這部分關掉了：讀 ItemMouseDragHandler 的私有欄位失敗，或用到的遊戲成員不見了（MissingMemberException、TypeLoadException）。
        /// 使用／裝備那條另外看 CompactorTooltip.Disabled，不受影響。
        /// </summary>
        internal static bool Disabled;

        // Build 的 Prefix（全遊戲的提示框都在叫）只比這幾個靜態欄位，要便宜
        /// <summary>正在遊戲的 Drag 裡面（Prefix 設、Finalizer 清）。</summary>
        internal static bool Dragging;
        /// <summary>這次 Drag 的 handler 的 builder：遊戲拖曳時的提示都用它組。</summary>
        internal static RichTextBuilder DragBuilder;
        /// <summary>這次 Drag 遊戲有沒有用 DragBuilder 組提示（不管哪一種）。</summary>
        internal static bool GameBuilt;
        /// <summary>正在 UseItemOnOtherItem 裡面時它的 customBuilder（Prefix 設、Finalizer 清；Build 時用掉就清）。</summary>
        internal static RichTextBuilder UseBuilder;
        static GameItem _useTool, _useTarget;

        /// <summary>
        /// 畫面上是我們補的提示（之後遊戲沒組提示、又不是三種情況時要收掉）；_ownTool 是那時拖的東西。
        /// 兩個一起設（補成功時）、一起清（ClearOwnMark）。
        /// </summary>
        static bool _ownShown;
        static GameItem _ownTool;
        /// <summary>自己補提示用的 builder（和遊戲的都不是同一個，Build 的 Prefix 不會誤中）。</summary>
        static RichTextBuilder _own;

        // ItemMouseDragHandler 的私有欄位：組提示的 builder、拖著的 currentItem、這次 Drag 結尾寫好的目標 lastItem。
        // 型別參數都是遊戲的型別，遊戲的掃描不算 reflection-external（同 CompactorTooltip）。第一次用到時才建。
        static AccessTools.FieldRef<ItemMouseDragHandler, RichTextBuilder> _builderRef;
        static AccessTools.FieldRef<ItemMouseDragHandler, GameItemElement> _currentItemRef;
        static AccessTools.FieldRef<ItemMouseDragHandler, GameItem> _lastItemRef;

        /// <summary>遊戲可能改了用到的成員：關掉拖曳這部分、記一次警告。</summary>
        internal static void Disable(Exception e)
        {
            if (Disabled) return;
            Disabled = true;
            Dragging = false;
            UseBuilder = null;
            // 關掉以後 AfterDrag 不會再跑，記號與那時拖的東西在這裡放掉（不然那個物品一直收不回來）
            ClearOwnMark();
            CompactorTooltipMod.Log.Warning($"遊戲可能改了拖曳時的提示（{e.GetType().Name}：{e.Message}），拖曳時先不加壓塊數量，提示照原版");
        }

        static bool EnsureRefs()
        {
            if (_builderRef != null) return true;
            try
            {
                _builderRef = AccessTools.FieldRefAccess<ItemMouseDragHandler, RichTextBuilder>("builder");
                _currentItemRef = AccessTools.FieldRefAccess<ItemMouseDragHandler, GameItemElement>("currentItem");
                _lastItemRef = AccessTools.FieldRefAccess<ItemMouseDragHandler, GameItem>("lastItem");
                return true;
            }
            catch (Exception e)
            {
                _builderRef = null;
                Disabled = true;
                CompactorTooltipMod.Log.Warning($"讀不到遊戲拖曳時的提示（ItemMouseDragHandler 的欄位可能改名了），拖曳時先不加壓塊數量，提示照原版：{e.Message}");
                return false;
            }
        }

        /// <summary>Drag 開始：記「拖曳中」與這個 handler 的 builder，「遊戲組了提示」先設成 false。</summary>
        internal static void BeforeDrag(ItemMouseDragHandler handler)
        {
            if (handler == null || !EnsureRefs()) return;
            DragBuilder = _builderRef(handler);
            GameBuilt = false;
            Dragging = true;
        }

        /// <summary>Drag 結束（Finalizer）：不管有沒有例外都清掉，之後的 Build 不會被當成拖曳的提示。</summary>
        internal static void EndDragCall()
        {
            Dragging = false;
            DragBuilder = null;
        }

        internal static void BeforeUse(GameItem tool, GameItem target, RichTextBuilder builder)
        {
            if (builder == null) return;
            _useTool = tool;
            _useTarget = target;
            UseBuilder = builder;
        }

        internal static void AfterUse()
        {
            UseBuilder = null;
            _useTool = null;
            _useTarget = null;
        }

        /// <summary>
        /// Build 的 Prefix 先叫這裡（篩選段，全遊戲每次 Build 都會跑）：只比靜態欄位與參考，不配置、不碰 MaterialCompactorHelper。
        /// - 是 UseItemOnOtherItem 記下的 builder：綠字組好了，用記下的手上與目標加我們的那一行（第二段 AppendLine）。用掉就清，
        ///   同一次 UseItemOnOtherItem 不會加兩遍。
        /// - 是這次 Drag 的 builder：記「遊戲組了提示」。
        /// 回傳 true＝是拖曳的 builder（使用／裝備那條不用再比）。
        /// </summary>
        internal static bool OnBuild(RichTextBuilder builder)
        {
            bool drag = Dragging && ReferenceEquals(builder, DragBuilder);
            if (drag) GameBuilt = true;
            if (UseBuilder == null || !ReferenceEquals(builder, UseBuilder)) return drag;

            GameItem tool = _useTool, target = _useTarget;
            UseBuilder = null;
            _useTool = null;
            _useTarget = null;
            if (tool == null || target == null || ReferenceEquals(tool, target)) return true;
            CompactorTooltipMod.EnsureDebugFlag();
            CompactorTooltip.AppendLine(builder, tool, target, CompactorTooltip.SourceDrag);
            return true;
        }

        /// <summary>
        /// Drag 跑完（Postfix）：遊戲沒組提示、目標是三種情況之一、而且遊戲說不能用，就自己補；
        /// 畫面上是我們補的、這次又不該補就收掉（不留過期的字）。
        /// 規則在 DragRules.Decide（離線測）。NoInlining：用到的遊戲成員不見時，JIT 失敗留在這裡、由 Postfix 接住只關掉拖曳。
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void AfterDrag(ItemMouseDragHandler handler)
        {
            if (!Dragging || handler == null) return;   // BeforeDrag 沒跑完（欄位讀不到）
            bool dragging = handler.IsDraggingItem;
            GameItemElement tool = dragging ? _currentItemRef(handler) : null;
            GameItem target = dragging ? _lastItemRef(handler) : null;
            // 換了拖的東西（上一次拖曳結束時遊戲 EndDrag 自己收了提示框）：先前的記號不算。
            // 記號清掉時 _ownTool 也是 null，下一次這裡比不中、再清一次，結果一樣
            if (tool == null || !ReferenceEquals(tool, _ownTool)) ClearOwnMark();

            CompactorTooltip.Line? line = null;
            bool candidate = dragging && !GameBuilt && tool != null && target != null && !ReferenceEquals(tool, target);
            // 補之前自己再問一次遊戲能不能用：補的紅字寫的是「無法使用」，要和遊戲的判斷一致。
            // 實機 log 看過一次：拖著空的廢料壓塊機在能壓的垃圾上，有一次 Drag 跑完時遊戲沒組提示、lastItem 卻是那個垃圾，
            // 就補了「無法對垃圾使用…！」（前後都是正常的綠字）。原版的 Drag 拖曳中不會這樣，原因沒查到（可能是別的 mod 跳過了
            // Drag 本體、lastItem 是上一次的）。能用就當成「不是要補的情況」，照 DragRules：畫面上是我們補的就收掉，不是就不動
            // 正常情況下遊戲剛在 Drag 裡用同一個條件判斷過，這裡幾乎都是多餘的；除錯模式下擋掉時記一行，
            // 實機才分得出漏洞是沒再發生、還是發生了被擋下來
            if (candidate && tool.MayTarget(target) && tool.CanTarget(target))
            {
                candidate = false;
                if (CompactorTooltipMod.Debug) LogBlocked(tool, target);
            }
            else _lastBlocked = null;
            if (candidate) line = CompactorTooltip.Compose(tool, target, CompactorTooltip.SourceDragOwn);

            switch (DragRules.Decide(dragging && tool != null, GameBuilt, line.HasValue, _ownShown))
            {
                case DragAction.ShowOwn:
                    if (ShowOwn(handler, tool, target, line.Value))
                    {
                        _ownShown = true;
                        _ownTool = tool;
                    }
                    break;
                case DragAction.HideOwn:
                    var overlay = OverlayHandler.current;
                    if (overlay != null) overlay.HideTooltip();
                    ClearOwnMark();
                    break;
                case DragAction.ClearMark:
                    ClearOwnMark();
                    break;
            }
        }

        /// <summary>
        /// 清掉「畫面上是我們補的」記號，連那時拖的東西一起放掉：靜態欄位留著上一個工具的話，那個物品（和連著的格子）收不回來。
        /// 放開滑鼠時遊戲走 EndDrag、不再叫 Drag，所以拖曳結束後最多留到下一次拖曳（按住物品移動滑鼠）才在這裡放掉；
        /// 只留一個、不會越積越多，不為了這個另外攔 EndDrag。
        /// </summary>
        static void ClearOwnMark()
        {
            _ownShown = false;
            _ownTool = null;
        }

        /// <summary>除錯模式：上一次記的「能用、不補」（同一個目標連續擋掉不洗版；沒擋掉時清掉，下次擋掉會再記）。</summary>
        static string _lastBlocked;

        static void LogBlocked(GameItem tool, GameItem target)
        {
            string s = $"（{CompactorTooltip.SourceDrag}）遊戲沒組提示但能用，不補：{tool.identifier} 指著 {target.identifier}";
            if (s == _lastBlocked) return;
            _lastBlocked = s;
            CompactorTooltipMod.DebugLog(s);
        }

        /// <summary>
        /// 自己補的提示：先寫遊戲的紅字「無法對…使用…！」（和 ItemSelectHandler 紅字那行同一個寫法），再加我們的那一行；
        /// 位置照 Drag 算 localTranslation 的公式（拖著的東西寬度的一半，int 乘除照遊戲）。
        /// </summary>
        static bool ShowOwn(ItemMouseDragHandler handler, GameItemElement tool, GameItem target, CompactorTooltip.Line line)
        {
            var overlay = OverlayHandler.current;
            if (overlay == null) return false;
            if (_own == null) _own = new RichTextBuilder(60);
            _own.Clear();
            _own.Add(LocHelper.GetLocalizedMechanic("mech_drag_cant_use_on", tool.GetDisplayName(preferCustomName: true), target.GetDisplayName(preferCustomName: true)),
                RenderHandler.ColorPalette.Red);
            CompactorTooltip.AddLine(_own, line);
            Vector2 localTranslation = handler.tooltipTranslation + new Vector2(tool.tempShape.globalWidth * UISettings.current.gridSize / 2, 0f);
            overlay.ShowTooltip(Input.mousePosition, localTranslation, _own.Build());
            return true;
        }
    }
}
