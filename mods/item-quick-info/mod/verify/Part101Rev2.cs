using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 遊戲 101-Rev2 的相容：熔爐算壓縮材料的件數、印表機的未選配方、解序器認駭客空白門卡、液量照容器容量的位數（滴管）、
    /// 四台新機器的 identifier 與 1.8.1 只修電的近似拿掉了（各有原因）、新字串 9 種語言。預期值自己寫，不從被測的程式算。
    /// 101 才有的遊戲類別只在不內聯的小方法裡叫（Rev2Source）是為了同時支援 100-Rev13，決定 528 拿掉。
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
            var st = MachineLogic.Status(Pr, f, Reason.NoRecipe, false, false);
            Check(st.Icon == StatusIcon.Warning && !st.EmptyIdle && !st.Done, "未選配方：⚠（不是 💤）");
            Eq(MachineLogic.Status(Pr, new MachineFacts { State = Ready, HasChip = true, ChipHasRecipe = false, InputsEmpty = true }, Reason.NoRecipe, false, false).Icon,
                StatusIcon.Warning, "輸入區的事實不影響：照樣 ⚠");
            foreach (IdleIconMode idle in Enum.GetValues(typeof(IdleIconMode)))
                Eq(new IconSettings { Idle = idle }.Visible(st).Icon, StatusIcon.Warning, $"「顯示閒置圖示」{idle}：未選配方的 ⚠ 照畫");
            Check(new IconSettings { Warning = false }.Visible(st).IsEmpty, "「顯示警告圖示」關掉：不畫");
            Eq(MachineLogic.Status(Pr, new MachineFacts { State = Ready, HasChip = true, ChipHasRecipe = false, OutputCount = 2 }, Reason.NoRecipe, false, false).ToString(), "警告＋完成",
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
            var st = MachineLogic.Status(D, new MachineFacts { State = Ready, HasCard = true, HasChip = true }, Reason.NoCard, false, false);
            Eq(st.Icon, StatusIcon.Warning, "卡寫不了：⚠（輸入格有東西）");
            string rules = File.ReadAllText(Path.Combine(SourceDir(), "..", "src", "MachineRules.cs"));
            Check(rules.Contains("f.CardWritable = card != null && chip != null && CanWriteOn(card, chip);"), "MachineRules：沒卡或沒晶片時不算能不能寫");
            Check(Regex.IsMatch(rules, @"static bool CanWriteOn\(GameItem card, GameItem chip\) =>\s*card\.IsTag\(HackedKeycardTag\) \? HackedKeycardWritable\(chip\) : card\.IsGameItemType\(""ACCESS_CARD""\);")
                && rules.Contains("const string HackedKeycardTag = \"HACKED_KEYCARD_TAG\", DesequencerTargetTag = \"DESEQUENCER_TARGET_ID_TAG\";"),
                "CanWriteOn：駭客卡用 tag 字串認、其他照舊看 ACCESS_CARD");
            Check(Regex.IsMatch(rules, @"static bool HackedKeycardWritable\(GameItem chip\) =>\s*HackedKeycardHelper\.GetKeycardLockId\(ItemReader\.TagString\(chip, DesequencerTargetTag\)\) != null;"),
                "駭客卡：讀晶片的門卡，查得到門鎖＝能寫（!= null；拿掉 Rev13 的退路，直接叫）");
            // 註解與字串拿掉後看（註解裡會提到 1.8.1 的寫法）
            string rulesCode = Regex.Replace(Regex.Replace(Regex.Replace(rules, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", ""), @"""(?:[^""\\\n]|\\.)*""", @"""""");
            Check(!Regex.IsMatch(rulesCode, @"\b(HackedKeycardLockCore|RepackagerTargetsCore|NoApi|_noHackedKeycardApi|_noRepackagerApi|TypeLoadException|MissingMemberException)\b"),
                "MachineRules 沒有 Rev13 的退路");
            // 不內聯的小方法只剩決定 638 的 GameAmmoSpeed（彈藥復裝機每晚點數叫遊戲的 GetSpeed，退路是讀 tag，不是 Rev13 的退路）
            Eq(Regex.Matches(rulesCode, @"\bMethodImpl\b").Count, 1, "MachineRules 的 MethodImpl 只有一個");
            Check(Regex.IsMatch(rulesCode, @"\[MethodImpl\(MethodImplOptions\.NoInlining\)\]\s*static int GameAmmoSpeed\("), "MachineRules 唯一的 MethodImpl 是 GameAmmoSpeed");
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
            var lines = Rules.WaterLines(s, new WaterInfo { VolumeUl = 100, CapacityUl = 100, ExactVolume = true, Purity = 10000 }, new Display { LiquidName = LiquidNameMode.Off });
            Check(lines.Any(l => l.Text == "0.10" + Rules.Zwsp + "ml"), "資訊框：滿的精密滴管寫 0.10ml");
            lines = Rules.WaterLines(s, new WaterInfo { VolumeUl = 0, CapacityUl = 50, ExactVolume = true }, new Display { LiquidName = LiquidNameMode.Off });
            Check(lines.Any(l => l.Text == "0.00" + Rules.Zwsp + "ml"), "資訊框：空的 50 µL 滴管寫 0.00ml");
        }

        /// <summary>
        /// 101-Rev2 的新機器：1.8.1 只修電（沒事做的晚上耗電算 0）。回收機、拆解機、彈藥復裝機、再包裝機
        /// 這一版起都有自己的原因（PartNewMachines、PartAmmoRepack 測），1.8.1 的 NothingToDo、AmmoPressIdle、NothingToDoTonight、HasNonHopper 拿掉了；
        /// 這裡只確認 Module Programmer 照舊是 Other、四台的 identifier、拿掉的東西不在、Repackager 不叫 GetTargets。
        /// </summary>
        static void Rev2NewMachines()
        {
            foreach (var id in new[] { "module_programmer", "module_programmer_hypertech" })
                Eq(MachineLogic.KindOf(id), MachineKind.Other, $"{id}：照舊是 Other（不加原因、進度）");
            Eq(MachineLogic.KindOf("recycler"), MachineKind.Recycler, "recycler：回收機");
            Eq(MachineLogic.KindOf("deconstructor"), MachineKind.Deconstructor, "deconstructor：拆解機");
            Eq(MachineLogic.KindOf("ammo_press"), MachineKind.AmmoPress, "ammo_press：彈藥復裝機");
            Eq(MachineLogic.KindOf("repackager"), MachineKind.Repackager, "repackager：再包裝機");
            Eq(string.Join(",", MachineLogic.RecyclerId, MachineLogic.DeconstructorId, MachineLogic.RepackagerId, MachineLogic.AmmoPressId),
                "recycler,deconstructor,repackager,ammo_press", "四台的 identifier");
            // 1.8.1 的近似拿掉了
            Check(typeof(MachineFacts).GetField("NothingToDo") == null, "MachineFacts.NothingToDo 拿掉了");
            Check(typeof(MachineLogic).GetMethod("AmmoPressIdle", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public) == null,
                "MachineLogic.AmmoPressIdle 拿掉了");
            // TonightDraw：沒有原因照扣、有原因不扣（worksDespiteReason 另外在 PartAmmoRepack 測）
            Eq(Rules.TonightDraw(true, Reason.None, false, 6), 6, "沒有原因：照扣");
            Eq(Rules.TonightDraw(true, Reason.NoStolen, false, 6), 0, "沒有贓物：不扣");
            Eq(Rules.TonightDraw(false, Reason.None, false, 6), 0, "今晚不會跑：照舊不扣");
            Eq(Rules.TonightDraw(true, Reason.None, true, 6), 0, "電不夠：照舊不扣");
            string rules = File.ReadAllText(Path.Combine(SourceDir(), "..", "src", "MachineRules.cs"));
            Check(!rules.Contains("NothingToDoTonight") && !rules.Contains("AmmoPressIdle") && !rules.Contains("HasNonHopper"),
                "MachineRules：NothingToDoTonight、AmmoPressIdle、HasNonHopper 拿掉了");
            Check(rules.Contains("int draw = Rules.TonightDraw(facts.RunsTonight, info.Reason, info.Insufficient, power.Use, facts.CleanPending);"),
                "MachineRules：收支把彈藥復裝機會清洗的晚上交給 TonightDraw");
            Check(rules.Contains("const string RuinedMachineTag = \"RUINED_MACHINE_V2_TAG\";")
                && rules.Contains("AmmoCleanOutputTag = \"AMMO_PRESS_CLEAN_OUTPUT_ID_STRING\"") && rules.Contains("NoPrimerTag = \"RELOAD_PROJECTILE_NO_PRIMER_TAG\""),
                "新機器的 tag 名稱（遊戲的常數）");
            // Repackager：不叫 GetTargets（每次複製 3N² 個參考），條件照 GetTargets 自己逐件看，碰到的邊數 > 0 就是有事做（> 0 寫反會失敗）
            string repack = Body(rules, "static bool RepackagerHasTargets(GameItem tool)");
            Check(!repack.Contains("GetTargets") && !repack.Contains("FindAdjacentType"), "Repackager：不叫 GetTargets、FindAdjacentType（每次重算都複製清單）");
            Check(repack.Contains("if (tool == null || tool.parentInventory == null) return false;")
                && repack.Contains("foreach (var item in tool.parentInventory.childItems)")
                && repack.Contains("if (item != null && item != tool && StolenHelper.IsStolenItem(item) && GeneralHelper.IsItemOwned(item)\n                    && RepackagerHelper.CountTouchingSides(tool, item) > 0 && tool.IsAdjacent(item))\n                    return true;\n            return false;"),
                "Repackager：同一格裡自己的贓物、相鄰、碰到的邊數 > 0 才算有事做（和 GetTargets 同條件），沒有就 false");
            Eq(Regex.Matches(repack, @"\.childItems\b").Count, 1, "Repackager：同一格的清單只讀一次");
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
    }
}
