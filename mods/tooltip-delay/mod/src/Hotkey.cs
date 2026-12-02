using System;
using System.Collections.Generic;

namespace ProbablyStolenTooltipDelay
{
    /// <summary>
    /// 一個熱鍵（照視窗群組的 Hotkey）：修飾鍵（Ctrl、Shift、Alt）加主要的鍵，用「+」連起來，
    /// 例如 F6、Ctrl+H、Ctrl+Shift+F1，大小寫不拘、修飾鍵順序不拘、可以有空白。Ctrl 也可以寫成 Strg（德文鍵盤的 Ctrl）。
    /// 主要的鍵是 Unity KeyCode 的名稱；單一個數字當成上排的數字（3 → Alpha3），Num3 當成小鍵盤（Keypad3）。
    /// 不碰 Unity：KeyCode 名稱對不對由呼叫的人給的 resolve 判斷（Settings.Resolve），離線測試 mod/verify 直接測。
    /// </summary>
    sealed class Hotkey
    {
        public bool Ctrl, Shift, Alt;
        /// <summary>主要的鍵：resolve 後的 Unity KeyCode 名稱（大小寫照 KeyCode）。</summary>
        public string Key = "";

        /// <summary>
        /// 讀設定的字串。空的回傳 null、error 也是 null（＝不使用）；格式不對回傳 null 並給 error。
        /// resolve：KeyCode 名稱 → 正式的名稱，不是可以用的鍵（不存在、滑鼠鍵、搖桿鍵、修飾鍵本身）回傳 null。
        /// </summary>
        public static Hotkey Parse(string s, Func<string, string> resolve, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(s)) return null;
            var parts = s.Split('+');
            var h = new Hotkey();
            for (int i = 0; i < parts.Length - 1; i++)
            {
                switch (parts[i].Trim().ToLowerInvariant())
                {
                    // Strg：德文鍵盤上 Ctrl 印成 Strg，遊戲的德文教學也寫「Strg + Klick」，德國玩家可能照著打（照視窗群組）
                    case "ctrl": case "control": case "strg": h.Ctrl = true; break;
                    case "shift": h.Shift = true; break;
                    case "alt": h.Alt = true; break;
                    default:
                        error = $"「{parts[i].Trim()}」不是修飾鍵（只能用 Ctrl、Shift、Alt）";
                        return null;
                }
            }
            var key = parts[parts.Length - 1].Trim();
            if (key.Length == 0) { error = "最後要有一個主要的鍵（例如 Ctrl+H 的 H）"; return null; }
            var resolved = resolve(Alias(key));
            if (resolved == null) { error = $"「{key}」不是可以用的按鍵（Unity 的 KeyCode 名稱，例如 F6、H、Keypad3；滑鼠鍵與單獨的修飾鍵不行）"; return null; }
            h.Key = resolved;
            return h;
        }

        /// <summary>玩家常寫的別名：單一個數字是上排的數字鍵，Num3／Numpad3 是小鍵盤。</summary>
        static string Alias(string k)
        {
            if (k.Length == 1 && char.IsDigit(k[0])) return "Alpha" + k;
            foreach (var p in new[] { "numpad", "num" })
                if (k.Length == p.Length + 1 && k.StartsWith(p, StringComparison.OrdinalIgnoreCase) && char.IsDigit(k[p.Length]))
                    return "Keypad" + k[p.Length];
            return k;
        }

        /// <summary>修飾鍵要完全相同才算（Ctrl+Shift+H 不會觸發 Ctrl+H，單按 H 也不會）。主要的鍵有沒有按下由呼叫的人查。</summary>
        public bool ModifiersMatch(bool ctrl, bool shift, bool alt) => Ctrl == ctrl && Shift == shift && Alt == alt;

        /// <summary>正式的寫法（修飾鍵照 Ctrl、Shift、Alt 的順序）：比對兩個鍵重複用。</summary>
        public override string ToString() => Prefix() + Key;

        /// <summary>給人看的（log）：Alpha3 → 3、Keypad3 → Num3。</summary>
        public string Display()
        {
            var k = Key;
            if (k.Length == 6 && k.StartsWith("Alpha", StringComparison.Ordinal) && char.IsDigit(k[5])) k = k.Substring(5);
            else if (k.Length == 7 && k.StartsWith("Keypad", StringComparison.Ordinal) && char.IsDigit(k[6])) k = "Num" + k[6];
            return Prefix() + k;
        }

