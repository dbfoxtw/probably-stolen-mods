using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProbablyStolenPrinterChipHelper
{
    /// <summary>
    /// 換掉可編程3D印表機晶片的視窗：遊戲打開、重建視窗都經過私有的 OpenWindow(chip, playSound)
    /// （公開的 OpenWindow(chip) 是 playSound＝true；拿可編程晶片掃描時遊戲在 openChip＝那張晶片時叫 Rebuild＝playSound＝false），
    /// 這裡 Prefix 它：「用新的編程選單」開著、準備好了就建我們的視窗、回傳 false 不跑原版；否則回傳 true，原版完全照舊。
    /// 我們的視窗出錯時靜靜關掉做到一半的視窗、關掉新選單、記一次警告、這次就退回原版（ChipMenu.TryOpen）。
    /// 目標用 Prepare＋TargetMethod 找（官方格式寫法.md）：遊戲改了這個私有方法時略過這個攔截、Init 記一次警告、新選單當作關掉，
    /// 不會讓 PatchAll 丟例外、整個 mod（連提示框）不能啟用。Prepare 在 Init 之前跑，那時還沒有 log，結果記在 Target，Init 再寫。
    /// 參數用 __0、__1（照位置綁）：遊戲改了參數名時，照名字綁的話 PatchAll 會丟例外（官方格式寫法.md「反射」）。
    /// 新選單的按鈕做完動作後也經過這裡重建（ChipMenu.Rebuild 呼叫 Target）：新選單關掉時自然換成原版的視窗。
    /// </summary>
    [HarmonyPatch]
    static class OpenWindowPatch
    {
        /// <summary>找到的目標（私有的 OpenWindow(GameItem, bool)）；找不到是 null。</summary>
        internal static MethodInfo Target;
        /// <summary>Prefix 自己的關閉旗標：萬一連 ChipMenu 這個類別都載入失敗，靠它停手，不會每次開窗都丟一次例外。</summary>
        static bool _off;

        static MethodInfo Find()
        {
            try { return AccessTools.Method(typeof(ProgrammableChipHelper), "OpenWindow", new[] { typeof(GameItem), typeof(bool) }); }
            catch (Exception) { return null; }
        }

        static bool Prepare()
        {
            try { Target = Find(); }
            catch (Exception) { Target = null; }
            return Target != null;
        }

        static MethodBase TargetMethod() => Target ?? Find();

        static bool Prefix(GameItem __0, bool __1)
        {
            if (_off) return true;
            try { return !ChipMenu.TryOpen(__0, __1); }
            catch (Exception e)
            {
                // TryOpen 自己會接住建視窗的例外；會到這裡的是讀設定、讀旗標這種更外層的失敗（例如類別載入失敗）
                _off = true;
                try { ChipMenu.Disable(e); }
                catch (Exception) { }
                return true;
            }
        }
    }

    /// <summary>
    /// 新的編程選單。保留原版的行為：同一個視窗 id、paper 外觀、可拖、Esc 關；同一張晶片再打開一次就關掉；
    /// 遊戲的私有靜態欄位 openChip、silentClose、listContent 照原版的語意維護（遊戲掃描後要不要 Rebuild 看 openChip）；
    /// 音效、能不能按的規則照原版，啟用、刪除、掃描都呼叫遊戲的公開方法。
    /// </summary>
    static class ChipMenu
    {
        /// <summary>和原版同一個視窗 id：原版開著時我們建的會蓋掉它（CustomUIManager.CreateWindow 先關同 id 的），反過來也一樣。</summary>
        const string WindowId = "programmable_printer_chip";
        /// <summary>原版 640×375；多了圖示、下拉選單與搜尋框，放大一點。</summary>
        const float WindowWidth = 760f, WindowHeight = 520f;
        const float ListMinHeight = 260f;
        const float IconSize = 40f;
        /// <summary>
        /// 分類下拉與模組下拉的寬度上限（縮到剛好放得下最長的選項，但不讓搜尋框被擠掉）：
        /// 那一列大約 720，兩個上限加兩個間距剛好留 SearchPreferredWidth 給搜尋框（ChipRules.CategoryMaxWidth、NeedMaxWidth 的註解）。
        /// </summary>
        const float CategoryMaxWidth = ChipRules.CategoryMaxWidth, NeedMaxWidth = ChipRules.NeedMaxWidth;
        /// <summary>下拉選單最窄多寬；量不到字寬時（沒有 caption 元件）就用它加上箭頭與內距的估計值。</summary>
        const float DropdownMinWidth = 80f, DropdownFallbackPad = 40f;
        /// <summary>
        /// 下拉展開的清單（FitDropdownList）：量完再多留的寬（和 FitDropdown 的 +6 一樣）；捲動條的寬量不到時的估計值
        /// （遊戲的 DropdownPrefab 捲動條寬 20，2026-12-19 用 UnityPy 讀 sharedassets0.assets）；項目的字到清單外框的留白量不到時的估計值
        /// （只算 Item Label 那份：prefab 是左右 20.5；捲動條那份另外由 ChipRules.ListMargin 加，不重複算）；
        /// 清單最寬多少（視窗寬 760 扣掉左右內距：清單再寬就超出視窗）。
        /// </summary>
        const float DropdownListExtra = 6f, ScrollbarFallbackWidth = 20f, ItemLabelFallbackPad = 24f, ListMaxWidth = 600f;
        /// <summary>搜尋框的偏好寬度（剩下的寬度靠 flexible 全部給它）；兩個下拉的上限照它算，任何語言都至少留這麼寬。</summary>
        const float SearchPreferredWidth = ChipRules.SearchMinWidth;
        /// <summary>清單右邊數值欄最窄多寬；實際照這次清單裡最寬的值定，各列一樣寬才對齊。</summary>
        const float ValueMinWidth = 40f;
        /// <summary>
        /// 「使用中」標籤與「啟用」按鈕那一欄（FitActionColumn）：按鈕的字左右的內距量不到時用的估計值（遊戲框架的按鈕左右各 12，物品速覽查過），
        /// 和量完再多留的寬度（免得剛好被切到）。
        /// </summary>
        const float ButtonFallbackPad = 24f, ActionExtra = 4f;
        /// <summary>打字停下來多久才重建清單（秒）：連續打字時不每個字都重建（遊戲自己的物品生成器用 0.3 秒，這裡短一點，看起來是即時的）。</summary>
        const float SearchDelay = 0.15f;

        /// <summary>新選單關掉了（遊戲改了用到的地方，或我們的視窗出錯）：之後一律走原版，直到重開遊戲。</summary>
        internal static bool Disabled;

        // 選的分類、模組、搜尋字與排列：遊戲開著時記住，關遊戲就回到「全部」、「全部」、清空、照名稱
        static Category _category = Category.All;
        static Need _need = Need.All;
        static string _search = "";
        static SortKind _sort = SortKind.Name;
        /// <summary>
        /// 方向按鈕按了沒：false＝那種排法的預設方向。和排列一樣遊戲開著時記住、關遊戲回到預設（不存設定）；
        /// 換排法時回到 false（OnSortChanged）。
        /// </summary>
        static bool _reversed;

        // 目前開著的視窗
        static GameItem _chip;
        static CustomUIWindow _window;
        static RectTransform _list;
        static List<RecipeEntry> _entries = new List<RecipeEntry>();
        static readonly Dictionary<string, ChipInfo> _infos = new Dictionary<string, ChipInfo>();
        static List<Category> _dropdownCats = new List<Category>();
        /// <summary>模組下拉每個選項是哪一種（下拉的索引 → Need；只列這片晶片裡有的）。</summary>
        static List<Need> _dropdownNeeds = new List<Need>();
        static PrinterContext _ctx;
        static string _activeId = "";
        static bool _busy;
        /// <summary>打字後要重建清單的時間（Time.unscaledTime）；負的＝沒有。</summary>
        static float _searchDue = -1f;
        /// <summary>搜尋框（打字時擋空白鍵與 Esc 用，SearchKeys 看它有沒有焦點）。</summary>
        static TMP_InputField _searchInput;
        /// <summary>
        /// 排列下拉右邊的方向按鈕：在「已存配方」那一列、不在清單裡，只重建清單時不會重建，所以留著參照、直接改它的字。
        /// CustomUIElement 是一般的 C# 物件；視窗關掉後按鈕跟著銷毀，用它的 IsAlive（root 的 Unity == null 判斷）看。
        /// </summary>
        static CustomUIElement _dirButton;
        /// <summary>
        /// 三個下拉（排列、分類、模組；選完選項後清掉 EventSystem 的選取用，ClearDropdownSelection）：TMP_Dropdown 選完選項時 Hide() 最後會
        /// Select() 自己，之後按 Submit（遊戲的 InputManager：Enter、空白鍵）會再打開下拉。視窗關掉後跟著銷毀（Unity 的 == null）。
        /// </summary>
        static TMP_Dropdown _sortDropdown, _categoryDropdown, _needDropdown;
        /// <summary>按 Enter 後要重新取得焦點的搜尋框與那時的幀；取得焦點後把游標移到字尾（Tick）。</summary>
        static TMP_InputField _refocusInput;
        static int _refocusFrame;
        /// <summary>這次清單的數值欄（元件與寫上去的字）：全部建好後量最寬的，各列設成一樣寬（FitValueColumn）。</summary>
        static readonly List<KeyValuePair<CustomUIElement, string>> _valueLabels = new List<KeyValuePair<CustomUIElement, string>>();
        /// <summary>這次清單的「使用中」標籤（false）與「啟用」按鈕（true）：全部建好後設成同一個寬（FitActionColumn），數值欄與刪除按鈕才對齊。</summary>
        static readonly List<KeyValuePair<CustomUIElement, bool>> _actionCells = new List<KeyValuePair<CustomUIElement, bool>>();
        /// <summary>除錯 log：上次設的那一欄寬（變了才記一行，打字重建清單時不洗版）。</summary>
        static float _lastActionWidth = -1f;

        static bool _refsChecked;

        // ---- 遊戲的私有靜態欄位 ----
        // AccessTools.Field(typeof(ProgrammableChipHelper), "名稱")：非泛型、型別追得到 typeof，遊戲的掃描認得是遊戲的型別。
        // 不用泛型的 StaticFieldRefAccess<F>：掃描把泛型參數當成反射的目標，F 是 bool、RectTransform 時算 reflection-external（2026-12-19 modscan 實測）。
        static System.Reflection.FieldInfo _openChipField, _silentCloseField, _listContentField;

        static GameItem OpenChip
        {
            get => (GameItem)_openChipField.GetValue(null);
            set => _openChipField.SetValue(null, value);
        }

        static bool SilentClose
        {
            get => (bool)_silentCloseField.GetValue(null);
            set => _silentCloseField.SetValue(null, value);
        }

        static RectTransform ListContent
        {
            set => _listContentField.SetValue(null, value);
        }

        /// <summary>第一次打開時找三個私有欄位、確認型別對；找不到（遊戲改名、改型別）就關掉新選單、走原版。</summary>
        static bool EnsureRefs()
        {
            if (_refsChecked) return true;
            try
            {
                _openChipField = AccessTools.Field(typeof(ProgrammableChipHelper), "openChip");
                _silentCloseField = AccessTools.Field(typeof(ProgrammableChipHelper), "silentClose");
                _listContentField = AccessTools.Field(typeof(ProgrammableChipHelper), "listContent");
                if (_openChipField == null || _openChipField.FieldType != typeof(GameItem) || !_openChipField.IsStatic
                    || _silentCloseField == null || _silentCloseField.FieldType != typeof(bool) || !_silentCloseField.IsStatic
                    || _listContentField == null || _listContentField.FieldType != typeof(RectTransform) || !_listContentField.IsStatic)
                    throw new MissingFieldException("ProgrammableChipHelper", "openChip／silentClose／listContent");
                _refsChecked = true;
                return true;
            }
            catch (Exception e)
            {
                Disable(e);
                return false;
            }
        }

        internal static void Disable(Exception e)
        {
            if (Disabled) return;
            Disabled = true;
            PrinterChipHelperMod.Log.Warning($"新的編程選單出錯（{e.GetType().Name}：{e.Message}），之後可編程晶片的視窗照原版：{e}");
        }

        /// <summary>
        /// 攔截與按鈕共用的入口：新選單能用（Init 跑完、沒關掉、設定開著）就建我們的視窗，回傳 true（不跑原版）；否則回傳 false 交給原版。
        /// 建到一半出錯：靜靜關掉做到一半的視窗、清掉遊戲的 openChip（Abort），關掉新選單、記一次警告，回傳 false 讓原版重新開一個。
        /// 不收乾淨的話，原版看到同一張晶片的視窗還活著，會走「再開一次＝關掉」，玩家第一次點只聽到關窗聲。
        /// </summary>
        internal static bool TryOpen(GameItem chip, bool playSound)
        {
            if (!PrinterChipHelperMod.Ready || Disabled || chip == null || !Settings.NewMenu) return false;
            try { return Open(chip, playSound); }
            catch (Exception e)
            {
                Abort();
                Disable(e);
                return false;
            }
        }

        /// <summary>
        /// 建視窗失敗後收拾：同 id 的視窗還活著就靜靜關掉（silentClose＝true，不播關窗音效；不管是做到一半的，還是重建前的舊視窗，
        /// 原版接著會重新開一個），再清掉遊戲的 openChip、listContent 與我們自己的狀態。每一步各自 try，收拾本身出錯不往外丟。
        /// </summary>
        static void Abort()
        {
            try
            {
                var mgr = CustomUIManager.Instance;
                var window = mgr != null ? mgr.GetWindow(WindowId) : null;
                if (window != null && window.IsAlive)
                {
                    if (_refsChecked) SilentClose = true;
                    try { window.Close(); }
                    finally { if (_refsChecked) SilentClose = false; }
                }
            }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("收拾做到一半的新選單", e); }
            try
            {
                if (_refsChecked)
                {
                    OpenChip = null;
                    ListContent = null;
                }
            }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("清掉遊戲的 openChip", e); }
            ClearState();
        }

        static void ClearState()
        {
            _chip = null;
            _window = null;
            _list = null;
            _searchInput = null;
            _dirButton = null;
            _sortDropdown = null;
            _categoryDropdown = null;
            _needDropdown = null;
            _refocusInput = null;
            _searchDue = -1f;
            _valueLabels.Clear();
            _actionCells.Clear();
        }

        /// <summary>搜尋框現在有沒有焦點（SearchKeys 每幀問）。視窗關掉後輸入框跟著銷毀，Unity 的 == null 成立。</summary>
        internal static bool SearchFocused()
        {
            var input = _searchInput;
            return input != null && input.isFocused;
        }

        /// <summary>
        /// 打開或重建（照原版 OpenWindow 的流程）。回傳 true＝處理了（不跑原版）；false＝交給原版（例如沒有 CustomUIManager，原版自己記錯誤）。
        /// 和原版唯一的不同：視窗被遊戲藏起來（還活著、但看不到）時，同一張晶片再打開是重建、不是關掉。
        /// 只從 TryOpen 叫：出錯時由它收拾、退回原版。
        /// </summary>
        static bool Open(GameItem chip, bool playSound)
        {
            var mgr = CustomUIManager.Instance;
            if (mgr == null || !EnsureRefs()) return false;
            PrinterChipHelperMod.EnsureDebugFlag();

            var window = mgr.GetWindow(WindowId);
            bool alive = window != null && window.IsAlive;
            bool same = alive && ReferenceEquals(OpenChip, chip);
            if (playSound && same && window.IsVisible)
            {
                window.Close();
                return true;
            }
            Vector2? position = alive && window.Rect != null ? window.Rect.anchoredPosition : (Vector2?)null;
            // 捲動位置：我們自己的清單（原版的 listContent 指向同一個物件）
            Vector2? scroll = same && _list != null ? _list.anchoredPosition : (Vector2?)null;

            // 原版的寫法：重建時先把舊視窗靜靜關掉（CreateWindow 會先關同 id 的，它的 OnClose 看 silentClose 決定要不要播關窗音效）
            SilentClose = alive;
            CustomUIBuilder b;
            try { b = mgr.CreateWindow(WindowId, chip.GetDisplayName(), "paper"); }
            finally { SilentClose = false; }
            b.SetSize(WindowWidth, WindowHeight).SetDraggable(true).SetCloseOnEscape().OnClose(OnWindowClosed);
            OpenChip = chip;
            _chip = chip;
            _window = b.Handle;
            _searchInput = null;
            _dirButton = null;
            _sortDropdown = null;
            _categoryDropdown = null;
            _needDropdown = null;
            _searchDue = -1f;

            LoadEntries(chip);
            BuildContent(b, chip);

            if (position.HasValue) b.SetPosition(position.Value);
            else b.Center();
            b.Show();
            if (scroll.HasValue && _list != null) Runner.RestoreScroll(_list, scroll.Value);
            if (playSound)
            {
                var audio = EmporiumAudioPlayer.Instance;
                if (audio != null) audio.PlayMatched();
            }
            PrinterChipHelperMod.DebugLog($"新選單：{(playSound ? "打開" : "重建")}，已存配方 {_entries.Count} 個，分類 {_category}，模組 {_need}，排列 {_sort}{(_reversed ? "（反過來）" : "")}，搜尋「{_search}」"
                + (_ctx.InPrinter ? $"，在印表機裡（品質 {_ctx.Quality}{(_ctx.Printing ? "，正在印" : "")}）" : ""));
            return true;
        }

        /// <summary>
        /// 讀晶片的記憶、目前配方、能不能操作，每個配方算好分類、需要的模組、名稱與排列用的值，照目前的排法與方向排（只改畫面，不改晶片記憶）。
        /// 每一列各自 try：某張配方晶片讀不出來（遊戲或別的 mod 的晶片丟例外）時那一列放「其他」、模組是「不知道」（只在模組的「全部」出現）、
        /// 沒有滑鼠提示，其他列照常，記一次 log；
        /// 不讓一張配方拖垮整個新選單。名稱另外讀一次畫面上顯示的字（DisplayProbe），搜尋兩種都比。
        /// </summary>
        static void LoadEntries(GameItem chip)
        {
            string locale = ProductCache.CheckLocale();
            var memory = ProgrammableChipHelper.GetMemory(chip);
            _activeId = ProgrammableChipHelper.GetActiveId(chip) ?? "";
            _busy = ProgrammableChipHelper.IsBusy(chip);
            _ctx = PrinterContext.Read(chip, true);
            _entries = new List<RecipeEntry>(memory.Count);
            _infos.Clear();
            int sections = Settings.Sections;
            string range = Loc.Get("range");
            foreach (var id in memory)
            {
                RecipeEntry entry;
                try { entry = LoadEntry(id, sections, locale, range); }
                catch (Exception e)
                {
                    PrinterChipHelperMod.LogOnce("讀新選單的一張配方", e);
                    _infos.Remove(id ?? "");
                    string name = SafeRecipeName(id);
                    entry = new RecipeEntry { Id = id, RecipeName = name, DisplayName = name, Category = Category.Other, Need = Need.Unknown };
                }
                entry.RecipeShown = DisplayProbe.Shown(entry.RecipeName);
                entry.ProductShown = DisplayProbe.Shown(entry.ProductName);
                _entries.Add(entry);
            }
            // 已有數量（1.2.0）只在照它排時才數，不看「已有數量」的開關（和關掉價格仍可照價格排一樣）
            if (_sort == SortKind.Stock) FillStock();
            ChipRules.Sort(_entries, _sort, _reversed);
        }

        /// <summary>
        /// 照已有數量排之前，每一列填店裡已有幾個（沒裝在槍上的那個數，ProductStock：一秒收一次店裡的物品，同一秒內同一種產物只數一次）。
        /// 沒有產物（ProductName 是 null：mod 加的特殊晶片、讀不出來的那列）、數不出來（不在店鋪畫面、出錯）的是「沒有這一項」，寫「—」、排最後。
        /// 每次建清單都重數（LoadEntries、RebuildList）：滑鼠提示的數量是建列時現數的，只在打開時數的話，店裡的數量變了再切分類或打字，同一列的數值欄和提示會寫不同的數字。
        /// </summary>
        static void FillStock()
        {
            foreach (var e in _entries)
            {
                if (e == null) continue;
                bool counted = false;
                int loose = 0;
                if (e.ProductName != null && _infos.TryGetValue(e.Id ?? "", out var info) && info != null && info.HasProduct)
                    counted = ProductStock.TryCount(info.Facts.ProductId, out loose, out _);
                e.Stock = ChipRules.StockValue(counted, loose);
            }
        }

        /// <summary>
        /// 一列的資料。配方晶片讀的時候出錯過（ChipInfo.Failed，快取著）也當成這一列出錯。
        /// 名稱與排列用的值和滑鼠提示同一套算法（ChipTooltip.MenuSpec：可編程晶片插在印表機裡時照那台、使用中的配方在正在印時用記下的值）：
        /// 名稱「產物名稱 x數量」；需要的模組照 ProductCache 讀好的（晶片不存在時是「不知道」）；價格是整批的預估價值、工作量是晶片的所需工作量、槍是照印表機品質算出來的那一項、
        /// 配件是固定值與百分比。
        /// </summary>
        static RecipeEntry LoadEntry(string id, int sections, string locale, string range)
        {
            var info = ProductCache.Chip(id);
            if (info.Failed) throw new InvalidOperationException($"配方晶片 {id} 讀不出來（之前出錯過）");
            bool hasProduct = ChipTooltip.MenuSpec(info, _ctx, id == _activeId, sections, locale, out var product, out var spec);
            var entry = new RecipeEntry
            {
                Id = id,
                RecipeName = info.RecipeName,
                ProductName = hasProduct ? product.Name : null,
                Category = ChipRules.Classify(info.CategoryTags, hasProduct ? product.Tags : null, info.HasProduct ? info.Facts.ProductId : null),
                Need = info.Need,
                Work = info.HasWork ? RowValue.Plain(info.Work) : RowValue.None,
            };
            entry.DisplayName = hasProduct ? ChipRules.RowName(product.Name, spec.Count, range) : null;
            if (string.IsNullOrEmpty(entry.DisplayName)) entry.DisplayName = info.RecipeName;
            if (hasProduct)
            {
                entry.Price = ChipRules.PriceValue(spec.HasPrice, spec.EstMin, spec.EstMax, spec.HasTotal, spec.TotalMin, spec.TotalMax);
                if (product.IsGun) entry.Stats = ProductCache.GunValuesFor(product, spec.GunQuality != int.MinValue ? spec.GunQuality : 0);
                else if (product.IsMod) entry.Stats = product.ModValues;
            }
            _infos[id ?? ""] = info;
            return entry;
        }

        /// <summary>
        /// 最上面「目前配方：…」的 {0}：和清單那一列一樣寫「產物名稱 x數量」，沒有產物時是配方名稱。
        /// 使用中的配方通常在記憶裡（用那一列的名稱）；不在的話另外算一次，出錯就退回遊戲的配方名稱。
        /// </summary>
        static string ActiveName()
        {
            foreach (var e in _entries)
                if (e != null && e.Id == _activeId && !string.IsNullOrEmpty(e.DisplayName)) return e.DisplayName;
            try
            {
                var info = ProductCache.Chip(_activeId);
                if (!info.Failed && ChipTooltip.MenuSpec(info, _ctx, true, Settings.Sections, ProductCache.CheckLocale(), out var product, out var spec))
                {
                    string name = ChipRules.RowName(product.Name, spec.Count, Loc.Get("range"));
                    if (!string.IsNullOrEmpty(name)) return name;
                }
                if (!info.Failed && !string.IsNullOrEmpty(info.RecipeName)) return info.RecipeName;
            }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("算目前配方的名稱", e); }
            return SafeRecipeName(_activeId);
        }

        /// <summary>出錯那一列的名稱：先試遊戲的 GetRecipeName，再不行就用晶片 id。</summary>
        static string SafeRecipeName(string id)
        {
            try { return ProgrammableChipHelper.GetRecipeName(id) ?? id ?? ""; }
            catch (Exception) { return id ?? ""; }
        }

        /// <summary>
        /// 視窗內容：目前配方；一列「已存配方數 …（彈性空白）… 排列：＋排列下拉＋方向按鈕」；
        /// 一列分類下拉＋模組下拉＋搜尋框；捲動清單；掃描按鈕（遊戲的 ui_programmable_chip_btn_scan_all）。
        /// 分類與模組下拉只列這張晶片裡有的種類，後面寫數量（整片晶片的，不隨別的條件變）；選的種類這次沒有了就回到「全部」。
        /// 三個下拉的框都縮到剛好放得下最長的選項（FitDropdown；分類與模組有上限），搜尋框拿剩下的寬度；
        /// 展開的清單另外照清單自己的字加寬（分類與模組往右、排列往左）。
        /// </summary>
        static void BuildContent(CustomUIBuilder b, GameItem chip)
        {
            string active = _activeId.Length > 0
                ? LocHelper.GetLocalizedMechanic("mech_programmable_chip_tooltip_active", ActiveName())
                : LocHelper.GetLocalizedMechanic("mech_programmable_chip_tooltip_blank");
            b.AddLabel(active);

            b.BeginRow(8f, TextAnchor.MiddleLeft);
            b.AddLabel("<b>" + LocHelper.GetLocalizedUI("ui_programmable_chip_memory_title", _entries.Count) + "</b>");
            b.Last?.SetFlexible(0f, -1f);
            b.AddFlexibleSpace();
            b.AddLabel(Loc.Get("sort_label"));
            b.Last?.SetFlexible(0f, -1f);
            var sortOptions = SortOptions();
            b.AddDropdown(sortOptions, (int)_sort, OnSortChanged);
            // 排列下拉的右邊是方向按鈕、再過去是視窗的右邊：展開的清單要加寬時往左長（往右會蓋到按鈕、再長就超出視窗）
            FitDropdown(b.Last, sortOptions, 0f, true, "排列");
            _sortDropdown = b.Last != null ? b.Last.dropdown : null;
            // 方向按鈕：寫目前的方向，寬度固定成四種字裡最寬的，按的時候版面不跳
            b.AddButton(DirectionLabel(), OnDirectionClicked);
            _dirButton = b.Last;
            FitDirectionButton(_dirButton);
            NoSelect(_dirButton);
            b.End();

            var cats = ChipRules.MenuCategories(_entries);
            _dropdownCats = new List<Category>(cats.Count);
            var options = new List<string>(cats.Count);
            int index = 0;
            foreach (var kv in cats)
            {
                if (kv.Key == _category) index = _dropdownCats.Count;
                _dropdownCats.Add(kv.Key);
                options.Add(Loc.Get("cat_count", CategoryName(kv.Key), kv.Value));
            }
            if (!_dropdownCats.Contains(_category)) _category = Category.All;

            // 模組：和分類同一套，只列這片晶片裡有的種類；記住的種類這次沒有了就回到「全部」
            var needs = ChipRules.MenuNeeds(_entries);
            _need = ChipRules.KeepNeed(_need, needs);
            _dropdownNeeds = new List<Need>(needs.Count);
            var needOptions = new List<string>(needs.Count);
            int needIndex = 0;
            foreach (var kv in needs)
            {
                if (kv.Key == _need) needIndex = _dropdownNeeds.Count;
                _dropdownNeeds.Add(kv.Key);
                needOptions.Add(Loc.Get("cat_count", NeedName(kv.Key), kv.Value));
            }

            b.BeginRow(ChipRules.FilterRowGap, TextAnchor.MiddleLeft);
            b.AddDropdown(options, index, OnCategoryChanged);
            // 分類下拉在左邊：展開的清單要加寬時往右長（蓋在模組下拉與搜尋框上面），不套框的上限（清單是浮在上面的）
            FitDropdown(b.Last, options, CategoryMaxWidth, false, "分類");
            _categoryDropdown = b.Last != null ? b.Last.dropdown : null;
            // 模組下拉在分類與搜尋框中間：展開的清單一樣往右長（蓋在搜尋框上面）
            b.AddDropdown(needOptions, needIndex, OnNeedChanged);
            FitDropdown(b.Last, needOptions, NeedMaxWidth, false, "模組");
            _needDropdown = b.Last != null ? b.Last.dropdown : null;
            // 不傳 onChanged（onEndEdit）：它在離開搜尋框時也會觸發，點列上的按鈕時先失焦、清單馬上重建，正在按的按鈕被刪掉、點不到。
            // 按 Enter 才馬上重建（onSubmit）；其他時候交給打字後的延遲重建（Tick，滑鼠按著時不重建）
            b.AddInput(Loc.Get("search_hint"), _search, null, null, OnSearchTyping);
            var searchElement = b.Last;
            if (searchElement != null)
            {
                // 剩下的寬度全部給搜尋框（分類與模組下拉是固定寬、flexible 0）
                searchElement.SetPreferredSize(SearchPreferredWidth, 0f);
                searchElement.SetFlexible(1f, -1f);
                var input = searchElement.input;
                if (input != null)
                {
                    _searchInput = input;
                    // 打字時按 Esc 只結束編輯（SearchKeys 擋住遊戲收選單），打的字留著，不換回點進來之前的字
                    input.restoreOriginalTextOnEscape = false;
                    input.onSubmit.AddListener(OnSearchSubmitted);
                    // 只用來分辨「Esc 離開」（不重建清單，見上面 AddInput 的註解）：清掉 EventSystem 的選取，Enter／空白鍵才不會把游標叫回來
                    input.onEndEdit.AddListener(OnSearchEndEdit);
                }
            }
            b.End();

            b.BeginScrollFlexible(ListMinHeight);
            _list = b.CurrentContainer;
            ListContent = _list;
            FillList(b);
            b.End();

            b.BeginRow(6f, TextAnchor.MiddleLeft);
            b.AddButton(LocHelper.GetLocalizedUI("ui_programmable_chip_btn_scan_all"), () => OnScanAllClicked(chip));
            b.End();
        }

        /// <summary>清單的列：目前分類、模組、搜尋字三個條件都符合的，順序照目前的排法（_entries 已經排好）。照名稱以外的排法時各列多一欄數值，全部建好後對齊寬度。</summary>
        static void FillList(CustomUIBuilder b)
        {
            int sections = Settings.Sections;
            string locale = ProductCache.CheckLocale();
            string range = Loc.Get("range");
            _valueLabels.Clear();
            _actionCells.Clear();
            var shown = ChipRules.Filter(_entries, _category, _need, _search);
            foreach (var e in shown)
                AddRow(b, e, sections, locale, range);
            // 下拉的數量是整片晶片的，三個條件的交集可能是空的：寫一行灰字（和提示框的說明同一個灰），玩家才知道是篩掉了、不是壞了
            if (ChipRules.ShowsNoMatch(_entries.Count, shown.Count)) b.AddLabel("<color=#88948A>" + Loc.Get("no_match") + "</color>");
            FitValueColumn();
            FitActionColumn();
        }

        /// <summary>
        /// 排列下拉的選項（順序照 SortKind，下拉的索引就是 SortKind 的值）：名稱、價格（設定的 cfg_price）、工作量、已有數量（1.2.0）、
        /// 六項槍匠參數（遊戲的名稱 GunHelper.IDToString）。
        /// </summary>
        static List<string> SortOptions()
        {
            var list = new List<string>(ChipRules.SortKindCount) { Loc.Get("sort_name"), Loc.Get("cfg_price"), Loc.Get("sort_work"), Loc.Get("sort_stock") };
            foreach (var tag in ChipRules.StatTags) list.Add(GunHelper.IDToString(tag));
            return list;
        }

        /// <summary>
        /// 下拉選單縮到剛好放得下最長的選項：用下拉自己的 caption 文字元件量每個選項的偏好寬度（TMP 的 GetPreferredValues，
        /// 和顯示同一個字型與大小），加上 caption 左右的內距（caption 是左右撐滿的話，offsetMin.x 是左內距、-offsetMax.x 是右邊含箭頭）；
        /// 量不到時加估計值。max ＞ 0 時不超過它（分類與模組下拉不擠掉搜尋框）。固定寬（flexible 0）。
        /// 選項是當下語言、當下這張晶片的（分類後面有數量），所以每次建視窗時量。
        /// 框的寬只管收起來的樣子；展開的清單字比較大（第二輪實機測試第 12 步），另外照清單自己的字加寬（FitDropdownList，growLeft：往左長）。
        /// what：除錯 log 寫哪個下拉。
        /// </summary>
        static void FitDropdown(CustomUIElement element, IList<string> options, float max, bool growLeft, string what)
        {
            if (element == null) return;
            float width = -1f;
            try
            {
                var dropdown = element.dropdown;
                var caption = dropdown != null ? dropdown.captionText : null;
                float text = 0f;
                float pad = DropdownFallbackPad;
                if (caption != null)
                {
                    foreach (var o in options)
                        if (!string.IsNullOrEmpty(o)) text = Mathf.Max(text, caption.GetPreferredValues(o).x);
                    var rt = caption.rectTransform;
                    if (rt != null && rt.anchorMin.x == 0f && rt.anchorMax.x == 1f)
                    {
                        float measured = rt.offsetMin.x - rt.offsetMax.x;
                        if (measured > 0f) pad = measured;
                    }
                }
                width = Mathf.Max(DropdownMinWidth, Mathf.Ceil(text + pad + 6f));
                if (max > 0f) width = Mathf.Min(width, max);
                element.SetFixedWidth(width);
            }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("量下拉選單的寬度", e); }
            if (width <= 0f) return;
            try { FitDropdownList(element, options, width, growLeft, what); }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("加寬下拉展開的清單", e); }
        }

        /// <summary>
        /// 下拉展開的清單照清單自己的字加寬（第二輪實機測試第 12 步：展開時最長的選項字被 TMP 自動縮小）。
        /// 收起來的框（FitDropdown）照 caption 量；清單項目的字元件（TMP_Dropdown.itemText）字級比 caption 大、而且開了自動縮小，
        /// 清單又和框一樣寬，所以放不下。這裡：
        /// - 字寬：用 itemText 量每個選項的偏好寬度。開了自動縮小時 TMP 的 GetPreferredValues 本來就照最大字級（fontSizeMax）量
        ///   （遊戲的 Unity.TextMeshPro 反編譯：GetPreferredWidth 用 m_enableAutoSizing ? m_fontSizeMax : m_fontSize），
        ///   不用再自己乘 fontSizeMax / fontSize（乘了會多算一次）。但最大字級可能比項目的高放得下的大（TMP 預設上限 72），
        ///   實際的字級是被項目的高卡住的，所以每個選項的寬乘上 min(1, Label 可用的高 ÷ 那個選項的偏好高)（ChipRules.ItemTextWidth）。
        ///   Label 可用的高＝Label 的 rect 高 − margin 上下（Label 撐在固定高的 Item 裡，Template 停用時也量得到）。
        /// - 字型：停用的 Template 裡 Item Label 沒跑過 Awake／OnEnable，遊戲換語言字型在 TMPLocalizer.OnEnable（OnLocaleChanged 換 font），
        ///   所以量的時候可能還是 prefab 的西文字型（靜態字集、沒有 fallback），中文缺字、寬度被低估。caption（啟用中、字型已換好）和
        ///   itemText 的字型不同時，另外用 caption 量、照兩邊的字級基準換算，兩種取大的（ChipRules.ItemTextWidth）。
        /// - 留白：Item Label → Item → Content → Viewport 一路左右撐滿時，子物件寬＝父寬＋sizeDelta.x，留白是 −sizeDelta.x 的總和；
        ///   Viewport 那份與捲動條照 ChipRules.ListMargin（AutoHideAndExpandViewport 時 Viewport 的寬在執行時才由 ScrollRect 改）。
        ///   中間有一層不是左右撐滿（量不出來）時，項目那份用估計值 ItemLabelFallbackPad、Viewport 當 0（捲動條交給 ListMargin）。
        ///   遊戲的 DropdownPrefab 是 TMP 的標準結構（Template／Viewport／Content／Item／Item Label、Scrollbar），2026-12-19 讀
        ///   sharedassets0.assets：Item Label −20.5、Viewport −17、捲動條寬 20。
        /// - 會不會捲動：ChipRules.ListScrolls（選項數 × 一項的高 ＋ Content 上下的留白 ＞ Viewport 的高；Template 停用著，
        ///   但這幾個 RectTransform 的高不靠版面，量得到）；量不到就當會捲動。
        /// - 需要的寬＞現在清單的寬（Template 左右撐滿時＝框寬＋sizeDelta.x）才加寬，加寬後不超過 ListMaxWidth：改 Template 的 offset
        ///   （ChipRules.ListGrowth、ListOffsets）。TMP_Dropdown 打開時是複製 Template，所以改它就好；每次建視窗都是新的下拉，
        ///   不會越加越寬。清單跑出畫面時 TMP 自己會翻到另一邊。
        /// 除錯模式下 log 量到的數字，實機從 Player.log 核對。
        /// </summary>
        static void FitDropdownList(CustomUIElement element, IList<string> options, float boxWidth, bool growLeft, string what)
        {
            var dropdown = element.dropdown;
            if (dropdown == null) return;
            var item = dropdown.itemText;
            var template = dropdown.template;
            if (item == null || template == null) return;
            var caption = dropdown.captionText;

            // Label 可用的高（margin 是左、上、右、下）；字型不同時用 caption 換算的兩邊字級基準
            float available = item.rectTransform.rect.height - item.margin.y - item.margin.w;
            bool fontsDiffer = caption != null && item.font != caption.font;
            float itemBase = FontBase(item), captionBase = caption != null ? FontBase(caption) : 0f;
            float text = 0f, widestRaw = 0f, widestHeight = 0f;
            string widest = "";
            foreach (var o in options)
            {
                if (string.IsNullOrEmpty(o)) continue;
                var size = item.GetPreferredValues(o);
                float captionWidth = fontsDiffer ? caption.GetPreferredValues(o).x : 0f;
                float w = ChipRules.ItemTextWidth(size.x, size.y, available, fontsDiffer, captionWidth, itemBase, captionBase);
                if (w > text)
                {
                    text = w;
                    widest = o;
                    widestRaw = size.x;
                    widestHeight = size.y;
                }
            }

            var scroll = template.GetComponent<ScrollRect>();
            var viewport = scroll != null ? scroll.viewport : null;
            float itemMargin = 0f, viewportAuthored = 0f, itemHeight = 0f, contentHeight = 0f;
            bool measured = false;
            for (var t = item.rectTransform; t != null; t = t.parent as RectTransform)
            {
                if (t == template)
                {
                    measured = true;
                    break;
                }
                if (t.anchorMin.x != 0f || t.anchorMax.x != 1f) break;
                if (t == viewport) viewportAuthored = -t.sizeDelta.x;
                else itemMargin += -t.sizeDelta.x;
                // 清單的一項（Item：Toggle）的高與它的父物件（Content，模板裡只放這一項）的高，算會不會捲動用
                if (itemHeight <= 0f && t.GetComponent<Toggle>() != null)
                {
                    itemHeight = t.rect.height;
                    var content = t.parent as RectTransform;
                    if (content != null) contentHeight = content.rect.height;
                }
            }
            if (!measured)
            {
                itemMargin = ItemLabelFallbackPad;
                viewportAuthored = 0f;
            }

            float reserve = 0f;
            bool expand = false;
            var bar = scroll != null ? scroll.verticalScrollbar : null;
            if (bar != null)
            {
                var barRect = bar.transform as RectTransform;
                float barWidth = barRect != null ? barRect.rect.width : 0f;
                if (barWidth <= 0f) barWidth = ScrollbarFallbackWidth;
                reserve = barWidth + scroll.verticalScrollbarSpacing;
                expand = scroll.verticalScrollbarVisibility == ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
            }
            else if (scroll == null) reserve = ScrollbarFallbackWidth; // 沒有 ScrollRect 時不知道有沒有捲動條：判斷會捲動才預留（ListMargin）
            float viewHeight = (viewport != null ? viewport : template).rect.height;
            bool scrolls = ChipRules.ListScrolls(options.Count, itemHeight, contentHeight, viewHeight);
            float margin = ChipRules.ListMargin(itemMargin, viewportAuthored, reserve, expand, scrolls);

            // 現在清單的寬：Template 的父物件是下拉本身（遊戲的 DropdownPrefab 是元素的根物件），寬就是剛設的框寬
            float listWidth = template.anchorMin.x != template.anchorMax.x
                ? boxWidth * (template.anchorMax.x - template.anchorMin.x) + template.sizeDelta.x
                : template.sizeDelta.x;
            float growth = ChipRules.ListGrowth(text, margin, DropdownListExtra, listWidth, ListMaxWidth, out bool capped);
            if (growth > 0f)
            {
                ChipRules.ListOffsets(growth, growLeft, out float minDelta, out float maxDelta);
                template.offsetMin = new Vector2(template.offsetMin.x + minDelta, template.offsetMin.y);
                template.offsetMax = new Vector2(template.offsetMax.x + maxDelta, template.offsetMax.y);
            }

            if (PrinterChipHelperMod.Debug)
            {
                string Size(TMP_Text t) => t == null ? "—" : $"{t.fontSize}{(t.enableAutoSizing ? $"（自動縮小，最大 {t.fontSizeMax}）" : "（不自動縮小）")}";
                string Font(TMP_Text t) => t == null || t.font == null ? "—" : t.font.name;
                bool parentIsRoot = element.root != null && template.parent != null && template.parent.gameObject == element.root;
                PrinterChipHelperMod.DebugLog($"新選單：{what}下拉 caption 字級 {Size(caption)}、字型 {Font(caption)}；清單字級 {Size(item)}、字型 {Font(item)}"
                    + $"{(fontsDiffer ? "（字型不同，也用 caption 換算）" : "")}；Label 可用的高 {available:0.#}；"
                    + $"最寬「{widest}」{text:0.#}（itemText 量 {widestRaw:0.#}×{widestHeight:0.#}）；"
                    + $"留白 {margin:0.#}（項目 {itemMargin:0.#}{(measured ? "" : "，量不到用估計值")}、Viewport {viewportAuthored:0.#}、捲動條 {reserve:0.#}、"
                    + $"{(expand ? "AutoHideAndExpandViewport" : "Viewport 不自動擴展")}、{(scrolls ? "會捲動" : "不用捲動")}：{options.Count} 項 × {itemHeight:0.#}＋Content {contentHeight:0.#}／{viewHeight:0.#}）；"
                    + $"框寬 {boxWidth:0.#}、清單寬 {listWidth:0.#}{(parentIsRoot ? "" : "（清單的父物件不是元素的根物件，照框寬估）")}"
                    + (growth > 0f ? $" → 加寬 {growth:0.#}（往{(growLeft ? "左" : "右")}）" : "，不用加寬")
                    + (capped ? $"（壓在上限 {ListMaxWidth}）" : ""));
            }
        }

        /// <summary>字級基準：開了自動縮小時最大字級、沒開時字級（和 TMP 的 GetPreferredValues 用的一樣）。</summary>
        static float FontBase(TMP_Text t) => t.enableAutoSizing ? t.fontSizeMax : t.fontSize;

        /// <summary>方向按鈕上的字：目前排法與方向（ChipRules.DirectionKey）。</summary>
        static string DirectionLabel() => Loc.Get(ChipRules.DirectionKey(_sort, _reversed));

        /// <summary>
        /// 方向按鈕的寬固定成目前語言四種字（高到低、低到高、A–Z、Z–A）裡最寬的＋按鈕左右的內距（ButtonPad，和「啟用」按鈕同一個量法與退路），
        /// 按的時候版面不跳；按鈕的預製物本來設了最窄、偏好寬度的話不比它窄（同 FitActionColumn）。
        /// 最後量目前顯示的那個字：GetPreferredValues 會把量的字放進 TMP 的處理用陣列（不改 text），放回顯示的字比較保險。
        /// </summary>
        static void FitDirectionButton(CustomUIElement e)
        {
            if (e == null) return;
            try
            {
                var t = e.text;
                if (t == null) return;
                float width = 0f;
                foreach (var s in new[] { Loc.Get("sort_desc"), Loc.Get("sort_asc"), Loc.Get("sort_az"), Loc.Get("sort_za"), DirectionLabel() })
                    if (!string.IsNullOrEmpty(s)) width = Mathf.Max(width, t.GetPreferredValues(s).x);
                if (width <= 0f) return;
                width += ButtonPad(e, t);
                var le = e.root != null ? e.root.GetComponent<LayoutElement>() : null;
                if (le != null) width = Mathf.Max(width, Mathf.Max(le.minWidth, le.preferredWidth));
                e.SetFixedWidth(Mathf.Ceil(width + ActionExtra));
            }
            catch (Exception ex) { PrinterChipHelperMod.LogOnce("量方向按鈕的寬度", ex); }
        }

        /// <summary>
        /// 按鈕點了也不留在 EventSystem 的選取裡：UGUI 的 Selectable.OnPointerDown 在 navigation 不是 None 時把按鈕設成選取，
        /// 遊戲的 StandaloneInputModule 的 Submit 綁了 Enter 與空白鍵，方向按鈕那一列不重建，按完不點別處就按空白鍵
        /// （例如和客人對話推進對話）會走 Button.OnSubmit → onClick，方向又反過來、多播一次音效。navigation 設成 None 就不會被選取。
        /// </summary>
        static void NoSelect(CustomUIElement e)
        {
            try
            {
                var button = e != null ? e.button : null;
                if (button == null) return;
                var nav = button.navigation;
                nav.mode = Navigation.Mode.None;
                button.navigation = nav;
            }
            catch (Exception ex) { PrinterChipHelperMod.LogOnce("方向按鈕不留在選取裡", ex); }
        }

        /// <summary>
        /// Runner 每幀（Tick）：EventSystem 目前選取的是我們的三個下拉之一就清掉選取（照 OnSearchEndEdit 的寫法）。
        /// TMP_Dropdown 選完選項（OnSelectItem）、按 Esc 收起（OnCancel）、點外面收起時，Hide() 最後都會 Select() 自己
        /// （遊戲的 Unity.TextMeshPro 反編譯），而且是在我們的 onValueChanged 回呼之後，所以回呼裡清不掉，下一幀才清；
        /// 不清的話之後按空白鍵或 Enter，OnSubmit 會再打開下拉。
        /// 不另外看下拉有沒有展開：展開時 Show() 選取的是清單裡目前那一項（item.toggle.Select()），下拉本身被選取只發生在
        /// 按下滑鼠到放開之間（清掉不影響 OnPointerClick 打開清單）與收起之後；收起後的淡出（0.15 秒）裡 IsExpanded 還是 true，
        /// 看它的話那段時間按空白鍵照樣會再打開。只清我們自己的下拉，不碰別的選取。
        /// </summary>
        static void ClearDropdownSelection()
        {
            try
            {
                var es = EventSystem.current;
                if (es == null || es.alreadySelecting) return;
                var selected = es.currentSelectedGameObject;
                if (selected == null) return;
                if (IsDropdown(selected, _sortDropdown) || IsDropdown(selected, _categoryDropdown) || IsDropdown(selected, _needDropdown))
                    es.SetSelectedGameObject(null);
            }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("下拉選完後清掉選取", e); }
        }

        static bool IsDropdown(GameObject selected, TMP_Dropdown dropdown) => dropdown != null && selected == dropdown.gameObject;

        /// <summary>方向按鈕的字換成目前的方向（換排法、按了按鈕之後）。按鈕已經不在（視窗關了）就不做事。</summary>
        static void UpdateDirectionButton()
        {
            var e = _dirButton;
            if (e == null || !e.IsAlive) return;
            e.SetText(DirectionLabel());
        }

        /// <summary>數值欄設成一樣寬：照這次清單裡最寬的字（TMP 的偏好寬度），才會各列對齊。</summary>
        static void FitValueColumn()
        {
            if (_valueLabels.Count == 0) return;
            try
            {
                float width = ValueMinWidth;
                foreach (var kv in _valueLabels)
                {
                    var t = kv.Key != null ? kv.Key.text : null;
                    if (t != null) width = Mathf.Max(width, t.GetPreferredValues(kv.Value).x);
                }
                width = Mathf.Ceil(width + 4f);
                foreach (var kv in _valueLabels)
                    if (kv.Key != null) kv.Key.SetFixedWidth(width);
            }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("對齊數值欄", e); }
            _valueLabels.Clear();
        }

        /// <summary>
        /// 「使用中」標籤和「啟用」按鈕設成同一個寬：數值欄的位置由它右邊的元件決定，兩個寬度不同時使用中那一列的數值會偏。
        /// 寬＝這次清單裡最寬的那個（照目前語言量：標籤是字寬；按鈕是字寬＋按鈕左右的內距，ButtonPad），再多 ActionExtra；
        /// 按鈕的預製物本來就設了最窄、偏好寬度（LayoutElement）的話不比它窄。「使用中」的字置中，和按鈕的字對齊。
        /// 這次清單沒有使用中那一列（被篩掉）時只量按鈕，各列本來就一樣寬。
        /// </summary>
        static void FitActionColumn()
        {
            if (_actionCells.Count == 0) return;
            try
            {
                float width = 0f;
                foreach (var kv in _actionCells)
                {
                    var e = kv.Key;
                    if (e == null) continue;
                    var t = e.text;
                    float w = t != null ? t.GetPreferredValues(t.text ?? "").x : 0f;
                    if (kv.Value)
                    {
                        w += ButtonPad(e, t);
                        // 按鈕的預製物本來設了最窄、偏好寬度的話不比它窄（標籤不看：標籤的預製物可能設了很寬的偏好寬度給一般的字用）
                        var le = e.root != null ? e.root.GetComponent<LayoutElement>() : null;
                        if (le != null) w = Mathf.Max(w, Mathf.Max(le.minWidth, le.preferredWidth));
                    }
                    width = Mathf.Max(width, w);
                }
                if (width <= 0f) return;
                width = Mathf.Ceil(width + ActionExtra);
                if (PrinterChipHelperMod.Debug && width != _lastActionWidth)
                {
                    _lastActionWidth = width;
                    var button = _actionCells.Find(c => c.Value && c.Key != null).Key;
                    PrinterChipHelperMod.DebugLog($"新選單：「使用中」與「啟用」那一欄寬 {width}（按鈕的內距 {(button != null ? ButtonPad(button, button.text) : -1f)}）");
                }
                foreach (var kv in _actionCells)
                {
                    var e = kv.Key;
                    if (e == null) continue;
                    e.SetFixedWidth(width);
                    if (!kv.Value && e.text != null) e.text.alignment = TextAlignmentOptions.Center;
                }
            }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("對齊使用中與啟用那一欄", e); }
            _actionCells.Clear();
        }

        /// <summary>
        /// 按鈕的字左右加起來的內距：按鈕根物件有 HorizontalLayoutGroup 時用它的 padding；沒有的話看字是不是左右撐滿（offsetMin.x − offsetMax.x，
        /// 和下拉選單的 caption 同一個量法）；都量不到用 ButtonFallbackPad。
        /// </summary>
        static float ButtonPad(CustomUIElement e, TMP_Text t)
        {
            var hlg = e.root != null ? e.root.GetComponent<HorizontalLayoutGroup>() : null;
            if (hlg != null && hlg.padding != null) return hlg.padding.horizontal;
            var rt = t != null ? t.rectTransform : null;
            if (rt != null && rt.anchorMin.x == 0f && rt.anchorMax.x == 1f)
            {
                float measured = rt.offsetMin.x - rt.offsetMax.x;
                if (measured > 0f) return measured;
            }
            return ButtonFallbackPad;
        }

        /// <summary>
        /// 一列（照原版 AddRow）：產物圖示（拿不到就留同寬的空位）、「產物名稱 x數量」（使用中的粗體；沒有產物時是配方名稱）、
        /// 照名稱以外的排法時那個值（價格行的顏色，沒有這一項寫「—」）、使用中的標示或啟用按鈕、刪除按鈕。
        /// 滑鼠停在圖示或名稱上看那張晶片與產物的資訊。啟用在 busy 或配方 id 不存在時不能按；使用中的配方 busy 時不能刪（照原版）。
        /// 圖示與滑鼠提示讀不出來時那一列沒有圖示、沒有提示，其他照常。
        /// </summary>
        static void AddRow(CustomUIBuilder b, RecipeEntry e, int sections, string locale, string range)
        {
            var chip = _chip;
            string id = e.Id;
            bool isActive = id == _activeId;
            bool exists = DirectoryMaster.Has<GameItem>(id);
            string tip = null;
            Sprite icon = null;
            try
            {
                if (_infos.TryGetValue(id ?? "", out var info) && info != null)
                {
                    var product = info.HasProduct ? ProductCache.Product(info.Facts.ProductId) : null;
                    icon = ProductCache.Icon(product);
                    tip = ChipTooltip.MenuTooltip(info, _ctx, isActive, sections, locale);
                }
            }
            catch (Exception ex) { PrinterChipHelperMod.LogOnce("組新選單的滑鼠提示", ex); }

            b.BeginRow(6f, TextAnchor.MiddleLeft);
            if (icon != null)
            {
                b.AddImage(icon, IconSize, IconSize);
                var image = b.Last?.image;
                if (image != null) image.preserveAspect = true;
                if (tip != null) b.WithTooltip(tip);
            }
            else b.AddSpace(IconSize);
            string name = string.IsNullOrEmpty(e.DisplayName) ? e.RecipeName : e.DisplayName;
            b.AddLabel(isActive ? "<b>" + name + "</b>" : name);
            if (tip != null) b.WithTooltip(tip);
            b.AddFlexibleSpace();
            if (_sort != SortKind.Name)
            {
                string value = RenderHandler.ApplyRichTextColorTag(ChipRules.FormatValue(ChipRules.ValueOf(e, _sort), range), RenderHandler.ColorPalette.LightTurquoise);
                b.AddLabel(value);
                var label = b.Last;
                if (label != null)
                {
                    if (label.text != null) label.text.alignment = TextAlignmentOptions.Right;
                    _valueLabels.Add(new KeyValuePair<CustomUIElement, string>(label, value));
                }
            }
            if (isActive)
            {
                b.AddLabel("<b>" + LocHelper.GetLocalizedUI("ui_programmable_chip_active") + "</b>");
                if (b.Last != null) _actionCells.Add(new KeyValuePair<CustomUIElement, bool>(b.Last, false));
            }
            else
            {
                b.AddButton(LocHelper.GetLocalizedMechanic("handler_btn_activate"), () => OnActivateClicked(chip, id));
                b.Last?.SetInteractable(!_busy && exists);
                if (b.Last != null) _actionCells.Add(new KeyValuePair<CustomUIElement, bool>(b.Last, true));
            }
            b.AddButton(LocHelper.GetLocalizedUI("ui_programmable_chip_btn_delete"), () => OnDeleteClicked(chip, id));
            b.Last?.SetInteractable(!(isActive && _busy));
            b.End();
        }

        /// <summary>
        /// 只重建清單那一塊（切分類、打字）：搜尋框在清單外面，不會被重建，打字的焦點不會跑掉（遊戲的物品生成器也這樣做）。
        /// 新的列用綁在清單上的 CustomUIBuilder 建；捲回最上面。
        /// </summary>
        internal static void RebuildList()
        {
            _searchDue = -1f;
            var mgr = CustomUIManager.Instance;
            if (mgr == null || _window == null || !_window.IsAlive || _list == null) return;
            if (_sort == SortKind.Stock)
            {
                // 滑鼠提示的數量是建列時現數的：數值欄與順序也重數，同一列才不會寫兩個不同的數字
                FillStock();
                ChipRules.Sort(_entries, _sort, _reversed);
            }
            CustomUIBuilder.ClearContainer(_list);
            FillList(new CustomUIBuilder(mgr, _window, _list));
            CustomUIBuilder.RebuildLayout(_list);
            _list.anchoredPosition = new Vector2(_list.anchoredPosition.x, 0f);
        }

        /// <summary>
        /// Runner 每幀叫：打字停下來 SearchDelay 秒後重建清單。滑鼠左鍵按著時先不重建：打完字馬上去按列上的按鈕，
        /// 按下到放開之間清單被重建的話，按著的按鈕被刪掉、這一下點不到。**放開的那一幀也不重建**（GPT 審查 2026-12-20-0017-full #4）：
        /// 這一幀 GetMouseButton 已經是 false，但 Runner.Update 和 UGUI 的 EventSystem.Update 誰先跑沒有規定，Runner 先跑的話按鈕在
        /// EventSystem 處理放開（onClick）之前就被刪掉；等下一幀（onClick 一定跑完了）再重建。
        /// </summary>
        internal static void Tick()
        {
            if (!ReferenceEquals(_refocusInput, null)) FinishRefocus();
            if (!ReferenceEquals(_sortDropdown, null) || !ReferenceEquals(_categoryDropdown, null) || !ReferenceEquals(_needDropdown, null))
                ClearDropdownSelection();
            if (_searchDue >= 0f && Time.unscaledTime >= _searchDue && !Input.GetMouseButton(0) && !Input.GetMouseButtonUp(0)) RebuildList();
        }

        /// <summary>
        /// 按 Enter 後讓搜尋框保持焦點：TMP 在 Enter 時先叫 onSubmit、再 DeactivateInputField（OnUpdateSelected），
        /// 所以在 onSubmit 裡叫 ActivateInputField：它只是排「下一次 LateUpdate 重新啟用」（m_ShouldActivateNextUpdate，DeactivateInputField 不清掉），
        /// 同一幀的 LateUpdate 就重新取得焦點。失去焦點只發生在同一幀的 EventSystem 之後、LateUpdate 之前，SearchKeys 的「失去焦點後多擋一幀」接得住，
        /// 不會在這中間漏掉或多擋 Esc。
        /// 重新啟用時 TMP 預設會全選（onFocusSelectAll，接著打字會把字換掉），所以先關掉，取得焦點後把游標移到字尾、再開回去（FinishRefocus）。
        /// 注音輸入法按 Enter 送出組字也會走 onSubmit，送出後一樣可以接著打。
        /// </summary>
        static void Refocus()
        {
            var input = _searchInput;
            if (input == null) return;
            input.onFocusSelectAll = false;
            input.ActivateInputField();
            _refocusInput = input;
            _refocusFrame = Time.frameCount;
        }

        /// <summary>Runner 每幀（Tick）：Enter 後重新取得焦點了就把游標移到字尾、開回全選；幾幀內都沒取得焦點就放棄（照樣開回全選）。</summary>
        static void FinishRefocus()
        {
            var input = _refocusInput;
            if (input == null)
            {
                _refocusInput = null;
                return;
            }
            if (input.isFocused)
            {
                input.MoveTextEnd(false);
                input.onFocusSelectAll = true;
                _refocusInput = null;
            }
            else if (Time.frameCount - _refocusFrame > 3)
            {
                input.onFocusSelectAll = true;
                _refocusInput = null;
            }
        }

        static void OnCategoryChanged(int i)
        {
            try
            {
                if (i < 0 || i >= _dropdownCats.Count) return;
                _category = _dropdownCats[i];
                RebuildList();
            }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("切換分類", e); }
        }

        /// <summary>切模組：和切分類一樣只重建清單；分類下拉的數量不跟著變（數量是整片晶片的）。</summary>
        static void OnNeedChanged(int i)
        {
            try
            {
                if (i < 0 || i >= _dropdownNeeds.Count) return;
                _need = _dropdownNeeds[i];
                RebuildList();
            }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("切換模組", e); }
        }

        /// <summary>
        /// 切排列：方向回到那種排法的預設，整份重新排（排列用的值在打開時已經算好；已有數量在換到它時才數），
        /// 方向按鈕的字跟著換（名稱與數值的字不同，方向也回到預設），再只重建清單。
        /// </summary>
        static void OnSortChanged(int i)
        {
            try
            {
                if (i < 0 || i >= ChipRules.SortKindCount) return;
                _sort = (SortKind)i;
                _reversed = false;
                // 換到已有數量時，數量由下面的 RebuildList 數、數完再排一次
                ChipRules.Sort(_entries, _sort, _reversed);
                // 先換按鈕的字：重建清單出錯時按鈕的字照樣對得上目前的方向
                UpdateDirectionButton();
                RebuildList();
                PrinterChipHelperMod.DebugLog($"新選單：排列換成 {_sort}，方向回到預設（{ChipRules.DirectionKey(_sort, _reversed)}）");
            }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("切換排列", e); }
        }

        /// <summary>
        /// 方向按鈕：反過來或回到預設，整份重新排、按鈕的字換成新的方向，再只重建清單（搜尋框不動，和切排列一樣）。
        /// 按鈕的 navigation 是 None（NoSelect），點了不留在選取裡，之後的空白鍵、Enter 不會再按一次。
        /// 遊戲 AddButton 建的按鈕自己不播音效（CustomUIElement.OnClick 只接回呼；原版可編程晶片視窗的按鈕都在回呼裡自己播，
        /// 沒成功時播 interface_click），所以照原版播 interface_click。Ready 是 false（遊戲呼叫了 OnDisable）時照其他按鈕不做事。
        /// </summary>
        static void OnDirectionClicked()
        {
            if (!PrinterChipHelperMod.Ready) return;
            try
            {
                _reversed = !_reversed;
                ChipRules.Sort(_entries, _sort, _reversed);
                // 先換按鈕的字：重建清單出錯時按鈕的字照樣對得上目前的方向
                UpdateDirectionButton();
                RebuildList();
                PlayClick();
                PrinterChipHelperMod.DebugLog($"新選單：排列 {_sort} 的方向{(_reversed ? "反過來" : "回到預設")}（{ChipRules.DirectionKey(_sort, _reversed)}）");
            }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("切換排列方向", e); }
        }

        static void OnSearchTyping(string value)
        {
            _search = value ?? "";
            _searchDue = Time.unscaledTime + SearchDelay;
        }

        /// <summary>
        /// 按 Enter（TMP_InputField.onSubmit）：還沒重建的話馬上重建，然後讓搜尋框保持焦點、游標在字尾（Refocus）。
        /// 離開搜尋框不會到這裡（見 BuildContent）；Esc 結束編輯時 TMP 不叫 onSubmit。
        /// </summary>
        static void OnSearchSubmitted(string value)
        {
            try
            {
                _search = value ?? "";
                if (_searchDue >= 0f) RebuildList();
            }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("搜尋配方", e); }
            try { Refocus(); }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("Enter 後讓搜尋框保持焦點", e); }
        }

        /// <summary>
        /// 搜尋框結束編輯（TMP_InputField.onEndEdit）。只處理按 Esc 離開的那次（TMP 的 wasCanceled）：TMP 結束編輯時不清 EventSystem 的選取，
        /// 搜尋框仍是選中的物件，之後按 Submit（遊戲的 InputManager：Enter、數字鍵盤的 Enter、空白鍵），StandaloneInputModule 對它送 OnSubmit，
        /// TMP 在下一次 LateUpdate 重新啟用輸入框、還會叫 onSubmit（我們的 Enter 後重新聚焦）——和客人對話時第一下空白推進了對話，
        /// 游標又回到搜尋框，之後的空白就打進去了。所以 Esc 離開時把選取清掉（只在選中的仍是搜尋框時）。
        /// Enter（不是取消）不動：按 Enter 後游標要留在框裡，注音送出組字後可以接著打。點別處離開時 EventSystem 本來就換了選取，也不會到這裡（wasCanceled 是 false）。
        /// 正在換選取的途中（alreadySelecting）不叫 SetSelectedGameObject（遊戲會記錯誤；那時選取本來就在換）。
        /// 不影響「失去焦點後多擋一幀」：SearchKeys 看的是 isFocused（Esc 時 TMP 已經設成 false），和選取無關。
        /// </summary>
        static void OnSearchEndEdit(string value)
        {
            try
            {
                var input = _searchInput;
                if (input == null || !input.wasCanceled) return;
                var es = EventSystem.current;
                if (es == null || es.alreadySelecting) return;
                var selected = es.currentSelectedGameObject;
                if (selected != null && selected == input.gameObject) es.SetSelectedGameObject(null);
            }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("Esc 離開搜尋框後清掉選取", e); }
        }

        /// <summary>原版的 IsUsable：是可編程晶片而且是自己的。</summary>
        static bool IsUsable(GameItem chip) => ProgrammableChipHelper.IsProgrammableChip(chip) && GeneralHelper.IsItemOwned(chip);

        static void PlayClick()
        {
            var audio = AudioManager.Instance;
            if (audio != null) audio.Play("interface_click");
        }

        static void Play3(string sound)
        {
            var audio = AudioManager.Instance;
            if (audio != null) audio.Play3(sound);
        }

        static void OnActivateClicked(GameItem chip, string chipId)
        {
            if (!PrinterChipHelperMod.Ready) return;
            try
            {
                if (!IsUsable(chip)) return;
                if (ProgrammableChipHelper.Activate(chip, chipId)) Play3("module_insert");
                else PlayClick();
                Rebuild(chip);
            }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("啟用配方", Unwrap(e)); }
        }

        static void OnDeleteClicked(GameItem chip, string chipId)
        {
            if (!PrinterChipHelperMod.Ready) return;
            try
            {
                if (!IsUsable(chip)) return;
                if (ProgrammableChipHelper.Delete(chip, chipId)) Play3("module_remove");
                else PlayClick();
                Rebuild(chip);
            }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("刪除配方", Unwrap(e)); }
        }

        static void OnScanAllClicked(GameItem chip)
        {
            if (!PrinterChipHelperMod.Ready) return;
            try
            {
                if (!IsUsable(chip)) return;
                if (ProgrammableChipHelper.ScanAllOwned(chip) > 0) Play3("scanner_activate");
                else PlayClick();
                Rebuild(chip);
            }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("掃描自己的全部晶片", Unwrap(e)); }
        }

        /// <summary>
        /// 按鈕做完動作後重建視窗：照原版的 Rebuild，呼叫遊戲私有的 OpenWindow(chip, false)（OpenWindowPatch.Target）。
        /// 它經過我們的 Prefix，所以和遊戲自己開窗走同一條路：新選單能用就重建新選單（建失敗時收拾、退回原版），
        /// 新選單已經關掉（設定、出錯）時原版重建它自己的視窗、蓋掉這個（CreateWindow 先關同 id 的）。
        /// 不叫公開的 OpenWindow(chip)：它對同一張晶片是「再開一次＝關掉」。目標找不到時新選單根本開不起來，這裡不會走到。
        /// </summary>
        static void Rebuild(GameItem chip)
        {
            var target = OpenWindowPatch.Target;
            if (target != null) target.Invoke(null, new object[] { chip, false });
        }

        /// <summary>反射呼叫丟的例外包在 TargetInvocationException 裡，log 記裡面那個。</summary>
        static Exception Unwrap(Exception e) => e is TargetInvocationException t && t.InnerException != null ? t.InnerException : e;

        /// <summary>
        /// 關窗（照原版 OnWindowClosed）：清掉遊戲的 openChip、listContent，不是重建時（silentClose）播關窗音效。
        /// 重建時 CreateWindow 先關舊視窗，這時還在 Open 裡、新的值還沒設，清掉的是舊的。
        /// </summary>
        static void OnWindowClosed()
        {
            try
            {
                OpenChip = null;
                ListContent = null;
                ClearState();
                if (!SilentClose)
                {
                    var audio = EmporiumAudioPlayer.Instance;
                    if (audio != null) audio.PlayUnMatched();
                }
            }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("關閉新選單", e); }
        }

        /// <summary>模組下拉的名稱（mod 自己的字串）。Unknown 不列成選項，不會走到這裡；萬一走到寫「其他模組」。</summary>
        static string NeedName(Need n)
        {
            switch (n)
            {
                case Need.All: return Loc.Get("need_all");
                case Need.NoModule: return Loc.Get("need_none");
                case Need.Metal: return Loc.Get("need_metal");
                case Need.Cnc: return Loc.Get("need_cnc");
                case Need.Both: return Loc.Get("need_both");
                default: return Loc.Get("need_other");
            }
        }

        /// <summary>
        /// 分類的名稱：槽位用遊戲的 mech_gun_tag_*（「特殊插槽」不帶數字，mod 自己的字串），其他是 mod 自己的字串。
        /// </summary>
        static string CategoryName(Category c)
        {
            switch (c)
            {
                case Category.All: return Loc.Get("cat_all");
                case Category.Gun: return Loc.Get("cat_gun");
                case Category.FramePart: return Loc.Get("cat_frame_part");
                case Category.ModAll: return Loc.Get("cat_mod_all");
                case Category.ModRail: return Loc.Get("cat_mod", LocHelper.GetLocalizedMechanic("mech_gun_tag_rail"));
                case Category.ModUnderRail: return Loc.Get("cat_mod", LocHelper.GetLocalizedMechanic("mech_gun_tag_underbarrel"));
                case Category.ModBarrel: return Loc.Get("cat_mod", LocHelper.GetLocalizedMechanic("mech_gun_tag_barrel"));
                case Category.ModMagazine: return Loc.Get("cat_mod", LocHelper.GetLocalizedMechanic("mech_gun_tag_magazine"));
                case Category.ModStock: return Loc.Get("cat_mod", LocHelper.GetLocalizedMechanic("mech_gun_tag_stock"));
                case Category.ModSpecial: return Loc.Get("cat_mod", Loc.Get("cat_slot_special"));
                case Category.Melee: return Loc.Get("cat_melee");
                case Category.Ammo: return Loc.Get("cat_ammo");
                case Category.Bottle: return Loc.Get("cat_bottle");
                default: return Loc.Get("cat_other");
            }
        }
    }
}
