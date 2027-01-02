using System;
using System.Collections.Generic;

namespace ProbablyStolenPrinterChipHelper
{
    /// <summary>
    /// 新選單的分類。宣告的順序就是下拉選單的順序（ChipRules.MenuOrder）。
    /// 配件的五個槽位與「特殊插槽」是產物實際的分類；ModAll 只當篩選用（任何一種配件都算進去），產物本身不會被分成 ModAll，
    /// 除非它是配件、卻沒有認得的槽位 tag（例如別的 mod 加的新槽位），那時只出現在「全部」與「配件：全部」。
    /// </summary>
    enum Category
    {
        All,
        Gun,
        FramePart,
        ModAll,
        ModRail,
        ModUnderRail,
        ModBarrel,
        ModMagazine,
        ModStock,
        ModSpecial,
        Melee,
        Ammo,
        Bottle,
        Other,
    }

    /// <summary>
    /// 新選單的「模組」篩選：晶片需要的印表機模組，每個配方剛好歸到一種（ChipRules.ClassifyNeed）。
    /// 宣告的順序就是下拉選單的順序（ChipRules.NeedOrder）。All 只當篩選用（每一列都算）。
    /// Unknown：讀的時候出錯、晶片不存在的列，不知道要什麼模組，只在「全部」出現，不列成選項、不計數；放在最後、不在 NeedOrder 裡。
    /// </summary>
    enum Need
    {
        All,
        /// <summary>不用任何模組。</summary>
        NoModule,
        /// <summary>只要金屬列印。</summary>
        Metal,
        /// <summary>只要電腦數控。</summary>
        Cnc,
        /// <summary>金屬列印與電腦數控都要（沒有別的）。</summary>
        Both,
        /// <summary>要這兩種以外的任何標記（別的 mod 加的機器或模組；有金屬列印也算這裡）。</summary>
        OtherModule,
        Unknown,
    }

    /// <summary>整數範圍（含兩端）。Min＝Max 時就是單一個值，畫面上不寫成範圍。</summary>
    struct IntRange : IEquatable<IntRange>
    {
        internal readonly int Min, Max;

        internal IntRange(int a, int b)
        {
            Min = Math.Min(a, b);
            Max = Math.Max(a, b);
        }

        internal static IntRange Single(int v) => new IntRange(v, v);
        internal bool IsSingle => Min == Max;

        public bool Equals(IntRange o) => Min == o.Min && Max == o.Max;
        public override bool Equals(object obj) => obj is IntRange o && Equals(o);
        public override int GetHashCode() => unchecked(Min * 397 ^ Max);
        public override string ToString() => IsSingle ? Min.ToString() : Min + ".." + Max;
    }

    /// <summary>
    /// 新選單的排列。宣告的順序就是排列下拉選單的順序：名稱、價格、工作量、已有數量（1.2.0）、六項槍匠參數。
    /// 預設方向（自然方向）：名稱 A–Z、價格與六項高到低、工作量與已有數量低到高（ChipRules.IsDescending）；
    /// 排列下拉右邊的按鈕可以反過來（ChipRules.Sort 的 reversed）。
    /// </summary>
    enum SortKind
    {
        Name,
        Price,
        Work,
        Stock,
        Firepower,
        Style,
        Reliability,
        Recoil,
        Ergonomics,
        Accuracy,
    }

    /// <summary>
    /// 一列在某種排法下的值：排序比它，清單右邊的數值欄寫它（ChipRules.FormatValue）。
    /// Has＝false 是「沒有這一項」（排在最後、數值欄寫「—」）。Min～Max 是主值（範圍：近戰的狀態、彈藥用量影響價格；排序照最小值），
    /// Secondary 是次值（配件的百分比，同主值時再比；其他是 0）。IsMod：數值欄照配件的寫法「+固定/+百分比」。
    /// </summary>
    struct RowValue
    {
        internal bool Has, IsMod;
        internal long Min, Max, Secondary;

        internal static RowValue None => default;
        internal static RowValue Plain(long v) => Plain(v, v);

        internal static RowValue Plain(long a, long b) =>
            new RowValue { Has = true, Min = Math.Min(a, b), Max = Math.Max(a, b) };

        /// <summary>完整的槍的一項：照印表機品質算出來的值（和提示框寫的數字一樣），次值 0。</summary>
        internal static RowValue Gun(int value) => Plain(value);

        /// <summary>配件的一項：主值是固定值（MOD_BASE_*_TAG）、次值是百分比（GUN_*_TAG）；兩個都是 0 時算「沒有這一項」。</summary>
        internal static RowValue Mod(int baseValue, int percent) =>
            baseValue == 0 && percent == 0
                ? None
                : new RowValue { Has = true, IsMod = true, Min = baseValue, Max = baseValue, Secondary = percent };
    }

    /// <summary>
    /// 新選單的一列：晶片 id、配方名稱（遊戲的 GetRecipeName）、產物名稱（沒有產物時是 null）、分類。
    /// RecipeShown、ProductShown：畫面上實際顯示的字（DisplayProbe 讀的；和原字一樣時是 null）。
    /// 繁中 mod 只在 TMP 顯示時把簡中轉成繁中，遊戲給的名稱是簡體、玩家打的是繁體，所以搜尋兩種都比。
    /// DisplayName：清單上寫的「產物名稱 x數量」（ChipRules.RowName；沒有產物時是配方名稱）。
    /// Price、Work、Stats（六項，順序照 ChipRules.StatTags）：排列用的值；沒算的是 RowValue.None。
    /// Stock：店裡已有幾個（沒裝在槍上的那個數）；只在照已有數量排時才數（ChipMenu），其他時候是 RowValue.None。
    /// Need：晶片需要的印表機模組；讀的時候出錯、晶片不存在的是 Unknown（預設就是它，建列時從 ChipInfo 填）。
    /// </summary>
    sealed class RecipeEntry
    {
        internal string Id;
        internal string RecipeName;
        internal string ProductName;
        internal string DisplayName;
        internal string RecipeShown, ProductShown;
        internal Category Category;
        internal Need Need = Need.Unknown;
        internal RowValue Price, Work, Stock;
        internal RowValue[] Stats;
    }

    /// <summary>
    /// 價格快取的鍵（ProductCache.Price）：市場事件的加成、復裝零件一盒裝幾個（0＝暫時物品原本的樣子）。
    /// 實作 IEquatable，查字典時不裝箱。不碰遊戲型別，放這裡給離線測試。
    /// </summary>
    struct PriceKey : IEquatable<PriceKey>
    {
        internal long EventMult;
        internal int Uses;

        internal PriceKey(long eventMult, int uses)
        {
            EventMult = eventMult;
            Uses = uses;
        }

        public bool Equals(PriceKey o) => EventMult == o.EventMult && Uses == o.Uses;
        public override bool Equals(object obj) => obj is PriceKey o && Equals(o);
        public override int GetHashCode() => unchecked(EventMult.GetHashCode() * 397 ^ Uses);
    }

    /// <summary>一盒（一個印出來的物品）的價格：預估價值（含市場事件）與基礎價值。</summary>
    struct BoxPrice
    {
        internal long Est, Base;

        internal BoxPrice(long est, long baseValue)
        {
            Est = est;
            Base = baseValue;
        }
    }

