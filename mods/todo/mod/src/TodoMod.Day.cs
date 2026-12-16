using System;
using UnityEngine;

namespace ProbablyStolenTodo
{
    /// <summary>
    /// 每日待辦對照遊戲天數（換日）與它的診斷 log。判斷都在不碰 Unity 的 DayTracker（離線測試照遊戲的順序跑），
    /// 這裡只接遊戲的通知、讀天數、更新畫面、交給存檔點、寫 log。
    /// 換日的觸發有三個（DayTrigger）：每 0.5 秒的輪詢、遊戲存檔的通知（結束這一天；1.0.1.6 起白天的自動存檔照輪詢的規則）、遊戲官方的起床時機。
    /// 原版遊戲是「睡覺 → 天數加 1 → 存檔 → 黑畫面 → 起床」：存檔的通知那時就換日，起床時天數和剛對照的一樣、不動。
    /// 存檔被別的 mod 跳過時，黑畫面從存檔那段到起床至少隔約 1 秒，通常是輪詢先換日；起床是保險（讀檔的通知也沒到、
    /// 輪詢不對照時在這裡換日），並負責分出夜裡有沒有出錯。
    /// </summary>
    public sealed partial class TodoMod
    {
        /// <summary>換日的狀態與判斷（上次對照的天數、天數可不可以信、這一晚的狀態、讀檔的兩個通知）。</summary>
        readonly DayTracker _day = new DayTracker();
        /// <summary>遊戲開著的期間已經列過載入的 mod 與攔截了（第一次進店鋪後的第一次輪詢）。</summary>
        bool _modsLogged;

        /// <summary>
        /// 遊戲剛讀完存檔：天數可以信了；下次輪詢重新打開這一槽的待辦。
        /// official：遊戲官方的 ModHook.OnGameLoadedLate；否則是攔 PlayerStore.LoadGame 的 postfix。同一次讀檔兩個都會到、效果相同
        /// （重複做一次沒關係），只到一個時下次輪詢寫警告。
        /// </summary>
        void OnGameLoaded(bool official)
        {
            _day.Loaded(official);
            _reload = true;
            _nextPoll = 0;
        }

