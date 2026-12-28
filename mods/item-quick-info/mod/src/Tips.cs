using System;
using System.Globalization;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 設定說明裡有例子的那幾條（決定 598 起 37 條；決定 575 加機器頁的模組編程器 ModuleProgrammer；1.5.0 加模組加成 ModuleBonus、顯示「沒濾材」NoFilter；1.6.0 加 DNA 資料碟 DnaTrait、螢光莓 BerryQuality、酒 WineValue，
    /// 第 ② 段加動物的年齡和體重 AnimalAge、狀態 AnimalStatus、健康值 AnimalHealth，警告圖示多一個魚和老鼠的例子；
    /// 第 ③ 段加老鼠頁的生病 RatDisease、朊病毒病 RatPrion、基因 RatGenes；第 ④ 段加動物頁的顯示飼料 ShowFeed；
    /// 1.8.0 第 ② 段加物品頁的熱量 Calories、卡帶的曲名 CassetteTracks、已有 CassetteHaveOne、心智重編程器 MindReprogrammer；決定 504 加飼料那行顯示 FeedLineShows；
    /// 決定 598 加魚的體重和肉量 FishWeightAndMeat、老鼠的體重 RatWeight，年齡 AnimalAge 只剩年齡；
    /// 決定 637 加掃描器頁的要求有水質掃描器 RequireAquaScan、要求有基因掃描器 RequireGeneScanner（39 條），決定 633 液量 WaterVolume 多一個空容器的例子；
    /// 1.11.0 第二段加槍械頁的 7 條（晶片名稱 PrinterChipNames、「已有」PrinterChipHaveOne、彈藥 AmmoCodes、狀態 FirearmCondition、消音器 FirearmSuppressor、
    /// 大小 FirearmSize、槍械模組的加減 GunModEffects；槍械數值的說明沒有例子，46 條）；1.12.0 加液體頁的液體名稱 LiquidName（47 條，例子跟著目前的「顯示純度」位數）、
    /// 第二段加物品頁的違禁品等級 ContrabandLevel、密碼解序器晶片種類 DesequencerChipType（49 條）；1.13.0 加槍械頁的口徑 FirearmCaliber（50 條）；
    /// 1.14.0 加液體頁的液體量單位 LiquidVolumeUnit、電池頁的電量單位 BatteryChargeUnit（52 條），第 4 段加水的等級 WaterGrade、模組的字 ModuleText（54 條）；決定 814 加物品頁的釀酒前的狀態 WinePrep（55 條）；決定 820、824 酒 WineValue 多兩個例子（等級、假酒）、改成三選一的說明；
    /// 打開設定視窗時 Settings 才叫，不是每輪重算）。說明最後的「Short：Out 7」「Long：Output 7」
    /// 這種例子在 csv 裡寫成 {0}、{1}，這裡用目前語言的資訊框字串（Strings）填：前綴、原因、純度的字只寫在資訊框那幾組 key，
    /// 說明和資訊框上畫的字就不會對不上，翻譯的人也不用在說明裡再抄一次前綴。
    /// 例子的行用和資訊框同一個組法（Line.Prefixed：前綴、空一格、數值；沒有前綴的電那行用 Rules.Kj、Rules.CostText），數值用 Rules 的格式（各語言一樣）。
    /// s 是目前語言長前綴的那份（Strings.For 的預設），短的是 s.Short。不碰 Unity，離線測試也編這個檔。
    /// </summary>
    static class Tips
    {
        /// <summary>
        /// 例子的數值：7、45%、3、320（剩幾天用 3 天），1.4.0 加濾材 400；液量 250ml（裝在 250ml 的瓶子裡，容量 ≥ 1 ml 寫整數）；
        /// 純度的三種位數 98%、98.5%、98.52%（同一瓶 9852 照三種寫）。
        /// </summary>
        static readonly string Volume = Rules.VolumeText(250000, 250000),
            PurityWhole = Rules.PurityText(ExamplePurity, PurityFormat.Whole),
            PurityOne = Rules.PurityText(ExamplePurity, PurityFormat.OneDecimal),
            PurityTwo = Rules.PurityText(ExamplePurity, PurityFormat.TwoDecimals);
        /// <summary>
        /// 「顯示電量」的三個例子：電池 41kJ、每晚耗電的機器今晚的電費 -6₡（耗電 4kJ × 遊戲沒升級的費率 1.5，
        /// CurrentConverterHelper.DEFAULT_RATE）、白天按次用電的瓶子印表機三種都解鎖時用一次的價錢 -6/8/14₡（4、5、9 kJ 照同一個費率、
        /// 遊戲的 ToCredits 各自進位）。和資訊框同一個組法（Rules.Kj、Rules.CostText），字一定一樣。
        /// 錢的兩個在 MachinePower 裡現組、不存成 static readonly：CostText 接 Rules.CreditIcon，而 Init 是先 Settings.Init（設定的定義
        /// 帶著 Tips 的委派）才設 CreditIcon，存成靜態欄位的話 Tips 若先初始化，可能拿到預設的圖示（審查提醒；打開設定視窗才叫，不在每輪重算裡）。
        /// </summary>
        static readonly string PowerBattery = Rules.Kj(41);
        static string PowerNightly => Rules.CostText(Rules.Credits(4, 1.5f));
        static string PowerPerUse => Rules.CostText(Rules.CreditList(new[] { 6, 8, 14 }));
        const string OutputCount = "7", HeatValue = "45%", UsesLeft = "3", DurabilityValue = "320";
        /// <summary>濾材那行的例子。</summary>
        const string FilterValue = "400";
        const int ExampleDays = 3;
        /// <summary>金屬錠純度的例子用的等級：高純度（Rules.IngotPurityConstants 的第 3 個）。</summary>
        const int ExampleIngot = 2;
        /// <summary>藥品純度的例子（沒裝模組的化學製劑成型機做得出來的最高純度）。</summary>
        const double ExampleDrug = 88.0;
        /// <summary>模組加成的例子（性能模組的基礎值）。</summary>
        const int ExampleModule = 16;

        /// <summary>資訊框上那一行的樣子（前綴＋空格＋數值）。</summary>
        static string Ex(string prefix, string value) => Line.Prefixed(prefix, prefix, value).Text;

        /// <summary>
        /// 液量：{0} 是資訊框那行實際畫的字（「250ml」，數字和 ml 中間夾零寬空格，沒有前綴），
        /// {1} 是空的容器選「一直顯示」時畫的字（「0ml」，同一個組法：同一個 250ml 的瓶子空了）。
        /// </summary>
        internal static string WaterVolume(Strings s) => Loc.Get("cfg_water_volume_tip", Volume, EmptyVolume);

        /// <summary>空的容器的液量：裝在 250ml 的瓶子裡、空了，Rules.VolumeText 寫「0ml」。</summary>
        static readonly string EmptyVolume = Rules.VolumeText(0, 250000);

        /// <summary>液體量單位的例子：6000ml 的容器裝了 3850ml（容量照 1 ml 以上的容器寫整數，哪一個都一樣）。</summary>
        const int ExampleLiterUl = 3850000, ExampleLiterCapacityUl = 6000000;

        /// <summary>
        /// 液體量單位（1.14.0）：{0}、{1} 是同一瓶選 ml、L 時資訊框液量那行畫的字（「3850ml」，數字和 ml 中間夾零寬空格；「3.8L」），
        /// 和資訊框同一個組法（Rules.VolumeText）。
        /// </summary>
        internal static string LiquidVolumeUnit(Strings s) => Loc.Get("cfg_liquid_volume_unit_tip",
            Rules.VolumeText(ExampleLiterUl, ExampleLiterCapacityUl, ProbablyStolenItemQuickInfo.LiquidVolumeUnit.Ml),
            Rules.VolumeText(ExampleLiterUl, ExampleLiterCapacityUl, ProbablyStolenItemQuickInfo.LiquidVolumeUnit.Liter));

        /// <summary>
        /// 要求有水質掃描器：{0} 是資訊框的「已淨化完」（info_reason_max_purity，Strings.MaxPurity），
        /// 沒有掃描器時淨水器不寫的那個原因，說明裡的字和資訊框上的對得上。
        /// </summary>
        internal static string RequireAquaScan(Strings s) => Loc.Get("cfg_require_aquascan_tip", s.MaxPurity);

        /// <summary>
        /// 要求有基因掃描器：{0}～{2} 是「基因顯示哪個值」三個選項的字（最佳、最差、平均：opt_best、opt_worst、opt_average），
        /// 英文也用佔位符填，選項改字時說明跟著。
        /// </summary>
        internal static string RequireGeneScanner(Strings s) =>
            Loc.Get("cfg_require_gene_scanner_tip", Loc.Get("opt_best"), Loc.Get("opt_worst"), Loc.Get("opt_average"));

        /// <summary>純度：{0}～{2} 是整數、小數一位、小數兩位時資訊框那行實際畫的字（「98%」「98.5%」「98.52%」，沒有前綴）。</summary>
        internal static string WaterPurity(Strings s) => Loc.Get("cfg_water_purity_tip", PurityWhole, PurityOne, PurityTwo);

        /// <summary>
        /// 目前的「顯示純度」（1.12.0，液體名稱的說明的例子跟著它的位數）：ItemQuickInfoMod.Init 把讀設定的方法交給這裡（Tips 不碰 Settings，
        /// 和 TraitExample 一樣），離線測試給假的。沒給時當作小數一位（預設）。
        /// </summary>
        internal static Func<PurityFormat> PurityNow;

        /// <summary>
        /// 顯示液體名稱：{0}、{1} 是純度前、純度後時資訊框那行實際畫的字（同一瓶 98.52% 的水：「水 98.5%」「98.5% 水」），
        /// 和資訊框同一個組法（Rules.LiquidLine）；純度的位數照目前的「顯示純度」，選「不顯示」時照小數一位寫（主線定的：例子要看得出名稱在純度的哪一邊）。
        /// 水的名稱是目前語言的短名（Strings.Liquids 的第一個）。
        /// </summary>
        internal static string LiquidName(Strings s)
        {
            var format = PurityNow != null ? PurityNow() : PurityFormat.OneDecimal;
            if (format == PurityFormat.Off) format = PurityFormat.OneDecimal;
            // 1.14.0：「顯示水的等級」開著時資訊框寫等級（9852 是基礎水），例子跟著（Rules.LiquidNameText 同一個查法）
            string purity = Rules.PurityText(ExamplePurity, format),
                water = Rules.LiquidNameText(s, new WaterInfo { MainId = Rules.LiquidIds[0], Purity = ExamplePurity }, WaterGradeNow != null && WaterGradeNow());
            return Loc.Get("cfg_liquid_name_tip",
                Rules.LiquidLine(water, purity, LiquidNameMode.BeforePurity, true).Value.Text, Rules.LiquidLine(water, purity, LiquidNameMode.AfterPurity, true).Value.Text);
        }

        /// <summary>純度的例子（同一瓶 9852 照三種位數寫；液體名稱的例子也用它）。</summary>
        const int ExamplePurity = 9852;

        /// <summary>
        /// 目前的「顯示液體名稱」「顯示水的等級」（1.14.0）：ItemQuickInfoMod.Init 交給這裡（同 PurityNow），離線測試給假的。
        /// 沒給時（離線測試的舊例子）照 1.13.x：純度前、不換等級。
        /// </summary>
        internal static Func<LiquidNameMode> LiquidNameNow;
        internal static Func<bool> WaterGradeNow;

        /// <summary>水的等級的例子：萬分比 9720。</summary>
        const int ExampleGradePurity = 9720;

        /// <summary>
        /// 顯示水的等級（1.14.0）：{0} 是資訊框那行實際畫的字（幽靈水 97.2%、Ghost 97.2%），和資訊框同一個組法（Rules.LiquidNameText、LiquidLine）；
        /// 純度的位數照目前的「顯示純度」、名稱在純度前或後照目前的「顯示液體名稱」（不顯示時照小數一位、純度前：例子要看得出等級）。
        /// 英文與有縮寫的語言後面一個等級一行的對照直接寫在 csv（離線測試擋住和 info_liquid_grade_* 一致）。
        /// </summary>
        internal static string WaterGrade(Strings s)
        {
            var format = PurityNow != null ? PurityNow() : PurityFormat.OneDecimal;
            if (format == PurityFormat.Off) format = PurityFormat.OneDecimal;
            var mode = LiquidNameNow != null ? LiquidNameNow() : LiquidNameMode.BeforePurity;
            if (mode == LiquidNameMode.Off) mode = LiquidNameMode.BeforePurity;
            string grade = Rules.LiquidNameText(s, new WaterInfo { MainId = Rules.LiquidIds[0], Purity = ExampleGradePurity }, true);
            return Loc.Get("cfg_water_grade_tip", Rules.LiquidLine(grade, Rules.PurityText(ExampleGradePurity, format), mode, true).Value.Text);
        }

        /// <summary>
        /// 模組的字（1.14.0）：{0}、{1} 是「一般」時的側邊掛載與性能模組那行（Side Mount、Perf +16%），{2} 是「縮寫」時
        /// 側邊掛載＋性能 +16% 的樣子（SM Pe +16%；資訊框上是兩行「SM Pe」「+16%」，說明寫成一串），都照資訊框的字（Strings.ModuleEffects、ModuleRules.BonusLine、
        /// ModuleEffectAbbrs、AbbrPrefix）。後面縮寫的對照直接寫在 csv（離線測試擋住和 info_module_abbr_* 一致）。
        /// </summary>
        internal static string ModuleText(Strings s) => Loc.Get("cfg_module_text_tip",
            s.ModuleEffects[SideMountIndex], ModuleRules.BonusLine(s, ExampleModule, 0, 0).Value.Text,
            s.ModuleEffectAbbrs[SideMountIndex] + " " + ModuleRules.AbbrPrefix(s, ModuleStat.Performance) + " " + ModuleRules.BonusText(ExampleModule));

        /// <summary>側邊掛載在 ModuleRules.EffectIds 裡的位置（模組的字的例子）。</summary>
        const int SideMountIndex = 4;

        /// <summary>
        /// 顯示電量：{0}＝電池那行（41kJ）、{1}＝接電流轉換器、每晚耗電的機器（-6₡）、{2}＝白天按次用電的機器（-6/8/14₡）。
        /// 電那行沒有前綴，長短一樣（第⑧段以前是 {0}＝短前綴「電 87kJ」、{1}＝長前綴「電力 87kJ」）。
        /// 錢的例子含信用點圖示的 sprite 標籤：說明放進 TMPIconHover.CustomLinks、由遊戲的提示框（TooltipManager.content）顯示，
        /// 它的 TMP 打開格式標籤、沒有指定 sprite asset（用 TMP 預設的 Tmp_Icon，裡面有 c 與 info；2026-11-22 讀遊戲檔查的），畫得出圖示。
        /// </summary>
        internal static string MachinePower(Strings s) =>
            Loc.Get("cfg_machine_power_tip", PowerBattery, PowerNightly, PowerPerUse);

        /// <summary>電量單位的例子：容量 100kJ 的電池剩 41kJ。</summary>
        const int ExampleChargeCapacity = 100;

        /// <summary>
        /// 電量單位（1.14.0）：{0}＝選 kJ 時電池那行（「41kJ」，同「顯示電量」的例子）、{1}＝選 % 時（「41%」）、
        /// {2}＝選 % 時機器的電那行（長前綴「電力 41%」「Pwr 41%」：定稿寫的是長的，前綴由 Strings.Power 給，各語言和資訊框上的字一樣）。
        /// 三個都用資訊框的組法（Rules.ChargeText、Line.Prefixed），英文、中文的定稿寫死的字因此由這裡填。
        /// </summary>
        internal static string BatteryChargeUnit(Strings s)
        {
            string percent = Rules.ChargeText(41, ExampleChargeCapacity, ProbablyStolenItemQuickInfo.BatteryChargeUnit.Percent);
            return Loc.Get("cfg_battery_charge_unit_tip",
                Rules.ChargeText(41, ExampleChargeCapacity, ProbablyStolenItemQuickInfo.BatteryChargeUnit.Kilojoule), percent, Ex(s.Power, percent));
        }

        /// <summary>進度沒有前綴，例子是剩幾天的字（短的不分單複數，長的照語言的單複數）。</summary>
        internal static string MachineProgress(Strings s) =>
            Loc.Get("cfg_machine_progress_tip", s.Short.DaysText(ExampleDays), s.DaysText(ExampleDays));

        internal static string MachineOutput(Strings s) =>
            Loc.Get("cfg_machine_output_tip", Ex(s.Short.Output, OutputCount), Ex(s.Output, OutputCount));

        internal static string StolenHeat(Strings s) =>
            Loc.Get("cfg_stolen_heat_tip", Ex(s.Short.Heat, HeatValue), Ex(s.Heat, HeatValue));

        /// <summary>違禁品等級的例子：高（Rules.ContrabandLevelIds 的第 3 個）。</summary>
        const int ExampleContraband = 3;

        /// <summary>
        /// 「顯示違禁品等級」（1.12.0）：{0}、{1} 是短、長前綴時資訊框那行實際畫的字（「C High」「Contra High」、「禁 高」「違禁 高」），
        /// 和資訊框同一個組法（Rules.ContrabandLine：短前綴的那份 s.Short 組出來就是短的）。
        /// </summary>
        internal static string ContrabandLevel(Strings s) => Loc.Get("cfg_contraband_level_tip",
            Rules.ContrabandLine(s.Short, ExampleContraband)?.Text ?? "", Rules.ContrabandLine(s, ExampleContraband)?.Text ?? "");

        /// <summary>
        /// 「顯示密碼解序器晶片種類」（1.12.0）：{0} 是資訊框上指揮晶片那行的字（Strings.CryptoChips 的第一個：Cmd、指挥、指揮；ModuleRules.CryptoChipText）。
        /// </summary>
        internal static string DesequencerChipType(Strings s) => Loc.Get("cfg_desequencer_chip_type_tip", ModuleRules.CryptoChipText(s, 0) ?? "");

        internal static string UseCount(Strings s) =>
            Loc.Get("cfg_use_count_tip", Ex(s.Short.Uses, UsesLeft), Ex(s.Uses, UsesLeft));

        /// <summary>耐久度：{0}／{1} 是短、長的耐久那行，{2} 是濾材那行的長寫法（裝濾材的東西改成顯示裡面的濾材）。</summary>
        internal static string Durability(Strings s) =>
            Loc.Get("cfg_durability_tip", Ex(s.Short.Durability, DurabilityValue), Ex(s.Durability, DurabilityValue), Ex(s.Filter, FilterValue));

        /// <summary>原因的例子：缺料、缺電、產出滿了（三個；原因沒有前綴，長短一樣）。</summary>
        internal static string MachineReason(Strings s) =>
            Loc.Get("cfg_machine_reason_tip", s.NoInput, s.NoPower, s.OutputFull);

        /// <summary>
        /// 警告圖示的例子：{0}＝缺電（資訊框的字），{1}＝魚和老鼠要處理的例子：遊戲的「挨餓」（husbandry_status_starving，
        /// 魚和老鼠共用的字；Claude 定的：沒寫 {1} 是哪個，挑兩種動物都有、⚠ 也畫的那個）。
        /// </summary>
        internal static string WarningIcon(Strings s) => Loc.Get("cfg_warning_icon_tip", s.NoPower, GameStatusText(StarvingKey, AnimalSex.None));

        /// <summary>
        /// 閒置圖示：{0}、{1} 是缺料、缺種子（放了一部分還缺一樣的例子：空機器除外時照樣畫）。
        /// 1.4.0 第⑦段以前是沒容器、缺料（沒容器是空機器，預設不畫）。
        /// </summary>
        internal static string IdleIcon(Strings s) => Loc.Get("cfg_idle_icon_tip", s.NoInput, s.NoSeed);

        /// <summary>水培礦物質範圍警告：{0}、{1} 是資訊框那行的兩個字（太少、太多）。</summary>
        internal static string MineralWarning(Strings s) => Loc.Get("cfg_mineral_warning_tip", s.MineralLow, s.MineralHigh);

        /// <summary>金屬錠純度的例子：高純度。</summary>
        internal static string IngotPurity(Strings s) =>
            Loc.Get("cfg_ingot_purity_tip", s.IngotPurities[ExampleIngot]);

        /// <summary>藥品純度：{0} 是資訊框那行實際畫的字（「88%」，Rules.DrugPurityText）。</summary>
        internal static string DrugPurity(Strings s) => Loc.Get("cfg_drug_purity_tip", Rules.DrugPurityText(ExampleDrug));

        /// <summary>顯示反應爐：{0} 是今晚會爆炸時資訊框寫的那行字（「今晚爆炸」）。</summary>
        internal static string Reactor(Strings s) => Loc.Get("cfg_reactor_tip", s.ReactorExplodes);

        /// <summary>
        /// 顯示模組加成：{0} 是資訊框那行實際畫的字（性能模組的「Perf +16%」「性能 +16%」，ModuleRules.BonusLine 同一個組法）。
        /// 前綴固定一份，沒有長短兩個例子。決定 432 起是三選一的說明：{1} 是資訊框上過載那行的字（Strings.ModuleEffects 的過載：
        /// Overcharged、过载、過載），說明的例子和資訊框上畫的字對得上。
        /// </summary>
        internal static string ModuleBonus(Strings s) =>
            Loc.Get("cfg_module_bonus_tip", ModuleRules.BonusLine(s, ExampleModule, 0, 0).Value.Text, s.ModuleEffects[ModuleRules.OvervoltedIndex]);

        /// <summary>
        /// 顯示「沒濾材」：{0} 是資訊框的「沒濾材」（info_reason_no_filter），液體容器沒裝濾材時畫的那行字，
        /// 名稱與說明裡寫的字和資訊框上的對得上。
        /// </summary>
        internal static string NoFilter(Strings s) => Loc.Get("cfg_no_filter_tip", s.NoFilter);

        /// <summary>忽略沒裝電池的冰箱：{0} 是資訊框的「缺電」（info_reason_no_power），被忽略的冰箱不寫的那個原因。</summary>
        internal static string IgnoreFridges(Strings s) => Loc.Get("cfg_ignore_fridges_without_battery_tip", s.NoPower);

        // ── 1.6.0──

        /// <summary>
        /// 「顯示DNA資料碟的特性」說明的 {0}：目前語言的一個特性名稱（hardy：生命力頑強），從遊戲拿（PlantTrait.displayName，和資訊框畫的同一個快取）。
        /// Tips 不碰遊戲：ItemQuickInfoMod.Init 把 ItemReader.ExampleTraitName 交給這裡（和 Rules.CreditIcon 一樣），離線測試給假的。
        /// 沒給、或給的回 null（登記裡沒有 hardy）時用英文的 Hardy（PlantTraitList 的 englishName）。
        /// </summary>
        internal static Func<string> TraitExample;

        /// <summary>沒有遊戲的特性名稱時的例子（hardy 的英文名稱）。</summary>
        internal const string FallbackTrait = "Hardy";

        /// <summary>「顯示DNA資料碟的特性」：{0} 是目前語言的一個特性名稱（TraitExample）。</summary>
        internal static string DnaTrait(Strings s)
        {
            string name = null;
            try { name = TraitExample?.Invoke(); }
            catch { name = null; } // 取遊戲的名稱出錯時照樣有說明（設定視窗打開時才叫）
            return Loc.Get("cfg_dna_trait_tip", string.IsNullOrEmpty(name) ? FallbackTrait : name);
        }

        /// <summary>
        /// 「顯示螢光莓的品質」：{0} 是目前語言的一個品質詞（資訊框畫的字）：較小（Strings.BerrySmall），
        /// 發酵指南裡最好、也最不直覺的那個（Claude 定的）。
        /// </summary>
        internal static string BerryQuality(Strings s) => Loc.Get("cfg_berry_quality_tip", s.BerrySmall);

        /// <summary>
        /// 「顯示酒的價值和等級」（一句＋三個選項各一行）：{0} 是釀好的酒那行實際畫的字「175₡」（Rules.ValueText：瓊漿玉液剛釀好的預估價值 175）、
        /// {1} 是發酵中分數 6 的那瓶等級那行（Rules.WineGradeLine：瓊漿）、{2} 是用合成酵母釀的那行（假酒），都用資訊框組行的同一個方法，兩邊才會一樣。
        /// 現組、不存成 static readonly：ValueText 接 Rules.CreditIcon，Init 才設（和 MachinePower 的錢一樣）。
        /// </summary>
        internal static string WineValue(Strings s) => Loc.Get("cfg_wine_value_tip", Rules.ValueText(ExampleWine),
            Rules.WineGradeLine(s, ExampleWineScore, false).Text, Rules.WineGradeLine(s, ExampleWineScore, true).Text);

        /// <summary>酒的價值的例子（瓊漿玉液剛釀好，(100＋0) × 1.75）。</summary>
        const long ExampleWine = 175;

        /// <summary>等級的例子（最高級，和 175₡ 那瓶同一級）。假酒不看分數（Rules.WineGradeLine 先看合成酵母）。</summary>
        const int ExampleWineScore = 6;

        /// <summary>
        /// 「顯示釀酒前的狀態」：{0}＝缺水（Strings.NoWater，和機器的原因同一個字）、{1}＝缺莓、{2}＝可釀，
        /// {3}＝都不缺時資訊框實際畫的分數「+7」（Rules.WinePrepLines 用 ExampleWinePrep 組，和資訊框同一個組法）。
        /// </summary>
        internal static string WinePrep(Strings s) =>
            Loc.Get("cfg_wine_prep_tip", s.NoWater, s.WineNoBerry, s.WineReady, Rules.WinePrepLines(s, ExampleWinePrep(), WinePrepMode.MissingAndScore)[0].Text);

        /// <summary>
        /// 分數的例子（+7）：兩顆較小（+2 +2）、兩顆以上 +1、放了酵母 +1、裝滿優質水（99.5%，+1）。
        /// 每次新建：WinePrepInfo 不是唯讀的，說明只在打開設定視窗時組。
        /// </summary>
        static WinePrepInfo ExampleWinePrep() => new WinePrepInfo
        {
            VolumeUl = 750000, WaterUl = 746250, HasItems = true, Berries = 2, BerryScore = 2 * Rules.BerryWineScore(2), Yeast = true,
        };

        // ── 1.6.0 第 ② 段：動物頁──

        /// <summary>
        /// 遊戲的狀態字（key、文法性別 → 目前語言的字；FishReader.GameWord：LocHelper.GetLocalizedMechanic＋LocGenderHelper.Resolve）。
        /// Tips 不碰遊戲：ItemQuickInfoMod.Init 交給這裡（和 TraitExample 一樣），離線測試給假的。沒給、回 null 或出錯時用英文（FallbackStatus）。
        /// </summary>
        internal static Func<string, AnimalSex, string> GameStatus;

        /// <summary>
        /// 說明裡舉的遊戲狀態字：挨餓、窒息中、懷孕；第 ③ 段加生病（繁中「生病」、簡中「患病」）、朊病毒病，
        /// 實測後加絕育。字照遊戲的；決定 377 起朊病毒病、絕育的例子跟著資訊框畫的 mod 自己的字（ModStatusText），
        /// 這兩個 key 只拿來挑拿不到字時的英文（FallbackStatus）。
        /// </summary>
        internal const string StarvingKey = "husbandry_status_starving", SuffocatingKey = "aquaculture_status_suffocating", PregnantKey = "husbandry_status_pregnant",
            DiseasedKey = "husbandry_status_diseased", PrionKey = "husbandry_status_prion", NeuteredKey = RatRules.NeuteredKey;

        /// <summary>沒有遊戲的字時的例子（遊戲的英文字串表）。</summary>
        internal static string FallbackStatus(string key) => key switch
        {
            StarvingKey => "Starving",
            SuffocatingKey => "Suffocating",
            PregnantKey => "Pregnant",
            DiseasedKey => "Diseased",
            PrionKey => "Prion Disease",
            NeuteredKey => "Neutered",
            _ => key,
        };

        /// <summary>遊戲的狀態字（GameStatus），拿不到時用英文。設定視窗打開時才叫，不在每輪重算裡。</summary>
        static string GameStatusText(string key, AnimalSex sex)
        {
            string text = null;
            try { text = GameStatus?.Invoke(key, sex); }
            catch { text = null; } // 取遊戲的字出錯時照樣有說明
            return string.IsNullOrEmpty(text) ? FallbackStatus(key) : text;
        }

        /// <summary>
        /// mod 自己的字照性別解開 [g:雄|雌|中性]（RatReader.ResolveWord：遊戲的 LocGenderHelper.Resolve）。Tips 不碰遊戲：ItemQuickInfoMod.Init 交給這裡
        /// （和 GameStatus 一樣），離線測試給照抄遊戲 regex 的。
        /// </summary>
        internal static Func<string, AnimalSex, string> GenderWord;

        /// <summary>
        /// 說明裡舉的 mod 自己的狀態字（朊病毒病 Strings.Prion、絕育 Strings.Neutered，和資訊框畫的同一個字）：中性的寫法
        /// （沒有第三段時遊戲取第一個，例如俄文的 Стерилизован）。沒有性別標記的照原字；有標記但解不開（沒給 GenderWord、回空的、出錯）
        /// 或 csv 沒有這個字時用英文（FallbackStatus(fallbackKey)）。設定視窗打開時才叫，不在每輪重算裡。
        /// </summary>
        static string ModStatusText(string raw, string fallbackKey)
        {
            if (string.IsNullOrEmpty(raw)) return FallbackStatus(fallbackKey);
            if (raw.IndexOf("[g:", StringComparison.Ordinal) < 0) return raw;
            string text = null;
            try { text = GenderWord?.Invoke(raw, AnimalSex.None); }
            catch { text = null; } // 解性別出錯時照樣有說明
            return string.IsNullOrEmpty(text) ? FallbackStatus(fallbackKey) : text;
        }

        /// <summary>動物的例子：13 天、480 克的魚；HP 45%；懷孕的老鼠 2/3。</summary>
        const int ExampleAge = 13, ExampleGrams = 480, ExampleHp = 45;
        const string ExamplePregnancy = " 2/3";

        /// <summary>魚的肉量、老鼠的體重的例子（「420kcal」「120g」）。</summary>
        const int ExampleMeat = 420, ExampleRatGrams = 120;

        /// <summary>
        /// 「顯示動物的年齡」（1.8.1 以前是「顯示動物的年齡和體重」）：{0} 是資訊框實際畫的字（「13天」「13d」，FishRules.AgeWeightText 同一個組法）。
        /// </summary>
        internal static string AnimalAge(Strings s) => Loc.Get("cfg_animal_age_tip", FishRules.AgeWeightText(s, ExampleAge, null));

        /// <summary>「顯示老鼠的體重」：{0} 是資訊框實際畫的字（「120g」，FishRules.AgeWeightText 同一個組法）。</summary>
        internal static string RatWeight(Strings s) => Loc.Get("cfg_rat_weight_tip", FishRules.AgeWeightText(s, null, ExampleRatGrams));

        /// <summary>
        /// 「顯示魚的體重和肉量」：{0}～{2}＝選體重、肉量、都寫時資訊框實際畫的那段（「480g」「420kcal」「480g 420kcal」，FishRules.AgeWeightText 同一個組法；
        /// 單位由 FeedUnit 給，中文一律 kcal，拿不到用 kcal）。
        /// </summary>
        internal static string FishWeightAndMeat(Strings s)
        {
            string unit = FeedUnitText();
            return Loc.Get("cfg_fish_weight_meat_tip",
                FishRules.AgeWeightText(s, null, ExampleGrams),
                FishRules.AgeWeightText(s, null, null, ExampleMeat, unit),
                FishRules.AgeWeightText(s, null, ExampleGrams, ExampleMeat, unit));
        }

        /// <summary>
        /// 「顯示動物的狀態」：{0}＝遊戲的「挨餓」、{1}＝遊戲的「窒息中」（中性的寫法）、{2}＝遊戲的「懷孕」（雌性的寫法）＋「 2/3」。
        /// </summary>
        internal static string AnimalStatus(Strings s) => Loc.Get("cfg_animal_status_tip",
            GameStatusText(StarvingKey, AnimalSex.None), GameStatusText(SuffocatingKey, AnimalSex.None), GameStatusText(PregnantKey, AnimalSex.Female) + ExamplePregnancy);

        /// <summary>「顯示動物的健康值」：{0} 是資訊框實際畫的字（「HP 45%」，FishRules.HpText 同一個組法）。</summary>
        internal static string AnimalHealth(Strings s) => Loc.Get("cfg_animal_health_tip", FishRules.HpText(s, ExampleHp));

        // ── 1.6.0 第 ④ 段：顯示飼料──

        /// <summary>
        /// 熱量的單位（FeedReader.UnitText：中文 kcal，其他語言遊戲 mech_food_calories 的「kcal」「cal」「ккал」）。Tips 不碰遊戲：ItemQuickInfoMod.Init 交給這裡
        /// （和 GameStatus 一樣），離線測試給假的。沒給、回 null 或出錯時用英文的 kcal（FeedRules.FallbackUnit）。
        /// </summary>
        internal static Func<string> FeedUnit;

        /// <summary>例子：12000 千卡撐 15 晚（中文寫「12000kcal (15天)」）。</summary>
        const long ExampleFeedKcal = 12000;
        const int ExampleFeedNights = 15;

        /// <summary>遊戲的熱量單位（FeedUnit），拿不到時用 kcal。設定視窗打開時才叫，不在每輪重算裡。</summary>
        static string FeedUnitText()
        {
            string unit = null;
            try { unit = FeedUnit?.Invoke(); }
            catch { unit = null; } // 取遊戲的字出錯時照樣有說明
            return string.IsNullOrEmpty(unit) ? FeedRules.FallbackUnit : unit;
        }

        /// <summary>
        /// 「顯示飼料」的例子：目前語言的 `12000kcal (15天)`、`12000kcal (15d)`，和資訊框的熱量那行同一個組法（FeedRules.AmountText；天數是 info_days_short；
        /// 不加前綴：只有雜食魚的缸、老鼠的那行）。
        /// </summary>
        internal static string FeedExample(Strings s) => FeedRules.AmountText(s, FeedUnitText(), ExampleFeedKcal, true, ExampleFeedNights, null);

        /// <summary>「顯示飼料」：{0}＝FeedExample。</summary>
        internal static string ShowFeed(Strings s) => Loc.Get("cfg_show_feed_tip", FeedExample(s));

        /// <summary>
        /// 「飼料那行顯示」：{0}～{2}＝熱量和天數、只寫熱量、只寫天數時資訊框那行實際畫的字（12000 千卡、15 晚：`12000kcal (15天)`、
        /// `12000kcal`、`飼料 15天`），和資訊框同一個組法（FeedRules.LineText；只寫天數的例子帶「飼料」前綴：沒有肉食魚的缸、老鼠的那行）。
        /// </summary>
        internal static string FeedLineShows(Strings s)
        {
            string unit = FeedUnitText();
            return Loc.Get("cfg_feed_line_shows_tip",
                FeedRules.LineText(s, unit, ExampleFeedKcal, true, ExampleFeedNights, null, FeedLineMode.CaloriesAndDays),
                FeedRules.LineText(s, unit, ExampleFeedKcal, true, ExampleFeedNights, null, FeedLineMode.Calories),
                FeedRules.LineText(s, unit, ExampleFeedKcal, true, ExampleFeedNights, null, FeedLineMode.Days));
        }

        // ── 1.6.0 第 ③ 段：老鼠頁──

        /// <summary>「顯示生病的老鼠」：{0}＝遊戲的「生病／患病」（中性的寫法）。</summary>
        internal static string RatDisease(Strings s) => Loc.Get("cfg_rat_disease_tip", GameStatusText(DiseasedKey, AnimalSex.None));

        /// <summary>鼠肉的例子（前綴 info_prefix_rat_meat＋空格＋熱量，第 ④ 段的分配器行同一個組法）。</summary>
        const string ExampleRatMeat = "1340";

        /// <summary>
        /// 「顯示朊病毒病」（第一句補「要打開顯示飼料」）：{0}＝資訊框畫的「朊病毒病」（mod 自己的字 Strings.Prion，
        /// 中性的寫法），{1}＝「鼠肉 1340」（Strings.RatMeat）。
        /// </summary>
        internal static string RatPrion(Strings s) => Loc.Get("cfg_rat_prion_tip", ModStatusText(s.Prion, PrionKey), Ex(s.RatMeat, ExampleRatMeat));

        /// <summary>
        /// 「顯示老鼠的基因」的例子（`長1.12 仔3.2 免33`，目前語言的縮寫組；顏色不用）：和資訊框的基因那行同一個組法（RatRules.GeneItemText），
        /// 項目之間一個空白。
        /// </summary>
        internal static string RatGenesExample(Strings s) =>
            RatRules.GeneItemText(s, RatGene.Growth, 1.12f) + " " + RatRules.GeneItemText(s, RatGene.Litter, 3.2f) + " " + RatRules.GeneItemText(s, RatGene.Immunity, 33f);

        /// <summary>
        /// 「顯示老鼠的基因和絕育」：{0}＝RatGenesExample，{1}＝資訊框畫的「絕育」（mod 自己的字 Strings.Neutered，
        /// 中性的寫法，照其他例子；拿不到時用英文的 Neutered）。
        /// </summary>
        internal static string RatGenes(Strings s) => Loc.Get("cfg_rat_genes_tip", RatGenesExample(s), ModStatusText(s.Neutered, NeuteredKey));

        // ── 1.8.0 第 ② 段：熱量、音樂卡帶、心智重編程器──

        /// <summary>熱量的例子（決定 473 的 `1200kcal`：生肉（標準）的熱量）。</summary>
        const long ExampleCalories = 1200;

        /// <summary>
        /// 「顯示熱量」：{0}＝資訊框那行實際畫的字（`1200kcal`，FeedRules.CalorieLine 同一個組法；單位由 FeedUnit 給，中文一律 kcal，
        /// 拿不到用 kcal）。
        /// </summary>
        internal static string Calories(Strings s) => Loc.Get("cfg_calories_tip", FeedRules.CalorieLine(ExampleCalories, FeedUnitText()).Text);

        /// <summary>
        /// 曲名的例子（目前語言的第 1 首「毅力」，CassetteReader.TrackName，和資訊框畫的同一個快取）。Tips 不碰遊戲：ItemQuickInfoMod.Init 交給這裡
        /// （和 TraitExample 一樣），離線測試給假的。沒給、回 null 或出錯時用英文（CassetteRules.TrackEnglish 的 Perseverance）。
        /// </summary>
        internal static Func<string> TrackExample;

        /// <summary>
        /// 「顯示音樂卡帶的曲名」：{0}＝目前語言的一首曲名（TrackExample）、{1}＝資訊框畫的「受損」（Strings.CassetteConditions）。
        /// </summary>
        internal static string CassetteTracks(Strings s)
        {
            string name = null;
            try { name = TrackExample?.Invoke(); }
            catch { name = null; } // 取遊戲的曲名出錯時照樣有說明（設定視窗打開時才叫）
            return Loc.Get("cfg_cassette_tracks_tip", string.IsNullOrEmpty(name) ? CassetteRules.TrackFallback(1) : name,
                CassetteRules.ConditionText(s, CassetteCondition.Damaged));
        }

        /// <summary>「顯示音樂卡帶的「已有」」：{0}＝資訊框的「已有」（Strings.HaveOne）。</summary>
        internal static string CassetteHaveOne(Strings s) => Loc.Get("cfg_cassette_have_one_tip", s.HaveOne);

        /// <summary>心智重編程器的例子：充能 3、冷卻剩 5 天（花 1 點的特性改一次的冷卻；冷卻是點數 × 5 天，0 點的 careful_scavenger 沒有冷卻）。</summary>
        const int ExampleMindCharge = 3, ExampleMindDays = 5;

        /// <summary>
        /// 「顯示心智重編程器」：{0}＝充能那行（資訊框同一個組法 Rules.ChargeLine，長前綴的那份「充能 3」「Charge 3」）、
        /// {1}＝剩幾天（長前綴的那份 s.DaysText：「剩5天」「5 days」，和資訊框同一個字）。1.8.x 是遊戲的字「充能：3」（由 Init 交進來），決定 599 起不碰遊戲。
        /// </summary>
        internal static string MindReprogrammer(Strings s) =>
            Loc.Get("cfg_mind_reprogrammer_tip", Rules.ChargeLine(s, ExampleMindCharge.ToString(CultureInfo.InvariantCulture)).Text, s.DaysText(ExampleMindDays));

        /// <summary>模組編程器的例子：一般版 3 次（「充能 3/6」）。</summary>
        const int ExampleProgrammerCharges = 3;

        /// <summary>
        /// 「顯示模組編程器」：{0}＝次數那行（資訊框同一個組法 Rules.ChargeLine＋ProgrammerChargeValue，一般版 3 次，
        /// 長前綴的那份「充能 3/6」「Charge 3/6」）。1.8.x 是遊戲的字「可用次數：3/6」（由 Init 交進來），決定 599 起不碰遊戲。
        /// </summary>
        internal static string ModuleProgrammer(Strings s) =>
            Loc.Get("cfg_module_programmer_tip", Rules.ChargeLine(s, Rules.ProgrammerChargeValue(false, ExampleProgrammerCharges)).Text);

        // ── 1.11.0 第二段：槍械頁──

        /// <summary>
        /// 「顯示3D印表機晶片名稱」：{0}＝資訊框上紅點瞄準鏡晶片的字（Strings.Chips 裡 printer_chip_rds 那一個：紅點、RDS）。
        /// </summary>
        internal static string PrinterChipNames(Strings s) =>
            Loc.Get("cfg_printer_chip_names_tip", FirearmRules.Table(s, FirearmRules.RdsChipId).Text);

        /// <summary>「顯示3D印表機晶片的「已有」」：{0}＝資訊框上晶片的「已有」（Strings.ChipHaveOne；英文、中文和卡帶同一個字）。</summary>
        internal static string PrinterChipHaveOne(Strings s) => Loc.Get("cfg_printer_chip_have_one_tip", s.ChipHaveOne);

        /// <summary>
        /// 「顯示彈藥的口徑與種類」：{0}＝「.22AP」、{1}＝「12G」（FirearmRules.AmmoCode，和資訊框同一個組法；8 種語言一樣）。
        /// </summary>
        internal static string AmmoCodes(Strings s) => Loc.Get("cfg_ammo_codes_tip",
            FirearmRules.AmmoCode(FirearmRules.Caliber22, FirearmRules.ArmorPiercingAmmo), FirearmRules.AmmoCode(FirearmRules.Caliber12, FirearmRules.NormalAmmo));

        /// <summary>「顯示槍械狀態」：{0}＝資訊框的「良好」（Strings.GunConditions，照抄遊戲的字）。</summary>
        internal static string FirearmCondition(Strings s) => Loc.Get("cfg_firearm_condition_tip", s.GunConditions[FirearmRules.GoodCondition]);

        /// <summary>「顯示槍械的消音器」：{0}＝資訊框的「簡易消音器」（Strings.MakeshiftSuppressor，照抄遊戲的物品名稱）。</summary>
        internal static string FirearmSuppressor(Strings s) => Loc.Get("cfg_firearm_suppressor_tip", s.MakeshiftSuppressor);

        /// <summary>「顯示槍械大小」：{0}＝資訊框那行「大小 14」（FirearmRules.SizeLine，和資訊框同一個組法）。</summary>
        internal static string FirearmSize(Strings s) => Loc.Get("cfg_firearm_size_tip", FirearmRules.SizeLine(s, FirearmRules.ExampleSize).Text);

        /// <summary>「顯示槍械口徑」（1.13.0）：{0}＝「10mm」（FirearmRules.CaliberText，和資訊框同一個寫法；8 種語言一樣）。</summary>
        internal static string FirearmCaliber(Strings s) => Loc.Get("cfg_firearm_caliber_tip", FirearmRules.CaliberText(FirearmRules.ExampleCaliber));

        /// <summary>
        /// 「顯示槍械模組的加減」：{0}＝變倍瞄準鏡加的那行（長前綴：「風格+精準+」「Style+Acc+」）、{1}＝減的那行（「工學-」「Ergo-」），
        /// 和資訊框同一個組法（FirearmRules.ModLines，選「全部」的兩行）；項目之間的零寬空格（換行用的，Rules.ItemSeparator）拿掉，說明裡照字面一串。
        /// 1.13.0 改三選一：說明後面加三個選項各一行，直接寫在 csv，沒有佔位符。
        /// </summary>
        internal static string GunModEffects(Strings s)
        {
            var lines = FirearmRules.ModLines(s, FirearmRules.ExampleModPercent, FirearmRules.ExampleModFixed, GunModEffectsMode.All);
            string plus = lines != null && lines.Count > 0 ? NoSeparator(lines[0].Text) : "";
            string minus = lines != null && lines.Count > 1 ? NoSeparator(lines[1].Text) : "";
            return Loc.Get("cfg_gun_mod_effects_tip", plus, minus);
        }

        static string NoSeparator(string text) => text.Replace(Rules.ItemSeparator.ToString(), "");

        /// <summary>
        /// 前綴設定：短、長各六個的對照（{0}～{5} 是短的，{6}～{11} 是長的），順序是剩幾天（3 天）、成品數、熱度、使用次數、耐久度、濾材。
        /// 液量、純度決定 178 起沒有前綴，拿掉那兩組（1.4.0 第⑦段以前是九組，水量、水質排最前面）；機器的電決定 189 拿掉
        /// （第⑧段是七組，電排最前面）。反應爐的完好度不列。
        /// 分隔的符號（英文的「, 」、中文的「、」）留在 csv，照各語言寫。
        /// </summary>
        internal static string Prefix(Strings s)
        {
            var sh = s.Short;
            return Loc.Get("cfg_prefix_tip",
                sh.DaysText(ExampleDays), sh.Output, sh.Heat, sh.Uses, sh.Durability, sh.Filter,
                s.DaysText(ExampleDays), s.Output, s.Heat, s.Uses, s.Durability, s.Filter);
        }
    }
}
