using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ProbablyStolenCloseAllWindows
{
    /// <summary>
    /// 一個存檔槽鎖住了哪些箱子／機器。不放進遊戲存檔：存在 mod 自己的檔案，
    /// RunId 是遊戲存檔的 playerStore.runID（每開一場新遊戲換一個），同一槽開了新遊戲就整份重來。
    /// Locked 是物品編號（GameItem.uniqueId，遊戲自己記視窗位置也用它，讀檔後不變；固定設施是負數）。
    /// 格式和 Demo（MelonLoader 版）一模一樣；視窗群組 mod 也照這個格式讀，欄位名稱不要改。
    /// </summary>
    sealed class LockRecord
    {
        public const int CurrentVersion = 1;
        [JsonProperty("version")] public int Version { get; set; } = CurrentVersion;
        [JsonProperty("slot")] public int Slot { get; set; }
        [JsonProperty("runId")] public string RunId { get; set; } = "";
        [JsonProperty("locked")] public List<int> Locked { get; set; } = new List<int>();
        /// <summary>不認得的欄位（新版 mod 加的）原樣保留，用舊版時不會丟掉。</summary>
        [JsonExtensionData] public IDictionary<string, JToken> Extra { get; set; }

        public bool IsLocked(int id) => Locked.Contains(id);

        /// <summary>讀檔後丟掉「存檔裡還沒發過」的編號（Rules.IsStale），回傳丟了幾個。</summary>
        public int PruneStale(int currentUniqueId) => Locked.RemoveAll(id => Rules.IsStale(id, currentUniqueId));

        /// <summary>切換鎖定，回傳切換後是不是鎖住。</summary>
        public bool Toggle(int id)
        {
            if (Locked.Remove(id)) return false;
            Locked.Add(id);
            return true;
        }
    }

    /// <summary>
    /// slot_&lt;N&gt;.json 的讀寫（照交易所預覽 mod 的 SlotStore）。檔案放在哪裡由呼叫端給的函式決定：遊戲裡是 ModHelper 的 ModData
    /// （存檔資料夾的 ModData\dbfoxtw_close-all-windows\），離線測試是記憶體。不直接用 System.IO：遊戲的掃描會要求宣告檔案權限，
    /// 玩家啟用時跳警告。JSON 用遊戲自帶的 Newtonsoft.Json（Mono 版沒有 System.Text.Json）。
    /// </summary>
    sealed class LockStore
    {
        static readonly JsonSerializerSettings Json = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Ignore,
        };

        readonly Func<string, string> _read;
        readonly Action<string, string> _write;
        readonly Action<string> _warn;
        readonly Func<IEnumerable<string>> _list;
        readonly string _saveRoot;

        /// <param name="read">讀檔：檔名 → 內容，沒有這個檔回傳 null。</param>
        /// <param name="write">寫檔：檔名、內容。</param>
        /// <param name="list">
        /// 列出資料夾裡的檔名（2.3.1 起，照視窗分頁 2.8.1；遊戲裡是 ModHelper.ListModDataFiles：相對路徑、正斜線、連子資料夾）。
        /// read 回傳 null 時用它確認檔案是不是真的不在（Load）。<b>正式版一定要給</b>（CloseAllWindowsMod.Init）；null 時照 2.3.0 以前
        /// 把 null 當成沒有檔案，只給不在意這件事的離線測試用。
        /// </param>
        /// <param name="saveRoot">存檔資料夾（Application.persistentDataPath）：例外訊息裡的這段換成代稱（Rules.HidePaths）。null＝只換使用者資料夾。</param>
        public LockStore(Func<string, string> read, Action<string, string> write, Action<string> warn,
                         Func<IEnumerable<string>> list = null, string saveRoot = null)
        {
            _read = read;
            _write = write;
            _warn = warn ?? (_ => { });
            _list = list;
            _saveRoot = saveRoot;
        }

        public static string FileName(int slot) => $"slot_{slot}.json";

        /// <summary>
        /// 讀寫鎖檔失敗的例外訊息去掉玩家的路徑（Rules.HidePaths，2.3.1 起）。這裡的警告、readError 與 LockSession.Save 的寫入警告都經過它：
        /// 玩家回報問題時會貼 Player.log。
        /// </summary>
        public string Hide(string message) => Rules.HidePaths(message, _saveRoot);

        /// <summary>讀第 slot 槽（不要讀不了的原因時用；說明見三個參數的 Load）。</summary>
        public LockRecord Load(int slot, string runId) => Load(slot, runId, out _);

        /// <summary>
        /// 讀第 slot 槽；沒有檔案、壞掉（內容另存成 .bad 保留，記警告）或是別場遊戲的，回傳一份新的。
        /// 讀不了時回傳 null（2.3.1 起，GPT 整個審查 2026-12-05 #1，照視窗分頁 2.8.1）：當成空的一份的話，之後一點鎖頭就整份寫回，
        /// 把原本的鎖蓋掉。算讀不了的有：
        /// - 讀檔本身丟例外（ModHelper 讀不了，例如檔案被防毒、同步軟體占著）：檔案可能好好的。
        /// - 讀回 null（遊戲說沒有這個檔）但檔案清單列得到它、列舉丟例外或清單是 null（ConfirmMissing）：遊戲的 ReadModDataFileText
        ///   先看 File.Exists，它讀不到檔案屬性（沒有權限、磁碟錯誤）時也是 false、不丟例外。
        /// - 內容壞掉、備份 .bad 又寫不進去：用新的一份的話，下一次寫檔就把原內容蓋掉、再也拿不回來。
        /// 這幾條 Load 自己不記警告，由 LockSession 記（隔幾秒重試，連續失敗只記一次；重讀時備份寫得進去，就照壞掉的那條改用新的一份）。
        /// 例外的訊息都先去掉玩家的路徑（Hide）。
        /// </summary>
        /// <param name="readError">回傳 null 時是原因（去掉了路徑）；其他時候是 null。</param>
        public LockRecord Load(int slot, string runId, out string readError)
        {
            readError = null;
            var name = FileName(slot);
            var fresh = new LockRecord { Slot = slot, RunId = runId ?? "" };
            string text;
            try { text = _read(name); }
            catch (Exception e)
            {
                readError = Hide(e.Message);
                return null;
            }
            if (text == null)
            {
                readError = ConfirmMissing(name);
                return readError == null ? fresh : null;
            }
            try
            {
                var r = JsonConvert.DeserializeObject<LockRecord>(text, Json);
                if (r == null) throw new JsonException("內容是 null");
                if (r.Locked == null) r.Locked = new List<int>();
                if (r.RunId != (runId ?? "")) return fresh; // 同一槽開了新遊戲
                r.Slot = slot;
                return r;
            }
            catch (Exception e)
            {
                var bad = name + ".bad";
                try { _write(bad, text); }
                catch (Exception be)
                {
                    // 備份寫不進去：當成讀不了。改用新的一份的話，下一次點鎖頭就用空的資料蓋掉原檔，原內容沒有任何備份
                    readError = $"內容壞了（{Hide(e.Message)}），備份 {bad} 也寫不進去（{Hide(be.Message)}）";
                    return null;
                }
                // JSON 的例外訊息也過一次 Hide：Newtonsoft 轉不了型別時會把欄位的值寫進訊息，手改的檔可能放了路徑
                _warn($"{name} 讀不了（{Hide(e.Message)}），改用新的一份；原內容備份成 {bad}");
                return fresh;
            }
        }

        /// <summary>
        /// 讀檔回傳 null 之後，用檔案清單確認 name 真的不在（2.3.1 起，照視窗分頁 2.8.1）：真的不在回傳 null（照舊用新的一份）；
        /// 列得到這個檔（比對不分大小寫，Windows 的檔案系統不分）、列舉丟例外，或清單是 null（ModHelper 不會這樣，保險起見）時，
        /// 回傳讀不了的原因，Load 當成讀不了、回傳 null。
        /// 第一次玩、還沒有資料夾時 ListModDataFiles 會先建資料夾（GetModDataFolder），列出空的，不會被當成讀不了。
        /// 沒給列檔名的委派（_list 是 null）時不確認、回傳 null：只有離線測試會這樣。
        /// </summary>
        string ConfirmMissing(string name)
        {
            if (_list == null) return null;
            try
            {
                var files = _list();
                if (files == null) return "讀回空的，也列不出資料夾裡的檔案";
                // 清單是相對於 ModData 資料夾的路徑（子資料夾用 / 分隔），鎖檔在最上層，所以直接比整個名字
                foreach (var f in files)
                    if (string.Equals(f, name, StringComparison.OrdinalIgnoreCase))
                        return "檔案在，但讀不到內容（可能沒有權限或磁碟出錯）";
                return null;
            }
            catch (Exception e)
            {
                return $"讀回空的，列出資料夾裡的檔案也失敗（{Hide(e.Message)}）";
            }
        }

        /// <summary>
        /// 整份寫回。ModHelper 只有整檔寫入（沒有先寫暫存檔再換名的做法），寫到一半當掉的話下次讀到壞檔，
        /// Load 會備份成 .bad 再重來：丟的只是鎖，重新點一下就好，不影響遊戲。
        /// </summary>
        public void Save(LockRecord r) => _write(FileName(r.Slot), JsonConvert.SerializeObject(r, Json));
    }

    /// <summary>
    /// 一場遊戲的鎖（2.3.1 起，GPT 整個審查 2026-12-05 #1，照視窗分頁 2.8.1 的 Tabs.Record／PrunePending）：目前讀進來的那一份、
    /// 讀不了時的重試、讀檔那一刻讀不了時待整理的編號。Locks 只轉呼叫；時間由呼叫的人給（遊戲裡是不受暫停影響的 Time.unscaledTime），
    /// 不碰 Unity，離線測試直接測。
    /// - 讀不了（LockStore.Load 回傳 null）時不快取、Get 回傳 null：Locks 拿到 null 時鎖頭都顯示沒鎖、ESC 與一鍵關閉都當作沒鎖、
    ///   點鎖頭直接不動作（Toggle 也是 null），就不會寫檔把原本的鎖蓋掉。隔 RetryGate.Seconds 秒再讀，同一槽連續失敗只警告一次，
    ///   換一槽重新算；讀得到時記一行恢復，並叫 Recovered（Locks 把開著的視窗的鎖頭照讀到的鎖重畫，不用重開視窗）。
    /// - 讀檔後整理（OnGameLoaded）：讀檔那一刻讀不了時，記下當時的物品編號計數器，之後重讀成功才用那時的計數器 PruneStale＋寫回。
    ///   不能用整理當下的計數器：等重讀的這段時間遊戲照常發編號，鎖檔裡「存檔裡沒有」的編號落在（讀檔時的計數器, 現在的計數器] 之間
    ///   就不會被丟，而且已經發給新物品，新物品就變成鎖住的。讀檔那一刻的計數器一定對：重讀成功前鎖沒讀進來、也沒寫過，
    ///   檔案裡的編號都是讀檔前寫的。
    /// </summary>
    sealed class LockSession
    {
        readonly LockStore _store;
        readonly Action<string> _warn, _info, _debug;
        readonly string _folder;
        readonly RetryGate _loadGate = new RetryGate();
        LockRecord _rec;
        /// <summary>讀不了的是哪一份（槽位|runID）：換了一槽就重新算警告。</summary>
        string _loadFailKey;
        /// <summary>讀檔後還沒整理：讀檔那一刻的計數器與是哪一份（槽位|runID）。讀到的不是那一份就不整理。</summary>
        bool _prunePending;
        int _pruneCounter;
        string _pruneKey;

        /// <summary>讀不了之後又讀得到了（_rec 已經換好才叫）。Locks 用它重畫開著的視窗的鎖頭。</summary>
        public Action Recovered;

        /// <param name="warn">警告（讀不了、寫不進去）。</param>
        /// <param name="info">一般訊息（恢復）。</param>
        /// <param name="debug">除錯訊息（讀到的鎖、讀檔後丟了幾個）。</param>
        /// <param name="folder">訊息裡鎖檔前面接的資料夾（ModData\dbfoxtw_close-all-windows）；null＝只寫檔名。</param>
        public LockSession(LockStore store, Action<string> warn, Action<string> info = null, Action<string> debug = null, string folder = null)
        {
            _store = store;
            _warn = warn ?? (_ => { });
            _info = info ?? (_ => { });
            _debug = debug ?? (_ => { });
            _folder = folder;
        }

        /// <summary>上一次讀這一份讀不了、還沒讀成功過。</summary>
        public bool LoadFailing => _loadGate.Failing;

        /// <summary>讀檔後還有沒整理的編號（離線測試看）。</summary>
        public bool PrunePending => _prunePending;

        string FilePath(int slot) => string.IsNullOrEmpty(_folder) ? LockStore.FileName(slot) : $"{_folder}\\{LockStore.FileName(slot)}";

        static string RunKey(int slot, string runId) => $"{slot}|{runId}";

        /// <summary>
        /// 目前這場遊戲的鎖（槽位或 runID 變了就換一份）。讀不了時回傳 null、不快取（見類別說明）；還在等重試的時間時不讀、直接回傳 null。
        /// </summary>
        public LockRecord Get(int slot, string runId, float now) => Get(slot, runId, now, out _);

        /// <param name="recovered">這次是讀不了之後第一次讀成功（Recovered 已經叫過）。</param>
        LockRecord Get(int slot, string runId, float now, out bool recovered)
        {
            recovered = false;
            if (_rec != null && _rec.Slot == slot && _rec.RunId == runId) return _rec;
            _rec = null;
            string key = RunKey(slot, runId);
            if (_loadGate.Failing && key != _loadFailKey) _loadGate.Reset(); // 換了一槽：重新算，那一槽讀不了時另外警告
            if (!_loadGate.Ready(now)) return null;
            var rec = _store.Load(slot, runId, out var readError);
            if (rec == null)
            {
                _loadFailKey = key;
                if (_loadGate.Fail(now))
                    _warn($"讀不了 {FilePath(slot)}（第 {slot} 槽；{readError}）：鎖頭先不動作（都當作沒鎖、點了也不會切換），" +
                          $"免得寫檔把原本的鎖蓋掉；每 {RetryGate.Seconds:0} 秒再讀一次");
                return null;
            }
            recovered = _loadGate.Succeed();
            if (recovered) _info($"第 {slot} 槽的鎖檔讀得到了，鎖頭恢復動作");
            _rec = rec;
            _debug($"第 {slot} 槽鎖住的：{(rec.Locked.Count == 0 ? "沒有" : string.Join("、", rec.Locked))}");
            PruneIfPending(rec, key);
            if (recovered) Recovered?.Invoke();
            return _rec;
        }

        /// <summary>
        /// 遊戲讀完存檔（ModHook.OnGameLoadedLate）：重讀這場遊戲的鎖，丟掉編號大於物品編號計數器的（Rules.IsStale）。
        /// 讀不了的話記下這一刻的計數器，之後 Get 重讀成功時用它整理（見類別說明）。讀不了的話也讓重試馬上可以試。
        /// 讀檔完成前計數器可能還是上一場遊戲的值，所以只在這裡記。hasRun 或 counter 拿不到時不整理（照 2.3.0：那時讀不到鎖、也不丟）。
        /// 回傳讀到的鎖（讀不了是 null）。
        /// </summary>
        public LockRecord OnGameLoaded(bool hasRun, int slot, string runId, int? counter, float now)
        {
            _rec = null;
            _loadGate.RetryNow();
            ClearPrune();
            if (!hasRun) return null;
            if (counter.HasValue)
            {
                _prunePending = true;
                _pruneCounter = counter.Value;
                _pruneKey = RunKey(slot, runId);
            }
            return Get(slot, runId, now);
        }

        /// <summary>
        /// 離開店鋪畫面：這場遊戲的鎖丟掉，下次用到時重讀（讀不了的話不等重試的時間）；讀檔那一刻記下的計數器只對那一次讀檔有效，
        /// 一起清掉（下次讀檔事件會重記）。連續失敗的狀態不變，再讀不了不重記警告。
        /// </summary>
        public void Reset()
        {
            _rec = null;
            _loadGate.RetryNow();
            ClearPrune();
        }

        /// <summary>
        /// 點鎖頭：讀得到這一份才切換並整份寫回，回傳切換後是不是鎖住；讀不了（Get 是 null）時不切換、不寫檔、不叫 idOf，回傳 null。
        /// 這一下剛好是讀不了之後第一次讀成功（恢復）時也一樣不切換、回傳 null（只讀審查後改）：玩家按下去時看到的是讀不了時顯示的「沒鎖」，
        /// 照讀回來的狀態切換的話，原本鎖住的會被切成沒鎖並寫檔，和玩家想做的相反。恢復時 Recovered 已經把鎖頭重畫成真實的狀態，玩家看到再點。
        /// idOf 給物品編號（遊戲裡是 GameItem.GetUniqueID：沒有編號的物品這時才發一個，所以不切換時不叫）。
        /// </summary>
        public bool? Toggle(int slot, string runId, float now, Func<int> idOf, out int id)
        {
            id = 0;
            var r = Get(slot, runId, now, out bool recovered);
            if (r == null || recovered) return null;
            id = idOf();
            bool locked = r.Toggle(id);
            Save(r);
            return locked;
        }

        /// <summary>整份寫回；寫不進去只警告（訊息去掉路徑），回傳有沒有寫成。記憶體裡的照樣是新的，下次寫成時一起寫進去。</summary>
        public bool Save(LockRecord r)
        {
            try
            {
                _store.Save(r);
                return true;
            }
            catch (Exception e)
            {
                _warn($"寫入 {FilePath(r.Slot)} 失敗：{_store.Hide(e.Message)}");
                return false;
            }
        }

        /// <summary>讀檔後待整理（_prunePending）：讀到的是讀檔時那一份才用那時的計數器整理，不是就清掉待整理。整理完有丟東西才寫回。</summary>
        void PruneIfPending(LockRecord r, string key)
        {
            if (!_prunePending) return;
            int counter = _pruneCounter;
            string pruneKey = _pruneKey;
            ClearPrune();
            if (key != pruneKey)
            {
                _debug($"讀檔：讀到的是第 {r.Slot} 槽，不是讀檔時那一份，不整理存檔裡還沒有的編號");
                return;
            }
            int n = r.PruneStale(counter);
            if (n == 0) return;
            _debug($"讀檔：丟掉 {n} 個存檔裡還沒有的編號的鎖（計數器 {counter}）");
            Save(r);
        }

        void ClearPrune()
        {
            _prunePending = false;
            _pruneCounter = 0;
            _pruneKey = null;
        }
    }

    /// <summary>
    /// 讀鎖檔失敗後隔一段時間再試（2.3.1 起，照視窗分頁 2.8.1 的 RetryGate）：不每次用到就重讀、不每次洗警告。
    /// 連續失敗時警告只記第一次，恢復時記一行。時間由呼叫的人給，不碰 Unity，離線測試直接測。
    /// </summary>
    sealed class RetryGate
    {
        public const float Seconds = 5f;
        float _at;

        /// <summary>上一次失敗了、還沒成功過。</summary>
        public bool Failing { get; private set; }

        /// <summary>現在可以試了沒：沒在失敗，或已經到了重試的時間。</summary>
        public bool Ready(float now) => !Failing || now >= _at;

        /// <summary>這次失敗了：Seconds 秒後才再試。回傳要不要記警告（連續失敗的第一次才記）。</summary>
        public bool Fail(float now)
        {
            bool first = !Failing;
            Failing = true;
            _at = now + Seconds;
            return first;
        }

        /// <summary>這次成功了。回傳要不要記恢復（之前在失敗）。</summary>
        public bool Succeed()
        {
            bool was = Failing;
            Failing = false;
            return was;
        }

        /// <summary>下次不等、馬上試（離開店鋪畫面、讀檔事件）；連續失敗的狀態不變，再失敗也不重記警告。</summary>
        public void RetryNow() => _at = float.NegativeInfinity;

        /// <summary>重新開始算（讀的換成別的槽）：不算恢復、不記 log，那一槽再失敗時重新警告一次。</summary>
        public void Reset()
        {
            Failing = false;
            _at = 0f;
        }
    }
}
