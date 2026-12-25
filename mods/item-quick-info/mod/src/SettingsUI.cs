using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 店內設定視窗、設定鈕、第一次進店的提示（做法照視窗群組的群組清單 GroupList）。
    /// 外觀是米色：框架的機器樣式建好以後由 SettingsSkin 重新上色（金屬框、深色標題列、米色內頁、深色字、金色／灰的開關、深色的下拉清單）。
    /// - 視窗：遊戲官方的 UI 框架（CustomUIManager.CreateWindow＋CustomUIBuilder，機器樣式），paper 層（和視窗群組的群組清單、遊戲的漏斗一樣：
    ///   畫在箱子視窗與紙張面板上面、框架替它加 StoreUI 與 PaperPanelFocusStamp）。不擋畫面、照常玩；標題列可以拖（自己的 SettingsDragHandle，
    ///   框架的 UIDragHandler 會停靠到黑邊，關掉），× 或 Esc 關。11 個分頁在左邊由上往下排、全部看得到（分頁欄，TabColumn），
    ///   右邊是頁區與恢復預設那一列。頁區固定 9 列高、超過的頁在頁裡捲動（框架的捲動區），每列是設定名稱＋遊戲的 ⓘ＋開關、下拉或滑桿
    ///   （兩個不透明度，右邊寫數字），或勾選清單（「已選 5／9」的按鈕，點了打開子清單，1.13.0 以前是一行七個小按鈕），
    ///   滑鼠指著 ⓘ 顯示遊戲的提示框（說明）；改了馬上生效、每改一次就存檔（Settings.Set）；
    ///   滑桿拖的時候生效、放開才存檔（Settings.SetLive、CommitLive）。右下角「恢復預設」兩段確認（ConfirmArm）。
    ///   有依賴的列在條件不成立時變灰、點不動（SettingDeps；RefreshEnabled）。
    ///   記住位置與分頁（Settings 存 ModData），第一次打開在畫面中間；離開店鋪畫面（讀檔、回主選單）、外出、讀完存檔時關掉。
    /// - 子清單（1.13.0）：勾選清單的那一列點了，在設定視窗右邊接一塊（右邊放不下接左邊，WindowPlace.SubList），一項一行、最下面「全選」「全取消」。
    ///   外框和設定視窗同一套、掛在設定視窗的根物件底下（不登記成框架的視窗）：拖動、關閉、擋滑鼠（HitNow 算在視窗上）、清選取、Esc 都跟著設定視窗。
    ///   同時只有一塊；×、再點一次那顆按鈕、換分頁、關視窗、換語言重建、那一列變灰時收起來。
    /// - 設定鈕：資訊框顯示時（Runner.ShowingFull）畫在畫面的角落（Settings.Corner），自己畫的齒輪＋mod 名稱；放在框架的 overlay 層
    ///   （CustomUIManager 自己的 Canvas，sortingOrder 900 起，在遊戲的視窗上面；遊戲共用的提示框也在這層、出現時排到最後，蓋得住設定鈕）。
    /// - 第一次進店的提示：沒按過「知道了」而且設定鈕不是「不顯示」時，在遊戲畫面正中間畫一個和設定視窗同一套外框的小視窗
    ///   （同一層，所以畫在 paper 層的設定視窗上面）。不登記成框架的視窗：框架的 Esc、一鍵關窗都不會關它；× 藏起來、不能拖。
    /// - 點這三樣東西不能動到底下的物品：遊戲找物品的射線會穿過不是物品的 UI。滑鼠在上面時，按下的滑鼠鍵不交給遊戲的輸入處理器（FilterPress）、
    ///   滾輪不交給它們（BlocksScroll：倉庫不跟著捲）、丟垃圾鍵不動作（BlocksTrash）；下拉選單打開時整個畫面都算（它的清單與點外面關掉用的
    ///   Blocker 不在視窗底下）。攔截在 Patches.cs。
    /// - Esc（照視窗群組的「群組清單與 Esc」）：closeOnEscape 開著，但照遊戲 StoreUIManager.ResolveEscape 的順序，先取消選取、拖曳……，
    ///   最後的 CloseTopmostEscapeTarget 那一步，視窗在最上面（OnTop：焦點編號）才由這裡正式關掉（CloseIfTopmost）。框架的 HandleEscape
    ///   跑的時候視窗的 closeOnEscape 暫時關掉（BeforeFrameworkEscape），一個 Esc 只關一樣東西。下拉選單打開時的 Esc 只收起下拉選單（ConsumeEscape）。
    /// </summary>
    static class SettingsUI
    {
        /// <summary>CustomUIManager 的視窗 id（同一個 id 再建一次時框架會先關掉舊的）。</summary>
        const string WindowId = "dbfoxtw.item-quick-info.settings";

        /// <summary>機器樣式按鈕的高度（CustomUIMachineryStyle 的 ButtonHeight）；每一列、下拉選單也設成一樣高。列與列、欄與欄之間 8。</summary>
        const float RowHeight = 32f, Spacing = 8f;
        /// <summary>機器樣式按鈕左右各 12 的內距，量字之後加上這個；多 2 免得剛好被切到（照視窗群組）。</summary>
        const float ButtonPadding = 26f;
        /// <summary>下拉選單：字之外的寬（左右內距與右邊的箭頭；遊戲的下拉 prefab 換上機器樣式，實機看合不合適）。</summary>
        const float DropdownPadding = 48f;
        /// <summary>
        /// 設定名稱（連同後面的 ⓘ）最寬多少（再長就換行，德文、俄文這類長字不把視窗撐得太寬）；開關、下拉最窄多少。
        /// 名稱的上限 1.4.0 第⑧段實測後從 460 改成 360（長名稱分兩行也讀得懂，德俄波法文的視窗不用那麼寬）。
        /// </summary>
        const float LabelMaxWidth = 360f, MinControlWidth = 72f;
        /// <summary>
        /// 頁區的高：固定 9 列（9 × RowHeight ＋ 8 × Spacing），超過的頁（列數多的、最長字串模式名稱換行變高的）在頁裡捲動，
        /// 換頁時視窗不跳、「恢復預設」一直在同一個位置。
        /// 9 列是配合左邊的分頁欄：頁區＋間距＋恢復預設那一列＝392，剛好是 11 個分頁按鈕 32 高、間距 4 的高，左右兩邊一樣高。
        /// 分頁在上方一排時是 7 列；1.6.0 第 ③ 段以前視窗照最高的那頁算，實測嫌太高。
        /// 列的右邊留給捲軸的空間照實際的捲軸量（_scrollbarRoom，以前固定 24），各頁同一個寬。
        /// </summary>
        const int PageRows = 9;
        const float PageAreaHeight = PageRows * RowHeight + (PageRows - 1) * Spacing;
        /// <summary>分頁欄能用的高：和右邊一欄一樣高（頁區＋間距＋恢復預設那一列），分頁多到放不下時按鈕照這個縮矮（TabColumn.Fit）。</summary>
        const float TabColumnRoom = PageAreaHeight + Spacing + RowHeight;
        /// <summary>分頁欄和右邊一欄之間直的分隔線的寬（和框架的橫分隔線一樣粗）；線的左右各隔 Spacing。</summary>
        const float DividerWidth = 2f;
        /// <summary>
        /// 定寬之前先排一次版量捲軸時，右邊一欄暫時的寬：量的是相對於捲動區根物件的距離、和寬無關，
        /// 只要根物件有個合理的寬（不是 0 或負的，捲軸、content 的位置才算得對）；量完照內容算出真正的寬再排。
        /// </summary>
        const float MeasureRightWidth = 400f;
        /// <summary>
        /// 變灰的列的不透明度：和框架 CustomUIElement.SetInteractable 用的 DISABLED_ALPHA（0.45）一樣，
        /// 框架自己調得到的（機器樣式的按鈕）和這裡自己補的（下拉、滑桿、名稱的字、滑桿的數字）看起來一樣淡。
        /// </summary>
        const float DisabledAlpha = 0.45f;
        /// <summary>
        /// 滾輪一格捲多少（ScrollRect.scrollSensitivity）：遊戲用舊的輸入模組（StandaloneInputModule，滾輪一格的 scrollDelta 大約是 1），
        /// 所以設成一列的高（RowHeight ＋ Spacing），一格大約捲一列；遊戲自己的捲動區是 30～40（NewGameDifficultyUI、TransitUI）。
        /// 除錯模式 log 一行 prefab 原本的值與這個值，實機看。
        /// </summary>
        const float ScrollSensitivity = RowHeight + Spacing;
        /// <summary>
        /// 子清單：一項一行、行距 ListSpacing（主線定的 4：九項加一排按鈕，整塊的高和設定視窗差不多；最下面「全選」「全取消」兩顆之間也是這個）。
        /// 設定頁那顆「已選 5／9」按鈕裡，字和右邊箭頭之間 ListArrowGap。
        /// </summary>
        const float ListSpacing = 4f, ListArrowGap = 6f;
        /// <summary>
        /// 視窗外框（CustomUIMachineryStyle.CreateFrame）：內容左右各留 16；上面 58（框架的標題列 40＋分隔線 2＋16；米色外觀把標題列縮進來、
        /// 內容的位置不變）、下面 16。標題左右各讓出 40 給 ×，米色外觀的標題列左右又各縮進 8（SettingsSkin.Frame），所以標題要多留 96，
        /// 不然最寬的是標題時字會被切成「…」。
        /// </summary>
        const float ChromeX = 32f, ChromeY = 74f, TitleRoom = 96f;
        /// <summary>設定鈕離畫面邊緣的距離。</summary>
        const float CornerMargin = 12f;
        /// <summary>提示的內容最寬多少（再長就換行；說 420～480，各語言的字都比這長，實際上都是這個寬）。</summary>
        const float HintMaxWidth = 460f;

        /// <summary>
        /// 名稱後面遊戲的 ⓘ 的連結 id 前綴：TMPIconHover.CustomLinks 是遊戲共用的表，加上 mod 的 ID 免得和遊戲或別的 mod 撞名。
        /// </summary>
        const string InfoLinkPrefix = "dbfoxtw.item-quick-info:setting:";
        /// <summary>
        /// 名稱後面的 ⓘ：遊戲的那顆原樣大約是字高的八成五，使用者嫌大，縮到 80%（85% 實測還是嫌大；第一版自己畫的 10 單位約七成，嫌小）。
        /// 字型裡的圖照基線擺，縮小後中心會往下掉約 (1−縮放)×圖高÷2（圖高約 0.77em），所以用 voffset 往上補（85% 補 0.06em 實測置中，80% 補 0.08em），保持和字上下置中；
        /// 實機看偏了再調這個數。前面的 space 是名稱和 ⓘ 之間在一般空白之外多留的距離（使用者實測 80% 時說「和字有點太近了」）。
        /// </summary>
        const string InfoSprite = "<space=0.15em><voffset=0.08em><size=80%><sprite name=\"info\" tint=1></size></voffset>";

        /// <summary>
        /// 一列：設定、名稱（後面接遊戲的 ⓘ）、控制項（開關是按鈕，有選項的是下拉，百分比是滑桿＋右邊的數字 Value；
        /// 勾選清單是「已選 5／9」的按鈕，右邊的箭頭是 ListArrow：子清單關著 ▶、開著 ◀）。
        /// </summary>
        sealed class Row
        {
            public SettingDef Def;
            public CustomUIElement Label, Control, Value;
            public Image ListArrow;
            /// <summary>變灰的狀態：套過了沒、目前能不能用（RefreshEnabled 只在變了時才動控制項、記 log）。</summary>
            public bool StateKnown, Enabled;
        }

        // ---------------- 視窗 ----------------
        static CustomUIWindow _window;
        static string _layer;
        static readonly List<Row> _rows = new List<Row>();
        static readonly List<CustomUIElement> _tabs = new List<CustomUIElement>();
        static readonly List<RectTransform> _pages = new List<RectTransform>();
        static readonly List<TMP_Dropdown> _dropdowns = new List<TMP_Dropdown>();
        static CustomUIElement _reset;
        /// <summary>左邊的分頁欄、右邊一欄（頁區＋恢復預設那一列）、頁區裡放 11 頁的那一欄、恢復預設那一列。</summary>
        static RectTransform _tabColumn, _rightColumn, _pageHost, _resetRow;
        /// <summary>
        /// 頁區的捲動區（框架的 BeginScroll）：ScrollRect 與它的根物件（BeginScroll 生的 prefab，排版的 LayoutElement 在這裡）。
        /// 框架沒有 scrollViewPrefab 時（BeginScroll 退回一般的一欄）兩個都是 null，頁區照 1.6.0 第 ③ 段以前的做法：高照最高的那頁。
        /// </summary>
        static ScrollRect _scroll;
        static RectTransform _scrollRoot;
        static int _page;
        static float _contentWidth;
        /// <summary>
        /// 列的右邊多留的寬：每次 Layout 先量捲軸實際佔的寬（MeasureScrollbar）與列的左內縮（MeasureRowInset），留「捲軸＋16＋左內縮」，
        /// 列的右緣到捲軸左緣剛好 16；量不到的那一項用退路（捲軸 27、左內縮 10，SettingsLayout.ScrollbarRoom）。沒有捲動區時是 0。
        /// </summary>
        static float _scrollbarRoom;
        /// <summary>量捲軸用的四個角（GetWorldCorners 重用）。</summary>
        static readonly Vector3[] _corners = new Vector3[4];
        /// <summary>讀設定目前的值（SettingDeps.IsEnabled 用；只建一次，不每次刷新都配置）。</summary>
        static readonly Func<SettingDef, int> GetValue = Settings.Get;
        static readonly ConfirmArm _arm = new ConfirmArm();
        /// <summary>為什麼關（給除錯 log；框架自己關的，例如 × 或一鍵關窗，是 null）。</summary>
        static string _closeReason;
        /// <summary>視窗是用哪個語言建的：換了語言（店裡開選項換）就重建。</summary>
        static string _windowLocale;

        // ---------------- 子清單 ----------------
        /// <summary>子清單的外框（設定視窗根物件的子物件；沒打開是 null）與它是哪一列的。</summary>
        static GameObject _list;
        static Row _listRow;
        /// <summary>子清單每一項的按鈕（照 Choices 的順序）、最下面的「全選」「全取消」。</summary>
        static readonly List<CustomUIElement> _listItems = new List<CustomUIElement>();
        static CustomUIElement _listAll, _listNone;

        // ---------------- 設定鈕、提示 ----------------
        static GameObject _button, _hint;
        static CustomUIElement _buttonEl, _hintLabel, _hintOk;
        /// <summary>設定鈕上次填字時的語言（顯示中換了語言就重填）。</summary>
        static string _buttonLocale;
        /// <summary>設定鈕是用哪個語言建的：字型照建的時候的語言挑，換了語言就重建（和提示一樣）。</summary>
        static string _buttonBuiltLocale;
        /// <summary>提示上次填字時的語言、鍵、角（變了才重填：每幀比三個值，不配置記憶體）。</summary>
        static string _hintLocale;
        /// <summary>提示是用哪個語言建的：外框的字型（CustomUIMachineryStyle.Font）照建的時候的語言挑，換了語言就重建（和設定視窗一樣）。</summary>
        static string _hintBuiltLocale;
        static KeyCode _hintKey;
        static ButtonCorner _hintCorner;
        static Sprite _gear, _arrowLeft, _arrowRight, _arrowDown;

        // ---------------- 每幀 ----------------
        /// <summary>這一幀滑鼠在哪一樣上（射線一幀只打一次：每幀、幾個攔截都會問）。</summary>
        static int _hitFrame = -1;
        static Hit _hit;
        static readonly List<RaycastResult> _hits = new List<RaycastResult>();
        /// <summary>打射線用的 PointerEventData（重用，不每次配置）與建它的 EventSystem。</summary>
        static PointerEventData _pointer;
        static EventSystem _pointerEs;
        /// <summary>這一幀的 Esc 問過了沒、結果（被下拉選單用掉了沒）；上一幀結束時有沒有打開的下拉選單。</summary>
        static int _escFrame = -1;
        static bool _escConsumed, _expandedLastFrame;
        /// <summary>框架的 HandleEscape 跑的時候暫時把視窗的 closeOnEscape 關掉了，跑完要開回來。</summary>
        static bool _escSuspended;
        /// <summary>Esc 在 CloseTopmostEscapeTarget 那一步關掉視窗的那一幀：同一幀的 HandleEscape 不跑。</summary>
        static int _escClosedFrame = -1;
        static bool _tickErrorLogged, _noManagerLogged;

        enum Hit { None, Window, Button, Hint }

        /// <summary>視窗開著（框架的視窗還在、看得到）。</summary>
        internal static bool IsOpen => _window != null && _window.IsAlive && _window.IsVisible;

        // ================= 每幀 =================

        /// <summary>
        /// 每幀（ItemQuickInfoRunner.Update，Runner.Tick 之後：設定鈕看這一幀資訊框有沒有顯示）：視窗被別人關掉就清狀態；
        /// 離開店鋪畫面、外出就關；換語言就重建；打開設定的鍵；點了視窗就排回最上面；恢復預設的確認過時；設定鈕與提示。
        /// </summary>
        internal static void Tick()
        {
            if (!ItemQuickInfoMod.Ready) return;
            try
            {
                RestoreCloseOnEscape(); // 保險：HandleEscape 的攔截跑完沒開回來時，下一幀開回來
                bool inStore = InStore();
                string locale = GameState.LocaleCode() ?? "";
                if (_window != null)
                {
                    if (!IsOpen)
                    {
                        // 被別的東西藏起來或銷毀了：藏起來的照正式的方式關（框架才會從清單拿掉），銷毀的直接清狀態
                        if (_window.IsAlive) Close("視窗被藏起來了");
                        else { ItemQuickInfoMod.DebugLog("設定視窗被銷毀了"); Cleanup(); }
                    }
                    else if (!inStore) Close("離開店鋪畫面或外出");
                    else if (!string.Equals(locale, _windowLocale, StringComparison.Ordinal)) Rebuild();
                }
                if (inStore) PollOpenKey();
                if (IsOpen)
                {
                    ConsumeEscape(); // 下拉選單打開時的 Esc（攔截沒叫到的話也在這裡收起來）
                    // 點了視窗：排回最上面（和視窗群組的群組清單一樣不先判斷在不在最上面：遊戲把箱子視窗升到 FloatingWindowCanvas 後，焦點編號不準）
                    if ((Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2)) && HitNow() == Hit.Window) BringToFront();
                    if (_arm.Expire(Time.unscaledTime)) ShowArmed(false);
                }
                bool menuOpen = inStore && GameMenuOpen();
                UpdateButton(inStore, menuOpen, locale);
                UpdateHint(inStore, menuOpen, locale);
                ClearSelection();
                _expandedLastFrame = AnyExpanded();
            }
            catch (Exception e)
            {
                if (!_tickErrorLogged) ItemQuickInfoMod.Log.Error($"設定視窗每幀的處理出錯（只記這一次）：{e}");
                _tickErrorLogged = true;
            }
        }

        /// <summary>
        /// 在店鋪畫面、沒外出、結算畫面沒開（照視窗群組的 CanAct）。讀檔、回主選單會換場景（Reset），這裡管外出：外出時店裡的畫面被地圖蓋住，
        /// paper 層的視窗會留在外面的畫面上。
        /// </summary>
        static bool InStore()
        {
            if (StoreUIManager.Instance == null || !PlayerStore.HasInstance) return false;
            var map = MapUIManager.Instance;
            if (map != null && map.isOutside) return false;
            return !RunSummaryUI.IsOpen;
        }

        /// <summary>
        /// 遊戲的暫停選單（EscapeUIManager.menuPanel）或遊戲選項（GameOptionUIManager.IsOpen）開著（照一鍵關窗、視窗群組的判斷）。
        /// 設定鈕與提示在框架的 overlay 層（sortingOrder 900），店鋪場景的 Canvas 都在 -1～5（暫停選單、選項所在的 meta 層都在這些 Canvas 裡；
        /// 遊戲建 FloatingWindowCanvas 時再各加 1），開著時會蓋在選單上、擋到那裡的按鈕，所以這時藏起來。
        /// </summary>
        static bool GameMenuOpen()
        {
            var ui = StoreUIManager.Instance;
            if (ui == null) return false;
            var esc = ui.escapeUIManager;
            if (esc != null && esc.menuPanel != null && esc.menuPanel.activeInHierarchy) return true;
            var opt = ui.gameOptionUIManager;
            return opt != null && opt.IsOpen;
        }

        /// <summary>
        /// 打開物品速覽設定的鍵（預設不綁）：在店裡按下時打開、開著就關掉。打字中（StoreUIManager.IsTextFieldFocused 那一套，
        /// GameState.Typing）、在選項設定按鍵（KeyBindHelper.SuppressHotkeys）、過場時不動作。
        /// </summary>
        static void PollOpenKey()
        {
            var key = Settings.OpenKey;
            if (key == KeyCode.None || !Input.GetKeyDown(key)) return;
            if (KeyBindHelper.SuppressHotkeys || GameState.Typing() || GameState.Cinematic())
            {
                ItemQuickInfoMod.DebugLog($"按了打開設定的鍵 {key}，但正在打字、設定按鍵或過場，不動作");
                return;
            }
            if (IsOpen) Close($"再按一次 {key}");
            else Open();
        }

        /// <summary>場景卸載（讀檔、回主選單）：關掉視窗，藏起設定鈕與提示（它們在框架不隨場景銷毀的 overlay 層）。</summary>
        internal static void Reset()
        {
            Close("換場景");
            if (_button != null) _button.SetActive(false);
            if (_hint != null) _hint.SetActive(false);
            _expandedLastFrame = false;
            _hitFrame = -1;
        }

        /// <summary>讀完存檔（ModHook.OnGameLoadedLate；店裡讀檔可能不換場景）：關掉視窗。</summary>
        internal static void OnGameLoaded()
        {
            try { Close("讀檔"); }
            catch (Exception e) { ItemQuickInfoMod.Log.Error($"讀檔時關設定視窗出錯：{e}"); }
        }

        // ================= 視窗：開關 =================

        /// <summary>打開視窗（設定鈕、打開設定的鍵）；已經開著就排回最上面。</summary>
        static void Open()
        {
            if (IsOpen) { BringToFront(); return; }
            var cm = CustomUIManager.Instance;
            if (cm == null)
            {
                if (!_noManagerLogged) ItemQuickInfoMod.Log.Warning("找不到遊戲的 CustomUIManager，設定視窗開不了（之後不再記）");
                _noManagerLogged = true;
                return;
            }
            // paper 層：畫在箱子視窗與紙張面板上面、Esc 照遊戲的順序。沒有這一層（不該發生）才用 overlay 層
            string layer = CustomUIManager.HasLayer(CustomUIManager.LAYER_PAPER) ? CustomUIManager.LAYER_PAPER : CustomUIManager.LAYER_OVERLAY;
            var b = cm.CreateWindow(WindowId, Loc.Get("ui_title"), layer, null, CustomUIManager.Style.Machinery);
            if (b == null) return;
            var handle = b.Handle;
            // 框架自己的拖動（根物件的 UIDragHandler）關掉：它會把視窗停靠到畫面兩側的黑邊（離開紙張面板的 Canvas），改掛自己的（AttachDrag）。
            // Esc 照框架的旗標開著（一鍵關窗把 closeOnEscape 的框架視窗當「其他」關），實際由 CloseIfTopmost 與 ConsumeEscape 處理
            b.SetDraggable(false).SetCloseOnEscape(true).OnClose(() => OnWindowClosed(handle));
            _window = handle;
            _layer = layer;
            _windowLocale = GameState.LocaleCode() ?? "";
            _hitFrame = -1;
            try
            {
                SettingsSkin.Try("設定視窗的外框", () => SettingsSkin.Frame(handle.root));
                Build(b);
                Layout();
                PlaceSaved();
                AttachDrag();
                b.Show();
                SelectPage(Settings.WindowTab, save: false);
            }
            catch (Exception e)
            {
                // 建到一半壞掉：不留半個視窗在畫面上
                ItemQuickInfoMod.Log.Error($"打開設定視窗出錯：{e}");
                Close("打開時出錯");
                return;
            }
            var rt = _window.Rect;
            ItemQuickInfoMod.DebugLog($"打開設定視窗（{layer} 層）：分頁 {_page}，左上角 ({rt.anchoredPosition.x:0},{rt.anchoredPosition.y:0})、大小 {rt.sizeDelta.x:0}×{rt.sizeDelta.y:0}，" +
                                      $"內容寬 {_contentWidth:0}；{DescribeHost()}");
        }

        /// <summary>換了語言：照現在的位置與分頁重建（關的時候存了位置，重開時照它放）。</summary>
        static void Rebuild()
        {
            Close("換了語言，重建");
            Open();
        }

        /// <summary>關掉視窗。reason 給除錯 log。</summary>
        internal static void Close(string reason)
        {
            if (_window == null) return;
            _closeReason = reason;
            if (_window.IsAlive) _window.Close(); // 框架呼叫 OnWindowClosed，再銷毀
            else
            {
                ItemQuickInfoMod.DebugLog($"設定視窗：{reason}（視窗已經不在了）");
                Cleanup();
            }
        }

        /// <summary>框架關掉視窗時（Close、×、一鍵關窗、同一個 id 再建一次）：記下位置（下次照它開），清掉狀態。</summary>
        static void OnWindowClosed(CustomUIWindow handle)
        {
            if (handle != _window) return;
            try
            {
                var rt = _window.Rect;
                if (rt != null) Settings.SetWindowPosition(rt.anchoredPosition.x, rt.anchoredPosition.y);
            }
            catch (Exception e) { ItemQuickInfoMod.DebugLog($"記下設定視窗的位置失敗：{e.Message}"); }
            ItemQuickInfoMod.DebugLog($"關掉設定視窗：{_closeReason ?? "× 或別的 mod（一鍵關窗）關掉"}");
            Cleanup();
        }

        static void Cleanup()
        {
            // 拖滑桿拖到一半關掉視窗（×、Esc、換場景、mod 停用）：放開的事件不會來了，改的值照樣存
            Settings.CommitLive("關掉設定視窗");
            _window = null;
            _rows.Clear();
            _tabs.Clear();
            _pages.Clear();
            _dropdowns.Clear();
            _reset = null;
            _tabColumn = _rightColumn = _pageHost = _resetRow = null;
            _scroll = null;
            _scrollRoot = null;
            _arm.Cancel();
            // 子清單在視窗的根物件底下，視窗銷毀時一起銷毀；這裡只清參照（列的按鈕也跟著銷毀了，不換箭頭）
            CloseList(null);
            _closeReason = null;
            _escSuspended = false;
            _hitFrame = -1;
            _expandedLastFrame = false;
        }

        /// <summary>
        /// 排回最上面（點了視窗、設定鈕在視窗開著時被點）：paper 層照遊戲的方式 PaperPanelFocusStamp.BumpPanel（新的焦點編號、把升起來的箱子視窗放回原本的 Canvas），
        /// 和遊戲的紙張面板被點時一樣（照視窗群組）。
        /// </summary>
        static void BringToFront()
        {
            if (!IsOpen) return;
            try
            {
                if (_layer == CustomUIManager.LAYER_PAPER) PaperPanelFocusStamp.BumpPanel(_window.root);
                else _window.BringToFront();
                _hitFrame = -1;
            }
            catch (Exception e) { ItemQuickInfoMod.DebugLog($"把設定視窗排回最上面失敗：{e.Message}"); }
        }

        /// <summary>除錯 log：視窗的根物件有沒有被框架加上 StoreUI、PaperPanelFocusStamp，父物件是誰（照視窗群組）。</summary>
        static string DescribeHost()
        {
            try
            {
                var root = _window.root;
                var parent = root.transform.parent;
                return $"StoreUI={(root.GetComponent<StoreUI>() != null)}、PaperPanelFocusStamp={(root.GetComponent<PaperPanelFocusStamp>() != null)}、" +
                       $"父物件 {(parent != null ? parent.name : "（沒有）")}";
            }
            catch (Exception e) { return $"讀不到父物件（{e.Message}）"; }
        }

        // ================= 視窗：內容 =================

        /// <summary>
        /// 建內容：一列，左邊是分頁欄（11 個分頁由上往下排）、中間直的分隔線、右邊一欄（頁區：捲動區裡一欄放 11 頁，一次只開一頁，下面是恢復預設那一列）。
        /// 說明用目前語言、長前綴的資訊框字填（Tips），換語言時整個重建（Tick）。
        /// </summary>
        static void Build(CustomUIBuilder b)
        {
            Cleanup();
            _window = b.Handle;
            var words = GameState.Words(PrefixStyle.Long);
            EnsureSprites();

            // 整個內容是一列，靠上排：分頁欄比右邊矮時（分頁少於 11 個）不撐開
            b.BeginRow(Spacing, TextAnchor.UpperLeft);

            // 分頁欄：按鈕同寬、高與間距在 Layout 定（TabColumn.Fit）
            b.BeginColumn(TabColumn.Gap, TextAnchor.UpperLeft);
            _tabColumn = b.CurrentContainer;
            for (int i = 0; i < SettingDefs.PageCount; i++)
            {
                int page = i;
                b.AddButton(SettingDefs.PageLabel((SettingPage)i), () => TabClicked(page));
                Plain(b.Last);
                _tabs.Add(b.Last);
            }
            b.End();

            // 直的分隔線：框架的分隔線是橫的（高 2、撐滿寬），改成寬 2、撐滿這一列的高（水平排列時要 flexibleHeight 才會撐到整列高）
            b.AddSeparator();
            var divider = b.Last;
            VerticalDivider(divider);
            SettingsSkin.Try("分隔線", () => SettingsSkin.Separator(divider));

            // 右邊一欄：寬在 Layout 定（LayoutElement 蓋過欄子自己算的寬）
            b.BeginColumn(Spacing, TextAnchor.UpperLeft);
            _rightColumn = b.CurrentContainer;
            _rightColumn.gameObject.AddComponent<LayoutElement>();

            // 頁區：框架的捲動區（照視窗群組的群組清單），固定 9 列高，裡面一欄放 11 頁。BeginScroll 把生的 prefab 接在目前容器（右邊一欄）的最後，
            // 根物件（排版的 LayoutElement）就是那個容器的最後一個子物件；ScrollRect 在根物件或它底下，從 content 往上找
            var scrollParent = b.CurrentContainer;
            b.BeginScroll(PageAreaHeight);
            _scroll = b.CurrentContainer != null ? b.CurrentContainer.GetComponentInParent<ScrollRect>() : null;
            if (_scroll != null && scrollParent != null && scrollParent.childCount > 0)
            {
                _scrollRoot = scrollParent.GetChild(scrollParent.childCount - 1) as RectTransform;
                SetupScroll();
            }
            else
            {
                _scroll = null;
                ItemQuickInfoMod.DebugLog("設定視窗：框架沒有捲動區（BeginScroll 退回一般的一欄），頁區照最高的那頁算");
            }
            b.BeginColumn(Spacing);
            _pageHost = b.CurrentContainer;
            _pageHost.gameObject.AddComponent<LayoutElement>();
            for (int i = 0; i < SettingDefs.PageCount; i++)
            {
                b.BeginColumn(Spacing);
                _pages.Add(b.CurrentContainer);
                foreach (var d in SettingDefs.All)
                    if ((int)d.Page == i) BuildRow(b, d, words);
                b.End();
            }
            b.End();
            b.End(); // 捲動區（沒有 prefab 時是退回的那一欄）

            // 恢復預設在右下角：這一列和右邊一欄一樣寬（Layout 定）、靠右
            b.BeginRow(Spacing, TextAnchor.MiddleRight);
            _resetRow = b.CurrentContainer;
            _resetRow.gameObject.AddComponent<LayoutElement>();
            b.AddButton(Loc.Get("ui_reset"), ResetClicked);
            _reset = b.Last;
            Plain(_reset);
            _reset.SetTooltip(Loc.Get("ui_reset_tip"));
            b.End();
            b.End(); // 右邊一欄
            b.End(); // 整個內容的那一列
        }

        /// <summary>
        /// 把框架的橫分隔線（minHeight＝preferredHeight＝2、flexibleWidth＝1）改成直的：寬固定 DividerWidth、不撐寬；
        /// 自己不要求高（不把那一列撐高），flexibleHeight 讓水平排列把它撐到整列高。外觀照舊（SettingsSkin.Separator）。
        /// </summary>
        static void VerticalDivider(CustomUIElement e)
        {
            if (e == null || e.root == null) return;
            var le = e.root.GetComponent<LayoutElement>();
            if (le == null) le = e.root.AddComponent<LayoutElement>();
            le.minWidth = le.preferredWidth = DividerWidth;
            le.flexibleWidth = 0f;
            le.minHeight = le.preferredHeight = 0f;
            le.flexibleHeight = 1f;
        }

        /// <summary>
        /// 捲動區的設定：只捲直的（內容寬固定）、捲到頭不回彈（Clamped，Claude 定的：設定視窗不需要彈性，照遊戲 TransitUI 的捲動區）、
        /// 滾輪一格約一列（ScrollSensitivity）、用不到捲時藏起捲軸（prefab 一直顯示的才改成 AutoHide；寬度照樣留好捲軸的空間 _scrollbarRoom（Layout 量），各頁同一個寬）。
        /// content 的排版內距歸 0：9 列的頁剛好放滿頁區，不會因為 prefab 的內距多出一點點捲動。外觀照下拉清單的捲軸（SettingsSkin.ScrollView）。
        /// 要在建列之前叫（BeginScroll 之後馬上）：ScrollView 拿掉 prefab 底圖的顏色時走過底下全部的 Image，列建好以後再叫會把按鈕、下拉也一起拿掉。
        /// 除錯模式 log prefab 原本的值（滾輪的靈敏度、捲軸的顯示方式、內距），實機看。
        /// </summary>
        static void SetupScroll()
        {
            var sc = _scroll;
            float oldSensitivity = sc.scrollSensitivity;
            var oldVisibility = sc.verticalScrollbarVisibility;
            sc.horizontal = false;
            sc.vertical = true;
            sc.movementType = ScrollRect.MovementType.Clamped;
            sc.scrollSensitivity = ScrollSensitivity;
            // prefab 一直顯示捲軸的才改成用不到時藏起來；原本就自動藏的（含自動藏並撐開 viewport 的）照舊，不動 prefab 的 viewport
            if (sc.verticalScrollbarVisibility == ScrollRect.ScrollbarVisibility.Permanent)
                sc.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            string padding = "沒有排版";
            var group = sc.content != null ? sc.content.GetComponent<HorizontalOrVerticalLayoutGroup>() : null;
            if (group != null)
            {
                var pad = group.padding;
                padding = $"內距 {pad.left},{pad.right},{pad.top},{pad.bottom}";
                group.padding = new RectOffset(0, 0, 0, 0);
            }
            if (sc.verticalScrollbar != null)
            {
                var nav = sc.verticalScrollbar.navigation;
                nav.mode = Navigation.Mode.None; // 照滑桿：按下時不選它，方向鍵、WASD 的 Move 動不到它
                sc.verticalScrollbar.navigation = nav;
            }
            SettingsSkin.Try("捲動區", () => SettingsSkin.ScrollView(_scrollRoot != null ? _scrollRoot.gameObject : sc.gameObject));
            ItemQuickInfoMod.DebugLog($"設定視窗的捲動區：滾輪靈敏度 {oldSensitivity:0.##} → {ScrollSensitivity:0.##}、捲軸 {oldVisibility} → {sc.verticalScrollbarVisibility}、" +
                                      $"content {padding}（歸 0）、捲軸 {(sc.verticalScrollbar != null ? "有" : "沒有")}");
        }

        /// <summary>
        /// 一列：設定名稱（太長換行，深色字；後面接遊戲的 ⓘ）＋控制項。說明掛在 ⓘ 上，只有指著 ⓘ 才出現（原本是指著那一列的任何地方都出現）。開關是按鈕：金色底深色字「開」、灰底白字「關」；
        /// 有選項的是下拉（米色、右邊 ▼），選項的字跟著語言、存的照舊是名稱；百分比是滑桿＋右邊的數字（BuildSlider）。
        /// </summary>
        static void BuildRow(CustomUIBuilder b, SettingDef d, Strings words)
        {
            var row = new Row { Def = d };
            b.BeginRow(Spacing, TextAnchor.MiddleLeft);
            var le = b.CurrentContainer.gameObject.AddComponent<LayoutElement>();
            le.minHeight = RowHeight;

            b.AddLabel(d.Label());
            row.Label = b.Last;
            if (row.Label.text != null)
            {
                row.Label.text.enableWordWrapping = true;
                row.Label.text.verticalAlignment = VerticalAlignmentOptions.Middle;
            }
            SettingsSkin.Label(row.Label);
            InfoLink(row.Label, d, words);
            if (d.IsToggle)
            {
                b.AddButton(SettingDefs.OnOff(Settings.Get(d) != 0), () => ToggleClicked(row));
                row.Control = b.Last;
                Plain(row.Control);
                StyleToggle(row);
            }
            else if (d.IsPercent) BuildSlider(b, row);
            else if (d.IsFlags) BuildListButton(b, row);
            else
            {
                var options = new List<string>();
                foreach (var f in d.ChoiceLabels) options.Add(f());
                b.AddDropdown(options, Settings.Get(d), i => ChoiceClicked(row, i));
                row.Control = b.Last;
                if (row.Control.dropdown != null)
                {
                    _dropdowns.Add(row.Control.dropdown);
                    SettingsSkin.Try("下拉", () => SettingsSkin.Dropdown(row.Control.dropdown, _arrowDown));
                }
            }
            b.End();
            _rows.Add(row);
        }

        /// <summary>
        /// 百分比的列：框架的滑桿（AddSlider，0～20 的整數 × 5 ＝ 每格 5%）＋右邊的數字（深色字，寬度在 Layout 照「100%」定，
        /// 數字變長滑桿不跳；滑桿＋數字合起來和開關、下拉同寬）。樣子照決定 157：軌道與把手照框架，填滿的部分換金色（SettingsSkin.Slider）。
        /// - 拖的時候改記憶體裡的值（Settings.SetLive：資訊框、名稱框、圖示的底下一輪重算就換），放開滑鼠才存檔（SettingsSliderRelease →
        ///   Settings.CommitLive；直接點軌道跳過去的那一下也是按下、放開）。拖到一半關視窗、換場景時由 Cleanup 存。
        /// - 不進 EventSystem 的選取（navigation 設 None：按下時 Selectable 不選它，方向鍵、WASD 的 Move 動不到它；每幀的 ClearSelection 照樣補清）。
        ///   Unity 的 Slider 沒有 IScrollHandler，滾輪改不到值（視窗本來就擋滾輪捲倉庫）。
        /// </summary>
        static void BuildSlider(CustomUIBuilder b, Row row)
        {
            var d = row.Def;
            int value = Settings.Get(d);
            b.AddSlider(0f, SettingDef.PercentMax / SettingDef.PercentStep, value / SettingDef.PercentStep, v => SliderMoved(row, v), wholeNumbers: true);
            row.Control = b.Last;
            var slider = row.Control.slider;
            if (slider != null)
            {
                var nav = slider.navigation;
                nav.mode = Navigation.Mode.None;
                slider.navigation = nav;
                if (slider.GetComponent<SettingsSliderRelease>() == null) slider.gameObject.AddComponent<SettingsSliderRelease>();
            }
            SettingsSkin.Try("滑桿", () => SettingsSkin.Slider(row.Control));
            b.AddLabel(PercentText(value));
            row.Value = b.Last;
            if (row.Value.text != null)
            {
                row.Value.text.enableWordWrapping = false;
                row.Value.text.horizontalAlignment = HorizontalAlignmentOptions.Right;
                row.Value.text.verticalAlignment = VerticalAlignmentOptions.Middle;
                row.Value.text.raycastTarget = false;
            }
            SettingsSkin.Label(row.Value);
        }

        /// <summary>
        /// 勾選清單那一列的按鈕（取代一行七個小按鈕）：寬和同一欄的下拉、開關一樣（Layout），米色（Look.Normal），
        /// 左邊靠左寫「已選 5／9」（SettingDefs.FlagsSummary），右邊一個箭頭（子清單關著 ▶、開著 ◀，現成的 _arrowRight、_arrowLeft）。
        /// 字撐開（flexibleWidth）、箭頭固定寬，按鈕的排版（框架的 HorizontalLayoutGroup，左右內距 12）把箭頭推到右邊。點了打開或收起子清單（ListButtonClicked）。
        /// </summary>
        static void BuildListButton(CustomUIBuilder b, Row row)
        {
            b.AddButton(SettingDefs.FlagsSummary(row.Def, Settings.Get(row.Def)), () => ListButtonClicked(row));
            row.Control = b.Last;
            var e = row.Control;
            Plain(e);
            if (e.text != null)
            {
                e.text.horizontalAlignment = HorizontalAlignmentOptions.Left;
                var tle = e.text.GetComponent<LayoutElement>();
                if (tle == null) tle = e.text.gameObject.AddComponent<LayoutElement>();
                tle.flexibleWidth = 1f;
            }
            var hlg = e.root != null ? e.root.GetComponent<HorizontalLayoutGroup>() : null;
            if (hlg != null) hlg.spacing = ListArrowGap;
            row.ListArrow = AddArrow(e, _arrowRight);
            StyleListButton(row);
        }

        /// <summary>按鈕裡加一張箭頭（IconArt 的像素圖，和 ◀ ▶ 同一個大小），字照樣留著；不接滑鼠。按鈕沒有根物件時回 null。</summary>
        static Image AddArrow(CustomUIElement e, Sprite sprite)
        {
            if (e == null || e.root == null) return null;
            var go = new GameObject("list_arrow", typeof(RectTransform));
            go.transform.SetParent(e.root.transform, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            var le = go.AddComponent<LayoutElement>();
            le.minWidth = le.preferredWidth = ListArrowWidth;
            le.minHeight = le.preferredHeight = IconArt.ArrowLeft.Length * IconArt.GearUnitsPerPixel;
            return img;
        }

        /// <summary>箭頭的寬（IconArt.ArrowLeft 的像素 × 每像素幾單位）。</summary>
        static float ListArrowWidth => IconArt.ArrowLeft[0].Length * IconArt.GearUnitsPerPixel;

        /// <summary>勾選清單那顆按鈕的樣子：字是目前勾了幾項，米色；箭頭照子清單開著沒有（開著 ◀、關著 ▶）。</summary>
        static void StyleListButton(Row row)
        {
            if (row == null || row.Control == null) return;
            row.Control.SetText(SettingDefs.FlagsSummary(row.Def, Settings.Get(row.Def)));
            SettingsSkin.Button(row.Control, SettingsSkin.Look.Normal);
            if (row.ListArrow != null) row.ListArrow.sprite = _list != null && _listRow == row ? _arrowLeft : _arrowRight;
        }

        /// <summary>點了勾選清單那顆按鈕：子清單開著的是這一列就收起，不然打開這一列的（另一列的先收起：同時只有一塊）。按鈕不留在選取狀態（Submit）。</summary>
        static void ListButtonClicked(Row row)
        {
            try
            {
                Deselect(row.Control);
                if (_list != null && _listRow == row) CloseList("再點一次那一列的按鈕");
                else OpenList(row);
            }
            catch (Exception e) { ItemQuickInfoMod.Log.Error($"設定視窗打開或收起 {row.Def.Key} 的子清單出錯：{e}"); }
        }

        // ================= 子清單 =================

        /// <summary>
        /// 打開一列的子清單（BuildList 建、LayoutList 定大小、PlaceList 擺）。另一列的先收起。建到一半出錯不能弄壞設定視窗：
        /// 接住、記一次 log、拆掉建了一半的，當作沒打開。除錯模式記一行：哪一個、大小、接在哪一邊。
        /// </summary>
        static void OpenList(Row row)
        {
            if (!IsOpen || row == null) return;
            CloseList(_list != null ? "打開另一列的子清單" : null);
            try
            {
                BuildList(row);
                LayoutList();
                bool right = PlaceList();
                StyleListButton(row);
                _hitFrame = -1;
                var size = ((RectTransform)_list.transform).sizeDelta;
                ItemQuickInfoMod.DebugLog($"打開子清單 {row.Def.Key}：大小 {size.x:0}×{size.y:0}，接在設定視窗{(right ? "右邊" : "左邊")}");
            }
            catch (Exception e)
            {
                ItemQuickInfoMod.LogOnce("建設定視窗的子清單", e);
                CloseList(null);
                StyleListButton(row);
            }
        }

        /// <summary>
        /// 建子清單：外框和設定視窗同一套（CustomUIMachineryStyle.CreateFrame＋SettingsSkin.Frame，照第一次進店的提示 EnsureHint），父物件是設定視窗的根物件
        /// （框架的視窗根物件只有 Image、StoreUI、PaperPanelFocusStamp 與關掉的 UIDragHandler，沒有排版元件、沒有遮罩，不會去排它、也不會把它裁掉），
        /// 排在最後（畫在設定視窗內容的上面）。不登記成框架的視窗。外框自帶的 UIDragHandler 關掉；標題列掛 SettingsDragHandle（拖子清單的標題就是拖整個設定視窗，
        /// 主線定的）；× 收起子清單。
        /// 內容由上往下：每一項一顆按鈕（字置中、不換行，勾了金色底深色字、沒勾灰底白字），模組效果的項目滑上去用遊戲共用的提示框顯示遊戲的效果說明
        /// （ListItemTip；基因、1×1 的物品不掛）；最下面一排兩顆各半寬的米色按鈕「全選」「全取消」。行距 ListSpacing。
        /// </summary>
        static void BuildList(Row row)
        {
            _list = CustomUIMachineryStyle.CreateFrame(_window.root.transform);
            _list.name = "ItemQuickInfo_SubList";
            _listRow = row;
            var d = row.Def;
            var frame = _list.GetComponent<CustomUIWindowFrame>();
            if (frame != null)
            {
                if (frame.dragHandle != null) frame.dragHandle.enabled = false; // 和框架的 SetDraggable(false) 一樣
                if (frame.titleText != null) frame.titleText.text = SettingDefs.ListTitle(d);
                if (frame.closeButton != null) frame.closeButton.onClick.AddListener(ListCloseClicked);
            }
            SettingsSkin.Try("子清單的外框", () => SettingsSkin.Frame(_list));
            var header = frame != null && frame.titleText != null ? frame.titleText.transform.parent : null;
            if (header != null && header.GetComponent<SettingsDragHandle>() == null) header.gameObject.AddComponent<SettingsDragHandle>();
            Transform content = frame != null && frame.contentRoot != null ? (Transform)frame.contentRoot : _list.transform;
            var vlg = content.GetComponent<VerticalLayoutGroup>();
            if (vlg != null) vlg.spacing = ListSpacing;
            for (int i = 0; i < d.Choices.Length; i++)
            {
                int bit = i;
                var e = CustomUIElement.Bind(CustomUIMachineryStyle.Create(CustomUIManager.ElementKind.Button, content), null);
                Plain(e);
                e.SetText(ListItemLabel(d, i));
                e.OnClick(() => ListItemClicked(bit));
                string tip = ListItemTip(d, i);
                if (tip != null) e.SetTooltip(tip);
                _listItems.Add(e);
            }
            // 最下面一排：兩顆各半寬（LayoutList 定寬），按了馬上生效、不用再確認
            var buttons = new GameObject("list_buttons", typeof(RectTransform));
            buttons.transform.SetParent(content, false);
            var hlg = buttons.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = ListSpacing;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            buttons.AddComponent<LayoutElement>();
            _listAll = CustomUIElement.Bind(CustomUIMachineryStyle.Create(CustomUIManager.ElementKind.Button, buttons.transform), null);
            Plain(_listAll);
            _listAll.SetText(Loc.Get("ui_list_select_all"));
            SettingsSkin.Button(_listAll, SettingsSkin.Look.Normal);
            _listAll.OnClick(() => ListSetAll(true));
            _listNone = CustomUIElement.Bind(CustomUIMachineryStyle.Create(CustomUIManager.ElementKind.Button, buttons.transform), null);
            Plain(_listNone);
            _listNone.SetText(Loc.Get("ui_list_clear_all"));
            SettingsSkin.Button(_listNone, SettingsSkin.Look.Normal);
            _listNone.OnClick(() => ListSetAll(false));
            StyleList();
        }

        /// <summary>
        /// 子清單的大小（照 LayoutHint：機器樣式的外框沒有自動大小）：內容寬照最寬的字量（每一項、「全選」「全取消」各半寬加中間的距離），不換行；
        /// 標題（加 TitleRoom）比較寬時照標題。每一項和那一排按鈕都是內容寬、RowHeight 高（框架按鈕本來就是 32）。高＝內容排版後的高＋外框上下。
        /// </summary>
        static void LayoutList()
        {
            var rt = (RectTransform)_list.transform;
            float itemW = 0f;
            foreach (var e in _listItems) itemW = Mathf.Max(itemW, TextWidth(e) + ButtonPadding);
            float buttonW = Mathf.Max(TextWidth(_listAll), TextWidth(_listNone)) + ButtonPadding;
            float contentW = Mathf.Max(itemW, buttonW * 2f + ListSpacing);
            float width = contentW + ChromeX;
            var frame = _list.GetComponent<CustomUIWindowFrame>();
            var title = frame != null ? frame.titleText : null;
            if (title != null) width = Mathf.Max(width, Mathf.Ceil(title.GetPreferredValues().x) + TitleRoom);
            width = Mathf.Ceil(width);
            contentW = width - ChromeX;
            foreach (var e in _listItems) FixButton(e, contentW);
            float half = Mathf.Floor((contentW - ListSpacing) / 2f);
            FixButton(_listAll, half);
            FixButton(_listNone, contentW - ListSpacing - half);
            var rowLe = _listAll.root.transform.parent.GetComponent<LayoutElement>();
            if (rowLe != null) rowLe.minWidth = rowLe.preferredWidth = contentW;
            // 先定寬再量高；重排從內容那層開始
            var content = frame != null && frame.contentRoot != null ? frame.contentRoot : rt;
            rt.sizeDelta = new Vector2(width, Mathf.Max(rt.sizeDelta.y, 100f));
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            float height = Mathf.Ceil(LayoutUtility.GetPreferredHeight(content)) + ChromeY;
            rt.sizeDelta = new Vector2(width, height);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        }

        /// <summary>按鈕定寬、定高（預設 RowHeight；分頁欄的按鈕照 TabColumn.Fit 的高）。</summary>
        static void FixButton(CustomUIElement e, float width, float height = RowHeight)
        {
            if (e == null) return;
            e.SetFixedWidth(width);
            var le = e.root != null ? e.root.GetComponent<LayoutElement>() : null;
            if (le != null) { le.minHeight = height; le.preferredHeight = height; }
        }

        /// <summary>
        /// 擺子清單（WindowPlace.SubList：上緣和設定視窗對齊、接右邊、放不下接左邊、兩邊都不夠用空間大的那邊、下緣超出往上推）：範圍是設定視窗所在圖層
        /// （和設定視窗的 ClampTopLeft 同一個），算出來的左上角換成相對於設定視窗左上角的位置（子清單的錨點與 pivot 都在左上角），對齊螢幕像素。
        /// 打開時與拖動時每一步都重算（會換邊）。回傳接在右邊（除錯 log）。
        /// </summary>
        static bool PlaceList()
        {
            if (_list == null || !IsOpen) return true;
            var wrt = _window.Rect;
            var parent = wrt != null ? wrt.parent as RectTransform : null;
            if (parent == null) return true;
            var lrt = (RectTransform)_list.transform;
            lrt.anchorMin = lrt.anchorMax = new Vector2(0f, 1f);
            lrt.pivot = new Vector2(0f, 1f);
            var pr = parent.rect;
            float wl = pr.center.x + wrt.anchoredPosition.x, wt = pr.center.y + wrt.anchoredPosition.y;
            var (left, top, right) = WindowPlace.SubList(wl, wt, wrt.sizeDelta.x, lrt.sizeDelta.x, lrt.sizeDelta.y, pr.xMin, pr.yMin, pr.xMax, pr.yMax);
            var canvas = lrt.GetComponentInParent<Canvas>();
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            lrt.anchoredPosition = new Vector2(WindowPlace.SnapToPixel(left - wl, scale), WindowPlace.SnapToPixel(top - wt, scale));
            return right;
        }

        /// <summary>
        /// 收起子清單（×、再點一次那顆按鈕、換分頁、關視窗、換語言重建、那一列變灰、打開另一列的）。reason 是 null 時不記 log、不換那顆按鈕的箭頭
        /// （關視窗時列的按鈕已經跟著銷毀）。沒打開時什麼都不做。
        /// </summary>
        static void CloseList(string reason)
        {
            var row = _listRow;
            bool had = _list != null;
            if (had)
            {
                _list.SetActive(false);
                UnityEngine.Object.Destroy(_list);
            }
            _list = null;
            _listRow = null;
            _listItems.Clear();
            _listAll = _listNone = null;
            _hitFrame = -1;
            if (reason == null || row == null) return;
            StyleListButton(row);
            if (had) ItemQuickInfoMod.DebugLog($"收起子清單 {row.Def.Key}：{reason}");
        }

        static void ListCloseClicked()
        {
            try { CloseList("子清單的 ×"); }
            catch (Exception e) { ItemQuickInfoMod.Log.Error($"收起子清單出錯：{e}"); }
        }

        /// <summary>子清單的一項：切換那一位，馬上存檔、生效（Settings.Set），子清單與那顆按鈕的「已選 N／M」跟著換。按鈕不留在選取狀態。</summary>
        static void ListItemClicked(int bit)
        {
            var row = _listRow;
            if (row == null) return;
            try
            {
                if (bit >= 0 && bit < _listItems.Count) Deselect(_listItems[bit]);
                Settings.Set(row.Def, Settings.Get(row.Def) ^ (1 << bit));
                StyleList();
                StyleListButton(row);
                RefreshEnabled($"改了 {row.Def.Key}");
            }
            catch (Exception e) { ItemQuickInfoMod.Log.Error($"設定視窗改 {row.Def.Key} 出錯：{e}"); }
        }

        /// <summary>「全選」「全取消」：全部勾或全部不勾，馬上生效、不用再確認；只存一次檔（值沒變時不存）。</summary>
        static void ListSetAll(bool all)
        {
            var row = _listRow;
            if (row == null) return;
            try
            {
                Deselect(all ? _listAll : _listNone);
                Settings.Set(row.Def, all ? (1 << row.Def.Choices.Length) - 1 : 0);
                StyleList();
                StyleListButton(row);
                RefreshEnabled($"改了 {row.Def.Key}");
            }
            catch (Exception e) { ItemQuickInfoMod.Log.Error($"設定視窗改 {row.Def.Key} 出錯：{e}"); }
        }

        /// <summary>子清單每一項的樣子：勾了的金色底深色字、沒勾的灰底白字（和開關的開、關一樣）。</summary>
        static void StyleList()
        {
            if (_listRow == null) return;
            int value = Settings.Get(_listRow.Def);
            for (int i = 0; i < _listItems.Count; i++)
                SettingsSkin.Button(_listItems[i], (value & (1 << i)) != 0 ? SettingsSkin.Look.On : SettingsSkin.Look.Off);
        }

        /// <summary>
        /// 子清單一項的字：
        /// - 顯示哪些模組效果：遊戲的全名（照目前語言現查字串表，例如「自學習演算法」；ItemReader.GameEffectFullName），拿不到時退回 mod 的短名（ChoiceLabels，info_module_effect_*）。
        /// - 顯示哪些基因：「全名（縮寫）」（SettingDefs.GeneListLabel；全名照 GeneFullName，拿不到時只寫縮寫）。
        /// - 顯示1×1物品的資訊：那一類的字（ChoiceLabels）。
        /// </summary>
        static string ListItemLabel(SettingDef d, int i)
        {
            string label = d.ChoiceLabels[i]();
            if (ReferenceEquals(d, SettingDefs.RatGenesShown)) return SettingDefs.GeneListLabel(GeneFullName(i), label);
            if (ReferenceEquals(d, SettingDefs.ModuleEffectsShown) && i < ModuleRules.EffectIds.Length)
                return Rules.CleanName(ItemReader.GameEffectFullName(ModuleRules.EffectIds[i])) ?? label;
            return label;
        }

        /// <summary>子清單一項的提示：只有模組效果掛遊戲的效果說明（ItemReader.GameEffectDescription；空的或出錯回 null，不掛）。</summary>
        static string ListItemTip(SettingDef d, int i) =>
            ReferenceEquals(d, SettingDefs.ModuleEffectsShown) && i < ModuleRules.EffectIds.Length ? ItemReader.GameEffectDescription(ModuleRules.EffectIds[i]) : null;

        /// <summary>
        /// 第 i 個基因的全名（1.6.0 起滑上去顯示的那個）：遊戲字串表的字（RatRules.GeneNameKeys：husbandry_stat_*、
        /// 繁殖力是 husbandry_tooltip_fertility），照中性解開 [g:…|…]（FishReader.GameWord，和狀態字同一個取法），去掉頭尾空白與尾端的冒號
        /// （RatRules.GeneFullName）。取到空的、key 本身或出錯時回 null（子清單只寫縮寫，視窗照樣打得開）。換語言時視窗整個重建，跟著換。
        /// </summary>
        static string GeneFullName(int i)
        {
            if (i < 0 || i >= RatRules.GeneNameKeys.Length) return null;
            try
            {
                string key = RatRules.GeneNameKeys[i];
                return RatRules.GeneFullName(FishReader.GameWord(key, AnimalSex.None), key);
            }
            catch (Exception e)
            {
                ItemQuickInfoMod.LogOnce("設定視窗的基因全名", e);
                return null;
            }
        }

        /// <summary>右邊的數字（ui_percent：英文 90%，法文、德文這類 % 前面空一格）。數字先用 InvariantCulture 轉好（照資訊框的數字）。</summary>
        static string PercentText(int value) => Loc.Get("ui_percent", value.ToString(System.Globalization.CultureInfo.InvariantCulture));

        /// <summary>
        /// 拖滑桿（onValueChanged：拖動中每格一次、點軌道一次；SetFloat 不通知）：滑桿的 0～20 × 5 是百分比，只改記憶體（Settings.SetLive）、
        /// 數字跟著換；存檔等放開（SliderReleased）。
        /// </summary>
        static void SliderMoved(Row row, float v)
        {
            try
            {
                int value = Mathf.RoundToInt(v) * SettingDef.PercentStep;
                if (!Settings.SetLive(row.Def, value)) return;
                if (row.Value != null) row.Value.SetText(PercentText(value));
                // 目前沒有設定看不透明度變灰，照樣對一次：之後加了依賴不會漏（值沒變時上面就回去了，拖的時候每跨一格才一次）
                RefreshEnabled($"拖了 {row.Def.Key}");
            }
            catch (Exception e) { ItemQuickInfoMod.Log.Error($"設定視窗拖 {row.Def.Key} 出錯：{e}"); }
        }

        /// <summary>放開滑桿（SettingsSliderRelease.OnPointerUp）：拖的時候改的值存檔（值沒變不寫）。</summary>
        internal static void SliderReleased()
        {
            Settings.CommitLive("放開滑桿");
        }

        /// <summary>
        /// 名稱後面接遊戲自己的 ⓘ（原本是自己畫的 10 單位圖，使用者實測嫌小、偏上）：照遊戲選項
        /// （GameOptionUIManager.BuildEntry）、遊戲給 mod 的設定視窗（ModConfigWindow.BuildEntry）、MachineryText.WithInfoLink 的寫法，
        /// 名稱後面加一個空白和 &lt;link="id"&gt;&lt;sprite name="info" tint=1&gt;&lt;/link&gt;（字型的 ⓘ 圖，tint＝跟著字的深色），
        /// 說明放進 TMPIconHover.CustomLinks[id]，名稱的字掛 TMPIconHover、接滑鼠：只有指著 ⓘ 才出現遊戲的提示框。
        /// 大小跟著字、上下照字排，名稱換行時 ⓘ 跟在最後一個字後面。沒有說明（取字出錯）時不加 ⓘ。
        /// 名稱的字接滑鼠以後，點名稱照樣算點在視窗上（HitNow 看的是命中物在不在視窗底下）。
        /// </summary>
        static void InfoLink(CustomUIElement label, SettingDef d, Strings words)
        {
            if (label == null || label.text == null) return;
            string tip = TipOf(d, words);
            if (string.IsNullOrEmpty(tip)) return;
            string id = InfoLinkPrefix + d.Key;
            // 例子跟著別的設定的（液體名稱跟著顯示純度的位數，SettingDefs.TipReadsSettings）指到 ⓘ 時才組：遊戲只在滑鼠進到連結時叫一次（TMPIconHover.EnterLink）
            if (SettingDefs.TipReadsSettings(d)) TMPIconHover.CustomLinks[id] = () => TipOf(d, words);
            else TMPIconHover.CustomLinks[id] = () => tip;
            label.text.text = label.text.text + " <link=\"" + id + "\">" + InfoSprite + "</link>";
            label.text.raycastTarget = true;
            if (label.text.GetComponent<TMPIconHover>() == null) label.text.gameObject.AddComponent<TMPIconHover>();
        }

        /// <summary>說明（有例子的由 Tips 填）；取字出錯時不放說明，視窗照樣打得開。</summary>
        static string TipOf(SettingDef d, Strings words)
        {
            try { return d.Tip(words); }
            catch (Exception e)
            {
                ItemQuickInfoMod.LogOnce($"設定 {d.Key} 的說明", e);
                return "";
            }
        }

        /// <summary>按鈕的字照字面、不換行（分頁、開關、恢復預設）。</summary>
        static void Plain(CustomUIElement e)
        {
            if (e == null || e.text == null) return;
            e.text.enableWordWrapping = false;
        }

        /// <summary>齒輪與箭頭（◀ ▶ ▼）的 Sprite（IconArt 的像素）。第一次用到時建；被卸載了就重建。</summary>
        static void EnsureSprites()
        {
            if (_gear == null) _gear = LabelRenderer.PixelSprite(IconArt.Gear, "ItemQuickInfo_Gear");
            if (_arrowLeft == null) _arrowLeft = LabelRenderer.PixelSprite(IconArt.ArrowLeft, "ItemQuickInfo_ArrowLeft");
            if (_arrowRight == null) _arrowRight = LabelRenderer.PixelSprite(IconArt.ArrowRight, "ItemQuickInfo_ArrowRight");
            if (_arrowDown == null) _arrowDown = LabelRenderer.PixelSprite(IconArt.ArrowDown, "ItemQuickInfo_ArrowDown");
        }

        static float TextWidth(CustomUIElement e) => e != null && e.text != null ? e.text.GetPreferredValues().x : 0f;
        static float TextWidth(CustomUIElement e, string s) => e != null && e.text != null ? e.text.GetPreferredValues(s).x : 0f;

        /// <summary>
        /// 量字定大小（照視窗群組的 GroupList.Layout：機器樣式的視窗沒有自動大小，先設字再量元件自己的字，繁中 mod 的轉換已經做完）：
        /// - 分頁欄：按鈕全部同寬＝最寬的分頁名稱＋內距（字置中、不換行）；高與間距照 TabColumn.Fit（11 個時 32 高、間距 4，
        ///   和右邊一欄一樣高；分頁多到放不下時縮矮）。
        /// - 設定名稱一欄同寬（最長的名稱連同後面的 ⓘ，最多 LabelMaxWidth，再長換行）；控制項一欄同寬（「開」「關」、每個下拉選項最寬的、
        ///   勾選清單的「已選 N／M」加箭頭，取最寬的）。
        /// - 滑桿列（取代「數字接在後面」）：滑桿＋間距＋數字合起來＝控制項那一欄，數字固定寬（最寬的「100%」）、靠右，
        ///   右緣和其他列的控制項對齊；滑桿最短 104，不夠時把控制項那一欄撐寬（SettingsLayout.SliderColumn）。
        /// - 右邊一欄的寬＝max(列的寬（名稱＋控制項＋捲軸的空間 _scrollbarRoom：先排一次版、量捲軸實際佔的寬＋16）, 恢復預設按鈕的寬)，
        ///   照內容算、不另外設最窄。內容寬＝分頁欄＋間距＋直的分隔線＋間距＋右邊一欄；標題太長時照標題加寬，多出來的給右邊一欄。
        /// - 頁區固定 9 列高（PageAreaHeight，換分頁時視窗不跳、恢復預設一直在同一個位置），超過的頁在捲動區裡捲。
        ///   捲動區的根物件比裡面的 viewport 高（prefab 的邊距）時把差補上，viewport 剛好 9 列高。沒有捲動區時照最高的那頁（退路）。
        /// </summary>
        static void Layout()
        {
            if (_window == null || !_window.IsAlive) return;
            var rt = _window.Rect;

            // 分頁欄：同寬、字置中；高與間距照 TabColumn.Fit（欄子的高是右邊一欄的高 TabColumnRoom）
            float tabW = 0f;
            foreach (var t in _tabs) tabW = Mathf.Max(tabW, TextWidth(t) + ButtonPadding);
            tabW = Mathf.Ceil(tabW);
            var (tabH, tabGap) = TabColumn.Fit(_tabs.Count, TabColumnRoom);
            foreach (var t in _tabs) FixButton(t, tabW, tabH);
            var tabGroup = _tabColumn.GetComponent<HorizontalOrVerticalLayoutGroup>();
            if (tabGroup != null) tabGroup.spacing = tabGap;
            var rightLe = _rightColumn.GetComponent<LayoutElement>();
            rightLe.flexibleWidth = 0f;

            // 捲軸實際佔的寬與列的左內縮：寬度要用到它們，所以在定寬之前量。先給右邊一欄一個暫時的寬（MeasureRightWidth）排一次版，
            // 捲動區的根物件才有合理的寬；捲軸靠右、寬固定，content 的左緣離根物件左緣固定（prefab 的錨點與位移），量到的距離都和寬無關，
            // 每次打開都在這裡量，第一次打開和之後用的是同一個值（排完在下面再量一次，除錯 log 對照）
            float measured = -1f, inset = -1f;
            bool measuredUsed = false, insetUsed = false;
            _scrollbarRoom = 0f;
            if (_scroll != null)
            {
                rightLe.minWidth = rightLe.preferredWidth = MeasureRightWidth;
                LayoutRebuilder.ForceRebuildLayoutImmediate(_window.ContentRoot);
                measured = MeasureScrollbar();
                inset = MeasureRowInset();
                _scrollbarRoom = SettingsLayout.ScrollbarRoom(measured, inset, out measuredUsed, out insetUsed);
            }

            // 名稱的字已經接上 ⓘ，量的寬連 ⓘ 一起
            float labelW = 0f, controlW = MinControlWidth, valueW = 0f;
            bool hasSlider = false;
            string on = SettingDefs.OnOff(true), off = SettingDefs.OnOff(false), widest = PercentText(SettingDef.PercentMax);
            foreach (var r in _rows)
            {
                labelW = Mathf.Max(labelW, TextWidth(r.Label) + 2f);
                if (r.Def.IsToggle)
                    controlW = Mathf.Max(controlW, Mathf.Max(TextWidth(r.Control, on), TextWidth(r.Control, off)) + ButtonPadding);
                else if (r.Def.IsPercent)
                {
                    // 數字一欄照最寬的「100%」（各語言的 ui_percent），加 2 免得剛好被切到。滑桿＋數字合起來是控制項那一欄（下面 SliderColumn）
                    valueW = Mathf.Max(valueW, Mathf.Ceil(TextWidth(r.Value, widest) + 2f));
                    hasSlider = true;
                }
                else if (r.Def.IsFlags)
                {
                    // 勾選清單的按鈕：「已選 0／9」「已選 9／9」裡寬的那個＋箭頭＋內距，算進控制項那一欄（最長字串模式換成最寬的字時照樣量得到）
                    float sw = Mathf.Max(TextWidth(r.Control, SettingDefs.FlagsSummary(r.Def, 0)), TextWidth(r.Control, SettingDefs.FlagsSummary(r.Def, (1 << r.Def.Choices.Length) - 1)));
                    controlW = Mathf.Max(controlW, sw + ListArrowGap + ListArrowWidth + ButtonPadding);
                }
                else
                {
                    var dd = r.Control.dropdown;
                    TMP_Text caption = dd != null ? dd.captionText : null;
                    foreach (var f in r.Def.ChoiceLabels)
                    {
                        string s = f();
                        float w = caption != null ? caption.GetPreferredValues(s).x : TextWidth(r.Label, s);
                        controlW = Mathf.Max(controlW, w + DropdownPadding);
                    }
                }
            }
            labelW = Mathf.Min(Mathf.Ceil(labelW), LabelMaxWidth);
            controlW = Mathf.Ceil(controlW);
            // 滑桿＋間距＋數字＝控制項那一欄；滑桿短於 104 時那一欄撐寬，其他列的控制項跟著同寬
            var (columnW, sliderW) = SettingsLayout.SliderColumn(controlW, valueW, Spacing, hasSlider);
            controlW = columnW;
            foreach (var r in _rows)
            {
                r.Label.SetFixedWidth(labelW);
                if (r.Def.IsPercent)
                {
                    // 滑桿與數字固定寬（框架滑桿的 minWidth 192 不是擋著縮不了：SetFixedWidth 會把 minWidth 蓋掉）。
                    // 滑桿照框架的高（16），一列照樣 RowHeight 高、上下置中
                    r.Control.SetFixedWidth(sliderW);
                    r.Value.SetFixedWidth(valueW);
                    continue;
                }
                r.Control.SetFixedWidth(controlW);
                var le = r.Control.root != null ? r.Control.root.GetComponent<LayoutElement>() : null;
                if (le != null) { le.minHeight = RowHeight; le.preferredHeight = RowHeight; }
            }
            float resetW = Mathf.Ceil(Mathf.Max(TextWidth(_reset, Loc.Get("ui_reset")), TextWidth(_reset, Loc.Get("ui_reset_sure"))) + ButtonPadding);
            _reset.SetFixedWidth(resetW);

            // 每一列一樣寬（滑桿列不再多出數字那一截）。頁區在捲動區裡：列的右邊留捲軸的空間
            // （各頁同一個寬，用不到捲的頁捲軸藏起來、空間照留，換頁時列的右緣不跳）
            float rowsW = SettingsLayout.RowsWidth(labelW, controlW, Spacing, _scrollbarRoom);
            // 右邊一欄：列與恢復預設取寬的；左邊是分頁欄＋間距＋直的分隔線＋間距
            float sideW = tabW + Spacing + DividerWidth + Spacing;
            float rightW = Mathf.Ceil(Mathf.Max(rowsW, resetW));
            _contentWidth = sideW + rightW;
            float width = _contentWidth + ChromeX;
            var title = _window.frame != null ? _window.frame.titleText : null;
            if (title != null) width = Mathf.Max(width, Mathf.Ceil(title.GetPreferredValues().x) + TitleRoom);
            _contentWidth = width - ChromeX;
            rightW = _contentWidth - sideW; // 標題比較寬時，多出來的給右邊一欄
            rightLe.minWidth = rightLe.preferredWidth = rightW;
            var resetLe = _resetRow.GetComponent<LayoutElement>();
            resetLe.minWidth = resetLe.preferredWidth = rightW;

            // 先定寬再排（名稱換行後的高要在寬定了以後才知道）。重排要從內容那層開始：視窗本身沒有排版元件
            var content = _window.ContentRoot;
            rt.sizeDelta = new Vector2(width, Mathf.Max(rt.sizeDelta.y, 100f));
            if (_scroll != null) LayoutPageArea(content);
            else LayoutTallestPage(content);
            for (int j = 0; j < _pages.Count; j++) _pages[j].gameObject.SetActive(j == _page);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            float height = Mathf.Ceil(LayoutUtility.GetPreferredHeight(content)) + ChromeY;
            rt.sizeDelta = new Vector2(width, height);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            // 除錯：排完再量一次捲軸與左內縮，和排版前量的對照（不一樣表示位置跟著寬變，要回來看量法）；
            // 再照量到的值算列的右緣到捲軸左緣、到 viewport 右緣（遮罩）各隔多少（要約 16、要 ≥ 0）。
            // 以前另外直接量這一頁控制項的右緣對照，會量到別頁的列、數字不準（實測量到一般頁的 KeyMode），1.6.0 發布前拿掉
            if (_scroll != null && ItemQuickInfoMod.Debug)
            {
                string how = (measuredUsed ? "捲軸量到的" : "捲軸量不到，用退路 " + SettingsLayout.FallbackScrollbarWidth.ToString("0"))
                             + "＋" + SettingsLayout.ScrollbarGap.ToString("0") + "＋"
                             + (insetUsed ? "左內縮量到的" : "左內縮量不到，用退路 " + SettingsLayout.FallbackRowInset.ToString("0"));
                float after = MeasureScrollbar(), insetAfter = MeasureRowInset();
                float rowsRight = (insetUsed ? inset : SettingsLayout.FallbackRowInset) + labelW + Spacing + controlW;
                float rootW = _scrollRoot != null ? _scrollRoot.rect.width : float.NaN;
                float toBar = rootW - (measuredUsed ? measured : SettingsLayout.FallbackScrollbarWidth) - rowsRight;
                float toMask = RootLocalRight(_scroll.viewport) - rowsRight;
                ItemQuickInfoMod.DebugLog($"設定視窗的捲軸：排版前量到捲軸佔 {measured:0.#}、左內縮 {inset:0.#}，排完再量 {after:0.#}、{insetAfter:0.#}；" +
                                          $"列的右邊留 {_scrollbarRoom:0.#}（{how}）；控制項一欄 {controlW:0}、滑桿 {sliderW:0}、數字 {valueW:0}；" +
                                          $"算出來列的右緣到捲軸左緣 {toBar:0.#}（要約 {SettingsLayout.ScrollbarGap:0}）、到 viewport 右緣 {toMask:0.#}（要 ≥ 0）；" +
                                          $"根物件寬 {rootW:0.#}");
            }
            // 除錯：分頁欄和右邊一欄實際排出來的高（要一樣高；捲動區的 prefab 有邊距時右邊會高一點，實機對照）
            if (ItemQuickInfoMod.Debug)
                ItemQuickInfoMod.DebugLog($"設定視窗的分頁欄：寬 {tabW:0}、每顆 {tabH:0} 高、間距 {tabGap:0}，分頁欄實際 {_tabColumn.rect.height:0.#} 高、" +
                                          $"右邊一欄實際 {_rightColumn.rect.height:0.#} 高（寬 {rightW:0}）；內容 {_contentWidth:0}×{height - ChromeY:0}");
        }

        /// <summary>除錯用：一個 RectTransform 的右緣，換到捲動區根物件的本地座標、從根物件的左緣算起。量不到回 NaN。</summary>
        static float RootLocalRight(RectTransform t)
        {
            try
            {
                if (_scrollRoot == null || t == null) return float.NaN;
                t.GetWorldCorners(_corners);
                float x = float.MinValue;
                for (int i = 0; i < 4; i++) x = Mathf.Max(x, _scrollRoot.InverseTransformPoint(_corners[i]).x);
                return x - _scrollRoot.rect.xMin;
            }
            catch (Exception) { return float.NaN; }
        }

        /// <summary>
        /// 列的左內縮（2026-11-29 重測後補）：捲動區根物件的左緣到 content（ScrollRect.content）左緣的距離，加上 content 排版的左內距
        /// （SetupScroll 歸 0）。列從這裡排起；機器樣式的 prefab 是 10（viewport 貼左、content 是 viewport 寬－12 往右移 4）。
        /// content 的左緣照錨點和位移固定，和視窗寬無關。沒有 content 或出錯回 -1（SettingsLayout.ScrollbarRoom 用退路）。
        /// </summary>
        static float MeasureRowInset()
        {
            try
            {
                if (_scroll == null || _scrollRoot == null) return -1f;
                var c = _scroll.content;
                if (c == null) return -1f;
                c.GetWorldCorners(_corners);
                float xMin = float.MaxValue;
                for (int i = 0; i < 4; i++) xMin = Mathf.Min(xMin, _scrollRoot.InverseTransformPoint(_corners[i]).x);
                var group = c.GetComponent<HorizontalOrVerticalLayoutGroup>();
                return xMin - _scrollRoot.rect.xMin + (group != null ? group.padding.left : 0);
            }
            catch (Exception e)
            {
                ItemQuickInfoMod.DebugLog($"設定視窗：量列的左內縮失敗（用退路）：{e.Message}");
                return -1f;
            }
        }

        /// <summary>
        /// 捲軸實際佔的寬：捲動區根物件（_scrollRoot）的右緣到捲軸（ScrollRect.verticalScrollbar）左緣的距離，在根物件的本地座標量
        /// （捲軸的四個角換到根物件的座標）。prefab 的捲軸靠右錨定、寬固定時和視窗寬無關。沒有捲軸或出錯回 -1（SettingsLayout.ScrollbarRoom 用退路）。
        /// 捲軸用不到時被 ScrollRect 藏起來（AutoHide）也量得到：關著的物件的 RectTransform 照樣算得出位置。
        /// </summary>
        static float MeasureScrollbar()
        {
            try
            {
                if (_scroll == null || _scrollRoot == null) return -1f;
                var bar = _scroll.verticalScrollbar;
                var brt = bar != null ? bar.transform as RectTransform : null;
                if (brt == null) return -1f;
                brt.GetWorldCorners(_corners);
                float xMin = float.MaxValue;
                for (int i = 0; i < 4; i++) xMin = Mathf.Min(xMin, _scrollRoot.InverseTransformPoint(_corners[i]).x);
                return _scrollRoot.rect.xMax - xMin;
            }
            catch (Exception e)
            {
                ItemQuickInfoMod.DebugLog($"設定視窗：量捲軸的寬失敗（用退路）：{e.Message}");
                return -1f;
            }
        }

        /// <summary>
        /// 頁區固定 9 列高：捲動區的根物件設成 PageAreaHeight，排一次以後量 viewport 的高，根物件比 viewport 高（prefab 的邊距）就把差補上，
        /// 讓 viewport 剛好 9 列高（9 列的頁不會多出一點點捲動）。除錯模式 log 每一頁的高、要不要捲。
        /// </summary>
        static void LayoutPageArea(RectTransform content)
        {
            var le = _scrollRoot != null ? _scrollRoot.GetComponent<LayoutElement>() : null;
            if (le == null) return;
            le.minHeight = le.preferredHeight = PageAreaHeight;
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            var viewport = _scroll.viewport != null ? _scroll.viewport : _scroll.transform as RectTransform;
            float extra = viewport != null ? _scrollRoot.rect.height - viewport.rect.height : 0f;
            if (extra > 0.5f)
            {
                le.minHeight = le.preferredHeight = Mathf.Ceil(PageAreaHeight + extra);
                LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            }
            if (!ItemQuickInfoMod.Debug) return;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < _pages.Count; i++)
            {
                for (int j = 0; j < _pages.Count; j++) _pages[j].gameObject.SetActive(j == i);
                LayoutRebuilder.ForceRebuildLayoutImmediate(content);
                // 從內容那層重排，到捲動區的 viewport 就停（它沒有排版元件），頁裡的名稱還沒套上定好的寬、會照新建文字的預設寬換行，量到的高偏大；
                // 所以再從捲動區的 content 重排一次才量（和 SelectPage 一樣）
                if (_scroll.content != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_scroll.content);
                float h = LayoutUtility.GetPreferredHeight(_pages[i]);
                sb.Append(i == 0 ? "" : "、").Append(i).Append(' ').Append(Mathf.Ceil(h)).Append(h > PageAreaHeight + 0.5f ? "（捲）" : "");
            }
            ItemQuickInfoMod.DebugLog($"設定視窗的頁區：{PageAreaHeight:0} 高（捲動區比 viewport 多 {Mathf.Max(0f, extra):0.#}），每一頁的高 {sb}");
        }

        /// <summary>沒有捲動區時的退路（1.6.0 第 ③ 段以前的做法）：頁區的高照最高的那頁，換分頁時視窗不跳。</summary>
        static void LayoutTallestPage(RectTransform content)
        {
            float pageH = 0f;
            for (int i = 0; i < _pages.Count; i++)
            {
                for (int j = 0; j < _pages.Count; j++) _pages[j].gameObject.SetActive(j == i);
                LayoutRebuilder.ForceRebuildLayoutImmediate(content);
                pageH = Mathf.Max(pageH, LayoutUtility.GetPreferredHeight(_pages[i]));
            }
            var hostLe = _pageHost.GetComponent<LayoutElement>();
            hostLe.minHeight = hostLe.preferredHeight = Mathf.Ceil(pageH);
        }

        /// <summary>
        /// 換分頁：只開那一頁、分頁的樣子（選中的金色底深色字、其他米色，分頁欄的分頁全部看得到）；
        /// 頁區捲回最上面（打開、換語言重建時也是這裡）；
        /// 恢復預設的確認取消；子清單收起。save＝記下分頁（打開時照記住的那頁開，不用再寫）。
        /// </summary>
        static void SelectPage(int page, bool save)
        {
            // 換分頁時收起子清單；打開、換語言重建時本來就沒有
            CloseList("換分頁");
            if (page < 0) page = 0;
            if (page >= _pages.Count) page = _pages.Count - 1;
            _page = page;
            for (int i = 0; i < _pages.Count; i++) _pages[i].gameObject.SetActive(i == page);
            for (int i = 0; i < _tabs.Count; i++)
                SettingsSkin.Button(_tabs[i], i == page ? SettingsSkin.Look.On : SettingsSkin.Look.Normal);
            _arm.Cancel();
            ShowArmed(false);
            if (save) Settings.SetWindowTab(page);
            if (_window != null && _window.IsAlive)
            {
                // 捲動區的 content 先照新的那頁排好（高度變了），再捲回最上面
                if (_scroll != null && _scroll.content != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_scroll.content);
                LayoutRebuilder.ForceRebuildLayoutImmediate(_window.ContentRoot);
                if (_scroll != null)
                {
                    _scroll.StopMovement();
                    _scroll.verticalNormalizedPosition = 1f;
                }
            }
            // 變灰：打開、換語言重建時第一次套，換分頁時照樣再對一次（沒變的不動）
            RefreshEnabled(save ? "換分頁" : "打開視窗");
        }

        static void TabClicked(int page)
        {
            try
            {
                Deselect(page >= 0 && page < _tabs.Count ? _tabs[page] : null);
                SelectPage(page, save: true);
            }
            catch (Exception e) { ItemQuickInfoMod.Log.Error($"設定視窗換分頁出錯：{e}"); }
        }

        /// <summary>開關：按一下切換，馬上存檔、生效。按鈕不留在選取狀態：不然按 Enter／空白（遊戲的 Submit）會再切一次。</summary>
        static void ToggleClicked(Row row)
        {
            try
            {
                Deselect(row.Control);
                Settings.Set(row.Def, Settings.Get(row.Def) != 0 ? 0 : 1);
                StyleToggle(row);
                RefreshEnabled($"改了 {row.Def.Key}");
            }
            catch (Exception e) { ItemQuickInfoMod.Log.Error($"設定視窗改 {row.Def.Key} 出錯：{e}"); }
        }

        /// <summary>
        /// 下拉選了一個選項，馬上存檔、生效。這裡不取消選取：TMP_Dropdown.OnSelectItem 先設 value（叫到這裡），
        /// 接著 Hide() 最後又 Select() 把下拉選回來；點外面收起（Blocker）、Esc 收起也一樣。由每幀的 ClearSelection 拿掉。
        /// </summary>
        static void ChoiceClicked(Row row, int index)
        {
            try
            {
                Settings.Set(row.Def, index);
                RefreshEnabled($"改了 {row.Def.Key}");
            }
            catch (Exception e) { ItemQuickInfoMod.Log.Error($"設定視窗改 {row.Def.Key} 出錯：{e}"); }
        }

        /// <summary>開關的樣子：金色底深色字「開」、灰底白字「關」（顏色乘在機器樣式的按鈕圖上，SettingsSkin.Button）。</summary>
        static void StyleToggle(Row row)
        {
            var e = row.Control;
            bool on = Settings.Get(row.Def) != 0;
            e.SetText(SettingDefs.OnOff(on));
            SettingsSkin.Button(e, on ? SettingsSkin.Look.On : SettingsSkin.Look.Off);
        }

        /// <summary>
        /// 有依賴的列變灰、點不動（規則在 SettingDeps.IsEnabled，值保留不改）。打開視窗、換分頁、換語言重建（都經過 SelectPage）、
        /// 任何設定改了（開關、下拉、子清單、拖滑桿）、恢復預設之後叫。每次全部的列都看一遍（11 頁的列打開視窗時一起建好，每列只比一個值），
        /// 只有狀態變了的才動控制項。決定 366 起「狀態圖示」控制的列有 3 列在別頁（機器頁、動物頁）：別頁的列也在 _rows 裡、IsEnabled 讀的是設定的值，
        /// 所以在狀態圖示頁改了，換到那頁時已經是灰的。why 給除錯 log：狀態變了時記一行哪幾個 key 變灰、恢復（打開時本來就能用的不記）。
        /// </summary>
        static void RefreshEnabled(string why)
        {
            System.Text.StringBuilder grey = null, back = null;
            foreach (var r in _rows)
            {
                bool on = SettingDeps.IsEnabled(r.Def, GetValue);
                if (r.StateKnown && r.Enabled == on) continue;
                bool first = !r.StateKnown;
                r.StateKnown = true;
                r.Enabled = on;
                // 剛建好的列本來就能用：第一次是能用的不動它（不替每顆按鈕多掛 CanvasGroup），也不記 log
                if (first && on) continue;
                ApplyEnabled(r, on);
                if (!ItemQuickInfoMod.Debug) continue;
                var sb = on ? (back ??= new System.Text.StringBuilder()) : (grey ??= new System.Text.StringBuilder());
                sb.Append(sb.Length > 0 ? "、" : "").Append(r.Def.Key);
            }
            if (grey != null || back != null)
                ItemQuickInfoMod.DebugLog($"設定視窗（{why}）：變灰 {(grey != null ? grey.ToString() : "（沒有）")}；恢復 {(back != null ? back.ToString() : "（沒有）")}");
        }

        /// <summary>
        /// 一列變灰或恢復。控制項用框架的 CustomUIElement.SetInteractable（關掉 Button、Toggle、Slider、TMP_Dropdown 的 interactable；
        /// 它只替用 SpriteSwap、沒有 disabledSprite 的「按鈕」加 CanvasGroup 調成 0.45、不接滑鼠，下拉與滑桿沒有變淡），所以每一個控制項另外由 Fade 補同樣的
        /// CanvasGroup（框架加過的照用）：
        /// - 開關、下拉、滑桿、勾選清單的按鈕：半透明、不接滑鼠（點下去落到後面的頁區，照樣算點在視窗上、不點到物品）。
        ///   勾選清單的子清單開著時一起收起。
        /// - 名稱的字、滑桿的數字：只調半透明，名稱照樣接滑鼠，後面的 ⓘ 說明照樣滑得到（ⓘ 是名稱字裡的圖，跟著一起變淡）。
        /// </summary>
        static void ApplyEnabled(Row r, bool on)
        {
            if (r.Label != null) Fade(r.Label.root, on, true);
            if (r.Control != null)
            {
                r.Control.SetInteractable(on);
                Fade(r.Control.root, on, on);
            }
            if (r.Value != null) Fade(r.Value.root, on, true);
            if (!on && _listRow == r) CloseList("那一列變灰");
        }

        /// <summary>
        /// 調一個物件的 CanvasGroup（變灰用）：能用時不透明、接滑鼠；變灰時 DisabledAlpha，blocksRaycasts 照給的。
        /// 沒有 CanvasGroup 而且是能用的就不加（沒變灰過的列不多掛元件）。CanvasGroup 的 interactable 不動（框架也不動它）。
        /// </summary>
        static void Fade(GameObject go, bool on, bool blocksRaycasts)
        {
            if (go == null) return;
            var cg = go.GetComponent<CanvasGroup>();
            if (cg == null)
            {
                if (on) return;
                cg = go.AddComponent<CanvasGroup>();
            }
            cg.alpha = on ? 1f : DisabledAlpha;
            cg.blocksRaycasts = on || blocksRaycasts;
        }

        /// <summary>
        /// 恢復預設：第一下變紅「確定？」，ConfirmArm.Window 秒內再按一次才把這一頁恢復預設（Settings.ResetPage），控制項跟著換；
        /// 沒按就在 Tick 變回原狀。
        /// </summary>
        static void ResetClicked()
        {
            try
            {
                Deselect(_reset);
                if (_arm.Press(Time.unscaledTime))
                {
                    Settings.ResetPage((SettingPage)_page);
                    foreach (var r in _rows)
                    {
                        if ((int)r.Def.Page != _page) continue;
                        if (r.Def.IsToggle) StyleToggle(r);
                        else if (r.Def.IsFlags)
                        {
                            // 子清單開著時不收起，樣子跟著換
                            StyleListButton(r);
                            if (_listRow == r) StyleList();
                        }
                        else if (r.Def.IsPercent)
                        {
                            // SetFloat 不通知（不會再叫 SliderMoved）；ResetPage 已經存檔
                            int value = Settings.Get(r.Def);
                            r.Control.SetFloat(value / SettingDef.PercentStep);
                            if (r.Value != null) r.Value.SetText(PercentText(value));
                        }
                        else r.Control.SetIndex(Settings.Get(r.Def));
                    }
                    RefreshEnabled("恢復預設");
                    ShowArmed(false);
                }
                else ShowArmed(true);
            }
            catch (Exception e) { ItemQuickInfoMod.Log.Error($"設定視窗恢復預設出錯：{e}"); }
        }

        /// <summary>恢復預設按鈕的兩種樣子：平常米色；等第二下時紅底「確定？」（照視窗群組的刪除：機器樣式的危險色乘在按鈕圖上、字改淺色）。</summary>
        static void ShowArmed(bool armed)
        {
            var e = _reset;
            if (e == null || e.root == null) return;
            e.SetText(armed ? Loc.Get("ui_reset_sure") : Loc.Get("ui_reset"));
            SettingsSkin.Button(e, armed ? SettingsSkin.Look.Danger : SettingsSkin.Look.Normal);
        }

        /// <summary>按鈕是 EventSystem 的選取物件時清掉（不然按 Enter／空白會被當成 Submit 再按一次）。按完馬上清；漏掉的由每幀的 ClearSelection 補。</summary>
        static void Deselect(CustomUIElement e)
        {
            var es = EventSystem.current;
            if (es == null || e == null || e.root == null) return;
            var sel = es.currentSelectedGameObject;
            if (sel != null && sel.transform.IsChildOf(e.root.transform)) es.SetSelectedGameObject(null);
        }

        /// <summary>
        /// 每幀（Tick 最後）：EventSystem 選著視窗、設定鈕或提示裡的東西時清掉。滑鼠按下 Selectable 時 uGUI 會選它，下拉收起時
        /// （選了選項、點外面、Esc）TMP_Dropdown.Hide 最後又 Select() 自己；留著的話，按空白或 Enter（Submit）會再打開下拉
        /// （打開時整個畫面的滑鼠鍵都不交給遊戲）、再按一次開關，WASD、方向鍵（StandaloneInputModule 的 Move）還會把選取移到旁邊的開關。
        /// 例外：打開的下拉清單裡的選項（清單是下拉的子物件、在視窗底下）要留著，鍵盤上下選才能用；下拉自己（收起後淡出那 0.15 秒
        /// IsExpanded 還是 true）照樣清。平常沒有選取或選的不是我們的，每幀只讀一個屬性。
        /// </summary>
        static void ClearSelection()
        {
            var es = EventSystem.current;
            if (es == null) return;
            var sel = es.currentSelectedGameObject;
            if (sel == null) return;
            var t = sel.transform;
            bool mine = (_window != null && _window.IsAlive && t.IsChildOf(_window.root.transform))
                        || (_button != null && t.IsChildOf(_button.transform))
                        || (_hint != null && t.IsChildOf(_hint.transform));
            if (!mine) return;
            foreach (var dd in _dropdowns)
                if (dd != null && dd.IsExpanded && sel != dd.gameObject && t.IsChildOf(dd.transform)) return;
            es.SetSelectedGameObject(null);
        }

        // ================= 視窗：位置與拖動 =================

        /// <summary>
        /// 打開時的位置：記住的左上角（相對於圖層的中心）往內推到畫面裡；沒記過就放畫面中間。
        /// 視窗的 pivot 改成左上角、錨點在父物件正中：anchoredPosition＝左上角－父物件的中心（照視窗群組），再對齊螢幕像素。
        /// </summary>
        static void PlaceSaved()
        {
            var rt = _window.Rect;
            var parent = rt != null ? rt.parent as RectTransform : null;
            if (parent == null) return;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0f, 1f);
            var pr = parent.rect;
            var center = pr.center;
            float w = rt.sizeDelta.x, h = rt.sizeDelta.y;
            (float left, float top) pos = Settings.TryGetWindowPosition(out float l, out float t)
                ? (l + center.x, t + center.y)
                : WindowPlace.Center(w, h, pr.xMin, pr.yMin, pr.xMax, pr.yMax);
            SetTopLeft(rt, pos.left, pos.top, center, pr);
        }

        /// <summary>夾在範圍裡（WindowPlace.ClampTopLeft）、對齊像素後擺上去。</summary>
        static void SetTopLeft(RectTransform rt, float left, float top, Vector2 center, Rect pr)
        {
            var pos = WindowPlace.ClampTopLeft(left, top, rt.sizeDelta.x, rt.sizeDelta.y, pr.xMin, pr.yMin, pr.xMax, pr.yMax);
            var at = new Vector2(pos.left, pos.top) - center;
            var canvas = rt.GetComponentInParent<Canvas>();
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            rt.anchoredPosition = new Vector2(WindowPlace.SnapToPixel(at.x, scale), WindowPlace.SnapToPixel(at.y, scale));
        }

        /// <summary>標題列（機器樣式外框的 header：有 Image、接得到滑鼠）掛上自己的拖動。找不到標題列就不能拖（只少了這個功能）。</summary>
        static void AttachDrag()
        {
            try
            {
                var title = _window.frame != null ? _window.frame.titleText : null;
                var header = title != null ? title.transform.parent : null;
                if (header == null) { ItemQuickInfoMod.DebugLog("設定視窗：找不到標題列，不能拖"); return; }
                if (header.GetComponent<SettingsDragHandle>() == null) header.gameObject.AddComponent<SettingsDragHandle>();
            }
            catch (Exception e) { ItemQuickInfoMod.DebugLog($"設定視窗：掛拖動失敗（不能拖）：{e.Message}"); }
        }

        /// <summary>
        /// 拖動中（SettingsDragHandle.OnDrag）：照遊戲 UIDragHandler 的算法，螢幕上移動的距離除以 Canvas 的 scaleFactor 加到位置上，
        /// 再夾在所在圖層的範圍裡、對齊像素（照視窗群組的 GroupList.DragBy）。不停靠。子清單的標題列也掛 SettingsDragHandle，拖它就是拖整個視窗。
        /// </summary>
        internal static void DragBy(Vector2 screenDelta)
        {
            if (!IsOpen) return;
            var rt = _window.Rect;
            var parent = rt.parent as RectTransform;
            if (parent == null) return;
            var canvas = rt.GetComponentInParent<Canvas>();
            float scale = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            var pr = parent.rect;
            var cur = rt.anchoredPosition + screenDelta / scale + pr.center;
            SetTopLeft(rt, cur.x, cur.y, pr.center, pr);
            // 子清單跟著設定視窗移動（子物件），每一步重算接哪一邊
            PlaceList();
            _hitFrame = -1;
        }

        /// <summary>拖完（SettingsDragHandle.OnEndDrag）：記下位置。</summary>
        internal static void DragEnded()
        {
            if (!IsOpen) return;
            var rt = _window.Rect;
            Settings.SetWindowPosition(rt.anchoredPosition.x, rt.anchoredPosition.y);
            ItemQuickInfoMod.DebugLog($"設定視窗拖完，左上角 ({rt.anchoredPosition.x:0},{rt.anchoredPosition.y:0})");
        }

        // ================= 設定鈕 =================

        /// <summary>
        /// 設定鈕：在店裡、資訊框顯示時（Hold 按住，或 Toggle 打開；Runner.ShowingFull）畫在 Settings.Corner 那個角，「不顯示」時不畫；
        /// 放開就消失，打開的視窗留著。暫停選單、遊戲選項開著時藏起來（GameMenuOpen：不然蓋在它們上面）。
        /// 出現時、顯示中換了語言（店裡開選項換）時重填字與說明；出現時排到 overlay 層的最後（蓋在框架的 overlay 視窗上面）。
        /// 位置每幀照遊戲畫面的範圍擺（視窗大小、黑邊可能變）。
        /// </summary>
        static void UpdateButton(bool inStore, bool menuOpen, string locale)
        {
            bool show = inStore && !menuOpen && Runner.ShowingFull && Settings.Corner != ButtonCorner.Hidden;
            if (!show)
            {
                if (_button != null && _button.activeSelf) _button.SetActive(false);
                return;
            }
            // 按鈕的字型照建的時候的語言挑（CustomUIMachineryStyle），框架的 overlay 層又不隨場景銷毀：
            // 用英文進過店、再換成中文時，只重填字的話中文字在英文字型裡找不到、整個是空白（2026-11-24 說明圖截圖時看到）。
            // 和提示一樣，換了語言就拆掉重建。
            if (_button != null && !string.Equals(locale, _buttonBuiltLocale, StringComparison.Ordinal)) DestroyButton();
            if (!EnsureButton(locale)) return;
            bool appear = !_button.activeSelf;
            if (appear || !string.Equals(locale, _buttonLocale, StringComparison.Ordinal))
            {
                _buttonLocale = locale;
                _buttonEl.SetText(Loc.Get("ui_button"));
                _buttonEl.SetTooltip(Loc.Get("ui_button_tip"));
            }
            if (appear)
            {
                _button.SetActive(true);
                _button.transform.SetAsLastSibling();
                _hitFrame = -1;
            }
            PlaceCorner((RectTransform)_button.transform, Settings.Corner);
        }

        /// <summary>
        /// 建設定鈕（框架 overlay 層的子物件；CustomUIManager 不在或 overlay 層被銷毀了就重建）：機器樣式的按鈕（CustomUIMachineryStyle.Create：
        /// 遊戲的米色按鈕圖，和設定視窗的米色按鈕同一套），字前面放自己畫的齒輪（IconArt.Gear），大小照內容（ContentSizeFitter）。
        /// </summary>
        static bool EnsureButton(string locale)
        {
            if (_button != null) return true;
            var root = OverlayRoot();
            if (root == null) return false;
            EnsureSprites();
            _button = CustomUIMachineryStyle.Create(CustomUIManager.ElementKind.Button, root);
            _buttonBuiltLocale = locale;
            _buttonLocale = null;
            _button.name = "ItemQuickInfo_SettingsButton";
            _buttonEl = CustomUIElement.Bind(_button, null);
            var gear = new GameObject("gear", typeof(RectTransform));
            gear.transform.SetParent(_button.transform, false);
            gear.transform.SetAsFirstSibling();
            var img = gear.AddComponent<Image>();
            img.sprite = _gear;
            img.raycastTarget = false;
            var le = gear.AddComponent<LayoutElement>();
            le.minWidth = le.preferredWidth = IconArt.Gear[0].Length * IconArt.GearUnitsPerPixel;
            le.minHeight = le.preferredHeight = IconArt.Gear.Length * IconArt.GearUnitsPerPixel;
            var hlg = _button.GetComponent<HorizontalLayoutGroup>();
            if (hlg != null) hlg.spacing = 6f;
            var fit = _button.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            if (_buttonEl.text != null) _buttonEl.text.enableWordWrapping = false;
            SettingsSkin.Button(_buttonEl, SettingsSkin.Look.Normal);
            _buttonEl.OnClick(ButtonClicked);
            _button.SetActive(false);
            return true;
        }

        /// <summary>拆掉設定鈕（換了語言，下一次 EnsureButton 照新的語言建；寫法同 DestroyHint）。</summary>
        static void DestroyButton()
        {
            if (_button != null)
            {
                _button.SetActive(false);
                UnityEngine.Object.Destroy(_button);
            }
            _button = null;
            _buttonEl = null;
            _buttonLocale = _buttonBuiltLocale = null;
            _hitFrame = -1;
        }

        /// <summary>點了設定鈕：打開視窗，已經開著就帶到最前面。按鈕不留在選取狀態（Submit）。</summary>
        static void ButtonClicked()
        {
            try
            {
                Deselect(_buttonEl);
                if (IsOpen) BringToFront();
                else Open();
            }
            catch (Exception e) { ItemQuickInfoMod.Log.Error($"點設定鈕出錯：{e}"); }
        }

        /// <summary>框架 overlay 層的 RectTransform（CustomUIManager 自己的 Canvas，不隨場景銷毀）；沒有 CustomUIManager 時是 null。</summary>
        static RectTransform OverlayRoot()
        {
            var cm = CustomUIManager.Instance;
            if (cm == null) return null;
            try { return cm.GetLayerRoot(CustomUIManager.LAYER_OVERLAY); }
            catch (Exception e)
            {
                ItemQuickInfoMod.LogOnce("找框架的 overlay 層", e);
                return null;
            }
        }

        /// <summary>
        /// 擺到遊戲畫面（GameArea：有黑邊時不放到黑邊上）的某個角，離邊 CornerMargin。pivot 就是那個角，大小變了位置也不跑。對齊螢幕像素。
        /// </summary>
        static void PlaceCorner(RectTransform rt, ButtonCorner corner)
        {
            var parent = rt.parent as RectTransform;
            if (parent == null) return;
            bool top = Corners.IsTop(corner), right = Corners.IsRight(corner);
            var area = GameArea();
            var screen = new Vector2(right ? area.xMax : area.xMin, top ? area.yMax : area.yMin);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, CanvasCamera(rt), out var p)) return;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(right ? 1f : 0f, top ? 1f : 0f);
            float dx = right ? -CornerMargin : CornerMargin;
            float dy = top ? -CornerMargin : CornerMargin;
            SetSnapped(rt, p - parent.rect.center + new Vector2(dx, dy));
        }

        /// <summary>
        /// 擺到遊戲畫面（GameArea）的正中間（第一次進店的提示）。pivot 放左上角、從中心往左上推半個大小再對齊像素：
        /// pivot 放正中的話，寬高是奇數時左上角落在半個像素上，框線會糊。
        /// </summary>
        static void PlaceCenter(RectTransform rt)
        {
            var parent = rt.parent as RectTransform;
            if (parent == null) return;
            var area = GameArea();
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, area.center, CanvasCamera(rt), out var p)) return;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0f, 1f);
            var size = rt.sizeDelta;
            SetSnapped(rt, p - parent.rect.center + new Vector2(-size.x * 0.5f, size.y * 0.5f));
        }

        /// <summary>遊戲畫面的範圍（螢幕像素，LetterboxManager 的遊戲區域）；還沒算好（寬高 0）時用整個螢幕。</summary>
        static Rect GameArea()
        {
            float ax = LetterboxManager.GameAreaX, ay = LetterboxManager.GameAreaY, aw = LetterboxManager.GameAreaWidth, ah = LetterboxManager.GameAreaHeight;
            if (aw <= 0f || ah <= 0f) return new Rect(0f, 0f, Screen.width, Screen.height);
            return new Rect(ax, ay, aw, ah);
        }

        /// <summary>anchoredPosition 對齊螢幕像素（照所在 Canvas 的 scaleFactor）。</summary>
        static void SetSnapped(RectTransform rt, Vector2 at)
        {
            var canvas = rt.GetComponentInParent<Canvas>();
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            rt.anchoredPosition = new Vector2(WindowPlace.SnapToPixel(at.x, scale), WindowPlace.SnapToPixel(at.y, scale));
        }

        /// <summary>Canvas 的相機：螢幕空間覆蓋是 null，螢幕空間相機／世界空間是它的 worldCamera。</summary>
        static Camera CanvasCamera(RectTransform rt)
        {
            var c = rt != null ? rt.GetComponentInParent<Canvas>() : null;
            if (c == null) return null;
            c = c.rootCanvas;
            return c.renderMode == RenderMode.ScreenSpaceOverlay ? null : c.worldCamera;
        }

        // ================= 第一次進店的提示 =================

        /// <summary>
        /// 第一次進店的提示：什麼時候畫在 HintRule.Shows（在店裡、沒按過「知道了」、設定鈕不是「不顯示」、「顯示物品資訊」有綁鍵、
        /// 不在過場、暫停選單與遊戲選項沒開），放在遊戲畫面的正中間（每幀照畫面的範圍擺：視窗大小、黑邊可能變）。
        /// 不自動消失；按了「知道了」才記成看過，沒按就離開店或關遊戲，下次進店再出現。
        /// 字：{0}＝「顯示物品資訊」目前的鍵（遊戲的 KeyBindHelper.KeyName），{1}＝設定鈕的角。語言、鍵、角變了才重填、重排大小（顯示中也會）；
        /// 換了語言先整個重建（外框的字型照建的時候的語言挑）。
        /// </summary>
        static void UpdateHint(bool inStore, bool menuOpen, string locale)
        {
            var corner = Settings.Corner;
            bool show = HintRule.Shows(inStore, Settings.HintSeen, corner, Settings.Key != KeyCode.None, GameState.Cinematic(), menuOpen);
            if (!show)
            {
                if (_hint != null && _hint.activeSelf) _hint.SetActive(false);
                return;
            }
            if (_hint != null && !string.Equals(locale, _hintBuiltLocale, StringComparison.Ordinal)) DestroyHint();
            if (!EnsureHint(locale)) return;
            bool refill = !_hint.activeSelf || !string.Equals(locale, _hintLocale, StringComparison.Ordinal) || Settings.Key != _hintKey || corner != _hintCorner;
            if (refill)
            {
                _hintLocale = locale;
                _hintKey = Settings.Key;
                _hintCorner = corner;
                bool appear = !_hint.activeSelf;
                // 先開起來再量：關著的物件排版不算
                if (appear) _hint.SetActive(true);
                LayoutHint(Loc.Get("ui_hint", KeyBindHelper.KeyName(Settings.Key), SettingDefs.CornerInHint(corner)));
                if (appear)
                {
                    _hitFrame = -1;
                    var size = ((RectTransform)_hint.transform).sizeDelta;
                    ItemQuickInfoMod.DebugLog($"第一次進店的提示：畫面正中間，大小 {size.x:0}×{size.y:0}（設定鈕在 {corner}）");
                }
                // 排到 overlay 層的最後：蓋在設定鈕、框架的 overlay 視窗上面（paper 層的設定視窗本來就在 overlay 層底下）
                _hint.transform.SetAsLastSibling();
            }
            PlaceCenter((RectTransform)_hint.transform);
        }

        /// <summary>
        /// 填字、定大小（照設定視窗的 Layout：機器樣式的外框沒有自動大小）：字的寬照一行的寬，最多 HintMaxWidth、再長換行；
        /// 視窗寬＝內容＋外框左右，標題（mod 名稱）太長時照標題加寬；「知道了」那一列和內容一樣寬、按鈕靠右。高＝內容排版後的高＋外框上下。
        /// </summary>
        static void LayoutHint(string text)
        {
            var rt = (RectTransform)_hint.transform;
            _hintLabel.SetText(text);
            string ok = Loc.Get("ui_hint_ok");
            _hintOk.SetText(ok);
            float textW = Mathf.Ceil(Mathf.Min(TextWidth(_hintLabel) + 2f, HintMaxWidth));
            _hintLabel.SetFixedWidth(textW);
            float okW = Mathf.Ceil(TextWidth(_hintOk, ok) + ButtonPadding);
            _hintOk.SetFixedWidth(okW);
            float width = Mathf.Max(textW, okW) + ChromeX;
            var frame = _hint.GetComponent<CustomUIWindowFrame>();
            var title = frame != null ? frame.titleText : null;
            if (title != null) width = Mathf.Max(width, Mathf.Ceil(title.GetPreferredValues().x) + TitleRoom);
            var okRow = _hintOk.root.transform.parent.GetComponent<LayoutElement>();
            if (okRow != null) okRow.minWidth = okRow.preferredWidth = width - ChromeX;
            // 先定寬再量高（換行後的高要在寬定了以後才知道）；重排從內容那層開始
            var content = frame != null && frame.contentRoot != null ? frame.contentRoot : rt;
            rt.sizeDelta = new Vector2(width, Mathf.Max(rt.sizeDelta.y, 100f));
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            float height = Mathf.Ceil(LayoutUtility.GetPreferredHeight(content)) + ChromeY;
            rt.sizeDelta = new Vector2(width, height);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        }

        /// <summary>
        /// 建提示（框架 overlay 層的子物件）：和設定視窗同一套的外框（CustomUIMachineryStyle.CreateFrame，SettingsSkin.Frame 上成米色：
        /// 灰色金屬框、深色標題列、米色內頁），標題寫 mod 名稱（ui_button），內容是一段深色字
        /// （一般列的字，和設定視窗的設定名稱一樣大）＋靠右一顆米色的「知道了」。
        /// 直接用外框、不用 CustomUIManager.CreateWindow：登記成框架的視窗的話，框架的 HandleEscape 與一鍵關窗會把它關掉（按 Esc 不能關），
        /// 而且外框的 × 和拖動可以直接拿掉。外框自帶的 UIDragHandler 關掉（不能拖），× 藏起來（只有「知道了」記成看過）。
        /// </summary>
        static bool EnsureHint(string locale)
        {
            if (_hint != null) return true;
            var root = OverlayRoot();
            if (root == null) return false;
            _hint = CustomUIMachineryStyle.CreateFrame(root);
            _hint.name = "ItemQuickInfo_FirstHint";
            _hintBuiltLocale = locale;
            // 外框的根物件的圖本來就接得到滑鼠（CreateFrame 開了 raycastTarget）：點內容區的空白也算點在提示上（HitNow、FilterPress）
            var frame = _hint.GetComponent<CustomUIWindowFrame>();
            if (frame != null)
            {
                if (frame.dragHandle != null) frame.dragHandle.enabled = false; // 和框架的 SetDraggable(false) 一樣
                if (frame.closeButton != null) frame.closeButton.gameObject.SetActive(false);
                if (frame.titleText != null) frame.titleText.text = Loc.Get("ui_button");
            }
            SettingsSkin.Try("提示的外框", () => SettingsSkin.Frame(_hint));
            Transform content = frame != null && frame.contentRoot != null ? (Transform)frame.contentRoot : _hint.transform;
            var label = CustomUIMachineryStyle.Create(CustomUIManager.ElementKind.Label, content);
            _hintLabel = CustomUIElement.Bind(label, null);
            if (_hintLabel.text != null) _hintLabel.text.enableWordWrapping = true;
            SettingsSkin.Label(_hintLabel);
            // 「知道了」那一列：和內容一樣寬（LayoutHint 定）、按鈕靠右
            var row = new GameObject("ok_row", typeof(RectTransform));
            row.transform.SetParent(content, false);
            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleRight;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            row.AddComponent<LayoutElement>();
            var okGo = CustomUIMachineryStyle.Create(CustomUIManager.ElementKind.Button, row.transform);
            _hintOk = CustomUIElement.Bind(okGo, null);
            if (_hintOk.text != null) _hintOk.text.enableWordWrapping = false;
            SettingsSkin.Button(_hintOk, SettingsSkin.Look.Normal);
            _hintOk.OnClick(HintOkClicked);
            _hint.SetActive(false);
            return true;
        }

        /// <summary>拆掉提示（換了語言，下一次 EnsureHint 照新的語言建）。</summary>
        static void DestroyHint()
        {
            if (_hint != null)
            {
                _hint.SetActive(false);
                UnityEngine.Object.Destroy(_hint);
            }
            _hint = null;
            _hintLabel = _hintOk = null;
            _hintBuiltLocale = null;
            _hitFrame = -1;
        }

        /// <summary>按了「知道了」：記成看過（存 ModData），之後不再出現。</summary>
        static void HintOkClicked()
        {
            try
            {
                Deselect(_hintOk);
                Settings.MarkHintSeen();
                if (_hint != null) _hint.SetActive(false);
                _hitFrame = -1;
                ItemQuickInfoMod.DebugLog("第一次進店的提示：按了知道了");
            }
            catch (Exception e) { ItemQuickInfoMod.Log.Error($"按提示的知道了出錯：{e}"); }
        }

        // ================= 擋住點到後面的物品 =================

        static bool AnyVisible => IsOpen || (_button != null && _button.activeSelf) || (_hint != null && _hint.activeSelf);

        /// <summary>有打開的下拉選單（它的清單與點外面就收起來的 Blocker 掛在 Canvas 底下、不在視窗裡）。</summary>
        static bool AnyExpanded()
        {
            if (_window == null) return false;
            foreach (var dd in _dropdowns)
                if (dd != null && dd.IsExpanded) return true;
            return false;
        }

        /// <summary>
        /// 這一幀滑鼠最上面的命中物是哪一樣的（EventSystem.RaycastAll 的第一個是視窗、設定鈕或提示的子物件）。只看幾何會錯：
        /// 視窗開著時升上來的箱子視窗、別的 mod 的介面可能蓋在上面，點它們不算（照視窗群組）。一幀只打一次射線。
        /// </summary>
        static Hit HitNow()
        {
            int frame = Time.frameCount;
            if (_hitFrame == frame) return _hit;
            _hitFrame = frame;
            _hit = Hit.None;
            if (!AnyVisible) return _hit;
            try
            {
                var es = EventSystem.current;
                if (es == null) return _hit;
                // PointerEventData 重用（每次 new 會配置記憶體）；它記著建它的 EventSystem，換了（換場景）才重建
                if (_pointer == null || _pointerEs != es)
                {
                    _pointer = new PointerEventData(es);
                    _pointerEs = es;
                }
                var m = Input.mousePosition;
                _pointer.position = new Vector2(m.x, m.y);
                _hits.Clear();
                es.RaycastAll(_pointer, _hits);
                if (_hits.Count == 0) return _hit;
                var go = _hits[0].gameObject;
                _hits.Clear(); // 不留著命中物的參照到下一次
                if (go == null) return _hit;
                var t = go.transform;
                if (IsOpen && t.IsChildOf(_window.root.transform)) _hit = Hit.Window;
                else if (_button != null && _button.activeSelf && t.IsChildOf(_button.transform)) _hit = Hit.Button;
                else if (_hint != null && _hint.activeSelf && t.IsChildOf(_hint.transform)) _hit = Hit.Hint;
            }
            catch (Exception e) { ItemQuickInfoMod.DebugLog($"判斷滑鼠在不在設定視窗上失敗：{e.Message}"); }
            return _hit;
        }

        /// <summary>滑鼠在視窗、設定鈕、提示上，或有打開的下拉選單。</summary>
        internal static bool MouseOverMine()
        {
            try { return AnyExpanded() || HitNow() != Hit.None; }
            catch { return false; }
        }

        static readonly KeyCode[] MouseKeys =
            { KeyCode.Mouse0, KeyCode.Mouse1, KeyCode.Mouse2, KeyCode.Mouse3, KeyCode.Mouse4, KeyCode.Mouse5, KeyCode.Mouse6 };
        static int _filteredFrame = -1;

        /// <summary>
        /// 遊戲的輸入處理器這一幀要收到的按鍵（InputActionHandler.UpdatePress 之前，Patches.cs）：滑鼠在視窗、設定鈕、提示上（或下拉選單開著）時
        /// 把滑鼠鍵拿掉，點它們不會對底下的物品動作（遊戲找物品的射線會穿過它們）。雙擊處理器照遊戲 ItemSelectHandler 的做法叫 ConsumePress
        /// （照視窗群組的 GroupList.FilterPress）。鍵盤的鍵照常。
        /// </summary>
        internal static void FilterPress(InputActionHandler handler, ISet<KeyCode> keysPressed)
        {
            if (keysPressed == null || keysPressed.Count == 0 || !AnyVisible) return;
            try
            {
                bool mouse = false;
                foreach (var k in MouseKeys)
                    if (keysPressed.Contains(k)) { mouse = true; break; }
                if (!mouse || !MouseOverMine()) return;
                if (handler is ItemMouseDoubleClickHandler doubleClick) doubleClick.ConsumePress();
                else
                    foreach (var k in MouseKeys) keysPressed.Remove(k);
                if (_filteredFrame != Time.frameCount)
                {
                    _filteredFrame = Time.frameCount;
                    ItemQuickInfoMod.DebugLog("滑鼠在設定視窗（或設定鈕、提示）上按下：不交給遊戲的物品操作");
                }
            }
            catch (Exception e) { ItemQuickInfoMod.DebugLog($"擋設定視窗上的滑鼠鍵出錯（照遊戲原本的處理）：{e.Message}"); }
        }

        /// <summary>
        /// 滾輪（InputActionHandler.UpdateMouseScroll 之前，Patches.cs；那裡先看這一幀有沒有捲動，沒捲動不叫這裡）：
        /// 滑鼠在視窗上時不交給遊戲（不捲底下的倉庫）。
        /// </summary>
        internal static bool BlocksScroll()
        {
            if (!AnyVisible) return false;
            return MouseOverMine();
        }

        /// <summary>丟垃圾鍵（StoreUIManager.TryTrashHoveredItem 之前，Patches.cs）：滑鼠在視窗上時不丟（它的射線會穿過視窗、丟掉底下的物品）。</summary>
        internal static bool BlocksTrash()
        {
            if (!AnyVisible || !MouseOverMine()) return false;
            ItemQuickInfoMod.DebugLog("滑鼠在設定視窗上：丟垃圾鍵不動作");
            return true;
        }

        // ================= Esc =================

        /// <summary>
        /// 這一幀的 Esc 是不是被下拉選單用掉了：下拉選單開著（或上一幀結束時開著：EventSystem 比遊戲的 Update 先跑時，下拉選單自己先收起來了）
        /// 就收起下拉選單、用掉，視窗留著。遊戲的 CustomUIManager.HandleEscape、StoreUIManager.ResolveEscape 的攔截與每幀都問這裡，
        /// 誰先跑不一定，第一次問的那個動手，同一幀之後都拿同一個答案（照視窗群組的 GroupList.ConsumeEscape）。
        /// </summary>
        internal static bool ConsumeEscape()
        {
            int frame = Time.frameCount;
            if (_escFrame == frame) return _escConsumed;
            if (_window == null) return false; // 平常每幀到這裡就結束
            _escFrame = frame;
            _escConsumed = false;
            try
            {
                if (!KeyBindHelper.GetBackDown()) return false;
                if (!_expandedLastFrame && !AnyExpanded()) return false;
                foreach (var dd in _dropdowns)
                    if (dd != null && dd.IsExpanded) dd.Hide();
                _escConsumed = true;
                ItemQuickInfoMod.DebugLog("Esc：收起設定視窗的下拉選單，遊戲這一幀的 Esc 不動作（視窗留著）");
                return true;
            }
            catch (Exception e)
            {
                ItemQuickInfoMod.DebugLog($"處理 Esc 出錯（照遊戲原本的處理）：{e.Message}");
                return _escConsumed;
            }
        }

        /// <summary>
        /// 遊戲的 StoreUIManager.CloseTopmostEscapeTarget 之前（Patches.cs；ResolveEscape 前面的取消都沒動作，輪到關最上面的那一步）：
        /// 視窗開著而且在最上面（OnTop）就正式關掉、回傳 true＝處理掉了，原方法不跑。不攔的話原方法會把視窗當最上面的紙張面板直接 SetActive(false)。
        /// 其他回傳 false，原方法照跑（照視窗群組的 GroupList.CloseIfTopmost）。
        /// </summary>
        internal static bool CloseIfTopmost()
        {
            try
            {
                if (!IsOpen || !OnTop()) return false;
                _escClosedFrame = Time.frameCount;
                Close("Esc（最上面是設定視窗）");
                return true;
            }
            catch (Exception e)
            {
                ItemQuickInfoMod.DebugLog($"Esc 關設定視窗出錯（照遊戲原本的處理）：{e.Message}");
                return false;
            }
        }

        /// <summary>
        /// 視窗是不是最上面的（和遊戲的 StoreUIManager.CloseTopmostEscapeTarget 同一套比法，照視窗群組的 GroupList.OnTop）：看得到的可移動箱子視窗的
        /// focusStamp、紙張面板 Canvas 底下其他開著的面板與停靠到黑邊的面板的 PaperPanelFocusStamp，視窗的編號不比它們舊才算。
        /// 視窗沒有 PaperPanelFocusStamp（用 overlay 層時）一律算最上面。只在按了 Esc 的那一幀用，不快取。
        /// </summary>
        static bool OnTop()
        {
            if (!IsOpen) return false;
            try
            {
                var root = _window.root;
                var mine = root.GetComponent<PaperPanelFocusStamp>();
                if (mine == null) return true;
                long stamp = mine.stamp;
                var wh = WindowsHandler.current;
                if (wh != null && wh.visibleWindows != null)
                    foreach (var w in wh.visibleWindows)
                        if (w != null && w.canMove && w.focusStamp > stamp) return false;
                var ui = StoreUIManager.Instance;
                var paper = ui != null ? ui.paperUICanvasObject : null;
                if (paper != null)
                {
                    foreach (Transform t in paper.transform)
                        if (t.gameObject != root && t.gameObject.activeSelf && PaperPanelFocusStamp.GetStamp(t.gameObject) > stamp) return false;
                    foreach (var p in UIDragHandler.GetActiveDockedPanels(paper.transform))
                        if (p != null && p != root && PaperPanelFocusStamp.GetStamp(p) > stamp) return false;
                }
            }
            catch (Exception e) { ItemQuickInfoMod.DebugLog($"判斷設定視窗在不在最上面失敗（當成在最上面）：{e.Message}"); }
            return true;
        }

        /// <summary>
        /// 遊戲的 CustomUIManager.HandleEscape 之前（Patches.cs；照視窗群組的 GroupList.BeforeFrameworkEscape）：這一幀的 Esc 被下拉選單用掉就整個跳過；
        /// 這一幀已經在 CloseTopmostEscapeTarget 關了視窗也跳過；視窗在最上面也跳過（不讓它連帶關掉漏斗這類別的框架視窗，交給 ResolveEscape
        /// 照遊戲的順序）。不在最上面時照跑，但先把視窗的 closeOnEscape 關掉、跑完開回來：一個 Esc 只關一樣東西。
        /// </summary>
        internal static bool BeforeFrameworkEscape()
        {
            if (ConsumeEscape()) return false;
            if (_escClosedFrame == Time.frameCount) return false;
            try
            {
                if (IsOpen && KeyBindHelper.GetBackDown())
                {
                    if (OnTop())
                    {
                        ItemQuickInfoMod.DebugLog("Esc：設定視窗在最上面，框架的 Esc 這一幀不跑，交給遊戲照順序處理（取消或關視窗）");
                        return false;
                    }
                    if (_window.closeOnEscape)
                    {
                        _window.closeOnEscape = false;
                        _escSuspended = true;
                    }
                }
            }
            catch (Exception e) { ItemQuickInfoMod.DebugLog($"處理框架的 Esc 失敗（照遊戲原本的處理）：{e.Message}"); }
            return true;
        }

        /// <summary>遊戲的 CustomUIManager.HandleEscape 之後（Patches.cs）：BeforeFrameworkEscape 關掉的 closeOnEscape 開回來。</summary>
        internal static void AfterFrameworkEscape() => RestoreCloseOnEscape();

        static void RestoreCloseOnEscape()
        {
            if (!_escSuspended) return;
            _escSuspended = false;
            try
            {
                if (_window != null && _window.IsAlive) _window.closeOnEscape = true;
            }
            catch (Exception e) { ItemQuickInfoMod.DebugLog($"設定視窗的 closeOnEscape 開回來失敗：{e.Message}"); }
        }
    }

    /// <summary>
    /// 設定視窗的滑桿放開滑鼠（拖的時候生效、放開才存檔）。掛在滑桿的根物件上（和 Slider 同一個物件：按下時 EventSystem 的 pointerPress
    /// 就是它，放開的事件也送到這裡，同一個物件上每個實作 IPointerUpHandler 的元件都會收到）；點軌道跳過去的那一下也是按下、放開。
    /// 放開在滑桿外面也會收到（送給按下時的物件）。拖到一半關掉視窗收不到，由 SettingsUI.Cleanup 存。
    /// </summary>
    public sealed class SettingsSliderRelease : MonoBehaviour, IPointerUpHandler
    {
        public void OnPointerUp(PointerEventData eventData)
        {
            try { SettingsUI.SliderReleased(); }
            catch (Exception e) { ItemQuickInfoMod.DebugLog($"設定視窗放開滑桿出錯：{e.Message}"); }
        }
    }

    /// <summary>
    /// 設定視窗標題列的拖動（照視窗群組的 GroupListDragHandle）。不用框架外框自帶的 UIDragHandler：它會把面板停靠到畫面兩側的黑邊
    /// （離開紙張面板的 Canvas），也容許 75% 跑到外面。只收滑鼠左鍵。按下時的滑鼠鍵已經被 SettingsUI.FilterPress 擋在遊戲的物品處理器外面。
    /// </summary>
    public sealed class SettingsDragHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public void OnBeginDrag(PointerEventData eventData) { }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            try { SettingsUI.DragBy(eventData.delta); }
            catch (Exception e) { ItemQuickInfoMod.DebugLog($"設定視窗拖動出錯：{e.Message}"); }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            try { SettingsUI.DragEnded(); }
            catch (Exception e) { ItemQuickInfoMod.DebugLog($"設定視窗拖完出錯：{e.Message}"); }
        }
    }
}
