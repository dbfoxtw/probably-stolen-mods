using System;
using UnityEngine;

namespace ProbablyStolenWindowTabs
{
    /// <summary>
    /// 設定（2.3.0 起，視窗分頁第一次有設定）：遊戲官方的 ModConfig（存檔資料夾的 ModConfigs\dbfoxtw.window-tabs.json，
    /// 主選單的模組管理畫面裡有這個 mod 的設定視窗）。兩個文字欄：下一頁、上一頁的切頁鍵，預設都是空的＝不使用。
    /// 寫法照視窗群組（Ctrl+Tab、Ctrl+Shift+F1；Hotkey.Parse）；2.4.0 起另外收滑鼠側鍵 Mouse4～Mouse7（遊戲按鍵綁定的名稱）。不用遊戲「選項 → 按鍵綁定」（ModHelper.AddGameOptionKeyBind）：
    /// 它一列只存一個 KeyCode，表達不了 Ctrl+Tab 這種組合。
    /// 記憶體裡的值每次被問時比對，玩家在設定視窗按套用就生效（不標 requiresRestart，照視窗群組）。
    /// 2.7.0 起加一個開關：合併時被拖的視窗變透明（FadeWhileMerging，預設開），排在兩個按鍵欄後面（2.7.0 當時排在最後）。
    /// 2.8.0 起再加一個開關：物品直接放進分頁（DropIntoTabs，預設關），排在 FadeWhileMerging 後面；
    /// 和一個下拉：分頁條位置（TabStripSide，Top／Left，預設 Top）、一個整數滑桿：左側分頁最寬（LeftTabMaxWidth，48～240，預設 112）。
    /// 2.8.0 的設定視窗順序：分頁條位置 → 左側分頁最寬 → 下一頁 → 上一頁 → 合併時變透明 → 物品直接放進分頁。
    /// 分頁條位置是改變最大的一項、左側分頁最寬只跟著它有意義，放最上面兩格；設定檔只看 key，改順序不影響存著的值。
    /// 2.9.0 起再加一個開關：鎖住時固定分頁順序（KeepOrderWhenLocked，預設關），排在最後（物品直接放進分頁後面）。
    /// </summary>
    static class Settings
    {
        /// <summary>
        /// 設定視窗裡的段落標題。遊戲直接顯示這個字串（不經過翻譯），段落又只能在 Init 時定，所以用 mod 的英文名稱（照一鍵關窗、視窗群組）。
        /// 每一欄的標籤與說明是函式，打開設定視窗時才取，照遊戲語言給（Loc：mod 的 Localization\*.csv；那時 csv 已經讀好了）。
        /// 英文、簡中、繁中是給使用者看過的稿，改字要先給使用者看。
        /// </summary>
        const string Section = "Window Tabs";
        /// <summary>設定檔裡的 key（存的值只看 key；設定視窗照定義的順序排，下一頁在前）。</summary>
        internal const string NextEntry = "NextTab", PrevEntry = "PreviousTab";
        /// <summary>合併時變透明的開關的 key（2.7.0 起）。</summary>
        internal const string FadeEntry = "FadeWhileMerging";
        /// <summary>物品直接放進分頁的開關的 key（2.8.0 起）。</summary>
        internal const string DropEntry = "DropIntoTabs";
        /// <summary>鎖住時固定分頁順序的開關的 key（2.9.0 起）。</summary>
        internal const string KeepOrderEntry = "KeepOrderWhenLocked";

        static ConfigEntry<string> _next, _prev, _side;
        static ConfigEntry<bool> _fade, _drop, _keepOrder;
        static ConfigEntry<int> _leftWidth;
        /// <summary>上次讀成按鍵時的值（和現在的不同就重建）。</summary>
        static string _nextBuilt, _prevBuilt;
        static bool _built;
        static Hotkey _nextKey, _prevKey;
        static KeyCode _nextCode, _prevCode;

