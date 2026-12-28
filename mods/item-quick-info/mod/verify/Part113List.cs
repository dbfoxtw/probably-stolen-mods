using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 1.13.0 第二段：設定視窗右邊的子清單，三個勾選清單共用。
    /// - 三個設定（顯示哪些模組效果、顯示哪些基因、顯示1×1物品的資訊）：種類、key、分頁與位置、存的名稱、預設、存讀來回、恢復預設、從 1.12.0 的設定檔讀進來不記問題、
    ///   基因的舊值照讀、變灰（SettingDeps）、不丟快照。
    /// - 模組效果的過濾（ModuleRules.EffectShown）：勾、沒勾、認不得的、全不勾＝數值；enum 和 EffectIds 對得上。
    /// - 1×1 的物品（OneCellRules）：只佔一格、分類的先後、勾了才畫、全勾的捷徑。
    /// - 子清單的位置（WindowPlace.SubList）：右、左、兩邊都不夠、下緣推上去、剛好放得下。
    /// - 子清單的字（「已選 5／9」、全名（縮寫）、標題）與 9 種語言的新字（en／zh／zh-Hant 和定稿逐字一樣、6 種語言翻好）。
    /// - 碰 Unity 那一半的原始碼（ItemReader 的捷徑與分類、SettingsUI 的子清單）。
    /// 預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void Part113List()
        {
            ListSettings113();
            ListParse113();
            ListDeps113();
            EffectFilter745();
            OneCellRules754();
            SubListPlace746();
            ListWords113();
            ListTips113();
            ListSource113();
        }

        /// <summary>三個勾選清單的定義：種類、key、分頁與位置、存的名稱、預設。</summary>
        static void ListSettings113()
        {
            var m = SettingDefs.ModuleEffectsShown;
            Check(m.IsFlags && m.Key == "ModuleEffectsShown" && m.Page == SettingPage.Items, "顯示哪些模組效果：勾選清單、key 是主線定的、物品頁");
            Eq(m.Index, SettingDefs.ShowModuleBonus.Index + 1, "排在顯示模組加成正下面");
            Eq(string.Join(",", m.Choices), "Premium,Inferior,Receiver,TopMount,SideMount,Overvolted,Degrading,LearningAlgorithm,NegativeFeedback", "九項存的名稱（照 EffectIds 的順序）");
            Eq(m.Default, 511, "預設九項全勾");
            Eq(m.NameOf(m.Default), "Premium,Inferior,Receiver,TopMount,SideMount,Overvolted,Degrading,LearningAlgorithm,NegativeFeedback", "全勾寫成九個名稱");
            Eq(ModuleRules.AllEffectsShown, 511, "全勾的遮罩 511");
            // enum 的名稱和遊戲的 id 一一對得上（PascalCase → MODULE_EFFECT_ 加大寫底線）
            string Snake(string n) => "MODULE_EFFECT_" + Regex.Replace(n, "(?<=[a-z])([A-Z])", "_$1").ToUpperInvariant();
            Eq(string.Join(",", Enum.GetNames(typeof(ModuleEffectKind)).Select(Snake)), string.Join(",", ModuleRules.EffectIds), "ModuleEffectKind 的第 i 項就是 EffectIds 的第 i 個");

            var g = SettingDefs.RatGenesShown;
            Check(g.IsFlags && g.Key == "RatGenesShown" && g.Page == SettingPage.Rats && g.Default == 7, "顯示哪些基因：key、分頁、預設長仔免照舊");
            Eq(string.Join(",", g.Choices), "Growth,Litter,Immunity,MaxHealth,Longevity,Hunger,Fertility", "基因存的名稱照舊");

            var o = SettingDefs.OneCellInfo;
            Check(o.IsFlags && o.Key == "OneCellInfo" && o.Page == SettingPage.General, "顯示1×1物品的資訊：勾選清單、key 是主線定的、一般頁");
            Eq(o.Index, SettingDefs.WrapLongNames.Index + 1, "排在長文字換行正下面");
            Eq(string.Join(",", o.Choices), "Ammunition,GunMods,PrinterChips,Drugs,LiquidContainers,Food,Roe,Other", "八類存的名稱（子清單由上往下：彈藥、槍械模組、晶片、藥品、液體容器、食物、魚卵、其他）");
            Eq(o.Default, 255, "預設八類全勾（勾了＝顯示）");
            Eq(OneCellRules.AllShown, 255, "全勾的遮罩 255");
            Eq(OneCellRules.AllShown, (1 << Enum.GetNames(typeof(OneCellKind)).Length) - 1, "全勾的遮罩和 enum 的項數對得上");

            foreach (var d in new[] { m, g, o })
            {
                Eq(d.ChoiceLabels.Length, d.Choices.Length, $"{d.Key} 每一項都有字");
                Check(d.IsValid(0) && d.IsValid((1 << d.Choices.Length) - 1) && !d.IsValid(1 << d.Choices.Length) && !d.IsValid(-1), $"{d.Key} 的值 0～全勾");
                Check(!SettingDefs.AffectsSnapshot(d) && !SettingDefs.TipReadsSettings(d), $"{d.Key}：只管資訊框的字（不丟快照）、說明建列時組好");
            }
            Eq(new Display().ModuleEffectsShown, 511, "Display 的預設：模組效果全勾");
            Eq(new Display().OneCellShown, 255, "Display 的預設：1×1 全勾");
            Check(Display.AllOff().ModuleEffectsShown == 0 && Display.AllOff().OneCellShown == 0, "全關的一份：兩個都是 0");
        }

        /// <summary>存讀來回、恢復預設、從 1.12.0 的設定檔讀進來（沒有兩個新 key，不記問題）、基因的舊值照讀。</summary>
        static void ListParse113()
        {
            var problems = new List<string>();
            var m = SettingDefs.ModuleEffectsShown;
            var o = SettingDefs.OneCellInfo;
            foreach (var (d, value, name) in new[]
            {
                (m, 0, "None"), (m, 1 << 5, "Overvolted"), (m, (1 << 0) | (1 << 7), "Premium,LearningAlgorithm"),
                (o, 0, "None"), (o, 0b11, "Ammunition,GunMods"), (o, 1 << 7, "Other"), (o, 255 & ~0b11, "PrinterChips,Drugs,LiquidContainers,Food,Roe,Other"),
            })
            {
                var v = new SettingValues();
                Check(v.Set(d, value) || value == d.Default, $"{d.Key} 設成 {value}");
                var written = v.Entries().First(e => e.key == d.Key);
                Check(written.kind == SettingKind.Flags && written.name == name, $"{d.Key} {value}：寫出「{name}」");
                var back = SettingValues.Parse(v.Entries().ToDictionary(e => e.key, e => e.kind == SettingKind.Toggle ? (e.value != 0 ? "true" : "false") : e.name), problems);
                Eq(back.Get(d), value, $"{d.Key} {value}：寫出、讀回");
            }
            Eq(problems.Count, 0, "存讀來回不記問題");
            Eq(SettingValues.Parse(new Dictionary<string, string> { ["ModuleEffectsShown"] = " overvolted , premium " }, problems).Get(m), (1 << 5) | 1, "讀：不分大小寫、去空白、順序不拘");
            Eq(SettingValues.Parse(new Dictionary<string, string> { ["OneCellInfo"] = "Ammo" }, problems).Get(o), 255, "壞值（認不得的名稱）：退回預設全勾");
            Eq(problems.Count, 1, "壞值記一個問題");
            problems.Clear();

            // 恢復預設：各自跟著所在的頁
            var r = new SettingValues();
            r.Set(m, 0);
            r.Set(o, 3);
            Check(r.ResetPage(SettingPage.Items) == 1 && r.Get(m) == 511 && r.Get(o) == 3, "恢復物品頁的預設：模組效果回到全勾，一般頁的不動");
            Check(r.ResetPage(SettingPage.General) == 1 && r.Get(o) == 255, "恢復一般頁的預設：1×1 回到全勾");

            // 1.12.0 的 settings.json（沒有 ModuleEffectsShown、OneCellInfo、ShowFirearmCaliber）：不記問題、新的用預設，基因照舊讀
            var v112 = new SettingValues();
            v112.Set(SettingDefs.RatGenesShown, (1 << 5) | (1 << 6));
            var raw = v112.Entries().Where(e => e.key != "ModuleEffectsShown" && e.key != "OneCellInfo" && e.key != "ShowFirearmCaliber" && e.key != "TextWeight"
                && e.key != "LiquidVolumeUnit" && e.key != "BatteryChargeUnit" && e.key != "InfoBoxPosition"
                && e.key != "ShowWaterGrade" && e.key != "ModuleText" && e.key != "ShowWinePrep")
                .ToDictionary(e => e.key, e => e.kind == SettingKind.Toggle ? (e.value != 0 ? "true" : "false") : e.name);
            raw["ShowGunModEffects"] = "true";
            Eq(raw.Count, 82, "1.12.0 的設定檔：82 個 key");
            Eq(raw["RatGenesShown"], "Hunger,Fertility", "1.12.0 寫的基因（名稱照舊）");
            var read = SettingValues.Parse(raw, problems);
            Eq(problems.Count, 0, "從 1.12.0 讀進來不記問題（兩個新 key 用預設）");
            Check(read.Get(m) == 511 && read.Get(o) == 255, "兩個新 key：預設全勾（更新後畫面不變）");
            Eq(read.Get(SettingDefs.RatGenesShown), (1 << 5) | (1 << 6), "顯示哪些基因的舊值照讀（key、存的值不變）");
            Eq(SettingValues.Parse(new Dictionary<string, string> { ["RatGenesShown"] = "Hunger, fertility" }, problems).Get(SettingDefs.RatGenesShown), (1 << 5) | (1 << 6), "基因的舊寫法（空白、大小寫）照讀");
            Eq(SettingValues.Parse(new Dictionary<string, string> { ["RatGenesShown"] = "None" }, problems).Get(SettingDefs.RatGenesShown), 0, "基因一項都沒勾照讀");
            Eq(problems.Count, 0, "不記問題");
        }

        /// <summary>變灰：顯示哪些模組效果只在「顯示模組加成」是「數值＋效果」時能用；1×1 不變灰；基因照舊跟「顯示老鼠的基因和絕育」。</summary>
        static void ListDeps113()
        {
            foreach (ModuleBonusMode mode in Enum.GetValues(typeof(ModuleBonusMode)))
                Eq(SettingDeps.IsEnabled(SettingDefs.ModuleEffectsShown, d => ReferenceEquals(d, SettingDefs.ShowModuleBonus) ? (int)mode : 0),
                    mode == ModuleBonusMode.ValuesAndEffects, $"顯示模組加成是 {mode}：顯示哪些模組效果{(mode == ModuleBonusMode.ValuesAndEffects ? "能用" : "變灰")}");
            Check(SettingDeps.IsEnabled(SettingDefs.ModuleEffectsShown, d => d.Default), "預設（數值＋效果）：能用");
            foreach (int v in new[] { 0, 1, 2, 255 })
                Check(SettingDeps.IsEnabled(SettingDefs.OneCellInfo, d => v), $"顯示1×1物品的資訊不變灰（其他設定是 {v}）");
            Check(!SettingDeps.IsEnabled(SettingDefs.RatGenesShown, d => ReferenceEquals(d, SettingDefs.ShowRatGenes) ? (int)RatGenesMode.Off : d.Default), "顯示哪些基因照舊跟著顯示老鼠的基因和絕育變灰");
        }

        /// <summary>模組效果的過濾：勾、沒勾、認不得的、全不勾畫出來和「數值」一樣。</summary>
        static void EffectFilter745()
        {
            int all = ModuleRules.AllEffectsShown;
            for (int i = 0; i < ModuleRules.EffectIds.Length; i++)
            {
                string id = ModuleRules.EffectIds[i];
                Check(ModuleRules.EffectShown(id, all), $"{id}：全勾時寫");
                Check(!ModuleRules.EffectShown(id, 0), $"{id}：全不勾時不寫");
                Check(ModuleRules.EffectShown(id, 1 << i) && !ModuleRules.EffectShown(id, all & ~(1 << i)), $"{id}：只看自己那一位");
            }
            Check(ModuleRules.EffectShown("MODULE_EFFECT_SOMETHING_MODDED", 0), "認不得的 id（別的 mod 加的）：全不勾也照寫");
            Check(ModuleRules.EffectShown("module_effect_premium", 0), "大小寫不同就是認不得（和 EffectIndex 一樣分大小寫）：照寫");
            Check(ModuleRules.EffectShown(null, 0) && ModuleRules.EffectShown("", 0), "沒有效果（null、空字串）：交給 EffectLine 回 null");
            Check(!ModuleRules.EffectShown("MODULE_EFFECT_OVERVOLTED", all & ~(1 << (int)ModuleEffectKind.Overvolted)), "取消勾過載：過載不寫");

            // 全不勾時效果都沒組（effect1、effect2 是 null）：「數值＋效果」畫出來和「數值」一樣，自學習的 +0 照舊
            var effects = new Display { ModuleBonus = ModuleBonusMode.ValuesAndEffects, ModuleEffectsShown = 0 };
            var values = new Display { ModuleBonus = ModuleBonusMode.Values };
            string J(List<Line> l) => l == null ? "null" : string.Join(" / ", l.Select(x => x.Text + "|" + x.Kind));
            Eq(J(ModuleRules.Lines(HantL, effects, 16, 3, -2)), J(ModuleRules.Lines(HantL, values, 16, 3, -2)), "全不勾＝數值（一般的模組）");
            var learning = new ModuleGrowth(0, 16, 0);
            Eq(J(ModuleRules.Lines(HantL, effects, 0, 0, 0, null, null, learning)), J(ModuleRules.Lines(HantL, values, 0, 0, 0, null, null, learning)), "全不勾＝數值（自學習還沒長：+0 那行照舊）");
            Check(ModuleRules.Lines(HantL, effects, 0, 0, 0, null, null, learning)?.Count == 1, "自學習的 +0 那行照畫（不看顯示哪些模組效果）");
            // 勾了的效果照舊組
            var line = ModuleRules.EffectLine(HantL, "MODULE_EFFECT_OVERVOLTED", null);
            var shown = ModuleRules.Lines(HantL, new Display(), 16, 0, 0, line, null);
            Check(shown != null && shown.Count == 2 && shown[0].Kind == LineKind.ModuleEffect, "勾著：效果在加成上面");
        }

        /// <summary>1×1 的物品：只佔一格、分類的先後、勾了才畫。</summary>
        static void OneCellRules754()
        {
            Check(OneCellRules.IsOneCell(1, 1), "1×1 算");
            foreach (var (w, h) in new[] { (1, 2), (2, 1), (2, 2), (0, 1), (1, 0), (0, 0), (-1, 1), (3, 1) })
                Check(!OneCellRules.IsOneCell(w, h), $"{w}×{h} 不算（橫放直放的 1×2 都不算，格數固定 1×1）");
            Eq(string.Join(",", Enum.GetNames(typeof(OneCellKind))), "Ammunition,GunMods,PrinterChips,Drugs,LiquidContainers,Food,Roe,Other", "子清單由上往下的順序");

            OneCellKind C(OneCellFacts f) => OneCellRules.Classify(f);
            Eq(C(default), OneCellKind.Other, "都不是：其他");
            Eq(C(new OneCellFacts { Ammo = true }), OneCellKind.Ammunition, "子彈、彈頭、彈殼：彈藥");
            Eq(C(new OneCellFacts { GunMod = true }), OneCellKind.GunMods, "槍械模組");
            Eq(C(new OneCellFacts { Chip = true }), OneCellKind.PrinterChips, "3D印表機晶片");
            Eq(C(new OneCellFacts { Roe = true }), OneCellKind.Roe, "魚卵");
            Eq(C(new OneCellFacts { Liquid = true }), OneCellKind.LiquidContainers, "液體容器");
            Eq(C(new OneCellFacts { Drug = true }), OneCellKind.Drugs, "藥品");
            Eq(C(new OneCellFacts { Food = true }), OneCellKind.Food, "食物");
            // 判斷的先後（主線定的）：彈藥、槍械模組、晶片、魚卵、液體容器、藥品、食物
            var order = new[] { "Ammo", "GunMod", "Chip", "Roe", "Liquid", "Drug", "Food" };
            var kinds = new[] { OneCellKind.Ammunition, OneCellKind.GunMods, OneCellKind.PrinterChips, OneCellKind.Roe, OneCellKind.LiquidContainers, OneCellKind.Drugs, OneCellKind.Food };
            OneCellFacts With(params string[] names)
            {
                var f = new OneCellFacts();
                foreach (var n in names)
                    switch (n)
                    {
                        case "Ammo": f.Ammo = true; break;
                        case "GunMod": f.GunMod = true; break;
                        case "Chip": f.Chip = true; break;
                        case "Roe": f.Roe = true; break;
                        case "Liquid": f.Liquid = true; break;
                        case "Drug": f.Drug = true; break;
                        case "Food": f.Food = true; break;
                    }
                return f;
            }
            for (int i = 0; i < order.Length; i++)
                for (int j = i + 1; j < order.Length; j++)
                    Eq(C(With(order[i], order[j])), kinds[i], $"{order[i]} 和 {order[j]} 都符合：{kinds[i]}（先判斷的那個）");
            Eq(C(With(order)), OneCellKind.Ammunition, "全部都符合：彈藥（第一個）");
            Eq(C(With("Roe", "Drug", "Food")), OneCellKind.Roe, "沒受精的吳郭魚卵（遊戲給了 MEDICAL、FOOD 的種類）：魚卵");
            Eq(C(With("Liquid", "Drug")), OneCellKind.LiquidContainers, "裝藥的小瓶（液體容器又有藥品的 tag）：液體容器");
            Eq(C(With("Drug", "Food")), OneCellKind.Drugs, "藥品又有熱量：藥品");
            // 算不算食物：種類是 FOOD 或有熱量；小顆的夢帽菇（有熱量、種類不是 FOOD、違禁品）放其他，同一個 identifier 的食用帽菇照舊是食物
            Check(OneCellRules.IsFood("small_morsel", true, true) && OneCellRules.IsFood("meat_fish_tiny", false, true) && OneCellRules.IsFood("soda", true, false), "種類是 FOOD、或有熱量：食物");
            Check(!OneCellRules.IsFood("flux_agent", false, false), "都沒有：不是食物");
            Check(!OneCellRules.IsFood("dream_cap", false, true), "小顆的夢帽菇：不是食物");
            Check(OneCellRules.IsFood("dream_cap", true, true), "小顆的食用帽菇（identifier 也是 dream_cap，遊戲加了 FOOD 的種類）：食物");
            Eq(C(new OneCellFacts { Food = OneCellRules.IsFood("dream_cap", false, true) }), OneCellKind.Other, "小顆的夢帽菇：其他（和夢帽菇孢子一樣）");
            Check(!OneCellRules.IsFood(OneCellRules.DreamCapId, false, true), "DreamCapId 就是 dream_cap");

            for (int k = 0; k < 8; k++)
            {
                var kind = (OneCellKind)k;
                Check(OneCellRules.Shows(OneCellRules.AllShown, kind) && !OneCellRules.Shows(0, kind), $"{kind}：全勾畫、全不勾不畫");
                Check(OneCellRules.Shows(1 << k, kind) && !OneCellRules.Shows(OneCellRules.AllShown & ~(1 << k), kind), $"{kind}：只看自己那一位");
            }
            // 1AS1 要的：取消勾彈藥與槍械模組
            int asked = OneCellRules.AllShown & ~((1 << (int)OneCellKind.Ammunition) | (1 << (int)OneCellKind.GunMods));
            Check(!OneCellRules.Shows(asked, OneCellKind.Ammunition) && !OneCellRules.Shows(asked, OneCellKind.GunMods) && OneCellRules.Shows(asked, OneCellKind.PrinterChips)
                && OneCellRules.Shows(asked, OneCellKind.Other), "取消勾彈藥與槍械模組：只有那兩類不畫");
        }

        /// <summary>子清單的位置（WindowPlace.SubList）：範圍 0～1000 × 0～600（y 往上），EdgeMargin 8、間距 8。</summary>
        static void SubListPlace746()
        {
            Eq(WindowPlace.ListGap, 8f, "子清單和設定視窗的間距 8（主線定的）");
            (float, float, bool) P(float wl, float wt, float ww, float lw, float lh) => WindowPlace.SubList(wl, wt, ww, lw, lh, 0f, 0f, 1000f, 600f);
            Eq(P(100, 500, 400, 200, 300), (508f, 500f, true), "右邊放得下：接在右邊、上緣對齊");
            // 剛好放得下：508＋484＝992＝1000－8
            Eq(P(100, 500, 400, 484, 300), (508f, 500f, true), "右邊剛好放得下（右緣在 992）：接在右邊");
            Eq(P(100, 500, 400, 485, 300), (507f, 500f, true), "右邊差 1 放不下、左邊也不夠（右 484、左 84）：用右邊、往左推 1（蓋到設定視窗）");
            Eq(P(600, 500, 300, 200, 300), (392f, 500f, false), "右邊放不下：接在左邊（左緣 600－8－200）");
            Eq(P(600, 500, 300, 584, 300), (8f, 500f, false), "左邊剛好放得下（左緣 8）：接在左邊");
            // 兩邊都放不下：用空間大的那邊、夾在範圍裡
            Eq(P(300, 500, 500, 400, 300), (8f, 500f, false), "兩邊都不夠、左邊空間大（右 184、左 284）：用左邊，夾到左緣 8");
            Eq(P(100, 500, 600, 400, 300), (592f, 500f, true), "兩邊都不夠、右邊空間大（右 284、左 84）：用右邊，夾到右緣 992");
            Eq(P(300, 500, 400, 300, 300), (692f, 500f, true), "兩邊都不夠、一樣大（各 284）：用右邊，夾到右緣 992");
            Eq(P(500, 500, 450, 520, 300), (8f, 500f, false), "兩邊都不夠、左邊空間大（右 34、左 484）：用左邊，夾到左緣 8（蓋到設定視窗）");
            Eq(P(100, 500, 600, 2000, 300), (8f, 500f, true), "子清單比範圍還寬：以左緣為準");
            // 下緣超出：往上推
            Eq(P(100, 200, 400, 200, 300), (508f, 308f, true), "下緣超出（200－300＜8）：上緣推到 308");
            Eq(P(100, 308, 400, 200, 300), (508f, 308f, true), "下緣剛好在 8：不動");
            Eq(P(100, 500, 400, 200, 700), (508f, 592f, true), "子清單比範圍還高：上緣不超過 592（標題列看得到）");
        }

        /// <summary>子清單的字與 9 種語言的新字。</summary>
        static void ListWords113()
        {
            var csvs = AllCsvs();
            var finals = new (string key, string en, string zh, string hant)[]
            {
                ("cfg_module_effects_shown", "Module effects to show", "显示哪些模组效果", "顯示哪些模組效果"),
                ("cfg_module_effects_shown_tip", "Which effects to show when Show module bonuses is set to Values + effects. Click to open the list.",
                    "“显示模组加成”选“数值+效果”时，要显示哪些效果。点开后在旁边的清单勾选。", "「顯示模組加成」選「數值＋效果」時，要顯示哪些效果。點開後在旁邊的清單勾選。"),
                ("ui_list_module_effects", "Module effects", "模组效果", "模組效果"),
                ("ui_list_rat_genes", "Rat genes", "老鼠基因", "老鼠基因"),
                ("ui_list_one_cell", "1x1 items", "1×1的物品", "1×1的物品"),
                ("ui_list_count", "{0} of {1}", "已选 {0}／{1}", "已選 {0}／{1}"),
                ("ui_list_select_all", "Select all", "全选", "全選"),
                ("ui_list_clear_all", "Clear all", "全取消", "全取消"),
                ("cfg_rat_genes_shown_tip", "Which genes to show on rats. Click to open the list. The letters in brackets are what the info box shows. Picking many won't fit on small rats.",
                    "要在老鼠身上显示哪些基因。点开后在旁边的清单勾选，括号里是信息框上的字。勾太多时小只的老鼠放不下。", "要在老鼠身上顯示哪些基因。點開後在旁邊的清單勾選，括號裡是資訊框上的字。勾太多時小隻的老鼠放不下。"),
                ("cfg_one_cell_info", "Show info on 1x1 items", "显示1×1物品的信息", "顯示1×1物品的資訊"),
                ("cfg_one_cell_info_tip", "Which items that take up a single square show an info box. Click to open the list. Unticked kinds show no info box at all, not even contraband level or heat. Names still show.",
                    "只占一格的物品，哪几种要显示信息框。点开后在旁边的清单勾选。没勾的整个信息框都不显示，包括违禁品等级和赃物热度；取的名称照旧显示。",
                    "只佔一格的物品，哪幾種要顯示資訊框。點開後在旁邊的清單勾選。沒勾的整個資訊框都不顯示，包括違禁品等級和贓物熱度；取的名稱照舊顯示。"),
                ("opt_one_cell_ammunition", "Ammunition", "弹药", "彈藥"),
                ("opt_one_cell_gun_mods", "Gun mods", "枪械模组", "槍械模組"),
                ("opt_one_cell_printer_chips", "3D Printer Chips", "3D打印机芯片", "3D印表機晶片"),
                ("opt_one_cell_drugs", "Drugs", "药品", "藥品"),
                ("opt_one_cell_liquid_containers", "Liquid containers", "液体容器", "液體容器"),
                ("opt_one_cell_food", "Food", "食物", "食物"),
                ("opt_one_cell_roe", "Roe", "鱼卵", "魚卵"),
                ("opt_one_cell_other", "Everything else", "其他", "其他"),
            };
            foreach (var (key, en, zh, hant) in finals)
            {
                Eq(csvs["en"][key], en, $"en {key} 的定稿");
                Eq(csvs["zh"][key], zh, $"zh {key} 的定稿");
                Eq(csvs["zh-Hant"][key], hant, $"zh-Hant {key} 的定稿");
                CheckTranslated(csvs, key, en);
            }
            // 全名（縮寫）的格式：英文以外的拉丁文字和英文一樣是半形括號，所以只比佔位符
            Eq(csvs["en"]["ui_list_gene"], "{0} ({1})", "en ui_list_gene");
            Eq(csvs["zh"]["ui_list_gene"], "{0}（{1}）", "zh ui_list_gene（全形括號）");
            Eq(csvs["zh-Hant"]["ui_list_gene"], "{0}（{1}）", "zh-Hant ui_list_gene（全形括號）");
            foreach (var l in AllLangs)
            {
                var c = csvs[l];
                foreach (var key in finals.Select(f => f.key).Concat(new[] { "ui_list_gene" }))
                    Check(c.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) && v == v.Trim() && !v.Contains('\n'), $"{l} 有 {key}、一行、前後沒有空白");
                Check(c["ui_list_gene"].Contains("{0}") && c["ui_list_gene"].Contains("{1}"), $"{l} ui_list_gene 有全名與縮寫");
                Check(c["ui_list_count"].Contains("{0}") && c["ui_list_count"].Contains("{1}"), $"{l} ui_list_count 有勾了幾項與一共幾項");
                // 1×1：中文寫 ×（U+00D7），其他語言一律 1x1
                bool zhLang = l.StartsWith("zh", StringComparison.Ordinal);
                foreach (var key in new[] { "cfg_one_cell_info", "ui_list_one_cell" })
                    Check(zhLang ? c[key].Contains("1×1") && !c[key].Contains("1x1") : c[key].Contains("1x1") && !c[key].Contains('×'), $"{l} {key}：{(zhLang ? "1×1" : "1x1")}");
                Check(!finals.Any(f => !zhLang && c[f.key].Contains('×')), $"{l} 新字沒有 ×（只有中文用）");
            }
            // 子清單的字：已選 N／M、全名（縮寫）、標題
            try
            {
                Loc.Use(Lang.En);
                Eq(SettingDefs.FlagsSummary(SettingDefs.ModuleEffectsShown, 0b11111), "5 of 9", "en 已選 5／9");
                Eq(SettingDefs.FlagsSummary(SettingDefs.RatGenesShown, 7), "3 of 7", "en 基因預設 3 of 7");
                Eq(SettingDefs.FlagsSummary(SettingDefs.OneCellInfo, 0), "0 of 8", "en 1×1 全不勾 0 of 8");
                Eq(SettingDefs.GeneListLabel("Growth Rate", "G"), "Growth Rate (G)", "en 全名（縮寫）");
                Eq(SettingDefs.GeneListLabel(null, "G"), "G", "全名拿不到：只寫縮寫");
                Eq(SettingDefs.GeneListLabel("  ", "G"), "G", "全名空白：只寫縮寫");
                Eq(SettingDefs.ListTitle(SettingDefs.OneCellInfo), "1x1 items", "en 1×1 的標題");
                Eq(SettingDefs.ListTitle(SettingDefs.ShowModuleBonus), "", "不是勾選清單：沒有標題");
                Loc.Use(Lang.ZhHant);
                Eq(SettingDefs.FlagsSummary(SettingDefs.ModuleEffectsShown, 0b11111), "已選 5／9", "zh-Hant 已選 5／9（示意圖）");
                Eq(SettingDefs.GeneListLabel("生長速度", "長"), "生長速度（長）", "zh-Hant 生長速度（長）");
                Eq(SettingDefs.ListTitle(SettingDefs.ModuleEffectsShown), "模組效果", "zh-Hant 模組效果的標題");
                Eq(SettingDefs.ListTitle(SettingDefs.RatGenesShown), "老鼠基因", "zh-Hant 基因的標題");
                Loc.Use(Lang.ZhHans);
                Eq(SettingDefs.FlagsSummary(SettingDefs.OneCellInfo, 255), "已选 8／8", "zh 已选 8／8");
                Eq(SettingDefs.FlagCount(SettingDefs.OneCellInfo, 0x1FF), 8, "多出來的位不算");
                Eq(SettingDefs.FlagCount(SettingDefs.ShowModuleBonus, 3), 0, "不是勾選清單：0");
                foreach (var l in AllLangs)
                {
                    Loc.Use(l);
                    foreach (var d in new[] { SettingDefs.ModuleEffectsShown, SettingDefs.RatGenesShown, SettingDefs.OneCellInfo })
                    {
                        string title = SettingDefs.ListTitle(d), sum = SettingDefs.FlagsSummary(d, d.Default);
                        Check(title.Length > 0 && !title.StartsWith("ui_", StringComparison.Ordinal), $"{l} {d.Key} 的標題有字");
                        Check(!sum.Contains('{') && sum.Contains(d.Choices.Length.ToString()), $"{l} {d.Key} 的「已選」填好");
                        for (int i = 0; i < d.ChoiceLabels.Length; i++)
                        {
                            string s = d.ChoiceLabels[i]();
                            Check(s.Length > 0 && !s.StartsWith("opt_", StringComparison.Ordinal) && !s.StartsWith("info_", StringComparison.Ordinal), $"{l} {d.Key} 第 {i} 項有字");
                        }
                    }
                    Check(!SettingDefs.GeneListLabel("X", "Y").Contains('{'), $"{l} 全名（縮寫）填好");
                }
                // 模組效果拿不到遊戲的全名時退回 mod 的短名（和資訊框同一組字）
                var s9 = LangStrings.For(Lang.ZhHant);
                for (int i = 0; i < 9; i++) Eq(SettingDefs.ModuleEffectsShown.ChoiceLabels[i](), s9.ModuleEffects[i], $"模組效果第 {i} 項的退路就是資訊框的短名");
            }
            finally
            {
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>
        /// 說明：沒有佔位符、9 種語言都填得出來；「顯示哪些模組效果」的說明裡提到的設定名稱與選項和那兩個的字一樣（全形、半形的加號照各語言的 csv）。
        /// </summary>
        static void ListTips113()
        {
            var csvs = AllCsvs();
            try
            {
                foreach (var l in AllLangs)
                {
                    var s = LangStrings.For(l);
                    var c = csvs[l];
                    foreach (var (d, key) in new[] { (SettingDefs.ModuleEffectsShown, "cfg_module_effects_shown_tip"), (SettingDefs.RatGenesShown, "cfg_rat_genes_shown_tip"), (SettingDefs.OneCellInfo, "cfg_one_cell_info_tip") })
                        Eq(d.Tip(s), c[key], $"{l} {d.Key} 的說明就是 csv 的字（沒有佔位符）");
                    string tip = c["cfg_module_effects_shown_tip"];
                    Check(tip.Contains(c["cfg_module_bonus"]) && tip.Contains(c["opt_module_values_effects"]), $"{l} 顯示哪些模組效果的說明：「{c["cfg_module_bonus"]}」「{c["opt_module_values_effects"]}」和那兩個的字一樣");
                    Eq(SettingDefs.ModuleEffectsShown.Label(), c["cfg_module_effects_shown"], $"{l} 名稱");
                    Eq(SettingDefs.OneCellInfo.Label(), c["cfg_one_cell_info"], $"{l} 名稱");
                }
            }
            finally
            {
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>碰 Unity 那一半的原始碼：ItemReader 的捷徑與分類、模組效果的過濾、ReadDisplay、SettingsUI 的子清單。</summary>
        static void ListSource113()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Code(string raw) => Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", "");
            string Src(string name) => Code(File.ReadAllText(Path.Combine(root, "mod", "src", name)));
            string reader = Src("ItemReader.cs"), settings = Src("Settings.cs"), ui = Src("SettingsUI.cs");

            // 讀物品：出門選背包的捷徑最前面，再來是 1×1（先比遮罩：全勾時只比一次），才組資訊框
            string read = Body(reader, "internal static List<Line> Read(GameItem item, ReadContext ctx, out ItemStatus status)");
            int backpack = read.IndexOf("BackpackChoices.TryGet(item, out var backpack)", StringComparison.Ordinal);
            int oneCell = read.IndexOf("if (ctx.D.OneCellShown != OneCellRules.AllShown && OneCellHidden(item, ctx.D.OneCellShown))", StringComparison.Ordinal);
            int body = read.IndexOf("var body = ReadBody(item, ctx, out status, out var cage);", StringComparison.Ordinal);
            Check(backpack >= 0 && oneCell > backpack && body > oneCell, "Read：出門選背包的捷徑、1×1（先比遮罩）、ReadBody 的順序");
            Check(read.Contains("return OneCellNameOnly(item, ctx, out status);"), "Read：沒勾的那一類只回名稱（不先組資訊框再丟）");
            string hidden = Body(reader, "static bool OneCellHidden(GameItem item, int shown)");
            Check(hidden.Contains("var shape = item.modifiedShape;") && hidden.Contains("if (shape == null || !OneCellRules.IsOneCell(shape.globalWidth, shape.globalHeight)) return false;")
                && hidden.IndexOf("IsOneCell", StringComparison.Ordinal) < hidden.IndexOf("OneCellKindOf", StringComparison.Ordinal), "OneCellHidden：先看格數（形狀 null 當作不是），只佔一格的才分類");
            string kindOf = Body(reader, "internal static OneCellKind OneCellKindOf(GameItem item)");
            Check(kindOf.Contains("OneCellRules.Classify(new OneCellFacts")
                && kindOf.Contains("Ammo = FirearmReader.IsAmmo(item) || FirearmReader.IsProjectile(item) || FirearmReader.IsCasing(item),")
                && kindOf.Contains("GunMod = FirearmReader.IsGunMod(item),") && kindOf.Contains("Chip = FirearmReader.IsChip(item),")
                && kindOf.Contains("Roe = FishReader.SpeciesOf(item) != null,") && kindOf.Contains("Liquid = item.IsTag(LiquidTag) && !item.IsTag(WineTag),")
                && kindOf.Contains("Drug = item.IsTag(DrugPurityTag) || item.IsGameItemType(MedicalItemType),")
                && kindOf.Contains("Food = OneCellRules.IsFood(item.identifier, item.IsGameItemType(FoodItemType), item.IsTag(CalorieTag)),"), "OneCellKindOf：七個事實的條件（先後在 OneCellRules.Classify）");
            Check(reader.Contains("const string MedicalItemType = \"MEDICAL\", FoodItemType = \"FOOD\";") && reader.Contains("const string DrugPurityTag = \"CHEMICAL_PRODUCT_PURITY_TAG\";")
                && reader.Contains("const string CalorieTag = \"CALORIE_VALUE_TAG\";"), "藥品、食物的 tag 與物品種類");
            string nameOnly = Body(reader, "static List<Line> OneCellNameOnly(GameItem item, ReadContext ctx, out ItemStatus status)");
            Check(nameOnly.Contains("status = ctx.Icons ? ReadStatus(item, ctx) : default;") && nameOnly.Contains("if (!Rules.ShowsName(NameKindOf(item), ctx.D) || !GeneralHelper.HasCustomName(item)) return null;")
                && nameOnly.Contains("return Rules.WithName(GeneralHelper.GetCustomName(item), true, null);") && !nameOnly.Contains("ReadExtras") && !nameOnly.Contains("WithExtras"),
                "OneCellNameOnly：狀態圖示照常駐那條路算、名稱照名稱的開關，不寫熱度、違禁品這些");
            // 模組效果：沒勾的不組那一行
            Check(reader.Contains("if (ModuleRules.EffectShown(id1, shown)) effect1 = ReadEffect(id1, ctx.S, abbr);") && reader.Contains("if (ModuleRules.EffectShown(id2, shown)) effect2 = ReadEffect(id2, ctx.S, abbr);")
                && reader.Contains("int shown = ctx.D.ModuleEffectsShown;"), "ReadBody：顯示哪些模組效果沒勾的不組那一行");
            string desc = Body(reader, "internal static string GameEffectDescription(string id)");
            Check(desc.Contains("e.description") && !desc.Contains("localizedDescription") && desc.Contains("catch (System.Exception ex)"), "效果說明讀 description（101 與 102 都有；不用 102 才有的 localizedDescription），出錯不掛");
            Check(desc.Contains("string.Equals(GameEffectName(id), GameEffectFullName(id), System.StringComparison.Ordinal) ? text : null"), "字典的語言和現在的不同時（101 換過語言）不掛說明");
            string full = Body(reader, "internal static string GameEffectFullName(string id)");
            Check(full.Contains("string key = \"mech_\" + id.ToLowerInvariant() + \"_name\";") && full.Contains("LocHelper.GetLocalizedMechanic(key)") && full.Contains("catch (System.Exception ex)")
                && !full.Contains("displayName"), "全名照目前語言現查字串表（101 的 displayName 換語言後停在舊語言；102 起會重填），取不到回 null");
            Check(!Src("SettingsUI.cs").Contains("localizedName") && !reader.Contains("localizedName"), "不用 102 才有的 localizedName");
            Check(settings.Contains("ModuleEffectsShown = Get(SettingDefs.ModuleEffectsShown),") && settings.Contains("OneCellShown = Get(SettingDefs.OneCellInfo),"), "ReadDisplay：兩個新的遮罩");

            // 設定視窗：那一列是一顆按鈕，點了打開子清單
            Check(ui.Contains("else if (d.IsFlags) BuildListButton(b, row);"), "勾選清單那一列建成一顆按鈕");
            string button = Body(ui, "static void BuildListButton(CustomUIBuilder b, Row row)");
            Check(button.Contains("SettingDefs.FlagsSummary(row.Def, Settings.Get(row.Def))") && button.Contains("HorizontalAlignmentOptions.Left") && button.Contains("AddArrow(e, _arrowRight)"),
                "按鈕：靠左寫「已選 N／M」、右邊 ▶");
            Check(Body(ui, "static void StyleListButton(Row row)").Contains("SettingsSkin.Look.Normal") && Body(ui, "static void StyleListButton(Row row)").Contains("_arrowLeft : _arrowRight"),
                "按鈕是米色、子清單開著 ◀ 關著 ▶");
            string clicked = Body(ui, "static void ListButtonClicked(Row row)");
            Check(clicked.Contains("if (_list != null && _listRow == row) CloseList(") && clicked.Contains("else OpenList(row);") && clicked.Contains("Deselect(row.Control);"), "再點一次收起，不然打開");
            string open = Body(ui, "static void OpenList(Row row)");
            Check(open.Contains("catch (Exception e)") && open.Contains("ItemQuickInfoMod.LogOnce(") && open.Contains("CloseList(null);") && open.Contains("ItemQuickInfoMod.DebugLog("),
                "打開出錯：接住、記一次、拆掉當作沒打開；除錯 log 一行");
            string build = Body(ui, "static void BuildList(Row row)");
            Check(build.Contains("CustomUIMachineryStyle.CreateFrame(_window.root.transform)") && build.Contains("SettingsSkin.Frame(_list)")
                && build.Contains("frame.dragHandle.enabled = false;") && build.Contains("AddComponent<SettingsDragHandle>()") && build.Contains("frame.closeButton.onClick.AddListener(ListCloseClicked);")
                && build.Contains("vlg.spacing = ListSpacing;") && build.Contains("e.SetTooltip(tip);") && !build.Contains("CreateWindow"),
                "子清單：設定視窗根物件底下、同一套外框、不登記成框架的視窗、自帶拖動關掉、標題列拖整個視窗、× 收起、行距、效果說明的提示");
            Check(ui.Contains("const float ListSpacing = 4f"), "行距 4（主線定的）");
            Check(Body(ui, "static void SelectPage(int page, bool save)").Contains("CloseList("), "換分頁收起");
            Check(Body(ui, "static void Cleanup()").Contains("CloseList(null);"), "關視窗、換語言重建（Cleanup）清掉");
            Check(Body(ui, "internal static void DragBy(Vector2 screenDelta)").Contains("PlaceList();"), "拖動時每一步重算位置（會換邊）");
            string place = Body(ui, "static bool PlaceList()");
            Check(place.Contains("WindowPlace.SubList(") && place.Contains("WindowPlace.SnapToPixel("), "位置照 WindowPlace.SubList、對齊像素");
            string setAll = Body(ui, "static void ListSetAll(bool all)");
            Check(Regex.Matches(setAll, @"Settings\.Set\(").Count == 1 && setAll.Contains("RefreshEnabled("), "全選、全取消：只存一次檔、刷新變灰");
            string item = Body(ui, "static void ListItemClicked(int bit)");
            Check(item.Contains("Settings.Set(row.Def, Settings.Get(row.Def) ^ (1 << bit));") && item.Contains("StyleListButton(row);") && item.Contains("Deselect("), "一項：切換那一位、存檔、按鈕的字跟著換、清選取");
            Check(Body(ui, "static void StyleList()").Contains("SettingsSkin.Look.On : SettingsSkin.Look.Off"), "子清單：勾了金色、沒勾灰");
            string reset = Body(ui, "static void ResetClicked()");
            Check(reset.Contains("StyleListButton(r);") && reset.Contains("if (_listRow == r) StyleList();"), "恢復預設：子清單開著時不收起、樣子跟著換");
            string label = Body(ui, "static string ListItemLabel(SettingDef d, int i)");
            Check(label.Contains("Rules.CleanName(ItemReader.GameEffectFullName(ModuleRules.EffectIds[i])) ?? label"), "模組效果寫遊戲的全名，拿不到退回短名");
            Check(Body(ui, "static string ListItemTip(SettingDef d, int i)").Contains("ItemReader.GameEffectDescription(ModuleRules.EffectIds[i])"), "只有模組效果掛說明");

            // 專案檔與公開版的清單
            Check(File.ReadAllText(Path.Combine(root, "mod", "verify", "Verify.csproj")).Contains(@"<Compile Include=""..\src\OneCellRules.cs"" Link=""OneCellRules.cs"" />"), "離線測試編 OneCellRules.cs");
            // 同步工具不在公開版裡：有這支才比，沒有就跳過
            string export = Path.Combine(root, "tools", "export_public.py");
            if (File.Exists(export))
                Check(File.ReadAllText(export).Contains("\"mod/verify/Part113List.cs\""), "公開版的清單有 Part113List.cs（少了公開版編不過）");
        }
    }
}
