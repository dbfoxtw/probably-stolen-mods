using System;
using System.Collections.Generic;
using System.Globalization;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 「顯示3D印表機晶片的「已有」」的三選一（設定 ShowPrinterChipHaveOne）：Off＝不顯示；ChipsOnly＝店裡要有那片實體晶片；
    /// WithProgrammable（預設）＝自己的可編程晶片記住的配方（PROGRAMMABLE_CHIP_MEMORY_STRING、選用中的 PROGRAMMABLE_CHIP_ACTIVE_STRING）也算。
    /// 存名稱，不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum ChipHaveMode { Off, ChipsOnly, WithProgrammable }

    /// <summary>
    /// 「顯示槍械模組的加減」的三選一（1.13.0，設定 ShowGunModEffects；1.12.0 以前是開關）：Off＝不寫；BestOnly＝只寫提高最多的一項（FirearmRules.BestStat，
    /// 減的那行不寫）；All（預設）＝加、減兩行照決定 656、685。舊的 true 搬成 All、false 搬成 Off（SettingDefs.ChoiceFromToggle），更新後畫面不變。
    /// 存名稱，不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum GunModEffectsMode { Off, BestOnly, All }

    /// <summary>
    /// 槍的六項（遊戲 GunHelper.CreateTooltip 的順序：火力、風格、可靠性、後坐力控制、人體工學、精準度）。數字也是 Strings.GunStats 與
    /// FirearmRules.StatTags、ModPercentTags、ModBaseTags 的位置；決定 664 的兩欄是 0／1、2／3、4／5 各一行。
    /// </summary>
    enum GunStat { Firepower, Style, Reliability, Recoil, Ergonomics, Accuracy }

    /// <summary>彈藥復裝機的材料是哪一種（遊戲 AmmoPressHelper.KIND_*；火藥、用過的彈殼不寫）。</summary>
    enum ReloadKind { None, Projectile, Casing, Primer }

    /// <summary>
    /// 晶片上寫的是哪一種名稱：Table＝決定 645 的表（照晶片的 identifier）；Double＝.22 手槍一次 2 把（表的名稱＋「×2」）；
    /// Projectile、Casing、Primer＝彈藥零件的晶片（彈頭＋子彈代碼、彈殼＋口徑、底火）；Product＝認不得的晶片，寫做出來的東西的遊戲名稱；None＝不寫。
    /// </summary>
    enum ChipLabelKind { None, Table, Double, Projectile, Casing, Primer, Product }

    /// <summary>
    /// 一片晶片要寫的名稱（FirearmRules.Table、Reload、Product 組；FirearmReader 照晶片的 tag 決定用哪一個）。
    /// Text：Table、Double 是表的短名，Product 是遊戲的名稱，Projectile 是子彈代碼（.22AP），Casing 是口徑（10mm），其他 null。
    /// </summary>
    readonly struct ChipLabel
    {
        public readonly ChipLabelKind Kind;
        public readonly string Text;

        public ChipLabel(ChipLabelKind kind, string text)
        {
            Kind = kind;
            Text = text;
        }

        public static readonly ChipLabel None = new ChipLabel(ChipLabelKind.None, null);

        public override string ToString() => Kind + (Text != null ? ":" + Text : "");
    }

    /// <summary>
    /// 彈藥復裝機的一種材料（遊戲的 RELOAD_COMPONENT_KIND_STRING、RELOAD_COMPONENT_CALIBER_INT；彈頭另外是它會做成的子彈的口徑與種類）。
    /// FirearmReader 照材料的 identifier 建一個遊戲的物品讀 tag（快取），離線測試直接建。
    /// </summary>
    readonly struct ReloadPart
    {
        public readonly ReloadKind Kind;
        public readonly int Caliber;
        /// <summary>彈頭會做成的子彈的口徑與種類（RELOAD_PROJECTILE_AMMO_ID_STRING 的那顆子彈的 GUN_CALIBER_TAG、AMMO_TYPE_TAG）；其他是 0、null。</summary>
        public readonly int AmmoCaliber;
        public readonly string AmmoType;

        public ReloadPart(ReloadKind kind, int caliber, int ammoCaliber = 0, string ammoType = null)
        {
            Kind = kind;
            Caliber = caliber;
            AmmoCaliber = ammoCaliber;
            AmmoType = ammoType;
        }
    }

    /// <summary>
    /// 店裡自己的晶片（全店清單＋垃圾場藏匿處停放的，自己的、不在垃圾桶今晚會清掉的、不在鎖著的箱子裡；StoreScan.HasChip 第一次問到才收集）：
    /// 實體晶片的 identifier，與自己的可編程晶片記住的配方（記憶裡的晶片 identifier＋選用中的那個）。三選一在 Has 才套，換設定不用重收。
    /// 不碰 Unity：Unity 那一半（哪些物品、是不是自己的）在 FirearmReader.CollectChips，離線測試直接 Add。
    /// </summary>
    sealed class ChipSet
    {
        readonly HashSet<string> _chips = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> _remembered = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// 加一片自己的晶片：identifier 算「實體」（可編程晶片本身是 programmable_printer_chip）；可編程晶片另外把記憶（memory：遊戲 PROGRAMMABLE_CHIP_MEMORY_STRING，
        /// 分號隔開）與選用中的配方（active）算進「記住的配方」（選用中的照理在記憶裡，兩個都收以防萬一）。identifier 是空的不收。
        /// </summary>
        internal void Add(string identifier, bool programmable, string memory = null, string active = null)
        {
            if (!string.IsNullOrEmpty(identifier)) _chips.Add(identifier);
            if (!programmable) return;
            foreach (var id in FirearmRules.ParseMemory(memory)) _remembered.Add(id);
            if (!string.IsNullOrEmpty(active)) _remembered.Add(active);
        }

        /// <summary>
        /// 店裡有沒有同一種（同一種＝晶片的 identifier 一樣）：Off 一律 false；ChipsOnly 只看實體；
        /// WithProgrammable 實體或記住的配方。可編程晶片本身（programmable_printer_chip）在這裡照樣查得到實體，但決定 680 起呼叫端不問它（FirearmRules.AsksHaveOne）。
        /// </summary>
        internal bool Has(string identifier, ChipHaveMode mode)
        {
            if (mode == ChipHaveMode.Off || string.IsNullOrEmpty(identifier)) return false;
            if (_chips.Contains(identifier)) return true;
            return mode == ChipHaveMode.WithProgrammable && _remembered.Contains(identifier);
        }

        /// <summary>實體幾種、記住的配方幾種（除錯 log 用）。</summary>
        internal int ChipKinds => _chips.Count;
        internal int RememberedKinds => _remembered.Count;
    }

    /// <summary>
    /// 一把槍讀到的資料（FirearmReader.ReadGun 從遊戲讀）：六項的目前值與基礎值（GUN_CURRENT_*_TAG、GUN_*_TAG）、狀態、消音、大小、口徑（1.13.0）。
    /// </summary>
    sealed class GunInfo
    {
        public readonly int[] Current = new int[FirearmRules.StatCount];
        public readonly int[] Base = new int[FirearmRules.StatCount];
        /// <summary>狀態在 FirearmRules.ConditionIds 的位置（全新 0 … 較差 4）；沒有狀態的特徵、提示框看不到、認不得的是 -1（不寫那行）。</summary>
        public int Condition = -1;
        /// <summary>GUN_SUPPRESSED_TAG：0 沒有、1 簡易（酒瓶這種 MAKESHIFT 的）、2 正式的消音器（遊戲 GunHelper.SUPPRESSED_*）。</summary>
        public int Suppressed;
        /// <summary>GUN_SIZE_TAG：裝上零件後佔的格數（遊戲 GetModifiedItemSize）；0 以下不寫。</summary>
        public int Size;
        /// <summary>GUN_CALIBER_TAG（1.13.0，遊戲 GunHelper.InitGun 設，子彈也是這個 tag）：FirearmRules.CaliberText 認得的才寫；「顯示槍械口徑」關著時是 0。</summary>
        public int Caliber;
    }

    /// <summary>
    /// 印表機晶片、彈藥、槍、槍械模組（1.11.0 第二段）。不碰 Unity、不碰遊戲的型別（離線測試也編這個檔）：
    /// 子彈代碼的組法、晶片的短名表與資訊框的行、「已有」的記憶解析、槍的六項與兩欄的行、槍械模組的加減兩行；
    /// 1.13.0 加槍的口徑與大小同一行、槍械模組「只寫最好的」挑哪一項。
    /// 從遊戲讀 tag、建暫時的物品查產品的那一半在 FirearmReader；兩欄的對齊（TextMeshPro 的 &lt;pos&gt;）在 Rules.AlignColumns（要量字寬，LabelRenderer 叫）。
    /// </summary>
    static class FirearmRules
    {
        // ── 子彈代碼──

        /// <summary>遊戲的子彈種類（AmmoBoxHelper 的 AMMO_TYPE_TAG 的值）。</summary>
        internal const string NormalAmmo = "NORMAL_AMMO", ArmorPiercingAmmo = "ARMOR_PIERCING_AMMO", NonLethalAmmo = "NON_LETHAL_AMMO", AirburstAmmo = "AIRBURST_AMMO";

        /// <summary>遊戲的口徑（GunHelper.CALIBER_*）：.22 SR、10mm、.45 AFP（左輪，現在沒有這種子彈）、12 號、25mm。</summary>
        internal const int Caliber22 = 22, Caliber10 = 10, Caliber45 = 45, Caliber12 = 12, Caliber25 = 25;

        /// <summary>
        /// 代碼的口徑那一段（接 AP、NL、AB）：.22、10、12、25；.45 是 Claude 定的（照 .22 的寫法「.45」）。認不得的口徑回 null。
        /// </summary>
        static string CaliberHead(int caliber) => caliber switch
        {
            Caliber22 => ".22",
            Caliber10 => "10",
            Caliber12 => "12",
            Caliber25 => "25",
            Caliber45 => ".45",
            _ => null,
        };

        /// <summary>
        /// 子彈的代碼（8 種語言都一樣、不空格）：照口徑（GUN_CALIBER_TAG）與種類（AMMO_TYPE_TAG）組，不逐個列（別的 mod 加的子彈也吃得到）：
        /// 一般 .22、10mm、12G、25HE（遊戲 25mm 的一般就是高爆），穿甲 AP、非致命／低致命 NL、空炸 AB 接在口徑那一段後面（.22AP、10NL、25AB）。
        /// .45（左輪的口徑，現在沒有這種子彈）是 Claude 定的：一般「.45」、其他「.45AP」這種。遊戲沒有的組合（.22 的空炸）也照規則組（Claude 定的）。
        /// 認不得的口徑或種類回 null（不猜，不寫那行）。盧的刻字彈本來就是 10mm 一般的 tag，寫 10mm。
        /// </summary>
        internal static string AmmoCode(int caliber, string type)
        {
            string head = CaliberHead(caliber);
            if (head == null || type == null) return null;
            switch (type)
            {
                case NormalAmmo:
                    return caliber switch
                    {
                        Caliber10 => "10mm",
                        Caliber12 => "12G",
                        Caliber25 => "25HE",
                        _ => head,
                    };
                case ArmorPiercingAmmo: return head + "AP";
                case NonLethalAmmo: return head + "NL";
                case AirburstAmmo: return head + "AB";
                default: return null;
            }
        }

        /// <summary>
        /// 不帶種類的口徑（彈殼的晶片）：.22、10mm、12G、25mm；.45 是 Claude 定的（同 AmmoCode）。認不得的回 null。
        /// </summary>
        internal static string CaliberText(int caliber) => caliber switch
        {
            Caliber22 => ".22",
            Caliber10 => "10mm",
            Caliber12 => "12G",
            Caliber25 => "25mm",
            Caliber45 => ".45",
            _ => null,
        };

        /// <summary>
        /// 子彈與彈藥復裝機的彈頭那一行：代碼一行，淡藍（LineColor.NameBlue，和特殊模組的短名一樣）、沒有前綴、長短一樣、不換行。
        /// 代碼組不出來回 null。彈頭的「剩餘 N」是任何物品都有的使用次數那行（ItemReader 之後接在下面），所以代碼在它上面。
        /// </summary>
        internal static Line? AmmoLine(int caliber, string type)
        {
            var code = AmmoCode(caliber, type);
            return code == null ? (Line?)null : new Line(code, LineColor.NameBlue);
        }

        // ── 印表機晶片的短名──

        /// <summary>
        /// 決定 645 的表認得的晶片（ModuleDirectory 103～142 行的 36 種，照遊戲加進目錄的順序；近戰的 6 種在最後）。順序就是 Strings.Chips 的順序
        /// （csv 的 info_chip_*；.22 手槍兩種晶片共用 info_chip_pistol）。彈藥零件的 18 種晶片（ReloadDirectory）不在這裡：照產品讀遊戲的資料組（Reload）。
        /// 比對分大小寫（遊戲的 IsID 也是）。
        /// </summary>
        internal static readonly string[] ChipIds =
        {
            "printer_chip_pistol", "printer_chip_pistol_double", "printer_chip_makeshift_rds", "printer_chip_makeshift_toy_laser", "printer_chip_small_bottle",
            "printer_chip_internal_springs_improved", "printer_chip_empty_beer_bottle", "printer_chip_wine_bottle", "printer_chip_rds", "printer_chip_laser_sight",
            "printer_chip_silencer", "printer_chip_double_barrel_stock", "printer_chip_double_barrel_pistol_grip", "printer_chip_grip_express", "printer_chip_scope_compact",
            "printer_chip_scope_variable", "printer_chip_sight_ar_reflex", "printer_chip_barrel", "printer_chip_22_mag", "printer_chip_22_mag_ext",
            "printer_chip_22_mag_high", "printer_chip_10_mag", "printer_chip_10_mag_ext", "printer_chip_10_mag_high", "printer_chip_handmade_pistol_frame",
            "printer_chip_heavy_handmade_pistol_frame", "printer_chip_stinger_smg_frame", "printer_chip_decker_smg_frame", "printer_chip_gun_part", "printer_chip_double_barrel_shotgun",
            "printer_chip_box_cutter", "printer_chip_kitchen_knife", "printer_chip_hatchet", "printer_chip_kitchen_cleaver", "printer_chip_combat_knife",
            "printer_chip_combat_machete",
        };

        /// <summary>一次印 2 把 .22 手槍的晶片（晶片上「.22槍」「×2」兩行，印表機上一行「.22槍×2」）。</summary>
        internal const string PistolDoubleChipId = "printer_chip_pistol_double";

        /// <summary>紅點瞄準鏡的晶片：「顯示3D印表機晶片名稱」說明的例子。</summary>
        internal const string RdsChipId = "printer_chip_rds";

        /// <summary>可編程晶片（遊戲 ProgrammableChipHelper.IDENTIFIER）。</summary>
        internal const string ProgrammableChipId = "programmable_printer_chip";

        /// <summary>數量那段：8 種語言一樣，乘號是 U+00D7（遊戲的西文、中日文字型都有：西文版遊戲自己的「1-8×」也用它）。</summary>
        internal const string Times2 = "\u00D72";

        /// <summary>這個 identifier 在 ChipIds 的位置；認不得的、null 是 -1。不配置。</summary>
        internal static int ChipIndex(string identifier) => identifier == null ? -1 : Array.IndexOf(ChipIds, identifier);

        /// <summary>表認得的晶片：.22 手槍一次 2 把的是 Double，其他 Table；表裡沒有回 None（呼叫端再看是不是彈藥零件、認不得的）。</summary>
        internal static ChipLabel Table(Strings s, string identifier)
        {
            int i = ChipIndex(identifier);
            if (i < 0) return ChipLabel.None;
            return new ChipLabel(string.Equals(identifier, PistolDoubleChipId, StringComparison.Ordinal) ? ChipLabelKind.Double : ChipLabelKind.Table, s.Chips[i]);
        }

        /// <summary>
        /// 彈藥零件的晶片：彈頭寫子彈代碼（它會做成的子彈的口徑與種類，AmmoCode）、彈殼寫不帶種類的口徑（CaliberText）、底火只有字。
        /// 代碼、口徑組不出來（認不得的口徑或種類）或認不得的材料回 None（呼叫端退回產品名稱）。
        /// </summary>
        internal static ChipLabel Reload(ReloadPart p)
        {
            switch (p.Kind)
            {
                case ReloadKind.Projectile:
                {
                    var code = AmmoCode(p.AmmoCaliber, p.AmmoType);
                    return code == null ? ChipLabel.None : new ChipLabel(ChipLabelKind.Projectile, code);
                }
                case ReloadKind.Casing:
                {
                    var cal = CaliberText(p.Caliber);
                    return cal == null ? ChipLabel.None : new ChipLabel(ChipLabelKind.Casing, cal);
                }
                case ReloadKind.Primer: return new ChipLabel(ChipLabelKind.Primer, null);
                default: return ChipLabel.None;
            }
        }

        /// <summary>
        /// 遊戲 AmmoPressHelper.KIND_* 的字 → ReloadKind（火藥、用過的彈殼、認不得的是 None）。比對分大小寫（遊戲的 IsComponent 用 Equals）。
        /// </summary>
        internal static ReloadKind ReloadKindOf(string kind) => kind switch
        {
            "projectile" => ReloadKind.Projectile,
            "casing" => ReloadKind.Casing,
            "primer" => ReloadKind.Primer,
            _ => ReloadKind.None,
        };

        /// <summary>認不得的晶片：做出來的東西的遊戲名稱；拿不到（null、空白）回 None。控制字元換成空白（Rules.CleanName）。</summary>
        internal static ChipLabel Product(string gameName)
        {
            var name = Rules.CleanName(gameName);
            return name == null ? ChipLabel.None : new ChipLabel(ChipLabelKind.Product, name);
        }

        /// <summary>
        /// 晶片本身的行：由上往下「已有」（灰字 Strings.ChipHaveOne：中文和卡帶同一個字，英文與其他語言是一格放得下的短字；have 由呼叫端照三選一與擁有權算好）、名稱。
        /// 名稱都是淡藍（LineColor.NameBlue）、資訊框內容的字級、沒有前綴、長短一樣：
        /// - Table：一行、不換行（8 種語言的短名都照遊戲字型量過、放得進一格，tools/chip_widths.py；照「長名稱換行」的規則會把一個詞
        ///   從字母中間斷開，所以不換）。
        /// - Product：一行，比晶片寬時照「長名稱換行」換行（Line.Wrapping，和特殊模組的名稱一樣：遊戲的名稱長、有空白可以斷）。
        /// - Double：「.22槍」「×2」兩行。
        /// - Projectile：「彈頭」「.22AP」兩行；Casing：「彈殼」「10mm」兩行；Primer：「底火」一行。
        /// 字（彈頭、彈殼、底火、代碼）也不換行：一格寬的晶片本來就是兩行。都沒有時回 null。
        /// </summary>
        internal static List<Line> ChipLines(Strings s, ChipLabel label, bool haveOne)
        {
            if (label.Kind == ChipLabelKind.None && !haveOne) return null;
            var lines = new List<Line>(3);
            if (haveOne) lines.Add(new Line(s.ChipHaveOne, LineColor.Grey));
            switch (label.Kind)
            {
                case ChipLabelKind.Table:
                    lines.Add(new Line(label.Text, LineColor.NameBlue));
                    break;
                case ChipLabelKind.Product:
                    lines.Add(Line.Wrapping(label.Text, LineColor.NameBlue));
                    break;
                case ChipLabelKind.Double:
                    lines.Add(new Line(label.Text, LineColor.NameBlue));
                    lines.Add(new Line(Times2, LineColor.NameBlue));
                    break;
                case ChipLabelKind.Projectile:
                    lines.Add(new Line(s.ChipProjectile, LineColor.NameBlue));
                    lines.Add(new Line(label.Text, LineColor.NameBlue));
                    break;
                case ChipLabelKind.Casing:
                    lines.Add(new Line(s.ChipCasing, LineColor.NameBlue));
                    lines.Add(new Line(label.Text, LineColor.NameBlue));
                    break;
                case ChipLabelKind.Primer:
                    lines.Add(new Line(s.ChipPrimer, LineColor.NameBlue));
                    break;
            }
            return lines.Count > 0 ? lines : null;
        }

        /// <summary>
        /// 3D 印表機上插著的晶片寫成一行：Double 是「.22槍×2」（印表機 3×3 夠寬，不換行）；
        /// 彈藥零件的晶片是「彈頭 .22AP」「彈殼 10mm」（字與代碼中間一個半形空白，Claude 定的：只寫了 .22 手槍那個）、底火「底火」；
        /// Table、Product 照名稱。None 回 null（沒插晶片、沒選配方的可編程晶片，原因那行已經寫了）。
        /// </summary>
        internal static string MachineText(Strings s, ChipLabel label) => label.Kind switch
        {
            ChipLabelKind.Table => label.Text,
            ChipLabelKind.Product => label.Text,
            ChipLabelKind.Double => label.Text + Times2,
            ChipLabelKind.Projectile => s.ChipProjectile + " " + label.Text,
            ChipLabelKind.Casing => s.ChipCasing + " " + label.Text,
            ChipLabelKind.Primer => s.ChipPrimer,
            _ => null,
        };

        /// <summary>
        /// 印表機的晶片那一行（Rules.MachineLines 叫）：淡藍、資訊框內容的字級、比機器寬時照「長名稱換行」換行（Line.Wrapping；印表機 3×3，照理用不到）。
        /// 不是原因行（原因照舊第一行，晶片名在原因下面、剩幾天上面）。
        /// </summary>
        internal static Line MachineLine(string text) => Line.Wrapping(text, LineColor.NameBlue);

        /// <summary>
        /// 「已有」要不要問店裡：只問不是自己的晶片（商人、客人擺在桌上賣的、訂單的獎勵），自己的一律不寫，三選一是不顯示時也不問（照卡帶 AsksHaveOne）。
        /// 可編程晶片本身（programmable＝它是可編程晶片）被賣時不問、不標（取代「店裡有可編程晶片就標」：可編程晶片本來就預期要好幾片）；
        /// 自己的可編程晶片記住的配方照舊算進別的晶片的「已有」（ChipSet.Has 的「含可編程」不變）。
        /// </summary>
        internal static bool AsksHaveOne(bool owned, bool programmable, ChipHaveMode mode) => !owned && !programmable && mode != ChipHaveMode.Off;

        // ── 彈殼箱與用過的彈殼──

        /// <summary>
        /// 彈藥復裝機的零件裡要寫口徑的那兩種（遊戲 AmmoPressHelper.KIND_CASING「casing」的彈殼箱、KIND_USED_CASING「used_casing」的用過的彈殼；
        /// RELOAD_COMPONENT_KIND_STRING 的值，比對分大小寫）。彈頭（projectile）另外寫子彈代碼；火藥、底火不寫。
        /// </summary>
        internal static bool IsCasingKind(string kind) => kind == "casing" || kind == "used_casing";

        /// <summary>
        /// 彈殼箱、用過的彈殼那一行（取代「彈殼箱、用過的彈殼不寫」）：不帶種類的口徑（CaliberText：.22、10mm、12G、25mm，和晶片的「彈殼／10mm」同一組），
        /// 淡藍、沒有前綴、長短一樣、不換行；在「剩餘 N」（任何物品都有的使用次數那行）上面，和彈頭同一個位置。口徑是零件的 RELOAD_COMPONENT_CALIBER_INT；認不得的不寫。
        /// </summary>
        internal static Line? CasingLine(int caliber)
        {
            var cal = CaliberText(caliber);
            return cal == null ? (Line?)null : new Line(cal, LineColor.NameBlue);
        }

        /// <summary>
        /// 可編程晶片的記憶（遊戲 PROGRAMMABLE_CHIP_MEMORY_STRING：晶片的 identifier 用分號隔開，ProgrammableChipHelper.GetMemory）拆成一個一個；
        /// 空的段跳過（遊戲也是 Where(id.Length &gt; 0)）。null、空字串回空的。全店快照收集一次（StoreScan.HasChip），配置不要緊。
        /// </summary>
        internal static List<string> ParseMemory(string memory)
        {
            var ids = new List<string>();
            if (string.IsNullOrEmpty(memory)) return ids;
            foreach (var id in memory.Split(';'))
                if (id.Length > 0) ids.Add(id);
            return ids;
        }

        // ── 槍──

        internal const int StatCount = 6;

        /// <summary>六項的基礎值（GunHelper.InitGun；槍械模組上同名的 tag 是百分比，GunModHelper.InitGunMod）。順序照 GunStat。</summary>
        internal static readonly string[] BaseTags =
        {
            "GUN_FIREPOWER_TAG", "GUN_STYLE_TAG", "GUN_RELIABILITY_TAG", "GUN_RECOIL_TAG", "GUN_ERGONOMICS_TAG", "GUN_ACCURACY_TAG",
        };

        /// <summary>六項的目前值（GunHelper.UpdateCurrentGunStats 算好的）。順序照 GunStat。</summary>
        internal static readonly string[] CurrentTags =
        {
            "GUN_CURRENT_FIREPOWER_TAG", "GUN_CURRENT_STYLE_TAG", "GUN_CURRENT_RELIABILITY_TAG", "GUN_CURRENT_RECOIL_TAG", "GUN_CURRENT_ERGONOMICS_TAG", "GUN_CURRENT_ACCURACY_TAG",
        };

        /// <summary>槍械模組的固定加成（GunModHelper.InitGunModBaseStats）。順序照 GunStat；百分比是 BaseTags 那幾個同名的。</summary>
        internal static readonly string[] ModBaseTags =
        {
            "MOD_BASE_FIREPOWER_TAG", "MOD_BASE_STYLE_TAG", "MOD_BASE_RELIABILITY_TAG", "MOD_BASE_RECOIL_TAG", "MOD_BASE_ERGONOMICS_TAG", "MOD_BASE_ACCURACY_TAG",
        };

        /// <summary>
        /// 槍的狀態（遊戲 CATEGORY_EQUIPMENT_CONDITION 特徵的 ItemCondition.identifier，ItemConditionList.CreateEquipementCondition*）：全新、極佳、良好、一般、較差。
        /// 順序就是 Strings.GunConditions 的順序（csv 的 info_gun_condition_*，照抄遊戲的 mech_condition_equip_*）。
        /// </summary>
        internal static readonly string[] ConditionIds =
        {
            "equipment_condition_new", "equipment_condition_excellent", "equipment_condition_good", "equipment_condition_fair", "equipment_condition_poor",
        };

        /// <summary>良好在 ConditionIds 的位置：「顯示槍械狀態」說明的例子。</summary>
        internal const int GoodCondition = 2;

        /// <summary>狀態的 identifier 在 ConditionIds 的位置；認不得的、null 是 -1。</summary>
        internal static int ConditionIndex(string identifier) => identifier == null ? -1 : Array.IndexOf(ConditionIds, identifier);

        /// <summary>
        /// 一項的顏色（照遊戲 GunHelper.GetColor 的比法）：目前值比基礎值高綠（LineColor.Green）、低橘（Orange）、一樣白（遊戲是淡藍，定白）。
        /// </summary>
        internal static LineColor StatColor(int current, int baseValue) =>
            current > baseValue ? LineColor.Green : current < baseValue ? LineColor.Orange : LineColor.White;

        /// <summary>一項的字「火力 12」（前綴＋半形空白＋目前值，數字不受語系影響）包上顏色（FishRules.Colored：一行兩項顏色不同，要格式標籤）。</summary>
        static string StatCell(string prefix, int current, int baseValue) =>
            FishRules.Colored(prefix + " " + current.ToString(CultureInfo.InvariantCulture), StatColor(current, baseValue));

        /// <summary>
        /// 槍的資訊框，由上往下：狀態、消音器、口徑與大小（各自一個開關），然後六項三行（各自跟「顯示槍械數值」）：
        /// - 狀態：遊戲的字（Strings.GunConditions），白字（Claude 定的：遊戲提示框的狀態不另外上色）；比槍寬時照「長文字換行」換行（俄文、法文的字長）。
        /// - 消音器：1 簡易消音器、2 消音器（遊戲的物品名稱 item_silencer_makeshift_name、item_silencer_name），0 不寫；白字、照「長文字換行」換行（Claude 定的）。
        /// - 口徑與大小（1.13.0）：兩個都有時同一行兩欄（CaliberSizeRow：淡藍的口徑、白的「大小 14」，第二欄和六項的第二欄對齊）；
        ///   只有口徑時口徑自己一行（淡藍、沒有前綴、長短一樣、不換行），只有大小時照 1.12.0 的大小那行（SizeLine）。
        ///   口徑照 CaliberText（.22、10mm、12G、.45），認不得的當作沒有；大小 0 以下當作沒有。
        /// - 大小：「大小 14」（前綴是遊戲的 mech_gun_size，長短一樣，Claude 定的；Line.Prefixed，一格寬放不下時拆兩行，槍都很寬、照理用不到）。
        /// - 六項：兩項一行（火力／風格、可靠性／後坐力控制、人體工學／精準度），LineKind.Columns：第一欄與第二欄用 Rules.ColumnSeparator 隔開，
        ///   LabelRenderer 量好同一框所有兩欄的行第一欄最寬的寬，換成 TextMeshPro 的 &lt;pos&gt;（Rules.AlignColumns）。前綴照「前綴長短」（長的是兩個字的短詞，短的一個字），
        ///   長的放不下時整框換短（那套：Text 與 Short 不同，Rules.ChooseForm 照對齊後的寬判斷）。每一項自己的顏色（StatColor）。
        /// 都沒有時回 null。
        /// </summary>
        internal static List<Line> GunLines(Strings s, Display d, GunInfo g)
        {
            if (g == null) return null;
            var lines = new List<Line>(6);
            if (d.GunCondition && g.Condition >= 0 && s.GunConditions != null && g.Condition < s.GunConditions.Length)
                lines.Add(Line.Wrapping(s.GunConditions[g.Condition], LineColor.White));
            var suppressor = d.GunSuppressor ? SuppressorText(s, g.Suppressed) : null;
            if (suppressor != null) lines.Add(Line.Wrapping(suppressor, LineColor.White));
            string caliber = d.GunCaliber ? CaliberText(g.Caliber) : null;
            bool size = d.GunSize && g.Size > 0;
            if (caliber != null && size) lines.Add(CaliberSizeRow(s, caliber, g.Size));
            else if (caliber != null) lines.Add(new Line(caliber, LineColor.NameBlue));
            else if (size) lines.Add(SizeLine(s, g.Size));
            if (d.GunStats)
                for (int i = 0; i < StatCount; i += 2) lines.Add(StatRow(s, g, i));
            return lines.Count > 0 ? lines : null;
        }

        /// <summary>
        /// 口徑和大小同一行（1.13.0，示意圖 caliber-options-zh.png 的 B）：Line.Columns，第一欄口徑（淡藍 LineColor.NameBlue，和子彈的代碼同一個顏色）、
        /// 第二欄大小（白，字和 SizeLine 一樣「大小 14」），每一欄自己包 &lt;color&gt;。長短兩份都組（大小的前綴長短一樣，但 Rules.AlignColumns 對長、短各自對齊，
        /// 和六項的兩欄放在同一框時要跟著同一份）。六項關著時照樣兩欄（只對齊這一行）。
        /// 比槍寬時拆成口徑、大小兩行（Rules.SplitWideColumns，Claude 定的），不會害六項換成短前綴。
        /// </summary>
        internal static Line CaliberSizeRow(Strings s, string caliber, int size)
        {
            string value = size.ToString(CultureInfo.InvariantCulture);
            string first = FishRules.Colored(caliber, LineColor.NameBlue) + Rules.ColumnSeparator;
            return Line.ColumnsOrTwo(first + FishRules.Colored(s.GunSize + " " + value, LineColor.White),
                first + FishRules.Colored(s.Short.GunSize + " " + value, LineColor.White), caliber, s.GunSize, value);
        }

        /// <summary>消音那行的字：1 簡易消音器、2（以上）消音器，0 以下 null。</summary>
        internal static string SuppressorText(Strings s, int suppressed) =>
            suppressed >= 2 ? s.Suppressor : suppressed == 1 ? s.MakeshiftSuppressor : null;

        /// <summary>大小那行：「大小 14」，前綴長短一樣（Strings.GunSize）。</summary>
        internal static Line SizeLine(Strings s, int size)
        {
            string value = size.ToString(CultureInfo.InvariantCulture);
            return Line.Prefixed(s.GunSize, s.Short.GunSize, value);
        }

        /// <summary>
        /// 六項的一行：第 first 項與下一項，長前綴的寫法（s.GunStats）與短的（s.Short.GunStats）各一份，中間用 Rules.ColumnSeparator 隔開（Line.Columns）。
        /// </summary>
        static Line StatRow(Strings s, GunInfo g, int first)
        {
            int second = first + 1;
            string longText = StatCell(s.GunStats[first], g.Current[first], g.Base[first]) + Rules.ColumnSeparator
                + StatCell(s.GunStats[second], g.Current[second], g.Base[second]);
            var sh = s.Short;
            string shortText = StatCell(sh.GunStats[first], g.Current[first], g.Base[first]) + Rules.ColumnSeparator
                + StatCell(sh.GunStats[second], g.Current[second], g.Base[second]);
            return Line.Columns(longText, shortText);
        }

        // ── 槍械模組的加減──

        /// <summary>
        /// 一項往哪個方向改：百分比（GUN_*_TAG）或固定加成（MOD_BASE_*_TAG）有正的就是加、有負的就是減；遊戲的資料同一項的兩個正負一樣
        /// （雙管的槍托、手槍式握把只有固定加成）。萬一兩個正負不同（別的 mod 的零件），加、減兩行都寫那一項（Claude 定的：照實寫它兩邊都動）。
        /// </summary>
        internal static void Direction(int percent, int fixedBonus, out bool raises, out bool lowers)
        {
            raises = percent > 0 || fixedBonus > 0;
            lowers = percent < 0 || fixedBonus < 0;
        }

        /// <summary>
        /// 槍械模組的兩行：加的一行（綠）、減的一行（橘），每一項寫槍的前綴＋正負號，項目照遊戲提示框的順序（GunStat），一行裡不空格；
        /// 畫面上的負號是 ASCII 的「-」（和 mod 的 -8kJ 一樣，U+2212 遊戲字型不一定有）。沒有加（或沒有減）的那行不寫；都沒有回 null。
        /// 決定 685 起跟著「前綴長短」（取代一律短前綴）：Text 是 s 的前綴（長前綴時「風格+精準+」「工學-」、英文「Style+Acc+」「Ergo-」），
        /// Short 是 s.Short 的（「風+準+」「工-」、「ST+AC+」「ER-」）。和槍的六項同一套（Rules.ChooseForm）：長的有一行放不下就整框換短；
        /// 短的還放不下才照「長文字換行」換行（LineKind.Items：項目之間夾 Rules.ItemSeparator（零寬空格），換行只在項目之間斷，Rules.WrapItems；
        /// 換行在 ChooseForm、Rules.Rows 之後，換的是選好的那一份）。
        /// 特殊零件（special_mod 那 7 個）也一樣只寫加減、不寫名稱。percent、fixedBonus 是六項的百分比與固定加成（順序照 GunStat）。
        /// mode（1.13.0）：All 是上面這樣；BestOnly 只寫提高最多的那一項一行（BestStat；綠、長短兩份前綴，例如「精準+」「準+」），減的那行不寫，
        /// 沒有任何一項提高時回 null；Off 回 null（呼叫端本來就不叫）。
        /// </summary>
        internal static List<Line> ModLines(Strings s, int[] percent, int[] fixedBonus, GunModEffectsMode mode = GunModEffectsMode.All)
        {
            if (percent == null || fixedBonus == null || mode == GunModEffectsMode.Off) return null;
            string[] prefixes = s.GunStats, shorts = s.Short.GunStats;
            if (mode == GunModEffectsMode.BestOnly)
            {
                int best = BestStat(percent, fixedBonus);
                return best < 0 ? null : new List<Line>(1) { Line.Items(prefixes[best] + "+", shorts[best] + "+", LineColor.Green) };
            }
            string plus = null, minus = null, plusShort = null, minusShort = null;
            for (int i = 0; i < StatCount; i++)
            {
                Direction(i < percent.Length ? percent[i] : 0, i < fixedBonus.Length ? fixedBonus[i] : 0, out bool raises, out bool lowers);
                if (raises)
                {
                    plus = AppendItem(plus, prefixes[i] + "+");
                    plusShort = AppendItem(plusShort, shorts[i] + "+");
                }
                if (lowers)
                {
                    minus = AppendItem(minus, prefixes[i] + "-");
                    minusShort = AppendItem(minusShort, shorts[i] + "-");
                }
            }
            if (plus == null && minus == null) return null;
            var lines = new List<Line>(2);
            if (plus != null) lines.Add(Line.Items(plus, plusShort, LineColor.Green));
            if (minus != null) lines.Add(Line.Items(minus, minusShort, LineColor.Orange));
            return lines;
        }

        /// <summary>
        /// 「只寫最好的」寫哪一項（1.13.0）：固定加成（MOD_BASE_*_TAG）裡最大的正值那項；遊戲的 37 種查過，百分比排出來的名次和固定加成一樣（離線測試讀得到反編譯時也核對），
        /// 所以比固定加成就好。平手時：同分的裡面有風格以外的，就不選風格（風格和別項一樣高時讓位）；其他平手照遊戲提示框的順序（GunStat 的宣告順序）
        /// 取前面那項（前握把的後坐力控制與人體工學一樣高，寫後坐力控制）。固定加成沒有任何一項是正的、但百分比有正的（遊戲沒有這種，別的 mod 可能有）時，
        /// 改用百分比照同一套規則比（主線定的）。都沒有正的回 -1。不配置。
        /// </summary>
        internal static int BestStat(int[] percent, int[] fixedBonus)
        {
            int best = BestOf(fixedBonus);
            return best >= 0 ? best : BestOf(percent);
        }

        /// <summary>
        /// 一組六項裡最大的正值的位置（BestStat 用）：照 GunStat 的順序走，比目前的大就換；一樣大時只有目前選的是風格才換成這一項（風格讓位），
        /// 所以平手時風格以外的取前面那項。沒有正的回 -1。
        /// </summary>
        static int BestOf(int[] values)
        {
            if (values == null) return -1;
            int best = -1;
            int n = Math.Min(StatCount, values.Length);
            for (int i = 0; i < n; i++)
            {
                if (values[i] <= 0) continue;
                if (best < 0 || values[i] > values[best] || (values[i] == values[best] && best == (int)GunStat.Style)) best = i;
            }
            return best;
        }

        /// <summary>接一項（中間夾 Rules.ItemSeparator，畫出來看不到，換行時從這裡斷）。</summary>
        static string AppendItem(string line, string item) => line == null ? item : line + Rules.ItemSeparator + item;

        /// <summary>
        /// 說明的例子：變倍瞄準鏡（GunModDirectory.CreateScopeVariable：百分比 0/30/0/0/-20/40、固定 0/10/0/0/-10/20）。
        /// Tips 用它組長前綴的「風格+精準+」「工學-」（英文「Style+Acc+」「Ergo-」），和資訊框同一個組法。
        /// </summary>
        internal static readonly int[] ExampleModPercent = { 0, 30, 0, 0, -20, 40 }, ExampleModFixed = { 0, 10, 0, 0, -10, 20 };

        /// <summary>「顯示槍械大小」說明的例子。</summary>
        internal const int ExampleSize = 14;

        /// <summary>「顯示槍械口徑」說明的例子（1.13.0，{0}＝CaliberText 的「10mm」）。</summary>
        internal const int ExampleCaliber = Caliber10;
    }
}