    /// <summary>
    /// 彈藥晶片的數量與價格（ChipRules.AmmoPrice 算的）：個數（用量）、盒數、要不要在產物行寫盒數、
    /// 價格行的預估與基礎價值（範圍）、整批合計（範圍）。
    /// </summary>
    struct AmmoPriceResult
    {
        internal IntRange Count, Boxes;
        internal bool ShowBoxes;
        internal long EstMin, EstMax, BaseMin, BaseMax;
        internal bool HasTotal;
        internal long TotalMin, TotalMax;
    }

    /// <summary>
    /// 「已有這個配方」算不算可編程晶片記住的配方（設定 RecipeCheck 的三選一；ChipRules.ParseRecipeMode 從設定的字轉過來）：
    /// Off 不寫；ChipsOnly 只看店裡的實體晶片；WithProgrammable 實體或自己的可編程晶片記住的配方。
    /// </summary>
    enum RecipeMode
    {
        Off,
        ChipsOnly,
        WithProgrammable,
    }

    /// <summary>
    /// 店裡自己的晶片（全店清單＋垃圾場藏匿處停放的，自己的、不在垃圾桶今晚會清掉的、不在鎖著的箱子裡；RecipeCheck.Collect 收）：
    /// 實體晶片的 identifier，與自己的可編程晶片記住的配方（記憶裡的晶片 identifier＋選用中的那個）。三選一在 Has 才套，換設定不用重收。
    /// 不碰 Unity：哪些物品、是不是自己的在 RecipeCheck，離線測試直接 Add（照物品速覽的同一套算法）。
    /// </summary>
    sealed class RecipeSet
    {
        readonly HashSet<string> _chips = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> _remembered = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// 加一片自己的晶片：identifier 算「實體」（可編程晶片本身也收，但它被賣時不問，ChipRules.AsksRecipe）；可編程晶片另外把記憶
        /// （memory：遊戲 PROGRAMMABLE_CHIP_MEMORY_STRING，分號隔開）與選用中的配方（active：PROGRAMMABLE_CHIP_ACTIVE_STRING）算進「記住的配方」
        /// （選用中的照理在記憶裡，兩個都收以防萬一）。identifier 是空的不收。
        /// </summary>
        internal void Add(string identifier, bool programmable, string memory = null, string active = null)
        {
            if (!string.IsNullOrEmpty(identifier)) _chips.Add(identifier);
            if (!programmable) return;
            foreach (var id in ChipRules.ParseMemory(memory)) _remembered.Add(id);
            if (!string.IsNullOrEmpty(active)) _remembered.Add(active);
        }

        /// <summary>
        /// 店裡有沒有同一種（同一種＝晶片的 identifier 一樣）：Off 一律 false；ChipsOnly 只看實體；WithProgrammable 實體或記住的配方。
        /// </summary>
        internal bool Has(string identifier, RecipeMode mode)
        {
            if (mode == RecipeMode.Off || string.IsNullOrEmpty(identifier)) return false;
            if (_chips.Contains(identifier)) return true;
            return mode == RecipeMode.WithProgrammable && _remembered.Contains(identifier);
        }

        /// <summary>實體幾種、記住的配方幾種（除錯 log 用）。</summary>
        internal int ChipKinds => _chips.Count;
        internal int RememberedKinds => _remembered.Count;
    }

    /// <summary>
    /// 不碰 Unity 與遊戲型別的規則，mod/verify 離線測：
    /// 產物分類、下拉選單只列有的分類與數量、晶片需要的模組（歸類、下拉的項目與數量、記住的種類）、清單每列的名稱、
    /// 排序（名稱與九種數值，正反兩個方向）與篩選（分類、模組、搜尋）、方向按鈕的字、數值欄的字、
    /// 分類與模組下拉的寬度上限、下拉選單展開的清單要加寬多少、隨印表機變的數值的換算、「已有這個配方」的設定與要不要問、可編程晶片的記憶、垃圾桶今晚會清掉的、
    /// 「店裡已有幾個」怎麼數一個物品（算不算、算在槍上還是沒裝的、算幾個）與寫哪一句。
    /// tag 名稱是遊戲的識別字串（不是給玩家看的文字），照遊戲的常數寫在這裡，離線測試才不需要遊戲的組件。
    /// </summary>
    static class ChipRules
    {
        // 晶片的 tag（MachinePrinter、AmmoPressHelper 的常數）
        internal const string ReloadChipTag = "PRINTER_RELOAD_CHIP_TAG";
        internal const string MeleeChipTag = "PRINTER_MELEE_CHIP_TAG";
        internal const string FrameChipTag = "PRINTER_FRAME_CHIP_TAG";
        internal const string GunPartChipTag = "PRINTER_GUN_PART_CHIP_TAG";

        /// <summary>分類要看的晶片 tag：讀晶片時只問這幾個（ChipRules.Classify 的 chipTags 只會有這些）。</summary>
        internal static readonly string[] ChipTagsForCategory = { ReloadChipTag, MeleeChipTag, FrameChipTag, GunPartChipTag };

        // 產物的 tag 與遊戲類型（遊戲類型也是 tag：GameItem.SetGameItemType 會 EnableTag）
        const string ReloadComponentTag = "RELOAD_COMPONENT_TAG";
        const string AmmunitionType = "AMMUNITION";
        const string GunFrameTag = "GUN_FRAME_TAG";
        const string GunPartId = "gun_part";
        const string AdvGunTag = "ADV_GUN_TAG";
        const string FirearmType = "FIREARM";
        const string WeaponModTag = "WEAPON_MOD_TAG";
        const string GunModType = "GUN_MOD";
        const string MeleeType = "MELEE_WEAPON";
        const string LiquidContainerTag = "LIQUID_CONTAINER_TAG";
        const string WineContainerTag = "WINE_CONTAINER_TAG";

        /// <summary>
        /// 配件的槽位 tag 與分類，照這個順序比（一個配件有好幾個槽位 tag 時取前面的）。
        /// 消音器另有 MOD_SUPPRESSOR_TAG，但遊戲同時給它 MOD_BARREL_TAG（GunModHelper.InitGunModBarrel），分在槍管。
        /// </summary>
        static readonly KeyValuePair<string, Category>[] ModSlots =
        {
            new KeyValuePair<string, Category>("MOD_RAIL_TAG", Category.ModRail),
            new KeyValuePair<string, Category>("MOD_UNDER_RAIL_TAG", Category.ModUnderRail),
            new KeyValuePair<string, Category>("MOD_BARREL_TAG", Category.ModBarrel),
            new KeyValuePair<string, Category>("MOD_MAGAZINE_TAG", Category.ModMagazine),
            new KeyValuePair<string, Category>("MOD_STOCK_TAG", Category.ModStock),
            new KeyValuePair<string, Category>("MOD_SPECIAL_TAG", Category.ModSpecial),
        };

        /// <summary>下拉選單的順序。</summary>
        internal static readonly Category[] MenuOrder =
        {
            Category.All, Category.Gun, Category.FramePart, Category.ModAll, Category.ModRail, Category.ModUnderRail,
            Category.ModBarrel, Category.ModMagazine, Category.ModStock, Category.ModSpecial, Category.Melee,
            Category.Ammo, Category.Bottle, Category.Other,
        };

