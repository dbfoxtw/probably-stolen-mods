using System;
using System.Runtime.CompilerServices;

namespace ProbablyStolenPrinterChipHelper
{
    /// <summary>
    /// 已有這個配方（1.1.0）：不是自己的 3D 印表機晶片（客人擺在桌上賣的、訂單的獎勵），提示框在售價那幾行下面寫
    /// 「已有這個配方」（灰）或「還沒有這個配方」（淺綠）。訂官方事件 ModHook.OnCreateTooltipEarly（遊戲在價格那幾行之後、所需工作量之前觸發；
    /// PrinterChipHelperMod.OnEnable 一律訂），不加 Harmony patch。和產物資訊（ChipTooltip）各自獨立：晶片提示框的總開關關掉時這行照樣寫。
    /// 店裡有＝同一個 identifier 的晶片在店裡自己的物品裡（StoreItems：全店清單＋垃圾場藏匿處停放的，不算鎖著的箱子裡的、
    /// 垃圾桶今晚會清掉的；照物品速覽的算法，只有請了清潔服務時才會清）。三選一「含可編程」時，自己的可編程晶片記住的配方也算（ChipRules、RecipeSet）。
    /// </summary>
    static class RecipeCheck
    {
        /// <summary>
        /// 自己的物品（遊戲 GeneralHelper.IsItemOwned 就是看這個 tag）。直接看 tag、不叫 GeneralHelper：第一段（事件處理函式本身）
        /// 引用的遊戲成員不見時，JIT 失敗丟在遊戲的 SafeInvoke 裡、每個物品每幀記一次 error，我們接不到；IsTag 是第一段本來就在用的。
        /// </summary>
        const string OwnedTag = "IS_OWNED_TAG";
        const string ProgrammableTag = "PROGRAMMABLE_CHIP_TAG";
        const string MemoryTag = "PROGRAMMABLE_CHIP_MEMORY_STRING";
        const string ActiveTag = "PROGRAMMABLE_CHIP_ACTIVE_STRING";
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

        /// <summary>上次建的店裡的晶片；null＝還沒建、或上次建的時候出錯（清單重收後再試）。</summary>
        static RecipeSet _set;
        /// <summary>_set 是從哪個版本的店裡物品清單建的（StoreItems.Version；-1＝還沒建過）。</summary>
        static int _setVersion = -1;
        /// <summary>兩句字（照語言取一次，換語言或重建時重取）。</summary>
        static string _yes, _no, _textLocale;
        /// <summary>除錯 log 上次記的種類數：和這次都一樣就不記，滑鼠停著時不會每秒洗版。</summary>
        static int _loggedChips = -1, _loggedRemembered = -1;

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
        /// 這一刻要比對的店裡的晶片：從共用的店裡物品清單（StoreItems.Current，一秒收一次）建，清單的版本沒變就直接用上次建的。
        /// 不在店鋪畫面時回 null（不寫字，也不留結果）。建之前先記下版本、清掉舊的：建的時候出錯（例外往外丟，由第一段 LogOnce）
        /// 同一份清單不再試，一秒後清單重收才再試，滑鼠停著時不會每幀丟例外。
        /// </summary>
        static RecipeSet Current()
        {
            var items = StoreItems.Current();
            if (items == null) return null;
            int version = StoreItems.Version;
            if (version == _setVersion) return _set;
            _setVersion = version;
            _set = null;
            var set = new RecipeSet();
            foreach (var item in items) Add(set, item);
            _set = set;
            _textLocale = null;
            if (PrinterChipHelperMod.Debug && (set.ChipKinds != _loggedChips || set.RememberedKinds != _loggedRemembered))
            {
                _loggedChips = set.ChipKinds;
                _loggedRemembered = set.RememberedKinds;
                PrinterChipHelperMod.Log.Msg($"已有這個配方：店裡的晶片實體 {_loggedChips} 種、可編程晶片記住的配方 {_loggedRemembered} 種");
            }
            return _set;
        }

        /// <summary>
        /// 一個物品算不算（店裡物品清單已經只留自己的、不在鎖著的箱子裡的，StoreItems）：3D 印表機晶片。
        /// 可編程晶片另外收它記住的配方與選用中的（RecipeSet.Add）。
        /// </summary>
        static void Add(RecipeSet set, GameItem item)
        {
            if (item == null || !item.IsTag(ChipTooltip.PrinterChipTag)) return;
            bool programmable = item.IsTag(ProgrammableTag);
            set.Add(item.identifier, programmable, programmable ? item.ReadTagString(MemoryTag) : null,
                programmable ? item.ReadTagString(ActiveTag) : null);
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
