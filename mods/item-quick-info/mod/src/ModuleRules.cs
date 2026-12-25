using System;
using System.Collections.Generic;
using System.Globalization;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>模組的三項加成（遊戲提示框的順序：性能、效率、品質；平手時也照這個順序）。</summary>
    enum ModuleStat { Performance, Efficiency, Quality }

    /// <summary>
    /// 「顯示模組加成」的三選一（1.6.1 以前是開關）：Off＝不顯示；Values＝只寫最高的那項加成（1.6.1 的開著）；
    /// ValuesAndEffects（預設）＝加成上面再寫模組附帶的隨機效果。存名稱，不要改；宣告順序就是下拉選單的順序。
    /// 舊的 true 搬成 ValuesAndEffects、false 搬成 Off（SettingDefs.ShowModuleBonus 的 OldTrue／OldFalse）。
    /// </summary>
    enum ModuleBonusMode { Off, Values, ValuesAndEffects }

    /// <summary>
    /// 「模組的字」（1.14.0，設定 ModuleText）：Normal（預設）＝1.13.x 的寫法（Perf +16%，效果一個一行、照「長文字換行」只從空白斷）；
    /// Abbreviated＝縮寫（Pe +16%、SM），效果和加成的名稱排在一起（ModuleRules.AbbreviatedLines）。存名稱，不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum ModuleTextMode { Normal, Abbreviated }

    /// <summary>
    /// 「顯示哪些模組效果」的九項（1.13.0，設定 ModuleEffectsShown 的位元：第 i 項是 1 &lt;&lt; i）。順序照 ModuleRules.EffectIds
    /// （優質、劣質、接收器、頂部掛載、側邊掛載、過載、退化、自學習演算法、負回饋），也是子清單由上往下的順序與設定存的名稱（逗號接），不要改。
    /// 名稱是主線定的（過載照遊戲的 id OVERVOLTED，不照英文名稱 Overcharged）。
    /// </summary>
    enum ModuleEffectKind { Premium, Inferior, Receiver, TopMount, SideMount, Overvolted, Degrading, LearningAlgorithm, NegativeFeedback }

    /// <summary>
    /// 自學習演算法的模組會長的那幾項與上限（1.12.0，ModuleRules.Growth 從 LEARNING_ALGO_MAX_*_INT 換過來）：
    /// 上限 &gt; 0 的那項是會長的，就算目前值是 0 也是 PickBonus 的候選（寫「性能 +0%」）。不是自學習、或那一項不會長時是 0（default＝都不長）。
    /// 會長兩項是原版就做得出來的：模組編程器能把自學習寫到優化模組（8/25/−16）上，性能、效率上限是 16、50（更正「只會長一項」）。
    /// 兩項目前值一樣時取上限大的那項（PickBonus），那行才不會在長的途中整行換一項。
    /// </summary>
    readonly struct ModuleGrowth
    {
        public readonly int Performance, Efficiency, Quality;

        public ModuleGrowth(int performance, int efficiency, int quality)
        {
            Performance = Math.Max(0, performance);
            Efficiency = Math.Max(0, efficiency);
            Quality = Math.Max(0, quality);
        }

        /// <summary>都不長（不是自學習）。</summary>
        public static ModuleGrowth None => default;

        /// <summary>那一項的上限；不會長的是 0。</summary>
        public int Max(ModuleStat s) => s switch
        {
            ModuleStat.Efficiency => Efficiency,
            ModuleStat.Quality => Quality,
            _ => Performance,
        };

        /// <summary>有沒有會長的項。</summary>
        public bool Any => Performance > 0 || Efficiency > 0 || Quality > 0;
    }

    /// <summary>
    /// 模組形狀裡選到的那一塊（橫向連續最長的一排，同樣長時往上下延伸最高的那塊，再一樣選最下面的）：
    /// 格子是物品的全域格子（轉過、翻過以後，和畫面上看到的一樣），X 往右、Y 往下（第 0 列是最上面，和遊戲 GridShape 的 y 一樣）。
    /// X0～X1、Y0～Y1 都含兩端；GridWidth、GridHeight 是選的時候整個物品的格數（globalWidth、globalHeight），換座標時用它算一格多寬。
    /// </summary>
    readonly struct ModuleBlock
    {
        public readonly int X0, X1, Y0, Y1, GridWidth, GridHeight;

        public ModuleBlock(int x0, int x1, int y0, int y1, int gridWidth, int gridHeight)
        {
            X0 = x0;
            X1 = x1;
            Y0 = y0;
            Y1 = y1;
            GridWidth = gridWidth;
            GridHeight = gridHeight;
        }

        /// <summary>這一塊幾格寬、幾格高。</summary>
        public int Columns => X1 - X0 + 1;
        public int Rows => Y1 - Y0 + 1;

        /// <summary>除錯與離線測試用：「x0-x1,y0-y1」。</summary>
        public override string ToString() => $"{X0}-{X1},{Y0}-{Y1}";
    }

    /// <summary>
    /// 模組顯示最高的加成（節點也畫加成、不寫效果）。不碰 Unity、不碰遊戲的型別（離線測試也編這個檔）：
    /// 哪些模組要畫（identifier 的白名單）、三項裡取哪一項、那一行的字與顏色、形狀裡選哪一塊、那一塊換成圖層座標。
    /// 模組的隨機效果：認得的效果、顏色、那一行。
    /// 特殊模組（機器專用模組）的名稱：哪些算特殊模組、短名、名稱那一行。
    /// 1.12.0：自學習演算法的模組寫會長的那項 +0（Growth、PickBonus 的 growth）；密碼解序器晶片是哪一種（CryptoChip*）。
    /// 從遊戲讀 tag 與形狀的那一半在 ItemReader.ReadBody 與 LabelRenderer（UpdateBlock）。
    /// </summary>
    static class ModuleRules
    {
        /// <summary>
        /// 要畫的模組：泛用模組 8 種裡有加成的 7 種（性能、效率（id 本身拼成 efficiancy）、品質、超頻、環保、精煉、優化、損壞）
        /// 和兩種神經核心（ModuleDirectory.InitDirectory）。傑克遜博士的店、客人帶來的 random_*_module（PreBuiltItemHelper.RandomPerformanceModule 這幾個）
        /// 是用 DirectoryMaster.Item 建同一個 identifier 的模組再換形狀，identifier 照舊是這幾個，不用另外認。
        /// 不在這裡的：報廢 system_module_ruined、空白 blank_module（三項都是 0，不畫）、節點 node_small／node_medium（random_node 也是 node_medium；
        /// 照物品種類 NODE 另外走 NodeLines，ItemReader.IsNode），
        /// 機器專用的模組（farm_、furnace_、printer_、dna_manipulator_、alarm_、evaporator_ 這些；買來用特殊功能的，多半只有負值；
        /// 改寫名稱，IsSpecialModule），密碼解序器的晶片 crypto_（不是模組）。
        /// 比對分大小寫（遊戲的 GameItem.IsID 也是 string.Equals）。
        /// </summary>
        internal static readonly string[] BonusModuleIds =
        {
            "system_module_performance", "system_module_efficiancy", "system_module_quality",
            "system_module_overclock", "system_module_eco", "system_module_fineness", "system_module_streamlining", "system_module_corrupt",
            "system_uncapped_neural_core", "system_capped_neural_core",
        };

        /// <summary>這個 identifier 是要畫加成的模組嗎（BonusModuleIds）。null 不是。</summary>
        internal static bool IsBonusModule(string identifier) =>
            identifier != null && Array.IndexOf(BonusModuleIds, identifier) >= 0;

        /// <summary>
        /// 三項裡要寫哪一項：讀的是目前值（TEMP_PERCENTAGE_*_INT，和遊戲提示框的主數字一樣）。
        /// 是 0 的那項不算；其他照正負號取最大的（超頻 36/−44/0 → 性能 +36；損壞 −8/−5/0 → 效率 −5）；平手照性能→效率→品質的順序取前面的。
        /// 自學習演算法的模組（1.12.0）：growth 裡會長的項就算是 0 也是候選，所以還沒長出數值的寫「性能 +0%」，
        /// 而且 0 比負的大：超頻 0/−44/0 寫性能 +0%（不會在運作一次以後從效率跳到性能）。長出數值以後照原本的規則（取最大的）。
        /// 目前值一樣大時先比上限：上限大的贏（不會長的上限算 0），上限也一樣才照性能→效率→品質。優化模組（上限 16、50）
        /// 0/0、5/5、16/16 都寫效率，效率每晚和性能一起 +1、性能長到 16 停了效率還在長，那行一直是效率；相鄰效果改了目前值時照舊取最大的。
        /// 三項都不算（都是 0、也沒有會長的）回 false（不畫這行）。
        /// </summary>
        internal static bool PickBonus(int performance, int efficiency, int quality, out ModuleStat stat, out int value, ModuleGrowth growth = default)
        {
            stat = ModuleStat.Performance;
            value = 0;
            bool found = false;
            Consider(ModuleStat.Performance, performance, growth, ref found, ref stat, ref value);
            Consider(ModuleStat.Efficiency, efficiency, growth, ref found, ref stat, ref value);
            Consider(ModuleStat.Quality, quality, growth, ref found, ref stat, ref value);
            return found;
        }

        /// <summary>
        /// 照順序看一項：不是 0（或是會長的那項）、而且比目前選的大才換；一樣大時上限比目前選的大才換，上限也一樣留著前面的。
        /// </summary>
        static void Consider(ModuleStat s, int v, ModuleGrowth growth, ref bool found, ref ModuleStat stat, ref int value)
        {
            int max = growth.Max(s);
            if (v == 0 && max <= 0) return;
            if (found && (v < value || v == value && max <= growth.Max(stat))) return;
            found = true;
            stat = s;
            value = v;
        }

        /// <summary>
        /// 數值的字：帶正負號的百分比「+16%」「-5%」。正數加 +（和遊戲提示框一樣），負號照 mod 其他負數用 ASCII 的「-」
        /// （電力收支的 -8kJ、錢的 -6₡）；0 只有自學習演算法還沒長出數值時會傳進來，寫「+0%」（0 也加 +）。不受語系影響。
        /// </summary>
        internal static string BonusText(int value) =>
            (value >= 0 ? "+" : "-") + Math.Abs((long)value).ToString(CultureInfo.InvariantCulture) + "%";

        /// <summary>自學習演算法（ModuleEffectHelper.MODULE_EFFECT_LEARNING_ALGORITHM）在 EffectIds 裡的位置。</summary>
        internal const int LearningIndex = 7;

        /// <summary>
        /// 自學習演算法的模組會長哪幾項：兩個效果的 id 有一個是自學習演算法（effect1、effect2；沒有是 null 或空字串），
        /// 才看三項的上限（遊戲 ModuleEffectHelper.InitLearningAlgo 把正的基礎值歸 0、上限 LEARNING_ALGO_MAX_*_INT 記成原本的 2 倍）：上限 &gt; 0 的就是會長的，
        /// 上限也記著（兩項一樣大時比它）。
        /// 兩個訊號一起看（Claude 定的）：效果 id 說「是不是自學習」，上限說「長哪一項」。只看上限的話，別的 mod 用遊戲的 RemoveEffectFromModule
        /// 拿掉自學習時上限的 tag 不會清（那個方法只清效果的 tag、叫 onRemoveAction，自學習沒有 onRemoveAction），會一直寫 +0；遊戲自己（模組編程器改寫）走
        /// UndoEffect → UndoLearningAlgo，上限停用、設回 0，兩種看法一樣。只看效果 id 又不知道是哪一項。不是自學習回 None。
        /// </summary>
        internal static ModuleGrowth Growth(string effect1, string effect2, int maxPerformance, int maxEfficiency, int maxQuality)
        {
            if (!IsLearning(effect1) && !IsLearning(effect2)) return ModuleGrowth.None;
            return new ModuleGrowth(maxPerformance, maxEfficiency, maxQuality);
        }

        /// <summary>這個效果 id 是自學習演算法嗎（比對分大小寫，同 EffectIds）。null、空字串不是。</summary>
        internal static bool IsLearning(string effectId) => string.Equals(effectId, EffectIds[LearningIndex], StringComparison.Ordinal);

        /// <summary>那一項的前綴（固定一份，不跟「前綴長短」換；英文 Perf／Eff／Qual，中文性能／效率／品質）。</summary>
        internal static string Prefix(Strings s, ModuleStat stat) => stat switch
        {
            ModuleStat.Efficiency => s.ModuleEfficiency,
            ModuleStat.Quality => s.ModuleQuality,
            _ => s.ModulePerformance,
        };

        /// <summary>
        /// 模組那一行：「前綴 數值」（Line.Prefixed，長短兩份都是同一個前綴：ChooseForm 不會換短，那一塊放不下時第 2 步
        /// 拆成「前綴」「數值」兩行）。正數白、負數橘。種類是 LineKind.ModuleBonus：LabelRenderer 看到它就把資訊框擺到形狀選到的那一塊。
        /// 三項都是 0 回 null（不是要畫的那一行）；自學習演算法還沒長出數值時寫會長的那項「性能 +0%」（growth，0 是白字）。
        /// </summary>
        internal static Line? BonusLine(Strings s, int performance, int efficiency, int quality, ModuleGrowth growth = default)
        {
            if (!PickBonus(performance, efficiency, quality, out var stat, out int value, growth)) return null;
            string prefix = Prefix(s, stat);
            return Line.Prefixed(prefix, prefix, BonusText(value), value < 0 ? LineColor.Orange : LineColor.White, LineKind.ModuleBonus);
        }

        /// <summary>
        /// 模組的行（ItemReader.ReadBody 的「模組」那種）：「顯示模組加成」不是「不顯示」時，三項不全是 0 就有加成那一行；
        /// 是「數值＋效果」時加成上面再接效果（effect1、effect2，ItemReader 讀好、EffectLine 排好的；沒有效果是 null），
        /// 行序是效果 1、效果 2、加成（加成那行一直貼著那一塊的底邊，並排的模組數字在同一個高度，效果往上疊）。
        /// 「數值」時就算傳了效果也不寫。一行都沒有回 null（和其他種類一樣，名稱與任何物品都有的行另外接）。
        /// 只有效果、沒有加成行時照樣回效果：效果的行種類是 LineKind.ModuleEffect，資訊框一樣擺在決定 203 的那一塊。
        /// 自學習演算法的模組（1.12.0）：growth＝會長的那幾項（Growth；ItemReader 不管選「數值」或「數值＋效果」都讀），
        /// 還沒長出數值時加成那行寫「性能 +0%」（1.11.x 以前三項都是 0、不畫，只剩效果名稱「自學習」），選「數值」時也畫，
        /// 「數值＋效果」時照現在的行序排在效果名稱下面。
        /// </summary>
        internal static List<Line> Lines(Strings s, Display d, int performance, int efficiency, int quality, Line? effect1 = null, Line? effect2 = null,
            ModuleGrowth growth = default)
        {
            if (d.ModuleBonus == ModuleBonusMode.Off) return null;
            bool effects = d.ModuleBonus == ModuleBonusMode.ValuesAndEffects;
            // 縮寫：效果和加成的名稱另外排（效果的行 ItemReader 已經照縮寫組好）
            if (d.ModuleText == ModuleTextMode.Abbreviated)
                return AbbreviatedLines(s, effects ? effect1 : null, effects ? effect2 : null, performance, efficiency, quality, growth);
            var bonus = BonusLine(s, performance, efficiency, quality, growth);
            int n = (bonus.HasValue ? 1 : 0) + (effects && effect1.HasValue ? 1 : 0) + (effects && effect2.HasValue ? 1 : 0);
            if (n == 0) return null;
            var lines = new List<Line>(n);
            if (effects)
            {
                if (effect1.HasValue) lines.Add(effect1.Value);
                if (effect2.HasValue) lines.Add(effect2.Value);
            }
            if (bonus.HasValue) lines.Add(bonus.Value);
            return lines;
        }

        /// <summary>
        /// 節點的行（ItemReader.ReadBody 的「節點」那種）：和泛用模組同一個加成那行（Lines／BonusLine：決定 201 取最大的那項，
        /// 全部負的寫最不負的那項（相鄰是負的模組時節點也跟著變負，真的會扣機器的加成），0 不算、三項都 0 不畫；決定 202 的目前值；決定 206 的寫法；
        /// LineKind.ModuleBonus，資訊框擺在決定 203 的那一塊）。「數值」「數值＋效果」都只寫數值，效果永遠不寫（節點的效果一定是
        /// 輔助節點 NODE_EFFECT_SUPPORT，不在 EffectIds，寫出來會是遊戲的名稱「輔助節點」）。節點只有裝在機器模組格裡才有值
        /// （遊戲在模組格有進出、機器運作時重算，移出時重設回 0），箱子、背包裡的回 null。
        /// </summary>
        internal static List<Line> NodeLines(Strings s, Display d, int performance, int efficiency, int quality) =>
            Lines(s, d, performance, efficiency, quality);

        /// <summary>那一項的縮寫（1.14.0，英文 Pe／Ef／Qu，中文 性／效／質）。</summary>
        internal static string AbbrPrefix(Strings s, ModuleStat stat) => stat switch
        {
            ModuleStat.Efficiency => s.ModuleAbbrs[1],
            ModuleStat.Quality => s.ModuleAbbrs[2],
            _ => s.ModuleAbbrs[0],
        };

        /// <summary>
        /// 「模組的字」選縮寫時的行（1.14.0）。effect1、effect2＝實際要寫的效果（EffectLine 的縮寫版；「顯示哪些模組效果」沒勾的、讀不到的已經是 null，
        /// 選「數值」時呼叫端傳 null），加成照 BonusLine 的同一套挑法（PickBonus，自學習的 +0 也是）：
        /// - 沒有效果：一行「Pe +16%」（Line.Prefixed，和一般時一樣有前綴，放不下拆）。節點也是這樣。
        /// - 一個效果：第一行「效果 加成的名稱」（SM Pe）、第二行只有數字（+90%）。
        /// - 兩個效果：第一行兩個效果（De TM），第二行「Pe +32%」。
        /// - 只有效果、沒有加成：只有效果那一行（一個或兩個效果）。
        /// 顏色：加成的名稱和數字同色（正數白、負數橘），效果用淡藍、劣質過載退化橘。一行兩種顏色時整行用格式標籤（Line.Colored，
        /// 每一段 FishRules.Colored），種類照舊是 ModuleEffect／ModuleBonus（LabelRenderer 照它把資訊框擺到選到的那一塊）。效果那行不換行。
        /// 一行都沒有回 null。
        /// </summary>
        internal static List<Line> AbbreviatedLines(Strings s, Line? effect1, Line? effect2, int performance, int efficiency, int quality, ModuleGrowth growth = default)
        {
            bool hasBonus = PickBonus(performance, efficiency, quality, out var stat, out int value, growth);
            Line? a = effect1.HasValue ? effect1 : effect2;
            Line? b = effect1.HasValue ? effect2 : null;
            if (!hasBonus && !a.HasValue) return null;
            var lines = new List<Line>(2);
            var color = value < 0 ? LineColor.Orange : LineColor.White;
            string prefix = hasBonus ? AbbrPrefix(s, stat) : null, number = hasBonus ? BonusText(value) : null;
            if (!a.HasValue)
            {
                lines.Add(Line.Prefixed(prefix, prefix, number, color, LineKind.ModuleBonus));
                return lines;
            }
            if (b.HasValue)
            {
                string pair = FishRules.Colored(a.Value.Text, a.Value.Color) + " " + FishRules.Colored(b.Value.Text, b.Value.Color);
                lines.Add(Line.Colored(pair, pair, LineColor.White, LineKind.ModuleEffect));
                if (hasBonus) lines.Add(Line.Prefixed(prefix, prefix, number, color, LineKind.ModuleBonus));
                return lines;
            }
            if (!hasBonus)
            {
                lines.Add(a.Value);
                return lines;
            }
            string head = FishRules.Colored(a.Value.Text, a.Value.Color) + " " + FishRules.Colored(prefix, color);
            lines.Add(Line.Colored(head, head, LineColor.White, LineKind.ModuleEffect));
            lines.Add(Line.Of(number, color, LineKind.ModuleBonus));
            return lines;
        }

        // ── 模組的隨機效果──

        /// <summary>
        /// 遊戲的九種模組效果（ModuleEffectHelper.moduleEffects 裡不是只給節點的那九個，存在模組的字串 tag MODULE_EFFECT1_TAG、MODULE_EFFECT2_TAG）：
        /// 優質、劣質、接收器、頂部掛載、側邊掛載、過載（id 是 OVERVOLTED，遊戲名稱是 Overcharged）、退化、自學習演算法、負回饋。
        /// 順序就是 Strings.ModuleEffects 的順序（csv 的 info_module_effect_*）。輔助節點 NODE_EFFECT_SUPPORT 只會在節點上，節點不寫效果，不列。
        /// 比對分大小寫（遊戲的字典也是）。
        /// </summary>
        internal static readonly string[] EffectIds =
        {
            "MODULE_EFFECT_PREMIUM", "MODULE_EFFECT_INFERIOR", "MODULE_EFFECT_RECEIVER", "MODULE_EFFECT_TOP_MOUNT", "MODULE_EFFECT_SIDE_MOUNT",
            "MODULE_EFFECT_OVERVOLTED", "MODULE_EFFECT_DEGRADING", "MODULE_EFFECT_LEARNING_ALGORITHM", "MODULE_EFFECT_NEGATIVE_FEEDBACK",
        };

        /// <summary>劣質在 EffectIds 裡的位置（橘字，IsBadEffect）。</summary>
        internal const int InferiorIndex = 1;

        /// <summary>過載在 EffectIds 裡的位置（橘字；「顯示模組加成」說明的例子 {1} 用它的字）。</summary>
        internal const int OvervoltedIndex = 5;

        /// <summary>退化在 EffectIds 裡的位置（橘字，IsBadEffect）。</summary>
        internal const int DegradingIndex = 6;

        /// <summary>這個效果 id 在 EffectIds 裡的位置；認不得的（別的 mod、遊戲以後加的）、null 是 -1。不配置記憶體。</summary>
        internal static int EffectIndex(string id) => id == null ? -1 : Array.IndexOf(EffectIds, id);

        /// <summary>「顯示哪些模組效果」九項全勾的位元遮罩（0～511）。</summary>
        internal const int AllEffectsShown = (1 << 9) - 1;

        /// <summary>
        /// 這個效果那一行要不要組（只在「顯示模組加成」是「數值＋效果」時問）：認得的看 shown（「顯示哪些模組效果」的位元遮罩）的那一位，
        /// 認不得的 id（別的 mod 加的、遊戲以後加的；不在子清單裡）照舊一律顯示（Claude 定的）。null、空字串回 true：沒有效果，交給 EffectLine 回 null。
        /// 全部不勾（0）時九種都不寫，畫出來和選「數值」一樣（自學習的 +0 那行不看這個，照舊）。不配置。
        /// </summary>
        internal static bool EffectShown(string id, int shown)
        {
            int i = EffectIndex(id);
            return i < 0 || (shown & (1 << i)) != 0;
        }

        /// <summary>
        /// 橘字的效果：劣質（×0.8）、過載（每次運作 10% 機率變成報廢模組）、退化（每次運作正的基礎值各 −1），三個都是讓模組變差或會壞的。
        /// 其他白字（認不得的也是白字）。
        /// </summary>
        internal static bool IsBadEffect(int index) => index == InferiorIndex || index == OvervoltedIndex || index == DegradingIndex;

        /// <summary>
        /// 一個效果一行：只寫名稱。認得的寫 mod 的短名（Strings.ModuleEffects：放得下的照遊戲的名稱，太長的取關鍵詞），
        /// 劣質、過載、退化橘字、其他白字；認不得的 id 寫 gameName（ItemReader 從遊戲的 ModuleEffectHelper.moduleEffects[id].displayName 拿的），白字，
        /// 拿不到（null、空白）就不畫那一行。id 是空的（tag 啟用了卻沒有字）回 null。
        /// 行是 Line.Wrapping（比那一塊寬時照「長文字換行」往上換行，那套）、種類 LineKind.ModuleEffect（LabelRenderer 認它把資訊框擺到那一塊）。
        /// 認得的效果直接拿 Strings 存的字串，不配置。
        /// </summary>
        internal static Line? EffectLine(Strings s, string id, string gameName) => EffectLine(s, id, gameName, false);

        /// <summary>
        /// 同上；abbreviated（「模組的字」選縮寫）＝認得的寫縮寫（Strings.ModuleEffectAbbrs），顏色是名稱的淡藍（NameBlue，和特殊模組的名稱同一色），
        /// 劣質、過載、退化照舊橘字；認不得的寫遊戲的名稱、淡藍。這一行不換行（Line.Of；AbbreviatedLines 再和加成的名稱或另一個效果排在一起）。
        /// </summary>
        internal static Line? EffectLine(Strings s, string id, string gameName, bool abbreviated)
        {
            if (string.IsNullOrEmpty(id)) return null;
            int i = EffectIndex(id);
            if (abbreviated)
            {
                if (i >= 0) return Line.Of(s.ModuleEffectAbbrs[i], IsBadEffect(i) ? LineColor.Orange : LineColor.NameBlue, LineKind.ModuleEffect);
                var other = Rules.CleanName(gameName);
                return other == null ? (Line?)null : Line.Of(other, LineColor.NameBlue, LineKind.ModuleEffect);
            }
            if (i >= 0) return Line.Wrapping(s.ModuleEffects[i], IsBadEffect(i) ? LineColor.Orange : LineColor.White, LineKind.ModuleEffect);
            var name = Rules.CleanName(gameName);
            return name == null ? (Line?)null : Line.Wrapping(name, LineColor.White, LineKind.ModuleEffect);
        }

        // ── 特殊模組的名稱──

        /// <summary>泛用模組的種類（ModuleHelper.MODULE_TYPE_UNIVERSAL）：泛用模組、神經核心、報廢、空白、節點都是這種。</summary>
        internal const string UniversalModuleType = "MODULE_TYPE_UNIVERSAL";

        /// <summary>
        /// 這個物品是特殊模組（機器專用模組）嗎：遊戲的 ModuleHelper.InitModuleItem 建的模組都有 MODULE_TAG，種類存在 MODULE_TYPE 這個字串 tag；
        /// 種類不是 MODULE_TYPE_UNIVERSAL 的就是（正式版 19 個：水耕 7、蒸發器 1、DNA 4、印表機 3、警報 1、熔爐 2、化學 1）。
        /// 照 tag 判斷、不照 identifier 的名單：別的 mod 用 InitModuleItem 建的機器專用模組也算，遊戲以後加的也不用改名單。
        /// 泛用模組、神經核心、報廢、空白、節點（InitNode 也叫 InitModuleItem，種類是泛用；畫加成，NodeLines）都是泛用，不算；
        /// 密碼解序器的晶片（crypto_module_*）不叫 InitModuleItem、沒有 MODULE_TAG，不算。
        /// moduleType 是空的（有 MODULE_TAG 卻沒有種類，照理只有別的 mod 自己拼的東西）不算（Claude 定的：說不出是哪台機器專用的）。
        /// 比對分大小寫（遊戲的模組格看的是以種類為名的 tag：SetupModuleBay → ContainerHelper.AllowOnlyTaggedItemsOr 逐個 IsTag，也分大小寫）。
        /// </summary>
        internal static bool IsSpecialModule(bool hasModuleTag, string moduleType) =>
            hasModuleTag && !string.IsNullOrEmpty(moduleType) && !string.Equals(moduleType, UniversalModuleType, StringComparison.Ordinal);

        /// <summary>
        /// 正式版的 19 個特殊模組的 identifier（ModuleDirectory；DNA 的 identifier 是 dna_manipulator_module_*，字串表的 key 才是 item_dna_module_*_name）：
        /// 決定 431 的短名照這個順序放在 Strings.SpecialModules（csv 的 info_special_module_*）。不在這裡的特殊模組（別的 mod 加的、遊戲以後加的）
        /// 照遊戲的全名（GetDisplayName）。比對分大小寫（遊戲的 GameItem.IsID 也是）。
        /// </summary>
        internal static readonly string[] SpecialModuleIds =
        {
            "farm_module_nutrifruit", "farm_module_dream_cap", "farm_module_kotton_loom", "farm_module_nightmare_cap", "farm_module_fillerweed_production",
            "farm_module_hydroreed_filter", "farm_module_smuggler", "evaporator_module_solvent_recovery",
            "dna_manipulator_module_stabilizer", "dna_manipulator_module_positive_filter", "dna_manipulator_module_negative_filter", "dna_manipulator_module_precision",
            "printer_module_metal", "printer_module_cnc", "printer_module_melee_batch", "alarm_module_transmitter", "furnace_module_blast", "furnace_module_junk", "chem_module",
        };

        /// <summary>精準提取模組在 SpecialModuleIds 裡的位置：掃過資料碟後寫「短名 (特性)」。</summary>
        internal const int PrecisionIndex = 11;

        /// <summary>這個 identifier 在 SpecialModuleIds 裡的位置；認不得的、null 是 -1。不配置記憶體。</summary>
        internal static int SpecialIndex(string identifier) => identifier == null ? -1 : Array.IndexOf(SpecialModuleIds, identifier);

        /// <summary>
        /// 特殊模組要寫的名稱（取代全名）：認得的寫 Strings.SpecialModules 的短名，認不得的回 gameName（遊戲的全名）。
        /// ItemReader.SpecialModuleName 傳 null：認不得（回 null）時才自己叫 GetDisplayName，認得的不用先拿遊戲的全名。
        /// 認得的短名直接拿 Strings 存的字串，不配置。精準提取模組掃過資料碟後的「短名 (特性)」由 ItemReader 接在這個後面
        /// （讀到 DNA_PRECISION_TRAIT_STRING、PlantTraitRegistry.Get 找得到時，用下面的 NamedWithTrait 組）。
        /// </summary>
        internal static string SpecialName(Strings s, string identifier, string gameName)
        {
            int i = SpecialIndex(identifier);
            return i >= 0 ? s.SpecialModules[i] : gameName;
        }

        /// <summary>
        /// 精準提取模組掃過資料碟後的名稱格式：「名稱 (特性)」（半形空白、半形括號），照遊戲 PlantGeneticsText.NamedWithTrait
        /// （遊戲把模組改名成「精準提取模組 (特性)」用的）的格式抄。ItemReader.PrecisionName 正式用這個、不叫遊戲的方法
        /// （遊戲的方法萬一叫不到，JIT 時丟的例外在同一個方法裡接不到）；遊戲改了格式時這裡要跟著改。
        /// </summary>
        internal static string NamedWithTrait(string name, string trait) => name + " (" + trait + ")";

        /// <summary>
        /// 特殊模組的行（ItemReader.ReadBody 的「特殊模組」那種）：名稱一行（ItemReader 照 SpecialName 決定的：認得的短名、
        /// 精準提取模組掃過資料碟後「短名 (特性)」、認不得的遊戲全名）。不寫加成（照舊）、不寫效果。
        /// - 「顯示特殊模組名稱」關著時回 null。
        /// - 玩家取過名的照樣寫：取過的名稱照名稱行（ItemReader 之後用 Rules.WithName 接在前面、跟著「顯示其他物品名稱」），
        ///   短名照這一行寫在資訊框裡。決定 419 當時是全名、一格寬放不下兩個名稱；改成短名以後放得下，取了名也看得出是哪一種模組。
        /// - 名稱是空的、只有空白時回 null（CleanName；控制字元換成空白，和名稱行一樣）。
        /// 那一行（SpecialNameLine）：名稱的淡藍、資訊框內容的字級（不是名稱行，不跟「名稱文字大小」）、比物品寬時照「長名稱換行」換行。
        /// </summary>
        internal static List<Line> SpecialLines(Display d, string gameName)
        {
            if (!d.SpecialModuleNames) return null;
            var line = SpecialNameLine(gameName);
            return line.HasValue ? new List<Line>(1) { line.Value } : null;
        }

        /// <summary>
        /// 特殊模組名稱那一行（是短名）：Line.Wrapping（沒有前綴、長短一樣，比物品寬時跟著「長名稱換行」照 Rules.WrapName 的規則往上換行）、
        /// LineColor.NameBlue（和名稱行同一個淡藍 (140,230,240)，但不是名稱行：留在資訊框裡、用資訊框內容的字級）、
        /// 種類 Normal（資訊框照一般物品貼物品外框的左下角往上長；特殊模組都是長方形，不用找法）。名稱是空的回 null。
        /// </summary>
        internal static Line? SpecialNameLine(string gameName)
        {
            var name = Rules.CleanName(gameName);
            return name == null ? (Line?)null : Line.Wrapping(name, LineColor.NameBlue);
        }

        // ── 密碼解序器晶片是哪一種（1.12.0）──

        /// <summary>
        /// 遊戲的六種密碼解序器晶片（ModuleDirectory 的 CrypoModuleCmd…Ser，101-Rev5 345～445 行；寫哪種門卡記在 DESEQUENCER_TARGET_ID_TAG）：
        /// 指揮、治安、醫療、工程、補給、服務。順序就是 Strings.CryptoChips 的順序（csv 的 info_crypto_chip_*）。
        /// 照 identifier 認（Claude 定的）：DESEQUENCER_TARGET_ID_TAG 遊戲也寫在解序器本身上（開始解序時把晶片的門卡記到機器上，
        /// MachineDesequencer 115 行），不是晶片才有；決定 728 也定了認不得的 identifier（別的 mod 加的晶片）不畫。比對分大小寫（遊戲的 IsID 也是）。
        /// </summary>
        internal static readonly string[] CryptoChipIds =
        {
            "crypto_module_cmd", "crypto_module_sec", "crypto_module_med", "crypto_module_eng", "crypto_module_sup", "crypto_module_ser",
        };

        /// <summary>這個 identifier 在 CryptoChipIds 裡的位置；認不得的、null 是 -1。不配置記憶體。</summary>
        internal static int CryptoChipIndex(string identifier) => identifier == null ? -1 : Array.IndexOf(CryptoChipIds, identifier);

        /// <summary>
        /// 六種晶片寫的門卡（晶片的 DESEQUENCER_TARGET_ID_TAG，ModuleDirectory 371～456 行），順序和 CryptoChipIds 一樣。解序中的解序器讀的是機器自己記的這一份
        /// （DesequencerChipIndex），照這張表對回六種的字。比對分大小寫。
        /// </summary>
        internal static readonly string[] CryptoKeycardIds =
        {
            "cmd_keycard", "sec_keycard", "med_keycard", "eng_keycard", "sup_keycard", "ser_keycard",
        };

        /// <summary>這張門卡的 identifier 在 CryptoKeycardIds 裡的位置；認不得的（別的 mod 的門卡）、null、空字串是 -1。不配置記憶體。</summary>
        internal static int CryptoKeycardIndex(string keycardId) => keycardId == null ? -1 : Array.IndexOf(CryptoKeycardIds, keycardId);

        /// <summary>解序器正在解序（機器的 DESEQUENCER_STATE_TAG 是 STATE_DESEQUENCING，MachineLogic.StateDesequencing）。</summary>
        internal static bool IsDesequencing(string state) => string.Equals(state, MachineLogic.StateDesequencing, StringComparison.Ordinal);

        /// <summary>
        /// 解序器的資訊框寫哪一種（取代「裝了哪種晶片」）：解序中寫「會寫哪種門卡」，讀機器自己記的那份 machineTarget
        /// （遊戲開始解序時把晶片的門卡記到解序器的 DESEQUENCER_TARGET_ID_TAG，MachineDesequencer 115～119 行，做完時照它寫；晶片格沒有鎖，
        /// 解序中可以換掉或拿走晶片，看晶片格會寫錯）；沒在解序時照晶片格裡的晶片（chipIndex：CryptoChipIds 的位置，沒裝或認不得是 -1）。
        /// 回 CryptoChipIds／CryptoKeycardIds 的位置（兩張表順序一樣），不寫是 -1。呼叫端在解序中不用讀晶片格（chipIndex 給 -1 就好）。
        /// </summary>
        internal static int DesequencerChipIndex(string state, string machineTarget, int chipIndex) =>
            IsDesequencing(state) ? CryptoKeycardIndex(machineTarget) : chipIndex;

        /// <summary>
        /// 晶片是哪一種的字：遊戲名稱括號裡的部門名（指揮、治安…；英文縮成三個字母 Cmd、Sec…），Strings 存好的字、不配置。
        /// 認不得的位置回 null（不寫）。晶片上（ItemReader.ReadBody）與解序器的資訊框（MachineRules → MachineInfo.DesequencerChip）共用。
        /// </summary>
        internal static string CryptoChipText(Strings s, int index) => index >= 0 && index < s.CryptoChips.Length ? s.CryptoChips[index] : null;

        /// <summary>
        /// 晶片上那一行：白字、沒有前綴、長短一樣（不觸發 ChooseForm 的換短、拆兩行）、不換行（字都在一格寬裡，tools/chip_widths.py）。
        /// 晶片本身是違禁品，違禁品那行由 Rules.WithExtras 插在它上面（每次都有、用來認的那行貼最下面）。認不得回 null。
        /// </summary>
        internal static Line? CryptoChipLine(Strings s, int index)
        {
            string text = CryptoChipText(s, index);
            return text == null ? (Line?)null : new Line(text);
        }

        // ── 形狀裡選哪一塊──

        /// <summary>
        /// 在全域的格子上選資訊框要放的那一塊：cells[y * width + x] 是那一格有沒有佔（第 0 列是最上面）。
        /// 1. 每一列找橫向連續、有佔的一段（一列可能有好幾段），取最長的。
        /// 2. 同樣長時，比這段的 x 範圍往上、往下連續每格都有佔的列數（含自己那列），取最高的。
        /// 3. 再一樣，取最下面的（那一塊的最下面一列比較下面）；還一樣（同一列分開的兩段）取左邊的（Claude 定的，規格沒寫）。
        /// 結果是一個矩形（x 範圍 × 那幾列）。同一塊從它的每一列都會找到一次，結果一樣。
        /// 沒有任何一格有佔、或大小不對時回 false（LabelRenderer 照舊對齊整個物品的左下角）。
        /// 例子（# 佔格）：L 橫放 ###/..# 選上排 3 格；L 直放 #./#./## 選下排 2 格；T 直放 .#/##/.# 選中間 2 格；T 橫放 ###/.#. 選上排；
        /// 2×2 是整塊；##/.# 選上排；##/.#/## 兩排一樣、選下排；##/##/.# 選上面 2×2。不配置記憶體（每幀擺位置時物品轉向了也叫）。
        /// </summary>
        internal static bool LongestRow(bool[] cells, int width, int height, out ModuleBlock block)
        {
            block = default;
            if (cells == null || width <= 0 || height <= 0 || cells.Length < width * height) return false;
            bool found = false;
            int bestLen = 0, bestRows = 0, bestY0 = 0, bestY1 = 0, bestX0 = 0, bestX1 = 0;
            for (int y = 0; y < height; y++)
            {
                int x = 0;
                while (x < width)
                {
                    if (!cells[y * width + x]) { x++; continue; }
                    int x0 = x;
                    while (x < width && cells[y * width + x]) x++;
                    int x1 = x - 1, len = x1 - x0 + 1;
                    // 往上、往下延伸：這段 x 範圍每格都有佔的列
                    int y0 = y, y1 = y;
                    while (y0 > 0 && RowFull(cells, width, y0 - 1, x0, x1)) y0--;
                    while (y1 < height - 1 && RowFull(cells, width, y1 + 1, x0, x1)) y1++;
                    int rows = y1 - y0 + 1;
                    bool better = !found || len > bestLen
                        || len == bestLen && (rows > bestRows || rows == bestRows && y1 > bestY1);
                    if (better)
                    {
                        found = true;
                        bestLen = len;
                        bestRows = rows;
                        bestX0 = x0;
                        bestX1 = x1;
                        bestY0 = y0;
                        bestY1 = y1;
                    }
                }
            }
            if (found) block = new ModuleBlock(bestX0, bestX1, bestY0, bestY1, width, height);
            return found;
        }

        /// <summary>第 y 列的 x0～x1 每格都有佔。</summary>
        static bool RowFull(bool[] cells, int width, int y, int x0, int x1)
        {
            for (int x = x0; x <= x1; x++)
                if (!cells[y * width + x]) return false;
            return true;
        }

        // ── 那一塊換成圖層座標 ──

        /// <summary>
        /// 選到的那一塊在圖層座標裡的左下角與寬（資訊框的 pivot 在左下，對齊這一點往上、往右長）。
        /// minX～maxX、minY～maxY 是物品的外接矩形（LabelRenderer.ItemRect：rotator 四個角換到圖層，y 往上），它剛好是 GridWidth × GridHeight 格：
        /// 一格寬＝(maxX − minX) ÷ GridWidth、一格高＝(maxY − minY) ÷ GridHeight。格子的第 0 列在最上面（y 往下），
        /// 所以那一塊的下緣＝maxY − (Y1 + 1) × 一格高。和遊戲的釘選圖示（GameItemElement.UpdatePinOverlay）同一個對應：
        /// 全域格 (j, i) 畫在物品左上角往右 (j − minX) 格、往下 (i − minY) 格。
        /// </summary>
        internal static void BlockCorner(float minX, float minY, float maxX, float maxY, ModuleBlock b, out float left, out float bottom, out float width) =>
            BlockCorner(minX, minY, maxX, maxY, b, out left, out bottom, out _, out width);

        /// <summary>
        /// 同上，另外回那一塊的上緣（1.14.0，資訊框在左上角時 pivot 在左上、對齊這一塊的左上角往下長）：上緣＝maxY − Y0 × 一格高
        /// （第 0 列在最上面，和下緣同一個對應）。
        /// </summary>
        internal static void BlockCorner(float minX, float minY, float maxX, float maxY, ModuleBlock b, out float left, out float bottom, out float top, out float width)
        {
            float cw = b.GridWidth > 0 ? (maxX - minX) / b.GridWidth : 0f;
            float ch = b.GridHeight > 0 ? (maxY - minY) / b.GridHeight : 0f;
            left = minX + b.X0 * cw;
            bottom = maxY - (b.Y1 + 1) * ch;
            top = maxY - b.Y0 * ch;
            width = b.Columns * cw;
        }

        /// <summary>
        /// 那一塊的寬（給 ChooseForm 判斷放不放得下、長名稱換行；用那一塊的寬，不用整個物品的寬）：物品外框寬 × 那一塊的格數 ÷ 整個物品的格數。
        /// 拿不到物品的寬（無限大）時照舊是無限大。
        /// </summary>
        internal static float BlockWidth(float itemWidth, ModuleBlock b) =>
            float.IsInfinity(itemWidth) || b.GridWidth <= 0 ? itemWidth : itemWidth * b.Columns / b.GridWidth;
    }
}