        /// <summary>
        /// 產物的分類。chipTags：晶片有的 tag（只看 ChipTagsForCategory 那幾個）；productTags：產物所有開著的 tag
        /// （含遊戲類型）；產物不存在時傳 null。照下面的順序，第一個成立的就是：
        /// 1. 彈藥：彈藥晶片（PRINTER_RELOAD_CHIP_TAG），或產物是復裝零件（RELOAD_COMPONENT_TAG）、彈藥類型（AMMUNITION）。
        /// 2. 槍框與槍零件：槍框晶片、槍零件晶片的 tag，或產物有 GUN_FRAME_TAG、產物 id 是 gun_part。槍框也算槍械，所以排在「槍」前面。
        /// 3. 槍：產物有 ADV_GUN_TAG 或槍械類型（FIREARM）。
        /// 4. 配件：產物有 WEAPON_MOD_TAG 或槍械模組類型（GUN_MOD），再照槽位 tag 細分；認不得槽位的歸 ModAll。
        /// 5. 近戰：近戰晶片（PRINTER_MELEE_CHIP_TAG）或產物是近戰武器類型（MELEE_WEAPON）。
        /// 6. 瓶子：產物是液體容器（LIQUID_CONTAINER_TAG：小塑膠瓶、酒瓶）、酒瓶（WINE_CONTAINER_TAG），或 id 含 bottle
        ///    （空啤酒瓶只是垃圾類型，沒有別的 tag 認得出來）。
        /// 7. 其他。
        /// </summary>
        internal static Category Classify(ICollection<string> chipTags, ICollection<string> productTags, string productId)
        {
            bool Chip(string tag) => chipTags != null && chipTags.Contains(tag);
            bool Product(string tag) => productTags != null && productTags.Contains(tag);

            if (Chip(ReloadChipTag) || Product(ReloadComponentTag) || Product(AmmunitionType)) return Category.Ammo;
            if (Chip(FrameChipTag) || Chip(GunPartChipTag) || Product(GunFrameTag) || productId == GunPartId) return Category.FramePart;
            if (Product(AdvGunTag) || Product(FirearmType)) return Category.Gun;
            if (Product(WeaponModTag) || Product(GunModType))
            {
                foreach (var slot in ModSlots)
                    if (Product(slot.Key)) return slot.Value;
                return Category.ModAll;
            }
            if (Chip(MeleeChipTag) || Product(MeleeType)) return Category.Melee;
            if (Product(LiquidContainerTag) || Product(WineContainerTag)
                || (productId != null && productId.IndexOf("bottle", StringComparison.OrdinalIgnoreCase) >= 0))
                return Category.Bottle;
            return Category.Other;
        }

        /// <summary>產物的分類 item 算不算在篩選的分類 filter 裡：全部都算；配件：全部包含每一種配件；其他要相同。</summary>
        internal static bool IsIn(Category item, Category filter)
        {
            if (filter == Category.All) return true;
            if (filter == Category.ModAll) return IsMod(item);
            return item == filter;
        }

        internal static bool IsMod(Category c) => c >= Category.ModAll && c <= Category.ModSpecial;

        /// <summary>
        /// 下拉選單的項目：照 MenuOrder，只列這張晶片裡有配方的分類，帶數量；「全部」一定有（沒有配方時數量是 0）。
        /// </summary>
        internal static List<KeyValuePair<Category, int>> MenuCategories(IList<RecipeEntry> entries)
        {
            var result = new List<KeyValuePair<Category, int>>();
            foreach (var cat in MenuOrder)
            {
                int n = 0;
                if (entries != null)
                    foreach (var e in entries)
                        if (e != null && IsIn(e.Category, cat)) n++;
                if (cat == Category.All || n > 0) result.Add(new KeyValuePair<Category, int>(cat, n));
            }
            return result;
        }

        // ---- 模組----

        /// <summary>模組下拉的順序（Need 的宣告順序；Unknown 不列）。</summary>
        internal static readonly Need[] NeedOrder = { Need.All, Need.NoModule, Need.Metal, Need.Cnc, Need.Both, Need.OtherModule };

        /// <summary>
        /// 晶片需要的印表機模組歸到哪一種。tags：遊戲 MachineProgressHelper.GetRequiredMachineTags 讀到的機器標記
        /// （PROGRESS_ITEM_REQUIRED_MACHINE_TAG 加上 _TAG_0…，順序、重複都不影響）；metalTag、cncTag：金屬列印與電腦數控的標記
        /// （ProductCache 傳遊戲的 MachinePrinter.PRINTER_METAL_PRINTING_TAG、PRINTER_CNC_TAG，這裡不碰遊戲型別）。
        /// 空字串與 null 跳過（遊戲的 GetString 可能給空的，印表機不會有空名字的標記，不算要求）；比對分大小寫（遊戲的 IsTag 也是）。
        /// 有這兩種以外的標記就是「其他模組」（不管有沒有金屬列印），否則照有沒有這兩種分成四種。tags 是 null 當成沒有要求。
        /// 晶片讀不出來、不存在的列不經過這裡（呼叫的人給 Unknown）。
        /// </summary>
        internal static Need ClassifyNeed(IEnumerable<string> tags, string metalTag, string cncTag)
        {
            bool metal = false, cnc = false;
            if (tags != null)
                foreach (var t in tags)
                {
                    if (string.IsNullOrEmpty(t)) continue;
                    if (string.Equals(t, metalTag, StringComparison.Ordinal)) metal = true;
                    else if (string.Equals(t, cncTag, StringComparison.Ordinal)) cnc = true;
                    else return Need.OtherModule;
                }
            if (metal && cnc) return Need.Both;
            if (metal) return Need.Metal;
            if (cnc) return Need.Cnc;
            return Need.NoModule;
        }

        /// <summary>一列的模組 item 算不算在篩選的 filter 裡：全部都算（含不知道的）；其他要相同（不知道的只在全部）。</summary>
        internal static bool IsIn(Need item, Need filter) => filter == Need.All || item == filter;

        /// <summary>
        /// 模組下拉的項目：照 NeedOrder，只列這片晶片裡有的種類，帶數量；「全部」一定有，數量是整片晶片的（含不知道的列）。
        /// 數量不看分類與搜尋（和分類下拉一樣：分類下拉的數量也不看模組）。
        /// </summary>
        internal static List<KeyValuePair<Need, int>> MenuNeeds(IList<RecipeEntry> entries)
        {
            var result = new List<KeyValuePair<Need, int>>();
            foreach (var need in NeedOrder)
            {
                int n = 0;
                if (entries != null)
                    foreach (var e in entries)
                        if (e != null && IsIn(e.Need, need)) n++;
                if (need == Need.All || n > 0) result.Add(new KeyValuePair<Need, int>(need, n));
            }
            return result;
        }

        /// <summary>記住的模組這片晶片還有就照舊，沒有（不在下拉的項目裡）就回到「全部」（和分類一樣）。</summary>
        internal static Need KeepNeed(Need remembered, IList<KeyValuePair<Need, int>> options)
        {
            if (options != null)
                foreach (var kv in options)
                    if (kv.Key == remembered) return remembered;
            return Need.All;
        }

        /// <summary>
        /// 清單的排序（只改畫面上的順序）：照產物名稱（沒有產物時用配方名稱），再照配方名稱、晶片 id。
        /// 用產物名稱的原因：遊戲的配方名稱是晶片自己的名稱、後面才是數量與產物，照它排會先照數量、而且前綴都一樣，
        /// 照產物名稱排才是玩家要找的東西的字母順序。不分大小寫；同名照 id，順序固定。
        /// </summary>
        internal static void Sort(List<RecipeEntry> entries)
        {
            entries?.Sort(Compare);
        }

