using System;
using System.Collections.Generic;

namespace ProbablyStolenTodo
{
    /// <summary>
    /// 這次對照天數是誰觸發的（log 的措辭跟著換）：
    /// Poll＝每 0.5 秒的輪詢（1.0.1.6 起白天的自動存檔也用它，DayTracker.GameSaved）；Saved＝遊戲存檔的通知（結束這一天，天數剛加 1）；
    /// Woke＝遊戲官方的起床時機（ModHook.OnWakingUpEarly）。存檔與起床都照「結束這一天」的規則對照（TodoList.ApplyDay 的 dayEnded）。
    /// </summary>
    enum DayTrigger { Poll, Saved, Woke }

    /// <summary>
    /// 這一晚的狀態：睡覺（ModHook.OnGoingSleepEarly）時記下，起床時寫進 log、判斷天數有沒有變；
    /// 起床寫完、讀檔、回主選單、換一份待辦時清掉（由 DayTracker 管）。不碰 Unity，離線測試直接測。
    /// </summary>
    sealed class NightState
    {
        /// <summary>
        /// 收到睡覺的通知了（夜裡結算開始）。沒收到就起床，可能是夜裡結算一開始就出錯，也可能根本不是睡覺
        /// （別的 mod 白天自己打開早上的報告、整個跳過夜裡結算），所以那時的警告只寫「可能」。
        /// </summary>
        public bool Slept;
        /// <summary>睡覺時的天數（照實的值，可能是 0 或負的）；null＝讀不到。</summary>
        public int? SleepDay;
        /// <summary>夜裡結算跑完了（ModHook.OnGoingSleepLate，在 PlayerStore.EndNight 的最後一行）。</summary>
        public bool NightDone;
        /// <summary>睡覺後（沒收到睡覺時：上次讀檔、起床或換一份待辦後）收到遊戲存檔的通知。</summary>
        public bool Saved;
        /// <summary>
        /// 這一晚（上次清掉之後）換過日了：任何觸發（存檔、輪詢、起床）的對照走了玩到下一天。
        /// 沒收到睡覺時要靠它：存檔的通知或黑畫面期間的輪詢已經把「上次對照的天數」換成新的一天，起床時拿它比會誤判成天數沒變。
        /// </summary>
        public bool DayAdvanced;

        public void Reset()
        {
            Slept = NightDone = Saved = DayAdvanced = false;
            SleepDay = null;
        }

        /// <summary>睡覺：新的一晚，前一晚留下的（例如存檔的通知）清掉。</summary>
        public void Sleep(int? day)
        {
            Reset();
            Slept = true;
            SleepDay = day;
        }

        /// <summary>
        /// 起床時天數有沒有變（夜裡結算中途出錯時遊戲沒換日，照樣起床）：這一晚換過日（<see cref="DayAdvanced"/>）就是變了；
        /// 否則和睡覺時的天數比，沒收到睡覺或睡覺時讀不到，改和這次讀檔後上次對照的天數比（seenDay）。
        /// 兩邊有一個不知道就不判斷（回 false，照常對照）。
        /// 已知漏洞：這一晚剛換一份待辦（清掉了睡覺的紀錄）、之後輪詢照讀檔的規則對照到新的天數，起床時會誤判成沒變
        /// （只多一行寫「可能」的警告；天數和上次對照的一樣，照常對照也不會動，所以不影響勾選）。
        /// </summary>
        public bool DayUnchanged(int? wakeDay, int? seenDay)
        {
            if (DayAdvanced) return false;
            int? before = SleepDay ?? seenDay;
            return wakeDay != null && before != null && wakeDay.Value == before.Value;
        }
    }

    /// <summary>
    /// 同一次讀檔的兩個通知：攔 PlayerStore.LoadGame 的 postfix 與遊戲官方的 ModHook.OnGameLoadedLate。
    /// 原版兩個都會到（官方的在 LoadGame 最後一行、postfix 在它之後，同一幀），下一次輪詢時檢查，只到一個就寫警告；
    /// 一次輪詢都還沒跑就離開店鋪時，離開那時先檢查再清掉（不然留下的紀錄會遮住下一次讀檔的警告）。
    /// 不碰 Unity，離線測試直接測。
    /// </summary>
    sealed class LoadNotices
    {
        bool _official, _patch;

        public void Got(bool official)
        {
            if (official) _official = true;
            else _patch = true;
        }

        /// <summary>
        /// 檢查並清掉：只到其中一個時回傳警告那一行，其他回傳 null。
        /// patchHooked：攔截本來就沒掛上（Init 時已經寫過攔截失敗）時，只到官方的那個是預期的，不重複警告。
        /// </summary>
        public string Check(bool patchHooked)
        {
            string line = null;
            if (_official && !_patch && patchHooked)
                line = "遊戲讀檔時只收到遊戲官方的讀檔時機（OnGameLoadedLate），攔截 PlayerStore.LoadGame 的通知沒到"
                       + "（可能是排在前面的別的 mod 的攔截丟了例外）；每日待辦照常對照天數";
            else if (_patch && !_official)
                line = "遊戲讀檔時只收到攔截 PlayerStore.LoadGame 的通知，遊戲官方的讀檔時機（OnGameLoadedLate）沒到（很少見）；每日待辦照常對照天數";
            _official = _patch = false;
            return line;
        }
    }