        /// <summary>
        /// 遊戲剛跑完存檔（開新遊戲、按「結束這一天」後，這兩個時天數已經加 1；1.0.1.6 起還有白天的自動存檔，天數沒變）：
        /// 馬上對照天數，每日待辦在同一刻重置，不用等下一次輪詢。
        /// 1.0.1.5 的存檔只有前兩個時機，開新遊戲那次被 IsCurrentRun 擋掉，走到對照的一定是結束這一天
        /// （讀檔的通知沒到、這次還沒對照過天數時，照樣算玩到下一天）。
        /// 1.0.1.6 起的白天自動存檔：不算結束這一天，只把天數當成可信、照輪詢的規則對照
        /// （天數沒變不動、不寫；這次讀檔還沒對照過就走讀檔的規則），不然白天自動存檔一次就把今天勾的取消掉。
        /// 「跟著遊戲存檔」照樣在自動存檔時寫待辦；遊戲這次存檔沒寫成時不寫。
        /// ranOriginal：SaveGame 本體有沒有跑（Harmony 的 __runOriginal）。被別的 mod 的 prefix 跳過時當成寫成了（照舊）：那時遊戲的 LastSaveWritten 是上一次存檔的，讀了會在上一次沒寫成時誤報這次沒寫成。
        /// 不做成「本體被跳過就不寫待辦」：有的 mod 可能用自己的方式取代遊戲的存檔，那樣「跟著遊戲存檔」會永遠不寫。
        /// </summary>
        void OnGameSaved(bool ranOriginal)
        {
            // 這兩個都要在 postfix 當下讀：IsAutosaving 在 AutoSave 的 finally 就設回 false，LastSaveWritten 下次存檔就換了。
            // 1.0.1.5 沒有這兩個成員：當成不是自動存檔、寫成了（照舊）。
            // IsAutosaving 是 AutoSave 在 SaveGame 外面設的，本體被跳過也照樣是這一次的值；LastSaveWritten 是本體設的，本體沒跑就不讀
            bool autosave = GameVersion.Autosaving();
            bool written = !ranOriginal || GameVersion.SaveWritten();
            if (!ranOriginal && _debug) Log.Msg("遊戲的存檔本體被別的 mod 跳過（Harmony 的 __runOriginal 是 false），當成存檔寫成了");
            var trigger = _day.GameSaved(autosave);
            if (!IsCurrentRun())
            {
                string game = GameState.TryGetRun(out int slot, out string runId) ? $"第 {slot} 槽，runID {runId}" : "讀不到遊戲的存檔槽";
                if (autosave)
                {
                    // 自動存檔不是開新遊戲，下面那行的「是正常的」不適用；這一槽的待辦打開失敗、沒綁定時每次自動存檔都會走到這裡，
                    // 平常不寫（打開失敗時已經寫過警告），除錯模式才寫
                    if (_debug)
                        Log.Msg(_data == null
                            ? $"遊戲自動存檔（{game}）：還沒打開這一場的待辦，每日待辦不動、待辦不寫"
                            : $"遊戲自動存檔（{game}）：和打開的待辦（第 {_data.Slot} 槽，runID {_data.RunId}）不是同一場，每日待辦不動、待辦不寫");
                    return;
                }
                // 開新遊戲的那次存檔：綁定的還是上一場（或還沒綁定），不動。照樣寫一行：存檔的通知有到；
                // 寫出兩邊的槽位與 runID，不是開新遊戲時（例如一直沒綁定成功）一眼看得出來
                Log.Msg(_data == null
                    ? $"遊戲存檔（{game}）：還沒打開任何一槽的待辦，每日待辦不動（開新遊戲的那次存檔是正常的）"
                    : $"遊戲存檔（{game}）：和打開的待辦（第 {_data.Slot} 槽，runID {_data.RunId}）不是同一場，每日待辦不動（開新遊戲的那次存檔是正常的）");
                return;
            }
            // 打到一半的字也算進這次存檔。自動存檔時平常不會走到打字中（編輯中擋住了自動存檔，見 UpdateAutosaveBlock），
            // 萬一同一幀競速漏了，照舊結束輸入框
            if (_settings.FollowGame) _panel?.FlushEdits();
            Apply(_day.Compare(trigger, _data, _inStore, ReadDay));
            switch (_gate.GameSaved(_data, written))
            {
                case GateSave.Wrote:
                    Log.Msg($"跟著遊戲存檔{(autosave ? "（自動存檔）" : "")}：寫入第 {_data.Slot} 槽的待辦（{_data.Items.Count} 項）");
                    break;
                case GateSave.Held:
                    Log.Warning($"遊戲這次{(autosave ? "自動" : "")}存檔沒寫成（遊戲的 log 有 save skipped），跟著遊戲存檔：第 {_data.Slot} 槽的待辦先不寫，等下次遊戲存檔");
                    break;
            }
        }

        /// <summary>睡覺（ModHook.OnGoingSleepEarly：PlayerStore.EndNight 前段，夜裡結算一開始；天數還沒加 1）。</summary>
        void OnSleep() => Apply(_day.Sleep(ReadDay(), IsCurrentRun() ? _data : null));

        /// <summary>夜裡結算跑完（ModHook.OnGoingSleepLate：EndNight 的最後一行）。</summary>
        void OnNightDone() => _day.NightDone();

        /// <summary>
        /// 起床（ModHook.OnWakingUpEarly：StartOfDayUIManager.OpenUI 第一行，遊戲只在結束這一天的黑畫面之後呼叫，讀檔不會）。
        /// 起床不是存檔：不呼叫 _gate.GameSaved，改動照輪詢那樣交給 _gate.Changed（「跟著遊戲存檔」時等下次遊戲存檔才寫）。
        /// </summary>
        void OnWake() => Apply(_day.Wake(ReadDay(), _inStore, IsCurrentRun() ? _data : null));

