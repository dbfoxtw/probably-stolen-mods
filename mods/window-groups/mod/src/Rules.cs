using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenWindowGroups
{
    /// <summary>
    /// 不碰 Unity 的規則：群組數量、預設按鍵、遊戲也用的鍵、操作提示要不要讓開、叫出時關哪些、讀檔後丟哪些編號、多選與拖物品時能不能動作；
    /// 2.3.0 起群組清單的按鍵、名字的整理、清單的列與位置；2.6.0 起按鍵名稱能不能交給 Enum.TryParse；
    /// 2.6.1 起群組檔讀寫失敗的訊息去掉玩家的路徑、讀檔後待整理的失效編號（PendingPrune）、叫出後超過 25 個時先關哪些。離線測試（mod\verify）直接測。
    /// </summary>
    static class Rules
    {
        /// <summary>
        /// 20 組（原本 12 組）：1～9 有預設按鍵，10～20 預設沒有，使用者自己設。
        /// 說明只寫實機測了 F1～F11（F12 是 Steam 的截圖鍵），其他組在說明裡寫沒測過、請玩家自行測試。
        /// </summary>
        internal const int GroupCount = 20;

        /// <summary>設定的名稱（ModConfig 的 key，沿用 Demo 的 MelonPreferences 項目名）：Group3Recall、Group3Save。</summary>
        internal static string EntryName(int group, bool save) => $"Group{group}{(save ? "Save" : "Recall")}";

        /// <summary>
        /// 預設按鍵：群組 1～9 是 Ctrl＋同一個數字，儲存多一個 Shift。10 以後空白（不使用）：
        /// 原本群組 10 是 Ctrl+0／Ctrl+Shift+0，但 Ctrl+Shift+0 在使用者的電腦上根本沒進到遊戲（2026-10-16 第二次實機測試，
        /// 推測被別的程式的全域熱鍵攔走），使用者決定拿掉，10 以後都要自己設。
        /// </summary>
        internal static string DefaultKey(int group, bool save)
        {
            if (group < 1 || group > 9) return "";
            return (save ? "Ctrl+Shift+" : "Ctrl+") + group.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>全部 40 個設定，照設定檔的順序（群組 1 叫出、群組 1 儲存、群組 2 叫出…）；同一個鍵重複時前面的有效。</summary>
        internal static IEnumerable<(string entry, int group, bool save)> AllEntries()
        {
            for (int g = 1; g <= GroupCount; g++)
            {
                yield return (EntryName(g, false), g, false);
                yield return (EntryName(g, true), g, true);
            }
        }

        /// <summary>遊戲操作提示的按鍵綁定 id（KeyBindHelper.CONTROL_HINTS）：群組的鍵和它同一個主要的鍵時 mod 會擋。</summary>
        internal const string ControlHintsId = "control_hints";
        /// <summary>遊戲工具箱 1～9 的按鍵綁定 id 開頭（toolbox_slot_1～9）：群組的鍵成立時 mod 整個擋掉工具箱快捷鍵。</summary>
        internal const string ToolboxSlotPrefix = "toolbox_slot_";

        /// <summary>
        /// 這一幀成立的群組按鍵要不要讓遊戲的操作提示讓開：主要的鍵（KeyCode 名稱）等於操作提示目前綁的鍵。
        /// 正式版的操作提示改成按鍵綁定（預設 O，Demo 時的 0 不再觸發），玩家可以改鍵，所以照目前綁的鍵比，不寫死。
        /// controlHintsKey 是 KeyBindHelper.Get("control_hints") 的名稱；None（玩家沒綁）或空的時沒有要讓的。
        /// </summary>
        internal static bool BlocksControlHints(string mainKey, string controlHintsKey) =>
            !string.IsNullOrEmpty(mainKey) && !string.IsNullOrEmpty(controlHintsKey) && controlHintsKey != "None" &&
            string.Equals(mainKey, controlHintsKey, System.StringComparison.Ordinal);

        /// <summary>遊戲按鍵綁定的 id → 給 log 看的用途（KeyBindHelper 的預設清單）。不在這裡的 id 照 id 寫。</summary>
        static readonly Dictionary<string, string> BindingUse = new Dictionary<string, string>
        {
            ["rotate_cw"] = "旋轉物品",
            ["rotate_ccw"] = "反方向旋轉物品",
            ["flip_item"] = "翻轉物品",
            ["reset_orientation"] = "把物品轉回原本的方向",
            ["trash_item"] = "把滑鼠指著的物品丟進垃圾桶",
            ["sort_menu"] = "打開排序選單",
            ["quick_move_inventory"] = "快速轉移物品（搭滑鼠）",
            ["quick_move_showcase"] = "快速轉移物品（搭滑鼠）",
            ["quick_move_storage"] = "快速轉移物品（搭滑鼠）",
            ["pin_mode"] = "進入圖釘模式",
            ["open_options"] = "打開選項",
            ["advance_dialogue"] = "推進對話",
        };

        /// <summary>
        /// 遊戲自己不看修飾鍵就讀的鍵 → 遊戲拿它做什麼。玩家把群組設成這些鍵時
        /// 警告：按下時遊戲的功能也會動作。來源有兩種：
        /// - 遊戲的按鍵綁定（gameBindings：KeyBindHelper.Bindings 每個 id 與目前綁的 KeyCode 名稱，玩家可以改）。
        ///   工具箱（toolbox_slot_*）與操作提示（control_hints）mod 會擋，不算。
        /// - 遊戲寫死的：Escape（遊戲保留、不能綁）、T（切換滑鼠平滑）、小鍵盤數字（PhoneUIManager 的電話撥號）。
        /// 只在 log 警告，照用（照一鍵關窗 Demo 時對 Delete、Esc 的做法）。純函式：遊戲的綁定由呼叫的人傳進來，離線測試直接測。
        /// </summary>
        internal static string GameKeyUse(string keyCode, IEnumerable<(string id, string key)> gameBindings)
        {
            if (string.IsNullOrEmpty(keyCode)) return null;
            var uses = new List<string>();
            switch (keyCode)
            {
                case "Escape": uses.Add("遊戲用它關視窗、打開暫停選單"); break;
                case "T": uses.Add("遊戲用它切換滑鼠平滑"); break;
            }
            if (keyCode.Length == 7 && keyCode.StartsWith("Keypad", System.StringComparison.Ordinal) && char.IsDigit(keyCode[6]))
                uses.Add("遊戲用小鍵盤的數字撥電話");
            if (gameBindings != null)
                foreach (var (id, key) in gameBindings)
                {
                    if (string.IsNullOrEmpty(id) || id == ControlHintsId || id.StartsWith(ToolboxSlotPrefix, System.StringComparison.Ordinal)) continue;
                    if (!string.Equals(key, keyCode, System.StringComparison.Ordinal)) continue;
                    var what = BindingUse.TryGetValue(id, out var u) ? u : $"按鍵綁定 {id} 的功能";
                    uses.Add($"遊戲用它{what}（選項的按鍵綁定 {id}）");
                }
            return uses.Count == 0 ? null : string.Join("；", uses);
        }

        /// <summary>
        /// 叫出群組時要不要關掉一個開著的箱子／機器視窗：不在這組、也沒被一鍵關窗鎖住的才關。
        /// ownerId 是視窗所屬物品的 uniqueId 欄位（0＝還沒發編號，不可能在群組裡，也不可能鎖過）。
        /// </summary>
        internal static bool ShouldCloseOnRecall(int ownerId, ISet<int> groupIds, ISet<int> locked) =>
            !(ownerId != 0 && groupIds.Contains(ownerId)) && !(ownerId != 0 && locked.Contains(ownerId));

        /// <summary>
        /// 按鍵名稱能不能交給 Enum.TryParse 去查 KeyCode（Settings.Resolve 的第一步；不碰 Unity，離線測試直接測）。不收的：
        /// - 空字串。
        /// - 數字或「-」開頭：Enum.TryParse 會把「12345」「-1」這種沒定義的數值也收下。
        /// - 含逗號：Enum.TryParse 把「A,B」當成旗標的組合（97|98＝99＝KeyCode.C），Enum.IsDefined 也成立，
        ///   玩家寫 A,B 會默默變成 C 鍵（照一鍵收水 2.7.0 的修法）。
        /// 不收的由 Hotkey.Parse 當成寫錯的鍵，Keymap 不使用、log 警告。
        /// 「+」開頭（Enum.TryParse 也會當數字）不用另外擋：Hotkey.Parse 用「+」切開，這種名稱到不了這裡。
        /// </summary>
        internal static bool IsParsableKeyName(string name) =>
            !string.IsNullOrEmpty(name) && !char.IsDigit(name[0]) && name[0] != '-' && name.IndexOf(',') < 0;

        /// <summary>
        /// 讀檔後要丟掉的編號（照一鍵關窗 2026-10-13 審查發現的）：遊戲的物品編號計數器（PlayerStore.currentUniqueId，
        /// 先加 1 再回傳，所以發過的編號都 ≤ 它）只在睡覺存檔時寫進存檔。今天才發的編號存進群組後沒睡覺就讀檔，
        /// 計數器退回去，之後那個編號會發給別的物品，叫出時就會打開不相干的箱子。固定設施是負數編號，不受影響。
        /// </summary>
        internal static bool IsStale(int id, int currentUniqueId) => id > currentUniqueId;

        /// <summary>這一份群組是哪一場遊戲（槽位|runID）：讀不了只警告一次、讀檔後待整理都照它分。</summary>
        internal static string RunKey(int slot, string runId) => $"{slot}|{runId}";

        // ---------------- 群組檔讀寫失敗的訊息（2.6.1 起） ----------------

        /// <summary>例外訊息裡存檔資料夾換成的代稱（HidePaths）。</summary>
        internal const string SaveFolderAlias = "<存檔資料夾>";

        /// <summary>例外訊息裡使用者資料夾（X:\Users\名稱）換成的代稱（HidePaths）。</summary>
        internal const string UserFolderAlias = "<使用者資料夾>";

        /// <summary>
        /// X:\Users\名稱、X:/Users/名稱（不分大小寫）。名稱到下一個斜線、引號或換行為止（路徑停在使用者資料夾本身時，
        /// 例外訊息通常用引號把路徑括起來）。不用 RegexOptions.Compiled：那會在執行時產生程式碼，只在讀寫失敗時用，不在意速度。
        /// 已知的限制（照視窗分頁 2.8.1，只影響存檔資料夾以外的路徑；群組檔的路徑都在存檔資料夾底下，HidePaths 先換掉了）：
        /// 名稱裡有 ' 時只換到 ' 前面（C:\Users\O'Brien → 代稱'Brien）；同一行第一個路徑停在使用者資料夾本身、後面沒有斜線時，
        /// 名稱一路吃到下一個斜線，第二個路徑的名稱會露出來。之後拿到別處用要知道。
        /// </summary>
        static readonly Regex UserFolder = new Regex(@"[A-Za-z]:[\\/]+Users[\\/]+[^\\/'""\r\n]+",
                                                     RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>
        /// 群組檔讀寫失敗的例外訊息去掉玩家的路徑（2.6.1 起，GPT 整個審查 #6，照視窗分頁 2.8.1）：Mono 的 IO 例外訊息含完整路徑
        /// （「Sharing violation on path C:\Users\名稱\AppData\LocalLow\…\slot_132.json」），玩家回報問題時會貼 Player.log，
        /// 遊戲自己不寫使用者路徑。saveRoot 是存檔資料夾（Application.persistentDataPath，由碰 Unity 的呼叫端給；null 或空的就只換使用者資料夾）：
        /// Unity 給的是正斜線、例外訊息是反斜線（Path.Combine 接出來的還可能混著），所以每個分隔符兩種都認，也不分大小寫（Windows 的路徑不分）。
        /// 先換存檔資料夾（比較具體，換完剩下的是 ModData\… 這種看得出是哪個檔的相對路徑），再用正規式把其他路徑裡的使用者資料夾換掉。
        /// 不用 System.Environment 找使用者資料夾：官方掃描可能把它算成要宣告的權限或可疑的呼叫。
        /// null 或空的訊息回傳「沒有訊息」（警告裡還看得出有這回事）。
        /// </summary>
        internal static string HidePaths(string message, string saveRoot)
        {
            if (string.IsNullOrEmpty(message)) return "沒有訊息";
            var s = message;
            var parts = (saveRoot ?? "").Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length > 0)
            {
                var lead = saveRoot.StartsWith("\\", StringComparison.Ordinal) || saveRoot.StartsWith("/", StringComparison.Ordinal) ? @"[\\/]+" : "";
                // 結尾要接斜線、引號或訊息結束：不然「…\Probably Stolen Demo\x」會被換成「代稱 Demo\x」，看起來像別的資料夾
                var pattern = lead + string.Join(@"[\\/]+", parts.Select(Regex.Escape)) + @"(?=[\\/'""]|$)";
                // 代稱裡沒有 $，不用另外跳脫取代字串
                s = Regex.Replace(s, pattern, SaveFolderAlias, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            }
            return UserFolder.Replace(s, UserFolderAlias);
        }

        // ---------------- 叫出後超過遊戲的視窗上限（2.6.1 起） ----------------

        /// <summary>
        /// 叫出後可移動的視窗超過遊戲的上限（WindowsHandler._maxVisibleFloatingWindows，25）時，mod 先關哪些。
        /// 遊戲每幀數 visibleWindows 裡 canMove 的有幾個（不看開沒開），超過就關清單裡第一個 canMove 的（CloseFirstClosableWindows）；
        /// visibleWindows 是打開的先後順序，ToFront 不會移動開著的視窗在裡面的位置，
        /// 所以剛叫出、原本就開著的組員可能被遊戲關掉。這裡照同一個順序（最早打開的先），挑不在這組的關到不超過為止：
        /// windows 照 visibleWindows 的順序，每個視窗：movable＝canMove（算進數量）、open＝開著、member＝這次叫出後開著的組員、
        /// locked＝一鍵關窗鎖住（一鍵關窗攔了 CloseFirstClosableWindows、跳過鎖住的，這裡也不關）。
        /// 候選是可移動、開著、不是組員、沒鎖住的；候選不夠時能關的都關，剩下的交給遊戲（會關這組裡最早打開的那個）。
        /// 回傳要關的索引（由小到大）；沒超過（等於上限也算沒超過）回傳空的。
        /// 離線測試用：這是「每個都關得掉」的模擬（CloseUntilWithin 的關一律成功、數量每關一個減一），實際關的路在 Groups.CloseOverflow。
        /// </summary>
        internal static List<int> OverflowToClose(IReadOnlyList<(bool movable, bool open, bool member, bool locked)> windows, int max)
        {
            if (windows == null) return new List<int>();
            int count = windows.Count(w => w.movable);
            return CloseUntilWithin(windows, max, _ => { count--; return true; }, () => count);
        }

        /// <summary>
        /// 照 windows 的順序（visibleWindows，最早打開的先）一個一個試關候選，直到可移動的不超過 max（2.6.1 起，GPT 發布審查 #2）。
        /// 不先算好「關幾個就夠」：遊戲的 WindowsHandler.CloseWindow 先呼叫視窗的關窗回呼、再 Hide，回呼丟例外就不會藏起來
        /// （例如卡帶機的回呼會存音量設定，寫檔出錯時會丟），先算好的話第一個關不掉就少關一個；清單裡有組員排在那個關不掉的視窗前面時，下一幀遊戲照樣關掉那個組員。
        /// 所以每走到一個視窗先問 countMovable()（現在實際可移動的有幾個），不超過就停；候選（可移動、開著、不是組員、沒鎖住）
        /// 就 tryClose(i)：回傳 true＝真的關掉了，記進回傳的清單；false＝關不掉，接著試下一個。不是候選的跳過，不呼叫 tryClose。
        /// 候選都試過還是超過時就停，剩下的交給遊戲。tryClose 自己要接住例外（這裡不接）。回傳實際關掉的索引（由小到大）。
        /// </summary>
        internal static List<int> CloseUntilWithin(IReadOnlyList<(bool movable, bool open, bool member, bool locked)> windows, int max,
                                                   Func<int, bool> tryClose, Func<int> countMovable)
        {
            var closed = new List<int>();
            if (windows == null || tryClose == null || countMovable == null) return closed;
            for (int i = 0; i < windows.Count; i++)
            {
                if (countMovable() <= max) break;
                var w = windows[i];
                if (!w.movable || !w.open || w.member || w.locked) continue;
                if (tryClose(i)) closed.Add(i);
            }
            return closed;
        }

        // ---------------- 多選與拖物品時能不能動作 ----------------

        /// <summary>
        /// 多選與拖物品時這次按鍵要不要擋（GameWindows.CanAct 的其中一段）；回傳原因，不擋回傳 null。輸入：
        /// hasSelection＝ItemMultiSelectHandler.HasSelection（不是 Idle）、groupDragging＝IsGroupDragging、
        /// mouseHeld＝多選的鍵（滑鼠左鍵）按著、draggingItem＝ItemMouseDragHandler.IsDraggingItem、save＝這次是儲存（不是叫出）。
        /// - 拉框、準備拉框、準備拖一組（有選取、不是拖一組、滑鼠按著）：都擋。這時放開滑鼠的結果還沒定（選哪些、拖不拖），
        ///   叫出把視窗換掉的話框選的範圍、按著的物品會跟著不見。
        /// - 選好、放開（Selected，滑鼠沒按著）：照常（Workshop 留言：選好以後要叫出另一組視窗把東西拖過去；
        ///   遊戲的儲物協調器也不管選取）。被選的物品所在的視窗被關掉時，選取照遊戲留著，不處理。
        /// - 拖一組、拖單一物品：只放行叫出（拖到另一組視窗裡放下；包括再按一次關掉這組），儲存擋掉——
        ///   遊戲拖著時把被拖箱子的視窗藏起來，這時存會漏掉它。
        /// 先看拉框與準備拖：拖一組的那一幀滑鼠一定按著，但 groupDragging 已經是 true，不會被當成準備拖。
        /// </summary>
        internal static string DragBlockReason(bool hasSelection, bool groupDragging, bool mouseHeld, bool draggingItem, bool save) =>
            DragBlockReason(hasSelection, groupDragging, mouseHeld, draggingItem, save ? KeyAction.Save : KeyAction.Recall);

        /// <summary>
        /// 同上，多一種「打開群組清單」：拉框、準備拖時和叫出一樣不動作；拖著單一物品或一組物品時也不開——
        /// 點清單的按鈕要先放開滑鼠，東西就被放掉了。選好、放開時照常開。
        /// </summary>
        internal static string DragBlockReason(bool hasSelection, bool groupDragging, bool mouseHeld, bool draggingItem, KeyAction action)
        {
            if (hasSelection && !groupDragging && mouseHeld) return "框選中或準備拖一組物品";
            if (groupDragging || draggingItem)
            {
                if (action == KeyAction.Save) return "拖著物品時不儲存（拖到一半存會漏掉被拖的箱子）";
                if (action == KeyAction.List) return "拖著物品時不開群組清單（點清單時東西會被放掉）";
            }
            return null;
        }

        // ---------------- 再按一次 ----------------

        /// <summary>
        /// 設定「再按一次」的選項。ModConfig 的下拉選單照字面顯示選項、存的也是這個字串（不能跟著語言換，換了存的值會對不上而回到預設），
        /// 所以選項用英文，設定的說明欄寫中文對照（Strings.RepeatTip）。順序就是下拉選單的順序；字串存進設定檔，不要改。
        /// </summary>
        internal const string RepeatRearrange = "Rearrange", RepeatCloseIfAllOpen = "Close if all open", RepeatCloseIfUnmoved = "Close if unmoved";
        internal static readonly string[] RepeatChoices = { RepeatRearrange, RepeatCloseIfAllOpen, RepeatCloseIfUnmoved };
        /// <summary>預設「全開就關」。</summary>
        internal const string RepeatDefault = RepeatCloseIfAllOpen;

        /// <summary>設定的值 → 選項。不認得的（遊戲的 ModConfig 本來就會把不在清單裡的值換回預設，這裡再保險一次）當成預設。</summary>
        internal static RepeatMode ParseRepeat(string value) => value switch
        {
            RepeatRearrange => RepeatMode.Rearrange,
            RepeatCloseIfUnmoved => RepeatMode.CloseIfUnmoved,
            _ => RepeatMode.CloseIfAllOpen,
        };

        /// <summary>
        /// 「沒動才關」的容差（視窗的 anchoredPosition 單位，和遊戲記位置的座標一樣）：兩個方向都差不到這麼多就算沒動過。
        /// 點標題列時手抖拖動一點點不要算成動過；遊戲的視窗是像素圖，1 單位在畫面上是好幾個像素，4 單位已經看得出來是挪過。
        /// </summary>
        internal const float UnmovedTolerance = 4f;

        /// <summary>
        /// 同一組再按一次時要不要關掉這組。只看找得到、打得開的視窗（found：編號 → 現在的位置，沒開著的是 null）；
        /// 一個都沒有時不會走到這裡（只提示）。
        /// - 重新排好：永遠不關（叫出）。
        /// - 全開就關：全部開著就關，不管位置、不管旁邊多開了什麼。
        /// - 沒動才關：全部開著，而且每個都在上次叫出這組後實際擺到的位置（recorded；沒有紀錄或少了誰都算動過）的容差以內才關。
        /// </summary>
        internal static bool ShouldCloseOnRepeat(RepeatMode mode, IReadOnlyList<(int id, (float x, float y)? pos)> found,
                                                 IReadOnlyDictionary<int, (float x, float y)> recorded)
        {
            if (mode == RepeatMode.Rearrange || found == null || found.Count == 0) return false;
            foreach (var f in found)
                if (f.pos == null) return false; // 少了任何一個：照常叫出
            if (mode == RepeatMode.CloseIfAllOpen) return true;
            if (recorded == null) return false; // 這次遊戲還沒叫出過、也還沒存過這組（或讀檔後）：當作動過
            foreach (var f in found)
            {
                if (!recorded.TryGetValue(f.id, out var r)) return false;
                var p = f.pos.Value;
                if (Math.Abs(p.x - r.x) > UnmovedTolerance || Math.Abs(p.y - r.y) > UnmovedTolerance) return false;
            }
            return true;
        }

        /// <summary>
        /// 再按一次關掉這組時，這個視窗關不關：設定「也關鎖住的」開著（預設）時全部關；關著時一鍵關窗鎖住的留著。
        /// locked 是一鍵關窗現在有作用的鎖（沒在跑、「顯示鎖頭」關著時是空的）。
        /// </summary>
        internal static bool ShouldCloseOnRepeatClose(int ownerId, bool closeLockedToo, ISet<int> locked) =>
            closeLockedToo || !(ownerId != 0 && locked != null && locked.Contains(ownerId));

        /// <summary>
        /// 一鍵關窗的「顯示鎖頭」：ModConfig 裡 ShowLocks 的值（ConfigEntry.BoxedValue）。
        /// 沒有這個設定（一鍵關窗 2.0.0 以前沒有）或不是布林時當作開著，鎖照樣算數。
        /// </summary>
        internal static bool CloseAllWindowsShowsLocks(object boxed) => !(boxed is bool b) || b;

        // ---------------- 給視窗分頁看的記號 ----------------

        /// <summary>
        /// 叫出時掛在視窗底下的記號物件的名稱開頭，後面接 Time.frameCount（這一幀擺的）。
        /// 視窗分頁 mod 照這個名字找（它的 Rules.IsFreshRecallMarker），兩邊要一致，不要改。
        /// </summary>
        internal const string RecallMarkerPrefix = "WindowGroups_Recalled:";

        internal static string RecallMarkerName(int frame) => RecallMarkerPrefix + frame.ToString(System.Globalization.CultureInfo.InvariantCulture);

        // ---------------- 群組清單（2.3.0 起） ----------------

        /// <summary>群組清單的按鍵在設定裡的名稱（ModConfig 的 key；存進設定檔，不要改）。</summary>
        internal const string ListEntryName = "GroupList";
        /// <summary>群組清單的預設按鍵。留空＝不使用。</summary>
        internal const string DefaultListKey = "Ctrl+0";
        /// <summary>Binding.Group 是這個值時是群組清單的鍵（群組從 1 開始，不會撞到）。</summary>
        internal const int ListGroup = 0;

        /// <summary>
        /// 讀成按鍵（Keymap.Build）的全部設定，照設定視窗的順序：群組清單排在 40 個群組的鍵前面（設定視窗裡排在
        /// 2.1.0 的三個設定後面、40 個按鍵前面），所以和群組的鍵撞到時清單的鍵有效（Keymap 照順序，前面的有效）。
        /// groupEntries 是 40 個群組的鍵（AllEntries 的順序，加上設定的字串）。
        /// </summary>
        internal static IEnumerable<(string entry, int group, bool save, string raw)> WithListEntry(
            string listRaw, IEnumerable<(string entry, int group, bool save, string raw)> groupEntries)
        {
            yield return (ListEntryName, ListGroup, false, listRaw ?? "");
            foreach (var e in groupEntries) yield return e;
        }

        /// <summary>
        /// 設定「清單再按一次」的選項：清單開著時再按一次清單的鍵。和「再按一次」一樣，下拉選單照字面顯示、存的也是這個字串，
        /// 所以選項用英文、說明欄寫中文對照；字串存進設定檔，不要改。
        /// </summary>
        internal const string ListAgainClose = "Close", ListAgainMove = "Move to mouse";
        internal static readonly string[] ListAgainChoices = { ListAgainClose, ListAgainMove };
        /// <summary>預設「關掉清單」（2.3.0 原本的行為）。</summary>
        internal const string ListAgainDefault = ListAgainClose;
        /// <summary>設定「清單再按一次」的 ModConfig key（存進設定檔，不要改）。</summary>
        internal const string ListAgainEntryName = "ListAgain";

        /// <summary>設定的值 → 選項；不認得的值（遊戲本來就會換回預設，這裡再保險一次）當成關掉清單。</summary>
        internal static ListAgainMode ParseListAgain(string value) => value == ListAgainMove ? ListAgainMode.MoveToMouse : ListAgainMode.Close;

        /// <summary>群組的名字最多幾個字（「字數上限約 16 字」；輸入框的 characterLimit 也是這個數，算的是 UTF-16 的字元數）。</summary>
        internal const int NameMaxLength = 16;

        /// <summary>
        /// 整理玩家打的名字：控制字元（換行、Tab）拿掉、前後空白去掉（含全形空白）、超過 NameMaxLength 截掉（不切斷代理對），
        /// 剩下空字串就是沒有名字（null，顯示成「群組 N」）。資料檔被手改過也照這個整理。
        /// </summary>
        internal static string NormalizeName(string raw)
        {
            if (raw == null) return null;
            var sb = new System.Text.StringBuilder(raw.Length);
            foreach (var c in raw)
                if (!char.IsControl(c)) sb.Append(c);
            var s = sb.ToString().Trim();
            if (s.Length > NameMaxLength)
            {
                int n = NameMaxLength;
                if (char.IsHighSurrogate(s[n - 1])) n--; // 不把一個字（代理對）切成兩半
                s = s.Substring(0, n).TrimEnd();
            }
            return s.Length == 0 ? null : s;
        }

        /// <summary>
        /// 把文字裡的「&lt;」包進 TMP 的 &lt;noparse&gt;，讓名字、視窗標題照字面顯示，不會被當成 rich text 的標籤
        /// （遊戲的提示框是共用的 TMP、richText 開著，不能改它的設定）。TMP 讀標籤時遇到下一個「&lt;」就放棄，
        /// 所以 &lt;noparse&gt;&lt;&lt;/noparse&gt; 會顯示成一個「&lt;」。自己建的 TMP（清單的按鈕、提示）直接關掉 richText，不用這個。
        /// </summary>
        internal static string EscapeRichText(string s) =>
            string.IsNullOrEmpty(s) ? s ?? "" : s.Replace("<", "<noparse><</noparse>");

        /// <summary>清單的一列：存過視窗的一組。</summary>
        internal sealed class ListRow
        {
            public int Group;
            /// <summary>玩家取的名字；沒取名是 null（顯示成「群組 N」）。</summary>
            public string Name;
            /// <summary>這組存了幾個視窗。</summary>
            public int Count;
            /// <summary>叫出鍵給玩家看的寫法（Hotkey.Display）；沒設或設錯（Keymap 沒收）是 null，顯示成「—」。</summary>
            public string Key;
            /// <summary>這組每個視窗存的標題（提示框列出來；沒標題的略過）。</summary>
            public List<string> Titles = new List<string>();
        }

        /// <summary>叫出鍵那欄沒有鍵時顯示的字。</summary>
        internal const string NoKey = "—";

        /// <summary>
        /// 群組清單的列：照編號排，只列存了視窗的組。count／name／titles 讀這場遊戲的群組，
        /// recallKeys 是 Keymap 收下的叫出鍵（群組 → 顯示的寫法），沒有的組（沒設、寫錯、和別的鍵重複）鍵那欄寫「—」。
        /// 沒設叫出鍵的組也列出來，從清單照樣叫得出。
        /// </summary>
        internal static List<ListRow> BuildListRows(Func<int, int> count, Func<int, string> name, Func<int, IEnumerable<string>> titles,
                                                    IReadOnlyDictionary<int, string> recallKeys)
        {
            var rows = new List<ListRow>();
            for (int g = 1; g <= GroupCount; g++)
            {
                int n = count(g);
                if (n <= 0) continue;
                var row = new ListRow { Group = g, Name = NormalizeName(name(g)), Count = n };
                if (recallKeys != null && recallKeys.TryGetValue(g, out var k) && !string.IsNullOrEmpty(k)) row.Key = k;
                var ts = titles != null ? titles(g) : null;
                if (ts != null)
                    foreach (var t in ts)
                        if (!string.IsNullOrWhiteSpace(t)) row.Titles.Add(t);
                rows.Add(row);
            }
            return rows;
        }

        /// <summary>
        /// 每組的叫出鍵給玩家看的寫法（群組清單的鍵那欄）：只拿 Keymap 收下的叫出鍵（沒設、寫錯、和別的鍵重複的組沒有，
        /// 清單寫「—」）；群組清單自己的鍵、儲存鍵不算。Settings.RecallKeys 把目前的 Keymap 傳進來。
        /// </summary>
        internal static Dictionary<int, string> RecallKeyDisplays(IEnumerable<Binding> bindings)
        {
            var map = new Dictionary<int, string>();
            if (bindings == null) return map;
            foreach (var b in bindings)
                if (b != null && !b.IsList && !b.Save && b.Key != null && !map.ContainsKey(b.Group)) map[b.Group] = b.Key.Display();
            return map;
        }

        // ---------------- 群組清單的編號選單（2.7.0 起） ----------------

        /// <summary>編號選單的一項：1～20 每個編號一項（GroupList 的編號鈕點開後列出來）。</summary>
        internal sealed class MenuEntry
        {
            public int Group;
            /// <summary>這個編號的叫出鍵給玩家看的寫法；沒設、寫錯、重複的是 null（顯示成「—」，和清單的叫出鍵那欄一樣）。</summary>
            public string Key;
            /// <summary>玩家取的名字（整理過）；沒取名或沒存視窗是 null。</summary>
            public string Name;
            /// <summary>這個編號存了視窗（選它＝對調）；沒有的選它＝搬過去，名字那欄寫「（空）」。</summary>
            public bool Used;
        }

        /// <summary>
        /// 編號選單的 1～20 項：叫出鍵用清單那欄同一份（recallKeys＝RecallKeyDisplays 的結果，Settings.RecallKeys），
        /// 名字只在有視窗時列（沒視窗的組不會留名字，萬一資料檔殘留也不顯示：那個編號是空的）。
        /// </summary>
        internal static List<MenuEntry> BuildMenuEntries(Func<int, int> count, Func<int, string> name, IReadOnlyDictionary<int, string> recallKeys)
        {
            var list = new List<MenuEntry>();
            for (int g = 1; g <= GroupCount; g++)
            {
                bool used = count(g) > 0;
                var e = new MenuEntry { Group = g, Used = used, Name = used ? NormalizeName(name(g)) : null };
                if (recallKeys != null && recallKeys.TryGetValue(g, out var k) && !string.IsNullOrEmpty(k)) e.Key = k;
                list.Add(e);
            }
            return list;
        }

        /// <summary>
        /// 換編號之後，以群組編號為 key 的記憶換到哪個編號（「再按一次」的記憶跟著內容走）：from 的換到 to；
        /// 對調時 to 的換到 from；搬到空的編號時 to 原本的（空的組不該有記憶，有也是過時的）丟掉，回傳 0。其他編號不變。
        /// </summary>
        internal static int RemapGroup(int group, int from, int to, GroupMove move)
        {
            if (move == GroupMove.None) return group;
            if (group == from) return to;
            if (group == to) return move == GroupMove.Swapped ? from : 0;
            return group;
        }

        /// <summary>同上，整份以群組編號為 key 的記憶（Groups._recalled）一起換：照 RemapGroup，換到 0 的丟掉。</summary>
        internal static void RemapGroupKeys<T>(IDictionary<int, T> map, int from, int to, GroupMove move)
        {
            if (map == null || move == GroupMove.None) return;
            bool hasFrom = map.TryGetValue(from, out var vFrom);
            bool hasTo = map.TryGetValue(to, out var vTo);
            map.Remove(from);
            map.Remove(to);
            if (hasFrom) map[to] = vFrom;
            if (hasTo && move == GroupMove.Swapped) map[from] = vTo;
        }

        /// <summary>編號選單的上下留白（單位同清單）與項目的間距、高度（機器樣式按鈕的高度）。</summary>
        internal const float MenuPadding = 6f, MenuSpacing = 2f, MenuRowHeight = 32f;
        /// <summary>選單和編號鈕之間空多少（往下開時在按鈕下面、往上開時在按鈕上面）。</summary>
        internal const float MenuGap = 2f;
        /// <summary>畫面太矮、要捲動時至少看得到幾項。</summary>
        internal const int MenuMinVisibleRows = 5;

        /// <summary>
        /// 編號選單一次看得到幾項：20 項都放得下（available 是圖層範圍的高扣掉離邊）就不捲動；放不下就捲動，看得到的項數取放得下的最多（至少 MenuMinVisibleRows）。
        /// </summary>
        internal static int MenuVisibleRows(float available)
        {
            float perRow = MenuRowHeight + MenuSpacing;
            int n = (int)Math.Floor((available - 2 * MenuPadding + MenuSpacing) / perRow);
            return Math.Max(MenuMinVisibleRows, Math.Min(GroupCount, n));
        }

        /// <summary>
        /// 編號選單的位置（左上角，座標同 PlaceList：圖層 RectTransform 的本地座標、y 往上）：左邊對齊編號鈕，先試開在按鈕下面；
        /// 下面放不下而上面放得下就開在按鈕上面；都放不下照下面的位置往內推（ClampTopLeft，會蓋到按鈕）。
        /// </summary>
        internal static (float left, float top) PlaceMenu(float buttonLeft, float buttonTop, float buttonBottom, float width, float height,
                                                          float minX, float minY, float maxX, float maxY)
        {
            float top = buttonBottom - MenuGap;
            if (top - height < minY + ListEdgeMargin)
            {
                float above = buttonTop + MenuGap + height;
                if (above <= maxY - ListEdgeMargin) top = above;
            }
            return ClampTopLeft(buttonLeft, top, width, height, minX, minY, maxX, maxY);
        }

        /// <summary>遊戲的雙擊間隔拿不到（或不合理）時用的秒數。</summary>
        internal const float DefaultDoubleClickSeconds = 0.3f;

        /// <summary>
        /// 選了選單一項之後的那一下，滑鼠最多移動多少螢幕像素還算「同一個位置的雙擊」：Unity EventSystem 預設的拖曳門檻（pixelDragThreshold）是 10，
        /// 取小一點，手抖的雙擊算進來，移到別列（一列 32 單位、1080p 下至少 32 像素）去點的不算。
        /// </summary>
        internal const float MenuPickMaxMove = 8f;

        /// <summary>雙擊間隔：遊戲的（ItemMouseDoubleClickHandler.doubleclickTimeThresholdSeconds）大於 0 就用它，不然用 DefaultDoubleClickSeconds。</summary>
        internal static float DoubleClickInterval(float gameSeconds) => gameSeconds > 0f ? gameSeconds : DefaultDoubleClickSeconds;

        /// <summary>
        /// 選了選單一項之後的第一下按下要不要整個吃掉（審查後加，GroupList.PressSwallowed）：在雙擊間隔內（elapsed 秒，含剛好等於）、
        /// 滑鼠和選的時候相比沒移動超過 MenuPickMaxMove 像素（dx、dy）才算是雙擊的第二下。
        /// </summary>
        internal static bool SwallowAfterMenuPick(float elapsed, float interval, float dx, float dy) =>
            elapsed >= 0f && elapsed <= interval && dx * dx + dy * dy <= MenuPickMaxMove * MenuPickMaxMove;

        /// <summary>這一幀的 Esc 要不要被群組清單用掉（GroupList.ConsumeEscape）。</summary>
        internal enum EscapeChoice
        {
            /// <summary>不管，照遊戲原本的處理。</summary>
            Ignore,
            /// <summary>輸入框這一幀已經自己取消了改名：用掉（遊戲的 Esc 不動作），清單留著。</summary>
            AlreadyCanceled,
            /// <summary>改名中：取消改名、用掉，清單留著。</summary>
            CancelRename,
            /// <summary>2.7.0 起：編號選單開著：只關選單、用掉，清單留著。</summary>
            CloseMenu,
            /// <summary>2.7.0 起：編號選單這一幀已經收起來了（Esc 之前先收的）：用掉，清單留著，這一幀遊戲的 Esc 不動作。</summary>
            MenuAlreadyClosed,
        }

        /// <summary>
        /// Esc 的判斷表（改名中 Esc 只取消改名；編號選單開著時 Esc 只關選單），照順序：沒按 Esc → 不管；
        /// 輸入框這一幀已經取消了改名 → 用掉；編號選單這一幀已經收起來了 → 用掉；清單沒開 → 不管；編號選單開著 → 關選單；改名中 → 取消改名；其他 → 不管。
        /// 只有改名與編號選單的 Esc 由清單自己用掉；其他的照遊戲 ResolveEscape 的順序（先取消確認框、選取、多選、拖曳……），
        /// 關清單在它最後的 CloseTopmostEscapeTarget 那一步做（GroupList.CloseIfTopmost）。
        /// 選單開著時不會在改名（點編號鈕時先結束改名），兩個都成立時選單優先：先收最上面的東西。
        /// menuClosedThisFrame：選單這一幀已經被別的路收掉（點了選單外面、清單重畫），兩個 Update 誰先跑不一定，
        /// 照改名的「輸入框已經取消了」一樣用掉，不讓同一幀的 Esc 再去關清單或箱子。
        /// </summary>
        internal static EscapeChoice DecideEscape(bool backDown, bool renameCanceledThisFrame, bool listOpen, bool editing,
                                                  bool menuOpen = false, bool menuClosedThisFrame = false)
        {
            if (!backDown) return EscapeChoice.Ignore;
            if (renameCanceledThisFrame) return EscapeChoice.AlreadyCanceled;
            if (menuClosedThisFrame) return EscapeChoice.MenuAlreadyClosed;
            if (!listOpen) return EscapeChoice.Ignore;
            if (menuOpen) return EscapeChoice.CloseMenu;
            if (editing) return EscapeChoice.CancelRename;
            return EscapeChoice.Ignore;
        }

        /// <summary>
        /// 清單開著時，遊戲的狀態變成這些就直接關掉清單（GroupList.Tick；回傳原因給除錯 log，不用關回傳 null）——改名中的照存：
        /// - 外出。
        /// - 結算畫面、選項正在設定按鍵、暫停選單、選項開著（和 CanAct 一致）：點外面不關以後，清單會留著疊在它們上面，
        ///   改名、刪除也還能用。
        /// 點清單外面、別的輸入框拿到焦點都不關（別的輸入框原本是代替讀不到的「點外面」）。
        /// 圖釘模式、儲物協調器或漏斗開始挑選也不關；這些模式中照舊開不了清單、點名字不叫出（GameWindows.CanAct）。
        /// 2.7.0 起這些模式中編號鈕不開選單、模式開始時開著的編號選單收起來（GroupList.PickModeActive），改名、刪除照常。
        /// 用 Esc 退出它們時，遊戲的 QuickChooseHandler 照樣叫 ResolveEscape（不看它們有沒有用掉 Esc），清單在最上面就一起關，
        /// 和遊戲最上面的箱子一樣；照遊戲，不另外處理（用 P 或右鍵退出時清單留著）。
        /// </summary>
        internal static string ListCloseReason(bool outside, bool runSummary, bool capturingKey, bool pauseMenu, bool options)
        {
            if (outside) return "外出";
            if (runSummary) return "結算畫面開著";
            if (capturingKey) return "選項正在設定按鍵";
            if (pauseMenu) return "暫停選單開著";
            if (options) return "選項開著";
            return null;
        }

        /// <summary>清單超過這麼多列時改用捲動區。</summary>
        internal const int ListMaxRowsWithoutScroll = 12;

        /// <summary>清單的左上角在滑鼠位置右下多少單位、離畫面邊緣至少留多少（往內推的時候）。</summary>
        internal const float ListMouseOffset = 12f, ListEdgeMargin = 8f;

        /// <summary>
        /// 清單打開的位置：左上角在滑鼠的右下 ListMouseOffset；超出畫面就往內推，離邊緣 ListEdgeMargin。
        /// 座標是圖層 RectTransform 的本地座標（y 往上），min／max 是那個 RectTransform 的範圍；回傳左上角。
        /// </summary>
        internal static (float left, float top) PlaceList(float mouseX, float mouseY, float width, float height,
                                                          float minX, float minY, float maxX, float maxY) =>
            ClampTopLeft(mouseX + ListMouseOffset, mouseY - ListMouseOffset, width, height, minX, minY, maxX, maxY);

        /// <summary>
        /// 左上角往內推，讓整個清單在範圍裡、離邊緣 ListEdgeMargin。右邊、下面超出先往回推；清單比畫面還大時以左上角為準
        /// （標題列與 × 一定看得到）。重畫清單（存了、清空了）時也用它：左上角不動，變高了超出畫面才往上推。
        /// </summary>
        internal static (float left, float top) ClampTopLeft(float left, float top, float width, float height,
                                                             float minX, float minY, float maxX, float maxY)
        {
            float m = ListEdgeMargin;
            if (left + width > maxX - m) left = maxX - m - width;
            if (left < minX + m) left = minX + m;
            if (top - height < minY + m) top = minY + m + height;
            if (top > maxY - m) top = maxY - m;
            return (left, top);
        }

        /// <summary>
        /// 位置對齊螢幕像素（照遊戲 UIDragHandler.SnapToPixelGrid：乘上 Canvas 的 scaleFactor 取整數再除回去），
        /// 機器樣式的 2 倍 sprite 才不會糊。scaleFactor 不合理（0 以下）時不動。
        /// </summary>
        internal static float SnapToPixel(float v, float scaleFactor) =>
            scaleFactor > 0f ? (float)Math.Round(v * scaleFactor) / scaleFactor : v;
    }

    /// <summary>
    /// 選了編號選單的一項之後，等「雙擊的第二下」（2.7.0 起；只讀審查與 GPT 審查 2026-12-13-2020-release #1）。不碰 Unity，離線測試直接測。
    /// 選的時候 Arm（時間、滑鼠的螢幕位置）；之後每幀（GroupList.PressSwallowed，一幀只叫一次）用 Evaluate 問這一幀的按下要不要整個吃掉。
    /// 判斷只有一種：Rules.SwallowAfterMenuPick（雙擊間隔內、沒移動超過 MenuPickMaxMove）。條件不成立了（過了間隔或滑鼠移開）就不再等，
    /// 之後回到原處按也不吃；成立時第一次按下就吃掉並不再等，不管那一下吃不吃都只判斷一次。
    /// 選的那一幀的按下不算（當成沒按，GPT 審查 2026-12-13-2126-release #3）：選單項目的點擊回呼在放開時才來，按下與放開落在同一幀時
    /// （幀率很低、點得很快），同一幀稍後讀到的「這一幀按下了」是選的那一下本身，算進去的話防護一開始就用掉，真正的第二下沒擋到。
    /// 幀編號由呼叫的人（Time.frameCount）傳進來，這裡照樣不碰 Unity。
    /// 遊戲的輸入處理器（FilterPress）、遊戲的另一條雙擊、清單的按鈕與「選後擋點擊層」（EventSystem 的點擊，GroupListPickBlocker）都問同一個結果，說法不會不同。
    /// 吃掉之後到那顆鍵放開為止由 ClickSwallow 接手（下面）。
    /// </summary>
    sealed class MenuPickGuard
    {
        bool _armed;
        float _time, _x, _y;
        int _frame;

        /// <summary>還在等第二下。</summary>
        public bool Armed => _armed;

        /// <summary>選了一項：從這一幀、這一刻、這個位置開始等。</summary>
        public void Arm(int frame, float now, float x, float y)
        {
            _armed = true;
            _frame = frame;
            _time = now;
            _x = x;
            _y = y;
        }

        public void Disarm() => _armed = false;

        /// <summary>
        /// 這一幀：frame＝這一幀的幀編號，pressed＝這一幀按下了滑鼠（左、中、右鍵），x、y＝滑鼠的螢幕位置。回傳這一下要不要吃掉。
        /// 沒按下時，條件已經不成立（過了間隔、滑鼠移開）就不再等；按下時不管吃不吃都不再等。選的那一幀的按下當成沒按（見類別的說明）。
        /// </summary>
        public bool Evaluate(int frame, float now, float interval, bool pressed, float x, float y)
        {
            if (!_armed) return false;
            if (frame == _frame) pressed = false;
            bool inside = Rules.SwallowAfterMenuPick(now - _time, interval, x - _x, y - _y);
            if (!pressed)
            {
                if (!inside) _armed = false;
                return false;
            }
            _armed = false;
            return inside;
        }
    }

    /// <summary>
    /// 吃掉的那一下（MenuPickGuard 判定要吃掉的「雙擊的第二下」）從按下到放開的這段時間（2.7.0 起；GPT 審查 2026-12-13-2218-release #2、#3）。
    /// 不碰 Unity，離線測試直接測。吃掉時 Start（哪顆鍵、按下的那一幀）；之後每次有人問「這一幀還擋不擋」（GroupList.SwallowingClicks →
    /// Query，那顆鍵這一幀放開了、按著，由呼叫的人從 Input 讀進來）：遊戲的輸入處理器、遊戲另一條雙擊、丟垃圾鍵、滾輪、清單的按鈕與
    /// 選後擋點擊層都問它，說法一致。
    /// 為什麼記住是哪顆鍵、放開的那一幀：
    /// - 以前是「某一幀左右中鍵都沒按著、也沒剛放開才不擋」。吃掉的那一下第 R 幀放開、下一下剛好第 R+1 幀按下時，那一幀還有鍵按著，
    ///   下一下（之後沒有空白幀的每一下也一樣）都被擋掉（#2）。現在只看擋的那顆鍵：放開那一幀照樣擋（清單按鈕的點擊回呼在放開那一幀才來，
    ///   要照樣吃掉），下一幀起不再擋，下一幀起按下的照常（就算緊接著按下）。
    /// - 按著吃掉的右鍵（或中鍵）時，左鍵按下又放開，選後擋點擊層不能因為左鍵放開就拆掉：右鍵還按著，遊戲的輸入處理器這邊還在擋，
    ///   EventSystem 那邊卻不擋了，兩邊說法不同（#3）。所以擋點擊層只在擋的那顆鍵放開時拆（IsButton）。
    /// 放開的那一幀沒被任何人問到（失焦這類）：之後問到時那顆鍵沒按著、也不是按下的那一幀，就當成已經放開、不再擋；
    /// 那時又按下了（held 是 true）的話分不出來，那一下也照樣擋到再放開（遊戲與 EventSystem 兩邊都擋，說法一致；只讀審查後寫明）。
    /// 同一幀問很多次答案一樣：同一幀的 up、held 不變，第一次問到 up 記下放開的幀之後，同一幀再問走「還是那一幀」那條，照樣是 true。
    /// </summary>
    sealed class ClickSwallow
    {
        bool _on;
        int _button, _downFrame, _upFrame = -1;

        /// <summary>還在擋（不推進狀態；要照這一幀的輸入判斷用 Query）。</summary>
        public bool Active => _on;

        /// <summary>擋的是哪顆鍵（0 左、1 右、2 中）；沒在擋時沒有意義。</summary>
        public int Button => _button;

        /// <summary>吃掉了一下：button（0 左、1 右、2 中）在 frame 這一幀按下。</summary>
        public void Start(int button, int frame)
        {
            _on = true;
            _button = button;
            _downFrame = frame;
            _upFrame = -1;
        }

        /// <summary>不再擋（清單關掉、那顆鍵放開之後）。</summary>
        public void Stop()
        {
            _on = false;
            _upFrame = -1;
        }

        /// <summary>button 是不是正在擋的那顆鍵（沒在擋時都不是）。選後擋點擊層收到放開時用：別顆鍵放開不拆。</summary>
        public bool IsButton(int button) => _on && button == _button;

        /// <summary>
        /// 這一幀還擋不擋：frame＝這一幀的幀編號，up＝擋的那顆鍵這一幀放開了，held＝擋的那顆鍵這一幀按著。
        /// 已經記了放開的幀：這一幀在那之後就結束、不擋，還是那一幀就擋。還沒記放開：這一幀放開了就記下、擋；
        /// 那顆鍵沒按著也沒放開、而且不是按下的那一幀（放開的那一幀沒人問到）就結束、不擋；其他（按著、或按下的那一幀）擋。
        /// </summary>
        public bool Query(int frame, bool up, bool held)
        {
            if (!_on) return false;
            if (_upFrame >= 0)
            {
                if (frame > _upFrame) { Stop(); return false; }
                return true;
            }
            if (up) { _upFrame = frame; return true; }
            if (!held && frame != _downFrame) { Stop(); return false; }
            return true;
        }
    }

    /// <summary>設定「再按一次」。</summary>
    enum RepeatMode { Rearrange, CloseIfAllOpen, CloseIfUnmoved }

    /// <summary>設定「清單再按一次」。</summary>
    enum ListAgainMode { Close, MoveToMouse }

    /// <summary>按鍵或清單要做的事：叫出、儲存、打開群組清單（分別判斷多選與拖物品時能不能做）。</summary>
    enum KeyAction { Recall, Save, List }

    /// <summary>
    /// 讀檔後還沒丟掉的失效編號（2.6.1 起，照視窗分頁 2.8.1 的 _prunePending）。讀檔事件（Groups.OnGameLoaded）時記下
    /// 「要整理」、那一刻的物品編號計數器與這是哪一份（Rules.RunKey）；群組檔那一刻剛好讀不了（Groups.Record 回傳 null）時留著，
    /// 之後第一次讀成功再整理。不然「今天才發、沒睡覺就讀檔」的編號留在群組裡，之後發給別的物品，叫出時就開錯箱子（Rules.IsStale）。
    /// 晚一點整理要用讀檔那一刻的計數器，不能用整理當下的：等重讀的這段時間遊戲照常發編號，失效的編號落在（讀檔時的計數器, 現在的計數器]
    /// 之間就不會被丟，而且已經發給新物品。讀檔那一刻的計數器一定對：讀成功前群組沒讀進來、也沒被寫過，檔案裡的編號都是讀檔前寫的。
    /// 讀到的不是讀檔時那一份（換了一槽）就不整理、清掉：那一槽的讀檔事件會自己再記一次。離開店鋪畫面（Groups.Reset）時清掉，
    /// 下次讀檔事件會重記（照視窗分頁；等重讀時回主選單、之後直接讀同一槽的話，那次讀檔事件照常整理）。不碰 Unity，離線測試直接測。
    /// </summary>
    sealed class PendingPrune
    {
        bool _pending;
        int? _counter;
        string _key;

        /// <summary>有沒有待整理的。</summary>
        public bool Pending => _pending;

        /// <summary>讀檔事件：key 是那一刻的這一份（拿不到是 null，之後不比對），counter 是那一刻的計數器（拿不到是 null，之後用整理當下的）。</summary>
        public void Arm(string key, int? counter)
        {
            _pending = true;
            _key = key;
            _counter = counter;
        }

        /// <summary>不用再整理了（整理完、換了一槽、離開店鋪畫面）。</summary>
        public void Clear()
        {
            _pending = false;
            _key = null;
            _counter = null;
        }

        /// <summary>
        /// 讀進來一份 recordKey 的群組時要不要整理：要的話回傳用哪個計數器並清掉待整理；不用回傳 null。
        /// 沒有待整理的回傳 null（skip 是 null）。不是讀檔時那一份：清掉、回傳 null，skip 寫原因。
        /// 讀檔那一刻沒拿到計數器時用 currentCounter，也拿不到（null）就留著、回傳 null，skip 寫原因。
        /// </summary>
        public int? Take(string recordKey, int? currentCounter, out string skip)
        {
            skip = null;
            if (!_pending) return null;
            if (_key != null && recordKey != _key)
            {
                skip = $"讀到的是 {recordKey}，不是讀檔時那一份（{_key}），不整理失效的編號";
                Clear();
                return null;
            }
            int? counter = _counter ?? currentCounter;
            if (!counter.HasValue)
            {
                skip = "拿不到物品編號計數器，失效的編號留到下次再整理";
                return null;
            }
            Clear();
            return counter;
        }
    }
}
