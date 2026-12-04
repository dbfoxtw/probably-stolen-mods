using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 每個圖層自己的遮罩：圖層（LabelRenderer.GetLayer）一建好、還沒建任何框之前就掛上，框與字最近的 RectMask2D 就變成它
    /// （MaskUtilities.GetRectMaskForClippable 找最近一個開著的），不再算在遊戲儲存區的遮罩底下。
    ///
    /// 為什麼：遊戲儲存區的 RectMask2D 每幀對底下每個開著的 MaskableGraphic 叫 Cull 與 SetClipSoftness（RectMask2D.cs:156-228，不看透明度），
    /// 決定 402 起框藏起來只是透明度 0、物件照樣開著，最重的店按過一次 Tab 之後約 230 個 Graphic 每幀被檢查（第三輪量到 +0.24 ms）。
    /// 掛了自己的遮罩以後：
    /// - 圖層藏著（Active 是 false）時 PerformClipping 直接回去，整個圖層的框都不檢查（藏、顯示只翻一個開關，按下那一幀不變）。
    /// - 常駐時圖層開著（名稱、圖示在畫），藏著的資訊框另外從名單拿掉（Unclip）、顯示時加回來（Reclip），只動我們自己的框。
    ///
    /// 裁切範圍和以前一樣：裁切範圍是一路上所有開著的 RectMask2D 的交集，各自加上自己的 padding（Clipping.cs:15-39），
    /// 我們的 padding 設成每邊 -HugePadding，交集還是遊戲那一格（含遊戲把 padding 設成負一格的「格子外多留一格」，GameGridInventory.cs:160-162）。
    /// softness 照宿主抄（遊戲沒設，通常是 0）。
    /// 上層沒有開著的遮罩時（宿主是視窗根節點，例如機器的格子）不掛（HasMaskAbove）：那時框本來就沒有被任何遮罩檢查，
    /// 掛了反而讓顯示中的框每幀多一次檢查、多一塊裁切範圍（可能多 batch）；不掛就和以前完全一樣（主線驗收時定的）。
    /// 不影響點擊：我們的框本來就不接滑鼠（圖層的 CanvasGroup 擋射線、Image 與 TMP 的 raycastTarget 關著）。
    ///
    /// 要注意的三件（第三件的換代是審查後加的）：
    /// - 上層遮罩開關時，底下的 RectMask2D 不會自己重抓上層清單（RectMask2D.cs:123-139 只通知 IClippable）：每次圖層從藏著變顯示時重抓（Refresh）。
    /// - 加回名單、沒移動的 Graphic 那一幀 Unity 不會重新 Cull（m_ForceClip 那條只對 hasMoved 的叫）：加回來的記在 _pending，
    ///   base.PerformClipping 之後用同一個裁切範圍補叫一次 Cull（CullPending），不會晚一幀出現、也不會露在遮罩外。
    /// - 拿掉的框在換父物件、畫布階層改變、重新啟用時會被 Unity 自己加回最近的遮罩（MaskableGraphic.UpdateClipParent）：
    ///   關掉儲存區視窗再打開、外出回店、遊戲把視窗搬到浮動畫布或搬回去（點視窗、打開設定視窗）都會。那幾種時候我們的遮罩自己也收到同一個回呼
    ///   （OnEnable／OnTransformParentChanged／OnCanvasHierarchyChanged，Unity 對整棵子樹發），世代號（Epoch）加 1；
    ///   LabelRenderer.End 看到圖層的世代號變了，把藏著的框重新拿出來（審查後加的，見 LabelRenderer.Resweep）。
    ///
    /// 量測版（Perf.On）另外把 base.PerformClipping 前後計時、估計檢查了幾個目標，加進 PerfTicks、PerfTargets（Perf.BeginTick 每幀取走）；
    /// 玩家的版本 PerformClipping 只多一個 Perf.On 的判斷，不取時間戳、不配置。
    /// public：Unity 的元件類別照一鍵關窗的 Runner 寫成 public（AddComponent 用）。
    /// </summary>
    public sealed class LabelClipMask : RectMask2D
    {
        /// <summary>每邊外擴多少（padding 設成負的這個值）：比任何畫布的座標大很多，交集一定是上層那一格。</summary>
        internal const float HugePadding = 100000f;

        /// <summary>
        /// 圖層顯示中（LabelRenderer 照圖層的 Shown 設；新建的圖層是顯示中）。false 時跳過每幀的裁切檢查。
        /// </summary>
        internal bool Active = true;

        /// <summary>
        /// 量測版的「照樣檢查」（HideMode.Check）：藏著也不跳過（＝第三輪的成本）。LabelRenderer.SetHideMode 設；
        /// 靜態欄位沒有初始值，玩家的版本一直是 false。
        /// </summary>
        internal static bool CheckWhileHidden;

        /// <summary>
        /// 量測版：這一幀所有我們的遮罩的檢查時間（Stopwatch 的 tick）與檢查的目標數（估計）加起來；Perf.BeginTick 取走、歸零。
        /// 只在 Perf.On 時加；靜態欄位沒有初始值。
        /// </summary>
        internal static long PerfTicks;
        internal static int PerfTargets;

        /// <summary>
        /// 世代號：Unity 可能已經把底下開著的 Graphic 全部加回名單的時候加 1（Renew：啟用、停用、換父物件、畫布階層改變）。
        /// 框拿出名單時記下當時的世代號（LabelRenderer 的 Hideable.UnclipEpoch），不一樣就表示已經被加回去、要重新拿。
        /// </summary>
        internal int Epoch;
        /// <summary>從名單拿出來、還沒加回去的 Graphic 數（量測版估計目標數用；世代號變了就歸 0，所以只算這一代拿出來的）。</summary>
        int _removed;
        /// <summary>量測版：圖層底下開著的 Graphic 要重數（框新建、重算、拿出、加回之後）；_counted 是上次數到的。</summary>
        bool _countDirty = true;
        int _counted;

        /// <summary>剛加回名單、這一幀要補叫 Cull 的 Graphic（CullPending 叫完清掉）。</summary>
        readonly List<MaskableGraphic> _pending = new List<MaskableGraphic>();
        /// <summary>CullPending 算裁切範圍用的上層遮罩清單、重數用的清單（用到時才建、重複用）。</summary>
        List<RectMask2D> _clippers;
        List<MaskableGraphic> _scratch;
        readonly Vector3[] _corners = new Vector3[4];

        /// <summary>
        /// 圖層（t）的上層有沒有開著的 RectMask2D：有才掛我們的遮罩（沒有的話框本來就不被檢查，見類別的說明）。
        /// 只在建圖層時叫一次（遊戲的每個 TreeNodeRender 都有一個平常關著的 RectMask2D，所以要看 isActiveAndEnabled）。
        /// 建好之後上層才多出遮罩（例如視窗被搬進有遮罩的地方）的話，那時藏著的框照舊被那個遮罩檢查，只是效能、畫面不受影響。
        /// </summary>
        internal static bool HasMaskAbove(Transform t)
        {
            for (var p = t.parent; p != null; p = p.parent)
            {
                var m = p.GetComponent<RectMask2D>();
                if (m != null && m.isActiveAndEnabled) return true;
            }
            return false;
        }

        /// <summary>
        /// 剛掛上時（圖層剛建、還沒有框）：padding 外擴、softness 照宿主（最近一個開著的上層 RectMask2D）抄。
        /// 設 padding、softness 會通知底下的 IClippable 重算（現在底下還沒有東西）。
        /// </summary>
        internal void Setup()
        {
            padding = new Vector4(-HugePadding, -HugePadding, -HugePadding, -HugePadding);
            for (var t = transform.parent; t != null; t = t.parent)
            {
                var m = t.GetComponent<RectMask2D>();
                if (m == null || !m.isActiveAndEnabled) continue;
                if (m.softness != softness) softness = m.softness;
                break;
            }
        }

        /// <summary>
        /// 圖層從藏著變顯示（LabelRenderer.SetLayerShownCore）：重抓上層遮罩清單（RectMask2D 的 OnCanvasHierarchyChanged：清掉記住的畫布、
        /// 下一次 PerformClipping 重新找上層遮罩）。藏著的期間上層遮罩被開關過的話，不重抓會用舊的交集。
        /// 直接叫 base 的：我們覆寫的那個會加世代號，可是這裡只是自己重抓，Unity 沒有把 Graphic 加回名單。
        /// </summary>
        internal void Refresh() => base.OnCanvasHierarchyChanged();

        /// <summary>重算過、框開關過：量測版下一次檢查前重數目標（只設旗標）。</summary>
        internal void MarkDirty() => _countDirty = true;

        /// <summary>
        /// 每幀的裁切檢查（ClipperRegistry.Cull 叫，RectMask2D.cs:156）：圖層藏著就直接回去（量測版的「照樣檢查」除外）；
        /// 顯示中照 Unity 的做，再對剛加回名單的補叫 Cull。量測版另外計時、加目標數。
        /// </summary>
        public override void PerformClipping()
        {
            if (!Active && !CheckWhileHidden) return;
            if (!Perf.On)
            {
                base.PerformClipping();
                if (_pending.Count > 0) CullPending();
                return;
            }
            long t = Perf.Now();
            base.PerformClipping();
            if (_pending.Count > 0) CullPending();
            PerfTicks += Perf.Now() - t;
            // 重數不算進時間：量的是 Unity 的裁切檢查本身
            if (_countDirty) Recount();
            PerfTargets += Math.Max(0, _counted - _removed);
        }

        /// <summary>
        /// 停用（關掉儲存區視窗、外出、量測版的「停用」藏法把圖層 SetActive(false)、換場景銷毀）：Unity 清掉整份名單，
        /// 重新啟用時底下的 Graphic 自己加回來，所以換一代（拿出的數歸 0）、待補的清掉。
        /// </summary>
        protected override void OnDisable()
        {
            base.OnDisable();
            Renew();
            _pending.Clear();
        }

        /// <summary>
        /// 啟用（重新打開儲存區視窗、回店；剛掛上時也會）：底下開著的 Graphic 在自己的 OnEnable 加回最近的遮罩，
        /// 我們的遮罩比它們晚啟用時 RectMask2D.OnEnable 的 Notify2DMaskStateChanged 也會叫它們 RecalculateClipping 加回來。換一代。
        /// </summary>
        protected override void OnEnable()
        {
            base.OnEnable();
            Renew();
        }

        /// <summary>
        /// 祖先換父物件（遊戲把視窗搬到浮動畫布或搬回去，UIFamilyLayer.BringWindowsToFront／BringPanelsToFront）：Unity 對整棵子樹發這個回呼，
        /// 底下開著的 MaskableGraphic 在自己的 OnTransformParentChanged 叫 UpdateClipParent、加回最近的遮罩（就是我們）。換一代。
        /// </summary>
        protected override void OnTransformParentChanged()
        {
            base.OnTransformParentChanged();
            Renew();
        }

        /// <summary>上層畫布的狀態變了：同上，底下開著的 MaskableGraphic 在自己的 OnCanvasHierarchyChanged 加回來。換一代。</summary>
        protected override void OnCanvasHierarchyChanged()
        {
            base.OnCanvasHierarchyChanged();
            Renew();
        }

        /// <summary>
        /// 換一代：Unity 已經（或即將，同一次啟用、搬移之內）把底下開著的 Graphic 都加回名單，先前拿出來的都不算數了。
        /// 只加數字、設旗標（每次搬視窗都會跑，不配置）；重新拿出來留給 LabelRenderer.End（Resweep）。
        /// </summary>
        void Renew()
        {
            Epoch++;
            _removed = 0;
            _countDirty = true;
        }

        /// <summary>
        /// 框藏起來：graphics 裡開著、會被遮罩的（maskable）從名單拿掉（RemoveClippable 順便把它的裁切關掉；
        /// 透明度 0 本來就看不到）。回傳拿掉了幾個（呼叫端記著，加回來時扣掉）。graphics 是呼叫端重用的清單，這裡不留。
        /// </summary>
        internal int Unclip(List<MaskableGraphic> graphics)
        {
            int n = 0;
            foreach (var g in graphics)
            {
                if (g == null || !g.maskable || !g.IsActive()) continue;
                RemoveClippable(g);
                n++;
            }
            _removed += n;
            _countDirty = true;
            return n;
        }

        /// <summary>
        /// 框顯示回來：graphics 裡開著、會被遮罩的加回名單（AddClippable），記進 _pending，這一幀的 PerformClipping 之後補叫 Cull。
        /// removed 是那時拿掉、還算在這一代的數（Unclip 的回傳；之後換代過就是 0）。藏著的期間才變開著的、換代時被 Unity 加回來的，
        /// 再加一次也沒關係（名單是 HashSet）。
        /// </summary>
        internal void Reclip(List<MaskableGraphic> graphics, int removed)
        {
            Forget(removed);
            foreach (var g in graphics)
            {
                if (g == null || !g.maskable || !g.IsActive()) continue;
                AddClippable(g);
                _pending.Add(g);
            }
        }

        /// <summary>拿出的那些已經不用加回（框被停用、Unity 會自己處理）：只扣掉數量。</summary>
        internal void Forget(int removed)
        {
            _removed = Math.Max(0, _removed - removed);
            _countDirty = true;
        }

        /// <summary>
        /// 剛加回名單的補叫 Cull（要注意的第三件）：裁切範圍照 RectMask2D.PerformClipping 的算法自己算一次（MaskUtilities.GetRectMasksForClip
        /// → Clipping.FindCullAndClipWorldRect，螢幕空間的畫布整塊在畫布外時是 zero、無效），和 base 這一幀設的一樣。
        /// 只有加回來的那幀才跑（重抓上層遮罩清單用 Unity 的池子，不配置）。出錯只記一次，不讓 Unity 的畫布更新中斷。
        /// </summary>
        void CullPending()
        {
            try
            {
                var canvas = GetComponentInParent<Canvas>();
                if (canvas == null) return; // base 也是沒有畫布就不做
                var root = canvas.rootCanvas;
                _clippers ??= new List<RectMask2D>();
                MaskUtilities.GetRectMasksForClip(this, _clippers);
                var rect = Clipping.FindCullAndClipWorldRect(_clippers, out bool valid);
                _clippers.Clear();
                var mode = root.renderMode;
                if ((mode == RenderMode.ScreenSpaceCamera || mode == RenderMode.ScreenSpaceOverlay) && !rect.Overlaps(RootRect(root), true))
                {
                    rect = Rect.zero;
                    valid = false;
                }
                foreach (var g in _pending)
                    if (g != null && g.IsActive()) g.Cull(rect, valid);
            }
            catch (Exception e) { ItemQuickInfoMod.LogOnce("我們的遮罩補做裁切檢查", e); }
            finally { _pending.Clear(); }
        }

        /// <summary>這個遮罩在根畫布座標裡的範圍（照 RectMask2D 的 rootCanvasRect）。</summary>
        Rect RootRect(Canvas root)
        {
            rectTransform.GetWorldCorners(_corners);
            var rt = root.transform;
            for (int i = 0; i < 4; i++) _corners[i] = rt.InverseTransformPoint(_corners[i]);
            return new Rect(_corners[0].x, _corners[0].y, _corners[2].x - _corners[0].x, _corners[2].y - _corners[0].y);
        }

        /// <summary>量測版：數圖層底下開著、會被遮罩的 Graphic（估計目標數＝這個 − 拿出來的）。</summary>
        void Recount()
        {
            _countDirty = false;
            _scratch ??= new List<MaskableGraphic>();
            GetComponentsInChildren(false, _scratch);
            int n = 0;
            foreach (var g in _scratch)
                if (g != null && g.maskable && g.IsActive()) n++;
            _scratch.Clear();
            _counted = n;
        }
    }
}
