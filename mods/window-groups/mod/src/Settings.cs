using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProbablyStolenWindowGroups
{
    /// <summary>
    /// 設定：遊戲官方的 ModConfig（存檔資料夾的 ModConfigs\dbfoxtw.window-groups.json，
    /// 主選單的模組管理畫面裡有這個 mod 的設定視窗）。最前面是 2.6.0 加的「關掉其他視窗」（開關），接著 2.1.0 加的「再按一次」（下拉）、
    /// 「也關鎖住的」「也記儲物標籤頁」（開關），2.3.0 加的「群組清單」（文字欄，預設 Ctrl+0）與「清單再按一次」（下拉），
    /// 後面 20 組各有「叫出」「儲存」兩個文字欄，共 40 個，留空＝不使用。
    /// 寫法和 Demo 的 MelonPreferences 一樣（Ctrl+3、F5、Ctrl+Shift+F1；Hotkey.Parse）；2.7.0 起 41 欄都另外收滑鼠側鍵 Mouse4～Mouse7
    /// （遊戲按鍵綁定的名稱，可以加修飾鍵：Ctrl+Mouse5）。
    /// 不用遊戲「選項 → 按鍵綁定」（ModHelper.AddGameOptionKeyBind）：它只擷取單一個鍵，表達不了 Ctrl+1 這種組合。
    /// 記憶體裡的值每次被問時比對，玩家在設定視窗按套用就生效（不標 requiresRestart）。
    /// 關著遊戲也能直接改那個 JSON（遊戲只在 mod 載入時讀一次），說明附的 F1～F11 設定就是這樣用。
    /// Demo 時 MelonPreferences.cfg 的 [WindowGroups] 不搬過來（讀它要宣告檔案權限）。
    /// </summary>
    static class Settings
    {
        /// <summary>
        /// 設定視窗裡的段落標題。遊戲直接顯示這個字串（不經過翻譯），段落又只能在 Init 時定，所以用 mod 的英文名稱（照一鍵關窗）。
        /// 每一欄的標籤與說明是函式，打開設定視窗時才取，照遊戲語言給（Strings）。
        /// </summary>
        const string Section = "Window Groups";

        sealed class Entry
        {
            public string Name;
            public int Group;
            public bool Save;
            public ConfigEntry<string> Config;
            /// <summary>上次讀成按鍵時的值（和現在的不同就重建）。</summary>
            public string Built;
        }

        /// <summary>一個可以用的按鍵：主要的鍵已經轉成 KeyCode。</summary>
        internal sealed class Key
        {
            public Binding Binding;
            public KeyCode Code;
        }

        static readonly List<Entry> _entries = new List<Entry>();
        static List<Key> _keys = new List<Key>();
        static bool _built;
        static ConfigEntry<string> _repeat;
        static ConfigEntry<bool> _closeOthers, _closeLockedToo, _rememberTabs;
        /// <summary>群組清單的鍵；和 40 個鍵一起讀成 Keymap（撞鍵檢查、工具箱與操作提示讓開都一樣）。</summary>
        static ConfigEntry<string> _listKey;
        /// <summary>上次讀成按鍵時群組清單的值（和現在的不同就重建）。</summary>
        static string _listBuilt;
        /// <summary>清單再按一次：下拉，選項是英文（Rules.ListAgainChoices）。</summary>
        static ConfigEntry<string> _listAgain;

        /// <summary>
        /// 再按一次（預設全開就關）。下拉選單的值是英文（Rules.RepeatChoices），說明欄寫中文對照。
        /// 每次用到時才讀，按套用就生效。攔截在 Init 之前就掛上了，那時還沒有設定，用預設。
        /// </summary>
        internal static RepeatMode Repeat => Rules.ParseRepeat(_repeat != null ? _repeat.Value : Rules.RepeatDefault);
        /// <summary>清單開著時再按一次清單的鍵：關掉或移到滑鼠旁邊（預設關掉）。每次用到時才讀。</summary>
        internal static ListAgainMode ListAgain => Rules.ParseListAgain(_listAgain != null ? _listAgain.Value : Rules.ListAgainDefault);
        /// <summary>
        /// 叫出時關掉不在這組的視窗（預設開＝2.5.0 以前的行為）。關掉時叫出只開這組、
        /// 其他視窗留著，配「再按一次」的全開就關就是每組各自開關（想同時開好幾組的玩家用）。每次叫出時才讀。
        /// </summary>
        internal static bool CloseOthers => _closeOthers == null || _closeOthers.Value;
        /// <summary>再按一次關掉時一鍵關窗鎖住的也關（預設開）。</summary>
        internal static bool CloseLockedToo => _closeLockedToo == null || _closeLockedToo.Value;
        /// <summary>
        /// 群組也記儲物標籤頁（內容分頁）。2.5.0 起預設開：遊戲載入時把設定檔沒寫到的鍵
        /// 用預設補齊、寫回，所以開過 2.1.0～2.4.0 的人檔裡已經是 false，照原本的；新裝的才是開。
        /// </summary>
        internal static bool RememberTabs => _rememberTabs == null || _rememberTabs.Value;

        internal static void Init()
        {
            var cfg = ModConfig.For(WindowGroupsMod.ModId);
            // 2.6.0 的「關掉其他視窗」排在最上面：它決定叫出本身怎麼做，「再按一次」是在它之上的選項。
            // 2.1.0 新增的三個排在 40 個按鍵前面：按鍵在後面拉很長，放後面不好找。設定視窗照定義的順序排，存的值只看 key，換順序不影響
            _closeOthers = cfg.Define("CloseOthers", true, Section, () => Strings.CloseOthersLabel, () => Strings.CloseOthersTip);
            _repeat = cfg.Define("RecallAgain", Rules.RepeatDefault, Section, () => Strings.RepeatLabel,
                Rules.RepeatChoices, () => Strings.RepeatTip);
            _closeLockedToo = cfg.Define("CloseLockedToo", true, Section, () => Strings.CloseLockedLabel, () => Strings.CloseLockedTip);
            _rememberTabs = cfg.Define("RememberTabs", true, Section, () => Strings.TabsLabel, () => Strings.TabsTip);
            // 2.3.0 的群組清單：排在 2.1.0 的三個設定後面、40 個按鍵前面。寫法和群組的鍵一樣（Hotkey.Parse）
            _listKey = cfg.Define(Rules.ListEntryName, Rules.DefaultListKey, Section, () => Strings.ListLabel,
                choices: null, tooltip: () => Strings.ListTip);
            // 清單再按一次排在群組清單的按鍵欄正下方
            _listAgain = cfg.Define(Rules.ListAgainEntryName, Rules.ListAgainDefault, Section, () => Strings.ListAgainLabel,
                Rules.ListAgainChoices, () => Strings.ListAgainTip);
            foreach (var (name, group, save) in Rules.AllEntries())
            {
                int g = group;
                bool s = save;
                var entry = cfg.Define(name, Rules.DefaultKey(group, save), Section,
                    () => Strings.ConfigLabel(g, s), choices: null, tooltip: () => Strings.ConfigTip(g, s));
                _entries.Add(new Entry { Name = name, Group = group, Save = save, Config = entry });
            }
            // 說明附一段設定檔（F1～F11），讓想用 F 鍵的玩家關著遊戲貼上。遊戲平常要等玩家在設定視窗按了套用才寫這個檔，
            // 剛裝的人打開資料夾會找不到，所以每次載入都寫一次：值不變，沒寫到的鍵補上預設，玩家打開就看到完整的 40 個鍵。
            // JSON 寫壞時遊戲已經改用預設（Player.log 有它自己的警告），這裡會蓋成正確格式的預設值。寫入失敗遊戲自己記 log、不丟例外。
            cfg.Save();
        }

        /// <summary>
        /// 目前可以用的按鍵。設定的值變了（玩家在設定視窗按了套用）才重建，平常每次只比對 40 個字串（同一個字串物件時馬上就比完）。
        /// 攔截在 Init 之前就掛上了，那時還沒有設定，回傳空的清單。
        /// </summary>
        internal static List<Key> Keys
        {
            get
            {
                bool changed = !_built || (_listKey != null && _listBuilt != _listKey.Value);
                foreach (var e in _entries)
                    if (e.Built != e.Config.Value) { changed = true; break; }
                if (changed && _entries.Count > 0) Rebuild();
                return _keys;
            }
        }

        static void Rebuild()
        {
            _built = true;
            var raw = new List<(string, int, bool, string)>();
            foreach (var e in _entries)
            {
                e.Built = e.Config.Value;
                raw.Add((e.Name, e.Group, e.Save, e.Built ?? ""));
            }
            _listBuilt = _listKey != null ? _listKey.Value : "";
            // 群組清單排在前面（設定視窗的順序），和群組的鍵重複時清單的有效
            var map = Keymap.Build(Rules.WithListEntry(_listBuilt, raw), Resolve, GameBindings());
            // 只在設定的值變了才重建，每次重建都把目前的問題全部警告一次（改錯、改好、再改錯也會再警告）
            foreach (var w in map.Warnings) WindowGroupsMod.Log.Warning(w);
            var keys = new List<Key>();
            foreach (var b in map.Bindings)
                if (Enum.TryParse(b.Key.Key, out KeyCode code)) keys.Add(new Key { Binding = b, Code = code });
            _keys = keys;
            WindowGroupsMod.DebugLog($"按鍵：{Describe()}");
        }

        /// <summary>
        /// 遊戲的按鍵綁定（KeyBindHelper.Bindings）：每個 id 與目前綁的鍵的名稱，給 Rules.GameKeyUse 比對。
        /// 只用 id，不叫 binding 的 label()：label 會查遊戲的翻譯表，Init 時 Localization 可能還沒準備好。
        /// 讀不到就不比（只少了警告，不影響按鍵）。玩家之後在選項改了遊戲的鍵，要等群組的設定下次變了才重新警告。
        /// </summary>
        static List<(string id, string key)> GameBindings()
        {
            var list = new List<(string id, string key)>();
            try
            {
                foreach (var b in KeyBindHelper.Bindings)
                    if (b != null && b.id != null) list.Add((b.id, KeyBindHelper.Get(b.id).ToString()));
            }
            catch (Exception e) { WindowGroupsMod.DebugLog($"讀遊戲的按鍵綁定失敗（不檢查撞鍵）：{e.Message}"); }
            return list;
        }

        /// <summary>
        /// Unity 的 KeyCode 名稱 → 正式的名稱；不能用的回傳 null：不存在、數字開頭（Enum.TryParse 會把「12345」這種沒定義的值也收下）、
        /// 含逗號（2.6.0 起；Enum.TryParse 當成旗標的組合，A,B 會變成 C）、None、滑鼠鍵、搖桿鍵、修飾鍵本身（修飾鍵要寫在「+」前面）。
        /// 前面那段不碰 Unity 的檢查在 Rules.IsParsableKeyName（離線測試）。
        /// 2.7.0 起收的滑鼠側鍵不經過這裡：Hotkey.Parse 先把「Mouse＋數字」照遊戲按鍵綁定的名稱換成 Unity 的名稱（Mouse4 → Mouse3），
        /// 這裡照舊擋掉所有 Unity 的滑鼠名稱，當第二道關：玩家寫的 Mouse3 是遊戲的中鍵，不能被當成 Unity 的 KeyCode.Mouse3（側鍵）收下。
        /// </summary>
        static string Resolve(string name)
        {
            if (!Rules.IsParsableKeyName(name)) return null;
            if (!Enum.TryParse(name, true, out KeyCode k) || !Enum.IsDefined(typeof(KeyCode), k)) return null;
            if (k == KeyCode.None || (k >= KeyCode.Mouse0 && k <= KeyCode.Mouse6) || k >= KeyCode.JoystickButton0) return null;
            switch (k)
            {
                case KeyCode.LeftShift: case KeyCode.RightShift: case KeyCode.LeftControl: case KeyCode.RightControl:
                case KeyCode.LeftAlt: case KeyCode.RightAlt: case KeyCode.AltGr:
                case KeyCode.LeftCommand: case KeyCode.RightCommand: case KeyCode.LeftWindows: case KeyCode.RightWindows:
                    return null;
            }
            return k.ToString();
        }

        internal static string Describe()
        {
            var parts = new List<string>();
            foreach (var k in _keys)
                parts.Add(k.Binding.IsList ? $"清單={k.Binding.Key.Display()}" : $"{k.Binding.Group}{(k.Binding.Save ? "存" : "叫")}={k.Binding.Key.Display()}");
            return parts.Count == 0 ? "沒有設定任何按鍵" : string.Join(" ", parts);
        }

        /// <summary>
        /// 每組的叫出鍵給玩家看的寫法（群組清單的鍵那欄）：只有 Keymap 收下的（沒設、寫錯、和別的鍵重複的組沒有）。
        /// </summary>
        internal static Dictionary<int, string> RecallKeys()
        {
            var bindings = new List<Binding>();
            foreach (var k in Keys) bindings.Add(k.Binding);
            return Rules.RecallKeyDisplays(bindings);
        }

        /// <summary>按鍵以外的設定（2.1.0 的三個、2.3.0 的清單再按一次、2.6.0 的關掉其他視窗），給 log 看。</summary>
        internal static string DescribeOptions() => $"關掉其他視窗={CloseOthers}、再按一次={Repeat}、也關鎖住的={CloseLockedToo}、也記儲物標籤頁={RememberTabs}、清單再按一次={ListAgain}";
    }
}
