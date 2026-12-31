using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 自動屠宰機與化學製劑成型機的 ✓ 與成品數：兩台自己身上的 ✓（自己的、今晚會跑、輸出區有東西；跟「顯示完成圖示」，
    /// 兩個箱子的下拉都不影響）與「成品 7」；屠宰機裝在動物籠、循環水養殖系統插槽裡時外面的 ✓（算機器那一邊：跟「在箱子上顯示機器圖示」是全部，
    /// 不跟「在箱子上顯示動物圖示」）與成品行的位置；養殖系統放在機器區裡時箱子的 ✓ 與台數不重複；輸出區與插槽的編號；改過的兩條說明；
    /// 碰 Unity 那一半的原始碼（與讀得到時的遊戲反編譯）。預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void Part826()
        {
            Kinds826();
            OwnIcons826();
            HostedIcons826();
            RasIcons826();
            BoxCounts826();
            OutputLines826();
            Strings826();
            BoxedCage826();
            Source826();
            GameSource826();
        }

        static readonly ItemStatus D826 = new ItemStatus(StatusIcon.None, true), W826 = new ItemStatus(StatusIcon.Warning, false),
            I826 = new ItemStatus(StatusIcon.Idle, false), IE826 = new ItemStatus(StatusIcon.Idle, false, true), WD826 = new ItemStatus(StatusIcon.Warning, true);

        /// <summary>兩台的 ✓：自己的、今晚會跑、輸出區有東西。</summary>
        static ItemStatus Own826(OtherKind kind, bool owned, bool runs, int count) =>
            MachineLogic.OtherStatus(kind, new OtherFacts { Owned = owned, RunsTonight = runs, OutputCount = count });

        /// <summary>每種下拉、開關的組合（狀態圖示頁三個開關 × 兩個箱子的下拉）。</summary>
        static IEnumerable<IconSettings> AllIconSettings826()
        {
            foreach (ContainerIconMode cm in Enum.GetValues(typeof(ContainerIconMode)))
                foreach (AnimalIconMode am in Enum.GetValues(typeof(AnimalIconMode)))
                    foreach (bool w in new[] { true, false })
                        foreach (IdleIconMode idle in Enum.GetValues(typeof(IdleIconMode)))
                            foreach (bool d in new[] { true, false })
                                yield return new IconSettings { Containers = cm, Animals = am, Warning = w, Idle = idle, Done = d };
        }

        static string Where826(IconSettings c) => $"機器 {c.Containers}、動物 {c.Animals}、警告 {c.Warning}、閒置 {c.Idle}、完成 {c.Done}";

        /// <summary>種類、identifier、算哪一邊、輸出區與插槽的編號。</summary>
        static void Kinds826()
        {
            Eq(MachineLogic.OtherKindOf("auto_butcher"), OtherKind.AutoButcher, "auto_butcher 是自動屠宰機");
            Eq(MachineLogic.OtherKindOf("chem_finisher"), OtherKind.ChemFinisher, "chem_finisher 是化學製劑成型機");
            Eq(MachineLogic.AutoButcherId + "," + MachineLogic.ChemFinisherId, "auto_butcher,chem_finisher", "兩台的 identifier（MachineAutoButcher.IDENTIFIER、FurnitureItemDirectory）");
            Eq(((int)OtherKind.MindReprogrammer, (int)OtherKind.AutoButcher, (int)OtherKind.ChemFinisher), (6, 7, 8), "OtherKind 加在最後");
            foreach (OtherKind k in Enum.GetValues(typeof(OtherKind)))
                Eq(MachineLogic.IsOutputMachine(k), k == OtherKind.AutoButcher || k == OtherKind.ChemFinisher, $"{k}：是不是有輸出區、沒有電池槽的那兩台");
            Check(!MachineLogic.IsAnimal(OtherKind.AutoButcher) && !MachineLogic.IsAnimal(OtherKind.ChemFinisher), "兩台在箱子上算機器那一邊（不是動物）");
            // 輸出區（MachineHelper.GetBodyStorage 的編號）：屠宰機 0、成型機 2；插槽：動物籠 2、循環水養殖系統 5
            Eq(MachineLogic.OutputSlot("auto_butcher"), 0, "自動屠宰機的輸出區（GetOutputGrid＝GetBodyStorage(machine, 0)）");
            Eq(MachineLogic.OutputSlot("chem_finisher"), 2, "化學製劑成型機的輸出區（模組 0、容器 1、輸出 2）");
            Eq(MachineLogic.ExtraOutputSlot("auto_butcher") + MachineLogic.ExtraOutputSlot("chem_finisher"), -2, "兩台沒有第二個輸出區");
            Eq((MachineLogic.CageButcherStorage, MachineLogic.RasButcherStorage), (2, 5), "屠宰機插槽：動物籠 2、循環水養殖系統 5");
            Eq(MachineLogic.KindOf("auto_butcher"), MachineKind.Other, "兩台不是 mod 認得的機器種類（沒有電池槽，不走 MachineRules.Read）");
        }

        /// <summary>兩台自己身上的 ✓。</summary>
        static void OwnIcons826()
        {
            foreach (var kind in new[] { OtherKind.AutoButcher, OtherKind.ChemFinisher })
            {
                Eq(Own826(kind, true, true, 7).ToString(), "完成", $"{kind}：自己的、今晚會跑、有 7 個 → ✓");
                Eq(Own826(kind, true, true, 1).ToString(), "完成", $"{kind}：有 1 個 → ✓");
                Eq(Own826(kind, true, true, 0).ToString(), "無", $"{kind}：輸出區空的 → 不畫");
                Eq(Own826(kind, false, false, 7).ToString(), "無", $"{kind}：客人的 → 不畫");
                Eq(Own826(kind, false, true, 7).ToString(), "無", $"{kind}：不是自己的（照理不會會跑）→ 不畫");
                Eq(Own826(kind, true, false, 7).ToString(), "無", $"{kind}：今晚不會跑（不在店裡各區）→ 不畫");
                Check(Own826(kind, true, true, 7).Icon == StatusIcon.None, $"{kind}：不畫 ⚠、💤");
            }
            // 自己的 ✓ 只跟「顯示完成圖示」：兩個箱子的下拉、警告、閒置怎麼選都一樣（不照 AnimalStatus、BoxStatus 換算）
            int n = 0;
            foreach (var c in AllIconSettings826())
            {
                var own = Own826(OtherKind.AutoButcher, true, true, 7);
                var got = c.Visible(c.OutputMachineStatus(default, own));
                Eq(got.ToString(), c.Done ? "完成" : "無", $"屠宰機自己的 ✓（{Where826(c)}）");
                // 這台當箱子時箱子上有圖示（例：裡面放了一台缺電的機器）：照決定 154 合併，自己的 ✓ 照樣只跟「顯示完成圖示」
                var inside = new BoxSummary();
                inside.Add(W826);
                var box = c.ContainerStatus(inside);
                var merged = c.Visible(c.OutputMachineStatus(box, own));
                Eq(merged.Icon, c.Visible(box).Icon, $"屠宰機當箱子的 ⚠ 照箱子那份（{Where826(c)}）");
                Eq(merged.Done, c.Done, $"屠宰機當箱子時自己的 ✓ 照樣只跟完成開關（{Where826(c)}）");
                Check(c.Visible(merged).Equals(merged), $"再過 Visible 不變（{Where826(c)}）");
                // 自己沒有 ✓ 時就是箱子那份
                Check(c.OutputMachineStatus(box, default).Equals(box), $"自己沒有圖示：就是箱子那份（{Where826(c)}）");
                n++;
            }
            Eq(n, 4 * 3 * 2 * 3 * 2, "自己的 ✓ 的組合數");
            // 對照：照動物籠、捕鼠夾那條（AnimalStatus）換算的話，動物那個選不顯示時會不見（不要這樣）
            var offAnimals = new IconSettings { Animals = AnimalIconMode.Off, Containers = ContainerIconMode.Off };
            Eq(offAnimals.Visible(offAnimals.OutputMachineStatus(default, D826)).ToString(), "完成", "兩個下拉都不顯示：屠宰機自己的 ✓ 照畫");
            Eq(offAnimals.AnimalStatus(D826).ToString(), "無", "對照：走動物那一邊的話會被拿掉");
        }

        /// <summary>
        /// 裝在動物籠插槽裡的屠宰機：全店快照把它記到籠子這個箱子的機器那一邊（AddOther），籠子上的 ✓ 跟「在箱子上顯示機器圖示」是全部，
        /// 不跟動物那個；和籠子自己的 ⚠（耐久低、飼料，動物那一邊）、籠子裡老鼠的 ⚠ 照決定 154 合併。照 ItemReader.WithBox 的做法算（動物籠自己的走 AnimalStatus）。
        /// </summary>
        static void HostedIcons826()
        {
            ItemStatus Cage(IconSettings c, ItemStatus own, BoxSummary b)
            {
                var box = c.ContainerStatus(b);
                return c.Visible(own.IsEmpty ? box : IconSettings.Merge(box, c.AnimalStatus(own)));
            }
            int n = 0;
            foreach (var c in AllIconSettings826())
                foreach (bool low in new[] { false, true })
                    foreach (bool ratWarn in new[] { false, true })
                        foreach (bool butcherDone in new[] { false, true })
                        {
                            var b = new BoxSummary();
                            if (butcherDone) b.AddOther(Own826(OtherKind.AutoButcher, true, true, 7));
                            if (ratWarn) b.AddAnimal(MachineLogic.OtherStatus(OtherKind.Rat, new OtherFacts { Owned = true, RatWarning = true }));
                            var own = low ? W826 : default;
                            var got = Cage(c, own, b);
                            bool wantDone = butcherDone && c.Done && c.Containers == ContainerIconMode.All;
                            bool wantWarn = (low || ratWarn) && c.Warning && c.Animals != AnimalIconMode.Off;
                            string where = $"{Where826(c)}、耐久低 {low}、老鼠 ⚠ {ratWarn}、屠宰機有東西 {butcherDone}";
                            Eq(got.Done, wantDone, $"動物籠的 ✓（{where}）");
                            Eq(got.Icon, wantWarn ? StatusIcon.Warning : StatusIcon.None, $"動物籠的 ⚠（{where}）");
                            n++;
                        }
            Eq(n, 144 * 8, "動物籠的組合數");
            // 決定 831 的例子：機器那個四個值 × 動物那個三個值（其他照預設），籠子裡只有屠宰機有東西
            var only = new BoxSummary();
            only.AddOther(Own826(OtherKind.AutoButcher, true, true, 7));
            foreach (ContainerIconMode cm in Enum.GetValues(typeof(ContainerIconMode)))
                foreach (AnimalIconMode am in Enum.GetValues(typeof(AnimalIconMode)))
                {
                    var c = new IconSettings { Containers = cm, Animals = am };
                    Eq(Cage(c, default, only).ToString(), cm == ContainerIconMode.All ? "完成" : "無", $"動物籠＋屠宰機有東西：機器 {cm}、動物 {am}");
                    Eq(Cage(c, W826, only).ToString(), new ItemStatus(am != AnimalIconMode.Off ? StatusIcon.Warning : StatusIcon.None, cm == ContainerIconMode.All).ToString(),
                        $"耐久低的動物籠＋屠宰機有東西：機器 {cm}、動物 {am}");
                }
            Eq(Cage(new IconSettings { Done = false }, default, only).ToString(), "無", "顯示完成圖示關掉：籠子上的 ✓ 不畫");
            // 客人的、今晚不會跑的屠宰機：OtherStatus 是空的，全店快照不記（StoreScan 的 st.IsEmpty 跳過）
            Check(Own826(OtherKind.AutoButcher, false, false, 7).IsEmpty && Own826(OtherKind.AutoButcher, true, false, 7).IsEmpty, "客人的、今晚不會跑的屠宰機：籠子上不記");
            // 插槽裡屠宰機的換算（HostedStatus，養殖系統用）和籠子走箱子表的結果一樣：只有「在箱子上顯示機器圖示」是全部、完成開著才有 ✓
            foreach (var c in AllIconSettings826())
            {
                var h = c.HostedStatus(D826);
                Eq(h.ToString(), c.Done && c.Containers == ContainerIconMode.All ? "完成" : "無", $"HostedStatus（{Where826(c)}）");
                Eq(c.ShowsHostedDone, c.Done && c.Containers == ContainerIconMode.All, $"ShowsHostedDone（{Where826(c)}）");
                Check(c.HostedStatus(default).IsEmpty, $"HostedStatus：沒有 ✓ 就是空的（{Where826(c)}）");
                Check(c.Visible(h).Equals(h), $"HostedStatus 再過 Visible 不變（{Where826(c)}）");
                Eq(h.Done, Cage(c, default, only).Done, $"養殖系統插槽與動物籠插槽的換算一樣（{Where826(c)}）");
                // 畫得出來時一定也會去查箱子（籠子走 BoxStatus，ShowsContainers 要成立）
                if (c.ShowsHostedDone) Check(c.ShowsContainers, $"ShowsHostedDone 時 ShowsContainers 也成立（{Where826(c)}）");
            }
        }

        /// <summary>循環水養殖系統插槽裡的屠宰機：IconSettings.WithButcher 全組合，和機器、動物兩部分合併。</summary>
        static void RasIcons826()
        {
            var machines = new[] { default, W826, I826, IE826, D826, WD826 };
            var animals = new[] { default, W826, D826, WD826 };
            int n = 0;
            foreach (var c in AllIconSettings826())
                foreach (var m in machines)
                    foreach (var a in animals)
                    {
                        var got = c.Visible(c.WithButcher(m, a, D826));
                        bool showIdle = c.Idle == IdleIconMode.All || c.Idle == IdleIconMode.ExceptEmpty && !m.EmptyIdle;
                        bool machineWarn = m.Icon == StatusIcon.Warning && c.Warning, animalWarn = a.Icon == StatusIcon.Warning && c.Warning && c.Animals != AnimalIconMode.Off;
                        var wantIcon = machineWarn || animalWarn ? StatusIcon.Warning : m.Icon == StatusIcon.Idle && showIdle ? StatusIcon.Idle : StatusIcon.None;
                        bool wantDone = c.Done && (m.Done || a.Done && c.Animals == AnimalIconMode.All || c.Containers == ContainerIconMode.All);
                        string where = $"{Where826(c)}、機器 {m}、動物的部分 {a}";
                        Eq(got.Icon, wantIcon, $"養殖系統＋屠宰機的第一個圖示（{where}）");
                        Eq(got.Done, wantDone, $"養殖系統＋屠宰機的 ✓（{where}）");
                        // 屠宰機沒有東西時和以前（WithAnimals）一樣
                        Check(c.WithButcher(m, a, default).Equals(c.WithAnimals(m, a)), $"屠宰機沒有東西：和 WithAnimals 一樣（{where}）");
                        n++;
                    }
            Eq(n, 144 * 6 * 4, "養殖系統＋屠宰機的組合數");
            // 決定 831 的例子：機器那個四個值 × 動物那個三個值，養殖系統本身正常、缸裡沒事
            foreach (ContainerIconMode cm in Enum.GetValues(typeof(ContainerIconMode)))
                foreach (AnimalIconMode am in Enum.GetValues(typeof(AnimalIconMode)))
                {
                    var c = new IconSettings { Containers = cm, Animals = am };
                    Eq(c.Visible(c.WithButcher(default, default, D826)).ToString(), cm == ContainerIconMode.All ? "完成" : "無", $"養殖系統＋屠宰機有東西：機器 {cm}、動物 {am}");
                    Eq(c.Visible(c.WithButcher(I826, default, D826)).ToString(), cm == ContainerIconMode.All ? "閒置＋完成" : "閒置", $"沒有活魚（💤）＋屠宰機有東西：機器 {cm}、動物 {am}");
                    Eq(c.Visible(c.WithButcher(W826, W826, D826)).ToString(), cm == ContainerIconMode.All ? "警告＋完成" : "警告", $"缺電＋魚 ⚠＋屠宰機有東西：機器 {cm}、動物 {am}");
                }
            Eq(new IconSettings { Done = false }.Visible(new IconSettings { Done = false }.WithButcher(default, default, D826)).ToString(), "無", "顯示完成圖示關掉：養殖系統上屠宰機的 ✓ 不畫");
            // 沒給設定時（ItemReader.MachineStatus 的退路）直接併
            Eq(IconSettings.Merge(FishRules.MergeIntoRas(I826, 0, 0), D826).ToString(), "閒置＋完成", "沒給設定：直接併");
        }

        /// <summary>箱子表：養殖系統在機器區裡、屠宰機直接放在機器區、屠宰機在籠子裡，台數與 ✓、除錯 log、全店核對的字。</summary>
        static void BoxCounts826()
        {
            // 機器區裡的養殖系統，插槽裡的屠宰機有東西：機器 1 台（不多算一台）、✓ 在機器那一邊
            var bay = new BoxSummary();
            bay.Add(default);
            bay.AddRasButcher(D826);
            Eq((bay.Machines, bay.Others, bay.Done, bay.AnimalDone, bay.Animals), (1, 0, 1, 0, 0), "機器區裡的養殖系統＋屠宰機：機器 1 台、✓ 算機器那一邊（不是動物的 ✓）");
            Eq(bay.MachineSideCount, 1, "除錯 log 的機器那一邊：養殖系統只算一台");
            Eq(Rules.BoxIconNote(bay.MachineSideCount, bay.Animals), "（箱子，機器 1 台）", "除錯 log：機器區裡裝了屠宰機的養殖系統只算一台機器");
            Eq(bay.ToString(), "警告 0、閒置 0、空機器 0、完成 1（1 台）", "全店核對的字：養殖系統＋屠宰機");
            foreach (ContainerIconMode cm in Enum.GetValues(typeof(ContainerIconMode)))
                foreach (AnimalIconMode am in Enum.GetValues(typeof(AnimalIconMode)))
                    Eq(new IconSettings { Containers = cm, Animals = am }.ContainerStatus(bay).ToString(), cm == ContainerIconMode.All ? "完成" : "無",
                        $"機器區上的 ✓（養殖系統插槽裡的屠宰機）：機器 {cm}、動物 {am}");
            // 和鱘魚懷卵（動物那一邊）分得開
            var gravid = new BoxSummary();
            gravid.Add(default);
            gravid.AddRasAnimal(D826);
            Check(!gravid.Equals(bay), "全店核對：屠宰機的 ✓ 和懷卵的 ✓ 比得出差別");
            Eq(new IconSettings { Containers = ContainerIconMode.Off }.ContainerStatus(gravid).ToString(), "完成", "對照：懷卵的 ✓ 跟動物那個（機器那個不顯示照畫）");
            Eq(new IconSettings { Containers = ContainerIconMode.Off }.ContainerStatus(bay).ToString(), "無", "屠宰機的 ✓ 跟機器那個（不顯示就沒有）");
            // 兩台直接放在機器區、背包這類箱子裡：非機器、機器那一邊（AddOther）
            var direct = new BoxSummary();
            direct.AddOther(Own826(OtherKind.ChemFinisher, true, true, 3));
            Eq((direct.Machines, direct.Others, direct.Done), (0, 1, 1), "化學製劑成型機直接放在機器區：其他 1 個、✓ 1");
            Eq(Rules.BoxIconNote(direct.MachineSideCount, direct.Animals), "（箱子，機器 1 台）", "除錯 log：成型機算機器那一邊一台");
            Eq(direct.ToString(), "警告 0、閒置 0、空機器 0、完成 1（0 台、其他 1 個）", "全店核對的字：成型機");
            foreach (ContainerIconMode cm in Enum.GetValues(typeof(ContainerIconMode)))
                Eq(new IconSettings { Containers = cm }.ContainerStatus(direct).ToString(), cm == ContainerIconMode.All ? "完成" : "無", $"機器區上成型機的 ✓：機器 {cm}");
            // 動物籠：插槽裡的屠宰機（機器那一邊，AddOther）＋ 30 隻挨餓的老鼠（動物那一邊）
            var cage = new BoxSummary();
            cage.AddOther(Own826(OtherKind.AutoButcher, true, true, 7));
            for (int i = 0; i < 30; i++) cage.AddAnimal(MachineLogic.OtherStatus(OtherKind.Rat, new OtherFacts { Owned = true, RatWarning = true }));
            Eq(Rules.BoxIconNote(cage.MachineSideCount, cage.Animals), "（箱子，機器 1 台、動物 30 個）", "除錯 log：籠子裡的屠宰機算機器 1 台、老鼠算動物");
            Eq(cage.ToString(), "警告 0、閒置 0、空機器 0、完成 1（0 台、其他 1 個）、動物 30 個（警告 30、完成 0）", "全店核對的字：籠子＋屠宰機＋老鼠");
            Eq(new IconSettings { Animals = AnimalIconMode.Off }.ContainerStatus(cage).ToString(), "完成", "籠子：動物那個不顯示，屠宰機的 ✓ 照畫");
            Eq(new IconSettings { Containers = ContainerIconMode.WarningAndIdle }.ContainerStatus(cage).ToString(), "警告", "籠子：機器那個警告和閒置，只剩老鼠的 ⚠");
        }

        /// <summary>成品數那行：兩台自己身上、動物籠（耐久上面）、循環水養殖系統（收支、電上面），0 個不寫，跟「顯示輸出區的成品數」。</summary>
        static void OutputLines826()
        {
            var outOff = new Display { MachineOutput = false };
            Check(Rules.WithOutput(null, EnL, 0, All) == null, "成品數 0：不寫（不配置清單）");
            Check(Rules.WithOutput(null, EnL, 7, outOff) == null, "「顯示輸出區的成品數」關掉：不寫");
            Eq(Join(Rules.WithOutput(null, EnL, 7, All)), "Output 7", "英文：Output 7");
            Eq(Join(Rules.WithOutput(null, HantL, 7, All)), "成品 7", "繁中：成品 7");
            Eq(Join(Rules.WithOutput(null, HansL, 7, All)), "成品 7", "簡中：成品 7");
            Eq(Forms(Rules.WithOutput(null, EnL, 7, All), LabelForm.Short), "Out 7", "英文短的：Out 7");
            Eq(Forms(Rules.WithOutput(null, HantL, 7, All), LabelForm.Split), "成 / 7", "放不下時拆兩行（和機器的成品數一樣）");
            var one = Rules.WithOutput(null, HantL, 12, All)[0];
            var machine = Rules.MachineLines(HantL, new MachineInfo { OutputCount = 12 }, NoLiquidName)[0];
            Check(one.Text == machine.Text && one.Short == machine.Short && one.Prefix == machine.Prefix && one.Color == machine.Color && !one.IsReason,
                "兩台的成品行和機器的成品行同一種（前綴、長短、白字、不是原因行）");
            // 兩台：取了名時名稱在前面（ReadBody 最後照「顯示箱子名稱」接），熱度照 WithExtras 插在最上面
            Eq(Join(Rules.WithExtras(Rules.WithOutput(null, HantL, 7, All), HantL, new ItemExtras { Stolen = true, Heat = 5 }, All)), "熱度 5% / 成品 7", "偷來的屠宰機：熱度、成品");
            Eq(Join(Rules.WithName("屠宰", true, Rules.WithOutput(null, HantL, 7, All))), "屠宰 / 成品 7", "取了名的屠宰機：名稱、成品");

            // 動物籠：〔耐久低, 原因, 熱度, 鼠肉, 飼料, 成品, 耐久〕（成品在飼料、鼠肉後面、耐久上面）
            List<Line> CageBody()
            {
                var cage = new List<Line> { RatRules.CageReason(HantL, new CageFacts { Owned = true, Health = 10, MaxHealth = 100 }, All).Value };
                cage.Add(FeedRules.ReasonLine(HantL, FeedReason.NoFeed).Value);
                cage.Add(FeedRules.RatMeatLine(HantL, 1340, true, FeedMode.All, RatAlertMode.Text).Value);
                cage.Add(AmountAll(HantL, "kcal", 0, new FeedOutcome { HasEaters = true, Nights = 0 }));
                return cage;
            }
            ItemExtras CageExtras(bool heat, int health)
            {
                var x = new ItemExtras { Stolen = heat, Heat = heat ? 5 : 0 };
                RatRules.CageDurability(x, new CageFacts { Owned = true, Health = health, MaxHealth = 100 });
                return x;
            }
            Eq(Join(Rules.WithExtras(Rules.WithOutput(CageBody(), HantL, 7, All), HantL, CageExtras(true, 10), All)),
                "耐久低 / 缺飼料 / 熱度 5% / 鼠肉 1340 / 0kcal (0天) / 成品 7 / 耐久 10", "動物籠＋屠宰機（有熱度）：成品在飼料後面、耐久上面");
            Eq(Join(Rules.WithExtras(Rules.WithOutput(CageBody(), HantL, 7, All), HantL, CageExtras(false, 10), All)),
                "耐久低 / 缺飼料 / 鼠肉 1340 / 0kcal (0天) / 成品 7 / 耐久 10", "動物籠＋屠宰機（沒有熱度）：成品照樣在耐久上面");
            Eq(Join(Rules.WithExtras(Rules.WithOutput(null, HantL, 7, All), HantL, CageExtras(true, 80), All)), "熱度 5% / 成品 7 / 耐久 80",
                "只有成品與耐久（沒有飼料、耐久夠）：熱度最上面、成品、耐久");
            Eq(Join(Rules.WithExtras(Rules.WithOutput(CageBody(), HantL, 0, All), HantL, CageExtras(false, 10), All)),
                "耐久低 / 缺飼料 / 鼠肉 1340 / 0kcal (0天) / 耐久 10", "屠宰機是空的：沒有成品那行，其他照舊");
            Eq(Join(Rules.WithExtras(Rules.WithOutput(CageBody(), HantL, 7, outOff), HantL, CageExtras(false, 10), All)),
                "耐久低 / 缺飼料 / 鼠肉 1340 / 0kcal (0天) / 耐久 10", "「顯示輸出區的成品數」關掉：籠子上沒有成品那行");

            // 循環水養殖系統：成品（屠宰機的）在收支、電上面，和其他機器的成品同一個位置
            var ras = new MachineInfo { ButcherOutput = 7, Power = PowerKind.Battery, Energy = 87, TonightNet = 4 };
            Eq(Join(Rules.MachineLines(HantL, ras, NoLiquidName)), "成品 7 / +4kJ / 87kJ", "養殖系統＋屠宰機：成品、收支、電");
            var rasFull = new MachineInfo { Reason = Reason.NoInput, ButcherOutput = 7, Power = PowerKind.Battery, Energy = 87, TonightNet = 4, Water = Water(4000000, 9500) };
            var full = Join(Rules.MachineLines(HantL, rasFull, NoLiquidName));
            Check(full.IndexOf("成品 7", StringComparison.Ordinal) > full.IndexOf("4000ml", StringComparison.Ordinal) && full.EndsWith("成品 7 / +4kJ / 87kJ", StringComparison.Ordinal),
                $"養殖系統：成品在液量下面、收支與電上面（{full}）");
            Eq(Join(Rules.MachineLines(HantL, new MachineInfo { ButcherOutput = 0, Power = PowerKind.Battery, Energy = 87 }, NoLiquidName)), "87kJ", "屠宰機是空的：沒有成品那行");
            Eq(Join(Rules.MachineLines(HantL, ras, new Display { MachineOutput = false, LiquidName = LiquidNameMode.Off })), "+4kJ / 87kJ", "關成品數：養殖系統也不寫屠宰機的");
            Eq(Join(Rules.MachineLines(EnL, new MachineInfo { ButcherOutput = 3, Power = PowerKind.Empty }, NoLiquidName)), "Output 3", "不管今晚會不會跑都寫（沒電池也寫）");
            Eq(new MachineInfo().ButcherOutput + (new MachineInfo().ButcherStatus.IsEmpty ? 0 : 1), 0, "其他機器預設沒有屠宰機的數字與 ✓");
        }

        /// <summary>改過的兩條說明：en、zh、zh-Hant 逐字，6 種語言翻好、名詞照遊戲的字串表，不加新 key。</summary>
        static void Strings826()
        {
            string locDir = Loc.LocalizationDir;
            var langs = new[] { "en", "zh", "zh-Hant", "ru", "de", "ja", "fr", "es", "pl" };
            var csvs = langs.ToDictionary(l => l, l => ReadCsv(Path.Combine(locDir, l + ".csv")));
            var finals = new (string key, string en, string zh, string hant)[]
            {
                ("cfg_container_icons_tip",
                    "Show status icons on a container (such as a Machine Bay, a backpack, or an Animal Cage or Recirculating Aquaculture System with an Auto Butcher) for the machines inside it. When both the warning sign and Zz apply, only the warning sign shows; the check mark is added if any machine has something to collect or any Turbo Booster is ready (needs Status icons).\nOff = don't show\nWarning only = only the warning sign\nWarning and idle = the warning sign or Zz\nAll = the check mark too",
                    "箱子（例如机器区、背包，或装了自动屠宰机的动物笼、循环水养殖系统）里的机器有状态时，箱子上也显示状态图标。同时有警告和 Zz 时，优先显示警告；任何一台有东西可以收、或有涡轮增压器可以使用，就加上对勾（要打开“状态图标”）。\n不显示＝箱子上不显示图标\n只有警告＝只显示警告\n警告和闲置＝显示警告或 Zz\n全部＝也显示对勾",
                    "箱子（例如機器區、背包，或裝了自動屠宰機的動物籠、循環水養殖系統）裡的機器有狀態時，箱子上也顯示狀態圖示。同時有警告和 Zz 時，優先顯示警告；任何一台有東西可以收、或有渦輪增壓器可以使用，就加上勾號（要打開「狀態圖示」）。\n不顯示＝箱子上不顯示圖示\n只有警告＝只顯示警告\n警告和閒置＝顯示警告或 Zz\n全部＝也顯示勾號"),
                ("cfg_machine_output_tip",
                    "Show how many items are in a machine's output (Intake and Outlet Hoppers don't count). An Auto Butcher's count also shows on the Animal Cage or Recirculating Aquaculture System it is installed in.\nShort: {0}\nLong: {1}",
                    "机器的输出区有东西时，显示一共有几个（进料斗、出料斗不算）。装了自动屠宰机的动物笼、循环水养殖系统也显示屠宰机的成品数。\n短：{0}\n长：{1}",
                    "機器的輸出區有東西時，顯示一共有幾個（進料斗、出料斗不算）。裝了自動屠宰機的動物籠、循環水養殖系統也顯示屠宰機的成品數。\n短：{0}\n長：{1}"),
            };
            foreach (var (key, e, z, h) in finals)
            {
                Eq(csvs["en"].TryGetValue(key, out var ve) ? ve : null, e, $"en {key} 的定稿");
                Eq(csvs["zh"].TryGetValue(key, out var vz) ? vz : null, z, $"zh {key} 的定稿");
                Eq(csvs["zh-Hant"].TryGetValue(key, out var vh) ? vh : null, h, $"zh-Hant {key} 的定稿");
                CheckTranslated(csvs, key, e);
            }
            // 6 種語言：名詞照遊戲那個語言的字串表（item_auto_butcher_name、husbandry_cage_name、item_ras_name；句中照各 csv 的大小寫與詞形變化），
            // 兩條都寫到屠宰機、動物籠、養殖系統
            var words = new Dictionary<string, string[]>
            {
                ["de"] = new[] { "Auto-Schlachter", "Tierkäfig", "Aquakultursystem" },
                ["es"] = new[] { "carnicero automático", "jaula", "sistema de acuicultura recirculante" },
                ["fr"] = new[] { "boucher automatique", "cage à animaux", "système de circuit recirculé" },
                ["ja"] = new[] { "自動解体機", "動物の檻", "循環式養殖システム" },
                ["pl"] = new[] { "rzeźnik", "klatce na zwierzęta", "recyrkulacyjnym systemie akwakultury" },
                ["ru"] = new[] { "автобойн", "клетке для животных", "системе замкнутого цикла для аквакультуры" },
            };
            foreach (var kv in words)
                foreach (var key in new[] { "cfg_container_icons_tip", "cfg_machine_output_tip" })
                    foreach (var w in kv.Value)
                        Check(csvs[kv.Key][key].Contains(w), $"{kv.Key} {key} 寫到「{w}」");
            // 只改第一句：英文後面的句子、選項行和改之前一樣；成品數那行的例子行照舊在最後
            Check(csvs["en"]["cfg_container_icons_tip"].Contains(" for the machines inside it. When both the warning sign and Zz apply"), "en 在箱子上顯示機器圖示：第一句後面照舊");
            foreach (var lang in langs)
            {
                var rows = csvs[lang]["cfg_machine_output_tip"].Split('\n');
                Eq(rows.Length, 3, $"{lang} 成品數的說明：一行說明＋短、長兩行例子");
                Check(rows.Length == 3 && rows[1].Contains("{0}") && rows[2].Contains("{1}") && !rows[0].Contains("{"), $"{lang} 成品數的說明：加的那句在第一行、例子行照舊");
                Eq(csvs[lang]["cfg_container_icons_tip"].Split('\n').Length, 5, $"{lang} 在箱子上顯示機器圖示：一句說明＋四個選項（不變）");
            }
            // 填好的說明（9 種語言）：例子和資訊框畫的字一樣、沒有殘留的佔位符
            foreach (var lang in langs)
            {
                Loc.Use(lang);
                var s = LangStrings.For(lang);
                string tip = Tips.MachineOutput(s);
                Check(!tip.Contains('{') && !tip.StartsWith("cfg_", StringComparison.Ordinal), $"{lang} 成品數的說明填得進去");
                Check(!SettingDefs.ContainerIcons.Tip(s).Contains('{') && !SettingDefs.ContainerIcons.Tip(s).StartsWith("cfg_", StringComparison.Ordinal), $"{lang} 在箱子上顯示機器圖示的說明取得到");
            }
            Loc.Use(Lang.En);
            LangStrings.For(Lang.En);
            // 不加新 key：各語言的 key 集合由根目錄的 tools/locale_check.py 查（複數形式的 key 各語言數目不同，這裡不比個數）
        }

        /// <summary>
        /// 動物籠放在機器區這類箱子裡（BoxSummary.AddCage）：籠子上畫得出來的圖示，箱子上也一樣。籠子上的那份照 ItemReader.WithBox 的算法
        /// （箱子的那一份 ContainerStatus，和籠子自己的照動物那一邊換算再合併），箱子只裝這一個籠子時，每一種設定下兩邊的圖示都要相同。
        /// </summary>
        static void BoxedCage826()
        {
            var none = default(ItemStatus);
            var warn = new ItemStatus(StatusIcon.Warning, false);
            var done = new ItemStatus(StatusIcon.None, true);
            var turbo = MachineLogic.OtherStatus(OtherKind.DisposableTurbo, new OtherFacts { Owned = true });
            int cases = 0;
            foreach (var own in new[] { none, warn })                       // 籠子自己的：耐久低、飼料的 ⚠
                foreach (int rats in new[] { 0, 1, 30 })                    // 有 ⚠ 的老鼠
                    foreach (bool butcher in new[] { false, true })         // 插槽裡的屠宰機有東西
                        foreach (bool ready in new[] { false, true })       // 籠子裡放著一次性增壓器
                        {
                            var inner = new BoxSummary();
                            for (int i = 0; i < rats; i++) inner.AddAnimal(warn);
                            if (butcher) inner.AddOther(done);
                            if (ready) inner.AddOther(turbo, true);
                            var bay = new BoxSummary();
                            bool added = bay.AddCage(own, inner);
                            bool animal = !own.IsEmpty || rats > 0, machine = butcher || ready;
                            string what = $"籠子自己 {own}、老鼠 {rats}、屠宰機 {butcher}、增壓器 {ready}";
                            Eq(added, animal || machine, what + "：有東西才往外算");
                            Eq((bay.Animals, bay.AnimalWarning, bay.AnimalDone), animal ? (1, 1, 0) : (0, 0, 0), what + "：動物那一邊一個籠子只算一個");
                            Eq(bay.MachineSideCount, machine ? 1 : 0, what + "：機器那一邊一個籠子算一個");
                            foreach (bool w in new[] { true, false })
                                foreach (bool d in new[] { true, false })
                                    foreach (bool allTurbo in new[] { true, false })
                                        foreach (ContainerIconMode c in Enum.GetValues(typeof(ContainerIconMode)))
                                            foreach (AnimalIconMode a in Enum.GetValues(typeof(AnimalIconMode)))
                                            {
                                                var cfg = new IconSettings { Warning = w, Done = d, DisposableTurbo = allTurbo, Containers = c, Animals = a };
                                                var onCage = IconSettings.Merge(cfg.ContainerStatus(inner), cfg.AnimalStatus(own));
                                                Eq(cfg.Visible(cfg.ContainerStatus(bay)).ToString(), cfg.Visible(onCage).ToString(), $"{what}；⚠ {w}、✓ {d}、增壓器 {allTurbo}、機器 {c}、動物 {a}：機器區和籠子一樣");
                                                cases++;
                                            }
                        }
            Eq(cases, 2 * 3 * 2 * 2 * 8 * Enum.GetValues(typeof(ContainerIconMode)).Length * Enum.GetValues(typeof(AnimalIconMode)).Length, "每一種組合都比過");
            // 同一個機器區裡還有別的東西：各算各的、合在一起
            var both = new BoxSummary();
            both.Add(new ItemStatus(StatusIcon.Idle, false));
            var sick = new BoxSummary();
            sick.AddAnimal(warn);
            Check(both.AddCage(none, sick), "機器區：一台閒置的機器＋一籠有 ⚠ 的老鼠");
            Eq(new IconSettings().ContainerStatus(both).ToString(), "警告", "籠子的 ⚠ 蓋過機器的 💤");
            Eq(new IconSettings { Animals = AnimalIconMode.Off }.ContainerStatus(both).ToString(), "閒置", "動物那個不顯示：剩機器的 💤");
            // 每一種欄位都往外加，不漏（原版的籠子裡碰得到的是 Done、Ready、Minds，其他要別的 mod 的東西才會有）
            var full = new BoxSummary
            {
                Warning = 1, Idle = 2, IdleEmpty = 3, Done = 4, Machines = 5, Reactors = 6, Ready = 7, Others = 8, Minds = 9, DisposableReady = 10, Programmers = 11,
                AnimalWarning = 12, AnimalDone = 13, Animals = 14,
            };
            var outer = new BoxSummary();
            Check(outer.AddCage(none, full), "每一種都有的籠子：往外算");
            Eq((outer.Warning, outer.Idle, outer.IdleEmpty, outer.Done, outer.Reactors, outer.Ready, outer.Minds), (1, 2, 3, 4, 6, 7, 9), "往外加：⚠、閒置、空機器、完成、反應爐、就緒、心智重編程器");
            Eq((outer.DisposableReady, outer.Programmers), (10, 11), "往外加：一次性增壓器的就緒、模組編程器");
            Eq((outer.Machines, outer.Others), (0, 1), "機器那一邊：籠子算一個其他物品，不算機器");
            Eq((outer.AnimalWarning, outer.AnimalDone, outer.Animals), (1, 1, 1), "動物那一邊：一個籠子算一個");
            // BoxSummary 以後多了欄位，AddCage 要記得加：欄位數不一樣就在這裡提醒
            Eq(typeof(BoxSummary).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance).Length, 14, "BoxSummary 有 14 個欄位（多了的話 AddCage 與上面這幾項要跟著加）");
            // 空的籠子不多一項
            var empty = new BoxSummary();
            Check(!empty.AddCage(none, new BoxSummary()), "沒有圖示的籠子：箱子表不用多一項");
            Eq(empty, new BoxSummary(), "沒有圖示的籠子：什麼都不加");
        }

        /// <summary>碰 Unity 那一半的原始碼。</summary>
        static void Source826()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Src(string name) => File.ReadAllText(Path.Combine(root, "mod", "src", name));
            string Code(string raw) => Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", "");
            string reader = Code(Src("ItemReader.cs")), rules = Code(Src("MachineRules.cs")), scan = Code(Src("StoreScan.cs"));

            // 種類：屠宰機看 AUTO_BUTCHER_TAG，兩台壞掉的都不算
            string kindOf = Body(reader, "internal static OtherKind OtherKindOf(GameItem item)");
            Check(kindOf.Contains("case OtherKind.AutoButcher: return item.IsTag(MachineAutoButcher.AUTO_BUTCHER_TAG) && !item.IsTag(BrokenTag) ? kind : OtherKind.None;")
                && kindOf.Contains("case OtherKind.ChemFinisher: return item.IsTag(BrokenTag) ? OtherKind.None : kind;"), "OtherKindOf：屠宰機看 tag、壞掉的兩台都不算");
            // 事實：自己的、今晚會跑才讀輸出區
            Check(Body(reader, "internal static OtherFacts Facts(").Contains("return MachineRules.OutputFacts(item, -1, ctx);"), "Facts：兩台走 MachineRules.OutputFacts");
            string outputFacts = Body(rules, "internal static OtherFacts OutputFacts(");
            Check(outputFacts.Contains("bool runs = owned && ctx.RunsTonight(m);") && outputFacts.Contains("OutputCount = !runs ? 0 : count >= 0 ? count : OwnOutput(m)"),
                "OutputFacts：客人的不問全店、今晚不會跑的不讀輸出區");
            string own = Body(rules, "internal static int OwnOutput(GameItem m)");
            Check(own.Contains("int slot = MachineLogic.OutputSlot(m.identifier);") && own.Contains("OutputCount(Body(m, slot) as GameInventory)"), "OwnOutput：照 OutputSlot、和機器的成品數同一個 OutputCount");
            string hosted = Body(rules, "internal static GameItem HostedButcher(");
            Check(hosted.Contains("PanelSlot(host, storage)") && hosted.Contains("AnimalCage.GetButcherSlot(host)") && hosted.Contains("MachineRAS.GetButcherSlot(host)")
                && hosted.Contains("ItemReader.OtherKindOf(b) == OtherKind.AutoButcher"), "HostedButcher：先照順序找插槽（不配置），找不到才叫遊戲的；只認屠宰機");
            Check(hosted.IndexOf("PanelSlot(host, storage)", StringComparison.Ordinal) < hosted.IndexOf("GetButcherSlot", StringComparison.Ordinal), "HostedButcher：遊戲的 GetButcherSlot 是退路");
            // 圖示：「顯示完成圖示」關掉時不讀
            Check(Body(reader, "static ItemStatus OtherStatus(GameItem item, OtherKind kind, ReadContext ctx)")
                .Contains("if (MachineLogic.IsOutputMachine(kind) && ctx.IconSet != null && !ctx.IconSet.Done) return default;"), "OtherStatus：完成圖示關掉時兩台不讀");
            // 完整資訊那條路：兩台自己的分支在一般的非機器圖示前面；成品行一輪只讀一次
            string body = Body(reader, "static List<Line> ReadBody(");
            int branchAt = body.IndexOf("else if (MachineLogic.IsOutputMachine(other))", StringComparison.Ordinal);
            int generalAt = body.IndexOf("else if (other != OtherKind.None) status = OtherStatus(item, other, ctx);", StringComparison.Ordinal);
            Check(branchAt > 0 && generalAt > branchAt, "ReadBody：兩台自己的分支在一般的非機器圖示前面");
            string branch = branchAt > 0 && generalAt > branchAt ? body.Substring(branchAt, generalAt - branchAt) : "";
            Check(branch.Contains("var f = Facts(item, other, ctx);") && branch.Contains("status = MachineLogic.OtherStatus(other, f);"), "ReadBody：兩台自己的 ✓ 有填進 status（少了的話按住鍵時不見、常駐時還在）");
            Check(branch.Contains("if (ctx.Icons && (ctx.IconSet == null || ctx.IconSet.Done))") && branch.Contains("if (f.RunsTonight) count = f.OutputCount;")
                && branch.Contains("body = Rules.WithOutput(null, ctx.S, count >= 0 ? count : MachineRules.OwnOutput(item), ctx.D);"), "ReadBody：兩台的 ✓ 與成品行（讀過就不再讀）");
            Check(branch.Contains("if (ctx.D.MachineOutput)"), "ReadBody：兩台的成品行跟「顯示輸出區的成品數」");
            // 動物籠：成品行在 CageLines 後面（耐久那行由 WithExtras 接在最後）
            int cageLinesAt = body.IndexOf("body = FeedReader.CageLines(body, item, ctx);", StringComparison.Ordinal);
            int cageButcherAt = body.IndexOf("MachineRules.HostedButcher(item, MachineLogic.CageButcherStorage)", StringComparison.Ordinal);
            int mindAt = body.IndexOf("else if (other == OtherKind.MindReprogrammer)", StringComparison.Ordinal);
            Check(cageLinesAt > 0 && cageButcherAt > cageLinesAt && mindAt > cageButcherAt, "ReadBody：動物籠的成品行在飼料的行後面、籠子那一支裡");
            // 接在籠子原本的行後面（傳 null 會把耐久低、飼料、鼠肉蓋掉），數的是屠宰機、不是籠子
            Check(body.Contains("if (butcher != null) body = Rules.WithOutput(body, ctx.S, MachineRules.OwnOutput(butcher), ctx.D);"), "ReadBody：動物籠的成品行接在原本的行後面、數屠宰機的輸出區");
            // 自己的 ✓ 不照兩個下拉換算
            string withBox = Body(reader, "static ItemStatus WithBox(");
            int outputAt = withBox.IndexOf("if (MachineLogic.IsOutputMachine(MachineLogic.OtherKindOf(item.identifier))) return cfg.OutputMachineStatus(box, own);", StringComparison.Ordinal);
            int animalAt = withBox.IndexOf("return IconSettings.Merge(box, cfg.AnimalStatus(own));", StringComparison.Ordinal);
            Check(outputAt > 0 && animalAt > outputAt, "WithBox：兩台自己的 ✓ 照 OutputMachineStatus（只跟開關），其他照動物那一邊");
            // 養殖系統：屠宰機的成品數在提早回去之前讀，✓ 在今晚會跑才判斷
            string read = Body(rules, "internal static MachineInfo Read(GameItem m, ReadContext ctx)");
            int hostedAt = read.IndexOf("butcher = HostedButcher(m, MachineLogic.RasButcherStorage);", StringComparison.Ordinal);
            int earlyAt = read.IndexOf("if (kind == MachineKind.Other && !net && !noPower && !icons) return info;", StringComparison.Ordinal);
            int factsAt = read.IndexOf("var facts = new MachineFacts", StringComparison.Ordinal);
            int statusAt = read.IndexOf("info.ButcherStatus = MachineLogic.OtherStatus(OtherKind.AutoButcher, OutputFacts(butcher, butcherCount, ctx));", StringComparison.Ordinal);
            Check(hostedAt > 0 && earlyAt > hostedAt, "MachineRules.Read：養殖系統插槽裡的屠宰機在提早回去之前讀（成品行不管今晚會不會跑）");
            Check(read.Contains("if (butcher != null) butcherCount = OwnOutput(butcher);"), "MachineRules.Read：數的是屠宰機的輸出區、不是養殖系統的");
            Check(statusAt > factsAt && factsAt > 0 && read.Contains("if (butcherIcon && butcher != null && facts.RunsTonight)"), "MachineRules.Read：屠宰機的 ✓ 只在養殖系統今晚會跑時判斷");
            Check(read.Contains("bool butcherIcon = icons && kind == MachineKind.Ras && (ctx.IconSet == null || ctx.IconSet.ShowsHostedDone);")
                && read.Contains("if (kind == MachineKind.Ras && (ctx.D.MachineOutput || butcherIcon && ctx.RunsTonight(m)))")
                && read.Contains("if (ctx.D.MachineOutput) info.ButcherOutput = butcherCount;"), "MachineRules.Read：畫不出外面的 ✓、成品數也關著時不讀屠宰機");
            Check(!read.Contains("outputCount += butcherCount") && !Regex.IsMatch(read, @"info\.OutputCount\s*=\s*.*butcher"), "屠宰機的數不併進養殖系統自己的 OutputCount");
            // 畫的時候：屠宰機的 ✓ 照機器那一邊換算
            string machineStatus = Body(reader, "static ItemStatus MachineStatus(");
            Check(machineStatus.Contains("var butcher = m.ButcherStatus;") && machineStatus.Contains("ctx.IconSet.WithButcher(m.Status, animal, butcher)"), "MachineStatus：屠宰機的 ✓ 經 WithButcher");
            // 全店快照：養殖系統插槽裡的 ✓ 算進機器那一邊、不多算一台；兩台照其他物品那段 AddOther
            Check(scan.Contains("if (m != null && !m.ButcherStatus.IsEmpty) _rasButchers[item] = m.ButcherStatus;")
                && scan.Contains("if (_rasButchers.TryGetValue(item, out var butcher)) sum.AddRasButcher(butcher);"), "全店快照：機器區裡養殖系統插槽的屠宰機 AddRasButcher");
            Check(scan.Contains("_rasButchers = new Dictionary<GameItem, ItemStatus>();"), "全店快照：每次重算都清掉屠宰機的表");
            Check(scan.Contains("else sum.AddOther(st, kind == OtherKind.DisposableTurbo);") && scan.Contains("if (box == null || ItemReader.IsMachine(box) || ItemReader.IsRuinedMachine(box)) continue;"),
                "全店快照：兩台照其他物品那段記到直接裝它的箱子（養殖系統本身是機器、不記；報廢機器不記）");
            // 裝著屠宰機的動物籠放在機器區裡：籠子整份往外算（BoxedCage826、Part160Feed）
            // 名稱的分類不變（有自己視窗的照「顯示箱子名稱」）
            Check(reader.Contains("static NameKind NameKindOf(GameItem item) => Rules.NameKindOf(IsMachine(item), item.contentWindow != null);"), "名稱的分類不變");
        }

        /// <summary>
        /// 遊戲反編譯（主資料夾的 build/decompiled-1.0；讀得到才比，雲端與公開 repo 沒有）：輸出區、插槽的編號，與全店清單照往下找含插槽裡的物品。
        /// </summary>
        static void GameSource826()
        {
            string repo = Path.GetFullPath(Path.Combine(SourceDir(), "..", "..", "..", ".."));
            string dir = Path.Combine(repo, "build", "decompiled-1.0", "Assembly-CSharp");
            if (!Directory.Exists(dir)) return;
            string G(string name) { string p = Path.Combine(dir, name); return File.Exists(p) ? File.ReadAllText(p) : ""; }
            string butcher = G("MachineAutoButcher.cs"), cage = G("AnimalCage.cs"), ras = G("MachineRAS.cs"), chem = G("MachineChemFinisher.cs");
            if (butcher.Length == 0 || cage.Length == 0 || ras.Length == 0 || chem.Length == 0) return;
            Check(butcher.Contains("return MachineHelper.GetBodyStorage(machine, 0) as GameGridInventory;"), "遊戲：屠宰機的輸出區是儲存區 0");
            Check(butcher.Contains("public const string AUTO_BUTCHER_TAG = \"AUTO_BUTCHER_TAG\";") && butcher.Contains("public const string IDENTIFIER = \"auto_butcher\";"), "遊戲：屠宰機的 tag 與 identifier");
            Check(cage.Contains("return (MachineHelper.GetBodyStorage(cage, 2) as GridPixelElement)?.children.Find((GraphNodeStorage n) => n is GameSlotInventory) as GameSlotInventory;"),
                "遊戲：動物籠的屠宰機插槽是儲存區 2 的 GridPixelElement 裡的單格");
            Check(ras.Contains("return (MachineHelper.GetBodyStorage(machine, 5) as GridPixelElement)?.children.Find((GraphNodeStorage n) => n is GameSlotInventory) as GameSlotInventory;"),
                "遊戲：循環水養殖系統的屠宰機插槽是儲存區 5");
            // 成型機的儲存區：模組 4×4、容器單格、輸出 6×4，控制那一欄是按鈕與字
            int module = chem.IndexOf("\"mech_chem_finisher_label_module\"), gameGridInventory, \"module\")", StringComparison.Ordinal);
            int container = chem.IndexOf("\"mech_chem_finisher_label_container\"), gameSlotInventory, \"container\")", StringComparison.Ordinal);
            int output = chem.IndexOf("\"mech_chem_finisher_label_output\"), gameGridInventory2, \"output\")", StringComparison.Ordinal);
            Check(module > 0 && container > module && output > container && chem.Contains("GameGridInventory gameGridInventory2 = new GameGridInventory(6, 4);"),
                "遊戲：化學製劑成型機的面板是模組、容器、輸出（輸出是儲存區 2）");
            Check(!chem.Contains("SetupBatterySlot") && !butcher.Contains("SetupBatterySlot"), "遊戲：兩台沒有電池槽（mod 不當機器）");
            Check(butcher.Contains("machine.onCycleEndLateSlotItemFunc = delegate(GameItem self, GameInventory _, SlotMarker _)"), "遊戲：屠宰機每晚在 late 那一輪跑（全店清單裡的才跑）");
        }
    }
}
