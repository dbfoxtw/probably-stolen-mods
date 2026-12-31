using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 從遊戲讀飼料（1.6.0 第 ④ 段，測完的 366、369～371）：一群（魚缸、一個格子的老鼠）的會吃的動物、能到的牲畜飼料分配器、直接放著的食物，
    /// 交給不碰 Unity 的 FeedRules 模擬，再組循環水養殖系統、動物籠、分配器的行與 ⚠ 的判斷。只讀，不改任何東西。
    /// tag 的數字、字串經 ItemReader.TagInt／TagFloat／TagString 讀（遊戲的 ReadTag*，不配置、不建 tag）。
    /// 效能（常駐那條路 Always 時每 0.25 秒）：遊戲的 public 方法（GetAnimalKcal、GetMeatKcal、GetAvailableKcal、GetTargetPercent、GetHunger、
    /// GeneticHelper.GetCurrentStat、GetExpectedDrainTonight…）都走 GetTagReadonly（每次複製一份、Rev13 上 tag 不存在時還會建一個），這裡照抄算式；
    /// 消耗的算式（GetNightlyDrain、private 的 GetWeightAtAge、魚卵）照抄成 FeedRules 的純函式。一群一輪只讀、只算一次（ReadContext.FeedOf：照格子快取，宿主與它的分配器共用），
    /// 格子的 childItems（每次新建清單）照格子一輪拿一次（ReadContext.ItemsOf，魚缸和整缸的事實、合併魚共用）；模擬的緩衝區（_group）重複用。
    /// </summary>
    static class FeedReader
    {
        /// <summary>牲畜飼料分配器（MachineFeedDispenser.FEED_DISPENSER_TAG）。</summary>
        internal const string DispenserTag = "FEED_DISPENSER_TAG";
        /// <summary>分配器的 int 桶與「餵食至」（MachineFeedDispenser 的常數）。每種動物的肉桶是 STORED_＋speciesID（GetStoredTag）。</summary>
        const string TotalTag = "STORED_KCAL_TAG", OtherTag = "STORED_OTHER", MeatTag = "STORED_MEAT", PelletTag = "STORED_GUTTERFLOW_PELLET",
            IndustrialTag = "STORED_INDUSTRIAL_FISH_FEED", TargetTag = "FEED_DISPENSER_TARGET_PERCENT_INT", StoredPrefix = "STORED_";
        /// <summary>循環水養殖系統（RAS_TAG）、動物籠的格子（CAGE_TAG；籠子本身也有）。</summary>
        const string RasTag = "RAS_TAG", CageTag = "CAGE_TAG";
        /// <summary>食物（FoodItemHelper）、兩種魚飼料（GutterflowPelletHelper.IsPellet、IndustrialFishFeedHelper.IsFeed 看的 tag）。</summary>
        const string CalorieTag = "CALORIE_VALUE_TAG", CannedTag = "CANNED_FOOD_TAG", MeatFoodTag = "MEAT_FOOD_TAG", MeatTypeTag = "MEAT_TYPE_TAG",
            PelletItemTag = "GUTTERFLOW_PELLET_TAG", FeedItemTag = "INDUSTRIAL_FISH_FEED_TAG";
        /// <summary>魚（AquacultureHelper）。</summary>
        const string FishTag = "FISH_ITEM_TAG", GroupTag = "FISH_GROUP_TAG", RoeTag = "FISH_ROE_TAG", FryTag = "FISH_FRY_TAG", FishDeadTag = "FISH_IS_DEAD_TAG",
            FishHungerTag = "FISH_HUNGER_TAG", FishAgeTag = "FISH_AGE_TAG", GroupCountTag = "FISH_GROUP_COUNT_TAG";
        /// <summary>老鼠（HusbandryHelper）。上限沒有（≤ 0）時遊戲 GetMaxHunger 當 1000（FeedRules.RatMaxHunger）。</summary>
        const string RatDeadTag = "ANIMAL_IS_DEAD_TAG", RatHungerTag = "ANIMAL_HUNGER_TAG", RatMaxHungerTag = "ANIMAL_MAX_HUNGER_TAG";

        /// <summary>模擬的緩衝區（一群讀完、算完才換下一群，重複用）。</summary>
        static readonly FeedGroup _group = new FeedGroup();

        /// <summary>每種動物的肉桶的 tag（STORED_＋AnimalSpecies.All 的 key）與鼠肉那個，第一次用到時建；All 的數目變了（別的 mod 加了動物）就重建。</summary>
        static string[] _meatTags;
        static int _meatTagsCount = -1;
        static string _ratMeatTag;

        static string[] MeatTags()
        {
            var all = AnimalSpecies.All;
            if (_meatTags != null && _meatTagsCount == all.Count) return _meatTags;
            var tags = new List<string>(all.Count);
            foreach (var id in all.Keys)
                if (!string.IsNullOrEmpty(id)) tags.Add(StoredPrefix + id);
            _meatTags = tags.ToArray();
            _meatTagsCount = all.Count;
            _ratMeatTag = StoredPrefix + AnimalSpecies.Rat.speciesID;
            return _meatTags;
        }

        /// <summary>
        /// 一台分配器混合過的熱量（FeedBin；還沒混合的格子裡的東西不算）：桶都先看 IsTag 再 TagInt（沒有的是 0）。遊戲寫進有值的桶只在混合時
        /// （MachineFeedDispenser.TryBlendItem，一律 Enable）；DrawKcal 只改已經存在的桶，清空（EmptyStorage）寫 0、沒有 Enable 時 IsTag 是 false，讀成 0 一樣。
        /// 先看 IsTag（1.8.1 以前 Rev13 的退路 GetTagReadonly 要先看才不會替分配器建 tag；沒啟用的照遊戲當作沒有）。肉＝STORED_MEAT＋每種動物的肉桶（GetMeatKcal），鼠肉另外記。
        /// 「餵食至」照 GetTargetPercent（166 行）：沒有那個 tag 是 85，有的話夾 0～100。
        /// </summary>
        static FeedBin ReadBin(GameItem d)
        {
            var tags = MeatTags();
            var b = new FeedBin
            {
                Total = Bucket(d, TotalTag),
                Other = Bucket(d, OtherTag),
                FishFeed = Bucket(d, PelletTag) + Bucket(d, IndustrialTag),
                TargetPercent = d.IsTag(TargetTag) ? Mathf.Clamp(ItemReader.TagInt(d, TargetTag), 0, 100) : FeedRules.DefaultTargetPercent,
            };
            int meat = Bucket(d, MeatTag);
            for (int i = 0; i < tags.Length; i++)
            {
                int v = Bucket(d, tags[i]);
                meat += v;
                if (string.Equals(tags[i], _ratMeatTag, StringComparison.Ordinal)) b.RatMeat = v;
            }
            b.Meat = meat;
            return b;
        }

        /// <summary>分配器的一個桶：沒有這個 tag（沒啟用）是 0（ReadBin）。</summary>
        static int Bucket(GameItem d, string tag) => d.IsTag(tag) ? ItemReader.TagInt(d, tag) : 0;

        /// <summary>
        /// 一群讀到的分配器：DispenserLines 正在畫的那台已經讀好了（_known），重複用、不再讀一次（審查後改的）；其他的照讀。
        /// </summary>
        static FeedBin BinOf(GameItem d) => ReferenceEquals(d, _known) ? _knownBin : ReadBin(d);

        static GameItem _known;
        static FeedBin _knownBin;

        /// <summary>是肉（FeedRules.IsMeatFood；MEAT_TYPE_TAG 遊戲設的時候一律 Enable，先看 IsTag）。</summary>
        static bool IsMeat(GameItem item) =>
            FeedRules.IsMeatFood(item.IsTag(MeatFoodTag), item.IsTag(MeatTypeTag) ? ItemReader.TagString(item, MeatTypeTag) : null);

        /// <summary>
        /// 一缸（宿主是循環水養殖系統）：會吃的魚與食物的分類在 FeedRules.TankStockOf（活的成魚與魚苗；不是魚、不是群、不是罐頭、有 CALORIE_VALUE_TAG 的是食物，
        /// 兩種魚飼料是袋子）；分配器＝插槽的（MachineRules.DispenserSlot；魚缸不收機器，分配器只會在插槽）。
        /// 照缸的格子一輪算一次（ctx.FeedOf）；缸的物品清單和整缸的事實、合併魚共用（ctx.ItemsOf）。full＝要照 100 晚算（熱量那行）。
        /// </summary>
        internal static FeedOutcome Tank(GameItem ras, ReadContext ctx, bool full)
        {
            var grid = MachineRAS.GetTankGrid(ras);
            if (grid == null) return default;
            if (ctx.FeedOf(grid, full, out var o)) return o;
            var g = _group;
            g.Clear(true, false);
            var dispenser = MachineRules.DispenserSlot(ras)?.childItem;
            if (dispenser != null && dispenser.IsTag(DispenserTag)) g.Add(BinOf(dispenser));
            foreach (var stock in ctx.ItemsOf(grid))
            {
                if (stock == null) continue;
                bool fish = stock.IsTag(FishTag), group = stock.IsTag(GroupTag);
                var sp = fish || group ? FishReader.SpeciesOf(stock) : null;
                var kind = FeedRules.TankStockOf(fish, group, sp != null, stock.IsTag(RoeTag), stock.IsTag(FishDeadTag), stock.IsTag(CannedTag), stock.IsTag(CalorieTag));
                if (kind == TankStock.Eater) g.Add(FishEater(stock, sp));
                else if (kind == TankStock.Food)
                    g.Add(new FeedFood { Kcal = ItemReader.TagInt(stock, CalorieTag), Meat = IsMeat(stock), Bag = stock.IsTag(PelletItemTag) || stock.IsTag(FeedItemTag) });
            }
            o = FeedRules.Summarize(g, full);
            ctx.RememberFeed(grid, o);
            return o;
        }

        static FeedDiet DietOf(FishDiet d) => d == FishDiet.Carnivore ? FeedDiet.Carnivore : d == FishDiet.Herbivore ? FeedDiet.Herbivore : FeedDiet.Omnivore;

        /// <summary>
        /// 一隻（一窩）會吃的魚：飢餓值 TagFloat、上限 maxHunger、食性，今晚的消耗照抄遊戲 GetExpectedDrainTonight（2448 行，Rev13 一樣）、不走 GetTagReadonly：
        /// 年齡 FISH_AGE_TAG、群的數量 FISH_GROUP_COUNT_TAG 用 TagInt；魚苗只算成長（FeedRules.FryDrain）；成魚算年齡＋1 的維持＋表上的增重（FeedRules.FishDrain、
        /// WeightAtAge；階段用遊戲的 FishSpecies.GetStage）；其他的群沒有成長。「最少 5」在模擬裡套（含魚卵）。
        /// 鱘魚長魚卵（AquacultureHelper.AgeOneDay 約 1087～1125 行；GetExpectedDrainTonight 沒算，審查後補的）：會長魚卵、明天起是成年以上、
        /// 健康 ≥ 上限 × eggRegrowHealthRatio（CanGrowEggs）時，還要長 長滿（GetEggTargetGrams：明天那個階段的體重 × eggLoadBodyRatio）− 現在的克數（GetEggGrams），
        /// 每晚最多 eggGramsPerNight、每克多扣 eggKcalPerGram（FeedRules.EggLeft）。健康、魚卵克數用 FishReader 的 tag 名稱、TagFloat 讀。
        /// </summary>
        static FeedEater FishEater(GameItem stock, FishSpecies sp)
        {
            var e = new FeedEater { Hunger = ItemReader.TagFloat(stock, FishHungerTag), MaxHunger = sp.maxHunger, Diet = DietOf(sp.diet) };
            var start = sp.stageStartDays;
            var weight = sp.stageWeightGrams;
            if (stock.IsTag(FryTag))
            {
                e.Drain = FeedRules.FryDrain(ItemReader.TagInt(stock, GroupCountTag), start, weight, sp.growthKcalPerGram);
                return e;
            }
            if (!stock.IsTag(FishTag) || stock.IsTag(GroupTag)) return e;
            int age = ItemReader.TagInt(stock, FishAgeTag);
            int stageToday = (int)sp.GetStage(age), stageTomorrow = (int)sp.GetStage(age + 1);
            e.Drain = FeedRules.FishDrain(FeedRules.WeightAtAge(stageToday, age, weight, start), FeedRules.WeightAtAge(stageTomorrow, age + 1, weight, start),
                stageTomorrow >= (int)FishStage.Elder, sp.maintenanceKcalPer100gPerNight, sp.growthKcalPerGram);
            if (sp.LaysEggs && stageTomorrow >= (int)FishStage.Adult && weight != null && stageTomorrow < weight.Length)
            {
                e.EggLeft = FeedRules.EggLeft(true, true, ItemReader.TagFloat(stock, FishReader.HealthTag), sp.maxHealth, sp.eggRegrowHealthRatio,
                    FeedRules.EggTarget(weight[stageTomorrow], sp.eggLoadBodyRatio), ItemReader.TagFloat(stock, FishReader.EggTag));
                e.EggPerNight = sp.eggGramsPerNight;
                e.EggKcal = sp.eggKcalPerGram;
            }
            return e;
        }

        /// <summary>
        /// 一個格子的老鼠（HusbandryHelper.OnAnimalItemDayEnd 的 inventory）：分類在 FeedRules.RatStockOf（分配器、活的老鼠、只有籠子的格子算的散放食物）；
        /// 能到的分配器照遊戲 GetReachableDispensers（611 行）的順序：籠子插槽的（cage 不是 null 時）→ 格子裡散放的（childItems 的順序）。
        /// 照格子一輪算一次（ctx.FeedOf）、物品清單照格子一輪拿一次（ctx.ItemsOf）。
        /// 每隻的飢餓速度從 RatReader.HungerRate（基因快取＋兩個加成 tag），飢餓值與上限用 TagFloat（遊戲設的時候一律 Enable；上限 FeedRules.RatMaxHunger）。
        /// </summary>
        static FeedOutcome Rats(GameInventory grid, GameItem cage, ReadContext ctx, bool full)
        {
            if (grid == null) return default;
            if (ctx.FeedOf(grid, full, out var o)) return o;
            var g = _group;
            g.Clear(false, cage != null);
            if (cage != null)
            {
                var slotted = CageSlot(cage)?.childItem;
                if (slotted != null && slotted.IsTag(DispenserTag)) g.Add(BinOf(slotted));
            }
            foreach (var child in ctx.ItemsOf(grid))
            {
                if (child == null) continue;
                bool rat = RatReader.IsRat(child);
                var kind = FeedRules.RatStockOf(child.IsTag(DispenserTag), rat, rat && child.IsTag(RatDeadTag), cage != null, child.IsTag(CalorieTag), child.IsTag(CannedTag),
                    child.IsTag(PelletItemTag) || child.IsTag(FeedItemTag));
                if (kind == RatStock.Bin) g.Add(BinOf(child));
                else if (kind == RatStock.Eater)
                    g.Add(new FeedEater
                    {
                        Hunger = ItemReader.TagFloat(child, RatHungerTag),
                        MaxHunger = FeedRules.RatMaxHunger(ItemReader.TagFloat(child, RatMaxHungerTag)),
                        Drain = RatReader.HungerRate(child),
                        Diet = FeedDiet.Omnivore,
                    });
                else if (kind == RatStock.Food) g.Add(new FeedFood { Kcal = ItemReader.TagInt(child, CalorieTag), Meat = IsMeat(child) });
            }
            o = FeedRules.Summarize(g, full);
            ctx.RememberFeed(grid, o);
            return o;
        }

        /// <summary>
        /// 動物籠的分配器插槽：GetBodyStorage(籠, 1) 的 GridPixelElement 裡的單格（和循環水養殖系統的儲存區 3 同一種結構，MachineRules.PanelSlot）；
        /// 遊戲的 AnimalCage.GetDispenserSlot（221 行）走 children、每次配置，找不到（遊戲改了排法）才叫它。
        /// </summary>
        static GameSlotInventory CageSlot(GameItem cage) => MachineRules.PanelSlot(cage, 1) ?? AnimalCage.GetDispenserSlot(cage);

        /// <summary>動物籠的格子（GetBodyStorage(籠, 0)，遊戲 AnimalCage.GetCageInventory 的同一個）。</summary>
        static GameInventory CageGrid(GameItem cage) => MachineHelper.GetBodyStorage(cage, 0) as GameInventory;

        /// <summary>籠子這一群：格子有 CAGE_TAG 才算插槽與散放的食物（遊戲 GetSlottedDispenser 241 行也看格子的 CAGE_TAG）。</summary>
        static FeedOutcome OfCage(GameItem cage, ReadContext ctx, bool full)
        {
            var grid = CageGrid(cage);
            return Rats(grid, grid != null && grid.IsTag(CageTag) ? cage : null, ctx, full);
        }

        /// <summary>
        /// 分配器屬於哪一群（主線定的）：插在循環水養殖系統插槽＝那缸；插在籠子插槽、或在有 CAGE_TAG 的格子裡＝那個籠子；其他格子（店裡三區、背包、箱子）＝那個格子的老鼠
        /// （沒有宿主）；別的格槽不屬於任何一群（沒有會吃的動物）。往上找宿主照 ReadContext.ParentOf 的格子快取（不叫 GetParentItem）。
        /// </summary>
        static FeedOutcome OfDispenser(GameItem item, ReadContext ctx, bool full)
        {
            var inv = item.parentInventory;
            if (inv is GameSlotInventory slot)
            {
                var host = ctx.ParentOf(slot);
                if (host == null) return default;
                if (host.IsTag(RasTag) && ReferenceEquals(MachineRules.DispenserSlot(host), slot)) return Tank(host, ctx, full);
                if (RatReader.IsCage(host) && ReferenceEquals(CageSlot(host), slot)) return OfCage(host, ctx, full);
                return default;
            }
            if (inv == null) return default;
            GameItem cage = null;
            if (inv.IsTag(CageTag))
            {
                var parent = ctx.ParentOf(inv);
                if (RatReader.IsCage(parent)) cage = parent;
            }
            return Rats(inv, cage, ctx, full);
        }

        // ── 資訊框的行與 ⚠──

        /// <summary>
        /// 循環水養殖系統的飼料（MachineRules.Read，「顯示飼料」不是不顯示時）：今晚吃不到的原因（橘字），全部時再加熱量的行（缸裡有會吃的魚、或有分配器時）：
        /// 混養缸兩行（肉、飼料），只有一種食性的一行、前綴照決定 371（FeedRules.HostLines）。行序在 Rules.MachineLines。
        /// </summary>
        internal static void RasLines(GameItem ras, MachineInfo info, ReadContext ctx)
        {
            var mode = ctx.D.Feed;
            var o = Tank(ras, ctx, mode == FeedMode.All);
            info.FeedReason = FeedRules.ReasonLine(ctx.S, o.Tonight);
            if (mode == FeedMode.All && (o.HasEaters || o.HasBin))
            {
                // 寫法照「飼料那行顯示」：只寫天數、沒有會吃的魚時 first 是 null（那行不寫）
                var (first, second) = FeedRules.HostLines(ctx.S, UnitText(), o, ctx.D.FeedLine);
                info.FeedLine = first;
                info.FeedLine2 = second;
            }
        }

        /// <summary>
        /// 循環水養殖系統今晚有魚吃不到（MachineRules.Read 要畫圖示、今晚會跑時問）：算養殖系統裡動物的部分。
        /// 「顯示飼料」是不顯示、這一輪的設定畫不出動物的 ⚠（警告圖示關著、「在箱子上顯示動物圖示」是不顯示：IconSettings.AnimalWarns）時不讀不算
        /// （全店快照沒有圖示的設定：照樣算，箱子上的圖示畫的時候才套開關）。只要今晚：完整資訊那條路已經照 100 晚算過的直接用。
        /// </summary>
        internal static bool RasWarns(GameItem ras, ReadContext ctx)
        {
            if (ctx.Feed == FeedMode.Off || ctx.IconSet != null && !ctx.IconSet.AnimalWarns) return false;
            return FeedRules.RasWarning(Tank(ras, ctx, false), ctx.Feed);
        }

        /// <summary>
        /// 動物籠的飼料行（ItemReader.ReadBody，「顯示飼料」不是不顯示時；接在「耐久低」後面）：原因 → 鼠肉（能到的分配器加起來，
        /// 照 FeedRules.WritesRatMeat 的表）→ 熱量那行（全部、籠子裡有會吃的老鼠或有分配器時；寫法照「飼料那行顯示」）。
        /// 鼠肉在熱量那行上面（取代「先寫飼料那行，再寫鼠肉」：有條件才出現的行疊在每次都有的行上面，並排的籠子熱量那行才對齊）。
        /// 原因行（FeedRules.ReasonLine）是原因（Line.Reason），熱度接在它下面。body 是 null 時有東西才建清單。
        /// </summary>
        internal static List<Line> CageLines(List<Line> body, GameItem cage, ReadContext ctx)
        {
            var d = ctx.D;
            var o = OfCage(cage, ctx, d.Feed == FeedMode.All);
            var reason = FeedRules.ReasonLine(ctx.S, o.Tonight);
            // 老鼠一律一行、不加前綴（只寫天數時加「飼料」，在 LineText）
            Line? amount = d.Feed == FeedMode.All && (o.HasEaters || o.HasBin) ? FeedRules.AmountLine(ctx.S, UnitText(), o.Kcal, o, d.FeedLine) : (Line?)null;
            var meat = FeedRules.RatMeatLine(ctx.S, o.RatMeat, o.FeedsRats, d.Feed, d.RatPrion);
            return Append(body, reason, meat, amount, null);
        }

        /// <summary>
        /// 動物籠的飼料 ⚠（ItemReader.WithBox 對每個箱子問）：「顯示飼料」是不顯示、這一輪不畫圖示、照設定畫不出動物的 ⚠
        /// （警告圖示關著、「在箱子上顯示動物圖示」是不顯示：IconSettings.AnimalWarns）、不是自己的籠子時不讀不算。
        /// 今晚有老鼠吃不到、或朊病毒病是寫字並顯示警告而且能到的分配器有鼠肉時 ⚠。只要今晚：完整資訊那條路已經照 100 晚算過的直接用。
        /// </summary>
        internal static bool CageWarns(GameItem cage, ReadContext ctx)
        {
            if (ctx.Feed == FeedMode.Off || !ctx.Icons || !RatReader.IsCage(cage)) return false;
            var cfg = ctx.IconSet;
            if (cfg == null || !cfg.AnimalWarns || !GeneralHelper.IsItemOwned(cage)) return false;
            return FeedRules.CageWarning(OfCage(cage, ctx, false), ctx.Feed, ctx.RatPrion);
        }

        /// <summary>
        /// 放在箱子（機器區、擴建機器區、超科技儲藏區）裡的動物籠的飼料 ⚠（全店快照的 StoreScan.BuildBoxParts 問，經 BoxSummary.AddCage 算到那個箱子）：和 CageWarns 同一個判斷，
        /// 但快照沒有圖示的設定（ctx.IconSet 是 null），照樣算、存原始的事實，箱子上的圖示畫的時候才套開關與「在箱子上顯示動物圖示」
        /// （和養殖系統的 RasWarns 一樣）。「顯示飼料」「顯示朊病毒病」在 AffectsSnapshot，改了快照會重建。
        /// </summary>
        internal static bool BoxedCageWarns(GameItem cage, ReadContext ctx) =>
            ctx.Feed != FeedMode.Off && RatReader.IsCage(cage) && GeneralHelper.IsItemOwned(cage)
            && FeedRules.CageWarning(OfCage(cage, ctx, false), ctx.Feed, ctx.RatPrion);

        /// <summary>
        /// 分配器自己的行（ItemReader.ReadBody，「顯示飼料」不是不顯示時；名稱後面）：那一群今晚吃不到的原因→ 鼠肉（餵老鼠的分配器才有）→
        /// 熱量的行（全部時；它自己吃得到的、天數與顏色照它那一群；插在混養缸的寫肉、飼料兩行，寫法照「飼料那行顯示」，FeedRules.BinLines）。
        /// 鼠肉在熱量的行上面。分配器不畫 ⚠。
        /// </summary>
        internal static List<Line> DispenserLines(GameItem item, ReadContext ctx)
        {
            var d = ctx.D;
            // 這台先讀好，算那一群時重複用（BinOf），不讀兩次
            var bin = ReadBin(item);
            FeedOutcome o;
            _known = item;
            _knownBin = bin;
            try { o = OfDispenser(item, ctx, d.Feed == FeedMode.All); }
            finally { _known = null; }
            var reason = FeedRules.ReasonLine(ctx.S, o.Tonight);
            Line? amount = null, amount2 = null;
            if (d.Feed == FeedMode.All) (amount, amount2) = FeedRules.BinLines(ctx.S, UnitText(), bin, o, d.FeedLine);
            var meat = FeedRules.RatMeatLine(ctx.S, bin.RatMeat, o.FeedsRats, d.Feed, d.RatPrion);
            return Append(null, reason, meat, amount, amount2);
        }

        /// <summary>
        /// 依序加上有的那幾行（原因 → 鼠肉 → 熱量的一或兩行）；都沒有時照回 body（是 null 就不建清單）。
        /// 原因行（FeedRules.ReasonLine）本身標成原因，熱度接在它下面。
        /// </summary>
        static List<Line> Append(List<Line> body, Line? a, Line? b, Line? c, Line? e)
        {
            if (!a.HasValue && !b.HasValue && !c.HasValue && !e.HasValue) return body;
            body ??= new List<Line>(4);
            if (a.HasValue) body.Add(a.Value);
            if (b.HasValue) body.Add(b.Value);
            if (c.HasValue) body.Add(c.Value);
            if (e.HasValue) body.Add(e.Value);
            return body;
        }

        // ── 熱量的單位──

        /// <summary>遊戲的熱量字（Mechanic 表：en「{0} kcal」、fr「{0} cal」、ru「{0} ккал」、zh「{0}千卡」，中文不取、寫 kcal）與代進去的數字（FeedRules.UnitFrom 認它）。</summary>
        const string UnitKey = "mech_food_calories";
        const int UnitSentinel = 12345;
        const string UnitSentinelText = "12345";
        static string _unit, _unitCode;

        /// <summary>
        /// 熱量的單位（目前遊戲語言；FeedRules.UnitFor）：遊戲是中文時一律 kcal（遊戲的簡中是「千卡」，使用者要 kcal；繁中 mod 在 zh 上轉，語系代碼一樣是 zh），
        /// 其他語言照 FishReader.GameWord 的做法向遊戲字串表取（LocHelper.GetLocalizedMechanic，代一個數字進去），把數字以外的部分當單位、去掉前後的空白
        /// （FeedRules.UnitFrom）。照語言快取（資訊框每輪都問）；取不到（字串表還沒載入、回的是 key）時這一次用 FeedRules.FallbackUnit（kcal）、不存，下一輪再取。
        /// 設定說明的例子也從這裡拿（ItemQuickInfoMod.Init 交給 Tips.FeedUnit）。
        /// </summary>
        internal static string UnitText()
        {
            string code = GameState.LocaleCode();
            if (_unit != null && string.Equals(code, _unitCode, StringComparison.Ordinal)) return _unit;
            string game = null;
            if (!FeedRules.ForcesKcal(code))
            {
                try { game = FeedRules.UnitFrom(LocHelper.GetLocalizedMechanic(UnitKey, UnitSentinel), UnitSentinelText); }
                catch (Exception e) { ItemQuickInfoMod.LogOnce("取遊戲的熱量單位", e); }
            }
            string unit = FeedRules.UnitFor(code, game);
            if (unit == null) return FeedRules.FallbackUnit;
            if (code != null)
            {
                _unit = unit;
                _unitCode = code;
            }
            return unit;
        }
    }
}
