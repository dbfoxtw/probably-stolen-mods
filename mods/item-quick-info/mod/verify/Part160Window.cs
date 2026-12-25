using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 1.6.0 第 ③ 段重測後的店內設定視窗：有依賴的設定變灰（SettingDeps：四組、每組的條件、其他設定一律能用、控制的列在同一頁的上面）、
    /// 長文字換行搬到一般頁（key 照舊、恢復預設跟著一般頁、9 種語言的字）、滑桿縮短與捲軸留的空間（SettingsLayout：一般情況、太窄要撐寬、
    /// 量不到捲軸的退路），和碰 Unity 那一半的原始碼（什麼時候刷新、變灰的做法、量捲軸的時機）。預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void Window358()
        {
            GreyOutRules();
            WrapMovedToGeneral();
            SliderAndScrollbarWidths();
            WindowSource358();
        }

        /// <summary>變灰的規則：預期的依賴照決定寫成表，不拿 SettingDeps 的清單比自己。</summary>
        static void GreyOutRules()
        {
            // 決定 366：後面三列搬到別頁（機器頁的兩列、動物頁的新設定），照樣跟著「狀態圖示」變灰
            var iconDeps = new[] { "StatusIconPosition", "StatusIconBackground", "StatusIconOpacity", "ShowWarningIcon", "ShowIdleIcon", "ShowDoneIcon",
                "ContainerIcons", "ShowTurboReadyIcon", "AnimalContainerIcons" };
            // 1.8.0 的「水分收集器裝滿才打勾」（機器頁最後）跟著狀態圖示頁的「狀態圖示」與「顯示完成圖示」，也是跨頁
            var crossPage = new HashSet<string> { "ContainerIcons", "ShowTurboReadyIcon", "AnimalContainerIcons", "MoistureFarmFullOnly" };
            var deps = new Dictionary<string, string>
            {
                ["RatGeneValue"] = "ShowRatGenes", ["RatGenesShown"] = "ShowRatGenes",
                ["IdleNamePosition"] = "AlwaysShowNames",
                ["ShowMachineWater"] = "ShowWaterVolume",
                // 1.14.0：「顯示液體量」是不顯示時，「液體量單位」
                ["LiquidVolumeUnit"] = "ShowWaterVolume",
                // 1.14.0：「顯示液體名稱」不顯示時，「顯示水的等級」
                ["ShowWaterGrade"] = "ShowLiquidName",
                // 1.8.0：「顯示飼料」不是「全部」時，「飼料那行顯示」
                ["FeedLineShows"] = "ShowFeed",
            };
            foreach (var k in iconDeps) deps[k] = "StatusIcons";
            deps["MoistureFarmFullOnly"] = "StatusIcons";
            SettingDef Def(string key) => SettingDefs.All.First(d => d.Key == key);
            HashSet<string> Disabled(SettingValues v) => new HashSet<string>(SettingDefs.All.Where(d => !SettingDeps.IsEnabled(d, v.Get)).Select(d => d.Key));
            string Names(HashSet<string> s) => string.Join(",", s.OrderBy(x => x, StringComparer.Ordinal));

            // 預設值：總是顯示名稱關著 → 名稱位置（資訊框未顯示時）是灰的；顯示基因或絕育、狀態圖示照按鍵、液體量開著 → 其他都能用
            var v = new SettingValues();
            Eq(Names(Disabled(v)), "IdleNamePosition", "預設值時變灰的：名稱位置（未顯示時）；基因的兩列能用");

            // 老鼠頁：三個選項
            foreach (var (mode, enabled) in new[] { (RatGenesMode.Off, false), (RatGenesMode.NeuteredOnly, false), (RatGenesMode.GenesOrNeutered, true) })
            {
                v = new SettingValues();
                v.Set(SettingDefs.ShowRatGenes, (int)mode);
                foreach (var k in new[] { "RatGeneValue", "RatGenesShown" })
                    Eq(SettingDeps.IsEnabled(Def(k), v.Get), enabled, $"顯示老鼠的基因和絕育＝{mode}：{k} {(enabled ? "能用" : "變灰")}");
                Check(SettingDeps.IsEnabled(SettingDefs.ShowRatGenes, v.Get), $"{mode}：控制它的那列自己一律能用");
            }

            // 狀態圖示頁：不顯示時下面 6 列和搬到別頁的 3 列都灰，照按鍵、不按也顯示時都能用；「狀態圖示」自己一律能用
            foreach (var (mode, enabled) in new[] { (StatusIconMode.Off, false), (StatusIconMode.WithKey, true), (StatusIconMode.Always, true) })
            {
                v = new SettingValues();
                v.Set(SettingDefs.StatusIcons, (int)mode);
                foreach (var k in iconDeps) Eq(SettingDeps.IsEnabled(Def(k), v.Get), enabled, $"狀態圖示＝{mode}：{k} {(enabled ? "能用" : "變灰")}");
                Check(SettingDeps.IsEnabled(SettingDefs.StatusIcons, v.Get), $"狀態圖示＝{mode}：「狀態圖示」自己能用");
            }
            Eq(SettingDefs.All.Count(d => d.Page == SettingPage.Icons), 7, "狀態圖示頁 7 列：「狀態圖示」＋下面 6 列（不用捲）");
            // 跨頁的 3 列：其他頁的其他列不受「狀態圖示」影響
            v = new SettingValues();
            v.Set(SettingDefs.StatusIcons, (int)StatusIconMode.Off);
            foreach (var d in SettingDefs.All.Where(x => x.Page == SettingPage.Machines || x.Page == SettingPage.Animals))
                Eq(SettingDeps.IsEnabled(d, v.Get), !crossPage.Contains(d.Key), $"狀態圖示＝不顯示：{d.Page} 頁的 {d.Key} {(crossPage.Contains(d.Key) ? "變灰" : "照樣能用")}");

            // 機器頁的水分收集器裝滿才打勾（1.8.0）：「狀態圖示」不是不顯示、而且「顯示完成圖示」開著才能用；值保留不改
            foreach (StatusIconMode mode in Enum.GetValues(typeof(StatusIconMode)))
                foreach (var done in new[] { 0, 1 })
                {
                    v = new SettingValues();
                    v.Set(SettingDefs.StatusIcons, (int)mode);
                    v.Set(SettingDefs.ShowDoneIcon, done);
                    v.Set(SettingDefs.MoistureFarmFullOnly, 1);
                    bool expected = mode != StatusIconMode.Off && done == 1;
                    Eq(SettingDeps.IsEnabled(SettingDefs.MoistureFarmFullOnly, v.Get), expected,
                        $"狀態圖示＝{mode}、完成圖示 {done}：水分收集器裝滿才打勾{(expected ? "能用" : "變灰")}");
                    Eq(v.Get(SettingDefs.MoistureFarmFullOnly), 1, $"狀態圖示＝{mode}、完成圖示 {done}：值照留");
                    Check(SettingDeps.IsEnabled(SettingDefs.IgnoreFridgesWithoutBattery, v.Get) && SettingDeps.IsEnabled(SettingDefs.MineralWarning, v.Get),
                        $"狀態圖示＝{mode}、完成圖示 {done}：冰箱、礦物質照樣能用（沒有依賴）");
                }

            // 名稱頁
            foreach (var on in new[] { false, true })
            {
                v = new SettingValues();
                v.Set(SettingDefs.AlwaysShowNames, on ? 1 : 0);
                Eq(SettingDeps.IsEnabled(SettingDefs.IdleNamePosition, v.Get), on, $"總是顯示名稱{(on ? "開" : "關")}：名稱位置（未顯示時）{(on ? "能用" : "變灰")}");
                foreach (var k in new[] { "AlwaysShowNames", "NamePosition", "NameTextSize", "ShowContainerName", "ShowMachineName", "ShowItemName" })
                    Check(SettingDeps.IsEnabled(Def(k), v.Get), $"總是顯示名稱{(on ? "開" : "關")}：{k} 照樣能用");
            }

            // 液體頁：液量關、而且純度不顯示時才灰；「沒濾材」不受影響。決定 633 起液量是三選一，不是「不顯示」就算開。
            // 1.12.0：機器裡的液體也跟著顯示液體名稱，三個都不顯示才灰
            foreach (var vol in new[] { 0, 1, 2 })
                foreach (PurityFormat purity in Enum.GetValues(typeof(PurityFormat)))
                    foreach (LiquidNameMode name in Enum.GetValues(typeof(LiquidNameMode)))
                    {
                        v = new SettingValues();
                        v.Set(SettingDefs.ShowWaterVolume, vol);
                        v.Set(SettingDefs.ShowWaterPurity, (int)purity);
                        v.Set(SettingDefs.ShowLiquidName, (int)name);
                        bool expected = !(vol == 0 && purity == PurityFormat.Off && name == LiquidNameMode.Off);
                        Eq(SettingDeps.IsEnabled(SettingDefs.ShowMachineWater, v.Get), expected, $"液體量 {vol}、純度 {purity}、名稱 {name}：顯示機器裡的液體 {(expected ? "能用" : "變灰")}");
                        Check(SettingDeps.IsEnabled(SettingDefs.ShowNoFilter, v.Get) && SettingDeps.IsEnabled(SettingDefs.ShowWaterVolume, v.Get) && SettingDeps.IsEnabled(SettingDefs.ShowWaterPurity, v.Get)
                            && SettingDeps.IsEnabled(SettingDefs.ShowLiquidName, v.Get),
                            $"液體量 {vol}、純度 {purity}、名稱 {name}：沒濾材、液體量、純度、液體名稱照樣能用");
                    }

            // 動物頁的飼料那行顯示（1.8.0）：「顯示飼料」是「全部」才能用；值保留不改
            foreach (FeedMode feed in Enum.GetValues(typeof(FeedMode)))
            {
                v = new SettingValues();
                v.Set(SettingDefs.ShowFeed, (int)feed);
                v.Set(SettingDefs.FeedLineShows, (int)FeedLineMode.Days);
                bool expected = feed == FeedMode.All;
                Eq(SettingDeps.IsEnabled(SettingDefs.FeedLineShows, v.Get), expected, $"顯示飼料＝{feed}：飼料那行顯示{(expected ? "能用" : "變灰")}");
                Eq(v.Get(SettingDefs.FeedLineShows), (int)FeedLineMode.Days, $"顯示飼料＝{feed}：值照留");
                Check(SettingDeps.IsEnabled(SettingDefs.ShowFeed, v.Get), $"顯示飼料＝{feed}：控制它的那列自己一律能用");
            }

            // 六組的條件都不成立（全部往「變灰」的方向設）時，灰的剛好是表上的那些；其他 63 − 15 個一律能用
            v = new SettingValues();
            v.Set(SettingDefs.ShowRatGenes, (int)RatGenesMode.Off);
            v.Set(SettingDefs.StatusIcons, (int)StatusIconMode.Off);
            v.Set(SettingDefs.AlwaysShowNames, 0);
            v.Set(SettingDefs.ShowWaterVolume, 0);
            v.Set(SettingDefs.ShowWaterPurity, (int)PurityFormat.Off);
            v.Set(SettingDefs.ShowLiquidName, (int)LiquidNameMode.Off);
            v.Set(SettingDefs.ShowFeed, (int)FeedMode.WarningOnly);
            // 掃描器頁的四格不變灰：管的設定都關了也一樣
            v.Set(SettingDefs.ShowDrugPurity, 0);
            v.Set(SettingDefs.MineralWarning, 0);
            v.Set(SettingDefs.RatGeneValue, (int)RatGeneValueMode.Average);
            Eq(Names(Disabled(v)), Names(new HashSet<string>(deps.Keys)),
                "每組的條件都不成立時：灰的剛好是決定 353、354、366 的 13 列加 1.8.0 的水分收集器裝滿才打勾、飼料那行顯示、1.14.0 的液體量單位、顯示水的等級（掃描器頁不變灰）");
            Eq(deps.Count, 17, "變灰的一共 17 列");
            // 使用者定了不改的：三個名稱開關都關、四個圖示開關都關、動物頁「顯示動物的狀態」關 → 沒有多出灰的
            v = new SettingValues();
            foreach (var d in new[] { SettingDefs.ShowContainerName, SettingDefs.ShowMachineName, SettingDefs.ShowItemName, SettingDefs.ShowWarningIcon, SettingDefs.ShowDoneIcon,
                SettingDefs.ShowTurboReadyIcon, SettingDefs.ShowAnimalStatus })
                v.Set(d, 0);
            v.Set(SettingDefs.ShowIdleIcon, (int)IdleIconMode.Off);
            Eq(Names(Disabled(v)), "IdleNamePosition,MoistureFarmFullOnly",
                "不改的那幾組（名稱開關、圖示開關都關、動物的狀態關）不多出灰的；水分收集器裝滿才打勾跟著完成圖示關掉變灰（1.8.0）");

            // 控制它的列和被控制的列在同一頁、控制的在上面（改了同一頁馬上看得到）；決定 366 搬到別頁的 3 列除外（在別頁的最上面）
            foreach (var kv in deps)
            {
                var dep = Def(kv.Key);
                var ctrl = Def(kv.Value);
                if (crossPage.Contains(kv.Key)) continue;
                Check(dep.Page == ctrl.Page && ctrl.Index < dep.Index, $"{kv.Key} 和控制它的 {kv.Value} 同一頁、{kv.Value} 在上面");
            }
            var machines = SettingDefs.All.Where(d => d.Page == SettingPage.Machines).Select(d => d.Key).ToList();
            var animals = SettingDefs.All.Where(d => d.Page == SettingPage.Animals).Select(d => d.Key).ToList();
            Check(machines.Count >= 2 && machines[0] == "ContainerIcons" && machines.IndexOf("ShowTurboReadyIcon") == machines.IndexOf("ShowReactor") + 1,
                "跨頁的兩列：在箱子上顯示機器圖示在機器頁第一列、渦輪增壓器就緒圖示在「顯示反應爐」下面");
            Check(animals.Count >= 1 && animals[0] == "AnimalContainerIcons", "跨頁的動物那列在動物頁第一列");
            Check(Def("ShowMachineWater").Page == Def("ShowWaterPurity").Page && Def("ShowWaterPurity").Index < Def("ShowMachineWater").Index, "顯示機器裡的液體也在顯示純度下面");

            // 值保留不改：變灰的列照樣存著玩家選的值，條件回來時照舊
            v = new SettingValues();
            v.Set(SettingDefs.RatGeneValue, (int)RatGeneValueMode.Best);
            v.Set(SettingDefs.ShowRatGenes, (int)RatGenesMode.Off);
            Check(!SettingDeps.IsEnabled(SettingDefs.RatGeneValue, v.Get) && v.Get(SettingDefs.RatGeneValue) == (int)RatGeneValueMode.Best, "變灰時值照留（最佳）");
            v.Set(SettingDefs.ShowRatGenes, (int)RatGenesMode.GenesOrNeutered);
            Check(SettingDeps.IsEnabled(SettingDefs.RatGeneValue, v.Get) && v.Get(SettingDefs.RatGeneValue) == (int)RatGeneValueMode.Best, "條件回來：能用、值還是最佳");
            Check(SettingDeps.IsEnabled(SettingDefs.RatGeneValue, null) && SettingDeps.IsEnabled(null, v.Get), "沒有讀值的函式或設定時當作能用（不擋）");
        }

        /// <summary>長文字換行搬到一般頁：位置、key 照舊、恢復預設跟著一般頁、9 種語言的字。</summary>
        static void WrapMovedToGeneral()
        {
            var general = SettingDefs.All.Where(d => d.Page == SettingPage.General).Select(d => d.Key).ToList();
            Eq(string.Join(",", general), "KeyMode,Prefix,TextSize,TextWeight,WrapLongNames,OneCellInfo,InfoBoxPosition,InfoBoxOpacity", "一般頁：按鍵模式、每行開頭的字、文字大小、文字粗細、長文字換行、顯示1×1物品的資訊（1.13.0）、資訊框位置（1.14.0）、資訊框不透明度");
            Eq(SettingDefs.All.Count(d => d.Page == SettingPage.Names), 7, "名稱頁剩 7 列（不用捲）");
            Eq(SettingDefs.WrapLongNames.Key, "WrapLongNames", "settings.json 的 key 照舊");
            Check(SettingDefs.WrapLongNames.IsToggle && SettingDefs.WrapLongNames.Default == 1, "照舊是開關、預設開");

            // 玩家的值留著：存的 false 照讀
            var raw = new Dictionary<string, string> { ["WrapLongNames"] = "false" };
            var problems = new List<string>();
            var v = SettingValues.Parse(raw, problems);
            Check(!v.On(SettingDefs.WrapLongNames) && problems.Count == 0, "存的 WrapLongNames＝false 照讀、不算讀不懂");
            Check(v.Entries().Any(e => e.key == "WrapLongNames" && e.name == "false"), "寫回時 key 照舊是 WrapLongNames");

            // 恢復預設跟著一般頁
            Eq(v.ResetPage(SettingPage.Names), 0, "恢復名稱頁不動長文字換行");
            Check(!v.On(SettingDefs.WrapLongNames), "恢復名稱頁後長文字換行照舊關著");
            Eq(v.ResetPage(SettingPage.General), 1, "恢復一般頁：長文字換行回到開");
            Check(v.On(SettingDefs.WrapLongNames), "恢復一般頁後長文字換行是開");

            // 字
            string locDir = Loc.LocalizationDir;
            var langs = new[] { "en", "zh", "zh-Hant", "ru", "de", "ja", "fr", "es", "pl" };
            var csvs = langs.ToDictionary(l => l, l => ReadCsv(Path.Combine(locDir, l + ".csv")));
            string enTip = "When on, names and long lines in the info box (such as DNA Data Disk traits and rat genes) that are wider than the item wrap onto more lines to stay within the item's width.\nWhen off, they extend past the item.";
            var finals = new (string lang, string name, string tip)[]
            {
                ("en", "Wrap long text", enTip),
                ("zh", "长文字换行", "打开时，比物品宽的名称和信息框里的长行（例如DNA数据盘的特性、老鼠的基因）会换行，宽度不超过物品。\n关掉时照样伸出物品外。"),
                ("zh-Hant", "長文字換行", "打開時，比物品寬的名稱和資訊框裡的長行（例如DNA資料碟的特性、老鼠的基因）會換行，寬度不超過物品。\n關掉時照樣伸出物品外。"),
            };
            foreach (var (lang, name, tip) in finals)
            {
                Eq(csvs[lang].TryGetValue("cfg_wrap_names", out var n) ? n : null, name, $"{lang} cfg_wrap_names 的定稿");
                Eq(csvs[lang].TryGetValue("cfg_wrap_names_tip", out var t) ? t : null, tip, $"{lang} cfg_wrap_names_tip 的定稿");
            }
            // 6 種語言翻好了（第 ⑤ 段由 AI 翻）：和英文不一樣、說明照英文分成打開時、關掉時兩行
            CheckTranslated(csvs, "cfg_wrap_names", "Wrap long text");
            CheckTranslated(csvs, "cfg_wrap_names_tip", enTip);
            // 原始檔裡是字面的 \n（一行一筆），讀進來才換成換行
            foreach (var l in langs)
            {
                var line = File.ReadAllLines(Path.Combine(locDir, l + ".csv")).FirstOrDefault(x => x.StartsWith("cfg_wrap_names_tip,", StringComparison.Ordinal));
                Check(line != null && line.Contains("\\n"), $"{l}.csv cfg_wrap_names_tip 一行、換行寫成字面的 \\n");
            }
        }

        /// <summary>滑桿縮短與捲軸留的空間：SettingsLayout 的純函式。</summary>
        static void SliderAndScrollbarWidths()
        {
            Eq((SettingsLayout.MinSliderWidth, SettingsLayout.ScrollbarGap, SettingsLayout.FallbackScrollbarWidth, SettingsLayout.FallbackRowInset), (104f, 16f, 27f, 10f),
                "滑桿最短 104、捲軸間距 16、捲軸的退路 27、左內縮的退路 10");

            // 一般情況：繁中量的控制項那一欄約 192、數字約 46（「100%」＋2）→ 滑桿 192 − 8 − 46 ＝ 138，那一欄不變
            var (col, slider) = SettingsLayout.SliderColumn(192f, 46f, 8f, true);
            Eq((col, slider), (192f, 138f), "一般情況：那一欄 192 不變、滑桿 138");
            Eq(slider + 8f + 46f, col, "滑桿＋間距＋數字剛好＝那一欄（數字的右緣對齊其他列的控制項）");
            // 剛好 104：不撐
            Eq(SettingsLayout.SliderColumn(158f, 46f, 8f, true), (158f, 104f), "那一欄 158：滑桿剛好 104，不撐");
            // 太窄：撐寬到 104 ＋ 8 ＋ 數字
            Eq(SettingsLayout.SliderColumn(120f, 46f, 8f, true), (158f, 104f), "那一欄 120 太窄：撐到 158、滑桿 104");
            Eq(SettingsLayout.SliderColumn(72f, 60f, 8f, true), (172f, 104f), "最窄的 72、數字 60（西文的「100 %」）：撐到 172");
            // 沒有滑桿列：照舊
            Eq(SettingsLayout.SliderColumn(120f, 0f, 8f, false), (120f, 0f), "沒有滑桿列：那一欄照舊、滑桿 0");

            // 列的寬：名稱＋8＋那一欄＋捲軸的空間（不再多數字那一截）
            Eq(SettingsLayout.RowsWidth(200f, 192f, 8f, 43f), 443f, "列的寬＝200＋8＋192＋43");
            Eq(SettingsLayout.RowsWidth(200f, 192f, 8f, 0f), 400f, "沒有捲動區時不留捲軸的空間");
            // 和決定 163 的寫法比：同樣的字，滑桿列以前是 名稱＋8＋192＋8＋46＋24＝478（繁中），現在 200＋8＋192＋43＝443（捲軸照實際的量、加 16）
            Check(SettingsLayout.RowsWidth(200f, 192f, 8f, SettingsLayout.ScrollbarRoom(27f, 10f, out _, out _)) < 200f + 8f + 192f + 8f + 46f + 24f, "比決定 163 的滑桿列窄");

            // 留的空間：捲軸量到的＋16＋左內縮量到的；量不到、不合理的那一項用退路（捲軸 27、左內縮 10）
            bool used, insetUsed;
            Eq(SettingsLayout.ScrollbarRoom(26.5f, 10f, out used, out insetUsed), 52.5f, "2026-11-29 重測的 prefab（捲軸量到 26.6）：捲軸 26.5＋16＋左內縮 10＝52.5");
            Check(used && insetUsed, "兩個都用量到的");
            // 列的右緣到捲軸左緣＝根物件寬－捲軸－（左內縮＋列寬）＝留的空間－捲軸－左內縮＝16（不管列多寬）
            float rowW = 200f + 8f + 192f, rootW = rowW + SettingsLayout.ScrollbarRoom(26.5f, 10f, out _, out _);
            Eq(rootW - 26.5f - (10f + rowW), 16f, "列的右緣到捲軸左緣剛好 16（第一版沒算左內縮，只隔約 6）");
            Eq(SettingsLayout.ScrollbarRoom(26.5f, 0f, out used, out insetUsed), 42.5f, "左內縮 0 是合理的：照用");
            Check(used && insetUsed, "左內縮 0 用量到的");
            Eq(SettingsLayout.ScrollbarRoom(80f, 40f, out used, out insetUsed), 136f, "捲軸 80、左內縮 40（上限）：照用");
            Check(used && insetUsed, "上限照用");
            foreach (var bad in new[] { -1f, 0f, 80.5f, 500f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                Eq(SettingsLayout.ScrollbarRoom(bad, 10f, out used, out _), 53f, $"捲軸量到 {bad}：用退路 27＋16＋10");
                Check(!used, $"捲軸量到 {bad} 不用量到的");
            }
            foreach (var bad in new[] { -1f, -0.5f, 40.5f, 500f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                Eq(SettingsLayout.ScrollbarRoom(26.5f, bad, out _, out insetUsed), 52.5f, $"左內縮量到 {bad}：用退路 26.5＋16＋10");
                Check(!insetUsed, $"左內縮量到 {bad} 不用量到的");
            }
        }

        /// <summary>碰 Unity 那一半只讀原始碼查：什麼時候刷新變灰、變灰的做法、量捲軸的時機、滑桿與列的寬照 SettingsLayout。</summary>
        static void WindowSource358()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Src(string name) => File.ReadAllText(Path.Combine(root, "mod", "src", name));
            string Code(string raw) => Regex.Replace(Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", ""), @"""(?:[^""\\\n]|\\.)*""", @"""""");
            string ui = Code(Src("SettingsUI.cs"));

            // 什麼時候刷新：換頁（打開、換語言重建都經過 SelectPage）、開關、下拉、子清單的一項與全選／全取消（1.13.0）、拖滑桿、恢復預設
            foreach (var sig in new[] { "static void SelectPage(", "static void ToggleClicked(", "static void ChoiceClicked(", "static void ListItemClicked(", "static void ListSetAll(", "static void SliderMoved(", "static void ResetClicked(" })
                Check(Body(ui, sig).Contains("RefreshEnabled("), $"{sig.Trim('(').Replace("static void ", "")} 之後刷新變灰");
            string open = Body(ui, "static void Open(");
            Check(open.Contains("SelectPage(Settings.WindowTab, save: false);") && Body(ui, "static void Rebuild(").Contains("Open();"), "打開、換語言重建都經過 SelectPage（刷新變灰）");
            string reset = Body(ui, "static void ResetClicked(");
            Check(reset.IndexOf("Settings.ResetPage(", StringComparison.Ordinal) < reset.IndexOf("RefreshEnabled(", StringComparison.Ordinal), "恢復預設：先恢復再刷新");
            string toggle = Body(ui, "static void ToggleClicked(");
            Check(toggle.IndexOf("Settings.Set(", StringComparison.Ordinal) < toggle.IndexOf("RefreshEnabled(", StringComparison.Ordinal), "開關：先改值再刷新");

            // 刷新只在狀態變了時動控制項、記 log（不每幀）
            string refresh = Body(ui, "static void RefreshEnabled(");
            Check(refresh.Contains("SettingDeps.IsEnabled(r.Def, GetValue)") && refresh.Contains("if (r.StateKnown && r.Enabled == on) continue;") && refresh.Contains("ApplyEnabled(r, on);")
                && refresh.Contains("ItemQuickInfoMod.DebugLog("), "RefreshEnabled：規則在 SettingDeps、狀態變了才套、除錯 log");
            Check(!Body(ui, "internal static void Tick(").Contains("RefreshEnabled("), "每幀不刷新變灰");

            // 變灰的做法：框架的 SetInteractable＋自己補的 CanvasGroup；名稱照樣接滑鼠（ⓘ）
            string apply = Body(ui, "static void ApplyEnabled(");
            // 順序要緊：框架的 SetInteractable(false) 會把同一個 CanvasGroup 的 blocksRaycasts 動到，後面的 Fade 照給的值設回來（審查提的）
            Check(apply.Contains("r.Control.SetInteractable(on);") && apply.Contains("Fade(r.Control.root, on, on);")
                && apply.IndexOf("r.Control.SetInteractable(on);", StringComparison.Ordinal) < apply.IndexOf("Fade(r.Control.root, on, on);", StringComparison.Ordinal),
                "開關、下拉、滑桿、勾選清單的按鈕：先 SetInteractable 再 Fade（半透明、不接滑鼠；1.13.0 起勾選清單照其他控制項）");
            Check(!apply.Contains("r.Flags") && apply.Contains("if (!on && _listRow == r) CloseList("), "勾選清單那一列變灰時收起它的子清單");
            Check(apply.Contains("Fade(r.Label.root, on, true);") && apply.Contains("Fade(r.Value.root, on, true);"), "名稱的字、滑桿的數字跟著變淡，名稱照樣接滑鼠（ⓘ）");
            string fade = Body(ui, "static void Fade(");
            Check(fade.Contains("cg.alpha = on ? 1f : DisabledAlpha;") && fade.Contains("cg.blocksRaycasts = on || blocksRaycasts;"), "Fade：變灰時 DisabledAlpha、能用時不透明且接滑鼠");
            Check(Src("SettingsUI.cs").Contains("const float DisabledAlpha = 0.45f;"), "變灰的不透明度和框架的 DISABLED_ALPHA（0.45）一樣");

            // 滑桿與列的寬照 SettingsLayout
            string layout = Body(ui, "static void Layout(");
            Check(layout.Contains("var (columnW, sliderW) = SettingsLayout.SliderColumn(controlW, valueW, Spacing, hasSlider);") && layout.Contains("r.Control.SetFixedWidth(sliderW);")
                && layout.Contains("r.Value.SetFixedWidth(valueW);"), "滑桿＝那一欄－間距－數字（SliderColumn）");
            Check(!layout.Contains("sliderRow") && !Regex.IsMatch(ui, @"\bScrollbarRoom\s*="), "沒有決定 163 的滑桿列加寬、沒有寫死的 ScrollbarRoom");
            // 量捲軸的時機：定寬之前先排一次版再量，每次打開都在同一個地方量（第一次打開和之後一樣）
            int rebuild = layout.IndexOf("LayoutRebuilder.ForceRebuildLayoutImmediate(_window.ContentRoot);", StringComparison.Ordinal);
            int measure = layout.IndexOf("measured = MeasureScrollbar();", StringComparison.Ordinal);
            int room = layout.IndexOf("_scrollbarRoom = SettingsLayout.ScrollbarRoom(measured, inset, out measuredUsed, out insetUsed);", StringComparison.Ordinal);
            Check(layout.Contains("inset = MeasureRowInset();") && layout.IndexOf("inset = MeasureRowInset();", StringComparison.Ordinal) < room, "Layout：定寬之前也量列的左內縮");
            string insetBody = Body(ui, "static float MeasureRowInset(");
            Check(insetBody.Contains("_scroll.content") && insetBody.Contains("_scrollRoot.InverseTransformPoint(") && insetBody.Contains("xMin - _scrollRoot.rect.xMin")
                && insetBody.Contains("catch (Exception e)"), "MeasureRowInset：根物件的左緣到 content 的左緣（本地座標）、出錯回 -1");
            int rows = layout.IndexOf("float rowsW = SettingsLayout.RowsWidth(labelW, controlW, Spacing, _scrollbarRoom);", StringComparison.Ordinal);
            Check(rebuild >= 0 && rebuild < measure && measure < room && room < rows, "Layout：先排一次版、量捲軸、算留的空間，再算列的寬");
            Check(layout.Contains("_scrollbarRoom = 0f;"), "沒有捲動區時不留捲軸的空間");
            string measureBody = Body(ui, "static float MeasureScrollbar(");
            Check(measureBody.Contains("_scroll.verticalScrollbar") && measureBody.Contains("GetWorldCorners(_corners)") && measureBody.Contains("_scrollRoot.InverseTransformPoint(")
                && measureBody.Contains("return _scrollRoot.rect.xMax - xMin;") && measureBody.Contains("catch (Exception e)"), "MeasureScrollbar：根物件的右緣到捲軸的左緣（本地座標）、出錯回 -1");
            Check(!Regex.IsMatch(measureBody, @"\?\.|\?\?"), "MeasureScrollbar 不用 ?. ??（Unity 物件的假 null）");
        }
    }
}
