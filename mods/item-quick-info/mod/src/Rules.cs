using System;
using System.Collections.Generic;
using System.Globalization;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 標籤一行的顏色：平常白字；紅色是電不夠今晚用、贓物熱度（一律）、使用次數剩 0；
    /// 橘色是今晚不會動的原因、耐久度剩 1/4 以下、機器今晚的電力收支是負的；箱子與機器的自訂名稱淡藍色；
    /// 電池今晚會充多少電、機器今晚的電力收支是正的綠色。一行一種顏色。
    /// GameGreen、GameRed（1.6.0）＝遊戲提示框的 LightGreen (122,157,74)、LightRed (192,125,125)（RenderHandler.ColorPalette）：
    /// DNA 資料碟的特性照遊戲提示框的兩色（負面紅、其他綠），不是 mod 自己的警告色；老鼠的基因也用這兩色；
    /// 違禁品那行（1.12.0）是遊戲提示框的淺紅 GameRed。
    /// Grey（1.6.0 第 ③ 段）＝約 (150,150,150)：絕育的老鼠取代基因那行的「絕育」，最不搶眼、和其他字色都不撞。
    /// NameBlue＝和 Name 同一個淡藍 (140,230,240)，但不是名稱行（Line.IsName 只看 Name）：特殊模組的遊戲名稱寫在資訊框裡、
    /// 用資訊框內容的字級、照 Line.Wraps 換行，不像名稱行另外放名稱框、跟「名稱文字大小」。
    /// 加在最後：排版快取的 Key 用的是列舉的數字，前面的不動。
    /// </summary>
    enum LineColor { White, Red, Orange, Name, Green, GameGreen, GameRed, Grey, NameBlue }

    /// <summary>
    /// 排資訊框時要另外處理的行（LabelRenderer 認這個）：Normal＝一般的行；RechargerBattery＝充能器裡一顆電池的電量
    /// （高放不下時兩顆一行，Rules.PairRechargerRows）；Rich＝這行有格式標籤、沒有別的要另外處理（電那行的錢「-6₡」：數字後面接遊戲的信用點圖示，酒的價值、基因那行、動物好幾種顏色的行）。
    /// 資訊框的 TMP 平常關掉格式標籤（玩家取的名稱不能改到排版），只有 Line.RichText 的行打開（Rich 一定是；Male／Female 也可能是）：
    /// 內容全是 mod 自己組的，量字寬也照打開的狀態量。
    /// 顏色、前綴照舊看 Color、Prefix。1.4.0 第⑥段的主成分那行（MainLiquid）決定 178 拿掉了。
    /// ModuleBonus＝模組最高的那項加成（ModuleRules.BonusLine）：有這一行的資訊框不貼整個物品的左下角，
    /// 改貼模組形狀裡最長那一橫排的左下角，放不放得下也照那一塊的寬判斷（LabelRenderer.Put、Place）。
    /// Male、Female（1.6.0 第 ② 段）＝行首畫像素 ♂ ♀ 的行（魚的年齡體重那行；只開性別時字是空的）：符號不靠字型
    /// （西文字型沒有 ♂ ♀），LabelRenderer.SetRows 在行首放一張 IconArt 的圖、字往右讓出符號的寬，框寬也算進去。這種行沒有前綴、長短一樣，
    /// 不觸發 ChooseForm 的換短、拆兩行，也不換行。加在最後：排版快取的 Key 用的是列舉的數字。
    /// 有沒有格式標籤另外看 Line.RichText（1.6.0 第 ③ 段實測後）：Rich 一定有；行首畫 ♂ ♀ 的行同時有兩種顏色時
    /// （年齡體重白字＋HP 橘紅字「♀ 5天 350g HP 45%」）是 Male／Female 加上 RichText，種類與格式標籤各管各的。
    /// ModuleEffect＝模組的隨機效果一行（ModuleRules.EffectLine）：和 ModuleBonus 一樣讓資訊框擺到模組形狀選到的那一塊
    /// （LabelRenderer.HasModuleLine 兩種都認；沒有加成行、只有效果時也是），換行照 Line.Wraps。加在最後：排版快取的 Key 用的是列舉的數字。
    /// Columns（1.11.0 第二段）＝兩欄的行（槍的六項：兩項一行）：Text、Short 是「第一欄 Rules.ColumnSeparator 第二欄」，有格式標籤（每一項各自的顏色）。
    /// LabelRenderer 排之前量同一個框裡所有 Columns 行第一欄最寬的寬，把分隔換成 TextMeshPro 的 &lt;pos&gt;（Rules.AlignColumns），第二欄從同一個位置開始。
    /// 沒有前綴（不拆兩行）、長短的字不同（長的放不下時整框換短）、不換行。
    /// Items（1.11.0 第二段）＝一串項目的行（槍械模組的加減「風+準+」）：項目之間夾 Rules.ItemSeparator（零寬空格，畫出來看不到），
    /// 比物品寬時照「長文字換行」只在項目之間斷（Rules.WrapItems；照名稱的規則會把「風」「+」或「ST+A」「C+」斷開）。加在最後：排版快取的 Key 用的是列舉的數字。
    /// LiquidNameBefore、LiquidNameAfter（1.12.0）＝液體名稱和純度寫在同一行（Line.LiquidPair）：Before 是「水 98.5%」、After 是「98.5% 水」。
    /// 比物品寬時（不看「長文字換行」）拆成兩行（Rules.SplitLiquidNames），名稱那段再照「長文字換行」換行（只有認不得的液體：寫遊戲的全名，
    /// 短名表的不換，Line.NameWraps；這行本身不標 Wraps，拆了才換）。
    /// 沒有前綴、長短一樣，不觸發 ChooseForm 的換短、拆兩行（同一框的熱度、濾材這些有前綴的行不會被牽連）。加在最後：排版快取的 Key 用的是列舉的數字。
    /// Words＝換行時一個詞不從字母中間斷的行（酒瓶的「No water」「No berry」：一格寬，拆成兩行，一個詞還放不下就伸出去）；換不換照 Line.Wraps。
    /// 加在最後：排版快取的 Key 用的是列舉的數字。
    /// </summary>
    enum LineKind { Normal, RechargerBattery, Rich, ModuleBonus, Male, Female, ModuleEffect, Columns, Items, LiquidNameBefore, LiquidNameAfter, Words }

    /// <summary>
    /// 標籤的一行。有前綴的行（成品數、熱度、使用次數、耐久度、濾材、反應爐的完好度；液量、純度、電那行沒有前綴）另外帶短的寫法與拆兩行用的前綴、數值：
    /// 一格寬的物品放不下時，整個標籤先換短的（Short），有前綴的行還放不下再把每個有前綴的行拆成「前綴」「數值」兩行（LabelRenderer 量字寬後選，
    /// 判斷在 Rules.ChooseForm；只看換了會變窄的行）。沒有前綴的行（名稱、原因、電池電量、機器的電、剩幾天、純度…）Short 和 Text 一樣、Prefix 是 null，不拆；
    /// 剩幾天沒有前綴但長短的字不同（剩3天／3天），Short 是短的那個。
    /// </summary>
    readonly struct Line
    {
        /// <summary>照設定的前綴長短寫的字。</summary>
        public readonly string Text;
        /// <summary>短前綴的寫法（設定本來就是 Short 時和 Text 一樣）。</summary>
        public readonly string Short;
        /// <summary>拆兩行時的第一行（短前綴）；null＝這行不拆。</summary>
        public readonly string Prefix;
        /// <summary>拆兩行時的第二行（數值）。</summary>
        public readonly string Value;
        public readonly LineColor Color;
        /// <summary>排資訊框時要另外處理的行（充能器的電池、有格式標籤的錢）；一般的行是 Normal。</summary>
        public readonly LineKind Kind;
        /// <summary>
        /// 這行比物品寬時換行（1.6.0）：跟著「長名稱換行」（設定開著才換），每一行不超過物品寬、往上長（資訊框從左下角往上排），
        /// 不往右伸出去；設定關著時照舊一行、往右伸。和名稱的換行同一套規則（Rules.WrapName），LabelRenderer 照 Rules.WithWrappedLines 換。
        /// DNA 資料碟的特性、螢光莓的品質用；之後老鼠的基因那行也用。和 Kind 分開，有格式標籤的行也能換。
        /// 只用在沒有前綴的行（Prefix 是 null）：有前綴的行放不下時照決定 48 換短、拆兩行。
        /// </summary>
        public readonly bool Wraps;
        /// <summary>
        /// 這行有格式標籤（LabelRenderer 畫的時候、量字寬時打開 TMP 的格式標籤；其他行關著，玩家取的名稱照字面顯示）。
        /// LineKind.Rich 一定是 true；1.6.0 第 ③ 段實測後行首畫 ♂ ♀ 的行也可能是（Male／Female＋兩種顏色，Line.Colored）。
        /// 種類（Kind）照舊決定要另外怎麼排，看「打不打開格式標籤」一律看這個。
        /// </summary>
        public readonly bool RichText;
        /// <summary>
        /// 這行是原因（1.8.0）：機器今晚不會動的原因、水耕機的礦物質、循環水養殖系統濾材 ⚠ 的那行、飼料吃不到的原因、
        /// 動物籠的「耐久低」、反應爐的今晚爆炸。熱度（Rules.WithExtras）接在名稱與連在最上面的原因行下面，其他行都在熱度下面。
        /// 只在排行序時用（Rows 之後的行不看它）；不進排版快取的 Key（不影響怎麼畫）。
        /// </summary>
        public readonly bool IsReason;
        /// <summary>
        /// 數值拆成兩段的寫法：熱度那行有綠字（再包裝機今晚降的「-32」）時，ValueHead＝「100%」、ValueTail＝綠字那段
        /// （含 &lt;color&gt;）。拆兩行以後數值還放不下時（Rules.ChooseForm 回 LabelForm.SplitTail），Rules.Rows 把數值再拆成這兩行：「熱」「100%」「-32」。
        /// 其他行都是 null（伸出物品的字照舊）。
        /// 借用這兩個欄位的（都沒有前綴，SplitTail 碰不到）：液體名稱和純度同一行（LiquidPair，由上往下的兩段）；槍的口徑和大小同一行
        /// （ColumnsOrTwo，1.13.0：放不下時拆成兩行，口徑的字與「大小 Rules.ColumnSeparator 14」）。
        /// </summary>
        public readonly string ValueHead, ValueTail;
        /// <summary>
        /// 液體名稱和純度同一行（LiquidPair）拆兩行時，名稱那段照「長文字換行」換（1.13.0）：認不得的液體（遊戲的全名）是 true；
        /// 短名表認得的是 false，名稱那段和純度一樣不換、伸出去（大字時一格寬的瓶子不會切成「Wat」「er」）。其他行都是 false、用不到。
        /// 進排版快取的 Key（LabelRenderer.Key）：同一個字可能是短名也可能是別的 mod 的液體的全名，兩種排法不同。
        /// </summary>
        public readonly bool NameWraps;

        public Line(string text, LineColor color = LineColor.White) : this(text, text, null, null, color, LineKind.Normal, false, false, false) { }

        /// <summary>沒有前綴、但長短的字不同的行（剩幾天）：不拆。</summary>
        public Line(string text, string shortText, LineColor color = LineColor.White) : this(text, shortText, null, null, color, LineKind.Normal, false, false, false) { }

        Line(string text, string shortText, string prefix, string value, LineColor color, LineKind kind, bool wraps, bool rich, bool reason,
            string valueHead = null, string valueTail = null, bool nameWraps = false)
        {
            NameWraps = nameWraps;
            Text = text;
            Short = shortText;
            Prefix = prefix;
            Value = value;
            Color = color;
            Kind = kind;
            Wraps = wraps;
            RichText = rich || kind == LineKind.Rich;
            IsReason = reason;
            ValueHead = valueHead;
            ValueTail = valueTail;
        }

        /// <summary>原因行（IsReason）：沒有前綴、長短一樣，預設橘字（機器的原因、飼料吃不到、耐久低、礦物質）；今晚爆炸是紅字。</summary>
        public static Line Reason(string text, LineColor color = LineColor.Orange) => new Line(text, text, null, null, color, LineKind.Normal, false, false, true);

        /// <summary>
        /// 比物品寬時換行的原因行（酒瓶的缺水、缺莓）：和 Reason 一樣是橘字的原因，另外照「長文字換行」從空白換行、一個詞不切開（LineKind.Words）。
        /// 酒瓶一格寬，英文這類語言的「No water」整行伸出去會蓋到隔壁那瓶。機器的原因照舊不換（Reason）。
        /// </summary>
        public static Line ReasonWrapping(string text) => new Line(text, text, null, null, LineColor.Orange, LineKind.Words, true, false, true);

        /// <summary>同一行標成原因（IsReason）：濾材 ⚠ 那行這種本來就有前綴、另外組好的行。</summary>
        public Line AsReason() => new Line(Text, Short, Prefix, Value, Color, Kind, Wraps, RichText, true, ValueHead, ValueTail, NameWraps);

        /// <summary>
        /// 有前綴的行：「前綴 數值」。prefix 照設定的長短，shortPrefix 是短的那個（也是拆兩行時的第一行）。
        /// kind＝Rich 時數值裡有格式標籤：拆兩行時兩行都帶著 Rich，前綴那行沒有標籤，打開也一樣。決定 184 的錢那行（「電力 6₡」）用過，
        /// 決定 189 起錢那行沒有前綴（Line.Of）、現在沒有人傳 Rich；留著是因為 ChooseForm 的量法本來就照 Line.RichText 量（Rich 一定是 true），有前綴的 Rich 行也排得對。
        /// </summary>
        public static Line Prefixed(string prefix, string shortPrefix, string value, LineColor color = LineColor.White, LineKind kind = LineKind.Normal) =>
            new Line($"{prefix} {value}", $"{shortPrefix} {value}", shortPrefix, value, color, kind, false, false, false);

        /// <summary>
        /// 和 Prefixed 同一種行，整行的字先組好（text＝「前綴 數值」、shortText＝「短前綴 數值」）：違禁品那行（Rules.ContrabandLine）用 Strings 換語言時組好的字，不每次插值。
        /// </summary>
        public static Line PrefixedText(string text, string shortText, string shortPrefix, string value, LineColor color) =>
            new Line(text, shortText, shortPrefix, value, color, LineKind.Normal, false, false, false);

        /// <summary>
        /// 有前綴、數值又分兩段的行（熱度接綠字那行）：「前綴 head tail」，數值是「head tail」（Prefixed 同一種寫法）；tail 有格式標籤，
        /// 這行一律 Rich。拆兩行以後數值還放不下時，Rules.Rows 把數值再拆成 head、tail 兩行（ValueHead、ValueTail）。
        /// </summary>
        public static Line PrefixedWithTail(string prefix, string shortPrefix, string head, string tail, LineColor color) =>
            new Line($"{prefix} {head} {tail}", $"{shortPrefix} {head} {tail}", shortPrefix, head + " " + tail, color, LineKind.Rich, false, false, false, head, tail);

        /// <summary>沒有前綴、長短一樣、要另外處理的行（充能器的電池、電那行的錢）：和 new Line(text, color) 一樣不觸發換短、拆兩行。</summary>
        public static Line Of(string text, LineColor color, LineKind kind) => new Line(text, text, null, null, color, kind, false, false, false);

        /// <summary>
        /// 有格式標籤、沒有前綴、不換行的行（1.6.0 第 ③ 段實測後）：一行好幾段、各自的顏色（FishRules.Segments 組的）。
        /// kind 是 Normal 時當成 Rich（和以前的「狀態＋HP」一樣），是 Male／Female 時照舊畫行首的符號、另外打開格式標籤（RichText）。
        /// shortText＝短前綴的寫法（魚苗的天數「剩2天」／「2天」接 HP 時；其他和 text 一樣）。
        /// </summary>
        public static Line Colored(string text, string shortText, LineColor color, LineKind kind) =>
            new Line(text, shortText, null, null, color, kind == LineKind.Normal ? LineKind.Rich : kind, false, true, false);

        /// <summary>沒有前綴、長短一樣、比物品寬時換行的行（Wraps）：DNA 資料碟的特性、螢光莓的品質。</summary>
        public static Line Wrapping(string text, LineColor color, LineKind kind = LineKind.Normal) => new Line(text, text, null, null, color, kind, true, false, false);

        /// <summary>
        /// 兩欄的行（LineKind.Columns，槍的六項）：text 是長前綴的寫法、shortText 是短的，兩個都是「第一欄 Rules.ColumnSeparator 第二欄」、
        /// 每一欄自己包 &lt;color&gt;（整行的顏色是白、打開格式標籤）。沒有前綴、不換行；LabelRenderer 排之前換成 &lt;pos&gt;（Rules.AlignColumns）。
        /// </summary>
        public static Line Columns(string text, string shortText) => new Line(text, shortText, null, null, LineColor.White, LineKind.Columns, false, true, false);

        /// <summary>
        /// 兩欄的行，比物品寬時可以拆成兩行（1.13.0，槍的口徑和大小；Rules.SplitWideColumns）：head＝第一欄單獨一行時的字（NameBlue、不換行），
        /// prefix、value＝第二欄單獨一行時的前綴與數值（長短一樣，Prefixed）。後面三個只在真的拆的時候才組成行（平常不多配置行）。
        /// </summary>
        public static Line ColumnsOrTwo(string text, string shortText, string head, string prefix, string value) =>
            new Line(text, shortText, null, null, LineColor.White, LineKind.Columns, false, true, false, head, prefix + Rules.ColumnSeparator + value);

        /// <summary>
        /// 一串項目的行（LineKind.Items，槍械模組的加減）：項目之間夾 Rules.ItemSeparator，沒有前綴；text 是長前綴的寫法、shortText 是短的
        /// （跟著「前綴長短」：長的放不下時整框換短，Rules.ChooseForm）；選好的那一份比物品寬時照「長文字換行」在項目之間換行
        /// （Wraps；Rules.WithWrappedLines 認種類改用 WrapItems）。
        /// </summary>
        public static Line Items(string text, string shortText, LineColor color) => new Line(text, shortText, null, null, color, LineKind.Items, true, false, false);

        /// <summary>
        /// 液體名稱和純度同一行（Rules.LiquidLine 組）：nameFirst＝「顯示液體名稱」選純度前（「水 98.5%」，LiquidNameBefore），
        /// 不然是純度後（「98.5% 水」，LiquidNameAfter），中間一個半形空白。ValueHead、ValueTail 借來放拆兩行時由上往下的兩段（不是熱度那種數值的兩段：
        /// 這行沒有前綴，ChooseForm、Rows 的拆兩行只看 Prefix 不是 null 的行，碰不到這兩個欄位）：純度前是名稱在上、純度在下，純度後反過來。
        /// Wraps＝false（1.12.0 第一段審查後改）：這行本身不換行（放得下就整行，放不下一定先拆兩行，Rules.SplitLiquidNames）；拆出來的名稱那段是 Line.Wrapping，
        /// 才照「長文字換行」換。第一段標成 true 只為了讓排版知道可能要換行，副作用是長文字換行開著時沒拆的那行在 WithWrappedLines 又被多量一次；
        /// 改成 LabelRenderer.FillInfo 看 SplitLiquidNames 有沒有真的拆（回傳的不是原本的清單），拆了才叫換行。白字。
        /// nameWraps（1.13.0，Line.NameWraps）：拆出來的名稱那段要不要照「長文字換行」換，認不得的液體（遊戲的全名）才換，短名表的不換。
        /// </summary>
        public static Line LiquidPair(string name, string purity, bool nameFirst, bool nameWraps)
        {
            string upper = nameFirst ? name : purity, lower = nameFirst ? purity : name;
            string text = upper + " " + lower; // 長短一樣：同一個字串（每 0.25 秒每個容器組一次，不組兩份）
            return new Line(text, text, null, null, LineColor.White, nameFirst ? LineKind.LiquidNameBefore : LineKind.LiquidNameAfter,
                false, false, false, upper, lower, nameWraps);
        }

        /// <summary>液體名稱和純度同一行的那種行（LiquidPair）。</summary>
        public bool IsLiquidPair => Kind == LineKind.LiquidNameBefore || Kind == LineKind.LiquidNameAfter;

        /// <summary>
        /// 同一個顏色、同一種行，換成這個字（排好的一行：Rows、換行、兩顆一行用；沒有前綴）。換不換行（Wraps）也帶著：Rows 排好以後才換行。
        /// </summary>
        public Line WithText(string text) => new Line(text, text, null, null, Color, Kind, Wraps, RichText, IsReason);

        /// <summary>換好行的其中一段：同一個顏色、同一種行，不再換（WithWrappedLines 用）。</summary>
        public Line Piece(string text) => new Line(text, text, null, null, Color, Kind, false, RichText, IsReason);

        public bool IsName => Color == LineColor.Name;

        public override string ToString() => Color == LineColor.White ? Text : $"{Text}（{Color}）";
    }

    /// <summary>
    /// 一個標籤怎麼排：Normal＝照設定的前綴長短；Short＝整個標籤用短前綴；Split＝短前綴，而且有前綴的行拆成前綴、數值兩行。
    /// SplitTail＝Split，而且數值分兩段的行（Line.ValueTail：熱度接綠字）數值還放不下，再把綠字那段拆成第三行（「熱」「100%」「-32」）。
    /// </summary>
    enum LabelForm { Normal, Short, Split, SplitTail }

    /// <summary>
    /// 按鍵叫出資訊時名稱放哪裡（1.3.0 起只管資訊框顯示時）。設定的名稱是「名稱位置（資訊框顯示時）」。
    /// Top（預設）＝名稱自己一個框，貼在物品上緣、水平置中；Bottom（1.14.0）＝名稱自己一個框，貼在物品下緣、水平置中；
    /// InfoBox＝資訊框的第一行（之前的樣子；跟著資訊框在左下或左上）。不給 Center（資訊框從角落長出來，
    /// 會疊到中間的名稱）。只畫名稱時看 IdleNamePosition。1.14.0 在中間插了 Bottom（存的是名稱，舊的 Top、InfoBox 照讀）。
    /// 和 TextSize 一樣存名稱、下拉選單直接顯示名稱，改名要轉玩家設定檔裡的舊值（下一行）；宣告順序就是下拉選單的順序（Top 在前）。
    /// InfoBox 在 1.1.0 以前叫 Label：下拉選單直接顯示列舉名稱，Label 會和遊戲的標籤印表機（英文 Labeler）、提示框的 [Label] 混在一起；
    /// 玩家看得到的「標籤」1.1.0 起改叫資訊框。舊值 Label 由 Settings.MigrateNamePosition 轉成 InfoBox（判斷在 Rules.IsOldNamePosition）。
    /// </summary>
    enum NamePosition { Top, Bottom, InfoBox }

    /// <summary>
    /// 只畫名稱時（總是顯示名稱開著、沒按鍵叫出資訊，ShowState.Names）名稱放哪裡（1.3.0）。設定的名稱是「名稱位置（資訊框未顯示時）」。
    /// Top（預設）＝和按鍵時的 Top 一樣，名稱框的上緣中點對齊物品上緣的中點；Center＝名稱框的中心對齊物品的中心；
    /// BottomLeft＝只有名稱一行的框放在物品左下角，也就是 1.1.0～1.2.0 選 InfoBox 時常駐名稱的樣子。
    /// 那個狀態沒有資訊框，所以不叫 InfoBox。BottomLeft＋顯示時 InfoBox＝舊版選 InfoBox 的樣子（名稱留在同一個框，資訊加進來框往上長）。
    /// 1.14.0加 Bottom（同顯示時的 Bottom）與 TopLeft（只有名稱一行的框放在物品左上角，和 BottomLeft 同一種畫法）：兩個狀態選得到同一個位置，
    /// 按 Tab 時名稱才不會跳。BottomLeft、TopLeft 照這個設定自己的角，不看「資訊框位置」。
    /// 和 TextSize 一樣存名稱、下拉選單直接顯示名稱，名稱不要改；宣告順序就是下拉選單的順序（1.14.0 插在中間，存的是名稱，舊的照讀）。
    /// </summary>
    enum IdleNamePosition { Top, Center, Bottom, TopLeft, BottomLeft }

    /// <summary>
    /// 資訊框貼在物品的哪個角（1.14.0，設定 InfoBoxPosition）：BottomLeft（預設）＝左下角往上、往右長（1.13.x 的樣子）；
    /// TopLeft＝左上角往下、往右長。行的順序不變。和名稱位置、圖示位置各管各的：疊到時玩家自己改另外兩個。
    /// 存名稱，不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum InfoBoxPosition { BottomLeft, TopLeft }

    /// <summary>出門選背包的視窗的選項對回背包的結果（Rules.PairBackpackChoices）：配好了、數量對不上、有一對的圖不一樣。</summary>
    enum ChoicePairing { Paired, CountMismatch, LookMismatch }

    /// <summary>
    /// 這一輪名稱實際畫在哪（LabelRenderer 用，不存進設定；Rules.NamePlaceOf 從兩個名稱位置設定與顯示狀態換過來）：
    /// Top＝名稱框貼物品上緣置中（pivot (0.5,1)）；Center＝名稱框的中心對齊物品中心（pivot (0.5,0.5)）；
    /// Bottom（1.14.0）＝名稱框貼物品下緣置中（pivot (0.5,0)，往上長）；
    /// InfoBox＝名稱是資訊框的第一行（資訊框在哪個角另外看 LabelStyle.InfoCorner，Rules.InfoCornerOf；只畫名稱時就是只有名稱一行的資訊框，
    /// 也就是 BottomLeft、TopLeft）。
    /// </summary>
    enum NamePlace { Top, Center, Bottom, InfoBox }

    /// <summary>
    /// 名稱框（Top）怎麼閃右上角的狀態圖示（Rules.DodgeIcons）：None＝照常置中；Left＝在物品左緣到圖示框左緣之間置中；
    /// Below＝移到圖示下面、水平照常置中。1.14.0 名稱在下方（Bottom）閃右下角的圖示時上下顛倒：Below 是移到圖示「上面」（圖示的內側）。
    /// </summary>
    enum NameDodge { None, Left, Below }

    /// <summary>
    /// 名稱看哪個開關：機器（有電池槽、沒壞）照「顯示機器名稱」，有自己視窗的（箱子、背包、倉庫、沒有電池槽或壞掉的機器）
    /// 照「顯示箱子名稱」，其他物品（水桶、金屬錠…）照「顯示其他物品名稱」。按鍵的完整資訊（ItemReader.ReadBody）和常駐的名稱
    /// （ItemReader.ReadName）都用同一個分類（Rules.NameKindOf），開關關掉的那種兩邊都不畫，不會一邊畫一邊不畫。
    /// </summary>
    enum NameKind { Machine, Container, Item }

    /// <summary>
    /// 這一幀畫什麼：None＝都不畫；Names＝常駐（沒按鍵時：總是顯示名稱開著時的名稱，和狀態圖示選 Always 時的圖示，
    /// 1.4.0 起名稱關著、只有圖示時也是這個狀態）；Full＝完整資訊（按鍵）。判斷在 Rules.ShowStateOf，Runner 每幀照它切換。
    /// </summary>
    enum ShowState { None, Names, Full }

    /// <summary>狀態轉換時要做的事（Rules.TransitionOf）。</summary>
    readonly struct ShowTransition
    {
        public readonly bool Hide, RecomputeNow, FullStarted, FullEnded;

        public ShowTransition(bool hide, bool recomputeNow, bool fullStarted, bool fullEnded)
        {
            Hide = hide;
            RecomputeNow = recomputeNow;
            FullStarted = fullStarted;
            FullEnded = fullEnded;
        }
    }

    /// <summary>
    /// 機器今晚不會動的原因。
    /// NoModule：印表機的晶片要的模組沒裝（CanStart 不成立）；Blocked：DNA 編輯器有計畫但被擋（blockedReason）。
    /// NoPower：缺電（取代以前的「電不夠不算原因」）：沒有別的原因、今晚會跑、電那行紅字（電不夠今晚用）時才是
    /// （MachineLogic.WithPower）。「顯示電量」關掉時紅字看不到，沒有這個原因就沒有地方告訴你這台今晚不會動。
    /// NoRecipe：印表機插著沒選配方的可編程晶片（遊戲 101-Rev2 起每晚要晶片有 PROGRESS_ITEM_TAG 才開始，空白的可編程晶片沒有）。
    /// NoProjectile、NoPowder、NoCasing、NoPrimer：彈藥復裝機開不了新的一發時缺哪一樣（MachineLogic.AmmoShortage）。
    /// NoStolen：再包裝機旁邊沒有碰到的自己的贓物。
    /// 加在最後：其他原因的順序不動（Strings.ReasonText 照名稱對，不靠順序）。
    /// </summary>
    enum Reason { None, NoInput, NoChip, NoCard, NoSeed, NoDisk, NoWater, NoContainer, OutputFull, MaxPurity, NoModule, Blocked, NoPower, NoRecipe, NoProjectile, NoPowder, NoCasing, NoPrimer, NoStolen }

    /// <summary>
    /// 字級設定。存進 ModConfig 的是這幾個名稱（設定視窗的下拉選單直接顯示名稱、不經過翻譯，所以用英文，
    /// 說明裡寫中文對照）。改名會讓玩家的設定讀不回來，不要改。「文字大小」「名稱文字大小」共用。
    /// ExtraLarge（特大）是 1.3.0 加的，加在最後：舊的三個名稱、順序都不動，下拉選單照宣告順序由小到大。
    /// </summary>
    enum TextSize { Small, Medium, Large, ExtraLarge }

    /// <summary>
    /// 每行前面的字：短＝一個字、一個字母（成、熱；Out、H），長（預設）＝中文用詞、英文三四個字母的縮寫
    /// （成品、熱度；Output、Heat）。電那行的「電、電力；E、Pwr」決定 189 拿掉。和 TextSize 一樣存名稱、下拉選單直接顯示名稱，名稱不要改；
    /// 宣告順序就是下拉選單的順序（ModConfig.DefineEnum 用 Enum.GetNames），使用者要 Short 在前。
    /// </summary>
    enum PrefixStyle { Short, Long }

    /// <summary>
    /// 按鍵方式：Hold（預設）＝按住顯示、放開消失；Toggle＝按一下顯示、再按一下消失。
    /// 和 TextSize 一樣存名稱、下拉選單直接顯示名稱，名稱不要改；宣告順序就是下拉選單的順序（Hold 在前）。
    /// </summary>
    enum KeyMode { Hold, Toggle }

    /// <summary>一個液體容器讀到的資料（ItemReader 從遊戲讀，這裡只負責排成字）。</summary>
    sealed class WaterInfo
    {
        /// <summary>總量與容量，單位 µl（遊戲的液體份數；÷1000 是 ml）。</summary>
        public int VolumeUl, CapacityUl;
        /// <summary>遊戲提示框顯示精確 ml 的條件：有刻度的容器或「資深化學家」（Rev11 起寫死成一律成立，Rev12 照舊）。不成立時顯示估計。</summary>
        public bool ExactVolume;
        /// <summary>
        /// 純度，萬分比：量最多的那種液體佔總量的比例（MainLiquidPick.Ratio）。主成分是水時就是遊戲的水質
        /// （WaterHelper.GetWaterPurity 是同一個算法：水 × 10000 ÷ 總量，無條件捨去）；酒精 70%、水 30% 的瓶子是 7000。
        /// 一律是真實的成分。容器是空的時候不用。
        /// </summary>
        public int Purity;
        /// <summary>
        /// 掃描器頁「要求有水質掃描器」勾著又沒有水質掃描器或成分光譜儀：不寫純度那行（不寫「?」），液量那行照舊。
        /// ItemReader.HidePurity 照 ReadContext 填（純度那行本來就要寫的時候才去問全店）；離線測試直接設。
        /// 1.12.0 起液體名稱也看它（成分看不到時名稱也不寫）。
        /// </summary>
        public bool PurityHidden;
        /// <summary>
        /// 主成分（純度算的那一種，MainLiquidPick.MainIndex）是哪種液體（1.12.0）：遊戲的 Liquid.identifier（SetIdentifier 的值，例如 water、microbe）
        /// 與遊戲的名稱 Liquid.displayName（認不得的液體才用，遊戲 102 起換語言時會重填，101 停在啟動時的語言）。都是遊戲那份字串本身，不另外配置。
        /// 容器是空的時候是 null。
        /// </summary>
        public string MainId, MainName;
    }

    /// <summary>
    /// 一個容器裡量最多的那種液體佔多少（ItemReader.ReadWater 照遊戲的液體清單 Liquid.Liquids 一種一種 Add，離線測試直接餵）：
    /// 一邊加總量（和遊戲 WaterHelper.GetTotalVolume 同一個加法），一邊記最多的那一種的量與它是第幾個加的（MainIndex）。
    /// 平手時先加的贏（嚴格大於才換）：照遊戲的清單加，就是清單前面的贏，水在第一個，所以和水一樣多算水（決定 152、172 的平手規則；
    /// 1.12.0 起要寫是哪種液體，平手取哪一種又有差了）。預設值是什麼都還沒加。
    /// </summary>
    struct MainLiquidPick
    {
        /// <summary>全部液體加起來（µl）、最多的那一種的量（µl）。</summary>
        public int Total, Main;
        /// <summary>最多的那一種是第幾個加的（從 0 起；Main 是 0 時沒有意義）、已經加了幾種。</summary>
        public int MainIndex, Count;

        /// <summary>加一種液體的量（µl）。</summary>
        public void Add(int part)
        {
            Total += part;
            if (part > Main)
            {
                Main = part;
                MainIndex = Count;
            }
            Count++;
        }

        /// <summary>有主成分嗎（至少一種液體的量大於 0）。</summary>
        public bool HasMain => Main > 0;

        /// <summary>
        /// 主成分佔總量的萬分比：主成分 × 10000 ÷ 總量，無條件捨去，用 long 算（µl 乘 10000 會超過 int）。和遊戲 GetWaterPurity 同一個算法，
        /// 主成分是水時結果一樣。總量 0 以下回 0（空的容器不寫這行）。
        /// </summary>
        public int Ratio => Total <= 0 || Main <= 0 ? 0 : (int)((long)Main * 10000L / Total);
    }

    /// <summary>
    /// 裝濾材的東西裡的濾材：水罐（FILTER_CONTAINER_TAG，一格）、循環水養殖系統（4 個濾水器格）。
    /// 只算有耐久的 WATER_FILTER（DURABILITY_TAG、上限 &gt; 0）：紫外線燈 uv_filter 沒有耐久，不算濾材，不進加總、也不算「有裝」。
    /// 耐久照決定 34 讀（看得到才讀真值，不然讀標示的值；和單獨的濾材那行同一套）。ItemReader.AddFilter 一個一個加進來。
    /// 耐久的特徵提示框看不到的濾材（和單獨的濾材那行一樣照 Rules.FeatureVisible）算「有裝」，但不進加總與上限加總（AddHidden）：
    /// 不洩漏藏起來的值。現在的遊戲沒有這種濾材，是為了和單獨的濾材那行一致。
    /// </summary>
    sealed class FilterInfo
    {
        /// <summary>裝了幾個算數的濾材（含耐久看不到的）。0＝沒裝（寫「沒濾材」）。</summary>
        public int Count;
        /// <summary>其中耐久看得到、進了加總的有幾個。Count &gt; 0 而這個是 0＝裝著的全都看不到耐久：那行不畫、不依耐久警告。</summary>
        public int Shown;
        /// <summary>看得到的濾材耐久的加總、上限的加總（橘字看「加總 ≤ 上限加總的 1/4」）。</summary>
        public long Sum, MaxSum;

        /// <summary>加一個耐久看得到的濾材：value＝要顯示的耐久（負數當 0），max＝上限（呼叫端已經擋掉 ≤ 0 的）。</summary>
        public void Add(int value, int max)
        {
            Count++;
            Shown++;
            if (value > 0) Sum += value;
            if (max > 0) MaxSum += max;
        }

        /// <summary>加一個耐久看不到的濾材：算有裝，不進加總、上限加總。</summary>
        public void AddHidden() => Count++;

        /// <summary>
        /// 這缸用不到濾材：循環水養殖系統的魚缸裡有活的，而且每一個都認得出種類、都不怕髒水（FishSpecies.ignoresWaste，
        /// 現在只有陰溝羅非魚，含牠的魚卵、魚苗）。廢棄物只影響魚的健康，這種缸裝濾材只是白白消耗耐久。
        /// MachineRules.Read 照 MachineRules.TankWasteOf 的結果填（一台一輪只判斷一次；判斷本身在 MachineLogic.AddStock、FiltersNotNeeded）；水罐一律 false。
        /// 狀態圖示與資訊框都從這一個欄位來，不會一邊算 ⚠、一邊不算：
        /// 不算 ⚠ 的理由（Warning；圖示與資訊框的行序都經過 MachineLogic.RasFilterWarning）、沒裝不寫「沒濾材」（HasLine）、裝了一律白字（Rules.FilterLine）。
        /// 只在它會改變結果時才走魚缸填（StockMatters）；不填時是 false，結果和填了一樣。
        /// </summary>
        public bool NotNeeded;

        /// <summary>
        /// 濾材那行畫不畫：沒裝（「沒濾材」）或至少一個看得到耐久就畫；裝著的全都看不到耐久時不畫（沒有能寫的數字，也不能寫「沒濾材」）。
        /// 這缸用不到濾材（NotNeeded）時沒裝也不畫：「沒濾材」不是問題，不佔一行。
        /// </summary>
        public bool HasLine => Count == 0 ? !NotNeeded : Shown > 0;

        /// <summary>看得到的耐久加總是 0（那行是紅字「濾材 0」）。裝著的全都看不到耐久時不算：不依藏起來的值警告。</summary>
        public bool UsedUp => Shown > 0 && Sum <= 0;

        /// <summary>
        /// 循環水養殖系統的警告（有活魚時 MachineLogic.RasIcon 看）：沒裝，或看得到的耐久加總是 0。
        /// 這缸用不到濾材（NotNeeded）時不算。
        /// 水罐不看這個：沒裝不警告，只看 UsedUp（MachineLogic.PitcherStatus）。
        /// </summary>
        public bool Warning => !NotNeeded && (Count == 0 || UsedUp);

        /// <summary>
        /// NotNeeded 會不會改變結果（MachineRules.Read 看它決定要不要走魚缸）：沒裝（「沒濾材」與 ⚠），
        /// 或看得到的耐久加總 ≤ 上限加總的 1/4（紅字、橘字，含加總 0 的 ⚠）。濾材正常（白字、不警告）、全都看不到耐久（沒有那行、不警告）時不會，
        /// 不用每 0.25 秒走一遍魚缸。條件和 Rules.FilterLine 的顏色同一套。
        /// </summary>
        public bool StockMatters => Count == 0 || (Shown > 0 && Math.Max(0L, Sum) * 4 <= MaxSum);
    }

    /// <summary>
    /// 機器的電池槽裡放了什麼：有容量的電池（電那行寫剩多少）、空的（或不是電源的東西）、電流轉換器（電那行寫錢）、
    /// 其他容量 0 的電源（超科技能源單元、別的 mod 的）。電那行只有前兩種會寫（Rules.AddPower），其他不寫；供不供得了照舊算進紅字的判斷
    /// （Insufficient：缺電、⚠）。1.4.0 第⑦段以前後兩種合成「外部」（External，寫「電 外部」）。
    /// </summary>
    enum PowerKind { Battery, Empty, Converter, NoStorage }

    /// <summary>一台機器讀到的資料（MachineRules 從遊戲讀、MachineLogic 判斷，這裡排成字）。</summary>
    sealed class MachineInfo
    {
        /// <summary>玩家取的名稱（GeneralHelper.GetCustomName，沒取名是 null）。</summary>
        public string Name;
        /// <summary>
        /// 裝水的機器（淨水器、水分收集器、蒸餾器、水耕機、循環水養殖系統）水格裡那瓶水；沒有就 null。
        /// </summary>
        public WaterInfo Water;
        /// <summary>
        /// 有進度的機器運作中，或今晚會開始：目前／目標是遊戲的點數（今晚開始的目前是 0、目標是遊戲開始時會設的），
        /// 每晚點數是 CURRENT_PROCESSING_SPEED_TAG（遊戲每晚 MachineProgressHelper.ContinueProgressTypeMachine 加上去，開始的那晚也加）。
        /// 標籤上只寫剩幾天（Rules.DaysLeft）。
        /// </summary>
        public bool HasProgress;
        public int ProgressCurrent, ProgressTarget, ProgressSpeed;
        /// <summary>
        /// 彈藥復裝機的彈藥天數（MachineLogic.AmmoLoadDays）：材料全部用完要幾晚，今晚會跑、裝填做得了（在裝一發或挑得到今晚開始的一發）、
        /// 「顯示進度」開著時 MachineRules 才填，其他是 0；MachineLogic.AmmoDaysCap＝超過 99 天（寫 99+）。
        /// 剩 1 天也寫；今晚電夠才寫那行（Rules.MachineLines 看 PowerStopsTonight）。其他機器的剩幾天照舊走 HasProgress。
        /// 明寫初始值：離線測試只編這個檔、不編指派它的 MachineRules.cs（CS0649）。
        /// </summary>
        public long AmmoDays = 0;
        /// <summary>
        /// 彈藥復裝機的清洗還要幾天（MachineLogic.AmmoCleaningDays）：今晚會跑、會清洗、「顯示進度」開著時 MachineRules 才填，其他是 0。
        /// 剩 1 天也寫、今晚電夠才寫那行（Rules.MachineLines；裝填缺料的原因不擋清洗，所以不看 StopsTonight 的原因那一半，看 PowerStopsTonight）。
        /// </summary>
        public long CleaningDays = 0;
        public Reason Reason;
        /// <summary>
        /// 第二行原因：只有彈藥復裝機會有。今晚只有清洗要做（裝填缺料）而電不夠時，Reason 是缺電（整台共用、在最上面），
        /// 這裡是裝填缺哪一樣（缺火藥…），寫在缺電下面（MachineLogic.Judge 填）。其他時候 None。
        /// </summary>
        public Reason SecondReason = Reason.None;
        /// <summary>
        /// 第三行原因（1.14.0）：「顯示原因」選最多 3 個時才可能有（MachineLogic.Judge 填）；彈藥復裝機的清洗＋缺電那種是缺電、缺的第一樣、缺的第二樣。
        /// 1.14.0 起 SecondReason 也用在最多 2／3 個的第二個原因。其他時候 None。
        /// </summary>
        public Reason ThirdReason = Reason.None;
        /// <summary>輸出區的成品數（堆疊數量加起來，進料斗、出料斗不算）。0＝沒有或沒有輸出區，不顯示。</summary>
        public int OutputCount;
        public PowerKind Power;
        /// <summary>電池剩多少 kJ。紅字（Insufficient）由 MachineRules 算好。</summary>
        public int Energy;
        /// <summary>
        /// 電池的容量（kJ，power_source_item_max_energy；PowerKind.Battery 時才有）。kJ 時不顯示；「電量單位」選 % 時拿來算佔多少（Rules.ChargePercent）。
        /// 1.13.x 以前不記。明寫初始值：離線測試只編這個檔、不編指派它的 MachineRules.cs（CS0649）。
        /// </summary>
        public int Capacity = 0;
        /// <summary>
        /// 電流轉換器（PowerKind.Converter）的錢，不含信用點圖示：每晚耗電的機器是今晚的電費（Rules.Credits，「6」「7.5」），
        /// 白天按次用電的是用一次的價錢（「6/8/14」，Rules.CreditList）；電那行前面加負號、後面接圖示（Rules.CostText）。null＝今晚沒電
        /// （轉換器關著、停電、服務今晚不會啟用；白天按次的只看關著、停電）或沒有能寫的價錢：不寫電那行。
        /// 只在「顯示機器電量」開著時讀（只畫圖示的那一輪、全店快照不組字串）。
        /// </summary>
        public string PowerCost;
        /// <summary>
        /// 電不夠今晚用（電那行紅色）：照遊戲提示框「INSUFFICIENT ENERGY」的判斷（MachineryHelper.CreatePowerInsufficientTooltip），
        /// 但電池的電量用「現在＋今晚機器用電前一定會充進來的」算，今晚不扣電的（高級渦輪增壓器儲能滿了、Deal Maker）不判斷
        /// （MachineRules.ReadPower）。紅字＝今晚缺電：沒有別的原因、今晚會跑時 Reason 是 NoPower。
        /// 沒有電那行的時候（電池槽空、轉換器今晚沒電、超科技供不了）照樣算：缺電、⚠、藏剩幾天都看它，只是沒有紅字可畫。
        /// </summary>
        public bool Insufficient;
        /// <summary>
        /// 機器電池槽裡那顆電池今晚的電力收支（kJ，今晚過完的電量 − 現在的電量，可以是負的；Rules.TonightNet 算）：收入照上限扣好，
        /// 支出是今晚會扣的耗電。0＝不變，不顯示。電流轉換器、容量 0 的電源、電池槽空的不算（一直是 0）。
        /// </summary>
        public int TonightNet;
        /// <summary>
        /// 收支是負的時候，照這樣下去電池含今晚還能完整扣幾晚（Rules.NightsLeft 算；Rules.NightsCap＝超過 99，寫 99+）。
        /// 0＝沒算（收支不是負的、收支那行關著）或一晚都扣不了，不寫天數。
        /// </summary>
        public int NightsLeft;
        /// <summary>
        /// 循環水養殖系統 4 個濾水器格裡的濾材：機器裡的水後面一行（開關照「顯示耐久度」；沒濾材、加總 0 時移到原因後面）。
        /// 其他機器、讀不到濾水器格時是 null（沒有這行）。
        /// </summary>
        public FilterInfo Filters;
        /// <summary>
        /// 水耕機的礦物質：「水培礦物質範圍警告」作用時才讀（ReadContext.MineralShown：再加上掃描器頁兩格的條件；不管今晚會不會跑），
        /// 範圍外時原因那行後面加一行橘字（Rules.MachineLines）。關著、其他機器、沒種子、沒水時是什麼都沒有（Result 是 Ok）。
        /// </summary>
        public MineralCheck Mineral;
        /// <summary>
        /// 狀態圖示（MachineLogic.Status）：這一輪要畫圖示時才算（ReadContext.Icons），不然是什麼都沒有。
        /// 只有機器自己的部分：循環水養殖系統裡動物的部分另外在 AnimalStatus。
        /// </summary>
        public ItemStatus Status;
        /// <summary>
        /// 循環水養殖系統裡動物的部分：缸裡魚的 ⚠ ✓（FishRules.Icons，鱘魚懷卵的 ✓）與飼料的 ⚠，原始的（還沒套三個開關與「在箱子上顯示動物圖示」）。
        /// 要畫圖示、今晚會跑時才算（MachineRules.Read）；其他機器是什麼都沒有。畫的時候 IconSettings.WithAnimals 和 Status 合併，
        /// 全店快照算進箱子表動物那一邊的 ⚠ ✓（BoxSummary.AddRasAnimal）。
        /// 明寫初始值：離線測試只編這個檔、不編指派它的 MachineRules.cs，不寫的話會有「從未指派」的警告（CS0649）。
        /// </summary>
        public ItemStatus AnimalStatus = default;
        /// <summary>
        /// 循環水養殖系統插槽裡的自動屠宰機：屠宰機自己的 ✓（MachineLogic.OtherStatus：自己的、今晚會跑、輸出區有東西），原始的
        /// （還沒套「顯示完成圖示」與「在箱子上顯示機器圖示」）。要畫圖示、養殖系統今晚會跑時才算（MachineRules.Read）；其他機器、沒裝屠宰機時是什麼都沒有。
        /// 畫的時候 IconSettings.WithButcher 照機器那一邊換算再合併；全店快照算進箱子表機器那一邊的 ✓（BoxSummary.AddRasButcher，不多算一台）。
        /// 明寫初始值：離線測試只編這個檔、不編指派它的 MachineRules.cs（CS0649）。
        /// </summary>
        public ItemStatus ButcherStatus = default;
        /// <summary>
        /// 循環水養殖系統插槽裡的自動屠宰機輸出區的成品數（和 OutputCount 同一套算法）：「顯示輸出區的成品數」開著時才讀，不管今晚會不會跑、
        /// 是誰的都寫（和機器自己的成品數一樣）。不併進 OutputCount：OutputCount 是養殖系統自己的 ✓（MachineLogic.Status）的依據，併進去的話屠宰機的 ✓
        /// 就只跟「顯示完成圖示」、不跟「在箱子上顯示機器圖示」。0＝沒有或沒裝，不顯示。明寫初始值（CS0649，同上）。
        /// </summary>
        public int ButcherOutput = 0;
        /// <summary>
        /// 高級、超科技渦輪增壓器的儲能與就緒（MachineRules.ReadTurbo）：還要幾晚、存了幾次（Rules.MachineLines 的 AddTurbo）、
        /// 高級的還撐幾天（Rules.TurboNights）。其他機器是 null。
        /// </summary>
        public TurboInfo Turbo;
        /// <summary>
        /// 循環水養殖系統的飼料（1.6.0 第 ④ 段，MachineRules 照「顯示飼料」組好）：今晚吃不到的原因（橘字，排在機器自己的原因、
        /// 礦物質後面、⚠ 的濾材前面）與熱量那行（濾材後面、剩幾天前面）。混養缸（肉食魚與不是肉食的魚都有）熱量寫兩行：FeedLine 是肉、FeedLine2 是飼料
        /// （肉在前）；其他時候只有 FeedLine。其他機器、「顯示飼料」是不顯示時是 null；只有警告時沒有熱量的行。
        /// </summary>
        public Line? FeedReason, FeedLine, FeedLine2;
        /// <summary>
        /// 模組編程器的可用次數：「充能」前綴後面的數值，一般版「3/6」、超科技版「8」（Rules.ProgrammerChargeValue；MachineRules 照「顯示模組編程器」組好），
        /// 那行是「充能 3/6」（Rules.ChargeLine，跟著前綴長短）。和剩幾天、成品數同一層，在收支、電上面（Rules.MachineLines）。
        /// 0 次也寫；客人的、不在店裡的也寫（它身上存的事實）。其他機器、開關關著、只畫圖示的那一輪（Display 是全關的一份）是 null。
        /// 明寫初始值：離線測試只編這個檔、不編指派它的 MachineRules.cs（CS0649）。
        /// </summary>
        public string ProgrammerCharges = null;
        /// <summary>
        /// 3D 印表機插著的晶片的名稱（FirearmRules.MachineText 組好的一行：「紅點」「.22槍×2」「彈頭 .22AP」）：「顯示3D印表機晶片名稱」開著、
        /// 是 3D 印表機（MachineKind.Printer）時 MachineRules 才填；沒插晶片、插著沒選配方的可編程晶片、認不得又拿不到產品名稱的是 null（不寫那行）。
        /// 不看今晚會不會跑、是不是自己的（它身上存的事實）。明寫初始值：離線測試只編這個檔、不編指派它的 MachineRules.cs（CS0649）。
        /// </summary>
        public string ChipName = null;
        /// <summary>
        /// 密碼解序器那行（1.12.0，ModuleRules.CryptoChipText 的字「指揮」「Cmd」）：解序中是會寫哪種門卡（機器自己記的那份），
        /// 沒在解序時是晶片格裡的晶片。「顯示密碼解序器晶片種類」開著、是解序器（MachineKind.Desequencer）時 MachineRules 才填；
        /// 沒在解序、晶片格沒有晶片時，或認不得的晶片、門卡（別的 mod 的）是 null（不寫那行）。解序中拿走晶片時照樣寫機器記的門卡。
        /// 不看今晚會不會跑、是不是自己的（它身上存的事實）。明寫初始值：離線測試只編這個檔、不編指派它的 MachineRules.cs（CS0649）。
        /// </summary>
        public string DesequencerChip = null;
    }

    /// <summary>有電池槽的渦輪增壓器：高級（turbo_booster_adv）、超科技（turbo_booster_hypertech）。一次性的不是機器，不在這裡。</summary>
    enum TurboKind { Advanced, Hypertech }

    /// <summary>
    /// 一顆高級或超科技渦輪增壓器（MachineRules.ReadTurbo 從遊戲讀）。
    /// </summary>
    sealed class TurboInfo
    {
        public TurboKind Kind;
        /// <summary>儲能（CURRENT_CHARGE_TAG；新的沒有這個 tag，讀起來 0）。超科技滿 15 以後照樣往上存，存了幾次＝儲能 ÷ 15。</summary>
        public int Charge;
        /// <summary>就緒（TURBO_READY_TAG：遊戲判斷能不能用只看它）。</summary>
        public bool Ready;
        /// <summary>每晚充多少：高級固定 5（MachineTurboBoosterAdv.POWER_USE），超科技是充能速度（HYPERTECH_CHARGE_RATE_TAG，≤ 0 當 5，照遊戲 GetHypertechChargeRate）。</summary>
        public int Rate;
        /// <summary>今晚會跑（StoreScan.RunsTonight：自己的、在店裡各區）：客人的、不在店裡的今晚不充，不寫還要幾晚。MachineRules 判斷完才填。</summary>
        public bool RunsTonight;
    }

    /// <summary>
    /// 酒瓶（wine_bottle，ItemReader.ReadWine 從遊戲讀）：WINE_CONTAINER_STATE 0 空瓶、1 發酵中、2 釀好（WineHelper.IsFinishedWine）。
    /// </summary>
    sealed class WineInfo
    {
        public int State;
        /// <summary>發酵中：遊戲提示框寫剩幾天的條件（有 WINE_SCORE_INT，WineHelper.CreateTooltip）、剩下的發酵量與酵母的力道。</summary>
        public bool HasScore;
        public int Remaining, YeastPower;
        /// <summary>
        /// 發酵中：開始發酵時算好的 WINE_SCORE_INT（之後不會變，等級照它；Rules.WineGradeIndex），
        /// 和放了合成酵母的 WINE_COUNTERFEIT_TAG。假酒發酵中的分數是照瓶裡東西算的、沒有意義（釀好時才改成 3），所以先看 Counterfeit。
        /// </summary>
        public int Score;
        public bool Counterfeit;
        /// <summary>釀好：預估價值（GameItem.GetCurrentValue，和遊戲提示框的「預估價值」同一個數）；讀不到（不在遊戲裡）時 HasValue 是 false、不寫。</summary>
        public bool HasValue;
        public long Value;
    }

    /// <summary>
    /// 還沒開始發酵的酒瓶（WINE_CONTAINER_STATE 0，ItemReader.ReadWinePrep 從遊戲讀，離線測試直接填）：
    /// 照遊戲 WineHelper.TryStartFermentation（按「開始發酵」會不會被擋）與 StartFermentation（酒的分數）讀的那幾樣。
    /// </summary>
    sealed class WinePrepInfo
    {
        /// <summary>全部液體加起來（µl，和遊戲 WaterHelper.GetCurrentCapacityML 同一個加法，還沒除 1000）、其中水的量（µl）。</summary>
        public int VolumeUl, WaterUl;
        /// <summary>原料格裡有沒有任何東西（全空、又沒有液體的瓶子不畫）。</summary>
        public bool HasItems;
        /// <summary>原料格裡有幾個 WINE_INGREDIENT_TAG 的物品（螢光莓），與它們的加分加總（每顆 Rules.BerryWineScore）。</summary>
        public int Berries, BerryScore;
        /// <summary>有任何 WINE_YEAST_TAG 的物品（放幾個都只加一次 1 分）；有任何 WINE_YEAST_ILLEGAL_TAG 的物品（合成酵母）。</summary>
        public bool Yeast, IllegalYeast;
        /// <summary>瓶子本身原本的 WINE_SCORE_INT（平常是 0；遊戲從它往上加）。</summary>
        public int BaseScore;
        /// <summary>
        /// 掃描器頁「要求有水質掃描器」勾著又沒有水質掃描器或成分光譜儀：分數含水質，寫了等於說出水質，改寫「可釀」。
        /// ItemReader 只在真的要寫分數時才問（Rules.WinePrepWritesScore），沒勾的玩家不多拿全店快照。
        /// </summary>
        public bool ScoreHidden;
    }

    /// <summary>
    /// 「顯示釀酒前的狀態」（設定 ShowWinePrep）：Off＝不顯示；Missing（預設）＝缺什麼寫什麼、都不缺寫「可釀」；
    /// MissingAndScore＝都不缺時改寫釀酒分數。存名稱，不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum WinePrepMode { Off, Missing, MissingAndScore }

    /// <summary>
    /// 「顯示酒的價值和等級」（設定 ShowWineValue；當天以前是開關）：Off＝發酵中、釀好的都不寫（連狀態都不讀）；
    /// Value＝釀好的預估價值、發酵中的剩幾天（1.14.0 開著時的樣子；假酒也只寫天數）；ValueAndGrade（預設）＝發酵中另外多一行等級或假酒。
    /// 舊的 true 搬成 ValueAndGrade（更新後就看得到等級）、false 搬成 Off（SettingDefs.ChoiceFromToggle）。
    /// 存名稱，不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum WineValueMode { Off, Value, ValueAndGrade }

    /// <summary>
    /// 螢光莓的品質怎麼寫（設定 ShowBerryQuality）：Off＝不顯示；Quality（預設）＝發酵指南的詞（較小、正常、未熟、過熟、發黴）；
    /// WineScore＝釀酒加分（+2、+1、0、-1）。存名稱，不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum BerryQualityMode { Off, Quality, WineScore }

    /// <summary>
    /// 「顯示違禁品等級」（1.12.0）：Off＝不顯示；All（預設）＝四級都寫；MidAndUp＝不寫低級；HighAndUp＝只寫高級與極高（遊戲的高危級）。
    /// 存名稱，不要改；宣告順序就是下拉選單的順序。判斷在 Rules.ContrabandShown。
    /// </summary>
    enum ContrabandMode { Off, All, MidAndUp, HighAndUp }

    /// <summary>
    /// 任何物品都可能有的資訊（ItemReader.ReadExtras 從遊戲的 tag 讀，這裡排成字）。
    /// 機器、箱子、水容器、電池也照樣有，接在它們本來的行後面。
    /// </summary>
    sealed class ItemExtras
    {
        /// <summary>贓物（STOLEN_TAG）的熱度，百分比（STOLEN_VALUE_INT；遊戲提示框的「贓物（45%熱度）」）。</summary>
        public bool Stolen;
        public int Heat;
        /// <summary>
        /// 今晚貼著的再包裝機會降多少熱度（還沒夾在現在的熱度以下，Rules.HeatDropShown 夾）：自己的贓物才有，
        /// 全店快照算好的表查來的（StoreScan.HeatDropOf）。0＝沒有今晚會運作的再包裝機貼著，熱度那行照舊只寫熱度。
        /// </summary>
        public int HeatDrop;
        /// <summary>
        /// 違禁品的等級（1.12.0）：1 低、2 中、3 高、4 極高（Rules.ContrabandLevelOf，遊戲 CONTRABAND_LEVEL 的字串），0＝不寫
        /// （不是違禁品、等級認不得或 NONE、「顯示違禁品等級」照設定不寫這一級；ItemReader.ReadExtras 照 Rules.ContrabandShown 判斷好才填）。
        /// </summary>
        public int Contraband;
        /// <summary>有使用次數的物品（USE_COUNT_ITEM_TAG）：剩幾次。上限不顯示，紅字只看剩 0，所以不讀上限。</summary>
        public bool HasUses;
        public int UsesLeft;
        /// <summary>
        /// 有耐久度的物品（DURABILITY_TAG，而且有耐久度的特徵）：要顯示的值與上限。值照提示框「[標籤]」那行：
        /// 檢測過、拆穿過或標示和真的一樣時是真值，不然是物品標示的值（ItemReader 決定）。
        /// 上限不顯示，只用來判斷橘字（剩 1/4 以下）；上限 0 以下不顯示這行。
        /// </summary>
        public bool HasDurability;
        public int Durability, DurabilityMax;
        /// <summary>金屬錠的純度等級，遊戲的常數（INGOT_PURITY_HIGH 之類；真值或標示的值同耐久度）；沒有是 null，認不得的也不顯示。</summary>
        public string IngotPurity;
        /// <summary>
        /// 藥品（化學成品 CHEMICAL_PRODUCT_TAG）的純度：CHEMICAL_PRODUCT_PURITY_TAG 的 double（0～100 的百分比）。
        /// 一律是真值（沒有假的版本；標籤機改的是等級名，不是這個數字）。Rules.DrugPurityText 捨去成整數。
        /// </summary>
        public bool HasDrugPurity;
        public double DrugPurity;

        /// <summary>
        /// 全部欄位回到初始值（ItemReader.ReadExtras 重用同一份，第二段審查後改：違禁品、贓物很多，每 0.25 秒每件 new 一份不值得）。
        /// 加欄位時這裡要跟著加（離線測試用反射查每個欄位都會被清掉）。
        /// </summary>
        internal void Reset()
        {
            Stolen = false;
            Heat = HeatDrop = Contraband = 0;
            HasUses = false;
            UsesLeft = 0;
            HasDurability = false;
            Durability = DurabilityMax = 0;
            IngotPurity = null;
            HasDrugPurity = false;
            DrugPurity = 0;
        }
    }

    /// <summary>
    /// 自製反應爐（makeshift_reactor，ItemReader 照遊戲提示框 ReactorHelper.CreateTooltip 用的方法讀，Rules.ReactorLines 排成字）。
    /// </summary>
    sealed class ReactorInfo
    {
        /// <summary>今晚爆炸（ReactorHelper.WillExplodeNextNight：扣完今晚的衰減完好度 ≤ 0）。</summary>
        public bool Explodes;
        /// <summary>完好度與上限（GetIntegrity、GetMaxIntegrity）。</summary>
        public int Integrity, MaxIntegrity;
        /// <summary>存的電與上限（kJ；GetEnergy、GetMaxEnergy，提示框的「Stored charge: x/y kJ」）。</summary>
        public int Energy, MaxEnergy;
    }

    /// <summary>
    /// 每種資訊顯示不顯示（mod 設定的開關，預設都開）。Settings 每次重算時讀成一份，離線測試直接建。
    /// </summary>
    sealed class Display
    {
        /// <summary>
        /// 箱子（有自己視窗、不是機器的物品）的名稱、機器的名稱、其他物品的名稱（水桶、金屬錠…藍色標籤機什麼都能取名）。
        /// </summary>
        public bool ContainerName = true, MachineName = true, ItemName = true;
        /// <summary>液量那行（不顯示／空容器除外／一直顯示；1.9.0 以前是開關）。</summary>
        public WaterVolumeMode WaterVolume = WaterVolumeMode.Always;
        /// <summary>液量那行的單位（1.14.0）：ml 或滿 1 公升寫 L。只管字怎麼寫，全關的一份不用改（沒有液量那行）。</summary>
        public LiquidVolumeUnit VolumeUnit = LiquidVolumeUnit.Ml;
        /// <summary>
        /// 電量的單位（1.14.0）：kJ 或佔容量的百分比；單獨的電池、充能器、電池槽裡那顆、機器的電那行共用。
        /// 機器選 % 時電那行加前綴（Strings.Power）。只管字怎麼寫，全關的一份不用改（沒有電那行）。
        /// </summary>
        public BatteryChargeUnit ChargeUnit = BatteryChargeUnit.Kilojoule;
        /// <summary>純度那行寫到小數第幾位（Off＝不寫，第⑧段以前是開關）。</summary>
        public PurityFormat WaterPurity = PurityFormat.OneDecimal;
        /// <summary>液體名稱寫在純度前、純度後或不寫（1.12.0，純度關著時名稱單獨一行）。</summary>
        public LiquidNameMode LiquidName = LiquidNameMode.BeforePurity;
        /// <summary>
        /// 「顯示水的等級」（1.14.0，預設開）：主要成分是水時，液體名稱寫水的等級（Strings.WaterGrades，Rules.WaterGradeIndex）代替「水」。
        /// 只管名稱那段的字，名稱寫不寫、寫在哪照 LiquidName；全關的一份是 false（沒有名稱可寫）。
        /// </summary>
        public bool WaterGrade = true;
        /// <summary>單獨的電池的電量、今晚會充多少（兩個各自獨立）。</summary>
        public bool BatteryCharge = true, BatteryTonightCharge = true;
        /// <summary>機器的電量、今晚的電力收支（取代以前的機器今晚會充多少）、原因、進度、輸出區的成品數、機器裡的水。</summary>
        public bool MachinePower = true, MachineTonightNet = true, MachineReason = true, MachineProgress = true, MachineOutput = true, MachineWater = true;
        /// <summary>
        /// 原因最多寫幾個（1.14.0，MachineLogic.ReasonCount：不顯示 0、1 個 1、最多 2 個 2、最多 3 個 3）。MachineReason＝不是「不顯示」（這個 ≥ 1），
        /// 讀原因、寫原因那行的地方照舊看它；這個只管第二、第三個（MachineLogic.Judge、MachineRules 多讀的事實）。全關的一份是 0。
        /// </summary>
        public int MaxReasons = 1;
        /// <summary>
        /// 任何物品的贓物熱度、使用次數、耐久度、金屬錠純度、藥品純度。耐久度也管濾材那行：
        /// 水罐這類液體容器只管裝了濾材時的「濾材 400」，循環水養殖系統裝了、沒裝都管（1.5.0 起）。
        /// </summary>
        public bool StolenHeat = true, UseCount = true, Durability = true, IngotPurity = true, DrugPurity = true;
        /// <summary>「顯示違禁品等級」（1.12.0）：四選一，只在按住鍵的完整資訊畫，常駐那條路的全關的一份是 Off。</summary>
        public ContrabandMode Contraband = ContrabandMode.All;
        /// <summary>
        /// 「顯示密碼解序器晶片種類」（1.12.0）：晶片上那一行與解序器資訊框裡裝了哪種的那一行，兩處一起跟著它。
        /// </summary>
        public bool DesequencerChipType = true;
        /// <summary>
        /// 掃描器頁的「要求有成分光譜儀」「要求有基因掃描器」（預設關）：只管資訊框的字（藥品純度那行、基因那行用哪個值），
        /// 有沒有那台工具由 ReadContext 問全店（勾著、真的遇到要判斷的東西時才問）。只畫圖示的那一輪（全關的一份）用不到。
        /// 「要求有水質掃描器」「要求有植物分析儀」也管狀態圖示，不在這裡：照「水培礦物質範圍警告」另外由 ReadContext 給。
        /// </summary>
        public bool RequireChemScanner, RequireGeneScanner;
        /// <summary>
        /// 液體容器（水罐這類 FILTER_CONTAINER_TAG 的東西）沒裝濾材時的「沒濾材」（1.5.0）。
        /// 拿水罐存液體的人不想一直看到橘字，又不想連其他物品的耐久一起關掉，所以和「顯示耐久度」分開。
        /// </summary>
        public bool NoFilter = true;
        /// <summary>
        /// 模組（泛用模組與神經核心）最高的那項加成（1.5.0）與隨機效果（三選一，ValuesAndEffects 時加成上面再寫效果；
        /// 1.6.1 以前是開關）。
        /// </summary>
        public ModuleBonusMode ModuleBonus = ModuleBonusMode.ValuesAndEffects;
        /// <summary>
        /// 「顯示哪些模組效果」（1.13.0）：ModuleBonus 是 ValuesAndEffects 時，認得的九種效果各自寫不寫（位元遮罩，第 i 項是 ModuleEffectKind 的 1 &lt;&lt; i；
        /// ModuleRules.EffectShown）。認不得的 id 不看這個，一律寫。預設全勾；全關的一份是 0。
        /// </summary>
        public int ModuleEffectsShown = ModuleRules.AllEffectsShown;
        /// <summary>
        /// 「模組的字」（1.14.0）：Normal＝1.13.x 的寫法；Abbreviated＝加成的名稱與效果寫縮寫（Strings.ModuleAbbrs、ModuleEffectAbbrs），
        /// 效果和加成的名稱排在一起（ModuleRules.AbbreviatedLines）。只管資訊框的字；全關的一份沒有模組的行，照預設。
        /// </summary>
        public ModuleTextMode ModuleText = ModuleTextMode.Normal;
        /// <summary>
        /// 「顯示1×1物品的資訊」（1.13.0）：只佔一格的物品哪幾類畫資訊框（位元遮罩，第 i 項是 OneCellKind 的 1 &lt;&lt; i；OneCellRules）。
        /// 沒勾的那一類只剩玩家取的名稱與狀態圖示（ItemReader.Read）。預設全勾（OneCellRules.AllShown，只比一次就跳過）；全關的一份是 0（常駐那條路不叫 Read，用不到）。
        /// </summary>
        public int OneCellShown = OneCellRules.AllShown;
        /// <summary>
        /// 特殊模組（機器專用模組）的遊戲名稱：和「顯示模組加成」分開，模組格擺很密時可以只關名稱。
        /// 只在按住鍵的完整資訊畫，不跟著「總是顯示名稱」常駐。
        /// </summary>
        public bool SpecialModuleNames = true;
        /// <summary>
        /// 1.6.0：藥瓶與種子包還剩幾個、DNA 資料碟的特性。DNA 資料碟的次數照「顯示使用次數」（UseCount）。
        /// </summary>
        public bool ItemsLeft = true, DnaTrait = true;
        /// <summary>
        /// 「顯示酒的價值和等級」（以前是開關「顯示酒的價值」）：釀好的價值、發酵中的天數，選價值和等級時另外寫發酵中的等級。
        /// Off＝酒瓶不讀、不寫（還沒開始發酵的照 WinePrep）。
        /// </summary>
        public WineValueMode WineValue = WineValueMode.ValueAndGrade;
        /// <summary>
        /// 「顯示報廢機器狀態」：報廢機器的三種行（淡藍的「未開」那行、卡名、白字的零件數）都跟著它；
        /// 2026-12-12 試用的開發版跟 ItemsLeft，決定 561 起 ItemsLeft 只管小容器、壓塊、壓塊機。名稱照舊跟名稱的開關。
        /// </summary>
        public bool RuinedStatus = true;
        /// <summary>螢光莓的品質怎麼寫（Off＝不寫）。</summary>
        public BerryQualityMode BerryQuality = BerryQualityMode.Quality;
        /// <summary>
        /// 還沒開始發酵的酒瓶寫什麼（Off＝不讀、不寫）。和 WineValue 各管各的：這個只管狀態 0，發酵中、釀好的照 WineValue。
        /// </summary>
        public WinePrepMode WinePrep = WinePrepMode.Missing;
        /// <summary>
        /// 動物頁的四個開關（1.6.0 第 ② 段，魚，第 ③ 段的老鼠共用）：性別（♂ ♀）、年齡（魚苗的天數也是；以前是年齡和體重）、
        /// 狀態（魚卵的受精也是）、健康值（HP）。⚠ ✓ 不受它們影響，照狀態圖示的設定。
        /// </summary>
        public bool AnimalSex = true, AnimalAge = true, AnimalStatus = true, AnimalHealth = true;
        /// <summary>
        /// 決定 592～595：「顯示動物的年齡和體重」拆成三個以後的另外兩個：老鼠頁的「顯示老鼠的體重」（RatWeight）、動物頁的「顯示魚的體重和肉量」
        /// （FishWeight：不顯示／體重／肉量／都寫，預設肉量）。只管資訊框的字。
        /// </summary>
        public bool RatWeight = true;
        public FishWeightMode FishWeight = FishWeightMode.Meat;
        /// <summary>
        /// 老鼠頁（1.6.0 第 ③ 段）：生病、朊病毒病的三選一（Off 時那個狀態當作不存在）、
        /// 基因和絕育寫哪個（預設寫基因、絕育的寫絕育，344 時預設只寫絕育）、顯示哪個值、顯示哪些基因（位元遮罩，第 i 項是 RatGene 的 1 &lt;&lt; i）。生病、朊病毒病「當不當 ⚠」另外由 ReadContext 給
        /// （常駐那條路的 Display 是全關的一份），這裡的兩個只管資訊框的字。
        /// </summary>
        public RatAlertMode RatDisease = RatAlertMode.Text, RatPrion = RatAlertMode.Text;
        public RatGenesMode RatGenes = RatGenesMode.GenesOrNeutered;
        public RatGeneValueMode RatGeneValue = RatGeneValueMode.Average;
        public int RatGenesShown = RatRules.DefaultGenesShown;
        /// <summary>
        /// 「顯示飼料」（1.6.0 第 ④ 段）：飼料分配器、循環水養殖系統、動物籠的熱量那行、原因、鼠肉（鼠肉另外要「顯示朊病毒病」允許）。
        /// ⚠ 另外由 ReadContext.Feed 給（常駐那條路的 Display 是全關的一份），這裡只管資訊框的字。
        /// </summary>
        public FeedMode Feed = FeedMode.All;
        /// <summary>「飼料那行顯示」（1.8.0）：Feed 是 All 時飼料那行寫熱量和天數、只寫熱量或只寫天數（FeedRules.LineText）。</summary>
        public FeedLineMode FeedLine = FeedLineMode.CaloriesAndDays;
        /// <summary>
        /// 1.8.0 第 ② 段（物品頁）：「顯示熱量」（有 CALORIE_VALUE_TAG 的物品一行 `1200kcal`，走魚那條路的不加）、
        /// 「顯示音樂卡帶的曲名」（曲名與狀態兩行）、「顯示音樂卡帶的「已有」」（三選一）。
        /// 「顯示心智重編程器」不在這裡：它也管 ✓，常駐那條路的 Display 是全關的一份，所以照「顯示反應爐」另外由 ReadContext.MindReprogrammer、
        /// IconSettings.MindReprogrammer 給。
        /// </summary>
        public bool Calories = true, CassetteTracks = true;
        public CassetteHaveMode CassetteHave = CassetteHaveMode.SameOrBetter;
        /// <summary>
        /// 「顯示模組編程器」的可用次數那行。同一個開關的 ✓ 另外由 IconSettings.ProgrammerReady 給：✓ 是 Visible 照它篩，
        /// 不用像心智重編程器那樣經 ReadContext（模組編程器的就緒只讀一個 tag，不必為了省遊戲的方法跳過不讀）。常駐那條路的全關的一份不組這行的字。
        /// </summary>
        public bool ModuleProgrammer = true;
        /// <summary>
        /// 槍械頁（1.11.0 第二段，全部預設開）：印表機晶片的短名（晶片本身與 3D 印表機上插著的，同一個開關）、
        /// 晶片的「已有」（三選一，預設含可編程）、彈藥的口徑與種類（子彈與彈藥復裝機的彈頭）、槍的六項、狀態、消音器、大小（分三個）、槍械模組的加減。
        /// 晶片的名稱與「已有」各自獨立（名稱關著、已有開著時只畫「已有」）。都只管資訊框的字，常駐那條路的全關的一份都關。
        /// 1.13.0：槍的口徑（GunCaliber，和大小都開時同一行兩欄）；槍械模組的加減從開關改成三選一（GunModEffects）。
        /// </summary>
        public bool ChipNames = true, AmmoCodes = true, GunStats = true, GunCondition = true, GunSuppressor = true, GunSize = true, GunCaliber = true;
        public ChipHaveMode ChipHave = ChipHaveMode.WithProgrammable;
        public GunModEffectsMode GunModEffects = GunModEffectsMode.All;

        /// <summary>
        /// 每一行都關掉的一份：只讀狀態圖示的時候用（Always、沒按鍵）。MachineRules 看到這份只讀圖示要的事實（判斷原因的資料、
        /// 電、輸出區的成品數、濾材），不讀機器裡的水、進度、電力收支。
        /// </summary>
        internal static Display AllOff() => new Display
        {
            ContainerName = false, MachineName = false, ItemName = false, WaterVolume = WaterVolumeMode.Off, WaterPurity = PurityFormat.Off,
            LiquidName = LiquidNameMode.Off, WaterGrade = false, BatteryCharge = false, BatteryTonightCharge = false,
            MachinePower = false, MachineTonightNet = false, MachineReason = false, MaxReasons = 0, MachineProgress = false, MachineOutput = false, MachineWater = false,
            StolenHeat = false, UseCount = false, Durability = false, IngotPurity = false, DrugPurity = false, ModuleBonus = ModuleBonusMode.Off, SpecialModuleNames = false,
            ModuleEffectsShown = 0, OneCellShown = 0,
            Contraband = ContrabandMode.Off, DesequencerChipType = false,
            NoFilter = false, ItemsLeft = false, RuinedStatus = false, DnaTrait = false, WineValue = WineValueMode.Off, BerryQuality = BerryQualityMode.Off, WinePrep = WinePrepMode.Off,
            AnimalSex = false, AnimalAge = false, AnimalStatus = false, AnimalHealth = false, RatWeight = false, FishWeight = FishWeightMode.Off,
            RatDisease = RatAlertMode.Off, RatPrion = RatAlertMode.Off, RatGenes = RatGenesMode.Off, RatGenesShown = 0, Feed = FeedMode.Off,
            Calories = false, CassetteTracks = false, CassetteHave = CassetteHaveMode.Off, ModuleProgrammer = false,
            ChipNames = false, ChipHave = ChipHaveMode.Off, AmmoCodes = false, GunStats = false, GunCondition = false, GunSuppressor = false, GunSize = false, GunCaliber = false,
            GunModEffects = GunModEffectsMode.Off,
        };
    }

    /// <summary>
    /// 狀態圖示什麼時候畫（設定 StatusIcons）：Off＝不畫；WithKey（預設）＝和資訊框一起出現、一起消失（照按鍵方式 Hold／Toggle）；
    /// Always＝不按鍵也一直畫（和「總是顯示名稱」一樣每 0.25 秒重算、過場時不畫、打字時照樣畫）。
    /// 和 TextSize 一樣存名稱、下拉選單直接顯示名稱，名稱不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum StatusIconMode { Off, WithKey, Always }

    /// <summary>狀態圖示放在物品的哪個角：TopRight（預設）、BottomRight。存名稱，不要改。</summary>
    enum StatusIconPosition { TopRight, BottomRight }

    /// <summary>
    /// 狀態圖示後面的框：Dark（預設）＝深色 (10,10,12)；Light＝米白 (232,226,212)。透明程度另外照「圖示底色不透明度」
    /// （StatusIconOpacity，預設 80%，兩種共用；原本是 Dark alpha 110、Light alpha 90）。1.4.0 拿掉 None（不想要框就把不透明度拉到 0）；開發中存著 "None" 的設定檔讀不懂、退回預設 Dark。存名稱，不要改。
    /// </summary>
    enum StatusIconBackground { Dark, Light }

    /// <summary>
    /// 在箱子上顯示機器圖示（設定 ContainerIcons；1.6.0 第 ④ 段測完以前叫「箱子上的圖示」、也管動物）：箱子裡的機器與渦輪增壓器
    /// （一次性的也算）有狀態時，箱子上畫哪幾種。Off＝不畫；WarningOnly＝只有 ⚠；WarningAndIdle＝⚠ 或 💤；All（預設）＝也畫 ✓。
    /// 存名稱，不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum ContainerIconMode { Off, WarningOnly, WarningAndIdle, All }

    /// <summary>
    /// 在箱子上顯示動物圖示（1.6.0 第 ④ 段測完，設定 AnimalContainerIcons）：箱子（動物籠、捕鼠夾、背包、機器區…）裡的魚與老鼠、
    /// 動物籠的飼料與耐久低、捕鼠夾抓到的老鼠、循環水養殖系統裡動物的部分，箱子上畫哪幾種。動物只有 ⚠ 和 ✓、沒有 Zz：
    /// Off＝不畫；WarningOnly＝只有 ⚠；All（預設，和拆開以前一樣）＝也畫 ✓。存名稱，不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum AnimalIconMode { Off, WarningOnly, All }

    /// <summary>
    /// 💤 畫在哪些機器上（設定 ShowIdleIcon；1.4.0 第⑦段以前是開關）：Off＝不畫；ExceptEmpty（預設）＝輸入區沒放東西的機器
    /// （空機器，MachineFacts.InputsEmpty）不畫；All＝要補東西才會跑的都畫（第⑦段以前開著的樣子）。存名稱，不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum IdleIconMode { Off, ExceptEmpty, All }

    /// <summary>
    /// 顯示渦輪增壓器就緒圖示（設定 ShowTurboReadyIcon；1.6.0～1.8.1 是開關）：Off＝不畫；AdvancedOnly＝只有高級與超科技
    /// （就緒時畫，一次性的不畫、箱子上也不算它）；All（預設）＝一次性的也一律畫（以前開著的樣子）。舊的 true 搬成 All、false 搬成 Off
    /// （SettingDefs.ChoiceFromToggle）。存名稱，不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum TurboReadyMode { Off, AdvancedOnly, All }

    /// <summary>
    /// 液體的純度那行寫到小數第幾位（設定 ShowWaterPurity；1.4.0 第⑧段以前是開關）：Off＝不寫；Whole＝整數 `98%`；
    /// OneDecimal（新裝的預設）＝`98.5%`；TwoDecimals＝`98.52%`（原本的寫法；1.3.0 升上來、純度開著的玩家轉成這個）。
    /// 都是無條件捨去（Rules.PurityText）。
    /// 存名稱，不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum PurityFormat { Off, Whole, OneDecimal, TwoDecimals }

    /// <summary>
    /// 液體名稱寫在哪（1.12.0，設定 ShowLiquidName）：Off＝不寫；BeforePurity（預設）＝純度前「水 98.5%」；AfterPurity＝純度後「98.5% 水」。
    /// 純度關著時名稱單獨一行，前後沒有差別。存名稱，不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum LiquidNameMode { Off, BeforePurity, AfterPurity }

    /// <summary>
    /// 液量那行（設定 ShowWaterVolume；1.9.0 以前是開關）：Off＝不寫；ExceptEmpty＝空的容器不寫（每種液體都是 0、總量 0 µl，
    /// 等同遊戲 WaterHelper.IsEmpty；只剩一點點、四捨五入寫成 0ml 的照寫），看到這行就表示有液體；Always（新裝的預設）＝空的也寫 0ml
    /// 。舊的 true 搬成 Always、false 搬成 Off（SettingDefs.ChoiceFromToggle）。
    /// 存名稱，不要改；宣告順序就是下拉選單的順序（Off 是 0：SettingDeps 的「顯示機器裡的液體」照 != 0 判斷）。
    /// </summary>
    enum WaterVolumeMode { Off, ExceptEmpty, Always }

    /// <summary>
    /// 液量那行用哪個單位寫（1.14.0，設定 LiquidVolumeUnit）：Ml（預設）＝照 1.13.x 寫「3850ml」；Liter＝滿 1 公升的寫「3.8L」
    /// （最多一位小數、無條件捨去、尾巴的 0 不寫），不到的照寫 ml（Rules.VolumeText）。只管精確的液量，估計的字不變。
    /// 存名稱，不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum LiquidVolumeUnit { Ml, Liter }

    /// <summary>
    /// 電池的電量用哪個單位寫（1.14.0，設定 BatteryChargeUnit）：Kilojoule（預設）＝剩多少「41kJ」；
    /// Percent＝剩的電佔容量多少「41%」（Rules.ChargePercent）。單獨的電池、充能器裡每一顆、機器電池槽裡那顆、機器資訊框的電那行共用一個；
    /// 今晚的收支、今晚會充多少、反應爐照舊寫 kJ。存名稱，不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum BatteryChargeUnit { Kilojoule, Percent }

    /// <summary>
    /// 「顯示今晚不會運作的原因」寫幾個（1.14.0，設定 ShowMachineReason；1.13.x 以前是開關）：Off＝不寫；One（預設）＝只寫第一個（1.13.x 的樣子）；
    /// UpToTwo、UpToThree＝同時缺好幾樣時一起寫（MachineLogic.Judge、Reasons；缺電排最後、一定留位置）。舊的 true 搬成 One、false 搬成 Off
    /// （SettingDefs.ChoiceFromToggle，更新後畫面不變）。存名稱，不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum MachineReasonMode { Off, One, UpToTwo, UpToThree }

    /// <summary>
    /// 狀態圖示的設定（Settings.ReadIcons 每輪重算時讀成一份，離線測試直接建）：什麼時候畫、位置、底色與它的不透明度、
    /// 三種圖示各自的開關（💤 是三選一）、在箱子上顯示機器圖示、在箱子上顯示動物圖示。
    /// </summary>
    sealed class IconSettings
    {
        public StatusIconMode Mode = StatusIconMode.WithKey;
        public StatusIconPosition Position = StatusIconPosition.TopRight;
        public StatusIconBackground Background = StatusIconBackground.Dark;
        /// <summary>框的不透明度（百分比 0～100，每格 5；預設 80）。0＝不畫框，版面照樣照有框的大小算（圖示不動）。</summary>
        public int Opacity = 80;
        /// <summary>⚠、✓ 各自畫不畫（預設都開）。</summary>
        public bool Warning = true, Done = true;
        /// <summary>💤 畫在哪些機器上（預設 ExceptEmpty）；Off 等於以前把開關關掉。</summary>
        public IdleIconMode Idle = IdleIconMode.ExceptEmpty;
        /// <summary>箱子上畫哪幾種機器的圖示（預設 All）。</summary>
        public ContainerIconMode Containers = ContainerIconMode.All;
        /// <summary>箱子上畫哪幾種動物的圖示（預設 All）。</summary>
        public AnimalIconMode Animals = AnimalIconMode.All;
        /// <summary>「顯示反應爐」（預設開）：關著時箱子裡今晚會爆炸的反應爐不算 ⚠（和反應爐自己的 ⚠ 一樣跟著這個開關）。</summary>
        public bool Reactor = true;
        /// <summary>
        /// 「顯示渦輪增壓器就緒圖示」（1.6.0，預設開）：可以用的渦輪增壓器的 ✓（ItemStatus.Ready）跟著這個開關，不跟「顯示完成圖示」：
        /// ✓ 原本是「有東西可以收」，準備好的增壓器沒用就一直亮，分開才能只關增壓器的勾。箱子上的 ✓ 也算。
        /// </summary>
        public bool TurboReady = true;
        /// <summary>
        /// 一次性渦輪增壓器也打勾（「顯示渦輪增壓器就緒圖示」選「全部」時 true，「高級與超科技」時 false；「不顯示」時 TurboReady 已經關了，
        /// 這個不看）。false 時一次性的本身不畫 ✓（ItemReader.OtherStatus 不讀），箱子上的 ✓ 也不算它（BoxStatus 扣掉 BoxSummary.DisposableReady）；
        /// 高級、超科技照 TurboReady。全店快照存原始的台數，換這個設定不用重建。
        /// </summary>
        public bool DisposableTurbo = true;
        /// <summary>
        /// 「顯示心智重編程器」（1.8.0 第 ② 段，預設開）：用得上的心智重編程器的 ✓（ItemStatus.Mind）跟著這個開關，
        /// 不跟「顯示完成圖示」「顯示渦輪增壓器就緒圖示」（照「顯示反應爐」的 Reactor：一個開關同時管行與圖示）。箱子上的 ✓ 也算（BoxSummary.Minds）。
        /// </summary>
        public bool MindReprogrammer = true;
        /// <summary>
        /// 「顯示模組編程器」（預設開）：就緒的模組編程器的 ✓（ItemStatus.Programmer）跟著這個開關，
        /// 不跟「顯示完成圖示」，也不跟「顯示渦輪增壓器就緒圖示」（兩個互不影響）。箱子上的 ✓ 也算（BoxSummary.Programmers）。
        /// 決定 574 起設定叫「顯示模組編程器」，同一個開關也管可用次數那行（Display.ModuleProgrammer）。
        /// </summary>
        public bool ProgrammerReady = true;

        /// <summary>💤 有沒有可能畫（不是 Off）：三個全關、箱子要不要查這些判斷照這個看。</summary>
        public bool IdleOn => Idle != IdleIconMode.Off;

        /// <summary>
        /// 圖示的開關至少開一個（💤 不是 Off 就算開；1.6.0 起渦輪增壓器的 ✓ 也算，1.8.0 起心智重編程器的 ✓ 也算，模組編程器的 ✓ 也算）：
        /// 全關＝不畫（Always 時也不白讀）。只開增壓器的 ✓ 時照樣要算圖示：機器的 ⚠、💤、✓ 都被 Visible 拿掉，只剩增壓器的 ✓。心智重編程器、模組編程器一樣。
        /// </summary>
        public bool AnySwitch => Warning || IdleOn || Done || TurboReady || MindReprogrammer || ProgrammerReady;

        /// <summary>這一輪按鍵的完整資訊要不要一起畫圖示（WithKey、Always 都要）。</summary>
        public bool WithFullInfo => Mode != StatusIconMode.Off && AnySwitch;

        /// <summary>不按鍵也要畫（Always，而且三個開關至少開一個）。</summary>
        public bool WithoutKey => Mode == StatusIconMode.Always && AnySwitch;

        /// <summary>
        /// 這個 💤 畫不畫：Off 不畫；ExceptEmpty 時空機器（ItemStatus.EmptyIdle）不畫；All 都畫。
        /// </summary>
        public bool ShowsIdle(bool emptyIdle) => Idle == IdleIconMode.All || Idle == IdleIconMode.ExceptEmpty && !emptyIdle;

        /// <summary>
        /// 照三個開關拿掉不畫的那幾種（關掉的那種當作沒有：例如 💤＋✓、閒置關掉 → 只畫 ✓、在最角落）。
        /// 💤 照三選一（ShowsIdle）：空機器的 💤 在 ExceptEmpty 時也拿掉（已淨化完這類 💤＋✓ 容器還在，不算空機器）。
        /// 回傳的不帶「空機器」的記號：畫的時候只看圖示本身（LabelRenderer 照它比上次的內容）。
        /// 渦輪增壓器的 ✓（s.Ready）照「顯示渦輪增壓器就緒圖示」，和「有東西可以收」的 ✓ 合成同一個 ✓（畫出來一樣），
        /// 回傳的也不帶 Ready 的記號。心智重編程器的 ✓（s.Mind，1.8.0）照「顯示心智重編程器」，一樣合成同一個 ✓、回傳的不帶 Mind 的記號。
        /// 模組編程器的 ✓（s.Programmer）照「顯示模組編程器」，一樣合成同一個 ✓、回傳的不帶 Programmer 的記號。
        /// </summary>
        public ItemStatus Visible(ItemStatus s) => new ItemStatus(
            s.Icon == StatusIcon.Warning && Warning || s.Icon == StatusIcon.Idle && ShowsIdle(s.EmptyIdle) ? s.Icon : StatusIcon.None,
            s.Done && Done || s.Ready && TurboReady || s.Mind && MindReprogrammer || s.Programmer && ProgrammerReady);

        /// <summary>
        /// 箱子上的機器圖示要不要查：下拉允許的那幾種裡至少有一種的開關開著（⚠ 開著；或下拉是 WarningAndIdle／All 而且 💤 不是 Off；
        /// 或下拉是 All 而且 ✓（有東西可以收、或渦輪增壓器就緒，1.8.0 起或心智重編程器用得上，或模組編程器就緒）的開關開著）。
        /// 不成立時 BoxStatus 一定是什麼都沒有：
        /// 例如「只有警告」配警告圖示關掉，只看下拉的話只有箱子的畫面會每 2 秒白建一次快照。動物那一邊另外看 ShowsAnimals，兩個都不成立才不碰全店快照。
        /// 💤 是 ExceptEmpty 時箱子裡可能全是空機器（畫不出 💤），但要查了才知道，照樣算查。
        /// </summary>
        public bool ShowsContainers => Containers != ContainerIconMode.Off
            && (Warning
                || IdleOn && (Containers == ContainerIconMode.WarningAndIdle || Containers == ContainerIconMode.All)
                || (Done || TurboReady || MindReprogrammer || ProgrammerReady) && Containers == ContainerIconMode.All);

        /// <summary>
        /// 箱子上的動物圖示畫不畫得出來：「在箱子上顯示動物圖示」不是不顯示，而且 ⚠ 開著、或下拉是全部而且 ✓ 開著。
        /// 不成立時 AnimalStatus 一定是什麼都沒有：箱子的動物那一邊不查、動物籠與循環水養殖系統的飼料、缸裡的魚也不用為了圖示讀。
        /// </summary>
        public bool ShowsAnimals => Animals != AnimalIconMode.Off && (Warning || Done && Animals == AnimalIconMode.All);

        /// <summary>
        /// 裝在動物籠、循環水養殖系統插槽裡的自動屠宰機，外面的 ✓ 畫不畫得出來：「顯示完成圖示」開著、「在箱子上顯示機器圖示」是全部。
        /// 不成立時 HostedStatus 一定是什麼都沒有：MachineRules.Read 不為了圖示去讀養殖系統插槽裡的屠宰機（「顯示輸出區的成品數」開著時照樣讀數字）。
        /// </summary>
        public bool ShowsHostedDone => Done && Containers == ContainerIconMode.All;

        /// <summary>
        /// 裝在插槽裡的自動屠宰機的 ✓ 照機器那一邊換算：和箱子裡放著一台有 ✓ 的機器一樣經 BoxStatus（先套開關，再套「在箱子上顯示機器圖示」：
        /// 只有全部才留 ✓），不跟「在箱子上顯示動物圖示」。raw 是屠宰機自己的狀態（MachineLogic.OtherStatus，只會有 ✓）。結果再過 Visible 不會變。
        /// </summary>
        public ItemStatus HostedStatus(ItemStatus raw)
        {
            if (raw.IsEmpty) return default;
            var b = new BoxSummary();
            b.AddOther(raw);
            return BoxStatus(b);
        }

        /// <summary>
        /// 循環水養殖系統插槽裡有自動屠宰機的 ✓ 時：機器的部分與動物的部分照 WithAnimals，屠宰機的 ✓ 照 HostedStatus（機器那一邊），
        /// 再照決定 154 合併。結果再過 Visible 不會變。
        /// </summary>
        public ItemStatus WithButcher(ItemStatus machine, ItemStatus animal, ItemStatus butcher) => Merge(WithAnimals(machine, animal), HostedStatus(butcher));

        /// <summary>
        /// 自動屠宰機、化學製劑成型機自己的圖示和箱子上的圖示合併：自己的 ✓ 是機器自己的圖示，只照三個開關篩（Switched：跟「顯示完成圖示」），
        /// 不照「在箱子上顯示機器圖示」「在箱子上顯示動物圖示」換算（動物籠、捕鼠夾自己的圖示才算動物那一邊，ItemReader.WithBox）；
        /// box 是這台當箱子時箱子上的那份（ContainerStatus，已經換算好）。自己沒有圖示時就是 box。結果再過 Visible 不會變。
        /// </summary>
        public ItemStatus OutputMachineStatus(ItemStatus box, ItemStatus own) => own.IsEmpty ? box : Merge(box, Switched(own));

        /// <summary>
        /// 照這份設定有沒有可能畫箱子上的圖示：狀態圖示和完整資訊一起畫（WithFullInfo；Always 一定也是），
        /// 而且機器或動物那一邊畫得出來（ShowsContainers、ShowsAnimals）。不成立時沒有一條路會問箱子（ItemReader.BoxStatus 一開始就回去），
        /// 全店快照就不建「全店機器的狀態」與「箱子」兩段；之後設定改成畫得出來時，第一次問到箱子就補建（SnapshotRule.BoxesStale）。
        /// </summary>
        public bool DrawsBoxes => WithFullInfo && (ShowsContainers || ShowsAnimals);

        /// <summary>箱子上的動物圖示畫不畫得出 ⚠：警告圖示開著、「在箱子上顯示動物圖示」不是不顯示（動物籠、養殖系統的飼料 ⚠ 照它決定算不算）。</summary>
        public bool AnimalWarns => Warning && Animals != AnimalIconMode.Off;

        /// <summary>
        /// 動物那一邊的換算：raw 是原始的 ⚠ ✓（魚、老鼠、動物籠的飼料與耐久低、捕鼠夾抓到的老鼠、循環水養殖系統裡動物的部分；還沒套任何開關）。
        /// 先套開關（⚠ 要「顯示警告圖示」開、✓ 要「顯示完成圖示」開），再套下拉：Off 什麼都沒有；WarningOnly 只留 ⚠；All ⚠ 與 ✓。
        /// 動物沒有 Zz：萬一來了 💤 一律拿掉；就緒（渦輪增壓器的）也不會出在動物身上，不帶。結果再過 Visible 不會變。
        /// </summary>
        public ItemStatus AnimalStatus(ItemStatus raw)
        {
            if (Animals == AnimalIconMode.Off) return default;
            bool warning = Warning && raw.Icon == StatusIcon.Warning;
            bool done = Done && raw.Done && Animals == AnimalIconMode.All;
            return new ItemStatus(warning ? StatusIcon.Warning : StatusIcon.None, done);
        }

        /// <summary>箱子表的動物那一邊（BoxSummary.AnimalWarning、AnimalDone）照 AnimalStatus 換算。</summary>
        public ItemStatus AnimalBoxStatus(BoxSummary b) => AnimalStatus(new ItemStatus(b.AnimalWarning > 0 ? StatusIcon.Warning : StatusIcon.None, b.AnimalDone > 0));

        /// <summary>
        /// 一個箱子要畫的圖示：機器那一邊（BoxStatus）與動物那一邊（AnimalBoxStatus）各自換算好再合併（Merge）。
        /// 例：警告圖示關掉、機器區裡一台 💤＋一隻今晚會死的魚 → 💤（各自先套開關，魚的 ⚠ 拿掉，💤 留著）。
        /// </summary>
        public ItemStatus ContainerStatus(BoxSummary b) => Merge(BoxStatus(b), AnimalBoxStatus(b));

        /// <summary>
        /// 照三個開關（與「顯示渦輪增壓器就緒圖示」）篩、但保留就緒的記號：Visible 會把就緒合成 Done，合併以後「顯示完成圖示」關掉時
        /// 再過 Visible 就被拿掉，所以這裡就緒照 Ready 帶著。空機器的記號拿掉（該拿的 💤 已經拿了）。
        /// 結果再過 Visible 和直接 Visible(s) 一樣。心智重編程器的記號（Mind，1.8.0）、模組編程器的記號（Programmer）和就緒一樣照帶著。
        /// </summary>
        public ItemStatus Switched(ItemStatus s) => new ItemStatus(
            s.Icon == StatusIcon.Warning && Warning || s.Icon == StatusIcon.Idle && ShowsIdle(s.EmptyIdle) ? s.Icon : StatusIcon.None,
            s.Done && Done, false, s.Ready && TurboReady, s.Mind && MindReprogrammer, s.Programmer && ProgrammerReady);

        /// <summary>
        /// 循環水養殖系統本身的圖示：機器的部分（缺電、缺料、沒有活魚的 Zz…）照三個開關篩，動物的部分（缸裡魚的 ⚠ ✓、飼料的 ⚠）照
        /// 「在箱子上顯示動物圖示」換算（AnimalStatus），再合併：有 ⚠ 就是 ⚠，所以機器出事時動物那個選不顯示也照樣 ⚠（使用者要的「機器優先」）。
        /// 先套開關再合併：警告圖示關掉時，魚的 ⚠ 不會把機器的 💤 蓋掉。結果再過 Visible 不會變。
        /// </summary>
        public ItemStatus WithAnimals(ItemStatus machine, ItemStatus animal) => Merge(Switched(machine), AnimalStatus(animal));

        /// <summary>
        /// 合併兩份圖示：有 ⚠ 就是 ⚠，沒有才看 💤；任何一個 ✓ 就加 ✓；就緒、心智重編程器、模組編程器的記號任何一個有就帶著。
        /// 💤 的空機器記號：💤 的那幾份都是空機器才算（沒有 💤 的那份不影響）。兩份各自先換算好（套過開關、下拉）再叫這裡。
        /// </summary>
        internal static ItemStatus Merge(ItemStatus a, ItemStatus b)
        {
            var icon = a.Icon == StatusIcon.Warning || b.Icon == StatusIcon.Warning ? StatusIcon.Warning
                : a.Icon == StatusIcon.Idle || b.Icon == StatusIcon.Idle ? StatusIcon.Idle : StatusIcon.None;
            bool empty = icon == StatusIcon.Idle && (a.Icon != StatusIcon.Idle || a.EmptyIdle) && (b.Icon != StatusIcon.Idle || b.EmptyIdle);
            return new ItemStatus(icon, a.Done || b.Done, empty, a.Ready || b.Ready, a.Mind || b.Mind, a.Programmer || b.Programmer);
        }

        /// <summary>
        /// 箱子上的機器圖示：只算機器那一邊的台數（機器、一次性渦輪增壓器、今晚會爆炸的反應爐；動物的 AnimalWarning、AnimalDone
        /// 不看，在 AnimalBoxStatus），照這個順序換算：
        /// 1. 先套三個開關：關掉的那種當作沒有（台數當作 0）。💤 照三選一：Off 不算；ExceptEmpty 只算不是空機器的 💤（BoxSummary.Idle）；
        ///    All 連空機器的（IdleEmpty）也算。今晚會爆炸的反應爐（BoxSummary.Reactors）在「顯示反應爐」開著時算 ⚠。
        /// 2. 再合併：有 ⚠ 就是 ⚠，沒有才看 💤；任何一台 ✓ 就加 ✓（1.6.0 起任何一顆渦輪增壓器就緒也加 ✓，照「顯示渦輪增壓器就緒圖示」，決定 219、227；
        ///    選「高級與超科技」時一次性的不算（DisposableTurbo 是 false：Ready 扣掉 DisposableReady））。
        /// 3. 最後套下拉：Off 什麼都沒有；WarningOnly 只留 ⚠；WarningAndIdle 拿掉 ✓；All 照舊。
        /// 先合併再套開關的話，警告關掉時一台 ⚠、一台 💤 的箱子會合併成 ⚠ 又被開關拿掉、什麼都不畫；照這個順序畫 💤。
        /// 開關已經先套過，所以結果再過 Visible 畫出來的一樣（Runner 之後照樣叫它；回傳的 💤 不帶空機器的記號）。
        /// 增壓器的 ✓ 照它自己的記號回（ItemStatus.Ready，不併進 Done）：Runner 的 Visible 照「顯示渦輪增壓器就緒圖示」把它畫成 ✓；
        /// 併進 Done 的話「顯示完成圖示」關掉時會被 Visible 拿掉（離線測試抓到的）。
        /// 心智重編程器的 ✓（1.8.0，BoxSummary.Minds，照「顯示心智重編程器」）和增壓器的 ✓ 一樣算在 ✓ 那一類（下拉不是 All 時拿掉），
        /// 照它自己的記號回（ItemStatus.Mind），Runner 的 Visible 照同一個開關畫成 ✓。
        /// 模組編程器的 ✓（BoxSummary.Programmers，照「顯示模組編程器」）也一樣算在 ✓ 那一類，照它自己的記號回（ItemStatus.Programmer），
        /// 不跟增壓器的三選一。
        /// </summary>
        public ItemStatus BoxStatus(BoxSummary b)
        {
            if (Containers == ContainerIconMode.Off) return default;
            int idleCount = Idle == IdleIconMode.All ? b.Idle + b.IdleEmpty : Idle == IdleIconMode.ExceptEmpty ? b.Idle : 0;
            bool warning = Warning && (b.Warning > 0 || Reactor && b.Reactors > 0), idle = idleCount > 0, done = Done && b.Done > 0,
                ready = TurboReady && (DisposableTurbo ? b.Ready : b.Ready - b.DisposableReady) > 0, mind = MindReprogrammer && b.Minds > 0,
                programmer = ProgrammerReady && b.Programmers > 0;
            var icon = warning ? StatusIcon.Warning : idle ? StatusIcon.Idle : StatusIcon.None;
            if (Containers == ContainerIconMode.WarningOnly)
            {
                if (icon == StatusIcon.Idle) icon = StatusIcon.None;
                done = ready = mind = programmer = false;
            }
            else if (Containers == ContainerIconMode.WarningAndIdle) done = ready = mind = programmer = false;
            return new ItemStatus(icon, done, false, ready, mind, programmer);
        }
    }

    /// <summary>
    /// 寫「還剩幾個」的小容器：照 identifier 列白名單（「只收一種」寫在每個格子的閉包裡，執行期看不出來；別的 mod 的容器不算）：
    /// 一瓶淨水錠、水培營養片藥瓶、一包營養果種子（9 格；種子包可以混裝 7 種種子，只寫總數）、水質檢測試劑盒（10 格，只算沒用過的試紙）。
    /// 不碰 Unity，離線測試也編。
    /// </summary>
    static class SmallContainers
    {
        internal const string WaterTablets = "water_tablet_container", NutrientTablets = "nutrient_tablet_container",
            SeedPacket = "nutrifruit_seed_packet", TestKit = "water_test_container";

        /// <summary>這種容器寫還剩幾個。</summary>
        internal static bool IsCounted(string identifier) =>
            identifier == WaterTablets || identifier == NutrientTablets || identifier == SeedPacket || identifier == TestKit;

        /// <summary>用過的（IS_SPENT）不算：只有試劑盒（用過的試紙留著 tag、放得回盒子）。</summary>
        internal static bool SkipsSpent(string identifier) => identifier == TestKit;

        /// <summary>
        /// 滿的時候放得下幾個：視窗的空格數 ÷ 一顆佔幾格。試劑盒的視窗是 10×2＝20 格（AmenitiesItemDirectory.WaterTestKit），
        /// 試紙是 1×2，滿的是 10 張；另外三種的單顆都是 1×1，空格數就是個數（9）。
        /// </summary>
        internal static int Capacity(string identifier, int cells) => identifier == TestKit ? cells / 2 : cells;
    }

    /// <summary>
    /// 不碰 Unity、不碰遊戲的格式與規則（離線測試 mod\verify 也編這個檔）：數字格式、水量估計的分段、
    /// 剩幾天的算法、今晚充電與電力收支的算法、電流轉換器的錢、標籤的行序與顏色、開關、熱度／使用次數／耐久度／金屬錠純度／藥品純度的行、
    /// 濾材那行、反應爐的行、
    /// 一格寬放不下時的排法（ChooseForm）、名稱畫在哪（NamePlaceOf）與長名稱換行（WrapName）。分段照抄遊戲（出處寫在各方法），
    /// 遊戲改了要跟著改。機器今晚會不會動的判斷與狀態圖示的分類在 MachineLogic；按鍵的開關狀態在 KeySwitch（這個檔的最後）。
    /// </summary>
    static class Rules
    {
        /// <summary>
        /// 字級（遊戲的 UI 單位，格子是 16）：小、中、大、特大（1.3.0：和中→大一樣約 ×1.33，1080p 約 16 像素）。
        /// </summary>
        internal static float FontSize(TextSize size) => size switch
        {
            TextSize.Small => 3.5f,
            TextSize.Large => 6f,
            TextSize.ExtraLarge => 8f,
            _ => 4.5f,
        };

        /// <summary>行高是字級的幾倍、內距是字級的幾倍（計畫的外觀）。</summary>
        internal const float LineHeightRatio = 1.15f, PaddingRatio = 0.15f;

        // ── 放不下時的排法──

        /// <summary>量字寬的誤差：剛好等寬時算放得下（TMP 量出來的寬有小數）。</summary>
        const float FitTolerance = 0.01f;

        /// <summary>
        /// 一個標籤要怎麼排：一行的字（＋左右內距）比物品外框寬就算那行放不下。**改了有用才改**：
        /// - Long → Short：有「長短寫法不同的行」（有前綴的行、剩幾天）用長的寫法放不下時，整個標籤換短的（不會一行長、一行短）。
        /// - Short → Split：有「有前綴的行」用短的寫法放不下時，整個標籤有前綴的行都拆成前綴、數值兩行。
        ///   設定本來就是 Short（沒有長短不同的行）時直接看這一步。
        /// 沒有前綴、長短一樣的行（原因、電池的 100kJ、機器的電、純度、+4kJ）不管多寬都不觸發：換短、拆兩行都不會讓它變窄，只會讓標籤變高，
        /// 所以照舊伸出去（原本是「整個標籤放不下就換」，只有原因比物品寬時也換短、拆兩行，審查發現）。剩幾天沒有前綴，只觸發換短、不觸發拆。
        /// 名稱那行不算在判斷裡（名稱位置是 InfoBox 時名稱在同一個框，框照樣以最寬的一行為寬）。
        /// 拆兩行以後就照這樣畫，數值本身比物品寬時照樣伸出去。剛好等寬算放得下。
        /// - Split → SplitTail：拆兩行以後，數值分兩段的行（Line.ValueTail：熱度接再包裝機降的綠字）數值還放不下時，綠字那段再拆一行
        ///   （「熱」「100%」「-32」）。只看這種行；其他伸出物品的字照舊。拆三行以後「100%」自己還放不下時照樣伸出去（大字時，接受）。
        /// available＝物品外框寬 − 左右內距；measure＝量一行字的寬（LabelRenderer 用 TMP 量，量的是繁中 mod 轉換後的字；離線測試用假的）。
        /// 只量會觸發的那幾行，同一個字只量一次。
        /// </summary>
        internal static LabelForm ChooseForm(IReadOnlyList<Line> lines, float available, Func<string, float> measure) =>
            ChooseForm(lines, available, (s, rich) => measure(s));

        /// <summary>
        /// 同上，measure 多收一個「這行有格式標籤」（Line.RichText）：LabelRenderer 量那行時要打開 TMP 的格式標籤，
        /// 不然量到的是標籤原文的寬（「&lt;sprite name=…&gt;」二十幾個字），一格寬的機器會被誤判成放不下。
        /// 決定 184 的錢那行「電力 6₡」有前綴、會在這裡量；決定 189 起錢那行「-6₡」沒有前綴，不會被量（不觸發換短、拆兩行），
        /// 框寬照樣在 LabelRenderer.SetRows 打開格式標籤量。
        /// </summary>
        internal static LabelForm ChooseForm(IReadOnlyList<Line> lines, float available, Func<string, bool, float> measure)
        {
            var widths = new Dictionary<(string, bool), float>();
            bool TooWide(string s, bool rich)
            {
                if (!widths.TryGetValue((s, rich), out var w)) widths[(s, rich)] = w = measure(s, rich);
                return w > available + FitTolerance;
            }
            bool hasShort = false, longTooWide = false;
            foreach (var l in lines)
                if (!l.IsName && l.Short != l.Text)
                {
                    hasShort = true;
                    if (!longTooWide && TooWide(l.Text, l.RichText)) longTooWide = true;
                }
            // 設定是 Long、長的都放得下：照設定
            if (hasShort && !longTooWide) return LabelForm.Normal;
            bool split = false;
            foreach (var l in lines)
                if (!l.IsName && l.Prefix != null && TooWide(l.Short, l.RichText))
                {
                    split = true;
                    break;
                }
            // 設定是 Short（或沒有長短不同的行）時 Short 和 Normal 畫出來一樣，回 Normal
            if (!split) return hasShort ? LabelForm.Short : LabelForm.Normal;
            // 拆兩行以後數值還放不下的熱度＋綠字：綠字再拆一行。只量有綠字的行的數值
            foreach (var l in lines)
                if (!l.IsName && l.Prefix != null && l.ValueTail != null && TooWide(l.Value, l.RichText)) return LabelForm.SplitTail;
            return LabelForm.Split;
        }

        /// <summary>
        /// 名稱放哪個框：Top、Center 時名稱行（IsName，只有第一行會是）另外一個框、回傳它，其他行放進 info；
        /// InfoBox 時全部放進 info（名稱是資訊框的第一行），回 null。info 先清空。
        /// 常駐的名稱也走這裡：只有名稱一行時，Top、Center 是名稱框、InfoBox（未顯示時選 BottomLeft）是只有名稱一行的資訊框；
        /// 按鍵時（顯示時選 InfoBox）資訊加進同一個框、名稱留在第一行。
        /// </summary>
        internal static Line? SplitName(IReadOnlyList<Line> lines, NamePlace place, List<Line> info)
        {
            info.Clear();
            Line? name = null;
            foreach (var l in lines)
            {
                if (place != NamePlace.InfoBox && l.IsName && !name.HasValue) name = l;
                else info.Add(l);
            }
            return name;
        }

        /// <summary>
        /// 這一輪名稱畫在哪（1.3.0 名稱位置拆成兩個設定）：按鍵叫出完整資訊（Full）照「名稱位置（資訊框顯示時）」，
        /// 其他（只畫名稱）照「名稱位置（資訊框未顯示時）」，BottomLeft 就是只有名稱一行的資訊框（InfoBox）。
        /// 兩個設定組合起來，按下、放開鍵時名稱可能換位置；BottomLeft＋InfoBox 不換（1.1.0～1.2.0 選 InfoBox 的樣子）。
        /// </summary>
        internal static NamePlace NamePlaceOf(ShowState state, IdleNamePosition idle, NamePosition shown)
        {
            if (state == ShowState.Full)
                return shown switch
                {
                    NamePosition.InfoBox => NamePlace.InfoBox,
                    NamePosition.Bottom => NamePlace.Bottom,
                    _ => NamePlace.Top,
                };
            return idle switch
            {
                IdleNamePosition.Center => NamePlace.Center,
                IdleNamePosition.Bottom => NamePlace.Bottom,
                IdleNamePosition.TopLeft => NamePlace.InfoBox,
                IdleNamePosition.BottomLeft => NamePlace.InfoBox,
                _ => NamePlace.Top,
            };
        }

        /// <summary>
        /// 這一輪資訊框貼哪個角（1.14.0）：按鍵叫出完整資訊時照「資訊框位置」；只畫名稱時（資訊框未顯示）只有名稱一行的框照
        /// 「名稱位置（資訊框未顯示時）」自己的角（TopLeft → 左上角，其他 → 左下角），不看「資訊框位置」：兩個狀態選得到同一個位置，
        /// 按 Tab 時名稱才不會跳（未顯示時選左上角、顯示時選資訊框＋資訊框在左上角，兩邊一樣）。
        /// </summary>
        internal static InfoBoxPosition InfoCornerOf(ShowState state, IdleNamePosition idle, InfoBoxPosition position)
        {
            if (state == ShowState.Full) return position;
            return idle == IdleNamePosition.TopLeft ? InfoBoxPosition.TopLeft : InfoBoxPosition.BottomLeft;
        }

        /// <summary>
        /// 充能器的兩顆一行（PairRechargerRows）要算進去的名稱框的高（1.14.0 對稱）：資訊框往名稱框那一邊長、會碰到它時才算，
        /// 也就是名稱框在資訊框的對邊（資訊框在左下、名稱在上方；資訊框在左上、名稱在下方）。名稱和資訊框在同一邊（資訊框在左上、名稱在上方；
        /// 資訊框在左下、名稱在下方）時兩個框一定疊到，改排法也避不開，照決定 769 讓玩家自己改位置，不算（0）；名稱在資訊框裡、置中（只畫名稱時才有）也是 0。
        /// height＝名稱框的高（Box.PlainHeight）。
        /// </summary>
        internal static float NameBoxHeightFor(NamePlace place, InfoBoxPosition corner, float height) => NameOppositeInfo(place, corner) ? height : 0f;

        /// <summary>
        /// 名稱框在資訊框的對邊（1.14.0）：名稱在上方、資訊框在左下角，或名稱在下方、資訊框在左上角（資訊框往名稱那一邊長）。
        /// 充能器算不算名稱框的高（NameBoxHeightFor）、名稱要不要在圖示旁邊那段斷窄（RewrapsAroundIcons）共用這個判斷。
        /// </summary>
        internal static bool NameOppositeInfo(NamePlace place, InfoBoxPosition corner) =>
            place == NamePlace.Top && corner == InfoBoxPosition.BottomLeft || place == NamePlace.Bottom && corner == InfoBoxPosition.TopLeft;

        // ── 名稱框閃開狀態圖示──

        /// <summary>
        /// 這個物品的狀態圖示畫在右上角時，圖示框有多寬（一個 12、兩個 22.5 單位，IconArt.FrameWidth）；圖示在右下角或沒有圖示時回 0
        /// （名稱不用閃）。shown 是照三個開關篩過、這一輪真的要畫的（IconSettings.Visible）。
        /// 不透明度 0 時框不畫，但圖示照樣在那裡，所以照樣要閃。
        /// </summary>
        internal static float TopIconsWidth(ItemStatus shown, IconSettings settings) => IconsWidthAt(shown, settings, StatusIconPosition.TopRight);

        /// <summary>
        /// 名稱框這一輪要閃的圖示框寬（1.14.0）：名稱在上方（Top）閃右上角的圖示（TopIconsWidth），名稱在下方（Bottom）閃右下角的
        /// （上下顛倒）；一上一下、置中、名稱在資訊框裡時互不影響，回 0。Runner 兩條路都用這個交給 LabelRenderer.Put。
        /// Top 以外的位置 1.13.x 傳的 TopIconsWidth 本來就用不到（Place 只在 Top 閃、RewrapsAroundIcons 只看 Top），所以預設值時結果和以前一樣。
        /// </summary>
        internal static float NameIconsWidth(ItemStatus shown, IconSettings settings, NamePlace place) => place switch
        {
            NamePlace.Top => IconsWidthAt(shown, settings, StatusIconPosition.TopRight),
            NamePlace.Bottom => IconsWidthAt(shown, settings, StatusIconPosition.BottomRight),
            _ => 0f,
        };

        /// <summary>圖示畫在 corner 時的圖示框寬（一個 12、兩個 22.5，IconArt.FrameWidth）；畫在別的角、沒有圖示時 0。</summary>
        static float IconsWidthAt(ItemStatus shown, IconSettings settings, StatusIconPosition corner)
        {
            if (shown.IsEmpty || settings == null || settings.Position != corner) return 0f;
            return IconArt.FrameWidth(shown.Icon != StatusIcon.None && shown.Done);
        }

        // ── 箱子上的圖示的除錯 log──

        /// <summary>
        /// 除錯 log 前 20 個物品裡，箱子那一項的圖示後面接的（機器與動物分開寫）：「（箱子，機器 3 台、動物 2 個）」；
        /// 是 0 的那一邊不寫（沒有動物時是「（箱子，機器 3 台）」，和以前逐字相同；一籠老鼠是「（箱子，動物 30 個）」）；不是箱子（兩個都是 0）時是空字串。
        /// machines＝BoxSummary.MachineSideCount、animals＝BoxSummary.Animals（養殖系統的動物部分不算，那台在 machines 裡）。
        /// </summary>
        internal static string BoxIconNote(int machines, int animals)
        {
            if (machines <= 0 && animals <= 0) return "";
            string m = machines > 0 ? $"機器 {machines} 台" : null;
            string a = animals > 0 ? $"動物 {animals} 個" : null;
            return "（箱子，" + (m != null && a != null ? m + "、" + a : m ?? a) + "）";
        }

        /// <summary>除錯 log「顯示」「常駐」那一行的「K 組狀態圖示」後面接的：「（其中箱子 B 組）」；B 是 0 時是空字串（和以前逐字相同）。</summary>
        internal static string BoxIconsNote(int groups) => groups > 0 ? $"（其中箱子 {groups} 組）" : "";

        /// <summary>
        /// 名稱框（名稱畫在 Top：pivot (0.5,1)，上緣對齊物品上緣）疊到右上角的狀態圖示時怎麼閃。座標都是圖層座標、物品外框是 ItemRect
        /// （旋轉過的是外接矩形）；圖示框的右緣離物品右緣 IconArt.Margin、上緣離物品上緣 IconArt.Margin（LabelRenderer.PlaceIcons）。
        /// - 沒有圖示（iconWidth ≤ 0）、名稱框照常置中時右緣沒超過圖示框的左緣：不動（None）。兩個都貼著上緣，垂直一定有交集，只看水平。
        /// - 疊到、名稱框寬 ≤ 「物品左緣到圖示框左緣」：在這一段裡置中（Left），上緣照舊。
        /// - 放不下：整個移到圖示下面（Below），水平照舊置中在物品上，上緣＝圖示框下緣再往下 IconArt.Margin（和圖示離物品邊的距離一樣）。
        /// 這裡不換行，只用排好的名稱框寬判斷：長名稱照物品外框的寬斷好（WrapName），完整資訊、有資訊框時放不下的已經照左邊那段重新斷過
        /// （NameLinesAroundIcons）。剛好等寬算放得下、剛好碰到不算疊到（FitTolerance）。
        /// narrowed＝名稱是照左邊那段重新斷的：放得進那段就一律在那段置中（「水平在左邊那段置中」），
        /// 斷窄以後就算照常置中也碰不到圖示，也不回到物品中間；放不進（物品寬度在兩次重算之間變了）照樣移到下面。
        /// x、top 是名稱框 pivot 要放的位置。
        /// bottom（1.14.0）＝名稱在下方、閃右下角的圖示：整套上下顛倒。edgeY 傳物品的下緣（minY），名稱框 pivot (0.5,0) 的下緣貼著它；
        /// 水平的判斷一模一樣（兩個都貼著下緣，垂直一定有交集）；放不下時移到圖示「上面」：top 回名稱框的下緣＝圖示框上緣再往上 IconArt.Margin
        /// （和上方的 Below 對稱）。回傳值照舊是 Below。
        /// </summary>
        internal static NameDodge DodgeIcons(float minX, float maxX, float edgeY, float nameWidth, float iconWidth, out float x, out float top,
                                             bool narrowed = false, bool bottom = false)
        {
            x = (minX + maxX) * 0.5f;
            top = edgeY;
            if (iconWidth <= 0f) return NameDodge.None;
            float iconLeft = maxX - IconArt.Margin - iconWidth;
            if (!narrowed && x + nameWidth * 0.5f <= iconLeft + FitTolerance) return NameDodge.None;
            if (nameWidth <= iconLeft - minX + FitTolerance)
            {
                x = (minX + iconLeft) * 0.5f;
                return NameDodge.Left;
            }
            float away = IconArt.Margin + IconArt.FrameHeight + IconArt.Margin;
            top = bottom ? edgeY + away : edgeY - away;
            return NameDodge.Below;
        }

        // ── 名稱在圖示左邊那段換行、資訊框蓋在名稱上──

        /// <summary>物品左緣到右上角圖示框左緣那段的寬（圖示框右緣離物品右緣 IconArt.Margin，和 DodgeIcons 同一個圖示框）。</summary>
        internal static float LeftOfIcons(float itemWidth, float iconWidth) => itemWidth - IconArt.Margin - iconWidth;

        /// <summary>
        /// 名稱放不進圖示左邊時，可不可以照左邊那段重新換行：完整資訊（按鍵顯示）、這一輪這個物品有資訊框（hasInfo：
        /// 資訊行全被關掉、只剩名稱的沒有）、名稱畫在 Top、長名稱換行開著、這一輪右上角有圖示（iconWidth＝TopIconsWidth，圖示在右下角、
        /// 沒有圖示是 0）。1.14.0名稱在 Bottom、右下角有圖示（NameIconsWidth）時上下顛倒，一樣在左邊那段重新換行。換行是為了不蓋到資訊框：常駐只畫名稱、完整資訊卻只有名稱的都沒有資訊框可蓋，照決定 145 移到圖示下面；
        /// 換行關著時也照 145。
        /// corner（1.14.0，2026-12-25 審查後）＝這一輪資訊框貼哪個角：名稱框要在資訊框的對邊（NameOppositeInfo）才斷窄。斷窄是為了不蓋到從對邊長過來的資訊框；
        /// 名稱和資訊框在同一邊（上方＋左上角、下方＋左下角）時斷窄的名稱剛好落在資訊框的位置、反而整個被蓋住，照決定 145（放得下在左邊那段置中、放不下移到圖示的內側）。
        /// 省略＝左下角（1.13.x 的樣子：上方的名稱照舊斷窄）。
        /// </summary>
        internal static bool RewrapsAroundIcons(bool fullInfo, bool hasInfo, NamePlace place, bool wrapNames, float iconWidth,
                                                InfoBoxPosition corner = InfoBoxPosition.BottomLeft) =>
            fullInfo && hasInfo && NameOppositeInfo(place, corner) && wrapNames && iconWidth > 0f;

        /// <summary>
        /// 名稱框排好的行能不能沿用（只有能不能重新換行、右上角圖示框寬這兩個跟上次不同時；字、顏色、字級、字型、換行開關、物品寬度都一樣）。
        /// 起因：總是顯示名稱開著時，每次按下、放開 Tab，右上角有圖示的名稱 RewrapsAroundIcons 在成立、不成立之間換，
        /// 快取的圖示框寬（LabelRenderer 的 NameIcons）跟著在 0 和圖示寬之間換，就算根本不用換行也整個重排一次。
        /// 上次沒有斷窄（prevNarrowed＝false）時排好的就是照物品寬斷的行，這一輪的結果也是它的話就沿用：
        /// 這一輪不能重新換行（rewrap＝false）、拿不到物品寬度（FillSingleName 不換行），或照排好的名稱框寬（boxWidth，就是最寬那行＋左右內距，
        /// 和 NameLinesAroundIcons 算的同一個寬）DodgeIcons 不會移到圖示下面（NameLinesAroundIcons 不會換行）。
        /// 上次斷窄了（行是照左邊那段斷的、跟圖示框寬有關）一律重排。
        /// </summary>
        internal static bool KeepsNameLines(bool prevNarrowed, bool rewrap, float itemWidth, float boxWidth, float iconWidth)
        {
            if (prevNarrowed) return false;
            if (!rewrap || float.IsInfinity(itemWidth)) return true;
            return DodgeIcons(0f, itemWidth, 0f, boxWidth, iconWidth, out _, out _) != NameDodge.Below;
        }

        /// <summary>
        /// 名稱框（只有名稱的框）的行：先照物品外框的寬斷（WrapName，available＝物品寬 − 左右內距）。
        /// rewrap（RewrapsAroundIcons 成立）而且這樣斷好的名稱框會被 DodgeIcons 移到圖示下面（疊到、放不進左邊那段）時，
        /// 改照左邊那段（LeftOfIcons − 左右內距）重新斷，同一套換行規則，一行至少一個字；斷完的名稱框放得進那段才用它（narrowed＝true，
        /// DodgeIcons 在那段置中、上緣照舊），還是放不進（一個字就比那段寬）就回照物品寬斷的行，照決定 145 移到下面：
        /// 移到下面時物品的寬都能用，照物品寬斷（不拿斷給左邊那段的行去下面）。左邊那段只放得下一兩個字時照樣斷成窄窄的直條
        /// （兩格寬的機器不加門檻）。框寬＝最寬那行＋左右內距（和 LabelRenderer.SetRows 排出來的一樣）。
        /// itemWidth 是無限大（拿不到物品寬度）時不換行、一行。measure 同 WrapName；只在名稱框要重排時叫（LabelRenderer 的快取）。
        /// </summary>
        internal static List<string> NameLinesAroundIcons(string text, float itemWidth, float pad, float iconWidth, bool rewrap,
                                                          Func<string, float> measure, out bool narrowed)
        {
            narrowed = false;
            var lines = WrapName(text, itemWidth - 2f * pad, measure);
            if (!rewrap || iconWidth <= 0f || float.IsInfinity(itemWidth)) return lines;
            if (DodgeIcons(0f, itemWidth, 0f, LinesWidth(lines, measure) + 2f * pad, iconWidth, out _, out _) != NameDodge.Below) return lines;
            float segment = LeftOfIcons(itemWidth, iconWidth);
            var narrow = WrapName(text, segment - 2f * pad, measure);
            if (!Fits(LinesWidth(narrow, measure) + 2f * pad, segment)) return lines;
            narrowed = true;
            return narrow;
        }

        /// <summary>幾行字裡最寬那行的寬。</summary>
        static float LinesWidth(List<string> lines, Func<string, float> measure)
        {
            float w = 0f;
            foreach (var l in lines) w = Math.Max(w, measure(l));
            return w;
        }

        /// <summary>
        /// 名稱這一輪有沒有為了右上角的圖示被移動（收窄 159 C 的條件）：DodgeIcons 移到左邊那段（Left）、移到圖示下面（Below），
        /// 或名稱在左邊那段換過行（narrowed，NameLinesAroundIcons）。照常置中（None，含 Center、沒有圖示、沒疊到圖示）是 false。
        /// narrowed 的名稱 DodgeIcons 本來就只回 Left 或 Below，另外看它是照規格的三種情況寫明白。
        /// </summary>
        internal static bool NameMoved(NameDodge dodge, bool narrowed) => dodge != NameDodge.None || narrowed;

        /// <summary>
        /// 資訊框要不要畫在名稱框上面（不然名稱在上）：名稱這一輪真的被移動了（moved＝NameMoved），
        /// 而且兩個框照實際擺好的位置有交集。名稱移到圖示下面、或在左邊那段斷成好幾行時會往下蓋到資訊框最上面一行（移上去的原因），
        /// 這時讓資訊框在上：原因一定看得到，名稱被蓋的是下半。名稱沒疊到圖示、照常置中的照決定 49 名稱在上，就算和資訊框疊到也一樣
        /// （一格高、右上角有圖示的物品，名稱不會被資訊框蓋掉）。
        /// 座標是圖層座標的左、右、下、上緣；剛好碰到不算疊到（FitTolerance，量字的小數誤差不會讓順序來回換）。
        /// </summary>
        internal static bool InfoAboveName(bool moved,
                                           float nameLeft, float nameRight, float nameBottom, float nameTop,
                                           float infoLeft, float infoRight, float infoBottom, float infoTop)
        {
            if (!moved) return false;
            return Overlaps(nameLeft, nameRight, infoLeft, infoRight) && Overlaps(nameBottom, nameTop, infoBottom, infoTop);
        }

        /// <summary>兩段區間有沒有重疊（剛好接著不算）。</summary>
        static bool Overlaps(float aMin, float aMax, float bMin, float bMax) =>
            aMin < bMax - FitTolerance && bMin < aMax - FitTolerance;

        // ── 不透明度──

        /// <summary>不透明度的百分比 → Image 顏色的 alpha（0～255，四捨五入）：0→0、5→13、80→204、90→230、100→255。超出範圍的先夾在 0～100。</summary>
        internal static byte OpacityAlpha(int percent)
        {
            if (percent < 0) percent = 0;
            if (percent > 100) percent = 100;
            return (byte)((percent * 255 + 50) / 100);
        }

        // ── 長名稱換行（1.3.0）──

        /// <summary>
        /// 把名稱斷成每行（加左右內距）不超過物品寬的幾行：available＝物品外框寬 − 左右內距，measure＝量一行名稱的寬
        /// （LabelRenderer 用名稱字級的 TMP 量，量的是繁中 mod 轉換後的字；離線測試用假的）。行數不限。
        /// - 整個名稱放得下（剛好等寬也算）、空字串、available 是無限大：照舊一行（原字不動，不量第二次）。
        /// - 中日韓文字（漢字、假名、諺文、全形標點，IsCjk）任兩個字之間都能斷，和旁邊的拉丁文字之間也能斷；
        ///   拉丁文字從空白斷，斷在空白的地方空白去掉（行首、行尾不留空白）。
        /// - 一個詞（連在一起、沒有空白的拉丁文字）本身比可用寬度還寬時從字元中間斷，一行至少放一個字；不切開 surrogate pair。
        /// 不做日文的禁則（句號不放行首這類）：名稱短，斷在哪邊都看得懂。
        /// 每多放一段量一次（名稱只有十幾個字）；LabelRenderer 只在名稱、字級、字型、物品寬度或換行開關變了才叫，平常不量。
        /// </summary>
        internal static List<string> WrapName(string text, float available, Func<string, float> measure) => WrapName(text, available, measure, false);

        /// <summary>
        /// 同上；keepWords（1.14.0，「模組的字」一般時的模組效果）＝一個詞自己就比一行寬時不從字元中間斷，整個詞一行、伸出去
        /// （照液體名稱）；中日韓文字照舊任兩個字之間能斷（一個字一段）。其他行（名稱、DNA 資料碟、螢光莓…）照舊從中間斷。
        /// </summary>
        internal static List<string> WrapName(string text, float available, Func<string, float> measure, bool keepWords)
        {
            var lines = new List<string>();
            if (string.IsNullOrEmpty(text) || float.IsInfinity(available) || Fits(measure(text), available))
            {
                lines.Add(text ?? "");
                return lines;
            }
            var cur = new System.Text.StringBuilder();
            string space = null; // 上一段和這一段之間的空白（這一行還有東西才接上去；換行時丟掉）
            int i = 0;
            while (i < text.Length)
            {
                int start = i;
                if (char.IsWhiteSpace(text[i]))
                {
                    while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
                    if (cur.Length > 0) space = text.Substring(start, i - start);
                    continue;
                }
                // 下一段：一個中日韓文字，或一串連著的其他字（拉丁文字的一個詞）
                if (IsCjk(text, i)) i += CharLength(text, i);
                else while (i < text.Length && !char.IsWhiteSpace(text[i]) && !IsCjk(text, i)) i += CharLength(text, i);
                string piece = text.Substring(start, i - start);
                if (cur.Length > 0)
                {
                    string joined = cur + (space ?? "") + piece;
                    space = null;
                    if (Fits(measure(joined), available))
                    {
                        cur.Clear().Append(joined);
                        continue;
                    }
                    lines.Add(cur.ToString());
                    cur.Clear();
                }
                space = null;
                if (keepWords || Fits(measure(piece), available))
                {
                    cur.Append(piece);
                    continue;
                }
                // 這一段自己就比一行寬（長的詞）：從字元中間斷，放得下的先成行，剩下的留在這一行接後面的
                int p = 0;
                while (p < piece.Length)
                {
                    int n = CharLength(piece, p);
                    if (cur.Length > 0 && !Fits(measure(cur + piece.Substring(p, n)), available))
                    {
                        lines.Add(cur.ToString());
                        cur.Clear();
                    }
                    cur.Append(piece, p, n);
                    p += n;
                }
            }
            if (cur.Length > 0) lines.Add(cur.ToString());
            if (lines.Count == 0) lines.Add(text); // 只有空白：照原字一行
            return lines;
        }

        static bool Fits(float width, float available) => width <= available + FitTolerance;

        /// <summary>從 i 開始的一個字佔幾個 char：surrogate pair 是 2（不切開），其他 1。</summary>
        static int CharLength(string s, int i) =>
            i + 1 < s.Length && char.IsHighSurrogate(s[i]) && char.IsLowSurrogate(s[i + 1]) ? 2 : 1;

        /// <summary>
        /// 從 i 開始的那個字是不是中日韓文字（任兩個字之間都能斷）：漢字（含擴充區與相容區、補充平面的漢字）、平假名、片假名（含半形）、
        /// 注音、諺文（音節與字母）、中日韓的符號與標點（「、。」這類）、全形的字（全形標點、全形英數）。空白不算（另外當斷點）。
        /// </summary>
        internal static bool IsCjk(string s, int i)
        {
            int c = char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]) ? char.ConvertToUtf32(s[i], s[i + 1]) : s[i];
            if (c < 0x1100 || char.IsWhiteSpace(s[i])) return false;
            return (c >= 0x1100 && c <= 0x11FF)      // 諺文字母
                || (c >= 0x2E80 && c <= 0x2FFF)      // 部首、康熙部首
                || (c >= 0x3000 && c <= 0x303F)      // 中日韓的符號與標點
                || (c >= 0x3040 && c <= 0x30FF)      // 平假名、片假名
                || (c >= 0x3100 && c <= 0x33FF)      // 注音、諺文相容字母、圈起來的字、相容字
                || (c >= 0x3400 && c <= 0x4DBF)      // 漢字擴充 A
                || (c >= 0x4E00 && c <= 0x9FFF)      // 漢字
                || (c >= 0xA960 && c <= 0xA97F)      // 諺文字母擴充 A
                || (c >= 0xAC00 && c <= 0xD7FF)      // 諺文音節、字母擴充 B
                || (c >= 0xF900 && c <= 0xFAFF)      // 相容漢字
                || (c >= 0xFE30 && c <= 0xFE4F)      // 中日韓相容形式（直排標點）
                || (c >= 0xFF00 && c <= 0xFFEF)      // 全形、半形的字（全形標點、半形片假名）
                || (c >= 0x20000 && c <= 0x3FFFF);   // 補充平面的漢字
        }

        /// <summary>
        /// 名稱換行後的行：rows 裡的名稱行（IsName，只有第一行會是）換成 nameLines 每一段一行（名稱色、名稱字級），其他行照舊。
        /// nameLines 只有一段時直接回 rows（不配置）。InfoBox 時名稱的多行都在資訊框最上面。
        /// </summary>
        internal static List<Line> WithWrappedName(List<Line> rows, IReadOnlyList<string> nameLines)
        {
            if (nameLines == null || nameLines.Count <= 1) return rows;
            var result = new List<Line>(rows.Count + nameLines.Count - 1);
            bool done = false;
            foreach (var r in rows)
            {
                if (!done && r.IsName)
                {
                    foreach (var s in nameLines) result.Add(new Line(s, r.Color));
                    done = true;
                }
                else result.Add(r);
            }
            return result;
        }

        /// <summary>
        /// 資訊框裡比物品寬的行換行（Line.Wraps，1.6.0 以前只有名稱會換）：「長名稱換行」開著時呼叫端才叫。
        /// rows 裡 Wraps 的行（不含名稱行：名稱另外照 WithWrappedName）照名稱的同一套規則斷（WrapName：中日韓逐字、拉丁從空白、超長的詞從中間），
        /// 每一段一行、同一個顏色與種類，排在原本那行的位置；資訊框從左下角往上長，所以換了行往上伸（蓋到上面那一排），不往右伸（1.14.0 資訊框在左上角時往下長，換了行往下伸）。
        /// available＝物品寬 − 左右內距；measure＝量一行字的寬（第二個參數是「這行有格式標籤」Line.RichText，照打開的狀態量）。
        /// 沒有要換的行時直接回 rows（不配置）。
        /// </summary>
        internal static List<Line> WithWrappedLines(List<Line> rows, float available, Func<string, bool, float> measure)
        {
            List<Line> result = null;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                List<string> parts = null;
                if (r.Wraps && !r.IsName)
                {
                    bool rich = r.RichText;
                    // 一串項目的行（槍械模組的加減）只在項目之間斷（WrapItems）；其他照舊
                    // 模組效果（「模組的字」一般）、酒瓶的缺什麼只從空白斷，一個詞比一行寬就伸出去（WrapName 的 keepWords）
                    parts = r.Kind == LineKind.Items ? WrapItems(r.Text, available, x => measure(x, rich))
                        : rich ? WrapRich(r.Text, available, x => measure(x, true))
                        : WrapName(r.Text, available, x => measure(x, rich), r.Kind == LineKind.ModuleEffect || r.Kind == LineKind.Words);
                }
                if (parts == null || parts.Count <= 1)
                {
                    result?.Add(r);
                    continue;
                }
                if (result == null)
                {
                    result = new List<Line>(rows.Count + parts.Count);
                    for (int j = 0; j < i; j++) result.Add(rows[j]);
                }
                foreach (var p in parts) result.Add(r.Piece(p));
            }
            return result ?? rows;
        }

        /// <summary>
        /// 有格式標籤的行的換行（1.6.0 第 ③ 段，老鼠的基因那行）：只在空白斷（每一段的 &lt;color&gt;…&lt;/color&gt; 自己成對，
        /// 基因那行是「一項一段、項目之間一個空白」）。照 WrapName 的話中文的縮寫會在「&gt;」和「長」之間斷開，標籤跟內容分到兩行、顏色就沒了。
        /// 一段比一行寬時照舊伸出去（不從中間斷）。整行放得下、空字串、available 是無限大時照舊一行。
        /// </summary>
        internal static List<string> WrapRich(string text, float available, Func<string, float> measure)
        {
            var lines = new List<string>();
            if (string.IsNullOrEmpty(text) || float.IsInfinity(available) || Fits(measure(text), available))
            {
                lines.Add(text ?? "");
                return lines;
            }
            string cur = null;
            foreach (var piece in text.Split(' '))
            {
                if (piece.Length == 0) continue;
                if (cur == null) { cur = piece; continue; }
                string joined = cur + " " + piece;
                if (Fits(measure(joined), available)) cur = joined;
                else
                {
                    lines.Add(cur);
                    cur = piece;
                }
            }
            if (cur != null) lines.Add(cur);
            if (lines.Count == 0) lines.Add(text);
            return lines;
        }

        // ── 兩欄的行與一串項目的行（1.11.0 第二段）──

        /// <summary>兩欄的行（LineKind.Columns）裡第一欄與第二欄的分隔（排之前 AlignColumns 換成 &lt;pos&gt;；沒換時畫出來是一個空白的寬）。</summary>
        internal const char ColumnSeparator = '\t';

        /// <summary>一串項目的行（LineKind.Items）裡項目之間的分隔：零寬空格（畫出來看不到；mod 的液量「250ml」也夾它，遊戲的字型畫得出來）。</summary>
        internal const char ItemSeparator = '\u200B';

        /// <summary>
        /// 兩欄之間空多少：資訊框字級的幾倍（Claude 定的：半個字級，比一個半形空白寬一點，兩欄分得開、手槍 4 格寬的中字級長前綴放得下）。
        /// </summary>
        internal const float ColumnGapRatio = 0.5f;

        /// <summary>有沒有還沒對齊的兩欄的行（LineKind.Columns、還有 ColumnSeparator）：LabelRenderer 只在有的時候才建量字的閉包。</summary>
        internal static bool HasColumnsLine(IReadOnlyList<Line> lines)
        {
            foreach (var l in lines)
                if (l.Kind == LineKind.Columns && l.Text != null && l.Text.IndexOf(ColumnSeparator) >= 0) return true;
            return false;
        }

        /// <summary>
        /// 兩欄的行對齊：同一個框裡的 Columns 行，長前綴的寫法（Text）與短的（Short）各自量第一欄最寬的寬（measure 的第二個參數是「有格式標籤」，
        /// 一律 true：每一欄自己包 &lt;color&gt;），加上 gap（ColumnGapRatio × 字級，呼叫端給）就是第二欄開始的位置，把分隔換成 TextMeshPro 的
        /// 「&lt;pos=位置&gt;」（沒有單位＝和字級同一個座標，量字寬拿到的也是這個座標；數字不受語系影響、最多兩位小數）。
        /// 長短各自對齊：前綴長短不同，第一欄的寬也不同。換好的行和原本的行一樣（種類、顏色、有格式標籤），只是沒有分隔了（不會再換一次）。
        /// 之後 Rules.ChooseForm 照換好的寬判斷長的放不放得下（整框換短）、SetRows 照它定框寬。沒有要換的行時直接回 lines（不配置）。
        /// </summary>
        internal static List<Line> AlignColumns(List<Line> lines, float gap, Func<string, bool, float> measure)
        {
            if (!HasColumnsLine(lines)) return lines;
            float longFirst = 0f, shortFirst = 0f;
            foreach (var l in lines)
            {
                if (!IsUnaligned(l)) continue;
                longFirst = Math.Max(longFirst, measure(FirstColumn(l.Text), true));
                shortFirst = Math.Max(shortFirst, measure(FirstColumn(l.Short), true));
            }
            string longPos = PosTag(longFirst + gap), shortPos = PosTag(shortFirst + gap);
            var result = new List<Line>(lines.Count);
            foreach (var l in lines)
                result.Add(IsUnaligned(l) ? Line.Columns(Joined(l.Text, longPos), Joined(l.Short, shortPos)) : l);
            return result;
        }

        static bool IsUnaligned(Line l) => l.Kind == LineKind.Columns && l.Text != null && l.Text.IndexOf(ColumnSeparator) >= 0;

        /// <summary>有沒有放不下時可以拆成兩行的兩欄行（Line.ColumnsOrTwo：槍的口徑和大小）：LabelRenderer 只在有的時候才建量字的閉包。</summary>
        internal static bool HasSplittableColumns(IReadOnlyList<Line> lines)
        {
            foreach (var l in lines)
                if (IsUnaligned(l) && l.ValueTail != null) return true;
            return false;
        }

        /// <summary>
        /// 槍的口徑和大小同一行比物品寬時拆成兩行：口徑一行（淡藍）、大小一行（和只開大小時一樣的「大小 14」）。Claude 定的（只讀審查抓到的）：
        /// 口徑那行的第二欄是前綴加數值，常比六項的都寬；不拆的話直放的槍上，俄文、波蘭文的六項會被它拖成短前綴（1.12.0 放得下長的），
        /// 日、德、法、西文會伸出 2 格寬的槍。
        /// 做法：先照它在的樣子對齊（AlignColumns；它可能是第一欄最寬的），排法只讓其他行決定（ChooseForm 不看它），那個排法下它自己放得下就留著
        /// （之後整框的 ChooseForm 照舊算它，結果一樣），放不下才換成兩行。在 AlignColumns 前面叫；沒有這種行、或不用拆時直接回 lines。
        /// available、gap、measure 和 ChooseForm、AlignColumns 的一樣。
        /// </summary>
        internal static List<Line> SplitWideColumns(List<Line> lines, float available, float gap, Func<string, bool, float> measure)
        {
            int at = lines.FindIndex(l => IsUnaligned(l) && l.ValueTail != null);
            if (at < 0) return lines;
            var others = new List<Line>(AlignColumns(lines, gap, measure));
            var row = others[at];
            others.RemoveAt(at);
            string shown = ChooseForm(others, available, measure) == LabelForm.Normal ? row.Text : row.Short;
            if (measure(shown, true) <= available + FitTolerance) return lines;
            string tail = lines[at].ValueTail;
            int cut = tail.IndexOf(ColumnSeparator);
            string prefix = tail.Substring(0, cut);
            var result = new List<Line>(lines);
            result[at] = new Line(lines[at].ValueHead, LineColor.NameBlue);
            result.Insert(at + 1, Line.Prefixed(prefix, prefix, tail.Substring(cut + 1)));
            return result;
        }

        /// <summary>分隔前面那段（沒有分隔時整行）。</summary>
        static string FirstColumn(string text)
        {
            int i = text?.IndexOf(ColumnSeparator) ?? -1;
            return i < 0 ? text ?? "" : text.Substring(0, i);
        }

        /// <summary>分隔換成 pos 標籤（沒有分隔時照原字）。</summary>
        static string Joined(string text, string pos)
        {
            int i = text?.IndexOf(ColumnSeparator) ?? -1;
            return i < 0 ? text : text.Substring(0, i) + pos + text.Substring(i + 1);
        }

        /// <summary>TextMeshPro 的位置標籤「&lt;pos=12.34&gt;」：最多兩位小數、不受語系影響。</summary>
        internal static string PosTag(float x) => "<pos=" + Math.Round(x, 2).ToString("0.##", CultureInfo.InvariantCulture) + ">";

        /// <summary>
        /// 一串項目的換行（LineKind.Items，槍械模組的加減比物品寬時照「長文字換行」）：只在 ItemSeparator 斷，一行放得下的項目盡量擺在同一行
        /// （同一行的項目之間照舊夾分隔，看不到），斷開的地方把分隔拿掉。一項本身比一行寬時照樣自己一行、伸出去（不從中間斷：「風+」「ST+」拆開就看不懂）。
        /// 整行放得下、空字串、available 是無限大時照舊一行。measure＝量一行字的寬。
        /// </summary>
        internal static List<string> WrapItems(string text, float available, Func<string, float> measure)
        {
            var lines = new List<string>();
            if (string.IsNullOrEmpty(text) || float.IsInfinity(available) || Fits(measure(text), available))
            {
                lines.Add(text ?? "");
                return lines;
            }
            string cur = null;
            foreach (var piece in text.Split(ItemSeparator))
            {
                if (piece.Length == 0) continue;
                if (cur == null) { cur = piece; continue; }
                string joined = cur + ItemSeparator + piece;
                if (Fits(measure(joined), available)) cur = joined;
                else
                {
                    lines.Add(cur);
                    cur = piece;
                }
            }
            if (cur != null) lines.Add(cur);
            if (lines.Count == 0) lines.Add(text);
            return lines;
        }

        /// <summary>有沒有要換行的行（Line.Wraps，名稱行除外）：LabelRenderer 只在有的時候才建量字的閉包。</summary>
        internal static bool HasWrappingLine(IReadOnlyList<Line> lines)
        {
            foreach (var l in lines)
                if (l.Wraps && !l.IsName) return true;
            return false;
        }

        /// <summary>一行的字級：名稱行照「名稱文字大小」，其他照「文字大小」。行高是它的 LineHeightRatio 倍。</summary>
        internal static float RowSize(Line row, float infoSize, float nameSize) => row.IsName ? nameSize : infoSize;

        /// <summary>
        /// 框的內距：照框裡名稱以外的行的字級算（名稱位置是 InfoBox 時名稱字級比較大，內距不跟著變）；
        /// 只有名稱的框（Top 的名稱框、或只有名稱的物品）照名稱的字級。
        /// </summary>
        internal static float Padding(IReadOnlyList<Line> lines, float infoSize, float nameSize)
        {
            foreach (var l in lines)
                if (!l.IsName) return infoSize * PaddingRatio;
            return nameSize * PaddingRatio;
        }

        /// <summary>框的高：每一行的行高（照各自的字級）加起來，加上下內距。</summary>
        internal static float BoxHeight(IReadOnlyList<Line> rows, float infoSize, float nameSize, float pad)
        {
            float h = 2f * pad;
            foreach (var r in rows) h += RowSize(r, infoSize, nameSize) * LineHeightRatio;
            return h;
        }

        /// <summary>
        /// 照排法換成實際要畫的每一行（一行一個 TMP）：Normal 用 Text、Short 用 Short、Split 再把有前綴的行拆成前綴、數值兩行（同一個顏色）。
        /// SplitTail和 Split 一樣，另外把數值分兩段的行（ValueTail：熱度接綠字）拆成前綴、head、tail 三行（「熱」「100%」「-32」）：
        /// 三行都是同一個顏色（紅）、帶著 Rich，綠字那段自己有 &lt;color&gt;。
        /// 名稱行照原樣。行的種類（Kind：充能器的電池、有格式標籤的錢）跟著帶過去，之後的兩顆一行、打開格式標籤才認得出來。
        /// </summary>
        internal static List<Line> Rows(IReadOnlyList<Line> lines, LabelForm form)
        {
            var rows = new List<Line>(lines.Count + 4);
            bool split = form == LabelForm.Split || form == LabelForm.SplitTail;
            foreach (var l in lines)
            {
                if (form == LabelForm.Normal) rows.Add(l.WithText(l.Text));
                else if (split && l.Prefix != null)
                {
                    rows.Add(l.WithText(l.Prefix));
                    if (form == LabelForm.SplitTail && l.ValueTail != null)
                    {
                        rows.Add(l.WithText(l.ValueHead));
                        rows.Add(l.WithText(l.ValueTail));
                    }
                    else rows.Add(l.WithText(l.Value));
                }
                else rows.Add(l.WithText(l.Short));
            }
            return rows;
        }

        // ── 充能器的電池兩顆一行──

        /// <summary>充能器最多幾顆電池（裡面是一個 4×2 的格子、電池是 1×2 格、不能疊，MachineRecharger）：資訊框最多寫這麼多顆。</summary>
        internal const int RechargerMax = 4;

        /// <summary>
        /// 排好的行（Rows、名稱換行之後）裡充能器的電池行（RechargerBattery）要不要改成兩顆一行，回傳要畫的行（不用改時回 rows 本身、不配置）：
        /// - 先照一顆一行：整個資訊框的高（BoxHeight，含排在同一框裡的名稱、名稱換行的多行、任何物品都有的行）加上這一輪上緣名稱框的高
        ///   （nameBoxHeight：名稱位置 Top、這一輪有名稱框時，不然 0）比充能器的高（itemHeight，ItemRect 的高；轉過的是外接矩形）還高才換。
        ///   剛好等高算放得下（FitTolerance）。
        /// - 換成兩顆一行：第 1、2 顆一行、第 3、4 顆一行，中間一個半形空白（「250kJ 100kJ」「63kJ 0kJ」）；3 顆時是「a b」「c」。
        ///   放在第一顆電池那行的位置，其他行照舊。
        /// - 兩顆一行的那幾行有一行（加左右內距）比充能器寬（直著放的時候）就維持一顆一行；換了還是放不下就照樣往上伸出去，不再做別的。
        /// 電池行少於兩顆、拿不到物品的寬或高（無限大）時不換。measure＝量一行字的寬（資訊框的字級；LabelRenderer 用 TMP 量，離線測試用假的）。
        /// </summary>
        internal static List<Line> PairRechargerRows(List<Line> rows, float infoSize, float nameSize, float pad, float nameBoxHeight,
                                                     float itemWidth, float itemHeight, Func<string, float> measure)
        {
            int batteries = 0;
            foreach (var r in rows)
                if (r.Kind == LineKind.RechargerBattery) batteries++;
            if (batteries < 2 || float.IsInfinity(itemWidth) || float.IsInfinity(itemHeight)) return rows;
            if (BoxHeight(rows, infoSize, nameSize, pad) + nameBoxHeight <= itemHeight + FitTolerance) return rows;
            var paired = new List<Line>(rows.Count);
            Line? first = null;
            foreach (var r in rows)
            {
                if (r.Kind != LineKind.RechargerBattery)
                {
                    // 單數顆時最後一顆還在暫存：先放它、再放這一行，任何物品都有的行（耐久…；熱度在電池上面）才會接在所有電池後面
                    if (first.HasValue)
                    {
                        paired.Add(first.Value);
                        first = null;
                    }
                    paired.Add(r);
                    continue;
                }
                if (!first.HasValue)
                {
                    first = r;
                    continue;
                }
                var line = first.Value.WithText(first.Value.Text + " " + r.Text);
                first = null;
                if (!Fits(measure(line.Text), itemWidth - 2f * pad)) return rows;
                paired.Add(line);
            }
            if (first.HasValue) paired.Add(first.Value); // 3 顆、後面沒有別的行：最後一顆自己一行（照樣比物品窄）
            return paired;
        }

        // ── 數字格式 ──

        /// <summary>
        /// µl → ml 的字串，位數照遊戲 WaterHelper.FormatMl（101-Rev2）：((float)µl / 1000f).ToString(容量 &lt; 1000 ? "F2" : "F0")。
        /// 看的是**容器的容量**（capacityUl），不是液量：容量不到 1 ml（101-Rev2 的精密滴管 100／50 µL）寫兩位小數「0.10」（空的也是「0.00」），
        /// 其他寫整數。Rev16 以前遊戲一律 F0，那時原版沒有容量不到 1 ml 的容器，結果一樣。
        /// 容量是 0（讀不到 LIQUID_CONTAINER_CAPACITY，只有別的 mod 的容器會這樣）照舊寫整數（2026-12-08 審查後）：0 是「不知道多大」，
        /// 不是「不到 1 ml」；這樣和 1.8.0、Rev13 的遊戲一樣，代價是 101 上和遊戲自己的「250.00 ml」不同（遊戲的條件是容量 &lt; 1000，0 也算）。
        /// 這裡用整數算、自己拼小數點（同純度的小數），不受語系影響：整數是 µl ÷ 1000 四捨五入（.5 進位），兩位小數是 µl ÷ 10 四捨五入。
        /// 剛好一半（例如 55 µL）照 Mono 的 float 格式化推：先取 7 位有效數字再四捨五入、.5 進位，0.055f 寫成 0.06，和整數算的一樣
        /// （推的，實機沒核對過剛好一半的液量）。
        /// 負數當 0。
        /// </summary>
        internal static string Ml(int ul, int capacityUl)
        {
            if (capacityUl > 0 && capacityUl < 1000)
            {
                long hundredths = ul <= 0 ? 0 : (ul + 5L) / 10L;
                return (hundredths / 100).ToString(CultureInfo.InvariantCulture) + "." + (hundredths % 100).ToString("D2", CultureInfo.InvariantCulture);
            }
            return RoundedMl(ul).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>µl 四捨五入成整數 ml（Ml 的整數那一半：.5 進位、負數當 0）。公升（VolumeText 選 L）也從這個數換，兩種單位才不會互相矛盾。</summary>
        internal static long RoundedMl(int ul) => ul <= 0 ? 0 : (ul + 500L) / 1000L;

        /// <summary>
        /// 零寬空格（U+200B）：夾在液量的數字和 ml 中間。繁中 mod 的固定字串表給釀酒指南用的規則「^(750)ml$」會把整個 TMP 是
        /// 「750ml」的字換成「750毫升」，決定 178 起一格寬的 750ml 容器每次都是單獨一行「750ml」，夾一個看不見的字就對不上。
        /// 原始碼裡不直接寫這個字（看不見、編輯時容易丟），也不寫跳脫序列，用字碼建。
        /// </summary>
        internal const char Zwsp = (char)0x200B;

        /// <summary>
        /// 精確的液量那行：「250ml」，數字和 ml 中間夾零寬空格（Zwsp）。設定的說明（Tips）也用它，和資訊框畫的字一樣。
        /// 位數照容器的容量（Ml：容量不到 1 ml 的滴管寫「0.10ml」）。
        /// 「液體量單位」選 L（1.14.0）：先照 ml 的寫法四捨五入成整數 ml（RoundedMl），滿 1000 ml 的換成公升（Liters），不到的照寫 ml（含零寬空格）；
        /// 容量不到 1 ml 的滴管照舊寫兩位小數的 ml（裝不到 1 公升）。公升不夾零寬空格：繁中 mod 的固定字串表沒有吃整串「20L」「3.8L」的規則
        /// （2026-12-25 查 mods/zh-hant/text/hardcoded.tsv：L 的規則都要前面有「名稱: 」或「總體積：」、數字和 L 中間有空格）。
        /// </summary>
        internal static string VolumeText(int ul, int capacityUl, LiquidVolumeUnit unit = LiquidVolumeUnit.Ml)
        {
            if (unit == LiquidVolumeUnit.Liter && !(capacityUl > 0 && capacityUl < 1000))
            {
                long ml = RoundedMl(ul);
                if (ml >= 1000) return Liters(ml);
            }
            return Ml(ul, capacityUl) + Zwsp + "ml";
        }

        /// <summary>
        /// 整數 ml（≥ 1000）→ 公升的字：最多一位小數、無條件捨去、尾巴的 0 不寫（3850 →「3.8L」、19999 →「19.9L」、20000 →「20L」、1099 →「1L」）。
        /// 用整數拼小數點，不受語系影響（英文介面只能用 ASCII，同純度的小數）。
        /// </summary>
        internal static string Liters(long ml)
        {
            long tenths = ml / 100;
            string whole = (tenths / 10).ToString(CultureInfo.InvariantCulture);
            long dec = tenths % 10;
            return (dec == 0 ? whole : whole + "." + dec.ToString(CultureInfo.InvariantCulture)) + "L";
        }

        /// <summary>
        /// 純度那行：萬分比 → 照設定的位數寫百分比，一律無條件捨去：整數 `98%`、小數一位 `98.5%`、小數兩位 `98.52%`
        /// （兩位是原本的寫法，和遊戲提示框的掃描結果 string.Format("{1:F2}%", 萬分比 / 100.0) 一樣）。尾巴的 0 照寫（`70.0%`、`70.00%`），
        /// 同一個設定下每瓶的寬度一樣。捨去是為了不到 100 的不會寫成 100（99.99 在整數寫 `99%`、小數一位寫 `99.9%`）；
        /// 剛好 100% 不管幾位都寫「100%」（不寫 100.00%：一格寬放得下）。用整數拼不受語系的小數點影響（英文介面只能用 ASCII）。
        /// Off 回 null（呼叫的人不加這行）。
        /// </summary>
        internal static string PurityText(int purity, PurityFormat format)
        {
            if (format == PurityFormat.Off) return null;
            if (purity < 0) purity = 0;
            if (purity >= 10000) return "100%";
            switch (format)
            {
                case PurityFormat.Whole: return $"{purity / 100}%";
                case PurityFormat.OneDecimal: return $"{purity / 100}.{purity % 100 / 10}%";
                default: return $"{purity / 100}.{purity % 100:D2}%";
            }
        }

        /// <summary>
        /// 藥品純度那行：遊戲的百分比（double，0～100）無條件捨去成整數＋「%」（「88%」）。不加容忍：遊戲的等級門檻（≥ 99 這類）
        /// 也是比同一個 double，捨去後的數字和等級一致（98.996 寫 98%，等級是近藥用級）。超出 0～100 的夾在範圍內；不是數字（NaN）回 null（不畫）。
        /// </summary>
        internal static string DrugPurityText(double purity)
        {
            if (double.IsNaN(purity)) return null;
            if (purity < 0) purity = 0;
            if (purity > 100) purity = 100;
            return ((int)Math.Floor(purity)).ToString(CultureInfo.InvariantCulture) + "%";
        }

        // ── 電流轉換器的錢──

        /// <summary>
        /// 遊戲的信用點圖示（GeneralHelper.CreditIcon()：TMP 的 sprite 標籤），錢那行接在數字後面。mod 在 Init 換成遊戲給的那個字串
        /// （遊戲改了寫法也跟著）；這個檔不碰遊戲，離線測試用這個預設值（和 Rev16 的 CreditIcon() 一樣）。
        /// </summary>
        internal static string CreditIcon = "<sprite name=\"c\" tint=1 >";

        /// <summary>
        /// 今晚的電費：耗電（kJ）× 費率（CurrentConverterHelper.GetRate），最多兩位小數、無條件捨去、去掉尾巴的 0（「7.5」「6」「5.6」）。
        /// 不進位：遊戲結算是全店加總後才進位一次（UpdateServiceCost），每台各自進位加起來會比結算多。
        /// 費率是 float，而且是連減出來的（每次升級 Mathf.Max(0, 舊 − 0.1f)，再乘 1 − 折扣 ÷ 100）：1.4 存成 1.39999998、
        /// 85 折的 1.275 存成 1.2750001，升 5 次的 1.0 是 0.99999988，直接乘再捨去會少一分（3 × 1.4 → 4.1999998 → 4.19；101 × 0.99999988 → 100.99）。
        /// 遊戲的費率最多 3 位小數（1.5～1.0 每格 0.1，乘 1、0.85、0.75、0.5），所以先換成 decimal、四捨五入到 4 位小數（變回 1.4、1.275、1.0），
        /// 再乘、捨去到兩位：這時的乘積是精確的，不用另外加容忍。用 decimal 拼字，不受語系的小數點影響。
        /// 負數、不是數字的費率當 0。
        /// </summary>
        internal static string Credits(int energy, float rate)
        {
            if (energy <= 0 || float.IsNaN(rate) || float.IsInfinity(rate) || rate <= 0f) return "0";
            decimal r = Math.Round((decimal)rate, 4, MidpointRounding.AwayFromZero);
            decimal v = Math.Floor(r * energy * 100m) / 100m;
            return v.ToString("0.##", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// 電那行的錢：前面一個 ASCII 負號（要付出去的錢；只加在最前面，「-6/8/14₡」不是每個數字都加）、後面緊接信用點圖示。
        /// cost＝Credits 或 CreditList 的字。資訊框（AddPower）和「顯示電量」說明的例子（Tips.MachinePower）都用這個，兩邊才會一樣。
        /// 負號用 ASCII 的「-」：和今晚的電力收支（NetKj）一樣，英文字型缺 U+2212 這類符號。
        /// </summary>
        internal static string CostText(string cost) => "-" + cost + CreditIcon;

        /// <summary>白天按次用電的機器用一次的價錢（遊戲的 ToCredits：每次各自進位，是整數）用「/」接起來：瓶子印表機「6/8/14」。空的回 null。</summary>
        internal static string CreditList(IReadOnlyList<int> credits)
        {
            if (credits == null || credits.Count == 0) return null;
            var parts = new string[credits.Count];
            for (int i = 0; i < credits.Count; i++) parts[i] = credits[i].ToString(CultureInfo.InvariantCulture);
            return string.Join("/", parts);
        }

        /// <summary>
        /// 白天按次用電的機器用一次要多少電（kJ），照按鈕的順序：瓶子印表機寫已經解鎖的幾種（小瓶一定有，一般、大瓶解鎖了才列：
        /// MachineBottlePrinter.IsNormalUnlocked／IsLargeUnlocked），改造體掃描器一個；其他機器是空的。
        /// 量由呼叫端從遊戲的常數給（MachineBottlePrinter.SMALL_PRINT_COST 這些）。
        /// </summary>
        internal static List<int> PerUseEnergies(string identifier, bool normalUnlocked, bool largeUnlocked, int small, int normal, int large, int scan)
        {
            var list = new List<int>(3);
            switch (identifier)
            {
                case MachineLogic.BottlePrinterId:
                    list.Add(small);
                    if (normalUnlocked) list.Add(normal);
                    if (largeUnlocked) list.Add(large);
                    break;
                case MachineLogic.AugScannerId: list.Add(scan); break;
            }
            return list;
        }

        /// <summary>
        /// 電流轉換器的服務今晚會不會啟用（修第一天的誤報），照打烊時遊戲 CurrentConverterHelper.UpdateServiceCost 的結果：
        /// 店裡（PlayerStore.FindAllItem、沒有 ITEM_BEHIND_LOCK_TAG）有自己的轉換器、服務還沒介紹過（introduced）時遊戲把它設成介紹過、勾選（isUsing），
        /// 接著 unlocked＝introduced；啟用＝unlocked 而且勾選（StoreService.IsActive）。所以介紹過的照現在的勾選（結算畫面取消勾選過的照舊不啟用），
        /// 沒介紹過的看店裡有沒有自己的轉換器（剛買第一顆的那天：白天服務還沒解鎖，遊戲提示框也寫能量不足，打烊時才自動解鎖、勾選）。
        /// 沒有這個服務（hasService 是 false）不啟用。
        /// </summary>
        internal static bool ConverterServiceTonight(bool hasService, bool introduced, bool isUsing, bool ownConverterInStore) =>
            hasService && (introduced ? isUsing : ownConverterInStore);

        /// <summary>
        /// 水量的估計分段，照抄遊戲 WaterHelper.GetEstimatedVolume（百分比用 float 算）：
        /// 0 滿（≥100）、1 快滿（&gt;90）、2 過半（&gt;70）、3 半滿（&gt;50）、4 不到半（&gt;30）、5 快空（&gt;0）、6 空。
        /// </summary>
        internal static int EstimateIndex(int current, int total)
        {
            if (total <= 0) return 6;
            float pct = (float)current / total * 100f;
            if (pct >= 100f) return 0;
            if (pct > 90f) return 1;
            if (pct > 70f) return 2;
            if (pct > 50f) return 3;
            if (pct > 30f) return 4;
            if (pct > 0f) return 5;
            return 6;
        }

        /// <summary>
        /// 電量：只寫剩多少 kJ（遊戲提示框是「(8/100kJ)」，容量看電池的圖、種類就知道，標籤拿掉免得太寬、蓋到旁邊的標籤）。
        /// </summary>
        internal static string Kj(int energy) => $"{energy}kJ";

        /// <summary>
        /// 電量的字照「電量單位」（1.14.0）：kJ 寫「41kJ」（Kj）、% 寫「41%」（ChargePercent）。單獨的電池、充能器、電池槽裡那顆、機器的電那行都用這個，
        /// 同一顆電池在哪裡都寫一樣的字。容量 ≤ 0（不知道容量）時算不出比例，選 % 也寫 kJ（Claude 定的；呼叫端只傳有容量的電池，照理用不到）。
        /// </summary>
        internal static string ChargeText(int energy, int capacity, BatteryChargeUnit unit) =>
            unit == BatteryChargeUnit.Percent && capacity > 0 ? ChargePercent(energy, capacity).ToString(CultureInfo.InvariantCulture) + "%" : Kj(energy);

        /// <summary>
        /// 剩的電佔容量多少（0～100）：無條件捨去；充滿（≥ 容量）才是 100；還有電但不到 1% 寫 1（不然看起來和沒電一樣）；0 以下是 0。
        /// 乘 100 用 long（電量可以到 int 的上限，乘了會溢位）。capacity 要 &gt; 0（ChargeText 先擋）。
        /// </summary>
        internal static int ChargePercent(int energy, int capacity)
        {
            if (energy <= 0) return 0;
            if (energy >= capacity) return 100;
            long p = (long)energy * 100L / capacity;
            return p < 1 ? 1 : (int)p;
        }

        /// <summary>電池今晚會充多少電：綠字「+4kJ」，不加前綴、長短一樣、不拆。</summary>
        internal static string TonightKj(int charge) => $"+{charge}kJ";

        /// <summary>
        /// 機器今晚的電力收支：正的「+4kJ」（同 TonightKj）、負的「-8kJ」。負號用 ASCII 的「-」：英文字型缺一些符號
        /// （U+2212 這類），英文介面只能用 ASCII。不加前綴、長短一樣、不拆。
        /// </summary>
        internal static string NetKj(int net) => net < 0 ? $"-{-(long)net}kJ" : TonightKj(net);

        // ── 今晚的充電與電力收支──

        /// <summary>
        /// 電池充 add 之後的電量，照遊戲 PowerHelper.ChargeBattery：加完不超過上限就加上去，超過就停在上限（每一次充電都這樣，
        /// 好幾個來源依序充和加總後充一次結果一樣）。add ≤ 0 時不變。用 long 算，不溢位（energy 收 long：收支先扣再充時可能是扣完的電量）。
        /// 先比「到上限還差多少」再加：energy＋add 在 add 很大（接近 long.MaxValue）時會溢位，max − energy 不會（energy 只會在 int 的兩倍範圍內）。
        /// </summary>
        internal static long ChargedEnergy(long energy, int max, long add)
        {
            if (add <= 0) return energy;
            return add >= max - energy ? max : energy + add;
        }

        /// <summary>
        /// 電池今晚會充進多少（現在只剩單獨的電池用，機器改成 TonightNet）：今晚所有來源加起來，從現在的電量充到上限為止，
        /// 不扣用掉的電（單獨的電池沒有支出）。0 以下回 0（不顯示）。
        /// </summary>
        internal static int TonightGain(int energy, int max, long total)
        {
            long gain = ChargedEnergy(energy, max, total) - energy;
            return gain <= 0 ? 0 : (int)Math.Min(gain, int.MaxValue);
        }

        /// <summary>
        /// 電夠不夠今晚用：照遊戲 PowerHelper.CanDrawPowerSource 的比較（電量 − 耗電 ≥ 0），電量用現在的加上今晚機器用電前
        /// 一定會充進來的（early，照上限）。電流轉換器、超科技電池不充電，呼叫端照遊戲原本的判斷。
        /// </summary>
        internal static bool EnoughAfterEarly(int energy, int max, long early, int draw) => ChargedEnergy(energy, max, early) - draw >= 0;

        /// <summary>
        /// 今晚會扣多少電：遊戲今晚會跑這台（runsTonight）、沒有原因（MachineLogic.Decide）、電夠今晚用
        /// （!insufficient，和紅字同一個判斷）時是今晚的耗電（MachineLogic.NightlyPowerUse），不然 0。
        /// 遊戲每台機器都是確定要運作才扣電，電不夠時 DrawPowerSource 一點都不扣。
        /// 已淨化完、蒸餾器沒有可蒸發的這類原因一律照真實水質判斷，有原因就不扣。
        /// 缺電（NoPower）時有原因、insufficient 也成立，兩個條件都不扣。
        /// worksDespiteReason＝有原因、今晚卻照樣運作扣電：彈藥復裝機裝填缺料（原因是缺哪一樣）、但今晚會清洗（MachineFacts.CleanPending）。
        /// 遊戲每晚最多扣一次電，裝填那段沒扣到時清洗第一次真的要做就扣（AmmoPressHelper.RunCleaning 986、998 行），所以這晚照扣；電不夠時照舊不扣
        /// （這時原因是缺電、insufficient 也成立，兩個條件都不扣）。
        /// 其他機器一律 false（有原因就是今晚不動）。
        /// 1.8.1 的 nothingToDo（再包裝機、彈藥復裝機沒有原因、卻沒事做的晚上不扣）這一版拿掉：兩台都有了自己的原因，
        /// 有原因本來就不扣。Module Programmer 一般版存滿決定 569 起不走這裡：MachineRules.ReadPower 直接把 use 算 0、不判紅。
        /// </summary>
        internal static int TonightDraw(bool runsTonight, Reason reason, bool insufficient, int use, bool worksDespiteReason = false) =>
            runsTonight && (reason == Reason.None || worksDespiteReason) && !insufficient && use > 0 ? use : 0;

        /// <summary>
        /// 機器電池今晚的電力收支＝今晚過完的電量 − 現在的電量。income＝今晚會充進這顆電池的（PowerReader 的充電表，還沒照上限扣），
        /// draw＝今晚會扣的電（TonightDraw）。
        /// - 一般的機器（drawFirst 是 false）：遊戲每晚先跑早充那一輪、再跑機器用電那一輪，所以先充到上限、再扣：
        ///   min(現在＋收入, 上限) − 扣的電 − 現在。電滿的機器貼著能量陣列時收入被上限吃掉，收支是 −耗電，不是收入 − 耗電。
        /// - 在早充那一輪用電的機器（drawFirst，MachineLogic.DrawsPowerEarly：警報系統）：和紅字一樣當作先扣再充：
        ///   min(現在 − 扣的電 ＋ 收入, 上限) − 現在。只有快滿、或現在不夠加上收入就夠時，和先充再扣的結果不同。
        /// 用 long 算，結果超過 int 的範圍時夾在範圍內。
        /// </summary>
        internal static int TonightNet(int energy, int max, long income, int draw, bool drawFirst)
        {
            if (draw < 0) draw = 0;
            long end = drawFirst ? ChargedEnergy((long)energy - draw, max, income) : ChargedEnergy(energy, max, income) - draw;
            long net = end - energy;
            return (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, net));
        }

        /// <summary>NightsLeft 最多算幾晚；回這個數字＝超過 99 晚（資訊框寫 99+）。</summary>
        internal const int NightsCap = 100;

        /// <summary>
        /// 電力收支是負的時候還撐幾天：含今晚，電池還能完整扣幾晚。假設之後每晚的收入（income）、耗電（draw）都和今晚一樣，
        /// 每晚照 TonightNet 同一套順序算，所以第一晚的結果就是 TonightNet：
        /// - 一般的機器：先充到上限（ChargedEnergy）、再扣。充完不夠扣就停：遊戲電不夠時 DrawPowerSource 一點都不扣，那晚機器不動
        ///   （和 EnoughAfterEarly 同一個比較）。
        /// - drawFirst（警報系統，MachineLogic.DrawsPowerEarly）：先扣、再充；現在的電不夠扣就停。
        /// 最多算 NightsCap（100）晚，滿了回 NightsCap（＝超過 99）。某一晚過完電量沒有變少時直接回 NightsCap：每晚的算法對電量是
        /// 單調不減的（電量多，充完、扣完也不會比較少），夠不夠扣的判斷也一樣，所以之後每晚都會一樣或更多，永遠撐得住
        /// （例如電滿、貼著能量陣列、收入 ≥ 耗電但被上限吃掉：收支是 −耗電，實際每晚都充回滿的）。
        /// 用 long 算，不溢位。今晚就扣不了（呼叫端照理不會這時候叫：那時電那行紅字、收支不扣電）回 0。
        /// </summary>
        internal static int NightsLeft(int energy, int max, long income, int draw, bool drawFirst)
        {
            if (draw < 0) draw = 0;
            long e = energy;
            for (int n = 0; n < NightsCap; n++)
            {
                long next;
                if (drawFirst)
                {
                    if (e < draw) return n;
                    next = ChargedEnergy(e - draw, max, income);
                }
                else
                {
                    long charged = ChargedEnergy(e, max, income);
                    if (charged < draw) return n;
                    next = charged - draw;
                }
                if (next >= e) return NightsCap;
                e = next;
            }
            return NightsCap;
        }

        /// <summary>
        /// 進度還要幾天完成。遊戲每晚把 current 加上每晚點數（speed），加完 current ≥ target 就完成
        /// （MachineProgressHelper.ContinueProgressTypeMachine → IsProgressTypeMachineFinished），所以＝(target − current) ÷ speed 有餘數進一；
        /// 剩 1 天＝今晚跑完、明天早上好。current 已經 ≥ target 時今晚一樣會完成，算 1 天。
        /// speed ≤ 0 回 null（不顯示，免得除以零；遊戲的模組照理不會讓它變成 0 以下）。用 long 算，極端的數字也不溢位。
        /// </summary>
        internal static long? DaysLeft(int current, int target, int speed)
        {
            if (speed <= 0) return null;
            long remaining = (long)target - current;
            if (remaining <= 0) return 1;
            return (remaining + speed - 1) / speed;
        }

        /// <summary>
        /// 機器今晚不會動（這時不顯示剩幾天，免得看起來明天就會好）：有原因、電不夠今晚用、電池槽沒有電源。
        /// 和原因那行、紅字電量同一套判斷；那兩行被設定關掉時照樣算（MachineRules 在進度開著時一定判斷原因，電一律讀）。
        /// 缺電是原因、也是 Insufficient，結果和缺電變成原因以前一樣。
        /// </summary>
        internal static bool StopsTonight(MachineInfo m) => m.Reason != Reason.None || PowerStopsTonight(m);

        /// <summary>
        /// 電讓機器今晚不會動（StopsTonight 不看原因的那一半）：電不夠今晚用、電池槽沒有電源。彈藥復裝機的彈藥、清洗兩行用它：
        /// 裝填缺料（有原因）時今晚照樣會清洗，擋得住清洗的只有電；遊戲每晚對整台最多扣一次電，電不夠時兩邊都不做。
        /// </summary>
        internal static bool PowerStopsTonight(MachineInfo m) => m.Insufficient || m.Power == PowerKind.Empty;

        // ── 標籤的行 ──

        /// <summary>
        /// 玩家取的名稱整理成一行要顯示的字：照原樣、不翻譯、不截斷。換行、tab 這類控制字元換成空白（標籤一行一行排，
        /// 名稱要在同一行）；空的或只有空白回 null（沒有名稱行）。名稱裡的 TMP 標籤（&lt;color&gt; 之類）不在這裡處理：
        /// 標籤的 TMP 關掉 rich text 與控制字元的解析（LabelRenderer.NewText），照字面顯示，改不到我們的排版。
        /// 大部分的名稱沒有控制字元：那時直接回原本的字串（同一個參考），不另外配置。常駐的名稱每 0.25 秒對畫面上每個取過名的物品叫一次，
        /// 不按鍵時也一直跑，配置會累積成週期性的 GC 卡頓（1.0.1 修掉的那一類）。
        /// </summary>
        internal static string CleanName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            bool control = false, blank = true;
            foreach (char c in raw)
            {
                if (char.IsControl(c)) control = true;
                else if (!char.IsWhiteSpace(c)) blank = false;
            }
            // 控制字元換成空白後也算空白，所以「全是控制字元或空白」就是沒有名稱（和下面換完再 Trim 的結果一樣）
            if (blank) return null;
            if (!control) return raw;
            var chars = raw.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
                if (char.IsControl(chars[i])) chars[i] = ' ';
            return new string(chars);
        }

        /// <summary>
        /// 名稱的分類（NameKind）：機器優先（機器也有自己的視窗），再看有沒有自己的視窗。machine＝有電池槽、沒壞（ItemReader.IsMachine，
        /// 和畫機器標籤的條件一樣）；hasOwnWindow＝contentWindow 不是 null。
        /// </summary>
        internal static NameKind NameKindOf(bool machine, bool hasOwnWindow) =>
            machine ? NameKind.Machine : hasOwnWindow ? NameKind.Container : NameKind.Item;

        /// <summary>
        /// 出門選背包的視窗：選項物品對回真正的背包。遊戲 ResponseList.CreateAfterhoursResponse 先放「不帶背包出門」（假的塑膠袋），
        /// 再照 GetAllOwnedItemsByTag("BACKPACK_TAG") 的順序每個背包一個選項，所以 choiceItems[i + 1] 是 backpacks[i]。
        /// into 先清空；數量對得上（choiceItems 比 backpacks 多一個）、每一對的圖也一樣（sameLook：遊戲照背包抄 spriteAtlasPath、spritePath，
        /// BackpackChoices 比這兩個）才配，回 Paired（沒有背包時只有塑膠袋，配 0 個、照樣是 Paired）。
        /// 數量對不上（遊戲改了排法、別的 mod 加了選項）回 CountMismatch，有一對的圖不一樣（順序變了）回 LookMismatch：都一個都不配。
        /// 任一邊是 null 的那一對跳過（不比圖、不配）。sameLook 是 null 時不比圖。
        /// </summary>
        internal static ChoicePairing PairBackpackChoices<T>(IList<T> choiceItems, IList<T> backpacks, Func<T, T, bool> sameLook, Dictionary<T, T> into)
            where T : class
        {
            into.Clear();
            if (choiceItems == null || backpacks == null || choiceItems.Count != backpacks.Count + 1) return ChoicePairing.CountMismatch;
            for (int i = 0; i < backpacks.Count; i++)
            {
                var choice = choiceItems[i + 1];
                var backpack = backpacks[i];
                if (choice == null || backpack == null) continue;
                if (sameLook != null && !sameLook(choice, backpack))
                {
                    into.Clear();
                    return ChoicePairing.LookMismatch;
                }
                into[choice] = backpack;
            }
            return ChoicePairing.Paired;
        }

        /// <summary>
        /// 那種物品的名稱要不要顯示：機器照「顯示機器名稱」，有自己視窗的照「顯示箱子名稱」，其他物品照「顯示其他物品名稱」。
        /// </summary>
        internal static bool ShowsName(NameKind kind, Display d) => kind switch
        {
            NameKind.Machine => d.MachineName,
            NameKind.Container => d.ContainerName,
            _ => d.ItemName,
        };

        /// <summary>
        /// 料斗自動編的號碼：遊戲替自己的料斗自動取名「#」加計數（HopperHelper.EnsureLabel），料斗一多，常駐的「#1」「#2」
        /// 只會擋畫面，所以常駐時不畫；按鍵的完整資訊照舊畫。用原始的名稱判斷（CleanName 之前）：「#」後面一個以上的 ASCII 數字、
        /// 前後沒有別的字（玩家自己改的「#1 水」「 #1」不算）。不是料斗的「#3」是玩家取的，照畫。
        /// </summary>
        internal static bool IsAutoHopperName(bool isHopper, string rawName)
        {
            if (!isHopper || rawName == null || rawName.Length < 2 || rawName[0] != '#') return false;
            for (int i = 1; i < rawName.Length; i++)
                if (rawName[i] < '0' || rawName[i] > '9') return false;
            return true;
        }

        /// <summary>
        /// 常駐時一個物品的行：只有名稱一行，或空的清單（開關關掉、沒取名、料斗自動編的號碼）。
        /// show＝那種物品的名稱開關（ShowsName）。寫進 into（先清空）並回傳它：常駐時每 0.25 秒對每個物品叫一次，
        /// 重用同一個清單、不每個物品配置一個（呼叫端用完就換下一個物品，LabelRenderer.Put 不留著傳進去的清單）。
        /// </summary>
        internal static List<Line> PinnedNameLines(string rawName, bool show, bool isHopper, List<Line> into)
        {
            into.Clear();
            var name = show && !IsAutoHopperName(isHopper, rawName) ? CleanName(rawName) : null;
            if (name != null) into.Add(new Line(name, LineColor.Name));
            return into;
        }

        /// <summary>
        /// 設定檔裡名稱位置的值是不是 1.1.0 以前的 Label（不分大小寫、前後的空白不算，和遊戲讀列舉的 Enum.Parse(ignoreCase) 一樣寬）。
        /// 是的話 Settings.MigrateNamePosition 改成 InfoBox。
        /// </summary>
        internal static bool IsOldNamePosition(string raw) =>
            raw != null && string.Equals(raw.Trim(), "Label", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// 1.3.0 名稱位置拆成兩個設定：更新前名稱位置選 InfoBox 的玩家，「名稱位置（資訊框未顯示時）」要設成 BottomLeft（畫面不變），只轉一次。
        /// idleRaw＝探測到設定檔裡新設定原本存的字串：""＝設定檔還沒有這個 key（第一次用 1.3.0），null＝探測不了（不轉）；
        /// shown＝讀完（含 Label→InfoBox 轉換之後）的「名稱位置（資訊框顯示時）」。設定檔已經有這個 key 的（玩家選過、或轉過一次）不轉。
        /// </summary>
        internal static bool IdleNeedsBottomLeft(string idleRaw, NamePosition shown) =>
            idleRaw != null && idleRaw.Length == 0 && shown == NamePosition.InfoBox;

        /// <summary>
        /// 這一幀畫什麼：
        /// - 按鍵叫出來的（KeySwitch 說要顯示：Hold 按著、Toggle 開著，而且沒被擋）→ 完整資訊。
        /// - 不然，總是顯示名稱開著而且三個名稱開關至少開一個，或狀態圖示選 Always 而且三個圖示開關至少開一個（alwaysIcons，IconSettings.WithoutKey），
        ///   不在過場 → 常駐（Names：名稱、圖示各自照設定畫）。打字、正在設定按鍵時 KeySwitch 被擋，這裡照樣常駐（擋的是按鍵）；沒綁鍵時也一樣。
        ///   三個名稱開關全關、圖示的開關全關時當作沒有常駐的東西（不每 0.25 秒白找一次）。
        /// - 其他 → 都不畫。過場時一律不畫（KeySwitch 本來就把過場算被擋）。
        /// </summary>
        internal static ShowState ShowStateOf(bool keyShows, bool alwaysNames, bool anyNameSwitch, bool alwaysIcons, bool cinematic)
        {
            if (cinematic) return ShowState.None;
            if (keyShows) return ShowState.Full;
            return alwaysNames && anyNameSwitch || alwaysIcons ? ShowState.Names : ShowState.None;
        }

        /// <summary>
        /// 這一幀從 prev 換到 next 時 Runner 要做的事（狀態沒變時全部是 false）：
        /// - Hide：變成不畫（從名稱或完整資訊）→ 全部藏起來。
        /// - RecomputeNow：變成名稱或完整資訊（含名稱↔完整）→ 這一幀就重算，不等 0.25 秒（放開鍵時資訊框要當幀消失）。
        /// - FullStarted／FullEnded：完整資訊開始／結束（效能量測的「按下／按住」期間，Perf.StartShowing／StopShowing；除錯 log 的「顯示」那一行）。
        ///   常駐↔不畫不算：常駐的名稱與 Always 的狀態圖示不另外量，算在「沒按」的期間裡。
        /// </summary>
        internal static ShowTransition TransitionOf(ShowState prev, ShowState next) => new ShowTransition(
            hide: next == ShowState.None && prev != ShowState.None,
            recomputeNow: next != ShowState.None && next != prev,
            fullStarted: next == ShowState.Full && prev != ShowState.Full,
            fullEnded: prev == ShowState.Full && next != ShowState.Full);

        /// <summary>
        /// 前面加名稱那一行（名稱是第一行，淡藍色；畫在哪裡由名稱位置決定、看 NamePlaceOf，LabelRenderer 照 IsName 分開）。
        /// show＝那種物品的名稱開關；沒有名稱或關掉時只回 body（null 當空的）。
        /// </summary>
        internal static List<Line> WithName(string rawName, bool show, List<Line> body)
        {
            var lines = new List<Line>();
            var name = show ? CleanName(rawName) : null;
            if (name != null) lines.Add(new Line(name, LineColor.Name));
            if (body != null) lines.AddRange(body);
            return lines;
        }

        /// <summary>
        /// 液體容器的行：由上往下濾材、比例、液量。液量一行（「顯示液體量」三選一：不顯示／空容器除外／一直顯示）在最下面；
        /// 容器不是空的才在它上面加比例一行（「顯示純度」不是「關」時；空的不顯示；掃描器頁「要求有水質掃描器」勾著又沒有時不寫）。
        /// 純度一律是真實的成分。兩個都不寫時是空的清單（沒有標籤）。
        /// filters：裝濾材的東西（水罐）裡的濾材，在比例、液量上面加一行（所有液體容器的液量都在最下面一行、比例和液量連在一起；
        /// 沒裝時開關「顯示「沒濾材」」、有裝時「顯示耐久度」）；不是裝濾材的東西是 null。
        /// </summary>
        internal static List<Line> WaterLines(Strings s, WaterInfo w, Display d, FilterInfo filters = null)
        {
            var lines = new List<Line>();
            // ⚠ 的濾材（沒濾材、加總 0，FilterInfo.Warning）是原因行，熱度接在它下面（和循環水養殖系統 ⚠ 的濾材一致）
            AddFilter(lines, s, filters, d, FilterOwner.Container, filters != null && filters.Warning);
            AddWater(lines, s, w, d);
            return lines;
        }

        /// <summary>
        /// 比例、液量兩行（單獨的容器和機器裡的液體共用；設定「顯示純度」「顯示液體量」）：由上往下，比例（量最多的那種液體佔總量的比例，
        /// 預設「70.0%」，位數照「顯示純度」，「100%」；PurityText）在上、液量（「250ml」，數字和 ml 中間夾零寬空格，VolumeText，
        /// 沒有刻度時是估計的字）在下（取代「第一行液量、第二行比例」：資訊框從左下角往上長，空瓶只有液量，並排時液量才在同一個高度）。
        /// 1.12.0：比例那行寫出主成分是哪種液體（水也寫），照「顯示液體名稱」寫在純度前或後（LiquidLine）；純度關著時名稱單獨一行。
        /// 比物品寬時名稱與純度拆兩行（LabelRenderer 排的時候，SplitLiquidNames），所以一格寬的瓶子是名稱、純度、液量三行。
        /// 兩行都沒有前綴、長短一樣，不觸發 ChooseForm 的換短、拆兩行（對液體兩行不再作用）。空的容器不寫比例，也不寫名稱。
        /// 1.4.0 第⑥段以前水寫「水量 4000ml」「水質 98.52%」、主成分不是水時寫液體名稱，決定 178 改成這樣。
        /// 決定 636、630：掃描器頁「要求有水質掃描器」勾著又沒有掃描器（w.PurityHidden）時不寫比例，液量照舊；名稱也不寫。
        /// 決定 633：液量照三選一（WritesVolume），選「空容器除外」時空的容器不寫液量那行。
        /// 1.14.0：精確的液量照「液體量單位」寫 ml 或 L（VolumeText）；估計的字不變。
        /// </summary>
        static void AddWater(List<Line> lines, Strings s, WaterInfo w, Display d)
        {
            if (w == null) return;
            // 1.12.0：純度那行寫出主成分是哪種液體（名稱在前或在後，純度關著時名稱單獨一行）；條件和純度一樣：空的容器、成分看不到時都不寫
            if (w.VolumeUl > 0 && !w.PurityHidden)
            {
                string purity = PurityText(w.Purity, d.WaterPurity);
                string name = d.LiquidName != LiquidNameMode.Off ? LiquidNameText(s, w, d.WaterGrade) : null;
                // 短名表認得的液體：名稱那段不換行、伸出去；認不得的寫遊戲的全名，照「長文字換行」
                var line = LiquidLine(name, purity, d.LiquidName, LiquidIndex(w.MainId) >= 0);
                if (line.HasValue) lines.Add(line.Value);
            }
            if (WritesVolume(d.WaterVolume, w.VolumeUl))
                lines.Add(new Line(w.ExactVolume ? VolumeText(w.VolumeUl, w.CapacityUl, d.VolumeUnit) : s.Estimates[EstimateIndex(w.VolumeUl, w.CapacityUl)]));
        }

        /// <summary>
        /// 水的等級的門檻（萬分比）：照抄遊戲 WaterFeatureHelper.WATER_PURITIES（102-Rev2：純水 9990、優質水 9900、基礎水 9800、幽靈水 9600、
        /// 鐵鏽水 9000、溝渠水 3500），≥ 就算那一級，順序同 Strings.WaterGrades。不叫遊戲的 GetWaterIndex：它重新讀一次成分，而且低於 3500 時記 LogError。
        /// 用資訊框純度那行同一個萬分比（WaterInfo.Purity，MainLiquidPick.Ratio：水 × 10000 ÷ 總量、捨去，和遊戲 WaterHelper.GetWaterPurity 同一個算法），
        /// 等級和寫出來的純度不會矛盾（99.9% 一定是純水）。
        /// </summary>
        internal static readonly int[] WaterPurities = { 9990, 9900, 9800, 9600, 9000, 3500 };

        /// <summary>水的等級（WaterPurities 的位置）；低於 3500 遊戲沒有等級，回 -1（照舊寫「水」）。</summary>
        internal static int WaterGradeIndex(int purity)
        {
            for (int i = 0; i < WaterPurities.Length; i++)
                if (purity >= WaterPurities[i]) return i;
            return -1;
        }

        /// <summary>
        /// 純度那行的液體名稱：短名表的字（Strings.LiquidName）；主要成分是水（識別值 water，LiquidIds 的第一個）、
        /// 「顯示水的等級」開著、純度有等級（WaterGradeIndex）時換成等級的短名（Strings.WaterGrades）。其他液體、35% 以下的水照舊。
        /// 不配置（Strings 存好的字）。
        /// </summary>
        internal static string LiquidNameText(Strings s, WaterInfo w, bool waterGrade)
        {
            if (waterGrade && LiquidIndex(w.MainId) == 0)
            {
                int g = WaterGradeIndex(w.Purity);
                if (g >= 0 && s.WaterGrades != null && g < s.WaterGrades.Length) return s.WaterGrades[g];
            }
            return s.LiquidName(w.MainId, w.MainName);
        }

        /// <summary>
        /// 純度那行：name＝液體名稱（「顯示液體名稱」不顯示、或認不得又沒有遊戲名稱時是 null），purity＝純度的字（「顯示純度」不顯示時是 null）。
        /// - 兩個都有：同一行（Line.LiquidPair），純度前「水 98.5%」、純度後「98.5% 水」；比物品寬時排的時候拆兩行（SplitLiquidNames）。
        /// - 只有純度：照 1.11.1 以前一樣，沒有前綴的一行「98.5%」。
        /// - 只有名稱（純度關著）：名稱單獨一行；認不得的液體（遊戲的全名）比物品寬時照「長文字換行」換行，
        ///   短名表認得的（shortName）不換、伸出去（1.13.0，大字時一格寬的瓶子不會切成「Wat」「er」，和數字一樣伸出去）。
        /// - 都沒有：沒有這行（回 null）。設定的說明（Tips.LiquidName）用同一個組法，說明的例子和資訊框畫的字一樣。
        /// shortName＝名稱是短名表的字（Rules.LiquidIndex 認得那個識別值）；拆兩行時的名稱那段也照它（Line.NameWraps，SplitLiquidNames）。
        /// </summary>
        internal static Line? LiquidLine(string name, string purity, LiquidNameMode mode, bool shortName)
        {
            bool hasName = mode != LiquidNameMode.Off && !string.IsNullOrEmpty(name);
            if (purity == null) return !hasName ? (Line?)null : shortName ? new Line(name) : Line.Wrapping(name, LineColor.White);
            if (!hasName) return new Line(purity);
            return Line.LiquidPair(name, purity, mode == LiquidNameMode.BeforePurity, !shortName);
        }

        /// <summary>有沒有液體名稱和純度同一行的行（Line.IsLiquidPair）：LabelRenderer 只在有的時候才建量字的閉包、叫 SplitLiquidNames。</summary>
        internal static bool HasLiquidPair(IReadOnlyList<Line> lines)
        {
            foreach (var l in lines)
                if (l.IsLiquidPair && l.ValueTail != null) return true;
            return false;
        }

        /// <summary>
        /// 液體名稱和純度同一行放不下時拆兩行：那行（加左右內距）比物品寬（available＝物品寬 − 左右內距）時換成兩行，
        /// 由上往下照 Line.LiquidPair 記的兩段（純度前：名稱、純度；純度後：純度、名稱），放在原本那行的位置；其他行不動。
        /// 只看這一行自己放不放得下，不經過 ChooseForm：決定 48 的拆兩行是整個框一起換短、有前綴的行全部拆開，
        /// 用它的話一格寬的瓶子上贓物的熱度、兩格寬機器上的成品數也會被連帶拆開。不看「長文字換行」（同一行放不下才獨立一行）。
        /// 拆出來的名稱那段：認不得的液體（Line.NameWraps，遊戲的全名）照「長文字換行」換行（Line.Wrapping）；短名表認得的不換（1.13.0，
        /// 短名是照中字級量到放得進一格寬的，大字時伸出去，和純度、液量一樣，不從字母中間切開）。純度那段不換（「70.00%」從中間斷開就看不懂了）。
        /// 一格寬的瓶子（小瓶 1x2）中字級時名稱、純度一定拆成兩行（加上液量是三行）：一格寬可用 14.65，「水 98.5%」就放不下。
        /// measure＝量一行字的寬（資訊框的字級，第二個參數是「這行有格式標籤」，這種行一律沒有）。剛好等寬算放得下。沒有要拆的行時直接回 lines（不配置）：
        /// 呼叫端（LabelRenderer.FillInfo）用「回傳的是不是同一個清單」判斷拆了沒，拆了才讓拆出來的名稱那段跟著「長文字換行」（LiquidPair 本身不標 Wraps）。
        /// </summary>
        internal static List<Line> SplitLiquidNames(List<Line> lines, float available, Func<string, bool, float> measure)
        {
            List<Line> result = null;
            for (int i = 0; i < lines.Count; i++)
            {
                var l = lines[i];
                bool split = l.IsLiquidPair && l.ValueTail != null && !float.IsInfinity(available) && !Fits(measure(l.Text, false), available);
                if (!split)
                {
                    result?.Add(l);
                    continue;
                }
                if (result == null)
                {
                    result = new List<Line>(lines.Count + 1);
                    for (int j = 0; j < i; j++) result.Add(lines[j]);
                }
                bool nameFirst = l.Kind == LineKind.LiquidNameBefore;
                result.Add(nameFirst ? NamePiece(l.ValueHead, l) : new Line(l.ValueHead, l.Color));
                result.Add(nameFirst ? new Line(l.ValueTail, l.Color) : NamePiece(l.ValueTail, l));
            }
            return result ?? lines;
        }

        /// <summary>拆出來的名稱那段（SplitLiquidNames）：認不得的液體照「長文字換行」（Line.Wrapping），短名表的一般一行、不換。</summary>
        static Line NamePiece(string name, Line pair) => pair.NameWraps ? Line.Wrapping(name, pair.Color) : new Line(name, pair.Color);

        /// <summary>
        /// 遊戲的 41 種液體的識別值（Liquid.SetIdentifier 的值，101-Rev5 反編譯 Liquid.cs，順序照 Liquid.Liquids）：短名表（Strings.Liquids，csv 的 info_liquid_&lt;識別值&gt;）
        /// 的順序。7 種和遊戲的字串 key 不同（microbe→liquid_microbes、fat→liquid_fat_oil…），mod 的 csv 一律照識別值取 key。
        /// 遊戲以後加的、別的 mod 加的液體不在表裡，寫遊戲的名稱。
        /// </summary>
        internal static readonly string[] LiquidIds =
        {
            "water", "heavy_metal", "organic_waste", "microplastic", "microbe", "chemical_contaminant", "physical_contaminant", "mineral",
            "dream_cap_mush", "dream_cap_extract", "plant_matter", "alcohol", "caffeine", "protein", "fat", "starch", "sugar", "coffee_mush",
            "contraceptive", "zyanide", "nightmare_extract", "nightmare_cap_mush", "chlorine", "synaprest", "fanta", "methylol", "reducing_agent",
            "acid", "base", "stabilizing_agent", "debris", "lipobond_agent", "livestock_steroid", "livestock_immunity", "wine_extract", "nomore",
            "char", "saltpeter", "catalytic_culture", "sulfur", "black_powder",
        };

        /// <summary>識別值 → 在 LiquidIds 的位置（建一次；查的時候不配置）。</summary>
        static readonly Dictionary<string, int> LiquidIndexes = BuildLiquidIndexes();

        static Dictionary<string, int> BuildLiquidIndexes()
        {
            var d = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < LiquidIds.Length; i++) d[LiquidIds[i]] = i;
            return d;
        }

        /// <summary>識別值在短名表的位置；認不得的（別的 mod 的液體、遊戲以後加的）、null 回 −1。大小寫照遊戲，不轉。</summary>
        internal static int LiquidIndex(string id) => id != null && LiquidIndexes.TryGetValue(id, out int i) ? i : -1;

        /// <summary>
        /// 液量那行寫不寫：不顯示不寫；一直顯示一律寫（空的寫 0ml）；空容器除外只在容器不是空的時候寫。
        /// 「空」＝總量 0 µl 以下（每種液體都是 0，遊戲 WaterHelper.IsEmpty）：只剩一點點、四捨五入寫成 0ml 的不是空的，照寫。
        /// </summary>
        internal static bool WritesVolume(WaterVolumeMode mode, int volumeUl) =>
            mode == WaterVolumeMode.Always || mode == WaterVolumeMode.ExceptEmpty && volumeUl > 0;

        /// <summary>濾材那行是誰的：開關的規則兩邊不一樣，由 AddFilter 分開看。</summary>
        enum FilterOwner
        {
            /// <summary>液體容器（水罐這類 FILTER_CONTAINER_TAG 的東西）：沒裝看「顯示「沒濾材」」，有裝看「顯示耐久度」。</summary>
            Container,
            /// <summary>循環水養殖系統：沒裝、有裝都看「顯示耐久度」。</summary>
            Machine,
        }

        /// <summary>
        /// 濾材那一行（f 是 null 時沒有這行）：水罐放在比例、液量上面，循環水養殖系統放在機器裡的水（比例、液量）上面、
        /// 是 ⚠ 的理由時（沒濾材、加總 0）移到原因後面（MachineLines）。
        /// 開關：液體容器沒裝濾材時看「顯示「沒濾材」」（d.NoFilter；拿水罐存液體的人可以單獨關掉，不用連耐久一起關），
        /// 有裝時看「顯示耐久度」；循環水養殖系統沒裝、有裝都照舊看「顯示耐久度」：它的「沒濾材」是今晚出問題的原因（⚠），
        /// 不歸新設定管。
        /// 裝著的濾材全都看不到耐久時也沒有這行（FilterInfo.HasLine）；循環水養殖系統的缸用不到濾材（只養不怕髒水的魚，FilterInfo.NotNeeded）時
        /// 沒裝也沒有這行（不寫「沒濾材」），裝了照「顯示耐久度」寫、一律白字。
        /// </summary>
        static void AddFilter(List<Line> lines, Strings s, FilterInfo f, Display d, FilterOwner owner, bool asReason = false)
        {
            if (f == null || !f.HasLine) return;
            bool on = owner == FilterOwner.Container && f.Count == 0 ? d.NoFilter : d.Durability;
            // ⚠ 的濾材（asReason：循環水養殖系統，水罐）是原因行：熱度接在它下面
            if (on) lines.Add(asReason ? FilterLine(s, f).AsReason() : FilterLine(s, f));
        }

        /// <summary>
        /// 濾材那一行的字與顏色：沒裝（Count 0）→ 橘字「沒濾材」（沒有前綴）；有裝 → 前綴＋耐久的加總（「濾材 400」，Short 濾、
        /// 英文 F／Filter），加總 0 紅字、加總 ≤ 上限加總的 1/4 橘字、其他白字。循環水養殖系統用加總、不看任何一個：第一格一定耗得最快，
        /// 看「任何一個剩 1/4」橘字會常常亮（使用者定的）。只裝一個濾材的水罐就是那一個的耐久，和單獨的濾材那行同一套（1/4 以下橘）。
        /// 加總、上限加總只算耐久看得到的濾材（FilterInfo.AddHidden 的不算）；全都看不到時呼叫端不畫這行（HasLine）。
        /// 這缸用不到濾材（FilterInfo.NotNeeded）時一律白字：加總 0、剩 1/4 以下都不是問題（沒裝時 HasLine 已經擋掉，不會走到「沒濾材」）。
        /// </summary>
        internal static Line FilterLine(Strings s, FilterInfo f)
        {
            if (f.Count == 0) return new Line(s.NoFilter, LineColor.Orange);
            long sum = Math.Max(0, f.Sum);
            var color = f.NotNeeded ? LineColor.White : sum <= 0 ? LineColor.Red : sum * 4 <= f.MaxSum ? LineColor.Orange : LineColor.White;
            return Line.Prefixed(s.Filter, s.Short.Filter, sum.ToString(CultureInfo.InvariantCulture), color);
        }

        /// <summary>
        /// 單獨的電池：由上往下，今晚會充進電時綠字「+4kJ」（開關「顯示今晚會充多少電」，和電量那行各自獨立；0 不顯示）、
        /// 「8kJ」一行（不加前綴、不變色，開關「顯示電池電量」）。今晚那行在電量上面（取代「電那行下面另起一行」：
        /// 充能器裡滿的和沒滿的電池並排時電量對齊）。都沒有時是空的清單。容量 0 的不畫（呼叫端先擋）。
        /// 1.14.0：電量那行照「電量單位」寫 kJ 或「41%」（ChargeText，capacity＝容量；0＝不知道容量，寫 kJ），不加前綴；今晚會充多少照舊寫 kJ。
        /// </summary>
        internal static List<Line> BatteryLines(int energy, Display d, int tonight = 0, int capacity = 0)
        {
            var lines = new List<Line>();
            if (d.BatteryTonightCharge && tonight > 0) lines.Add(new Line(TonightKj(tonight), LineColor.Green));
            if (d.BatteryCharge) lines.Add(new Line(ChargeText(energy, capacity, d.ChargeUnit)));
            return lines;
        }

        /// <summary>
        /// 機器的行，行序：名稱、原因、（水耕機的礦物質）、
        /// （循環水養殖系統的飼料的原因）、（⚠ 的濾材）、（熱度：WithExtras 插在這些原因行下面）、濾材、比例、液量、（循環水養殖系統的飼料那行）、
        /// 剩幾天、（彈藥復裝機的彈藥天數、清洗天數）、（密碼解序器裝的晶片種類）、成品（循環水養殖系統是插槽裡自動屠宰機的成品）、（模組編程器的「充能 3/6」）、今晚的電力收支、電（AddPower；沒有電源時沒有這行）。
        /// 彈藥復裝機今晚只有清洗要做、電又不夠時原因寫兩行：「缺電」在上、裝填缺哪一樣（m.SecondReason）在下，都是原因行（熱度插在它們下面）。
        /// 1.14.0「顯示原因」選最多 2／3 個時原因最多三行（m.Reason、SecondReason、ThirdReason，缺電在最後；MachineLogic.Judge 排好），都是原因行。
        /// 1.8.0 起：收支在電上面（取代〔電, 收支〕：電在最下面，並排的機器電那行才對齊）；機器裡的液體是比例在上、液量在下（同 AddWater），
        /// 不是 ⚠ 的濾材放在比例上面（和水罐同一個順序）。原因、礦物質、飼料的原因、⚠ 的濾材都標成原因（Line.IsReason）。
        /// 水耕機的礦物質不在種子的範圍內時，原因後面（沒有原因時就是名稱後面第一行）一行橘字「礦物質太少／太多」，
        /// 沒有前綴、長短一樣；只跟著「水培礦物質範圍警告」（m.Mineral 在關著時是 Ok），不看其他開關。
        /// 原因排在名稱後面、其他行前面：名稱位置 Top 時名稱被 SplitName 拆到名稱框，原因就是資訊框的第一行；InfoBox 時排在名稱
        /// （含長名稱換行的多行名稱，WithWrappedName 換掉的就是這一行名稱）下面。今晚不會動的理由先看到，不用在一堆數字裡找。
        /// 濾材只有循環水養殖系統有（m.Filters，開關「顯示耐久度」）：平常放在機器裡的水（比例、液量）上面（和水罐同一個順序），它是那箱水的濾水器；
        /// 它是 ⚠ 的理由時（沒濾材、加總 0，MachineLogic.RasFilterWarning，和狀態圖示同一個條件）移到原因後面，
        /// 只剩不到 1/4（橘字、還沒 ⚠）照舊在比例上面。缸用不到濾材（FilterInfo.NotNeeded）時不算 ⚠ 的理由，照舊在比例上面、白字。
        /// 原因橘色、只有一行；電池的電不夠今晚用時電那行紅色（電那行留在原位；沒有電源時沒有那行），沒有別的原因、今晚會跑時原因那行是缺電
        /// （MachineRules 填好 Reason，這裡照樣畫）；
        /// 今晚的電力收支（有容量的電池才有）正的綠字「+4kJ」、負的橘字「-8kJ (10d)」（括號是還撐幾天），
        /// 0 不顯示，電不夠今晚用（電那行紅字）時也不顯示（有收入也不顯示；電量那行關掉時照樣看紅字的判斷）。
        /// 有原因的機器今晚不扣電，收支只會是正的或 0，所以負數的橘字和原因的橘字不會同時出現（缺電時收支整行不顯示）。
        /// 進度寫剩幾天（「剩3天」「3d」，沒有前綴），今晚不會動（StopsTonight）或算不出天數時不寫。成品數 0 不顯示。
        /// 每種各自照開關：名稱、機器裡的液體（再分液量、純度兩個開關）、進度、原因、成品數、電、今晚的電力收支（和電那行各自獨立）。
        /// 全關時是空的清單（沒有標籤）。
        /// </summary>
        internal static List<Line> MachineLines(Strings s, MachineInfo m, Display d)
        {
            var lines = WithName(m.Name, ShowsName(NameKind.Machine, d), null);
            var reason = d.MachineReason ? s.ReasonText(m.Reason) : null;
            if (reason != null) lines.Add(Line.Reason(reason));
            // 彈藥復裝機的第二行原因：缺電下面再寫裝填缺哪一樣，同樣跟著「顯示原因」
            var second = d.MachineReason ? s.ReasonText(m.SecondReason) : null;
            if (second != null) lines.Add(Line.Reason(second));
            // 1.14.0「顯示原因」最多 2／3 個：第二、第三個也是原因行（熱度插在全部原因下面），Judge 照設定填好，這裡照樣畫
            var third = d.MachineReason ? s.ReasonText(m.ThirdReason) : null;
            if (third != null) lines.Add(Line.Reason(third));
            // 水耕機的礦物質：排在原因後面、其他行前面（循環水養殖系統 ⚠ 的濾材那個位置；水耕機沒有濾材，兩個不會同時出現）。
            // 只跟著「水培礦物質範圍警告」（關著時 MachineRules 不讀，Result 是 Ok），「顯示原因」「顯示機器裡的液體」都不管它。
            // 它和原因一樣是今晚的問題（⚠），算原因行：熱度接在它下面（Claude 定的：不把熱度插在原因與礦物質中間）
            var mineral = MineralText(s, m.Mineral.Result);
            if (mineral != null) lines.Add(Line.Reason(mineral));
            // 循環水養殖系統的飼料：今晚吃不到的原因排在機器自己的原因後面（照「顯示飼料」，不看「顯示原因」；FeedRules.ReasonLine 本身是原因行）
            if (m.FeedReason.HasValue) lines.Add(m.FeedReason.Value);
            // ⚠ 的濾材跟著原因往上移；開關照舊是「顯示耐久度」，沒裝時也是（AddFilter 裡看）。
            // 缸用不到濾材時 RasFilterWarning 不成立（FilterInfo.Warning 看 NotNeeded），和狀態圖示同一個來源
            bool filterFirst = MachineLogic.RasFilterWarning(m.Filters);
            if (filterFirst) AddFilter(lines, s, m.Filters, d, FilterOwner.Machine, true);
            // 不是 ⚠ 的濾材放在比例上面（和水罐同一個順序，濾材、比例、液量）
            if (!filterFirst) AddFilter(lines, s, m.Filters, d, FilterOwner.Machine);
            if (d.MachineWater) AddWater(lines, s, m.Water, d);
            // 飼料那行：比例、液量後面，剩幾天、電前面。混養缸兩行：肉在前、飼料在後
            if (m.FeedLine.HasValue) lines.Add(m.FeedLine.Value);
            if (m.FeedLine2.HasValue) lines.Add(m.FeedLine2.Value);
            // 3D 印表機插著的晶片：原因下面、剩幾天上面（印表機沒有水、飼料，前面幾種行不會有）。跟「顯示3D印表機晶片名稱」，
            // 不看「顯示原因」「顯示進度」；沒插晶片、沒選配方的可編程晶片 MachineRules 不填（原因那行已經寫了）
            if (d.ChipNames && !string.IsNullOrEmpty(m.ChipName)) lines.Add(FirearmRules.MachineLine(m.ChipName));
            if (d.MachineProgress && m.HasProgress && !StopsTonight(m))
            {
                var days = DaysLeft(m.ProgressCurrent, m.ProgressTarget, m.ProgressSpeed);
                if (days.HasValue) lines.Add(new Line(s.DaysText(days.Value), s.Short.DaysText(days.Value)));
            }
            // 彈藥復裝機：彈藥天數、清洗天數兩行，在剩幾天的位置、成品上面，跟著「顯示進度」。
            // 剩 1 天也寫；今晚電不夠時兩行都不寫（今晚不會動：缺電寫在原因）。原因（裝填缺哪一樣）不擋清洗那行，所以只看 PowerStopsTonight；
            // 彈藥天數只在裝填做得了時才有（MachineRules 填），不用另外看原因
            if (d.MachineProgress && !PowerStopsTonight(m))
            {
                if (m.AmmoDays > 0) lines.Add(AmmoDaysLine(s, m.AmmoDays));
                if (m.CleaningDays > 0) lines.Add(CleaningLine(s, m.CleaningDays));
            }
            // 渦輪增壓器的還要幾晚、存了幾次：放在剩幾天的位置，跟著「顯示進度」
            if (d.MachineProgress && m.Turbo != null) AddTurbo(lines, s, m);
            // 密碼解序器那行（解序中是會寫哪種門卡，沒在解序時是裝的晶片）：進度下面、收支上面（…原因／進度／指揮／收支／電），白字；跟「顯示密碼解序器晶片種類」，
            // 不看「顯示進度」「顯示原因」。成品數（輸出格的門卡）也在進度與收支之間，晶片種類緊接進度、排在成品上面（Claude 定的）。
            // 沒在解序、晶片格沒有晶片時，或認不得的晶片、門卡，MachineRules 不填（不寫）
            if (d.DesequencerChipType && !string.IsNullOrEmpty(m.DesequencerChip)) lines.Add(new Line(m.DesequencerChip));
            if (d.MachineOutput && m.OutputCount > 0)
                lines.Add(OutputLine(s, m.OutputCount));
            // 循環水養殖系統插槽裡的自動屠宰機的成品數：和其他機器的成品數同一個位置（收支、電上面），同一種字（OutputLine）。
            // 養殖系統自己沒有輸出區，上面那行不會同時出現
            if (d.MachineOutput && m.ButcherOutput > 0) lines.Add(OutputLine(s, m.ButcherOutput));
            // 收支在電上面：電那行貼底，並排的機器、增壓器電那行對齊（收支有條件才出現）
            // 模組編程器的可用次數：「充能 3/6」，和剩幾天、成品數同一層，在收支、電上面（電那行照舊貼底）；跟著「顯示模組編程器」
            if (d.ModuleProgrammer && m.ProgrammerCharges != null) lines.Add(ChargeLine(s, m.ProgrammerCharges));
            AddNet(lines, m, d, s, true);
            if (d.MachinePower) AddPower(lines, m, d, s);
            return lines;
        }

        /// <summary>
        /// 彈藥復裝機的彈藥天數那行：「彈藥2天」「Ammo 2 days」（短「Ammo 2d」），中文、日文長短一樣、不空格。
        /// 整行是一組字（Strings.AmmoDaysText：長的照單複數），沒有可拆的前綴（和剩幾天一樣只換短、不拆兩行）。白字。
        /// 天數到 MachineLogic.AmmoDaysCap（超過 99 天）時寫「99+」。
        /// </summary>
        internal static Line AmmoDaysLine(Strings s, long days) => new Line(s.AmmoDaysText(days), s.Short.AmmoDaysText(days));

        /// <summary>
        /// 彈藥復裝機的清洗天數那行：「清洗3天」「Cleaning 3 days」（短「Clean 3d」），寫法同 AmmoDaysLine（Strings.CleaningDaysText）。
        /// 1.8.x 測試時的「清洗 剩2天」（前綴＋剩幾天的字）由這個取代。
        /// </summary>
        internal static Line CleaningLine(Strings s, long days) => new Line(s.CleaningDaysText(days), s.Short.CleaningDaysText(days));

        /// <summary>
        /// 「充能」那行：模組編程器「充能 3/6」（超科技「充能 8」）、心智重編程器「充能 3」、超科技渦輪增壓器存 2 次以上「充能 2」，
        /// mod 自己的前綴寫法（Strings.Charge，跟著「前綴長短」：長「充能」短「充」、英文 Charge／Chg），放不下時照決定 48 換短、拆兩行。白字。
        /// 取代 1.8.x 用遊戲的字（「可用次數：3/6」「充能：3」）與增壓器的「×2」。
        /// </summary>
        internal static Line ChargeLine(Strings s, string value) => Line.Prefixed(s.Charge, s.Short.Charge, value);

        /// <summary>
        /// 成品數那行：「成品 7」（短「成 7」、英文 Output／Out），白字，前綴照「前綴長短」、放不下時照決定 48 換短、拆兩行。
        /// 和機器的成品數（MachineLines 的 OutputCount）同一種行；自動屠宰機、化學製劑成型機自己身上，與裝了屠宰機的動物籠、循環水養殖系統都用它。
        /// </summary>
        internal static Line OutputLine(Strings s, int count) => Line.Prefixed(s.Output, s.Short.Output, count.ToString(CultureInfo.InvariantCulture));

        /// <summary>
        /// 在本來的行後面接成品數那行：「顯示輸出區的成品數」開著、成品數大於 0 才接（0 個不寫）；body 是 null 時要接才配置清單。
        /// 自動屠宰機、化學製劑成型機自己的資訊框（body 是 null）與動物籠（籠子的行後面、耐久那行前面：耐久由 WithExtras 接在最後）用。
        /// </summary>
        internal static List<Line> WithOutput(List<Line> body, Strings s, int count, Display d)
        {
            if (!d.MachineOutput || count <= 0) return body;
            body ??= new List<Line>(1);
            body.Add(OutputLine(s, count));
            return body;
        }

        /// <summary>
        /// 模組編程器「充能」後面的數值：一般版「次數/上限」（上限 MachineLogic.ModuleProgrammerMaxCharges＝6），超科技版沒有上限、只寫次數。
        /// 0 次照寫。數字用不受語系影響的格式。
        /// </summary>
        internal static string ProgrammerChargeValue(bool hypertech, int charges) => hypertech
            ? charges.ToString(CultureInfo.InvariantCulture)
            : charges.ToString(CultureInfo.InvariantCulture) + "/" + MachineLogic.ModuleProgrammerMaxCharges.ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// 電那一行（開關「顯示機器電量」）。沒有前綴（kJ、信用點圖示本身就認得出是電），長短一樣、不拆：
        /// - 有容量的電池：剩多少「41kJ」。不夠今晚用（Insufficient）紅字：每晚耗電的機器剩 0 就是紅字「0kJ」；每晚耗電 0、不判斷的
        ///   （白天按次用電的機器、儲能滿的高級渦輪增壓器、Deal Maker）剩 0 是白字（紅字只表示今晚缺電）。
        /// - 電流轉換器、有錢可寫（PowerCost 不是 null）：「-6₡」（CostText；每晚耗電的是今晚的電費，白天按次用電的是用一次的價錢「-6/8/14₡」）。
        ///   一律白字：固定要付的錢，不是警告（有錢可寫時本來就有電）。這行打開格式標籤（LineKind.Rich），其他行照舊關著。
        /// - 其他一律不寫：電池槽空、放的不是電源、轉換器今晚沒電或沒有能寫的價錢、超科技能源單元、別的 mod 的容量 0 電源。
        ///   規則：沒有電源時原因那行已經寫缺電、畫 ⚠（Insufficient 照舊算），不必再畫一個「-」；白天按次用電的機器沒電源時點開機器就看得到。
        /// 紅字＝今晚缺電（Insufficient，MachineRules 算好；原因寫缺電、⚠）。1.4.0 第⑦段以前轉換器與超科技電池一律寫「電 外部」，
        /// 第⑧段是「電力 41kJ」「電力 6₡」「電力 -」，決定 189 拿掉前綴與「-」。
        /// 1.14.0「電量單位」選 %：有容量的電池寫「電力 41%」（Line.Prefixed，前綴 Strings.Power 跟著「每行開頭的字」換長短，
        /// 放不下時換短、拆兩行）：不寫前綴的話，和同一框的純度「98.5%」分不出來。紅字的條件不變。選 kJ 時照決定 189 沒有前綴，和 1.13.x 一模一樣。
        /// 錢那行不管單位。s 只有選 % 的電池會用到（電池槽裡的電流轉換器那條路傳 null，SlotConverterLines）。
        /// </summary>
        static void AddPower(List<Line> lines, MachineInfo m, Display d, Strings s)
        {
            if (m.Power == PowerKind.Battery)
            {
                var color = m.Insufficient ? LineColor.Red : LineColor.White;
                if (d.ChargeUnit == BatteryChargeUnit.Percent && m.Capacity > 0 && s != null)
                    lines.Add(Line.Prefixed(s.Power, s.Short.Power, ChargeText(m.Energy, m.Capacity, d.ChargeUnit), color));
                else lines.Add(new Line(Kj(m.Energy), color));
            }
            else if (m.Power == PowerKind.Converter && m.PowerCost != null) lines.Add(Line.Of(CostText(m.PowerCost), LineColor.White, LineKind.Rich));
        }

        /// <summary>
        /// 自製反應爐的行（開關「顯示反應爐」，呼叫端看）：今晚爆炸時最上面一行紅字「今晚爆炸」（像機器的原因）、完好度「完好度 60/100」
        /// （前綴照長短；顏色照遊戲提示框：≤ 25 紅、≤ 50 橘、其他綠，ReactorIntegrityColor）、存的電與上限「120/250kJ」（白字，沒有前綴：
        /// 和機器的電那行一起拿掉，第⑧段是「電力 120/250kJ」）。
        /// 不寫「不供電」（今晚爆炸嚴重多了）。名稱照「其他物品」的規則由呼叫端接在前面。
        /// </summary>
        internal static List<Line> ReactorLines(Strings s, ReactorInfo r)
        {
            var lines = new List<Line>(3);
            // 今晚爆炸像機器的原因，是原因行：熱度接在它下面（Claude 定的）
            if (r.Explodes) lines.Add(Line.Reason(s.ReactorExplodes, LineColor.Red));
            lines.Add(Line.Prefixed(s.Integrity, s.Short.Integrity,
                $"{r.Integrity.ToString(CultureInfo.InvariantCulture)}/{r.MaxIntegrity.ToString(CultureInfo.InvariantCulture)}", ReactorIntegrityColor(r.Integrity)));
            lines.Add(new Line($"{r.Energy.ToString(CultureInfo.InvariantCulture)}/{r.MaxEnergy.ToString(CultureInfo.InvariantCulture)}kJ"));
            return lines;
        }

        /// <summary>完好度的顏色（照遊戲 ReactorHelper.CreateTooltip：≤ 25（POWER_THRESHOLD）紅、≤ 50（WARNING_INTEGRITY）橘、其他綠）。</summary>
        internal static LineColor ReactorIntegrityColor(int integrity) =>
            integrity <= ReactorPowerThreshold ? LineColor.Red : integrity <= ReactorWarningIntegrity ? LineColor.Orange : LineColor.Green;

        /// <summary>遊戲 ReactorHelper.POWER_THRESHOLD、WARNING_INTEGRITY（照抄；遊戲改了要跟著改）。</summary>
        internal const int ReactorPowerThreshold = 25, ReactorWarningIntegrity = 50;

        // ── 渦輪增壓器──

        /// <summary>
        /// 高級、超科技渦輪增壓器的那一行（開關「顯示進度」，呼叫端看），放在剩幾天的位置：
        /// - 還沒就緒、今晚會充（今晚會跑、StopsTonight 不成立：沒有缺電、電池槽不是空的）：還要幾晚「剩2天」／「2天」（TurboDays；現成的剩幾天的字，
        ///   照「前綴長短」）。剩 1＝今晚充好、明天早上就緒。今晚缺電、沒電池、客人的、不在店裡的不寫（和進度一樣）；
        ///   電池撐不到充滿照樣寫（只看今晚，電還撐幾天看收支那行）。
        /// - 就緒：高級不寫（只有 ✓）；超科技存 2 次以上寫「充能 2」（TurboStored，含正在就緒的那次；ChargeLine，和模組編程器、心智重編程器同一個前綴，
        ///   取代「×2」），存 1 次不寫。
        ///   就緒以後不寫下一次還要幾晚（就緒又寫「剩1天」容易誤會成還沒好）。次數是存著的事實，客人的、今晚不會跑的照寫（和遊戲提示框一樣）。
        /// </summary>
        static void AddTurbo(List<Line> lines, Strings s, MachineInfo m)
        {
            var t = m.Turbo;
            if (t.Ready)
            {
                int stored = TurboStored(t);
                if (stored >= 2) lines.Add(ChargeLine(s, stored.ToString(CultureInfo.InvariantCulture)));
                return;
            }
            if (!t.RunsTonight || StopsTonight(m)) return;
            var days = TurboDays(t);
            if (days.HasValue) lines.Add(new Line(s.DaysText(days.Value), s.Short.DaysText(days.Value)));
        }

        /// <summary>
        /// 還要幾晚就緒（照 DaysLeft：差 ÷ 每晚、有餘數進一、最少 1）：高級＝DaysLeft(儲能, 15, 5)（儲能只會是 0、5、10 → 3、2、1 晚）；
        /// 超科技＝DaysLeft(儲能 mod 15, 15, 充能速度)（就緒了是下一次的；速度 ≥ 15 一律 1 晚）。速度 ≤ 0 照遊戲當 5。
        /// </summary>
        internal static long? TurboDays(TurboInfo t)
        {
            int rate = t.Rate > 0 ? t.Rate : MachineLogic.TurboBaseRate;
            int charge = Math.Max(0, t.Charge);
            if (t.Kind == TurboKind.Hypertech) charge %= MachineLogic.TurboPowerTarget;
            return DaysLeft(charge, MachineLogic.TurboPowerTarget, rate);
        }

        /// <summary>超科技存了幾次（照遊戲提示框的「已儲存加速」：儲能 ÷ 15，含正在就緒的那一次）。高級、負數是 0。</summary>
        internal static int TurboStored(TurboInfo t) =>
            t.Kind == TurboKind.Hypertech && t.Charge > 0 ? t.Charge / MachineLogic.TurboPowerTarget : 0;

        /// <summary>
        /// 收支是負的時候寫不寫還撐幾天：高級渦輪增壓器充滿 15 就不再扣電，電撐得到充滿（nights ≥ 還要幾晚）時不寫 (N天)、只寫 -5kJ，
        /// 不然 NightsLeft 照每晚都扣算，會寫出 `-5kJ (50天)` 這種看起來像 50 天後沒電的數字；撐不到充滿時照寫。超科技一直扣、其他機器照舊。
        /// nights＝Rules.NightsLeft 的結果（0＝不寫）。回傳要寫的天數（0＝不寫）。
        /// </summary>
        internal static int TurboNights(TurboInfo t, int nights)
        {
            if (t == null || t.Kind != TurboKind.Advanced || t.Ready || nights <= 0) return nights;
            var days = TurboDays(t);
            return days.HasValue && nights >= days.Value ? 0 : nights;
        }

        // ── 心智重編程器（1.8.0 第 ② 段）──

        /// <summary>
        /// 心智重編程器的資訊框（開關「顯示心智重編程器」，呼叫端看），由上往下〔剩幾天, 充能〕（取代主線照遊戲提示框定的
        /// 〔充能, 剩幾天〕：有條件才出現的行疊在上面，充能那行貼底）：冷卻還沒完（cooldown &gt; 0）時一行剩幾天（和渦輪增壓器一樣用剩幾天的字、
        /// 跟著「前綴長短」：長「剩5天」、短「5天」，白字；剩 1＝明天早上冷卻完），下面是「充能 3」（ChargeLine：mod 的前綴寫法、跟著前綴長短，0 照寫；
        /// 取代遊戲字「充能：3」）。
        /// 冷卻完了不另外寫「就緒」（用得上時只畫 ✓；冷卻完了卻不能用時，靠充能那行看出是充能不夠）。
        /// 天數是它身上存的事實：客人的、不在店裡的照寫。
        /// </summary>
        internal static List<Line> MindLines(Strings s, int charge, int cooldown)
        {
            var lines = new List<Line>(2);
            if (cooldown > 0) lines.Add(new Line(s.DaysText(cooldown), s.Short.DaysText(cooldown)));
            lines.Add(ChargeLine(s, charge.ToString(CultureInfo.InvariantCulture)));
            return lines;
        }

        /// <summary>
        /// 這個特性要不要交給遊戲的 CanApply 問（2026-12-06 審查後改；MindReader.Usable 用）：
        /// 遊戲的視窗（MindReprogrammerHelper.RebuildList）先跳過沒生效、又不是正面的特性，那一列根本沒有按鈕；
        /// CanApply 卻只擋沒生效的負面，沒生效的中性特性（careful_scavenger，0 點）會回 true，剛買來、充能 0 的也打勾。所以先照視窗過濾。
        /// 充能不到點數（遊戲的 GetCost＝cost 的絕對值）的 CanApply 一定是 false，直接跳過、不叫（它讀充能、冷卻都走 GetTagReadonly，會複製 tag）。
        /// 過了這關的最後照舊交給 CanApply（它還看衝突的生效中特性）。active＝StartingPerk.IsPerkActive、positive＝種類是 POSITIVE、charge＝身上的充能。
        /// </summary>
        internal static bool MindPerkWorthAsking(bool active, bool positive, int cost, int charge) =>
            (active || positive) && charge >= Math.Abs(cost);

        // ── 1.6.0 物品頁的新資訊──

        /// <summary>
        /// 藥瓶與種子包還剩幾個：「5/9」（剩幾個／格數，沒有前綴、9 種語言一樣），空的「0/9」紅字（和使用次數剩 0 一樣），其他白字。
        /// 格數 0 以下（讀不到格子）回 null（不畫）。
        /// </summary>
        internal static Line? ItemsLeftLine(int left, int capacity)
        {
            if (capacity <= 0) return null;
            if (left < 0) left = 0;
            return new Line($"{left.ToString(CultureInfo.InvariantCulture)}/{capacity.ToString(CultureInfo.InvariantCulture)}",
                left <= 0 ? LineColor.Red : LineColor.White);
        }

        /// <summary>
        /// 壓塊裡有幾件：「12/20」，寫法和藥瓶的 ItemsLeftLine 一樣（沒有前綴、9 種語言一樣），上限是遊戲的 20。
        /// raw＝COMPACTED_MATERIAL_COUNT_INT 讀到的數，照遊戲 GetCount 夾在 1～20（MachineLogic.CompactedCount），所以一律白字（不會是 0）。
        /// </summary>
        internal static Line CompactedLine(int raw) => ItemsLeftLine(MachineLogic.CompactedCount(raw), MachineLogic.CompactedMax).Value;

        /// <summary>
        /// DNA 資料碟的行：第一行特性名稱（跟著「顯示DNA資料碟的特性」；遊戲提示框的兩色：負面 GameRed、其他 GameGreen，
        /// 比物品寬時照「長名稱換行」換行，Line.Wrapping），第二行沿用使用次數那行「剩餘 3」（跟著「顯示使用次數」；剩 1 也寫）。
        /// traitName 是 null（空白碟、登記裡找不到的特性）時回 null：遊戲當空白碟，不畫（取了名的照舊畫名稱，由呼叫端接）。
        /// 兩個開關都關時是空的清單。
        /// </summary>
        internal static List<Line> DnaLines(Strings s, string traitName, bool negative, int uses, Display d)
        {
            if (string.IsNullOrEmpty(traitName)) return null;
            var lines = new List<Line>(2);
            if (d.DnaTrait) lines.Add(Line.Wrapping(traitName, negative ? LineColor.GameRed : LineColor.GameGreen));
            if (d.UseCount) lines.Add(UsesLine(s, Math.Max(1, uses)));
            return lines;
        }

        /// <summary>使用次數那行「剩餘 3」（ExtraLines 與 DNA 資料碟共用；剩 0 紅字）。</summary>
        static Line UsesLine(Strings s, int left) =>
            Line.Prefixed(s.Uses, s.Short.Uses, left.ToString(CultureInfo.InvariantCulture), left <= 0 ? LineColor.Red : LineColor.White);

        /// <summary>
        /// 螢光莓的那一行：品級 BERRY_CONDITION_INT（2 較小、1 正常、−1 未熟或過熟、−2 發黴），−1 時看 BERRY_VISUAL_VARIANT_INT
        /// （0、1 未熟，2 過熟；和放大鏡看到的圖一樣）。
        /// - Quality：發酵指南的詞（Strings.Berry*：遊戲的 book_wine_p3_s1～s4，「過熟」從 book_wine_p2_body3 抽的）。
        /// - WineScore：釀酒加分 `+2`、`+1`、`0`、`-1`（照遊戲算酒的分數：−2 算 −1、−1 算 0；不用翻譯，負號是 ASCII）。
        /// 顏色兩種寫法一樣：較小綠、正常白、未熟與過熟橘、發黴紅（mod 現有的顏色）。比物品寬時照「長名稱換行」換行。
        /// Off、認不得的品級（遊戲以後加的）回 null（不畫）。
        /// </summary>
        internal static Line? BerryLine(Strings s, int condition, int variant, BerryQualityMode mode)
        {
            if (mode == BerryQualityMode.Off) return null;
            string word, score;
            LineColor color;
            switch (condition)
            {
                case 2: word = s.BerrySmall; score = "+2"; color = LineColor.Green; break;
                case 1: word = s.BerryNormal; score = "+1"; color = LineColor.White; break;
                case -1: word = variant == BerryOverripeVariant ? s.BerryOverripe : s.BerryUnderripe; score = "0"; color = LineColor.Orange; break;
                case -2: word = s.BerryMoldy; score = "-1"; color = LineColor.Red; break;
                default: return null;
            }
            return Line.Wrapping(mode == BerryQualityMode.WineScore ? score : word, color);
        }

        /// <summary>品級 −1 的螢光莓是過熟的那張圖（WineHelper：BERRY_VISUAL_VARIANT_INT 0、1 是兩張未熟的圖，2 是過熟）。</summary>
        internal const int BerryOverripeVariant = 2;

        /// <summary>
        /// 酒瓶的行（設定「顯示酒的價值和等級」三選一，Off 時呼叫端連狀態都不讀，這裡也回 null）：
        /// - 釀好（2）：一行預估價值「175₡」（ValueText；和電流轉換器的錢那行一樣打開格式標籤 LineKind.Rich），白字；0（難以下嚥）「0₡」紅字；
        ///   陰光莓果釀照寫。不寫等級（看瓶身）、陳化天數。讀不到價值（HasValue 是 false）時不寫。價值、價值和等級一樣。
        /// - 發酵中（1）：剩幾天「剩3天」（和進度一樣的字，照「前綴長短」；WineDays）。選「價值和等級」時上面另外一行等級的短詞（WineGradeLine，
        ///   等級開始發酵時就定了，釀好前不會變；釀之前就看得到分數）；選「價值」時只有天數，
        ///   假酒也一樣（「假酒」算等級那一行）。不寫價值。條件照遊戲提示框：有 WINE_SCORE_INT 才寫（都不寫）。
        /// - 空瓶（0）、其他：不畫（回 null）。
        /// </summary>
        internal static List<Line> WineLines(Strings s, WineInfo w, WineValueMode mode)
        {
            if (w == null || mode == WineValueMode.Off) return null;
            if (w.State == WineFinished)
            {
                if (!w.HasValue) return null;
                return new List<Line>(1) { Line.Of(ValueText(w.Value), w.Value <= 0 ? LineColor.Red : LineColor.White, LineKind.Rich) };
            }
            if (w.State != WineFermenting || !w.HasScore) return null;
            long days = WineDays(w.Remaining, w.YeastPower);
            var daysLine = new Line(s.DaysText(days), s.Short.DaysText(days));
            if (!WineShowsGrade(mode)) return new List<Line>(1) { daysLine };
            return new List<Line>(2) { WineGradeLine(s, w.Score, w.Counterfeit), daysLine };
        }

        /// <summary>
        /// 發酵中要寫等級嗎（只有「價值和等級」）。ItemReader.ReadWine 只在這時才讀分數的數字與假酒的 tag。
        /// </summary>
        internal static bool WineShowsGrade(WineValueMode mode) => mode == WineValueMode.ValueAndGrade;

        /// <summary>
        /// 發酵中的酒的等級那行：遊戲等級名稱的短詞（Strings.WineGrades，順序照 WineGradeIndex），顏色照分數那套（WineScoreColor）；
        /// 放了合成酵母的寫「假酒」（Strings.WineFake），用違禁品那行的淺紅 GameRed（釀好就是中級違禁品）。
        /// 假酒一定先看：它發酵中的分數是照瓶裡東西算的、沒有意義（遊戲釀好時才改成 3）。
        /// 一般的行：沒有前綴、長短一樣、不換行（一格寬放不下就伸出去），不是原因，所以不牽動 ChooseForm 讓天數換短，熱度照舊插在最上面。
        /// 資訊框（WineLines，選「價值和等級」時）和「顯示酒的價值和等級」說明的例子（Tips.WineValue）都用這個，兩邊才會一樣。
        /// </summary>
        internal static Line WineGradeLine(Strings s, int score, bool counterfeit) =>
            counterfeit ? new Line(s.WineFake, LineColor.GameRed) : new Line(s.WineGrades[WineGradeIndex(score)], WineScoreColor(score));

        /// <summary>
        /// 分數是第幾個等級（照遊戲 WineHelper.GetWineQualityTier 的邊界）：0 瓊漿玉液（6 以上）、1 臻品窖藏（5）、2 量產酒液（3～4）、3 手工自釀（2）、
        /// 4 粗桶劣釀（1）、5 難以下嚥（0 以下）。Strings.WineGrades 照這個順序。
        /// </summary>
        internal static int WineGradeIndex(int score) =>
            score >= 6 ? 0 : score == 5 ? 1 : score >= 3 ? 2 : score == 2 ? 3 : score == 1 ? 4 : 5;

        /// <summary>
        /// WINE_CONTAINER_STATE：0 還沒開始發酵（另外寫，WinePrepLines）、1 發酵中（寫等級與天數）、2 釀好
        /// （WineHelper.IsFermentingOrFinished、IsFinishedWine）。
        /// </summary>
        internal const int WineNotStarted = 0, WineFermenting = 1, WineFinished = 2;

        /// <summary>按「開始發酵」要的最少水量（ml；遊戲 WineHelper.FERMENTATION_MIN_ML，比瓶子的 750ml 少 1，所以裝滿算夠）。</summary>
        internal const int WineMinMl = 749;

        /// <summary>
        /// 水不夠：照遊戲 TryStartFermentation 的 WaterHelper.GetCurrentCapacityML(瓶子) &lt; 749。那是**所有液體**加起來（不只水）、
        /// µl 整數除 1000（捨去）以後比，所以 748.999ml 還是不夠。
        /// </summary>
        internal static bool WineNoWater(WinePrepInfo p) => p.VolumeUl / 1000 < WineMinMl;

        /// <summary>
        /// 沒有螢光莓：照遊戲 TryStartFermentation：WINE_INGREDIENT_TAG 一個都沒有、又沒有合成酵母才擋。放了合成酵母的不算缺。
        /// </summary>
        internal static bool WineNoBerry(WinePrepInfo p) => p.Berries < 1 && !p.IllegalYeast;

        /// <summary>
        /// 一顆螢光莓對酒的加分（遊戲 StartFermentation：BERRY_CONDITION_INT，負的先 +1）：較小 2→+2、正常 1→+1、未熟與過熟 −1→0、發黴 −2→−1。
        /// 和螢光莓那行的「釀酒加分」同一個規則（BerryLine）；這裡照遊戲的算式，認不得的品級也照算（遊戲就是這樣加）。
        /// </summary>
        internal static int BerryWineScore(int condition) => condition < 0 ? condition + 1 : condition;

        /// <summary>
        /// 水質對酒的加分（遊戲 WineHelper.WATER_QUALITY_SCORE）：純水 1、優質水 1、基礎水 0、幽靈水 −1、鐵鏽水 −2、溝渠水 −3，順序同 WaterPurities。
        /// 低於 3500 遊戲找不到等級時也算最後一級（−3）。
        /// </summary>
        static readonly int[] WineWaterScores = { 1, 1, 0, -1, -2, -3 };

        /// <summary>
        /// 水質的加分（遊戲 GetWaterQualityScore）：用**水**佔全部液體的萬分比（遊戲 WaterHelper.GetWaterPurity：水 × 10000 ÷ 總量，捨去），
        /// 不是主成分的比例（MainLiquidPick.Ratio）：酒精比水多時兩個不一樣。總量 0 時遊戲的純度是 0（照樣是最後一級）。
        /// </summary>
        internal static int WineWaterScore(int waterUl, int totalUl)
        {
            int purity = totalUl <= 0 ? 0 : (int)((long)waterUl * 10000L / totalUl);
            int g = WaterGradeIndex(purity);
            return WineWaterScores[g < 0 ? WineWaterScores.Length - 1 : g];
        }

        /// <summary>
        /// 開始發酵時會得到的分數（照遊戲 StartFermentation 的算式）：瓶子原本的 WINE_SCORE_INT＋每顆螢光莓的加分＋（2 顆以上 +1）
        /// ＋（有任何酵母 +1，放幾個都只加一次）＋水質的加分。合成酵母的酒遊戲最後一律改成 3（FinishCounterfeitWine），不用這個。
        /// </summary>
        internal static int WinePrepScore(WinePrepInfo p) =>
            p.BaseScore + p.BerryScore + (p.Berries >= 2 ? 1 : 0) + (p.Yeast ? 1 : 0) + WineWaterScore(p.WaterUl, p.VolumeUl);

        /// <summary>
        /// 分數的字：`+7`、`0`、`-2`，和螢光莓的「釀酒加分」同一個樣子；數字用 InvariantCulture（負號一律是 ASCII 的 -，不受系統語系影響）。
        /// 資訊框（WinePrepLines）和「顯示釀酒前的狀態」說明的例子（Tips.WinePrep）都用這個，兩邊才會一樣。
        /// </summary>
        internal static string WineScoreText(int score) =>
            score > 0 ? "+" + score.ToString(CultureInfo.InvariantCulture) : score.ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// 分數的顏色（照釀出來的等級 WineHelper.GetWineQualityTier）：+6 以上綠（最高級）、+3～+5 白、+1～+2 橘、0 以下紅。
        /// 發酵中的等級那行（WineGradeLine）也用這個。
        /// </summary>
        internal static LineColor WineScoreColor(int score) =>
            score >= 6 ? LineColor.Green : score >= 3 ? LineColor.White : score >= 1 ? LineColor.Orange : LineColor.Red;

        /// <summary>全空的酒瓶（沒有液體、原料格也沒東西）：不畫（備用的空瓶才不會全部是橘字）。</summary>
        static bool WinePrepEmpty(WinePrepInfo p) => p.VolumeUl <= 0 && !p.HasItems;

        /// <summary>
        /// 這一瓶要寫分數嗎（選「缺料和分數」、不是全空、沒有合成酵母、什麼都不缺）：ItemReader 只在這時才問成分看不看得到，
        /// 沒勾「要求有水質掃描器」的玩家、其他情況都不碰全店快照。
        /// </summary>
        internal static bool WinePrepWritesScore(WinePrepInfo p, WinePrepMode mode) =>
            p != null && mode == WinePrepMode.MissingAndScore && !WinePrepEmpty(p) && !p.IllegalYeast && !WineNoWater(p) && !WineNoBerry(p);

        /// <summary>
        /// 還沒開始發酵的酒瓶的行（開關「顯示釀酒前的狀態」）：
        /// - Off、null、全空（沒液體、原料格也沒東西）：不畫。
        /// - 放了合成酵母：只看水。不夠寫橘字原因「缺水」，夠了寫綠字「可釀」（兩種選項都一樣：釀出來一定是陰光莓果釀，和莓、水質無關）。
        /// - 其他：缺的照遊戲擋下來的條件寫橘字原因行，由上往下「缺水」「缺莓」；缺任何一樣都不寫分數。
        ///   都不缺時「缺料」寫綠字「可釀」，「缺料和分數」寫分數（WineScoreText、WineScoreColor）；成分看不到（ScoreHidden）時改寫「可釀」。
        /// 原因用 Line.ReasonWrapping（熱度、違禁品插在原因下面；從空白換行、一個詞不切開）；「可釀」與分數是一般的行、不換行：
        /// 各語言都只有一個詞，換行會從字母中間切開（波蘭文「Gotow／e」），所以伸出去。不畫狀態圖示。
        /// </summary>
        internal static List<Line> WinePrepLines(Strings s, WinePrepInfo p, WinePrepMode mode)
        {
            if (p == null || mode == WinePrepMode.Off || WinePrepEmpty(p)) return null;
            bool noWater = WineNoWater(p);
            var lines = new List<Line>(2);
            if (p.IllegalYeast)
            {
                lines.Add(noWater ? Line.ReasonWrapping(s.NoWater) : new Line(s.WineReady, LineColor.Green));
                return lines;
            }
            bool noBerry = WineNoBerry(p);
            if (noWater) lines.Add(Line.ReasonWrapping(s.NoWater));
            if (noBerry) lines.Add(Line.ReasonWrapping(s.WineNoBerry));
            if (noWater || noBerry) return lines;
            if (mode == WinePrepMode.MissingAndScore && !p.ScoreHidden)
            {
                int score = WinePrepScore(p);
                lines.Add(new Line(WineScoreText(score), WineScoreColor(score)));
            }
            else lines.Add(new Line(s.WineReady, LineColor.Green));
            return lines;
        }

        /// <summary>
        /// 發酵還要幾天（寫在等級那行下面）：照遊戲提示框 WineHelper.CreateTooltip 的「剩 N 天」：剩下的發酵量 ÷ 酵母的力道（&lt; 1 當 1），有餘數進一。
        /// 遊戲每晚扣一次力道、扣到 ≤ 0 就釀好，所以剩 1＝今晚釀好。剩下的量已經 ≤ 0（照理不會：那晚就釀好了）時算 1 天，和 DaysLeft 一樣。
        /// </summary>
        internal static long WineDays(int remaining, int yeastPower)
        {
            int power = yeastPower < 1 ? 1 : yeastPower;
            return DaysLeft(0, remaining, power) ?? 1;
        }

        /// <summary>
        /// 預估價值的字：數字後面緊接遊戲的信用點圖示（CreditIcon），「175₡」。資訊框（WineLines）和「顯示酒的價值和等級」說明的例子（Tips.WineValue）
        /// 都用這個，兩邊才會一樣。負數（照理不會）照寫。
        /// </summary>
        internal static string ValueText(long value) => value.ToString(CultureInfo.InvariantCulture) + CreditIcon;

        /// <summary>礦物質那行的字：太少、太多；範圍內（或沒讀）回 null（不畫那行）。</summary>
        internal static string MineralText(Strings s, MineralLevel level) => level switch
        {
            MineralLevel.Low => s.MineralLow,
            MineralLevel.High => s.MineralHigh,
            _ => null,
        };

        /// <summary>
        /// 除錯 log 前 20 個物品裡，水耕機後面接的礦物質：「｜礦物質 120（範圍 50～250，萬分比）太少」；
        /// 填心果、水蘆葦寫「（填心果、水蘆葦不提醒）」。沒讀（設定關著、沒種子、沒水、不是水耕機）是空字串。
        /// </summary>
        internal static string MineralNote(MineralCheck c)
        {
            if (!c.Measured) return "";
            string result = c.Exempt ? "（填心果、水蘆葦不提醒）" : c.Result == MineralLevel.Low ? "太少" : c.Result == MineralLevel.High ? "太多" : "範圍內";
            return $"｜礦物質 {c.Ratio}（範圍 {c.Min}～{c.Max}，萬分比）{result}";
        }

        /// <summary>
        /// 充能器的資訊框：每顆電池一行「250kJ」（Kj：白字、沒有前綴，Kind 是 RechargerBattery，放不下時 LabelRenderer 改成兩顆一行，
        /// PairRechargerRows），順序照 energies（ItemReader 照 childItems 的順序讀，和充能器表面畫的電池一樣），最多 RechargerMax 顆。
        /// 跟著「顯示電池電量」（d.BatteryCharge），不另開設定；關掉、或沒有電池（空的充能器）時回 null（取了名就只有名稱）。
        /// 不寫今晚會充多少、不畫狀態圖示。
        /// 1.14.0：每顆照「電量單位」寫 kJ 或「41%」（ChargeText，不加前綴）；capacities 是每顆的容量，順序同 energies
        /// （ItemReader.RechargerEnergies 一起讀；null 或比 energies 短時那顆當作不知道容量，寫 kJ）。
        /// </summary>
        internal static List<Line> RechargerLines(IReadOnlyList<int> energies, Display d, IReadOnlyList<int> capacities = null)
        {
            if (!d.BatteryCharge || energies == null || energies.Count == 0) return null;
            int n = Math.Min(energies.Count, RechargerMax);
            var lines = new List<Line>(n);
            for (int i = 0; i < n; i++)
            {
                int capacity = capacities != null && i < capacities.Count ? capacities[i] : 0;
                lines.Add(Line.Of(ChargeText(energies[i], capacity, d.ChargeUnit), LineColor.White, LineKind.RechargerBattery));
            }
            return lines;
        }

        /// <summary>
        /// 機器今晚的電力收支那一行（1.8.0 起放在電那行上面）：開關「顯示今晚的電力收支」、有容量的電池、不是 0、電那行不是紅字時，
        /// 正的綠字「+4kJ」、負的橘字「-8kJ」。機器的標籤（MachineLines）與它電池槽裡那顆電池的標籤（SlotBatteryLines）共用，同一個數字。
        /// withDays（只有機器的資訊框）：負的後面接還撐幾天「-8kJ (10d)」（NetWithNights）；電池槽那顆電池只有一格寬，只寫收支（s 可以是 null）。
        /// 天數跟著收支那行的開關，不另開。整行還是沒有前綴、長短一樣的行，不觸發 ChooseForm 的換短、拆兩行。
        /// </summary>
        static void AddNet(List<Line> lines, MachineInfo m, Display d, Strings s, bool withDays)
        {
            if (!d.MachineTonightNet || m.Power != PowerKind.Battery || m.TonightNet == 0 || m.Insufficient) return;
            if (m.TonightNet > 0) lines.Add(new Line(NetKj(m.TonightNet), LineColor.Green));
            else lines.Add(new Line(withDays && s != null && m.NightsLeft > 0 ? NetWithNights(s, m.TonightNet, m.NightsLeft) : NetKj(m.TonightNet), LineColor.Orange));
        }

        /// <summary>
        /// 負的收支接著寫還撐幾天：NetKj＋半形空白＋「(」＋剩幾天的短字（info_days_short，8 種語言用現成的字，Strings.NightsText）＋「)」，
        /// 例如「-8kJ (10d)」「-8kJ (10天)」；超過 99 晚（NightsCap）寫「99+」：「-8kJ (99+d)」。
        /// </summary>
        internal static string NetWithNights(Strings s, int net, int nights) => $"{NetKj(net)} ({s.NightsText(nights)})";

        /// <summary>
        /// 機器電池槽裡的電池（機器視窗打開時）：電量那行照 Batteries 段（同 BatteryLines），今晚那行改成那台機器的收支
        /// （AddNet，照 Machines 段的開關），不寫單獨的電池的「今晚會充多少」，免得和機器標籤的數字對不上。都沒有時是空的清單。
        /// 由上往下〔收支, 電量〕（和單獨的電池、機器同一個順序，電量貼底）。
        /// 負的收支不寫還撐幾天：電池只有一格寬，「-8kJ (10d)」會伸出去蓋到旁邊；天數看機器的資訊框。
        /// 1.14.0：電量那行照「電量單位」寫 kJ 或「41%」（ChargeText；capacity＝這顆的容量，0＝不知道、寫 kJ），
        /// 不加前綴（前綴只加在機器的資訊框）；收支照舊寫 kJ。
        /// </summary>
        internal static List<Line> SlotBatteryLines(int energy, Display d, MachineInfo machine, int capacity = 0)
        {
            var lines = new List<Line>();
            AddNet(lines, machine, d, null, false);
            if (d.BatteryCharge) lines.Add(new Line(ChargeText(energy, capacity, d.ChargeUnit)));
            return lines;
        }

        /// <summary>
        /// 機器電池槽裡的電流轉換器（機器視窗打開時）：和那台機器資訊框的電那行一模一樣（同一個 AddPower、同一個 PowerCost，
        /// 數字、小數與捨去，白天按次用電的照寫「-6/8/14₡」，一格寬放不下就伸出去、不換行）。
        /// 跟著「顯示電量」（d.MachinePower）；電池槽裡不是轉換器、機器那行不寫（轉換器關著、服務今晚不啟用、停電、沒有能寫的價錢，
        /// PowerCost 是 null）時也不寫，回 null。機器本身有資訊框時兩處都寫。
        /// </summary>
        internal static List<Line> SlotConverterLines(Display d, MachineInfo machine)
        {
            if (!d.MachinePower || machine == null || machine.Power != PowerKind.Converter) return null;
            var lines = new List<Line>(1);
            // 只走電流轉換器那一支（上面擋掉其他電源），用不到前綴的字
            AddPower(lines, machine, d, null);
            return lines.Count > 0 ? lines : null;
        }

        /// <summary>
        /// 金屬錠純度的遊戲常數（IngotPurityHelper.ingotPurities 的 key），順序同 Strings.IngotPurities（完美、極高、高、中等、低、極低）。
        /// </summary>
        internal static readonly string[] IngotPurityConstants =
        {
            "INGOT_PURITY_PERFECT", "INGOT_PURITY_VERY_HIGH", "INGOT_PURITY_HIGH", "INGOT_PURITY_FAIR", "INGOT_PURITY_LOW", "INGOT_PURITY_VERY_LOW",
        };

        /// <summary>
        /// 耐久度、金屬錠純度在遊戲提示框看得到嗎：「[標籤]」那行在拆穿過（exposed）或特徵不是 public hidden 時顯示
        /// （LabelerHelper.CreateLabeledItemTooltip），「[已檢測]」那行在檢測過（discovered）時顯示。都沒有就不顯示。
        /// 現在的遊戲耐久度與純度的特徵都不是 public hidden，畫面上不會差；是給遊戲以後改了時用的。
        /// </summary>
        internal static bool FeatureVisible(bool exposed, bool discovered, bool publicHidden) => exposed || discovered || !publicHidden;

        /// <summary>
        /// 耐久度、金屬錠純度顯示真值還是物品標示的值：照提示框，「[標籤]」那行（LabelerHelper.HandleLine →
        /// ItemFeature.GetBaseCurrentDisplay）拆穿過才換真值；檢測過時提示框另外有一行「[已檢測]」的真值
        /// （IngotPurityHelper.CreateIngotTooltip、DurabilityHelper.CreateIngotTooltip）；標示和真的一樣（match）時兩個相同。
        /// 其他情況顯示標示的值，不白給遊戲藏起來的真值。現在的遊戲不會把兩個值設成不同（看得到的程式裡沒有），
        /// 這是給遊戲以後開始用假值時用的。
        /// </summary>
        internal static bool FeatureShowsReal(bool exposed, bool discovered, bool match) => exposed || discovered || match;

        /// <summary>純度常數 → 第幾級（IngotPurityConstants 的位置）；null 或認不得的（遊戲以後加的等級）回 -1，不顯示。</summary>
        internal static int IngotPurityIndex(string constant) => constant == null ? -1 : Array.IndexOf(IngotPurityConstants, constant);

        /// <summary>
        /// 任何物品都有可能的行，行序：熱度、違禁品、耐久度、金屬錠純度、藥品純度、使用次數。
        /// 熱度排第一（取代「熱度永遠是最後一行」）：WithExtras 把它移到資訊框最上面（名稱與原因行下面），違禁品接在熱度下面
        /// （1.12.0，原因行 → 熱度 → 違禁品 → 其他），其他照舊接在本來的行後面。
        /// - 熱度 `熱度 45%`：一律紅字（mod 的紅 (255,110,100)）；貼著今晚會運作的再包裝機時後面接綠字 `-16`（HeatLine）。
        /// - 違禁品 `違禁 高`（ContrabandLine）：遊戲提示框的淺紅、四級一樣。
        /// - 耐久度 `耐久 320`：只寫剩多少，剩 1/4 以下（值 × 4 ≤ 上限）橘字；上限 0 以下不顯示。
        /// - 金屬錠純度：遊戲的等級名稱（`高純度`；西文只寫等級 `High`），不加前綴、白字；認不得的常數不顯示。
        /// - 藥品純度 `88%`：整數、無條件捨去（DrugPurityText），不加前綴、白字、不照等級上色。
        /// - 使用次數 `剩餘 3`：只寫剩幾次；剩 0 次紅字。不顯示幾天後補。
        /// 每種各自照開關；x 是 null 或全關時是空的清單。
        /// </summary>
        internal static List<Line> ExtraLines(Strings s, ItemExtras x, Display d)
        {
            var lines = new List<Line>();
            if (x == null) return lines;
            AddTopExtras(lines, lines.Count, s, x, d);
            AddRestExtras(lines, s, x, d);
            return lines;
        }

        /// <summary>
        /// ExtraLines 放在上面的那幾行（熱度、違禁品，照這個順序）插到 lines 的 at；回傳插了幾行。WithExtras 直接插進本來的行（不另外建 ExtraLines 的清單）。
        /// </summary>
        static int AddTopExtras(List<Line> lines, int at, Strings s, ItemExtras x, Display d)
        {
            int n = 0;
            if (HasHeat(x, d)) lines.Insert(at + n++, HeatLine(s, x.Heat, x.HeatDrop));
            if (HasContraband(x, d)) lines.Insert(at + n++, ContrabandLine(s, x.Contraband).Value);
            return n;
        }

        /// <summary>ExtraLines 接在最後的那幾行（耐久度、金屬錠純度、藥品純度、使用次數）加到 lines 的最後。</summary>
        static void AddRestExtras(List<Line> lines, Strings s, ItemExtras x, Display d)
        {
            if (d.Durability && x.HasDurability && x.DurabilityMax > 0)
            {
                bool low = (long)x.Durability * 4 <= x.DurabilityMax;
                lines.Add(Line.Prefixed(s.Durability, s.Short.Durability, x.Durability.ToString(CultureInfo.InvariantCulture), low ? LineColor.Orange : LineColor.White));
            }
            int purity = d.IngotPurity ? IngotPurityIndex(x.IngotPurity) : -1;
            if (purity >= 0) lines.Add(new Line(s.IngotPurities[purity]));
            // 藥品純度：金屬錠純度後面、使用次數前面，白字、沒有前綴、不照等級上色
            var drug = d.DrugPurity && x.HasDrugPurity ? DrugPurityText(x.DrugPurity) : null;
            if (drug != null) lines.Add(new Line(drug));
            if (d.UseCount && x.HasUses) lines.Add(UsesLine(s, x.UsesLeft));
        }

        /// <summary>
        /// 熱度那行：紅字「熱度 60%」（前綴照長短）。貼著今晚會運作的再包裝機時（drop &gt; 0）後面接綠字「-16」：
        /// 和今晚收支的 +kJ 同一個綠（LineColor.Green，(170,235,170)）。一行兩種顏色的寫法照魚的行（FishRules.Colored）：整行的顏色是紅（前綴、熱度跟著它），
        /// 只有「-16」包 &lt;color&gt;，這行打開格式標籤（LineKind.Rich；Line.Prefixed 的 Rich 拆兩行時兩行都帶著，前綴那行沒有標籤）。
        /// 內容全是 mod 組的數字，沒有玩家打的字，打開格式標籤不會被改到排版（只管玩家取的名稱）。沒有綠字時和以前一樣是一般的行。
        /// 降多少夾在現在的熱度以下（HeatDropShown）：遊戲降到 0 就不再是贓物（StolenHelper.ReduceHeat）。
        /// 有綠字時數值分兩段（Line.PrefixedWithTail）：一格寬的物品拆兩行以後「100% -32」還放不下時，綠字再拆一行（「熱」「100%」「-32」）。
        /// </summary>
        internal static Line HeatLine(Strings s, int heat, int drop)
        {
            string value = heat.ToString(CultureInfo.InvariantCulture) + "%";
            int shown = HeatDropShown(heat, drop);
            if (shown <= 0) return Line.Prefixed(s.Heat, s.Short.Heat, value, LineColor.Red);
            return Line.PrefixedWithTail(s.Heat, s.Short.Heat, value, FishRules.Colored("-" + shown.ToString(CultureInfo.InvariantCulture), LineColor.Green),
                LineColor.Red);
        }

        /// <summary>
        /// 綠字寫多少：好幾台再包裝機加起來的（StoreScan 算好的 drop），夾在現在的熱度以下（遊戲 StolenHelper.ReduceHeat 的 Mathf.Min(熱度, 降的量)）。
        /// 熱度 0 以下或 drop 0 以下時 0（不寫）。只算再包裝機，不含每晚的自然降溫（沒選 B）。
        /// </summary>
        internal static int HeatDropShown(int heat, int drop) => heat <= 0 || drop <= 0 ? 0 : Math.Min(heat, drop);

        /// <summary>這個物品要寫熱度嗎（開關「顯示贓物熱度」、有 STOLEN_TAG）：ExtraLines 的第一行就是它。</summary>
        static bool HasHeat(ItemExtras x, Display d) => d.StolenHeat && x.Stolen;

        /// <summary>這個物品要寫違禁品那行嗎：等級照「顯示違禁品等級」寫得出來（ContrabandShown）。有的話它是 ExtraLines 熱度後面那一行。</summary>
        static bool HasContraband(ItemExtras x, Display d) => ContrabandShown(x.Contraband, d.Contraband);

        /// <summary>
        /// 遊戲的違禁品等級（ContrabandHelper 的 CONTRABAND_LEVEL_LOW／_MID／_HIGH／_CRITICAL；存在物品的字串 tag CONTRABAND_LEVEL），
        /// 第 i 個是等級 i + 1，順序就是 Strings.ContrabandLevels 的順序。CONTRABAND_LEVEL_NONE（許可證拿掉違禁品狀態時遊戲寫的）不在裡面。
        /// </summary>
        internal static readonly string[] ContrabandLevelIds =
        {
            "CONTRABAND_LEVEL_LOW", "CONTRABAND_LEVEL_MID", "CONTRABAND_LEVEL_HIGH", "CONTRABAND_LEVEL_CRITICAL",
        };

        /// <summary>
        /// CONTRABAND_LEVEL 的字串 → 等級 1～4；NONE、空的、認不得的（別的 mod、遊戲以後加的）回 0（不寫）。比對分大小寫
        /// （遊戲提示框 CreateContrabandItemTooltip 用 Equals 比，也分）。不配置。
        /// </summary>
        internal static int ContrabandLevelOf(string level) => level == null ? 0 : Array.IndexOf(ContrabandLevelIds, level) + 1;

        /// <summary>
        /// 「顯示違禁品等級」照設定寫不寫這一級：Off 都不寫；All 四級都寫；MidAndUp 不寫低（1）；HighAndUp 只寫高（3）與極高（4）。
        /// level 不是 1～4 時不寫。
        /// </summary>
        internal static bool ContrabandShown(int level, ContrabandMode mode)
        {
            if (level < 1 || level > ContrabandLevelIds.Length) return false;
            return mode switch
            {
                ContrabandMode.All => true,
                ContrabandMode.MidAndUp => level >= 2,
                ContrabandMode.HighAndUp => level >= 3,
                _ => false,
            };
        }

        /// <summary>
        /// 違禁品那行：「前綴 等級」（和 Line.Prefixed 同一種行：前綴跟著「每行開頭的字」，長「違禁 高」「Contra High」、短「禁 高」「C High」；
        /// 一格寬放不下時換短、拆成「前綴」「等級」兩行，和熱度一樣）。遊戲提示框的淺紅（LineColor.GameRed (192,125,125)＝
        /// RenderHandler.ColorPalette.LightRed，四級一樣）。level 不是 1～4 回 null。設定的說明（Tips.ContrabandLevel）用同一個組法。
        /// 整行的字（四級 × 長短）是 Strings 換語言時組好的（Strings.ContrabandText），這裡只拿現成的字建 Line，不組字串
        /// （第二段審查後改：違禁品很多，每 0.25 秒每件都插值兩個字串不值得）。
        /// </summary>
        internal static Line? ContrabandLine(Strings s, int level)
        {
            if (level < 1 || level > s.ContrabandLevels.Length) return null;
            var sh = s.Short;
            return Line.PrefixedText(s.ContrabandText(level), sh.ContrabandText(level), sh.Contraband, s.ContrabandLevels[level - 1], LineColor.GameRed);
        }

        /// <summary>
        /// 熱度插在哪一行前面：開頭連著的名稱行（名稱位置是「資訊框」時名稱照舊是第一行）與原因行（Line.IsReason：機器的原因、
        /// 礦物質、飼料吃不到、循環水養殖系統 ⚠ 的濾材、動物籠的耐久低、反應爐的今晚爆炸）之後。沒有這些時是 0（資訊框最上面）。
        /// </summary>
        internal static int HeatIndex(IReadOnlyList<Line> lines)
        {
            int i = 0;
            while (i < lines.Count && (lines[i].IsName || lines[i].IsReason)) i++;
            return i;
        }

        /// <summary>
        /// 本來的行（名稱、機器／水容器／電池的行；null＝不是那幾種物品）接上 ExtraLines：熱度插在名稱與原因行下面（HeatIndex，
        /// 熱度每晚降、到 0 才拿掉，放最上面時並排的同一種物品用來認的那行才對齊；客人賣的隨機模組都是贓物），違禁品緊接在熱度下面
        /// （1.12.0，沒有熱度時就在熱度的位置），其他接在最後。
        /// 兩邊都沒有時照樣回 body（null 或空的清單，Runner 都不畫）。
        /// </summary>
        internal static List<Line> WithExtras(List<Line> body, Strings s, ItemExtras x, Display d)
        {
            if (x == null) return body; // 大部分的物品：不另外配置清單（每 0.25 秒對畫面上每個物品叫一次）
            if (body == null)
            {
                // 沒有本來的行（只有熱度、違禁品這些）：這份清單就是資訊框的行，一定要配置（和以前只有熱度的物品一樣）；一行都沒有時照舊回 body（null）
                var extra = ExtraLines(s, x, d);
                return extra.Count == 0 ? body : extra;
            }
            // 有本來的行：直接插進去（第二段審查後改：不另外建 ExtraLines 的清單）。放在上面的幾行（熱度、違禁品）插到名稱與原因行下面，其他接在最後
            if (HasHeat(x, d) || HasContraband(x, d)) AddTopExtras(body, HeatIndex(body), s, x, d);
            AddRestExtras(body, s, x, d);
            return body;
        }
    }

    /// <summary>
    /// 這一幀該不該顯示標籤：不碰 Unity 的狀態機，Runner 每幀從 Input 讀鍵、餵進來（離線測試直接餵）。
    /// - Hold：按著（held）而且沒被擋就顯示，放開就消失。開關狀態一律關（之後切成 Toggle 不會一開始就是開的）。
    /// - Toggle：按下（down，Input.GetKeyDown）的那一幀切換開關；被擋時按下不切換。開著時被擋就暫時不畫，擋的東西結束後自己再出現
    ///   （開關不變）。換場景（Reset）就關：讀檔、回主選單後要再按一次。打烊出門、回店不換場景（MapUIManager.OnGoingOutside／
    ///   OnReturning 在同一個場景裡換畫面），照樣開著：拾荒場的戰利品最用得上，和 Hold 在外面也畫得出來一致（2026-11-08 使用者定）。
    /// - 沒綁鍵（bound 是 false）：一律不顯示，開關也關掉。
    /// 「被擋」是在選項擷取按鍵（KeyBindHelper.SuppressHotkeys）、打字、過場，由 Runner 判斷；只在要用到時才問（blocked 是函式）：
    /// Hold 沒按著、Toggle 關著又沒按下時不問，沒在顯示時每幀什麼都不做（打字的判斷要 GetComponent）。
    /// </summary>
    sealed class KeySwitch
    {
        bool _on;

        /// <summary>Toggle 的開關狀態（離線測試看；Hold 時一律 false）。</summary>
        internal bool On => _on;

        internal bool Step(KeyMode mode, bool bound, bool down, bool held, Func<bool> blocked)
        {
            if (!bound)
            {
                _on = false;
                return false;
            }
            if (mode != KeyMode.Toggle)
            {
                _on = false;
                return held && !blocked();
            }
            if (!down && !_on) return false;
            bool isBlocked = blocked();
            if (down && !isBlocked) _on = !_on;
            return _on && !isBlocked;
        }

        /// <summary>換場景：Toggle 的開關關掉。</summary>
        internal void Reset() => _on = false;
    }
}
