using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 藏法（量測版的對照組）：完整資訊放開以後框與圖層怎麼藏。玩家的版本一律是 Normal。
    /// 量測版和常駐的模式一起輪（PerfCycle：每放開一次換一組，連續三組同一種藏法）。
    /// </summary>
    enum HideMode
    {
        /// <summary>和平常一樣：透明度藏，圖層藏著時我們的遮罩跳過每幀的裁切檢查、常駐時藏著的框拿出遮罩的名單。</summary>
        Normal,
        /// <summary>透明度藏，但我們的遮罩不跳過、也不拿出名單（＝第三輪的成本：藏著的框照樣每幀被檢查）。</summary>
        Check,
        /// <summary>SetActive(false) 藏（1.6.0 的藏法）。</summary>
        Disable,
    }

    /// <summary>
    /// 常駐（沒按鍵時的名稱與 Always 的圖示）的對照組：只有 perf 標記時才換，平常一律 Normal。
    /// </summary>
    enum IdleMode
    {
        /// <summary>和平常一樣：照常重算、畫名稱與圖示。</summary>
        Normal,
        /// <summary>照常重算、讀物品，但名稱、圖示都不畫（不叫 Put／PutIcons，圖層藏起來）。</summary>
        NoDraw,
        /// <summary>不重算、不畫，圖層用這時的藏法藏起來（等於常駐全關，但不用開設定視窗切換）。</summary>
        NoCompute,
    }

    /// <summary>每種模式要做哪些事、輪的順序。不碰 Unity，離線測試測。</summary>
    static class PerfModes
    {
        /// <summary>
        /// 一循環幾組（常駐三種 × 藏法三種）：每放開一次換下一組（PerfCycle.StartIdle），九次放開一循環，九種組合都出現。
        /// </summary>
        internal const int Combos = 9;

        /// <summary>log 裡藏法的名稱（「按下（照樣檢查）」「沒按 …（…，藏法：停用，…）」）。</summary>
        internal static string Name(HideMode m) => m switch
        {
            HideMode.Check => "照樣檢查",
            HideMode.Disable => "停用",
            _ => "正常",
        };

        /// <summary>log 裡常駐模式的名稱。</summary>
        internal static string Name(IdleMode m) => m switch
        {
            IdleMode.NoDraw => "不畫",
            IdleMode.NoCompute => "不算",
            _ => "正常",
        };

        /// <summary>
        /// 第 k 組（從 0 數）的藏法：連續三組同一種藏法（正常 → 照樣檢查 → 停用），先量完一種藏法再換（「步驟先量完一種狀態再換」）。
        /// 超出範圍的照 Combos 取餘數。
        /// </summary>
        internal static HideMode HideOf(int k) => (HideMode)(Wrap(k) / 3);

        /// <summary>第 k 組的常駐模式：同一種藏法裡輪 正常 → 不畫 → 不算。</summary>
        internal static IdleMode IdleOf(int k) => (IdleMode)(Wrap(k) % 3);

        static int Wrap(int k) => ((k % Combos) + Combos) % Combos;

        /// <summary>常駐要不要重算（「不算」以外都算）。</summary>
        internal static bool Computes(IdleMode m) => m != IdleMode.NoCompute;

        /// <summary>常駐要不要畫名稱與圖示（「正常」才畫）。</summary>
        internal static bool Draws(IdleMode m) => m == IdleMode.Normal;
    }

    /// <summary>
    /// 對照組的輪替：一組＝「常駐的模式 × 藏法」，讀檔後第一段沒顯示是第 0 組（正常＋正常），每放開一次換下一組，九次放開一循環。
    /// **下一次按下的藏法在放開時就決定**（StartIdle 設 Next，開始顯示時 Start 拿它）：按下那一幀量的是「重新顯示上次藏起來的框」，
    /// 所以放開時（和之後常駐那段）藏框用的方法，要是下一次按下那種的藏法（Perf.Hide 沒顯示時看 Next）。
    /// 所以「沒按」那一段是「這一組的常駐模式 × 這一組的藏法」，接著的「按下」「按住」是同一組的藏法。
    /// 換場景（Reset）回到第 0 組。沒有 perf 標記（cycling 是 false）時永遠是第 0 組（都是正常）。
    /// </summary>
    sealed class PerfCycle
    {
        /// <summary>這次（顯示中）或上一次完整資訊的藏法。</summary>
        internal HideMode Current { get; private set; }

        /// <summary>下一次開始顯示要用的藏法（放開時決定；這一段沒顯示藏框也用它）。</summary>
        internal HideMode Next { get; private set; }

        /// <summary>這一段沒顯示（常駐）的模式。</summary>
        internal IdleMode IdleMode { get; private set; }

        /// <summary>現在是第幾組（0～8；log 寫「第 k+1/9 組」）。</summary>
        internal int Combo { get; private set; }

        /// <summary>開始顯示：換到放開時決定好的藏法（Next），回傳它（沒有 perf 標記時一律正常）。</summary>
        internal HideMode Start(bool cycling) => Current = cycling ? Next : HideMode.Normal;

        /// <summary>
        /// 完整資訊結束、開始一段沒顯示：換下一組，決定這一段的常駐模式與下一次按下的藏法，回傳常駐的模式。
        /// 沒有 perf 標記時回到第 0 組（都是正常）。
        /// </summary>
        internal IdleMode StartIdle(bool cycling)
        {
            Combo = cycling ? (Combo + 1) % PerfModes.Combos : 0;
            Next = PerfModes.HideOf(Combo);
            IdleMode = PerfModes.IdleOf(Combo);
            return IdleMode;
        }

        internal void Reset()
        {
            Current = HideMode.Normal;
            Next = HideMode.Normal;
            IdleMode = IdleMode.Normal;
            Combo = 0;
        }
    }

    /// <summary>次數、總和、最大值（平均＝總和 / 次數）。</summary>
    sealed class Accum
    {
        internal int Count { get; private set; }
        internal double Sum { get; private set; }
        internal double Max { get; private set; }
        internal double Average => Count > 0 ? Sum / Count : 0;

        internal void Add(double v)
        {
            if (Count == 0 || v > Max) Max = v;
            Count++;
            Sum += v;
        }

        internal void Clear()
        {
            Count = 0;
            Sum = 0;
            Max = 0;
        }
    }

    /// <summary>
    /// 一段期間每幀的耗時（毫秒）：平均、95%、最慢、FPS。陣列在建構時配好，之後每幀不配置記憶體。
    /// 超過容量時平均與最慢照算，95% 只用前面存下的。
    /// </summary>
    sealed class FrameTimes
    {
        readonly float[] _samples, _sorted;
        int _stored;
        double _sum;

        internal FrameTimes(int capacity)
        {
            _samples = new float[capacity];
            _sorted = new float[capacity];
        }

        internal int Count { get; private set; }
        /// <summary>存下來（算 95% 用）的幀數：超過容量時比 Count 少。</summary>
        internal int Stored => _stored;
        internal float Max { get; private set; }
        internal double Average => Count > 0 ? _sum / Count : 0;
        /// <summary>1000 / 平均毫秒。沒有幀時是 0。</summary>
        internal double Fps => Count > 0 && _sum > 0 ? 1000.0 * Count / _sum : 0;

        internal void Clear()
        {
            Count = 0;
            _stored = 0;
            _sum = 0;
            Max = 0;
        }

        internal void Add(float ms)
        {
            if (Count == 0 || ms > Max) Max = ms;
            Count++;
            _sum += ms;
            if (_stored < _samples.Length) _samples[_stored++] = ms;
        }

        /// <summary>
        /// 95% 的幀在多少毫秒以內（nearest-rank：排序後第 ceil(0.95n) 個，從 1 數）。只在期間結束時算，排序用另一個配好的陣列。
        /// </summary>
        internal float Percentile95()
        {
            if (_stored == 0) return 0f;
            Array.Copy(_samples, _sorted, _stored);
            Array.Sort(_sorted, 0, _stored);
            return _sorted[NearestRank95(_stored)];
        }

        /// <summary>n 個排好的值裡，95% 那一個的索引（從 0 數）。</summary>
        internal static int NearestRank95(int n) => Math.Max(0, (int)Math.Ceiling(0.95 * n) - 1);
    }

    /// <summary>
    /// 從「Mono 用掉的記憶體」（Profiler.GetMonoUsedSizeLong）的取樣估計配置了多少（ProfilerRecorder 讀不到時的退路）：每幀和上一次的差，只加正的。
    /// 只能看大概，而且多半少算：Mono 的 Boehm GC 以堆積區塊計，從已經拿到的區塊或 GC 後空出來的格子配置時這個數字不變，
    /// 配置了很多也可能是 0；GC 那一幀記憶體變少、差是負的，跳過，那一幀 GC 前配置的也算不到。比較時以 GC 次數為準。
    /// </summary>
    sealed class AllocSampler
    {
        long _last;
        bool _has;

        /// <summary>取一次樣，回傳和上一次的差（負的或第一次回 0）。</summary>
        internal long Sample(long used)
        {
            long d = _has && used > _last ? used - _last : 0;
            _last = used;
            _has = true;
            return d;
        }

        /// <summary>重新取基準（寫完 log 之後，免得把寫 log 的配置算進下一段）。</summary>
        internal void Rebase(long used)
        {
            _last = used;
            _has = true;
        }
    }

    /// <summary>Unity 內建的計數（ProfilerRecorder）。主執行緒的值是奈秒，其他是個數。</summary>
    enum PerfCounter
    {
        MainThread,
        DrawCalls,
        Batches,
        SetPassCalls,
    }

    /// <summary>
    /// 重建一次全店快照的時間（毫秒；Perf 從 StoreScan 的時間戳換算好交給 Period，這裡不碰 Unity）。
    /// Built 是 false＝這一輪沒重建（直接用現在那份快照、或沒用到全店），其他欄位不看。
    /// 重建時五個部分（清單、會跑的、充電表、機器狀態、箱子）依序各自計時、不重疊；照設定畫不出箱子的圖示時後兩個部分不建（時間是 0）。
    /// 原因（ScanReason）在 SnapshotRule.cs。HasAlloc：配置量讀得到（GC.GetAllocatedBytesForCurrentThread），AllocKb 才有意義。
    /// 值型別：每輪不配置記憶體。
    /// </summary>
    struct ScanTimes
    {
        public bool Built;
        public double ListMs, RunsMs, ChargesMs, StatusMs, BoxMs;
        public ScanReason Reason;
        public bool HasAlloc;
        public double AllocKb;

        /// <summary>五個部分加起來。</summary>
        public double TotalMs => ListMs + RunsMs + ChargesMs + StatusMs + BoxMs;
    }

    /// <summary>
    /// 箱子上的圖示每 2 秒的更新：只重算快照的「全店機器的狀態」與「箱子」兩段（沿用快照的清單、會跑的、充電表）。毫秒。
    /// Done 是 false＝這一輪沒更新。HasAlloc、AllocKb 同 ScanTimes。值型別。
    /// </summary>
    struct BoxUpdateTimes
    {
        public bool Done;
        public double StatusMs, BoxMs;
        public bool HasAlloc;
        public double AllocKb;

        public double TotalMs => StatusMs + BoxMs;
    }

    /// <summary>
    /// 儲存區視窗在不在浮動畫布：一段期間裡取樣的可移動視窗數與其中在浮動畫布（UIFamilyLayer.RaisedCanvas）底下的數，記最少與最多。
    /// 遊戲點視窗時把開著的可移動視窗搬到浮動畫布、打開紙張層視窗（含物品速覽的設定視窗）時搬回原本的畫布；第三輪懷疑「量不到的 0.3 ms」跟它有關，
    /// 所以每段寫下來、同一個狀態裡比。最少與最多不一樣＝這段中途變過。不碰 Unity，離線測試測。
    /// </summary>
    sealed class WindowSamples
    {
        internal int Count, FloatMin, FloatMax, MovableMin, MovableMax;

        internal void Clear() => Count = FloatMin = FloatMax = MovableMin = MovableMax = 0;

        internal void Add(int floating, int movable)
        {
            if (Count == 0)
            {
                FloatMin = FloatMax = floating;
                MovableMin = MovableMax = movable;
            }
            else
            {
                if (floating < FloatMin) FloatMin = floating;
                if (floating > FloatMax) FloatMax = floating;
                if (movable < MovableMin) MovableMin = movable;
                if (movable > MovableMax) MovableMax = movable;
            }
            Count++;
        }

        /// <summary>這段中途變過（取樣的最少與最多不一樣）。</summary>
        internal bool Changed => Count > 0 && (FloatMin != FloatMax || MovableMin != MovableMax);
    }

    /// <summary>
    /// 一段期間（「顯示中」或「沒顯示」）的統計。每幀從 Perf 加一筆；每段前 Skip 幀不算進每幀的統計（平常 SkipFrames＝2：
    /// unscaledDeltaTime 是上一幀的長度，第 1 個是上一段的最後一幀，第 2 個含開始顯示那一幀建標籤的尖峰）。按下那一幀只重建快照、
    /// 下一幀才重算時再多跳一幀（SkipOneMore）：重算那一幀的尖峰記在「按下」那一行，不進「按住」。
    /// 重算不管在第幾幀都算（開始顯示那一次不經過這裡，記在「按下」那一行）。只在要量時建一個，之後重複用。
    /// 重算的累計（Recompute、FindNodes、ReadItems、PutLabels、Finish 與全店的那幾個）完整資訊與常駐兩條路共用：一段期間只會是「顯示中」
    /// 或「沒顯示」其中一種，完整資訊的重算只進顯示中、常駐的重算只進沒顯示，同一段裡不會混到兩條路。
    /// 全店快照的重建分兩種：重算裡用到時當場重建的（AddRecompute 的 scan），和先在前一幀單獨重建的（AddPrebuild）；
    /// 兩種都算進全店的次數與平均，只有當場重建的算進「其中全店」（那是重算的一部分）。箱子更新也一樣分兩種。
    /// </summary>
    sealed class Period
    {
        internal const int SkipFrames = 2;
        /// <summary>
        /// PerfCounter 有幾種。用 const、不用 Enum.GetValues：玩家的版本不能因為讀 Perf 的欄位而跑任何靜態初始化（離線測試核對和列舉一致）。
        /// </summary>
        internal const int CounterCount = 4;
        /// <summary>ScanReason 有幾種。用 const、不用 Enum.GetValues，理由同 CounterCount（離線測試核對和列舉一致）。</summary>
        internal const int ScanReasonCount = 8;

        internal readonly FrameTimes Frames;
        internal readonly Accum ModTick = new Accum(), Positions = new Accum();
        internal readonly Accum Recompute = new Accum(), FindNodes = new Accum(), ReadItems = new Accum(), PutLabels = new Accum(), Finish = new Accum();
        /// <summary>重算的整次時間，照這一輪有沒有當場重建全店快照分兩組（看重建的那幾輪比沒重建的慢多少）。</summary>
        internal readonly Accum RecWithScan = new Accum(), RecWithoutScan = new Accum();
        /// <summary>重建的總時間（五個部分加起來；當場重建與先重建都算）。</summary>
        internal readonly Accum Scan = new Accum();
        /// <summary>當場重建（在重算裡）的總時間：「其中全店」用它。</summary>
        internal readonly Accum ScanInline = new Accum();
        /// <summary>重建的五個部分（次數和 Scan 一樣；沒建箱子兩段的那幾次記 0）。</summary>
        internal readonly Accum ScanList = new Accum(), ScanRuns = new Accum(), ScanCharges = new Accum(), ScanStatus = new Accum(), ScanBoxes = new Accum();
        /// <summary>每種原因（ScanReason）建了幾次；建構時配好，每輪不配置。</summary>
        internal readonly int[] ScanReasons;
        /// <summary>重建裡先在前一幀單獨做的次數。</summary>
        internal int ScanPre;
        /// <summary>箱子更新：總時間與兩段；當場更新的總時間另外記（「其中箱子更新」）；先在前一幀單獨做的次數。</summary>
        internal readonly Accum BoxUpd = new Accum(), BoxUpdStatus = new Accum(), BoxUpdBoxes = new Accum(), BoxUpdInline = new Accum();
        internal int BoxUpdPre;
        /// <summary>
        /// 配置量分段（GC.GetAllocatedBytesForCurrentThread 讀得到時才有）：每次重算（含當場重建）、每次重建、每次箱子更新，KB。
        /// </summary>
        internal readonly Accum RecAlloc = new Accum(), ScanAlloc = new Accum(), BoxUpdAlloc = new Accum();
        /// <summary>我們的遮罩每幀的檢查時間（毫秒）與檢查的目標數（估計），只在量測版有（沒有時是 NaN、不加）。</summary>
        internal readonly Accum MaskMs = new Accum(), MaskTargets = new Accum();
        /// <summary>儲存區視窗在不在浮動畫布的取樣。</summary>
        internal readonly WindowSamples Windows = new WindowSamples();
        readonly Accum[] _counters;
        long _allocRecorder, _allocMono;

        internal Period(int capacity)
        {
            Frames = new FrameTimes(capacity);
            _counters = new Accum[CounterCount];
            for (int i = 0; i < _counters.Length; i++) _counters[i] = new Accum();
            ScanReasons = new int[ScanReasonCount];
            Skip = SkipFrames;
        }

        /// <summary>這段期間經過的幀數（含不算的前幾幀）。</summary>
        internal int TotalFrames { get; private set; }
        /// <summary>這段前幾幀不算（平常 SkipFrames；按下那一幀先重建時多一幀）。</summary>
        internal int Skip { get; private set; }
        internal long AllocRecorder => _allocRecorder;
        internal long AllocMono => _allocMono;

        /// <summary>按下那一幀只重建快照、下一幀才重算：重算那一幀的尖峰也不算進這段的每幀統計。</summary>
        internal void SkipOneMore() => Skip++;

        internal void Clear()
        {
            TotalFrames = 0;
            Skip = SkipFrames;
            Frames.Clear();
            ModTick.Clear();
            Positions.Clear();
            Recompute.Clear();
            FindNodes.Clear();
            ReadItems.Clear();
            PutLabels.Clear();
            Finish.Clear();
            RecWithScan.Clear();
            RecWithoutScan.Clear();
            Scan.Clear();
            ScanInline.Clear();
            ScanList.Clear();
            ScanRuns.Clear();
            ScanCharges.Clear();
            ScanStatus.Clear();
            ScanBoxes.Clear();
            Array.Clear(ScanReasons, 0, ScanReasons.Length);
            ScanPre = 0;
            BoxUpd.Clear();
            BoxUpdStatus.Clear();
            BoxUpdBoxes.Clear();
            BoxUpdInline.Clear();
            BoxUpdPre = 0;
            RecAlloc.Clear();
            ScanAlloc.Clear();
            BoxUpdAlloc.Clear();
            MaskMs.Clear();
            MaskTargets.Clear();
            Windows.Clear();
            foreach (var c in _counters) c.Clear();
            _allocRecorder = _allocMono = 0;
        }

        /// <summary>
        /// 加一幀：這一幀拿到的 unscaledDeltaTime（毫秒）、mod 這一幀花的時間、擺位置的時間（沒擺是 NaN）、
        /// 配置量（ProfilerRecorder 的與 Mono 取樣的，都是位元組）、Unity 計數（讀不到的是負的；可以是 null）。沒有我們的遮罩的數字（只有 debug 標記）。
        /// </summary>
        internal void AddFrame(float frameMs, double modMs, double posMs, long allocRecorder, long allocMono, long[] counters) =>
            AddFrame(frameMs, modMs, posMs, allocRecorder, allocMono, counters, double.NaN, 0);

        /// <summary>同上，另外加我們的遮罩這一幀（上一幀畫布更新時）的檢查時間與目標數（maskMs 是 NaN＝沒量，不加）。</summary>
        internal void AddFrame(float frameMs, double modMs, double posMs, long allocRecorder, long allocMono, long[] counters, double maskMs, int maskTargets)
        {
            bool counted = TotalFrames >= Skip;
            TotalFrames++;
            if (!counted) return;
            Frames.Add(frameMs);
            ModTick.Add(modMs);
            if (!double.IsNaN(posMs)) Positions.Add(posMs);
            if (!double.IsNaN(maskMs))
            {
                MaskMs.Add(maskMs);
                MaskTargets.Add(maskTargets);
            }
            _allocRecorder += allocRecorder;
            _allocMono += allocMono;
            if (counters == null) return;
            for (int i = 0; i < _counters.Length && i < counters.Length; i++)
                if (counters[i] >= 0) _counters[i].Add(counters[i]);
        }

        /// <summary>一次週期重算（毫秒；顯示中的完整資訊或沒顯示時的常駐），沒重建全店快照。</summary>
        internal void AddRecompute(double total, double find, double read, double put, double finish) =>
            AddRecompute(total, find, read, put, finish, default, default, double.NaN);

        /// <summary>一次週期重算（毫秒），scan 是這一輪當場重建全店快照的時間（Built 是 false＝沒重建）。</summary>
        internal void AddRecompute(double total, double find, double read, double put, double finish, ScanTimes scan) =>
            AddRecompute(total, find, read, put, finish, scan, default, double.NaN);

        /// <summary>
        /// 一次週期重算（毫秒）：scan 是這一輪當場重建全店快照的時間、box 是當場更新箱子的時間（猜錯時才有）、
        /// allocKb 是這一輪重算配置了多少 KB（含當場重建；NaN＝讀不到）。
        /// </summary>
        internal void AddRecompute(double total, double find, double read, double put, double finish, ScanTimes scan, BoxUpdateTimes box, double allocKb)
        {
            Recompute.Add(total);
            FindNodes.Add(find);
            ReadItems.Add(read);
            PutLabels.Add(put);
            Finish.Add(finish);
            if (!double.IsNaN(allocKb)) RecAlloc.Add(allocKb);
            if (box.Done)
            {
                AddBoxUpdate(box);
                BoxUpdInline.Add(box.TotalMs);
            }
            if (!scan.Built)
            {
                RecWithoutScan.Add(total);
                return;
            }
            RecWithScan.Add(total);
            AddScan(scan);
            ScanInline.Add(scan.TotalMs);
        }

        /// <summary>按下那一幀或常駐的那一輪之前，先在前一幀單獨重建了快照：算進全店的次數與平均，不算進任何一次重算。</summary>
        internal void AddPrebuild(ScanTimes scan)
        {
            if (!scan.Built) return;
            AddScan(scan);
            ScanPre++;
        }

        /// <summary>先在前一幀單獨更新了箱子。</summary>
        internal void AddPreBoxUpdate(BoxUpdateTimes box)
        {
            if (!box.Done) return;
            AddBoxUpdate(box);
            BoxUpdPre++;
        }

        void AddScan(ScanTimes scan)
        {
            Scan.Add(scan.TotalMs);
            ScanList.Add(scan.ListMs);
            ScanRuns.Add(scan.RunsMs);
            ScanCharges.Add(scan.ChargesMs);
            ScanStatus.Add(scan.StatusMs);
            ScanBoxes.Add(scan.BoxMs);
            if (scan.HasAlloc) ScanAlloc.Add(scan.AllocKb);
            int r = (int)scan.Reason;
            if (r >= 0 && r < ScanReasons.Length) ScanReasons[r]++;
        }

        void AddBoxUpdate(BoxUpdateTimes box)
        {
            BoxUpd.Add(box.TotalMs);
            BoxUpdStatus.Add(box.StatusMs);
            BoxUpdBoxes.Add(box.BoxMs);
            if (box.HasAlloc) BoxUpdAlloc.Add(box.AllocKb);
        }

        /// <summary>
        /// 整理成一行 log 要的數字。gc：這段期間回收了幾次；recorderAlloc：用 ProfilerRecorder 的配置量（false 用 Mono 堆積取樣，可能少算）。
        /// Unity 計數沒讀到、或讀到的都是 0 的（正式版不是開發版建置時，有的 Valid 但值一直是 0）不寫。
        /// </summary>
        internal void Summarize(PeriodSummary s, double seconds, int gc, bool recorderAlloc)
        {
            s.Seconds = seconds;
            s.Frames = Frames.Count;
            s.AvgMs = Frames.Average;
            s.P95Ms = Frames.Percentile95();
            s.P95Only = Frames.Stored < Frames.Count ? Frames.Stored : 0;
            s.MaxMs = Frames.Max;
            s.Fps = Frames.Fps;
            s.ModAvg = ModTick.Average;
            s.ModMax = ModTick.Max;
            s.PosFrames = Positions.Count;
            s.PosAvg = Positions.Average;
            s.PosMax = Positions.Max;
            s.Recomputes = Recompute.Count;
            s.RecAvg = Recompute.Average;
            s.RecMax = Recompute.Max;
            s.FindAvg = FindNodes.Average;
            s.ReadAvg = ReadItems.Average;
            s.PutAvg = PutLabels.Average;
            s.FinishAvg = Finish.Average;
            s.Scans = Scan.Count;
            s.ScanAvg = Scan.Average;
            s.ScanMax = Scan.Max;
            s.ScanPre = ScanPre;
            // 「讀物品」括號裡的「其中全店」：平均每次重算花在當場重建快照的時間（沒重建的輪算 0；先重建的不在重算裡），和「讀物品」的平均同一個分母
            s.ScanPerRec = Recompute.Count > 0 ? ScanInline.Sum / Recompute.Count : 0;
            s.ScanInline = ScanInline.Count;
            s.ScanListAvg = ScanList.Average;
            s.ScanRunsAvg = ScanRuns.Average;
            s.ScanChargesAvg = ScanCharges.Average;
            s.ScanStatusAvg = ScanStatus.Average;
            s.ScanBoxesAvg = ScanBoxes.Average;
            Array.Copy(ScanReasons, s.ScanReasons, Math.Min(ScanReasons.Length, s.ScanReasons.Length));
            s.RecScanN = RecWithScan.Count;
            s.RecScanAvg = RecWithScan.Average;
            s.RecScanMax = RecWithScan.Max;
            s.RecNoScanN = RecWithoutScan.Count;
            s.RecNoScanAvg = RecWithoutScan.Average;
            s.RecNoScanMax = RecWithoutScan.Max;
            s.BoxUpdates = BoxUpd.Count;
            s.BoxUpdPre = BoxUpdPre;
            s.BoxUpdAvg = BoxUpd.Average;
            s.BoxUpdMax = BoxUpd.Max;
            s.BoxUpdStatusAvg = BoxUpdStatus.Average;
            s.BoxUpdBoxesAvg = BoxUpdBoxes.Average;
            s.BoxUpdPerRec = Recompute.Count > 0 ? BoxUpdInline.Sum / Recompute.Count : 0;
            s.BoxUpdInline = BoxUpdInline.Count;
            s.RecAllocN = RecAlloc.Count;
            s.RecAllocKb = RecAlloc.Average;
            s.RecAllocMaxKb = RecAlloc.Max;
            s.ScanAllocN = ScanAlloc.Count;
            s.ScanAllocKb = ScanAlloc.Average;
            s.BoxAllocN = BoxUpdAlloc.Count;
            s.BoxAllocKb = BoxUpdAlloc.Average;
            s.MaskFrames = MaskMs.Count;
            s.MaskAvg = MaskMs.Average;
            s.MaskMax = MaskMs.Max;
            s.MaskTargetsAvg = MaskTargets.Average;
            s.WinSamples = Windows.Count;
            s.FloatMin = Windows.FloatMin;
            s.FloatMax = Windows.FloatMax;
            s.MovableMin = Windows.MovableMin;
            s.MovableMax = Windows.MovableMax;
            s.Gc = gc;
            s.AllocKb = (recorderAlloc ? _allocRecorder : _allocMono) / 1024.0;
            s.AllocByRecorder = recorderAlloc;
            for (int i = 0; i < _counters.Length; i++)
                s.Counters[i] = _counters[i].Count > 0 && _counters[i].Sum > 0 ? _counters[i].Average : double.NaN;
        }
    }

    /// <summary>一段期間整理好的數字（給 PerfLog 排成一行）。毫秒；Counters 是每幀的平均，NaN＝不寫。</summary>
    sealed class PeriodSummary
    {
        internal double Seconds;
        internal int Frames;
        internal double AvgMs, P95Ms, MaxMs, Fps;
        /// <summary>幀數超過容量時，95% 只算了前面這麼多幀（log 註明）；0＝全部都算了。</summary>
        internal int P95Only;
        internal double ModAvg, ModMax;
        /// <summary>擺位置的幀數（0＝這段期間沒擺）。</summary>
        internal int PosFrames;
        internal double PosAvg, PosMax;
        internal int Recomputes;
        internal double RecAvg, RecMax, FindAvg, ReadAvg, PutAvg, FinishAvg;
        /// <summary>
        /// 重建全店快照的次數（0＝這段沒重建，log 不寫全店那段；當場重建與先重建都算）、其中先重建的次數、重建總時間的平均與最慢、
        /// 平均每次重算花在當場重建的時間（「其中全店」）與當場重建的次數。
        /// </summary>
        internal int Scans, ScanPre, ScanInline;
        internal double ScanAvg, ScanMax, ScanPerRec;
        /// <summary>重建的五個部分各自的平均。</summary>
        internal double ScanListAvg, ScanRunsAvg, ScanChargesAvg, ScanStatusAvg, ScanBoxesAvg;
        internal readonly int[] ScanReasons = new int[Period.ScanReasonCount];
        /// <summary>重算照這一輪有沒有當場重建快照分兩組：次數、平均、最慢。</summary>
        internal int RecScanN, RecNoScanN;
        internal double RecScanAvg, RecScanMax, RecNoScanAvg, RecNoScanMax;
        /// <summary>
        /// 箱子更新的次數（0＝不寫那段）、其中先更新的次數、平均、最慢、兩段的平均；平均每次重算花在當場更新的時間（「其中箱子更新」）與當場更新的次數。
        /// </summary>
        internal int BoxUpdates, BoxUpdPre, BoxUpdInline;
        internal double BoxUpdAvg, BoxUpdMax, BoxUpdStatusAvg, BoxUpdBoxesAvg, BoxUpdPerRec;
        /// <summary>
        /// 配置量分段：AllocSplit＝GC.GetAllocatedBytesForCurrentThread 讀得到（Perf 設）；每種的次數與平均（KB），次數 0 的不寫。
        /// </summary>
        internal bool AllocSplit;
        internal int RecAllocN, ScanAllocN, BoxAllocN;
        internal double RecAllocKb, RecAllocMaxKb, ScanAllocKb, BoxAllocKb;
        /// <summary>我們的遮罩：有量的幀數（0＝沒量，不寫）、每幀的平均與最慢（毫秒）、平均檢查幾個目標（估計）。</summary>
        internal int MaskFrames;
        internal double MaskAvg, MaskMax, MaskTargetsAvg;
        /// <summary>儲存區視窗：取樣次數（0＝沒取，不寫）、浮動的最少與最多、可移動的最少與最多。</summary>
        internal int WinSamples, FloatMin, FloatMax, MovableMin, MovableMax;
        internal int Gc;
        internal double AllocKb;
        internal bool AllocByRecorder;
        /// <summary>最後一次重算的數量。Names、IconGroups 是常駐那條路的名稱數與狀態圖示組數（「沒按」那一行用）。</summary>
        internal int Nodes, Items, Labels, Names, IconGroups;
        internal readonly double[] Counters = new double[Period.CounterCount];

        internal PeriodSummary()
        {
            for (int i = 0; i < Counters.Length; i++) Counters[i] = double.NaN;
        }
    }

    /// <summary>
    /// 開始顯示那一幀的數字（「按下」那一行）。毫秒。
    /// 要重建快照（或更新箱子）時按下那一幀只做那件事、下一幀才重算（Deferred）：那時按下那一幀記在 Pre…（先重建或先更新箱子、那一幀共），
    /// 重算、擺位置、數量、畫標籤細項、「那一幀共」是下一幀的。
    /// </summary>
    sealed class PressSummary
    {
        internal HideMode Mode;
        /// <summary>開始那一次重算有沒有跑完（字型還沒準備好、出錯時沒有）。</summary>
        internal bool HasRecompute;
        internal double RecMs, FindMs, ReadMs, PutMs, FinishMs;
        /// <summary>開始那一次重算當場重建了全店快照（「讀物品」後面接「其中全店」）；ScanMs 是重建的五個部分加起來。不進期間的累計。</summary>
        internal bool HasScan;
        internal double ScanMs;
        /// <summary>開始那一次重算當場更新了箱子（「其中箱子更新」）。</summary>
        internal bool HasBoxUpdate;
        internal double BoxUpdMs;
        /// <summary>那一幀擺位置的時間；NaN＝沒擺。</summary>
        internal double PosMs = double.NaN;
        /// <summary>重算那一幀的總長（下一幀的 unscaledDeltaTime）。</summary>
        internal double FrameMs;
        internal int Nodes, Items, Labels;
        /// <summary>
        /// 開始那一次重算的畫標籤細項（只在 perf 標記時有，其他時候是 null，「按下」那一行和以前逐字相同）。
        /// 指向 Perf 重複用的那一份（這段「顯示中」不會再有開始顯示的重算，寫 log 之前不會被蓋掉）。
        /// </summary>
        internal PutDetail Detail;
        /// <summary>按下那一幀只重建快照或只更新箱子、下一幀才重算。</summary>
        internal bool Deferred;
        /// <summary>先做的是重建（PreScan.Built）還是箱子更新（PreBox.Done）。</summary>
        internal ScanTimes PreScan;
        internal BoxUpdateTimes PreBox;
        /// <summary>按下那一幀（只重建的那一幀）的總長。</summary>
        internal double PreFrameMs;
        /// <summary>
        /// mod 那一幀（Runner.Tick）配置了多少 KB（HasAlloc 時才有）：重算那一幀是 AllocKb，先重建時按下那一幀是 PreAllocKb。
        /// </summary>
        internal bool HasAlloc;
        internal double AllocKb, PreAllocKb;

        internal void Clear(HideMode mode)
        {
            Mode = mode;
            HasRecompute = false;
            HasScan = false;
            ScanMs = 0;
            HasBoxUpdate = false;
            BoxUpdMs = 0;
            RecMs = FindMs = ReadMs = PutMs = FinishMs = 0;
            PosMs = double.NaN;
            FrameMs = 0;
            Nodes = Items = Labels = 0;
            Detail = null;
            Deferred = false;
            PreScan = default;
            PreBox = default;
            PreFrameMs = 0;
            HasAlloc = false;
            AllocKb = PreAllocKb = 0;
        }
    }

    /// <summary>畫標籤細項裡「重排」「沿用」分的三種：資訊框（含名稱畫在 InfoBox 時只有名稱的資訊框）、名稱框（Top、Center）、狀態圖示。</summary>
    enum PutPart
    {
        Info,
        Name,
        Icons,
    }

    /// <summary>
    /// 按下那一幀「畫標籤」的細項（只在 perf 標記、開始顯示那一次重算記，週期重算與常駐不記）：要知道那 30 幾 ms 花在哪，
    /// 給下一輪決定改法（放開時框不整個停用、同一個物品沿用同一個框）。LabelRenderer 在每個量測點加時間戳的差（Stopwatch 的 tick）與次數。
    /// 四段互不重疊：顯示（真的從藏著變成顯示：圖層、框、圖示組；平常是把透明度設回 1，量測版「舊的藏法」是 SetActive(true)；
    /// 時叫「啟用」）、重排（過了快取比對、真的排字的 FillInfo、FillSingleName、FillIcons，
    /// 扣掉中途新建的時間）、新建（新的圖層、框、圖示組與它的容器、TMP）、擺位置（Put 裡的 Place、PutIcons 裡的 PlaceIcons）；
    /// 「其他」＝畫標籤 − 四段（在 PerfLog 算）。沿用（快取比對就回去）只數個數，時間算在其他。
    /// 收尾（LabelRenderer.End，Ending 時）藏起來的框、圖示組、圖層另外記，在「收尾」那段裡。
    /// 只在 Perf.Init 建一個、重複用（Clear）。不碰 Unity，離線測試測。
    /// </summary>
    sealed class PutDetail
    {
        /// <summary>每秒幾個 tick（Stopwatch.Frequency；Clear 時給，換毫秒用）。</summary>
        internal long Frequency;
        /// <summary>LabelRenderer.End 正在跑：開關的時間與次數記到收尾那幾個。</summary>
        internal bool Ending;

        internal long EnableTicks;
        internal int LayersOn, BoxesOn, BoxesOff, IconsOn, IconsOff;
        internal long RelayoutTicks;
        internal int InfoRelayout, NameRelayout, IconRelayout;
        internal int InfoKept, NameKept, IconKept;
        internal long NewTicks;
        internal int NewCount;
        internal long PlaceTicks;
        /// <summary>重用的標籤（Label）與圖示組上一輪是不是給同一個物品（新建的不算）。</summary>
        internal int SameLabels, OtherLabels, SameIcons, OtherIcons;
        internal long EndTicks;
        internal int EndBoxesOff, EndIconsOff, EndLayersOff;

        internal void Clear(long frequency)
        {
            Frequency = frequency;
            Ending = false;
            EnableTicks = RelayoutTicks = NewTicks = PlaceTicks = EndTicks = 0;
            LayersOn = BoxesOn = BoxesOff = IconsOn = IconsOff = 0;
            InfoRelayout = NameRelayout = IconRelayout = 0;
            InfoKept = NameKept = IconKept = 0;
            NewCount = 0;
            SameLabels = OtherLabels = SameIcons = OtherIcons = 0;
            EndBoxesOff = EndIconsOff = EndLayersOff = 0;
        }

        /// <summary>圖層真的開關了一次（Put、PutIcons 只會打開；End 只會關掉）。</summary>
        internal void Layer(bool on, long ticks)
        {
            if (Ending)
            {
                EndTicks += ticks;
                if (!on) EndLayersOff++;
                return;
            }
            EnableTicks += ticks;
            if (on) LayersOn++;
        }

        /// <summary>框（資訊框、名稱框）真的開關了一次（SetUsed）。</summary>
        internal void Box(bool on, long ticks)
        {
            if (Ending)
            {
                EndTicks += ticks;
                if (!on) EndBoxesOff++;
                return;
            }
            EnableTicks += ticks;
            if (on) BoxesOn++;
            else BoxesOff++;
        }

        /// <summary>圖示組真的開關了一次（SetIconUsed）。</summary>
        internal void Icons(bool on, long ticks)
        {
            if (Ending)
            {
                EndTicks += ticks;
                if (!on) EndIconsOff++;
                return;
            }
            EnableTicks += ticks;
            if (on) IconsOn++;
            else IconsOff++;
        }

        /// <summary>
        /// 真的排了一次（過了快取比對）。elapsed＝排的整段時間；newMark＝開始排之前的 NewTicks：排的途中新建的（SetRows 補的 TMP、量字的 TMP）
        /// 已經記在新建，從這裡扣掉，兩段不重疊。
        /// </summary>
        internal void Relayout(PutPart part, long elapsed, long newMark)
        {
            RelayoutTicks += elapsed - (NewTicks - newMark);
            if (part == PutPart.Info) InfoRelayout++;
            else if (part == PutPart.Name) NameRelayout++;
            else IconRelayout++;
        }

        /// <summary>快取比對就回去（沿用上次排好的）。</summary>
        internal void Kept(PutPart part)
        {
            if (part == PutPart.Info) InfoKept++;
            else if (part == PutPart.Name) NameKept++;
            else IconKept++;
        }

        /// <summary>新建了一個物件（圖層、框、圖示組、圖示的容器、一行的 TMP、量字的 TMP）。</summary>
        internal void Created(long ticks)
        {
            NewTicks += ticks;
            NewCount++;
        }

        internal void Placed(long ticks) => PlaceTicks += ticks;

        /// <summary>重用的標籤（icons＝false）或圖示組（true），上一輪給的是不是同一個物品。</summary>
        internal void Reused(bool icons, bool sameItem)
        {
            if (icons)
            {
                if (sameItem) SameIcons++;
                else OtherIcons++;
            }
            else if (sameItem) SameLabels++;
            else OtherLabels++;
        }

        /// <summary>tick 換成毫秒（Frequency 是 0 時回 0）。</summary>
        internal double Ms(long ticks) => Frequency > 0 ? ticks * 1000.0 / Frequency : 0;
    }

    /// <summary>
    /// 效能 log 的三種行：每行開頭「效能｜」，數字一律 InvariantCulture（別的語系小數點是逗號）。
    /// 每幀耗時、重算 2 位小數；mod 每幀與擺位置很小，3 位；秒、FPS 1 位；KB 整數（分段的配置 1 位）。
    /// 決定 407～411 加的幾段（我們的遮罩、儲存區視窗、箱子更新、先重建、配置分段）只在有那些數字時才寫：只有 debug 標記時、沒有那些事的期間和以前逐字相同。
    /// </summary>
    static class PerfLog
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        internal static string F(double v, int digits) => v.ToString(digits switch { 0 => "F0", 1 => "F1", 2 => "F2", _ => "F3" }, Inv);

        /// <summary>
        /// 剛結束的「沒顯示」那一段。有常駐的重算（總是顯示名稱、狀態圖示 Always）時，在 mod 每幀後面接常駐重算的四段、全店（有重建才寫）、
        /// 箱子更新（有才寫）、擺位置（有擺才寫）、我們的遮罩（量測版），最後在 Unity 計數前接最後一次常駐重算的數量；都沒有時和以前的一行逐字相同。
        /// idleMode：perf 標記時這一段常駐的對照組模式，寫在秒數後面，接這段期間藏框用的藏法（hide：跟著下一次按下）
        /// 與第幾組（combo，從 0 數；九組一循環）：「（正常，藏法：照樣檢查，第 4/9 組）」。沒有 perf 標記時是 null、不寫（和以前逐字相同）。
        /// 這一行在下一次按下時才寫，給的是剛結束那一段的模式與藏法。
        /// </summary>
        internal static string Idle(PeriodSummary s, IdleMode? idleMode = null, HideMode hide = HideMode.Normal, int combo = 0)
        {
            var sb = new StringBuilder("效能｜沒按 ");
            sb.Append(F(s.Seconds, 1)).Append(" 秒");
            if (idleMode != null)
                sb.Append("（").Append(PerfModes.Name(idleMode.Value)).Append("，藏法：").Append(PerfModes.Name(hide))
                    .Append("，第 ").Append(combo + 1).Append('/').Append(PerfModes.Combos).Append(" 組）");
            sb.Append("：");
            AppendFrames(sb, s);
            sb.Append("｜mod 每幀 ").Append(F(s.ModAvg, 3)).Append(" ms，最慢 ").Append(F(s.ModMax, 3)).Append(" ms");
            if (s.Recomputes > 0)
            {
                sb.Append("｜常駐重算 ").Append(s.Recomputes).Append(" 次，平均 ").Append(F(s.RecAvg, 2)).Append(" ms");
                AppendParts(sb, s);
                sb.Append("，最慢 ").Append(F(s.RecMax, 2)).Append(" ms");
            }
            AppendScan(sb, s);
            AppendBoxUpdates(sb, s);
            if (s.PosFrames > 0) sb.Append("｜擺位置 每幀 ").Append(F(s.PosAvg, 3)).Append(" ms，最慢 ").Append(F(s.PosMax, 3)).Append(" ms");
            AppendMask(sb, s);
            AppendGc(sb, s);
            AppendAllocSplit(sb, s, "常駐重算");
            AppendWindows(sb, s);
            if (s.Recomputes > 0)
                sb.Append("｜節點 ").Append(s.Nodes).Append("、物品 ").Append(s.Items).Append("、名稱 ").Append(s.Names).Append("、圖示 ").Append(s.IconGroups);
            AppendCounters(sb, s);
            return sb.ToString();
        }

        /// <summary>
        /// 重算四段的平均「（找節點 …、讀物品 …、畫標籤 …、收尾 …）」；有當場重建全店、當場更新箱子時「讀物品」後面接
        /// 「（其中全店 …）」「（其中箱子更新 …）」「（其中全店 …、箱子更新 …）」。
        /// </summary>
        static void AppendParts(StringBuilder sb, PeriodSummary s)
        {
            sb.Append("（找節點 ").Append(F(s.FindAvg, 2)).Append("、讀物品 ").Append(F(s.ReadAvg, 2));
            AppendOfWhich(sb, s.ScanInline > 0, s.ScanPerRec, s.BoxUpdInline > 0, s.BoxUpdPerRec);
            sb.Append("、畫標籤 ").Append(F(s.PutAvg, 2)).Append("、收尾 ").Append(F(s.FinishAvg, 2)).Append("）");
        }

        /// <summary>「讀物品」後面的「（其中全店 X）」「（其中箱子更新 Y）」「（其中全店 X、箱子更新 Y）」；兩個都沒有不寫。</summary>
        static void AppendOfWhich(StringBuilder sb, bool scan, double scanMs, bool box, double boxMs)
        {
            if (!scan && !box) return;
            sb.Append("（其中");
            if (scan) sb.Append("全店 ").Append(F(scanMs, 2));
            if (scan && box) sb.Append("、");
            if (box) sb.Append("箱子更新 ").Append(F(boxMs, 2));
            sb.Append("）");
        }

        /// <summary>
        /// 全店那段（這段期間有重建全店快照才寫）：重建的次數與原因（次數大於 0 的）、其中先在前一幀單獨重建的次數（有才寫）、
        /// 重建的平均（含五個部分各自的平均）與最慢；重算照這一輪有沒有當場重建分兩組（字照舊是「有走全店的重算」「沒走的」）的次數、平均、最慢。
        /// </summary>
        static void AppendScan(StringBuilder sb, PeriodSummary s)
        {
            if (s.Scans == 0) return;
            sb.Append("｜全店 ").Append(s.Scans).Append(" 次（");
            bool first = true;
            for (int i = 0; i < s.ScanReasons.Length; i++)
            {
                if (s.ScanReasons[i] <= 0) continue;
                if (!first) sb.Append("、");
                first = false;
                sb.Append(ScanReasonName((ScanReason)i)).Append(' ').Append(s.ScanReasons[i]);
            }
            sb.Append("）");
            if (s.ScanPre > 0) sb.Append("，其中先重建 ").Append(s.ScanPre).Append(" 次");
            sb.Append("，平均 ").Append(F(s.ScanAvg, 2)).Append(" ms（清單 ").Append(F(s.ScanListAvg, 2))
                .Append("、會跑的 ").Append(F(s.ScanRunsAvg, 2)).Append("、充電表 ").Append(F(s.ScanChargesAvg, 2))
                .Append("、機器狀態 ").Append(F(s.ScanStatusAvg, 2)).Append("、箱子 ").Append(F(s.ScanBoxesAvg, 2)).Append("），最慢 ").Append(F(s.ScanMax, 2)).Append(" ms");
            sb.Append("；有走全店的重算 ").Append(s.RecScanN).Append(" 次");
            if (s.RecScanN > 0) sb.Append("，平均 ").Append(F(s.RecScanAvg, 2)).Append(" ms、最慢 ").Append(F(s.RecScanMax, 2)).Append(" ms");
            sb.Append("，沒走的 ").Append(s.RecNoScanN).Append(" 次");
            if (s.RecNoScanN > 0)
                sb.Append("，平均 ").Append(F(s.RecNoScanAvg, 2)).Append(" ms、最慢 ").Append(F(s.RecNoScanMax, 2)).Append(" ms");
        }

        /// <summary>
        /// 箱子更新那段（這段有更新才寫）：「｜箱子更新 8 次，其中先更新 6 次，平均 1.20 ms（機器狀態 1.00、箱子 0.20），最慢 1.50 ms」。
        /// 「其中先更新」是先在前一幀單獨做的，有才寫。
        /// </summary>
        static void AppendBoxUpdates(StringBuilder sb, PeriodSummary s)
        {
            if (s.BoxUpdates == 0) return;
            sb.Append("｜箱子更新 ").Append(s.BoxUpdates).Append(" 次");
            if (s.BoxUpdPre > 0) sb.Append("，其中先更新 ").Append(s.BoxUpdPre).Append(" 次");
            sb.Append("，平均 ").Append(F(s.BoxUpdAvg, 2)).Append(" ms（機器狀態 ").Append(F(s.BoxUpdStatusAvg, 2)).Append("、箱子 ").Append(F(s.BoxUpdBoxesAvg, 2))
                .Append("），最慢 ").Append(F(s.BoxUpdMax, 2)).Append(" ms");
        }

        /// <summary>
        /// 我們的遮罩（量測版才有，MaskFrames 是 0 不寫）：「｜我們的遮罩 每幀 0.012 ms，最慢 0.050 ms，檢查約 230 個」。
        /// 時間是我們的遮罩每幀的裁切檢查（RectMask2D.PerformClipping 的本體，跳過的不算時間）加起來；個數是每幀檢查的目標數的平均（估計）。
        /// </summary>
        static void AppendMask(StringBuilder sb, PeriodSummary s)
        {
            if (s.MaskFrames == 0) return;
            sb.Append("｜我們的遮罩 每幀 ").Append(F(s.MaskAvg, 3)).Append(" ms，最慢 ").Append(F(s.MaskMax, 3)).Append(" ms，檢查約 ")
                .Append(F(s.MaskTargetsAvg, 0)).Append(" 個");
        }

        /// <summary>
        /// 配置分段（GC.GetAllocatedBytesForCurrentThread 讀得到時才寫，次數 0 的那種不寫、三種都沒有就整段不寫）：
        /// 「｜分段配置：常駐重算 每次 35.2 KB（最多 80.0 KB）、全店重建 每次 650.0 KB、箱子更新 每次 25.1 KB」。rec＝重算那種的名稱（「重算」「常駐重算」）。
        /// 重算的含當場重建的那次重建（重建本身另外列）。
        /// </summary>
        static void AppendAllocSplit(StringBuilder sb, PeriodSummary s, string rec)
        {
            if (!s.AllocSplit || s.RecAllocN + s.ScanAllocN + s.BoxAllocN == 0) return;
            sb.Append("｜分段配置：");
            bool first = true;
            if (s.RecAllocN > 0)
            {
                first = false;
                sb.Append(rec).Append(" 每次 ").Append(F(s.RecAllocKb, 1)).Append(" KB（最多 ").Append(F(s.RecAllocMaxKb, 1)).Append(" KB）");
            }
            if (s.ScanAllocN > 0)
            {
                if (!first) sb.Append("、");
                first = false;
                sb.Append("全店重建 每次 ").Append(F(s.ScanAllocKb, 1)).Append(" KB");
            }
            if (s.BoxAllocN > 0)
            {
                if (!first) sb.Append("、");
                sb.Append("箱子更新 每次 ").Append(F(s.BoxAllocKb, 1)).Append(" KB");
            }
        }

        /// <summary>
        /// 儲存區視窗（量測版才取樣，WinSamples 是 0 不寫）：「｜可移動視窗 3 個、浮動 2 個」；這段中途變過時寫範圍與「（中途變過）」：
        /// 「｜可移動視窗 3 個、浮動 0～2 個（中途變過）」。浮動＝在 UIFamilyLayer 的浮動畫布底下。
        /// </summary>
        internal static void AppendWindows(StringBuilder sb, PeriodSummary s)
        {
            if (s.WinSamples == 0) return;
            sb.Append("｜可移動視窗 ");
            AppendRange(sb, s.MovableMin, s.MovableMax);
            sb.Append(" 個、浮動 ");
            AppendRange(sb, s.FloatMin, s.FloatMax);
            sb.Append(" 個");
            if (s.MovableMin != s.MovableMax || s.FloatMin != s.FloatMax) sb.Append("（中途變過）");
        }

        static void AppendRange(StringBuilder sb, int min, int max)
        {
            sb.Append(min);
            if (max != min) sb.Append('～').Append(max);
        }

        /// <summary>log 裡全店快照重建的原因名稱。「超過 10 秒」的 10 是 SnapshotRule.MaxAge（離線測試核對）。</summary>
        internal static string ScanReasonName(ScanReason r) => r switch
        {
            ScanReason.First => "第一次",
            ScanReason.ItemsMoved => "物品變動",
            ScanReason.GameEvent => "遊戲事件",
            ScanReason.Ownership => "擁有權",
            ScanReason.PowerService => "電力服務",
            ScanReason.Reactor => "反應爐升級",
            ScanReason.FishDeath => "魚死亡",
            ScanReason.TooOld => "超過 10 秒",
            _ => r.ToString(),
        };

        /// <summary>
        /// 開始顯示的那一幀（建標籤）。按下那一幀只重建快照、下一幀才重算時（Deferred）先寫按下那一幀做的事與那一幀共，
        /// 再接「｜按下的下一幀：」寫重算、擺位置、那一幀共（AppendPreFrame）；數量與畫標籤細項照舊接在最後（都是重算那一幀的）。
        /// 配置分段讀得到時「那一幀共 X ms」後面接「（mod 配置 Y KB）」：那一幀 Runner.Tick 配置的。
        /// </summary>
        internal static string Press(PressSummary p)
        {
            var sb = new StringBuilder("效能｜按下（");
            sb.Append(PerfModes.Name(p.Mode)).Append("）：");
            if (p.Deferred)
            {
                AppendPreFrame(sb, p);
                sb.Append("｜按下的下一幀：");
            }
            if (p.HasRecompute)
            {
                sb.Append("重算 ").Append(F(p.RecMs, 2)).Append(" ms（找節點 ").Append(F(p.FindMs, 2)).Append("、讀物品 ").Append(F(p.ReadMs, 2));
                AppendOfWhich(sb, p.HasScan, p.ScanMs, p.HasBoxUpdate, p.BoxUpdMs);
                sb.Append("、畫標籤 ").Append(F(p.PutMs, 2)).Append("、收尾 ").Append(F(p.FinishMs, 2)).Append("）");
            }
            else sb.Append("重算 沒做");
            sb.Append("，擺位置 ");
            if (double.IsNaN(p.PosMs)) sb.Append("不做");
            else sb.Append(F(p.PosMs, 2)).Append(" ms");
            sb.Append("，那一幀共 ").Append(F(p.FrameMs, 2)).Append(" ms");
            if (p.HasAlloc) sb.Append("（mod 配置 ").Append(F(p.AllocKb, 1)).Append(" KB）");
            sb.Append("｜節點 ").Append(p.Nodes).Append("、物品 ").Append(p.Items).Append("、標籤 ").Append(p.Labels);
            if (p.HasRecompute && p.Detail != null)
            {
                AppendPutDetail(sb, p.Detail, p.PutMs);
                sb.Append("｜那一幀其餘 ").Append(F(RestOfFrameMs(p), 2)).Append(" ms");
            }
            return sb.ToString();
        }

        /// <summary>
        /// 按下那一幀先做的事：「先重建全店 5.12 ms（物品變動；清單 2.00、會跑的 0.10、充電表 1.00、機器狀態 1.80、箱子 0.22），那一幀共 10.50 ms」
        /// 或「先更新箱子 1.20 ms（機器狀態 1.00、箱子 0.20），那一幀共 8.00 ms」。
        /// </summary>
        static void AppendPreFrame(StringBuilder sb, PressSummary p)
        {
            if (p.PreScan.Built)
            {
                var t = p.PreScan;
                sb.Append("先重建全店 ").Append(F(t.TotalMs, 2)).Append(" ms（").Append(ScanReasonName(t.Reason)).Append("；清單 ").Append(F(t.ListMs, 2))
                    .Append("、會跑的 ").Append(F(t.RunsMs, 2)).Append("、充電表 ").Append(F(t.ChargesMs, 2))
                    .Append("、機器狀態 ").Append(F(t.StatusMs, 2)).Append("、箱子 ").Append(F(t.BoxMs, 2)).Append("）");
            }
            else
            {
                var b = p.PreBox;
                sb.Append("先更新箱子 ").Append(F(b.TotalMs, 2)).Append(" ms（機器狀態 ").Append(F(b.StatusMs, 2)).Append("、箱子 ").Append(F(b.BoxMs, 2)).Append("）");
            }
            sb.Append("，那一幀共 ").Append(F(p.PreFrameMs, 2)).Append(" ms");
            if (p.HasAlloc) sb.Append("（mod 配置 ").Append(F(p.PreAllocKb, 1)).Append(" KB）");
        }

        /// <summary>
        /// 「那一幀其餘」＝那一幀共 − 重算 − 擺位置（「不做」時當 0）：mod 自己計時量不到的那一塊（審查後補）。TMP 的 OnEnable、改字只標記 dirty，
        /// 真正的網格重建（OnPreRenderCanvas 裡的 ParseInputText、GenerateTextMesh）與畫布重建延後到這一幀 Unity 重建 Canvas 時才做，都在這裡；
        /// 另外還有遊戲自己這一幀的工作與同一幀寫「沒按」那一行。可以是負的（照寫）。先重建時是重算那一幀的。
        /// </summary>
        internal static double RestOfFrameMs(PressSummary p) => p.FrameMs - p.RecMs - (double.IsNaN(p.PosMs) ? 0 : p.PosMs);

        /// <summary>
        /// 「按下」那一行最後的畫標籤細項與收尾細項（perf 標記時才有）。「其他」＝畫標籤（putMs）− 顯示 − 重排 − 新建 − 擺位置：
        /// 量測的時間戳本身有誤差，「其他」小於 0 時照寫。同一個物品、換了物品後面括號是標籤、圖示組各幾個。
        /// </summary>
        internal static void AppendPutDetail(StringBuilder sb, PutDetail d, double putMs)
        {
            double enable = d.Ms(d.EnableTicks), relayout = d.Ms(d.RelayoutTicks), created = d.Ms(d.NewTicks), place = d.Ms(d.PlaceTicks);
            sb.Append("｜畫標籤細項：顯示 ").Append(F(enable, 2)).Append(" ms（圖層開 ").Append(d.LayersOn)
                .Append("、框開 ").Append(d.BoxesOn).Append("、關 ").Append(d.BoxesOff)
                .Append("、圖示組開 ").Append(d.IconsOn).Append("、關 ").Append(d.IconsOff).Append("）");
            sb.Append("、重排 ").Append(F(relayout, 2)).Append(" ms（資訊框 ").Append(d.InfoRelayout).Append("、名稱框 ").Append(d.NameRelayout)
                .Append("、圖示 ").Append(d.IconRelayout).Append("）");
            sb.Append("、沿用（資訊框 ").Append(d.InfoKept).Append("、名稱框 ").Append(d.NameKept).Append("、圖示 ").Append(d.IconKept).Append("）");
            sb.Append("、新建 ").Append(d.NewCount).Append(" 個 ").Append(F(created, 2)).Append(" ms");
            sb.Append("、擺位置（重算裡）").Append(F(place, 2)).Append(" ms");
            sb.Append("、其他 ").Append(F(putMs - enable - relayout - created - place, 2)).Append(" ms");
            sb.Append("；同一個物品 ").Append(d.SameLabels + d.SameIcons).Append("（標籤 ").Append(d.SameLabels).Append("、圖示組 ").Append(d.SameIcons).Append("）")
                .Append("、換了物品 ").Append(d.OtherLabels + d.OtherIcons).Append("（標籤 ").Append(d.OtherLabels).Append("、圖示組 ").Append(d.OtherIcons).Append("）");
            sb.Append("｜收尾細項：藏起來 ").Append(F(d.Ms(d.EndTicks), 2)).Append(" ms（框 ").Append(d.EndBoxesOff).Append("、圖示組 ").Append(d.EndIconsOff)
                .Append("、圖層 ").Append(d.EndLayersOff).Append("）");
        }

        /// <summary>
        /// 剛結束的「顯示中」那一段。重算不含開始那一次（記在「按下」那行）。有重建全店時重算那段後面接全店那段（AppendScan）、
        /// 有箱子更新時接箱子更新那段；擺位置後面接我們的遮罩（量測版），GC 後面接配置分段與儲存區視窗（有才寫）。
        /// </summary>
        internal static string Held(PeriodSummary s, HideMode mode)
        {
            var sb = new StringBuilder("效能｜按住 ");
            sb.Append(F(s.Seconds, 1)).Append(" 秒（").Append(PerfModes.Name(mode)).Append("）：");
            AppendFrames(sb, s);
            sb.Append("｜重算 ").Append(s.Recomputes).Append(" 次");
            if (s.Recomputes > 0)
            {
                sb.Append("，平均 ").Append(F(s.RecAvg, 2)).Append(" ms");
                AppendParts(sb, s);
                sb.Append("，最慢 ").Append(F(s.RecMax, 2)).Append(" ms");
            }
            AppendScan(sb, s);
            AppendBoxUpdates(sb, s);
            sb.Append("｜擺位置 ");
            if (s.PosFrames > 0) sb.Append("每幀 ").Append(F(s.PosAvg, 3)).Append(" ms，最慢 ").Append(F(s.PosMax, 3)).Append(" ms");
            else sb.Append("不做");
            AppendMask(sb, s);
            sb.Append("｜mod 每幀 ").Append(F(s.ModAvg, 3)).Append(" ms，最慢 ").Append(F(s.ModMax, 3)).Append(" ms");
            AppendGc(sb, s);
            AppendAllocSplit(sb, s, "重算");
            AppendWindows(sb, s);
            sb.Append("｜節點 ").Append(s.Nodes).Append("、物品 ").Append(s.Items).Append("、標籤 ").Append(s.Labels);
            AppendCounters(sb, s);
            return sb.ToString();
        }

        static void AppendFrames(StringBuilder sb, PeriodSummary s)
        {
            sb.Append(s.Frames).Append(" 幀");
            if (s.Frames == 0) return;
            sb.Append("，平均 ").Append(F(s.AvgMs, 2)).Append(" ms（").Append(F(s.Fps, 1)).Append(" FPS），95% 在 ").Append(F(s.P95Ms, 2)).Append(" ms 內");
            if (s.P95Only > 0) sb.Append("（只算前 ").Append(s.P95Only).Append(" 幀）");
            sb.Append("，最慢 ").Append(F(s.MaxMs, 2)).Append(" ms");
        }

        static void AppendGc(StringBuilder sb, PeriodSummary s) =>
            sb.Append("｜GC ").Append(s.Gc).Append(" 次、配置 ").Append(F(s.AllocKb, 0)).Append(" KB（")
                .Append(s.AllocByRecorder ? "ProfilerRecorder" : "Mono 堆積取樣，可能少算").Append("）");

        /// <summary>Unity 內建的計數：讀得到的才寫，主執行緒是奈秒換成毫秒。</summary>
        static void AppendCounters(StringBuilder sb, PeriodSummary s)
        {
            bool first = true;
            for (int i = 0; i < s.Counters.Length; i++)
            {
                double v = s.Counters[i];
                if (double.IsNaN(v)) continue;
                sb.Append(first ? "｜" : "、");
                first = false;
                var c = (PerfCounter)i;
                sb.Append(CounterName(c)).Append(" 每幀 ");
                if (c == PerfCounter.MainThread) sb.Append(F(v / 1e6, 2)).Append(" ms");
                else sb.Append(F(v, 1));
            }
        }

        internal static string CounterName(PerfCounter c) => c switch
        {
            PerfCounter.MainThread => "主執行緒",
            PerfCounter.DrawCalls => "draw call",
            PerfCounter.Batches => "batch",
            _ => "SetPass",
        };
    }

    /// <summary>
    /// 兩種找法核對的共用部分（比兩邊要畫的物品、列描述）：資料端找法核對（DataFindCheck）與全店核對（StoreCheck）用。
    /// 決定 75 的「找節點核對」（從場景根物件往下對 FindObjectsOfType）2026-12-04 拿掉（早就核對完），它的一行 log（Line）跟著拿掉。
    /// 不碰 Unity，離線測試測。
    /// </summary>
    static class FindCheck
    {
        /// <summary>log 裡每一邊最多列幾個物品。</summary>
        internal const int ListMax = 5;

        /// <summary>a 裡有、other 裡沒有的，照 a 的順序放進 only（先清掉）。</summary>
        internal static void Missing<T>(List<T> a, HashSet<T> other, List<T> only)
        {
            only.Clear();
            foreach (var x in a)
                if (!other.Contains(x)) only.Add(x);
        }

        /// <summary>
        /// 兩邊要畫的物品一樣：數量一樣（新的那邊重複找到同一個時數量會多），而且兩邊都沒有對方沒有的。
        /// </summary>
        internal static bool SameItems(int newItems, int oldItems, int onlyNew, int onlyOld) =>
            newItems == oldItems && onlyNew == 0 && onlyOld == 0;

        /// <summary>「：a、b、c」，多的寫「…」（資料端找法核對 DataFindCheck 也用）。</summary>
        internal static void AppendList(StringBuilder sb, IList<string> list, int count)
        {
            if (count == 0 || list == null || list.Count == 0) return;
            sb.Append("：");
            for (int i = 0; i < list.Count && i < ListMax; i++)
            {
                if (i > 0) sb.Append("、");
                sb.Append(list[i]);
            }
            if (count > Math.Min(list.Count, ListMax)) sb.Append("…");
        }

        /// <summary>一個物品的描述：identifier 與它往上第一個 Canvas 的名稱（沒有 Canvas 寫「沒有 Canvas」）。</summary>
        internal static string Describe(string identifier, string canvas) =>
            canvas == null ? $"{identifier}（沒有 Canvas）" : $"{identifier}（{canvas}）";
    }

    /// <summary>
    /// 資料端找法的計數：ItemReader.FindItemsByData 走的時候填。正式的找法（ItemReader.VisibleItems）每輪用一份記走了幾個節點
    /// （效能 log 的「節點」，Walked）；資料端找法核對（ItemReader.CheckDataFind，DataFindCheck.Line 組成一行 log）另外一份，再填兩種找法的時間與比對。
    /// 毫秒。各自建一個、重複用（Clear）。「Cur」是舊的找法（從場景的根物件往下；以前是正式的找法，欄位名稱照舊）。
    /// </summary>
    sealed class DataFindStats
    {
        /// <summary>兩種找法各花的時間；舊的找法看了幾個節點。</summary>
        internal double DataMs, CurMs;
        /// <summary>兩段各自期間發生的 GC 次數（GC.CollectionCount(0) 的前後差）：有發生時那一段的時間含 GC，log 註明。</summary>
        internal int DataGc, CurGc;
        internal int CurNodes;
        /// <summary>起點：GraphHandler.windowGraphNodeRoots 幾個、WindowsHandler 的 visibleWindows 幾個（兩邊重複的照算）。</summary>
        internal int Roots, Visible;
        /// <summary>
        /// 走了幾個：視窗、儲存區（有畫面而且開著的，和沒有畫面的 GraphNodeStorage）、剪掉的儲存區（handler 沒了或沒開，整支跳過）、
        /// 物品（GameItem，要不要畫都算）、叫了幾次 children（每次 new 一個清單，配置量的參考；物品與遊戲的視窗直接走屬性、不叫它）、
        /// handler 已銷毀而跳過的視窗。
        /// </summary>
        internal int Windows, Storages, Pruned, Items, ChildrenCalls, DeadWindows;
        /// <summary>要畫的物品：資料端、舊的找法各找到幾個；各自多的幾個；資料端重複找到幾個（照理是 0：走過的記在集合裡）。</summary>
        internal int DataItems, CurItems, OnlyCurCount, OnlyDataCount, Duplicates;

        /// <summary>走過的節點數（每個只走一次：視窗、儲存區、剪掉的儲存區、物品、跳過的已銷毀視窗）：正式的找法的「節點」。</summary>
        internal int Walked => Windows + Storages + Pruned + Items + DeadWindows;

        internal void Clear()
        {
            DataMs = CurMs = 0;
            DataGc = CurGc = 0;
            CurNodes = Roots = Visible = 0;
            Windows = Storages = Pruned = Items = ChildrenCalls = DeadWindows = 0;
            DataItems = CurItems = OnlyCurCount = OnlyDataCount = Duplicates = 0;
        }
    }

    /// <summary>
    /// 資料端找法核對（除錯模式：debug 或 perf 標記）：放開鍵的那一幀，從遊戲的資料（視窗、儲存區、物品的父子關係）往下找要畫的物品
    /// （是正式的找法），和舊的找法（從各場景的根物件往下找節點，出錯時的退路）比，組一行 log。
    /// 碰遊戲的部分在 ItemReader.CheckDataFind；這裡不碰 Unity，離線測試測。
    /// 一致、不一致的行開頭都是「效能｜資料端找法核對：」，方便 grep。比的規則照 FindCheck.SameItems：資料端是「新」的那邊。
    /// 決定 396 時舊的找法還是正式的，log 寫「現在的找法」；決定 399 換過來以後改寫「舊的找法」。
    /// </summary>
    static class DataFindCheck
    {
        internal static bool Same(DataFindStats s) =>
            FindCheck.SameItems(s.DataItems, s.CurItems, s.OnlyDataCount, s.OnlyCurCount) && s.Duplicates == 0;

        /// <summary>onlyCur／onlyData：兩邊各自多的前幾個的描述（FindCheck.Describe；一致時是 null）。</summary>
        internal static string Line(DataFindStats s, IList<string> onlyCur, IList<string> onlyData)
        {
            var sb = new StringBuilder("效能｜資料端找法核對：");
            if (Same(s)) sb.Append("一致（物品 ").Append(s.DataItems).Append("）");
            else
            {
                sb.Append("不一致：物品 資料端 ").Append(s.DataItems).Append("、舊的找法 ").Append(s.CurItems);
                sb.Append("；舊的找法有、資料端沒有的 ").Append(s.OnlyCurCount).Append(" 個");
                FindCheck.AppendList(sb, onlyCur, s.OnlyCurCount);
                sb.Append("；資料端有、舊的找法沒有的 ").Append(s.OnlyDataCount).Append(" 個");
                FindCheck.AppendList(sb, onlyData, s.OnlyDataCount);
                if (s.Duplicates > 0) sb.Append("；資料端重複找到 ").Append(s.Duplicates).Append(" 個");
            }
            sb.Append("｜資料端 ").Append(PerfLog.F(s.DataMs, 2)).Append(" ms");
            AppendGc(sb, s.DataGc);
            sb.Append("（起點 視窗根 ").Append(s.Roots).Append("、開著的視窗 ").Append(s.Visible)
                .Append("，走了視窗 ").Append(s.Windows).Append("、儲存區 ").Append(s.Storages).Append("、剪掉 ").Append(s.Pruned)
                .Append("、物品 ").Append(s.Items).Append("，children ").Append(s.ChildrenCalls).Append(" 次");
            if (s.DeadWindows > 0) sb.Append("，跳過已銷毀的視窗 ").Append(s.DeadWindows);
            sb.Append("）｜舊的找法 ").Append(PerfLog.F(s.CurMs, 2)).Append(" ms");
            AppendGc(sb, s.CurGc);
            sb.Append("（節點 ").Append(s.CurNodes).Append("）");
            return sb.ToString();
        }

        /// <summary>那一段期間有 GC 時接「（含 GC N 次）」：時間被 GC 拉長了，比兩種找法時不能直接比。</summary>
        static void AppendGc(StringBuilder sb, int gc)
        {
            if (gc > 0) sb.Append("（含 GC ").Append(gc).Append(" 次）");
        }
    }

    /// <summary>
    /// 全店核對一次的結果（StoreScan.Check 從遊戲讀、比對後填，StoreCheck.Line 組成一行 log）。毫秒、秒。
    /// 描述的清單只放前 FindCheck.ListMax 個（…Count 是全部幾個），只在有差的時候才加字串。只在除錯模式建一個、重複用（Clear）。
    /// </summary>
    sealed class StoreCheckData
    {
        // 重新算一次（五個部分全部建：清單、會跑的、充電表、全店每台機器的狀態圖示、箱子）
        internal int ListCount, ChargeCount, MachineCount, BoxCount;
        internal double ListMs, RunsMs, ChargesMs, StatusMs, BoxMs;

        /// <summary>
        /// 有快照（StoreSnapshot.Current）；沒有時只寫重新算一次的時間。SnapshotAge：快照是幾秒前建的。
        /// MovedSince、EventSince、OwnedSince、PowerSince、ReactorSince、FishSince：快照建好之後物品進出過、遊戲事件來過、擁有權變過、電力服務的勾選變了、
        /// 反應爐升級過、活魚死過（還沒輪到重建，下一次用到全店時會重建）。
        /// BoxAge：快照的箱子兩段是幾秒前另外更新的（沒另外更新過是 NaN，不寫）。
        /// SnapshotNoBoxes：快照照設定沒建機器狀態與箱子兩段，機器狀態與箱子不比。
        /// </summary>
        internal bool HasSnapshot;
        internal double SnapshotAge;
        internal bool MovedSince, EventSince, OwnedSince, PowerSince, ReactorSince, FishSince;
        internal double BoxAge = double.NaN;
        internal bool SnapshotNoBoxes;

        /// <summary>清單：兩邊各自多的。</summary>
        internal int OldListCount, ListOnlyOldCount, ListOnlyNewCount;
        internal readonly List<string> ListOnlyOld = new List<string>(), ListOnlyNew = new List<string>();

        /// <summary>充電表：只在一邊的電池、兩邊都有但早充或全部不同的電池。</summary>
        internal int OldChargeCount, ChargeOnlyOldCount, ChargeOnlyNewCount, ChargeChangedCount;
        internal readonly List<string> ChargeOnlyOld = new List<string>(), ChargeOnlyNew = new List<string>(), ChargeChanged = new List<string>();

        /// <summary>機器狀態：新清單裡的每台機器，新算的和快照存的不同（快照裡沒有那台的狀態也算）。</summary>
        internal int MachineChangedCount;
        internal readonly List<string> MachineChanged = new List<string>();

        /// <summary>箱子：只在一邊的箱子、兩邊都有但台數不同的箱子（照充電表）。</summary>
        internal int OldBoxCount, BoxOnlyOldCount, BoxOnlyNewCount, BoxChangedCount;
        internal readonly List<string> BoxOnlyOld = new List<string>(), BoxOnlyNew = new List<string>(), BoxChanged = new List<string>();

        internal void Clear()
        {
            ListCount = ChargeCount = MachineCount = BoxCount = 0;
            ListMs = RunsMs = ChargesMs = StatusMs = BoxMs = 0;
            HasSnapshot = false;
            SnapshotAge = 0;
            MovedSince = EventSince = OwnedSince = PowerSince = ReactorSince = FishSince = false;
            BoxAge = double.NaN;
            SnapshotNoBoxes = false;
            OldListCount = ListOnlyOldCount = ListOnlyNewCount = 0;
            OldChargeCount = ChargeOnlyOldCount = ChargeOnlyNewCount = ChargeChangedCount = 0;
            MachineChangedCount = 0;
            OldBoxCount = BoxOnlyOldCount = BoxOnlyNewCount = BoxChangedCount = 0;
            ListOnlyOld.Clear();
            ListOnlyNew.Clear();
            ChargeOnlyOld.Clear();
            ChargeOnlyNew.Clear();
            ChargeChanged.Clear();
            MachineChanged.Clear();
            BoxOnlyOld.Clear();
            BoxOnlyNew.Clear();
            BoxChanged.Clear();
        }

        /// <summary>描述只留前 ListMax 個（多的只算數，log 寫「…」）。</summary>
        internal static void AddDesc(List<string> list, string desc)
        {
            if (list.Count < FindCheck.ListMax) list.Add(desc);
        }
    }

    /// <summary>
    /// 全店核對（只在除錯模式）：放開鍵的那一幀重新算一份全店資料（清單、會跑的、充電表，和全店每台機器的狀態圖示、箱子），
    /// 和現在的全店快照（StoreSnapshot.Current）比，組一行 log。重新算一次的時間就是快照重建一次大概要多久。
    /// 碰遊戲的部分在 StoreScan.Check；這裡是不碰 Unity 的比對與組字串，離線測試測。三種行開頭都是「效能｜全店核對：」，方便 grep。
    /// </summary>
    static class StoreCheck
    {
        /// <summary>
        /// 兩份表的差：只在 a 的 key（onlyA）、只在 b 的（onlyB）、兩邊都有但 same 說不一樣的（changed，照 a 的順序）。三個清單先清掉。
        /// </summary>
        internal static void MapDiff<TKey, TValue>(Dictionary<TKey, TValue> a, Dictionary<TKey, TValue> b, Func<TValue, TValue, bool> same,
            List<TKey> onlyA, List<TKey> onlyB, List<TKey> changed)
        {
            onlyA.Clear();
            onlyB.Clear();
            changed.Clear();
            foreach (var kv in a)
            {
                if (!b.TryGetValue(kv.Key, out var other)) onlyA.Add(kv.Key);
                else if (!same(kv.Value, other)) changed.Add(kv.Key);
            }
            foreach (var kv in b)
                if (!a.ContainsKey(kv.Key)) onlyB.Add(kv.Key);
        }

        /// <summary>一顆電池的充電不同：「energy_credit_ext 早充 0、全部 0 → 2、2」（舊的 → 新的）。</summary>
        internal static string ChargeText(string identifier, long oldEarly, long oldTotal, long newEarly, long newTotal) =>
            $"{identifier} 早充 {oldEarly}、全部 {oldTotal} → {newEarly}、{newTotal}";

        /// <summary>一台機器的狀態圖示不同：「purifier 閒置 → 警告」（快照的 → 新的）。</summary>
        internal static string StatusText(string identifier, ItemStatus old, ItemStatus fresh) => $"{identifier} {old} → {fresh}";

        /// <summary>快照裡沒有這台機器的狀態（快照建的時候不在清單裡、或讀壞了）：「purifier 沒有 → 警告」。</summary>
        internal static string MissingStatusText(string identifier, ItemStatus fresh) => $"{identifier} 沒有 → {fresh}";

        /// <summary>一個箱子裡的機器的台數不同：「machine_bay 警告 1、閒置 0、完成 2（3 台）→ 警告 0、閒置 1、完成 2（3 台）」（快照的 → 新的）。</summary>
        internal static string BoxText(string identifier, BoxSummary old, BoxSummary fresh) => $"{identifier} {old}→ {fresh}";

        internal static bool ListSame(StoreCheckData d) =>
            FindCheck.SameItems(d.ListCount, d.OldListCount, d.ListOnlyNewCount, d.ListOnlyOldCount);

        internal static bool ChargesSame(StoreCheckData d) =>
            d.ChargeCount == d.OldChargeCount && d.ChargeOnlyOldCount == 0 && d.ChargeOnlyNewCount == 0 && d.ChargeChangedCount == 0;

        internal static bool MachinesSame(StoreCheckData d) => d.MachineChangedCount == 0;

        internal static bool BoxesSame(StoreCheckData d) =>
            d.BoxCount == d.OldBoxCount && d.BoxOnlyOldCount == 0 && d.BoxOnlyNewCount == 0 && d.BoxChangedCount == 0;

        /// <summary>
        /// 核對結果的一行 log：
        /// - 還沒有快照（換場景以後畫面上一直沒有機器、電池，沒有一輪用到全店）：「還沒有快照（換場景以後還沒用到全店），只量重新算一次：…」。
        /// - 四類都一樣：「一致（清單 N、充電表 N、機器 N、箱子 N；快照 X 秒前）｜重新算一次：…」。快照照設定沒建機器狀態與箱子（SnapshotNoBoxes）時
        ///   只比清單與充電表：「一致（清單 N、充電表 N；快照沒建機器狀態與箱子（照設定畫不出箱子的圖示）；快照 X 秒前）」，不一致的那行也不列這兩類，
        ///   括號裡接「，快照沒建機器狀態與箱子」。
        /// - 有不一樣的：「不一致（快照 X 秒前）：」後面只列有差的那類，最後「｜重新算一次：…」。
        /// 「快照 X 秒前」後面接「，已超過 10 秒」、「，箱子 X 秒前更新」與「，之後物品變動過、有遊戲事件…」（AppendAge）：快照建好之後又有變化、
        /// 還沒輪到重建（下一次用到全店時會重建），分得出不一致是「還沒輪到重建」還是「漏了」。
        /// </summary>
        internal static string Line(StoreCheckData d)
        {
            var sb = new StringBuilder("效能｜全店核對：");
            if (!d.HasSnapshot)
            {
                sb.Append("還沒有快照（換場景以後還沒用到全店），只量重新算一次：清單 ").Append(d.ListCount).Append(" 個 ").Append(PerfLog.F(d.ListMs, 2))
                    .Append(" ms、會跑的 ").Append(PerfLog.F(d.RunsMs, 2)).Append(" ms、充電表 ").Append(d.ChargeCount).Append(" 顆 ")
                    .Append(PerfLog.F(d.ChargesMs, 2)).Append(" ms、");
                AppendStatusTime(sb, d);
                return sb.ToString();
            }
            bool listDiff = !ListSame(d);
            bool chargeDiff = !ChargesSame(d);
            // 快照照設定沒建機器狀態與箱子：那兩類不比、不算不一致
            bool machineDiff = !d.SnapshotNoBoxes && !MachinesSame(d);
            bool boxDiff = !d.SnapshotNoBoxes && !BoxesSame(d);
            if (!listDiff && !chargeDiff && !machineDiff && !boxDiff)
            {
                sb.Append("一致（清單 ").Append(d.ListCount).Append("、充電表 ").Append(d.ChargeCount);
                if (d.SnapshotNoBoxes) sb.Append("；快照沒建機器狀態與箱子（照設定畫不出箱子的圖示）");
                else sb.Append("、機器 ").Append(d.MachineCount).Append("、箱子 ").Append(d.BoxCount);
                sb.Append("；");
                AppendAge(sb, d);
                sb.Append("）");
            }
            else
            {
                sb.Append("不一致（");
                AppendAge(sb, d);
                if (d.SnapshotNoBoxes) sb.Append("，快照沒建機器狀態與箱子");
                sb.Append("）：");
                bool first = true;
                if (listDiff)
                {
                    first = false;
                    sb.Append("清單 舊 ").Append(d.OldListCount).Append("、新 ").Append(d.ListCount)
                        .Append("，舊的有、新的沒有的 ").Append(d.ListOnlyOldCount).Append(" 個");
                    AppendList(sb, d.ListOnlyOld, d.ListOnlyOldCount);
                    sb.Append("，新的有、舊的沒有的 ").Append(d.ListOnlyNewCount).Append(" 個");
                    AppendList(sb, d.ListOnlyNew, d.ListOnlyNewCount);
                }
                if (chargeDiff)
                {
                    if (!first) sb.Append("；");
                    first = false;
                    sb.Append("充電表 舊 ").Append(d.OldChargeCount).Append("、新 ").Append(d.ChargeCount).Append(" 顆");
                    // 只在一邊的、不同的：有才寫（兩邊數量一樣、只有值不同時不寫兩個「0 顆」）
                    if (d.ChargeOnlyOldCount > 0)
                    {
                        sb.Append("，舊的有、新的沒有的 ").Append(d.ChargeOnlyOldCount).Append(" 顆");
                        AppendList(sb, d.ChargeOnlyOld, d.ChargeOnlyOldCount);
                    }
                    if (d.ChargeOnlyNewCount > 0)
                    {
                        sb.Append("，新的有、舊的沒有的 ").Append(d.ChargeOnlyNewCount).Append(" 顆");
                        AppendList(sb, d.ChargeOnlyNew, d.ChargeOnlyNewCount);
                    }
                    if (d.ChargeChangedCount > 0)
                    {
                        sb.Append("，不同的 ").Append(d.ChargeChangedCount).Append(" 顆");
                        AppendList(sb, d.ChargeChanged, d.ChargeChangedCount);
                    }
                }
                if (machineDiff)
                {
                    if (!first) sb.Append("；");
                    first = false;
                    sb.Append("機器狀態 不同的 ").Append(d.MachineChangedCount).Append(" 台");
                    AppendList(sb, d.MachineChanged, d.MachineChangedCount);
                }
                if (boxDiff)
                {
                    if (!first) sb.Append("；");
                    first = false;
                    // 照充電表：只在一邊的、不同的，有才寫
                    sb.Append("箱子 舊 ").Append(d.OldBoxCount).Append("、新 ").Append(d.BoxCount).Append(" 個");
                    if (d.BoxOnlyOldCount > 0)
                    {
                        sb.Append("，舊的有、新的沒有的 ").Append(d.BoxOnlyOldCount).Append(" 個");
                        AppendList(sb, d.BoxOnlyOld, d.BoxOnlyOldCount);
                    }
                    if (d.BoxOnlyNewCount > 0)
                    {
                        sb.Append("，新的有、舊的沒有的 ").Append(d.BoxOnlyNewCount).Append(" 個");
                        AppendList(sb, d.BoxOnlyNew, d.BoxOnlyNewCount);
                    }
                    if (d.BoxChangedCount > 0)
                    {
                        sb.Append("，不同的 ").Append(d.BoxChangedCount).Append(" 個");
                        AppendList(sb, d.BoxChanged, d.BoxChangedCount);
                    }
                }
            }
            sb.Append("｜重新算一次：清單 ").Append(PerfLog.F(d.ListMs, 2)).Append(" ms、會跑的 ").Append(PerfLog.F(d.RunsMs, 2))
                .Append(" ms、充電表 ").Append(PerfLog.F(d.ChargesMs, 2)).Append(" ms、");
            AppendStatusTime(sb, d);
            return sb.ToString();
        }

        /// <summary>
        /// 「快照 X 秒前」。已經放了 SnapshotRule.MaxAge 秒以上時接「，已超過 10 秒」：例如按著鍵把畫面移到沒有機器的地方好幾秒再放開，
        /// 這段時間沒有一輪用到全店、快照沒重建，下一次用到時會照「超過 10 秒」重建，不是漏了。
        /// 箱子兩段另外更新過時接「，箱子 X 秒前更新」。之後又有變化（還沒輪到重建）時再接「，之後」與是哪幾種
        /// （物品變動過、有遊戲事件、擁有權變過、電力服務變過、反應爐升級過、魚死過，照這個順序、用「、」接）。
        /// 判斷用實際的秒數（和重建的判斷一樣），所以 9.96 秒寫成「10.0 秒前」時不接。
        /// </summary>
        static void AppendAge(StringBuilder sb, StoreCheckData d)
        {
            sb.Append("快照 ").Append(PerfLog.F(d.SnapshotAge, 1)).Append(" 秒前");
            if (d.SnapshotAge >= SnapshotRule.MaxAge) sb.Append("，已超過 ").Append(PerfLog.F(SnapshotRule.MaxAge, 0)).Append(" 秒");
            if (!double.IsNaN(d.BoxAge)) sb.Append("，箱子 ").Append(PerfLog.F(d.BoxAge, 1)).Append(" 秒前更新");
            bool first = true;
            AppendSince(sb, d.MovedSince, "物品變動過", ref first);
            AppendSince(sb, d.EventSince, "有遊戲事件", ref first);
            AppendSince(sb, d.OwnedSince, "擁有權變過", ref first);
            AppendSince(sb, d.PowerSince, "電力服務變過", ref first);
            AppendSince(sb, d.ReactorSince, "反應爐升級過", ref first);
            AppendSince(sb, d.FishSince, "魚死過", ref first);
        }

        static void AppendSince(StringBuilder sb, bool on, string what, ref bool first)
        {
            if (!on) return;
            sb.Append(first ? "，之後" : "、").Append(what);
            first = false;
        }

        static void AppendStatusTime(StringBuilder sb, StoreCheckData d) =>
            sb.Append("機器狀態 ").Append(d.MachineCount).Append(" 台 ").Append(PerfLog.F(d.StatusMs, 2)).Append(" ms、箱子 ").Append(d.BoxCount)
                .Append(" 個 ").Append(PerfLog.F(d.BoxMs, 2)).Append(" ms");

        /// <summary>「：a、b、c」，多的寫「…」（照 FindCheck 的寫法）。</summary>
        static void AppendList(StringBuilder sb, List<string> list, int count)
        {
            if (count == 0 || list.Count == 0) return;
            sb.Append("：");
            for (int i = 0; i < list.Count && i < FindCheck.ListMax; i++)
            {
                if (i > 0) sb.Append("、");
                sb.Append(list[i]);
            }
            if (count > Math.Min(list.Count, FindCheck.ListMax)) sb.Append("…");
        }
    }
}
