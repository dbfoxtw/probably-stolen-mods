using System;
using System.Collections.Generic;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 店內設定視窗的 11 個分頁：1.3.0 以前 ModConfig 的段落，順序照舊（General、Names、Water containers、Batteries、
    /// Machines、Status icons、Items），1.6.0 在 Items 後面加 Animals（動物）、Rats（老鼠，第 ③ 段），
    /// 決定 635 在最後加 Scanners（掃描器）；1.11.0 第二段在 Scanners 前面加 Firearms（槍械，排在掃描器前面）。
    /// 分頁名稱的字在 csv（ui_tab_*）。Water 這頁決定 179 改名「液體」（Liquids），enum 名稱與 key 照舊。
    /// 1.5.0～1.7.0 最後還有一頁 Special（特殊），裡面只有「忽略沒裝電池的冰箱」；1.8.0 搬到機器頁、拿掉這頁，
    /// 拿掉的是最後一頁，前面的號碼不變。
    /// 數字存進 settings.json 的 window.tab：1.6.0 插了 Animals、Rats，1.5.0 存的 7（特殊）讀進來會打開動物頁（主線定的 7：接受、不另外搬）；
    /// 1.6.0 開發中存的 8（第 ② 段的特殊）讀進來打開老鼠頁（主線定的：1.6.0 還沒發布，接受、不搬）；1.6.0～1.7.0 存的 9（特殊）1.8.0～1.9.0 讀進來打開機器頁
    /// （冰箱的設定搬去的那頁），決定 635 起 9 是掃描器頁，照樣打開掃描器頁（SettingDefs.TryReadTab）。
    /// 1.11.0 第二段把槍械頁插在掃描器前面：槍械是 9、掃描器變 10。1.10.0 以前存的 9（掃描器）讀進來照舊打開掃描器頁：
    /// 設定檔裡沒有槍械頁的 key 就是 1.10.0 以前寫的（每次存檔都寫全部的設定），SettingDefs.TryReadTab 把它的 9 導到 10（Claude 定的）。
    /// 之後別再插在中間，往後加。
    /// </summary>
    enum SettingPage { General, Names, Water, Batteries, Machines, Icons, Items, Animals, Rats, Firearms, Scanners }

    /// <summary>
    /// 設定鈕放在畫面的哪個角（遊戲「選項 → 按鍵綁定」的下拉）：Hidden＝不顯示。存名稱，不要改；
    /// 下拉選單照這個順序（使用者 2026-11-21：「不顯示」放最前）。預設 TopRight。
    /// </summary>
    enum ButtonCorner { Hidden, TopRight, TopLeft, BottomRight, BottomLeft }

    /// <summary>
    /// 設定的種類：開關、下拉（有選項的）、百分比（滑桿）、勾選清單（Flags，1.6.0 第 ③ 段「顯示哪些基因」起，
    /// 值是位元遮罩，第 i 項是 1 &lt;&lt; i；Choices 是每一項存的名稱，ChoiceLabels 是每一項的字）。1.13.0 起勾選清單在設定頁上是一顆「已選 5／9」的按鈕，
    /// 點了在設定視窗右邊打開子清單、一項一行（取代一行七個小按鈕）。
    /// </summary>
    enum SettingKind { Toggle, Choice, Percent, Flags }

    /// <summary>
    /// 一個設定（31 個設定的 key、預設、分頁照 1.3.0 以前的 ModConfig；1.4.0 加兩個不透明度，箱子上的圖示，
    /// 藥品純度、反應爐）。開關存 0／1，有選項的存選項的位置
    /// （Choices 是 enum 的名稱、照宣告順序，和 ModConfig.DefineEnum 的 Enum.GetNames 一樣；mod 的 enum 都是從 0 連號），
    /// 百分比存百分比本身（0～100、每格 PercentStep），勾選列存位元遮罩（1.6.0 第 ③ 段）。
    /// 標籤、說明、選項的字是函式：用到時才向 Loc 取（換語言跟著換），程式裡寫字面的 key，tools/locale_check.py 才比得到。
    /// 不碰 Unity，離線測試也編這個檔。
    /// </summary>
    sealed class SettingDef
    {
        /// <summary>百分比設定（滑桿）的範圍與一格多少（每格 5%）。</summary>
        internal const int PercentMax = 100, PercentStep = 5;

        /// <summary>在 SettingDefs.All 裡的位置（SettingValues 的陣列用它）。</summary>
        internal int Index;
        /// <summary>存進 settings.json 的 key（和 1.3.0 以前 ModConfig 的 key 一樣，定了就不要改）。</summary>
        internal readonly string Key;
        internal readonly SettingPage Page;
        internal readonly SettingKind Kind;
        /// <summary>選項存的名稱；開關、百分比是 null。</summary>
        internal readonly string[] Choices;
        internal readonly int Default;
        internal readonly Func<string> Label;
        /// <summary>說明：s＝目前語言、長前綴的資訊框字（有例子的由 Tips 填）。</summary>
        internal readonly Func<Strings, string> Tip;
        /// <summary>選項給玩家看的字（跟著遊戲語言）；開關（字是 opt_on／opt_off）、百分比是 null。</summary>
        internal readonly Func<string>[] ChoiceLabels;
        /// <summary>
        /// 以前是開關、改成選項的設定（ShowWaterPurity，ShowModuleBonus，ShowTurboReadyIcon，ShowGunModEffects，ShowWineValue）：讀到舊的 true／false 時換成哪個選項的位置；其他設定是 -1。
        /// 1.3.0 以前的 ModConfig 與開發中的 settings.json（顯示模組加成是 1.6.1 以前的 settings.json）存的都是 true／false，key 照舊、值照這個轉，
        /// 玩家關掉的不會被打開。
        /// </summary>
        internal readonly int OldTrue = -1, OldFalse = -1;

        internal bool IsToggle => Kind == SettingKind.Toggle;
        internal bool IsChoice => Kind == SettingKind.Choice;
        internal bool IsPercent => Kind == SettingKind.Percent;
        internal bool IsFlags => Kind == SettingKind.Flags;

        /// <summary>勾選列一項都沒勾時存的字（Flags；單獨出現才是 0，和其他名稱一起寫算讀不懂）。</summary>
        internal const string NoFlags = "None";

        internal SettingDef(string key, SettingPage page, SettingKind kind, string[] choices, int def, Func<string> label, Func<Strings, string> tip, Func<string>[] choiceLabels,
            int oldTrue = -1, int oldFalse = -1)
        {
            Key = key;
            Page = page;
            Kind = kind;
            Choices = choices;
            Default = def;
            Label = label;
            Tip = tip;
            ChoiceLabels = choiceLabels;
            OldTrue = oldTrue;
            OldFalse = oldFalse;
        }

        /// <summary>這個值存得進來嗎：開關 0／1、選項 0～選項數−1、百分比 0～100 而且是 PercentStep 的倍數、勾選列 0～2^項數−1。</summary>
        internal bool IsValid(int value) => Kind switch
        {
            SettingKind.Toggle => value == 0 || value == 1,
            SettingKind.Choice => value >= 0 && value < Choices.Length,
            SettingKind.Flags => value >= 0 && value < (1 << Choices.Length),
            _ => value >= 0 && value <= PercentMax && value % PercentStep == 0,
        };

        /// <summary>
        /// 值 → 存的字（開關 true／false，選項是名稱，百分比是數字，勾選列是勾了的名稱照固定順序用逗號接「Growth,Litter,Immunity」、一項都沒勾是 None）；
        /// 存不進來的當預設。
        /// </summary>
        internal string NameOf(int value)
        {
            if (!IsValid(value)) value = Default;
            switch (Kind)
            {
                case SettingKind.Toggle: return value != 0 ? "true" : "false";
                case SettingKind.Choice: return Choices[value];
                case SettingKind.Flags:
                    if (value == 0) return NoFlags;
                    var names = new List<string>();
                    for (int i = 0; i < Choices.Length; i++)
                        if ((value & (1 << i)) != 0) names.Add(Choices[i]);
                    return string.Join(",", names);
                default: return value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        /// <summary>
        /// 讀存的字（照遊戲 ConfigEntry.TryDeserialize 的寬鬆程度）：開關用 bool.TryParse（不分大小寫、前後空白）；
        /// 選項不分大小寫、去前後空白比名稱。只收名稱、不收數字（遊戲的 Enum.Parse 會收「1」，我們自己存的一律是名稱）；
        /// 以前是開關的（OldTrue ≥ 0）另外收舊的 true／false（bool.TryParse），換成 OldTrue／OldFalse。
        /// 百分比收數字（InvariantCulture，有小數也收；PercentOf 夾範圍、對齊格子），不是數字的讀不懂。
        /// 勾選列（Flags）：逗號分開，每一段去空白、不分大小寫比名稱；None 單獨出現是 0；有任何一段認不得（含空的一段、None 和別的名稱一起寫）就是讀不懂。
        /// </summary>
        internal bool TryParse(string text, out int value)
        {
            value = Default;
            if (text == null) return false;
            var s = text.Trim();
            if (s.Length == 0) return false;
            if (IsFlags) return TryParseFlags(s, out value);
            if (IsToggle)
            {
                if (!bool.TryParse(s, out bool b)) return false;
                value = b ? 1 : 0;
                return true;
            }
            if (IsPercent)
            {
                if (!double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double d)
                    || double.IsNaN(d) || double.IsInfinity(d)) return false;
                value = PercentOf(d);
                return true;
            }
            for (int i = 0; i < Choices.Length; i++)
                if (string.Equals(Choices[i], s, StringComparison.OrdinalIgnoreCase)) { value = i; return true; }
            if (OldTrue >= 0 && bool.TryParse(s, out bool old))
            {
                value = old ? OldTrue : OldFalse;
                return true;
            }
            return false;
        }

        /// <summary>勾選列的讀法（TryParse 的 Flags 那一條）；讀不懂時 value 是預設。</summary>
        bool TryParseFlags(string s, out int value)
        {
            value = Default;
            if (string.Equals(s, NoFlags, StringComparison.OrdinalIgnoreCase))
            {
                value = 0;
                return true;
            }
            int mask = 0;
            foreach (var part in s.Split(','))
            {
                var name = part.Trim();
                int bit = -1;
                for (int i = 0; i < Choices.Length; i++)
                    if (string.Equals(Choices[i], name, StringComparison.OrdinalIgnoreCase)) { bit = i; break; }
                if (bit < 0) return false;
                mask |= 1 << bit;
            }
            value = mask;
            return true;
        }

        /// <summary>存的字是以前開關的 true／false 嗎（OldTrue ≥ 0 的設定才算；搬舊設定時記一行用）。</summary>
        internal bool IsOldToggleValue(string text) => OldTrue >= 0 && text != null && bool.TryParse(text.Trim(), out _);

        /// <summary>
        /// 讀到的百分比整理成存得進來的值（主線定的）：夾在 0～100，不是 5 的倍數的照最近的 5 的倍數（剛好一半往上：92.5→95）。
        /// 玩家手改 settings.json 寫了 92，讀進來是 90（滑桿每格 5，92 拉不到）。
        /// </summary>
        internal static int PercentOf(double raw)
        {
            if (raw < 0) raw = 0;
            if (raw > PercentMax) raw = PercentMax;
            return (int)Math.Round(raw / PercentStep, MidpointRounding.AwayFromZero) * PercentStep;
        }
    }

    /// <summary>
    /// 92 個設定（存 ModData，key 與選項名稱照舊；1.4.0 加兩個不透明度，箱子上的圖示，水培礦物質範圍警告，
    /// 藥品純度，顯示反應爐，1.5.0 加忽略沒裝電池的冰箱，顯示模組加成，顯示「沒濾材」，1.6.0 加渦輪增壓器就緒圖示，還剩幾個，DNA 資料碟的特性，螢光莓的品質，酒的價值，
    /// 在箱子上顯示動物圖示，1.8.0 加水分收集器裝滿才打勾，物品頁的熱量、音樂卡帶的曲名與「已有」、心智重編程器，
    /// 動物頁的飼料那行顯示，物品頁的顯示報廢機器狀態，機器頁的顯示模組編程器，
    /// 動物頁的顯示魚的體重和肉量、老鼠頁的顯示老鼠的體重，掃描器頁的四格，槍械頁的 8 列，1.12.0 液體頁的顯示液體名稱，物品頁的顯示違禁品等級、顯示密碼解序器晶片種類，1.13.0 槍械頁的顯示槍械口徑，一般頁的顯示1×1物品的資訊、物品頁的顯示哪些模組效果，一般頁的文字粗細，1.14.0 液體頁的液體量單位、電池頁的電量單位，一般頁的資訊框位置，液體頁的顯示水的等級、物品頁的模組的字，物品頁的顯示釀酒前的狀態）與分頁的字。
    /// 順序就是視窗裡每頁由上往下的順序（定的段落內順序）。
    /// </summary>
    static class SettingDefs
    {
        static SettingDef Toggle(string key, SettingPage page, bool def, Func<string> label, Func<Strings, string> tip) =>
            new SettingDef(key, page, SettingKind.Toggle, null, def ? 1 : 0, label, tip, null);

        /// <summary>百分比（滑桿）：0～100、每格 5，def 也要在格子上。</summary>
        static SettingDef Percent(string key, SettingPage page, int def, Func<string> label, Func<Strings, string> tip)
        {
            var d = new SettingDef(key, page, SettingKind.Percent, null, def, label, tip, null);
            if (!d.IsValid(def)) throw new ArgumentException($"{key} 的預設 {def} 不在 0～100、每格 5 的格子上");
            return d;
        }

        static SettingDef Choice<T>(string key, SettingPage page, T def, Func<string> label, Func<Strings, string> tip, params Func<string>[] labels)
            where T : struct, Enum => MakeChoice(key, page, def, label, tip, labels, -1, -1);

        /// <summary>
        /// 勾選清單（Flags）：每一項存 enum 的名稱、每一項的字是 labels（和 enum 一樣多個；子清單上的字由 SettingsUI.ListItemLabel 照它組），
        /// def 是位元遮罩。
        /// </summary>
        static SettingDef Flags<T>(string key, SettingPage page, int def, Func<string> label, Func<Strings, string> tip, params Func<string>[] labels)
            where T : struct, Enum
        {
            var names = Enum.GetNames(typeof(T));
            if (labels.Length != names.Length) throw new ArgumentException($"{key} 的按鈕字有 {labels.Length} 個，enum 有 {names.Length} 個");
            var d = new SettingDef(key, page, SettingKind.Flags, names, def, label, tip, labels);
            if (!d.IsValid(def)) throw new ArgumentException($"{key} 的預設 {def} 超出範圍");
            return d;
        }

        /// <summary>以前是開關、改成選項的：舊的 true 換成 whenTrue、false 換成 whenFalse（SettingDef.OldTrue／OldFalse）。</summary>
        static SettingDef ChoiceFromToggle<T>(string key, SettingPage page, T def, T whenTrue, T whenFalse, Func<string> label, Func<Strings, string> tip,
            params Func<string>[] labels) where T : struct, Enum =>
            MakeChoice(key, page, def, label, tip, labels, Convert.ToInt32(whenTrue), Convert.ToInt32(whenFalse));

        static SettingDef MakeChoice<T>(string key, SettingPage page, T def, Func<string> label, Func<Strings, string> tip, Func<string>[] labels, int oldTrue, int oldFalse)
            where T : struct, Enum
        {
            var names = Enum.GetNames(typeof(T));
            if (labels.Length != names.Length) throw new ArgumentException($"{key} 的選項字有 {labels.Length} 個，enum 有 {names.Length} 個");
            return new SettingDef(key, page, SettingKind.Choice, names, Convert.ToInt32(def), label, tip, labels, oldTrue, oldFalse);
        }

        // 選項的字：同一個字（字級四級、上方、右上角／右下角）共用 key
        static string Small() => Loc.Get("opt_small");
        static string Medium() => Loc.Get("opt_medium");
        static string Large() => Loc.Get("opt_large");
        static string ExtraLarge() => Loc.Get("opt_extra_large");
        static string Top() => Loc.Get("opt_top");

        // General：按鍵方式、每行開頭的字、文字大小、文字粗細、長文字換行、顯示1×1物品的資訊、資訊框位置、資訊框不透明度
        internal static readonly SettingDef KeyMode = Choice("KeyMode", SettingPage.General, ProbablyStolenItemQuickInfo.KeyMode.Hold,
            () => Loc.Get("cfg_key_mode"), _ => Loc.Get("cfg_key_mode_tip"), () => Loc.Get("opt_hold"), () => Loc.Get("opt_toggle"));
        internal static readonly SettingDef Prefix = Choice("Prefix", SettingPage.General, PrefixStyle.Long,
            () => Loc.Get("cfg_prefix"), Tips.Prefix, () => Loc.Get("opt_short"), () => Loc.Get("opt_long"));
        internal static readonly SettingDef TextSize = Choice("TextSize", SettingPage.General, ProbablyStolenItemQuickInfo.TextSize.Medium,
            () => Loc.Get("cfg_text_size"), _ => Loc.Get("cfg_text_size_tip"), Small, Medium, Large, ExtraLarge);
        // 文字粗細：文字大小正下面，資訊框和名稱都管。預設自動：小的字才加粗，字越大加得越少（TextRules.Thickness）。新的 key（舊的 settings.json 沒有，用預設、不記 log）。
        // 只管畫法，不在 AffectsSnapshot
        internal static readonly SettingDef TextWeight = Choice("TextWeight", SettingPage.General, ProbablyStolenItemQuickInfo.TextWeight.Auto,
            () => Loc.Get("cfg_text_weight"), _ => Loc.Get("cfg_text_weight_tip"),
            () => Loc.Get("opt_weight_auto"), () => Loc.Get("opt_weight_normal"), () => Loc.Get("opt_weight_bold"));
        // 長文字換行：預設開（1.3.0 加的時候是關）。1.6.0 第 ③ 段重測後從名稱頁搬來、改名「長文字換行」：
        // 它除了名稱也管資訊框裡的長行（DNA 資料碟的特性、螢光莓的品質、老鼠的基因），所以放在整個 mod 的一般頁、文字大小下面。
        // key 照舊 WrapLongNames（玩家的值留著），「恢復預設」跟著它所在的頁
        internal static readonly SettingDef WrapLongNames = Toggle("WrapLongNames", SettingPage.General, true,
            () => Loc.Get("cfg_wrap_names"), _ => Loc.Get("cfg_wrap_names_tip"));
        // 顯示1×1物品的資訊（1.13.0）：「長文字換行」正下面（它管到槍械、動物、物品好幾頁的東西，放一般頁），勾選清單、八類、勾了＝顯示、預設全勾
        // （更新後畫面不變）。不變灰。新的 key（舊的 settings.json 沒有，用預設、不記 log）；key 是主線定的、存的名稱（OneCellKind）是 Claude 定的。
        // 只管資訊框的字，不在 AffectsSnapshot。說明沒有佔位符，直接寫在 csv
        internal static readonly SettingDef OneCellInfo = Flags<OneCellKind>("OneCellInfo", SettingPage.General, OneCellRules.AllShown,
            () => Loc.Get("cfg_one_cell_info"), _ => Loc.Get("cfg_one_cell_info_tip"),
            () => Loc.Get("opt_one_cell_ammunition"), () => Loc.Get("opt_one_cell_gun_mods"), () => Loc.Get("opt_one_cell_printer_chips"),
            () => Loc.Get("opt_one_cell_drugs"), () => Loc.Get("opt_one_cell_liquid_containers"), () => Loc.Get("opt_one_cell_food"),
            () => Loc.Get("opt_one_cell_roe"), () => Loc.Get("opt_one_cell_other"));
        // 資訊框位置（1.14.0）：「資訊框不透明度」正上面，左下角（預設，1.13.x 的樣子）／左上角。和名稱位置、圖示位置各管各的，不變灰。
        // 選項的字用現成的 opt_bottom_left（名稱位置的「左下角」）、opt_top_left（設定鈕位置的「左上角」）。新的 key（舊的 settings.json 沒有，用預設、不記 log）。
        // 只管畫在哪，不在 AffectsSnapshot。說明沒有佔位符
        internal static readonly SettingDef InfoBoxPosition = Choice("InfoBoxPosition", SettingPage.General, ProbablyStolenItemQuickInfo.InfoBoxPosition.BottomLeft,
            () => Loc.Get("cfg_info_box_position"), _ => Loc.Get("cfg_info_box_position_tip"), () => Loc.Get("opt_bottom_left"), () => Loc.Get("opt_top_left"));
        // 資訊框與名稱框的黑底：預設 90%（alpha 230；1.3.0 以前固定 235，約 92%，不在每格 5 的格子上）
        internal static readonly SettingDef InfoBoxOpacity = Percent("InfoBoxOpacity", SettingPage.General, 90,
            () => Loc.Get("cfg_info_box_opacity"), _ => Loc.Get("cfg_info_box_opacity_tip"));

        // Names：總是顯示名稱、名稱位置兩個（未顯示時、顯示時）、名稱文字大小、三種名稱（長名稱換行搬到一般頁）
        internal static readonly SettingDef AlwaysShowNames = Toggle("AlwaysShowNames", SettingPage.Names, false,
            () => Loc.Get("cfg_always_names"), _ => Loc.Get("cfg_always_names_tip"));
        internal static readonly SettingDef IdleNamePosition = Choice("IdleNamePosition", SettingPage.Names, ProbablyStolenItemQuickInfo.IdleNamePosition.Top,
            () => Loc.Get("cfg_idle_name_position"), _ => Loc.Get("cfg_idle_name_position_tip"), Top, () => Loc.Get("opt_center"), () => Loc.Get("opt_bottom"),
            () => Loc.Get("opt_top_left"), () => Loc.Get("opt_bottom_left"));
        internal static readonly SettingDef NamePosition = Choice("NamePosition", SettingPage.Names, ProbablyStolenItemQuickInfo.NamePosition.Top,
            () => Loc.Get("cfg_name_position"), _ => Loc.Get("cfg_name_position_tip"), Top, () => Loc.Get("opt_bottom"), () => Loc.Get("opt_info_box"));
        internal static readonly SettingDef NameTextSize = Choice("NameTextSize", SettingPage.Names, ProbablyStolenItemQuickInfo.TextSize.Large,
            () => Loc.Get("cfg_name_text_size"), _ => Loc.Get("cfg_name_text_size_tip"), Small, Medium, Large, ExtraLarge);
        internal static readonly SettingDef ShowContainerName = Toggle("ShowContainerName", SettingPage.Names, true,
            () => Loc.Get("cfg_container_name"), _ => Loc.Get("cfg_container_name_tip"));
        internal static readonly SettingDef ShowMachineName = Toggle("ShowMachineName", SettingPage.Names, true,
            () => Loc.Get("cfg_machine_name"), _ => Loc.Get("cfg_machine_name_tip"));
        internal static readonly SettingDef ShowItemName = Toggle("ShowItemName", SettingPage.Names, true,
            () => Loc.Get("cfg_item_name"), _ => Loc.Get("cfg_item_name_tip"));

        // 液體（1.4.0 第⑦段以前叫 Water containers「水容器」）：顯示液體量、顯示純度、顯示液體名稱、顯示「沒濾材」、
        // 顯示機器裡的液體（從機器頁搬來，排在單獨的容器的設定後面）。
        // key 照舊（ShowWaterVolume、ShowWaterPurity、ShowMachineWater），玩家的設定才不會被重設
        // 顯示液體量（1.9.0 以前是開關）：不顯示／空容器除外／一直顯示（新裝的預設）。key 照舊；舊的 true 換成一直顯示（升級後畫面不變）、
        // false 換成不顯示（照顯示純度的 ChoiceFromToggle）。「不顯示」用 opt_dont_show（和其他下拉一樣）；另外兩個是新字：
        // opt_except_empty 的中文是「空機器除外」、opt_icons_always 在西、法、波蘭文配「圖示」的形，都不能借
        internal static readonly SettingDef ShowWaterVolume = ChoiceFromToggle("ShowWaterVolume", SettingPage.Water, WaterVolumeMode.Always,
            WaterVolumeMode.Always, WaterVolumeMode.Off, () => Loc.Get("cfg_water_volume"), Tips.WaterVolume,
            () => Loc.Get("opt_dont_show"), () => Loc.Get("opt_except_empty_containers"), () => Loc.Get("opt_always_show"));
        // 液體量單位（1.14.0）：「顯示液體量」正下面，ml（預設）／L。選項的字 ml、L 九種語言一樣（opt_unit_ml、opt_unit_liter）。
        // 新的 key（舊的 settings.json 沒有，用預設、不記 log）。「顯示液體量」是不顯示時變灰（SettingDeps）。只管資訊框的字，不在 AffectsSnapshot。
        // 說明的 {0}、{1} 是同一瓶 3850ml 選 ml、L 時資訊框畫的字（Tips.LiquidVolumeUnit）
        internal static readonly SettingDef LiquidVolumeUnit = Choice("LiquidVolumeUnit", SettingPage.Water, ProbablyStolenItemQuickInfo.LiquidVolumeUnit.Ml,
            () => Loc.Get("cfg_liquid_volume_unit"), Tips.LiquidVolumeUnit, () => Loc.Get("opt_unit_ml"), () => Loc.Get("opt_unit_liter"));
        // 顯示純度（第⑧段以前是開關）：不顯示／整數／小數一位（新裝的預設）／小數兩位。key 照舊；舊的 true 換成小數兩位
        // （1.3.0 升上來的照舊兩位小數，畫面不變）、false 換成不顯示。
        // 「不顯示」用自己的 opt_dont_show（和其他下拉一樣是「不顯示」；opt_icons_off 在西、法、波蘭文是配「圖示」的複數形）
        internal static readonly SettingDef ShowWaterPurity = ChoiceFromToggle("ShowWaterPurity", SettingPage.Water, PurityFormat.OneDecimal,
            PurityFormat.TwoDecimals, PurityFormat.Off, () => Loc.Get("cfg_water_purity"), Tips.WaterPurity,
            () => Loc.Get("opt_dont_show"), () => Loc.Get("opt_whole_number"), () => Loc.Get("opt_one_decimal"), () => Loc.Get("opt_two_decimals"));
        // 顯示液體名稱（1.12.0）：不顯示／純度前（預設）／純度後，放在「顯示純度」下面。新的 key（舊的 settings.json 沒有，用預設、不記 log）；
        // key 是 Claude 定的。說明的 {0}、{1} 是純度前、純度後資訊框實際畫的字，位數跟著目前的「顯示純度」（Tips.LiquidName；TipReadsSettings）
        internal static readonly SettingDef ShowLiquidName = Choice("ShowLiquidName", SettingPage.Water, LiquidNameMode.BeforePurity,
            () => Loc.Get("cfg_liquid_name"), Tips.LiquidName,
            () => Loc.Get("opt_dont_show"), () => Loc.Get("opt_before_purity"), () => Loc.Get("opt_after_purity"));
        // 顯示「沒濾材」（1.5.0）：液體容器沒裝濾材時的橘字，預設開（更新後畫面不變）。
        // 設定檔沒有這個 key 時照「顯示耐久度」的值（SettingValues.Parse），之後兩個各自獨立
        // 顯示水的等級（1.14.0）：「顯示液體名稱」正下面，開關、預設開（新設定一開始就開）。「顯示液體名稱」不顯示時變灰（SettingDeps）。
        // 新的 key（舊的 settings.json 沒有，用預設、不記 log）。只管名稱那段的字，不在 AffectsSnapshot。說明的 {0} 跟著目前的「顯示純度」「顯示液體名稱」（TipReadsSettings）
        internal static readonly SettingDef ShowWaterGrade = Toggle("ShowWaterGrade", SettingPage.Water, true,
            () => Loc.Get("cfg_water_grade"), Tips.WaterGrade);
        internal static readonly SettingDef ShowNoFilter = Toggle("ShowNoFilter", SettingPage.Water, true,
            () => Loc.Get("cfg_no_filter"), Tips.NoFilter);
        internal static readonly SettingDef ShowMachineWater = Toggle("ShowMachineWater", SettingPage.Water, true,
            () => Loc.Get("cfg_machine_water"), _ => Loc.Get("cfg_machine_water_tip"));

        // Batteries：電量單位（1.14.0）、顯示電池電量、顯示今晚會充多少電
        // 電量單位（1.14.0）：電池頁最上面，kJ（預設）／%。選項的字 kJ、% 九種語言一樣（opt_unit_kj、opt_unit_percent）。
        // 單獨的電池、充能器、電池槽裡那顆、機器的電那行共用（機器頁的「顯示電量」也用它，跨兩頁），所以不變灰。
        // 新的 key（舊的 settings.json 沒有，用預設、不記 log）。只管資訊框的字，不在 AffectsSnapshot。說明的例子由 Tips.BatteryChargeUnit 組
        internal static readonly SettingDef BatteryChargeUnit = Choice("BatteryChargeUnit", SettingPage.Batteries, ProbablyStolenItemQuickInfo.BatteryChargeUnit.Kilojoule,
            () => Loc.Get("cfg_battery_charge_unit"), Tips.BatteryChargeUnit, () => Loc.Get("opt_unit_kj"), () => Loc.Get("opt_unit_percent"));
        internal static readonly SettingDef ShowBatteryCharge = Toggle("ShowBatteryCharge", SettingPage.Batteries, true,
            () => Loc.Get("cfg_battery_charge"), _ => Loc.Get("cfg_battery_charge_tip"));
        internal static readonly SettingDef ShowBatteryTonightCharge = Toggle("ShowBatteryTonightCharge", SettingPage.Batteries, true,
            () => Loc.Get("cfg_battery_tonight_charge"), _ => Loc.Get("cfg_battery_tonight_charge_tip"));

        // Machines：在箱子上顯示機器圖示（1.6.0 第 ④ 段測完從狀態圖示頁搬來）、
        // 電量、今晚的電力收支、原因、進度、成品數這些共用的，接著顯示反應爐、顯示渦輪增壓器就緒圖示、顯示模組編程器、
        // 顯示心智重編程器（只管某一種物品的
        // 顯示開關，共用的設定放在上面），最後三列是只管某一種機器的（水培礦物質範圍警告從「顯示原因」下面搬來、
        // 忽略沒裝電池的冰箱從拿掉的特殊頁搬來、水分收集器裝滿才打勾是 1.8.0 新的，照搬來的先後）。
        // 在箱子上顯示機器圖示（1.6.0 第 ④ 段測完以前叫「箱子上的圖示」、在狀態圖示頁最後、也管動物）：機器頁最上面，預設全部。
        // key 照舊 ContainerIcons（玩家的值留著），「恢復預設」跟著它所在的頁。「不顯示」和狀態圖示的 Off 共用一個字
        internal static readonly SettingDef ContainerIcons = Choice("ContainerIcons", SettingPage.Machines, ContainerIconMode.All,
            () => Loc.Get("cfg_container_icons"), _ => Loc.Get("cfg_container_icons_tip"),
            () => Loc.Get("opt_icons_off"), () => Loc.Get("opt_warning_only"), () => Loc.Get("opt_warning_and_idle"), () => Loc.Get("opt_all"));
        // 顯示渦輪增壓器就緒圖示（1.6.0）：「顯示反應爐」下面（1.7.0 以前是機器頁第二列，
        // 第 ④ 段測完以前在狀態圖示頁「顯示完成圖示」下面），預設開。key 照舊（玩家的值留著）。
        // 可以用的增壓器的 ✓ 跟著它、不跟「顯示完成圖示」。舊的 ModConfig 與 1.5.0 的 settings.json 沒有這個 key，用預設。
        // 決定 559 起三選一（1.6.0～1.8.1 是開關）：不顯示／高級與超科技／全部（預設）。這是發布過的開關，舊的 true／false 一定要搬
        // （照顯示純度、顯示模組加成的 ChoiceFromToggle：true → 全部（升級後畫面不變）、false → 不顯示）；不照開發中的閒置圖示當壞值。
        // 「不顯示」「全部」用現成的 opt_icons_off、opt_all（和閒置圖示一樣是圖示的下拉），中間的「高級與超科技」是新字
        internal static readonly SettingDef ShowTurboReadyIcon = ChoiceFromToggle("ShowTurboReadyIcon", SettingPage.Machines, TurboReadyMode.All,
            TurboReadyMode.All, TurboReadyMode.Off, () => Loc.Get("cfg_turbo_ready_icon"), _ => Loc.Get("cfg_turbo_ready_icon_tip"),
            () => Loc.Get("opt_icons_off"), () => Loc.Get("opt_turbo_advanced_hypertech"), () => Loc.Get("opt_all"));
        // 顯示模組編程器：「顯示渦輪增壓器就緒圖示」下面，預設開。照心智重編程器一個開關管可用次數那行與就緒的 ✓
        // （含箱子上的 ✓，ReadDisplay 給 Display.ModuleProgrammer、ReadIcons 給 IconSettings.ProgrammerReady），和增壓器的三選一互不影響。
        // 也管資訊框的行，所以和心智重編程器一樣不跟「狀態圖示」變灰。新的 key（沒發布過），舊的 settings.json 沒有這個 key，用預設（開）
        internal static readonly SettingDef ShowModuleProgrammer = Toggle("ShowModuleProgrammer", SettingPage.Machines, true,
            () => Loc.Get("cfg_module_programmer"), Tips.ModuleProgrammer);
        // 顯示心智重編程器：充能、冷卻還剩幾天與用得上時的 ✓（含箱子上的 ✓），預設開。照「顯示反應爐」一個開關管行與圖示
        // （Settings.ShowMindReprogrammer 給 ReadContext、ReadIcons 給 IconSettings.MindReprogrammer）。
        // 決定 486 從物品頁最後搬到機器頁「顯示渦輪增壓器就緒圖示」下面（渦輪增壓器在機器頁，心智重編程器放在一起），key 不變
        internal static readonly SettingDef ShowMindReprogrammer = Toggle("ShowMindReprogrammer", SettingPage.Machines, true,
            () => Loc.Get("cfg_mind_reprogrammer"), Tips.MindReprogrammer);
        internal static readonly SettingDef ShowMachinePower = Toggle("ShowMachinePower", SettingPage.Machines, true,
            () => Loc.Get("cfg_machine_power"), Tips.MachinePower);
        internal static readonly SettingDef ShowMachineTonightNet = Toggle("ShowMachineTonightNet", SettingPage.Machines, true,
            () => Loc.Get("cfg_machine_tonight_net"), _ => Loc.Get("cfg_machine_tonight_net_tip"));
        // 顯示今晚不會運作的原因（1.13.x 以前是開關）：不顯示／1 個（預設）／最多 2 個／最多 3 個。key 照舊；舊的 true 換成 1 個、
        // false 換成不顯示（照顯示純度的 ChoiceFromToggle，更新後畫面不變）。「不顯示」用 opt_dont_show，另外三個是新字。位置不變
        internal static readonly SettingDef ShowMachineReason = ChoiceFromToggle("ShowMachineReason", SettingPage.Machines, MachineReasonMode.One,
            MachineReasonMode.One, MachineReasonMode.Off, () => Loc.Get("cfg_machine_reason"), Tips.MachineReason,
            () => Loc.Get("opt_dont_show"), () => Loc.Get("opt_reason_one"), () => Loc.Get("opt_reason_up_to_two"), () => Loc.Get("opt_reason_up_to_three"));
        internal static readonly SettingDef ShowMachineProgress = Toggle("ShowMachineProgress", SettingPage.Machines, true,
            () => Loc.Get("cfg_machine_progress"), Tips.MachineProgress);
        internal static readonly SettingDef ShowMachineOutput = Toggle("ShowMachineOutput", SettingPage.Machines, true,
            () => Loc.Get("cfg_machine_output"), Tips.MachineOutput);
        // 顯示反應爐：成品數下面、顯示渦輪增壓器就緒圖示上面，預設開（1.7.0 以前是機器頁最後）。舊的 ModConfig 沒有這個 key，搬的時候用預設
        internal static readonly SettingDef ShowReactor = Toggle("ShowReactor", SettingPage.Machines, true,
            () => Loc.Get("cfg_reactor"), Tips.Reactor);
        // 水培礦物質範圍警告（1.4.0 第⑦段叫「礦物質超出範圍算警告」、在狀態圖示頁；1.7.0 以前在「顯示原因」下面）：
        // 「顯示心智重編程器」下面（時是「顯示反應爐」下面，在中間插了兩列），預設開。舊的 ModConfig 沒有這個 key，搬的時候用預設
        internal static readonly SettingDef MineralWarning = Toggle("MineralWarning", SettingPage.Machines, true,
            () => Loc.Get("cfg_mineral_warning"), Tips.MineralWarning);
        // 忽略沒裝電池的冰箱：預設關（更新後畫面不變）。1.5.0～1.7.0 在特殊頁（只有它一列），1.8.0 搬到機器頁、key 照舊（玩家的值留著），
        // 「恢復預設」跟著機器頁。舊的 ModConfig 沒有這個 key，搬的時候用預設
        internal static readonly SettingDef IgnoreFridgesWithoutBattery = Toggle("IgnoreFridgesWithoutBattery", SettingPage.Machines, false,
            () => Loc.Get("cfg_ignore_fridges_without_battery"), Tips.IgnoreFridges);
        // 水分收集器裝滿才打勾（1.8.0）：機器頁最後，預設關（更新後畫面不變）。開著時水分收集器只在容器滿了才 ✓
        // （MachineLogic.Status 的 moistureFullOnly）。說明沒有例子，直接寫在 csv。舊的 ModConfig 與 1.7.0 以前的 settings.json 沒有這個 key，用預設
        internal static readonly SettingDef MoistureFarmFullOnly = Toggle("MoistureFarmFullOnly", SettingPage.Machines, false,
            () => Loc.Get("cfg_moisture_farm_full_only"), _ => Loc.Get("cfg_moisture_farm_full_only_tip"));

        // Status icons：狀態圖示、圖示位置、圖示底色、圖示底色不透明度、三個開關（閒置是三選一）。
        // 1.6.0 第 ④ 段測完起只剩共用的 7 列：渦輪增壓器就緒圖示與箱子上的圖示搬到機器頁、動物的箱子上的圖示在動物頁
        internal static readonly SettingDef StatusIcons = Choice("StatusIcons", SettingPage.Icons, StatusIconMode.WithKey,
            () => Loc.Get("cfg_status_icons"), _ => Loc.Get("cfg_status_icons_tip"),
            () => Loc.Get("opt_icons_off"), () => Loc.Get("opt_icons_with_key"), () => Loc.Get("opt_icons_always"));
        internal static readonly SettingDef StatusIconPosition = Choice("StatusIconPosition", SettingPage.Icons, ProbablyStolenItemQuickInfo.StatusIconPosition.TopRight,
            () => Loc.Get("cfg_status_icon_position"), _ => Loc.Get("cfg_status_icon_position_tip"),
            () => Loc.Get("opt_top_right"), () => Loc.Get("opt_bottom_right"));
        internal static readonly SettingDef StatusIconBackground = Choice("StatusIconBackground", SettingPage.Icons, ProbablyStolenItemQuickInfo.StatusIconBackground.Dark,
            () => Loc.Get("cfg_status_icon_background"), _ => Loc.Get("cfg_status_icon_background_tip"),
            () => Loc.Get("opt_dark"), () => Loc.Get("opt_light"));
        // 圖示框的不透明度：Dark、Light 共用，預設 80%（取代 Dark alpha 110、Light alpha 90）
        internal static readonly SettingDef StatusIconOpacity = Percent("StatusIconOpacity", SettingPage.Icons, 80,
            () => Loc.Get("cfg_status_icon_opacity"), _ => Loc.Get("cfg_status_icon_opacity_tip"));
        internal static readonly SettingDef ShowWarningIcon = Toggle("ShowWarningIcon", SettingPage.Icons, true,
            () => Loc.Get("cfg_warning_icon"), Tips.WarningIcon);
        // 顯示閒置圖示（1.4.0 第⑦段以前是開關）：不顯示／空機器除外（預設）／全部。key 照舊；開發中存著 true／false 的檔照壞值退回預設。
        // 「不顯示」和狀態圖示的 Off 共用一個字，「全部」和箱子上的圖示共用
        internal static readonly SettingDef ShowIdleIcon = Choice("ShowIdleIcon", SettingPage.Icons, IdleIconMode.ExceptEmpty,
            () => Loc.Get("cfg_idle_icon"), Tips.IdleIcon,
            () => Loc.Get("opt_icons_off"), () => Loc.Get("opt_except_empty"), () => Loc.Get("opt_all"));
        internal static readonly SettingDef ShowDoneIcon = Toggle("ShowDoneIcon", SettingPage.Icons, true,
            () => Loc.Get("cfg_done_icon"), _ => Loc.Get("cfg_done_icon_tip"));

        // Items：熱度、違禁品等級、使用次數、耐久度、金屬錠純度、藥品純度、模組加成
        internal static readonly SettingDef ShowStolenHeat = Toggle("ShowStolenHeat", SettingPage.Items, true,
            () => Loc.Get("cfg_stolen_heat"), Tips.StolenHeat);
        // 顯示違禁品等級（1.12.0）：不顯示／全部（預設）／中級以上／高級以上，放在「顯示贓物熱度」下面。「不顯示」「全部」用現成的 opt_dont_show、opt_all。
        // 新的 key（舊的 settings.json 沒有，用預設、不記 log）；key 與選項存的名稱是 Claude 定的。說明的 {0}、{1} 是短、長前綴時資訊框實際畫的字（Tips.ContrabandLevel）。
        // 只管資訊框的字，不在 AffectsSnapshot、不變灰
        internal static readonly SettingDef ShowContrabandLevel = Choice("ShowContrabandLevel", SettingPage.Items, ContrabandMode.All,
            () => Loc.Get("cfg_contraband_level"), Tips.ContrabandLevel,
            () => Loc.Get("opt_dont_show"), () => Loc.Get("opt_all"), () => Loc.Get("opt_mid_and_up"), () => Loc.Get("opt_high_and_up"));
        internal static readonly SettingDef ShowUseCount = Toggle("ShowUseCount", SettingPage.Items, true,
            () => Loc.Get("cfg_use_count"), Tips.UseCount);
        // 顯示還剩幾個（1.6.0）：使用次數後面，預設開。說明的例子 5/9 各語言一樣，直接寫在 csv
        internal static readonly SettingDef ShowItemsLeft = Toggle("ShowItemsLeft", SettingPage.Items, true,
            () => Loc.Get("cfg_items_left"), _ => Loc.Get("cfg_items_left_tip"));
        // 顯示報廢機器狀態：「顯示還剩幾個」正下面，預設開。報廢機器的「未開」那行、卡名、零件數都跟著它（「顯示還剩幾個」不再管報廢機器）。說明沒有例子，直接寫在 csv。舊的 settings.json 沒有這個 key，用預設、不記 log（照之前新加的設定）。
        // 只管資訊框的行，不在 AffectsSnapshot。key 是 Claude 照現有 key 的命名風格定的（Show＋遊戲的名詞 Ruined Machine＋Status）
        internal static readonly SettingDef ShowRuinedMachineStatus = Toggle("ShowRuinedMachineStatus", SettingPage.Items, true,
            () => Loc.Get("cfg_ruined_machine_status"), _ => Loc.Get("cfg_ruined_machine_status_tip"));
        internal static readonly SettingDef ShowDurability = Toggle("ShowDurability", SettingPage.Items, true,
            () => Loc.Get("cfg_durability"), Tips.Durability);
        internal static readonly SettingDef ShowIngotPurity = Toggle("ShowIngotPurity", SettingPage.Items, true,
            () => Loc.Get("cfg_ingot_purity"), Tips.IngotPurity);
        // 顯示藥品純度：金屬錠純度後面，預設開。舊的 ModConfig 沒有這個 key，搬的時候用預設
        internal static readonly SettingDef ShowDrugPurity = Toggle("ShowDrugPurity", SettingPage.Items, true,
            () => Loc.Get("cfg_drug_purity"), Tips.DrugPurity);
        // 顯示模組加成（1.5.0）：藥品純度後面，舊的 ModConfig 與 1.4.0 的 settings.json 沒有這個 key，用預設。
        // 決定 426 起是三選一（1.6.1 以前是開關）：不顯示／數值／數值＋效果（預設）。key 照舊；舊的 true 搬成數值＋效果、false 搬成不顯示
        // （照顯示純度的 ChoiceFromToggle）。「不顯示」用 opt_dont_show（和其他下拉一樣）
        internal static readonly SettingDef ShowModuleBonus = ChoiceFromToggle("ShowModuleBonus", SettingPage.Items, ModuleBonusMode.ValuesAndEffects,
            ModuleBonusMode.ValuesAndEffects, ModuleBonusMode.Off, () => Loc.Get("cfg_module_bonus"), Tips.ModuleBonus,
            () => Loc.Get("opt_dont_show"), () => Loc.Get("opt_module_values"), () => Loc.Get("opt_module_values_effects"));
        // 顯示哪些模組效果（1.13.0）：「顯示模組加成」正下面，勾選清單、九項照 ModuleRules.EffectIds、預設全勾（更新後畫面不變）；
        // 「顯示模組加成」不是「數值＋效果」時變灰（SettingDeps）。子清單上寫遊戲的全名（ItemReader.GameEffectFullName，照目前語言現查），拿不到時寫這裡的字
        // （mod 的短名 info_module_effect_*，和資訊框同一組）。新的 key（舊的 settings.json 沒有，用預設、不記 log）；key 是主線定的。只管資訊框的字，不在 AffectsSnapshot
        internal static readonly SettingDef ModuleEffectsShown = Flags<ModuleEffectKind>("ModuleEffectsShown", SettingPage.Items, ModuleRules.AllEffectsShown,
            () => Loc.Get("cfg_module_effects_shown"), _ => Loc.Get("cfg_module_effects_shown_tip"),
            () => Loc.Get("info_module_effect_premium"), () => Loc.Get("info_module_effect_inferior"), () => Loc.Get("info_module_effect_receiver"),
            () => Loc.Get("info_module_effect_top_mount"), () => Loc.Get("info_module_effect_side_mount"), () => Loc.Get("info_module_effect_overvolted"),
            () => Loc.Get("info_module_effect_degrading"), () => Loc.Get("info_module_effect_learning_algorithm"), () => Loc.Get("info_module_effect_negative_feedback"));
        // 模組的字（1.14.0）：「顯示哪些模組效果」正下面，一般（預設，1.13.x 的樣子）／縮寫。「顯示模組加成」不顯示時變灰（選「數值」時加成的名稱照樣縮寫）。
        // 新的 key（舊的 settings.json 沒有，用預設、不記 log）。只管資訊框的字，不在 AffectsSnapshot。說明的 {0}～{2} 由 Tips.ModuleText 照資訊框的字填
        internal static readonly SettingDef ModuleText = Choice("ModuleText", SettingPage.Items, ModuleTextMode.Normal,
            () => Loc.Get("cfg_module_text"), Tips.ModuleText, () => Loc.Get("opt_module_text_normal"), () => Loc.Get("opt_module_text_abbreviated"));
        // 顯示特殊模組名稱：模組加成正下面，預設開。說明沒有例子（{0}），直接寫在 csv。
        // 舊的 ModConfig 與 1.6.1 以前的 settings.json 沒有這個 key，用預設
        internal static readonly SettingDef ShowSpecialModuleNames = Toggle("ShowSpecialModuleNames", SettingPage.Items, true,
            () => Loc.Get("cfg_special_module_names"), _ => Loc.Get("cfg_special_module_names_tip"));
        // 顯示密碼解序器晶片種類（1.12.0）：「顯示特殊模組名稱」正下面（寫的「模組頁」，設定視窗沒有這一頁，
        // 特殊模組名稱在物品頁，照「正下面」放），開關、預設開。晶片上與解序器資訊框的那一行都跟著它。說明的 {0} 是資訊框上的字（Tips.DesequencerChipType）。
        // 新的 key（舊的 settings.json 沒有，用預設、不記 log）；key 是 Claude 定的。只管資訊框的字，不在 AffectsSnapshot、不變灰
        internal static readonly SettingDef ShowDesequencerChipType = Toggle("ShowDesequencerChipType", SettingPage.Items, true,
            () => Loc.Get("cfg_desequencer_chip_type"), Tips.DesequencerChipType);
        // 1.6.0：模組加成（是特殊模組名稱）後面依序是 DNA 資料碟的特性、螢光莓的品質（三選一）、酒的價值，都預設顯示。
        // 舊的 ModConfig 與 1.5.0 的 settings.json 沒有這三個 key，用預設
        internal static readonly SettingDef ShowDnaTrait = Toggle("ShowDnaTrait", SettingPage.Items, true,
            () => Loc.Get("cfg_dna_trait"), Tips.DnaTrait);
        // 螢光莓的品質：不顯示／品質（預設）／釀酒加分。「不顯示」用 opt_dont_show（和顯示純度一樣）
        internal static readonly SettingDef ShowBerryQuality = Choice("ShowBerryQuality", SettingPage.Items, BerryQualityMode.Quality,
            () => Loc.Get("cfg_berry_quality"), Tips.BerryQuality,
            () => Loc.Get("opt_dont_show"), () => Loc.Get("opt_berry_quality"), () => Loc.Get("opt_berry_wine_score"));
        // 顯示釀酒前的狀態：「顯示螢光莓的品質」和「顯示酒的價值和等級」中間，不顯示／缺料（預設）／缺料和分數；「不顯示」用 opt_dont_show。
        // 只管還沒開始發酵的酒瓶，發酵中、釀好的照「顯示酒的價值和等級」（兩個各管各的）。說明的 {0}～{3} 由 Tips.WinePrep 照資訊框的字填。
        // 新的 key（舊的 settings.json 與舊的 ModConfig 沒有，用預設、不記 log）；key 是主線定的。只管資訊框的字，不在 AffectsSnapshot、不變灰
        internal static readonly SettingDef ShowWinePrep = Choice("ShowWinePrep", SettingPage.Items, WinePrepMode.Missing,
            () => Loc.Get("cfg_wine_prep"), Tips.WinePrep,
            () => Loc.Get("opt_dont_show"), () => Loc.Get("opt_wine_missing"), () => Loc.Get("opt_wine_missing_score"));
        // 顯示酒的價值和等級（名稱從「顯示酒的價值」改成這個）：釀好的價值、發酵中的天數與等級都歸它。
        // 決定 824 起是三選一（1.14.0 以前是開關）：不顯示／價值（1.14.0 開著時的樣子）／價值和等級（預設）。key、位置照舊；舊的 true 搬成價值和等級
        // （更新後就看得到等級）、false 搬成不顯示（照顯示模組加成的 ChoiceFromToggle）。「不顯示」用 opt_dont_show（和其他下拉一樣），
        // 另外兩個是新字。說明的 {0}～{2} 由 Tips.WineValue 照資訊框的字填
        internal static readonly SettingDef ShowWineValue = ChoiceFromToggle("ShowWineValue", SettingPage.Items, WineValueMode.ValueAndGrade,
            WineValueMode.ValueAndGrade, WineValueMode.Off, () => Loc.Get("cfg_wine_value"), Tips.WineValue,
            () => Loc.Get("opt_dont_show"), () => Loc.Get("opt_wine_value"), () => Loc.Get("opt_wine_value_grade"));
        // 1.8.0 第 ② 段：酒的價值後面依序是顯示熱量、顯示音樂卡帶的曲名、顯示音樂卡帶的「已有」（物品頁最後），
        // 位置是主線定的（顯示心智重編程器原本接在最後，搬到機器頁）。舊的 ModConfig 與 1.7.0 以前的 settings.json 沒有這三個 key，用預設（不記 log，照之前新加的設定）。
        // key 是 Claude 照現有 key 的命名風格定的（Show＋遊戲的名詞：Calories、Cassette）。
        // 都不在 AffectsSnapshot：快照存的是原始的（卡帶照每首、每種狀態的卷數存，三選一在畫的時候才套）
        // 顯示熱量：預設開
        internal static readonly SettingDef ShowCalories = Toggle("ShowCalories", SettingPage.Items, true,
            () => Loc.Get("cfg_calories"), Tips.Calories);
        // 顯示音樂卡帶的曲名：曲名與狀態兩行，預設開
        internal static readonly SettingDef ShowCassetteTracks = Toggle("ShowCassetteTracks", SettingPage.Items, true,
            () => Loc.Get("cfg_cassette_tracks"), Tips.CassetteTracks);
        // 顯示音樂卡帶的「已有」：不顯示／一樣或更好（預設）／同一狀態，只畫在客人賣的卡帶上。
        // 「不顯示」用 opt_dont_show（和其他下拉一樣）
        internal static readonly SettingDef ShowCassetteHaveOne = Choice("ShowCassetteHaveOne", SettingPage.Items, CassetteHaveMode.SameOrBetter,
            () => Loc.Get("cfg_cassette_have_one"), Tips.CassetteHaveOne,
            () => Loc.Get("opt_dont_show"), () => Loc.Get("opt_same_or_better"), () => Loc.Get("opt_same_condition"));

        // 動物（1.6.0 第 ② 段）：在箱子上顯示動物圖示（第 ④ 段測完加的，最上面）、
        // 魚（第 ③ 段的老鼠共用）的性別、年齡（以前是年齡和體重）、狀態、健康值，都預設開（全部）；決定 592 在年齡下面加魚的體重和肉量。
        // 在箱子上顯示動物圖示：不顯示／只有警告／全部（預設，和拆開以前一樣）。選項用現成的字（opt_dont_show、opt_warning_only、opt_all）。
        // 舊的 ModConfig 與 1.5.0 的 settings.json、第 ④ 段測完以前的開發版都沒有這個 key，用預設（不照 ContainerIcons 搬：拆開以前動物也跟著它，
        // 但它的「警告和閒置」對動物沒有意義，沒定要搬，用預設）。只影響畫的時候怎麼換算，不在 AffectsSnapshot
        internal static readonly SettingDef AnimalContainerIcons = Choice("AnimalContainerIcons", SettingPage.Animals, AnimalIconMode.All,
            () => Loc.Get("cfg_animal_container_icons"), _ => Loc.Get("cfg_animal_container_icons_tip"),
            () => Loc.Get("opt_dont_show"), () => Loc.Get("opt_warning_only"), () => Loc.Get("opt_all"));
        // 舊的 ModConfig 與 1.5.0 的 settings.json 沒有這四個 key，用預設。說明是決定 339 的定稿（含老鼠）
        internal static readonly SettingDef ShowAnimalSex = Toggle("ShowAnimalSex", SettingPage.Animals, true,
            () => Loc.Get("cfg_animal_sex"), _ => Loc.Get("cfg_animal_sex_tip"));
        // 決定 592 起只管年齡（成魚與老鼠的 13天、魚苗的剩2天）；1.8.1 以前叫「顯示動物的年齡和體重」，key 照舊
        internal static readonly SettingDef ShowAnimalAge = Toggle("ShowAnimalAge", SettingPage.Animals, true,
            () => Loc.Get("cfg_animal_age"), Tips.AnimalAge);
        // 顯示魚的體重和肉量：不顯示／體重／肉量（預設）／都寫，放在「顯示動物的年齡」正下面（Claude 定的）。
        // 「不顯示」用現成的 opt_dont_show。沒寫這個 key 時照 ShowAnimalAge 搬（SettingValues.Parse）。只管資訊框的字，不在 AffectsSnapshot、不變灰。
        // key 與選項名稱是 Claude 定的
        internal static readonly SettingDef ShowFishWeightAndMeat = Choice("ShowFishWeightAndMeat", SettingPage.Animals, FishWeightMode.Meat,
            () => Loc.Get("cfg_fish_weight_meat"), Tips.FishWeightAndMeat,
            () => Loc.Get("opt_dont_show"), () => Loc.Get("opt_weight"), () => Loc.Get("opt_meat"), () => Loc.Get("opt_weight_and_meat"));
        internal static readonly SettingDef ShowAnimalStatus = Toggle("ShowAnimalStatus", SettingPage.Animals, true,
            () => Loc.Get("cfg_animal_status"), Tips.AnimalStatus);
        internal static readonly SettingDef ShowAnimalHealth = Toggle("ShowAnimalHealth", SettingPage.Animals, true,
            () => Loc.Get("cfg_animal_health"), Tips.AnimalHealth);
        // 顯示飼料（1.6.0 第 ④ 段）：不顯示／只有警告／全部（預設），放動物頁最後。選項用現成的字（opt_dont_show、opt_warning_only、opt_all）。
        // 舊的 ModConfig 與 1.5.0 的 settings.json 沒有這個 key，用預設。改了會改變全店快照存的循環水養殖系統的 ⚠（AffectsSnapshot）
        internal static readonly SettingDef ShowFeed = Choice("ShowFeed", SettingPage.Animals, FeedMode.All,
            () => Loc.Get("cfg_show_feed"), Tips.ShowFeed,
            () => Loc.Get("opt_dont_show"), () => Loc.Get("opt_warning_only"), () => Loc.Get("opt_all"));
        // 飼料那行顯示（1.8.0）：熱量和天數（預設，升級後畫面不變）／熱量／天數，放在「顯示飼料」下面（動物頁最後）；
        // 「顯示飼料」不是「全部」時變灰（SettingDeps）。舊的 ModConfig 與 1.7.0 以前的 settings.json 沒有這個 key，用預設、不記 log。
        // 只管資訊框的字（⚠ 與原因照舊），不在 AffectsSnapshot。key 是 Claude 照現有 key 的命名風格定的（英文名稱 Feed line shows）
        internal static readonly SettingDef FeedLineShows = Choice("FeedLineShows", SettingPage.Animals, FeedLineMode.CaloriesAndDays,
            () => Loc.Get("cfg_feed_line_shows"), Tips.FeedLineShows,
            () => Loc.Get("opt_calories_and_days"), () => Loc.Get("opt_calories"), () => Loc.Get("opt_days"));

        // 老鼠（1.6.0 第 ③ 段）：顯示生病的老鼠、顯示朊病毒病（三選一，預設只寫字）、
        // 顯示老鼠的基因和絕育（三選一，預設顯示基因或絕育（344 時是只顯示絕育）；key 照舊是 ShowRatGenes，開發中存的 WithScanner、Always 讀不懂、退回預設，決定 344）、
        // 基因顯示哪個值（三選一，預設平均）、顯示哪些基因（勾選清單，預設長、仔、免；1.13.0 起是子清單）。都不看基因掃描器。
        // 舊的 ModConfig 與 1.5.0 的 settings.json 沒有這五個 key，用預設。「不顯示」用 opt_dont_show（和顯示純度一樣）。
        // 生病、朊病毒病改了會改變全店快照存的箱子台數（AffectsSnapshot）
        // 顯示老鼠的體重：老鼠頁第一列（Claude 定的：體重是第一行的內容，排在狀態、基因那些上面），開關、預設開。
        // 沒寫這個 key 時照 ShowAnimalAge 搬（SettingValues.Parse）。只管資訊框的字，不在 AffectsSnapshot、不變灰。key 是 Claude 定的
        internal static readonly SettingDef ShowRatWeight = Toggle("ShowRatWeight", SettingPage.Rats, true,
            () => Loc.Get("cfg_rat_weight"), Tips.RatWeight);
        internal static readonly SettingDef ShowRatDisease = Choice("ShowRatDisease", SettingPage.Rats, RatAlertMode.Text,
            () => Loc.Get("cfg_rat_disease"), Tips.RatDisease,
            () => Loc.Get("opt_dont_show"), () => Loc.Get("opt_text_only"), () => Loc.Get("opt_text_and_warning"));
        internal static readonly SettingDef ShowRatPrion = Choice("ShowRatPrion", SettingPage.Rats, RatAlertMode.Text,
            () => Loc.Get("cfg_rat_prion"), Tips.RatPrion,
            () => Loc.Get("opt_dont_show"), () => Loc.Get("opt_text_only"), () => Loc.Get("opt_text_and_warning"));
        internal static readonly SettingDef ShowRatGenes = Choice("ShowRatGenes", SettingPage.Rats, RatGenesMode.GenesOrNeutered,
            () => Loc.Get("cfg_rat_genes"), Tips.RatGenes,
            () => Loc.Get("opt_dont_show"), () => Loc.Get("opt_neutered_only"), () => Loc.Get("opt_genes_or_neutered"));
        internal static readonly SettingDef RatGeneValue = Choice("RatGeneValue", SettingPage.Rats, RatGeneValueMode.Average,
            () => Loc.Get("cfg_rat_gene_value"), _ => Loc.Get("cfg_rat_gene_value_tip"),
            () => Loc.Get("opt_average"), () => Loc.Get("opt_best"), () => Loc.Get("opt_worst"));
        // 每一項的字是資訊框的縮寫（info_gene_*，和基因那行同一組字）。1.13.0 起是子清單（取代一行七個小按鈕與滑上去顯示全名）：
        // 每一行寫「全名（縮寫）」（SettingDefs.GeneListLabel；全名是遊戲字串表的字，拿不到時只寫縮寫），key、存的值、預設都不變
        internal static readonly SettingDef RatGenesShown = Flags<RatGene>("RatGenesShown", SettingPage.Rats, RatRules.DefaultGenesShown,
            () => Loc.Get("cfg_rat_genes_shown"), _ => Loc.Get("cfg_rat_genes_shown_tip"),
            () => Loc.Get("info_gene_growth"), () => Loc.Get("info_gene_litter"), () => Loc.Get("info_gene_immunity"), () => Loc.Get("info_gene_max_health"),
            () => Loc.Get("info_gene_longevity"), () => Loc.Get("info_gene_hunger"), () => Loc.Get("info_gene_fertility"));

        // 槍械（1.11.0 第二段）：掃描器頁前面的一頁，照決定 669 的順序（印表機晶片名稱、晶片的「已有」、彈藥的口徑與種類、
        // 槍械數值、狀態、消音器、大小、槍械模組的加減），全部預設開（「已有」預設含可編程）。1.13.0 在彈藥下面加顯示槍械口徑，變 9 列；
        // 槍械模組的加減改三選一。都只管資訊框的字（全店快照存的是原始的晶片清單，
        // 三選一在畫的時候才套），不在 AffectsSnapshot、不變灰（名稱與「已有」各自獨立）。key 是 Claude 照現有 key 的命名風格定的（口徑的是主線定的）。
        // 1.10.0 以前的 settings.json 沒有原本的 8 個 key，用預設、不記 log。說明的例子由 Tips 填；槍械數值的說明沒有佔位符
        internal static readonly SettingDef ShowPrinterChipNames = Toggle("ShowPrinterChipNames", SettingPage.Firearms, true,
            () => Loc.Get("cfg_printer_chip_names"), Tips.PrinterChipNames);
        // 「不顯示」用 opt_dont_show（和其他下拉一樣）
        internal static readonly SettingDef ShowPrinterChipHaveOne = Choice("ShowPrinterChipHaveOne", SettingPage.Firearms, ChipHaveMode.WithProgrammable,
            () => Loc.Get("cfg_printer_chip_have_one"), Tips.PrinterChipHaveOne,
            () => Loc.Get("opt_dont_show"), () => Loc.Get("opt_chips_only"), () => Loc.Get("opt_with_programmable"));
        internal static readonly SettingDef ShowAmmoCodes = Toggle("ShowAmmoCodes", SettingPage.Firearms, true,
            () => Loc.Get("cfg_ammo_codes"), Tips.AmmoCodes);
        // 顯示槍械口徑（1.13.0）：「顯示彈藥的口徑與種類」正下面，開關、預設開。和「顯示槍械大小」都開時口徑與大小同一行兩欄。
        // 新的 key（舊的 settings.json 沒有，用預設、不記 log）；key 是主線定的。說明的 {0} 是 CaliberText 的「10mm」（Tips.FirearmCaliber）
        internal static readonly SettingDef ShowFirearmCaliber = Toggle("ShowFirearmCaliber", SettingPage.Firearms, true,
            () => Loc.Get("cfg_firearm_caliber"), Tips.FirearmCaliber);
        internal static readonly SettingDef ShowFirearmStats = Toggle("ShowFirearmStats", SettingPage.Firearms, true,
            () => Loc.Get("cfg_firearm_stats"), _ => Loc.Get("cfg_firearm_stats_tip"));
        internal static readonly SettingDef ShowFirearmCondition = Toggle("ShowFirearmCondition", SettingPage.Firearms, true,
            () => Loc.Get("cfg_firearm_condition"), Tips.FirearmCondition);
        internal static readonly SettingDef ShowFirearmSuppressor = Toggle("ShowFirearmSuppressor", SettingPage.Firearms, true,
            () => Loc.Get("cfg_firearm_suppressor"), Tips.FirearmSuppressor);
        internal static readonly SettingDef ShowFirearmSize = Toggle("ShowFirearmSize", SettingPage.Firearms, true,
            () => Loc.Get("cfg_firearm_size"), Tips.FirearmSize);
        // 顯示槍械模組的加減（三選一；1.11.0～1.12.0 是開關）：不顯示／只寫最好的／全部（預設）。key 照舊；舊的 true 搬成全部（更新後畫面不變）、
        // false 搬成不顯示（照顯示模組加成的 ChoiceFromToggle）。「不顯示」用 opt_dont_show（和其他下拉一樣）；「全部」另開 opt_gun_mod_all：
        // opt_all 在西文是 Todos、法文是 Toutes（配別的名詞的性），放在「效果」（efectos、effets，陽性）上讀不通，新字用不分性的 Todo、Tout；「只寫最好的」是新字
        internal static readonly SettingDef ShowGunModEffects = ChoiceFromToggle("ShowGunModEffects", SettingPage.Firearms, GunModEffectsMode.All,
            GunModEffectsMode.All, GunModEffectsMode.Off, () => Loc.Get("cfg_gun_mod_effects"), Tips.GunModEffects,
            () => Loc.Get("opt_dont_show"), () => Loc.Get("opt_best_only"), () => Loc.Get("opt_gun_mod_all"));

        // 掃描器：一格一台工具「要求有＜工具＞」，開關、預設關（勾＝多一個條件，沒勾＝和以前一樣，更新後畫面不變）。
        // 不跟其他頁的設定連動、不變灰（SettingDeps 沒有規則）。每格管哪些資訊（一樣資訊只歸一格管）：
        // - 要求有水質掃描器：液體的純度（單獨的容器、機器裡的液體）、淨水器的「已淨化完」、淨水器與蒸發器容器不空時的「缺水」、礦物質警告的水那一半；
        //   擁有水質掃描器或成分光譜儀都算。也管箱子上的圖示（淨水器、蒸發器的 💤＋✓、水耕機的 ⚠），所以在 AffectsSnapshot。說明的 {0} 是資訊框的「已淨化完」。
        // - 要求有成分光譜儀：藥品純度（液體不歸它管）。只管資訊框的字。
        // - 要求有基因掃描器：基因的最佳、最差（有就算、不用開著；沒有時改寫平均）。只管資訊框的字。說明的 {0}～{2} 是三個選項的字。
        // - 要求有植物分析儀：礦物質警告的種子那一半（最佳養分濃度）。也管水耕機的 ⚠，在 AffectsSnapshot。說明沒有佔位符，裡面的「要求有水質掃描器」照各語言那一格的名稱寫。
        // key 是主線定的。舊的 settings.json 沒有這四個 key，用預設、不記 log
        internal static readonly SettingDef RequireAquaScan = Toggle("RequireAquaScan", SettingPage.Scanners, false,
            () => Loc.Get("cfg_require_aquascan"), Tips.RequireAquaScan);
        internal static readonly SettingDef RequireChemScanner = Toggle("RequireChemScanner", SettingPage.Scanners, false,
            () => Loc.Get("cfg_require_chem_scanner"), _ => Loc.Get("cfg_require_chem_scanner_tip"));
        internal static readonly SettingDef RequireGeneScanner = Toggle("RequireGeneScanner", SettingPage.Scanners, false,
            () => Loc.Get("cfg_require_gene_scanner"), Tips.RequireGeneScanner);
        internal static readonly SettingDef RequirePlantAnalyser = Toggle("RequirePlantAnalyser", SettingPage.Scanners, false,
            () => Loc.Get("cfg_require_plant_analyser"), _ => Loc.Get("cfg_require_plant_analyser_tip"));

        /// <summary>
        /// 全部 92 個（1.6.0 加渦輪增壓器就緒圖示、物品頁的還剩幾個、DNA 資料碟的特性、螢光莓的品質、酒的價值，
        /// 第 ② 段加動物頁的四個，第 ③ 段加老鼠頁的五個，第 ④ 段加動物頁的顯示飼料，第 ④ 段測完加動物頁的在箱子上顯示動物圖示、
        /// 把在箱子上顯示機器圖示與渦輪增壓器就緒圖示搬到機器頁最上面，1.8.0 加機器頁的水分收集器裝滿才打勾、
        /// 水培礦物質範圍警告與忽略沒裝電池的冰箱搬到機器頁最後，1.8.0 第 ② 段在物品頁最後加熱量、卡帶的曲名、卡帶的「已有」、心智重編程器，
        /// 把渦輪增壓器就緒圖示與心智重編程器搬到機器頁「顯示反應爐」下面；在動物頁最後加飼料那行顯示；
        /// 在物品頁「顯示還剩幾個」下面加顯示報廢機器狀態；在機器頁「顯示渦輪增壓器就緒圖示」下面加顯示模組編程器；
        /// 在動物頁「顯示動物的年齡」下面加顯示魚的體重和肉量、在老鼠頁第一列加顯示老鼠的體重；
        /// 在最後加掃描器頁的四格，變 71 個；1.11.0 第二段在掃描器頁前面加槍械頁的 8 列，變 79 個，1.12.0 在液體頁「顯示純度」下面加顯示液體名稱，變 80 個，1.12.0 第二段在物品頁「顯示贓物熱度」下面加顯示違禁品等級、「顯示特殊模組名稱」下面加顯示密碼解序器晶片種類，變 82 個，1.13.0 在槍械頁「顯示彈藥的口徑與種類」下面加顯示槍械口徑，變 83 個，1.13.0 第二段在一般頁「長文字換行」下面加顯示1×1物品的資訊、物品頁「顯示模組加成」下面加顯示哪些模組效果，變 85 個，之後在一般頁「文字大小」下面加文字粗細，變 86 個，1.14.0 在液體頁「顯示液體量」下面加液體量單位、電池頁最上面加電量單位，變 88 個，一般頁「資訊框不透明度」上面加資訊框位置，變 89 個，液體頁「顯示液體名稱」下面加顯示水的等級、物品頁「顯示哪些模組效果」下面加模組的字，變 91 個，物品頁「顯示螢光莓的品質」下面加顯示釀酒前的狀態，變 92 個），
        /// 照分頁、頁裡由上往下的順序（上面的欄位都初始化完才建這個清單：靜態欄位照宣告順序初始化）。
        /// </summary>
        internal static readonly IReadOnlyList<SettingDef> All = Build(
            KeyMode, Prefix, TextSize, TextWeight, WrapLongNames, OneCellInfo, InfoBoxPosition, InfoBoxOpacity,
            AlwaysShowNames, IdleNamePosition, NamePosition, NameTextSize, ShowContainerName, ShowMachineName, ShowItemName,
            ShowWaterVolume, LiquidVolumeUnit, ShowWaterPurity, ShowLiquidName, ShowWaterGrade, ShowNoFilter, ShowMachineWater,
            BatteryChargeUnit, ShowBatteryCharge, ShowBatteryTonightCharge,
            ContainerIcons, ShowMachinePower, ShowMachineTonightNet, ShowMachineReason, ShowMachineProgress, ShowMachineOutput, ShowReactor,
            ShowTurboReadyIcon, ShowModuleProgrammer, ShowMindReprogrammer, MineralWarning, IgnoreFridgesWithoutBattery, MoistureFarmFullOnly,
            StatusIcons, StatusIconPosition, StatusIconBackground, StatusIconOpacity, ShowWarningIcon, ShowIdleIcon, ShowDoneIcon,
            ShowStolenHeat, ShowContrabandLevel, ShowUseCount, ShowItemsLeft, ShowRuinedMachineStatus, ShowDurability, ShowIngotPurity, ShowDrugPurity, ShowModuleBonus,
            ModuleEffectsShown, ModuleText, ShowSpecialModuleNames, ShowDesequencerChipType, ShowDnaTrait, ShowBerryQuality, ShowWinePrep, ShowWineValue,
            ShowCalories, ShowCassetteTracks, ShowCassetteHaveOne,
            AnimalContainerIcons, ShowAnimalSex, ShowAnimalAge, ShowFishWeightAndMeat, ShowAnimalStatus, ShowAnimalHealth, ShowFeed, FeedLineShows,
            ShowRatWeight, ShowRatDisease, ShowRatPrion, ShowRatGenes, RatGeneValue, RatGenesShown,
            ShowPrinterChipNames, ShowPrinterChipHaveOne, ShowAmmoCodes, ShowFirearmCaliber, ShowFirearmStats, ShowFirearmCondition, ShowFirearmSuppressor, ShowFirearmSize, ShowGunModEffects,
            RequireAquaScan, RequireChemScanner, RequireGeneScanner, RequirePlantAnalyser);

        static IReadOnlyList<SettingDef> Build(params SettingDef[] defs)
        {
            for (int i = 0; i < defs.Length; i++) defs[i].Index = i;
            return defs;
        }

        /// <summary>
        /// 分頁的數量（SettingPage 的個數；1.5.0 加 Special 變 8，1.6.0 加 Animals 變 9，第 ③ 段加 Rats 變 10，
        /// 1.8.0 拿掉 Special 變 9，加 Scanners 變 10；1.11.0 第二段在 Scanners 前面加 Firearms 變 11）。
        /// </summary>
        internal const int PageCount = 11;

        /// <summary>
        /// settings.json 的 window.tab 直接讀得回來的分頁（0～PageCount-1，0～9，1.11.0 第二段起 0～10；Settings 讀檔時經過 TryReadTab，不收的從第一頁開）。
        /// 1.4.0 存的 0～6 照讀；1.5.0 存的 7（特殊）讀進來是動物頁（Animals 插在 Special 前面，主線定的：接受、不另外搬）；
        /// 1.6.0 開發中存的 8（第 ② 段的特殊）讀進來是老鼠頁（主線定的：還沒發布，接受、不搬）。
        /// 之後減少分頁時，超出的舊值也照這裡不收。
        /// </summary>
        internal static bool IsValidTab(int tab) => tab >= 0 && tab < PageCount;

        /// <summary>
        /// settings.json 的 window.tab 存的號碼 → 打開哪一頁（Settings 讀檔時叫；回傳 false＝不收，從第一頁開）：照 IsValidTab。
        /// 1.8.0～1.9.0 把 1.6.0～1.7.0 存的 9（特殊頁）導到機器頁；決定 635 加的掃描器頁正好是第 9 頁，
        /// 再導過去的話停在掃描器頁的玩家每次都會回到機器頁，所以拿掉（Claude 定的：只有停在特殊頁之後、1.8.0 起設定檔一次都沒寫過的人
        /// 會打開掃描器頁，無害；打開視窗不存分頁，換了分頁、改了設定或拖了視窗才寫新的號碼）。
        /// 這一個是 1.11.0 起寫的設定檔（有槍械頁）的讀法：號碼照讀。1.10.0 以前寫的看下一個多載。
        /// </summary>
        internal static bool TryReadTab(int saved, out int tab)
        {
            tab = saved;
            return IsValidTab(tab);
        }

        /// <summary>
        /// 同上，beforeFirearms＝設定檔是 1.10.0 以前寫的（"settings" 裡沒有槍械頁的 key：每次存檔都寫全部的設定，1.11.0 起一定有；Settings.ReadWindow 判斷）。
        /// 那時 9 是掃描器頁，1.11.0 第二段把槍械頁插在它前面，所以舊的 9 導到現在的掃描器頁（10），停在掃描器頁的玩家更新後照樣打開掃描器頁
        /// （Claude 定的）。0～8 不變。1.10.0 以前只有 OldPageCount（10）頁、只會存 0～9，舊檔的 10 以上（手改、壞掉的檔）不收、從第一頁開：
        /// 先照舊的頁數檢查原值再搬（GPT 發布審查 2026-12-19-2304 #2，記的 TODO；以前只看搬完的號碼，舊檔的 10 會被當成現在的掃描器頁收下）。
        /// 1.11.0 起寫的設定檔照讀（10 是掃描器頁）。
        /// </summary>
        internal static bool TryReadTab(int saved, bool beforeFirearms, out int tab)
        {
            if (!beforeFirearms) return TryReadTab(saved, out tab);
            tab = saved;
            if (saved < 0 || saved >= OldPageCount) return false;
            if (saved == (int)SettingPage.Firearms) tab = (int)SettingPage.Scanners;
            return true;
        }

        /// <summary>1.10.0 以前的分頁數（加掃描器頁以後 0～9；1.11.0 第二段插了槍械頁才變 11）：TryReadTab 檢查舊檔的號碼用。</summary>
        internal const int OldPageCount = 10;

        /// <summary>
        /// 改了會讓全店快照存的機器狀態過時的設定（Settings.Set、ResetPage 改到時丟掉快照，箱子上的圖示馬上照新設定）：
        /// 「水培礦物質範圍警告」（水耕機的 ⚠）、「忽略沒裝電池的冰箱」（被忽略的冰箱在箱子表裡是沒有狀態的一台）、
        /// 1.6.0 第 ③ 段的「顯示生病的老鼠」「顯示朊病毒病」（生病、朊病毒病當不當 ⚠：箱子表存的老鼠 ⚠ 台數跟著變）、
        /// 第 ④ 段的「顯示飼料」（不顯示時循環水養殖系統沒有飼料的 ⚠，機器區跟著）、
        /// 1.8.0 的「水分收集器裝滿才打勾」（水分收集器的 ✓，箱子表存的完成台數跟著變）、
        /// 掃描器頁的「要求有水質掃描器」（淨水器、蒸發器靠成分的原因不判斷時沒有 💤＋✓，水耕機的 ⚠）、「要求有植物分析儀」（水耕機的 ⚠）。
        /// 其他設定只影響畫的時候怎麼換算（IconSettings.BoxStatus）或資訊框的行，快照存的原始台數不用重算。
        /// </summary>
        internal static bool AffectsSnapshot(SettingDef d) => ReferenceEquals(d, MineralWarning) || ReferenceEquals(d, IgnoreFridgesWithoutBattery)
            || ReferenceEquals(d, ShowRatDisease) || ReferenceEquals(d, ShowRatPrion) || ReferenceEquals(d, ShowFeed) || ReferenceEquals(d, MoistureFarmFullOnly)
            || ReferenceEquals(d, RequireAquaScan) || ReferenceEquals(d, RequirePlantAnalyser);

        /// <summary>
        /// 說明的例子跟著別的設定目前的值的（SettingsUI 在指到 ⓘ 時才組說明，不是建列的時候就組好）：「顯示液體名稱」的例子照目前的「顯示純度」位數寫
        /// （Tips.LiquidName），同一個視窗裡改了顯示純度，再指液體名稱的 ⓘ 就是新的位數。
        /// </summary>
        internal static bool TipReadsSettings(SettingDef d) => ReferenceEquals(d, ShowLiquidName) || ReferenceEquals(d, ShowWaterGrade);

        /// <summary>分頁的名稱。</summary>
        internal static string PageLabel(SettingPage page)
        {
            switch (page)
            {
                case SettingPage.General: return Loc.Get("ui_tab_general");
                case SettingPage.Names: return Loc.Get("ui_tab_names");
                case SettingPage.Water: return Loc.Get("ui_tab_water");
                case SettingPage.Batteries: return Loc.Get("ui_tab_batteries");
                case SettingPage.Machines: return Loc.Get("ui_tab_machines");
                case SettingPage.Icons: return Loc.Get("ui_tab_icons");
                case SettingPage.Animals: return Loc.Get("ui_tab_animals");
                case SettingPage.Rats: return Loc.Get("ui_tab_rats");
                case SettingPage.Firearms: return Loc.Get("ui_tab_firearms");
                case SettingPage.Scanners: return Loc.Get("ui_tab_scanners");
                default: return Loc.Get("ui_tab_items");
            }
        }

        /// <summary>
        /// 勾選清單的子清單的標題：模組效果、老鼠基因、1×1的物品。不是勾選清單的回空字串（不會用到）。
        /// </summary>
        internal static string ListTitle(SettingDef d)
        {
            if (ReferenceEquals(d, ModuleEffectsShown)) return Loc.Get("ui_list_module_effects");
            if (ReferenceEquals(d, RatGenesShown)) return Loc.Get("ui_list_rat_genes");
            if (ReferenceEquals(d, OneCellInfo)) return Loc.Get("ui_list_one_cell");
            return "";
        }

        /// <summary>勾選清單勾了幾項（value 只數 Choices 那幾位；多出來的位不算）。不是勾選清單回 0。</summary>
        internal static int FlagCount(SettingDef d, int value)
        {
            if (d == null || !d.IsFlags) return 0;
            int n = 0;
            for (int i = 0; i < d.Choices.Length; i++)
                if ((value & (1 << i)) != 0) n++;
            return n;
        }

        /// <summary>
        /// 設定頁上勾選清單那顆按鈕的字：「已選 5／9」（英文 5 of 9）。數字用 InvariantCulture 轉好再填（照資訊框的數字）。
        /// </summary>
        internal static string FlagsSummary(SettingDef d, int value) =>
            Loc.Get("ui_list_count", FlagCount(d, value).ToString(System.Globalization.CultureInfo.InvariantCulture),
                (d != null && d.Choices != null ? d.Choices.Length : 0).ToString(System.Globalization.CultureInfo.InvariantCulture));

        /// <summary>
        /// 「顯示哪些基因」子清單的一行：「全名（縮寫）」（英文 Growth Rate (G)；括號全形、半形照語言，格式在 csv 的 ui_list_gene）。
        /// 全名拿不到（null、空白）時只寫縮寫（資訊框上的字，對得起來）。
        /// </summary>
        internal static string GeneListLabel(string fullName, string abbreviation) =>
            string.IsNullOrWhiteSpace(fullName) ? abbreviation : Loc.Get("ui_list_gene", fullName, abbreviation);

        /// <summary>開關的字（綠底「開」、灰底「關」）。</summary>
        internal static string OnOff(bool on) => on ? Loc.Get("opt_on") : Loc.Get("opt_off");

        /// <summary>設定鈕位置的選項字（遊戲選項的下拉，照 ButtonCorner 的順序）。</summary>
        internal static IList<string> CornerLabels() => new List<string>
        {
            Loc.Get("opt_hidden"), Loc.Get("opt_top_right"), Loc.Get("opt_top_left"), Loc.Get("opt_bottom_right"), Loc.Get("opt_bottom_left"),
        };

        /// <summary>第一次進店的提示裡設定鈕在哪個角的字（{1}；英文 top-right 這類、中文右上角這類）。Hidden 不跳提示，給空字串。</summary>
        internal static string CornerInHint(ButtonCorner corner)
        {
            switch (corner)
            {
                case ButtonCorner.TopRight: return Loc.Get("ui_hint_top_right");
                case ButtonCorner.TopLeft: return Loc.Get("ui_hint_top_left");
                case ButtonCorner.BottomRight: return Loc.Get("ui_hint_bottom_right");
                case ButtonCorner.BottomLeft: return Loc.Get("ui_hint_bottom_left");
                default: return "";
            }
        }
    }

    /// <summary>
    /// 85 個設定目前的值（存 ModData 的 settings.json 的 "settings"）。讀值不配置記憶體（Runner 每幀讀幾個）。
    /// 不碰 Unity，離線測試也編這個檔：讀寫來回、缺 key 與壞值用預設、從 1.3.0 以前的 ModConfig 搬過來（含兩個舊值轉換，與顯示純度的 true／false）、恢復一頁的預設。
    /// </summary>
    sealed class SettingValues
    {
        readonly int[] _v;

        /// <summary>全部是預設值。</summary>
        internal SettingValues()
        {
            var all = SettingDefs.All;
            _v = new int[all.Count];
            for (int i = 0; i < all.Count; i++) _v[i] = all[i].Default;
        }

        internal int Get(SettingDef d) => _v[d.Index];
        internal bool On(SettingDef d) => _v[d.Index] != 0;

        /// <summary>改值（存不進來的不收：超出範圍、百分比不在格子上）；回傳有沒有變。</summary>
        internal bool Set(SettingDef d, int value)
        {
            if (!d.IsValid(value) || _v[d.Index] == value) return false;
            _v[d.Index] = value;
            return true;
        }

        /// <summary>這一頁的設定全部恢復預設；回傳改了幾個。</summary>
        internal int ResetPage(SettingPage page)
        {
            int n = 0;
            foreach (var d in SettingDefs.All)
                if (d.Page == page && Set(d, d.Default)) n++;
            return n;
        }

        /// <summary>這一頁是不是全部都是預設值。</summary>
        internal bool PageIsDefault(SettingPage page)
        {
            foreach (var d in SettingDefs.All)
                if (d.Page == page && _v[d.Index] != d.Default) return false;
            return true;
        }

        /// <summary>
        /// 從 settings.json 的 "settings" 讀（key → 存的字；開關的 JSON true／false 也先轉成字）。沒有的 key、空字串用預設（不算問題）；
        /// 讀不懂的用預設，problems 記「key＝值」（log 一行）。多出來的 key 不理（寫回時由呼叫的人保留）。
        /// 沒寫 ShowNoFilter（1.4.0 的 settings.json、1.3.0 以前的 ModConfig 經 FromOldConfig 搬過來的）時照 ShowDurability 讀到的值：
        /// 1.4.0 以前液體容器的「沒濾材」跟著「顯示耐久度」，把它關掉的人那時看不到「沒濾材」，升級後不要突然冒出來。
        /// 有寫的（含讀不懂、退回預設的壞值）照它自己的值，不看耐久度。
        /// 沒寫 ShowRatWeight、ShowFishWeightAndMeat（1.8.1 以前的 settings.json；把「顯示動物的年齡和體重」拆成三個）時照 ShowAnimalAge 讀到的值
        /// ：老鼠的體重照它的開關；魚開著 → 肉量、關著 → 不顯示。原本關掉的人升級後不會冒出體重、肉量。
        /// 有寫的照它自己的值、壞值退回預設，不看年齡；都不記 log（和 ShowNoFilter 一樣不是舊值轉換）。1.3.0 以前的 ModConfig 沒有 ShowAnimalAge，三個都是預設。
        /// 沒寫 ShowLiquidName（1.11.x 以前的 settings.json；1.12.0 加的）、有寫 ShowWaterPurity 而且讀出來是不顯示時，ShowLiquidName 也是不顯示：
        /// 純度關著時名稱單獨一行，特地關掉純度的人更新後每個容器會多一行「水」，液量也關著的話「顯示機器裡的液體」也從灰的變回能用。
        /// 純度是其他值（含壞值退回預設）、或沒寫純度時照預設（純度前）。有寫 ShowLiquidName 的照它自己的值。不記 log。
        /// 1.3.0 以前的 ModConfig（FromOldConfig 也經過這裡）存的 false 會先轉成不顯示，一樣推。
        /// </summary>
        internal static SettingValues Parse(IReadOnlyDictionary<string, string> raw, List<string> problems)
        {
            var v = new SettingValues();
            if (raw == null) return v;
            foreach (var d in SettingDefs.All)
            {
                if (!Has(raw, d.Key, out var s)) continue;
                if (d.TryParse(s, out int value)) v._v[d.Index] = value;
                else problems?.Add($"{d.Key}＝{s}");
            }
            if (!Has(raw, SettingDefs.ShowNoFilter.Key, out _))
                v._v[SettingDefs.ShowNoFilter.Index] = v._v[SettingDefs.ShowDurability.Index];
            bool age = v._v[SettingDefs.ShowAnimalAge.Index] != 0;
            if (!Has(raw, SettingDefs.ShowRatWeight.Key, out _))
                v._v[SettingDefs.ShowRatWeight.Index] = age ? 1 : 0;
            if (!Has(raw, SettingDefs.ShowFishWeightAndMeat.Key, out _))
                v._v[SettingDefs.ShowFishWeightAndMeat.Index] = (int)(age ? FishWeightMode.Meat : FishWeightMode.Off);
            // 決定 735：1.11.x 的設定檔沒有 ShowLiquidName；特地把「顯示純度」關掉的人，「顯示液體名稱」也當作不顯示（不然更新後每個容器多一行「水」）
            if (!Has(raw, SettingDefs.ShowLiquidName.Key, out _) && Has(raw, SettingDefs.ShowWaterPurity.Key, out _)
                && v._v[SettingDefs.ShowWaterPurity.Index] == (int)PurityFormat.Off)
                v._v[SettingDefs.ShowLiquidName.Index] = (int)LiquidNameMode.Off;
            return v;
        }

        /// <summary>raw 有沒有寫這個 key：沒有 key、null、空白字串都算沒寫（用預設）。</summary>
        static bool Has(IReadOnlyDictionary<string, string> raw, string key, out string s) =>
            raw.TryGetValue(key, out s) && s != null && s.Trim().Length > 0;

        /// <summary>
        /// 從 1.3.0 以前的 ModConfig 搬過來（Settings 用探測讀出 ModConfigs\dbfoxtw.item-quick-info.json 存的原始字串，
        /// ""＝設定檔沒有這個 key）。讀法和 Parse 一樣，另外照舊做兩個舊值轉換（notes 記轉了什麼）：
        /// - 1.1.0：名稱位置的 Label 改名 InfoBox（Rules.IsOldNamePosition）。
        /// - 1.3.0：設定檔還沒有 IdleNamePosition、而且（轉完的）名稱位置是 InfoBox → 名稱位置（資訊框未顯示時）設成 BottomLeft（Rules.IdleNeedsBottomLeft）。
        /// 1.4.0 拿掉的 ShowRealPurity 這類多出來的 key 不理。顯示純度的 true／false（改成選項）由 SettingDef.TryParse 轉，這裡只記一行。
        /// </summary>
        internal static SettingValues FromOldConfig(IReadOnlyDictionary<string, string> raw, List<string> problems, List<string> notes)
        {
            var copy = new Dictionary<string, string>();
            if (raw != null)
                foreach (var kv in raw) copy[kv.Key] = kv.Value;
            string Raw(string key) => copy.TryGetValue(key, out var s) && s != null ? s : "";
            if (Rules.IsOldNamePosition(Raw(SettingDefs.NamePosition.Key)))
            {
                copy[SettingDefs.NamePosition.Key] = nameof(ProbablyStolenItemQuickInfo.NamePosition.InfoBox);
                notes?.Add("名稱位置的舊值 Label 轉成 InfoBox（1.1.0 改名）");
            }
            var v = Parse(copy, problems);
            var shown = (NamePosition)v.Get(SettingDefs.NamePosition);
            if (Rules.IdleNeedsBottomLeft(Raw(SettingDefs.IdleNamePosition.Key), shown))
            {
                v.Set(SettingDefs.IdleNamePosition, (int)ProbablyStolenItemQuickInfo.IdleNamePosition.BottomLeft);
                notes?.Add("名稱位置是 InfoBox：名稱位置（資訊框未顯示時）設成 BottomLeft，常駐名稱照舊在左下角（1.3.0 拆成兩個設定）");
            }
            var purity = SettingDefs.ShowWaterPurity;
            if (purity.IsOldToggleValue(Raw(purity.Key)))
                notes?.Add($"顯示純度的舊值 {Raw(purity.Key).Trim()} 轉成 {purity.NameOf(v.Get(purity))}（1.4.0 改成選項）");
            // 顯示液體量（改成三選一）：1.3.0 以前的 ModConfig 存的一定是 true／false，由 TryParse 轉，照顯示純度記一行
            var volume = SettingDefs.ShowWaterVolume;
            if (volume.IsOldToggleValue(Raw(volume.Key)))
                notes?.Add($"顯示液體量的舊值 {Raw(volume.Key).Trim()} 轉成 {volume.NameOf(v.Get(volume))}（改成三選一）");
            // 顯示模組加成是 1.5.0 才加的，1.3.0 以前的 ModConfig 照理不會有；萬一有（手寫的）照樣由 TryParse 轉、記一行
            var module = SettingDefs.ShowModuleBonus;
            if (module.IsOldToggleValue(Raw(module.Key)))
                notes?.Add($"顯示模組加成的舊值 {Raw(module.Key).Trim()} 轉成 {module.NameOf(v.Get(module))}（改成三選一）");
            // 顯示渦輪增壓器就緒圖示是 1.6.0 才加的，同上：萬一有也由 TryParse 轉、記一行
            var turbo = SettingDefs.ShowTurboReadyIcon;
            if (turbo.IsOldToggleValue(Raw(turbo.Key)))
                notes?.Add($"顯示渦輪增壓器就緒圖示的舊值 {Raw(turbo.Key).Trim()} 轉成 {turbo.NameOf(v.Get(turbo))}（改成三選一）");
            // 顯示酒的價值是 1.6.0 才加的，同上：萬一有也由 TryParse 轉、記一行
            var wine = SettingDefs.ShowWineValue;
            if (wine.IsOldToggleValue(Raw(wine.Key)))
                notes?.Add($"顯示酒的價值的舊值 {Raw(wine.Key).Trim()} 轉成 {wine.NameOf(v.Get(wine))}（改成三選一）");
            return v;
        }

        /// <summary>寫進 settings.json 的 "settings"：照 SettingDefs.All 的順序，開關寫 bool、選項寫名稱、百分比寫整數（value）。</summary>
        internal IEnumerable<(string key, SettingKind kind, int value, string name)> Entries()
        {
            foreach (var d in SettingDefs.All)
                yield return (d.Key, d.Kind, _v[d.Index], d.NameOf(_v[d.Index]));
        }
    }

    /// <summary>
    /// 拖滑桿時還沒存的改動（拖的時候生效、放開才存檔）：記下每個設定這一段第一次改之前的值，放開時比一下有沒有真的變
    /// （拖過去又拖回原位的不寫檔）。一次只會拖一條，但放開的事件萬一漏了（拖到一半關視窗），下一條接著記也照樣對。不碰 Unity，離線測試。
    /// </summary>
    sealed class PendingChanges
    {
        readonly Dictionary<int, int> _before = new Dictionary<int, int>();

        /// <summary>有沒有記著還沒存的改動。</summary>
        internal bool Any => _before.Count > 0;

        /// <summary>改 d 之前叫：這一段第一次改它時記下原本的值（之後再改不蓋掉）。</summary>
        internal void Note(SettingDef d, int before)
        {
            if (!_before.ContainsKey(d.Index)) _before[d.Index] = before;
        }

        /// <summary>記著的設定裡有沒有哪個和原本的值不一樣。</summary>
        internal bool Changed(SettingValues values)
        {
            var all = SettingDefs.All;
            foreach (var kv in _before)
                if (values.Get(all[kv.Key]) != kv.Value) return true;
            return false;
        }

        /// <summary>存過檔（整份寫出去）或放棄時清掉。</summary>
        internal void Clear() => _before.Clear();
    }

    /// <summary>設定鈕位置的讀法：不分大小寫、去前後空白比名稱；讀不懂回 false（用預設 TopRight）。</summary>
    static class Corners
    {
        internal const ButtonCorner Default = ButtonCorner.TopRight;

        internal static bool TryParse(string text, out ButtonCorner corner)
        {
            corner = Default;
            if (text == null) return false;
            var s = text.Trim();
            foreach (ButtonCorner c in Enum.GetValues(typeof(ButtonCorner)))
                if (string.Equals(c.ToString(), s, StringComparison.OrdinalIgnoreCase)) { corner = c; return true; }
            return false;
        }

        internal static bool IsTop(ButtonCorner c) => c == ButtonCorner.TopRight || c == ButtonCorner.TopLeft;
        internal static bool IsRight(ButtonCorner c) => c == ButtonCorner.TopRight || c == ButtonCorner.BottomRight;
    }

    /// <summary>
    /// 分頁欄（取代一排與 ◀ ▶）：分頁在視窗左邊由上往下排，全部看得到，不用捲。
    /// 欄子的高和右邊一欄（頁區＋恢復預設那一列）一樣，11 個分頁時按鈕 32 高、間距 4 剛好放滿；以後分頁變多時按鈕自動縮矮，
    /// 免得分頁欄比右邊高、把整個視窗撐高。不碰 Unity，離線測試。
    /// </summary>
    static class TabColumn
    {
        /// <summary>按鈕平常的高（機器樣式按鈕的高，和設定的列一樣）與間距；最矮縮到 MinHeight（再矮字會擠到按鈕的邊）。</summary>
        internal const float Height = 32f, Gap = 4f, MinHeight = 28f;

        /// <summary>
        /// count 個分頁放進 available 高時，每顆按鈕的高與間距：
        /// - 32 高、間距 4 放得下就用它（分頁比較少時欄子比較短、靠上排，不撐開：按鈕拉高不好看）。
        /// - 放不下：先縮按鈕（間距維持 4，高取整數），縮到 28 為止。
        /// - 再放不下：按鈕固定 28，縮間距（取整數，最少 0）。還是放不下時回 (28, 0)，讓那一列自己變高（現在的 392 高要多到 15 個分頁才會發生）。
        /// </summary>
        internal static (float height, float gap) Fit(int count, float available)
        {
            if (count <= 0) return (Height, Gap);
            if (count * Height + (count - 1) * Gap <= available) return (Height, Gap);
            float h = (float)Math.Floor((available - Gap * (count - 1)) / count);
            if (h >= MinHeight) return (h, Gap);
            if (count == 1) return (MinHeight, 0f);
            float g = (float)Math.Floor((available - MinHeight * count) / (count - 1));
            return (MinHeight, g > 0f ? g : 0f);
        }
    }

    /// <summary>
    /// 設定之間的依賴：控制它的設定在某個值時，這一列沒有作用，店內設定視窗把它變灰、點不動（值保留不改，條件回來時照舊）。
    /// 只做使用者定的這幾組（掃描器頁的四格不變灰），同一頁的控制的列都在被控制的列上面（「狀態圖示」那組有三列在別頁，「水分收集器裝滿才打勾」的兩個控制的列都在別頁）：
    /// - 老鼠頁：「顯示老鼠的基因和絕育」不是「顯示基因或絕育」時，「基因顯示哪個值」「顯示哪些基因」。
    /// - 狀態圖示頁：「狀態圖示」選「不顯示」時，下面 6 列（位置、底色、不透明度、警告、閒置、完成），和搬到別頁的 3 列
    ///   （機器頁最上面的在箱子上顯示機器圖示、顯示渦輪增壓器就緒圖示，動物頁的在箱子上顯示動物圖示）。
    ///   顯示心智重編程器、顯示模組編程器也管資訊框的行，不在這組。
    /// - 名稱頁：「總是顯示名稱」關著時，「名稱位置（資訊框未顯示時）」。
    /// - 液體頁：「顯示液體量」是「不顯示」（以前是關）、而且「顯示純度」是「不顯示」時，「顯示機器裡的液體」（「顯示「沒濾材」」不受影響）；
    ///   1.14.0：「顯示液體量」是「不顯示」時，「液體量單位」。電池頁的「電量單位」不變灰（機器頁的「顯示電量」也用它，跨兩頁）。
    /// - 機器頁（1.8.0）：「狀態圖示」選「不顯示」或「顯示完成圖示」關著時，「水分收集器裝滿才打勾」（它只管 ✓ 什麼時候畫，
    ///   ✓ 畫不出來時沒有作用）。控制的兩列在別頁（狀態圖示頁），和決定 366 搬到別頁的那 3 列一樣跨頁讀值。
    /// - 動物頁（1.8.0）：「顯示飼料」不是「全部」時，「飼料那行顯示」（不顯示、只有警告都不寫飼料那行）。控制的列就在它上面。
    /// - 物品頁（1.13.0）：「顯示模組加成」不是「數值＋效果」時，「顯示哪些模組效果」（不寫效果時沒有作用）。控制的列就在它上面。
    ///   「顯示1×1物品的資訊」不變灰。
    /// 不做的（使用者定）：三個名稱開關都關時名稱頁上面幾列、四個圖示開關都關時位置與底色（都是「反向」或要好幾個一起關）；
    /// 老鼠頁生病、朊病毒病的「只寫字」跟著動物頁「顯示動物的狀態」（只有一部分沒作用、又跨頁）。
    /// 只管視窗的樣子：Runner、Rules 讀值照舊（變灰的列的值本來就沒有作用）。不碰 Unity，離線測試。
    /// </summary>
    static class SettingDeps
    {
        /// <summary>
        /// 「狀態圖示」選「不顯示」時變灰的 9 列：狀態圖示頁的 6 列照視窗裡由上往下的順序，後面是搬到別頁的 3 列
        /// （機器頁最上面兩列、動物頁第一列）。跨頁也照樣變灰：視窗換頁建列時每一列都問 IsEnabled，讀的是設定的值、不是那一頁的控制項。
        /// 宣告成陣列：IsEnabled 每次刷新每一列都走它，走介面（IReadOnlyList）的 foreach 在 Mono 會每次配置一個列舉器（審查提的）。
        /// </summary>
        internal static readonly SettingDef[] IconDependents =
        {
            SettingDefs.StatusIconPosition, SettingDefs.StatusIconBackground, SettingDefs.StatusIconOpacity, SettingDefs.ShowWarningIcon,
            SettingDefs.ShowIdleIcon, SettingDefs.ShowDoneIcon,
            SettingDefs.ContainerIcons, SettingDefs.ShowTurboReadyIcon, SettingDefs.AnimalContainerIcons,
        };

        /// <summary>d 這一列現在能不能用（get＝讀目前的值）；沒有依賴的一律能用。</summary>
        internal static bool IsEnabled(SettingDef d, Func<SettingDef, int> get)
        {
            if (d == null || get == null) return true;
            if (ReferenceEquals(d, SettingDefs.RatGeneValue) || ReferenceEquals(d, SettingDefs.RatGenesShown))
                return get(SettingDefs.ShowRatGenes) == (int)RatGenesMode.GenesOrNeutered;
            if (ReferenceEquals(d, SettingDefs.IdleNamePosition))
                return get(SettingDefs.AlwaysShowNames) != 0;
            // 液體量單位：沒有液量那行時沒有作用。「顯示機器裡的液體」不看它（單位不決定有沒有東西可畫）
            if (ReferenceEquals(d, SettingDefs.LiquidVolumeUnit))
                return get(SettingDefs.ShowWaterVolume) != (int)WaterVolumeMode.Off;
            // 機器裡的液體的行跟著液量、純度、液體名稱三個設定，三個都不顯示時沒有東西可畫
            if (ReferenceEquals(d, SettingDefs.ShowMachineWater))
                return get(SettingDefs.ShowWaterVolume) != 0 || get(SettingDefs.ShowWaterPurity) != (int)PurityFormat.Off
                    || get(SettingDefs.ShowLiquidName) != (int)LiquidNameMode.Off;
            if (ReferenceEquals(d, SettingDefs.MoistureFarmFullOnly))
                return get(SettingDefs.StatusIcons) != (int)StatusIconMode.Off && get(SettingDefs.ShowDoneIcon) != 0;
            if (ReferenceEquals(d, SettingDefs.FeedLineShows))
                return get(SettingDefs.ShowFeed) == (int)FeedMode.All;
            if (ReferenceEquals(d, SettingDefs.ModuleEffectsShown))
                return get(SettingDefs.ShowModuleBonus) == (int)ModuleBonusMode.ValuesAndEffects;
            // 1.14.0：模組的字在「顯示模組加成」不顯示時沒有作用；水的等級在「顯示液體名稱」不顯示時沒有作用
            if (ReferenceEquals(d, SettingDefs.ModuleText))
                return get(SettingDefs.ShowModuleBonus) != (int)ModuleBonusMode.Off;
            if (ReferenceEquals(d, SettingDefs.ShowWaterGrade))
                return get(SettingDefs.ShowLiquidName) != (int)LiquidNameMode.Off;
            foreach (var dep in IconDependents)
                if (ReferenceEquals(d, dep)) return get(SettingDefs.StatusIcons) != (int)StatusIconMode.Off;
            return true;
        }
    }

    /// <summary>
    /// 店內設定視窗的欄寬（取代「數字接在後面」）與捲軸留的空間。不碰 Unity，離線測試；
    /// 量字、量捲軸的部分在 SettingsUI.Layout。
    /// </summary>
    static class SettingsLayout
    {
        /// <summary>滑桿最短多少（選的長度）：控制項那一欄扣掉間距與數字放不下時，把那一欄撐寬。</summary>
        internal const float MinSliderWidth = 104f;
        /// <summary>捲軸和列的右緣之間的間距（兩個列間距，使用者看 8、16、24 三種示意圖選的 16）。</summary>
        internal const float ScrollbarGap = 16f;
        /// <summary>量不到捲軸時當作它佔多寬（2026-11-29 實機截圖量的：捲軸約 20 寬、右緣離內容右緣約 6.5）。</summary>
        internal const float FallbackScrollbarWidth = 27f;
        /// <summary>量到的捲軸寬超過這個就當作量錯（用退路）：捲軸約 20 寬，80 已經是四倍。</summary>
        internal const float MaxScrollbarWidth = 80f;
        /// <summary>
        /// 量不到列的左內縮時的退路：遊戲機器樣式的捲動區 prefab（metaScrollViewPrefab，2026-11-29 用 UnityPy 讀的）裡，viewport 貼著根物件的左緣，
        /// content 是 viewport 寬－12、往右移 4（pivot 置中），所以 content 的左緣在根物件左緣往右 10；content 的排版內距 SetupScroll 歸 0。
        /// </summary>
        internal const float FallbackRowInset = 10f;
        /// <summary>量到的左內縮超過這個就當作量錯（用退路）。</summary>
        internal const float MaxRowInset = 40f;

        /// <summary>
        /// 控制項那一欄與滑桿的寬：滑桿＋間距＋數字合起來＝控制項那一欄，數字一欄照舊 valueW（最寬的「100%」）、靠右，
        /// 數字的右緣和下拉、開關、勾選列的右緣同一條線。滑桿＝那一欄－間距－數字，短於 MinSliderWidth 時把那一欄撐寬到放得下。
        /// 沒有滑桿列時 controlW 照舊、滑桿寬 0。
        /// </summary>
        internal static (float controlW, float sliderW) SliderColumn(float controlW, float valueW, float spacing, bool hasSlider)
        {
            if (!hasSlider) return (controlW, 0f);
            float need = MinSliderWidth + spacing + valueW;
            if (controlW < need) controlW = need;
            return (controlW, controlW - spacing - valueW);
        }

        /// <summary>列的寬：名稱＋間距＋控制項那一欄＋捲軸留的空間（滑桿列不再多出數字那一截）。</summary>
        internal static float RowsWidth(float labelW, float controlW, float spacing, float scrollbarRoom) => labelW + spacing + controlW + scrollbarRoom;

        /// <summary>
        /// 列的右邊多留的寬：捲軸實際佔的寬（捲動區根物件的右緣到捲軸左緣）＋ ScrollbarGap ＋ 列的左內縮
        /// （根物件的左緣到 content 的左緣：列從 content 的左緣排起，比根物件往右縮，2026-11-29 重測量到只隔約 6.5 就是少算了這一段），
        /// 兩個都是 SettingsUI 量的。這樣列的右緣到捲軸左緣剛好 ScrollbarGap。
        /// 捲軸量不到（負的、0、NaN）或不合理（超過 MaxScrollbarWidth）時用 FallbackScrollbarWidth；左內縮量不到（負的、NaN）或超過 MaxRowInset 時用
        /// FallbackRowInset（0 是合理的值）。scrollbarUsed、insetUsed＝有沒有用量到的值（給除錯 log）。
        /// </summary>
        internal static float ScrollbarRoom(float measuredScrollbar, float measuredInset, out bool scrollbarUsed, out bool insetUsed)
        {
            scrollbarUsed = measuredScrollbar > 0f && measuredScrollbar <= MaxScrollbarWidth;
            insetUsed = measuredInset >= 0f && measuredInset <= MaxRowInset;
            return (scrollbarUsed ? measuredScrollbar : FallbackScrollbarWidth) + ScrollbarGap + (insetUsed ? measuredInset : FallbackRowInset);
        }
    }

    /// <summary>
    /// 「恢復預設」的兩段確認：按一下變「確定？」，Window 秒內再按一次才恢復；沒按就變回原狀。時間用遊戲的 unscaledTime（暫停也照算）。
    /// 不碰 Unity，離線測試。
    /// </summary>
    sealed class ConfirmArm
    {
        /// <summary>按一下之後等第二下的秒數（主線說約 3 秒）。</summary>
        internal const float Window = 3f;

        bool _armed;
        float _until;

        internal bool Armed => _armed;

        /// <summary>按了一下：還沒等第二下 → 變「確定？」、回傳 false；在等第二下而且沒過時 → 回傳 true（要恢復），回到原狀。</summary>
        internal bool Press(float now)
        {
            if (_armed && now < _until)
            {
                _armed = false;
                return true;
            }
            _armed = true;
            _until = now + Window;
            return false;
        }

        /// <summary>每幀：等第二下的時間過了就變回原狀，回傳 true（那一幀要把字換回來）。</summary>
        internal bool Expire(float now)
        {
            if (!_armed || now < _until) return false;
            _armed = false;
            return true;
        }

        /// <summary>換分頁、關視窗時直接變回原狀。</summary>
        internal void Cancel() => _armed = false;
    }

    /// <summary>settings.json 讀到的情況（Settings.Load）。</summary>
    enum SettingsFileState
    {
        /// <summary>沒有這個檔（新裝，或從沒存過按鍵）：正常的第一次。</summary>
        Missing,
        /// <summary>讀到了、JSON 看得懂。</summary>
        Ok,
        /// <summary>讀到了、JSON 壞掉（或是空的）：當作沒有檔，從舊的設定重搬並寫回（壞掉的內容就沒了）。</summary>
        Corrupt,
        /// <summary>讀檔本身丟例外（檔案被同步軟體、防毒鎖住這類）：檔裡可能好好的，只是這次讀不到。</summary>
        Unreadable,
    }

    /// <summary>settings.json 讀完以後要怎麼做。不碰 Unity，離線測試。</summary>
    static class SettingsFile
    {
        /// <summary>
        /// 要不要從 1.3.0 以前的 ModConfig 搬：沒有檔、JSON 壞掉、檔裡還沒有 "settings"（只有按鍵的舊檔）時搬。
        /// 讀不到檔（Unreadable）不搬：檔裡可能早就有 "settings"，搬了會用舊設定蓋掉玩家在 1.4.0 改過的。
        /// </summary>
        internal static bool ShouldMigrate(SettingsFileState state, bool hasSettings) =>
            state == SettingsFileState.Missing || state == SettingsFileState.Corrupt || (state == SettingsFileState.Ok && !hasSettings);

        /// <summary>
        /// 這次遊戲能不能寫檔：讀不到檔時不寫。記憶體裡是預設值，整份寫回會蓋掉檔裡玩家的按鍵與設定，
        /// 之後也不會再從舊的 ModConfig 搬；這次遊戲改的只留在記憶體，下次開遊戲再讀。
        /// </summary>
        internal static bool CanSave(SettingsFileState state) => state != SettingsFileState.Unreadable;
    }

    /// <summary>第一次進店的提示要不要畫。不碰 Unity，離線測試。</summary>
    static class HintRule
    {
        /// <summary>
        /// 在店裡、沒按過「知道了」、設定鈕不是「不顯示」、「顯示物品資訊」有綁鍵、不在過場、暫停選單與遊戲選項都沒開時畫。
        /// 鍵沒綁（None）時設定鈕本來就出不來，提示叫玩家按鍵也按不出來，所以不畫、也不算看過：之後綁了鍵，下次進店照樣出現。
        /// 暫停選單、遊戲選項開著時藏起來：提示在框架的 overlay 層（sortingOrder 900），會蓋在它們上面、擋到按鈕。
        /// </summary>
        internal static bool Shows(bool inStore, bool hintSeen, ButtonCorner corner, bool keyBound, bool cinematic, bool gameMenuOpen) =>
            inStore && !hintSeen && corner != ButtonCorner.Hidden && keyBound && !cinematic && !gameMenuOpen;
    }

    /// <summary>設定視窗的位置：照視窗群組的群組清單（Rules.ClampTopLeft、SnapToPixel）。不碰 Unity，離線測試。</summary>
    static class WindowPlace
    {
        /// <summary>視窗離畫面邊緣至少這麼多（UI 單位），和視窗群組的群組清單一樣。</summary>
        internal const float EdgeMargin = 8f;

        /// <summary>
        /// 左上角往內推，讓整個視窗在範圍裡、離邊緣 EdgeMargin。右邊、下面超出先往回推；視窗比畫面還大時以左上角為準（標題列與 × 一定看得到）。
        /// 座標是父物件的本地座標（y 往上）。
        /// </summary>
        internal static (float left, float top) ClampTopLeft(float left, float top, float width, float height, float minX, float minY, float maxX, float maxY)
        {
            float m = EdgeMargin;
            if (left + width > maxX - m) left = maxX - m - width;
            if (left < minX + m) left = minX + m;
            if (top - height < minY + m) top = minY + m + height;
            if (top > maxY - m) top = maxY - m;
            return (left, top);
        }

        /// <summary>第一次打開在畫面中間：範圍正中的左上角。</summary>
        internal static (float left, float top) Center(float width, float height, float minX, float minY, float maxX, float maxY) =>
            ((minX + maxX - width) / 2f, (minY + maxY + height) / 2f);

        /// <summary>子清單和設定視窗之間的距離（主線定的 8）。</summary>
        internal const float ListGap = 8f;

        /// <summary>
        /// 子清單的左上角（算法是主線定的）：上緣和設定視窗對齊，接在右邊、間距 ListGap；右邊放不下（超出範圍、留 EdgeMargin）就接左邊；
        /// 兩邊都放不下時用空間大的那邊（一樣大用右邊），再夾在範圍裡（可以蓋到設定視窗）。下緣超出範圍就往上推（上緣不超過範圍的上緣）。
        /// 剛好放得下（等於）算放得下。座標是設定視窗所在圖層的本地座標（y 往上）；windowLeft、windowTop 是設定視窗的左上角。
        /// right＝接在右邊（兩邊都放不下、用右邊那邊的也算）。
        /// </summary>
        internal static (float left, float top, bool right) SubList(float windowLeft, float windowTop, float windowWidth, float listWidth, float listHeight,
            float minX, float minY, float maxX, float maxY)
        {
            float m = EdgeMargin;
            float rightLeft = windowLeft + windowWidth + ListGap;
            float leftLeft = windowLeft - ListGap - listWidth;
            float left;
            bool right;
            if (rightLeft + listWidth <= maxX - m) { left = rightLeft; right = true; }
            else if (leftLeft >= minX + m) { left = leftLeft; right = false; }
            else
            {
                // 兩邊都放不下：比兩邊能用的寬，用大的那邊，再夾在範圍裡（太寬時以左緣為準）
                float roomRight = maxX - m - rightLeft, roomLeft = windowLeft - ListGap - (minX + m);
                right = roomRight >= roomLeft;
                left = right ? rightLeft : leftLeft;
                if (left + listWidth > maxX - m) left = maxX - m - listWidth;
                if (left < minX + m) left = minX + m;
            }
            float top = windowTop;
            if (top - listHeight < minY + m) top = minY + m + listHeight;
            if (top > maxY - m) top = maxY - m;
            return (left, top, right);
        }

        /// <summary>對齊螢幕像素（照遊戲 UIDragHandler.SnapToPixelGrid）；scaleFactor 不合理時不動。</summary>
        internal static float SnapToPixel(float v, float scaleFactor) =>
            scaleFactor > 0f ? (float)Math.Round(v * scaleFactor) / scaleFactor : v;
    }
}
