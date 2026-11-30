using System;
using System.Linq;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 1.6.0 第 ④ 段審查後補的離線測試：老鼠換台與停在第一台、分配器補不滿接著吃散放的、魚已經在餵食至以上、魚補不滿接著吃缸裡的、
    /// 混養缸兩群各自的晚數、讀遊戲那一半的分類（FeedRules.TankStockOf、RatStockOf、IsMeatFood、RatMaxHunger）與消耗的算式
    /// （WeightAtAge、FryDrain、FishDrain、EggTarget、EggLeft）、鱘魚長魚卵的耗食（長滿那晚以後不再多扣、最少 5 套在總數上）。
    /// 預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void FeedReview()
        {
            // a. 第一台只有魚飼料（老鼠吃得到的 ≤ 0）：換第二台
            var a = Group(false, true, new[] { RatEater(425f) }, new[] { Bin(feed: 5000), Bin(other: 1000) });
            Eq(Sim(a, 1).tonight, FeedReason.None, "a：第一台只有魚飼料，換第二台吃得到");
            Check(a.WorkBins[0].Total == 5000 && a.WorkBins[1].Total == 935, "a：第一台沒動、第二台抽 65");
            // b. 第一台餵食至 0% 而且有飼料：在第一台就停（不看第二台），原因餵食至 0%
            var b = Group(false, true, new[] { RatEater(425f) }, new[] { Bin(other: 1000, pct: 0), Bin(other: 1000) });
            Eq(Sim(b), (0, FeedReason.FeedZero), "b：第一台 0% 擋住、不換第二台：今晚吃不到、原因餵食至 0%");
            Check(b.WorkBins[1].Total == 1000, "b：第二台一點都沒抽");
            // c. 分配器抽完還不到 75%：同一晚接著吃籠子裡散放的食物
            var c = Group(false, true, new[] { RatEater(365f) }, new[] { Bin(other: 30) }, new[] { Food(100) });
            Eq(Sim(c, 1).tonight, FeedReason.None, "c：今晚吃得到");
            Check(c.WorkBins[0].Total == 0 && c.WorkEaten[0] && Math.Abs(c.WorkHunger[0] - 430f) < 0.001f, "c：分配器抽 30（330）不到 75%，接著吃散放的 100（430）");
            // d. 魚已經在餵食至以上、但低於 75%（餵食至 60%＝420，扣完 450）：不吃分配器、不算吃不到
            var d = Group(true, false, new[] { FishEater(FeedDiet.Omnivore, 500f, 50f, 700f) }, new[] { Bin(other: 1000, pct: 60) });
            Eq(Sim(d, 1), (1, FeedReason.None), "d：魚已經在餵食至以上：不算吃不到");
            Eq(d.WorkBins[0].Total, 1000, "d：分配器沒抽");
            Eq(Sim(Group(true, false, new[] { FishEater(FeedDiet.Omnivore, 500f, 50f, 700f) })).tonight, FeedReason.NoFeed, "d：同樣的魚沒有分配器：吃不到（對照）");
            // e. 魚的分配器只補了一部分：接著吃缸裡的袋子（抽到 85%）或其他食物（整個）
            var e1 = Group(true, false, new[] { FishEater(FeedDiet.Omnivore, 450f, 50f, 700f) }, new[] { Bin(other: 50) }, new[] { Food(1000, bag: true) });
            Sim(e1, 1);
            Check(e1.WorkBins[0].Total == 0 && e1.WorkFoods[0].Kcal == 855 && Math.Abs(e1.WorkHunger[0] - 595f) < 0.001f, "e：分配器抽 50（450），接著從袋子抽 145 到 595");
            var e2 = Group(true, false, new[] { FishEater(FeedDiet.Omnivore, 450f, 50f, 700f) }, new[] { Bin(other: 50) }, new[] { Food(100) });
            Sim(e2, 1);
            Check(e2.WorkBins[0].Total == 0 && e2.WorkEaten[0] && Math.Abs(e2.WorkHunger[0] - 550f) < 0.001f, "e：分配器抽 50（450），接著整個吃掉 100 的食物（550）");
            // f. 混養缸（取代受肉限制）：兩群各自記第一次吃不到。同一晚兩群都吃不到 → 兩個都是 1；只有肉食先吃不到 → 雜食照算到它自己吃不到
            var f = Group(true, false, new[] { FishEater(FeedDiet.Omnivore, 600f, 40f, 700f), FishEater(FeedDiet.Carnivore, 680f, 41f, 800f) });
            Eq(Sim2(f), (1, FeedReason.None, 1, 1), "f：第二晚雜食（520）與肉食（598）都吃不到：兩群都是 1 晚");
            var fOnly = Group(true, false, new[] { FishEater(FeedDiet.Omnivore, 700f, 40f, 700f), FishEater(FeedDiet.Carnivore, 680f, 41f, 800f) });
            Eq(Sim2(fOnly), (1, FeedReason.None, 1, 4), "f：第二晚只有肉食吃不到（雜食 620），雜食 660、620、580、540 撐 4 晚、第五晚 500 吃不到");

            FeedStockKinds();
            FeedDrainMath();
            FeedEggs();
        }

        /// <summary>h：讀遊戲那一半的分類（真值表）。</summary>
        static void FeedStockKinds()
        {
            // 魚缸：(fish, group, 種類認得, 魚卵, 死, 罐頭, 有熱量)
            var tank = new (bool fish, bool group, bool known, bool roe, bool dead, bool canned, bool cal, TankStock want, string what)[]
            {
                (true, false, true, false, false, false, false, TankStock.Eater, "活的成魚"),
                (true, false, true, false, true, false, false, TankStock.Other, "死魚不算"),
                (true, false, true, false, true, false, true, TankStock.Other, "死魚有熱量也不是食物"),
                (false, true, true, false, false, false, false, TankStock.Eater, "魚苗（群）"),
                (false, true, true, false, true, false, false, TankStock.Eater, "群一律算活的（IsLiveStock）"),
                (false, true, true, true, false, false, true, TankStock.Other, "魚卵不吃、也不是食物"),
                (true, false, false, false, false, false, false, TankStock.Other, "認不得的種類不餵"),
                (true, false, true, false, false, false, true, TankStock.Eater, "魚有熱量也是魚、不是食物"),
                (false, false, false, false, false, false, true, TankStock.Food, "有熱量的東西是食物（含魚飼料袋）"),
                (false, false, false, false, false, true, true, TankStock.Other, "罐頭不算"),
                (false, false, false, false, false, false, false, TankStock.Other, "沒有熱量的東西不算"),
            };
            foreach (var t in tank)
                Eq(FeedRules.TankStockOf(t.fish, t.group, t.known, t.roe, t.dead, t.canned, t.cal), t.want, $"魚缸：{t.what}");
            // 老鼠的格子：(分配器, 老鼠, 死, 籠子的格子, 有熱量, 罐頭, 魚飼料)
            var rats = new (bool disp, bool rat, bool dead, bool cage, bool cal, bool canned, bool feed, RatStock want, string what)[]
            {
                (true, false, false, false, false, false, false, RatStock.Bin, "分配器（任何格子）"),
                (true, false, false, true, false, false, false, RatStock.Bin, "籠子裡散放的分配器"),
                (false, true, false, true, false, false, false, RatStock.Eater, "活的老鼠"),
                (false, true, true, true, false, false, false, RatStock.Other, "屍體跳過"),
                (false, false, false, true, true, false, false, RatStock.Food, "籠子格子裡的食物"),
                (false, false, false, false, true, false, false, RatStock.Other, "其他格子的食物不算（主線定的）"),
                (false, false, false, true, true, true, false, RatStock.Other, "罐頭不吃"),
                (false, false, false, true, true, false, true, RatStock.Other, "老鼠不吃魚飼料"),
                (false, false, false, true, false, false, false, RatStock.Other, "沒有熱量的東西不算"),
            };
            foreach (var t in rats)
                Eq(FeedRules.RatStockOf(t.disp, t.rat, t.dead, t.cage, t.cal, t.canned, t.feed), t.want, $"老鼠的格子：{t.what}");
            Check(FeedRules.IsMeatFood(true, null) && FeedRules.IsMeatFood(false, "ANIMAL_RAT") && !FeedRules.IsMeatFood(false, "") && !FeedRules.IsMeatFood(false, null),
                "是肉：MEAT_FOOD_TAG 或 MEAT_TYPE_TAG 不是空的");
            Eq((FeedRules.RatMaxHunger(500f), FeedRules.RatMaxHunger(0f), FeedRules.RatMaxHunger(-1f)), (500f, 1000f, 1000f), "老鼠的上限：沒有時 1000（GetMaxHunger）");
        }

        /// <summary>h：消耗的算式（照抄遊戲 GetWeightAtAge、GetFryGainPerNight、GetNightlyDrain、GetEggTargetGrams；數字用遊戲鱘魚的表手算）。</summary>
        static void FeedDrainMath()
        {
            int[] start = { 0, 0, 0, 10, 18, 34 }, weight = { 0, 0, 500, 1500, 3500, 5000 }; // 鱘魚（FishSpecies.Sturgeon）
            Eq(FeedRules.WeightAtAge(3, 14, weight, start), 2500, "亞成年第 14 天：1500→3500 的一半");
            Eq(FeedRules.WeightAtAge(4, 18, weight, start), 3500, "成年第一天：3500");
            Eq(FeedRules.WeightAtAge(4, 26, weight, start), 4250, "成年第 26 天：3500→5000 的一半");
            Eq(FeedRules.WeightAtAge(5, 40, weight, start), 5000, "最後一個階段：那個階段的體重");
            Eq(FeedRules.WeightAtAge(4, 20, weight, start), 3688, "3687.5 → 3688（中間值取偶數）");
            Eq(FeedRules.WeightAtAge(1, 1, new[] { 0, 100, 101 }, new[] { 0, 0, 2 }), 100, "100.5 → 100（中間值取偶數）");
            Eq(FeedRules.WeightAtAge(1, 1, new[] { 0, 101, 102 }, new[] { 0, 0, 2 }), 102, "101.5 → 102");
            Eq(FeedRules.WeightAtAge(1, 9, new[] { 0, 100, 200 }, new[] { 0, 5, 5 }), 100, "階段的天數是 0：那個階段的體重");
            Eq(FeedRules.WeightAtAge(2, 0, new[] { 0, 100, 200 }, new[] { 0, 0, 10 }), 200, "超過表的階段（最後一格）");
            Eq(FeedRules.WeightAtAge(7, 0, weight, start), 0, "階段超出表：0");
            Eq(FeedRules.WeightAtAge(-1, 0, weight, start), 0, "階段是負的：0");
            Check(Math.Abs(FeedRules.FryDrain(6, new[] { 0, 3, 10 }, new[] { 0, 10, 100 }, 1.2f) - 6 * 100f / 7f * 1.2f) < 0.001f, "魚苗：6 尾 × 100g ÷ 7 天 × 1.2");
            Check(Math.Abs(FeedRules.FryDrain(0, new[] { 0, 3, 10 }, new[] { 0, 10, 100 }, 1.2f) - 100f / 7f * 1.2f) < 0.001f, "魚苗：數量 0 當 1（Mathf.Max(1, …)）");
            Eq(FeedRules.FryDrain(6, new[] { 0, 3 }, new[] { 0, 10 }, 1.2f), 0f, "魚苗：表太短是 0");
            Check(Math.Abs(FeedRules.FishDrain(200, 220, false, 5f, 1.2f) - 35f) < 0.001f, "成魚：維持 220/100 × 5＝11 ＋ 成長 20 × 1.2＝24");
            Check(Math.Abs(FeedRules.FishDrain(200, 220, true, 5f, 1.2f) - 29.5f) < 0.001f, "老年：維持減半 5.5 ＋ 24");
            Check(Math.Abs(FeedRules.FishDrain(300, 290, false, 2f, 1.2f) - 5.8f) < 0.001f, "體重變少：成長當 0、只算維持");
            Check(Math.Abs(FeedRules.FishDrain(3688, 3781, false, 2f, 1.2f) - (37.81f * 2f + 93f * 1.2f)) < 0.01f, "成年鱘魚第 20 天：約 187");
            Eq((FeedRules.EggTarget(3500, 0.15f), FeedRules.EggTarget(1500, 0.15f), FeedRules.EggTarget(3333, 0.15f)), (525, 225, 500), "魚卵長滿：體重 × 0.15 四捨五入");
            Eq(FeedRules.EggLeft(true, true, 150f, 150f, 0.9f, 525, 485f), 40f, "還要長 40g");
            Eq(FeedRules.EggLeft(true, true, 135f, 150f, 0.9f, 525, 485f), 40f, "健康剛好 90%：照長（≥）");
            Eq(FeedRules.EggLeft(true, true, 134f, 150f, 0.9f, 525, 485f), 0f, "健康不到 90%：不長（CanGrowEggs）");
            Eq(FeedRules.EggLeft(true, false, 150f, 150f, 0.9f, 525, 0f), 0f, "還不是成年：不長");
            Eq(FeedRules.EggLeft(false, true, 150f, 150f, 0.9f, 525, 0f), 0f, "不長魚卵的種類：0");
            Eq(FeedRules.EggLeft(true, true, 150f, 150f, 0.9f, 525, 600f), 0f, "已經長滿（超過）：0");
        }

        /// <summary>1：鱘魚長魚卵的耗食（每晚多扣 min(剩下, 每晚最多) × 每克千卡，長滿那晚以後停）。</summary>
        static FeedEater Sturgeon(float hunger, float drain, float eggLeft) =>
            new FeedEater { Hunger = hunger, MaxHunger = 800f, Drain = drain, Diet = FeedDiet.Carnivore, EggLeft = eggLeft, EggPerNight = 40f, EggKcal = 2.5f };

        static void FeedEggs()
        {
            var g = Group(true, false, new[] { Sturgeon(800f, 50f, 70f) });
            Sim(g, 1);
            Check(Math.Abs(g.WorkHunger[0] - 650f) < 0.001f && Math.Abs(g.WorkEgg[0] - 30f) < 0.001f, "第一晚：50＋40g × 2.5＝150，剩 30g");
            Eq(Sim(g).nights, 1, "第二晚：50＋30g × 2.5＝125 → 525 吃不到（不算魚卵時要第五晚）");
            Eq(Sim(Group(true, false, new[] { Sturgeon(800f, 50f, 0f) })).nights, 4, "不長魚卵（對照）：750、700、650、600、第五晚 550 吃不到");
            Eq(Sim(Group(true, false, new[] { Sturgeon(800f, 50f, 40f) })).nights, 2, "剛好 40g：第一晚長滿（650），之後只扣 50（600、550）");
            var tiny = Group(true, false, new[] { new FeedEater { Hunger = 530f, MaxHunger = 700f, Drain = 0f, Diet = FeedDiet.Omnivore, EggLeft = 1f, EggPerNight = 40f, EggKcal = 2.5f } });
            Sim(tiny, 1);
            Check(Math.Abs(tiny.WorkHunger[0] - 525f) < 0.001f, "最少 5 套在含魚卵的總數上（0＋2.5 → 5）");
            var reset = Group(true, false, new[] { Sturgeon(800f, 50f, 70f) });
            Sim(reset, 1);
            Sim(reset, 1);
            Check(Math.Abs(reset.WorkEgg[0] - 30f) < 0.001f, "每次模擬從讀到的魚卵克數重來");
            var o = FeedRules.Summarize(Group(true, false, new[] { Sturgeon(800f, 50f, 70f) }, new[] { Bin(meat: 1000) }), true);
            Check(o.Nights > 1 && o.Tonight == FeedReason.None, "有肉時照樣吃得到（魚卵只多扣、不擋吃）");
        }
    }
}