        // ---- 排列----

        /// <summary>
        /// 六項槍匠參數的 tag（GunHelper.CreateTooltip、GunModHelper.CreateTooltip 的順序；SortKind.Firepower 起照這個順序，ValueOf 照索引算）：
        /// 槍的基本值 GUN_*_TAG（配件的百分比也是這個 tag）、槍的目前值 GUN_CURRENT_*_TAG（槍的提示框寫的數字）、配件的固定值 MOD_BASE_*_TAG。
        /// </summary>
        internal static readonly string[] StatTags =
            { "GUN_FIREPOWER_TAG", "GUN_STYLE_TAG", "GUN_RELIABILITY_TAG", "GUN_RECOIL_TAG", "GUN_ERGONOMICS_TAG", "GUN_ACCURACY_TAG" };
        internal static readonly string[] StatCurrentTags =
            { "GUN_CURRENT_FIREPOWER_TAG", "GUN_CURRENT_STYLE_TAG", "GUN_CURRENT_RELIABILITY_TAG", "GUN_CURRENT_RECOIL_TAG", "GUN_CURRENT_ERGONOMICS_TAG", "GUN_CURRENT_ACCURACY_TAG" };
        internal static readonly string[] ModBaseTags =
            { "MOD_BASE_FIREPOWER_TAG", "MOD_BASE_STYLE_TAG", "MOD_BASE_RELIABILITY_TAG", "MOD_BASE_RECOIL_TAG", "MOD_BASE_ERGONOMICS_TAG", "MOD_BASE_ACCURACY_TAG" };

        /// <summary>排列下拉選單有幾種（SortKind 的數量）。</summary>
        internal const int SortKindCount = 10;

        /// <summary>
        /// 預設方向：價格與六項槍匠參數高到低，名稱、工作量、已有數量是小的在前
        /// （名稱 A–Z、工作量低到高；已有數量少的在前）。
        /// </summary>
        internal static bool IsDescending(SortKind k) => k != SortKind.Name && k != SortKind.Work && k != SortKind.Stock;

        /// <summary>
        /// 實際的方向：預設方向，按了方向按鈕（reversed）就反過來。名稱以外的排法用它；名稱是 true 時代表 Z–A。
        /// </summary>
        internal static bool IsDescending(SortKind k, bool reversed) => IsDescending(k) != reversed;

        /// <summary>
        /// 方向按鈕上的字（寫目前的方向）的字串 key：名稱寫 A–Z／Z–A（sort_az／sort_za），其他 9 種照實際方向寫
        /// 高到低／低到高（sort_desc／sort_asc；工作量與已有數量的預設是低到高）。按鈕的字與離線測試都用它。
        /// </summary>
        internal static string DirectionKey(SortKind k, bool reversed)
        {
            if (k == SortKind.Name) return reversed ? "sort_za" : "sort_az";
            return IsDescending(k, reversed) ? "sort_desc" : "sort_asc";
        }

        /// <summary>某一列在某種排法下的值；照名稱排時沒有值（不寫數值欄）。</summary>
        internal static RowValue ValueOf(RecipeEntry e, SortKind k)
        {
            if (e == null) return RowValue.None;
            switch (k)
            {
                case SortKind.Price: return e.Price;
                case SortKind.Work: return e.Work;
                case SortKind.Stock: return e.Stock;
                case SortKind.Name: return RowValue.None;
                default:
                    int i = (int)k - (int)SortKind.Firepower;
                    return e.Stats != null && i >= 0 && i < e.Stats.Length ? e.Stats[i] : RowValue.None;
            }
        }

        /// <summary>照某種排法、預設方向排（Sort(entries, kind, false)）。</summary>
        internal static void Sort(List<RecipeEntry> entries, SortKind kind) => Sort(entries, kind, false);

        /// <summary>
        /// 照某種排法排（只改畫面上的順序）。reversed：方向按鈕按了，實際方向是 IsDescending(kind, reversed)。
        /// 名稱：原本的 Compare，反過來時整個倒過來（完全是 A–Z 的倒序）。
        /// 其他：有這一項的在前，照主值（範圍取最小值）、再照次值（配件的百分比），方向照實際方向；
        /// **沒有這一項的（數值欄寫「—」）不管方向都排最後**，彼此照名稱 A–Z；**同分照名稱 A–Z，反過來也不變**
        /// （Compare：產物名稱、配方名稱、晶片 id；主線定的：只有值反過來，玩家找同分的那幾個時照樣是字母順序），順序固定。
        /// </summary>
        internal static void Sort(List<RecipeEntry> entries, SortKind kind, bool reversed)
        {
            if (entries == null) return;
            if (kind == SortKind.Name && !reversed) entries.Sort(Compare);
            else entries.Sort((a, b) => Compare(a, b, kind, reversed));
        }

        internal static int Compare(RecipeEntry a, RecipeEntry b, SortKind kind) => Compare(a, b, kind, false);

        internal static int Compare(RecipeEntry a, RecipeEntry b, SortKind kind, bool reversed)
        {
            if (ReferenceEquals(a, b) || a == null || b == null) return Compare(a, b);
            // 名稱反過來：參數對調，不寫 -Compare(a, b)（string.Compare 回傳的不一定是 ±1，int.MinValue 取負會溢位）
            if (kind == SortKind.Name) return reversed ? Compare(b, a) : Compare(a, b);
            var va = ValueOf(a, kind);
            var vb = ValueOf(b, kind);
            if (va.Has != vb.Has) return va.Has ? -1 : 1;
            if (va.Has)
            {
                bool desc = IsDescending(kind, reversed);
                int c = desc ? vb.Min.CompareTo(va.Min) : va.Min.CompareTo(vb.Min);
                if (c != 0) return c;
                c = desc ? vb.Secondary.CompareTo(va.Secondary) : va.Secondary.CompareTo(vb.Secondary);
                if (c != 0) return c;
            }
            return Compare(a, b);
        }

        // ---- 分類、模組、搜尋那一列的寬度----

        /// <summary>
        /// 分類下拉＋模組下拉＋搜尋框那一列：大約 720 寬（視窗 760 扣掉內距；建視窗時版面還沒排好，量不到實際的寬，所以用常數），
        /// 三個元件之間是 8 的間距（FilterRowGap，ChipMenu 的 BeginRow 用它）。搜尋框至少留 160（它的偏好寬度，剩下的寬度靠 flexible 全部給它）。
        /// 兩個下拉縮到剛好放得下最長的選項，但各有上限，加起來剛好留 160 給搜尋框，任何語言都不會擠掉它：
        /// 分類 290（德、法、西、俄、波、日最長的分類帶兩位數數量都放得下）、模組 254（＝720 − 2×8 − 160 − 290；
        /// 中文最長的「金屬列印＋電腦數控」帶三位數數量約 232、英文約 218，放得下；法文、西文那種長的會被縮）。
        /// 寬度是用字型檔估的（caption 字級 14、內距 36），實機要看除錯 log 的框寬。
        /// </summary>
        internal const float FilterRowWidth = 720f, FilterRowGap = 8f, SearchMinWidth = 160f, CategoryMaxWidth = 290f;
        internal const float NeedMaxWidth = FilterRowWidth - 2 * FilterRowGap - SearchMinWidth - CategoryMaxWidth;

        // ---- 下拉選單展開的清單加寬（第二輪實機測試第 12 步）----

