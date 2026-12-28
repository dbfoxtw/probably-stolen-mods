using System.Runtime.CompilerServices;
using UnityEngine;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 從遊戲讀老鼠、動物籠、捕鼠夾（1.6.0 第 ③ 段）：一隻老鼠的事實（RatFacts）、基因（RatGenes，每隻快取一份）、
    /// 狀態字（遊戲的字；免疫力低下、朊病毒病、絕育是 mod 自己的字，ModWord），與籠子的耐久、捕鼠夾抓到了沒。判斷與排字在不碰 Unity 的 RatRules；這裡只讀，不改任何東西。
    /// tag 的數字、字串經 ItemReader.TagInt／TagFloat／TagString 讀（遊戲的 ReadTag*，不配置、不建 tag）。
    /// 效能（常駐那條路每 0.25 秒每隻讀一次，一籠最多約 40 隻）：遊戲的 public 方法（GeneticHelper.GetCurrentStat、GetExpressedValue、
    /// HusbandryHelper.GetSpecies…）都走 GetTagReadonly（每次複製一份、Rev13 上 tag 不存在時還會建一個；GetCurrentStat 每次串 3 個 tag 名稱），
    /// 這裡用 IsTag 與 ItemReader 的 TagInt／TagFloat／TagString 照抄遊戲的算式（出處寫在各處），tag 名稱是事先串好的常數。
    /// 等位值出生後不會變（只在建立與出生時寫），每隻讀一次存在 _genes；
    /// 擁擠等級每個格子一輪算一次（ReadContext.CrowdOf）。1.6.0 第 ④ 段的飼料模擬也從這裡拿飢餓速度（HungerRate）。
    /// </summary>
    static class RatReader
    {
        /// <summary>HusbandryHelper 的 tag 常數（老鼠）。</summary>
        const string AnimalTag = "ANIMAL_ITEM_TAG", DeadTag = "ANIMAL_IS_DEAD_TAG", SexTag = "ANIMAL_SEXE_TAG", AgeTag = "ANIMAL_AGE_TAG",
            WeightTag = "ANIMAL_WEIGHT_TAG", HealthTag = "ANIMAL_HEALTH_TAG", StarvingTag = "ANIMAL_IS_STARVING_TAG", DiseasedTag = "ANIMAL_DISEASED_TAG",
            PrionTag = "ANIMAL_PRION_TAG", NeuteredTag = "ANIMAL_NEUTERED_TAG", PregnantTag = "ANIMAL_PREGNANT_TAG",
            ProgressTag = "ANIMAL_PREGNANT_PROGRESS_TAG", GestationTag = "ANIMAL_GESTATION_PERIOD_TAG";
        /// <summary>雄性（ANIMAL_SEXE_TAG 的值；遊戲 GetSexeDisplay 與提示框的文法性別都只認這個，其他都是雌）。</summary>
        const string MaleValue = "MALE";
        /// <summary>
        /// 體內還有牲畜免疫血清：IngesterHelper.Inject 打進去時開、TickIngester 代謝完時關的旗標，
        /// 名稱是 livestock_immunity 那個液體的 currentPart（Liquid.SetIdentifier：「CURRENT_PART_」＋identifier 的大寫）＋INGESTER_ACTIVE_SUFFIX。
        /// </summary>
        const string SerumTag = "CURRENT_PART_LIVESTOCK_IMMUNITY_INGESTER_ACTIVE";
        /// <summary>動物籠（AnimalCage）與捕鼠夾（RatTrap）的 tag。</summary>
        const string CageTag = "CAGE_TAG", CageHealthTag = "CAGE_HEALTH_TAG", CageMaxHealthTag = "CAGE_MAX_HEALTH_TAG", TrapTag = "MOUSE_TRAP_TAG";
        /// <summary>飼料分配器（MachineFeedDispenser.FEED_DISPENSER_TAG；儲存格收 ANIMAL_ITEM_TAG，活老鼠也收）。</summary>
        const string DispenserTag = "FEED_DISPENSER_TAG";

        /// <summary>每個基因的 tag 名稱（GeneticHelper 的字尾），事先串好：照抄 GetCurrentStat 的話每次讀都要串字串。</summary>
        static readonly string[] AlleleA = Suffixed("_ALLELE_A"), AlleleB = Suffixed("_ALLELE_B"), Bonus = Suffixed("_BONUS"), BonusPercent = Suffixed("_BONUS_PERCENT");

        static string[] Suffixed(string suffix)
        {
            var tags = new string[RatRules.GeneCount];
            for (int i = 0; i < tags.Length; i++) tags[i] = RatRules.GeneTags[i] + suffix;
            return tags;
        }

        /// <summary>
        /// 每隻老鼠的基因（等位值出生後不會變）：第一次讀到時存一份，之後查表、不再讀 14 個 float。
        /// 用 ConditionalWeakTable：物品被銷毀（賣掉、宰了、讀檔換掉）後跟著被回收，不留著遊戲物件。
        /// </summary>
        static readonly ConditionalWeakTable<GameItem, RatGenes> _genes = new ConditionalWeakTable<GameItem, RatGenes>();

        /// <summary>是老鼠（identifier 是 rat、有 ANIMAL_ITEM_TAG；AnimalSpecies.All 只登記了老鼠，所以不讀種類的字串 tag）。屍體也是。</summary>
        internal static bool IsRat(GameItem item) => item != null && item.identifier == MachineLogic.RatId && item.IsTag(AnimalTag);

        /// <summary>是動物籠（identifier animal_cage、物品本身有 CAGE_TAG；籠子的格子也有 CAGE_TAG，但它不是物品）。</summary>
        internal static bool IsCage(GameItem item) => item != null && item.identifier == MachineLogic.CageId && item.IsTag(CageTag);

        /// <summary>是捕鼠夾（identifier mouse_trap、有 MOUSE_TRAP_TAG）。</summary>
        internal static bool IsMouseTrap(GameItem item) => item != null && item.identifier == MachineLogic.MouseTrapId && item.IsTag(TrapTag);

        /// <summary>
        /// 一隻老鼠的事實（基因另外從 genes 拿，活的才有；屍體另外由 Carcass 讀）。照遊戲 CreateItemTooltip（HusbandryHelper.cs 約 1305～1428 行）：
        /// - 性別：ANIMAL_SEXE_TAG 是 MALE 是雄、其他是雌（GetSexeDisplay 約 1127 行；用 TagString）。
        /// - 年齡 ANIMAL_AGE_TAG（新生鼠沒有這個 tag：先看 IsTag，沒有是 0；1.8.1 以前 Rev13 的退路要先看才不會替物品建 tag；遊戲寫年齡時一律 Enable）、
        ///   體重 ANIMAL_WEIGHT_TAG（Mathf.RoundToInt，提示框約 1317 行）。
        /// - 健康 ANIMAL_HEALTH_TAG；上限是 GetCurrentStat(ANIMAL_MAX_HEALTH_TAG)（提示框約 1319 行）：((A+B)/2 + BONUS) × (1 + BONUS_PERCENT)（GeneticHelper 約 35 行）。
        /// - 擁擠等級：遊戲 GetAnimalOvercrowdingLevel(parentInventory)（每次走一遍 childItems、新建清單），照格子一輪算一次（ReadContext.CrowdOf）。
        /// - 免疫力：GetCurrentStat(ANIMAL_IMMUNITY_TAG)，同上的算式。
        /// - 懷孕：ANIMAL_PREGNANT_TAG；進度 ANIMAL_PREGNANT_PROGRESS_TAG、懷孕期 ANIMAL_GESTATION_PERIOD_TAG 都 Mathf.RoundToInt（提示框約 1356～1361 行）。
        /// - 絕育：ANIMAL_NEUTERED_TAG（「顯示老鼠的基因和絕育」不是 Off 時讀）。
        /// - 飼料分配器裡：所在的格子往上找到的物品有 FEED_DISPENSER_TAG（ReadContext.ParentOf 照格子快取，和魚一樣不叫 GetParentItem）。
        /// 只讀用得到的（照魚的 where；沒讀的欄位是預設值）。lines＝資訊框照哪份開關讀（null＝不畫字），icons＝要不要讀狀態圖示用的：
        /// - 只要字（完整資訊、狀態圖示關著；lines 給、icons false）：照開關讀：性別（「顯示動物的性別」，狀態字、懷孕與絕育的字也照性別取）、
        ///   年齡（「顯示動物的年齡」）、體重（「顯示老鼠的體重」）、健康與上限（「顯示動物的健康值」）、狀態（「顯示動物的狀態」：挨餓、生病、血清、朊病毒病、免疫力、
        ///   擁擠、懷孕與進度）、絕育（「顯示老鼠的基因和絕育」不是不顯示）。不找分配器。
        /// - 只要圖示（常駐那條路、全店快照：ItemReader.Facts；lines 是 null、icons true）：只讀 ⚠ 用得到的：健康與上限、挨餓、生病、血清、朊病毒病、
        ///   擁擠、分配器。不讀性別、年齡、體重、絕育、免疫力、懷孕。
        /// - 兩個都要（完整資訊、狀態圖示開著）：兩邊都讀。
        /// 基因（genes）只在上限、免疫力或基因那行用得到時拿（第一次讀之後查快取）：基因那行只在「顯示基因或絕育」、有勾任何一項、
        /// 而且沒絕育時要（RatRules.WritesGenes），「只顯示絕育」只讀 ANIMAL_NEUTERED_TAG、不讀基因。不看基因掃描器開沒開；掃描器頁「要求有基因掃描器」勾著時看的是店裡擁有沒有（ItemReader.ReadRat 問，讀法不變：兩份等位值照樣讀）。
        /// </summary>
        internal static RatFacts Read(GameItem item, ReadContext ctx, Display lines, bool icons, out RatGenes genes)
        {
            genes = null;
            var f = new RatFacts { Owned = GeneralHelper.IsItemOwned(item) };
            f.Dead = item.IsTag(DeadTag);
            // 屍體：只要圖示（lines 是 null：常駐那條路、全店快照）時判斷完就回去，屍體不畫 ⚠；要字時只讀體重與朊病毒病
            if (f.Dead) return lines == null ? f : Carcass(item, lines, f);
            bool text = lines != null;
            bool status = text && lines.AnimalStatus, neutered = text && lines.RatGenes != RatGenesMode.Off;
            bool health = icons || text && lines.AnimalHealth;
            // 挨餓、生病、血清、朊病毒病、擁擠：⚠ 與狀態字都用
            bool alerts = icons || status;
            if (neutered) f.Neutered = item.IsTag(NeuteredTag);
            bool geneLine = text && RatRules.WritesGenes(lines, f.Neutered);
            if (health || status || geneLine) genes = GenesOf(item);
            // 性別：符號、狀態字與懷孕的字照性別取；絕育的字只有真的絕育的那隻要（「只顯示絕育」時沒絕育的不多讀）
            if (text && (lines.AnimalSex || status || neutered && f.Neutered))
                f.Sex = ItemReader.TagString(item, SexTag) == MaleValue ? AnimalSex.Male : AnimalSex.Female;
            // 年齡跟「顯示動物的年齡」、體重跟「顯示老鼠的體重」（拆開以前兩個都跟「顯示動物的年齡和體重」）
            if (text && lines.AnimalAge) f.Age = item.IsTag(AgeTag) ? ItemReader.TagInt(item, AgeTag) : 0;
            if (text && lines.RatWeight) f.WeightGrams = Mathf.RoundToInt(ItemReader.TagFloat(item, WeightTag));
            if (health)
            {
                f.Health = ItemReader.TagFloat(item, HealthTag);
                f.MaxHealth = CurrentStat(item, genes, RatGene.MaxHealth);
            }
            if (alerts)
            {
                f.Starving = item.IsTag(StarvingTag);
                f.Diseased = item.IsTag(DiseasedTag);
                f.Serum = item.IsTag(SerumTag);
                f.Prion = item.IsTag(PrionTag);
                f.Overcrowding = ctx.CrowdOf(item.parentInventory);
            }
            if (icons)
            {
                var parent = ctx.ParentOf(item.parentInventory);
                f.InDispenser = parent != null && parent.IsTag(DispenserTag);
            }
            if (!status) return f;
            f.Immunity = CurrentStat(item, genes, RatGene.Immunity);
            f.Pregnant = item.IsTag(PregnantTag);
            if (f.Pregnant)
            {
                f.PregnancyDays = Mathf.RoundToInt(ItemReader.TagFloat(item, ProgressTag));
                f.GestationDays = Mathf.RoundToInt(ItemReader.TagFloat(item, GestationTag));
            }
            return f;
        }

        /// <summary>
        /// 屍體要寫的事實（RatRules.Lines 照這些組）：只讀資訊框用得到的兩樣，其他欄位留預設值。
        /// - 體重（「顯示老鼠的體重」）：和活老鼠同一個讀法（ANIMAL_WEIGHT_TAG，Mathf.RoundToInt）。死了以後體重不再變，切肉也照它算。
        /// - 朊病毒病（「顯示動物的狀態」開著、「顯示朊病毒病」不是不顯示）：ANIMAL_PRION_TAG；真的有時才讀性別（朊病毒病的字照性別取，RatReader.StatusText）。
        /// 挨餓、生病、擁擠、免疫力、懷孕、絕育、健康、基因都不讀（屍體不寫），也不找飼料分配器（屍體不畫 ⚠，RatRules.Icons）。
        /// </summary>
        static RatFacts Carcass(GameItem item, Display lines, RatFacts f)
        {
            if (lines.RatWeight) f.WeightGrams = Mathf.RoundToInt(ItemReader.TagFloat(item, WeightTag));
            if (lines.AnimalStatus && lines.RatPrion != RatAlertMode.Off)
            {
                f.Prion = item.IsTag(PrionTag);
                if (f.Prion) f.Sex = ItemReader.TagString(item, SexTag) == MaleValue ? AnimalSex.Male : AnimalSex.Female;
            }
            return f;
        }

        /// <summary>
        /// 基因的目前值（加成後，遊戲 GeneticHelper.GetCurrentStat 約 35 行）：(表現值 + BONUS) × (1 + BONUS_PERCENT)，表現值是兩份等位值的平均
        /// （GetExpressedValue 約 23 行，從快取的等位值算：RatRules.Average）。加成會因血清、朊病毒病改變，每次讀（加成過才有這兩個 tag：TagFloat 沒有就回 0、不建）。
        /// </summary>
        static float CurrentStat(GameItem item, RatGenes g, RatGene gene)
        {
            int i = (int)gene;
            float expressed = RatRules.Average(g, gene);
            return (expressed + ItemReader.TagFloat(item, Bonus[i])) * (1f + ItemReader.TagFloat(item, BonusPercent[i]));
        }

        /// <summary>
        /// 飢餓速度的目前值（1.6.0 第 ④ 段的飼料模擬：每晚 HusbandryHelper.HandleHunger 扣的 GetCurrentStat(鼠, "ANIMAL_HUNGER_RATE_TAG")，約 599 行）：
        /// 照 CurrentStat 的算式，等位值從基因快取拿、加成兩個 tag 每次讀（打了血清、得了朊病毒病會變）。
        /// </summary>
        internal static float HungerRate(GameItem item) => CurrentStat(item, GenesOf(item), RatGene.Hunger);

        /// <summary>
        /// 這隻老鼠的基因（快取；第一次讀：七個基因各讀兩份等位值 &lt;ID&gt;_ALLELE_A／_B，都用 TagFloat）。表現值 &lt;ID&gt; 不讀：平均照遊戲
        /// GetExpressedValue 從兩份算（RatRules.Average），開發工具的劇本只寫等位值時 &lt;ID&gt; 還是舊值。
        /// 遊戲在建立老鼠（InitGenetics、SetToDefault、PreBuiltItemHelper.CreateRat）與出生時寫，之後不改。
        /// </summary>
        internal static RatGenes GenesOf(GameItem item)
        {
            if (_genes.TryGetValue(item, out var g)) return g;
            g = new RatGenes();
            for (int i = 0; i < RatRules.GeneCount; i++)
            {
                g.A[i] = ItemReader.TagFloat(item, AlleleA[i]);
                g.B[i] = ItemReader.TagFloat(item, AlleleB[i]);
            }
            _genes.Add(item, g);
            return g;
        }

        /// <summary>老鼠的狀態圖示要的事實（ItemReader.Facts、ReadRat 共用）：⚠ 照 RatRules.Icons，生病、朊病毒病當不當 ⚠ 照 ReadContext（三條路都照設定給）。</summary>
        internal static OtherFacts Facts(RatFacts f, ReadContext ctx) =>
            new OtherFacts { Owned = f.Owned, RatWarning = RatRules.Icons(f, ctx.RatDisease, ctx.RatPrion).Icon == StatusIcon.Warning };

        /// <summary>動物籠的狀態圖示要的事實（ItemReader.Facts、ReadBody 共用）：自己的、耐久 &lt; 20（RatRules.CageLow）。</summary>
        internal static OtherFacts Facts(CageFacts c) => new OtherFacts { Owned = c.Owned, CageLow = RatRules.CageLow(c) };

        /// <summary>
        /// 動物籠的耐久（CAGE_HEALTH_TAG、CAGE_MAX_HEALTH_TAG，int；籠子建立時就有，不會替物品建 tag）。
        /// 完整資訊那條路一輪只讀一次（ItemReader.ReadBody 讀好，原因行、狀態圖示、ReadExtras 的耐久那行共用）。
        /// </summary>
        internal static CageFacts Cage(GameItem cage) => new CageFacts
        {
            Owned = GeneralHelper.IsItemOwned(cage),
            Health = ItemReader.TagInt(cage, CageHealthTag),
            MaxHealth = ItemReader.TagInt(cage, CageMaxHealthTag),
        };

        /// <summary>
        /// 捕鼠夾抓到老鼠了：格槽（RatTrap.GetTrapSlot：MachineHelper.GetBodyStorage(trap, 0)，每次收集一次儲存區）的 childItem 是老鼠
        /// （ANIMAL_ITEM_TAG；主線定的：死活都算）。乳酪、空的是 false。
        /// </summary>
        internal static bool TrapCaught(GameItem trap)
        {
            var caught = RatTrap.GetTrapSlot(trap)?.childItem;
            return caught != null && caught.IsTag(AnimalTag);
        }

        // ── 狀態字：遊戲的字照遊戲 CreateItemTooltip 的 Status()（LocGenderHelper.Resolve(GetLocalizedMechanic(key), 性別)）；mod 自己的字照性別解開 ──

        /// <summary>
        /// 遊戲的字的格子：挨餓 0、生病 1、懷孕 2、過度擁擠 1～3 級 3～5（擁擠的字帶等級）。快取是 [格子 × 3 + 性別]。
        /// 免疫力低下、朊病毒病、絕育是 mod 自己的字，另外快取（ModWord）。
        /// </summary>
        const int WordSlots = 6, PregnantSlot = 2, CrowdSlot = 3;
        static string[] _words;
        static string _wordsCode;

        /// <summary>狀態那段的遊戲字的格子；mod 自己的字（免疫力低下、朊病毒病）、None 回 -1。</summary>
        static int SlotOf(RatStatus status, int crowd) => status switch
        {
            RatStatus.Starving => 0,
            RatStatus.Diseased => 1,
            RatStatus.Overcrowding or RatStatus.OvercrowdingSevere => crowd >= 1 && crowd <= 3 ? CrowdSlot + crowd - 1 : -1,
            _ => -1,
        };

        /// <summary>
        /// 狀態字（遊戲語言、老鼠的文法性別；過度擁擠帶等級，遊戲 husbandry_status_overcrowding 的 {0}）。照語言快取（照魚的 FishReader.StatusText）：
        /// 每隻每 0.25 秒都問，不每次查字串表；取到的字是空的或等於 key 本身（字串表還沒載入）時這一次照用、不存。None 回 null。
        /// 免疫力低下（s.LowImmunity，csv 的 info_status_low_immunity）與朊病毒病（s.Prion，info_status_prion）用 mod 自己的字（ModWord）：
        /// 遊戲的原字有幾種語言比 3×1 老鼠寬。懷孕不是狀態，另外 PregnantText。
        /// </summary>
        internal static string StatusText(RatStatus status, int crowd, AnimalSex sex, Strings s)
        {
            if (status == RatStatus.Immunocompromised) return ModWord(LowImmunityWord, s?.LowImmunity, sex);
            if (status == RatStatus.Prion) return ModWord(PrionWord, s?.Prion, sex);
            string key = RatRules.StatusKey(status);
            int slot = SlotOf(status, crowd);
            if (key == null || slot < 0) return null;
            return Cached(slot, key, sex, slot >= CrowdSlot ? crowd : 0);
        }

        /// <summary>懷孕的「懷孕」（遊戲的 husbandry_status_pregnant，照遊戲的取法與性別；進度「 2/3」由 RatRules.PregnancyWord 接），快取同 StatusText。</summary>
        internal static string PregnantText(AnimalSex sex) => Cached(PregnantSlot, RatRules.PregnantKey, sex, 0);

        /// <summary>
        /// 絕育的「絕育」（是 mod 自己的字 s.Neutered，csv 的 info_status_neutered：俄文的遊戲原字比 3×1 老鼠寬），
        /// 照性別解開、快取同免疫力低下（ModWord）。
        /// </summary>
        internal static string NeuteredText(AnimalSex sex, Strings s) => ModWord(NeuteredWord, s?.Neutered, sex);

        /// <summary>mod 自己的一個狀態字照性別解開的字（BySex[性別]）與它是從哪一份 mod 的字解的（Strings 換語言、換繁中、最長字串模式時換成新的一份）。</summary>
        sealed class ModWordCache
        {
            internal string Raw;
            internal readonly string[] BySex = new string[3];
        }

        /// <summary>免疫力低下、朊病毒病、絕育各一組快取。</summary>
        static readonly ModWordCache LowImmunityWord = new ModWordCache(), PrionWord = new ModWordCache(), NeuteredWord = new ModWordCache();

        /// <summary>
        /// mod 自己的狀態字：csv 的字（英文、放不下的幾種語言是短字，其他照抄遊戲的原字；
        /// 西文、法文、俄文的幾個帶 [g:…|…]），照性別用遊戲的 LocGenderHelper.Resolve 解開（和遊戲的字同一個取法，ResolveWord）。
        /// 照 Strings 那份字的參照快取：Strings 換語言時才重建（Strings.For），參照沒變就直接回存著的，常駐那條路不配置。
        /// 中文時繁中 mod 照舊在畫字時轉成繁體；最長字串模式的字由 Loc 換好（第 ⑤ 段量各語言用）。
        /// </summary>
        static string ModWord(ModWordCache c, string raw, AnimalSex sex)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            if (!ReferenceEquals(raw, c.Raw))
            {
                for (int i = 0; i < c.BySex.Length; i++) c.BySex[i] = null;
                c.Raw = raw;
            }
            int slot = (int)sex;
            if (slot < 0 || slot >= c.BySex.Length) slot = 0;
            if (c.BySex[slot] != null) return c.BySex[slot];
            string word = ResolveWord(raw, sex);
            if (!string.IsNullOrEmpty(word)) c.BySex[slot] = word;
            return word;
        }

        /// <summary>
        /// mod 自己的字照老鼠的性別解開 [g:雄|雌|中性]（遊戲的 LocGenderHelper.Resolve；沒有性別時用中性：沒有第三段時遊戲取第一個）。
        /// 設定說明的例子也用這個（Tips.GenderWord，ItemQuickInfoMod.Init 交過去；Tips 不碰遊戲）。
        /// </summary>
        internal static string ResolveWord(string raw, AnimalSex sex)
        {
            var gender = sex == AnimalSex.Male ? LocGenderHelper.LocGender.Male
                : sex == AnimalSex.Female ? LocGenderHelper.LocGender.Female : LocGenderHelper.LocGender.Neutral;
            return LocGenderHelper.Resolve(raw, gender);
        }

        static string Cached(int slot, string key, AnimalSex sex, int crowd)
        {
            string code = GameState.LocaleCode();
            if (code == null) return Word(key, sex, crowd);
            if (_words == null || !string.Equals(code, _wordsCode, System.StringComparison.Ordinal))
            {
                _words = new string[WordSlots * 3];
                _wordsCode = code;
            }
            int i = slot * 3 + (int)sex;
            if (i < 0 || i >= _words.Length) return Word(key, sex, crowd);
            if (_words[i] != null) return _words[i];
            string word = Word(key, sex, crowd);
            // 字串表還沒載入時遊戲的 LocHelper.Get 回 key 本身：這一次照用、不存，下一輪再取（和魚一樣）
            if (!string.IsNullOrEmpty(word) && !string.Equals(word, key, System.StringComparison.Ordinal)) _words[i] = word;
            return word;
        }

        /// <summary>
        /// 遊戲的一個字照性別解開 [g:雄|雌]：沒有參數的用 FishReader.GameWord（同一個取法）；過度擁擠照遊戲
        /// LocGenderHelper.Resolve(LocHelper.GetLocalizedMechanic("husbandry_status_overcrowding", 等級), 性別)（提示框約 1418 行）。
        /// </summary>
        static string Word(string key, AnimalSex sex, int crowd)
        {
            if (crowd <= 0) return FishReader.GameWord(key, sex);
            var gender = sex == AnimalSex.Male ? LocGenderHelper.LocGender.Male : LocGenderHelper.LocGender.Female;
            return LocGenderHelper.Resolve(LocHelper.GetLocalizedMechanic(key, crowd), gender);
        }
    }
}
