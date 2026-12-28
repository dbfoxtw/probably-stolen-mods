using System;
using System.Collections.Generic;
using System.Globalization;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>魚是哪一種物品（1.6.0 第 ② 段）：一窩魚卵、一窩魚苗、一隻成魚（幼年、亞成年、成年、老年都算；死魚也是這種，另外看 FishFacts.Dead）。</summary>
    enum FishForm { Roe, Fry, Fish }

    /// <summary>
    /// 動物的性別：None＝沒有性別（魚卵、魚苗；遊戲 GetLocGender 回 Neutral），Male、Female 照 FISH_SEX_TAG（"FEMALE" 是雌，其他是雄，照遊戲）。
    /// 也是西文、波蘭文狀態字的文法性別（LocGenderHelper.LocGender 的 Neutral、Male、Female，順序一樣）。老鼠第 ③ 段共用。
    /// </summary>
    enum AnimalSex { None, Male, Female }

    /// <summary>
    /// 「顯示魚的體重和肉量」：成魚第一行寫體重、肉量（宰殺時拿到的肉的熱量，遊戲 GetMeatKcal）、兩個都寫，或都不寫。
    /// 存名稱（settings.json 的 ShowFishWeightAndMeat），名稱定了不改；宣告順序就是下拉選單的順序。預設 Meat。
    /// </summary>
    enum FishWeightMode { Off, Weight, Meat, Both }

    /// <summary>
    /// 魚身上寫的狀態：照嚴重程度排（不照遊戲 AquacultureHelper.AddStatusLine 的順序；FishRules.StatusOf 取第一個成立的）。
    /// 不寫死亡（死魚只寫體重和肉量）、成熟、僅可養殖。LowWaterSevere＝水量不足而且低於需水的一半（遊戲的淡紅；LowWater 是黃）：字一樣，顏色、⚠ 與先後不同。
    /// Recovering 要留在最後（FishReader.StatusSlots 照它算快取的大小）。
    /// </summary>
    enum FishStatus { None, NoWater, LowWaterSevere, Toxic, Suffocating, Starving, LowWater, Polluted, Hungry, Fertilized, Unfertilized, Gravid, Recovering }

    /// <summary>
    /// 一隻魚（一窩魚卵、魚苗）判斷要的事實（FishReader 從遊戲讀；離線測試直接建）。值型別：常駐那條路每 0.25 秒每隻魚讀一次，不配置。
    /// 種類的數字（需水、健康上限、廢棄物門檻）在讀的時候照 FishSpecies 填好，這裡不碰遊戲型別。
    /// </summary>
    struct FishFacts
    {
        public FishForm Form;
        /// <summary>
        /// 死魚（FISH_IS_DEAD_TAG）：資訊框只照「顯示魚的體重和肉量」寫體重、剩餘肉量（1.14.0 以前什麼都不寫），
        /// 不畫 ⚠ ✓、沒有狀態，取過名的照舊另外畫名稱。只有成魚會有死的（魚卵、魚苗死了直接消失）。
        /// </summary>
        public bool Dead;
        /// <summary>自己的（GeneralHelper.IsItemOwned）：客人的魚字照寫、不畫 ⚠ ✓（Claude 定的 3）。</summary>
        public bool Owned;
        /// <summary>
        /// 在循環水養殖系統的魚缸裡（parentInventory 是 RAS_TANK_GRID_TAG 的格子、往上找得到 RAS_TAG 的養殖系統；遊戲 GetHostRAS 不是 null）。
        /// 不在的照遊戲一律窒息中（魚卵除外，WillSuffocateTonight），也不看水。
        /// </summary>
        public bool InTank;
        /// <summary>放在飼料分配器裡等著混合：魚自己不畫 ⚠、分配器也不算（Claude 定的 5）；字照寫。只有成魚放得進去。</summary>
        public bool InDispenser;
        /// <summary>魚卵已受精（FISH_FERTILIZED_TAG）。</summary>
        public bool Fertilized;
        /// <summary>挨餓（FISH_IS_STARVING_TAG：晚上吃完還是 0）。</summary>
        public bool Starving;
        /// <summary>鱘魚懷卵（遊戲 IsGravid：成年起，魚卵克數 ≥ 該階段體重 × eggLoadBodyRatio）。</summary>
        public bool Gravid;
        /// <summary>鱘魚恢復中（成年起、會長魚卵、健康 &lt; 上限 × eggRegrowHealthRatio：魚卵暫停長）。</summary>
        public bool Recovering;
        /// <summary>這種魚不怕髒水（陰溝羅非魚 ignoresWaste）：不寫有毒、受汙染。</summary>
        public bool IgnoresWaste;
        public AnimalSex Sex;
        /// <summary>年齡（FISH_AGE_TAG，天）與體重（克，遊戲 GetWeightGrams 的算法：照長進身體的熱量換算）。只有成魚用。</summary>
        public int Age, WeightGrams;
        /// <summary>
        /// 肉量（千卡，遊戲 GetMeatKcal 的算法：FishRules.MeatKcal）。只有成魚、而且這一輪要寫肉量時才讀（FishReader.Read 的 meat），其他時候是 0。
        /// 死魚是剩餘肉量（FISH_CARCASS_KCAL_TAG，FishReader.Carcass）。
        /// </summary>
        public int MeatKcal;
        /// <summary>魚苗還要幾天長成幼魚（遊戲提示框 aquaculture_fry_count 的算法：max(0, 幼年起始日 − 年齡)）。</summary>
        public int FryDays;
        public float Hunger, MaxHunger, Health, MaxHealth;
        /// <summary>水質受汙染、水體有毒的門檻（廢棄物 %；遊戲 GetWasteDamagePercent／GetWasteDeathPercent，植皮羅非魚減半）。</summary>
        public float WasteDamagePercent, WasteDeathPercent;
    }

    /// <summary>
    /// 一缸的事實：每台養殖系統每輪算一次（ReadContext 的快取，FishReader.TankOf），缸裡的每隻魚共用。
    /// </summary>
    struct TankFacts
    {
        /// <summary>
        /// 今晚缺電（Claude 定的 1）：照 mod 自己對宿主養殖系統的判斷（原因是缺電，含早充；MachineRules.RasSuffocates），
        /// 不用遊戲 WillSuffocateTonight 的「現在電池夠不夠」，魚的 ⚠ 和養殖系統本身的缺電一致。
        /// </summary>
        public bool Suffocates;
        /// <summary>水箱格裡有東西（遊戲 GetWaterSlot(...).childItem 不是 null）；沒有是無水。</summary>
        public bool HasWaterTank;
        /// <summary>水箱的液體總量（ml，遊戲 GetWaterMl：總量 µl ÷ 1000 取整）與缸裡活的（含魚卵、魚苗）需水加總（遊戲 GetTotalWaterNeedMl）。</summary>
        public int WaterMl, NeedMl;
        /// <summary>廢棄物佔水箱總量的 %（遊戲 GetWastePercent）。</summary>
        public float WastePercent;
    }

    /// <summary>
    /// 魚（1.6.0 第 ② 段）：狀態字、⚠ ✓、資訊框的行。不碰 Unity，離線測試也編這個檔。
    /// 讀法在 FishReader（碰遊戲的那一半）；判斷的條件照抄遊戲（出處寫在各方法），遊戲改了要跟著改。老鼠（第 ③ 段，RatRules）共用 AnimalSex、
    /// 動物頁的四個開關、HP 的百分比與字（HpPercent、HpText、HpSegment、兩個門檻）、年齡體重的字（AgeWeightText）、
    /// 一行好幾種顏色的組法（Segments、Colored、Hex）。
    /// </summary>
    static class FishRules
    {
        /// <summary>飢餓：飢餓值低於上限的 75%（遊戲 AddStatusLine 的 maxHunger * 0.75f）。</summary>
        internal const float HungryRatio = 0.75f;
        /// <summary>水量不足低於需水的一半是淡紅（遊戲 AddStatusLine 的 0.5f；也是 ApplyWaterChecks 的 WATER_DEATH_RATIO：今晚全缸死）。</summary>
        internal const float SevereWaterRatio = 0.5f;
        /// <summary>
        /// HP 低於 60% 才寫、低於 25% 紅字與 ⚠（遊戲提示框健康條的 Yellow、LightRed 門檻，AddHealthLine）。比的是寫出來的百分比
        /// （HpPercent，四捨五入）：遊戲用 float 比 health &lt; max × 0.6f；照寫出來的數字比的話一定對得上「低於 60%」（Claude 定的 9：不會出現「HP 60%」）。
        /// 所以健康 59.5/100 遊戲是黃色、這裡寫出來是 60、不寫；24.6/100 遊戲是淡紅、這裡寫 HP 25% 橘字、沒有 ⚠。
        /// </summary>
        internal const int HpShowPercent = 60, HpRedPercent = 25;

        /// <summary>
        /// 最重要的一個狀態：照嚴重程度，取第一個成立的：
        /// 死亡（不寫狀態：死魚只寫體重和肉量）→ 無水 → 水量不足（低於需水一半）→ 水體有毒 → 窒息中 → 挨餓 → 水量不足（一半以上）→ 水質受汙染 → 飢餓
        /// → 魚卵的已受精／未受精 →（成熟、僅可養殖不寫）→ 懷卵 → 恢復中。都沒有回 None。
        /// 為什麼不照遊戲 AddStatusLine（約 2255～2331 行）的順序：遊戲把飢餓、挨餓、水量不足（一半以上）排在無水、水量低於一半、水體有毒前面，
        /// 後三者今晚會讓健康直接歸 0、整缸死（ApplyWaterChecks），照遊戲的話「飢餓又泡在有毒的水裡」的魚只寫橘字「飢餓」。
        /// 條件照遊戲：水的四種只看在缸裡的活魚（缸外的魚不看水，所以缸外的魚卵以外照樣先寫窒息中）；窒息中缸裡看宿主今晚缺電；
        /// 挨餓、飢餓魚卵沒有；水體有毒、受汙染不怕髒水的不寫。
        /// </summary>
        internal static FishStatus StatusOf(FishFacts f, TankFacts t)
        {
            if (f.Dead) return FishStatus.None;
            bool roe = f.Form == FishForm.Roe;
            bool low = false, waste = false;
            if (f.InTank)
            {
                if (!t.HasWaterTank) return FishStatus.NoWater;
                low = t.NeedMl > 0 && t.WaterMl < t.NeedMl;
                if (low && (float)t.WaterMl < (float)t.NeedMl * SevereWaterRatio) return FishStatus.LowWaterSevere;
                waste = !f.IgnoresWaste;
                if (waste && t.WastePercent >= f.WasteDeathPercent) return FishStatus.Toxic;
            }
            if (f.InTank ? t.Suffocates : !roe) return FishStatus.Suffocating;
            if (!roe && f.Starving) return FishStatus.Starving;
            if (low) return FishStatus.LowWater;
            if (waste && t.WastePercent > f.WasteDamagePercent) return FishStatus.Polluted;
            if (!roe && f.Hunger < f.MaxHunger * HungryRatio) return FishStatus.Hungry;
            if (roe) return f.Fertilized ? FishStatus.Fertilized : FishStatus.Unfertilized;
            if (f.Form == FishForm.Fish && f.Gravid) return FishStatus.Gravid;
            if (f.Form == FishForm.Fish && f.Recovering) return FishStatus.Recovering;
            return FishStatus.None;
        }

        /// <summary>狀態字的遊戲 key（名詞照遊戲字串表；西文、波蘭文帶 [g:…|…] 性別，FishReader 照遊戲 LocGenderHelper.Resolve 解）。None 回 null。</summary>
        internal static string StatusKey(FishStatus s) => s switch
        {
            FishStatus.Suffocating => "aquaculture_status_suffocating",
            FishStatus.Starving => "husbandry_status_starving",
            FishStatus.Hungry => "aquaculture_status_hungry",
            FishStatus.NoWater => "aquaculture_status_no_water",
            FishStatus.LowWaterSevere or FishStatus.LowWater => "aquaculture_status_low_water",
            FishStatus.Toxic => "aquaculture_status_toxic_water",
            FishStatus.Polluted => "aquaculture_status_polluted_water",
            FishStatus.Fertilized => "aquaculture_status_fertilized",
            FishStatus.Unfertilized => "aquaculture_status_unfertilized",
            FishStatus.Gravid => "aquaculture_status_gravid",
            FishStatus.Recovering => "aquaculture_status_recovering",
            _ => null,
        };

        /// <summary>
        /// 狀態字的顏色（遊戲的淡紅 → mod 的紅，黃、橘 → mod 的橘，綠 → mod 的綠）。未受精遊戲是青色、mod 沒有對應的顏色，
        /// 用白字（Claude 定的 2：淡藍是名稱的顏色，不用；實機測試時再看）。
        /// </summary>
        internal static LineColor StatusColor(FishStatus s) => s switch
        {
            FishStatus.Suffocating or FishStatus.NoWater or FishStatus.LowWaterSevere or FishStatus.Toxic => LineColor.Red,
            FishStatus.Starving or FishStatus.Hungry or FishStatus.LowWater or FishStatus.Polluted or FishStatus.Recovering => LineColor.Orange,
            FishStatus.Fertilized or FishStatus.Gravid => LineColor.Green,
            _ => LineColor.White,
        };

        /// <summary>
        /// 魚的狀態圖示（不是自己的、死的、放在分配器裡的不畫 ⚠）：
        /// ⚠＝窒息中、挨餓、無水、水量低於需水的一半、水體有毒、HP 低於 25% 其中任何一個成立（黃字的飢餓、水量不足但還有一半以上、
        /// 水質受汙染不畫；鱘魚的恢復中只寫橘字）；✓＝鱘魚懷卵。沒有 💤。
        /// ⚠ 看每一個條件，不只看寫出來的那一個（Claude 定的 8：一次只寫一個字，例如 HP 低於 25% 又飢餓的魚寫橘字「飢餓」、照樣畫 ⚠）。
        /// 魚卵不會窒息（缸外的魚卵什麼都不變），魚苗放在缸外今晚會消失，也算窒息中。
        /// </summary>
        internal static ItemStatus Icons(FishFacts f, TankFacts t)
        {
            if (f.Dead || !f.Owned) return default;
            bool warning = false;
            if (!f.InDispenser)
            {
                bool roe = f.Form == FishForm.Roe;
                warning = (f.InTank ? t.Suffocates : !roe) || !roe && f.Starving || HpPercent(f.Health, f.MaxHealth) < HpRedPercent;
                if (f.InTank)
                {
                    warning |= !t.HasWaterTank || t.NeedMl > 0 && (float)t.WaterMl < (float)t.NeedMl * SevereWaterRatio;
                    warning |= !f.IgnoresWaste && t.WastePercent >= f.WasteDeathPercent;
                }
            }
            bool done = f.Form == FishForm.Fish && f.Gravid;
            return new ItemStatus(warning ? StatusIcon.Warning : StatusIcon.None, done);
        }

        /// <summary>
        /// HP 的百分比：健康 ÷ 上限 × 100、夾在 0～100（照遊戲健康條 AddProgressBar 的比例夾 0～1），**四捨五入**（主線定）。
        /// 捨入照遊戲提示框健康那行的數字（AquacultureHelper.AddHealthLine 約 2436 行，Rev13、Rev16 一樣：`"(" + Mathf.RoundToInt(health) + "/" + ...`）：
        /// Mathf.RoundToInt 是 (int)Math.Round(f)，中間值取偶數（銀行家捨入，44.5 → 44、45.5 → 46），這裡用同一個 Math.Round。
        /// 上限 100 的魚（羅非魚、鰻這類）寫出來的數字就和遊戲的 (45/100) 一樣：先乘 100 再除、用 double 算，float 的健康乘 100 再除 100 剛好回到原值，
        /// 不會因為 float 的誤差差 1（29 ÷ 100 × 100 在 float 是 28.999998）。上限 0 以下、不是有限數時是 0。
        /// 1.6.0 第 ② 段第一版是無條件捨去（健康 44.6/100 寫 HP 44%，遊戲寫 (45/100)），審查後改。
        /// </summary>
        internal static int HpPercent(float health, float max)
        {
            if (!(max > 0f) || float.IsNaN(health) || float.IsInfinity(health) || float.IsInfinity(max)) return 0;
            double pct = Math.Round((double)health * 100.0 / max, MidpointRounding.ToEven);
            if (pct < 0) return 0;
            return pct > 100 ? 100 : (int)pct;
        }

        /// <summary>
        /// 這隻魚讓裝它的箱子畫 ⚠（主線定：箱子只算今晚會死的魚）：自己的、活的、不是魚卵、放在缸外、不在飼料分配器裡。
        /// 照遊戲這種魚今晚窒息（WillSuffocateTonight 對缸外的魚一律成立；魚苗會消失），所以只加 ⚠。魚自己身上的 ⚠ ✓ 照 Icons（不變）：
        /// 缸外懷卵的鱘魚的 ✓、缸外的魚卵（缸外不會死）HP 低於 25% 畫的 ⚠ 都不算到箱子。缸裡的魚合併到養殖系統，不走這裡。
        /// </summary>
        internal static ItemStatus BoxStatus(FishFacts f) =>
            !f.Dead && f.Owned && f.Form != FishForm.Roe && !f.InTank && !f.InDispenser ? new ItemStatus(StatusIcon.Warning, false) : default;

        /// <summary>HP 那段的字：`HP 45%`（9 種語言的前綴都是 csv 的 info_prefix_hp，英、中都寫 HP；不跟「前綴長短」換）。</summary>
        internal static string HpText(Strings s, int percent) => s.Hp + " " + percent.ToString(CultureInfo.InvariantCulture) + "%";

        /// <summary>
        /// 年齡、體重、肉量：有給的照這個順序用半形空白接，`13d 480g 420kcal`、`13天 420kcal`、`480g`；都沒給回 null。
        /// 年齡用剩幾天的短寫法（info_days_short，不跟「前綴長短」換、不分單複數），體重 `g` 各語言一樣，肉量照資訊框現有的熱量寫法
        /// （FeedRules.KcalText：數字和單位不空格，單位照 FeedRules.UnitFor，中文一律 kcal，unit 沒給時用 FeedRules.FallbackUnit）。
        /// 數字不受語系影響。魚與老鼠共用（老鼠沒有肉量）；說明的例子（Tips.AnimalAge、RatWeight、FishWeightAndMeat）用同一個組法。
        /// </summary>
        internal static string AgeWeightText(Strings s, int? age, int? grams, int? meatKcal = null, string unit = null)
        {
            string text = null;
            if (age.HasValue) text = s.Short.DaysText(age.Value);
            if (grams.HasValue) text = Join(text, grams.Value.ToString(CultureInfo.InvariantCulture) + "g");
            if (meatKcal.HasValue) text = Join(text, FeedRules.KcalText(meatKcal.Value, unit ?? FeedRules.FallbackUnit));
            return text;
        }

        static string Join(string a, string b) => a == null ? b : a + " " + b;

        /// <summary>這一輪的設定要不要在成魚第一行寫體重（「顯示魚的體重和肉量」選體重或都寫）。</summary>
        internal static bool WritesWeight(Display d) => d.FishWeight == FishWeightMode.Weight || d.FishWeight == FishWeightMode.Both;

        /// <summary>這一輪的設定要不要在成魚第一行寫肉量（選肉量或都寫）：FishReader 照它決定讀不讀吃下的熱量。</summary>
        internal static bool WritesMeat(Display d) => d.FishWeight == FishWeightMode.Meat || d.FishWeight == FishWeightMode.Both;

        /// <summary>
        /// 肉量（千卡），照遊戲 AquacultureHelper.GetMeatKcal（101-Rev5 約 571～584 行）：
        /// FloorToInt(Max(0, 吃下的熱量 FISH_KCAL_EATEN_TAG − 魚卵克數 FISH_EGG_GRAMS_TAG × eggKcalPerGram) × conversionEfficiency)。
        /// 全部用 float 算（和遊戲一樣；升成 double 的話乘出來剛好落在整數邊上時會差 1），每一步明確轉回 float，不讓中間值保留較高精度。
        /// 遊戲 Mathf.Max(0f, NaN) 會留下 NaN；這裡 NaN 當 0。乘出來不是有限數（壞掉的 tag）時寫 0。宰殺照這個數切肉（遊戲 BreakDownMeat）。
        /// </summary>
        internal static int MeatKcal(float eatenKcal, float eggGrams, float eggKcalPerGram, float conversionEfficiency)
        {
            float eggKcal = (float)(eggGrams * eggKcalPerGram);
            float feed = (float)(eatenKcal - eggKcal);
            if (!(feed > 0f)) feed = 0f;
            float meat = (float)(feed * conversionEfficiency);
            if (float.IsNaN(meat) || float.IsInfinity(meat)) return 0;
            return (int)Math.Floor(meat);
        }

        /// <summary>
        /// 魚的資訊框（開關是動物頁的四個，「顯示動物的年齡和體重」拆成年齡與魚的體重和肉量）。
        /// 死魚另外組（CarcassLines）。
        /// - 成魚第一行：像素 ♂ ♀（「顯示動物的性別」；LineKind.Male／Female，LabelRenderer 在行首畫，字不含符號）＋年齡（「顯示動物的年齡」）
        ///   ＋體重、肉量（「顯示魚的體重和肉量」）＋`HP 45%`（「顯示動物的健康值」，低於 60% 才寫、低於 25% 紅字、其他橘字；
        ///   從狀態那行搬上來）：「♂ 13天 420kcal HP 45%」。年齡、體重、肉量是同一段白字（AgeWeightText），沒有前綴、長短一樣。
        ///   只開性別時只有符號（有 HP 時「♂ HP 45%」）。幼魚（2×1）放不下時照決定 306 讓字伸出物品一點、一行寫完。
        /// - 魚苗第一行：還要幾天長成幼魚（剩幾天的字，照「前綴長短」：長 `剩2天`、短 `2天`；跟著「顯示動物的年齡」）＋HP。「6尾」不寫。
        ///   魚苗、魚卵沒有體重、肉量。
        /// - 狀態那行（「顯示動物的狀態」；魚卵的受精也是）放在第一行上面（取代「第二行是狀態」：有條件才出現的狀態疊在上面，
        ///   同一缸並排的魚第一行才對齊）。沒有第一行時（魚卵；魚苗關掉年齡；成魚的性別、年齡、體重和肉量都關）HP 照舊接在這一行的最後（主線定的）。
        /// 一行有兩種顏色時是有格式標籤的行（Segments：顏色用 &lt;color&gt;）；只有一種時是一般的行。
        /// 年齡、體重、肉量的行沒有前綴、長短一樣，不觸發 ChooseForm 的換短、拆兩行（魚苗的天數照剩幾天只會換短）。整行沒東西就沒有那行；全沒有是空的清單。
        /// statusText＝狀態字（FishReader 照遊戲語言與性別取好的；status 是 None 時不用）。unit＝熱量的單位（FeedReader.UnitText；沒給用 kcal）。
        /// </summary>
        internal static List<Line> Lines(Strings s, FishFacts f, FishStatus status, string statusText, Display d, string unit = null)
        {
            if (f.Dead) return CarcassLines(s, f, d, unit);
            var lines = new List<Line>(2);
            string hp = HpSegment(s, f.Health, f.MaxHealth, d, out var hpColor);
            Line? first = null;
            if (f.Form == FishForm.Fish)
            {
                bool sex = d.AnimalSex && f.Sex != AnimalSex.None;
                string age = AgeWeightText(s, d.AnimalAge ? f.Age : (int?)null, WritesWeight(d) ? f.WeightGrams : (int?)null,
                    WritesMeat(d) ? f.MeatKcal : (int?)null, unit);
                if (sex || age != null)
                {
                    var kind = !sex ? LineKind.Normal : f.Sex == AnimalSex.Female ? LineKind.Female : LineKind.Male;
                    first = Segments(kind, age, LineColor.White, hp, hpColor).Value;
                }
            }
            else if (f.Form == FishForm.Fry && d.AnimalAge) first = FryLine(s, f.FryDays, hp, hpColor);
            bool st = d.AnimalStatus && status != FishStatus.None && !string.IsNullOrEmpty(statusText);
            // 狀態那行在第一行上面；沒有第一行時 HP 接在狀態那行
            var state = Segments(LineKind.Normal, st ? statusText : null, StatusColor(status), first.HasValue ? null : hp, hpColor);
            if (state.HasValue) lines.Add(state.Value);
            if (first.HasValue) lines.Add(first.Value);
            return lines;
        }

        /// <summary>
        /// 死魚的資訊框：照「顯示魚的體重和肉量」一行白字：體重 `480g`、肉量 `420kcal`、都寫 `480g 420kcal`，不顯示時回 null
        /// （和 1.14.0 以前一樣不畫；取過名的照舊畫名稱）。和活魚第一行同一個寫法（AgeWeightText，單位同樣照「顯示熱量」那行）。
        /// 肉量是剩餘肉量（FishFacts.MeatKcal 對死魚讀的是 FISH_CARCASS_KCAL_TAG）：同缸餓了的魚會吃，數字跟著變少，和遊戲提示框「剩餘肉量」對得上。
        /// 不寫性別、年齡、HP、狀態。不是成魚時（不會有死的）回 null。
        /// </summary>
        static List<Line> CarcassLines(Strings s, FishFacts f, Display d, string unit)
        {
            if (f.Form != FishForm.Fish) return null;
            string text = AgeWeightText(s, null, WritesWeight(d) ? f.WeightGrams : (int?)null, WritesMeat(d) ? f.MeatKcal : (int?)null, unit);
            return text == null ? null : new List<Line>(1) { Line.Of(text, LineColor.White, LineKind.Normal) };
        }

        /// <summary>
        /// 魚苗的第一行：剩幾天照「前綴長短」（長 `剩2天`、短 `2天`），有 HP 時接在後面「剩2天 HP 45%」（長短換的時候 HP 那段不變）。
        /// 兩種顏色時是有格式標籤的行、長短各一份（Line.Colored 的 shortText），放不下時照決定 48 換短。
        /// </summary>
        static Line FryLine(Strings s, int days, string hp, LineColor hpColor)
        {
            string longDays = s.DaysText(days), shortDays = s.Short.DaysText(days);
            if (hp == null) return new Line(longDays, shortDays);
            string tail = " " + Colored(hp, hpColor);
            return Line.Colored(Colored(longDays, LineColor.White) + tail, Colored(shortDays, LineColor.White) + tail, LineColor.White, LineKind.Normal);
        }

        /// <summary>
        /// HP 那段：「顯示動物的健康值」開著、寫出來的百分比低於 60% 時是 `HP 45%`，其他回 null。color＝低於 25% 紅、其他橘。
        /// 老鼠（RatRules.Lines）共用。
        /// </summary>
        internal static string HpSegment(Strings s, float health, float max, Display d, out LineColor color)
        {
            int pct = HpPercent(health, max);
            color = pct < HpRedPercent ? LineColor.Red : LineColor.Orange;
            return d.AnimalHealth && pct < HpShowPercent ? HpText(s, pct) : null;
        }

        /// <summary>
        /// 一行好幾段、各自的顏色（老鼠共用）：null 的段落跳過，段落之間一個空白。剩一段時是一般的行（那段的顏色）；兩段以上時每段包
        /// &lt;color&gt;，是有格式標籤的行（Line.Colored：行的顏色是第一段的，種類 Normal 時是 Rich）。kind＝Male／Female 時行首畫 ♂ ♀，
        /// 一段都沒有也照樣有這行（只有符號）；Normal 時一段都沒有回 null。
        /// 狀態字是遊戲字串表的字、HP 與年齡體重是 mod 的字，沒有玩家打的字，打開格式標籤不會被改到排版（只管玩家取的名稱）。
        /// </summary>
        internal static Line? Segments(LineKind kind, string a, LineColor ca, string b, LineColor cb, string c = null, LineColor cc = LineColor.White)
        {
            int n = (a != null ? 1 : 0) + (b != null ? 1 : 0) + (c != null ? 1 : 0);
            if (n == 0) return kind == LineKind.Normal ? (Line?)null : Line.Of("", LineColor.White, kind);
            if (n == 1)
            {
                string only = a ?? b ?? c;
                var color = a != null ? ca : b != null ? cb : cc;
                return Line.Of(only, color, kind);
            }
            var first = a != null ? ca : cb;
            string text = null;
            if (a != null) text = Colored(a, ca);
            if (b != null) text = text == null ? Colored(b, cb) : text + " " + Colored(b, cb);
            if (c != null) text = text + " " + Colored(c, cc);
            return Line.Colored(text, text, first, kind);
        }

        /// <summary>
        /// 一段有顏色的字（有格式標籤的行裡用）：`&lt;color=#FF6E64&gt;字&lt;/color&gt;`。內容都是遊戲字串表或 mod 的字，沒有玩家打的字，
        /// 打開格式標籤不會被改到排版（只管玩家取的名稱）。
        /// </summary>
        internal static string Colored(string text, LineColor c) => "<color=#" + Hex(c) + ">" + text + "</color>";

        /// <summary>
        /// mod 的顏色寫成格式標籤用的 16 進位（和 LabelRenderer 的 Color32 同一組數字；離線測試比對 LabelRenderer 的原始碼）：
        /// 白 (240,240,240)、紅 (255,110,100)、橘 (255,170,80)、綠 (170,235,170)；老鼠的基因（第 ③ 段）另外用遊戲提示框的兩色
        /// GameGreen (122,157,74)、GameRed (192,125,125)，絕育的灰 (150,150,150)；1.13.0 槍的口徑與大小同一行的口徑那欄用淡藍 NameBlue
        /// (140,230,240，和名稱同一個 NameColor）。名稱行（Name）不會出現在有格式標籤的行裡，用不到，當白。
        /// </summary>
        internal static string Hex(LineColor c) => c switch
        {
            LineColor.NameBlue => "8CE6F0",
            LineColor.Red => "FF6E64",
            LineColor.Orange => "FFAA50",
            LineColor.Green => "AAEBAA",
            LineColor.GameGreen => "7A9D4A",
            LineColor.GameRed => "C07D7D",
            LineColor.Grey => "969696",
            _ => "F0F0F0",
        };

        /// <summary>
        /// 缸裡的魚合併到循環水養殖系統（照合併）：任何一隻（含魚卵、魚苗）⚠ → 養殖系統 ⚠（本來的 💤 換成 ⚠），
        /// 任何一隻 ✓（鱘魚懷卵）→ 加 ✓。warnings、done 是缸裡畫得出 ⚠、✓ 的魚的數目（FishRules.Icons，不是自己的、死的已經不算）。
        /// 魚造成的 ⚠ 不加原因行（Claude 定的 4）：只改狀態圖示。
        /// 決定 366 起養殖系統拆成機器、動物兩部分：MachineRules.WithFish 用它併到什麼都沒有的一份（原始的動物部分），沒給設定時（畫的兩條路目前都有給，留著保險）
        /// ItemReader.MachineStatus 用它把兩部分直接併；畫的時候照 IconSettings.WithAnimals 各自換算再合併。
        /// </summary>
        internal static ItemStatus MergeIntoRas(ItemStatus ras, int warnings, int done)
        {
            if (warnings <= 0 && done <= 0) return ras;
            var icon = warnings > 0 ? StatusIcon.Warning : ras.Icon;
            return new ItemStatus(icon, ras.Done || done > 0, icon == StatusIcon.Idle && ras.EmptyIdle, ras.Ready, ras.Mind, ras.Programmer);
        }
    }
}
