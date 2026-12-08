using System;
using System.Collections.Generic;
using System.Globalization;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 資訊框上 mod 自己的字。1.2.0 起字都在 mod 的 Localization\*.csv（key 是 info_ 開頭的那幾組），由 Loc 照遊戲語言挑：
    /// en、zh（簡中）與之後補的語言用遊戲的查法，遊戲是中文而且繁中 mod 有跑時用手寫的 zh-Hant.csv，沒有那個語言的 csv 時用英文。
    /// 數字、單位（ml、kJ、%）與水質範圍各語言共用，在 Rules。
    /// 中文的用詞照遊戲的字串表（繁體照繁中 mod 的用詞）：芯片／晶片、钥匙卡／鑰匙卡、数据盘／資料碟、种子／種子、容器、模组／模組、无法开始／無法開始。
    /// 成品數的前綴（成品／成、Output／Out）是使用者定的，簡中、繁中同字。繁中字串本身沒有簡體字，繁中 mod 的轉換會直接跳過。
    ///
    /// 資訊框顯示中每 0.25 秒重算一次（Runner），每次都要一份 Strings：所以不是每次向 Loc 取字，而是**換語言時才建一次、存起來**（For）。
    /// 語言沒變時 For 只比三個值（語系代碼、繁中 mod 有沒有跑、最長字串模式），不配置記憶體。
    /// 每次建兩份：短前綴的一份，和複製它、只換長前綴與剩幾天寫法的一份（WithLongPrefixes）；長的那份的 Short 指向短的。
    /// 建好的是那個語言的完整快照：剩幾天的長寫法連格式也先取好（_daysLong），之後不再碰 Loc，切語言也不會變。
    /// </summary>
    sealed class Strings
    {
        /// <summary>
        /// 每行前綴（後面空一格接數值）：輸出區的成品數、贓物熱度、使用次數、耐久度、濾材（水罐、循環水養殖系統裡的濾材）、
        /// 反應爐的完好度。短的一份是一個字、一個字母（PrefixStyle.Short），長的一份是中文用詞、英文三四個字母的縮寫。
        /// 液量、純度兩行決定 178 起沒有前綴（1.4.0 第⑦段以前是「水量」「水質」）；機器的電與反應爐的存電決定 189 起沒有前綴
        /// （第⑧段以前是「電力」「電」，info_prefix_power_*）。
        /// </summary>
        public string Output, Heat, Uses, Durability, Filter, Integrity;
        /// <summary>自製反應爐今晚會爆炸：反應爐的資訊框最上面一行紅字，沒有前綴、長短一樣。</summary>
        public string ReactorExplodes;
        /// <summary>
        /// 水量的估計（容器沒有刻度、也不是資深化學家時；遊戲 WaterHelper.GetEstimatedVolume 的七段，順序同 Rules.EstimateIndex）：
        /// 滿、快滿、過半、半滿、不到半、快空、空。
        /// </summary>
        public string[] Estimates;
        /// <summary>今晚不會動的原因，順序同 Reason（None 那格不用）。原因沒有前綴，長短兩份一樣（WithLongPrefixes 複製時帶著）。</summary>
        public string NoInput, NoChip, NoCard, NoSeed, NoDisk, NoWater, NoContainer, OutputFull, MaxPurity;
        /// <summary>印表機缺模組（遊戲的「模組」簡中是「模组」）、DNA 編輯器無法開始（遊戲 mech_dna_cannot_start 的說法）。</summary>
        public string NoModule, Blocked;
        /// <summary>缺電：電那行紅字、沒有別的原因時。英文用 No power（Not enough power 太長）。</summary>
        public string NoPower;
        /// <summary>
        /// 印表機插著沒選配方的可編程晶片（101-Rev2）：照遊戲化學精製的 mech_chem_finisher_status_no_target（No Recipe Selected）縮短，
        /// 用詞照遊戲那句的「配方」。
        /// </summary>
        public string NoRecipe;
        /// <summary>裝濾材的東西沒裝濾材：濾材那行換成這個橘字（沒有前綴，長短一樣）。不是機器今晚不會動的原因，不在 Reason 裡。</summary>
        public string NoFilter;
        /// <summary>水耕機的礦物質不在種子的範圍內：太少、太多，橘字、沒有前綴、長短一樣。不是原因（不在 Reason 裡）。</summary>
        public string MineralLow, MineralHigh;
        /// <summary>
        /// 模組那一行的前綴（1.5.0）：性能、效率、品質。固定一份、不跟「前綴長短」換（英文一律 Perf），
        /// 所以長短兩份是同一個字（WithLongPrefixes 不換）；那一塊放不下時照決定 48 拆成「前綴」「數值」兩行。
        /// 英文 Perf／Eff／Qual，中文照遊戲的 mech_module_stat_*（性能／效率／质量；繁中品質）。
        /// </summary>
        public string ModulePerformance, ModuleEfficiency, ModuleQuality;
        /// <summary>
        /// 模組的隨機效果的短名，順序照 ModuleRules.EffectIds（優質、劣質、接收器、頂部掛載、側邊掛載、過載、退化、自學習演算法、負回饋）：
        /// 放得下的（兩格寬一行約 6 個中日文字、約 12 個拉丁字母）照遊戲的 mech_module_effect_*_name，太長的取關鍵詞（自學習、Learning、N. Feedback）。
        /// 沒有前綴、長短一樣（WithLongPrefixes 不換）。
        /// </summary>
        public string[] ModuleEffects;
        /// <summary>
        /// 特殊模組的短名，順序照 ModuleRules.SpecialModuleIds（19 個）：英、簡中、繁中是決定 431 的表，其他語言從英文短名縮、照各語言遊戲的用詞。
        /// 沒有前綴、長短一樣（WithLongPrefixes 不換）。
        /// </summary>
        public string[] SpecialModules;
        /// <summary>
        /// 螢光莓的品質（1.6.0）：發酵指南的詞，8 種語言照遊戲的字串表（UI.json 的 book_wine_p3_s4 較小、s1 正常、s2 未熟、s3 發黴；
        /// 「過熟」沒有自己的 key，從 book_wine_p2_body3 的句子抽，詞形照單獨出現的寫法）。沒有前綴、長短一樣（WithLongPrefixes 不換）。
        /// </summary>
        public string BerrySmall, BerryNormal, BerryUnderripe, BerryOverripe, BerryMoldy;
        /// <summary>
        /// 動物的健康值那段的前綴（1.6.0 第 ② 段）：`HP 45%`。固定一份、不跟「前綴長短」換（和模組加成一樣，WithLongPrefixes 不換）；
        /// 英文、簡中、繁中都是 HP。和狀態併成一行，不拆兩行（FishRules.Lines 用沒有前綴的行）。
        /// </summary>
        public string Hp;
        /// <summary>
        /// 老鼠的七個基因的縮寫（1.6.0 第 ③ 段，順序照 RatGene：長 仔 免 健 壽 餓 繁、G L I MH Lg Hu F）：基因那行「長1.12」緊接數字，
        /// 設定視窗「顯示哪些基因」的七個小按鈕也是這幾個字。沒有前綴、長短一樣（WithLongPrefixes 不換）。
        /// </summary>
        public string[] Genes;
        /// <summary>動物籠的耐久低：資訊框最上面一行橘字的原因，沒有前綴、長短一樣。不是機器今晚不會動的原因，不在 Reason 裡。</summary>
        public string LowDurability;
        /// <summary>
        /// 老鼠的免疫力低下（1.6.0 第 ③ 段實測後）：mod 自己的字（csv 的 info_status_low_immunity），不用遊戲的 husbandry_status_immunocomp：
        /// 英文的 Immunocompromised 太長，蓋到旁邊那隻。英文是短字 Low immunity；第 ⑤ 段照遊戲字型量的長度放不下的法文、西文也換短字
        /// ，其他語言照抄遊戲的原字。帶 [g:…|…] 的（西文、法文）由 RatReader 照性別解開。沒有前綴、長短一樣（WithLongPrefixes 不換）。
        /// </summary>
        public string LowImmunity;
        /// <summary>
        /// 老鼠的朊病毒病：mod 自己的字（csv 的 info_status_prion），不用遊戲的 husbandry_status_prion：西文、俄文的遊戲原字比 3×1 老鼠寬
        /// ，換成短字；其他語言照抄遊戲的原字（繁中是繁中 mod 的譯文）。遊戲之後改翻譯時不會跟著。取法同 LowImmunity。
        /// </summary>
        public string Prion;
        /// <summary>
        /// 老鼠的絕育：mod 自己的字（csv 的 info_status_neutered），不用遊戲的 husbandry_status_neutered：俄文的遊戲原字
        /// （Стерилизованное животное）比 3×1 老鼠寬，換成照性別的短字 [g:Стерилизован|Стерилизована]；其他語言照抄遊戲的原字。取法同 LowImmunity。
        /// </summary>
        public string Neutered;
        /// <summary>
        /// 鼠肉那段的前綴（`鼠肉 1340`）：餵老鼠的飼料分配器與動物籠的鼠肉那行（1.6.0 第 ④ 段，FeedRules.RatMeatLine），和「顯示朊病毒病」說明的例子。固定一份、不跟「前綴長短」換。
        /// </summary>
        public string RatMeat;
        /// <summary>
        /// 飼料（1.6.0 第 ④ 段）：今晚有動物吃不到時最上面那行橘字的原因：缺肉（肉食魚吃不到肉）、缺飼料、餵食至 0%
        /// （分配器有飼料、但「餵食至」滑桿是 0%，要改的是滑桿不是補飼料）。沒有前綴、長短一樣。不是機器今晚不會動的原因，不在 Reason 裡。
        /// </summary>
        public string NoMeat, NoFeed, FeedZero;
        /// <summary>
        /// 熱量那行的前綴：Meat＝只算肉的那行（只有肉食魚的缸、混養缸的第一行：`肉 300kcal (8天)`），
        /// Feed＝只算肉以外的那行（混養缸的第二行、只有植食魚的缸：`飼料 4700kcal (40天)`）。固定一份、不跟「前綴長短」換（WithLongPrefixes 不換），後面接半形空白。
        /// </summary>
        public string Meat, Feed;
        /// <summary>
        /// 音樂卡帶的狀態（1.8.0 第 ② 段），順序照 CassetteCondition（完好、受損、損壞）：遊戲的 item_cassette_pristine／_damaged／_corrupted
        /// 去掉前面的空白與括號（全形、半形）抄進 csv 的 info_cassette_*（繁中是繁中 mod 的譯文）；兩格寬一行約 12 個字母放不下的只有俄文的完好
        /// （в безупречном состоянии），照決定 429 的原則縮成短字。和免疫力低下一樣放 csv、不在執行時取遊戲的字：
        /// 要蓋過的那一個才放得進來，離線測試照遊戲的字串表比其他的。沒有前綴、長短一樣（WithLongPrefixes 不換）。
        /// </summary>
        public string[] CassetteConditions;
        /// <summary>
        /// 卡帶的「已有」（1.8.0 第 ② 段，Have one｜已有｜已有）：店裡有另一卷時寫的灰字。避開 owned／擁有（遊戲的「（未擁有）」指客人的東西）。
        /// 沒有前綴、長短一樣（WithLongPrefixes 不換）。
        /// </summary>
        public string HaveOne;
        /// <summary>
        /// 金屬錠純度的等級名稱，順序同 Rules.IngotPurityConstants（完美、極高、高、中等、低、極低）。
        /// 以遊戲字串表的 mech_condition_*_purity（遊戲提示框「[標籤] 金屬純度：高純度」那個名稱）為基礎，不加前綴，長短一樣。
        /// 西文只寫等級（High，不寫 High Purity）：框畫在金屬錠上，整句會伸出物品欄邊框。中文、日文照遊戲的字。
        /// </summary>
        public string[] IngotPurities;

        /// <summary>
        /// 進度那行：剩幾天。沒有另外的前綴，前綴的長短直接換這組字：短的不分單複數（英文 3d、中文 3天，_daysShort 是格式，{0}＝天數），
        /// 長的照各語言的文法分單複數（英文 1 day／3 days、中文 剩3天；Loc.Plural）。不用 public 欄位：離線測試用反射列 public 欄位比對長短。
        /// </summary>
        string _daysShort;
        bool _daysPlural;
        /// <summary>
        /// 長寫法的格式（{0}＝天數），照 LocPick.PluralSample 的格子放：建 Strings 時對 0、1、100～199 各向 Loc.Plural 取一次（不代入參數，
        /// 拿到的就是 csv 裡那個字形的原文）。字形只看「是不是 0、1」與個位、後兩位，這 102 格涵蓋全部的天數：
        /// 超過 DaysCached 天時查這裡再填數字，不必每輪每台機器都走 Loc.Plural（取語系、翻 mod 清單、配置參數陣列）。短的那份是 null。
        /// </summary>
        string[] _daysLong;
        /// <summary>剩 1～DaysCached 天的字，建 Strings 時先排好（DaysText 每輪對每台多格機器都叫，查表不配置記憶體）。</summary>
        string[] _days;
        const int DaysCached = 30;

        /// <summary>
        /// 同一種語言短前綴的那一份（放不下時整個資訊框換短的；拆兩行的前綴也用短的）。短的那份指向自己，長的指向複製來源。
        /// 不用 public 欄位（背後的 _short 是 private 欄位）：離線測試用反射列 Strings 的 public 欄位比對長短，這個不在比對裡。
        /// </summary>
        internal Strings Short => _short ?? this;
        Strings _short;

        /// <summary>上次建的那份（長的；短的是它的 Short）與建的時候的語言。</summary>
        static Strings _cached;
        static string _cachedCode;
        static bool _cachedZhHant, _cachedLongest;

        /// <summary>
        /// 目前語言、前綴長短（Settings.Prefix，預設長）的字串。localeCode 是遊戲的語系代碼，zhHantMod 是遊戲為中文而且繁中 mod 有跑，
        /// longest 是最長字串模式（GameState.Words 讀好傳進來；這裡不碰 Unity，離線測試也編這個檔）。
        /// 三個值和上次一樣就回傳存著的那份（只比較、不配置記憶體）；不一樣才從 Loc 重建。
        /// mod 的 csv 還沒讀到時（Loc.Ready 是 false，取到的會是 key 本身）照樣建來用，但不存，下次再建。
        /// </summary>
        internal static Strings For(string localeCode, bool zhHantMod, bool longest, PrefixStyle style = PrefixStyle.Long)
        {
            var s = _cached;
            if (s == null || zhHantMod != _cachedZhHant || longest != _cachedLongest || !string.Equals(localeCode, _cachedCode, StringComparison.Ordinal))
            {
                s = Build();
                if (Loc.Ready)
                {
                    _cached = s;
                    _cachedCode = localeCode;
                    _cachedZhHant = zhHantMod;
                    _cachedLongest = longest;
                }
            }
            return style == PrefixStyle.Short ? s.Short : s;
        }

        /// <summary>從 Loc 建短、長兩份，回傳長的（Short 是短的）。key 寫字面字串：tools/locale_check.py 靠它比對 csv。</summary>
        static Strings Build()
        {
            var s = new Strings
            {
                Output = Loc.Get("info_prefix_output_short"),
                Heat = Loc.Get("info_prefix_heat_short"),
                Uses = Loc.Get("info_prefix_uses_short"),
                Durability = Loc.Get("info_prefix_durability_short"),
                Filter = Loc.Get("info_prefix_filter_short"),
                Integrity = Loc.Get("info_prefix_integrity_short"),
                ReactorExplodes = Loc.Get("info_reactor_explodes"),
                Estimates = new[]
                {
                    Loc.Get("info_estimate_full"),
                    Loc.Get("info_estimate_almost_full"),
                    Loc.Get("info_estimate_over_half"),
                    Loc.Get("info_estimate_half"),
                    Loc.Get("info_estimate_under_half"),
                    Loc.Get("info_estimate_almost_empty"),
                    Loc.Get("info_estimate_empty"),
                },
                NoInput = Loc.Get("info_reason_no_input"),
                NoChip = Loc.Get("info_reason_no_chip"),
                NoCard = Loc.Get("info_reason_no_card"),
                NoSeed = Loc.Get("info_reason_no_seed"),
                NoDisk = Loc.Get("info_reason_no_disk"),
                NoWater = Loc.Get("info_reason_no_water"),
                NoContainer = Loc.Get("info_reason_no_container"),
                OutputFull = Loc.Get("info_reason_output_full"),
                MaxPurity = Loc.Get("info_reason_max_purity"),
                NoModule = Loc.Get("info_reason_no_module"),
                Blocked = Loc.Get("info_reason_blocked"),
                NoPower = Loc.Get("info_reason_no_power"),
                NoRecipe = Loc.Get("info_reason_no_recipe"),
                NoFilter = Loc.Get("info_reason_no_filter"),
                MineralLow = Loc.Get("info_mineral_low"),
                MineralHigh = Loc.Get("info_mineral_high"),
                ModulePerformance = Loc.Get("info_prefix_performance"),
                ModuleEfficiency = Loc.Get("info_prefix_efficiency"),
                ModuleQuality = Loc.Get("info_prefix_quality"),
                ModuleEffects = new[]
                {
                    Loc.Get("info_module_effect_premium"),
                    Loc.Get("info_module_effect_inferior"),
                    Loc.Get("info_module_effect_receiver"),
                    Loc.Get("info_module_effect_top_mount"),
                    Loc.Get("info_module_effect_side_mount"),
                    Loc.Get("info_module_effect_overvolted"),
                    Loc.Get("info_module_effect_degrading"),
                    Loc.Get("info_module_effect_learning_algorithm"),
                    Loc.Get("info_module_effect_negative_feedback"),
                },
                SpecialModules = new[]
                {
                    Loc.Get("info_special_module_nutrifruit"),
                    Loc.Get("info_special_module_dream_cap"),
                    Loc.Get("info_special_module_kotton_loom"),
                    Loc.Get("info_special_module_nightmare_cap"),
                    Loc.Get("info_special_module_fillerweed"),
                    Loc.Get("info_special_module_hydroreed"),
                    Loc.Get("info_special_module_smuggler"),
                    Loc.Get("info_special_module_solvent"),
                    Loc.Get("info_special_module_stabilizer"),
                    Loc.Get("info_special_module_positive"),
                    Loc.Get("info_special_module_negative"),
                    Loc.Get("info_special_module_precision"),
                    Loc.Get("info_special_module_metal"),
                    Loc.Get("info_special_module_cnc"),
                    Loc.Get("info_special_module_melee"),
                    Loc.Get("info_special_module_transmitter"),
                    Loc.Get("info_special_module_blast"),
                    Loc.Get("info_special_module_junk"),
                    Loc.Get("info_special_module_chem"),
                },
                BerrySmall = Loc.Get("info_berry_small"),
                BerryNormal = Loc.Get("info_berry_normal"),
                BerryUnderripe = Loc.Get("info_berry_underripe"),
                BerryOverripe = Loc.Get("info_berry_overripe"),
                BerryMoldy = Loc.Get("info_berry_moldy"),
                Hp = Loc.Get("info_prefix_hp"),
                Genes = new[]
                {
                    Loc.Get("info_gene_growth"),
                    Loc.Get("info_gene_litter"),
                    Loc.Get("info_gene_immunity"),
                    Loc.Get("info_gene_max_health"),
                    Loc.Get("info_gene_longevity"),
                    Loc.Get("info_gene_hunger"),
                    Loc.Get("info_gene_fertility"),
                },
                LowDurability = Loc.Get("info_reason_low_durability"),
                LowImmunity = Loc.Get("info_status_low_immunity"),
                Prion = Loc.Get("info_status_prion"),
                Neutered = Loc.Get("info_status_neutered"),
                RatMeat = Loc.Get("info_prefix_rat_meat"),
                NoMeat = Loc.Get("info_reason_no_meat"),
                NoFeed = Loc.Get("info_reason_no_feed"),
                FeedZero = Loc.Get("info_reason_feed_zero"),
                Meat = Loc.Get("info_prefix_meat"),
                Feed = Loc.Get("info_prefix_feed"),
                CassetteConditions = new[]
                {
                    Loc.Get("info_cassette_pristine"),
                    Loc.Get("info_cassette_damaged"),
                    Loc.Get("info_cassette_corrupted"),
                },
                HaveOne = Loc.Get("info_cassette_have_one"),
                IngotPurities = new[]
                {
                    Loc.Get("info_ingot_perfect"),
                    Loc.Get("info_ingot_very_high"),
                    Loc.Get("info_ingot_high"),
                    Loc.Get("info_ingot_fair"),
                    Loc.Get("info_ingot_low"),
                    Loc.Get("info_ingot_very_low"),
                },
                _daysShort = Loc.Get("info_days_short"),
            };
            s.FillDays();
            return s.WithLongPrefixes();
        }

        /// <summary>
        /// 複製一份、換掉六個前綴（成品、熱度、使用次數、耐久度、濾材、反應爐的完好度；電的前綴拿掉）與剩幾天的寫法
        /// （其他字串、陣列共用：都不會被改）；複製出來的記住短的那份（Short）。
        /// 剩幾天的表要另外建一份：複製來的還是短的那張。
        /// </summary>
        Strings WithLongPrefixes()
        {
            var s = (Strings)MemberwiseClone();
            s._short = this;
            s.Output = Loc.Get("info_prefix_output_long");
            s.Heat = Loc.Get("info_prefix_heat_long");
            s.Uses = Loc.Get("info_prefix_uses_long");
            s.Durability = Loc.Get("info_prefix_durability_long");
            s.Filter = Loc.Get("info_prefix_filter_long");
            s.Integrity = Loc.Get("info_prefix_integrity_long");
            s._daysPlural = true;
            s._daysLong = new string[LocPick.PluralSamples];
            s._daysLong[0] = Loc.Plural("info_days_long", 0);
            s._daysLong[1] = Loc.Plural("info_days_long", 1);
            for (int n = 100; n < LocPick.PluralSamples; n++) s._daysLong[n] = Loc.Plural("info_days_long", n);
            s.FillDays();
            return s;
        }

        /// <summary>剩 1～DaysCached 天先排好（用建的時候取好的格式，和更多天的走同一條路）。</summary>
        void FillDays()
        {
            _days = new string[DaysCached + 1];
            for (int d = 1; d <= DaysCached; d++) _days[d] = FormatDays(d);
        }

        /// <summary>進度那行的字：剩幾天（Rules.DaysLeft 算的，≥ 1）。常見的天數查表；更多天的現場排（和 1.1.0 一樣每次配置一個字串，不碰 Loc）。</summary>
        internal string DaysText(long days) => days >= 1 && days <= DaysCached ? _days[days] : FormatDays(days);

        /// <summary>
        /// 剩幾天的字。數字用不受語系影響的格式先轉好再代入（英文介面只能用遊戲字型有的字）。
        /// 長的照天數挑單複數：用 LocPick.PluralSample 換成字形一樣的代表數字，查建的時候取好的格式（超過 int 的天數也一樣）。
        /// 格式寫壞時（翻譯打錯）LocPick.Format 回傳原字串，不讓讀物品出錯。
        /// </summary>
        string FormatDays(long days)
        {
            string n = days.ToString(CultureInfo.InvariantCulture);
            string format = _daysPlural ? _daysLong[LocPick.PluralSample(days)] : _daysShort;
            return LocPick.Format(format, new object[] { n });
        }

        /// <summary>
        /// 負的電力收支後面括號裡的還撐幾天（Rules.NetWithNights）：一律用剩幾天的短字（info_days_short：英文 10d、中文 10天），
        /// 不跟著前綴長短換、不分單複數，8 種語言都用現成的字。超過 99 晚（Rules.NightsCap）填「99+」。
        /// 數字用不受語系影響的格式（同 FormatDays）。每次配置幾個小物件（數字的字串、Format 的參數陣列與結果；只有按住鍵、收支是負的機器才叫，同一輪排版的 Key 配置得更多），不碰 Loc。
        /// </summary>
        internal string NightsText(int nights)
        {
            string n = nights >= Rules.NightsCap ? "99+" : nights.ToString(CultureInfo.InvariantCulture);
            return LocPick.Format(_daysShort, new object[] { n });
        }

        /// <summary>原因的字；None 回 null（不畫那行）。</summary>
        internal string ReasonText(Reason r) => r switch
        {
            Reason.NoInput => NoInput,
            Reason.NoChip => NoChip,
            Reason.NoCard => NoCard,
            Reason.NoSeed => NoSeed,
            Reason.NoDisk => NoDisk,
            Reason.NoWater => NoWater,
            Reason.NoContainer => NoContainer,
            Reason.OutputFull => OutputFull,
            Reason.MaxPurity => MaxPurity,
            Reason.NoModule => NoModule,
            Reason.Blocked => Blocked,
            Reason.NoPower => NoPower,
            Reason.NoRecipe => NoRecipe,
            _ => null,
        };
    }
}
