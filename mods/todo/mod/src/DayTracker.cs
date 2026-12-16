using System;
using System.Collections.Generic;

namespace ProbablyStolenTodo
{
    /// <summary>
    /// 一次通知（讀檔、存檔、睡覺、起床、輪詢）處理完的結果：資料有沒有改（呼叫端更新畫面、交給存檔點）、
    /// 要寫的 log（照順序，warning＝警告），Untrusted＝輪詢時天數還不能信（呼叫端決定要不要寫「還沒收到通知」的警告）。
    /// </summary>
    sealed class DayResult
    {
        public bool Changed;
        public bool Untrusted;
        public readonly List<(bool warning, string text)> Lines = new List<(bool, string)>();

        internal void Msg(string s) => Lines.Add((false, s));
        internal void Warn(string s) => Lines.Add((true, s));
    }

    /// <summary>
    /// 每日待辦換日的狀態與判斷，不碰 Unity：TodoMod 只負責接遊戲的通知、讀天數、
    /// 更新畫面、交給存檔點、寫 log，判斷都在這裡，離線測試可以照遊戲的順序（睡覺 → 天數加 1 → 存檔 → 輪詢 → 起床）一步一步跑。
    /// 遊戲的狀態當參數傳進來：data＝打開的待辦，而且是遊戲目前這一場（不是就傳 null）；inStore＝在店鋪畫面；
    /// readDay／day＝遊戲的天數（照實的值，讀不到是 null）。輪詢的天數用 Func 晚一點才讀：天數還不能信的時候不去碰 StoreStation
    /// （它的 Instance 沒有實例時會建一個新的）。
    /// 留在 TodoMod 的：「攔截失敗時綁定後過 3 秒才信」的計時（Time.unscaledTime，用 fallbackTrusted 傳進來）
    /// 與「進店鋪 10 秒還沒收到通知」的警告（一次進店只寫一次，也是計時）。
    /// </summary>
    sealed class DayTracker
    {
        /// <summary>
        /// 這次讀檔後上次對照到的遊戲天數；null＝綁定、遊戲讀檔或回主選單之後還沒對照過，下次對照走讀檔的規則。
        /// 面板勾選每日待辦時也用它當「今天」：還沒對照過就記 null，對照時補。
        /// </summary>
        public int? SeenDay { get; private set; }

        /// <summary>
        /// 遊戲的天數可以信了：這次進店鋪後遊戲讀過檔、存過檔或起床了（StoreStation 已經是這場遊戲的）。
        /// 剛切換存檔的那一下，StoreStation 可能還是上一場的，拿它的天數會誤把每日待辦取消勾選。
        /// </summary>
        public bool Trusted { get; private set; }

        /// <summary>這一晚的狀態。</summary>
        public readonly NightState Night = new NightState();

        readonly LoadNotices _loads = new LoadNotices();
        /// <summary>這次讀檔寫過「天數是 0 或負的」了（存檔、起床、輪詢共用，每次讀檔最多一次）。</summary>
        bool _nonPositiveWarned;

        /// <summary>
        /// 遊戲讀完存檔（official：官方的 OnGameLoadedLate；否則是攔 LoadGame 的 postfix）：天數可以信了，
        /// 天數的變化不是玩到下一天（照讀檔的規則對照），這一晚的狀態清掉。兩個通知效果相同，重複做沒關係。
        /// </summary>
        public void Loaded(bool official)
        {
            _loads.Got(official);
            Trusted = true;
            SeenDay = null;
            Night.Reset();
            _nonPositiveWarned = false;
        }

        /// <summary>
        /// 打開（或重新打開）一槽的待辦：下次對照天數走讀檔的規則；這一晚的狀態清掉（開新遊戲那次的存檔通知在打開之前，不算這一晚的）。
        /// </summary>
        public void Bound()
        {
            SeenDay = null;
            Night.Reset();
            _nonPositiveWarned = false;
        }

        /// <summary>輪詢時檢查同一次讀檔的兩個通知，只到一個時回傳警告那一行。</summary>
        public string CheckLoads(bool patchHooked) => _loads.Check(patchHooked);

        /// <summary>
        /// 離開店鋪（回主選單）：下次進來可能是另一場遊戲，等遊戲讀完檔再信天數，天數照讀檔的規則對照。
        /// 讀檔通知的紀錄先檢查再清（一次輪詢都還沒跑就離開時，不然會遮住下一次讀檔的警告），只到一個時回傳警告。
        /// </summary>
        public string LeftStore(bool patchHooked)
        {
            string warning = _loads.Check(patchHooked);
            Trusted = false;
            SeenDay = null;
            Night.Reset();
            _nonPositiveWarned = false;
            return warning;
        }