        /// <summary>
        /// 展開的清單裡，項目的字以外左右一共要留多寬：項目字元件到清單外框的留白（itemMargin：沿 Item Label → Item → Content 的
        /// −sizeDelta.x 總和，不含 Viewport）＋Viewport 的那份。
        /// Viewport：ScrollRect 是 AutoHideAndExpandViewport（expandViewport）時，執行時 ScrollRect 自己把 Viewport 的寬改成
        /// 「需要捲動時讓出捲動條（寬＋間距），不用捲動時撐滿」，prefab 上寫的值（viewportAuthored）會被蓋掉，所以只看 scrolls；
        /// 其他模式 prefab 上的值照留，捲動條蓋在清單上面，留白取兩者大的（已經讓出捲動條的位置就不重複加）。
        /// scrollbarReserve＝捲動條寬＋verticalScrollbarSpacing；負的當 0。
        /// </summary>
        internal static float ListMargin(float itemMargin, float viewportAuthored, float scrollbarReserve, bool expandViewport, bool scrolls)
        {
            float reserve = scrolls ? Math.Max(0f, scrollbarReserve) : 0f;
            float viewport = expandViewport ? reserve : Math.Max(Math.Max(0f, viewportAuthored), reserve);
            return Math.Max(0f, itemMargin) + viewport;
        }

        /// <summary>
        /// 一個選項在清單裡實際的字寬。
        /// - itemWidth、itemHeight：清單項目的字元件（Item Label）量的偏好寬、高（同一次 GetPreferredValues）。開了自動縮小時 TMP 照最大字級量，
        ///   最大字級比項目的高放得下的大時（TMP 自動縮小預設上限 72），量到的寬會多好幾倍，所以乘上 heightFactor＝min(1, 可用的高 ÷ 偏好高)：
        ///   TMP 的寬、高都和字級成正比，乘完就是「被項目的高卡住時的字級」的寬。available 或 itemHeight 量不到（≤ 0）就不乘。
        /// - captionWidth：用框的字元件（caption，啟用中、字型已經換成目前語言的）量同一個選項的寬。fontsDiffer（兩個字元件的字型不同）時，
        ///   清單項目可能還是 prefab 的西文字型（停用的 Template 裡沒跑過 TMPLocalizer.OnEnable，中文缺字、寬度被低估），所以另外換算：
        ///   captionWidth ×（itemBase ÷ captionBase）× heightFactor，字級基準＝開了自動縮小時最大字級、沒開時字級（和 GetPreferredValues 用的一樣）。
        ///   兩種量法取大的。字型一樣時只用 itemWidth。
        /// </summary>
        internal static float ItemTextWidth(float itemWidth, float itemHeight, float available,
                                            bool fontsDiffer, float captionWidth, float itemBase, float captionBase)
        {
            float factor = HeightFactor(available, itemHeight);
            float w = Math.Max(0f, itemWidth) * factor;
            if (fontsDiffer && captionWidth > 0f && itemBase > 0f && captionBase > 0f)
                w = Math.Max(w, captionWidth * (itemBase / captionBase) * factor);
            return w;
        }

        /// <summary>被項目的高卡住時字要縮多少：min(1, 可用的高 ÷ 偏好高)；任一個量不到（≤ 0）就是 1（不縮）。</summary>
        internal static float HeightFactor(float available, float preferredHeight)
        {
            if (available <= 0f || preferredHeight <= 0f) return 1f;
            return Math.Min(1f, available / preferredHeight);
        }

        /// <summary>
        /// 清單會不會捲動：TMP_Dropdown.Show 把 Content 的高設成「項目高 × 數量 ＋ (offsetMin.y − offsetMax.y)」，模板裡的 Content 只放一項，
        /// 所以上下的留白＝contentHeight − itemHeight（負的當 0；contentHeight 量不到也當 0）。數量 × 項目高 ＋ 留白 ＞ Viewport 的高就會捲動。
        /// itemHeight 或 viewHeight 量不到（≤ 0）時當成會捲動（寧可多留捲動條的寬）。
        /// </summary>
        internal static bool ListScrolls(int count, float itemHeight, float contentHeight, float viewHeight)
        {
            if (itemHeight <= 0f || viewHeight <= 0f) return true;
            float pad = contentHeight > 0f ? Math.Max(0f, contentHeight - itemHeight) : 0f;
            return count * itemHeight + pad > viewHeight;
        }

        /// <summary>
        /// 清單要加寬多少：需要的寬＝最寬的字＋留白（ListMargin）＋extra（免得剛好被切到），無條件進位；
        /// 現在的清單寬（listWidth，預設和框一樣寬）放得下就是 0。
        /// </summary>
        internal static float ListGrowth(float textWidth, float margin, float extra, float listWidth)
        {
            float need = (float)Math.Ceiling(textWidth + margin + extra);
            return need > listWidth ? need - listWidth : 0f;
        }

        /// <summary>
        /// 同上，加寬後的清單寬不超過 maxWidth（maxWidth ≤ 0 是沒有上限）；壓到上限時 capped＝true。
        /// 原本就比上限寬的清單不縮（回傳 0）。
        /// </summary>
        internal static float ListGrowth(float textWidth, float margin, float extra, float listWidth, float maxWidth, out bool capped)
        {
            float growth = ListGrowth(textWidth, margin, extra, listWidth);
            capped = false;
            if (maxWidth > 0f && growth > 0f && listWidth + growth > maxWidth)
            {
                capped = true;
                growth = Math.Max(0f, maxWidth - listWidth);
            }
            return growth;
        }

        /// <summary>
        /// 加寬要改清單（TMP_Dropdown.template）的哪一邊：往右長是右邊（offsetMax.x）加 growth，往左長是左邊（offsetMin.x）減 growth。
        /// 分類下拉往右長（蓋在搜尋框上面）；排列下拉往左長（它右邊是方向按鈕，再過去是視窗的右邊，往右長會蓋到按鈕、再長就超出視窗）。
        /// </summary>
        internal static void ListOffsets(float growth, bool growLeft, out float minDelta, out float maxDelta)
        {
            growth = Math.Max(0f, growth);
            minDelta = growLeft ? -growth : 0f;
            maxDelta = growLeft ? 0f : growth;
        }

        /// <summary>
        /// 清單每列的名稱：「產物名稱 x數量」，數量 1 不寫，範圍寫範圍（例「x4～14」）。格式和提示框產物行（product_count）的
        /// 「{0} x{1}」一樣，每個語言都是「 x」，所以不另外放翻譯字。沒有產物（名稱是空的）時回傳 null，呼叫的人改寫配方名稱。
        /// count 和提示框的產物行同一套算法（彈藥是零件個數＝用量，不寫盒數）。
        /// </summary>
        internal static string RowName(string productName, IntRange count, string rangeFormat)
        {
            if (string.IsNullOrEmpty(productName)) return null;
            if (count.IsSingle && count.Min == 1) return productName;
            return productName + " x" + FormatRange(count, null, rangeFormat);
        }

        /// <summary>
        /// 排列用的價格：整批的預估價值（印一次的總價），和提示框價格行同一套數字。有整批合計（數量不是 1；彈藥是每一盒實際價錢的
        /// 總和，ChipRules.AmmoTotal）時用合計，否則用那一個的預估價值（只印一盒的彈藥就是那一盒實際的價錢）。沒有價格行時「沒有這一項」。
        /// </summary>
        internal static RowValue PriceValue(bool hasPrice, long estMin, long estMax, bool hasTotal, long totalMin, long totalMax)
        {
            if (!hasPrice) return RowValue.None;
            return hasTotal ? RowValue.Plain(totalMin, totalMax) : RowValue.Plain(estMin, estMax);
        }

