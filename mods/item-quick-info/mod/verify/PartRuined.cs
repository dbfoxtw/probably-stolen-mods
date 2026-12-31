using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 報廢機器與壓塊的新顯示（101-Rev5）：報廢機器哪一處還沒打開（照遊戲 HasUnopenedSection）、一件算不算零件
    /// （照遊戲 GetAutoPartRank ≥ 0）、資訊框的行（未開那行在上、零件那行在最下面、顏色、長短前綴）、壓塊的 n/20（夾 1～20、白字）、
    /// 9 種語言的新字串、「顯示還剩幾個」的說明，和碰 Unity 那一半的原始碼；報廢機器不畫任何狀態圖示、裡面的東西不算進任何箱子。
    /// 預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void PartRuined()
        {
            RuinedTags();
            RuinedSealedStates();
            RuinedPartCounting();
            RuinedLineOrder();
            CompactedLines();
            RuinedWords();
            RuinedSource();
            RuinedNoIcons();
        }

        /// <summary>tag 與格子 identifier 的拼法（遊戲 101-Rev5 RuinedMachineHelper 的常數；mod 不碰那個類別，自己寫字串）。</summary>
        static void RuinedTags()
        {
            Eq(RuinedRules.MachineTag, "RUINED_MACHINE_V2_TAG", "報廢機器的 tag");
            Eq(RuinedRules.PopulatedTag, "RUINED_MACHINE_POPULATED_TAG", "外部生成過的 tag");
            Eq(RuinedRules.RevealedTag, "RUINED_MACHINE_REVEALED_TAG", "內部打開的 tag");
            Eq(RuinedRules.CacheRevealedTag, "RUINED_CACHE_REVEALED_TAG", "暗格打開的 tag");
            Eq(RuinedRules.ComponentTag, "RUINED_COMPONENT_TAG", "零件的 tag");
            Eq(RuinedRules.RemovedTag, "RUINED_REMOVED_TAG", "已拆的 tag");
            Eq(RuinedRules.ReinforcedTag, "RUINED_REINFORCED_PANEL_TAG", "補強填板的 tag");
            Eq(RuinedRules.CardSwiperTag, "RUINED_CARD_SWIPER_TAG", "刷卡器的 tag");
            Eq(RuinedRules.LockStatusTag, "LOCK_STATUS", "刷卡器上鎖的 bool（IsLockedSwiper）");
            Eq(RuinedRules.AccessPanelTag, "RUINED_ACCESS_PANEL_TAG", "檢修蓋板的 tag");
            Eq(RuinedRules.ExternalGridId + "," + RuinedRules.InternalGridId + "," + RuinedRules.CacheGridId, "rm_external_grid,rm_internal_grid,rm_cache_grid",
                "三個格子的 identifier（CreateRuinedMachineWindow）");
        }

        /// <summary>哪一處還沒打開（照 HasUnopenedSection 1255 行的順序；一次最多一處）。</summary>
        static void RuinedSealedStates()
        {
            const bool T = true, F = false;
            // (populated, revealed, cacheRevealed, internalGridFound, accessPanelLeft) → 預期
            var cases = new (bool p, bool r, bool c, bool found, bool panel, RuinedSealed want, string what)[]
            {
                (F, F, F, T, T, RuinedSealed.NeverOpened, "沒有 POPULATED：整台沒打開過"),
                (F, T, T, T, F, RuinedSealed.NeverOpened, "沒有 POPULATED（其他 tag 怎樣都一樣）：整台沒打開過"),
                (T, F, F, T, T, RuinedSealed.InternalSealed, "有 POPULATED、沒有 REVEALED：內部還封著"),
                (T, F, F, F, F, RuinedSealed.InternalSealed, "內部還封著（內部格找不到也一樣，先看 REVEALED）"),
                (T, T, T, T, T, RuinedSealed.None, "有 CACHE_REVEALED：都打開了（不看蓋板）"),
                (T, T, F, F, T, RuinedSealed.None, "內部格找不到（null）：都打開了（遊戲也這樣算）"),
                (T, T, F, T, T, RuinedSealed.CacheSealed, "內部格裡有還沒拆的檢修蓋板：暗格還封著"),
                (T, T, F, T, F, RuinedSealed.None, "內部格裡沒有還沒拆的檢修蓋板（沒有暗格，或蓋板撬掉了）：都打開了"),
            };
            foreach (var x in cases)
                Eq(RuinedRules.SealedOf(x.p, x.r, x.c, x.found, x.panel), x.want, x.what);
        }

        /// <summary>一件算不算還沒拆的零件（照 GetAutoPartRank 1511 行 ≥ 0 的範圍）。</summary>
        static void RuinedPartCounting()
        {
            const bool T = true, F = false;
            // (component, removed, reinforced, cardSwiper, swiperLocked) → 算不算
            var cases = new (bool comp, bool removed, bool reinforced, bool swiper, bool locked, bool want, string what)[]
            {
                (F, F, F, F, F, T, "不是零件（戰利品、模組、電池）：算"),
                (F, T, F, F, F, T, "不是零件、有 REMOVED tag：照樣算（遊戲先看 COMPONENT）"),
                (T, F, F, F, F, T, "一般零件（螺絲、結構板、電線、防拆、夾具、檢修蓋板）：算"),
                (T, T, F, F, F, F, "已拆的零件（撬掉的蓋板留下的框）：不算"),
                (T, F, T, F, F, F, "補強填板（拆不掉）：不算"),
                (T, T, T, F, F, F, "已拆的補強填板：不算"),
                (T, F, F, T, T, T, "上鎖的刷卡器：算（Deconstructor 直接打開它）"),
                (T, F, F, T, F, F, "打開了的刷卡器（留在原地）：不算"),
                (T, T, F, T, T, F, "已拆的刷卡器：不算"),
            };
            foreach (var x in cases)
                Eq(RuinedRules.CountsAsPart(x.comp, x.removed, x.reinforced, x.swiper, x.locked), x.want, x.what);
            // 一台的例子：外部 5 件（螺絲 2、已拆的蓋板框、打開的刷卡器、戰利品 1）→ 3
            int n = new[]
            {
                RuinedRules.CountsAsPart(T, F, F, F, F), RuinedRules.CountsAsPart(T, F, F, F, F), RuinedRules.CountsAsPart(T, T, F, F, F),
                RuinedRules.CountsAsPart(T, F, F, T, F), RuinedRules.CountsAsPart(F, F, F, F, F),
            }.Count(b => b);
            Eq(n, 3, "外部 5 件裡算 3 個（一件算 1 個、不看堆疊數量）");
        }

        /// <summary>資訊框的行：未開那行在上（淡藍、沒有前綴）、零件那行在最下面（白字、有前綴、跟著長短）。</summary>
        static void RuinedLineOrder()
        {
            // 三語、長短前綴
            Eq(Join(RuinedRules.Lines(HantL, RuinedSealed.None, 12)), "零件 12", "繁中長：都打開了只有零件那行");
            Eq(Join(RuinedRules.Lines(Hant, RuinedSealed.None, 12)), "件 12", "繁中短：件 12");
            Eq(Join(RuinedRules.Lines(HansL, RuinedSealed.None, 12)), "零件 12", "簡中長：零件 12");
            Eq(Join(RuinedRules.Lines(Hans, RuinedSealed.None, 12)), "件 12", "簡中短：件 12");
            Eq(Join(RuinedRules.Lines(EnL, RuinedSealed.None, 12)), "Parts 12", "英文長：Parts 12");
            Eq(Join(RuinedRules.Lines(En, RuinedSealed.None, 12)), "P 12", "英文短：P 12");
            Eq(Join(RuinedRules.Lines(HantL, RuinedSealed.InternalSealed, 7)), "內部未開 / 零件 7", "繁中：內部還封著在上、零件在下");
            Eq(Join(RuinedRules.Lines(HantL, RuinedSealed.CacheSealed, 3)), "暗格未開 / 零件 3", "繁中：暗格還封著在上、零件在下");
            Eq(Join(RuinedRules.Lines(HantL, RuinedSealed.NeverOpened, 0)), "未打開", "繁中：整台沒打開過只有一行、不寫零件");
            Eq(Join(RuinedRules.Lines(HantL, RuinedSealed.NeverOpened, 5)), "未打開", "整台沒打開過：給了零件數也不寫");
            Eq(Join(RuinedRules.Lines(HansL, RuinedSealed.InternalSealed, 7)), "内部未开 / 零件 7", "簡中：内部未开");
            Eq(Join(RuinedRules.Lines(HansL, RuinedSealed.CacheSealed, 3)), "暗格未开 / 零件 3", "簡中：暗格未开");
            Eq(Join(RuinedRules.Lines(HansL, RuinedSealed.NeverOpened, 0)), "未打开", "簡中：未打开");
            Eq(Join(RuinedRules.Lines(EnL, RuinedSealed.InternalSealed, 7)), "Internal sealed / Parts 7", "英文：Internal sealed");
            Eq(Join(RuinedRules.Lines(EnL, RuinedSealed.CacheSealed, 3)), "Cache sealed / Parts 3", "英文：Cache sealed");
            Eq(Join(RuinedRules.Lines(EnL, RuinedSealed.NeverOpened, 0)), "Unopened", "英文：Unopened");
            Eq(Join(RuinedRules.Lines(HantL, RuinedSealed.None, 0)), "零件 0", "拆完了照寫零件 0");
            Eq(Join(RuinedRules.Lines(HantL, RuinedSealed.None, -1)), "零件 0", "負數夾在 0");

            // 顏色、前綴、長短
            var two = RuinedRules.Lines(HantL, RuinedSealed.CacheSealed, 12);
            Eq(two.Count, 2, "未開＋零件：兩行");
            var sealedLine = two[0];
            Eq(sealedLine.Color, LineColor.NameBlue, "未開那行淡藍（和特殊模組名稱同一個 NameBlue）");
            Check(!sealedLine.IsName && !sealedLine.IsReason, "未開那行不是名稱行、不是原因行");
            Check(sealedLine.Prefix == null && sealedLine.Short == sealedLine.Text && !sealedLine.Wraps, "未開那行沒有前綴、長短一樣、不換行");
            var parts = two[1];
            Eq(parts.Color, LineColor.White, "零件那行白字");
            Eq(parts.Prefix, "件", "零件那行有前綴（拆兩行時的第一行是短前綴）");
            Eq(parts.Value, "12", "零件那行拆兩行時的第二行是數字");
            Eq(parts.Short, "件 12", "零件那行的短寫法");
            Eq(string.Join(" / ", Rules.Rows(two, LabelForm.Split).Select(l => l.Text)), "暗格未開 / 件 / 12", "拆兩行：只拆零件那行，零件數仍在最下面");
            Eq(string.Join(" / ", Rules.Rows(two, LabelForm.Short).Select(l => l.Text)), "暗格未開 / 件 12", "換短：只換零件那行");
            Eq(RuinedRules.Lines(HantL, RuinedSealed.NeverOpened, 0)[0].Color, LineColor.NameBlue, "未打開也是淡藍");

            // 和熱度、名稱、耐久這些通用行接起來：熱度插在最上面（名稱下面），零件那行以外的通用行（耐久、使用次數…）照舊接在最後
            var heatOnly = new ItemExtras { Stolen = true, Heat = 45 };
            Eq(Join(Rules.WithExtras(RuinedRules.Lines(HantL, RuinedSealed.InternalSealed, 7), HantL, heatOnly, All)), "熱度 45% / 內部未開 / 零件 7",
                "贓物的報廢機器：熱度在最上面、零件那行仍在最下面");
            Eq(Join(Rules.WithName("A", true, RuinedRules.Lines(HantL, RuinedSealed.CacheSealed, 3))), "A / 暗格未開 / 零件 3", "取過名：名稱在最上面");
            Eq(Join(Rules.WithExtras(Rules.WithName("A", true, RuinedRules.Lines(HantL, RuinedSealed.None, 3)), HantL, heatOnly, All)), "A / 熱度 45% / 零件 3",
                "取過名的贓物：名稱、熱度、零件");
        }

        /// <summary>壓塊：六種 identifier、件數夾 1～20、`12/20` 白字、沒有前綴；熔爐的件數共用同一個夾法。</summary>
        static void CompactedLines()
        {
            foreach (var id in new[] { "compacted_scrap_metal", "compacted_junk", "common_electronic_tray", "screw_box", "wire_spool", "filament_spool" })
                Check(MachineLogic.IsCompactedId(id), $"{id} 是壓塊（MaterialCompactorHelper.KINDS）");
            foreach (var id in new[] { "scrap_metal", "junk", "common_electronic", "nuts_metal", "wire", "printer_plastic", "fillament_spool", "scrap_compactor", "", null })
                Check(!MachineLogic.IsCompactedId(id), $"{id ?? "null"} 不是壓塊");
            // 和熔爐那張表一樣：材料的壓縮品都是壓塊
            foreach (var m in new[] { "scrap_metal", "junk", "common_electronic", "wire", "nuts_metal", "printer_plastic" })
                Check(MachineLogic.IsCompactedId(MachineLogic.CompactedIdOf(m)), $"{m} 的壓縮品在壓塊的六種裡");
            var cases = new (int raw, string text)[] { (12, "12/20"), (1, "1/20"), (20, "20/20"), (0, "1/20"), (-5, "1/20"), (21, "20/20"), (999, "20/20") };
            foreach (var (raw, text) in cases)
            {
                var l = Rules.CompactedLine(raw);
                Eq(l.Text, text, $"壓塊 tag {raw}：{text}（照 GetCount 夾在 1～20）");
                Eq(l.Color, LineColor.White, $"壓塊 tag {raw}：一律白字");
                Check(l.Prefix == null && l.Short == l.Text && !l.Wraps, $"壓塊 tag {raw}：沒有前綴、長短一樣、不換行");
            }
            Eq(MachineLogic.CompactedCount(0), 1, "CompactedCount：0 夾在 1");
            Eq(MachineLogic.CompactedCount(25), 20, "CompactedCount：25 夾在 20");
            Eq(MachineLogic.CompactedCount(7), 7, "CompactedCount：7 不變");
            Eq(Rules.ChooseForm(new List<Line> { Rules.CompactedLine(12) }, 1f, s => s.Length), LabelForm.Normal, "12/20 放不下也不換短、不拆");
        }

        /// <summary>9 種語言的新字串：有字、取得到、另外 6 種翻好了；零件的長短前綴不一樣。</summary>
        static void RuinedWords()
        {
            var langs = new[] { "en", "zh", "zh-Hant", "ru", "de", "ja", "fr", "es", "pl" };
            var keys = new[] { "info_prefix_parts_short", "info_prefix_parts_long", "info_ruined_unopened", "info_ruined_internal_sealed", "info_ruined_cache_sealed", "cfg_items_left_tip" };
            var csvs = langs.ToDictionary(l => l, l => ReadCsv(Path.Combine(Loc.LocalizationDir, l + ".csv")));
            foreach (var key in keys)
            {
                foreach (var l in langs)
                    Check(csvs[l].TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v), $"{l}.csv 有 {key}");
                CheckTranslated(csvs, key, csvs["en"][key]);
            }
            var want = new Dictionary<string, (string ps, string pl, string unopened, string internalSealed, string cacheSealed)>
            {
                ["en"] = ("P", "Parts", "Unopened", "Internal sealed", "Cache sealed"),
                ["zh"] = ("件", "零件", "未打开", "内部未开", "暗格未开"),
                ["zh-Hant"] = ("件", "零件", "未打開", "內部未開", "暗格未開"),
            };
            foreach (var (l, w) in want)
            {
                Eq(csvs[l]["info_prefix_parts_short"], w.ps, $"{l} 零件的短前綴");
                Eq(csvs[l]["info_prefix_parts_long"], w.pl, $"{l} 零件的長前綴");
                Eq(csvs[l]["info_ruined_unopened"], w.unopened, $"{l} 未打開");
                Eq(csvs[l]["info_ruined_internal_sealed"], w.internalSealed, $"{l} 內部未開");
                Eq(csvs[l]["info_ruined_cache_sealed"], w.cacheSealed, $"{l} 暗格未開");
            }
            foreach (var l in langs)
            {
                var s = LangStrings.For(l);
                Check(s.Parts != s.Short.Parts, $"{l} 零件的長短前綴不一樣（{s.Parts}／{s.Short.Parts}）");
                Check(s.Short.Parts.Length <= 2, $"{l} 零件的短前綴是一個字母或一個字：{s.Short.Parts}");
                foreach (var (sealedPart, what) in new[] { (RuinedSealed.NeverOpened, "未打開"), (RuinedSealed.InternalSealed, "內部未開"), (RuinedSealed.CacheSealed, "暗格未開") })
                {
                    string t = RuinedRules.SealedText(s, sealedPart);
                    Check(!string.IsNullOrWhiteSpace(t) && !t.StartsWith("info_", StringComparison.Ordinal), $"{l} {what}取得到字：{t}");
                    Eq(RuinedRules.SealedText(s.Short, sealedPart), t, $"{l} {what}：長短一樣");
                }
                Check(RuinedRules.SealedText(s, RuinedSealed.None) == null, $"{l} 都打開了：沒有未開那行");
                var tip = SettingDefs.ShowItemsLeft.Tip(s);
                Check(tip.Contains("5/9") && tip.Contains("12/20") && !tip.Contains('{'), $"{l} 還剩幾個的說明：5/9 與 12/20 兩個例子、沒有佔位符");
            }
            LangStrings.For(Lang.En);
        }

        /// <summary>碰 Unity 那一半（ItemReader）只讀原始碼查：開關、分流的位置、讀法（字串、不叫 101 才有的類別）、每格只讀一次 childItems。</summary>
        static void RuinedSource()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string reader = File.ReadAllText(Path.Combine(root, "mod", "src", "ItemReader.cs"));
            string code = Regex.Replace(Regex.Replace(reader, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", "");
            string body = Body(code, "static List<Line> ReadBody(");
            int pills = body.IndexOf("else if (SmallContainers.IsCounted(item.identifier))", StringComparison.Ordinal);
            int ruined = body.IndexOf("else if (item.IsTag(RuinedRules.MachineTag))", StringComparison.Ordinal);
            int packed = body.IndexOf("else if (MachineLogic.IsCompactedId(item.identifier) && item.IsTag(MachineLogic.CompactedTag))", StringComparison.Ordinal);
            int other = body.IndexOf("var other = OtherKindOf(item);", StringComparison.Ordinal);
            Check(pills > 0 && ruined > pills && packed > ruined && other > packed, "ReadBody：報廢機器、壓塊接在藥瓶後面、非機器的圖示前面");
            Check(body.Contains("if (ctx.D.RuinedStatus) body = ReadRuined(item, ctx.S);") && !body.Contains("if (ctx.D.ItemsLeft) body = ReadRuined("),
                "報廢機器：跟著「顯示報廢機器狀態」（不跟「顯示還剩幾個」），關著不讀");
            Check(body.Contains("if (ctx.D.ItemsLeft) body = OneLine(Rules.CompactedLine(TagInt(item, MachineLogic.CompactedCountTag)));"), "壓塊：跟著「顯示還剩幾個」，件數用 TagInt 讀");
            Check(body.Contains("if (w == null && kind == NameKind.Container && !IsRuinedMachine(item)) status = WithBox(item, status, ctx);"),
                "報廢機器：不畫箱子上的圖示（名稱照「顯示箱子名稱」，分類不變）");
            string read = Body(code, "static List<Line> ReadRuined(");
            Check(read.Contains("if (populated)") && read.Contains("RuinedRules.SealedOf(populated, revealed, cacheRevealed, internalFound, panelLeft)")
                && read.Contains("if (revealed) parts += CountRuinedParts(inner, out panelLeft, ref cards);") && read.Contains("if (cacheRevealed) parts += CountRuinedParts(cache, out _, ref cards);"),
                "ReadRuined：沒打開過不找格子；內部要 REVEALED、暗格要 CACHE_REVEALED 才數；內部格同一圈看蓋板");
            Check(read.Contains("finally { _ruinedStorage.Clear(); }"), "ReadRuined：用完清掉收格子的清單（不留遊戲物件的參照）");
            // 只讀審查（2026-12-12）提的：這兩個判斷沒有純函式的真值表，改寫時漏了會顯示錯（例如漏了 !removed，撬掉暗格蓋板留下的框讓「暗格未開」一直在），照原文擋住
            Check(read.Contains("internalFound = inner != null;"), "ReadRuined：內部格找不到照遊戲算都打開了（internalFound 照實傳）");
            string countPanel = Body(code, "static int CountRuinedParts(");
            Check(countPanel.Contains("if (!removed && child.IsTag(RuinedRules.AccessPanelTag)) accessPanelLeft = true;"),
                "CountRuinedParts：還沒拆的檢修蓋板才算封住暗格（撬掉留下的框不算，照遊戲 HasUnopenedSection）");
            Check(!read.Contains("childItems"), "ReadRuined 自己不讀 childItems（都經過 CountRuinedParts）");
            string count = Body(code, "static int CountRuinedParts(");
            Eq(Regex.Matches(count, @"\.childItems\b").Count, 1, "CountRuinedParts：每格只讀一次 childItems");
            Check(count.Contains("child.ReadTagBool(RuinedRules.LockStatusTag)") && count.Contains("bool locked = swiper &&") && !count.Contains("GetTagReadonly"),
                "刷卡器上鎖照 IsLockedSwiper 讀 LOCK_STATUS 的 bool（ReadTagBool，不複製 TagState），只對還沒拆的刷卡器讀");
            string find = Body(code, "static void FindRuinedGrids(");
            Check(find.Contains("window.childElement is MachineryPanelRow row") && find.Contains("panel.CollectStorage(_ruinedStorage);")
                && !find.Contains("FindAllChildrenType") && !find.Contains(".children") && !Regex.IsMatch(find, @"foreach\s*\(\s*var \w+ in panels\)"),
                "FindRuinedGrids：走機器視窗的面板收進重用的清單，不走整棵子樹、不叫會配置的 children、不 foreach 介面");
            foreach (var t in new[] { "RuinedMachineHelper", "MaterialCompactorHelper" })
                foreach (var f in Directory.GetFiles(Path.Combine(root, "mod", "src"), "*.cs"))
                {
                    string c = Regex.Replace(Regex.Replace(Regex.Replace(File.ReadAllText(f), @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", ""), @"""(?:[^""\\\n]|\\.)*""", @"""""");
                    Check(!Regex.IsMatch(c, $@"\b{t}\b"), $"{Path.GetFileName(f)}：程式不碰 {t}");
                }
        }

        /// <summary>
        /// 報廢機器不畫任何狀態圖示、裡面的東西不算進任何箱子：碰 Unity 那一半只讀原始碼查。
        /// 完整資訊（ReadBody）、常駐的圖示（ReadStatus）兩條路都不叫 WithBox／BoxStatus；全店快照（StoreScan.BuildBoxParts）的機器、反應爐、其他物品三段
        /// 都在記到箱子前跳過直接裝著它的報廢機器（不往外算一層）；全店核對重新算的那份走同一個 BuildBoxParts；判斷照 RUINED_MACHINE_V2_TAG。
        /// 機器、動物兩邊的換算本來就在 WithBox／BoxStatus 裡，不叫就兩邊都沒有。裡面的物品自己的圖示照舊（它們自己走 OtherStatus／MachineRules）。
        /// </summary>
        static void RuinedNoIcons()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Code(string raw) => Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", "");
            string reader = Code(File.ReadAllText(Path.Combine(root, "mod", "src", "ItemReader.cs")));
            Check(reader.Contains("internal static bool IsRuinedMachine(GameItem item) => item.IsTag(RuinedRules.MachineTag);"), "IsRuinedMachine：照 RUINED_MACHINE_V2_TAG（IsTag，不配置）");
            string body = Body(reader, "static List<Line> ReadBody(");
            Eq(Regex.Matches(body, @"WithBox\(").Count, 1, "ReadBody：只有一處叫 WithBox");
            Check(body.Contains("&& !IsRuinedMachine(item)) status = WithBox(item, status, ctx);"), "ReadBody：報廢機器不叫 WithBox（箱子上的機器、動物兩邊都不算）");
            int ruinedBranch = body.IndexOf("else if (item.IsTag(RuinedRules.MachineTag))", StringComparison.Ordinal);
            int nextBranch = body.IndexOf("else if (MachineLogic.IsCompactedId(", ruinedBranch, StringComparison.Ordinal);
            Check(ruinedBranch > 0 && nextBranch > ruinedBranch && !body.Substring(ruinedBranch, nextBranch - ruinedBranch).Contains("status"),
                "ReadBody：報廢機器那支不設狀態圖示");
            string readStatus = Body(reader, "internal static ItemStatus ReadStatus(");
            Check(readStatus.Contains("if (item.contentWindow != null) return IsRuinedMachine(item) ? default : BoxStatus(item, ctx);"), "ReadStatus：報廢機器回空的（常駐那條路）");
            Eq(Regex.Matches(readStatus, @"BoxStatus\(").Count, 1, "ReadStatus：只有一處叫 BoxStatus");
            // 全店快照：三段都擋
            string scan = Code(File.ReadAllText(Path.Combine(root, "mod", "src", "StoreScan.cs")));
            string boxParts = Body(scan, "void BuildBoxParts(bool perf, long t, ref long statusTicks, ref long boxTicks)");
            const string guard = "if (box == null || ItemReader.IsMachine(box) || ItemReader.IsRuinedMachine(box)) continue;";
            Eq(Regex.Matches(boxParts, Regex.Escape(guard)).Count, 3, "BuildBoxParts：機器、反應爐、其他物品三段都跳過直接裝著它的報廢機器");
            Eq(Regex.Matches(boxParts, @"var box = ctx\.ParentOf\(item\.parentInventory\);").Count, 3, "BuildBoxParts：三段都只找直接那一層（不往外算一層）");
            // 第 4 處是箱子裡的動物籠整份往外算：籠子是在其他物品那段擋過以後才記進清單的，箱子不會是機器或報廢機器
            Eq(Regex.Matches(boxParts, @"_boxes\[box\] = sum;").Count, 4, "BuildBoxParts：記到箱子的只有這三處與箱子裡的動物籠（都在擋的後面）");
            int cageList = boxParts.IndexOf("(cages ??= new List<(GameItem, GameItem, ItemStatus)>()).Add((item, box, st));", StringComparison.Ordinal);
            Check(cageList > boxParts.LastIndexOf(guard, StringComparison.Ordinal) && boxParts.IndexOf("if (sum.AddCage(own, inner)) _boxes[box] = sum;", StringComparison.Ordinal) > cageList,
                "BuildBoxParts：籠子先擋報廢機器再記進清單");
            foreach (Match m in Regex.Matches(boxParts, @"_boxes\[box\] = sum;"))
            {
                // 動物籠那一處上面另外比過：擋在記進清單之前
                if (boxParts.Substring(0, m.Index).EndsWith("if (sum.AddCage(own, inner)) ", StringComparison.Ordinal)) continue;
                int g = boxParts.LastIndexOf(guard, m.Index, StringComparison.Ordinal);
                int prev = boxParts.LastIndexOf("_boxes[box] = sum;", m.Index - 1, StringComparison.Ordinal);
                Check(g > prev, "BuildBoxParts：每一處記到箱子前都先擋報廢機器");
            }
            // 全店核對與 RefreshBoxes 走同一個 BuildBoxParts
            Check(scan.Contains("BuildBoxParts(perf, t, ref UpStatusTicks, ref UpBoxTicks);") && scan.Contains("if (boxes) s.BuildBoxParts(perf, t, ref s.StatusTicks, ref s.BoxTicks);"),
                "建快照、箱子每 2 秒的更新都走同一個 BuildBoxParts（全店核對重新建一份，結果一致）");
        }
    }
}
