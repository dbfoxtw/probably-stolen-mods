using System;

namespace ProbablyStolenTodo
{
    /// <summary>這一幀要叫遊戲的哪個 API（<see cref="AutosaveBlock.Next"/>）：不叫、擋住自動存檔、解除。</summary>
    enum AutosaveCall { None, Block, Unblock }

    /// <summary>
    /// 「跟著遊戲存檔」時編輯中（打字、拖動排列、按住 ↻ 留著的空白列）擋住遊戲的自動存檔（遊戲 1.0.1.6 起）的狀態與判斷。不碰 Unity，離線測試直接測。
    /// TodoMod 每一幀用 <see cref="Want"/> 算「該不該擋」，交給 <see cref="Next"/>：和上次套用的狀態不同時才回傳要叫哪個，其他幀不碰遊戲；
    /// 叫完把結果交給 <see cref="Done"/>。
    /// 不用輸入框的 onSelect／onDeselect 在變的那一刻叫：漏一次解除，遊戲就再也不自動存檔（例如輸入框被整張重建、停用時
    /// 不一定收得到 onDeselect）；每幀比對狀態的話，漏了下一幀就自己補上。每幀只比兩個 bool，不貴。
    /// 叫遊戲失敗（丟例外）時寧可多叫一次解除：擋的那一次失敗也當成遊戲那邊可能擋著（<see cref="MaybeBlocked"/>），
    /// 之後不擋時照樣叫解除；失敗後隔 <see cref="RetryDelay"/> 秒才再試，一直失敗時不會每幀丟例外。
    /// 例外：這版遊戲根本沒有這個 API（<see cref="MissingApi"/>）時不再試，停用（<see cref="Disabled"/>）。
    /// </summary>
    sealed class AutosaveBlock
    {
        /// <summary>叫遊戲失敗後，隔多久（秒，Time.unscaledTime）才再試。</summary>
        internal const float RetryDelay = 1f;

        /// <summary>確定擋著：上次擋住成功、之後還沒解除。</summary>
        public bool Blocked { get; private set; }

        /// <summary>
        /// 遊戲那邊可能還有我們的擋：叫過擋住（成功或失敗都算），還沒確定解除。不擋的時候看它決定要不要叫解除（OnDisable 也看它）。
        /// </summary>
        public bool MaybeBlocked { get; private set; }

        /// <summary>
        /// 停用了：判斷是 1.0.1.6 以後，叫遊戲時卻發現這版沒有擋或解除自動存檔的 API（例如以後的遊戲改了 API）。
        /// 之後 <see cref="Next"/> 一律不叫，不然每秒再試、每次都丟例外，一直到關遊戲。
        /// </summary>
        public bool Disabled { get; private set; }

        /// <summary>上次叫遊戲失敗時，這個時間之前不再叫。</summary>
        float _retryAt = float.NegativeInfinity;

        /// <summary>
        /// 這一幀該不該擋：在店鋪、懸浮單活著、「跟著遊戲存檔」設定開著、攔得到遊戲存檔（和存檔點用的同一個條件）、懸浮單在編輯中（<see cref="Editing"/>）。
        /// editing 最後才問、前面有一個不成立就不問：它要讀每列輸入框的 isFocused（Unity），不在店鋪時不必每幀讀。
        /// </summary>
        public static bool Want(bool inStore, bool panelAlive, bool followGame, bool saveHooked, Func<bool> editing) =>
            inStore && panelAlive && followGame && saveHooked && editing();

        /// <summary>
        /// 懸浮單在編輯中、資料是半途的狀態，這時自動存檔會把半途的狀態寫進待辦檔（「跟著遊戲存檔」）：
        /// - 有輸入框有焦點（打字）。
        /// - 拖動排列中（拖動中直接搬資料、放開才算改動，2.2.3 GPT 發布審查 G2）。
        /// - 新增後還沒打字就按住 ↻、先留著的空白列（放開才決定留不留，G3）。
        /// 後兩個只在懸浮單顯示時算（anyFocused 本來就是）：藏起來時懸浮單的 Update 不跑，留著的狀態要等再顯示才清，
        /// 算進來的話藏著時會一直擋住自動存檔。
        /// </summary>
        public static bool Editing(bool anyFocused, bool visible, bool reordering, bool keptBlank) =>
            anyFocused || (visible && (reordering || keptBlank));

        /// <summary>
        /// 叫遊戲失敗的例外是不是「這版遊戲沒有這個 API」：Mono 在 JIT 時找不到成員丟 MissingMethodException／MissingFieldException
        /// （都是 MissingMemberException），找不到型別丟 TypeLoadException。這種再試也不會好；其他例外（API 本身出錯）照樣再試。
        /// </summary>
        public static bool MissingApi(Exception e) => e is MissingMemberException || e is TypeLoadException;

        /// <summary>
        /// 這一幀要叫哪個：want＝該不該擋（<see cref="Want"/>）；now＝現在的時間（秒）。
        /// 要擋而還沒確定擋著就擋；不擋而遊戲那邊可能還擋著就解除；其他（狀態沒變）不叫。上次失敗、還沒到再試的時間也不叫；停用了也不叫。
        /// </summary>
        public AutosaveCall Next(bool want, float now)
        {
            if (Disabled) return AutosaveCall.None;
            var call = want ? (Blocked ? AutosaveCall.None : AutosaveCall.Block)
                            : (MaybeBlocked ? AutosaveCall.Unblock : AutosaveCall.None);
            if (call != AutosaveCall.None && now < _retryAt) return AutosaveCall.None;
            return call;
        }

        /// <summary>
        /// 叫完遊戲的結果（ok＝沒有丟例外；missingApi＝丟的是 <see cref="MissingApi"/> 那種）。
        /// 擋住失敗：不算擋著（要擋時再試），但當成可能擋著（不擋時照樣叫解除）。
        /// 解除失敗：還可能擋著，之後照樣再試解除。失敗時記下再試的時間。
        /// 這版遊戲沒有這個 API：停用、不記可能擋著（擋的那次本來就沒擋成；解除不存在的話也解除不了，OnDisable 不必再叫）。
        /// </summary>
        public void Done(AutosaveCall call, bool ok, float now, bool missingApi)
        {
            if (call == AutosaveCall.None) return;
            if (!ok && missingApi)
            {
                Disabled = true;
                Blocked = false;
                MaybeBlocked = false;
                return;
            }
            if (call == AutosaveCall.Block)
            {
                MaybeBlocked = true;
                Blocked = ok;
            }
            else
            {
                Blocked = false;
                if (ok) MaybeBlocked = false;
            }
            _retryAt = ok ? float.NegativeInfinity : now + RetryDelay;
        }
    }
}