    /// <summary>
    /// 換日診斷的 log 文字（對照天數那一行在 <see cref="TodoList.DescribeDay"/>）。
    /// 跟換日、每日待辦有關的都盡量含「每日待辦」四個字：請玩家搜這四個字貼 log。不碰 Unity，離線測試直接測。
    /// </summary>
    static class DayLog
    {
        /// <summary>天數的寫法：正的寫「第 N 天」；0 或負的照實寫值（例如神人開局的特質讓第一週是負的）。</summary>
        public static string Day(int day) => day > 0 ? $"第 {day} 天" : $"天數 {day}";

        static string DayOrUnknown(int? day) => day == null ? "讀不到遊戲的天數" : Day(day.Value);

        static string Counts(int done, int total) => $"每日待辦勾著 {done}／{total} 項";

        /// <summary>
        /// 睡覺（夜裡結算一開始）那一行，例如「睡覺：第 47 天（每日待辦勾著 3／7 項）」。
        /// bound：打開的待辦是遊戲目前這一場（不是的話數量沒有意義）。
        /// </summary>
        public static string Sleep(int? day, bool bound, int done, int total) =>
            $"睡覺：{DayOrUnknown(day)}（{(bound ? Counts(done, total) : "還沒打開這一場的待辦，不知道每日待辦勾了幾項")}）";

        /// <summary>
        /// 起床（打開早上的報告）那一行，例如「起床：第 48 天（夜裡結算跑完了；遊戲存檔的通知：有；每日待辦勾著 0／7 項）」。
        /// 數量是對照之前的：原版遊戲在存檔時已經換過日，這時已經取消勾選了。
        /// </summary>
        public static string Wake(int? day, NightState n, bool bound, int done, int total)
        {
            string night = !n.Slept ? "沒收到睡覺的通知"
                : n.NightDone ? "夜裡結算跑完了" : "夜裡結算沒跑完";
            string data = bound ? Counts(done, total) : "還沒打開這一場的待辦，每日待辦不對照";
            return $"起床：{DayOrUnknown(day)}（{night}；遊戲存檔的通知：{(n.Saved ? "有" : "沒有")}；{data}）";
        }

        /// <summary>
        /// 起床了但天數和睡覺時一樣（<see cref="NightState.DayUnchanged"/>）的警告：遊戲在黑畫面中途接住例外、照樣起床，
        /// 但天數沒加、也沒存檔。括號寫出斷在哪一段：夜裡結算（EndNight）沒跑完＝它中途出錯；跑完了＝它之後、天數加 1 之前。
        /// 遊戲接住例外時寫的那一行有 actionDuringBlack，堆疊看得出是哪個 mod。
        /// </summary>
        public static string WakeSameDay(int day, NightState n)
        {
            // 沒收到睡覺：不一定是睡覺（別的 mod 白天自己打開早上的報告也會走到這裡），只寫「可能」
            if (!n.Slept)
                return $"打開了早上的報告但天數沒變（還是{Day(day)}），也沒收到睡覺的通知：如果剛剛是睡覺，夜裡結算可能一開始就出錯，"
                       + "遊戲沒換日也沒存檔，請在遊戲的 log 搜 actionDuringBlack 看是哪裡出錯；每日待辦不動";
            string where = n.NightDone ? "夜裡結算跑完了，出錯在那之後、天數加 1 之前" : "夜裡結算沒跑完，在夜裡結算中途出錯";
            return $"起床了但天數沒變（還是{Day(day)}；{where}）：夜裡結算中途出錯，遊戲沒換日也沒存檔，每日待辦不動；"
                   + "請在遊戲的 log 搜 actionDuringBlack 看是哪裡出錯";
        }

        /// <summary>結束這一天（存檔、起床）時從哪裡來的：寫進沒對照的原因。</summary>
        static string When(DayTrigger t) => t == DayTrigger.Woke ? "起床時" : "遊戲存檔時";

        /// <summary>存檔或起床時不在店鋪畫面（原版只在店鋪場景存檔、起床）。</summary>
        public static string NotInStore(DayTrigger t) => $"{When(t)}不在店鋪畫面，每日待辦沒有對照天數";

        /// <summary>存檔或起床時讀不到遊戲的天數（StoreStation、PlayerStore 不在）。</summary>
        public static string NoDay(DayTrigger t) => $"{When(t)}讀不到遊戲的天數，每日待辦沒有對照";

