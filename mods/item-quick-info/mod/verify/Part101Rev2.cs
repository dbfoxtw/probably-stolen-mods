using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 遊戲 101-Rev2 的相容：熔爐算壓縮材料的件數、印表機的未選配方、解序器認駭客空白門卡、液量照容器容量的位數（滴管）、
    /// 四台新機器沒事做的晚上不算耗電、新字串 9 種語言，和 101 才有的遊戲類別只在不內聯的小方法裡叫（原始碼）。預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void Part101Rev2()
        {
            Rev2MaterialUnits();
            Rev2Furnace();
            Rev2Printer();
            Rev2Desequencer();
            Rev2Volume();
            Rev2NewMachines();
            Rev2Words();
            Rev2Source();
        }

        /// <summary>
        /// 一個物品算幾件（照遊戲 MaterialCompactorHelper.UnitsOf）：材料本身 1 件（不看堆疊數量）、壓縮品要有 COMPACTED_MATERIAL_TAG、
        /// identifier 是那種材料的壓縮品，件數夾在 1～20；沒有 tag 的同名物品、別種材料的壓縮品 0。
        /// </summary>
        static void Rev2MaterialUnits()
        {
            Eq(MachineLogic.CompactedIdOf("scrap_metal"), "compacted_scrap_metal", "廢金屬的壓縮品");
            Eq(MachineLogic.CompactedIdOf("junk"), "compacted_junk", "垃圾的壓縮品");
            Eq(MachineLogic.CompactedIdOf("common_ore"), null, "礦沒有壓縮品");
            Eq(MachineLogic.CompactedTag, "COMPACTED_MATERIAL_TAG", "壓縮品的 tag（遊戲的常數）");
            Eq(MachineLogic.CompactedCountTag, "COMPACTED_MATERIAL_COUNT_INT", "壓縮品的件數 tag（遊戲的常數）");
            Eq(MachineLogic.MaterialUnits("scrap_metal", "scrap_metal", false, 0), 1, "散裝的廢金屬：1 件");
            Eq(MachineLogic.MaterialUnits("scrap_metal", "scrap_metal", true, 7), 1, "散裝的廢金屬就算有 tag 也是 1 件（遊戲先比 identifier）");
            Eq(MachineLogic.MaterialUnits("scrap_metal", "compacted_scrap_metal", true, 7), 7, "壓縮廢金屬 7 件");
            Eq(MachineLogic.MaterialUnits("scrap_metal", "compacted_scrap_metal", true, 20), 20, "壓縮廢金屬 20 件（上限）");
            Eq(MachineLogic.MaterialUnits("scrap_metal", "compacted_scrap_metal", true, 25), 20, "超過 20 夾在 20");
            Eq(MachineLogic.MaterialUnits("scrap_metal", "compacted_scrap_metal", true, 0), 1, "件數 0（沒有 tag 的數）夾在 1");
            Eq(MachineLogic.MaterialUnits("scrap_metal", "compacted_scrap_metal", true, -3), 1, "負數夾在 1");
            Eq(MachineLogic.MaterialUnits("scrap_metal", "compacted_scrap_metal", false, 7), 0, "沒有 COMPACTED_MATERIAL_TAG 的同名物品：不算");
            Eq(MachineLogic.MaterialUnits("scrap_metal", "compacted_junk", true, 7), 0, "壓縮垃圾不算廢金屬");
            Eq(MachineLogic.MaterialUnits("junk", "compacted_junk", true, 6), 6, "壓縮垃圾 6 件");
            Eq(MachineLogic.MaterialUnits("junk", "compacted_scrap_metal", true, 6), 0, "壓縮廢金屬不算垃圾");
            Eq(MachineLogic.MaterialUnits("scrap_metal", "metal_ingot", false, 0), 0, "別的東西：0");
            Eq(MachineLogic.MaterialUnits("common_ore", "common_ore", false, 0), 1, "礦 1 件");
        }

        /// <summary>格子裡的東西照 MachineRules.CountUnits 的加法（每個照 MaterialUnits）：identifier、有沒有 tag、tag 的數。</summary>
        static int Units(string material, params (string id, bool tag, int count)[] items) =>
            items.Sum(x => MachineLogic.MaterialUnits(material, x.id, x.tag, x.tag ? x.count : 0));

        /// <summary>
        /// 熔爐（MachineFurnace 78～80、135～136 行，101-Rev2）：廢金屬＋礦、垃圾都照件數比門檻（2、高爐 3、垃圾模組 6）。
        /// 只有壓縮品、散裝和壓縮品混合、礦照數個數。
        /// </summary>
        static void Rev2Furnace()
        {
            const bool T = true, F = false;
            int onlyPacked = Units("scrap_metal", ("compacted_scrap_metal", T, 2));
            Eq(onlyPacked, 2, "只有一個 2 件的壓縮廢金屬：2 件");
            Eq(MachineLogic.FurnaceReason(true, onlyPacked, F, F, 0, true), Reason.None, "只有壓縮品（2 件）：會動");
            Eq(MachineLogic.FurnaceReason(true, Units("scrap_metal", ("compacted_scrap_metal", T, 1)), F, F, 0, true), Reason.NoInput,
                "只有一個 1 件的壓縮品：缺料（1.8.0 以前算 1 個物品，結果一樣）");
            Eq(MachineLogic.FurnaceReason(true, Units("scrap_metal", ("compacted_scrap_metal", T, 1)), T, F, 0, true), Reason.NoInput, "高爐模組、1 件：缺料");
            int mixed = Units("scrap_metal", ("scrap_metal", F, 0), ("compacted_scrap_metal", T, 2));
            Eq(mixed, 3, "散裝 1＋壓縮 2：3 件");
            Eq(MachineLogic.FurnaceReason(true, mixed, T, F, 0, true), Reason.None, "混合 3 件、高爐模組：會動（1.8.0 以前算 2 個，誤報缺料）");
            Eq(MachineLogic.FurnaceReason(true, Units("scrap_metal", ("compacted_scrap_metal", F, 5)) + 1, F, F, 0, true), Reason.NoInput,
                "沒有 tag 的同名物品不算：只剩 1 個礦，缺料");
            Eq(MachineLogic.FurnaceReason(true, Units("scrap_metal", ("compacted_scrap_metal", T, 50)), T, F, 0, true), Reason.None, "件數夾在 20：照樣夠");
            int junk = Units("junk", ("compacted_junk", T, 6));
            Eq(junk, 6, "壓縮垃圾 6 件");
            Eq(MachineLogic.FurnaceReason(true, 0, F, T, junk, true), Reason.None, "垃圾模組、一個 6 件的壓縮垃圾：會動");
            Eq(MachineLogic.FurnaceReason(true, 0, F, T, Units("junk", ("compacted_junk", T, 3), ("junk", F, 0), ("junk", F, 0)), true), Reason.NoInput,
                "垃圾模組、壓縮 3＋散裝 2＝5 件：缺料");
            Eq(MachineLogic.FurnaceReason(true, 0, F, T, Units("junk", ("compacted_junk", T, 3), ("junk", F, 0), ("junk", F, 0), ("junk", F, 0)), false), Reason.OutputFull,
                "垃圾 6 件、廢金屬放不下：產出滿了");
            Check(MachineLogic.HasFurnaceCharge(0, F, T, junk), "產出滿了時：6 件壓縮垃圾算有料（⚠）");
            Check(!MachineLogic.HasFurnaceCharge(Units("scrap_metal", ("compacted_scrap_metal", T, 2)), T, F, 0), "高爐模組、2 件：不夠一爐（💤）");
            Eq(MachineLogic.ScrapMetalId + "," + MachineLogic.OreId + "," + MachineLogic.JunkId, "scrap_metal,common_ore,junk", "熔爐數的三種 identifier");
            // MachineRules 照遊戲數：廢金屬、垃圾用 CountUnits、礦照舊 CountIds
            string rules = File.ReadAllText(Path.Combine(SourceDir(), "..", "src", "MachineRules.cs"));
            Check(rules.Contains("f.OreCount = CountUnits(input, MachineLogic.ScrapMetalId) + CountIds(input, MachineLogic.OreId);")
                && rules.Contains("f.JunkCount = CountUnits(input, MachineLogic.JunkId);"), "熔爐：廢金屬、垃圾算件數，礦數個數");
            string count = Body(rules, "static int CountUnits(GameInventory inv, string materialId)");
            Check(count.Contains("GraphUtils.FindAllChildrenType<GameItem>(inv, x => x.identifier == materialId || x.identifier == packedId)")
                && count.Contains("bool packed = it.identifier != materialId && it.IsTag(MachineLogic.CompactedTag);")
                && count.Contains("packed ? ItemReader.TagInt(it, MachineLogic.CompactedCountTag) : 0"),
                "CountUnits：找法同遊戲、只有壓縮品才讀件數 tag（經 ItemReader.TagInt）");
        }

        /// <summary>
        /// 印表機的未選配方：晶片插著、沒有 PROGRESS_ITEM_TAG → NoRecipe（缺晶片之後、缺料之前），狀態圖示 ⚠（不是空機器的 💤，
        /// 「顯示閒置圖示」的三選一管不到）；運作中照舊。MachineRules 判到沒配方就不讀材料、CanStart、目標點數。
        /// </summary>
        static void Rev2Printer()
        {
            const string Ready = MachineLogic.StateReady, Working = MachineLogic.StateWorking;
            var Pr = MachineKind.Printer;
            Decide(Pr, new MachineFacts { State = Ready, HasChip = true, ChipHasRecipe = false }, Reason.NoRecipe, ProgressKind.None, "沒選配方的晶片：未選配方");
            Decide(Pr, new MachineFacts { State = Ready, HasChip = true, ChipHasRecipe = false, HasRequiredItems = true, CanStart = true }, Reason.NoRecipe, ProgressKind.None,
                "沒選配方的晶片：就算其他都齊也不開始（遊戲先看 PROGRESS_ITEM_TAG）");
            Decide(Pr, new MachineFacts { State = Ready, ChipHasRecipe = false }, Reason.NoChip, ProgressKind.None, "沒晶片：缺晶片（先看有沒有晶片）");
            Decide(Pr, new MachineFacts { State = Ready, HasChip = true }, Reason.NoInput, ProgressKind.None, "有配方、材料不齊：缺料（照舊）");
            Decide(Pr, new MachineFacts { State = Working, HasChip = true, ChipHasRecipe = false }, Reason.None, ProgressKind.Working, "運作中：照舊顯示進度");
            Check(new MachineFacts().ChipHasRecipe, "ChipHasRecipe 預設 true（一般的晶片都有）");
            var f = new MachineFacts { State = Ready, HasChip = true, ChipHasRecipe = false };
            var st = MachineLogic.Status(Pr, f, Reason.NoRecipe, false);
            Check(st.Icon == StatusIcon.Warning && !st.EmptyIdle && !st.Done, "未選配方：⚠（不是 💤）");
            Eq(MachineLogic.Status(Pr, new MachineFacts { State = Ready, HasChip = true, ChipHasRecipe = false, InputsEmpty = true }, Reason.NoRecipe, false).Icon,
                StatusIcon.Warning, "輸入區的事實不影響：照樣 ⚠");
            foreach (IdleIconMode idle in Enum.GetValues(typeof(IdleIconMode)))
                Eq(new IconSettings { Idle = idle }.Visible(st).Icon, StatusIcon.Warning, $"「顯示閒置圖示」{idle}：未選配方的 ⚠ 照畫");
            Check(new IconSettings { Warning = false }.Visible(st).IsEmpty, "「顯示警告圖示」關掉：不畫");
            Eq(MachineLogic.Status(Pr, new MachineFacts { State = Ready, HasChip = true, ChipHasRecipe = false, OutputCount = 2 }, Reason.NoRecipe, false).ToString(), "警告＋完成",
                "輸出區有成品：⚠＋✓");
            Eq(Rules.TonightDraw(true, Reason.NoRecipe, false, 6), 0, "未選配方的晚上不扣電");
            var info = new MachineInfo { Insufficient = true };
            MachineLogic.Judge(info, Pr, new MachineFacts { State = Ready, HasChip = true, ChipHasRecipe = false }, true, false, false);
            Eq(info.Reason, Reason.NoRecipe, "缺電也照樣先寫未選配方（別的原因優先）");
            string rules = File.ReadAllText(Path.Combine(SourceDir(), "..", "src", "MachineRules.cs"));
            int tag = rules.IndexOf("f.ChipHasRecipe = chip.IsTag(MachineProgressHelper.PROGRESS_ITEM_TAG);", StringComparison.Ordinal);
            int stop = rules.IndexOf("if (!f.ChipHasRecipe) return;", StringComparison.Ordinal);
            int need = rules.IndexOf("f.HasRequiredItems = MachineProgressHelper.HasRequiredAdditionalItems(chip,", StringComparison.Ordinal);
            int start = rules.IndexOf("f.CanStart = PrinterCanStart(chip, m, Inv(m, 1));", StringComparison.Ordinal);
            int target = rules.IndexOf("f.StartTarget = ChipTarget(chip);", StringComparison.Ordinal);
            Check(tag >= 0 && stop > tag && need > stop && start > stop && target > stop, "MachineRules：沒配方的晶片判到就停，不叫 HasRequiredAdditionalItems、CanStart、ChipTarget");
        }

        /// <summary>
        /// 解序器（MachineDesequencer.CanWriteOn，101-Rev2）：卡能寫才開始，寫不了照舊「缺鑰匙卡」⚠；駭客卡的判斷在 MachineRules（原始碼看）。
        /// </summary>
        static void Rev2Desequencer()
        {
            const string Ready = MachineLogic.StateReady;
            var D = MachineKind.Desequencer;
            Decide(D, new MachineFacts { State = Ready, HasCard = true, HasChip = true, CardWritable = true }, Reason.None, ProgressKind.Starting, "卡能寫（鑰匙卡或寫得了的駭客卡）：今晚開始");
            Decide(D, new MachineFacts { State = Ready, HasCard = true, HasChip = true }, Reason.NoCard, ProgressKind.None, "卡寫不了：缺鑰匙卡");
            Decide(D, new MachineFacts { State = Ready, HasCard = true }, Reason.NoChip, ProgressKind.None, "有卡沒晶片：缺晶片（不看能不能寫）");
            var st = MachineLogic.Status(D, new MachineFacts { State = Ready, HasCard = true, HasChip = true }, Reason.NoCard, false);
            Eq(st.Icon, StatusIcon.Warning, "卡寫不了：⚠（輸入格有東西）");
            string rules = File.ReadAllText(Path.Combine(SourceDir(), "..", "src", "MachineRules.cs"));
            Check(rules.Contains("f.CardWritable = card != null && chip != null && CanWriteOn(card, chip);"), "MachineRules：沒卡或沒晶片時不算能不能寫");
            Check(Regex.IsMatch(rules, @"static bool CanWriteOn\(GameItem card, GameItem chip\) =>\s*card\.IsTag\(HackedKeycardTag\) \? HackedKeycardWritable\(chip\) : card\.IsGameItemType\(""ACCESS_CARD""\);")
                && rules.Contains("const string HackedKeycardTag = \"HACKED_KEYCARD_TAG\", DesequencerTargetTag = \"DESEQUENCER_TARGET_ID_TAG\";"),
                "CanWriteOn：駭客卡用 tag 字串認、其他照舊看 ACCESS_CARD");
            string writable = Body(rules, "static bool HackedKeycardWritable(GameItem chip)");
            Check(writable.Contains("if (_noHackedKeycardApi) return true;") && writable.Contains("HackedKeycardLockCore(ItemReader.TagString(chip, DesequencerTargetTag))")
                && Regex.Matches(writable, @"return true;").Count == 2, "駭客卡：讀晶片的門卡、找不到遊戲的方法時當作能寫（不誤報）");
        }

        /// <summary>
        /// 液量的位數（遊戲 WaterHelper.FormatMl，101-Rev2）：看容器的容量，不到 1000 µL 兩位小數（空的 0.00），其他整數；小數點不受語系影響；
        /// 數字和 ml 中間照舊夾零寬空格。
        /// </summary>
        static void Rev2Volume()
        {
            foreach (var (ul, cap, want) in new (int, int, string)[]
            {
                (100, 100, "0.10"), (50, 50, "0.05"), (0, 100, "0.00"), (0, 50, "0.00"), (-5, 100, "0.00"),
                (37, 100, "0.04"), (34, 100, "0.03"), (55, 100, "0.06"), (54, 100, "0.05"), (5, 50, "0.01"), (4, 50, "0.00"),
                (999, 999, "1.00"), (994, 999, "0.99"), (995, 999, "1.00"), (500, 999, "0.50"),
                (1000, 1000, "1"), (500, 1000, "1"), (499, 1000, "0"), (0, 1000, "0"), (250000, 250000, "250"), (4000000, 4000000, "4000"),
                // 容量讀不到（0，別的 mod 的容器）照舊整數（2026-12-08 審查後），不是兩位小數
                (250000, 0, "250"), (0, 0, "0"), (500, 0, "1"),
            })
                Eq(Rules.Ml(ul, cap), want, $"{ul} µL、容量 {cap} µL");
            Eq(Rules.VolumeText(100, 100), "0.10" + Rules.Zwsp + "ml", "滴管滿的：0.10、零寬空格、ml");
            Eq(Rules.VolumeText(50, 100), "0.05" + Rules.Zwsp + "ml", "100 µL 的滴管裝一半");
            Eq(Rules.VolumeText(750000, 750000), "750" + Rules.Zwsp + "ml", "一般的容器照舊整數");
            var prev = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
                Eq(Rules.Ml(100, 100), "0.10", "德文語系：小數點照樣是 .（不受系統語系影響）");
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = prev; }
            var s = LangStrings.For("en");
            var lines = Rules.WaterLines(s, new WaterInfo { VolumeUl = 100, CapacityUl = 100, ExactVolume = true, Purity = 10000 }, new Display());
            Check(lines.Any(l => l.Text == "0.10" + Rules.Zwsp + "ml"), "資訊框：滿的精密滴管寫 0.10ml");
            lines = Rules.WaterLines(s, new WaterInfo { VolumeUl = 0, CapacityUl = 50, ExactVolume = true }, new Display());
            Check(lines.Any(l => l.Text == "0.00" + Rules.Zwsp + "ml"), "資訊框：空的 50 µL 滴管寫 0.00ml");
        }

        /// <summary>
        /// 101-Rev2 的四台新機器：沒事做的晚上今晚的耗電算 0（收支與還撐幾天跟著），原因、狀態圖示照 Other 不變；
        /// Ammo Reloading Press 的保守近似。
        /// </summary>
        static void Rev2NewMachines()
        {
            foreach (var id in new[] { "recycler", "deconstructor", "repackager", "ammo_press" })
                Eq(MachineLogic.KindOf(id), MachineKind.Other, $"{id}：照舊是 Other（不加原因、進度、圖示）");
            Eq(string.Join(",", MachineLogic.RecyclerId, MachineLogic.DeconstructorId, MachineLogic.RepackagerId, MachineLogic.AmmoPressId),
                "recycler,deconstructor,repackager,ammo_press", "四台的 identifier");
            Eq(Rules.TonightDraw(true, Reason.None, false, 6, true), 0, "沒事做：不扣");
            Eq(Rules.TonightDraw(true, Reason.None, false, 6, false), 6, "有事做：照扣");
            Eq(Rules.TonightDraw(true, Reason.None, false, 6), 6, "其他機器（不傳）：照扣");
            Eq(Rules.TonightDraw(false, Reason.None, false, 6, false), 0, "今晚不會跑：照舊不扣");
            Eq(Rules.TonightDraw(true, Reason.None, true, 6, false), 0, "電不夠：照舊不扣");
            // 收支：電池 50/100、沒收入、耗電 6
            Eq(Rules.TonightNet(50, 100, 0, Rules.TonightDraw(true, Reason.None, false, 6, true), false), 0, "沒事做的晚上收支 0（不顯示）");
            Eq(Rules.TonightNet(50, 100, 0, Rules.TonightDraw(true, Reason.None, false, 6, false), false), -6, "有事做的晚上 -6");
            Eq(Rules.TonightNet(50, 100, 2, Rules.TonightDraw(true, Reason.None, false, 6, true), false), 2, "沒事做、貼著能量陣列：+2");
            // 原因與圖示和 Other 一樣：NothingToDo 不影響 Judge
            foreach (bool insufficient in new[] { false, true })
            {
                var a = new MachineInfo { Insufficient = insufficient };
                var b = new MachineInfo { Insufficient = insufficient };
                var pa = MachineLogic.Judge(a, MachineKind.Other, new MachineFacts(), true, false, false);
                var pb = MachineLogic.Judge(b, MachineKind.Other, new MachineFacts { NothingToDo = true }, true, false, false);
                Check(a.Reason == b.Reason && a.Status.Equals(b.Status) && pa == pb, $"紅字 {insufficient}：沒事做不改原因、圖示、進度（照 Other）");
            }
            // Ammo Reloading Press：確定沒事做才算
            const bool T = true, F = false;
            Check(MachineLogic.AmmoPressIdle(F, F, F, F, F, F, F), "全空：沒事做");
            Check(!MachineLogic.AmmoPressIdle(T, F, F, F, F, F, F), "正在裝一發：有事做");
            Check(!MachineLogic.AmmoPressIdle(F, T, F, F, F, F, F), "正在清洗：有事做");
            Check(!MachineLogic.AmmoPressIdle(F, F, T, T, T, T, F), "四種都有：有事做");
            Check(MachineLogic.AmmoPressIdle(F, F, T, T, T, F, F), "要底火的彈頭、沒底火：沒事做");
            Check(MachineLogic.AmmoPressIdle(F, F, T, F, T, T, F), "沒火藥：沒事做");
            Check(MachineLogic.AmmoPressIdle(F, F, F, T, T, T, F), "沒彈頭：沒事做");
            Check(MachineLogic.AmmoPressIdle(F, F, T, T, F, T, F), "沒彈殼：沒事做");
            Check(!MachineLogic.AmmoPressIdle(F, F, F, F, F, F, T), "清洗輸入有用過的彈殼：有事做");
            // MachineRules：只在要算收支、今晚會跑的 Other 叫，結果交給 TonightDraw
            string rules = File.ReadAllText(Path.Combine(SourceDir(), "..", "src", "MachineRules.cs"));
            Check(rules.Contains("if (kind == MachineKind.Other && facts.RunsTonight) facts.NothingToDo = NothingToDoTonight(m);")
                && rules.Contains("int draw = Rules.TonightDraw(facts.RunsTonight, info.Reason, info.Insufficient, power.Use, facts.NothingToDo);"),
                "MachineRules：今晚會跑的 Other 才看有沒有事做，交給 TonightDraw");
            string nothing = Body(rules, "static bool NothingToDoTonight(GameItem m)");
            Check(nothing.Contains("case MachineLogic.RecyclerId:") && nothing.Contains("var input = Inv(m, 2);\n                    return input != null && !HasNonHopper(input);")
                && nothing.Contains("case MachineLogic.DeconstructorId:") && nothing.Contains("var input = Inv(m, 2);\n                    if (input == null) return false;")
                && nothing.Contains("if (it != null && GeneralHelper.IsItemOwned(it) && it.IsTag(RuinedMachineTag)) return false;\n                    return true;")
                && nothing.Contains("case MachineLogic.RepackagerId:") && nothing.Contains("return !RepackagerHasTargets(m);")
                && nothing.Contains("case MachineLogic.AmmoPressId:") && nothing.Contains("default:\n                    return false;"),
                "NothingToDoTonight：四台各自的條件、其他機器 false");
            Check(rules.Contains("const string RuinedMachineTag = \"RUINED_MACHINE_V2_TAG\";")
                && rules.Contains("const string AmmoCleanOutputTag = \"AMMO_PRESS_CLEAN_OUTPUT_ID_STRING\", NoPrimerTag = \"RELOAD_PROJECTILE_NO_PRIMER_TAG\";"),
                "新機器的 tag 名稱（遊戲的常數）");
            // 寫反也會過的地方釘整行（2026-12-08 審查後）：方向反了是少算耗電
            // 料斗不算（GPT 發布審查 #1、#2）：機器的格子都收玩家的料斗，遊戲每晚不把它當材料。
            // Recycler 只剩料斗＝沒事做（上面 NothingToDoTonight 釘了 !HasNonHopper；拿掉 ! 或換回 Empty 都會失敗），HasNonHopper 單格、格子都排除料斗
            string hasNon = Body(rules, "static bool HasNonHopper(GraphNodeStorage storage)");
            Check(hasNon.Contains("if (storage is GameSlotInventory slot) return slot.childItem != null && !HopperHelper.IsHopper(slot.childItem);")
                && hasNon.Contains("if (storage is GameInventory inv)\n                foreach (var it in inv.childItems)\n                    if (it != null && !HopperHelper.IsHopper(it)) return true;")
                && hasNon.Contains("return false;\n        }"),
                "HasNonHopper：單格、格子都要有料斗以外的東西才算（料斗不算）");
            Eq(Regex.Matches(nothing, @"\bEmpty\(").Count, 0, "NothingToDoTonight：不用 Empty（料斗會被當成東西）");
            // Repackager：不叫 GetTargets（每次複製 3N² 個參考），條件照 GetTargets 自己逐件看，碰到的邊數 > 0 就是有事做（> 0 寫反會失敗）
            string repack = Body(rules, "static bool RepackagerTargetsCore(GameItem tool)");
            Check(rules.Contains("[MethodImpl(MethodImplOptions.NoInlining)]\n        static bool RepackagerTargetsCore(GameItem tool)\n        {"),
                "Repackager：RepackagerTargetsCore 照舊不內聯");
            Check(!repack.Contains("GetTargets") && !repack.Contains("FindAdjacentType"), "Repackager：不叫 GetTargets、FindAdjacentType（每次重算都複製清單）");
            Check(repack.Contains("if (tool == null || tool.parentInventory == null) return false;")
                && repack.Contains("foreach (var item in tool.parentInventory.childItems)")
                && repack.Contains("if (item != null && item != tool && StolenHelper.IsStolenItem(item) && GeneralHelper.IsItemOwned(item)\n                    && RepackagerHelper.CountTouchingSides(tool, item) > 0 && tool.IsAdjacent(item))\n                    return true;\n            return false;"),
                "Repackager：同一格裡自己的贓物、相鄰、碰到的邊數 > 0 才算有事做（和 GetTargets 同條件），沒有就 false");
            Eq(Regex.Matches(repack, @"\.childItems\b").Count, 1, "Repackager：同一格的清單只讀一次");
            Check(rules.Contains("static bool HackedKeycardLockCore(string keycardId) => HackedKeycardHelper.GetKeycardLockId(keycardId) != null;"),
                "駭客卡：查得到門鎖＝能寫（!= null）");
            string ammo = Body(rules, "static bool AmmoPressIdle(GameItem m)");
            Check(ammo.Contains("if (Inv(m, 1) == null || Inv(m, 2) == null || Inv(m, 3) == null || Inv(m, 4) == null || Inv(m, 6) == null) return false;")
                && ammo.Contains("bool working = (MachineProgressHelper.GetMachineState(m) ?? \"\") == MachineLogic.StateWorking;")
                && ammo.Contains("bool cleaning = ItemReader.TagString(m, AmmoCleanOutputTag).Length > 0;")
                && ammo.Contains("bool projectile = HasNonHopper(Inv(m, 1)), powder = HasNonHopper(Inv(m, 2)), casing = HasNonHopper(Inv(m, 3)), usedCasing = HasNonHopper(Inv(m, 6));")
                && ammo.Contains("bool primerReady = HasNonHopper(Inv(m, 4));")
                && !ammo.Contains("Empty(")
                && ammo.Contains("if (!primerReady && projectile)\n                foreach (var it in Children(Inv(m, 1)))\n                    if (it != null && it.IsTag(NoPrimerTag)) { primerReady = true; break; }")
                && ammo.Contains("return MachineLogic.AmmoPressIdle(working, cleaning, projectile, powder, casing, primerReady, usedCasing);"),
                "Ammo Reloading Press：格子編號照 MachineAmmoPress 的 *_STORAGE_INDEX（1 彈頭、2 火藥、3 彈殼、4 底火、6 清洗輸入），五格都不算料斗，拿不到格子當有事做");
        }

        /// <summary>新原因「未選配方」：9 種語言都有、和現有的原因差不多長、Strings 取得到。en、zh、zh-Hant 照作者定稿的字（2026-12-08）。</summary>
        static void Rev2Words()
        {
            var want = new Dictionary<string, string>
            {
                ["en"] = "No recipe", ["zh"] = "未选配方", ["zh-Hant"] = "未選配方", ["de"] = "Kein Rezept", ["es"] = "Sin receta", ["fr"] = "Sans recette",
                ["ja"] = "レシピ未選択", ["pl"] = "Brak przepisu", ["ru"] = "Нет рецепта",
            };
            foreach (var (lang, word) in want)
            {
                var csv = ReadCsv(Path.Combine(Loc.LocalizationDir, lang + ".csv"));
                Eq(csv.TryGetValue("info_reason_no_recipe", out var v) ? v : null, word, $"{lang}.csv info_reason_no_recipe");
                int longest = new[] { "info_reason_no_chip", "info_reason_no_card", "info_reason_no_module", "info_reason_no_container" }
                    .Max(k => csv.TryGetValue(k, out var x) ? x.Length : 0);
                Check(word.Length <= longest + 1, $"{lang}「{word}」：和現有的原因差不多長（最長 {longest}）");
                var s = LangStrings.For(lang);
                Eq(s.ReasonText(Reason.NoRecipe), word, $"{lang} Strings 取得到未選配方");
                Eq(LangStrings.For(lang, PrefixStyle.Short).ReasonText(Reason.NoRecipe), word, $"{lang} 短前綴那份也一樣（原因沒有前綴）");
            }
            foreach (Reason r in Enum.GetValues(typeof(Reason)))
                if (r != Reason.None) Check(!string.IsNullOrEmpty(LangStrings.For("en").ReasonText(r)), $"每個原因都有字：{r}");
        }

        /// <summary>
        /// 101 才有的遊戲類別與成員：Rev13 上 Mono 編譯到引用它們的方法時就丟 TypeLoadException／MissingMemberException，
        /// 同一個方法裡的 try 接不到。所以只准在標了 NoInlining 的小方法裡出現（HackedKeycardLockCore 只做那一個呼叫；RepackagerTargetsCore 自己逐件看
        /// 同一格的物品、叫 CountTouchingSides），小方法只有宣告與一個呼叫的地方、在 try 裡叫、接 TypeLoadException 與 MissingMemberException、
        /// 記住之後不再試。其他檔一律不准出現。
        /// 註解與字串拿掉後看（照 Part8Source）。名單是 Rev16 → 101-Rev2 新加的類別（遊戲加新的時候這裡跟著加）。
        /// </summary>
        static void Rev2Source()
        {
            var newTypes = new[]
            {
                "AmmoPressHelper", "ArmorDebug", "CustomDifficulty", "DeconstructorHelper", "DifficultySetting", "ExpeditionLogEntry", "ExpeditionOutcome",
                "ExpeditionPayment", "ExpeditionRun", "GunModEditor", "GunModEditorStage", "GunModFit", "GunModGunRule", "GunModPlacement", "GunModPlacementFile",
                "GunModPlacements", "GunOrderItemReward", "GutterflowPressHelper", "HackedKeycardHelper", "HiddenStashHelper", "HirelingStatus", "MachineAmmoPress",
                "MachineDeconstructor", "MachineRecycler", "MachineryRaycastHoles", "MaterialCompactorHelper", "ModuleProgrammerHelper", "NewGameCustomDifficultyUI",
                "PipetteHelper", "PrecisionToolHelper", "ProgrammableChipHelper", "RecyclerHelper", "ReloadDirectory", "RepackagerHelper", "RuinedMachineHelper",
                "RuinedMachineLayout", "RuinedMachineLayoutAnalysis", "RuinedMachineLayoutEntry", "RuinedMachineLayouts", "SpecialistHelper",
                // 舊類別新加的成員
                "TryDrawCyclePower",
            };
            // 准許的地方：檔名、名稱 → 小方法的名稱
            var allowed = new Dictionary<(string file, string name), string>
            {
                [("MachineRules.cs", "HackedKeycardHelper")] = "HackedKeycardLockCore",
                [("MachineRules.cs", "RepackagerHelper")] = "RepackagerTargetsCore",
            };
            string src = Path.Combine(SourceDir(), "..", "src");
            foreach (var f in Directory.GetFiles(src, "*.cs"))
            {
                string name = Path.GetFileName(f);
                string code = Regex.Replace(Regex.Replace(Regex.Replace(File.ReadAllText(f), @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", ""), @"""(?:[^""\\\n]|\\.)*""", @"""""");
                foreach (var t in newTypes)
                {
                    int n = Regex.Matches(code, $@"\b{t}\b").Count;
                    if (!allowed.TryGetValue((name, t), out var core)) { Eq(n, 0, $"{name}：不直接用 101 才有的 {t}"); continue; }
                    Eq(n, 1, $"{name}：{t} 只出現一次（在 {core} 裡）");
                    // 小方法可以是一行（=>），也可以是一段（{ }，RepackagerTargetsCore 自己逐件看）；101 才有的呼叫要在它的本體裡，本體裡不准自己接例外
                    // （Mono 編譯這個方法時就丟，接不到，要讓外面的 try 接）
                    var decl = Regex.Match(code, $@"\[MethodImpl\(MethodImplOptions\.NoInlining\)\]\s*static bool {core}\([^()]*\)\s*(=>|\{{)");
                    string coreBody = !decl.Success ? ""
                        : decl.Groups[1].Value == "=>" ? code.Substring(decl.Index, code.IndexOf(';', decl.Index) - decl.Index + 1)
                        : Body(code.Substring(decl.Index), $"static bool {core}(");
                    Check(Regex.IsMatch(coreBody, $@"\b{t}\.") && !Regex.IsMatch(coreBody, @"\b(try|catch)\b"),
                        $"{t} 放在標了 NoInlining 的 {core} 裡（本體不自己接例外）");
                    Eq(Regex.Matches(code, $@"\b{core}\b").Count, 2, $"{core} 只有宣告與一個呼叫的地方");
                    Check(Regex.IsMatch(code, $@"try\s*\{{\s*return\s+{core}\([^;]*\);\s*\}}\s*catch\s*\((System\.)?TypeLoadException\)\s*\{{[^{{}}]*\}}\s*catch\s*\((System\.)?MissingMemberException\)\s*\{{[^{{}}]*\}}"),
                        $"{core} 在 try 裡叫，接 TypeLoadException 與 MissingMemberException");
                }
            }
            string rules = File.ReadAllText(Path.Combine(src, "MachineRules.cs"));
            foreach (var (wrapper, flag) in new[] { ("static bool HackedKeycardWritable(GameItem chip)", "_noHackedKeycardApi"), ("static bool RepackagerHasTargets(GameItem tool)", "_noRepackagerApi") })
            {
                string body = Body(rules, wrapper);
                Check(body.Contains($"if ({flag}) return true;") && Regex.Matches(body, $@"NoApi\(ref {flag},").Count == 2, $"{wrapper}：接到就記住（{flag}）、之後不再試");
            }
            string noApi = Body(rules, "static void NoApi(ref bool flag, string what, string fallback)");
            Check(noApi.Contains("flag = true;") && noApi.Contains("ItemQuickInfoMod.Log.Msg("), "NoApi：記住、log 一次");
            // 我們自己的型別不放 101 才有的型別的欄位、區域變數：上面「只出現一次」已經涵蓋（小方法以外一個都沒有）
        }
    }
}
