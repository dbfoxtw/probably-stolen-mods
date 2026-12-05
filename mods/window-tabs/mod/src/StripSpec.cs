using System;
using System.Collections.Generic;

namespace ProbablyStolenWindowTabs
{
    /// <summary>分頁條這一幀要顯示的內容（Tabs 每幀組好交給 TabStrip.Show）。</summary>
    sealed class StripSpec
    {
        /// <summary>顯示的分頁（物品編號與名稱，照分頁順序；找不到物品的不在裡面）。</summary>
        public List<int> Ids = new List<int>();
        /// <summary>
        /// 分頁的名稱，和 Ids 同樣的順序。不能就地改：2.8.1 起 Tabs 在名稱沒變的幀沿用上一幀算好的同一份清單（LabelMemo），
        /// 要換順序照 ApplyDragState 用 Rules.MoveTo 另做一份。
        /// </summary>
        public List<string> Labels = new List<string>();
        /// <summary>目前那頁在 Ids 裡的位置。</summary>
        public int Active;
        /// <summary>預告分頁插在第幾個前面（-1＝沒有）與它的名稱。</summary>
        public int PreviewAt = -1;
        public string PreviewLabel;
        /// <summary>拖著物品停在上面的分頁（變亮，-1＝沒有）。直接放進分頁時可以是目前那頁（和 Active 相同）。</summary>
        public int Hover = -1;
        /// <summary>正被拖著的分頁（變淡；-1＝沒有）。</summary>
        public int Dim = -1;
        /// <summary>
        /// 在自己的分頁條裡重排時：Ids／Labels 已經是「被拖的那頁移到要放的位置」的順序（它在 Dim），
        /// 這裡記它原本在第幾個，分頁條用來推回原本的順序（判斷滑鼠在不在分頁條上、算插入位置都照原本的）。-1＝不是。
        /// </summary>
        public int LiftedFrom = -1;
        /// <summary>
        /// 這組鎖住了（2.6.0 起）：分頁條的第一格多一個鏈條小分頁。它不是分頁，不在 Ids 裡；
        /// 上面這些位置（Active、PreviewAt、Hover、Dim、LiftedFrom）都照 Ids 算，不算它。
        /// </summary>
        public bool Locked;
        /// <summary>
        /// 分頁條放在視窗左邊（2.8.0 起，設定 TabStripSide）；false＝放上面。
        /// 上面這些位置照樣照 Ids 算，只有排法、畫法、滑鼠位置的換算換方向。
        /// </summary>
        public bool Left;
        /// <summary>
        /// 放左邊時一欄最寬（2.8.0 起，設定 LeftTabMaxWidth）：固定的上限、不看目前的視窗，換分頁時分頁條不跟著跳。
        /// 放上面時不用（照視窗寬度排）。0 以下（沒設）當成預設。
        /// </summary>
        public float LeftMaxWidth;
    }

    /// <summary>
    /// 分頁條上次畫好的內容（2.8.1 起）：TabStrip.Show 每幀拿這一幀的內容逐欄比對，一樣就不重畫。
    /// 2.8.0 以前每幀把所有名稱和十幾個參數組成一個簽名字串再比，分頁條沒變的幀也照樣配一大塊記憶體
    /// （2026-12-05 實機量過：十頁、每頁名字約 200 字的組，第 0 代 GC 次數約三倍）。這裡比對時不配記憶體，內容變了才建新的一份。
    /// 比的欄位和以前的簽名一樣：名稱、目前那頁、預告分頁的位置與名稱、標亮、變淡、重排前的位置、鎖住、放左右、分頁高度、字級、
    /// 寬度上限、配色，放左邊時另含視窗高度（換欄的位置跟著變；放上面時用不到，記 0，視窗高度變了不必重畫）。
    /// 浮點數照以前簽名的格式量化（分頁高度、字級到 0.01，寬度上限、視窗高度到 0.1），小抖動不會變成每幀重畫。
    /// Ids 不在裡面（以前的簽名也沒有）：分頁條每幀照樣換成這一幀的 StripSpec，點分頁時用的是最新的 Ids。
    /// 不碰 Unity，離線測試（mod\verify）直接測。
    /// </summary>
    sealed class StripShown
    {
        readonly string[] _labels;
        readonly int _active, _previewAt, _hover, _dim, _liftedFrom;
        readonly string _previewLabel;
        readonly bool _locked, _left;
        readonly long _h, _fontSize, _maxWidth, _maxHeight;
        readonly string _palette;

        internal StripShown(StripSpec s, float h, float fontSize, float maxWidth, float maxHeight, string palette)
        {
            _labels = s.Labels.ToArray();
            _active = s.Active;
            _previewAt = s.PreviewAt;
            _previewLabel = s.PreviewLabel ?? ""; // 畫的時候 null 當成空字串（TabStrip.Draw），以前的簽名也一樣
            _hover = s.Hover;
            _dim = s.Dim;
            _liftedFrom = s.LiftedFrom;
            _locked = s.Locked;
            _left = s.Left;
            _h = Hundredths(h);
            _fontSize = Hundredths(fontSize);
            _maxWidth = Tenths(maxWidth);
            _maxHeight = s.Left ? Tenths(maxHeight) : 0;
            _palette = palette;
        }

        /// <summary>這一幀的內容和這份一樣（一樣就不重畫）。不配記憶體：名稱逐個比，同一個字串物件時直接算一樣。</summary>
        internal bool Matches(StripSpec s, float h, float fontSize, float maxWidth, float maxHeight, string palette)
        {
            if (s.Active != _active || s.PreviewAt != _previewAt || s.Hover != _hover || s.Dim != _dim || s.LiftedFrom != _liftedFrom ||
                s.Locked != _locked || s.Left != _left) return false;
            if (Hundredths(h) != _h || Hundredths(fontSize) != _fontSize || Tenths(maxWidth) != _maxWidth) return false;
            if ((s.Left ? Tenths(maxHeight) : 0) != _maxHeight) return false;
            if (!string.Equals(palette, _palette, StringComparison.Ordinal)) return false;
            if (!string.Equals(s.PreviewLabel ?? "", _previewLabel, StringComparison.Ordinal)) return false;
            var labels = s.Labels;
            if (labels.Count != _labels.Length) return false;
            for (int i = 0; i < _labels.Length; i++)
            {
                var a = labels[i];
                var b = _labels[i];
                if (!ReferenceEquals(a, b) && !string.Equals(a, b, StringComparison.Ordinal)) return false;
            }
            return true;
        }

        /// <summary>到 0.01（以前簽名的 0.##）。</summary>
        internal static long Hundredths(float v) => Quantize(v, 100.0);

        /// <summary>到 0.1（以前簽名的 0.#）。</summary>
        internal static long Tenths(float v) => Quantize(v, 10.0);

        /// <summary>照 scale 四捨五入成整數。NaN 一律同一個值（照樣算「沒變」），太大的夾到 long 的範圍。</summary>
        static long Quantize(float v, double scale)
        {
            double d = Math.Round(v * scale, MidpointRounding.AwayFromZero);
            if (double.IsNaN(d)) return long.MinValue;
            if (d >= long.MaxValue) return long.MaxValue;
            if (d <= long.MinValue + 1d) return long.MinValue + 1;
            return (long)d;
        }
    }
}
