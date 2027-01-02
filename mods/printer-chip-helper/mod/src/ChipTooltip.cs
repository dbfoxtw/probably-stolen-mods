using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace ProbablyStolenPrinterChipHelper
{
    /// <summary>
    /// 提示框要顯示的產物資訊，算好的值。同一組值組出來的字一樣，所以它就是組好的段落的快取鍵：
    /// 每幀算這個 struct（只讀 tag 與快取，不生物品、不組字），和上次的一樣就直接用上次組好的。
    /// </summary>
    struct TooltipSpec : IEquatable<TooltipSpec>
    {
        internal string ProductId, Locale;
        internal int Sections;
        /// <summary>印幾個（彈藥是零件的個數＝用量）。1 個時名稱後面不寫 x1。</summary>
        internal IntRange Count;
        /// <summary>彈藥：會裝成幾盒，寫在產物行的括號裡（ShowBoxes；一個一件的零件不寫）。</summary>
        internal bool ShowBoxes;
        internal IntRange Boxes;
        internal bool HasPrice;
        /// <summary>價格行的預估價值與基礎價值（範圍：近戰的狀態、只印一盒的彈藥的用量）。</summary>
        internal long EstMin, EstMax, BaseMin, BaseMax;
        /// <summary>整批合計（數量不是 1 時才有）。</summary>
        internal bool HasTotal;
        internal long TotalMin, TotalMax;
        /// <summary>完整的槍：照哪個印表機品質算數值；不是槍時 int.MinValue。</summary>
        internal int GunQuality;
        /// <summary>槍框：列印品質（印表機品質＋錠加成）。</summary>
        internal bool HasFrame;
        internal IntRange FrameQuality;
        /// <summary>近戰：狀態範圍（ChipRules.MeleeCondition 的 0～3）。</summary>
        internal bool HasCondition;
        internal IntRange Condition;
        /// <summary>不在印表機裡、而且數值會隨印表機變：加灰字註明寫的是基本值。</summary>
        internal bool Note;
        /// <summary>
        /// 店裡已有幾個（1.2.0）：HasStock＝數得出來（已有數量開著、在店鋪畫面、沒出錯），Stock＝沒裝在槍上的、StockOnGuns＝裝在槍上的配件。
        /// 數字進快取鍵：店裡的數量變了（一秒最多變一次，StoreItems）就換一份組好的字。
        /// </summary>
        internal bool HasStock;
        internal int Stock, StockOnGuns;

        public bool Equals(TooltipSpec o) =>
            ProductId == o.ProductId && Locale == o.Locale && Sections == o.Sections && Count.Equals(o.Count)
            && ShowBoxes == o.ShowBoxes && Boxes.Equals(o.Boxes)
            && HasPrice == o.HasPrice && EstMin == o.EstMin && EstMax == o.EstMax && BaseMin == o.BaseMin && BaseMax == o.BaseMax
            && HasTotal == o.HasTotal && TotalMin == o.TotalMin && TotalMax == o.TotalMax && GunQuality == o.GunQuality
            && HasFrame == o.HasFrame && FrameQuality.Equals(o.FrameQuality) && HasCondition == o.HasCondition
            && Condition.Equals(o.Condition) && Note == o.Note
            && HasStock == o.HasStock && Stock == o.Stock && StockOnGuns == o.StockOnGuns;

        public override bool Equals(object obj) => obj is TooltipSpec o && Equals(o);

        public override int GetHashCode()
        {
            unchecked
            {
                int h = ProductId == null ? 0 : ProductId.GetHashCode();
                h = h * 31 + (Locale == null ? 0 : Locale.GetHashCode());
                h = h * 31 + Sections;
                h = h * 31 + Count.GetHashCode();
                h = h * 31 + EstMin.GetHashCode();
                h = h * 31 + EstMax.GetHashCode();
                h = h * 31 + Boxes.GetHashCode();
                h = h * 31 + BaseMin.GetHashCode();
                h = h * 31 + BaseMax.GetHashCode();
                h = h * 31 + TotalMax.GetHashCode();
                h = h * 31 + GunQuality;
                h = h * 31 + FrameQuality.GetHashCode();
                h = h * 31 + Condition.GetHashCode();
                h = h * 31 + (Note ? 1 : 0);
                h = h * 31 + (HasStock ? 1 : 0);
                h = h * 31 + Stock;
                h = h * 31 + StockOnGuns;
                return h;
            }
        }
    }

    /// <summary>
    /// 選單滑鼠提示的快取鍵：配方晶片 id＋算好的值＋這時遊戲會不會真的用粗體（實作 IEquatable，查字典時不裝箱）。
    /// Bold：組好的字裡第一行晶片名稱與產物行是粗體，遊戲的 Add 只在介面縮放 ＞ 1 時才真的寫粗體（ChipTooltip.BoldActive），
    /// 組字當下就決定了；放進鍵裡，遊戲開著時改介面縮放，下次組選單就換一份。
    /// </summary>
    struct MenuTipKey : IEquatable<MenuTipKey>
    {
        internal string ChipId;
        internal TooltipSpec Spec;
        internal bool Bold;

        public bool Equals(MenuTipKey o) => ChipId == o.ChipId && Bold == o.Bold && Spec.Equals(o.Spec);
        public override bool Equals(object obj) => obj is MenuTipKey o && Equals(o);
        public override int GetHashCode() => unchecked(((ChipId == null ? 0 : ChipId.GetHashCode()) * 397 ^ Spec.GetHashCode()) * 2 + (Bold ? 1 : 0));
    }

    /// <summary>組好的產物資訊：第一行（粗體白字，加進遊戲的 builder 時才決定粗體）與下面的段落。</summary>
    sealed class TooltipEntry
    {
        internal string NameLine;
        internal RichTextBuilder Body;
    }

    /// <summary>
    /// GameItemElement.GetTooltipBasic()（私有，回傳 RichTextBuilder）的 Postfix：產物那段接在提示框最後。
    /// 遊戲在這個方法裡最後才寫物品自己的說明、風味文字、「點兩下打開」等，接在回傳的 builder 最後，產物那段就在這些之後，
    /// 產物的灰字說明不會黏著晶片（或印表機）自己的說明。外面的 GetTooltip／GetTooltipAdvanced 之後才套 tooltipRichTextFunc 與 ModSourceHelper。
    /// 目標用 Prepare＋TargetMethod 找、回傳型別也要對（__result 綁不上的話 PatchAll 丟例外、整個 mod 不能啟用）；找不到時略過這個 patch，
    /// Init 記一次警告、改訂官方事件 OnCreateTooltipLate（舊位置：晶片說明前面），兩條路同時只有一條在加（PrinterChipHelperMod.OnEnable）。
    /// </summary>
    [HarmonyPatch]
    static class TooltipBasicPatch
    {
        internal static MethodInfo Target;

        static MethodInfo Find()
        {
            try
            {
                var m = AccessTools.Method(typeof(GameItemElement), "GetTooltipBasic", Type.EmptyTypes);
                return m != null && !m.IsStatic && m.ReturnType == typeof(RichTextBuilder) ? m : null;
            }
            catch (Exception) { return null; }
        }

        static bool Prepare()
        {
            try { Target = Find(); }
            catch (Exception) { Target = null; }
            return Target != null;
        }

        static MethodBase TargetMethod() => Target ?? Find();

        static void Postfix(GameItem __instance, RichTextBuilder __result) => ChipTooltip.OnTooltipBuilt(__result, __instance);
    }

    /// <summary>
    /// 3D 印表機晶片與 3D 印表機的提示框：在提示框最後（TooltipBasicPatch；目標找不到時退回官方事件
    /// ModHook.OnCreateTooltipLate，晶片說明前面）加產物的名稱與數量、店裡已有幾個（1.2.0，ProductStock）、類型與違禁品等級、價格、槍匠參數、簡短說明。
    /// 印表機的提示框加插著的那張晶片的產物、照那台印表機算。新選單的滑鼠提示也用同一套（MenuTooltip）。
    /// </summary>
    static class ChipTooltip
    {
        internal const string PrinterChipTag = "PRINTER_CHIP_TAG";
        const string PrinterTag = "PRINTER_TAG";
        const string ProgrammableTag = "PROGRAMMABLE_CHIP_TAG";
        /// <summary>組好的段落最多留幾份（每種晶片 × 印表機狀態 × 語言 × 開關的組合，實際遠少於這個數；超過就整個清掉重來）。</summary>
        const int MaxEntries = 512;

        /// <summary>
        /// 提示框這部分關掉了：遊戲拿掉或改了用到的成員（MissingMemberException、TypeLoadException，JIT 第二段時才發現）。
        /// 之後提示框照原版，選單不受影響。
        /// </summary>
        internal static bool Disabled;
        /// <summary>第一段自己的關閉旗標：萬一連讀 Disabled 的類別都載入失敗，靠它停手，不會每幀都丟一次例外。</summary>
        static bool _off;

        static readonly Dictionary<TooltipSpec, TooltipEntry> _entries = new Dictionary<TooltipSpec, TooltipEntry>();
        static TooltipSpec _lastSpec;
        static TooltipEntry _lastEntry;
        /// <summary>選單的滑鼠提示：配方晶片 id＋算好的值 → 組好的 TMP rich text。</summary>
        static readonly Dictionary<MenuTipKey, string> _menuTips = new Dictionary<MenuTipKey, string>();

        internal static void ClearCache()
        {
            _entries.Clear();
            _menuTips.Clear();
            _lastEntry = null;
            _lastSpec = default;
        }

        /// <summary>GetTooltipBasic 的 Postfix（TooltipBasicPatch）：組好的 builder 最後面。</summary>
        internal static void OnTooltipBuilt(RichTextBuilder builder, GameItem item) => Handle(builder, item);

        /// <summary>官方事件（退路：GetTooltipBasic 找不到時才訂，PrinterChipHelperMod.OnEnable）：晶片說明前面。</summary>
        internal static void OnCreateTooltipLate(RichTextBuilder builder, GameItem item) => Handle(builder, item);

        /// <summary>
        /// 第一段（篩選）：遊戲每幀重組提示框（ItemTooltipHandler.OnEventUpdate），每個物品的提示框都會叫這裡，
        /// 所以只做最便宜的判斷：準備好了、這部分沒關掉、是 3D 印表機的晶片（PRINTER_CHIP_TAG）或 3D 印表機（PRINTER_TAG；各一次 tag 字典查詢）、
        /// 那個開關開著；通過了才叫第二段。「晶片提示框」與「3D印表機提示框」兩個開關各自獨立。
        /// 這個方法裡不寫 lambda、不捕捉區域變數（不在每個提示框配置閉包）。例外都接住、記一次，一行都不加，提示框照原版。
        /// </summary>
        static void Handle(RichTextBuilder builder, GameItem item)
        {
            if (!PrinterChipHelperMod.Ready || _off || builder == null || item == null) return;
            try
            {
                if (Disabled) return;
                if (item.IsTag(PrinterChipTag))
                {
                    if (Settings.Tooltip) Append(builder, item);
                }
                else if (item.IsTag(PrinterTag))
                {
                    if (Settings.PrinterTooltip) AppendPrinter(builder, item);
                }
            }
            catch (Exception e) when (e is MissingMemberException || e is TypeLoadException)
            {
                _off = true;
                try { Disable(e); }
                catch (Exception e2) { PrinterChipHelperMod.LogOnce("關掉提示框的部分", e2); }
            }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("在晶片或印表機的提示框加產物資訊", e); }
        }

        internal static void Disable(Exception e)
        {
            if (Disabled) return;
            Disabled = true;
            PrinterChipHelperMod.Log.Warning($"遊戲可能改了這個 mod 用到的地方（{e.GetType().Name}：{e.Message}），晶片與印表機的提示框先不加產物資訊，提示框照原版");
        }

        /// <summary>
        /// 第二段：讀晶片、查快取、加進遊戲的 builder。NoInlining：不讓 JIT 把它併進第一段，用到的遊戲成員不見時的 JIT 失敗才會留在這裡
        /// （只有指著晶片時才會遇到，而且遇到一次就關掉，不會讓每個提示框都丟例外）。
        /// 字全部組好才加：中途出錯時一行都不加。
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Append(RichTextBuilder builder, GameItem chip)
        {
            PrinterChipHelperMod.EnsureDebugFlag();
            // 可編程晶片沒選配方時沒有產物 tag，自然不加（選了配方時 tag 已經複製到它身上，評估報告「可編程3D印表機晶片」）
            if (!ChipFacts.TryRead(chip, out var facts)) return;
            string locale = ProductCache.CheckLocale();
            var product = ProductCache.Product(facts.ProductId);
            if (product == null || !product.Exists) return;
            var ctx = PrinterContext.Read(chip, facts.Melee);
            var spec = BuildSpec(facts, product, ctx, Settings.Sections, locale);
            var entry = Entry(spec, product, chip.identifier);
            AddTo(builder, entry);
        }

        /// <summary>
        /// 第二段（印表機）：找插在晶片格的晶片（PrinterContext.FindChip，照順序看面板、不配置），整段和晶片的提示框一樣，
        /// 數值照這台印表機算（晶片插在這台裡時晶片提示框寫的值；正在印＝這台在工作、而且晶片被鎖住時用開印時記下的值）。
        /// 可編程晶片選配方時把那張晶片的 tag 整份複製到自己身上，所以直接讀插著的那張。沒插晶片、晶片沒有產物（可編程晶片沒選配方）時什麼都不加。
        /// NoInlining 與接例外的方式同 Append。
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AppendPrinter(RichTextBuilder builder, GameItem printer)
        {
            var chip = PrinterContext.FindChip(printer);
            if (chip == null) return;
            PrinterChipHelperMod.EnsureDebugFlag();
            if (!ChipFacts.TryRead(chip, out var facts)) return;
            string locale = ProductCache.CheckLocale();
            var product = ProductCache.Product(facts.ProductId);
            if (product == null || !product.Exists) return;
            var ctx = PrinterContext.ReadFrom(printer, chip, facts.Melee);
            var spec = BuildSpec(facts, product, ctx, Settings.Sections, locale);
            var entry = Entry(spec, product, chip.identifier);
            AddTo(builder, entry);
        }

        /// <summary>
        /// 新選單一列要的值（MenuTooltip 也用）：沒有產物時 false。
        /// ctx：可編程晶片所在的印表機；只有使用中的那個配方能用「正在印」的值（isActive），其他配方開印時記下的值不是它的。
        /// </summary>
        internal static bool MenuSpec(ChipInfo chip, PrinterContext ctx, bool isActive, int sections, string locale, out ProductInfo product, out TooltipSpec spec)
        {
            spec = default;
            product = chip != null && chip.HasProduct ? ProductCache.Product(chip.Facts.ProductId) : null;
            if (product == null || !product.Exists) return false;
            if (!isActive) ctx.Printing = false;
            spec = BuildSpec(chip.Facts, product, ctx, sections, locale);
            return true;
        }

        /// <summary>
        /// 加進遊戲的 builder：先 NextLine（不管前面的行是 Add 還是 AddLine 結尾都剛好換一行），粗體白字的第一行，
        /// 再整段加進去（RichTextBuilder.Add(RichTextBuilder) 只是把片段接上去，不重新組字）。
        /// 整段接上去時遊戲的「待換行」會被段落自己的蓋掉，所以第一行後面先 NextLine 再接。段落以 AddLine 結尾（待換行），
        /// 接在提示框最後時，後面遊戲或別的 mod 再加的行（ModSourceHelper 的「來自哪個 mod」）照常換行；退回官方事件時，接下來遊戲寫晶片的說明也照常換行。
        /// </summary>
        static void AddTo(RichTextBuilder builder, TooltipEntry entry)
        {
            builder.NextLine();
            builder.Add(entry.NameLine, RenderHandler.ColorPalette.White, "", bold: true);
            if (entry.Body.IsEmpty())
            {
                builder.AddLine("");
                return;
            }
            builder.NextLine();
            builder.Add(entry.Body);
        }

        /// <summary>
        /// 算這一刻要顯示的值。printing 的值（錠加成、槍零件數量、彈藥用量）只在 ctx.Printing 時用，
        /// 那時這張晶片就是正在印的那張（PrinterContext 看印表機在工作而且晶片被鎖住）。
        /// 店裡已有幾個（1.2.0）最先填：彈藥在下面另外算、提早回去。已有數量關著時不數，也不為它收集店裡的物品；
        /// 數不出來（不在店鋪畫面、出錯）時 HasStock 是 false，其他照常（ProductStock.TryCount 不丟例外）。
        /// </summary>
        internal static TooltipSpec BuildSpec(ChipFacts f, ProductInfo p, PrinterContext ctx, int sections, string locale)
        {
            var s = new TooltipSpec { ProductId = p.Id, Locale = locale, Sections = sections, GunQuality = int.MinValue };
            if ((sections & Settings.ShowStock) != 0 && ProductStock.TryCount(p.Id, out int stock, out int onGuns))
            {
                s.HasStock = true;
                s.Stock = stock;
                s.StockOnGuns = onGuns;
            }
            IntRange ingot = ctx.Printing ? IntRange.Single(ctx.IngotBonus) : ChipRules.IngotBonusRange(f.UsesIngot);

            // 彈藥另外算（數量寫個數＋盒數、價格照每一盒實際的用量）
            if (f.Reload)
            {
                BuildAmmo(ref s, f, p, ctx);
                return s;
            }

            // 數量：照遊戲 MachinePrinter.FinishPrinting 的分支
            if (f.GunPart)
                s.Count = ctx.Printing ? IntRange.Single(ctx.GunPartCount) : new IntRange(ChipRules.GunPartCountMin, ChipRules.GunPartCountMax);
            else if (f.Melee)
                s.Count = IntRange.Single(f.BaseCount + (ctx.InPrinter ? ctx.BatchModules * MachinePrinter.MELEE_BATCH_OUTPUT_BONUS : 0));
            else
                s.Count = IntRange.Single(f.BaseCount);

            // 隨印表機變的數值：遊戲 HandlePrintedItemQuality 的順序（近戰晶片擲狀態，否則槍框記品質，否則完整的槍乘品質）
            int quality = ctx.InPrinter ? ctx.Quality : 0;
            if (f.Melee)
            {
                s.HasCondition = true;
                s.Condition = ChipRules.MeleeConditionRange(MachinePrinter.MELEE_ROLL_MIN, MachinePrinter.MELEE_ROLL_MAX, quality, ingot,
                    MachinePrinter.MELEE_CONDITION_FAIR_SCORE, MachinePrinter.MELEE_CONDITION_GOOD_SCORE, MachinePrinter.MELEE_CONDITION_EXCELLENT_SCORE);
            }
            else if (p.IsFrame)
            {
                s.HasFrame = true;
                s.FrameQuality = new IntRange(quality + ingot.Min, quality + ingot.Max);
            }
            else if (p.IsGun)
                s.GunQuality = quality;
            s.Note = !ctx.InPrinter && (f.Melee || p.IsFrame || p.IsGun);

            // 價格：單個的預估價值（近戰照可能的狀態取範圍）、基礎價值；數量不是 1 時加整批合計
            var price = ProductCache.Price(p, ProductCache.EventMult(p), f.Melee);
            if (price != null && (price.Est != 0 || price.Base != 0))
            {
                s.HasPrice = true;
                s.BaseMin = s.BaseMax = price.Base;
                if (f.Melee && price.EstByCondition != null)
                {
                    s.EstMin = price.EstByCondition[Clamp(s.Condition.Min)];
                    s.EstMax = price.EstByCondition[Clamp(s.Condition.Max)];
                }
                else s.EstMin = s.EstMax = price.Est;
                if (s.Count.Max > 1)
                {
                    s.HasTotal = true;
                    s.TotalMin = s.EstMin * s.Count.Min;
                    s.TotalMax = s.EstMax * s.Count.Max;
                }
            }
            return s;
        }

        /// <summary>
        /// 彈藥晶片：用量＝正在印時開印時記下的，否則照金屬錠純度的範圍（不隨純度變的就是那個值）。
        /// 遊戲 AmmoPressHelper.CreatePrintedComponents 把用量照順序裝進每盒最多 Cap 個的盒子，每一盒各自 SetCurrentUseCount、RefreshComponentValue，
        /// 所以價格照「一滿盒」與「最後一盒（兩端的用量各一）」各算一次（ProductCache.Price 的 uses，照遊戲的順序在暫時物品上做），
        /// 再交給 ChipRules.AmmoPrice 決定價格行與整批合計。和印表機無關，不加註明。
        /// </summary>
        static void BuildAmmo(ref TooltipSpec s, ChipFacts f, ProductInfo p, PrinterContext ctx)
        {
            int uMin, uMax;
            if (ctx.Printing && ctx.ReloadUnits > 0) uMin = uMax = ctx.ReloadUnits;
            else
            {
                uMin = f.UnitsMin;
                uMax = f.UnitsMax;
            }
            int cap = Math.Max(1, p.Cap);
            long ev = ProductCache.EventMult(p);
            var full = ProductCache.Price(p, ev, false, cap);
            var atMin = ProductCache.Price(p, ev, false, ChipRules.LastBoxUses(uMin, cap));
            var atMax = ProductCache.Price(p, ev, false, ChipRules.LastBoxUses(uMax, cap));
            var r = ChipRules.AmmoPrice(uMin, uMax, cap, p.IsSingle, Box(full), Box(atMin), Box(atMax));
            s.Count = r.Count;
            s.ShowBoxes = r.ShowBoxes;
            s.Boxes = r.Boxes;
            // 三份價格都要有才寫價格行（任何一份算不出來時不寫，免得寫出半對的數字）
            if (full == null || atMin == null || atMax == null) return;
            if (r.EstMax == 0 && r.BaseMax == 0) return;
            s.HasPrice = true;
            s.EstMin = r.EstMin;
            s.EstMax = r.EstMax;
            s.BaseMin = r.BaseMin;
            s.BaseMax = r.BaseMax;
            s.HasTotal = r.HasTotal;
            s.TotalMin = r.TotalMin;
            s.TotalMax = r.TotalMax;
        }

        static BoxPrice Box(PriceEntry e) => e == null ? default : new BoxPrice(e.Est, e.Base);

        static int Clamp(int i) => i < 0 ? 0 : i > 3 ? 3 : i;

        /// <summary>查組好的段落；這組值第一次出現時才組。chipId 只給除錯 log 用。</summary>
        static TooltipEntry Entry(TooltipSpec spec, ProductInfo p, string chipId)
        {
            if (_lastEntry != null && spec.Equals(_lastSpec)) return _lastEntry;
            if (!_entries.TryGetValue(spec, out var entry))
            {
                if (_entries.Count >= MaxEntries)
                {
                    _entries.Clear();
                    _menuTips.Clear();
                }
                entry = Compose(spec, p);
                _entries[spec] = entry;
                if (PrinterChipHelperMod.Debug)
                    PrinterChipHelperMod.DebugLog($"組提示框：晶片 {chipId} → {p.Id} x{spec.Count}"
                        + (spec.ShowBoxes ? $"（{spec.Boxes} 盒）" : "")
                        + $"，預估價值 {spec.EstMin}..{spec.EstMax}、基礎 {spec.BaseMin}..{spec.BaseMax}"
                        + (spec.HasTotal ? $"、整批 {spec.TotalMin}..{spec.TotalMax}" : "")
                        + (spec.GunQuality != int.MinValue ? $"、槍的品質 {spec.GunQuality}" : "")
                        + (spec.HasFrame ? $"、槍框品質 {spec.FrameQuality}" : "")
                        + (spec.HasCondition ? $"、狀態 {spec.Condition}" : "")
                        + (spec.Note ? "、不在印表機裡（加註明）" : "")
                        + (spec.HasStock ? $"、店裡已有 {spec.Stock} 個、槍上 {spec.StockOnGuns} 個" : ""));
            }
            _lastSpec = spec;
            _lastEntry = entry;
            return entry;
        }

        /// <summary>近戰狀態的遊戲字串（ChipRules.MeleeCondition 的 0～3）。</summary>
        static readonly string[] ConditionKeys = { "mech_condition_equip_poor", "mech_condition_equip_fair", "mech_condition_equip_good", "mech_condition_equip_excellent" };

        /// <summary>
        /// 組字：第一行「產物：名稱 x數量」；下面依序店裡已有幾個（1.2.0，白、不粗體）、類型標籤（遊戲的寫法）、價格（遊戲的價格行＋整批合計）、
        /// 槍匠參數（配件、完整的槍用遊戲的寫法；槍框的列印品質、近戰的狀態）、灰字註明、簡短說明（灰）。各段照設定的開關。
        /// 遊戲組好的段落（類型、配件、槍）用 Append 接；自己寫的行用 AddLine，顏色照遊戲同類的行。
        /// </summary>
        static TooltipEntry Compose(TooltipSpec s, ProductInfo p)
        {
            string range = Loc.Get("range");
            string count = ChipRules.FormatRange(s.Count, null, range);
            string nameLine;
            // 彈藥：個數後面括號寫盒數；其他數量 1 時不寫 x1
            if (s.ShowBoxes) nameLine = Loc.Get("product_count_boxes", p.Name, count, ChipRules.FormatRange(s.Boxes, null, range));
            else if (s.Count.IsSingle && s.Count.Min == 1) nameLine = Loc.Get("product", p.Name);
            else nameLine = Loc.Get("product_count", p.Name, count);
            var entry = new TooltipEntry
            {
                NameLine = nameLine,
                Body = new RichTextBuilder(),
            };
            var b = entry.Body;

            // 店裡已有幾個：0 也寫；有裝在槍上的配件時括號另外寫。HasStock 只在已有數量開著而且數得出來時才是 true
            if (s.HasStock)
            {
                string stock = ChipRules.StockShowsGuns(s.StockOnGuns)
                    ? Loc.Get("stock_guns", s.Stock, s.StockOnGuns)
                    : Loc.Get("stock", s.Stock);
                b.AddLine(stock, true, RenderHandler.ColorPalette.White);
            }

            if ((s.Sections & Settings.ShowType) != 0) Append(b, p.TypePart);

            if ((s.Sections & Settings.ShowPrice) != 0 && s.HasPrice)
            {
                // 遊戲自己的價格行（預估價值含市場事件、基礎價值固定），顏色同遊戲（LightTurquoise）
                string line = LocHelper.GetLocalizedMechanic("mech_tooltip_est_value", ChipRules.FormatRange(s.EstMin, s.EstMax, range),
                    ChipRules.FormatRange(s.BaseMin, s.BaseMax, range));
                if (s.HasTotal) line = Loc.Get("price_batch", line, count, ChipRules.FormatRange(s.TotalMin, s.TotalMax, range));
                b.AddLine(line, true, RenderHandler.ColorPalette.LightTurquoise);
            }

            if ((s.Sections & Settings.ShowGunStats) != 0)
            {
                if (p.IsMod) Append(b, p.ModStatsPart);
                if (s.GunQuality != int.MinValue) Append(b, ProductCache.GunStatsFor(p, s.GunQuality));
                if (s.HasFrame)
                    b.AddLine(Loc.Get("frame_quality", ChipRules.FormatRange(s.FrameQuality, RNG.FormatPercentage, range)), true, RenderHandler.ColorPalette.LightBlue);
                if (s.HasCondition)
                {
                    string cond = s.Condition.IsSingle
                        ? LocHelper.GetLocalizedMechanic(ConditionKeys[Clamp(s.Condition.Min)])
                        : LocPick.Format(range, new object[]
                        {
                            LocHelper.GetLocalizedMechanic(ConditionKeys[Clamp(s.Condition.Min)]),
                            LocHelper.GetLocalizedMechanic(ConditionKeys[Clamp(s.Condition.Max)]),
                        });
                    b.AddLine(Loc.Get("condition", cond), true, RenderHandler.ColorPalette.LightBlue);
                }
            }

            // 註明數量、數值寫的是基本值，灰色斜體：和下面的說明（灰色、正體）分得出來
            if (s.Note) b.AddLine(Loc.Get("note_base"), true, RenderHandler.ColorPalette.Gray, italic: true);

            if ((s.Sections & Settings.ShowDescription) != 0 && !string.IsNullOrEmpty(p.ShortDescription))
                b.AddLine(p.ShortDescription, true, RenderHandler.ColorPalette.Gray);
            return entry;
        }

        /// <summary>
        /// 遊戲的 RichTextBuilder.Add 這時會不會真的用粗體：它照 RenderHandler.current.windowUICanvas.scaleFactor ＞ 1 決定（同一個條件）。
        /// 選單滑鼠提示的快取鍵用（MenuTipKey.Bold）；讀不到（還沒有 RenderHandler 或畫布）時當成不用，遊戲自己的 Add 那時也組不了字。
        /// </summary>
        static bool BoldActive()
        {
            var r = RenderHandler.current;
            if (r == null) return false;
            var canvas = r.windowUICanvas;
            return canvas != null && canvas.scaleFactor > 1f;
        }

        /// <summary>
        /// 把一段（遊戲組好的 builder）接在 dst 後面。Add(RichTextBuilder) 不會先處理 dst 的「待換行」，所以先 Add("") 把它寫出去
        /// （dst 的上一行是 AddLine 結尾時加一個換行；沒有待換行時什麼都不加）。空的段落不接。
        /// </summary>
        internal static void Append(RichTextBuilder dst, RichTextBuilder part)
        {
            if (dst == null || part == null || part.IsEmpty()) return;
            dst.Add("");
            dst.Add(part);
        }

        /// <summary>
        /// 新選單一列的滑鼠提示：第一行是晶片名稱（遊戲的配方名稱 GetRecipeName，白色粗體，像遊戲提示框的名稱那行；
        /// 清單上寫的是產物名稱，看不到晶片名稱），下面是那張配方晶片的資訊（遊戲的「所需工作量」「所需物品」「需要」，彈藥晶片的純度那行）＋產物資訊，
        /// 轉成 TMP 的 rich text（RichTextBuilder.Build 的字本來就帶 color 標籤，顏色照遊戲的調色盤；選單的滑鼠提示是深色底）。
        /// ctx：可編程晶片所在的印表機；只有使用中的那個配方能用「正在印」的值（isActive）。照晶片 id＋算好的值快取
        /// （配方名稱跟語言，換語言時整個快取清掉，ProductCache.CheckLocale）；鍵裡也有介面縮放會不會用粗體（MenuTipKey.Bold）。
        /// </summary>
        internal static string MenuTooltip(ChipInfo chip, PrinterContext ctx, bool isActive, int sections, string locale)
        {
            if (chip == null) return null;
            bool hasProduct = MenuSpec(chip, ctx, isActive, sections, locale, out var p, out var spec);
            var key = new MenuTipKey { ChipId = chip.Id, Spec = spec, Bold = BoldActive() };
            if (_menuTips.TryGetValue(key, out var text)) return text;

            var rb = new RichTextBuilder(1000);
            rb.AddLine(chip.RecipeName, true, RenderHandler.ColorPalette.White, bold: true);
            Append(rb, chip.ChipPart);
            if (hasProduct)
            {
                var entry = Entry(spec, p, chip.Id);
                // 前面是晶片名稱與晶片的行（AddLine 結尾），Add 會先寫出它的待換行
                rb.Add(entry.NameLine, RenderHandler.ColorPalette.White, "", bold: true);
                if (!entry.Body.IsEmpty())
                {
                    rb.NextLine();
                    rb.Add(entry.Body);
                }
            }
            text = rb.IsEmpty() ? null : rb.Build().richTextForeground;
            if (_menuTips.Count >= MaxEntries) _menuTips.Clear();
            _menuTips[key] = text;
            return text;
        }
    }
}
