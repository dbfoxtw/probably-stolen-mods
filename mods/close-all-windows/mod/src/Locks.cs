using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ProbablyStolenCloseAllWindows
{
    /// <summary>
    /// 鎖頭：箱子／機器視窗的 × 左邊常駐一個鎖，點一下切換。
    /// 設定「顯示鎖頭」關著時鎖頭藏起來、所有視窗都當作沒鎖（鎖的紀錄留著，再打開就回來；Settings.ShowLocks）。
    /// 鎖住的不會被一鍵關閉、ESC（EscapeGuard）與 25 個上限的自動關閉關掉；×、雙擊、拖動箱子、外出、儲物協調器照常關。
    /// 鎖跟著物品編號記在 mod 自己的檔案（LockStore），不碰存檔。攔截在 Patches.cs。
    /// 正式版的視窗有兩種外觀（PixelWindow.style）：
    /// - 機器樣式（Machinery，大部分箱子與機器）：用官方的 AddHeaderButton 加一顆遊戲的 MachineryButton（整張圖用我們的鎖），
    ///   遊戲自己把它排在 × 左邊、標題讓位；放不下時標題由遊戲截成「…」，mod 不碰標題。點擊聲音是按鈕預設的
    ///   interface_click。
    /// - 舊樣式（Classic，Demo 時的外觀；正式版遊戲本身的箱子都是機器樣式，這條給其他 mod 做的箱子與之後的新內容）：
    ///   照 Demo，UGUI 的 Image＋Button 當 × 的兄弟物件，
    ///   PixelWindow.Validate 每次排版（含縮放）後跟著重擺，窄視窗的標題縮字讓位；點擊時自己播同一個「喀」。
    /// 沒有滑鼠提示（使用者覺得礙眼）；鎖頭是 mod 加的，寫在 README 與 Nexus 說明。
    /// PixelWindow 是一般的 C# 物件、沒有覆寫 Equals，對照表直接用它當 key。
    /// </summary>
    static class Locks
    {
        const string IconName = "CloseAllWindows_Lock";
        /// <summary>和 × 的間距（視窗的像素單位，× 是 16×16；舊樣式用，機器樣式由遊戲排）。</summary>
        const float Gap = 2f;
        /// <summary>標題字和鎖頭之間至少留的空隙（視窗的像素單位）。</summary>
        const float TitleGap = 2f;
        /// <summary>遊戲按鈕的點擊聲（MachineryButton.onClickAudio 的預設值）；舊樣式的鎖頭也播它，兩種一致。</summary>
        const string ClickAudio = "interface_click";

        sealed class Icon
        {
            public PixelWindow Window;
            /// <summary>機器樣式：加在標題列的遊戲按鈕。</summary>
            public MachineryButton Header;
            /// <summary>機器樣式：目前換上的是鎖住還是沒鎖的圖（null＝還沒換過）。</summary>
            public bool? ShownLocked;
            // 舊樣式：自己建的 UGUI 物件，與從 Show 的攔截拿到的 × 和標題（private 欄位）
            public GameObject Go;
            public RectTransform Rt;
            public Image Img;
            public Button Btn;
            public TreeNodeRender Close;
            public TreeNodeRender Title;
            /// <summary>標題原本的字型大小（縮字讓位前；0＝還沒記）。</summary>
            public float TitleFontSize;

            public bool IsMachinery => Header != null;

            public bool Alive => IsMachinery ? Header.handler != null : Go != null;
        }

        static readonly Dictionary<PixelWindow, Icon> _icons = new Dictionary<PixelWindow, Icon>();
        static readonly HashSet<string> _errorsLogged = new HashSet<string>();
        /// <summary>這場遊戲的鎖、讀不了時的重試、讀檔後待整理（LockStore.cs 的 LockSession，不碰 Unity）。</summary>
        static LockSession _session;
        /// <summary>店裡的鎖頭目前照哪個「顯示鎖頭」的值擺的（SyncVisibility 比對；新建的鎖頭在 OnShow 直接照現在的設定）。</summary>
        static bool _shownSetting = true;

        internal static void Init(LockStore store)
        {
            _session = new LockSession(store, w => CloseAllWindowsMod.Log.Warning(w), m => CloseAllWindowsMod.Log.Msg(m),
                                       CloseAllWindowsMod.DebugLog, CloseAllWindowsMod.DataFolder)
            {
                Recovered = RefreshAll,
            };
        }

        /// <summary>
        /// 離開店鋪畫面：視窗都會重建，鎖頭的對照表與這場遊戲的資料一起丟掉（鎖檔讀不了的話，下次用到時不等重試的時間；
        /// 讀檔後待整理的也清掉，LockSession.Reset）。
        /// </summary>
        internal static void Reset()
        {
            _icons.Clear();
            _session?.Reset();
            _shownSetting = Settings.ShowLocks;
        }

        /// <summary>
        /// 遊戲讀完存檔（ModHook.OnGameLoadedLate，在 PlayerStore.LoadGame 結尾）：重讀這場遊戲的鎖，丟掉編號大於
        /// 物品編號計數器的（Rules.IsStale：今天才發的編號沒睡覺就讀檔，之後會發給別的物品）。只在這裡記計數器：
        /// 讀檔完成前計數器可能還是上一場遊戲的值。鎖檔這時讀不了的話，之後重讀成功時才用這一刻的計數器整理（LockSession.OnGameLoaded）。
        /// </summary>
        internal static void OnGameLoaded()
        {
            if (!CloseAllWindowsMod.Ready || _session == null) return;
            try
            {
                bool hasRun = GameState.TryGetRun(out int slot, out string runId);
                int? counter = GameState.TryGetUniqueIdCounter(out int c) ? c : (int?)null;
                _session.OnGameLoaded(hasRun, slot, runId, counter, Time.unscaledTime);
            }
            catch (Exception e) { CloseAllWindowsMod.Log.Error($"讀檔後整理鎖出錯：{e}"); }
        }

        /// <summary>
        /// 目前這場遊戲的鎖（槽位或 runID 變了就換一份）。遊戲還沒載入時回傳 null。
        /// 鎖檔讀不了時也回傳 null、不快取（2.3.1 起，LockSession.Get）：呼叫的地方拿到 null 都當作沒鎖、點鎖頭不動作，
        /// 不會寫檔蓋掉原本的鎖；隔幾秒用到時再讀，讀得到時 RefreshAll 把開著的視窗的鎖頭重畫。
        /// </summary>
        static LockRecord Record()
        {
            if (_session == null || !GameState.TryGetRun(out int slot, out string runId)) return null;
            return _session.Get(slot, runId, Time.unscaledTime);
        }

        /// <summary>
        /// 鎖檔讀不了之後又讀得到時（LockSession.Recovered）：對照表裡還活著的鎖頭照讀到的鎖重畫一次，開著的視窗不用重開。
        /// Refresh 會再叫 Record()，那時這一份已經記好了，不會再讀檔。「顯示鎖頭」關著時鎖頭都藏著，這裡不動：切回開著時 SyncVisibility
        /// 照現在的鎖重畫（機器樣式與舊樣式都先 Refresh）。
        /// </summary>
        static void RefreshAll()
        {
            if (!Settings.ShowLocks || _icons.Count == 0) return;
            try
            {
                int n = 0;
                foreach (var icon in new List<Icon>(_icons.Values))
                {
                    if (!icon.Alive) continue;
                    var item = GameWindows.OwnerItem(icon.Window);
                    if (item == null) continue;
                    Refresh(icon, item);
                    n++;
                }
                CloseAllWindowsMod.DebugLog($"鎖檔讀得到了：{n} 個視窗的鎖頭照讀到的鎖重畫");
            }
            catch (Exception e) { LogOnce("鎖檔恢復後重畫鎖頭", e); }
        }

        /// <summary>這場遊戲有沒有鎖住任何東西（ESC 與上限的攔截先看這個，沒有就照原版）。</summary>
        internal static bool AnyLocked
        {
            get
            {
                var r = Record();
                return r != null && Rules.LocksInEffect(Settings.ShowLocks, r.Locked.Count);
            }
        }

        /// <summary>
        /// 視窗是不是鎖住的箱子／機器。用物品的 uniqueId、不叫 GetUniqueID：編號是 0 的物品叫了會被發一個新編號，
        /// 而沒有編號的物品本來就不可能鎖過（鎖的時候才叫 GetUniqueID）。
        /// 太窄、不放鎖頭的機器樣式視窗（GameWindows.HasRoomForLock）一律不算鎖住：畫面上沒有鎖頭就不保護。
        /// 「顯示鎖頭」關著時也一律不算（Rules.CountsAsLocked）。
        /// </summary>
        internal static bool IsLockedWindow(PixelWindow w)
        {
            bool show = Settings.ShowLocks;
            var r = Record();
            if (r == null || !Rules.LocksInEffect(show, r.Locked.Count)) return false;
            var item = GameWindows.OwnerItem(w);
            if (item == null) return false;
            int id = item.uniqueId;
            return Rules.CountsAsLocked(show, GameWindows.HasRoomForLock(w), id, id != 0 && r.IsLocked(id));
        }

        /// <summary>PixelWindow.Show 之後（兩個多載）：可以有鎖頭的視窗建立或更新鎖頭。</summary>
        internal static void OnShow(PixelWindow w, TreeNodeRender close, TreeNodeRender title, List<MachineryButton> headerButtons)
        {
            try
            {
                if (!GameWindows.CanHaveLock(w)) return; // 店裡固定的格子不加
                var item = GameWindows.OwnerItem(w);
                if (item == null) return; // 對話選項、右鍵選單不加鎖頭
                var icon = Ensure(w, close, title, headerButtons);
                if (icon == null) return;
                Refresh(icon, item);
                if (icon.IsMachinery) ApplyHeaderVisibility(icon);
                else Place(icon);
            }
            catch (Exception e) { LogOnce("加鎖頭", e); }
        }

        /// <summary>
        /// 每幀（CloseAllWindowsMod.Tick，在店鋪畫面時）：「顯示鎖頭」改了（玩家在店裡打開 mod 設定視窗按了套用）就把開著的視窗的鎖頭
        /// 藏起來或放回去，不用重開。關著的視窗下次打開時 OnShow 照當時的設定。只比一個布林，平常馬上結束。
        /// </summary>
        internal static void SyncVisibility()
        {
            bool show = Settings.ShowLocks;
            if (show == _shownSetting) return;
            _shownSetting = show;
            if (_icons.Count == 0) return;
            try
            {
                int n = 0;
                foreach (var icon in new List<Icon>(_icons.Values))
                {
                    if (!icon.Alive) { _icons.Remove(icon.Window); continue; }
                    if (icon.IsMachinery)
                    {
                        if (show)
                        {
                            // 藏著時遊戲把按鈕重設過，換回這個視窗現在該有的圖
                            icon.ShownLocked = null;
                            var item = GameWindows.OwnerItem(icon.Window);
                            if (item != null) Refresh(icon, item);
                        }
                        if (ApplyHeaderVisibility(icon)) n++;
                    }
                    else
                    {
                        // 舊樣式也先照這個視窗現在的鎖換圖：藏著時鎖檔恢復的話 RefreshAll 不動（只讀審查後改），圖示會停在讀不了時的「沒鎖」
                        if (show)
                        {
                            var item = GameWindows.OwnerItem(icon.Window);
                            if (item != null) Refresh(icon, item);
                        }
                        Place(icon);
                        n++;
                    }
                }
                CloseAllWindowsMod.DebugLog($"顯示鎖頭改成 {(show ? "開" : "關")}：{n} 個視窗的鎖頭{(show ? "放回去" : "藏起來")}");
            }
            catch (Exception e) { LogOnce("切換顯示鎖頭", e); }
        }

        /// <summary>
        /// 機器樣式：照「顯示鎖頭」藏起或顯示遊戲的按鈕（SelectableElement.SetHidden：藏著時不畫、不接點擊、寬度算 0，
        /// MachineryValidate 排標題列時會跳過它），變了才重排視窗。回傳有沒有變。
        /// 不用 RemoveHeaderButton：拿掉再加回去，按鈕的物件會被搬到別的父物件底下再搬回來，藏起來比較單純。
        /// </summary>
        static bool ApplyHeaderVisibility(Icon icon)
        {
            bool hide = !Settings.ShowLocks;
            if (icon.Header.isHidden == hide) return false;
            icon.Header.SetHidden(hide);
            icon.Window.Validate(); // 標題讓出或收回鎖頭的位置
            return true;
        }

        /// <summary>
        /// 舊樣式的視窗排版前把標題字型還原成原本的大小：Validate 會照標題的自然寬度（GetPreferredWidth）定標題與底色的大小，
        /// 用縮過的字算的話，之後視窗變寬也回不去。縮字讓位在 AfterValidate 重算。
        /// </summary>
        internal static void BeforeValidate(PixelWindow w)
        {
            if (_icons.Count == 0 || w == null) return;
            try
            {
                if (!_icons.TryGetValue(w, out var icon) || icon.IsMachinery || icon.TitleFontSize <= 0) return;
                var tmp = icon.Title != null ? icon.Title.text : null;
                if (tmp != null && tmp.fontSize != icon.TitleFontSize) tmp.fontSize = icon.TitleFontSize;
            }
            catch (Exception e) { LogOnce("還原標題字型", e); }
        }

        /// <summary>舊樣式的視窗排版後重擺鎖頭（機器樣式由遊戲自己排）。</summary>
        internal static void AfterValidate(PixelWindow w)
        {
            if (_icons.Count == 0 || w == null) return;
            try
            {
                if (!_icons.TryGetValue(w, out var icon) || icon.IsMachinery) return;
                if (icon.Go == null) { _icons.Remove(w); return; } // 視窗的物件已經被銷毀
                Place(icon);
            }
            catch (Exception e) { LogOnce("重擺鎖頭", e); }
        }

        static Icon Ensure(PixelWindow w, TreeNodeRender close, TreeNodeRender title, List<MachineryButton> headerButtons)
        {
            if (_icons.TryGetValue(w, out var icon))
            {
                if (icon.Alive) return icon;
                _icons.Remove(w);
            }
            icon = w.style == WindowStyle.Machinery ? CreateHeaderButton(w, headerButtons) : CreateClassic(w, close, title);
            if (icon != null)
            {
                DropDead();
                _icons[w] = icon;
            }
            return icon;
        }

        /// <summary>
        /// 加新的一筆時順便拿掉對照表裡已經銷毀的視窗（2.3.1 起，GPT 整個審查 2026-12-05 #4）：賣掉、丟掉、拆掉打開過的容器時，
        /// 遊戲銷毀它的視窗（PixelWindow.Destroy），對照表不會自己少一筆，一場遊戲下來會累積幾十到幾百個空殼。
        /// 不多攔 PixelWindow.Destroy（要改 Patches.Expected、branch_compat.py 也要多對一個目標），加新的時掃一次就夠：
        /// 沒有每幀掃對照表的地方，留著的只是記憶體。Alive 看的是 Unity 物件（== null 會認得已銷毀的）。先收集再刪，迭代時不改字典。
        /// </summary>
        static void DropDead()
        {
            List<PixelWindow> dead = null;
            foreach (var kv in _icons)
                if (!kv.Value.Alive) (dead ??= new List<PixelWindow>()).Add(kv.Key);
            if (dead == null) return;
            foreach (var w in dead) _icons.Remove(w);
            CloseAllWindowsMod.DebugLog($"鎖頭的對照表拿掉 {dead.Count} 個已經銷毀的視窗");
        }

        /// <summary>
        /// 機器樣式：遊戲的 MachineryButton（整張圖用我們的鎖，SetFaceSprites 在 Refresh 換）加進標題列。
        /// 對照表在離開店鋪時清掉，萬一視窗活過了換場景，先從視窗的 headerButtons 找回自己加過的那顆（看物件名稱），不重複加。
        /// 不設 description：沒有滑鼠提示。
        /// </summary>
        static Icon CreateHeaderButton(PixelWindow w, List<MachineryButton> headerButtons)
        {
            MachineryButton btn = null;
            if (headerButtons != null)
                foreach (var b in headerButtons)
                    if (b != null && b.handler != null && b.handler.name == IconName) { btn = b; break; }
            if (btn == null)
            {
                var f = LockIcon.UnlockedFaces;
                btn = new MachineryButton(f.Normal, f.Hover, f.Pressed, f.Normal);
                btn.handler.name = IconName;
                w.AddHeaderButton(btn);
            }
            btn.SetCallback(() => OnClick(w));
            return new Icon { Window = w, Header = btn };
        }

        /// <summary>舊樣式：× 的兄弟物件（handler 底下，圖層照父物件），自己有 Button（點擊才不會往上傳給視窗）。</summary>
        static Icon CreateClassic(PixelWindow w, TreeNodeRender close, TreeNodeRender title)
        {
            var closeRt = close != null ? close.rectTransform : null;
            var parent = closeRt != null ? closeRt.parent : null;
            if (parent == null) return null;
            // 對照表在離開店鋪時清掉，萬一視窗活過了換場景，拿掉舊的鎖頭再建（不然會疊兩個）
            var old = parent.Find(IconName);
            if (old != null) UnityEngine.Object.Destroy(old.gameObject);

            var go = new GameObject(IconName);
            go.layer = parent.gameObject.layer; // 和視窗的其他部件同一個圖層
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = Color.white; // 圖本身是原色，半透明與變亮交給 ColorTint
            img.raycastTarget = true;
            img.preserveAspect = true;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.ColorTint;
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None; // 不參與鍵盤導覽：玩家按方向鍵、Enter 給遊戲用時不會選到它
            btn.navigation = nav;
            btn.onClick.AddListener(() => OnClick(w));
            return new Icon { Window = w, Go = go, Rt = rt, Img = img, Btn = btn, Close = close, Title = title };
        }

        /// <summary>
        /// 舊樣式：擺在 × 的左邊，錨點、樞紐、大小都照 ×（左上角錨點），往左移一個 × 的寬度再空一點。
        /// × 沒顯示時一起藏起來：遊戲是用 × 的 Image.enabled 控制它（Validate：有 closeCallback 或可移動才顯示），不是 SetActive。
        /// </summary>
        static void Place(Icon icon)
        {
            if (icon.Go == null || icon.Window == null || icon.Close == null) return;
            var closeRt = icon.Close.rectTransform;
            if (closeRt == null) return;
            var rt = icon.Rt;
            rt.anchorMin = closeRt.anchorMin;
            rt.anchorMax = closeRt.anchorMax;
            rt.pivot = closeRt.pivot;
            var size = closeRt.sizeDelta;
            if (size.x <= 0 || size.y <= 0) size = new Vector2(16, 16);
            rt.sizeDelta = size;
            rt.localScale = Vector3.one;
            rt.anchoredPosition = closeRt.anchoredPosition - new Vector2(size.x + Gap, 0);
            rt.SetAsLastSibling(); // 蓋在標題底色與拖動區上面，點得到
            var closeImg = icon.Close.image;
            // 「顯示鎖頭」關著時也藏（FitTitle 會把標題的字型還原成原本的大小）
            bool show = Settings.ShowLocks && closeRt.gameObject.activeSelf && (closeImg == null || closeImg.enabled);
            if (icon.Go.activeSelf != show) icon.Go.SetActive(show);
            FitTitle(icon);
        }

        /// <summary>
        /// 舊樣式的窄視窗標題太長時縮小字，讓出鎖頭的位置（只用在舊樣式：遊戲照標題長度撐開底色、不截字）。放得下就用原本的大小，寬的視窗完全不變。
        /// 標題和鎖頭都是 handler 底下、左邊錨點（Validate 擺標題在 (xPadding＋4, 0)、× 在 (寬－w－xPadding, −yPadding)），
        /// 用左緣算可用寬度；錨點不是這樣就不動。TMP 不換行時文字寬度和字型大小成正比，直接照比例縮。
        /// </summary>
        static void FitTitle(Icon icon)
        {
            try
            {
                var title = icon.Title;
                var tmp = title != null ? title.text : null;
                var trt = title != null ? title.rectTransform : null;
                if (tmp == null || trt == null) return;
                if (icon.TitleFontSize <= 0) icon.TitleFontSize = tmp.fontSize;
                float original = icon.TitleFontSize;
                if (tmp.fontSize != original) tmp.fontSize = original;
                if (!icon.Go.activeSelf || string.IsNullOrEmpty(tmp.text)) return;
                var lrt = icon.Rt;
                if (trt.anchorMin.x != trt.anchorMax.x || lrt.anchorMin.x != lrt.anchorMax.x || trt.anchorMin.x != lrt.anchorMin.x) return;
                float titleLeft = trt.anchoredPosition.x - trt.pivot.x * trt.sizeDelta.x;
                float lockLeft = lrt.anchoredPosition.x - lrt.pivot.x * lrt.sizeDelta.x;
                float avail = lockLeft - TitleGap - titleLeft;
                float pref = tmp.preferredWidth;
                if (avail <= 1f || pref <= avail) return;
                tmp.fontSize = original * avail / pref;
                trt.sizeDelta = new Vector2(avail, trt.sizeDelta.y);
                trt.anchoredPosition = new Vector2(titleLeft + trt.pivot.x * avail, trt.anchoredPosition.y); // 左緣不動
            }
            catch (Exception e) { LogOnce("標題縮字讓位", e); }
        }

        static void Refresh(Icon icon, GameItem item)
        {
            var r = Record();
            int id = item.uniqueId;
            bool locked = r != null && id != 0 && r.IsLocked(id);
            if (icon.IsMachinery)
            {
                // 遊戲的按鈕只換圖：平常、滑過、按下三張是烘好的（LockIcon）。SetFaceSprites 會順便把按鈕重設成平常的樣子，
                // 點完之後遊戲下一幀會重新判斷滑過，換回滑過的那張
                if (icon.ShownLocked == locked) return;
                var f = locked ? LockIcon.LockedFaces : LockIcon.UnlockedFaces;
                icon.Header.SetFaceSprites(f.Normal, f.Hover, f.Pressed, f.Normal);
                icon.ShownLocked = locked;
                return;
            }
            icon.Img.sprite = locked ? LockIcon.Locked : LockIcon.Unlocked;
            // 沒鎖：米白半透明，滑過變清楚；鎖住：金色，平常稍暗一點、滑過全亮（和機器樣式烘進貼圖的是同一組數值）
            var cb = icon.Btn.colors;
            cb.normalColor = locked ? new Color(0.9f, 0.9f, 0.9f, 1f) : new Color(1f, 1f, 1f, 0.45f);
            cb.highlightedColor = locked ? Color.white : new Color(1f, 1f, 1f, 0.95f);
            cb.pressedColor = locked ? new Color(0.8f, 0.8f, 0.8f, 1f) : new Color(1f, 1f, 1f, 0.8f);
            cb.selectedColor = cb.normalColor;
            cb.disabledColor = cb.normalColor;
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.05f;
            icon.Btn.colors = cb;
        }

        static void OnClick(PixelWindow w)
        {
            try
            {
                if (!CloseAllWindowsMod.Ready || !Settings.ShowLocks || !_icons.TryGetValue(w, out var icon)) return; // 藏著時不會被點到，保險
                if (!icon.IsMachinery)
                {
                    // 按完就取消選取：不然之後按空白鍵或 Enter 給遊戲用時，UGUI 會再按一次這顆按鈕
                    var es = UnityEngine.EventSystems.EventSystem.current;
                    if (es != null) es.SetSelectedGameObject(null);
                    // 機器樣式的按鈕按下時遊戲自己會播；舊樣式自己播同一個聲音
                    try { AudioManager.Instance.Play(ClickAudio); }
                    catch (Exception e) { LogOnce("播點擊聲", e); }
                }
                var item = GameWindows.OwnerItem(w);
                if (item == null || _session == null || !GameState.TryGetRun(out int slot, out string runId)) return;
                // 鎖檔讀不了時（2.3.1 起）Toggle 不切換、不寫檔，回傳 null：還沒讀到原本的鎖就寫回的話會用空的一份蓋掉整槽。
                // 這一下剛好讀到（恢復）時也回傳 null：鎖頭已經由 RefreshAll 重畫成真實的狀態，玩家看到再點（LockSession.Toggle）。
                // 編號在讀得到時才拿（GetUniqueID：鎖的時候才叫，沒有編號的物品這時才發一個；遊戲記視窗位置時也會叫）
                var result = _session.Toggle(slot, runId, Time.unscaledTime, () => item.GetUniqueID(), out int id);
                if (result == null) return;
                bool locked = result.Value;
                Refresh(icon, item);
                CloseAllWindowsMod.DebugLog($"{(locked ? "鎖住" : "解鎖")}：{w.titleString}（#{id}，{(icon.IsMachinery ? "機器樣式" : "舊樣式")}）");
            }
            catch (Exception e) { CloseAllWindowsMod.Log.Error($"切換鎖頭出錯：{e}"); }
        }

        /// <summary>同一種錯誤只記一次（每次開視窗都會跑，出錯時不要洗版），不同種的各記一次。</summary>
        static void LogOnce(string what, Exception e)
        {
            if (!_errorsLogged.Add(what)) return;
            CloseAllWindowsMod.Log.Error($"{what}出錯（之後同類錯誤不再記）：{e}");
        }
    }
}
