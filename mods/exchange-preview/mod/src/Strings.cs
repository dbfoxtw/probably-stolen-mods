using System;

namespace ProbablyStolenExchangePreview
{
    /// <summary>
    /// mod 自己的字串（2.2.0 起放 public/Localization/&lt;語言&gt;.csv，手寫的繁中放 zh-Hant.csv）。
    /// 欄位照舊，PreviewText、IndicatorLogic、ExchangeReader 都吃一份 Strings；這份由 <see cref="Build"/> 用 Loc 從 csv 取字建起來，
    /// GameState.S 依語言代碼快取一份（語言變了才重建）。取的是原字（不帶參數），之後照舊由呼叫的人 string.Format，
    /// 所以 csv 裡的 {0}、{1} 和以前寫在程式裡的一樣。
    /// 物品名稱、「全新」「黑市聲望」、被禁用的說明這類遊戲本來就有的詞，直接用遊戲的字串表（LocHelper），不放這裡。
    /// 繁中字串本身沒有簡體字，繁中 mod 的轉換會直接跳過。
    /// </summary>
    sealed class Strings
    {
        // ── 垃圾桶提示 ──
        /// <summary>標題：交易所開放時「地下交易所・今晚」；被禁用時不加「今晚」。</summary>
        public string Header, HeaderPlain;
        public string NoJanitorial, Nothing;
        /// <summary>清潔服務還沒開放（正式版 Fence 開局的第 1～9 天）：和「今晚沒用」分開，免得玩家去平板找勾選。</summary>
        public string NoJanitorialService;
        /// <summary>
        /// 今晚會被清掉的（2.8.0 起取代「其餘 N 件會被清掉」，橘字，只在清潔服務有開時）：
        /// PartialCleared：{0}＝差一點的那幾筆配到的東西（不看價格）；Valuables：{0}＝值錢的東西（PreviewText.ValuableList 組的清單）。
        /// </summary>
        public string PartialCleared, Valuables;
        /// <summary>夢塵純度不夠：{0}＝純度合計、{1}＝門檻。</summary>
        public string PurityFail;
        /// <summary>
        /// 夢塵會成交時接在產出後面的純度（只寫門檻、不列每一級給什麼，和遊戲的交易所清單一樣籠統）。
        /// 常駐的兩瓶看合計（Sum）、促銷的四瓶看平均（Avg）。Next：{0}＝純度、{1}＝下一級的門檻；Max：{0}＝純度（已經是最高級）。
        /// </summary>
        public string PuritySumNext, PuritySumMax, PurityAvgNext, PurityAvgMax;
        /// <summary>
        /// 地下交易所加次讓同一筆夢塵換好幾次、合併成一行時：括號只寫最差的那次，格式同上（{0}＝最低的純度）。
        /// PurityFailMin：普通夢塵有兩次以上純度不夠時那一行，{0}＝最低的合計、{1}＝門檻。
        /// </summary>
        public string PuritySumMinNext, PuritySumMinMax, PurityAvgMinNext, PurityAvgMinMax, PurityFailMin;
        /// <summary>差一點：{0}＝還差幾個（各語言寫成不用跟著數字變的說法）。</summary>
        public string Missing;
        /// <summary>
        /// 「地下交易所不跟你交易」：清單紅字用。遊戲的說明 rep_perk_BM_DISTRUSTED_desc 有三句
        /// （不賣違禁品、禁止使用交易所、清潔費翻倍），整句放清單右下會凸出紙外（2026-10-09 實機）；提示讀不到遊戲字串時也用這句。
        /// 用 mod 自己的話、不照抄遊戲的句子：官方 mod 規定不准散布遊戲的字串表。
        /// </summary>
        public string BannedShort;
        /// <summary>{0}＝目前的黑市聲望、{1}＝門檻。</summary>
        public string RepLine;
        /// <summary>多放的：{0}＝東西。Nightly：地下交易所加次有跑時，括號是「次數用完」。</summary>
        public string SurplusLine, SurplusLineNightly;
        /// <summary>本週促銷那段的標題：不寫還剩幾晚（牆上的日曆有星期幾，遊戲的清單也寫週一重置）。</summary>
        public string PromoHeader;
        /// <summary>地下交易所加次有跑時的本週促銷標題：{0}＝促銷每晚的次數。</summary>
        public string PromoHeaderNightly;
        /// <summary>地下交易所加次把一疊鑰匙卡算一件、換不到的：{0}＝那些卡。</summary>
        public string StackedBlocked;
        /// <summary>
        /// 遊戲 101 起，成交行裡用駭客門卡的次數付的那段（PreviewText.HackedParts）：{0}＝駭客門卡的名稱、{1}＝這筆扣的門禁（已合併計數）。
        /// </summary>
        public string HackedPaid;
        /// <summary>遊戲 101＋地下交易所加次：駭客門卡存的門禁不會拿來付（它只數真的鑰匙卡；SimResult.NightlyHacked）。{0}＝那些駭客門卡。</summary>
        public string HackedNightly;