        /// <summary>數值欄「沒有這一項」寫的字。</summary>
        internal const string NoValue = "—";

        /// <summary>
        /// 數值欄的字：沒有這一項是「—」；配件寫「+5/+20%」（只有其中一種時只寫那一種，負數照寫「-5」，照遊戲 RNG.FormatIntDisplay、
        /// FormatPercentage 的寫法；分隔號每個語言都用半形「/」：全形「／」不在西文字型裡）；其他寫數字，範圍照 rangeFormat（mod 的 range）。
        /// </summary>
        internal static string FormatValue(RowValue v, string rangeFormat)
        {
            if (!v.Has) return NoValue;
            if (v.IsMod)
            {
                bool hasBase = v.Min != 0, hasPct = v.Secondary != 0;
                if (hasBase && hasPct) return Signed(v.Min) + "/" + Signed(v.Secondary) + "%";
                if (hasPct) return Signed(v.Secondary) + "%";
                return Signed(v.Min);
            }
            return FormatRange(v.Min, v.Max, rangeFormat);
        }

        static string Signed(long v) => v >= 0 ? "+" + v : v.ToString();

        internal static int Compare(RecipeEntry a, RecipeEntry b)
        {
            if (ReferenceEquals(a, b)) return 0;
            if (a == null) return 1;
            if (b == null) return -1;
            int c = string.Compare(SortName(a), SortName(b), StringComparison.InvariantCultureIgnoreCase);
            if (c != 0) return c;
            c = string.Compare(a.RecipeName ?? "", b.RecipeName ?? "", StringComparison.InvariantCultureIgnoreCase);
            if (c != 0) return c;
            return string.CompareOrdinal(a.Id ?? "", b.Id ?? "");
        }

        static string SortName(RecipeEntry e) => string.IsNullOrEmpty(e.ProductName) ? e.RecipeName ?? "" : e.ProductName;

        /// <summary>要不要寫「沒有符合的配方」：晶片裡有配方、但篩完一列都沒有。晶片裡本來就沒有配方時不寫（上面已經寫「已存配方：0」）。</summary>
        internal static bool ShowsNoMatch(int total, int shown) => total > 0 && shown == 0;

        /// <summary>只篩分類與搜尋字（模組是「全部」）。</summary>
        internal static List<RecipeEntry> Filter(IList<RecipeEntry> entries, Category category, string query) =>
            Filter(entries, category, Need.All, query);

        /// <summary>
        /// 清單的列：分類、模組、搜尋字三個條件都符合的。搜尋比對配方名稱與產物名稱，不分大小寫
        /// （OrdinalIgnoreCase：不受電腦的地區設定影響）；原字（遊戲給的）與畫面上顯示的字（RecipeShown、ProductShown，繁中 mod 轉過的）都比，
        /// 哪個符合都算。搜尋字前後的空白不算；空的就是不篩。回傳新的清單，順序照 entries。
        /// </summary>
        internal static List<RecipeEntry> Filter(IList<RecipeEntry> entries, Category category, Need need, string query)
        {
            var result = new List<RecipeEntry>();
            if (entries == null) return result;
            string q = (query ?? "").Trim();
            foreach (var e in entries)
            {
                if (e == null || !IsIn(e.Category, category) || !IsIn(e.Need, need)) continue;
                if (q.Length > 0 && !Matches(e, q)) continue;
                result.Add(e);
            }
            return result;
        }

        static bool Matches(RecipeEntry e, string q) =>
            Contains(e.RecipeName, q) || Contains(e.ProductName, q) || Contains(e.RecipeShown, q) || Contains(e.ProductShown, q);

        static bool Contains(string text, string q) => text != null && text.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;

        // ---- 隨印表機變的數值----

        /// <summary>
        /// 金屬錠純度的品質加成範圍（MachinePrinter 私有的 INGOT_QUALITY_BONUS：極低 −30～完美 +100，取用掉的錠的平均）。
        /// 晶片不用金屬錠時遊戲的加成是 0。遊戲更新改了這張表要跟著改（私有的，讀不到）。
        /// </summary>
        internal const int IngotBonusMin = -30, IngotBonusMax = 100;

        /// <summary>槍零件晶片一次印幾個的範圍（MachinePrinter 私有的 GUN_PART_COUNT_BY_PURITY：極低 2～完美 5）。</summary>
        internal const int GunPartCountMin = 2, GunPartCountMax = 5;

        /// <summary>
        /// 這張晶片是不是正在印的那張：印表機在工作（MACHINE_STATE_TAG 是 STATE_WORKING），而且晶片被鎖住（遊戲開印時 GeneralHelper.LockItem
        /// 晶片格裡的那張、印完或取消時解鎖）。只看印表機的話，別的 mod 給印表機多加晶片格時，沒在印的晶片也會套到開印時記下的值。
        /// </summary>
        internal static bool IsPrinting(bool printerWorking, bool chipLocked) => printerWorking && chipLocked;

        internal static IntRange IngotBonusRange(bool usesIngot) => usesIngot ? new IntRange(IngotBonusMin, IngotBonusMax) : IntRange.Single(0);

        /// <summary>
        /// 印表機的品質：遊戲 ModuleHelper.GetAjustedQuality 的算法（TOTAL_PERCENTAGE_QUALITY_BONUS_INT / MACHINE_QUALITY_RATIO_INT，比例 ≤ 0 時 0）。
        /// 自己照抄、用 ReadTagInt 讀兩個 tag：遊戲的方法用 GetTagReadonly，每次都複製一份 tag，提示框每幀叫。
        /// </summary>
        internal static int AdjustedQuality(int ratio, int bonus) => ratio <= 0 ? 0 : bonus / ratio;

        /// <summary>完整的槍印出來的基本數值：遊戲 GunHelper.MultiplyBaseStat 的整數運算，值 ×（100＋品質）/ 100。</summary>
        internal static int ScaleGunStat(int baseValue, int quality) => baseValue * (quality + 100) / 100;

        /// <summary>
        /// 近戰武器的狀態（MachinePrinter.ApplyPrintedMeleeCondition）：分數 &lt; fair 差、&lt; good 普通、&lt; excellent 良好、其他極佳。
        /// 回傳 0＝差、1＝普通、2＝良好、3＝極佳。
        /// </summary>
        internal static int MeleeCondition(int score, int fair, int good, int excellent)
        {
            if (score < fair) return 0;
            if (score < good) return 1;
            if (score < excellent) return 2;
            return 3;
        }

        /// <summary>
        /// 近戰武器可能的狀態範圍：分數＝亂數 rollMin～rollMax（含兩端，遊戲的 RNG.GetRandomInt）＋印表機品質＋錠的加成（範圍）。
        /// 狀態跟分數單調，所以只要算最低分與最高分。
        /// </summary>
        internal static IntRange MeleeConditionRange(int rollMin, int rollMax, int quality, IntRange ingotBonus, int fair, int good, int excellent) =>
            new IntRange(MeleeCondition(rollMin + quality + ingotBonus.Min, fair, good, excellent),
                         MeleeCondition(rollMax + quality + ingotBonus.Max, fair, good, excellent));

