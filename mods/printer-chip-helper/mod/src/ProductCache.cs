using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProbablyStolenPrinterChipHelper
{
    /// <summary>
    /// 晶片身上讀得到的事實（產物 id、一次印幾個、是哪一種晶片）。提示框每幀直接從那張晶片讀（只有 IsTag／ReadTag 的字典查詢），
    /// 不照晶片 id 快取：可編程晶片與別的 mod 的「整合晶片」會在同一個物品上換配方（換的是 tag），照 id 快取會寫錯產物。
    /// 新選單讀的是暫時生的那張配方晶片（ChipInfo）。
    /// </summary>
    struct ChipFacts
    {
        internal string ProductId;
        /// <summary>PROGRESS_ITEM_TARGET_ITEM_COUNT_TAG（遊戲 GetFinishedItem 照它印幾個），最少當成 1。</summary>
        internal int BaseCount;
        internal bool Reload, ReloadScaled, Melee, Frame, GunPart;
        /// <summary>彈藥晶片的用量：基本值（RELOAD_CHIP_UNITS_INT）與照金屬錠純度的最少、最多（AmmoPressHelper.GetChipUnitsForPurity）。</summary>
        internal int Units, UnitsMin, UnitsMax;
        /// <summary>所需物品裡有金屬錠（有 INGOT_PURITY_TAG 的物品）：錠的品質加成才有範圍，沒有時遊戲的加成是 0。只在近戰、槍框晶片讀。</summary>
        internal bool UsesIngot;

        internal const string TargetIdTag = "PROGRESS_ITEM_TARGET_ITEM_ID_TAG";
        const string TargetCountTag = "PROGRESS_ITEM_TARGET_ITEM_COUNT_TAG";
        const string ScaledTag = "RELOAD_CHIP_INGOT_SCALED_TAG";
        const string UnitsTag = "RELOAD_CHIP_UNITS_INT";
        const string PurityLowest = "INGOT_PURITY_VERY_LOW", PurityHighest = "INGOT_PURITY_PERFECT";

        /// <summary>讀一張晶片；沒有產物 id 時回傳 false（可編程晶片沒選配方就是這樣）。</summary>
        internal static bool TryRead(GameItem chip, out ChipFacts f)
        {
            f = default;
            if (chip == null || !chip.IsTag(TargetIdTag)) return false;
            f.ProductId = chip.ReadTagString(TargetIdTag);
            if (string.IsNullOrEmpty(f.ProductId)) return false;
            f.BaseCount = Math.Max(1, chip.ReadTagInt(TargetCountTag));
            f.Reload = chip.IsTag(ChipRules.ReloadChipTag);
            f.Melee = chip.IsTag(ChipRules.MeleeChipTag);
            f.Frame = chip.IsTag(ChipRules.FrameChipTag);
            f.GunPart = chip.IsTag(ChipRules.GunPartChipTag);
            if (f.Reload)
            {
                // 遊戲的 GetChipUnits／GetChipUnitsForPurity 照抄（ChipRules.ChipUnitsForPercent）：它們用 GetTagReadonly，每次複製一份 tag，
                // 這裡每幀叫，改用 ReadTagInt（讀同一個值、不複製）。純度的百分比讀遊戲公開的表，遊戲改表時跟著變
                f.ReloadScaled = chip.IsTag(ScaledTag);
                f.Units = Math.Max(1, chip.ReadTagInt(UnitsTag));
                f.UnitsMin = f.ReloadScaled ? UnitsForPurity(f.Units, PurityLowest) : f.Units;
                f.UnitsMax = f.ReloadScaled ? UnitsForPurity(f.Units, PurityHighest) : f.Units;
            }
            if (f.Melee || f.Frame) f.UsesIngot = UsesIngotMaterial(chip);
            return true;
        }

        /// <summary>遊戲 GetChipUnitsForPurity：表裡沒有那個純度時是原本的用量。</summary>
        static int UnitsForPurity(int units, string purity) =>
            AmmoPressHelper.INGOT_UNITS_PERCENT.TryGetValue(purity, out int pct) ? ChipRules.ChipUnitsForPercent(units, pct) : units;

        /// <summary>
        /// 所需物品裡有沒有金屬錠：遊戲 CaptureIngotQuality 看用掉的物品有沒有 INGOT_PURITY_TAG。
        /// 物品 id 有沒有那個 tag 要生暫時物品才知道，照 id 快取（ProductCache.IsIngot）。
        /// </summary>
        static bool UsesIngotMaterial(GameItem chip)
        {
            foreach (var req in MachineProgressHelper.GetAdditionalRequiredItems(chip))
                if (ProductCache.IsIngot(req.itemID)) return true;
            return false;
        }
    }

    /// <summary>
    /// 晶片插在哪台 3D 印表機的晶片格裡：那台的品質、近戰批量模組、正在印的話開印時記下的錠加成、槍零件數量、彈藥用量。
    /// 「插在」＝晶片的父物品是印表機（PRINTER_TAG），而且晶片在格子物品欄以外的那一格（GameSlotInventory）：印表機的輸入、輸出、模組欄都是格子，
    /// 晶片放在輸入或輸出欄裡不算。
    /// 「正在印」要印表機在工作、而且這張晶片被鎖住（遊戲開印時 GeneralHelper.LockItem 晶片格裡的那張）：
    /// 別的 mod 給印表機多加晶片格時，同一台裡沒在印的晶片不會套到開印時記下的值。
    /// </summary>
    struct PrinterContext
    {
        internal bool InPrinter, Printing;
        internal int Quality, BatchModules, IngotBonus, GunPartCount, ReloadUnits;

        const string QualityRatioTag = "MACHINE_QUALITY_RATIO_INT";
        const string QualityBonusTag = "TOTAL_PERCENTAGE_QUALITY_BONUS_INT";

        internal static PrinterContext Read(GameItem chip, bool countBatch)
        {
            if (chip == null || !(chip.parentInventory is GameSlotInventory)) return default;
            var printer = GraphUtils.FindParentType<GameItem>(chip);
            if (printer == null || !printer.IsTag(MachinePrinter.PRINTER_TAG)) return default;
            return ReadFrom(printer, chip, countBatch);
        }

        /// <summary>
        /// 已經知道晶片插在哪台印表機時（印表機自己的提示框，晶片是從那台的晶片格拿的）直接讀，不用再往上找父物品。
        /// </summary>
        internal static PrinterContext ReadFrom(GameItem printer, GameItem chip, bool countBatch)
        {
            var c = default(PrinterContext);
            if (printer == null || chip == null) return c;
            c.InPrinter = true;
            // 遊戲 ModuleHelper.GetAjustedQuality 照抄（它用 GetTagReadonly 每次複製 tag），讀同樣的兩個 tag
            c.Quality = ChipRules.AdjustedQuality(printer.ReadTagInt(QualityRatioTag), printer.ReadTagInt(QualityBonusTag));
            if (countBatch) c.BatchModules = MachinePrinter.CountMeleeBatchModules(printer);
            // 遊戲開印時（CaptureIngotQuality）記下錠加成、槍零件數量、彈藥用量，並鎖住晶片格裡的那張（印的時候換不了配方）
            c.Printing = ChipRules.IsPrinting(printer.ReadTagString(MachineProgressHelper.MACHINE_STATE_TAG) == MachineProgressHelper.STATE_WORKING,
                                              GeneralHelper.IsItemLocked(chip));
            if (c.Printing)
            {
                c.IngotBonus = printer.ReadTagInt(MachinePrinter.PRINTER_INGOT_QUALITY_BONUS_INT);
                c.GunPartCount = printer.IsTag(MachinePrinter.PRINTER_GUN_PART_COUNT_INT)
                    ? printer.ReadTagInt(MachinePrinter.PRINTER_GUN_PART_COUNT_INT)
                    : MachinePrinter.GUN_PART_COUNT_DEFAULT;
                c.ReloadUnits = printer.IsTag(AmmoPressHelper.PRINTER_RELOAD_UNITS_INT) ? printer.ReadTagInt(AmmoPressHelper.PRINTER_RELOAD_UNITS_INT) : 0;
            }
            return c;
        }

        /// <summary>
        /// 3D 印表機插著的晶片（印表機自己的提示框）：遊戲 MachinePrinter.Printer 用 CreateMachineInventoryWindow 建機器視窗
        /// （印表機的 contentWindow），裡面是一排面板（MachineryPanelRow：電源、模組、輸入、晶片、輸出、便條），晶片格是 role「chip」的面板
        /// 裡的 GameSlotInventory（只收 PRINTER_CHIP_TAG），childItem 就是插著的晶片。
        /// **面板的 content 不是格子本身**：MachineHelper.Panel／IconPanel 先 WrapInIntake，內容是 GameInventory 或 GridPixelElement 時
        /// 包成 MachineryIntake（機器樣式的進料口外框），格子在 MachineryIntake.content（Unwrap；第一版直接判斷 panel.content，永遠找不到）。
        /// 不叫遊戲的 MachineHelper.GetBodyStorage：它每次新建一個儲存區清單，提示框每幀叫；這裡照順序看每個面板的內容（Panels 是遊戲的公開唯讀清單，
        /// 照索引讀不配置）。不比 role，只看「面板裡是單格、而且插著 3D 印表機晶片」：電池格、便條格放不進晶片，
        /// 別的 mod 給印表機多加的晶片格（不一定照遊戲的 role）也找得到；有好幾格時用第一張找到的（主線定的）。
        /// 面板都是一般的 C# 物件（不是 Unity 物件），印表機被銷毀時跟著不在，不用另外快取格子的參照。找不到是 null。
        /// </summary>
        internal static GameItem FindChip(GameItem printer)
        {
            if (printer == null) return null;
            var window = printer.contentWindow;
            if (window == null || !(window.childElement is MachineryPanelRow row)) return null;
            var panels = row.Panels;
            if (panels == null) return null;
            for (int i = 0; i < panels.Count; i++)
            {
                var panel = panels[i];
                if (panel != null && Unwrap(panel.content) is GameSlotInventory slot)
                {
                    var chip = slot.childItem;
                    if (chip != null && chip.IsTag(ChipTooltip.PrinterChipTag)) return chip;
                }
            }
            return null;
        }

        /// <summary>最多拆幾層進料口外框：遊戲只包一層，別的 mod 再包一層也認得；有上限是防呆，不會無限迴圈。</summary>
        const int MaxIntakeDepth = 4;

        /// <summary>進料口外框（MachineryIntake）包著的內容（一層一層拆，最多 MaxIntakeDepth 層）；沒包的照原樣回傳。不配置。</summary>
        static PixelElement Unwrap(PixelElement e)
        {
            for (int i = 0; i < MaxIntakeDepth && e is MachineryIntake intake; i++) e = intake.content;
            return e;
        }
    }

    /// <summary>產物的資料（暫時生一個產物讀出來，照產物 id＋語言快取）。</summary>
    sealed class ProductInfo
    {
        internal string Id;
        internal bool Exists;
        internal string Name = "", ShortDescription = "";
        /// <summary>產物所有開著的 tag（含遊戲類型）：分類、市場事件的比對用。</summary>
        internal HashSet<string> Tags = new HashSet<string>();
        internal string SpriteAtlas, SpritePath;
        /// <summary>復裝零件一盒最多幾個用量（MAX_USE_COUNT_INT，最少 1）。</summary>
        internal int Cap = 1;
        /// <summary>復裝零件、一個一件（RELOAD_COMPONENT_SINGLE_TAG）：個數就是物品數，產物行不寫盒數。</summary>
        internal bool IsSingle, IsReloadComponent;
        internal bool IsGun, IsFrame, IsMod, IsMelee;
        /// <summary>
        /// 遊戲自己的寫法組好的段落：類型標籤（CommonTooltipHelper.CreateItemTypeTooltip）＋違禁品等級（ContrabandHelper.CreateContrabandItemTooltip，遊戲物品自己的提示框也是類型標籤後面接它；只取字那層、不帶深色底，AddContrabandLine）、配件的數值（GunModHelper.CreateTooltip）。
        /// </summary>
        internal RichTextBuilder TypePart, ModStatsPart;
        /// <summary>完整的槍：印表機品質 → GunHelper.CreateTooltip 組好的段落（品質 0 是基本值）。</summary>
        internal readonly Dictionary<int, RichTextBuilder> GunStats = new Dictionary<int, RichTextBuilder>();
        /// <summary>完整的槍：印表機品質 → 六項的值（排列用，和 GunStats 同一把暫時的槍讀的，就是提示框寫的目前值）。</summary>
        internal readonly Dictionary<int, RowValue[]> GunValues = new Dictionary<int, RowValue[]>();
        /// <summary>配件：六項的值（主值固定值 MOD_BASE_*_TAG、次值百分比 GUN_*_TAG；排列用）。不是配件時 null。</summary>
        internal RowValue[] ModValues;
        /// <summary>
        /// 市場事件的加成（GetCurrentValue 裡的 eventMult）＋復裝零件一盒裝幾個 → 價格。事件變了才重算。
        /// 算失敗時存 PriceEntry.FailedEntry，同一組不再生暫時物品重試（語言換了整個產物重建時才重試）。
        /// </summary>
        internal readonly Dictionary<PriceKey, PriceEntry> Prices = new Dictionary<PriceKey, PriceEntry>();
        /// <summary>選單的圖示（第一次用到才載入）。</summary>
        internal Sprite Icon;
        internal bool IconLoaded;
    }

    /// <summary>單個產物的價格：預估價值（含市場事件）、基礎價值；近戰武器另外照四種狀態各算一次預估價值（差、普通、良好、極佳）。</summary>
    sealed class PriceEntry
    {
        internal long Est, Base;
        internal long[] EstByCondition;
        internal bool Failed;

        /// <summary>算失敗的記號（共用一份）：查到它就當成沒有價格。</summary>
        internal static readonly PriceEntry FailedEntry = new PriceEntry { Failed = true };
    }



    /// <summary>新選單的一列要的晶片資料（暫時生那張配方晶片讀出來，照晶片 id＋語言快取）。</summary>
    sealed class ChipInfo
    {
        internal string Id;
        internal bool Exists, HasProduct;
        /// <summary>讀的時候出錯：新選單把這一列放「其他」、沒有滑鼠提示（之後開選單照這份，不再重讀；語言換了才重讀）。</summary>
        internal bool Failed;
        internal ChipFacts Facts;
        internal string RecipeName = "";
        /// <summary>晶片的「所需工作量」（PROGRESS_ITEM_TARGET_TAG；遊戲的提示框在有 PROGRESS_ITEM_TAG 時寫它）：排列用。</summary>
        internal bool HasWork;
        internal int Work;
        /// <summary>分類要的晶片 tag（ChipRules.ChipTagsForCategory 裡有的）。</summary>
        internal HashSet<string> CategoryTags = new HashSet<string>();
        /// <summary>
        /// 需要的印表機模組（ChipRules.ClassifyNeed）：生暫時晶片時讀一次。晶片不存在、讀不出來時是 Unknown（只在模組的「全部」出現）。
        /// </summary>
        internal Need Need = Need.Unknown;
        /// <summary>晶片自己的提示框那幾行（遊戲的 CreateSourceItemDefaultTooltip＋彈藥晶片的 CreateChipTooltip）：滑鼠提示用。</summary>
        internal RichTextBuilder ChipPart;
    }

    /// <summary>
    /// 要生暫時物品才讀得到的資料都在這裡快取：產物、配方晶片、某個物品是不是金屬錠。
    /// 遊戲的提示框每幀重組，所以每幀只查字典；第一次遇到某個 id 才生暫時物品（遊戲 GetRecipeName 的寫法：DirectoryMaster.Create、讀完 Destroy）。
    /// 名稱、說明、段落都跟語言，語言換了整個清掉。
    /// </summary>
    static class ProductCache
    {
        const string ConditionCategory = ItemFeatureList.CATEGORY_EQUIPMENT_CONDITION;
        const string IngotPurityTag = "INGOT_PURITY_TAG";
        const string MaxUseTag = "MAX_USE_COUNT_INT";
        const string ReloadComponentTag = "RELOAD_COMPONENT_TAG";
        const string SingleComponentTag = "RELOAD_COMPONENT_SINGLE_TAG";
        const string ProgressItemTag = "PROGRESS_ITEM_TAG";
        /// <summary>每個產物的品質、事件變體最多留幾份（印表機品質與市場事件的組合不多，這只是防呆）。</summary>
        const int MaxVariants = 64;

        static string _locale;
        static readonly Dictionary<string, ProductInfo> _products = new Dictionary<string, ProductInfo>();
        static readonly Dictionary<string, ChipInfo> _chips = new Dictionary<string, ChipInfo>();
        static readonly Dictionary<string, bool> _ingots = new Dictionary<string, bool>();

        /// <summary>上次建產物快取時玩家的許可證（CheckPermits 比對用；複製的，不是遊戲清單的參照）。</summary>
        static readonly List<(string, int)> _permits = new List<(string, int)>();

        /// <summary>
        /// 語言換了就清掉（名稱、說明、遊戲組好的段落都是那個語言的字）；許可證變了也清掉產物（CheckPermits）。回傳目前的語言代碼。
        /// 提示框每幀、新選單打開時都先叫它，所以兩件事都在這裡查。
        /// </summary>
        internal static string CheckLocale()
        {
            CheckPermits();
            string code = LocHelper.GetCurrentLocaleCode() ?? "";
            if (code != _locale)
            {
                if (_locale != null) PrinterChipHelperMod.DebugLog($"語言換成 {code}，清掉快取（產物 {_products.Count}、配方晶片 {_chips.Count}）");
                _locale = code;
                _products.Clear();
                _chips.Clear();
                ChipTooltip.ClearCache();
                DisplayProbe.ClearCache();
            }
            return code;
        }

        /// <summary>
        /// 玩家目前的許可證（PlayerStore.ActivePermits）。先看 PlayerStore.HasInstance：Instance 在沒有時會新建一個（主選單等），這裡不能替遊戲建。
        /// 沒有存檔、清單是 null 時 null（當成沒有許可證）。
        /// </summary>
        static List<(string, int)> CurrentPermits() => PlayerStore.HasInstance ? PlayerStore.Instance.ActivePermits : null;

        /// <summary>
        /// 許可證變了（拿到新的許可證 OnPermitGranted／GrantedFromPermit、被收回 OnPermitRevoked、讀了別的存檔、CoverSecuritySupply 補的）：
        /// 清掉產物（類型與違禁品那行、tag、價格、槍的數值都在 ProductInfo 裡）與組好的提示框段落、選單的滑鼠提示，下次用到時照新的許可證重建。
        /// 配方晶片（ChipInfo）與金屬錠的快取和許可證無關，不清。
        /// 提示框每幀叫：照索引逐筆比上次記下的（ChipRules.SamePermits，不配置），變了才複製一份、清快取。
        /// </summary>
        static void CheckPermits()
        {
            var now = CurrentPermits();
            if (ChipRules.SamePermits(_permits, now)) return;
            ChipRules.CopyPermits(now, _permits);
            PrinterChipHelperMod.DebugLog($"許可證變了（現在 {_permits.Count} 筆），清掉產物的快取（{_products.Count} 個）");
            _products.Clear();
            ChipTooltip.ClearCache();
        }

        /// <summary>
        /// 暫時生的產物套上玩家的許可證，和實際印出來的一樣：遊戲印東西用 DirectoryMaster.Item，它最後叫 PermitHelper.OnNewItemCreated
        /// （有對應的許可證時把違禁品改成 RESTRICTED_N 類型、拿掉違禁品狀態）；我們照 GetRecipeName 的寫法用 DirectoryMaster.Create，不會套，要自己叫。
        /// OnNewItemCreated 只改這個物品自己的 tag 與類型，沒有別的副作用；它直接讀 PlayerStore.Instance.ActivePermits，
        /// 沒有 PlayerStore 或清單是 null 時不叫（不替遊戲新建 PlayerStore、不丟 NullReferenceException）。
        /// </summary>
        static void ApplyPermits(GameItem item)
        {
            var permits = CurrentPermits();
            if (permits == null || permits.Count == 0) return;
            PermitHelper.OnNewItemCreated(item);
        }

        /// <summary>產物的資料；第一次遇到這個 id 時生暫時物品讀。產物 id 不存在時回傳 Exists＝false 的那份（也快取，不會每幀再查目錄）。</summary>
        internal static ProductInfo Product(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_products.TryGetValue(id, out var p)) return p;
            p = new ProductInfo { Id = id };
            _products[id] = p;
            if (!DirectoryMaster.Has<GameItem>(id)) return p;
            var item = DirectoryMaster.Create<GameItem>(id);
            if (item == null) return p;
            try
            {
                ApplyPermits(item);
                p.Name = item.GetDisplayName() ?? "";
                p.ShortDescription = item.shortDescription ?? "";
                foreach (var kv in item.modifiedState.dict)
                    if (kv.Value != null && kv.Value.IsEnabled()) p.Tags.Add(kv.Key);
                p.SpriteAtlas = item.spriteAtlasPath;
                p.SpritePath = item.spritePath;
                p.Cap = Math.Max(1, item.ReadTagInt(MaxUseTag));
                p.IsReloadComponent = item.IsTag(ReloadComponentTag);
                p.IsSingle = item.IsTag(SingleComponentTag);
                p.IsGun = item.IsTag("ADV_GUN_TAG");
                p.IsFrame = item.IsTag("GUN_FRAME_TAG");
                p.IsMod = item.IsTag(GunModHelper.WEAPON_MOD_TAG);
                p.IsMelee = item.IsGameItemType("MELEE_WEAPON");
                // 類型標籤、違禁品等級與配件數值直接叫遊戲自己的方法寫進我們的 builder：字與顏色和產物自己的提示框一樣。
                // 違禁品那行只取字那層、不帶深色底（AddContrabandLine）。
                // 違禁品那行是粗體：遊戲的 Add 只在介面縮放 > 1 時真的用粗體，這裡照建快取那時的縮放（換語言時重建）
                p.TypePart = new RichTextBuilder();
                CommonTooltipHelper.CreateItemTypeTooltip(p.TypePart, item);
                AddContrabandLine(p.TypePart, item);
                if (p.IsMod)
                {
                    p.ModStatsPart = new RichTextBuilder();
                    GunModHelper.CreateTooltip(p.ModStatsPart, item);
                    p.ModValues = ReadModValues(item);
                }
                if (p.IsGun)
                {
                    var stats = new RichTextBuilder();
                    GunHelper.CreateTooltip(stats, item);
                    p.GunStats[0] = stats;
                    p.GunValues[0] = ReadGunValues(item);
                }
                if (!p.IsReloadComponent) FillPrice(p, item, new PriceKey(EventMult(p), 0), p.IsMelee);
                p.Exists = true;
                PrinterChipHelperMod.DebugLog($"快取產物 {id}：{p.Name}（{(p.IsGun ? "槍" : p.IsFrame ? "槍框" : p.IsMod ? "配件" : p.IsMelee ? "近戰" : "其他")}）");
            }
            finally
            {
                item.Destroy();
            }
            return p;
        }

        /// <summary>
        /// 違禁品等級那行，**不帶深色底**：遊戲的 ContrabandHelper.CreateContrabandItemTooltip 寫的那行有黑色底色
        /// （AddLine 的 backgroundColor＝Black）。遊戲提示框中間的小空行（AddEmptyLine(14)＝「&lt;size=14px&gt; &lt;/size&gt;」）在字那層是小小一行，
        /// 底色那層（RichTextBuilder.TextSlice.GetString 用 GetFillString 把整串標籤換成空白）卻是一般大小的空白，小空行以下的底色都往上偏；
        /// 晶片與印表機的提示框裡小空行在我們這段上面，深色底就偏掉了（第二輪實機測試第 6、7、9 步）。
        /// 所以照樣叫遊戲的方法、寫進一個暫時的 builder，Build() 取字那層（richTextForeground：遊戲的顏色與粗體標籤都在裡面），
        /// 用 AddLine 接進 dst、不帶底色：字串、顏色、粗體都還是遊戲的，只少了深色底。
        /// - AddLine 的顏色是 None：RenderHandler.ApplyRichTextColorTag 對 None 原樣回傳、Style 沒有粗斜體也原樣，不會再包一層標籤。
        /// - 字裡有標籤不影響遊戲的換行：TextSlice.GetLength 不算 &lt;…&gt; 裡的字；底色那層這一行是同長度的空白（行尾的空白，TMP 不拿來折行）。
        /// - Build() 照 maxCharWidth 自動換行，違禁品那行很短碰不到；結尾的換行去掉（Build 不寫最後的待換行，保險起見）。
        /// 產物不是違禁品時遊戲什麼都不寫，這裡也不加。
        /// </summary>
        static void AddContrabandLine(RichTextBuilder dst, GameItem item)
        {
            var tmp = new RichTextBuilder();
            ContrabandHelper.CreateContrabandItemTooltip(tmp, item);
            if (tmp.IsEmpty()) return;
            var built = tmp.Build();
            string line = built != null ? built.richTextForeground : null;
            if (string.IsNullOrEmpty(line)) return;
            line = line.TrimEnd('\n', '\r');
            if (line.Length == 0) return;
            dst.AddLine(line);
        }

        /// <summary>
        /// 完整的槍在某個印表機品質下的數值段落：暫時生一把、照遊戲印完時的做法 GunHelper.MultiplyBaseStat，再叫遊戲的 GunHelper.CreateTooltip。
        /// 每個品質只生一次。生不出來或出錯也記住（存 null，例外照樣往外丟、由提示框記一次），不會每幀再生暫時物品重試；語言換了整個產物重建時才重試。
        /// </summary>
        internal static RichTextBuilder GunStatsFor(ProductInfo p, int quality)
        {
            if (p == null || !p.IsGun) return null;
            if (p.GunStats.TryGetValue(quality, out var part)) return part;
            if (p.GunStats.Count >= MaxVariants)
            {
                p.GunStats.Clear();
                p.GunValues.Clear();
            }
            p.GunStats[quality] = null;
            p.GunValues[quality] = null;
            var item = DirectoryMaster.Create<GameItem>(p.Id);
            if (item == null) return null;
            try
            {
                ApplyPermits(item);
                if (quality != 0) GunHelper.MultiplyBaseStat(item, quality);
                part = new RichTextBuilder();
                GunHelper.CreateTooltip(part, item);
                p.GunStats[quality] = part;
                p.GunValues[quality] = ReadGunValues(item);
                PrinterChipHelperMod.DebugLog($"快取槍的數值：{p.Id}，印表機品質 {quality}");
                return part;
            }
            finally
            {
                item.Destroy();
            }
        }

        /// <summary>
        /// 完整的槍在某個印表機品質下的六項（新選單的排列）：和 GunStatsFor 同一把暫時的槍讀的（沒有就先叫它生一次）。讀不出來時 null。
        /// </summary>
        internal static RowValue[] GunValuesFor(ProductInfo p, int quality)
        {
            if (p == null || !p.IsGun) return null;
            if (!p.GunValues.TryGetValue(quality, out var values))
            {
                GunStatsFor(p, quality);
                p.GunValues.TryGetValue(quality, out values);
            }
            return values;
        }

        /// <summary>
        /// 槍的六項：遊戲 GunHelper.CreateTooltipLine 在有那個基本值 tag（GUN_*_TAG）時寫目前值（GUN_CURRENT_*_TAG），所以讀同樣的值；
        /// 沒有那個 tag 的（提示框不寫）是「沒有這一項」。只在建快取時對暫時的槍讀一次。
        /// </summary>
        static RowValue[] ReadGunValues(GameItem item)
        {
            var v = new RowValue[ChipRules.StatTags.Length];
            for (int i = 0; i < v.Length; i++)
                v[i] = item.IsTag(ChipRules.StatTags[i]) ? RowValue.Gun(item.ReadTagInt(ChipRules.StatCurrentTags[i])) : RowValue.None;
            return v;
        }

        /// <summary>配件的六項：遊戲 GunModHelper.CreateTooltipElement 寫的固定值（MOD_BASE_*_TAG）與百分比（GUN_*_TAG），都是 0 的那一項不寫。</summary>
        static RowValue[] ReadModValues(GameItem item)
        {
            var v = new RowValue[ChipRules.StatTags.Length];
            for (int i = 0; i < v.Length; i++)
                v[i] = RowValue.Mod(item.ReadTagInt(ChipRules.ModBaseTags[i]), item.ReadTagInt(ChipRules.StatTags[i]));
            return v;
        }

        /// <summary>
        /// 產物目前的價格。eventMult 是這一刻市場事件對它的加成（EventMult），和快取的不同（事件變了）時才生暫時物品重算。
        /// needConditions：近戰晶片要四種狀態的預估價值（印出來的狀態看擲骰與品質，價格跟著狀態變）。
        /// uses：復裝零件一盒裝幾個（＞ 0 時照遊戲 AmmoPressHelper.CreatePrintedComponents：先 SetCurrentUseCount 再 RefreshComponentValue；
        /// 0＝暫時物品原本的樣子）。
        /// 算失敗時記住（FailedEntry），例外照樣往外丟、由呼叫的人記一次；之後同一組直接回 null，不會每幀生暫時物品再丟例外。
        /// </summary>
        internal static PriceEntry Price(ProductInfo p, long eventMult, bool needConditions, int uses = 0)
        {
            if (p == null || !p.Exists) return null;
            var key = new PriceKey(eventMult, uses);
            if (p.Prices.TryGetValue(key, out var e))
            {
                if (e.Failed) return null;
                if (!needConditions || e.EstByCondition != null) return e;
            }
            if (p.Prices.Count >= MaxVariants) p.Prices.Clear();
            p.Prices[key] = PriceEntry.FailedEntry;
            var item = DirectoryMaster.Create<GameItem>(p.Id);
            if (item == null) return null;
            try
            {
                ApplyPermits(item);
                if (uses > 0)
                {
                    UseCountHelper.SetCurrentUseCount(item, uses);
                    AmmoPressHelper.RefreshComponentValue(item);
                }
                return FillPrice(p, item, key, needConditions);
            }
            finally { item.Destroy(); }
        }

        /// <summary>
        /// 照遊戲提示框的價格行算（GameItemElement.GetTooltipBasic）：預估價值 GetCurrentValue(false, true, true, false, 0)、基礎價值 GetBaseValue()。
        /// 狀態的四個價格：換掉暫時物品的狀態特性再算（遊戲印近戰武器時就是這樣加上狀態，MachinePrinter.ApplyPrintedMeleeCondition）；
        /// 順序是 ChipRules.MeleeCondition 的 0～3（差、普通、良好、極佳）。
        /// </summary>
        static PriceEntry FillPrice(ProductInfo p, GameItem item, PriceKey key, bool needConditions)
        {
            var e = new PriceEntry
            {
                Est = item.GetCurrentValue(false, true, true, false, 0L),
                Base = item.GetBaseValue(),
            };
            if (needConditions)
            {
                var conds = new[]
                {
                    ItemFeatureList.EquipmentCondition.Poor, ItemFeatureList.EquipmentCondition.Fair,
                    ItemFeatureList.EquipmentCondition.Good, ItemFeatureList.EquipmentCondition.Excellent,
                };
                e.EstByCondition = new long[conds.Length];
                for (int i = 0; i < conds.Length; i++)
                {
                    item.RemoveFeatureByCategory(ConditionCategory);
                    item.AddItemFeature(ItemFeatureList.EquipementConditionFeature(conds[i]));
                    e.EstByCondition[i] = item.GetCurrentValue(false, true, true, false, 0L);
                }
            }
            p.Prices[key] = e;
            return e;
        }

        /// <summary>
        /// 這一刻的市場事件對這個產物的加成：照遊戲 GetCurrentValue 的算法（活動中的事件，每筆議價資料的物品類型產物有的話加上它的值）。
        /// 遊戲同一幀已經為提示框算過事件清單（GetActiveEventsForPricing 每幀快取），這裡只是走一遍清單、查產物的 tag，不配置。
        /// </summary>
        internal static long EventMult(ProductInfo p)
        {
            if (p == null) return 0;
            var mgr = StoreStation.Instance.storeEventManager;
            if (mgr == null) return 0;
            var events = mgr.GetActiveEventsForPricing();
            if (events == null) return 0;
            long m = 0;
            for (int i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                if (ev == null || ev.negociationDatas == null) continue;
                for (int j = 0; j < ev.negociationDatas.Count; j++)
                {
                    var nd = ev.negociationDatas[j];
                    if (nd != null && nd.itemType != null && p.Tags.Contains(nd.itemType)) m += nd.value;
                }
            }
            return m;
        }

        /// <summary>
        /// 某個物品是不是金屬錠（有 INGOT_PURITY_TAG）。照 id 快取（不跟語言）。
        /// 先記成 false 再查：生暫時物品出錯時（例外照樣往外丟、由提示框記一次）就當成不是，不會每幀再生一次。
        /// </summary>
        internal static bool IsIngot(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (_ingots.TryGetValue(id, out var v)) return v;
            _ingots[id] = false;
            v = false;
            if (DirectoryMaster.Has<GameItem>(id))
            {
                var item = DirectoryMaster.Create<GameItem>(id);
                if (item != null)
                {
                    try { v = item.IsTag(IngotPurityTag); }
                    finally { item.Destroy(); }
                }
            }
            _ingots[id] = v;
            return v;
        }

        /// <summary>
        /// 新選單一列的晶片資料；第一次遇到這個 id 時生暫時晶片讀。配方名稱用遊戲的 GetRecipeName（它自己也照語言快取）。
        /// 先存一份再讀：出錯時（例外照樣往外丟，由新選單那一列接住）留下讀到一半的那份，不會每次開選單都再生一次。
        /// </summary>
        internal static ChipInfo Chip(string id)
        {
            if (id == null) id = "";
            if (_chips.TryGetValue(id, out var c)) return c;
            c = new ChipInfo { Id = id, RecipeName = id };
            _chips[id] = c;
            GameItem item = null;
            try
            {
                c.RecipeName = ProgrammableChipHelper.GetRecipeName(id) ?? id;
                if (id.Length == 0 || !DirectoryMaster.Has<GameItem>(id)) return c;
                item = DirectoryMaster.Create<GameItem>(id);
                if (item == null) return c;
                c.Exists = true;
                c.HasProduct = ChipFacts.TryRead(item, out c.Facts);
                // 所需工作量：遊戲的晶片提示框（CreateSourceItemDefaultTooltip）在有 PROGRESS_ITEM_TAG 時寫 PROGRESS_ITEM_TARGET_TAG
                c.HasWork = item.IsTag(ProgressItemTag);
                if (c.HasWork) c.Work = item.ReadTagInt(MachineProgressHelper.PROGRESS_ITEM_TARGET_TAG);
                foreach (var tag in ChipRules.ChipTagsForCategory)
                    if (item.IsTag(tag)) c.CategoryTags.Add(tag);
                // 需要的印表機模組：遊戲每次新建一個清單，所以只在這裡讀一次、存起來，不在每次開選單時讀
                c.Need = ChipRules.ClassifyNeed(MachineProgressHelper.GetRequiredMachineTags(item),
                    MachinePrinter.PRINTER_METAL_PRINTING_TAG, MachinePrinter.PRINTER_CNC_TAG);
                c.ChipPart = new RichTextBuilder();
                MachineProgressHelper.CreateSourceItemDefaultTooltip(c.ChipPart, item);
                AmmoPressHelper.CreateChipTooltip(c.ChipPart, item);
            }
            catch
            {
                c.Failed = true;
                throw;
            }
            finally
            {
                if (item != null) item.Destroy();
            }
            return c;
        }

        /// <summary>選單的產物圖示：物品的圖集與名稱（RenderHandler.TryLoadFromAtlas，找不到不印警告）。拿不到是 null，選單留空位。</summary>
        internal static Sprite Icon(ProductInfo p)
        {
            if (p == null || !p.Exists) return null;
            if (!p.IconLoaded)
            {
                p.IconLoaded = true;
                if (!string.IsNullOrEmpty(p.SpriteAtlas) && !string.IsNullOrEmpty(p.SpritePath))
                {
                    try { p.Icon = RenderHandler.TryLoadFromAtlas(p.SpriteAtlas, p.SpritePath); }
                    catch (Exception e) { PrinterChipHelperMod.LogOnce($"載入圖示 {p.SpriteAtlas}/{p.SpritePath}", e); }
                }
            }
            return p.Icon;
        }
    }
}