        /// <summary>
        /// 天數是 0 或負的：照舊不對照，寫出值。存檔、起床、輪詢共用「這次讀檔寫過了」，每次讀檔最多寫一次
        /// （DayTracker 記；睡覺、起床那兩行本來就寫出天數的值）。
        /// </summary>
        public static string NonPositive(int day, DayTrigger t) => t == DayTrigger.Poll
            ? $"天數是 {day}（0 或負的天數不對照），每日待辦先不對照"
            : $"{When(t)}天數是 {day}（0 或負的天數不對照），每日待辦沒有對照";

        /// <summary>
        /// 懸浮單勾選、取消勾選一條每日待辦。**不寫待辦的文字**：玩家會把 log 貼到公開的留言，內容可能是私人的。
        /// doneDay：勾選後記的天數（null＝這次讀檔後還沒對照到天數，之後對照時補記）；done、total：改完之後的數量。
        /// </summary>
        public static string Check(bool checkedNow, int? doneDay, int done, int total)
        {
            if (!checkedNow) return $"取消勾選 1 條每日待辦（現在勾著 {done}／{total} 項）";
            string day = doneDay != null ? $"記在{Day(doneDay.Value)}" : "還不知道今天是第幾天，之後對照時補記";
            return $"勾選 1 條每日待辦（{day}；現在勾著 {done}／{total} 項）";
        }

        /// <summary>
        /// 第一次進店時列出有載入的 mod：照遊戲的載入順序、ID 與版本。
        /// 遊戲自己寫的 mod 清單沒有我們的前綴，玩家搜不到；玩家自己列又只列他覺得相關的。
        /// </summary>
        public static string ModList(IList<(string id, string version)> mods)
        {
            var parts = new List<string>();
            foreach (var (id, version) in mods)
                parts.Add(string.IsNullOrEmpty(version) ? id : $"{id} {version}");
            return $"載入的 mod（{mods.Count} 個，每日待辦的診斷用）：{(parts.Count == 0 ? "（無）" : string.Join("、", parts))}";
        }

        /// <summary>Harmony 的攔法，照執行的順序排（寫 log 用）。</summary>
        static readonly string[] Kinds = { "prefix", "postfix", "transpiler", "finalizer" };

        /// <summary>
        /// 別的 mod 攔了換日用到的遊戲方法：patches 是（方法、Harmony 的 owner、攔法）的清單，ownOwner（我們自己，
        /// mod.dbfoxtw.todo）排除。方法、owner 照字母排，每個 owner 寫出它的攔法，例如
        /// 「別的 mod 也攔了每日待辦換日用到的遊戲方法：PlayerStore.SaveGame ← mod.a（prefix、finalizer）、mod.b（postfix）；…」。
        /// </summary>
        public static string PatchSummary(IEnumerable<(string method, string owner, string kind)> patches, string ownOwner)
        {
            // 方法 → owner → 攔法（有哪幾種）
            var byMethod = new SortedDictionary<string, SortedDictionary<string, HashSet<string>>>(StringComparer.Ordinal);
            foreach (var (method, owner, kind) in patches)
            {
                if (owner == ownOwner) continue;
                if (!byMethod.TryGetValue(method, out var owners))
                    byMethod[method] = owners = new SortedDictionary<string, HashSet<string>>(StringComparer.Ordinal);
                string o = string.IsNullOrEmpty(owner) ? "（不明）" : owner;
                if (!owners.TryGetValue(o, out var kinds)) owners[o] = kinds = new HashSet<string>();
                kinds.Add(kind);
            }
            if (byMethod.Count == 0)
                return "別的 mod 都沒有攔每日待辦換日用到的遊戲方法（存檔、讀檔、夜裡結算、天數加 1、結束這一天的按鈕與它的回呼、打開早上的報告）";
            var methods = new List<string>();
            foreach (var m in byMethod)
            {
                var owners = new List<string>();
                foreach (var o in m.Value)
                {
                    var ks = new List<string>();
                    foreach (var k in Kinds) if (o.Value.Contains(k)) ks.Add(k);
                    foreach (var k in o.Value) if (Array.IndexOf(Kinds, k) < 0) ks.Add(k); // 不認得的攔法照樣寫出來
                    owners.Add($"{o.Key}（{string.Join("、", ks)}）");
                }
                methods.Add($"{m.Key} ← {string.Join("、", owners)}");
            }
            return $"別的 mod 也攔了每日待辦換日用到的遊戲方法：{string.Join("；", methods)}";
        }

        /// <summary>
        /// 店鋪場景卸載的順序反過來：卸載的不是最後一次載入的那個店鋪場景，舊的比新的晚卸載。
        /// 我們照舊當成離開店鋪（行為不改），懸浮單就停住了，直到下次進店鋪。
        /// </summary>
        public static string UnloadOrder() =>
            "舊的店鋪場景比新的晚卸載（在店裡直接重新載入店鋪場景的 mod，例如快速讀檔）：懸浮單會停住、每日待辦不再對照天數，回主選單再讀檔就好";
    }
}
