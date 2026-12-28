using System.Collections.Generic;
using UnityEngine;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 從遊戲讀魚（1.6.0 第 ② 段）：一隻魚（一窩魚卵、魚苗）的事實（FishFacts）、它所在的那缸的事實（TankFacts），
    /// 和遊戲的狀態字。判斷與排字在不碰 Unity 的 FishRules；這裡只讀，不改任何東西。
    /// tag 的數字、字串經 ItemReader.TagInt／TagFloat／TagString 讀（遊戲的 ReadTag*，不配置、不建 tag）。
    /// 效能（常駐那條路每 0.25 秒每隻魚讀一次）：遊戲的 public 方法（GetHealth、GetHunger、GetWeightGrams、GetSpecies…）都走 GetTagReadonly
    /// （每次複製一份、tag 不存在時還會建一個），這裡改用 IsTag 與 ItemReader 的 TagInt／TagFloat／TagString 照抄遊戲的算式（出處寫在各處）；
    /// 種類照 identifier 查（SpeciesOf，不讀字串 tag）。整缸的事實（宿主、今晚的電、水量、需水、廢棄物）每台養殖系統每輪只算一次，
    /// 存在這一輪的 ReadContext（TankOf）：遊戲的狀態那行每隻魚都重算整缸，照抄的話一缸 n 隻是 n² 次。
    /// </summary>
    static class FishReader
    {
        const string FishTag = "FISH_ITEM_TAG", GroupTag = "FISH_GROUP_TAG", RoeTag = "FISH_ROE_TAG", FryTag = "FISH_FRY_TAG",
            DeadTag = "FISH_IS_DEAD_TAG", StarvingTag = "FISH_IS_STARVING_TAG", FertilizedTag = "FISH_FERTILIZED_TAG", SexTag = "FISH_SEX_TAG",
            AgeTag = "FISH_AGE_TAG", HungerTag = "FISH_HUNGER_TAG", GrownTag = "FISH_KCAL_GROWN_TAG", EatenTag = "FISH_KCAL_EATEN_TAG";
        /// <summary>健康、魚卵克數（飼料的模擬也讀：FeedReader 算鱘魚還要長幾克魚卵，CanGrowEggs、GetEggGrams）。</summary>
        internal const string HealthTag = "FISH_HEALTH_TAG", EggTag = "FISH_EGG_GRAMS_TAG";
        /// <summary>死魚的剩餘肉量（AquacultureHelper.FISH_CARCASS_KCAL_TAG，int）。</summary>
        const string CarcassKcalTag = "FISH_CARCASS_KCAL_TAG";
        /// <summary>魚缸的格子（MachineRAS.RAS_TANK_GRID_TAG）、循環水養殖系統（RAS_TAG）、飼料分配器（MachineFeedDispenser.FEED_DISPENSER_TAG）。</summary>
        const string TankGridTag = "RAS_TANK_GRID_TAG", RasTag = "RAS_TAG", DispenserTag = "FEED_DISPENSER_TAG";
        /// <summary>雌性（FISH_SEX_TAG 的值；遊戲 GetLocGender 只認這個，其他都是雄）。</summary>
        const string FemaleValue = "FEMALE";
        /// <summary>廢棄物（AddWaste 把水轉成的液體，遊戲 GetWastePercent 讀它的 currentPart）。</summary>
        const string WasteLiquid = "organic_waste";

        /// <summary>
        /// identifier → 種類（魚卵 roeIdentifier、魚苗 fryIdentifier、成魚 fishIdentifier；FishSpecies.All 的每一種），第一次用到時建。
        /// FishSpecies.All 的數目變了（別的 mod 加了種類）就重建。
        /// </summary>
        static Dictionary<string, FishSpecies> _species;
        static int _speciesCount = -1;

        /// <summary>
        /// 這個物品是魚（一窩魚卵、魚苗、一隻成魚或死魚）的話，它的種類；不是回 null。照 identifier 查（遊戲的 GetSpecies 讀 FISH_SPECIES_TAG 字串、
        /// 每次複製），再看遊戲認魚的 tag（FISH_ITEM_TAG 或 FISH_GROUP_TAG，AquacultureHelper.IsFish／IsGroup）。大部分的物品查字典就結束。
        /// </summary>
        internal static FishSpecies SpeciesOf(GameItem item)
        {
            if (item == null || item.identifier == null) return null;
            var all = FishSpecies.All;
            if (_species == null || _speciesCount != all.Count)
            {
                var map = new Dictionary<string, FishSpecies>();
                foreach (var sp in all.Values)
                {
                    if (sp == null) continue;
                    if (!string.IsNullOrEmpty(sp.roeIdentifier)) map[sp.roeIdentifier] = sp;
                    if (!string.IsNullOrEmpty(sp.fryIdentifier)) map[sp.fryIdentifier] = sp;
                    if (!string.IsNullOrEmpty(sp.fishIdentifier)) map[sp.fishIdentifier] = sp;
                }
                _species = map;
                _speciesCount = all.Count;
            }
            if (!_species.TryGetValue(item.identifier, out var species)) return null;
            return item.IsTag(FishTag) || item.IsTag(GroupTag) ? species : null;
        }

        /// <summary>放在魚缸的格子裡（遊戲 AquacultureHelper.IsInTank：parentInventory 有 RAS_TANK_GRID_TAG）。全店快照算箱子時先用它跳過缸裡的魚。</summary>
        internal static bool InTank(GameItem item) => item?.parentInventory != null && item.parentInventory.IsTag(TankGridTag);

        /// <summary>
        /// 一隻魚的事實與它所在的那缸（不在缸裡時 tank 是預設值）。照遊戲：
        /// - 種類的數字照 FishSpecies（飢餓、健康的上限、廢棄物門檻 GetWasteDamagePercent／GetWasteDeathPercent：只讀種類的欄位，不讀 tag）。
        /// - 年齡 FISH_AGE_TAG（TagInt）；成魚的階段 FishSpecies.GetStage(年齡)（遊戲 AquacultureHelper.GetStage 約 251 行，魚卵、魚苗看 tag）。
        /// - 體重照遊戲 GetWeightGrams（約 269 行）→ GetWeightForBodyKcal(種類, GetGrownBodyKcal)：長進身體的熱量 FISH_KCAL_GROWN_TAG
        ///   減掉魚卵克數 FISH_EGG_GRAMS_TAG × eggKcalPerGram（GetGrownBodyKcal 約 586 行，最少 0），兩個 float 用 TagFloat 讀，換算叫遊戲 public 的
        ///   GetWeightForBodyKcal（只用種類與熱量算，曲線遊戲自己快取）。
        /// - 性別：有 FISH_SEX_TAG 才有（魚卵、魚苗沒有），值是 FEMALE 是雌、其他是雄（GetLocGender 約 2360 行）。
        /// - 懷卵（IsGravid 約 630 行）：會長魚卵（LaysEggs）、成年起，魚卵克數 ≥ RoundToInt(該階段起始體重 × eggLoadBodyRatio)（GetEggTargetGrams 約 610 行）。
        /// - 恢復中（AddStatusLine）：會長魚卵、成年起、活的、健康 &lt; 上限 × eggRegrowHealthRatio（CanGrowEggs 約 625 行的相反）。
        /// - 魚苗還要幾天：max(0, 幼年起始日 − 年齡)（CreateFryTooltip 約 1993 行）。
        /// - 在不在缸裡：遊戲 GetHostRAS（約 2225 行）：所在的格子是魚缸、往上找到的物品是循環水養殖系統。缸的事實從這一輪的快取拿（TankOf）。
        /// - 飼料分配器裡：不在缸裡的活成魚（分配器只收 FISH_ITEM_TAG，MachineFeedDispenser.IsBlendableFish），所在的格子往上找到的物品是分配器。
        ///   往上找用 ReadContext.ParentOf（遊戲的 GetParentItem → FindParentsType 每次建 HashSet、Queue、List 和 lambda）：照格子快取，
        ///   同一個格子（同一個背包裡的好幾隻魚）一輪只找一次。
        /// where＝要不要知道它在哪裡（缸裡、分配器裡與那缸的事實）：只有狀態字（「顯示動物的狀態」）與狀態圖示用得到。
        /// false 時只讀魚自己的 tag（性別、年齡體重、HP、魚苗的天數），不算整缸的事實、不叫 RasSuffocates、不碰全店快照；InTank、InDispenser 是 false、tank 是預設值。
        /// meat＝這一輪要不要寫肉量（「顯示魚的體重和肉量」選肉量或都寫，FishRules.WritesMeat）：只有這時讀吃下的熱量 FISH_KCAL_EATEN_TAG
        /// （照 RatReader 用 lines 決定讀什麼的做法；只要圖示的常駐那條路、全店快照、合併到養殖系統都給 false），照遊戲 GetMeatKcal 算（FishRules.MeatKcal），
        /// 魚卵克數和體重共用同一次讀的。
        /// 死魚只讀到判斷「死了」為止：這裡的呼叫端（全店快照、合併到養殖系統、常駐的圖示）都只要圖示，死魚不畫 ⚠ ✓；
        /// 資訊框要寫的體重、剩餘肉量由 ItemReader.ReadFish 另外叫 Carcass 補。
        /// </summary>
        internal static FishFacts Read(GameItem item, FishSpecies sp, ReadContext ctx, bool where, bool meat, out TankFacts tank)
        {
            tank = default;
            var f = new FishFacts
            {
                Form = item.IsTag(RoeTag) ? FishForm.Roe : item.IsTag(FryTag) ? FishForm.Fry : FishForm.Fish,
                Owned = GeneralHelper.IsItemOwned(item),
            };
            f.Dead = item.IsTag(DeadTag);
            if (f.Dead) return f;
            var inv = item.parentInventory;
            if (where && inv != null)
            {
                if (inv.IsTag(TankGridTag)) f.InTank = TankOf(inv, ctx, out tank);
                if (!f.InTank && f.Form == FishForm.Fish)
                {
                    var parent = ctx.ParentOf(inv);
                    f.InDispenser = parent != null && parent.IsTag(DispenserTag);
                }
            }
            f.Starving = item.IsTag(StarvingTag);
            f.Fertilized = item.IsTag(FertilizedTag);
            f.Hunger = ItemReader.TagFloat(item, HungerTag);
            f.MaxHunger = sp.maxHunger;
            f.Health = ItemReader.TagFloat(item, HealthTag);
            f.MaxHealth = sp.maxHealth;
            f.IgnoresWaste = sp.ignoresWaste;
            f.WasteDamagePercent = AquacultureHelper.GetWasteDamagePercent(sp);
            f.WasteDeathPercent = AquacultureHelper.GetWasteDeathPercent(sp);
            int age = ItemReader.TagInt(item, AgeTag);
            if (f.Form == FishForm.Fry)
            {
                f.FryDays = Mathf.Max(0, sp.stageStartDays[(int)FishStage.Juvenile] - age);
                return f;
            }
            if (f.Form != FishForm.Fish) return f;
            f.Age = age;
            int stage = (int)sp.GetStage(age);
            if (item.IsTag(SexTag)) f.Sex = ItemReader.TagString(item, SexTag) == FemaleValue ? AnimalSex.Female : AnimalSex.Male;
            float egg = ItemReader.TagFloat(item, EggTag);
            f.WeightGrams = AquacultureHelper.GetWeightForBodyKcal(sp, Mathf.Max(0f, ItemReader.TagFloat(item, GrownTag) - egg * sp.eggKcalPerGram));
            // 肉量（遊戲 GetMeatKcal 約 571 行；提示框「肉類：420千卡」）：只在要寫的那一輪讀吃下的熱量
            if (meat) f.MeatKcal = FishRules.MeatKcal(ItemReader.TagFloat(item, EatenTag), egg, sp.eggKcalPerGram, sp.conversionEfficiency);
            if (sp.LaysEggs && stage >= (int)FishStage.Adult && stage < sp.stageWeightGrams.Length)
            {
                int target = Mathf.RoundToInt((float)sp.stageWeightGrams[stage] * sp.eggLoadBodyRatio);
                f.Gravid = target > 0 && egg >= (float)target;
                f.Recovering = !(f.Health >= sp.maxHealth * sp.eggRegrowHealthRatio);
            }
            return f;
        }

        /// <summary>
        /// 死魚的資訊框要的事實（只有 ItemReader.ReadFish 叫，Read 讀到「死了」以後）：照「顯示魚的體重和肉量」只讀要寫的，其他欄位不動。
        /// - 體重（weight）：和活魚同一個算式（遊戲 GetWeightGrams 約 269 行死活不分：長進身體的熱量減魚卵克數，再換算）。
        /// - 肉量（meat）：剩餘肉量 FISH_CARCASS_KCAL_TAG（int，TagInt），不是活魚的 FishRules.MeatKcal：死的時候遊戲把那時的肉量存進這個 tag
        ///   （OnFishDead 約 835 行），同缸餓了的魚會吃屍體、數字跟著變少（約 1595 行）；提示框「剩餘肉量：N/M千卡」的 N（CreateCarcassTooltip 約 2005 行）。
        /// 魚卵、魚苗死了直接消失（沒有死的），不是成魚時不讀。性別、年齡、HP、狀態都不寫，不讀。
        /// </summary>
        internal static FishFacts Carcass(GameItem item, FishSpecies sp, FishFacts f, bool weight, bool meat)
        {
            if (f.Form != FishForm.Fish) return f;
            if (weight)
            {
                float egg = ItemReader.TagFloat(item, EggTag);
                f.WeightGrams = AquacultureHelper.GetWeightForBodyKcal(sp, Mathf.Max(0f, ItemReader.TagFloat(item, GrownTag) - egg * sp.eggKcalPerGram));
            }
            if (meat) f.MeatKcal = ItemReader.TagInt(item, CarcassKcalTag);
            return f;
        }

        /// <summary>魚的狀態圖示要的事實（ItemReader.Facts、MachineRules 合併到養殖系統共用）：⚠ ✓ 照 FishRules.Icons。</summary>
        internal static OtherFacts Facts(FishFacts f, TankFacts t)
        {
            var icons = FishRules.Icons(f, t);
            return new OtherFacts { Owned = f.Owned, FishWarning = icons.Icon == StatusIcon.Warning, FishDone = icons.Done };
        }

        /// <summary>
        /// 全店快照算箱子（StoreScan.Build）時這隻魚給裝它的箱子的狀態（FishRules.BoxStatus：只有今晚會死的缸外的魚 ⚠）。
        /// 不是魚回預設值。缸裡的魚由 StoreScan 先跳過（InTank），所以這裡不會去算整缸的事實；分配器照格子快取找（ParentOf）。
        /// </summary>
        internal static ItemStatus BoxStatus(GameItem item, ReadContext ctx)
        {
            var sp = SpeciesOf(item);
            return sp != null ? FishRules.BoxStatus(Read(item, sp, ctx, true, false, out _)) : default;
        }

        /// <summary>
        /// 這一格魚缸的事實（這一輪第一次問到時才算，之後查 ReadContext 的快取）：往上找到循環水養殖系統才算魚缸（回 true），找不到回 false
        /// （照遊戲 GetHostRAS 是 null：當作不在缸裡）。今晚缺電另外問 MachineRules.RasSuffocates（宿主自己的判斷，含早充）。
        /// 往上找的 GetParentItem 也是照格子一輪一次（這份快取就是照格子的），不另外經 ReadContext.ParentOf。
        /// </summary>
        internal static bool TankOf(GameInventory grid, ReadContext ctx, out TankFacts tank)
        {
            for (int i = 0; i < ctx.TankCount; i++)
                if (ReferenceEquals(ctx.Tanks[i].Grid, grid))
                {
                    tank = ctx.Tanks[i].Facts;
                    return ctx.Tanks[i].IsTank;
                }
            var ras = grid.GetParentItem();
            bool isTank = ras != null && ras.IsTag(RasTag);
            tank = isTank ? ComputeTank(ras, grid, ctx, null) : default;
            Remember(ctx, grid, isTank, tank);
            return isTank;
        }

        /// <summary>
        /// MachineRules.Read 讀循環水養殖系統時先填這一缸（宿主已知、今晚缺電照那台判斷出的原因：原因是缺電），缸裡的魚接著查得到、不再算一次。
        /// 這一輪已經有了（缸裡的魚比養殖系統先讀到）就照舊用那份：兩條路的缺電是同一套判斷（RasSuffocates 與 Judge 的缺電）。
        /// </summary>
        internal static void SeedTank(GameInventory grid, GameItem ras, ReadContext ctx, bool suffocates)
        {
            for (int i = 0; i < ctx.TankCount; i++)
                if (ReferenceEquals(ctx.Tanks[i].Grid, grid)) return;
            Remember(ctx, grid, true, ComputeTank(ras, grid, ctx, suffocates));
        }

        static void Remember(ReadContext ctx, GameInventory grid, bool isTank, TankFacts tank)
        {
            if (ctx.Tanks == null) ctx.Tanks = new TankSlot[4];
            else if (ctx.TankCount == ctx.Tanks.Length) System.Array.Resize(ref ctx.Tanks, ctx.Tanks.Length * 2);
            ctx.Tanks[ctx.TankCount++] = new TankSlot { Grid = grid, IsTank = isTank, Facts = tank };
        }

        /// <summary>
        /// 一缸的事實（照遊戲 AddStatusLine 讀的那幾個，約 2280～2300 行）：水箱是水箱格（MachineRAS.GetWaterSlot）裡的東西；水量＝各液體的量加總 ÷ 1000
        /// （GetWaterMl → WaterHelper.GetTotalVolume，int 加總，用 TagInt 讀）；廢棄物 %＝organic_waste ÷ 總量 × 100（GetWastePercent，總量 0 時是 0）；
        /// 需水＝缸裡活的（成魚活的、魚卵、魚苗：IsLiveStock）照種類與階段的 stageWaterNeedMl 加總（GetTotalWaterNeedMl、GetWaterNeedMl）。
        /// 今晚缺電：suffocates 有給就用（SeedTank），沒有就問 MachineRules.RasSuffocates（水箱有液體才算有水，MachineRAS.HasWater）。
        /// 缸裡的物品清單（childItems，每次新建）照格子一輪拿一次（ReadContext.ItemsOf，合併魚與飼料共用）。
        /// </summary>
        static TankFacts ComputeTank(GameItem ras, GameInventory grid, ReadContext ctx, bool? suffocates)
        {
            var t = new TankFacts();
            var water = MachineRAS.GetWaterSlot(ras)?.childItem;
            int total = 0, waste = 0;
            if (water != null)
            {
                t.HasWaterTank = true;
                var liquids = Liquid.Liquids;
                for (int i = 0; i < liquids.Count; i++)
                {
                    int part = ItemReader.TagInt(water, liquids[i].currentPart);
                    total += part;
                    if (liquids[i].identifier == WasteLiquid) waste = part;
                }
            }
            t.WaterMl = total / 1000;
            t.WastePercent = total <= 0 ? 0f : (float)waste / (float)total * 100f;
            foreach (var stock in ctx.ItemsOf(grid))
            {
                var sp = SpeciesOf(stock);
                if (sp == null) continue;
                bool group = stock.IsTag(GroupTag);
                if (!group && stock.IsTag(DeadTag)) continue; // 死魚不是活的（IsLiveStock）
                int stage = stock.IsTag(RoeTag) ? (int)FishStage.Roe : stock.IsTag(FryTag) ? (int)FishStage.Fry
                    : (int)sp.GetStage(ItemReader.TagInt(stock, AgeTag));
                if (stage >= 0 && stage < sp.stageWaterNeedMl.Length) t.NeedMl += sp.stageWaterNeedMl[stage];
            }
            t.Suffocates = suffocates ?? MachineRules.RasSuffocates(ras, total > 0, ctx);
            return t;
        }

        // ── 遊戲的狀態字（key 照遊戲，西文、波蘭文的 [g:…|…] 照遊戲 AddStatusLine 用 LocGenderHelper.Resolve 解）──

        /// <summary>狀態字的快取：[狀態 × 3 + 性別]，換遊戲語言時整份換新（13 種 × 3）。</summary>
        static string[] _status;
        static string _statusCode;

        /// <summary>
        /// 狀態字（遊戲語言、魚的文法性別；中文時繁中 mod 把畫出來的字轉成繁體，這裡不用分）。照語言快取：每隻魚每 0.25 秒都問，不每次查字串表。
        /// 語言還拿不到（Localization 還沒初始化）時照查、不存。None 回 null。最長字串模式不涵蓋遊戲的字（和 DNA 資料碟的特性一樣）。
        /// </summary>
        internal static string StatusText(FishStatus status, AnimalSex sex)
        {
            string key = FishRules.StatusKey(status);
            if (key == null) return null;
            string code = GameState.LocaleCode();
            if (code == null) return GameWord(key, sex);
            if (_status == null || !string.Equals(code, _statusCode, System.StringComparison.Ordinal))
            {
                _status = new string[StatusSlots * 3];
                _statusCode = code;
            }
            int i = (int)status * 3 + (int)sex;
            if (i < 0 || i >= _status.Length) return GameWord(key, sex);
            if (_status[i] != null) return _status[i];
            string word = GameWord(key, sex);
            // 字串表還沒載入時遊戲的 LocHelper.Get 回 key 本身（約 43 行 `text2 ?? key`）：這一次照用、不存，下一輪再取（審查推測、機率低）
            if (!string.IsNullOrEmpty(word) && !string.Equals(word, key, System.StringComparison.Ordinal)) _status[i] = word;
            return word;
        }

        /// <summary>FishStatus 的數目（快取的大小；加狀態時改這裡，離線測試比對 enum 的個數）。用常數、不在執行時叫 Enum.GetValues（每次配置一個陣列）。</summary>
        internal const int StatusSlots = (int)FishStatus.Recovering + 1;

        /// <summary>
        /// 遊戲的一個狀態字（LocHelper.GetLocalizedMechanic）照性別解開 [g:雄|雌|中性]（LocGenderHelper.Resolve：遊戲 AddStatusLine 也這樣取字）。
        /// 設定說明的例子也從這裡拿（ItemQuickInfoMod.Init 交給 Tips.GameStatus）：例子用 None（中性，沒有第三個寫法時是雄性的字）。
        /// </summary>
        internal static string GameWord(string key, AnimalSex sex)
        {
            var gender = sex == AnimalSex.Female ? LocGenderHelper.LocGender.Female
                : sex == AnimalSex.Male ? LocGenderHelper.LocGender.Male : LocGenderHelper.LocGender.Neutral;
            return LocGenderHelper.Resolve(LocHelper.GetLocalizedMechanic(key), gender);
        }
    }

    /// <summary>這一輪讀過的一格魚缸（ReadContext.Tanks）：IsTank＝往上找得到循環水養殖系統。</summary>
    struct TankSlot
    {
        public GameInventory Grid;
        public bool IsTank;
        public TankFacts Facts;
    }
}
