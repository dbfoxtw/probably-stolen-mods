using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 1.8.0 第 ② 段實機測試後：設定搬頁、「已有」只標客人賣的卡帶與卡帶的行序、
    /// 資訊框的行序對齊（熱度在最上面、原因在熱度上面、電池與機器的收支在電上面、魚與老鼠的狀態在第一行上面、鼠肉在飼料上面、
    /// 液體的濾材、比例、液量、心智重編程器的剩幾天在充能上面）、新設定「飼料那行顯示」。預期值自己寫，不從被測的程式算。
    /// 原則：資訊框貼物品左下角往上長，每次都有、用來認的那行放最下面，有條件才出現的行疊在上面。
    /// </summary>
    static partial class Program
    {
        static void Part180Align()
        {
            AlignHeat();
            AlignPower();
            AlignLiquids();
            AlignAnimals();
            AlignFeedOrder();
            AlignMind();
            AlignCassette();
            FeedLineModes();
            AlignSettings();
            AlignTips();
            AlignSource();
        }

        // ── 舊的測試用的：「飼料那行顯示」是預設（熱量和天數）時的行（升級後畫面不變） ──

        /// <summary>FeedRules.AmountLine 照預設的寫法（熱量和天數）：一定有行。</summary>
        static Line AmountAll(Strings s, string unit, long kcal, FeedOutcome o) => FeedRules.AmountLine(s, unit, kcal, o, FeedLineMode.CaloriesAndDays).Value;

        /// <summary>FeedRules.HostLines 照預設的寫法：第一行一定有。</summary>
        static (Line first, Line? second) HostAll(Strings s, string unit, FeedOutcome o)
        {
            var (a, b) = FeedRules.HostLines(s, unit, o, FeedLineMode.CaloriesAndDays);
            return (a.Value, b);
        }

        /// <summary>FeedRules.BinLines 照預設的寫法：第一行一定有。</summary>
        static (Line first, Line? second) BinAll(Strings s, string unit, FeedBin b, FeedOutcome o)
        {
            var (x, y) = FeedRules.BinLines(s, unit, b, o, FeedLineMode.CaloriesAndDays);
            return (x.Value, y);
        }

        /// <summary>一行的字與顏色（白字不寫顏色）：「字（顏色）」用 / 接。</summary>
        static string Colored(List<Line> lines) => lines == null ? "null"
            : string.Join(" / ", lines.Select(l => (l.Color == LineColor.White ? l.Text : $"{l.Text}（{l.Color}）").Replace(Rules.Zwsp.ToString(), "")));

        /// <summary>
        /// 熱度在最上面、原因在熱度上面：Rules.WithExtras 把熱度插在開頭連著的名稱行與原因行（Line.IsReason）下面，
        /// 其他的（耐久、純度、使用次數）照舊接在最後。
        /// </summary>
        static void AlignHeat()
        {
            // 單獨的東西：熱度是第一行
            Eq(Join(Rules.ExtraLines(HantL, AllExtras(), All)).Split(" / ")[0], "熱度 45%", "ExtraLines：熱度排第一");
            Eq(Join(Rules.WithExtras(Rules.BatteryLines(96, All, 4), HantL, Heat(25), All)), "熱度 25% / +4kJ / 96kJ", "電池：熱度在最上面，接著 +4kJ、電量");
            Eq(Join(Rules.WithExtras(null, HantL, Heat(25), All)), "熱度 25%", "只有熱度：一行");
            var both = new ItemExtras { Stolen = true, Heat = 30, HasDurability = true, Durability = 320, DurabilityMax = 400 };
            Eq(Join(Rules.WithExtras(new List<Line> { new Line("Perf +16%") }, EnL, both, All)), "Heat 30% / Perf +16% / Dur 320", "熱度在上、耐久照舊接在最後");
            Eq(Join(Rules.WithExtras(new List<Line> { new Line("Perf +16%") }, EnL, both, new Display { StolenHeat = false })), "Perf +16% / Dur 320", "熱度關掉：不插");
            // 客人賣的隨機模組都是贓物：加成那行和自己的模組一樣在最下面
            var module = Rules.WithExtras(ModuleRules.Lines(EnL, All, 16, 0, 0), EnL, Heat(40), All);
            Eq(module.Last().Kind, LineKind.ModuleBonus, "贓物的模組：加成那行照樣是最後一行");
            Eq(module.First().Text, "Heat 40%", "贓物的模組：熱度在最上面");
            // 名稱位置是「資訊框」：名稱照舊是第一行，其次才是原因、熱度
            Eq(Join(Rules.WithExtras(Rules.WithName("Box A", true, new List<Line> { new Line("250ml") }), EnL, Heat(40), All)), "Box A / Heat 40% / 250ml",
                "取了名的：名稱、熱度、本來的行");
            var named = Rules.WithExtras(Rules.MachineLines(EnL, new MachineInfo { Name = "Furnace A", Reason = Reason.NoInput, OutputCount = 3, Power = PowerKind.Battery, Energy = 20 }, All),
                EnL, Heat(40), All);
            Eq(Join(named), "Furnace A / No input / Heat 40% / Output 3 / 20kJ", "機器：名稱、原因、熱度、其他");
            var info = new List<Line>();
            Eq(Rules.SplitName(named, NamePlace.Top, info)?.Text, "Furnace A", "名稱在上方：名稱拆出去");
            Eq(Join(info), "No input / Heat 40% / Output 3 / 20kJ", "名稱在上方：資訊框的第一行是原因、接著熱度");
            // 原因有好幾行：熱度接在全部原因行下面
            var mineral = new MachineInfo
            {
                Reason = Reason.NoSeed, Mineral = new MineralCheck(true, false, 10, 50, 200, MineralLevel.Low), Water = Water(250000, 7000), Power = PowerKind.Battery, Energy = 20,
            };
            Eq(Join(Rules.WithExtras(Rules.MachineLines(HantL, mineral, NoLiquidName), HantL, Heat(10), NoLiquidName)), "缺種子 / 礦物質太少 / 熱度 10% / 70.0% / 250ml / 20kJ",
                "水耕機：原因、礦物質（算原因行，Claude 定的）、熱度、比例、液量、電");
            var ras = new MachineInfo { Filters = new FilterInfo(), Water = Water(4000000, 9500), Power = PowerKind.Battery, Energy = 50, FeedReason = FeedRules.ReasonLine(HantL, FeedReason.NoFeed) };
            Eq(Join(Rules.WithExtras(Rules.MachineLines(HantL, ras, NoLiquidName), HantL, Heat(10), NoLiquidName)), "缺飼料 / 沒濾材 / 熱度 10% / 95.0% / 4000ml / 50kJ",
                "循環水養殖系統：飼料的原因、濾材 ⚠（沒濾材）都是原因行，熱度在它們下面");
            // 水罐 ⚠ 的濾材也是原因行：偷來的水罐由上往下是沒濾材、熱度、比例、液量；不是 ⚠ 的濾材照舊在熱度下面
            var jugNone = Rules.WaterLines(HantL, Water(4000000, 9500), NoLiquidName, new FilterInfo());
            Eq(Join(Rules.WithExtras(jugNone, HantL, Heat(10), All)), "沒濾材 / 熱度 10% / 95.0% / 4000ml", "水罐沒濾材（⚠）：原因行，熱度在它下面");
            var used = new FilterInfo();
            used.Add(0, 320);
            Eq(Join(Rules.WithExtras(Rules.WaterLines(HantL, Water(4000000, 9500), NoLiquidName, used), HantL, Heat(10), NoLiquidName)), "濾材 0 / 熱度 10% / 95.0% / 4000ml",
                "水罐濾材 0（⚠）：原因行，熱度在它下面");
            var ok = new FilterInfo();
            ok.Add(300, 320);
            Eq(Join(Rules.WithExtras(Rules.WaterLines(HantL, Water(4000000, 9500), NoLiquidName, ok), HantL, Heat(10), NoLiquidName)), "熱度 10% / 濾材 300 / 95.0% / 4000ml",
                "水罐濾材夠（不是 ⚠）：不是原因行，熱度在最上面");
            // 反應爐的今晚爆炸像機器的原因：熱度接在它下面
            var reactor = Rules.ReactorLines(HantL, new ReactorInfo { Explodes = true, Integrity = 20, MaxIntegrity = 100, Energy = 10, MaxEnergy = 250 });
            Eq(Join(Rules.WithExtras(reactor, HantL, Heat(10), All)), "今晚爆炸 / 熱度 10% / 完整度 20/100 / 10/250kJ", "反應爐：今晚爆炸、熱度、完整度、存的電（Claude 定的）");
            // 動物籠：〔耐久低, 原因, 熱度, 鼠肉, 飼料, 耐久〕
            var cage = new List<Line> { RatRules.CageReason(HantL, new CageFacts { Owned = true, Health = 10, MaxHealth = 100 }, All).Value };
            cage.Add(FeedRules.ReasonLine(HantL, FeedReason.NoFeed).Value);
            cage.Add(FeedRules.RatMeatLine(HantL, 1340, true, FeedMode.All, RatAlertMode.Text).Value);
            cage.Add(AmountAll(HantL, "kcal", 0, new FeedOutcome { HasEaters = true, Nights = 0 }));
            var cx = new ItemExtras { Stolen = true, Heat = 5 };
            RatRules.CageDurability(cx, new CageFacts { Owned = true, Health = 10, MaxHealth = 100 });
            Eq(Join(Rules.WithExtras(cage, HantL, cx, All)), "耐久低 / 缺飼料 / 熱度 5% / 鼠肉 1340 / 0kcal (0天) / 耐久 10",
                "動物籠：耐久低、原因、熱度、鼠肉、飼料、耐久（耐久照舊貼底）");
            // 哪些行是原因行
            Check(FeedRules.ReasonLine(EnL, FeedReason.NoMeat).Value.IsReason && FeedRules.ReasonLine(EnL, FeedReason.FeedZero).Value.IsReason, "飼料吃不到的原因是原因行");
            Check(RatRules.CageReason(EnL, new CageFacts { Owned = true, Health = 10, MaxHealth = 100 }, All).Value.IsReason, "動物籠的耐久低是原因行");
            Check(!FeedRules.RatMeatLine(EnL, 1340, true, FeedMode.All, RatAlertMode.Text).Value.IsReason && !AmountAll(EnL, "kcal", 0, new FeedOutcome()).IsReason,
                "鼠肉、飼料那行不是原因行");
            var full = Rules.MachineLines(EnL, FullMachine(), All);
            Eq(string.Join(",", full.Select(l => l.IsReason ? "R" : "-")), "R,-,-,-", "機器：只有原因那行是原因行（比例、液量、電不是）");
            Check(!Rules.WithName("A", true, null)[0].IsReason && new Line("x").IsReason == false && Line.Reason("x").IsReason && Line.Reason("x").Color == LineColor.Orange,
                "名稱、一般的行不是原因行；Line.Reason 預設橘字");
            Check(Line.Reason("x").WithText("y").IsReason && new Line("x").AsReason().IsReason, "WithText、AsReason 帶著原因的標記");
            Eq(Rules.HeatIndex(new List<Line>()), 0, "HeatIndex：沒有行時是 0");
            Eq(Rules.HeatIndex(new List<Line> { new Line("A", LineColor.Name), Line.Reason("r"), new Line("x"), Line.Reason("late") }), 2,
                "HeatIndex：只看開頭連著的名稱與原因（中間隔了一般的行就停）");
            // 原本的 body 物件照舊回去（不另外配置）
            var body = new List<Line> { new Line("x") };
            Check(ReferenceEquals(Rules.WithExtras(body, EnL, Heat(5), All), body), "有熱度時照舊改原本的 body");
        }

        /// <summary>電：單獨的電池〔+今晚, 電量〕、槽裡的電池〔收支, 電量〕、機器與增壓器最下面兩行〔收支, 電〕。</summary>
        static void AlignPower()
        {
            Eq(Colored(Rules.BatteryLines(96, All, 4)), "+4kJ（Green） / 96kJ", "單獨的電池：+今晚在電量上面");
            Eq(Colored(Rules.BatteryLines(96, new Display { BatteryCharge = false }, 4)), "+4kJ（Green）", "電量關：只有 +今晚");
            Eq(Colored(Rules.BatteryLines(96, new Display { BatteryTonightCharge = false }, 4)), "96kJ", "今晚關：只有電量");
            Eq(Colored(Rules.BatteryLines(100, All, 0)), "100kJ", "今晚 0：只有電量");
            var up = new MachineInfo { Power = PowerKind.Battery, Energy = 40, TonightNet = 4 };
            var down = new MachineInfo { Power = PowerKind.Battery, Energy = 87, TonightNet = -8, NightsLeft = 10 };
            Eq(Colored(Rules.SlotBatteryLines(40, All, up)), "+4kJ（Green） / 40kJ", "槽裡的電池：收支在電量上面");
            Eq(Colored(Rules.SlotBatteryLines(87, All, down)), "-8kJ（Orange） / 87kJ", "槽裡的電池：負的收支也在上面（不寫天數）");
            Eq(Colored(Rules.SlotBatteryLines(87, new Display { BatteryCharge = false }, down)), "-8kJ（Orange）", "槽裡的電池：電量關");
            Eq(Colored(Rules.MachineLines(EnL, up, All)), "+4kJ（Green） / 40kJ", "機器：〔收支, 電〕");
            Eq(Colored(Rules.MachineLines(EnL, down, All)), "-8kJ (10d)（Orange） / 87kJ", "機器：負的收支（含天數）在電上面");
            var run = RunningMachine();
            run.TonightNet = 5;
            run.OutputCount = 2;
            Eq(Join(Rules.MachineLines(EnL, run, NoLiquidName)), "99.0% / 4000ml / 3 days / Output 2 / +5kJ / 87kJ", "機器的完整行序：比例、液量、剩幾天、成品、收支、電");
            var conv = Converter("6");
            Eq(Join(Rules.MachineLines(EnL, conv, All)), "-6" + C, "用電流轉換器的機器只有電費一行（不受影響）");
            // 高級、超科技渦輪增壓器
            var adv = new MachineInfo { Power = PowerKind.Battery, Energy = 30, TonightNet = -5, NightsLeft = 0, Turbo = new TurboInfo { Kind = TurboKind.Advanced, Charge = 5, Rate = 5, RunsTonight = true } };
            Eq(Join(Rules.MachineLines(EnL, adv, All)), "2 days / -5kJ / 30kJ", "高級渦輪增壓器：剩幾天、收支、電（撐得到充滿時 MachineRules 給的天數是 0）");
            var hyper = new MachineInfo { Power = PowerKind.Battery, Energy = 30, TonightNet = 3, Turbo = new TurboInfo { Kind = TurboKind.Hypertech, Charge = 30, Ready = true, Rate = 5 } };
            Eq(Join(Rules.MachineLines(EnL, hyper, All)), "Charge 2 / +3kJ / 30kJ", "超科技渦輪增壓器：存幾次（Charge 2）、收支、電");
            Eq(Join(Rules.MachineLines(EnL, hyper, new Display { MachineTonightNet = false })), "Charge 2 / 30kJ", "收支關：電照樣在最下面");
            Eq(Join(Rules.MachineLines(EnL, hyper, new Display { MachinePower = false })), "Charge 2 / +3kJ", "電關：收支在最下面");
        }

        /// <summary>液體：容器〔濾材, 比例, 液量〕、機器裡的〔比例, 液量〕、循環水養殖系統的濾材（不是 ⚠ 時）在比例上面。</summary>
        static void AlignLiquids()
        {
            var w = Water(250000, 7000);
            Eq(Join(Rules.WaterLines(HantL, w, NoLiquidName)), "70.0% / 250ml", "液體容器：比例在液量上面");
            Eq(Join(Rules.WaterLines(HantL, Water(0, 0), NoLiquidName)), "0ml", "空的：只有液量");
            Eq(Join(Rules.WaterLines(HantL, w, new Display { WaterVolume = WaterVolumeMode.Off, LiquidName = LiquidNameMode.Off })), "70.0%", "液量關：只有比例");
            Eq(Join(Rules.WaterLines(HantL, w, new Display { WaterPurity = PurityFormat.Off, LiquidName = LiquidNameMode.Off })), "250ml", "比例關：只有液量");
            var one = new FilterInfo();
            one.Add(320, 400);
            Eq(Colored(Rules.WaterLines(HantL, w, NoLiquidName, one)), "濾材 320 / 70.0% / 250ml", "水罐：濾材、比例、液量");
            Eq(Colored(Rules.WaterLines(HantL, Water(0, 0), NoLiquidName, new FilterInfo())), "沒濾材（Orange） / 0ml", "空的水罐沒裝濾材：沒濾材、液量");
            Eq(Colored(Rules.WaterLines(HantL, w, new Display { NoFilter = false, LiquidName = LiquidNameMode.Off }, new FilterInfo())), "70.0% / 250ml", "「顯示「沒濾材」」關：沒有那行");
            // 別的 mod 帶濾材槽的容器一樣
            var two = new FilterInfo();
            two.Add(100, 400);
            two.Add(300, 400);
            Eq(Colored(Rules.WaterLines(EnL, w, NoLiquidName, two)), "Filter 400 / 70.0% / 250ml", "濾材加總的容器：同一個順序");
            // 機器裡的液體
            var purifier = new MachineInfo { Water = w, Power = PowerKind.Battery, Energy = 20 };
            Eq(Join(Rules.MachineLines(HantL, purifier, NoLiquidName)), "70.0% / 250ml / 20kJ", "機器裡的液體：比例、液量");
            Eq(Join(Rules.MachineLines(HantL, purifier, new Display { MachineWater = false, LiquidName = LiquidNameMode.Off })), "20kJ", "「顯示機器裡的液體」關：沒有那兩行");
            // 循環水養殖系統：濾材（不是 ⚠）、比例、液量、飼料、收支、電
            var ras = new MachineInfo
            {
                Filters = one, Water = Water(4000000, 9500), Power = PowerKind.Battery, Energy = 50, TonightNet = 2,
                FeedLine = AmountAll(HantL, "kcal", 12000, new FeedOutcome { HasEaters = true, Nights = 15 }),
            };
            Eq(Join(Rules.MachineLines(HantL, ras, NoLiquidName)), "濾材 320 / 95.0% / 4000ml / 12000kcal (15天) / +2kJ / 50kJ", "循環水養殖系統：濾材在比例上面");
            ras.Water = null;
            Eq(Join(Rules.MachineLines(HantL, ras, NoLiquidName)), "濾材 320 / 12000kcal (15天) / +2kJ / 50kJ", "缸裡沒有水：濾材照樣在原處");
            // 濾材用完是 ⚠：照決定 147 在最上面當原因
            var used = new FilterInfo();
            used.Add(0, 400);
            var warn = new MachineInfo { Filters = used, Water = Water(4000000, 9500), Power = PowerKind.Battery, Energy = 50 };
            var lines = Rules.MachineLines(HantL, warn, NoLiquidName);
            Eq(Colored(lines), "濾材 0（Red） / 95.0% / 4000ml / 50kJ", "濾材用完（⚠）：在最上面");
            Check(lines[0].IsReason && !lines[1].IsReason, "⚠ 的濾材是原因行（熱度接在它下面）");
            // 缸用不到濾材：不是 ⚠，照舊在比例上面、白字
            var notNeeded = new FilterInfo { NotNeeded = true };
            notNeeded.Add(0, 400);
            warn.Filters = notNeeded;
            Eq(Colored(Rules.MachineLines(HantL, warn, NoLiquidName)), "濾材 0 / 95.0% / 4000ml / 50kJ", "只養不怕髒水的魚：濾材照舊在比例上面、白字");
        }

        /// <summary>魚：狀態在第一行上面；老鼠：〔狀態＋懷孕, 第一行, 基因或絕育〕。</summary>
        static void AlignAnimals()
        {
            string Rows(List<Line> lines) => lines == null ? "null" : string.Join(" / ", lines.Select(l => $"{System.Text.RegularExpressions.Regex.Replace(l.Text, "<[^>]+>", "")}[{l.Kind}]"));
            var fish = Adult();
            var starving = With(fish, f => { f.Starving = true; return f; });
            Eq(Rows(FishRules.Lines(EnL, starving, FishStatus.Starving, "Starving", All)), "Starving[Normal] / 13d 420kcal[Male]", "成魚：狀態在第一行上面");
            Eq(Rows(FishRules.Lines(EnL, fish, FishStatus.None, null, All)), "13d 420kcal[Male]", "沒有狀態：只有第一行");
            var hurt = With(starving, f => { f.Health = 45f; return f; });
            Eq(Rows(FishRules.Lines(EnL, hurt, FishStatus.Starving, "Starving", All)), "Starving[Normal] / 13d 420kcal HP 45%[Male]", "HP 照舊接在第一行");
            var fry = With(starving, f => { f.Form = FishForm.Fry; f.FryDays = 2; f.Health = 45f; return f; });
            Eq(Rows(FishRules.Lines(EnL, fry, FishStatus.Starving, "Starving", All)), "Starving[Normal] / 2 days HP 45%[Rich]", "魚苗：狀態在「剩2天 HP」上面");
            Eq(Rows(FishRules.Lines(EnL, fry, FishStatus.Starving, "Starving", new Display { AnimalAge = false })), "Starving HP 45%[Rich]", "魚苗、年齡關：沒有第一行，HP 接在狀態那行");
            var roe = With(fish, f => { f.Form = FishForm.Roe; f.Fertilized = true; f.Health = 45f; return f; });
            Eq(Rows(FishRules.Lines(EnL, roe, FishStatus.Fertilized, "Fertilized", All)), "Fertilized HP 45%[Rich]", "魚卵：照決定 347，HP 接在狀態那行（不變）");
            Eq(Rows(FishRules.Lines(EnL, starving, FishStatus.Starving, "Starving", new Display { AnimalStatus = false })), "13d 420kcal[Male]", "狀態關：只有第一行");
            // 老鼠
            var rat = WithRat(AdultRat(), f => { f.Pregnant = true; f.PregnancyDays = 2; f.GestationDays = 3; f.Starving = true; f.Neutered = false; return f; });
            var lines = RatRules.Lines(EnL, rat, RatStatus.Starving, "Starving", "Pregnant", All, Genes(1.12f, 3.2f, 33f), "Neutered");
            Eq(Rows(lines), "Starving Pregnant 2/3[Rich] / 5d 322g[Male] / G1.12 L3.2 I33[Rich]", "老鼠：狀態＋懷孕、第一行、基因");
            var neutered = WithRat(AdultRat(), f => { f.Neutered = true; f.Starving = true; return f; });
            Eq(Rows(RatRules.Lines(EnL, neutered, RatStatus.Starving, "Starving", null, All, null, "Neutered")), "Starving[Normal] / 5d 322g[Male] / Neutered[Normal]",
                "絕育的老鼠：狀態、第一行、絕育（基因或絕育照舊在最後一行）");
            var noFirst = new Display { AnimalSex = false, AnimalAge = false, RatWeight = false };
            var weak = WithRat(rat, f => { f.Health = 45f; return f; });
            Eq(Rows(RatRules.Lines(EnL, weak, RatStatus.Starving, "Starving", "Pregnant", noFirst, null, null)), "Starving Pregnant 2/3 HP 45%[Rich]",
                "老鼠沒有第一行：HP 接在狀態那行（不變）");
        }

        /// <summary>飼料分配器、動物籠：鼠肉在飼料那行上面（原始碼查 Append 的順序；行本身在 FeedRules）。</summary>
        static void AlignFeedOrder()
        {
            string code = File.ReadAllText(Path.Combine(SourceDir(), "..", "src", "FeedReader.cs"));
            string cage = Body(code, "internal static List<Line> CageLines(");
            string disp = Body(code, "internal static List<Line> DispenserLines(");
            Check(cage.Contains("return Append(body, reason, meat, amount, null);"), "籠子：原因、鼠肉、飼料（耐久那行在 ReadExtras，照舊貼底）");
            Check(disp.Contains("return Append(null, reason, meat, amount, amount2);"), "分配器：原因、鼠肉、飼料（混養缸兩行）");
            string append = Body(code, "static List<Line> Append(");
            int a = append.IndexOf("if (a.HasValue) body.Add(a.Value);", StringComparison.Ordinal), b = append.IndexOf("if (b.HasValue) body.Add(b.Value);", StringComparison.Ordinal),
                c = append.IndexOf("if (c.HasValue) body.Add(c.Value);", StringComparison.Ordinal), e = append.IndexOf("if (e.HasValue) body.Add(e.Value);", StringComparison.Ordinal);
            Check(a > 0 && b > a && c > b && e > c, "Append 照參數的順序加");
        }

        /// <summary>心智重編程器：〔剩N天, 充能〕。</summary>
        static void AlignMind()
        {
            Eq(Join(Rules.MindLines(HantL, 3, 5)), "剩5天 / 充能 3", "冷卻中：剩幾天在充能上面");
            Eq(Join(Rules.MindLines(HantL.Short, 3, 5)), "5天 / 充 3", "短前綴：5天、充 3");
            Eq(Join(Rules.MindLines(EnL, 0, 0)), "Charge 0", "冷卻完了：只有充能（0 照寫）");
        }

        /// <summary>
        /// 音樂卡帶：「已有」只問客人賣的（自己的一律不寫）、店裡有沒有照三選一；資訊框由上往下已有（灰）、狀態、曲名（貼底、換行）。
        /// </summary>
        static void AlignCassette()
        {
            const CassetteCondition P = CassetteCondition.Pristine, D = CassetteCondition.Damaged, C = CassetteCondition.Corrupted;
            foreach (var mode in new[] { CassetteHaveMode.Off, CassetteHaveMode.SameOrBetter, CassetteHaveMode.SameCondition })
            {
                Check(!CassetteRules.AsksHaveOne(true, mode), $"自己的卡帶（{mode}）：一律不寫「已有」");
                Eq(CassetteRules.AsksHaveOne(false, mode), mode != CassetteHaveMode.Off, $"客人賣的卡帶（{mode}）：不顯示以外才問店裡");
            }
            var counts = new CassetteCounts();
            counts.Add(3, P);
            counts.Add(5, D);
            Check(CassetteRules.StoreHas(counts, 3, C, CassetteHaveMode.SameOrBetter) && CassetteRules.StoreHas(counts, 3, P, CassetteHaveMode.SameOrBetter),
                "一樣或更好：店裡有完好，客人賣的完好、損壞都算已有");
            Check(!CassetteRules.StoreHas(counts, 5, P, CassetteHaveMode.SameOrBetter) && CassetteRules.StoreHas(counts, 5, D, CassetteHaveMode.SameOrBetter)
                && CassetteRules.StoreHas(counts, 5, C, CassetteHaveMode.SameOrBetter), "一樣或更好：店裡只有受損，完好的算沒有（值得升級）");
            Check(CassetteRules.StoreHas(counts, 5, D, CassetteHaveMode.SameCondition) && !CassetteRules.StoreHas(counts, 5, C, CassetteHaveMode.SameCondition),
                "同一狀態：要同一首、同一個狀態");
            Check(!CassetteRules.StoreHas(counts, 3, P, CassetteHaveMode.Off) && !CassetteRules.StoreHas(null, 3, P, CassetteHaveMode.SameOrBetter)
                && !CassetteRules.StoreHas(counts, 1, P, CassetteHaveMode.SameOrBetter), "不顯示、數不出來、別首：沒有");
            // 店裡只有一卷：問的是客人那卷，不扣掉任何一卷
            var single = new CassetteCounts();
            single.Add(7, P);
            Check(CassetteRules.StoreHas(single, 7, P, CassetteHaveMode.SameCondition), "店裡有一卷、客人賣同一首同狀態：已有");
            // 行序
            var all = new Display();
            var three = CassetteRules.Lines(EnL, all, "Perseverance", D, true);
            Eq(Colored(three), "Have one（Grey） / Damaged / Perseverance", "由上往下：已有、狀態、曲名（曲名貼底）");
            Check(!three[0].Wraps && !three[1].Wraps && three[2].Wraps, "曲名照「長文字換行」換行（最下面那行），已有、狀態不換行");
            Eq(Colored(CassetteRules.Lines(HantL, all, "毅力", D, true)), "已有（Grey） / 受損 / 毅力", "繁中：已有、受損、毅力");
            Eq(Colored(CassetteRules.Lines(EnL, all, "Perseverance", P, false)), "Pristine / Perseverance", "沒有「已有」：狀態、曲名");
            Eq(Colored(CassetteRules.Lines(EnL, new Display { CassetteTracks = false }, null, C, true)), "Have one（Grey）", "曲名關：只有已有");
            Check(CassetteRules.Lines(EnL, new Display { CassetteTracks = false }, "x", C, false) == null, "都沒有：null");
            Eq(Colored(CassetteRules.Lines(EnL, all, null, C, true)), "Have one（Grey） / Corrupted", "曲名拿不到：已有、狀態");
            // 長曲名換行後佔最下面幾行：WithWrappedLines 換在原本那行的位置（最後一行）
            var wrapped = Rules.WithWrappedLines(CassetteRules.Lines(EnL, all, "Spellsinger Radio Edition", P, true), 60f, (t, rich) => t.Length * 4f);
            Eq(string.Join(" / ", wrapped.Select(l => l.Text)), "Have one / Pristine / Spellsinger / Radio Edition", "長曲名換行：佔最下面兩行，狀態、已有往上疊");
        }

        /// <summary>「飼料那行顯示」：三種寫法 × 一般、只有肉食魚、只有植食魚、混養缸、老鼠、沒有動物吃；顏色照天數；天數用短字、加前綴。</summary>
        static void FeedLineModes()
        {
            const FeedLineMode Both = FeedLineMode.CaloriesAndDays, Kcal = FeedLineMode.Calories, Days = FeedLineMode.Days;
            Eq(string.Join(",", Enum.GetNames(typeof(FeedLineMode))), "CaloriesAndDays,Calories,Days", "選項存的名稱與下拉的順序（不要改）");
            string Line1(Strings s, long kcal, FeedOutcome o, FeedLineMode m)
            {
                var l = FeedRules.AmountLine(s, "kcal", kcal, o, m);
                return l.HasValue ? (l.Value.Color == LineColor.White ? l.Value.Text : $"{l.Value.Text}（{l.Value.Color}）") : "null";
            }
            string Host(Strings s, FeedOutcome o, FeedLineMode m)
            {
                var (a, b) = FeedRules.HostLines(s, "kcal", o, m);
                string One(Line? l) => !l.HasValue ? "null" : l.Value.Color == LineColor.White ? l.Value.Text : $"{l.Value.Text}（{l.Value.Color}）";
                return One(a) + " | " + One(b);
            }
            // 一般（沒有肉食魚的缸、雜食魚、老鼠）：不加前綴；只寫天數時加「飼料」
            var omni = new FeedOutcome { Fish = true, HasEaters = true, CanMeat = true, CanNonMeat = true, Nights = 15, Kcal = 12000 };
            Eq(Line1(HantL, 12000, omni, Both), "12000kcal (15天)", "熱量和天數：照現在的寫法（升級後畫面不變）");
            Eq(Line1(HantL, 12000, omni, Kcal), "12000kcal", "熱量：去掉天數");
            Eq(Line1(HantL, 12000, omni, Days), "飼料 15天", "天數：加「飼料」前綴");
            Eq(Line1(EnL, 12000, omni, Days), "Feed 15d", "英文：Feed 15d");
            Eq(Line1(HantL.Short, 12000, omni, Days), "飼料 15天", "短前綴那份也一樣（天數一律短字，不跟「前綴長短」）");
            var rats = new FeedOutcome { HasEaters = true, FeedsRats = true, Nights = 3 };
            Eq(Line1(HantL, 500, rats, Days), "飼料 3天（Orange）", "老鼠的籠子與分配器：飼料 3天，1～3 晚橘字");
            Eq(Line1(HantL, 500, rats, Kcal), "500kcal（Orange）", "只寫熱量時也照天數上色（主線定的）");
            var starving = new FeedOutcome { HasEaters = true, Nights = 0 };
            Eq(Line1(HantL, 0, starving, Kcal), "0kcal（Red）", "只寫熱量、今晚就吃不到：紅字");
            Eq(Line1(HantL, 0, starving, Days), "飼料 0天（Red）", "只寫天數、今晚就吃不到：紅字");
            var lots = new FeedOutcome { HasEaters = true, Nights = FeedRules.NightsCap };
            Eq(Line1(HantL, 40000, lots, Days), "飼料 99+天", "超過 99 晚：99+");
            Eq(Line1(EnL, 40000, lots, Days), "Feed 99+d", "英文 99+");
            // 只有肉食魚：肉；只有植食魚（別的 mod）：飼料
            var carn = new FeedOutcome { Fish = true, HasEaters = true, CanMeat = true, HasCarnivore = true, Nights = 8, Kcal = 150 };
            Eq(Line1(HantL, 150, carn, Both), "肉 150kcal (8天)", "只有肉食魚、熱量和天數：照現在");
            Eq(Line1(HantL, 150, carn, Kcal), "肉 150kcal", "只有肉食魚、熱量：肉 150kcal");
            Eq(Line1(HantL, 150, carn, Days), "肉 8天", "只有肉食魚、天數：肉 8天");
            var herb = new FeedOutcome { Fish = true, HasEaters = true, CanNonMeat = true, Nights = 19, Kcal = 1000 };
            Eq(Line1(HantL, 1000, herb, Kcal), "飼料 1000kcal", "只有植食魚、熱量：照舊加飼料");
            Eq(Line1(HantL, 1000, herb, Days), "飼料 19天", "只有植食魚、天數：飼料 19天");
            // 混養缸兩行
            var mixed = new FeedOutcome
            {
                Fish = true, HasEaters = true, CanMeat = true, CanNonMeat = true, HasCarnivore = true, MeatKcal = 300, NonMeatKcal = 4700, MeatNights = 8, FeedNights = 40, Nights = 8,
            };
            Eq(Host(HantL, mixed, Both), "肉 300kcal (8天) | 飼料 4700kcal (40天)", "混養缸、熱量和天數：照現在");
            Eq(Host(HantL, mixed, Kcal), "肉 300kcal | 飼料 4700kcal", "混養缸、熱量：肉 300kcal、飼料 4700kcal");
            Eq(Host(HantL, mixed, Days), "肉 8天 | 飼料 40天", "混養缸、天數：肉 8天、飼料 40天");
            Eq(Host(EnL, mixed, Days), "Meat 8d | Feed 40d", "英文混養缸");
            var mixedLow = new FeedOutcome { Fish = true, HasEaters = true, CanMeat = true, CanNonMeat = true, HasCarnivore = true, MeatKcal = 10, NonMeatKcal = 9000, MeatNights = 0, FeedNights = 2 };
            Eq(Host(HantL, mixedLow, Kcal), "肉 10kcal（Red） | 飼料 9000kcal（Orange）", "混養缸只寫熱量：兩行各自照天數上色");
            // 沒有動物吃：熱量和天數、熱量照舊只寫熱量；天數不寫那行
            var none = new FeedOutcome { HasBin = true, Kcal = 1000 };
            Eq(Line1(HantL, 1000, none, Both), "1000kcal", "沒有動物吃、熱量和天數：只寫熱量（照現在）");
            Eq(Line1(HantL, 1000, none, Kcal), "1000kcal", "沒有動物吃、熱量：只寫熱量");
            Eq(Line1(HantL, 1000, none, Days), "null", "沒有動物吃、天數：那行不寫");
            Eq(Host(HantL, none, Days), "null | null", "宿主沒有動物吃、天數：沒有行");
            var (b1, b2) = FeedRules.BinLines(HantL, "kcal", Bin(other: 1000), none, Days);
            Check(!b1.HasValue && !b2.HasValue, "單獨的分配器、天數：沒有行（看不出裡面有多少，接受）");
            Eq(FeedRules.BinLines(HantL, "kcal", Bin(other: 1000), none, Kcal).first.Value.Text, "1000kcal", "單獨的分配器、熱量：照寫");
            Eq(FeedRules.BinLines(HantL, "kcal", Bin(other: 2000, meat: 3000, feed: 500), mixed, Days).second.Value.Text, "飼料 40天", "混養缸的分配器、天數：兩行都照那一缸的兩群");
            // LineText 本身
            Eq(FeedRules.LineText(HansL, "kcal", 12000, true, 15, null, Both), "12000kcal (15天)", "LineText 熱量和天數（簡中）");
            Eq(FeedRules.LineText(HansL, "kcal", 12000, true, 15, null, Days), "饲料 15天", "LineText 天數（簡中）：饲料 15天");
            Eq(FeedRules.LineText(EnL, "cal", 12000, true, 15, null, Kcal), "12000cal", "LineText 熱量：單位照給的（法文 cal）");
            Eq(FeedRules.LineText(EnL, "kcal", 12000, false, 0, null, Days), null, "LineText 天數、沒有天數：null");
            Check(new Display().FeedLine == FeedLineMode.CaloriesAndDays, "Display：預設熱量和天數");
        }

        /// <summary>
        /// 設定：機器頁與物品頁的順序、渦輪增壓器與心智重編程器的 key 不變、「飼料那行顯示」的位置、種類、預設、讀寫、變灰、不影響快照、
        /// 設定共 71 個（加顯示報廢機器狀態，加顯示模組編程器，加魚的體重和肉量、老鼠的體重）。
        /// </summary>
        static void AlignSettings()
        {
            var all = SettingDefs.All;
            string Page(SettingPage p) => string.Join(",", all.Where(d => d.Page == p).Select(d => d.Key));
            Eq(Page(SettingPage.Machines),
                "ContainerIcons,ShowMachinePower,ShowMachineTonightNet,ShowMachineReason,ShowMachineProgress,ShowMachineOutput,ShowReactor,"
                + "ShowTurboReadyIcon,ShowModuleProgrammer,ShowMindReprogrammer,MineralWarning,IgnoreFridgesWithoutBattery,MoistureFarmFullOnly",
                "機器頁：箱子圖示、共用的、反應爐、渦輪增壓器就緒圖示、顯示模組編程器、心智重編程器、只管某一種機器的三列");
            Eq(Page(SettingPage.Items),
                "ShowStolenHeat,ShowContrabandLevel,ShowUseCount,ShowItemsLeft,ShowRuinedMachineStatus,ShowDurability,ShowIngotPurity,ShowDrugPurity,ShowModuleBonus,ModuleEffectsShown,ModuleText,ShowSpecialModuleNames,ShowDesequencerChipType,ShowDnaTrait,ShowBerryQuality,ShowWinePrep,ShowWineValue,"
                + "ShowCalories,ShowCassetteTracks,ShowCassetteHaveOne",
                "物品頁：最後是酒的價值、熱量、卡帶的曲名、卡帶的「已有」（心智重編程器搬走了）；顯示釀酒前的狀態在螢光莓的品質和酒的價值中間；顯示報廢機器狀態在還剩幾個下面；違禁品等級在熱度下面、密碼解序器晶片種類在特殊模組名稱下面；顯示哪些模組效果在顯示模組加成下面");
            Eq(Page(SettingPage.Animals), "AnimalContainerIcons,ShowAnimalSex,ShowAnimalAge,ShowFishWeightAndMeat,ShowAnimalStatus,ShowAnimalHealth,ShowFeed,FeedLineShows",
                "動物頁：「飼料那行顯示」在「顯示飼料」下面、魚的體重和肉量在年齡下面");
            Eq(all.Count, 92, "設定共 92 個（加飼料那行顯示，加顯示報廢機器狀態，加顯示模組編程器，加魚的體重和肉量、老鼠的體重，加掃描器頁的四格，1.11.0 第二段加槍械頁的 8 列，1.12.0 加液體頁的顯示液體名稱，1.12.0 第二段加物品頁的顯示違禁品等級、顯示密碼解序器晶片種類，1.13.0 加槍械頁的顯示槍械口徑，1.13.0 第二段加一般頁的顯示1×1物品的資訊、物品頁的顯示哪些模組效果；加文字粗細；1.14.0 加液體量單位、電量單位；1.14.0 第 3 段加資訊框位置；1.14.0 第 4 段加顯示水的等級、模組的字；加物品頁的顯示釀酒前的狀態）");
            Eq(all.Select(d => d.Key).Distinct().Count(), 92, "key 不重複");
            for (int i = 0; i < all.Count; i++) Eq(all[i].Index, i, $"{all[i].Key} 的位置");
            Check(SettingDefs.ShowTurboReadyIcon.Key == "ShowTurboReadyIcon" && SettingDefs.ShowMindReprogrammer.Key == "ShowMindReprogrammer"
                && SettingDefs.ShowTurboReadyIcon.NameOf(SettingDefs.ShowTurboReadyIcon.Default) == "All" && SettingDefs.ShowMindReprogrammer.Default == 1,
                "搬頁的兩個：key 不變、預設照舊顯示（增壓器三選一，預設全部）");
            // 渦輪增壓器照舊跟「狀態圖示」變灰；心智重編程器不跟（也管行）
            int Off(SettingDef x) => x.Key == "StatusIcons" ? (int)StatusIconMode.Off : x.Default;
            Check(!SettingDeps.IsEnabled(SettingDefs.ShowTurboReadyIcon, Off) && SettingDeps.IsEnabled(SettingDefs.ShowMindReprogrammer, Off),
                "變灰的規則照舊：渦輪增壓器就緒圖示跟狀態圖示、心智重編程器不跟");
            // 新設定
            var d = SettingDefs.FeedLineShows;
            Check(d.IsChoice && d.Key == "FeedLineShows" && d.Page == SettingPage.Animals && d.NameOf(d.Default) == "CaloriesAndDays"
                && string.Join(",", d.Choices) == "CaloriesAndDays,Calories,Days", "飼料那行顯示：三選一、預設熱量和天數");
            Check(!SettingDefs.AffectsSnapshot(d), "飼料那行顯示不影響全店快照（只管資訊框的字）");
            foreach (var feed in new[] { FeedMode.Off, FeedMode.WarningOnly, FeedMode.All })
                Eq(SettingDeps.IsEnabled(d, x => ReferenceEquals(x, SettingDefs.ShowFeed) ? (int)feed : x.Default), feed == FeedMode.All,
                    $"「顯示飼料」是 {feed}：{(feed == FeedMode.All ? "能用" : "變灰")}");
            Check(SettingDeps.IsEnabled(d, x => x.Key == "StatusIcons" ? (int)StatusIconMode.Off : x.Default), "不跟狀態圖示變灰");
            var problems = new List<string>();
            var v = SettingValues.Parse(new Dictionary<string, string> { ["KeyMode"] = "Hold" }, problems);
            Check(v.Get(d) == (int)FeedLineMode.CaloriesAndDays && problems.Count == 0, "1.7.0 的檔（沒有這個 key）：預設、不記 log");
            v = SettingValues.Parse(new Dictionary<string, string> { ["FeedLineShows"] = " days " }, problems);
            Check(v.Get(d) == (int)FeedLineMode.Days && problems.Count == 0, "讀得回來（不分大小寫、去空白）");
            v = SettingValues.Parse(new Dictionary<string, string> { ["FeedLineShows"] = "true" }, problems);
            Check(v.Get(d) == (int)FeedLineMode.CaloriesAndDays, "讀不懂（true）：預設");
            Eq(string.Join("、", problems), "FeedLineShows＝true", "讀不懂：記一行");
            var sv = new SettingValues();
            sv.Set(d, (int)FeedLineMode.Calories);
            Eq(sv.Entries().First(x => x.key == d.Key).name, "Calories", "寫出 Calories");
            Eq(sv.ResetPage(SettingPage.Animals), 1, "恢復動物頁：回到預設");
            Eq(sv.Get(d), (int)FeedLineMode.CaloriesAndDays, "恢復後是熱量和天數");
            // 搬頁的兩個：恢復機器頁跟著它們
            sv.Set(SettingDefs.ShowTurboReadyIcon, 0);
            sv.Set(SettingDefs.ShowMindReprogrammer, 0);
            Eq(sv.ResetPage(SettingPage.Items), 0, "恢復物品頁：心智重編程器不在這頁");
            Eq(sv.ResetPage(SettingPage.Machines), 2, "恢復機器頁：渦輪增壓器、心智重編程器回到預設");
            var old = SettingDefs.All.Where(x => x.Key != "FeedLineShows").ToDictionary(x => x.Key, x => x.NameOf(x.Default));
            problems.Clear();
            var fromOld = SettingValues.FromOldConfig(old, problems, new List<string>());
            Check(fromOld.Get(d) == (int)FeedLineMode.CaloriesAndDays && problems.Count == 0, "從舊 ModConfig 搬（沒有這個 key）：預設");
            // 選項的字與 Settings 讀進 Display
            try
            {
                foreach (var (code, labels) in new[] { ("en", "Calories and days,Calories,Days"), ("zh", "热量和天数,热量,天数"), ("zh-Hant", "熱量和天數,熱量,天數") })
                {
                    Loc.Use(code);
                    Eq(string.Join(",", d.ChoiceLabels.Select(f => f())), labels, $"{code} 選項的字");
                }
            }
            finally
            {
                Loc.Use(Lang.En);
                LangStrings.For(Lang.En);
            }
            string settings = File.ReadAllText(Path.Combine(SourceDir(), "..", "src", "Settings.cs"));
            Check(settings.Contains("FeedLine = (FeedLineMode)Get(SettingDefs.FeedLineShows),"), "Settings.ReadDisplay 讀飼料那行顯示");
        }

        /// <summary>
        /// 字：en、zh、zh-Hant 的名稱與說明逐字是定稿（例子照資訊框的字填），9 種語言都填得出、沒有殘留的佔位符；
        /// 「已有」說明的第一句換成決定 487 的定稿，後面三行不變。
        /// </summary>
        static void AlignTips()
        {
            var oldUnit = Tips.FeedUnit;
            try
            {
                Tips.FeedUnit = () => "kcal";
                var finals = new (string code, Strings s, string name, string tip, string haveFirst)[]
                {
                    ("en", EnL, "Feed line shows",
                        "What the feed line shows when Show feed is set to All.\nCalories and days = for example 12000kcal (15d)\nCalories = for example 12000kcal\nDays = for example Feed 15d; not shown when no animals eat from it",
                        "Mark a Music Cassette a customer is selling with Have one when your store already has the same track."),
                    ("zh", HansL, "饲料那行显示",
                        "“显示饲料”选“全部”时，饲料那行显示什么。\n热量和天数＝例如12000kcal (15天)\n热量＝例如12000kcal\n天数＝例如饲料 15天，没有动物吃时不显示",
                        "客人卖的音乐磁带，店里已经有同一首时标出已有。"),
                    ("zh-Hant", HantL, "飼料那行顯示",
                        "「顯示飼料」選「全部」時，飼料那行顯示什麼。\n熱量和天數＝例如12000kcal (15天)\n熱量＝例如12000kcal\n天數＝例如飼料 15天，沒有動物吃時不顯示",
                        "客人賣的音樂卡帶，店裡已經有同一首時標出已有。"),
                };
                foreach (var (code, _, name, tip, haveFirst) in finals)
                {
                    var strings = LangStrings.For(code);
                    Eq(SettingDefs.FeedLineShows.Label(), name, $"{code} 飼料那行顯示的名稱");
                    Eq(SettingDefs.FeedLineShows.Tip(strings), tip, $"{code} 飼料那行顯示的說明");
                    var have = SettingDefs.ShowCassetteHaveOne.Tip(strings).Split('\n');
                    Eq(have[0], haveFirst, $"{code} 「已有」說明的第一句");
                    Eq(have.Length, 4, $"{code} 「已有」說明後面三行不變");
                }
                // 9 種語言：取得到字、填得完、例子和資訊框的字一樣
                foreach (var code in new[] { "en", "zh", "zh-Hant", "ru", "de", "ja", "fr", "es", "pl" })
                {
                    var s = LangStrings.For(code);
                    string tip = SettingDefs.FeedLineShows.Tip(s);
                    Check(!string.IsNullOrEmpty(SettingDefs.FeedLineShows.Label()) && !SettingDefs.FeedLineShows.Label().StartsWith("cfg_"), $"{code} 飼料那行顯示有名稱");
                    Check(!tip.Contains("{") && !tip.StartsWith("cfg_"), $"{code} 飼料那行顯示的說明填得完：{tip}");
                    Check(tip.Contains(FeedRules.LineText(s, "kcal", 12000, true, 15, null, FeedLineMode.CaloriesAndDays))
                        && tip.Contains(FeedRules.LineText(s, "kcal", 12000, true, 15, null, FeedLineMode.Days)), $"{code} 說明的例子和資訊框畫的字一樣");
                    var lines = tip.Split('\n');
                    Eq(lines.Length, 4, $"{code} 說明一句＋三個選項各一行");
                    var labels = SettingDefs.FeedLineShows.ChoiceLabels.Select(f => f()).ToArray();
                    for (int i = 0; i < 3; i++)
                        Check(lines[i + 1].StartsWith(labels[i] + " =") || lines[i + 1].StartsWith(labels[i] + "＝"), $"{code} 說明第 {i + 2} 行以選項的字開頭（{labels[i]}）：{lines[i + 1]}");
                    string have = SettingDefs.ShowCassetteHaveOne.Tip(s);
                    Check(!have.Contains("{") && have.Contains(s.HaveOne), $"{code} 「已有」說明填得完、含資訊框的字");
                }
            }
            finally
            {
                Tips.FeedUnit = oldUnit;
                Loc.Use(Lang.En);
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>碰 Unity 那一半的原始碼：卡帶「已有」只問客人的、熱度插在原因下面的地方、心智重編程器搬頁後照舊讀。</summary>
        static void AlignSource()
        {
            string reader = File.ReadAllText(Path.Combine(SourceDir(), "..", "src", "ItemReader.cs"));
            string body = Body(reader, "static List<Line> ReadBody(");
            Check(body.Contains("bool have = haveMode != CassetteHaveMode.Off && CassetteRules.AsksHaveOne(GeneralHelper.IsItemOwned(item), haveMode)")
                && body.Contains("&& ctx.HaveCassette(cassetteTrack, cassetteCondition, haveMode);"), "卡帶：先看設定、只問客人賣的，自己的不建快照");
            Check(reader.Contains("internal bool HaveCassette(int track, CassetteCondition condition, CassetteHaveMode mode) =>")
                && !reader.Contains("HasAnotherCassette"), "ReadContext.HaveCassette 不再帶物品（不扣掉自己）");
            string scan = File.ReadAllText(Path.Combine(SourceDir(), "..", "src", "StoreScan.cs"));
            Check(scan.Contains("return _cassettes.Has(track, condition, mode);"), "全店快照：照三選一問店裡");
            string read = Body(reader, "internal static List<Line> Read(");
            Check(read.Contains("return Rules.WithExtras(body, ctx.S, ReadExtras(item, ctx, cage), ctx.D);"), "熱度照舊經過 WithExtras（插在原因下面）");
            string rules = File.ReadAllText(Path.Combine(SourceDir(), "..", "src", "Rules.cs"));
            Check(Body(rules, "static void AddFilter(").Contains("lines.Add(asReason ? FilterLine(s, f).AsReason() : FilterLine(s, f));"), "⚠ 的濾材標成原因行");
        }
    }
}
