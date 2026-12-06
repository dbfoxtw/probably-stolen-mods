using System;
using System.Globalization;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 「顯示飼料」（1.6.0 第 ④ 段，設定 ShowFeed）：Off＝熱量那行、原因、⚠、鼠肉都不畫（也不算）；WarningOnly＝不寫熱量那行，
    /// 今晚有動物吃不到時才寫原因、畫 ⚠；All（預設）＝熱量那行一直寫，吃不到時加原因與 ⚠。存名稱，不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum FeedMode { Off, WarningOnly, All }

    /// <summary>
    /// 「飼料那行顯示」（1.8.0，設定 FeedLineShows，「顯示飼料」是全部時才有作用）：CaloriesAndDays（預設）＝熱量和天數 `12000kcal (15天)`；
    /// Calories＝只寫熱量 `12000kcal`；Days＝只寫天數、一律加前綴 `飼料 15天`（只有肉食魚的缸 `肉 15天`）。存名稱，不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum FeedLineMode { CaloriesAndDays, Calories, Days }

    /// <summary>
    /// 一隻動物吃什麼（遊戲 FishDiet；FeedReader 照種類換過來）：肉食只吃肉（分配器的肉桶、缸裡 FoodItemHelper.IsMeatFood 的食物），
    /// 植食不吃肉，雜食都吃。老鼠一律當雜食：遊戲 HusbandryHelper.TryFeed 從分配器抽其他食物與肉、散放的食物不看種類（魚飼料另外擋）。
    /// </summary>
    enum FeedDiet { Omnivore, Carnivore, Herbivore }

    /// <summary>
    /// 今晚吃不到的原因：吃不到的那幾隻裡有因為「餵食至」0% 擋住的 → FeedZero；不然吃不到的都是肉食魚 → NoMeat；其他 → NoFeed。
    /// None＝今晚每隻都吃得到（或不用吃）。
    /// </summary>
    enum FeedReason { None, NoFeed, NoMeat, FeedZero }

    /// <summary>
    /// 一隻會吃的動物（FeedReader 從遊戲讀；值型別，模擬時複製一份改）。Drain＝每晚扣多少飢餓值（魚是還沒套「最少 5」的維持＋成長），模擬時當作每晚不變。
    /// 鱘魚長魚卵（審查後補的）：EggLeft＝還要長幾克才長滿、EggPerNight＝每晚最多長幾克（species.eggGramsPerNight）、EggKcal＝每克多扣幾千卡
    /// （species.eggKcalPerGram）；不長魚卵的是 0。模擬每晚多扣 min(剩下, 每晚最多) × 每克千卡，剩下的跟著減，長滿那晚以後不再多扣。
    /// </summary>
    struct FeedEater
    {
        public float Hunger, MaxHunger, Drain;
        public FeedDiet Diet;
        public float EggLeft, EggPerNight, EggKcal;
    }

    /// <summary>魚缸格子裡的一個東西是什麼（FeedRules.TankStockOf）：不算、會吃的魚、直接放著的食物。</summary>
    enum TankStock { Other, Eater, Food }

    /// <summary>老鼠格子裡的一個東西是什麼（FeedRules.RatStockOf）：不算、分配器、會吃的老鼠、散放的食物。</summary>
    enum RatStock { Other, Bin, Eater, Food }

    /// <summary>
    /// 一台牲畜飼料分配器裡混合過的熱量（MachineFeedDispenser 的 int 桶；還沒混合的東西不能吃，不算）：
    /// Total＝STORED_KCAL_TAG；Other＝STORED_OTHER；Meat＝STORED_MEAT 加每種動物的肉桶（遊戲 GetMeatKcal）；RatMeat＝其中的鼠肉
    /// （STORED_ANIMAL_RAT，只拿來寫「鼠肉 1340」，模擬不另外追）；FishFeed＝汙泥飼料粒＋工業魚飼料（老鼠不吃）；
    /// TargetPercent＝「餵食至」（沒有那個 tag 時遊戲當 85，夾 0～100）。
    /// </summary>
    struct FeedBin
    {
        public int Total, Other, Meat, RatMeat, FishFeed, TargetPercent;
    }

    /// <summary>
    /// 一個直接放著的食物（魚缸裡、籠子格子裡；照格子的順序）：Kcal＝CALORIE_VALUE_TAG；Meat＝FoodItemHelper.IsMeatFood；
    /// Bag＝汙泥飼料粒或工業魚飼料（魚一點一點抽、袋子留著；老鼠不吃，FeedReader 根本不放進籠子的清單）。
    /// </summary>
    struct FeedFood
    {
        public int Kcal;
        public bool Meat, Bag;
    }

    /// <summary>
    /// 一群（餵食的單位）：魚缸（Fish：會吃的魚、插槽的分配器、缸裡直接放的食物）或一個格子的老鼠
    /// （會吃的老鼠、牠們能到的分配器照遊戲的順序、籠子格子裡散放的食物）。FeedReader 讀好交給 FeedRules；陣列重複用（Clear 只歸零計數），
    /// 常駐那條路每 0.25 秒算也不每輪配置。模擬用的工作區（work*）也在這裡，Simulate 每次從讀到的值複製一份再改。
    /// </summary>
    sealed class FeedGroup
    {
        /// <summary>魚缸（false＝一個格子的老鼠）。</summary>
        public bool Fish;
        /// <summary>老鼠的格子是動物籠的格子（散放的食物才算，主線定的：店裡三區、背包、箱子裡的食物不算）。</summary>
        public bool Cage;
        public FeedEater[] Eaters = new FeedEater[16];
        public int EaterCount;
        public FeedBin[] Bins = new FeedBin[4];
        public int BinCount;
        public FeedFood[] Foods = new FeedFood[8];
        public int FoodCount;

        internal float[] WorkHunger = new float[16];
        internal float[] WorkEgg = new float[16];
        internal FeedBin[] WorkBins = new FeedBin[4];
        internal FeedFood[] WorkFoods = new FeedFood[8];
        internal bool[] WorkEaten = new bool[8];

        public void Clear(bool fish, bool cage)
        {
            Fish = fish;
            Cage = cage;
            EaterCount = BinCount = FoodCount = 0;
        }

        public void Add(FeedEater e)
        {
            if (EaterCount == Eaters.Length) Array.Resize(ref Eaters, EaterCount * 2);
            Eaters[EaterCount++] = e;
        }

        public void Add(FeedBin b)
        {
            if (BinCount == Bins.Length) Array.Resize(ref Bins, BinCount * 2);
            Bins[BinCount++] = b;
        }

        public void Add(FeedFood f)
        {
            if (FoodCount == Foods.Length) Array.Resize(ref Foods, FoodCount * 2);
            Foods[FoodCount++] = f;
        }

        /// <summary>模擬前把讀到的值複製到工作區（工作區不夠大時才換大的）。</summary>
        internal void PrepareWork()
        {
            if (WorkHunger.Length < EaterCount)
            {
                WorkHunger = new float[Eaters.Length];
                WorkEgg = new float[Eaters.Length];
            }
            if (WorkBins.Length < BinCount) WorkBins = new FeedBin[Bins.Length];
            if (WorkFoods.Length < FoodCount)
            {
                WorkFoods = new FeedFood[Foods.Length];
                WorkEaten = new bool[Foods.Length];
            }
            for (int i = 0; i < EaterCount; i++)
            {
                WorkHunger[i] = Eaters[i].Hunger;
                WorkEgg[i] = Eaters[i].EggLeft;
            }
            Array.Copy(Bins, WorkBins, BinCount);
            Array.Copy(Foods, WorkFoods, FoodCount);
            Array.Clear(WorkEaten, 0, FoodCount);
        }
    }

    /// <summary>
    /// 一群算好的結果（值型別；ReadContext 照格子存這一輪的，宿主與它的分配器共用）。
    /// Kcal＝宿主那行的熱量（FeedRules.GroupKcal）；MeatKcal＝魚缸現在的肉（分配器的肉桶＋缸裡的肉類食物）、NonMeatKcal＝魚缸肉以外的
    /// （分配器的其他與兩種魚飼料＋缸裡不是肉的食物）：混養缸的兩行寫這兩個（兩個加起來＝Kcal）；
    /// RatMeat＝能到的分配器的鼠肉加起來（籠子寫）；Nights＝從今晚算起連續沒有任何一隻吃不到的晚數（FeedRules.NightsCap＝99+）；
    /// MeatNights、FeedNights＝肉食魚、不是肉食的動物（老鼠也算這一群）各自第一次有一隻吃不到之前的晚數（那一群沒有動物時是 NightsCap），
    /// Nights 是兩個裡小的；Full＝這三個是照 100 晚算的（false＝只算了今晚：只要原因、⚠ 的時候，只有 0 或 1 有意義）。
    /// HasCarnivore＝有肉食的會吃的魚（CanMeat 是有不是植食的、CanNonMeat 是有不是肉食的）；Mixed＝混養缸（肉食魚與不是肉食的魚都有，寫兩行）。
    /// </summary>
    struct FeedOutcome
    {
        public bool Fish, HasEaters, HasBin, CanMeat, CanNonMeat, HasCarnivore, FeedsRats, Full;
        public long Kcal, MeatKcal, NonMeatKcal, RatMeat;
        public int Nights, MeatNights, FeedNights;
        public FeedReason Tonight;

        /// <summary>混養缸：魚缸裡同時有肉食魚與不是肉食的魚，熱量一直寫兩行（肉、飼料）。</summary>
        public bool Mixed => Fish && HasCarnivore && CanNonMeat;
    }

    /// <summary>
    /// 飼料分配器、循環水養殖系統、動物籠上的飼料（1.6.0 第 ④ 段，測完的 366、369～371）：一群的逐晚模擬、熱量的數字、
    /// 資訊框的行（原因、熱量那行、鼠肉）、⚠ 的判斷。不碰 Unity，離線測試也編這個檔；讀遊戲的在 FeedReader。
    /// 模擬照抄遊戲每晚的順序（出處寫在各方法），遊戲改了要跟著改。每隻每晚的消耗當作不變，新生、死掉、長大、逃跑、換區、料斗、
    /// 自動屠宰機都不算（主線定的）；缸裡死魚的肉、吃活魚也不算（不是玩家準備的飼料）。例外是鱘魚長魚卵：每晚多扣到長滿為止（審查後補的）。
    /// 讀遊戲那一半的分類（TankStockOf、RatStockOf、IsMeatFood）與消耗的算式（WeightAtAge、FryDrain、FishDrain、魚卵）也在這裡，FeedReader 只讀 tag 交過來。
    /// </summary>
    static class FeedRules
    {
        /// <summary>最多算幾晚；回這個數字＝超過 99 晚（寫 99+，和電力收支的還撐幾天同一個上限，Rules.NightsCap）。</summary>
        internal const int NightsCap = Rules.NightsCap;
        /// <summary>扣完今晚的飢餓值低於上限的這個比例才吃（遊戲 TryFeed 的 0.75f，魚和老鼠一樣）。</summary>
        internal const float EatBelow = 0.75f;
        /// <summary>魚吃缸裡的魚飼料袋吃到上限的這個比例（AquacultureHelper.TryFeed 的 0.85f）。</summary>
        internal const float BagUpTo = 0.85f;
        /// <summary>沒有 FEED_DISPENSER_TARGET_PERCENT_INT 時遊戲的「餵食至」（MachineFeedDispenser.TARGET_PERCENT_DEFAULT）。</summary>
        internal const int DefaultTargetPercent = 85;

        /// <summary>
        /// 算好一群（FeedReader 讀好的 g）：有沒有會吃的動物、吃得到的熱量、從今晚起撐幾晚與今晚的原因。
        /// full＝照 100 晚算（要寫熱量那行時）；false＝只算今晚（只要原因、⚠：「只有警告」或常駐那條路只畫圖示的時候）。
        /// </summary>
        internal static FeedOutcome Summarize(FeedGroup g, bool full)
        {
            var o = new FeedOutcome { Fish = g.Fish, HasEaters = g.EaterCount > 0, HasBin = g.BinCount > 0, Full = full };
            for (int i = 0; i < g.EaterCount; i++)
            {
                var diet = g.Eaters[i].Diet;
                if (diet != FeedDiet.Herbivore) o.CanMeat = true;
                if (diet != FeedDiet.Carnivore) o.CanNonMeat = true;
                if (diet == FeedDiet.Carnivore) o.HasCarnivore = true;
            }
            o.FeedsRats = !g.Fish && (g.Cage || o.HasEaters);
            for (int k = 0; k < g.BinCount; k++) o.RatMeat += Math.Max(0, g.Bins[k].RatMeat);
            o.Kcal = GroupKcal(g, o);
            if (g.Fish)
            {
                for (int k = 0; k < g.BinCount; k++)
                {
                    o.MeatKcal += Math.Max(0, g.Bins[k].Meat);
                    o.NonMeatKcal += NonMeatKcal(g.Bins[k]);
                }
                for (int f = 0; f < g.FoodCount; f++)
                {
                    if (g.Foods[f].Meat) o.MeatKcal += Math.Max(0, g.Foods[f].Kcal);
                    else o.NonMeatKcal += Math.Max(0, g.Foods[f].Kcal);
                }
            }
            if (o.HasEaters) Simulate(g, full ? NightsCap : 1, out o.Nights, out o.Tonight, out o.MeatNights, out o.FeedNights);
            else o.Nights = o.MeatNights = o.FeedNights = NightsCap;
            return o;
        }

        /// <summary>
        /// 宿主那行的熱量：
        /// - 老鼠：每台能到的分配器吃得到的（總數 − 兩種魚飼料，≥ 0；遊戲 GetAnimalKcal）加起來，「餵食至」0% 的也算（看得出有飼料、要改的是滑桿，主線定的），
        ///   再加籠子格子裡能吃的散放食物（FeedReader 只放籠子的）。
        /// - 魚缸有會吃的魚：照缸裡魚的食性的聯集（有不是肉食的就算魚飼料與其他食物，有不是植食的就算肉）加分配器的桶，再加缸裡吃得到的食物。
        /// - 魚缸沒有會吃的魚：分配器的總數加缸裡的食物（雜食的看法）。
        /// </summary>
        internal static long GroupKcal(FeedGroup g, FeedOutcome o)
        {
            long sum = 0;
            for (int k = 0; k < g.BinCount; k++)
            {
                var b = g.Bins[k];
                if (!g.Fish) sum += RatKcal(b);
                else if (!o.HasEaters) sum += Math.Max(0, b.Total);
                else sum += FishKcal(b, o.CanMeat, o.CanNonMeat);
            }
            for (int f = 0; f < g.FoodCount; f++)
            {
                var food = g.Foods[f];
                if (!g.Fish || !o.HasEaters || (food.Meat ? o.CanMeat : o.CanNonMeat)) sum += Math.Max(0, food.Kcal);
            }
            return sum;
        }

        /// <summary>老鼠從這台吃得到的：總數 − 兩種魚飼料（遊戲 MachineFeedDispenser.GetAnimalKcal，最少 0）。</summary>
        internal static int RatKcal(FeedBin b) => Math.Max(0, b.Total - b.FishFeed);

        /// <summary>魚從這台吃得到的（遊戲 GetAvailableKcal 的三個允許）：canNonMeat＝魚飼料與其他食物、canMeat＝肉。</summary>
        internal static long FishKcal(FeedBin b, bool canMeat, bool canNonMeat) =>
            (canNonMeat ? NonMeatKcal(b) : 0) + (canMeat ? Math.Max(0, b.Meat) : 0);

        /// <summary>這台肉以外的（兩種魚飼料＋其他；混養缸「飼料」那行）。</summary>
        internal static long NonMeatKcal(FeedBin b) => (long)Math.Max(0, b.FishFeed) + Math.Max(0, b.Other);

        /// <summary>
        /// 分配器自己那行的熱量（主線定的）：它自己吃得到的，照它那一群的食性（混養缸寫兩行，在 BinLines，不走這裡）。
        /// 那一群沒有會吃的動物時：在養殖系統插槽（fishGroup）寫總數（雜食的看法），其他地方寫總數 − 魚飼料。
        /// </summary>
        internal static long BinKcal(FeedBin b, FeedOutcome o)
        {
            if (!o.HasEaters) return o.Fish ? Math.Max(0, b.Total) : RatKcal(b);
            if (!o.Fish) return RatKcal(b);
            return FishKcal(b, o.CanMeat, o.CanNonMeat);
        }

        /// <summary>
        /// 從今晚開始一晚一晚算，最多 maxNights 晚：每一晚照格子的順序，每一隻照遊戲的規則扣、吃（EatRat、EatFish），
        /// 吃掉的食物、抽掉的熱量從工作區扣掉，下一晚接著用。
        /// 兩群分開記第一次吃不到：carnNights＝肉食魚、otherNights＝不是肉食的（雜食、植食的魚與老鼠），各自是第一次有一隻吃不到之前的晚數
        /// （今晚就有＝0；一直沒有、或那一群沒有動物＝maxNights，maxNights 是 NightsCap 時就是 99+）。一直算到有動物的那幾群都吃不到過、或滿 maxNights；
        /// 一群吃不到以後照樣每晚照規則扣、吃（肉食魚沒有肉就一直吃不到，不影響別人；雜食魚照比例抽到的肉照算進去）。
        /// nights＝兩群裡小的（第一次有任何一隻吃不到之前的晚數，單一食性的那行與原因用）。
        /// tonight＝今晚（第一晚）的原因。
        /// </summary>
        internal static void Simulate(FeedGroup g, int maxNights, out int nights, out FeedReason tonight, out int carnNights, out int otherNights)
        {
            nights = carnNights = otherNights = maxNights;
            tonight = FeedReason.None;
            if (g.EaterCount == 0) return;
            g.PrepareWork();
            bool carn = false, other = false;
            for (int i = 0; i < g.EaterCount; i++)
            {
                if (g.Fish && g.Eaters[i].Diet == FeedDiet.Carnivore) carn = true;
                else other = true;
            }
            // 沒有動物的那一群當作已經算完（晚數留 maxNights）
            bool carnDone = !carn, otherDone = !other;
            for (int night = 0; night < maxNights; night++)
            {
                bool any = false, zero = false, carnStarved = false, otherStarved = false;
                for (int i = 0; i < g.EaterCount; i++)
                {
                    var r = g.Fish ? EatFish(g, i) : EatRat(g, i);
                    if (r == Meal.Fine) continue;
                    any = true;
                    if (r == Meal.StarvedZero) zero = true;
                    if (g.Fish && g.Eaters[i].Diet == FeedDiet.Carnivore) carnStarved = true;
                    else otherStarved = true;
                }
                if (night == 0 && any) tonight = zero ? FeedReason.FeedZero : !otherStarved ? FeedReason.NoMeat : FeedReason.NoFeed;
                if (carnStarved && !carnDone)
                {
                    carnNights = night;
                    carnDone = true;
                }
                if (otherStarved && !otherDone)
                {
                    otherNights = night;
                    otherDone = true;
                }
                if (carnDone && otherDone) break;
            }
            nights = Math.Min(carnNights, otherNights);
        }

        /// <summary>一隻一晚的結果：吃到了或不用吃（Fine）、吃不到（Starved）、因為「餵食至」0% 吃不到（StarvedZero）。</summary>
        enum Meal { Fine, Starved, StarvedZero }

        /// <summary>
        /// 一隻老鼠一晚（HusbandryHelper.OnAnimalItemDayEnd → HandleHunger 599 行 → TryFeed 626 行）：扣飢餓速度（最少扣到 0）→ 還有上限的 75% 以上就不吃 →
        /// 能到的分配器照順序找第一台吃得到的 &gt; 0 的：目標＝上限 × 餵食至，差 ≤ 0 就不吃分配器（不再看別台），不然抽 min(吃得到的, ceil(差))、
        /// 飢餓值補到目標為止，補完 75% 以上這晚就結束，不然不換台（一隻一晚只用一台）→ 接著格子裡散放的食物（只有籠子的格子），
        /// 照順序第一個整個吃掉、補到上限為止，一晚一個。
        /// 吃不到＝要吃卻什麼都沒吃到；分配器吃得到 &gt; 0、餵食至 &gt; 0、已經在餵食至以上的照遊戲不吃分配器，不算吃不到；
        /// 餵食至 0% 擋住、散放的也沒吃到的算吃不到。
        /// </summary>
        static Meal EatRat(FeedGroup g, int i)
        {
            var e = g.Eaters[i];
            float h = Math.Max(0f, g.WorkHunger[i] - e.Drain);
            float needs = e.MaxHunger * EatBelow;
            if (h >= needs)
            {
                g.WorkHunger[i] = h;
                return Meal.Fine;
            }
            bool ate = false, above = false, zero = false;
            for (int k = 0; k < g.BinCount; k++)
            {
                ref var b = ref g.WorkBins[k];
                int avail = RatKcal(b);
                if (avail <= 0) continue;
                float target = e.MaxHunger * (Clamp(b.TargetPercent) / 100f);
                float d = target - h;
                if (d <= 0f)
                {
                    if (Clamp(b.TargetPercent) <= 0) zero = true;
                    else above = true;
                    break;
                }
                int drawn = Math.Min(avail, (int)Math.Ceiling(d));
                Draw(ref b, drawn, false, true, true);
                // 遊戲照要抽的量補（currentHunger + drawn），不是實際抽到的；兩個平常一樣
                h = Math.Min(target, h + drawn);
                ate = true;
                if (h >= needs)
                {
                    g.WorkHunger[i] = h;
                    return Meal.Fine;
                }
                break;
            }
            for (int f = 0; f < g.FoodCount; f++)
            {
                if (g.WorkEaten[f]) continue;
                g.WorkEaten[f] = true;
                h = Math.Min(e.MaxHunger, h + Math.Max(0, g.WorkFoods[f].Kcal));
                ate = true;
                break;
            }
            g.WorkHunger[i] = h;
            return ate || above ? Meal.Fine : zero ? Meal.StarvedZero : Meal.Starved;
        }

        /// <summary>
        /// 一隻魚一晚（AquacultureHelper.TickTank 947 行：AgeOneDay → HandleHunger → TryFeed 1555 行）：扣今晚的消耗（Drain＋這晚長魚卵的，最少 5）→
        /// 75% 以上不吃 → 插槽的分配器：肉食只抽肉、植食不抽肉、雜食照比例都抽；吃得到的 &gt; 0 而且差＝ceil(上限 × 餵食至 − 飢餓值) &gt; 0 時抽 min(吃得到的, 差)、
        /// 補到目標為止，75% 以上這晚就結束 →（缸裡死魚的肉不算）→ 缸裡直接放的東西照順序（肉食只吃肉、植食不吃肉）：
        /// 魚飼料袋一點一點抽到上限的 85%、袋子留著，抽完 75% 以上就結束、不然看下一個；其他食物整個吃掉、補到上限為止，一晚一個 →（吃活魚不算）。
        /// 吃不到的判斷同老鼠（EatRat）。
        /// </summary>
        static Meal EatFish(FeedGroup g, int i)
        {
            var e = g.Eaters[i];
            // 鱘魚長魚卵（AquacultureHelper.AgeOneDay：吃之前先長、只看健康，和飢餓無關）：這晚長的克數 × 每克千卡算進今晚的消耗，最少 5 套在加起來的總數上
            float egg = 0f;
            float left = g.WorkEgg[i];
            if (left > 0f && e.EggPerNight > 0f)
            {
                float grow = Math.Min(left, e.EggPerNight);
                egg = grow * e.EggKcal;
                g.WorkEgg[i] = left - grow;
            }
            float h = Math.Max(0f, g.WorkHunger[i] - Math.Max(5f, e.Drain + egg));
            float needs = e.MaxHunger * EatBelow;
            if (h >= needs)
            {
                g.WorkHunger[i] = h;
                return Meal.Fine;
            }
            bool ate = false, above = false, zero = false;
            bool feed = e.Diet != FeedDiet.Carnivore, meat = e.Diet != FeedDiet.Herbivore;
            if (g.BinCount > 0)
            {
                ref var b = ref g.WorkBins[0];
                long avail = FishKcal(b, meat, feed);
                float target = e.MaxHunger * (Clamp(b.TargetPercent) / 100f);
                int d = (int)Math.Ceiling(target - h);
                if (avail > 0 && d > 0)
                {
                    int got = Draw(ref b, (int)Math.Min(avail, d), feed, feed, meat);
                    if (got > 0)
                    {
                        h = Math.Min(target, h + got);
                        ate = true;
                    }
                    if (h >= needs)
                    {
                        g.WorkHunger[i] = h;
                        return Meal.Fine;
                    }
                }
                else if (avail > 0)
                {
                    if (Clamp(b.TargetPercent) <= 0) zero = true;
                    else above = true;
                }
            }
            for (int f = 0; f < g.FoodCount; f++)
            {
                if (g.WorkEaten[f]) continue;
                ref var food = ref g.WorkFoods[f];
                if (!(food.Meat ? meat : feed)) continue;
                if (food.Bag)
                {
                    float cap = e.MaxHunger * BagUpTo;
                    int want = (int)Math.Ceiling(cap - h);
                    if (want > 0)
                    {
                        int got = Math.Min(Math.Max(0, food.Kcal), want);
                        if (got > 0)
                        {
                            food.Kcal -= got;
                            h = Math.Min(cap, h + got);
                            ate = true;
                        }
                        if (h >= needs) break;
                    }
                    continue;
                }
                g.WorkEaten[f] = true;
                h = Math.Min(e.MaxHunger, h + Math.Max(0, food.Kcal));
                ate = true;
                break;
            }
            g.WorkHunger[i] = h;
            return ate || above ? Meal.Fine : zero ? Meal.StarvedZero : Meal.Starved;
        }

        /// <summary>「餵食至」夾在 0～100（遊戲 GetTargetPercent）。</summary>
        static int Clamp(int percent) => percent < 0 ? 0 : percent > 100 ? 100 : percent;

        /// <summary>
        /// 從分配器照比例抽 amount（遊戲 MachineFeedDispenser.DrawKcal → SplitProportionally 的最大餘數法；模擬只分魚飼料、其他、肉三桶，近似就好）：
        /// 總數 ≤ 0 時一點都抽不到；允許的桶加起來不夠時全部抽走。回傳實際抽到的，總數跟著扣（最少 0）。
        /// </summary>
        internal static int Draw(ref FeedBin b, int amount, bool feed, bool other, bool meat)
        {
            if (b.Total <= 0 || amount <= 0) return 0;
            long s0 = feed ? Math.Max(0, b.FishFeed) : 0, s1 = other ? Math.Max(0, b.Other) : 0, s2 = meat ? Math.Max(0, b.Meat) : 0;
            long sum = s0 + s1 + s2;
            if (sum <= 0) return 0;
            long d0, d1, d2;
            if (amount >= sum)
            {
                d0 = s0;
                d1 = s1;
                d2 = s2;
            }
            else
            {
                d0 = amount * s0 / sum;
                d1 = amount * s1 / sum;
                d2 = amount * s2 / sum;
                long r0 = amount * s0 % sum, r1 = amount * s1 % sum, r2 = amount * s2 % sum;
                long left = amount - d0 - d1 - d2;
                // 剩下的一點一點給餘數大的（一樣時給存得多的），每桶最多抽到見底
                while (left > 0)
                {
                    int pick = -1;
                    long bestR = -1, bestS = -1;
                    if (d0 < s0 && (r0 > bestR || r0 == bestR && s0 > bestS)) { pick = 0; bestR = r0; bestS = s0; }
                    if (d1 < s1 && (r1 > bestR || r1 == bestR && s1 > bestS)) { pick = 1; bestR = r1; bestS = s1; }
                    if (d2 < s2 && (r2 > bestR || r2 == bestR && s2 > bestS)) { pick = 2; bestR = r2; bestS = s2; }
                    if (pick < 0) break;
                    if (pick == 0) { d0++; r0 = -1; }
                    else if (pick == 1) { d1++; r1 = -1; }
                    else { d2++; r2 = -1; }
                    left--;
                }
            }
            b.FishFeed -= (int)d0;
            b.Other -= (int)d1;
            b.Meat -= (int)d2;
            int drawn = (int)(d0 + d1 + d2);
            b.Total = Math.Max(0, b.Total - drawn);
            return drawn;
        }

        // ── 資訊框的行──

        /// <summary>熱量＋單位，數字和單位之間不空、不加千位分隔（`12000kcal`、`12000cal`）。單位照 UnitFor（中文 kcal，其他語言遊戲 mech_food_calories 的；FeedReader.UnitText）。</summary>
        internal static string KcalText(long kcal, string unit) => kcal.ToString(CultureInfo.InvariantCulture) + unit;

        /// <summary>
        /// 食物的熱量那行（1.8.0 第 ② 段）：物品身上當下的 CALORIE_VALUE_TAG（收成的特性、分包的飼料會變），
        /// 寫法和飼料分配器一樣（KcalText＋UnitFor 的單位：`1200kcal`，中文也寫 kcal、數字和單位不空格、不加千位分隔），白字。
        /// 一行、不換行（一格寬放不下就伸出去）。開關「顯示熱量」與走魚那條路的不加由呼叫端看。
        /// 數字照遊戲提示框直接寫（負數、0 照理不會，照寫）。
        /// </summary>
        internal static Line CalorieLine(long kcal, string unit) => new Line(KcalText(kcal, unit));

        /// <summary>
        /// 熱量那行的字：`12000kcal (15天)`（天數用剩幾天的短字 info_days_short、99+，Strings.NightsText，和電力收支的還撐幾天同一個寫法）；
        /// prefix 不是 null 時前面加它和半形空白（`肉 300kcal (8天)`、`飼料 4700kcal (40天)`）；沒有會吃的動物時只寫熱量（主線定的）。
        /// 設定說明的例子（Tips.FeedExample）用同一個組法。
        /// </summary>
        internal static string AmountText(Strings s, string unit, long kcal, bool nights, int n, string prefix)
        {
            string text = KcalText(kcal, unit);
            if (nights) text += " (" + s.NightsText(n) + ")";
            return prefix != null ? prefix + " " + text : text;
        }

        /// <summary>天數的顏色：今晚就有吃不到的（0）紅、1～3 晚橘、其他白。</summary>
        internal static LineColor NightsColor(int nights) => nights <= 0 ? LineColor.Red : nights <= 3 ? LineColor.Orange : LineColor.White;

        /// <summary>
        /// 只有一種食性時熱量那行的前綴：只有肉食魚的缸「肉」、只有植食魚的缸（別的 mod 才有）「飼料」；只有雜食、雜食＋植食、老鼠、
        /// 沒有會吃的動物不加（null）。混養缸寫兩行（MeatLine、FeedLine），不走這裡。有前綴的行就是只算那一種。
        /// </summary>
        internal static string SinglePrefix(Strings s, FeedOutcome o)
        {
            if (!o.Fish || !o.HasEaters || o.Mixed) return null;
            if (o.CanMeat && !o.CanNonMeat) return s.Meat;
            if (o.CanNonMeat && !o.CanMeat) return s.Feed;
            return null;
        }

        /// <summary>
        /// 飼料那行的字，照「飼料那行顯示」寫：
        /// - CaloriesAndDays（預設）：AmountText（有天數時 `12000kcal (15天)`、prefix 不是 null 時前面加它）。
        /// - Calories：去掉天數，`12000kcal`、`肉 300kcal`（prefix 照舊）。
        /// - Days：只寫天數、一律加前綴（prefix 是 null 的時候，沒有肉食魚的缸、餵老鼠的籠子與分配器，寫「飼料」）：`飼料 15天`、`肉 15天`。
        ///   天數照括號裡的短字（Strings.NightsText：info_days_short、99+），不跟「前綴長短」。沒有動物吃（nights 是 false，算不出天數）時回 null：那行不寫。
        /// 設定說明的三個例子（Tips.FeedLineShows）用同一個組法。
        /// </summary>
        internal static string LineText(Strings s, string unit, long kcal, bool nights, int n, string prefix, FeedLineMode mode)
        {
            switch (mode)
            {
                case FeedLineMode.Calories:
                    return AmountText(s, unit, kcal, false, 0, prefix);
                case FeedLineMode.Days:
                    if (!nights) return null;
                    return (prefix ?? s.Feed) + " " + s.NightsText(n);
                default:
                    return AmountText(s, unit, kcal, nights, n, prefix);
            }
        }

        /// <summary>
        /// 一行的熱量（只有一種食性、老鼠、沒有會吃的動物；「顯示飼料」是全部時，呼叫端看 mode 與「宿主有會吃的動物、或有分配器」）。kcal＝宿主寫 o.Kcal、
        /// 分配器寫 BinKcal。沒有會吃的動物時白字、不寫天數、不加前綴（只寫天數時整行不寫，回 null）；有的話前綴照 SinglePrefix、
        /// 顏色照 NightsColor（只寫熱量時也照天數上色：今晚就吃不到的紅、1～3 晚橘，主線定的）。寫法照 line（「飼料那行顯示」，LineText）。
        /// </summary>
        internal static Line? AmountLine(Strings s, string unit, long kcal, FeedOutcome o, FeedLineMode line)
        {
            if (!o.HasEaters)
            {
                var text = LineText(s, unit, kcal, false, 0, null, line);
                return text != null ? new Line(text) : (Line?)null;
            }
            return new Line(LineText(s, unit, kcal, true, o.Nights, SinglePrefix(s, o), line), NightsColor(o.Nights));
        }

        /// <summary>混養缸的「肉」那行：`肉 300kcal (8天)`，天數是肉食魚撐幾晚（MeatNights），顏色照 NightsColor。寫法照 line（LineText）。</summary>
        internal static Line MeatLine(Strings s, string unit, long kcal, FeedOutcome o, FeedLineMode line) =>
            new Line(LineText(s, unit, kcal, true, o.MeatNights, s.Meat, line), NightsColor(o.MeatNights));

        /// <summary>
        /// 混養缸的「飼料」那行：`飼料 4700kcal (40天)`，熱量是肉以外的，天數是不是肉食的魚撐幾晚（FeedNights），顏色照 NightsColor。
        /// 寫法照 line（LineText）。
        /// </summary>
        internal static Line FeedLine(Strings s, string unit, long kcal, FeedOutcome o, FeedLineMode line) =>
            new Line(LineText(s, unit, kcal, true, o.FeedNights, s.Feed, line), NightsColor(o.FeedNights));

        /// <summary>
        /// 宿主（循環水養殖系統、動物籠）的熱量的行：混養缸兩行，肉在前（熱量 MeatKcal、NonMeatKcal，兩行加起來＝吃得到的全部）；其他一行（AmountLine、o.Kcal）。
        /// 混養缸一定有會吃的動物，兩行一定有；一行的那種只寫天數、沒有會吃的動物時是 null。
        /// </summary>
        internal static (Line? first, Line? second) HostLines(Strings s, string unit, FeedOutcome o, FeedLineMode line) =>
            o.Mixed ? (MeatLine(s, unit, o.MeatKcal, o, line), FeedLine(s, unit, o.NonMeatKcal, o, line)) : (AmountLine(s, unit, o.Kcal, o, line), (Line?)null);

        /// <summary>
        /// 分配器自己的熱量的行：插在混養缸的分配器兩行（肉＝它的肉桶，飼料＝它的其他＋兩種魚飼料；天數照那一缸的兩群）；
        /// 其他一行（它自己吃得到的 BinKcal，前綴照 SinglePrefix）。寫法照 line（同 HostLines）。
        /// </summary>
        internal static (Line? first, Line? second) BinLines(Strings s, string unit, FeedBin b, FeedOutcome o, FeedLineMode line) =>
            o.Mixed ? (MeatLine(s, unit, Math.Max(0, b.Meat), o, line), FeedLine(s, unit, NonMeatKcal(b), o, line)) : (AmountLine(s, unit, BinKcal(b, o), o, line), (Line?)null);

        /// <summary>
        /// 原因行：今晚吃不到時一行橘字，沒有前綴（和機器的原因、「耐久低」一樣）。
        /// 是原因（Line.Reason）：熱度接在原因下面（分配器、動物籠、循環水養殖系統都是）。
        /// </summary>
        internal static Line? ReasonLine(Strings s, FeedReason r) => r switch
        {
            FeedReason.NoFeed => Line.Reason(s.NoFeed),
            FeedReason.NoMeat => Line.Reason(s.NoMeat),
            FeedReason.FeedZero => Line.Reason(s.FeedZero),
            _ => (Line?)null,
        };

        /// <summary>
        /// 鼠肉那行要不要寫：餵老鼠的分配器（或籠子）有鼠肉，「顯示飼料」「顯示朊病毒病」都不是不顯示。
        /// 「只有警告」只藏熱量那行，不管鼠肉（2026-11-29 實機測試後定的；取代表裡「只有警告＋只寫字不寫」）：
        /// 兩個設定各管各的，「顯示飼料」管熱量那行，「顯示朊病毒病」管鼠肉當不當警告（籠子的 ⚠ 照舊只在寫字並顯示警告時畫，CageWarning）。
        /// </summary>
        internal static bool WritesRatMeat(long ratMeat, bool feedsRats, FeedMode feed, RatAlertMode prion) =>
            feedsRats && ratMeat > 0 && feed != FeedMode.Off && prion != RatAlertMode.Off;

        /// <summary>鼠肉那行：橘字「鼠肉 1340」（前綴＋空格＋數字、不加單位；和 Tips.RatPrion 的 {1} 同一個組法）。不寫時 null。</summary>
        internal static Line? RatMeatLine(Strings s, long ratMeat, bool feedsRats, FeedMode feed, RatAlertMode prion) =>
            WritesRatMeat(ratMeat, feedsRats, feed, prion)
                ? Line.Prefixed(s.RatMeat, s.RatMeat, ratMeat.ToString(CultureInfo.InvariantCulture), LineColor.Orange)
                : (Line?)null;

        /// <summary>
        /// 動物籠的飼料 ⚠：「顯示飼料」不是不顯示，而且今晚有老鼠吃不到、或「顯示朊病毒病」是寫字並顯示警告而且能到的分配器有鼠肉。
        /// 這個 ⚠ 算在箱子上的動物那一邊（ItemReader.WithBox）；警告圖示的開關與「在箱子上顯示動物圖示」下拉另外套（IconSettings.AnimalStatus）。
        /// </summary>
        internal static bool CageWarning(FeedOutcome o, FeedMode feed, RatAlertMode prion) =>
            feed != FeedMode.Off && (o.Tonight != FeedReason.None || prion == RatAlertMode.Warning && o.RatMeat > 0);

        /// <summary>
        /// 循環水養殖系統的飼料 ⚠：「顯示飼料」不是不顯示，而且今晚有魚吃不到。養殖系統裡的鼠肉不標。
        /// 算養殖系統裡動物的部分（MachineInfo.AnimalStatus）。
        /// </summary>
        internal static bool RasWarning(FeedOutcome o, FeedMode feed) => feed != FeedMode.Off && o.Tonight != FeedReason.None;

        /// <summary>
        /// 遊戲 mech_food_calories（「{0} kcal」「{0}千卡」「{0} cal」）代入 sentinel 以後的字，去掉 sentinel 與前後的空白（含不斷行空白 U+00A0、U+202F），
        /// 剩下的就是單位（資訊框寫成數字和單位之間不空）。取到的字沒有 sentinel（字串表還沒載入、回的是 key）或剩下空的時回 null。
        /// </summary>
        internal static string UnitFrom(string formatted, string sentinel)
        {
            if (string.IsNullOrEmpty(formatted) || string.IsNullOrEmpty(sentinel)) return null;
            int at = formatted.IndexOf(sentinel, StringComparison.Ordinal);
            if (at < 0) return null;
            string unit = (formatted.Substring(0, at) + formatted.Substring(at + sentinel.Length)).Trim(' ', '\t', (char)0x00A0, (char)0x202F);
            return unit.Length == 0 ? null : unit;
        }

        /// <summary>拿不到遊戲的單位時用的（英文的 kcal），也是中文寫的單位。</summary>
        internal const string FallbackUnit = "kcal";

        /// <summary>
        /// 這個遊戲語言的熱量單位寫 kcal、不取遊戲的字嗎：遊戲是中文（語系代碼 zh 開頭；遊戲只有一個中文語系 zh，繁中是繁中 mod 在 zh 上轉的，
        /// 和 GameState.Words 判斷中文同一個條件）。遊戲的簡中寫「千卡」，使用者要 kcal。
        /// </summary>
        internal static bool ForcesKcal(string localeCode) => localeCode != null && localeCode.StartsWith("zh", StringComparison.Ordinal);

        /// <summary>
        /// 熱量的單位：中文（ForcesKcal）一律 kcal；其他語言照遊戲的 mech_food_calories 取出來的（gameUnit；法文 cal、俄文 ккал、其他 kcal），
        /// 取不到（null）時回 null，呼叫端用 FallbackUnit。
        /// </summary>
        internal static string UnitFor(string localeCode, string gameUnit) => ForcesKcal(localeCode) ? FallbackUnit : gameUnit;

        // ── 讀遊戲那一半的分類與算式（FeedReader 讀好 tag 交過來；審查後從 FeedReader 抽出來，離線測試直接測）──

        /// <summary>
        /// 魚缸格子裡的一個東西（AquacultureHelper.TickTank 969 行、TryFeed 1610 行）：魚或群（FISH_ITEM_TAG／FISH_GROUP_TAG）裡，種類認得、不是魚卵、
        /// 活的（群一律算活的：IsLiveStock）是會吃的魚，其他的魚不算；不是魚、不是群的東西，有 CALORIE_VALUE_TAG、不是罐頭的是食物（兩種魚飼料也是，袋子另外看）。
        /// </summary>
        internal static TankStock TankStockOf(bool fish, bool group, bool knownSpecies, bool roe, bool dead, bool canned, bool calorie)
        {
            if (fish || group) return knownSpecies && !roe && (group || !dead) ? TankStock.Eater : TankStock.Other;
            return calorie && !canned ? TankStock.Food : TankStock.Other;
        }

        /// <summary>
        /// 老鼠格子裡的一個東西（HusbandryHelper.GetReachableDispensers 611 行、TryFeed 669 行）：分配器（FEED_DISPENSER_TAG）、活的老鼠（屍體不算）、
        /// 只有籠子的格子才算的散放食物（有 CALORIE_VALUE_TAG、不是罐頭、不是兩種魚飼料：老鼠不吃魚飼料；主線定的：其他格子的食物不算）。
        /// </summary>
        internal static RatStock RatStockOf(bool dispenser, bool rat, bool dead, bool cageGrid, bool calorie, bool canned, bool fishFeed)
        {
            if (dispenser) return RatStock.Bin;
            if (rat) return dead ? RatStock.Other : RatStock.Eater;
            return cageGrid && calorie && !canned && !fishFeed ? RatStock.Food : RatStock.Other;
        }

        /// <summary>是肉（FoodItemHelper.IsMeatFood：MEAT_FOOD_TAG，或 MEAT_TYPE_TAG 不是空的）。</summary>
        internal static bool IsMeatFood(bool meatFoodTag, string meatType) => meatFoodTag || !string.IsNullOrEmpty(meatType);

        /// <summary>老鼠的飢餓上限（HusbandryHelper.GetMaxHunger：ANIMAL_MAX_HUNGER_TAG，不是正數時 1000）。</summary>
        internal static float RatMaxHunger(float tag) => tag > 0f ? tag : 1000f;

        /// <summary>
        /// 表上這個年齡的體重（照抄遊戲 private 的 AquacultureHelper.GetWeightAtAge，約 774 行）：stage＝FishSpecies.GetStage(age)（遊戲型別，FeedReader 算好交來）；
        /// 最後一個階段是那個階段的體重，其他照階段內的天數線性內插（Mathf.Lerp、Clamp01）、四捨五入（Mathf.RoundToInt：中間值取偶數）。
        /// 階段超出表、表是 null 回 0（遊戲會丟例外，這裡不畫錯）。
        /// </summary>
        internal static int WeightAtAge(int stage, int age, int[] weight, int[] start)
        {
            if (weight == null || start == null || stage < 0 || stage >= weight.Length) return 0;
            if (stage >= weight.Length - 1 || stage + 1 >= start.Length) return weight[stage];
            int span = start[stage + 1] - start[stage];
            if (span <= 0) return weight[stage];
            float t = (float)(age - start[stage]) / (float)span;
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            float a = weight[stage], b = weight[stage + 1];
            return (int)Math.Round((double)(a + (b - a) * t));
        }

        /// <summary>
        /// 一窩魚苗今晚的消耗（GetExpectedDrainTonight 2448 行的魚苗：只算成長）：GetFryGainPerNight＝數量（最少 1）× 幼年的體重 ÷ max(1, 幼年起始日 − 魚苗起始日)，
        /// × growthKcalPerGram（GetGrowthKcal，負的當 0）。還沒套「最少 5」。表太短回 0。
        /// </summary>
        internal static float FryDrain(int count, int[] start, int[] weight, float growthKcalPerGram)
        {
            if (start == null || weight == null || start.Length < 3 || weight.Length < 3) return 0f;
            int span = Math.Max(1, start[2] - start[1]);
            float gained = (float)(Math.Max(1, count) * weight[2]) / (float)span;
            return Math.Max(0f, gained) * growthKcalPerGram;
        }

        /// <summary>
        /// 一隻成魚今晚的消耗（GetExpectedDrainTonight → GetNightlyDrain(種, 年齡＋1, 增重)）：維持＝明天的體重 ÷ 100 × maintenanceKcalPer100gPerNight
        /// （老年減半，GetUpkeepKcal），加成長＝max(0, 明天的體重 − 今天的) × growthKcalPerGram。還沒套「最少 5」，魚卵另外加（FeedEater.Egg*）。
        /// </summary>
        internal static float FishDrain(int weightToday, int weightTomorrow, bool elderTomorrow, float maintenancePer100g, float growthKcalPerGram)
        {
            float upkeep = (float)weightTomorrow / 100f * maintenancePer100g;
            if (elderTomorrow) upkeep *= 0.5f;
            return upkeep + Math.Max(0f, (float)(weightTomorrow - weightToday)) * growthKcalPerGram;
        }

        /// <summary>魚卵長滿是幾克（GetEggTargetGrams 610 行：那個階段的體重 × eggLoadBodyRatio，Mathf.RoundToInt）。</summary>
        internal static int EggTarget(int stageWeight, float loadRatio) => (int)Math.Round((double)((float)stageWeight * loadRatio));

        /// <summary>
        /// 還要長幾克魚卵（AgeOneDay 約 1087～1125 行：會長魚卵（LaysEggs）、明天起是成年以上、CanGrowEggs（健康 ≥ 上限 × eggRegrowHealthRatio）時，
        /// 每晚長 Clamp(長滿 − 現在, 0, eggGramsPerNight)）。條件不成立時 0；健康當作不變（照讀那時的狀態）。
        /// </summary>
        internal static float EggLeft(bool laysEggs, bool adultTomorrow, float health, float maxHealth, float regrowRatio, int target, float grams) =>
            laysEggs && adultTomorrow && health >= maxHealth * regrowRatio ? Math.Max(0f, target - grams) : 0f;
    }
}