        /// <summary>
        /// 彈藥晶片照金屬錠純度的用量：遊戲 AmmoPressHelper.GetChipUnitsForPurity 的算法（Mathf.RoundToInt 是銀行家捨入，最少 1）。
        /// 自己照抄、晶片的用量用 ReadTagInt 讀：遊戲的方法裡 GetChipUnits 用 GetTagReadonly，每次都複製一份 tag，提示框每幀叫。
        /// </summary>
        internal static int ChipUnitsForPercent(int units, int percent) =>
            Math.Max(1, (int)Math.Round((float)(units * percent) / 100f));

        /// <summary>彈藥一次印幾盒：遊戲 AmmoPressHelper.CreatePrintedComponents 把用量 units 拆成每盒最多 cap 個。</summary>
        internal static int Boxes(int units, int cap)
        {
            if (units <= 0) return 0;
            cap = Math.Max(1, cap);
            return (units + cap - 1) / cap;
        }

        /// <summary>
        /// 最後一盒裝幾個（1～cap）：遊戲把用量照順序裝滿每一盒，最後一盒裝剩下的（剛好整除時是滿盒）。沒有用量時 0。
        /// </summary>
        internal static int LastBoxUses(int units, int cap)
        {
            if (units <= 0) return 0;
            cap = Math.Max(1, cap);
            return units - cap * (Boxes(units, cap) - 1);
        }

        /// <summary>
        /// 彈藥整批的預估價值：滿盒的價格 × 滿盒數＋最後一盒的價格（遊戲印出來的每一盒各自照用量 RefreshComponentValue 算單價）。
        /// lastBox 是裝 LastBoxUses(units, cap) 個的那一盒的價格（剛好整除時就是滿盒的價格）。
        /// </summary>
        internal static long AmmoTotal(long fullBoxValue, long lastBoxValue, int units, int cap)
        {
            int boxes = Boxes(units, cap);
            if (boxes <= 0) return 0;
            return fullBoxValue * (boxes - 1) + lastBoxValue;
        }

        /// <summary>
        /// 彈藥晶片的數量與價格。用量 unitsMin～unitsMax（不隨純度變或正在印時兩個一樣）。
        /// - 數量寫個數（用量），盒數另外寫在括號裡；一個一件的零件（single，或一盒只裝 1 個）個數就是物品數，不寫盒數。
        /// - 最多只會印出一盒時：價格行寫那一盒實際的價錢（不滿一盒照比例），不寫整批。
        /// - 可能印出好幾盒時：價格行寫一滿盒，整批合計是每一盒實際價錢的總和（滿盒 × 滿盒數＋最後一盒）。
        /// full：一滿盒的價格；atMin、atMax：用量是 unitsMin、unitsMax 時最後一盒（裝 LastBoxUses 個）的價格。
        /// 每盒的價格與合計都隨用量單調不減（遊戲照比例四捨五入、最少 1），所以範圍只要算兩端。
        /// </summary>
        internal static AmmoPriceResult AmmoPrice(int unitsMin, int unitsMax, int cap, bool single, BoxPrice full, BoxPrice atMin, BoxPrice atMax)
        {
            cap = Math.Max(1, cap);
            var r = new AmmoPriceResult
            {
                Count = new IntRange(unitsMin, unitsMax),
                Boxes = new IntRange(Boxes(unitsMin, cap), Boxes(unitsMax, cap)),
                ShowBoxes = !single && cap > 1,
            };
            if (r.Boxes.Max <= 1)
            {
                r.EstMin = Math.Min(atMin.Est, atMax.Est);
                r.EstMax = Math.Max(atMin.Est, atMax.Est);
                r.BaseMin = Math.Min(atMin.Base, atMax.Base);
                r.BaseMax = Math.Max(atMin.Base, atMax.Base);
                return r;
            }
            r.EstMin = r.EstMax = full.Est;
            r.BaseMin = r.BaseMax = full.Base;
            r.HasTotal = true;
            long a = AmmoTotal(full.Est, atMin.Est, r.Count.Min, cap), b = AmmoTotal(full.Est, atMax.Est, r.Count.Max, cap);
            r.TotalMin = Math.Min(a, b);
            r.TotalMax = Math.Max(a, b);
            return r;
        }

        /// <summary>
        /// 範圍寫成字：一個值時只寫那個值，不同時用 rangeFormat（mod 的字串 range，例「{0}–{1}」）。format 把整數轉成字（例如加正負號）。
        /// </summary>
        internal static string FormatRange(IntRange r, Func<int, string> format, string rangeFormat)
        {
            format = format ?? (v => v.ToString());
            if (r.IsSingle) return format(r.Min);
            return LocPick.Format(rangeFormat ?? "{0}-{1}", new object[] { format(r.Min), format(r.Max) });
        }

        /// <summary>同上，long 的版本（價格）。</summary>
        internal static string FormatRange(long min, long max, string rangeFormat)
        {
            if (min == max) return min.ToString();
            if (min > max) { long t = min; min = max; max = t; }
            return LocPick.Format(rangeFormat ?? "{0}-{1}", new object[] { min.ToString(), max.ToString() });
        }

        /// <summary>
        /// 玩家的許可證（遊戲 PlayerStore.ActivePermits：（物品類型, 違禁品等級））和上次建產物快取時記下的一不一樣（ProductCache.CheckPermits）。
        /// 印出來的物品會套許可證（DirectoryMaster.Item → PermitHelper.OnNewItemCreated），許可證變了，產物的類型、違禁品那行、價格都可能變。
        /// 照順序逐筆比（遊戲只會 Add、RemoveAll，順序不同時當成變了，最多多重建一次）；null 當成空的。
        /// 提示框每幀叫：照索引讀、不配置（List 的 foreach 也不配置，這裡用索引更直接）。
        /// </summary>
        internal static bool SamePermits(List<(string, int)> seen, List<(string, int)> now)
        {
            int a = seen == null ? 0 : seen.Count, b = now == null ? 0 : now.Count;
            if (a != b) return false;
            for (int i = 0; i < a; i++)
            {
                var x = seen[i];
                var y = now[i];
                if (x.Item2 != y.Item2 || !string.Equals(x.Item1, y.Item1, StringComparison.Ordinal)) return false;
            }
            return true;
        }

        /// <summary>記下這一刻的許可證（SamePermits 的 seen）：只在變了的時候叫，複製進同一個清單（不留遊戲清單的參照：遊戲會原地改它）。</summary>
        internal static void CopyPermits(List<(string, int)> now, List<(string, int)> into)
        {
            into.Clear();
            if (now != null) into.AddRange(now);
        }

        // ── 已有這個配方（1.1.0）──

        /// <summary>設定「晶片提示框顯示是否已有配方」的 ModConfig key（存進設定檔，不要改）。</summary>
        internal const string RecipeCheckEntryName = "RecipeCheck";

        // 三選一的選項。遊戲的設定視窗照字面顯示下拉選項、選到的字原樣存進設定檔，所以只能是固定的英文，
        // 各語言的意思寫在說明欄（cfg_have_tip）。這三個字存進設定檔，不要改
        internal const string RecipeCheckOff = "Off";
        internal const string RecipeCheckChipsOnly = "Chips only";
        internal const string RecipeCheckWithProgrammable = "+ Programmable";
        /// <summary>下拉選單的選項（設定視窗照這個順序列）。</summary>
        internal static readonly string[] RecipeCheckChoices = { RecipeCheckOff, RecipeCheckChipsOnly, RecipeCheckWithProgrammable };
        /// <summary>預設「含可編程」（和物品速覽一樣）。</summary>
        internal const string RecipeCheckDefault = RecipeCheckWithProgrammable;

