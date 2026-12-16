using System;
using System.Runtime.CompilerServices;

namespace ProbablyStolenTodo
{
    /// <summary>
    /// 遊戲 1.0.1.6（101-Rev6）才有的成員集中在這裡：白天的自動存檔（PlayerStore.IsAutosaving）、這次存檔有沒有寫成
    /// （PlayerStore.LastSaveWritten）、mod 擋住自動存檔（ModHelper.BlockAutosave／UnblockAutosave）。
    /// 同一份 DLL 也要在 1.0.1.5（101-Rev5，Steam 預設分支）跑，那邊沒有這些成員。
    /// Mono 在 JIT 編譯一個方法時，裡面引用的成員不存在就丟 MissingMethodException，同一個方法裡的 try 接不到，
    /// 所以每個實際碰到 Rev6 成員的都拆成 NoInlining 的小方法（JIT 失敗會落在叫它的那一行），
    /// 呼叫端先看 <see cref="Rev6"/>、再包 try（照壓塊提示的 MergeBlockSupported／QueryMergeBlockVersion、一鍵關窗的 SavingShown）。
    /// 有 try/catch 的方法 Mono 也不會內聯進呼叫端。
    /// </summary>
    static class GameVersion
    {
        static bool _checked, _rev6;
        static bool _autosavingWarned, _writtenWarned;

        /// <summary>
        /// 遊戲是 1.0.1.6 以後（有白天的自動存檔與上面那些成員）：ModHelper.IsGameVersionAtLeast（100-Rev14 起就有，Rev5、Rev6 都有），
        /// 只算一次、結果存起來（每幀都會問）。判斷失敗當成不是（不碰 Rev6 的成員，行為和 Rev5 一樣），寫一次警告。
        /// </summary>
        internal static bool Rev6
        {
            get
            {
                if (_checked) return _rev6;
                // 先設已算過：判斷失敗也不會每幀再試、每幀再寫
                _checked = true;
                try { _rev6 = QueryRev6(); }
                catch (Exception e)
                {
                    _rev6 = false;
                    TodoMod.Log.Warning($"判斷遊戲版本失敗，當成 1.0.1.6 以前（不擋自動存檔、存檔一律當成不是自動存檔、當成寫成了）：{LogPaths.Hide(e)}");
                }
                return _rev6;
            }
        }

        /// <summary>
        /// 這次 SaveGame 是不是遊戲白天的自動存檔（PlayerStore.AutoSave 在 SaveGame 前後設、還原，攔 SaveGame 的 postfix 當下讀得到）。
        /// 1.0.1.6 以前、讀失敗都當成不是（照舊當成結束這一天的存檔）；讀失敗寫一次警告。
        /// </summary>
        internal static bool Autosaving()
        {
            if (!Rev6) return false;
            try { return ReadAutosaving(); }
            catch (Exception e)
            {
                if (!_autosavingWarned)
                {
                    _autosavingWarned = true;
                    TodoMod.Log.Warning($"讀遊戲的「這次是不是自動存檔」失敗，當成不是（每日待辦照結束這一天的規則對照）：{LogPaths.Hide(e)}");
                }
                return false;
            }
        }

        /// <summary>
        /// 遊戲這次 SaveGame 真的寫成了沒有（存檔檔案被鎖住、跳過時是 false）。遊戲的 Debug.Log「Game NOT saved in Slot」不會出現在 Player.log，
        /// 看得到的是錯誤「[SaveGame] Slot file N stayed locked, save skipped this cycle」（或隔離失敗的「…save skipped this cycle.」）。
        /// SaveGame 本體一開頭設 false、最後設結果，本體跑了的話攔 SaveGame 的 postfix 讀到的是這一次的；
        /// 本體被別的 mod 的 prefix 跳過時沒人設，讀到的是上一次存檔的結果，所以呼叫端先看 Harmony 的 __runOriginal，
        /// 本體沒跑就不叫這裡（見 TodoMod.OnGameSaved）。
        /// 1.0.1.5 沒有這個成員，讀失敗時也一樣，都當成寫成了（照舊）；讀失敗寫一次警告。
        /// </summary>
        internal static bool SaveWritten()
        {
            if (!Rev6) return true;
            try { return ReadLastSaveWritten(); }
            catch (Exception e)
            {
                if (!_writtenWarned)
                {
                    _writtenWarned = true;
                    TodoMod.Log.Warning($"讀遊戲的「這次存檔有沒有寫成」失敗，當成寫成了：{LogPaths.Hide(e)}");
                }
                return true;
            }
        }

        /// <summary>
        /// 擋住遊戲的自動存檔（呼叫端先確認 <see cref="Rev6"/>）。回傳有沒有叫成（沒丟例外），失敗時 error 是例外，log 由呼叫端寫
        /// （這版遊戲根本沒有這個 API 時，呼叫端用 <see cref="AutosaveBlock.MissingApi"/> 分出來）。
        /// </summary>
        internal static bool TryBlockAutosave(string reason, out Exception error)
        {
            error = null;
            try
            {
                CallBlockAutosave(reason);
                return true;
            }
            catch (Exception e)
            {
                error = e;
                return false;
            }
        }

        /// <summary>
        /// 解除擋自動存檔（呼叫端先確認 <see cref="Rev6"/>）。回傳有沒有叫成（沒丟例外），失敗時 error 是例外；
        /// removed＝遊戲那邊原本有我們的擋（false：已經沒有了，例如從沒擋成）。
        /// </summary>
        internal static bool TryUnblockAutosave(out bool removed, out Exception error)
        {
            removed = false;
            error = null;
            try
            {
                removed = CallUnblockAutosave();
                return true;
            }
            catch (Exception e)
            {
                error = e;
                return false;
            }
        }

        // ── 實際碰遊戲成員的小方法：NoInlining，成員不在時的 JIT 失敗落在上面叫它們的 try 裡 ──

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool QueryRev6() => ModHelper.IsGameVersionAtLeast("1.0.1.6");

        /// <summary>先看 HasInstance：PlayerStore.Instance 沒有實例時會順手建一個新的。</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool ReadAutosaving() => PlayerStore.HasInstance && PlayerStore.Instance.IsAutosaving;

        /// <summary>沒有 PlayerStore 時當成寫成了（照舊）。</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool ReadLastSaveWritten() => !PlayerStore.HasInstance || PlayerStore.Instance.LastSaveWritten;

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void CallBlockAutosave(string reason) => ModHelper.BlockAutosave(TodoMod.ModId, reason);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool CallUnblockAutosave() => ModHelper.UnblockAutosave(TodoMod.ModId);
    }
}