        internal static void Init()
        {
            var cfg = ModConfig.For(WindowTabsMod.ModId);
            // 設定視窗照 Define 的順序排：分頁條位置與左側分頁最寬在最上面，其他照舊的相對順序
            // 分頁條位置（2.8.0 起）。下拉的選項是英文（Rules.SideChoices，存進設定檔），說明欄一個選項一行寫對照
            _side = cfg.Define(Rules.SideEntryName, Rules.SideDefault, Section, () => Loc.Get("cfg_side"), Rules.SideChoices, () => Loc.Get("cfg_side_tip"));
            // 左側分頁最寬（2.8.0 起）：給了 min、max，遊戲的設定視窗畫成滑桿（不顯示數字），讀設定檔時也照範圍夾
            _leftWidth = cfg.Define(Rules.LeftWidthEntryName, Rules.LeftWidthDefault, Section, () => Loc.Get("cfg_maxw"), Rules.LeftWidthMin, Rules.LeftWidthMax, () => Loc.Get("cfg_maxw_tip"));
            _next = cfg.Define(NextEntry, "", Section, () => Loc.Get("cfg_next"), choices: null, tooltip: () => Loc.Get("cfg_next_tip"));
            _prev = cfg.Define(PrevEntry, "", Section, () => Loc.Get("cfg_prev"), choices: null, tooltip: () => Loc.Get("cfg_prev_tip"));
            // 2.7.0 起：合併時變透明
            _fade = cfg.Define(FadeEntry, true, Section, () => Loc.Get("cfg_fade"), () => Loc.Get("cfg_fade_tip"));
            // 2.8.0 起：物品直接放進分頁，排在變透明的開關後面。預設關（舊玩家更新後停在分頁上照樣切頁）
            _drop = cfg.Define(DropEntry, false, Section, () => Loc.Get("cfg_drop"), () => Loc.Get("cfg_drop_tip"));
            // 2.9.0 起：鎖住時固定分頁順序，排在最後。預設關（現在會在鎖住的組裡重排的玩家不受影響）
            _keepOrder = cfg.Define(KeepOrderEntry, false, Section, () => Loc.Get("cfg_order"), () => Loc.Get("cfg_order_tip"));
        }

        /// <summary>
        /// 合併時被拖的視窗變透明（2.7.0 起，預設開）：拖視窗時每幀讀（Tabs 的 DragWindow），玩家在設定視窗按套用就生效。
        /// 關掉就完全不變透明。還沒讀設定（Init 之前）時當作開著。
        /// </summary>
        internal static bool FadeWhileMerging => _fade == null || _fade.Value;

        /// <summary>
        /// 物品直接放進分頁（2.8.0 起，預設關）：開＝拖著物品停在分頁上只標亮、不切頁，放開就放進那頁；關＝停留切頁。
        /// 拖著物品時每幀讀（Tabs 的 DragItem），玩家在設定視窗按套用就生效。還沒讀設定（Init 之前）時當作關著（照預設）。
        /// </summary>
        internal static bool DropIntoTabs => _drop != null && _drop.Value;

        /// <summary>
        /// 鎖住時固定分頁順序（2.9.0 起，預設關）：開＝鎖住的組的分頁按住拖不會開始拖（不出影子、不重排），
        /// 放開時游標還在同一個分頁上就當成點了那頁；關＝鎖住的組照舊能在自己的分頁條裡重排。
        /// 按著分頁移過拖曳門檻時讀（Tabs 的 PressTab），玩家在設定視窗按套用就生效。還沒讀設定（Init 之前）時當作關著（照預設）。
        /// </summary>
        internal static bool KeepOrderWhenLocked => _keepOrder != null && _keepOrder.Value;

        /// <summary>
        /// 分頁條放左邊（2.8.0 起，預設放上面）：畫分頁條時每幀讀（Tabs.UpdateStrips），玩家在設定視窗按套用就生效，
        /// 開著的分頁條當場換邊、視窗本身不動。不認得的值當成放上面（Rules.ParseSide）；還沒讀設定（Init 之前）時也是。
        /// </summary>
        internal static bool StripOnLeft => Rules.ParseSide(_side != null ? _side.Value : Rules.SideDefault) == Rules.StripSide.Left;

        /// <summary>
        /// 放左邊時一欄最寬（2.8.0 起，分頁條的單位）：畫分頁條時每幀讀（Tabs.UpdateStrips），按套用就生效。
        /// 照樣夾在 48～240（Rules.ClampLeftWidth）；還沒讀設定（Init 之前）時用預設 112。放上面時不看這個。
        /// </summary>
        internal static int LeftTabMaxWidth => Rules.ClampLeftWidth(_leftWidth != null ? _leftWidth.Value : Rules.LeftWidthDefault);

