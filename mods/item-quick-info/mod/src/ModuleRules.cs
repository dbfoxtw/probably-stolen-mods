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
        /// 三項都是 0 回 false（不畫這行）。
        /// </summary>
        internal static bool PickBonus(int performance, int efficiency, int quality, out ModuleStat stat, out int value)
        {
            stat = ModuleStat.Performance;
            value = 0;
            bool found = false;
            Consider(ModuleStat.Performance, performance, ref found, ref stat, ref value);
            Consider(ModuleStat.Efficiency, efficiency, ref found, ref stat, ref value);
            Consider(ModuleStat.Quality, quality, ref found, ref stat, ref value);
            return found;
        }

        /// <summary>照順序看一項：不是 0、而且比目前選的大（嚴格大於，平手留著前面的）才換。</summary>
        static void Consider(ModuleStat s, int v, ref bool found, ref ModuleStat stat, ref int value)
        {
            if (v == 0 || found && v <= value) return;
            found = true;
            stat = s;
            value = v;
        }

        /// <summary>
        /// 數值的字：帶正負號的百分比「+16%」「-5%」。正數加 +（和遊戲提示框一樣），負號照 mod 其他負數用 ASCII 的「-」
        /// （電力收支的 -8kJ、錢的 -6₡）；0 不會傳進來（PickBonus 不算 0），照寫「0%」。不受語系影響。
        /// </summary>
        internal static string BonusText(int value) =>
            (value > 0 ? "+" : value < 0 ? "-" : "") + Math.Abs((long)value).ToString(CultureInfo.InvariantCulture) + "%";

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
        /// 三項都是 0 回 null（不是要畫的那一行）。
        /// </summary>
        internal static Line? BonusLine(Strings s, int performance, int efficiency, int quality)
        {
            if (!PickBonus(performance, efficiency, quality, out var stat, out int value)) return null;
            string prefix = Prefix(s, stat);
            return Line.Prefixed(prefix, prefix, BonusText(value), value < 0 ? LineColor.Orange : LineColor.White, LineKind.ModuleBonus);
        }

        /// <summary>
        /// 模組的行（ItemReader.ReadBody 的「模組」那種）：「顯示模組加成」不是「不顯示」時，三項不全是 0 就有加成那一行；
        /// 是「數值＋效果」時加成上面再接效果（effect1、effect2，ItemReader 讀好、EffectLine 排好的；沒有效果是 null），
        /// 行序是效果 1、效果 2、加成（加成那行一直貼著那一塊的底邊，並排的模組數字在同一個高度，效果往上疊）。
        /// 「數值」時就算傳了效果也不寫。一行都沒有回 null（和其他種類一樣，名稱與任何物品都有的行另外接）。
        /// 只有效果、沒有加成行（自學習演算法的模組一開始三項都是 0，不畫加成）時照樣回效果：效果的行種類是 LineKind.ModuleEffect，
        /// 資訊框一樣擺在決定 203 的那一塊。
        /// </summary>
        internal static List<Line> Lines(Strings s, Display d, int performance, int efficiency, int quality, Line? effect1 = null, Line? effect2 = null)
        {
            if (d.ModuleBonus == ModuleBonusMode.Off) return null;
            bool effects = d.ModuleBonus == ModuleBonusMode.ValuesAndEffects;
            var bonus = BonusLine(s, performance, efficiency, quality);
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
        internal static Line? EffectLine(Strings s, string id, string gameName)
        {
            if (string.IsNullOrEmpty(id)) return null;
            int i = EffectIndex(id);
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
        internal static void BlockCorner(float minX, float minY, float maxX, float maxY, ModuleBlock b, out float left, out float bottom, out float width)
        {
            float cw = b.GridWidth > 0 ? (maxX - minX) / b.GridWidth : 0f;
            float ch = b.GridHeight > 0 ? (maxY - minY) / b.GridHeight : 0f;
            left = minX + b.X0 * cw;
            bottom = maxY - (b.Y1 + 1) * ch;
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
