namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 「顯示1×1物品的資訊」的八類（1.13.0，設定 OneCellInfo 的位元：第 i 項是 1 &lt;&lt; i）。宣告順序就是子清單由上往下的順序
    /// （彈藥、槍械模組、3D印表機晶片、藥品、液體容器、食物、魚卵、其他），也是設定存的名稱（逗號接），不要改。
    /// 判斷的先後和這個順序不同（OneCellRules.Classify），是故意的。名稱是 Claude 定的。
    /// </summary>
    enum OneCellKind { Ammunition, GunMods, PrinterChips, Drugs, LiquidContainers, Food, Roe, Other }

    /// <summary>
    /// 一個 1×1 的物品分類要的事實（ItemReader.OneCellKindOf 從遊戲讀；離線測試直接建）。值型別、全部是 bool，不配置。
    /// 只在玩家取消勾了某一類、而且物品只佔一格時才讀（設定是預設的全勾時一個都不讀）。
    /// </summary>
    struct OneCellFacts
    {
        /// <summary>子彈、彈藥復裝機的彈頭、彈殼（FirearmReader.IsAmmo、IsProjectile、IsCasing）。</summary>
        public bool Ammo;
        /// <summary>槍械模組（FirearmReader.IsGunMod：裝在槍上、改裝視窗裡的也算）。</summary>
        public bool GunMod;
        /// <summary>3D 印表機晶片（FirearmReader.IsChip）。</summary>
        public bool Chip;
        /// <summary>養殖的魚卵（FishReader.SpeciesOf 認得的；1×1 的只有魚卵，魚苗是 2×2）。</summary>
        public bool Roe;
        /// <summary>液體容器、不是酒瓶（和 ItemReader.ReadWater 同一個條件）。</summary>
        public bool Liquid;
        /// <summary>有 CHEMICAL_PRODUCT_PURITY_TAG，或遊戲的物品種類是 MEDICAL。</summary>
        public bool Drug;
        /// <summary>種類是 FOOD，或有熱量（小顆的夢帽菇除外；OneCellRules.IsFood）。</summary>
        public bool Food;
    }

    /// <summary>
    /// 「顯示1×1物品的資訊」：只佔一格的物品，沒勾的那一類整個資訊框都不畫（違禁品等級、贓物熱度、使用次數也不寫），
    /// 玩家取的名稱照名稱的三個開關、狀態圖示照舊。不碰 Unity，離線測試。
    /// </summary>
    static class OneCellRules
    {
        /// <summary>八類全勾的位元遮罩（預設）：和這個一樣時 ItemReader 只比一次就跳過，不看格數、不分類。</summary>
        internal const int AllShown = (1 << 8) - 1;

        /// <summary>
        /// 只佔一格（格數固定 1×1）：遊戲 modifiedShape 的 globalWidth、globalHeight 都是 1（已經照旋轉、翻轉換過，橫放直放一樣）。
        /// 0 以下、不是 1 的都不算。形狀是 null 的物品由呼叫的人當作不是。
        /// </summary>
        internal static bool IsOneCell(int width, int height) => width == 1 && height == 1;

        /// <summary>
        /// 分類：照下面的先後，第一個符合的就是（先後是主線定的）：彈藥、槍械模組、3D印表機晶片、魚卵、液體容器、藥品、食物，都不是的是其他。
        /// 魚卵一定要排在藥品、食物前面：沒受精的吳郭魚卵遊戲給了 MEDICAL 與 FOOD 的種類（AquacultureItems.InitMedicalRoe，受精後
        /// AquacultureHelper.ApplyFertilizedState 才拿掉），排在後面會被當成藥品。鱘魚卵（roe_sturgeon）是食物、不是養殖的魚卵，FishReader 不認得，算食物。
        /// </summary>
        internal static OneCellKind Classify(OneCellFacts f)
        {
            if (f.Ammo) return OneCellKind.Ammunition;
            if (f.GunMod) return OneCellKind.GunMods;
            if (f.Chip) return OneCellKind.PrinterChips;
            if (f.Roe) return OneCellKind.Roe;
            if (f.Liquid) return OneCellKind.LiquidContainers;
            if (f.Drug) return OneCellKind.Drugs;
            if (f.Food) return OneCellKind.Food;
            return OneCellKind.Other;
        }

        /// <summary>夢帽菇的 identifier（遊戲 HydroponicDirectory 的 Add；小、中、大顆都是它）。</summary>
        internal const string DreamCapId = "dream_cap";

        /// <summary>
        /// 算不算食物：遊戲的物品種類是 FOOD，或有熱量（CALORIE_VALUE_TAG）。小顆的夢帽菇例外：它是違禁品，種類不是 FOOD、卻有熱量，
        /// 和夢帽菇孢子一起放「其他」，取消勾食物時違禁品等級才不會跟著不見。
        /// 種類要先看：夢帽菇中和水培模組種出來的食用帽菇（PreBuiltItemHelper.CreateSmallDreamCap(isComestible: true)）identifier 也是 dream_cap，
        /// 遊戲加了 FOOD 的種類、拿掉違禁品，照舊算食物。
        /// </summary>
        internal static bool IsFood(string identifier, bool foodType, bool hasCalories) => foodType || (hasCalories && identifier != DreamCapId);

        /// <summary>這一類勾著嗎（shown＝「顯示1×1物品的資訊」的位元遮罩；勾了＝顯示）。</summary>
        internal static bool Shows(int shown, OneCellKind kind) => (shown & (1 << (int)kind)) != 0;
    }
}