        /// <summary>
        /// 這一幀按下的切頁鍵：+1＝下一頁、−1＝上一頁、0＝沒有。修飾鍵要完全相同才算；左右兩邊都算（照視窗群組的 Keys.Pressed）。
        /// 兩個都沒設時每幀只比兩個字串就結束；有設時先看 Input.anyKeyDown，平常也是到那裡就結束。
        /// 滑鼠側鍵（2.4.0 起）走同一條路：舊的 Input 系統的 GetKeyDown 收 KeyCode.Mouse3～Mouse6，anyKeyDown 對滑鼠鍵也成立。
        /// 直接查 UnityEngine.Input，簡易待辦打字時擋的是遊戲的 KeyBindHelper 與 InputActionManager，擋不到這裡。
        /// 打字、選項正在設定按鍵這些「不動作」的判斷由呼叫的人（Tabs.HandleSwitchKeys）做。
        /// </summary>
        internal static int PressedDirection()
        {
            Refresh();
            if (_nextKey == null && _prevKey == null) return 0;
            if (!Input.anyKeyDown) return 0;
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) || Input.GetKey(KeyCode.AltGr);
            if (_nextKey != null && _nextKey.ModifiersMatch(ctrl, shift, alt) && Input.GetKeyDown(_nextCode)) return 1;
            if (_prevKey != null && _prevKey.ModifiersMatch(ctrl, shift, alt) && Input.GetKeyDown(_prevCode)) return -1;
            return 0;
        }

        /// <summary>
        /// 設定的值變了（玩家在設定視窗按了套用）才重新讀成按鍵；每次重讀都把目前的問題全部警告一次（照視窗群組：改錯、改好、再改錯也會再警告）。
        /// Init 之前（還沒有設定）當作都沒設。
        /// </summary>
        static void Refresh()
        {
            if (_next == null || _prev == null) return;
            string next = _next.Value ?? "", prev = _prev.Value ?? "";
            if (_built && next == _nextBuilt && prev == _prevBuilt) return;
            _built = true;
            _nextBuilt = next;
            _prevBuilt = prev;
            var keys = SwitchKeys.Build(NextEntry, next, PrevEntry, prev, Resolve);
            foreach (var w in keys.Warnings) WindowTabsMod.Log.Warning(w);
            _nextKey = ToCode(keys.Next, out _nextCode);
            _prevKey = ToCode(keys.Prev, out _prevCode);
            WindowTabsMod.DebugLog($"切頁鍵：{Text()}");
        }

        static Hotkey ToCode(Hotkey h, out KeyCode code)
        {
            code = KeyCode.None;
            if (h == null || !Enum.TryParse(h.Key, out code)) return null;
            return h;
        }

        /// <summary>
        /// Unity 的 KeyCode 名稱 → 正式的名稱；不能用的回傳 null（照視窗群組的 Settings.Resolve）：不存在、數字開頭
        /// （Enum.TryParse 會把「12345」這種沒定義的值也收下）、None、滑鼠鍵、搖桿鍵、修飾鍵本身（修飾鍵要寫在「+」前面）。
        /// 2.4.0 起收的滑鼠側鍵不經過這裡：Hotkey.Parse 先把「Mouse＋數字」照遊戲按鍵綁定的名稱換成 Unity 的名稱（Mouse4 → Mouse3），
        /// 這裡照舊擋掉所有 Unity 的滑鼠名稱，當第二道關：玩家寫的 Mouse3 是遊戲的中鍵，不能被當成 Unity 的 KeyCode.Mouse3（側鍵）收下。
        /// 視窗群組 2.7.0 起也收滑鼠側鍵、同樣這樣擋（照這裡 2.4.0 的寫法）。
        /// 含逗號的也擋（2.6.0，照一鍵收水 2.7.0 審查提出的）：Enum.TryParse 把「A,B」當成旗標的組合（97|98＝99＝KeyCode.C），
        /// IsDefined 也成立，會默默變成別的鍵。名稱的樣子先看 Hotkey.KeyNameShapeOk（不碰 Unity，離線測試測得到）。
        /// </summary>
        static string Resolve(string name)
        {
            if (!Hotkey.KeyNameShapeOk(name)) return null;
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

        /// <summary>
        /// 目前的切頁鍵、合併時變不變透明、物品直接放不放進分頁、分頁條的位置與左側分頁最寬、鎖住時固定不固定分頁順序，
        /// 給 log 看（Init 與進店鋪時寫一次；寫錯的在這裡第一次讀時警告）。
        /// </summary>
        internal static string Describe()
        {
            Refresh();
            return $"{Text()}；合併時變透明：{(FadeWhileMerging ? "開" : "關")}；物品直接放進分頁：{(DropIntoTabs ? "開" : "關")}；分頁條位置：{(StripOnLeft ? "左邊" : "上面")}；左側分頁最寬：{LeftTabMaxWidth}" +
                   $"；鎖住時固定分頁順序：{(KeepOrderWhenLocked ? "開" : "關")}";
        }

        static string Text()
        {
            if (_nextKey == null && _prevKey == null) return "沒有設定切頁鍵";
            return $"下一頁={(_nextKey != null ? _nextKey.Display() : "（不使用）")} 上一頁={(_prevKey != null ? _prevKey.Display() : "（不使用）")}";
        }
    }
}
