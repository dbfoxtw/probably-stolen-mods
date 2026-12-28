using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 1.6.0 第 ③ 段：老鼠的狀態字（嚴重程度的順序（每一對相鄰的）、顏色、
    /// 生病與朊病毒病的三種設定 × 血清、擁擠 1/2/3）、懷孕接在狀態後面、免疫力低下用 mod 自己的字、
    /// ⚠（每個條件、客人的、屍體、看每個條件不只寫出來的那個）、資訊框的行（四個開關、HP 在第一行、沒有第一行時接在狀態那行、HP 的邊界）、
    /// 基因（七項 × 勾選、位數與去尾端 0、四捨五入的中間值、顏色門檻、平均／最佳／最差不看掃描器、三選一 × 絕育 × 勾幾項）、基因的全名、
    /// 動物籠（耐久那行、耐久低的 ⚠ 與原因行）、捕鼠夾（✓）、自己的圖示和箱子上的圖示合併、BoxSummary、老鼠頁的 5 個設定（開發中的舊值退回預設）與 Flags 的存法、
    /// 10 個分頁、說明（en、zh、zh-Hant 的定稿、9 種語言的例子和資訊框一樣），
    /// 和碰 Unity 那一半的原始碼（TagFloat／TagInt／TagString、擁擠等級每格一輪一次、基因快取、常駐那條路不配置、生病與朊病毒病的 ⚠ 設定三條路都拿得到、
    /// 不看基因掃描器、設定視窗的捲動區；1.13.0 起「顯示哪些基因」的子清單寫全名的那一半）。
    /// 預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void Part160Rats()
        {
            RatStatusOrder();
            RatIcons();
            RatDispenser();
            RatLines();
            RatSwitches();
            RatGeneNumbers();
            RatGeneColors();
            RatGeneValues();
            RatGeneLines();
            RatGeneNames();
            RatModStatusWords();
            RatCageAndTrap();
            RatMergeAndBoxes();
            RatSettings();
            RatFlags();
            RatStrings();
            RatTips();
            RatWrap();
            RatSource();
            // 決定 801～807：死老鼠寫體重、朊病毒病
            RatCarcass();
        }

        /// <summary>沒事的成鼠：自己的、雄性 5 天 322g、健康滿（上限 100）、免疫 30、不擠。</summary>
        static RatFacts AdultRat() => new RatFacts
        {
            Owned = true, Sex = AnimalSex.Male, Age = 5, WeightGrams = 322, Health = 100f, MaxHealth = 100f, Immunity = 30f,
        };

        static RatFacts WithRat(RatFacts f, Func<RatFacts, RatFacts> change) => change(f);

        static readonly RatAlertMode[] AlertModes = { RatAlertMode.Off, RatAlertMode.Text, RatAlertMode.Warning };

        /// <summary>狀態字的順序與顏色（挨餓 → 生病 → 擁擠 2、3 → 朊病毒病 → 免疫力低下 → 擁擠 1；懷孕不是狀態）。</summary>
        static void RatStatusOrder()
        {
            var ok = AdultRat();
            var t = RatAlertMode.Text;
            Eq(RatRules.StatusOf(ok, t, t), RatStatus.None, "沒事的成鼠：沒有狀態（成熟、免疫力強不寫）");
            Eq(string.Join(",", Enum.GetNames(typeof(RatStatus))), "None,Starving,Diseased,OvercrowdingSevere,Prion,Immunocompromised,Overcrowding",
                "RatStatus 照嚴重程度排、沒有懷孕");
            var cases = new (string what, RatFacts f, RatStatus st, LineColor color)[]
            {
                ("挨餓", WithRat(ok, f => { f.Starving = true; return f; }), RatStatus.Starving, LineColor.Orange),
                ("生病", WithRat(ok, f => { f.Diseased = true; return f; }), RatStatus.Diseased, LineColor.Red),
                ("擁擠 1 級", WithRat(ok, f => { f.Overcrowding = 1; return f; }), RatStatus.Overcrowding, LineColor.Red),
                ("擁擠 2 級", WithRat(ok, f => { f.Overcrowding = 2; return f; }), RatStatus.OvercrowdingSevere, LineColor.Red),
                ("擁擠 3 級", WithRat(ok, f => { f.Overcrowding = 3; return f; }), RatStatus.OvercrowdingSevere, LineColor.Red),
                ("免疫力低下（24.9）", WithRat(ok, f => { f.Immunity = 24.9f; return f; }), RatStatus.Immunocompromised, LineColor.Orange),
                ("免疫力剛好 25 不算低下", WithRat(ok, f => { f.Immunity = 25f; return f; }), RatStatus.None, LineColor.White),
                ("朊病毒病", WithRat(ok, f => { f.Prion = true; return f; }), RatStatus.Prion, LineColor.Red),
                ("懷孕不是狀態（另外接在狀態後面）", WithRat(ok, f => { f.Pregnant = true; f.PregnancyDays = 2; f.GestationDays = 3; return f; }), RatStatus.None, LineColor.White),
                ("生病的懷孕鼠寫生病（懷孕另外接）", WithRat(ok, f => { f.Pregnant = true; f.Diseased = true; return f; }), RatStatus.Diseased, LineColor.Red),
                ("朊病毒病的懷孕鼠寫朊病毒病", WithRat(ok, f => { f.Pregnant = true; f.Prion = true; return f; }), RatStatus.Prion, LineColor.Red),
                ("朊病毒病又免疫力低下（朊病毒病造成的）：朊病毒病", WithRat(ok, f => { f.Prion = true; f.Immunity = 24f; return f; }), RatStatus.Prion, LineColor.Red),
                ("挨餓又全部都有：挨餓", WithRat(ok, f => { f.Starving = true; f.Diseased = true; f.Overcrowding = 3; f.Immunity = 1f; f.Pregnant = true; f.Prion = true; return f; }), RatStatus.Starving, LineColor.Orange),
                ("屍體不寫挨餓、生病（屍體只看朊病毒病）", WithRat(ok, f => { f.Dead = true; f.Starving = true; f.Diseased = true; return f; }), RatStatus.None, LineColor.White),
                ("屍體又生病又有朊病毒病：只寫朊病毒病", WithRat(ok, f => { f.Dead = true; f.Starving = true; f.Diseased = true; f.Prion = true; return f; }), RatStatus.Prion, LineColor.Red),
                ("絕育不是狀態（另外寫在最後一行）", WithRat(ok, f => { f.Neutered = true; return f; }), RatStatus.None, LineColor.White),
            };
            foreach (var (what, f, st, color) in cases)
            {
                Eq(RatRules.StatusOf(f, t, t), st, $"{what}：狀態");
                if (st != RatStatus.None) Eq(RatRules.StatusColor(st), color, $"{what}：顏色");
            }
            // 順序：每一對（含相鄰的每一對）都是前面的贏；擁擠 1 級和 2、3 級是同一個欄位，不成對
            var order = new (RatStatus st, string name, Func<RatFacts, RatFacts> make)[]
            {
                (RatStatus.Starving, "挨餓", f => { f.Starving = true; return f; }),
                (RatStatus.Diseased, "生病", f => { f.Diseased = true; return f; }),
                (RatStatus.OvercrowdingSevere, "擁擠 2 級", f => { f.Overcrowding = 2; return f; }),
                (RatStatus.Prion, "朊病毒病", f => { f.Prion = true; return f; }),
                (RatStatus.Immunocompromised, "免疫力低下", f => { f.Immunity = 10f; return f; }),
                (RatStatus.Overcrowding, "擁擠 1 級", f => { f.Overcrowding = 1; return f; }),
            };
            for (int i = 0; i < order.Length; i++)
                for (int j = i + 1; j < order.Length; j++)
                {
                    if (order[i].st == RatStatus.OvercrowdingSevere && order[j].st == RatStatus.Overcrowding) continue;
                    var both = order[i].make(order[j].make(ok));
                    Eq(RatRules.StatusOf(both, t, t), order[i].st, $"{order[i].name}排在{order[j].name}前{(j == i + 1 ? "（相鄰）" : "")}");
                }
            Eq(RatRules.StatusOf(WithRat(ok, f => { f.Overcrowding = 3; f.Prion = true; return f; }), t, t), RatStatus.OvercrowdingSevere, "擁擠 3 級排在朊病毒病前");
            // 生病、朊病毒病的三種設定 × 有沒有血清：不顯示＝當作不存在、往下一個找；血清在體內時生病也當作不存在
            var sick = WithRat(ok, f => { f.Diseased = true; f.Overcrowding = 1; return f; });
            foreach (var mode in AlertModes)
                foreach (bool serum in new[] { false, true })
                {
                    var f = WithRat(sick, x => { x.Serum = serum; return x; });
                    var want = mode != RatAlertMode.Off && !serum ? RatStatus.Diseased : RatStatus.Overcrowding;
                    Eq(RatRules.StatusOf(f, mode, RatAlertMode.Text), want, $"生病（{mode}、血清 {serum}）又擁擠 1 級");
                    var alone = WithRat(ok, x => { x.Diseased = true; x.Serum = serum; return x; });
                    Eq(RatRules.StatusOf(alone, mode, RatAlertMode.Text), mode != RatAlertMode.Off && !serum ? RatStatus.Diseased : RatStatus.None, $"只有生病（{mode}、血清 {serum}）");
                }
            foreach (var mode in AlertModes)
            {
                var prion = WithRat(ok, f => { f.Prion = true; return f; });
                Eq(RatRules.StatusOf(prion, RatAlertMode.Text, mode), mode != RatAlertMode.Off ? RatStatus.Prion : RatStatus.None, $"朊病毒病（{mode}）");
                Eq(RatRules.StatusOf(WithRat(prion, f => { f.Serum = true; return f; }), RatAlertMode.Text, mode), mode != RatAlertMode.Off ? RatStatus.Prion : RatStatus.None,
                    $"朊病毒病（{mode}）：血清不影響朊病毒病");
                // 朊病毒病不顯示時往下找：免疫力低下
                Eq(RatRules.StatusOf(WithRat(prion, f => { f.Immunity = 20f; return f; }), RatAlertMode.Text, mode), mode != RatAlertMode.Off ? RatStatus.Prion : RatStatus.Immunocompromised,
                    $"朊病毒病（{mode}）又免疫力低下");
            }
            Eq(RatRules.StatusOf(WithRat(ok, f => { f.Diseased = true; f.Prion = true; return f; }), RatAlertMode.Off, RatAlertMode.Text), RatStatus.Prion, "生病不顯示、朊病毒病只寫字：寫朊病毒病");
            // key 照遊戲；擁擠兩種同一個字（等級在字裡）；None 沒有 key
            var keys = new (RatStatus st, string key)[]
            {
                (RatStatus.Starving, "husbandry_status_starving"), (RatStatus.Diseased, "husbandry_status_diseased"), (RatStatus.OvercrowdingSevere, "husbandry_status_overcrowding"),
                (RatStatus.Prion, "husbandry_status_prion"), (RatStatus.Immunocompromised, "husbandry_status_immunocomp"), (RatStatus.Overcrowding, "husbandry_status_overcrowding"),
            };
            foreach (var (st, key) in keys) Eq(RatRules.StatusKey(st), key, $"{st} 的遊戲 key");
            Eq(RatRules.StatusKey(RatStatus.None), null, "None 沒有 key");
            Eq(keys.Length + 1, Enum.GetValues(typeof(RatStatus)).Length, "每個狀態都有 key（加狀態時這裡跟著加）");
            Eq((RatRules.NeuteredKey, RatRules.PregnantKey), ("husbandry_status_neutered", "husbandry_status_pregnant"), "絕育、懷孕的遊戲 key");
            // 懷孕的字：遊戲的懷孕＋空格＋進度／懷孕期
            var preg = WithRat(ok, f => { f.Pregnant = true; f.PregnancyDays = 2; f.GestationDays = 3; return f; });
            Eq(RatRules.PregnancyWord("Pregnant", preg), "Pregnant 2/3", "懷孕 2/3");
            Eq(RatRules.PregnancyWord("怀孕", WithRat(preg, f => { f.PregnancyDays = 0; return f; })), "怀孕 0/3", "懷上那晚被晚結算的雄鼠配上：0/3");
            Eq(RatRules.PregnancyText(1, 3), "1/3", "進度的字");
            Eq(RatRules.PregnancyColor, LineColor.Green, "懷孕綠字");
            Eq((RatRules.ImmunocompThreshold, RatRules.SevereCrowding, RatRules.CageLowDurability), (25f, 2, 20), "門檻：免疫 25、擁擠 2 級、籠子耐久 20");
        }

        /// <summary>⚠（客人的不畫）。</summary>
        static void RatIcons()
        {
            var ok = AdultRat();
            var t = RatAlertMode.Text;
            var cases = new (string what, RatFacts f, RatAlertMode disease, RatAlertMode prion, string icons)[]
            {
                ("沒事", ok, t, t, "無"),
                ("挨餓", WithRat(ok, f => { f.Starving = true; return f; }), t, t, "警告"),
                ("擁擠 1 級：只寫字", WithRat(ok, f => { f.Overcrowding = 1; return f; }), t, t, "無"),
                ("擁擠 2 級", WithRat(ok, f => { f.Overcrowding = 2; return f; }), t, t, "警告"),
                ("擁擠 3 級", WithRat(ok, f => { f.Overcrowding = 3; return f; }), t, t, "警告"),
                ("免疫力低下：只寫字", WithRat(ok, f => { f.Immunity = 10f; return f; }), t, t, "無"),
                ("懷孕：不畫 ✓", WithRat(ok, f => { f.Pregnant = true; return f; }), t, t, "無"),
                ("HP 24.4/100（寫 24%）", WithRat(ok, f => { f.Health = 24.4f; return f; }), t, t, "警告"),
                ("HP 24.5/100（寫 24%，中間值取偶數）", WithRat(ok, f => { f.Health = 24.5f; return f; }), t, t, "警告"),
                ("HP 24.6/100（寫 25%）：不畫", WithRat(ok, f => { f.Health = 24.6f; return f; }), t, t, "無"),
                ("HP 31/120（26%）：不畫", WithRat(ok, f => { f.Health = 31f; f.MaxHealth = 120f; return f; }), t, t, "無"),
                ("HP 29.4/120（24.5%，寫 24%）", WithRat(ok, f => { f.Health = 29.4f; f.MaxHealth = 120f; return f; }), t, t, "警告"),
                ("HP 0/50（上限是基因的最大健康）", WithRat(ok, f => { f.Health = 0f; f.MaxHealth = 50f; return f; }), t, t, "警告"),
                // 生病、朊病毒病照設定
                ("生病、只寫字：不畫", WithRat(ok, f => { f.Diseased = true; return f; }), RatAlertMode.Text, t, "無"),
                ("生病、寫字並畫 ⚠", WithRat(ok, f => { f.Diseased = true; return f; }), RatAlertMode.Warning, t, "警告"),
                ("生病、不顯示：不畫", WithRat(ok, f => { f.Diseased = true; return f; }), RatAlertMode.Off, t, "無"),
                ("生病、寫字並畫 ⚠、有血清：不畫", WithRat(ok, f => { f.Diseased = true; f.Serum = true; return f; }), RatAlertMode.Warning, t, "無"),
                ("沒生病、有血清：不畫", WithRat(ok, f => { f.Serum = true; return f; }), RatAlertMode.Warning, RatAlertMode.Warning, "無"),
                ("朊病毒病、只寫字：不畫", WithRat(ok, f => { f.Prion = true; return f; }), t, RatAlertMode.Text, "無"),
                ("朊病毒病、寫字並畫 ⚠", WithRat(ok, f => { f.Prion = true; return f; }), t, RatAlertMode.Warning, "警告"),
                ("朊病毒病、寫字並畫 ⚠、有血清：照畫", WithRat(ok, f => { f.Prion = true; f.Serum = true; return f; }), t, RatAlertMode.Warning, "警告"),
                ("朊病毒病、不顯示：不畫", WithRat(ok, f => { f.Prion = true; return f; }), t, RatAlertMode.Off, "無"),
                // ⚠ 看每個條件，不只寫出來的那個（照魚的 Claude 定的 8）
                ("懷孕、HP 20%：照樣 ⚠", WithRat(ok, f => { f.Pregnant = true; f.Health = 20f; return f; }), t, t, "警告"),
                ("寫免疫力低下、擁擠 1 級、HP 20%：照樣 ⚠", WithRat(ok, f => { f.Immunity = 10f; f.Overcrowding = 1; f.Health = 20f; return f; }), t, t, "警告"),
                ("寫挨餓、生病當 ⚠：⚠", WithRat(ok, f => { f.Starving = true; f.Diseased = true; return f; }), RatAlertMode.Warning, t, "警告"),
                ("寫生病（只寫字）、朊病毒病當 ⚠：⚠（寫出來的是生病）", WithRat(ok, f => { f.Diseased = true; f.Prion = true; return f; }), t, RatAlertMode.Warning, "警告"),
                ("生病當 ⚠ 但不顯示朊病毒病、只有朊病毒病：不畫", WithRat(ok, f => { f.Prion = true; return f; }), RatAlertMode.Warning, RatAlertMode.Off, "無"),
                // 客人的、屍體
                ("客人的挨餓老鼠：不畫", WithRat(ok, f => { f.Owned = false; f.Starving = true; f.Overcrowding = 3; return f; }), RatAlertMode.Warning, RatAlertMode.Warning, "無"),
                ("屍體：不畫", WithRat(ok, f => { f.Dead = true; f.Starving = true; f.Health = 0f; return f; }), RatAlertMode.Warning, RatAlertMode.Warning, "無"),
                ("帶朊病毒病的屍體、寫字並畫 ⚠：也只寫字、不畫", WithRat(ok, f => { f.Dead = true; f.Prion = true; return f; }), RatAlertMode.Warning, RatAlertMode.Warning, "無"),
            };
            foreach (var (what, f, disease, prion, icons) in cases)
            {
                var st = RatRules.Icons(f, disease, prion);
                Eq(st.ToString(), icons, $"{what}：圖示");
                Check(st.Icon != StatusIcon.Idle && !st.Done && !st.Ready, $"{what}：老鼠沒有 💤、✓");
                // 經非機器的圖示路線（OtherFacts → OtherStatus）結果一樣
                var facts = new OtherFacts { Owned = f.Owned, RatWarning = st.Icon == StatusIcon.Warning };
                Eq(MachineLogic.OtherStatus(OtherKind.Rat, facts).ToString(), icons, $"{what}：經 OtherStatus");
            }
            Check(MachineLogic.OtherStatus(OtherKind.Rat, new OtherFacts { Owned = false, RatWarning = true }).IsEmpty, "OtherStatus：客人的老鼠不畫");
            // 「顯示動物的狀態」關掉時，生病設成「寫字並畫 ⚠」照樣畫 ⚠：Icons 不看 Display（四個開關不管 ⚠）
            var sickRat = WithRat(ok, f => { f.Diseased = true; return f; });
            var hidden = new Display { AnimalStatus = false, AnimalSex = false, AnimalAge = false, RatWeight = false, AnimalHealth = false, RatDisease = RatAlertMode.Warning, RatGenes = RatGenesMode.NeuteredOnly };
            Eq(RatRules.Lines(EnL, sickRat, RatStatus.None, null, null, hidden, null, null).Count, 0, "四個開關都關、沒絕育（只顯示絕育）：沒有行");
            Eq(RatRules.Icons(sickRat, RatAlertMode.Warning, RatAlertMode.Text).ToString(), "警告", "四個開關都關：生病當 ⚠ 照畫");
            Eq(MachineLogic.OtherKindOf("rat"), OtherKind.Rat, "rat 是老鼠");
            Eq(MachineLogic.OtherKindOf("animal_cage"), OtherKind.Cage, "animal_cage 是動物籠");
            Eq(MachineLogic.OtherKindOf("mouse_trap"), OtherKind.MouseTrap, "mouse_trap 是捕鼠夾");
            Eq(MachineLogic.OtherKindOf("rat_meat"), OtherKind.None, "rat_meat 不是");
            Eq(((int)OtherKind.Fish, (int)OtherKind.Rat, (int)OtherKind.Cage, (int)OtherKind.MouseTrap), (2, 3, 4, 5), "OtherKind 加在最後");
        }

        /// <summary>飼料分配器裡等著混合的活老鼠：每個 ⚠ 條件都不畫、字照寫、全店快照的箱子（分配器）不算。</summary>
        static void RatDispenser()
        {
            var ok = AdultRat();
            var w = RatAlertMode.Warning;
            var cases = new (string what, Func<RatFacts, RatFacts> change)[]
            {
                ("挨餓", f => { f.Starving = true; return f; }),
                ("擁擠 2 級", f => { f.Overcrowding = 2; return f; }),
                ("擁擠 3 級", f => { f.Overcrowding = 3; return f; }),
                ("HP 20%", f => { f.Health = 20f; return f; }),
                ("生病（寫字並畫 ⚠）", f => { f.Diseased = true; return f; }),
                ("朊病毒病（寫字並畫 ⚠）", f => { f.Prion = true; return f; }),
                ("全部都有", f => { f.Starving = true; f.Overcrowding = 3; f.Health = 10f; f.Diseased = true; f.Prion = true; return f; }),
            };
            foreach (var (what, change) in cases)
            {
                var outside = change(ok);
                Eq(RatRules.Icons(outside, w, w).ToString(), "警告", $"分配器外的{what}：⚠（對照）");
                var inside = WithRat(outside, f => { f.InDispenser = true; return f; });
                var st = RatRules.Icons(inside, w, w);
                Eq(st.ToString(), "無", $"分配器裡的{what}：不畫 ⚠");
                // 字照寫：狀態與資訊框的行和分配器外的一樣
                var status = RatRules.StatusOf(inside, w, w);
                Eq(status, RatRules.StatusOf(outside, w, w), $"分配器裡的{what}：狀態照寫");
                string text = status == RatStatus.None ? null : status.ToString();
                var lines = RatRules.Lines(EnL, inside, status, text, null, All, null, null);
                Eq(RatRows(lines), RatRows(RatRules.Lines(EnL, outside, status, text, null, All, null, null)), $"分配器裡的{what}：資訊框的字照寫");
                Eq(lines.Count, status == RatStatus.None ? 1 : 2, $"分配器裡的{what}：第一行（HP 在這行）＋狀態那行");
                // 全店快照的箱子：經 OtherFacts → OtherStatus 是空的，StoreScan 照 IsEmpty 跳過，分配器的 BoxSummary 不加
                var box = MachineLogic.OtherStatus(OtherKind.Rat, new OtherFacts { Owned = true, RatWarning = st.Icon == StatusIcon.Warning });
                Check(box.IsEmpty, $"分配器裡的{what}：全店快照的狀態是空的");
                var sum = new BoxSummary();
                if (!box.IsEmpty) sum.AddAnimal(box);
                Eq((sum.AnimalWarning, sum.Animals), (0, 0), $"分配器裡的{what}：分配器的 BoxSummary 不算");
                Eq(new IconSettings().ContainerStatus(sum).ToString(), "無", $"分配器裡的{what}：分配器上沒有圖示");
            }
            // 對照：分配器外的同一批全部算到箱子
            var cage = new BoxSummary();
            foreach (var (_, change) in cases) cage.AddAnimal(MachineLogic.OtherStatus(OtherKind.Rat, new OtherFacts { Owned = true, RatWarning = RatRules.Icons(change(ok), w, w).Icon == StatusIcon.Warning }));
            Eq((cage.AnimalWarning, cage.Animals), (cases.Length, cases.Length), "分配器外的同一批：全部算到箱子的動物那一邊");
            Check(RatRules.Icons(WithRat(ok, f => { f.InDispenser = true; return f; }), w, w).IsEmpty, "分配器裡沒事的老鼠：沒有圖示");
        }

        /// <summary>行的字、種類、顏色；有格式標籤但種類不是 Rich 的行（行首 ♂ ♀＋兩種顏色）記成「Male+Rich」。</summary>
        static string RatRows(List<Line> lines) => lines == null ? "null"
            : string.Join(" / ", lines.Select(l => $"{l.Text}[{l.Kind}{(l.RichText && l.Kind != LineKind.Rich ? "+Rich" : "")},{l.Color}]"));

        /// <summary>資訊框的行：第一行 ♂ ♀＋年齡體重＋HP、第二行狀態＋懷孕、沒有第一行時 HP 接在狀態那行、HP 的邊界。基因另外在 RatGeneLines。</summary>
        static void RatLines()
        {
            var ok = AdultRat();
            var noGenes = new Display { RatGenes = RatGenesMode.Off };
            List<Line> L(Strings s, RatFacts f, RatStatus st = RatStatus.None, string text = null, string preg = null, Display d = null) =>
                RatRules.Lines(s, f, st, text, preg, d ?? noGenes, null, null);
            var female = WithRat(ok, f => { f.Sex = AnimalSex.Female; return f; });
            Eq(RatRows(L(EnL, ok)), "5d 322g[Male,White]", "en 雄鼠：♂ 5d 322g");
            Eq(RatRows(L(HantL, female)), "5天 322g[Female,White]", "繁中雌鼠：♀ 5天 322g");
            Eq(RatRows(L(HansL, WithRat(ok, f => { f.Age = 0; f.WeightGrams = 5; return f; }))), "0天 5g[Male,White]", "新生鼠（沒有年齡 tag）：0天 5g");
            Eq(RatRows(L(En, ok)), "5d 322g[Male,White]", "短前綴：年齡一律短寫法");
            // HP 在第一行：「♀ 5天 322g HP 45%」
            Eq(RatRows(L(HantL, WithRat(female, f => { f.Health = 45f; return f; }))), "<color=#F0F0F0>5天 322g</color> <color=#FFAA50>HP 45%</color>[Female+Rich,White]",
                "♀ 5天 322g HP 45%：第一行、兩種顏色（行首照舊畫 ♀、打開格式標籤）");
            Eq(RatRows(L(EnL, WithRat(ok, f => { f.Health = 10f; return f; }))), "<color=#F0F0F0>5d 322g</color> <color=#FF6E64>HP 10%</color>[Male+Rich,White]", "HP 10%：紅字");
            var hungry = WithRat(ok, f => { f.Starving = true; f.Health = 45f; return f; });
            Eq(RatRows(L(EnL, hungry, RatStatus.Starving, "Starving")), "Starving[Normal,Orange] / <color=#F0F0F0>5d 322g</color> <color=#FFAA50>HP 45%</color>[Male+Rich,White]",
                "挨餓＋HP 45%：HP 在第一行、狀態自己一行");
            // 第二行：狀態＋懷孕
            var preg = WithRat(female, f => { f.Pregnant = true; f.PregnancyDays = 2; f.GestationDays = 3; return f; });
            Eq(RatRows(L(HansL, WithRat(preg, f => { f.Diseased = true; return f; }), RatStatus.Diseased, "患病", "怀孕")),
                "<color=#FF6E64>患病</color> <color=#AAEBAA>怀孕 2/3</color>[Rich,Red] / 5天 322g[Female,White]", "生病又懷孕：「患病 怀孕 2/3」各自的顏色");
            Eq(RatRows(L(EnL, preg, RatStatus.None, null, "Pregnant")), "Pregnant 2/3[Normal,Green] / 5d 322g[Female,White]", "只有懷孕：一般的行、綠字");
            Eq(RatRows(L(EnL, ok, RatStatus.Overcrowding, "Overcrowding 1")), "Overcrowding 1[Normal,Red] / 5d 322g[Male,White]", "擁擠 1 級：紅字");
            Eq(RatRows(L(EnL, ok, RatStatus.Immunocompromised, "Low immunity")), "Low immunity[Normal,Orange] / 5d 322g[Male,White]", "免疫力低下：橘字");
            Eq(RatRows(L(EnL, ok, RatStatus.Starving, null)), "5d 322g[Male,White]", "狀態字拿不到（null）時不寫狀態");
            Eq(RatRows(L(EnL, preg, RatStatus.None, null, null)), "5d 322g[Female,White]", "懷孕的字拿不到（null）時不寫懷孕");
            Eq(RatRows(L(EnL, ok, RatStatus.None, null, "Pregnant")), "5d 322g[Male,White]", "沒懷孕：給了字也不寫");
            Eq(RatRows(L(EnL, preg, RatStatus.None, null, "Pregnant", new Display { AnimalStatus = false, RatGenes = RatGenesMode.Off })), "5d 322g[Female,White]",
                "「顯示動物的狀態」關掉：懷孕也不寫（兩段都跟著它）");
            // 有狀態／沒狀態 × 懷孕／沒懷孕
            foreach (bool st in new[] { false, true })
                foreach (bool pg in new[] { false, true })
                {
                    var f = WithRat(female, x => { x.Prion = st; x.Pregnant = pg; x.PregnancyDays = 1; x.GestationDays = 3; return x; });
                    var status = RatRules.StatusOf(f, RatAlertMode.Text, RatAlertMode.Text);
                    var lines = L(EnL, f, status, st ? "Prion Disease" : null, pg ? "Pregnant" : null);
                    string want = st && pg ? "<color=#FF6E64>Prion Disease</color> <color=#AAEBAA>Pregnant 1/3</color>[Rich,Red]" : st ? "Prion Disease[Normal,Red]" : pg ? "Pregnant 1/3[Normal,Green]" : null;
                    Eq(lines.Count, want == null ? 1 : 2, $"狀態 {st}、懷孕 {pg}：行數");
                    if (want != null) Eq(RatRows(lines.Take(1).ToList()), want, $"狀態 {st}、懷孕 {pg}：狀態＋懷孕那行在最上面");
                }
            // 沒有第一行（性別、年齡和體重都關）：HP 接在狀態那行的最後，「狀態 懷孕 2/3 HP 45%」的順序（主線定的）
            var noFirst = new Display { AnimalSex = false, AnimalAge = false, RatWeight = false, RatGenes = RatGenesMode.Off };
            Eq(RatRows(L(EnL, WithRat(preg, f => { f.Diseased = true; f.Health = 45f; return f; }), RatStatus.Diseased, "Diseased", "Pregnant", noFirst)),
                "<color=#FF6E64>Diseased</color> <color=#AAEBAA>Pregnant 2/3</color> <color=#FFAA50>HP 45%</color>[Rich,Red]", "沒有第一行：狀態 懷孕 HP");
            Eq(RatRows(L(EnL, WithRat(preg, f => { f.Health = 45f; return f; }), RatStatus.None, null, "Pregnant", noFirst)),
                "<color=#AAEBAA>Pregnant 2/3</color> <color=#FFAA50>HP 45%</color>[Rich,Green]", "沒有第一行：懷孕 HP");
            Eq(RatRows(L(EnL, WithRat(ok, f => { f.Health = 45f; return f; }), RatStatus.None, null, null, noFirst)), "HP 45%[Normal,Orange]", "沒有第一行、只有 HP：一般的行");
            // 只開性別：「♂ HP 45%」一種顏色，是有符號的一般行
            var sexOnly = new Display { AnimalAge = false, RatWeight = false, RatGenes = RatGenesMode.Off };
            Eq(RatRows(L(EnL, WithRat(ok, f => { f.Health = 45f; return f; }), RatStatus.None, null, null, sexOnly)), "HP 45%[Male,Orange]", "只開性別：♂ HP 45%");
            Eq(RatRows(L(EnL, ok, RatStatus.None, null, null, sexOnly)), "[Male,White]", "只開性別、沒有 HP：只有符號");
            // HP 的邊界（低於 60% 才寫、低於 25% 紅字；上限是基因決定的最大健康）：只開性別，第一行就是 HP
            var hp = new (float health, float max, string line)[]
            {
                (60f, 100f, "-"), (59.4f, 100f, "HP 59%[Orange]"), (59.5f, 100f, "-"), (25f, 100f, "HP 25%[Orange]"), (24.6f, 100f, "HP 25%[Orange]"), (24.5f, 100f, "HP 24%[Red]"),
                (0f, 100f, "HP 0%[Red]"), (100f, 100f, "-"), (40f, 80f, "HP 50%[Orange]"), (48f, 80f, "-"), (47.6f, 80f, "HP 59%[Orange]"), (19.5f, 80f, "HP 24%[Red]"), (19.6f, 80f, "HP 25%[Orange]"), (150f, 120f, "-"),
            };
            foreach (var (health, max, line) in hp)
            {
                var lines = L(EnL, WithRat(ok, f => { f.Health = health; f.MaxHealth = max; return f; }), RatStatus.None, null, null, sexOnly);
                string got = lines[0].Text.Length > 0 ? $"{lines[0].Text}[{lines[0].Color}]" : "-";
                Eq(got, line, $"老鼠 HP {health}/{max}");
            }
            // 屍體：預設只寫體重一行白字（不寫 ♂、年齡、HP、基因、絕育）；各種組合在 RatCarcass
            Eq(RatRows(RatRules.Lines(EnL, WithRat(ok, f => { f.Dead = true; f.Neutered = true; return f; }), RatStatus.None, null, null, All, Genes(1.12f, 3.2f, 33f), "Neutered")),
                "322g[Normal,White]", "屍體、預設：只有體重");
            // 年齡體重那行：沒有前綴、長短一樣、不換行（有 HP 時也是）
            var first = L(EnL, ok)[0];
            Check(first.Prefix == null && first.Short == first.Text && !first.Wraps && !first.RichText, "年齡體重那行：沒有前綴、長短一樣、不換行、一種顏色時不打開格式標籤");
            var firstHp = L(EnL, WithRat(ok, f => { f.Health = 45f; return f; }))[0];
            Check(firstHp.Prefix == null && firstHp.Short == firstHp.Text && !firstHp.Wraps && firstHp.RichText && firstHp.Kind == LineKind.Male,
                "年齡體重＋HP：Male 加上打開格式標籤、沒有前綴、長短一樣、不換行");
        }

        /// <summary>動物頁四個開關的 16 種組合（老鼠共用魚的四個開關，HP 在第一行、沒有第一行時接在狀態那行）。</summary>
        static void RatSwitches()
        {
            var rat = WithRat(AdultRat(), f => { f.Health = 40f; f.Starving = true; return f; });
            const string Hp = "HP 40%", HpTag = "<color=#FFAA50>HP 40%</color>";
            for (int mask = 0; mask < 16; mask++)
            {
                bool sex = (mask & 1) != 0, age = (mask & 2) != 0, status = (mask & 4) != 0, health = (mask & 8) != 0;
                // 決定 592 拆開以後：迴圈的「年齡」照拆開以前的「年齡和體重」一個開關（年齡、老鼠的體重一起開關）；分開的組合在 FishMeat592
                var d = new Display { AnimalSex = sex, AnimalAge = age, RatWeight = age, AnimalStatus = status, AnimalHealth = health, RatGenes = RatGenesMode.Off };
                string what = $"性別{(sex ? "開" : "關")}、年齡{(age ? "開" : "關")}、狀態{(status ? "開" : "關")}、健康{(health ? "開" : "關")}";
                var lines = RatRules.Lines(EnL, rat, RatStatus.Starving, "Starving", null, d, null, null);
                bool first = sex || age, second = status || health && !first;
                Eq(lines.Count, (first ? 1 : 0) + (second ? 1 : 0), $"老鼠 {what}：行數");
                if (first)
                {
                    Eq(lines[lines.Count - 1].Kind, sex ? LineKind.Male : age && health ? LineKind.Rich : LineKind.Normal, $"老鼠 {what}：第一行有沒有符號");
                    Eq(lines[lines.Count - 1].Text, age && health ? "<color=#F0F0F0>5d 322g</color> " + HpTag : age ? "5d 322g" : health ? Hp : "", $"老鼠 {what}：第一行的字（基因關時是最下面一行）");
                }
                if (second)
                    Eq(lines[0].Text, status && health && !first ? "<color=#FFAA50>Starving</color> " + HpTag : status ? "Starving" : Hp, $"老鼠 {what}：狀態那行（最上面一行）");
                Eq(RatRules.Icons(rat, RatAlertMode.Text, RatAlertMode.Text).ToString(), "警告", $"老鼠 {what}：⚠ 照舊");
            }
            var off = Display.AllOff();
            Check(off.RatDisease == RatAlertMode.Off && off.RatPrion == RatAlertMode.Off && off.RatGenes == RatGenesMode.Off && off.RatGenesShown == 0, "Display.AllOff：老鼠頁的都關");
            var on = new Display();
            Check(on.RatDisease == RatAlertMode.Text && on.RatPrion == RatAlertMode.Text && on.RatGenes == RatGenesMode.GenesOrNeutered && on.RatGeneValue == RatGeneValueMode.Average
                && on.RatGenesShown == 7, "Display 的預設：只寫字、只寫字、顯示基因或絕育、平均、長仔免");
        }

        /// <summary>基因（加成前），只給平均；等位值兩份都和平均一樣（平均從兩份算）。</summary>
        static RatGenes Genes(params float[] expressed)
        {
            var g = new RatGenes();
            float[] basis = { 1f, 3f, 30f, 100f, 1f, 65f, 50f };
            for (int i = 0; i < RatRules.GeneCount; i++)
            {
                float v = i < expressed.Length ? expressed[i] : basis[i];
                g.A[i] = g.B[i] = v;
            }
            return g;
        }

        /// <summary>數字的寫法：照位數四捨五入（中間值取偶數，照遊戲的 Mathf.Round），去掉尾端的 0，小數點一律「.」。</summary>
        static void RatGeneNumbers()
        {
            var cases = new (float v, int d, string text)[]
            {
                (1.12f, 2, "1.12"), (1.1f, 2, "1.1"), (1.10f, 2, "1.1"), (1f, 2, "1"), (1.2f, 2, "1.2"), (0.95f, 2, "0.95"), (1.5f, 2, "1.5"), (0.5f, 2, "0.5"),
                (1.125f, 2, "1.12"), (1.375f, 2, "1.38"), (1.004f, 2, "1"), (1.006f, 2, "1.01"), (0.01f, 2, "0.01"), (0.004f, 2, "0"),
                (3.2f, 1, "3.2"), (3f, 1, "3"), (3.04f, 1, "3"), (3.06f, 1, "3.1"), (3.25f, 1, "3.2"), (3.75f, 1, "3.8"), (4.5f, 1, "4.5"), (1.5f, 1, "1.5"),
                (33f, 0, "33"), (32.5f, 0, "32"), (33.5f, 0, "34"), (32.4f, 0, "32"), (32.6f, 0, "33"), (100f, 0, "100"), (65.4f, 0, "65"), (64.5f, 0, "64"), (65.5f, 0, "66"),
                (0f, 0, "0"), (0f, 2, "0"), (-1.5f, 1, "-1.5"), (-0.004f, 2, "0"), (float.NaN, 2, "0"), (149.99f, 0, "150"),
            };
            foreach (var (v, d, text) in cases) Eq(RatRules.GeneNumber(v, d), text, $"GeneNumber({v}, {d} 位)");
            Eq(string.Join(",", RatRules.GeneDecimals), "2,1,0,0,2,0,0", "位數：長 2、仔 1、免 0、健 0、壽 2、餓 0、繁 0");
            Eq(string.Join(",", RatRules.GeneBase.Select(b => b.ToString(System.Globalization.CultureInfo.InvariantCulture))), "1,3,30,100,1,65,50", "基礎值照 AnimalSpecies.Rat");
            Eq(string.Join(",", RatRules.GeneTags), "ANIMAL_GROWTH_RATE_TAG,ANIMAL_LITTER_SIZE_TAG,ANIMAL_IMMUNITY_TAG,ANIMAL_MAX_HEALTH_TAG,ANIMAL_LONGEVITY_TAG,ANIMAL_HUNGER_RATE_TAG,ANIMAL_FERTILITY_TAG",
                "基因的 tag 照 RatGene 的順序");
            Eq(string.Join(",", Enum.GetNames(typeof(RatGene))), "Growth,Litter,Immunity,MaxHealth,Longevity,Hunger,Fertility", "RatGene 的順序（存的名稱，不要改）");
            Eq(RatRules.GeneCount, Enum.GetValues(typeof(RatGene)).Length, "GeneCount 和 RatGene 一樣多");
            Eq((RatRules.DefaultGenesShown, RatRules.AllGenes), (7, 127), "預設長仔免＝7、全勾＝127");
            // 寫法用整數拼：不受語系影響（德文語系的小數點是逗號）
            var culture = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
                Eq(RatRules.GeneNumber(1.12f, 2), "1.12", "德文語系：照樣寫「.」");
            }
            finally { System.Threading.Thread.CurrentThread.CurrentCulture = culture; }
        }

        /// <summary>顏色：和基礎值比，好 5% 以上遊戲的綠、差 5% 以上遊戲的紅、其他白；飢餓速度反過來；剛好 5% 不算（照遊戲的 &gt;、&lt;）。</summary>
        static void RatGeneColors()
        {
            var cases = new (RatGene g, float v, LineColor c)[]
            {
                (RatGene.Growth, 1f, LineColor.White), (RatGene.Growth, 1.05f, LineColor.White), (RatGene.Growth, 1.0501f, LineColor.GameGreen), (RatGene.Growth, 1.5f, LineColor.GameGreen),
                (RatGene.Growth, 0.95f, LineColor.White), (RatGene.Growth, 0.9499f, LineColor.GameRed), (RatGene.Growth, 0.5f, LineColor.GameRed),
                (RatGene.Longevity, 1.05f, LineColor.White), (RatGene.Longevity, 1.06f, LineColor.GameGreen), (RatGene.Longevity, 0.94f, LineColor.GameRed),
                (RatGene.Litter, 3.2f, LineColor.GameGreen), (RatGene.Litter, 3.1f, LineColor.White), (RatGene.Litter, 2.9f, LineColor.White), (RatGene.Litter, 2.8f, LineColor.GameRed),
                (RatGene.Immunity, 33f, LineColor.GameGreen), (RatGene.Immunity, 31f, LineColor.White), (RatGene.Immunity, 29f, LineColor.White), (RatGene.Immunity, 28f, LineColor.GameRed),
                (RatGene.MaxHealth, 106f, LineColor.GameGreen), (RatGene.MaxHealth, 100f, LineColor.White), (RatGene.MaxHealth, 94f, LineColor.GameRed),
                (RatGene.Fertility, 53f, LineColor.GameGreen), (RatGene.Fertility, 52f, LineColor.White), (RatGene.Fertility, 47f, LineColor.GameRed),
                // 飢餓速度越低越好（StatHigherIsBetter 是 false）：高 5% 以上紅、低 5% 以上綠
                (RatGene.Hunger, 65f, LineColor.White), (RatGene.Hunger, 68.2f, LineColor.White), (RatGene.Hunger, 68.3f, LineColor.GameRed), (RatGene.Hunger, 97.5f, LineColor.GameRed),
                (RatGene.Hunger, 61.8f, LineColor.White), (RatGene.Hunger, 61.7f, LineColor.GameGreen), (RatGene.Hunger, 32.5f, LineColor.GameGreen),
            };
            foreach (var (g, v, c) in cases) Eq(RatRules.GeneColor(g, v), c, $"{g} {v} 的顏色");
            Check(RatRules.HigherIsBetter(RatGene.Growth) && !RatRules.HigherIsBetter(RatGene.Hunger) && RatRules.HigherIsBetter(RatGene.Fertility), "越高越好：只有飢餓速度反過來");
            Eq(FishRules.Hex(LineColor.GameGreen), "7A9D4A", "遊戲的綠的格式標籤");
            Eq(FishRules.Hex(LineColor.GameRed), "C07D7D", "遊戲的紅的格式標籤");
            Eq(FishRules.Hex(LineColor.Grey), "969696", "絕育的灰的格式標籤");
            Eq((int)LineColor.Grey, 7, "LineColor.Grey 加在最後（排版快取的 Key 用數字）");
            // 顏色的 16 進位和 LabelRenderer 的 Color32 一樣
            string renderer = File.ReadAllText(Path.Combine(Path.GetFullPath(Path.Combine(SourceDir(), "..", "..")), "mod", "src", "LabelRenderer.cs"));
            foreach (var (name, c) in new[] { ("GameGreen", LineColor.GameGreen), ("GameRed", LineColor.GameRed), ("Grey", LineColor.Grey) })
            {
                var m = Regex.Match(renderer, $@"static readonly Color32 {name} = new Color32\((\d+), (\d+), (\d+), 255\);");
                Check(m.Success, $"LabelRenderer 有 {name}");
                if (m.Success)
                    Eq(FishRules.Hex(c), $"{int.Parse(m.Groups[1].Value):X2}{int.Parse(m.Groups[2].Value):X2}{int.Parse(m.Groups[3].Value):X2}", $"{name} 的格式標籤顏色和 LabelRenderer 一樣");
            }
            Check(renderer.Contains("LineColor.Grey => Grey,"), "LabelRenderer 照 LineColor.Grey 畫灰");
            Check(renderer.Contains("static readonly Color32 Grey = new Color32(150, 150, 150, 255);"), "絕育的灰約 (150,150,150)");
        }

        /// <summary>平均／最佳／最差（不看基因掃描器，最佳、最差隨時有效）。</summary>
        static void RatGeneValues()
        {
            var g = new RatGenes();
            // 長：等位值 1.2 / 1.0（平均 1.1）；餓：等位值 70 / 60（平均 65）
            g.A[(int)RatGene.Growth] = 1.2f; g.B[(int)RatGene.Growth] = 1.0f;
            g.A[(int)RatGene.Hunger] = 70f; g.B[(int)RatGene.Hunger] = 60f;
            Eq(RatRules.GeneValue(g, RatGene.Growth, RatGeneValueMode.Average), 1.1f, "平均：兩份等位值的平均 (1.2+1.0)÷2");
            Eq(RatRules.GeneValue(g, RatGene.Hunger, RatGeneValueMode.Average), 65f, "平均：飢餓速度 (70+60)÷2");
            Eq(RatRules.Average(g, RatGene.Growth), 1.1f, "RatRules.Average：照遊戲 GetExpressedValue 的 (A+B)/2f");
            // 平均不讀 tag <ID>（審查後）：RatGenes 只存兩份等位值，開發工具的劇本只寫等位值時 <ID> 是舊值也不影響
            Check(typeof(RatGenes).GetField("Expressed") == null && typeof(RatGenes).GetFields().Select(x => x.Name).OrderBy(x => x).SequenceEqual(new[] { "A", "B" }),
                "RatGenes 只有 A、B（沒有表現值的欄位）");
            var odd = new RatGenes();
            odd.A[(int)RatGene.Immunity] = 40f; odd.B[(int)RatGene.Immunity] = 25f;
            Eq(Regex.Replace(RatRules.GeneLine(EnL, odd, 1 << (int)RatGene.Immunity, RatGeneValueMode.Average).Value.Text, "<[^>]+>", ""), "I32",
                "平均 32.5 寫 I32（中間值取偶數）：從兩份等位值算");
            Eq(RatRules.GeneValue(g, RatGene.Growth, RatGeneValueMode.Best), 1.2f, "最佳：生長速度大的那份");
            Eq(RatRules.GeneValue(g, RatGene.Growth, RatGeneValueMode.Worst), 1.0f, "最差：生長速度小的那份");
            Eq(RatRules.GeneValue(g, RatGene.Hunger, RatGeneValueMode.Best), 60f, "最佳：飢餓速度小的那份（越低越好）");
            Eq(RatRules.GeneValue(g, RatGene.Hunger, RatGeneValueMode.Worst), 70f, "最差：飢餓速度大的那份");
            g.A[(int)RatGene.Litter] = 2.5f; g.B[(int)RatGene.Litter] = 3.5f;
            Eq(RatRules.GeneValue(g, RatGene.Litter, RatGeneValueMode.Best), 3.5f, "最佳：A、B 哪個在前都一樣");
            // 經資訊框：選的值照寫，不看基因掃描器（Lines 沒有掃描器的參數）
            var d = new Display { RatGenesShown = 1, RatGeneValue = RatGeneValueMode.Best, RatGenes = RatGenesMode.GenesOrNeutered };
            string Gene() => Regex.Replace(RatRules.Lines(EnL, AdultRat(), RatStatus.None, null, null, d, g, null).Last().Text, "<[^>]+>", "");
            Eq(Gene(), "G1.2", "最佳：G1.2（不看掃描器）");
            d.RatGeneValue = RatGeneValueMode.Worst;
            Eq(Gene(), "G1", "最差：G1（去掉尾端的 0）");
            d.RatGeneValue = RatGeneValueMode.Average;
            Eq(Gene(), "G1.1", "平均：G1.1");
            // 顏色照寫的那個值（最佳 1.2 好 5% 以上綠、最差 1.0 白）
            d.RatGeneValue = RatGeneValueMode.Best;
            Check(RatRules.Lines(EnL, AdultRat(), RatStatus.None, null, null, d, g, null).Last().Text.StartsWith("<color=#7A9D4A>"), "最佳 1.2：綠（沒開掃描器也上色）");
            Check(typeof(RatRules).GetMethod("GenesShown", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public) == null
                && typeof(RatRules).GetMethod("EffectiveValue", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public) == null,
                "RatRules 沒有掃描器的判斷了（GenesShown、EffectiveValue 拿掉）");
        }

        /// <summary>基因那行：勾選組合、顏色、Rich、Wraps；「顯示老鼠的基因和絕育」三選一 × 絕育 × 勾幾項。</summary>
        static void RatGeneLines()
        {
            var g = Genes(1.12f, 3.2f, 33f, 94f, 1f, 61.7f, 50f);
            string Line0(Strings s, int mask, RatGeneValueMode mode = RatGeneValueMode.Average) => RatRules.GeneLine(s, g, mask, mode)?.Text;
            // 預設（長、仔、免）：縮寫跟著數字的顏色
            Eq(Line0(EnL, 7), "<color=#7A9D4A>G1.12</color> <color=#7A9D4A>L3.2</color> <color=#7A9D4A>I33</color>", "en 預設三項（都好 5% 以上：遊戲的綠）");
            Eq(Line0(HantL, 7), "<color=#7A9D4A>長1.12</color> <color=#7A9D4A>仔3.2</color> <color=#7A9D4A>免33</color>", "繁中預設三項");
            Eq(Line0(HansL, 7), "<color=#7A9D4A>长1.12</color> <color=#7A9D4A>仔3.2</color> <color=#7A9D4A>免33</color>", "簡中預設三項");
            // 全勾：固定順序長 仔 免 健 壽 餓 繁
            Eq(Line0(EnL, 127), "<color=#7A9D4A>G1.12</color> <color=#7A9D4A>L3.2</color> <color=#7A9D4A>I33</color> <color=#C07D7D>MH94</color> <color=#F0F0F0>Lg1</color> "
                + "<color=#7A9D4A>Hu62</color> <color=#F0F0F0>F50</color>", "en 全勾：照固定順序、健差紅、壽繁白、餓低是好（綠）");
            Eq(Line0(HantL, 127).Replace("<color=#7A9D4A>", "").Replace("<color=#C07D7D>", "").Replace("<color=#F0F0F0>", "").Replace("</color>", ""),
                "長1.12 仔3.2 免33 健94 壽1 餓62 繁50", "繁中全勾的字");
            Eq(Line0(HansL, 127).Replace("<color=#7A9D4A>", "").Replace("<color=#C07D7D>", "").Replace("<color=#F0F0F0>", "").Replace("</color>", ""),
                "长1.12 仔3.2 免33 健94 寿1 饿62 繁50", "簡中全勾的字");
            // 單項、跳著勾
            Eq(Line0(EnL, 1 << (int)RatGene.Fertility), "<color=#F0F0F0>F50</color>", "只勾繁殖力");
            Eq(Line0(EnL, 1 << (int)RatGene.Hunger), "<color=#7A9D4A>Hu62</color>", "只勾飢餓速度");
            Eq(Line0(EnL, (1 << (int)RatGene.Growth) | (1 << (int)RatGene.Longevity)), "<color=#7A9D4A>G1.12</color> <color=#F0F0F0>Lg1</color>", "勾長、壽");
            Eq(Line0(EnL, 0), null, "一項都沒勾：沒有基因那行");
            Eq(RatRules.GeneLine(EnL, null, 7, RatGeneValueMode.Average), null, "沒有基因（沒讀）：沒有那行");
            for (int i = 0; i < RatRules.GeneCount; i++)
                Check(Line0(EnL, 1 << i).StartsWith("<color=#") && Line0(EnL, 1 << i).Contains(EnL.Genes[i]), $"單項 {(RatGene)i}：寫縮寫「{EnL.Genes[i]}」");
            var line = RatRules.GeneLine(EnL, g, 7, RatGeneValueMode.Average).Value;
            Check(line.Kind == LineKind.Rich && line.RichText && line.Wraps && line.Color == LineColor.White && line.Prefix == null && line.Short == line.Text,
                "基因那行：有格式標籤（Rich）、比物品寬時換行（Wraps）、行的顏色白、沒有前綴、長短一樣");
            // 資訊框裡的位置：最後一行；2×1 的幼崽也照勾的寫
            var rat = WithRat(AdultRat(), f => { f.Health = 40f; f.Age = 1; f.WeightGrams = 80; return f; });
            var genesOn = new Display { RatGenes = RatGenesMode.GenesOrNeutered };
            var lines = RatRules.Lines(EnL, rat, RatStatus.Starving, "Starving", null, genesOn, g, null);
            Eq(lines.Count, 3, "第一行（含 HP）、狀態、基因：三行");
            Eq(Regex.Replace(lines[2].Text, "<[^>]+>", ""), "G1.12 L3.2 I33", "基因在最後一行（幼崽也照勾的寫）");
            // 「顯示老鼠的基因和絕育」三選一 × 絕育／沒絕育 × 勾幾項：只看這個下拉與絕育，不看掃描器
            var bare = new Display { AnimalSex = false, AnimalAge = false, RatWeight = false, AnimalStatus = false, AnimalHealth = false };
            foreach (var mode in new[] { RatGenesMode.Off, RatGenesMode.NeuteredOnly, RatGenesMode.GenesOrNeutered })
                foreach (bool neutered in new[] { false, true })
                    foreach (int shown in new[] { 0, 1 << (int)RatGene.Fertility, 7, 127 })
                    {
                        bare.RatGenes = mode;
                        bare.RatGenesShown = shown;
                        var f = WithRat(rat, x => { x.Neutered = neutered; return x; });
                        string got = RatRows(RatRules.Lines(HantL, f, RatStatus.None, null, null, bare, g, "絕育"));
                        string want = mode == RatGenesMode.Off ? "" : neutered ? "絕育[Normal,Grey]"
                            : mode == RatGenesMode.NeuteredOnly || shown == 0 ? "" : RatRows(new List<Line> { RatRules.GeneLine(HantL, g, shown, RatGeneValueMode.Average).Value });
                        Eq(got, want, $"{mode}、絕育 {neutered}、勾 {shown}");
                        Eq(RatRules.WritesGenes(bare, neutered), mode == RatGenesMode.GenesOrNeutered && shown != 0 && !neutered, $"{mode}、絕育 {neutered}、勾 {shown}：要不要讀基因");
                    }
            var neuteredRat = WithRat(rat, f => { f.Neutered = true; return f; });
            Check(!RatRows(RatRules.Lines(EnL, neuteredRat, RatStatus.None, null, null, genesOn, g, null)).Contains("[Normal,Grey]"), "絕育的字拿不到（null）：不寫");
            Eq(RatRules.Lines(EnL, neuteredRat, RatStatus.None, null, null, genesOn, g, "Neutered").Count(l => l.Text.Contains("color=#7A9D4A")), 0, "絕育的不寫基因");
            Eq(RatRules.Lines(EnL, rat, RatStatus.None, null, null, genesOn, null, null).Count(l => l.Wraps), 0, "顯示基因或絕育、基因沒讀（null）：沒有基因那行");
            // 預設（顯示基因或絕育）：沒絕育的最後一行是勾選的基因（預設長仔免）、絕育的最後一行灰字
            Eq(RatRows(RatRules.Lines(HantL, neuteredRat, RatStatus.None, null, null, new Display(), g, "絕育")).Split(" / ").Last(), "絕育[Normal,Grey]", "預設：絕育的灰字「絕育」");
            var byDefault = RatRules.Lines(HantL, rat, RatStatus.None, null, null, new Display(), g, "絕育");
            Eq(byDefault.Count, 2, "預設：沒絕育的是第一行（HP 40% 在第一行）＋基因那行");
            Eq(Regex.Replace(byDefault[1].Text, "<[^>]+>", ""), "長1.12 仔3.2 免33", "預設：基因那行寫長仔免");
            Eq(RatRules.Lines(HantL, rat, RatStatus.None, null, null, new Display { RatGenes = RatGenesMode.NeuteredOnly }, g, "絕育").Count, 1, "只顯示絕育：沒絕育的只有第一行");
        }

        /// <summary>
        /// 「顯示哪些基因」的全名（1.13.0 起寫在子清單的每一行）：遊戲字串表的 key、去掉頭尾空白與尾端的冒號（en、zh、fr 的例子；fr 的空白是不斷行空白），
        /// 取到空的或 key 本身時不掛；讀得到 build/game-text 時 8 種語言的全名都整理得出來。
        /// </summary>
        static void RatGeneNames()
        {
            Eq(string.Join(",", RatRules.GeneNameKeys), "husbandry_stat_growth_rate,husbandry_stat_litter_size,husbandry_stat_immunity,husbandry_stat_max_health,"
                + "husbandry_stat_longevity,husbandry_stat_hunger_rate,husbandry_tooltip_fertility", "全名的 key 照 RatGene 的順序");
            Eq(RatRules.GeneNameKeys.Length, RatRules.GeneCount, "七個基因都有全名");
            string nbsp = ((char)0xA0).ToString();
            var cases = new (string word, string want)[]
            {
                ("Growth Rate", "Growth Rate"), ("Fertility: ", "Fertility"), ("繁殖力： ", "繁殖力"), ("生长速度", "生长速度"),
                ("Taux de croissance" + nbsp, "Taux de croissance"), ("Fertilité" + nbsp + ": ", "Fertilité"), ("Petits par portée (estimation)" + nbsp + ":", "Petits par portée (estimation)"),
                ("Скорость наступления голода:", "Скорость наступления голода"), ("  Immunity  ", "Immunity"), ("a::", "a"),
                ("", null), (null, null), ("   ", null), (":", null), (" ： ", null),
            };
            foreach (var (word, want) in cases) Eq(RatRules.GeneFullName(word, "husbandry_tooltip_fertility"), want, $"全名「{word}」");
            Eq(RatRules.GeneFullName("husbandry_tooltip_fertility", "husbandry_tooltip_fertility"), null, "取到 key 本身（字串表還沒載入）：不掛");
            // 讀得到遊戲的字串表（build/game-text，tools/game_text.py 抽的）時：8 種語言、7 項都整理得出來，沒有殘留的冒號與頭尾空白
            string gameText = Path.GetFullPath(Path.Combine(SourceDir(), "..", "..", "..", "..", "build", "game-text"));
            if (!Directory.Exists(gameText)) { Console.WriteLine("（沒有 build/game-text：基因全名只比上面的例子）"); return; }
            foreach (var code in new[] { "en", "zh", "ru", "de", "ja", "fr", "es", "pl" })
            {
                var table = GameMechanic(gameText, code);
                if (table == null) { Check(false, $"{code} 讀得到 Mechanic.json"); continue; }
                foreach (var key in RatRules.GeneNameKeys)
                {
                    string raw = table.TryGetValue(key, out var v) ? v : null;
                    string name = RatRules.GeneFullName(raw, key);
                    Check(name != null && name == name.Trim() && !name.EndsWith(":") && !name.EndsWith("：") && !name.Contains("[g:"), $"{code} {key} 的全名「{name}」");
                }
            }
            var en = GameMechanic(gameText, "en");
            if (en != null) Eq(RatRules.GeneFullName(en["husbandry_tooltip_fertility"], "husbandry_tooltip_fertility"), "Fertility", "en 繁殖力：Fertility");
            var zh = GameMechanic(gameText, "zh");
            if (zh != null) Eq(RatRules.GeneFullName(zh["husbandry_tooltip_fertility"], "husbandry_tooltip_fertility"), "繁殖力", "zh 繁殖力：繁殖力");
            var fr = GameMechanic(gameText, "fr");
            if (fr != null) Eq(RatRules.GeneFullName(fr["husbandry_stat_growth_rate"], "husbandry_stat_growth_rate"), "Taux de croissance", "fr 生長速度：Taux de croissance（去掉尾端的不斷行空白）");
        }

        /// <summary>遊戲字串表的 Mechanic（build/game-text/&lt;code&gt;/Mechanic.json，key → 字）；讀不到回 null。</summary>
        static Dictionary<string, string> GameMechanic(string gameText, string code)
        {
            string path = Path.Combine(gameText, code, "Mechanic.json");
            if (!File.Exists(path)) return null;
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
            var d = new Dictionary<string, string>();
            foreach (var p in doc.RootElement.EnumerateObject())
                if (p.Value.ValueKind == System.Text.Json.JsonValueKind.String) d[p.Name] = p.Value.GetString();
            return d;
        }

        /// <summary>照抄遊戲 LocGenderHelper.genderTokenRegex（Rev16 反編譯 LocGenderHelper.cs）：「[g:雄|雌]」或「[g:雄|雌|中性]」。</summary>
        static readonly Regex GameGenderRegex = new Regex(@"\[g:([^\[\]|]*)\|([^\[\]|]*)(?:\|([^\[\]|]*))?\]");

        /// <summary>照抄遊戲 LocGenderHelper.Resolve：雄取第一段、雌取第二段、中性取第三段（沒有第三段時取第一段）。</summary>
        static string GameResolve(string text, AnimalSex sex) => text == null || !text.Contains("[g:") ? text : GameGenderRegex.Replace(text, m =>
            sex == AnimalSex.Male ? m.Groups[1].Value : sex == AnimalSex.Female ? m.Groups[2].Value : m.Groups[3].Success ? m.Groups[3].Value : m.Groups[1].Value);

        /// <summary>
        /// 老鼠的狀態字用 mod 自己的字：9 種語言的 csv 都有 info_status_low_immunity／_prion／_neutered，
        /// 逐字是定稿；3×1 老鼠放不下的（英文的免疫力低下，法、西的免疫力低下，西、俄的朊病毒病，俄的絕育）是短字、不等於遊戲的長原字，其他照抄遊戲的原字
        /// （讀得到 build/game-text 就和遊戲的原字比，讀不到只比清單）；性別標記照遊戲的格式、解得開；Strings 照語言取得到；最長字串模式量得到。
        /// </summary>
        static void RatModStatusWords()
        {
            var words = new (string Key, string GameKey, Func<Strings, string> Get, Dictionary<string, string> Want, string Longest)[]
            {
                ("info_status_low_immunity", "husbandry_status_immunocomp", s => s.LowImmunity, new Dictionary<string, string>
                {
                    ["en"] = "Low immunity", ["zh"] = "免疫力低下", ["zh-Hant"] = "免疫力低下", ["de"] = "Immungeschwächt", ["es"] = "[g:Inmunodeprimido|Inmunodeprimida]",
                    ["fr"] = "[g:Immunodéprimé|Immunodéprimée]", ["ja"] = "免疫不全", ["pl"] = "Obniżona odporność", ["ru"] = "Иммунодефицит",
                }, "pl"),
                ("info_status_prion", "husbandry_status_prion", s => s.Prion, new Dictionary<string, string>
                {
                    ["en"] = "Prion Disease", ["zh"] = "朊病毒病", ["zh-Hant"] = "朊病毒病", ["de"] = "Prionenerkrankung", ["es"] = "Enfermedad priónica",
                    ["fr"] = "Maladie à prions", ["ja"] = "プリオン病", ["pl"] = "Choroba prionowa", ["ru"] = "Прионная болезнь",
                }, "es"),
                ("info_status_neutered", "husbandry_status_neutered", s => s.Neutered, new Dictionary<string, string>
                {
                    ["en"] = "Neutered", ["zh"] = "绝育", ["zh-Hant"] = "絕育", ["de"] = "Kastriert", ["es"] = "[g:Castrado|Castrada]",
                    ["fr"] = "Animal stérilisé", ["ja"] = "去勢済み", ["pl"] = "Wysterylizowane", ["ru"] = "[g:Стерилизован|Стерилизована]",
                }, "fr"),
            };
            // 比 3×1 老鼠寬的遊戲原字：寫死在這裡（遊戲的字串不會被翻譯改），csv 的短字不能是它、解開後也要比它短
            var longOriginals = new Dictionary<(string Key, string Lang), string>
            {
                [("info_status_low_immunity", "en")] = "Immunocompromised",
                [("info_status_low_immunity", "fr")] = "Animal immunodéprimé",
                [("info_status_low_immunity", "es")] = "[g:Inmunocomprometido|Inmunocomprometida]",
                [("info_status_prion", "es")] = "Enfermedad de priones",
                [("info_status_prion", "ru")] = "Прионное заболевание",
                [("info_status_neutered", "ru")] = "Стерилизованное животное",
            };
            string gameText = Path.GetFullPath(Path.Combine(SourceDir(), "..", "..", "..", "..", "build", "game-text"));
            bool haveGame = Directory.Exists(gameText);
            var csvs = new Dictionary<string, Dictionary<string, string>>();
            var tables = new Dictionary<string, Dictionary<string, string>>();
            foreach (var w in words)
                foreach (var (lang, want) in w.Want)
                {
                    if (!csvs.TryGetValue(lang, out var csv)) csvs[lang] = csv = ReadCsv(Path.Combine(Loc.LocalizationDir, lang + ".csv"));
                    string got = csv.TryGetValue(w.Key, out var v) ? v : null;
                    Eq(got, want, $"{lang}.csv {w.Key}");
                    Eq(w.Get(LangStrings.For(lang)), want, $"{lang} Strings 取得到 {w.Key}");
                    Check(want.Length > 0 && want.Trim() == want && !want.Contains('{') && !want.Contains(',') && !want.Contains('"') && !want.Contains('\n'),
                        $"{lang} {w.Key}：一行、沒有佔位符、逗號、引號與頭尾空白");
                    // 性別標記照遊戲的格式（遊戲的 regex 認得、三種性別都解得開）；沒有標記的照原字
                    if (!want.Contains("[g:")) Eq(GameResolve(want, AnimalSex.Female), want, $"{lang} {w.Key} 沒有性別標記：照原字");
                    else
                    {
                        Check(GameGenderRegex.IsMatch(want), $"{lang} {w.Key} 的性別標記照遊戲的格式（遊戲的 regex 認得）");
                        foreach (var sex in new[] { AnimalSex.Male, AnimalSex.Female, AnimalSex.None })
                        {
                            string r = GameResolve(want, sex);
                            Check(!r.Contains("[g:") && !r.Contains('|') && !r.Contains(']') && r.Length > 0, $"{lang} {w.Key} 照 {sex} 解開後沒有殘留的標記");
                        }
                    }
                    if (longOriginals.TryGetValue((w.Key, lang), out var orig))
                    {
                        // 放不下的換成 mod 自己的短字：不是遊戲的長原字，三種性別解開後都比原字短
                        Check(got != null && got != orig, $"{lang}.csv {w.Key} 是 mod 自己的短字、不等於遊戲原字「{orig}」");
                        foreach (var sex in new[] { AnimalSex.Male, AnimalSex.Female, AnimalSex.None })
                            Check(got != null && GameResolve(got, sex).Length < GameResolve(orig, sex).Length, $"{lang} {w.Key} 照 {sex} 解開後比遊戲原字短");
                    }
                    if (!haveGame) continue;
                    // 繁中照抄簡中（遊戲沒有繁中的字串表，繁中 mod 畫的時候轉）；繁中的絕育是繁中 mod 的譯文「絕育」，不和簡中比
                    string code = lang == "zh-Hant" ? "zh" : lang;
                    if (!tables.TryGetValue(code, out var table)) tables[code] = table = GameMechanic(gameText, code);
                    if (table == null) { Check(false, $"{code} 讀得到遊戲的 Mechanic.json"); continue; }
                    string game = table.TryGetValue(w.GameKey, out var g) ? g : null;
                    if (orig != null) Eq(game, orig, $"{lang} 遊戲的 {w.GameKey} 就是測試寫死的長原字（遊戲更新改了字時回來看還要不要短字）");
                    else if (lang == "zh-Hant" && w.Key == "info_status_neutered") Eq(want, "絕育", "zh-Hant 絕育照繁中 mod 的譯文");
                    else Eq(want, game, $"{lang}：{w.Key} 和遊戲的 {w.GameKey} 原字一樣");
                }
            Eq((GameResolve(words[0].Want["es"], AnimalSex.Male), GameResolve(words[0].Want["es"], AnimalSex.Female)), ("Inmunodeprimido", "Inmunodeprimida"), "es 免疫力低下照遊戲的 regex：雄、雌");
            Eq((GameResolve(words[0].Want["fr"], AnimalSex.Male), GameResolve(words[0].Want["fr"], AnimalSex.Female)), ("Immunodéprimé", "Immunodéprimée"), "fr 免疫力低下照遊戲的 regex：雄、雌");
            Eq((GameResolve(words[2].Want["ru"], AnimalSex.Male), GameResolve(words[2].Want["ru"], AnimalSex.Female), GameResolve(words[2].Want["ru"], AnimalSex.None)),
                ("Стерилизован", "Стерилизована", "Стерилизован"), "ru 絕育照遊戲的 regex：雄、雌、中性（沒有第三段取第一個）");
            Eq((GameResolve(words[2].Want["es"], AnimalSex.Male), GameResolve(words[2].Want["es"], AnimalSex.Female)), ("Castrado", "Castrada"), "es 絕育照遊戲的 regex：雄、雌");
            if (!haveGame) Console.WriteLine("（沒有 build/game-text：老鼠的 mod 狀態字只比清單）");
            // 最長字串模式：西文的字要照解開後的寬比（標記不算寬：俄文的絕育連標記 30 字，解開後 13 字，比法文 Animal stérilisé 窄）
            bool oldLongest = Loc.Longest;
            try
            {
                Loc.Longest = true;
                foreach (var w in words)
                {
                    var western = w.Want.Where(kv => LocPick.Western.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value);
                    Eq(LocPick.Widest(western, s => s.Length), w.Longest, $"最長字串模式：{w.Key} 挑 {w.Longest}（西文的標記不算寬）");
                    Eq(Loc.Get(w.Key), w.Want[w.Longest], $"最長字串模式下取到的 {w.Key} 是 {w.Longest}（照 csv 量）");
                }
            }
            finally { Loc.Longest = oldLongest; }
            LangStrings.For(Lang.En);
            foreach (var w in words) Check(w.Get(EnL) == w.Want["en"] && w.Get(En) == w.Get(EnL) && w.Get(HantL) == w.Want["zh-Hant"], $"{w.Key}：長短前綴一樣");
        }

        /// <summary>動物籠與捕鼠夾。</summary>
        static void RatCageAndTrap()
        {
            // 耐久低：自己的、耐久嚴格小於 20
            foreach (var (health, owned, low) in new[] { (19, true, true), (20, true, false), (0, true, true), (100, true, false), (5, false, false) })
            {
                var f = new CageFacts { Owned = owned, Health = health, MaxHealth = 100 };
                Eq(RatRules.CageLow(f), low, $"籠子耐久 {health}（自己的 {owned}）：耐久低");
                Eq(MachineLogic.OtherStatus(OtherKind.Cage, new OtherFacts { Owned = owned, CageLow = RatRules.CageLow(f) }).ToString(), low ? "警告" : "無", $"籠子耐久 {health}（自己的 {owned}）：⚠");
                var reason = RatRules.CageReason(HantL, f, All);
                Eq(reason.HasValue ? $"{reason.Value.Text}[{reason.Value.Color}]" : "-", low ? "耐久低[Orange]" : "-", $"籠子耐久 {health}（自己的 {owned}）：原因行");
                Eq(RatRules.CageReason(HantL, f, new Display { Durability = false }).HasValue, false, $"籠子耐久 {health}：「顯示耐久度」關掉沒有原因行（主線定的：同一個開關）");
            }
            Eq(RatRules.CageReason(EnL, new CageFacts { Owned = true, Health = 3, MaxHealth = 100 }, All).Value.Text, "Low durability", "en 原因：Low durability");
            Eq(RatRules.CageReason(HansL, new CageFacts { Owned = true, Health = 3, MaxHealth = 100 }, All).Value.Text, "耐久低", "簡中原因：耐久低");
            // 耐久那行：照任何物品的耐久度那行（剩 1/4 以下橘字）
            foreach (var (health, max, line) in new[] { (100, 100, "Dur 100[White]"), (26, 100, "Dur 26[White]"), (25, 100, "Dur 25[Orange]"), (18, 100, "Dur 18[Orange]"), (50, 200, "Dur 50[Orange]"),
                (51, 200, "Dur 51[White]"), (0, 100, "Dur 0[Orange]") })
            {
                var x = new ItemExtras();
                RatRules.CageDurability(x, new CageFacts { Owned = true, Health = health, MaxHealth = max });
                var lines = Rules.ExtraLines(EnL, x, All);
                Eq(lines.Count == 1 ? $"{lines[0].Text}[{lines[0].Color}]" : "-", line, $"籠子耐久 {health}/{max} 那行");
                Eq(Rules.ExtraLines(EnL, x, new Display { Durability = false }).Count, 0, $"籠子耐久 {health}/{max}：「顯示耐久度」關掉沒有那行");
            }
            // 原因在最上面（名稱後面）：body 是原因、耐久接在後面（WithExtras）
            var cx = new ItemExtras();
            RatRules.CageDurability(cx, new CageFacts { Owned = true, Health = 18, MaxHealth = 100 });
            var body = new List<Line> { RatRules.CageReason(HantL, new CageFacts { Owned = true, Health = 18, MaxHealth = 100 }, All).Value };
            Eq(string.Join(" / ", Rules.WithName("老鼠的家", true, Rules.WithExtras(body, HantL, cx, All)).Select(l => l.Text)), "老鼠的家 / 耐久低 / 耐久 18", "取了名的籠子：名稱、耐久低、耐久 18");
            // 捕鼠夾：自己的、格槽裡是老鼠（死活都算）才 ✓
            foreach (var (caught, owned, icons) in new[] { (true, true, "完成"), (false, true, "無"), (true, false, "無") })
                Eq(MachineLogic.OtherStatus(OtherKind.MouseTrap, new OtherFacts { Owned = owned, TrapCaught = caught }).ToString(), icons, $"捕鼠夾（抓到 {caught}、自己的 {owned}）");
            var done = MachineLogic.OtherStatus(OtherKind.MouseTrap, new OtherFacts { Owned = true, TrapCaught = true });
            Eq(new IconSettings().Visible(done).ToString(), "完成", "捕鼠夾的 ✓ 跟著「顯示完成圖示」");
            Eq(new IconSettings { Done = false }.Visible(done).ToString(), "無", "完成圖示關掉：捕鼠夾不畫");
            Eq(new IconSettings { TurboReady = false }.Visible(done).ToString(), "完成", "增壓器的開關不管捕鼠夾");
            // 捕鼠夾裡是什麼（死老鼠、活老鼠、乳酪、空）由 RatReader.TrapCaught 讀：原始碼查
            string reader = File.ReadAllText(Path.Combine(Path.GetFullPath(Path.Combine(SourceDir(), "..", "..")), "mod", "src", "RatReader.cs"));
            Check(Body(reader, "internal static bool TrapCaught(").Contains("var caught = RatTrap.GetTrapSlot(trap)?.childItem;")
                && Body(reader, "internal static bool TrapCaught(").Contains("return caught != null && caught.IsTag(AnimalTag);"),
                "捕鼠夾：格槽的 childItem 有 ANIMAL_ITEM_TAG 就算（死活都算、乳酪與空的不算）");
        }

        /// <summary>
        /// 自己的圖示和箱子上的圖示合併、BoxSummary 對老鼠與捕鼠夾。決定 366 起籠子、捕鼠夾自己的圖示算箱子上的動物那一邊：
        /// 照 ItemReader.WithBox 的做法（自己的照「在箱子上顯示動物圖示」換算，再和箱子上換算好的那份合併）。
        /// </summary>
        static void RatMergeAndBoxes()
        {
            var warn = new ItemStatus(StatusIcon.Warning, false);
            var idle = new ItemStatus(StatusIcon.Idle, false);
            var done = new ItemStatus(StatusIcon.None, true);
            var ready = new ItemStatus(StatusIcon.None, false, false, true);
            var cfg = new IconSettings();
            // box 是箱子上換算好的那份（ContainerStatus 的結果）
            var cases = new (string what, IconSettings cfg, ItemStatus own, ItemStatus box, string merged)[]
            {
                ("籠子耐久低 ⚠＋箱子沒事", cfg, warn, default, "警告"),
                ("籠子耐久低 ⚠＋裡面的老鼠 ⚠", cfg, warn, warn, "警告"),
                ("籠子沒事＋裡面的老鼠 ⚠", cfg, default, warn, "警告"),
                ("籠子耐久低 ⚠＋箱子 💤：⚠（有 ⚠ 就是 ⚠）", cfg, warn, idle, "警告"),
                ("警告圖示關掉：籠子的 ⚠ 拿掉、箱子的 💤 留著", new IconSettings { Warning = false }, warn, idle, "閒置"),
                ("捕鼠夾 ✓＋箱子 ⚠（夾子裡的老鼠挨餓）：⚠＋✓", cfg, done, warn, "警告＋完成"),
                ("捕鼠夾 ✓、完成圖示關掉：沒有", new IconSettings { Done = false }, done, default, "無"),
                ("捕鼠夾 ✓＋箱子的增壓器就緒", cfg, done, ready, "完成＋就緒"),
                ("都沒有", cfg, default, default, "無"),
                // 決定 366：籠子的耐久低、捕鼠夾的 ✓ 跟著「在箱子上顯示動物圖示」，不跟機器那個
                ("動物那個不顯示：籠子的耐久低不畫", new IconSettings { Animals = AnimalIconMode.Off }, warn, default, "無"),
                ("動物那個只有警告：籠子的耐久低照畫", new IconSettings { Animals = AnimalIconMode.WarningOnly }, warn, default, "警告"),
                ("動物那個全部：籠子的耐久低照畫", new IconSettings { Animals = AnimalIconMode.All }, warn, default, "警告"),
                ("動物那個只有警告：捕鼠夾的 ✓ 不畫", new IconSettings { Animals = AnimalIconMode.WarningOnly }, done, default, "無"),
                ("動物那個不顯示：捕鼠夾的 ✓ 不畫", new IconSettings { Animals = AnimalIconMode.Off }, done, default, "無"),
                ("機器那個不顯示：籠子的耐久低照畫", new IconSettings { Containers = ContainerIconMode.Off }, warn, default, "警告"),
                ("機器那個不顯示：捕鼠夾的 ✓ 照畫", new IconSettings { Containers = ContainerIconMode.Off }, done, default, "完成"),
                ("動物那個不顯示：籠子的耐久低不畫，箱子上機器的 💤 照舊", new IconSettings { Animals = AnimalIconMode.Off }, warn, idle, "閒置"),
            };
            foreach (var (what, c, own, box, merged) in cases)
            {
                var m = IconSettings.Merge(box, c.AnimalStatus(own));
                Eq(m.ToString(), merged, what);
                Eq(c.Visible(m).ToString(), c.Visible(c.Visible(m)).ToString(), $"{what}：再過 Visible 不會變");
            }
            // 箱子裡老鼠的 ⚠ 全部算：AddAnimal（動物那一邊）
            var ratWarn = MachineLogic.OtherStatus(OtherKind.Rat, new OtherFacts { Owned = true, RatWarning = true });
            var ratOk = MachineLogic.OtherStatus(OtherKind.Rat, new OtherFacts { Owned = true });
            Check(ratOk.IsEmpty, "沒事的老鼠：全店快照不加到箱子（狀態是空的就跳過）");
            Check(MachineLogic.IsAnimal(OtherKind.Rat) && MachineLogic.IsAnimal(OtherKind.Cage) && MachineLogic.IsAnimal(OtherKind.MouseTrap) && MachineLogic.IsAnimal(OtherKind.Fish)
                && !MachineLogic.IsAnimal(OtherKind.DisposableTurbo) && !MachineLogic.IsAnimal(OtherKind.None), "算動物那一邊的：魚、老鼠、動物籠、捕鼠夾（一次性渦輪增壓器在機器那一邊）");
            var cage = new BoxSummary();
            cage.AddAnimal(ratWarn);
            cage.AddAnimal(ratWarn);
            Eq((cage.AnimalWarning, cage.Animals, cage.Warning, cage.Others, cage.Machines), (2, 2, 0, 0, 0), "籠子裡兩隻有 ⚠ 的老鼠：動物的 ⚠ 2、動物 2 個，機器那一邊都是 0");
            Eq(new IconSettings().ContainerStatus(cage).ToString(), "警告", "箱子上的圖示：⚠");
            Eq(new IconSettings().BoxStatus(cage).ToString(), "無", "機器那一邊不算老鼠");
            Eq(new IconSettings { Animals = AnimalIconMode.WarningOnly }.ContainerStatus(cage).ToString(), "警告", "動物那個只有警告：⚠");
            Eq(new IconSettings { Animals = AnimalIconMode.Off }.ContainerStatus(cage).ToString(), "無", "動物那個不顯示：沒有");
            Eq(new IconSettings { Containers = ContainerIconMode.Off }.ContainerStatus(cage).ToString(), "警告", "機器那個不顯示：老鼠的 ⚠ 照畫");
            Eq(new IconSettings { Warning = false }.ContainerStatus(cage).ToString(), "無", "警告圖示關掉：沒有");
            var trapBox = new BoxSummary();
            trapBox.AddAnimal(MachineLogic.OtherStatus(OtherKind.MouseTrap, new OtherFacts { Owned = true, TrapCaught = true }));
            Eq((trapBox.AnimalDone, trapBox.Animals, trapBox.Done), (1, 1, 0), "箱子裡一個抓到老鼠的捕鼠夾：動物的 ✓ 1、動物 1 個");
            Eq(new IconSettings().ContainerStatus(trapBox).ToString(), "完成", "箱子：✓");
            Eq(new IconSettings { Animals = AnimalIconMode.WarningOnly }.ContainerStatus(trapBox).ToString(), "無", "動物那個只有警告：拿掉 ✓");
            Eq(new IconSettings { Containers = ContainerIconMode.WarningAndIdle }.ContainerStatus(trapBox).ToString(), "完成", "機器那個警告和閒置：捕鼠夾的 ✓ 照畫（不跟機器那個）");
            Eq(new IconSettings { Done = false }.ContainerStatus(trapBox).ToString(), "無", "完成圖示關掉：沒有");
            Check(new IconSettings { Warning = false, Idle = IdleIconMode.Off, Done = true, TurboReady = false }.ShowsAnimals, "只開完成圖示、動物那個全部：要查箱子（捕鼠夾的 ✓）");
            Check(!new IconSettings { Warning = false, Idle = IdleIconMode.Off, Done = true, TurboReady = false, Animals = AnimalIconMode.WarningOnly }.ShowsAnimals,
                "只開完成圖示、動物那個只有警告：動物那一邊畫不出來");
            var cageInBox = new BoxSummary();
            cageInBox.AddAnimal(MachineLogic.OtherStatus(OtherKind.Cage, new OtherFacts { Owned = true, CageLow = true }));
            Eq(new IconSettings().ContainerStatus(cageInBox).ToString(), "警告", "籠子自己的耐久低 ⚠ 也照非機器的規則算到裝它的箱子（動物那一邊）");
            Eq(cage.ToString(), "警告 0、閒置 0、空機器 0、完成 0（0 台）、動物 2 個（警告 2、完成 0）", "全店核對的字：動物 2 個");
        }

        /// <summary>老鼠頁的 5 個設定。</summary>
        static void RatSettings()
        {
            var defs = new[] { SettingDefs.ShowRatDisease, SettingDefs.ShowRatPrion, SettingDefs.ShowRatGenes, SettingDefs.RatGeneValue, SettingDefs.RatGenesShown };
            var keys = new[] { "ShowRatDisease", "ShowRatPrion", "ShowRatGenes", "RatGeneValue", "RatGenesShown" };
            var defaults = new[] { "Text", "Text", "GenesOrNeutered", "Average", "Growth,Litter,Immunity" };
            for (int i = 0; i < defs.Length; i++)
            {
                var d = defs[i];
                Check(d.Page == SettingPage.Rats && d.Key == keys[i], $"{keys[i]}：老鼠頁、key 定了不改");
                Eq(d.NameOf(d.Default), defaults[i], $"{keys[i]} 的預設");
                if (i > 0) Eq(d.Index, defs[i - 1].Index + 1, $"{keys[i]} 排在 {keys[i - 1]} 後面");
            }
            Check(defs.Take(4).All(d => d.IsChoice) && defs[4].IsFlags, "前四個三選一、最後一個是勾選列");
            Eq(string.Join(",", SettingDefs.ShowRatDisease.Choices), "Off,Text,Warning", "生病的選項（存的名稱）");
            Eq(string.Join(",", SettingDefs.ShowRatGenes.Choices), "Off,NeuteredOnly,GenesOrNeutered", "基因和絕育的選項");
            Eq(string.Join(",", SettingDefs.RatGeneValue.Choices), "Average,Best,Worst", "基因的值的選項");
            Eq(string.Join(",", SettingDefs.RatGenesShown.Choices), "Growth,Litter,Immunity,MaxHealth,Longevity,Hunger,Fertility", "勾選列每一項存的名稱");
            Eq(defs[0].Index, SettingDefs.ShowRatWeight.Index + 1, "老鼠頁接在動物頁（1.8.0 起最後是飼料那行顯示）後面；決定 592 起第一列是老鼠的體重");
            Eq(SettingDefs.ShowRatWeight.Index, SettingDefs.FeedLineShows.Index + 1, "老鼠的體重是老鼠頁第一列（位置是 Claude 定的）");
            Eq(defs[4].Index, SettingDefs.ShowPrinterChipNames.Index - 1, "老鼠頁後面是槍械頁（1.8.0 拿掉特殊頁，加掃描器頁；1.11.0 第二段在掃描器頁前面加槍械頁）");
            Eq(SettingDefs.All.Count(d => d.Page == SettingPage.Rats), 6, "老鼠頁 6 個（加老鼠的體重）");
            Check(SettingDefs.AffectsSnapshot(SettingDefs.ShowRatDisease) && SettingDefs.AffectsSnapshot(SettingDefs.ShowRatPrion)
                && !SettingDefs.AffectsSnapshot(SettingDefs.ShowRatGenes) && !SettingDefs.AffectsSnapshot(SettingDefs.RatGeneValue) && !SettingDefs.AffectsSnapshot(SettingDefs.RatGenesShown),
                "會影響全店快照：生病、朊病毒病（箱子的台數跟著變）；基因的三個不影響");
            // 讀：沒寫用預設、不記問題；舊 ModConfig 一樣
            var problems = new List<string>();
            var v = SettingValues.Parse(new Dictionary<string, string> { ["ShowUseCount"] = "false" }, problems);
            Check(problems.Count == 0 && v.Get(defs[0]) == 1 && v.Get(defs[1]) == 1 && v.Get(defs[2]) == 2 && v.Get(defs[3]) == 0 && v.Get(defs[4]) == 7, "沒寫：用預設、不記問題");
            var notes = new List<string>();
            var old = SettingValues.FromOldConfig(new Dictionary<string, string> { ["ShowRatDisease"] = "", ["RatGenesShown"] = "" }, problems, notes);
            Check(problems.Count == 0 && notes.Count == 0 && old.Get(defs[0]) == 1 && old.Get(defs[4]) == 7, "舊的 ModConfig（探測到 \"\"）：用預設、不記問題、不記轉換");
            // 讀寫來回
            v = SettingValues.Parse(new Dictionary<string, string>
            {
                ["ShowRatDisease"] = "warning", ["ShowRatPrion"] = " Off ", ["ShowRatGenes"] = "genesOrNeutered", ["RatGeneValue"] = "WORST", ["RatGenesShown"] = "Hunger, fertility",
            }, problems);
            Check(problems.Count == 0 && v.Get(defs[0]) == 2 && v.Get(defs[1]) == 0 && v.Get(defs[2]) == 2 && v.Get(defs[3]) == 2 && v.Get(defs[4]) == 96, "讀得懂（不分大小寫、去空白）");
            var written = v.Entries().ToDictionary(e => e.key, e => e.kind == SettingKind.Toggle ? (e.value != 0 ? "true" : "false") : e.name);
            Eq((written["ShowRatDisease"], written["ShowRatPrion"], written["ShowRatGenes"], written["RatGeneValue"], written["RatGenesShown"]),
                ("Warning", "Off", "GenesOrNeutered", "Worst", "Hunger,Fertility"), "寫出去的是名稱（勾選列照固定順序用逗號接）");
            Check(v.Entries().First(e => e.key == "RatGenesShown").kind == SettingKind.Flags, "Entries：勾選列的種類是 Flags（Settings.Save 寫名稱）");
            var back = SettingValues.Parse(written, problems);
            foreach (var d in defs) Eq(back.Get(d), v.Get(d), $"{d.Key} 寫出讀回一樣");
            // 壞值：退回預設、記一行
            problems.Clear();
            var bad = SettingValues.Parse(new Dictionary<string, string> { ["ShowRatDisease"] = "1", ["ShowRatGenes"] = "Scanner", ["RatGenesShown"] = "Growth,Speed" }, problems);
            Check(bad.Get(defs[0]) == 1 && bad.Get(defs[2]) == 2 && bad.Get(defs[4]) == 7, "壞值：退回預設");
            Eq(string.Join("、", problems), "ShowRatDisease＝1、ShowRatGenes＝Scanner、RatGenesShown＝Growth,Speed", "壞值：各記一行（數字不收，照其他選項）");
            // 開發中存的舊值（1.6.0 還沒發布，不搬）：讀不懂、退回預設（是顯示基因或絕育），記一行
            foreach (var oldValue in new[] { "WithScanner", "Always", "withscanner" })
            {
                problems.Clear();
                var o = SettingValues.Parse(new Dictionary<string, string> { ["ShowRatGenes"] = oldValue }, problems);
                Eq(o.Get(defs[2]), (int)RatGenesMode.GenesOrNeutered, $"開發中存的 {oldValue}：退回預設（顯示基因或絕育）");
                Eq(string.Join("、", problems), $"ShowRatGenes＝{oldValue}", $"開發中存的 {oldValue}：記一行");
            }
            // 恢復老鼠頁
            var r = new SettingValues();
            r.Set(defs[0], 2); r.Set(defs[1], 0); r.Set(defs[2], 0); r.Set(defs[3], 1); r.Set(defs[4], 0);
            r.Set(SettingDefs.ShowAnimalSex, 0);
            Eq(r.ResetPage(SettingPage.Rats), 5, "恢復老鼠頁：5 個");
            Check(r.PageIsDefault(SettingPage.Rats) && !r.On(SettingDefs.ShowAnimalSex) && !r.PageIsDefault(SettingPage.Animals), "恢復老鼠頁不動動物頁");
            Eq(r.ResetPage(SettingPage.Rats), 0, "已經是預設：改了 0 個");
            // 拖滑桿那套「還沒存的改動」照樣看得懂勾選列（PendingChanges 只比值）
            var pending = new PendingChanges();
            var pv = new SettingValues();
            pending.Note(defs[4], pv.Get(defs[4]));
            pv.Set(defs[4], 3);
            Check(pending.Changed(pv), "PendingChanges：勾選列改了");
            pv.Set(defs[4], 7);
            Check(!pending.Changed(pv), "PendingChanges：改回原本的值");
            // 分頁
            foreach (var (lang, tab) in new[] { (Lang.En, "Rats"), (Lang.ZhHans, "老鼠"), (Lang.ZhHant, "老鼠") })
            {
                Loc.Use(lang);
                Eq(SettingDefs.PageLabel(SettingPage.Rats), tab, $"{lang} 老鼠頁的名稱");
            }
            Loc.Use(Lang.En);
            Eq(((int)SettingPage.Animals, (int)SettingPage.Rats, (int)SettingPage.Firearms, (int)SettingPage.Scanners, SettingDefs.PageCount), (7, 8, 9, 10, 11),
                "動物 7、老鼠 8、槍械 9、掃描器 10、共 11 頁（1.8.0 拿掉特殊頁，加掃描器；1.11.0 第二段加槍械）");
            Check(Enumerable.Range(0, 11).All(SettingDefs.IsValidTab) && !SettingDefs.IsValidTab(11), "window.tab 0～10 收（1.11.0 第二段起 9 是槍械頁、10 是掃描器頁）、11 不收");
        }

        /// <summary>勾選列（SettingKind.Flags）的存法：None、大小寫、空白、認不得的名稱。</summary>
        static void RatFlags()
        {
            var d = SettingDefs.RatGenesShown;
            var cases = new (string text, bool ok, int value)[]
            {
                ("Growth,Litter,Immunity", true, 7), ("growth,LITTER,immunity", true, 7), (" Growth , Litter ", true, 3), ("Fertility,Growth", true, 65),
                ("Growth,Litter,Immunity,MaxHealth,Longevity,Hunger,Fertility", true, 127), ("Hunger", true, 32), ("Growth,Growth", true, 1),
                ("None", true, 0), ("none", true, 0), (" NONE ", true, 0),
                ("None,Growth", false, 7), ("Growth,None", false, 7), ("Growth,,Litter", false, 7), ("Growth,", false, 7), (",", false, 7), ("Speed", false, 7),
                ("Growth;Litter", false, 7), ("7", false, 7), ("true", false, 7), ("", false, 7), ("   ", false, 7),
            };
            foreach (var (text, ok, value) in cases)
            {
                bool got = d.TryParse(text, out int v);
                Eq((got, v), (ok, value), $"勾選列讀「{text}」");
            }
            Check(!d.TryParse(null, out _), "勾選列讀 null：讀不懂");
            var names = new (int value, string name)[] { (0, "None"), (7, "Growth,Litter,Immunity"), (65, "Growth,Fertility"), (127, "Growth,Litter,Immunity,MaxHealth,Longevity,Hunger,Fertility"), (8, "MaxHealth") };
            foreach (var (value, name) in names)
            {
                Eq(d.NameOf(value), name, $"勾選列 {value} 寫成「{name}」");
                Check(d.TryParse(name, out int back) && back == value, $"勾選列「{name}」讀回 {value}");
            }
            Check(d.IsValid(0) && d.IsValid(127) && !d.IsValid(128) && !d.IsValid(-1), "勾選列的值 0～127");
            Eq(d.NameOf(128), "Growth,Litter,Immunity", "存不進來的值寫預設");
            var vals = new SettingValues();
            Check(!vals.Set(d, 128) && vals.Get(d) == 7, "Set 不收 128");
            Check(vals.Set(d, 7 ^ 1) && vals.Get(d) == 6, "點一下切換一位（7 ^ 1＝6）");
            Eq(SettingDef.NoFlags, "None", "一項都沒勾存 None");
            Eq(d.ChoiceLabels.Length, d.Choices.Length, "每一項都有按鈕上的字");
        }

        /// <summary>資訊框的新字：縮寫、耐久低、鼠肉；9 種語言都取得到、按鈕的字就是縮寫。</summary>
        static void RatStrings()
        {
            Eq(string.Join(",", EnL.Genes), "G,L,I,MH,Lg,Hu,F", "en 縮寫");
            Eq(string.Join(",", HansL.Genes), "长,仔,免,健,寿,饿,繁", "簡中縮寫");
            Eq(string.Join(",", HantL.Genes), "長,仔,免,健,壽,餓,繁", "繁中縮寫");
            Check(En.Genes.SequenceEqual(EnL.Genes) && Hant.Genes.SequenceEqual(HantL.Genes), "縮寫長短一樣");
            Eq((EnL.LowDurability, HansL.LowDurability, HantL.LowDurability), ("Low durability", "耐久低", "耐久低"), "耐久低");
            Eq((EnL.RatMeat, HansL.RatMeat, HantL.RatMeat), ("Rat meat", "鼠肉", "鼠肉"), "鼠肉");
            foreach (var lang in new[] { "en", "zh", "zh-Hant", "ru", "de", "ja", "fr", "es", "pl" })
            {
                var s = LangStrings.For(lang);
                Eq(s.Genes.Length, 7, $"{lang} 縮寫 7 個");
                Check(s.Genes.All(x => !string.IsNullOrWhiteSpace(x) && !x.StartsWith("info_")) && s.Genes.Distinct().Count() == 7, $"{lang} 縮寫都有字、不重複");
                Check(!s.Genes.Contains(s.Hp) && !s.Genes.Contains(s.Short.Heat), $"{lang} 縮寫不和 HP、熱度的短前綴撞");
                // Rules.WrapRich 只在空白斷行：縮寫有空白的話換行會把 <color> 標籤拆開（第 ⑤ 段翻譯時才擋得到）
                Check(s.Genes.All(x => !x.Any(char.IsWhiteSpace)), $"{lang} 縮寫都不含空白");
                Loc.Use(lang);
                for (int i = 0; i < 7; i++) Eq(SettingDefs.RatGenesShown.ChoiceLabels[i](), s.Genes[i], $"{lang} 第 {i} 個按鈕的字就是資訊框的縮寫");
            }
            Loc.Use(Lang.En);
            LangStrings.For(Lang.En);
            // csv 本身：9 種語言的 info_gene_* 都是 7 個、值不含任何空白字元（含全形空白、不換行空白）
            foreach (var lang in new[] { "en", "zh", "zh-Hant", "ru", "de", "ja", "fr", "es", "pl" })
            {
                var csv = ReadCsv(Path.Combine(Loc.LocalizationDir, lang + ".csv"));
                var genes = csv.Where(kv => kv.Key.StartsWith("info_gene_", StringComparison.Ordinal)).ToList();
                Eq(genes.Count, 7, $"{lang}.csv 的 info_gene_* 有 7 個");
                foreach (var kv in genes)
                    Check(kv.Value.Length > 0 && !kv.Value.Any(char.IsWhiteSpace), $"{lang}.csv {kv.Key}「{kv.Value}」不含空白（有格式標籤的換行只在空白斷）");
            }
        }

        /// <summary>說明與新的字的定稿：en、zh、zh-Hant；9 種語言的例子和資訊框一樣、沒有殘留的佔位符、不寫預設。</summary>
        static void RatTips()
        {
            var finals = new (string key, string en, string zh, string hant)[]
            {
                ("ui_tab_rats", "Rats", "老鼠", "老鼠"),
                ("cfg_rat_disease", "Show diseased rats", "显示患病的老鼠", "顯示生病的老鼠"),
                ("cfg_rat_disease_tip", "Show {0} on diseased rats. Not shown while Livestock Immunity Serum is still in the rat.\nOff = don't show\nText only = just the text\nText and warning = also show the warning sign",
                    "患病的老鼠显示“{0}”。体内还有牲畜免疫血清时不显示。\n不显示＝不显示\n只写字＝只显示文字\n写字并显示警告＝也显示警告图标",
                    "生病的老鼠顯示「{0}」。體內還有牲畜免疫血清時不顯示。\n不顯示＝不顯示\n只寫字＝只顯示文字\n寫字並顯示警告＝也顯示警告圖示"),
                ("cfg_rat_prion", "Show prion disease", "显示朊病毒病", "顯示朊病毒病"),
                ("cfg_rat_prion_tip", "Show {0} on rats that have it, and mark rat meat in Livestock Feed Dispensers that feed rats, for example {1} (needs Show feed).\nOff = don't show\nText only = just the text\nText and warning = also show the warning sign (on the cage too when its dispenser has rat meat)",
                    "得了朊病毒病的老鼠显示“{0}”，喂老鼠的牲畜饲料分配器里有鼠肉时也标出来，例如{1}（要打开“显示饲料”）。\n不显示＝不显示\n只写字＝只显示文字\n写字并显示警告＝也显示警告图标（分配器里有鼠肉时笼子上也显示）",
                    "得了朊病毒病的老鼠顯示「{0}」，餵老鼠的牲畜飼料分配器裡有鼠肉時也標出來，例如{1}（要打開「顯示飼料」）。\n不顯示＝不顯示\n只寫字＝只顯示文字\n寫字並顯示警告＝也顯示警告圖示（分配器裡有鼠肉時籠子上也顯示）"),
                ("cfg_rat_genes", "Show rat genes and neutering", "显示老鼠的基因和绝育", "顯示老鼠的基因和絕育"),
                ("cfg_rat_genes_tip", "Show the genes you pick below, for example {0}. Green when better than usual, red when worse.\nOff = don't show\nNeutered only = just show {1} on neutered rats\nGenes or Neutered = show genes, or {1} on neutered rats",
                    "显示下面勾选的基因。比一般好时绿色，差时红色，例如{0}。\n不显示＝不显示\n只显示绝育＝绝育的老鼠写“{1}”\n显示基因或绝育＝其他老鼠也写基因",
                    "顯示下面勾選的基因。比一般好時綠色，差時紅色，例如{0}。\n不顯示＝不顯示\n只顯示絕育＝絕育的老鼠寫「{1}」\n顯示基因或絕育＝其他老鼠也寫基因"),
                ("cfg_rat_gene_value", "Gene value", "基因显示哪个值", "基因顯示哪個值"),
                ("cfg_rat_gene_value_tip", "The value shown for each gene.\nAverage = the number in the tooltip\nBest = the better of the Gene Scanner's two numbers\nWorst = the worse of the Gene Scanner's two numbers",
                    "基因那行显示的数值。\n平均＝提示框的数字\n最佳＝基因扫描仪两个数字中较好的\n最差＝基因扫描仪两个数字中较差的",
                    "基因那行顯示的數值。\n平均＝提示框的數字\n最佳＝基因掃描器兩個數字中較好的\n最差＝基因掃描器兩個數字中較差的"),
                ("cfg_rat_genes_shown", "Genes to show", "显示哪些基因", "顯示哪些基因"),
                // 1.13.0 起是子清單，說明換成決定 750 的定稿
                ("cfg_rat_genes_shown_tip", "Which genes to show on rats. Click to open the list. The letters in brackets are what the info box shows. Picking many won't fit on small rats.",
                    "要在老鼠身上显示哪些基因。点开后在旁边的清单勾选，括号里是信息框上的字。勾太多时小只的老鼠放不下。",
                    "要在老鼠身上顯示哪些基因。點開後在旁邊的清單勾選，括號裡是資訊框上的字。勾太多時小隻的老鼠放不下。"),
                ("opt_text_only", "Text only", "只写字", "只寫字"),
                ("opt_text_and_warning", "Text and warning", "写字并显示警告", "寫字並顯示警告"),
                ("opt_neutered_only", "Neutered only", "只显示绝育", "只顯示絕育"),
                ("opt_genes_or_neutered", "Genes or Neutered", "显示基因或绝育", "顯示基因或絕育"),
                ("opt_average", "Average", "平均", "平均"),
                ("opt_best", "Best", "最佳", "最佳"),
                ("opt_worst", "Worst", "最差", "最差"),
                ("info_reason_low_durability", "Low durability", "耐久低", "耐久低"),
                ("info_prefix_rat_meat", "Rat meat", "鼠肉", "鼠肉"),
                ("info_gene_growth", "G", "长", "長"), ("info_gene_litter", "L", "仔", "仔"), ("info_gene_immunity", "I", "免", "免"), ("info_gene_max_health", "MH", "健", "健"),
                ("info_gene_longevity", "Lg", "寿", "壽"), ("info_gene_hunger", "Hu", "饿", "餓"), ("info_gene_fertility", "F", "繁", "繁"),
            };
            string locDir = Loc.LocalizationDir;
            var langs = new[] { "en", "zh", "zh-Hant", "ru", "de", "ja", "fr", "es", "pl" };
            var csvs = langs.ToDictionary(l => l, l => ReadCsv(Path.Combine(locDir, l + ".csv")));
            foreach (var (key, e, z, h) in finals)
            {
                Eq(csvs["en"].TryGetValue(key, out var ve) ? ve : null, e, $"en {key} 的定稿");
                Eq(csvs["zh"].TryGetValue(key, out var vz) ? vz : null, z, $"zh {key} 的定稿");
                Eq(csvs["zh-Hant"].TryGetValue(key, out var vh) ? vh : null, h, $"zh-Hant {key} 的定稿");
                CheckTranslated(csvs, key, e);
            }
            // 說明的選項行和這個語言自己下拉的字一樣（逐行比，9 種語言）
            foreach (var (lang, csv) in csvs.Select(kv => (kv.Key, kv.Value)))
            {
                foreach (var (key, opts) in new[] { ("cfg_rat_disease_tip", new[] { "opt_dont_show", "opt_text_only", "opt_text_and_warning" }), ("cfg_rat_prion_tip", new[] { "opt_dont_show", "opt_text_only", "opt_text_and_warning" }),
                    ("cfg_rat_genes_tip", new[] { "opt_dont_show", "opt_neutered_only", "opt_genes_or_neutered" }), ("cfg_rat_gene_value_tip", new[] { "opt_average", "opt_best", "opt_worst" }) })
                {
                    var rows = csv[key].Split(new[] { "\\n", "\n" }, StringSplitOptions.None);
                    Eq(rows.Length, opts.Length + 1, $"{lang} {key}：一句說明＋{opts.Length} 個選項各一行");
                    for (int i = 0; i < opts.Length; i++)
                    {
                        string sep = OptionSep(lang);
                        Check(rows.Length > i + 1 && rows[i + 1].StartsWith(csv[opts[i]] + sep), $"{lang} {key} 第 {i + 2} 行用下拉的「{csv[opts[i]]}」");
                    }
                }
            }
            // 填好的說明（假的遊戲字；mod 自己的狀態字照抄遊戲的 regex 解開）
            var oldStatus = Tips.GameStatus;
            var oldGender = Tips.GenderWord;
            try
            {
                Tips.GameStatus = (key, sex) => $"[{key}|{sex}]";
                Tips.GenderWord = GameResolve;
                foreach (var lang in langs)
                {
                    var s = LangStrings.For(lang);
                    Loc.Use(lang);
                    string disease = Tips.RatDisease(s), prion = Tips.RatPrion(s), genes = Tips.RatGenes(s);
                    Check(disease.Contains("[husbandry_status_diseased|None]") && !disease.Contains('{'), $"{lang} 生病的說明：遊戲的生病（中性）、沒有殘留的佔位符");
                    // 朊病毒病、絕育的例子是資訊框畫的 mod 自己的字（中性的寫法），不是遊戲的字
                    string prionWord = GameResolve(s.Prion, AnimalSex.None), neuteredWord = GameResolve(s.Neutered, AnimalSex.None);
                    Check(prion.Contains(prionWord) && !prion.Contains("[husbandry_status_prion") && !prion.Contains("[g:") && prion.Contains(s.RatMeat + " 1340") && !prion.Contains('{'),
                        $"{lang} 朊病毒病的說明：資訊框的「{prionWord}」（mod 自己的字）、「{s.RatMeat} 1340」");
                    // 基因的例子和資訊框畫的字一樣（去掉格式標籤；顏色不用）
                    var line = RatRules.GeneLine(s, Genes(1.12f, 3.2f, 33f), RatRules.DefaultGenesShown, RatGeneValueMode.Average).Value;
                    string drawn = Regex.Replace(line.Text, "<[^>]+>", "");
                    Check(genes.Contains(drawn) && !genes.Contains('{') && !genes.Contains("<color"), $"{lang} 基因的說明：例子是資訊框的「{drawn}」");
                    Check(genes.Contains(neuteredWord) && !genes.Contains("[husbandry_status_neutered") && !genes.Contains("[g:"), $"{lang} 基因的說明：{{1}} 是資訊框的「{neuteredWord}」（mod 自己的字、中性）");
                    Eq(Tips.RatGenesExample(s), drawn, $"{lang} 基因的例子 RatGenesExample 和資訊框一樣");
                    Eq(SettingDefs.ShowRatDisease.Tip(s), disease, $"{lang} 設定的說明就是 Tips.RatDisease");
                    Eq(SettingDefs.ShowRatPrion.Tip(s), prion, $"{lang} 設定的說明就是 Tips.RatPrion");
                    Eq(SettingDefs.ShowRatGenes.Tip(s), genes, $"{lang} 設定的說明就是 Tips.RatGenes");
                    foreach (var d in new[] { SettingDefs.ShowRatDisease, SettingDefs.ShowRatPrion, SettingDefs.ShowRatGenes, SettingDefs.RatGeneValue, SettingDefs.RatGenesShown })
                    {
                        string tip = d.Tip(s), label = d.Label();
                        Check(!string.IsNullOrWhiteSpace(label) && !label.StartsWith("cfg_") && !string.IsNullOrWhiteSpace(tip) && !tip.Contains('{') && !tip.StartsWith("cfg_"), $"{lang} {d.Key} 有名稱與說明");
                        foreach (var word in new[] { "default", "Default", "默认", "預設", "预设" })
                            Check(!tip.Contains(word) && !label.Contains(word), $"{lang} {d.Key} 不寫「{word}」");
                    }
                }
                // 定稿逐字（en、zh、zh-Hant；遊戲的字給各語言的真字）
                Tips.GameStatus = (key, sex) => Loc.Code == Lang.ZhHans
                    ? (key == Tips.DiseasedKey ? "患病" : key == Tips.NeuteredKey ? "绝育" : "朊病毒病")
                    : (key == Tips.DiseasedKey ? "Diseased" : key == Tips.NeuteredKey ? "Neutered" : "Prion Disease");
                Loc.Use(Lang.En);
                Eq(Tips.RatDisease(EnL), "Show Diseased on diseased rats. Not shown while Livestock Immunity Serum is still in the rat.\nOff = don't show\nText only = just the text\nText and warning = also show the warning sign", "en 生病的說明");
                Eq(Tips.RatPrion(EnL).Split('\n')[0], "Show Prion Disease on rats that have it, and mark rat meat in Livestock Feed Dispensers that feed rats, for example Rat meat 1340 (needs Show feed).", "en 朊病毒病的說明（補括號）");
                Eq(Tips.RatGenes(EnL), "Show the genes you pick below, for example G1.12 L3.2 I33. Green when better than usual, red when worse.\nOff = don't show\n"
                    + "Neutered only = just show Neutered on neutered rats\nGenes or Neutered = show genes, or Neutered on neutered rats", "en 基因和絕育的說明");
                Eq(Loc.Get("cfg_rat_gene_value_tip"), "The value shown for each gene.\nAverage = the number in the tooltip\nBest = the better of the Gene Scanner's two numbers\n"
                    + "Worst = the worse of the Gene Scanner's two numbers", "en 基因顯示哪個值的說明");
                Loc.Use(Lang.ZhHans);
                Eq(Tips.RatDisease(HansL).Split('\n')[0], "患病的老鼠显示“患病”。体内还有牲畜免疫血清时不显示。", "zh 生病的說明");
                Eq(Tips.RatPrion(HansL).Split('\n')[0], "得了朊病毒病的老鼠显示“朊病毒病”，喂老鼠的牲畜饲料分配器里有鼠肉时也标出来，例如鼠肉 1340（要打开“显示饲料”）。", "zh 朊病毒病的說明（補括號）");
                Eq(Tips.RatGenes(HansL), "显示下面勾选的基因。比一般好时绿色，差时红色，例如长1.12 仔3.2 免33。\n不显示＝不显示\n只显示绝育＝绝育的老鼠写“绝育”\n"
                    + "显示基因或绝育＝其他老鼠也写基因", "zh 基因和絕育的說明");
                Loc.Use(Lang.ZhHant);
                Eq(Tips.RatDisease(HantL).Split('\n')[0], "生病的老鼠顯示「患病」。體內還有牲畜免疫血清時不顯示。", "zh-Hant 生病的說明（遊戲的字是簡中，繁中 mod 畫的時候轉成「生病」）");
                Eq(Tips.RatGenes(HantL), "顯示下面勾選的基因。比一般好時綠色，差時紅色，例如長1.12 仔3.2 免33。\n不顯示＝不顯示\n只顯示絕育＝絕育的老鼠寫「絕育」\n"
                    + "顯示基因或絕育＝其他老鼠也寫基因", "zh-Hant 基因和絕育的說明（是 mod 自己的字：zh-Hant.csv 的「絕育」）");
                Eq(Tips.RatPrion(HantL).Split('\n')[0], "得了朊病毒病的老鼠顯示「朊病毒病」，餵老鼠的牲畜飼料分配器裡有鼠肉時也標出來，例如鼠肉 1340（要打開「顯示飼料」）。", "zh-Hant 朊病毒病的說明");
                // 決定 377 的短字：俄文、西文的例子是資訊框畫的短字（中性：俄文的絕育沒有第三段，取第一個）
                Loc.Use("ru");
                var ru = LangStrings.For("ru");
                Check(Tips.RatPrion(ru).Contains("«Прионная болезнь»") && !Tips.RatPrion(ru).Contains("Прионное заболевание"), "ru 朊病毒病的說明：短字 Прионная болезнь");
                Check(Tips.RatGenes(ru).Contains("«Стерилизован»") && !Tips.RatGenes(ru).Contains("Стерилизованное животное") && !Tips.RatGenes(ru).Contains("Стерилизована"), "ru 基因和絕育的說明：短字的中性 Стерилизован");
                Loc.Use("es");
                var es = LangStrings.For("es");
                Check(Tips.RatPrion(es).Contains("Enfermedad priónica") && !Tips.RatPrion(es).Contains("Enfermedad de priones"), "es 朊病毒病的說明：短字 Enfermedad priónica");
                Check(Tips.RatGenes(es).Contains("Castrado") && !Tips.RatGenes(es).Contains("Castrada") && !Tips.RatGenes(es).Contains("[g:"), "es 基因和絕育的說明：中性取第一個 Castrado");
                // 解不開性別標記（沒給 GenderWord、出錯、回空的）：用英文；沒有標記的照原字、不用 GenderWord
                Tips.GenderWord = null;
                Check(Tips.RatGenes(es).Contains("Neutered") && !Tips.RatGenes(es).Contains("[g:") && Tips.RatPrion(es).Contains("Enfermedad priónica"), "沒給 GenderWord：有標記的用英文、沒有標記的照原字");
                Tips.GenderWord = (text, sex) => throw new InvalidOperationException("測試");
                Check(Tips.RatGenes(es).Contains("Neutered") && Tips.RatPrion(es).Contains("Enfermedad priónica"), "GenderWord 出錯：照樣有說明（有標記的用英文）");
                Tips.GenderWord = (text, sex) => "";
                Check(Tips.RatGenes(es).Contains("Neutered"), "GenderWord 回空的：用英文");
                Tips.GenderWord = GameResolve;
                // 拿不到遊戲的字：用英文
                Loc.Use(Lang.En);
                Tips.GameStatus = null;
                Check(Tips.RatDisease(EnL).StartsWith("Show Diseased on diseased rats.") && Tips.RatPrion(EnL).StartsWith("Show Prion Disease on rats")
                    && Tips.RatGenes(EnL).Contains("just show Neutered on neutered rats"), "沒給遊戲的字：用英文");
                Tips.GameStatus = (key, sex) => throw new InvalidOperationException("測試");
                Check(Tips.RatDisease(EnL).StartsWith("Show Diseased on"), "取遊戲的字出錯：照樣有說明（英文）");
            }
            finally
            {
                Tips.GameStatus = oldStatus;
                Tips.GenderWord = oldGender;
                Loc.Use(Lang.En);
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>有格式標籤的行的換行：只在項目之間的空白斷，每一行的格式標籤成對；中文的縮寫不會和標籤分開。</summary>
        static void RatWrap()
        {
            float Measure(string x) => Regex.Replace(x, "<[^>]+>", "").Length;
            var g = Genes(1.12f, 3.2f, 33f, 94f, 1f, 61.7f, 50f);
            var line = RatRules.GeneLine(HantL, g, 127, RatGeneValueMode.Average).Value;
            // 「長1.12 仔3.2 免33 健94 壽1 餓62 繁50」：一行 10 個字放得下兩項
            var rows = Rules.WithWrappedLines(new List<Line> { line }, 10f, (x, rich) => Measure(x));
            Eq(string.Join(" / ", rows.Select(r => Regex.Replace(r.Text, "<[^>]+>", ""))), "長1.12 仔3.2 / 免33 健94 壽1 / 餓62 繁50", "繁中全勾、一行 10：放得下幾項就幾項、從空白斷");
            foreach (var r in rows)
            {
                Eq(Regex.Matches(r.Text, "<color=").Count, Regex.Matches(r.Text, "</color>").Count, $"每一行的格式標籤成對：{r.Text}");
                Check(r.Kind == LineKind.Rich && !r.Wraps && r.Color == LineColor.White, "換好的每一行照舊是 Rich、白、不再換");
                Check(Regex.IsMatch(r.Text, "^<color=#[0-9A-F]{6}>"), $"每一行從標籤開始（縮寫沒有和標籤分開）：{r.Text}");
            }
            Eq(Rules.WithWrappedLines(new List<Line> { line }, 100f, (x, rich) => Measure(x))[0].Text, line.Text, "放得下：照舊一行");
            var tight = Rules.WithWrappedLines(new List<Line> { line }, 2f, (x, rich) => Measure(x));
            Eq(tight.Count, 7, "比一項還窄：一項一行（照舊伸出去，不從中間斷）");
            Eq(Rules.WrapRich("", 5f, Measure).Single(), "", "空字串");
            Eq(Rules.WrapRich("<color=#F0F0F0>G1</color>", float.PositiveInfinity, Measure).Single(), "<color=#F0F0F0>G1</color>", "無限寬：一行");
            // 量字時照打開格式標籤的狀態（rich 是 true）
            bool sawRich = false;
            Rules.WithWrappedLines(new List<Line> { line }, 10f, (x, rich) => { sawRich |= rich; return Measure(x); });
            Check(sawRich, "量字照打開格式標籤的狀態");
            // 沒有格式標籤的換行行（DNA 資料碟、螢光莓）照舊走 WrapName
            var plain = Line.Wrapping("生命力 頑強", LineColor.GameGreen);
            Eq(Rules.WithWrappedLines(new List<Line> { plain }, 1f, (x, rich) => x.Length).Count, 5, "一般的換行行照舊逐字斷（WrapName）");
        }

        /// <summary>碰 Unity 那一半只讀原始碼查（TagFloat／TagInt／TagString 的退路、擁擠每格一輪一次、基因快取、常駐那條路不配置、⚠ 的設定三條路都拿得到）。</summary>
        static void RatSource()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Src(string name) => File.ReadAllText(Path.Combine(root, "mod", "src", name));
            string Code(string raw) => Regex.Replace(Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", ""), @"""(?:[^""\\\n]|\\.)*""", @"""""");
            string rat = Src("RatReader.cs"), ratCode = Code(rat);
            Check(!Regex.IsMatch(ratCode, @"\bGetTagReadonly\b") && !Regex.IsMatch(ratCode, @"\bReadTag(Int|Float|String)\b"), "RatReader 不用 GetTagReadonly、不直接叫 ReadTag*（經 ItemReader 的退路）");
            foreach (var m in new[] { "GeneticHelper.GetCurrentStat", "GeneticHelper.GetExpressedValue", "HusbandryHelper.GetSpecies", "HusbandryHelper.GetMaxHunger", "HusbandryHelper.IsAnimalDead",
                "HusbandryHelper.IsMature", "GetParentItem", "AnimalCage.GetEscapeChance", "IngesterHelper." })
                Check(!ratCode.Contains(m), $"RatReader 不叫 {m}（照抄算式；常駐那條路不配置）");
            foreach (var (tag, how) in new[] { ("WeightTag", "TagFloat"), ("HealthTag", "TagFloat"), ("ProgressTag", "TagFloat"), ("GestationTag", "TagFloat"), ("AgeTag", "TagInt"),
                ("SexTag", "TagString"), ("CageHealthTag", "TagInt"), ("CageMaxHealthTag", "TagInt") })
                Check(Regex.IsMatch(ratCode, $@"ItemReader\.{how}\((item|cage), {tag}\)"), $"RatReader：{tag} 用 {how} 讀");
            Check(ratCode.Contains("f.Age = item.IsTag(AgeTag) ? ItemReader.TagInt(item, AgeTag) : 0;"), "年齡先看 IsTag（新生鼠沒有這個 tag，Rev13 的退路才不會替物品建 tag）");
            Check(ratCode.Contains("f.Sex = ItemReader.TagString(item, SexTag) == MaleValue ? AnimalSex.Male : AnimalSex.Female;"), "性別照 GetSexeDisplay：MALE 是雄、其他是雌");
            Check(rat.Contains("SerumTag = \"CURRENT_PART_LIVESTOCK_IMMUNITY_INGESTER_ACTIVE\"") && rat.Contains("MaleValue = \"MALE\"") && rat.Contains("SexTag = \"ANIMAL_SEXE_TAG\"")
                && rat.Contains("CageHealthTag = \"CAGE_HEALTH_TAG\", CageMaxHealthTag = \"CAGE_MAX_HEALTH_TAG\"") && rat.Contains("TrapTag = \"MOUSE_TRAP_TAG\""), "tag 名稱照遊戲的常數");
            Check(ratCode.Contains("Mathf.RoundToInt(ItemReader.TagFloat(item, WeightTag))") && ratCode.Contains("f.PregnancyDays = Mathf.RoundToInt(ItemReader.TagFloat(item, ProgressTag));")
                && ratCode.Contains("f.GestationDays = Mathf.RoundToInt(ItemReader.TagFloat(item, GestationTag));"), "體重、懷孕的進度與懷孕期照提示框的 Mathf.RoundToInt");
            // GetCurrentStat 的算式：((A+B)/2 + BONUS) × (1 + BONUS_PERCENT)，tag 名稱事先串好
            string cur = Body(ratCode, "static float CurrentStat(");
            Check(cur.Contains("float expressed = RatRules.Average(g, gene);") && cur.Contains("return (expressed + ItemReader.TagFloat(item, Bonus[i])) * (1f + ItemReader.TagFloat(item, BonusPercent[i]));")
                && !cur.Contains("+ \""), "目前值照 GetCurrentStat 的算式（平均和基因那行同一個 RatRules.Average）、不每次串 tag 名稱");
            Check(Code(Src("RatRules.cs")).Contains("return (g.A[i] + g.B[i]) / 2f;"), "RatRules.Average：照 GetExpressedValue 的 (A+B)/2f");
            // 基因快取（ConditionalWeakTable）：先查表，沒有才讀 14 個 float（兩份等位值；表現值 <ID> 不讀）
            string genesOf = Body(ratCode, "internal static RatGenes GenesOf(");
            int lookAt = genesOf.IndexOf("_genes.TryGetValue(item, out var g)", StringComparison.Ordinal), readAt = genesOf.IndexOf("ItemReader.TagFloat", StringComparison.Ordinal);
            Check(lookAt > 0 && readAt > lookAt && genesOf.Contains("_genes.Add(item, g);"), "基因：先查快取、沒有才讀、讀完記下");
            Check(Regex.Matches(genesOf, @"ItemReader\.TagFloat\(").Count == 2 && genesOf.Contains("ItemReader.TagFloat(item, AlleleA[i])") && genesOf.Contains("ItemReader.TagFloat(item, AlleleB[i])")
                && !genesOf.Contains("GeneTags"), "基因：只讀兩份等位值，不讀表現值 <ID>");
            Check(rat.Contains("static readonly ConditionalWeakTable<GameItem, RatGenes> _genes"), "基因快取用 ConditionalWeakTable（物品被回收時跟著回收）");
            // Read：常駐那條路不配置（RatFacts 是值型別；基因有快取；擁擠照格子快取），照 lines（資訊框的開關，null＝不畫字）、icons 只讀用得到的
            string read = Body(ratCode, "internal static RatFacts Read(");
            Check(Regex.Matches(read, @"\bnew\b").Count == 1 && read.Contains("new RatFacts") && !read.Contains("=>"), "RatReader.Read：沒有配置（只有值型別的 RatFacts）、沒有 lambda");
            Check(ratCode.Contains("internal static RatFacts Read(GameItem item, ReadContext ctx, Display lines, bool icons, out RatGenes genes)"), "Read 的參數：資訊框的開關（null＝只要圖示）與要不要圖示");
            int deadAt = read.IndexOf("if (f.Dead) return lines == null ? f : Carcass(item, lines, f);", StringComparison.Ordinal);
            Check(deadAt > 0 && deadAt < read.IndexOf("bool text = lines != null;", StringComparison.Ordinal) && deadAt < read.IndexOf("GenesOf", StringComparison.Ordinal),
                "Read：屍體判斷完就回去（只要圖示時不多讀；要字時只讀 Carcass 的體重與朊病毒病，不讀基因與其他 tag）");
            // 三種情況（只要字、只要圖示、兩個都要）的旗標：lines 是 null 時 text、status、geneLine 都是 false
            Check(read.Contains("bool text = lines != null;") && read.Contains("bool status = text && lines.AnimalStatus, neutered = text && lines.RatGenes != RatGenesMode.Off;")
                && read.Contains("bool health = icons || text && lines.AnimalHealth;") && read.Contains("bool alerts = icons || status;")
                && read.Contains("bool geneLine = text && RatRules.WritesGenes(lines, f.Neutered);")
                && read.Contains("if (health || status || geneLine) genes = GenesOf(item);"), "Read：照資訊框的開關與圖示算要讀哪些");
            // 絕育先讀：「只顯示絕育」只讀 ANIMAL_NEUTERED_TAG；基因那行要讀基因只在「顯示基因或絕育」、有勾、沒絕育
            int neuteredAt = read.IndexOf("if (neutered) f.Neutered = item.IsTag(NeuteredTag);", StringComparison.Ordinal);
            Check(neuteredAt > 0 && neuteredAt < read.IndexOf("bool geneLine", StringComparison.Ordinal) && read.IndexOf("bool geneLine", StringComparison.Ordinal) < read.IndexOf("GenesOf(item)", StringComparison.Ordinal),
                "Read：先讀絕育，再決定要不要讀基因");
            // 只要圖示時不讀性別、年齡、體重、絕育、免疫力、懷孕（每一個都在要字的條件裡，而且只出現一次）
            Check(Regex.IsMatch(read, @"if \(text && \(lines\.AnimalSex \|\| status \|\| neutered && f\.Neutered\)\)\s*f\.Sex = ItemReader\.TagString\(item, SexTag\)"),
                "只要圖示：不讀性別（性別、狀態字、懷孕的字才要；絕育的字只有真的絕育的那隻要，「只顯示絕育」時沒絕育的不多讀）");
            Check(read.IndexOf("if (neutered) f.Neutered = item.IsTag(NeuteredTag);", StringComparison.Ordinal) < read.IndexOf("neutered && f.Neutered", StringComparison.Ordinal),
                "讀性別之前已經讀了絕育");
            // 決定 592、593：年齡跟「顯示動物的年齡」、體重跟「顯示老鼠的體重」，各自一個條件
            Check(Regex.IsMatch(read, @"if \(text && lines\.AnimalAge\) f\.Age = item\.IsTag\(AgeTag\) \? ItemReader\.TagInt\(item, AgeTag\) : 0;")
                && Regex.IsMatch(read, @"if \(text && lines\.RatWeight\) f\.WeightGrams = Mathf\.RoundToInt\(ItemReader\.TagFloat\(item, WeightTag\)\);"),
                "只要圖示：不讀年齡、體重（年齡跟年齡的開關、體重跟老鼠的體重的開關）");
            Check(read.Contains("if (neutered) f.Neutered = item.IsTag(NeuteredTag);"), "只要圖示：不讀絕育");
            int statusAt = read.IndexOf("if (!status) return f;", StringComparison.Ordinal);
            Check(statusAt > 0 && read.IndexOf("CurrentStat(item, genes, RatGene.Immunity)", StringComparison.Ordinal) > statusAt && read.IndexOf("item.IsTag(PregnantTag)", StringComparison.Ordinal) > statusAt,
                "只要圖示：不讀免疫力、懷孕（狀態字才要）");
            foreach (var (tag, count) in new[] { ("SexTag", 1), ("AgeTag", 2), ("WeightTag", 1), ("NeuteredTag", 1), ("RatGene.Immunity", 1), ("PregnantTag", 1) })
                Eq(Regex.Matches(read, $@"\b{Regex.Escape(tag)}\b").Count, count, $"Read：{tag} 只在要字的那一處讀");
            // ⚠ 用得到的：健康與上限、挨餓、生病、血清、朊病毒病、擁擠（health、alerts），分配器只在 icons
            Check(Regex.IsMatch(read, @"if \(health\)\s*\{\s*f\.Health = ItemReader\.TagFloat\(item, HealthTag\);\s*f\.MaxHealth = CurrentStat\(item, genes, RatGene\.MaxHealth\);\s*\}"), "Read：健康與上限在 health（圖示或「顯示動物的健康值」）");
            Check(Regex.IsMatch(read, @"if \(alerts\)\s*\{\s*f\.Starving = item\.IsTag\(StarvingTag\);\s*f\.Diseased = item\.IsTag\(DiseasedTag\);\s*f\.Serum = item\.IsTag\(SerumTag\);\s*f\.Prion = item\.IsTag\(PrionTag\);\s*f\.Overcrowding = ctx\.CrowdOf\(item\.parentInventory\);\s*\}"),
                "Read：挨餓、生病、血清、朊病毒病、擁擠在 alerts（圖示或狀態字）");
            // 飼料分配器：只在 icons 時照格子快取找（ctx.ParentOf，不叫 GetParentItem）
            Check(Regex.IsMatch(read, @"if \(icons\)\s*\{\s*var parent = ctx\.ParentOf\(item\.parentInventory\);\s*f\.InDispenser = parent != null && parent\.IsTag\(DispenserTag\);\s*\}"),
                "Read：分配器只在要圖示時找、照格子快取");
            Eq(Regex.Matches(read, @"ctx\.ParentOf").Count, 1, "Read：分配器只找一次");
            Check(rat.Contains("DispenserTag = \"FEED_DISPENSER_TAG\""), "分配器的 tag 照遊戲的常數");
            // 擁擠等級每格一輪一次
            string reader = Code(Src("ItemReader.cs"));
            string crowd = Body(reader, "internal int CrowdOf(GameInventory inv)");
            int cCache = crowd.IndexOf("ReferenceEquals(_crowdInv[i], inv)", StringComparison.Ordinal), cCall = crowd.IndexOf("HusbandryHelper.GetAnimalOvercrowdingLevel(inv)", StringComparison.Ordinal);
            Check(crowd.Contains("if (!(inv is GameGridInventory)) return 0;") && cCache > 0 && cCall > cCache && crowd.Contains("_crowdLevel[_crowdCount++] = level;"),
                "ReadContext.CrowdOf：格槽是 0、先查這一輪的快取、沒有才叫遊戲的、記下");
            Eq(Regex.Matches(reader + ratCode, @"GetAnimalOvercrowdingLevel").Count, 1, "擁擠等級只在 CrowdOf 叫");
            // 不看基因掃描器開沒開：原始碼裡沒有 isGeneScannerScanning、沒有遊戲讀開沒開的 PlantGeneticsHelper.IsScannerOn，
            // 除了 ScannerRules.cs（「要求有基因掃描器」看的是擁有，ScannerSet.GeneScanner 只在那裡）以外沒有 GeneScanner 這個名字（ReadContext.GeneScanner 拿掉了）
            foreach (var file in Directory.GetFiles(Path.Combine(root, "mod", "src"), "*.cs"))
            {
                string raw = File.ReadAllText(file), code = Code(raw);
                bool scannerRules = Path.GetFileName(file) == "ScannerRules.cs";
                Check(!raw.Contains("isGeneScannerScanning") && !Regex.IsMatch(code, @"\bIsScannerOn\b") && (scannerRules || !Regex.IsMatch(code, @"\bGeneScanner\b")),
                    $"{Path.GetFileName(file)} 不看基因掃描器開沒開");
            }
            // ReadRat：四個開關、基因、圖示都用不到時什麼都不讀；狀態關著不取字；平均時不問掃描器
            string readRat = Body(reader, "static List<Line> ReadRat(");
            Check(readRat.Contains("bool lines = d.AnimalSex || d.AnimalAge || d.RatWeight || d.AnimalStatus || d.AnimalHealth || d.RatGenes != RatGenesMode.Off;")
                && readRat.Contains("if (!lines && !ctx.Icons) return null;") && readRat.Contains("var f = RatReader.Read(item, ctx, lines ? d : null, ctx.Icons, out var g);")
                && readRat.Contains("if (ctx.Icons) status = MachineLogic.OtherStatus(OtherKind.Rat, RatReader.Facts(f, ctx));")
                && readRat.Contains("string text = d.AnimalStatus ? RatReader.StatusText(st, f.Overcrowding, f.Sex, ctx.S) : null;")
                && readRat.Contains("string pregnant = d.AnimalStatus && f.Pregnant ? RatReader.PregnantText(f.Sex) : null;")
                && readRat.Contains("string neutered = d.RatGenes != RatGenesMode.Off && f.Neutered ? RatReader.NeuteredText(f.Sex, ctx.S) : null;")
                && readRat.Contains("return RatRules.Lines(ctx.S, f, st, text, pregnant, d, g, neutered, owned);"), "ReadRat：用不到時不讀、狀態關著不取字（懷孕也是）、絕育照下拉取字");
            // ⚠ 的設定（生病、朊病毒病）三個建 ReadContext 的地方都照 Settings 給；Facts 照 ctx（不照全關的 Display）
            Check(Code(Src("RatReader.cs")).Contains("RatRules.Icons(f, ctx.RatDisease, ctx.RatPrion)"), "RatReader.Facts：⚠ 照 ReadContext 的設定");
            string runner = Code(Src("Runner.cs")), scan = Code(Src("StoreScan.cs"));
            Eq(Regex.Matches(runner, @"RatDisease = Settings\.RatDisease").Count, 2, "Runner 兩個 ReadContext（完整資訊、常駐）都給生病的設定");
            Eq(Regex.Matches(runner, @"RatPrion = Settings\.RatPrion").Count, 2, "Runner 兩個 ReadContext 都給朊病毒病的設定");
            Check(scan.Contains("RatDisease = Settings.RatDisease, RatPrion = Settings.RatPrion"), "全店快照的 ReadContext 也給");
            Eq(Regex.Matches(runner + scan, @"new ReadContext").Count, 3, "建 ReadContext 的地方只有這三個");
            // 種類、Facts、ReadBody、ReadStatus
            string kindOf = Body(reader, "internal static OtherKind OtherKindOf(GameItem item)");
            Check(kindOf.Contains("case OtherKind.Rat: return RatReader.IsRat(item) ? kind : OtherKind.None;") && kindOf.Contains("case OtherKind.Cage: return RatReader.IsCage(item) ? kind : OtherKind.None;")
                && kindOf.Contains("case OtherKind.MouseTrap: return RatReader.IsMouseTrap(item) ? kind : OtherKind.None;"), "OtherKindOf：老鼠、籠子、捕鼠夾另外看遊戲的 tag");
            Check(Code(rat).Contains("item.identifier == MachineLogic.RatId && item.IsTag(AnimalTag)") && Code(rat).Contains("item.identifier == MachineLogic.CageId && item.IsTag(CageTag)"),
                "IsRat、IsCage：identifier＋tag");
            string facts = Body(reader, "internal static OtherFacts Facts(");
            Check(facts.Contains("case OtherKind.Rat: return RatReader.Facts(RatReader.Read(item, ctx, null, true, out _), ctx);"), "Facts（常駐那條路、全店快照）：老鼠只要圖示（lines 是 null：只讀 ⚠ 用得到的）");
            Check(facts.Contains("case OtherKind.Cage: return RatReader.Facts(RatReader.Cage(item));"), "Facts：籠子讀一次耐久");
            string body = Body(reader, "static List<Line> ReadBody(");
            int fishAt = body.IndexOf("FishReader.SpeciesOf(item) is FishSpecies species", StringComparison.Ordinal), ratAt = body.IndexOf("RatReader.IsRat(item)", StringComparison.Ordinal),
                elseAt = body.IndexOf("var other = OtherKindOf(item);", StringComparison.Ordinal);
            Check(fishAt > 0 && ratAt > fishAt && elseAt > ratAt && body.Contains("body = ReadRat(item, ctx, out status);"), "ReadBody：老鼠的分支在魚後面、非機器圖示的 else 前面");
            Check(body.Contains("if (ctx.Icons || ctx.D.Durability) cage = RatReader.Cage(item);") && body.Contains("if (ctx.Icons) status = MachineLogic.OtherStatus(other, RatReader.Facts(cage.Value));")
                && body.Contains("if (ctx.D.Durability) body = OneLine(RatRules.CageReason(ctx.S, cage.Value, ctx.D));"), "ReadBody：籠子的耐久讀一次，圖示、原因行（跟著「顯示耐久度」）共用");
            Eq(Regex.Matches(body, @"RatReader\.Cage\(").Count, 1, "ReadBody：籠子的耐久一輪只讀一次");
            Check(Body(reader, "internal static List<Line> Read(GameItem item, ReadContext ctx, out ItemStatus status)").Contains("ReadExtras(item, ctx, cage)"), "Read：籠子的耐久交給 ReadExtras");
            string readStatus = Body(reader, "internal static ItemStatus ReadStatus(");
            Check(readStatus.Contains("return item.contentWindow != null ? WithBox(item, own, ctx) : own;"), "ReadStatus：有自己視窗的非機器物品（籠子、捕鼠夾）合併箱子上的圖示");
            Check(Body(reader, "static ItemExtras ReadExtras(").Contains("if (d.Durability && RatReader.IsCage(item))")
                && Body(reader, "static ItemExtras ReadExtras(").Contains("RatRules.CageDurability(x, cage ?? RatReader.Cage(item));"), "ReadExtras：籠子的耐久跟著「顯示耐久度」、用 ReadBody 讀好的");
            // 全店快照：老鼠、籠子、捕鼠夾走同一個 Facts＋OtherStatus，箱子照格子快取找
            Check(scan.Contains("var st = fish ? FishReader.BoxStatus(item, ctx) : MachineLogic.OtherStatus(kind, ItemReader.Facts(item, kind, ctx));") && scan.Contains("var box = ctx.ParentOf(item.parentInventory);"),
                "全店快照：老鼠的 ⚠ 全部算（Facts＋OtherStatus）、箱子照格子快取找");
            // 狀態字快取：取到 key 時不存
            string cached = Body(ratCode, "static string Cached(");
            Check(cached.Contains("if (_words[i] != null) return _words[i];") && cached.Contains("if (!string.IsNullOrEmpty(word) && !string.Equals(word, key, System.StringComparison.Ordinal)) _words[i] = word;"),
                "老鼠的狀態字照語言、性別快取；取到 key 或空的時候不存");
            Check(Body(ratCode, "static string Word(").Contains("LocGenderHelper.Resolve(LocHelper.GetLocalizedMechanic(key, crowd), gender)"), "過度擁擠照遊戲帶等級取字");
            // 懷孕照遊戲的字；免疫力低下、朊病毒病、絕育用 mod 自己的字：照性別解開、照 Strings 那份字的參照快取
            Check(ratCode.Contains("internal static string PregnantText(AnimalSex sex) => Cached(PregnantSlot, RatRules.PregnantKey, sex, 0);"), "懷孕：遊戲的字、照語言與性別快取");
            string statusText = Body(ratCode, "internal static string StatusText(");
            Check(statusText.Contains("if (status == RatStatus.Immunocompromised) return ModWord(LowImmunityWord, s?.LowImmunity, sex);"), "StatusText：免疫力低下用 mod 自己的字");
            Check(statusText.Contains("if (status == RatStatus.Prion) return ModWord(PrionWord, s?.Prion, sex);")
                && statusText.IndexOf("RatStatus.Prion", StringComparison.Ordinal) < statusText.IndexOf("RatRules.StatusKey(status)", StringComparison.Ordinal),
                "StatusText：朊病毒病用 mod 自己的字，在取遊戲 key 之前就回");
            Check(ratCode.Contains("internal static string NeuteredText(AnimalSex sex, Strings s) => ModWord(NeuteredWord, s?.Neutered, sex);"), "NeuteredText：絕育用 mod 自己的字");
            Check(!ratCode.Contains("RatRules.NeuteredKey") && !ratCode.Contains("NeuteredSlot") && !Regex.IsMatch(ratCode, @"Cached\([^;]*Neutered"), "RatReader 不再拿遊戲的 husbandry_status_neutered 取絕育的字");
            string slotOf = Body(ratCode, "static int SlotOf(");
            Check(!slotOf.Contains("Immunocompromised") && !slotOf.Contains("Prion"), "遊戲字的快取裡沒有免疫力低下、朊病毒病（不拿遊戲的 husbandry_status_immunocomp、_prion 取字）");
            Check(ratCode.Contains("const int WordSlots = 6, PregnantSlot = 2, CrowdSlot = 3;"), "遊戲字的格子：挨餓、生病、懷孕、擁擠 1～3 共 6 格");
            string modWord = Body(ratCode, "static string ModWord(");
            Check(modWord.Contains("if (string.IsNullOrEmpty(raw)) return null;") && modWord.Contains("if (!ReferenceEquals(raw, c.Raw))") && modWord.Contains("if (c.BySex[slot] != null) return c.BySex[slot];")
                && modWord.Contains("string word = ResolveWord(raw, sex);") && Regex.Matches(modWord, @"\bnew\b").Count == 0,
                "mod 自己的字：照性別解開、照 Strings 的參照快取（Strings 換語言才換）、不配置");
            Check(ratCode.Contains("static readonly ModWordCache LowImmunityWord = new ModWordCache(), PrionWord = new ModWordCache(), NeuteredWord = new ModWordCache();"),
                "免疫力低下、朊病毒病、絕育各一組快取（共用 ModWord，不複製三份）");
            string resolveWord = Body(ratCode, "internal static string ResolveWord(");
            Check(resolveWord.Contains("return LocGenderHelper.Resolve(raw, gender);") && resolveWord.Contains("LocGenderHelper.LocGender.Neutral"), "ResolveWord：遊戲的 LocGenderHelper.Resolve，沒有性別時中性");
            string strings = Src("Strings.cs");
            Check(strings.Contains("LowImmunity = Loc.Get(\"info_status_low_immunity\"),") && strings.Contains("Prion = Loc.Get(\"info_status_prion\"),")
                && strings.Contains("Neutered = Loc.Get(\"info_status_neutered\"),"),
                "Strings：免疫力低下、朊病毒病、絕育從 csv 取（照一般 mod 字串走 Loc，最長字串模式量得到）");
            // 說明的例子跟著資訊框畫的字：不用遊戲的字，性別交給 Init 給的 RatReader.ResolveWord
            string tips = Code(Src("Tips.cs"));
            string Stmt(string code, string sig) { int i = code.IndexOf(sig, StringComparison.Ordinal); return i < 0 ? "" : code.Substring(i, code.IndexOf(';', i) - i + 1); }
            Check(Stmt(tips, "internal static string RatPrion(").Contains("ModStatusText(s.Prion, PrionKey)") && !Stmt(tips, "internal static string RatPrion(").Contains("GameStatusText"),
                "Tips.RatPrion：例子是 mod 自己的朊病毒病");
            Check(Stmt(tips, "internal static string RatGenes(").Contains("ModStatusText(s.Neutered, NeuteredKey)") && !Stmt(tips, "internal static string RatGenes(").Contains("GameStatusText"),
                "Tips.RatGenes：例子是 mod 自己的絕育");
            Check(Src("ItemQuickInfoMod.cs").Contains("Tips.GenderWord = RatReader.ResolveWord;"), "Init：說明的 mod 狀態字由 RatReader.ResolveWord 解性別");
            // 設定視窗：「顯示哪些基因」1.13.0 起是子清單（取代一行七個小按鈕與滑上去顯示全名）；子清單本身在 Part113List
            string ui = Src("SettingsUI.cs");
            Check(!ui.Contains("static void BuildFlags(") && !ui.Contains("static string FlagTip(") && !ui.Contains("FlagPadding"), "一行七個小按鈕整個拿掉");
            string geneName = Body(Code(ui), "static string GeneFullName(int i)");
            Check(geneName.Contains("if (i < 0 || i >= RatRules.GeneNameKeys.Length) return null;")
                && geneName.Contains("return RatRules.GeneFullName(FishReader.GameWord(key, AnimalSex.None), key);") && geneName.Contains("catch (Exception e)"),
                "基因的全名：遊戲字串表的全名、照中性解開、去冒號；出錯時回 null（子清單只寫縮寫，視窗照樣打得開）");
            Check(Body(Code(ui), "static string ListItemLabel(").Contains("if (ReferenceEquals(d, SettingDefs.RatGenesShown)) return SettingDefs.GeneListLabel(GeneFullName(i), label);"),
                "子清單的基因那一行：全名（縮寫）");
            string settings = Src("Settings.cs");
            Check(settings.Contains("RatDisease = (RatAlertMode)Get(SettingDefs.ShowRatDisease),") && settings.Contains("RatGenesShown = Get(SettingDefs.RatGenesShown),")
                && settings.Contains("RatGeneValue = (RatGeneValueMode)Get(SettingDefs.RatGeneValue),"), "Settings.ReadDisplay 讀老鼠頁的五個");
        }

        /// <summary>
        /// 死老鼠：體重（「顯示老鼠的體重」）、帶朊病毒病的在體重上面多一行「朊病毒病」（跟著「顯示動物的狀態」與「顯示朊病毒病」；
        /// 選寫字並顯示警告也只寫字）。挨餓、生病、擁擠、免疫力低下、懷孕、絕育、性別符號、年齡、HP、基因都不寫，⚠ 一律不畫；飼料分配器裡、不是自己的照寫。
        /// 碰 Unity 那一半（原始碼查）：只要圖示時判斷完「死了」就回去，要字時只讀體重、朊病毒病與（有朊病毒病時）性別。預期值自己寫。
        /// </summary>
        static void RatCarcass()
        {
            // 死的時候的樣子：雌、350g、健康 0（死了遊戲把健康歸 0）
            var dead = WithRat(AdultRat(), f => { f.Dead = true; f.Sex = AnimalSex.Female; f.WeightGrams = 350; f.Health = 0f; return f; });
            var genes = Genes(1.12f, 3.2f, 33f);
            const string PrionWord = "Prion Disease";
            // 體重開／關 × 朊病毒病有／沒有 ×「顯示朊病毒病」三種 ×「顯示動物的狀態」開／關
            foreach (bool weight in new[] { true, false })
                foreach (bool prion in new[] { true, false })
                    foreach (var mode in AlertModes)
                        foreach (bool status in new[] { true, false })
                        {
                            var d = new Display { RatWeight = weight, AnimalStatus = status, RatPrion = mode };
                            var f = WithRat(dead, x => { x.Prion = prion; return x; });
                            string what = $"死老鼠：體重{(weight ? "開" : "關")}、朊病毒病{(prion ? "有" : "沒有")}、顯示朊病毒病 {mode}、狀態{(status ? "開" : "關")}";
                            // 照 ItemReader.ReadRat 的取法：狀態開著才判斷，是朊病毒病才有字
                            var st = status ? RatRules.StatusOf(f, d.RatDisease, d.RatPrion) : RatStatus.None;
                            bool writesPrion = prion && status && mode != RatAlertMode.Off;
                            Eq(st, writesPrion ? RatStatus.Prion : RatStatus.None, $"{what}：狀態");
                            var rows = new List<string>();
                            if (writesPrion) rows.Add(PrionWord + "[Normal,Red]");
                            if (weight) rows.Add("350g[Normal,White]");
                            string want = rows.Count == 0 ? "null" : string.Join(" / ", rows);
                            Eq(RatRows(RatRules.Lines(EnL, f, st, st == RatStatus.Prion ? PrionWord : null, "Pregnant", d, genes, "Neutered")), want, $"{what}：資訊框");
                            // ⚠：照哪種設定都不畫
                            Check(RatRules.Icons(f, RatAlertMode.Warning, mode).IsEmpty, $"{what}：沒有 ⚠");
                        }
            // 「顯示動物的狀態」關著時，呼叫端塞了朊病毒病的字也不寫（Lines 自己也看開關）
            var prionDead = WithRat(dead, f => { f.Prion = true; return f; });
            Eq(RatRows(RatRules.Lines(EnL, prionDead, RatStatus.Prion, PrionWord, null, new Display { AnimalStatus = false }, null, null)), "350g[Normal,White]",
                "死老鼠、狀態關著：給了朊病毒病的字也只寫體重");
            Eq(RatRows(RatRules.Lines(EnL, prionDead, RatStatus.Prion, null, null, All, null, null)), "350g[Normal,White]", "死老鼠：朊病毒病的字拿不到（null）時只寫體重");
            Eq(RatRows(RatRules.Lines(HantL, prionDead, RatStatus.Prion, "朊病毒病", null, All, null, null)), "朊病毒病[Normal,Red] / 350g[Normal,White]", "繁中：朊病毒病在體重上面");
            Eq(RatRows(RatRules.Lines(EnL, prionDead, RatStatus.Prion, PrionWord, null, new Display { RatWeight = false }, null, null)), PrionWord + "[Normal,Red]",
                "體重關著、帶朊病毒病：只有朊病毒病那行");
            Eq(RatRules.Lines(EnL, dead, RatStatus.None, null, null, new Display { RatWeight = false }, genes, "Neutered"), null, "體重關著、沒有朊病毒病：null（取過名的照舊只畫名稱）");
            // 其他狀態屍體都不寫：狀態判斷不出來，呼叫端塞了字也不寫；生病又有朊病毒病只寫朊病毒病
            var others = new (string what, Func<RatFacts, RatFacts> change)[]
            {
                ("挨餓", f => { f.Starving = true; return f; }),
                ("生病", f => { f.Diseased = true; return f; }),
                ("擁擠 3 級", f => { f.Overcrowding = 3; return f; }),
                ("擁擠 1 級", f => { f.Overcrowding = 1; return f; }),
                ("免疫力低下", f => { f.Immunity = 1f; return f; }),
                ("懷孕", f => { f.Pregnant = true; f.PregnancyDays = 2; f.GestationDays = 3; return f; }),
                ("絕育", f => { f.Neutered = true; return f; }),
                ("全部都有", f => { f.Starving = true; f.Diseased = true; f.Overcrowding = 3; f.Immunity = 1f; f.Pregnant = true; f.PregnancyDays = 2; f.GestationDays = 3; f.Neutered = true; return f; }),
            };
            foreach (var (what, change) in others)
            {
                var f = change(dead);
                foreach (var mode in AlertModes)
                    Eq(RatRules.StatusOf(f, mode, mode), RatStatus.None, $"死老鼠又{what}（{mode}）：沒有狀態");
                Eq(RatRows(RatRules.Lines(EnL, f, RatStatus.Starving, "Starving", "Pregnant", All, genes, "Neutered")), "350g[Normal,White]", $"死老鼠又{what}：只有體重");
                Check(RatRules.Icons(f, RatAlertMode.Warning, RatAlertMode.Warning).IsEmpty, $"死老鼠又{what}：沒有 ⚠");
                var sickPrion = WithRat(f, x => { x.Prion = true; return x; });
                Eq(RatRules.StatusOf(sickPrion, RatAlertMode.Warning, RatAlertMode.Text), RatStatus.Prion, $"死老鼠又{what}、有朊病毒病：只寫朊病毒病");
                Eq(RatRows(RatRules.Lines(EnL, sickPrion, RatStatus.Prion, PrionWord, "Pregnant", All, genes, "Neutered")), PrionWord + "[Normal,Red] / 350g[Normal,White]",
                    $"死老鼠又{what}、有朊病毒病：朊病毒病＋體重");
            }
            // 不寫 HP：死了健康是 0，不能出現 HP 0%（健康值、性別、年齡都開著也一樣；行首不畫 ♂ ♀）
            foreach (var (health, max) in new[] { (0f, 100f), (0f, 0f), (10f, 100f) })
            {
                string rows = RatRows(RatRules.Lines(EnL, WithRat(dead, f => { f.Health = health; f.MaxHealth = max; return f; }), RatStatus.None, null, null,
                    new Display { AnimalHealth = true, AnimalSex = true, AnimalAge = true }, genes, null));
                Eq(rows, "350g[Normal,White]", $"死老鼠 HP {health}/{max}：不寫 HP、♀、年齡");
                Check(!rows.Contains("HP"), $"死老鼠 HP {health}/{max}：沒有 HP");
            }
            // 飼料分配器裡、不是自己的：照寫，⚠ 不畫
            foreach (var (what, f) in new[]
            {
                ("飼料分配器裡", WithRat(prionDead, x => { x.InDispenser = true; return x; })),
                ("不是自己的", WithRat(prionDead, x => { x.Owned = false; return x; })),
            })
            {
                Eq(RatRows(RatRules.Lines(EnL, f, RatRules.StatusOf(f, RatAlertMode.Text, RatAlertMode.Warning), PrionWord, null, All, null, null)),
                    PrionWord + "[Normal,Red] / 350g[Normal,White]", $"死老鼠、{what}：照寫");
                Check(RatRules.Icons(f, RatAlertMode.Warning, RatAlertMode.Warning).IsEmpty, $"死老鼠、{what}：沒有 ⚠");
            }
            // 經非機器的圖示路線（常駐那條路、全店快照）：屍體沒有 ⚠，箱子不算
            var box = MachineLogic.OtherStatus(OtherKind.Rat, new OtherFacts { Owned = true, RatWarning = RatRules.Icons(prionDead, RatAlertMode.Warning, RatAlertMode.Warning).Icon == StatusIcon.Warning });
            Check(box.IsEmpty, "死老鼠：經 OtherStatus 也是空的（全店快照的箱子不算）");

            // 碰 Unity 那一半（原始碼查）
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Src(string name) => File.ReadAllText(Path.Combine(root, "mod", "src", name));
            string Code(string raw) => Regex.Replace(Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", ""), @"""(?:[^""\\\n]|\\.)*""", @"""""");
            string rat = Code(Src("RatReader.cs"));
            string read = Body(rat, "internal static RatFacts Read(");
            int deadAt = read.IndexOf("if (f.Dead) return lines == null ? f : Carcass(item, lines, f);", StringComparison.Ordinal);
            string head = deadAt > 0 ? read.Substring(0, deadAt) : read;
            Check(deadAt > 0 && !head.Contains("ItemReader.") && Regex.Matches(head, @"\bIsTag\(").Count == 1 && head.Contains("f.Dead = item.IsTag(DeadTag);"),
                "Read：判斷「死了」之前只讀擁有權與 ANIMAL_IS_DEAD_TAG；lines 是 null（只要圖示）時屍體到這裡就回去、不多讀 tag");
            string carcass = Body(rat, "static RatFacts Carcass(");
            Check(Regex.IsMatch(carcass, @"if \(lines\.RatWeight\) f\.WeightGrams = Mathf\.RoundToInt\(ItemReader\.TagFloat\(item, WeightTag\)\);"),
                "屍體的體重：跟著「顯示老鼠的體重」、和活老鼠同一個讀法（Mathf.RoundToInt）");
            Check(Regex.IsMatch(carcass, @"if \(lines\.AnimalStatus && lines\.RatPrion != RatAlertMode\.Off\)\s*\{\s*f\.Prion = item\.IsTag\(PrionTag\);\s*if \(f\.Prion\) f\.Sex = ItemReader\.TagString\(item, SexTag\) == MaleValue \? AnimalSex\.Male : AnimalSex\.Female;\s*\}"),
                "屍體的朊病毒病：狀態開著、「顯示朊病毒病」不是不顯示時才讀；真的有時才讀性別（字照性別取）");
            foreach (var m in new[] { "GenesOf", "CurrentStat", "CrowdOf", "ParentOf", "HealthTag", "AgeTag", "StarvingTag", "DiseasedTag", "SerumTag", "NeuteredTag", "PregnantTag", "DispenserTag" })
                Check(!Regex.IsMatch(carcass, $@"\b{m}\b"), $"屍體不讀 {m}");
            Check(carcass.Length > 0 && Regex.Matches(carcass, @"\bnew\b").Count == 0 && !carcass.Contains("=>"), "RatReader.Carcass：不配置、沒有 lambda");
            Eq(Regex.Matches(rat, @"\bCarcass\(").Count, 2, "RatReader.Carcass 只在 Read 叫（加宣告共 2 處）");
            // RatRules：屍體另外組，不走 HP、基因、懷孕那些段；StatusOf 對屍體只看朊病毒病
            string rules = Code(Src("RatRules.cs"));
            string lines = Body(rules, "internal static List<Line> Lines(");
            int carcassAt = lines.IndexOf("if (f.Dead) return CarcassLines(s, f, status, statusText, d);", StringComparison.Ordinal);
            Check(carcassAt > 0 && carcassAt < lines.IndexOf("HpSegment", StringComparison.Ordinal), "RatRules.Lines：屍體在算 HP 之前就交給 CarcassLines");
            string cl = Body(rules, "static List<Line> CarcassLines(");
            Check(cl.Length > 0 && !cl.Contains("HpSegment") && !cl.Contains("GenesOrNeutered") && !cl.Contains("PregnancyWord") && !cl.Contains("LineKind.Male") && !cl.Contains("LineKind.Female"),
                "CarcassLines：不寫 HP、基因、絕育、懷孕、性別符號");
            Check(Body(rules, "internal static RatStatus StatusOf(").Contains("if (f.Dead) return prion != RatAlertMode.Off && f.Prion ? RatStatus.Prion : RatStatus.None;"),
                "StatusOf：屍體只可能是朊病毒病或沒有");
            Check(Body(rules, "internal static ItemStatus Icons(").Contains("if (f.Dead || !f.Owned || f.InDispenser) return default;"), "Icons：屍體照舊不畫");
        }
    }
}
