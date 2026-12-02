using System;
using System.Collections.Generic;
using System.Globalization;

namespace ProbablyStolenTooltipDelay
{
    /// <summary>
    /// 計時規則。不碰 Unity 與遊戲型別，mod/verify 離線測。
    /// 兩個 patch 每次遊戲要顯示提示框時問一次「這個目標現在可以顯示嗎」（Ask），帶目前時間、幀號、目標；
    /// 時間由呼叫的人給（遊戲裡是 Time.unscaledTime：不受 timeScale 影響，暫停、快轉時一樣是真實的秒數）。
    /// </summary>
    sealed class TooltipGate
    {
        /// <summary>
        /// 兩個秒數設定讀的時候夾在 0～這個數：再長的話玩家多半是想整個關掉提示框，用隱藏的熱鍵比較好；
        /// 不小心打成 5 這種數字時提示框也還出得來。要改的話只改這裡與 8 種語言說明裡的範圍。
        /// </summary>
        internal const float MaxSeconds = 2f;
        internal const float DefaultDelay = 0.5f;
        internal const float DefaultNextDelay = 0.5f;
        /// <summary>「接著看下一個」：換新目標的那一刻，距離最後一次放行不超過這麼多秒。</summary>
        internal const float ChainWindow = 0.25f;
        /// <summary>
        /// 同一個目標斷了這麼久以內回來，都算沒斷（照樣計時，上次是顯示就繼續顯示）。斷一下的原因可能是那幾幀被優先順序較高的
        /// handler 擋掉（雙擊、Ctrl／Shift＋點擊）、目標剛好沒有提示、剛好在拖面板；原版最多閃一幀，重新計時的話會消失半秒。
        /// 超過這個時間（例如滑鼠在店的介面上停了一下）就重新計時。
        /// </summary>
        internal const float GapTolerance = 0.1f;
        /// <summary>店裡的物件那條照目標分開記，這麼久沒被問到的目標就忘掉（清單不會一直長）。</summary>
        internal const float ForgetAfter = 1f;
        /// <summary>比較「停了多久」時容許的誤差：遊戲跑久了 float 的秒數精度會變差，剛好等滿時不要差一點點而多等一幀。</summary>
        const float Epsilon = 0.0001f;

        /// <summary>
        /// 兩個通道：① 物品、機器、格子、像素視窗的按鈕（ItemTooltipHandler，每幀只 raycast 出一個目標，記一個就好）；
        /// ② 店裡的物件（TooltipContainer）。② 照目標分開記：父子兩個物件都掛 TooltipContainer 時，滑鼠移入兩個都會收到，
        /// 同一幀兩個都在叫，只記一個的話每次都當成換了目標、永遠不顯示（原版是後叫的蓋掉前面的）。
        /// </summary>
        internal readonly Channel Items = new Channel("物品", false);
        internal readonly Channel Objects = new Channel("店裡的物件", true);

        /// <summary>熱鍵「隱藏／顯示提示框」：只存在記憶體，重開遊戲回到顯示。</summary>
        internal bool Hidden;
        /// <summary>熱鍵「開關提示框延遲」：true＝延遲關掉（立刻顯示）。只存在記憶體，重開遊戲回到開著。</summary>
        internal bool DelayOff;

        /// <summary>兩個通道共用：最後一次回答「可以顯示」的時間。</summary>
        float _lastShownAt = float.NegativeInfinity;

