using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ProbablyStolenWindowTabs
{
    /// <summary>
    /// 分頁的主邏輯：每幀（WindowTabsRunner.LateUpdate，遊戲與別的 mod 都開關完視窗之後）
    /// 1. 整理：一組只留一個開著的視窗、新打開的擺到這組的位置；
    /// 2. 滑鼠：點分頁切頁、拖分頁重排／移到別組／拖出來、拖視窗到別的標題列合併、拖著物品停在分頁上切頁；
    ///    只有從自己的標題列開始拖的視窗才合併。右鍵點分頁切換鎖住整組（2.6.0 起，成員固定，
    ///    別的併不進來、組員拖不出去）。接著看切頁鍵：切滑鼠底下那組（Settings）；
    ///    設定打開時（2.8.0 起）拖著物品停在分頁上不切頁、只標亮，放開就放進那頁（ItemDrop）；
    /// 3. 畫分頁條（TabStrip）。
    /// 沒有攔遊戲的任何方法：開關視窗都用遊戲自己的方法（GameWindows），判斷都看視窗清單與滑鼠位置。
    /// 分頁組記在 mod 自己的檔案（TabStore），不碰存檔。
    /// </summary>
    static class Tabs
    {
        static TabStore _store;
        static TabRecord _rec;

        /// <summary>視窗 → 它的分頁條（PixelWindow 是一般的 C# 類別、沒有覆寫 Equals，比的是參考）。</summary>
        static readonly Dictionary<PixelWindow, TabStrip> _strips = new Dictionary<PixelWindow, TabStrip>();
        /// <summary>上一幀開著的分頁組成員（判斷「新打開的」）。</summary>
        static HashSet<int> _prevVisible = new HashSet<int>();
        /// <summary>店裡的物品與名稱（每 2 秒或有動作時重抓；FindAllItem 會往箱子裡找，不要每幀叫）。</summary>
        static Dictionary<int, GameItem> _items;
        static readonly Dictionary<int, string> _names = new Dictionary<int, string>();
        static float _itemsAt = -100f;
        const float ItemsRefreshSeconds = 2f;
        /// <summary>這組的位置、目前那頁或分頁名稱的編號改了，還沒寫檔（滑鼠放開後才寫，拖視窗時不要每幀寫）。</summary>
        static bool _dirty;
        /// <summary>
        /// 讀、寫分頁檔失敗後的重試（2.8.1 起，RetryGate）：讀不了時不動作、隔幾秒再讀（Record），寫不進去時隔幾秒再寫（Tick），
        /// 連續失敗只警告一次。_loadFailKey 是讀不了的那一槽（槽位|runID），換一槽就重新算。
        /// </summary>
        static readonly RetryGate _loadGate = new RetryGate();
        static readonly RetryGate _saveGate = new RetryGate();
        static string _loadFailKey;
        static readonly HashSet<string> _errorsLogged = new HashSet<string>();

        /// <summary>PressChain：左鍵按在鎖住時的鏈條小分頁上（2.6.0 起）：只把視窗拉到最上面，按住拖它什麼都不做，放開回 Idle。</summary>
        enum Mode { Idle, PressTab, DragTab, PressWindow, DragWindow, DragItem, PressChain }
        static Mode _mode;
        /// <summary>
        /// 上一幀滑鼠左鍵按著沒有：「剛按下」自己用 GetMouseButton 比對，不用 GetMouseButtonDown
        /// （待辦清單、自訂立繪的 InputBlocker 在游標在它們視窗上時會擋掉 GetMouseButtonDown，別的 mod 查的也一起擋；
        /// GetMouseButton 沒人攔，所以自己和上一幀比）。
        /// </summary>
        static bool _wasHeld;
        /// <summary>上一幀滑鼠右鍵按著沒有（右鍵點分頁切換鎖住，2.6.0 起）：「剛按下」和左鍵一樣自己比，理由同 _wasHeld。</summary>
        static bool _wasRightHeld;
        /// <summary>
        /// 上一幀結束時遊戲在「右鍵退出」的模式裡（圖釘模式、放大鏡、儲物協調器與漏斗的選取；GameWindows.InRightClickMode）與是哪一種。
        /// 遊戲在 Update 看到右鍵就退出了，這一幀 LateUpdate 已經看不到，所以看上一幀的：退出那一下不順便切換鎖住（審查後加）。
        /// </summary>
        static bool _rightModePrev;
        static string _rightModePrevWhy;
        /// <summary>遊戲按鈕的點擊聲（MachineryButton.onClickAudio 的預設值）：右鍵切換鎖住時播，鎖住、解鎖同一聲（和一鍵關窗的鎖頭一樣）。</summary>
        const string ClickAudio = "interface_click";
        static Vector2 _pressMouse;
        static TabStrip _pressStrip;
        static int _pressId;
        /// <summary>
        /// 這次按著分頁時移過拖曳門檻、但因為設定「鎖住時固定分頁順序」與那組鎖住而沒有開始拖（2.9.0 起）。
        /// 放開時照 Rules.TabReleaseClicks：沒移動過照舊是點一下；移動過要游標還在同一個分頁上才算點。按下時與 EndDrag 清掉。
        /// </summary>
        static bool _pressMoved;
        static GhostTab _ghost;
        /// <summary>按下時滑鼠底下最上面的視窗與它的位置：之後它在動＝遊戲在拖它。</summary>
        static PixelWindow _pressWindow;
        static Vector2 _pressWindowPos;
        /// <summary>
        /// 按下時游標在 _pressWindow 的標題列上：只有從自己的標題列開始拖才會合併。抓內容區拖照樣走 DragWindow
        /// （Reconcile 靠它讓這組的位置跟著視窗改，不然之後切頁會開回舊位置），只是不找目標、不畫預告、放開不合併。
        /// </summary>
        static bool _pressOnTitle;
        /// <summary>
        /// 這次拖視窗要不要找合併的目標（Rules.WindowDragSeeksTarget）：從標題列開始、而且被拖的視窗所在的組沒鎖。
        /// 不找的時候照樣走 DragWindow（這組的位置要跟著視窗改），只是不找目標、不畫預告、放開不合併。
        /// </summary>
        static bool _seekTarget;
        static PixelWindow _dragWindow;
        /// <summary>這次拖曳時店裡自己的物品（只有店裡的箱子能組分頁，照視窗群組只存店裡的）。</summary>
        static HashSet<GameItem> _own;

        /// <summary>放開時的去處：哪個視窗、插在它顯示的分頁的第幾個前面（預告分頁也畫在那裡）。</summary>
        sealed class Target
        {
            public PixelWindow Window;
            /// <summary>
            /// 0～分頁數；分頁數＝最後。目標還沒有組時它顯示的分頁只有它自己（0＝插在它前面）。
            /// Own 時是「拿掉被拖那頁之後」的位置（0～分頁數−1）。
            /// </summary>
            public int At;
            /// <summary>拖分頁時，放在自己這組的分頁條上（＝重排）。</summary>
            public bool Own;
            /// <summary>從分頁條找到的（滑鼠在分頁條上）；false＝從標題列找到的。滑鼠在分頁條上時影子只剩外框。</summary>
            public bool OnStrip;
        }
        static Target _target;
        /// <summary>
        /// FindTarget 找到的最上面那個視窗所在的組鎖住了（2.6.0 起）：沒有目標、不顯示什麼，
        /// 拖別組的分頁時放開＝取消、回到原位，不是拆出來。不是被鎖擋住時是 null。
        /// </summary>
        static TabGroup _blockedBy;
        /// <summary>除錯 log 用：FindTarget 找不到目標的原因、上一次記下的狀態（變了才記）。</summary>
        static string _why, _lastWhy;
        /// <summary>除錯 log 用：FindTarget 這一次穿過了哪個視窗的透明處（101-Rev2 起機器視窗的缺角；第一個的標題）。沒有是 null。</summary>
        static string _through;
        /// <summary>除錯 log 用：FindTarget 這一次的射線不能用、照矩形算了（CollectHitWindows 回傳 false）。</summary>
        static bool _rayFallback;
        static string _dragLabel;
        /// <summary>預告分頁的名稱（放開後會拿到的名稱＋編號）與它是替哪個目標算的（目標換了才重算）。</summary>
        static string _previewLabel;
        static PixelWindow _previewWindow;
        static bool _previewOwn;

        static int _hoverId;
        static float _hoverSince;
        /// <summary>
        /// 拖著物品時切過頁（按切頁鍵，或停在分頁上切的）之後，停留切頁先凍住：不標亮、不計時（HoverWhileDraggingItem），
        /// 滑鼠自己移到別的分頁上或移出分頁條才解開（Rules.StillFrozen）。不然按鍵切走後，游標底下的分頁照樣畫成「快要切過去」的亮色，
        /// 或半秒後又把玩家剛按鍵切走的頁切回來；而且換頁後分頁條會重排（每頁視窗寬度不同，換行的位置跟著變），
        /// 滑鼠沒動、底下卻換成別的分頁，只記「按鍵時停著的那個分頁」擋不住（2026-11-12 實機）。
        /// </summary>
        static bool _hoverFrozen;
        /// <summary>凍住時游標底下的分頁（0＝不在分頁上，Rules.UnknownTab＝剛凍住還沒看）。</summary>
        static int _frozenId;
        /// <summary>上一幀的游標位置：凍住時分辨「滑鼠自己動了」還是「分頁條在底下重排」。</summary>
        static Vector2 _hoverMouse;
        static PointerEventData _ped;
        static readonly List<RaycastResult> _hits = new List<RaycastResult>();

        // 物品直接放進分頁（2.8.0 起）：開關打開時拖著物品每幀算一次（HoverForDrop），
        // 放開那一幀（ReleaseDrop）用的是上一幀算好的：遊戲在 Update 處理放開時已經把拖曳的狀態清掉了。
        // 拖一組時另外用放開那一幀的游標再確認一次（遊戲拖一組用這一幀的游標判斷，Rules.OnRelease）
        /// <summary>上一幀游標底下、而且能放的分頁（0＝沒有）：放開時放進這頁（玩家看到標亮的那個）。</summary>
        static int _dropTargetId;
        /// <summary>上一幀游標底下的分頁（不管能不能放；0＝不在分頁上）與不能放的原因：放開時的除錯 log 用。</summary>
        static int _dropOverId;
        static string _dropWhy;
        /// <summary>上一幀拖著的東西（ItemDrop.Capture）：拖一組或單一物品、單一物品拖著幾個、每個物品當時在哪裡與數量。</summary>
        static bool _dropGroup;
        static int _dropCount = -1;
        static readonly List<ItemDrop.Entry> _dropItems = new List<ItemDrop.Entry>();
        /// <summary>上一幀我們顯示了遊戲的提示框；我們沒顯示時不收，免得蓋掉遊戲自己的。</summary>
        static bool _dropTooltipShown;
        /// <summary>我們顯示的提示框是哪個箱子、哪個物品、拖著幾個：滑鼠沒動而且都沒變時不重算（Rules.KeepDropTooltip）。</summary>
        static GameItem _tipBox, _tipItem;
        static int _tipCount;
        /// <summary>上一幀的游標位置：滑鼠動了的那一幀遊戲自己會重算提示框（Rules.HideDropTooltip、KeepDropTooltip）。</summary>
        static Vector2 _dropMouse;
        /// <summary>除錯 log：上一次記下的停留狀態（變了才記）。</summary>
        static string _dropLogged;

        internal static void Init(TabStore store) => _store = store;

        /// <summary>離開店鋪畫面：視窗都會重建，分頁條的對照表與這場遊戲的資料一起丟掉。</summary>
        internal static void Reset()
        {
            EndDrag();
            foreach (var s in _strips.Values) s.Destroy();
            _strips.Clear();
            TabStrip.ByGameObject.Clear();
            _prevVisible.Clear();
            _items = null;
            _names.Clear();
            _labelMemos.Clear(); // 沿用的分頁名稱跟著組一起丟
            _labelsUsed.Clear(); // 暫存裡的組與視窗也放掉，不留著舊場景的物件
            _shownStrips.Clear();
            _byHandler.Clear(); // 射線對照用的視窗也放掉
            _hitWindows.Clear();
            _itemsAt = -100f;
            DropUnsaved();
            _rec = null;
            _loadGate.RetryNow(); // 分頁檔讀不了的話，下次進店鋪畫面馬上再讀一次（不等重試的時間）
            ClearPrune(); // 回主選單、換場景：讀檔那一刻記下的計數器只對那一次讀檔有效，下次讀檔事件會重記
            _hoverId = 0;
            _hoverFrozen = false;
            _wasHeld = false;
            _wasRightHeld = false;
            _rightModePrev = false;
        }

        /// <summary>
        /// 讀檔後還沒丟掉失效的編號（PrunePending）。讀檔那一刻分頁檔剛好讀不了（Record 回傳 null，2.8.1 起）時，
        /// 之後 Tick 的 Record 重讀成功才整理：不然存檔裡還沒發過的編號留在組裡，之後發給新的物品時會被當成組員。
        /// 晚一點整理要用讀檔那一刻的物品編號計數器（_pruneCounter），不能用整理當下的：等重讀的這段時間遊戲照常發編號
        /// （每建一個物品就 GetUniqueID），分頁檔裡「存檔裡沒有」的編號落在（讀檔時的計數器, 現在的計數器] 之間就不會被丟，
        /// 而且已經發給新物品，新物品就被當成組員。讀檔那一刻的計數器一定對：重讀成功前分頁組沒讀進來、也沒被寫過
        /// （Tick 在 Record 是 null 時就 return），檔案裡的編號都是讀檔前寫的。
        /// 這時的計數器比存檔裡的大（2.8.1 GPT 發布審查 #2 查到的；Rules.IsStale）：遊戲解碼庫存時每個物品先 GetUniqueID 再換回存檔的編號
        /// （實機 save_132 存 178，這裡讀到 296）。多出來的那段以後不會再發，落在那段的編號留在組裡也不會被當成新物品，不影響正確性。
        /// _pruneKey 是讀檔時是哪一份（槽位|runID）：讀到的分頁組不是那一份（換了一槽）就不整理，那一槽的讀檔事件會自己再記一次。
        /// 兩個都是讀檔那一刻拿不到時是 null：計數器退回用整理當下的，key 不比對。
        /// </summary>
        static bool _prunePending;
        static int? _pruneCounter;
        static string _pruneKey;
        /// <summary>
        /// 存檔的物品編號計數器（2.9.0 起，只給讀檔的摘要用）：讀檔前（ModHook.OnGameLoadedEarly，PlayerStore.LoadGame 讀回
        /// playerStore 之後、解碼物品之前）的 currentUniqueId，就是存檔裡寫的那個。讀檔後的計數器（_pruneCounter）比它大約多出物品數
        /// （解碼時每件物品先發一個新號、再換回存檔的編號），存檔之後才生、沒存檔就讀回來的東西編號多半落在兩者之間，
        /// PruneStale 不丟（門檻偏大是已知不改），摘要用這個分出「存檔之後才有的」（Rules.CreatedAfterSave）。
        /// 沒記到是 null（摘要不分兩種）。和 _pruneCounter 同時清掉（ClearPrune：整理完、換了一槽、回主選單）；OnGameLoaded 不清它。
        /// </summary>
        static int? _savedCounter;

        /// <summary>
        /// 讀檔前（ModHook.OnGameLoadedEarly，WindowTabsMod.Init 訂閱）：記下存檔的物品編號計數器（_savedCounter），只給讀檔的摘要用。
        /// 出錯只記一次、當成沒記到，不影響讀檔。
        /// </summary>
        internal static void OnGameLoadedEarly()
        {
            try
            {
                var ps = GameState.Store();
                _savedCounter = ps != null ? ps.currentUniqueId : (int?)null;
            }
            catch (Exception e)
            {
                _savedCounter = null;
                LogOnce("讀檔前記下存檔的物品編號計數器", e);
            }
        }

        /// <summary>
        /// 遊戲讀完存檔（ModHook.OnGameLoadedLate，WindowTabsMod.Init 訂閱）：重讀這場遊戲的分頁組，
        /// 丟掉編號大於物品編號計數器的（Rules.IsStale）。這一刻的計數器已經被解碼庫存加上去、比存檔裡的大，大的那段不會再發（見 _prunePending）。
        /// </summary>
        internal static void OnGameLoaded()
        {
            try
            {
                DropUnsaved();
                _rec = null;
                _items = null;
                _labelMemos.Clear(); // 讀了新的存檔：組都會重讀，沿用的分頁名稱一起丟
                _itemsAt = -100f;
                _loadGate.RetryNow(); // 讀了新的存檔：分頁檔之前讀不了的話馬上再讀一次
                _prunePending = true;
                var ps = GameState.Store();
                _pruneCounter = ps != null ? ps.currentUniqueId : (int?)null;
                _pruneKey = GameState.TryGetRun(out int slot, out string runId) ? RunKey(slot, runId) : null;
                // 分頁檔讀不了時 r 是 null，PrunePending 不做事（不動作、不寫檔），之後由 Tick 的 Record 重讀成功時再整理
                PrunePending(Record());
            }
            catch (Exception e) { WindowTabsMod.Log.Error($"讀檔後整理分頁組出錯：{e}"); }
        }

        /// <summary>
        /// 讀檔後丟掉失效的編號（_prunePending），用讀檔那一刻記下的計數器（_pruneCounter）。分頁組還拿不到時留到下次；
        /// 讀到的不是讀檔時那一份就不整理、清掉待整理。讀檔那一刻拿不到 PlayerStore 才用現在的計數器，這時也拿不到就留到下次。
        /// </summary>
        static void PrunePending(TabRecord r)
        {
            if (!_prunePending || r == null) return;
            if (_pruneKey != null && RunKey(r.Slot, r.RunId) != _pruneKey)
            {
                WindowTabsMod.DebugLog($"讀檔：讀到的是第 {r.Slot} 槽，不是讀檔時那一份（{_pruneKey}），不整理失效的編號");
                ClearPrune();
                return;
            }
            int counter;
            if (_pruneCounter.HasValue) counter = _pruneCounter.Value;
            else
            {
                var ps = GameState.Store();
                if (ps == null) return;
                counter = ps.currentUniqueId;
            }
            int? saved = _savedCounter; // ClearPrune 會清掉，摘要要用先拿出來
            ClearPrune();
            int groupsBefore = r.Groups.Count;
            int n = r.PruneStale(counter);
            LogLoadSummary(r, n, groupsBefore - r.Groups.Count, saved);
            if (n == 0) return;
            WindowTabsMod.DebugLog($"讀檔：丟掉分頁組裡 {n} 個存檔裡還沒有的編號（計數器 {counter}）");
            Persist(r);
        }

        /// <summary>
        /// 讀檔的 log 摘要（2.9.0 起）：玩家版也寫，每次讀檔整理完（PrunePending）一行：第幾槽、整理後幾組幾頁（鎖住幾組）、
        /// 丟掉幾個編號（檔案裡不合理的、存檔裡還沒有的分開寫）、剩不到兩頁拿掉幾組、不在店裡的組員（存檔之後才有的與其他分開）。
        /// 句子在 Rules.LoadSummary。stale／staleGroups：這次 PruneStale 丟的編號與因此解散的組；檔案裡不合理的與 Normalize 拿掉的組
        /// 從 TabRecord.Loaded 拿；saved：存檔的計數器（_savedCounter，沒記到是 null）。
        /// 出錯只記一次、不往外丟：摘要失敗不能影響讀檔後的整理（接著還要寫檔）。
        /// </summary>
        static void LogLoadSummary(TabRecord r, int stale, int staleGroups, int? saved)
        {
            try
            {
                var note = r.Loaded ?? new LoadNote();
                int groups = 0, pages = 0, locked = 0;
                foreach (var g in r.Groups)
                {
                    if (g == null) continue;
                    groups++;
                    pages += g.Members.Count;
                    if (g.Locked) locked++;
                }
                var notInStore = groups > 0 ? NotInStore(r) : new List<int>();
                WindowTabsMod.Log.Msg(Rules.LoadSummary(r.Slot, note.OtherRun, groups, pages, locked, note.BadIds, stale, note.DroppedGroups + staleGroups,
                                                        notInStore, saved));
            }
            catch (Exception e) { LogOnce("記讀檔的摘要", e); }
        }

        /// <summary>
        /// 店裡找不到物品的組員編號（照組與分頁的順序；讀檔的摘要用，只在讀檔這一次算）；店裡的物品列不出來（null 或例外）回傳 null。
        /// 讀檔事件（ModHook.OnGameLoadedLate）在遊戲把存檔的物品全部解碼完才觸發（查過遊戲的讀檔順序），
        /// 這時列得到全部。直接叫 GameWindows.StoreItems、不經過 Items：不動 _items 與它的快取時間（_itemsAt），
        /// 之後 Tick 照原本的節奏重抓、重取名字與編號。只看店裡的物品、不看開著的視窗（Alive 會算開著的）：
        /// 組員一定是店裡自己的物品，視窗開著的組員照樣在清單裡。分頁檔讀不了、等 Tick 重讀成功才整理時，算的是那時的清單。
        /// 賣掉、丟掉、帶出門的箱子一直留在組裡（只是不顯示），玩久的存檔有不在店裡的組員是正常的。
        /// </summary>
        static List<int> NotInStore(TabRecord r)
        {
            Dictionary<int, GameItem> map;
            try { map = GameWindows.StoreItems(out _); }
            catch { return null; }
            if (map == null) return null;
            var ids = new List<int>();
            foreach (var g in r.Groups)
            {
                if (g == null) continue;
                foreach (var id in g.Members)
                    if (!map.ContainsKey(id)) ids.Add(id);
            }
            return ids;
        }

        /// <summary>不用再整理失效的編號了（整理完、換了一槽、回主選單）。</summary>
        static void ClearPrune()
        {
            _prunePending = false;
            _pruneCounter = null;
            _pruneKey = null;
            _savedCounter = null;
        }

        /// <summary>這一份分頁組是哪一場遊戲（槽位|runID）：Record 換槽、讀檔後整理比對都用它。</summary>
        static string RunKey(int slot, string runId) => $"{slot}|{runId}";

        /// <summary>
        /// 這場遊戲的分頁組要丟掉了（回主選單、換場景、讀檔；_rec 清掉之前叫）：還沒寫進去的改動跟著丟掉。
        /// 寫入一直失敗中的（_saveGate.Failing）記一行警告，不然玩家不知道那一槽的改動沒存到；寫入失敗的狀態也重新算：
        /// 留著的話下一份讀進來後馬上原樣寫一次，成功時記「之前沒寫進去的也一起寫了」和實際相反，下一份也寫不進去時又不警告
        /// （還算同一次連續失敗）。沒在失敗、只是還沒到寫的時候（滑鼠還按著）的也清掉，不記 log：_rec 都清了，留著只會讓下一份原樣多寫一次。
        /// </summary>
        static void DropUnsaved()
        {
            if (_dirty && _saveGate.Failing)
            {
                var file = _rec != null ? $"{WindowTabsMod.DataFolder}\\{TabStore.FileName(_rec.Slot)}（第 {_rec.Slot} 槽）" : "分頁檔";
                WindowTabsMod.Log.Warning($"{file}一直寫不進去，還沒寫進去的分頁組改動丟掉了");
            }
            _dirty = false;
            _saveGate.Reset(); // 沒在失敗時 Reset 不改什麼（照樣馬上可以寫）
        }

        /// <summary>
        /// 目前這場遊戲的分頁組（槽位或 runID 變了就換一份）。遊戲還沒載入時回傳 null。
        /// 分頁檔讀不了（TabStore.Load 回傳 null，2.8.1 起）時也回傳 null、不快取：Tick 收起分頁條、不能合併，就不會寫檔覆寫原本的分頁組；
        /// 隔 RetryGate.Seconds 秒再讀（_loadGate），連續失敗只警告一次，讀得到時記一行恢復。遊戲還沒載入（TryGetRun 不成立）不算讀檔失敗，
        /// 不動重試的計時。
        /// </summary>
        static TabRecord Record()
        {
            if (!GameState.TryGetRun(out int slot, out string runId)) return null;
            if (_rec != null && _rec.Slot == slot && _rec.RunId == runId) return _rec;
            string key = RunKey(slot, runId);
            if (_loadGate.Failing && key != _loadFailKey) _loadGate.Reset(); // 換了一槽：重新算，那一槽讀不了時另外警告
            float now = Time.unscaledTime;
            if (!_loadGate.Ready(now)) return null;
            var rec = _store.Load(slot, runId, out var readError);
            if (rec == null)
            {
                _rec = null;
                _loadFailKey = key;
                if (_loadGate.Fail(now))
                    WindowTabsMod.Log.Warning($"讀不了 {WindowTabsMod.DataFolder}\\{TabStore.FileName(slot)}（第 {slot} 槽；{readError}）：" +
                                              $"分頁先不動作（不畫分頁條、不能合併），免得寫檔把原本的分頁組蓋掉；每 {RetryGate.Seconds:0} 秒再讀一次");
                return null;
            }
            if (_loadGate.Succeed()) WindowTabsMod.Log.Msg($"第 {slot} 槽的分頁檔讀得到了，分頁恢復動作");
            _rec = rec;
            _items = null;
            _labelMemos.Clear(); // 換了一份分頁組：舊的組的沿用名稱不再用
            WindowTabsMod.DebugLog($"第 {slot} 槽的分頁組：{(_rec.Groups.Count == 0 ? "沒有" : string.Join("；", _rec.Groups.Select(Describe)))}");
            return _rec;
        }

        /// <summary>
        /// 寫回分頁檔。寫不進去時（2.8.1 起）記著還沒寫（_dirty），隔 RetryGate.Seconds 秒由 Tick 再試（_saveGate；不每幀重試、
        /// 不每幀洗警告），連續失敗只警告一次，寫成功時記一行恢復。記憶體裡的分頁組一直是對的，成功寫的是整份，前面沒寫進去的一起補上
        /// （只限同一槽、還沒離開店鋪畫面：回主選單、讀檔時 DropUnsaved 丟掉還沒寫的、記警告）。
        /// 合併、重排、鎖這些直接叫的照舊馬上寫，不等重試的時間。警告裡的例外訊息先去掉玩家的路徑（TabStore.Hide，2.8.1 起）。
        /// </summary>
        static void Persist(TabRecord r)
        {
            _dirty = false;
            try { _store.Save(r); }
            catch (Exception e)
            {
                _dirty = true;
                if (_saveGate.Fail(Time.unscaledTime))
                    WindowTabsMod.Log.Warning($"寫入 {WindowTabsMod.DataFolder}\\{TabStore.FileName(r.Slot)} 失敗：{_store.Hide(e.Message)}（每 {RetryGate.Seconds:0} 秒再試，之後失敗不再記）");
                return;
            }
            if (_saveGate.Succeed()) WindowTabsMod.Log.Msg($"寫入 {WindowTabsMod.DataFolder}\\{TabStore.FileName(r.Slot)} 成功了（之前沒寫進去的也一起寫了）");
        }

        static string Describe(TabGroup g) =>
            string.Join("、", g.Members.Select(id => (id == g.Active ? "*" : "") + Name(id) + NumberText(g, id))) + $" @({g.X:0},{g.Y:0})";

        /// <summary>除錯 log 用：存的編號（「〔2〕」；名字不知道時也照存的寫）。</summary>
        static string NumberText(TabGroup g, int id) =>
            g.Numbers != null && g.Numbers.TryGetValue(id, out var n) && n != null ? $"〔{n.N}〕" : "";

        static string Name(int id) => _names.TryGetValue(id, out var n) ? $"「{n}」#{id}" : $"#{id}";

        /// <summary>
        /// 店裡的物品（快取）；force 時重抓。抓不到時沿用上一份。重抓後重取名稱、重新分配分頁名稱的編號（補缺號、處理改名）；
        /// arrivedIn／arrivals：剛合併完的那組與這次新加進去的分頁（它們在那組裡算新來的）。
        /// </summary>
        static Dictionary<int, GameItem> Items(bool force = false, TabGroup arrivedIn = null, ICollection<int> arrivals = null)
        {
            if (!force && _items != null && Time.unscaledTime - _itemsAt < ItemsRefreshSeconds) return _items;
            return UseItems(GameWindows.StoreItems(out _), arrivedIn, arrivals);
        }

        /// <summary>
        /// 開始拖曳：重抓店裡的物品（判斷兩邊是不是店裡的，_own），同一次掃描順便重取名字，預告分頁用的名字是最新的。
        /// </summary>
        static void RefreshForDrag() => UseItems(GameWindows.StoreItems(out _own), null, null);

        /// <summary>Items 的後半：用剛抓到的物品清單（null＝抓不到，沿用上一份）重取名稱、重新分配編號。</summary>
        static Dictionary<int, GameItem> UseItems(Dictionary<int, GameItem> map, TabGroup arrivedIn, ICollection<int> arrivals)
        {
            _itemsAt = Time.unscaledTime;
            if (map == null) return _items ?? new Dictionary<int, GameItem>();
            _items = map;
            // 只替組裡的物品取名稱（標籤機可能改過名，所以每次重抓都重取）。取不到名字的當作不知道（不參與編號的分配），
            // 不然暫時讀不到時名字變成「?」，編號會被當成改名重新拿
            var r = _rec;
            _names.Clear();
            if (r == null) return _items;
            foreach (var g in r.Groups)
                foreach (var id in g.Members)
                    if (map.TryGetValue(id, out var item))
                    {
                        var n = TryName(item);
                        if (n != null) _names[id] = n;
                    }
            // 分配變了才寫檔（_dirty，滑鼠放開後寫）；同樣的名字再分配一次結果不變，不會每次重抓都寫
            foreach (var g in r.Groups)
                if (g.Renumber(KnownName, g == arrivedIn ? arrivals : null))
                {
                    _dirty = true;
                    if (WindowTabsMod.Debug) WindowTabsMod.DebugLog($"分頁名稱的編號變了：{Describe(g)}");
                }
            return _items;
        }

        /// <summary>組裡的物品現在的名字（Items 重抓時取的）；不知道（找不到物品、取不到名字）回傳 null。</summary>
        static string KnownName(int id) => _names.TryGetValue(id, out var n) ? n : null;

        static string TryName(GameItem item)
        {
            try { return item.GetDisplayName(true); }
            catch { return null; }
        }

        static string SafeName(GameItem item) => TryName(item) ?? "?";

        /// <summary>這個編號的物品還在店裡（或它的視窗正開著）。賣掉、丟掉、帶出門的不算。</summary>
        static bool Alive(int id, Dictionary<int, GameItem> items, Dictionary<int, PixelWindow> byId) =>
            byId.ContainsKey(id) || (items != null && items.ContainsKey(id));

        /// <summary>開著的、可以當分頁的視窗，以及其中有編號的（編號 → 視窗）。</summary>
        static List<PixelWindow> Scan(out Dictionary<int, PixelWindow> byId)
        {
            var windows = GameWindows.VisibleWindows().Where(GameWindows.IsTabWindow).ToList();
            byId = new Dictionary<int, PixelWindow>();
            foreach (var w in windows)
            {
                int id = GameWindows.OwnerItem(w).uniqueId;
                if (id != 0 && !byId.ContainsKey(id)) byId[id] = w;
            }
            return windows;
        }

        /// <summary>每幀呼叫（WindowTabsMod.LateTick，在店鋪畫面時）。</summary>
        internal static void Tick()
        {
            bool held = Input.GetMouseButton(0);
            bool rightHeld = Input.GetMouseButton(1);
            try
            {
                // 拖曳中遊戲失去焦點（Alt+Tab）：Unity 失去焦點時滑鼠按鍵的狀態可能歸零，下一幀會被當成放開、把分頁拖出來。
                // 取消就好，不放下。拖物品（DragItem）不管：那是遊戲自己的拖曳，我們只看它停在哪個分頁上；
                // 取消了下一幀又會因為遊戲還在拖而回到 DragItem，每幀反覆
                if ((_mode == Mode.PressTab || _mode == Mode.DragTab || _mode == Mode.PressWindow || _mode == Mode.DragWindow || _mode == Mode.PressChain)
                    && !Application.isFocused)
                {
                    WindowTabsMod.DebugLog("遊戲失去焦點，取消拖曳");
                    EndDrag();
                }
                var r = Record();
                PrunePending(r); // 讀檔那一刻分頁檔讀不了的話，重讀成功的這一幀才整理（_prunePending）
                // 外出（地圖、拾荒、夜市）時不動作：例如在外面打開背包，不要被移走、也不畫分頁條
                if (r == null || GameWindows.Outside()) { HideAll(); return; }
                var windows = Scan(out var byId);
                bool anyGroupOpen = r.Groups.Any(g => g.Members.Any(byId.ContainsKey));
                var items = anyGroupOpen || _mode != Mode.Idle ? Items() : _items;
                Reconcile(r, byId, items);

                if (GameWindows.CanAct(out var why))
                {
                    HandleInput(r, windows, held);
                    // 右鍵點分頁切換鎖住：放在左鍵之後，這一幀左鍵開始按分頁、拖視窗了就不算（_mode 不是 Idle）
                    HandleLockClick(r, rightHeld && !_wasRightHeld, held);
                    windows = Scan(out byId); // 這一幀的動作可能開關了視窗：用動作後的狀態畫，免得分頁條閃一下
                    // 切頁鍵放在滑鼠之後：這一幀滑鼠開始拖視窗或分頁了就不動作；切了頁同樣用切完的狀態畫
                    if (HandleSwitchKeys(r)) Scan(out byId);
                }
                else if (_mode != Mode.Idle) { WindowTabsMod.DebugLog($"不能動作了（{why}），取消拖曳"); EndDrag(); }
                else if (held && !_wasHeld) WindowTabsMod.DebugLog($"按下時不能動作：{why}");

                UpdateStrips(r, byId, _items);
                _prevVisible = new HashSet<int>(byId.Keys.Where(id => r.Find(id) != null));
                // 寫不進去之後（2.8.1 起）隔 RetryGate.Seconds 秒才再試，不每幀重試、洗警告
                if (_dirty && !held && _saveGate.Ready(Time.unscaledTime)) Persist(r);
            }
            catch (Exception e)
            {
                LogOnce("每幀的處理", e);
                EndDrag();
            }
            finally
            {
                _wasHeld = held;
                _wasRightHeld = rightHeld;
                _rightModePrev = GameWindows.InRightClickMode(out _rightModePrevWhy);
                // 拖分頁的擋板留著會擋掉遊戲所有的滑鼠操作：不是在拖分頁卻還有影子（不管哪條路漏掉），這一幀就收掉
                if (_ghost != null && _mode != Mode.DragTab) DestroyGhost();
                // 變透明也一樣（2.7.0 起）：以後有路離開 DragWindow 卻沒經過 EndDrag，也不會留下淡掉的視窗。
                // 關窗只是把 GameObject 關掉，重開會沿用同一個視窗，留著就一直是淡的。沒在淡的時候 Restore 馬上回來
                if (_mode != Mode.DragWindow) DragFade.Restore();
                // 我們顯示的提示框（2.8.0 起）：不在拖物品了就不再記著（遊戲結束拖曳時自己會收；還在拖的話這裡收）
                if (_mode != Mode.DragItem) ForgetDropTooltip();
            }
        }

        /// <summary>拿掉拖分頁的影子與擋板：先清欄位再刪，刪的時候出錯也不會每幀重試同一個。</summary>
        static void DestroyGhost()
        {
            var ghost = _ghost;
            _ghost = null;
            if (ghost == null) return;
            try { ghost.Destroy(); }
            catch (Exception e) { LogOnce("拿掉分頁的影子", e); }
        }

        static void HideAll()
        {
            foreach (var s in _strips.Values) s.Hide();
            if (_mode != Mode.Idle) EndDrag();
        }

        // ---------------- 1. 整理 ----------------

        /// <summary>
        /// 一組只留一個開著的視窗：同一組有兩頁開著（在店裡雙擊了別的組員、視窗群組一次叫出兩頁）時，
        /// 留新打開的那頁（有好幾個新的就留最上面的），其他關掉。
        /// 新打開的那頁：遊戲照自己記的位置開的就移到這組的位置，別的 mod 另外擺了位置就尊重它。
        /// 視窗群組這一幀叫出的（視窗上有它的記號）一律照它擺的位置，不管有沒有剛好等於遊戲記的位置；
        /// 已經開著、被它移回去的也一樣，這組的位置改成那裡。
        /// 其他時候這組的位置只在玩家拖著滑鼠時跟著視窗改（不跟著遊戲的 FixBounds：切到比較大的視窗被夾回畫面內時，
        /// 這組的位置不變，切回原本那頁還在原位）。活著的組員不到兩個的組不管（只剩一頁＝沒有分頁）。
        /// </summary>
        static void Reconcile(TabRecord r, Dictionary<int, PixelWindow> byId, Dictionary<int, GameItem> items)
        {
            foreach (var g in r.Groups)
            {
                var vis = g.Members.Where(byId.ContainsKey).ToList();
                if (vis.Count == 0) continue;
                if (g.Members.Count(id => Alive(id, items, byId)) < 2) continue;
                int keep = vis[0];
                if (vis.Count > 1)
                {
                    var fresh = vis.Where(id => !_prevVisible.Contains(id)).ToList();
                    var pool = fresh.Count > 0 ? fresh : vis;
                    keep = pool.OrderByDescending(id => byId[id].focusStamp).First();
                    foreach (var other in vis.Where(id => id != keep))
                    {
                        GameWindows.Close(byId[other]);
                        byId.Remove(other);
                        WindowTabsMod.DebugLog($"同一組開了兩頁：關掉 {Name(other)}，留 {Name(keep)}");
                    }
                }
                var w = byId[keep];
                var cur = GameWindows.Position(w);
                // 視窗群組（2.1.0 起）這一幀叫出、擺好的：照它擺的位置，這組的位置跟著改。
                // 舊版的視窗群組沒有記號，照下面原本的判斷（那個已知限制就只剩舊版會遇到）
                bool recalled = GameWindows.RecalledByWindowGroups(w);
                if (!_prevVisible.Contains(keep))
                {
                    bool hasRemembered = GameWindows.TryRememberedPosition(keep, out var remembered);
                    if (recalled)
                    {
                        SetGroupPos(g, cur);
                        WindowTabsMod.DebugLog($"視窗群組叫出了 {Name(keep)}：照它擺的位置 ({cur.x:0},{cur.y:0})，這組改用這個位置");
                    }
                    else if (Rules.OpenedAtGamePosition(hasRemembered, remembered.x, remembered.y, cur.x, cur.y))
                    {
                        GameWindows.Place(w, new Vector2(g.X, g.Y));
                        WindowTabsMod.DebugLog($"打開了 {Name(keep)}：移到這組的位置 ({g.X:0},{g.Y:0})");
                    }
                    else
                    {
                        SetGroupPos(g, cur);
                        WindowTabsMod.DebugLog($"打開了 {Name(keep)}，位置是別的 mod 擺的 ({cur.x:0},{cur.y:0})：這組改用這個位置");
                    }
                    if (g.Active != keep) { g.Active = keep; _dirty = true; }
                }
                else if (recalled)
                {
                    // 已經開著、被視窗群組移回群組的位置：這組的位置跟著改，之後切頁開在這裡
                    if (Math.Abs(cur.x - g.X) >= 0.01f || Math.Abs(cur.y - g.Y) >= 0.01f)
                        WindowTabsMod.DebugLog($"視窗群組把 {Name(keep)} 移到 ({cur.x:0},{cur.y:0})：這組改用這個位置");
                    SetGroupPos(g, cur);
                }
                // 玩家正在拖這組（2.8.1 起不看按著沒有）：視窗第一次被遊戲移動的那一幀，這裡跑的時候 HandleInput 還沒轉成 DragWindow、
                // _dragWindow 還是 null；下一幀就放開的話（甩一下），原本要求「按著」的話兩幀都沒記，切頁、重開會跳回舊位置。
                // 放開那一幀 HandleInput 還沒結束拖曳、UGUI 也不再移動視窗，這時的位置就是最後的位置。
                // 不看 PressWindow：那時 _dragWindow 一定是 null；也不改成看 _pressWindow，只是按著沒動也會記到被夾過的位置
                else if (_mode == Mode.DragWindow && _dragWindow != null && ReferenceEquals(_dragWindow, w))
                    SetGroupPos(g, cur);
            }
        }

        static void SetGroupPos(TabGroup g, Vector2 p)
        {
            if (Math.Abs(p.x - g.X) < 0.01f && Math.Abs(p.y - g.Y) < 0.01f) return;
            g.X = p.x;
            g.Y = p.y;
            _dirty = true;
        }

        // ---------------- 2. 滑鼠 ----------------

        static void HandleInput(TabRecord r, List<PixelWindow> windows, bool held)
        {
            var mouse = (Vector2)Input.mousePosition;
            bool down = held && !_wasHeld;
            // 拖單一物品或拖一組框選的物品都算：遊戲兩種都把被拖箱子的視窗藏起來、影子畫在 overlayRoot，停在分頁上一樣切頁
            bool draggingItem = GameWindows.DraggingItem() || GameWindows.GroupDragging();
            switch (_mode)
            {
                case Mode.Idle:
                    if (draggingItem) { _mode = Mode.DragItem; DragItemFrame(r, mouse); break; }
                    _hoverId = 0;
                    _hoverFrozen = false;
                    if (!down) break;
                    var (strip, index) = RaycastTab(mouse, false);
                    if (strip != null && index == TabStrip.ChainIndex)
                    {
                        // 鏈條小分頁：只把視窗拉到最上面（和按在分頁上一樣，它也吃掉了按下的事件），不切頁、不解鎖；
                        // 按住拖它什麼都不做（不出影子、不重排），放開回 Idle
                        _mode = Mode.PressChain;
                        strip.Window.ToFront(false);
                        break;
                    }
                    if (strip != null && strip.Spec != null && index >= 0 && index < strip.Spec.Ids.Count)
                    {
                        _mode = Mode.PressTab;
                        _pressStrip = strip;
                        _pressId = strip.Spec.Ids[index];
                        _pressMouse = mouse;
                        _pressMoved = false;
                        strip.Window.ToFront(false); // 分頁吃掉了按下的事件，遊戲不會自己把視窗拉到最上面
                        break;
                    }
                    // 可能是開始拖視窗（遊戲的視窗整塊背景都能拖）：記下滑鼠底下最上面的那個，之後看它有沒有在動
                    _pressWindow = TopWindowAt(windows, mouse);
                    _pressWindowPos = _pressWindow != null ? GameWindows.Position(_pressWindow) : default;
                    // 記下是不是從它的標題列抓的。遊戲的視窗整塊都拖得動，抓內容區的空白處往別的視窗正上方疊時，
                    // 游標常剛好落在對方的標題列或分頁條上，2.2.0 以前就這樣誤併（Workshop 的留言；2026-11-11 實機重現過）
                    _pressOnTitle = _pressWindow != null && GameWindows.IsOverTitle(_pressWindow, mouse);
                    _mode = Mode.PressWindow;
                    break;
                case Mode.PressTab:
                    if (!_pressStrip.Alive || !_pressStrip.Window.IsVisible()) { EndDrag(); break; }
                    if (!held)
                    {
                        try { ReleasePressedTab(r, mouse); }
                        finally { EndDrag(); }
                    }
                    else if ((mouse - _pressMouse).magnitude > Rules.DragThresholdPixels)
                    {
                        // 鎖住時固定分頁順序（2.9.0 起）：設定開著、那組鎖住就不開始拖，留在 PressTab，不出影子、不顯示任何東西；
                        // 每幀照樣再看（途中鎖不算數了就照舊開始拖）。KeepOrderBlocks 先看設定（便宜），關著時不算鎖，和 2.8.2 一樣
                        if (Rules.TabDragStarts(true, KeepOrderBlocks(r))) StartTabDrag(mouse);
                        else if (!_pressMoved)
                        {
                            // 這次按著第一次被擋時記一行，不每幀記
                            _pressMoved = true;
                            if (WindowTabsMod.Debug) WindowTabsMod.DebugLog($"按著分頁 {Name(_pressId)} 移動：那組鎖住了，設定「鎖住時固定分頁順序」開著，不能拖");
                        }
                    }
                    break;
                case Mode.DragTab:
                {
                    var gDrag = r.Find(_pressId);
                    if (!_pressStrip.Alive || !_pressStrip.Window.IsVisible() || gDrag == null) { EndDrag(); break; }
                    // 鎖住的組的分頁拖不出自己的分頁條：滑鼠位置夾回分頁條的範圍，影子停在邊上，
                    // 目標一律是自己的分頁條（重排），不找別的視窗。插入位置與放開用只夾、不內縮的點（ClampToOwn 的 insertAt）
                    bool srcLocked = LockHolds(gDrag, OwnerId(_pressStrip.Window));
                    var at = mouse;
                    var ghostAt = srcLocked ? _pressStrip.ClampToOwn(mouse, _pressId, out at) : mouse;
                    _ghost?.Move(ghostAt);
                    _target = srcLocked ? OwnStripTarget(at) : FindTarget(r, windows, mouse, _pressStrip.Window, true);
                    UpdatePreviewLabel(r);
                    if (WindowTabsMod.Debug)
                    {
                        // 被鎖擋住、目標換了才記，不每幀洗版。目標與穿過缺角的寫法照拖視窗（2.8.2 起：
                        // 拖分頁經過缺角要實機核對目標有沒有一幀有、一幀沒有）；自己的組鎖住時只在自己的分頁條裡重排，照舊不記
                        string now = _blockedBy != null ? $"停在鎖住的組上（被擋，放開會取消）：{Describe(_blockedBy)}"
                            : srcLocked ? null
                            : (_target != null
                                  ? $"目標「{GameWindows.Title(_target.Window)}」（{(_target.Own ? "自己的分頁條，" : "")}插在第 {_target.At} 個前面）"
                                  : $"沒有目標：{_why}") +
                              (_through != null ? $"（穿過「{_through}」的透明處）" : "") +
                              (_rayFallback ? "（射線不能用，照矩形算）" : "");
                        if (now != _lastWhy) { if (now != null) WindowTabsMod.DebugLog($"拖分頁 {Name(_pressId)}：{now}"); _lastWhy = now; }
                    }
                    // 滑鼠在分頁條上（自己的分頁條含容忍範圍，或別組的分頁條）時影子只剩虛線外框，看得到底下的分頁與要放的位置
                    // （變淡的那頁或虛線預告）；離開分頁條就變回實心：拖出來、在自己的標題列（取消），或在別的視窗的標題列上
                    // （預告畫在它的分頁條上，可能跑到畫面外或被上層視窗蓋住）。原本在分頁條上完全不畫，實測覺得不知道拖到哪（2026-10-21）。
                    // 停在鎖住的組上時沒有目標，照「沒有目標」畫成實心（不顯示被擋）
                    _ghost?.SetOnStrip(_target != null && _target.OnStrip);
                    if (!held)
                    {
                        try { DropTab(r, at, srcLocked); }
                        finally { EndDrag(); }
                    }
                    break;
                }
                case Mode.PressWindow:
                    if (!held) { EndDrag(); break; }
                    if (draggingItem) { EndDrag(); _mode = Mode.DragItem; break; } // 按在物品上、拖起來了（遊戲拖物品是按住拖）
                    if (_pressWindow == null || !_pressWindow.IsVisible()) break;
                    if ((GameWindows.Position(_pressWindow) - _pressWindowPos).sqrMagnitude < 0.01f) break;
                    _dragWindow = _pressWindow;
                    _mode = Mode.DragWindow;
                    _lastWhy = null;
                    // 從標題列抓的先重抓店裡的物品：鎖有不有效要看活著的組員（LockHolds），用最新的；抓內容區的照舊不重抓
                    if (_pressOnTitle) RefreshForDrag();
                    var lockedGroup = LockedGroupOf(r, _dragWindow);
                    _seekTarget = Rules.WindowDragSeeksTarget(_pressOnTitle, lockedGroup != null);
                    if (!_seekTarget)
                    {
                        // 抓內容區：只是遊戲自己的移動。不重抓店裡的物品（_own 只有找目標用得到）。
                        // 抓鎖住的組的標題列也一樣：鎖住的組不會併到別人身上，完全不找目標、什麼都不顯示
                        if (WindowTabsMod.Debug)
                            WindowTabsMod.DebugLog(_pressOnTitle
                                ? $"開始拖視窗「{GameWindows.Title(_dragWindow)}」：它那組鎖住了，只移動（不找目標）：{Describe(lockedGroup)}"
                                : $"開始拖視窗「{GameWindows.Title(_dragWindow)}」：從內容區抓，只移動");
                        break;
                    }
                    var di = GameWindows.OwnerItem(_dragWindow);
                    _dragLabel = di != null ? SafeName(di) : GameWindows.Title(_dragWindow);
                    // _own 可能是 null（PlayerStore 還沒好、FindAllItem 丟例外）：字串只在除錯模式算，算的時候也不能丟例外
                    // （丟了這次拖曳會被取消，而且佔掉 LogOnce 的名額）
                    if (WindowTabsMod.Debug)
                        WindowTabsMod.DebugLog($"開始拖視窗「{_dragLabel}」（店裡的物品 {_own?.Count ?? 0} 個，它{(di != null && _own != null && _own.Contains(di) ? "在" : "不在")}裡面）");
                    break;
                case Mode.DragWindow:
                    if (_dragWindow == null || !_dragWindow.IsVisible()) { WindowTabsMod.DebugLog("拖著的視窗不見了，取消"); EndDrag(); break; }
                    if (!_seekTarget)
                    {
                        // 從內容區抓的、鎖住的組：不找目標、不畫預告分頁、放開不合併。這組的位置照樣由 Reconcile 跟著視窗改
                        if (!held) EndDrag();
                        break;
                    }
                    _target = FindTarget(r, windows, mouse, _dragWindow, false);
                    UpdatePreviewLabel(r);
                    if (WindowTabsMod.Debug)
                    {
                        string now = (_target != null ? $"目標「{GameWindows.Title(_target.Window)}」（插在第 {_target.At} 個前面）" : $"沒有目標：{_why}") +
                                     (_through != null ? $"（穿過「{_through}」的透明處）" : "") +
                                     (_rayFallback ? "（射線不能用，照矩形算）" : "");
                        if (now != _lastWhy) { WindowTabsMod.DebugLog($"拖視窗：{now}"); _lastWhy = now; }
                    }
                    if (!held)
                    {
                        if (WindowTabsMod.Debug)
                            WindowTabsMod.DebugLog($"放開視窗：{(_target != null ? $"併到「{GameWindows.Title(_target.Window)}」" : _blockedBy != null ? $"停在鎖住的組上（被擋），只移動：{Describe(_blockedBy)}" : "沒有目標，不合併")}");
                        // 放開就先恢復透明度（2.7.0 起）：合併時被拖的視窗馬上變成那組目前那頁、擺到這組的位置並拉到最上面，
                        // 要以原本的樣子出現；DropWindow 出錯時下面的 EndDrag 也會恢復
                        DragFade.Restore();
                        try { DropWindow(r); }
                        finally { EndDrag(); }
                    }
                    else
                    {
                        // 有合併目標、畫著預告分頁時被拖的視窗變透明，看得到會插在哪（2.7.0 起）；
                        // 移開沒目標了就恢復。設定每幀讀，按套用就生效。
                        // 走到這裡 _seekTarget 一定是 true（不找目標的上面已經 break），照樣傳進去是為了和 Rules 的真值表一致
                        DragFade.Update(_dragWindow, Rules.FadeWhileDragging(FadeSetting(), _seekTarget, _target != null));
                    }
                    break;
                case Mode.DragItem:
                    if (!draggingItem)
                    {
                        // 拖曳結束了：開關打開、上一幀停在能放的分頁上、真的放開左鍵，就放進那頁（2.8.0 起）
                        try { ReleaseDrop(r, held, mouse); }
                        finally { _hoverId = 0; _hoverFrozen = false; _mode = Mode.Idle; }
                        break;
                    }
                    DragItemFrame(r, mouse);
                    break;
                case Mode.PressChain:
                    // 按在鏈條小分頁上：拖它什麼都不做，等放開
                    if (!held) EndDrag();
                    break;
            }
        }

        /// <summary>
        /// 視窗的所屬物品所在的組「鎖有效」就回傳那組（2.6.0 起，LockHolds）；沒有編號、不在組裡、沒鎖、
        /// 鎖住但活著的組員不到兩個都是 null。
        /// </summary>
        static TabGroup LockedGroupOf(TabRecord r, PixelWindow w)
        {
            int id = OwnerId(w);
            var g = id != 0 ? r.Find(id) : null;
            return LockHolds(g, id) ? g : null;
        }

        /// <summary>視窗的所屬物品的編號（沒有所屬物品或還沒發編號是 0）。</summary>
        static int OwnerId(PixelWindow w)
        {
            var item = w != null ? GameWindows.OwnerItem(w) : null;
            return item != null ? item.uniqueId : 0;
        }

        /// <summary>
        /// 這組的鎖現在算不算數（審查後改）：存的 Locked 而且活著的組員至少兩個（TabRecord.LockHolds）。
        /// 活著＝和畫分頁條同一個條件：開著的那頁（openId，視窗開著就一定在），或店裡找得到（_items）。
        /// 組員的物品賣掉、丟掉只是不顯示，資料裡還在、組不會解散；只剩一頁活著時那個視窗沒有分頁條、看不到鏈條，
        /// 照存的旗標擋的話別人併不進來、拖它不找目標，又沒有分頁條可以右鍵解鎖，會以為壞了、而且永遠卡住。
        /// 存的旗標不動：帶出門的組員帶回來時鎖照舊。店裡的物品清單從沒抓到過（_items 是 null）時當成不知道，鎖照舊算。
        /// </summary>
        static bool LockHolds(TabGroup g, int openId) => TabRecord.LockHolds(g, AliveOrNull(openId));

        /// <summary>
        /// 給 TabRecord 判斷鎖用的「活著」：open 裡的（開著的視窗、正被拖的與目標的所屬物品）或店裡找得到的。
        /// 店裡的物品清單從沒抓到過時回傳 null（不知道，鎖照存的旗標算）。抓失敗時 Items 沿用上一份，那份照樣用。
        /// </summary>
        static Func<int, bool> AliveOrNull(params int[] open)
        {
            var items = _items;
            if (items == null) return null;
            return id => (id != 0 && Array.IndexOf(open, id) >= 0) || items.ContainsKey(id);
        }

        /// <summary>
        /// 鎖住的組的分頁被拖著時的目標：一律是自己的分頁條（重排），插入位置照夾回分頁條裡的位置算（TabStrip.ClampToOwn）。
        /// 影子一律只剩虛線外框（它一直在分頁條上）。
        /// </summary>
        static Target OwnStripTarget(Vector2 clamped)
        {
            _blockedBy = null;
            _why = null;
            return new Target { Window = _pressStrip.Window, Own = true, OnStrip = true, At = _pressStrip.InsertIndexAt(clamped, _pressId) };
        }

        /// <summary>
        /// 右鍵點分頁（任何一頁，包括鏈條小分頁）切換這組鎖住／解鎖：沒有選單；單一個視窗沒有分頁條，不能鎖。
        /// 判斷照左鍵點分頁的同一套：滑鼠底下第一個打到的要是分頁（RaycastTab，被別的視窗蓋住不算）。只在能動作的時候算，條件照切頁鍵
        /// （Rules.LockToggleAllowed；外出、暫停選單、選項、拖面板、拉框由 Tick 的 CanAct 擋在前面）；
        /// 這一幀或上一幀遊戲在用右鍵退出的模式裡（_rightModePrev）也不切換。
        /// 切換時播遊戲按鈕的點擊聲、寫檔；分頁條由接下來的 UpdateStrips 照新的狀態重畫（StripSpec.Locked 是 TabStrip 比對要不要重畫的欄位之一，StripShown）。
        /// 右鍵點在分頁以外的地方是遊戲的事（物品的右鍵選單），不記 log。
        /// </summary>
        static void HandleLockClick(TabRecord r, bool rightDown, bool held)
        {
            if (!rightDown) return;
            try
            {
                var (strip, index) = RaycastTab((Vector2)Input.mousePosition, false);
                bool onTab = strip != null && strip.Spec != null && strip.Spec.Ids.Count > 0 &&
                             (index == TabStrip.ChainIndex || (index >= 0 && index < strip.Spec.Ids.Count));
                if (!onTab) return;
                bool idle = _mode == Mode.Idle && !GameWindows.DraggingItem() && !GameWindows.GroupDragging();
                bool typing = StoreUIManager.IsAnyTyping();
                bool suppress = KeyBindHelper.SuppressHotkeys;
                bool modeNow = GameWindows.InRightClickMode(out var modeWhy);
                bool gameMode = _rightModePrev || modeNow;
                if (!Rules.LockToggleAllowed(true, onTab, idle, held, typing, suppress, gameMode))
                {
                    WindowTabsMod.DebugLog($"右鍵點分頁：不切換鎖住（{(gameMode ? $"遊戲用右鍵退出{(modeNow ? modeWhy : _rightModePrevWhy)}" : suppress ? "選項正在設定按鍵" : typing ? "打字中" : held ? "按著左鍵" : _mode != Mode.Idle ? $"拖曳途中（{_mode}）" : "拖著物品")}）");
                    return;
                }
                int id = index == TabStrip.ChainIndex ? strip.Spec.Ids[0] : strip.Spec.Ids[index];
                var g = r.Find(id);
                if (g == null) { WindowTabsMod.DebugLog($"右鍵點分頁：{Name(id)} 不在任何一組，不切換"); return; }
                g.Locked = !g.Locked;
                try
                {
                    var audio = AudioManager.Instance;
                    if (audio != null) audio.Play(ClickAudio);
                }
                catch (Exception e) { LogOnce("播點擊聲", e); }
                Persist(r);
                WindowTabsMod.DebugLog($"{(g.Locked ? "鎖住" : "解鎖")}（右鍵點{(index == TabStrip.ChainIndex ? "鏈條小分頁" : $"分頁 {Name(id)}")}）：{Describe(g)}");
            }
            catch (Exception e) { LogOnce("右鍵切換鎖住", e); }
        }

        /// <summary>
        /// 滑鼠底下最上面（focusStamp 最大）的分頁視窗；沒有回傳 null。
        /// 101-Rev2 起機器視窗的缺角（遊戲在背景上掛 MachineryRaycastHoles）射線會穿過去、按到的是後面的視窗，這裡照樣用矩形就對：
        /// 遊戲的視窗背景一按下（mouseDownFunc）就 ToFront，focusStamp 變成最大的，而遊戲在 Update 處理按下、這裡在 LateUpdate，
        /// 所以按下那一幀被按的視窗一定是 focusStamp 最大的。遊戲只從背景開始拖視窗（mouseBeginDragFunc 只掛在背景），
        /// 沒按到背景的（缺角後面是格子、物品、店裡的介面）遊戲不拖，記到前面那個也只是它不會動。
        /// 不改用射線（2.8.2 試過、只讀審查後改回）：可移動視窗剛被 UIFamilyLayer 搬到另一個畫布的那一幀，射線可能打不到它們
        /// （畫布還沒處理過的圖 GraphicRaycaster 會跳過），漏記的話這次拖曳不會合併、位置也不跟著改。
        /// </summary>
        static PixelWindow TopWindowAt(List<PixelWindow> windows, Vector2 mouse)
        {
            PixelWindow best = null;
            foreach (var w in windows)
            {
                if (!w.IsVisible() || !GameWindows.Contains(w, mouse)) continue;
                if (best == null || w.focusStamp > best.focusStamp) best = w;
            }
            return best;
        }

        static void StartTabDrag(Vector2 mouse)
        {
            _mode = Mode.DragTab;
            RefreshForDrag();
            int idx = _pressStrip.Spec?.Ids.IndexOf(_pressId) ?? -1;
            _dragLabel = idx >= 0 ? _pressStrip.Spec.Labels[idx] : Name(_pressId);
            DestroyGhost(); // 上一次的影子還在（不該發生）：先收掉，不然它的擋板沒人拿得到
            // 建影子與擋板之前再把視窗拉到最上面一次：影子、擋板放在被拖分頁所在的根畫布，要和視窗在同一個畫布。
            // 正式版 ToFront 會把開著的可移動視窗搬到浮動畫布（UIFamilyLayer），紙張面板被拉到前面時（PaperPanelFocusStamp
            // → BringPanelsToFront）又搬回 windowUICanvas。按下分頁到開始拖的那幾幀若剛好被搬回去（推測的情境，機率很低），
            // 影子與擋板會建在 windowUICanvas，拖曳中別的視窗又被搬上浮動畫布時就蓋在擋板上面，遊戲看得穿
            try { _pressStrip.Window.ToFront(false); }
            catch (Exception e) { LogOnce("開始拖分頁時把視窗拉到最上面", e); }
            try
            {
                // 影子照被拖的分頁的樣子做（寬度是它在分頁條上的實際寬度，不接住標題列）；只剩外框時的虛線照這個視窗的配色
                _ghost = GhostTab.Create(_pressStrip, idx);
                _ghost?.Move(mouse);
                // 剛開始拖時滑鼠還在自己的分頁條上（只畫外框），下一幀 DragTab 找到目標後再決定，免得閃一幀實心的
                _ghost?.SetOnStrip(true);
            }
            catch (Exception e) { LogOnce("做分頁的影子", e); }
            _lastWhy = null;
            if (WindowTabsMod.Debug)
            {
                var g = _rec != null ? _rec.Find(_pressId) : null;
                WindowTabsMod.DebugLog($"開始拖分頁 {Name(_pressId)}{(LockHolds(g, OwnerId(_pressStrip.Window)) ? "（那組鎖住了，只能在自己的分頁條裡重排）" : "")}");
            }
        }

        /// <summary>
        /// 按著分頁放開（PressTab，沒有開始拖）：沒移動過照舊是點一下、切到那頁。移動過（鎖住時固定分頁順序擋下的，2.9.0 起）
        /// 要游標還在同一個分頁上才當成點了那頁（手抖也點得到）：射線打到的第一個是按下的那條分頁條、那格是按下的那頁；
        /// 被別的視窗蓋住、鏈條小分頁（ChainIndex 是負的）、別的分頁都不算，放在別的地方什麼都不做（Rules.TabReleaseClicks）。
        /// 很快甩一下時，最後一個還按著的幀移動不到門檻、放開這一幀才超過，按著時沒被擋過（_pressMoved 是 false）：
        /// 這一幀補算一次距離，超過門檻而且設定擋得下（KeepOrderBlocks）也算移動過（Rules.TabReleaseMoved）；設定關著或沒鎖時照舊是點一下。
        /// </summary>
        static void ReleasePressedTab(TabRecord r, Vector2 mouse)
        {
            bool past = !_pressMoved && (mouse - _pressMouse).magnitude > Rules.DragThresholdPixels;
            bool moved = Rules.TabReleaseMoved(_pressMoved, past, past && KeepOrderBlocks(r));
            bool overSame = false;
            if (moved)
            {
                var (strip, index) = RaycastTab(mouse, false);
                overSame = ReferenceEquals(strip, _pressStrip) && strip.Spec != null && index >= 0 && index < strip.Spec.Ids.Count && strip.Spec.Ids[index] == _pressId;
            }
            bool click = Rules.TabReleaseClicks(moved, overSame);
            if (moved && WindowTabsMod.Debug)
                WindowTabsMod.DebugLog($"放開分頁 {Name(_pressId)}（鎖住時固定分頁順序，沒有拖{(_pressMoved ? "" : "；放開這一幀才移過門檻")}）：" +
                                       $"{(click ? "還在同一個分頁上，當成點了那頁" : "不在同一個分頁上，什麼都不做")}");
            if (click) ClickTab(r, _pressStrip, _pressId);
        }

        /// <summary>
        /// 設定「鎖住時固定分頁順序」擋不擋這次按著的分頁（2.9.0 起，Rules.KeepOrderBlocks）：按著移過門檻時（PressTab）與放開時補算
        /// （ReleasePressedTab）都用這一支。先看設定（便宜），關著時不算鎖；鎖的判斷和 DragTab 同一個（LockHolds）。
        /// </summary>
        static bool KeepOrderBlocks(TabRecord r)
        {
            bool keepOrder = KeepOrderSetting();
            return Rules.KeepOrderBlocks(keepOrder, keepOrder && LockHolds(r.Find(_pressId), OwnerId(_pressStrip.Window)));
        }

        /// <summary>
        /// 鎖住時固定分頁順序的設定（2.9.0 起）。讀設定出錯時當作關著（照舊能在鎖住的組裡重排）、只記一次：
        /// 不能讓例外一路丟到 Tick 的 catch，那裡會 EndDrag，變成每次按著分頁都被取消（照 FadeSetting）。
        /// </summary>
        static bool KeepOrderSetting()
        {
            try { return Settings.KeepOrderWhenLocked; }
            catch (Exception e)
            {
                LogOnce("讀鎖住時固定分頁順序的設定", e);
                return false;
            }
        }

        /// <summary>
        /// 合併時變透明的設定（2.7.0 起）。讀設定出錯時當作關著、只記一次：不能讓例外一路丟到 Tick 的 catch，
        /// 那裡會 EndDrag，變成每次拖視窗都被取消。
        /// </summary>
        static bool FadeSetting()
        {
            try { return Settings.FadeWhileMerging; }
            catch (Exception e)
            {
                LogOnce("讀合併時變透明的設定", e);
                return false;
            }
        }

        /// <summary>
        /// 放掉拖曳的狀態、影子、預告分頁，恢復被拖的視窗的透明度（2.7.0 起：所有結束拖曳的路都經過這裡，
        /// 失去焦點取消、視窗不見、出例外、不能動作、外出、離開店鋪畫面）。
        /// </summary>
        static void EndDrag()
        {
            DragFade.End();
            _mode = Mode.Idle;
            _pressStrip = null;
            _pressId = 0;
            _pressMoved = false;
            _pressWindow = null;
            _pressOnTitle = false;
            _seekTarget = false;
            _dragWindow = null;
            _target = null;
            _blockedBy = null;
            _own = null;
            _dragLabel = null;
            _previewLabel = null;
            _previewWindow = null;
            DestroyGhost();
            ClearDrop();
        }

        /// <summary>
        /// 預告分頁的名稱：被拖的那頁放開後會拿到的名稱＋編號（拖整組時寫被拖的那頁）。
        /// 目標換了才重算；放在自己的分頁條上（重排）編號不變，照它現在的名稱。
        /// </summary>
        static void UpdatePreviewLabel(TabRecord r)
        {
            if (_target == null) { _previewWindow = null; _previewLabel = null; return; }
            if (ReferenceEquals(_target.Window, _previewWindow) && _target.Own == _previewOwn) return;
            _previewWindow = _target.Window;
            _previewOwn = _target.Own;
            _previewLabel = _target.Own ? _dragLabel : PreviewLabel(r, _target);
        }

        /// <summary>
        /// 照放開後的 Merge＋Renumber 同樣的規則（TabRecord.PreviewNumbers）算被拖的那頁的編號。
        /// 還沒發編號的物品（放開時才發）用不會撞到的假編號；名字照放開後 Items 重取的方式（組裡的用 _names，獨立的視窗現在取）。
        /// </summary>
        static string PreviewLabel(TabRecord r, Target t)
        {
            const int NoIdDragged = int.MinValue, NoIdTarget = int.MinValue + 1;
            try
            {
                var itemT = GameWindows.OwnerItem(t.Window);
                if (itemT == null) return _dragLabel;
                int idT = itemT.uniqueId != 0 ? itemT.uniqueId : NoIdTarget;
                int dragged;
                string draggedName;
                List<int> moving;
                if (_mode == Mode.DragTab)
                {
                    dragged = _pressId;
                    draggedName = KnownName(dragged);
                    moving = new List<int> { dragged };
                }
                else
                {
                    var di = _dragWindow != null ? GameWindows.OwnerItem(_dragWindow) : null;
                    if (di == null) return _dragLabel;
                    dragged = di.uniqueId != 0 ? di.uniqueId : NoIdDragged;
                    var gD = di.uniqueId != 0 ? r.Find(dragged) : null;
                    // 和 DropWindow 一樣：整組併過去時只帶還在的組員
                    moving = gD != null
                        ? gD.Members.Where(id => id == dragged || (_items != null && _items.ContainsKey(id))).ToList()
                        : new List<int> { dragged };
                    draggedName = KnownName(dragged) ?? TryName(di);
                }
                string targetName = r.Find(idT) == null ? TryName(itemT) : null;
                string NameOf(int id) => id == dragged ? draggedName : id == idT && targetName != null ? targetName : KnownName(id);
                // alive 和放開時給 Merge 的一樣（DropWindow、DropTab）：目標那組在店裡的只剩它自己時照「新組＝目標＋拖過來的」算
                var numbers = r.PreviewNumbers(moving, idT, NameOf, AliveOrNull(dragged, idT));
                if (draggedName == null) return _dragLabel;
                return Rules.Label(draggedName, numbers.TryGetValue(dragged, out var n) ? n.N : 0);
            }
            catch (Exception e)
            {
                LogOnce("算預告分頁的名稱", e);
                return _dragLabel;
            }
        }

        /// <summary>
        /// UGUI 射線打到的第一個東西是不是某個分頁條的分頁（被別的視窗、面板蓋住時就不是）。
        /// skipDragged：拖著物品時跳過遊戲畫拖曳中物品的那幾層（tempRoot、overlayRoot），看它底下是什麼。
        /// </summary>
        static (TabStrip strip, int index) RaycastTab(Vector2 mouse, bool skipDragged)
        {
            var go = FirstHit(mouse, skipDragged);
            return go != null && TabStrip.ByGameObject.TryGetValue(go.GetInstanceID(), out var hit) ? hit : (null, -1);
        }

        /// <summary>
        /// UGUI 射線打到的第一個東西（最上面的；沒有回傳 null）。和遊戲找滑鼠底下的元素（RenderHandler.RaycastFindParentElement）一樣用
        /// EventSystem.RaycastAll，但不像它跳過沒有 TreeNodeRender 的物件：其他 mod 接射線的介面蓋在上面也算蓋住。
        /// 視窗、面板都接射線，被蓋住的打不到。skipDragged：跳過遊戲畫拖曳中物品的那幾層（tempRoot、overlayRoot）。
        /// </summary>
        static GameObject FirstHit(Vector2 mouse, bool skipDragged)
        {
            var es = EventSystem.current;
            if (es == null) return null;
            if (_ped == null) _ped = new PointerEventData(es);
            _ped.position = mouse;
            _hits.Clear();
            es.RaycastAll(_ped, _hits);
            Transform temp = null, overlay = null;
            if (skipDragged)
            {
                var rh = RenderHandler.current;
                if (rh != null)
                {
                    temp = rh.tempRootObject != null ? rh.tempRootObject.transform : null;
                    overlay = rh.overlayRootObject != null ? rh.overlayRootObject.transform : null;
                }
            }
            for (int i = 0; i < _hits.Count; i++)
            {
                var go = _hits[i].gameObject;
                if (go == null) continue;
                var t = go.transform;
                if ((temp != null && t.IsChildOf(temp)) || (overlay != null && t.IsChildOf(overlay))) continue;
                return go;
            }
            return null;
        }

        /// <summary>
        /// 滑鼠底下最上面的東西屬於哪個開著的視窗（被別的視窗、面板、其他 mod 的介面蓋住的部分不算）：
        /// 射線打到的第一個東西往上找，第一個是某個開著的視窗 handler 的就是它（視窗的部件、物品、分頁條都是 handler 底下的物件；
        /// 往上找到的第一個＝最裡面那個，萬一視窗的 handler 疊在別的視窗底下也不會認錯）。打到的不屬於任何視窗（面板、店裡固定的格子以外的介面、
        /// 什麼都沒打到）回傳 null。只看開著的視窗（WindowsHandler.visibleWindows），所以不分是不是分頁組，由呼叫的人判斷。
        /// </summary>
        static PixelWindow WindowUnderMouse(Vector2 mouse, bool skipDragged)
        {
            var go = FirstHit(mouse, skipDragged);
            if (go == null) return null;
            IndexHandlers();
            return OwnerWindow(go.transform);
        }

        /// <summary>開著的視窗的 handler → 視窗（IndexHandlers 每次用之前重建；Reset 時清掉，不留著舊場景的物件）。</summary>
        static readonly Dictionary<Transform, PixelWindow> _byHandler = new Dictionary<Transform, PixelWindow>();

        /// <summary>重建 _byHandler：現在開著的視窗（WindowsHandler.visibleWindows）。</summary>
        static void IndexHandlers()
        {
            _byHandler.Clear();
            foreach (var w in GameWindows.VisibleWindows())
            {
                var handler = w.handler;
                var rt = handler != null ? handler.rectTransform : null;
                if (rt != null && !_byHandler.ContainsKey(rt)) _byHandler[rt] = w;
            }
        }

        /// <summary>
        /// t 屬於哪個開著的視窗：往上找父物件，第一個是某個視窗的 handler 的就是它（最裡面那個）；都不是回傳 null。先叫 IndexHandlers。
        /// </summary>
        static PixelWindow OwnerWindow(Transform t)
        {
            for (; t != null; t = t.parent)
                if (_byHandler.TryGetValue(t, out var w)) return w;
            return null;
        }

        /// <summary>FindTarget 這一次的：射線在滑鼠這點打得到哪些開著的視窗（CollectHitWindows 填）。</summary>
        static readonly HashSet<PixelWindow> _hitWindows = new HashSet<PixelWindow>();

        /// <summary>
        /// 射線在 mouse 這點打得到哪些開著的視窗的東西（視窗的部件、裡面的物品、本 mod 的分頁條），填進 _hitWindows。
        /// 用 RaycastAll 的全部結果、不只第一個：UGUI 的圖彼此不擋，被別的視窗、拖曳中的影子與擋板蓋住的照樣打得到，
        /// 所以「在矩形範圍裡卻沒打到」＝這個視窗在這點是透明的。101-Rev2 起機器視窗多列面板的缺角就是這樣
        /// （遊戲在背景上掛 MachineryRaycastHoles，缺角那塊不接射線，看得到、點得到底下的視窗）。
        /// 不引用 MachineryRaycastHoles 與 MachineryPanelRow.EmptyAreas：Steam 預設分支（100-Rev13）沒有，Mono 編譯到就丟例外。
        /// 預設分支上分頁視窗的背景整塊接射線，結果和矩形一樣：機器樣式的背景擺成整個視窗大、raycastTarget＝canMove || forceRaycast（MachineryValidate）；
        /// 舊樣式的背景少上緣 2 單位，但 raycastPadding 上緣 −2 補回來（Validate），也是整塊。
        /// 回傳 false＝這次的射線不能用，呼叫的人照矩形算（和 2.8.1 一樣）：沒有 EventSystem、射線出錯，或射線什麼都沒打到。
        /// 通常只剩前兩種：拖視窗時被拖的視窗、拖分頁時擋板（影子建得起來的話，GhostTab.Create）在游標底下、打得到。
        /// 例外（只讀審查提的）：換畫布那一幀（下面）被拖的視窗也打不到，拖視窗多半照矩形；擋板不跟著搬，拖分頁照樣打得到。
        /// 影子建不起來時沒有擋板，拖分頁可能照矩形，下面 GPT #1 的情形會回來（機率很低，建失敗已經寫 log）。
        /// 不能改回「分頁視窗一個都沒打到就照矩形」（2.8.2 第一版，為了只讀審查推測的換畫布那一幀）：預告分頁不接射線（TabStrip.NewView），
        /// 拖分頁經過缺角、游標在預告上時打不到任何分頁視窗，照矩形就成了前面視窗的內容區、沒有目標，
        /// 游標在某頁左半邊時預告插到游標底下，還會一幀有、一幀沒有地閃（GPT 發布審查 2026-12-08-2359 #1）。
        /// 換畫布那一幀（紙張面板拉到前面時遊戲把可移動視窗都搬回原本的畫布，UIFamilyLayer.BringPanelsToFront，下一次 ToFront 又一起搬到浮動畫布；
        /// 剛換畫布、畫布還沒處理過的圖 GraphicRaycaster 會跳過，depth −1）因此所有分頁視窗都會被當成透明、照分頁條的矩形找到被蓋住的分頁條：
        /// 拖分頁時只有那一幀、剛好在那一幀放開才會併進被蓋住的那組，接受。
        /// </summary>
        static bool CollectHitWindows(Vector2 mouse)
        {
            _hitWindows.Clear();
            try
            {
                var es = EventSystem.current;
                if (es == null) return false;
                if (_ped == null) _ped = new PointerEventData(es);
                _ped.position = mouse;
                _hits.Clear();
                es.RaycastAll(_ped, _hits);
                IndexHandlers();
                for (int i = 0; i < _hits.Count; i++)
                {
                    var go = _hits[i].gameObject;
                    if (go == null) continue;
                    var w = OwnerWindow(go.transform);
                    if (w != null) _hitWindows.Add(w);
                }
                return _hits.Count > 0;
            }
            catch (Exception e)
            {
                LogOnce("找目標時看視窗透不透明", e);
                _hitWindows.Clear();
                return false;
            }
        }

        /// <summary>
        /// 切頁鍵：這一幀按下了設定的下一頁／上一頁的鍵，就把滑鼠底下那組照分頁條上顯示的順序切到下一頁或上一頁
        /// （最後一頁的下一頁是第一頁，Rules.SwitchCandidates）。跳過找不到的、打不開的（上鎖的容器，或 Switch 開不起來）、正被拖著的箱子
        /// 自己那頁；全部都跳過就不動作。切頁走 Switch（播開啟音效，和點分頁一樣）；拖著物品時和停在分頁上切頁走同一條路，
        /// 遊戲的拖曳照常、可以放進新的那頁。不動作：打字中、選項正在設定按鍵、拖視窗或分頁的途中；
        /// 暫停選單、選項、拖面板、拉框、外出由 Tick 的 CanAct 擋在前面。有切頁回傳 true。
        /// 除錯 log 只在按下的那一幀寫（切了哪組、從哪頁到哪頁，或不動作的原因），不會每幀洗版。
        /// </summary>
        static bool HandleSwitchKeys(TabRecord r)
        {
            try
            {
                int dir = Settings.PressedDirection();
                if (dir == 0) return false;
                string key = dir > 0 ? "下一頁" : "上一頁";
                // 選項正在擷取按鍵（和擷取結束的那一幀）：遊戲自己的快捷鍵也不動作（官方指南要求，照視窗群組）
                if (KeyBindHelper.SuppressHotkeys) { WindowTabsMod.DebugLog($"切頁鍵（{key}）：選項正在設定按鍵，不動作"); return false; }
                // 遊戲的打字判斷：isTyping 或任何輸入框有焦點；簡易待辦打字時也會讓它成立
                if (StoreUIManager.IsAnyTyping()) { WindowTabsMod.DebugLog($"切頁鍵（{key}）：打字中，不動作"); return false; }
                if (_mode != Mode.Idle && _mode != Mode.DragItem)
                {
                    WindowTabsMod.DebugLog($"切頁鍵（{key}）：拖視窗或分頁的途中（{_mode}），不動作");
                    return false;
                }
                var mouse = (Vector2)Input.mousePosition;
                var w = WindowUnderMouse(mouse, _mode == Mode.DragItem);
                var item = w != null ? GameWindows.OwnerItem(w) : null;
                var g = item != null && item.uniqueId != 0 ? r.Find(item.uniqueId) : null;
                if (g == null)
                {
                    if (WindowTabsMod.Debug)
                        WindowTabsMod.DebugLog($"切頁鍵（{key}）：游標不在任何一組上（{(w == null ? "底下不是開著的視窗" : $"「{GameWindows.Title(w)}」不在分頁組裡")}），不動作");
                    return false;
                }
                int cur = item.uniqueId;
                // 照分頁條上顯示的順序（和 UpdateStrips 一樣：找不到的物品不顯示，開著的那頁一定在）；剛重抓過，跳過時看的是最新的
                var items = Items(true);
                var order = g.Members.Where(id => id == cur || items.ContainsKey(id)).ToList();
                int at = order.IndexOf(cur);
                if (order.Count < 2)
                {
                    WindowTabsMod.DebugLog($"切頁鍵（{key}）：{Name(cur)} 那組只剩一頁，不動作");
                    return false;
                }
                var tried = new HashSet<int>();
                bool Usable(int i)
                {
                    if (tried.Contains(i)) return false;
                    // 找不到、打不開（上鎖的容器）、正被拖著（遊戲拖箱子時把它的視窗藏起來）的跳過
                    return items.TryGetValue(order[i], out var it) && GameWindows.CanOpen(it) && !GameWindows.IsBeingDragged(it);
                }
                while (true)
                {
                    int i = Rules.NextTab(order.Count, at, dir, Usable);
                    if (i < 0) break;
                    tried.Add(i);
                    if (!Switch(r, g, w, order[i])) continue; // 開不起來：試再下一個
                    // 拖著物品時：切完後停留切頁先凍住，游標底下的分頁不標亮、不計時，滑鼠移到別的分頁或移出分頁條才算（_hoverFrozen）
                    FreezeHover();
                    WindowTabsMod.DebugLog($"切頁鍵（{key}）：{Name(cur)} → {Name(order[i])}（那組 {order.Count} 頁的第 {at + 1} → {i + 1} 頁）");
                    return true;
                }
                WindowTabsMod.DebugLog($"切頁鍵（{key}）：{Name(cur)} 那組的其他頁都找不到、打不開或正被拖著，不動作");
                return false;
            }
            catch (Exception e)
            {
                LogOnce("切頁鍵", e);
                return false;
            }
        }

        /// <summary>
        /// 拖到哪裡：照上下順序（focusStamp 大的在上面）找滑鼠底下的視窗，跳過被拖的那個；
        /// 最上面那個的分頁條或標題列在滑鼠底下就是目標，滑鼠在它的內容區就什麼都不是（被它擋住了）。
        /// 在它的範圍裡、射線卻打不到它的（101-Rev2 起機器視窗的缺角，CollectHitWindows）不算在滑鼠底下，照它底下的找。
        /// 只有店裡自己的箱子能組（_own）。tabDrag：拖分頁時，自己這組的分頁條＝重排，自己的標題列＝取消。
        /// 最上面那個所在的組鎖住了（2.6.0 起，Rules.AcceptsMerge）：沒有目標、記在 _blockedBy（不出預告、不顯示被擋；
        /// 拖分頁時放開＝取消）。它蓋在最上面，和內容區一樣不往下找。
        /// </summary>
        static Target FindTarget(TabRecord r, List<PixelWindow> windows, Vector2 mouse, PixelWindow dragged, bool tabDrag)
        {
            _why = null;
            _blockedBy = null;
            _through = null;
            _rayFallback = false;
            // 店裡物品的清單（開始拖時抓的）是 null（FindAllItem 失敗）時：拖視窗、移到別組都沒有目標；
            // 在自己的分頁條裡重排不需要它（組裡的本來就是店裡的），照樣算，不然放開會變成拖出來
            if (_own == null && !tabDrag) { _why = "沒有店裡物品的清單"; return null; }
            if (!tabDrag)
            {
                var di = GameWindows.OwnerItem(dragged);
                if (di == null || !_own.Contains(di)) { _why = "拖的視窗不是店裡自己的物品"; return null; }
            }
            int hitsKnown = 0; // 0＝這次還沒看射線，1＝看過、_hitWindows 可以用，-1＝看不了（照矩形算）
            foreach (var w in windows.Where(w => w.IsVisible()).OrderByDescending(w => w.focusStamp))
            {
                bool self = ReferenceEquals(w, dragged);
                if (self && !tabDrag) continue; // 拖著的視窗蓋在最上面，看它底下
                _strips.TryGetValue(w, out var strip);
                var cam = GameWindows.CameraOf(w); // 分頁條、視窗、標題列都在同一個畫布：每個視窗只找一次相機
                // 滑鼠在不在分頁條上，照原本的排法判斷（ContainsBase）：被拖的那頁移過去、預告分頁擠進來後範圍可能變，
                // 只用畫出來的會每幀反覆。自己的分頁條另外有容忍範圍；別人的分頁條原本的範圍一定算，預告多出來的那塊也算
                // （畫出來的範圍，Contains）：多出來的只造成遲滯（進去了就留著），不會來回
                bool overStrip = strip != null && strip.Spec != null &&
                    (self ? strip.ContainsBase(mouse, cam, true, _pressId) : strip.ContainsBase(mouse, cam, false) || strip.Contains(mouse, cam));
                if (!overStrip)
                {
                    // 拖曳中每幀對每個視窗都跑：先看整塊的範圍，在範圍裡才算標題列（標題列在範圍裡面）
                    if (!GameWindows.Contains(w, mouse, cam)) continue;
                    // 在範圍裡、射線卻打不到它（101-Rev2 起機器視窗的缺角，CollectHitWindows）：這點它是透明的，
                    // 玩家看得到、遊戲點得到的是底下的視窗，照底下的找。射線每次找目標最多看一次，要用到才看
                    if (hitsKnown == 0)
                    {
                        hitsKnown = CollectHitWindows(mouse) ? 1 : -1;
                        _rayFallback = hitsKnown < 0;
                    }
                    if (hitsKnown == 1 && !_hitWindows.Contains(w))
                    {
                        if (WindowTabsMod.Debug && _through == null) _through = GameWindows.Title(w);
                        continue;
                    }
                    if (!GameWindows.IsOverTitle(w, mouse, cam))
                    {
                        if (WindowTabsMod.Debug)
                            _why = $"滑鼠在「{GameWindows.Title(w)}」{ScreenRect(GameWindows.ScreenFrame(w, cam))} 的內容區"; // 不帶滑鼠座標：狀態變了才記，帶了會每幀都記
                        return null;
                    }
                }
                if (self)
                {
                    if (!overStrip) { _why = "自己的標題列"; return null; } // 自己的標題列：取消，不拖出來
                    // 插在「拿掉被拖那頁之後」的第幾個前面，照拿掉它之後的排法算：被拖的那頁畫在哪裡都不影響
                    return new Target { Window = w, Own = true, OnStrip = true, At = strip.InsertIndexAt(mouse, _pressId) };
                }
                // 鎖住的組不算目標，先看這個：店裡物品的清單抓不到時也要認得出來，
                // 不然拖別組的分頁停在鎖住的組上放開會變成拆出來（要的是取消）
                var lockedT = LockedGroupOf(r, w);
                if (!Rules.AcceptsMerge(lockedT != null))
                {
                    _blockedBy = lockedT;
                    if (WindowTabsMod.Debug) _why = $"「{GameWindows.Title(w)}」那組鎖住了，不合併（被擋）";
                    return null;
                }
                if (_own == null) { _why = "沒有店裡物品的清單"; return null; }
                var item = GameWindows.OwnerItem(w);
                if (item == null || !_own.Contains(item)) { _why = $"「{GameWindows.Title(w)}」不是店裡自己的物品"; return null; }
                int count = strip != null && strip.Spec != null ? strip.Spec.Ids.Count : 1;
                // 分頁條上：插在滑鼠的位置；標題列：加在最後
                int at = overStrip ? strip.InsertIndexAt(mouse) : count;
                return new Target { Window = w, OnStrip = overStrip, At = Math.Max(0, Math.Min(at, count)) };
            }
            _why = "滑鼠底下沒有別的視窗";
            return null;
        }

        /// <summary>除錯 log 用：螢幕上的範圍（左下～右上，像素）。</summary>
        static string ScreenRect(Rect? r) =>
            r == null ? "（沒有）" : $"({r.Value.xMin:0},{r.Value.yMin:0})~({r.Value.xMax:0},{r.Value.yMax:0})";

        /// <summary>
        /// 目標的「插在第 At 個前面」換成「插在哪個編號前面」（null＝最後）。目標在組裡時看它顯示的分頁；
        /// 還沒有組時它顯示的只有它自己（At＝0 就是插在它前面）。idT 是目標發過編號之後的編號。
        /// </summary>
        static int? InsertBefore(TabRecord r, Target t, int idT)
        {
            _strips.TryGetValue(t.Window, out var strip);
            var shown = r.Find(idT) != null && strip?.Spec != null ? strip.Spec.Ids : new List<int> { idT };
            return t.At >= 0 && t.At < shown.Count ? shown[t.At] : (int?)null;
        }

        /// <summary>點分頁：切到那頁。</summary>
        static void ClickTab(TabRecord r, TabStrip strip, int id)
        {
            var g = r.Find(id);
            if (g == null || g.Active == id) return;
            Switch(r, g, strip.Window, id);
        }

        /// <summary>
        /// 切到 toId：先在這組的位置開新的（開不起來就什麼都不動，例如上鎖的容器），再關原本開著的那頁。
        /// 開啟音效照遊戲雙擊時播（切頁的回饋）。
        /// </summary>
        static bool Switch(TabRecord r, TabGroup g, PixelWindow current, int toId)
        {
            var items = Items(true);
            if (!items.TryGetValue(toId, out var item))
            {
                WindowTabsMod.DebugLog($"切到 {Name(toId)}：找不到這個物品");
                return false;
            }
            if (!GameWindows.Open(item, new Vector2(g.X, g.Y), true))
            {
                WindowTabsMod.DebugLog($"切到 {Name(toId)}：打不開（可能是上鎖的容器）");
                return false;
            }
            if (!ReferenceEquals(item.contentWindow, current)) GameWindows.Close(current);
            g.Active = toId;
            Persist(r);
            WindowTabsMod.DebugLog($"切到 {Name(toId)}");
            return true;
        }

        /// <summary>
        /// 拖著物品（單一或框選的一組）的每一幀：設定「物品直接放進分頁」打開時（2.8.0 起）只標亮能放的分頁、出提示框（HoverForDrop），
        /// 關著時照舊停留切頁（HoverWhileDraggingItem），完全不變。設定每幀讀，按套用就生效。
        /// </summary>
        static void DragItemFrame(TabRecord r, Vector2 mouse)
        {
            if (DropSetting()) { HoverForDrop(r, mouse); return; }
            ClearDrop();
            HoverWhileDraggingItem(r, mouse);
        }

        /// <summary>
        /// 物品直接放進分頁的設定（2.8.0 起）。讀設定出錯時當作關著（照舊停留切頁）、只記一次：不能讓例外一路丟到 Tick 的 catch（照 FadeSetting）。
        /// </summary>
        static bool DropSetting()
        {
            try { return Settings.DropIntoTabs; }
            catch (Exception e)
            {
                LogOnce("讀物品直接放進分頁的設定", e);
                return false;
            }
        }

        /// <summary>
        /// 開關打開時拖著物品停在分頁上（2.8.0 起）：游標底下的分頁（RaycastTab，跳過拖曳中物品那幾層）能放才標亮（_hoverId，
        /// 樣式照停留切頁時的標亮：變亮、字變黃），不計時、不切頁，停留切頁與「切過頁先凍住」都不管。能放的條件在 Rules.TabAcceptsDrop
        /// （ItemDrop.Accepts）：鎖住整組不影響、目前那頁也算。拖單一物品而且能放時顯示遊戲的提示框；拖一組時只標亮。
        /// 提示框只在需要時重算（Rules.KeepDropTooltip）：滑鼠沒動、箱子物品數量都和上一幀我們顯示時一樣就什麼都不叫，照遊戲只在滑鼠移動那幀算。
        /// 每幀記下放開時要放的東西（ItemDrop.Capture），讀不到就不標亮、不放。切頁鍵照舊（HandleSwitchKeys），切完照游標底下換成的分頁判斷。
        /// </summary>
        static void HoverForDrop(TabRecord r, Vector2 mouse)
        {
            bool moved = mouse != _dropMouse;
            _dropMouse = mouse;
            _hoverFrozen = false;
            int id = DropTabAt(mouse);
            // 拖單一物品優先（兩個同時成立照理不會）；拖一組時 ItemMouseDragHandler 不算拖曳中
            bool group = !GameWindows.DraggingItem();
            _dropGroup = group;
            bool accepts = false;
            string why = null;
            GameItem box = null;
            if (id == 0) { _dropItems.Clear(); _dropCount = -1; }
            else if (!ItemDrop.Capture(group, _dropItems, out _dropCount)) why = "讀不到拖著的東西";
            else if (!Items().TryGetValue(id, out box)) why = "找不到那頁的物品";
            else accepts = ItemDrop.Accepts(box, _dropItems, out why);
            _dropOverId = id;
            _dropWhy = why;
            _dropTargetId = accepts ? id : 0;
            _hoverId = _dropTargetId;
            bool want = Rules.ShowDropTooltip(!group, accepts) && _dropItems.Count > 0;
            var tipItem = want ? _dropItems[0].Item : null;
            bool sameTip = want && ReferenceEquals(box, _tipBox) && ReferenceEquals(tipItem, _tipItem) && _dropCount == _tipCount;
            // 上一幀我們顯示的那個還在畫面上（滑鼠沒動那幀遊戲不收）：什麼都不叫
            bool show = Rules.KeepDropTooltip(_dropTooltipShown, want, moved, sameTip) || (want && ItemDrop.ShowTooltip(tipItem, box, mouse));
            if (Rules.HideDropTooltip(_dropTooltipShown, show, moved)) ItemDrop.HideTooltip();
            _dropTooltipShown = show;
            _tipBox = show ? box : null;
            _tipItem = show ? tipItem : null;
            _tipCount = show ? _dropCount : -1;
            if (WindowTabsMod.Debug)
            {
                // 分頁或狀態變了才記，不每幀洗版。分頁也要比：只比狀態時，從能放的分頁直接移到旁邊也能放的分頁不會記，
                // log 寫停在 A、實際放進 B（2.8.0 第一次實測看到）
                string now = id == 0 ? null : accepts ? $"能放（{(group ? $"拖一組 {_dropItems.Count} 件" : $"拖著 {_dropCount} 個")}）" : $"不能放（{why}）";
                string key = now == null ? null : $"{id}|{now}";
                if (key != _dropLogged)
                {
                    WindowTabsMod.DebugLog(now != null ? $"拖著物品停在分頁 {Name(id)} 上：{now}" : "拖著物品移出分頁");
                    _dropLogged = key;
                }
            }
        }

        /// <summary>
        /// 拖著物品的拖曳結束那一幀（2.8.0 起）：遊戲在 Update 先處理放開（游標在我們的分頁上時它看不到物品也看不到格子，
        /// 物品回到原處），我們在 LateUpdate 接著放。只有真的放開左鍵（Rules.OnRelease）、而且上一幀標亮的那頁能放時才放：
        /// 拖單一物品放拖著的數量、拖一組每個各自放（ItemDrop.Place），放得下多少放多少。放進去以後不切頁，把那組開著的視窗拉到最上面；
        /// 不另外給回饋（遊戲照常播放下的聲音）。開關關著、上一幀游標不在分頁上（遊戲自己的放下）時什麼都不做、不記 log。
        /// 拖一組時另外要放開那一幀的游標（mouse）也還在那頁上：遊戲的 EndGroupDrag 用這一幀的游標重新射線，游標剛好移到格子或物品上時
        /// 遊戲自己會動作（同一格子裡精確擺放不改 parentInventory、unitCount，DropSkip.MovedByGame 擋不住），我們就不放（Rules.OnRelease 的 MovedOff）。
        /// 拖單一物品時遊戲用的是上一幀滑鼠移動時算好的目標，和我們一樣用上一幀的。
        /// </summary>
        static void ReleaseDrop(TabRecord r, bool held, Vector2 mouse)
        {
            int target = _dropTargetId, over = _dropOverId, count = _dropCount;
            bool group = _dropGroup;
            string why = _dropWhy;
            var items = new List<ItemDrop.Entry>(_dropItems);
            ClearDrop();
            if (over == 0) return;
            var g = r.Find(over);
            // 除錯模式才組字串
            bool debug = WindowTabsMod.Debug;
            string tab = debug ? $"分頁 {Name(over)}{(g != null ? NumberText(g, over) : "")}" : null;
            // 拖一組：放開那一幀游標底下的分頁（遊戲的影子在 Update 的 EndGroupDrag 已經收回原處，跳不跳過那幾層都一樣；照停著時一樣跳過）
            int releaseTab = group ? DropTabAt(mouse) : 0;
            switch (Rules.OnRelease(_wasHeld, held, Application.isFocused, target, group, releaseTab))
            {
                case Rules.DropRelease.LostFocus:
                    if (debug) WindowTabsMod.DebugLog($"拖著物品停在{tab}上：遊戲失去焦點，不放進去");
                    return;
                case Rules.DropRelease.Cancelled:
                    if (debug) WindowTabsMod.DebugLog($"拖著物品停在{tab}上：拖曳被取消（左鍵還按著），不放進去");
                    return;
                case Rules.DropRelease.NoTarget:
                    if (debug) WindowTabsMod.DebugLog($"放開在{tab}上：不能放（{why ?? "?"}），物品留在原處");
                    return;
                case Rules.DropRelease.MovedOff:
                    if (debug)
                        WindowTabsMod.DebugLog($"放開一組物品時游標已經離開{tab}（現在{(releaseTab == 0 ? "不在分頁上" : $"在分頁 {Name(releaseTab)} 上")}）：" +
                                               "遊戲照放開那一幀的游標處理，不放進去");
                    return;
            }
            if (!Items().TryGetValue(target, out var box) || box == null)
            {
                if (debug) WindowTabsMod.DebugLog($"放開在{tab}上：找不到那頁的物品，不放");
                return;
            }
            if (items.Count == 0 || (!group && count < 1))
            {
                if (debug) WindowTabsMod.DebugLog($"放開在{tab}上：讀不到拖著的東西或數量，不放");
                return;
            }
            var res = ItemDrop.Place(box, items, group, count);
            if (debug)
            {
                if (group)
                    WindowTabsMod.DebugLog($"放開一組物品在{tab}上：放進去 {res.Placed} 個、{res.Left} 個放不下留在原處、{res.Skipped} 件不放（共 {items.Count} 件）");
                else if (res.Why != Rules.DropSkip.None)
                    WindowTabsMod.DebugLog($"放開物品在{tab}上：不放（{SkipText(res.Why)}）");
                else
                    WindowTabsMod.DebugLog($"放開物品在{tab}上：拖著 {count} 個，放進去 {res.Placed} 個、剩 {res.Left} 個留在原處");
            }
            if (res.Placed <= 0) return;
            // 有東西放進去了：照「有動作時立刻重抓」重抓店裡的物品；不切頁，把那組開著的視窗拉到最上面（遊戲的倉庫分頁也是）
            Items(true);
            BringGroupToFront(g);
        }

        /// <summary>除錯 log 用：放開時某個物品為什麼不放。</summary>
        static string SkipText(Rules.DropSkip s)
        {
            switch (s)
            {
                case Rules.DropSkip.Gone: return "物品不見了";
                case Rules.DropSkip.MovedByGame: return "遊戲已經把它放到別處了";
                case Rules.DropSkip.NotRemovable: return "拿不起來";
                case Rules.DropSkip.IsTarget: return "就是那頁的箱子";
                case Rules.DropSkip.AlreadyInside: return "本來就在那個箱子裡";
                case Rules.DropSkip.DoesNotFit: return "放不進去";
                case Rules.DropSkip.NoAmount: return "要放的數量小於 1";
                case Rules.DropSkip.Failed: return "放的時候出錯，見上面的錯誤";
                default: return s.ToString();
            }
        }

        /// <summary>
        /// 拖著物品時游標底下的分頁編號（0＝不在分頁上；鏈條小分頁不算分頁）：射線跳過遊戲畫拖曳中物品那幾層（RaycastTab 的 skipDragged）。
        /// 停著時（HoverForDrop）與拖一組放開那一幀（ReleaseDrop）用同一套，才比得出是不是同一頁。
        /// </summary>
        static int DropTabAt(Vector2 mouse)
        {
            var (strip, index) = RaycastTab(mouse, true);
            bool onTab = strip != null && strip.Spec != null && index >= 0 && index < strip.Spec.Ids.Count;
            return onTab ? strip.Spec.Ids[index] : 0;
        }

        /// <summary>把這組開著的那頁拉到最上面（放進去以後）。</summary>
        static void BringGroupToFront(TabGroup g)
        {
            if (g == null) return;
            try
            {
                foreach (var w in GameWindows.VisibleWindows())
                    if (GameWindows.IsTabWindow(w) && g.Members.Contains(OwnerId(w))) w.ToFront(false);
            }
            catch (Exception e) { LogOnce("放進分頁後把視窗拉到最上面", e); }
        }

        /// <summary>
        /// 清掉直接放進分頁的狀態（2.8.0 起）：開關關著、拖曳結束（ReleaseDrop、EndDrag 都叫）。我們顯示的提示框照 ForgetDropTooltip 收。
        /// </summary>
        static void ClearDrop()
        {
            ForgetDropTooltip();
            _dropTargetId = 0;
            _dropOverId = 0;
            _dropWhy = null;
            _dropGroup = false;
            _dropCount = -1;
            _dropItems.Clear();
            _dropLogged = null;
        }

        /// <summary>
        /// 不再記著我們顯示的提示框。遊戲結束拖單一物品的每條路都會 HideTooltip（EndDrag 最後收；OnEventReset 在拖著時經過 EndDrag(cancelled: true)；
        /// AbortDrag 自己先收）；
        /// 遊戲還在拖單一物品（我們這邊先結束了，例如不能動作了）才自己收，不然它會一直留到遊戲下一次重算。
        /// </summary>
        static void ForgetDropTooltip()
        {
            _tipBox = null;
            _tipItem = null;
            _tipCount = -1;
            if (!_dropTooltipShown) return;
            _dropTooltipShown = false;
            if (GameWindows.DraggingItem()) ItemDrop.HideTooltip();
        }

        /// <summary>
        /// 拖著物品（單一或框選的一組）停在分頁上約半秒就切過去：停著的那個分頁先變亮（UpdateStrips 畫）。
        /// 不切到「正被拖的那個箱子」（拖一組時是組裡任何一個）：遊戲拖它時故意把它的視窗藏起來（不能把箱子放進自己裡面）。
        /// </summary>
        static void HoverWhileDraggingItem(TabRecord r, Vector2 mouse)
        {
            var (strip, index) = RaycastTab(mouse, true);
            bool onTab = strip != null && strip.Spec != null && index >= 0 && index < strip.Spec.Ids.Count;
            int id = onTab ? strip.Spec.Ids[index] : 0;
            bool moved = (mouse - _hoverMouse).sqrMagnitude > 0.25f;
            _hoverMouse = mouse;
            if (_hoverFrozen)
            {
                // 切過頁之後：滑鼠沒動（分頁條換頁後重排）或還在同一個分頁上就繼續凍著，記下現在底下的分頁
                if (Rules.StillFrozen(_frozenId, id, moved)) { _frozenId = id; _hoverId = 0; return; }
                _hoverFrozen = false;
            }
            if (!onTab) { _hoverId = 0; return; }
            if (id != _hoverId)
            {
                _hoverId = id;
                _hoverSince = Time.unscaledTime;
                return;
            }
            if (Time.unscaledTime - _hoverSince < Rules.HoverSwitchSeconds) return;
            _hoverSince = float.MaxValue; // 停在目前那頁、或切不過去的分頁上：不再重複觸發，滑鼠移開再回來才會再算
            var g = r.Find(id);
            if (g == null || g.Active == id) return;
            // 拖一組時，組裡任何一個箱子的分頁都不切
            if (Items().TryGetValue(id, out var item) && GameWindows.IsBeingDragged(item)) return;
            // 切過去後同樣凍住：新的那頁寬度不同、分頁條重排，滑鼠沒動也可能換成停在別的分頁上
            if (Switch(r, g, strip.Window, id)) FreezeHover();
        }

        /// <summary>切過頁之後凍住停留切頁（_hoverFrozen）；下一幀起由 HoverWhileDraggingItem 看滑鼠有沒有自己移到別的分頁。</summary>
        static void FreezeHover()
        {
            _hoverFrozen = true;
            _frozenId = Rules.UnknownTab;
            _hoverId = 0;
            // 開關打開時（2.8.0 起）凍住不管，但切完頁分頁條會重排：這一幀算好的目標作廢，下一幀照游標底下換成的分頁重算。
            // 這一幀剛好放開時除錯 log 寫的不放原因（不然會沿用上一個原因或寫「?」）
            _dropTargetId = 0;
            _dropWhy = "剛按了切頁鍵，分頁條重排了";
        }

        /// <summary>
        /// 拖視窗放到別的視窗的標題列或分頁條上：整組（拖的視窗在組裡時）或這個視窗併過去，
        /// 拖過來的變目前那頁、擺到目標的位置，目標原本開著的那頁關掉。
        /// </summary>
        static void DropWindow(TabRecord r)
        {
            var t = _target;
            var wd = _dragWindow;
            if (t == null || wd == null) return;
            var itemD = GameWindows.OwnerItem(wd);
            var itemT = GameWindows.OwnerItem(t.Window);
            if (itemD == null || itemT == null) return;
            int idD = itemD.GetUniqueID(); // 這時才發編號（遊戲關窗記位置時本來就會發）
            int idT = itemT.GetUniqueID();
            var items = Items(true);
            var gD = r.Find(idD);
            // 整組併過去時只帶還在的組員（賣掉、丟掉的不帶）
            var moving = gD != null ? gD.Members.Where(id => id == idD || items.ContainsKey(id)).ToList() : new List<int> { idD };
            var gT = r.Find(idT);
            var alive = AliveOrNull(idD, idT);
            var tPos = TargetPosition(gT, t.Window, alive);
            var arrivals = r.Arrivals(moving, idT, alive);
            var g = r.Merge(moving, idD, idT, InsertBefore(r, t, idT), tPos.x, tPos.y, out _, alive);
            if (g == null) return;
            RenumberMerged(g, arrivals, (idD, itemD), (idT, itemT));
            GameWindows.Place(wd, new Vector2(g.X, g.Y));
            wd.ToFront(false);
            GameWindows.Close(t.Window);
            Items(true, g, arrivals); // 新加入的分頁要有名稱；拖過來的在這組算新來的，照它們分配編號
            Persist(r);
            WindowTabsMod.DebugLog($"合併：{(gD != null ? "整組" : "")}{Name(idD)} 併到 {Name(idT)} 那組 → {Describe(g)}");
        }

        /// <summary>
        /// 放開拖著的分頁：自己的分頁條上＝重排；別的視窗的標題列或分頁條上＝移過去、變成那邊的目前那頁；
        /// 其他地方＝拖出來，在放開的位置變回獨立的視窗。拖走的是目前那頁時，原本那組改顯示旁邊那頁。
        /// 拖的分頁打不開（上鎖的容器）時什麼都不改。
        /// 鎖住整組（2.6.0 起，Rules.TabDrop）：鎖住的組的分頁一律照重排的位置放（mouse 是夾回分頁條裡的位置）；
        /// 別組的分頁放在鎖住的組上＝取消、回到原位。
        /// </summary>
        static void DropTab(TabRecord r, Vector2 mouse, bool srcLocked)
        {
            var t = _target;
            var srcWin = _pressStrip.Window;
            var gS = r.Find(_pressId);
            if (gS == null) { CancelDrop("它已經不在任何一組"); return; }
            var spot = t != null ? (t.Own ? Rules.TabDropSpot.OwnStrip : Rules.TabDropSpot.Other)
                : _blockedBy != null ? Rules.TabDropSpot.LockedOther
                : GameWindows.IsOverTitle(srcWin, mouse) ? Rules.TabDropSpot.OwnTitle
                : Rules.TabDropSpot.None;
            var action = Rules.TabDrop(srcLocked, spot);
            if (action == Rules.TabDropAction.Cancel)
            {
                if (WindowTabsMod.Debug)
                    CancelDrop(spot == Rules.TabDropSpot.LockedOther ? $"停在鎖住的組上，被擋，回到原位：{Describe(_blockedBy)}" : "放在自己的標題列");
                return;
            }
            if (action == Rules.TabDropAction.Reorder)
            {
                // 鎖住的組的分頁目標一律是自己的分頁條（OwnStripTarget），不會沒有目標；萬一沒有，保險起見什麼都不改（不拆出來）
                if (t == null || !t.Own) { CancelDrop("那組鎖住了，又不在自己的分頁條上"); return; }
                // t.At 是拿掉被拖那頁之後的位置；換成下一個分頁的編號，放開後的順序就是拖曳中畫出來的那樣。
                // Spec 是上一幀畫的（被拖的那頁可能已經移了位置），拿掉它之後的順序都一樣
                var spec = _pressStrip.Spec;
                var ids = spec?.Ids;
                int from = spec == null ? -1 : spec.LiftedFrom >= 0 ? spec.LiftedFrom : ids.IndexOf(_pressId);
                // 放回原位不叫 Reorder（組裡有沒顯示的分頁時，資料會變、看起來卻沒變；Rules.ReorderPlan）
                if (ids == null) { CancelDrop("自己的分頁條沒有內容"); return; }
                if (!Rules.ReorderPlan(ids, _pressId, from, t.At, out var before)) { CancelDrop("放回原本的位置"); return; }
                // 重排不改編號（編號跟著箱子）
                if (r.Reorder(_pressId, before))
                {
                    Persist(r);
                    WindowTabsMod.DebugLog($"重排：{Describe(gS)}");
                }
                else CancelDrop("順序沒變");
                return;
            }

            var items = Items(true);
            if (!items.TryGetValue(_pressId, out var item))
            {
                if (WindowTabsMod.Debug) CancelDrop($"店裡找不到 {Name(_pressId)}");
                return;
            }
            bool wasActive = gS.Active == _pressId && GameWindows.OwnerItem(srcWin)?.uniqueId == _pressId;
            if (!wasActive && !GameWindows.CanOpen(item))
            {
                WindowTabsMod.DebugLog($"{Name(_pressId)} 打不開（可能是上鎖的容器），不移動");
                return;
            }

            TabGroup merged = null;
            HashSet<int> arrivals = null;
            if (t != null)
            {
                var itemT = GameWindows.OwnerItem(t.Window);
                if (itemT == null) { CancelDrop("目標視窗沒有所屬的物品"); return; }
                int idT = itemT.GetUniqueID();
                var gT = r.Find(idT);
                var alive = AliveOrNull(_pressId, idT);
                var tPos = TargetPosition(gT, t.Window, alive);
                var moving = new List<int> { _pressId };
                arrivals = r.Arrivals(moving, idT, alive);
                var g = r.Merge(moving, _pressId, idT, InsertBefore(r, t, idT), tPos.x, tPos.y, out var sources, alive);
                if (g == null)
                {
                    if (WindowTabsMod.Debug) CancelDrop($"合併不成立（{Name(_pressId)} → {Name(idT)}）");
                    return;
                }
                merged = g;
                RenumberMerged(g, arrivals, (_pressId, item), (idT, itemT));
                if (wasActive)
                {
                    GameWindows.Place(srcWin, tPos);
                    srcWin.ToFront(false);
                }
                else GameWindows.Open(item, tPos, true);
                GameWindows.Close(t.Window);
                foreach (var c in sources) ShowSource(r, c, items);
                WindowTabsMod.DebugLog($"移分頁：{Name(_pressId)} 移到 {Name(idT)} 那組 → {Describe(g)}");
            }
            else
            {
                var dropPos = DropPosition(srcWin, mouse);
                var c = r.Detach(_pressId, AliveOrNull(_pressId)); // 拆出來的分頁，編號資料跟著拿掉
                if (c == null) { CancelDrop("拖出來時它已經不在組裡"); return; }
                if (wasActive)
                {
                    GameWindows.Place(srcWin, dropPos);
                    srcWin.ToFront(false);
                }
                else GameWindows.Open(item, dropPos, true);
                ShowSource(r, c, items);
                WindowTabsMod.DebugLog($"拖出分頁：{Name(_pressId)} → ({dropPos.x:0},{dropPos.y:0})");
            }
            // 新加入的分頁要有名稱（目標的編號可能剛發，前面重抓的清單裡還沒有）；移過去的在那組算新來的，照它分配編號
            Items(true, merged, arrivals);
            Persist(r);
        }

        /// <summary>
        /// 合併後拖過來的要擺在哪裡：目標那組存的位置；目標還沒有組、或那組在店裡的只剩目標自己（TabRecord.StartsNewGroup，2.8.1 起：Merge 會開新的組）時用目標視窗現在的位置。只剩一頁時 Reconcile 不跟著玩家拖它改那組的位置，
        /// 存的是之前的，用它的話拖過來的會跳到舊的地方。alive 要和給 Merge 的一樣。
        /// </summary>
        static Vector2 TargetPosition(TabGroup gT, PixelWindow target, Func<int, bool> alive) =>
            gT != null && !TabRecord.StartsNewGroup(gT, alive) ? new Vector2(gT.X, gT.Y) : GameWindows.Position(target);

        /// <summary>
        /// 合併成功後馬上（開關視窗之前）照「新來的」分配那組的編號。之後的 Items(true, …) 重抓會再分配一次，
        /// 但重抓失敗（FindAllItem 出錯）或開關視窗丟例外時走不到那裡，下次一般的重抓用「沒有新來的」分配，結果會反過來
        /// （新來的留著舊號、原本沒號的拿到後面的號）。名字用 _names（合併前重抓過，組裡的都有），新來的與還沒有組的目標
        /// 不在裡面就現在取；取不到的照 Rules.Number 當作不知道。合併改了資料，也先標成要寫檔（之後出例外也會寫）。
        /// </summary>
        static void RenumberMerged(TabGroup g, ICollection<int> arrivals, params (int id, GameItem item)[] named)
        {
            _dirty = true;
            foreach (var (id, item) in named)
            {
                if (id == 0 || item == null || _names.ContainsKey(id)) continue;
                var n = TryName(item);
                if (n != null) _names[id] = n;
            }
            g.Renumber(KnownName, arrivals);
        }

        /// <summary>除錯 log：放開分頁但什麼都沒做（原因）。原因裡要叫遊戲方法的，呼叫者先看 WindowTabsMod.Debug 再組字串。</summary>
        static void CancelDrop(string why)
        {
            if (WindowTabsMod.Debug) WindowTabsMod.DebugLog($"放開分頁：取消（{why}）");
        }

        /// <summary>
        /// 分頁被拿走的那組：拿走的是目前那頁時，在原本的位置打開接下來的那頁（解散時是剩下的那個）。
        /// 接下來那頁打不開（上鎖的容器；Take 只看活著沒有）時照 SourceChange.OpenOrder（離它近的優先、先右後左）
        /// 試其他留下來、店裡找得到的組員，第一個開得起來的就停，那組的目前那頁改成它（切頁本來就跳過打不開的）。
        /// 不然原本那組整個從畫面消失。全都開不了才只寫除錯 log。呼叫的人接著 Persist，改的目前那頁會寫進去。
        /// </summary>
        static void ShowSource(TabRecord r, SourceChange c, Dictionary<int, GameItem> items)
        {
            if (!c.ActiveMoved || !c.NewActive.HasValue) return;
            int first = c.NewActive.Value;
            var pos = new Vector2(c.X, c.Y);
            foreach (var id in c.OpenOrder())
            {
                if (!items.TryGetValue(id, out var item) || !GameWindows.Open(item, pos, false)) continue;
                if (id != first)
                {
                    var g = r.Find(id);
                    if (g != null && g.Active != id) { g.Active = id; _dirty = true; }
                    WindowTabsMod.DebugLog($"原本那組接下來的 {Name(first)} 打不開，改開 {Name(id)}");
                }
                return;
            }
            WindowTabsMod.DebugLog($"原本那組接下來的 {Name(first)} 打不開（其他留下來的也都打不開）");
        }

        /// <summary>
        /// 拖出來的分頁放在哪裡：讓視窗的左上角落在滑鼠的位置（影子在那裡），往左上偏一點讓滑鼠落在標題列上。
        /// 用原本那組的視窗換算座標（同一個父物件）。
        /// </summary>
        static Vector2 DropPosition(PixelWindow reference, Vector2 mouse)
        {
            var pos = GameWindows.Position(reference);
            try
            {
                var rt = reference.rectTransform;
                var parentT = rt.parent;
                var parent = parentT != null ? parentT.GetComponent<RectTransform>() : null;
                if (parent == null) return pos;
                var cam = TabStrip.CameraOf(rt);
                var corners = GameWindows.Corners;
                rt.GetWorldCorners(corners);
                var topLeft = RectTransformUtility.WorldToScreenPoint(cam, corners[1]);
                var target = mouse + new Vector2(-24f, 12f);
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, topLeft, cam, out var a)) return pos;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, target, cam, out var b)) return pos;
                return pos + (b - a);
            }
            catch (Exception e)
            {
                LogOnce("算拖出來的位置", e);
                return pos;
            }
        }

        // ---------------- 3. 畫分頁條 ----------------

        /// <summary>
        /// 每組上一次算好的分頁名稱（2.8.1 起，Rules.LabelMemo）：名字和編號都沒變的幀沿用同一份清單，
        /// 不每幀新組「名稱 2」這些字串。鍵是組（TabGroup 沒覆寫 Equals，比參考）。這一幀沒算名稱的組（沒開著、不在了）
        /// 在 UpdateStrips 最後拿掉；換一場遊戲（Record 讀了新的一份、OnGameLoaded）、離開店鋪畫面（Reset）整個清掉。
        /// </summary>
        static readonly Dictionary<TabGroup, Rules.LabelMemo> _labelMemos = new Dictionary<TabGroup, Rules.LabelMemo>();
        /// <summary>
        /// UpdateStrips 每幀重用的暫存（2.8.1 起）：一組的名字與編號、這一幀算過名稱的組、要拿掉的組、這一幀畫了分頁條的視窗、
        /// 要收掉的分頁條。每次用之前先清，不每幀新配。
        /// </summary>
        static readonly List<string> _stripNames = new List<string>();
        static readonly List<int> _stripNumbers = new List<int>();
        static readonly HashSet<TabGroup> _labelsUsed = new HashSet<TabGroup>();
        static readonly List<TabGroup> _labelsStale = new List<TabGroup>();
        static readonly HashSet<PixelWindow> _shownStrips = new HashSet<PixelWindow>();
        static readonly List<PixelWindow> _deadStrips = new List<PixelWindow>();

        static void UpdateStrips(TabRecord r, Dictionary<int, PixelWindow> byId, Dictionary<int, GameItem> items)
        {
            var shown = _shownStrips;
            shown.Clear();
            _labelsUsed.Clear();
            bool left = SideSetting(); // 分頁條放左邊（2.8.0 起）：每幀讀，按套用就生效、開著的分頁條當場換邊
            float leftMax = LeftWidthSetting(); // 放左邊時一欄最寬（2.8.0 起）：同樣每幀讀，放上面時分頁條不看它
            foreach (var g in r.Groups)
            {
                // 第一個開著的組員（和 FirstOrDefault 一樣，沒有是 0）；用迴圈不用 LINQ，每幀不配委派
                int visibleId = 0;
                foreach (var id in g.Members)
                    if (byId.ContainsKey(id)) { visibleId = id; break; }
                if (visibleId == 0 || !byId.TryGetValue(visibleId, out var w)) continue;
                var spec = new StripSpec();
                foreach (var id in g.Members)
                    // 找不到的物品（賣掉、丟掉、帶出門）不顯示；資料留著，帶回來又會出現
                    if (id == visibleId || (items != null && items.ContainsKey(id))) spec.Ids.Add(id);
                spec.Labels = GroupLabels(g, spec.Ids, visibleId, w);
                spec.Active = spec.Ids.IndexOf(visibleId);
                // 鎖住時分頁條的第一格多一個鏈條小分頁。在店裡的只剩一頁、畫出來是因為別的拖到它上面（預告）時不畫鏈條：
                // 放開後開的是新的、沒鎖的組（TabRecord.StartsNewGroup，2.8.1 起）。兩頁以上在店裡時它不成立，照存的旗標
                spec.Locked = g.Locked && !TabRecord.StartsNewGroup(g, AliveFor(items, visibleId));
                spec.Left = left;
                spec.LeftMaxWidth = leftMax;
                ApplyDragState(spec, w);
                if (spec.Ids.Count < 2 && spec.PreviewAt < 0) continue; // 只剩一頁：不畫
                ShowStrip(r, g, w, spec);
                shown.Add(w);
            }
            // 拖到還沒有組的獨立視窗上：畫一條只有它自己＋預告分頁的分頁條
            if (_target != null && !_target.Own && !shown.Contains(_target.Window) && _target.Window.IsVisible())
            {
                var w = _target.Window;
                var spec = new StripSpec();
                var item = GameWindows.OwnerItem(w);
                spec.Ids.Add(item != null ? item.uniqueId : 0);
                spec.Labels.Add(item != null ? SafeName(item) : GameWindows.Title(w));
                spec.Active = 0;
                spec.Left = left;
                spec.LeftMaxWidth = leftMax;
                ApplyDragState(spec, w);
                ShowStrip(r, null, w, spec);
                shown.Add(w);
            }
            // 收掉不在的分頁條：先記下來、走完再拿掉（不每幀複製一份 _strips）。先清一次：上一幀收到一半丟例外時留下的不重複算
            _deadStrips.Clear();
            foreach (var kv in _strips)
            {
                if (!kv.Value.Alive) { _deadStrips.Add(kv.Key); continue; }
                if (!shown.Contains(kv.Key)) kv.Value.Hide();
            }
            if (_deadStrips.Count > 0)
            {
                foreach (var w in _deadStrips)
                    if (_strips.TryGetValue(w, out var dead)) { dead.Destroy(); _strips.Remove(w); }
                _deadStrips.Clear();
            }
            // 這一幀沒算名稱的組：拿掉它沿用的名稱（重新打開時重算一次就好）
            if (_labelMemos.Count > _labelsUsed.Count)
            {
                foreach (var g in _labelMemos.Keys)
                    if (!_labelsUsed.Contains(g)) _labelsStale.Add(g);
                foreach (var g in _labelsStale) _labelMemos.Remove(g);
                _labelsStale.Clear();
            }
        }

        /// <summary>
        /// 一組分頁條上的名稱（ids 是這一幀要畫的分頁）：名字用 Items 重抓時取的，還不知道的目前開著那頁用視窗標題；
        /// 編號照這組存的（Items 重抓名稱時分配），存的編號是在別的名字下拿到的（剛改名、還沒重抓）就先不顯示。
        /// 名字與編號都和上一幀一樣時沿用上次的清單（_labelMemos，2.8.1 起）；回傳的清單不能就地改。
        /// </summary>
        static List<string> GroupLabels(TabGroup g, List<int> ids, int visibleId, PixelWindow w)
        {
            _stripNames.Clear();
            _stripNumbers.Clear();
            foreach (var id in ids)
            {
                var name = _names.TryGetValue(id, out var n) ? n : id == visibleId ? GameWindows.Title(w) : null;
                _stripNames.Add(name);
                _stripNumbers.Add(g.NumberOf(id, name));
            }
            if (!_labelMemos.TryGetValue(g, out var memo)) _labelMemos[g] = memo = new Rules.LabelMemo();
            _labelsUsed.Add(g);
            return memo.Get(_stripNames, _stripNumbers);
        }

        /// <summary>
        /// 畫鏈條時算「在店裡」的組員（給 TabRecord.StartsNewGroup）：開著的那頁或店裡找得到的；items 是 null 時也回傳 null（照 StartsNewGroup 的意思）。
        /// 拆成函式：寫在 UpdateStrips 的迴圈裡時，lambda 抓住的變數讓每組每幀都配一個物件（就算沒鎖住、用不到）；這樣只有鎖住的組才配。
        /// </summary>
        static Func<int, bool> AliveFor(Dictionary<int, GameItem> items, int visibleId) =>
            items == null ? null : (Func<int, bool>)(id => id == visibleId || items.ContainsKey(id));

        /// <summary>
        /// 拖曳中的畫法：
        /// - 別的分頁條是目標：插入位置畫虛線的預告分頁。
        /// - 在自己的分頁條裡重排（像瀏覽器）：原位不留，被拖的那頁（變淡的樣式）直接畫在要放的位置、其他分頁讓開，
        ///   不畫預告分頁（不然原位一個變淡的、插入位置又一個虛線的，拖到原位附近變成兩個自己）。畫出來的順序＝放開後 Reorder 的順序。
        /// - 滑鼠離開自己的分頁條：自己的分頁條照原本的樣子，原位留一個變淡的。
        /// </summary>
        static void ApplyDragState(StripSpec spec, PixelWindow w)
        {
            bool own = _target != null && _target.Own;
            if (_target != null && !own && ReferenceEquals(_target.Window, w))
            {
                spec.PreviewAt = Math.Max(0, Math.Min(_target.At, spec.Ids.Count));
                spec.PreviewLabel = _previewLabel ?? _dragLabel;
            }
            if (_mode == Mode.DragTab && _pressStrip != null && ReferenceEquals(_pressStrip.Window, w))
            {
                int from = spec.Ids.IndexOf(_pressId);
                if (own && from >= 0 && ReferenceEquals(_target.Window, w))
                {
                    int activeId = spec.Active >= 0 && spec.Active < spec.Ids.Count ? spec.Ids[spec.Active] : 0;
                    int to = Math.Max(0, Math.Min(_target.At, spec.Ids.Count - 1));
                    spec.Ids = Rules.MoveTo(spec.Ids, from, to);
                    spec.Labels = Rules.MoveTo(spec.Labels, from, to);
                    if (activeId != 0) spec.Active = spec.Ids.IndexOf(activeId); // 被拖的是目前那頁也跟著（移到上排就不接標題列）
                    spec.LiftedFrom = from;
                    spec.Dim = to;
                }
                else spec.Dim = from;
            }
            if (_hoverId != 0) spec.Hover = spec.Ids.IndexOf(_hoverId);
            // 停留切頁時目前那頁不標亮（切過去也不會怎樣）。直接放進分頁時目前那頁也收，能放就照樣標亮（拖一組時沒有提示框，不亮就看不出放開會放進去）；_hoverId 等於放進目標只會在直接放進分頁時（HoverForDrop），
            // 開關關著時每幀 ClearDrop 把目標清成 0。分頁條畫成目前那頁的形狀、標亮的顏色（TabStrip.Style 的 lit）
            if (spec.Hover == spec.Active && _hoverId != _dropTargetId) spec.Hover = -1;
        }

        static void ShowStrip(TabRecord r, TabGroup g, PixelWindow w, StripSpec spec)
        {
            try
            {
                // 建分頁條也放在 try 裡：丟例外時不要一路丟到 Tick 的 catch（每幀中斷畫分頁條、不更新上一幀開著的、不寫檔）
                if (!_strips.TryGetValue(w, out var strip) || !strip.Alive)
                {
                    strip = TabStrip.Create(w);
                    if (strip == null) return;
                    _strips[w] = strip;
                    if (WindowTabsMod.Debug) WindowTabsMod.DebugLog($"建分頁條：{TabStrip.Describe(w)}");
                }
                strip.Show(spec);
                // 分頁條跑出畫面頂端時把視窗往下推（Claude 決定的細節）；放左邊時跑出畫面左邊就往右推（2.8.0 起）。
                // 拖曳中不推：會把目標推離滑鼠
                if (_mode != Mode.Idle || spec.PreviewAt >= 0 || g == null) return;
                // 推不動（遊戲的 FixBounds 夾回原位）而且之後視窗位置、分頁條大小都沒變：不再每幀 Place（審查後加，TabStrip.PushBlocked）
                if (strip.PushBlocked(GameWindows.Position(w))) return;
                bool stuck = false;
                float over = strip.OverflowTop();
                if (over > 0.5f)
                {
                    var p = GameWindows.Position(w);
                    GameWindows.Place(w, new Vector2(p.x, p.y - over));
                    var q = GameWindows.Position(w);
                    if (Math.Abs(q.y - p.y) < 0.5f) stuck = true; // 沒真的動：不記 log、不改這組的位置
                    else
                    {
                        SetGroupPos(g, q);
                        WindowTabsMod.DebugLog($"分頁條跑出畫面頂端，視窗往下推 {p.y - q.y:0.#}");
                    }
                }
                float overLeft = strip.OverflowLeft();
                if (overLeft > 0.5f)
                {
                    var p = GameWindows.Position(w);
                    GameWindows.Place(w, new Vector2(p.x + overLeft, p.y));
                    var q = GameWindows.Position(w);
                    if (Math.Abs(q.x - p.x) < 0.5f) stuck = true;
                    else
                    {
                        SetGroupPos(g, q);
                        WindowTabsMod.DebugLog($"分頁條跑出畫面左邊，視窗往右推 {q.x - p.x:0.#}");
                    }
                }
                if (stuck)
                {
                    strip.MarkPushBlocked(GameWindows.Position(w));
                    WindowTabsMod.DebugLog("分頁條跑出畫面，但視窗推不動（視窗加分頁條比畫面還大），等視窗位置或分頁條大小變了再試");
                }
            }
            catch (Exception e) { LogOnce("畫分頁條", e); }
        }

        /// <summary>上一次讀到的分頁條位置（除錯 log 只在換了的時候記；null＝還沒讀過）。</summary>
        static bool? _sideRead;

        /// <summary>
        /// 分頁條放左邊（2.8.0 起，設定「分頁條位置」）：每幀讀，出錯時當作放上面、LogOnce（不讓例外中斷畫分頁條）。
        /// 換了邊記一行除錯 log（第一次讀不記：Init 與進店鋪畫面的 log 已經寫了設定）。
        /// </summary>
        static bool SideSetting()
        {
            bool left;
            try { left = Settings.StripOnLeft; }
            catch (Exception e)
            {
                LogOnce("讀分頁條位置的設定", e);
                left = false;
            }
            if (_sideRead.HasValue && _sideRead.Value != left) WindowTabsMod.DebugLog($"設定換了：分頁條改放{(left ? "左邊" : "上面")}");
            _sideRead = left;
            return left;
        }

        /// <summary>上一次讀到的左側分頁最寬（除錯 log 只在換了的時候記；null＝還沒讀過）。</summary>
        static int? _leftWidthRead;

        /// <summary>
        /// 放左邊時一欄最寬（2.8.0 起，設定「左側分頁最寬」）：每幀讀，出錯時用預設、LogOnce（不讓例外中斷畫分頁條）。
        /// 值換了記一行除錯 log（第一次讀不記：Init 與進店鋪畫面的 log 已經寫了設定）。
        /// </summary>
        static float LeftWidthSetting()
        {
            int width;
            try { width = Settings.LeftTabMaxWidth; }
            catch (Exception e)
            {
                LogOnce("讀左側分頁最寬的設定", e);
                width = Rules.LeftWidthDefault;
            }
            if (_leftWidthRead.HasValue && _leftWidthRead.Value != width) WindowTabsMod.DebugLog($"設定換了：左側分頁最寬 {_leftWidthRead.Value} → {width}");
            _leftWidthRead = width;
            return width;
        }

        /// <summary>同一種錯誤只記一次（每幀都會跑，出錯時不要洗版），不同種的各記一次。DragFade 也用（2.7.0 起）。</summary>
        internal static void LogOnce(string what, Exception e)
        {
            if (!_errorsLogged.Add(what)) return;
            WindowTabsMod.Log.Error($"{what}出錯（之後同類錯誤不再記）：{e}");
        }
    }
}
