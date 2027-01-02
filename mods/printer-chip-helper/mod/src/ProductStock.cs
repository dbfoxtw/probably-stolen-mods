using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace ProbablyStolenPrinterChipHelper
{
    /// <summary>
    /// 店裡已有幾個產物（1.2.0）：晶片與印表機的提示框、新選單的滑鼠提示在產物那行下面寫「店裡已有：N」
    /// （ChipTooltip.BuildSpec 填進 TooltipSpec），新選單照已有數量排時也用這裡（ChipMenu）。
    /// 來源是和「已有這個配方」共用的店裡物品清單（StoreItems，一秒收一次），一種產物（產物的 identifier）在同一份清單裡只數一次：
    /// 結果照清單的版本號存在字典裡，提示框每幀只查字典、不配置。
    /// 數法（ChipRules 的 CountsAsStock、IsOnGun、StockUnits；評估報告「店裡有幾個產物」）：identifier 相符、真的是自己的
    /// （GeneralHelper.IsItemEffectivelyOwned：外面每一層也是自己的，客人的槍上的配件就不算）、瓶子只算空的；
    /// 裝在槍上的配件另外算；彈藥零件算剩幾個，其他算疊了幾個。
    /// 出錯只影響這一行：遊戲拿掉了用到的成員時關掉這一項（記一次警告），其他例外 LogOnce，提示框的其他行與新選單照常。
    /// </summary>
    static class ProductStock
    {
        const string WeaponModTag = "WEAPON_MOD_TAG";
        const string AdvGunTag = "ADV_GUN_TAG";
        const string LiquidContainerTag = "LIQUID_CONTAINER_TAG";
        const string WineContainerTag = "WINE_CONTAINER_TAG";
        const string ReloadComponentTag = "RELOAD_COMPONENT_TAG";

        /// <summary>
        /// 這一項關掉了：遊戲拿掉或改了用到的成員（MissingMemberException、TypeLoadException，JIT 第二段時才發現）。
        /// 之後提示框不寫「店裡已有」、照已有數量排時全部是「—」；其他不受影響。
        /// </summary>
        internal static bool Disabled;

        /// <summary>一種產物數到的結果。Ok＝false 是數的時候出錯（同一份清單不再數，清單重收後再試）。</summary>
        struct Tally
        {
            internal bool Ok;
            internal int Loose, OnGuns;
        }

        /// <summary>產物 id → 數到的結果；只對 _version 那份店裡物品清單有效，版本變了整個清掉。</summary>
        static readonly Dictionary<string, Tally> _counts = new Dictionary<string, Tally>(StringComparer.Ordinal);
        static int _version = -1;

        /// <summary>
        /// 店裡有幾個這種產物：loose＝沒裝在槍上的（提示框的主數字、排列的值），onGuns＝裝在槍上的配件（寫在括號裡）。
        /// 數不出來（不在店鋪畫面、這一項關掉了、出錯）時回 false，呼叫的人不寫那一行。
        /// 這個方法本身不引用遊戲的成員（碰遊戲的都在 StoreItems 與 Count），例外都在這裡接住，不往外丟。
        /// </summary>
        internal static bool TryCount(string productId, out int loose, out int onGuns)
        {
            loose = onGuns = 0;
            if (Disabled || string.IsNullOrEmpty(productId)) return false;
            try
            {
                if (Lookup(productId, out loose, out onGuns)) return true;
            }
            catch (Exception e) when (e is MissingMemberException || e is TypeLoadException)
            {
                try { Disable(e); }
                catch (Exception e2) { PrinterChipHelperMod.LogOnce("關掉「店裡已有」", e2); }
            }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("數店裡有幾個產物", e); }
            loose = onGuns = 0;
            return false;
        }

        static void Disable(Exception e)
        {
            if (Disabled) return;
            Disabled = true;
            PrinterChipHelperMod.Log.Warning($"遊戲可能改了這個 mod 用到的地方（{e.GetType().Name}：{e.Message}），提示框先不寫「店裡已有」；其他照常");
        }

        /// <summary>
        /// 查這一份清單數過的結果，沒數過才數。數之前先記一份「失敗」：數到一半出錯（例外往外丟，由 TryCount 接）時，
        /// 同一份清單不再數，滑鼠停著時不會每幀走一遍清單、每幀丟例外。
        /// </summary>
        static bool Lookup(string productId, out int loose, out int onGuns)
        {
            loose = onGuns = 0;
            var items = StoreItems.Current();
            if (items == null) return false;
            int version = StoreItems.Version;
            if (version != _version)
            {
                _counts.Clear();
                _version = version;
            }
            if (!_counts.TryGetValue(productId, out var t))
            {
                _counts[productId] = default;
                Count(items, productId, out t.Loose, out t.OnGuns);
                t.Ok = true;
                _counts[productId] = t;
            }
            if (!t.Ok) return false;
            loose = t.Loose;
            onGuns = t.OnGuns;
            return true;
        }

        /// <summary>
        /// 走一遍店裡的物品數這種產物（第二段：碰遊戲成員的都在這裡與下面幾個方法；迴圈在 ChipRules.CountStock，離線測）。
        /// NoInlining：遊戲拿掉了用到的成員時，JIT 失敗留在這裡、由 TryCount 接住關掉這一項。
        /// 給的判斷都不捕捉變數（編譯器只建一次委派），同一份清單內每種產物只走一遍。
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Count(List<GameItem> items, string productId, out int loose, out int onGuns) =>
            ChipRules.CountStock(items, productId, x => x.identifier, x => GeneralHelper.IsItemEffectivelyOwned(x), x => Counts(x), x => OnGun(x), x => Units(x),
                out loose, out onGuns);

        /// <summary>瓶子只算空的：有那個 tag 時才叫遊戲的 WaterHelper.IsEmpty、RecyclerHelper.IsEmptyWineBottle。</summary>
        static bool Counts(GameItem item)
        {
            bool liquid = item.IsTag(LiquidContainerTag);
            bool wine = item.IsTag(WineContainerTag);
            return ChipRules.CountsAsStock(liquid, liquid && WaterHelper.IsEmpty(item), wine, wine && RecyclerHelper.IsEmptyWineBottle(item));
        }

        /// <summary>裝在槍上：配件才找外層物品，只看直接的那一層（背包裡的槍上的配件也是裝在槍上）。</summary>
        static bool OnGun(GameItem item)
        {
            if (!item.IsTag(WeaponModTag) || item.parentInventory == null) return false;
            var parent = GraphUtils.FindParentType<GameItem>(item.parentInventory);
            return ChipRules.IsOnGun(true, parent != null && parent.IsTag(AdvGunTag));
        }

        static int Units(GameItem item)
        {
            bool reload = item.IsTag(ReloadComponentTag);
            return ChipRules.StockUnits(reload, reload ? AmmoPressHelper.GetUsesLeft(item) : 0, item.unitCount);
        }
    }
}