        string Prefix() => (Ctrl ? "Ctrl+" : "") + (Shift ? "Shift+" : "") + (Alt ? "Alt+" : "");
    }

    /// <summary>一個熱鍵設定讀出來的結果：可以用的話 Key 不是 null；不使用的話 Problem 寫原因（留空時兩個都是 null）。</summary>
    sealed class KeyResult
    {
        /// <summary>設定的名稱（HideKey、DelayKey），寫 log 用。</summary>
        public string Entry;
        public string Raw;
        public Hotkey Key;
        public string Problem;

        /// <summary>給 log 看的一句：可以用的寫正式寫法，留空寫不使用，其他寫原因。</summary>
        public string Describe() =>
            Key != null ? Key.Display() : Problem == null ? "留空（不使用）" : $"「{Raw}」不使用：{Problem}";
    }

    /// <summary>
    /// 兩個熱鍵設定讀成可以用的按鍵（照視窗群組的 Keymap）：
    /// - 空的不使用（不警告）；寫錯的不使用並警告。
    /// - 和遊戲的鍵撞到的不使用並警告（KeyRules.GameKeyUse；gameBindings 是遊戲按鍵綁定的 id 與目前綁的 KeyCode 名稱）。
    ///   視窗群組 mod 是照用、只警告，這裡不使用：遊戲讀這些鍵不看修飾鍵，按下時遊戲的功能也會動作，
    ///   所以只比主要的鍵（Ctrl+R 也算撞到 R 的「把物品轉回原本的方向」）。
    /// - 兩個設成同一個鍵時，照設定的順序前面的有效、後面的不使用並警告。修飾鍵要完全相同才算同一個鍵（Ctrl+H 和 H 不算重複）。
    /// </summary>
    sealed class Keymap
    {
        public readonly List<KeyResult> Results = new List<KeyResult>();
        public readonly List<string> Warnings = new List<string>();

        /// <summary>某個設定讀到的可以用的鍵；不使用（留空、寫錯、撞到）時是 null。</summary>
        public Hotkey Get(string entry)
        {
            foreach (var r in Results)
                if (r.Entry == entry) return r.Key;
            return null;
        }

        /// <summary>entries 照設定的順序：（設定名稱, 設定的字串）。</summary>
        public static Keymap Build(IEnumerable<(string entry, string raw)> entries, Func<string, string> resolve,
                                   IEnumerable<(string id, string key)> gameBindings)
        {
            var game = gameBindings == null ? null : new List<(string id, string key)>(gameBindings); // 每個鍵都要比，只列舉一次
            var map = new Keymap();
            var used = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (entry, raw) in entries)
            {
                var r = new KeyResult { Entry = entry, Raw = raw ?? "" };
                map.Results.Add(r);
                var h = Hotkey.Parse(raw, resolve, out var error);
                if (error != null)
                {
                    r.Problem = error;
                    map.Warnings.Add($"{entry} = \"{raw}\"：{error}，這個熱鍵不使用");
                    continue;
                }
                if (h == null) continue;
                var use = KeyRules.GameKeyUse(h.Key, game);
                if (use != null)
                {
                    r.Problem = $"撞到遊戲的鍵：{use}";
                    map.Warnings.Add($"{entry} = \"{raw}\"：{use}，按下時遊戲的功能也會動作，這個熱鍵不使用");
                    continue;
                }
                var key = h.ToString();
                if (used.TryGetValue(key, out var first))
                {
                    r.Problem = $"和 {first} 是同一個鍵";
                    map.Warnings.Add($"{entry} = \"{raw}\"：和 {first} 是同一個鍵，只有 {first} 有效");
                    continue;
                }
                used[key] = entry;
                r.Key = h;
            }
            return map;
        }
    }

    /// <summary>
    /// 兩個熱鍵什麼時候重新解析（Settings.RefreshKeys 裡不碰 Unity 的部分，mod/verify 離線測）：
    /// - 兩個欄位的值或遊戲的按鍵綁定和上次解析時不同才重建 Keymap。遊戲的綁定每次都重讀：撞到遊戲的鍵就不使用，
    ///   玩家之後在選項改了遊戲的鍵，撞到或不再撞到要照新的算，不能只在我們的設定變了才比
    ///   （視窗群組撞到只警告、照用，所以只在設定變了才比）。
    /// - 兩個欄位都空白、而且上次解析的就是這兩個值時直接結束，連遊戲的綁定都不讀：預設就是空白，
    ///   大部分玩家每次按鍵、點滑鼠都會走到這裡，兩個都不使用時撞不撞到都一樣。
    /// - 同一句警告只寫一次（NewWarnings 只放第一次出現的）：改另一個鍵時，沒變的那個不會再警告一次。
    /// </summary>
    sealed class KeymapCache
    {
        readonly string _firstEntry, _secondEntry;
        string _firstBuilt, _secondBuilt;
        List<(string id, string key)> _gameBuilt;
        bool _built;
        readonly HashSet<string> _warned = new HashSet<string>();

        /// <summary>上次解析的結果；還沒解析過是 null。</summary>
        public Keymap Map { get; private set; }
        /// <summary>這次重建時第一次出現的警告（呼叫的人寫進 log）；沒重建或沒有新的警告時是空的。</summary>
        public readonly List<string> NewWarnings = new List<string>();

        /// <summary>兩個設定的名稱，照設定視窗的順序（兩個重複時前面的有效）。</summary>
        public KeymapCache(string firstEntry, string secondEntry)
        {
            _firstEntry = firstEntry;
            _secondEntry = secondEntry;
        }

        /// <summary>
        /// 照兩個欄位現在的值與遊戲現在的綁定（readGame，要比的時候才叫）更新 Map；重建了回傳 true。
        /// resolve 照 Hotkey.Parse。
        /// </summary>
        public bool Refresh(string first, string second, Func<List<(string id, string key)>> readGame, Func<string, string> resolve)
        {
            NewWarnings.Clear();
            first = first ?? "";
            second = second ?? "";
            bool same = _built && first == _firstBuilt && second == _secondBuilt;
            if (same && string.IsNullOrWhiteSpace(first) && string.IsNullOrWhiteSpace(second)) return false;
            var game = readGame();
            if (same && SameBindings(game, _gameBuilt)) return false;
            _built = true;
            _firstBuilt = first;
            _secondBuilt = second;
            _gameBuilt = game;
            Map = Keymap.Build(new[] { (_firstEntry, first), (_secondEntry, second) }, resolve, game);
            foreach (var w in Map.Warnings)
                if (_warned.Add(w)) NewWarnings.Add(w);
            return true;
        }

        static bool SameBindings(List<(string id, string key)> a, List<(string id, string key)> b)
        {
            if (a == null || b == null || a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                if (a[i].id != b[i].id || a[i].key != b[i].key) return false;
            return true;
        }
    }

    /// <summary>
    /// 「這一幀或上一幀」在忙（儲物協調器錄鍵，GameState.CanAct；不碰 Unity，mod/verify 離線測）。
    /// 協調器收下按鍵的同一幀就清掉錄鍵狀態，mod 的 Update 和它誰先跑沒有指定：排在它後面時這一幀讀到的已經不忙，
    /// 同一個鍵會又被當成我們的熱鍵。遊戲的選項錄鍵用 KeyBindHelper.SuppressHotkeys 多擋結束的那一幀，協調器沒有，所以自己記上一幀。
    /// 要每幀都更新（沒有按鍵的幀也要），不然「上一幀」會是很久以前的值。
    /// </summary>
    sealed class BusyLatch
    {
        bool _last;

        /// <summary>傳進這一幀忙不忙，回傳這一幀或上一幀在忙。每幀叫一次。</summary>
        public bool Update(bool now)
        {
            bool busy = now || _last;
            _last = now;
            return busy;
        }
    }

    /// <summary>熱鍵的規則裡不碰 Unity 的部分（照視窗群組的 Rules），mod/verify 離線測。</summary>
    static class KeyRules
    {
        /// <summary>
        /// 按鍵名稱能不能交給 Enum.TryParse 去查 KeyCode（Settings.Resolve 的第一步）。不收的：
        /// - 空字串。
        /// - 數字或「-」開頭：Enum.TryParse 會把「12345」「-1」這種沒定義的數值也收下。
        /// - 含逗號：Enum.TryParse 把「A,B」當成旗標的組合（97|98＝99＝KeyCode.C），Enum.IsDefined 也成立，
        ///   玩家寫 A,B 會默默變成 C 鍵（照視窗群組 2.6.0、一鍵收水 2.7.0 的修法）。
        /// 不收的由 Hotkey.Parse 當成寫錯的鍵，Keymap 不使用、log 警告。
        /// 「+」開頭（Enum.TryParse 也會當數字）不用另外擋：Hotkey.Parse 用「+」切開，這種名稱到不了這裡。
        /// </summary>
        internal static bool IsParsableKeyName(string name) =>
            !string.IsNullOrEmpty(name) && !char.IsDigit(name[0]) && name[0] != '-' && name.IndexOf(',') < 0;

        /// <summary>
        /// 查到的 KeyCode（正式的名稱）能不能當主要的鍵：None、滑鼠鍵（Mouse0～6）、搖桿鍵（Joystick 開頭）、修飾鍵本身
        /// （修飾鍵要寫在「+」前面）不行。用名稱判斷才能離線測；左右 Command／Apple／Meta 在 KeyCode 是同一個值的別名，
        /// 列舉轉字串時拿到哪個名稱不一定，全部列出來。
        /// </summary>
        internal static bool IsUsableMainKey(string keyCode)
        {
            if (string.IsNullOrEmpty(keyCode) || keyCode == "None") return false;
            if (keyCode.StartsWith("Mouse", StringComparison.Ordinal) || keyCode.StartsWith("Joystick", StringComparison.Ordinal)) return false;
            switch (keyCode)
            {
                case "LeftShift": case "RightShift": case "LeftControl": case "RightControl":
                case "LeftAlt": case "RightAlt": case "AltGr":
                case "LeftCommand": case "RightCommand": case "LeftApple": case "RightApple": case "LeftMeta": case "RightMeta":
                case "LeftWindows": case "RightWindows":
                    return false;
            }
            return true;
        }

        /// <summary>遊戲按鍵綁定的 id → 給 log 看的用途（KeyBindHelper 的預設清單）。不在這裡的 id 照 id 寫。</summary>
        static readonly Dictionary<string, string> BindingUse = new Dictionary<string, string>
        {
            ["rotate_cw"] = "旋轉物品",
            ["rotate_ccw"] = "反方向旋轉物品",
            ["flip_item"] = "翻轉物品",
            // 下面兩個預設是滑鼠鍵（中鍵、右鍵），我們不收滑鼠鍵所以平常撞不到；玩家改綁成鍵盤鍵時 log 要寫得出是什麼功能
            ["flip_item_alt"] = "翻轉物品（備用鍵）",
            ["secondary_click"] = "打開物品選單、取消",
            ["reset_orientation"] = "把物品轉回原本的方向",
            ["trash_item"] = "把滑鼠指著的物品丟進垃圾桶",
            ["sort_menu"] = "打開排序選單",
            ["quick_move_inventory"] = "快速轉移物品（搭滑鼠）",
            ["quick_move_showcase"] = "快速轉移物品（搭滑鼠）",
            ["quick_move_storage"] = "快速轉移物品（搭滑鼠）",
            ["pin_mode"] = "進入圖釘模式",
            ["open_options"] = "打開選項",
            ["menu_back"] = "返回（和 Esc 一樣）",
            ["control_hints"] = "開關操作提示",
            ["advance_dialogue"] = "推進對話",
            ["call_next_customer"] = "搖鈴叫下一位客人",
        };

        /// <summary>遊戲工具箱 1～9 的按鍵綁定 id 開頭（toolbox_slot_1～9，預設上排 1～9）。</summary>
        const string ToolboxSlotPrefix = "toolbox_slot_";

        /// <summary>
        /// 遊戲自己不看修飾鍵就讀的鍵 → 遊戲拿它做什麼；不是的回傳 null。照視窗群組的 Rules.GameKeyUse，來源有兩種：
        /// - 遊戲的按鍵綁定（gameBindings：KeyBindHelper.Bindings 每個 id 與目前綁的 KeyCode 名稱；玩家改過的鍵照改過的比）。
        ///   視窗群組自己會擋工具箱與操作提示、所以不算那兩種；這個 mod 不擋，全部都算。
        /// - 遊戲寫死的：Escape（遊戲保留、不能綁）、T（切換滑鼠平滑）、小鍵盤數字（電話撥號）、
        ///   Enter、小鍵盤 Enter、空白鍵（Unity 的 EventSystem 用它們按下目前選取的按鈕，視窗群組實機看過；
        ///   遊戲的儲物協調器錄組合鍵時也拒絕這三個）。空白鍵不論對話鍵綁什麼都算。
        /// 純函式：遊戲的綁定由呼叫的人傳進來，離線測試直接測。
        /// </summary>
        internal static string GameKeyUse(string keyCode, IEnumerable<(string id, string key)> gameBindings)
        {
            if (string.IsNullOrEmpty(keyCode)) return null;
            var uses = new List<string>();
            switch (keyCode)
            {
                case "Escape": uses.Add("遊戲用它關視窗、打開暫停選單"); break;
                case "T": uses.Add("遊戲用它切換滑鼠平滑"); break;
                case "Return": case "KeypadEnter": case "Space": uses.Add("遊戲介面用它按下選取中的按鈕"); break;
            }
            if (keyCode.Length == 7 && keyCode.StartsWith("Keypad", StringComparison.Ordinal) && char.IsDigit(keyCode[6]))
                uses.Add("遊戲用小鍵盤的數字撥電話");
            if (gameBindings != null)
                foreach (var (id, key) in gameBindings)
                {
                    if (string.IsNullOrEmpty(id) || !string.Equals(key, keyCode, StringComparison.Ordinal)) continue;
                    string what;
                    if (id.StartsWith(ToolboxSlotPrefix, StringComparison.Ordinal)) what = $"拿工具箱第 {id.Substring(ToolboxSlotPrefix.Length)} 格的工具";
                    else if (!BindingUse.TryGetValue(id, out what)) what = $"按鍵綁定 {id} 的功能";
                    uses.Add($"遊戲用它{what}（選項的按鍵綁定 {id}）");
                }
            return uses.Count == 0 ? null : string.Join("；", uses);
        }
    }
}
