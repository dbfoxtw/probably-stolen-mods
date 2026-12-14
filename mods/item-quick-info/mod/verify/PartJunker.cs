using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 廢料客相關的第一段（567 取代 551）：報廢機器的卡名與「顯示報廢機器狀態」、三種壓塊機的內容、
    /// 渦輪增壓器就緒圖示改成三選一（含 settings.json 舊的 true／false 的搬法）。預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void PartJunker()
        {
            RuinedCardPick();
            RuinedCardLines();
            RuinedCardWords();
            RuinedStatusSetting();
            CompactorLinesTest();
            CompactorWords();
            TurboModeBoxes();
            TurboModeSetting();
            TurboModeWords();
            JunkerSource();
        }

        static readonly string[] AllLangs = { "en", "zh", "zh-Hant", "ru", "de", "ja", "fr", "es", "pl" };

        static Dictionary<string, Dictionary<string, string>> AllCsvs() =>
            AllLangs.ToDictionary(l => l, l => ReadCsv(Path.Combine(Loc.LocalizationDir, l + ".csv")));

        /// <summary>LOCK_ID → 哪張卡（遊戲 GetKeycardName 的七種，其他是通用的鑰匙卡）。</summary>
        static void RuinedCardPick()
        {
            Eq(RuinedRules.LockIdTag, "LOCK_ID", "刷卡器要哪張卡的字串 tag（LockHelper.LOCK_ID）");
            var cases = new (string id, RuinedCard want)[]
            {
                ("LOCK_ID_SER", RuinedCard.Ser), ("LOCK_ID_ENG", RuinedCard.Eng), ("LOCK_ID_MED", RuinedCard.Med), ("LOCK_ID_SEC", RuinedCard.Sec),
                ("LOCK_ID_COMMAND", RuinedCard.Cmd), ("LOCK_ID_SCI", RuinedCard.Rsc), ("LOCK_ID_SUP", RuinedCard.Sup),
                ("", RuinedCard.Generic), (null, RuinedCard.Generic), ("LOCK_ID_CMD", RuinedCard.Generic), ("lock_id_ser", RuinedCard.Generic), ("OTHER_MOD_LOCK", RuinedCard.Generic),
            };
            foreach (var (id, want) in cases) Eq(RuinedRules.CardOf(id), want, $"LOCK_ID {id ?? "null"} → {want}");
            int m = RuinedRules.AddCard(0, RuinedCard.Eng);
            Eq(RuinedRules.AddCard(m, RuinedCard.Eng), m, "同一種卡加兩次不變（不重複）");
            Eq(RuinedRules.AddCard(m, RuinedCard.Ser), m | 1, "不同的卡各記一個位元");
            Eq(Enum.GetNames(typeof(RuinedCard)).Length, 8, "卡的種類：七種＋認不得的");
        }

        /// <summary>行序：未開、卡名（淡藍、每種一行、照固定順序）、零件（最下面）。</summary>
        static void RuinedCardLines()
        {
            int eng = RuinedRules.AddCard(0, RuinedCard.Eng);
            Eq(Join(RuinedRules.Lines(HantL, RuinedSealed.CacheSealed, 3, eng)), "暗格未開 / 工程卡 / 零件 3", "繁中：暗格未開、卡名、零件（由上往下）");
            Eq(Join(RuinedRules.Lines(HansL, RuinedSealed.CacheSealed, 3, eng)), "暗格未开 / 工程卡 / 零件 3", "簡中：暗格未开、工程卡、零件");
            Eq(Join(RuinedRules.Lines(EnL, RuinedSealed.CacheSealed, 3, eng)), "Cache sealed / ENG Card / Parts 3", "英文：Cache sealed、ENG Card、Parts");
            Eq(Join(RuinedRules.Lines(HantL, RuinedSealed.None, 5, eng)), "工程卡 / 零件 5", "都打開了（手做的版面可能這樣）：卡名照寫，零件在最下面");
            Eq(Join(RuinedRules.Lines(HantL, RuinedSealed.InternalSealed, 4, RuinedRules.AddCard(0, RuinedCard.Med))), "內部未開 / 醫療卡 / 零件 4", "內部未開時外部的刷卡器也寫");
            Eq(Join(RuinedRules.Lines(HantL, RuinedSealed.NeverOpened, 0, eng)), "未打開", "整台沒打開過：只有未打開（不寫卡名、不寫零件）");
            Eq(Join(RuinedRules.Lines(HantL, RuinedSealed.CacheSealed, 3, 0)), "暗格未開 / 零件 3", "沒有上鎖的刷卡器：沒有卡名那行");
            Eq(Join(RuinedRules.Lines(HantL, RuinedSealed.CacheSealed, 3)), "暗格未開 / 零件 3", "不給卡名（舊的叫法）一樣");
            // 好幾種：照 RuinedCard 的順序，不照加進去的先後
            int several = RuinedRules.AddCard(RuinedRules.AddCard(RuinedRules.AddCard(0, RuinedCard.Generic), RuinedCard.Cmd), RuinedCard.Ser);
            Eq(Join(RuinedRules.Lines(HantL, RuinedSealed.CacheSealed, 9, several)), "暗格未開 / 服務卡 / 指揮卡 / 鑰匙卡 / 零件 9", "好幾種卡：照固定順序各一行，認不得的在最後");
            int all = 0;
            foreach (RuinedCard c in Enum.GetValues(typeof(RuinedCard))) all = RuinedRules.AddCard(all, c);
            Eq(Join(RuinedRules.Lines(HantL, RuinedSealed.None, 1, all)), "服務卡 / 工程卡 / 醫療卡 / 治安卡 / 指揮卡 / 研發卡 / 補給卡 / 鑰匙卡 / 零件 1", "八種都有：照 RuinedCard 的順序");
            Eq(Join(RuinedRules.Lines(EnL, RuinedSealed.None, 1, all)), "SER Card / ENG Card / MED Card / SEC Card / CMD Card / RSC Card / SUP Card / Keycard / Parts 1", "英文八種");
            Eq(Join(RuinedRules.Lines(HansL, RuinedSealed.None, 1, all)), "服务卡 / 工程卡 / 医疗卡 / 治安卡 / 指挥卡 / 研发卡 / 补给卡 / 钥匙卡 / 零件 1", "簡中八種");

            var lines = RuinedRules.Lines(HantL, RuinedSealed.CacheSealed, 12, eng);
            Eq(lines.Count, 3, "未開＋卡名＋零件：三行");
            var card = lines[1];
            Eq(card.Color, LineColor.NameBlue, "卡名淡藍（和暗格未開同色）");
            Check(!card.IsName && !card.IsReason, "卡名不是名稱行、不是原因行");
            Check(card.Prefix == null && card.Short == card.Text && !card.Wraps, "卡名沒有前綴、長短一樣、不換行");
            Eq(lines[2].Color, LineColor.White, "零件那行照舊白字");
            Eq(string.Join(" / ", Rules.Rows(lines, LabelForm.Split).Select(l => l.Text)), "暗格未開 / 工程卡 / 件 / 12", "拆兩行：只拆零件那行，零件數仍在最下面");
            Eq(string.Join(" / ", Rules.Rows(lines, LabelForm.Short).Select(l => l.Text)), "暗格未開 / 工程卡 / 件 12", "換短：只換零件那行，卡名不變");
            var heat = new ItemExtras { Stolen = true, Heat = 45 };
            Eq(Join(Rules.WithExtras(Rules.WithName("A", true, lines), HantL, heat, All)), "A / 熱度 45% / 暗格未開 / 工程卡 / 零件 12", "取過名的贓物：名稱、熱度、未開、卡名、零件");
        }

        /// <summary>卡名的字：9 種語言都有、取得到；en、zh、zh-Hant 照定稿；另外 6 種的縮寫照卡面、翻好了。</summary>
        static void RuinedCardWords()
        {
            var csvs = AllCsvs();
            var keys = new[] { "ser", "eng", "med", "sec", "cmd", "rsc", "sup", "generic" }.Select(k => "info_ruined_card_" + k).ToArray();
            var want = new Dictionary<string, string[]>
            {
                ["en"] = new[] { "SER Card", "ENG Card", "MED Card", "SEC Card", "CMD Card", "RSC Card", "SUP Card", "Keycard" },
                ["zh"] = new[] { "服务卡", "工程卡", "医疗卡", "治安卡", "指挥卡", "研发卡", "补给卡", "钥匙卡" },
                ["zh-Hant"] = new[] { "服務卡", "工程卡", "醫療卡", "治安卡", "指揮卡", "研發卡", "補給卡", "鑰匙卡" },
            };
            var abbr = new[] { "SER", "ENG", "MED", "SEC", "CMD", "RSC", "SUP" };
            for (int i = 0; i < keys.Length; i++)
            {
                foreach (var l in AllLangs)
                    Check(csvs[l].TryGetValue(keys[i], out var v) && !string.IsNullOrWhiteSpace(v), $"{l}.csv 有 {keys[i]}");
                CheckTranslated(csvs, keys[i], csvs["en"][keys[i]]);
                foreach (var (l, w) in want) Eq(csvs[l][keys[i]], w[i], $"{l} {keys[i]} 的定稿");
                if (i < abbr.Length)
                    foreach (var l in Translated6.Concat(new[] { "en" }))
                        Check(csvs[l][keys[i]].Contains(abbr[i]), $"{l} {keys[i]} 用卡面的縮寫 {abbr[i]}：{csvs[l][keys[i]]}");
            }
            foreach (var l in AllLangs)
            {
                var s = LangStrings.For(l);
                Eq(s.RuinedCards.Length, 8, $"{l} 卡名八個");
                foreach (RuinedCard c in Enum.GetValues(typeof(RuinedCard)))
                {
                    string t = RuinedRules.CardText(s, c);
                    Check(!string.IsNullOrWhiteSpace(t) && !t.StartsWith("info_", StringComparison.Ordinal), $"{l} {c} 取得到字：{t}");
                    Eq(RuinedRules.CardText(s.Short, c), t, $"{l} {c}：長短一樣");
                }
                Eq(s.RuinedCards.Distinct().Count(), 8, $"{l} 八個卡名都不一樣");
            }
            LangStrings.For(Lang.En);
        }

        /// <summary>新開關「顯示報廢機器狀態」：位置、預設、讀寫、恢復、不影響快照、字。</summary>
        static void RuinedStatusSetting()
        {
            var d = SettingDefs.ShowRuinedMachineStatus;
            Check(d.IsToggle && d.Default == 1 && d.Page == SettingPage.Items && d.Key == "ShowRuinedMachineStatus", "顯示報廢機器狀態：開關、預設開、物品頁、key 定了不改");
            Eq(d.Index, SettingDefs.ShowItemsLeft.Index + 1, "在「顯示還剩幾個」正下面");
            Check(!SettingDefs.AffectsSnapshot(d), "不影響全店快照（只管資訊框的行）");
            Check(!SettingDeps.IconDependents.Contains(d) && SettingDeps.IsEnabled(d, _ => 0), "不跟任何設定變灰");
            Check(new Display().RuinedStatus && !Display.AllOff().RuinedStatus, "Display 預設開、全關的一份關");
            var problems = new List<string>();
            var v = SettingValues.Parse(new Dictionary<string, string> { ["ShowItemsLeft"] = "false" }, problems);
            Check(v.On(d) && problems.Count == 0, "舊的 settings.json 沒有這個 key：用預設（開）、不記 log，不照「顯示還剩幾個」");
            v = SettingValues.Parse(new Dictionary<string, string> { ["ShowRuinedMachineStatus"] = " False " }, problems);
            Check(!v.On(d) && problems.Count == 0, "寫 false 讀得回來");
            Eq(v.Entries().First(e => e.key == d.Key).name, "false", "寫出去是 false");
            v = SettingValues.Parse(new Dictionary<string, string> { ["ShowRuinedMachineStatus"] = "maybe" }, problems);
            Check(v.On(d) && problems.Contains("ShowRuinedMachineStatus＝maybe"), "讀不懂：退回預設（開）並記一行");
            v.Set(d, 0);
            v.ResetPage(SettingPage.Items);
            Check(v.On(d), "恢復物品頁的預設：回到開");

            var csvs = AllCsvs();
            var finals = new (string key, string en, string zh, string hant)[]
            {
                ("cfg_ruined_machine_status", "Show Ruined Machine status", "显示报废机器状态", "顯示報廢機器狀態"),
                ("cfg_ruined_machine_status_tip", "Show which section of a Ruined Machine is still sealed, which keycard opens a locked cache, and how many parts are left.",
                    "在报废机器上显示哪一处还没打开、锁住暗格的刷卡器要哪张卡，以及还有几个零件没拆。", "在報廢機器上顯示哪一處還沒打開、鎖住暗格的刷卡器要哪張卡，以及還有幾個零件沒拆。"),
            };
            foreach (var (key, e, z, h) in finals)
            {
                Eq(csvs["en"].TryGetValue(key, out var ve) ? ve : null, e, $"en {key} 的定稿");
                Eq(csvs["zh"].TryGetValue(key, out var vz) ? vz : null, z, $"zh {key} 的定稿");
                Eq(csvs["zh-Hant"].TryGetValue(key, out var vh) ? vh : null, h, $"zh-Hant {key} 的定稿");
                CheckTranslated(csvs, key, e);
            }
            foreach (var l in AllLangs)
            {
                var s = LangStrings.For(l);
                Check(!d.Label().StartsWith("cfg_", StringComparison.Ordinal) && !d.Tip(s).StartsWith("cfg_", StringComparison.Ordinal) && !d.Tip(s).Contains('{'),
                    $"{l} 顯示報廢機器狀態的名稱與說明取得到");
                var left = SettingDefs.ShowItemsLeft.Tip(s);
                // 決定 563：「顯示還剩幾個」的說明不再提報廢機器，例子多一個壓塊機那行（各語言的短名 25/40，和資訊框畫的字一樣）
                string example = CompactorRules.Lines(s, new[] { 25, 0, 0, 0, 0, 0 }, new[] { 2, 0, 0, 0, 0, 0 }, new int[6], false)[0].Text;
                Check(left.Contains(example), $"{l} 還剩幾個的說明：壓塊機的例子和資訊框一樣（{example}）");
            }
            LangStrings.For(Lang.En);
        }

        /// <summary>壓塊機：認壓塊機、壓塊是哪種材料、同一種合併、固定順序、空的灰字、只有散裝的。</summary>
        static void CompactorLinesTest()
        {
            Eq(CompactorRules.ToolTag, "MATERIAL_COMPACTOR_TOOL_TAG", "壓塊機的 tag（MaterialCompactorHelper.TOOL_TAG）");
            foreach (var id in new[] { "scrap_compactor", "parts_organizer", "wire_spooler" }) Check(CompactorRules.IsToolId(id), $"{id} 是壓塊機（TOOL_IDS）");
            foreach (var id in new[] { "part_organizer", "compacted_scrap_metal", "recycler", "", null }) Check(!CompactorRules.IsToolId(id), $"{id ?? "null"} 不是壓塊機");
            var mats = new (string id, CompactorMaterial m)[]
            {
                ("compacted_scrap_metal", CompactorMaterial.Scrap), ("compacted_junk", CompactorMaterial.Junk), ("common_electronic_tray", CompactorMaterial.Electronic),
                ("screw_box", CompactorMaterial.Screws), ("wire_spool", CompactorMaterial.Wire), ("filament_spool", CompactorMaterial.Filament),
            };
            foreach (var (id, m) in mats)
            {
                Eq(CompactorRules.MaterialOf(id), (int)m, $"{id} → {m}");
                Check(MachineLogic.IsCompactedId(id), $"{id} 也是熔爐那張表的壓塊（同一組）");
            }
            foreach (var id in new[] { "scrap_metal", "junk", "fillament_spool", "", null }) Eq(CompactorRules.MaterialOf(id), -1, $"{id ?? "null"} 不是壓塊（散裝的材料、圖名）");
            Eq(CompactorRules.MaterialCount, 6, "六種材料");

            List<Line> L(Strings s, int[] u, int[] b, bool other = false, int[] loose = null) => CompactorRules.Lines(s, u, b, loose ?? new int[6], other);
            int[] Z() => new int[6];
            Eq(Join(L(HantL, new[] { 5, 0, 0, 0, 0, 0 }, new[] { 1, 0, 0, 0, 0, 0 })), "廢金屬 5/20", "一塊：廢金屬 5/20");
            Eq(Join(L(HantL, new[] { 25, 0, 0, 0, 0, 0 }, new[] { 2, 0, 0, 0, 0, 0 })), "廢金屬 25/40", "同一種兩塊合成一行：25/40");
            Eq(Join(L(HantL, new[] { 3, 7, 0, 0, 0, 0 }, new[] { 1, 1, 0, 0, 0, 0 })), "廢金屬 3/20 / 垃圾 7/20", "兩種各一塊：各一行");
            Eq(Join(L(HantL, new[] { 0, 0, 0, 0, 12, 20 }, new[] { 0, 0, 0, 0, 1, 1 })), "線 12/20 / 耗材 20/20", "繞線器：線、耗材");
            Eq(Join(L(HantL, new[] { 0, 0, 4, 9, 0, 0 }, new[] { 0, 0, 1, 1, 0, 0 })), "電子 4/20 / 螺絲 9/20", "零件整理器：電子、螺絲（照材料順序，不照格子位置）");
            Eq(Join(L(EnL, new[] { 25, 0, 0, 0, 0, 0 }, new[] { 2, 0, 0, 0, 0, 0 })), "Scrap 25/40", "英文：Scrap 25/40");
            Eq(Join(L(HansL, new[] { 0, 0, 4, 9, 0, 0 }, new[] { 0, 0, 1, 1, 0, 0 })), "电子 4/20 / 螺丝 9/20", "簡中：电子、螺丝");
            Eq(Join(L(EnL, new[] { 1, 2, 3, 4, 5, 6 }, new[] { 1, 1, 1, 1, 1, 1 })), "Scrap 1/20 / Junk 2/20 / Elec. 3/20 / Screws 4/20 / Wire 5/20 / Fil. 6/20", "英文六種的順序");
            var full = L(HantL, new[] { 40, 0, 0, 0, 0, 0 }, new[] { 2, 0, 0, 0, 0, 0 });
            Eq(full[0].Color, LineColor.White, "壓塊那行白字");
            Check(full[0].Prefix == null && full[0].Short == full[0].Text && !full[0].Wraps && !full[0].IsName && !full[0].IsReason, "壓塊那行沒有前綴、長短一樣、不換行");
            var empty = L(HantL, Z(), Z());
            Eq(Join(empty), "空", "空的壓塊機：一行「空」（info_estimate_empty）");
            Eq(empty[0].Color, LineColor.Grey, "「空」灰字");
            Eq(Join(L(EnL, Z(), Z())), "Empty", "英文：Empty");
            Eq(Join(L(HansL, Z(), Z())), "空", "簡中：空");
            Check(L(HantL, Z(), Z(), true) == null, "只有認不得的東西：不寫（格子不是空的）");
            // 散裝的材料：同一種那行後面「+N」，只有散裝時「廢金屬 +3」，壓塊與散裝都沒有才是「空」
            Eq(Join(L(HantL, new[] { 25, 0, 0, 0, 0, 0 }, new[] { 2, 0, 0, 0, 0, 0 }, loose: new[] { 3, 0, 0, 0, 0, 0 })), "廢金屬 25/40 +3", "壓塊加散裝：廢金屬 25/40 +3");
            Eq(Join(L(HantL, Z(), Z(), loose: new[] { 3, 0, 0, 0, 0, 0 })), "廢金屬 +3", "只有散裝：廢金屬 +3");
            Eq(Join(L(HantL, new[] { 5, 0, 0, 0, 0, 0 }, new[] { 1, 0, 0, 0, 0, 0 }, loose: new[] { 0, 2, 0, 0, 0, 0 })), "廢金屬 5/20 / 垃圾 +2", "一種壓塊、另一種散裝：各一行、照材料順序");
            Eq(Join(L(EnL, Z(), Z(), loose: new[] { 0, 0, 0, 0, 1, 0 })), "Wire +1", "英文：Wire +1");
            Eq(Join(L(HantL, Z(), Z(), true, new[] { 1, 0, 0, 0, 0, 0 })), "廢金屬 +1", "散裝加認不得的東西：照寫散裝");
            var looseOnly = L(HantL, Z(), Z(), loose: new[] { 0, 0, 0, 4, 0, 0 });
            Eq(looseOnly[0].Color, LineColor.White, "散裝那行也是白字");
            var looseIds = new (string id, CompactorMaterial m)[]
            {
                ("scrap_metal", CompactorMaterial.Scrap), ("junk", CompactorMaterial.Junk), ("common_electronic", CompactorMaterial.Electronic),
                ("nuts_metal", CompactorMaterial.Screws), ("wire", CompactorMaterial.Wire), ("printer_plastic", CompactorMaterial.Filament),
            };
            foreach (var (id, m) in looseIds) Eq(CompactorRules.LooseOf(id), (int)m, $"散裝 {id} → {m}（KINDS 的 materialId）");
            foreach (var id in new[] { "compacted_scrap_metal", "common_ore", "", null }) Eq(CompactorRules.LooseOf(id), -1, $"{id ?? "null"} 不是散裝的六種材料");
        }

        /// <summary>壓塊機的短名：9 種語言都有、en、zh、zh-Hant 照定稿、另外 6 種翻好了。</summary>
        static void CompactorWords()
        {
            var csvs = AllCsvs();
            var keys = new[] { "scrap", "junk", "electronic", "screws", "wire", "filament" }.Select(k => "info_compactor_" + k).ToArray();
            var want = new Dictionary<string, string[]>
            {
                ["en"] = new[] { "Scrap", "Junk", "Elec.", "Screws", "Wire", "Fil." },
                ["zh"] = new[] { "废金属", "垃圾", "电子", "螺丝", "线", "耗材" },
                ["zh-Hant"] = new[] { "廢金屬", "垃圾", "電子", "螺絲", "線", "耗材" },
            };
            for (int i = 0; i < keys.Length; i++)
            {
                foreach (var l in AllLangs)
                    Check(csvs[l].TryGetValue(keys[i], out var v) && !string.IsNullOrWhiteSpace(v), $"{l}.csv 有 {keys[i]}");
                CheckTranslated(csvs, keys[i], csvs["en"][keys[i]]);
                foreach (var (l, w) in want) Eq(csvs[l][keys[i]], w[i], $"{l} {keys[i]} 的定稿");
            }
            foreach (var l in AllLangs)
            {
                var s = LangStrings.For(l);
                Eq(s.CompactorMaterials.Length, 6, $"{l} 材料短名六個");
                Check(s.CompactorMaterials.All(t => !string.IsNullOrWhiteSpace(t) && !t.StartsWith("info_", StringComparison.Ordinal)), $"{l} 材料短名都取得到");
                Eq(s.CompactorMaterials.Distinct().Count(), 6, $"{l} 六個短名都不一樣");
                Check(ReferenceEquals(s.CompactorMaterials, s.Short.CompactorMaterials), $"{l} 長短共用同一份");
            }
            LangStrings.For(Lang.En);
        }

        /// <summary>增壓器三選一的篩選：物品本身（ItemReader 不讀，原始碼另外查）與箱子（BoxStatus 扣掉一次性的）。</summary>
        static void TurboModeBoxes()
        {
            IconSettings Cfg(TurboReadyMode mode) => new IconSettings { TurboReady = mode != TurboReadyMode.Off, DisposableTurbo = mode == TurboReadyMode.All };
            Check(new IconSettings().DisposableTurbo, "IconSettings 預設一次性的也打勾（全部）");
            var readySt = new ItemStatus(StatusIcon.None, false, false, true);
            BoxSummary Box(int disposable, int machines)
            {
                var b = new BoxSummary();
                for (int i = 0; i < disposable; i++) b.AddOther(readySt, true);
                for (int i = 0; i < machines; i++) b.Add(readySt);
                return b;
            }
            string Drawn(IconSettings c, BoxSummary b) => c.Visible(c.BoxStatus(b)).ToString();
            var onlyDisposable = Box(1, 0);
            Eq(onlyDisposable.Ready, 1, "一次性的就緒照樣算進 Ready");
            Eq(onlyDisposable.DisposableReady, 1, "另外記一次性的");
            Eq(onlyDisposable.Others, 1, "一次性的算其他物品");
            Eq(Drawn(Cfg(TurboReadyMode.All), onlyDisposable), "完成", "全部：只放一次性的箱子 ✓");
            Eq(Drawn(Cfg(TurboReadyMode.AdvancedOnly), onlyDisposable), "無", "高級與超科技：只放一次性的箱子不打勾");
            Eq(Drawn(Cfg(TurboReadyMode.Off), onlyDisposable), "無", "不顯示：不打勾");
            var both = Box(2, 1);
            Eq(Drawn(Cfg(TurboReadyMode.AdvancedOnly), both), "完成", "高級與超科技：有就緒的高級、超科技照樣 ✓");
            Eq(Drawn(Cfg(TurboReadyMode.All), both), "完成", "全部：✓");
            Eq(Drawn(Cfg(TurboReadyMode.Off), both), "無", "不顯示：都不打勾");
            Eq(Drawn(Cfg(TurboReadyMode.AdvancedOnly), Box(0, 1)), "完成", "高級與超科技：只有高級、超科技 ✓");
            // 箱子裡其他東西照舊：一次性的被扣掉以後，完成的機器照樣 ✓、⚠ 照樣
            var mixed = Box(1, 0);
            mixed.Add(new ItemStatus(StatusIcon.Warning, true));
            Eq(Drawn(Cfg(TurboReadyMode.AdvancedOnly), mixed), "警告＋完成", "高級與超科技：一次性的不算，別的機器的 ⚠ ✓ 照舊");
            Eq(Drawn(new IconSettings { TurboReady = true, DisposableTurbo = false, Done = false }, mixed), "警告", "完成圖示關、只有一次性就緒：不打勾");
            // 不帶旗標的 AddOther（心智重編程器這類）不算一次性的
            var mind = new BoxSummary();
            mind.AddOther(new ItemStatus(StatusIcon.None, false, false, false, true));
            Eq(mind.DisposableReady, 0, "心智重編程器不算一次性增壓器");
            var notReady = new BoxSummary();
            notReady.AddOther(default, true);
            Eq(notReady.DisposableReady, 0, "沒有就緒的一次性的不記（照理狀態是空的不會加）");
            // 全店核對的字與比較：一次性的另外寫、另外比
            Check(onlyDisposable.ToString().Contains("、就緒 1（一次性 1）"), $"全店核對的字寫出一次性的：{onlyDisposable}");
            Check(!Box(0, 1).ToString().Contains("一次性"), "沒有一次性的時和以前的字一樣");
            var asMachine = new BoxSummary();
            asMachine.AddOther(readySt);
            Check(!asMachine.Equals(onlyDisposable), "一次性的台數不同時比得出差別");
            // ShowsContainers：只開增壓器、選高級與超科技時照樣要查（可能有高級的）
            Check(new IconSettings { Warning = false, Idle = IdleIconMode.Off, Done = false, TurboReady = true, DisposableTurbo = false, MindReprogrammer = false, ProgrammerReady = false }.ShowsContainers,
                "只開增壓器（高級與超科技）：照樣查箱子");
            Check(new IconSettings { Warning = false, Idle = IdleIconMode.Off, Done = false, TurboReady = true, DisposableTurbo = false, MindReprogrammer = false, ProgrammerReady = false }.AnySwitch,
                "只開增壓器（高級與超科技）：照樣算圖示");
            // 物品本身的 ✓：一次性的自己只有就緒，非機器的判斷照舊（設定在 ItemReader.OtherStatus 套，原始碼在 JunkerSource 查）
            Eq(MachineLogic.OtherStatus(OtherKind.DisposableTurbo, new OtherFacts { Owned = true }).ToString(), "就緒", "一次性的判斷照舊（自己的一律就緒）");
        }

        /// <summary>三選一的設定：選項、預設、settings.json 舊的 true／false 一定要搬、讀寫來回。</summary>
        static void TurboModeSetting()
        {
            var d = SettingDefs.ShowTurboReadyIcon;
            Check(d.IsChoice && d.Key == "ShowTurboReadyIcon" && d.Page == SettingPage.Machines, "增壓器：三選一、key 照舊、機器頁");
            Eq(string.Join(",", d.Choices), "Off,AdvancedOnly,All", "選項存的名稱（不要改）");
            Eq(d.NameOf(d.Default), "All", "預設全部");
            Eq(d.OldTrue, (int)TurboReadyMode.All, "舊的 true → 全部");
            Eq(d.OldFalse, (int)TurboReadyMode.Off, "舊的 false → 不顯示");
            var cases = new (string raw, TurboReadyMode want)[]
            {
                ("true", TurboReadyMode.All), ("false", TurboReadyMode.Off), (" True ", TurboReadyMode.All), ("FALSE", TurboReadyMode.Off),
                ("Off", TurboReadyMode.Off), ("AdvancedOnly", TurboReadyMode.AdvancedOnly), ("advancedonly", TurboReadyMode.AdvancedOnly), ("All", TurboReadyMode.All),
            };
            foreach (var (raw, want) in cases)
            {
                var problems = new List<string>();
                var v = SettingValues.Parse(new Dictionary<string, string> { ["ShowTurboReadyIcon"] = raw }, problems);
                Eq((TurboReadyMode)v.Get(d), want, $"settings.json 寫「{raw}」→ {want}");
                Eq(problems.Count, 0, $"「{raw}」看得懂、不記 log");
                Eq(v.Entries().First(e => e.key == d.Key).name, want.ToString(), $"「{raw}」寫回去是選項的名稱");
            }
            foreach (var bad in new[] { "1", "2", "Advanced", "maybe" })
            {
                var problems = new List<string>();
                var v = SettingValues.Parse(new Dictionary<string, string> { ["ShowTurboReadyIcon"] = bad }, problems);
                Eq((TurboReadyMode)v.Get(d), TurboReadyMode.All, $"「{bad}」讀不懂：退回預設全部");
                Check(problems.Contains($"ShowTurboReadyIcon＝{bad}"), $"「{bad}」記一行");
            }
            var none = SettingValues.Parse(new Dictionary<string, string>(), new List<string>());
            Eq((TurboReadyMode)none.Get(d), TurboReadyMode.All, "沒有這個 key（1.5.0 以前）：預設全部");
            // 1.3.0 以前的 ModConfig 照理沒有這個 key；萬一有，照樣搬、記一行
            var notes = new List<string>();
            var old = SettingValues.FromOldConfig(new Dictionary<string, string> { ["ShowTurboReadyIcon"] = "false" }, new List<string>(), notes);
            Eq((TurboReadyMode)old.Get(d), TurboReadyMode.Off, "舊 ModConfig 的 false → 不顯示");
            Check(notes.Any(n => n.Contains("顯示渦輪增壓器就緒圖示的舊值 false 轉成 Off")), "舊 ModConfig 搬的時候記一行");
            // 變灰照舊跟「狀態圖示」
            Check(!SettingDeps.IsEnabled(d, x => ReferenceEquals(x, SettingDefs.StatusIcons) ? (int)StatusIconMode.Off : x.Default) && SettingDeps.IsEnabled(d, x => x.Default),
                "「狀態圖示」不顯示時變灰（照舊）");
            Check(!SettingDefs.AffectsSnapshot(d), "不影響全店快照（箱子表存原始的台數，一次性的另外記）");
        }

        /// <summary>增壓器三選一的字：中間選項的新字、說明的定稿、選項的字 9 種語言取得到、說明提到的「全部」和下拉的字一樣。</summary>
        static void TurboModeWords()
        {
            var csvs = AllCsvs();
            Eq(csvs["en"]["opt_turbo_advanced_hypertech"], "Advanced and Hypertech", "en 中間選項的定稿");
            Eq(csvs["zh"]["opt_turbo_advanced_hypertech"], "高级与超科技", "zh 中間選項的定稿");
            Eq(csvs["zh-Hant"]["opt_turbo_advanced_hypertech"], "高級與超科技", "zh-Hant 中間選項的定稿");
            CheckTranslated(csvs, "opt_turbo_advanced_hypertech", csvs["en"]["opt_turbo_advanced_hypertech"]);
            CheckTranslated(csvs, "cfg_turbo_ready_icon_tip", csvs["en"]["cfg_turbo_ready_icon_tip"]);
            var d = SettingDefs.ShowTurboReadyIcon;
            foreach (var l in AllLangs)
            {
                var s = LangStrings.For(l);
                var labels = d.ChoiceLabels.Select(f => f()).ToArray();
                Eq(labels.Length, 3, $"{l} 三個選項的字");
                Check(labels.All(t => !string.IsNullOrWhiteSpace(t) && !t.StartsWith("opt_", StringComparison.Ordinal)), $"{l} 選項的字都取得到：{string.Join("／", labels)}");
                Eq(labels[0], csvs[l]["opt_icons_off"], $"{l} 第一個是現成的「不顯示」（opt_icons_off）");
                Eq(labels[2], csvs[l]["opt_all"], $"{l} 第三個是現成的「全部」（opt_all）");
                string tip = d.Tip(s);
                Check(tip.Contains(labels[2]) && !tip.Contains('{'), $"{l} 說明提到下拉的「全部」那個字（{labels[2]}）");
                Check(!tip.Contains(csvs["en"]["opt_turbo_advanced_hypertech"]) || l == "en", $"{l} 說明裡沒有英文的選項名稱");
            }
            LangStrings.For(Lang.En);
        }

        /// <summary>碰 Unity 那一半只讀原始碼查：新開關的位置與讀法、卡名在數零件的同一圈、壓塊機的分流與讀法、增壓器的三選一。</summary>
        static void JunkerSource()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Strip(string f) => Regex.Replace(Regex.Replace(File.ReadAllText(Path.Combine(root, "mod", "src", f)), @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", "");
            string reader = Strip("ItemReader.cs");
            string body = Body(reader, "static List<Line> ReadBody(");
            int packed = body.IndexOf("else if (MachineLogic.IsCompactedId(item.identifier) && item.IsTag(MachineLogic.CompactedTag))", StringComparison.Ordinal);
            int tool = body.IndexOf("else if (CompactorRules.IsToolId(item.identifier) && item.IsTag(CompactorRules.ToolTag))", StringComparison.Ordinal);
            int cassette = body.IndexOf("else if (CassetteReader.TryRead(", StringComparison.Ordinal);
            Check(packed > 0 && tool > packed && cassette > tool, "ReadBody：壓塊機接在壓塊後面、卡帶前面");
            Check(body.Contains("if (ctx.D.ItemsLeft) body = ReadCompactor(item, ctx.S);"), "壓塊機：跟著「顯示還剩幾個」，關著不讀");
            Check(body.Contains("if (w == null && kind == NameKind.Container && !IsRuinedMachine(item)) status = WithBox(item, status, ctx);"), "壓塊機：箱子上的圖示照舊（名稱分類不變；只有報廢機器不畫）");
            string comp = Body(reader, "static List<Line> ReadCompactor(");
            Eq(Regex.Matches(comp, @"\.childItems\b").Count, 1, "ReadCompactor：格子的 childItems 只讀一次");
            Check(comp.Contains("window.childElement is MachineryPanelRow row") && comp.Contains("panel.CollectStorage(_ruinedStorage);") && comp.Contains("finally { _ruinedStorage.Clear(); }")
                && !comp.Contains("FindAllChildrenType") && !comp.Contains(".children") && !comp.Contains("FindChildrenType"),
                "ReadCompactor：走機器視窗的面板收進重用的清單、用完清掉，不走整棵子樹、不叫會配置的 children");
            Check(comp.Contains("System.Array.Clear(_compactorUnits") && comp.Contains("System.Array.Clear(_compactorBlocks") && comp.Contains("System.Array.Clear(_compactorLoose")
                && comp.Contains("CompactorRules.LooseOf(child.identifier)") && !comp.Contains("new int["),
                "ReadCompactor：計數陣列重用（每次清成 0），不配置");
            Check(comp.Contains("MachineLogic.CompactedCount(TagInt(child, MachineLogic.CompactedCountTag))") && comp.Contains("child.IsTag(MachineLogic.CompactedTag)"),
                "ReadCompactor：有壓塊的 tag 才算、件數照 GetCount 夾 1～20、用 TagInt 讀");
            Check(comp.Contains("if (child == null || HopperHelper.IsHopper(child)) continue;"),
                "ReadCompactor：玩家的料斗跳過（放得進壓塊機的格子、不是材料；只放料斗時寫「空」，2026-12-13 只讀審查）");
            Check(!comp.Contains("Wire") && !comp.Contains("SINGLE_WIRE"), "繞線器的模式不寫");
            string read = Body(reader, "static List<Line> ReadRuined(");
            Check(read.Contains("RuinedRules.Lines(s, RuinedRules.SealedOf(populated, revealed, cacheRevealed, internalFound, panelLeft), parts, cards)"), "ReadRuined：卡名交給 RuinedRules.Lines");
            Check(!read.Contains("Deconstructor") && !read.Contains("ParentOf") && !read.Contains("GetParentItem"), "放在拆解機裡的也照寫卡名（取代 551：不判斷在不在拆解機裡）");
            string count = Body(reader, "static int CountRuinedParts(");
            Check(count.Contains("if (locked) cards = RuinedRules.AddCard(cards, RuinedRules.CardOf(TagString(child, RuinedRules.LockIdTag)));"),
                "CountRuinedParts：只對還上鎖的刷卡器讀 LOCK_ID（TagString 不配置），在數零件的同一圈");
            foreach (var f in Directory.GetFiles(Path.Combine(root, "mod", "src"), "*.cs"))
                Check(!Strip(Path.GetFileName(f)).Contains("RUINED_CACHE_LOCK_STRING"), $"{Path.GetFileName(f)}：不讀暗格的鎖（還沒看到的內容）");
            Check(body.Contains("if (ctx.D.RuinedStatus) body = ReadRuined(item, ctx.S);"), "報廢機器跟著「顯示報廢機器狀態」");
            string other = Body(reader, "static ItemStatus OtherStatus(");
            Check(other.Contains("if (kind == OtherKind.DisposableTurbo && ctx.IconSet != null && !ctx.IconSet.DisposableTurbo) return default;"),
                "OtherStatus：高級與超科技時一次性的本身不讀、不畫");
            string settings = Strip("Settings.cs");
            Check(settings.Contains("RuinedStatus = On(SettingDefs.ShowRuinedMachineStatus),"), "ReadDisplay 讀顯示報廢機器狀態");
            Check(settings.Contains("TurboReady = On(SettingDefs.ShowTurboReadyIcon),")
                && settings.Contains("DisposableTurbo = (TurboReadyMode)Get(SettingDefs.ShowTurboReadyIcon) == TurboReadyMode.All,"),
                "ReadIcons：不是不顯示就畫高級、超科技，全部才連一次性的");
            Check(settings.Contains("|| On(SettingDefs.ShowTurboReadyIcon) || On(SettingDefs.ShowMindReprogrammer) || On(SettingDefs.ShowModuleProgrammer));"), "AlwaysIcons：增壓器不是不顯示就算開（和 AnySwitch 一樣）");
            string scan = Strip("StoreScan.cs");
            Check(scan.Contains("else sum.AddOther(st, kind == OtherKind.DisposableTurbo);"), "全店快照：一次性增壓器另外記（換設定不用重建）");
            foreach (var t in new[] { "MaterialCompactorHelper", "RuinedMachineHelper", "DeconstructorHelper", "LockHelper" })
                foreach (var f in new[] { "ItemReader.cs", "CompactorRules.cs", "RuinedRules.cs" })
                {
                    string c = Regex.Replace(Strip(f), @"""(?:[^""\\\n]|\\.)*""", @"""""");
                    Check(!Regex.IsMatch(c, $@"\b{t}\b"), $"{f}：程式不碰 {t}");
                }
        }
    }
}