        // ── 共用的標點與格式（各語言一份） ──
        public string Arrow, ListSep, Colon;
        /// <summary>數量：{0}＝件數（兩件以上才加）。</summary>
        public string Times;
        /// <summary>括號：{0}＝內容。</summary>
        public string Paren;
        /// <summary>形容詞＋物品名稱：{0}＝遊戲的「全新」、{1}＝物品名稱（順序照各語言自然的排）。</summary>
        public string Adjective;
        /// <summary>
        /// 同一行的兩句接在一起：{0}、{1}＝前後兩句（英文中間空一格、中文直接接）。
        /// 以前是兩句之間的分隔字串，中文是空字串；csv 的值不能是空的（遊戲有 key 就用它的值，空的不會退回英文），所以改成格式。
        /// </summary>
        public string Sentences;
        /// <summary>
        /// 值錢的東西超過 3 種時：{0}＝列出的那幾種、{1}＝件數。件數是總數還是剩下的看 MoreCount。
        /// </summary>
        public string More;
        /// <summary>
        /// More 的 {1} 填什麼：「total」＝全部的件數（中文、日文「A、B、C 等 5 件」），「rest」＝沒列出來的件數（英文「A, B, C and 2 more」）。
        /// 不認得的值當 rest（MoreCountsTotal）。不是格式字串，沒有佔位符：csv 的佔位符要和英文一樣（tools/locale_check.py），所以分成兩個 key。
        /// </summary>
        public string MoreCount;

        /// <summary>More 的 {1} 是全部的件數（MoreCount 是 total；不分大小寫、去頭尾空白）。</summary>
        public bool MoreCountsTotal => string.Equals(MoreCount?.Trim(), "total", StringComparison.OrdinalIgnoreCase);

        // ── 隨機產出與條件的分類（遊戲的交易所清單多半是圖示，沒有對應的字串；有字串的「隨機合法商品」直接用遊戲的） ──
        public string RandomModule, RandomMedical, RandomFood, RandomKeycard, Unknown;
        public string TagAmmo, TagModule, TagPoison, TagSeed;

        // ── 夜間報告（一晚合併成一行，紫色） ──
        /// <summary>{0}＝留下的東西。</summary>
        public string ReportLeft;
        /// <summary>只換到黑市聲望：{0}＝「黑市聲望 +25」。</summary>
        public string ReportRepOnly;
        /// <summary>收走了卻什麼都沒留下：夢塵純度不夠用 ReportNothing，其他（例如黑市聲望已經到頂）用 ReportNothingPlain。{0}＝收走的東西。</summary>
        public string ReportNothing, ReportNothingPlain;
        /// <summary>垃圾桶放不下、被遊戲銷毀的產出：{0}＝東西。</summary>
        public string ReportDestroyed;

