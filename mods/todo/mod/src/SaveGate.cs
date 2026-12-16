using System;

namespace ProbablyStolenTodo
{
    /// <summary>
    /// 遊戲存檔時存檔點做了什麼（<see cref="SaveGate.GameSaved"/>，呼叫端照它寫 log）：
    /// Nothing＝不用寫（不是「跟著遊戲存檔」、沒有改動）或寫失敗（TodoStore 已經寫了 log，改動留著）；
    /// Wrote＝寫進去了；Held＝遊戲這次存檔沒寫成，有改動留著等下一次遊戲存檔。
    /// </summary>
    enum GateSave { Nothing, Wrote, Held }

    /// <summary>
    /// 存檔點（設定頁，2026-10-04 使用者決定）：決定懸浮單的改動什麼時候寫進資料檔。不碰 Unity，離線測試 mod/verify 直接測。
    /// - 馬上存（預設）：改了就寫。
    /// - 跟著遊戲存檔：所有改動（勾選、新增、修改、刪除、排列）只記下「有改動」，等遊戲存檔（開新遊戲、按「結束這一天」，1.0.1.6 起還有白天的自動存檔）才寫。
    ///   在那之前讀檔或回主選單，資料檔還是上次遊戲存檔時的樣子，重新打開資料檔就等於丟掉這些改動，和遊戲本身一致。
    /// 分區與整張的展開／摺疊是畫面狀態，記在 settings.json，不經過這裡（兩種模式都馬上存）。
    /// </summary>
    sealed class SaveGate
    {
        readonly TodoStore _store;
        readonly Func<bool> _following;

        /// <param name="following">現在是不是「跟著遊戲存檔」（設定選了、而且攔得到遊戲存檔；攔不到時照樣馬上存，免得什麼都存不到）。</param>
        public SaveGate(TodoStore store, Func<bool> following)
        {
            _store = store;
            _following = following;
        }

        /// <summary>有改動還沒寫進資料檔（只有「跟著遊戲存檔」時會有）。</summary>
        public bool Dirty { get; private set; }

        /// <summary>懸浮單的資料改了。</summary>
        public void Changed(SlotData d)
        {
            if (d == null) return;
            if (_following()) { Dirty = true; return; }
            _store.Save(d);
        }

        /// <summary>
        /// 遊戲剛存檔：有還沒寫的改動就寫進去。寫失敗時留著「有改動」，下次遊戲存檔（或切回馬上存）再寫（TodoStore 寫了 log）。
        /// written＝遊戲這次真的寫成了存檔（1.0.1.6 起的 PlayerStore.LastSaveWritten；以前的版本一律 true）：
        /// 沒寫成（例如存檔檔案被別的程式鎖住，遊戲跳過這次）時不寫，留著「有改動」等下一次遊戲存檔，
        /// 不然待辦比遊戲的存檔新，讀檔回去對不上（1.0.1.5 上照舊是已知限制）。
        /// </summary>
        public GateSave GameSaved(SlotData d, bool written)
        {
            if (d == null || !Dirty || !_following()) return GateSave.Nothing;
            if (!written) return GateSave.Held;
            if (!_store.Save(d)) return GateSave.Nothing;
            Dirty = false;
            return GateSave.Wrote;
        }

        /// <summary>設定改了：不再跟著遊戲存檔時，把還沒寫的改動寫進去。回傳有沒有寫。寫失敗時留著「有改動」。</summary>
        public bool SettingsChanged(SlotData d)
        {
            if (d == null || !Dirty || _following()) return false;
            if (!_store.Save(d)) return false;
            Dirty = false;
            return true;
        }

        /// <summary>要重新打開資料檔（讀檔、換存檔）：還沒寫的改動不要了。回傳有沒有丟掉東西。</summary>
        public bool Discard()
        {
            bool had = Dirty;
            Dirty = false;
            return had;
        }
    }
}
