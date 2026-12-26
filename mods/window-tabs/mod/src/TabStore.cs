using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ProbablyStolenWindowTabs
{
    /// <summary>
    /// 一個分頁組：照分頁順序排的物品編號、目前那頁、這組上次的位置。
    /// 沒在看的分頁就是關著的視窗，所以這裡只記編號，不記視窗的狀態。
    /// </summary>
    sealed class TabGroup
    {
        /// <summary>物品編號（GameItem.uniqueId；遊戲自己記視窗位置也用它，讀檔後不變），照分頁的順序。固定設施是負數。</summary>
        [JsonProperty("members")] public List<int> Members { get; set; } = new List<int>();
        /// <summary>目前那頁的編號（整組關著時是上次看的那頁）。</summary>
        [JsonProperty("active")] public int Active { get; set; }
        /// <summary>這組上次的位置：目前那頁視窗的 anchoredPosition（和遊戲自己記的位置同一種座標）。</summary>
        [JsonProperty("x")] public float X { get; set; }
        [JsonProperty("y")] public float Y { get; set; }
        /// <summary>
        /// 分頁名稱的編號：物品編號 → 編號與拿到編號時的名字（Rules.Number 分配）。沒有編號的分頁不在裡面，
        /// 全組都沒有時是 null（不寫進檔案）。舊版 mod 的檔案沒有這欄，第一次分配照分頁順序補，結果和舊版照位置編的一樣。
        /// </summary>
        [JsonProperty("numbers")] public Dictionary<int, TabNumber> Numbers { get; set; }
        /// <summary>
        /// 鎖住整組（2.6.0 起）：成員固定，別的併不進來、組員拖不出去（組裡重排照常）。
        /// 沒鎖不寫進檔案（DefaultValueHandling.Ignore）：舊檔沒有這欄＝沒鎖，舊版 mod 讀到新檔當成不認得的欄位原樣留著。
        /// 鎖跟著組：組解散（不到兩頁，TabRecord.Take、讀檔的 Normalize）時整個 TabGroup 拿掉，鎖跟著消失。
        /// </summary>
        [JsonProperty("locked", DefaultValueHandling = DefaultValueHandling.Ignore)] public bool Locked { get; set; }
        [JsonExtensionData] public IDictionary<string, JToken> Extra { get; set; }

        public bool Contains(int id) => Members.Contains(id);

        TabNumber Stored(int id) => Numbers != null && Numbers.TryGetValue(id, out var n) ? n : null;

        /// <summary>這個分頁現在名稱後面的編號：存的編號是在同一個名字下拿到的才算（改了名還沒重新分配時不顯示舊號）；沒有是 0。</summary>
        public int NumberOf(int id, string name)
        {
            var s = Stored(id);
            return s != null && s.N > 0 && s.Name == Rules.CleanName(name) ? s.N : 0;
        }

        /// <summary>
        /// 重新分配這組的編號（Rules.Number）：nameOf 給現在的名字（不知道是 null），fresh 是這次新加進來的（沒有＝null）。
        /// 回傳分配有沒有變（變了才要寫檔）。
        /// </summary>
        public bool Renumber(Func<int, string> nameOf, ICollection<int> fresh)
        {
            var next = Rules.Number(Members, nameOf, Stored, fresh);
            if (SameNumbers(Numbers, next)) return false;
            Numbers = next.Count > 0 ? next : null;
            return true;
        }

        static bool SameNumbers(Dictionary<int, TabNumber> a, Dictionary<int, TabNumber> b)
        {
            int ca = a?.Count ?? 0, cb = b?.Count ?? 0;
            if (ca != cb) return false;
            if (ca == 0) return true;
            foreach (var kv in a)
                if (kv.Value == null || !b.TryGetValue(kv.Key, out var o) || o.N != kv.Value.N || o.Name != kv.Value.Name) return false;
            return true;
        }
    }

    /// <summary>一個分頁的編號與拿到編號時的名字（名字變了就當作沒有編號，重新拿）。</summary>
    sealed class TabNumber
    {
        [JsonProperty("n")] public int N { get; set; }
        [JsonProperty("name")] public string Name { get; set; }
        [JsonExtensionData] public IDictionary<string, JToken> Extra { get; set; }
    }

    /// <summary>從一組拿走分頁後，那一組要怎麼收拾（給 TabRecord.Merge／Detach 的呼叫者照著開關視窗）。</summary>
    sealed class SourceChange
    {
        /// <summary>拿走之後剩下的編號（照順序）。</summary>
        public List<int> Remaining = new List<int>();
        /// <summary>只剩一頁或沒有了，這組解散。</summary>
        public bool Dissolved;
        /// <summary>拿走的分頁裡有這組目前那頁：畫面上要改顯示 NewActive。</summary>
        public bool ActiveMoved;
        /// <summary>這組接下來顯示的那頁（解散時是剩下的那個，沒剩就是 null）。</summary>
        public int? NewActive;
        /// <summary>這組的位置：NewActive 要開在這裡。</summary>
        public float X, Y;

        /// <summary>
        /// 要打開接下來那頁時依序試哪幾頁（Tabs.ShowSource）：先 NewActive，它打不開（上鎖的容器）再試 Remaining 裡其他的，
        /// 離 NewActive 近的優先、一樣近時先右後左（照 Take 挑接下來那頁的方向）。NewActive 不在 Remaining 裡（不該發生）時照 Remaining 的順序。
        /// 沒有 NewActive 回傳空的。
        /// </summary>
        public List<int> OpenOrder()
        {
            var order = new List<int>();
            if (!NewActive.HasValue) return order;
            int first = NewActive.Value;
            order.Add(first);
            int at = Remaining.IndexOf(first);
            if (at < 0)
            {
                foreach (var id in Remaining)
                    if (!order.Contains(id)) order.Add(id);
                return order;
            }
            for (int d = 1; at + d < Remaining.Count || at - d >= 0; d++)
            {
                if (at + d < Remaining.Count) order.Add(Remaining[at + d]);
                if (at - d >= 0) order.Add(Remaining[at - d]);
            }
            return order;
        }
    }

    /// <summary>
    /// 一個存檔槽的全部分頁組。不放進遊戲存檔：存在 mod 自己的檔案，RunId 是遊戲存檔的
    /// playerStore.runID（每開一場新遊戲換一個），同一槽開了新遊戲就整份重來（照一鍵關窗、視窗群組）。
    /// 合併、拆開、重排的規則都在這裡，不碰 Unity，離線測試（mod\verify）直接測。
    /// </summary>
    sealed class TabRecord
    {
        /// <summary>
        /// 資料檔的版本。加分頁名稱的編號（TabGroup.Numbers）時沒有升：只是多一個欄位，舊版 mod 當成不認得的欄位原樣留著，
        /// 新版讀到沒有這欄的舊檔照分頁順序補（Rules.Number），兩邊都不用看版本。
        /// </summary>
        public const int CurrentVersion = 1;
        [JsonProperty("version")] public int Version { get; set; } = CurrentVersion;
        [JsonProperty("slot")] public int Slot { get; set; }
        [JsonProperty("runId")] public string RunId { get; set; } = "";
        [JsonProperty("groups")] public List<TabGroup> Groups { get; set; } = new List<TabGroup>();
        /// <summary>不認得的欄位原樣保留（新版 mod 加的欄位，換回舊版時不丟）。</summary>
        [JsonExtensionData] public IDictionary<string, JToken> Extra { get; set; }
        /// <summary>
        /// 這一份讀進來時是怎麼來的、整理掉了什麼（2.9.0 起，TabStore.Load 填；讀檔的 log 摘要用）。
        /// 只放在記憶體、不寫進檔案（JsonIgnore）；不是 Load 讀進來的（離線測試自己建的）是 null。
        /// </summary>
        [JsonIgnore] public LoadNote Loaded { get; set; }

        /// <summary>這個編號在哪一組（不在任何一組回傳 null）。0＝還沒發編號，不可能在組裡。</summary>
        public TabGroup Find(int id)
        {
            if (id == 0) return null;
            foreach (var g in Groups)
                if (g != null && g.Contains(id)) return g;
            return null;
        }

        /// <summary>
        /// 把 moving（一個分頁，或拖標題列時的一整組）併進 targetId 所在的組。
        /// targetId 還不在任何一組時，用它開一組新的，位置是 (x, y)（目標視窗現在的位置）；已經在組裡時位置不變。
        /// insertBefore＝插在這個分頁前面（拖到分頁條中間），null 或找不到＝加在最後（拖到標題列）。
        /// 合併後 movingActive 變成目前那頁。moving 原本所在的組各自收拾，結果放在 sources。
        /// moving 裡有 targetId、或 moving 是空的時不動作，回傳 null。
        /// 鎖住的組：目標那組的鎖有效、要有新成員加進去，或 moving 裡有別的鎖有效的組的組員要被拿走，也不動作、回傳 null。
        /// 鎖有不有效看 LockHolds（alive：組員活著沒有，null＝不知道）。
        /// Tabs 找目標時就擋了（鎖住的組不算目標、鎖住的組被拖時不找目標），這裡再守一次，資料不會因為漏掉的路被改。
        /// 目標那組活著的組員不到兩個（StartsNewGroup，2.8.1 起）：把 targetId 從舊組拿出來，照「還不在任何一組」開新的、沒鎖的組，
        /// 位置是 (x, y)。舊組剩兩個以上（都不在店裡）就連同鎖、位置、編號留著，等它們回來；剩不到兩個解散（Take）。
        /// moving 原本所在的組拿走分頁時，接下來那頁先挑活著的（Take，2.8.1 起）。
        /// </summary>
        public TabGroup Merge(IList<int> moving, int movingActive, int targetId, int? insertBefore, float x, float y, out List<SourceChange> sources,
                              Func<int, bool> alive = null)
        {
            sources = new List<SourceChange>();
            var ids = Distinct(moving);
            if (ids.Count == 0 || targetId == 0 || ids.Contains(targetId) || !ids.Contains(movingActive)) return null;

            var target = Find(targetId);
            if (target != null && LockHolds(target, alive) && ids.Any(id => !target.Contains(id))) return null;
            foreach (var id in ids)
            {
                var from = Find(id);
                if (from != null && from != target && LockHolds(from, alive)) return null;
            }
            if (StartsNewGroup(target, alive))
            {
                // 目標那組在店裡的只剩目標自己（其他賣掉、帶出門）：玩家眼中它只是一個單獨的視窗，那組已經解散了。
                // 沿用舊組的話會帶著舊的鎖、跳回舊的位置（只剩一頁時 Reconcile 不跟著改位置），賣掉的那頁回來時還會跑進新組。
                // 舊組不在畫面上，收拾的結果不放進 sources：呼叫者照 sources 開接下來那頁，開的會是不在店裡的頁。
                // 目標的編號跟著從舊組拿掉，在新組照 Renumber 重新分配
                Take(target, new List<int> { targetId }, alive);
                target = null;
            }
            if (target == null)
            {
                target = new TabGroup { Members = new List<int> { targetId }, Active = targetId, X = x, Y = y };
                Groups.Add(target);
            }

            // 編號跟著箱子走：從別組移過來的帶著原本的編號，在目標那組算新來的（呼叫者接著叫 Renumber）
            var carried = new Dictionary<int, TabNumber>();
            foreach (var id in ids)
            {
                var from = Find(id);
                if (from != null && from != target && from.Numbers != null && from.Numbers.TryGetValue(id, out var n)) carried[id] = n;
            }

            // 先從原本的組拿出來（可能就是目標那組：在同一組的分頁條裡拖，等於重排）
            foreach (var g in Groups.Where(g => g != null && g != target && g.Members.Any(ids.Contains)).ToList())
                sources.Add(Take(g, ids, alive));
            target.Members.RemoveAll(ids.Contains);

            int at = insertBefore.HasValue ? target.Members.IndexOf(insertBefore.Value) : -1;
            if (at < 0) at = target.Members.Count;
            target.Members.InsertRange(at, ids);
            target.Active = movingActive;
            if (carried.Count > 0)
            {
                target.Numbers ??= new Dictionary<int, TabNumber>();
                foreach (var kv in carried) target.Numbers[kv.Key] = kv.Value;
            }
            return target;
        }

        /// <summary>
        /// 這次合併裡哪些是「新來的」（給 TabGroup.Renumber）：不在目標那組的。在同一組的分頁條裡拖不算新來的。
        /// 要在 Merge 之前叫（之後就都在目標那組了）。alive 要和 Merge 給的一樣：Merge 會開新組時（StartsNewGroup）
        /// 新組原本只有目標，拖過來的全都算新來的。
        /// </summary>
        public HashSet<int> Arrivals(IEnumerable<int> moving, int targetId, Func<int, bool> alive = null)
        {
            var target = Find(targetId);
            if (StartsNewGroup(target, alive)) target = null;
            var set = new HashSet<int>();
            foreach (var id in Distinct(moving))
                if (target == null || !target.Contains(id)) set.Add(id);
            return set;
        }

        /// <summary>
        /// 合併前的預告：預告分頁要寫放開後的名稱＋編號。照 Merge＋Renumber 同樣的規則算 moving 併進 targetId 那組後的編號，
        /// 不改資料。targetId 不在任何一組時當成只有它自己的一組（它還沒有編號）。插入的位置不影響編號（組裡原本的先分配），所以不用給。
        /// 還沒發編號（0）的物品由呼叫者換成不會撞到的假編號。
        /// alive 要和放開時給 Merge 的一樣：Merge 會開新組時（StartsNewGroup）照「新組＝目標＋拖過來的」算，
        /// 舊組裡不在店裡的組員不算進來，目標的舊編號也跟著舊組拿掉（2.8.1 起）。
        /// </summary>
        public Dictionary<int, TabNumber> PreviewNumbers(IList<int> moving, int targetId, Func<int, string> nameOf, Func<int, bool> alive = null)
        {
            var ids = Distinct(moving);
            var target = Find(targetId);
            bool startsNew = StartsNewGroup(target, alive);
            if (startsNew) target = null;
            var order = target != null ? target.Members.Where(id => !ids.Contains(id)).ToList() : new List<int> { targetId };
            var fresh = Arrivals(ids, targetId, alive);
            order.AddRange(ids);
            TabNumber StoredOf(int id)
            {
                if (startsNew && id == targetId) return null;
                var g = Find(id);
                return g != null && g.Numbers != null && g.Numbers.TryGetValue(id, out var n) ? n : null;
            }
            return Rules.Number(order, nameOf, StoredOf, fresh);
        }

        /// <summary>
        /// 把一個分頁拖出分頁條、放在空的地方：從它的組拿掉，變回獨立的視窗。
        /// 不在任何一組、或那組的鎖有效（LockHolds；組員拖不出去；Tabs 拖鎖住的組的分頁時一律照重排放，這裡再守一次）時回傳 null。
        /// 拖出來的是目前那頁時，接下來那頁先挑活著的（alive，Take，2.8.1 起）。
        /// </summary>
        public SourceChange Detach(int id, Func<int, bool> alive = null)
        {
            var g = Find(id);
            return g == null || LockHolds(g, alive) ? null : Take(g, new List<int> { id }, alive);
        }

        /// <summary>
        /// 這組的鎖現在算不算數（審查後改）：存的 Locked 而且活著的組員至少兩個（Rules.LockHolds）。
        /// alive：組員活著沒有（和畫分頁條同一個條件：開著，或店裡找得到）；null＝不知道（店裡的物品清單抓不到），鎖照存的旗標算。
        /// 只剩一頁活著時那個視窗沒有分頁條、看不到鏈條，照存的旗標擋會卡住（又不能右鍵解鎖）；存的旗標不動：
        /// 帶出門的組員回來、又有兩頁活著時鎖照舊。只剩一頁活著時別的視窗併過來，Merge 開新的、沒鎖的組（StartsNewGroup），
        /// 舊組（連鎖）留給不在的組員。
        /// </summary>
        public static bool LockHolds(TabGroup g, Func<int, bool> alive) =>
            g != null && Rules.LockHolds(g.Locked, alive == null ? -1 : g.Members.Count(alive));

        /// <summary>
        /// 併進 g（目標那組）時要不要改開一個新的組（2.8.1 起）：活著的組員不到兩個，玩家眼中只剩一個單獨的視窗、組已經解散了。
        /// alive 和 LockHolds 同一個意思；null（不知道）時照舊併進原本那組。Merge、Arrivals、PreviewNumbers 與 Tabs 算目標的位置、
        /// 畫預告的鏈條都用這個判斷，放開前後才會一致。
        /// </summary>
        public static bool StartsNewGroup(TabGroup g, Func<int, bool> alive) =>
            g != null && alive != null && g.Members.Count(alive) < 2;

        /// <summary>
        /// 在同一組的分頁條裡重排：把 id 移到 insertBefore 前面（null＝最後）。目前那頁不變。
        /// 回傳順序有沒有變。
        /// </summary>
        public bool Reorder(int id, int? insertBefore)
        {
            var g = Find(id);
            if (g == null || insertBefore == id) return false;
            var before = g.Members.ToList();
            g.Members.Remove(id);
            int at = insertBefore.HasValue ? g.Members.IndexOf(insertBefore.Value) : -1;
            if (at < 0) at = g.Members.Count;
            g.Members.Insert(at, id);
            return !before.SequenceEqual(g.Members);
        }

        /// <summary>讀檔後丟掉「存檔裡還沒發過」的編號（Rules.IsStale），剩不到兩頁的組解散。回傳丟了幾個編號。</summary>
        public int PruneStale(int currentUniqueId)
        {
            int n = 0;
            foreach (var g in Groups.Where(g => g != null).ToList())
            {
                var stale = g.Members.Where(id => Rules.IsStale(id, currentUniqueId)).ToList();
                if (stale.Count > 0)
                {
                    n += stale.Count;
                    Take(g, stale);
                }
            }
            Groups.RemoveAll(g => g == null || g.Members.Count < 2);
            return n;
        }

        /// <summary>
        /// 從組 g 拿走 ids，收拾剩下的：目前那頁被拿走時改看右邊那頁（沒有就左邊，照瀏覽器）；剩不到兩頁就解散。
        /// alive（2.8.1 起，和 LockHolds 同一個意思）：接下來那頁先找右邊、再找左邊活著的（開著或店裡找得到），都不活著才照舊挑。
        /// 賣掉、帶出門的組員只是不顯示，選到它的話呼叫者（Tabs.ShowSource）開不了，原本那組整個從畫面消失。null（不知道）時照舊。
        /// </summary>
        SourceChange Take(TabGroup g, ICollection<int> ids, Func<int, bool> alive = null)
        {
            var c = new SourceChange { X = g.X, Y = g.Y };
            int activeIndex = g.Members.IndexOf(g.Active);
            c.ActiveMoved = ids.Contains(g.Active) || activeIndex < 0;
            if (c.ActiveMoved)
            {
                int? next = (alive != null ? NextActive(g, ids, activeIndex, alive) : null) ?? NextActive(g, ids, activeIndex, null);
                if (next.HasValue) g.Active = next.Value;
            }
            g.Members.RemoveAll(ids.Contains);
            // 拿走的分頁的編號一起拿掉（拆出來的變回獨立視窗；移到別組的由 Merge 先帶走）。留下的編號不動
            if (g.Numbers != null)
            {
                foreach (var id in ids) g.Numbers.Remove(id);
                if (g.Numbers.Count == 0) g.Numbers = null;
            }
            c.Remaining = g.Members.ToList();
            c.NewActive = g.Members.Count > 0 ? g.Active : (int?)null;
            if (g.Members.Count < 2)
            {
                c.Dissolved = true;
                Groups.Remove(g);
            }
            return c;
        }

        /// <summary>
        /// Take 拿走目前那頁之後接下來看哪頁：留下來的（不在 ids 裡）、而且 ok（null＝不挑）的，先右邊、再左邊；沒有回傳 null。
        /// 目前那頁不在組裡（資料不一致，activeIndex &lt; 0）時從第一個開始找。
        /// </summary>
        static int? NextActive(TabGroup g, ICollection<int> ids, int activeIndex, Func<int, bool> ok)
        {
            bool Pick(int m) => !ids.Contains(m) && (ok == null || ok(m));
            if (activeIndex < 0)
            {
                foreach (var m in g.Members)
                    if (Pick(m)) return m;
                return null;
            }
            for (int i = activeIndex + 1; i < g.Members.Count; i++)
                if (Pick(g.Members[i])) return g.Members[i];
            for (int i = activeIndex - 1; i >= 0; i--)
                if (Pick(g.Members[i])) return g.Members[i];
            return null;
        }

        static List<int> Distinct(IEnumerable<int> ids)
        {
            var list = new List<int>();
            if (ids == null) return list;
            foreach (var id in ids)
                if (id != 0 && !list.Contains(id)) list.Add(id);
            return list;
        }
    }

    /// <summary>
    /// 讀分頁檔時這一份是怎麼來的、讀的時候整理掉了什麼（2.9.0 起，TabRecord.Loaded；讀檔的 log 摘要用）。
    /// 起因是玩家回報讀檔後鎖住的組有幾頁分開：玩家版原本只在出例外時寫 log，
    /// 貼來的 log 看不出是資料掉了還是別的原因。讀檔後丟「存檔裡還沒有的」編號（PruneStale）由 Tabs 另外算，不放這裡。
    /// </summary>
    sealed class LoadNote
    {
        /// <summary>檔案是這一槽另一場遊戲的（runID 不同，同一槽開了新遊戲），換成新的一份。</summary>
        public bool OtherRun;
        /// <summary>
        /// Normalize 拿掉的不合理的編號：0，與重複的（同一組裡重複，或已經在前面的組裡）。
        /// 剩不到兩頁而整組拿掉時，那組留下來的組員不算在這裡（它們本身沒問題），改算在 DroppedGroups。
        /// </summary>
        public int BadIds;
        /// <summary>Normalize 拿掉的組：剩不到兩頁的（檔案裡本來就不到兩頁，或拿掉不合理的編號後剩不到兩頁）。null 的組不算。</summary>
        public int DroppedGroups;
    }

    /// <summary>
    /// slot_&lt;N&gt;.json 的讀寫（照一鍵關窗的 LockStore）。檔案放在哪裡由呼叫端給的兩個函式決定：遊戲裡是 ModHelper 的 ModData
    /// （存檔資料夾的 ModData\dbfoxtw_window-tabs\），離線測試是記憶體。不自己開檔：遊戲的掃描會要求宣告檔案權限，
    /// 玩家啟用時跳警告。JSON 用遊戲自帶的 Newtonsoft.Json（Mono 版沒有 System.Text.Json）；格式和 Demo 版（System.Text.Json 寫的）一樣，
    /// 欄位名稱靠 JsonProperty 對上，中文照原樣寫（Newtonsoft 預設不跳脫非 ASCII 的字）。
    /// </summary>
    sealed class TabStore
    {
        static readonly JsonSerializerSettings Json = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Ignore,
            // 不認得的欄位（JsonExtensionData 的 JToken）裡含時間的 ISO 日期字串，預設會被讀成 DateTime、寫回去變成另一種寫法
            // （"2026-10-29T00:00:00.000Z" → "2026-10-29T00:00:00Z"，帶時區的換成本機時區），不算「原樣保留」：一律當字串讀
            DateParseHandling = DateParseHandling.None,
        };

        readonly Func<string, string> _read;
        readonly Action<string, string> _write;
        readonly Action<string> _warn;
        readonly Func<IEnumerable<string>> _list;
        readonly string _saveRoot;

        /// <param name="read">讀檔：檔名 → 內容，沒有這個檔回傳 null。</param>
        /// <param name="write">寫檔：檔名、內容。</param>
        /// <param name="list">
        /// 列出資料夾裡的檔名（2.8.1 起，GPT 發布審查 #1，遊戲裡是 ModHelper.ListModDataFiles：相對路徑、正斜線、連子資料夾）。
        /// read 回傳 null 時用它確認檔案是不是真的不在（Load）。<b>正式版一定要給</b>（WindowTabsMod.Init）；null 時照 2.8.1 以前把 null 當成沒有檔案，
        /// 只給不在意這件事的離線測試用。
        /// </param>
        /// <param name="saveRoot">存檔資料夾（Application.persistentDataPath）：例外訊息裡的這段換成代稱（Rules.HidePaths）。null＝只換使用者資料夾。</param>
        public TabStore(Func<string, string> read, Action<string, string> write, Action<string> warn,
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
        /// 讀寫分頁檔失敗的例外訊息去掉玩家的路徑（Rules.HidePaths，2.8.1 起）。這裡的警告、readError 與 Tabs.Persist 的寫入警告都經過它：
        /// 玩家回報問題時會貼 Player.log。
        /// </summary>
        public string Hide(string message) => Rules.HidePaths(message, _saveRoot);

        /// <summary>
        /// 讀第 slot 槽；沒有檔案、壞掉（內容另存成 .bad 保留，記警告）或是別場遊戲的，回傳一份新的。順手清掉不合理的組。
        /// 讀檔本身丟例外（ModHelper 讀不了，例如檔案被別的程式占著）時回傳 null（2.8.1 起）：檔案可能好好的，當成空的一份的話，
        /// 之後一寫檔就把原本的分頁組覆寫掉。內容壞掉、備份 .bad 又寫不進去時也一樣回傳 null（2.8.1 起）：用新的一份的話，
        /// 下一次寫檔就把原內容蓋掉、再也拿不回來。讀回 null（遊戲說沒有這個檔）但檔案清單列得到它、或列不出清單時也一樣回傳 null
        /// （2.8.1 起，ConfirmMissing）。這幾條不記警告，由呼叫的人記（Tabs 隔一段時間重試，連續失敗只記一次；
        /// 重讀時備份寫得進去，就照壞掉的那條改用新的一份）。例外的訊息都先去掉玩家的路徑（Hide）。
        /// </summary>
        public TabRecord Load(int slot, string runId) => Load(slot, runId, out _);

        /// <param name="readError">
        /// 回傳 null 時是原因（讀檔丟例外的訊息、內容壞了而備份也寫不進去的說明、讀回 null 而檔案在或列不出清單的說明；都去掉了路徑）；其他時候是 null。
        /// </param>
        public TabRecord Load(int slot, string runId, out string readError)
        {
            readError = null;
            var name = FileName(slot);
            var fresh = new TabRecord { Slot = slot, RunId = runId ?? "", Loaded = new LoadNote() };
            string text;
            try { text = _read(name); }
            catch (Exception e)
            {
                readError = Hide(e.Message);
                return null;
            }
            if (text == null)
            {
                // 讀回 null 不一定是沒有檔案（2.8.1 起，GPT 發布審查 #1）：遊戲的 ReadModDataFileText 先看 File.Exists，
                // File.Exists 讀不到檔案屬性（沒有權限、磁碟錯誤）時也是 false、不丟例外。當成沒有檔案的話，之後一寫檔就把原本的分頁組蓋掉
                readError = ConfirmMissing(name);
                return readError == null ? fresh : null;
            }
            try
            {
                var r = JsonConvert.DeserializeObject<TabRecord>(text, Json);
                if (r == null) throw new JsonException("內容是 null");
                if (r.RunId != (runId ?? ""))
                {
                    fresh.Loaded.OtherRun = true; // 同一槽開了新遊戲：讀檔的摘要寫出這個原因
                    return fresh;
                }
                r.Slot = slot;
                r.Loaded = Normalize(r);
                return r;
            }
            catch (Exception e)
            {
                var bad = name + ".bad";
                try { _write(bad, text); }
                catch (Exception be)
                {
                    // 備份寫不進去：當成讀不了（2.8.1 起，審查後改）。改用新的一份的話，下一次寫檔就用空的資料蓋掉原檔，
                    // 原內容沒有任何備份。回傳 null 由 Tabs 照讀不了的做法警告一次、隔幾秒重讀
                    readError = $"內容壞了（{Hide(e.Message)}），備份 {bad} 也寫不進去（{Hide(be.Message)}）";
                    return null;
                }
                _warn($"{name} 讀不了（{Hide(e.Message)}），改用新的一份；原內容備份成 {bad}");
                return fresh;
            }
        }

        /// <summary>
        /// 讀檔回傳 null 之後，用檔案清單確認 name 真的不在（2.8.1 起）：真的不在回傳 null（照舊用新的一份）；
        /// 列得到這個檔（比對不分大小寫，Windows 的檔案系統不分）、列舉丟例外，或清單是 null（ModHelper 不會這樣，保險起見）時，
        /// 回傳讀不了的原因，Load 當成讀不了、回傳 null，由 Tabs 照讀不了的做法警告一次、隔幾秒重讀。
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
                // 清單是相對於 ModData 資料夾的路徑（子資料夾用 / 分隔），分頁檔在最上層，所以直接比整個名字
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
        /// 手改壞或舊版留下的資料整理成合理的樣子：去掉 0 與重複的編號、同一個編號只留在第一組、
        /// 目前那頁不在組裡時改成第一頁、不到兩頁的組拿掉（鎖住的組也一樣，鎖跟著消失）；分頁名稱的編號只留組裡有的、編號是正數而且有名字的
        /// （舊版 mod 讀到新檔時把 numbers 當成不認得的欄位原樣留著，但分頁可能已經被它移到別組）。
        /// 同名同號的重複留給 Renumber 處理。
        /// 回傳拿掉了什麼（2.9.0 起，讀檔的 log 摘要用）：不合理的編號（0、重複）幾個、剩不到兩頁拿掉的組幾組。
        /// </summary>
        internal static LoadNote Normalize(TabRecord r)
        {
            var note = new LoadNote();
            r.Groups ??= new List<TabGroup>();
            var seen = new HashSet<int>();
            foreach (var g in r.Groups)
            {
                if (g == null) continue;
                var list = new List<int>();
                foreach (var id in g.Members ?? new List<int>())
                {
                    if (id != 0 && seen.Add(id)) list.Add(id);
                    else note.BadIds++;
                }
                g.Members = list;
                if (!list.Contains(g.Active) && list.Count > 0) g.Active = list[0];
                if (g.Numbers != null)
                {
                    foreach (var id in g.Numbers.Keys.ToList())
                    {
                        var n = g.Numbers[id];
                        if (!list.Contains(id) || n == null || n.N <= 0 || n.Name == null) g.Numbers.Remove(id);
                    }
                    if (g.Numbers.Count == 0) g.Numbers = null;
                }
            }
            note.DroppedGroups = r.Groups.Count(g => g != null && g.Members.Count < 2);
            r.Groups.RemoveAll(g => g == null || g.Members.Count < 2);
            return note;
        }

        /// <summary>
        /// 整份寫回。ModHelper 只有整檔寫入（沒有先寫暫存檔再換名的做法），寫到一半當掉的話下次讀到壞檔，
        /// Load 會備份成 .bad 再重來：丟的只是分頁組，重新拖一次就好，不影響遊戲。
        /// </summary>
        public void Save(TabRecord r) => _write(FileName(r.Slot), JsonConvert.SerializeObject(r, Json));
    }

    /// <summary>
    /// 讀寫分頁檔失敗後隔一段時間再試（2.8.1 起；Tabs 讀檔、寫檔各一個）：不每幀重試、不每幀洗警告。
    /// 連續失敗時警告只記第一次，恢復時記一行。時間由呼叫的人給（遊戲裡是不受暫停影響的 Time.unscaledTime），
    /// 不碰 Unity，離線測試直接測。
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

        /// <summary>下次不等、馬上試（回到店鋪畫面、讀檔事件）；連續失敗的狀態不變，再失敗也不重記警告。</summary>
        public void RetryNow() => _at = float.NegativeInfinity;

        /// <summary>重新開始算（讀的換成別的槽）：不算恢復、不記 log，那一槽再失敗時重新警告一次。</summary>
        public void Reset()
        {
            Failing = false;
            _at = 0f;
        }
    }
}
