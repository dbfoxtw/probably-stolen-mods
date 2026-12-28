using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 1.13.0 第一段：
    /// - 「顯示槍械模組的加減」改三選一：舊的 true／false 的搬法、三個值存讀來回、「只寫最好的」挑哪一項（FirearmRules.BestStat：固定加成最大的正值、
    ///   風格平手讓位、其他平手照 GunStat 的順序、固定加成都不是正的才看百分比）與那一行；遊戲的 37 種槍械模組都有結果（反編譯讀得到時）。
    /// - 「顯示槍械口徑」：口徑與大小四種組合的行、兩欄對齊後第二欄和六項一樣、認不得的口徑、淡藍的格式標籤顏色。
    /// - 從 1.12.0 的 settings.json 讀進來不記問題、新的 key 用預設。
    /// - 大字時一格寬的液體名稱：短名表的名稱拆開後不換行、伸出去，認不得的照「長文字換行」；只寫名稱那一行也一樣；排版快取的 Key 分得出來。
    /// - 9 種語言的新字：en／zh／zh-Hant 逐字、6 種語言翻好、說明的選項那幾行和下拉的字一樣。
    /// 預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void Part113()
        {
            GunModSettings113();
            BestStatTest();
            BestOnlyLines();
            GameGunModsBest();
            CaliberLines();
            CaliberAlign();
            CaliberSettings();
            OldSettingsFile112();
            Tips113();
            Words113();
            LiquidNoWrap753();
            Source113();
        }

        /// <summary>「顯示槍械模組的加減」的三選一：選項、預設、舊的開關值、存讀來回、壞值。</summary>
        static void GunModSettings113()
        {
            var d = SettingDefs.ShowGunModEffects;
            Eq(string.Join(",", Enum.GetNames(typeof(GunModEffectsMode))), "Off,BestOnly,All", "GunModEffectsMode 的順序就是下拉的順序（不顯示、只寫最好的、全部）");
            Check(d.IsChoice && d.Key == "ShowGunModEffects" && d.Page == SettingPage.Firearms, "顯示槍械模組的加減：下拉、key 照舊、槍械頁");
            Eq(string.Join(",", d.Choices), "Off,BestOnly,All", "存的名稱");
            Eq(d.NameOf(d.Default), "All", "預設全部（等於以前的開）");
            Eq(d.OldTrue, (int)GunModEffectsMode.All, "舊的 true → 全部（更新後畫面不變）");
            Eq(d.OldFalse, (int)GunModEffectsMode.Off, "舊的 false → 不顯示");
            Eq(d.Index, SettingDefs.ShowFirearmSize.Index + 1, "位置不變：槍械頁最後（大小下面）");
            var problems = new List<string>();
            foreach (var (raw, want) in new[] { ("true", GunModEffectsMode.All), ("false", GunModEffectsMode.Off), (" True ", GunModEffectsMode.All), ("FALSE", GunModEffectsMode.Off),
                ("Off", GunModEffectsMode.Off), ("bestonly", GunModEffectsMode.BestOnly), (" All ", GunModEffectsMode.All) })
                Eq(SettingValues.Parse(new Dictionary<string, string> { ["ShowGunModEffects"] = raw }, problems).Get(d), (int)want, $"讀「{raw}」→ {want}");
            Eq(problems.Count, 0, "以前的 true／false 與三個名稱都讀得懂、不記問題");
            Check(d.IsOldToggleValue("true") && d.IsOldToggleValue(" false ") && !d.IsOldToggleValue("All"), "true／false 認得出是以前開關的值");
            Eq(SettingValues.Parse(new Dictionary<string, string> { ["ShowGunModEffects"] = "Best" }, problems).Get(d), (int)GunModEffectsMode.All, "壞值：退回預設全部");
            Eq(problems.Count, 1, "壞值記一個問題");
            Eq(SettingValues.Parse(new Dictionary<string, string>(), problems).Get(d), (int)GunModEffectsMode.All, "沒有這個 key（1.10.0 以前）：預設全部");
            foreach (GunModEffectsMode m in Enum.GetValues(typeof(GunModEffectsMode)))
            {
                var v = new SettingValues();
                v.Set(d, (int)m);
                var written = v.Entries().First(e => e.key == "ShowGunModEffects");
                Check(written.kind == SettingKind.Choice && written.name == m.ToString(), $"{m}：寫出名稱 {m}（不再寫 true／false）");
                var back = SettingValues.Parse(v.Entries().ToDictionary(e => e.key, e => e.kind == SettingKind.Toggle ? (e.value != 0 ? "true" : "false") : e.name), problems);
                Eq(back.Get(d), (int)m, $"{m}：寫出、讀回");
            }
            var r = new SettingValues();
            r.Set(d, (int)GunModEffectsMode.BestOnly);
            Check(r.ResetPage(SettingPage.Firearms) == 1 && r.Get(d) == (int)GunModEffectsMode.All, "恢復槍械頁的預設：回到全部");
            Check(!SettingDefs.AffectsSnapshot(d) && SettingDeps.IsEnabled(d, x => 0), "只管資訊框的字：不丟快照、不變灰");
            Eq(new Display().GunModEffects, GunModEffectsMode.All, "Display 的預設：全部");
            Eq(Display.AllOff().GunModEffects, GunModEffectsMode.Off, "全關的一份：不顯示");
        }

        /// <summary>「只寫最好的」挑哪一項（FirearmRules.BestStat，回傳 GunStat 的位置）。數字是自己編的，遊戲的零件另外在 GameGunModsBest 核對。</summary>
        static void BestStatTest()
        {
            int[] none = new int[6];
            int B(int[] pct, int[] fix) => FirearmRules.BestStat(pct, fix);
            Eq(B(none, none), -1, "都沒有：沒有結果");
            Eq(B(null, null), -1, "沒讀到：沒有結果");
            Eq(B(new[] { 0, 30, 0, 15, 0, 0 }, new[] { 0, 10, 0, 5, 0, 0 }), (int)GunStat.Style, "風格單獨最高：寫風格（只有平手才讓位）");
            Eq(B(none, new[] { 0, 8, 0, 0, 0, 8 }), (int)GunStat.Accuracy, "風格和精準度一樣高：精準度（風格讓位）");
            Eq(B(none, new[] { 0, 6, 0, 0, 6, 0 }), (int)GunStat.Ergonomics, "風格和人體工學一樣高：人體工學");
            Eq(B(none, new[] { 0, 5, 0, 5, 5, 0 }), (int)GunStat.Recoil, "風格、後坐力控制、人體工學三項一樣高：後坐力控制（風格讓位，其他照提示框的順序取前面）");
            Eq(B(none, new[] { 7, 7, 0, 0, 0, 0 }), (int)GunStat.Firepower, "火力（在風格前面）和風格一樣高：火力");
            Eq(B(none, new[] { 0, 0, 4, 0, 4, 0 }), (int)GunStat.Reliability, "風格以外的平手：照提示框的順序取前面（可靠性）");
            Eq(B(none, new[] { 0, 0, 3, 0, 9, 0 }), (int)GunStat.Ergonomics, "最大的那項");
            Eq(B(none, new[] { -5, 0, 0, 0, 2, -9 }), (int)GunStat.Ergonomics, "有加有減：只比加的");
            Eq(B(none, new[] { 0, 3, 0, 0, 0, 0 }), (int)GunStat.Style, "只有風格：寫風格");
            // 比固定加成；固定加成都不是正的才看百分比（主線定的）
            Eq(B(new[] { 0, 0, 0, 0, 0, 90 }, new[] { 0, 0, 5, 0, 0, 1 }), (int)GunStat.Reliability, "固定加成有正的：只比固定加成（百分比大的那項不算）");
            Eq(B(new[] { 0, 0, 0, 0, 12, 0 }, none), (int)GunStat.Ergonomics, "固定加成都是 0、百分比有正的：照百分比");
            Eq(B(new[] { 0, 20, 0, 0, 0, 20 }, new[] { 0, -1, 0, 0, 0, 0 }), (int)GunStat.Accuracy, "固定加成只有負的：照百分比，風格平手照樣讓位");
            Eq(B(new[] { -10, 0, 0, 0, 0, 0 }, new[] { -2, 0, 0, 0, 0, 0 }), -1, "只有減：沒有結果");
            Eq(B(new[] { 0, 0, 0 }, new[] { 0, 0, 0, 4 }), (int)GunStat.Recoil, "陣列短：照有的那幾項");
        }

        /// <summary>「只寫最好的」那一行：一行綠字、長短兩份前綴、減的不寫；沒有提高的不寫；全部和不顯示照舊。</summary>
        static void BestOnlyLines()
        {
            string Z = Rules.ItemSeparator.ToString();
            List<Line> M(Strings s, int[] p, int[] f, GunModEffectsMode m) => FirearmRules.ModLines(s, p, f, m);
            // 變倍瞄準鏡（說明的例子：風格+、精準+、工學-）：精準度最高
            var best = M(HantL, FirearmRules.ExampleModPercent, FirearmRules.ExampleModFixed, GunModEffectsMode.BestOnly);
            Eq(best?.Count ?? 0, 1, "只寫最好的：一行");
            Check(best != null && best[0].Text == "精準+" && best[0].Short == "準+" && best[0].Color == LineColor.Green && best[0].Kind == LineKind.Items && best[0].Prefix == null,
                "變倍瞄準鏡：「精準+」（短「準+」），綠、和全部同一種行");
            Check(best != null && !best[0].Text.Contains(Z) && !best.Any(l => l.Color == LineColor.Orange), "只有一項（沒有分隔），減的那行不寫");
            var en = M(EnL, FirearmRules.ExampleModPercent, FirearmRules.ExampleModFixed, GunModEffectsMode.BestOnly);
            Check(en != null && en[0].Text == "Acc+" && en[0].Short == "AC+", "英文：Acc+／AC+");
            Eq(M(Hant, FirearmRules.ExampleModPercent, FirearmRules.ExampleModFixed, GunModEffectsMode.BestOnly)?[0].Text, "準+", "設定是短前綴：Text 就是短的");
            Check(M(HantL, new[] { -50, 0, -35, 0, 0, 0 }, new int[6], GunModEffectsMode.BestOnly) == null, "只有減的零件：只寫最好的不寫任何一行");
            Check(M(HantL, new int[6], new int[6], GunModEffectsMode.BestOnly) == null, "都沒有：不寫");
            Check(M(HantL, FirearmRules.ExampleModPercent, FirearmRules.ExampleModFixed, GunModEffectsMode.Off) == null, "不顯示：不寫");
            var all = M(HantL, FirearmRules.ExampleModPercent, FirearmRules.ExampleModFixed, GunModEffectsMode.All);
            var old = FirearmRules.ModLines(HantL, FirearmRules.ExampleModPercent, FirearmRules.ExampleModFixed);
            Eq(string.Join(" / ", all.Select(l => l.Text.Replace(Z, "·") + "|" + l.Short.Replace(Z, "·") + "|" + l.Color)),
                "風格+·精準+|風+·準+|Green / 工學-|工-|Orange", "全部：和 1.12.0 一樣兩行");
            Eq(string.Join(" / ", old.Select(l => l.Text)), string.Join(" / ", all.Select(l => l.Text)), "不給模式時是全部（說明的例子照舊用兩行）");
            // 平手：前握把那種（風格、後坐、工學一樣高）寫後坐
            var grip = M(HantL, new[] { 0, 10, 0, 10, 10, 0 }, new[] { 0, 4, 0, 4, 4, 0 }, GunModEffectsMode.BestOnly);
            Check(grip != null && grip[0].Text == "後坐+" && grip[0].Short == "後+", "風格、後坐、工學一樣高：後坐+（風格讓位、照提示框的順序）");
            // 長的放不下時照決定 48 換短（和全部同一套）
            Eq(Rules.ChooseForm(best, 2f, (t, r) => t.Length), LabelForm.Short, "長的放不下：換短");
        }

        /// <summary>
        /// 遊戲的 37 種槍械模組（反編譯的 GunModDirectory.cs，讀得到時）：每一種都有結果；決定 748 討論時對照的那幾種照預期。
        /// 也核對「百分比排出來的名次和固定加成一樣」（BestStat 只比固定加成的根據）（有百分比的那些），之後遊戲改了數值這裡會先發現。
        /// </summary>
        static void GameGunModsBest()
        {
            string path = Path.GetFullPath(Path.Combine(SourceDir(), "..", "..", "..", "..", "build", "decompiled-1.0", "Assembly-CSharp", "GunModDirectory.cs"));
            if (!File.Exists(path)) { Console.WriteLine("（沒有反編譯的 GunModDirectory.cs：遊戲的槍械模組不核對「只寫最好的」）"); return; }
            string src = File.ReadAllText(path);
            var ids = Regex.Matches(src, @"AddGunMod\(""(\w+)"", \(\) => (\w+)\(\)\)").Cast<Match>().Select(m => (id: m.Groups[1].Value, fn: m.Groups[2].Value)).ToList();
            Eq(ids.Count, 37, "遊戲的槍械模組 37 種");
            int[] Nums(string body, string call)
            {
                var m = Regex.Matches(body, @"GunModHelper\." + call + @"\(gameItem, ([^)]*)\)").Cast<Match>().LastOrDefault();
                var v = new int[6];
                if (m == null) return v;
                var parts = m.Groups[1].Value.Split(',').Select(x => int.Parse(x.Trim())).ToArray();
                for (int i = 0; i < parts.Length && i < 6; i++) v[i] = parts[i];
                return v;
            }
            var best = new Dictionary<string, int>();
            foreach (var (id, fn) in ids)
            {
                var body = Regex.Match(src, @"private GameItem " + fn + @"\(\)\s*\{(.*?)\n\t\}", RegexOptions.Singleline);
                if (!body.Success) { Check(false, $"{id}：找得到 {fn}"); continue; }
                int[] pct = Nums(body.Groups[1].Value, "InitGunMod"), fix = Nums(body.Groups[1].Value, "InitGunModBaseStats");
                int b = FirearmRules.BestStat(pct, fix);
                best[id] = b;
                Check(b >= 0, $"{id}：只寫最好的有結果（每一種都至少加一項）");
                var lines = FirearmRules.ModLines(EnL, pct, fix, GunModEffectsMode.BestOnly);
                Check(lines != null && lines.Count == 1 && lines[0].Color == LineColor.Green, $"{id}：只寫最好的是一行綠字");
                if (pct.Any(x => x > 0))
                    Eq(FirearmRules.BestStat(pct, new int[6]), b, $"{id}：百分比排出來的和固定加成一樣");
            }
            foreach (var (id, want) in new[] { ("silencer", GunStat.Style), ("silencer2", GunStat.Style), ("ammo_display", GunStat.Style),
                ("sight_ar_reflex", GunStat.Accuracy), ("laser", GunStat.Ergonomics), ("laser2", GunStat.Ergonomics), ("grip", GunStat.Recoil), ("short_stock", GunStat.Recoil) })
                Check(best.TryGetValue(id, out int b) && b == (int)want, $"{id}：{want}（風格單獨最高的照寫，平手讓位）");
        }

        /// <summary>帶口徑的槍（照 PartFirearms 的 Gun，多一個口徑）。</summary>
        static GunInfo GunWith(int caliber, int size = 14, int condition = 2, int suppressed = 1)
        {
            var g = Gun(condition, suppressed, size);
            g.Caliber = caliber;
            return g;
        }

        /// <summary>口徑與大小的四種組合。</summary>
        static void CaliberLines()
        {
            string Cell(string text, string hex) => "<color=#" + hex + ">" + text + "</color>";
            const string Blue = "8CE6F0", W = "F0F0F0";
            var lines = FirearmRules.GunLines(HantL, All, GunWith(FirearmRules.Caliber10));
            Eq(lines.Count, 6, "狀態、消音器、口徑與大小、六項三行");
            var row = lines[2];
            Check(row.Kind == LineKind.Columns && row.RichText && row.Prefix == null && !row.Wraps && row.Color == LineColor.White, "口徑與大小同一行：兩欄的行（和六項同一種）");
            Eq(row.Text, Cell("10mm", Blue) + "\t" + Cell("大小 14", W), "第一欄淡藍的口徑、第二欄白的「大小 14」");
            Eq(row.Short, row.Text, "大小的前綴長短一樣：短的那份同一個字");
            Eq(lines[1].Text, "簡易消音器", "放在狀態、消音器下面");
            Check(lines[3].Kind == LineKind.Columns && lines[3].Text.StartsWith(Cell("火力 30", "AAEBAA"), StringComparison.Ordinal), "六項在下面");
            Eq(FirearmRules.GunLines(EnL, All, GunWith(FirearmRules.Caliber12))[2].Text, Cell("12G", Blue) + "\t" + Cell("Size 14", W), "英文：12G、Size 14");
            foreach (var (cal, text) in new[] { (22, ".22"), (10, "10mm"), (12, "12G"), (45, ".45") })
                Check(FirearmRules.GunLines(HantL, All, GunWith(cal))[2].Text.StartsWith(Cell(text, Blue) + "\t", StringComparison.Ordinal), $"口徑 {cal}：{text}（CaliberText）");
            // 只開口徑：自己一行，淡藍、沒有前綴、長短一樣、不換行
            var onlyCal = FirearmRules.GunLines(HantL, new Display { GunSize = false }, GunWith(FirearmRules.Caliber22));
            var c = onlyCal[2];
            Check(c.Text == ".22" && c.Short == ".22" && c.Color == LineColor.NameBlue && c.Kind == LineKind.Normal && c.Prefix == null && !c.Wraps && !c.RichText,
                "只開口徑：「.22」自己一行，淡藍、沒有前綴、不換行");
            var noSize = FirearmRules.GunLines(HantL, All, GunWith(FirearmRules.Caliber22, 0));
            Check(noSize[2].Text == ".22" && noSize[2].Color == LineColor.NameBlue, "讀不到大小（0）：口徑自己一行");
            // 只開大小、口徑認不得：和 1.12.0 一樣的大小那行
            foreach (var (d, g, what) in new[] { (new Display { GunCaliber = false }, GunWith(FirearmRules.Caliber10), "只開大小"),
                (All, GunWith(99), "口徑認不得"), (All, GunWith(0), "沒有口徑（0）"), (All, GunWith(FirearmRules.Caliber25), "25mm（槍沒有這種口徑，CaliberText 認得）") })
            {
                var l = FirearmRules.GunLines(HantL, d, g)[2];
                if (what.StartsWith("25mm", StringComparison.Ordinal)) { Check(l.Kind == LineKind.Columns && l.Text.Contains("25mm"), "25mm 照 CaliberText 寫（槍上不會出現，照同一條規則）"); continue; }
                Check(l.Text == "大小 14" && l.Prefix == "大小" && l.Value == "14" && l.Kind == LineKind.Normal, $"{what}：和 1.12.0 一樣的「大小 14」（SizeLine）");
            }
            // 開關的組合
            Eq(FirearmRules.GunLines(HantL, new Display { GunSize = false, GunCaliber = false }, GunWith(FirearmRules.Caliber10)).Count, 5, "口徑、大小都關：少那一行");
            var none = new Display { GunStats = false, GunCondition = false, GunSuppressor = false, GunSize = false, GunCaliber = false };
            Check(FirearmRules.GunLines(HantL, none, GunWith(FirearmRules.Caliber10)) == null, "全關：回 null");
            var calOnly = FirearmRules.GunLines(HantL, new Display { GunStats = false, GunCondition = false, GunSuppressor = false, GunSize = false }, GunWith(FirearmRules.Caliber10));
            Check(calOnly != null && calOnly.Count == 1 && calOnly[0].Text == "10mm", "只開口徑（其他都關）：只有口徑");
            var stOff = FirearmRules.GunLines(HantL, new Display { GunStats = false }, GunWith(FirearmRules.Caliber10));
            Check(stOff.Count == 3 && stOff[2].Kind == LineKind.Columns, "「顯示槍械數值」關著、口徑和大小都開：那一行照樣兩欄");
            Check(new Display().GunCaliber && !Display.AllOff().GunCaliber, "Display 的預設：開；全關的一份：關");
            // 淡藍的格式標籤顏色和 LabelRenderer 的 NameColor 一樣（NameBlue 畫成 NameColor）
            string renderer = File.ReadAllText(Path.Combine(Path.GetFullPath(Path.Combine(SourceDir(), "..", "..")), "mod", "src", "LabelRenderer.cs"));
            var m = Regex.Match(renderer, @"static readonly Color32 NameColor = new Color32\((\d+), (\d+), (\d+), 255\);");
            Check(m.Success && renderer.Contains("LineColor.NameBlue => NameColor,"), "LabelRenderer 照 NameColor 畫 NameBlue");
            if (m.Success)
                Eq(FishRules.Hex(LineColor.NameBlue), $"{int.Parse(m.Groups[1].Value):X2}{int.Parse(m.Groups[2].Value):X2}{int.Parse(m.Groups[3].Value):X2}", "NameBlue 的格式標籤顏色和 LabelRenderer 一樣");
        }

        /// <summary>兩欄對齊：口徑那一行的第二欄和六項的第二欄同一個位置；六項關著時只對齊它自己。</summary>
        static void CaliberAlign()
        {
            // 假的量法（照 PartFirearms.ColumnsTest）：每個字 1 寬，標籤不算寬；<pos=x> 的寬就是 x
            float Meas(string s, bool rich)
            {
                var m = Regex.Match(s, @"<pos=([0-9.]+)>");
                string plain = Regex.Replace(s, "<[^>]*>", "");
                if (!m.Success) return plain.Length;
                int i = s.IndexOf("<pos=", StringComparison.Ordinal);
                return float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) + Regex.Replace(s.Substring(s.IndexOf('>', i) + 1), "<[^>]*>", "").Length;
            }
            string Pos(string text) => Regex.Match(text, @"<pos=[0-9.]+>").Value;
            var gun = Rules.AlignColumns(FirearmRules.GunLines(HantL, All, GunWith(FirearmRules.Caliber10)), 2f, Meas);
            var cols = gun.Where(l => l.Kind == LineKind.Columns).ToList();
            Eq(cols.Count, 4, "口徑那一行加六項三行都對齊了");
            Check(cols.All(l => Pos(l.Text) != "") && cols.Select(l => Pos(l.Text)).Distinct().Count() == 1, "長：四行的第二欄同一個位置（口徑的大小和風格、後坐、精準對齊）");
            Check(cols.Select(l => Pos(l.Short)).Distinct().Count() == 1, "短：四行的第二欄同一個位置");
            // 第一欄最寬的是「火力 30」「可靠 15」（5 個字），「10mm」4 個字不影響：5＋間距 2＝7
            Eq(Pos(cols[0].Text), "<pos=7>", "位置照四行第一欄最寬的");
            var wide = Rules.AlignColumns(FirearmRules.GunLines(EnL, All, GunWith(FirearmRules.Caliber10)), 2f, Meas).Where(l => l.Kind == LineKind.Columns).ToList();
            Check(wide.Select(l => Pos(l.Text)).Distinct().Count() == 1, "英文也同一個位置");
            var alone = Rules.AlignColumns(FirearmRules.GunLines(HantL, new Display { GunStats = false }, GunWith(FirearmRules.Caliber22)), 2f, Meas);
            var row = alone.Single(l => l.Kind == LineKind.Columns);
            Eq(Pos(row.Text), "<pos=5>", "六項關著：只對齊這一行（「.22」3 個字＋間距 2）");
            Eq(Regex.Replace(row.Text, "<[^>]*>", ""), ".22大小 14", "對齊後的字：口徑、大小（分隔換成 pos）");

            // 比槍寬時拆成口徑、大小兩行（只讀審查後加的，Rules.SplitWideColumns）
            string Plain(Line l) => Regex.Replace(l.Text, "<[^>]*>", "").Replace("\t", "|");
            var lines = FirearmRules.GunLines(HantL, new Display { GunCondition = false, GunSuppressor = false }, GunWith(FirearmRules.Caliber10));
            Check(Rules.HasSplittableColumns(lines) && !Rules.HasSplittableColumns(Rules.AlignColumns(lines, 2f, Meas)), "口徑那行是可以拆的兩欄行，對齊以後就不是了");
            float statsWide = Rules.AlignColumns(lines.Skip(1).ToList(), 2f, Meas).Max(l => Meas(l.Text, true)), rowWide = Meas(Rules.AlignColumns(lines, 2f, Meas)[0].Text, true);
            Check(ReferenceEquals(Rules.SplitWideColumns(lines, rowWide, 2f, Meas), lines), "剛好放得下：不拆、回原本的清單");
            var two = Rules.SplitWideColumns(FirearmRules.GunLines(HantL, new Display { GunCondition = false, GunSuppressor = false }, GunWith(FirearmRules.Caliber10, 1234567)), statsWide, 2f, Meas);
            Eq(two.Count, 5, "放不下：四行變五行");
            Eq((two[0].Text, two[0].Color, two[0].Kind, two[0].Prefix), ("10mm", LineColor.NameBlue, LineKind.Normal, null), "第一行口徑：淡藍、和只開口徑時一樣");
            var size = FirearmRules.SizeLine(HantL, 1234567);
            Eq((two[1].Text, two[1].Short, two[1].Prefix, two[1].Value, two[1].Color), (size.Text, size.Short, size.Prefix, size.Value, size.Color), "第二行大小：和只開大小時一樣");
            Eq(Rules.ChooseForm(Rules.AlignColumns(two, 2f, Meas), statsWide, Meas), LabelForm.Normal, "拆了以後六項照樣是長前綴（不會被口徑那行拖成短的）");
            Eq(string.Join("／", two.Skip(2).Select(Plain)), string.Join("／", FirearmRules.GunLines(HantL, new Display { GunCondition = false, GunSuppressor = false, GunSize = false, GunCaliber = false }, GunWith(FirearmRules.Caliber10)).Select(Plain)), "六項三行不變");
            var noCaliber = FirearmRules.GunLines(HantL, new Display { GunCaliber = false }, GunWith(FirearmRules.Caliber10));
            Check(!Rules.HasSplittableColumns(noCaliber) && ReferenceEquals(Rules.SplitWideColumns(noCaliber, 1f, 2f, Meas), noCaliber), "沒有口徑那行：什麼都不做");
        }

        /// <summary>「顯示槍械口徑」：開關、預設開、位置、存讀、恢復預設、不丟快照、不變灰。</summary>
        static void CaliberSettings()
        {
            var d = SettingDefs.ShowFirearmCaliber;
            Check(d.IsToggle && d.Default == 1 && d.Key == "ShowFirearmCaliber" && d.Page == SettingPage.Firearms, "顯示槍械口徑：開關、預設開、key 是主線定的、槍械頁");
            Eq(d.Index, SettingDefs.ShowAmmoCodes.Index + 1, "排在顯示彈藥的口徑與種類正下面");
            Check(d.OldTrue < 0 && d.OldFalse < 0, "新的 key，沒有以前的開關值要搬");
            Check(!SettingDefs.AffectsSnapshot(d) && !SettingDefs.TipReadsSettings(d) && SettingDeps.IsEnabled(d, x => 0), "只管資訊框的字：不丟快照、說明建列時組好、不變灰");
            var problems = new List<string>();
            Check(SettingValues.Parse(new Dictionary<string, string>(), problems).On(d), "沒有 key：開");
            Check(!SettingValues.Parse(new Dictionary<string, string> { ["ShowFirearmCaliber"] = "false" }, problems).On(d), "讀 false：關");
            Eq(problems.Count, 0, "不記問題");
            var v = new SettingValues();
            v.Set(d, 0);
            var written = v.Entries().First(e => e.key == "ShowFirearmCaliber");
            Check(written.kind == SettingKind.Toggle && written.name == "false", "寫出 false");
            Check(!v.PageIsDefault(SettingPage.Firearms) && v.ResetPage(SettingPage.Firearms) == 1 && v.On(d), "恢復槍械頁的預設：回到開");
        }

        /// <summary>
        /// 從 1.12.0 的 settings.json 讀進來：1.12.0 寫的是 82 個 key（沒有 ShowFirearmCaliber，也沒有第二段的 ModuleEffectsShown、OneCellInfo 和之後的 TextWeight），顯示槍械模組的加減是 JSON 的 true／false
        /// （Settings.ReadSettings 先轉成字 "true"／"false"）。讀進來不記問題，口徑是預設的開，加減照搬（true → 全部、false → 不顯示），其他值照舊。
        /// </summary>
        static void OldSettingsFile112()
        {
            foreach (var (old, want) in new[] { ("true", GunModEffectsMode.All), ("false", GunModEffectsMode.Off) })
            {
                var v112 = new SettingValues();
                v112.Set(SettingDefs.ShowFirearmSize, 0);
                v112.Set(SettingDefs.TextSize, (int)TextSize.Large);
                var raw = v112.Entries().Where(e => e.key != "ShowFirearmCaliber" && e.key != "ModuleEffectsShown" && e.key != "OneCellInfo" && e.key != "TextWeight"
                        && e.key != "LiquidVolumeUnit" && e.key != "BatteryChargeUnit" && e.key != "InfoBoxPosition"
                && e.key != "ShowWaterGrade" && e.key != "ModuleText" && e.key != "ShowWinePrep")
                    .ToDictionary(e => e.key, e => e.kind == SettingKind.Toggle ? (e.value != 0 ? "true" : "false") : e.name);
                raw["ShowGunModEffects"] = old;
                Eq(raw.Count, 82, "1.12.0 的設定檔：82 個 key");
                var problems = new List<string>();
                var read = SettingValues.Parse(raw, problems);
                Eq(problems.Count, 0, $"ShowGunModEffects＝{old}：不記問題（以前的開關值不是壞值）");
                Check(read.On(SettingDefs.ShowFirearmCaliber), "新的口徑：預設開");
                Eq(read.Get(SettingDefs.ShowGunModEffects), (int)want, $"加減 {old} → {want}");
                Check(!read.On(SettingDefs.ShowFirearmSize) && read.Get(SettingDefs.TextSize) == (int)TextSize.Large, "其他值照舊");
            }
        }

        /// <summary>說明：口徑的 {0}＝10mm；加減的說明後面三行和下拉的字一樣。</summary>
        static void Tips113()
        {
            var csvs = AllCsvs();
            try
            {
                foreach (var l in AllLangs)
                {
                    var s = LangStrings.For(l);
                    string tip = SettingDefs.ShowFirearmCaliber.Tip(s);
                    Eq(tip, csvs[l]["cfg_firearm_caliber_tip"].Replace("{0}", "10mm"), $"{l} 口徑的說明：{{0}}＝10mm");
                    Check(!tip.Contains('{') && tip.Contains(FirearmRules.CaliberText(FirearmRules.Caliber10)), $"{l} 口徑的說明填完、和資訊框的字一樣");
                    var rows = SettingDefs.ShowGunModEffects.Tip(s).Split('\n');
                    string sep = OptionSep(l);
                    var c = csvs[l];
                    Check(rows.Length == 4 && rows[1].StartsWith(c["opt_dont_show"] + sep, StringComparison.Ordinal) && rows[2].StartsWith(c["opt_best_only"] + sep, StringComparison.Ordinal)
                        && rows[3].StartsWith(c["opt_gun_mod_all"] + sep, StringComparison.Ordinal), $"{l} 加減的說明：最後三行是三個選項，開頭和下拉的字一樣");
                    Check(!rows.Any(r => r.Contains('{')), $"{l} 加減的說明填完");
                }
                Eq(Tips.FirearmCaliber(LangStrings.For(Lang.En)), "Show a firearm's caliber, for example 10mm.", "en 口徑的說明");
                Eq(Tips.FirearmCaliber(LangStrings.For(Lang.ZhHant)), "在槍械上顯示口徑，例如10mm。", "zh-Hant 口徑的說明");
                Eq(Tips.FirearmCaliber(LangStrings.For(Lang.ZhHans)), "在枪械上显示口径，例如10mm。", "zh 口徑的說明");
            }
            finally
            {
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>9 種語言的新字：en／zh／zh-Hant 逐字、6 種語言翻好、佔位符與行數和英文一樣、下拉的字。</summary>
        static void Words113()
        {
            var csvs = AllCsvs();
            var finals = new (string key, string en, string zh, string hant)[]
            {
                ("cfg_firearm_caliber", "Show firearm caliber", "显示枪械口径", "顯示槍械口徑"),
                ("cfg_firearm_caliber_tip", "Show a firearm's caliber, for example {0}.", "在枪械上显示口径，例如{0}。", "在槍械上顯示口徑，例如{0}。"),
                ("opt_best_only", "Best only", "只写最好的", "只寫最好的"),
                ("opt_gun_mod_all", "All", "全部", "全部"),
            };
            foreach (var (key, en, zh, hant) in finals)
            {
                Eq(csvs["en"][key], en, $"en {key} 的定稿");
                Eq(csvs["zh"][key], zh, $"zh {key} 的定稿");
                Eq(csvs["zh-Hant"][key], hant, $"zh-Hant {key} 的定稿");
                CheckTranslated(csvs, key, en);
            }
            CheckTranslated(csvs, "cfg_gun_mod_effects_tip", csvs["en"]["cfg_gun_mod_effects_tip"]);
            foreach (var l in AllLangs)
            {
                foreach (var (key, _, _, _) in finals)
                    Check(csvs[l].TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) && v == v.Trim() && !v.Contains('\n'), $"{l} 有 {key}、一行、前後沒有空白");
                Eq(csvs[l]["cfg_gun_mod_effects_tip"].Split('\n').Length, 4, $"{l} 加減的說明：原本一行＋三個選項");
            }
            // 「全部」另開 key 的原因（SettingDefs.ShowGunModEffects 的註解）：西文、法文的 opt_all 配別的名詞，這裡用不分性的字
            Check(csvs["es"]["opt_gun_mod_all"] != csvs["es"]["opt_all"] && csvs["fr"]["opt_gun_mod_all"] != csvs["fr"]["opt_all"], "es、fr 的「全部」不沿用 opt_all");
            try
            {
                foreach (var l in AllLangs)
                {
                    LangStrings.For(l);
                    var c = csvs[l];
                    Eq(SettingDefs.ShowFirearmCaliber.Label(), c["cfg_firearm_caliber"], $"{l} 口徑的名稱");
                    Eq(string.Join("｜", SettingDefs.ShowGunModEffects.ChoiceLabels.Select(f => f())),
                        string.Join("｜", c["opt_dont_show"], c["opt_best_only"], c["opt_gun_mod_all"]), $"{l} 加減的下拉三個字");
                }
            }
            finally
            {
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>
        /// 大字時一格寬的液體名稱：Text size Large、長文字換行開著時，短名表的名稱不從字母中間切開（1.12.0 的瓶裝水寫成「Wat」「er」），
        /// 和純度、液量一樣伸出去；認不得的液體（遊戲的全名）照舊照「長文字換行」換。
        /// </summary>
        static void LiquidNoWrap753()
        {
            // 假的量法：大字一個字 3.4（「Water」17、「98.0%」17 都比一格寬的 14.2 寬）
            float LargeW(string s) => s.Length * 3.4f;
            float size = Rules.FontSize(TextSize.Large);
            float one = 16f - 2f * size * Rules.PaddingRatio;
            Eq(Math.Round(one, 2), 14.2, "大字一格寬的可用寬 14.2");
            List<Line> Lay(List<Line> lines)
            {
                var form = Rules.ChooseForm(lines, one, LargeW);
                var split = Rules.HasLiquidPair(lines) ? Rules.SplitLiquidNames(lines, one, (s, r) => LargeW(s)) : lines;
                return Rules.WithWrappedLines(Rules.Rows(split, form), one, (s, r) => LargeW(s));
            }
            var water = new WaterInfo { VolumeUl = 750000, CapacityUl = 750000, ExactVolume = true, Purity = 9800, MainId = "water", MainName = "Water" };
            Eq(Join(Lay(Rules.WaterLines(EnL, water, new Display { WaterGrade = false }))), "Water / 98.0% / 750ml", "瓶裝水、純度前：名稱一行（不切成 Wat／er），伸出去");
            Eq(Join(Lay(Rules.WaterLines(EnL, water, new Display { WaterGrade = false, LiquidName = LiquidNameMode.AfterPurity }))), "98.0% / Water / 750ml", "純度後：名稱也不切");
            Eq(Join(Lay(Rules.WaterLines(EnL, water, new Display { WaterGrade = false, WaterPurity = PurityFormat.Off }))), "Water / 750ml", "只寫名稱（純度不顯示）：不切");
            var synap = new WaterInfo { VolumeUl = 250000, CapacityUl = 250000, ExactVolume = true, Purity = 9852, MainId = "synaprest", MainName = "Synaprest" };
            Eq(Join(Lay(Rules.WaterLines(EnL, synap, new Display { WaterGrade = false, WaterPurity = PurityFormat.TwoDecimals }))), "Synap. / 98.52% / 250ml", "其他短名（Synap.）也不切");
            // 認不得的液體：照長文字換行
            var modded = new WaterInfo { VolumeUl = 750000, CapacityUl = 750000, ExactVolume = true, Purity = 9800, MainId = "modded_acetone", MainName = "Acetone" };
            var unknown = Lay(Rules.WaterLines(EnL, modded, new Display { WaterGrade = false }));
            // 液量的「750ml」中間夾零寬空格（Join 會拿掉）
            Check(unknown.Count > 3 && Join(unknown.Skip(unknown.Count - 2).ToList()) == "98.0% / 750ml"
                && string.Concat(unknown.Take(unknown.Count - 2).Select(l => l.Text)) == "Acetone", "認不得的液體（遊戲的全名）：名稱照長文字換行，純度、液量不動");
            var unknownOnly = Lay(Rules.WaterLines(EnL, modded, new Display { WaterGrade = false, WaterPurity = PurityFormat.Off }));
            Check(unknownOnly.Count > 2 && string.Concat(unknownOnly.Take(unknownOnly.Count - 1).Select(l => l.Text)) == "Acetone", "認不得、只寫名稱：照長文字換行");
            // 中字級一格寬（1.12.0 的情況）照舊：名稱、純度、液量三行
            Eq(Join(Rules.Rows(Rules.SplitLiquidNames(Rules.WaterLines(HantL, water, new Display { WaterGrade = false }), 14.65f, (s, r) => s.Length * 2.5f), LabelForm.Normal)),
                "水 / 98.0% / 750ml", "中字級：照舊拆三行");
            // 同一個字、認得與認不得：行的 NameWraps 不同（排版快取的 Key 記它）
            var known = Rules.LiquidLine("Water", "98.0%", LiquidNameMode.BeforePurity, true).Value;
            var other = Rules.LiquidLine("Water", "98.0%", LiquidNameMode.BeforePurity, false).Value;
            Check(known.Text == other.Text && known.Kind == other.Kind && !known.NameWraps && other.NameWraps, "同一個字：短名不換、全名照長文字換行（NameWraps 分得出來）");
            Check(other.AsReason().NameWraps, "AsReason 帶著 NameWraps");
            var onlyKnown = Rules.LiquidLine("Water", null, LiquidNameMode.BeforePurity, true).Value;
            var onlyOther = Rules.LiquidLine("Water", null, LiquidNameMode.BeforePurity, false).Value;
            Check(!onlyKnown.Wraps && onlyOther.Wraps, "只寫名稱：同一個字、Wraps 不同（Key 本來就記 Wraps）");
        }

        /// <summary>碰 Unity 那一半的原始碼：讀口徑、槍與槍械模組的分支、設定給 Display、液體那行與排版快取的 Key。</summary>
        static void Source113()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Code(string raw) => Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", "");
            string Src(string name) => Code(File.ReadAllText(Path.Combine(root, "mod", "src", name)));
            string reader = Src("ItemReader.cs"), fr = Src("FirearmReader.cs"), settings = Src("Settings.cs"), rules = Src("Rules.cs"), renderer = Src("LabelRenderer.cs");
            Check(reader.Contains("else if ((ctx.D.GunStats || ctx.D.GunCondition || ctx.D.GunSuppressor || ctx.D.GunSize || ctx.D.GunCaliber) && FirearmReader.IsGun(item))"),
                "ReadBody：槍的分支的條件加上口徑（只開口徑也畫）");
            Check(reader.Contains("else if (ctx.D.GunModEffects != GunModEffectsMode.Off && FirearmReader.IsGunMod(item))")
                && reader.Contains("body = FirearmReader.ModLines(item, ctx.S, ctx.D.GunModEffects);"), "ReadBody：加減不顯示時連判斷都不做，三選一交給 ModLines");
            string readGun = Body(fr, "internal static GunInfo ReadGun(GameItem item, Display d)");
            Check(readGun.Contains("g.Caliber = d.GunCaliber ? ItemReader.TagInt(item, CaliberTag) : 0;") && !readGun.Contains("new GunInfo"),
                "ReadGun：口徑讀 GUN_CALIBER_TAG（TagInt，不配置），重用的那一份每次重設（關著時是 0）");
            Check(fr.Contains("const string CaliberTag = \"GUN_CALIBER_TAG\";"), "口徑的 tag 和子彈同一個（GunHelper.InitGun 設）");
            Check(Body(fr, "internal static List<Line> ModLines(GameItem item, Strings s, GunModEffectsMode mode)").Contains("return FirearmRules.ModLines(s, _percent, _fixed, mode);"),
                "FirearmReader.ModLines：把三選一交給 FirearmRules");
            Check(settings.Contains("GunCaliber = On(SettingDefs.ShowFirearmCaliber),") && settings.Contains("GunModEffects = (GunModEffectsMode)Get(SettingDefs.ShowGunModEffects),"),
                "ReadDisplay：口徑、加減的三選一");
            string add = Body(rules, "static void AddWater(List<Line> lines, Strings s, WaterInfo w, Display d)");
            Check(add.Contains("LiquidLine(name, purity, d.LiquidName, LiquidIndex(w.MainId) >= 0)"), "AddWater：名稱是不是短名表的照識別值查（和 Strings.LiquidName 同一張表）");
            string key = Body(renderer, "static string Key(List<Line> lines, LabelStyle style, float scale, float itemWidth, float itemHeight, float nameHeight, out bool recharger, out bool wraps)");
            Check(key.Contains("if (l.NameWraps) sb.Append((char)7);"), "排版快取的 Key 記 NameWraps（同一個字，短名與全名的排法不同）");
            Check(Regex.Matches(key, @"\(char\)7").Count == 1 && !Regex.IsMatch(key, @"\(char\)[1-6]\)[^;]*NameWraps"), "Key 的控制字元 7 只給 NameWraps 用");
        }
    }
}