        /// <summary>
        /// 這一幀這個目標可以顯示嗎。delay、nextDelay 是已經夾過的秒數（Clamp）。
        /// - 隱藏中：否。這段時間照樣記目標（同一個目標停著不算換），時間一直從現在算：切回顯示後要從那一刻再等滿「延遲」。
        /// - 換了新目標：從現在開始計時；最近 0.25 秒內有放行過就等「接著看下一個的延遲」，不然等「延遲」。
        ///   同一個目標和上一次被問到相隔不超過 GapTolerance，或是緊接著的下一幀（同一幀被問兩次也算），都不算換。
        ///   也看幀號是為了很卡的時候（一幀超過 0.1 秒）：每幀都被問到的目標不會因為幀與幀隔太久而一直重來。
        /// - 延遲關掉（熱鍵）或「延遲」是 0：是（照樣記目標，延遲切回來時停著的目標不會突然又藏起來）。
        /// - 停滿要等的秒數：是。
        /// 回答「是」時記下時間（兩個通道共用）。
        /// </summary>
        internal Answer Ask(Channel ch, object target, float now, int frame, float delay, float nextDelay)
        {
            var s = ch.SlotFor(target, now);
            bool continuing = s.HasTarget && ReferenceEquals(s.Target, target)
                              && (frame == s.LastFrame || frame == s.LastFrame + 1 || now - s.LastAsked <= GapTolerance);
            bool wasShown = continuing && s.Shown;
            s.HasTarget = true;
            s.Target = target;
            s.LastFrame = frame;
            s.LastAsked = now;

            if (Hidden)
            {
                s.Start = now;
                s.Wait = delay;
                s.Chained = false;
                s.Shown = false;
                return new Answer(false, !continuing, !continuing || wasShown, delay, false);
            }

            if (!continuing)
            {
                s.Start = now;
                s.Chained = now - _lastShownAt <= ChainWindow;
                s.Wait = s.Chained ? nextDelay : delay;
            }

            bool show = DelayOff || delay <= 0f || now - s.Start >= s.Wait - Epsilon;
            s.Shown = show;
            if (show) _lastShownAt = now;
            // 「進入等待」：換了新目標、或上一次還在顯示（例如延遲剛切回來、停的時間還不夠）。呼叫的人只在這一刻藏一次舊的提示框
            return new Answer(show, !continuing, !show && (!continuing || wasShown), s.Wait, s.Chained);
        }

        /// <summary>
        /// 物品那條（ItemTooltipPatch）延遲用不到時的捷徑：沒有隱藏、而且延遲關掉（熱鍵）或「延遲」是 0 時回傳 true，
        /// 呼叫的人不找目標、不問 Ask，直接放行原方法（省一次 raycast）。
        /// 回傳 true 時同時忘掉物品那條記著的目標（Channel.Forget）：這段時間規則沒被問到，記著的「上一次的回答」是捷徑之前的舊值，
        /// 原方法其實一直在顯示。0.1 秒內（GapTolerance）切成隱藏或把延遲切回來時，留著舊值會被當成同一個目標接著算，
        /// 上一次的回答若是「不顯示」就不會進入等待、不藏，之後每幀又跳過原方法，提示框凍在畫面上到滑鼠換目標
        /// （例如「延遲」設 0 的玩家在隱藏中快速連按兩下隱藏鍵、鍵盤彈跳，或等待中按延遲關、馬上又按隱藏）。
        /// 忘掉之後下一次 Ask 一定是新目標、進入等待，藏一次舊的提示框。
        /// 只忘物品那條：店裡的物件（Objects）不走這個捷徑，延遲用不到時照樣每次都問。
        /// </summary>
        internal bool BypassItems(float delay)
        {
            if (Hidden || !(DelayOff || delay <= 0f)) return false;
            Items.Forget();
            return true;
        }

        /// <summary>
        /// 設定的秒數讀的時候夾在 0～MaxSeconds（設定視窗不給上下限，玩家自己打數字）：
        /// NaN 用預設；負數（含負無限大）當 0；超過上限（含正無限大）當上限。
        /// </summary>
        internal static float Clamp(float seconds, float fallback)
        {
            if (float.IsNaN(seconds)) return fallback;
            if (seconds < 0f) return 0f;
            if (seconds > MaxSeconds) return MaxSeconds;
            return seconds;
        }

