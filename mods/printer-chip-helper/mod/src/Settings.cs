using System;

namespace ProbablyStolenPrinterChipHelper
{
    /// <summary>
    /// 設定：遊戲官方的 ModConfig（存檔資料夾的 ModConfigs\dbfoxtw.printer-chip-helper.json，主選單模組畫面的齒輪）。
    /// 七個開關，預設全開：晶片提示框、3D印表機提示框（和晶片那個各自獨立）、新的編程選單三個總開關，
    /// 與四個段落（類型、價格、說明、槍匠參數；兩種提示框與選單的滑鼠提示共用）。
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

        // 段落開關的位元：提示框內容的快取鍵含這個值，開關變了自然換一份
        internal const int ShowType = 1, ShowPrice = 2, ShowDescription = 4, ShowGunStats = 8;

        static ConfigEntry<bool> _tooltip, _printer, _menu, _type, _price, _desc, _stats;

        /// <summary>總開關「顯示提示框」。還沒讀設定時（Init 之前）用預設。</summary>
        internal static bool Tooltip => _tooltip == null || _tooltip.Value;

        /// <summary>總開關「3D印表機提示框顯示產物資訊」：關掉時 3D 印表機的提示框照原版；和晶片提示框的開關各自獨立。</summary>
        internal static bool PrinterTooltip => _printer == null || _printer.Value;

        /// <summary>總開關「用新的編程選單」。關掉時可編程晶片的視窗完全照原版。</summary>
        internal static bool NewMenu => _menu == null || _menu.Value;

        /// <summary>四個段落開關合成的位元（ShowType…ShowGunStats）。</summary>
        internal static int Sections =>
            (_type == null || _type.Value ? ShowType : 0)
            | (_price == null || _price.Value ? ShowPrice : 0)
            | (_desc == null || _desc.Value ? ShowDescription : 0)
            | (_stats == null || _stats.Value ? ShowGunStats : 0);

        internal static void Init()
        {
            var cfg = ModConfig.For(PrinterChipHelperMod.ModId);
            // 設定視窗照定義的順序排：三個總開關在上（印表機的排在晶片提示框後面），四個段落在下
            _tooltip = cfg.Define("ShowTooltip", true, Section, () => Loc.Get("cfg_tooltip"), tooltip: () => Loc.Get("cfg_tooltip_tip"));
            _printer = cfg.Define("PrinterTooltip", true, Section, () => Loc.Get("cfg_printer"), tooltip: () => Loc.Get("cfg_printer_tip"));
            _menu = cfg.Define("NewMenu", true, Section, () => Loc.Get("cfg_menu"), tooltip: () => Loc.Get("cfg_menu_tip"));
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
                return $"晶片提示框 {OnOff(Tooltip)}、印表機提示框 {OnOff(PrinterTooltip)}、新的編程選單 {OnOff(NewMenu)}、類型 {OnOff((s & ShowType) != 0)}、價格 {OnOff((s & ShowPrice) != 0)}、"
                       + $"說明 {OnOff((s & ShowDescription) != 0)}、槍匠參數 {OnOff((s & ShowGunStats) != 0)}";
            }
            catch (Exception e) { return "讀不到：" + e.Message; }
        }

        static string OnOff(bool v) => v ? "開" : "關";
    }
}
