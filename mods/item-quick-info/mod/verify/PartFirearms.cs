using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 1.11.0 第二段：
    /// - 子彈代碼：四種口徑 × 四種種類的組法、盧的刻字彈、.45（Claude 定的）、認不得的口徑或種類不寫、不帶種類的口徑、那一行的顏色。
    /// - 印表機晶片的短名：36 種的表（英、簡中、繁中逐字）、.22 手槍一次 2 把的兩行、彈頭／彈殼／底火、認不得的退回產品名稱、
    ///   印表機上的一行、「已有」與名稱的組合。
    /// - 晶片的「已有」：三選一 × 實體、可編程記住的配方、選用中的配方、可編程晶片本身；自己的不問。
    /// - 槍：六項的顏色、行序與各自的開關、兩欄的對齊（&lt;pos&gt;）、長前綴放不下時整框換短。
    /// - 槍械模組的加減：只有加、只有減、都有、都沒有、正負不同的、短前綴、項目之間的換行。
    /// - 3D 印表機的行序：原因 → 晶片名 → 剩幾天；沒有晶片名時不寫；開關。
    /// - 槍械頁：第 9 頁、列的順序與預設（1.13.0 加口徑變 9 列、槍械模組的加減改三選一，新的行為在 Part113）、9 份 csv 都有新 key、
    ///   en／zh／zh-Hant 逐字照定稿、說明的例子、遊戲的字（build/game-text 讀得到時）。
    /// - 碰 Unity 那一半的原始碼：ItemReader 的分支、MachineRules 填晶片名、StoreScan.HasChip、FirearmReader 的快取與 DirectoryMaster 只在 Temp、LabelRenderer 對齊。
    /// 預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void PartFirearms()
        {
            AmmoCodesTest();
            ChipTable();
            ChipLabelsTest();
            ChipHaveTest();
            GunLinesTest();
            ColumnsTest();
            ModLinesTest();
            PrinterLines();
            FirearmSettings();
            FirearmWords();
            ChipWidthsTest();
            FirearmSource();
        }

        /// <summary>子彈代碼：8 種語言一樣、不空格；認不得的不寫。</summary>
        static void AmmoCodesTest()
        {
            const string N = "NORMAL_AMMO", AP = "ARMOR_PIERCING_AMMO", NL = "NON_LETHAL_AMMO", AB = "AIRBURST_AMMO";
            foreach (var (cal, type, want) in new (int, string, string)[]
            {
                (22, N, ".22"), (22, AP, ".22AP"), (22, NL, ".22NL"),
                (10, N, "10mm"), (10, AP, "10AP"), (10, NL, "10NL"),
                (12, N, "12G"), (12, AP, "12AP"), (12, NL, "12NL"),
                (25, N, "25HE"), (25, AP, "25AP"), (25, NL, "25NL"), (25, AB, "25AB"),
                // .45（左輪的口徑，現在沒有這種子彈）是 Claude 定的：照 .22 的寫法
                (45, N, ".45"), (45, AP, ".45AP"), (45, NL, ".45NL"),
                // 遊戲沒有的組合照規則組（Claude 定的）
                (22, AB, ".22AB"),
            })
                Eq(FirearmRules.AmmoCode(cal, type), want, $"口徑 {cal}、{type}");
            foreach (var (cal, type, what) in new (int, string, string)[]
            {
                (9, N, "認不得的口徑"), (0, N, "口徑 0"), (22, "TRACER_AMMO", "認不得的種類"), (22, null, "種類 null"), (22, "", "種類空白"), (22, "normal_ammo", "大小寫不同（照遊戲 Equals）"),
            })
                Eq(FirearmRules.AmmoCode(cal, type), null, what + "：不寫（不猜）");
            Eq(FirearmRules.AmmoCode(10, N), "10mm", "盧的刻字彈（10mm 一般的 tag）寫 10mm");
            // 彈殼的口徑
            foreach (var (cal, want) in new[] { (22, ".22"), (10, "10mm"), (12, "12G"), (25, "25mm"), (45, ".45") })
                Eq(FirearmRules.CaliberText(cal), want, $"口徑 {cal} 不帶種類");
            Eq(FirearmRules.CaliberText(9), null, "認不得的口徑不寫");
            var line = FirearmRules.AmmoLine(22, AP);
            Check(line.HasValue && line.Value.Text == ".22AP" && line.Value.Short == ".22AP" && line.Value.Color == LineColor.NameBlue && line.Value.Prefix == null && !line.Value.Wraps,
                "子彈那行：淡藍、沒有前綴、長短一樣、不換行");
            Check(!FirearmRules.AmmoLine(9, N).HasValue, "組不出來沒有那行");
            // 彈殼箱、用過的彈殼：不帶種類的口徑一行、淡藍
            foreach (var (kind, want) in new[] { ("casing", true), ("used_casing", true), ("projectile", false), ("powder", false), ("primer", false), ("Casing", false), (null, false) })
                Eq(FirearmRules.IsCasingKind(kind), want, $"零件「{kind}」{(want ? "" : "不")}寫口徑");
            foreach (var (cal, want) in new[] { (22, ".22"), (10, "10mm"), (12, "12G"), (25, "25mm") })
            {
                var casing = FirearmRules.CasingLine(cal);
                Check(casing.HasValue && casing.Value.Text == want && casing.Value.Color == LineColor.NameBlue && !casing.Value.Wraps && casing.Value.Prefix == null,
                    $"口徑 {cal} 的彈殼：{want}");
            }
            Check(!FirearmRules.CasingLine(0).HasValue && !FirearmRules.CasingLine(7).HasValue, "彈殼認不得的口徑不寫");
            Eq(FirearmRules.ReloadKindOf("projectile"), ReloadKind.Projectile, "彈頭");
            Eq(FirearmRules.ReloadKindOf("casing"), ReloadKind.Casing, "彈殼");
            Eq(FirearmRules.ReloadKindOf("primer"), ReloadKind.Primer, "底火");
            foreach (var k in new[] { "powder", "used_casing", "Projectile", null, "" })
                Eq(FirearmRules.ReloadKindOf(k), ReloadKind.None, $"材料「{k}」不寫（火藥、用過的彈殼、大小寫不同、空的）");
        }

        /// <summary>決定 645 的表：36 種晶片照遊戲目錄的順序、英文／簡中／繁中逐字。</summary>
        static void ChipTable()
        {
            var ids = FirearmRules.ChipIds;
            Eq(ids.Length, 36, "表認得 36 種晶片（ModuleDirectory 103～142 行）");
            Eq(ids.Distinct().Count(), 36, "identifier 不重複");
            Check(ids.All(i => i.StartsWith("printer_chip_", StringComparison.Ordinal)), "都是 printer_chip_ 開頭");
            Check(!ids.Contains(FirearmRules.ProgrammableChipId), "可編程晶片不在表裡（看選用中的配方）");
            Check(!ids.Any(i => i.Contains("projectile") || i.Contains("casing") || i.Contains("primer")), "彈藥零件的晶片不在表裡（照產品組）");
            // 決定 645 的表（照 ChipIds 的順序）
            var table = new (string id, string en, string hans, string hant)[]
            {
                ("printer_chip_pistol", "Pistol", ".22枪", ".22槍"),
                ("printer_chip_pistol_double", "Pistol", ".22枪", ".22槍"),
                ("printer_chip_makeshift_rds", "MkRDS", "简红点", "簡紅點"),
                ("printer_chip_makeshift_toy_laser", "ToyPn", "玩具笔", "玩具筆"),
                ("printer_chip_small_bottle", "Bottle", "塑料瓶", "塑膠瓶"),
                ("printer_chip_internal_springs_improved", "Spring", "弹簧", "彈簧"),
                ("printer_chip_empty_beer_bottle", "Beer", "啤酒瓶", "啤酒瓶"),
                ("printer_chip_wine_bottle", "Wine", "果酿瓶", "果釀瓶"),
                ("printer_chip_rds", "RDS", "红点", "紅點"),
                ("printer_chip_laser_sight", "LsrSgt", "激光瞄", "雷射瞄"),
                ("printer_chip_silencer", "Silncr", "消音器", "消音器"),
                ("printer_chip_double_barrel_stock", "DBStk", "双管托", "雙管托"),
                ("printer_chip_double_barrel_pistol_grip", "DBGrp", "双管握", "雙管握"),
                ("printer_chip_grip_express", "FGrip", "前握把", "前握把"),
                ("printer_chip_scope_compact", "CScp", "紧凑镜", "緊湊鏡"),
                ("printer_chip_scope_variable", "1-8x", "变倍镜", "變倍鏡"),
                ("printer_chip_sight_ar_reflex", "Reflex", "反射镜", "反射鏡"),
                ("printer_chip_barrel", "ExtBrl", "长枪管", "長槍管"),
                ("printer_chip_22_mag", ".22Mg", ".22匣", ".22匣"),
                ("printer_chip_22_mag_ext", ".22Ext", ".22长匣", ".22長匣"),
                ("printer_chip_22_mag_high", ".22HC", ".22大匣", ".22大匣"),
                ("printer_chip_10_mag", "10Mg", "10匣", "10匣"),
                ("printer_chip_10_mag_ext", "10Ext", "10长匣", "10長匣"),
                ("printer_chip_10_mag_high", "10HC", "10大匣", "10大匣"),
                ("printer_chip_handmade_pistol_frame", "Nest", "巢火", "巢火"),
                ("printer_chip_heavy_handmade_pistol_frame", "Iron10", "铁铸10", "鐵鑄10"),
                ("printer_chip_stinger_smg_frame", "Sting", "Stinger", "Stinger"),
                ("printer_chip_decker_smg_frame", "Decker", "Decker", "Decker"),
                ("printer_chip_gun_part", "Parts", "枪零件", "槍零件"),
                ("printer_chip_double_barrel_shotgun", "Shotgn", "霰弹枪", "霰彈槍"),
                ("printer_chip_box_cutter", "Cutter", "美工刀", "美工刀"),
                ("printer_chip_kitchen_knife", "Knife", "厨刀", "廚刀"),
                ("printer_chip_hatchet", "Axe", "短柄斧", "短柄斧"),
                ("printer_chip_kitchen_cleaver", "Cleavr", "切肉刀", "切肉刀"),
                ("printer_chip_combat_knife", "CKnife", "匕首", "匕首"),
                ("printer_chip_combat_machete", "Mchet", "砍刀", "砍刀"),
            };
            Eq(string.Join(",", ids), string.Join(",", table.Select(t => t.id)), "ChipIds 的順序");
            foreach (var (s, pick, lang) in new (Strings, Func<(string, string, string, string), string>, string)[]
            {
                (EnL, t => t.Item2, "en"), (HansL, t => t.Item3, "zh"), (HantL, t => t.Item4, "zh-Hant"),
            })
            {
                Eq(s.Chips.Length, 36, $"{lang} 36 個短名");
                for (int i = 0; i < table.Length; i++)
                {
                    var label = FirearmRules.Table(s, table[i].id);
                    Eq(label.Text, pick(table[i]), $"{lang} {table[i].id} 的短名");
                    Eq(label.Kind, table[i].id == "printer_chip_pistol_double" ? ChipLabelKind.Double : ChipLabelKind.Table, $"{lang} {table[i].id} 的種類");
                }
                Eq(s.Short.Chips[8], s.Chips[8], $"{lang} 短名長短一樣");
            }
            Eq((En.ChipProjectile, En.ChipCasing, En.ChipPrimer), ("Proj", "Case", "Primer"), "英文彈頭、彈殼、底火");
            Eq((Hans.ChipProjectile, Hans.ChipCasing, Hans.ChipPrimer), ("弹头", "弹壳", "底火"), "簡中彈頭、彈殼、底火");
            Eq((Hant.ChipProjectile, Hant.ChipCasing, Hant.ChipPrimer), ("彈頭", "彈殼", "底火"), "繁中彈頭、彈殼、底火");
            Eq(FirearmRules.ChipIndex(null), -1, "null 認不得");
            Eq(FirearmRules.ChipIndex("Printer_Chip_RDS"), -1, "大小寫不同認不得");
            Eq(FirearmRules.Table(HantL, "printer_chip_mod_from_someone").Kind, ChipLabelKind.None, "表裡沒有的：None（呼叫端再看彈藥零件、產品）");
        }

        /// <summary>晶片的行。</summary>
        static void ChipLabelsTest()
        {
            string J(List<Line> lines) => lines == null ? "-" : string.Join(" / ", lines.Select(l => l.Text + (l.Color == LineColor.NameBlue ? "" : "[" + l.Color + "]")));
            var rds = FirearmRules.Table(HantL, "printer_chip_rds");
            var dbl = FirearmRules.Table(HantL, "printer_chip_pistol_double");
            var proj = FirearmRules.Reload(new ReloadPart(ReloadKind.Projectile, 22, 22, "ARMOR_PIERCING_AMMO"));
            var casing = FirearmRules.Reload(new ReloadPart(ReloadKind.Casing, 10));
            var primer = FirearmRules.Reload(new ReloadPart(ReloadKind.Primer, 0));
            var product = FirearmRules.Product("Laser Rifle");
            // 晶片本身
            Eq(J(FirearmRules.ChipLines(HantL, rds, false)), "紅點", "紅點：一行淡藍");
            Check(!FirearmRules.ChipLines(HantL, rds, false)[0].Wraps, "表的短名不換行（7 個字母稍微伸出去，不從字母中間斷）");
            Check(FirearmRules.ChipLines(EnL, FirearmRules.Product("Laser Rifle"), false)[0].Wraps, "產品名稱照「長名稱換行」換行（遊戲的名稱長）");
            Check(FirearmRules.ChipLines(HantL, dbl, false).All(l => !l.Wraps), "×2 的兩行不換行");
            Eq(J(FirearmRules.ChipLines(HantL, dbl, false)), ".22槍 / ×2", "一次 2 把：兩行");
            Eq(J(FirearmRules.ChipLines(HantL, FirearmRules.Table(HantL, "printer_chip_pistol"), false)), ".22槍", "一次 1 把：一行、不寫數量");
            Eq(J(FirearmRules.ChipLines(HantL, proj, false)), "彈頭 / .22AP", "彈頭：兩行，下一行子彈代碼");
            Eq(J(FirearmRules.ChipLines(EnL, proj, false)), "Proj / .22AP", "英文彈頭");
            Eq(J(FirearmRules.ChipLines(HansL, casing, false)), "弹壳 / 10mm", "彈殼：兩行，下一行口徑（不帶種類）");
            Eq(J(FirearmRules.ChipLines(HantL, primer, false)), "底火", "底火：一行");
            Eq(J(FirearmRules.ChipLines(EnL, product, false)), "Laser Rifle", "認不得的：產品的遊戲名稱");
            Eq(J(FirearmRules.ChipLines(HantL, rds, true)), "已有[Grey] / 紅點", "「已有」灰字在短名上面");
            Eq(J(FirearmRules.ChipLines(HantL, dbl, true)), "已有[Grey] / .22槍 / ×2", "「已有」＋兩行");
            Eq(J(FirearmRules.ChipLines(HantL, ChipLabel.None, true)), "已有[Grey]", "名稱關著（或沒選配方）、已有開著：只畫「已有」");
            Eq(J(FirearmRules.ChipLines(HantL, ChipLabel.None, false)), "-", "都沒有：null");
            Eq(J(FirearmRules.ChipLines(EnL, FirearmRules.Table(EnL, "printer_chip_rds"), true)), "Have[Grey] / RDS", "英文：Have（一格放得下）");
            Eq(HantL.ChipHaveOne, "已有", "繁中晶片的「已有」");
            // 彈藥零件組不出來時 None（呼叫端退回產品名稱）
            Eq(FirearmRules.Reload(new ReloadPart(ReloadKind.Projectile, 22, 9, "NORMAL_AMMO")).Kind, ChipLabelKind.None, "彈頭的子彈口徑認不得：None");
            Eq(FirearmRules.Reload(new ReloadPart(ReloadKind.Projectile, 22, 22, null)).Kind, ChipLabelKind.None, "彈頭查不到子彈：None");
            Eq(FirearmRules.Reload(new ReloadPart(ReloadKind.Casing, 7)).Kind, ChipLabelKind.None, "彈殼的口徑認不得：None");
            Eq(FirearmRules.Reload(new ReloadPart(ReloadKind.None, 22)).Kind, ChipLabelKind.None, "不是材料：None");
            Eq(FirearmRules.Reload(new ReloadPart(ReloadKind.Projectile, 25, 25, "AIRBURST_AMMO")).Text, "25AB", "25mm 空炸的彈頭");
            Eq(FirearmRules.Reload(new ReloadPart(ReloadKind.Casing, 12)).Text, "12G", "12 號的彈殼");
            Eq(FirearmRules.Product(null).Kind, ChipLabelKind.None, "拿不到產品名稱：不寫");
            Eq(FirearmRules.Product("  ").Kind, ChipLabelKind.None, "產品名稱只有空白：不寫");
            // 印表機上
            Eq(FirearmRules.MachineText(HantL, dbl), ".22槍×2", "印表機上一次 2 把寫一行「.22槍×2」");
            Eq(FirearmRules.MachineText(HantL, rds), "紅點", "印表機上的紅點");
            Eq(FirearmRules.MachineText(HantL, proj), "彈頭 .22AP", "印表機上的彈頭一行（中間半形空白，Claude 定的）");
            Eq(FirearmRules.MachineText(EnL, casing), "Case 10mm", "印表機上的彈殼一行");
            Eq(FirearmRules.MachineText(HansL, primer), "底火", "印表機上的底火");
            Eq(FirearmRules.MachineText(EnL, product), "Laser Rifle", "印表機上認不得的晶片：產品名稱");
            Eq(FirearmRules.MachineText(EnL, ChipLabel.None), null, "沒有晶片、沒選配方：null");
            var ml = FirearmRules.MachineLine(".22槍×2");
            Check(ml.Color == LineColor.NameBlue && ml.Wraps && !ml.IsReason && ml.Prefix == null, "印表機的晶片那行：淡藍、照長名稱換行、不是原因行");
        }

        /// <summary>晶片的「已有」：三選一、實體、記憶、選用中、可編程晶片本身；自己的不問。</summary>
        static void ChipHaveTest()
        {
            Eq(string.Join(",", Enum.GetNames(typeof(ChipHaveMode))), "Off,ChipsOnly,WithProgrammable", "三選一存的名稱與順序");
            var set = new ChipSet();
            set.Add("printer_chip_rds", false);
            set.Add(FirearmRules.ProgrammableChipId, true, "printer_chip_silencer;printer_chip_22_mag;;printer_chip_silencer", "printer_chip_barrel");
            set.Add("printer_chip_hatchet", false, "printer_chip_kitchen_knife", "printer_chip_box_cutter"); // 不是可編程晶片：記憶不算
            set.Add(null, false);
            set.Add("", false);
            foreach (var (id, off, chips, prog, what) in new (string, bool, bool, bool, string)[]
            {
                ("printer_chip_rds", false, true, true, "店裡有實體"),
                ("printer_chip_silencer", false, false, true, "可編程晶片記住的配方：只有含可編程才算"),
                ("printer_chip_22_mag", false, false, true, "記憶的第二個（分號隔開、空的段跳過）"),
                ("printer_chip_barrel", false, false, true, "選用中的配方也算記住的"),
                ("printer_chip_hatchet", false, true, true, "店裡有實體（近戰）"),
                ("printer_chip_kitchen_knife", false, false, false, "不是可編程晶片的記憶 tag 不算"),
                ("printer_chip_box_cutter", false, false, false, "不是可編程晶片的選用 tag 不算"),
                (FirearmRules.ProgrammableChipId, false, true, true, "可編程晶片本身：ChipSet 照樣查得到（呼叫端不問它）"),
                ("printer_chip_wine_bottle", false, false, false, "店裡沒有"),
                ("", false, false, false, "空的 identifier"),
                (null, false, false, false, "null"),
            })
            {
                Eq(set.Has(id, ChipHaveMode.Off), off, $"{what}：不顯示一律 false");
                Eq(set.Has(id, ChipHaveMode.ChipsOnly), chips, $"{what}：只算晶片");
                Eq(set.Has(id, ChipHaveMode.WithProgrammable), prog, $"{what}：含可編程");
            }
            Eq((set.ChipKinds, set.RememberedKinds), (3, 3), "實體 3 種（重複、空的不算）、記住的 3 種");
            Eq(string.Join(",", FirearmRules.ParseMemory("a;;b;")), "a,b", "記憶的空段跳過");
            Eq(FirearmRules.ParseMemory(null).Count, 0, "記憶是 null：空的");
            // 只問不是自己的、不是可編程晶片本身的
            Check(FirearmRules.AsksHaveOne(false, false, ChipHaveMode.WithProgrammable) && FirearmRules.AsksHaveOne(false, false, ChipHaveMode.ChipsOnly), "客人賣的晶片：問");
            Check(!FirearmRules.AsksHaveOne(true, false, ChipHaveMode.WithProgrammable), "自己的晶片：不問");
            Check(!FirearmRules.AsksHaveOne(false, false, ChipHaveMode.Off), "不顯示：不問");
            foreach (ChipHaveMode mode in Enum.GetValues(typeof(ChipHaveMode)))
                Check(!FirearmRules.AsksHaveOne(false, true, mode), $"客人賣的可編程晶片本身：不問、不標（{mode}）");
            Check(set.Has("printer_chip_silencer", ChipHaveMode.WithProgrammable), "記住的配方照舊算進別的晶片（含可編程不變）");
        }

        static GunInfo Gun(int condition = 2, int suppressed = 0, int size = 14)
        {
            var g = new GunInfo { Condition = condition, Suppressed = suppressed, Size = size };
            int[] cur = { 30, 20, 15, 10, 8, 40 }, bas = { 25, 20, 18, 10, 8, 35 };
            for (int i = 0; i < 6; i++) { g.Current[i] = cur[i]; g.Base[i] = bas[i]; }
            return g;
        }

        /// <summary>槍：顏色、行序、開關。</summary>
        static void GunLinesTest()
        {
            Eq(FirearmRules.StatColor(31, 30), LineColor.Green, "比基礎值高：綠");
            Eq(FirearmRules.StatColor(29, 30), LineColor.Orange, "比基礎值低：橘");
            Eq(FirearmRules.StatColor(30, 30), LineColor.White, "一樣：白");
            Eq(FirearmRules.StatColor(-5, 0), LineColor.Orange, "負的也照比");
            Eq(string.Join(",", Enum.GetNames(typeof(GunStat))), "Firepower,Style,Reliability,Recoil,Ergonomics,Accuracy", "六項照遊戲提示框的順序");
            Eq(string.Join(",", FirearmRules.ConditionIds), "equipment_condition_new,equipment_condition_excellent,equipment_condition_good,equipment_condition_fair,equipment_condition_poor", "狀態的順序");
            Eq(FirearmRules.ConditionIndex("equipment_condition_poor"), 4, "較差");
            Eq(FirearmRules.ConditionIndex("equipment_condition_broken"), -1, "認不得的狀態");
            string G(Strings s, Display d, GunInfo g) => string.Join(" / ", (FirearmRules.GunLines(s, d, g) ?? new List<Line>()).Select(l => l.Text.Replace("\t", "|")));
            string Cell(string text, string hex) => "<color=#" + hex + ">" + text + "</color>";
            const string W = "F0F0F0", Gr = "AAEBAA", O = "FFAA50";
            string rows = Cell("火力 30", Gr) + "|" + Cell("風格 20", W) + " / " + Cell("可靠 15", O) + "|" + Cell("後坐 10", W) + " / " + Cell("工學 8", W) + "|" + Cell("精準 40", Gr);
            Eq(G(HantL, All, Gun(2, 1)), "良好 / 簡易消音器 / 大小 14 / " + rows, "繁中長：狀態、消音器、大小，然後六項三行");
            Eq(G(HantL, All, Gun(0, 2)).Split(new[] { " / " }, StringSplitOptions.None).Take(3).Aggregate((a, b) => a + " / " + b), "全新 / 消音器 / 大小 14", "正式的消音器（2）");
            Eq(G(HantL, All, Gun(4, 0, 0)).Split(new[] { " / " }, StringSplitOptions.None)[0], "較差", "沒消音、大小 0：不寫那兩行");
            Eq(FirearmRules.GunLines(HantL, All, Gun(-1, 0, 0)).Count, 3, "沒有狀態、沒消音、大小 0：只有六項三行");
            Eq(FirearmRules.SuppressorText(HantL, 3), "消音器", "消音 3 以上當正式的");
            Eq(FirearmRules.SuppressorText(HantL, -1), null, "消音負的不寫");
            var lines = FirearmRules.GunLines(HantL, All, Gun(2, 1));
            Check(lines.Skip(3).All(l => l.Kind == LineKind.Columns && l.RichText && l.Prefix == null && !l.Wraps), "六項的行：兩欄、有格式標籤、沒有前綴、不換行");
            Check(lines.Skip(3).All(l => l.Short != l.Text), "六項的行：長短不同（長的放不下時整框換短）");
            Eq(lines[3].Short.Replace("\t", "|"), Cell("火 30", Gr) + "|" + Cell("風 20", W), "短前綴：火、風");
            Eq(lines[2].Text, "大小 14", "大小那行");
            Eq(lines[2].Short, "大小 14", "大小那行長短一樣（Claude 定的）");
            Check(lines[0].Wraps && lines[1].Wraps, "狀態、消音器照「長文字換行」換行（Claude 定的）");
            Check(lines[0].Color == LineColor.White && lines[1].Color == LineColor.White && lines[2].Color == LineColor.White, "狀態、消音器、大小白字（Claude 定的）");
            Eq(G(EnL, All, Gun(1, 2)).Split(new[] { " / " }, StringSplitOptions.None).Take(3).Aggregate((a, b) => a + " / " + b), "Excellent / Suppressor / Size 14", "英文");
            Eq(EnL.Short.GunStats.Aggregate((a, b) => a + " " + b), "FP ST RL RC ER AC", "英文短前綴");
            Eq(EnL.GunStats.Aggregate((a, b) => a + "|" + b), "Fire|Style|Rel|Recoil|Ergo|Acc", "英文長前綴");
            Eq(HantL.GunStats.Aggregate((a, b) => a + "|" + b), "火力|風格|可靠|後坐|工學|精準", "繁中長前綴兩個字");
            for (int i = 0; i < 6; i++)
                Check(HantL.GunStats[i].Contains(Hant.GunStats[i]) && HansL.GunStats[i].Contains(Hans.GunStats[i]), $"中文第 {i} 項的短前綴是長的裡面的一個字");
            Eq(HansL.Short.GunStats.Aggregate((a, b) => a + b), "火风靠后工准", "簡中短前綴");
            Eq(HantL.Short.GunStats.Aggregate((a, b) => a + b), "火風靠後工準", "繁中短前綴");
            Eq(HansL.GunStats.Aggregate((a, b) => a + "|" + b), "火力|风格|可靠|后坐|工效|精准", "簡中長前綴兩個字");
            // 各自的開關
            foreach (var (d, want, what) in new (Display, int, string)[]
            {
                (new Display { GunCondition = false }, 5, "關狀態"),
                (new Display { GunSuppressor = false }, 5, "關消音器"),
                (new Display { GunSize = false }, 5, "關大小"),
                (new Display { GunStats = false }, 3, "關六項"),
                (new Display { GunStats = false, GunCondition = false, GunSuppressor = false, GunSize = false }, 0, "全關"),
            })
                Eq(FirearmRules.GunLines(HantL, d, Gun(2, 1))?.Count ?? 0, want, what);
            Check(FirearmRules.GunLines(HantL, new Display { GunStats = false, GunCondition = false, GunSuppressor = false, GunSize = false }, Gun()) == null, "全關回 null");
            Check(FirearmRules.GunLines(HantL, All, null) == null, "沒讀到槍回 null");
        }

        /// <summary>兩欄的對齊：&lt;pos&gt; 照三行第一欄最寬的算，長短各自；ChooseForm 照對齊後的寬換短。</summary>
        static void ColumnsTest()
        {
            // 假的量法：每個字 1 寬（標籤不算寬，照打開格式標籤的量法；<pos=x> 的寬就是 x）
            float Meas(string s, bool rich)
            {
                var m = Regex.Match(s, @"<pos=([0-9.]+)>");
                string plain = Regex.Replace(s, "<[^>]*>", "");
                if (!m.Success) return plain.Length;
                int i = s.IndexOf("<pos=", StringComparison.Ordinal);
                return float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) + Regex.Replace(s.Substring(s.IndexOf('>', i) + 1), "<[^>]*>", "").Length;
            }
            var lines = new List<Line>
            {
                new Line("良好"),
                Line.Columns("<color=#F0F0F0>AA 1</color>\t<color=#F0F0F0>B 2</color>", "<color=#F0F0F0>A 1</color>\t<color=#F0F0F0>B 2</color>"),
                Line.Columns("<color=#F0F0F0>CCCCC 12</color>\tDD 3", "<color=#F0F0F0>C 12</color>\tD 3"),
            };
            Check(Rules.HasColumnsLine(lines), "有還沒對齊的兩欄的行");
            var aligned = Rules.AlignColumns(lines, 0.5f, Meas);
            Eq(aligned.Count, 3, "行數不變");
            Eq(aligned[0].Text, "良好", "其他行照舊");
            Eq(aligned[1].Text, "<color=#F0F0F0>AA 1</color><pos=8.5><color=#F0F0F0>B 2</color>", "長的：第二欄從最寬的第一欄（CCCCC 12＝8）＋間距開始");
            Eq(aligned[2].Text, "<color=#F0F0F0>CCCCC 12</color><pos=8.5>DD 3", "長的：同一個位置");
            Eq(aligned[1].Short, "<color=#F0F0F0>A 1</color><pos=4.5><color=#F0F0F0>B 2</color>", "短的另外對齊（C 12＝4）");
            Check(aligned.Skip(1).All(l => l.Kind == LineKind.Columns && l.RichText && l.Text.IndexOf('\t') < 0), "換好的行：種類照舊、有格式標籤、沒有分隔");
            Check(!Rules.HasColumnsLine(aligned), "換好以後不會再換");
            Check(ReferenceEquals(Rules.AlignColumns(aligned, 0.5f, Meas), aligned), "沒有要換的行：回原清單（不配置）");
            var none = new List<Line> { new Line("x") };
            Check(ReferenceEquals(Rules.AlignColumns(none, 0.5f, (s, r) => { throw new Exception("不該量"); }), none), "沒有兩欄的行：不量、回原清單");
            Eq(Rules.PosTag(12.345f), "<pos=12.35>", "pos 最多兩位小數");
            Eq(Rules.PosTag(8f), "<pos=8>", "整數不寫小數點");
            // 長的放不下時整框換短：對齊後長的最寬 8.5+4=12.5（DD 3）、短的 4.5+3=7.5
            Eq(Rules.ChooseForm(aligned, 13f, Meas), LabelForm.Normal, "長的放得下：照設定（長）");
            Eq(Rules.ChooseForm(aligned, 10f, Meas), LabelForm.Short, "長的放不下：整框換短");
            Eq(Rules.ChooseForm(aligned, 5f, Meas), LabelForm.Short, "短的也放不下：照短的伸出去（沒有前綴，不拆）");
            Eq(string.Join(" / ", Rules.Rows(aligned, LabelForm.Short).Select(l => l.Text)), "良好 / " + aligned[1].Short + " / " + aligned[2].Short, "換短畫的是短的對齊");
            // 實際的槍：繁中長
            var gun = Rules.AlignColumns(FirearmRules.GunLines(HantL, All, Gun()), 2f, Meas);
            Eq(gun.Count(l => l.Kind == LineKind.Columns && l.Text.Contains("<pos=")), 3, "槍的三行都對齊了");
            Check(gun.Where(l => l.Kind == LineKind.Columns).Select(l => Regex.Match(l.Text, @"<pos=[0-9.]+>").Value).Distinct().Count() == 1, "三行的第二欄同一個位置（長）");
            Check(gun.Where(l => l.Kind == LineKind.Columns).Select(l => Regex.Match(l.Short, @"<pos=[0-9.]+>").Value).Distinct().Count() == 1, "三行的第二欄同一個位置（短）");
            // 第一欄是火力 30、可靠 15（5 個字）、工學 8（4 個字）：最寬 5＋間距 2＝7（第二欄的後坐 10 不算）
            Eq(Regex.Match(gun.First(l => l.Kind == LineKind.Columns).Text, @"<pos=([0-9.]+)>").Groups[1].Value, "7", "長的位置：照第一欄最寬的（第二欄不算）");
        }

        /// <summary>槍械模組的加減。</summary>
        static void ModLinesTest()
        {
            string Z = Rules.ItemSeparator.ToString();
            string M(Strings s, int[] p, int[] f) => string.Join(" / ", (FirearmRules.ModLines(s, p, f) ?? new List<Line>()).Select(l => l.Text.Replace(Z, "·") + "[" + l.Color + "]"));
            // 變倍瞄準鏡
            string MS(Strings s, int[] p, int[] f) => string.Join(" / ", (FirearmRules.ModLines(s, p, f) ?? new List<Line>()).Select(l => l.Short.Replace(Z, "·") + "[" + l.Color + "]"));
            // 決定 685：長前綴時用兩個字的短詞，短的另外存在 Short
            Eq(M(HantL, FirearmRules.ExampleModPercent, FirearmRules.ExampleModFixed), "風格+·精準+[Green] / 工學-[Orange]", "變倍瞄準鏡（長）：加一行綠、減一行橘");
            Eq(MS(HantL, FirearmRules.ExampleModPercent, FirearmRules.ExampleModFixed), "風+·準+[Green] / 工-[Orange]", "變倍瞄準鏡（短）");
            Eq(M(EnL, FirearmRules.ExampleModPercent, FirearmRules.ExampleModFixed), "Style+·Acc+[Green] / Ergo-[Orange]", "英文（長）");
            Eq(MS(EnL, FirearmRules.ExampleModPercent, FirearmRules.ExampleModFixed), "ST+·AC+[Green] / ER-[Orange]", "英文（短）");
            Eq(M(HansL, FirearmRules.ExampleModPercent, FirearmRules.ExampleModFixed), "风格+·精准+[Green] / 工效-[Orange]", "簡中（長）");
            Eq(M(Hant, FirearmRules.ExampleModPercent, FirearmRules.ExampleModFixed), "風+·準+[Green] / 工-[Orange]", "設定是短前綴：Text 就是短的");
            Eq(MS(HantL, new[] { 0, 0, 0, 0, 0, 0 }, new[] { 0, 10, 0, 0, 5, 0 }), "風+·工+[Green]", "只有固定加成（雙管槍托這種）、只有加：只有綠的那行");
            Eq(MS(HantL, new[] { -50, 0, -35, 0, 0, 0 }, new[] { 0, 0, 0, 0, 0, 0 }), "火-·靠-[Orange]", "只有減：只有橘的那行");
            Eq(M(HantL, new int[6], new int[6]), "", "都沒有：沒有行");
            Check(FirearmRules.ModLines(HantL, new int[6], new int[6]) == null, "都沒有回 null");
            Eq(MS(HantL, new[] { 10, 0, 0, 0, 0, 0 }, new[] { -2, 0, 0, 0, 0, 0 }), "火+[Green] / 火-[Orange]", "同一項正負不同（別的 mod）：兩行都寫（Claude 定的）");
            Eq(M(HantL, new[] { 1, 1, 1, 1, 1, 1 }, new int[6]), "火力+·風格+·可靠+·後坐+·工學+·精準+[Green]", "六項照遊戲提示框的順序");
            var lines = FirearmRules.ModLines(HantL, FirearmRules.ExampleModPercent, FirearmRules.ExampleModFixed);
            Check(lines.All(l => l.Kind == LineKind.Items && l.Wraps && l.Prefix == null && l.Text != l.Short), "一串項目的行：照「長文字換行」換、沒有前綴、長短不同");
            // 長的有一行放不下就整框換短；短的還放不下才換行
            Func<string, bool, float> w1 = (t, r) => t.Replace(Z, "").Length;
            Eq(Rules.ChooseForm(lines, 6f, w1), LabelForm.Normal, "「風格+精準+」6 個字放得下：長");
            Eq(Rules.ChooseForm(lines, 5f, w1), LabelForm.Short, "放不下：整框（兩行）換短");
            Eq(string.Join(" / ", Rules.WithWrappedLines(Rules.Rows(lines, LabelForm.Short), 2f, w1).Select(l => l.Text.Replace(Z, "·"))), "風+ / 準+ / 工-", "短的還放不下：在項目之間換行");
            // 同一框裡有前綴的行要拆兩行（LabelForm.Split）時，加減那兩行用短的（Split 對沒有前綴的行照 Short 畫）
            var heat = Line.Prefixed("熱度", "熱", "45%", LineColor.Red);
            var withHeat = new List<Line> { heat }.Concat(lines).ToList();
            Eq(Rules.ChooseForm(withHeat, 3f, w1), LabelForm.Split, "熱度短的「熱 45%」也放不下：拆兩行");
            Eq(string.Join(" / ", Rules.Rows(withHeat, LabelForm.Split).Select(l => l.Text.Replace(Z, "·"))), "熱 / 45% / 風+·準+ / 工-", "拆兩行時加減那兩行用短的");
            // 只有減的那行放不下長前綴也整框換短（加的那行一起換）
            var wide = FirearmRules.ModLines(HantL, new[] { 0, 1, 0, 0, -1, 0 }, new int[6]);
            Func<string, bool, float> onlyMinusWide = (t, r) => t.Replace(Z, "") == "工學-" ? 99f : t.Replace(Z, "").Length;
            Eq(Rules.ChooseForm(wide, 6f, onlyMinusWide), LabelForm.Short, "只有減的那行放不下：整框換短");
            Eq(string.Join(" / ", Rules.Rows(wide, LabelForm.Short).Select(l => l.Text)), "風+ / 工-", "兩行都畫短的");
            Check(!lines.Any(l => l.Text.Contains('\u2212')), "負號是 ASCII 的 -");
            // 換行只在項目之間斷
            Func<string, float> len = s => s.Replace(Z, "").Length;
            Eq(string.Join("|", Rules.WrapItems("ST+" + Z + "AC+" + Z + "RL+", 6f, len)), "ST+" + Z + "AC+|RL+", "放不下時在項目之間斷，同一行的項目照舊夾分隔");
            Eq(string.Join("|", Rules.WrapItems("ST+" + Z + "AC+", 6f, len)), "ST+" + Z + "AC+", "放得下：一行");
            Eq(string.Join("|", Rules.WrapItems("ST+" + Z + "AC+", 2f, len)), "ST+|AC+", "一項本身比一行寬：自己一行、伸出去（不從中間斷）");
            Eq(string.Join("|", Rules.WrapItems("", 2f, len)), "", "空的：照舊一行");
            Eq(string.Join("|", Rules.WrapItems("ST+", float.PositiveInfinity, len)), "ST+", "寬度無限大：照舊一行");
            var rows = Rules.WithWrappedLines(new List<Line> { Line.Items("風+" + Z + "靠+" + Z + "準+", "風+" + Z + "靠+" + Z + "準+", LineColor.Green) }, 4f, (s, r) => s.Replace(Z, "").Length);
            Eq(string.Join("|", rows.Select(r => r.Text.Replace(Z, "·"))), "風+·靠+|準+", "WithWrappedLines 對 Items 用 WrapItems（不把「風」「+」斷開）");
            Check(rows.All(r => r.Color == LineColor.Green && r.Kind == LineKind.Items && !r.Wraps), "換好的每一段：同一個顏色、種類、不再換");
        }

        /// <summary>3D 印表機的行序：原因 → 晶片名 → 剩幾天。</summary>
        static void PrinterLines()
        {
            var m = new MachineInfo { Reason = Reason.None, Power = PowerKind.Battery, Energy = 50, HasProgress = true, ProgressCurrent = 10, ProgressTarget = 50, ProgressSpeed = 20, ChipName = "紅點" };
            Eq(Join(Rules.MachineLines(HantL, m, All)), "紅點 / 剩2天 / 50kJ", "運作中：晶片名在剩幾天上面");
            m.Reason = Reason.NoInput;
            Eq(Join(Rules.MachineLines(HantL, m, All)), "缺料 / 紅點 / 50kJ", "有原因：原因第一行、晶片名在它下面（今晚不會動，不寫剩幾天）");
            var lines = Rules.MachineLines(HantL, m, All);
            Check(lines[0].IsReason && !lines[1].IsReason && lines[1].Color == LineColor.NameBlue, "晶片名不是原因行、淡藍");
            Eq(Join(Rules.MachineLines(HantL, m, new Display { MachineReason = false, MachineProgress = false })), "紅點 / 50kJ", "不看「顯示原因」「顯示進度」");
            Eq(Join(Rules.MachineLines(HantL, m, new Display { ChipNames = false })), "缺料 / 50kJ", "跟「顯示3D印表機晶片名稱」");
            m.ChipName = null;
            m.Reason = Reason.NoChip;
            Eq(Join(Rules.MachineLines(HantL, m, All)), "缺晶片 / 50kJ", "沒插晶片：只有原因");
            m.Reason = Reason.NoRecipe;
            Eq(Join(Rules.MachineLines(HantL, m, All)), "未選配方 / 50kJ", "沒選配方的可編程晶片：只有原因（MachineRules 不填晶片名）");
            m.Reason = Reason.None;
            m.ChipName = ".22槍×2";
            var heat = Rules.WithExtras(Rules.MachineLines(HantL, m, All), HantL, new ItemExtras { Stolen = true, Heat = 45 }, All);
            Eq(Join(heat), "熱度 45% / .22槍×2 / 剩2天 / 50kJ", "熱度在最上面（晶片名不是原因行，熱度不會插到它下面）");
            Check(Display.AllOff().ChipNames == false && Display.AllOff().ChipHave == ChipHaveMode.Off && !Display.AllOff().AmmoCodes && !Display.AllOff().GunStats
                && !Display.AllOff().GunCondition && !Display.AllOff().GunSuppressor && !Display.AllOff().GunSize && !Display.AllOff().GunCaliber && Display.AllOff().GunModEffects == GunModEffectsMode.Off, "全關的一份：槍械頁都關（1.13.0 加口徑、加減改三選一）");
            var d = new Display();
            Check(d.ChipNames && d.ChipHave == ChipHaveMode.WithProgrammable && d.AmmoCodes && d.GunStats && d.GunCondition && d.GunSuppressor && d.GunSize && d.GunCaliber
                && d.GunModEffects == GunModEffectsMode.All, "Display 的預設：槍械頁全開、「已有」含可編程、加減是全部");
        }

        /// <summary>槍械頁：第 9 頁、8 列、預設、讀寫、恢復預設、不影響快照、不變灰。</summary>
        static void FirearmSettings()
        {
            Eq((int)SettingPage.Firearms, 9, "槍械頁是第 9 頁（從 0 數，掃描器前面）");
            Eq((int)SettingPage.Scanners, 10, "掃描器頁變第 10 頁");
            var page = SettingDefs.All.Where(d => d.Page == SettingPage.Firearms).ToList();
            Eq(string.Join(",", page.Select(d => d.Key)),
                "ShowPrinterChipNames,ShowPrinterChipHaveOne,ShowAmmoCodes,ShowFirearmCaliber,ShowFirearmStats,ShowFirearmCondition,ShowFirearmSuppressor,ShowFirearmSize,ShowGunModEffects",
                "9 列的順序（1.13.0 在彈藥下面加口徑）");
            Eq(page[0].Index, SettingDefs.RatGenesShown.Index + 1, "接在老鼠頁後面");
            Eq(page[page.Count - 1].Index + 1, SettingDefs.RequireAquaScan.Index, "掃描器頁接在後面");
            foreach (var d in page)
            {
                if (d.Key == "ShowPrinterChipHaveOne")
                {
                    Check(d.IsChoice && d.NameOf(d.Default) == "WithProgrammable", "「已有」三選一、預設含可編程");
                    Eq(string.Join(",", d.Choices), "Off,ChipsOnly,WithProgrammable", "「已有」存的名稱");
                }
                else if (d.Key == "ShowGunModEffects")
                {
                    // 1.13.0：開關改成三選一，預設全部（等於以前的開）
                    Check(d.IsChoice && d.NameOf(d.Default) == "All", "槍械模組的加減：三選一、預設全部");
                    Eq(string.Join(",", d.Choices), "Off,BestOnly,All", "槍械模組的加減存的名稱");
                }
                else Check(d.IsToggle && d.Default == 1, $"{d.Key}：開關、預設開");
                Check(!SettingDefs.AffectsSnapshot(d), $"{d.Key}：只管資訊框的字，不丟快照");
                Check(SettingDeps.IsEnabled(d, x => 0), $"{d.Key}：不變灰");
                var problems = new List<string>();
                var v = SettingValues.Parse(new Dictionary<string, string> { ["KeyMode"] = "Hold" }, problems);
                Check(v.Get(d) == d.Default && problems.Count == 0, $"{d.Key}：舊的 settings.json 沒有這個 key，用預設、不算問題");
                v.Set(d, d.IsToggle ? 0 : 1);
                foreach (SettingPage p in Enum.GetValues(typeof(SettingPage)))
                    if (p != SettingPage.Firearms) v.ResetPage(p);
                Check(v.Get(d) != d.Default, $"{d.Key}：恢復別頁不動它");
                Eq(v.ResetPage(SettingPage.Firearms), 1, $"{d.Key}：恢復槍械頁，只改了它");
            }
            var bad = SettingValues.Parse(new Dictionary<string, string> { ["ShowPrinterChipHaveOne"] = "Always" }, new List<string>());
            Eq(bad.Get(SettingDefs.ShowPrinterChipHaveOne), (int)ChipHaveMode.WithProgrammable, "「已有」壞值退回預設");
            foreach (var (lang, tab) in new[] { (Lang.En, "Firearms"), (Lang.ZhHans, "枪械"), (Lang.ZhHant, "槍械") })
            {
                Loc.Use(lang);
                Eq(SettingDefs.PageLabel(SettingPage.Firearms), tab, $"{lang} 槍械頁的名稱");
            }
            Loc.Use(Lang.En);
        }

        /// <summary>9 份 csv 的新字、en／zh／zh-Hant 逐字照決定 670～676 的定稿、說明的例子、遊戲的字。</summary>
        static void FirearmWords()
        {
            var csvs = AllCsvs();
            var newKeys = new List<string> { "ui_tab_firearms", "opt_chips_only", "opt_with_programmable", "info_chip_projectile", "info_chip_casing", "info_chip_primer", "info_chip_have_one",
                "info_prefix_gun_size", "info_gun_suppressor", "info_gun_suppressor_makeshift" };
            foreach (var k in new[] { "printer_chip_names", "printer_chip_have_one", "ammo_codes", "firearm_stats", "firearm_condition", "firearm_suppressor", "firearm_size", "gun_mod_effects" })
            {
                newKeys.Add("cfg_" + k);
                newKeys.Add("cfg_" + k + "_tip");
            }
            foreach (var k in new[] { "pistol", "makeshift_rds", "toy_laser", "small_bottle", "springs", "beer_bottle", "wine_bottle", "rds", "laser_sight", "silencer",
                "db_stock", "db_grip", "foregrip", "compact_scope", "variable_scope", "reflex", "barrel", "22_mag", "22_mag_ext", "22_mag_high", "10_mag", "10_mag_ext",
                "10_mag_high", "nestfire", "ironcraft", "stinger", "decker", "gun_part", "shotgun", "box_cutter", "kitchen_knife", "hatchet", "cleaver", "combat_knife", "machete" })
                newKeys.Add("info_chip_" + k);
            foreach (var k in new[] { "firepower", "style", "reliability", "recoil", "ergonomics", "accuracy" })
            {
                newKeys.Add("info_gun_stat_" + k + "_short");
                newKeys.Add("info_gun_stat_" + k + "_long");
            }
            foreach (var k in new[] { "new", "excellent", "good", "fair", "poor" }) newKeys.Add("info_gun_condition_" + k);
            Eq(newKeys.Count, 16 + 10 + 35 + 12 + 5, "新 key 78 個（審查後加晶片自己的「已有」info_chip_have_one）");
            foreach (var l in AllLangs)
                foreach (var k in newKeys)
                    Check(csvs[l].TryGetValue(k, out var v) && v.Trim().Length > 0, $"{l}.csv 有 {k}");
            // 定稿
            var final = new Dictionary<string, (string en, string zh, string hant)>
            {
                ["cfg_printer_chip_names"] = ("Show 3D Printer Chip names", "显示3D打印机芯片名称", "顯示3D印表機晶片名稱"),
                ["cfg_printer_chip_names_tip"] = ("Show a short name of what a 3D Printer Chip prints, for example {0}. A 3D Printer also shows the chip inside it.",
                    "在3D打印机芯片上显示它打印的东西的简称，例如{0}。3D打印机上也显示里面的芯片。", "在3D印表機晶片上顯示它印的東西的簡稱，例如{0}。3D印表機上也顯示裡面的晶片。"),
                ["cfg_printer_chip_have_one"] = ("Show \"Have\" on 3D Printer Chips", "显示3D打印机芯片的“已有”", "顯示3D印表機晶片的「已有」"),
                ["cfg_printer_chip_have_one_tip"] = ("Mark a 3D Printer Chip a customer is selling with {0} when your store already has the same chip.\nOff = don't show\nChips only = only an actual chip counts\n+ Programmable = a recipe saved on a Programmable 3D Printer Chip also counts",
                    "客人卖的3D打印机芯片，店里已经有同一种时标出{0}。\n不显示＝不标\n只算芯片＝店里要有那枚芯片\n含可编程＝可编程3D打印机芯片存着的配方也算",
                    "客人賣的3D印表機晶片，店裡已經有同一種時標出{0}。\n不顯示＝不標\n只算晶片＝店裡要有那片晶片\n含可編程＝可編程3D印表機晶片存著的配方也算"),
                ["opt_chips_only"] = ("Chips only", "只算芯片", "只算晶片"),
                ["opt_with_programmable"] = ("+ Programmable", "含可编程", "含可編程"),
                ["cfg_ammo_codes"] = ("Show ammo caliber and type", "显示弹药的口径与种类", "顯示彈藥的口徑與種類"),
                // 第一句決定 689（2026-12-19 重測後）拿掉彈藥復裝機，取代決定 672、682 的寫法
                ["cfg_ammo_codes_tip"] = ("Show the caliber and type on ammunition, projectiles and casings, for example {0} or {1}.\nAP = armor-piercing, NL = non-lethal or less-than-lethal, HE = high explosive, AB = airburst, G = gauge",
                    "在弹药、弹头与弹壳上显示口径与种类，例如{0}、{1}。\nAP＝穿甲、NL＝非致命或低致命、HE＝高爆、AB＝空炸、G＝号（霰弹）",
                    "在彈藥、彈頭與彈殼上顯示口徑與種類，例如{0}、{1}。\nAP＝穿甲、NL＝非致命或低致命、HE＝高爆、AB＝空炸、G＝號（霰彈）"),
                ["cfg_firearm_stats"] = ("Show firearm stats", "显示枪械数值", "顯示槍械數值"),
                ["cfg_firearm_stats_tip"] = ("Show a firearm's Firepower, Style, Reliability, Recoil Control, Ergonomics and Accuracy. Green means higher than the firearm's base value, orange lower.",
                    "在枪械上显示火力、风格、可靠性、后坐力控制、人机工效、精准度。比枪械原本的值高是绿字，低是橙字。",
                    "在槍械上顯示火力、風格、可靠性、後坐力控制、人體工學、精準度。比槍械原本的值高是綠字，低是橘字。"),
                ["cfg_firearm_condition"] = ("Show firearm condition", "显示枪械状态", "顯示槍械狀態"),
                ["cfg_firearm_condition_tip"] = ("Show a firearm's condition, for example {0}.", "在枪械上显示状态，例如{0}。", "在槍械上顯示狀態，例如{0}。"),
                ["cfg_firearm_suppressor"] = ("Show firearm suppressor", "显示枪械的消音器", "顯示槍械的消音器"),
                ["cfg_firearm_suppressor_tip"] = ("Show the suppressor on a firearm, for example {0}.", "在枪械上显示装着的消音器，例如{0}。", "在槍械上顯示裝著的消音器，例如{0}。"),
                ["cfg_firearm_size"] = ("Show firearm size", "显示枪械大小", "顯示槍械大小"),
                ["cfg_firearm_size_tip"] = ("Show a firearm's size, for example {0}: how many squares it takes up, gun mods included.", "在枪械上显示大小，例如{0}：占几格，包含装上的枪械模组。",
                    "在槍械上顯示大小，例如{0}：佔幾格，包含裝上的槍械模組。"),
                ["cfg_gun_mod_effects"] = ("Show gun mod effects", "显示枪械模组的加减", "顯示槍械模組的加減"),
                // 1.13.0 改三選一，說明後面加三個選項各一行
                ["cfg_gun_mod_effects_tip"] = ("Show which stats a gun mod raises and lowers, for example {0} in green and {1} in orange. The words are the firearm stat prefixes.\nOff = don't show\nBest only = the stat it raises the most. If Style ties with another stat, the other one is shown\nAll = every stat it raises or lowers",
                    "显示枪械模组让哪几项数值变好、变差，例如绿字{0}、橙字{1}。字是枪械数值的前缀。\n不显示＝不显示\n只写最好的＝提高最多的一项，一样高时风格排最后\n全部＝变好、变差的每一项", "顯示槍械模組讓哪幾項數值變好、變差，例如綠字{0}、橘字{1}。字是槍械數值的前綴。\n不顯示＝不顯示\n只寫最好的＝提高最多的一項，一樣高時風格排最後\n全部＝變好、變差的每一項"),
                ["ui_tab_firearms"] = ("Firearms", "枪械", "槍械"),
            };
            // 晶片的「已有」（審查後另開的 key）：英文、中文和卡帶同一個字，日文、法文晶片自己的字；卡帶的字不動
            foreach (var (l, want) in new[] { ("en", "Have"), ("zh", "已有"), ("zh-Hant", "已有"), ("ru", "Есть"), ("de", "Vorh."), ("es", "Tienes"), ("pl", "Masz"), ("ja", "同種有"), ("fr", "Déjà") })
                Eq(csvs[l]["info_chip_have_one"], want, $"{l} 晶片的「已有」");
            foreach (var l in new[] { "zh", "zh-Hant" })
                Eq(csvs[l]["info_chip_have_one"], csvs[l]["info_cassette_have_one"], $"{l} 晶片與卡帶的「已有」同一個字");
            Eq((csvs["en"]["info_cassette_have_one"], csvs["ja"]["info_cassette_have_one"], csvs["fr"]["info_cassette_have_one"]), ("Have one", "同曲あり", "Déjà en stock"), "卡帶的字不動");
            foreach (var (l, q) in new[] { ("en", "\"Have\""), ("ru", "«Есть»"), ("de", "„Vorh.“"), ("ja", "「同種有」"), ("fr", "« Déjà »"), ("es", "«Tienes»"), ("pl", "„Masz”") })
                Check(csvs[l]["cfg_printer_chip_have_one"].Contains(q), $"{l} 設定名稱引號裡是晶片上的字");
            foreach (var kv in final)
            {
                Eq(csvs["en"][kv.Key], kv.Value.en, $"en {kv.Key}（定稿）");
                Eq(csvs["zh"][kv.Key], kv.Value.zh, $"zh {kv.Key}（定稿）");
                Eq(csvs["zh-Hant"][kv.Key], kv.Value.hant, $"zh-Hant {kv.Key}（定稿）");
            }
            // 佔位符：每個語言的說明和英文一樣（locale_check 也查；這裡另外確認 Tips 填得完）
            try
            {
                foreach (var l in AllLangs)
                {
                    var s = LangStrings.For(l);
                    foreach (var d in SettingDefs.All.Where(x => x.Page == SettingPage.Firearms))
                    {
                        string tip = d.Tip(s);
                        Check(!string.IsNullOrWhiteSpace(tip) && !tip.Contains('{') && !tip.StartsWith("cfg_", StringComparison.Ordinal), $"{l} {d.Key} 的說明填完");
                        Check(!tip.Contains(Rules.ItemSeparator), $"{l} {d.Key} 的說明沒有零寬空格");
                    }
                    Eq(SettingDefs.ShowPrinterChipNames.Tip(s), csvs[l]["cfg_printer_chip_names_tip"].Replace("{0}", csvs[l]["info_chip_rds"]), $"{l} 晶片名稱：{{0}}＝紅點的短名");
                    Eq(SettingDefs.ShowPrinterChipHaveOne.Tip(s), csvs[l]["cfg_printer_chip_have_one_tip"].Replace("{0}", csvs[l]["info_chip_have_one"]), $"{l} 已有：{{0}}＝晶片的「已有」（info_chip_have_one）");
                    Eq(s.ChipHaveOne, csvs[l]["info_chip_have_one"], $"{l} Strings.ChipHaveOne 是晶片自己的 key");
                    Eq(FirearmRules.ChipLines(s, ChipLabel.None, true)[0].Text, csvs[l]["info_chip_have_one"], $"{l} 晶片上畫的「已有」用晶片自己的 key");
                    // 說明的換行與佔位符數和英文一樣（locale_check 也查佔位符；這裡另外數 \n）
                    foreach (var k in newKeys.Where(k => k.StartsWith("cfg_", StringComparison.Ordinal)))
                    {
                        Eq(csvs[l][k].Count(c => c == '\n'), csvs["en"][k].Count(c => c == '\n'), $"{l} {k} 的換行數和英文一樣");
                        Eq(Regex.Matches(csvs[l][k], @"\{\d\}").Count, Regex.Matches(csvs["en"][k], @"\{\d\}").Count, $"{l} {k} 的佔位符數和英文一樣");
                    }
                    Eq(SettingDefs.ShowAmmoCodes.Tip(s), csvs[l]["cfg_ammo_codes_tip"].Replace("{0}", ".22AP").Replace("{1}", "12G"), $"{l} 彈藥：{{0}}＝.22AP、{{1}}＝12G");
                    Eq(SettingDefs.ShowFirearmCondition.Tip(s), csvs[l]["cfg_firearm_condition_tip"].Replace("{0}", csvs[l]["info_gun_condition_good"]), $"{l} 狀態：{{0}}＝良好");
                    Eq(SettingDefs.ShowFirearmSuppressor.Tip(s), csvs[l]["cfg_firearm_suppressor_tip"].Replace("{0}", csvs[l]["info_gun_suppressor_makeshift"]), $"{l} 消音器：{{0}}＝簡易消音器");
                    Eq(SettingDefs.ShowFirearmSize.Tip(s), csvs[l]["cfg_firearm_size_tip"].Replace("{0}", csvs[l]["info_prefix_gun_size"] + " 14"), $"{l} 大小：{{0}}＝大小 14");
                    Eq(SettingDefs.ShowGunModEffects.Tip(s), csvs[l]["cfg_gun_mod_effects_tip"]
                        .Replace("{0}", csvs[l]["info_gun_stat_style_long"] + "+" + csvs[l]["info_gun_stat_accuracy_long"] + "+")
                        .Replace("{1}", csvs[l]["info_gun_stat_ergonomics_long"] + "-"), $"{l} 槍械模組：{{0}}＝風格+精準+、{{1}}＝工學-（長前綴）");
                    Eq(SettingDefs.ShowFirearmStats.Tip(s), csvs[l]["cfg_firearm_stats_tip"], $"{l} 槍械數值的說明沒有佔位符");
                    Eq(string.Join("｜", SettingDefs.ShowPrinterChipHaveOne.ChoiceLabels.Select(f => f())),
                        string.Join("｜", csvs[l]["opt_dont_show"], csvs[l]["opt_chips_only"], csvs[l]["opt_with_programmable"]), $"{l} 「已有」三選一的字");
                    Eq(SettingDefs.PageLabel(SettingPage.Firearms), csvs[l]["ui_tab_firearms"], $"{l} 槍械頁的名稱");
                    Eq(s.Chips.Length, 36, $"{l} 36 個短名");
                    Check(s.Short.GunStats.All(x => x.Length > 0 && x.Length <= 2), $"{l} 短前綴一兩個字");
                    Eq(s.Short.GunStats.Distinct().Count(), 6, $"{l} 六個短前綴不重複");
                    Eq(s.Chips.Skip(1).Distinct().Count(), 35, $"{l} 35 個短名不重複（.22 手槍兩種共用一個）");
                }
                Eq(Tips.PrinterChipNames(LangStrings.For(Lang.ZhHant)), "在3D印表機晶片上顯示它印的東西的簡稱，例如紅點。3D印表機上也顯示裡面的晶片。", "zh-Hant 晶片名稱填好");
                Eq(Tips.GunModEffects(LangStrings.For(Lang.ZhHant)), "顯示槍械模組讓哪幾項數值變好、變差，例如綠字風格+精準+、橘字工學-。字是槍械數值的前綴。\n不顯示＝不顯示\n只寫最好的＝提高最多的一項，一樣高時風格排最後\n全部＝變好、變差的每一項",
                    "zh-Hant 槍械模組填好（1.13.0 加三個選項）");
                Eq(Tips.GunModEffects(LangStrings.For(Lang.En)),
                    "Show which stats a gun mod raises and lowers, for example Style+Acc+ in green and Ergo- in orange. The words are the firearm stat prefixes.\nOff = don't show\nBest only = the stat it raises the most. If Style ties with another stat, the other one is shown\nAll = every stat it raises or lowers", "en 槍械模組填好");
                Eq(Tips.FirearmSize(LangStrings.For(Lang.ZhHant)), "在槍械上顯示大小，例如大小 14：佔幾格，包含裝上的槍械模組。", "zh-Hant 大小填好");
                Eq(Tips.FirearmSuppressor(LangStrings.For(Lang.ZhHant)), "在槍械上顯示裝著的消音器，例如簡易消音器。", "zh-Hant 消音器填好");
                Eq(Tips.FirearmCondition(LangStrings.For(Lang.ZhHant)), "在槍械上顯示狀態，例如良好。", "zh-Hant 狀態填好");
                Eq(Tips.AmmoCodes(LangStrings.For(Lang.ZhHans)), "在弹药、弹头与弹壳上显示口径与种类，例如.22AP、12G。\nAP＝穿甲、NL＝非致命或低致命、HE＝高爆、AB＝空炸、G＝号（霰弹）", "zh 彈藥填好");
            }
            finally
            {
                LangStrings.For(Lang.En);
            }
            // 遊戲的字（build/game-text 讀得到時）：長前綴、大小、狀態照抄 mech_*；消音器照抄 item_silencer*（Item 表）
            string gameText = Path.GetFullPath(Path.Combine(SourceDir(), "..", "..", "..", "..", "build", "game-text"));
            if (!Directory.Exists(gameText)) { Console.WriteLine("（沒有 build/game-text：槍的字只比 csv）"); return; }
            Dictionary<string, string> Table(string code, string file)
            {
                string path = Path.Combine(gameText, code, file + ".json");
                if (!File.Exists(path)) return null;
                using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
                var d = new Dictionary<string, string>();
                foreach (var p in doc.RootElement.EnumerateObject())
                    if (p.Value.ValueKind == System.Text.Json.JsonValueKind.String) d[p.Name] = p.Value.GetString();
                return d;
            }
            foreach (var l in new[] { "en", "zh", "ru", "de", "ja", "fr", "es", "pl" })
            {
                var mech = Table(l, "Mechanic");
                var item = Table(l, "Item");
                if (mech == null || item == null) continue;
                foreach (var (stat, key) in new[] { ("firepower", "mech_gun_firepower"), ("style", "mech_gun_style"), ("reliability", "mech_gun_reliability"), ("recoil", "mech_gun_recoil"),
                    ("ergonomics", "mech_gun_ergonomics"), ("accuracy", "mech_gun_accuracy") })
                {
                    string lng = csvs[l]["info_gun_stat_" + stat + "_long"].TrimEnd('.');
                    Check(mech[key].IndexOf(lng, StringComparison.OrdinalIgnoreCase) >= 0, $"{l} {stat} 的長前綴「{lng}」是遊戲的「{mech[key]}」裡的字");
                    Check(csvs[l]["info_gun_stat_" + stat + "_long"].Length <= 7, $"{l} {stat} 的長前綴是短詞");
                }
                Eq(csvs[l]["info_prefix_gun_size"], mech["mech_gun_size"], $"{l} 大小照抄遊戲的 mech_gun_size");
                foreach (var c in new[] { "new", "excellent", "good", "fair", "poor" })
                    Eq(csvs[l]["info_gun_condition_" + c], mech["mech_condition_equip_" + c], $"{l} 狀態 {c} 照抄遊戲");
                Eq(csvs[l]["info_gun_suppressor"], item["item_silencer_name"], $"{l} 消音器照抄遊戲的 item_silencer_name");
                Eq(csvs[l]["info_gun_suppressor_makeshift"], item["item_silencer_makeshift_name"], $"{l} 簡易消音器照抄遊戲的 item_silencer_makeshift_name");
            }
        }

        /// <summary>
        /// 晶片上的字都放得進一格：照遊戲字型量的每個字的寬（tools/chip_widths.py --write 產生的 chip_font_widths.json：西文字型 NotoSans-Medium SDF、
        /// 日文字型 NotoSansJP；中文用日文字型估）加總，乘中字級 4.5，要 ≤ 一格 16 − 左內距（Rules.Padding 的一邊）＋ 容差 0.1＝15.425：右邊那片的資訊框從它那格的左緣開始畫、
        /// 蓋掉我們的右內距沒關係，字在那格的左緣之前畫完就看得到（照實機截圖 20261219205637 校正：「Shotgu」15.38 整個看得到、「Machet」16.04 的 t 被切掉一半）。
        /// 量的字：info_chip_*（表的短名、彈頭／彈殼／底火、晶片的「已有」）、子彈代碼與口徑（8 種語言一樣）、「×2」，中文也算。讀不到 json（公開 repo）時跳過。
        /// </summary>
        static void ChipWidthsTest()
        {
            string path = Path.Combine(SourceDir(), "chip_font_widths.json");
            if (!File.Exists(path)) { Console.WriteLine("（沒有 chip_font_widths.json：晶片的字寬不量；在私人 repo 跑 tools/chip_widths.py --write 產生）"); return; }
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
            Dictionary<string, double> Tab(string name) => doc.RootElement.GetProperty(name).EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetDouble());
            var western = Tab("western");
            var japanese = Tab("japanese");
            float size = Rules.FontSize(TextSize.Medium);
            float available = 16f - size * Rules.PaddingRatio + 0.1f;
            Eq(Math.Round(available, 3), 15.425, "上限 15.425（一格 16 − 左內距 0.675 ＋ 容差 0.1）");
            Eq(doc.RootElement.GetProperty("limitSlack").GetDouble(), 0.1, "工具和離線測試的容差一樣");
            // 校正依據（截圖 20261219205637）：Shotgu 放得下、Machet 放不下
            double W(string t) => t.Sum(ch => western[ch.ToString()]) * size;
            Check(W("Shotgu") <= available && W("Machet") > available, $"截圖的校正：Shotgu {W("Shotgu"):0.00} 放得下、Machet {W("Machet"):0.00} 放不下");
            Eq(doc.RootElement.GetProperty("grid").GetDouble(), 16.0, "一格 16 UI 單位（UISettings.gridSize）");
            Eq(Math.Round(doc.RootElement.GetProperty("paddingRatio").GetDouble(), 6), Math.Round((double)Rules.PaddingRatio, 6), "工具的內距比例和 Rules.PaddingRatio 一樣");
            var csvs = AllCsvs();
            // 子彈代碼與口徑：遊戲真的有的那幾種（空炸只有 25mm），和工具的 CODES（json 的 codes）同一份
            var codes = new List<string> { FirearmRules.Times2 };
            foreach (int cal in new[] { 22, 10, 12, 25 })
            {
                codes.Add(FirearmRules.CaliberText(cal));
                foreach (var t in new[] { FirearmRules.NormalAmmo, FirearmRules.ArmorPiercingAmmo, FirearmRules.NonLethalAmmo, FirearmRules.AirburstAmmo })
                    if ((t != FirearmRules.AirburstAmmo || cal == 25) && FirearmRules.AmmoCode(cal, t) is string c) codes.Add(c);
            }
            var toolCodes = doc.RootElement.GetProperty("codes").EnumerateArray().Select(x => x.GetString()).ToList();
            Eq(string.Join(",", toolCodes.OrderBy(x => x, StringComparer.Ordinal)), string.Join(",", codes.Distinct().OrderBy(x => x, StringComparer.Ordinal)), "工具和離線測試量同一份子彈代碼");
            foreach (var l in AllLangs)
            {
                bool zh = l.StartsWith("zh", StringComparison.Ordinal);
                var tab = l == "ja" || zh ? japanese : western;
                var texts = csvs[l].Where(kv => kv.Key.StartsWith("info_chip_", StringComparison.Ordinal)).Select(kv => (kv.Key, kv.Value)).ToList();
                texts.AddRange(codes.Select(c => ("代碼 " + c, c)));
                foreach (var (key, text) in texts)
                {
                    var missing = text.Where(ch => !tab.ContainsKey(ch.ToString())).Distinct().ToList();
                    if (missing.Count > 0 && l != "ja" && !zh)
                    {
                        Check(false, $"{l} {key}「{text}」有表裡沒有的字 {string.Concat(missing)}：重跑 tools/chip_widths.py --write");
                        continue;
                    }
                    // 日文字型表裡沒有的字（只收晶片上用到的字，新加的字）照全形算
                    double w = text.Sum(ch => tab.TryGetValue(ch.ToString(), out var v) ? v : 1.0) * size;
                    Check(w <= available, $"{l} {key}「{text}」寬 {w:0.00}，上限 {available:0.000}（{(zh ? "；中文用日文字型估" : "")}）");
                }
            }
            Eq(csvs["en"]["info_chip_shotgun"] + "," + csvs["en"]["info_chip_machete"], "Shotgn,Mchet", "英文：Shotgn 放得下、Machet 放不下再縮成 Mchet");
        }

        /// <summary>碰 Unity 那一半的原始碼。</summary>
        static void FirearmSource()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Code(string raw) => Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", "");
            string Src(string name) => File.ReadAllText(Path.Combine(root, "mod", "src", name));
            string reader = Code(Src("ItemReader.cs")), rules = Code(Src("MachineRules.cs")), scan = Code(Src("StoreScan.cs")), fr = Code(Src("FirearmReader.cs")),
                renderer = Code(Src("LabelRenderer.cs")), settings = Code(Src("Settings.cs"));
            // ItemReader：開關關著時連判斷都不做；晶片的「已有」與名稱經過 FirearmReader
            Check(reader.Contains("else if ((ctx.D.ChipNames || ctx.D.ChipHave != ChipHaveMode.Off) && FirearmReader.IsChip(item))"), "ItemReader：晶片的分支先看開關");
            Check(reader.Contains("else if (ctx.D.AmmoCodes && FirearmReader.IsCasing(item))") && reader.Contains("body = OneLine(FirearmReader.CasingLine(item));"),
                "ItemReader：彈殼箱、用過的彈殼跟「顯示彈藥的口徑與種類」");
            Check(fr.Contains("FirearmRules.AsksHaveOne(GeneralHelper.IsItemOwned(item), IsProgrammable(item), d.ChipHave)"), "ChipLines：可編程晶片本身不問");
            Check(reader.Contains("else if (ctx.D.AmmoCodes && FirearmReader.IsAmmo(item))") && reader.Contains("else if (ctx.D.AmmoCodes && FirearmReader.IsProjectile(item))"),
                "ItemReader：子彈、彈頭跟「顯示彈藥的口徑與種類」");
            Check(reader.Contains("FirearmRules.GunLines(ctx.S, ctx.D, FirearmReader.ReadGun(item, ctx.D))")
                && reader.Contains("else if (ctx.D.GunModEffects != GunModEffectsMode.Off && FirearmReader.IsGunMod(item))")
                && reader.Contains("body = FirearmReader.ModLines(item, ctx.S, ctx.D.GunModEffects);"),
                "ItemReader：槍與槍械模組（1.13.0 起加減是三選一，不顯示時連判斷都不做）");
            Check(reader.IndexOf("FirearmReader.IsChip(item)", StringComparison.Ordinal) < reader.IndexOf("CassetteReader.TryRead(item", StringComparison.Ordinal), "槍械的分支在卡帶前面（照特殊模組那幾種的位置）");
            Check(reader.Contains("internal bool HaveChip(string identifier, ChipHaveMode mode) => Snapshot().HasChip(identifier, mode);"), "ReadContext.HaveChip 經過這一輪的快照");
            // 晶片：自己的不問店裡
            string chipLines = Body(fr, "internal static List<Line> ChipLines(GameItem item, ReadContext ctx)");
            Check(Regex.IsMatch(chipLines, @"d\.ChipHave != ChipHaveMode\.Off && FirearmRules\.AsksHaveOne\(GeneralHelper\.IsItemOwned\(item\), IsProgrammable\(item\), d\.ChipHave\)\s*&& ctx\.HaveChip\("),
                "ChipLines：三選一不是不顯示、不是自己的才問全店");
            string label = Body(fr, "static ChipLabel Label(GameItem chip, Strings s)");
            Check(label.Contains("IsProgrammable(chip) ? ItemReader.TagString(chip, ActiveTag) : chip.identifier") && label.Contains("FirearmRules.Table(s, key)")
                && label.Contains("chip.IsTag(ReloadChipTag)") && label.Contains("FirearmRules.Product(ProductName(product))"), "Label：可編程看選用的配方、表、彈藥零件、產品名稱");
            // DirectoryMaster 只在 Temp（每個 identifier 查一次）、建了一定 Destroy
            string temp = Body(fr, "static T Temp<T>(string id, string what, Func<GameItem, T> read)");
            Eq(Regex.Matches(temp, @"\bDirectoryMaster\b").Count, 2, "DirectoryMaster 只在 Temp 叫（Has、Create）");
            Check(Regex.IsMatch(temp, @"try \{ return read\(item\); \}\s*finally \{ item\.Destroy\(\); \}"), "Temp：讀完一定 Destroy");
            foreach (var (sig, cache) in new[] { ("static (int Caliber, string Type)? AmmoOf(string ammoId)", "_ammo"), ("static ReloadPart? ReloadPartOf(string productId)", "_parts"),
                ("static string ProductName(string productId)", "_names") })
            {
                string b = Body(fr, sig);
                Check(b.Contains(cache + ".TryGetValue(") && b.Contains(cache + "[") && b.IndexOf(cache + ".TryGetValue(", StringComparison.Ordinal) < b.IndexOf("Temp(", StringComparison.Ordinal),
                    $"{sig.Split('(')[0]}：先查快取再建物品、查完記下（查不到也記）");
            }
            Check(Body(fr, "static string ProductName(string productId)").Contains("_names.Clear();"), "產品名稱照語言快取（換語言清掉）");
            // ReadGun 重用一份（審查後：每把槍每 0.25 秒不再 new）
            string readGun = Body(fr, "internal static GunInfo ReadGun(GameItem item, Display d)");
            Check(readGun.Contains("var g = _gun;") && !readGun.Contains("new GunInfo") && readGun.Contains("g.Condition = d.GunCondition ? ConditionOf(item) : -1;")
                && readGun.Contains("g.Size = d.GunSize ? ItemReader.TagInt(item, SizeTag) : 0;"), "ReadGun：重用 _gun、每個欄位都重設");
            Check(fr.Contains("static readonly GunInfo _gun = new GunInfo();"), "ReadGun 的那一份只建一次");
            // 「已有」的收集：清單＋停放的、跳過鎖著的、自己的、垃圾桶今晚清掉的不算
            string collect = Body(fr, "internal static ChipSet CollectChips(List<GameItem> store, List<GameItem> parked)");
            Check(collect.Contains("CassetteReader.TrashedItems(entry)") && collect.Contains("foreach (var item in parked) AddChip(set, item);"), "CollectChips：扣垃圾桶、加停放的");
            Check(Body(fr, "static void AddChip(ChipSet set, GameItem item)").Contains("item.IsTag(BehindLockTag) || !GeneralHelper.IsItemOwned(item)"), "AddChip：鎖著的、不是自己的不算");
            string hasChip = Body(scan, "internal bool HasChip(string identifier, ChipHaveMode mode)");
            Check(hasChip.Contains("_chips = FirearmReader.CollectChips(_all, ParkedItems);") && hasChip.Contains("_chips = new ChipSet();"), "StoreScan.HasChip：第一次問到才收集、出錯當作沒有");
            // MachineRules：3D 印表機的晶片格（3 號）、跟開關、在提早回去的前面
            string read = Body(rules, "internal static MachineInfo Read(GameItem m, ReadContext ctx)");
            int chip = read.IndexOf("if (kind == MachineKind.Printer && ctx.D.ChipNames) info.ChipName = FirearmReader.PrinterChipText(SlotItem(m, 3), ctx.S);", StringComparison.Ordinal);
            Check(chip > 0 && chip < read.IndexOf("if (kind == MachineKind.Other && !net && !noPower && !icons) return info;", StringComparison.Ordinal), "MachineRules.Read：晶片名在提早回去的前面讀");
            // LabelRenderer：對齊在 ChooseForm 前面，量字的閉包在小方法裡
            string fill = Body(renderer, "static void FillInfo(");
            int align = fill.IndexOf("lines = AlignColumnsFor(layer, lines, style);", StringComparison.Ordinal);
            Check(align > 0 && align < fill.IndexOf("ChooseFormFor(", StringComparison.Ordinal) && fill.Contains("if (Rules.HasColumnsLine(lines))"), "FillInfo：有兩欄的行才對齊、在選排法前面");
            Check(!fill.Contains("=>"), "FillInfo 本體沒有 lambda");
            Check(renderer.Contains("Rules.AlignColumns(lines, style.InfoSize * Rules.ColumnGapRatio, (s, rich) => MeasureWidth(layer, s, style.Font, style.InfoSize, rich));"), "AlignColumnsFor：資訊框的字級量");
            // Settings：槍械頁的值給 Display；1.10.0 以前的 window.tab 9 導到掃描器頁
            foreach (var (field, def) in new[] { ("ChipNames", "On(SettingDefs.ShowPrinterChipNames)"), ("ChipHave", "(ChipHaveMode)Get(SettingDefs.ShowPrinterChipHaveOne)"),
                ("AmmoCodes", "On(SettingDefs.ShowAmmoCodes)"), ("GunStats", "On(SettingDefs.ShowFirearmStats)"), ("GunCondition", "On(SettingDefs.ShowFirearmCondition)"),
                ("GunSuppressor", "On(SettingDefs.ShowFirearmSuppressor)"), ("GunSize", "On(SettingDefs.ShowFirearmSize)"), ("GunCaliber", "On(SettingDefs.ShowFirearmCaliber)"), ("GunModEffects", "(GunModEffectsMode)Get(SettingDefs.ShowGunModEffects)") })
                Check(settings.Contains(field + " = " + def + ","), $"ReadDisplay：{field}");
            Check(settings.Contains("static bool BeforeFirearms(JObject saved) => saved == null || saved[SettingDefs.ShowPrinterChipNames.Key] == null;")
                && settings.Contains("ReadWindow(_json[WindowField] as JObject, BeforeFirearms(_json[SettingsField] as JObject));"), "Settings：沒有槍械頁的 key 是 1.10.0 以前寫的");
            // FirearmRules 對外的函式都有正式程式在用（測試不是只測了沒被用到的函式；其他是它自己用的小函式）
            string prod = string.Join("\n", Directory.GetFiles(Path.Combine(root, "mod", "src"), "*.cs").Where(f => Path.GetFileName(f) != "FirearmRules.cs").Select(f => Code(File.ReadAllText(f))));
            foreach (var fn in new[] { "AmmoCode", "AmmoLine", "Table", "Reload", "ReloadKindOf", "Product", "ChipLines", "MachineText", "MachineLine", "AsksHaveOne", "IsCasingKind", "CasingLine",
                "ConditionIndex", "GunLines", "SizeLine", "ModLines" })
                Check(Regex.IsMatch(prod, @"\bFirearmRules\." + fn + @"\("), $"正式程式叫 FirearmRules.{fn}");
        }
    }
}
