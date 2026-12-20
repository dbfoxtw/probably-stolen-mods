using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace ProbablyStolenPrinterChipHelper
{
    /// <summary>
    /// 已有這個配方（1.1.0）：不是自己的 3D 印表機晶片（客人擺在桌上賣的、訂單的獎勵），提示框在售價那幾行下面寫
    /// 「已有這個配方」（灰）或「還沒有這個配方」（淺綠）。訂官方事件 ModHook.OnCreateTooltipEarly（遊戲在價格那幾行之後、所需工作量之前觸發；
    /// PrinterChipHelperMod.OnEnable 一律訂），不加 Harmony patch。和產物資訊（ChipTooltip）各自獨立：晶片提示框的總開關關掉時這行照樣寫。
    /// 店裡有＝同一個 identifier 的晶片在全店自己的物品（PlayerStore.FindAllItem）或垃圾場藏匿處停放的自己的物品裡；不算鎖著的箱子裡的、
    /// 垃圾桶今晚會清掉的（照物品速覽的算法；只有請了清潔服務時才會清）。三選一「含可編程」時，自己的可編程晶片記住的配方也算（ChipRules、RecipeSet）。
    /// </summary>
    static class RecipeCheck
    {
        /// <summary>
        /// 自己的物品（遊戲 GeneralHelper.IsItemOwned 就是看這個 tag）。直接看 tag、不叫 GeneralHelper：第一段（事件處理函式本身）
        /// 引用的遊戲成員不見時，JIT 失敗丟在遊戲的 SafeInvoke 裡、每個物品每幀記一次 error，我們接不到；IsTag 是第一段本來就在用的。
        /// </summary>
        const string OwnedTag = "IS_OWNED_TAG";
        const string ProgrammableTag = "PROGRAMMABLE_CHIP_TAG";
        const string BehindLockTag = "ITEM_BEHIND_LOCK_TAG";
        const string MemoryTag = "PROGRAMMABLE_CHIP_MEMORY_STRING";
        const string ActiveTag = "PROGRAMMABLE_CHIP_ACTIVE_STRING";
        /// <summary>夾層（遊戲 PlayerStore.IsKeptInTrash 認的 identifier；垃圾桶裡它本身與它底下的東西每晚不清）。</summary>
        const string SmugglerBayMod = "smuggler_bay_mod";
        /// <summary>
        /// 收集的結果留多久（秒，Time.unscaledTime）：提示框每幀重組，FindAllItem 每次走全店、新建好幾個清單，不能每幀叫。
        /// 一秒內店裡的晶片變了（買進、丟掉）最多晚一秒跟上；滑鼠停在客人的晶片上時才收，過期才重收。
        /// </summary>
        const float CacheSeconds = 1f;
        /// <summary>
        /// 「還沒有這個配方」的亮綠 #8FD16A：實機截圖上看過，比色票的綠更分得開。遊戲的色票沒有這個顏色：
        /// RenderHandler.ApplyRichTextColorTag 把 ColorPalette 的數值直接寫成 6 位色碼（&lt;color=#8fd16a&gt;），所以把數值轉成 ColorPalette 就能用。
        /// 原本用色票的 EGreen（#84BA51），和下一行「所需工作量」的 LightGreen（#7A9D4A）太接近。
        /// </summary>
        const RenderHandler.ColorPalette MissingColor = (RenderHandler.ColorPalette)0x8FD16A;

        /// <summary>
        /// 這部分關掉了：遊戲拿掉或改了用到的成員（MissingMemberException、TypeLoadException，JIT 第二段時才發現）。
        /// 之後不再加這行；產物資訊與新選單不受影響。
        /// </summary>
        internal static bool Disabled;
        /// <summary>第一段自己的關閉旗標（照 ChipTooltip）：萬一連讀 Disabled 都失敗，靠它停手，不會每幀都丟一次例外。</summary>
        static bool _off;

        /// <summary>上次收集的結果；null＝還沒收、或上次收的時候出錯（一秒後再試）。</summary>
        static RecipeSet _set;
        /// <summary>上次收集的時間（Time.unscaledTime）；還沒收過時是負無限大，第一次一定收。</summary>
        static float _collectedAt = float.NegativeInfinity;
        /// <summary>兩句字（照語言取一次，換語言或重收時重取）。</summary>
        static string _yes, _no, _textLocale;
        /// <summary>除錯 log 上次記的數量與清潔服務的狀態：和這次都一樣就不記，滑鼠停著時不會每秒洗版。</summary>
        static int _loggedChips = -1, _loggedRemembered = -1, _loggedSkipped = -1;
        static Janitor _loggedJanitor = (Janitor)(-1);
        /// <summary>「清潔服務啟用、但找不到垃圾桶」的警告記過了沒（只記一次）。</summary>
        static bool _noTrashcanWarned;

        /// <summary>收集時清潔服務的狀態（除錯 log 用，實機測試靠它分辨垃圾桶那一步是哪一種情況）。</summary>
        enum Janitor
        {
            /// <summary>找不到清潔服務、或查的時候出錯：垃圾桶不扣。</summary>
            Unknown,
            /// <summary>沒解鎖或打烊時沒勾：今晚不清垃圾桶，不扣。</summary>
            Inactive,
            /// <summary>啟用中：今晚會清垃圾桶，扣掉會清掉的。</summary>
            Active,
            /// <summary>啟用中，但拿不到垃圾桶（EmporiumEntry.trashcan 是 null）：不扣，記一次警告。</summary>
            NoTrashcan,
        }

        /// <summary>
        /// 第一段（篩選，官方事件 OnCreateTooltipEarly）：遊戲每幀重組提示框，每個物品的提示框都會叫這裡，所以只做最便宜的判斷：
        /// 準備好了、這部分沒關掉、是 3D 印表機晶片（PRINTER_CHIP_TAG，一次 tag 字典查詢）、三選一不是 Off、不是可編程晶片本身、不是自己的，
        /// 通過了才叫第二段（ChipRules.AsksRecipe）。Off 時這裡就回去，不收集店裡的晶片。
        /// 不寫 lambda、不捕捉區域變數、不配置。例外都接住、記一次，一行都不加，提示框照原版。
        /// 這裡引用的遊戲成員只有 IsTag（產物資訊的第一段本來就在用）：這個方法本身 JIT 失敗時例外丟在遊戲的 SafeInvoke、接不到，
        /// 其他遊戲成員一律放第二段。
        /// </summary>
        internal static void OnCreateTooltipEarly(RichTextBuilder builder, GameItem item)
        {
            if (!PrinterChipHelperMod.Ready || _off || builder == null || item == null) return;
            try
            {
                if (Disabled || !item.IsTag(ChipTooltip.PrinterChipTag)) return;
                var mode = Settings.Recipe;
                if (mode == RecipeMode.Off) return;
                if (!ChipRules.AsksRecipe(item.IsTag(OwnedTag), item.IsTag(ProgrammableTag), mode)) return;
                Append(builder, item, mode);
            }
            catch (Exception e) when (e is MissingMemberException || e is TypeLoadException)
            {
                _off = true;
                try { Disable(e); }
                catch (Exception e2) { PrinterChipHelperMod.LogOnce("關掉「已有這個配方」", e2); }
            }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("在客人的晶片提示框加「已有這個配方」", e); }
        }

        static void Disable(Exception e)
        {
            if (Disabled) return;
            Disabled = true;
            PrinterChipHelperMod.Log.Warning($"遊戲可能改了這個 mod 用到的地方（{e.GetType().Name}：{e.Message}），客人的晶片提示框先不寫「已有這個配方」；產物資訊與新選單照常");
        }

        /// <summary>
        /// 第二段：拿店裡的晶片（一秒內用上次收的）、決定寫哪一句、加進遊戲的 builder。NoInlining：不讓 JIT 把它併進第一段，
        /// 用到的遊戲成員不見時的 JIT 失敗才會留在這裡（只有指著客人的晶片時才會遇到，遇到一次就關掉）。
        /// 不在店鋪畫面（沒有 EmporiumEntry、PlayerStore，主選單等）時不寫任何字。
        /// 加法：只用 AddLine，和遊戲自己的價格行同一種寫法。遊戲在這個事件之前的行都是 AddLine 結尾（留著待換行），AddLine 剛好換一行；
        /// 價值 0 時遊戲前面是 AddEmptyLine（換行後放一格小空白、沒有待換行），遊戲自己的價格行就接在那格空白後面同一行，這行也一樣接上去。
        /// 不先 NextLine：它無條件加一個換行，會把那格空白變成單獨一行、多空一行。
        /// 取捨：別的 mod 的 Early 處理函式排在前面、又用 Add（沒換行）結尾時，這行會黏在它後面；遊戲自己的行與一般 mod 都用 AddLine，照遊戲的寫法。
        /// 這行結尾也留著待換行，遊戲接下來寫的行（例如晶片的所需工作量）照常從下一行開始。
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Append(RichTextBuilder builder, GameItem chip, RecipeMode mode)
        {
            PrinterChipHelperMod.EnsureDebugFlag();
            var set = Current();
            if (set == null) return;
            bool have = set.Has(chip.identifier, mode);
            CheckTexts();
            // 已有：灰（和產物說明同一個灰）；還沒有：亮綠 #8FD16A（MissingColor，不用 LightGreen：那是下一行「所需工作量」的顏色）
            builder.AddLine(have ? _yes : _no, ignoreEmpty: true, have ? RenderHandler.ColorPalette.Gray : MissingColor);
        }

        /// <summary>
        /// 這一刻要比對的店裡的晶片：上次收的還沒過一秒就直接用；過期才重收。不在店鋪畫面時回 null（不寫字，也不留結果）。
        /// 重收之前先記下時間、清掉舊的：收集出錯時（例外往外丟，由第一段 LogOnce）一秒內不再試，滑鼠停著時不會每幀走全店、每幀丟例外。
        /// </summary>
        static RecipeSet Current()
        {
            var entry = EmporiumEntry.Instance;
            // PlayerStore.Instance 在沒有時會新建一個，先看 HasInstance（主選單等不能替遊戲建）
            if (entry == null || !PlayerStore.HasInstance) return null;
            float now = Time.unscaledTime;
            if (now - _collectedAt < CacheSeconds) return _set;
            _collectedAt = now;
            _set = null;
            _set = Collect(entry, out var janitor, out int skipped);
            _textLocale = null;
            if (PrinterChipHelperMod.Debug && (_set.ChipKinds != _loggedChips || _set.RememberedKinds != _loggedRemembered
                || janitor != _loggedJanitor || skipped != _loggedSkipped))
            {
                _loggedChips = _set.ChipKinds;
                _loggedRemembered = _set.RememberedKinds;
                _loggedJanitor = janitor;
                _loggedSkipped = skipped;
                PrinterChipHelperMod.Log.Msg($"已有這個配方：重新收集店裡的晶片，實體 {_loggedChips} 種、可編程晶片記住的配方 {_loggedRemembered} 種；"
                    + $"垃圾桶：{JanitorText(janitor)}，扣掉 {skipped} 個物品");
            }
            return _set;
        }

        static string JanitorText(Janitor janitor)
        {
            switch (janitor)
            {
                case Janitor.Active: return "清潔服務啟用（今晚會清的扣掉）";
                case Janitor.Inactive: return "清潔服務沒啟用（不扣）";
                case Janitor.NoTrashcan: return "清潔服務啟用，但找不到垃圾桶（不扣）";
                default: return "查不到清潔服務（不扣）";
            }
        }

        /// <summary>
        /// 收集店裡自己的晶片（照物品速覽）：全店清單（PlayerStore.FindAllItem：店裡各區往下找全部的物品、只留自己的；
        /// 3D 印表機的晶片格是印表機底下的格子，插著的晶片也在裡面），扣掉垃圾桶今晚會清掉的（TrashedItems）；
        /// 加上垃圾場藏匿處停放的（HiddenStashHelper.GetParkedItems；離開垃圾場時停到店裡看不到的地方，全店清單不含，遊戲判斷「有沒有」時也另外加這份）
        /// 裡自己的。停放區沒有垃圾桶，不用扣。人在垃圾場時藏匿處擺在地上，全店清單本來就有，停放區是空的。
        /// janitor、skipped 給除錯 log：清潔服務的狀態、全店清單裡實際扣掉幾個物品（不只晶片）。
        /// </summary>
        static RecipeSet Collect(EmporiumEntry entry, out Janitor janitor, out int skipped)
        {
            var set = new RecipeSet();
            janitor = Janitor.Unknown;
            skipped = 0;
            var store = PlayerStore.Instance.FindAllItem();
            if (store != null)
            {
                var trashed = TrashedItems(entry, out janitor);
                foreach (var item in store)
                {
                    if (trashed != null && trashed.Contains(item)) skipped++;
                    else Add(set, item);
                }
            }
            var parked = HiddenStashHelper.GetParkedItems();
            if (parked != null)
                foreach (var item in parked) Add(set, item);
            return set;
        }

        /// <summary>
        /// 一個物品算不算：3D 印表機晶片、自己的（停放區的物品不一定是自己的，全店清單本來就只留自己的，兩邊一起判斷）、
        /// 不在鎖著的箱子裡（ITEM_BEHIND_LOCK_TAG：沒開的戰利品箱裡的東西，算進去等於透露箱子內容）。
        /// 可編程晶片另外收它記住的配方與選用中的（RecipeSet.Add）。
        /// </summary>
        static void Add(RecipeSet set, GameItem item)
        {
            if (item == null || !item.IsTag(ChipTooltip.PrinterChipTag) || item.IsTag(BehindLockTag) || !item.IsTag(OwnedTag)) return;
            bool programmable = item.IsTag(ProgrammableTag);
            set.Add(item.identifier, programmable, programmable ? item.ReadTagString(MemoryTag) : null,
                programmable ? item.ReadTagString(ActiveTag) : null);
        }

        /// <summary>
        /// 垃圾桶底下今晚會被清掉的物品（算法在 ChipRules.Trashed）：照遊戲 PlayerStore.ClearTrash，從 EmporiumEntry.trashcan 往下找全部的物品
        /// （同一個 GraphUtils.FindAllChildrenType；全店清單是從裝它的 trashInvWindow 找的），扣掉夾層本身與它底下的。
        /// 只有清潔服務啟用中（StoreService.IsActive：解鎖了、打烊時的服務畫面也勾了）才扣：遊戲夜裡只從 PlayerStore.HandleJanitorial 清垃圾桶，
        /// 沒解鎖時直接回去、沒勾時只加髒亂度，兩個都成立才 ClearTrash。沒請清潔服務時丟進垃圾桶的晶片還在店裡，
        /// 照扣的話玩家會因為「還沒有這個配方」買到重複的。清潔服務找不到（null）時也不扣。
        /// StoreService.GetJanitorialService 是在 PlayerStore.Instance.storeService 裡照 id 找（店鋪畫面時遊戲已經建好這份清單）。
        /// 拿不到垃圾桶（null）或出錯時回 null：照舊全部都算（照物品速覽：少扣垃圾桶比整行不寫好）。出錯 LogOnce；
        /// 垃圾桶是 null 時狀態記成 NoTrashcan、記一次警告，除錯 log 才不會寫成「今晚會清的扣掉」（GPT 審查 2026-12-21-0218-release #4）。
        /// 遊戲開店時就建好垃圾桶（EmporiumEntry.AddAlwayItems），在店鋪畫面時照理碰不到。
        /// 遊戲拿掉了用到的成員（MissingMemberException、TypeLoadException）時照樣往外丟，由第一段關掉這部分。
        /// </summary>
        static HashSet<GameItem> TrashedItems(EmporiumEntry entry, out Janitor janitor)
        {
            janitor = Janitor.Unknown;
            try
            {
                var service = StoreService.GetJanitorialService();
                if (service == null) return null;
                if (!service.IsActive())
                {
                    janitor = Janitor.Inactive;
                    return null;
                }
                var trashcan = entry.trashcan;
                if (trashcan == null)
                {
                    janitor = Janitor.NoTrashcan;
                    if (!_noTrashcanWarned)
                    {
                        _noTrashcanWarned = true;
                        PrinterChipHelperMod.Log.Warning("清潔服務啟用中，但找不到垃圾桶：「已有這個配方」先不扣垃圾桶裡今晚會清掉的");
                    }
                    return null;
                }
                janitor = Janitor.Active;
                return ChipRules.Trashed(GraphUtils.FindAllChildrenType<GameItem>(trashcan),
                    x => x.IsID(SmugglerBayMod), x => GraphUtils.FindAllChildrenType<GameItem>(x));
            }
            catch (Exception e) when (!(e is MissingMemberException || e is TypeLoadException))
            {
                PrinterChipHelperMod.LogOnce("找垃圾桶裡的物品", e);
                return null;
            }
        }

        /// <summary>
        /// 兩句字：照語言取一次（Loc.Get 會查語系表、中文時看繁中 mod 有沒有跑，不每幀叫）。語言換了、或重收店裡的晶片時（一秒一次）重取，
        /// 萬一第一次取的時候 mod 的語系檔還沒讀到（Loc.Get 回傳 key），之後也會換成正確的字。
        /// </summary>
        static void CheckTexts()
        {
            string code = LocHelper.GetCurrentLocaleCode() ?? "";
            if (_textLocale == code && _yes != null) return;
            _yes = Loc.Get("have_yes");
            _no = Loc.Get("have_no");
            _textLocale = code;
        }
    }
}
