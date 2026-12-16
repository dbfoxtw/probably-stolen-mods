using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace ProbablyStolenCompactorTooltip
{
    // 攔截用 [HarmonyPatch] 屬性：遊戲的 mod 載入器在 Init 之前就用自己的 Harmony（id 是 mod.dbfoxtw.compactor-tooltip）PatchAll。
    // 目標用 typeof＋nameof：遊戲的掃描只檢查屬性的目標是不是遊戲自己的類別，不算 reflection-external；
    // 屬性寫死的目標不存在時 PatchAll 會丟例外、整個 mod 不能啟用，由 check 的「官方掃描」離線確認都找得到。
    // 拖曳的兩個攔截（DragTooltip.cs）用 Prepare＋TargetMethod，找不到只少拖曳、mod 照樣啟用。
    // PatchAll 在 Init 之前，攔截先看 CompactorTooltipMod.Ready；攔截裡的例外都接住、記一次，一行都不加，提示照原版。

    static class Patches
    {
        /// <summary>
        /// 預期掛上的方法數（CompactorTooltipMod.LogPatches 比對）：RichTextBuilder.Build、ItemMouseDragHandler.Drag、
        /// RichTextGenerator.UseItemOnOtherItem。拖曳的兩個找不到時少掛，log 會寫警告。
        /// </summary>
        internal const int Expected = 3;
    }

    /// <summary>
    /// 在拿著東西時滑鼠旁的提示最後加壓塊數量。兩條路都經過這裡：
    /// - 使用／裝備（ItemSelectHandler.OnEventUpdate）：每幀 Clear 自己的 builder、加物品行為的提示、白字「對…使用…」或紅字
    ///   「無法對…使用…！」，最後 Build 交給 OverlayHandler.ShowTooltip。白字、紅字兩條分支都在 Build 這裡處理（紅字那條後面
    ///   沒有遊戲自己的呼叫可以接），加的行排在最後；Build 的結果每幀一樣時 ShowTooltip 的快取照常有效，不會每幀重排版。
    /// - 拖曳（ItemMouseDragHandler.Drag）：能用時遊戲經過 RichTextGenerator.UseItemOnOtherItem 組綠字，
    ///   這裡認那個 builder 加行；也記下「這次遊戲有沒有組提示」給 DragTooltip 判斷要不要自己補。
    /// 全遊戲的提示框都會叫 Build，所以只做最便宜的比對（幾個靜態欄位與參考比較）擋掉其他的；兩條路各自包 try，
    /// 一條出錯只關掉那一條。
    /// </summary>
    [HarmonyPatch(typeof(RichTextBuilder), nameof(RichTextBuilder.Build))]
    static class BuildPatch
    {
        /// <summary>
        /// 這裡自己的關閉旗標：Missing*／TypeLoad 時設。平常和 DragTooltip.Disabled、CompactorTooltip.Disabled 一起設；
        /// 萬一連那兩個類別本身都載入失敗（讀它們的 Disabled 就丟例外），靠這兩個旗標停手，不會每次 Build 都丟一次例外。
        /// </summary>
        static bool _dragOff, _selectOff;

        static void Prefix(RichTextBuilder __instance)
        {
            if (!CompactorTooltipMod.Ready) return;
            // Disabled 也在 try 裡面讀：萬一型別初始化失敗，例外也不會穿出 Prefix、弄壞遊戲的提示框
            if (!_dragOff)
            {
                try
                {
                    if (!DragTooltip.Disabled && DragTooltip.OnBuild(__instance)) return;
                }
                catch (Exception e) when (e is MissingMemberException || e is TypeLoadException)
                {
                    // 遊戲拿掉或改了用到的成員（JIT 第二段時才發現）：每次都會再丟一次，只關掉拖曳這部分
                    _dragOff = true;
                    try { DragTooltip.Disable(e); }
                    catch (Exception e2) { CompactorTooltipMod.LogOnce("關掉拖曳的部分", e2); }
                }
                catch (Exception e) { CompactorTooltipMod.LogOnce("拖曳時在提示加壓塊數量", e); }
            }

            if (_selectOff) return;
            try
            {
                if (CompactorTooltip.Disabled) return;
                CompactorTooltip.Append(__instance);
            }
            catch (Exception e) when (e is MissingMemberException || e is TypeLoadException)
            {
                // 同上，只關掉使用／裝備這部分
                _selectOff = true;
                try { CompactorTooltip.Disable(e); }
                catch (Exception e2) { CompactorTooltipMod.LogOnce("關掉使用、裝備的部分", e2); }
            }
            catch (Exception e) { CompactorTooltipMod.LogOnce("在滑鼠旁的提示加壓塊數量", e); }
        }
    }

    /// <summary>判斷四種情況、組字、加進遊戲的 builder；使用／裝備那條路的篩選。</summary>
    static class CompactorTooltip
    {
        /// <summary>壓、併入（工具併壓塊）、手動加（散材料加進壓塊）、併壓塊（壓塊併壓塊，遊戲 1.0.1.6 起）。</summary>
        enum Situation { None, Pack, Merge, AddByHand, MergeBlock }

        /// <summary>
        /// 遊戲有沒有「壓塊併壓塊」（1.0.1.6 起）：第一次遇到拿壓塊指著同種壓塊時才算（MergeBlockSupported），之後用存著的結果。
        /// </summary>
        static bool _mergeBlockChecked, _mergeBlockSupported;
        /// <summary>版本判斷丟了例外（API 不見了）：除錯 log 照實寫「判斷失敗」，不寫成「1.0.1.6 以前」。</summary>
        static bool _mergeBlockFailed;
        /// <summary>除錯模式下版本判斷的結果記過了沒（和算的時候分開記：算的時候除錯標記還沒讀到也補得上）。</summary>
        static bool _mergeBlockLogged;

        /// <summary>除錯 log 的摘要前面標的來源（分得出是哪條路加的）。</summary>
        internal const string SourceSelect = "使用／裝備";
        internal const string SourceDrag = "拖曳";
        internal const string SourceDragOwn = "拖曳（自己補的提示）";

        /// <summary>
        /// 使用／裝備這條路關掉了：讀 ItemSelectHandler 的私有欄位失敗（遊戲改名），或第二段用到的遊戲成員不見了
        /// （MissingMemberException、TypeLoadException）。之後這條一律放行，提示照原版；拖曳那條另外看 DragTooltip.Disabled。
        /// </summary>
        internal static bool Disabled;

        /// <summary>遊戲可能改了用到的成員：關掉使用／裝備這條、記一次警告（之後不會再進來，不會洗版）。</summary>
        internal static void Disable(Exception e)
        {
            if (Disabled) return;
            Disabled = true;
            CompactorTooltipMod.Log.Warning($"遊戲可能改了這個 mod 用到的地方（{e.GetType().Name}：{e.Message}），使用或裝備工具時先不加壓塊數量，提示照原版");
        }

        // ItemSelectHandler 的私有欄位：組提示用的 builder、手上拿的 currentItem、這一幀滑鼠指著的 lastItem（OnEventUpdate 在 Build 之前寫好）。
        // 型別參數都是遊戲（Assembly-CSharp）的型別，遊戲的掃描不算 reflection-external。第一次用到時才建。
        static AccessTools.FieldRef<ItemSelectHandler, RichTextBuilder> _builderRef;
        static AccessTools.FieldRef<ItemSelectHandler, GameItem> _currentItemRef, _lastItemRef;

        /// <summary>同一幀同一個 builder 只加一次：原版每幀 Clear 後只 Build 一次，以防別的程式在同一幀又叫一次 Build 時加兩遍。</summary>
        static int _lastFrame = -1;
        static RichTextBuilder _lastBuilder;

        /// <summary>除錯模式：上一次記進 log 的摘要（不是四種情況時清掉，下次指回來會再記）。</summary>
        static string _lastSummary;

        /// <summary>組好的那一行：字與顏色（一律只加一行）。</summary>
        internal struct Line
        {
            internal string Text;
            internal RenderHandler.ColorPalette Color;
        }

        static bool EnsureRefs()
        {
            if (_builderRef != null) return true;
            try
            {
                _builderRef = AccessTools.FieldRefAccess<ItemSelectHandler, RichTextBuilder>("builder");
                _currentItemRef = AccessTools.FieldRefAccess<ItemSelectHandler, GameItem>("currentItem");
                _lastItemRef = AccessTools.FieldRefAccess<ItemSelectHandler, GameItem>("lastItem");
                return true;
            }
            catch (Exception e)
            {
                _builderRef = null;
                Disabled = true;
                CompactorTooltipMod.Log.Warning($"讀不到遊戲拿著東西時的提示（ItemSelectHandler 的欄位可能改名了），使用或裝備工具時先不加壓塊數量，提示照原版：{e.Message}");
                return false;
            }
        }

        /// <summary>
        /// 使用／裝備的第一段（篩選）：全遊戲每次 Build 都會跑，只碰 ItemSelectHandler.current、三個 FieldRef、一幀一次的防呆、
        /// 手上與指著的東西。通過了才叫第二段 AppendLine。分兩段的原因：
        /// - 遊戲拿掉或改了 MaterialCompactorHelper 這些成員時，失敗發生在 JIT 編譯用到它們的方法那一刻。全寫在這裡的話，
        ///   每個提示框的 Build 都會丟例外；拆出去以後只有拿著東西指著東西時才會遇到，而且遇到一次就關掉（Prefix 的 catch）。
        /// - 第二段的 lambda 捕捉 kind，編譯器會在那個方法開頭配置閉包；放在第二段，其他提示框的 Build 不會每次多配置一個物件。
        /// 這個方法裡不能寫 lambda 或捕捉區域變數，免得閉包又跑回這裡。
        /// </summary>
        internal static void Append(RichTextBuilder builder)
        {
            var handler = ItemSelectHandler.current;
            if (handler == null || !EnsureRefs()) return;
            if (!ReferenceEquals(builder, _builderRef(handler))) return;
            int frame = Time.frameCount;
            if (frame == _lastFrame && ReferenceEquals(builder, _lastBuilder)) return;
            _lastFrame = frame;
            _lastBuilder = builder;
            CompactorTooltipMod.EnsureDebugFlag();

            GameItem tool = _currentItemRef(handler), target = _lastItemRef(handler);
            if (tool == null || target == null || ReferenceEquals(tool, target))
            {
                _lastSummary = null;
                return;
            }
            AppendLine(builder, tool, target, SourceSelect);
        }

        /// <summary>
        /// 第二段：組字、加進 builder（使用／裝備，與拖曳時遊戲寫綠字的那條共用）。NoInlining：不讓 JIT 把它併進篩選段，
        /// 用到的遊戲成員不見時的 JIT 失敗才會留在這裡（見 Append 的說明）。
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void AppendLine(RichTextBuilder builder, GameItem tool, GameItem target, string source)
        {
            var line = Compose(tool, target, source);
            if (line.HasValue) AddLine(builder, line.Value);
        }

        /// <summary>
        /// 加進 builder：先 NextLine 再 Add。遊戲的「對…使用…」那行是 Add 結尾（nextBegin 是空的），AddLine 會接在同一行；
        /// NextLine 不管前面是 Add 還是 AddLine 結尾都剛好換一行。
        /// </summary>
        internal static void AddLine(RichTextBuilder builder, Line line)
        {
            builder.NextLine();
            builder.Add(line.Text, line.Color);
        }

        /// <summary>
        /// 判斷情況、讀格子、組好那一行的字；不是四種情況（或讀不到格子）時回傳 null。
        /// 字組好才交給呼叫的人加進 builder：中途出錯時一行都不加，提示照原版。source 只給除錯 log 用。
        /// 只從 NoInlining 的方法叫（AppendLine、DragTooltip 的第二段），用到的遊戲成員的 JIT 失敗不會跑到篩選段。
        /// </summary>
        internal static Line? Compose(GameItem tool, GameItem target, string source)
        {
            var sit = Classify(tool, target, out var kind);
            if (sit == Situation.None)
            {
                _lastSummary = null;
                return null;
            }

            const int max = MaterialCompactorHelper.MAX_STACK;
            var counts = new List<int>();
            bool noRoom;
            TooltipLine pick;
            if (sit == Situation.AddByHand || sit == Situation.MergeBlock)
            {
                // 手動加、併壓塊：只看被指的那一塊，已經滿了就是「沒有空位」（規則在 TooltipLines.PickAddByHand）。
                // 併壓塊放不下全部時剩下的留在手上那塊，不另外寫（沒選丙）
                int n = MaterialCompactorHelper.GetCount(target);
                counts.Add(n);
                pick = TooltipLines.PickAddByHand(n, max);
                noRoom = pick.Warning;
            }
            else
            {
                var grid = MaterialCompactorHelper.GetGrid(tool);
                if (grid == null)
                {
                    _lastSummary = null;
                    return null;
                }
                // 併入時排除被指的那塊：遊戲的 TakeIn／CanTakeIn（GetPackedWithRoom）也排除它，
                // 拿工具指著它自己格子裡的壓塊時才有差。壓的時候目標是散材料，不會在清單裡。
                // 併入時這份清單就是 MergeHasRoom 的「別塊」
                GameItem exclude = sit == Situation.Merge ? target : null;
                // 照遊戲私有的 GetCompactedItems：同一個呼叫，順序就是遊戲壓的順序（找第一塊沒滿的那個順序）
                foreach (var block in GraphUtils.FindChildrenType<GameItem>(grid, item => !ReferenceEquals(item, exclude) && kind.compactedId.Equals(item.identifier)))
                    counts.Add(MaterialCompactorHelper.GetCount(block));
                // 壓：和遊戲 CanToolTarget 同一個呼叫（HasRoom）；格子被別的 mod 加大時也照實際大小找空的 3×3。
                // 併入：只讀、只看位置的判斷（TooltipLines.MergeHasRoom，不呼叫會排序格子、還看所有權的 CanTakeIn）。
                // 被指的那塊在不在格子裡照遊戲 CanTakeIn 的 packed.parentInventory != grid 比；在外面、同種又都滿了時才找空的 3×3：
                // 這時 HasRoom 的同種那段都不成立（被指的不在格子裡，leaving 傳 null 也一樣），只剩 HasFreeBlock
                if (sit == Situation.Merge)
                {
                    bool inGrid = ReferenceEquals(target.parentInventory, grid);
                    noRoom = !TooltipLines.MergeHasRoom(counts, max, inGrid, () => MaterialCompactorHelper.HasRoom(tool, kind, null));
                }
                else noRoom = !MaterialCompactorHelper.HasRoom(tool, kind, target);
                pick = TooltipLines.Pick(counts, max, noRoom);
            }

            string material = MaterialCompactorHelper.MaterialName(kind);
            var line = pick.Warning
                ? new Line { Text = Loc.Get("no_room", material), Color = RenderHandler.ColorPalette.LightOrange }
                : new Line
                {
                    // 遊戲壓塊自己的提示框第一行同一個字串與顏色，mod 不用自己翻這行
                    Text = LocHelper.GetLocalizedMechanicOrDefault("mech_compacted_tooltip_count", "{0}: {1}/{2}", material, pick.Count, max),
                    Color = RenderHandler.ColorPalette.LightCyan,
                };

            if (CompactorTooltipMod.Debug) LogSummary(source, sit, tool, target, counts, noRoom, pick);
            return line;
        }

        /// <summary>
        /// 四種情況：都只看 id，不看能不能壓、加或併（偷來的、有特性的、不是自己的出紅字時照樣顯示數量）。
        /// - 壓：手上是壓塊工具、指著它收的材料（KindOfToolFor 自己檢查工具標籤與 id）。
        /// - 併入：手上是壓塊工具、指著它的壓塊（就是遊戲私有的 KindOfPackedTarget）。
        /// - 併壓塊：手上是壓塊、指著同種的另一塊（比 compactedId），只在遊戲 1.0.1.6 以後（MergeBlockSupported）。
        ///   不呼叫遊戲的 MayMergeInto／CanMergeInto：只有 1.0.1.6 起才有，用了在 1.0.1.5 一 JIT 就丟 MissingMethodException，
        ///   而且決定 6 本來就不看遊戲讓不讓併。1.0.1.5 沒有這種併法，當成不是任何一種情況。
        /// - 手動加：手上是可以手動加的散材料（照遊戲的 CanAddByHand：101-Rev5 廢料壓塊機的兩種不行，Rev6 起六種都可以）、
        ///   指著同一種的壓塊。KindOfMaterial 只認散材料的 id，手上是壓塊時不會走到這裡。
        /// </summary>
        static Situation Classify(GameItem tool, GameItem target, out MaterialCompactorHelper.Kind kind)
        {
            kind = MaterialCompactorHelper.KindOfToolFor(tool, target.identifier);
            if (kind != null) return Situation.Pack;

            if (MaterialCompactorHelper.KindOfTool(tool) != null)
            {
                kind = MaterialCompactorHelper.KindOfCompacted(target);
                if (kind != null && kind.toolId == tool.identifier) return Situation.Merge;
                kind = null;
                return Situation.None;
            }

            var held = MaterialCompactorHelper.KindOfCompacted(tool);
            if (held != null)
            {
                // 呼叫的人已經擋掉同一個物品（Append、拖曳的兩條），這裡再比一次：指著自己不是併壓塊
                kind = ReferenceEquals(tool, target) ? null : MaterialCompactorHelper.KindOfCompacted(target);
                if (kind != null && kind.compactedId == held.compactedId && MergeBlockSupported()) return Situation.MergeBlock;
                kind = null;
                return Situation.None;
            }

            kind = MaterialCompactorHelper.KindOfMaterial(tool.identifier);
            if (kind != null && MaterialCompactorHelper.CanAddByHand(kind))
            {
                var packed = MaterialCompactorHelper.KindOfCompacted(target);
                if (packed != null && packed.compactedId == kind.compactedId) return Situation.AddByHand;
            }
            kind = null;
            return Situation.None;
        }

        /// <summary>
        /// 除錯模式：來源、情況、目標、各塊數量、有沒有空位、顯示的是哪一行，和上一次記的不同才寫一行
        /// （每壓一個會記一行，指著不動不洗版）。拖曳時只在滑鼠移動或捲動時才組提示，所以拖曳的摘要也只在那時候記。
        /// </summary>
        static void LogSummary(string source, Situation sit, GameItem tool, GameItem target, List<int> counts, bool noRoom, TooltipLine pick)
        {
            string shown = pick.Warning ? "顯示「沒有空位」" : $"顯示 {pick.Count}/{MaterialCompactorHelper.MAX_STACK}";
            string summary = sit == Situation.AddByHand || sit == Situation.MergeBlock
                ? $"（{source}）{(sit == Situation.AddByHand ? "手動加" : "併壓塊")}：{tool.identifier} 指著 {target.identifier}，這塊 {counts[0]}，{shown}"
                : $"（{source}）{(sit == Situation.Pack ? "壓" : "併入")}：{tool.identifier} 指著 {target.identifier}，壓塊 [{string.Join(", ", counts)}]，{(noRoom ? "沒有空位" : "有空位")}，{shown}";
            if (summary == _lastSummary) return;
            _lastSummary = summary;
            CompactorTooltipMod.DebugLog(summary);
        }

        /// <summary>
        /// 遊戲有沒有「壓塊併壓塊」：ModHelper.IsGameVersionAtLeast("1.0.1.6")。只算一次，結果存在靜態欄位。
        /// 只從 Classify 叫（第二段），不放進篩選段 Append：那裡全遊戲每次 Build 都跑，不能多做事。
        /// 101-Rev5、Rev6 的 ModHelper 都有這兩個 API；萬一以後的版本拿掉了，Mono 是在 JIT 編譯「含有那個呼叫的方法」時
        /// 丟 MissingMethodException，那個方法就是 NoInlining 的 QueryMergeBlockVersion，例外會在這裡叫它的那一行丟出來、
        /// 被這裡的 try 接住（當成沒有、記一次）。不讓它往外傳：BuildPatch 遇到 MissingMemberException 會把整條使用／裝備
        /// （拖曳那邊是整個拖曳）關掉，為了一個新情況賠上原本三種不划算。這個方法自己不直接碰那兩個 API，JIT 它不會失敗；
        /// 有 try/catch 的方法 Mono 也不會內聯進 Classify。
        /// </summary>
        static bool MergeBlockSupported()
        {
            if (!_mergeBlockChecked)
            {
                // 先設已算過：判斷失敗也不會每幀再試、每幀再丟一次
                _mergeBlockChecked = true;
                try { _mergeBlockSupported = QueryMergeBlockVersion(); }
                catch (Exception e)
                {
                    _mergeBlockSupported = false;
                    _mergeBlockFailed = true;
                    CompactorTooltipMod.LogOnce("判斷遊戲版本（拿壓塊指著同種壓塊時先不顯示）", e);
                }
            }
            if (CompactorTooltipMod.Debug && !_mergeBlockLogged)
            {
                // 實機測試靠這行確認走對了哪一邊
                _mergeBlockLogged = true;
                string version;
                try { version = QueryGameVersion(); }
                catch (Exception) { version = "（讀不到）"; }
                CompactorTooltipMod.DebugLog(_mergeBlockFailed
                    ? $"遊戲版本 {version}：版本判斷失敗，拿壓塊指著同種壓塊時先不顯示"
                    : _mergeBlockSupported
                        ? $"遊戲版本 {version}：拿壓塊指著同種壓塊時也顯示"
                        : $"遊戲版本 {version}（1.0.1.6 以前）：拿壓塊指著同種壓塊時不顯示");
            }
            return _mergeBlockSupported;
        }

        /// <summary>
        /// 只包一個遊戲 API 的呼叫。NoInlining：不讓 JIT 把它併進 MergeBlockSupported，API 不見時的 JIT 失敗才會落在
        /// MergeBlockSupported 的 try 裡面（見那裡的說明）。
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool QueryMergeBlockVersion() => ModHelper.IsGameVersionAtLeast("1.0.1.6");

        /// <summary>除錯 log 用的版本字串，NoInlining 的原因同 QueryMergeBlockVersion。</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static string QueryGameVersion() => ModHelper.GetGameVersion();
    }
}
