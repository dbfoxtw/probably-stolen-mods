using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 決定 677～679 這一段：
    /// - 熔爐的空機器排除助熔劑：MachineLogic.FurnaceLoadEmpty 的七種組合（空、只有一種助熔劑、兩種都有、助熔劑＋廢金屬、只有廢金屬、只有料斗、
    ///   助熔劑＋料斗）與幾個邊界，和碰 Unity 那一半（InputsEmpty 對熔爐走 FurnaceEmpty）。
    /// - 出門選背包的視窗：Rules.PairBackpackChoices 的配法（數量對得上、對不上、沒有背包、null 的那一對、先清空、數量對但圖不對），
    ///   和碰 Unity 那一半的原始碼（攔截寫在屬性上、Postfix 不丟例外、Patches.Expected、Read／ReadName 換成真正背包的名稱、Prune、Reset）。
    /// - 藏匿處裡的充能器、能量陣列、電流轉換器、投影機：只在這四種身上、而且全店清單裡有藏匿處時才叫 HiddenStashHelper.IsInStash（原始碼）。
    /// - 藏匿處停放的算進「擁有」：StoreScan.ParkedItems 第一次問到才拿、出錯當作沒有，卡帶與掃描器都多算它（原始碼）。
    /// 預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void Part677()
        {
            FurnaceFlux();
            BackpackPairing();
            Part677Source();
        }

        /// <summary>熔爐的材料格：除了兩種助熔劑沒有別的東西才算空機器；料斗算有放。</summary>
        static void FurnaceFlux()
        {
            Eq(MachineLogic.FluxAgentId, "flux_agent", "助熔劑的 identifier（MachineFurnace）");
            Eq(MachineLogic.AdvancedFluxAgentId, "advanced_flux_agent", "高級助熔劑的 identifier（MachineFurnace）");
            const string hopper = "hopper";
            foreach (var (items, want, what) in new (List<(string, bool)>, bool, string)[]
            {
                (new List<(string, bool)>(), true, "空的：空機器"),
                (new List<(string, bool)> { ("flux_agent", false) }, true, "只有助熔劑：空機器"),
                (new List<(string, bool)> { ("advanced_flux_agent", false) }, true, "只有高級助熔劑：空機器"),
                (new List<(string, bool)> { ("flux_agent", false), ("advanced_flux_agent", false) }, true, "兩種助熔劑都有：空機器"),
                (new List<(string, bool)> { ("flux_agent", false), ("flux_agent", false) }, true, "兩份同一種助熔劑：空機器"),
                (new List<(string, bool)> { ("flux_agent", false), ("scrap_metal", false) }, false, "助熔劑＋廢金屬：有放"),
                (new List<(string, bool)> { ("scrap_metal", false), ("advanced_flux_agent", false) }, false, "廢金屬在前、高級助熔劑在後：有放"),
                (new List<(string, bool)> { ("scrap_metal", false) }, false, "只有廢金屬：有放"),
                (new List<(string, bool)> { ("common_ore", false) }, false, "只有礦：有放"),
                (new List<(string, bool)> { ("compacted_scrap_metal", false) }, false, "只有壓縮廢金屬：有放"),
                (new List<(string, bool)> { ("junk", false) }, false, "只有垃圾：有放"),
                (new List<(string, bool)> { (hopper, true) }, false, "只有料斗：有放"),
                (new List<(string, bool)> { ("flux_agent", false), (hopper, true) }, false, "助熔劑＋料斗：有放"),
                (new List<(string, bool)> { ("flux_agent", true) }, false, "料斗就算 identifier 撞名也不算助熔劑"),
                (new List<(string, bool)> { ("Flux_Agent", false) }, false, "大小寫不同不算（照遊戲 Equals）"),
                (new List<(string, bool)> { (null, false) }, false, "identifier 是 null：不算助熔劑"),
            })
                Eq(MachineLogic.FurnaceLoadEmpty(items), want, "熔爐 " + what);
        }

        /// <summary>出門選背包的視窗：第 2 個選項起依序對到背包；數量或圖對不上一個都不配。</summary>
        static void BackpackPairing()
        {
            object bag = new object(), b1 = new object(), b2 = new object(), c1 = new object(), c2 = new object(), stale = new object();
            var map = new Dictionary<object, object> { [stale] = stale };
            const ChoicePairing ok = ChoicePairing.Paired, count = ChoicePairing.CountMismatch, look = ChoicePairing.LookMismatch;

            Eq(Rules.PairBackpackChoices(new List<object> { bag, c1, c2 }, new List<object> { b1, b2 }, null, map), ok, "兩個背包、三個選項：對得上");
            Eq(map.Count, 2, "兩個背包：配兩對");
            Check(map.TryGetValue(c1, out var p1) && ReferenceEquals(p1, b1), "第 2 個選項 → 第 1 個背包");
            Check(map.TryGetValue(c2, out var p2) && ReferenceEquals(p2, b2), "第 3 個選項 → 第 2 個背包");
            Check(!map.ContainsKey(bag), "第 1 個選項（不帶背包出門的塑膠袋）不配");
            Check(!map.ContainsKey(stale), "上一次的對應先清掉（整份換掉）");

            map[stale] = stale;
            Eq(Rules.PairBackpackChoices(new List<object> { bag }, new List<object>(), null, map), ok, "沒有背包、只有塑膠袋：對得上");
            Eq(map.Count, 0, "沒有背包：一對都沒有（舊的也清掉）");

            map[stale] = stale;
            Eq(Rules.PairBackpackChoices(new List<object> { bag, c1 }, new List<object> { b1, b2 }, null, map), count, "兩個背包、兩個選項：數量對不上");
            Eq(map.Count, 0, "數量對不上：一對都不配（舊的也清掉）");
            Eq(Rules.PairBackpackChoices(new List<object> { bag, c1, c2, stale }, new List<object> { b1, b2 }, null, map), count, "兩個背包、四個選項：數量對不上");
            Eq(map.Count, 0, "選項多了：一對都不配");
            Eq(Rules.PairBackpackChoices(new List<object>(), new List<object>(), null, map), count, "沒有選項：數量對不上（至少要有塑膠袋）");
            Eq(Rules.PairBackpackChoices(null, new List<object> { b1 }, null, map), count, "選項是 null：數量對不上");
            Eq(Rules.PairBackpackChoices(new List<object> { bag }, null, null, map), count, "背包是 null：數量對不上");

            Eq(Rules.PairBackpackChoices(new List<object> { bag, null, c2 }, new List<object> { b1, b2 }, null, map), ok, "有一個選項是 null（不是畫面上的物品）：照樣對得上");
            Eq(map.Count, 1, "null 的那一對跳過");
            Check(map.TryGetValue(c2, out var p3) && ReferenceEquals(p3, b2), "其他照順序配");
            Eq(Rules.PairBackpackChoices(new List<object> { bag, c1, c2 }, new List<object> { b1, null }, null, map), ok, "有一個背包是 null：照樣對得上");
            Check(map.Count == 1 && map.ContainsKey(c1) && !map.ContainsKey(c2), "背包是 null 的那一對跳過");

            // 比圖（審查 #6）：用字串當物品，圖＝字串本身（遊戲照背包抄 spriteAtlasPath、spritePath，選項和背包的圖一樣）
            Func<string, string, bool> same = (a, b) => a == b;
            var smap = new Dictionary<string, string> { ["舊"] = "舊" };
            Eq(Rules.PairBackpackChoices(new List<string> { "塑膠袋", "大背包", "小背包" }, new List<string> { "大背包", "小背包" }, same, smap), ok,
                "數量對、圖也一樣：對得上");
            Check(smap.Count == 2 && smap["大背包"] == "大背包" && smap["小背包"] == "小背包" && !smap.ContainsKey("舊"), "圖一樣：照順序配兩對（舊的清掉）");
            Eq(Rules.PairBackpackChoices(new List<string> { "塑膠袋", "小背包", "大背包" }, new List<string> { "大背包", "小背包" }, same, smap), look,
                "數量對、圖不對（順序變了）：圖對不上");
            Eq(smap.Count, 0, "圖對不上：一對都不配（前面配好的那一對也清掉）");
            smap["舊"] = "舊";
            Eq(Rules.PairBackpackChoices(new List<string> { "塑膠袋", "大背包", "別的" }, new List<string> { "大背包", "小背包" }, same, smap), look,
                "第一對的圖一樣、最後一對不一樣：照樣整份不配");
            Eq(smap.Count, 0, "最後一對對不上：整份不配");
            Eq(Rules.PairBackpackChoices(new List<string> { "塑膠袋", "大背包" }, new List<string> { "大背包", "小背包" }, same, smap), count,
                "數量對不上時先回數量（不比圖）");
            Eq(Rules.PairBackpackChoices(new List<string> { "塑膠袋", null, "小背包" }, new List<string> { "大背包", "小背包" }, same, smap), ok,
                "null 的那一對不比圖、跳過");
            Check(smap.Count == 1 && smap["小背包"] == "小背包", "null 以外照配");
        }

        /// <summary>碰 Unity、Harmony 的那一半（離線跑不到，只看寫法）。</summary>
        static void Part677Source()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Src(string name) => File.ReadAllText(Path.Combine(root, "mod", "src", name));
            string Code(string raw) => Regex.Replace(Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", ""), @"""(?:[^""\\\n]|\\.)*""", @"""""");
            // 只拿掉註解、留著字串（identifier 與 tag 寫在字串裡）
            string NoComments(string raw) => Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", "");

            // ── 熔爐 ──
            string rules = NoComments(Src("MachineRules.cs"));
            string empty = Body(rules, "static bool InputsEmpty(MachineKind kind, GameItem m)");
            Check(empty.Contains("case MachineKind.Furnace:\n                    return FurnaceEmpty(Body(m, 2));"), "InputsEmpty：熔爐看材料格 2、走 FurnaceEmpty");
            Check(!Regex.IsMatch(empty, @"case MachineKind\.Furnace:\s*case"), "InputsEmpty：熔爐不再和其他機器共用 Empty");
            Check(rules.Contains("static bool FurnaceEmpty(GraphNodeStorage storage) =>\n            !(storage is GameInventory inv) || MachineLogic.FurnaceLoadEmpty(Load(inv.childItems));"),
                "FurnaceEmpty：沒有這一格也算空，有的話交給 MachineLogic.FurnaceLoadEmpty");
            Check(Body(rules, "static IEnumerable<(string Id, bool Hopper)> Load(List<GameItem> items)").Contains("if (it != null) yield return (it.identifier, HopperHelper.IsHopper(it));"),
                "Load：每個東西的 identifier 與是不是料斗（遊戲認料斗的 HopperHelper.IsHopper）");

            // ── 出門選背包的視窗 ──
            string patches = NoComments(Src("Patches.cs"));
            Check(Regex.IsMatch(patches, @"\[HarmonyPatch\]\s*static class AfterhoursResponsePatch\s*\{\s*" +
                @"static MethodBase Find\(\) => BackpackTarget\.Usable\(AccessTools\.DeclaredMethod\(typeof\(ResponseList\), ""CreateAfterhoursResponse"", new Type\[0\]\)\);\s*" +
                @"static bool Prepare\(\)\s*\{\s*try\s*\{\s*return Find\(\) != null;\s*\}\s*catch \(Exception\)\s*\{\s*return false;\s*\}\s*\}\s*" +
                @"static MethodBase TargetMethod\(\) => Find\(\);\s*" +
                @"static void Postfix\(object __result\)\s*\{\s*try\s*\{\s*if \(ItemQuickInfoMod\.Ready\) BackpackChoices\.Record\(__result as StoreResponse\);\s*\}\s*catch \(Exception\)"),
                "攔 ResponseList.CreateAfterhoursResponse（Prepare＋TargetMethod、找不到就略過；Postfix 用 object 接回傳值、看 Ready、整段接住例外；審查 #5）");
            Check(Regex.IsMatch(patches, @"static class BackpackTarget\s*\{\s*internal static string\[\] Names\(\) => new\[\] \{ ""ResponseList\.CreateAfterhoursResponse"" \};")
                && patches.Contains("internal static MethodBase Usable(MethodInfo m) => m != null && m.IsStatic && m.ReturnType == typeof(StoreResponse) ? m : null;"),
                "BackpackTarget：名稱和攔的一樣、只收 static、回傳 StoreResponse 的");
            Check(patches.Contains("internal const int ExpectedBackpack = 1;"), "Patches.ExpectedBackpack 是 1");
            string mod = NoComments(Src("ItemQuickInfoMod.cs"));
            string logPatches = Body(mod, "static void LogPatches()");
            Check(logPatches.Contains("var backpackTargets = new HashSet<string>(BackpackTarget.Names());")
                && logPatches.Contains("if (backpackTargets.Contains(target)) backpackPatched.Add(target);")
                && logPatches.Contains("int others = names.Count - movesPatched.Count - snapPatched.Count - backpackPatched.Count;")
                && logPatches.Contains("if (others != Patches.Expected - Patches.ExpectedMoves - Patches.ExpectedSnapshot - Patches.ExpectedBackpack)")
                && logPatches.Contains("if (backpackPatched.Count != Patches.ExpectedBackpack)")
                && logPatches.Contains("Missing(BackpackTarget.Names(), backpackPatched)"),
                "LogPatches：出門選背包的視窗自己一組，沒掛上另外寫一行、不算進設定視窗的 6 個");
            string choices = Src("BackpackChoices.cs");
            string choicesCode = NoComments(choices);
            Check(choicesCode.Contains("const string BackpackTag = \"BACKPACK_TAG\";"), "背包的 tag 和遊戲找背包用的一樣");
            string record = Body(choicesCode, "internal static void Record(StoreResponse response)");
            Check(record.Contains("_map.Clear();") && record.Contains("var entry = EmporiumEntry.Instance;")
                && record.Contains("if (response == null || response.choices == null || entry == null) return;")
                && record.Contains("foreach (var choice in response.choices) choices.Add(choice.Item1 as GameItemElement);")
                && record.Contains("var backpacks = entry.GetAllOwnedItemsByTag(BackpackTag);")
                && record.Contains("switch (Rules.PairBackpackChoices(choices, backpacks, _sameLook, _map))"),
                "Record：整份換掉、照遊戲同樣的順序再拿一次背包、交給 Rules.PairBackpackChoices");
            Check(record.Contains("case ChoicePairing.CountMismatch:\n                        ItemQuickInfoMod.LogOnce(\"對應出門選背包的選項（數量對不上，這個視窗不畫背包的名稱）\"")
                && record.Contains("case ChoicePairing.LookMismatch:\n                        ItemQuickInfoMod.LogOnce(\"對應出門選背包的選項（有一個選項的圖和照順序對到的背包不一樣，這個視窗不畫背包的名稱）\""),
                "Record：數量、圖對不上時各 LogOnce 一次（說明固定，只記一次）");
            Check(choicesCode.Contains("static bool SameLook(GameItem choice, GameItem backpack) =>\n            string.Equals(choice.spriteAtlasPath, backpack.spriteAtlasPath, StringComparison.Ordinal)\n            && string.Equals(choice.spritePath, backpack.spritePath, StringComparison.Ordinal);")
                && choicesCode.Contains("static readonly Func<GameItem, GameItem, bool> _sameLook = SameLook;"),
                "SameLook：比 spriteAtlasPath、spritePath（遊戲照背包抄的），委派存成欄位");
            Check(Regex.IsMatch(record, @"catch \(Exception e\)\s*\{\s*_map\.Clear\(\);\s*ItemQuickInfoMod\.LogOnce\("), "Record：出錯時清掉對應、LogOnce，不丟出去");
            Check(choicesCode.Contains("return _map.Count > 0 && item != null && _map.TryGetValue(item, out backpack) && backpack != null;"), "TryGet：沒有對應時只看 Count");
            string prune = Body(choicesCode, "internal static void Prune()");
            Check(prune.Contains("if (_map.Count == 0) return;") && prune.Contains("if (!(choice is GameItemElement el) || el.IsDestroyed())") && prune.Contains("_map.Clear();"),
                "Prune：選項物品被銷毀了就整份清掉");
            Check(Body(Src("Runner.cs"), "internal static void Tick()").Contains("BackpackChoices.Prune();"), "Runner.Tick 每幀叫 Prune");
            string reader = NoComments(Src("ItemReader.cs"));
            Check(Body(reader, "internal static void Reset()").Contains("BackpackChoices.Reset();"), "換場景（ItemReader.Reset）清掉對應");
            string read = Body(reader, "internal static List<Line> Read(GameItem item, ReadContext ctx, out ItemStatus status)");
            int pick = read.IndexOf("if (BackpackChoices.TryGet(item, out var backpack))", StringComparison.Ordinal);
            Check(pick > 0 && pick < read.IndexOf("ReadBody(item, ctx, out status, out var cage)", StringComparison.Ordinal)
                && read.Contains("status = default;")
                && read.IndexOf("ctx.BoxMachines = ctx.BoxAnimals = 0;", StringComparison.Ordinal) is int resetAt && resetAt > pick
                && resetAt < read.IndexOf("return Rules.ShowsName(NameKind.Container", StringComparison.Ordinal)
                && read.IndexOf("ctx.Mineral = default;", StringComparison.Ordinal) > pick
                && read.Contains("return Rules.ShowsName(NameKind.Container, ctx.D) && GeneralHelper.HasCustomName(backpack)\n                    ? Rules.WithName(GeneralHelper.GetCustomName(backpack), true, null) : null;"),
                "Read：背包的選項只畫真正背包取的名稱（照「顯示箱子名稱」），不讀別的、沒有圖示");
            string readName = Body(reader, "internal static List<Line> ReadName(GameItem item, Display d, List<Line> into)");
            int pickName = readName.IndexOf("if (BackpackChoices.TryGet(item, out var backpack))", StringComparison.Ordinal);
            Check(pickName > 0 && pickName < readName.IndexOf("if (!GeneralHelper.HasCustomName(item)", StringComparison.Ordinal)
                && readName.Contains("if (!GeneralHelper.HasCustomName(backpack) || !Rules.ShowsName(NameKind.Container, d)) return null;")
                && readName.Contains("return Rules.PinnedNameLines(GeneralHelper.GetCustomName(backpack), true, false, into);"),
                "ReadName：背包的選項照「總是顯示名稱」畫真正背包取的名稱，分類照「顯示箱子名稱」");

            // ── 藏匿處裡的四種：只在這四種身上叫 IsInStash ──
            string power = NoComments(Src("PowerReader.cs"));
            Check(power.Contains("else if (it.IsID(PowerBlockId))\n            {\n                \n                \n                if (powerOn && !(stashInStore() && HiddenStashHelper.IsInStash(it)))"),
                "能量陣列：放在藏匿處裡的不充（先比 identifier，全店清單裡有藏匿處才叫 IsInStash）");
            Check(power.Contains("else if (it.IsID(RechargerId))\n            {\n                \n                \n                if (powerOn && !(stashInStore() && HiddenStashHelper.IsInStash(it)) && MachineHelper.GetBodyStorage(it, 0) is GameInventory inv)"),
                "充能器：放在藏匿處裡的不充（先比 identifier，全店清單裡有藏匿處才叫 IsInStash）");
            Check(power.Contains("internal static Dictionary<GameItem, TonightCharge> Build(List<GameItem> all, System.Func<bool> stashInStore)")
                && power.Contains("try { AddSource(table, it, powerOn, blackout, Doubled, stashInStore); }"),
                "PowerReader.Build 收「全店清單裡有沒有藏匿處」的委派（第一次問才掃），交給每個來源");
            Check(rules.Contains("bool powered = CurrentConverterHelper.IsOn(converter) && !CurrentConverterHelper.IsBlackedOut()\n                && !(ctx.StashInStore && HiddenStashHelper.IsInStash(converter));"),
                "電流轉換器：放在藏匿處裡的當作沒電（全店清單裡有藏匿處才叫 IsInStash）");
            Check(rules.Contains("if (m.identifier == MachineLogic.MirageProjectorId && ctx.StashInStore && HiddenStashHelper.IsInStash(m))\n            {\n                use = 0;\n                check = false;\n            }"),
                "投影機：放在藏匿處裡的今晚不用電（use 0、不判缺電；先比 identifier、再看全店清單裡有沒有藏匿處）");
            // 每一處 IsInStash 前面都有全店清單裡有藏匿處的旗標（StashInStore／stashInStore）
            foreach (var path in Directory.GetFiles(Path.Combine(root, "mod", "src"), "*.cs"))
                foreach (Match call in Regex.Matches(Code(File.ReadAllText(path)), @"(\w+(?:\(\))?) && HiddenStashHelper\.IsInStash\("))
                    Check(call.Groups[1].Value == "StashInStore" || call.Groups[1].Value == "stashInStore()",
                        $"{Path.GetFileName(path)}：IsInStash 前面是全店清單裡有藏匿處的旗標（實際是 {call.Groups[1].Value}）");
            Eq(Regex.Matches(Code(Src("MachineRules.cs") + Src("PowerReader.cs")), @"(?:StashInStore|stashInStore\(\)) && HiddenStashHelper\.IsInStash\(").Count, 4,
                "四處 IsInStash 前面都先看旗標");
            string scanFlag = Body(NoComments(Src("StoreScan.cs")), "internal bool StashInStore");
            Check(scanFlag.Contains("if (_stashInStore.HasValue) return _stashInStore.Value;") && scanFlag.Contains("foreach (var item in _all)")
                && scanFlag.Contains("if (item != null && HiddenStashHelper.IsStash(item))") && scanFlag.Contains("_stashInStore = found;"),
                "StoreScan.StashInStore：全店清單掃一遍、看 HiddenStashHelper.IsStash（tag，不配置），第一次問到才掃、存起來");
            Check(NoComments(Src("StoreScan.cs")).Contains("try { s._charges = PowerReader.Build(s._all, () => s.StashInStore); }"), "建充電表時把這一份的旗標交給 PowerReader");
            Check(reader.Contains("internal bool StashInStore => Snapshot().StashInStore;"), "ReadContext.StashInStore 從這一輪的快照拿");
            string readPower = Body(rules, "static (int Max, long Income, int Use) ReadPower(");
            Check(readPower.IndexOf("MachineLogic.MirageProjectorId", StringComparison.Ordinal) < readPower.IndexOf("var b = slot.childItem;", StringComparison.Ordinal),
                "投影機：在看電池槽之前（電池槽空的也不紅）");
            Eq(MachineLogic.MirageProjectorId, "mirage_projector", "投影機的 identifier（FurnitureItemDirectory 登記的）");
            int stashCalls = 0;
            foreach (var path in Directory.GetFiles(Path.Combine(root, "mod", "src"), "*.cs"))
                stashCalls += Regex.Matches(Code(File.ReadAllText(path)), @"HiddenStashHelper\.IsInStash\(").Count;
            Eq(stashCalls, 4, "IsInStash 只有能量陣列、充能器、電流轉換器、投影機那四處叫（往上走父節點，不對每個物品叫）");

            // ── 藏匿處停放的算進「擁有」──
            string scan = NoComments(Src("StoreScan.cs"));
            string parked = Body(scan, "internal List<GameItem> ParkedItems");
            Check(parked.Contains("if (_parked != null) return _parked;")
                && parked.Contains("try { _parked = EmporiumEntry.Instance != null ? HiddenStashHelper.GetParkedItems() : null; }")
                && parked.Contains("catch (Exception e) { ItemQuickInfoMod.LogOnce(") && parked.Contains("_parked ??= new List<GameItem>();"),
                "ParkedItems：第一次問到才拿、存起來；沒有 EmporiumEntry、出錯時是空的（出錯 LogOnce）");
            Check(scan.Contains("List<GameItem> _parked;") && !Regex.IsMatch(scan, @"static List<GameItem> _parked"), "ParkedItems 是這一份自己的（跟著快照丟）");
            int parkedCalls = 0;
            foreach (var path in Directory.GetFiles(Path.Combine(root, "mod", "src"), "*.cs"))
                parkedCalls += Regex.Matches(Code(File.ReadAllText(path)), @"HiddenStashHelper\.GetParkedItems\(").Count;
            Eq(parkedCalls, 1, "GetParkedItems 只在 ParkedItems 叫（每次 new 清單、走整個停放區）");
            Check(scan.Contains("if (found != ScannerSet.All) found = AddScanners(ParkedItems, found);"), "掃描器：全店清單沒找齊時多算停放的（同樣的條件）");
            Check(scan.Contains("try { _cassettes = CassetteReader.Collect(_all, ParkedItems); }"), "卡帶：多算停放的");
            string collect = Body(NoComments(Src("CassetteReader.cs")), "internal static CassetteCollection Collect(List<GameItem> store, List<GameItem> parked)");
            Check(collect.Contains("if (parked != null)\n                foreach (var item in parked) c.TryAdd(item);"), "Collect：停放的照同樣的 TryAdd（自己的、不鎖著、同一個物品只算一次）");
            Check(!Code(Src("StoreScan.cs") + Src("CassetteReader.cs")).Contains("GetAllOwnedItemsWithStash"), "不叫遊戲的 GetAllOwnedItemsWithStash（會再走一次全店）");
        }
    }
}
