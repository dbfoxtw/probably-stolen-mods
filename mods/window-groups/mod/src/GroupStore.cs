using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ProbablyStolenWindowGroups
{
    /// <summary>群組裡的一個視窗：箱子／機器的編號與視窗位置。</summary>
    sealed class WindowEntry
    {
        /// <summary>物品編號（GameItem.uniqueId；遊戲自己記視窗位置也用它，讀檔後不變）。固定設施是負數。</summary>
        [JsonProperty("id")] public int Id { get; set; }
        /// <summary>視窗 rectTransform 的 anchoredPosition（和遊戲自己記的位置同一種座標）。</summary>
        [JsonProperty("x")] public float X { get; set; }
        [JsonProperty("y")] public float Y { get; set; }
        /// <summary>存的時候的標題，只是方便看資料檔（遊戲原本的語言，繁中 mod 只在顯示時轉）。</summary>
        [JsonProperty("title")] public string Title { get; set; }
        /// <summary>
        /// 2.1.0 起：儲存時視窗裡選的內容分頁（儲藏區的標籤頁這類；GameItem.GetContentTabsSelection()，每個分頁元件選第幾個、用逗號連起來）。
        /// 只在設定「也記儲物標籤頁」開著時記；沒記（null）就不寫進檔案。2.0.0 讀到這個欄位時放進 Extra 原樣保留。
        /// </summary>
        [JsonProperty("tabs")] public string Tabs { get; set; }
        [JsonExtensionData] public IDictionary<string, JToken> Extra { get; set; }
    }

    /// <summary>
    /// 一個存檔槽的全部群組。不放進遊戲存檔：存在 mod 自己的檔案，RunId 是遊戲存檔的
    /// playerStore.runID（每開一場新遊戲換一個），同一槽開了新遊戲就整份重來（照一鍵關窗的 LockRecord）。
    /// Groups 的 key 是群組編號（"1"～"20"），視窗照上下順序排、下面的在前面。格式和 Demo（MelonLoader 版）一樣。
    /// </summary>
    sealed class GroupRecord
    {
        public const int CurrentVersion = 1;
        [JsonProperty("version")] public int Version { get; set; } = CurrentVersion;
        [JsonProperty("slot")] public int Slot { get; set; }
        [JsonProperty("runId")] public string RunId { get; set; } = "";
        [JsonProperty("groups")] public Dictionary<string, List<WindowEntry>> Groups { get; set; } = new Dictionary<string, List<WindowEntry>>();
        /// <summary>
        /// 2.3.0 起：群組的名字（群組清單裡取的），key 是群組編號（"2"）。沒名字的組不寫，整個空就不寫這個欄位
        /// （ShouldSerializeNames），和 2.2.0 的檔一模一樣，version 照舊是 1。2.2.0 讀到這個欄位時放進 Extra 原樣保留。
        /// </summary>
        [JsonProperty("names")] public Dictionary<string, string> Names { get; set; }
        /// <summary>不認得的欄位原樣保留（新版 mod 加的欄位，換回舊版時不丟）。</summary>
        [JsonExtensionData] public IDictionary<string, JToken> Extra { get; set; }

        /// <summary>Newtonsoft 的慣例：Names 是空的就不寫進檔案。</summary>
        public bool ShouldSerializeNames() => Names != null && Names.Count > 0;

        static string Key(int group) => group.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>第 group 組的視窗（沒存過回傳空的清單，不會是 null）。</summary>
        public List<WindowEntry> Get(int group) =>
            Groups.TryGetValue(Key(group), out var list) && list != null ? list : new List<WindowEntry>();

        /// <summary>
        /// 整組換掉（儲存＝覆蓋）。同一個編號只留第一個。名字不動（重存同一組多半是同一個用途、調位置）。
        /// </summary>
        public void Set(int group, IEnumerable<WindowEntry> entries)
        {
            var list = new List<WindowEntry>();
            var seen = new HashSet<int>();
            foreach (var e in entries)
                if (e != null && seen.Add(e.Id)) list.Add(e);
            Groups[Key(group)] = list;
        }

        /// <summary>清空一組，名字一起清掉，回傳原本有沒有東西。</summary>
        public bool Clear(int group)
        {
            bool had = Get(group).Count > 0;
            Groups.Remove(Key(group));
            if (Names != null) Names.Remove(Key(group));
            return had;
        }

        /// <summary>第 group 組的名字；沒取名回傳 null。資料檔手改過也照 Rules.NormalizeName 整理（去空白、上限）。</summary>
        public string GetName(int group) =>
            Names != null && Names.TryGetValue(Key(group), out var n) ? Rules.NormalizeName(n) : null;

        /// <summary>改名（Rules.NormalizeName 整理過；空的＝拿掉名字，變回「群組 N」）。回傳整理後的名字。</summary>
        public string SetName(int group, string name)
        {
            name = Rules.NormalizeName(name);
            if (name == null)
            {
                if (Names != null) Names.Remove(Key(group));
            }
            else
            {
                if (Names == null) Names = new Dictionary<string, string>();
                Names[Key(group)] = name;
            }
            return name;
        }

        /// <summary>
        /// 群組清單的編號選單（2.7.0 起）：把 from 這組換到 to 這個編號。to 有視窗＝兩組對調，to 是空的＝搬過去、from 空出來；
        /// 換的是視窗清單（WindowEntry 整個搬，位置、tabs、不認得的欄位都跟著）與 names 裡的名字，設定的按鍵不動（換完按 to 的叫出鍵叫出的就是搬過來的那組）。
        /// 沒取名的組本來就不寫 names，名字自然跟著編號（「群組 4」搬到 3 就是「群組 3」）；兩組都沒名字時 names 不多建一份。
        /// 搬到空的編號時，那個編號殘留的名字（手改過的檔、2.2.0 清空時沒刪的）一起換掉：搬過去的是 from 的名字（沒有就拿掉）。
        /// from 沒有視窗、編號超出 1～GroupCount、from＝to 時不動，回傳 None（呼叫的人不寫檔）。不碰 Unity，離線測試直接測。
        /// </summary>
        public GroupMove MoveGroup(int from, int to)
        {
            if (from == to || from < 1 || to < 1 || from > Rules.GroupCount || to > Rules.GroupCount) return GroupMove.None;
            var fromList = Get(from);
            if (fromList.Count == 0) return GroupMove.None;
            var toList = Get(to);
            string kf = Key(from), kt = Key(to);
            string fromName = Names != null && Names.TryGetValue(kf, out var fn) ? fn : null;
            string toName = Names != null && Names.TryGetValue(kt, out var tn) ? tn : null;
            bool swap = toList.Count > 0;
            Groups[kt] = fromList;
            if (swap) Groups[kf] = toList;
            else Groups.Remove(kf); // 空出來：和清空一樣不留空的清單
            // 名字照原本的字串搬（不在這裡整理：讀的時候 GetName 才整理，和其他地方一致）
            PutName(kt, fromName);
            PutName(kf, swap ? toName : null);
            return swap ? GroupMove.Swapped : GroupMove.Moved;
        }

        /// <summary>寫進或拿掉一個名字；要拿掉而 names 本來就沒有時不建一份（沒名字的檔照舊不寫 names）。</summary>
        void PutName(string key, string name)
        {
            if (name == null)
            {
                if (Names != null) Names.Remove(key);
                return;
            }
            if (Names == null) Names = new Dictionary<string, string>();
            Names[key] = name;
        }

        /// <summary>
        /// 讀檔後丟掉「存檔裡還沒發過」的編號（Rules.IsStale），回傳丟了幾個。一組的視窗因此全被丟掉、變空的時候，
        /// 那組的名字一起刪（和清空一致：空的組不會出現在群組清單，名字留著的話之後存同一組會冒出不相干的舊名字）。
        /// </summary>
        public int PruneStale(int currentUniqueId)
        {
            int n = 0;
            foreach (var kv in Groups)
            {
                var list = kv.Value;
                if (list == null) continue;
                int before = list.Count;
                int removed = list.RemoveAll(e => e == null || Rules.IsStale(e.Id, currentUniqueId));
                n += removed;
                if (removed > 0 && removed == before && Names != null) Names.Remove(kv.Key);
            }
            return n;
        }
    }

    /// <summary>群組清單換編號的結果（GroupRecord.MoveGroup，2.7.0 起）：沒動、兩組對調、搬到空的編號。</summary>
    enum GroupMove { None, Swapped, Moved }

    /// <summary>
    /// slot_&lt;N&gt;.json 的讀寫（照一鍵關窗的 LockStore）。檔案放在哪裡由呼叫端給的兩個函式決定：遊戲裡是 ModHelper 的 ModData
    /// （存檔資料夾的 ModData\dbfoxtw_window-groups\），離線測試是記憶體。不直接用 System.IO：遊戲的掃描會要求宣告檔案權限，
    /// 玩家啟用時跳警告。JSON 用遊戲自帶的 Newtonsoft.Json（Mono 版沒有 System.Text.Json）。
    /// </summary>
    sealed class GroupStore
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
        /// 列出資料夾裡的檔名（2.6.1 起，GPT 整個審查 #2，遊戲裡是 ModHelper.ListModDataFiles：相對路徑、正斜線、連子資料夾）。
        /// read 回傳 null 時用它確認檔案是不是真的不在（Load）。<b>正式版一定要給</b>（WindowGroupsMod.Init）；null 時照 2.6.0 以前把 null 當成沒有檔案，
        /// 只給不在意這件事的離線測試用。
        /// </param>
        /// <param name="saveRoot">存檔資料夾（Application.persistentDataPath）：例外訊息裡的這段換成代稱（Rules.HidePaths）。null＝只換使用者資料夾。</param>
        public GroupStore(Func<string, string> read, Action<string, string> write, Action<string> warn,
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
        /// 讀寫群組檔失敗的例外訊息去掉玩家的路徑（Rules.HidePaths，2.6.1 起）。這裡的警告、readError 與 Groups.Persist 的寫入警告都經過它：
        /// 玩家回報問題時會貼 Player.log。
        /// </summary>
        public string Hide(string message) => Rules.HidePaths(message, _saveRoot);

        /// <summary>
        /// 讀第 slot 槽；沒有檔案、壞掉（內容另存成 .bad 保留，記警告）或是別場遊戲的，回傳一份新的。
        /// 讀檔本身丟例外（ModHelper 讀不了，例如檔案被別的程式占著）時回傳 null（2.6.1 起）：檔案可能好好的，當成空的一份的話，
        /// 之後一存、清空、改名就整份寫回，把原本的群組蓋掉。內容壞掉、備份 .bad 又寫不進去時也一樣回傳 null：用新的一份的話，
        /// 下一次寫檔就把原內容蓋掉、再也拿不回來。讀回 null（遊戲說沒有這個檔）但檔案清單列得到它、或列不出清單時也一樣回傳 null
        /// （ConfirmMissing）。這幾條不記警告、不寫任何檔，由呼叫的人記（Groups.Record：連續失敗只記一次，下次按鍵時再讀；
        /// 重讀時備份寫得進去，就照壞掉的那條改用新的一份）。例外的訊息都先去掉玩家的路徑（Hide）。
        /// </summary>
        public GroupRecord Load(int slot, string runId) => Load(slot, runId, out _);

        /// <param name="readError">
        /// 回傳 null 時是原因（讀檔丟例外的訊息、內容壞了而備份也寫不進去的說明、讀回 null 而檔案在或列不出清單的說明；都去掉了路徑）；其他時候是 null。
        /// </param>
        public GroupRecord Load(int slot, string runId, out string readError)
        {
            readError = null;
            var name = FileName(slot);
            var fresh = new GroupRecord { Slot = slot, RunId = runId ?? "" };
            string text;
            try { text = _read(name); }
            catch (Exception e)
            {
                readError = Hide(e.Message);
                return null;
            }
            if (text == null)
            {
                // 讀回 null 不一定是沒有檔案（2.6.1 起）：遊戲的 ReadModDataFileText 先看 File.Exists，
                // File.Exists 讀不到檔案屬性（沒有權限、磁碟錯誤）時也是 false、不丟例外。當成沒有檔案的話，之後一寫檔就把原本的群組蓋掉
                readError = ConfirmMissing(name);
                return readError == null ? fresh : null;
            }
            try
            {
                var r = JsonConvert.DeserializeObject<GroupRecord>(text, Json);
                if (r == null) throw new JsonException("內容是 null");
                if (r.Groups == null) r.Groups = new Dictionary<string, List<WindowEntry>>();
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
                    // 備份寫不進去：當成讀不了（2.6.1 起）。改用新的一份的話，下一次寫檔就用空的資料蓋掉原檔，原內容沒有任何備份
                    readError = $"內容壞了（{Hide(e.Message)}），備份 {bad} 也寫不進去（{Hide(be.Message)}）";
                    return null;
                }
                _warn($"{name} 讀不了（{Hide(e.Message)}），改用新的一份；原內容備份成 {bad}");
                return fresh;
            }
        }

        /// <summary>
        /// 讀檔回傳 null 之後，用檔案清單確認 name 真的不在（2.6.1 起，照視窗分頁 2.8.1）：真的不在回傳 null（照舊用新的一份）；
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
                // 清單是相對於 ModData 資料夾的路徑（子資料夾用 / 分隔），群組檔在最上層，所以直接比整個名字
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
        /// Load 會備份成 .bad 再重來（備份寫不進去時當成讀不了，不重來）：丟的只是群組，重新存一次就好，不影響遊戲。
        /// </summary>
        public void Save(GroupRecord r) => _write(FileName(r.Slot), JsonConvert.SerializeObject(r, Json));
    }

    /// <summary>
    /// 一鍵關窗 mod 鎖住的視窗：讀它的 ModData\dbfoxtw_close-all-windows\slot_&lt;N&gt;.json
    /// （{"slot", "runId", "locked": [編號…]}，兩個 mod 約定好的格式與讀法），不引用它的組件。
    /// 沒在跑、沒檔案、讀不了、壞掉、別場遊戲的都當成沒有鎖，也不改寫它的檔。
    /// 它的設定「顯示鎖頭」關著時也當成沒有鎖：那個值不在這個檔裡，由 GameState.CloseAllWindowsShowsLocks 讀它的 ModConfig。
    /// </summary>
    static class CloseAllWindowsLocks
    {
        sealed class LockFile
        {
            [JsonProperty("runId")] public string RunId { get; set; }
            [JsonProperty("locked")] public List<int> Locked { get; set; }
        }

        public static HashSet<int> Parse(string json, string runId)
        {
            var set = new HashSet<int>();
            if (string.IsNullOrWhiteSpace(json)) return set;
            try
            {
                var f = JsonConvert.DeserializeObject<LockFile>(json);
                if (f?.Locked == null || (f.RunId ?? "") != (runId ?? "")) return set;
                foreach (var id in f.Locked) set.Add(id);
            }
            catch (Exception) { /* 壞掉的檔當成沒有鎖：一鍵關窗自己會處理 */ }
            return set;
        }

        /// <summary>
        /// read：檔名 → 內容（遊戲裡是 ModHelper.ReadModDataFileText("dbfoxtw.close-all-windows", 檔名)，沒有檔回傳 null）。
        /// 每次叫出都重讀（玩家隨時會點鎖頭；檔案很小）。
        /// </summary>
        public static HashSet<int> Read(Func<string, string> read, int slot, string runId)
        {
            try { return Parse(read(GroupStore.FileName(slot)), runId); }
            catch (Exception) { return new HashSet<int>(); }
        }
    }
}
