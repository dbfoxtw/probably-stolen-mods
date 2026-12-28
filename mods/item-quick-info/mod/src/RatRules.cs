using System;
using System.Collections.Generic;
using System.Globalization;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 老鼠身上寫的狀態：照嚴重程度排（RatRules.StatusOf 取第一個成立的）：挨餓 → 生病 → 過度擁擠 2、3 → 朊病毒病 → 免疫力低下 → 過度擁擠 1。
    /// Overcrowding＝過度擁擠 1 級、OvercrowdingSevere＝2、3 級（字一樣、帶等級，先後不同）。懷孕不在這裡（「再幾天會生」的進度不是問題，
    /// 另外接在狀態後面，RatRules.Lines）。不寫死亡（屍體只寫體重與朊病毒病）、抓痕、成熟、絕育（絕育另外寫在最後一行）、免疫力強、流產。
    /// 加狀態時 RatReader 的字快取（遊戲的字：RatReader.SlotOf 的格子、WordSlots 的格數；mod 自己的字：ModWordCache 一組）一起加。
    /// </summary>
    enum RatStatus { None, Starving, Diseased, OvercrowdingSevere, Prion, Immunocompromised, Overcrowding }

    /// <summary>
    /// 「顯示生病的老鼠」「顯示朊病毒病」的三選一（設定 ShowRatDisease、ShowRatPrion）：Off＝不顯示（那個狀態當作不存在）；
    /// Text（預設）＝只寫字；Warning＝寫字並畫 ⚠。存名稱，不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum RatAlertMode { Off, Text, Warning }

    /// <summary>
    /// 「顯示老鼠的基因和絕育」（設定 ShowRatGenes；1.6.0 第 ③ 段實測後取代「基因掃描器開著時」）：都不看基因掃描器。
    /// Off＝基因和絕育都不寫；NeuteredOnly＝絕育的老鼠最後一行灰字「絕育」，其他老鼠不多行；GenesOrNeutered（預設）＝寫勾選的基因，
    /// 絕育的不寫基因、改寫「絕育」。存名稱，不要改；宣告順序就是下拉選單的順序。開發中存的 WithScanner、Always 讀不懂，退回預設（1.6.0 還沒發布，不搬）。
    /// </summary>
    enum RatGenesMode { Off, NeuteredOnly, GenesOrNeutered }

    /// <summary>
    /// 「基因顯示哪個值」（設定 RatGeneValue）：Average（預設）＝兩份等位值的平均 (A+B)÷2（遊戲 GeneticHelper.GetExpressedValue，
    /// 提示框的數字；不讀 tag &lt;ID&gt;）；Best、Worst＝兩份裡好的、差的那份（飢餓速度越低越好）。不看基因掃描器、隨時有效（水質一律寫真實值的先例）。存名稱，不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum RatGeneValueMode { Average, Best, Worst }

    /// <summary>
    /// 老鼠的七個基因（設定 RatGenesShown 的位元：第 i 項是 1 &lt;&lt; i）。順序就是資訊框裡的順序（長 仔 免 健 壽 餓 繁），
    /// 也是設定存的名稱（逗號接），不要改。
    /// </summary>
    enum RatGene { Growth, Litter, Immunity, MaxHealth, Longevity, Hunger, Fertility }

    /// <summary>
    /// 一隻老鼠判斷要的事實（RatReader 從遊戲讀；離線測試直接建）。值型別：常駐那條路每 0.25 秒每隻讀一次，不配置。
    /// 只讀用得到的（RatReader.Read 的 lines、icons）：沒讀的欄位是預設值。
    /// </summary>
    struct RatFacts
    {
        /// <summary>
        /// 屍體（ANIMAL_IS_DEAD_TAG）：資訊框只寫體重，帶朊病毒病的上面多一行「朊病毒病」（1.14.0 以前什麼都不寫），
        /// 不畫 ⚠，取過名的照舊另外畫名稱。屍體只讀體重、朊病毒病與（有朊病毒病時）性別（RatReader.Carcass），其他欄位是預設值。
        /// </summary>
        public bool Dead;
        /// <summary>自己的（GeneralHelper.IsItemOwned）：客人的字照寫、不畫 ⚠。</summary>
        public bool Owned;
        /// <summary>
        /// 在飼料分配器裡等著混合：直接裝它的物品有 FEED_DISPENSER_TAG（MachineFeedDispenser 的儲存格收 ANIMAL_ITEM_TAG，
        /// 活老鼠也收；格子小，放幾隻就擁擠 2～3 級）。不畫 ⚠（字照寫），全店快照算箱子時分配器也不算牠的 ⚠（Icons 回空的，StoreScan 跳過）。
        /// 只在要畫圖示或算快照時找（RatReader.Read 的 icons）。
        /// </summary>
        public bool InDispenser;
        /// <summary>性別（ANIMAL_SEXE_TAG：遊戲 GetSexeDisplay 只認 "MALE" 是雄，其他是雌）。所有老鼠出生就有性別。</summary>
        public AnimalSex Sex;
        /// <summary>年齡（ANIMAL_AGE_TAG，天；新生鼠沒有這個 tag，讀到 0）與體重（ANIMAL_WEIGHT_TAG，照提示框 Mathf.RoundToInt）。</summary>
        public int Age, WeightGrams;
        /// <summary>健康（ANIMAL_HEALTH_TAG）與上限（基因決定的最大健康的目前值，GeneticHelper.GetCurrentStat 的算法）。</summary>
        public float Health, MaxHealth;
        /// <summary>免疫力的目前值（加成後，GetCurrentStat 的算法）：低於 ImmunocompThreshold 是免疫力低下。只在要寫狀態時讀。</summary>
        public float Immunity;
        /// <summary>挨餓、生病、朊病毒病、絕育、懷孕（IsTag）。絕育只在「顯示老鼠的基因和絕育」不是 Off 時讀。</summary>
        public bool Starving, Diseased, Prion, Neutered, Pregnant;
        /// <summary>體內還有牲畜免疫血清（IngesterHelper 開關的 CURRENT_PART_LIVESTOCK_IMMUNITY_INGESTER_ACTIVE）：不寫生病、也不畫生病的 ⚠。</summary>
        public bool Serum;
        /// <summary>所在格子的擁擠等級 0～3（遊戲 GetAnimalOvercrowdingLevel；格槽是 0）。只在要寫狀態或畫圖示時讀。</summary>
        public int Overcrowding;
        /// <summary>懷孕的進度與懷孕期（照提示框 husbandry_tooltip_pregnancy_days 的 Mathf.RoundToInt 取整）。</summary>
        public int PregnancyDays, GestationDays;
    }

    /// <summary>
    /// 一隻老鼠的基因（RatReader 從遊戲讀，出生後不會變、每隻快取一份；離線測試直接建）。陣列的位置照 RatGene。
    /// A、B＝兩份等位值（&lt;ID&gt;_ALLELE_A／_B，加成前）。平均（表現值）從這兩份算（RatRules.Average，照遊戲 GetExpressedValue），
    /// 不讀 tag &lt;ID&gt;：開發工具的劇本只改等位值時 &lt;ID&gt; 還是舊值，提示框的數字也是從兩份等位值算的。
    /// </summary>
    sealed class RatGenes
    {
        public readonly float[] A = new float[RatRules.GeneCount], B = new float[RatRules.GeneCount];
    }

    /// <summary>
    /// 動物籠（animal_cage）判斷要的事實：自己的、耐久（CAGE_HEALTH_TAG）與上限（CAGE_MAX_HEALTH_TAG）。
    /// </summary>
    struct CageFacts
    {
        public bool Owned;
        public int Health, MaxHealth;
    }

    /// <summary>
    /// 老鼠（1.6.0 第 ③ 段）：狀態字、⚠、資訊框的行、基因那行、動物籠與捕鼠夾。
    /// 不碰 Unity，離線測試也編這個檔。讀法在 RatReader（碰遊戲的那一半）；判斷的條件照抄遊戲（出處寫在各方法），遊戲改了要跟著改。
    /// 和魚共用的：♂ ♀ 的行種類（LineKind.Male／Female）、年齡體重的字（FishRules.AgeWeightText）、
    /// HP 的百分比與字（FishRules.HpPercent、HpText、HpSegment：四捨五入、比門檻用寫出來的數）、一行好幾種顏色（FishRules.Segments、Colored、Hex）。
    /// </summary>
    static class RatRules
    {
        /// <summary>免疫力低下的門檻（AnimalSpecies.Rat.immunityRegenThreshold＝25；遊戲提示框 currentStat &lt; immunityRegenThreshold）。</summary>
        internal const float ImmunocompThreshold = 25f;
        /// <summary>擁擠到這一級起每晚會咬死一隻（⚠）、狀態排在朊病毒病前面。</summary>
        internal const int SevereCrowding = 2;
        /// <summary>動物籠耐久低於這個（嚴格小於）時老鼠每晚會逃（遊戲 AnimalCage.GetEscapeChance 的 num &gt;= 20 回 0）：⚠ 與原因「耐久低」。</summary>
        internal const int CageLowDurability = 20;

        /// <summary>
        /// 最重要的一個狀態：照嚴重程度取第一個成立的：
        /// 挨餓 → 生病 → 過度擁擠 2、3 級 → 朊病毒病 → 免疫力低下 → 過度擁擠 1 級。都沒有回 None。
        /// 屍體只看朊病毒病（切出來的肉也帶病；挨餓、生病、擁擠、免疫力低下死後沒有意義，又生病又有朊病毒病的只寫朊病毒病）：
        /// 有、而且「顯示朊病毒病」不是不顯示時回 Prion，其他回 None。
        /// 朊病毒病排在它造成的免疫力低下前面（朊病毒病讓免疫永久扣 20%）；選「寫字並顯示警告」時排在它前面的挨餓、生病、擁擠 2、3 本身都是 ⚠，
        /// 畫 ⚠ 的原因一定看得到。生病是個別的，排在整籠的擁擠 2、3 前面（擁擠同籠其他隻和籠子上都看得到）。擁擠 1 級只扣繁殖力、排最後。
        /// 懷孕不在這裡（Lines 另外接在後面）。
        /// 生病、朊病毒病照它們的設定：Off 時那個狀態當作不存在、往下一個找；體內有牲畜免疫血清時生病也當作不存在。
        /// 條件照遊戲 CreateItemTooltip（約 1366～1428 行）：挨餓 ANIMAL_IS_STARVING_TAG、生病 ANIMAL_DISEASED_TAG、朊病毒病 ANIMAL_PRION_TAG、
        /// 免疫力低下 GetCurrentStat(免疫) &lt; immunityRegenThreshold、擁擠 GetAnimalOvercrowdingLevel(parentInventory)。
        /// </summary>
        internal static RatStatus StatusOf(RatFacts f, RatAlertMode disease, RatAlertMode prion)
        {
            if (f.Dead) return prion != RatAlertMode.Off && f.Prion ? RatStatus.Prion : RatStatus.None;
            if (f.Starving) return RatStatus.Starving;
            if (ShowsDisease(f, disease)) return RatStatus.Diseased;
            if (f.Overcrowding >= SevereCrowding) return RatStatus.OvercrowdingSevere;
            if (prion != RatAlertMode.Off && f.Prion) return RatStatus.Prion;
            if (f.Immunity < ImmunocompThreshold) return RatStatus.Immunocompromised;
            if (f.Overcrowding > 0) return RatStatus.Overcrowding;
            return RatStatus.None;
        }

        /// <summary>生病照設定算不算（不是 Off、生病了、體內沒有免疫血清）。</summary>
        static bool ShowsDisease(RatFacts f, RatAlertMode disease) => disease != RatAlertMode.Off && f.Diseased && !f.Serum;

        /// <summary>
        /// 狀態字的遊戲 key（名詞照遊戲字串表；西文、波蘭文帶 [g:…|…] 性別，RatReader 照遊戲的 Status() 用 LocGenderHelper.Resolve 解）。None 回 null。
        /// 免疫力低下（英文的 Immunocompromised 太長，蓋到旁邊那隻；mod 自己的 csv info_status_low_immunity，Strings.LowImmunity）與
        /// 朊病毒病（西文、俄文的原字比 3×1 老鼠寬；info_status_prion，Strings.Prion）畫的字不是遊戲的：這兩個 key 只是對照
        /// （其他語言的 csv 照抄這兩個 key 的原字），RatReader 不拿它們取字。
        /// </summary>
        internal static string StatusKey(RatStatus s) => s switch
        {
            RatStatus.Starving => "husbandry_status_starving",
            RatStatus.Diseased => "husbandry_status_diseased",
            RatStatus.OvercrowdingSevere or RatStatus.Overcrowding => "husbandry_status_overcrowding",
            RatStatus.Prion => "husbandry_status_prion",
            RatStatus.Immunocompromised => "husbandry_status_immunocomp",
            _ => null,
        };

        /// <summary>
        /// 絕育的遊戲 key（Neutered｜绝育｜絕育）。決定 377 起畫的字是 mod 自己的（csv 的 info_status_neutered，Strings.Neutered：
        /// 俄文的原字比 3×1 老鼠寬），這個 key 只是對照（其他語言的 csv 照抄它的原字），RatReader、Tips 不拿它取字。
        /// </summary>
        internal const string NeuteredKey = "husbandry_status_neutered";

        /// <summary>懷孕的遊戲 key（接在狀態後面「懷孕 2/3」，字照遊戲、取法和狀態字一樣照性別）。</summary>
        internal const string PregnantKey = "husbandry_status_pregnant";

        /// <summary>
        /// 狀態字的顏色（照遊戲換成 mod 的，淡紅 → 紅、黃與橘 → 橘、綠 → 綠）：挨餓、免疫力低下是遊戲的橘；
        /// 生病、過度擁擠、朊病毒病是淡紅。懷孕（不在 RatStatus 裡）是綠（PregnancyColor）。
        /// </summary>
        internal static LineColor StatusColor(RatStatus s) => s switch
        {
            RatStatus.Starving or RatStatus.Immunocompromised => LineColor.Orange,
            RatStatus.Diseased or RatStatus.OvercrowdingSevere or RatStatus.Overcrowding or RatStatus.Prion => LineColor.Red,
            _ => LineColor.White,
        };

        /// <summary>懷孕那段的顏色（遊戲的綠 → mod 的綠）。</summary>
        internal const LineColor PregnancyColor = LineColor.Green;

        /// <summary>
        /// 老鼠的 ⚠：一律算挨餓、擁擠 2 級以上、寫出來的 HP 低於 25%；生病照設定（Warning、而且體內沒有免疫血清）、
        /// 朊病毒病照設定（Warning）。⚠ 看每一個條件，不只看寫出來的那一個（照魚的 Claude 定的 8）。沒有 ✓、沒有 💤。
        /// 不是自己的、屍體、飼料分配器裡的不畫（屍體的朊病毒病選「寫字並顯示警告」也只寫字）。動物頁四個開關不管 ⚠：「顯示動物的狀態」關掉時生病設成 Warning 照樣畫。
        /// </summary>
        internal static ItemStatus Icons(RatFacts f, RatAlertMode disease, RatAlertMode prion)
        {
            // 飼料分配器裡等著混合的：每個 ⚠ 條件都不畫；全店快照的箱子照這個回空的跳過，分配器也不算
            if (f.Dead || !f.Owned || f.InDispenser) return default;
            bool warning = f.Starving || f.Overcrowding >= SevereCrowding || FishRules.HpPercent(f.Health, f.MaxHealth) < FishRules.HpRedPercent
                || disease == RatAlertMode.Warning && f.Diseased && !f.Serum
                || prion == RatAlertMode.Warning && f.Prion;
            return warning ? new ItemStatus(StatusIcon.Warning, false) : default;
        }

        /// <summary>
        /// 老鼠的資訊框。屍體另外組（CarcassLines）。由上往下〔狀態＋懷孕, 第一行, 基因或絕育〕
        /// （取代「第二行是狀態」：只把狀態那行移到最上面，基因留在最後一行）：
        /// - 狀態那行：狀態（一個，照順序）後面接懷孕「生病 懷孕 2/3」（兩段都跟著「顯示動物的狀態」、各自的顏色，懷孕綠字）。
        ///   沒有第一行時（性別、年齡、體重都關）HP 照舊接在這一行的最後「生病 懷孕 2/3 HP 45%」（主線定的）。
        /// - 第一行：像素 ♂ ♀（「顯示動物的性別」）＋年齡 `5天`（「顯示動物的年齡」）＋體重 `350g`（「顯示老鼠的體重」）＋`HP 45%`
        ///   （「顯示動物的健康值」：低於 60% 才寫、低於 25% 紅字、其他橘字；從狀態那行搬上來）：「♀ 5天 350g HP 45%」，和魚的成魚同一個組法。
        ///   只開體重「♀ 350g」、只開年齡「♀ 5天」、只開性別時「♀ HP 45%」。
        /// - 最後一行：基因或絕育（「顯示老鼠的基因和絕育」）：Off 不寫；NeuteredOnly 只在絕育的老鼠寫灰字「絕育」；
        ///   GenesOrNeutered 寫勾選的基因（GeneLine），絕育的不寫基因、改寫「絕育」。一項都沒勾時沒絕育的沒有那行、絕育的照寫「絕育」。
        /// statusText＝狀態字（RatReader 照遊戲語言、性別、擁擠等級取好的；status 是 None 時不用），pregnantText＝遊戲的「懷孕」（照性別；
        /// 沒懷孕或「顯示動物的狀態」關著時不用），neuteredText＝「絕育」（mod 自己的字 Strings.Neutered，照性別）。genes 是 null（沒讀）時沒有基因那行。
        /// owned＝店裡擁有的掃描器：掃描器頁「要求有基因掃描器」勾著又沒有基因掃描器時，最佳、最差改用平均（ScannerRules.GeneValue）；
        /// 沒勾或選平均時不看它。呼叫端只在要判斷時才問全店（不用問時給 None）；沒給是 All（舊的呼叫照設定）。
        /// </summary>
        internal static List<Line> Lines(Strings s, RatFacts f, RatStatus status, string statusText, string pregnantText, Display d, RatGenes genes, string neuteredText,
            ScannerSet owned = ScannerSet.All)
        {
            if (f.Dead) return CarcassLines(s, f, status, statusText, d);
            var lines = new List<Line>(3);
            string hp = FishRules.HpSegment(s, f.Health, f.MaxHealth, d, out var hpColor);
            bool sex = d.AnimalSex && f.Sex != AnimalSex.None;
            // 年齡跟「顯示動物的年齡」、體重跟老鼠頁的「顯示老鼠的體重」；老鼠沒有肉量（宰殺照體重切，體重就是肉量）
            string age = FishRules.AgeWeightText(s, d.AnimalAge ? f.Age : (int?)null, d.RatWeight ? f.WeightGrams : (int?)null);
            bool first = sex || age != null;
            bool st = d.AnimalStatus && status != RatStatus.None && !string.IsNullOrEmpty(statusText);
            bool preg = d.AnimalStatus && f.Pregnant && !string.IsNullOrEmpty(pregnantText);
            // 狀態＋懷孕那行在第一行上面；沒有第一行時 HP 接在這行
            var state = FishRules.Segments(LineKind.Normal, st ? statusText : null, StatusColor(status),
                preg ? PregnancyWord(pregnantText, f) : null, PregnancyColor, first ? null : hp, hpColor);
            if (state.HasValue) lines.Add(state.Value);
            if (first)
            {
                var kind = !sex ? LineKind.Normal : f.Sex == AnimalSex.Female ? LineKind.Female : LineKind.Male;
                lines.Add(FishRules.Segments(kind, age, LineColor.White, hp, hpColor).Value);
            }
            var last = GenesOrNeutered(s, f, d, genes, neuteredText, owned);
            if (last.HasValue) lines.Add(last.Value);
            return lines;
        }

        /// <summary>
        /// 屍體的資訊框：由上往下〔朊病毒病, 體重〕。
        /// - 體重（「顯示老鼠的體重」）：白字 `350g`，和活老鼠第一行的體重同一個寫法（AgeWeightText）。不寫性別符號、年齡、HP（死了健康是 0，寫出來只會是 HP 0%）、
        ///   基因、絕育、懷孕：死後沒有用，只寫體重也和活的分得開。生病死的照寫體重、不換成切得到的肉（和遊戲提示框的體重對得上）。
        /// - 朊病毒病（「顯示動物的狀態」開著、status 是 Prion：StatusOf 照「顯示朊病毒病」判斷）：字與顏色和活老鼠的狀態那行一樣。
        ///   切出來的肉也帶病、肉塊的提示框不寫有沒有病，切之前是最後看得出來的時候。
        /// 兩個都沒有時回 null（和 1.14.0 以前一樣不畫；取過名的照舊畫名稱）。
        /// </summary>
        static List<Line> CarcassLines(Strings s, RatFacts f, RatStatus status, string statusText, Display d)
        {
            bool prion = d.AnimalStatus && status == RatStatus.Prion && !string.IsNullOrEmpty(statusText);
            string weight = d.RatWeight ? FishRules.AgeWeightText(s, null, f.WeightGrams) : null;
            if (!prion && weight == null) return null;
            var lines = new List<Line>(2);
            if (prion) lines.Add(Line.Of(statusText, StatusColor(RatStatus.Prion), LineKind.Normal));
            if (weight != null) lines.Add(Line.Of(weight, LineColor.White, LineKind.Normal));
            return lines;
        }

        /// <summary>
        /// 最後一行：「顯示老鼠的基因和絕育」是 Off 時沒有；絕育的（NeuteredOnly、GenesOrNeutered 都是）灰字「絕育」；
        /// 沒絕育的只有 GenesOrNeutered 寫勾選的基因（一項都沒勾、genes 是 null 時沒有）。不看基因掃描器開沒開；
        /// 掃描器頁「要求有基因掃描器」勾著時看店裡擁有沒有（owned，沒有時最佳、最差改用平均）。
        /// </summary>
        static Line? GenesOrNeutered(Strings s, RatFacts f, Display d, RatGenes genes, string neuteredText, ScannerSet owned)
        {
            if (d.RatGenes == RatGenesMode.Off) return null;
            if (f.Neutered) return string.IsNullOrEmpty(neuteredText) ? (Line?)null : new Line(neuteredText, LineColor.Grey);
            return d.RatGenes == RatGenesMode.GenesOrNeutered
                ? GeneLine(s, genes, d.RatGenesShown, ScannerRules.GeneValue(d.RatGeneValue, d.RequireGeneScanner, owned)) : null;
        }

        /// <summary>
        /// 這隻要不要讀基因那行用的東西（RatReader.Read）：GenesOrNeutered、有勾任何一項、沒絕育。NeuteredOnly 只讀 ANIMAL_NEUTERED_TAG、不讀基因。
        /// </summary>
        internal static bool WritesGenes(Display d, bool neutered) => d.RatGenes == RatGenesMode.GenesOrNeutered && (d.RatGenesShown & AllGenes) != 0 && !neutered;

        /// <summary>
        /// 懷孕那段的字「懷孕 2/3」（遊戲的懷孕＋空格＋進度／懷孕期，數字照提示框 husbandry_tooltip_pregnancy_days 的 Mathf.RoundToInt）。
        /// 全寫、不簡寫。
        /// </summary>
        internal static string PregnancyWord(string pregnantText, RatFacts f) => pregnantText + " " + PregnancyText(f.PregnancyDays, f.GestationDays);

        /// <summary>懷孕的進度「2/3」。數字不受語系影響。</summary>
        internal static string PregnancyText(int days, int gestation) =>
            days.ToString(CultureInfo.InvariantCulture) + "/" + gestation.ToString(CultureInfo.InvariantCulture);

        // ── 基因──

        internal const int GeneCount = 7;

        /// <summary>
        /// 七個基因的 tag（RatGene 的順序；AnimalSpecies.Rat.geneticTraitIDs 的那七個）。&lt;ID&gt;_ALLELE_A／_B 是兩份等位值，
        /// &lt;ID&gt;_BONUS／_BONUS_PERCENT 是加成（GeneticHelper 的字尾常數）；&lt;ID&gt; 本身（遊戲存的表現值）不讀（RatGenes）。
        /// </summary>
        internal static readonly string[] GeneTags =
        {
            "ANIMAL_GROWTH_RATE_TAG", "ANIMAL_LITTER_SIZE_TAG", "ANIMAL_IMMUNITY_TAG", "ANIMAL_MAX_HEALTH_TAG",
            "ANIMAL_LONGEVITY_TAG", "ANIMAL_HUNGER_RATE_TAG", "ANIMAL_FERTILITY_TAG",
        };

        /// <summary>種的基礎值（AnimalSpecies.Rat.geneticBaseValues；顏色和它比）。遊戲改了要跟著改（離線測試寫死同一組）。</summary>
        internal static readonly float[] GeneBase = { 1f, 3f, 30f, 100f, 1f, 65f, 50f };

        /// <summary>
        /// 小數位數（主線定的）：生長速度、壽命 2 位，預期產仔數 1 位，其他（免疫力、最大健康值、飢餓速度、繁殖力）整數；
        /// 決定 336 的例子 `長1.12 仔3.2 免33` 定了前三項（只定縮寫）。
        /// 提示框一律最多 2 位（Mathf.Round(x × 100) ÷ 100）；這裡照數字的大小少寫幾位，一行才放得下。
        /// </summary>
        internal static readonly int[] GeneDecimals = { 2, 1, 0, 0, 2, 0, 0 };

        /// <summary>越高越好（HusbandryHelper.StatHigherIsBetter：只有飢餓速度是 false）。</summary>
        internal static bool HigherIsBetter(RatGene g) => g != RatGene.Hunger;

        /// <summary>預設勾的三項（生長速度、預期產仔數、免疫力，3×1 的老鼠一行剛好放得下）。</summary>
        internal const int DefaultGenesShown = (1 << (int)RatGene.Growth) | (1 << (int)RatGene.Litter) | (1 << (int)RatGene.Immunity);

        /// <summary>
        /// 一個基因要寫的值（加成前）：平均＝兩份等位值的平均（Average）；最佳、最差＝兩份等位值裡好的、差的那份（飢餓速度越低越好）。
        /// 不看基因掃描器開沒開：遊戲只在掃描器開著時寫兩份等位值，這裡照決定 117（水質一律寫真實值）的先例直接寫；
        /// 掃描器頁「要求有基因掃描器」勾著又沒有時，呼叫端（GenesOrNeutered）先經 ScannerRules.GeneValue 換成平均。
        /// </summary>
        internal static float GeneValue(RatGenes g, RatGene gene, RatGeneValueMode mode)
        {
            int i = (int)gene;
            if (mode == RatGeneValueMode.Average) return Average(g, gene);
            float hi = Math.Max(g.A[i], g.B[i]), lo = Math.Min(g.A[i], g.B[i]);
            bool better = mode == RatGeneValueMode.Best;
            return better == HigherIsBetter(gene) ? hi : lo;
        }

        /// <summary>
        /// 兩份等位值的平均（表現值，加成前）：照遊戲 GeneticHelper.GetExpressedValue（約 23 行）的 (A + B) / 2f，就是提示框的數字。
        /// RatReader.CurrentStat（最大健康、免疫力的目前值）也從這裡算。
        /// </summary>
        internal static float Average(RatGenes g, RatGene gene)
        {
            int i = (int)gene;
            return (g.A[i] + g.B[i]) / 2f;
        }

        /// <summary>
        /// 顏色：和種的基礎值比，好 5% 以上綠（LineColor.GameGreen）、差 5% 以上紅（GameRed）、其他白。
        /// 綠是遊戲提示框的 LightGreen (122,157,74)，和 DNA 資料碟同色（看示意圖選的）：遊戲掃描器的好其實是 ColorPalette.Green (84,129,0)
        /// （HusbandryHelper.GetStatCompareColor），在黑底的資訊框上太暗。紅是 LightRed (192,125,125)，和遊戲掃描器一樣。
        /// 照遊戲 HusbandryHelper.GetStatCompareColor（約 143 行，private）的門檻與等號：value &gt; base × 1.05f 高、value &lt; base × 0.95f 低（剛好 5% 不算），
        /// 飢餓速度反過來（StatHigherIsBetter 是 false）。比的是沒捨入的值（遊戲也拿等位值本身比）。
        /// 不看基因掃描器：平均值本來就寫在提示框，和基礎值比只是算術。
        /// </summary>
        internal static LineColor GeneColor(RatGene gene, float value)
        {
            float b = GeneBase[(int)gene];
            bool higher = HigherIsBetter(gene);
            if (value > b * 1.05f) return higher ? LineColor.GameGreen : LineColor.GameRed;
            if (value < b * 0.95f) return higher ? LineColor.GameRed : LineColor.GameGreen;
            return LineColor.White;
        }

        /// <summary>
        /// 數字的寫法：先照位數四捨五入（和遊戲提示框的 Mathf.Round 一樣：float 乘 10 的次方、Math.Round 中間值取偶數），再去掉尾端的 0
        /// （1.10 寫 1.1、3.0 寫 3），照遊戲提示框 float.ToString() 的樣子。小數點一律「.」：用整數拼，不受語系影響（照 Rules.PurityText；
        /// 英文介面只能用遊戲字型有的字）。
        /// </summary>
        internal static string GeneNumber(float value, int decimals)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) value = 0f;
            long scale = decimals == 2 ? 100 : decimals == 1 ? 10 : 1;
            float scaled = value * scale;
            long n = (long)Math.Round((double)scaled, MidpointRounding.ToEven);
            bool negative = n < 0;
            if (negative) n = -n;
            long whole = n / scale, frac = n % scale;
            int digits = decimals;
            while (digits > 0 && frac % 10 == 0)
            {
                frac /= 10;
                digits--;
            }
            string text = whole.ToString(CultureInfo.InvariantCulture);
            if (digits > 0) text += "." + frac.ToString(CultureInfo.InvariantCulture).PadLeft(digits, '0');
            return negative && n != 0 ? "-" + text : text;
        }

        /// <summary>一項的字：縮寫緊接數字「長1.12」「G1.12」。說明的例子（Tips.RatGenes）用同一個組法。</summary>
        internal static string GeneItemText(Strings s, RatGene gene, float value) => s.Genes[(int)gene] + GeneNumber(value, GeneDecimals[(int)gene]);

        /// <summary>
        /// 基因那行：勾了的項目照固定順序（長 仔 免 健 壽 餓 繁），項目之間一個空白；每一項的縮寫跟著數字的顏色
        /// （Claude 定的：「長1.12」整段一個顏色，一眼看得出哪一項好壞）。整行是有格式標籤的行（LineKind.Rich），每一項各自包 &lt;color&gt;，
        /// 白的也包（行的顏色是白）；比物品寬時照「長名稱換行」換行（Line.Wraps，有格式標籤的行只在項目之間的空白斷，Rules.WithWrappedLines）。
        /// 一項都沒勾、genes 是 null 時回 null。
        /// </summary>
        internal static Line? GeneLine(Strings s, RatGenes genes, int shown, RatGeneValueMode mode)
        {
            if (genes == null || (shown & AllGenes) == 0) return null;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < GeneCount; i++)
            {
                if ((shown & (1 << i)) == 0) continue;
                var gene = (RatGene)i;
                float v = GeneValue(genes, gene, mode);
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(FishRules.Colored(GeneItemText(s, gene, v), GeneColor(gene, v)));
            }
            return Line.Wrapping(sb.ToString(), LineColor.White, LineKind.Rich);
        }

        /// <summary>七項全勾的位元遮罩（0～127）。</summary>
        internal const int AllGenes = (1 << GeneCount) - 1;

        /// <summary>
        /// 七個基因的全名的遊戲 key（決定 350：設定視窗「顯示哪些基因」的小按鈕滑上去顯示；1.13.0 起寫在子清單的每一行「全名（縮寫）」，決定 747；順序照 RatGene）：遊戲字串表（Mechanic）的 husbandry_stat_*，
        /// 繁殖力是提示框那行的 husbandry_tooltip_fertility（帶冒號與空白，GeneFullName 去掉）。
        /// </summary>
        internal static readonly string[] GeneNameKeys =
        {
            "husbandry_stat_growth_rate", "husbandry_stat_litter_size", "husbandry_stat_immunity", "husbandry_stat_max_health",
            "husbandry_stat_longevity", "husbandry_stat_hunger_rate", "husbandry_tooltip_fertility",
        };

        /// <summary>
        /// 遊戲給的全名整理成提示框的字：去掉頭尾空白（含法文的不斷行空白 U+00A0：「Taux de croissance 」「Fertilité : 」），
        /// 再去掉尾端的冒號「:」「：」（繁殖力的「Fertility: 」「繁殖力： 」、俄文的「Скорость наступления голода:」），去完再去一次空白。
        /// 取到空的、或等於 key 本身（字串表還沒載入時遊戲回 key）回 null：不掛提示，視窗照樣打得開。
        /// </summary>
        internal static string GeneFullName(string word, string key)
        {
            if (string.IsNullOrEmpty(word) || string.Equals(word, key, StringComparison.Ordinal)) return null;
            string t = word.Trim();
            while (t.Length > 0 && (t[t.Length - 1] == ':' || t[t.Length - 1] == '：')) t = t.Substring(0, t.Length - 1).Trim();
            return t.Length == 0 ? null : t;
        }

        // ── 動物籠與捕鼠夾──

        /// <summary>籠子的耐久低：自己的、耐久嚴格小於 CageLowDurability（20；遊戲每隻老鼠每晚會逃的門檻）。</summary>
        internal static bool CageLow(CageFacts f) => f.Owned && f.Health < CageLowDurability;

        /// <summary>
        /// 籠子的原因行：耐久低時資訊框最上面（名稱後面，和機器的原因同一個位置）一行橘字「耐久低」，跟著「顯示耐久度」（主線定的：和耐久那行同一個開關）。
        /// 不是自己的、耐久夠、開關關著時回 null。耐久那行本身照任何物品的耐久度那行（ItemExtras，Rules.ExtraLines：剩 1/4 以下橘字）。
        /// 是原因行（Line.Reason）：熱度接在它（與飼料的原因）下面。
        /// </summary>
        internal static Line? CageReason(Strings s, CageFacts f, Display d) =>
            d.Durability && CageLow(f) ? Line.Reason(s.LowDurability) : (Line?)null;

        /// <summary>
        /// 籠子的耐久那行用的 ItemExtras 欄位：籠子的耐久不是 DURABILITY_TAG，照遊戲 AnimalCage 讀 CAGE_HEALTH_TAG／CAGE_MAX_HEALTH_TAG（int），
        /// 寫法和任何物品的耐久度那行一樣（只寫剩多少、剩 1/4 以下橘字、上限 0 以下不寫）。
        /// </summary>
        internal static void CageDurability(ItemExtras x, CageFacts f)
        {
            x.HasDurability = true;
            x.Durability = f.Health;
            x.DurabilityMax = f.MaxHealth;
        }
    }
}
