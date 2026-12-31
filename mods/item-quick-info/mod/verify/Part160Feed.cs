using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 1.6.0 第 ④ 段：飼料的逐晚模擬（老鼠：穩態、新生鼠第一餐、一晚只用一台與換台那晚、已經在餵食至以上、餵食至 0%、
    /// 散放的食物一個一餐與浪費；魚：照比例抽、肉食只抽肉、魚飼料袋一點一點抽到 85%、其他食物整個吃掉、混養缸兩群各自的晚數、只有肉食的缸、肉食魚在只剩魚飼料的缸）、
    /// 99+、沒有會吃的動物、有動物沒有食物、原因的判斷、顏色、熱量的數字（宿主、分配器）、資訊框的行與行序、鼠肉與 ⚠ 的表（三選一 × 朊病毒病三種）、
    /// 籠子的 ⚠ 經過箱子上的動物那一邊、新設定（順序、預設、讀寫、缺 key、壞值、恢復動物頁、AffectsSnapshot）、字（en、zh、zh-Hant 逐字；9 種語言的例子和資訊框一樣）、
    /// 熱量單位的取法，和碰 Unity 那一半的原始碼（不叫走 GetTagReadonly 的 public 方法、一群一輪一次、三個建 ReadContext 的地方都給「顯示飼料」）。
    /// 預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void Part160Feed()
        {
            FeedRatSimulation();
            FeedFishSimulation();
            FeedDrawSplit();
            FeedReview();
            FeedReasons();
            FeedKcal();
            FeedLines();
            FeedRatMeatTable();
            FeedCageBox();
            FeedSettings();
            FeedStrings();
            FeedTips();
            FeedUnitText();
            FeedSource();
        }

        static FeedEater RatEater(float hunger, float drain = 65f, float max = 500f) =>
            new FeedEater { Hunger = hunger, MaxHunger = max, Drain = drain, Diet = FeedDiet.Omnivore };

        static FeedEater FishEater(FeedDiet diet, float hunger, float drain, float max) =>
            new FeedEater { Hunger = hunger, MaxHunger = max, Drain = drain, Diet = diet };

        static FeedBin Bin(int other = 0, int meat = 0, int feed = 0, int pct = 85, int ratMeat = 0, int total = -1) =>
            new FeedBin { Other = other, Meat = meat, FishFeed = feed, RatMeat = ratMeat, TargetPercent = pct, Total = total >= 0 ? total : other + meat + feed };

        static FeedFood Food(int kcal, bool meat = false, bool bag = false) => new FeedFood { Kcal = kcal, Meat = meat, Bag = bag };

        static FeedGroup Group(bool fish, bool cage, IEnumerable<FeedEater> eaters, IEnumerable<FeedBin> bins = null, IEnumerable<FeedFood> foods = null)
        {
            var g = new FeedGroup();
            g.Clear(fish, cage);
            foreach (var e in eaters) g.Add(e);
            if (bins != null) foreach (var b in bins) g.Add(b);
            if (foods != null) foreach (var f in foods) g.Add(f);
            return g;
        }

        static (int nights, FeedReason tonight) Sim(FeedGroup g, int maxNights = FeedRules.NightsCap)
        {
            FeedRules.Simulate(g, maxNights, out int n, out var r, out _, out _);
            return (n, r);
        }

        /// <summary>兩群各自的晚數：肉食魚、不是肉食的。</summary>
        static (int nights, FeedReason tonight, int meat, int feed) Sim2(FeedGroup g, int maxNights = FeedRules.NightsCap)
        {
            FeedRules.Simulate(g, maxNights, out int n, out var r, out int meat, out int feed);
            return (n, r, meat, feed);
        }

        /// <summary>老鼠（HusbandryHelper.TryFeed 的規則）。</summary>
        static void FeedRatSimulation()
        {
            // 穩態：40 隻、每晚 65、從 425 開始，40000 千卡：每晚 2600，15 晚吃滿；第 16 晚剩 1000，16 隻吃到（第 16 隻只吃到 25，算吃到了）、第 17 隻吃不到
            var steady = Group(false, true, Enumerable.Range(0, 40).Select(_ => RatEater(425f)), new[] { Bin(other: 40000) });
            Eq(Sim(steady), (15, FeedReason.None), "穩態：40 隻 × 65、40000 千卡撐 15 晚（第 16 晚吃到一部分的算吃到了）");
            var steadyOut = FeedRules.Summarize(steady, true);
            Check(steadyOut.HasEaters && steadyOut.HasBin && steadyOut.FeedsRats && steadyOut.Kcal == 40000 && steadyOut.Nights == 15 && steadyOut.Full, "穩態的結果：熱量 40000、15 晚");
            // 一晚的用量：只算今晚時抽掉 2600
            Sim(steady, 1);
            Eq(steady.WorkBins[0].Total, 40000 - 2600, "穩態：一晚剛好吃飢餓速度那麼多（40 × 65）");
            // 新生鼠（出生 125）：隔晚扣 65 剩 60，補到 425 抽 365
            Eq(Sim(Group(false, true, new[] { RatEater(125f) }, new[] { Bin(other: 365) })), (1, FeedReason.None), "新生鼠第一餐抽 365：365 剛好吃完、第二晚吃不到");
            var newborn = Group(false, true, new[] { RatEater(125f) }, new[] { Bin(other: 1000) });
            Sim(newborn, 1);
            Check(newborn.WorkBins[0].Total == 635 && Math.Abs(newborn.WorkHunger[0] - 425f) < 0.001f, "新生鼠：抽 365、飢餓值補到 425（餵食至 85%）");
            Eq(Sim(Group(false, true, new[] { RatEater(125f) }, new[] { Bin(other: 430) })).nights, 2, "新生鼠：365＋65 撐 2 晚");
            Eq(Sim(Group(false, true, new[] { RatEater(125f) }, new[] { Bin(other: 364) })).nights, 1, "新生鼠：364 只吃到一部分（424 ≥ 375）也算吃到了");
            // 一晚只用一台、換台那晚不算吃不到：A 只剩 30，扣完 300 抽 30 → 330（不到 75%）也不換台
            var two = Group(false, true, new[] { RatEater(365f) }, new[] { Bin(other: 30), Bin(other: 160) });
            Sim(two, 1);
            Check(two.WorkBins[0].Total == 0 && two.WorkBins[1].Total == 160 && Math.Abs(two.WorkHunger[0] - 330f) < 0.001f, "一隻一晚只用一台：A 抽完、B 沒動、飢餓值 330");
            Eq(Sim(two), (2, FeedReason.None), "換台那晚吃到一部分不算吃不到；第二晚換 B 抽 160，第三晚兩台都空");
            // 已經在餵食至以上（餵食至 60%、扣完 335 ≥ 300）：照遊戲不吃分配器，不算吃不到
            var above = Group(false, true, new[] { RatEater(400f) }, new[] { Bin(other: 1000, pct: 60) });
            Eq(Sim(above, 1), (1, FeedReason.None), "已經在餵食至以上：不吃分配器、不算吃不到");
            Eq(above.WorkBins[0].Total, 1000, "已經在餵食至以上：分配器一點都沒抽");
            var aboveFood = Group(false, true, new[] { RatEater(400f) }, new[] { Bin(other: 1000, pct: 60) }, new[] { Food(100) });
            Sim(aboveFood, 1);
            Check(aboveFood.WorkEaten[0] && Math.Abs(aboveFood.WorkHunger[0] - 435f) < 0.001f, "已經在餵食至以上、不到 75%：照遊戲接著吃散放的食物");
            // 之後每晚補到 60%（不到 75% 也算吃到）：第 2 晚抽 30、第 3～16 晚每晚 65（第 16 晚只剩 60），第 17 晚才吃不到
            Eq(Sim(above).nights, 17, "餵食至 60%：每晚補到 300（不到 75% 也算吃到），1000 千卡撐 17 晚");
            // 餵食至 0%：分配器有飼料也一口都不給 → 吃不到、原因「餵食至 0%」
            Eq(Sim(Group(false, true, new[] { RatEater(425f) }, new[] { Bin(other: 1000, pct: 0) })), (0, FeedReason.FeedZero), "餵食至 0%：今晚就吃不到、原因餵食至 0%");
            var zeroFood = Group(false, true, new[] { RatEater(425f) }, new[] { Bin(other: 1000, pct: 0) }, new[] { Food(300) });
            Eq(Sim(zeroFood), (2, FeedReason.None), "餵食至 0%＋散放的食物 300：今晚吃食物（補到 500），第三晚吃不到");
            Eq(FeedRules.Summarize(zeroFood, true).Kcal, 1300L, "餵食至 0% 的分配器也算進熱量（看得出有飼料，主線定的）＋散放的食物");
            // 散放的食物：一個一餐、整個吃掉
            var foods = Group(false, true, new[] { RatEater(425f), RatEater(425f) }, null, new[] { Food(100), Food(100), Food(100) });
            Eq(Sim(foods), (2, FeedReason.None), "三個食物兩隻：第一晚各吃一個（460）、第二晚不用吃、第三晚第一隻吃最後一個、第二隻吃不到");
            var waste = Group(false, true, new[] { RatEater(425f) }, null, new[] { Food(2000) });
            Sim(waste, 1);
            Check(waste.WorkEaten[0] && Math.Abs(waste.WorkHunger[0] - 500f) < 0.001f, "一個 2000 的食物：整個吃掉、補到上限 500（多的浪費）");
            Eq(Sim(waste).nights, 2, "2000 的食物只撐 2 晚（一個食物算一隻老鼠的一餐）");
            // 分配器吃完還不到 75% 才吃散放的（同一晚分配器餵飽了就不吃）
            var fed = Group(false, true, new[] { RatEater(425f) }, new[] { Bin(other: 1000) }, new[] { Food(100) });
            Sim(fed, 1);
            Check(!fed.WorkEaten[0], "分配器補到 425（≥ 375）：這晚不吃散放的食物");
            var lowTarget = Group(false, true, new[] { RatEater(425f) }, new[] { Bin(other: 1000, pct: 50) }, new[] { Food(100) });
            Sim(lowTarget, 1);
            Check(lowTarget.WorkEaten[0] && lowTarget.WorkBins[0].Total == 1000 - 0, "餵食至 50%：扣完 360 已經在 250 以上，不吃分配器、吃散放的");
            // 魚飼料老鼠不吃（籠子只剩魚飼料）
            Eq(Sim(Group(false, true, new[] { RatEater(425f) }, new[] { Bin(feed: 5000) })), (0, FeedReason.NoFeed), "籠子只剩魚飼料：老鼠吃不到、原因缺飼料");
            // 每隻每晚的消耗當作不變；不用吃的那晚不算
            Eq(Sim(Group(false, true, new[] { RatEater(500f, 35f) })), (3, FeedReason.None), "沒有食物、從 500 每晚 35：465、430、395 不用吃，第四晚 360 吃不到");
        }

        /// <summary>魚（AquacultureHelper.TryFeed 的規則）。</summary>
        static void FeedFishSimulation()
        {
            // 雜食照比例從三桶抽：700 的羅非魚扣完 475，補到 595 抽 120
            var omni = Group(true, false, new[] { FishEater(FeedDiet.Omnivore, 525f, 50f, 700f) }, new[] { Bin(other: 1000, meat: 2000, feed: 1000) });
            Sim(omni, 1);
            var ob = omni.WorkBins[0];
            Check(ob.Total == 4000 - 120 && ob.FishFeed + ob.Other + ob.Meat == 3880 && ob.FishFeed < 1000 && ob.Other < 1000 && ob.Meat < 2000, "雜食：魚飼料、其他、肉都照比例抽（一共 120）");
            Check(Math.Abs(omni.WorkHunger[0] - 595f) < 0.001f, "雜食：補到餵食至 85%（595）");
            // 肉食只抽肉
            var carn = Group(true, false, new[] { FishEater(FeedDiet.Carnivore, 600f, 100f, 800f) }, new[] { Bin(other: 10000, meat: 500, feed: 10000) });
            Sim(carn, 1);
            Check(carn.WorkBins[0].Meat == 320 && carn.WorkBins[0].Other == 10000 && carn.WorkBins[0].FishFeed == 10000, "肉食：只抽肉（500 抽 180 剩 320），其他與魚飼料沒動");
            // 肉食魚在只剩魚飼料的缸：缺肉
            var noMeat = Group(true, false, new[] { FishEater(FeedDiet.Carnivore, 600f, 100f, 800f) }, new[] { Bin(other: 10000, feed: 10000) });
            Eq(Sim(noMeat), (0, FeedReason.NoMeat), "肉食魚在只剩魚飼料與其他食物的缸：今晚吃不到、原因缺肉");
            var noMeatOut = FeedRules.Summarize(noMeat, true);
            Eq(noMeatOut.Kcal, 0L, "只有肉食魚：熱量是肉（0），魚飼料與其他食物不算");
            // 魚飼料袋一點一點抽到 85%、袋子留著；抽完 75% 以上就不再看下一個
            var bags = Group(true, false, new[] { FishEater(FeedDiet.Omnivore, 450f, 50f, 700f) }, null, new[] { Food(50, bag: true), Food(1000, bag: true), Food(300, meat: true) });
            Sim(bags, 1);
            Check(bags.WorkFoods[0].Kcal == 0 && bags.WorkFoods[1].Kcal == 855 && !bags.WorkEaten[0] && !bags.WorkEaten[1] && !bags.WorkEaten[2] && Math.Abs(bags.WorkHunger[0] - 595f) < 0.001f,
                "魚飼料袋：第一袋 50 抽光、第二袋抽 145 到 595（85%），袋子留著、肉沒動");
            Eq(Sim(bags).tonight, FeedReason.None, "魚飼料袋夠吃：今晚吃得到");
            // 其他食物整個吃掉、一晚一個
            var whole = Group(true, false, new[] { FishEater(FeedDiet.Omnivore, 450f, 50f, 700f) }, null, new[] { Food(100), Food(100) });
            Sim(whole, 1);
            Check(whole.WorkEaten[0] && !whole.WorkEaten[1] && Math.Abs(whole.WorkHunger[0] - 500f) < 0.001f, "其他食物：整個吃掉、一晚一個（吃完 500 不到 75% 也不吃第二個）");
            // 肉食魚跳過魚飼料袋、吃缸裡的肉（整個）
            var carnFood = Group(true, false, new[] { FishEater(FeedDiet.Carnivore, 600f, 100f, 800f) }, null, new[] { Food(1000, bag: true), Food(300, meat: true) });
            Sim(carnFood, 1);
            Check(carnFood.WorkFoods[0].Kcal == 1000 && carnFood.WorkEaten[1] && Math.Abs(carnFood.WorkHunger[0] - 800f) < 0.001f, "肉食：魚飼料袋不吃、肉整個吃掉補到上限 800");
            // 植食（遊戲沒有，照旗標寫）：不吃肉
            var herb = Group(true, false, new[] { FishEater(FeedDiet.Herbivore, 450f, 50f, 700f) }, new[] { Bin(meat: 1000) }, new[] { Food(300, meat: true) });
            Eq(Sim(herb), (0, FeedReason.NoFeed), "植食：分配器的肉、缸裡的肉都不吃");
            // 混養缸（取代受肉限制）：兩群各自算到第一次吃不到。雜食 A 先抽（照比例抽到一點肉），肉食 B 抽剩下的肉，
            // 第二晚 B 沒肉；A 之後兩晚吃一次 100，其他 896 撐到第 20 晚（第 18 晚只剩 96、吃到一部分算吃到了）。完整的兩行在 Part160Split
            var mixed = Group(true, false, new[] { FishEater(FeedDiet.Omnivore, 525f, 50f, 700f), FishEater(FeedDiet.Carnivore, 600f, 100f, 800f) },
                new[] { Bin(other: 1000, meat: 150) });
            Eq(Sim2(mixed), (1, FeedReason.None, 1, 20), "混養缸：肉食魚第二晚吃不到、雜食魚撐 20 晚（一直算到兩群都吃不到過）");
            var mixedOut = FeedRules.Summarize(mixed, true);
            Check(mixedOut.Mixed && mixedOut.MeatKcal == 150 && mixedOut.NonMeatKcal == 1000 && mixedOut.Kcal == 1150, "混養缸：肉 150、肉以外 1000，加起來是吃得到的 1150");
            // 混養缸、雜食先吃不到（肉食排前面先抽光 100 的肉，雜食同一晚沒得吃；肉食第二晚才吃不到）
            var mixedFeed = Group(true, false, new[] { FishEater(FeedDiet.Carnivore, 600f, 100f, 800f), FishEater(FeedDiet.Omnivore, 525f, 50f, 700f) },
                new[] { Bin(meat: 100) });
            Eq(Sim2(mixedFeed), (0, FeedReason.NoFeed, 1, 0), "混養缸、雜食先吃不到：今晚缺飼料；肉食魚撐 1 晚、雜食魚 0 晚");
            // 只有肉食魚的缸：一行、加「肉」（取代第④段的不加前綴）
            var onlyCarn = Group(true, false, new[] { FishEater(FeedDiet.Carnivore, 600f, 100f, 800f) }, new[] { Bin(other: 10000, meat: 150) });
            var onlyCarnOut = FeedRules.Summarize(onlyCarn, true);
            Check(!onlyCarnOut.Mixed && onlyCarnOut.Nights == 1 && onlyCarnOut.Kcal == 150, "只有肉食魚：不是混養，熱量是肉 150、撐 1 晚");
            Eq(AmountAll(EnL, "kcal", onlyCarnOut.Kcal, onlyCarnOut).Text, "Meat 150kcal (1d)", "只有肉食魚的缸：加「肉」");
            // 消耗最少 5（HandleHunger 的 Mathf.Max(5f, …)）
            var tiny = Group(true, false, new[] { FishEater(FeedDiet.Omnivore, 530f, 0f, 700f) });
            Sim(tiny, 1);
            Check(Math.Abs(tiny.WorkHunger[0] - 525f) < 0.001f, "魚每晚最少扣 5");
            // 99+
            Eq(Sim(Group(false, true, new[] { RatEater(425f) }, new[] { Bin(other: 40000) })).nights, FeedRules.NightsCap, "一隻老鼠 40000 千卡：超過 99 晚");
            // 只算今晚（只要原因、⚠）：吃得到時 nights 是 1
            var once = FeedRules.Summarize(Group(false, true, new[] { RatEater(425f) }, new[] { Bin(other: 40000) }), false);
            Check(!once.Full && once.Nights == 1 && once.Tonight == FeedReason.None, "只算今晚：Full 是 false、今晚吃得到");
            // 緩衝區重複用：同樣大小再算一次不換陣列
            var reuse = Group(false, true, new[] { RatEater(425f) }, new[] { Bin(other: 1000) });
            Sim(reuse, 1);
            var hungerArray = reuse.WorkHunger;
            Sim(reuse, 1);
            Check(ReferenceEquals(hungerArray, reuse.WorkHunger) && reuse.WorkBins[0].Total == 935, "模擬的工作區重複用、每次從讀到的值重來");
            reuse.Clear(false, false);
            Eq(reuse.EaterCount + reuse.BinCount + reuse.FoodCount, 0, "Clear 只歸零計數");
        }

        /// <summary>照比例抽（最大餘數法，決定的「模擬用比例近似就好」）。</summary>
        static void FeedDrawSplit()
        {
            // 115 從 1000／1000／2000：28.75、28.75、57.5 → 餘數大的先補：29、29、57
            var b = Bin(other: 1000, meat: 2000, feed: 1000);
            Simulate1(ref b, 115, true, true, true);
            Eq((b.FishFeed, b.Other, b.Meat, b.Total), (971, 971, 1943, 3885), "雜食抽 115：29／29／57");
            var r = Bin(other: 1000, meat: 1000, feed: 5000);
            Simulate1(ref r, 65, false, true, true);
            Eq((r.FishFeed, r.Other + r.Meat, r.Total), (5000, 1935, 6935), "老鼠：魚飼料不抽、其他與肉一共抽 65");
            var all = Bin(other: 10, meat: 5);
            Simulate1(ref all, 100, false, true, true);
            Eq((all.Other, all.Meat, all.Total), (0, 0, 0), "要的比有的多：全部抽走");
            var empty = Bin(other: 100, total: 0);
            Simulate1(ref empty, 50, false, true, true);
            Eq(empty.Other, 100, "總數 0：一點都抽不到（遊戲 DrawKcal 照總數擋）");
        }

        static void Simulate1(ref FeedBin b, int amount, bool feed, bool other, bool meat) => FeedRules.Draw(ref b, amount, feed, other, meat);

        /// <summary>今晚的原因。</summary>
        static void FeedReasons()
        {
            Eq(Sim(Group(false, true, new[] { RatEater(425f) })).tonight, FeedReason.NoFeed, "老鼠沒有食物：缺飼料");
            Eq(Sim(Group(true, false, new[] { FishEater(FeedDiet.Omnivore, 450f, 50f, 700f), FishEater(FeedDiet.Carnivore, 600f, 100f, 800f) }, new[] { Bin(other: 0) })).tonight,
                FeedReason.NoFeed, "雜食與肉食都吃不到：缺飼料（不是都是肉食魚）");
            Eq(Sim(Group(true, false, new[] { FishEater(FeedDiet.Carnivore, 600f, 100f, 800f), FishEater(FeedDiet.Carnivore, 600f, 100f, 800f) })).tonight,
                FeedReason.NoMeat, "吃不到的都是肉食魚：缺肉");
            // 有因為 0% 擋住的就是餵食至 0%：雜食的被 0% 擋住、肉食的根本沒有肉
            var zeroMix = Group(true, false, new[] { FishEater(FeedDiet.Omnivore, 450f, 50f, 700f), FishEater(FeedDiet.Carnivore, 600f, 100f, 800f) }, new[] { Bin(other: 1000, pct: 0) });
            Eq(Sim(zeroMix), (0, FeedReason.FeedZero), "吃不到的裡有被 0% 擋住的：餵食至 0%（優先）");
            // 第一晚吃得到、之後才吃不到：今晚沒有原因
            Eq(Sim(Group(false, true, new[] { RatEater(500f) })).tonight, FeedReason.None, "今晚不用吃：沒有原因");
            // 混養缸、肉食魚被餵食至 0% 擋住：原因照舊是餵食至 0%（混養缸一直寫兩行，取代 Claude 定的 8「不算受肉限制」）
            var zeroCarn = Group(true, false, new[] { FishEater(FeedDiet.Omnivore, 700f, 50f, 700f), FishEater(FeedDiet.Carnivore, 600f, 100f, 800f) }, new[] { Bin(meat: 1000, pct: 0) });
            Eq(Sim(zeroCarn), (0, FeedReason.FeedZero), "混養缸、肉食魚被 0% 擋住：原因餵食至 0%");
        }

        /// <summary>熱量的數字（主線定的）。</summary>
        static void FeedKcal()
        {
            // 老鼠：每台總數 − 魚飼料（≥ 0）＋籠子的散放食物
            var rats = Group(false, true, new[] { RatEater(425f) }, new[] { Bin(other: 1000, feed: 300), Bin(feed: 500, total: 400) }, new[] { Food(250) });
            var ro = FeedRules.Summarize(rats, true);
            Eq(ro.Kcal, 1250L, "老鼠：1000＋（400−500 當 0）＋散放 250");
            Eq(FeedRules.BinKcal(rats.Bins[0], ro), 1000L, "老鼠的分配器自己：總數 − 魚飼料");
            // 魚：照缸裡魚的食性
            var omniTank = Group(true, false, new[] { FishEater(FeedDiet.Omnivore, 600f, 50f, 700f) }, new[] { Bin(other: 1000, meat: 2000, feed: 3000) }, new[] { Food(500, bag: true), Food(200, meat: true), Food(100) });
            var oo = FeedRules.Summarize(omniTank, true);
            Eq(oo.Kcal, 6800L, "雜食缸：分配器三桶＋魚飼料袋＋肉＋其他食物");
            Eq(oo.MeatKcal, 2200L, "雜食缸的肉：分配器的肉＋缸裡的肉類食物");
            Eq(FeedRules.BinKcal(omniTank.Bins[0], oo), 6000L, "雜食缸的分配器自己：三桶");
            var carnTank = Group(true, false, new[] { FishEater(FeedDiet.Carnivore, 700f, 50f, 800f) }, new[] { Bin(other: 1000, meat: 2000, feed: 3000) }, new[] { Food(500, bag: true), Food(200, meat: true), Food(100) });
            var co = FeedRules.Summarize(carnTank, true);
            Eq(co.Kcal, 2200L, "只有肉食魚：分配器的肉＋缸裡的肉類食物");
            Eq(FeedRules.BinKcal(carnTank.Bins[0], co), 2000L, "只有肉食魚的分配器自己：它的肉");
            var herbTank = Group(true, false, new[] { FishEater(FeedDiet.Herbivore, 600f, 50f, 700f) }, new[] { Bin(other: 1000, meat: 2000, feed: 3000) }, new[] { Food(500, bag: true), Food(200, meat: true), Food(100) });
            Eq(FeedRules.Summarize(herbTank, true).Kcal, 4600L, "只有植食：不算肉");
            // 沒有會吃的動物：缸是總數（雜食的看法）＋缸裡的食物；其他地方是總數 − 魚飼料
            var emptyTank = Group(true, false, new FeedEater[0], new[] { Bin(other: 1000, feed: 500) }, new[] { Food(300, meat: true) });
            var eo = FeedRules.Summarize(emptyTank, true);
            Check(!eo.HasEaters && eo.HasBin && eo.Kcal == 1800 && eo.Tonight == FeedReason.None, "空的缸：分配器總數＋缸裡的食物、沒有原因");
            Eq(FeedRules.BinKcal(emptyTank.Bins[0], eo), 1500L, "空的缸的分配器自己：總數（雜食的看法）");
            var emptyCage = Group(false, true, new FeedEater[0], new[] { Bin(other: 1000, feed: 500, ratMeat: 40, meat: 40) });
            var ec = FeedRules.Summarize(emptyCage, true);
            Check(ec.Kcal == 1040 && ec.FeedsRats && ec.RatMeat == 40, "空的籠子：總數 − 魚飼料；籠子的分配器算餵老鼠的");
            Eq(FeedRules.BinKcal(emptyCage.Bins[0], ec), 1040L, "空的籠子的分配器自己：總數 − 魚飼料");
            var loose = Group(false, false, new FeedEater[0], new[] { Bin(other: 1000, ratMeat: 10, meat: 10) });
            var lo = FeedRules.Summarize(loose, true);
            Check(!lo.FeedsRats && lo.RatMeat == 10, "店裡散放、同一區沒有老鼠：不算餵老鼠的");
            Check(FeedRules.Summarize(Group(false, false, new[] { RatEater(500f) }, new[] { Bin(other: 1000) }), true).FeedsRats, "同一區有老鼠：算餵老鼠的");
            Check(FeedRules.BinKcal(Bin(other: 1000, feed: 500), default) == 1000, "不屬於任何一群（別的格槽）：總數 − 魚飼料");
        }

        /// <summary>資訊框的行：熱量那行、顏色、原因行、行序。</summary>
        static void FeedLines()
        {
            Eq((FeedRules.NightsColor(0), FeedRules.NightsColor(1), FeedRules.NightsColor(3), FeedRules.NightsColor(4), FeedRules.NightsColor(FeedRules.NightsCap)),
                (LineColor.Red, LineColor.Orange, LineColor.Orange, LineColor.White, LineColor.White), "天數的顏色：0 紅、1～3 橘、4 以上白");
            var o = new FeedOutcome { HasEaters = true, Nights = 15 };
            var line = AmountAll(EnL, "kcal", 12000, o);
            Check(line.Text == "12000kcal (15d)" && line.Color == LineColor.White && line.Prefix == null, "12000kcal (15d)：白字、沒有前綴（不拆兩行）");
            Eq(AmountAll(HantL, "kcal", 12000, o).Text, "12000kcal (15天)", "繁中：12000kcal (15天)");
            Eq(AmountAll(HansL, "kcal", 12000, o).Text, "12000kcal (15天)", "簡中：12000kcal (15天)");
            Eq(AmountAll(En, "kcal", 12000, o).Text, "12000kcal (15d)", "短前綴那份也一樣（天數一律用短字）");
            Eq(AmountAll(EnL, "kcal", 1234567, o).Text, "1234567kcal (15d)", "不加千位分隔");
            var full = new FeedOutcome { HasEaters = true, Nights = FeedRules.NightsCap };
            Eq(AmountAll(EnL, "kcal", 40000, full).Text, "40000kcal (99+d)", "超過 99 晚：99+");
            Eq(AmountAll(HantL, "kcal", 40000, full).Text, "40000kcal (99+天)", "繁中 99+");
            var zero = AmountAll(EnL, "kcal", 0, new FeedOutcome { HasEaters = true, Nights = 0 });
            Check(zero.Text == "0kcal (0d)" && zero.Color == LineColor.Red, "今晚就吃不到：0kcal (0d) 紅字");
            var three = AmountAll(HantL, "kcal", 0, new FeedOutcome { HasEaters = true, Nights = 3 });
            Check(three.Text == "0kcal (3天)" && three.Color == LineColor.Orange, "有動物、什麼食物都沒有：照寫 0kcal (3天)、橘字");
            var none = AmountAll(EnL, "kcal", 1000, new FeedOutcome { HasEaters = false, Nights = 0 });
            Check(none.Text == "1000kcal" && none.Color == LineColor.White, "沒有會吃的動物：只寫熱量、白字、不寫天數");
            // 原因行：橘字、沒有前綴
            foreach (var (r, en, zh, hant) in new[] { (FeedReason.NoFeed, "No feed", "缺饲料", "缺飼料"), (FeedReason.NoMeat, "No meat", "缺肉", "缺肉"), (FeedReason.FeedZero, "Feed up to 0%", "喂食至 0%", "餵食至 0%") })
            {
                var l = FeedRules.ReasonLine(EnL, r).Value;
                Check(l.Text == en && l.Color == LineColor.Orange && l.Prefix == null, $"原因 {r}：「{en}」橘字");
                Eq(FeedRules.ReasonLine(HansL, r).Value.Text, zh, $"簡中原因 {r}");
                Eq(FeedRules.ReasonLine(HantL, r).Value.Text, hant, $"繁中原因 {r}");
            }
            Check(!FeedRules.ReasonLine(EnL, FeedReason.None).HasValue, "今晚吃得到：沒有原因行");
            // 循環水養殖系統的行序：名稱 → 機器的原因 → 飼料的原因 → ⚠ 的濾材 → 液量、純度 → 濾材 → 熱量那行 → 剩幾天、成品 → 電
            var m = new MachineInfo
            {
                Reason = Reason.NoInput, Power = PowerKind.Battery, Energy = 41, Filters = new FilterInfo(),
                FeedReason = new Line("No feed", LineColor.Orange), FeedLine = new Line("12000kcal (0d)", LineColor.Red), OutputCount = 2,
            };
            Eq(Join(Rules.MachineLines(EnL, m, All)), "No input / No feed / No filter / 12000kcal (0d) / Output 2 / 41kJ", "行序：原因 → 飼料的原因 → ⚠ 的濾材 → 熱量那行 → 成品 → 電");
            var filter = new FilterInfo();
            filter.Add(400, 1000);
            m.Filters = filter;
            m.Water = Water(4000000, 9852);
            Eq(Join(Rules.MachineLines(EnL, m, All)), "No input / No feed / Filter 400 / 98.5% / 4000ml / 12000kcal (0d) / Output 2 / 41kJ", "行序：液量、純度、濾材之後才是熱量那行");
            m.FeedReason = null;
            m.FeedLine = null;
            Eq(Join(Rules.MachineLines(EnL, m, All)), "No input / Filter 400 / 98.5% / 4000ml / Output 2 / 41kJ", "沒有飼料的行時照舊");
            m.Reason = Reason.None;
            m.FeedReason = new Line("No meat", LineColor.Orange);
            Eq(Join(Rules.MachineLines(EnL, m, new Display { MachineReason = false })), "No meat / Filter 400 / 98.5% / 4000ml / Output 2 / 41kJ", "飼料的原因不看「顯示原因」（照「顯示飼料」，MachineRules 組好才給）");
        }

        /// <summary>鼠肉與 ⚠ 的表。</summary>
        static void FeedRatMeatTable()
        {
            var feeds = new[] { FeedMode.Off, FeedMode.WarningOnly, FeedMode.All };
            foreach (var feed in feeds)
                foreach (var prion in new[] { RatAlertMode.Off, RatAlertMode.Text, RatAlertMode.Warning })
                {
                    // 決定 365：「只有警告」只藏熱量那行，鼠肉照「顯示朊病毒病」（只有警告＋只寫字也寫）
                    bool line = feed != FeedMode.Off && prion != RatAlertMode.Off;
                    bool warn = feed != FeedMode.Off && prion == RatAlertMode.Warning;
                    var l = FeedRules.RatMeatLine(EnL, 1340, true, feed, prion);
                    Eq(l.HasValue, line, $"顯示飼料 {feed}＋朊病毒病 {prion}：鼠肉那行");
                    if (l.HasValue) Check(l.Value.Text == "Rat meat 1340" && l.Value.Color == LineColor.Orange, $"{feed}＋{prion}：橘字 Rat meat 1340");
                    Eq(FeedRules.CageWarning(new FeedOutcome { RatMeat = 1340 }, feed, prion), warn, $"顯示飼料 {feed}＋朊病毒病 {prion}：籠子的 ⚠（有鼠肉、今晚吃得到）");
                    Check(!FeedRules.RatMeatLine(EnL, 1340, false, feed, prion).HasValue, $"{feed}＋{prion}：不是餵老鼠的分配器不寫");
                    Check(!FeedRules.RatMeatLine(EnL, 0, true, feed, prion).HasValue && !FeedRules.CageWarning(new FeedOutcome(), feed, prion), $"{feed}＋{prion}：沒有鼠肉不寫、不畫");
                    Eq(FeedRules.CageWarning(new FeedOutcome { Tonight = FeedReason.NoFeed }, feed, prion), feed != FeedMode.Off, $"{feed}＋{prion}：今晚有老鼠吃不到時籠子 ⚠（顯示飼料不是不顯示）");
                    Eq(FeedRules.RasWarning(new FeedOutcome { Tonight = FeedReason.NoMeat, RatMeat = 1340 }, feed), feed != FeedMode.Off, $"{feed}：養殖系統今晚有魚吃不到時 ⚠");
                }
            Check(!FeedRules.RasWarning(new FeedOutcome { RatMeat = 1340 }, FeedMode.All), "養殖系統裡的鼠肉不畫 ⚠");
            Eq(FeedRules.RatMeatLine(HantL, 1340, true, FeedMode.All, RatAlertMode.Text).Value.Text, "鼠肉 1340", "繁中：鼠肉 1340（不加單位）");
            Eq(FeedRules.RatMeatLine(HansL, 1340, true, FeedMode.All, RatAlertMode.Text).Value.Text, "鼠肉 1340", "簡中：鼠肉 1340");
            Loc.Use(Lang.En);
            Check(Tips.RatPrion(EnL).Contains(FeedRules.RatMeatLine(EnL, 1340, true, FeedMode.All, RatAlertMode.Text).Value.Text + " (needs Show feed)"), "鼠肉那行和朊病毒病說明的例子同一個組法");
        }

        /// <summary>
        /// 籠子的飼料 ⚠：算箱子上的動物那一邊，跟著「在箱子上顯示動物圖示」與警告圖示的開關：
        /// 照 ItemReader.WithBox 的做法（箱子那份 ContainerStatus，再併上動物那一邊換算好的 ⚠）和「箱子表的動物那一邊多一個 ⚠ 再換算」一樣。
        /// </summary>
        static void FeedCageBox()
        {
            var boxes = new[]
            {
                new BoxSummary(), new BoxSummary { Idle = 1, Machines = 1 }, new BoxSummary { IdleEmpty = 1, Machines = 1 }, new BoxSummary { Done = 1, Machines = 1 },
                new BoxSummary { Warning = 1, Done = 1, Others = 2 }, new BoxSummary { Ready = 1, Others = 1 }, new BoxSummary { Idle = 2, Done = 1, Ready = 1, Machines = 3 },
                new BoxSummary { AnimalWarning = 1, Animals = 1 }, new BoxSummary { AnimalDone = 2, Animals = 2, Idle = 1, Machines = 1 },
            };
            var feedWarn = new ItemStatus(StatusIcon.Warning, false);
            int n = 0;
            foreach (ContainerIconMode mode in Enum.GetValues(typeof(ContainerIconMode)))
                foreach (AnimalIconMode animals in Enum.GetValues(typeof(AnimalIconMode)))
                    foreach (bool warning in new[] { true, false })
                        foreach (IdleIconMode idle in Enum.GetValues(typeof(IdleIconMode)))
                            foreach (bool done in new[] { true, false })
                                foreach (bool ready in new[] { true, false })
                                {
                                    var cfg = new IconSettings { Containers = mode, Animals = animals, Warning = warning, Idle = idle, Done = done, TurboReady = ready };
                                    foreach (var b in boxes)
                                    {
                                        var plus = b;
                                        plus.AnimalWarning++;
                                        plus.Animals++;
                                        var want = cfg.ContainerStatus(plus);
                                        var got = IconSettings.Merge(cfg.ContainerStatus(b), cfg.AnimalStatus(feedWarn));
                                        Check(got.Equals(want), $"籠子的飼料 ⚠：{mode}、動物 {animals}、警告 {warning}、閒置 {idle}、完成 {done}、就緒 {ready}、箱子 {b}");
                                        // 動物那一邊畫不出 ⚠ 時，籠子的飼料 ⚠ 不改箱子上的圖示（FeedReader.CageWarns 照 AnimalWarns 根本不算）
                                        if (!cfg.AnimalWarns) Check(got.Equals(cfg.ContainerStatus(b)), $"動物那一邊畫不出 ⚠：箱子上的圖示照舊（{mode}、{animals}、警告 {warning}）");
                                        n++;
                                    }
                                }
            Eq(n, 4 * 3 * 2 * 3 * 2 * 2 * boxes.Length, "籠子的 ⚠ 組合數");
            Eq(new IconSettings { Containers = ContainerIconMode.Off, Animals = AnimalIconMode.WarningOnly }.AnimalStatus(feedWarn).Icon, StatusIcon.Warning,
                "機器那個不顯示、動物那個只有警告：籠子 ⚠");
            Check(new IconSettings { Animals = AnimalIconMode.Off }.AnimalStatus(feedWarn).IsEmpty, "動物那個不顯示：不畫");
            Check(new IconSettings { Warning = false }.AnimalStatus(feedWarn).IsEmpty, "警告圖示關掉：不畫");
            Check(!new IconSettings { Animals = AnimalIconMode.Off }.AnimalWarns && !new IconSettings { Warning = false }.AnimalWarns
                && new IconSettings { Containers = ContainerIconMode.Off }.AnimalWarns, "AnimalWarns：只看警告圖示與動物那個，機器那個不管");
            // 和籠子自己的耐久低合併：⚠ 照舊是一個 ⚠
            var cfg2 = new IconSettings();
            Eq(cfg2.AnimalStatus(IconSettings.Merge(new ItemStatus(StatusIcon.Warning, false), feedWarn)).ToString(), "警告", "耐久低＋飼料 ⚠：一個 ⚠");
        }

        /// <summary>「顯示飼料」的設定。</summary>
        static void FeedSettings()
        {
            var d = SettingDefs.ShowFeed;
            Check(d.IsChoice && d.Key == "ShowFeed" && d.Page == SettingPage.Animals && d.Default == (int)FeedMode.All, "顯示飼料：三選一、key ShowFeed、動物頁、預設全部");
            Eq(string.Join(",", d.Choices), "Off,WarningOnly,All", "存的名稱照下拉的慣例（和箱子上的圖示一樣）");
            Eq(string.Join(",", Enum.GetNames(typeof(FeedMode))), "Off,WarningOnly,All", "FeedMode 的順序就是下拉的順序");
            Eq((d.Index, SettingDefs.ShowRatDisease.Index), (SettingDefs.ShowAnimalHealth.Index + 1, d.Index + 3), "放在健康值下面（1.8.0 下面再接飼料那行顯示，老鼠頁第一列是老鼠的體重）");
            Eq(string.Join(",", SettingDefs.All.Where(x => x.Page == SettingPage.Animals).Select(x => x.Key)),
                "AnimalContainerIcons,ShowAnimalSex,ShowAnimalAge,ShowFishWeightAndMeat,ShowAnimalStatus,ShowAnimalHealth,ShowFeed,FeedLineShows",
                "動物頁 8 列（在最上面加在箱子上顯示動物圖示，在最後加飼料那行顯示，在年齡下面加魚的體重和肉量）");
            Eq(SettingDefs.All.Count, 92, "設定共 92 個（1.8.0 加水分收集器裝滿才打勾，第 ② 段加物品頁四個，加飼料那行顯示，加顯示報廢機器狀態，加顯示模組編程器，加魚的體重和肉量、老鼠的體重，加掃描器頁的四格，1.11.0 第二段加槍械頁的 8 列，1.12.0 加液體頁的顯示液體名稱，1.12.0 第二段加物品頁的顯示違禁品等級、顯示密碼解序器晶片種類，1.13.0 加槍械頁的顯示槍械口徑，1.13.0 第二段加一般頁的顯示1×1物品的資訊、物品頁的顯示哪些模組效果；加文字粗細；1.14.0 加液體量單位、電量單位；1.14.0 第 3 段加資訊框位置；1.14.0 第 4 段加顯示水的等級、模組的字；加物品頁的顯示釀酒前的狀態）");
            Check(SettingDefs.AffectsSnapshot(d), "會影響全店快照（循環水養殖系統的飼料 ⚠ 在快照裡）");
            Eq(d.ChoiceLabels.Length, 3, "三個選項都有字");
            foreach (var (lang, labels) in new[] { (Lang.En, "Off,Warning only,All"), (Lang.ZhHans, "不显示,只有警告,全部"), (Lang.ZhHant, "不顯示,只有警告,全部") })
            {
                Loc.Use(lang);
                Eq(string.Join(",", d.ChoiceLabels.Select(f => f())), labels, $"{lang} 選項的字用現成的 opt_dont_show／opt_warning_only／opt_all");
            }
            Loc.Use(Lang.En);
            // 讀寫
            var problems = new List<string>();
            var v = SettingValues.Parse(new Dictionary<string, string> { ["ShowUseCount"] = "false" }, problems);
            Check(v.Get(d) == (int)FeedMode.All && problems.Count == 0, "沒寫：預設全部、不記問題");
            var notes = new List<string>();
            var old = SettingValues.FromOldConfig(new Dictionary<string, string> { ["ShowFeed"] = "" }, problems, notes);
            Check(old.Get(d) == (int)FeedMode.All && problems.Count == 0 && notes.Count == 0, "舊的 ModConfig（探測到 \"\"）：用預設");
            foreach (var (text, want) in new[] { ("Off", FeedMode.Off), (" warningonly ", FeedMode.WarningOnly), ("ALL", FeedMode.All) })
            {
                problems.Clear();
                var p = SettingValues.Parse(new Dictionary<string, string> { ["ShowFeed"] = text }, problems);
                Check(p.Get(d) == (int)want && problems.Count == 0, $"讀「{text}」：{want}");
                var written = p.Entries().ToDictionary(e => e.key, e => e.kind == SettingKind.Toggle ? (e.value != 0 ? "true" : "false") : e.name);
                Eq(written["ShowFeed"], want.ToString(), $"{want} 寫出去的是名稱");
                Eq(SettingValues.Parse(written, problems).Get(d), (int)want, $"{want} 寫出讀回一樣");
            }
            foreach (var bad in new[] { "1", "true", "Warning", "On" })
            {
                problems.Clear();
                var p = SettingValues.Parse(new Dictionary<string, string> { ["ShowFeed"] = bad }, problems);
                Check(p.Get(d) == (int)FeedMode.All && problems.SequenceEqual(new[] { $"ShowFeed＝{bad}" }), $"壞值「{bad}」：退回預設、記一行");
            }
            // 恢復動物頁
            var r = new SettingValues();
            r.Set(d, (int)FeedMode.Off);
            r.Set(SettingDefs.ShowRatPrion, (int)RatAlertMode.Warning);
            Eq(r.ResetPage(SettingPage.Animals), 1, "恢復動物頁：顯示飼料回到全部");
            Check(r.Get(d) == (int)FeedMode.All && r.Get(SettingDefs.ShowRatPrion) == (int)RatAlertMode.Warning, "恢復動物頁不動老鼠頁");
            // Display
            Check(new Display().Feed == FeedMode.All && Display.AllOff().Feed == FeedMode.Off, "Display：預設全部、全關的那份不顯示");
        }

        /// <summary>資訊框的字。</summary>
        static void FeedStrings()
        {
            foreach (var (s, what) in new[] { (EnL, "en"), (En, "en 短") })
                Eq((s.NoMeat, s.NoFeed, s.FeedZero, s.Meat), ("No meat", "No feed", "Feed up to 0%", "Meat"), $"{what} 的字");
            foreach (var (s, what) in new[] { (HansL, "zh"), (Hans, "zh 短") })
                Eq((s.NoMeat, s.NoFeed, s.FeedZero, s.Meat), ("缺肉", "缺饲料", "喂食至 0%", "肉"), $"{what} 的字");
            foreach (var (s, what) in new[] { (HantL, "zh-Hant"), (Hant, "zh-Hant 短") })
                Eq((s.NoMeat, s.NoFeed, s.FeedZero, s.Meat), ("缺肉", "缺飼料", "餵食至 0%", "肉"), $"{what} 的字");
            string locDir = Loc.LocalizationDir;
            var langs = new[] { "en", "zh", "zh-Hant", "ru", "de", "ja", "fr", "es", "pl" };
            var csvs = langs.ToDictionary(l => l, l => ReadCsv(Path.Combine(locDir, l + ".csv")));
            var finals = new (string key, string en, string zh, string hant)[]
            {
                ("cfg_show_feed", "Show feed", "显示饲料", "顯示飼料"),
                ("cfg_show_feed_tip", "On Livestock Feed Dispensers, Recirculating Aquaculture Systems and Animal Cages, show the calories the animals can eat and how many nights they last, for example {0}.\nOff = don't show\nWarning only = only the warning sign and the reason when some animals can't eat tonight\nAll = the calories too",
                    "在牲畜饲料分配器、循环水养殖系统、动物笼上显示动物吃得到的热量和还能撑几晚，例如{0}。\n不显示＝不显示\n只有警告＝今晚有动物吃不到时才显示警告和原因\n全部＝也显示热量",
                    "在牲畜飼料分配器、循環水養殖系統、動物籠上顯示動物吃得到的熱量和還撐得了幾晚，例如{0}。\n不顯示＝不顯示\n只有警告＝今晚有動物吃不到時才顯示警告和原因\n全部＝也顯示熱量"),
                ("info_reason_no_meat", "No meat", "缺肉", "缺肉"),
                ("info_reason_no_feed", "No feed", "缺饲料", "缺飼料"),
                ("info_reason_feed_zero", "Feed up to 0%", "喂食至 0%", "餵食至 0%"),
                ("info_prefix_meat", "Meat", "肉", "肉"),
            };
            foreach (var (key, e, z, h) in finals)
            {
                Eq(csvs["en"].TryGetValue(key, out var ve) ? ve : null, e, $"en {key} 的定稿");
                Eq(csvs["zh"].TryGetValue(key, out var vz) ? vz : null, z, $"zh {key} 的定稿");
                Eq(csvs["zh-Hant"].TryGetValue(key, out var vh) ? vh : null, h, $"zh-Hant {key} 的定稿");
                CheckTranslated(csvs, key, e);
            }
            // 說明的選項行和這個語言自己下拉的字一樣（9 種語言）
            foreach (var lang in langs)
            {
                var csv = csvs[lang];
                var opts = csv;
                string sep = OptionSep(lang);
                var rows = csv["cfg_show_feed_tip"].Split('\n');
                Eq(rows.Length, 4, $"{lang} 顯示飼料的說明：一句＋三個選項");
                string[] keys = { "opt_dont_show", "opt_warning_only", "opt_all" };
                for (int i = 0; i < keys.Length; i++)
                    Check(rows.Length > i + 1 && rows[i + 1].StartsWith(opts[keys[i]] + sep), $"{lang} 顯示飼料的說明第 {i + 2} 行用下拉的「{opts[keys[i]]}」");
                foreach (var word in new[] { "default", "Default", "默认", "預設", "预设" })
                    Check(!csv["cfg_show_feed_tip"].Contains(word) && !csv["cfg_show_feed"].Contains(word), $"{lang} 顯示飼料不寫「{word}」");
            }
            // 原因的字不用寫「千卡」這類單位，只有熱量那行用遊戲的單位
            Check(!csvs["en"].ContainsKey("info_unit_kcal") && !csvs["zh"].Values.Any(x => x == "千卡"), "單位不放 csv（照遊戲的 mech_food_calories）");
        }

        /// <summary>「顯示飼料」與「顯示朊病毒病」的說明：例子和資訊框一樣。</summary>
        static void FeedTips()
        {
            var oldUnit = Tips.FeedUnit;
            try
            {
                // 照 FeedReader.UnitText：遊戲的字（中文的遊戲字是「千卡」）經 FeedRules.UnitFor，中文一律 kcal
                Tips.FeedUnit = () => FeedRules.UnitFor(Loc.Code, Loc.Code == Lang.En ? "kcal" : Loc.Code == "zh" ? "千卡" : "[unit]");
                var langs = new[] { "en", "zh", "zh-Hant", "ru", "de", "ja", "fr", "es", "pl" };
                foreach (var lang in langs)
                {
                    var s = LangStrings.For(lang);
                    Loc.Use(lang);
                    string unit = Tips.FeedUnit();
                    string want = AmountAll(s, unit, 12000, new FeedOutcome { HasEaters = true, Nights = 15 }).Text;
                    Eq(Tips.FeedExample(s), want, $"{lang} 顯示飼料的例子和資訊框的熱量那行一樣");
                    string tip = Tips.ShowFeed(s);
                    Check(tip.Contains(want) && !tip.Contains('{') && !tip.StartsWith("cfg_"), $"{lang} 顯示飼料的說明：例子「{want}」、沒有殘留的佔位符");
                    Eq(SettingDefs.ShowFeed.Tip(s), tip, $"{lang} 設定的說明就是 Tips.ShowFeed");
                    Check(!string.IsNullOrWhiteSpace(SettingDefs.ShowFeed.Label()) && !SettingDefs.ShowFeed.Label().StartsWith("cfg_"), $"{lang} 顯示飼料有名稱");
                    Check(Loc.Get("cfg_rat_prion_tip").Contains("{1}") && Loc.Get("cfg_rat_prion_tip").Contains("{0}"), $"{lang} 朊病毒病的說明照樣有 {{0}}、{{1}}");
                }
                Loc.Use(Lang.En);
                Eq(Tips.ShowFeed(EnL), "On Livestock Feed Dispensers, Recirculating Aquaculture Systems and Animal Cages, show the calories the animals can eat and how many nights they last, for example 12000kcal (15d).\n"
                    + "Off = don't show\nWarning only = only the warning sign and the reason when some animals can't eat tonight\nAll = the calories too", "en 顯示飼料的說明");
                Loc.Use(Lang.ZhHans);
                Eq(Tips.ShowFeed(HansL), "在牲畜饲料分配器、循环水养殖系统、动物笼上显示动物吃得到的热量和还能撑几晚，例如12000kcal (15天)。\n不显示＝不显示\n只有警告＝今晚有动物吃不到时才显示警告和原因\n全部＝也显示热量",
                    "zh 顯示飼料的說明");
                Loc.Use(Lang.ZhHant);
                Eq(Tips.ShowFeed(HantL), "在牲畜飼料分配器、循環水養殖系統、動物籠上顯示動物吃得到的熱量和還撐得了幾晚，例如12000kcal (15天)。\n不顯示＝不顯示\n只有警告＝今晚有動物吃不到時才顯示警告和原因\n全部＝也顯示熱量",
                    "zh-Hant 顯示飼料的說明");
                Check(Tips.RatPrion(HantL).Split('\n')[0].EndsWith("例如鼠肉 1340（要打開「顯示飼料」）。"), "zh-Hant 朊病毒病的說明補「要打開顯示飼料」");
                // 拿不到遊戲的單位時用 kcal
                Loc.Use(Lang.En);
                Tips.FeedUnit = null;
                Eq(Tips.FeedExample(EnL), "12000kcal (15d)", "沒給單位：kcal");
                Tips.FeedUnit = () => throw new InvalidOperationException("測試");
                Eq(Tips.FeedExample(EnL), "12000kcal (15d)", "取單位出錯：kcal");
                Tips.FeedUnit = () => "";
                Eq(Tips.FeedExample(EnL), "12000kcal (15d)", "取到空的：kcal");
            }
            finally
            {
                Tips.FeedUnit = oldUnit;
                Loc.Use(Lang.En);
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>熱量的單位：遊戲 mech_food_calories 代數字以後去掉數字與前後空白。</summary>
        static void FeedUnitText()
        {
            string nb = ((char)0x00A0).ToString(), nnb = ((char)0x202F).ToString();
            foreach (var (text, unit) in new[] { ("12345 kcal", "kcal"), ("12345" + nb + "kcal", "kcal"), ("12345kcal", "kcal"), ("12345 cal", "cal"), ("12345 ккал", "ккал"),
                ("12345千卡", "千卡"), ("12345" + nnb + "kcal ", "kcal"), ("kcal 12345", "kcal") })
                Eq(FeedRules.UnitFrom(text, "12345"), unit, $"單位：「{text}」→「{unit}」");
            foreach (var bad in new[] { null, "", "mech_food_calories", "12345", " 12345 " })
                Check(FeedRules.UnitFrom(bad, "12345") == null, $"取不到單位：「{bad}」");
            Eq(FeedRules.FallbackUnit, "kcal", "拿不到時用 kcal");
            Eq(FeedRules.KcalText(12000, "ккал"), "12000ккал", "數字和單位之間不空");
            // 讀得到抽出來的遊戲字串表時，8 種語言都取得到單位（照評估：kcal、cal、ккал、千卡）
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", "..", "..", ".."));
            var expected = new Dictionary<string, string> { ["en"] = "kcal", ["de"] = "kcal", ["es"] = "kcal", ["pl"] = "kcal", ["ja"] = "kcal", ["fr"] = "cal", ["ru"] = "ккал", ["zh"] = "千卡" };
            foreach (var kv in expected)
            {
                string file = Path.Combine(root, "build", "game-text", kv.Key, "Mechanic.json");
                if (!File.Exists(file)) continue;
                var m = Regex.Match(File.ReadAllText(file), @"""mech_food_calories""\s*:\s*""((?:[^""\\]|\\.)*)""");
                if (!m.Success) { Check(false, $"{kv.Key} 的遊戲字串表找得到 mech_food_calories"); continue; }
                string format = Regex.Unescape(m.Groups[1].Value);
                string game = FeedRules.UnitFrom(format.Replace("{0}", "12345"), "12345");
                Eq(game, kv.Value, $"{kv.Key} 遊戲的單位");
                Eq(FeedRules.UnitFor(kv.Key, game), kv.Key == "zh" ? "kcal" : kv.Value, $"{kv.Key} 畫出來的單位（中文 kcal）");
            }
        }

        /// <summary>碰 Unity 那一半的原始碼。</summary>
        static void FeedSource()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Src(string name) => File.ReadAllText(Path.Combine(root, "mod", "src", name));
            string Code(string raw) => Regex.Replace(Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", ""), @"""(?:[^""\\\n]|\\.)*""", @"""""");
            string feed = Src("FeedReader.cs"), feedCode = Code(feed);
            Check(!Regex.IsMatch(feedCode, @"\bGetTagReadonly\b") && !Regex.IsMatch(feedCode, @"\bReadTag(Int|Float|String)\b"), "FeedReader 不用 GetTagReadonly、不直接叫 ReadTag*（經 ItemReader 的退路）");
            foreach (var m in new[] { "GetAnimalKcal", "GetMeatKcal", "GetAvailableKcal", "GetFishFeedKcal", "GetTargetPercent", "GetTargetRatio", "AquacultureHelper.GetHunger", "GetCurrentStat",
                "GetExpectedDrainTonight", "GutterflowPelletHelper.", "IndustrialFishFeedHelper.", "GetMaxHunger", "GetParentItem", "FoodItemHelper.", "AquacultureHelper.", "GetSlottedDispenser", "GetStorageGrid",
                "IsAutoBlendOn", "GetWeightGrams", "IsLiveStock", "FishReader.Read(" })
                Check(!feedCode.Contains(m), $"FeedReader 不叫 {m}（照抄算式；常駐那條路不配置）");
            string eater = Body(feedCode, "static FeedEater FishEater(");
            Check(eater.Contains("int stageToday = (int)sp.GetStage(age), stageTomorrow = (int)sp.GetStage(age + 1);")
                && eater.Contains("e.Drain = FeedRules.FishDrain(FeedRules.WeightAtAge(stageToday, age, weight, start), FeedRules.WeightAtAge(stageTomorrow, age + 1, weight, start),")
                && eater.Contains("stageTomorrow >= (int)FishStage.Elder, sp.maintenanceKcalPer100gPerNight, sp.growthKcalPerGram);")
                && eater.Contains("e.Drain = FeedRules.FryDrain(ItemReader.TagInt(stock, GroupCountTag), start, weight, sp.growthKcalPerGram);"),
                "魚的消耗：年齡＋1、明天的階段與體重、老年照明天的階段（FeedRules 的純函式）；魚苗只算成長");
            Check(eater.Contains("if (sp.LaysEggs && stageTomorrow >= (int)FishStage.Adult && weight != null && stageTomorrow < weight.Length)")
                && eater.Contains("FeedRules.EggLeft(true, true, ItemReader.TagFloat(stock, FishReader.HealthTag), sp.maxHealth, sp.eggRegrowHealthRatio,")
                && eater.Contains("FeedRules.EggTarget(weight[stageTomorrow], sp.eggLoadBodyRatio), ItemReader.TagFloat(stock, FishReader.EggTag));")
                && eater.Contains("e.EggPerNight = sp.eggGramsPerNight;") && eater.Contains("e.EggKcal = sp.eggKcalPerGram;"),
                "鱘魚的魚卵：會長魚卵、明天成年以上；健康與魚卵克數 TagFloat（FishReader 的 tag 名稱）、長滿照明天的階段");
            Check(feed.Contains("TotalTag = \"STORED_KCAL_TAG\", OtherTag = \"STORED_OTHER\", MeatTag = \"STORED_MEAT\", PelletTag = \"STORED_GUTTERFLOW_PELLET\"")
                && feed.Contains("IndustrialTag = \"STORED_INDUSTRIAL_FISH_FEED\", TargetTag = \"FEED_DISPENSER_TARGET_PERCENT_INT\", StoredPrefix = \"STORED_\"")
                && feed.Contains("DispenserTag = \"FEED_DISPENSER_TAG\"") && feed.Contains("RatHungerTag = \"ANIMAL_HUNGER_TAG\", RatMaxHungerTag = \"ANIMAL_MAX_HUNGER_TAG\""), "tag 名稱照遊戲的常數");
            Check(feedCode.Contains("TargetPercent = d.IsTag(TargetTag) ? Mathf.Clamp(ItemReader.TagInt(d, TargetTag), 0, 100) : FeedRules.DefaultTargetPercent,"), "餵食至：沒有 tag 是 85、有的話夾 0～100（GetTargetPercent）");
            Check(feedCode.Contains("Hunger = ItemReader.TagFloat(child, RatHungerTag),") && feedCode.Contains("Drain = RatReader.HungerRate(child),")
                && feedCode.Contains("Hunger = ItemReader.TagFloat(stock, FishHungerTag)"), "飢餓值 TagFloat、老鼠的飢餓速度從基因快取");
            Check(Code(Src("RatReader.cs")).Contains("internal static float HungerRate(GameItem item) => CurrentStat(item, GenesOf(item), RatGene.Hunger);"), "RatReader.HungerRate：照 CurrentStat、基因快取");
            Check(feedCode.Contains("FeedRules.IsMeatFood(item.IsTag(MeatFoodTag), item.IsTag(MeatTypeTag) ? ItemReader.TagString(item, MeatTypeTag) : null)"), "是不是肉照 IsMeatFood、字串 tag 先看 IsTag");
            // 分配器的桶：先看 IsTag 再讀（Rev13 的退路不替分配器建 tag；審查後改的）
            string readBin = Body(feedCode, "static FeedBin ReadBin(GameItem d)");
            Check(readBin.Contains("Total = Bucket(d, TotalTag),") && readBin.Contains("Other = Bucket(d, OtherTag),") && readBin.Contains("FishFeed = Bucket(d, PelletTag) + Bucket(d, IndustrialTag),")
                && readBin.Contains("int meat = Bucket(d, MeatTag);") && readBin.Contains("int v = Bucket(d, tags[i]);") && Regex.Matches(readBin, @"ItemReader\.TagInt").Count == 1,
                "ReadBin：每個桶都經 Bucket（只有餵食至另外先看 IsTag）");
            Check(feedCode.Contains("static int Bucket(GameItem d, string tag) => d.IsTag(tag) ? ItemReader.TagInt(d, tag) : 0;"), "Bucket：沒有這個 tag 是 0、不讀");
            // 分配器自己那台讀一次：群裡的分配器經 BinOf，畫的那台重複用
            Eq(Regex.Matches(feedCode, @"\bReadBin\(").Count, 3, "ReadBin 只在宣告、BinOf、DispenserLines");
            Check(feedCode.Contains("static FeedBin BinOf(GameItem d) => ReferenceEquals(d, _known) ? _knownBin : ReadBin(d);")
                && Body(feedCode, "internal static List<Line> DispenserLines(").Contains("finally { _known = null; }"), "DispenserLines：讀好的那台交給群重複用、畫完清掉");
            // 分類交給 FeedRules
            Check(Body(feedCode, "internal static FeedOutcome Tank(").Contains("var kind = FeedRules.TankStockOf(fish, group, sp != null, stock.IsTag(RoeTag), stock.IsTag(FishDeadTag), stock.IsTag(CannedTag), stock.IsTag(CalorieTag));")
                && Body(feedCode, "static FeedOutcome Rats(").Contains("var kind = FeedRules.RatStockOf(child.IsTag(DispenserTag), rat, rat && child.IsTag(RatDeadTag), cage != null, child.IsTag(CalorieTag), child.IsTag(CannedTag),"),
                "讀遊戲那一半的分類交給 FeedRules（魚缸、老鼠的格子）");
            // 一群一輪一次：先查快取、才讀格子（childItems 每次新建）、算完記下
            foreach (var sig in new[] { "internal static FeedOutcome Tank(", "static FeedOutcome Rats(" })
            {
                string body = Body(feedCode, sig);
                int cache = body.IndexOf("ctx.FeedOf(grid, full, out var o)", StringComparison.Ordinal), items = body.IndexOf("ctx.ItemsOf(grid)", StringComparison.Ordinal),
                    remember = body.IndexOf("ctx.RememberFeed(grid, o);", StringComparison.Ordinal);
                Check(cache > 0 && items > cache && remember > items && body.Contains("var g = _group;"), $"{sig}：先查這一輪的快取、才讀格子、算完記下，緩衝區重複用");
            }
            Eq(Regex.Matches(feedCode, @"\.childItems\b").Count, 0, "格子的物品清單不直接讀（照格子一輪拿一次：ctx.ItemsOf）");
            string itemsOf = Body(Code(Src("ItemReader.cs")), "internal List<GameItem> ItemsOf(GameInventory inv)");
            int iCache = itemsOf.IndexOf("ReferenceEquals(_itemsInv[i], inv)", StringComparison.Ordinal), iCall = itemsOf.IndexOf("inv.childItems", StringComparison.Ordinal);
            Check(iCache > 0 && iCall > iCache && itemsOf.Contains("_items[_itemsCount++] = list;"), "ReadContext.ItemsOf：先查這一輪的快取、沒有才拿、記下");
            Check(Body(Code(Src("MachineRules.cs")), "static ItemStatus WithFish(").Contains("foreach (var stock in ctx.ItemsOf(grid))"), "WithFish：缸的物品清單和飼料、整缸的事實共用");
            Check(feedCode.Contains("static readonly FeedGroup _group = new FeedGroup();"), "模擬的緩衝區只有一份");
            string reader = Code(Src("ItemReader.cs"));
            string feedOf = Body(reader, "internal bool FeedOf(");
            Check(feedOf.Contains("ReferenceEquals(_feedKey[i], key)") && feedOf.Contains("return outcome.Full || !full;"), "ReadContext.FeedOf：照格子找，只算了今晚的不給要 100 晚的");
            // 往上找宿主照格子快取
            string ofDispenser = Body(feedCode, "static FeedOutcome OfDispenser(");
            Check(ofDispenser.Contains("var host = ctx.ParentOf(slot);") && ofDispenser.Contains("var parent = ctx.ParentOf(inv);")
                && ofDispenser.Contains("ReferenceEquals(MachineRules.DispenserSlot(host), slot)") && ofDispenser.Contains("ReferenceEquals(CageSlot(host), slot)"),
                "分配器屬於哪一群：照格子快取往上找、插槽要是那台的分配器格");
            Check(feedCode.Contains("static GameSlotInventory CageSlot(GameItem cage) => MachineRules.PanelSlot(cage, 1) ?? AnimalCage.GetDispenserSlot(cage);"), "籠子的插槽：照 PanelSlot 讀，找不到才叫遊戲的");
            Check(Code(Src("MachineRules.cs")).Contains("internal static GameSlotInventory DispenserSlot(GameItem m) => PanelSlot(m, 3) ?? MachineRAS.GetDispenserSlot(m);"), "養殖系統的插槽照舊");
            // ⚠ 畫不出來時不讀不算
            string cageWarns = Body(feedCode, "internal static bool CageWarns(");
            int guard = cageWarns.IndexOf("!GeneralHelper.IsItemOwned(cage)) return false;", StringComparison.Ordinal), ofCage = cageWarns.IndexOf("OfCage(cage, ctx, false)", StringComparison.Ordinal);
            Check(cageWarns.Contains("if (ctx.Feed == FeedMode.Off || !ctx.Icons || !RatReader.IsCage(cage)) return false;")
                && cageWarns.Contains("if (cfg == null || !cfg.AnimalWarns ||") && guard > 0 && ofCage > guard,
                "籠子的 ⚠：顯示飼料不顯示、不畫圖示、動物那一邊畫不出 ⚠、不是自己的時不讀；只算今晚");
            // 放在箱子裡的籠子：全店快照沒有圖示的設定，照樣算、存原始的事實；只在找得到箱子時才算，同一個籠子只算一個 ⚠
            int boxedAt = feedCode.IndexOf("internal static bool BoxedCageWarns(GameItem cage, ReadContext ctx) =>", StringComparison.Ordinal);
            string boxed = boxedAt > 0 ? feedCode.Substring(boxedAt, feedCode.IndexOf(';', boxedAt) - boxedAt) : "";
            Check(boxed.Contains("ctx.Feed != FeedMode.Off") && boxed.Contains("GeneralHelper.IsItemOwned(cage)") && boxed.Contains("FeedRules.CageWarning(OfCage(cage, ctx, false), ctx.Feed, ctx.RatPrion)")
                && !boxed.Contains("IconSet"), "箱子裡的籠子的飼料 ⚠：和 CageWarns 同一個判斷、不看圖示的設定（快照沒有）");
            string boxLoop = Body(Code(Src("StoreScan.cs")), "void BuildBoxParts(bool perf, long t, ref long statusTicks, ref long boxTicks)");
            int skipAt = boxLoop.IndexOf("if (st.IsEmpty && kind != OtherKind.Cage) continue;", StringComparison.Ordinal);
            int parentAt = skipAt < 0 ? -1 : boxLoop.IndexOf("var box = ctx.ParentOf(item.parentInventory);", skipAt, StringComparison.Ordinal);
            int cageAt = boxLoop.IndexOf("if (kind == OtherKind.Cage)", StringComparison.Ordinal);
            int warnAt = boxLoop.IndexOf("if (st.Icon != StatusIcon.Warning && FeedReader.BoxedCageWarns(item, ctx)) st = new ItemStatus(StatusIcon.Warning, st.Done);", StringComparison.Ordinal);
            int listAt = boxLoop.IndexOf("(cages ??= new List<(GameItem, GameItem, ItemStatus)>()).Add((item, box, st));", StringComparison.Ordinal);
            int addAt = boxLoop.IndexOf("if (MachineLogic.IsAnimal(kind)) sum.AddAnimal(st);", StringComparison.Ordinal);
            int cagesAt = boxLoop.IndexOf("foreach (var (cage, box, own) in cages)", StringComparison.Ordinal);
            Check(skipAt > 0 && parentAt > skipAt && cageAt > parentAt && warnAt > cageAt && listAt > warnAt && addAt > listAt && cagesAt > addAt,
                "全店快照：籠子先找箱子、有箱子才算飼料 ⚠；裡面的東西整份清單走完才算齊，籠子最後才往外算");
            Check(boxLoop.Contains("_boxes.TryGetValue(cage, out var inner);") && boxLoop.Contains("if (sum.AddCage(own, inner)) _boxes[box] = sum;"), "全店快照：籠子這一份（AddCage）算到裝它的箱子");
            Check(SettingDefs.AffectsSnapshot(SettingDefs.ShowFeed) && SettingDefs.AffectsSnapshot(SettingDefs.ShowRatPrion), "改「顯示飼料」「顯示朊病毒病」時快照重建（籠子的飼料 ⚠ 照它們）");
            string rasWarns = Body(feedCode, "internal static bool RasWarns(");
            Check(rasWarns.Contains("if (ctx.Feed == FeedMode.Off || ctx.IconSet != null && !ctx.IconSet.AnimalWarns) return false;") && rasWarns.Contains("Tank(ras, ctx, false)"),
                "養殖系統的 ⚠：顯示飼料不顯示、動物那一邊畫不出 ⚠ 時不讀；只算今晚（全店快照沒有圖示的設定，照樣算）");
            Check(Body(feedCode, "internal static void RasLines(").Contains("var o = Tank(ras, ctx, mode == FeedMode.All);")
                && Body(feedCode, "internal static List<Line> CageLines(").Contains("var o = OfCage(cage, ctx, d.Feed == FeedMode.All);")
                && Body(feedCode, "internal static List<Line> DispenserLines(").Contains("try { o = OfDispenser(item, ctx, d.Feed == FeedMode.All); }"),
                "只有警告時只算今晚，全部時照 100 晚算");
            Check(Body(feedCode, "internal static List<Line> CageLines(").Contains("return Append(body, reason, meat, amount, null);")
                && Body(feedCode, "internal static List<Line> DispenserLines(").Contains("return Append(null, reason, meat, amount, amount2);")
                && Body(feedCode, "internal static List<Line> DispenserLines(").Contains("if (d.Feed == FeedMode.All) (amount, amount2) = FeedRules.BinLines(ctx.S, UnitText(), bin, o, d.FeedLine);"),
                "行序：原因 → 鼠肉 → 熱量的行（分配器在混養缸兩行，鼠肉在上）；寫法照「飼料那行顯示」");
            string rasLines = Body(feedCode, "internal static void RasLines(");
            Check(rasLines.Contains("var (first, second) = FeedRules.HostLines(ctx.S, UnitText(), o, ctx.D.FeedLine);") && rasLines.Contains("info.FeedLine = first;") && rasLines.Contains("info.FeedLine2 = second;"),
                "養殖系統：熱量的行照 HostLines（混養缸兩行，寫法照「飼料那行顯示」）");
            Check(Body(feedCode, "internal static List<Line> CageLines(").Contains("FeedRules.AmountLine(ctx.S, UnitText(), o.Kcal, o, d.FeedLine)"), "籠子（老鼠）：一行、不加前綴（寫法照「飼料那行顯示」）");
            // ItemReader：籠子、分配器、箱子上的圖示
            string readBody = Body(reader, "static List<Line> ReadBody(");
            int durAt = readBody.IndexOf("if (ctx.D.Durability) body = OneLine(RatRules.CageReason(ctx.S, cage.Value, ctx.D));", StringComparison.Ordinal),
                cageFeedAt = readBody.IndexOf("if (ctx.D.Feed != FeedMode.Off) body = FeedReader.CageLines(body, item, ctx);", StringComparison.Ordinal);
            Check(durAt > 0 && cageFeedAt > durAt, "籠子：飼料的行接在「耐久低」後面、跟著「顯示飼料」");
            int fishAt = readBody.IndexOf("FishReader.SpeciesOf(item) is FishSpecies species", StringComparison.Ordinal),
                dispAt = readBody.IndexOf("else if (item.IsTag(FeedReader.DispenserTag))", StringComparison.Ordinal), ratAt = readBody.IndexOf("RatReader.IsRat(item)", StringComparison.Ordinal);
            Check(dispAt > fishAt && ratAt > dispAt && readBody.Contains("if (ctx.D.Feed != FeedMode.Off) body = FeedReader.DispenserLines(item, ctx);"), "分配器的分支：顯示飼料不是不顯示才讀");
            string withBox = Body(reader, "static ItemStatus WithBox(");
            int boxAt = withBox.IndexOf("var box = BoxStatus(item, ctx);", StringComparison.Ordinal),
                feedWarnAt = withBox.IndexOf("if (FeedReader.CageWarns(item, ctx)) own = IconSettings.Merge(own, new ItemStatus(StatusIcon.Warning, false));", StringComparison.Ordinal),
                ownAt = withBox.IndexOf("if (own.IsEmpty) return box;", StringComparison.Ordinal), mergeAt = withBox.IndexOf("return IconSettings.Merge(box, cfg.AnimalStatus(own));", StringComparison.Ordinal);
            Check(boxAt > 0 && feedWarnAt > boxAt && ownAt > feedWarnAt && mergeAt > ownAt,
                "籠子的飼料 ⚠ 和籠子自己的圖示一起算動物那一邊、換算好再和箱子上的圖示合併；完整資訊、常駐兩條路都經過 WithBox");
            // MachineRules：行在提早回去之前、⚠ 在合併魚之後
            string rules = Code(Src("MachineRules.cs"));
            string read = Body(rules, "internal static MachineInfo Read(");
            int linesAt = read.IndexOf("if (kind == MachineKind.Ras && ctx.D.Feed != FeedMode.Off) FeedReader.RasLines(m, info, ctx);", StringComparison.Ordinal),
                earlyAt = read.IndexOf("if (kind == MachineKind.Other && !net && !noPower && !icons) return info;", StringComparison.Ordinal),
                fishMerge = read.IndexOf("info.AnimalStatus = WithFish(m, info, ctx);", StringComparison.Ordinal),
                feedMerge = read.IndexOf("if (icons && kind == MachineKind.Ras && facts.RunsTonight && FeedReader.RasWarns(m, ctx)) info.AnimalStatus = FishRules.MergeIntoRas(info.AnimalStatus, 1, 0);", StringComparison.Ordinal);
            Check(linesAt > 0 && earlyAt > linesAt, "養殖系統的飼料的行：在提早回去之前（不管今晚會不會跑都寫）");
            Check(fishMerge > 0 && feedMerge > fishMerge, "養殖系統的飼料 ⚠：要畫圖示、今晚會跑時，照魚的合併、算動物的部分（全店快照也走這裡）");
            Check(!read.Contains("info.Status = WithFish") && !read.Contains("info.Status = FishRules.MergeIntoRas"), "養殖系統：魚、飼料的 ⚠ ✓ 不再併進機器自己的部分");
            // 三個建 ReadContext 的地方都給「顯示飼料」
            string runner = Code(Src("Runner.cs")), scan = Code(Src("StoreScan.cs"));
            Eq(Regex.Matches(runner, @"Feed = Settings\.Feed").Count, 2, "Runner 兩個 ReadContext（完整資訊、常駐）都給顯示飼料");
            Eq(Regex.Matches(scan, @"Feed = Settings\.Feed").Count, 1, "全店快照的 ReadContext 也給");
            Eq(Regex.Matches(runner + scan, @"new ReadContext").Count, 3, "建 ReadContext 的地方只有這三個");
            string settings = Src("Settings.cs");
            Check(settings.Contains("Feed = (FeedMode)Get(SettingDefs.ShowFeed),") && settings.Contains("internal static FeedMode Feed => (FeedMode)Get(SettingDefs.ShowFeed);"), "Settings：ReadDisplay 與 ReadContext 用的都讀 ShowFeed");
            Check(Src("ItemQuickInfoMod.cs").Contains("Tips.FeedUnit = FeedReader.UnitText;"), "Init：說明的熱量單位由 FeedReader 給");
            // 單位照語言快取、取不到不存
            string unit = Body(feedCode, "internal static string UnitText()");
            Check(unit.Contains("if (_unit != null && string.Equals(code, _unitCode, StringComparison.Ordinal)) return _unit;") && unit.Contains("if (unit == null) return FeedRules.FallbackUnit;")
                && unit.Contains("LocHelper.GetLocalizedMechanic(UnitKey, UnitSentinel)"), "單位：照語言快取、取不到時這一次用 kcal、不存");
            int forces = unit.IndexOf("if (!FeedRules.ForcesKcal(code))", StringComparison.Ordinal), mech = unit.IndexOf("LocHelper.GetLocalizedMechanic", StringComparison.Ordinal),
                unitFor = unit.IndexOf("string unit = FeedRules.UnitFor(code, game);", StringComparison.Ordinal);
            Check(forces > 0 && mech > forces && unitFor > mech, "單位：中文不取遊戲的字、照 UnitFor 一律 kcal");
            Check(feed.Contains("UnitKey = \"mech_food_calories\"") && feed.Contains("UnitSentinel = 12345") && feed.Contains("UnitSentinelText = \"12345\""), "單位的字照遊戲的 mech_food_calories");
            // FeedRules 不碰 Unity（離線測試編得過就是），也沒有 GetTagReadonly
            Check(!Regex.IsMatch(Code(Src("FeedRules.cs")), @"\bUnityEngine\b|\bGameItem\b|\bGetTagReadonly\b"), "FeedRules 不碰 Unity 與遊戲的物品");
        }
    }
}
