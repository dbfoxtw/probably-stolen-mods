using System;

namespace ProbablyStolenPrinterChipHelper
{
    /// <summary>
    /// 設定：遊戲官方的 ModConfig（存檔資料夾的 ModConfigs\dbfoxtw.printer-chip-helper.json，主選單模組畫面的齒輪）。
    /// 八個開關（預設全開）加一個三選一，共九項：晶片提示框、3D印表機提示框（和晶片那個各自獨立）、新的編程選單三個總開關；
    /// 第 4 項是 1.1.0 加的三選一「晶片提示框顯示是否已有配方」（預設含可編程；RecipeCheck.cs），和晶片提示框的總開關各自獨立；
    /// 接著五個段落開關（1.2.0 的已有數量（ProductStock.cs）、類型、價格、說明、槍匠參數；兩種提示框與選單的滑鼠提示共用）。
    /// 每次用到時才讀 Value，玩家按套用就生效，不用重開遊戲（不標 requiresRestart）。
    /// 標籤與說明在 mod 的 Localization\*.csv，經過 Loc.Get（遊戲在 Init 之後才讀這些檔，所以傳函式，打開設定視窗時才查）。
    /// </summary>
    static class Settings
    {
        /// <summary>
        /// 設定視窗裡的段落標題。遊戲直接顯示這個字串（不經過翻譯），段落又只能在 Init 時定（那時 mod 的 Localization 還沒載入），
        /// 所以用 mod 的英文名稱（照提示框延遲）。
        /// </summary>
        const string Section = "Printer Chip Helper";

        // 段落開關的位元：提示框內容的快取鍵含這個值，開關變了自然換一份。
        // ShowStock（1.2.0）關掉時 ChipTooltip.BuildSpec 不數店裡的產物，也不為它收集店裡的物品
        internal const int ShowType = 1, ShowPrice = 2, ShowDescription = 4, ShowGunStats = 8, ShowStock = 16;

        static ConfigEntry<bool> _tooltip, _printer, _menu, _stock, _type, _price, _desc, _stats;
        static ConfigEntry<string> _recipe;

        /// <summary>總開關「顯示提示框」。還沒讀設定時（Init 之前）用預設。</summary>
        internal static bool Tooltip => _tooltip == null || _tooltip.Value;

        /// <summary>總開關「3D印表機提示框顯示產物資訊」：關掉時 3D 印表機的提示框照原版；和晶片提示框的開關各自獨立。</summary>
        internal static bool PrinterTooltip => _printer == null || _printer.Value;

        /// <summary>總開關「用新的編程選單」。關掉時可編程晶片的視窗完全照原版。</summary>
        internal static bool NewMenu => _menu == null || _menu.Value;

        /// <summary>
        /// 三選一「晶片提示框顯示是否已有配方」（1.1.0）：不認得的值當成預設的含可編程（ChipRules.ParseRecipeMode）；
        /// 還沒讀設定（Init 之前）時也是。客人賣的晶片的提示框每幀讀，玩家按套用就生效。
        /// </summary>
        internal static RecipeMode Recipe => ChipRules.ParseRecipeMode(_recipe != null ? _recipe.Value : ChipRules.RecipeCheckDefault);

        /// <summary>五個段落開關合成的位元（ShowType…ShowStock）。</summary>
        internal static int Sections =>
            (_stock == null || _stock.Value ? ShowStock : 0)
            | (_type == null || _type.Value ? ShowType : 0)
            | (_price == null || _price.Value ? ShowPrice : 0)
            | (_desc == null || _desc.Value ? ShowDescription : 0)
            | (_stats == null || _stats.Value ? ShowGunStats : 0);

        internal static void Init()
        {
            var cfg = ModConfig.For(PrinterChipHelperMod.ModId);
            // 設定視窗照定義的順序排：三個總開關在上（印表機的排在晶片提示框後面），接著「已有這個配方」的三選一，
            // 再來 1.2.0 的「已有數量」（三選一後面、類型前面），四個段落在下
            _tooltip = cfg.Define("ShowTooltip", true, Section, () => Loc.Get("cfg_tooltip"), tooltip: () => Loc.Get("cfg_tooltip_tip"));
            _printer = cfg.Define("PrinterTooltip", true, Section, () => Loc.Get("cfg_printer"), tooltip: () => Loc.Get("cfg_printer_tip"));
            _menu = cfg.Define("NewMenu", true, Section, () => Loc.Get("cfg_menu"), tooltip: () => Loc.Get("cfg_menu_tip"));
            // 1.1.0：下拉的選項是固定的英文（ChipRules.RecipeCheckChoices，原樣存進設定檔），說明欄一個選項一行寫各語言的意思
            _recipe = cfg.Define(ChipRules.RecipeCheckEntryName, ChipRules.RecipeCheckDefault, Section, () => Loc.Get("cfg_have"),
                ChipRules.RecipeCheckChoices, () => Loc.Get("cfg_have_tip"));
            _stock = cfg.Define("ShowStock", true, Section, () => Loc.Get("cfg_stock"), tooltip: () => Loc.Get("cfg_stock_tip"));
            _type = cfg.Define("ShowType", true, Section, () => Loc.Get("cfg_type"), tooltip: () => Loc.Get("cfg_type_tip"));
            _price = cfg.Define("ShowPrice", true, Section, () => Loc.Get("cfg_price"), tooltip: () => Loc.Get("cfg_price_tip"));
            _desc = cfg.Define("ShowDescription", true, Section, () => Loc.Get("cfg_desc"), tooltip: () => Loc.Get("cfg_desc_tip"));
            _stats = cfg.Define("ShowGunStats", true, Section, () => Loc.Get("cfg_stats"), tooltip: () => Loc.Get("cfg_stats_tip"));
        }

        /// <summary>log 用的一行摘要。</summary>
        internal static string Describe()
        {
            try
            {
                int s = Sections;
                return $"晶片提示框 {OnOff(Tooltip)}、印表機提示框 {OnOff(PrinterTooltip)}、新的編程選單 {OnOff(NewMenu)}、"
                       + $"已有這個配方 {(_recipe != null ? _recipe.Value : ChipRules.RecipeCheckDefault)}（{Recipe}）、已有數量 {OnOff((s & ShowStock) != 0)}、類型 {OnOff((s & ShowType) != 0)}、價格 {OnOff((s & ShowPrice) != 0)}、"
                       + $"說明 {OnOff((s & ShowDescription) != 0)}、槍匠參數 {OnOff((s & ShowGunStats) != 0)}";
            }
            catch (Exception e) { return "讀不到：" + e.Message; }
        }

        static string OnOff(bool v) => v ? "開" : "關";
    }
}