        // ── mod 標示（官方 mod 規定：mod 加的介面要看得出是 mod，玩家拿截圖回報時才不會找錯人） ──
        /// <summary>垃圾桶提示的最後一行（灰色）。中文寫「mod」不寫「模組」：遊戲的「模組」是物品（隨機模組）。</summary>
        public string TooltipTag;
        /// <summary>夜間報告那行的句尾（小一號灰字）；英文前面要空一格。</summary>
        public string ReportTag;

        // ── 垃圾桶標示（紙條上的字） ──
        public string IndNone, IndReady, IndSurplus, IndPickup, IndBanned;

        // ── 結束一天的提醒 ──
        /// <summary>{0}＝交易所換來、還在垃圾桶裡的東西。</summary>
        public string Reminder;
        /// <summary>多放的：{0}＝東西。上面已經有交易所換來的那行時用 Also（「也會」）。</summary>
        public string ReminderSurplus, ReminderSurplusAlso;
        /// <summary>地下交易所加次有跑時的多放那兩句：括號是「次數用完」。</summary>
        public string ReminderSurplusNightly, ReminderSurplusAlsoNightly;
        /// <summary>疊著換不到、今晚會被清掉的卡：{0}＝那些卡。上面已經有別的行時用 Also。</summary>
        public string ReminderStacked, ReminderStackedAlso;
        /// <summary>差一點的那幾筆配到、今晚會被清掉的：{0}＝那些東西。上面已經有別的行時用 Also。</summary>
        public string ReminderPartial, ReminderPartialAlso;
        /// <summary>
        /// 值錢的東西今晚會被清掉（紫字下面的橘字）：{0}＝值錢的東西（PreviewText.ValuableList）。上面有紫字時用 Also。
        /// </summary>
        public string ReminderValuables, ReminderValuablesAlso;
        /// <summary>
        /// 走私者暗格（改進）防呆（結束一天的畫面的橘字）：Bay 是整行，{0}＝各組用 BaySep 接起來；
        /// BayIn 是一組，{0}＝上鎖的箱子或機器的名稱、{1}＝裡面會被收走的東西。
        /// </summary>
        public string Bay, BayIn, BaySep;

        // ── 遊戲的 mod 設定視窗（ModConfig）：每個開關的標籤與說明（滑鼠移到 i 圖示上顯示） ──
        public string CfgTooltip, CfgTooltipTip, CfgPromos, CfgPromosTip, CfgListWarning, CfgListWarningTip, CfgNightReport, CfgNightReportTip,
            CfgReminder, CfgReminderTip, CfgValuables, CfgValuablesTip, CfgValuablesMin, CfgValuablesMinTip,
            CfgBayWarning, CfgBayWarningTip, CfgNote, CfgNoteTip, CfgLed, CfgLedTip;

        /// <summary>
        /// 手寫繁中（zh-Hant.csv）的這份：把遊戲名稱代進句子時，名稱碰到漢字的那一側加零寬空白（PreviewText.Fill）。
        /// 繁中 mod 的短詞表看詞邊界，「多放的撬棍會被清掉」裡的 2 字名稱前後都是漢字，不加就不會被轉成繁中。
        /// 其他語言不加（簡中由繁中 mod 整句轉，用不到；也不寫進 csv，翻譯的人看不到）。
        /// </summary>
        public bool MarkNameEdges;

        /// <summary>
        /// 中文、日文的這份：程式串進句子的空白（PreviewText.Fill 在「×2」後面補的、差一點的「濾水器 2/3」、「黑市聲望 +25」）
        /// 用不斷行空白（U+00A0），和 zh、zh-Hant、ja.csv 的值一樣。遊戲的提示框（RichTextBuilder.Build）
        /// 一行放不下時在寬度內最後一個半形空白斷，句子裡有半形空白就會在那裡斷、留下很短的一行；沒有半形空白就照中文的習慣
        /// 填滿一行再切。西文照舊用半形空白（單字之間要能斷）。
        /// </summary>
        public bool NoBreakSpaces;

