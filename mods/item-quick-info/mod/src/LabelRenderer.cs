using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 畫標籤的樣式（每輪重算時從設定讀）：資訊行與名稱的字級、這一輪名稱畫在哪（Runner 照顯示狀態
    /// 從兩個名稱位置設定換成 NamePlace，Rules.NamePlaceOf）、長名稱換行、字型、框的黑底的 alpha（資訊框不透明度）、
    /// 這一輪是不是完整資訊（名稱放不進圖示左邊時，只有完整資訊才在左邊那段重新換行）、文字粗細。
    /// </summary>
    readonly struct LabelStyle
    {
        public readonly float InfoSize, NameSize;
        public readonly NamePlace Place;
        public readonly bool WrapNames;
        public readonly TMP_FontAsset Font;
        /// <summary>資訊框與名稱框黑底的 alpha（Rules.OpacityAlpha(資訊框不透明度)）；0＝不畫底。</summary>
        public readonly byte BackAlpha;
        /// <summary>按鍵叫出的完整資訊（Runner.Recompute）；常駐只畫名稱（RecomputeNames）是 false。</summary>
        public readonly bool FullInfo;
        /// <summary>文字粗細：資訊行與名稱都照它（TextRules.Thickness）。</summary>
        public readonly TextWeight Weight;
        /// <summary>
        /// 這一輪資訊框貼哪個角（1.14.0，決定 769、770；Rules.InfoCornerOf：完整資訊照「資訊框位置」，只畫名稱時照「名稱位置（資訊框未顯示時）」自己的角）。
        /// </summary>
        public readonly InfoBoxPosition InfoCorner;

        public LabelStyle(float infoSize, float nameSize, NamePlace place, bool wrapNames, TMP_FontAsset font, byte backAlpha, bool fullInfo, TextWeight weight,
            InfoBoxPosition infoCorner = InfoBoxPosition.BottomLeft)
        {
            InfoCorner = infoCorner;
            InfoSize = infoSize;
            NameSize = nameSize;
            Place = place;
            WrapNames = wrapNames;
            Font = font;
            BackAlpha = backAlpha;
            FullInfo = fullInfo;
            Weight = weight;
        }
    }

    /// <summary>
    /// 把標籤畫在物品身上。
    ///
    /// 層次：標籤要蓋住同一區所有物品（伸出去的部分不被旁邊的物品蓋住）、仍在別的視窗底下、在捲動區裡跟物品一樣被裁掉。
    /// 遊戲的畫面是一串 TreeNodeRender（每個節點都有一個 RectMask2D，平常關著）：物品掛在儲存區的 inner 底下，
    /// 格子儲存區（GameGridInventory）的 inner 開著遮罩（往外多留一格），整個視窗是 windowRoot 底下的一個節點（關閉時整個停用）。
    /// 所以從物品往上找「最近一個開著遮罩的節點」，沒有就用它所在視窗的根節點（TreeNodeRender.window 不是 null 的那個），
    /// 在那裡建一個我們自己的圖層，標籤都放在圖層裡。圖層的順序放在「裝這些物品的那個子節點」（物品本身，或視窗根節點底下裝內容的節點）
    /// 的正後面：在物品之上，在視窗後面的其他裝飾與別的 mod 的物件（視窗分頁的分頁條、一鍵關窗的鎖頭，它們會 SetAsLastSibling）之下；
    /// 只有順序不對時才移，不和別人搶最後一個（第一版每次都 SetAsLastSibling，和那兩個 mod 輪流搶，審查發現）。
    /// 這樣標籤和物品在同一個遮罩下（一起被裁）、畫在同一區物品的後面（蓋住它們）、跟著視窗的前後順序（別的視窗蓋得住）。
    /// 除了加我們自己的圖層，不改遊戲物件的父子關係或順序；不用 Canvas.overrideSorting（會蓋到別的視窗上面）。
    ///
    /// 圖層掛 CanvasGroup（不擋射線、不能互動）：不影響提示框、點擊、拖曳；LayoutElement.ignoreLayout 免得被版面配置排進去。
    /// 一個物品最多兩個框：資訊框貼在物品外框（ItemRect：rotator 的外接矩形）的左下角往上、往右長（1.14.0「資訊框位置」選左上角時貼左上角往下長）；
    /// 名稱畫在 Top 時名稱另外一個框，上緣貼物品外框的上緣、水平置中往下長（疊到右上角的狀態圖示時閃開，Rules.DodgeIcons；
    /// 完整資訊、有資訊框時放不進圖示左邊就在左邊那段重新換行，名稱被移動過又和資訊框疊到時資訊框在上）；
    /// Center（只畫名稱時）時名稱框的中心對齊物品的中心；Bottom（1.14.0）時名稱框的下緣中點對齊物品下緣的中點、往上長，
    /// 疊到右下角的狀態圖示時照 Top 上下顛倒閃開（同一個 Rules.DodgeIcons）；
    /// InfoBox（顯示時選 InfoBox、未顯示時選 BottomLeft、TopLeft）時名稱是資訊框的第一行。名稱框的 pivot 跟著每一輪的位置換（同一個框會在 Top、Center、Bottom 之間換）。
    /// 長名稱換行開著時名稱比物品寬就斷成幾行（Rules.WrapName），框照 pivot 長：Top 往下、Center 上下各一半、資訊框往上。
    /// 都換算到圖層的座標，超出物品也沒關係。
    /// 物件用池子重複用；不畫時（放開鍵、Toggle 關掉、被擋；總是顯示名稱開著時這些情形照樣畫名稱、圖層不藏，只有過場時才不畫）整個圖層藏起來；
    /// 圖層跟著遊戲的節點銷毀（場景卸載時 Reset 清參照）。
    /// 圖層新建時排在最後，第一次 End 時再移到物品的子節點後面。
    ///
    /// 藏起來用透明度、不停用：資訊框、名稱框、狀態圖示組、圖層各掛一個 CanvasGroup 專門管藏與顯示（Conceal 設 0、Reveal 設回 1），
    /// 自己記「顯示中」（Shown），不看 activeSelf。停用（SetActive(false)）的話，TMP 停用時清掉網格、再打開要整個重新排字重建，
    /// 停用時 TMP_UpdateManager 的 List.Remove 是 O(N)，框又算在遊戲儲存區的 RectMask2D 底下、開關都讓遮罩下一幀重設全部的裁切
    /// （第一輪量到最重的店按下 Tab 那一幀約 60 ms，一半是打開 50 個框、一半是 Unity 在同一幀重建）。
    /// 這個透明度和設定的「資訊框不透明度」「狀態圖示不透明度」（Image 顏色的 alpha，SetBack、TintIcons）各管各的、相乘。
    /// 停用只留給很久不畫的時候：換場景照舊銷毀圖層（Reset），mod 停用時也銷毀（ItemQuickInfoMod.OnDisable）。
    /// 框一直開著，我們建的 TMP 都設 isTextObjectScaleStatic（不然每個 TMP 每幀在 TMP_UpdateManager 讀一次 lossyScale），
    /// 縮放改變（改解析度、視窗停靠到黑邊）由 UpdatePositions 每幀每個圖層比一次 lossyScale，變了才讓那個圖層的字重新算（CheckScale）。
    /// 量測版的對照組：「停用」改用 SetActive 藏（＝1.6.0 的藏法）、「照樣檢查」透明度藏但我們的遮罩不跳過也不拿出名單，
    /// 藏法由 Runner 照 Perf 交給 SetHideMode。
    ///
    /// 每個圖層掛我們自己的遮罩（LabelClipMask）：圖層藏著時跳過每幀的裁切檢查；常駐時圖層開著，藏著的框與圖示組另外從遮罩的名單拿掉
    /// （ConcealUi → Unclip）、顯示時加回來（RevealUi → Reclip）；Unity 自己加回去之後（遮罩換代）由 End 重新拿出來（Resweep）。
    /// 量字的 TMP 不算在遮罩底下（maskable 關掉）。
    ///
    /// 狀態圖示（1.4.0）：同一個圖層裡另一個子物件 ItemQuickInfo_Icons 底下，排在所有標籤（名稱框、資訊框）後面
    /// （疊到時圖示在上面；End 時確認它是圖層的最後一個子物件）。一個物品一組（IconGroup）：框（StatusIconBackground，不透明度 0 時不畫框）＋兩個圖示，
    /// 物件池、每幀擺位置、內容沒變不重設，和標籤同一套。像素與框的貼圖在 IconArt（不碰 Unity），這裡建一次 Sprite、所有圖層共用。
    /// 框的顏色（黑底、圖示底色與不透明度）和排版分開套（SetBack、TintIcons）：每輪只比一兩個值，拖滑桿時下一輪就換、不重排。
    ///
    /// 小的字也要清楚（算法與原因在 TextRules）：框的左下角（Place）、內距、行高、框寬、每一行的基線（SetRows）都落在整數像素，
    /// 字用收銳、照「文字粗細」加粗過的材質（TextMaterials）。排好的內容看縮放與粗細，兩個都在快取的比對裡（Key、FillSingleName），
    /// 改解析度、改設定後下一輪重算就重排。
    ///
    /// 效能量測（perf 標記時按下那一次重算）：Begin 給了 PutDetail 時，真的顯示、藏起來的（顯示、收尾的藏起來）、過了快取比對的排版（重排）、
    /// 快取比對就回去的（沿用）、新建的物件、Put 與 PutIcons 裡的擺位置各自計時與計數，重用的框上一輪是不是同一個物品也數。只加量測，畫法不變；
    /// 平常 _detail 是 null，每個量測點只多 null 判斷。
    /// </summary>
    static class LabelRenderer
    {
        /// <summary>資訊框、名稱框的黑底（alpha 照資訊框不透明度，SetBack；1.3.0 以前固定 235）。</summary>
        static readonly Color32 BackColor = new Color32(10, 10, 12, 255);
        static readonly Color32 White = new Color32(240, 240, 240, 255);
        static readonly Color32 Red = new Color32(255, 110, 100, 255);
        static readonly Color32 Orange = new Color32(255, 170, 80, 255);
        static readonly Color32 NameColor = new Color32(140, 230, 240, 255);
        /// <summary>電池今晚會充多少電、機器今晚的電力收支是正的：照使用者選的示意圖取樣。</summary>
        static readonly Color32 Green = new Color32(170, 235, 170, 255);
        /// <summary>
        /// 遊戲提示框的 LightGreen、LightRed（RenderHandler.ColorPalette 的 8035658＝0x7A9D4A、12615037＝0xC07D7D，當 RGB 讀）：DNA 資料碟的特性，
        /// 照遊戲提示框的效果行兩色（負面紅、其他綠），不用 mod 自己的綠、紅（mod 的紅是警告色）。
        /// </summary>
        static readonly Color32 GameGreen = new Color32(122, 157, 74, 255);
        static readonly Color32 GameRed = new Color32(192, 125, 125, 255);
        /// <summary>絕育的老鼠的「絕育」（1.6.0 第 ③ 段）：最不搶眼、和其他字色都不撞的灰。</summary>
        static readonly Color32 Grey = new Color32(150, 150, 150, 255);

        /// <summary>
        /// 框（Box）與圖示組（IconGroup）共用的藏與顯示：物件、藏用的透明度、我們自己記的「顯示中」，
        /// 和圖層的遮罩（LabelClipMask）、這一組有沒有從遮罩的名單拿出來（Unclipped，拿了幾個 UnclipCount，那時遮罩的世代號 UnclipEpoch）。
        /// </summary>
        abstract class Hideable
        {
            public GameObject Go;
            /// <summary>藏與顯示用的透明度（不擋滑鼠）。和框的 Image 的 alpha（資訊框、狀態圖示不透明度）分開、相乘。</summary>
            public CanvasGroup Group;
            /// <summary>現在顯示中（我們自己記的；透明度藏的 activeSelf 照樣是 true）。新建時是 true。</summary>
            public bool Shown = true;
            /// <summary>所在圖層的遮罩（新建時給）。</summary>
            public LabelClipMask Mask;
            /// <summary>藏起來時底下的 Graphic 從遮罩的名單拿出來了；拿了幾個（加回來時扣掉）。</summary>
            public bool Unclipped;
            public int UnclipCount;
            /// <summary>
            /// 拿出來時遮罩的世代號（LabelClipMask.Epoch）：和現在的不一樣，表示之後 Unity 已經自己加回名單（視窗重開、搬畫布），
            /// Unclipped 雖然是 true 也要重新拿，UnclipCount 也不再算在遮罩那邊（審查後加的）。
            /// </summary>
            public int UnclipEpoch;
        }

        /// <summary>一個黑底的框：一行一個 TMP。</summary>
        sealed class Box : Hideable
        {
            public RectTransform Rt;
            /// <summary>黑底（框本身的 Image）與上次設的 alpha（-1＝還沒設；SetBack 比這個，一樣就不動）。</summary>
            public Image Back;
            public int BackAlpha = -1;
            public readonly List<TextMeshProUGUI> Texts = new List<TextMeshProUGUI>();
            /// <summary>
            /// 框的高，照沒對齊像素的行高與內距算（SetRows 排的時候記；畫出來的高差不到幾像素）：充能器要不要兩顆一行看它，
            /// 行數一樣時每種解析度的判斷就一樣。名稱寬剛好在換行的門檻時，名稱框的行數會隨解析度不同（NameLines），這裡照實際的行數算：
            /// 名稱多一行就多佔一行的高，照少一行判斷的話名稱會蓋到第一顆電池。
            /// </summary>
            public float PlainHeight;
            /// <summary>
            /// 這個框裡行首畫 ♂ ♀ 的那一張圖（1.6.0 第 ② 段，LineKind.Male／Female；用到時才建，沒有那種行時停用）。一個框最多一行有性別（魚的第一行）。
            /// </summary>
            public Image Sex;
            /// <summary>
            /// 上次排好的內容（字＋顏色＋字級＋字型＋物品寬度…），一樣就不重排（TMP 改字會重建網格）。只有名稱一行的框（FillSingleName）
            /// 是 SingleNameKey，內容另外記在 Name* 欄位。排的途中是 null（出錯時留著 null，下一輪重排）。
            /// </summary>
            public string Key;
            /// <summary>
            /// 只有名稱的框上次排好的字、顏色、名稱字級、字型、換行開關與物品寬度（WidthKey；換行關著時一律 0，物品寬度不影響排法）。
            /// Key 是 SingleNameKey 時才有意義。
            /// </summary>
            public string NameText;
            public LineColor NameColor;
            public float NameSize;
            public TMP_FontAsset NameFont;
            public bool NameWrap;
            public int NameWidth;
            /// <summary>只有名稱的框上次排的時候圖層的縮放（TextRules.ScaleKey）與文字粗細：對齊像素、加多粗照它們，變了要重排。</summary>
            public int NameScale;
            public TextWeight NameWeight;
            /// <summary>
            /// 名稱可以照圖示左邊那段重新換行時（Rules.RewrapsAroundIcons）右上角圖示框的寬（WidthKey），不行時一律 0（圖示寬不影響排法：
            /// 常駐、換行關著、沒有圖示時，圖示一個↔兩個不重排）。和 NameWidth 一起比，Key 是 SingleNameKey 時才有意義。
            /// 只有它不一樣、排好的行照樣能用時（Rules.KeepsNameLines）只改它、不重排。
            /// </summary>
            public int NameIcons;
            /// <summary>上次排好的名稱是照圖示左邊那段斷的（Rules.NameLinesAroundIcons）：Place 在那段置中（DodgeIcons 的 narrowed）。</summary>
            public bool Narrowed;
            /// <summary>這一輪這個物品有沒有用到這個框（沒用到的一直藏著）。</summary>
            public bool Used;
        }

        /// <summary>一個物品的標籤：資訊框，和名稱畫在 Top、Center 時的名稱框。框用到時才建。</summary>
        sealed class Label
        {
            public Box Info, Name;
            public GameItemElement Item;
            /// <summary>這一輪名稱畫在哪（Put 時記下）：每幀擺位置（Place）時名稱框照它對齊上緣、中心或下緣。</summary>
            public NamePlace Place;
            /// <summary>這一輪資訊框貼在左上角（1.14.0，Put 照 LabelStyle.InfoCorner 記下）：每幀的 Place 照它對齊物品（模組是那一塊）的左上角往下長。</summary>
            public bool InfoTop;
            /// <summary>
            /// 這一輪同一個物品右上角狀態圖示的框寬（Rules.TopIconsWidth；沒有、在右下角是 0）：名稱在 Top 時每幀照它閃開。
            /// 和圖示同一輪重算出來的，圖示有沒有、幾個變了，名稱的位置跟著變。
            /// </summary>
            public float IconWidth;
            /// <summary>
            /// 上次確認過的兩個框的前後（Stack）：0＝名稱框在上、1＝資訊框在上、-1＝還沒確認。
            /// 每幀的 Place 只在要的和它不一樣時才讀、改 sibling 的順序；Put 每一輪重設成 -1（框可能新建、重用），確認一次。
            /// </summary>
            public int Stack = -1;
            /// <summary>
            /// 這一輪的資訊框有模組的行（加成 LineKind.ModuleBonus 或效果 LineKind.ModuleEffect）：資訊框不貼物品外框的左下角，
            /// 改貼形狀裡選到的那一塊（Block）的左下角；放不放得下、長文字換行也照那一塊的寬（Put 的 infoWidth 交給 FillInfo）。
            /// Put 每一輪照行重設；HasBlock＝形狀讀得到、選得出那一塊（讀不到時照舊貼物品外框）。
            /// </summary>
            public bool Module, HasBlock;
            public ModuleBlock Block;
            /// <summary>選那一塊時物品的方向與翻轉（UpdateBlock 記下）：每幀的 Place 比這兩個，物品在兩次重算之間轉向、翻轉時重選。</summary>
            public int BlockOrientation;
            public bool BlockFlipped;
        }

        /// <summary>
        /// 一個物品的狀態圖示：框（Frame，pivot 在右上或右下角，貼物品外框的那個角）＋兩個圖示（Inner 在內側、Corner 在最角落）。
        /// 只有一個圖示時畫在 Inner 的位置（框只包一個，框的右緣照樣貼著角落，所以圖示就在最角落）；兩個時 ✓ 在 Corner、⚠／💤 在 Inner。
        /// </summary>
        sealed class IconGroup : Hideable
        {
            public RectTransform Rt;
            public Image Frame, Inner, Corner;
            public GameItemElement Item;
            /// <summary>這一輪有沒有用到（沒用到的一直藏著）。</summary>
            public bool Used;
            /// <summary>上次設好的內容（HasKey＝設過）：一樣就不動 sprite、大小、pivot（不改 RectTransform、不配置記憶體）。</summary>
            public bool HasKey;
            public ItemStatus Status;
            public StatusIconPosition Position;
            /// <summary>上次套的框色（TintIcons，和排版分開：底色、不透明度改了只換顏色）；TintAlpha -1＝還沒套。</summary>
            public StatusIconBackground Tint;
            public int TintAlpha = -1;
        }

        sealed class Layer
        {
            public GameObject Go;
            public RectTransform Rt;
            /// <summary>圖層本來就有的 CanvasGroup（不擋滑鼠）：整個圖層不用畫時也用它的透明度藏。</summary>
            public CanvasGroup Group;
            /// <summary>現在顯示中（我們自己記的，同 Box.Shown）。新建時是 true。</summary>
            public bool Shown = true;
            /// <summary>圖層自己的遮罩：Shown 的時候才每幀檢查（Active），從藏著變顯示時重抓上層遮罩（Refresh）。</summary>
            public LabelClipMask Mask;
            /// <summary>
            /// 上次把藏著的框重新拿出名單（Resweep）時遮罩的世代號：和遮罩現在的一樣就不用掃。新建時記下當時的（那時還沒有框）。
            /// </summary>
            public int SweptEpoch;
            /// <summary>
            /// 上次確認過的 lossyScale.y（CheckScale）：我們的 TMP 設了 isTextObjectScaleStatic、自己不再每幀看縮放，縮放變了由這裡叫它們重新算。
            /// 新建時記下當時的值。一個單位是幾像素也看它（TextRules 的 scale：對齊像素、加多粗）。
            /// </summary>
            public float ScaleY;
            /// <summary>圖層原點的世界座標（＝螢幕像素，TextRules）：擺框時對齊像素用。ReadPixels 更新。</summary>
            public Vector3 Origin;
            public readonly List<Label> Labels = new List<Label>();
            public int Used;
            /// <summary>狀態圖示的容器（圖層的最後一個子物件，用到時才建）與物件池。</summary>
            public RectTransform IconRoot;
            public readonly List<IconGroup> Icons = new List<IconGroup>();
            public int IconsUsed;
            /// <summary>這一輪放進這個圖層的物品，在宿主底下的那個子節點（物品的祖先）裡排最後的一個；圖層要排在它正後面。</summary>
            public Transform LastBranch;
            public int LastBranchIndex;
            /// <summary>量字寬用的 TMP（不顯示：量完把字清掉）。放不下時選長短、拆兩行要先量。</summary>
            public TextMeshProUGUI Measure;
        }

        /// <summary>圖層，以宿主節點（遮罩節點或視窗根節點）的 instance id 找。</summary>
        static readonly Dictionary<int, Layer> _layers = new Dictionary<int, Layer>();
        static readonly Vector3[] _corners = new Vector3[4];
        static readonly List<Line> _info = new List<Line>();
        /// <summary>只有名稱一行時給 SetRows 的清單（重用，不每次配置）。</summary>
        static readonly List<Line> _single = new List<Line>(1);
        /// <summary>
        /// 只有名稱一行的框的 Key：不會和 Key() 組出來的字串一樣（那些以字級的數字開頭），所以完整資訊換過來一定重排，換回名稱也一定重排。
        /// </summary>
        const string SingleNameKey = "\u0002name";
        /// <summary>
        /// 模組的形狀讀成的格子（UpdateBlock，ModuleRules.LongestRow 讀）：重用、不每次配置；比它大的形狀才換一個大的
        /// （泛用模組最多 2×3、神經核心 2×2，一般不會換）。超過 MaxModuleCells 格的不選（照舊貼物品外框）。
        /// </summary>
        static bool[] _cells = new bool[16];
        const int MaxModuleCells = 64;

        /// <summary>
        /// 這一輪要記的畫標籤細項（perf 標記、按下那一次重算才有）。Begin 設；End 結束時清掉（End 自己出錯也是）；
        /// 沒走到 End（Begin 之後、End 之前丟例外）時由下一次 Begin 覆蓋，那次 RecomputeDone 沒跑，「按下」寫「重算 沒做」。
        /// 平常是 null：每個量測點只多一個 null 判斷，不取時間戳。沒有初始值：玩家的版本不會因為它跑任何靜態初始化。
        /// </summary>
        static PutDetail _detail;

        /// <summary>
        /// 藏法：Normal＝透明度＋我們的遮罩跳過藏著的圖層、常駐時藏著的框拿出名單（平常；玩家的版本一直是這個），
        /// Check＝透明度但遮罩照樣檢查（量測版的「照樣檢查」），Disable＝SetActive（量測版的「停用」＝1.6.0 的藏法）。
        /// Runner 每幀照 Perf.Hide 交給 SetHideMode；沒有初始值（玩家的版本不跑靜態初始化也是 Normal）。
        /// </summary>
        static HideMode _hideMode;

        static bool ByDisable => _hideMode == HideMode.Disable;

        /// <summary>
        /// 換藏法（量測版：放開時換成下一次按下那種的藏法）。變了的話，現在藏著的（圖層、框、圖示組）一起改成新的藏法：
        /// 下一次按下量到的才是那種藏法的「重新顯示」（不然上一種藏法藏的框會混在裡面），「照樣檢查」量到的才是藏著的框都在名單裡的成本。
        /// 圖層先改、再改框（停用的圖層重新啟用時，Unity 把底下的 Graphic 都加回名單，框這時才拿出來）。改的成本落在放開那一幀（不算進每幀的統計）。
        /// 一樣就什麼都不做；玩家的版本不叫這裡。
        /// </summary>
        internal static void SetHideMode(HideMode mode)
        {
            if (_hideMode == mode) return;
            _hideMode = mode;
            LabelClipMask.CheckWhileHidden = mode == HideMode.Check;
            foreach (var layer in _layers.Values)
            {
                if (layer.Go == null) continue;
                if (!layer.Shown) Rehide(layer.Go, layer.Group);
                foreach (var l in layer.Labels)
                {
                    if (l.Info != null && l.Info.Go != null && !l.Info.Shown) RehideUi(l.Info);
                    if (l.Name != null && l.Name.Go != null && !l.Name.Shown) RehideUi(l.Name);
                }
                foreach (var g in layer.Icons)
                    if (g.Go != null && !g.Shown) RehideUi(g);
            }
        }

        /// <summary>藏著的物件改成現在的藏法：SetActive 藏的話停用（透明度留著，Reveal 會設回 1）；透明度藏的話先設 0 再啟用。</summary>
        static void Rehide(GameObject go, CanvasGroup group)
        {
            if (ByDisable)
            {
                if (go.activeSelf) go.SetActive(false);
                return;
            }
            if (group != null && group.alpha != 0f) group.alpha = 0f;
            if (!go.activeSelf) go.SetActive(true);
        }

        /// <summary>
        /// 藏著的框、圖示組改成現在的藏法（Rehide），名單也照新的藏法：停用的話拿出的數只扣掉（Unity 停用時自己拿掉、啟用時加回）；
        /// 「照樣檢查」的話加回名單；正常的話重新拿出來（先前停用過、Unity 加回去的也一起拿掉）。
        /// </summary>
        static void RehideUi(Hideable x)
        {
            Rehide(x.Go, x.Group);
            if (_hideMode == HideMode.Normal)
            {
                ForgetUnclip(x);
                Unclip(x);
            }
            else if (_hideMode == HideMode.Check) Reclip(x);
            else ForgetUnclip(x);
        }

        /// <summary>
        /// 框、圖示組底下開著的 Graphic 從我們的遮罩名單拿出來（透明度藏著、圖層開著時，遮罩每幀照樣檢查它們）。
        /// 藏起來的那一次叫（呼叫端看 Shown 變了才藏），另外 End 在遮罩換代之後對藏著的叫一次（Resweep）；不每輪重複拿。
        /// 這一代已經拿過的不重拿；拿過、但遮罩之後換代了（Unity 已經自己加回去）的照樣重拿。拿掉的數與當時的世代號記在 x 上。
        /// 遮罩沒開（視窗關著、圖層停用中）就不用拿：名單是空的，重新啟用時遮罩換代，End 再拿。
        /// 收 Graphic 用重用的清單（GetComponentsInChildren 的清單版，不配置）。
        /// </summary>
        static void Unclip(Hideable x)
        {
            var mask = x.Mask;
            if (mask == null || !mask.isActiveAndEnabled || !x.Go.activeInHierarchy) return;
            if (x.Unclipped && x.UnclipEpoch == mask.Epoch) return;
            x.Go.GetComponentsInChildren(false, _graphics);
            x.UnclipCount = mask.Unclip(_graphics);
            x.UnclipEpoch = mask.Epoch;
            x.Unclipped = true;
            _graphics.Clear();
        }

        /// <summary>
        /// 這一組拿出來、還算在遮罩那邊的數（量測版的目標數估計用）：遮罩換代時那邊已經歸 0，舊一代拿的不再扣。
        /// </summary>
        static int Owed(Hideable x) => x.Mask != null && x.UnclipEpoch == x.Mask.Epoch ? x.UnclipCount : 0;

        /// <summary>
        /// 拿出來的加回遮罩的名單（顯示回來的那一次；遮罩這一幀補叫 Cull，不會晚一幀出現）。遮罩沒開時只扣掉數量（啟用時 Unity 自己加回）。
        /// 遮罩換代過的（Unity 已經加回去）照樣加一次：名單是 HashSet，重複加沒關係，也一樣要補叫 Cull。
        /// </summary>
        static void Reclip(Hideable x)
        {
            if (!x.Unclipped) return;
            x.Unclipped = false;
            var mask = x.Mask;
            if (mask == null) return;
            int owed = Owed(x);
            if (!mask.isActiveAndEnabled || !x.Go.activeInHierarchy)
            {
                mask.Forget(owed);
                return;
            }
            x.Go.GetComponentsInChildren(false, _graphics);
            mask.Reclip(_graphics, owed);
            _graphics.Clear();
        }

        /// <summary>拿出來的不用加回（停用了，或要重新拿）：只把遮罩那邊記的數扣掉（換代過的已經歸 0，不扣）。</summary>
        static void ForgetUnclip(Hideable x)
        {
            if (!x.Unclipped) return;
            x.Unclipped = false;
            if (x.Mask != null) x.Mask.Forget(Owed(x));
        }

        /// <summary>
        /// 遮罩換代之後（審查後加的）：關掉儲存區視窗再打開、外出回店、遊戲把視窗搬到浮動畫布或搬回去時，
        /// Unity 把底下開著的 Graphic 都加回我們的遮罩（MaskableGraphic.UpdateClipParent），藏著的框又每幀被檢查；
        /// 視窗關著時藏起來的框也從來沒拿出來過（那時遮罩沒開）。End 看到顯示中的圖層的世代號變了（藏法是正常時），
        /// 對藏著的框與圖示組重新拿一次（Unclip 會跳過這一代拿過的），記下掃過的世代號。平常不掃；走物件池的清單，不配置。
        /// 遮罩沒開就不記：重新啟用時又會換代、再掃。
        /// </summary>
        static void Resweep(Layer layer)
        {
            var mask = layer.Mask;
            if (!mask.isActiveAndEnabled) return;
            foreach (var l in layer.Labels)
            {
                if (l.Info != null && l.Info.Go != null && !l.Info.Shown) Unclip(l.Info);
                if (l.Name != null && l.Name.Go != null && !l.Name.Shown) Unclip(l.Name);
            }
            foreach (var g in layer.Icons)
                if (g.Go != null && !g.Shown) Unclip(g);
            layer.SweptEpoch = mask.Epoch;
        }

        /// <summary>Unclip、Reclip 收 Graphic 用的清單（重用，用完清掉）。</summary>
        static readonly List<MaskableGraphic> _graphics = new List<MaskableGraphic>();

        /// <summary>
        /// 顯示：停用的（舊的藏法藏的、換藏法之前的）先啟用，透明度設回 1。兩個藏法藏的都顯示得回來，所以換藏法也不會留下看不到的框。
        /// </summary>
        static void Reveal(GameObject go, CanvasGroup group)
        {
            if (!go.activeSelf) go.SetActive(true);
            if (group != null && group.alpha != 1f) group.alpha = 1f;
        }

        /// <summary>
        /// 藏起來：平常把透明度設成 0、不停用（TMP 的網格留著，再顯示只要設回 1）；量測版的「停用」SetActive(false)。
        /// 已經停用的（換藏法前藏的）照樣看不到，不動。
        /// </summary>
        static void Conceal(GameObject go, CanvasGroup group)
        {
            if (ByDisable)
            {
                if (go.activeSelf) go.SetActive(false);
                return;
            }
            if (go.activeSelf && group != null && group.alpha != 0f) group.alpha = 0f;
        }

        /// <summary>
        /// 框、圖示組顯示：Reveal，再把藏著時拿出名單的 Graphic 加回去（Reclip；「停用」藏的由 Unity 啟用時自己加回）。
        /// </summary>
        static void RevealUi(Hideable x)
        {
            Reveal(x.Go, x.Group);
            if (x.Unclipped) Reclip(x);
        }

        /// <summary>
        /// 框、圖示組藏起來：Conceal；平常（Normal）再把底下的 Graphic 拿出我們的遮罩名單（圖層開著時遮罩照樣每幀檢查它們，
        /// 常駐時就是這樣；「照樣檢查」不拿）。「停用」藏的 Unity 停用時自己拿掉。
        /// </summary>
        static void ConcealUi(Hideable x)
        {
            Conceal(x.Go, x.Group);
            if (_hideMode == HideMode.Normal) Unclip(x);
        }

        /// <summary>這一輪重算開始：每個圖層從第 0 個標籤開始重用。detail：這一輪要記的畫標籤細項（Perf.StartPutDetail；平常是 null）。</summary>
        internal static void Begin(PutDetail detail = null)
        {
            _detail = detail;
            foreach (var layer in _layers.Values)
            {
                layer.Used = 0;
                layer.IconsUsed = 0;
                layer.LastBranch = null;
                layer.LastBranchIndex = -1;
            }
        }

        /// <summary>
        /// 這一輪重算結束：沒用到的標籤藏起來，沒標籤的圖層藏起來、有的顯示並排到物品後面；已經跟著遊戲節點銷毀的圖層丟掉。
        /// 顯示中的圖層的遮罩換代過的話，藏著的框重新拿出名單（Resweep）。
        /// 有記畫標籤細項時，這裡藏起來的框、圖示組、圖層記到收尾細項（PutDetail.Ending）；結束時清掉 _detail（End 自己出錯也是；
        /// 沒走到 End 的那一輪由下一次 Begin 覆蓋）。
        /// </summary>
        internal static void End()
        {
            if (_detail != null) _detail.Ending = true;
            try
            {
                List<int> dead = null;
                foreach (var pair in _layers)
                {
                    var layer = pair.Value;
                    if (layer.Go == null) { (dead ??= new List<int>()).Add(pair.Key); continue; }
                    for (int i = layer.Used; i < layer.Labels.Count; i++)
                    {
                        var l = layer.Labels[i];
                        l.Item = null;
                        SetUsed(l.Info, false);
                        SetUsed(l.Name, false);
                    }
                    for (int i = layer.IconsUsed; i < layer.Icons.Count; i++)
                    {
                        var g = layer.Icons[i];
                        g.Item = null;
                        SetIconUsed(g, false);
                    }
                    bool on = layer.Used > 0 || layer.IconsUsed > 0;
                    if (layer.Shown != on) SetLayerShown(layer, on);
                    // 量測版：遮罩下一次檢查前重數目標（框新建、內容變了；只設旗標）
                    if (layer.Mask != null) layer.Mask.MarkDirty();
                    // 遮罩換代過（Unity 自己把藏著的框加回名單）：顯示中的圖層、正常的藏法才重新拿出來（Resweep）；平常只比一個整數
                    if (on && _hideMode == HideMode.Normal && layer.Mask != null && layer.SweptEpoch != layer.Mask.Epoch) Resweep(layer);
                    if (on) Order(layer);
                    // 圖示排在所有標籤後面（疊到時圖示在上面）：框、量字的 TMP 都是用到時才建，新建的會排到它後面，順序不對時才移
                    if (layer.IconRoot != null && layer.IconsUsed > 0 && layer.IconRoot.GetSiblingIndex() != layer.Rt.childCount - 1)
                        layer.IconRoot.SetAsLastSibling();
                }
                if (dead != null) foreach (var k in dead) _layers.Remove(k);
            }
            finally
            {
                if (_detail != null) _detail.Ending = false;
                _detail = null;
            }
        }

        /// <summary>
        /// 圖層顯示或藏起來（呼叫端已經確認 Shown 不一樣；透明度，量測版的舊的藏法是 SetActive）。
        /// 記畫標籤細項時計時：Put、PutIcons 顯示的算「顯示」，End 藏起來的算「收尾」。
        /// </summary>
        static void SetLayerShown(Layer layer, bool on)
        {
            if (_detail == null)
            {
                SetLayerShownCore(layer, on);
                return;
            }
            long t = Perf.Now();
            SetLayerShownCore(layer, on);
            _detail.Layer(on, Perf.Now() - t);
        }

        static void SetLayerShownCore(Layer layer, bool on)
        {
            if (on) Reveal(layer.Go, layer.Group);
            else Conceal(layer.Go, layer.Group);
            layer.Shown = on;
            // 我們的遮罩：藏著時跳過每幀的裁切檢查；從藏著變顯示時重抓上層遮罩（藏著的期間上層遮罩可能被開關過）
            var mask = layer.Mask;
            if (mask == null) return;
            if (on && !mask.Active) mask.Refresh();
            mask.Active = on;
        }

        /// <summary>
        /// 圖層排在物品的正後面：這一輪有標籤的物品所在的子節點（LastBranch），和宿主底下直接掛著的物品（格子的 inner 底下每個物品
        /// 都是直接的子節點，沒有標籤的物品也要蓋過）裡排最後的那個。已經是就不動（只在順序不對時移，不和別的 mod 搶最後一個）。
        /// Unity 的 SetSiblingIndex：往後移時，目標位置是移走自己之後的編號。
        /// </summary>
        static void Order(Layer layer)
        {
            var host = layer.Rt.parent;
            if (host == null) return;
            int self = layer.Rt.GetSiblingIndex();
            int b = layer.LastBranch != null && layer.LastBranch.parent == host ? layer.LastBranch.GetSiblingIndex() : -1;
            for (int i = host.childCount - 1; i > b; i--)
            {
                if (i == self) continue;
                var node = host.GetChild(i).GetComponent<TreeNodeRender>();
                if (node != null && node.element is GameItemElement)
                {
                    b = i;
                    break;
                }
            }
            if (b < 0 || self == b + 1) return;
            layer.Rt.SetSiblingIndex(self < b ? b : b + 1);
        }

        /// <summary>
        /// 不畫了（放開鍵、Toggle 關掉、被擋；總是顯示名稱開著時這些情形會改畫名稱，不叫這裡，只有過場、或常駐的名稱重算不出來時才叫；
        /// 量測版常駐的「不畫」也叫這裡）：每個圖層藏起來（透明度，框與字留著；量測版的舊的藏法是 SetActive）。
        /// 框各自的顯示狀態不動，下次 Put 顯示圖層時一起回來。
        /// </summary>
        internal static void HideAll()
        {
            foreach (var layer in _layers.Values)
                if (layer.Go != null && layer.Shown) SetLayerShownCore(layer, false);
        }

        /// <summary>
        /// 場景卸載：還在的圖層銷毀（掛在不隨場景卸載的節點上的也一起清），參照清掉。mod 停用（ItemQuickInfoMod.OnDisable）也叫：
        /// 之後 Tick 不再跑，透明度藏的框照樣開著，沒有人收（討論的「停用只留給很久不畫的時候」）。
        /// </summary>
        internal static void Reset()
        {
            foreach (var layer in _layers.Values)
                if (layer.Go != null) Object.Destroy(layer.Go);
            _layers.Clear();
        }

        /// <summary>這一輪畫了幾個標籤（除錯 log 用）。</summary>
        internal static int CountUsed()
        {
            int n = 0;
            foreach (var layer in _layers.Values) n += layer.Used;
            return n;
        }

        /// <summary>這一輪畫了幾組狀態圖示（除錯 log 用）。</summary>
        internal static int CountIcons()
        {
            int n = 0;
            foreach (var layer in _layers.Values) n += layer.IconsUsed;
            return n;
        }

        /// <summary>
        /// 給一個物品畫（或更新）標籤。找不到宿主節點時不畫，回 false。
        /// 名稱畫在 Top、Center 時名稱行（IsName）另外畫在名稱框，其他行在資訊框；InfoBox 時全部在資訊框（名稱是第一行、字級照名稱的）。
        /// iconWidth＝同一輪這個物品右上角狀態圖示的框寬（Rules.TopIconsWidth，沒有是 0）：名稱在 Top 時閃開。
        /// </summary>
        internal static bool Put(GameItemElement item, List<Line> lines, LabelStyle style, float iconWidth)
        {
            var host = FindHost(item);
            if (host == null) return false;
            var layer = GetLayer(host);
            // 先顯示圖層再建字：舊的藏法停用的圖層底下 AddComponent 不會跑 Awake，TMP 還沒初始化就量字寬會出錯（同一幀內 End 會再整理）。
            // 看自己記的狀態（透明度藏的圖層 activeSelf 照樣是 true）
            // 也看 activeSelf：萬一被外部停用（Shown 照樣是 true），不重新打開就會在停用的物件底下建 TMP（不跑 Awake，審查發現）
            if (!layer.Shown || !layer.Go.activeSelf) SetLayerShown(layer, true);
            Label label;
            bool reused = layer.Used < layer.Labels.Count && Alive(layer.Labels[layer.Used]);
            if (reused) label = layer.Labels[layer.Used];
            else
            {
                label = new Label();
                if (layer.Used < layer.Labels.Count) layer.Labels[layer.Used] = label;
                else layer.Labels.Add(label);
            }
            // 這一輪第一次用到這個圖層：排字、擺框要用現在的縮放與位置
            if (layer.Used == 0) ReadPixels(layer);
            layer.Used++;
            // 畫標籤細項：照順序重用的標籤上一輪是不是給同一個物品（End 清掉沒用到的、HideAll 不清，照實數）
            if (_detail != null && reused) _detail.Reused(false, ReferenceEquals(label.Item, item));
            label.Item = item;

            var name = Rules.SplitName(lines, style.Place, _info);
            label.Place = style.Place;
            label.InfoTop = style.InfoCorner == InfoBoxPosition.TopLeft;
            label.IconWidth = iconWidth;
            label.Stack = -1; // 框可能新建、重用：這一輪的 Place 確認一次前後
            label.Module = HasModuleLine(_info);
            label.HasBlock = false;
            try
            {
                // 模組：這一輪選一次形狀裡的那一塊（每 0.25 秒；每幀的 Place 只用存好的，轉向、翻轉了才重選）
                if (label.Module) UpdateBlock(label);
                ItemSize(layer, item, out float width, out float height);
                // 資訊框放不放得下照它貼的那一塊的寬（模組是選到的那一塊），名稱框照舊照物品的寬。
                // 資訊框裡的長文字換行也用這個寬：FillInfo 收到的 itemWidth 就是它
                float infoWidth = label.HasBlock ? ModuleRules.BlockWidth(width, label.Block) : width;
                // 名稱框先排：充能器的電池要不要兩顆一行看上緣名稱框的高。兩個框各排各的，先後不影響內容；
                // 前後順序由 Place 的 Stack 每一輪確認
                float nameHeight = 0f;
                if (name.HasValue)
                {
                    label.Name ??= NewBox(layer, NamePivot(style.Place));
                    SetNamePivot(label.Name, style.Place);
                    SetUsed(label.Name, true);
                    FillName(layer, label.Name, name.Value, style, width, iconWidth, _info.Count > 0);
                    SetBack(label.Name, style.BackAlpha);
                    // 資訊框往名稱框那一邊長時才算（上方名稱＋左下的資訊框、下方名稱＋左上的資訊框；對稱，Rules.NameBoxHeightFor）
                    nameHeight = Rules.NameBoxHeightFor(style.Place, style.InfoCorner, label.Name.PlainHeight);
                }
                else SetUsed(label.Name, false);
                if (_info.Count > 0)
                {
                    // 先顯示框再排字：重用的框可能上一輪被藏起來（舊的藏法停用的框裡新增的 TMP 不跑 Awake，量字寬會出錯；審查發現）
                    label.Info ??= NewBox(layer, InfoPivot(label.InfoTop));
                    // 資訊框在左下或左上：pivot 跟著這一輪的角，沒變不設（同名稱框的 SetNamePivot）
                    SetPivot(label.Info, InfoPivot(label.InfoTop));
                    SetUsed(label.Info, true);
                    FillInfo(layer, label.Info, _info, style, infoWidth, height, nameHeight);
                    SetBack(label.Info, style.BackAlpha);
                }
                else SetUsed(label.Info, false);
                long p0 = _detail != null ? Perf.Now() : 0;
                Place(layer, label); // 兩個框的前後也在這裡照擺好的位置排
                if (_detail != null) _detail.Placed(Perf.Now() - p0);
            }
            catch
            {
                // 排不出來就先藏起來（Key 已清掉，下一輪重排），不要留著上一個物品的字
                label.Item = null;
                SetUsed(label.Info, false);
                SetUsed(label.Name, false);
                throw;
            }
            NoteBranch(layer, item, host);
            return true;
        }

        /// <summary>記下這一輪放進圖層的物品在宿主底下的子節點裡排最後的一個（End 的 Order 把圖層排在它後面）。</summary>
        static void NoteBranch(Layer layer, GameItemElement item, Transform host)
        {
            var branch = Branch(item, host);
            if (branch == null) return;
            int i = branch.GetSiblingIndex();
            if (i > layer.LastBranchIndex)
            {
                layer.LastBranchIndex = i;
                layer.LastBranch = branch;
            }
        }

        // ── 狀態圖示──

        /// <summary>圖示框的兩種底色；alpha 照圖示底色不透明度（TintIcons 換上）。</summary>
        static readonly Color32 IconDark = new Color32(10, 10, 12, 255);
        static readonly Color32 IconLight = new Color32(232, 226, 212, 255);
        /// <summary>三個圖示與兩種寬度的框（白色，顏色由 Image.color 上）。第一次用到時建，所有圖層共用；萬一被卸載（Unity 的 == null）就重建。</summary>
        static Sprite _warnSprite, _idleSprite, _doneSprite, _frameOne, _frameTwo;
        /// <summary>性別符號（IconArt.Male／Female）：第一次畫到時建，被卸載了就重建（SexSprite）。</summary>
        static Sprite _maleSprite, _femaleSprite;

        /// <summary>
        /// 給一個物品畫（或更新）狀態圖示（status 已經照三個開關篩過、不是空的）。找不到宿主節點時不畫，回 false。
        /// 和標籤同一個圖層（宿主、遮罩、前後順序都一樣），圖示自己的容器排在圖層最後（End）。
        /// </summary>
        internal static bool PutIcons(GameItemElement item, ItemStatus status, IconSettings settings)
        {
            var host = FindHost(item);
            if (host == null) return false;
            var layer = GetLayer(host);
            // 也看 activeSelf：萬一被外部停用（Shown 照樣是 true），不重新打開就會在停用的物件底下建 TMP（不跑 Awake，審查發現）
            if (!layer.Shown || !layer.Go.activeSelf) SetLayerShown(layer, true);
            if (layer.IconRoot == null) layer.IconRoot = NewIconRoot(layer);
            IconGroup g;
            bool reused = layer.IconsUsed < layer.Icons.Count && layer.Icons[layer.IconsUsed].Go != null;
            if (reused) g = layer.Icons[layer.IconsUsed];
            else
            {
                g = NewIconGroup(layer);
                if (layer.IconsUsed < layer.Icons.Count) layer.Icons[layer.IconsUsed] = g;
                else layer.Icons.Add(g);
            }
            layer.IconsUsed++;
            // 畫標籤細項：照順序重用的圖示組上一輪是不是給同一個物品
            if (_detail != null && reused) _detail.Reused(true, ReferenceEquals(g.Item, item));
            g.Item = item;
            try
            {
                SetIconUsed(g, true);
                FillIcons(g, status, settings);
                TintIcons(g, settings);
                long p0 = _detail != null ? Perf.Now() : 0;
                PlaceIcons(layer, g);
                if (_detail != null) _detail.Placed(Perf.Now() - p0);
            }
            catch
            {
                g.Item = null;
                g.HasKey = false;
                g.TintAlpha = -1;
                SetIconUsed(g, false);
                throw;
            }
            NoteBranch(layer, item, host);
            return true;
        }

        /// <summary>圖示的容器：拉滿圖層（座標和圖層一樣，物品外框的座標直接用），不接收滑鼠（圖層的 CanvasGroup 已經擋了，Image 也關掉）。</summary>
        static RectTransform NewIconRoot(Layer layer)
        {
            long t0 = _detail != null ? Perf.Now() : 0; // 畫標籤細項的「新建」
            var go = new GameObject("ItemQuickInfo_Icons");
            go.transform.SetParent(layer.Rt, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            if (_detail != null) _detail.Created(Perf.Now() - t0);
            return rt;
        }

        /// <summary>一組圖示：框（Image）底下兩個圖示（Image），左下角對齊框的左下角往右排，位置固定（框的內距 1、兩個之間 0.5）。</summary>
        static IconGroup NewIconGroup(Layer layer)
        {
            long t0 = _detail != null ? Perf.Now() : 0; // 畫標籤細項的「新建」（兩個圖示算在這一組裡）
            var go = new GameObject("ItemQuickInfo_StatusIcons");
            go.transform.SetParent(layer.IconRoot, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(1f, 1f);
            var frame = go.AddComponent<Image>();
            frame.raycastTarget = false;
            frame.canvasRenderer.cullTransparentMesh = true;
            var g = new IconGroup
            {
                Go = go, Rt = rt, Group = HideGroup(go), Mask = layer.Mask, Frame = frame,
                Inner = NewIcon(rt, IconArt.Padding),
                Corner = NewIcon(rt, IconArt.Padding + IconArt.IconUnits + IconArt.Gap),
            };
            if (_detail != null) _detail.Created(Perf.Now() - t0);
            return g;
        }

        static Image NewIcon(RectTransform parent, float x)
        {
            var go = new GameObject("Icon");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.sizeDelta = new Vector2(IconArt.IconUnits, IconArt.IconUnits);
            rt.anchoredPosition = new Vector2(x, IconArt.Padding);
            var img = go.AddComponent<Image>();
            img.raycastTarget = false;
            img.preserveAspect = false;
            img.canvasRenderer.cullTransparentMesh = true;
            return img;
        }

        /// <summary>
        /// 這一輪用不用這組圖示：不用的藏起來（透明度）。真的顯示、藏起來時，記畫標籤細項的話計時（Put 裡算顯示、End 裡算收尾）。
        /// </summary>
        static void SetIconUsed(IconGroup g, bool used)
        {
            if (g == null) return;
            g.Used = used;
            // 同 SetUsed：要用時也看 activeSelf（被外部停用的要重新打開）
            if (g.Go != null && (g.Shown != used || (used && !g.Go.activeSelf)))
            {
                if (_detail == null) SetIconShown(g, used);
                else
                {
                    long t = Perf.Now();
                    SetIconShown(g, used);
                    _detail.Icons(used, Perf.Now() - t);
                }
            }
        }

        /// <summary>圖示組顯示或藏起來，記下狀態。</summary>
        static void SetIconShown(IconGroup g, bool on)
        {
            if (on) RevealUi(g);
            else ConcealUi(g);
            g.Shown = on;
        }

        /// <summary>
        /// 排圖示：和上次一樣（圖示、位置的角）就什麼都不做。框的大小照圖示個數（一個 12×12、兩個 22.5×12），
        /// 框的顏色另外由 TintIcons 套（換底色、不透明度時版面不變）。✓ 在最角落（Corner）、⚠／💤 在內側（Inner）；只有一個時畫在 Inner、框只包一個。
        /// </summary>
        static void FillIcons(IconGroup g, ItemStatus status, IconSettings settings)
        {
            if (g.HasKey && g.Status.Equals(status) && g.Position == settings.Position
                && g.Frame.sprite != null && g.Inner.sprite != null)
            {
                if (_detail != null) _detail.Kept(PutPart.Icons); // 畫標籤細項的「沿用」
                return;
            }
            // 畫標籤細項的「重排」：從這裡到排好；第一次用到時建 Sprite 也算在這裡
            long t0 = 0, mark = 0;
            if (_detail != null)
            {
                t0 = Perf.Now();
                mark = _detail.NewTicks;
            }
            g.HasKey = false;
            EnsureSprites();
            bool two = status.Icon != StatusIcon.None && status.Done;
            g.Frame.sprite = two ? _frameTwo : _frameOne;
            g.Rt.sizeDelta = new Vector2(IconArt.FrameWidth(two), IconArt.FrameHeight);
            var pivot = settings.Position == StatusIconPosition.BottomRight ? new Vector2(1f, 0f) : new Vector2(1f, 1f);
            if (g.Rt.pivot != pivot) g.Rt.pivot = pivot;
            g.Inner.sprite = status.Icon == StatusIcon.Warning ? _warnSprite : status.Icon == StatusIcon.Idle ? _idleSprite : _doneSprite;
            g.Corner.sprite = _doneSprite;
            if (g.Corner.gameObject.activeSelf != two) g.Corner.gameObject.SetActive(two);
            g.Status = status;
            g.Position = settings.Position;
            g.HasKey = true;
            if (_detail != null) _detail.Relayout(PutPart.Icons, Perf.Now() - t0, mark);
        }

        /// <summary>
        /// 框的顏色：底色（Dark、Light）配上圖示底色不透明度換成的 alpha；0 時停用框的 Image（省一次繪製），
        /// 版面照有框的大小算、圖示不動（1.4.0 以前 None 也是這樣）。和上次一樣就什麼都不做（每輪只比兩個值）：拖滑桿時下一輪重算就換，不重排。
        /// 圖示本身照舊不透明。
        /// </summary>
        static void TintIcons(IconGroup g, IconSettings settings)
        {
            byte alpha = Rules.OpacityAlpha(settings.Opacity);
            if (g.TintAlpha == alpha && g.Tint == settings.Background) return;
            var c = settings.Background == StatusIconBackground.Light ? IconLight : IconDark;
            c.a = alpha;
            g.Frame.color = c;
            bool on = alpha > 0;
            if (g.Frame.enabled != on) g.Frame.enabled = on;
            g.Tint = settings.Background;
            g.TintAlpha = alpha;
        }

        /// <summary>
        /// 擺圖示：框的外緣離物品外框（ItemRect，旋轉過的物品是外接矩形，和名稱、資訊框同一個）的右緣與上緣（TopRight）
        /// 或右緣與下緣（BottomRight）各 1 單位。
        /// </summary>
        static void PlaceIcons(Layer layer, IconGroup g)
        {
            if (!ItemRect(layer, g.Item, out _, out float minY, out float maxX, out float maxY)) return;
            float y = g.Position == StatusIconPosition.BottomRight ? minY + IconArt.Margin : maxY - IconArt.Margin;
            g.Rt.localPosition = new Vector3(maxX - IconArt.Margin, y, 0f);
        }

        /// <summary>三個圖示與兩種框的 Sprite（IconArt 的像素；FilterMode.Point、不壓縮、不 mipmap）。第一次用到時建；被卸載了就重建。</summary>
        static void EnsureSprites()
        {
            if (_warnSprite == null) _warnSprite = IconSprite(IconArt.Warning, "ItemQuickInfo_Warning");
            if (_idleSprite == null) _idleSprite = IconSprite(IconArt.Idle, "ItemQuickInfo_Idle");
            if (_doneSprite == null) _doneSprite = IconSprite(IconArt.Done, "ItemQuickInfo_Done");
            if (_frameOne == null) _frameOne = FrameSprite(false);
            if (_frameTwo == null) _frameTwo = FrameSprite(true);
        }

        /// <summary>字元圖 → Sprite（第 0 列是最上面；貼圖的 y 從下往上）。</summary>
        static Sprite IconSprite(string[] map, string name) => PixelSprite(map, name);

        /// <summary>
        /// 任意大小的字元圖 → Sprite（寬＝第一列的長度、高＝列數；第 0 列是最上面）。狀態圖示，和店內設定視窗的齒輪、◀ ▶ ▼、
        /// 米色外觀的九宮格（SettingsSkin）共用。border＝九宮格四邊不拉的像素數（Image.Type.Sliced 用；0 是一般的圖）。
        /// </summary>
        internal static Sprite PixelSprite(string[] map, string name, int border = 0)
            => PixelSprite(map, name, new Vector4(border, border, border, border));

        /// <summary>同上，九宮格四邊不拉的像素數各自給（Unity 的順序：左、下、右、上；遊戲按下的按鈕圖上面多 1）。</summary>
        internal static Sprite PixelSprite(string[] map, string name, Vector4 border)
        {
            int h = map.Length, w = map[0].Length;
            var pixels = new Color32[w * h];
            for (int row = 0; row < h; row++)
                for (int x = 0; x < w; x++)
                {
                    var (r, gr, b, a) = IconArt.Palette(map[row][x]);
                    pixels[(h - 1 - row) * w + x] = new Color32(r, gr, b, a);
                }
            return MakeSprite(w, h, pixels, name, border);
        }

        /// <summary>框的貼圖：白色長方形、四個角去掉一點（IconArt.FrameOpaque），顏色由 Image.color 上。</summary>
        static Sprite FrameSprite(bool two)
        {
            int w = IconArt.FramePixelsWide(two), h = IconArt.FramePixelsHigh;
            var pixels = new Color32[w * h];
            var white = new Color32(255, 255, 255, 255);
            var clear = new Color32(255, 255, 255, 0);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    pixels[(h - 1 - y) * w + x] = IconArt.FrameOpaque(x, y, w, h) ? white : clear;
            return MakeSprite(w, h, pixels, two ? "ItemQuickInfo_FrameTwo" : "ItemQuickInfo_FrameOne", Vector4.zero);
        }

        /// <summary>
        /// 建貼圖與 Sprite：RGBA32（不壓縮）、不 mipmap、Point（像素不糊）、Clamp。Image 把它拉成 RectTransform 的大小
        /// （圖示 10×10 單位、框 12 或 22.5 × 12 單位，一個單位 2 像素），所以 Sprite 的 pixelsPerUnit 不影響大小。
        /// 標成 DontUnloadUnusedAsset：換場景時遊戲叫 Resources.UnloadUnusedAssets 也不會被卸載。
        /// </summary>
        static Sprite MakeSprite(int w, int h, Color32[] pixels, string name, Vector4 border)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontUnloadUnusedAsset,
            };
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                                       border);
            sprite.name = name;
            sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sprite;
        }

        /// <summary>
        /// 每幀（顯示中）：標籤與狀態圖示跟著物品的位置（視窗拖動時圖層本來就跟著動，捲動區、換位置時要重擺），
        /// 物品這一幀不該顯示了（被拿起來拖、關進箱子…）就先藏起來（透明度），下一次重算再決定。
        /// 藏著的圖層跳過（看自己記的狀態，透明度藏的 activeSelf 照樣是 true）；顯示中的圖層先看縮放變了沒有、記下原點（ReadPixels）。
        /// </summary>
        internal static void UpdatePositions()
        {
            foreach (var layer in _layers.Values)
            {
                if (layer.Go == null || !layer.Shown) continue;
                ReadPixels(layer);
                for (int i = 0; i < layer.Used && i < layer.Labels.Count; i++)
                {
                    var l = layer.Labels[i];
                    if (l.Item == null) continue;
                    bool shown = ItemReader.IsShown(l.Item);
                    Show(l.Info, shown);
                    Show(l.Name, shown);
                    if (shown) Place(layer, l);
                }
                for (int i = 0; i < layer.IconsUsed && i < layer.Icons.Count; i++)
                {
                    var g = layer.Icons[i];
                    if (g.Item == null || g.Go == null || !g.Used) continue;
                    bool shown = ItemReader.IsShown(g.Item);
                    if (g.Shown != shown) SetIconShown(g, shown);
                    if (shown) PlaceIcons(layer, g);
                }
            }
        }

        /// <summary>框還在（沒跟著遊戲節點被銷毀）：建過的框都要還在，才能重用這個標籤。</summary>
        static bool Alive(Label l) => (l.Info == null || l.Info.Go != null) && (l.Name == null || l.Name.Go != null);

        /// <summary>
        /// 同一個物品兩個框的前後：平常名稱框畫在資訊框上面（Top 時一格高的物品兩個框會疊到，名稱要看得到）；
        /// 名稱這一輪為了右上角的圖示被移動、而且和資訊框疊到時資訊框在上（Rules.InfoAboveName：原因一定看得到）。
        /// 同一個圖層裡後面的子節點畫在上面，框又是用到時才建，建的先後不一定（先只有名稱、後來才有資訊的物品，資訊框會排在名稱框後面）。
        /// 每幀叫：和上次確認的（label.Stack）一樣就什麼都不讀；不一樣才看 sibling 的編號，順序已經對就不動（改順序會讓 Canvas 重排）。
        /// Unity 的 SetSiblingIndex 往後移時，目標位置是移走自己之後的編號，所以設成下面那個框現在的編號就是它的正後面。
        /// 兩個框都在同一個圖層、都排在狀態圖示的容器前面（End 讓容器排最後），所以移的只有這兩個框之間的相對位置。
        /// </summary>
        static void Stack(Label label, bool infoOnTop)
        {
            int want = infoOnTop ? 1 : 0;
            if (label.Stack == want) return;
            var top = infoOnTop ? label.Info.Rt : label.Name.Rt;
            var under = infoOnTop ? label.Name.Rt : label.Info.Rt;
            int i = under.GetSiblingIndex();
            if (top.GetSiblingIndex() < i) top.SetSiblingIndex(i);
            label.Stack = want;
        }

        /// <summary>
        /// 這一輪用不用這個框：不用的藏起來（框沒建過就不管；透明度）。真的顯示、藏起來時，記畫標籤細項的話計時
        /// （Put 裡算顯示、End 裡算收尾）。
        /// </summary>
        static void SetUsed(Box box, bool used)
        {
            if (box == null) return;
            box.Used = used;
            // 要用時也看 activeSelf：被外部停用的框（Shown 照樣是 true）要重新打開，才不會在停用的物件底下排字（審查發現）
            if (box.Go != null && (box.Shown != used || (used && !box.Go.activeSelf)))
            {
                if (_detail == null) SetBoxShown(box, used);
                else
                {
                    long t = Perf.Now();
                    SetBoxShown(box, used);
                    _detail.Box(used, Perf.Now() - t);
                }
            }
        }

        /// <summary>每幀照物品該不該顯示來藏或顯示框（透明度）；這一輪沒用到的框一直藏著。</summary>
        static void Show(Box box, bool shown)
        {
            if (box == null || box.Go == null || !box.Used || box.Shown == shown) return;
            SetBoxShown(box, shown);
        }

        /// <summary>框顯示或藏起來，記下狀態。</summary>
        static void SetBoxShown(Box box, bool on)
        {
            if (on) RevealUi(box);
            else ConcealUi(box);
            box.Shown = on;
        }

        /// <summary>
        /// 藏與顯示用的 CanvasGroup：不擋滑鼠、不能互動（和圖層的一樣；TMP 備用字型長出的子網格也一併蓋掉），alpha 一開始是 1（顯示）。
        /// </summary>
        static CanvasGroup HideGroup(GameObject go)
        {
            var group = go.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            return group;
        }

        /// <summary>
        /// 縮放變了就讓這個圖層的字重新算：我們的 TMP 都設了 isTextObjectScaleStatic（NewTextCore），不再每幀在 TMP_UpdateManager 讀 lossyScale、
        /// 照它改 SDF 的縮放；框一直開著以後，最重的店會有幾百個 TMP 每幀做這件事。圖層裡的框、字都是縮放 1，lossyScale 和圖層一樣，
        /// 所以每幀每個顯示中的圖層比一次（改解析度、視窗停靠到黑邊時會變），門檻照 TMP 自己的（差超過 0.0001）。
        /// 變了就把每個字標成要重新排（havePropertiesChanged＝true：這一幀畫布重建時重新產生網格，SDF 的縮放照當下的 lossyScale 算）；
        /// 藏著的框、舊的藏法停用的字也標：顯示時照樣是新的縮放。
        /// 對齊像素的位置與粗細也看縮放，那要重排：縮放在快取的比對裡，下一輪重算（最多 0.25 秒）就重排。
        /// </summary>
        static void CheckScale(Layer layer)
        {
            float y = layer.Rt.lossyScale.y;
            if (Mathf.Abs(y - layer.ScaleY) <= 0.0001f) return;
            layer.ScaleY = y;
            foreach (var l in layer.Labels)
            {
                MarkTexts(l.Info);
                MarkTexts(l.Name);
            }
        }

        /// <summary>
        /// 圖層現在的縮放（CheckScale）與原點，擺框時對齊像素用（TextRules.Corner）。每幀每個顯示中的圖層一次，每個框就只要算數字、不用再換算座標；
        /// 重算時第一次用到這個圖層也叫一次（這一輪擺的框用當下的位置）。
        /// </summary>
        static void ReadPixels(Layer layer)
        {
            CheckScale(layer);
            layer.Origin = layer.Rt.position;
        }

        static void MarkTexts(Box box)
        {
            if (box == null || box.Go == null) return;
            foreach (var t in box.Texts)
                if (t != null) t.havePropertiesChanged = true;
        }

        /// <summary>
        /// 宿主節點：從物品往上，最近一個開著遮罩（RectMask2D.enabled）的 TreeNodeRender；先碰到視窗根節點（window 不是 null）就用它；
        /// 都沒有（不在視窗裡）就用最上層的 TreeNodeRender。
        /// </summary>
        static Transform FindHost(GameItemElement item)
        {
            var h = item.handler;
            if (h == null) return null;
            Transform t = h.transform.parent, last = null;
            while (t != null)
            {
                var node = t.GetComponent<TreeNodeRender>();
                if (node == null) break;
                var mask = node.mask;
                if (mask != null && mask.enabled) return t;
                if (node.window != null) return t;
                last = t;
                t = t.parent;
            }
            return last;
        }

        /// <summary>物品在宿主底下的那個子節點（物品 handler 的祖先，父節點就是宿主）。</summary>
        static Transform Branch(GameItemElement item, Transform host)
        {
            var h = item.handler;
            if (h == null) return null;
            for (Transform t = h.transform; t != null; t = t.parent)
                if (t.parent == host) return t;
            return null;
        }

        static Layer GetLayer(Transform host)
        {
            int id = host.GetInstanceID();
            if (_layers.TryGetValue(id, out var layer) && layer.Go != null) return layer;
            long t0 = _detail != null ? Perf.Now() : 0; // 畫標籤細項的「新建」
            var go = new GameObject("ItemQuickInfo_Layer");
            go.transform.SetParent(host, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            // 整塊都不接滑鼠：TMP 用到備用字型時會自己長出子網格（raycastTarget 預設開），用 CanvasGroup 一併蓋掉（交易所預覽審查發現）；
            // 決定 402 起整個圖層不用畫時也用它的透明度藏
            var group = HideGroup(go);
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            // 我們自己的遮罩：建任何框之前掛上，之後建的框、字最近的遮罩就是它（不算在遊戲儲存區的遮罩底下）。
            // 上層沒有開著的遮罩時不掛（框本來就不被檢查，掛了反而多；LabelClipMask.HasMaskAbove），Mask 是 null，用到的地方都看 null
            LabelClipMask mask = null;
            if (LabelClipMask.HasMaskAbove(go.transform))
            {
                mask = go.AddComponent<LabelClipMask>();
                mask.Setup();
            }
            // SweptEpoch 記下掛上時（OnEnable 已經換過一代）的世代號：這時還沒有框，不用掃
            layer = new Layer { Go = go, Rt = rt, Group = group, Mask = mask, SweptEpoch = mask != null ? mask.Epoch : 0, ScaleY = rt.lossyScale.y };
            _layers[id] = layer;
            if (_detail != null) _detail.Created(Perf.Now() - t0);
            return layer;
        }

        /// <summary>
        /// 名稱框的 pivot：Top (0.5,1) 對齊物品上緣的中點、往下長；Center (0.5,0.5) 對齊物品的中心、換行時上下各長一半；
        /// Bottom (0.5,0) 對齊物品下緣的中點、往上長（1.14.0）。（InfoBox 時名稱在資訊框裡，不會叫這裡；照 Top 回。）
        /// </summary>
        static Vector2 NamePivot(NamePlace place) => place switch
        {
            NamePlace.Center => new Vector2(0.5f, 0.5f),
            NamePlace.Bottom => new Vector2(0.5f, 0f),
            _ => new Vector2(0.5f, 1f),
        };

        /// <summary>資訊框的 pivot：左下角 (0,0) 往上長；左上角 (0,1) 往下長。</summary>
        static Vector2 InfoPivot(bool top) => top ? new Vector2(0f, 1f) : Vector2.zero;

        /// <summary>
        /// 同一個名稱框會在 Top、Center、Bottom 之間換（按鍵前後名稱位置不同）：pivot 跟著這一輪的位置設。沒變就不設（改 pivot 會讓畫布重排）；
        /// 位置由接著的 Place 照新的 pivot 擺（每幀都設 localPosition，沒有「位置已經對了」的快取，不用另外清）。
        /// </summary>
        static void SetNamePivot(Box box, NamePlace place) => SetPivot(box, NamePivot(place));

        /// <summary>框的 pivot 沒變就不設（改 pivot 會讓畫布重排）：名稱框（SetNamePivot）與資訊框共用。</summary>
        static void SetPivot(Box box, Vector2 p)
        {
            if (box.Rt.pivot != p) box.Rt.pivot = p;
        }

        /// <summary>黑底的框。pivot：資訊框 (0,0) 對齊物品左下角、左上角時 (0,1)（InfoPivot）；名稱框見 NamePivot。</summary>
        static Box NewBox(Layer layer, Vector2 pivot)
        {
            long t0 = _detail != null ? Perf.Now() : 0; // 畫標籤細項的「新建」
            var go = new GameObject("ItemQuickInfo_Label");
            go.transform.SetParent(layer.Rt, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = pivot;
            var bg = go.AddComponent<Image>(); // 沒有 sprite 的 Image 畫成實心的顏色；alpha 由 SetBack 照設定上
            bg.color = BackColor;
            bg.raycastTarget = false;
            bg.canvasRenderer.cullTransparentMesh = true;
            var box = new Box { Go = go, Rt = rt, Group = HideGroup(go), Mask = layer.Mask, Back = bg };
            if (_detail != null) _detail.Created(Perf.Now() - t0);
            return box;
        }

        /// <summary>
        /// 框的黑底的 alpha（資訊框不透明度）：和排版分開套，和上次一樣就不動（每輪只比一個值；排版的快取 Key、FillSingleName 的比對不用加它，
        /// 拖滑桿時下一輪重算就換上、不重排）。0 時停用這張 Image（省一次繪製），框的大小、字照舊；字本身一直不透明。
        /// </summary>
        static void SetBack(Box box, byte alpha)
        {
            if (box.BackAlpha == alpha || box.Back == null) return;
            var c = BackColor;
            c.a = alpha;
            box.Back.color = c;
            bool on = alpha > 0;
            if (box.Back.enabled != on) box.Back.enabled = on;
            box.BackAlpha = alpha;
        }

        /// <summary>
        /// 資訊框（名稱畫在 InfoBox 時也含名稱那行）：先照物品寬度選排法（Rules.ChooseForm：長短不同的行放不下就整個換短前綴，
        /// 有前綴的行還放不下就拆兩行；熱度接綠字那行拆兩行以後數值還放不下時綠字再拆一行，名稱行與換了也不會變窄的行不算），
        /// 長名稱換行開著時名稱行再照物品寬度斷成幾行（都在框的最上面），
        /// 再排字。內距照名稱以外的行的字級算（只有名稱時照名稱的）。
        /// 排好的行再做一件只有充能器才有的事（用排好的行判斷）：整個資訊框加上上緣名稱框的高（nameHeight，Put 先排好名稱框；不在 Top 或
        /// 沒有名稱框是 0）比充能器高時改成兩顆一行（Rules.PairRechargerRows）。itemHeight＝物品外框的高（ItemSize）。
        /// 1.4.0 第⑥段的主成分那行換行決定 178 拿掉了；1.12.0 液體名稱寫回來：名稱和純度同一行（Line.LiquidPair）放不下時
        /// 選完排法以後拆成兩行（Rules.SplitLiquidNames，只看那一行），真的拆了才讓拆出來的名稱那段跟著「長文字換行」（Line.Wraps，下面的 WrapInfoLines；
        /// 同一行的那種本身不標 Wraps，第一段審查後改的）。
        /// 有格式標籤的行（Line.RichText：電那行的錢「-6₡」，動物好幾種顏色的行）量字寬時打開格式標籤
        /// （ChooseFormFor；魚苗的天數接 HP 時長短不同、會在那裡量），畫的時候也只有那幾行打開（SetRows，框寬照打開的狀態量）。
        /// </summary>
        static void FillInfo(Layer layer, Box box, List<Line> lines, LabelStyle style, float itemWidth, float itemHeight, float nameHeight)
        {
            // 只有名稱一行（未顯示時選 BottomLeft 的常駐名稱、只有名稱的箱子）：排法不看物品寬度（名稱行不算進 ChooseForm），
            // 走不組 Key 的那條，內容沒變時不配置（常駐時每 0.25 秒一次）
            if (lines.Count == 1 && lines[0].IsName)
            {
                FillSingleName(layer, box, lines[0], style, itemWidth, 0f, false, false);
                return;
            }
            string key = Key(lines, style, layer.ScaleY, itemWidth, itemHeight, nameHeight, out bool recharger, out bool wraps);
            if (key == box.Key)
            {
                if (_detail != null) _detail.Kept(PutPart.Info); // 畫標籤細項的「沿用」（組 Key 的時間算在其他）
                return;
            }
            // 畫標籤細項的「重排」：從這裡到排好，扣掉途中新建的 TMP
            long t0 = 0, mark = 0;
            if (_detail != null)
            {
                t0 = Perf.Now();
                mark = _detail.NewTicks;
            }
            // 排版成功才記下內容；中途出錯時清掉，下一輪重排（第一版先記下，出錯後一直跳過、標籤壞著，審查發現）
            box.Key = null;
            // 兩欄的行（槍的六項）：先量三行第一欄最寬的寬、把分隔換成 <pos>，下面的長短判斷（ChooseForm）與框寬才照對齊後的寬算。
            // 只有真的有這種行才叫（建量字的閉包）；換好的行沒有分隔，Key 照舊用換之前的內容比
            if (Rules.HasColumnsLine(lines))
            {
                // 槍的口徑和大小同一行比物品寬時先拆成兩行，免得它害六項整框換短前綴（Rules.SplitWideColumns）
                if (!float.IsInfinity(itemWidth) && Rules.HasSplittableColumns(lines))
                    lines = SplitColumnsFor(layer, lines, itemWidth - 2f * Rules.Padding(lines, style.InfoSize, style.NameSize), style);
                lines = AlignColumnsFor(layer, lines, style);
                if (layer.Measure != null) layer.Measure.text = ""; // 量完清掉，不畫出東西
            }
            // 放不放得下照沒對齊像素的內距算（SetRows 畫的時候才對齊）：每種解析度選的排法、寫的字才會一樣
            float pad = Rules.Padding(lines, style.InfoSize, style.NameSize);
            var form = LabelForm.Normal;
            List<string> nameLines = null;
            bool measured = !float.IsInfinity(itemWidth);
            if (measured)
            {
                float available = itemWidth - 2f * pad;
                form = ChooseFormFor(layer, lines, available, style.Font, style.InfoSize);
                // 液體名稱和純度同一行放不下時拆兩行：只看那一行自己，不經過 ChooseForm（不牽連同一框有前綴的行）、不看「長文字換行」。
                // 只有真的有這種行才叫（建量字的閉包）
                if (Rules.HasLiquidPair(lines))
                {
                    var split = SplitLiquidFor(layer, lines, available, style);
                    // 真的拆了（回傳新的清單）：拆出來的名稱那段（Line.Wrapping）跟著「長文字換行」，下面才叫 WrapInfoLines。
                    // 液體那行本身不標 Wraps（沒拆時整行放得下，不用再量一次）；拆不拆只看那一行、物品寬與字級，這些都在 Key 裡，快取照舊對。
                    // 短名表的液體拆出來的名稱那段不換行（Line.NameWraps）：WrapInfoLines 走一遍找不到要換的行，照原樣回來
                    if (!ReferenceEquals(split, lines)) wraps = true;
                    lines = split;
                }
                // 長名稱換行：名稱行（只有第一行會是）用名稱的字級量；ChooseForm 照舊不把名稱算進判斷
                if (style.WrapNames)
                    foreach (var l in lines)
                        if (l.IsName)
                        {
                            nameLines = WrapNameLines(layer, l.Text, available, style.Font, style.NameSize);
                            break;
                        }
            }
            var rows = Rules.WithWrappedName(Rules.Rows(lines, form), nameLines);
            // 資訊框裡比物品寬的行（Line.Wraps：DNA 資料碟的特性、螢光莓的品質）跟著「長名稱換行」換行，往上長、不往右伸。
            // 只有真的有這種行才叫（建量字的閉包；Key 走行時順便記了有沒有）
            if (measured && style.WrapNames && wraps) rows = WrapInfoLines(layer, rows, itemWidth - 2f * pad, style.Font, style.InfoSize);
            if (measured)
            {
                // 只有真的有充能器電池的行才叫：這個方法建一個量字的閉包，其他物品重排時不配置（Key 走行時順便記了有沒有）
                if (recharger) rows = PairRechargerFor(layer, rows, style, pad, nameHeight, itemWidth, itemHeight);
                if (layer.Measure != null) layer.Measure.text = ""; // 量完清掉，不畫出東西（只有名稱時沒有量）
            }
            SetRows(layer, box, rows, style, pad, false);
            box.Key = key;
            if (_detail != null) _detail.Relayout(PutPart.Info, Perf.Now() - t0, mark);
        }

        /// <summary>
        /// 量字的 lambda 包在這兩個小方法裡，不寫在 FillInfo、FillSingleName 本體：lambda 捕捉了參數（layer、字型、字級），
        /// 編譯器會在方法一進來就建閉包物件（比快取比對、return 還早），寫在本體的話常駐名稱每 0.25 秒每個名稱都配置一次（2026-11-16 審查發現，
        /// 1.1.0 起 FillInfo 就這樣）。搬到這裡以後只有真的要重排時才配置。
        /// </summary>
        static LabelForm ChooseFormFor(Layer layer, List<Line> lines, float available, TMP_FontAsset font, float size) =>
            Rules.ChooseForm(lines, available, (s, rich) => MeasureWidth(layer, s, font, size, rich));

        /// <summary>長名稱換行的量法：用名稱的字級量。不寫在呼叫端本體的原因見 ChooseFormFor。</summary>
        static List<string> WrapNameLines(Layer layer, string text, float available, TMP_FontAsset font, float size) =>
            Rules.WrapName(text, available, s => MeasureWidth(layer, s, font, size));

        /// <summary>
        /// 資訊框裡要換行的行（Line.Wraps）的量法：用資訊框的字級量，有格式標籤的行打開格式標籤量。不寫在呼叫端本體的原因見 ChooseFormFor。
        /// </summary>
        static List<Line> WrapInfoLines(Layer layer, List<Line> rows, float available, TMP_FontAsset font, float size) =>
            Rules.WithWrappedLines(rows, available, (s, rich) => MeasureWidth(layer, s, font, size, rich));

        /// <summary>
        /// 兩欄的行對齊（Rules.AlignColumns）的量法：用資訊框的字級、打開格式標籤量第一欄，兩欄之間空 Rules.ColumnGapRatio 個字級。
        /// 不寫在呼叫端本體的原因見 ChooseFormFor。
        /// </summary>
        static List<Line> AlignColumnsFor(Layer layer, List<Line> lines, LabelStyle style) =>
            Rules.AlignColumns(lines, style.InfoSize * Rules.ColumnGapRatio, (s, rich) => MeasureWidth(layer, s, style.Font, style.InfoSize, rich));

        /// <summary>
        /// 口徑和大小同一行放不下時拆兩行（Rules.SplitWideColumns）的量法：和 ChooseFormFor、AlignColumnsFor 一樣。不寫在呼叫端本體的原因見 ChooseFormFor。
        /// </summary>
        static List<Line> SplitColumnsFor(Layer layer, List<Line> lines, float available, LabelStyle style) =>
            Rules.SplitWideColumns(lines, available, style.InfoSize * Rules.ColumnGapRatio, (s, rich) => MeasureWidth(layer, s, style.Font, style.InfoSize, rich));

        /// <summary>
        /// 液體名稱和純度同一行放不下時拆兩行（Rules.SplitLiquidNames）的量法：用資訊框的字級量。不寫在呼叫端本體的原因見 ChooseFormFor。
        /// </summary>
        static List<Line> SplitLiquidFor(Layer layer, List<Line> lines, float available, LabelStyle style) =>
            Rules.SplitLiquidNames(lines, available, (s, rich) => MeasureWidth(layer, s, style.Font, style.InfoSize, rich));

        /// <summary>充能器的電池兩顆一行的量法：用資訊框的字級量兩顆一行的寬。不寫在呼叫端本體的原因見 ChooseFormFor。</summary>
        static List<Line> PairRechargerFor(Layer layer, List<Line> rows, LabelStyle style, float pad, float nameHeight, float itemWidth, float itemHeight) =>
            Rules.PairRechargerRows(rows, style.InfoSize, style.NameSize, pad, nameHeight, itemWidth, itemHeight,
                s => MeasureWidth(layer, s, style.Font, style.InfoSize));

        /// <summary>
        /// 名稱框的行（Rules.NameLinesAroundIcons：放不進圖示左邊時照左邊那段重新換行）的量法：用名稱的字級量。
        /// scale＝對齊像素用的縮放：名稱框給圖層的，內距與字寬用對齊以後的（SetRows 畫的那個），這裡斷好的框寬和 Place 閃開圖示時看的框寬是同一個，
        /// 才不會這裡算放得下、那裡又移到圖示下面。只有名稱的資訊框不閃圖示，給 0（不對齊，TextRules.Aligns）：和名稱＋資訊同一個框時（FillInfo）
        /// 斷的行一樣，每種解析度也一樣。
        /// 不寫在呼叫端本體的原因見 ChooseFormFor。
        /// </summary>
        static List<string> NameLines(Layer layer, string text, float itemWidth, float pad, float iconWidth, bool rewrap,
                                      TMP_FontAsset font, float size, float scale, out bool narrowed) =>
            Rules.NameLinesAroundIcons(text, itemWidth, TextRules.Pad(pad, scale), iconWidth, rewrap,
                s => TextRules.Up(MeasureWidth(layer, s, font, size), scale), out narrowed);

        /// <summary>
        /// 名稱框（名稱畫在 Top、Center）：字級照名稱文字大小，內距也照它；長名稱換行開著時可能是幾行，每一行置中（框的 pivot 也是水平置中；
        /// 使用者選的示意圖）。資訊框裡的名稱照舊靠左（FillInfo）。iconWidth＝同一輪右上角圖示框的寬、hasInfo＝這一輪這個物品有沒有資訊框。
        /// </summary>
        static void FillName(Layer layer, Box box, Line name, LabelStyle style, float itemWidth, float iconWidth, bool hasInfo) =>
            FillSingleName(layer, box, name, style, itemWidth, iconWidth, hasInfo, true);

        /// <summary>
        /// 只有名稱的框（Top、Center 的名稱框、InfoBox 時只有名稱的資訊框）。排出來只看字、顏色、名稱字級、字型、縮放、文字粗細，長名稱換行開著時再加物品寬度
        /// （內距、框高照名稱字級），所以直接和上次的這幾個比，一樣就不重排、不量、不斷行、不組 Key、不配置：常駐的名稱不按鍵也每 0.25 秒
        /// 對每個名稱叫一次，每次配置會累積成週期性的 GC 卡頓。換行關著時物品寬度記成 0、不看，只比字、顏色、字級、字型、縮放、文字粗細。
        /// 換行開著、名稱比物品寬時斷成幾行（Rules.WrapName），每一行都是名稱色、名稱字級。
        /// 完整資訊、有資訊框、Top、換行開著、右上角有圖示時（Rules.RewrapsAroundIcons），照物品寬斷好的名稱放不進圖示左邊就照左邊那段重新斷
        /// （Rules.NameLinesAroundIcons）：這時圖示框的寬也影響排法，記進 NameIcons 一起比（圖示一個↔兩個↔沒有時重排；
        /// 其他情況記 0、不看，常駐時圖示變了不重排）。是不是斷窄了記在 Narrowed（Place 照它在左邊那段置中）。
        /// 只有 NameIcons 不一樣時（總是顯示名稱開著、按下放開 Tab），上次沒斷窄而且這一輪也不會換行的就沿用（Rules.KeepsNameLines，
        /// 用排好的名稱框寬判斷），只改記下的 NameIcons，不量、不重排。
        /// 快取的規則和 FillInfo 一樣：排之前先清掉 Key、排版成功才記下，出錯時留著 null 下一輪重排。
        /// Key 換成別的內容（完整資訊的 Key）時這裡的欄位自動失效（只有 Key 是 SingleNameKey 時才比）。
        /// center＝每一行置中（名稱框）或靠左（資訊框）：同一個框一直是同一種（名稱框和資訊框不會互換），所以不放進快取比對。
        /// 本體不能有 lambda（見 ChooseFormFor），離線測試擋。
        /// </summary>
        static void FillSingleName(Layer layer, Box box, Line name, LabelStyle style, float itemWidth, float iconWidth, bool hasInfo, bool center)
        {
            bool wrap = style.WrapNames;
            int width = wrap ? WidthKey(itemWidth) : 0;
            // 名稱在資訊框的對邊才斷窄（2026-12-25 審查後；資訊框位置改了，rewrap 跟著變，NameIcons 的比對讓下一輪重排）
            bool rewrap = Rules.RewrapsAroundIcons(style.FullInfo, hasInfo, style.Place, wrap, iconWidth, style.InfoCorner);
            int icons = rewrap ? WidthKey(iconWidth) : 0;
            int scale = TextRules.ScaleKey(layer.ScaleY);
            bool same = ReferenceEquals(box.Key, SingleNameKey) && box.NameText == name.Text && box.NameColor == name.Color
                && box.NameSize == style.NameSize && ReferenceEquals(box.NameFont, style.Font)
                && box.NameWrap == wrap && box.NameWidth == width && box.NameScale == scale && box.NameWeight == style.Weight;
            // 畫標籤細項：快取比對就回去的（含只記下新的圖示框寬的那條）算「沿用」，照它是名稱框還是資訊框數
            if (same && box.NameIcons == icons)
            {
                if (_detail != null) _detail.Kept(center ? PutPart.Name : PutPart.Info);
                return;
            }
            if (same && Rules.KeepsNameLines(box.Narrowed, rewrap, itemWidth, box.Rt.sizeDelta.x, iconWidth))
            {
                box.NameIcons = icons; // 排好的行和這一輪要排的一樣（照物品寬斷、不換行），只記下新的圖示框寬
                if (_detail != null) _detail.Kept(center ? PutPart.Name : PutPart.Info);
                return;
            }
            // 畫標籤細項的「重排」：從這裡到排好，扣掉途中新建的 TMP
            long t0 = 0, mark = 0;
            if (_detail != null)
            {
                t0 = Perf.Now();
                mark = _detail.NewTicks;
            }
            box.Key = null;
            box.Narrowed = false;
            _single.Clear();
            _single.Add(name);
            bool narrowed = false;
            try
            {
                float pad = Rules.Padding(_single, style.InfoSize, style.NameSize);
                if (wrap && !float.IsInfinity(itemWidth))
                {
                    var parts = NameLines(layer, name.Text, itemWidth, pad, iconWidth, rewrap, style.Font, style.NameSize, center ? layer.ScaleY : 0f, out narrowed);
                    if (layer.Measure != null) layer.Measure.text = ""; // 量完清掉，不畫出東西
                    if (parts.Count > 1)
                    {
                        _single.Clear();
                        foreach (var s in parts) _single.Add(new Line(s, name.Color));
                    }
                }
                SetRows(layer, box, _single, style, pad, center);
            }
            finally { _single.Clear(); }
            box.NameText = name.Text;
            box.NameColor = name.Color;
            box.NameSize = style.NameSize;
            box.NameFont = style.Font;
            box.NameWrap = wrap;
            box.NameWidth = width;
            box.NameScale = scale;
            box.NameWeight = style.Weight;
            box.NameIcons = icons;
            box.Narrowed = narrowed;
            box.Key = SingleNameKey;
            if (_detail != null) _detail.Relayout(center ? PutPart.Name : PutPart.Info, Perf.Now() - t0, mark);
        }

        /// <summary>物品寬度比對用的整數（0.01 單位四捨五入，和 Key 一樣；拿不到寬度時是 -1）：浮點數的小誤差不會每輪重排。</summary>
        static int WidthKey(float itemWidth) => float.IsInfinity(itemWidth) ? -1 : Mathf.RoundToInt(itemWidth * 100f);

        /// <summary>
        /// 排字：一行一個 TMP（一行一種顏色、行高自己控制），名稱行的字級照名稱文字大小、其他照文字大小，行高都是字級的 1.15 倍。
        /// 框寬照最寬那行實際的寬度：先定框、設字，再用不帶字串的 GetPreferredValues 量（量的是繁中 mod 轉換後的字；
        /// 官方格式寫法.md「和繁中 mod 共存」）。
        /// center：每一行在框裡水平置中（Top、Center 的名稱框，長名稱換行後的多行），不然靠左。每一行的寬都是框的內寬（加 1 的餘裕），
        /// 置中時往左挪半個餘裕，一行時置中和靠左畫在同一個位置。
        /// 對齊像素（TextRules）：內距、框寬、行高都換成整數像素的長度，每一行的基線自己算（TextRules.Baseline），TMP 的垂直對齊用 Baseline
        /// （基線放在這一行的 rect 正中間）：用垂直置中的話基線要看那一行用到的字型與圖示的上下緣，備用字型的中文名稱、錢的圖示會和別行差半個像素。
        /// 字的材質照「文字粗細」與這一行在畫面上的大小（TextMaterials）。
        /// </summary>
        static void SetRows(Layer layer, Box box, List<Line> rows, LabelStyle style, float pad, bool center)
        {
            while (box.Texts.Count < rows.Count) box.Texts.Add(NewText(box.Rt));
            var align = center ? TextAlignmentOptions.Baseline : TextAlignmentOptions.BaselineLeft;
            float width = 0f;
            float scale = layer.ScaleY;
            box.PlainHeight = Rules.BoxHeight(rows, style.InfoSize, style.NameSize, pad);
            pad = TextRules.Pad(pad, scale);
            // 行首的性別符號（1.6.0 第 ② 段，LineKind.Male／Female）：那一行的字往右讓出 sexAdvance，框寬也算進去（只在資訊框，名稱框不會有）
            int sexRow = -1;
            float sexAdvance = 0f;
            for (int i = 0; i < box.Texts.Count; i++)
            {
                var t = box.Texts[i];
                bool used = i < rows.Count;
                if (t.gameObject.activeSelf != used) t.gameObject.SetActive(used);
                if (!used) continue;
                float size = Rules.RowSize(rows[i], style.InfoSize, style.NameSize);
                if (t.alignment != align) t.alignment = align;
                if (t.font != style.Font) t.font = style.Font;
                // 換字型時 TMP 會換回字型自己的材質，所以在換字型後面設
                var mat = TextMaterials.For(style.Font, TextRules.Thickness(style.Weight, size, scale));
                if (t.fontSharedMaterial != mat) t.fontSharedMaterial = mat;
                // 格式標籤只在 mod 自己組的行打開（錢那行，動物好幾種顏色的行，Line.RichText）；
                // 物件池重用時切回關著，玩家取的名稱照字面顯示
                bool rich = rows[i].RichText;
                if (t.richText != rich) t.richText = rich;
                t.fontSize = size;
                t.color = ColorOf(rows[i].Color);
                t.rectTransform.sizeDelta = new Vector2(10000f, size * Rules.LineHeightRatio);
                t.text = rows[i].Text;
                float w = t.GetPreferredValues(10000f, 0f).x;
                var kind = rows[i].Kind;
                if (sexRow < 0 && !center && (kind == LineKind.Male || kind == LineKind.Female))
                {
                    sexRow = i;
                    sexAdvance = IconArt.SexAdvance(kind == LineKind.Female, size, !string.IsNullOrEmpty(rows[i].Text));
                    w += sexAdvance;
                }
                width = Mathf.Max(width, w);
            }
            width = TextRules.Up(width, scale);
            // 最後一行在最下面：從下往上疊
            float y = pad;
            for (int i = rows.Count - 1; i >= 0; i--)
            {
                float size = Rules.RowSize(rows[i], style.InfoSize, style.NameSize);
                float h = TextRules.Snap(size * Rules.LineHeightRatio, scale);
                float baseline = y + TextRules.Baseline(size, scale, TextRules.HasCjk(rows[i].Text));
                var rt = box.Texts[i].rectTransform;
                float shift = i == sexRow ? sexAdvance : 0f;
                rt.sizeDelta = new Vector2(width + 1f - shift, h);
                rt.anchoredPosition = new Vector2((center ? pad - 0.5f : pad) + shift, baseline - h * 0.5f);
                // 符號跟著這一行的字：照基線往回推行的下緣（IconArt.SexBaselineRatio），行高用沒對齊的，字被移了多少符號就移多少
                if (i == sexRow) PlaceSex(box, rows[i].Kind == LineKind.Female, size, pad, baseline - size * IconArt.SexBaselineRatio, size * Rules.LineHeightRatio);
                y += h;
            }
            if (sexRow < 0 && box.Sex != null && box.Sex.enabled) box.Sex.enabled = false;
            box.Rt.sizeDelta = new Vector2(width + 2f * pad, y + pad);
        }

        /// <summary>
        /// 行首的 ♂ ♀：框裡一張 Image（用到時才建、物件池重用時換圖），左邊貼內距、在那一行的高度裡置中再往下移字級的 5%（IconArt.SexDrop），
        /// 大小照字級（IconArt.SexWidth／SexHeight：整數倍放大，Point 取樣不掉像素）。不接滑鼠（圖層的 CanvasGroup 本來就擋，raycastTarget 也關）。
        /// </summary>
        static void PlaceSex(Box box, bool female, float fontSize, float pad, float rowY, float rowHeight)
        {
            if (box.Sex == null)
            {
                long t0 = _detail != null ? Perf.Now() : 0; // 畫標籤細項的「新建」（在重排的途中，重排照 mark 扣掉）
                var go = new GameObject("Sex");
                go.transform.SetParent(box.Rt, false);
                var rt = go.AddComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.pivot = Vector2.zero;
                box.Sex = go.AddComponent<Image>();
                box.Sex.raycastTarget = false;
                box.Sex.canvasRenderer.cullTransparentMesh = true;
                if (_detail != null) _detail.Created(Perf.Now() - t0);
            }
            var sprite = SexSprite(female);
            if (box.Sex.sprite != sprite) box.Sex.sprite = sprite;
            float w = IconArt.SexWidth(female, fontSize), h = IconArt.SexHeight(fontSize);
            var srt = box.Sex.rectTransform;
            srt.sizeDelta = new Vector2(w, h);
            // 置中再往下移一點（IconArt.SexDrop：行框下面留了下降部的空間，字的中心比行框中心低）
            srt.anchoredPosition = new Vector2(pad, rowY + (rowHeight - h) * 0.5f - IconArt.SexDrop(fontSize));
            if (!box.Sex.enabled) box.Sex.enabled = true;
        }

        /// <summary>♂ ♀ 的 Sprite（IconArt 的像素、PixelSprite：Point、不壓縮、不 mipmap、不隨換場景卸載）。所有框共用；被卸載了（== null）就重建。</summary>
        static Sprite SexSprite(bool female)
        {
            if (female)
            {
                if (_femaleSprite == null) _femaleSprite = PixelSprite(IconArt.Female, "ItemQuickInfo_Female");
                return _femaleSprite;
            }
            if (_maleSprite == null) _maleSprite = PixelSprite(IconArt.Male, "ItemQuickInfo_Male");
            return _maleSprite;
        }

        /// <summary>
        /// 量一行字的寬（資訊行用文字大小的字級、長名稱換行用名稱的字級）：用圖層的量字 TMP（第一次用到時建；圖層這時是啟用的，Awake 會跑），
        /// 量法同 SetRows。字是透明的，量完由 FillInfo、FillSingleName 清掉。
        /// rich＝這行有格式標籤（Line.RichText：電那行的錢，動物好幾種顏色的行）：打開格式標籤量（量到的是圖示與字的寬，不是標籤原文的寬）；其他行關著量。
        /// </summary>
        static float MeasureWidth(Layer layer, string text, TMP_FontAsset font, float size, bool rich = false)
        {
            if (layer.Measure == null)
            {
                layer.Measure = NewText(layer.Rt);
                layer.Measure.gameObject.name = "Measure";
                layer.Measure.color = new Color32(0, 0, 0, 0);
                // 永遠看不到（字色透明、量完清掉）：不算在我們的遮罩底下，遮罩每幀少檢查一個。maskable 只標材質，
                // 要再 RecalculateClipping 才離開名單；之後啟用、換父物件時 Unity 照 maskable 判斷，不會再加回去
                layer.Measure.maskable = false;
                layer.Measure.RecalculateClipping();
            }
            var t = layer.Measure;
            if (t.font != font) t.font = font;
            if (t.richText != rich) t.richText = rich;
            t.fontSize = size;
            t.rectTransform.sizeDelta = new Vector2(10000f, size * Rules.LineHeightRatio);
            t.text = text;
            return t.GetPreferredValues(10000f, 0f).x;
        }

        /// <summary>
        /// 一行的 TMP（SetRows 補的、量字用的）。記畫標籤細項時算「新建」：它是在重排的途中建的，重排扣掉這段（PutDetail.Relayout）。
        /// </summary>
        static TextMeshProUGUI NewText(RectTransform parent)
        {
            long t0 = _detail != null ? Perf.Now() : 0;
            var t = NewTextCore(parent);
            if (_detail != null) _detail.Created(Perf.Now() - t0);
            return t;
        }

        static TextMeshProUGUI NewTextCore(RectTransform parent)
        {
            var go = new GameObject("Line");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.raycastTarget = false;
            // 不每幀看縮放：框一直開著以後，TMP 每幀在 TMP_UpdateManager 讀 lossyScale；縮放變了由 CheckScale 叫它重新算。
            // 設下去時 TMP 從更新清單拿掉自己（List.Remove，一次 O(N)），只在新建時一次
            t.isTextObjectScaleStatic = true;
            t.canvasRenderer.cullTransparentMesh = true;
            // 關掉 rich text 與控制字元的解析：箱子、機器的名稱是玩家自己打的字（遊戲的提示框不跳脫，<color> 會生效），
            // 這裡照字面顯示，改不到我們的排版。只有 mod 自己組的行（Line.RichText：錢那行、動物好幾種顏色的行）在 SetRows 打開
            t.richText = false;
            t.parseCtrlCharacters = false;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Overflow;
            t.alignment = TextAlignmentOptions.BaselineLeft; // 左對齊、基線在 rect 正中間（SetRows 照它擺）
            t.margin = Vector4.zero;
            return t;
        }

        /// <summary>
        /// 物品在畫面上佔的範圍（圖層座標的外接矩形）。用 rotator 不用 middle：遊戲旋轉物品時（GameItemElement.ApplyRectTransform）
        /// 只轉 rotator（和 middle 一樣大，以角落為軸轉 90 度的倍數、翻轉用 scale -1），middle 照舊是沒轉過的寬高、對齊左上角，
        /// 轉 90 度的 2×3 機器拿 middle 擺框，資訊框會掉到 3 格深的位置、名稱偏左半格（2026-11-08 實機截圖 20261108230950）。
        /// rotator 四個角的外接矩形就是看到的物品；沒轉的物品兩者一樣。沒有 rotator 時退回 middle；都沒有回 false。
        /// </summary>
        static bool ItemRect(Layer layer, GameItemElement item, out float minX, out float minY, out float maxX, out float maxY)
        {
            minX = minY = maxX = maxY = 0f;
            // Unity 的 null 判斷（?? 不認已銷毀的物件；GPT 審查 2026-12-03 #5）
            var node = item.rotator != null ? item.rotator : item.middle;
            if (node == null) return false;
            node.rectTransform.GetWorldCorners(_corners);
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = layer.Rt.InverseTransformPoint(_corners[i]);
                if (i == 0 || p.x < minX) minX = p.x;
                if (i == 0 || p.x > maxX) maxX = p.x;
                if (i == 0 || p.y < minY) minY = p.y;
                if (i == 0 || p.y > maxY) maxY = p.y;
            }
            return true;
        }

        /// <summary>
        /// 物品在圖層座標裡的寬與高（寬給放不下判斷、長名稱換行；高給充能器的兩顆一行判斷）。轉過的物品是轉過以後的
        /// （外接矩形，見 ItemRect）。拿不到時兩個都是無限大（不限制寬度、不換兩顆一行）。
        /// </summary>
        static void ItemSize(Layer layer, GameItemElement item, out float width, out float height)
        {
            if (ItemRect(layer, item, out float minX, out float minY, out float maxX, out float maxY))
            {
                width = maxX - minX;
                height = maxY - minY;
            }
            else width = height = float.PositiveInfinity;
        }

        /// <summary>
        /// 這一輪資訊框的行裡有模組的行（加成 LineKind.ModuleBonus，效果 LineKind.ModuleEffect）：
        /// 只有效果、沒有加成行（自學習演算法的模組一開始三項都是 0）時也擺到那一塊、照那一塊的寬換行。
        /// </summary>
        static bool HasModuleLine(List<Line> lines)
        {
            foreach (var l in lines)
                if (l.Kind == LineKind.ModuleBonus || l.Kind == LineKind.ModuleEffect) return true;
            return false;
        }

        /// <summary>
        /// 模組的形狀選一次那一塊（ModuleRules.LongestRow）：照遊戲的釘選圖示（GameItemElement.UpdatePinOverlay）的讀法，
        /// 在 modifiedShape 的 minX..maxX、minY..maxY 逐格叫 Get（全域座標：已經轉過、翻過，和畫面上的一樣；Get 是 GridShape 介面的預設方法），
        /// 不是 0 就算佔。記下這時的方向與翻轉，Place 比對用。讀不到形狀、格數不對、一格都沒佔時 HasBlock 是 false（照舊貼物品外框）。
        /// 格子讀進重用的 _cells，不配置記憶體（每幀的 Place 在物品轉向時也叫）。
        /// </summary>
        static void UpdateBlock(Label label)
        {
            label.HasBlock = false;
            var shape = label.Item.modifiedShape;
            if (shape == null) return;
            label.BlockOrientation = shape.orientation;
            label.BlockFlipped = shape.flipped;
            int w = shape.globalWidth, h = shape.globalHeight;
            if (w <= 0 || h <= 0 || w * h > MaxModuleCells) return;
            if (_cells.Length < w * h) _cells = new bool[w * h];
            int x0 = shape.minX, y0 = shape.minY;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    _cells[y * w + x] = shape.Get(x0 + x, y0 + y) != 0;
            label.HasBlock = ModuleRules.LongestRow(_cells, w, h, out label.Block);
        }

        /// <summary>
        /// 資訊框的 pivot 要放的那一點：左下角時是物品外框的左下角、左上角時（label.InfoTop）是左上角；
        /// 模組選得出那一塊時是那一塊的左下角或左上角（ModuleRules.BlockCorner，物品外框照格數切；選哪一塊的規則不變）。
        /// 每幀叫：物品在兩次重算之間轉向、翻轉了（方向或翻轉和選的時候不同）就重選那一塊，其他時候只算幾個數。
        /// </summary>
        static void InfoCorner(Label label, float minX, float minY, float maxX, float maxY, out float x, out float y)
        {
            x = minX;
            y = label.InfoTop ? maxY : minY;
            if (!label.Module) return;
            var shape = label.Item.modifiedShape;
            if (shape != null && (shape.orientation != label.BlockOrientation || shape.flipped != label.BlockFlipped)) UpdateBlock(label);
            if (!label.HasBlock) return;
            ModuleRules.BlockCorner(minX, minY, maxX, maxY, label.Block, out x, out float bottom, out float top, out _);
            y = label.InfoTop ? top : bottom;
        }

        /// <summary>
        /// 把框擺到物品上（ItemRect）：資訊框的左下角對齊物品的左下角（模組對齊形狀裡選到的那一塊的左下角，InfoCorner）；名稱框 Top 時上緣中點對齊物品上緣的中點，
        /// 疊到右上角的狀態圖示時閃開（Rules.DodgeIcons：左邊放得下就在物品左緣到圖示框左緣之間置中，放不下移到圖示下面；
        /// 用排好的名稱框寬判斷，這裡不換行；完整資訊、有資訊框時放不下的在 FillSingleName 已經照左邊那段斷窄、這裡在那段置中）；
        /// Center 時中心對齊物品的中心（旋轉過的物品也是外接矩形的中心）。
        /// 兩個框都在時接著排前後（Stack）：名稱這一輪為了圖示被移動（Rules.NameMoved：移到左邊那段、移到下面、在左邊那段換過行）、
        /// 而且和資訊框照這一幀的位置疊到時資訊框在上（Rules.InfoAboveName），不然名稱在上（照常置中的名稱疊到也是）。
        /// 兩個框的左下角都移到最近的整數像素（TextRules.Corner；框裡的行照整數像素排好了，SetRows）：1440p 一格不是整數像素，
        /// 物品本來就會落在小數。
        /// 名稱框的 pivot 在 Put 時已經照位置設好。每幀叫，只讀兩個框的 sizeDelta（只有名稱框時一個）、算幾個數，不配置記憶體。
        /// </summary>
        static void Place(Layer layer, Label label)
        {
            if (!ItemRect(layer, label.Item, out float minX, out float minY, out float maxX, out float maxY)) return;
            bool info = label.Info != null && label.Info.Used;
            // 資訊框的左下角（ix, ib）與框高（左上角時才讀 sizeDelta：左下角照舊不多讀）
            float ix = minX, ib = minY, ih = 0f;
            if (info)
            {
                InfoCorner(label, minX, minY, maxX, maxY, out ix, out float iy);
                ix = TextRules.Corner(ix, layer.Origin.x, layer.ScaleY);
                if (label.InfoTop)
                {
                    // 左上角：pivot (0,1)。對齊像素對的是框的左下角（TextRules.Corner），框高本來就是整數像素（SetRows），換算過去再換回來
                    ih = label.Info.Rt.sizeDelta.y;
                    ib = TextRules.Corner(iy - ih, layer.Origin.y, layer.ScaleY);
                    label.Info.Rt.localPosition = new Vector3(ix, ib + ih, 0f);
                }
                else
                {
                    ib = TextRules.Corner(iy, layer.Origin.y, layer.ScaleY);
                    label.Info.Rt.localPosition = new Vector3(ix, ib, 0f);
                }
            }
            if (label.Name != null && label.Name.Used)
            {
                var size = label.Name.Rt.sizeDelta;
                float x = (minX + maxX) * 0.5f, y;
                var dodge = NameDodge.None;
                bool bottom = label.Place == NamePlace.Bottom;
                if (label.Place == NamePlace.Center) y = (minY + maxY) * 0.5f;
                // 上方閃右上角、下方閃右下角的圖示（同一套，下方上下顛倒）
                else dodge = Rules.DodgeIcons(minX, maxX, bottom ? minY : maxY, size.x, label.IconWidth, out x, out y, label.Name.Narrowed, bottom);
                // 對齊的是框的左下角，從 pivot（Top 是上緣中點、Center 是中心、Bottom 是下緣中點，NamePivot）換算
                float below = label.Place == NamePlace.Center ? size.y * 0.5f : bottom ? 0f : size.y;
                x = TextRules.Corner(x - size.x * 0.5f, layer.Origin.x, layer.ScaleY) + size.x * 0.5f;
                y = TextRules.Corner(y - below, layer.Origin.y, layer.ScaleY) + below;
                label.Name.Rt.localPosition = new Vector3(x, y, 0f);
                if (info)
                {
                    // 名稱框（Top、Bottom；Center 時 dodge 是 None、沒斷窄，InfoAboveName 本來就回 false）、資訊框的左下角 (ix, ib)
                    // （物品或模組選到的那一塊的左下角、左上角換算過來的）
                    var box = label.Info.Rt.sizeDelta;
                    float nameBottom = y - below;
                    Stack(label, Rules.InfoAboveName(Rules.NameMoved(dodge, label.Name.Narrowed), x - size.x * 0.5f, x + size.x * 0.5f, nameBottom, nameBottom + size.y,
                                                     ix, ix + box.x, ib, ib + box.y));
                }
            }
        }

        static Color32 ColorOf(LineColor c) => c switch
        {
            LineColor.Red => Red,
            LineColor.Orange => Orange,
            LineColor.Name => NameColor,
            LineColor.NameBlue => NameColor,
            LineColor.Green => Green,
            LineColor.GameGreen => GameGreen,
            LineColor.GameRed => GameRed,
            LineColor.Grey => Grey,
            _ => White,
        };

        /// <summary>
        /// 排好的內容：字級（資訊、名稱）、字型、長名稱換行開關、縮放與文字粗細（對齊像素、加多粗）、物品寬度（影響長短、拆不拆、名稱怎麼斷）
        /// 與每行的字（長、短、拆開的前綴與數值）、顏色。名稱位置不用另外記：它決定名稱行在不在這個框裡，已經在行裡了。
        /// 要另外處理的行（Kind 不是 Normal）另外記種類，有格式標籤但種類不是 Rich 的（行首 ♂ ♀＋兩種顏色）另外記一個記號：打不打開格式標籤看它們；
        /// 數值分兩段的行（熱度接綠字，拆兩行以後數值還放不下時再拆成三行，LabelForm.SplitTail）另外記兩段；
        /// 排法（ChooseForm 的結果）是這些內容與物品寬度、字型、字級決定的，不用另外記；
        /// 有充能器的電池時再記物品的高與上緣名稱框的高，其他物品的 Key 和以前一樣。
        /// 順便回傳有沒有充能器電池（recharger）的行：FillInfo 只在有的時候才做兩顆一行（不建量字的閉包）。
        /// </summary>
        static string Key(List<Line> lines, LabelStyle style, float scale, float itemWidth, float itemHeight, float nameHeight, out bool recharger, out bool wraps)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(style.InfoSize).Append('|').Append(style.NameSize).Append('|').Append(style.Font != null ? style.Font.GetInstanceID() : 0).Append('|');
            sb.Append(style.WrapNames ? 'w' : '-').Append('|').Append(TextRules.ScaleKey(scale)).Append('|').Append((int)style.Weight).Append('|');
            if (float.IsInfinity(itemWidth)) sb.Append("inf");
            else sb.Append(Mathf.RoundToInt(itemWidth * 100f));
            recharger = false;
            wraps = false;
            foreach (var l in lines)
            {
                sb.Append('|').Append((int)l.Color).Append(l.Text).Append('\u0001').Append(l.Short).Append('\u0001').Append(l.Prefix).Append('\u0001').Append(l.Value);
                if (l.Kind != LineKind.Normal) sb.Append('\u0003').Append((int)l.Kind);
                // 數值分兩段的行（熱度接綠字）：拆兩行以後數值還放不下時再拆的兩段也進快取（分隔用控制字元 6）
                if (l.ValueTail != null) sb.Append((char)6).Append(l.ValueHead).Append((char)6).Append(l.ValueTail);
                // 液體名稱和純度同一行拆開時名稱那段換不換行（短名不換、認不得的全名照「長文字換行」）：同一個字兩種排法不同，也進快取（控制字元 7）
                if (l.NameWraps) sb.Append((char)7);
                // 有格式標籤但種類不是 Rich 的行（行首 ♂ ♀＋兩種顏色）：打不打開格式標籤也進快取（分隔用控制字元 5）
                if (l.RichText && l.Kind != LineKind.Rich) sb.Append((char)5);
                if (l.Kind == LineKind.RechargerBattery) recharger = true;
                // 換行的行：排法看物品寬度與「長名稱換行」，兩個本來就在 Key 裡；這裡只記哪一行會換（分隔用控制字元 4，名稱裡不會有）
                if (l.Wraps && !l.IsName)
                {
                    sb.Append((char)4);
                    wraps = true;
                }
            }
            if (recharger) sb.Append("|h").Append(WidthKey(itemHeight)).Append('|').Append(Mathf.RoundToInt(nameHeight * 100f));
            return sb.ToString();
        }
    }
}
