using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ProbablyStolenTodo
{
    /// <summary>
    /// 一個項目。Kind 用字串而不是列舉：之後再加種類（例如每週待辦）時，舊版 mod 讀到不認得的種類也不會壞
    /// （當成筆記顯示，種類與欄位原樣存回去）。
    /// </summary>
    sealed class TodoItem
    {
        public const string KindTodo = "todo";   // 一次待辦：勾了就一直是勾選
        public const string KindDaily = "daily"; // 每日待辦：遊戲換到下一天時自動取消勾選
        public const string KindNote = "note";   // 筆記：沒有勾選框
        public const string KindSection = "section"; // 分區標題：text 是名稱，到下一條標題前的項目都屬於它

        [JsonProperty("id")] public string Id { get; set; } = NewId();
        /// <summary>新項目的 id（GUID，不同存檔不會撞到）；複製存檔時分區換新的 id 也用它。</summary>
        public static string NewId() => Guid.NewGuid().ToString("N");
        [JsonProperty("kind")] public string Kind { get; set; } = KindTodo;
        [JsonProperty("text")] public string Text { get; set; } = "";
        [JsonProperty("done")] public bool Done { get; set; }
        /// <summary>
        /// 每日待辦勾在遊戲的第幾天（規則見 <see cref="TodoList.ApplyLoadedDay"/>）；null＝沒勾，或勾的時候還不確定是第幾天。
        /// 一次待辦用不到，一律是 null；null 時不寫進檔案，資料檔保持乾淨。
        /// </summary>
        [JsonProperty("doneDay", NullValueHandling = NullValueHandling.Ignore)] public int? DoneDay { get; set; }
        [JsonProperty("created")] public DateTime Created { get; set; } = DateTime.Now;

        /// <summary>新版 mod 加的欄位原樣保留，用舊版存檔時不會被丟掉。</summary>
        [JsonExtensionData] public IDictionary<string, JToken> Extra { get; set; }

        /// <summary>有勾選框（一次待辦、每日待辦）；其他種類（筆記、分區標題、不認得的）沒有。</summary>
        [JsonIgnore] public bool HasCheck => Kind == KindTodo || Kind == KindDaily;
        [JsonIgnore] public bool IsDaily => Kind == KindDaily;
        [JsonIgnore] public bool IsSection => Kind == KindSection;
    }

    /// <summary>一個存檔槽的待辦資料。RunId 是遊戲存檔裡 playerStore.runID（每開一場新遊戲產生一個 GUID）。</summary>
    sealed class SlotData
    {
        /// <summary>
        /// 2：加了每日待辦（daily）、分區標題（section）與 lastResetDay。
        /// 3：每日待辦加 doneDay（勾在第幾天）。
        /// </summary>
        public const int CurrentVersion = 3;
        [JsonProperty("version")] public int Version { get; set; } = CurrentVersion;
        [JsonProperty("slot")] public int Slot { get; set; }
        [JsonProperty("runId")] public string RunId { get; set; } = "";
        /// <summary>
        /// 每日待辦上次對照的遊戲天數；null＝還沒看過天數。2.0.0 起換日看的是這次讀檔裡對照過的天數，
        /// 這裡照樣記著：舊版 mod 讀得懂，也用來把 version 2 的檔搬成 doneDay（<see cref="TodoStore"/> 的 Normalize）。
        /// </summary>
        [JsonProperty("lastResetDay")] public int? LastResetDay { get; set; }
        [JsonProperty("items")] public List<TodoItem> Items { get; set; } = new List<TodoItem>();
        [JsonExtensionData] public IDictionary<string, JToken> Extra { get; set; }

        /// <summary>
        /// 從檔案讀進來時，版本號先當成 1：檔裡沒有 version 欄位時 Newtonsoft 保留屬性的預設值（CurrentVersion），
        /// 手寫或手改、缺 version 的舊檔會被當成新格式、不搬（勾著的每日待辦就不會照 lastResetDay 補 doneDay）。
        /// 檔裡有 version 就照檔裡的；程式裡 new 出來的照樣是 CurrentVersion。
        /// </summary>
        [OnDeserializing]
        void BeforeRead(StreamingContext _) => Version = 1;
    }

    /// <summary>mod 自己的設定與畫面狀態：全域的，每個存檔共用，不跟著存檔（2026-10-04 使用者決定）。</summary>
    sealed class Settings
    {
        [JsonProperty("version")] public int Version { get; set; } = 1;
        /// <summary>懸浮單左上角在畫布上的位置（參考解析度 1920×1080 的單位，y 往下為負）；null＝預設位置。</summary>
        [JsonProperty("panelX")] public float? PanelX { get; set; }
        [JsonProperty("panelY")] public float? PanelY { get; set; }
        /// <summary>懸浮單的寬高（拖右下角改）；null＝預設 400×520。</summary>
        [JsonProperty("panelW")] public float? PanelW { get; set; }
        [JsonProperty("panelH")] public float? PanelH { get; set; }
        /// <summary>整張摺起來（只剩標題列）。</summary>
        [JsonProperty("collapsed")] public bool Collapsed { get; set; }

        // ── 設定頁 ──
        /// <summary>字型大小的範圍：50%～150%（2026-10-04 使用者看過 10%～200% 後決定：再小看不出效果、再大沒人需要）。</summary>
        public const int MinFontScale = 50, MaxFontScale = 150, FontScaleStep = 10;
        public const string NewlineEnter = "enter", NewlineShiftEnter = "shiftEnter";
        public const string SaveImmediate = "immediate", SaveFollowGame = "followGame";

        /// <summary>字型大小（百分比，50～150；設定檔裡超出範圍的值照範圍夾）：懸浮單裡面整塊等比例縮放，外框大小不變。</summary>
        [JsonProperty("fontScale")] public int FontScale { get; set; } = 100;
        /// <summary>待辦和筆記的換行：enter＝Enter 換行（預設）；shiftEnter＝Shift+Enter 換行、Enter 完成編輯。分區名稱一律 Enter 完成。</summary>
        [JsonProperty("newline")] public string Newline { get; set; } = NewlineEnter;
        /// <summary>
        /// Enter 完成編輯後自動在下面新增一條同種類的（分區名稱：在那一區最上面新增一條一次待辦），接著打。
        /// 只有換行選 Shift+Enter（Enter 是完成編輯）時有作用（2026-10-04 使用者決定）。
        /// </summary>
        [JsonProperty("autoNext")] public bool AutoNext { get; set; }
        /// <summary>存檔點：immediate＝改了馬上存（預設）；followGame＝等遊戲存檔才寫，讀檔時丟掉還沒存的改動。</summary>
        [JsonProperty("saveMode")] public string SaveMode { get; set; } = SaveImmediate;

        /// <summary>不透明度的範圍：20%～100%（再淡就看不見了），每次 10%（2026-10-04 使用者決定）。</summary>
        public const int MinOpacity = 20, MaxOpacity = 100, OpacityStep = 10;
        /// <summary>
        /// 不透明度（百分比，20～100）：整張一起變淡（包括字）；滑鼠移到單上、打字、拖動或縮放時恢復 100%。
        /// 設定檔裡超出範圍的值照範圍夾。
        /// </summary>
        [JsonProperty("opacity")] public int Opacity { get; set; } = MaxOpacity;
        /// <summary>標題列顯示整張的進度（「4/19」）；分區標題的進度不受影響（2026-10-04 使用者決定，預設開＝和以前一樣）。</summary>
        [JsonProperty("showProgress")] public bool ShowProgress { get; set; } = true;
        /// <summary>鎖定位置：標題列拖不動、右下角的拉把藏起來；摺疊、勾選、編輯照常。</summary>
        [JsonProperty("locked")] public bool Locked { get; set; }
        /// <summary>樣式（第八輪）：代號，順序就是設定頁按鈕的順序（Theme.cs 照代號取顏色）。</summary>
        public const string StyleClassic = "classic", StyleTablet = "tablet", StyleInfo = "info", StyleCrate = "crate", StyleMenu = "menu", StyleReputation = "reputation";
        public static readonly string[] Styles = { StyleClassic, StyleTablet, StyleInfo, StyleCrate, StyleMenu, StyleReputation };
        /// <summary>樣式（預設經典＝第一版的樣子）；讀的時候用 <see cref="StyleId"/>。</summary>
        [JsonProperty("style")] public string Style { get; set; } = StyleClassic;
        /// <summary>目前的樣式代號：看不懂的值（手改設定檔、之後的版本拿掉的樣式）當經典。</summary>
        [JsonIgnore] public string StyleId => Array.IndexOf(Styles, Style) >= 0 ? Style : StyleClassic;

        /// <summary>
        /// 摺疊整張的鍵：單一個 KeyCode 名稱（例如 BackQuote），空字串＝沒有（預設，不設預設鍵）。
        /// 2.0.0 起在遊戲的「選項 → 按鍵綁定」改（CollapseKey）；1.0.x 存的組合鍵（例如 Ctrl+B）當成沒有，格式見 <see cref="ProbablyStolenTodo.Hotkey"/>。
        /// </summary>
        [JsonProperty("hotkey")] public string Hotkey { get; set; } = "";

        /// <summary>摺疊整張的鍵的作用：collapse＝摺疊／展開（預設，和 2.1.0 以前一樣）；hide＝隱藏／顯示整張。</summary>
        public const string KeyActionCollapse = "collapse", KeyActionHide = "hide";
        /// <summary>鍵的作用；讀的時候用 <see cref="KeyHides"/>。舊的設定檔沒有這一欄＝摺疊。</summary>
        [JsonProperty("keyAction")] public string KeyAction { get; set; } = KeyActionCollapse;
        /// <summary>鍵的作用是隱藏／顯示：看不懂的值（手改設定檔、之後的版本加的作用）當摺疊，照 <see cref="StyleId"/>。</summary>
        [JsonIgnore] public bool KeyHides => KeyAction == KeyActionHide;
        /// <summary>
        /// 整張藏起來：全域的，和 <see cref="Collapsed"/> 一樣重開遊戲、換存檔、回主選單再進店都維持；和摺疊各自獨立。
        /// 只有作用是隱藏、而且有鍵時才算數（<see cref="HiddenActive"/>）；不成立時由 <see cref="ClearStaleHidden"/> 清掉。
        /// </summary>
        [JsonProperty("hidden")] public bool Hidden { get; set; }

        /// <summary>隱藏有沒有生效：作用是隱藏、有綁鍵（hasKey），而且存著隱藏。沒有鍵就叫不回來，所以一律顯示。</summary>
        public bool HiddenActive(bool hasKey) => Hidden && KeyHides && hasKey;

        /// <summary>
        /// 隱藏不成立（作用是摺疊、或沒有鍵）時把存著的隱藏清掉，回傳有沒有清（呼叫端要寫回 settings.json）。
        /// 不清的話，之後重新綁鍵或改回隱藏時懸浮單會突然不見。讀設定（Init）、改鍵、改作用時都要叫。
        /// </summary>
        public bool ClearStaleHidden(bool hasKey)
        {
            if (!Hidden || (KeyHides && hasKey)) return false;
            Hidden = false;
            return true;
        }

        /// <summary>
        /// 選項裡鍵的作用的下拉按套用（CollapseKey.SetAction；遊戲每次按套用都叫，沒改也會叫）：0＝摺疊／展開、1＝隱藏／顯示。
        /// 範圍外的值、和目前作用相同時不動，回 false；看不懂的作用（當摺疊）選摺疊也算相同，留著原本的字（照 <see cref="StyleId"/>）。
        /// 不同就改 <see cref="KeyAction"/>、套 <see cref="ClearStaleHidden"/> 的清除，回 true（呼叫端寫回 settings.json）。判斷放這裡，離線測試測得到同一份。
        /// </summary>
        public bool ApplyKeyAction(int index, bool hasKey)
        {
            if (index != 0 && index != 1) return false;
            bool hide = index == 1;
            if (hide == KeyHides) return false;
            KeyAction = hide ? KeyActionHide : KeyActionCollapse;
            ClearStaleHidden(hasKey);
            return true;
        }

        /// <summary>隱藏模式下按鍵：切換隱藏、回傳新的狀態；只動 <see cref="Hidden"/>，不動 <see cref="Collapsed"/>（叫回來時照原本摺不摺）。</summary>
        public bool ToggleHidden() => Hidden = !Hidden;

        [JsonIgnore] public float FontK => MathUtil.Clamp(FontScale, MinFontScale, MaxFontScale) / 100f;
        [JsonIgnore] public float OpacityK => MathUtil.Clamp(Opacity, MinOpacity, MaxOpacity) / 100f;
        [JsonIgnore] public bool ShiftEnterNewline => Newline == NewlineShiftEnter;
        [JsonIgnore] public bool FollowGame => SaveMode == SaveFollowGame;
        [JsonIgnore] public bool AutoNextActive => AutoNext && ShiftEnterNewline;
        /// <summary>
        /// 摺起來的分區（項目 id）。放這裡而不是各存檔的資料檔：展開／摺疊是畫面狀態，「跟著遊戲存檔」時也要馬上存、讀檔不倒回。
        /// id 是 GUID，不同存檔不會撞到。
        /// </summary>
        [JsonProperty("collapsedSections")] public List<string> CollapsedSections { get; set; } = new List<string>();
        [JsonExtensionData] public IDictionary<string, JToken> Extra { get; set; }

        /// <summary>
        /// 複製存檔後（<see cref="TodoStore.CopySlot"/> 給分區換了新的 id）：原本摺著的分區，新的 id 也記成摺著，
        /// 兩槽一開始看起來一樣、之後各管各的。回傳有沒有加（呼叫端要寫回 settings.json）。
        /// </summary>
        public bool CopyCollapsed(IEnumerable<(string oldId, string newId)> ids)
        {
            if (ids == null) return false;
            CollapsedSections = CollapsedSections ?? new List<string>();
            bool added = false;
            foreach (var (oldId, newId) in ids)
            {
                if (oldId == null || newId == null || !CollapsedSections.Contains(oldId) || CollapsedSections.Contains(newId)) continue;
                CollapsedSections.Add(newId);
                added = true;
            }
            return added;
        }
    }

    /// <summary>寫 log 的介面：遊戲裡接遊戲的 ModLog（Player.log），離線測試（mod/verify）印到命令列。</summary>
    interface ILog
    {
        void Msg(string s);
        void Warning(string s);
        void Error(string s);
    }

    /// <summary>
    /// 資料檔的讀寫（路徑都是資料夾裡的相對路徑，用 / 分隔，可以有子資料夾，例如 archive/slot_9_…json）。
    /// 遊戲裡是 ModHelper 的 ModData（存檔資料夾的 ModData\dbfoxtw_todo\）：直接用 System.IO 的話遊戲的掃描會要求宣告檔案權限，
    /// 玩家啟用時跳警告。離線測試接暫存資料夾。ModHelper 沒有改名，所以 TodoStore 的「搬移」都是寫新的檔＋刪舊的檔。
    /// </summary>
    interface IDataFiles
    {
        bool Exists(string path);
        /// <summary>讀檔（UTF-8）；沒有這個檔回傳 null。</summary>
        string Read(string path);
        /// <summary>整檔寫入（UTF-8，子資料夾不在時自己建）。</summary>
        void Write(string path, string text);
        /// <summary>讀原始的位元組；沒有這個檔回傳 null。讀不懂的檔改名留著時用，內容一個位元組都不改。</summary>
        byte[] ReadBytes(string path);
        void WriteBytes(string path, byte[] bytes);
        /// <summary>刪檔；回傳有沒有刪（本來就沒有＝false）。</summary>
        bool Delete(string path);
    }

    /// <summary>
    /// 資料檔：存檔資料夾的 ModData\dbfoxtw_todo\（透過 <see cref="IDataFiles"/>），完全不碰遊戲存檔。
    /// - slot_&lt;N&gt;.json：第 N 槽目前這場遊戲的待辦，檔內記著 runId。
    /// - archive/slot_&lt;N&gt;_&lt;runId&gt;.json：同一槽開了新遊戲時，舊的待辦搬過來封存（不刪）；讀回那場遊戲的存檔時會搬回來。
    /// 玩家在遊戲裡刪掉存檔時，那一槽的 slot_&lt;N&gt;.json 跟著刪掉（<see cref="DeleteSlot"/>）；複製存檔時跟著複製（<see cref="CopySlot"/>）。
    /// 檔名、格式和 Demo（MelonLoader 版，放在遊戲資料夾的 UserData\ProbablyStolenTodo\）一樣：玩家把舊的檔搬過來也讀得懂。
    /// </summary>
    sealed class TodoStore
    {
        /// <summary>
        /// Newtonsoft.Json（遊戲自帶；Mono 沒有 Demo 時用的 System.Text.Json）。縮排、中文不跳脫（Newtonsoft 預設只跳脫控制字元），
        /// 玩家打開檔案看得懂。DateParseHandling.None：不認得的欄位（JsonExtensionData）裡像日期的字串照原樣保留，
        /// 不然會被讀成 DateTime、存回去時換了格式；Created 是 DateTime 屬性，照樣讀成日期。
        /// ObjectCreationHandling.Replace：清單一律換成檔案裡的，不接在預設值後面。
        /// </summary>
        static readonly JsonSerializerSettings Json = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            DateParseHandling = DateParseHandling.None,
            ObjectCreationHandling = ObjectCreationHandling.Replace,
        };

        const string ArchiveDir = "archive";
        const string SettingsFile = "settings.json";
        const string TmpSuffix = ".tmp";

        readonly IDataFiles _files;
        readonly ILog _log;

        public TodoStore(IDataFiles files, ILog log)
        {
            _files = files;
            _log = log;
        }

        static string SlotFile(int slot) => $"slot_{slot}.json";
        static string ArchiveFile(int slot, string runId) => $"{ArchiveDir}/slot_{slot}_{SafeName(runId)}.json";
        static string Stem(string path) => path.EndsWith(".json", StringComparison.Ordinal) ? path.Substring(0, path.Length - 5) : path;
        static string Stamp() => DateTime.Now.ToString("yyyyMMdd-HHmmss");

        static string SafeName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "unknown";
            var sb = new StringBuilder(s.Length);
            foreach (var c in s) sb.Append(char.IsLetterOrDigit(c) || c == '-' ? c : '_');
            return sb.ToString();
        }

        /// <summary>
        /// 取得第 slot 槽、這場遊戲（runId）的待辦。
        /// 同一場遊戲換了槽號（例如讀檔畫面的「找回存檔」把檔案搬到新槽號）時，新槽號從空的開始，舊槽的檔不動
        /// （Demo 時把舊槽的待辦跟著改名過去，正式版有複製存檔，那樣會把原本那一槽的待辦搬走）。
        /// 複製存檔另外由 <see cref="CopySlot"/> 處理。
        /// 回傳 null＝這次不綁定：
        /// - slot_N.json 是別場遊戲的、封存又失敗（例如 archive\ 寫不進去）；
        /// - slot_N.json 讀不了（讀檔本身失敗，例如被別的程式占著）、讀不懂又沒能改名保留一份，
        ///   或上次沒寫完的 slot_N.json.tmp 讀不了（它可能比 slot_N.json 新，用正式檔綁定的話，之後寫檔時 .tmp 先被寫回、
        ///   再被記憶體裡的舊清單蓋掉，.tmp 多的那幾項就沒了）；
        /// - 封存區有這場遊戲的待辦、這次卻搬不回來（封存檔或它的 .tmp 讀不了、slot_N.json 寫不進去）。給空清單的話，
        ///   第一次編輯就寫出同一個 runId 的 slot_N.json，之後一直用它，封存區那份再也不會搬回來。
        /// 用新的空清單的話，第一次編輯就寫進 slot_N.json、把原檔蓋掉（或讓封存的那份再也看不到）；呼叫端這次不顯示懸浮單，下次進店或讀檔再試。
        /// 讀不懂但改名保留成功（壞檔已經留了一份）、封存檔讀不懂（留在封存區，不會被蓋掉）、沒有檔案時照舊給空的一份。
        /// </summary>
        public SlotData Open(int slot, string runId)
        {
            var path = SlotFile(slot);
            var d = TryRead(path, out bool kept);
            if (kept)
            {
                Warn(KeptWarning(slot, path));
                return null;
            }
            if (d != null)
            {
                if (d.RunId == runId) { d.Slot = slot; return d; }
                if (!Archive(path, slot, d.RunId))
                {
                    Warn($"第 {slot} 槽換了另一場遊戲，但舊的待辦封存失敗：{path} 留著沒動；這次不顯示待辦，免得新的一場蓋掉舊的（下次進店或讀檔時再試）");
                    return null;
                }
            }
            var arch = ArchiveFile(slot, runId);
            try
            {
                if (_files.Exists(arch))
                {
                    if (Move(arch, path, out bool archBroken))
                    {
                        var r = TryRead(path, out bool movedKept);
                        if (movedKept)
                        {
                            Warn(KeptWarning(slot, path));
                            return null;
                        }
                        if (r != null && r.RunId == runId)
                        {
                            Info($"從封存區搬回第 {slot} 槽這場遊戲的待辦（{r.Items.Count} 項）");
                            r.Slot = slot;
                            return r;
                        }
                    }
                    else if (!archBroken)
                    {
                        // 搬不回來（讀不了或寫不進去，下次可能就好了）：封存檔原樣留著，這次不綁定。
                        // 封存檔讀不懂（archBroken）不算：下次也一樣讀不懂，不綁定的話這一場永遠看不到懸浮單；
                        // 它留在封存區、不會被新的 slot_N.json 蓋掉，照舊給空的一份
                        Warn(ArchiveWarning(slot, arch));
                        return null;
                    }
                }
            }
            catch (Exception e)
            {
                Warn(ArchiveWarning(slot, arch, e.Message));
                return null;
            }
            return new SlotData { Slot = slot, RunId = runId ?? "" };
        }

        /// <summary>
        /// 遊戲複製了存檔（讀檔畫面的複製）：把第 from 槽的待辦複製成第 to 槽的（槽號改掉，其他原樣）。
        /// 第 to 槽已經有待辦檔時不蓋過去（寫警告）；第 from 槽沒有待辦檔、讀不懂，或上次沒寫完的 .tmp 讀不了時不複製。回傳有沒有複製。
        /// 分區換新的 id（sectionIds：舊 id → 新 id，複製成了才有內容）：分區的摺疊狀態是全域設定、只用 id 查（Settings.CollapsedSections），
        /// id 照抄的話兩槽共用同一份，一邊摺起或刪掉分區，另一邊跟著變。呼叫端用 <see cref="Settings.CopyCollapsed"/> 把摺疊狀態複製一份。
        /// 其他項目的 id 照抄：只有分區的 id 拿來查全域的東西。
        /// </summary>
        public bool CopySlot(int from, int to, out List<(string oldId, string newId)> sectionIds)
        {
            sectionIds = new List<(string, string)>();
            var src = SlotFile(from);
            var dest = SlotFile(to);
            try
            {
                if (_files.Exists(dest) || _files.Exists(dest + TmpSuffix))
                {
                    Warn($"複製存檔：第 {to} 槽已經有待辦檔，不蓋過去（第 {from} 槽的待辦沒有複製）");
                    return false;
                }
                var d = Load<SlotData>(src, out _, out _, out var bad, out var tmpError);
                if (tmpError != null)
                {
                    // 上次沒寫完的 .tmp 可能比正式檔新：照正式檔複製的話，新的一槽少了 .tmp 裡的改動
                    Warn($"複製存檔：讀不了 {src}{TmpSuffix}（{tmpError.Message}），它可能比 {src} 新，不複製");
                    return false;
                }
                if (d == null)
                {
                    if (bad != null) Warn($"複製存檔：{src} 讀不懂（{bad.Message}），不複製");
                    return false;
                }
                Normalize(d);
                d.Slot = to;
                var ids = new List<(string, string)>();
                foreach (var i in d.Items)
                {
                    if (!i.IsSection) continue;
                    var id = TodoItem.NewId(); // 和新增分區時一樣
                    ids.Add((i.Id, id));
                    i.Id = id;
                }
                if (!Write<SlotData>(dest, JsonConvert.SerializeObject(d, Json))) return false;
                sectionIds = ids;
                Info($"複製存檔：第 {from} 槽的待辦（{d.Items.Count} 項）複製成第 {to} 槽的");
                return true;
            }
            catch (Exception e)
            {
                Err($"複製 {src} → {dest} 失敗：{e.Message}");
                return false;
            }
        }

        static void Normalize(SlotData d)
        {
            d.Items = d.Items ?? new List<TodoItem>();
            d.Items.RemoveAll(i => i == null);
            foreach (var i in d.Items) i.Text = i.Text ?? "";
            d.RunId = d.RunId ?? "";
            Migrate(d);
        }

        /// <summary>
        /// 舊版的檔搬成新的格式（判斷看升版前的版本號；比這版新的檔不動版本號）。
        /// version 2 以前（Demo 1.0.x 與 2.0.0 開發版）的每日待辦只有 done、沒有 doneDay：勾著的補上 doneDay＝lastResetDay，
        /// 讀到同一天維持勾著、讀到之後的天數取消勾選，和舊規則換日重置的結果一樣。
        /// lastResetDay 也是 null（從沒看過天數）就維持 null，第一次對照天數時補成那天、維持勾著（等於舊規則「第一次看到天數不動勾選」）。
        /// 版本號跟著升上來：讀進來的內容已經是新格式，之後怎麼寫出去（存檔、複製存檔）都是新格式。
        /// version 3 的檔裡勾著、沒有 doneDay 的意思是「勾的時候還不確定是第幾天」，不會再被補成 lastResetDay。
        /// </summary>
        static void Migrate(SlotData d)
        {
            if (d.Version >= SlotData.CurrentVersion) return;
            if (d.Version < 3)
                foreach (var i in d.Items)
                    if (i.IsDaily && i.Done && i.DoneDay == null) i.DoneDay = d.LastResetDay;
            d.Version = SlotData.CurrentVersion;
        }

        /// <summary>讀不了的待辦檔留著沒動、這次不綁定時的警告（<see cref="Open"/>）。</summary>
        static string KeptWarning(int slot, string path) =>
            $"第 {slot} 槽的待辦檔 {path} 讀不了（或讀不懂又沒能另存一份，或上次沒寫完的暫存檔讀不了）：檔案都留著沒動；這次不顯示待辦，免得蓋掉它們（下次進店或讀檔時再試）";

        /// <summary>封存區有這場遊戲的待辦、這次搬不回來時的警告（<see cref="Open"/>）；reason 是例外的訊息（沒有就不寫）。</summary>
        static string ArchiveWarning(int slot, string arch, string reason = null) =>
            $"第 {slot} 槽這場遊戲的待辦從封存區（{arch}）搬不回來{(reason != null ? $"（{reason}）" : "")}：封存區的檔留著沒動；這次不顯示待辦（下次進店或讀檔時再試）";

        /// <summary>
        /// 讀一個資料檔（含寫到一半的復原，見 <see cref="Load{T}"/>）。讀不懂的檔案改名留著（不刪、不覆蓋），
        /// 回傳 null 讓呼叫端另開新的；沒有檔案也回傳 null。
        /// kept＝原檔還在、內容拿不到又沒能另存一份（讀檔本身失敗，或讀不懂、改名保留又失敗），
        /// 或上次沒寫完的 path.tmp 讀不了（它可能比正式檔新）：呼叫端不能另開新的、也不能用正式檔，
        /// 不然第一次編輯就把原檔或 .tmp 裡較新的內容蓋掉。原檔與 .tmp 都不動。
        /// </summary>
        SlotData TryRead(string path, out bool kept)
        {
            kept = false;
            var d = Load<SlotData>(path, out _, out var badText, out var badError, out var tmpError);
            if (tmpError != null)
            {
                // 不用正式檔：之後 Write 先把 .tmp（讀得到時）寫回正式檔，再寫記憶體裡的舊清單加新改動，.tmp 多的那幾項就沒了
                Err($"讀不了 {path}{TmpSuffix}（{tmpError.Message}）：上次沒寫完的暫存檔，可能比 {path} 新，這次不讀 {path}");
                kept = true;
                return null;
            }
            if (d != null)
            {
                Normalize(d);
                return d;
            }
            if (badError == null) return null; // 沒有這個檔
            if (badText == null)
            {
                // 讀檔本身失敗（不是內容讀不懂）：改不了名，留著原檔
                Err($"讀不了 {path}（{badError.Message}）");
                kept = true;
                return null;
            }
            var broken = $"{Stem(path)}.broken-{Stamp()}.json";
            Err($"讀不懂 {path}（{badError.Message}），改名為 {broken} 保留，另開新的");
            bool saved = false;
            try
            {
                // 用位元組搬：原檔有不合法的 UTF-8 時，讀成文字再寫回去會把那些位元組換掉
                var bytes = _files.ReadBytes(path);
                if (bytes != null)
                {
                    _files.WriteBytes(broken, bytes);
                    saved = true;
                    if (!_files.Delete(path)) Warn($"刪不掉 {path}（{broken} 已經留了一份）");
                }
                else saved = true; // 讀的時候還在、現在不見了：沒有東西要留，照常另開新的
            }
            catch (Exception e2) { Err($"改名失敗：{e2.Message}"); }
            // 另存了一份（之後刪原檔失敗也沒關係，壞檔已經留著）才另開新的；沒存成的話原檔是唯一的一份
            kept = !saved;
            return null;
        }

        /// <summary>
        /// 讀 path 並解析。寫檔一律是「先寫 path.tmp → 再寫 path → 刪 .tmp」（<see cref="Write{T}"/>），所以兩個同時存在時 .tmp 不會比正式檔舊：
        /// - .tmp 讀得懂（寫正式檔寫到一半當掉，或寫完正式檔、刪 .tmp 之前當掉，或寫正式檔失敗）：用 .tmp 的內容，寫回 path、刪 .tmp
        ///   （<see cref="RecoverTmp{T}"/>，寫回失敗時 .tmp 留著，下次再試）。
        ///   正式檔就算也讀得懂也一樣用 .tmp：寫正式檔失敗時正式檔是舊的，用它會丟掉最後一次的改動。
        /// - .tmp 讀不懂（寫 .tmp 寫到一半，那時正式檔沒動）：刪掉，照常讀正式檔。
        /// - 讀 .tmp 本身失敗（例如被別的程式占著）：不知道裡面是什麼，.tmp 原樣留著，照常讀正式檔，tmpError 是讀 .tmp 的錯誤。
        ///   這時 .tmp 可能比正式檔新，用正式檔的內容綁定、搬檔或複製都可能丟掉 .tmp 裡的改動，由呼叫端決定（log 也由呼叫端寫）：
        ///   待辦檔（<see cref="TryRead"/>、<see cref="Move"/>、<see cref="CopySlot"/>）這次不做；設定檔照常用正式檔（見 <see cref="LoadSettings"/>）。
        /// - 正式檔讀不懂：回傳 null，badText／badError 是它的內容與錯誤（呼叫端決定怎麼留著）；沒有檔案時兩個都是 null。
        ///   讀檔本身失敗時 badError 有、badText 是 null。
        /// text：用到的內容（搬檔時照原樣寫到新的地方）。
        /// </summary>
        T Load<T>(string path, out string text, out string badText, out Exception badError, out Exception tmpError) where T : class
        {
            text = null;
            badText = null;
            badError = null;
            RecoverTmp<T>(path, out var fromTmp, out var tmpText, out tmpError);
            if (fromTmp != null)
            {
                text = tmpText;
                return fromTmp;
            }
            string main;
            try { main = _files.Read(path); }
            catch (Exception e)
            {
                badError = e;
                return null;
            }
            if (main == null) return null;
            try
            {
                var v = Parse<T>(main);
                text = main;
                return v;
            }
            catch (Exception e)
            {
                badText = main;
                badError = e;
                return null;
            }
        }

        static T Parse<T>(string text) where T : class
        {
            var v = JsonConvert.DeserializeObject<T>(text, Json);
            if (v == null) throw new JsonException("內容是 null");
            return v;
        }

        /// <summary>path.tmp 的復原結果（<see cref="RecoverTmp{T}"/>）。</summary>
        enum TmpState
        {
            /// <summary>沒有 .tmp（上次寫完了）。</summary>
            None,
            /// <summary>.tmp 讀得懂，內容寫回了正式檔、.tmp 刪了。</summary>
            Recovered,
            /// <summary>.tmp 讀得懂，但寫回正式檔失敗：.tmp 原樣留著（現在只有它是完整的）。</summary>
            Kept,
            /// <summary>.tmp 讀不懂（寫 .tmp 寫到一半，那時正式檔沒動）：刪掉了。</summary>
            Dropped,
            /// <summary>讀 .tmp 本身失敗（例如被別的程式占著）：不知道裡面是什麼，原樣留著。</summary>
            ReadFailed,
        }

        /// <summary>
        /// 上次寫到一半留下的 path.tmp：讀得懂就把它的內容寫回 path、刪掉 .tmp（value、text 是它的內容；寫回失敗時 .tmp 留著，value 照樣給），
        /// 讀不懂就刪掉。<see cref="Load{T}"/> 與 <see cref="Write{T}"/> 共用：寫檔前也要先做，
        /// 不然上次正式檔寫到一半（.tmp 是唯一的好檔）時，這次寫 .tmp 又寫到一半，兩份都沒了。
        /// 讀 .tmp 本身失敗時不寫 log（Load 的呼叫端與 Write 各自決定怎麼做、寫自己的說明），錯誤放 readError。
        /// </summary>
        TmpState RecoverTmp<T>(string path, out T value, out string text, out Exception readError) where T : class
        {
            value = null;
            text = null;
            readError = null;
            var tmp = path + TmpSuffix;
            string tmpText;
            try { tmpText = _files.Read(tmp); }
            catch (Exception e)
            {
                readError = e;
                return TmpState.ReadFailed;
            }
            if (tmpText == null) return TmpState.None;
            T v;
            try { v = Parse<T>(tmpText); }
            catch (Exception e)
            {
                Warn($"{tmp} 讀不懂（{e.Message}），是寫到一半的暫存檔，刪掉");
                DropTmp(tmp);
                return TmpState.Dropped;
            }
            value = v;
            text = tmpText;
            Warn($"{tmp} 還在（上次寫到一半）：用它的內容寫回 {path}");
            try { _files.Write(path, tmpText); }
            catch (Exception e)
            {
                Err($"寫回 {path} 失敗（{tmp} 留著，下次再試）：{e.Message}");
                return TmpState.Kept;
            }
            DropTmp(tmp); // 正式檔已經是 .tmp 的內容：刪不掉也只是兩份一樣
            return TmpState.Recovered;
        }

        /// <summary>正式檔在、讀得懂（內容是 T）。讀不了、讀不懂或不在都是 false。</summary>
        bool MainReadable<T>(string path) where T : class
        {
            try
            {
                var text = _files.Read(path);
                if (text == null) return false;
                Parse<T>(text);
                return true;
            }
            catch (Exception) { return false; }
        }

        void DropTmp(string tmp)
        {
            try { _files.Delete(tmp); }
            catch (Exception e) { Warn($"刪除 {tmp} 失敗：{e.Message}"); }
        }

        // log 一律經過 LogPaths.Hide：例外訊息含完整路徑（使用者名稱），玩家會把 log 貼到公開的留言；我們自己組的相對路徑換了也不變
        void Info(string s) => _log.Msg(LogPaths.Hide(s));
        void Warn(string s) => _log.Warning(LogPaths.Hide(s));
        void Err(string s) => _log.Error(LogPaths.Hide(s));

        /// <summary>
        /// 搬一個待辦檔（封存、從封存區搬回；ModHelper 沒有改名）：來源照 <see cref="Load{T}"/> 讀（含 .tmp 的復原），
        /// 確認讀得懂才搬；寫新的檔（經過 .tmp）、成功了才刪舊的，新的寫不進去就留著舊的。刪不掉舊的只寫 log（兩份都在）。
        /// 來源上次沒寫完的 .tmp 讀不了時不搬：它可能比來源新，照來源搬的話，留在原處的 .tmp 之後再也不會被讀到。
        /// 回傳有沒有搬成；broken＝沒搬是因為來源的內容讀不懂（下次也一樣），讀不了、寫不進去這類下次可能就好的是 false。
        /// </summary>
        bool Move(string from, string to, out bool broken)
        {
            broken = false;
            var d = Load<SlotData>(from, out var text, out var badText, out var bad, out var tmpError);
            if (tmpError != null)
            {
                Warn($"讀不了 {from}{TmpSuffix}（{tmpError.Message}），它可能比 {from} 新，不搬");
                return false;
            }
            if (d == null)
            {
                if (bad != null)
                {
                    broken = badText != null;
                    Warn(broken ? $"{from} 讀不懂（{bad.Message}），不搬" : $"讀不了 {from}（{bad.Message}），不搬");
                }
                return false;
            }
            if (!Write<SlotData>(to, text)) return false;
            bool fromGone = true;
            try
            {
                if (!_files.Delete(from)) Warn($"搬到 {to} 之後刪不掉 {from}（不在了）");
            }
            catch (Exception e)
            {
                fromGone = false;
                Warn($"搬到 {to} 之後刪不掉 {from}（兩份都在{TmpNote(from)}）：{e.Message}");
            }
            // 來源的 .tmp 也刪掉：走到這裡時它不是不在，就是內容等於剛搬走的那份（Load 用了它、寫回正式檔又失敗；
            // 讀不了時前面已經不搬，讀不懂時 RecoverTmp 已經刪了）。留在原處的話，之後會被當成那一槽的檔讀回來、
            // 再封存一份重複的，或剛好讀不了時讓那一槽不綁定。
            // 來源刪不掉時兩個都留著：.tmp 可能比來源新（正式檔唯讀，寫回與刪除都失敗），只刪 .tmp 的話，
            // 之後讀那一槽只剩舊的正式檔，換回那一場時看不到 .tmp 裡多的項目（新的那份只在封存區）
            if (fromGone) DropTmp(from + TmpSuffix);
            return true;
        }

        /// <summary>
        /// 搬檔時來源刪不掉的警告裡，來源的 .tmp 那一段（2026-12-12 第三次 GPT 發布審查 #2）：.tmp 在才寫「也留著」，
        /// 上次正常存完（沒有 .tmp）時不寫。查不了在不在時退回「有的話也留著」：只是 log，不能讓搬檔失敗。
        /// </summary>
        string TmpNote(string from)
        {
            var tmp = from + TmpSuffix;
            try { return _files.Exists(tmp) ? $"，{tmp} 也留著" : ""; }
            catch (Exception) { return $"，有 {tmp} 的話也留著"; }
        }

        /// <summary>
        /// 把 path（第 slot 槽、別場遊戲 runId 的待辦）搬到 archive/。回傳有沒有封存成：失敗時 path 留著，
        /// 呼叫端（<see cref="Open"/>）這次不綁定，免得新的一場蓋掉它。
        /// </summary>
        bool Archive(string path, int slot, string runId)
        {
            try
            {
                var dest = ArchiveFile(slot, runId);
                if (_files.Exists(dest)) dest = $"{Stem(dest)}_{Stamp()}.json";
                if (Move(path, dest, out _))
                {
                    Info($"第 {slot} 槽開了新遊戲：舊的待辦封存到 {dest}");
                    return true;
                }
                Err($"封存 {path} 失敗（{path} 留著）");
            }
            catch (Exception e) { Err($"封存 {path} 失敗：{e.Message}"); }
            return false;
        }

        /// <summary>
        /// 玩家在遊戲裡刪了第 slot 槽的存檔：那一槽的待辦檔直接刪掉，不封存（2026-10-04 使用者決定：乾淨一點；
        /// 之後還原那個存檔的備份，待辦也回不來）。archive/ 裡的不動。回傳有沒有刪。
        /// </summary>
        public bool DeleteSlot(int slot)
        {
            var path = SlotFile(slot);
            try
            {
                DropTmp(path + TmpSuffix);
                return _files.Delete(path);
            }
            catch (Exception e)
            {
                Err($"刪除 {path} 失敗：{e.Message}");
                return false;
            }
        }

        /// <summary>寫第 d.Slot 槽的待辦，回傳寫成了沒有（存檔點「跟著遊戲存檔」寫失敗時留著改動，下次再寫）。</summary>
        public bool Save(SlotData d)
        {
            if (d.Version < SlotData.CurrentVersion) d.Version = SlotData.CurrentVersion; // 舊版的檔案用新版存過，格式就是新的
            return Write<SlotData>(SlotFile(d.Slot), JsonConvert.SerializeObject(d, Json));
        }

        public Settings LoadSettings()
        {
            var s = Load<Settings>(SettingsFile, out _, out _, out var bad, out var tmpError);
            // 設定檔照常用正式檔（只是畫面位置與設定，不是待辦；不為這個擋住整個 mod）。.tmp 還讀不了時 Write 不寫，不會蓋掉它；
            // 解鎖後第一次存設定時，Write 先把 .tmp 寫回、再寫記憶體裡的這一份（正式檔的內容加這次的改動），
            // .tmp 裡那一次的設定改動就丟了（要上次存設定時正式檔沒寫成、這次啟動時 .tmp 又剛好被占著）。
            // 正式檔又讀不懂或不在時用預設值，之後寫設定會把整份蓋成預設值加新的改動
            if (tmpError != null) Warn($"讀不了 {SettingsFile}{TmpSuffix}（{tmpError.Message}），照常讀 {SettingsFile}");
            if (s == null)
            {
                if (bad != null) Warn($"讀不懂 {SettingsFile}（{bad.Message}），用預設值");
                s = new Settings();
            }
            s.CollapsedSections = s.CollapsedSections ?? new List<string>();
            return s;
        }

        public bool SaveSettings(Settings s) => Write<Settings>(SettingsFile, JsonConvert.SerializeObject(s, Json));

        /// <summary>
        /// 寫檔：先寫 path.tmp、再寫 path、最後刪 .tmp。ModHelper 沒有改名，做不到 Demo 的「寫暫存檔再改名蓋過去」；
        /// 這樣寫，寫正式檔失敗或寫到一半當掉時 .tmp 是完整的新內容，下次讀的時候用它復原（<see cref="Load{T}"/>）。回傳有沒有寫成
        /// （正式檔寫成就算，最後刪不掉 .tmp 只寫警告：留下的 .tmp 和正式檔一樣）。
        /// 寫 .tmp 本身就失敗時把半截的 .tmp 刪掉（正式檔沒動）；寫正式檔失敗時 .tmp 留著給下次復原。
        /// 一開始先照 Load 的規則處理上次留下的 .tmp（<see cref="RecoverTmp{T}"/>；T 是檔案內容的型別，判斷 .tmp 讀不讀得懂）：
        /// 上次正式檔寫到一半時 .tmp 是唯一完整的一份，直接寫新的 .tmp 又寫到一半的話兩份都沒了。
        /// 寫回正式檔失敗時：正式檔完好（讀得懂、只是寫不進去）就照常寫新的 .tmp、再試正式檔（新的內容包含舊 .tmp 的改動）；
        /// 正式檔讀不懂、讀不了或不在（.tmp 是唯一完整的一份），或讀 .tmp 本身失敗時，這次不寫新的、回傳 false、.tmp 原樣留著
        /// （呼叫端照寫失敗的規則留著改動，下次再寫）。這樣 .tmp 也一直不會比正式檔舊，Load 優先用 .tmp 的前提照樣成立。
        /// </summary>
        bool Write<T>(string path, string json) where T : class
        {
            var tmp = path + TmpSuffix;
            switch (RecoverTmp<T>(path, out _, out _, out var tmpError))
            {
                case TmpState.Kept:
                    // 寫回正式檔失敗：正式檔完好（讀得懂、只是寫不進去，例如唯讀或被占著）就照常寫新的 .tmp、再試正式檔。
                    // 新的內容是記憶體裡的這一份，包含舊 .tmp 的改動（打開時就是從 .tmp 讀的），不會丟；新的 .tmp 寫到一半也還有完好的正式檔。
                    // 不這樣的話正式檔一直寫不進去時每次都不寫，之後的改動只在記憶體，「馬上存」關遊戲就丟了（2.2.1 每次都寫新的 .tmp）。
                    // 正式檔讀不懂、讀不了或不在時，.tmp 是唯一完整的一份，這次不寫、.tmp 留著
                    if (MainReadable<T>(path)) break;
                    Err($"寫入 {path} 先不寫：上次沒寫完的 {tmp} 還沒寫回 {path}、{path} 也不完整，這次不蓋掉 .tmp（改動留著，下次再寫）");
                    return false;
                case TmpState.ReadFailed:
                    Err($"寫入 {path} 先不寫：讀不了上次沒寫完的 {tmp}（{tmpError.Message}），它可能是唯一完整的一份，這次不蓋掉它（改動留著，下次再寫）");
                    return false;
            }
            bool tmpDone = false;
            try
            {
                _files.Write(tmp, json);
                tmpDone = true;
                _files.Write(path, json);
            }
            catch (Exception e)
            {
                Err($"寫入 {path} 失敗：{e.Message}");
                if (!tmpDone) DropTmp(tmp);
                return false;
            }
            // 兩份都寫成了：刪不掉 .tmp 只寫警告、照樣算寫成。留下的 .tmp 和正式檔一樣，下次讀到也只是寫回同樣的內容；
            // 算成失敗的話，搬檔（Move）會以為沒搬成，從封存區搬回時就不綁定
            DropTmp(tmp);
            return true;
        }
    }
}
