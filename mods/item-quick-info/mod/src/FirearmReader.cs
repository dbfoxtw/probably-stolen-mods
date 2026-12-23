using System;
using System.Collections.Generic;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 從遊戲讀印表機晶片、彈藥、槍、槍械模組（1.11.0 第二段）：認物品（tag）、讀 tag、晶片做的東西與彈頭會做成的子彈
    /// （照 identifier 建一個遊戲的物品讀 tag 或名稱、馬上 Destroy，結果快取）、全店自己的晶片（「已有」，全店快照第一次問到才收集，StoreScan.HasChip）。
    /// 不碰 Unity 的那一半（子彈代碼的組法、晶片的短名表、資訊框的行）在 FirearmRules。
    /// GameItem、Dictionary 是一般的 C# 物件，可以用 ?. 與 ??=；EmporiumEntry 是 Unity 物件，照 == null 判斷。
    /// tag 的名稱寫字面字串（遊戲的常數是 const，編進 mod 也是字面字串）：101-Rev5（預設分支）與 101-Rev6 一樣。
    /// </summary>
    static class FirearmReader
    {
        // 晶片（ModuleDirectory、ReloadDirectory、ProgrammableChipHelper；MachineProgressHelper.InitProgressSourceItem 設做出來的東西）
        const string PrinterChipTag = "PRINTER_CHIP_TAG";
        const string ProgrammableChipTag = "PROGRAMMABLE_CHIP_TAG";
        const string MemoryTag = "PROGRAMMABLE_CHIP_MEMORY_STRING";
        const string ActiveTag = "PROGRAMMABLE_CHIP_ACTIVE_STRING";
        const string ReloadChipTag = "PRINTER_RELOAD_CHIP_TAG";
        const string TargetItemTag = "PROGRESS_ITEM_TARGET_ITEM_ID_TAG";
        // 子彈（GunsItemDirectory：AMMUNITION 種類、口徑與種類兩個 tag）
        const string AmmoTypeTag = "AMMO_TYPE_TAG";
        const string CaliberTag = "GUN_CALIBER_TAG";
        // 彈藥復裝機的材料（AmmoPressHelper.InitComponent、InitProjectile）
        const string ComponentTag = "RELOAD_COMPONENT_TAG";
        const string ComponentKindTag = "RELOAD_COMPONENT_KIND_STRING";
        const string ComponentCaliberTag = "RELOAD_COMPONENT_CALIBER_INT";
        const string ProjectileAmmoTag = "RELOAD_PROJECTILE_AMMO_ID_STRING";
        // 槍與槍械模組（GunHelper.InitGun、UpdateCurrentGunStats；GunModHelper.InitGunMod）
        const string AdvGunTag = "ADV_GUN_TAG";
        const string SuppressedTag = "GUN_SUPPRESSED_TAG";
        const string SizeTag = "GUN_SIZE_TAG";
        const string WeaponModTag = "WEAPON_MOD_TAG";
        const string ConditionCategory = "CATEGORY_EQUIPMENT_CONDITION";
        /// <summary>鎖在箱子裡的物品（遊戲 LockHelper.ITEM_BEHIND_LOCK_TAG；「已有」不算）。</summary>
        const string BehindLockTag = "ITEM_BEHIND_LOCK_TAG";

        // ── 認物品 ──

        /// <summary>印表機晶片（PRINTER_CHIP_TAG；ModuleDirectory 的 36 種、ReloadDirectory 的 18 種、可編程晶片都有）。解序器的密碼晶片沒有。</summary>
        internal static bool IsChip(GameItem item) => item.IsTag(PrinterChipTag);

        /// <summary>可編程晶片（遊戲 ProgrammableChipHelper.IsProgrammableChip 看的同一個 tag）。</summary>
        static bool IsProgrammable(GameItem item) => item.IsTag(ProgrammableChipTag);

        /// <summary>子彈（有 AMMO_TYPE_TAG；槍也有 GUN_CALIBER_TAG，所以看種類那個）。</summary>
        internal static bool IsAmmo(GameItem item) => item.IsTag(AmmoTypeTag);

        /// <summary>彈藥復裝機的彈頭（RELOAD_COMPONENT_TAG＋會做成哪種子彈 RELOAD_PROJECTILE_AMMO_ID_STRING）。彈殼箱、用過的彈殼沒有後面那個，走 IsCasing。</summary>
        internal static bool IsProjectile(GameItem item) => item.IsTag(ComponentTag) && item.IsTag(ProjectileAmmoTag);

        /// <summary>
        /// 彈藥復裝機的彈殼箱與用過的彈殼（RELOAD_COMPONENT_TAG＋種類是 casing 或 used_casing，FirearmRules.IsCasingKind）。ReadTagString 不配置。
        /// </summary>
        internal static bool IsCasing(GameItem item) => item.IsTag(ComponentTag) && FirearmRules.IsCasingKind(ItemReader.TagString(item, ComponentKindTag));

        /// <summary>槍（GunHelper.InitGun 啟用的 ADV_GUN_TAG；電擊槍沒有，不畫）。</summary>
        internal static bool IsGun(GameItem item) => item.IsTag(AdvGunTag);

        /// <summary>槍械模組（GunModHelper.InitGunMod 啟用的 WEAPON_MOD_TAG；特殊零件也有）。</summary>
        internal static bool IsGunMod(GameItem item) => item.IsTag(WeaponModTag);

        // ── 晶片 ──

        /// <summary>
        /// 晶片本身的行：「已有」只問不是自己的晶片、不是可編程晶片本身（FirearmRules.AsksHaveOne；三選一是不顯示時連擁有權都不問，自己的不問店裡、不碰全店快照），
        /// 名稱照「顯示3D印表機晶片名稱」（Label）。兩個各自獨立。玩家取的名稱另外由 ItemReader 接在前面。
        /// </summary>
        internal static List<Line> ChipLines(GameItem item, ReadContext ctx)
        {
            var d = ctx.D;
            bool have = d.ChipHave != ChipHaveMode.Off && FirearmRules.AsksHaveOne(GeneralHelper.IsItemOwned(item), IsProgrammable(item), d.ChipHave)
                && ctx.HaveChip(item.identifier, d.ChipHave);
            var label = d.ChipNames ? Label(item, ctx.S) : ChipLabel.None;
            return FirearmRules.ChipLines(ctx.S, label, have);
        }

        /// <summary>
        /// 3D 印表機插著的晶片寫成一行（MachineRules 填 MachineInfo.ChipName）：沒插（null）、沒選配方的可編程晶片、認不得又拿不到產品名稱的回 null。
        /// </summary>
        internal static string PrinterChipText(GameItem chip, Strings s) => chip == null ? null : FirearmRules.MachineText(s, Label(chip, s));

        /// <summary>
        /// 一片晶片要寫的名稱：
        /// 1. 可編程晶片看選用中的配方（PROGRAMMABLE_CHIP_ACTIVE_STRING，晶片的 identifier；沒選回 None），其他看自己的 identifier。
        /// 2. 表認得的（FirearmRules.Table，含 .22 手槍一次 2 把）寫表的短名。
        /// 3. 彈藥零件的晶片（PRINTER_RELOAD_CHIP_TAG）照做出來的材料（PROGRESS_ITEM_TARGET_ITEM_ID_TAG）讀遊戲的資料組（ReloadPartOf → FirearmRules.Reload）。
        /// 4. 都不是（別的 mod 加的、遊戲以後加的，或材料認不得）寫做出來的東西的遊戲名稱（ProductName）；拿不到回 None。
        /// 選了配方的可編程晶片身上拷了那片晶片的 tag（遊戲 ProgrammableChipHelper.ApplyRecipe），3、4 照樣讀得到。
        /// </summary>
        static ChipLabel Label(GameItem chip, Strings s)
        {
            string key = IsProgrammable(chip) ? ItemReader.TagString(chip, ActiveTag) : chip.identifier;
            if (string.IsNullOrEmpty(key)) return ChipLabel.None;
            var label = FirearmRules.Table(s, key);
            if (label.Kind != ChipLabelKind.None) return label;
            string product = ItemReader.TagString(chip, TargetItemTag);
            if (product.Length == 0) return ChipLabel.None;
            if (chip.IsTag(ReloadChipTag))
            {
                var part = ReloadPartOf(product);
                if (part.HasValue)
                {
                    label = FirearmRules.Reload(part.Value);
                    if (label.Kind != ChipLabelKind.None) return label;
                }
            }
            return FirearmRules.Product(ProductName(product));
        }

        // ── 子彈、彈頭 ──

        /// <summary>子彈的代碼那行：照它自己的口徑與種類 tag 組（別的 mod 加的子彈也吃得到）。</summary>
        internal static Line? AmmoLine(GameItem item) =>
            FirearmRules.AmmoLine(ItemReader.TagInt(item, CaliberTag), ItemReader.TagString(item, AmmoTypeTag));

        /// <summary>
        /// 彈藥復裝機的彈頭那行：寫它會做成的子彈（RELOAD_PROJECTILE_AMMO_ID_STRING）的代碼，子彈的口徑與種類照那個 identifier 查（AmmoOf，快取）。
        /// 查不到、組不出來回 null。
        /// </summary>
        internal static Line? ProjectileLine(GameItem item)
        {
            var ammo = AmmoOf(ItemReader.TagString(item, ProjectileAmmoTag));
            return ammo.HasValue ? FirearmRules.AmmoLine(ammo.Value.Caliber, ammo.Value.Type) : null;
        }

        /// <summary>彈殼箱、用過的彈殼那行：零件的口徑 RELOAD_COMPONENT_CALIBER_INT 寫不帶種類的口徑（FirearmRules.CasingLine）。</summary>
        internal static Line? CasingLine(GameItem item) => FirearmRules.CasingLine(ItemReader.TagInt(item, ComponentCaliberTag));

        // ── 槍、槍械模組 ──

        /// <summary>
        /// 一把槍的資料：開關開著的才讀。六項讀目前值與基礎值（ItemReader.TagInt：不建 tag、不配置）；狀態照 CATEGORY_EQUIPMENT_CONDITION
        /// 特徵（ConditionOf）；消音、大小讀遊戲 UpdateCurrentGunStats 算好的 tag；口徑（1.13.0）讀 GUN_CALIBER_TAG（GunHelper.InitGun 設，和子彈同一個 tag）。
        /// 回傳的是重用的一份（_gun，審查後改的：每把槍每 0.25 秒不再 new 一個 GunInfo 與兩個陣列，照 ModLines 的暫存陣列）：每次全部的欄位重設再讀，
        /// 呼叫端（ItemReader.ReadBody）馬上交給 FirearmRules.GunLines 組成字串、不留著，下一把槍讀之前就用完了。只在主執行緒用。
        /// </summary>
        internal static GunInfo ReadGun(GameItem item, Display d)
        {
            var g = _gun;
            for (int i = 0; i < FirearmRules.StatCount; i++)
            {
                g.Current[i] = d.GunStats ? ItemReader.TagInt(item, FirearmRules.CurrentTags[i]) : 0;
                g.Base[i] = d.GunStats ? ItemReader.TagInt(item, FirearmRules.BaseTags[i]) : 0;
            }
            g.Condition = d.GunCondition ? ConditionOf(item) : -1;
            g.Suppressed = d.GunSuppressor ? ItemReader.TagInt(item, SuppressedTag) : 0;
            g.Size = d.GunSize ? ItemReader.TagInt(item, SizeTag) : 0;
            g.Caliber = d.GunCaliber ? ItemReader.TagInt(item, CaliberTag) : 0;
            return g;
        }

        /// <summary>ReadGun 重用的那一份（見 ReadGun）。</summary>
        static readonly GunInfo _gun = new GunInfo();

        /// <summary>
        /// 槍的狀態：CATEGORY_EQUIPMENT_CONDITION 特徵（GunHelper 算數值時讀的同一個）。照任何物品的耐久度、金屬錠純度的規則（ItemReader.Visible、ShowsReal，
        /// Claude 定的）：提示框看不到時不寫；檢測過、拆穿過或標示和真的一樣時寫真的，不然寫物品標示的。藍色標籤機改不了槍的狀態
        /// （LabelerHelper.CanEditLabel 47～58 行碰到 CATEGORY_EQUIPMENT_CONDITION 回 false），遊戲建的狀態特徵標示和真的一樣（isFeatureMatch），
        /// 所以照理畫的就是真的狀態；照同一套規則寫只是和其他特徵一致、遊戲以後讓標籤機能改時也對。沒有這個特徵、認不得的狀態回 -1。
        /// </summary>
        static int ConditionOf(GameItem item)
        {
            var f = item.FindItemFeatureByCategory(ConditionCategory);
            if (f == null || !ItemReader.Visible(f)) return -1;
            var c = ItemReader.ShowsReal(f) ? f.realCondition : f.fakeCondition;
            return c == null ? -1 : FirearmRules.ConditionIndex(c.identifier);
        }

        /// <summary>槍械模組的六項百分比與固定加成（讀進這兩個暫存陣列再交給 FirearmRules.ModLines；不留著，每次重讀）。</summary>
        static readonly int[] _percent = new int[FirearmRules.StatCount], _fixed = new int[FirearmRules.StatCount];

        /// <summary>
        /// 槍械模組的加減：讀 GUN_*_TAG（百分比）與 MOD_BASE_*_TAG（固定加成），交給 FirearmRules.ModLines，mode 是「顯示槍械模組的加減」的三選一
        /// （全部是兩行、只寫最好的是一行）。裝在槍上的也一樣畫。
        /// </summary>
        internal static List<Line> ModLines(GameItem item, Strings s, GunModEffectsMode mode)
        {
            for (int i = 0; i < FirearmRules.StatCount; i++)
            {
                _percent[i] = ItemReader.TagInt(item, FirearmRules.BaseTags[i]);
                _fixed[i] = ItemReader.TagInt(item, FirearmRules.ModBaseTags[i]);
            }
            return FirearmRules.ModLines(s, _percent, _fixed, mode);
        }

        // ── 照 identifier 查遊戲的資料（建一個暫時的物品，結果快取）──

        /// <summary>子彈的 identifier → 口徑與種類（AmmoOf）。null 值＝查過、查不到（不再查）。換場景、換語言都不丟：目錄的內容遊戲開著時不變。</summary>
        static readonly Dictionary<string, (int Caliber, string Type)?> _ammo = new Dictionary<string, (int, string)?>(StringComparer.Ordinal);

        /// <summary>材料的 identifier → 彈藥復裝機的材料（ReloadPartOf）。null 值＝查過、不是材料或查不到。</summary>
        static readonly Dictionary<string, ReloadPart?> _parts = new Dictionary<string, ReloadPart?>(StringComparer.Ordinal);

        /// <summary>產品的 identifier → 遊戲的名稱（ProductName），照語言存（換語言整份清掉）。null 值＝查過、拿不到。</summary>
        static readonly Dictionary<string, string> _names = new Dictionary<string, string>(StringComparer.Ordinal);
        static string _namesCode;

        /// <summary>
        /// 子彈的口徑與種類（彈頭會做成的子彈；晶片的彈頭也是）：建一顆那個 identifier 的子彈讀 GUN_CALIBER_TAG、AMMO_TYPE_TAG（Temp）。
        /// 每個 identifier 只查一次（快取），之後每 0.25 秒查表、不配置。空的、查不到回 null。
        /// </summary>
        static (int Caliber, string Type)? AmmoOf(string ammoId)
        {
            if (string.IsNullOrEmpty(ammoId)) return null;
            if (_ammo.TryGetValue(ammoId, out var cached)) return cached;
            (int, string)? found = Temp(ammoId, "查子彈的口徑與種類", x => x.IsTag(AmmoTypeTag)
                ? ((int, string)?)(ItemReader.TagInt(x, CaliberTag), ItemReader.TagString(x, AmmoTypeTag)) : null);
            _ammo[ammoId] = found;
            return found;
        }

        /// <summary>
        /// 彈藥零件的晶片做出來的材料（彈頭寫子彈代碼、彈殼寫口徑、底火只有字）：建一個那個 identifier 的材料讀種類與口徑，彈頭再查它會做成的子彈（AmmoOf）。
        /// 每個 identifier 只查一次（快取）。不是彈藥復裝機的材料、查不到回 null（呼叫端退回產品名稱）。
        /// </summary>
        static ReloadPart? ReloadPartOf(string productId)
        {
            if (_parts.TryGetValue(productId, out var cached)) return cached;
            (ReloadKind Kind, int Caliber, string AmmoId)? raw = Temp(productId, "查彈藥零件晶片的材料", x => x.IsTag(ComponentTag)
                ? ((ReloadKind, int, string)?)(FirearmRules.ReloadKindOf(ItemReader.TagString(x, ComponentKindTag)), ItemReader.TagInt(x, ComponentCaliberTag),
                    ItemReader.TagString(x, ProjectileAmmoTag))
                : null);
            ReloadPart? part = null;
            if (raw.HasValue && raw.Value.Kind != ReloadKind.None)
            {
                var ammo = raw.Value.Kind == ReloadKind.Projectile ? AmmoOf(raw.Value.AmmoId) : null;
                part = new ReloadPart(raw.Value.Kind, raw.Value.Caliber, ammo?.Caliber ?? 0, ammo?.Type);
            }
            _parts[productId] = part;
            return part;
        }

        /// <summary>
        /// 認不得的晶片做出來的東西的遊戲名稱：建一個那個 identifier 的物品拿 GetDisplayName、馬上 Destroy，照 identifier＋語言快取（換語言整份清掉）。
        /// 拿不到（不在遊戲的目錄裡、出錯）回 null。做法像遊戲的 ProgrammableChipHelper.GetRecipeName，但**遊戲建的是晶片本身，這裡建的是晶片做出來的產品**：
        /// 產品可能是有改裝視窗的槍，Destroy 時裡面的子物品從格子 Expel，會經過 mod 自己的物品進出攔截（全店快照多重建一次，無害）；別的 mod 的產品工廠也可能有別的副作用。
        /// 只有表與彈藥零件都認不得的晶片（別的 mod 加的、遊戲以後加的）才會走到：原版的 36＋18 種晶片都不建產品，彈藥零件的晶片建的是材料與子彈（沒有視窗）。
        /// </summary>
        static string ProductName(string productId)
        {
            string code = GameState.LocaleCode();
            if (!string.Equals(code, _namesCode, StringComparison.Ordinal))
            {
                _names.Clear();
                _namesCode = code;
            }
            if (_names.TryGetValue(productId, out var cached)) return cached;
            string name = Temp(productId, "查晶片做出來的東西的名稱", x => x.GetDisplayName());
            _names[productId] = name;
            return name;
        }

        /// <summary>
        /// 建一個那個 identifier 的物品（DirectoryMaster.Create，和遊戲 GetRecipeName 一樣不經過 DirectoryMaster.Item：不設擁有權、不放進任何格子），
        /// 交給 read 讀，讀完一定 Destroy（遊戲的 GameItemElement.Destroy：物品本身不在格子裡，不經過物品進出的攔截；有視窗的物品（槍）裡面的子物品
        /// Destroy 時會從自己的格子 Expel、經過攔截，只有 ProductName 對別的 mod 的晶片會建到這種，見那裡）。不在目錄裡回 fallback（default）；
        /// 出錯時 LogOnce、回 default。只在每個 identifier 第一次查時叫（呼叫端快取），不會每 0.25 秒建物品。
        /// </summary>
        static T Temp<T>(string id, string what, Func<GameItem, T> read)
        {
            try
            {
                if (!DirectoryMaster.Has<GameItem>(id)) return default;
                var item = DirectoryMaster.Create<GameItem>(id);
                if (item == null) return default;
                try { return read(item); }
                finally { item.Destroy(); }
            }
            catch (Exception e)
            {
                ItemQuickInfoMod.LogOnce(what, e);
                return default;
            }
        }

        // ── 店裡自己的晶片（「已有」）──

        /// <summary>
        /// 收集店裡自己的晶片（StoreScan.HasChip 第一次問到才叫，跟著快照一起丟）：全店快照的清單（PlayerStore.FindAllItem：店裡各區往下找全部的物品，
        /// 3D 印表機的晶片格是印表機底下的格子，本來就在清單裡）＋垃圾場藏匿處停放的（StoreScan.ParkedItems）。條件照卡帶（CassetteReader.Collect、CassetteCollection.TryAdd）：
        /// 自己的、不在鎖著的箱子裡（ITEM_BEHIND_LOCK_TAG）、清單裡垃圾桶底下今晚會被清掉的不算（CassetteReader.TrashedItems）。
        /// 可編程晶片另外收它記住的配方與選用中的（ChipSet.Add）。出錯由呼叫端接住。
        /// </summary>
        internal static ChipSet CollectChips(List<GameItem> store, List<GameItem> parked)
        {
            var set = new ChipSet();
            if (store != null)
            {
                var entry = EmporiumEntry.Instance;
                var trashed = entry != null ? CassetteReader.TrashedItems(entry) : null;
                foreach (var item in store)
                    if (trashed == null || !trashed.Contains(item)) AddChip(set, item);
            }
            if (parked != null)
                foreach (var item in parked) AddChip(set, item);
            return set;
        }

        static void AddChip(ChipSet set, GameItem item)
        {
            if (item == null || !IsChip(item) || item.IsTag(BehindLockTag) || !GeneralHelper.IsItemOwned(item)) return;
            bool programmable = IsProgrammable(item);
            set.Add(item.identifier, programmable, programmable ? ItemReader.TagString(item, MemoryTag) : null,
                programmable ? ItemReader.TagString(item, ActiveTag) : null);
        }
    }
}
