using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ProbablyStolenPrinterChipHelper.Verify
{
    /// <summary>
    /// 離線測試（不用開遊戲）：產物分類（原版每一種產物至少一個例子，加上 mod 晶片的退路）、下拉選單只列有的分類＋數量、
    /// 清單排序與搜尋（原字與畫面上顯示的字都比）、每列的名稱「產物名稱 x數量」、排列（名稱、價格、工作量、六項槍匠參數，正反兩個方向）、
    /// 方向按鈕的字、數值欄的字、下拉展開的清單要加寬多少、
    /// 隨印表機變的數值的換算、彈藥的個數／盒數與價格、許可證變了沒、「已有這個配方」的設定、要不要問、記憶與垃圾桶（ChipRules、RecipeSet）、
    /// 設定的順序（讀 Settings.cs 的原始碼）、已有這個配方的防呆（讀 RecipeCheck.cs、PrinterChipHelperMod.cs 的原始碼）、
    /// 介面字串挑語言（LocPick）、9 個語系檔的 key 與佔位符一致（tools/locale_check.py 在根目錄的 check 也會查，這裡先擋）。
    /// 測試資料的名稱都是虛構的（Widget、Gadget…），這個資料夾會同步到公開 repo，不放遊戲的原文。
    /// 任何一項失敗就回傳非 0。執行：dotnet run --project mod\verify -c Release
    /// </summary>
    static class Program
    {
        static int _fail, _pass;

        static void Check(bool ok, string what)
        {
            if (ok) _pass++;
            else { _fail++; Console.WriteLine("失敗：" + what); }
        }

        static void Eq<T>(T actual, T expected, string what) =>
            Check(EqualityComparer<T>.Default.Equals(actual, expected), $"{what}：預期「{expected}」，實際「{actual}」");

        static int Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            ClassifyTest();
            MenuCategoriesTest();
            SortTest();
            FilterTest();
            RowNameTest();
            SortKindTest();
            DirectionTest();
            ListWidthTest();
            FormatValueTest();
            PrinterMathTest();
            AmmoTest();
            PermitsTest();
            RecipeTest();
            SettingsOrderTest();
            RecipeSourceTest();
            LocPickTest();
            CsvTest();
            Console.WriteLine($"離線測試：{_pass} 項通過、{_fail} 項失敗");
            return _fail == 0 ? 0 : 1;
        }

        static HashSet<string> Tags(params string[] tags) => new HashSet<string>(tags);

        /// <summary>
        /// 分類規則：照原版產物在遊戲裡定義的 tag 與類型（ModuleDirectory、ReloadDirectory 的晶片，
        /// GunsItemDirectory、GunModHelper、MeleeWeaponItemDirectory、FoodItemDirectory、WineDirectory 的產物）。
        /// </summary>
        static void ClassifyTest()
        {
            var none = Tags();
            // 完整的槍：printed_gun、double_barrel_shotgun（ADV_GUN_TAG＋武器、槍械類型）
            Eq(ChipRules.Classify(none, Tags("ADV_GUN_TAG", "WEAPON", "FIREARM", "MAKESHIFT", "CONTRABAND"), "printed_gun"), Category.Gun, "printed_gun 是槍");
            Eq(ChipRules.Classify(none, Tags("ADV_GUN_TAG", "WEAPON", "FIREARM"), "double_barrel_shotgun"), Category.Gun, "double_barrel_shotgun 是槍");
            Eq(ChipRules.Classify(none, Tags("FIREARM"), "mod_gun"), Category.Gun, "只有槍械類型（mod 的槍）也是槍");
            // 槍框（槍框晶片＋GUN_FRAME_TAG）、槍零件（槍零件晶片＋id gun_part，類型只是材料）
            Eq(ChipRules.Classify(Tags(ChipRules.FrameChipTag), Tags("GUN_FRAME_TAG", "CONTRABAND"), "handmade_pistol_frame"), Category.FramePart, "槍框");
            Eq(ChipRules.Classify(none, Tags("GUN_FRAME_TAG", "FIREARM"), "mod_frame"), Category.FramePart, "槍框有槍械類型時還是槍框（排在槍前面）");
            Eq(ChipRules.Classify(Tags(ChipRules.GunPartChipTag), Tags("MATERIAL"), "gun_part"), Category.FramePart, "槍零件晶片");
            Eq(ChipRules.Classify(none, Tags("MATERIAL"), "gun_part"), Category.FramePart, "沒有槍零件晶片 tag、產物是 gun_part（mod 的晶片）");
            // 配件：照槽位細分
            Eq(ChipRules.Classify(none, Tags("WEAPON_MOD_TAG", "GUN_MOD", "MOD_RAIL_TAG"), "rds"), Category.ModRail, "rds 在導軌");
            Eq(ChipRules.Classify(none, Tags("WEAPON_MOD_TAG", "GUN_MOD", "MOD_UNDER_RAIL_TAG"), "laser"), Category.ModUnderRail, "laser 在下掛");
            Eq(ChipRules.Classify(none, Tags("WEAPON_MOD_TAG", "GUN_MOD", "MOD_BARREL_TAG", "MOD_SUPPRESSOR_TAG"), "silencer"), Category.ModBarrel, "有消音器 tag 的也在槍管");
            Eq(ChipRules.Classify(none, Tags("WEAPON_MOD_TAG", "GUN_MOD", "MOD_BARREL_TAG"), "barrel"), Category.ModBarrel, "barrel 在槍管");
            Eq(ChipRules.Classify(none, Tags("WEAPON_MOD_TAG", "GUN_MOD", "MOD_MAGAZINE_TAG"), "mag_22"), Category.ModMagazine, "mag_22 在彈匣");
            Eq(ChipRules.Classify(none, Tags("WEAPON_MOD_TAG", "GUN_MOD", "MOD_STOCK_TAG"), "double_barrel_stock"), Category.ModStock, "double_barrel_stock 在槍托");
            Eq(ChipRules.Classify(none, Tags("WEAPON_MOD_TAG", "GUN_MOD", "MOD_SPECIAL_TAG"), "internal_springs_improved"), Category.ModSpecial, "internal_springs_improved 在特殊插槽");
            Eq(ChipRules.Classify(none, Tags("WEAPON_MOD_TAG", "GUN_MOD"), "mod_new_slot"), Category.ModAll, "認不得槽位的配件只在配件：全部");
            Eq(ChipRules.Classify(none, Tags("GUN_MOD", "MOD_RAIL_TAG"), "mod_rail"), Category.ModRail, "只有槍械模組類型也算配件");
            Eq(ChipRules.Classify(none, Tags("WEAPON_MOD_TAG", "MOD_RAIL_TAG", "MOD_SPECIAL_TAG"), "multi"), Category.ModRail, "好幾個槽位 tag 取前面的");
            // 近戰（近戰晶片＋近戰武器類型）
            Eq(ChipRules.Classify(Tags(ChipRules.MeleeChipTag), Tags("WEAPON", "MELEE_WEAPON", "TOOL", "HOUSEHOLD_GOOD"), "box_cutter"), Category.Melee, "box_cutter 是近戰");
            Eq(ChipRules.Classify(none, Tags("WEAPON", "MELEE_WEAPON"), "mod_knife"), Category.Melee, "沒有近戰晶片 tag、產物是近戰武器");
            Eq(ChipRules.Classify(Tags(ChipRules.MeleeChipTag), Tags("TOOL"), "mod_tool"), Category.Melee, "近戰晶片印別的東西也算近戰");
            // 彈藥（復裝晶片＋復裝零件）
            Eq(ChipRules.Classify(Tags(ChipRules.ReloadChipTag), Tags("RELOAD_COMPONENT_TAG", "SECURITY_SUPPLY"), "projectile_22"), Category.Ammo, "projectile_22 是彈藥");
            Eq(ChipRules.Classify(Tags(ChipRules.ReloadChipTag), Tags("RELOAD_COMPONENT_TAG", "JUNK"), "casing_box_22"), Category.Ammo, "casing_box_22 是彈藥");
            Eq(ChipRules.Classify(none, Tags("AMMUNITION"), "mod_ammo"), Category.Ammo, "產物是彈藥類型（mod 的晶片）");
            Eq(ChipRules.Classify(Tags(ChipRules.ReloadChipTag), null, "missing"), Category.Ammo, "彈藥晶片、產物不存在還是彈藥");
            // 瓶子：液體容器、酒的容器、只有垃圾類型的（靠 id）
            Eq(ChipRules.Classify(none, Tags("LIQUID_CONTAINER_TAG"), "small_bottled_water"), Category.Bottle, "液體容器");
            Eq(ChipRules.Classify(none, Tags("WINE_CONTAINER_TAG", "LIQUID_CONTAINER_TAG", "HOUSEHOLD_GOOD"), "wine_bottle"), Category.Bottle, "酒的容器");
            Eq(ChipRules.Classify(none, Tags("JUNK"), "empty_beer_bottle"), Category.Bottle, "只有垃圾類型、id 含 bottle");
            Eq(ChipRules.Classify(none, Tags("JUNK"), "Empty_Beer_BOTTLE"), Category.Bottle, "id 比對不分大小寫");
            // 其他：分不出來的（mod 加的晶片的退路）、產物不存在
            Eq(ChipRules.Classify(none, Tags("FOOD"), "mod_sandwich"), Category.Other, "食物是其他");
            Eq(ChipRules.Classify(none, null, null), Category.Other, "沒有產物是其他");
            Eq(ChipRules.Classify(null, null, "x"), Category.Other, "晶片 tag 是 null 也不出錯");

            // IsIn：全部、配件：全部
            Check(ChipRules.IsIn(Category.Gun, Category.All), "全部包含槍");
            Check(ChipRules.IsIn(Category.ModRail, Category.ModAll), "配件：全部包含導軌");
            Check(ChipRules.IsIn(Category.ModSpecial, Category.ModAll), "配件：全部包含特殊插槽");
            Check(ChipRules.IsIn(Category.ModAll, Category.ModAll), "配件：全部包含認不得槽位的配件");
            Check(!ChipRules.IsIn(Category.Gun, Category.ModAll), "配件：全部不包含槍");
            Check(!ChipRules.IsIn(Category.ModAll, Category.ModRail), "導軌不包含認不得槽位的配件");
            Check(!ChipRules.IsIn(Category.Melee, Category.Ammo), "彈藥不包含近戰");
        }

        static RecipeEntry E(string id, string recipe, string product, Category c) =>
            new RecipeEntry { Id = id, RecipeName = recipe, ProductName = product, Category = c };

        /// <summary>下拉選單：只列有配方的分類、照固定順序、帶數量；「全部」一定有；配件：全部是各槽位的合計。</summary>
        static void MenuCategoriesTest()
        {
            var entries = new List<RecipeEntry>
            {
                E("a", "A", "Widget", Category.ModRail),
                E("b", "B", "Gadget", Category.ModMagazine),
                E("c", "C", "Gadget 2", Category.ModMagazine),
                E("d", "D", "Sprocket", Category.Melee),
                E("e", "E", "Doohickey", Category.Gun),
            };
            var cats = ChipRules.MenuCategories(entries);
            Eq(string.Join(",", cats.Select(kv => kv.Key + "=" + kv.Value)),
               "All=5,Gun=1,ModAll=3,ModRail=1,ModMagazine=2,Melee=1", "只列有的分類、順序與數量");
            var empty = ChipRules.MenuCategories(new List<RecipeEntry>());
            Eq(string.Join(",", empty.Select(kv => kv.Key + "=" + kv.Value)), "All=0", "沒有配方時只有全部（0）");
            Eq(ChipRules.MenuCategories(null).Count, 1, "null 也只有全部");
            Eq(ChipRules.MenuOrder.Length, 14, "下拉選單一共 14 種分類");
            Eq(ChipRules.MenuOrder[0], Category.All, "第一個是全部");
            Eq(ChipRules.MenuOrder[3], Category.ModAll, "配件：全部排在槍框與槍零件後面");
            Eq(ChipRules.MenuOrder[13], Category.Other, "最後是其他");
        }

        /// <summary>排序：照產物名稱、不分大小寫；沒有產物時用配方名稱；同名照配方名稱、再照 id。</summary>
        static void SortTest()
        {
            var entries = new List<RecipeEntry>
            {
                E("z", "Chip (x2 zeta)", "zeta", Category.Other),
                E("b", "Chip (x3 Beta)", "Beta", Category.Other),
                E("a2", "Chip (x2 alpha)", "alpha", Category.Other),
                E("a1", "Chip (x2 alpha)", "alpha", Category.Other),
                E("u", "Unknown recipe (u)", null, Category.Other),
                E("c", "Chip (x9 Charlie)", "Charlie", Category.Other),
            };
            ChipRules.Sort(entries);
            Eq(string.Join(",", entries.Select(e => e.Id)), "a1,a2,b,c,u,z", "照產物名稱排（不是配方名稱的數量）、不分大小寫、同名照 id、沒有產物用配方名稱");
            // 配方名稱開頭都一樣、數量不同時，照產物名稱排；沒有產物的（產物名稱 null 或空的）照配方名稱插在中間
            var mixed = new List<RecipeEntry>
            {
                E("w", "Chip (x1 Widget)", "Widget", Category.Other),
                E("g", "Chip (x9 Gadget)", "Gadget", Category.Other),
                E("none1", "Chip (x5 Lost)", null, Category.Other),
                E("none2", "Hand-made recipe", "", Category.Other),
                E("s", "Chip (x2 Sprocket)", "Sprocket", Category.Other),
            };
            ChipRules.Sort(mixed);
            Eq(string.Join(",", mixed.Select(e => e.Id)), "none1,g,none2,s,w",
               "有產物照產物名稱（Gadget、Sprocket、Widget），沒有產物照配方名稱（Chip (x5 Lost)、Hand-made recipe）");
            ChipRules.Sort(null);
            Check(true, "排 null 不出錯");
        }

        /// <summary>
        /// 搜尋：只在目前分類裡找，比對配方名稱與產物名稱，不分大小寫，前後空白不算。
        /// 原字與畫面上顯示的字（RecipeShown、ProductShown：另一個 mod 在顯示時把字換掉的結果）都比，哪個符合都算。
        /// 名稱是虛構的；「顯示的字」用全形字母模擬另一種寫法（實際是繁中 mod 把簡體換成繁體）。
        /// </summary>
        static void FilterTest()
        {
            var entries = new List<RecipeEntry>
            {
                E("wid", "Chip (x2 Widget)", "Widget", Category.ModRail),
                E("gad", "Chip (x2 Gadget)", "Gadget", Category.ModMagazine),
                E("spr", "Chip (x4 Sprocket)", "Sprocket", Category.Melee),
                new RecipeEntry { Id = "alt", RecipeName = "晶片甲（x2 零件乙）", ProductName = "零件乙",
                                  RecipeShown = "晶片丙（x2 零件丁）", ProductShown = "零件丁", Category = Category.ModRail },
                new RecipeEntry { Id = "half", RecipeName = "Chip (x3 Gizmo)", ProductName = "Gizmo", ProductShown = "Ｇｉｚｍｏ", Category = Category.Other },
                E("gone", "Unknown recipe (gone)", null, Category.Other),
            };
            string Ids(Category c, string q) => string.Join(",", ChipRules.Filter(entries, c, q).Select(e => e.Id));
            Eq(Ids(Category.All, ""), "wid,gad,spr,alt,half,gone", "沒有搜尋字：全部、照原來的順序");
            Eq(Ids(Category.All, null), "wid,gad,spr,alt,half,gone", "搜尋字 null 當成空的");
            Eq(Ids(Category.All, "   "), "wid,gad,spr,alt,half,gone", "只有空白當成空的");
            Eq(Ids(Category.All, "wid"), "wid", "不分大小寫比對產物名稱");
            Eq(Ids(Category.All, "  SPROCKET "), "spr", "前後空白不算");
            Eq(Ids(Category.All, "chip ("), "wid,gad,spr,half", "比對配方名稱");
            Eq(Ids(Category.All, "x2"), "wid,gad,alt", "配方名稱裡的數量也比得到");
            Eq(Ids(Category.All, "零件乙"), "alt", "比對原字（遊戲給的名稱）");
            Eq(Ids(Category.All, "零件丁"), "alt", "比對畫面上顯示的產物名稱");
            Eq(Ids(Category.All, "晶片丙"), "alt", "比對畫面上顯示的配方名稱");
            Eq(Ids(Category.All, "ｇｉｚ"), "half", "只有產物名稱有顯示的字：顯示的字比得到（不分大小寫）");
            Eq(Ids(Category.All, "gizmo"), "half", "只有產物名稱有顯示的字：原字照樣比得到");
            Eq(Ids(Category.All, "gone"), "gone", "沒有產物時比配方名稱");
            Eq(Ids(Category.ModAll, ""), "wid,gad,alt", "配件：全部");
            Eq(Ids(Category.ModRail, "零件丁"), "alt", "顯示的字也只在目前分類裡找");
            Eq(Ids(Category.Melee, "零件丁"), "", "目前分類沒有符合的就是空的");
            Eq(ChipRules.Filter(null, Category.All, "x").Count, 0, "清單是 null 時回傳空的");
        }

        /// <summary>
        /// 清單每列的名稱：「產物名稱 x數量」，數量 1 不寫、範圍寫範圍、彈藥寫零件個數（不寫盒數）、沒有產物回 null（呼叫的人改寫配方名稱）。
        /// 排列用的價格：有整批合計用合計，否則用那一個的預估價值；沒有價格行是「沒有這一項」。
        /// </summary>
        static void RowNameTest()
        {
            Eq(ChipRules.RowName("Widget", IntRange.Single(1), "{0}–{1}"), "Widget", "數量 1 不寫 x1");
            Eq(ChipRules.RowName("Widget", IntRange.Single(2), "{0}–{1}"), "Widget x2", "數量 2");
            Eq(ChipRules.RowName("Gizmo", new IntRange(4, 14), "{0}～{1}"), "Gizmo x4～14", "數量是範圍（彈藥用量看金屬錠純度）寫範圍");
            Eq(ChipRules.RowName("Bullet head", IntRange.Single(30), "{0}–{1}"), "Bullet head x30", "彈藥寫零件個數（和晶片名稱的數字一樣），不寫盒數");
            Eq(ChipRules.RowName("Gun part", new IntRange(2, 5), "{0}–{1}"), "Gun part x2–5", "槍零件的數量範圍");
            Eq(ChipRules.RowName(null, IntRange.Single(2), "{0}–{1}"), (string)null, "沒有產物：回傳 null（改寫配方名稱）");
            Eq(ChipRules.RowName("", IntRange.Single(2), "{0}–{1}"), (string)null, "產物名稱是空的：回傳 null");

            var v = ChipRules.PriceValue(true, 60, 60, false, 0, 0);
            Check(v.Has && v.Min == 60 && v.Max == 60, "價格：數量 1 時是那一個的預估價值");
            v = ChipRules.PriceValue(true, 60, 60, true, 240, 240);
            Check(v.Has && v.Min == 240 && v.Max == 240, "價格：有整批合計時用合計（印一次的總價）");
            v = ChipRules.PriceValue(true, 40, 90, false, 0, 0);
            Check(v.Has && v.Min == 40 && v.Max == 90, "價格：單個的範圍（近戰的狀態）");
            v = ChipRules.PriceValue(true, 60, 60, true, 42, 135);
            Check(v.Has && v.Min == 42 && v.Max == 135, "價格：整批的範圍（彈藥用量）");
            Check(!ChipRules.PriceValue(false, 60, 60, true, 120, 120).Has, "價格：沒有價格行時沒有這一項");
        }

        static RecipeEntry V(string id, string product, RowValue price = default, RowValue work = default, RowValue[] stats = null) =>
            new RecipeEntry { Id = id, RecipeName = "Chip (" + id + ")", ProductName = product, DisplayName = product, Category = Category.Other, Price = price, Work = work, Stats = stats };

        /// <summary>六項只有火力有值（其他五項沒有）。</summary>
        static RowValue[] Fire(RowValue v) => new[] { v, RowValue.None, RowValue.None, RowValue.None, RowValue.None, RowValue.None };

        /// <summary>
        /// 排列：價格與六項高→低、工作量少→多、名稱 A→Z；範圍照最小值；同分照名稱；沒有這一項的排最後（彼此照名稱）；
        /// 槍與配件混排照（主值、次值）：槍的主值是那一項、次值 0，配件主值是固定值、次值是百分比。
        /// </summary>
        static void SortKindTest()
        {
            Eq(ChipRules.SortKindCount, 9, "排列一共 9 種");
            Eq((int)SortKind.Name, 0, "第一個是名稱");
            Eq((int)SortKind.Price, 1, "第二個是價格");
            Eq((int)SortKind.Work, 2, "工作量在價格下面");
            Eq((int)SortKind.Firepower, 3, "六項從第四個開始");
            Eq((int)SortKind.Accuracy, 8, "最後是精準度");
            Eq(ChipRules.StatTags.Length, 6, "六項槍匠參數");
            Check(ChipRules.IsDescending(SortKind.Price) && ChipRules.IsDescending(SortKind.Recoil), "價格與槍匠參數高→低");
            Check(!ChipRules.IsDescending(SortKind.Work) && !ChipRules.IsDescending(SortKind.Name), "工作量少→多、名稱 A→Z");

            string Ids(List<RecipeEntry> list) => string.Join(",", list.Select(e => e.Id));

            // 價格：高→低；範圍取最小值；同分照名稱；沒有價格的排最後、照名稱
            var byPrice = new List<RecipeEntry>
            {
                V("cheap", "Delta", price: RowValue.Plain(20)),
                V("none2", "Zulu"),
                V("tieB", "Bravo", price: RowValue.Plain(100)),
                V("range", "Echo", price: RowValue.Plain(50, 300)),
                V("tieA", "Alpha", price: RowValue.Plain(100)),
                V("none1", "Kilo"),
            };
            ChipRules.Sort(byPrice, SortKind.Price);
            Eq(Ids(byPrice), "tieA,tieB,range,cheap,none1,none2", "價格高→低、同分照名稱、範圍照最小值（50～300 排在 50）、沒有的排最後");

            // 工作量：少→多
            var byWork = new List<RecipeEntry>
            {
                V("w30", "Alpha", work: RowValue.Plain(30)),
                V("wNone", "Bravo"),
                V("w5", "Charlie", work: RowValue.Plain(5)),
                V("w5b", "Beta", work: RowValue.Plain(5)),
            };
            ChipRules.Sort(byWork, SortKind.Work);
            Eq(Ids(byWork), "w5b,w5,w30,wNone", "工作量少→多、同分照名稱、沒有的排最後");

            // 火力：槍與配件混排
            var byFire = new List<RecipeEntry>
            {
                V("mod5_20", "Mod A", stats: Fire(RowValue.Mod(5, 20))),
                V("gun74", "Gun A", stats: Fire(RowValue.Gun(74))),
                V("mod5_30", "Mod B", stats: Fire(RowValue.Mod(5, 30))),
                V("mod0_25", "Mod C", stats: Fire(RowValue.Mod(0, 25))),
                V("gun5", "Gun B", stats: Fire(RowValue.Gun(5))),
                V("modNeg", "Mod D", stats: Fire(RowValue.Mod(-5, 0))),
                V("ammo", "Ammo"),
                V("modZero", "Mod E", stats: Fire(RowValue.Mod(0, 0))),
                V("frame", "Frame", stats: null),
            };
            ChipRules.Sort(byFire, SortKind.Firepower);
            Eq(Ids(byFire), "gun74,mod5_30,mod5_20,gun5,mod0_25,modNeg,ammo,frame,modZero",
               "槍比值、配件先比固定值再比百分比（同固定值 5：30% > 20% > 槍的次值 0）、負的固定值在 0 後面、沒有這一項的（彈藥、固定值與百分比都是 0 的配件、槍框）排最後照名稱");

            // 別的項目：火力以外的那一項沒有值，全部照名稱
            ChipRules.Sort(byFire, SortKind.Style);
            Eq(Ids(byFire), "ammo,frame,gun74,gun5,mod5_20,mod5_30,mod0_25,modNeg,modZero", "全部都沒有這一項時照名稱");

            // 名稱：照原本的排法（產物名稱）
            ChipRules.Sort(byFire, SortKind.Name);
            Eq(Ids(byFire), "ammo,frame,gun74,gun5,mod5_20,mod5_30,mod0_25,modNeg,modZero", "照名稱排就是原本的 Compare");

            // ValueOf
            var e1 = V("x", "X", price: RowValue.Plain(7), work: RowValue.Plain(3), stats: new[] { RowValue.None, RowValue.Gun(1), RowValue.None, RowValue.None, RowValue.None, RowValue.Gun(9) });
            Eq(ChipRules.ValueOf(e1, SortKind.Price).Min, 7L, "ValueOf 價格");
            Eq(ChipRules.ValueOf(e1, SortKind.Work).Min, 3L, "ValueOf 工作量");
            Eq(ChipRules.ValueOf(e1, SortKind.Style).Min, 1L, "ValueOf 風格（第二項）");
            Eq(ChipRules.ValueOf(e1, SortKind.Accuracy).Min, 9L, "ValueOf 精準度（第六項）");
            Check(!ChipRules.ValueOf(e1, SortKind.Name).Has, "照名稱排時沒有值");
            Check(!ChipRules.ValueOf(null, SortKind.Price).Has, "null 沒有值");
            ChipRules.Sort(null, SortKind.Price);
            Check(true, "排 null 不出錯");
        }

        /// <summary>
        /// 方向按鈕：每種排法正反兩個方向；反過來時只有值的方向反過來，「—」（沒有這一項）不管方向都排最後、彼此照名稱 A–Z，
        /// 同分也照名稱 A–Z；名稱反過來是完全倒序；反過來兩次回到預設；按鈕字串 key 的選擇（工作量的預設是低到高）。
        /// </summary>
        static void DirectionTest()
        {
            string Ids(List<RecipeEntry> list) => string.Join(",", list.Select(e => e.Id));
            List<RecipeEntry> Sorted(List<RecipeEntry> src, SortKind k, bool rev)
            {
                var copy = new List<RecipeEntry>(src);
                ChipRules.Sort(copy, k, rev);
                return copy;
            }

            // 價格：預設高到低；反過來低到高；同分（tieA、tieB）兩個方向都照名稱 A–Z；沒有價格的兩個方向都在最後、照名稱
            var byPrice = new List<RecipeEntry>
            {
                V("cheap", "Delta", price: RowValue.Plain(20)),
                V("none2", "Zulu"),
                V("tieB", "Bravo", price: RowValue.Plain(100)),
                V("range", "Echo", price: RowValue.Plain(50, 300)),
                V("tieA", "Alpha", price: RowValue.Plain(100)),
                V("none1", "Kilo"),
            };
            Eq(Ids(Sorted(byPrice, SortKind.Price, false)), "tieA,tieB,range,cheap,none1,none2", "價格預設高到低");
            Eq(Ids(Sorted(byPrice, SortKind.Price, true)), "cheap,range,tieA,tieB,none1,none2",
               "價格反過來低到高：範圍照最小值、同分照名稱 A–Z（不跟著反）、沒有的仍在最後照名稱 A–Z");
            var twice = new List<RecipeEntry>(byPrice);
            ChipRules.Sort(twice, SortKind.Price, true);
            ChipRules.Sort(twice, SortKind.Price, false);
            Eq(Ids(twice), "tieA,tieB,range,cheap,none1,none2", "反過來再回來：和預設一樣");

            // 工作量：預設低到高；反過來高到低
            var byWork = new List<RecipeEntry>
            {
                V("w30", "Alpha", work: RowValue.Plain(30)),
                V("wNone", "Bravo"),
                V("w5", "Charlie", work: RowValue.Plain(5)),
                V("w5b", "Beta", work: RowValue.Plain(5)),
                V("wNone0", "Able"),
            };
            Eq(Ids(Sorted(byWork, SortKind.Work, false)), "w5b,w5,w30,wNone0,wNone", "工作量預設低到高、同分照名稱、沒有的最後照名稱");
            Eq(Ids(Sorted(byWork, SortKind.Work, true)), "w30,w5b,w5,wNone0,wNone", "工作量反過來高到低、同分仍照名稱 A–Z、沒有的仍在最後照名稱 A–Z");

            // 六項（以火力代表；其他五項同一條路）：槍與配件混排，反過來時主值、次值一起反過來
            var byFire = new List<RecipeEntry>
            {
                V("mod5_20", "Mod A", stats: Fire(RowValue.Mod(5, 20))),
                V("gun74", "Gun A", stats: Fire(RowValue.Gun(74))),
                V("mod5_30", "Mod B", stats: Fire(RowValue.Mod(5, 30))),
                V("mod0_25", "Mod C", stats: Fire(RowValue.Mod(0, 25))),
                V("gun5", "Gun B", stats: Fire(RowValue.Gun(5))),
                V("modNeg", "Mod D", stats: Fire(RowValue.Mod(-5, 0))),
                V("ammo", "Ammo"),
                V("modZero", "Mod E", stats: Fire(RowValue.Mod(0, 0))),
                V("frame", "Frame", stats: null),
            };
            Eq(Ids(Sorted(byFire, SortKind.Firepower, false)), "gun74,mod5_30,mod5_20,gun5,mod0_25,modNeg,ammo,frame,modZero", "火力預設高到低");
            Eq(Ids(Sorted(byFire, SortKind.Firepower, true)), "modNeg,mod0_25,gun5,mod5_20,mod5_30,gun74,ammo,frame,modZero",
               "火力反過來低到高：負的固定值最前、同固定值 5 時次值小的在前（槍的 0 < 20% < 30%）、沒有這一項的仍在最後照名稱");
            // 六項都走同一個比較：每一項正反兩個方向（只有那一項有值）
            for (var k = SortKind.Firepower; k <= SortKind.Accuracy; k++)
            {
                int i = k - SortKind.Firepower;
                RowValue[] One(RowValue v)
                {
                    var s = new[] { RowValue.None, RowValue.None, RowValue.None, RowValue.None, RowValue.None, RowValue.None };
                    s[i] = v;
                    return s;
                }
                var list = new List<RecipeEntry>
                {
                    V("lo", "Zed", stats: One(RowValue.Gun(1))),
                    V("none", "Abe"),
                    V("hi", "Yam", stats: One(RowValue.Gun(9))),
                    V("tie2", "Bob", stats: One(RowValue.Gun(5))),
                    V("tie1", "Ann", stats: One(RowValue.Gun(5))),
                };
                Eq(Ids(Sorted(list, k, false)), "hi,tie1,tie2,lo,none", $"{k} 預設高到低");
                Eq(Ids(Sorted(list, k, true)), "lo,tie1,tie2,hi,none", $"{k} 反過來低到高（同分照名稱、沒有的最後）");
            }

            // 名稱：預設 A–Z（就是原本的 Compare），反過來完全倒序（產物名稱、配方名稱、id 一起倒過來）
            var byName = new List<RecipeEntry>
            {
                E("z", "Chip (x2 zeta)", "zeta", Category.Other),
                E("b", "Chip (x3 Beta)", "Beta", Category.Other),
                E("a2", "Chip (x2 alpha)", "alpha", Category.Other),
                E("a1", "Chip (x2 alpha)", "alpha", Category.Other),
                E("u", "Unknown recipe (u)", null, Category.Other),
                E("c", "Chip (x9 Charlie)", "Charlie", Category.Other),
            };
            Eq(Ids(Sorted(byName, SortKind.Name, false)), "a1,a2,b,c,u,z", "名稱預設 A–Z");
            Eq(Ids(Sorted(byName, SortKind.Name, true)), "z,u,c,b,a2,a1", "名稱反過來 Z–A：完全是 A–Z 的倒序（同名的 id 也倒過來）");
            Check(ChipRules.Compare(byName[0], byName[0], SortKind.Name, true) == 0, "名稱反過來：同一個比較是 0");
            ChipRules.Sort(null, SortKind.Name, true);
            Check(true, "反過來排 null 不出錯");

            // 兩參數的 Sort／Compare 就是預設方向；每種排法、兩個方向的比較子都是反對稱的（List.Sort 要的），自己比自己是 0
            var mixed = new List<RecipeEntry>();
            mixed.AddRange(byPrice);
            mixed.AddRange(byWork);
            mixed.AddRange(byFire);
            mixed.AddRange(byName);
            mixed.Add(V("all", "Omni", price: RowValue.Plain(100), work: RowValue.Plain(5),
                        stats: new[] { RowValue.Gun(5), RowValue.Mod(5, 30), RowValue.Gun(1), RowValue.None, RowValue.Mod(0, 25), RowValue.Gun(-3) }));
            for (var k = SortKind.Name; k <= SortKind.Accuracy; k++)
            {
                var two = new List<RecipeEntry>(mixed);
                ChipRules.Sort(two, k);
                Eq(Ids(two), Ids(Sorted(mixed, k, false)), $"{k}：兩參數的 Sort 和 reversed＝false 一樣");
                foreach (bool rev in new[] { false, true })
                {
                    int bad = 0;
                    foreach (var a in mixed)
                    {
                        if (ChipRules.Compare(a, a, k, rev) != 0) bad++;
                        foreach (var b in mixed)
                        {
                            if (Math.Sign(ChipRules.Compare(a, b, k, rev)) != -Math.Sign(ChipRules.Compare(b, a, k, rev))) bad++;
                            if (!rev && Math.Sign(ChipRules.Compare(a, b, k)) != Math.Sign(ChipRules.Compare(a, b, k, false))) bad++;
                        }
                    }
                    Eq(bad, 0, $"{k}（{(rev ? "反過來" : "預設")}）：比較子反對稱、自己比自己是 0、兩參數的 Compare 和預設一樣");
                }
            }

            // 實際方向
            Check(ChipRules.IsDescending(SortKind.Price, false) && !ChipRules.IsDescending(SortKind.Price, true), "價格：預設高到低，反過來低到高");
            Check(!ChipRules.IsDescending(SortKind.Work, false) && ChipRules.IsDescending(SortKind.Work, true), "工作量：預設低到高，反過來高到低");

            // 按鈕字串 key
            Eq(ChipRules.DirectionKey(SortKind.Name, false), "sort_az", "名稱預設：A–Z");
            Eq(ChipRules.DirectionKey(SortKind.Name, true), "sort_za", "名稱反過來：Z–A");
            Eq(ChipRules.DirectionKey(SortKind.Price, false), "sort_desc", "價格預設：高到低");
            Eq(ChipRules.DirectionKey(SortKind.Price, true), "sort_asc", "價格反過來：低到高");
            Eq(ChipRules.DirectionKey(SortKind.Work, false), "sort_asc", "工作量預設：低到高（不另寫少到多）");
            Eq(ChipRules.DirectionKey(SortKind.Work, true), "sort_desc", "工作量反過來：高到低");
            for (var k = SortKind.Firepower; k <= SortKind.Accuracy; k++)
            {
                Eq(ChipRules.DirectionKey(k, false), "sort_desc", $"{k} 預設：高到低");
                Eq(ChipRules.DirectionKey(k, true), "sort_asc", $"{k} 反過來：低到高");
            }
        }

        /// <summary>
        /// 下拉展開的清單加寬（第二輪實機測試第 12 步）：留白（項目、Viewport、捲動條；AutoHideAndExpandViewport 時 Viewport 照會不會捲動）、
        /// 夠寬時不加、不夠時加多少、上限 600、被項目的高卡住時的字寬、字型不同時用 caption 換算、會不會捲動（含 Content 上下的留白）、
        /// 往右（改右邊）／往左（改左邊）。數字照遊戲的 DropdownPrefab（Item Label −20.5、Viewport −17、捲動條 20、間距 −3）。
        /// </summary>
        static void ListWidthTest()
        {
            bool Near(float a, float b) => Math.Abs(a - b) < 0.001f;
            // AutoHideAndExpandViewport：會捲動時 Viewport 讓出捲動條（20 + −3 = 17），不用捲動時撐滿（prefab 的 −17 被蓋掉）
            Check(Near(ChipRules.ListMargin(20.5f, 17f, 17f, true, true), 37.5f), "擴展模式、會捲動：項目 20.5＋捲動條 17");
            Check(Near(ChipRules.ListMargin(20.5f, 17f, 17f, true, false), 20.5f), "擴展模式、不用捲動：Viewport 撐滿，只有項目的留白");
            // 其他模式：prefab 上的 Viewport 留白照留；已經讓出捲動條就不重複加，沒讓出（或不夠）就補到捲動條的寬
            Check(Near(ChipRules.ListMargin(20f, 17f, 17f, false, true), 37f), "不擴展、Viewport 已經讓出捲動條：不重複加");
            Check(Near(ChipRules.ListMargin(20f, 0f, 20f, false, true), 40f), "不擴展、Viewport 沒讓出：加捲動條的寬（捲動條蓋在清單上）");
            Check(Near(ChipRules.ListMargin(20f, 17f, 20f, false, false), 37f), "不擴展、不用捲動：Viewport 的留白照留");
            Check(Near(ChipRules.ListMargin(20f, 0f, -5f, true, true), 20f), "捲動條寬＋間距是負的：當 0");
            Check(Near(ChipRules.ListMargin(-3f, 0f, 0f, true, true), 0f), "項目的留白量到負的：當 0");

            // 夠寬時不加
            Check(Near(ChipRules.ListGrowth(100f, 37.5f, 6f, 200f), 0f), "需要 144、清單 200：不加寬");
            Check(Near(ChipRules.ListGrowth(156.5f, 37.5f, 6f, 200f), 0f), "剛好 200：不加寬");
            // 不夠時加多少（需要的寬無條件進位）
            Check(Near(ChipRules.ListGrowth(200.2f, 37.5f, 6f, 200f), 44f), "需要 243.7 → 244、清單 200：加 44");
            Check(Near(ChipRules.ListGrowth(300f, 37.5f, 6f, 340f), 4f), "分類清單不套框的上限：需要 344、框 340：加 4");

            // 上限：加寬後不超過 600（視窗寬 760 扣掉內距）；原本就比上限寬的不縮
            Check(Near(ChipRules.ListGrowth(200.2f, 37.5f, 6f, 200f, 600f, out bool cap1), 44f) && !cap1, "沒碰到上限：照算、沒壓到");
            Check(Near(ChipRules.ListGrowth(900f, 37.5f, 6f, 200f, 600f, out bool cap2), 400f) && cap2, "需要 944：壓在 600（加 400）、有壓到");
            Check(Near(ChipRules.ListGrowth(900f, 37.5f, 6f, 650f, 600f, out bool cap3), 0f) && cap3, "清單原本就比上限寬：不加也不縮");
            Check(Near(ChipRules.ListGrowth(900f, 37.5f, 6f, 200f, 0f, out bool cap4), 744f) && !cap4, "上限 0：沒有上限");

            // 被項目的高卡住的字級：寬 × min(1, 可用的高 ÷ 偏好高)
            Check(Near(ChipRules.HeightFactor(25f, 100f), 0.25f), "可用 25、偏好高 100（最大字級 72 量的）：縮成 0.25");
            Check(Near(ChipRules.HeightFactor(25f, 20f), 1f), "偏好高比可用的矮：不縮（不會放大）");
            Check(Near(ChipRules.HeightFactor(0f, 20f), 1f) && Near(ChipRules.HeightFactor(25f, 0f), 1f), "量不到（≤ 0）：不乘");
            Check(Near(ChipRules.ItemTextWidth(800f, 100f, 25f, false, 0f, 72f, 24f), 200f), "最大字級量到 800 寬、100 高，Label 可用 25：實際 200");
            Check(Near(ChipRules.ItemTextWidth(150f, 20f, 25f, false, 999f, 24f, 24f), 150f), "字型一樣：不看 caption");
            Check(Near(ChipRules.ItemTextWidth(150f, 20f, 25f, true, 120f, 24f, 20f), 150f), "字型不同、caption 換算 120 × 24/20 = 144 比較小：取 itemText 的 150");
            Check(Near(ChipRules.ItemTextWidth(60f, 20f, 25f, true, 120f, 24f, 20f), 144f), "字型不同、itemText 缺字只量到 60：取 caption 換算的 144");
            Check(Near(ChipRules.ItemTextWidth(60f, 100f, 25f, true, 120f, 72f, 20f), 108f), "字型不同、被高度卡住：120 × 72/20 × 0.25 = 108");
            Check(Near(ChipRules.ItemTextWidth(60f, 20f, 25f, true, 120f, 24f, 0f), 60f), "caption 的字級基準量不到：只用 itemText");

            // 會不會捲動：數量 × 項目高 ＋ Content 上下的留白 ＞ Viewport 的高
            Check(!ChipRules.ListScrolls(10, 28f, 28f, 286.9f), "10 項 × 28 = 280 ≤ 286.9：不捲（遊戲的 prefab）");
            Check(ChipRules.ListScrolls(11, 28f, 28f, 286.9f), "11 項 × 28 = 308：會捲");
            Check(ChipRules.ListScrolls(10, 28f, 36f, 286.9f), "10 項＋Content 上下留白 8 = 288：會捲");
            Check(!ChipRules.ListScrolls(10, 28f, 20f, 286.9f), "Content 比一項矮（留白負的）：當 0");
            Check(!ChipRules.ListScrolls(10, 28f, 0f, 286.9f), "Content 量不到：留白當 0");
            Check(ChipRules.ListScrolls(1, 0f, 28f, 286.9f) && ChipRules.ListScrolls(1, 28f, 28f, 0f), "項目高或 Viewport 高量不到：當成會捲動");

            // 往右：只改右邊；往左：只改左邊
            ChipRules.ListOffsets(44f, false, out float minR, out float maxR);
            Check(Near(minR, 0f) && Near(maxR, 44f), "往右長（分類）：右邊 +44、左邊不動");
            ChipRules.ListOffsets(44f, true, out float minL, out float maxL);
            Check(Near(minL, -44f) && Near(maxL, 0f), "往左長（排列）：左邊 −44、右邊不動");
            ChipRules.ListOffsets(0f, true, out float min0, out float max0);
            Check(Near(min0, 0f) && Near(max0, 0f), "不用加寬：兩邊都不動");
        }

        /// <summary>數值欄的字：價格、範圍、槍、配件（只有固定值、只有百分比、兩者、負數）、沒有這一項是「—」。</summary>
        static void FormatValueTest()
        {
            Eq(ChipRules.FormatValue(RowValue.Plain(60), "{0}–{1}"), "60", "價格一個值");
            Eq(ChipRules.FormatValue(RowValue.Plain(90, 45), "{0}～{1}"), "45～90", "價格範圍照 range 寫");
            Eq(ChipRules.FormatValue(RowValue.Plain(12), "{0}–{1}"), "12", "工作量");
            Eq(ChipRules.FormatValue(RowValue.Gun(74), "{0}–{1}"), "74", "槍寫數字（不加正號）");
            Eq(ChipRules.FormatValue(RowValue.Gun(-3), "{0}–{1}"), "-3", "槍的負數");
            Eq(ChipRules.FormatValue(RowValue.Mod(5, 20), "{0}–{1}"), "+5/+20%", "配件兩者都有");
            Eq(ChipRules.FormatValue(RowValue.Mod(5, 0), "{0}–{1}"), "+5", "配件只有固定值");
            Eq(ChipRules.FormatValue(RowValue.Mod(0, 20), "{0}–{1}"), "+20%", "配件只有百分比");
            Eq(ChipRules.FormatValue(RowValue.Mod(-5, -10), "{0}–{1}"), "-5/-10%", "配件的負數");
            Eq(ChipRules.FormatValue(RowValue.Mod(-5, 0), "{0}–{1}"), "-5", "配件只有負的固定值");
            Eq(ChipRules.FormatValue(RowValue.Mod(0, 0), "{0}–{1}"), "—", "配件兩個都是 0：沒有這一項");
            Eq(ChipRules.FormatValue(RowValue.None, "{0}–{1}"), "—", "沒有這一項");
            Check(!RowValue.Mod(0, 0).Has, "固定值與百分比都是 0 的配件沒有這一項");
            var m = RowValue.Mod(5, 20);
            Check(m.Has && m.IsMod && m.Min == 5 && m.Secondary == 20, "配件主值是固定值、次值是百分比");
            var g = RowValue.Gun(74);
            Check(g.Has && !g.IsMod && g.Min == 74 && g.Secondary == 0, "槍的次值是 0");
        }

        /// <summary>隨印表機變的數值：照遊戲 MachinePrinter、GunHelper 的整數運算。</summary>
        static void PrinterMathTest()
        {
            // GunHelper.MultiplyBaseStat：值 ×（100＋品質）/ 100，整數除法
            Eq(ChipRules.ScaleGunStat(15, 0), 15, "品質 0 不變");
            Eq(ChipRules.ScaleGunStat(15, 25), 18, "15 × 125 / 100 = 18（捨去 .75）");
            Eq(ChipRules.ScaleGunStat(55, 10), 60, "55 × 110 / 100 = 60（捨去 .5）");
            Eq(ChipRules.ScaleGunStat(40, -20), 32, "負的品質");
            Eq(ChipRules.ScaleGunStat(-10, 50), -15, "負的數值（後坐力這種）照整數除法");

            // 近戰狀態：< 25 差、< 60 普通、< 90 良好、其他極佳（MachinePrinter 的常數）
            const int fair = 25, good = 60, excellent = 90;
            Eq(ChipRules.MeleeCondition(24, fair, good, excellent), 0, "24 差");
            Eq(ChipRules.MeleeCondition(25, fair, good, excellent), 1, "25 普通");
            Eq(ChipRules.MeleeCondition(59, fair, good, excellent), 1, "59 普通");
            Eq(ChipRules.MeleeCondition(60, fair, good, excellent), 2, "60 良好");
            Eq(ChipRules.MeleeCondition(89, fair, good, excellent), 2, "89 良好");
            Eq(ChipRules.MeleeCondition(90, fair, good, excellent), 3, "90 極佳");
            Eq(ChipRules.MeleeCondition(-50, fair, good, excellent), 0, "負分差");
            // 擲骰 20～30＋品質＋錠加成
            Eq(ChipRules.MeleeConditionRange(20, 30, 0, IntRange.Single(0), fair, good, excellent), new IntRange(0, 1), "沒有品質、沒有錠：差～普通");
            Eq(ChipRules.MeleeConditionRange(20, 30, 40, IntRange.Single(0), fair, good, excellent), IntRange.Single(2), "品質 40：60～70 都是良好");
            Eq(ChipRules.MeleeConditionRange(20, 30, 0, ChipRules.IngotBonusRange(true), fair, good, excellent), new IntRange(0, 3), "錠的純度未知：差～極佳");
            Eq(ChipRules.MeleeConditionRange(20, 30, 10, IntRange.Single(30), fair, good, excellent), IntRange.Single(2), "正在印（錠加成 +30）、品質 10：60～70 都是良好");
            Eq(ChipRules.MeleeConditionRange(20, 30, 30, IntRange.Single(0), fair, good, excellent), new IntRange(1, 2), "品質 30、不用錠：50～60 → 普通～良好（跨門檻）");
            Eq(ChipRules.IngotBonusRange(false), IntRange.Single(0), "不用金屬錠：加成固定 0");
            Eq(ChipRules.IngotBonusRange(true), new IntRange(-30, 100), "用金屬錠：-30～+100");

            // 印表機的品質（ModuleHelper.GetAjustedQuality 照抄）：加成 / 比例，整數除法；比例 ≤ 0 時 0
            Eq(ChipRules.AdjustedQuality(4, 100), 25, "加成 100、比例 4：25");
            Eq(ChipRules.AdjustedQuality(4, 99), 24, "整數除法捨去");
            Eq(ChipRules.AdjustedQuality(0, 100), 0, "比例 0：0");
            Eq(ChipRules.AdjustedQuality(-1, 100), 0, "比例負的：0");
            Eq(ChipRules.AdjustedQuality(4, -40), -10, "負的加成");

            // 正在印：印表機在工作、而且晶片被鎖住（別的 mod 多加晶片格時，沒在印的那張不算）
            Check(ChipRules.IsPrinting(true, true), "工作中、晶片鎖住：正在印這張");
            Check(!ChipRules.IsPrinting(true, false), "工作中、晶片沒鎖：不是這張在印");
            Check(!ChipRules.IsPrinting(false, true), "沒在工作：不算正在印");
            Check(!ChipRules.IsPrinting(false, false), "都沒有：不算");

            // 彈藥：用量拆成一盒最多 cap 個（AmmoPressHelper.CreatePrintedComponents）
            Eq(ChipRules.Boxes(30, 20), 2, "30 個、一盒 20：2 盒");
            Eq(ChipRules.Boxes(20, 20), 1, "剛好一盒");
            Eq(ChipRules.Boxes(80, 20), 4, "80 個：4 盒");
            Eq(ChipRules.Boxes(4, 1), 4, "一盒 1 個（單發零件）：4 盒");
            Eq(ChipRules.Boxes(5, 0), 5, "cap 0 當成 1");
            Eq(ChipRules.Boxes(0, 20), 0, "沒有用量：0 盒");
            Eq(ChipRules.LastBoxUses(30, 20), 10, "30 個、一盒 20：最後一盒 10 個");
            Eq(ChipRules.LastBoxUses(40, 20), 20, "剛好整除：最後一盒是滿的");
            Eq(ChipRules.LastBoxUses(15, 20), 15, "不滿一盒：就是那一盒");
            Eq(ChipRules.LastBoxUses(0, 20), 0, "沒有用量：0");
            Eq(ChipRules.LastBoxUses(4, 1), 1, "一盒 1 個：最後一盒 1 個");
            Eq(ChipRules.AmmoTotal(60, 31, 30, 20), 91L, "滿盒 60＋最後一盒（10 個）的實際價格 31");
            Eq(ChipRules.AmmoTotal(60, 60, 40, 20), 120L, "兩個滿盒（最後一盒就是滿盒）");
            Eq(ChipRules.AmmoTotal(60, 45, 15, 20), 45L, "只有一盒：就是那一盒的價格");
            Eq(ChipRules.AmmoTotal(60, 60, 0, 20), 0L, "沒有用量：0");

            // 照金屬錠純度的用量（AmmoPressHelper.GetChipUnitsForPurity 照抄）：Mathf.RoundToInt 是銀行家捨入、最少 1
            Eq(ChipRules.ChipUnitsForPercent(20, 70), 14, "20 × 70% = 14");
            Eq(ChipRules.ChipUnitsForPercent(20, 225), 45, "20 × 225% = 45");
            Eq(ChipRules.ChipUnitsForPercent(10, 225), 22, "10 × 225% = 22.5 → 22（.5 捨入到偶數）");
            Eq(ChipRules.ChipUnitsForPercent(14, 225), 32, "14 × 225% = 31.5 → 32（.5 捨入到偶數）");
            Eq(ChipRules.ChipUnitsForPercent(1, 70), 1, "最少 1");
            Eq(ChipRules.ChipUnitsForPercent(80, 100), 80, "100% 不變");

            // 範圍寫成字
            Func<int, string> pct = v => v >= 0 ? $"+{v}%" : $"{v}%";
            Eq(ChipRules.FormatRange(IntRange.Single(3), null, "{0}–{1}"), "3", "一個值只寫那個值");
            Eq(ChipRules.FormatRange(new IntRange(5, 2), null, "{0}–{1}"), "2–5", "範圍（Min、Max 自動排好）");
            Eq(ChipRules.FormatRange(new IntRange(-30, 100), pct, "{0}～{1}"), "-30%～+100%", "帶正負號的百分比");
            Eq(ChipRules.FormatRange(60L, 60L, "{0}–{1}"), "60", "價格一個值");
            Eq(ChipRules.FormatRange(90L, 45L, "{0}–{1}"), "45–90", "價格範圍");
            Eq(ChipRules.FormatRange(new IntRange(1, 2), null, null), "1-2", "沒有範圍字串時用連字號");
            Check(IntRange.Single(4).IsSingle && !new IntRange(4, 5).IsSingle, "IsSingle");
        }

        /// <summary>
        /// 彈藥晶片的個數、盒數與價格（ChipRules.AmmoPrice）：產物行寫個數、括號寫盒數（一個一件的不寫）；
        /// 只印一盒時價格行是那一盒實際的價錢、沒有整批；好幾盒時價格行是一滿盒、整批是每一盒實際價錢的總和（x 是個數）。
        /// 價格是虛構的：滿盒 60／基礎 50，最後一盒的價格由呼叫的人照遊戲的算法算好傳進來。
        /// </summary>
        static void AmmoTest()
        {
            var full = new BoxPrice(60, 50);

            // x80、一盒 20：4 盒，價格行是滿盒、整批 60 × 4
            var r = ChipRules.AmmoPrice(80, 80, 20, false, full, full, full);
            Eq(r.Count, IntRange.Single(80), "x80：個數 80");
            Eq(r.Boxes, IntRange.Single(4), "x80：4 盒");
            Check(r.ShowBoxes, "x80：產物行寫盒數");
            Eq((r.EstMin, r.EstMax, r.BaseMin, r.BaseMax), (60L, 60L, 50L, 50L), "x80：價格行是一滿盒");
            Check(r.HasTotal, "x80：有整批");
            Eq((r.TotalMin, r.TotalMax), (240L, 240L), "x80：整批 240");

            // x15、一盒 20：1 盒、不滿；價格行是那一盒實際的價錢（照比例），沒有整批
            var part15 = new BoxPrice(45, 38);
            r = ChipRules.AmmoPrice(15, 15, 20, false, full, part15, part15);
            Eq(r.Count, IntRange.Single(15), "x15：個數 15");
            Eq(r.Boxes, IntRange.Single(1), "x15：1 盒");
            Check(r.ShowBoxes, "x15：產物行照樣寫盒數");
            Eq((r.EstMin, r.EstMax, r.BaseMin, r.BaseMax), (45L, 45L, 38L, 38L), "x15：價格行是那一盒實際的價錢，不是滿盒");
            Check(!r.HasTotal, "x15：只有一盒，不寫整批");

            // x30、一盒 20：2 盒（滿盒＋10 個），價格行是滿盒、整批 60＋最後一盒 31
            var part10 = new BoxPrice(31, 25);
            r = ChipRules.AmmoPrice(30, 30, 20, false, full, part10, part10);
            Eq(r.Boxes, IntRange.Single(2), "x30：2 盒");
            Eq((r.EstMin, r.BaseMin), (60L, 50L), "x30：價格行是一滿盒");
            Eq((r.TotalMin, r.TotalMax), (91L, 91L), "x30：整批是每一盒實際價錢的總和");

            // 範圍（金屬錠純度決定用量）：14～45 個 → 1～3 盒；可能好幾盒時價格行是滿盒，整批照兩端算
            var part14 = new BoxPrice(42, 35);
            var part5 = new BoxPrice(15, 13);
            r = ChipRules.AmmoPrice(14, 45, 20, false, full, part14, part5);
            Eq(r.Count, new IntRange(14, 45), "範圍：個數 14～45");
            Eq(r.Boxes, new IntRange(1, 3), "範圍：1～3 盒");
            Eq((r.EstMin, r.EstMax), (60L, 60L), "範圍：可能好幾盒時價格行是一滿盒");
            Check(r.HasTotal, "範圍：有整批");
            Eq((r.TotalMin, r.TotalMax), (42L, 135L), "範圍：整批 42（只有 14 個那盒）～135（兩滿盒＋5 個）");

            // 範圍都在一盒以內：價格行寫兩端那一盒的價錢範圍，沒有整批
            var part7 = new BoxPrice(21, 18);
            r = ChipRules.AmmoPrice(7, 15, 20, false, full, part7, part15);
            Eq(r.Boxes, IntRange.Single(1), "一盒以內的範圍：1 盒");
            Eq((r.EstMin, r.EstMax, r.BaseMin, r.BaseMax), (21L, 45L, 18L, 38L), "一盒以內的範圍：價格行寫範圍");
            Check(!r.HasTotal, "一盒以內的範圍：沒有整批");

            // 一個一件的零件（single，一盒 1 個）：個數就是物品數，不寫盒數；好幾個時整批 x 個數
            var one = new BoxPrice(8, 6);
            r = ChipRules.AmmoPrice(4, 4, 1, true, one, one, one);
            Eq(r.Count, IntRange.Single(4), "一個一件：個數 4");
            Check(!r.ShowBoxes, "一個一件：不寫盒數");
            Eq((r.EstMin, r.TotalMin), (8L, 32L), "一個一件：價格行是一個、整批 8 × 4");
            r = ChipRules.AmmoPrice(3, 3, 1, false, one, one, one);
            Check(!r.ShowBoxes, "一盒只裝 1 個（沒標 single）也不寫盒數");
            r = ChipRules.AmmoPrice(1, 1, 1, true, one, one, one);
            Check(!r.HasTotal && r.EstMin == 8, "一個一件、只印 1 個：沒有整批");

            // 價格快取的鍵
            Check(new PriceKey(5, 20).Equals(new PriceKey(5, 20)), "PriceKey 相同");
            Check(!new PriceKey(5, 20).Equals(new PriceKey(5, 10)), "PriceKey 一盒裝的個數不同");
            Check(!new PriceKey(5, 20).Equals(new PriceKey(0, 20)), "PriceKey 市場事件不同");
            Eq(new PriceKey(5, 20).GetHashCode(), new PriceKey(5, 20).GetHashCode(), "PriceKey 雜湊一樣");
        }

        /// <summary>
        /// 許可證變了沒（ProductCache.CheckPermits：變了就清掉產物的快取，類型、違禁品那行、價格照新的許可證重建）：
        /// null 和空的一樣；多一筆、少一筆、等級或類型不同、順序不同都算變了；記下的是複製的，遊戲原地改清單也比得出來。
        /// </summary>
        static void PermitsTest()
        {
            var seen = new List<(string, int)>();
            Check(ChipRules.SamePermits(seen, null), "許可證：空的和 null 一樣");
            Check(ChipRules.SamePermits(null, new List<(string, int)>()), "許可證：null 和空的一樣");
            var game = new List<(string, int)> { ("TYPE_A", 1) };
            Check(!ChipRules.SamePermits(seen, game), "許可證：多一筆算變了");
            ChipRules.CopyPermits(game, seen);
            Check(ChipRules.SamePermits(seen, game), "許可證：記下後一樣");
            game.Add(("TYPE_B", 2));
            Check(!ChipRules.SamePermits(seen, game), "許可證：遊戲原地加一筆，比得出來（記下的是複製的）");
            ChipRules.CopyPermits(game, seen);
            Check(ChipRules.SamePermits(seen, new List<(string, int)> { ("TYPE_A", 1), ("TYPE_B", 2) }), "許可證：內容一樣就一樣（不同的清單物件）");
            Check(!ChipRules.SamePermits(seen, new List<(string, int)> { ("TYPE_A", 1), ("TYPE_B", 3) }), "許可證：等級不同算變了");
            Check(!ChipRules.SamePermits(seen, new List<(string, int)> { ("TYPE_A", 1), ("TYPE_C", 2) }), "許可證：類型不同算變了");
            Check(!ChipRules.SamePermits(seen, new List<(string, int)> { ("TYPE_B", 2), ("TYPE_A", 1) }), "許可證：順序不同當成變了（最多多重建一次）");
            game.RemoveAll(x => x.Item1 == "TYPE_A");
            Check(!ChipRules.SamePermits(seen, game), "許可證：被收回一筆算變了");
            ChipRules.CopyPermits(null, seen);
            Eq(seen.Count, 0, "許可證：沒有存檔時記成空的");
        }

        /// <summary>
        /// 已有這個配方（1.1.0）：設定的字轉三選一（不認得的當預設）、要不要問（自己的、可編程晶片本身、Off 都不問）、
        /// 可編程晶片的記憶拆開、實體與記住的配方在兩種模式下的結果、垃圾桶今晚會清掉的（夾層本身與它底下的不算）。
        /// </summary>
        static void RecipeTest()
        {
            // 設定的字（存進設定檔，不能改）與預設
            Eq(ChipRules.RecipeCheckEntryName, "RecipeCheck", "設定的 key");
            Eq(string.Join("|", ChipRules.RecipeCheckChoices), "Off|Chips only|+ Programmable", "三選一的選項（固定英文、這個順序）");
            Eq(ChipRules.RecipeCheckDefault, "+ Programmable", "預設是含可編程");
            Eq(ChipRules.ParseRecipeMode("Off"), RecipeMode.Off, "Off");
            Eq(ChipRules.ParseRecipeMode("Chips only"), RecipeMode.ChipsOnly, "Chips only");
            Eq(ChipRules.ParseRecipeMode("+ Programmable"), RecipeMode.WithProgrammable, "+ Programmable");
            Eq(ChipRules.ParseRecipeMode("chips only"), RecipeMode.WithProgrammable, "大小寫不同：不認得，當預設");
            Eq(ChipRules.ParseRecipeMode("Sometimes"), RecipeMode.WithProgrammable, "不認得的值：當預設");
            Eq(ChipRules.ParseRecipeMode(""), RecipeMode.WithProgrammable, "空字串：當預設");
            Eq(ChipRules.ParseRecipeMode(null), RecipeMode.WithProgrammable, "null：當預設");
            Eq(ChipRules.ParseRecipeMode(ChipRules.RecipeCheckDefault), RecipeMode.WithProgrammable, "預設的字轉得回含可編程");

            // 要不要問：只有不是自己的、不是可編程晶片本身、不是 Off
            Check(ChipRules.AsksRecipe(false, false, RecipeMode.WithProgrammable), "客人的晶片、含可編程：問");
            Check(ChipRules.AsksRecipe(false, false, RecipeMode.ChipsOnly), "客人的晶片、只算晶片：問");
            Check(!ChipRules.AsksRecipe(false, false, RecipeMode.Off), "Off：不問");
            Check(!ChipRules.AsksRecipe(true, false, RecipeMode.WithProgrammable), "自己的晶片：不問");
            Check(!ChipRules.AsksRecipe(false, true, RecipeMode.WithProgrammable), "可編程晶片本身被賣：不問");
            Check(!ChipRules.AsksRecipe(true, true, RecipeMode.ChipsOnly), "自己的可編程晶片：不問");

            // 記憶字串
            Eq(ChipRules.ParseMemory(null).Count, 0, "記憶 null：空的");
            Eq(ChipRules.ParseMemory("").Count, 0, "記憶空字串：空的");
            Eq(string.Join("|", ChipRules.ParseMemory("chip_widget;chip_gadget")), "chip_widget|chip_gadget", "記憶：分號隔開");
            Eq(string.Join("|", ChipRules.ParseMemory(";chip_widget;;chip_gadget;")), "chip_widget|chip_gadget", "記憶：前後分號與空段跳過");
            Eq(ChipRules.ParseMemory(";;;").Count, 0, "記憶：只有分號時是空的");

            // 實體與記住的配方
            var set = new RecipeSet();
            set.Add("chip_widget", false);
            set.Add("chip_widget", false);
            set.Add("programmable_chip", true, "chip_gadget;;chip_gizmo;", "chip_doohickey");
            set.Add("", false);
            set.Add(null, true, null, null);
            Eq(set.ChipKinds, 2, "實體：同一種只算一次、空的 identifier 不收（晶片與可編程晶片本身）");
            Eq(set.RememberedKinds, 3, "記住的配方：記憶兩個＋選用中的一個");
            Check(set.Has("chip_widget", RecipeMode.ChipsOnly) && set.Has("chip_widget", RecipeMode.WithProgrammable), "實體晶片：兩種模式都有");
            Check(!set.Has("chip_gadget", RecipeMode.ChipsOnly), "只記在可編程晶片裡、只算晶片：沒有");
            Check(set.Has("chip_gadget", RecipeMode.WithProgrammable) && set.Has("chip_gizmo", RecipeMode.WithProgrammable), "記憶裡的配方、含可編程：有");
            Check(set.Has("chip_doohickey", RecipeMode.WithProgrammable) && !set.Has("chip_doohickey", RecipeMode.ChipsOnly), "選用中的配方：含可編程才有");
            Check(!set.Has("chip_whatsit", RecipeMode.WithProgrammable) && !set.Has("chip_whatsit", RecipeMode.ChipsOnly), "店裡沒有的：兩種模式都沒有");
            Check(!set.Has("chip_widget", RecipeMode.Off), "Off：一律沒有");
            Check(!set.Has(null, RecipeMode.WithProgrammable) && !set.Has("", RecipeMode.WithProgrammable), "空的 identifier：沒有");
            var plain = new RecipeSet();
            plain.Add("chip_widget", false, "chip_gadget", "chip_gizmo");
            Check(!plain.Has("chip_gadget", RecipeMode.WithProgrammable) && plain.RememberedKinds == 0, "不是可編程晶片：記憶與選用中的不收");

            // 垃圾桶今晚會清掉的：夾層本身與它底下的不算，其他算
            var junk = new Node("junk");
            var bay = new Node("bay");
            var inBay = new Node("in_bay");
            var deepInBay = new Node("deep_in_bay");
            var box = new Node("box");
            var inBox = new Node("in_box");
            bay.Children.Add(inBay);
            bay.Children.Add(deepInBay);
            box.Children.Add(inBox);
            var underTrash = new List<Node> { junk, bay, inBay, deepInBay, box, inBox, null };
            var trashed = ChipRules.Trashed(underTrash, x => x.Id == "bay", x => x.Children);
            Check(trashed != null && trashed.Count == 3 && trashed.Contains(junk) && trashed.Contains(box) && trashed.Contains(inBox),
                "垃圾桶：一般的物品、箱子與箱子裡的會清掉");
            Check(trashed != null && !trashed.Contains(bay) && !trashed.Contains(inBay) && !trashed.Contains(deepInBay), "垃圾桶：夾層本身與它底下的不清");
            Check(ChipRules.Trashed(new List<Node> { bay, inBay, deepInBay }, x => x.Id == "bay", x => x.Children) == null, "垃圾桶：只有夾層與它底下的時沒有要清的（null）");
            Check(ChipRules.Trashed(new List<Node>(), x => x.Id == "bay", x => x.Children) == null, "垃圾桶：空的時是 null");
            Check(ChipRules.Trashed<Node>(null, x => x.Id == "bay", x => x.Children) == null, "垃圾桶：null 時是 null");
            Check(ChipRules.Trashed(new List<Node> { bay, junk }, x => x.Id == "bay", x => null).Count == 1, "垃圾桶：夾層底下拿到 null 不出錯");
        }

        /// <summary>垃圾桶測試用的假物品（遊戲的 GameItem 離線測試碰不到）。</summary>
        sealed class Node
        {
            internal readonly string Id;
            internal readonly List<Node> Children = new List<Node>();
            internal Node(string id) => Id = id;
        }

        /// <summary>
        /// 設定的順序（讀原始碼查：Settings 碰遊戲的 ModConfig，編不進離線測試；照視窗分頁的寫法）：設定視窗照 Define 的順序排，
        /// 「已有這個配方」排第 4 項（NewMenu 後面、ShowType 前面），用字串型的 Define、選項與預設是 ChipRules 的常數，標籤與說明用 cfg_have、cfg_have_tip。
        /// 比對前先拿掉整行的註解，註解掉的程式不算。
        /// </summary>
        static void SettingsOrderTest()
        {
            var root = FindModRoot();
            Check(root != null, "找得到 mod 的資料夾，裡面有 mod/src/Settings.cs");
            if (root == null) return;
            var src = string.Join("\n", File.ReadAllText(Path.Combine(root, "mod", "src", "Settings.cs")).Replace("\r\n", "\n")
                .Split('\n').Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
            int init = src.IndexOf("internal static void Init()", StringComparison.Ordinal);
            Check(init >= 0, "Settings 有 Init");
            if (init < 0) return;
            int menu = src.IndexOf("cfg.Define(\"NewMenu\",", init, StringComparison.Ordinal);
            int recipe = src.IndexOf("cfg.Define(ChipRules.RecipeCheckEntryName, ChipRules.RecipeCheckDefault,", init, StringComparison.Ordinal);
            int type = src.IndexOf("cfg.Define(\"ShowType\",", init, StringComparison.Ordinal);
            int tooltip = src.IndexOf("cfg.Define(\"ShowTooltip\",", init, StringComparison.Ordinal);
            int printer = src.IndexOf("cfg.Define(\"PrinterTooltip\",", init, StringComparison.Ordinal);
            Check(tooltip >= 0 && printer > tooltip && menu > printer && recipe > menu && type > recipe,
                "Settings.Init：已有這個配方排在第 4 項（NewMenu 後面、ShowType 前面）");
            int end = type > recipe ? type : src.Length;
            var line = recipe >= 0 ? src.Substring(recipe, end - recipe) : "";
            Check(line.Contains("Loc.Get(\"cfg_have\")") && line.Contains("ChipRules.RecipeCheckChoices") && line.Contains("Loc.Get(\"cfg_have_tip\")"),
                "Settings.Init：已有這個配方用 cfg_have、三選一的選項、cfg_have_tip");
            Check(!line.Contains("requiresRestart"), "Settings.Init：已有這個配方不標 requiresRestart，按套用就生效");
        }

        /// <summary>
        /// 已有這個配方的防呆（讀原始碼查：RecipeCheck 與 PrinterChipHelperMod 碰遊戲型別，編不進離線測試）：
        /// 第一段（事件處理函式本身）不引用 GeneralHelper（JIT 失敗丟在遊戲的 SafeInvoke、接不到），自己的物品直接看 IS_OWNED_TAG；
        /// Append 只用 AddLine、不先 NextLine（價值 0 時會多空一行）；垃圾桶只有清潔服務啟用中（IsActive）才扣；
        /// OnEnable／OnDisable 本身不直接碰 ModHook，訂／退訂各放一個 NoInlining 的小方法、try 著叫（事件不見時整個 mod 不會被卸掉）；
        /// 除錯 log 記清潔服務的狀態與扣掉幾個，狀態變了也記。比對前先拿掉整行的註解。
        /// </summary>
        static void RecipeSourceTest()
        {
            var root = FindModRoot();
            Check(root != null, "找得到 mod 的資料夾（已有這個配方的原始碼檢查）");
            if (root == null) return;
            var recipe = ReadCode(Path.Combine(root, "mod", "src", "RecipeCheck.cs"));
            var mod = ReadCode(Path.Combine(root, "mod", "src", "PrinterChipHelperMod.cs"));

            Check(recipe.Contains("const string OwnedTag = \"IS_OWNED_TAG\";"), "RecipeCheck：自己的物品看 IS_OWNED_TAG（常數 OwnedTag）");
            Check(!recipe.Contains("GeneralHelper."), "RecipeCheck：不引用 GeneralHelper（第一段與 Add 都直接看 tag）");
            var first = MethodBody(recipe, "internal static void OnCreateTooltipEarly(");
            Check(first != null && !first.Contains("GeneralHelper.") && first.Contains("item.IsTag(OwnedTag)"),
                "RecipeCheck 第一段：自己的物品用 item.IsTag(OwnedTag)，沒有 GeneralHelper.");
            var add = MethodBody(recipe, "static void Add(RecipeSet set, GameItem item)");
            Check(add != null && add.Contains("item.IsTag(OwnedTag)"), "RecipeCheck.Add：自己的物品用 item.IsTag(OwnedTag)");
            var append = MethodBody(recipe, "static void Append(");
            Check(append != null && !append.Contains("NextLine(") && append.Contains("builder.AddLine("),
                "RecipeCheck.Append：只用 AddLine，不先 NextLine");
            // 還沒有＝亮綠 #8FD16A（色票沒有，數值轉成 ColorPalette）、已有＝色票的 Gray
            Check(recipe.Contains("const RenderHandler.ColorPalette MissingColor = (RenderHandler.ColorPalette)0x8FD16A;"),
                "RecipeCheck：MissingColor 是 #8FD16A");
            Check(append != null && append.Contains("have ? RenderHandler.ColorPalette.Gray : MissingColor") && !append.Contains("EGreen"),
                "RecipeCheck.Append：已有用 Gray、還沒有用 MissingColor（不再用 EGreen）");
            var trashed = MethodBody(recipe, "static HashSet<GameItem> TrashedItems(");
            int janitor = trashed == null ? -1 : trashed.IndexOf("StoreService.GetJanitorialService()", StringComparison.Ordinal);
            int active = trashed == null ? -1 : trashed.IndexOf(".IsActive()", StringComparison.Ordinal);
            int can = trashed == null ? -1 : trashed.IndexOf("entry.trashcan", StringComparison.Ordinal);
            Check(janitor >= 0 && active > janitor && can > active, "RecipeCheck.TrashedItems：先看清潔服務啟用中（IsActive）才找垃圾桶");
            var current = MethodBody(recipe, "static RecipeSet Current()");
            Check(current != null && current.Contains("janitor != _loggedJanitor") && current.Contains("JanitorText(janitor)") && current.Contains("扣掉 {skipped} 個物品"),
                "RecipeCheck 除錯 log：記清潔服務的狀態與扣掉幾個，狀態變了也記");

            var onEnable = MethodBody(mod, "public void OnEnable()");
            Check(onEnable != null && !onEnable.Contains("ModHook.") && onEnable.Contains("HookEarly();") && onEnable.Contains("HookLate();")
                && onEnable.Contains("try") && onEnable.Contains("RecipeCheck.Disabled = true;") && onEnable.Contains("TooltipBasicPatch.Target == null"),
                "OnEnable：不直接碰 ModHook，try 著叫 HookEarly／HookLate，Early 訂不上時關掉已有這個配方，退路照舊看 GetTooltipBasic");
            int early = onEnable == null ? -1 : onEnable.IndexOf("HookEarly();", StringComparison.Ordinal);
            int earlyFlag = onEnable == null ? -1 : onEnable.IndexOf("_earlyHooked = true;", StringComparison.Ordinal);
            int late = onEnable == null ? -1 : onEnable.IndexOf("HookLate();", StringComparison.Ordinal);
            int lateFlag = onEnable == null ? -1 : onEnable.IndexOf("_hooked = true;", StringComparison.Ordinal);
            Check(early >= 0 && earlyFlag > early && late >= 0 && lateFlag > late, "OnEnable：旗標在訂上之後才設");
            var onDisable = MethodBody(mod, "public void OnDisable()");
            Check(onDisable != null && !onDisable.Contains("ModHook.") && onDisable.Contains("UnhookEarly();") && onDisable.Contains("UnhookLate();")
                && onDisable.Contains("try"), "OnDisable：不直接碰 ModHook，try 著叫 UnhookEarly／UnhookLate");
            foreach (var name in new[] { "HookEarly", "UnhookEarly", "HookLate", "UnhookLate" })
                Check(Regex.IsMatch(mod, @"\[MethodImpl\(MethodImplOptions\.NoInlining\)\]\s*static void " + name + @"\(\)"),
                    $"{name}：標 NoInlining");
        }

        /// <summary>讀原始碼，拿掉整行的註解（註解掉的程式不算）。</summary>
        static string ReadCode(string path) =>
            string.Join("\n", File.ReadAllText(path).Replace("\r\n", "\n")
                .Split('\n').Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));

        /// <summary>方法的本體：從簽名往後第一個「{」到對應的「}」（數大括號；字串裡的大括號在這兩個檔都成對）。找不到時回 null。</summary>
        static string MethodBody(string src, string signature)
        {
            int at = src.IndexOf(signature, StringComparison.Ordinal);
            if (at < 0) return null;
            int open = src.IndexOf('{', at);
            if (open < 0) return null;
            int depth = 0;
            for (int i = open; i < src.Length; i++)
            {
                if (src[i] == '{') depth++;
                else if (src[i] == '}' && --depth == 0) return src.Substring(open, i - open + 1);
            }
            return null;
        }

        /// <summary>mod 的根目錄（有 mod/src/Settings.cs 的那層）：從 verify 的輸出資料夾與目前資料夾往上找（私人 repo 與公開 repo 都是這個結構）。</summary>
        static string FindModRoot()
        {
            foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
                    if (File.Exists(Path.Combine(d.FullName, "mod", "src", "Settings.cs"))) return d.FullName;
            return null;
        }

        /// <summary>Loc 的挑法（LocPick，照壓塊提示的測試）：最寬的西文、中文三個條件都成立才用 zh-Hant、Format 照遊戲。</summary>
        static void LocPickTest()
        {
            Func<string, float> len = s => s.Length;
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "abcde", ["de"] = "abcdefgh" }, len), "de", "挑最寬的");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "abcd", ["ru"] = "abcd" }, len), "en", "同寬取 en");
            Check(LocPick.UseZhHant("zh", true, true), "中文、繁中 mod 有跑、有 key：用 zh-Hant");
            Check(!LocPick.UseZhHant("zh", false, true), "繁中 mod 沒跑：不用 zh-Hant");
            Check(!LocPick.UseZhHant("en", true, true), "不是中文：不用");
            Eq(LocPick.Format("Item: {0} x{1}", new object[] { "Widget", "2" }), "Item: Widget x2", "Format 代入");
            Eq(LocPick.Format("a {0", new object[] { "x" }), "a {0", "格式壞了回傳原字串");
        }

        /// <summary>
        /// 語系檔：9 個檔（8 種語言＋手寫繁中）的 key 和 en.csv 一樣；每條的佔位符和 en 一樣、格式字串代得進去；英、簡、繁照定稿；
        /// 法文冒號前是不斷行空白（照遊戲法文）。照遊戲的解析規則讀（# 開頭是註解、第一個逗號分 key 和值、值去掉前後空白）。
        /// </summary>
        static void CsvTest()
        {
            var dir = FindLocalization();
            if (dir == null)
            {
                Check(false, "找不到語系檔（public/Localization 或 Localization，要有 en.csv；從 verify 的輸出資料夾與目前資料夾往上找）");
                return;
            }
            string[] langs = { "en", "zh", "ru", "de", "ja", "fr", "es", "pl", "zh-Hant" };
            var tables = new Dictionary<string, Dictionary<string, string>>();
            foreach (var lang in langs)
            {
                var path = Path.Combine(dir, lang + ".csv");
                if (!File.Exists(path))
                {
                    Check(false, $"{lang}.csv 不存在");
                    continue;
                }
                tables[lang] = ReadCsv(path);
            }
            if (!tables.TryGetValue("en", out var en)) return;
            Eq(en.Count, 45, "en.csv 有 45 個 key");
            // 這兩批新加的 key每個語言都要有
            foreach (var kv in tables)
                foreach (var k in new[] { "sort_label", "sort_name", "sort_work", "cfg_printer", "cfg_printer_tip", "sort_desc", "sort_asc", "sort_az", "sort_za" })
                    Check(kv.Value.ContainsKey(k), $"{kv.Key}.csv 有 {k}");
            // 1.1.0「已有這個配方」的 4 個 key每個語言都要有；說明欄的三個選項在每個語言都照英文原樣寫（遊戲照字面顯示、存進設定檔），
            // 一個選項一行：字面的 \n 有 3 個（遊戲 ModLoader.ParseCsvValue 換成換行；這裡的 ReadCsv 不換）
            foreach (var kv in tables)
            {
                foreach (var k in new[] { "have_yes", "have_no", "cfg_have", "cfg_have_tip" })
                    Check(kv.Value.ContainsKey(k), $"{kv.Key}.csv 有 {k}");
                if (!kv.Value.TryGetValue("cfg_have_tip", out var tip)) continue;
                var parts = tip.Split(new[] { "\\n" }, StringSplitOptions.None);
                Check(parts.Length == 4, $"{kv.Key}.csv 的 cfg_have_tip 有 3 個 \\n（說明＋三個選項各一行）");
                if (parts.Length == 4)
                {
                    Check(parts[1].StartsWith("Off", StringComparison.Ordinal), $"{kv.Key}.csv 的 cfg_have_tip 第 2 行是 Off");
                    Check(parts[2].StartsWith("Chips only", StringComparison.Ordinal), $"{kv.Key}.csv 的 cfg_have_tip 第 3 行是 Chips only");
                    Check(parts[3].StartsWith("+ Programmable", StringComparison.Ordinal), $"{kv.Key}.csv 的 cfg_have_tip 第 4 行是 + Programmable");
                }
            }
            // 方向按鈕的 A–Z、Z–A 用短橫線（U+2013，西文與日文字型都有；不用箭頭：西文字型沒有）；俄文是西里爾字母的 А–Я
            foreach (var kv in tables)
                if (kv.Value.TryGetValue("sort_az", out var az) && kv.Value.TryGetValue("sort_za", out var za))
                {
                    if (kv.Key == "ru") Check(az == "\u0410\u2013\u042F" && za == "\u042F\u2013\u0410", "俄文的 sort_az／sort_za 是西里爾字母 А–Я／Я–А");
                    else Check(az == "A\u2013Z" && za == "Z\u2013A", $"{kv.Key}.csv 的 sort_az／sort_za 是 A–Z／Z–A（短橫線）");
                }
            var placeholder = new Regex(@"\{(\d+)\}");
            foreach (var kv in tables)
            {
                var missing = en.Keys.Except(kv.Value.Keys).ToList();
                var extra = kv.Value.Keys.Except(en.Keys).ToList();
                Check(missing.Count == 0 && extra.Count == 0,
                    $"{kv.Key}.csv 的 key 和 en.csv 一樣（少：{string.Join(",", missing)}；多：{string.Join(",", extra)}）");
                foreach (var v in kv.Value)
                {
                    Check(v.Value.Length > 0, $"{kv.Key}.csv 的 {v.Key} 不是空的");
                    if (!en.TryGetValue(v.Key, out var ev)) continue;
                    var want = placeholder.Matches(ev).Select(m => m.Value).Distinct().OrderBy(s => s).ToList();
                    var got = placeholder.Matches(v.Value).Select(m => m.Value).Distinct().OrderBy(s => s).ToList();
                    Check(want.SequenceEqual(got), $"{kv.Key}.csv 的 {v.Key} 佔位符和 en 一樣（en：{string.Join("", want)}；這裡：{string.Join("", got)}）");
                    if (want.Count > 0)
                    {
                        string formatted = LocPick.Format(v.Value, new object[] { "A", "B", "C" });
                        Check(formatted != v.Value && !formatted.Contains("{"), $"{kv.Key}.csv 的 {v.Key} 是合法的格式字串");
                    }
                }
            }
            // 英、簡、繁照定稿，改字串時這裡一起改
            // 遊戲的價格行、槽位名稱用虛構的佔位字（PRICE、SLOT），不放遊戲原文
            Eq(en["product_count"], "Product: {0} x{1}", "英文的產物行");
            Eq(LocPick.Format(en["product_count_boxes"], new object[] { "Widget", "80", "4" }), "Product: Widget x80 (boxes: 4)", "英文的彈藥產物行（個數、盒數）");
            Eq(LocPick.Format(en["price_batch"], new object[] { "PRICE", "2", "120" }), "PRICE (batch x2: 120)", "英文的整批合計");
            // 排列與印表機開關的字串
            Eq(en["sort_label"], "Sort:", "英文的排列標籤");
            Eq(en["sort_name"], "Name", "英文的排列：名稱");
            Eq(en["sort_work"], "Work", "英文的排列：工作量");
            // 方向按鈕的字串
            Eq(en["sort_desc"], "High to low", "英文的方向：高到低");
            Eq(en["sort_asc"], "Low to high", "英文的方向：低到高");
            Eq(en["cfg_printer"], "Product info in 3D printer tooltips", "英文的印表機開關");
            Eq(en["cfg_printer_tip"], "3D Printer tooltips also show what the inserted chip prints, as that printer makes it.", "英文的印表機開關說明");
            Eq(en["cfg_type_tip"], "Show the product's item types, such as [Gun Mod], in chip and 3D printer tooltips and the recipe menu.", "英文的類型開關說明（加上印表機）");
            // 已有這個配方（1.1.0）
            Eq((en["have_yes"], en["have_no"]), ("Already have this recipe", "Don't have this recipe yet"), "英文的已有／還沒有");
            Eq(en["cfg_have"], "Recipe check in chip tooltips", "英文的已有這個配方設定");
            Eq(en["cfg_have_tip"], "A 3D Printer Chip a customer is selling shows whether your store already has its recipe.\\nOff = don't show\\nChips only = only an actual chip counts\\n+ Programmable = a recipe saved on a Programmable 3D Printer Chip also counts",
                "英文的已有這個配方設定說明");
            foreach (var k in new[] { "cfg_type_tip", "cfg_price_tip", "cfg_desc_tip", "cfg_stats_tip" })
                Check(en[k].Contains("in chip and 3D printer tooltips and the recipe menu"), $"英文的 {k} 加上印表機的提示框");
            if (tables.TryGetValue("zh", out var zh))
            {
                Eq(zh["product"], "产物：{0}", "簡中的產物行");
                Eq(zh["sort_label"], "排序：", "簡中的排列標籤（用「排序」）");
                Eq(zh["sort_name"], "名称", "簡中的排列：名稱");
                Eq((zh["sort_desc"], zh["sort_asc"]), ("高到低", "低到高"), "簡中的方向");
                Eq(zh["cfg_printer"], "3D打印机提示框显示产物信息", "簡中的印表機開關");
                Eq(zh["cfg_printer_tip"], "3D打印机的提示框加上插着的芯片打印出来的产物，照那台打印机计算。", "簡中的印表機開關說明");
                Eq(zh["cfg_type_tip"], "在芯片与3D打印机的提示框、配方菜单显示产物的类型，例如 [枪械模组]。", "簡中的類型開關說明（加上印表機）");
                Eq((zh["have_yes"], zh["have_no"]), ("已有这个配方", "还没有这个配方"), "簡中的已有／還沒有");
                Eq(zh["cfg_have"], "芯片提示框显示是否已有配方", "簡中的已有這個配方設定");
                Eq(zh["cfg_have_tip"], "客人卖的3D打印机芯片显示店里是否已有这个配方。\\nOff＝不显示\\nChips only＝只算芯片：店里要有那枚芯片\\n+ Programmable＝含可编程：可编程3D打印机芯片存着的配方也算",
                    "簡中的已有這個配方設定說明");
                foreach (var k in new[] { "cfg_type_tip", "cfg_price_tip", "cfg_desc_tip", "cfg_stats_tip" })
                    Check(zh[k].StartsWith("在芯片与3D打印机的提示框、配方菜单", StringComparison.Ordinal), $"簡中的 {k} 加上印表機的提示框");
                Eq(LocPick.Format(zh["product_count_boxes"], new object[] { "Widget", "15", "1" }), "产物：Widget x15（1 盒）", "簡中的彈藥產物行");
            }
            if (tables.TryGetValue("zh-Hant", out var zt))
            {
                Eq(zt["product_count"], "產物：{0} x{1}", "繁中的產物行");
                Eq(zt["sort_label"], "排列：", "繁中的排列標籤");
                Eq(zt["sort_name"], "名稱", "繁中的排列：名稱");
                Eq(zt["sort_work"], "工作量", "繁中的排列：工作量");
                Eq((zt["sort_desc"], zt["sort_asc"]), ("高到低", "低到高"), "繁中的方向");
                Eq(zt["cfg_printer"], "3D印表機提示框顯示產物資訊", "繁中的印表機開關");
                Eq(zt["cfg_printer_tip"], "3D印表機的提示框加上插著的晶片印出來的產物，照那台印表機計算。", "繁中的印表機開關說明");
                Eq(zt["cfg_type_tip"], "在晶片與3D印表機的提示框、配方選單顯示產物的類型，例如 [槍械模組]。", "繁中的類型開關說明");
                Eq((zt["have_yes"], zt["have_no"]), ("已有這個配方", "還沒有這個配方"), "繁中的已有／還沒有");
                Eq(zt["cfg_have"], "晶片提示框顯示是否已有配方", "繁中的已有這個配方設定");
                Eq(zt["cfg_have_tip"], "客人賣的3D印表機晶片顯示店裡是否已有這個配方。\\nOff＝不顯示\\nChips only＝只算晶片：店裡要有那片晶片\\n+ Programmable＝含可編程：可編程3D印表機晶片存著的配方也算",
                    "繁中的已有這個配方設定說明");
                foreach (var k in new[] { "cfg_type_tip", "cfg_price_tip", "cfg_desc_tip", "cfg_stats_tip" })
                    Check(zt[k].StartsWith("在晶片與3D印表機的提示框、配方選單", StringComparison.Ordinal), $"繁中的 {k} 加上印表機的提示框");
                Eq(LocPick.Format(zt["product_count_boxes"], new object[] { "Widget", "80", "4" }), "產物：Widget x80（4 盒）", "繁中的彈藥產物行");
                Eq(LocPick.Format(zt["price_batch"], new object[] { "PRICE", "2", "120" }), "PRICE（整批 x2：120）", "繁中的整批合計");
                Eq(LocPick.Format(zt["cat_count"], new object[] { LocPick.Format(zt["cat_mod"], new object[] { "SLOT" }), 6 }),
                   "配件：SLOT（6）", "繁中的分類");
            }
            if (tables.TryGetValue("fr", out var fr))
                foreach (var k in new[] { "product", "product_count", "product_count_boxes", "condition", "frame_quality", "cat_mod", "sort_label" })
                    Check(fr[k].Contains(" :"), $"法文 {k} 的冒號前是不斷行空白");
        }

        static Dictionary<string, string> ReadCsv(string path)
        {
            var d = new Dictionary<string, string>();
            foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                int comma = line.IndexOf(',');
                if (comma <= 0)
                {
                    Check(false, $"{Path.GetFileName(path)} 有沒有逗號或空 key 的行：{line}");
                    continue;
                }
                var key = line.Substring(0, comma).Trim();
                Check(!d.ContainsKey(key), $"{Path.GetFileName(path)} 的 {key} 重複");
                d[key] = line.Substring(comma + 1).Trim();
            }
            return d;
        }

        /// <summary>
        /// 語系檔的資料夾（照壓塊提示）：從 verify 的輸出資料夾與目前資料夾往上找 mod 的根目錄（有 mod/verify 的那層），
        /// 私人 repo 在 public/Localization，公開 repo 把 public/ 攤平、在 mod 根目錄的 Localization/，兩個都找，以有 en.csv 的為準。
        /// </summary>
        static string FindLocalization()
        {
            foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
                {
                    if (!Directory.Exists(Path.Combine(d.FullName, "mod", "verify"))) continue;
                    foreach (var p in new[] { Path.Combine(d.FullName, "public", "Localization"), Path.Combine(d.FullName, "Localization") })
                        if (File.Exists(Path.Combine(p, "en.csv"))) return p;
                }
            return null;
        }
    }
}