        /// <summary>
        /// 遊戲存檔的通知（不管是不是這一場）：天數可以信了。回傳是這一場的話呼叫端接著用 <see cref="Compare"/> 對照時要用的觸發
        /// （TodoMod 與離線測試共用，傳錯規則測試抓得到）：
        /// - 不是自動存檔（開新遊戲、結束這一天、1.0.1.5 的存檔、別的 mod 直接叫的存檔）：這一晚記「存檔的通知：有」，
        ///   用 DayTrigger.Saved（結束這一天的規則）。
        /// - 白天的自動存檔（autosave，1.0.1.6 起的 PlayerStore.IsAutosaving）：不是結束這一天，只把天數當成可信；
        ///   不記這一晚的存檔通知（白天的自動存檔不該讓起床那行誤記成收到了結束這一天的存檔）；用 DayTrigger.Poll（輪詢的規則）：
        ///   天數沒變不動、不寫，這次讀檔還沒對照過就走讀檔的規則（照「結束這一天」的話會把今天勾的取消掉）。
        /// </summary>
        public DayTrigger GameSaved(bool autosave)
        {
            Trusted = true;
            if (autosave) return DayTrigger.Poll;
            Night.Saved = true;
            return DayTrigger.Saved;
        }

        /// <summary>睡覺（夜裡結算一開始）：新的一晚，記下睡前天數，寫一行。</summary>
        public DayResult Sleep(int? day, SlotData data)
        {
            Night.Sleep(day);
            var r = new DayResult();
            var (done, total, _) = data != null ? TodoList.DailyCounts(data.Items) : default;
            r.Msg(DayLog.Sleep(day, data != null, done, total));
            return r;
        }

        /// <summary>夜裡結算跑完：只記下來，起床那行寫。</summary>
        public void NightDone() => Night.NightDone = true;

        /// <summary>
        /// 起床（打開早上的報告）：天數可以信了。先寫起床那一行，再：
        /// - 天數沒變（<see cref="NightState.DayUnchanged"/>）：寫警告、不對照。不能照「結束這一天」對照：
        ///   這次讀檔後還沒對照過天數時會被當成換日，把今天勾的取消掉。
        /// - 其他、是這一場：照「結束這一天」的規則對照（存檔的通知或輪詢已經換過日的話，天數和剛對照的一樣，不動也不寫）。
        /// 對照完才清掉這一晚的狀態：起床時換的日不能留到下一晚（不然下一晚的「天數沒變」判斷會被它蓋掉）。
        /// </summary>
        public DayResult Wake(int? day, bool inStore, SlotData data)
        {
            Trusted = true;
            var r = new DayResult();
            var (done, total, _) = data != null ? TodoList.DailyCounts(data.Items) : default;
            r.Msg(DayLog.Wake(day, Night, data != null, done, total));
            if (Night.DayUnchanged(day, SeenDay)) r.Warn(DayLog.WakeSameDay(day.Value, Night));
            else if (data != null)
            {
                var c = Compare(DayTrigger.Woke, data, inStore, () => day);
                r.Changed = c.Changed;
                r.Lines.AddRange(c.Lines);
            }
            Night.Reset();
            return r;
        }

        /// <summary>
        /// 每日待辦對照遊戲天數（規則見 <see cref="TodoList.ApplyDay"/>）：這次讀檔後第一次對照走讀檔的規則；
        /// 天數比上次對照的大才是玩到下一天；同一天不動。存檔、起床照「結束這一天」（這次還沒對照過天數也算玩到下一天；
        /// 1.0.1.6 起白天的自動存檔除外，<see cref="GameSaved"/> 給的是輪詢的規則）。
        /// 下面沒對照就回去的地方，結束這一天時寫一行原因；天數 0 或負的不對照、每次讀檔最多寫一次值。
        /// 輪詢時天數還不能信（Trusted 是 false，攔截也沒失敗到要用 fallbackTrusted）就回 Untrusted，不讀天數。
        /// 走了玩到下一天就記下「這一晚換過日了」。
        /// </summary>
        public DayResult Compare(DayTrigger trigger, SlotData data, bool inStore, Func<int?> readDay, bool fallbackTrusted = false)
        {
            var r = new DayResult();
            bool dayEnded = trigger != DayTrigger.Poll;
            if (data == null || !inStore)
            {
                // 結束這一天時呼叫端先確認是這一場了，只剩不在店鋪畫面（原版遊戲只在店鋪場景存檔、起床）
                if (dayEnded) r.Warn(DayLog.NotInStore(trigger));
                return r;
            }
            if (!Trusted && !fallbackTrusted)
            {
                r.Untrusted = true;
                return r;
            }
            int? day = readDay();
            if (day == null)
            {
                if (dayEnded) r.Warn(DayLog.NoDay(trigger));
                return r;
            }
            if (day.Value <= 0)
            {
                if (!_nonPositiveWarned)
                {
                    _nonPositiveWarned = true;
                    r.Warn(DayLog.NonPositive(day.Value, trigger));
                }
                return r;
            }
            var seen = SeenDay;
            SeenDay = day;
            r.Changed = TodoList.ApplyDayWithLog(data, seen, day.Value, trigger, out string line, out bool advanced);
            if (advanced) Night.DayAdvanced = true;
            if (line != null) r.Msg(line);
            return r;
        }
    }
}
