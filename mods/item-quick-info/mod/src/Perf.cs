using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Unity.Profiling;
using UnityEngine;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 效能量測：只在除錯模式，mod 資料夾有 debug 或 perf 標記時才量。
    /// 以期間為單位：「顯示中」（完整資訊開始顯示到結束）、「沒顯示」（完整資訊結束到下次開始），只在期間的邊界寫 Player.log，不每幀寫。
    /// 這裡的「顯示」一律指按鍵的完整資訊：總是顯示名稱開著、狀態圖示 Always 時，常駐的名稱與圖示不算顯示中，算在「沒顯示」的期間裡：
    /// 常駐的重算（IdleRecomputeDone，和完整資訊一樣分四段）與擺位置另外量，寫在「沒按」那一行。
    /// 兩條路的重算都記這一輪有沒有重建全店快照（StoreSnapshot：全店清單、今晚會跑的機器、今晚的充電表、全店機器的狀態、箱子）、五個部分各花多久，
    /// 決定 410、411 起另外記箱子更新與「先在前一幀重建」（PrebuildDone）。
    /// perf 標記開著時輪對照組（PerfCycle）：每放開一次換一組（常駐 正常／不畫／不算 × 藏法 正常／照樣檢查／停用，九組一循環），
    /// 下一次按下的藏法在放開時就決定，放開時與之後常駐那段藏框用它的藏法（Hide）。決定 405 的「舊的找法」「兩個都舊」量完拿掉了。
    /// perf 標記時另外記我們的遮罩每幀的檢查時間（LabelClipMask 加進來、BeginTick 取走）、儲存區視窗在不在浮動畫布。
    /// 配置分段：第一次量的時候自測 GC.GetAllocatedBytesForCurrentThread 能不能用，能用就記每次重算、重建、箱子更新與按下那一幀的配置。
    /// 每次放開鍵時另外核對資料端的找法和舊的找法找到的一樣（CheckDataFind；debug 或 perf），和全店資料重新算一份、和現在的全店快照比（CheckStore）。
    /// perf 標記時另外量按下那一幀畫標籤的細項（StartPutDetail、PutDetail）；只有 debug 時不做，「按下」那一行和以前逐字相同。
    /// 沒有標記時 On 是 false：Runner、LabelRenderer、LabelClipMask 每個量測點只多一個 bool 判斷，這裡什麼都不做、不配置。
    /// 玩家的版本要和沒有量測時完全一樣，連萬一型別載入出錯都不能有影響：所以靜態欄位一律沒有初始值（沒有靜態建構式），
    /// 物件與陣列都在 Init（第一次要量）才建；ProfilerRecorder 放在另一個類別 PerfRecorders，這裡的欄位不含 Unity.Profiling 的型別。
    /// 統計與 log 的格式在 PerfStats.cs（不碰 Unity、離線測試）；這裡只取時間戳、幀長、GC，接到期間的開始與結束。
    /// </summary>
    static class Perf
    {
        /// <summary>每段期間最多存幾幀的耗時（算 95% 用）：10 秒 3000 FPS 也放得下；超過時平均與最慢照算，95% 註明只算前面幾幀。</summary>
        const int Capacity = 32768;
        /// <summary>「沒顯示」不到這麼多幀的不寫（剛換場景、按著時被擋一下又回來）。</summary>
        const int MinIdleFrames = 10;
        /// <summary>儲存區視窗在不在浮動畫布多久取一次樣（秒）：每幀取的話會算進「mod 每幀」。</summary>
        const float WindowSampleInterval = 0.25f;

        /// <summary>要量（debug 或 perf 標記，ItemQuickInfoMod.EnsureDebugFlag 設）。</summary>
        internal static bool On;
        /// <summary>perf 標記：每放開一次換一組對照組。</summary>
        internal static bool Cycling;

        // 以下都在 Init 才建（沒有標記時一直是 null）
        static PerfCycle _cycle;
        static Period _period;
        static PeriodSummary _summary;
        static PressSummary _press;
        static AllocSampler _mono;
        static long[] _counterValues;
        /// <summary>按下那一幀畫標籤的細項（perf 標記時才用），重複用。</summary>
        static PutDetail _putDetail;

        static bool _ready, _showing;
        static float _periodStart;
        static int _gcStart;
        /// <summary>開始顯示那一幀（記「按下」那一行的重算與擺位置）；按下那一幀先重建時，重算的那一幀也算。</summary>
        static bool _startFrame;
        /// <summary>等下一幀拿到開始顯示那一幀的總長。</summary>
        static bool _pressPending;
        /// <summary>按下那一幀只先重建了快照：下一幀先記按下那一幀的總長，再當成重算的那一幀。</summary>
        static bool _deferWait;
        /// <summary>「按下」那一行的數字齊了，等這段「顯示中」結束時和「按住」一起寫（現在寫會把寫 log 的時間與配置算進這一段）。</summary>
        static bool _pressReady;
        /// <summary>配置分段：GC.GetAllocatedBytesForCurrentThread 能用（Init 自測）。</summary>
        static bool _allocWorks;
        /// <summary>這一幀 Runner.Tick 開始時的配置量（按下那一幀的配置用）。</summary>
        static long _tickAlloc;
        /// <summary>下一次取樣儲存區視窗的時間（Time.unscaledTime）。</summary>
        static float _nextWindowSample;

        // 這一幀的數字（BeginTick 取、EndTick 加進期間）。_posMs 沒擺位置時是 NaN，Init 才設（不用初始值，免得有靜態建構式）
        static float _frameMs;
        static double _posMs;
        static long _allocRecorder, _allocMono;
        /// <summary>上一幀畫布更新時我們的遮罩的檢查時間（毫秒；只有 debug 標記時是 NaN、不記）與目標數。</summary>
        static double _maskMs;
        static int _maskTargets;
        static int _nodes, _items, _labels, _names, _iconGroups;

        /// <summary>
        /// 藏法：完整資訊的期間看這次的藏法；沒顯示的期間看**下一次按下**的藏法（Next，放開時就決定）：
        /// 按下那一幀量的是重新顯示上次藏起來的框，所以放開時與之後常駐那段要用那次的藏法藏（Runner 每幀交給 LabelRenderer.SetHideMode）。
        /// 還沒開始量、只有 debug 時一律正常。
        /// </summary>
        internal static HideMode Hide =>
            On && _cycle != null ? (_showing ? _cycle.Current : _cycle.Next) : HideMode.Normal;

        /// <summary>常駐照常重算、讀物品，但不畫名稱與圖示（對照組「不畫」，只在沒顯示的期間）。</summary>
        internal static bool SkipsDraw => On && _cycle != null && !_showing && _cycle.IdleMode == IdleMode.NoDraw;

        /// <summary>常駐不重算、不畫，圖層用這時的藏法藏起來（對照組「不算」，只在沒顯示的期間）。</summary>
        internal static bool SkipsCompute => On && _cycle != null && !_showing && !PerfModes.Computes(_cycle.IdleMode);

        internal static long Now() => Stopwatch.GetTimestamp();

        internal static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

        /// <summary>配置分段能用：PerfStats 寫「分段配置」、Perf 記配置的那幾個地方看它。</summary>
        internal static bool AllocWorks => _allocWorks;

        /// <summary>
        /// 這個執行緒到現在一共配置了幾個位元組：能用（Init 自測過）才讀，不然回 0。只在 Perf.On 時叫（玩家的版本不叫）。
        /// 差才有意義：呼叫端記開始與結束的值相減。
        /// </summary>
        internal static long Alloc() => _allocWorks ? ReadAllocated() : 0;

        /// <summary>
        /// 另外一個方法、不內聯：萬一這個 Mono 沒有 GC.GetAllocatedBytesForCurrentThread，JIT 這裡時丟的例外丟在呼叫端（Init 的自測有 try），
        /// 不會讓 BeginTick 這些方法整個 JIT 失敗。
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static long ReadAllocated() => GC.GetAllocatedBytesForCurrentThread();

        /// <summary>每幀一開始：讀這一幀的幀長（上一幀的長度）、配置量、Unity 計數、上一幀我們的遮罩的檢查時間。回傳時間戳，給 EndTick 算 mod 這一幀花的時間。</summary>
        internal static long BeginTick()
        {
            if (!_ready) Init();
            _frameMs = Time.unscaledDeltaTime * 1000f;
            if (_pressPending)
            {
                if (_deferWait)
                {
                    // 按下那一幀只先重建了：拿到的是按下那一幀的總長；這一幀才重算，也當作開始顯示那一幀記
                    _press.PreFrameMs = _frameMs;
                    _deferWait = false;
                    _startFrame = true;
                }
                else
                {
                    _press.FrameMs = _frameMs;
                    _pressPending = false;
                    _pressReady = true;
                }
            }
            _allocRecorder = PerfRecorders.GcAllocated();
            _allocMono = _mono.Sample(UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong());
            PerfRecorders.ReadCounters(_counterValues);
            // 我們的遮罩：上一幀畫布更新時加起來的，取走、歸零。只有 debug 標記時不記（log 和以前一樣）
            _maskMs = Cycling ? Ms(LabelClipMask.PerfTicks) : double.NaN;
            _maskTargets = LabelClipMask.PerfTargets;
            LabelClipMask.PerfTicks = 0;
            LabelClipMask.PerfTargets = 0;
            if (Cycling && Time.unscaledTime >= _nextWindowSample)
            {
                _nextWindowSample = Time.unscaledTime + WindowSampleInterval;
                TrySampleWindows();
            }
            _tickAlloc = Alloc();
            return Now();
        }

        /// <summary>每幀最後（Runner.Tick 的 finally）：這一幀加進現在的期間；按下那一幀（與先重建後重算的那一幀）記 Runner.Tick 的配置。</summary>
        internal static void EndTick(long tickStart)
        {
            if (!_ready) return;
            if (_startFrame && _allocWorks && Cycling)
            {
                double kb = (Alloc() - _tickAlloc) / 1024.0;
                _press.HasAlloc = true;
                if (_deferWait) _press.PreAllocKb = kb;
                else _press.AllocKb = kb;
            }
            _period.AddFrame(_frameMs, Ms(Now() - tickStart), _posMs, _allocRecorder, _allocMono, _counterValues, _maskMs, _maskTargets);
            _posMs = double.NaN;
            _startFrame = false;
        }

        /// <summary>
        /// 完整資訊開始（Runner.Tick；從不畫或只畫名稱進來都算）：寫剛結束的「沒顯示」，換這次的藏法（放開時決定好的 Next），開始一段「顯示中」。
        /// perf 標記時「沒按」那一行寫剛結束那一段的常駐模式、藏法與第幾組（StopShowing 才換，這時還是那一段的）；只有 debug 時和以前逐字相同。
        /// </summary>
        internal static void StartShowing()
        {
            if (!_ready || _showing) return;
            if (_period.TotalFrames >= MinIdleFrames)
            {
                Summarize();
                ItemQuickInfoMod.Log.Msg(Cycling ? PerfLog.Idle(_summary, _cycle.IdleMode, _cycle.Next, _cycle.Combo) : PerfLog.Idle(_summary));
            }
            var mode = _cycle.Start(Cycling);
            _showing = true;
            _press.Clear(mode);
            _startFrame = true;
            _pressPending = true;
            _deferWait = false;
            _pressReady = false;
            BeginPeriod();
        }

        /// <summary>
        /// 完整資訊結束（Runner.Tick；變成不畫或只畫名稱都算）：寫「按下」與剛結束的「顯示中」，開始一段「沒顯示」。
        /// 下一組（常駐的模式與下一次按下的藏法）在這裡換（perf 標記時每放開一次換一組）。Runner 在藏框（HideAll）之前叫這裡、接著把新的藏法交給
        /// LabelRenderer，所以放開這一幀藏框就用下一次按下的藏法；放開那一幀接著跑的常駐當幀重算也從這一輪起照新的常駐模式。
        /// </summary>
        internal static void StopShowing()
        {
            if (!_ready || !_showing) return;
            Summarize();
            if (_pressReady) ItemQuickInfoMod.Log.Msg(PerfLog.Press(_press));
            ItemQuickInfoMod.Log.Msg(PerfLog.Held(_summary, _cycle.Current));
            CheckDataFind();
            CheckStore();
            _cycle.StartIdle(Cycling);
            _showing = false;
            _pressPending = _pressReady = _deferWait = false;
            BeginPeriod();
        }

        /// <summary>
        /// 資料端找法核對（debug 或 perf 標記）：正式的找法（資料端：視窗、儲存區、物品的父子關係）找一次要畫的物品，同一幀也用舊的找法
        /// （從場景的根物件往下，出錯時的退路）找一次，各自計時、比對，寫一行。決定 399 起取代決定 75 的找節點核對（只有 debug 時以前跑那個，現在跑這個）。
        /// 在 StopShowing 寫完「按住」、開始下一段之前：「按住」的 GC 次數已經取過，下一段的 GC 與記憶體基準在這之後才取，核對的時間與配置不算進任何一段
        /// （放開的那一幀與下一幀本來就不算進每幀的統計）。出錯只記一次，不影響量測。
        /// </summary>
        static void CheckDataFind()
        {
            try { ItemQuickInfoMod.Log.Msg(ItemReader.CheckDataFind()); }
            catch (Exception e) { ItemQuickInfoMod.LogOnce("資料端找法核對", e); }
        }

        /// <summary>
        /// 全店核對（StoreScan.Check）：重新算一份全店資料與全店每台機器的狀態圖示（計時），和現在的全店快照比，寫一行（不碰快照）。
        /// 放在找節點核對之後、開始下一段之前，理由和找節點核對一樣：時間與配置不算進任何一段。出錯只記一次，不影響量測。
        /// </summary>
        static void CheckStore()
        {
            try { ItemQuickInfoMod.Log.Msg(StoreScan.Check()); }
            catch (Exception e) { ItemQuickInfoMod.LogOnce("全店核對", e); }
        }

        /// <summary>換場景（Runner.Reset）：丟掉沒寫完的期間（不寫 log），重新開始一段「沒顯示」，回到第 0 組（都是正常）。</summary>
        internal static void Reset()
        {
            if (!_ready) return;
            _showing = false;
            _startFrame = _pressPending = _pressReady = _deferWait = false;
            _posMs = double.NaN;
            _nodes = _items = _labels = _names = _iconGroups = 0;
            _cycle.Reset();
            BeginPeriod();
        }

        /// <summary>這一幀的 UpdatePositions 花的時間（時間戳的差）。</summary>
        internal static void PositionsDone(long ticks)
        {
            if (!_ready) return;
            _posMs = Ms(ticks);
            if (_startFrame) _press.PosMs = _posMs;
        }

        /// <summary>
        /// 開始顯示那一次重算要記畫標籤的細項：perf 標記、開始顯示的那一幀（先重建時是重算的那一幀）才給（清空的那一份），
        /// 其他時候回 null（LabelRenderer 不記）。週期重算、常駐不記：每 0.25 秒多一堆時間戳沒有用，要看的是按下那一幀。
        /// _putDetail 照理在 Init 就建好；萬一沒有也回 null，不讓 Runner 那一行丟例外（它沒有包 try）。
        /// </summary>
        internal static PutDetail StartPutDetail()
        {
            if (!_ready || !Cycling || !_startFrame || _putDetail == null) return null;
            _putDetail.Clear(Stopwatch.Frequency);
            return _putDetail;
        }

        /// <summary>
        /// 完整資訊的一次重算跑完（時間戳的差）：開始顯示那一次記在「按下」那一行（全店那一塊、畫標籤的細項也記在那裡，不進期間的累計），
        /// 其他的加進這段「顯示中」。數量（節點、物品、標籤）留最後一次的。scan：這一輪當場重建的全店快照（ReadContext.Rebuilt；沒重建是 null）；
        /// boxes：這一輪當場更新了箱子的那份快照（沒更新是 null）；allocBytes：這一輪配置了幾個位元組（Alloc 的差）。
        /// detail：這一輪記的畫標籤細項（StartPutDetail 給的；沒記是 null）。
        /// </summary>
        internal static void RecomputeDone(bool started, long total, long find, long read, long put, long finish, int nodes, int items, int labels, StoreScan scan,
                                           StoreScan boxes, long allocBytes, PutDetail detail)
        {
            if (!_ready) return;
            _nodes = nodes;
            _items = items;
            _labels = labels;
            var st = TimesOf(scan);
            var bt = BoxTimesOf(boxes);
            if (started && _startFrame)
            {
                _press.HasRecompute = true;
                _press.RecMs = Ms(total);
                _press.FindMs = Ms(find);
                _press.ReadMs = Ms(read);
                _press.PutMs = Ms(put);
                _press.FinishMs = Ms(finish);
                _press.HasScan = st.Built;
                _press.ScanMs = st.TotalMs;
                _press.HasBoxUpdate = bt.Done;
                _press.BoxUpdMs = bt.TotalMs;
                _press.Nodes = nodes;
                _press.Items = items;
                _press.Labels = labels;
                _press.Detail = detail;
            }
            else if (_showing) _period.AddRecompute(Ms(total), Ms(find), Ms(read), Ms(put), Ms(finish), st, bt, AllocKb(allocBytes));
        }

        /// <summary>
        /// 常駐（總是顯示名稱、狀態圖示 Always）的一次重算跑完（時間戳的差，四段和完整資訊一樣）：加進這段「沒顯示」。
        /// 放開鍵的那一幀先 StopShowing 才重算常駐，所以那一次落在新的沒顯示（是轉換那次，不加進累計，見下面的 transition）；
        /// 完整資訊的期間不會跑常駐的重算（照樣擋著，免得混進「按住」）。
        /// 數量（節點、物品、名稱、圖示組）留最後一次的。
        /// transition：轉換那一幀的當幀重算（放開鍵回到常駐、從不畫進到常駐）。它要換框的內容、位置與 pivot、藏掉沒用到的框，比平常的重算重，
        /// 進了累計會拉高常駐重算的平均與最慢：數量照樣更新，重算、四段、全店、原因次數都不加
        /// （這一輪重建了快照也不算進全店的次數）。scan、boxes、allocBytes 同 RecomputeDone。
        /// </summary>
        internal static void IdleRecomputeDone(bool transition, long total, long find, long read, long put, long finish, int nodes, int items, int names, int iconGroups,
                                               StoreScan scan, StoreScan boxes, long allocBytes)
        {
            if (!_ready) return;
            if (_showing) return;
            _nodes = nodes;
            _items = items;
            _names = names;
            _iconGroups = iconGroups;
            if (transition) return;
            _period.AddRecompute(Ms(total), Ms(find), Ms(read), Ms(put), Ms(finish), TimesOf(scan), BoxTimesOf(boxes), AllocKb(allocBytes));
        }

        /// <summary>
        /// 要重算的那一幀之前先單獨做了重建或箱子更新（Runner.Prepare）：按下的那一幀（press，開始顯示那一幀）記在「按下」那一行，
        /// 這段「顯示中」再多跳一幀不算（重算那一幀的尖峰在「按下」那一行），下一幀當成重算的那一幀；其他的（常駐、按住時的週期重算）加進這一段。
        /// kind 是先做了什麼，scan 是那份快照（重建的那份、或更新了箱子的那份）。
        /// </summary>
        internal static void PrebuildDone(bool press, PrepareKind kind, StoreScan scan)
        {
            if (!_ready || kind == PrepareKind.None || scan == null) return;
            var st = kind == PrepareKind.Rebuilt ? TimesOf(scan) : default;
            var bt = kind == PrepareKind.Boxes ? BoxTimesOf(scan) : default;
            if (press && _startFrame && _showing)
            {
                _press.Deferred = true;
                _press.PreScan = st;
                _press.PreBox = bt;
                _deferWait = true;
                _period.SkipOneMore();
                return;
            }
            if (st.Built) _period.AddPrebuild(st);
            if (bt.Done) _period.AddPreBoxUpdate(bt);
        }

        /// <summary>配置的位元組換成 KB；分段配置不能用時是 NaN（不記）。</summary>
        static double AllocKb(long bytes) => _allocWorks ? bytes / 1024.0 : double.NaN;

        /// <summary>重建全店快照的時間換成毫秒（這一輪沒重建是 Built false 的空值）。</summary>
        static ScanTimes TimesOf(StoreScan s)
        {
            if (s == null) return default;
            return new ScanTimes
            {
                Built = true,
                ListMs = Ms(s.ListTicks),
                RunsMs = Ms(s.RunsTicks),
                ChargesMs = Ms(s.ChargesTicks),
                StatusMs = Ms(s.StatusTicks),
                BoxMs = Ms(s.BoxTicks),
                Reason = s.Reason,
                HasAlloc = _allocWorks,
                AllocKb = s.AllocBytes / 1024.0,
            };
        }

        /// <summary>箱子更新的時間換成毫秒（沒更新是 Done false 的空值）。</summary>
        static BoxUpdateTimes BoxTimesOf(StoreScan s)
        {
            if (s == null) return default;
            return new BoxUpdateTimes
            {
                Done = true,
                StatusMs = Ms(s.UpStatusTicks),
                BoxMs = Ms(s.UpBoxTicks),
                HasAlloc = _allocWorks,
                AllocKb = s.UpAllocBytes / 1024.0,
            };
        }

        /// <summary>
        /// 取樣儲存區視窗：WindowsHandler 的 visibleWindows 裡可移動的視窗，和其中在浮動畫布（UIFamilyLayer.RaisedCanvas 底下的 FloatingWindowRoot）
        /// 底下的有幾個（UIFamilyLayer.BringWindowsToFront 把開著的可移動視窗搬到那裡，BringPanelsToFront 搬回原本的畫布；Rev13 也有）。
        /// 出錯只記一次；JIT 失敗（遊戲改版拿掉了用到的成員）也在這裡接住。
        /// </summary>
        static void TrySampleWindows()
        {
            try { SampleWindows(); }
            catch (Exception e) { ItemQuickInfoMod.LogOnce("效能量測：儲存區視窗", e); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void SampleWindows()
        {
            int floating = 0, movable = 0;
            var raised = UIFamilyLayer.RaisedCanvas;
            Transform raisedRoot = raised != null ? raised.transform : null;
            var handler = WindowsHandler.current;
            if (handler != null && handler.visibleWindows != null)
                foreach (var w in handler.visibleWindows)
                {
                    if (w == null || !w.canMove) continue;
                    var h = w.handler;
                    if (h == null) continue;
                    movable++;
                    var parent = h.transform.parent;
                    if (raisedRoot != null && parent != null && parent.parent == raisedRoot) floating++;
                }
            _period.Windows.Add(floating, movable);
        }

        /// <summary>遊戲結束（ItemQuickInfoMod.OnDisable）：停掉 ProfilerRecorder。沒在量時（玩家的版本）直接回來。</summary>
        internal static void Dispose()
        {
            if (!_ready) return;
            DisposeRecorders();
            _ready = false;
        }

        /// <summary>另外一個方法、不內聯：玩家的版本 JIT Dispose 時不會碰到 PerfRecorders（它的欄位是 Unity.Profiling 的型別）。</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void DisposeRecorders() => PerfRecorders.Dispose();

        /// <summary>
        /// 配置分段能不能用：配置一個已知大小的陣列，看 GC.GetAllocatedBytesForCurrentThread 的差夠不夠大
        /// （Mono 的 Boehm GC 可能一律回 0；這個 Mono 沒有這個方法時丟例外）。
        /// </summary>
        static bool TestAlloc()
        {
            try
            {
                long a = ReadAllocated();
                var probe = new byte[64 * 1024];
                long b = ReadAllocated();
                GC.KeepAlive(probe);
                return b - a >= probe.Length;
            }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// 第一次要量時：建輪替、統計用的物件與陣列，試 Unity 內建的計數（PerfRecorders）與配置分段（TestAlloc），寫一行哪些讀得到。
        /// </summary>
        static void Init()
        {
            _ready = true;
            _cycle = new PerfCycle();
            _period = new Period(Capacity);
            _summary = new PeriodSummary();
            _press = new PressSummary();
            _mono = new AllocSampler();
            _counterValues = new long[Period.CounterCount];
            _putDetail = new PutDetail();
            _posMs = double.NaN;
            _maskMs = double.NaN;
            _allocWorks = TestAlloc();

            var ok = new List<string>();
            var no = new List<string>();
            PerfRecorders.Start(ok, no);
            ItemQuickInfoMod.Log.Msg($"效能｜開始量測（{(Cycling ? "每放開一次換一組對照組：常駐 正常 → 不畫 → 不算，每三組換一種藏法 正常 → 照樣檢查 → 停用，九組一循環；讀檔後第一段是第 1 組（正常＋正常）；放開後藏框用下一次按下的藏法" : "模式一律正常")}）；" +
                $"配置分段（GC.GetAllocatedBytesForCurrentThread）：{(_allocWorks ? "能用" : "不能用（一律回 0 或沒有這個方法），照舊只看 GC 次數與 Mono 堆積取樣")}；" +
                $"Unity 計數讀得到：{(ok.Count > 0 ? string.Join("、", ok) : "沒有")}；讀不到：{(no.Count > 0 ? string.Join("、", no) : "沒有")}" +
                "（GC 配置讀不到或一直是 0 時改用 Mono 堆積取樣，可能少算很多，比較時看 GC 次數；計數一直是 0 的不寫）");
            BeginPeriod();
        }

        /// <summary>開始一段新的期間。在寫完上一段的 log 之後才取 GC 與記憶體的基準，免得把寫 log 的配置算進這一段；儲存區視窗先取一次樣。</summary>
        static void BeginPeriod()
        {
            _period.Clear();
            _periodStart = Time.unscaledTime;
            _gcStart = GC.CollectionCount(0);
            _mono.Rebase(UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong());
            if (Cycling)
            {
                _nextWindowSample = Time.unscaledTime + WindowSampleInterval;
                TrySampleWindows();
            }
        }

        static void Summarize()
        {
            _period.Summarize(_summary, Time.unscaledTime - _periodStart, GC.CollectionCount(0) - _gcStart, PerfRecorders.GcAllocWorks);
            _summary.AllocSplit = _allocWorks && Cycling; // 只有 debug 標記時那幾行和以前一樣
            _summary.Nodes = _nodes;
            _summary.Items = _items;
            _summary.Labels = _labels;
            _summary.Names = _names;
            _summary.IconGroups = _iconGroups;
        }
    }

    /// <summary>
    /// Unity 內建的計數（ProfilerRecorder；正式版不是開發版建置，可能都讀不到）。只有 Perf 在量的時候才碰這個類別：
    /// ProfilerRecorder 的欄位放這裡、不放 Perf，玩家的版本 JIT Runner.Tick、讀 Perf.On 時都不會載入 Unity.Profiling 的型別。
    /// 陣列也在 Start 才建（沒有靜態初始值）。
    /// </summary>
    static class PerfRecorders
    {
        static ProfilerRecorder _gcAlloc;
        static ProfilerRecorder[] _counters;
        static bool _gcAllocValid;
        static bool[] _counterValid;

        /// <summary>ProfilerRecorder 的配置量讀到過大於 0 的值（Valid 但一直是 0 的不算讀得到，改用 Mono 取樣）。</summary>
        internal static bool GcAllocWorks;

        /// <summary>試每個計數（StartNew 丟例外、或不 Valid 的當作讀不到），讀得到、讀不到的名稱分別加進 ok、no。</summary>
        internal static void Start(List<string> ok, List<string> no)
        {
            _counters = new ProfilerRecorder[Period.CounterCount];
            _counterValid = new bool[Period.CounterCount];
            _gcAllocValid = TryStart(ProfilerCategory.Memory, "GC Allocated In Frame", out _gcAlloc);
            _counterValid[(int)PerfCounter.MainThread] = TryStart(ProfilerCategory.Internal, "Main Thread", out _counters[(int)PerfCounter.MainThread]);
            _counterValid[(int)PerfCounter.DrawCalls] = TryStart(ProfilerCategory.Render, "Draw Calls Count", out _counters[(int)PerfCounter.DrawCalls]);
            _counterValid[(int)PerfCounter.Batches] = TryStart(ProfilerCategory.Render, "Batches Count", out _counters[(int)PerfCounter.Batches]);
            _counterValid[(int)PerfCounter.SetPassCalls] = TryStart(ProfilerCategory.Render, "SetPass Calls Count", out _counters[(int)PerfCounter.SetPassCalls]);

            (_gcAllocValid ? ok : no).Add("GC 配置");
            for (int i = 0; i < _counters.Length; i++)
                (_counterValid[i] ? ok : no).Add(PerfLog.CounterName((PerfCounter)i));
        }

        /// <summary>這一幀的 GC 配置量（位元組）；讀不到是 0。</summary>
        internal static long GcAllocated()
        {
            if (!_gcAllocValid) return 0;
            long v = _gcAlloc.LastValue;
            if (v > 0) GcAllocWorks = true;
            return v;
        }

        /// <summary>每個計數這一幀的值，讀不到的填 -1。</summary>
        internal static void ReadCounters(long[] values)
        {
            for (int i = 0; i < values.Length; i++)
                values[i] = _counterValid != null && i < _counterValid.Length && _counterValid[i] ? _counters[i].LastValue : -1;
        }

        internal static void Dispose()
        {
            if (_gcAllocValid) DisposeRecorder(ref _gcAlloc);
            _gcAllocValid = false;
            if (_counterValid == null) return;
            for (int i = 0; i < _counters.Length; i++)
                if (_counterValid[i]) DisposeRecorder(ref _counters[i]);
            Array.Clear(_counterValid, 0, _counterValid.Length);
        }

        static void DisposeRecorder(ref ProfilerRecorder r)
        {
            try { r.Dispose(); }
            catch (Exception) { /* 遊戲結束時，停不掉也沒關係 */ }
        }

        static bool TryStart(ProfilerCategory category, string name, out ProfilerRecorder recorder)
        {
            recorder = default;
            try
            {
                recorder = ProfilerRecorder.StartNew(category, name);
                if (recorder.Valid) return true;
                recorder.Dispose();
            }
            catch (Exception) { /* 正式版不是開發版建置，讀不到就不記 */ }
            recorder = default;
            return false;
        }
    }
}