        /// <summary>不斷行空白（U+00A0）：看起來和半形空白一樣，遊戲的提示框與 TMP 換行時都不在這裡斷。</summary>
        internal const char NoBreakSpace = (char)0x00A0;

        /// <summary>程式串進句子的空白：NoBreakSpaces 時是不斷行空白，其他是半形空白。</summary>
        public string Space => NoBreakSpaces ? NoBreakSpace.ToString() : " ";

        /// <summary>這個語言代碼（GameState.LangCode）的句子要不要用不斷行空白：中文（zh、zh-Hant）與日文。</summary>
        internal static bool UsesNoBreakSpaces(string code) => code == "zh" || code == "zh-Hant" || code == "ja";

        /// <summary>
        /// 照目前的語言從 csv 建一份（Loc 挑語言：最長字串模式、手寫繁中、遊戲目前的語言，沒有就英文）。
        /// key 一律寫字面字串：根目錄的 tools/locale_check.py 掃得到程式用了哪些 key，en.csv 少了就擋下來。
        /// markNameEdges：這份是手寫繁中（GameState.S 在語言代碼是 zh-Hant 時傳 true）。
        /// noBreakSpaces：程式補的空白用不斷行空白（GameState.S 照 <see cref="UsesNoBreakSpaces"/> 傳）。
        /// </summary>
        internal static Strings Build(bool markNameEdges, bool noBreakSpaces) => new Strings
        {
            MarkNameEdges = markNameEdges,
            NoBreakSpaces = noBreakSpaces,
            Header = Loc.Get("tip.header"),
            HeaderPlain = Loc.Get("tip.header_plain"),
            NoJanitorial = Loc.Get("tip.no_janitorial"),
            NoJanitorialService = Loc.Get("tip.no_janitorial_service"),
            Nothing = Loc.Get("tip.nothing"),
            PartialCleared = Loc.Get("tip.partial_cleared"),
            Valuables = Loc.Get("tip.valuables"),
            PurityFail = Loc.Get("tip.purity_fail"),
            PuritySumNext = Loc.Get("tip.purity_sum_next"),
            PuritySumMax = Loc.Get("tip.purity_sum_max"),
            PurityAvgNext = Loc.Get("tip.purity_avg_next"),
            PurityAvgMax = Loc.Get("tip.purity_avg_max"),
            PuritySumMinNext = Loc.Get("tip.purity_sum_min_next"),
            PuritySumMinMax = Loc.Get("tip.purity_sum_min_max"),
            PurityAvgMinNext = Loc.Get("tip.purity_avg_min_next"),
            PurityAvgMinMax = Loc.Get("tip.purity_avg_min_max"),
            PurityFailMin = Loc.Get("tip.purity_fail_min"),
            Missing = Loc.Get("tip.missing"),
            SurplusLine = Loc.Get("tip.surplus"),
            SurplusLineNightly = Loc.Get("tip.surplus_nightly"),
            PromoHeader = Loc.Get("tip.promo_header"),
            PromoHeaderNightly = Loc.Get("tip.promo_header_nightly"),
            StackedBlocked = Loc.Get("tip.stacked_blocked"),
            HackedPaid = Loc.Get("tip.hacked_paid"),
            HackedNightly = Loc.Get("tip.hacked_nightly"),
            BannedShort = Loc.Get("banned.short"),
            RepLine = Loc.Get("banned.rep_line"),
            Arrow = Loc.Get("fmt.arrow"),
            ListSep = Loc.Get("fmt.list_sep"),
            Colon = Loc.Get("fmt.colon"),
            Times = Loc.Get("fmt.times"),
            Paren = Loc.Get("fmt.paren"),
            Adjective = Loc.Get("fmt.adjective"),
            Sentences = Loc.Get("fmt.sentences"),
            More = Loc.Get("fmt.more"),
            MoreCount = Loc.Get("fmt.more_count"),
            RandomModule = Loc.Get("cat.random_module"),
            RandomMedical = Loc.Get("cat.random_medical"),
            RandomFood = Loc.Get("cat.random_food"),
            RandomKeycard = Loc.Get("cat.random_keycard"),
            Unknown = Loc.Get("cat.unknown"),
            TagAmmo = Loc.Get("cat.tag_ammo"),
            TagModule = Loc.Get("cat.tag_module"),
            TagPoison = Loc.Get("cat.tag_poison"),
            TagSeed = Loc.Get("cat.tag_seed"),
            ReportLeft = Loc.Get("report.left"),
            ReportRepOnly = Loc.Get("report.rep_only"),
            ReportNothing = Loc.Get("report.nothing"),
            ReportNothingPlain = Loc.Get("report.nothing_plain"),
            ReportDestroyed = Loc.Get("report.destroyed"),
            TooltipTag = Loc.Get("tag.tooltip"),
            ReportTag = Loc.Get("tag.report"),
            IndNone = Loc.Get("note.none"),
            IndReady = Loc.Get("note.ready"),
            IndSurplus = Loc.Get("note.surplus"),
            IndPickup = Loc.Get("note.pickup"),
            IndBanned = Loc.Get("note.banned"),
            Reminder = Loc.Get("remind.items"),
            ReminderSurplus = Loc.Get("remind.surplus"),
            ReminderSurplusAlso = Loc.Get("remind.surplus_also"),
            ReminderSurplusNightly = Loc.Get("remind.surplus_nightly"),
            ReminderSurplusAlsoNightly = Loc.Get("remind.surplus_also_nightly"),
            ReminderStacked = Loc.Get("remind.stacked_blocked"),
            ReminderStackedAlso = Loc.Get("remind.stacked_blocked_also"),
            ReminderPartial = Loc.Get("remind.partial"),
            ReminderPartialAlso = Loc.Get("remind.partial_also"),
            ReminderValuables = Loc.Get("remind.valuables"),
            ReminderValuablesAlso = Loc.Get("remind.valuables_also"),
            Bay = Loc.Get("remind.bay"),
            BayIn = Loc.Get("remind.bay_in"),
            BaySep = Loc.Get("remind.bay_sep"),
            CfgTooltip = Loc.Get("cfg.tooltip"),
            CfgTooltipTip = Loc.Get("cfg.tooltip_tip"),
            CfgPromos = Loc.Get("cfg.promos"),
            CfgPromosTip = Loc.Get("cfg.promos_tip"),
            CfgListWarning = Loc.Get("cfg.list_warning"),
            CfgListWarningTip = Loc.Get("cfg.list_warning_tip"),
            CfgNightReport = Loc.Get("cfg.night_report"),
            CfgNightReportTip = Loc.Get("cfg.night_report_tip"),
            CfgReminder = Loc.Get("cfg.reminder"),
            CfgReminderTip = Loc.Get("cfg.reminder_tip"),
            CfgValuables = Loc.Get("cfg.valuables"),
            CfgValuablesTip = Loc.Get("cfg.valuables_tip"),
            CfgValuablesMin = Loc.Get("cfg.valuables_min"),
            CfgValuablesMinTip = Loc.Get("cfg.valuables_min_tip"),
            CfgBayWarning = Loc.Get("cfg.bay_warning"),
            CfgBayWarningTip = Loc.Get("cfg.bay_warning_tip"),
            CfgNote = Loc.Get("cfg.note"),
            CfgNoteTip = Loc.Get("cfg.note_tip"),
            CfgLed = Loc.Get("cfg.led"),
            CfgLedTip = Loc.Get("cfg.led_tip"),
        };
    }
}
