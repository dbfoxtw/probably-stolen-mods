using System;
using System.Collections.Generic;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 從遊戲讀心智重編程器（1.8.0 第 ② 段，Rev13 的 MindReprogrammerHelper 和 Rev16 逐字一樣）：
    /// 充能、冷卻天數（ItemReader.TagInt，不配置、Rev13 有退路）、
    /// 現在有沒有特性按得下去（遊戲的 GetEditablePerks，照視窗 RebuildList 過濾後再 CanApply）、充能那行的遊戲字（照語言快取）。
    /// 行的組法在 Rules.MindLines，✓ 的判斷在 MachineLogic.OtherStatus（不碰 Unity）。
    /// </summary>
    static class MindReader
    {
        /// <summary>遊戲的 tag（MindReprogrammerHelper.MIND_REPROGRAMMER_TAG、CHARGE_INT、COOLDOWN_DAYS_INT）。</summary>
        const string Tag = "MIND_REPROGRAMMER_TAG", ChargeTag = "MIND_REPROGRAMMER_CHARGE_INT", CooldownTag = "MIND_REPROGRAMMER_COOLDOWN_DAYS_INT";

        /// <summary>遊戲認心智重編程器的 tag（identifier 對了還要有它，別的 mod 同名的物品不算；ItemReader.OtherKindOf）。</summary>
        internal static bool IsMindReprogrammer(GameItem item) => item.IsTag(Tag);

        /// <summary>充能（MIND_REPROGRAMMER_CHARGE_INT；遊戲 GetCharge 走 GetTagReadonly，這裡用 TagInt）。</summary>
        internal static int Charge(GameItem item) => ItemReader.TagInt(item, ChargeTag);

        /// <summary>冷卻還剩幾天（MIND_REPROGRAMMER_COOLDOWN_DAYS_INT；每晚 −1，店裡各區找得到的才減）。</summary>
        internal static int Cooldown(GameItem item) => ItemReader.TagInt(item, CooldownTag);

        /// <summary>
        /// 遊戲 GetEditablePerks 的結果（第一次問到才叫、存起來；換場景時 Reset 丟掉）：遊戲每次叫都從 StartingPerkList.AllPerkDefinitions 新建一整份特性，
        /// 常駐那條路每 0.25 秒對畫面上的心智重編程器都要問。CanApply 只讀特性的 id、種類、衝突清單與點數，都是寫死的定義，存著用不會過期。
        /// </summary>
        static List<StartingPerk> _perks;

        /// <summary>
        /// 現在至少有一個特性的按鈕按得下去：照遊戲的視窗（RebuildList）列出按鈕、判斷能不能按的同一套，有一個按得下去就是
        /// （2026-12-06 審查後改：原本 GetEditablePerks 逐一 CanApply，沒生效的中性特性 careful_scavenger 讓充能 0 的也打勾）。
        /// 每個特性先過 Rules.MindPerkWorthAsking：照視窗跳過沒生效、又不是正面的（沒有那一列）、充能不到點數的直接跳過；過了的再交給遊戲的 CanApply
        /// （冷卻 0、沒有衝突的生效中特性、充能 ≥ 點數）。IsPerkActive 是遊戲的方法（掃 PlayerStore.Instance.startingPerks，不配置）。
        /// 不看遊戲提示框的「就緒」（剛買來充能 0 也是就緒）。冷卻還沒完時 CanApply 一定是 false，先看冷卻就不用叫遊戲的方法。
        /// CanApply、IsPerkActive 要讀 PlayerStore.Instance 的特性，沒有店（主選單）時當作不能用。
        /// 擁有權由呼叫端看（客人的不畫 ✓）。出錯時 LogOnce、當作不能用。
        /// </summary>
        internal static bool Usable(GameItem item)
        {
            if (item == null || Cooldown(item) > 0 || !PlayerStore.HasInstance) return false;
            try
            {
                _perks ??= MindReprogrammerHelper.GetEditablePerks();
                int charge = Charge(item);
                foreach (var perk in _perks)
                    if (perk != null
                        && Rules.MindPerkWorthAsking(StartingPerk.IsPerkActive(perk.id), perk.type == StartingPerk.StartingPerkType.POSITIVE, perk.cost, charge)
                        && MindReprogrammerHelper.CanApply(item, perk)) return true;
            }
            catch (Exception e) { ItemQuickInfoMod.LogOnce("判斷心智重編程器能不能用", e); }
            return false;
        }

        /// <summary>換場景（ItemReader.Reset）：存著的特性清單丟掉（之後第一次問到再向遊戲拿）。</summary>
        internal static void Reset() => _perks = null;

        /// <summary>充能那行的遊戲字串 key（Mechanic 表；Charge: {0}｜充能：{0}…，8 種語言現成）與代進去的記號數字。</summary>
        const string ChargeKey = "mech_mind_reprogrammer_charge";
        const int ChargeSentinel = 12345;
        const string ChargeSentinelText = "12345";

        /// <summary>充能那行記號前、後兩段與建的時候的遊戲語言。</summary>
        static string _before, _after, _code;

        /// <summary>
        /// 充能那行的字（遊戲的「充能：3」）：照 FeedReader.UnitText 的做法向遊戲字串表取（LocHelper.GetLocalizedMechanic，代一個記號數字進去），
        /// 切成記號前後兩段（Rules.MindChargeParts）照語言存起來，之後只接數字。取不到（字串表還沒載入、回的是 key）或出錯時這一次用英文
        /// （Rules.MindChargeFallback）、不存，下一輪再取。中文時繁中 mod 會把畫出來的字轉成繁體。
        /// 「顯示心智重編程器」說明的例子也從這裡拿（ItemQuickInfoMod.Init 交給 Tips.MindCharge）。
        /// </summary>
        internal static string ChargeText(int charge)
        {
            string code = GameState.LocaleCode();
            if (_before != null && string.Equals(code, _code, StringComparison.Ordinal)) return Rules.MindChargeText(_before, _after, charge);
            string formatted = null;
            try { formatted = LocHelper.GetLocalizedMechanic(ChargeKey, ChargeSentinel); }
            catch (Exception e) { ItemQuickInfoMod.LogOnce("取遊戲的充能字", e); }
            if (!Rules.MindChargeParts(formatted, ChargeSentinelText, out var before, out var after))
                return Rules.MindChargeText(Rules.MindChargeFallback, "", charge);
            if (code != null)
            {
                _before = before;
                _after = after;
                _code = code;
            }
            return Rules.MindChargeText(before, after, charge);
        }
    }
}