        /// <summary>
        /// 設定的字 → 三選一。比對分大小寫（遊戲存的就是選項的原字）；不認得的值（手改設定檔、空字串、null）當成預設的含可編程
        /// （遊戲讀設定檔時本來就會換回預設，這裡再保險一次）。
        /// </summary>
        internal static RecipeMode ParseRecipeMode(string value)
        {
            if (value == RecipeCheckOff) return RecipeMode.Off;
            if (value == RecipeCheckChipsOnly) return RecipeMode.ChipsOnly;
            return RecipeMode.WithProgrammable;
        }

        /// <summary>
        /// 要不要在這片晶片的提示框寫「已有／還沒有這個配方」：只問不是自己的晶片（客人擺在桌上賣的、訂單的獎勵），自己的一律不寫；
        /// 可編程晶片本身被賣時不寫（它本來就預期要好幾片，照物品速覽）；三選一是 Off 時不寫、也不收集店裡的晶片。
        /// </summary>
        internal static bool AsksRecipe(bool owned, bool programmable, RecipeMode mode) => !owned && !programmable && mode != RecipeMode.Off;

        /// <summary>
        /// 可編程晶片的記憶（遊戲 PROGRAMMABLE_CHIP_MEMORY_STRING：晶片的 identifier 用分號隔開）拆成一個一個；空的段跳過（遊戲也是只留長度大於 0 的）。
        /// null、空字串回空的。一秒最多收集一次（RecipeCheck），配置不要緊。
        /// </summary>
        internal static List<string> ParseMemory(string memory)
        {
            var ids = new List<string>();
            if (string.IsNullOrEmpty(memory)) return ids;
            foreach (var id in memory.Split(';'))
                if (id.Length > 0) ids.Add(id);
            return ids;
        }

        /// <summary>
        /// 垃圾桶裡今晚會被清掉、算「店裡有」時不算的物品（照物品速覽）：遊戲每晚的 PlayerStore.ClearTrash 把垃圾桶（EmporiumEntry.trashcan）底下
        /// 全部的物品銷毀，只留夾層（smuggler_bay_mod，IsKeptInTrash）本身與它底下的東西（危險廢棄物也留，但它不是晶片，這裡不用跟）。
        /// 不扣的話，自己唯一的那片丟進垃圾桶、當天客人賣同一種時寫「已有」，玩家沒買，晚上垃圾桶清掉就沒有了。
        /// underTrash＝垃圾桶底下全部的物品（遊戲 ClearTrash 用的同一個 GraphUtils.FindAllChildrenType）、isKept＝是不是夾層、childrenOf＝夾層底下全部的物品。
        /// 沒有要清掉的回 null。T 是遊戲的物品，這裡不碰（離線測試給假的）。
        /// </summary>
        internal static HashSet<T> Trashed<T>(List<T> underTrash, Func<T, bool> isKept, Func<T, List<T>> childrenOf) where T : class
        {
            if (underTrash == null || underTrash.Count == 0) return null;
            var trashed = new HashSet<T>();
            foreach (var x in underTrash)
                if (x != null) trashed.Add(x);
            foreach (var x in underTrash)
            {
                if (x == null || !isKept(x)) continue;
                trashed.Remove(x);
                var kept = childrenOf(x);
                if (kept != null)
                    foreach (var k in kept) if (k != null) trashed.Remove(k);
            }
            return trashed.Count == 0 ? null : trashed;
        }

        // ── 店裡已有幾個產物（1.2.0）──

        /// <summary>
        /// 這個物品算不算進「店裡已有」（瓶子只算空的）：液體容器（LIQUID_CONTAINER_TAG，小塑膠瓶、酒瓶）要是空的（遊戲 WaterHelper.IsEmpty）；
        /// 酒瓶（WINE_CONTAINER_TAG）另外要是空酒瓶（遊戲 RecyclerHelper.IsEmptyWineBottle：還沒釀、裡面沒有原料；它只認 wine_bottle）。
        /// 印出來的是空瓶，裝了水、釀著或釀好的酒不算。其他物品一律算。
        /// liquidEmpty、wineEmpty 只在有那個 tag 時才有意義（ProductStock 沒那個 tag 時不叫遊戲的方法、傳 false）。
        /// </summary>
        internal static bool CountsAsStock(bool liquid, bool liquidEmpty, bool wine, bool wineEmpty) =>
            (!liquid || liquidEmpty) && (!wine || wineEmpty);

        /// <summary>
        /// 算在「裝在槍上」：配件（WEAPON_MOD_TAG）而且直接的外層物品是完整的槍（ADV_GUN_TAG；配件在槍的 contentWindow 的格子裡，
        /// 評估報告「店裡有幾個產物」）。裝在別的東西裡（箱子、背包）的配件照樣算沒裝的。
        /// </summary>
        internal static bool IsOnGun(bool weaponMod, bool parentIsGun) => weaponMod && parentIsGun;

        /// <summary>
        /// 一個物品算幾個（彈藥零件算個數、不算盒數，和「產物：… x80」一致）：彈藥零件（RELOAD_COMPONENT_TAG）是剩幾個
        /// （遊戲 AmmoPressHelper.GetUsesLeft：一個一件的回 1，其他回 CURRENT_USE_COUNT_INT；負的當 0）；
        /// 其他是疊了幾個（unitCount；遊戲建物品時設成 1，防呆最少算 1）。
        /// </summary>
        internal static int StockUnits(bool reloadComponent, int usesLeft, int unitCount) =>
            reloadComponent ? Math.Max(0, usesLeft) : Math.Max(1, unitCount);

        /// <summary>
        /// 走一遍店裡的物品數一種產物。先比 identifier，相符了才問其他的：owned（外面每一層也是自己的）會配置記憶體，
        /// 不能對全店每個物品問。owned 不成立（客人的槍上的配件）、counts 不成立（裝了東西的瓶子）的不算；onGun 的算進 onGuns，其他算進 loose。
        /// T 是遊戲的物品，這裡不碰（ProductStock 給遊戲的判斷，離線測試給假的）。
        /// </summary>
        internal static void CountStock<T>(List<T> items, string id, Func<T, string> idOf, Func<T, bool> owned, Func<T, bool> counts,
            Func<T, bool> onGun, Func<T, int> units, out int loose, out int onGuns) where T : class
        {
            loose = onGuns = 0;
            foreach (var x in items)
            {
                if (x == null || idOf(x) != id || !owned(x) || !counts(x)) continue;
                if (onGun(x)) onGuns += units(x);
                else loose += units(x);
            }
        }

        /// <summary>
        /// 寫哪一句：有裝在槍上的時寫「店裡已有：{0}（另有 {1} 個裝在槍上）」（stock_guns），沒有就只寫「店裡已有：{0}」（stock；0 也寫）。
        /// </summary>
        internal static bool StockShowsGuns(int onGuns) => onGuns > 0;

        /// <summary>排列用的已有數量：數得出來時是沒裝在槍上的那個數；沒有產物、數不出來時「沒有這一項」（寫「—」、排最後）。</summary>
        internal static RowValue StockValue(bool counted, int loose) => counted ? RowValue.Plain(loose) : RowValue.None;
    }
}
