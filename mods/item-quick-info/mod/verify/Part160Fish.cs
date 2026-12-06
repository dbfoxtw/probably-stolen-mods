using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 1.6.0 第 ② 段：魚的狀態字（嚴重程度的順序與顏色）、⚠ ✓（含客人的、分配器裡的、死魚）、
    /// 資訊框的行（性別＋年齡體重＋HP、魚苗的天數＋HP、狀態那行、沒有第一行時 HP 接在狀態後面、四個開關的組合、HP 的 60%／25% 邊界）、合併到循環水養殖系統與箱子、
    /// 動物頁的 4 個設定與 9 個分頁、說明（en、zh、zh-Hant 的定稿、9 種語言的例子和資訊框一樣）、狀態圖示頁改過的三個說明、♂ ♀ 的字元圖，
    /// 和碰 Unity 那一半的原始碼（TagFloat 的退路、整缸事實一輪一次、常駐那條路不配置）。預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void Part160Fish()
        {
            FishStatusOrder();
            FishIcons();
            FishLines();
            FishSwitches();
            FishMerge();
            FishBoxes();
            AnimalSettings();
            AnimalTips();
            SexArt();
            FishSource();
        }

        /// <summary>沒事的成魚：自己的、在缸裡、吃飽、健康滿、雄性 13 天 480g（羅非魚的數字）。</summary>
        static FishFacts Adult(Action<FishFacts> _ = null) => new FishFacts
        {
            Form = FishForm.Fish, Owned = true, InTank = true, Sex = AnimalSex.Male, Age = 13, WeightGrams = 480,
            Hunger = 700f, MaxHunger = 700f, Health = 100f, MaxHealth = 100f, WasteDamagePercent = 3f, WasteDeathPercent = 8f,
        };

        /// <summary>沒事的一缸：有水箱、水 4000ml、需水 1000ml、廢棄物 0。</summary>
        static TankFacts GoodTank => new TankFacts { HasWaterTank = true, WaterMl = 4000, NeedMl = 1000 };

        static FishFacts With(FishFacts f, Func<FishFacts, FishFacts> change) => change(f);

        /// <summary>狀態字的順序與顏色（照嚴重程度，條件與顏色照遊戲 AddStatusLine）。</summary>
        static void FishStatusOrder()
        {
            var ok = Adult();
            var t = GoodTank;
            Eq(FishRules.StatusOf(ok, t), FishStatus.None, "沒事的成魚：沒有狀態（成熟、僅可養殖不寫）");
            var cases = new (string what, FishFacts f, TankFacts t, FishStatus st, LineColor color)[]
            {
                ("缸裡、宿主今晚缺電", ok, new TankFacts { Suffocates = true, HasWaterTank = true, WaterMl = 4000, NeedMl = 1000 }, FishStatus.Suffocating, LineColor.Red),
                ("放在缸外的成魚", With(ok, f => { f.InTank = false; return f; }), default, FishStatus.Suffocating, LineColor.Red),
                ("放在缸外的魚苗", With(ok, f => { f.InTank = false; f.Form = FishForm.Fry; return f; }), default, FishStatus.Suffocating, LineColor.Red),
                ("放在缸外的魚卵（不窒息、不看水）", With(ok, f => { f.InTank = false; f.Form = FishForm.Roe; return f; }), default, FishStatus.Unfertilized, LineColor.White),
                ("放在缸外、受精的魚卵", With(ok, f => { f.InTank = false; f.Form = FishForm.Roe; f.Fertilized = true; return f; }), default, FishStatus.Fertilized, LineColor.Green),
                ("挨餓", With(ok, f => { f.Starving = true; return f; }), t, FishStatus.Starving, LineColor.Orange),
                ("挨餓也飢餓：挨餓", With(ok, f => { f.Starving = true; f.Hunger = 0f; return f; }), t, FishStatus.Starving, LineColor.Orange),
                ("飢餓（低於 75%）", With(ok, f => { f.Hunger = 524f; return f; }), t, FishStatus.Hungry, LineColor.Orange),
                ("剛好 75% 不算飢餓", With(ok, f => { f.Hunger = 525f; return f; }), t, FishStatus.None, LineColor.White),
                ("魚卵不看飢餓", With(ok, f => { f.Form = FishForm.Roe; f.Hunger = 0f; f.Starving = true; return f; }), t, FishStatus.Unfertilized, LineColor.White),
                ("魚苗看飢餓", With(ok, f => { f.Form = FishForm.Fry; f.Hunger = 0f; return f; }), t, FishStatus.Hungry, LineColor.Orange),
                ("無水（水箱格空的）", ok, new TankFacts { HasWaterTank = false, NeedMl = 1000 }, FishStatus.NoWater, LineColor.Red),
                ("水量低於需水的一半", ok, new TankFacts { HasWaterTank = true, WaterMl = 499, NeedMl = 1000 }, FishStatus.LowWaterSevere, LineColor.Red),
                ("水量剛好一半：黃字那種", ok, new TankFacts { HasWaterTank = true, WaterMl = 500, NeedMl = 1000 }, FishStatus.LowWater, LineColor.Orange),
                ("水量差一點", ok, new TankFacts { HasWaterTank = true, WaterMl = 999, NeedMl = 1000 }, FishStatus.LowWater, LineColor.Orange),
                ("水量剛好", ok, new TankFacts { HasWaterTank = true, WaterMl = 1000, NeedMl = 1000 }, FishStatus.None, LineColor.White),
                ("需水 0（沒有活的）不比", ok, new TankFacts { HasWaterTank = true, WaterMl = 0, NeedMl = 0 }, FishStatus.None, LineColor.White),
                ("水體有毒（到致死門檻）", ok, new TankFacts { HasWaterTank = true, WaterMl = 4000, NeedMl = 1000, WastePercent = 8f }, FishStatus.Toxic, LineColor.Red),
                ("水質受汙染（超過受傷門檻）", ok, new TankFacts { HasWaterTank = true, WaterMl = 4000, NeedMl = 1000, WastePercent = 3.01f }, FishStatus.Polluted, LineColor.Orange),
                ("剛好受傷門檻不算", ok, new TankFacts { HasWaterTank = true, WaterMl = 4000, NeedMl = 1000, WastePercent = 3f }, FishStatus.None, LineColor.White),
                ("陰溝羅非魚不寫有毒", With(ok, f => { f.IgnoresWaste = true; return f; }), new TankFacts { HasWaterTank = true, WaterMl = 4000, NeedMl = 1000, WastePercent = 20f }, FishStatus.None, LineColor.White),
                ("植皮羅非魚門檻減半：4% 有毒", With(ok, f => { f.WasteDamagePercent = 1.5f; f.WasteDeathPercent = 4f; return f; }), new TankFacts { HasWaterTank = true, WaterMl = 4000, NeedMl = 1000, WastePercent = 4f }, FishStatus.Toxic, LineColor.Red),
                ("植皮羅非魚：2% 受汙染", With(ok, f => { f.WasteDamagePercent = 1.5f; f.WasteDeathPercent = 4f; return f; }), new TankFacts { HasWaterTank = true, WaterMl = 4000, NeedMl = 1000, WastePercent = 2f }, FishStatus.Polluted, LineColor.Orange),
                ("缸外不看水", With(ok, f => { f.InTank = false; f.Form = FishForm.Roe; return f; }), new TankFacts { HasWaterTank = false }, FishStatus.Unfertilized, LineColor.White),
                ("懷卵", With(ok, f => { f.Gravid = true; return f; }), t, FishStatus.Gravid, LineColor.Green),
                ("恢復中", With(ok, f => { f.Recovering = true; return f; }), t, FishStatus.Recovering, LineColor.Orange),
                ("懷卵又恢復中：懷卵在前", With(ok, f => { f.Gravid = true; f.Recovering = true; return f; }), t, FishStatus.Gravid, LineColor.Green),
                // 順序（照嚴重程度）：無水 → 水量低於一半 → 有毒 → 窒息中 → 挨餓 → 水量不足（一半以上）→ 受汙染 → 飢餓 → 受精 → 懷卵 → 恢復中
                ("無水排在窒息中前", ok, new TankFacts { Suffocates = true, HasWaterTank = false, NeedMl = 1000 }, FishStatus.NoWater, LineColor.Red),
                ("無水排在挨餓前", With(ok, f => { f.Starving = true; f.Hunger = 0f; return f; }), new TankFacts { HasWaterTank = false, NeedMl = 1000 }, FishStatus.NoWater, LineColor.Red),
                ("無水也飢餓：無水（遊戲寫飢餓）", With(ok, f => { f.Hunger = 0f; return f; }), new TankFacts { HasWaterTank = false }, FishStatus.NoWater, LineColor.Red),
                ("水量低於一半排在窒息中前", ok, new TankFacts { Suffocates = true, HasWaterTank = true, WaterMl = 499, NeedMl = 1000 }, FishStatus.LowWaterSevere, LineColor.Red),
                ("水量低於一半排在挨餓前", With(ok, f => { f.Starving = true; return f; }), new TankFacts { HasWaterTank = true, WaterMl = 100, NeedMl = 1000 }, FishStatus.LowWaterSevere, LineColor.Red),
                ("水量低於一半排在有毒前", ok, new TankFacts { HasWaterTank = true, WaterMl = 100, NeedMl = 1000, WastePercent = 9f }, FishStatus.LowWaterSevere, LineColor.Red),
                ("有毒排在窒息中前", ok, new TankFacts { Suffocates = true, HasWaterTank = true, WaterMl = 4000, NeedMl = 1000, WastePercent = 8f }, FishStatus.Toxic, LineColor.Red),
                ("有毒又飢餓：有毒（遊戲寫飢餓）", With(ok, f => { f.Hunger = 0f; return f; }), new TankFacts { HasWaterTank = true, WaterMl = 4000, NeedMl = 1000, WastePercent = 9f }, FishStatus.Toxic, LineColor.Red),
                ("有毒排在挨餓前", With(ok, f => { f.Starving = true; return f; }), new TankFacts { HasWaterTank = true, WaterMl = 4000, NeedMl = 1000, WastePercent = 9f }, FishStatus.Toxic, LineColor.Red),
                ("有毒排在懷卵前面", With(ok, f => { f.Gravid = true; return f; }), new TankFacts { HasWaterTank = true, WaterMl = 4000, NeedMl = 1000, WastePercent = 10f }, FishStatus.Toxic, LineColor.Red),
                ("陰溝羅非魚的髒水不擋窒息中", With(ok, f => { f.IgnoresWaste = true; return f; }), new TankFacts { Suffocates = true, HasWaterTank = true, WaterMl = 4000, NeedMl = 1000, WastePercent = 50f }, FishStatus.Suffocating, LineColor.Red),
                ("窒息中排在挨餓前", With(ok, f => { f.Starving = true; return f; }), new TankFacts { Suffocates = true, HasWaterTank = true, WaterMl = 4000, NeedMl = 1000 }, FishStatus.Suffocating, LineColor.Red),
                ("窒息中排在水量不足（一半以上）前", ok, new TankFacts { Suffocates = true, HasWaterTank = true, WaterMl = 600, NeedMl = 1000 }, FishStatus.Suffocating, LineColor.Red),
                ("窒息中排在受汙染前", ok, new TankFacts { Suffocates = true, HasWaterTank = true, WaterMl = 4000, NeedMl = 1000, WastePercent = 5f }, FishStatus.Suffocating, LineColor.Red),
                ("缸外的成魚挨餓：窒息中", With(ok, f => { f.InTank = false; f.Starving = true; return f; }), default, FishStatus.Suffocating, LineColor.Red),
                ("挨餓排在水量不足（一半以上）前", With(ok, f => { f.Starving = true; return f; }), new TankFacts { HasWaterTank = true, WaterMl = 600, NeedMl = 1000 }, FishStatus.Starving, LineColor.Orange),
                ("挨餓排在受汙染前", With(ok, f => { f.Starving = true; return f; }), new TankFacts { HasWaterTank = true, WaterMl = 4000, NeedMl = 1000, WastePercent = 5f }, FishStatus.Starving, LineColor.Orange),
                ("水量不足（一半以上）排在受汙染前", ok, new TankFacts { HasWaterTank = true, WaterMl = 600, NeedMl = 1000, WastePercent = 5f }, FishStatus.LowWater, LineColor.Orange),
                ("水量不足（一半以上）排在飢餓前", With(ok, f => { f.Hunger = 0f; return f; }), new TankFacts { HasWaterTank = true, WaterMl = 600, NeedMl = 1000 }, FishStatus.LowWater, LineColor.Orange),
                ("受汙染排在飢餓前", With(ok, f => { f.Hunger = 0f; return f; }), new TankFacts { HasWaterTank = true, WaterMl = 4000, NeedMl = 1000, WastePercent = 5f }, FishStatus.Polluted, LineColor.Orange),
                ("飢餓排在懷卵前", With(ok, f => { f.Hunger = 0f; f.Gravid = true; return f; }), t, FishStatus.Hungry, LineColor.Orange),
                ("魚卵的無水排在受精前面", With(ok, f => { f.Form = FishForm.Roe; f.Fertilized = true; return f; }), new TankFacts { HasWaterTank = false, NeedMl = 100 }, FishStatus.NoWater, LineColor.Red),
                ("缸裡的魚卵：窒息中排在受精前", With(ok, f => { f.Form = FishForm.Roe; f.Fertilized = true; return f; }), new TankFacts { Suffocates = true, HasWaterTank = true, WaterMl = 4000, NeedMl = 1000 }, FishStatus.Suffocating, LineColor.Red),
                ("缸裡的魚卵：受汙染排在受精前", With(ok, f => { f.Form = FishForm.Roe; return f; }), new TankFacts { HasWaterTank = true, WaterMl = 4000, NeedMl = 1000, WastePercent = 5f }, FishStatus.Polluted, LineColor.Orange),
                ("魚苗的水量低於一半排在飢餓前", With(ok, f => { f.Form = FishForm.Fry; f.Hunger = 0f; return f; }), new TankFacts { HasWaterTank = true, WaterMl = 100, NeedMl = 1000 }, FishStatus.LowWaterSevere, LineColor.Red),
                ("死魚什麼都不寫", With(ok, f => { f.Dead = true; f.Starving = true; f.InTank = false; return f; }), default, FishStatus.None, LineColor.White),
                ("魚苗不寫懷卵", With(ok, f => { f.Form = FishForm.Fry; f.Gravid = true; f.Recovering = true; return f; }), t, FishStatus.None, LineColor.White),
            };
            foreach (var (what, f, tank, st, color) in cases)
            {
                Eq(FishRules.StatusOf(f, tank), st, $"{what}：狀態");
                if (st != FishStatus.None) Eq(FishRules.StatusColor(st), color, $"{what}：顏色");
            }
            // key 照遊戲；None 沒有 key；水量不足兩種同一個字
            var keys = new (FishStatus st, string key)[]
            {
                (FishStatus.Suffocating, "aquaculture_status_suffocating"), (FishStatus.Starving, "husbandry_status_starving"), (FishStatus.Hungry, "aquaculture_status_hungry"),
                (FishStatus.NoWater, "aquaculture_status_no_water"), (FishStatus.LowWaterSevere, "aquaculture_status_low_water"), (FishStatus.LowWater, "aquaculture_status_low_water"),
                (FishStatus.Toxic, "aquaculture_status_toxic_water"), (FishStatus.Polluted, "aquaculture_status_polluted_water"), (FishStatus.Fertilized, "aquaculture_status_fertilized"),
                (FishStatus.Unfertilized, "aquaculture_status_unfertilized"), (FishStatus.Gravid, "aquaculture_status_gravid"), (FishStatus.Recovering, "aquaculture_status_recovering"),
            };
            foreach (var (st, key) in keys) Eq(FishRules.StatusKey(st), key, $"{st} 的遊戲 key");
            Eq(FishRules.StatusKey(FishStatus.None), null, "None 沒有 key");
            Eq(keys.Length + 1, Enum.GetValues(typeof(FishStatus)).Length, "每個狀態都有 key（加狀態時這裡跟著加）");
            Eq((int)FishStatus.Recovering, Enum.GetValues(typeof(FishStatus)).Length - 1, "Recovering 是最後一個（FishReader.StatusSlots 照它算快取的大小）");
            Eq(FishRules.StatusColor(FishStatus.Unfertilized), LineColor.White, "未受精白字（Claude 定的 2：遊戲是青色，mod 沒有）");
        }

        /// <summary>⚠ ✓（客人的不畫）。</summary>
        static void FishIcons()
        {
            var ok = Adult();
            var t = GoodTank;
            var suff = new TankFacts { Suffocates = true, HasWaterTank = true, WaterMl = 4000, NeedMl = 1000 };
            var cases = new (string what, FishFacts f, TankFacts t, string icons)[]
            {
                ("沒事", ok, t, "無"),
                ("窒息中（缺電）", ok, suff, "警告"),
                ("缸外的成魚", With(ok, f => { f.InTank = false; return f; }), default, "警告"),
                ("缸外的魚苗（今晚會消失）", With(ok, f => { f.InTank = false; f.Form = FishForm.Fry; return f; }), default, "警告"),
                ("缸外的魚卵：不畫", With(ok, f => { f.InTank = false; f.Form = FishForm.Roe; return f; }), default, "無"),
                ("挨餓", With(ok, f => { f.Starving = true; return f; }), t, "警告"),
                ("飢餓：黃字不畫", With(ok, f => { f.Hunger = 0f; return f; }), t, "無"),
                ("魚卵的挨餓 tag 不算", With(ok, f => { f.Form = FishForm.Roe; f.Starving = true; return f; }), t, "無"),
                ("無水", ok, new TankFacts { HasWaterTank = false, NeedMl = 1000 }, "警告"),
                ("水量低於一半", ok, new TankFacts { HasWaterTank = true, WaterMl = 499, NeedMl = 1000 }, "警告"),
                ("水量剛好一半：不畫", ok, new TankFacts { HasWaterTank = true, WaterMl = 500, NeedMl = 1000 }, "無"),
                ("水體有毒", ok, new TankFacts { HasWaterTank = true, WaterMl = 4000, NeedMl = 1000, WastePercent = 8f }, "警告"),
                ("水質受汙染：不畫", ok, new TankFacts { HasWaterTank = true, WaterMl = 4000, NeedMl = 1000, WastePercent = 5f }, "無"),
                ("陰溝羅非魚的髒水：不畫", With(ok, f => { f.IgnoresWaste = true; return f; }), new TankFacts { HasWaterTank = true, WaterMl = 4000, NeedMl = 1000, WastePercent = 50f }, "無"),
                // HP 照寫出來的百分比（四捨五入、中間值取偶數）比 25
                ("HP 24.4/100（寫 24%）", With(ok, f => { f.Health = 24.4f; return f; }), t, "警告"),
                ("HP 24.5/100（寫 24%，中間值取偶數）", With(ok, f => { f.Health = 24.5f; return f; }), t, "警告"),
                ("HP 24.6/100（寫 25%）：不畫", With(ok, f => { f.Health = 24.6f; return f; }), t, "無"),
                ("HP 剛好 25%：不畫", With(ok, f => { f.Health = 25f; return f; }), t, "無"),
                ("鱘魚 HP 37.5/150（剛好 25%）：不畫", With(ok, f => { f.Health = 37.5f; f.MaxHealth = 150f; return f; }), t, "無"),
                ("鱘魚 HP 36.75/150（24.5%，寫 24%）", With(ok, f => { f.Health = 36.75f; f.MaxHealth = 150f; return f; }), t, "警告"),
                ("鱘魚 HP 36.9/150（24.6%，寫 25%）：不畫", With(ok, f => { f.Health = 36.9f; f.MaxHealth = 150f; return f; }), t, "無"),
                ("HP 29.4/120（24.5% 差一點，寫 24%）", With(ok, f => { f.Health = 29.4f; f.MaxHealth = 120f; return f; }), t, "警告"),
                ("HP 29.52/120（24.6%，寫 25%）：不畫", With(ok, f => { f.Health = 29.52f; f.MaxHealth = 120f; return f; }), t, "無"),
                ("恢復中：只寫橘字", With(ok, f => { f.Recovering = true; f.Health = 80f; return f; }), t, "無"),
                ("懷卵：✓", With(ok, f => { f.Gravid = true; return f; }), t, "完成"),
                ("懷卵又挨餓：⚠＋✓", With(ok, f => { f.Gravid = true; f.Starving = true; return f; }), t, "警告＋完成"),
                // ⚠ 看每個條件，不只寫出來的那個（Claude 定的 8）：飢餓（寫出來的）＋HP 低於 25%、懷卵（寫出來的）＋HP 低於 25%
                ("飢餓又 HP 20%：寫飢餓、照樣 ⚠", With(ok, f => { f.Hunger = 0f; f.Health = 20f; return f; }), t, "警告"),
                ("懷卵又 HP 20%：寫懷卵、⚠＋✓", With(ok, f => { f.Gravid = true; f.Health = 20f; return f; }), t, "警告＋完成"),
                ("水量不足（一半以上）：寫水量不足、不畫", ok, new TankFacts { HasWaterTank = true, WaterMl = 600, NeedMl = 1000 }, "無"),
                ("客人的：不畫", With(ok, f => { f.Owned = false; f.Starving = true; f.Gravid = true; return f; }), suff, "無"),
                ("死魚：不畫", With(ok, f => { f.Dead = true; return f; }), suff, "無"),
                ("分配器裡等著混合：不畫 ⚠", With(ok, f => { f.InTank = false; f.InDispenser = true; f.Starving = true; return f; }), default, "無"),
                ("分配器裡的懷卵鱘魚：✓ 照畫", With(ok, f => { f.InTank = false; f.InDispenser = true; f.Gravid = true; return f; }), default, "完成"),
                ("魚卵沒有 ✓", With(ok, f => { f.Form = FishForm.Roe; f.Gravid = true; return f; }), t, "無"),
            };
            foreach (var (what, f, tank, icons) in cases)
            {
                var st = FishRules.Icons(f, tank);
                Eq(st.ToString(), icons, $"{what}：圖示");
                Check(st.Icon != StatusIcon.Idle && !st.Ready, $"{what}：魚沒有 💤、不算增壓器的就緒");
                // 經非機器的圖示路線（OtherFacts → OtherStatus）結果一樣
                var facts = new OtherFacts { Owned = f.Owned, FishWarning = st.Icon == StatusIcon.Warning, FishDone = st.Done };
                Eq(MachineLogic.OtherStatus(OtherKind.Fish, facts).ToString(), icons, $"{what}：經 OtherStatus");
            }
            Check(MachineLogic.OtherStatus(OtherKind.Fish, new OtherFacts { Owned = false, FishWarning = true, FishDone = true }).IsEmpty, "OtherStatus：客人的魚不畫");
            // 照狀態圖示的三個開關（✓ 跟「顯示完成圖示」，不跟增壓器的開關）
            var both = new ItemStatus(StatusIcon.Warning, true);
            Eq(new IconSettings().Visible(both).ToString(), "警告＋完成", "預設：⚠＋✓");
            Eq(new IconSettings { Warning = false }.Visible(both).ToString(), "完成", "警告圖示關掉：只剩 ✓");
            Eq(new IconSettings { Done = false }.Visible(both).ToString(), "警告", "完成圖示關掉：只剩 ⚠");
            Eq(new IconSettings { TurboReady = false }.Visible(both).ToString(), "警告＋完成", "增壓器就緒圖示關掉：魚的 ✓ 照舊");
            Eq(MachineLogic.OtherKindOf("tilapia"), OtherKind.None, "MachineLogic.OtherKindOf 不認魚（魚由 ItemReader.OtherKindOf 問 FishReader）");
        }

        /// <summary>資訊框的行（HP 在第一行，沒有第一行時接在狀態那行）。</summary>
        static void FishLines()
        {
            var ok = Adult();
            // 有格式標籤但種類不是 Rich 的行（行首 ♂ ♀＋兩種顏色）記成「Male+Rich」
            string Rows(List<Line> lines) => lines == null ? "null" : string.Join(" / ", lines.Select(l => $"{l.Text}[{l.Kind}{(l.RichText && l.Kind != LineKind.Rich ? "+Rich" : "")},{l.Color}]"));
            // 成魚第一行：♂＋年齡體重（字不含符號，符號是 LineKind）
            Eq(Rows(FishRules.Lines(EnL, ok, FishStatus.None, null, All)), "13d 480g[Male,White]", "en 雄魚：♂ 13d 480g");
            Eq(Rows(FishRules.Lines(En, ok, FishStatus.None, null, All)), "13d 480g[Male,White]", "短前綴：年齡一律短寫法");
            Eq(Rows(FishRules.Lines(HansL, ok, FishStatus.None, null, All)), "13天 480g[Male,White]", "簡中：13天 480g");
            Eq(Rows(FishRules.Lines(HantL, With(ok, f => { f.Sex = AnimalSex.Female; return f; }), FishStatus.None, null, All)), "13天 480g[Female,White]", "繁中雌魚：♀ 13天 480g");
            Eq(Rows(FishRules.Lines(EnL, With(ok, f => { f.Sex = AnimalSex.None; return f; }), FishStatus.None, null, All)), "13d 480g[Normal,White]", "沒有性別 tag 的成魚：不畫符號");
            Eq(Rows(FishRules.Lines(EnL, With(ok, f => { f.Age = 0; f.WeightGrams = 150; return f; }), FishStatus.None, null, All)), "0d 150g[Male,White]", "第 0 天的鰻：0d 150g");
            Eq(Rows(FishRules.Lines(EnL, With(ok, f => { f.Age = 1; return f; }), FishStatus.None, null, All)), "1d 480g[Male,White]", "1 天也是短寫法（不分單複數）");
            // HP 在第一行：「♂ 13天 480g HP 45%」，年齡體重白、HP 橘紅，行首照舊畫符號、另外打開格式標籤
            var hungry = With(ok, f => { f.Hunger = 0f; f.Health = 45f; return f; });
            Eq(Rows(FishRules.Lines(EnL, hungry, FishStatus.Hungry, "Hungry", All)),
                "Hungry[Normal,Orange] / <color=#F0F0F0>13d 480g</color> <color=#FFAA50>HP 45%</color>[Male+Rich,White]", "飢餓＋HP 45%：HP 在第一行、狀態自己一行");
            var suff = With(ok, f => { f.Health = 18f; return f; });
            Eq(Rows(FishRules.Lines(HansL, suff, FishStatus.Suffocating, "窒息中", All)),
                "窒息中[Normal,Red] / <color=#F0F0F0>13天 480g</color> <color=#FF6E64>HP 18%</color>[Male+Rich,White]", "簡中：HP 18% 紅、窒息中紅");
            Eq(Rows(FishRules.Lines(EnL, With(ok, f => { f.Health = 59.4f; return f; }), FishStatus.Gravid, "Gravid", All)),
                "Gravid[Normal,Green] / <color=#F0F0F0>13d 480g</color> <color=#FFAA50>HP 59%</color>[Male+Rich,White]", "HP 59%（橘）、懷卵（綠）");
            Eq(Rows(FishRules.Lines(EnL, ok, FishStatus.Starving, "Starving", All)), "Starving[Normal,Orange] / 13d 480g[Male,White]", "只有狀態：一般的行、狀態的顏色");
            Eq(Rows(FishRules.Lines(EnL, With(ok, f => { f.Health = 45f; return f; }), FishStatus.None, null, All)),
                "<color=#F0F0F0>13d 480g</color> <color=#FFAA50>HP 45%</color>[Male+Rich,White]", "只有 HP：接在第一行");
            Eq(Rows(FishRules.Lines(HantL, With(ok, f => { f.Health = 10f; return f; }), FishStatus.None, null, All)),
                "<color=#F0F0F0>13天 480g</color> <color=#FF6E64>HP 10%</color>[Male+Rich,White]", "繁中也寫 HP、低於 25% 紅字");
            Eq(Rows(FishRules.Lines(EnL, ok, FishStatus.Hungry, null, All)), "13d 480g[Male,White]", "狀態字拿不到（null）時不寫狀態");
            var first0 = FishRules.Lines(EnL, With(ok, f => { f.Health = 45f; return f; }), FishStatus.None, null, All)[0];
            Check(first0.Kind == LineKind.Male && first0.RichText && first0.Prefix == null && first0.Short == first0.Text && !first0.Wraps,
                "第一行有 HP：還是 Male（畫符號）、打開格式標籤、沒有前綴、長短一樣、不換行");
            // 只開性別：「♂ HP 45%」一種顏色，是有符號的一般行
            var sexOnly = new Display { AnimalAge = false };
            Eq(Rows(FishRules.Lines(EnL, With(ok, f => { f.Health = 45f; return f; }), FishStatus.None, null, sexOnly)), "HP 45%[Male,Orange]", "只開性別：♂ HP 45%");
            Eq(Rows(FishRules.Lines(EnL, ok, FishStatus.None, null, sexOnly)), "[Male,White]", "只開性別、沒有 HP：只有符號");
            // 沒有第一行（性別、年齡和體重都關）：HP 接在狀態那行的最後（主線定的）
            var noFirst = new Display { AnimalSex = false, AnimalAge = false };
            Eq(Rows(FishRules.Lines(EnL, hungry, FishStatus.Hungry, "Hungry", noFirst)), "<color=#FFAA50>Hungry</color> <color=#FFAA50>HP 45%</color>[Rich,Orange]", "沒有第一行：狀態 HP");
            Eq(Rows(FishRules.Lines(EnL, With(ok, f => { f.Health = 45f; return f; }), FishStatus.None, null, noFirst)), "HP 45%[Normal,Orange]", "沒有第一行、只有 HP：一般的行");
            // HP 的邊界（低於 60% 才寫，低於 25% 紅字；百分比四捨五入、中間值取偶數，照遊戲 Mathf.RoundToInt；比的是寫出來的數字）：只開性別，第一行就是 HP
            var hp = new (float health, float max, string line)[]
            {
                // 上限 100：寫出來的就是遊戲提示框的 (健康/100)
                (60f, 100f, "-"), (59.4f, 100f, "HP 59%[Orange]"), (59.5f, 100f, "-"), (59.6f, 100f, "-"), (58.5f, 100f, "HP 58%[Orange]"),
                (29f, 100f, "HP 29%[Orange]"), (25f, 100f, "HP 25%[Orange]"), (25.5f, 100f, "HP 26%[Orange]"), (24.6f, 100f, "HP 25%[Orange]"), (24.5f, 100f, "HP 24%[Red]"),
                (24.4f, 100f, "HP 24%[Red]"), (44.6f, 100f, "HP 45%[Orange]"), (0f, 100f, "HP 0%[Red]"), (100f, 100f, "-"),
                // 上限 120：59.4%＝71.28、59.5%＝71.4（float 稍大於一半）、59.6%＝71.52、24.5%＝29.4（float 稍小於一半）、24.6%＝29.52
                (71.28f, 120f, "HP 59%[Orange]"), (71.4f, 120f, "-"), (71.52f, 120f, "-"), (29.4f, 120f, "HP 24%[Red]"), (29.52f, 120f, "HP 25%[Orange]"), (71f, 120f, "HP 59%[Orange]"), (72f, 120f, "-"),
                // 上限 150（鱘魚）：59.4%＝89.1、59.5%＝89.25（剛好一半）、59.6%＝89.4、24.5%＝36.75（剛好一半）、24.6%＝36.9、25.5%＝38.25
                (89.1f, 150f, "HP 59%[Orange]"), (89.25f, 150f, "-"), (89.4f, 150f, "-"), (87.75f, 150f, "HP 58%[Orange]"), (36.75f, 150f, "HP 24%[Red]"), (36.9f, 150f, "HP 25%[Orange]"),
                (38.25f, 150f, "HP 26%[Orange]"), (89f, 150f, "HP 59%[Orange]"), (90f, 150f, "-"), (37f, 150f, "HP 25%[Orange]"),
            };
            foreach (var (health, max, line) in hp)
            {
                var lines = FishRules.Lines(EnL, With(ok, f => { f.Health = health; f.MaxHealth = max; return f; }), FishStatus.None, null, sexOnly);
                string got = lines[0].Text.Length > 0 ? $"{lines[0].Text}[{lines[0].Color}]" : "-";
                Eq(got, line, $"HP {health}/{max}");
            }
            foreach (var (h, m, pct) in new[] { (45f, 100f, 45), (45.9f, 100f, 46), (44.6f, 100f, 45), (44.5f, 100f, 44), (45.5f, 100f, 46), (0.5f, 100f, 0), (1.5f, 100f, 2), (99.4f, 100f, 99),
                (99.5f, 100f, 100), (0f, 100f, 0), (-5f, 100f, 0), (150f, 100f, 100), (10f, 0f, 0), (float.NaN, 100f, 0), (float.PositiveInfinity, 100f, 0), (74.99f, 150f, 50), (74.2f, 150f, 49),
                (29f, 100f, 29), (57f, 100f, 57), (58f, 100f, 58), (60f, 100f, 60), (24f, 120f, 20), (37.5f, 150f, 25), (89.99f, 150f, 60), (89.25f, 150f, 60), (87.75f, 150f, 58) })
                Eq(FishRules.HpPercent(h, m), pct, $"HpPercent({h}, {m})");
            Eq(FishRules.HpText(EnL, 45), "HP 45%", "HP 的字");
            Eq(FishRules.HpText(HansL, 45), "HP 45%", "簡中也是 HP");
            // 魚苗：還要幾天長成幼魚（照前綴長短）；沒有性別、「6尾」不寫
            var fry = With(ok, f => { f.Form = FishForm.Fry; f.Sex = AnimalSex.None; f.FryDays = 2; return f; });
            var fryLines = FishRules.Lines(EnL, fry, FishStatus.None, null, All);
            Check(fryLines.Count == 1 && fryLines[0].Text == "2 days" && fryLines[0].Short == "2d" && fryLines[0].Kind == LineKind.Normal && !fryLines[0].RichText, "en 魚苗：2 days（短 2d）");
            fryLines = FishRules.Lines(HantL, fry, FishStatus.None, null, All);
            Check(fryLines.Count == 1 && fryLines[0].Text == "剩2天" && fryLines[0].Short == "2天", "繁中魚苗：剩2天（短 2天）");
            fryLines = FishRules.Lines(HansL, With(fry, f => { f.FryDays = 1; return f; }), FishStatus.None, null, All);
            Check(fryLines[0].Text == "剩1天", "簡中魚苗剩 1 天");
            Eq(FishRules.Lines(EnL, With(fry, f => { f.FryDays = 1; return f; }), FishStatus.None, null, All)[0].Text, "1 day", "en 魚苗 1 day（單數）");
            // 魚苗的 HP 也在第一行：「剩2天 HP 30%」，長短換的時候 HP 那段不變
            var hurtFry = FishRules.Lines(HantL, With(fry, f => { f.Health = 30f; return f; }), FishStatus.Hungry, "飢餓", All);
            Eq(Rows(hurtFry), "飢餓[Normal,Orange] / <color=#F0F0F0>剩2天</color> <color=#FFAA50>HP 30%</color>[Rich,White]", "繁中魚苗：剩2天 HP 30%、飢餓自己一行");
            // 決定 494 起狀態在第一行上面：魚苗的第一行（剩2天 HP）是最後一行
            var fryFirst = hurtFry[hurtFry.Count - 1];
            Eq(fryFirst.Short, "<color=#F0F0F0>2天</color> <color=#FFAA50>HP 30%</color>", "魚苗的短寫法：2天 HP 30%（HP 那段不變）");
            Check(fryFirst.RichText && fryFirst.Prefix == null, "魚苗的第一行有格式標籤、沒有前綴");
            Check(fryFirst.Text != fryFirst.Short, "長前綴：魚苗＋HP 那行長短兩種（剩2天／2天）");
            // 短前綴時（Strings 本來就是短的）：Text 等於 Short，ChooseForm 不會當成有長短兩種的行
            var shortFry = FishRules.Lines(Hant, With(fry, f => { f.Health = 30f; return f; }), FishStatus.None, null, All)[0];
            Check(shortFry.Text == shortFry.Short && shortFry.Text == "<color=#F0F0F0>2天</color> <color=#FFAA50>HP 30%</color>" && shortFry.RichText,
                "短前綴：魚苗＋HP 那行 Text 等於 Short（2天 HP 30%）");
            bool measuredShort = false;
            Eq(Rules.ChooseForm(new List<Line> { shortFry }, 1f, (x, rich) => { measuredShort = true; return 999f; }), LabelForm.Normal, "短前綴的魚苗行：不觸發換短、拆兩行");
            Check(!measuredShort, "短前綴的魚苗行：ChooseForm 不量它（不算有長短兩種）");
            // 放不下時換短：量字時照打開格式標籤量（有長短不同的行，ChooseForm 會量它）
            bool sawRich = false;
            var form = Rules.ChooseForm(new List<Line> { fryFirst }, 5f, (x, rich) => { sawRich |= rich; return Regex.Replace(x, "<[^>]+>", "").Length; });
            Check(sawRich && form == LabelForm.Short, "魚苗的第一行太寬：照打開格式標籤量、換短寫法");
            Eq(string.Join(" / ", Rules.Rows(new List<Line> { fryFirst }, LabelForm.Short).Select(r => r.Text + (r.RichText ? "[rich]" : ""))),
                "<color=#F0F0F0>2天</color> <color=#FFAA50>HP 30%</color>[rich]", "換短以後照舊打開格式標籤");
            // 魚苗關掉年齡和體重：沒有第一行，HP 接在狀態後面
            Eq(Rows(FishRules.Lines(EnL, With(fry, f => { f.Health = 30f; return f; }), FishStatus.Hungry, "Hungry", new Display { AnimalAge = false })),
                "<color=#FFAA50>Hungry</color> <color=#FFAA50>HP 30%</color>[Rich,Orange]", "魚苗關掉年齡和體重：狀態 HP 一行");
            // 魚卵：沒有第一行，狀態寫受精，HP 接在後面
            var roe = With(ok, f => { f.Form = FishForm.Roe; f.Sex = AnimalSex.None; return f; });
            Eq(Rows(FishRules.Lines(HansL, roe, FishStatus.Fertilized, "已受精", All)), "已受精[Normal,Green]", "魚卵：已受精綠字");
            Eq(Rows(FishRules.Lines(EnL, roe, FishStatus.Unfertilized, "Unfertilized", All)), "Unfertilized[Normal,White]", "魚卵：未受精白字");
            Eq(Rows(FishRules.Lines(EnL, With(roe, f => { f.Health = 20f; return f; }), FishStatus.Fertilized, "Fertilized", All)),
                "<color=#AAEBAA>Fertilized</color> <color=#FF6E64>HP 20%</color>[Rich,Green]", "魚卵：沒有第一行，受精＋HP 一行");
            Eq(Rows(FishRules.Lines(EnL, With(roe, f => { f.Health = 20f; return f; }), FishStatus.Fertilized, "Fertilized", new Display { AnimalStatus = false })),
                "HP 20%[Normal,Red]", "魚卵、狀態關掉：只有 HP");
            // 死魚：什麼都不畫
            Eq(FishRules.Lines(EnL, With(ok, f => { f.Dead = true; return f; }), FishStatus.None, null, All), null, "死魚：null（取過名的照舊畫名稱）");
            // 換行、換短：年齡體重那行沒有前綴、長短一樣
            var first = FishRules.Lines(EnL, ok, FishStatus.None, null, All)[0];
            Check(first.Prefix == null && first.Short == first.Text && !first.Wraps, "年齡體重那行：沒有前綴、長短一樣、不換行（不觸發換短、拆兩行）");
            Eq(Rules.ChooseForm(new List<Line> { first }, 1f, s => 999f), LabelForm.Normal, "很窄的物品：年齡體重那行不觸發換短、拆兩行");
            Eq(Rules.ChooseForm(new List<Line> { first0 }, 1f, s => 999f), LabelForm.Normal, "很窄的物品：年齡體重＋HP 那行也不觸發");
            var rows = Rules.Rows(new List<Line> { first, first0 }, LabelForm.Short);
            Eq(rows[0].Kind, LineKind.Male, "Rows 照舊帶著 Male（LabelRenderer 才認得出來要畫符號）");
            Check(rows[1].Kind == LineKind.Male && rows[1].RichText && !rows[0].RichText, "Rows 也帶著打不打開格式標籤（WithText）");
            Check(rows[1].Piece("x").RichText && !rows[0].Piece("x").RichText, "換行的一段（Piece）也帶著");
            // 顏色的 16 進位和 LabelRenderer 的 Color32 一樣
            string renderer = File.ReadAllText(Path.Combine(Path.GetFullPath(Path.Combine(SourceDir(), "..", "..")), "mod", "src", "LabelRenderer.cs"));
            foreach (var (name, c) in new[] { ("White", LineColor.White), ("Red", LineColor.Red), ("Orange", LineColor.Orange), ("Green", LineColor.Green) })
            {
                var m = Regex.Match(renderer, $@"static readonly Color32 {name} = new Color32\((\d+), (\d+), (\d+), 255\);");
                Check(m.Success, $"LabelRenderer 有 {name}");
                if (m.Success)
                    Eq(FishRules.Hex(c), $"{int.Parse(m.Groups[1].Value):X2}{int.Parse(m.Groups[2].Value):X2}{int.Parse(m.Groups[3].Value):X2}", $"{name} 的格式標籤顏色和 LabelRenderer 一樣");
            }
            Eq(FishRules.Colored("x", LineColor.Red), "<color=#FF6E64>x</color>", "一段有顏色的字");
            Eq(((int)LineKind.ModuleBonus, (int)LineKind.Male, (int)LineKind.Female), (3, 4, 5), "LineKind 的 Male、Female 加在最後（排版快取的 Key 用數字）");
            // 組一行的規則（FishRules.Segments）
            Eq(FishRules.Segments(LineKind.Normal, null, LineColor.White, null, LineColor.Red), null, "一段都沒有、沒有符號：沒有那行");
            Eq(Rows(new List<Line> { FishRules.Segments(LineKind.Female, null, LineColor.White, null, LineColor.Red).Value }), "[Female,White]", "一段都沒有、有符號：只有符號");
            Eq(Rows(new List<Line> { FishRules.Segments(LineKind.Normal, null, LineColor.White, "b", LineColor.Red).Value }), "b[Normal,Red]", "只有第二段：那段的顏色、一般的行");
            Eq(Rows(new List<Line> { FishRules.Segments(LineKind.Normal, "a", LineColor.Orange, null, LineColor.Red, "c", LineColor.Green).Value }),
                "<color=#FFAA50>a</color> <color=#AAEBAA>c</color>[Rich,Orange]", "第一段和第三段：兩段、行的顏色是第一段的");
            Check(Line.Of("x", LineColor.White, LineKind.Rich).RichText && !Line.Of("x", LineColor.White, LineKind.Male).RichText && !new Line("x").RichText,
                "RichText：Rich 一定有、其他預設沒有");
            Check(Line.Colored("x", "y", LineColor.White, LineKind.Normal).Kind == LineKind.Rich && Line.Colored("x", "x", LineColor.White, LineKind.Male).Kind == LineKind.Male,
                "Line.Colored：Normal 當成 Rich，Male／Female 照舊");
        }

        /// <summary>動物頁四個開關的 16 種組合（HP 在第一行，沒有第一行時接在狀態那行；⚠ ✓ 不受影響）。</summary>
        static void FishSwitches()
        {
            var fish = With(Adult(), f => { f.Health = 40f; f.Starving = true; return f; });
            var fry = With(Adult(), f => { f.Form = FishForm.Fry; f.Sex = AnimalSex.None; f.FryDays = 3; f.Health = 40f; return f; });
            var roe = With(Adult(), f => { f.Form = FishForm.Roe; f.Sex = AnimalSex.None; f.Health = 40f; return f; });
            const string Hp = "HP 40%", HpTag = "<color=#FFAA50>HP 40%</color>";
            for (int mask = 0; mask < 16; mask++)
            {
                bool sex = (mask & 1) != 0, age = (mask & 2) != 0, status = (mask & 4) != 0, health = (mask & 8) != 0;
                var d = new Display { AnimalSex = sex, AnimalAge = age, AnimalStatus = status, AnimalHealth = health };
                string what = $"性別{(sex ? "開" : "關")}、年齡{(age ? "開" : "關")}、狀態{(status ? "開" : "關")}、健康{(health ? "開" : "關")}";
                // 成魚：狀態那行在上（沒有第一行時 HP 接在後面）、第一行＝符號＋年齡體重＋HP 在下
                var lines = FishRules.Lines(EnL, fish, FishStatus.Starving, "Starving", d);
                bool first = sex || age;
                bool second = status || health && !first;
                Eq(lines.Count, (first ? 1 : 0) + (second ? 1 : 0), $"成魚 {what}：行數");
                if (first)
                {
                    var firstLine = lines[lines.Count - 1];
                    Eq(firstLine.Kind, sex ? LineKind.Male : age && health ? LineKind.Rich : LineKind.Normal, $"成魚 {what}：第一行的種類");
                    string want = age && health ? "<color=#F0F0F0>13d 480g</color> " + HpTag : age ? "13d 480g" : health ? Hp : "";
                    Eq(firstLine.Text, want, $"成魚 {what}：第一行的字（最下面一行）");
                }
                if (second)
                {
                    string want = status && health && !first ? "<color=#FFAA50>Starving</color> " + HpTag : status ? "Starving" : Hp;
                    Eq(lines[0].Text, want, $"成魚 {what}：狀態那行（最上面一行）");
                }
                // 魚苗：第一行＝天數＋HP（跟著年齡和體重；性別開關對魚苗沒作用）
                var fl = FishRules.Lines(EnL, fry, FishStatus.Hungry, "Hungry", d);
                bool fryFirst = age, frySecond = status || health && !age;
                Eq(fl.Count, (fryFirst ? 1 : 0) + (frySecond ? 1 : 0), $"魚苗 {what}：行數（性別開關對魚苗沒作用）");
                if (fryFirst) Eq(fl[fl.Count - 1].Text, health ? "<color=#F0F0F0>3 days</color> " + HpTag : "3 days", $"魚苗 {what}：天數（＋HP，最下面一行）");
                if (frySecond) Eq(fl[0].Text, status && health && !age ? "<color=#FFAA50>Hungry</color> " + HpTag : status ? "Hungry" : Hp, $"魚苗 {what}：狀態那行（最上面一行）");
                // 魚卵：沒有第一行，受精那行＋HP
                var rl = FishRules.Lines(EnL, roe, FishStatus.Fertilized, "Fertilized", d);
                Eq(rl.Count, status || health ? 1 : 0, $"魚卵 {what}：只有一行（受精、HP）");
                if (status || health) Eq(rl[0].Text, status && health ? "<color=#AAEBAA>Fertilized</color> " + HpTag : status ? "Fertilized" : Hp, $"魚卵 {what}：那一行");
                // ⚠ ✓ 不受四個開關影響（FishRules.Icons 不看 Display）
                Eq(FishRules.Icons(fish, GoodTank).ToString(), "警告", $"成魚 {what}：⚠ 照舊");
            }
            var off = Display.AllOff();
            Check(!off.AnimalSex && !off.AnimalAge && !off.AnimalStatus && !off.AnimalHealth, "Display.AllOff：四個都關");
            var on = new Display();
            Check(on.AnimalSex && on.AnimalAge && on.AnimalStatus && on.AnimalHealth, "Display 的預設：四個都開");
        }

        /// <summary>合併到循環水養殖系統（合併）。</summary>
        static void FishMerge()
        {
            var none = default(ItemStatus);
            var idle = new ItemStatus(StatusIcon.Idle, false, true);
            var warn = new ItemStatus(StatusIcon.Warning, false);
            Eq(FishRules.MergeIntoRas(none, 0, 0).ToString(), "無", "缸裡都沒事：照舊");
            Eq(FishRules.MergeIntoRas(none, 1, 0).ToString(), "警告", "一隻 ⚠：養殖系統 ⚠");
            Eq(FishRules.MergeIntoRas(none, 3, 2).ToString(), "警告＋完成", "⚠ 又有懷卵：⚠＋✓");
            Eq(FishRules.MergeIntoRas(none, 0, 1).ToString(), "完成", "只有懷卵：✓");
            Eq(FishRules.MergeIntoRas(idle, 1, 0).ToString(), "警告", "本來 💤（空機器）＋魚 ⚠：⚠（有 ⚠ 就是 ⚠），不帶空機器的記號");
            Check(!FishRules.MergeIntoRas(idle, 1, 0).EmptyIdle, "換成 ⚠ 以後沒有空機器的記號");
            Eq(FishRules.MergeIntoRas(idle, 0, 1).ToString(), "閒置（空機器）＋完成", "💤＋魚 ✓：💤 照舊、加 ✓");
            Eq(FishRules.MergeIntoRas(warn, 0, 0).ToString(), "警告", "養殖系統本身 ⚠（缺電、沒濾材）：照舊");
            Eq(FishRules.MergeIntoRas(warn, 2, 1).ToString(), "警告＋完成", "本身 ⚠＋魚 ⚠ ✓");
            // 照養殖系統本身的判斷（有活魚、有水、電夠：不畫）再合併
            var info = new MachineInfo();
            MachineLogic.Judge(info, MachineKind.Ras, new MachineFacts { RasHasWater = true, RasHasLiveStock = true, Filters = FilterOk() }, true, false, false);
            Eq(info.Status.ToString(), "無", "養殖系統本身沒事");
            Eq(FishRules.MergeIntoRas(info.Status, 1, 0).ToString(), "警告", "缸裡的魚挨餓：養殖系統 ⚠");
            Eq(info.Reason, Reason.None, "魚造成的 ⚠ 不加原因（Claude 定的 4）");
            // 窒息中＝養殖系統今晚缺電（Claude 定的 1）
            foreach (var (runs, water, insufficient, want) in new[] { (true, true, true, true), (true, true, false, false), (false, true, true, false), (true, false, true, false), (false, false, false, false) })
            {
                Eq(MachineLogic.RasSuffocates(runs, water, insufficient), want, $"RasSuffocates(今晚會跑 {runs}、有水 {water}、紅字 {insufficient})");
                var ri = new MachineInfo { Insufficient = insufficient };
                MachineLogic.Judge(ri, MachineKind.Ras, new MachineFacts { RunsTonight = runs, RasHasWater = water, RasHasLiveStock = true }, true, false, false);
                Eq(ri.Reason == Reason.NoPower, want, $"和養殖系統本身的缺電一致（今晚會跑 {runs}、有水 {water}、紅字 {insufficient}）");
            }
        }

        /// <summary>濾材裝好、耐久夠的養殖系統（不讓濾材變成 ⚠）。</summary>
        static FilterInfo FilterOk()
        {
            var f = new FilterInfo();
            f.Add(300, 400);
            return f;
        }

        /// <summary>
        /// 箱子：缸外的魚的 ⚠ 經 AddAnimal 算到箱子的動物那一邊、跟著「在箱子上顯示動物圖示」（不跟機器那個）；
        /// BoxSummary.Equals 含動物的台數。
        /// </summary>
        static void FishBoxes()
        {
            var fishWarn = MachineLogic.OtherStatus(OtherKind.Fish, new OtherFacts { Owned = true, FishWarning = true });
            var fishDone = MachineLogic.OtherStatus(OtherKind.Fish, new OtherFacts { Owned = true, FishDone = true });
            var box = new BoxSummary();
            box.AddAnimal(fishWarn);
            Eq((box.AnimalWarning, box.Animals, box.Warning, box.Others, box.Machines), (1, 1, 0, 0, 0), "背包裡一隻缸外的魚：動物的 ⚠ 1、動物 1 個，機器那一邊都是 0");
            Eq(new IconSettings().ContainerStatus(box).ToString(), "警告", "箱子上的圖示：⚠");
            Eq(new IconSettings { Animals = AnimalIconMode.Off }.ContainerStatus(box).ToString(), "無", "動物那個不顯示：沒有");
            Eq(new IconSettings { Animals = AnimalIconMode.WarningOnly }.ContainerStatus(box).ToString(), "警告", "動物那個只有警告：⚠");
            Eq(new IconSettings { Containers = ContainerIconMode.Off }.ContainerStatus(box).ToString(), "警告", "機器那個不顯示：魚的 ⚠ 照畫");
            Eq(new IconSettings { Warning = false }.ContainerStatus(box).ToString(), "無", "警告圖示關掉：沒有");
            var two = new BoxSummary();
            two.AddAnimal(fishDone);
            two.Add(new ItemStatus(StatusIcon.Idle, false));
            Eq(new IconSettings { Idle = IdleIconMode.All }.ContainerStatus(two).ToString(), "閒置＋完成", "機器 💤＋懷卵的鱘魚 ✓");
            Eq(new IconSettings { Idle = IdleIconMode.All, Containers = ContainerIconMode.WarningAndIdle }.ContainerStatus(two).ToString(), "閒置＋完成",
                "機器那個警告和閒置：機器的 💤 照畫、魚的 ✓ 不跟機器那個");
            Eq(new IconSettings { Idle = IdleIconMode.All, Animals = AnimalIconMode.WarningOnly }.ContainerStatus(two).ToString(), "閒置", "動物那個只有警告：拿掉魚的 ✓");
            Eq(new IconSettings { Idle = IdleIconMode.All, Done = false }.ContainerStatus(two).ToString(), "閒置", "完成圖示關掉：魚的 ✓ 也拿掉（不是增壓器的就緒）");
            var three = new BoxSummary();
            three.Add(new ItemStatus(StatusIcon.Idle, false));
            three.AddAnimal(fishWarn);
            Eq(new IconSettings { Idle = IdleIconMode.All }.ContainerStatus(three).ToString(), "警告", "機器 💤＋魚 ⚠：⚠");
            Eq(new IconSettings { Idle = IdleIconMode.All, Warning = false }.ContainerStatus(three).ToString(), "閒置", "警告圖示關掉：機器 💤＋魚 ⚠ → 💤（兩邊各自先套開關）");
            var a = new BoxSummary();
            a.AddAnimal(fishWarn);
            var b = new BoxSummary();
            b.Add(fishWarn);
            Check(!a.Equals(b), "全店核對：魚（動物那一邊）和機器（Machines）的台數分開比");
            Check(new IconSettings().ShowsAnimals, "預設要查箱子的動物那一邊");
            // 箱子只算今晚會死的魚（主線定）：自己的、活的、不是魚卵、缸外、不在分配器裡 → 只有 ⚠；魚自己身上的照 Icons
            var outside = With(Adult(), f => { f.InTank = false; return f; });
            var boxCases = new (string what, FishFacts f, string box, string self)[]
            {
                ("缸外的成魚（今晚窒息）", outside, "警告", "警告"),
                ("缸外的魚苗（今晚消失）", With(outside, f => { f.Form = FishForm.Fry; f.Sex = AnimalSex.None; return f; }), "警告", "警告"),
                ("缸外懷卵的鱘魚：箱子只有 ⚠、不加 ✓", With(outside, f => { f.Gravid = true; return f; }), "警告", "警告＋完成"),
                ("缸外的魚卵：箱子不算", With(outside, f => { f.Form = FishForm.Roe; f.Sex = AnimalSex.None; return f; }), "無", "無"),
                ("缸外的魚卵 HP 10%：自己畫 ⚠、箱子不算", With(outside, f => { f.Form = FishForm.Roe; f.Sex = AnimalSex.None; f.Health = 10f; return f; }), "無", "警告"),
                ("缸外受精的魚卵 HP 10%：箱子不算", With(outside, f => { f.Form = FishForm.Roe; f.Sex = AnimalSex.None; f.Fertilized = true; f.Health = 10f; return f; }), "無", "警告"),
                ("分配器裡的成魚：箱子不算", With(outside, f => { f.InDispenser = true; return f; }), "無", "無"),
                ("分配器裡懷卵的鱘魚：箱子不算、自己 ✓", With(outside, f => { f.InDispenser = true; f.Gravid = true; return f; }), "無", "完成"),
                ("客人的缸外的魚：箱子不算", With(outside, f => { f.Owned = false; return f; }), "無", "無"),
                ("缸外的死魚：箱子不算", With(outside, f => { f.Dead = true; return f; }), "無", "無"),
                ("缸裡的魚（合併到養殖系統，不走這裡）", With(Adult(), f => { f.Starving = true; return f; }), "無", "警告"),
            };
            foreach (var (what, f, boxIcons, self) in boxCases)
            {
                Eq(FishRules.BoxStatus(f).ToString(), boxIcons, $"{what}：箱子");
                Eq(FishRules.Icons(f, default).ToString(), self, $"{what}：魚自己身上（不變）");
            }
            var gravidBox = new BoxSummary();
            gravidBox.AddAnimal(FishRules.BoxStatus(With(outside, f => { f.Gravid = true; return f; })));
            Eq((gravidBox.AnimalWarning, gravidBox.AnimalDone, gravidBox.Animals), (1, 0, 1), "背包裡缸外懷卵的鱘魚：動物的 ⚠ 1、✓ 0、動物 1 個");
            // 一次性渦輪增壓器的箱子 ✓ 不受影響（照舊經 OtherStatus）
            var turbo = new BoxSummary();
            turbo.AddOther(MachineLogic.OtherStatus(OtherKind.DisposableTurbo, new OtherFacts { Owned = true }));
            Eq(new IconSettings().BoxStatus(turbo).ToString(), "就緒", "一次性渦輪增壓器的箱子 ✓ 照舊");
        }

        /// <summary>動物頁的 4 個設定與 9 個分頁。</summary>
        static void AnimalSettings()
        {
            var defs = new[] { SettingDefs.ShowAnimalSex, SettingDefs.ShowAnimalAge, SettingDefs.ShowAnimalStatus, SettingDefs.ShowAnimalHealth };
            var keys = new[] { "ShowAnimalSex", "ShowAnimalAge", "ShowAnimalStatus", "ShowAnimalHealth" };
            for (int i = 0; i < defs.Length; i++)
            {
                var d = defs[i];
                Check(d.IsToggle && d.Default == 1 && d.Page == SettingPage.Animals && d.Key == keys[i], $"{keys[i]}：開關、預設開、動物頁、key 定了不改");
                if (i > 0) Eq(d.Index, defs[i - 1].Index + 1, $"{keys[i]} 排在 {keys[i - 1]} 後面");
                Check(!SettingDefs.AffectsSnapshot(d), $"{keys[i]} 不影響全店快照");
            }
            Eq(SettingDefs.AnimalContainerIcons.Index, SettingDefs.ShowCassetteHaveOne.Index + 1, "動物頁接在物品頁（1.8.0 起最後是顯示音樂卡帶的「已有」）後面、第一列是在箱子上顯示動物圖示");
            Eq(defs[0].Index, SettingDefs.AnimalContainerIcons.Index + 1, "性別接在在箱子上顯示動物圖示後面");
            Eq(SettingDefs.ShowFeed.Index, defs[3].Index + 1, "顯示飼料接在健康值後面（第 ④ 段，動物頁最後）");
            Eq(SettingDefs.ShowRatDisease.Index, SettingDefs.FeedLineShows.Index + 1, "老鼠頁接在動物頁後面（第 ③ 段，1.8.0 起動物頁最後是飼料那行顯示）");
            Eq(SettingDefs.All.Count(d => d.Page == SettingPage.Animals), 7, "動物頁 7 個（第 ④ 段加顯示飼料、測完在最上面加在箱子上顯示動物圖示，加飼料那行顯示）");
            Eq(SettingDefs.All.Count, 63, "設定共 63 個（第 ③ 段加老鼠頁五個，第 ④ 段加顯示飼料、在箱子上顯示動物圖示，加特殊模組名稱，1.8.0 加水分收集器裝滿才打勾、物品頁四個與飼料那行顯示）");
            Eq(SettingDefs.PageCount, 9, "分頁 9 個（第 ③ 段加老鼠，1.8.0 拿掉特殊）");
            Eq(((int)SettingPage.Items, (int)SettingPage.Animals, (int)SettingPage.Rats), (6, 7, 8),
                "物品 6、動物 7、老鼠 8（1.5.0 存的 7 讀進來是動物頁，主線定的 7）");
            for (int tab = 0; tab <= 8; tab++) Check(SettingDefs.IsValidTab(tab), $"window.tab {tab} 收");
            Check(!SettingDefs.IsValidTab(9) && !SettingDefs.IsValidTab(-1), "window.tab 9（1.7.0 以前的特殊頁，另外由 TryReadTab 換成機器頁）、-1 不收");
            // 讀：沒寫用預設、不記問題；舊 ModConfig 一樣
            var problems = new List<string>();
            var v = SettingValues.Parse(new Dictionary<string, string> { ["ShowUseCount"] = "false" }, problems);
            foreach (var d in defs) Eq(v.Get(d), 1, $"沒寫 {d.Key}：預設開");
            Eq(problems.Count, 0, "沒寫不算問題");
            var notes = new List<string>();
            var old = SettingValues.FromOldConfig(new Dictionary<string, string> { ["ShowUseCount"] = "false", ["ShowAnimalSex"] = "" }, problems, notes);
            foreach (var d in defs) Eq(old.Get(d), 1, $"舊的 ModConfig：{d.Key} 用預設");
            Check(problems.Count == 0 && notes.Count == 0, "舊的 ModConfig：不記問題、不記轉換");
            // 讀寫來回、壞值
            v = SettingValues.Parse(new Dictionary<string, string> { ["ShowAnimalSex"] = "false", ["ShowAnimalAge"] = "False", ["ShowAnimalStatus"] = " true ", ["ShowAnimalHealth"] = "false" }, problems);
            Check(problems.Count == 0 && !v.On(defs[0]) && !v.On(defs[1]) && v.On(defs[2]) && !v.On(defs[3]), "讀得懂開關的值");
            var written = v.Entries().ToDictionary(e => e.key, e => e.kind == SettingKind.Toggle ? (e.value != 0 ? "true" : "false") : e.name);
            var back = SettingValues.Parse(written, problems);
            foreach (var d in defs) Eq(back.Get(d), v.Get(d), $"{d.Key} 寫出讀回一樣");
            problems.Clear();
            var bad = SettingValues.Parse(new Dictionary<string, string> { ["ShowAnimalHealth"] = "maybe" }, problems);
            Check(bad.On(defs[3]) && problems.SequenceEqual(new[] { "ShowAnimalHealth＝maybe" }), "壞值退回預設、記一行");
            // 恢復動物頁
            var r = new SettingValues();
            foreach (var d in defs) r.Set(d, 0);
            r.Set(SettingDefs.ShowWineValue, 0);
            Eq(r.ResetPage(SettingPage.Animals), 4, "恢復動物頁：4 個");
            Check(!r.On(SettingDefs.ShowWineValue) && r.PageIsDefault(SettingPage.Animals) && !r.PageIsDefault(SettingPage.Items), "恢復動物頁不動物品頁");
            // 分頁的字
            foreach (var (lang, tab) in new[] { (Lang.En, "Animals"), (Lang.ZhHans, "动物"), (Lang.ZhHant, "動物") })
            {
                Loc.Use(lang);
                Eq(SettingDefs.PageLabel(SettingPage.Animals), tab, $"{lang} 動物頁的名稱");
            }
            Loc.Use(Lang.En);
        }

        /// <summary>動物頁四個設定與狀態圖示頁三個說明的字。</summary>
        static void AnimalTips()
        {
            var finals = new (string key, string en, string zh, string hant)[]
            {
                ("ui_tab_animals", "Animals", "动物", "動物"),
                ("cfg_animal_sex", "Show animal sex", "显示动物的性别", "顯示動物的性別"),
                ("cfg_animal_sex_tip", "Show whether a fish or rat is male or female, with a blue or pink symbol.", "用蓝色、粉色的符号显示鱼和老鼠是雄性还是雌性。", "用藍色、粉色的符號顯示魚和老鼠是雄性還是雌性。"),
                ("cfg_animal_age", "Show animal age and weight", "显示动物的年龄和体重", "顯示動物的年齡和體重"),
                ("cfg_animal_age_tip", "Show a fish's or rat's age and weight, for example {0}. Fry show how many days until they grow into juveniles.",
                    "显示鱼和老鼠的年龄和体重，例如{0}。鱼苗显示还要几天长成幼鱼。", "顯示魚和老鼠的年齡和體重，例如{0}。魚苗顯示還要幾天長成幼魚。"),
                ("cfg_animal_status", "Show animal status", "显示动物的状态", "顯示動物的狀態"),
                ("cfg_animal_status_tip",
                    "Show the most important status, for example {0} or {1}. Roe show whether they are fertilized, and pregnant rats show how far along they are, for example {2}. Diseased and Prion Disease have their own settings.",
                    "显示最重要的一个状态，例如{0}、{1}。鱼卵显示有没有受精，怀孕的老鼠显示进度，例如{2}。患病、朊病毒病另外设置。",
                    "顯示最重要的一個狀態，例如{0}、{1}。魚卵顯示有沒有受精，懷孕的老鼠顯示進度，例如{2}。生病、朊病毒病另外設定。"),
                ("cfg_animal_health", "Show animal health", "显示动物的健康值", "顯示動物的健康值"),
                ("cfg_animal_health_tip", "Show a fish's or rat's HP when it's below 60%, for example {0}. Red below 25%.",
                    "鱼和老鼠的健康值低于 60% 时显示，例如{0}。低于 25% 时变红。", "魚和老鼠的健康值低於 60% 時顯示，例如{0}。低於 25% 時變紅。"),
                ("info_prefix_hp", "HP", "HP", "HP"),
            };
            string locDir = Loc.LocalizationDir;
            var langs = new[] { "en", "zh", "zh-Hant", "ru", "de", "ja", "fr", "es", "pl" };
            var csvs = langs.ToDictionary(l => l, l => ReadCsv(Path.Combine(locDir, l + ".csv")));
            foreach (var (key, e, z, h) in finals)
            {
                Eq(csvs["en"].TryGetValue(key, out var ve) ? ve : null, e, $"en {key} 的定稿");
                Eq(csvs["zh"].TryGetValue(key, out var vz) ? vz : null, z, $"zh {key} 的定稿");
                Eq(csvs["zh-Hant"].TryGetValue(key, out var vh) ? vh : null, h, $"zh-Hant {key} 的定稿");
                CheckTranslated(csvs, key, e);
            }
            // 狀態圖示頁改過的三個說明：9 種語言都有 key、佔位符照新的英文
            foreach (var l in langs)
            {
                Check(csvs[l].TryGetValue("cfg_warning_icon_tip", out var w) && w.Contains("{0}") && w.Contains("{1}") && !w.Contains("{2}"), $"{l} 警告圖示的說明有 {{0}}、{{1}}");
                Check(csvs[l].TryGetValue("cfg_done_icon_tip", out var dn) && !dn.Contains("{"), $"{l} 完成圖示的說明沒有佔位符");
                Check(csvs[l].TryGetValue("cfg_container_icons_tip", out var c) && c.Split('\n').Length == 5, $"{l} 在箱子上顯示機器圖示：一句說明＋四個選項");
                // 說明框不能放 ♂ ♀（西文字型沒有，會變空白）
                foreach (var (key, _, _, _) in finals)
                    Check(!csvs[l].TryGetValue(key, out var t) || !t.Contains('♂') && !t.Contains('♀'), $"{l} {key} 沒有 ♂ ♀");
            }
            // 決定 366、368：拆成機器、動物兩個以後，機器那個只管機器（逐字在 Part160Split）
            Check(csvs["en"]["cfg_container_icons_tip"].StartsWith("Show status icons on a container (such as a Machine Bay or a backpack) for the machines inside it. When both"),
                "en 在箱子上顯示機器圖示：只講機器");
            // 改過的三個說明在 6 種語言翻好了（第 ⑤ 段）
            foreach (var key in new[] { "cfg_warning_icon_tip", "cfg_done_icon_tip", "cfg_container_icons_tip" })
                CheckTranslated(csvs, key, csvs["en"][key]);

            // 填好的說明（假的遊戲字）：例子和資訊框畫的字一樣、沒有殘留的佔位符、沒有 ♂ ♀
            var oldStatus = Tips.GameStatus;
            try
            {
                Tips.GameStatus = (key, sex) => $"[{key}|{sex}]";
                foreach (var lang in langs)
                {
                    var s = LangStrings.For(lang);
                    Loc.Use(lang);
                    var fish = new FishFacts { Form = FishForm.Fish, Owned = true, InTank = true, Sex = AnimalSex.Male, Age = 13, WeightGrams = 480, Hunger = 1f, MaxHunger = 1f, Health = 45f, MaxHealth = 100f };
                    // 例子各自和資訊框畫的那一段一樣（HP 和年齡體重在同一行：分開開關各取一段）
                    string ageLine = FishRules.Lines(s, fish, FishStatus.None, null, new Display { AnimalHealth = false })[0].Text;
                    string hpLine = FishRules.Lines(s, fish, FishStatus.None, null, new Display { AnimalSex = false, AnimalAge = false })[0].Text;
                    string age = Tips.AnimalAge(s), status = Tips.AnimalStatus(s), health = Tips.AnimalHealth(s), sexTip = SettingDefs.ShowAnimalSex.Tip(s);
                    Check(age.Contains(ageLine) && !age.Contains('{'), $"{lang} 年齡和體重的說明：例子是資訊框的「{ageLine}」");
                    Check(health.Contains(hpLine) && !health.Contains('{'), $"{lang} 健康值的說明：例子是資訊框的「{hpLine}」");
                    Check(status.Contains("[husbandry_status_starving|None]") && status.Contains("[aquaculture_status_suffocating|None]")
                        && status.Contains("[husbandry_status_pregnant|Female] 2/3") && !status.Contains('{'), $"{lang} 狀態的說明：挨餓、窒息中（中性）、懷孕（雌性）2/3");
                    var warning = Tips.WarningIcon(s);
                    Check(warning.Contains(s.NoPower) && warning.Contains("[husbandry_status_starving|None]") && !warning.Contains('{'), $"{lang} 警告圖示的說明：缺電、遊戲的挨餓");
                    foreach (var t in new[] { age, status, health, sexTip, warning })
                        Check(!t.Contains('♂') && !t.Contains('♀'), $"{lang} 說明沒有 ♂ ♀");
                    Eq(SettingDefs.ShowAnimalAge.Tip(s), age, $"{lang} 設定的說明就是 Tips.AnimalAge");
                    Eq(SettingDefs.ShowAnimalStatus.Tip(s), status, $"{lang} 設定的說明就是 Tips.AnimalStatus");
                    Eq(SettingDefs.ShowAnimalHealth.Tip(s), health, $"{lang} 設定的說明就是 Tips.AnimalHealth");
                    foreach (var d in new[] { SettingDefs.ShowAnimalSex, SettingDefs.ShowAnimalAge, SettingDefs.ShowAnimalStatus, SettingDefs.ShowAnimalHealth })
                        Check(!string.IsNullOrWhiteSpace(d.Label()) && !d.Label().StartsWith("cfg_"), $"{lang} {d.Key} 有名稱");
                }
                // 定稿逐字（en、zh、zh-Hant；遊戲的字給各語言的真字）
                Tips.GameStatus = (key, sex) => Loc.Code == Lang.ZhHans
                    ? key == Tips.StarvingKey ? "挨饿" : key == Tips.SuffocatingKey ? "窒息中" : "怀孕"
                    : key == Tips.StarvingKey ? "Starving" : key == Tips.SuffocatingKey ? "Suffocating" : "Pregnant";
                Loc.Use(Lang.En);
                Eq(Tips.AnimalAge(EnL), "Show a fish's or rat's age and weight, for example 13d 480g. Fry show how many days until they grow into juveniles.", "en 年齡和體重的說明");
                Eq(Tips.AnimalStatus(EnL), "Show the most important status, for example Starving or Suffocating. Roe show whether they are fertilized, and pregnant rats show how far along they are, for example Pregnant 2/3. Diseased and Prion Disease have their own settings.", "en 狀態的說明");
                Eq(Tips.AnimalHealth(EnL), "Show a fish's or rat's HP when it's below 60%, for example HP 45%. Red below 25%.", "en 健康值的說明");
                Loc.Use(Lang.ZhHans);
                Eq(Tips.AnimalAge(HansL), "显示鱼和老鼠的年龄和体重，例如13天 480g。鱼苗显示还要几天长成幼鱼。", "zh 年齡和體重的說明");
                Eq(Tips.AnimalStatus(HansL), "显示最重要的一个状态，例如挨饿、窒息中。鱼卵显示有没有受精，怀孕的老鼠显示进度，例如怀孕 2/3。患病、朊病毒病另外设置。", "zh 狀態的說明");
                Eq(Tips.AnimalHealth(HansL), "鱼和老鼠的健康值低于 60% 时显示，例如HP 45%。低于 25% 时变红。", "zh 健康值的說明");
                Loc.Use(Lang.ZhHant);
                Eq(Tips.AnimalAge(HantL), "顯示魚和老鼠的年齡和體重，例如13天 480g。魚苗顯示還要幾天長成幼魚。", "zh-Hant 年齡和體重的說明");
                Eq(Tips.AnimalStatus(HantL), "顯示最重要的一個狀態，例如挨饿、窒息中。魚卵顯示有沒有受精，懷孕的老鼠顯示進度，例如怀孕 2/3。生病、朊病毒病另外設定。",
                    "zh-Hant 狀態的說明（遊戲的字是簡中，繁中 mod 畫的時候轉）");
                Eq(Tips.AnimalHealth(HantL), "魚和老鼠的健康值低於 60% 時顯示，例如HP 45%。低於 25% 時變紅。", "zh-Hant 健康值的說明");
                // 拿不到遊戲的字：用英文
                Loc.Use(Lang.En);
                Tips.GameStatus = null;
                Eq(Tips.AnimalStatus(EnL), "Show the most important status, for example Starving or Suffocating. Roe show whether they are fertilized, and pregnant rats show how far along they are, for example Pregnant 2/3. Diseased and Prion Disease have their own settings.", "沒給遊戲的字：用英文");
                Tips.GameStatus = (key, sex) => throw new InvalidOperationException("測試");
                Check(Tips.AnimalStatus(EnL).Contains("for example Starving or Suffocating") && Tips.WarningIcon(EnL).Contains("for example Starving,"), "取遊戲的字出錯：照樣有說明（英文）");
                Tips.GameStatus = (key, sex) => "";
                Check(Tips.AnimalStatus(EnL).Contains("Pregnant 2/3"), "遊戲給空字串：用英文");
            }
            finally
            {
                Tips.GameStatus = oldStatus;
                Loc.Use(Lang.En);
                LangStrings.For(Lang.En);
            }
        }

        /// <summary>♂ ♀ 的字元圖：大小、字元、顏色、照字級放大。</summary>
        static void SexArt()
        {
            Eq((IconArt.Male.Length, IconArt.Male.All(r => r.Length == 7)), (7, true), "♂ 7×7");
            Eq((IconArt.Female.Length, IconArt.Female.All(r => r.Length == 5)), (7, true), "♀ 5×7");
            foreach (var (name, map, ch) in new[] { ("♂", IconArt.Male, 'm'), ("♀", IconArt.Female, 'f') })
            {
                Check(map.All(r => r.All(c => c == '.' || c == ch)), $"{name} 只用「.」和「{ch}」");
                Check(map.All(r => r.All(c => IconArt.SexChars.IndexOf(c) >= 0)), $"{name} 的字元都在 SexChars 裡");
                Check(map[0].Any(c => c == ch) && map[map.Length - 1].Any(c => c == ch), $"{name} 上下都畫滿（沒有空的列）");
            }
            Eq(IconArt.Palette('m'), ((byte)120, (byte)180, (byte)255, (byte)255), "♂ 藍 (120,180,255)");
            Eq(IconArt.Palette('f'), ((byte)255, (byte)150, (byte)200, (byte)255), "♀ 粉 (255,150,200)");
            Check(!IconArt.Chars.Contains('m') && !IconArt.Chars.Contains('f') && !IconArt.SkinChars.Contains('m') && !IconArt.OnChars.Contains('f'), "m、f 沒和別的字元圖撞");
            foreach (var (size, scale) in new[] { (3.5f, 1), (4.5f, 1), (6f, 1), (8f, 2) })
            {
                Eq(IconArt.SexScale(size), scale, $"字級 {size}：放大 {scale} 倍");
                Eq(IconArt.SexHeight(size), 3.5f * scale, $"字級 {size}：符號高 {3.5f * scale}");
                Eq(IconArt.SexWidth(false, size), 3.5f * scale, $"字級 {size}：♂ 寬 {3.5f * scale}");
                Eq(IconArt.SexWidth(true, size), 2.5f * scale, $"字級 {size}：♀ 寬 {2.5f * scale}");
                Eq(IconArt.SexAdvance(false, size, true), 3.5f * scale + scale, $"字級 {size}：♂＋字，往右讓 {4.5f * scale}");
                Eq(IconArt.SexAdvance(true, size, false), 2.5f * scale, $"字級 {size}：只有 ♀（沒有字）不加間距");
                Check(IconArt.SexHeight(size) <= size * Rules.LineHeightRatio + 0.01f, $"字級 {size}：符號不比一行高");
                // 往下移：置中後的底（行框底到符號底的距離）減掉移的量不小於 0，符號不會伸出那一行的底
                float room = (size * Rules.LineHeightRatio - IconArt.SexHeight(size)) * 0.5f;
                Check(IconArt.SexDrop(size) > 0f && IconArt.SexDrop(size) <= room + 0.0001f, $"字級 {size}：往下移 {IconArt.SexDrop(size)}（最多 {room}），不伸出那一行的底");
            }
            Check(Math.Abs(IconArt.SexDrop(4.5f) - 0.225f) < 0.0001f, "中字往下移 0.225 單位（置中時實機 4K 偏上約 2 像素，移一成又看起來偏下）");
            Check(Math.Abs(IconArt.SexDrop(8f) - 0.4f) < 0.0001f, "特大字往下移 0.4 單位");
            Check(Math.Abs(IconArt.SexDrop(3.5f) - 0.175f) < 0.0001f, "小字往下移 0.175 單位（還沒碰到行框的底）");
            Check(File.ReadAllText(Path.Combine(Path.GetFullPath(Path.Combine(SourceDir(), "..", "..")), "mod", "src", "LabelRenderer.cs")).Contains("- IconArt.SexDrop(fontSize))"),
                "PlaceSex 照 SexDrop 往下移");
        }

        /// <summary>碰 Unity 那一半只讀原始碼查（TagFloat 的退路、整缸事實一輪一次、常駐那條路不配置、合併與全店快照的寫法）。</summary>
        static void FishSource()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Src(string name) => File.ReadAllText(Path.Combine(root, "mod", "src", name));
            string Code(string raw) => Regex.Replace(Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", ""), @"""(?:[^""\\\n]|\\.)*""", @"""""");
            string reader = Src("ItemReader.cs"), readerCode = Code(reader);
            // TagFloat（照 TagInt、TagString）：ReadTagFloat 只在不內聯的 TagFloatCore 裡；退路先看 IsTag，不替物品建 tag
            Eq(Regex.Matches(readerCode, @"\bReadTagFloat\b").Count, 1, "ItemReader 只在一個地方用到 GameItem.ReadTagFloat");
            var core = Regex.Match(readerCode, @"\[MethodImpl\(MethodImplOptions\.NoInlining\)\]\s*static float (\w+)\(GameItem item, string tag\)\s*=>\s*item\.ReadTagFloat\(tag\);");
            Check(core.Success, "ReadTagFloat 放在標了 NoInlining、只做這個呼叫的小方法裡");
            if (core.Success)
            {
                string name = Regex.Escape(core.Groups[1].Value);
                Eq(Regex.Matches(readerCode, $@"\b{name}\b").Count, 2, $"{core.Groups[1].Value} 只有宣告與一個呼叫的地方");
                Check(Regex.IsMatch(readerCode, $@"internal static float TagFloat\(GameItem item, string tag\)\s*\{{\s*if \(!_noReadTagFloat\)\s*\{{\s*try \{{ return {name}\(item, tag\); \}}\s*catch \((System\.)?MissingMethodException\)\s*\{{\s*_noReadTagFloat = true;[^{{}}]*\}}\s*\}}\s*return item\.IsTag\(tag\) \? item\.GetTagReadonly\(tag\)\.GetFloat\(\) : 0f;\s*\}}"),
                    "TagFloat：接 MissingMethodException、記住；退路先看 IsTag（tag 不存在時 GetTagReadonly 會建一個）");
            }
            // FishReader：不叫遊戲會複製 tag 的 public 方法、不用 GetTagReadonly；浮點數經 TagFloat、整數經 TagInt、性別經 TagString
            string fish = Src("FishReader.cs"), fishCode = Code(fish);
            Check(!Regex.IsMatch(fishCode, @"\bGetTagReadonly\b"), "FishReader 不用 GetTagReadonly（每次複製、會建 tag）");
            foreach (var m in new[] { "GetHealth", "GetHunger", "GetWeightGrams", "GetSpecies", "GetStage(item)", "GetHostRAS", "WillSuffocateTonight", "GetTotalWaterNeedMl", "GetWaterMl", "GetWastePercent",
                "IsGravid", "CanGrowEggs", "GetEggGrams", "GetEggTargetGrams", "GetWaterNeedMl", "IsLiveStock", "MachineRAS.HasWater", "MachineRAS.HasLiveStock", "MachineHelper.CanPower" })
                Check(!fishCode.Contains(m.StartsWith("Machine") ? m : "AquacultureHelper." + m), $"FishReader 不叫 {m}（照抄算式）");
            foreach (var tag in new[] { "HungerTag", "HealthTag", "EggTag", "GrownTag" })
                Check(Regex.IsMatch(fishCode, $@"ItemReader\.TagFloat\((item|stock), {tag}\)"), $"FishReader：{tag} 用 TagFloat 讀");
            Check(fishCode.Contains("ItemReader.TagInt(item, AgeTag)") && fishCode.Contains("if (item.IsTag(SexTag)) f.Sex = ItemReader.TagString(item, SexTag) == FemaleValue ? AnimalSex.Female : AnimalSex.Male;"),
                "FishReader：年齡 TagInt、性別先看 IsTag 再 TagString");
            Check(fish.Contains("FishTag = \"FISH_ITEM_TAG\"") && fish.Contains("HealthTag = \"FISH_HEALTH_TAG\"") && fish.Contains("EggTag = \"FISH_EGG_GRAMS_TAG\"") && fish.Contains("GrownTag = \"FISH_KCAL_GROWN_TAG\"")
                && fish.Contains("TankGridTag = \"RAS_TANK_GRID_TAG\", RasTag = \"RAS_TAG\", DispenserTag = \"FEED_DISPENSER_TAG\"") && fish.Contains("FemaleValue = \"FEMALE\""), "FishReader 的 tag 名稱照遊戲的常數");
            Check(fish.Contains("AquacultureHelper.GetWeightForBodyKcal(sp, Mathf.Max(0f, ItemReader.TagFloat(item, GrownTag) - egg * sp.eggKcalPerGram))"), "體重照遊戲 GetWeightGrams 的算法（長進身體的熱量減魚卵）");
            Check(fish.Contains("f.FryDays = Mathf.Max(0, sp.stageStartDays[(int)FishStage.Juvenile] - age);"), "魚苗的天數照遊戲提示框（幼年起始日 − 年齡）");
            // 種類照 identifier 查
            string species = Body(fishCode, "internal static FishSpecies SpeciesOf(");
            Check(species.Contains("_species.TryGetValue(item.identifier, out var species)") && species.Contains("item.IsTag(FishTag) || item.IsTag(GroupTag)") && !species.Contains("FISH_SPECIES_TAG"),
                "種類照 identifier 對 FishSpecies 查（不讀字串 tag）");
            // 整缸的事實一輪一次：先查 ReadContext 的快取，沒有才找宿主、算；缸的物品清單只在算的時候讀
            string tankOf = Body(fishCode, "internal static bool TankOf(");
            int cachedAt = tankOf.IndexOf("ReferenceEquals(ctx.Tanks[i].Grid, grid)", StringComparison.Ordinal), parentAt = tankOf.IndexOf("grid.GetParentItem()", StringComparison.Ordinal);
            Check(cachedAt > 0 && parentAt > cachedAt && tankOf.Contains("Remember(ctx, grid, isTank, tank);"), "TankOf：先查這一輪的快取，沒有才找宿主、算完記下");
            Eq(Regex.Matches(fishCode, @"\bComputeTank\(").Count, 3, "ComputeTank 只在 TankOf、SeedTank 叫（加宣告共 3 處）");
            Eq(Regex.Matches(fishCode, @"\.childItems\b").Count, 0, "缸的物品清單（每次新建）不直接讀：照格子一輪拿一次（ctx.ItemsOf，第 ④ 段審查後）");
            Check(Body(fishCode, "static TankFacts ComputeTank(").Contains("foreach (var stock in ctx.ItemsOf(grid))"), "ComputeTank：缸的物品清單從 ctx.ItemsOf 拿（合併魚與飼料共用）");
            Check(Body(fishCode, "internal static void SeedTank(").Contains("if (ReferenceEquals(ctx.Tanks[i].Grid, grid)) return;"), "SeedTank：這一輪已經有了就不重算");
            // 常駐那條路不配置：Read 本體沒有 new（FishFacts 是值型別）、沒有 lambda；不叫 GetParentItem（每次建 HashSet、Queue、List、lambda），
            // 缸外的成魚照格子快取找分配器（ctx.ParentOf）；位置（缸、分配器）只在 where 時找
            string read = Body(fishCode, "internal static FishFacts Read(");
            Check(Regex.Matches(read, @"\bnew\b").Count == 1 && read.Contains("new FishFacts") && !read.Contains("=>"), "FishReader.Read：沒有配置（只有值型別的 FishFacts）、沒有 lambda");
            Check(!read.Contains("GetParentItem") && read.Contains("if (!f.InTank && f.Form == FishForm.Fish)") && read.Contains("var parent = ctx.ParentOf(inv);"),
                "Read：不叫 GetParentItem，缸外的成魚照格子快取（ctx.ParentOf）找分配器");
            int whereAt = read.IndexOf("if (where && inv != null)", StringComparison.Ordinal);
            Check(whereAt > 0 && read.IndexOf("TankOf(inv, ctx, out tank)", StringComparison.Ordinal) > whereAt && read.IndexOf("ctx.ParentOf(inv)", StringComparison.Ordinal) > whereAt
                && Regex.Matches(read, @"\bTankOf\(").Count == 1 && Regex.Matches(read, @"\bParentOf\(").Count == 1, "Read：缸與分配器只在 where 時找（只要性別、年齡、HP 時不算缸）");
            // 狀態字和圖示都用不到時 where 是 false（只讀魚自己的 tag）；其他叫 Read 的地方（圖示、合併、箱子）都要位置
            Eq(Regex.Matches(Code(Src("ItemReader.cs")) + fishCode + Code(Src("MachineRules.cs")) + Code(Src("StoreScan.cs")), @"FishReader\.Read\(|[^.\w]Read\(item, sp, ctx,").Count, 4,
                "叫 FishReader.Read 的地方：ReadFish、Facts、WithFish、BoxStatus");
            Check(Regex.IsMatch(fishCode, @"FishRules\.BoxStatus\(Read\(item, sp, ctx, true, out _\)\)"), "BoxStatus：要位置（分配器）");
            Check(Regex.IsMatch(Code(Src("MachineRules.cs")), @"FishReader\.Read\(stock, species, ctx, true, out var tank\)"), "WithFish：要位置（缸）");
            // ParentOf：先查這一輪的快取（照格子），沒有才叫遊戲的 GetParentItem、記下（找不到也記）
            string parentOf = Body(readerCode, "internal GameItem ParentOf(GameInventory inv)");
            int pCache = parentOf.IndexOf("ReferenceEquals(_parentInv[i], inv)", StringComparison.Ordinal), pCall = parentOf.IndexOf("inv.GetParentItem()", StringComparison.Ordinal);
            Check(pCache > 0 && pCall > pCache && Regex.Matches(parentOf, @"GetParentItem").Count == 1 && parentOf.Contains("_parentItem[_parentCount++] = parent;"),
                "ReadContext.ParentOf：先查快取、沒有才找、記下");
            Check(read.IndexOf("if (f.Dead) return f;", StringComparison.Ordinal) < read.IndexOf("TagFloat", StringComparison.Ordinal), "Read：死魚判斷完就回去（不讀其他 tag）");
            Check(fish.Contains("internal const int StatusSlots = (int)FishStatus.Recovering + 1;") && !fishCode.Contains("Enum.GetValues"), "狀態字快取的大小照 enum（不用 Enum.GetValues）");
            string statusText = Body(fishCode, "internal static string StatusText(");
            Check(statusText.Contains("if (_status[i] != null) return _status[i];") && statusText.Contains("string word = GameWord(key, sex);")
                && statusText.Contains("if (!string.IsNullOrEmpty(word) && !string.Equals(word, key, System.StringComparison.Ordinal)) _status[i] = word;"),
                "狀態字照語言與性別快取；取到的字等於 key（字串表還沒載入）或空的時候不存");
            Check(Body(fishCode, "internal static string GameWord(").Contains("LocGenderHelper.Resolve(LocHelper.GetLocalizedMechanic(key), gender)"), "狀態字照遊戲 AddStatusLine 的取法（GetLocalizedMechanic＋Resolve）");
            Check(Src("ItemQuickInfoMod.cs").Contains("Tips.GameStatus = FishReader.GameWord;"), "Init：說明的遊戲狀態字由 FishReader 給");
            // ItemReader：魚的分支、常駐那條路、全店快照用同一個判斷
            string body = Body(readerCode, "static List<Line> ReadBody(");
            int fishAt = body.IndexOf("FishReader.SpeciesOf(item) is FishSpecies species", StringComparison.Ordinal), elseAt = body.IndexOf("var other = OtherKindOf(item);", StringComparison.Ordinal);
            Check(fishAt > 0 && elseAt > fishAt && body.Contains("body = ReadFish(item, species, ctx, out status);"), "ReadBody：魚的分支在非機器圖示的 else 前面");
            string readFish = Body(readerCode, "static List<Line> ReadFish(");
            Check(readFish.Contains("if (!lines && !ctx.Icons) return null;") && readFish.Contains("if (ctx.Icons) status = MachineLogic.OtherStatus(OtherKind.Fish, FishReader.Facts(f, tank));")
                && readFish.Contains("string text = d.AnimalStatus ? FishReader.StatusText(st, f.Sex) : null;"), "ReadFish：四個開關都關、不畫圖示時不讀；狀態關著不取字");
            Check(readFish.Contains("var f = FishReader.Read(item, species, ctx, d.AnimalStatus || ctx.Icons, out var tank);")
                && readFish.Contains("var st = d.AnimalStatus ? FishRules.StatusOf(f, tank) : FishStatus.None;"), "ReadFish：狀態字與圖示都用不到時不找位置、不算缸、不判斷狀態");
            Check(Body(readerCode, "internal static OtherKind OtherKindOf(GameItem item)").Contains("if (FishReader.SpeciesOf(item) != null) return OtherKind.Fish;"), "ItemReader.OtherKindOf：魚先問 FishReader");
            Check(Body(readerCode, "internal static OtherFacts Facts(").Contains("return FishReader.Facts(FishReader.Read(item, species, ctx, true, out var tank), tank);"), "Facts：魚讀它自己與那缸");
            Check(reader.Contains("internal TankSlot[] Tanks;") && reader.Contains("internal int TankCount;"), "ReadContext 有這一輪的魚缸快取");
            // MachineRules：合併到養殖系統、窒息中照它自己的判斷
            string rules = Src("MachineRules.cs"), rulesCode = Code(rules);
            Check(rulesCode.Contains("if (icons && kind == MachineKind.Ras && facts.RunsTonight) info.AnimalStatus = WithFish(m, info, ctx);"),
                "Read：要畫圖示、今晚會跑的養殖系統算缸裡的魚（動物的部分另外存）");
            string withFish = Body(rulesCode, "static ItemStatus WithFish(");
            int seedAt = withFish.IndexOf("FishReader.SeedTank(grid, m, ctx, info.Reason == Reason.NoPower);", StringComparison.Ordinal),
                skipAt = withFish.IndexOf("if (ctx.IconSet != null && !ctx.IconSet.ShowsAnimals) return default;", StringComparison.Ordinal);
            Check(seedAt > 0 && skipAt > seedAt && withFish.Contains("FishRules.MergeIntoRas(default, warnings, done)"),
                "WithFish：缸的缺電照這台的原因（先填、不省）、動物那一邊畫不出來時不數魚、回原始的 ⚠ ✓（不併機器的部分）");
            string read2 = Body(rulesCode, "internal static MachineInfo Read(GameItem m, ReadContext ctx)");
            Check(read2.IndexOf("InputsEmpty(kind, m)", StringComparison.Ordinal) < read2.IndexOf("WithFish(", StringComparison.Ordinal), "合併在空機器的判斷之後");
            string suff = Body(rulesCode, "internal static bool RasSuffocates(");
            Check(suff.Contains("ReadPower(ras, battery, info, ctx, null, true);") && suff.Contains("MachineLogic.RasSuffocates(ctx.RunsTonight(ras), hasWater, info.Insufficient)"),
                "RasSuffocates：不管開關都算進早充（forceCharge）、照 Decide＋WithPower 的缺電");
            Check(rulesCode.Contains("var charge = forceCharge || d.MachinePower"), "ReadPower：forceCharge 時照樣建充電表");
            // 全店快照：缸裡的魚跳過（算在養殖系統）；缸外的魚照 FishRules.BoxStatus（只有今晚會死的 ⚠，分配器裡的不算），箱子照格子快取找
            string scan = Code(Src("StoreScan.cs"));
            int inTankAt = scan.IndexOf("if (fish && FishReader.InTank(item)) continue;", StringComparison.Ordinal),
                boxStAt = scan.IndexOf("var st = fish ? FishReader.BoxStatus(item, ctx) : MachineLogic.OtherStatus(kind, ItemReader.Facts(item, kind, ctx));", StringComparison.Ordinal),
                boxAt = scan.LastIndexOf("var box = ctx.ParentOf(item.parentInventory);", StringComparison.Ordinal);
            Check(scan.Contains("bool fish = kind == OtherKind.Fish;") && inTankAt > 0 && boxStAt > inTankAt && boxAt > boxStAt,
                "全店快照：缸裡的魚先跳過（不讀事實）、缸外的魚只算今晚會死的、魚的箱子照格子快取找");
            Check(!scan.Contains("InDispenser") && !Code(Src("MachineLogic.cs")).Contains("InDispenser"), "OtherFacts 沒有 InDispenser 了（分配器在 FishFacts，FishRules.BoxStatus 看）");
            // 設定與畫符號
            string settings = Src("Settings.cs");
            Check(settings.Contains("AnimalSex = On(SettingDefs.ShowAnimalSex),") && settings.Contains("AnimalAge = On(SettingDefs.ShowAnimalAge),")
                && settings.Contains("AnimalStatus = On(SettingDefs.ShowAnimalStatus),") && settings.Contains("AnimalHealth = On(SettingDefs.ShowAnimalHealth),"), "Settings.ReadDisplay 讀動物頁的四個");
            string renderer = Code(Src("LabelRenderer.cs"));
            string setRows = Body(renderer, "static void SetRows(");
            Check(setRows.Contains("sexAdvance = IconArt.SexAdvance(kind == LineKind.Female, size, !string.IsNullOrEmpty(rows[i].Text));") && setRows.Contains("w += sexAdvance;")
                && setRows.Contains("rt.anchoredPosition = new Vector2((center ? pad - 0.5f : pad) + shift, y);") && setRows.Contains("if (sexRow < 0 && box.Sex != null && box.Sex.enabled) box.Sex.enabled = false;"),
                "SetRows：符號的寬算進框寬、字往右讓、沒有那種行時藏符號");
            Check(Body(renderer, "static Sprite SexSprite(").Contains("PixelSprite(IconArt.Female,") && Body(renderer, "static void PlaceSex(").Contains("box.Sex.raycastTarget = false;"),
                "符號用 IconArt 的像素建 Sprite、不接滑鼠");
        }
    }
}
