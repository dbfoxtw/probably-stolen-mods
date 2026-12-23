using System;
using System.Reflection;

namespace ProbablyStolenExchangePreview
{
    /// <summary>
    /// 遊戲的存檔寫成時才寫 mod 的資料檔，兩邊才對得上：
    /// - 晚上：夜間服務跑完時那晚的報告與追蹤先留在記憶體（SlotRecord.NightPending），遊戲接著存檔、寫成了才寫。
    ///   那次沒寫成、當掉、當晚遊戲結束時，重讀的是前一份存檔，資料檔也還是前一份。
    /// - 白天（VERSION 101-Rev6 起的自動存檔、102 起暫停選單的「儲存遊戲」）：白天拿出垃圾桶過的（ExchangePreviewMod.TakenOut）
    ///   平常只記在記憶體。白天存檔時垃圾桶的內容也存進去了，讀那種存檔時記憶體歸零，拿出來又放回去的會重新算待收貨，
    ///   所以遊戲存完就把它一起寫進資料檔，讀回同一份存檔時再接上。
    ///
    /// 怎麼認是同一份存檔（LoadedAt）：
    /// - PlayerStore.runPlayTimeSeconds（這場玩了幾秒，會寫進存檔）要完全相等：遊戲只在 SaveGame 寫檔之前把它加上去，
    ///   所以存完時、讀完時都等於那份檔裡的值（ES3 寫 float 用來回不變的格式）。
    /// - 讀的不能是備份：讀過早上的備份、重玩再存檔時，原本最新的那份白天的存檔會被搬進備份，讀它會接到另一條時間線的紀錄，
    ///   該提醒的反而不提醒。玩的秒數多半分得出來，但自動存檔的時間幾乎固定，從同一份早上的存檔開始兩次，第一次自動存檔的秒數可能一樣
    ///   （2026-12-22 審查發現）。備份裡的那份不接沒有損失：之後又存過一次，記的已經是別份的了。
    ///
    /// 存檔的通知用官方的 ModHook.OnGameSaved（PlayerStore.SaveGame 的最後；白天、晚上、開新遊戲都會觸發），
    /// 有沒有真的寫成看 PlayerStore.LastSaveWritten（檔案被鎖住時會跳過）。這兩個 101-Rev5（1.0.1.5）以前沒有，
    /// 程式裡直接引用的話，Rev5 上 Mono 編譯到就丟例外、對 Rev5 的遊戲檔也編不過，所以用反射拿（typeof 指向遊戲自己的型別，官方掃描直接放行）。
    /// 拿不到就整個不用（Connected 是 false）：沒有白天存檔的遊戲本來就不需要，晚上的資料照舊在夜間服務跑完時馬上寫。
    /// </summary>
    static class DaySave
    {
        static EventInfo _saved;
        static Action _handler;
        static PropertyInfo _written;

        /// <summary>接上了遊戲的存檔通知：晚上的資料等遊戲的存檔寫成才寫（NightReport.OnNightLate）；false 時馬上寫。</summary>
        internal static bool Connected;

        /// <summary>找遊戲的成員、訂閱存檔的事件（Init 時）。log 記一行有沒有接上，實機測試看 Player.log 就知道。不丟例外。</summary>
        internal static void Subscribe()
        {
            if (_handler != null) return;
            try
            {
                var saved = typeof(ModHook).GetEvent("OnGameSaved");
                var written = typeof(PlayerStore).GetProperty("LastSaveWritten");
                // 型別也要對：晚上的資料也靠它判斷存檔寫成了沒，接上了卻每次都判斷不出來的話，晚上的資料永遠不寫
                if (saved == null || written == null || written.PropertyType != typeof(bool))
                {
                    ExchangePreviewMod.Log.Msg("存檔通知：這版遊戲沒有（101-Rev5 以前），拿出垃圾桶過的照舊晚上才記、晚上的報告與追蹤照舊夜間服務跑完就寫進資料檔");
                    return;
                }
                _written = written;
                Action handler = OnGameSaved;
                saved.AddEventHandler(null, handler);
                _saved = saved;
                _handler = handler;
                Connected = true;
                ExchangePreviewMod.Log.Msg("存檔通知：遊戲的存檔寫成時才寫資料檔（晚上的報告與追蹤、白天拿出垃圾桶過的；ModHook.OnGameSaved）");
            }
            catch (Exception e)
            {
                Connected = false;
                ExchangePreviewMod.Log.Warning($"接不上遊戲的存檔通知，晚上的報告與追蹤改成夜間服務跑完就寫；讀白天的存檔時，拿出來又放回垃圾桶的會重新算待收貨：{e.GetType().Name}：{e.Message}");
            }
        }

        /// <summary>取消訂閱（OnDisable）。</summary>
        internal static void Unsubscribe()
        {
            if (_handler == null) return;
            try { _saved.RemoveEventHandler(null, _handler); }
            catch (Exception e) { ExchangePreviewMod.Log.Warning($"取消訂閱遊戲的存檔通知出錯：{e.GetType().Name}：{e.Message}"); }
            _handler = null;
            Connected = false;
        }

        /// <summary>
        /// 目前這份存檔的識別（見類別的說明）：存完檔時是剛存的那份，讀完檔時是剛讀的那份。還沒有 PlayerStore 時是 null。
        /// 先看 HasInstance：Instance 沒有實例時會順手建一個新的。
        /// </summary>
        internal static double? SavedAt => PlayerStore.HasInstance ? PlayerStore.Instance.runPlayTimeSeconds : (double?)null;

        /// <summary>
        /// 讀完檔時，剛讀的那份存檔的識別；讀的是備份時是 null（不接）。是不是備份看 NewGameData.saveFile，遊戲讀檔時
        /// （SaveFiles.ResolveLoadFile）就是看它決定讀哪個檔：最新那份是空的，備份是檔名。101-Rev5 也有。
        /// </summary>
        internal static double? LoadedAt
        {
            get
            {
                var data = NewGameData.Instance; // MonoBehaviour：用 != null（含已銷毀），不用 ?.
                return data != null && string.IsNullOrEmpty(data.saveFile) ? SavedAt : null;
            }
        }

        // 由遊戲那邊呼叫（事件），例外不能丟回去
        static void OnGameSaved()
        {
            if (!ExchangePreviewMod.Ready) return;
            try
            {
                // 沒寫成的話，存檔還是上一次的內容，資料檔也留在上一次（昨晚的資料還沒寫的話留著，等下一次寫成的存檔）
                if (!(SavedAt is double at)) return;
                if (!(_written.GetValue(PlayerStore.Instance, null) is bool written) || !written)
                {
                    if (ExchangePreviewMod.Debug) ExchangePreviewMod.Log.Msg("遊戲這次存檔沒寫成：資料檔不動");
                    return;
                }
                ExchangePreviewMod.OnGameSaved(at);
            }
            catch (Exception e) { ExchangePreviewMod.Log.Error($"遊戲存檔後的處理出錯：{e}"); }
        }
    }
}
