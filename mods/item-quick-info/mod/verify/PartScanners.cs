using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// Workshop 玩家 1AS1 的兩個設定：
    /// - 掃描器頁的四格「要求有＜工具＞」：認掃描器（ScannerRules.KindOf，水質檢測試紙不算）、每格管的資訊（一樣資訊只歸一格管；
    ///   四種掃描器的 16 種擁有組合，預期值寫死）、勾了又沒有時的結果（純度那行、藥品純度、基因值的模式、礦物質警告兩格各管一半）、淨水器與蒸發器靠成分判斷的原因
    ///   不判斷（照會運作算，容器空、沒容器照常）、水分收集器的 ✓ 不改、設定（第 10 頁、順序、預設關、讀寫、恢復預設、AffectsSnapshot、不變灰）。
    /// - 「顯示液體量」三選一：舊的 true／false 的搬法、新裝的預設、三個選項在空容器、四捨五入成 0ml、一般容器、估計的字的行，機器裡的液體也一樣。
    /// - 9 種語言的新字（佔位符、填好的說明含資訊框實際的字、en／zh／zh-Hant 逐字照定稿），和碰 Unity 那一半的原始碼（正式程式真的叫 ScannerRules 的純函式、
    ///   勾著才問全店、三個建 ReadContext 的地方、擁有的掃法照電流轉換器、跳過鎖著的）。預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void PartScanners()
        {
            ScannerKinds();
            ScannerRuleTables();
            PurityLines();
            DrugPurityLines();
            GeneValueGate();
            MineralGate();
            CompositionReasons();
            ScannerSettings();
            ScannerNoGreyOut();
            VolumeSetting();
            VolumeLines();
            ScannerWords();
            ScannerSource();
        }

        static readonly ScannerSet[] AllOwned = Enumerable.Range(0, 16).Select(i => (ScannerSet)i).ToArray();

        /// <summary>identifier → 哪一種掃描器（遊戲登記的名稱）；試紙、其他工具、null 都不算。</summary>
        static void ScannerKinds()
        {
            Eq(ScannerRules.KindOf("aquascan"), ScannerSet.AquaScan, "aquascan：水質掃描器");
            Eq(ScannerRules.KindOf("chem_scanner"), ScannerSet.ChemScanner, "chem_scanner：成分光譜儀");
            Eq(ScannerRules.KindOf("gene_scanner"), ScannerSet.GeneScanner, "gene_scanner：基因掃描器");
            Eq(ScannerRules.KindOf("plant_analyser"), ScannerSet.PlantAnalyser, "plant_analyser：植物分析儀（英式拼法，照遊戲的 identifier）");
            foreach (var id in new[] { "water_test_strip", "magnifier", "xray_scanner", "plant_analyzer", "AquaScan", "", null })
                Eq(ScannerRules.KindOf(id), ScannerSet.None, $"「{id ?? "null"}」不算掃描器（試紙不算）");
            Eq((int)ScannerSet.All, 15, "四種的位元合起來是 15");
            Eq(AllOwned.Distinct().Count(), 16, "四種的擁有組合一共 16 種");
        }

        /// <summary>
        /// 每格管的資訊，預期值寫死：16 種擁有組合各寫一列「水質那格滿足、藥品那格滿足、基因那格滿足、植物那格滿足」
        /// （水質那格：水質掃描器或成分光譜儀；藥品：成分光譜儀；基因：基因掃描器；植物：植物分析儀），再組出各函式的預期。
        /// </summary>
        static void ScannerRuleTables()
        {
            // owned → (水質那格, 成分那格, 基因那格, 植物那格) 滿不滿足；手寫
            var table = new (ScannerSet owned, bool liquid, bool chem, bool gene, bool plant)[]
            {
                (ScannerSet.None, false, false, false, false),
                (ScannerSet.AquaScan, true, false, false, false),
                (ScannerSet.ChemScanner, true, true, false, false),
                (ScannerSet.AquaScan | ScannerSet.ChemScanner, true, true, false, false),
                (ScannerSet.GeneScanner, false, false, true, false),
                (ScannerSet.GeneScanner | ScannerSet.AquaScan, true, false, true, false),
                (ScannerSet.GeneScanner | ScannerSet.ChemScanner, true, true, true, false),
                (ScannerSet.GeneScanner | ScannerSet.AquaScan | ScannerSet.ChemScanner, true, true, true, false),
                (ScannerSet.PlantAnalyser, false, false, false, true),
                (ScannerSet.PlantAnalyser | ScannerSet.AquaScan, true, false, false, true),
                (ScannerSet.PlantAnalyser | ScannerSet.ChemScanner, true, true, false, true),
                (ScannerSet.PlantAnalyser | ScannerSet.AquaScan | ScannerSet.ChemScanner, true, true, false, true),
                (ScannerSet.PlantAnalyser | ScannerSet.GeneScanner, false, false, true, true),
                (ScannerSet.PlantAnalyser | ScannerSet.GeneScanner | ScannerSet.AquaScan, true, false, true, true),
                (ScannerSet.PlantAnalyser | ScannerSet.GeneScanner | ScannerSet.ChemScanner, true, true, true, true),
                (ScannerSet.All, true, true, true, true),
            };
            Eq(table.Select(t => t.owned).Distinct().Count(), 16, "表上 16 種擁有組合都有");
            foreach (var (o, liquid, chem, gene, plant) in table)
            {
                // 沒勾：不管擁有什麼都照舊
                Check(ScannerRules.CompositionKnown(false, o), $"擁有 {o}、要求有水質掃描器沒勾：成分看得到");
                Check(ScannerRules.DrugPurityShown(false, o), $"擁有 {o}、要求有成分光譜儀沒勾：藥品純度照舊");
                // 勾著
                Eq(ScannerRules.CompositionKnown(true, o), liquid, $"擁有 {o}、要求有水質掃描器：成分看得到嗎（成分光譜儀也算）");
                Eq(ScannerRules.DrugPurityShown(true, o), chem, $"擁有 {o}、要求有成分光譜儀：藥品純度");
                foreach (RatGeneValueMode mode in Enum.GetValues(typeof(RatGeneValueMode)))
                {
                    Eq(ScannerRules.GeneValue(mode, false, o), mode, $"擁有 {o}、要求有基因掃描器沒勾：{mode} 照設定");
                    var want = mode == RatGeneValueMode.Average || gene ? mode : RatGeneValueMode.Average;
                    Eq(ScannerRules.GeneValue(mode, true, o), want, $"擁有 {o}、要求有基因掃描器：{mode} → {want}");
                }
                // 礦物質（兩格各管一半）：警告關著一律不作用；開著時看兩格
                foreach (bool requirePlant in new[] { false, true })
                    foreach (bool requireAqua in new[] { false, true })
                    {
                        Check(!ScannerRules.MineralShown(false, requirePlant, requireAqua, o), $"擁有 {o}、礦物質警告關：不作用");
                        bool want = (!requirePlant || plant) && (!requireAqua || liquid);
                        Eq(ScannerRules.MineralShown(true, requirePlant, requireAqua, o), want, $"擁有 {o}、要求植物 {requirePlant}、要求水質 {requireAqua}：礦物質警告");
                    }
            }
            // 決定 636 舉的幾個例子
            Check(ScannerRules.MineralShown(true, true, false, ScannerSet.PlantAnalyser), "只勾植物分析儀那格、只有植物分析儀：顯示");
            Check(!ScannerRules.MineralShown(true, true, true, ScannerSet.PlantAnalyser), "兩格都勾、只有植物分析儀：不顯示");
            Check(ScannerRules.MineralShown(true, true, true, ScannerSet.PlantAnalyser | ScannerSet.ChemScanner), "兩格都勾、植物分析儀＋成分光譜儀：顯示");
            Check(ScannerRules.MineralShown(true, false, true, ScannerSet.ChemScanner), "只勾水質那格、有成分光譜儀：顯示（植物那半不歸水質那格管）");
            Check(ScannerRules.CompositionKnown(false, ScannerSet.None) && ScannerRules.DrugPurityShown(false, ScannerSet.None),
                "只勾成分光譜儀那格時液體不歸它管：水質那格沒勾，成分照樣看得到");
            // 要不要問全店
            foreach (RatGeneValueMode mode in Enum.GetValues(typeof(RatGeneValueMode)))
            {
                Check(!ScannerRules.GeneValueAsks(mode, false), $"{mode}、沒勾：不問");
                Eq(ScannerRules.GeneValueAsks(mode, true), mode != RatGeneValueMode.Average, $"{mode}、勾著：{(mode == RatGeneValueMode.Average ? "平均不問" : "要問")}");
            }
        }

        /// <summary>
        /// 純度那行：WaterInfo.PurityHidden 時不寫純度、不寫「?」，液量那行照舊；單獨的容器與機器裡的液體都是。
        /// PurityHidden 由 ItemReader.HidePurity 照 ScannerRules.CompositionKnown 填（ScannerSource 查原始碼）。
        /// </summary>
        static void PurityLines()
        {
            foreach (bool hidden in new[] { false, true })
                foreach (PurityFormat fmt in Enum.GetValues(typeof(PurityFormat)))
                {
                    var w = Water(250000, 7000, cap: 250000);
                    w.PurityHidden = hidden;
                    string want = fmt == PurityFormat.Off || hidden ? "250ml"
                        : fmt == PurityFormat.Whole ? "70% / 250ml" : fmt == PurityFormat.OneDecimal ? "70.0% / 250ml" : "70.00% / 250ml";
                    Eq(Join(Rules.WaterLines(EnL, w, new Display { WaterPurity = fmt, LiquidName = LiquidNameMode.Off })), want, $"液體容器：藏純度 {hidden}、{fmt}");
                    var m = new MachineInfo { Water = w, Power = PowerKind.Battery, Energy = 50 };
                    Eq(Join(Rules.MachineLines(EnL, m, new Display { WaterPurity = fmt, LiquidName = LiquidNameMode.Off })), want + " / 50kJ", $"機器裡的液體：藏純度 {hidden}、{fmt}");
                }
            var h = Water(250000, 7000, cap: 250000);
            h.PurityHidden = true;
            Check(!Join(Rules.WaterLines(EnL, h, new Display { LiquidName = LiquidNameMode.Off })).Contains('?'), "不寫 ?（1.3.0 的「質 ?」不用）");
            Eq(Join(Rules.WaterLines(EnL, h, new Display { WaterVolume = WaterVolumeMode.Off, LiquidName = LiquidNameMode.Off })), "", "沒有掃描器、液量也不顯示：沒有液體那兩行");
            var hiddenEmpty = Water(0, 0, cap: 250000);
            hiddenEmpty.PurityHidden = true;
            Eq(Join(Rules.WaterLines(EnL, hiddenEmpty, new Display { LiquidName = LiquidNameMode.Off })), "0ml", "空的照舊只寫液量");
            Check(!new WaterInfo().PurityHidden, "WaterInfo 預設不藏（沒勾的玩家照舊）");
            Eq(Join(Rules.WaterLines(HantL, h, new Display { LiquidName = LiquidNameMode.Off }, new FilterInfo())), "沒濾材 / 250ml", "水罐沒裝濾材：濾材那行照舊，純度不寫");
        }

        /// <summary>藥品純度：判斷在 ItemReader.ReadExtras（ScannerRules.DrugPurityShown 不成立時不填 HasDrugPurity），Rules.ExtraLines 照舊。</summary>
        static void DrugPurityLines()
        {
            foreach (bool has in new[] { false, true })
                foreach (bool on in new[] { false, true })
                {
                    var x = new ItemExtras { HasDrugPurity = has, DrugPurity = 88.7 };
                    Eq(string.Join(" / ", Rules.ExtraLines(EnL, x, new Display { DrugPurity = on }).Select(l => l.Text)), has && on ? "88%" : "", $"藥品純度：讀到 {has}、開關 {on}");
                }
            Check(!new Display().RequireChemScanner && !new Display().RequireGeneScanner, "Display 預設不勾");
            Check(!Display.AllOff().RequireChemScanner && !Display.AllOff().RequireGeneScanner, "全關的一份也不勾（只畫圖示的那一輪用不到）");
        }

        /// <summary>
        /// 基因那行：要求有基因掃描器勾著又沒有時，最佳、最差改用平均；平均本來就不受影響；沒勾或有基因掃描器時照設定。顏色照實際寫的那個值。
        /// </summary>
        static void GeneValueGate()
        {
            var g = new RatGenes();
            // 兩份等位值不一樣，三種值寫出來的字都不同：長 1.2／0.8、仔 4／2、免 40／20
            float[] a = { 1.2f, 4f, 40f, 110f, 1.1f, 60f, 55f }, b = { 0.8f, 2f, 20f, 90f, 0.9f, 70f, 45f };
            for (int i = 0; i < RatRules.GeneCount; i++) { g.A[i] = a[i]; g.B[i] = b[i]; }
            var f = new RatFacts { Owned = true, Health = 100, MaxHealth = 100 };
            // 長仔免三項的字（加成前；預設勾長、仔、免）：平均 長1 仔3 免30、最佳 長1.2 仔4 免40、最差 長0.8 仔2 免20
            const string Avg = "長1 仔3 免30", Best = "長1.2 仔4 免40", Worst = "長0.8 仔2 免20";
            string Plain(string rich) => Regex.Replace(rich, "<[^>]+>", "");
            foreach (var (mode, needs, owned, want) in new (RatGeneValueMode, bool, ScannerSet, string)[]
            {
                (RatGeneValueMode.Average, false, ScannerSet.None, Avg), (RatGeneValueMode.Average, true, ScannerSet.None, Avg), (RatGeneValueMode.Average, true, ScannerSet.All, Avg),
                (RatGeneValueMode.Best, false, ScannerSet.None, Best), (RatGeneValueMode.Best, true, ScannerSet.None, Avg), (RatGeneValueMode.Best, true, ScannerSet.GeneScanner, Best),
                (RatGeneValueMode.Best, true, ScannerSet.AquaScan | ScannerSet.ChemScanner | ScannerSet.PlantAnalyser, Avg),
                (RatGeneValueMode.Worst, false, ScannerSet.None, Worst), (RatGeneValueMode.Worst, true, ScannerSet.None, Avg), (RatGeneValueMode.Worst, true, ScannerSet.GeneScanner, Worst),
            })
            {
                var d = new Display { AnimalSex = false, AnimalAge = false, RatWeight = false, AnimalStatus = false, AnimalHealth = false,
                    RatGenes = RatGenesMode.GenesOrNeutered, RatGeneValue = mode, RequireGeneScanner = needs };
                var lines = RatRules.Lines(HantL, f, RatStatus.None, null, null, d, g, null, owned);
                Eq(lines.Count, 1, $"只有基因那行：{mode}、勾選 {needs}、擁有 {owned}");
                Eq(Plain(lines.Single().Text), want, $"基因那行：{mode}、勾選 {needs}、擁有 {owned}");
            }
            // 沒給 owned（舊的呼叫）等於全部都有：照設定
            var best = new Display { RatGenes = RatGenesMode.GenesOrNeutered, RatGeneValue = RatGeneValueMode.Best, RequireGeneScanner = true,
                AnimalSex = false, AnimalAge = false, RatWeight = false, AnimalStatus = false, AnimalHealth = false };
            Eq(Plain(RatRules.Lines(HantL, f, RatStatus.None, null, null, best, g, null).Single().Text), Best, "沒給 owned：當作有（舊的呼叫照設定）");
            var neutered = new RatFacts { Owned = true, Health = 100, MaxHealth = 100, Neutered = true };
            Eq(RatRules.Lines(HantL, neutered, RatStatus.None, null, null, best, g, "絕育", ScannerSet.None).Single().Text, "絕育", "絕育的：照舊寫絕育");
        }

        /// <summary>礦物質警告：不作用時 MachineRules 不讀（MineralCheck 是預設值），沒有那行、沒有 ⚠；作用時照舊。MachineRules 的讀法在 ScannerSource 查。</summary>
        static void MineralGate()
        {
            var none = default(MineralCheck);
            Eq(none.Result, MineralLevel.Ok, "沒讀的礦物質：Ok（不畫 ⚠）");
            Eq(Rules.MineralText(HantL, none.Result), null, "沒讀的礦物質：沒有那行");
            var info = new MachineInfo();
            MachineLogic.Judge(info, MachineKind.Hydroponic, new MachineFacts { HasSeed = true, EnoughWater = true, Mineral = none.Result }, true, false, false);
            Check(info.Status.IsEmpty, "礦物質不作用、其他都正常：水耕機沒有圖示");
            var lowInfo = new MachineInfo();
            MachineLogic.Judge(lowInfo, MachineKind.Hydroponic, new MachineFacts { HasSeed = true, EnoughWater = true, Mineral = MineralLevel.Low }, true, false, false);
            Eq(lowInfo.Status.Icon, Warn, "礦物質作用、太少：⚠（照舊）");
        }

        /// <summary>
        /// 淨水器、蒸發器靠成分判斷的原因：掃描器頁「要求有水質掃描器」勾著又沒有時成分看不到（CompositionUnknown），時容器不空之後不判斷（已淨化完、沒有水的缺水、沒有會蒸發的缺水），
        /// 照會運作算：沒有原因、沒有 💤 ✓，今晚照扣電。容器空了的缺水、沒容器照常；看得到時和以前一樣。水分收集器的 ✓ 不改。
        /// </summary>
        static void CompositionReasons()
        {
            var P = MachineKind.Purifier;
            var E = MachineKind.Evaporator;
            var M = MachineKind.MoistureFarm;
            // (說明, 種類, 事實（不含 CompositionUnknown）, 看得到時的原因, 看得到時的圖示, 看得到時的 ✓)
            var cases = new (string what, MachineKind kind, MachineFacts f, Reason reason, StatusIcon icon, bool done)[]
            {
                ("淨水器已淨化完", P, new MachineFacts { HasContainer = true, ContainerTotal = 4000000, ContainerWater = 3990000, PurifierCap = 9901, PurifierRemovable = 10000 },
                    Reason.MaxPurity, Idle, true),
                ("淨水器能去掉的雜質是 0", P, new MachineFacts { HasContainer = true, ContainerTotal = 4000000, ContainerWater = 3000000, PurifierCap = 9901, PurifierRemovable = 0 },
                    Reason.MaxPurity, Idle, true),
                ("淨水器容器不空但沒有水", P, new MachineFacts { HasContainer = true, ContainerTotal = 1000000, ContainerWater = 0, PurifierCap = 9901, PurifierRemovable = 1000000 },
                    Reason.NoWater, Idle, false),
                ("淨水器淨化中", P, new MachineFacts { HasContainer = true, ContainerTotal = 4000000, ContainerWater = 3920000, PurifierCap = 9901, PurifierRemovable = 80000 },
                    Reason.None, NoIcon, false),
                ("蒸餾器容器不空但沒有會蒸發的液體", E, new MachineFacts { HasContainer = true, ContainerTotal = 100 }, Reason.NoWater, Idle, true),
                ("蒸餾器蒸發中", E, new MachineFacts { HasContainer = true, ContainerTotal = 100, Evaporable = true }, Reason.None, NoIcon, false),
            };
            foreach (var (what, kind, f, reason, icon, done) in cases)
            {
                var seen = new MachineInfo();
                MachineLogic.Judge(seen, kind, f, true, false, false);
                Eq(seen.Reason, reason, $"{what}、看得到成分：原因照舊");
                Check(seen.Status.Icon == icon && seen.Status.Done == done, $"{what}、看得到成分：圖示照舊（{seen.Status}）");
                f.CompositionUnknown = true;
                var unknown = new MachineInfo();
                MachineLogic.Judge(unknown, kind, f, true, false, false);
                Eq(unknown.Reason, Reason.None, $"{what}、看不到成分：不判斷，照會運作算");
                Check(unknown.Status.IsEmpty, $"{what}、看不到成分：沒有 💤 ✓（{unknown.Status}）");
                Eq(Rules.TonightDraw(true, unknown.Reason, false, 4), 4, $"{what}、看不到成分：今晚的電力收支照算它的耗電");
                var lacking = new MachineInfo { Insufficient = true };
                MachineLogic.Judge(lacking, kind, f, true, false, false);
                Eq(lacking.Reason, Reason.NoPower, $"{what}、看不到成分、電不夠：缺電（照會運作的機器）");
                Eq(lacking.Status.Icon, Warn, $"{what}、看不到成分、電不夠：⚠");
            }
            // 容器空了、沒容器：照常（液量本來就看得到）
            foreach (var kind in new[] { P, E })
            {
                var empty = new MachineInfo();
                MachineLogic.Judge(empty, kind, new MachineFacts { HasContainer = true, ContainerTotal = 0, CompositionUnknown = true }, true, false, false);
                Eq(empty.Reason, Reason.NoWater, $"{kind}：容器空了照常缺水（看不到成分也一樣）");
                Eq(empty.Status.Icon, Idle, $"{kind}：容器空了照常 💤");
                Eq(empty.Status.Done, kind == E, $"{kind}：容器空了的 ✓ 照舊（蒸餾器有、淨水器沒有）");
                var noBottle = new MachineInfo();
                MachineLogic.Judge(noBottle, kind, new MachineFacts { CompositionUnknown = true }, true, false, false);
                Eq(noBottle.Reason, Reason.NoContainer, $"{kind}：沒容器照常");
            }
            // 水分收集器：✓ 看容器裡的水，CompositionUnknown 不影響
            foreach (bool unknown in new[] { false, true })
            {
                var only = new MachineInfo();
                MachineLogic.Judge(only, M, new MachineFacts { HasContainer = true, FreeCapacity = 5, ContainerTotal = 1000, ContainerWater = 0, CompositionUnknown = unknown }, true, false, false);
                Check(only.Status.IsEmpty, $"水分收集器只有別種液體（看不到成分 {unknown}）：照舊不打勾");
                var water = new MachineInfo();
                MachineLogic.Judge(water, M, new MachineFacts { HasContainer = true, FreeCapacity = 5, ContainerTotal = 1000, ContainerWater = 1000, CompositionUnknown = unknown }, true, false, false);
                Check(water.Status.Done, $"水分收集器容器裡有水（看不到成分 {unknown}）：照舊 ✓");
            }
            Check(!new MachineFacts().CompositionUnknown, "MachineFacts 預設看得到（沒勾的玩家照舊）");
            // 其他機器不看它
            var furnace = new MachineInfo();
            MachineLogic.Judge(furnace, MachineKind.Furnace, new MachineFacts { CompositionUnknown = true }, true, false, false);
            Eq(furnace.Reason, Reason.NoInput, "熔爐不看成分：照舊缺料");
        }

        /// <summary>
        /// 掃描器頁：第 10 頁、最後一頁，四格的順序、key、開關、預設關、讀寫、壞值、舊 ModConfig、恢復預設只動這一頁、
        /// AffectsSnapshot（水質掃描器、植物分析儀那兩格會改快照存的機器狀態，另外兩格只管字）、分頁名稱。
        /// </summary>
        static void ScannerSettings()
        {
            Eq((int)SettingPage.Scanners, 10, "掃描器頁是第 10 頁（從 0 數；1.11.0 第二段起排在槍械頁後面）");
            Eq(SettingDefs.PageCount, 11, "11 個分頁");
            var page = SettingDefs.All.Where(d => d.Page == SettingPage.Scanners).ToList();
            Eq(string.Join(",", page.Select(d => d.Key)), "RequireAquaScan,RequireChemScanner,RequireGeneScanner,RequirePlantAnalyser", "四格的順序與 key");
            Eq(page[0].Index, SettingDefs.ShowGunModEffects.Index + 1, "接在槍械頁最後一列後面（1.11.0 第二段）");
            Eq(page[3].Index, SettingDefs.All.Count - 1, "掃描器頁是最後一頁");
            Eq(SettingDefs.All.Count, 92, "設定 92 個（1.12.0 加顯示液體名稱，第二段加顯示違禁品等級、顯示密碼解序器晶片種類；1.13.0 加顯示槍械口徑，第二段加顯示1×1物品的資訊、顯示哪些模組效果；加文字粗細；1.14.0 加液體量單位、電量單位；1.14.0 第 3 段加資訊框位置；1.14.0 第 4 段加顯示水的等級、模組的字；加物品頁的顯示釀酒前的狀態）");
            var snapshot = new Dictionary<string, bool> { ["RequireAquaScan"] = true, ["RequireChemScanner"] = false, ["RequireGeneScanner"] = false, ["RequirePlantAnalyser"] = true };
            foreach (var d in page)
            {
                string key = d.Key;
                Check(d.IsToggle && d.Default == 0, $"{key}：開關、預設關");
                Eq(SettingDefs.AffectsSnapshot(d), snapshot[key], $"{key} {(snapshot[key] ? "會" : "不會")}改全店快照存的機器狀態");
                var problems = new List<string>();
                Check(!SettingValues.Parse(new Dictionary<string, string> { ["KeyMode"] = "Hold" }, problems).On(d) && problems.Count == 0, $"{key}：舊的 settings.json 沒有這個 key，讀成關、不算問題");
                Check(SettingValues.Parse(new Dictionary<string, string> { [key] = "true" }, problems).On(d) && problems.Count == 0, $"{key}：讀 true");
                var bad = SettingValues.Parse(new Dictionary<string, string> { [key] = "maybe" }, problems);
                Check(!bad.On(d) && problems.Count == 1 && problems[0] == key + "＝maybe", $"{key}：壞值退回預設（關）、記一行");
                Check(!SettingValues.FromOldConfig(new Dictionary<string, string> { ["ShowUseCount"] = "false" }, new List<string>(), new List<string>()).On(d),
                    $"{key}：1.3.0 以前的 ModConfig 沒有這個 key，關");
                var v = new SettingValues();
                v.Set(d, 1);
                Eq(v.Entries().First(e => e.key == key).name, "true", $"{key}：寫出 true");
                foreach (SettingPage p in Enum.GetValues(typeof(SettingPage)))
                    if (p != SettingPage.Scanners) v.ResetPage(p);
                Check(v.On(d), $"{key}：恢復別頁不動它");
                Eq(v.ResetPage(SettingPage.Scanners), 1, $"{key}：恢復掃描器頁，只改了它");
                Check(!v.On(d), $"{key}：恢復後關");
            }
            // 決定 627 的四格拿掉了（還沒發布，不搬設定）
            foreach (var gone in new[] { "PurityNeedsScanner", "DrugPurityNeedsScanner", "GeneValueNeedsScanner", "MineralNeedsScanner" })
                Check(SettingDefs.All.All(d => d.Key != gone), $"{gone} 拿掉了");
            foreach (var (lang, tab) in new[] { (Lang.En, "Scanners"), (Lang.ZhHans, "扫描仪"), (Lang.ZhHant, "掃描器") })
            {
                Loc.Use(lang);
                Eq(SettingDefs.PageLabel(SettingPage.Scanners), tab, $"{lang} 掃描器頁的名稱");
            }
            Loc.Use(Lang.En);
            Check(!SettingDefs.AffectsSnapshot(SettingDefs.ShowWaterVolume), "顯示液體量只管資訊框的字，不改快照");
        }

        /// <summary>
        /// 掃描器頁不變灰（不跟其他頁的設定連動）：各種設定組合下四格都能用。另外「顯示機器裡的液體」的變灰照液量三選一（Off 是 0）。
        /// </summary>
        static void ScannerNoGreyOut()
        {
            var page = SettingDefs.All.Where(d => d.Page == SettingPage.Scanners).ToList();
            var combos = new List<SettingValues> { new SettingValues() };
            var off = new SettingValues();
            off.Set(SettingDefs.StatusIcons, (int)StatusIconMode.Off);
            off.Set(SettingDefs.ShowWaterPurity, (int)PurityFormat.Off);
            off.Set(SettingDefs.ShowWaterVolume, (int)WaterVolumeMode.Off);
            off.Set(SettingDefs.ShowDrugPurity, 0);
            off.Set(SettingDefs.MineralWarning, 0);
            off.Set(SettingDefs.ShowRatGenes, (int)RatGenesMode.Off);
            off.Set(SettingDefs.RatGeneValue, (int)RatGeneValueMode.Average);
            off.Set(SettingDefs.ShowMachineWater, 0);
            combos.Add(off);
            var allOn = new SettingValues();
            foreach (var d in page) allOn.Set(d, 1);
            combos.Add(allOn);
            for (int i = 0; i < combos.Count; i++)
                foreach (var d in page)
                    Check(SettingDeps.IsEnabled(d, combos[i].Get), $"組合 {i}：{d.Key} 不變灰");
            // 掃描器頁的勾選也不讓別頁的列變灰
            Eq(SettingDefs.All.Where(d => !SettingDeps.IsEnabled(d, allOn.Get)).Select(d => d.Key).OrderBy(x => x, StringComparer.Ordinal).Aggregate("", (x, y) => x + y + ","),
                "IdleNamePosition,", "四格都勾：變灰的照舊只有名稱位置（未顯示時）");
            foreach (WaterVolumeMode vol in Enum.GetValues(typeof(WaterVolumeMode)))
            {
                var v = new SettingValues();
                v.Set(SettingDefs.ShowWaterVolume, (int)vol);
                v.Set(SettingDefs.ShowWaterPurity, (int)PurityFormat.Off);
                v.Set(SettingDefs.ShowLiquidName, (int)LiquidNameMode.Off); // 1.12.0：液體名稱也不顯示時才看液量
                Eq(SettingDeps.IsEnabled(SettingDefs.ShowMachineWater, v.Get), vol != WaterVolumeMode.Off, $"液量＝{vol}、純度與液體名稱不顯示：顯示機器裡的液體{(vol != WaterVolumeMode.Off ? "能用" : "變灰")}");
            }
            Eq((int)WaterVolumeMode.Off, 0, "WaterVolumeMode.Off 是 0");
        }

        /// <summary>「顯示液體量」三選一：選項、預設、舊的 true／false 的搬法、名稱、壞值、舊 ModConfig、寫出讀回、恢復液體頁。</summary>
        static void VolumeSetting()
        {
            var d = SettingDefs.ShowWaterVolume;
            Check(d.IsChoice && d.Key == "ShowWaterVolume" && d.Page == SettingPage.Water, "顯示液體量：下拉、key 照舊、液體頁");
            Eq(string.Join(",", d.Choices), "Off,ExceptEmpty,Always", "選項存的名稱與順序：不顯示／空容器除外／一直顯示");
            Eq(d.NameOf(d.Default), "Always", "新裝的預設：一直顯示");
            Eq(d.Index, 15, "液體頁第一列（1.13.0 第二段、.14.0 的資訊框位置各在一般頁加了一列，往後三格）");
            Eq(new Display().WaterVolume, WaterVolumeMode.Always, "Display 的預設：一直顯示");
            Eq(Display.AllOff().WaterVolume, WaterVolumeMode.Off, "全關的一份：不顯示");
            var problems = new List<string>();
            foreach (var (raw, want) in new[] { ("true", WaterVolumeMode.Always), ("false", WaterVolumeMode.Off), (" TRUE ", WaterVolumeMode.Always), ("False", WaterVolumeMode.Off),
                ("Off", WaterVolumeMode.Off), ("exceptempty", WaterVolumeMode.ExceptEmpty), ("Always", WaterVolumeMode.Always) })
            {
                problems.Clear();
                Eq((WaterVolumeMode)SettingValues.Parse(new Dictionary<string, string> { ["ShowWaterVolume"] = raw }, problems).Get(d), want, $"讀「{raw}」");
                Eq(problems.Count, 0, $"讀「{raw}」不算問題");
            }
            problems.Clear();
            Eq((WaterVolumeMode)SettingValues.Parse(new Dictionary<string, string> { ["KeyMode"] = "Hold" }, problems).Get(d), WaterVolumeMode.Always, "沒有這個 key：一直顯示");
            var bad = SettingValues.Parse(new Dictionary<string, string> { ["ShowWaterVolume"] = "1" }, problems);
            Check((WaterVolumeMode)bad.Get(d) == WaterVolumeMode.Always && problems.Count == 1 && problems[0] == "ShowWaterVolume＝1", "數字不收：退回預設、記一行");
            Check(d.IsOldToggleValue("false") && d.IsOldToggleValue(" true ") && !d.IsOldToggleValue("Off"), "以前存的 true／false 認得出是舊值");
            foreach (var (raw, want, name) in new[] { ("true", WaterVolumeMode.Always, "Always"), ("false", WaterVolumeMode.Off, "Off") })
            {
                var notes = new List<string>();
                var old = SettingValues.FromOldConfig(new Dictionary<string, string> { ["ShowWaterVolume"] = raw }, new List<string>(), notes);
                Eq((WaterVolumeMode)old.Get(d), want, $"1.3.0 以前的 ModConfig 存 {raw}：搬成 {want}");
                Check(notes.Contains($"顯示液體量的舊值 {raw} 轉成 {name}（改成三選一）"), $"搬 {raw} 記一行：{string.Join("｜", notes)}");
            }
            var v = new SettingValues();
            v.Set(d, (int)WaterVolumeMode.ExceptEmpty);
            var written = v.Entries().ToDictionary(e => e.key, e => e.name);
            Eq(written["ShowWaterVolume"], "ExceptEmpty", "寫出選項的名稱");
            Eq((WaterVolumeMode)SettingValues.Parse(written, problems).Get(d), WaterVolumeMode.ExceptEmpty, "寫出讀回一樣");
            Eq(v.ResetPage(SettingPage.Water), 1, "恢復液體頁：回到一直顯示");
            Eq((WaterVolumeMode)v.Get(d), WaterVolumeMode.Always, "恢復後一直顯示");
        }

        /// <summary>
        /// 三個選項的液量那行：空（每種液體都是 0、總量 0 µl）、只剩一點點（四捨五入寫 0ml）、一般容器、估計的字、容量不到 1 ml 的滴管；
        /// 單獨的容器與機器裡的液體都一樣；機器的缺水照舊。
        /// </summary>
        static void VolumeLines()
        {
            foreach (var (ul, mode, want) in new (int, WaterVolumeMode, bool)[]
            {
                (0, WaterVolumeMode.Off, false), (0, WaterVolumeMode.ExceptEmpty, false), (0, WaterVolumeMode.Always, true),
                (1, WaterVolumeMode.Off, false), (1, WaterVolumeMode.ExceptEmpty, true), (1, WaterVolumeMode.Always, true),
                (499, WaterVolumeMode.ExceptEmpty, true), (250000, WaterVolumeMode.ExceptEmpty, true), (250000, WaterVolumeMode.Off, false),
                (-5, WaterVolumeMode.ExceptEmpty, false), (-5, WaterVolumeMode.Always, true),
            })
                Eq(Rules.WritesVolume(mode, ul), want, $"WritesVolume({mode}, {ul} µl)");
            string Lines(WaterInfo w, WaterVolumeMode mode, PurityFormat fmt = PurityFormat.OneDecimal) =>
                Join(Rules.WaterLines(EnL, w, new Display { WaterVolume = mode, WaterPurity = fmt, LiquidName = LiquidNameMode.Off }));
            var empty = Water(0, 0, cap: 250000);
            var tiny = Water(1, 10000, cap: 250000);
            var normal = Water(250000, 7000, cap: 250000);
            Eq(Lines(empty, WaterVolumeMode.Always), "0ml", "一直顯示、空的：0ml");
            Eq(Lines(empty, WaterVolumeMode.ExceptEmpty), "", "空容器除外、空的：沒有資訊框的行");
            Eq(Lines(empty, WaterVolumeMode.Off), "", "不顯示、空的：沒有");
            Eq(Lines(tiny, WaterVolumeMode.ExceptEmpty), "100% / 0ml", "空容器除外、只剩一點點（1 µl）：照寫 0ml，有這行就表示有液體");
            Eq(Lines(tiny, WaterVolumeMode.Always), "100% / 0ml", "一直顯示、只剩一點點：照寫");
            Eq(Lines(normal, WaterVolumeMode.ExceptEmpty), "70.0% / 250ml", "空容器除外、一般容器：照寫");
            Eq(Lines(normal, WaterVolumeMode.Always), "70.0% / 250ml", "一直顯示、一般容器");
            Eq(Lines(normal, WaterVolumeMode.Off), "70.0%", "不顯示：只剩純度");
            Eq(Lines(empty, WaterVolumeMode.ExceptEmpty, PurityFormat.Off), "", "空容器除外、純度關、空的：什麼都沒有");
            // 估計的字（沒有刻度）：空的照樣不寫
            var estEmpty = Water(0, 0, exact: false, cap: 250000);
            Eq(Lines(estEmpty, WaterVolumeMode.Always), "Empty", "一直顯示、估計、空的：照寫估計的字");
            Eq(Lines(estEmpty, WaterVolumeMode.ExceptEmpty), "", "空容器除外、估計、空的：不寫");
            Eq(Lines(Water(1, 10000, exact: false, cap: 250000), WaterVolumeMode.ExceptEmpty), "100% / Almost empty", "空容器除外、估計、一點點：照寫");
            // 容量不到 1 ml 的滴管（101-Rev2）：空的 0.00ml 也照三選一
            Eq(Lines(Water(0, 0, cap: 100), WaterVolumeMode.Always), "0.00ml", "滴管空的、一直顯示：0.00ml");
            Eq(Lines(Water(0, 0, cap: 100), WaterVolumeMode.ExceptEmpty), "", "滴管空的、空容器除外：不寫");
            Eq(Lines(Water(4, 10000, cap: 100), WaterVolumeMode.ExceptEmpty), "100% / 0.00ml", "滴管 4 µl、空容器除外：照寫 0.00ml");
            // 水罐：濾材那行照舊（空瓶的名稱也關時沒有資訊框，水罐照樣有濾材那行）
            Eq(Join(Rules.WaterLines(HantL, empty, new Display { WaterVolume = WaterVolumeMode.ExceptEmpty, LiquidName = LiquidNameMode.Off }, new FilterInfo())), "沒濾材", "水罐空的、空容器除外：只剩濾材那行");
            // 機器裡的液體也照它；機器的缺水照舊
            var purifier = new MachineInfo { Water = Water(0, 0, cap: 250000), Reason = Reason.NoWater, Power = PowerKind.Battery, Energy = 50 };
            Eq(Join(Rules.MachineLines(HantL, purifier, new Display { WaterVolume = WaterVolumeMode.ExceptEmpty, LiquidName = LiquidNameMode.Off })), "缺水 / 50kJ", "機器的容器空了、空容器除外：不寫 0ml，照樣寫缺水");
            Eq(Join(Rules.MachineLines(HantL, purifier, new Display { LiquidName = LiquidNameMode.Off })), "缺水 / 0ml / 50kJ", "機器的容器空了、一直顯示：0ml（照舊）");
            var still = new MachineInfo { Water = Water(250000, 7000, cap: 250000), Power = PowerKind.Battery, Energy = 50 };
            Eq(Join(Rules.MachineLines(HantL, still, new Display { WaterVolume = WaterVolumeMode.ExceptEmpty, LiquidName = LiquidNameMode.Off })), "70.0% / 250ml / 50kJ", "機器裡有液體、空容器除外：照寫");
        }

        /// <summary>
        /// 字：9 種語言都有新 key、名稱沒有佔位符、說明的佔位符對、en／zh／zh-Hant 逐字照定稿、6 種語言翻好了；
        /// 植物分析儀那格說明裡引用的名稱和水質掃描器那一格的名稱一樣；填好的說明含資訊框實際的字（已淨化完、三個選項的字、250ml、0ml），沒有殘留的大括號；
        /// 選項的字和說明的選項行一樣；讀得到 build/game-text 時工具名稱照遊戲的字。決定 627 的四格的 key 拿掉了。
        /// </summary>
        static void ScannerWords()
        {
            var csvs = AllCsvs();
            var holders = new (string key, string set)[]
            {
                ("ui_tab_scanners", ""),
                ("cfg_require_aquascan", ""), ("cfg_require_aquascan_tip", "{0}"),
                ("cfg_require_chem_scanner", ""), ("cfg_require_chem_scanner_tip", ""),
                ("cfg_require_gene_scanner", ""), ("cfg_require_gene_scanner_tip", "{0},{1},{2}"),
                ("cfg_require_plant_analyser", ""), ("cfg_require_plant_analyser_tip", ""),
                ("cfg_water_volume_tip", "{0},{1}"), ("opt_except_empty_containers", ""), ("opt_always_show", ""),
            };
            string Holders(string v) => string.Join(",", Regex.Matches(v, @"\{\d+\}").Cast<Match>().Select(m => m.Value).Distinct().OrderBy(x => x, StringComparer.Ordinal));
            foreach (var l in AllLangs)
            {
                foreach (var (key, set) in holders)
                {
                    if (!csvs[l].TryGetValue(key, out var v) || string.IsNullOrWhiteSpace(v)) { Check(false, $"{l}.csv 有 {key}"); continue; }
                    Eq(Holders(v), set, $"{l}.csv {key} 的佔位符");
                }
                foreach (var gone in new[] { "cfg_purity_needs_scanner", "cfg_drug_purity_needs_scanner", "cfg_gene_value_needs_scanner", "cfg_mineral_needs_scanner" })
                    Check(!csvs[l].ContainsKey(gone) && !csvs[l].ContainsKey(gone + "_tip"), $"{l}.csv 沒有 {gone}");
                // 植物分析儀那格的說明引用水質掃描器那一格的名稱
                Check(csvs[l]["cfg_require_plant_analyser_tip"].Contains(csvs[l]["cfg_require_aquascan"]),
                    $"{l} 植物分析儀那格的說明寫的是水質掃描器那一格的名稱「{csvs[l]["cfg_require_aquascan"]}」");
            }
            foreach (var (key, _) in holders)
                if (key != "ui_tab_scanners") CheckTranslated(csvs, key, csvs["en"][key]);
            foreach (var l in Translated6)
                Check(csvs[l]["ui_tab_scanners"] != "" && (l == "fr" || csvs[l]["ui_tab_scanners"] != "Scanners"), $"{l} 掃描器頁的名稱翻好了（法文本來就是 Scanners）");
            var finals = new (string key, string en, string zh, string hant)[]
            {
                ("ui_tab_scanners", "Scanners", "扫描仪", "掃描器"),
                ("cfg_require_aquascan", "Require AquaScan", "要求有水质扫描仪", "要求有水質掃描器"),
                ("cfg_require_aquascan_tip",
                    // 決定 719（1.12.0）：「例如液體純度」改成「例如液體純度與名稱」
                    "When on, related info such as liquid purity and names, and \"{0}\" on Water Purifiers only shows if you own an AquaScan. A Composition Spectrometer also counts.",
                    "勾选时，要拥有水质扫描仪才显示相关信息，例如液体纯度与名称、净水器的“{0}”等等。有成分光谱仪也算。",
                    "勾選時，要擁有水質掃描器才顯示相關資訊，例如液體純度與名稱、淨水器的「{0}」等等。有成分光譜儀也算。"),
                ("cfg_require_chem_scanner", "Require Composition Spectrometer", "要求有成分光谱仪", "要求有成分光譜儀"),
                ("cfg_require_chem_scanner_tip", "When on, related info such as drug purity only shows if you own a Composition Spectrometer.",
                    "勾选时，要拥有成分光谱仪才显示相关信息，例如药品纯度。", "勾選時，要擁有成分光譜儀才顯示相關資訊，例如藥品純度。"),
                ("cfg_require_gene_scanner", "Require Gene Scanner", "要求有基因扫描仪", "要求有基因掃描器"),
                ("cfg_require_gene_scanner_tip",
                    "When on, related info such as the {0} and {1} gene values only shows if you own a Gene Scanner (it doesn't need to be on); without one, {2} is shown.",
                    "勾选时，要拥有基因扫描仪（不用打开）才显示相关信息，例如老鼠基因的“{0}”“{1}”值；没有时显示“{2}”。",
                    "勾選時，要擁有基因掃描器（不用打開）才顯示相關資訊，例如老鼠基因的「{0}」「{1}」值；沒有時顯示「{2}」。"),
                ("cfg_require_plant_analyser", "Require Plant Analyzer", "要求有植物分析仪", "要求有植物分析儀"),
                ("cfg_require_plant_analyser_tip",
                    "When on, related info such as the hydroponic mineral warning (it needs the seed's Optimal Nutriment Range) only shows if you own a Plant Analyzer. The warning also needs the water's composition, so with Require AquaScan also on, you need an AquaScan or a Composition Spectrometer too.",
                    "勾选时，要拥有植物分析仪才显示相关信息，例如水培系统的矿物质警告（要知道种子的最佳养分浓度）。这个警告也要看水的成分，所以“要求有水质扫描仪”也勾着时，还要有水质扫描仪或成分光谱仪。",
                    "勾選時，要擁有植物分析儀才顯示相關資訊，例如水培系統的礦物質警告（要知道種子的最佳養分濃度）。這個警告也要看水的成分，所以「要求有水質掃描器」也勾著時，還要有水質掃描器或成分光譜儀。"),
                ("cfg_water_volume_tip",
                    "Show how much liquid a container holds, for example {0}.\nOff = don't show\nExcept empty = skip empty containers, so a line means there's liquid\nAlways = empty containers show {1} too",
                    "显示容器里装了多少液体，例如{0}。\n不显示＝不显示液体量\n空容器除外＝空的容器不写，有这行就表示有液体\n一直显示＝空的容器也写{1}",
                    "顯示容器裡裝了多少液體，例如{0}。\n不顯示＝不顯示液體量\n空容器除外＝空的容器不寫，有這行就表示有液體\n一直顯示＝空的容器也寫{1}"),
                ("opt_except_empty_containers", "Except empty", "空容器除外", "空容器除外"),
                ("opt_always_show", "Always", "一直显示", "一直顯示"),
            };
            foreach (var (key, en, zh, hant) in finals)
            {
                Eq(csvs["en"][key], en, $"en {key} 的定稿");
                Eq(csvs["zh"][key], zh, $"zh {key} 的定稿");
                Eq(csvs["zh-Hant"][key], hant, $"zh-Hant {key} 的定稿");
            }
            Check(csvs["zh-Hant"]["opt_except_empty"] == "空機器除外" && csvs["zh-Hant"]["opt_except_empty_containers"] != csvs["zh-Hant"]["opt_except_empty"], "空容器除外是新的字（不是空機器除外）");
            foreach (var l in AllLangs)
            {
                var rows = csvs[l]["cfg_water_volume_tip"].Split('\n');
                string sep = OptionSep(l);
                Check(rows.Length == 4 && rows[1].StartsWith(csvs[l]["opt_dont_show"] + sep, StringComparison.Ordinal)
                    && rows[2].StartsWith(csvs[l]["opt_except_empty_containers"] + sep, StringComparison.Ordinal)
                    && rows[3].StartsWith(csvs[l]["opt_always_show"] + sep, StringComparison.Ordinal),
                    $"{l} 液量說明的三行選項和下拉的字一樣");
            }
            try
            {
                foreach (var l in AllLangs)
                {
                    var s = LangStrings.For(l);
                    string aqua = SettingDefs.RequireAquaScan.Tip(s);
                    Eq(aqua, csvs[l]["cfg_require_aquascan_tip"].Replace("{0}", s.MaxPurity), $"{l} 水質掃描器那格的說明：{{0}} 是資訊框的已淨化完");
                    Check(aqua.Contains(csvs[l]["info_reason_max_purity"]) && !aqua.Contains('{'), $"{l} 水質掃描器那格的說明含資訊框的字、填完");
                    string gene = SettingDefs.RequireGeneScanner.Tip(s);
                    Eq(gene, csvs[l]["cfg_require_gene_scanner_tip"].Replace("{0}", csvs[l]["opt_best"]).Replace("{1}", csvs[l]["opt_worst"]).Replace("{2}", csvs[l]["opt_average"]),
                        $"{l} 基因那格的說明：{{0}}～{{2}} 是最佳、最差、平均的選項字");
                    Check(!gene.Contains('{'), $"{l} 基因那格的說明填完");
                    Eq(SettingDefs.RequireChemScanner.Tip(s), csvs[l]["cfg_require_chem_scanner_tip"], $"{l} 成分光譜儀那格的說明");
                    Eq(SettingDefs.RequirePlantAnalyser.Tip(s), csvs[l]["cfg_require_plant_analyser_tip"], $"{l} 植物分析儀那格的說明");
                    string vol = SettingDefs.ShowWaterVolume.Tip(s);
                    Eq(vol, csvs[l]["cfg_water_volume_tip"].Replace("{0}", Rules.VolumeText(250000, 250000)).Replace("{1}", Rules.VolumeText(0, 250000)),
                        $"{l} 液量的說明：{{0}}＝250ml、{{1}}＝0ml（資訊框同一個組法，含零寬空格）");
                    foreach (var (d, key) in new[] { (SettingDefs.RequireAquaScan, "cfg_require_aquascan"), (SettingDefs.RequireChemScanner, "cfg_require_chem_scanner"),
                        (SettingDefs.RequireGeneScanner, "cfg_require_gene_scanner"), (SettingDefs.RequirePlantAnalyser, "cfg_require_plant_analyser") })
                        Eq(d.Label(), csvs[l][key], $"{l} {key} 的名稱");
                    Eq(SettingDefs.PageLabel(SettingPage.Scanners), csvs[l]["ui_tab_scanners"], $"{l} 掃描器頁的名稱");
                    Eq(string.Join("｜", SettingDefs.ShowWaterVolume.ChoiceLabels.Select(f => f())),
                        string.Join("｜", csvs[l]["opt_dont_show"], csvs[l]["opt_except_empty_containers"], csvs[l]["opt_always_show"]), $"{l} 液量下拉的三個字");
                }
                Eq(Tips.RequireAquaScan(LangStrings.For(Lang.En)),
                    "When on, related info such as liquid purity and names, and \"Max purity\" on Water Purifiers only shows if you own an AquaScan. A Composition Spectrometer also counts.", "en 水質掃描器那格填好");
                Eq(Tips.RequireGeneScanner(LangStrings.For(Lang.En)),
                    "When on, related info such as the Best and Worst gene values only shows if you own a Gene Scanner (it doesn't need to be on); without one, Average is shown.", "en 基因那格填好");
                Eq(Tips.RequireAquaScan(LangStrings.For(Lang.ZhHant)), "勾選時，要擁有水質掃描器才顯示相關資訊，例如液體純度與名稱、淨水器的「已淨化完」等等。有成分光譜儀也算。", "zh-Hant 水質掃描器那格填好");
                Eq(Tips.RequireGeneScanner(LangStrings.For(Lang.ZhHant)), "勾選時，要擁有基因掃描器（不用打開）才顯示相關資訊，例如老鼠基因的「最佳」「最差」值；沒有時顯示「平均」。", "zh-Hant 基因那格填好");
                Eq(Tips.RequireGeneScanner(LangStrings.For(Lang.ZhHans)), "勾选时，要拥有基因扫描仪（不用打开）才显示相关信息，例如老鼠基因的“最佳”“最差”值；没有时显示“平均”。", "zh 基因那格填好");
            }
            finally
            {
                LangStrings.For(Lang.En);
            }
            // 6 種語言的工具與機器名稱照遊戲字串表（build/game-text 讀得到時才比）。名稱會變格（俄文、波蘭文），比第一個詞的前 8 個字，不分大小寫
            string gameText = Path.GetFullPath(Path.Combine(SourceDir(), "..", "..", "..", "..", "build", "game-text"));
            if (Directory.Exists(gameText))
            {
                foreach (var l in Translated6)
                {
                    var item = File.ReadAllText(Path.Combine(gameText, l, "Item.json"));
                    string Name(string key)
                    {
                        var m = Regex.Match(item, "\"" + key + "\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
                        return m.Success ? Regex.Unescape(m.Groups[1].Value) : null;
                    }
                    bool Has(string text, string name)
                    {
                        if (name == null) return false;
                        string stem = name.Split(' ')[0];
                        if (stem.Length > 8) stem = stem.Substring(0, 8);
                        return text.IndexOf(stem, StringComparison.OrdinalIgnoreCase) >= 0;
                    }
                    string aqua = Name("item_aquascan_name"), chem = Name("item_chem_scanner_name"), gene = Name("item_genetic_scanner_name"),
                        plant = Name("item_plant_analyser_name"), purifier = Name("item_water_purifier_name");
                    string aquaTip = csvs[l]["cfg_require_aquascan_tip"], chemTip = csvs[l]["cfg_require_chem_scanner_tip"],
                        geneTip = csvs[l]["cfg_require_gene_scanner_tip"], plantTip = csvs[l]["cfg_require_plant_analyser_tip"];
                    Check(Has(aquaTip, aqua) && Has(aquaTip, chem) && Has(aquaTip, purifier), $"{l} 水質掃描器那格的說明寫遊戲的 {aqua}、{chem}、{purifier}");
                    Check(Has(csvs[l]["cfg_require_aquascan"], aqua), $"{l} 水質掃描器那格的名稱寫 {aqua}");
                    Check(Has(chemTip, chem) && Has(csvs[l]["cfg_require_chem_scanner"], chem), $"{l} 成分光譜儀那格寫遊戲的 {chem}");
                    Check(Has(geneTip, gene) && Has(csvs[l]["cfg_require_gene_scanner"], gene), $"{l} 基因那格寫遊戲的 {gene}");
                    // 成分光譜儀也算（GPT 審查 2026-12-16-2153 #2：原本只寫水質掃描器，只看這格的玩家會以為一定要水質掃描器）
                    Check(Has(plantTip, plant) && Has(plantTip, aqua) && Has(plantTip, chem) && Has(csvs[l]["cfg_require_plant_analyser"], plant),
                        $"{l} 植物分析儀那格寫遊戲的 {plant}、{aqua}、{chem}");
                }
            }
        }

        /// <summary>
        /// 碰 Unity 那一半只讀原始碼查：正式程式真的叫 ScannerRules 的純函式（審查 #4）、勾著才問全店（ScannersIf）、三個建 ReadContext 的地方都給
        /// 水質掃描器與植物分析儀那兩格、擁有的掃法照電流轉換器（全店清單、跳過鎖著的、是自己的、一次掃完存在這一份）、ReadDisplay 讀另外兩格與液量的三選一。
        /// </summary>
        static void ScannerSource()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Code(string raw) => Regex.Replace(Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", ""), @"""(?:[^""\\\n]|\\.)*""", @"""""");
            string Src(string name) => File.ReadAllText(Path.Combine(root, "mod", "src", name));
            string reader = Src("ItemReader.cs"), rules = Src("MachineRules.cs"), scan = Src("StoreScan.cs"), runner = Src("Runner.cs"), settings = Src("Settings.cs"),
                rat = Src("RatRules.cs");

            // 每個 ScannerRules 的函式都有正式程式在用（測試不是只測了沒被用到的函式）
            string prod = string.Join("\n", Directory.GetFiles(Path.Combine(root, "mod", "src"), "*.cs").Where(f => Path.GetFileName(f) != "ScannerRules.cs").Select(f => Code(File.ReadAllText(f))));
            foreach (var fn in new[] { "KindOf", "CompositionKnown", "DrugPurityShown", "MineralShown", "GeneValueAsks", "GeneValue" })
                Check(Regex.IsMatch(prod, @"\bScannerRules\." + fn + @"\("), $"正式程式叫 ScannerRules.{fn}");
            foreach (Match m in Regex.Matches(Code(Src("ScannerRules.cs")), @"internal static \w+ (\w+)\("))
                Check(Regex.IsMatch(prod, @"\bScannerRules\." + m.Groups[1].Value + @"\("), $"ScannerRules.{m.Groups[1].Value} 有正式程式在用（沒用到的要刪）");

            // 勾著才問全店：ScannersIf 不問時回 None
            Check(Regex.IsMatch(Body(reader, "internal ScannerSet ScannersIf(bool ask)"),
                @"if \(!ask\) return ScannerSet\.None;\s*if \(!_scanners\.HasValue\) _scanners = Snapshot\(\)\.Scanners;\s*return _scanners\.Value;"),
                "ReadContext.ScannersIf：不用問時回 None、不碰全店；要問時一輪拿一次（經過 Snapshot，StoreScan.Build 時是自己那一份）");
            Eq(Regex.Matches(Code(reader + rules + rat), @"\bScanners\(\)").Count, 0, "沒有不看勾選就問全店的 Scanners()（一律經過 ScannersIf）");
            Check(reader.Contains("internal bool CompositionKnown() => ScannerRules.CompositionKnown(RequireAquaScan, ScannersIf(RequireAquaScan));"),
                "ReadContext.CompositionKnown：要求有水質掃描器沒勾時不碰全店");
            Check(reader.Contains("ScannerRules.MineralShown(MineralWarning, RequirePlantAnalyser, RequireAquaScan, ScannersIf(MineralWarning && (RequirePlantAnalyser || RequireAquaScan)));"),
                "ReadContext.MineralShown：警告關著、兩格都沒勾時不碰全店");
            string hide = Body(reader, "internal static void HidePurity(WaterInfo w, ReadContext ctx)");
            // 1.12.0：純度與液體名稱都不顯示時才先回去（名稱開著、純度關著時也要判斷）
            Check(hide.Contains("if (w == null || ctx.D.WaterPurity == PurityFormat.Off && ctx.D.LiquidName == LiquidNameMode.Off || w.VolumeUl <= 0) return;")
                && hide.Contains("w.PurityHidden = !ctx.CompositionKnown();"), "HidePurity：純度與液體名稱都不顯示、空瓶先回去，再問成分看不看得到");
            Check(Regex.IsMatch(reader, @"var w = ReadWater\(item\);\s*if \(w != null\)\s*\{\s*(//[^\n]*\s*)*HidePurity\(w, ctx\);"), "單獨的液體容器經過 HidePurity");
            Check(Regex.IsMatch(rules, @"info\.Water = ItemReader\.ReadWater\(SlotItem\(m, waterSlot\)\);\s*(//[^\n]*\s*)*ItemReader\.HidePurity\(info\.Water, ctx\);"), "機器裡的液體也經過 HidePurity");
            Check(reader.Contains("if (d.DrugPurity && ChemicalProductHelper.HasChemicalPurity(item) && item.IsTag(DrugPurityTag)\n"
                + "                && ScannerRules.DrugPurityShown(d.RequireChemScanner, ctx.ScannersIf(d.RequireChemScanner)))"), "ReadExtras：藥品純度最後才問（是化學成品、勾著才拿全店）");
            string readRat = Body(reader, "static List<Line> ReadRat(");
            Check(readRat.Contains("var owned = ctx.ScannersIf(g != null && RatRules.WritesGenes(d, f.Neutered) && ScannerRules.GeneValueAsks(d.RatGeneValue, d.RequireGeneScanner));"),
                "ReadRat：要寫基因那行、勾著、選最佳或最差才問全店");
            Check(rat.Contains("ScannerRules.GeneValue(d.RatGeneValue, d.RequireGeneScanner, owned)"), "RatRules：基因的值經過 ScannerRules.GeneValue");
            Check(rules.Contains("if (kind == MachineKind.Hydroponic && ctx.MineralShown()) info.Mineral = ReadMineral(m, ctx);"), "MachineRules：礦物質經過 MineralShown");
            Check(!Code(rules).Contains("ctx.MineralWarning"), "MachineRules：不直接看 MineralWarning（一律經過 MineralShown）");
            string fill = Body(rules, "static void Fill(MachineKind kind, GameItem m, MachineFacts f, ReadContext ctx)");
            int purifierEmpty = fill.IndexOf("if (bottle == null || f.ContainerTotal <= 0) return;", StringComparison.Ordinal);
            int purifierAsk = fill.IndexOf("if (!ctx.CompositionKnown())", StringComparison.Ordinal);
            int cap = fill.IndexOf("f.PurifierCap = MachinePurifier.GetMaxPurityCap(", StringComparison.Ordinal);
            Check(purifierEmpty > 0 && purifierAsk > purifierEmpty && cap > purifierAsk, "Fill 淨水器：容器空了先回去、不空才問、看不到時不讀上限與雜質");
            int evapAsk = fill.IndexOf("if (f.ContainerTotal > 0 && !ctx.CompositionKnown())", StringComparison.Ordinal);
            Check(evapAsk > 0 && evapAsk < fill.IndexOf("f.Evaporable = MachineEvaporator.CanEvaporateContainer(bottle);", StringComparison.Ordinal),
                "Fill 蒸發器：容器不空才問、看不到時不判斷會不會蒸發");
            Eq(Regex.Matches(fill, @"f\.CompositionUnknown = true;").Count, 2, "Fill：只有淨水器、蒸發器填 CompositionUnknown（水分收集器不填）");
            // 三個建 ReadContext 的地方都給兩格（成分光譜儀、基因只管字，在 Display）
            Eq(Regex.Matches(runner, @"RequireAquaScan = Settings\.RequireAquaScan").Count, 2, "Runner 兩個 ReadContext（完整資訊、常駐的圖示）給要求有水質掃描器");
            Eq(Regex.Matches(runner, @"RequirePlantAnalyser = Settings\.RequirePlantAnalyser").Count, 2, "Runner 兩個 ReadContext 給要求有植物分析儀");
            Check(Regex.IsMatch(scan, @"var ctx = new ReadContext\s*\{[^}]*\bScan = this\b[^}]*RequireAquaScan = Settings\.RequireAquaScan, RequirePlantAnalyser = Settings\.RequirePlantAnalyser,[^}]*\}"),
                "全店快照的 ReadContext（Scan = this）也給兩格");
            Eq(Regex.Matches(Code(runner) + Code(scan), @"new ReadContext").Count, 3, "建 ReadContext 的地方只有這三個");
            string scanners = Body(scan, "internal ScannerSet Scanners");
            string addScanners = Body(scan, "static ScannerSet AddScanners(List<GameItem> items, ScannerSet found)");
            Check(scanners.Contains("if (_scanners.HasValue) return _scanners.Value;") && scanners.Contains("var found = AddScanners(_all, ScannerSet.None);")
                && scanners.Contains("if (found != ScannerSet.All) found = AddScanners(ParkedItems, found);") && addScanners.Contains("foreach (var item in items)")
                && addScanners.Contains("var kind = ScannerRules.KindOf(item.identifier);")
                && addScanners.Contains("if (kind == ScannerSet.None || (found & kind) != 0 || item.IsTag(BehindLockTag) || !GeneralHelper.IsItemOwned(item)) continue;")
                && addScanners.Contains("if (found == ScannerSet.All) break;") && scanners.Contains("_scanners = found;"),
                "StoreScan.Scanners：全店清單、先比 identifier、跳過鎖著的與不是自己的、四種都找到就停、存起來");
            Check(scan.Contains("ScannerSet? _scanners;") && !Regex.IsMatch(scan, @"static ScannerSet\??\s+_scanners"), "StoreScan：擁有的掃描器是這一份自己的（跟著快照丟）");
            Check(scan.Contains("HackedKeycardHelper.UseOnLock") && !scan.Contains("打開鎖著的箱子要用掉鑰匙卡，也是物品進出"), "StoreScan 的註解：駭客空白門卡開鎖不是物品進出（審查 #2）");
            Check(settings.Contains("WaterVolume = (WaterVolumeMode)Get(SettingDefs.ShowWaterVolume),"), "ReadDisplay：液量照三選一讀");
            Check(settings.Contains("RequireChemScanner = On(SettingDefs.RequireChemScanner),") && settings.Contains("RequireGeneScanner = On(SettingDefs.RequireGeneScanner),"),
                "ReadDisplay：成分光譜儀、基因那兩格");
            Check(settings.Contains("internal static bool RequireAquaScan => On(SettingDefs.RequireAquaScan);")
                && settings.Contains("internal static bool RequirePlantAnalyser => On(SettingDefs.RequirePlantAnalyser);"), "Settings：水質掃描器、植物分析儀那兩格給 ReadContext");
            Check(!Regex.IsMatch(Code(Src("ScannerRules.cs")), @"\bUnityEngine\b|\bGameItem\b|\bGetTagReadonly\b"), "ScannerRules 不碰 Unity 與遊戲的物品");
            Check(!Regex.IsMatch(prod, @"NeedsScanner"), "決定 627 的四格在原始碼裡拿乾淨了");
        }
    }
}