        /// <summary>
        /// 提示訊息裡的秒數（「提示框延遲：開（0.5 秒）」括號裡的數字）：最多兩位小數、去掉尾巴的 0（1 → 「1」、0.25 → 「0.25」）。
        /// 小數點每種語言都用點：遊戲啟動時把數字格式固定成 InvariantCulture（CultureBootstrap），遊戲自己印的數字
        /// （德文的液體量「1.34 L」這類）在每種語言都用點，設定視窗的輸入框也是顯示「0.5」、只認點，跟著遊戲才不會兩邊寫法不同。
        /// 先轉成 decimal 再四捨五入：float 的 0.15 其實是 0.1500000059…，直接格式化可能多出位數。
        /// </summary>
        internal static string FormatSeconds(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds)) seconds = 0f;
            var rounded = Math.Round((decimal)seconds, 2, MidpointRounding.AwayFromZero);
            return rounded.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// 一個通道的計時狀態。perTarget 是 false：只記一個目標，換目標就蓋掉；true：每個目標各記一份（Slot），
    /// 很久（ForgetAfter）沒被問到的忘掉。目標用參考相等比（ReferenceEquals）：不靠 Unity 物件的 ==，
    /// 被銷毀的物件和 null 比起來相等（假 null），用它比會把不同的東西當成同一個。
    /// </summary>
    sealed class Channel
    {
        /// <summary>log 用的名稱。</summary>
        internal readonly string Name;
        readonly bool _perTarget;
        /// <summary>每個目標的狀態。目標通常只有一兩個，用清單逐一比就好。</summary>
        readonly List<Slot> _slots = new List<Slot>();

        internal Channel(string name, bool perTarget)
        {
            Name = name;
            _perTarget = perTarget;
        }

        /// <summary>目前記著幾個目標（離線測試看清理有沒有作用）。</summary>
        internal int Count => _slots.Count;

        /// <summary>
        /// 忘掉記著的目標（TooltipGate.BypassItems）：下一次 Ask 不論目標是誰都算換了新目標。只清旗標、不刪也不配置，
        /// 延遲用不到時每幀叫一次也只是寫一個欄位（物品那條只有一格）。
        /// </summary>
        internal void Forget()
        {
            for (int i = 0; i < _slots.Count; i++) _slots[i].HasTarget = false;
        }

        /// <summary>
        /// 這個目標的狀態：只記一個時永遠是同一份（Ask 看目標換了沒）；分開記時找這個目標的，沒有就新增，
        /// 順便清掉很久沒被問到的。
        /// </summary>
        internal Slot SlotFor(object target, float now)
        {
            if (!_perTarget)
            {
                if (_slots.Count == 0) _slots.Add(new Slot());
                return _slots[0];
            }
            Slot found = null;
            for (int i = _slots.Count - 1; i >= 0; i--)
            {
                var s = _slots[i];
                if (ReferenceEquals(s.Target, target)) found = s;
                else if (now - s.LastAsked > TooltipGate.ForgetAfter) _slots.RemoveAt(i);
            }
            if (found == null)
            {
                found = new Slot();
                _slots.Add(found);
            }
            return found;
        }
    }

    /// <summary>一個目標的計時狀態：目標、上一次被問到的幀與時間、開始時間、要等多久、上一次的回答。</summary>
    sealed class Slot
    {
        internal bool HasTarget;
        internal object Target;
        internal int LastFrame;
        internal float LastAsked;
        internal float Start;
        internal float Wait;
        /// <summary>這個目標是不是「接著看下一個」（等的是第二段延遲）。</summary>
        internal bool Chained;
        /// <summary>上一次的回答是不是「可以顯示」。</summary>
        internal bool Shown;
    }

    /// <summary>Ask 的回答。</summary>
    readonly struct Answer
    {
        /// <summary>可以顯示（放行遊戲原本的方法）。</summary>
        internal readonly bool Show;
        /// <summary>這一次是換了新目標（除錯 log 每個目標只記這一次）。</summary>
        internal readonly bool NewTarget;
        /// <summary>
        /// 進入等待的那一刻：不能顯示，而且換了新目標或上一次還在顯示。兩個攔截都只在這一刻藏一次舊的提示框，
        /// 不每幀藏：物品的提示框也給動作回饋用，那些要照原版立刻出現。
        /// </summary>
        internal readonly bool EnterWait;
        /// <summary>這個目標要等的秒數。</summary>
        internal readonly float Wait;
        /// <summary>這個目標是「接著看下一個」。</summary>
        internal readonly bool Chained;

        internal Answer(bool show, bool newTarget, bool enterWait, float wait, bool chained)
        {
            Show = show;
            NewTarget = newTarget;
            EnterWait = enterWait;
            Wait = wait;
            Chained = chained;
        }
    }
}
