using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 小的字畫得清楚：對齊整數像素、「文字粗細」。
    /// - TextRules：取整數、內距、寬度、基線（西文整數、有中日文的小字在整數上方 0.7 像素）、框的左下角、加多粗、認中日文。
    /// - 設定「文字粗細」：位置、選項、9 種語言的字（en／zh／zh-Hant 和定稿逐字一樣）。
    /// - 碰 Unity 那一半的原始碼（LabelRenderer 的排字與擺框、快取的比對、TextMaterials 的材質）。
    /// 預期值自己算好寫在這裡，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void PartText()
        {
            TextSnap778();
            TextBaseline778();
            TextBox778();
            TextRecharger778();
            TextThickness779();
            TextSetting779();
            TextSource778();
        }

        /// <summary>
        /// 1080p、1440p、4K、900p、768p、720p、3200×1800 一個單位幾像素，照遊戲實際用的（EmporiumEntry.UpdateScaleFactor）：常見的解析度寫死，
        /// 不剛好是遊戲區高 ÷ 540；其他的照 ÷ 540 算，不是整數時再乘 1.00125。
        /// 1366×768 也有寫死的 1.43，但遊戲區會先裁成 1365×768（LetterboxManager.ComputeGameArea），用不到那一格。
        /// </summary>
        const float S1080 = 2f, S1440 = 2.67f, S4K = 4f, S900 = 1.66667f, S768 = 768f / 540f * 1.00125f, S720 = 1.335f, S1800 = 1800f / 540f * 1.00125f;

        /// <summary>取整數、疊框的測試跑的倍率：遊戲實際用的，加上 1440p、900p、720p 剛好 ÷ 540 的（遊戲哪天改了寫死的數字也要對）。</summary>
        static readonly float[] TextScales = { S720, S768, S900, S1080, S1440, S1800, S4K, 720f / 540f, 900f / 540f, 1440f / 540f };

        /// <summary>單位換成像素（比對用：浮點數的誤差 0.001 像素以內算一樣）。</summary>
        static bool Px(float units, float scale, double want) => Math.Abs((double)units * scale - want) < 0.001;

        /// <summary>長度、寬度、位置取整數像素。</summary>
        static void TextSnap778()
        {
            Check(Px(TextRules.Snap(10.35f / 2f, S1080), S1080, 10), "行高：1080p 中字 10.35 像素 → 10");
            Check(Px(TextRules.Snap(5.175f, S1440), S1440, 14), "行高：1440p 中字 13.8 像素 → 14");
            Check(Px(TextRules.Snap(5.175f, S4K), S4K, 21), "行高：4K 中字 20.7 像素 → 21");
            Check(Px(TextRules.Pad(0.675f, S1080), S1080, 1), "內距：1080p 中字 1.35 像素 → 1");
            Check(Px(TextRules.Pad(0.525f, 0.5f), 0.5f, 1), "內距：很小的視窗也至少 1 像素（0.26 像素 → 1）");
            Check(Px(TextRules.Snap(0.525f, 0.5f), 0.5f, 0), "其他長度沒有下限");
            Check(Px(TextRules.Up(20.1f, S1080), S1080, 41), "框寬：40.2 像素 → 41（往上，字才放得下）");
            Check(Px(TextRules.Up(20f, S1080), S1080, 40), "框寬：剛好 40 像素不多加");
            Check(Px(TextRules.Up(20.002f, S1080), S1080, 40), "框寬：超出不到 0.01 像素當作誤差");
            // 位置：移到最近的整數像素；剛好在中間一律往下，差一點點不會跳
            Check(Px(TextRules.Corner(10.2f, 0f, S1080), S1080, 20), "左下角：20.4 像素 → 20");
            Check(Px(TextRules.Corner(10.3f, 0f, S1080), S1080, 21), "左下角：20.6 像素 → 21");
            Check(Px(TextRules.Corner(10.25f, 0f, S1080), S1080, 20) && Px(TextRules.Corner(10.2502f, 0f, S1080), S1080, 20), "左下角：剛好 20.5 像素往下，差 0.0004 也一樣");
            Check(Px(TextRules.Corner(-10.2f, 0f, S1080), S1080, -20) && Px(TextRules.Corner(-10.3f, 0f, S1080), S1080, -21), "左下角：負的座標（圖層原點在中間）一樣取最近的");
            var rnd = new Random(778);
            foreach (float s in TextScales)
                for (int i = 0; i < 200; i++)
                {
                    float origin = (float)(rnd.NextDouble() * 3840), local = (float)(rnd.NextDouble() * 900 - 450);
                    double before = origin + (double)local * s, after = origin + (double)TextRules.Corner(local, origin, s) * s;
                    Check(Math.Abs(after - Math.Round(after)) < 0.002 && Math.Abs(after - before) < 0.503, $"左下角在整數像素、移不到半個像素（{before} → {after}）");
                }
            // 世界座標不是像素的畫布：不對齊（照它取整數會把框搬走）
            Check(!TextRules.Aligns(0.02f) && !TextRules.Aligns(0f) && TextRules.Aligns(0.5f), "縮放太小的畫布不對齊");
            Check(TextRules.Snap(5.175f, 0.02f) == 5.175f && TextRules.Pad(0.675f, 0.02f) == 0.675f && TextRules.Up(20.1f, 0f) == 20.1f
                && TextRules.Corner(10.3f, 5f, 0.02f) == 10.3f && Near(TextRules.Baseline(4.5f, 0.02f, true), 4.5f * 0.187f), "不對齊時都照原樣（也不會除以 0）");
            // 快取比對用的縮放：解析度不同就不同，誤差不算
            Eq(TextRules.ScaleKey(2f), 2000, "縮放 2 → 2000");
            Eq(TextRules.ScaleKey(2.0000002f), 2000, "浮點數的誤差：同一個");
            Eq(TextRules.ScaleKey(S1440), 2670, "1440p → 2670");
        }

        /// <summary>基線在一行的下緣上面幾像素：西文與只有數字的行、有中日文的行。</summary>
        static void TextBaseline778()
        {
            foreach (var (name, size, scale, latin, cjk) in new (string, float, float, double, double)[]
            {
                ("1080p 小（7 像素）", 3.5f, S1080, 1, 1.7),
                ("1080p 中（9 像素）", 4.5f, S1080, 2, 1.7),
                ("1080p 大（12 像素）", 6f, S1080, 2, 2),
                ("1080p 特大（16 像素）", 8f, S1080, 3, 3),
                ("1440p 小（9.3 像素）", 3.5f, S1440, 2, 1.7),
                ("1440p 中（12 像素）", 4.5f, S1440, 2, 2),
                ("4K 小（14 像素）", 3.5f, S4K, 3, 3),
                ("4K 中（18 像素）", 4.5f, S4K, 3, 3),
                ("900p 中（7.5 像素）", 4.5f, S900, 1, 1.7),
                ("900p 大（10 像素）", 6f, S900, 2, 1.7),
                ("720p 中（6 像素）", 4.5f, S720, 1, 0.7),
                ("剛好 10.5 像素", 5.25f, S1080, 2, 2),
            })
            {
                Check(Px(TextRules.Baseline(size, scale, false), scale, latin), $"基線 {name}：西文 {latin}（實際 {TextRules.Baseline(size, scale, false) * scale}）");
                Check(Px(TextRules.Baseline(size, scale, true), scale, cjk), $"基線 {name}：中日文 {cjk}（實際 {TextRules.Baseline(size, scale, true) * scale}）");
            }
            // 每一行照自己的字認，不看語言
            Check(TextRules.HasCjk("電力 41%") && TextRules.HasCjk("側") && TextRules.HasCjk("ゴールド") && TextRules.HasCjk("Tank 水槽"), "有中日文的行");
            Check(!TextRules.HasCjk("41kJ") && !TextRules.HasCjk("98.5%") && !TextRules.HasCjk("Приёмник") && !TextRules.HasCjk("+4kJ"), "只有數字、西文、俄文的行不算");
            Check(!TextRules.HasCjk("") && !TextRules.HasCjk(null), "空的、沒有字不算");
            Check(!TextRules.HasCjk("<sprite name=\"credit\">-6") && TextRules.HasCjk("<color=#FF6E64>缺電</color>"), "格式標籤不影響");
        }

        /// <summary>
        /// 照 LabelRenderer.SetRows 的算法疊一個框：每一行的下緣、框的高都是整數像素，相鄰兩行的基線差整數（都是西文時），字不會超出框。
        /// </summary>
        static void TextBox778()
        {
            foreach (float s in TextScales)
                foreach (float size in new[] { 3.5f, 4.5f, 6f, 8f })
                {
                    float pad = TextRules.Pad(size * Rules.PaddingRatio, s), y = pad;
                    for (int i = 0; i < 5; i++)
                    {
                        double bottom = (double)y * s, px = size * s;
                        Check(Math.Abs(bottom - Math.Round(bottom)) < 0.002, $"第 {i} 行的下緣在整數像素（縮放 {s}、字級 {size}）");
                        foreach (bool cjk in new[] { false, true })
                        {
                            double b = (double)(y + TextRules.Baseline(size, s, cjk)) * s, above = b - Math.Floor(b + 0.01);
                            Check(Math.Abs(above) < 0.01 || (cjk && px < 10.5 && Math.Abs(above - 0.7) < 0.01), $"第 {i} 行的基線（縮放 {s}、字級 {size}、中日文 {cjk}）：{b}");
                            // 數字、大寫字母的高約 0.72 字級，漢字約在基線下 0.08～基線上 0.86 字級
                            double top = b + px * (cjk ? 0.86 : 0.73), low = b - px * (cjk ? 0.08 : 0);
                            double rowTop = bottom + (double)TextRules.Snap(size * Rules.LineHeightRatio, s) * s;
                            Check(low > bottom - 1 && top < rowTop + 1, $"字留在自己那一行裡（上下各不超出 1 像素；縮放 {s}、字級 {size}、中日文 {cjk}）");
                        }
                        y += TextRules.Snap(size * Rules.LineHeightRatio, s);
                    }
                }
        }

        /// <summary>
        /// 名稱寬剛好在換行門檻的充能器：64×32 單位、四顆電池、上緣的名稱寬 62.5 單位（一個字 6.25），字都是中。
        /// 1080p 對齊後 127 像素，放得進 128，名稱一行、電池一顆一行；1440p 對齊後 171 像素，超過 170.88，名稱兩行，電池就要改兩顆一行：
        /// 照名稱一行判斷的話，兩個框畫出來共 34.5 單位，比充能器高，名稱會蓋到第一顆電池。
        /// </summary>
        static void TextRecharger778()
        {
            const float size = 4.5f, itemWidth = 64f, itemHeight = 32f;
            float pad = size * Rules.PaddingRatio;
            foreach (var (name, scale, nameRows, batteryRows) in new (string, float, int, int)[] { ("768p", S768, 1, 4), ("1080p", S1080, 1, 4), ("1440p", S1440, 2, 2), ("4K", S4K, 1, 4) })
            {
                var parts = Rules.NameLinesAroundIcons("ABCD EFGHI", itemWidth, TextRules.Pad(pad, scale), 0f, false, t => TextRules.Up(t.Length * 6.25f, scale), out _);
                Eq(parts.Count, nameRows, $"充能器的名稱在門檻上 {name}：名稱 {nameRows} 行");
                var nameLines = new List<Line>();
                foreach (var p in parts) nameLines.Add(new Line(p, LineColor.Name));
                var rows = Rules.PairRechargerRows(RechargerRows(250, 100, 63, 0), size, size, pad, Rules.BoxHeight(nameLines, size, size, pad), itemWidth, itemHeight, t => 30f);
                Eq(rows.Count, batteryRows, $"充能器的名稱在門檻上 {name}：電池 {batteryRows} 行");
                float Drawn(int n) => n * TextRules.Snap(size * Rules.LineHeightRatio, scale) + 2f * TextRules.Pad(pad, scale);
                Check(Drawn(nameRows) + Drawn(batteryRows) <= itemHeight, $"充能器的名稱在門檻上 {name}：畫出來兩個框不重疊");
                if (nameRows == 2) Check(Drawn(nameRows) + Drawn(4) > itemHeight, $"充能器的名稱在門檻上 {name}：照舊一顆一行就會疊到");
            }
        }

        /// <summary>加多粗（_FaceDilate 的百分之幾）。</summary>
        static void TextThickness779()
        {
            Eq(TextRules.FullThickness, 12, "加滿是 0.12");
            foreach (var (name, size, scale, want) in new (string, float, float, int)[]
            {
                ("1080p 小（7 像素）", 3.5f, S1080, 12), ("1080p 中（9 像素）", 4.5f, S1080, 12), ("1080p 大（12 像素）", 6f, S1080, 8), ("1080p 特大（16 像素）", 8f, S1080, 3),
                ("1440p 中（12 像素）", 4.5f, S1440, 8), ("1440p 大（16 像素）", 6f, S1440, 3), ("4K 小（14 像素）", 3.5f, S4K, 5), ("4K 中（18 像素）", 4.5f, S4K, 0),
                ("4K 大（24 像素）", 6f, S4K, 0), ("720p 中（6 像素）", 4.5f, S720, 12),
            })
            {
                Eq(TextRules.Thickness(TextWeight.Auto, size, scale), want, $"自動 {name}");
                Eq(TextRules.Thickness(TextWeight.Normal, size, scale), 0, $"一般 {name}：不加");
                Eq(TextRules.Thickness(TextWeight.Bold, size, scale), 12, $"粗 {name}：加滿");
            }
            Eq(TextRules.Thickness(TextWeight.Auto, 4.5f, 0.02f), 0, "不知道字有幾像素（世界座標不是像素）：自動不加");
        }

        /// <summary>設定「文字粗細」：一般頁「文字大小」正下面、三個選項、預設自動、壞值退回預設；9 種語言的字。</summary>
        static void TextSetting779()
        {
            var d = SettingDefs.TextWeight;
            Check(d.IsChoice && d.Key == "TextWeight" && d.Page == SettingPage.General, "文字粗細：下拉、key 定了不改、一般頁");
            Eq(d.Index, SettingDefs.TextSize.Index + 1, "在文字大小正下面");
            Eq(string.Join(",", d.Choices), "Auto,Normal,Bold", "選項存的名稱");
            Eq(d.Default, (int)TextWeight.Auto, "預設自動");
            Check(!SettingDefs.AffectsSnapshot(d), "不影響全店快照（只管字怎麼畫）");
            Check(SettingDeps.IsEnabled(d, _ => 0), "不變灰");
            var problems = new List<string>();
            Eq(SettingValues.Parse(new Dictionary<string, string> { ["TextWeight"] = "Bold" }, problems).Get(d), (int)TextWeight.Bold, "讀 Bold");
            Eq(problems.Count, 0, "不記問題");
            Eq(SettingValues.Parse(new Dictionary<string, string> { ["TextWeight"] = "Heavy" }, problems).Get(d), (int)TextWeight.Auto, "認不得的退回預設");
            Eq(problems.Count, 1, "記一個問題");

            var csvs = AllCsvs();
            string Text(string l, string key) => csvs[l][key].Replace("\\n", "\n");
            foreach (var (key, en, zh, hant) in new (string, string, string, string)[]
            {
                ("cfg_text_weight", "Text weight", "文字粗细", "文字粗細"),
                ("cfg_text_weight_tip",
                    "Whether to thicken the text of info boxes and names.\nAuto = only small text, such as Medium at 1080p; the larger the text, the less it is thickened\nNormal = never\nBold = always",
                    "信息框和名称的字要不要加粗。\n自动＝字小的时候才加粗，例如 1080p 的中字，字越大加得越少\n一般＝不加粗\n粗＝一律加粗",
                    "資訊框和名稱的字要不要加粗。\n自動＝字小的時候才加粗，例如 1080p 的中字，字越大加得越少\n一般＝不加粗\n粗＝一律加粗"),
                ("opt_weight_auto", "Auto", "自动", "自動"),
                ("opt_weight_normal", "Normal", "一般", "一般"),
                ("opt_weight_bold", "Bold", "粗", "粗"),
            })
            {
                Eq(Text("en", key), en, $"en {key} 的定稿");
                Eq(Text("zh", key), zh, $"zh {key} 的定稿");
                Eq(Text("zh-Hant", key), hant, $"zh-Hant {key} 的定稿");
                // 選項的字和英文一樣的語言有好幾個（Auto、Normal），只比名稱與說明有沒有翻
                if (key.StartsWith("cfg_", StringComparison.Ordinal)) CheckTranslated(csvs, key, csvs["en"][key]);
            }
            try
            {
                foreach (var l in AllLangs)
                {
                    var s = LangStrings.For(l);
                    string tip = Text(l, "cfg_text_weight_tip");
                    Eq(d.Label(), csvs[l]["cfg_text_weight"], $"{l} 名稱");
                    Eq(d.Tip(s).Replace("\\n", "\n"), tip, $"{l} 說明就是 csv 的字（沒有佔位符）");
                    var rows = tip.Split('\n');
                    Eq(rows.Length, 4, $"{l} 說明四行（一個選項一行）");
                    for (int i = 0; i < d.ChoiceLabels.Length; i++)
                        Check(rows[i + 1].StartsWith(d.ChoiceLabels[i]() + " = ", StringComparison.Ordinal) || rows[i + 1].StartsWith(d.ChoiceLabels[i]() + "＝", StringComparison.Ordinal),
                            $"{l} 第 {i + 2} 行的開頭是選項「{d.ChoiceLabels[i]()}」");
                    Check(rows[1].Contains(csvs[l]["opt_medium"]) && rows[1].Contains("1080p"), $"{l} 說明裡的大小和「文字大小」的選項同一個字（{csvs[l]["opt_medium"]}）");
                }
            }
            finally
            {
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>碰 Unity 那一半的原始碼：排字、擺框照 TextRules，快取認得縮放與粗細，材質整個字型共用。</summary>
        static void TextSource778()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Code(string raw) => Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", "");
            string Src(string name) => Code(File.ReadAllText(Path.Combine(root, "mod", "src", name)));
            string renderer = Src("LabelRenderer.cs"), materials = Src("TextMaterials.cs"), runner = Src("Runner.cs"), mod = Src("ItemQuickInfoMod.cs");

            string setRows = Body(renderer, "static void SetRows(");
            int plain = setRows.IndexOf("box.PlainHeight = Rules.BoxHeight(rows, style.InfoSize, style.NameSize, pad);", StringComparison.Ordinal);
            int snapPad = setRows.IndexOf("pad = TextRules.Pad(pad, scale);", StringComparison.Ordinal);
            Check(plain > 0 && snapPad > plain, "SetRows：先照沒對齊的內距記框的高（兩顆一行看它），再對齊內距");
            Check(setRows.Contains("width = TextRules.Up(width, scale);") && setRows.Contains("float h = TextRules.Snap(size * Rules.LineHeightRatio, scale);")
                && setRows.Contains("float baseline = y + TextRules.Baseline(size, scale, TextRules.HasCjk(rows[i].Text));")
                && setRows.Contains("box.Rt.sizeDelta = new Vector2(width + 2f * pad, y + pad);"), "SetRows：框寬、行高、基線、框高都照 TextRules");
            int font = setRows.IndexOf("if (t.font != style.Font) t.font = style.Font;", StringComparison.Ordinal);
            int mat = setRows.IndexOf("var mat = TextMaterials.For(style.Font, TextRules.Thickness(style.Weight, size, scale));", StringComparison.Ordinal);
            Check(font > 0 && mat > font && setRows.Contains("if (t.fontSharedMaterial != mat) t.fontSharedMaterial = mat;"), "SetRows：換字型以後才設材質（TMP 換字型會換回字型自己的材質）");
            Check(setRows.Contains("PlaceSex(box, rows[i].Kind == LineKind.Female, size, pad, baseline - size * IconArt.SexBaselineRatio, size * Rules.LineHeightRatio);"),
                "SetRows：♂ ♀ 跟著那一行的基線移");

            string place = Body(renderer, "static void Place(");
            // 1.14.0：左上角時從 pivot (0,1) 換算到框的左下角再對齊，框高本來就是整數像素
            Check(place.Contains("ix = TextRules.Corner(ix, layer.Origin.x, layer.ScaleY);") && place.Contains("ib = TextRules.Corner(iy, layer.Origin.y, layer.ScaleY);")
                && place.Contains("ib = TextRules.Corner(iy - ih, layer.Origin.y, layer.ScaleY);") && place.Contains("label.Info.Rt.localPosition = new Vector3(ix, ib + ih, 0f);"),
                "Place：資訊框的左下角對齊像素（左上角時換算框的左下角）");
            Check(place.Contains("float below = label.Place == NamePlace.Center ? size.y * 0.5f : bottom ? 0f : size.y;")
                && place.Contains("x = TextRules.Corner(x - size.x * 0.5f, layer.Origin.x, layer.ScaleY) + size.x * 0.5f;")
                && place.Contains("y = TextRules.Corner(y - below, layer.Origin.y, layer.ScaleY) + below;"), "Place：名稱框照 pivot 換算左下角再對齊");
            Check(!place.Contains("TransformPoint") && !place.Contains("=>") && Regex.Replace(place, @"new Vector3\(", "").IndexOf("new ", StringComparison.Ordinal) < 0,
                "Place：每幀只算數字，不換算座標、不配置");
            string read = Body(renderer, "static void ReadPixels(Layer layer)");
            Check(read.Contains("CheckScale(layer);") && read.Contains("layer.Origin = layer.Rt.position;"), "ReadPixels：每個圖層讀一次縮放與原點");
            string put = Body(renderer, "internal static bool Put(");
            int first = put.IndexOf("if (layer.Used == 0) ReadPixels(layer);", StringComparison.Ordinal);
            Check(first > 0 && put.IndexOf("layer.Used++;", StringComparison.Ordinal) > first, "Put：這一輪第一次用到圖層時先讀（排字、擺框照現在的縮放）");

            string key = Body(renderer, "static string Key(");
            Check(key.Contains("Append(TextRules.ScaleKey(scale))") && key.Contains("Append((int)style.Weight)"), "資訊框的快取認得縮放與文字粗細");
            string single = Body(renderer, "static void FillSingleName(");
            Check(single.Contains("int scale = TextRules.ScaleKey(layer.ScaleY);") && single.Contains("&& box.NameScale == scale && box.NameWeight == style.Weight;")
                && single.Contains("box.NameScale = scale;") && single.Contains("box.NameWeight = style.Weight;"), "只有名稱的框的快取也認得");
            Check(Regex.IsMatch(renderer, @"Rules\.NameLinesAroundIcons\(text, itemWidth, TextRules\.Pad\(pad, scale\), iconWidth, rewrap,\s*s => TextRules\.Up\(MeasureWidth\(layer, s, font, size\), scale\), out narrowed\);")
                && single.Contains("center ? layer.ScaleY : 0f, out narrowed)"),
                "名稱框的換行用畫出來的內距與字寬（和 Place 閃開圖示時看的框寬一樣）；只有名稱的資訊框不對齊（和名稱＋資訊同一個框時斷的行一樣）");

            Check(materials.Contains("new Material(original)") && !materials.Contains(".fontMaterial") && !renderer.Contains(".fontMaterial"), "材質複製一份、整個字型共用（不用每個字一份的 fontMaterial）");
            Check(materials.Contains("e.Font == font && e.Thickness == thickness)") && materials.Contains("\n            mat.SetFloat(ShaderUtilities.ID_Sharpness, Sharpness);"), "材質照字型、加粗量重用；收銳一律套用（沒有選項）");
            Check(!Regex.IsMatch(materials, @"original\.Set"), "不改遊戲字型自己的材質");
            string disable = Body(mod, "public void OnDisable()");
            Check(disable.IndexOf("TextMaterials.Clear();", StringComparison.Ordinal) > disable.IndexOf("LabelRenderer.Reset();", StringComparison.Ordinal), "mod 停用時先銷毀標籤、再銷毀材質");
            Check(runner.Contains("Settings.TextWeight"), "Runner.Style 每輪讀文字粗細");

            // 專案檔與公開版的清單
            Check(File.ReadAllText(Path.Combine(root, "mod", "verify", "Verify.csproj")).Contains(@"<Compile Include=""..\src\TextRules.cs"" Link=""TextRules.cs"" />"), "離線測試編 TextRules.cs");
            string export = Path.Combine(root, "tools", "export_public.py");
            if (File.Exists(export))
                Check(File.ReadAllText(export).Contains("\"mod/verify/PartText.cs\""), "公開版的清單有 PartText.cs（少了公開版編不過）");
        }
    }
}
