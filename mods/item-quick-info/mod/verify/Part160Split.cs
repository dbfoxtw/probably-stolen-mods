using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 1.6.0 第 ④ 段測完：「箱子上的圖示」拆成機器、動物兩個設定（動物那一邊的換算、和機器那一邊的合併、動物籠與捕鼠夾自己的圖示、
    /// 循環水養殖系統拆成機器與動物兩部分、機器區裡的養殖系統、除錯 log 的箱子台數）、設定（56 個、狀態圖示頁 7 列、機器頁與動物頁的第一列、跨頁變灰）、
    /// 熱量的單位（中文 kcal）、照魚的食性寫飼料（混養缸兩行與兩群各自的天數、肉食＋植食、99+、只有肉食「肉」、只有植食「飼料」、分配器）、字（en、zh、zh-Hant 逐字），
    /// 和碰 Unity 那一半的原始碼。預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void Part160Split()
        {
            SplitAnimalSide();
            SplitMergeWithMachines();
            SplitCageAndTrap();
            SplitRas();
            SplitFeedLines();
            SplitFeedHerbivore();
            SplitUnit();
            SplitSettings();
            SplitStrings();
            SplitSource();
        }

        static readonly ItemStatus SWarn = new ItemStatus(StatusIcon.Warning, false), SDone = new ItemStatus(StatusIcon.None, true),
            SWarnDone = new ItemStatus(StatusIcon.Warning, true), SIdle = new ItemStatus(StatusIcon.Idle, false), SIdleEmpty = new ItemStatus(StatusIcon.Idle, false, true),
            SIdleDone = new ItemStatus(StatusIcon.Idle, true), SReady = new ItemStatus(StatusIcon.None, false, false, true);

        /// <summary>照決定 366 寫的動物那一邊：不顯示什麼都沒有；只有警告只留 ⚠；全部 ⚠ 與 ✓；⚠ 要警告開、✓ 要完成開；沒有 Zz。</summary>
        static ItemStatus WantAnimal(AnimalIconMode mode, bool warning, bool done, bool rawWarn, bool rawDone) =>
            mode == AnimalIconMode.Off ? default
                : new ItemStatus(warning && rawWarn ? StatusIcon.Warning : StatusIcon.None, done && rawDone && mode == AnimalIconMode.All);

        /// <summary>照決定 154 寫的合併：有 ⚠ 就是 ⚠，沒有才看 💤；任何一個 ✓ 就加 ✓；就緒照帶著。</summary>
        static ItemStatus WantMerge(ItemStatus a, ItemStatus b)
        {
            var icon = a.Icon == StatusIcon.Warning || b.Icon == StatusIcon.Warning ? StatusIcon.Warning
                : a.Icon == StatusIcon.Idle || b.Icon == StatusIcon.Idle ? StatusIcon.Idle : StatusIcon.None;
            return new ItemStatus(icon, a.Done || b.Done, false, a.Ready || b.Ready);
        }

        /// <summary>只比畫出來的（圖示、✓、就緒；空機器的記號在合併後不看）。</summary>
        static string Shown(ItemStatus s) => $"{s.Icon}/{s.Done}/{s.Ready}";

        /// <summary>結果再過 Visible 不會變：開關已經套過，Visible 只把就緒合成 ✓。</summary>
        static bool VisibleKeeps(IconSettings cfg, ItemStatus s)
        {
            var v = cfg.Visible(s);
            return v.Icon == s.Icon && v.Done == (s.Done || s.Ready);
        }

        /// <summary>動物那一邊的換算（AnimalStatus、AnimalBoxStatus）：3 種下拉 × 警告、完成開關 × 有沒有 ⚠／✓（再加 💤、就緒的原始值）全組合。</summary>
        static void SplitAnimalSide()
        {
            int n = 0;
            foreach (AnimalIconMode mode in Enum.GetValues(typeof(AnimalIconMode)))
                foreach (bool w in new[] { true, false })
                    foreach (bool d in new[] { true, false })
                        foreach (IdleIconMode idle in Enum.GetValues(typeof(IdleIconMode)))
                            foreach (bool rw in new[] { true, false })
                                foreach (bool rd in new[] { true, false })
                                {
                                    var cfg = new IconSettings { Animals = mode, Warning = w, Done = d, Idle = idle };
                                    string where = $"動物 {mode}、警告 {w}、完成 {d}、閒置 {idle}、原始 ⚠{rw} ✓{rd}";
                                    var raw = new ItemStatus(rw ? StatusIcon.Warning : StatusIcon.None, rd);
                                    var want = WantAnimal(mode, w, d, rw, rd);
                                    Eq(Shown(cfg.AnimalStatus(raw)), Shown(want), $"動物那一邊（{where}）");
                                    Check(VisibleKeeps(cfg, cfg.AnimalStatus(raw)), $"動物那一邊再過 Visible 不變（{where}）");
                                    var box = new BoxSummary { AnimalWarning = rw ? 2 : 0, AnimalDone = rd ? 1 : 0, Animals = 3 };
                                    Eq(Shown(cfg.AnimalBoxStatus(box)), Shown(want), $"箱子表的動物台數（{where}）");
                                    // 💤 一律拿掉（動物沒有 Zz）：原始值是 💤 時照沒有 ⚠ 算
                                    var idleRaw = new ItemStatus(StatusIcon.Idle, rd, false, true);
                                    Eq(Shown(cfg.AnimalStatus(idleRaw)), Shown(WantAnimal(mode, w, d, false, rd)), $"動物那一邊的 💤、就緒拿掉（{where}）");
                                    n++;
                                }
            Eq(n, 3 * 2 * 2 * 3 * 2 * 2, "動物那一邊的組合數");
            // 要不要查、畫不畫得出 ⚠（ShowsAnimals、AnimalWarns）
            foreach (AnimalIconMode mode in Enum.GetValues(typeof(AnimalIconMode)))
                foreach (bool w in new[] { true, false })
                    foreach (bool d in new[] { true, false })
                    {
                        var cfg = new IconSettings { Animals = mode, Warning = w, Done = d };
                        bool shows = mode != AnimalIconMode.Off && (w || d && mode == AnimalIconMode.All);
                        Eq(cfg.ShowsAnimals, shows, $"ShowsAnimals（{mode}、警告 {w}、完成 {d}）");
                        bool anyDrawn = !cfg.AnimalStatus(SWarn).IsEmpty || !cfg.AnimalStatus(SDone).IsEmpty;
                        Eq(anyDrawn, shows, $"不查的組合一定畫不出來、要查的至少一種畫得出來（{mode}、警告 {w}、完成 {d}）");
                        Eq(cfg.AnimalWarns, w && mode != AnimalIconMode.Off, $"AnimalWarns（{mode}、警告 {w}）");
                        Eq(cfg.AnimalWarns, cfg.AnimalStatus(SWarn).Icon == StatusIcon.Warning, $"AnimalWarns 和換算出 ⚠ 一致（{mode}、警告 {w}、完成 {d}）");
                    }
            Check(new IconSettings().Animals == AnimalIconMode.All, "IconSettings 的預設：動物那個全部（和拆開以前一樣）");
        }

        /// <summary>
        /// 兩邊合併（ContainerStatus）：機器那一邊 4 種下拉 × 三個開關（閒置三選一）× 增壓器開關 × 機器的 ⚠／💤／空機器的 💤／✓／就緒，
        /// 和動物那一邊 3 種下拉 × 動物的 ⚠／✓：各自換算好再合併。
        /// </summary>
        static void SplitMergeWithMachines()
        {
            var samples = new List<BoxSummary>();
            foreach (int warn in new[] { 0, 1 })
                foreach (int idle in new[] { 0, 1 })
                    foreach (int empty in new[] { 0, 1 })
                        foreach (int done in new[] { 0, 1 })
                            foreach (int ready in new[] { 0, 1 })
                                foreach (int aw in new[] { 0, 1 })
                                    foreach (int ad in new[] { 0, 1 })
                                        samples.Add(new BoxSummary
                                        {
                                            Warning = warn, Idle = idle, IdleEmpty = empty, Done = done, Ready = ready, Machines = warn + idle + empty + done,
                                            AnimalWarning = aw, AnimalDone = ad, Animals = aw + ad,
                                        });
            int n = 0;
            foreach (ContainerIconMode cm in Enum.GetValues(typeof(ContainerIconMode)))
                foreach (AnimalIconMode am in Enum.GetValues(typeof(AnimalIconMode)))
                    foreach (bool w in new[] { true, false })
                        foreach (IdleIconMode idle in Enum.GetValues(typeof(IdleIconMode)))
                            foreach (bool d in new[] { true, false })
                                foreach (bool t in new[] { true, false })
                                {
                                    var cfg = new IconSettings { Containers = cm, Animals = am, Warning = w, Idle = idle, Done = d, TurboReady = t };
                                    foreach (var b in samples)
                                    {
                                        var machine = cfg.BoxStatus(b);
                                        var animal = WantAnimal(am, w, d, b.AnimalWarning > 0, b.AnimalDone > 0);
                                        var got = cfg.ContainerStatus(b);
                                        string where = $"機器 {cm}、動物 {am}、警告 {w}、閒置 {idle}、完成 {d}、就緒 {t}、箱子 {b}";
                                        Eq(Shown(got), Shown(WantMerge(machine, animal)), $"兩邊合併（{where}）");
                                        Check(VisibleKeeps(cfg, got), $"合併的結果再過 Visible 不變（{where}）");
                                        // 機器那一邊不看動物的台數
                                        var noAnimals = b;
                                        noAnimals.AnimalWarning = noAnimals.AnimalDone = noAnimals.Animals = 0;
                                        Check(cfg.BoxStatus(noAnimals).Equals(machine), $"機器那一邊不看動物的台數（{where}）");
                                        n++;
                                    }
                                }
            Eq(n, 4 * 3 * 2 * 3 * 2 * 2 * samples.Count, "兩邊合併的組合數");
            // 決定 366 討論時舉的例子
            var bay = new BoxSummary();
            bay.Add(SIdle);
            bay.AddAnimal(SWarn);
            Eq(new IconSettings { Warning = false }.ContainerStatus(bay).ToString(), "閒置", "警告關：機器 💤＋一隻今晚會死的魚 → 💤（不是什麼都沒有）");
            Eq(new IconSettings().ContainerStatus(bay).ToString(), "警告", "預設：機器 💤＋魚 ⚠ → ⚠");
            Eq(new IconSettings { Animals = AnimalIconMode.Off }.ContainerStatus(bay).ToString(), "閒置", "動物那個不顯示：只剩機器的 💤");
            Eq(new IconSettings { Containers = ContainerIconMode.Off }.ContainerStatus(bay).ToString(), "警告", "機器那個不顯示：只剩魚的 ⚠");
            Eq(new IconSettings { Containers = ContainerIconMode.WarningOnly }.ContainerStatus(bay).ToString(), "警告", "機器那個只有警告：💤 拿掉、魚的 ⚠ 照畫");
            var turbo = new BoxSummary();
            turbo.AddOther(MachineLogic.OtherStatus(OtherKind.DisposableTurbo, new OtherFacts { Owned = true }));
            turbo.AddAnimal(SDone);
            var noDone = new IconSettings { Done = false, TurboReady = true };
            var got2 = noDone.ContainerStatus(turbo);
            Check(got2.Ready && !got2.Done, "完成圖示關掉：魚的 ✓ 拿掉、一次性增壓器的就緒照帶著（不併進 Done）");
            Eq(noDone.Visible(got2).ToString(), "完成", "Runner 的 Visible 把就緒畫成 ✓");
            Eq((turbo.Others, turbo.Ready, turbo.Animals, turbo.AnimalDone), (1, 1, 1, 1), "一次性增壓器在機器那一邊（Others、Ready），魚在動物那一邊");
            Eq(new IconSettings { Animals = AnimalIconMode.Off }.ContainerStatus(turbo).ToString(), "就緒", "動物那個不顯示：一次性增壓器的就緒照畫（增壓器跟機器那個）");
            Eq(new IconSettings { Containers = ContainerIconMode.WarningAndIdle }.ContainerStatus(turbo).ToString(), "完成", "機器那個警告和閒置：增壓器的就緒拿掉、魚的 ✓ 照畫");
            // Merge 本身
            Eq(IconSettings.Merge(SIdleEmpty, default).ToString(), "閒置（空機器）", "合併：只有空機器的 💤 時帶著記號");
            Eq(IconSettings.Merge(SIdleEmpty, SIdle).ToString(), "閒置", "合併：有一份不是空機器的 💤 就不帶記號");
            Eq(IconSettings.Merge(SIdle, SWarn).ToString(), "警告", "合併：有 ⚠ 就是 ⚠");
            Eq(IconSettings.Merge(SReady, SDone).ToString(), "完成＋就緒", "合併：✓ 與就緒各自帶著");
            Eq(IconSettings.Merge(default, default).ToString(), "無", "合併：都沒有");
        }

        /// <summary>動物籠、捕鼠夾自己的圖示：算動物那一邊，跟著「在箱子上顯示動物圖示」，機器那個不影響。照 ItemReader.WithBox 的做法算。</summary>
        static void SplitCageAndTrap()
        {
            ItemStatus WithBox(IconSettings cfg, ItemStatus own, ItemStatus box) => own.IsEmpty ? box : IconSettings.Merge(box, cfg.AnimalStatus(own));
            foreach (ContainerIconMode cm in Enum.GetValues(typeof(ContainerIconMode)))
                foreach (AnimalIconMode am in Enum.GetValues(typeof(AnimalIconMode)))
                {
                    var cfg = new IconSettings { Containers = cm, Animals = am };
                    string where = $"機器 {cm}、動物 {am}";
                    // 籠子的耐久低 ⚠：動物那個不顯示時不畫，只有警告／全部時畫
                    Eq(WithBox(cfg, SWarn, default).ToString(), am == AnimalIconMode.Off ? "無" : "警告", $"動物籠耐久低（{where}）");
                    // 捕鼠夾自己的 ✓：只有全部時畫
                    Eq(WithBox(cfg, SDone, default).ToString(), am == AnimalIconMode.All ? "完成" : "無", $"捕鼠夾抓到老鼠（{where}）");
                    // 籠子的飼料 ⚠ 和耐久低一起：一個 ⚠
                    Eq(WithBox(cfg, IconSettings.Merge(SWarn, SWarn), default).ToString(), am == AnimalIconMode.Off ? "無" : "警告", $"耐久低＋飼料 ⚠（{where}）");
                }
            // 警告圖示關掉：耐久低不畫、箱子上機器的 💤 不被蓋掉
            Eq(WithBox(new IconSettings { Warning = false }, SWarn, SIdle).ToString(), "閒置", "警告關：籠子的耐久低拿掉、箱子的 💤 留著");
            Eq(WithBox(new IconSettings { Done = false }, SDone, default).ToString(), "無", "完成關：捕鼠夾的 ✓ 不畫");
            // 籠子裡的老鼠（箱子表的動物那一邊）也跟著動物那個
            var cage = new BoxSummary();
            cage.AddAnimal(MachineLogic.OtherStatus(OtherKind.Rat, new OtherFacts { Owned = true, RatWarning = true }));
            foreach (AnimalIconMode am in Enum.GetValues(typeof(AnimalIconMode)))
                Eq(new IconSettings { Animals = am, Containers = ContainerIconMode.Off }.ContainerStatus(cage).ToString(), am == AnimalIconMode.Off ? "無" : "警告",
                    $"籠子裡挨餓的老鼠：動物 {am}、機器那個不顯示");
        }

        /// <summary>循環水養殖系統拆成機器、動物兩部分：IconSettings.WithAnimals 全組合、決定 366 討論時的例子、機器區裡的養殖系統。</summary>
        static void SplitRas()
        {
            var machines = new[] { default, SWarn, SIdle, SIdleEmpty, SDone, SWarnDone, SIdleDone };
            var animals = new[] { default, SWarn, SDone, SWarnDone };
            int n = 0;
            foreach (AnimalIconMode am in Enum.GetValues(typeof(AnimalIconMode)))
                foreach (bool w in new[] { true, false })
                    foreach (IdleIconMode idle in Enum.GetValues(typeof(IdleIconMode)))
                        foreach (bool d in new[] { true, false })
                        {
                            var cfg = new IconSettings { Animals = am, Warning = w, Idle = idle, Done = d };
                            foreach (var m in machines)
                                foreach (var a in animals)
                                {
                                    bool showIdle = idle == IdleIconMode.All || idle == IdleIconMode.ExceptEmpty && !m.EmptyIdle;
                                    var machine = new ItemStatus(m.Icon == StatusIcon.Warning && w || m.Icon == StatusIcon.Idle && showIdle ? m.Icon : StatusIcon.None, m.Done && d);
                                    var want = WantMerge(machine, WantAnimal(am, w, d, a.Icon == StatusIcon.Warning, a.Done));
                                    var got = cfg.WithAnimals(m, a);
                                    string where = $"動物 {am}、警告 {w}、閒置 {idle}、完成 {d}、機器 {m}、動物的部分 {a}";
                                    Eq(Shown(got), Shown(want), $"養殖系統（{where}）");
                                    Check(VisibleKeeps(cfg, got), $"養殖系統再過 Visible 不變（{where}）");
                                    n++;
                                }
                        }
            Eq(n, 3 * 2 * 3 * 2 * 7 * 4, "養殖系統的組合數");
            var off = new IconSettings { Animals = AnimalIconMode.Off };
            Eq(off.WithAnimals(SWarn, SWarn).ToString(), "警告", "機器 ⚠（缺電）＋動物那個不顯示：照樣 ⚠（機器優先）");
            Eq(off.WithAnimals(default, SWarn).ToString(), "無", "機器沒事＋魚 ⚠＋動物那個不顯示：沒有");
            Eq(new IconSettings { Animals = AnimalIconMode.WarningOnly }.WithAnimals(default, SDone).ToString(), "無", "鱘魚懷卵 ✓：動物那個只有警告時沒有");
            Eq(new IconSettings { Animals = AnimalIconMode.All }.WithAnimals(default, SDone).ToString(), "完成", "鱘魚懷卵 ✓：動物那個全部時有");
            Eq(new IconSettings { Warning = false }.WithAnimals(SIdle, SWarn).ToString(), "閒置", "警告關：機器的 💤（沒有活魚）不被魚的 ⚠ 蓋掉");
            Eq(new IconSettings { Animals = AnimalIconMode.Off }.WithAnimals(SIdleEmpty, default).ToString(), "無", "空機器的 💤 照「空機器除外」拿掉");
            Eq(new IconSettings { Idle = IdleIconMode.All }.WithAnimals(SIdleEmpty, SDone).ToString(), "閒置＋完成", "閒置全部：空機器的 💤＋鱘魚 ✓");
            // 拆開以前的合併（沒給設定時 ItemReader.MachineStatus 照舊用 MergeIntoRas）
            Eq(FishRules.MergeIntoRas(SIdle, 1, 0).ToString(), "警告", "沒給設定：兩個直接併（和拆開以前一樣）");
            Eq(FishRules.MergeIntoRas(default, 0, 1).ToString(), "完成", "WithFish 回的原始動物部分：只有懷卵 → ✓");
            // 機器區裡的養殖系統：機器的部分照 Add、動物的部分只記動物那一邊的 ⚠ ✓（AddRasAnimal：不重複算成一台機器，也不算成一個動物）
            var bay = new BoxSummary();
            bay.Add(SIdle);
            bay.AddRasAnimal(SWarnDone);
            Eq((bay.Machines, bay.Idle, bay.Warning, bay.Done, bay.AnimalWarning, bay.AnimalDone, bay.Animals), (1, 1, 0, 0, 1, 1, 0),
                "機器區裡的養殖系統：機器 1 台（💤），動物的 ⚠ ✓ 另外記、動物的個數不算");
            Eq(new IconSettings().ContainerStatus(bay).ToString(), "警告＋完成", "機器區：機器 💤＋缸裡 ⚠ ✓ → ⚠＋✓");
            Eq(new IconSettings { Animals = AnimalIconMode.Off }.ContainerStatus(bay).ToString(), "閒置", "機器區、動物那個不顯示：只剩機器的 💤");
            Eq(new IconSettings { Containers = ContainerIconMode.Off }.ContainerStatus(bay).ToString(), "警告＋完成", "機器區、機器那個不顯示：只剩缸裡的 ⚠ ✓");
            Eq(new IconSettings { Animals = AnimalIconMode.WarningOnly }.ContainerStatus(bay).ToString(), "警告", "機器區、動物那個只有警告：⚠");
            var bay2 = new BoxSummary();
            bay2.Add(SWarn);
            bay2.AddRasAnimal(SWarn);
            Eq(new IconSettings { Animals = AnimalIconMode.Off }.ContainerStatus(bay2).ToString(), "警告", "機器區、養殖系統機器的部分 ⚠：動物那個不顯示也照樣 ⚠");
            Eq(bay.ToString(), "警告 0、閒置 1、空機器 0、完成 0（1 台）、動物（警告 1、完成 1）", "全店核對的字：只有養殖系統的動物部分時不寫個數、⚠ ✓ 接在最後");
            var bayFish = bay;
            bayFish.AddAnimal(SWarn);
            Eq(bayFish.ToString(), "警告 0、閒置 1、空機器 0、完成 0（1 台）、動物 1 個（警告 2、完成 1）", "全店核對的字：缸外的魚算一個，⚠ ✓ 含養殖系統的");
            Check(!bay.Equals(bayFish) && !bay.Equals(new BoxSummary { Machines = 1, Idle = 1 }), "全店核對：養殖系統的動物部分照樣比（Animals 是 0 也比得出差別）");
            Eq(new BoxSummary { Warning = 1, Machines = 2 }.ToString(), "警告 1、閒置 0、空機器 0、完成 0（2 台）", "沒有動物時和以前的字一樣");
            SplitBoxNote(bay);
            var x = new BoxSummary();
            x.AddAnimal(SWarn);
            var y = new BoxSummary();
            y.AddAnimal(SDone);
            Check(!x.Equals(y) && x.Equals(x), "全店核對：動物的 ⚠、✓ 台數分開比");
            var z = new BoxSummary();
            z.AddAnimal(new ItemStatus(StatusIcon.Idle, false, false, true));
            Eq((z.AnimalWarning, z.AnimalDone, z.Animals, z.Idle, z.Ready), (0, 0, 1, 0, 0), "動物那一邊不記 💤 與就緒");
        }

        /// <summary>
        /// 除錯 log 的箱子台數（審查後）：機器那一邊（BoxSummary.MachineSideCount）與動物那一邊（Animals）分開寫；
        /// 機器區裡有魚狀態的養殖系統只算一台機器，一籠老鼠不寫成「機器 N 台」。ras＝SplitRas 的機器區（一台養殖系統、缸裡 ⚠ ✓）。
        /// </summary>
        static void SplitBoxNote(BoxSummary ras)
        {
            string Note(BoxSummary b) => Rules.BoxIconNote(b.MachineSideCount, b.Animals);
            Eq(Rules.BoxIconNote(3, 2), "（箱子，機器 3 台、動物 2 個）", "除錯 log：機器與動物都有");
            Eq(Rules.BoxIconNote(3, 0), "（箱子，機器 3 台）", "除錯 log：沒有動物時和以前逐字相同");
            Eq(Rules.BoxIconNote(0, 30), "（箱子，動物 30 個）", "除錯 log：只有動物時不寫機器 0 台");
            Eq(Rules.BoxIconNote(0, 0), "", "除錯 log：不是箱子不接");
            // 一籠 30 隻有 ⚠ 的老鼠
            var cage = new BoxSummary();
            for (int i = 0; i < 30; i++) cage.AddAnimal(MachineLogic.OtherStatus(OtherKind.Rat, new OtherFacts { Owned = true, RatWarning = true }));
            Eq((cage.MachineSideCount, Note(cage)), (0, "（箱子，動物 30 個）"), "籠子裡 30 隻老鼠：動物 30 個（不是機器 30 台）");
            // 機器、今晚爆炸的反應爐、一次性增壓器算機器那一邊；缸外的魚、捕鼠夾算動物那一邊
            var mixed = new BoxSummary();
            mixed.Add(SIdle);
            mixed.AddReactor();
            mixed.AddOther(MachineLogic.OtherStatus(OtherKind.DisposableTurbo, new OtherFacts { Owned = true }));
            mixed.AddAnimal(SWarn);
            mixed.AddAnimal(MachineLogic.OtherStatus(OtherKind.MouseTrap, new OtherFacts { Owned = true, TrapCaught = true }));
            Eq(Note(mixed), "（箱子，機器 3 台、動物 2 個）", "除錯 log：機器 1＋反應爐 1＋增壓器 1、缸外的魚 1＋捕鼠夾 1");
            // 機器區裡有魚狀態的養殖系統：機器 1 台，不另外算成一個動物
            Check(ras.AnimalWarning > 0 && ras.Animals == 0, "前提：機器區裡的養殖系統有動物的 ⚠、動物的個數是 0");
            Eq(Note(ras), "（箱子，機器 1 台）", "除錯 log：機器區裡有魚狀態的養殖系統只算一台機器");
            var rasAndFish = ras;
            rasAndFish.Add(SWarn);
            rasAndFish.AddAnimal(SWarn);
            Eq(Note(rasAndFish), "（箱子，機器 2 台、動物 1 個）", "除錯 log：養殖系統＋另一台機器＋缸外的一隻魚");
            Eq(Rules.BoxIconsNote(2), "（其中箱子 2 組）", "除錯 log：「其中箱子 B 組」照舊");
        }

        /// <summary>照魚的食性寫飼料。</summary>
        static void SplitFeedLines()
        {
            // 例一：鰻＋羅非魚，肉先用完（FeedFishSimulation 的那缸）：肉食第二晚吃不到、雜食撐 20 晚
            var a = FeedRules.Summarize(Group(true, false, new[] { FishEater(FeedDiet.Omnivore, 525f, 50f, 700f), FishEater(FeedDiet.Carnivore, 600f, 100f, 800f) },
                new[] { Bin(other: 1000, meat: 150) }), true);
            Check(a.Mixed && a.HasCarnivore && a.MeatNights == 1 && a.FeedNights == 20 && a.Nights == 1 && a.Tonight == FeedReason.None, "例一：混養、肉 1 晚、飼料 20 晚、整體 1 晚、今晚吃得到");
            var (a1, a2) = HostAll(EnL, "kcal", a);
            Check(a1.Text == "Meat 150kcal (1d)" && a1.Color == LineColor.Orange, "例一第一行：Meat 150kcal (1d)、橘字（1～3 晚）");
            Check(a2.HasValue && a2.Value.Text == "Feed 1000kcal (20d)" && a2.Value.Color == LineColor.White, "例一第二行：Feed 1000kcal (20d)、白字");
            var (h1, h2) = HostAll(HantL, "kcal", a);
            Eq((h1.Text, h2.Value.Text), ("肉 150kcal (1天)", "飼料 1000kcal (20天)"), "例一繁中");
            var (s1, s2) = HostAll(HansL, "kcal", a);
            Eq((s1.Text, s2.Value.Text), ("肉 150kcal (1天)", "饲料 1000kcal (20天)"), "例一簡中");
            Check(!FeedRules.ReasonLine(EnL, a.Tonight).HasValue, "例一：今晚吃得到、沒有原因行");
            // 例二：羅非魚先吃不到（鰻排前面抽光 100 的肉、雜食同一晚沒得吃；鰻第二晚才吃不到）
            var b = FeedRules.Summarize(Group(true, false, new[] { FishEater(FeedDiet.Carnivore, 600f, 100f, 800f), FishEater(FeedDiet.Omnivore, 525f, 50f, 700f) },
                new[] { Bin(meat: 100) }), true);
            Check(b.Mixed && b.MeatNights == 1 && b.FeedNights == 0 && b.Nights == 0 && b.Tonight == FeedReason.NoFeed, "例二：肉 1 晚、飼料 0 晚、今晚缺飼料");
            var (b1, b2) = HostAll(EnL, "kcal", b);
            Check(b1.Text == "Meat 100kcal (1d)" && b1.Color == LineColor.Orange && b2.Value.Text == "Feed 0kcal (0d)" && b2.Value.Color == LineColor.Red,
                "例二：Meat 100kcal (1d) 橘、Feed 0kcal (0d) 紅（每行各自上色）");
            Eq(FeedRules.ReasonLine(EnL, b.Tonight).Value.Text, "No feed", "例二：原因照舊（今晚有一隻吃不到）");
            // 兩行加起來＝缸裡吃得到的全部（分配器三桶＋袋子＋肉＋其他食物）
            var c = FeedRules.Summarize(Group(true, false, new[] { FishEater(FeedDiet.Omnivore, 600f, 50f, 700f), FishEater(FeedDiet.Carnivore, 700f, 50f, 800f) },
                new[] { Bin(other: 1000, meat: 2000, feed: 3000) }, new[] { Food(500, bag: true), Food(200, meat: true), Food(100) }), true);
            Check(c.MeatKcal == 2200 && c.NonMeatKcal == 4600 && c.Kcal == 6800 && c.MeatKcal + c.NonMeatKcal == c.Kcal, "混養缸：肉 2200（桶＋肉類食物）＋飼料 4600（其他、魚飼料、袋子、不是肉的食物）＝6800");
            // 插在混養缸的分配器：它自己的肉、它自己的其他＋魚飼料，天數照那一缸
            var (d1, d2) = BinAll(EnL, "kcal", Bin(other: 1000, meat: 150, feed: 300), a);
            Eq((d1.Text, d2.HasValue ? d2.Value.Text : null), ("Meat 150kcal (1d)", "Feed 1300kcal (20d)"), "分配器在混養缸：兩行、熱量是它自己的");
            // 只有肉食魚：一行、「肉」
            var carn = FeedRules.Summarize(Group(true, false, new[] { FishEater(FeedDiet.Carnivore, 600f, 100f, 800f) }, new[] { Bin(other: 10000, meat: 150) }), true);
            var (c1, c2) = HostAll(EnL, "kcal", carn);
            Check(c1.Text == "Meat 150kcal (1d)" && !c2.HasValue && !carn.Mixed, "只有肉食魚：一行 Meat 150kcal (1d)");
            Eq(HostAll(HantL, "kcal", carn).first.Text, "肉 150kcal (1天)", "只有肉食魚（繁中）");
            var (cb, cb2) = BinAll(EnL, "kcal", Bin(other: 10000, meat: 150), carn);
            Check(cb.Text == "Meat 150kcal (1d)" && !cb2.HasValue, "只有肉食魚的分配器：一行、肉、它自己的肉");
            // 只有植食魚（別的 mod 才有）：一行、「飼料」
            var herb = FeedRules.Summarize(Group(true, false, new[] { FishEater(FeedDiet.Herbivore, 450f, 50f, 700f) }, new[] { Bin(other: 1000, meat: 500) }), true);
            Check(herb.Nights == 19 && !herb.Mixed && herb.Kcal == 1000, "只有植食魚：熱量不算肉 1000、撐 19 晚");
            Eq(AmountAll(EnL, "kcal", herb.Kcal, herb).Text, "Feed 1000kcal (19d)", "只有植食魚：加「飼料」");
            Eq(AmountAll(HantL, "kcal", herb.Kcal, herb).Text, "飼料 1000kcal (19天)", "只有植食魚（繁中）");
            // 只有雜食、雜食＋植食：一行、不加前綴
            var omni = FeedRules.Summarize(Group(true, false, new[] { FishEater(FeedDiet.Omnivore, 600f, 50f, 700f) }, new[] { Bin(other: 1000, meat: 500) }), true);
            Check(!omni.Mixed && FeedRules.SinglePrefix(EnL, omni) == null && AmountAll(EnL, "kcal", omni.Kcal, omni).Text.StartsWith("1500kcal ("), "只有雜食魚：不加前綴、熱量含肉");
            var omniHerb = FeedRules.Summarize(Group(true, false, new[] { FishEater(FeedDiet.Omnivore, 600f, 50f, 700f), FishEater(FeedDiet.Herbivore, 600f, 50f, 700f) },
                new[] { Bin(other: 1000, meat: 500) }), true);
            Check(!omniHerb.Mixed && FeedRules.SinglePrefix(EnL, omniHerb) == null && !HostAll(EnL, "kcal", omniHerb).second.HasValue, "雜食＋植食（沒有肉食）：一行、不加前綴");
            var carnHerb = FeedRules.Summarize(Group(true, false, new[] { FishEater(FeedDiet.Carnivore, 700f, 50f, 800f), FishEater(FeedDiet.Herbivore, 600f, 50f, 700f) },
                new[] { Bin(other: 1000, meat: 500) }), true);
            Check(carnHerb.Mixed && HostAll(EnL, "kcal", carnHerb).second.HasValue, "肉食＋植食也是混養：兩行");
            // 老鼠、沒有會吃的動物：照舊
            var rats = FeedRules.Summarize(Group(false, true, new[] { RatEater(425f) }, new[] { Bin(other: 40000, feed: 500) }), true);
            Check(!rats.Mixed && !rats.HasCarnivore && FeedRules.SinglePrefix(EnL, rats) == null, "老鼠：不是混養、不加前綴");
            Eq(HostAll(EnL, "kcal", rats).first.Text, "40000kcal (99+d)", "老鼠：總數 − 魚飼料、一行");
            Eq(BinAll(EnL, "kcal", Bin(other: 40000, feed: 500), rats).first.Text, "40000kcal (99+d)", "老鼠的分配器：一行、不加前綴");
            var empty = FeedRules.Summarize(Group(true, false, new FeedEater[0], new[] { Bin(other: 1000, meat: 300) }), true);
            var (e1, e2) = HostAll(EnL, "kcal", empty);
            Check(e1.Text == "1300kcal" && !e2.HasValue && !empty.Mixed, "沒有會吃的動物：只寫熱量、不加前綴、不寫天數");
            // 沒有動物的那一群的晚數是 NightsCap
            Check(carn.FeedNights == FeedRules.NightsCap && rats.MeatNights == FeedRules.NightsCap && empty.MeatNights == FeedRules.NightsCap && empty.FeedNights == FeedRules.NightsCap,
                "沒有動物的那一群：晚數是 NightsCap");
            // 只算今晚（只有警告、常駐那條路）：兩群都只看第一晚
            var tonight = FeedRules.Summarize(Group(true, false, new[] { FishEater(FeedDiet.Omnivore, 525f, 50f, 700f), FishEater(FeedDiet.Carnivore, 600f, 100f, 800f) },
                new[] { Bin(other: 1000, meat: 150) }), false);
            Check(!tonight.Full && tonight.MeatNights == 1 && tonight.FeedNights == 1 && tonight.Tonight == FeedReason.None, "只算今晚：兩群都是 1（今晚都吃得到）");
            // 養殖系統的行序：液量、純度、濾材之後是肉、飼料兩行，再來成品、電
            var filter = new FilterInfo();
            filter.Add(400, 1000);
            var m = new MachineInfo
            {
                Power = PowerKind.Battery, Energy = 41, Filters = filter, Water = Water(4000000, 9852), OutputCount = 2,
                FeedLine = a1, FeedLine2 = a2,
            };
            Eq(Join(Rules.MachineLines(EnL, m, All)), "Filter 400 / 98.5% / 4000ml / Meat 150kcal (1d) / Feed 1000kcal (20d) / Output 2 / 41kJ", "養殖系統：肉那行在前、飼料那行接著，在濾材後、成品與電前");
        }

        /// <summary>
        /// 肉食＋植食的混養缸（審查後補的）：兩群各自的晚數（植食的只抽肉以外的、肉食的只抽肉，誰先用完都測）、天數到上限（99+）時兩行的字與白字、
        /// 兩行的熱量加起來＝全部。肉食魚 600／每晚 100／上限 800（扣完低於 600 才吃、補到 680），植食魚 600／每晚 50／上限 700（低於 525 才吃、補到 595）。
        /// </summary>
        static void SplitFeedHerbivore()
        {
            FeedOutcome Tank(int other, int meat, int feed = 0, FeedFood[] foods = null) =>
                FeedRules.Summarize(Group(true, false, new[] { FishEater(FeedDiet.Carnivore, 600f, 100f, 800f), FishEater(FeedDiet.Herbivore, 600f, 50f, 700f) },
                    new[] { Bin(other: other, meat: meat, feed: feed) }, foods), true);
            FeedGroup Raw(int other, int meat) =>
                Group(true, false, new[] { FishEater(FeedDiet.Carnivore, 600f, 100f, 800f), FishEater(FeedDiet.Herbivore, 600f, 50f, 700f) }, new[] { Bin(other: other, meat: meat) });
            string Lines((Line first, Line? second) l) => l.first.Text + "｜" + l.first.Color + "｜" + (l.second.HasValue ? l.second.Value.Text + "｜" + l.second.Value.Color : "-");

            // 肉先用完：肉 400 撐到第 4 晚（180、100、100、最後 20 剛好補到 600），植食照肉以外的 300 撐到第 8 晚（95、100、100、最後 5 算吃到）
            Eq(Sim2(Raw(300, 400)), (4, FeedReason.None, 4, 8), "肉食＋植食、肉先用完：肉食 4 晚、植食 8 晚（植食不碰肉）");
            var meatFirst = Tank(300, 400);
            Check(meatFirst.Mixed && meatFirst.MeatKcal == 400 && meatFirst.NonMeatKcal == 300 && meatFirst.Kcal == 700, "肉食＋植食、肉先用完：肉 400＋飼料 300＝全部 700");
            Eq(Lines(HostAll(EnL, "kcal", meatFirst)), "Meat 400kcal (4d)｜White｜Feed 300kcal (8d)｜White", "肉食＋植食、肉先用完：兩行各自的天數");
            // 反過來：肉以外的先用完（植食 105 撐到第 4 晚），肉 1000 撐到第 10 晚（肉食不碰肉以外的）
            Eq(Sim2(Raw(105, 1000)), (4, FeedReason.None, 10, 4), "肉食＋植食、飼料先用完：肉食 10 晚、植食 4 晚（肉食不碰飼料）");
            var feedFirst = Tank(105, 1000);
            Check(feedFirst.MeatKcal + feedFirst.NonMeatKcal == feedFirst.Kcal && feedFirst.Kcal == 1105, "肉食＋植食、飼料先用完：肉 1000＋飼料 105＝全部 1105");
            Eq(Lines(HostAll(EnL, "kcal", feedFirst)), "Meat 1000kcal (10d)｜White｜Feed 105kcal (4d)｜White", "肉食＋植食、飼料先用完：兩行各自的天數");
            // 兩行都到上限
            var both = Tank(100000, 100000);
            Check(both.MeatNights == FeedRules.NightsCap && both.FeedNights == FeedRules.NightsCap && both.Nights == FeedRules.NightsCap && both.Tonight == FeedReason.None,
                "兩群都撐超過 99 晚：兩個晚數都是 NightsCap");
            Eq(Lines(HostAll(EnL, "kcal", both)), "Meat 100000kcal (99+d)｜White｜Feed 100000kcal (99+d)｜White", "兩行都到上限：99+、白字");
            var (bh1, bh2) = HostAll(HantL, "kcal", both);
            Eq((bh1.Text, bh2.Value.Text), ("肉 100000kcal (99+天)", "飼料 100000kcal (99+天)"), "兩行都到上限（繁中）");
            var (bs1, bs2) = HostAll(HansL, "kcal", both);
            Eq((bs1.Text, bs2.Value.Text), ("肉 100000kcal (99+天)", "饲料 100000kcal (99+天)"), "兩行都到上限（簡中）");
            Eq(Lines(BinAll(EnL, "kcal", Bin(other: 2000, meat: 3000, feed: 500), both)), "Meat 3000kcal (99+d)｜White｜Feed 2500kcal (99+d)｜White",
                "兩行都到上限的分配器：熱量是它自己的、天數 99+、白字");
            // 只有飼料那行到上限（肉 150 只撐 1 晚）
            var onlyFeed = Tank(100000, 150);
            Check(onlyFeed.MeatNights == 1 && onlyFeed.FeedNights == FeedRules.NightsCap && onlyFeed.Nights == 1, "只有植食撐超過 99 晚：肉 1 晚、飼料 NightsCap、整體 1 晚");
            Eq(Lines(HostAll(EnL, "kcal", onlyFeed)), "Meat 150kcal (1d)｜Orange｜Feed 100000kcal (99+d)｜White", "只有飼料那行到上限：肉那行橘、飼料那行 99+ 白字");
            Check(onlyFeed.MeatKcal + onlyFeed.NonMeatKcal == onlyFeed.Kcal && onlyFeed.Kcal == 100150, "只有飼料那行到上限：兩行加起來＝全部 100150");
            // 只有肉那行到上限（肉以外的 100 只撐 4 晚）
            var onlyMeat = Tank(100, 100000);
            Check(onlyMeat.MeatNights == FeedRules.NightsCap && onlyMeat.FeedNights == 4 && onlyMeat.Nights == 4, "只有肉食撐超過 99 晚：肉 NightsCap、飼料 4 晚、整體 4 晚");
            Eq(Lines(HostAll(EnL, "kcal", onlyMeat)), "Meat 100000kcal (99+d)｜White｜Feed 100kcal (4d)｜White", "只有肉那行到上限：肉那行 99+ 白字");
            Eq(HostAll(HantL, "kcal", onlyMeat).first.Text, "肉 100000kcal (99+天)", "只有肉那行到上限（繁中）");
            // 兩行加起來＝全部（分配器三桶＋缸裡的袋子、肉、其他食物；植食與肉食的聯集就是全部）
            var withFood = Tank(300, 400, 200, new[] { Food(50, bag: true), Food(30, meat: true), Food(20) });
            Check(withFood.MeatKcal == 430 && withFood.NonMeatKcal == 570 && withFood.Kcal == 1000, "肉食＋植食、缸裡有食物：肉 430（桶＋肉類食物）＋飼料 570（其他、魚飼料、袋子、不是肉的食物）＝1000");
            var (w1, w2) = HostAll(EnL, "kcal", withFood);
            Check(w1.Text.StartsWith("Meat 430kcal (") && w2.Value.Text.StartsWith("Feed 570kcal ("), "肉食＋植食、缸裡有食物：兩行的熱量");
        }

        /// <summary>熱量的單位：中文一律 kcal，其他語言照遊戲的。</summary>
        static void SplitUnit()
        {
            foreach (var (code, game, want) in new[]
            {
                ("zh", "千卡", "kcal"), ("zh", null, "kcal"), ("zh-Hans", "千卡", "kcal"), ("zh-Hant", "千卡", "kcal"),
                ("en", "kcal", "kcal"), ("fr", "cal", "cal"), ("ru", "ккал", "ккал"), ("de", "kcal", "kcal"), ("ja", "kcal", "kcal"),
                ("en", null, null), (null, "kcal", "kcal"), (null, null, null),
            })
                Eq(FeedRules.UnitFor(code, game), want, $"UnitFor({code ?? "null"}, {game ?? "null"})");
            Check(FeedRules.ForcesKcal("zh") && !FeedRules.ForcesKcal("ja") && !FeedRules.ForcesKcal(null) && !FeedRules.ForcesKcal(""), "ForcesKcal：只有 zh 開頭");
            // 說明的例子跟著同一個來源（Tips.FeedUnit 交給 FeedReader.UnitText，這裡照它的做法給假的遊戲字）
            var oldUnit = Tips.FeedUnit;
            try
            {
                Tips.FeedUnit = () => FeedRules.UnitFor(Loc.Code, Loc.Code == "zh" ? "千卡" : Loc.Code == "fr" ? "cal" : "kcal");
                Loc.Use(Lang.ZhHans);
                Eq(Tips.FeedExample(HansL), "12000kcal (15天)", "簡中的例子：12000kcal (15天)");
                Loc.Use(Lang.ZhHant);
                Eq(Tips.FeedExample(HantL), "12000kcal (15天)", "繁中的例子：12000kcal (15天)");
                Check(Tips.ShowFeed(HantL).Contains("例如12000kcal (15天)。"), "繁中顯示飼料的說明：例如12000kcal (15天)");
                Loc.Use("fr");
                var fr = LangStrings.For("fr");
                Check(Tips.FeedExample(fr).StartsWith("12000cal ("), "法文照遊戲的 cal");
            }
            finally
            {
                Tips.FeedUnit = oldUnit;
                Loc.Use(Lang.En);
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>設定：63 個（加特殊模組名稱、1.8.0 加水分收集器裝滿才打勾、物品頁四個與飼料那行顯示）、狀態圖示頁 7 列、機器頁第一列與渦輪增壓器、動物頁第一列、新設定的預設與讀寫、跨頁變灰、恢復預設。</summary>
        static void SplitSettings()
        {
            var all = SettingDefs.All;
            Eq(all.Count, 92, "設定共 92 個（加魚的體重和肉量、老鼠的體重，加掃描器頁的四格，1.11.0 第二段加槍械頁的 8 列，1.12.0 加液體頁的顯示液體名稱，1.12.0 第二段加物品頁的顯示違禁品等級、顯示密碼解序器晶片種類，1.13.0 加槍械頁的顯示槍械口徑，1.13.0 第二段加一般頁的顯示1×1物品的資訊、物品頁的顯示哪些模組效果；加文字粗細；1.14.0 加液體量單位、電量單位；1.14.0 第 3 段加資訊框位置；1.14.0 第 4 段加顯示水的等級、模組的字；加物品頁的顯示釀酒前的狀態）");
            Eq(string.Join(",", all.Where(d => d.Page == SettingPage.Icons).Select(d => d.Key)),
                "StatusIcons,StatusIconPosition,StatusIconBackground,StatusIconOpacity,ShowWarningIcon,ShowIdleIcon,ShowDoneIcon", "狀態圖示頁 7 列與順序");
            var machines = all.Where(d => d.Page == SettingPage.Machines).Select(d => d.Key).ToList();
            Eq(machines.Count, 13, "機器頁 13 列（1.8.0 加冰箱、水分收集器，心智重編程器從物品頁搬來，加顯示模組編程器）");
            Eq(machines[0], "ContainerIcons", "機器頁第一列：在箱子上顯示機器圖示");
            Eq(machines.IndexOf("ShowTurboReadyIcon"), machines.IndexOf("ShowReactor") + 1, "顯示渦輪增壓器就緒圖示在「顯示反應爐」下面");
            var animals = all.Where(d => d.Page == SettingPage.Animals).Select(d => d.Key).ToList();
            Eq(animals.Count, 8, "動物頁 8 列（加飼料那行顯示，加魚的體重和肉量）");
            Eq(animals[0], "AnimalContainerIcons", "動物頁第一列：在箱子上顯示動物圖示");
            var d0 = SettingDefs.AnimalContainerIcons;
            Check(d0.IsChoice && d0.Key == "AnimalContainerIcons" && d0.Page == SettingPage.Animals && d0.Default == (int)AnimalIconMode.All, "新設定：三選一、key AnimalContainerIcons、動物頁、預設全部");
            Eq(string.Join(",", d0.Choices), "Off,WarningOnly,All", "存的名稱照宣告順序（下拉的順序）");
            Eq(string.Join(",", Enum.GetNames(typeof(AnimalIconMode))), "Off,WarningOnly,All", "AnimalIconMode 的順序");
            Check(!SettingDefs.AffectsSnapshot(d0) && !SettingDefs.AffectsSnapshot(SettingDefs.ContainerIcons), "兩個箱子上的圖示都不影響全店快照（畫的時候才換算）");
            Eq(SettingDefs.ContainerIcons.Key, "ContainerIcons", "機器那個的 key 照舊（玩家的值留著）");
            foreach (var (lang, labels) in new[] { (Lang.En, "Off,Warning only,All"), (Lang.ZhHans, "不显示,只有警告,全部"), (Lang.ZhHant, "不顯示,只有警告,全部") })
            {
                Loc.Use(lang);
                Eq(string.Join(",", d0.ChoiceLabels.Select(f => f())), labels, $"{lang} 選項的字用現成的 opt_dont_show／opt_warning_only／opt_all");
            }
            Loc.Use(Lang.En);
            // 讀寫：舊的 settings.json 沒有這個 key 用預設；ContainerIcons 存著的值照讀、不影響新設定
            var problems = new List<string>();
            var v = SettingValues.Parse(new Dictionary<string, string> { ["ContainerIcons"] = "WarningOnly" }, problems);
            Check(v.Get(d0) == (int)AnimalIconMode.All && v.Get(SettingDefs.ContainerIcons) == (int)ContainerIconMode.WarningOnly && problems.Count == 0,
                "舊的 settings.json：ContainerIcons 照讀、新設定用預設（全部）、不記問題");
            var notes = new List<string>();
            var old = SettingValues.FromOldConfig(new Dictionary<string, string> { ["AnimalContainerIcons"] = "" }, problems, notes);
            Check(old.Get(d0) == (int)AnimalIconMode.All && problems.Count == 0 && notes.Count == 0, "舊的 ModConfig（探測到 \"\"）：用預設");
            foreach (var (text, want) in new[] { ("Off", AnimalIconMode.Off), (" warningonly ", AnimalIconMode.WarningOnly), ("ALL", AnimalIconMode.All) })
            {
                problems.Clear();
                var p = SettingValues.Parse(new Dictionary<string, string> { ["AnimalContainerIcons"] = text }, problems);
                Check(p.Get(d0) == (int)want && problems.Count == 0, $"讀「{text}」：{want}");
                var written = p.Entries().ToDictionary(e => e.key, e => e.kind == SettingKind.Toggle ? (e.value != 0 ? "true" : "false") : e.name);
                Eq(written["AnimalContainerIcons"], want.ToString(), $"{want} 寫出去的是名稱");
                Eq(SettingValues.Parse(written, problems).Get(d0), (int)want, $"{want} 寫出讀回一樣");
            }
            foreach (var bad in new[] { "1", "true", "WarningAndIdle", "Warning" })
            {
                problems.Clear();
                var p = SettingValues.Parse(new Dictionary<string, string> { ["AnimalContainerIcons"] = bad }, problems);
                Check(p.Get(d0) == (int)AnimalIconMode.All && problems.SequenceEqual(new[] { $"AnimalContainerIcons＝{bad}" }), $"壞值「{bad}」：退回預設、記一行");
            }
            // 恢復預設跟著列所在的頁
            var r = new SettingValues();
            r.Set(d0, (int)AnimalIconMode.Off);
            r.Set(SettingDefs.ContainerIcons, (int)ContainerIconMode.Off);
            r.Set(SettingDefs.ShowTurboReadyIcon, 0);
            Eq(r.ResetPage(SettingPage.Icons), 0, "恢復狀態圖示頁：搬走的三列不動");
            Eq(r.ResetPage(SettingPage.Machines), 2, "恢復機器頁：在箱子上顯示機器圖示、渦輪增壓器就緒圖示回到預設");
            Check(r.Get(d0) == (int)AnimalIconMode.Off, "恢復機器頁不動動物頁");
            Eq(r.ResetPage(SettingPage.Animals), 1, "恢復動物頁：在箱子上顯示動物圖示回到全部");
            // 變灰：三列在「狀態圖示」是不顯示時不能用，其他頁其他列不受影響
            foreach (var (mode, enabled) in new[] { (StatusIconMode.Off, false), (StatusIconMode.WithKey, true), (StatusIconMode.Always, true) })
            {
                v = new SettingValues();
                v.Set(SettingDefs.StatusIcons, (int)mode);
                foreach (var d in new[] { SettingDefs.ContainerIcons, SettingDefs.ShowTurboReadyIcon, SettingDefs.AnimalContainerIcons })
                    Eq(SettingDeps.IsEnabled(d, v.Get), enabled, $"狀態圖示＝{mode}：{d.Key}（在{d.Page}頁）{(enabled ? "能用" : "變灰")}");
                // 水分收集器裝滿才打勾（1.8.0）另外跟著「狀態圖示」與「顯示完成圖示」（Part160Window.GreyOutRules 測）
                Eq(SettingDeps.IsEnabled(SettingDefs.MoistureFarmFullOnly, v.Get), enabled, $"狀態圖示＝{mode}：MoistureFarmFullOnly {(enabled ? "能用" : "變灰")}");
                foreach (var d in all.Where(x => x.Page != SettingPage.Icons && x.Page != SettingPage.Rats && x.Page != SettingPage.Names && x.Page != SettingPage.Water
                    && x != SettingDefs.ContainerIcons && x != SettingDefs.ShowTurboReadyIcon && x != SettingDefs.AnimalContainerIcons && x != SettingDefs.MoistureFarmFullOnly))
                    Check(SettingDeps.IsEnabled(d, v.Get), $"狀態圖示＝{mode}：{d.Key} 不受影響");
            }
            Eq(SettingDeps.IconDependents.Length, 9, "IconDependents：狀態圖示頁 6 列＋別頁 3 列");
            Eq(string.Join(",", SettingDeps.IconDependents.Skip(6).Select(d => d.Key)), "ContainerIcons,ShowTurboReadyIcon,AnimalContainerIcons", "別頁的 3 列");
            Check(SettingDeps.IconDependents.Take(6).All(d => d.Page == SettingPage.Icons), "前 6 列在狀態圖示頁");
        }

        /// <summary>字：en、zh、zh-Hant 和定稿逐字一樣；6 種語言翻好了；說明的選項行和下拉一樣；資訊框的前綴。</summary>
        static void SplitStrings()
        {
            string locDir = Loc.LocalizationDir;
            var langs = new[] { "en", "zh", "zh-Hant", "ru", "de", "ja", "fr", "es", "pl" };
            var csvs = langs.ToDictionary(l => l, l => ReadCsv(Path.Combine(locDir, l + ".csv")));
            var finals = new (string key, string en, string zh, string hant)[]
            {
                ("cfg_container_icons", "Show machine icons on containers", "在箱子上显示机器图标", "在箱子上顯示機器圖示"),
                ("cfg_container_icons_tip",
                    "Show status icons on a container (such as a Machine Bay, a backpack, or an Animal Cage or Recirculating Aquaculture System with an Auto Butcher) for the machines inside it. When both the warning sign and Zz apply, only the warning sign shows; the check mark is added if any machine has something to collect or any Turbo Booster is ready (needs Status icons).\nOff = don't show\nWarning only = only the warning sign\nWarning and idle = the warning sign or Zz\nAll = the check mark too",
                    "箱子（例如机器区、背包，或装了自动屠宰机的动物笼、循环水养殖系统）里的机器有状态时，箱子上也显示状态图标。同时有警告和 Zz 时，优先显示警告；任何一台有东西可以收、或有涡轮增压器可以使用，就加上对勾（要打开“状态图标”）。\n不显示＝箱子上不显示图标\n只有警告＝只显示警告\n警告和闲置＝显示警告或 Zz\n全部＝也显示对勾",
                    "箱子（例如機器區、背包，或裝了自動屠宰機的動物籠、循環水養殖系統）裡的機器有狀態時，箱子上也顯示狀態圖示。同時有警告和 Zz 時，優先顯示警告；任何一台有東西可以收、或有渦輪增壓器可以使用，就加上勾號（要打開「狀態圖示」）。\n不顯示＝箱子上不顯示圖示\n只有警告＝只顯示警告\n警告和閒置＝顯示警告或 Zz\n全部＝也顯示勾號"),
                ("cfg_animal_container_icons", "Show animal icons on containers", "在箱子上显示动物图标", "在箱子上顯示動物圖示"),
                ("cfg_animal_container_icons_tip",
                    "Show status icons on a container (such as an Animal Cage, a Recirculating Aquaculture System or a backpack) for the fish and rats inside it, such as starving rats or fish that will die tonight; Animal Cages with low durability also get the warning sign. The check mark is added when a Mouse Trap caught a rat or a sturgeon is carrying eggs (needs Status icons).\nOff = don't show\nWarning only = only the warning sign\nAll = the check mark too",
                    "箱子（例如动物笼、循环水养殖系统、背包）里的鱼或老鼠需要处理时，箱子上也显示警告，例如挨饿的老鼠、今晚会死的鱼；动物笼耐久低也显示警告。捕鼠夹抓到老鼠、鲟鱼怀卵时加上对勾（要打开“状态图标”）。\n不显示＝箱子上不显示动物的图标\n只有警告＝只显示警告\n全部＝也显示对勾",
                    "箱子（例如動物籠、循環水養殖系統、背包）裡的魚或老鼠需要處理時，箱子上也顯示警告，例如挨餓的老鼠、今晚會死的魚；動物籠耐久低也顯示警告。捕鼠夾抓到老鼠、鱘魚懷卵時加上勾號（要打開「狀態圖示」）。\n不顯示＝箱子上不顯示動物的圖示\n只有警告＝只顯示警告\n全部＝也顯示勾號"),
                // 決定 566 起改成三選一的說明（加的「要打開狀態圖示」照留）
                ("cfg_turbo_ready_icon_tip",
                    "Show a check mark on Turbo Boosters that are ready to use: Advanced and Hypertech ones when their status is Ready. Disposable ones have no status; with All they always show it, and so do boxes holding them (needs Status icons).",
                    "涡轮增压器可以使用时显示对勾：高级、超科技涡轮增压器在状态是“就绪”时显示；一次性涡轮增压器没有状态，选“全部”时一直显示，放着它的箱子也一样（要打开“状态图标”）。",
                    "渦輪增壓器可以使用時顯示勾號：高級、超科技渦輪增壓器在狀態是「就緒」時顯示；一次性渦輪增壓器沒有狀態，選「全部」時一直顯示，放著它的箱子也一樣（要打開「狀態圖示」）。"),
                ("info_prefix_feed", "Feed", "饲料", "飼料"),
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
                var opts = csvs[lang];
                string sep = OptionSep(lang);
                var rows = csvs[lang]["cfg_animal_container_icons_tip"].Split('\n');
                Eq(rows.Length, 4, $"{lang} 在箱子上顯示動物圖示的說明：一句＋三個選項");
                string[] keys = { "opt_dont_show", "opt_warning_only", "opt_all" };
                for (int i = 0; i < keys.Length; i++)
                    Check(rows.Length > i + 1 && rows[i + 1].StartsWith(opts[keys[i]] + sep), $"{lang} 動物那個的說明第 {i + 2} 行用下拉的「{opts[keys[i]]}」");
                foreach (var word in new[] { "default", "Default", "默认", "預設", "预设" })
                    Check(!csvs[lang]["cfg_animal_container_icons_tip"].Contains(word) && !csvs[lang]["cfg_container_icons_tip"].Contains(word), $"{lang} 箱子上的圖示的說明不寫「{word}」");
            }
            // 資訊框的前綴
            foreach (var (s, want) in new[] { (EnL, "Feed"), (En, "Feed"), (HansL, "饲料"), (Hans, "饲料"), (HantL, "飼料"), (Hant, "飼料") })
                Eq(s.Feed, want, $"Strings.Feed：{want}（長短一樣）");
            Check(EnL.Meat == "Meat" && HantL.Meat == "肉", "Strings.Meat 照舊");
            // 名稱與說明取得到（9 種語言、沒有殘留的 key）
            foreach (var lang in langs)
            {
                Loc.Use(lang);
                var s = LangStrings.For(lang);
                foreach (var d in new[] { SettingDefs.ContainerIcons, SettingDefs.AnimalContainerIcons, SettingDefs.ShowTurboReadyIcon })
                    Check(!d.Label().StartsWith("cfg_") && !d.Tip(s).StartsWith("cfg_") && !d.Tip(s).Contains('{'), $"{lang} {d.Key} 有名稱與說明");
            }
            Loc.Use(Lang.En);
            LangStrings.For(Lang.En);
        }

        /// <summary>碰 Unity 那一半的原始碼。</summary>
        static void SplitSource()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Src(string name) => File.ReadAllText(Path.Combine(root, "mod", "src", name));
            string Code(string raw) => Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", "");
            string reader = Code(Src("ItemReader.cs")), scan = Code(Src("StoreScan.cs")), settings = Code(Src("Settings.cs"));
            Check(settings.Contains("Animals = (AnimalIconMode)Get(SettingDefs.AnimalContainerIcons),"), "ReadIcons 讀在箱子上顯示動物圖示");
            string machineStatus = Body(reader, "static ItemStatus MachineStatus(");
            Check(machineStatus.Contains("if (animal.IsEmpty) return m.Status;") && machineStatus.Contains("ctx.IconSet != null ? ctx.IconSet.WithAnimals(m.Status, animal)")
                && machineStatus.Contains("FishRules.MergeIntoRas(m.Status, animal.Icon == StatusIcon.Warning ? 1 : 0, animal.Done ? 1 : 0)"),
                "MachineStatus：動物的部分有東西時照設定合併，沒給設定時直接併（和拆開以前一樣）");
            Check(Body(reader, "static List<Line> ReadBody(").Contains("status = MachineStatus(m, ctx);") && Body(reader, "internal static ItemStatus ReadStatus(").Contains("return m != null ? MachineStatus(m, ctx) : default;"),
                "完整資訊、常駐兩條路的機器都經 MachineStatus");
            Check(!Regex.IsMatch(reader, @"status = m\.Status;|\? m\.Status :"), "畫的時候不再直接拿機器自己的部分");
            Check(scan.Contains("_status[item] = m != null ? m.Status : default;") && scan.Contains("if (m != null && !m.AnimalStatus.IsEmpty) _rasAnimals[item] = m.AnimalStatus;"),
                "全店快照：機器狀態存機器的部分，養殖系統動物的部分另外存");
            Check(scan.Contains("sum.Add(kv.Value);") && scan.Contains("if (_rasAnimals.TryGetValue(item, out var animal)) sum.AddRasAnimal(animal);"),
                "全店快照：機器區裡的養殖系統，機器的部分 Add、動物的部分 AddRasAnimal（不再算成一個動物）");
            Check(scan.Contains("if (MachineLogic.IsAnimal(kind)) sum.AddAnimal(st);") && scan.Contains("else sum.AddOther(st, kind == OtherKind.DisposableTurbo);"),
                "全店快照：魚、老鼠、動物籠、捕鼠夾算動物那一邊，一次性增壓器算機器那一邊");
            Check(!Code(Src("FeedRules.cs")).Contains("MeatLimited") && !Code(Src("FeedRules.cs")).Contains("HostKcal") && !Code(Src("FeedRules.cs")).Contains("WithFeedWarning"),
                "拿掉受肉限制（被取代）與籠子 ⚠ 併進機器那一邊的寫法");
            Check(!Code(Src("Rules.cs")).Contains("WithOwn("), "拿掉 WithOwn（自己的圖示照動物那一邊換算）");
            Check(Code(Src("Rules.cs")).Contains("if (m.FeedLine2.HasValue) lines.Add(m.FeedLine2.Value);"), "MachineLines：混養缸的第二行");
            // 除錯 log 的箱子台數（審查後）：Runner 兩條路都看機器與動物兩個數字
            string runner = Code(Src("Runner.cs"));
            Check(runner.Contains("int inBox = ctx.BoxMachines, inBoxAnimals = ctx.BoxAnimals;") && runner.Contains("{Rules.BoxIconNote(inBox, inBoxAnimals)}")
                && runner.Contains("if (iconsDrawn && inBox + inBoxAnimals > 0) boxIcons++;") && runner.Contains("if (iconsDrawn && iconCtx.BoxMachines + iconCtx.BoxAnimals > 0) boxIcons++;"),
                "Runner：除錯 log 寫機器與動物兩個數字，「其中箱子 B 組」看兩個加起來（只有動物的箱子也算）");
        }
    }
}