        /// <summary>
        /// 輪詢時對照天數（呼叫端已經確認是這一場）。攔截不到遊戲讀檔或存檔時，退而求其次：綁定或進店鋪後過 3 秒才信天數。
        /// </summary>
        void PollDay()
        {
            bool hooks = GameHooks.SaveHooked && GameHooks.LoadHooked;
            var r = _day.Compare(DayTrigger.Poll, _data, _inStore, ReadDay, fallbackTrusted: !hooks && Time.unscaledTime - _bindTime >= 3f);
            if (r.Untrusted) WarnUntrusted(hooks);
            Apply(r);
        }

        /// <summary>
        /// 套用一次換日判斷的結果：先更新畫面、標記存檔，log 最後寫（診斷不能影響行為：寫 log 萬一出錯，資料改了也已經標記要存）。
        /// </summary>
        void Apply(DayResult r)
        {
            if (r.Changed && _data != null)
            {
                _panel?.RefreshChecks();
                _gate.Changed(_data);
            }
            foreach (var (warning, text) in r.Lines)
            {
                if (warning) Log.Warning(text);
                else Log.Msg(text);
            }
        }

        /// <summary>遊戲天數的照實的值；不在店鋪畫面（StoreStation.Instance 會順手建一個新的）或讀不到時 null。</summary>
        int? ReadDay() => _inStore && GameState.TryGetDay(out int day) ? day : (int?)null;

        /// <summary>綁定中的待辦是不是遊戲目前這一場（切換存檔的途中可能還是上一場的）。</summary>
        bool IsCurrentRun() =>
            _data != null && GameState.TryGetRun(out int slot, out string runId) && slot == _data.Slot && runId == _data.RunId;

        /// <summary>
        /// 攔截都掛上了，進店鋪（或打開這一槽）10 秒後還沒收到遊戲讀檔或存檔的通知：寫一次警告。
        /// 正常讀檔、開新遊戲都在進店鋪的第一幀就收到（EmporiumEntry.Start 裡的 LoadGame、InitialSave），等不到表示讀檔中途丟了例外，
        /// 或排在前面的別的 mod 的攔截丟例外、我們的沒跑到（讀檔另有官方時機當備援，兩個都沒到更少見）。
        /// 這時白天勾的每日待辦不知道是第幾天，要等遊戲存檔（結束這一天，1.0.1.6 起也包括白天的自動存檔）或起床的通知才對照。
        /// 攔截本身沒掛上時（hooks 是 false）Init 已經寫過，這裡不重複。
        /// </summary>
        void WarnUntrusted(bool hooks)
        {
            if (!hooks || _untrustedWarned || Time.unscaledTime - _bindTime < 10f) return;
            _untrustedWarned = true;
            Log.Warning("進店鋪 10 秒了還沒收到遊戲讀檔或存檔的通知，每日待辦先不對照天數（遊戲存檔或起床的通知到了才會對照）");
        }

        /// <summary>
        /// 列出載入的 mod、別的 mod 攔了哪些換日用到的遊戲方法：遊戲開著的期間只寫一次，在第一次進店鋪後的第一次輪詢
        /// （那時別的 mod 都載入、攔截都掛好了）。各自接住例外：診斷失敗不能擋到輪詢。
        /// </summary>
        void LogOtherMods()
        {
            try { Log.Msg(DayLog.ModList(GameState.LoadedMods())); }
            catch (Exception e) { Log.Warning($"列出載入的 mod 失敗（每日待辦的診斷用）：{LogPaths.Hide(e.Message)}"); }
            try { Log.Msg(DayLog.PatchSummary(GameState.DayPatches(), HarmonyId)); }
            catch (Exception e) { Log.Warning($"列出別的 mod 的攔截失敗（每日待辦的診斷用）：{LogPaths.Hide(e.Message)}"); }
        }
    }
}
