using System;
using System.Collections.Generic;
using System.Globalization;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 資訊框上 mod 自己的字。1.2.0 起字都在 mod 的 Localization\*.csv（key 是 info_ 開頭的那幾組），由 Loc 照遊戲語言挑：
    /// en、zh（簡中）與之後補的語言用遊戲的查法，遊戲是中文而且繁中 mod 有跑時用手寫的 zh-Hant.csv，沒有那個語言的 csv 時用英文。
    /// 數字、單位（ml、L、kJ、%）與水質範圍各語言共用，在 Rules。
    /// 中文的用詞照遊戲的字串表（繁體照繁中 mod 的用詞）：芯片／晶片、钥匙卡／鑰匙卡、数据盘／資料碟、种子／種子、容器、模组／模組、无法开始／無法開始。
    /// 成品數的前綴（成品／成、Output／Out）是使用者定的，簡中、繁中同字。繁中字串本身沒有簡體字，繁中 mod 的轉換會直接跳過。
    ///
    /// 資訊框顯示中每 0.25 秒重算一次（Runner），每次都要一份 Strings：所以不是每次向 Loc 取字，而是**換語言時才建一次、存起來**（For）。
    /// 語言沒變時 For 只比三個值（語系代碼、繁中 mod 有沒有跑、最長字串模式），不配置記憶體。
    /// 每次建兩份：短前綴的一份，和複製它、只換長前綴與「N天」寫法的一份（WithLongPrefixes）；長的那份的 Short 指向短的。
    /// 建好的是那個語言的完整快照：「N天」的長寫法連格式也先取好（DayWords），之後不再碰 Loc，切語言也不會變。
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
        /// <summary>
        /// 機器的電那行選 % 時的前綴（1.14.0，「電力 41%」、短「電 41%」；英文 Pwr／E）：不寫的話和同一框的純度「98.5%」分不出來。
        /// 字是決定 189 拿掉的 info_prefix_power_short／_long（git 683913c5 之前），選 kJ 時照決定 189 不用。跟著「前綴長短」換（WithLongPrefixes），
        /// 放不下時照決定 48 換短、拆兩行。不在 cfg_prefix_tip 的對照裡（同反應爐的完好度）。
        /// </summary>
        public string Power;
        /// <summary>
        /// 報廢機器還沒拆的零件那行的前綴（長的 零件／Parts，短的 件／P）。跟著「前綴長短」換（WithLongPrefixes），
        /// 一格寬放不下時照決定 48 換短、拆兩行（報廢機器很大，照理用不到）。不在 cfg_prefix_tip 的對照裡（同反應爐的完好度）。
        /// </summary>
        public string Parts;
        /// <summary>
        /// 報廢機器哪一處還沒打開（RuinedRules.SealedText）：整台沒打開過、內部還封著、暗格還封著。「內部」「暗格」照遊戲視窗的區名
        /// （ui_rm_section_internal／cache）。淡藍、沒有前綴、長短一樣（WithLongPrefixes 不換）。
        /// </summary>
        public string RuinedUnopened, RuinedInternalSealed, RuinedCacheSealed;
        /// <summary>
        /// 報廢機器上鎖的刷卡器要哪張卡，順序照 RuinedCard（服務、工程、醫療、治安、指揮、研發、補給、認不得的）：
        /// 中文是部門＋卡（工程卡），英文與其他 6 種語言是卡面印的縮寫＋各語言遊戲卡名的「卡」（ENG Card）；認不得的 LOCK_ID 寫通用的鑰匙卡
        /// （中文照遊戲的 mech_rm_keycard_generic）。淡藍、沒有前綴、長短一樣（WithLongPrefixes 不換）。
        /// </summary>
        public string[] RuinedCards;
        /// <summary>
        /// 壓塊機裡的壓塊那行的材料短名，順序照 CompactorMaterial（廢金屬、垃圾、電子、螺絲、線、耗材）：
        /// 遊戲的材料名太長的（電子元件（普通）、3D列印耗材）縮短，後面接「件數/塊數×20」。沒有前綴、長短一樣（WithLongPrefixes 不換）。
        /// </summary>
        public string[] CompactorMaterials;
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
        /// <summary>
        /// 彈藥復裝機開不了新的一發時缺哪一樣：缺彈頭、缺火藥、缺彈殼、缺底火（照遊戲的物品名，和缺料、缺種子同一種寫法；英文單數 No projectile…）。
        /// </summary>
        public string NoProjectile, NoPowder, NoCasing, NoPrimer;
        /// <summary>再包裝機旁邊沒有碰到的自己的贓物：沒有贓物／No stolen items（遊戲說明的 adjacent stolen items）。</summary>
        public string NoStolen;
        /// <summary>
        /// 「充能」前綴（Rules.ChargeLine）：模組編程器「充能 3/6」、心智重編程器「充能 3」、超科技渦輪增壓器「充能 2」共用。
        /// 長的照遊戲提示框的詞（充能、Charge、Ladung、Cargas、Charges、チャージ、Ładunek、Заряд），短的一個字或縮寫（充、Chg）。
        /// 跟著「前綴長短」換（WithLongPrefixes），放不下時照決定 48 換短、拆兩行。不在 cfg_prefix_tip 的對照裡（同反應爐的完好度）。
        /// 決定 590 的清洗前綴（Cleaning，info_prefix_cleaning_*）決定 610 拿掉：清洗那行改成整行一組字（CleaningDaysText）。
        /// </summary>
        public string Charge;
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
        /// 還沒開始發酵的酒瓶：一顆螢光莓都沒有（缺莓／No berry，橘字原因；缺水沿用 NoWater）、什麼都不缺（可釀／Ready，綠字）。
        /// 酒瓶一格寬，中字約放得下 3 個字。沒有前綴、長短一樣（WithLongPrefixes 不換）。
        /// </summary>
        public string WineNoBerry, WineReady;
        /// <summary>
        /// 發酵中的酒的等級：遊戲等級名稱（mech_condition_wine_*）的短詞，順序照 Rules.WineGradeIndex（瓊漿、臻品、量產、手工、劣釀、難喝）；
        /// 用合成酵母釀的寫 WineFake（假酒）。酒瓶一格寬、不換行，字寬照印表機晶片的上限（tools/chip_widths.py 的酒的等級那組）。
        /// 沒有前綴、長短一樣（WithLongPrefixes 不換）。
        /// </summary>
        public string[] WineGrades;
        public string WineFake;
        /// <summary>
        /// 動物的健康值那段的前綴（1.6.0 第 ② 段）：`HP 45%`。固定一份、不跟「前綴長短」換（和模組加成一樣，WithLongPrefixes 不換）；
        /// 英文、簡中、繁中都是 HP。和狀態併成一行，不拆兩行（FishRules.Lines 用沒有前綴的行）。
        /// </summary>
        public string Hp;
        /// <summary>
        /// 老鼠的七個基因的縮寫（1.6.0 第 ③ 段，順序照 RatGene：長 仔 免 健 壽 餓 繁、G L I MH Lg Hu F）：基因那行「長1.12」緊接數字，
        /// 設定視窗「顯示哪些基因」子清單每一行括號裡也是這幾個字（1.13.0 起，以前是七個小按鈕上的字）。沒有前綴、長短一樣（WithLongPrefixes 不換）。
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
        /// 印表機晶片的短名（1.11.0 第二段），順序照 FirearmRules.ChipIds（36 種；.22 手槍兩種晶片都是 info_chip_pistol）：
        /// 英、簡中、繁中是決定 645 的表，其他語言從英文短名縮、照各語言遊戲的用詞。淡藍、沒有前綴、長短一樣（WithLongPrefixes 不換）。
        /// </summary>
        public string[] Chips;
        /// <summary>
        /// 彈藥零件的晶片的字：彈頭（下一行接子彈代碼）、彈殼（下一行接口徑）、底火。英文 Proj／Case／Primer。淡藍、沒有前綴、長短一樣。
        /// </summary>
        public string ChipProjectile, ChipCasing, ChipPrimer;
        /// <summary>
        /// 晶片的「已有」（審查後另開的 key info_chip_have_one）：簡中、繁中和卡帶的 HaveOne 同一個字（已有）；英文與其他語言用一格放得下、
        /// 意思是「已經有了」的短字（英文 Have（卡帶照舊 Have one）、日文「同種有」（卡帶的「同曲あり」是同一首曲子）、法文「Déjà」……；
        /// 照遊戲字型量放得進一格，tools/chip_widths.py）。
        /// 沒有前綴、長短一樣（WithLongPrefixes 不換）。
        /// </summary>
        public string ChipHaveOne;
        /// <summary>
        /// 槍的六項的前綴，順序照 GunStat：短的一份是一個字（火 風 靠 後 工 準；英文 FP ST RL RC ER AC），長的一份是兩個字的短詞
        /// （取代遊戲全名：繁中 火力 風格 可靠 後坐 工學 精準、英文 Fire Style Rel Recoil Ergo Acc；遊戲 mech_gun_* 的詞裡取幾個字，
        /// 最好含短前綴那個字；csv 的 info_gun_stat_*_long）。跟著「前綴長短」換（WithLongPrefixes）；槍械模組的加減決定 685 起也跟著（長的「風格+精準+」）。
        /// </summary>
        public string[] GunStats;
        /// <summary>槍的大小那行的前綴（遊戲的 mech_gun_size「大小」「Size」）。長短一樣（Claude 定的：遊戲沒有短的，WithLongPrefixes 不換）。</summary>
        public string GunSize;
        /// <summary>
        /// 槍的狀態，順序照 FirearmRules.ConditionIds（全新、極佳、良好、一般、較差）：照抄遊戲的 mech_condition_equip_*（繁中是繁中 mod 的譯文）。
        /// 沒有前綴、長短一樣（WithLongPrefixes 不換）。
        /// </summary>
        public string[] GunConditions;
        /// <summary>
        /// 消音那行：正式的「消音器」、簡易的「簡易消音器」（照抄遊戲的 item_silencer_name、item_silencer_makeshift_name，和槍匠訂單條件的字一樣）。
        /// 沒有前綴、長短一樣（WithLongPrefixes 不換）。
        /// </summary>
        public string Suppressor, MakeshiftSuppressor;
        /// <summary>
        /// 液體的短名（1.12.0），順序照 Rules.LiquidIds（遊戲 Liquid.Liquids 的 41 種；csv 的 info_liquid_&lt;識別值&gt;）：
        /// 上限一格寬（中字級 14.65，照遊戲字型量，tools/chip_widths.py），放得下照遊戲的名稱、放不下取關鍵詞或縮寫。英、簡中、繁中是決定 714 的表，
        /// 其他語言照同樣的原則、各語言遊戲的用詞。沒有前綴、長短一樣（WithLongPrefixes 不換）。查法在 LiquidName（換語言時才建，畫的時候只查表）。
        /// </summary>
        public string[] Liquids;
        /// <summary>
        /// 水的等級的短名（1.14.0），順序照 Rules.WaterPurities（純水、優質水、基礎水、幽靈水、鐵鏽水、溝渠水；csv 的 info_liquid_grade_*）：
        /// 主要成分是水、「顯示水的等級」開著時代替「水」（Rules.LiquidNameText）。英文 Pure／HQ／BaseW／Ghost／Rust／Gutter（基礎水不寫 Base：鹼的短名是 Base），
        /// 中文是遊戲的全名，其他語言照決定 714 的原則（放得下一格寬照遊戲的名稱、放不下取關鍵詞，不和同語言的 info_liquid_* 撞）。沒有前綴、長短一樣。
        /// </summary>
        public string[] WaterGrades;
        /// <summary>
        /// 「模組的字」選縮寫時（1.14.0）：加成的名稱的縮寫（ModuleAbbrs：性能、效率、品質，英文 Pe／Ef／Qu）與九種效果的縮寫
        /// （ModuleEffectAbbrs，順序照 ModuleRules.EffectIds；英文 Pr、In、Re、TM、SM、Ov、De、Le、NF）。csv 的 info_module_abbr_*。同一個語言 12 個都不一樣。
        /// 不跟「前綴長短」換（WithLongPrefixes 不換）。
        /// </summary>
        public string[] ModuleAbbrs, ModuleEffectAbbrs;
        /// <summary>
        /// 違禁品那行的前綴（1.12.0）：短的一個字母或一個字（C、禁），長的是遊戲 contraband 一詞的縮寫（Contra、違禁）。
        /// 跟著「前綴長短」換（WithLongPrefixes），一格寬放不下時照決定 48 換短、拆兩行（和熱度一樣）。不在 cfg_prefix_tip 的對照裡（同反應爐的完好度）。
        /// csv 的 key 是 info_contraband_short／_long（不是 info_prefix_ 開頭：tools/chip_widths.py 照 key 開頭把違禁品的字分成一組量）。
        /// </summary>
        public string Contraband;
        /// <summary>
        /// 違禁品的四個等級，順序照 Rules.ContrabandLevelIds（低、中、高、極高）：各語言遊戲 mech_contraband_* 的等級詞取一個字或縮寫
        /// （低／中／高／極；英文 Low／Mid／High／Crit）。拆兩行時是自己一行，每個都要放得下一格寬（tools/chip_widths.py）。沒有長短（WithLongPrefixes 不換）。
        /// </summary>
        public string[] ContrabandLevels;
        /// <summary>
        /// 違禁品那行整行的字（「前綴 等級」四級，照這一份的前綴長短；Rules.ContrabandLine 直接拿，不每 0.25 秒插值）：Build 與 WithLongPrefixes 換語言時組好。
        /// 不用 public 欄位：離線測試用反射列 public 欄位比對長短，這個是跟著前綴組出來的字，比前綴（Contraband）就夠了。
        /// </summary>
        string[] _contrabandTexts;

        /// <summary>違禁品那行整行的字（level 1～4；呼叫端先看過範圍）。</summary>
        internal string ContrabandText(int level) => _contrabandTexts[level - 1];

        /// <summary>照這一份的前綴（Contraband）把四級組成整行的字。</summary>
        string[] JoinContraband()
        {
            var t = new string[ContrabandLevels.Length];
            for (int i = 0; i < t.Length; i++) t[i] = Contraband + " " + ContrabandLevels[i];
            return t;
        }
        /// <summary>
        /// 密碼解序器晶片是哪一種（1.12.0），順序照 ModuleRules.CryptoChipIds（指揮、治安、醫療、工程、補給、服務）：
        /// 遊戲名稱括號裡的部門名，放不下一格的縮寫（英文 Cmd、Sec、Med、Eng、Sup、Svc）。沒有前綴、長短一樣（WithLongPrefixes 不換）。
        /// </summary>
        public string[] CryptoChips;

        /// <summary>
        /// 進度那行：剩幾天。沒有另外的前綴，前綴的長短直接換這組字：短的不分單複數（英文 3d、中文 3天，_daysShort 是格式，{0}＝天數），
        /// 長的照各語言的文法分單複數（英文 1 day／3 days、中文 剩3天；Loc.Plural）。不用 public 欄位：離線測試用反射列 public 欄位比對長短。
        /// _daysShort 另外留著給負的收支後面的還撐幾天（NightsText：一律短的）。
        /// </summary>
        string _daysShort;
        DayWords _days;
        /// <summary>
        /// 彈藥復裝機的彈藥天數、清洗天數：整行一組字，前綴的長短直接換這組字（和剩幾天一樣）：
        /// 短的 info_ammo_days_short／info_cleaning_days_short（英文 Ammo 2d、Clean 3d），長的照單複數（英文 Ammo 2 days、Cleaning 3 days；中文、日文長短一樣：彈藥2天）。
        /// </summary>
        DayWords _ammoDays, _cleaningDays;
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
                Power = Loc.Get("info_prefix_power_short"),
                Parts = Loc.Get("info_prefix_parts_short"),
                RuinedUnopened = Loc.Get("info_ruined_unopened"),
                RuinedInternalSealed = Loc.Get("info_ruined_internal_sealed"),
                RuinedCacheSealed = Loc.Get("info_ruined_cache_sealed"),
                RuinedCards = new[]
                {
                    Loc.Get("info_ruined_card_ser"),
                    Loc.Get("info_ruined_card_eng"),
                    Loc.Get("info_ruined_card_med"),
                    Loc.Get("info_ruined_card_sec"),
                    Loc.Get("info_ruined_card_cmd"),
                    Loc.Get("info_ruined_card_rsc"),
                    Loc.Get("info_ruined_card_sup"),
                    Loc.Get("info_ruined_card_generic"),
                },
                CompactorMaterials = new[]
                {
                    Loc.Get("info_compactor_scrap"),
                    Loc.Get("info_compactor_junk"),
                    Loc.Get("info_compactor_electronic"),
                    Loc.Get("info_compactor_screws"),
                    Loc.Get("info_compactor_wire"),
                    Loc.Get("info_compactor_filament"),
                },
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
                NoProjectile = Loc.Get("info_reason_no_projectile"),
                NoPowder = Loc.Get("info_reason_no_powder"),
                NoCasing = Loc.Get("info_reason_no_casing"),
                NoPrimer = Loc.Get("info_reason_no_primer"),
                NoStolen = Loc.Get("info_reason_no_stolen"),
                Charge = Loc.Get("info_prefix_charge_short"),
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
                WineNoBerry = Loc.Get("info_wine_no_berry"),
                WineReady = Loc.Get("info_wine_ready"),
                WineGrades = new[]
                {
                    Loc.Get("info_wine_grade_master"),
                    Loc.Get("info_wine_grade_reserve"),
                    Loc.Get("info_wine_grade_production"),
                    Loc.Get("info_wine_grade_homebrew"),
                    Loc.Get("info_wine_grade_bucket"),
                    Loc.Get("info_wine_grade_undrinkable"),
                },
                WineFake = Loc.Get("info_wine_grade_fake"),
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
                // 印表機晶片的短名：順序照 FirearmRules.ChipIds，.22 手槍一次 1 把與 2 把共用 info_chip_pistol（2 把的另外接「×2」）
                Chips = new[]
                {
                    Loc.Get("info_chip_pistol"),
                    Loc.Get("info_chip_pistol"),
                    Loc.Get("info_chip_makeshift_rds"),
                    Loc.Get("info_chip_toy_laser"),
                    Loc.Get("info_chip_small_bottle"),
                    Loc.Get("info_chip_springs"),
                    Loc.Get("info_chip_beer_bottle"),
                    Loc.Get("info_chip_wine_bottle"),
                    Loc.Get("info_chip_rds"),
                    Loc.Get("info_chip_laser_sight"),
                    Loc.Get("info_chip_silencer"),
                    Loc.Get("info_chip_db_stock"),
                    Loc.Get("info_chip_db_grip"),
                    Loc.Get("info_chip_foregrip"),
                    Loc.Get("info_chip_compact_scope"),
                    Loc.Get("info_chip_variable_scope"),
                    Loc.Get("info_chip_reflex"),
                    Loc.Get("info_chip_barrel"),
                    Loc.Get("info_chip_22_mag"),
                    Loc.Get("info_chip_22_mag_ext"),
                    Loc.Get("info_chip_22_mag_high"),
                    Loc.Get("info_chip_10_mag"),
                    Loc.Get("info_chip_10_mag_ext"),
                    Loc.Get("info_chip_10_mag_high"),
                    Loc.Get("info_chip_nestfire"),
                    Loc.Get("info_chip_ironcraft"),
                    Loc.Get("info_chip_stinger"),
                    Loc.Get("info_chip_decker"),
                    Loc.Get("info_chip_gun_part"),
                    Loc.Get("info_chip_shotgun"),
                    Loc.Get("info_chip_box_cutter"),
                    Loc.Get("info_chip_kitchen_knife"),
                    Loc.Get("info_chip_hatchet"),
                    Loc.Get("info_chip_cleaver"),
                    Loc.Get("info_chip_combat_knife"),
                    Loc.Get("info_chip_machete"),
                },
                ChipProjectile = Loc.Get("info_chip_projectile"),
                ChipCasing = Loc.Get("info_chip_casing"),
                ChipPrimer = Loc.Get("info_chip_primer"),
                ChipHaveOne = Loc.Get("info_chip_have_one"),
                GunStats = new[]
                {
                    Loc.Get("info_gun_stat_firepower_short"),
                    Loc.Get("info_gun_stat_style_short"),
                    Loc.Get("info_gun_stat_reliability_short"),
                    Loc.Get("info_gun_stat_recoil_short"),
                    Loc.Get("info_gun_stat_ergonomics_short"),
                    Loc.Get("info_gun_stat_accuracy_short"),
                },
                GunSize = Loc.Get("info_prefix_gun_size"),
                GunConditions = new[]
                {
                    Loc.Get("info_gun_condition_new"),
                    Loc.Get("info_gun_condition_excellent"),
                    Loc.Get("info_gun_condition_good"),
                    Loc.Get("info_gun_condition_fair"),
                    Loc.Get("info_gun_condition_poor"),
                },
                Suppressor = Loc.Get("info_gun_suppressor"),
                MakeshiftSuppressor = Loc.Get("info_gun_suppressor_makeshift"),
                // 液體的短名：順序照 Rules.LiquidIds
                Liquids = new[]
                {
                    Loc.Get("info_liquid_water"),
                    Loc.Get("info_liquid_heavy_metal"),
                    Loc.Get("info_liquid_organic_waste"),
                    Loc.Get("info_liquid_microplastic"),
                    Loc.Get("info_liquid_microbe"),
                    Loc.Get("info_liquid_chemical_contaminant"),
                    Loc.Get("info_liquid_physical_contaminant"),
                    Loc.Get("info_liquid_mineral"),
                    Loc.Get("info_liquid_dream_cap_mush"),
                    Loc.Get("info_liquid_dream_cap_extract"),
                    Loc.Get("info_liquid_plant_matter"),
                    Loc.Get("info_liquid_alcohol"),
                    Loc.Get("info_liquid_caffeine"),
                    Loc.Get("info_liquid_protein"),
                    Loc.Get("info_liquid_fat"),
                    Loc.Get("info_liquid_starch"),
                    Loc.Get("info_liquid_sugar"),
                    Loc.Get("info_liquid_coffee_mush"),
                    Loc.Get("info_liquid_contraceptive"),
                    Loc.Get("info_liquid_zyanide"),
                    Loc.Get("info_liquid_nightmare_extract"),
                    Loc.Get("info_liquid_nightmare_cap_mush"),
                    Loc.Get("info_liquid_chlorine"),
                    Loc.Get("info_liquid_synaprest"),
                    Loc.Get("info_liquid_fanta"),
                    Loc.Get("info_liquid_methylol"),
                    Loc.Get("info_liquid_reducing_agent"),
                    Loc.Get("info_liquid_acid"),
                    Loc.Get("info_liquid_base"),
                    Loc.Get("info_liquid_stabilizing_agent"),
                    Loc.Get("info_liquid_debris"),
                    Loc.Get("info_liquid_lipobond_agent"),
                    Loc.Get("info_liquid_livestock_steroid"),
                    Loc.Get("info_liquid_livestock_immunity"),
                    Loc.Get("info_liquid_wine_extract"),
                    Loc.Get("info_liquid_nomore"),
                    Loc.Get("info_liquid_char"),
                    Loc.Get("info_liquid_saltpeter"),
                    Loc.Get("info_liquid_catalytic_culture"),
                    Loc.Get("info_liquid_sulfur"),
                    Loc.Get("info_liquid_black_powder"),
                },
                // 水的等級，順序照 Rules.WaterPurities
                WaterGrades = new[]
                {
                    Loc.Get("info_liquid_grade_pure_water"),
                    Loc.Get("info_liquid_grade_high_quality_water"),
                    Loc.Get("info_liquid_grade_basewater"),
                    Loc.Get("info_liquid_grade_ghostwater"),
                    Loc.Get("info_liquid_grade_rustwater"),
                    Loc.Get("info_liquid_grade_gutterflow"),
                },
                // 模組的縮寫：三項加成、九種效果（順序照 ModuleRules.EffectIds）
                ModuleAbbrs = new[]
                {
                    Loc.Get("info_module_abbr_performance"),
                    Loc.Get("info_module_abbr_efficiency"),
                    Loc.Get("info_module_abbr_quality"),
                },
                ModuleEffectAbbrs = new[]
                {
                    Loc.Get("info_module_abbr_premium"),
                    Loc.Get("info_module_abbr_inferior"),
                    Loc.Get("info_module_abbr_receiver"),
                    Loc.Get("info_module_abbr_top_mount"),
                    Loc.Get("info_module_abbr_side_mount"),
                    Loc.Get("info_module_abbr_overvolted"),
                    Loc.Get("info_module_abbr_degrading"),
                    Loc.Get("info_module_abbr_learning_algorithm"),
                    Loc.Get("info_module_abbr_negative_feedback"),
                },
                // 違禁品：前綴（短的這份）與四個等級，順序照 Rules.ContrabandLevelIds
                Contraband = Loc.Get("info_contraband_short"),
                ContrabandLevels = new[]
                {
                    Loc.Get("info_contraband_low"),
                    Loc.Get("info_contraband_mid"),
                    Loc.Get("info_contraband_high"),
                    Loc.Get("info_contraband_critical"),
                },
                // 密碼解序器晶片：順序照 ModuleRules.CryptoChipIds
                CryptoChips = new[]
                {
                    Loc.Get("info_crypto_chip_cmd"),
                    Loc.Get("info_crypto_chip_sec"),
                    Loc.Get("info_crypto_chip_med"),
                    Loc.Get("info_crypto_chip_eng"),
                    Loc.Get("info_crypto_chip_sup"),
                    Loc.Get("info_crypto_chip_ser"),
                },
                _daysShort = Loc.Get("info_days_short"),
            };
            s._days = DayWords.Short(s._daysShort);
            s._contrabandTexts = s.JoinContraband();
            s._ammoDays = DayWords.Short(Loc.Get("info_ammo_days_short"));
            s._cleaningDays = DayWords.Short(Loc.Get("info_cleaning_days_short"));
            return s.WithLongPrefixes();
        }

        /// <summary>
        /// 複製一份、換掉十個前綴（成品、熱度、使用次數、耐久度、濾材、反應爐的完好度、報廢機器的零件、充能、違禁品（1.12.0）、
        /// 機器選 % 時的電（1.14.0，拿掉、選 kJ 時不用））、
        /// 槍的六項的前綴（GunStats，1.11.0 第二段）與「N天」的三組寫法
        /// （剩幾天、彈藥復裝機的彈藥與清洗；其他字串、陣列共用：都不會被改）；複製出來的記住短的那份（Short）。
        /// 「N天」的表要另外建：複製來的還是短的那幾張。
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
            s.Power = Loc.Get("info_prefix_power_long");
            s.Parts = Loc.Get("info_prefix_parts_long");
            s.Charge = Loc.Get("info_prefix_charge_long");
            s.Contraband = Loc.Get("info_contraband_long");
            s._contrabandTexts = s.JoinContraband();
            // 槍的六項：長的是兩個字的短詞。陣列另外建一份（短的那份的陣列不能改）
            s.GunStats = new[]
            {
                Loc.Get("info_gun_stat_firepower_long"),
                Loc.Get("info_gun_stat_style_long"),
                Loc.Get("info_gun_stat_reliability_long"),
                Loc.Get("info_gun_stat_recoil_long"),
                Loc.Get("info_gun_stat_ergonomics_long"),
                Loc.Get("info_gun_stat_accuracy_long"),
            };
            // 量字的 lambda 只在建的時候（換語言）配置；key 寫字面字串（tools/locale_check.py 靠它比對 csv）
            s._days = DayWords.Long(n => Loc.Plural("info_days_long", n));
            s._ammoDays = DayWords.Long(n => Loc.Plural("info_ammo_days_long", n));
            s._cleaningDays = DayWords.Long(n => Loc.Plural("info_cleaning_days_long", n));
            return s;
        }

        /// <summary>進度那行的字：剩幾天（Rules.DaysLeft 算的，≥ 1）。常見的天數查表；更多天的現場排（和 1.1.0 一樣每次配置一個字串，不碰 Loc）。</summary>
        internal string DaysText(long days) => _days.Text(days);

        /// <summary>
        /// 彈藥復裝機的彈藥天數那行的字（Rules.AmmoDaysLine）：「彈藥2天」「Ammo 2 days」（短「Ammo 2d」）。
        /// 天數到 MachineLogic.AmmoDaysCap（模擬到超過 99 天就停）時寫「99+」（照負的收支的還撐幾天，NightsText）。
        /// </summary>
        internal string AmmoDaysText(long days) => _ammoDays.Capped(days, MachineLogic.AmmoDaysCap);

        /// <summary>彈藥復裝機的清洗天數那行的字（Rules.CleaningLine）：「清洗3天」「Cleaning 3 days」（短「Clean 3d」），99+ 同 AmmoDaysText。</summary>
        internal string CleaningDaysText(long days) => _cleaningDays.Capped(days, MachineLogic.AmmoDaysCap);

        /// <summary>
        /// 一組「N天」的字（剩幾天、彈藥復裝機的彈藥與清洗天數）：短的是一個格式、不分單複數；長的照各語言的文法分單複數。
        /// 長的格式照 LocPick.PluralSample 的格子放：建的時候對 0、1、100～199 各取一次（不代入參數，拿到的就是 csv 裡那個字形的原文）。
        /// 字形只看「是不是 0、1」與個位、後兩位，這 102 格涵蓋全部的天數：之後查這裡再填數字，不必每輪每台機器都走 Loc.Plural
        /// （取語系、翻 mod 清單、配置參數陣列）。剩 1～DaysCached 天的字建的時候先排好（每輪對每台多格機器都叫，查表不配置記憶體）。
        /// 數字用不受語系影響的格式先轉好再代入（英文介面只能用遊戲字型有的字）；格式寫壞時（翻譯打錯）LocPick.Format 回傳原字串，不讓讀物品出錯。
        /// </summary>
        sealed class DayWords
        {
            readonly string _short;
            readonly string[] _long;
            readonly string[] _cached;

            DayWords(string shortFormat, string[] longFormats)
            {
                _short = shortFormat;
                _long = longFormats;
                _cached = new string[DaysCached + 1];
                for (int d = 1; d <= DaysCached; d++) _cached[d] = Format(d.ToString(CultureInfo.InvariantCulture), d);
            }

            /// <summary>短的：一個格式（{0}＝天數），不分單複數。</summary>
            internal static DayWords Short(string format) => new DayWords(format, null);

            /// <summary>長的：plural(n) 是 Loc.Plural(字面的 key, n)（不代入參數），照 PluralSample 的格子取好。</summary>
            internal static DayWords Long(Func<int, string> plural)
            {
                var formats = new string[LocPick.PluralSamples];
                formats[0] = plural(0);
                formats[1] = plural(1);
                for (int n = 100; n < LocPick.PluralSamples; n++) formats[n] = plural(n);
                return new DayWords(null, formats);
            }

            /// <summary>days 天的字：1～DaysCached 查表，其他現場排。</summary>
            internal string Text(long days) => days >= 1 && days <= DaysCached ? _cached[days] : Format(days.ToString(CultureInfo.InvariantCulture), days);

            /// <summary>到 cap（＝超過 cap − 1 天）時寫「99+」這種（cap − 1 加「+」，字形照 cap 挑），其他同 Text。</summary>
            internal string Capped(long days, int cap) =>
                days >= cap ? Format((cap - 1).ToString(CultureInfo.InvariantCulture) + "+", cap) : Text(days);

            string Format(string n, long sample) =>
                LocPick.Format(_long != null ? _long[LocPick.PluralSample(sample)] : _short, new object[] { n });
        }

        /// <summary>
        /// 負的電力收支後面括號裡的還撐幾天（Rules.NetWithNights）：一律用剩幾天的短字（info_days_short：英文 10d、中文 10天），
        /// 不跟著前綴長短換、不分單複數，8 種語言都用現成的字。超過 99 晚（Rules.NightsCap）填「99+」。
        /// 數字用不受語系影響的格式（同 DayWords）。每次配置幾個小物件（數字的字串、Format 的參數陣列與結果；只有按住鍵、收支是負的機器才叫，同一輪排版的 Key 配置得更多），不碰 Loc。
        /// </summary>
        internal string NightsText(int nights)
        {
            string n = nights >= Rules.NightsCap ? "99+" : nights.ToString(CultureInfo.InvariantCulture);
            return LocPick.Format(_daysShort, new object[] { n });
        }

        /// <summary>
        /// 液體的名稱：id＝遊戲的 Liquid.identifier，在短名表（Rules.LiquidIds）裡就回短名；認不得的（別的 mod 加的、遊戲以後加的）
        /// 回遊戲的名稱 gameName（Liquid.displayName，和遊戲自己的掃描器一樣：遊戲 102 起換語言時會重填，101 停在啟動時的語言）。都沒有時回 null（不寫名稱）。
        /// 每 0.25 秒每個容器叫一次：查表不配置記憶體。
        /// </summary>
        internal string LiquidName(string id, string gameName)
        {
            int i = Rules.LiquidIndex(id);
            if (i >= 0 && i < Liquids.Length) return Liquids[i];
            return string.IsNullOrEmpty(gameName) ? null : gameName;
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
            Reason.NoProjectile => NoProjectile,
            Reason.NoPowder => NoPowder,
            Reason.NoCasing => NoCasing,
            Reason.NoPrimer => NoPrimer,
            Reason.NoStolen => NoStolen,
            _ => null,
        };
    }
}
