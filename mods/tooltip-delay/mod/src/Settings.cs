using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProbablyStolenTooltipDelay
{
    /// <summary>
    /// 設定：全部放遊戲官方的 ModConfig（存檔資料夾的 ModConfigs\dbfoxtw.tooltip-delay.json，
    /// 主選單模組畫面的齒輪）。
    /// - 兩個秒數：Define 不給上下限：給了遊戲會畫成不顯示數字的滑桿，玩家自己打數字，讀的時候夾在 0～2
    ///   （TooltipGate.Clamp，範圍寫在說明裡）。每次用到時才讀值，玩家按套用就生效，不用重開遊戲（不標 requiresRestart）。
    /// - 兩個熱鍵：文字欄（照視窗群組），寫法 F6、Ctrl+H（Hotkey.Parse），預設空白＝不使用。
    ///   不用遊戲的按鍵綁定（ModHelper.AddGameOptionKeyBind）：綁了以後玩家沒辦法解除，只能換成別的鍵。
    ///   值變了才重新解析（RefreshKeys），玩家按套用就生效。寫錯、撞到遊戲的鍵、兩個重複的不使用並警告（Keymap）。
    /// 標籤與說明在 mod 的 Localization\*.csv，經過 Loc.Get（遊戲在 Init 之後才讀這些檔，所以傳函式，打開視窗時才查）。
    /// </summary>
    static class Settings
    {
        /// <summary>
        /// 設定視窗裡的段落標題。遊戲直接顯示這個字串（不經過翻譯），段落又只能在 Init 時定（那時 mod 的 Localization 還沒載入），
        /// 所以用 mod 的英文名稱（照一鍵關窗）。段落不存進設定檔（ModConfigs 只存 key 與值）。
        /// </summary>
        const string Section = "Tooltip Delay";
        /// <summary>兩個熱鍵在設定檔裡的 key（也是 log 裡的名稱）；照設定視窗的順序，兩個重複時前面的有效。</summary>
        internal const string HideEntry = "HideKey";
        internal const string DelayEntry = "DelayKey";

        /// <summary>一個可以用的熱鍵：主要的鍵已經轉成 KeyCode。</summary>
        internal sealed class Key
        {
            public Hotkey Hotkey;
            public KeyCode Code;
        }

        static ConfigEntry<float> _delay, _nextDelay;
        static ConfigEntry<string> _hideKey, _delayKey;
        /// <summary>什麼時候重新解析、同一句警告只寫一次（KeymapCache，離線測）。</summary>
        static readonly KeymapCache _cache = new KeymapCache(HideEntry, DelayEntry);
        /// <summary>傳給 KeymapCache 的兩個函式先存起來，每次按鍵不用再配置委派。</summary>
        static readonly Func<List<(string id, string key)>> ReadGameBindings = GameBindings;
        static readonly Func<string, string> ResolveKey = Resolve;
        static Key _hide, _delayToggle;

        /// <summary>「延遲」（秒，0～2）。還沒讀設定時（攔截在 Init 之前就掛上了）用預設。</summary>
        internal static float Delay => TooltipGate.Clamp(_delay == null ? TooltipGate.DefaultDelay : _delay.Value, TooltipGate.DefaultDelay);

        /// <summary>「接著看下一個的延遲」（秒，0～2）。</summary>
        internal static float NextDelay =>
            TooltipGate.Clamp(_nextDelay == null ? TooltipGate.DefaultNextDelay : _nextDelay.Value, TooltipGate.DefaultNextDelay);

        /// <summary>「隱藏／顯示提示框」的鍵；null＝不使用（留空、寫錯、撞到）。用之前先叫 RefreshKeys。</summary>
        internal static Key HideKey => _hide;
        /// <summary>「開關提示框延遲」的鍵；null＝不使用。用之前先叫 RefreshKeys。</summary>
        internal static Key DelayKey => _delayToggle;

        internal static void Init()
        {
            var cfg = ModConfig.For(TooltipDelayMod.ModId);
            _delay = cfg.Define("Delay", TooltipGate.DefaultDelay, Section, () => Loc.Get("cfg_delay"), tooltip: () => Loc.Get("cfg_delay_tip"));
            _nextDelay = cfg.Define("NextDelay", TooltipGate.DefaultNextDelay, Section, () => Loc.Get("cfg_next_delay"),
                tooltip: () => Loc.Get("cfg_next_delay_tip"));
            // 兩個熱鍵排在兩個秒數下面；設定視窗照定義的順序排
            _hideKey = cfg.Define(HideEntry, "", Section, () => Loc.Get("key_hide"), choices: null, tooltip: () => Loc.Get("key_hide_tip"));
            _delayKey = cfg.Define(DelayEntry, "", Section, () => Loc.Get("key_delay"), choices: null, tooltip: () => Loc.Get("key_delay_tip"));
            RefreshKeys();
        }

        /// <summary>
        /// 兩個欄位的值或遊戲的按鍵綁定變了才重新解析（規則在 KeymapCache：遊戲的綁定每次都重讀，
        /// 兩個都空白時連綁定都不讀）。Hotkeys.Tick 只在這一幀有按鍵按下時才叫（先看 Input.anyKeyDown），平常每幀不做。
        /// 攔截在 Init 之前就掛上了，那時還沒有設定，兩個鍵都是 null。
        /// </summary>
        internal static void RefreshKeys()
        {
            if (_hideKey == null || _delayKey == null) return;
            if (!_cache.Refresh(_hideKey.Value, _delayKey.Value, ReadGameBindings, ResolveKey)) return;
            foreach (var w in _cache.NewWarnings) TooltipDelayMod.Log.Warning(w);
            _hide = ToKey(_cache.Map.Get(HideEntry));
            _delayToggle = ToKey(_cache.Map.Get(DelayEntry));
            TooltipDelayMod.DebugLog($"熱鍵：{DescribeKeys()}");
        }

        static Key ToKey(Hotkey h)
        {
            if (h == null || !Enum.TryParse(h.Key, out KeyCode code)) return null;
            return new Key { Hotkey = h, Code = code };
        }

        /// <summary>
        /// 遊戲的按鍵綁定（KeyBindHelper.Bindings）：每個 id 與目前綁的鍵的名稱，給 KeyRules.GameKeyUse 比對（照視窗群組）。
        /// 只用 id，不叫 binding 的 label()：label 會查遊戲的翻譯表，Init 時 Localization 可能還沒準備好。
        /// 讀不到就不比（寫除錯 log；遊戲寫死的 Esc、T、小鍵盤數字照樣比）。
        /// </summary>
        static List<(string id, string key)> GameBindings()
        {
            var list = new List<(string id, string key)>();
            try
            {
                foreach (var b in KeyBindHelper.Bindings)
                    if (b != null && b.id != null) list.Add((b.id, KeyBindHelper.Get(b.id).ToString()));
            }
            catch (Exception e) { TooltipDelayMod.DebugLog($"讀遊戲的按鍵綁定失敗（不檢查撞到遊戲的按鍵綁定）：{e.Message}"); }
            return list;
        }

        /// <summary>
        /// Unity 的 KeyCode 名稱 → 正式的名稱；不能用的回傳 null：數字或「-」開頭、含逗號（KeyRules.IsParsableKeyName）、
        /// 不存在、None、滑鼠鍵、搖桿鍵、修飾鍵本身（KeyRules.IsUsableMainKey）。照視窗群組的 Settings.Resolve，
        /// 後面那段改用名稱判斷，才能離線測。
        /// </summary>
        static string Resolve(string name)
        {
            if (!KeyRules.IsParsableKeyName(name)) return null;
            if (!Enum.TryParse(name, true, out KeyCode k) || !Enum.IsDefined(typeof(KeyCode), k)) return null;
            var s = k.ToString();
            return KeyRules.IsUsableMainKey(s) ? s : null;
        }

        /// <summary>兩個熱鍵解析的結果（可以用的寫正式寫法；不使用的寫原因），給 log 看。</summary>
        static string DescribeKeys()
        {
            var map = _cache.Map;
            if (map == null) return "熱鍵還沒讀設定";
            var parts = new List<string>();
            foreach (var r in map.Results)
                parts.Add($"{(r.Entry == HideEntry ? "隱藏鍵" : "延遲開關鍵")}={r.Describe()}");
            return string.Join("、", parts);
        }

        internal static string Describe() => $"延遲={Delay} 秒、連續顯示={NextDelay} 秒、{DescribeKeys()}";
    }
}
