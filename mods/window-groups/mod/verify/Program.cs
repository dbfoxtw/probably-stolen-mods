using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;

namespace ProbablyStolenWindowGroups.Verify
{
    /// <summary>
    /// 離線測試（不用開遊戲）：按鍵的寫法與比對、遊戲也用的鍵與操作提示讓開、
    /// 群組的資料檔、一鍵關窗的鎖檔、叫出時關哪些、多選與拖物品時能不能動作、提示與設定的文字；
    /// 2.3.0 起群組清單：清單的鍵、名字的整理與存檔、提示帶名字、清單的列與位置。
    /// 2.4.0 起字在 public/Localization/*.csv：提示與設定的文字經過假的 Loc（FakeLoc.cs，照遊戲的解析規則讀 csv）跑 Strings，
    /// 另測 LocPick（最長字串模式、手寫繁中、單複數的字形、名字後面的空白）與按鍵的 Strg。任何一項失敗就回傳非 0。
    /// 執行：dotnet run --project mod\verify -c Release
    /// </summary>
    static class Program
    {
        static int _fail, _pass;

        static void Check(bool ok, string what)
        {
            if (ok) _pass++;
            else { _fail++; Console.WriteLine("失敗：" + what); }
        }

        static void Eq<T>(T actual, T expected, string what) =>
            Check(EqualityComparer<T>.Default.Equals(actual, expected), $"{what}：預期「{expected}」，實際「{actual}」");

        static int Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            Hotkeys();
            KeyNames();
            MouseSideButtons();
            Keymaps();
            RulesTest();
            Locks();
            DragRules();
            Repeat();
            Marker();
            Texts();
            Store();
            StoreReadErrors();
            HidePathsTest();
            PruneLater();
            Overflow();
            OverflowTry();
            StoreTabs();
            ListKeys();
            Names();
            StoreNames();
            ListTexts();
            ListRows();
            ListPlacement();
            ListEscape();
            ListMove();
            ListMenu();
            ListAgainAndTips();
            CloseOthersTexts();
            SideButtonTexts();
            LocPickTest();
            LocFiles();
            Console.WriteLine($"離線測試：{_pass} 項通過、{_fail} 項失敗");
            return _fail == 0 ? 0 : 1;
        }

        // ── 按鍵 ──

        /// <summary>
        /// 模擬 mod 裡的 Settings.Resolve（那邊用 Unity 的 KeyCode 列舉）：先過同一個 Rules.IsParsableKeyName（2.6.0 起，含逗號的不收），
        /// 再查認得的 KeyCode 名稱（大小寫不拘）回傳正式的寫法；修飾鍵本身、滑鼠鍵、不存在的回傳 null。
        /// </summary>
        static readonly string[] KnownKeys = Enumerable.Range(0, 10).Select(i => "Alpha" + i)
            .Concat(Enumerable.Range(0, 10).Select(i => "Keypad" + i))
            .Concat(Enumerable.Range(1, 15).Select(i => "F" + i))
            .Concat(Enumerable.Range('A', 26).Select(c => ((char)c).ToString()))
            .Concat(new[] { "Backspace", "BackQuote", "Insert", "Home", "PageUp", "Delete", "Escape", "Space", "KeypadEnter" })
            .ToArray();

        static string Resolve(string name) =>
            Rules.IsParsableKeyName(name) ? KnownKeys.FirstOrDefault(k => string.Equals(k, name, StringComparison.OrdinalIgnoreCase)) : null;

        /// <summary>和 Unity 的 KeyCode 同一組值的幾個鍵（A＝97、B＝98、C＝99），證明 Enum.TryParse 會把「A,B」當成旗標的組合。</summary>
        enum FakeKeyCode { A = 97, B = 98, C = 99 }

        /// <summary>
        /// 按鍵名稱能不能交給 Enum.TryParse（Rules.IsParsableKeyName，Settings.Resolve 的第一步；2.6.0 起擋含逗號的，照一鍵收水 2.7.0）。
        /// </summary>
        static void KeyNames()
        {
            // 擋的理由：Enum.TryParse 把逗號當旗標的分隔，A,B＝97|98＝99＝C，IsDefined 也成立
            Check(Enum.TryParse("A,B", true, out FakeKeyCode flag) && flag == FakeKeyCode.C && Enum.IsDefined(typeof(FakeKeyCode), flag),
                "Enum.TryParse 把 A,B 讀成 C（不擋的話玩家寫 A,B 會默默變成 C 鍵）");
            foreach (var bad in new[] { "A,B", "A, B", ",", "", null, "1", "-1", "12345" })
                Check(!Rules.IsParsableKeyName(bad), $"按鍵名稱「{bad ?? "null"}」不交給 Enum.TryParse");
            foreach (var ok in new[] { "A", "F5", "Keypad1", "alpha3" })
                Check(Rules.IsParsableKeyName(ok), $"按鍵名稱「{ok}」照常查");
            // 走到 Hotkey.Parse 與 Keymap：當成寫錯的鍵，不使用、log 警告
            Check(P("Ctrl+A,B", out var err) == null && err != null, "Ctrl+A,B：寫錯的鍵、給警告");
            Check(P("A, B", out err) == null && err != null, "A, B：寫錯的鍵、給警告");
            // 照 Settings.Resolve 真正的兩步（IsParsableKeyName → Enum.TryParse＋IsDefined），只把列舉換成 FakeKeyCode：
            // 上面只比對 KnownKeys 的模擬本來就沒有「A,B」，拿掉檢查也照樣過；這裡拿掉 IsParsableKeyName 會變成 C、測試失敗（審查提的）
            Check(FakeResolve("A,B") == null, "照 Settings.Resolve 的步驟：A,B 不收（不會變成 C）");
            Check(FakeResolve("a") == "A", "照 Settings.Resolve 的步驟：A 照常收（大小寫不拘）");
            Check(Hotkey.Parse("Ctrl+A,B", FakeResolve, out err) == null && err != null, "照 Settings.Resolve 的步驟：Ctrl+A,B 是寫錯的鍵");
            var entries = Defaults().ToList();
            entries[0] = ("Group1Recall", 1, false, "Ctrl+A,B");
            var map = Keymap.Build(entries, Resolve, GameDefaults());
            Check(!map.Bindings.Any(b => b.Entry == "Group1Recall") && map.Warnings.Any(w => w.Contains("Group1Recall") && w.Contains("A,B")),
                "Keymap：Ctrl+A,B 不使用並警告（不會變成 Ctrl+C）");
        }

        /// <summary>Settings.Resolve 的前兩步，列舉換成 FakeKeyCode（KeyNames 用）。</summary>
        static string FakeResolve(string name) =>
            Rules.IsParsableKeyName(name) && Enum.TryParse(name, true, out FakeKeyCode k) && Enum.IsDefined(typeof(FakeKeyCode), k) ? k.ToString() : null;

        static Hotkey P(string s, out string error) => Hotkey.Parse(s, Resolve, out error);

        /// <summary>
        /// 故意放水的 resolve：連 Unity 的滑鼠名稱 Mouse0～Mouse6 也收（像沒擋滑鼠鍵的 Enum.TryParse）。
        /// 用來確認 Hotkey.Parse 不會把玩家寫的「Mouse＋數字」交給 resolve：玩家寫的 Mouse3 是遊戲的中鍵，不能變成 Unity 的 KeyCode.Mouse3。
        /// </summary>
        static string LeakyResolve(string name)
        {
            for (int i = 0; i <= 6; i++)
                if (string.Equals(name, "Mouse" + i, StringComparison.OrdinalIgnoreCase)) return "Mouse" + i;
            return Resolve(name);
        }

        /// <summary>
        /// 滑鼠側鍵（2.7.0，照視窗分頁 2.4.0 的測試）：寫法照遊戲按鍵綁定的名稱 Mouse4～Mouse7，存成 Unity 的 KeyCode 名稱
        /// Mouse3～Mouse6；左鍵、右鍵、中鍵與 8 以上不收、警告只收側鍵。41 欄都收：撞鍵、遊戲的按鍵綁定、操作提示讓開、清單的叫出鍵那欄。
        /// </summary>
        static void MouseSideButtons()
        {
            // 遊戲的名稱 → Unity 的名稱（遊戲 KeyBindHelper.KeyName：Mouse 4 = KeyCode.Mouse3）
            for (int n = 4; n <= 7; n++)
            {
                var m = P("Mouse" + n, out var e);
                Check(m != null && e == null, $"Mouse{n} 收下");
                Eq(m?.Key, "Mouse" + (n - 1), $"Mouse{n} 對到 Unity 的 KeyCode.Mouse{n - 1}");
                Eq(m?.Display(), "Mouse" + n, $"Mouse{n} 給玩家看的是遊戲的名稱");
                Check(m != null && !m.Ctrl && !m.Shift && !m.Alt, $"Mouse{n} 沒有修飾鍵");
            }
            // 大小寫、中間的空白不拘
            Eq(P("mouse5", out _)?.Key, "Mouse4", "大小寫不拘：mouse5");
            Eq(P("MOUSE5", out _)?.Key, "Mouse4", "大小寫不拘：MOUSE5");
            Eq(P("mouse 5", out _)?.Key, "Mouse4", "Mouse 和數字中間有空白：mouse 5");
            Eq(P("Mouse 4", out _)?.Key, "Mouse3", "Mouse 4（遊戲選項顯示的樣子）");
            Eq(P("  Ctrl + Mouse 7 ", out _)?.ToString(), "Ctrl+Mouse6", "前後與加號旁的空白");
            // 可以加修飾鍵，修飾鍵照舊要完全相同
            var cm = P("Ctrl+Mouse5", out var err);
            Check(cm != null && err == null && cm.Ctrl && !cm.Shift && !cm.Alt && cm.Key == "Mouse4", "Ctrl+Mouse5：Ctrl 加 Unity 的 Mouse4");
            Eq(cm?.Display(), "Ctrl+Mouse5", "Ctrl+Mouse5 給玩家看的是遊戲的名稱（不是 Ctrl+Mouse4）");
            Eq(cm?.ToString(), "Ctrl+Mouse4", "正式寫法（比對重複用）是 Unity 的名稱");
            Check(cm != null && cm.ModifiersMatch(true, false, false), "按 Ctrl 時 Ctrl+Mouse5 成立");
            Check(cm != null && !cm.ModifiersMatch(false, false, false), "單按側鍵時 Ctrl+Mouse5 不成立");
            Check(cm != null && !cm.ModifiersMatch(true, true, false), "按 Ctrl+Shift 時 Ctrl+Mouse5 不成立");
            Check(!P("Mouse5", out _).ModifiersMatch(true, false, false), "按著 Ctrl 時單獨的 Mouse5 不成立");
            Eq(P("shift+alt+mouse6", out _)?.Display(), "Shift+Alt+Mouse6", "多個修飾鍵加側鍵");
            Eq(P("Strg+Mouse4", out _)?.Display(), "Ctrl+Mouse4", "Strg 加側鍵：給玩家看照舊是 Ctrl");
            // 左鍵、右鍵、中鍵與 8 以上：那欄不使用、警告只收側鍵
            foreach (var bad in new[] { "Mouse0", "Mouse1", "Mouse2", "Mouse3", "Mouse8", "Mouse9", "Mouse10", "mouse 3", "Ctrl+Mouse3", "Mouse99999999999" })
            {
                Check(P(bad, out err) == null && err != null, $"{bad} 不收");
                Check(err != null && err.Contains("只收側鍵") && err.Contains("Mouse4～Mouse7"), $"{bad} 的警告寫明只收側鍵 Mouse4～Mouse7");
            }
            // resolve 就算收 Unity 的滑鼠名稱，玩家寫的 Mouse3（遊戲的中鍵）也不會變成 Unity 的 Mouse3
            Check(Hotkey.Parse("Mouse3", LeakyResolve, out err) == null && err != null, "Mouse3 不會被當成 Unity 的 KeyCode.Mouse3 收下");
            Check(Hotkey.Parse("Mouse0", LeakyResolve, out err) == null && err != null, "Mouse0 不會被當成 Unity 的左鍵收下");
            Eq(Hotkey.Parse("Mouse4", LeakyResolve, out _)?.Key, "Mouse3", "Mouse4 照遊戲的名稱換算，不是 Unity 的 Mouse4");
            // 不是「Mouse＋數字」的照舊交給 resolve（不存在的鍵、一般的警告）
            Check(P("MouseLeft", out err) == null && err != null && !err.Contains("只收側鍵"), "MouseLeft 不是遊戲的名稱：一般的「不是可以用的按鍵」");
            Check(P("Mouse", out err) == null && err != null, "只寫 Mouse：不收");
            Check(P("Mouse4a", out err) == null && err != null, "Mouse4a：不收");
            // 數字前面補 0 照樣收（int.TryParse 收得下；刻意的）
            Eq(P("Mouse04", out _)?.Key, "Mouse3", "Mouse04 照 Mouse4 收");
            Eq(P("Mouse 0004", out _)?.Display(), "Mouse4", "Mouse 0004 照 Mouse4 收、顯示成 Mouse4");
            // Tab、全形空白分隔也行（Trim 去掉的空白都算）
            Eq(P("Mouse\t4", out _)?.Key, "Mouse3", "Mouse 和數字中間是 Tab：照收");
            Eq(P("Mouse" + (char)0x3000 + "5", out _)?.Key, "Mouse4", "Mouse 和數字中間是全形空白：照收");
            // Mouse+4：「+」切開後 Mouse 被當成修飾鍵，警告寫它不是修飾鍵
            Check(P("Mouse+4", out err) == null && err != null && err.Contains("「Mouse」不是修飾鍵"), "Mouse+4：不收，警告「Mouse」不是修飾鍵");
            // 一般的警告也提到側鍵的寫法
            Check(P("Ctrl+Foo", out err) == null && err != null && err.Contains("Mouse4～Mouse7"), "寫錯的鍵：警告裡寫可以用側鍵 Mouse4～Mouse7");

            // Keymap：41 欄都收；Mouse4 和 mouse 4 算同一個鍵
            var entries = Rules.WithListEntry("Mouse5", Defaults()).ToList();
            entries[1] = ("Group1Recall", 1, false, "Mouse4");
            entries[2] = ("Group1Save", 1, true, "Ctrl+Mouse4");
            entries[3] = ("Group2Recall", 2, false, "mouse 4"); // 和 Group1Recall 一樣
            entries[40] = ("Group20Save", 20, true, "Shift+Mouse7");
            var map = Keymap.Build(entries, Resolve, GameDefaults());
            Check(map.Bindings.Any(b => b.IsList && b.Key.Key == "Mouse4" && b.Key.Display() == "Mouse5"), "清單的鍵可以是側鍵 Mouse5");
            Check(map.Bindings.Any(b => b.Entry == "Group1Recall" && b.Key.Key == "Mouse3"), "叫出鍵可以是側鍵 Mouse4");
            Check(map.Bindings.Any(b => b.Entry == "Group1Save" && b.Key.ToString() == "Ctrl+Mouse3"), "儲存鍵也收側鍵（Ctrl+Mouse4）");
            Check(map.Bindings.Any(b => b.Entry == "Group20Save" && b.Key.Display() == "Shift+Mouse7"), "第 20 組的儲存鍵也收");
            Check(!map.Bindings.Any(b => b.Entry == "Group2Recall") && map.Warnings.Any(w => w.Contains("Group2Recall") && w.Contains("Group1Recall")),
                "Mouse4 和 mouse 4 算同一個鍵：後面的不使用並警告");
            Eq(map.Warnings.Count, 1, "只有重複的那句警告（遊戲預設的按鍵綁定沒有側鍵）");
            // 清單的叫出鍵那欄（Settings.RecallKeys 用的同一個函式）寫遊戲的名稱
            var recall = Rules.RecallKeyDisplays(map.Bindings);
            Eq(recall.TryGetValue(1, out var k1) ? k1 : null, "Mouse4", "清單的叫出鍵那欄寫 Mouse4（遊戲的名稱）");
            Check(!recall.ContainsKey(2), "重複的側鍵那組沒有叫出鍵（清單寫「—」）");
            // 寫成左鍵、中鍵：那欄不使用、警告只收側鍵
            entries = Defaults().ToList();
            entries[0] = ("Group1Recall", 1, false, "Mouse1");
            entries[1] = ("Group1Save", 1, true, "Ctrl+Mouse3");
            map = Keymap.Build(entries, Resolve, GameDefaults());
            Check(!map.Bindings.Any(b => b.Group == 1) && map.Warnings.Count(w => w.Contains("只收側鍵")) == 2, "Mouse1、Ctrl+Mouse3：不使用、警告只收側鍵");
            // 遊戲的按鍵綁定：預設沒有側鍵、不警告；玩家把翻轉綁到側鍵（Unity 的 Mouse3＝遊戲的 Mouse 4）時照 Unity 的名稱比、警告
            Check(Rules.GameKeyUse("Mouse3", GameDefaults()) == null, "遊戲預設的按鍵綁定沒有側鍵：不警告");
            var rebound = GameDefaults().Select(b => b.id == "flip_item" ? (b.id, "Mouse3") : b).ToList();
            map = Keymap.Build(new List<(string, int, bool, string)> { ("Group1Recall", 1, false, "Mouse4") }, Resolve, rebound);
            Check(map.Warnings.Any(w => w.Contains("Group1Recall") && w.Contains("flip_item")), "玩家把翻轉綁到 Mouse 4：設成 Mouse4 的群組警告");
            // 操作提示讓開：主要的鍵用 Unity 的名稱和遊戲綁的鍵比
            Check(Rules.BlocksControlHints("Mouse3", "Mouse3"), "操作提示綁 Mouse 4、群組是 Mouse4：讓開");
            Check(!Rules.BlocksControlHints("Mouse3", "O"), "操作提示是預設的 O、群組是 Mouse4：不用讓");
        }

        static void Hotkeys()
        {
            var h = P("Ctrl+3", out var err);
            Check(h != null && err == null, "Ctrl+3 讀得懂");
            Check(h.Ctrl && !h.Shift && !h.Alt, "Ctrl+3 只有 Ctrl");
            Eq(h.Key, "Alpha3", "單一個數字是上排的數字鍵");
            Eq(h.Display(), "Ctrl+3", "給玩家看的寫法");
            Eq(h.ToString(), "Ctrl+Alpha3", "正式的寫法");

            h = P("ctrl+shift+f1", out err);
            Check(h != null && h.Ctrl && h.Shift && !h.Alt && h.Key == "F1", "大小寫不拘：ctrl+shift+f1");
            Eq(P("Shift+Ctrl+3", out _).ToString(), P("Ctrl+Shift+3", out _).ToString(), "修飾鍵的順序不拘，正式寫法相同");
            h = P("control + alt + z", out err);
            Check(h != null && h.Ctrl && h.Alt && !h.Shift && h.Key == "Z", "control 也算 Ctrl、可以有空白");
            // Strg（德文鍵盤上的 Ctrl；照視窗分頁）：不分大小寫，給玩家看與比對重複照舊是 Ctrl
            h = P("Strg+1", out err);
            Check(h != null && err == null && h.Ctrl && !h.Shift && !h.Alt && h.Key == "Alpha1", "Strg+1：Strg 也算 Ctrl");
            Eq(h.Display(), "Ctrl+1", "Strg 寫的給玩家看照舊是 Ctrl");
            Eq(P("strg+shift+3", out _)?.ToString(), P("Ctrl+Shift+3", out _).ToString(), "strg+shift+3：小寫也認得，和 Ctrl+Shift+3 的正式寫法相同（比對重複時算同一個鍵）");
            h = P("STRG + Alt + F2", out err);
            Check(h != null && err == null && h.Ctrl && h.Alt && !h.Shift && h.Key == "F2", "STRG + Alt + F2：大寫、有空白也認得");
            Check(P("Strgx+3", out err) == null && err != null, "Strgx 不是修飾鍵：警告");
            h = P("F5", out err);
            Check(h != null && !h.Ctrl && !h.Shift && !h.Alt && h.Key == "F5", "沒有修飾鍵的 F5");
            h = P("3", out err);
            Check(h != null && h.Key == "Alpha3" && !h.Ctrl, "單按 3 也可以（群組優先，工具箱讓開）");
            h = P("Num3", out err);
            Check(h != null && h.Key == "Keypad3", "Num3 是小鍵盤");
            Eq(h.Display(), "Num3", "小鍵盤給玩家看的寫法");
            Eq(P("numpad7", out _)?.Key, "Keypad7", "numpad7 也是小鍵盤");
            Eq(P("Keypad5", out _)?.Key, "Keypad5", "KeyCode 名稱 Keypad5 照用");
            Eq(P("Alpha4", out _)?.Display(), "4", "KeyCode 名稱 Alpha4 照用，顯示成 4");

            Check(P("", out err) == null && err == null, "空的＝不使用，不警告");
            Check(P("   ", out err) == null && err == null, "只有空白＝不使用，不警告");
            Check(P(null, out err) == null && err == null, "null＝不使用，不警告");
            Check(P("Ctrl+", out err) == null && err != null, "只有修飾鍵、沒有主要的鍵：警告");
            Check(P("Ctrl", out err) == null && err != null, "只寫 Ctrl：警告");
            Check(P("Win+3", out err) == null && err != null, "不認得的修飾鍵：警告");
            Check(P("Ctrl+Foo", out err) == null && err != null, "不存在的鍵：警告");
            Check(P("Ctrl+LeftControl", out err) == null && err != null, "修飾鍵本身不能當主要的鍵");
            Check(P("Ctrl+12", out err) == null && err != null, "兩位數字不是按鍵");

            // 修飾鍵要完全相同才算：Ctrl+Shift+3 不會觸發 Ctrl+3
            var c3 = P("Ctrl+3", out _);
            var cs3 = P("Ctrl+Shift+3", out _);
            Check(c3.ModifiersMatch(true, false, false), "按 Ctrl 時 Ctrl+3 成立");
            Check(!c3.ModifiersMatch(true, true, false), "按 Ctrl+Shift 時 Ctrl+3 不成立");
            Check(cs3.ModifiersMatch(true, true, false), "按 Ctrl+Shift 時 Ctrl+Shift+3 成立");
            Check(!cs3.ModifiersMatch(true, false, false), "只按 Ctrl 時 Ctrl+Shift+3 不成立");
            Check(!c3.ModifiersMatch(true, false, true), "多按了 Alt 時 Ctrl+3 不成立");
            Check(!P("3", out _).ModifiersMatch(true, false, false), "按著 Ctrl 時單按的 3 不成立（工具箱照常）");
        }

        /// <summary>
        /// 遊戲按鍵綁定的預設值（正式版 KeyBindHelper 的清單：id 與預設的 KeyCode 名稱），模擬 mod 裡的 Settings.GameBindings。
        /// </summary>
        static List<(string id, string key)> GameDefaults() => new List<(string id, string key)>
        {
            ("rotate_cw", "E"), ("rotate_ccw", "Q"), ("flip_item", "F"), ("reset_orientation", "R"), ("trash_item", "Delete"),
            ("sort_menu", "S"), ("quick_move_inventory", "LeftControl"), ("quick_move_showcase", "LeftShift"),
            ("quick_move_storage", "LeftAlt"), ("pin_mode", "P"), ("open_options", "K"), ("control_hints", "O"),
            ("advance_dialogue", "Space"),
        }.Concat(Enumerable.Range(1, 9).Select(i => ("toolbox_slot_" + i, "Alpha" + i))).ToList();

        static IEnumerable<(string, int, bool, string)> Defaults() =>
            Rules.AllEntries().Select(e => (e.entry, e.group, e.save, Rules.DefaultKey(e.group, e.save)));

        static void Keymaps()
        {
            var map = Keymap.Build(Defaults(), Resolve, GameDefaults());
            Eq(map.Warnings.Count, 0, "預設按鍵沒有警告");
            Eq(map.Bindings.Count, 18, "預設 18 個按鍵（群組 1～9 各兩個，10～20 空白）");
            var g9 = map.Bindings.Where(b => b.Group == 9).ToList();
            Check(g9.Any(b => !b.Save && b.Key.Display() == "Ctrl+9") && g9.Any(b => b.Save && b.Key.Display() == "Ctrl+Shift+9"), "群組 9 是 Ctrl+9／Ctrl+Shift+9");
            Check(!map.Bindings.Any(b => b.Group >= 10), "群組 10～20 預設沒有按鍵");
            Check(!map.Bindings.Any(b => b.Key.Key == "Alpha0"), "預設不用 0（Ctrl+Shift+0 在有些電腦進不到遊戲）");
            Eq(map.Bindings[0].Entry, "Group1Recall", "照設定檔的順序");

            // 同一個鍵設給兩個動作：前面的有效
            var custom = Defaults().ToList();
            custom[2] = ("Group2Recall", 2, false, "ctrl+1"); // 和 Group1Recall 一樣
            custom[22] = ("Group12Recall", 12, false, "F12");
            custom[23] = ("Group12Save", 12, true, "Ctrl+Nope");
            map = Keymap.Build(custom, Resolve, GameDefaults());
            Check(map.Bindings.Count(b => b.Key.ToString() == "Ctrl+Alpha1") == 1, "重複的鍵只留一個");
            Check(map.Bindings.Any(b => b.Entry == "Group1Recall" && b.Key.ToString() == "Ctrl+Alpha1"), "重複時前面的（群組 1）有效");
            Check(!map.Bindings.Any(b => b.Entry == "Group2Recall"), "重複時後面的（群組 2 叫出）不使用");
            Check(map.Warnings.Any(w => w.Contains("Group2Recall") && w.Contains("Group1Recall")), "重複時警告兩個設定的名稱");
            Check(map.Bindings.Any(b => b.Entry == "Group12Recall" && b.Key.Key == "F12"), "群組 12 可以填 F12");
            Check(!map.Bindings.Any(b => b.Entry == "Group12Save") && map.Warnings.Any(w => w.Contains("Group12Save")), "寫錯的不使用並警告");
            Eq(map.Warnings.Count, 2, "只有兩句警告（重複、寫錯）");

            // Strg 寫的和 Ctrl 寫的算同一個鍵（撞鍵檢查照正式寫法）
            var strg = Defaults().ToList();
            strg[4] = ("Group3Recall", 3, false, "Strg+1"); // 和 Group1Recall 的 Ctrl+1 一樣
            map = Keymap.Build(strg, Resolve, GameDefaults());
            Check(!map.Bindings.Any(b => b.Entry == "Group3Recall") && map.Warnings.Any(w => w.Contains("Group3Recall") && w.Contains("Group1Recall")),
                "Strg+1 和 Ctrl+1 算同一個鍵：後面的不使用並警告");

            // 遊戲自己不看修飾鍵就讀的鍵：照用，但警告（工具箱的數字、操作提示的 O 由 mod 擋，不警告）
            var game = Defaults().ToList();
            game[0] = ("Group1Recall", 1, false, "Ctrl+Delete");
            game[1] = ("Group1Save", 1, true, "Ctrl+Shift+O");
            game[2] = ("Group2Recall", 2, false, "Num5");
            map = Keymap.Build(game, Resolve, GameDefaults());
            Check(map.Bindings.Any(b => b.Entry == "Group1Recall" && b.Key.Key == "Delete"), "設成 Delete 照用");
            Check(map.Warnings.Any(w => w.Contains("Group1Recall") && w.Contains("垃圾桶") && w.Contains("trash_item")), "設成 Delete 警告會丟東西（寫出按鍵綁定的 id）");
            Check(map.Warnings.Any(w => w.Contains("Group2Recall") && w.Contains("電話")), "設成小鍵盤數字警告電話撥號");
            Check(!map.Warnings.Any(w => w.Contains("Group1Save")), "O 由 mod 擋，不警告");
            Eq(map.Warnings.Count, 2, "預設的數字鍵（工具箱）不警告");

            // 玩家在遊戲的選項改了鍵：照目前綁的鍵警告，原本的鍵不再警告
            var rebound = GameDefaults().Select(b => b.id == "trash_item" ? (b.id, "F5") : b).ToList();
            var f5 = Defaults().ToList();
            f5[0] = ("Group1Recall", 1, false, "F5");
            f5[1] = ("Group1Save", 1, true, "Ctrl+Delete");
            map = Keymap.Build(f5, Resolve, rebound);
            Check(map.Warnings.Any(w => w.Contains("Group1Recall") && w.Contains("垃圾桶")), "丟垃圾改成 F5：設成 F5 的群組警告");
            Check(!map.Warnings.Any(w => w.Contains("Group1Save")), "丟垃圾改成 F5：Delete 不再警告");
            map = Keymap.Build(f5, Resolve, null);
            Eq(map.Warnings.Count, 0, "讀不到遊戲的綁定時不比（只少了警告）");
        }

        // ── 規則 ──

        static void RulesTest()
        {
            Eq(Rules.GroupCount, 20, "20 組");
            Eq(Rules.DefaultKey(1, false), "Ctrl+1", "群組 1 叫出");
            Eq(Rules.DefaultKey(1, true), "Ctrl+Shift+1", "群組 1 儲存");
            Eq(Rules.DefaultKey(9, false), "Ctrl+9", "群組 9 叫出");
            Eq(Rules.DefaultKey(9, true), "Ctrl+Shift+9", "群組 9 儲存");
            Eq(Rules.DefaultKey(10, false), "", "群組 10 預設空白");
            Eq(Rules.DefaultKey(10, true), "", "群組 10 儲存預設空白");
            Eq(Rules.DefaultKey(11, false), "", "群組 11 預設空白");
            Eq(Rules.DefaultKey(12, true), "", "群組 12 預設空白");
            Eq(Rules.DefaultKey(20, false), "", "群組 20 預設空白");
            var all = Rules.AllEntries().ToList();
            Eq(all.Count, 40, "40 個設定");
            Eq(all[0].entry, "Group1Recall", "第一個是群組 1 叫出");
            Eq(all[1].entry, "Group1Save", "第二個是群組 1 儲存");
            Eq(all[23].entry, "Group12Save", "第 24 個是群組 12 儲存");
            Eq(all[39].entry, "Group20Save", "最後是群組 20 儲存");
            Eq(all.Select(a => a.entry).Distinct().Count(), 40, "設定名稱不重複");

            // 叫出時關哪些
            var group = new HashSet<int> { 10, 20, -102 };
            var locked = new HashSet<int> { 30, 20 };
            Check(Rules.ShouldCloseOnRecall(40, group, locked), "不在群組、沒鎖：關");
            Check(!Rules.ShouldCloseOnRecall(10, group, locked), "在群組：不關");
            Check(!Rules.ShouldCloseOnRecall(-102, group, locked), "固定設施在群組：不關");
            Check(!Rules.ShouldCloseOnRecall(30, group, locked), "一鍵關窗鎖住：不關");
            Check(!Rules.ShouldCloseOnRecall(20, group, locked), "在群組又鎖住：不關");
            Check(Rules.ShouldCloseOnRecall(-101, group, locked), "固定設施不在群組：關");
            Check(Rules.ShouldCloseOnRecall(0, new HashSet<int> { 0 }, new HashSet<int> { 0 }), "還沒發編號的物品一定不在群組、也沒鎖過：關");

            // 遊戲也用的鍵（正式版：按鍵綁定＋寫死的 Esc、T、小鍵盤數字）
            var gd = GameDefaults();
            Check(Rules.GameKeyUse("Escape", gd) != null && Rules.GameKeyUse("T", gd) != null, "遊戲寫死的 Esc、T");
            Check(Rules.GameKeyUse("Escape", null) != null && Rules.GameKeyUse("T", null) != null, "寫死的不看遊戲的綁定");
            Check(Rules.GameKeyUse("Keypad0", gd) != null && Rules.GameKeyUse("Keypad9", null) != null, "小鍵盤數字是電話");
            foreach (var k in new[] { "Space", "P", "K", "Delete", "E", "Q", "F", "R", "S" })
                Check(Rules.GameKeyUse(k, gd) != null, $"遊戲預設綁定的 {k} 算");
            Check(Rules.GameKeyUse("Space", gd).Contains("對話") && Rules.GameKeyUse("P", gd).Contains("圖釘") && Rules.GameKeyUse("K", gd).Contains("選項"),
                  "用途照正式版：空白鍵對話、P 圖釘、K 選項");
            Check(Rules.GameKeyUse("Alpha1", gd) == null && Rules.GameKeyUse("Alpha9", gd) == null, "工具箱的數字由 mod 擋，不算");
            Check(Rules.GameKeyUse("O", gd) == null, "操作提示的鍵由 mod 擋，不算");
            Check(Rules.GameKeyUse("Alpha0", gd) == null, "上排 0 正式版沒有人用");
            Check(Rules.GameKeyUse("F9", gd) == null && Rules.GameKeyUse("KeypadEnter", gd) == null && Rules.GameKeyUse("Backspace", gd) == null, "F9、小鍵盤 Enter、Backspace 不算");
            Check(Rules.GameKeyUse("P", null) == null, "沒有遊戲的綁定時 P 不算（Demo 的「P 開選項」拿掉了）");
            Check(Rules.GameKeyUse("F6", new List<(string, string)> { ("some_new_binding", "F6") }).Contains("some_new_binding"), "不認得的綁定照 id 寫");
            var twice = new List<(string, string)> { ("rotate_cw", "G"), ("flip_item", "G") };
            var both = Rules.GameKeyUse("G", twice);
            Check(both.Contains("旋轉") && both.Contains("翻轉"), "同一個鍵綁了兩個功能：兩個都寫");
            Check(Rules.GameKeyUse("", gd) == null && Rules.GameKeyUse(null, gd) == null, "空的不算");

            // 操作提示讓開：主要的鍵等於操作提示目前綁的鍵（預設 O，玩家可以改）
            Check(Rules.BlocksControlHints("O", "O"), "主要的鍵是 O、操作提示是 O：讓開");
            Check(!Rules.BlocksControlHints("Alpha0", "O"), "上排 0 正式版不再開關操作提示：不用讓");
            Check(Rules.BlocksControlHints("F5", "F5"), "操作提示改成 F5、群組用 F5：讓開");
            Check(!Rules.BlocksControlHints("O", "F5"), "操作提示改成 F5、群組用 O：不用讓");
            Check(!Rules.BlocksControlHints("O", "None") && !Rules.BlocksControlHints("O", null) && !Rules.BlocksControlHints(null, "O"), "沒綁或沒有鍵：不用讓");

            Check(Rules.IsStale(101, 100), "大於計數器的編號不算數");
            Check(!Rules.IsStale(100, 100), "等於計數器的編號算數");
            Check(!Rules.IsStale(-102, 0), "固定設施的負數編號不受影響");
        }

        // ── 一鍵關窗的鎖 ──

        static void Locks()
        {
            // 一鍵關窗 1.0.0 寫的格式（LockRecord）
            const string json = "{\n  \"version\": 1,\n  \"slot\": 9,\n  \"runId\": \"abc\",\n  \"locked\": [\n    9992,\n    -102\n  ]\n}";
            var set = CloseAllWindowsLocks.Parse(json, "abc");
            Check(set.SetEquals(new[] { 9992, -102 }), "讀得到鎖住的編號（含固定設施）");
            Eq(CloseAllWindowsLocks.Parse(json, "other").Count, 0, "別場遊戲的鎖不算");
            Eq(CloseAllWindowsLocks.Parse("{ broken", "abc").Count, 0, "壞掉的檔當成沒有鎖");
            Eq(CloseAllWindowsLocks.Parse("{\"runId\":\"abc\"}", "abc").Count, 0, "沒有 locked 欄位當成沒有鎖");
            Eq(CloseAllWindowsLocks.Parse("", "abc").Count, 0, "空的檔當成沒有鎖");
            Eq(CloseAllWindowsLocks.Parse("null", "abc").Count, 0, "內容是 null 當成沒有鎖");
            // 讀檔的函式（遊戲裡是 ModHelper.ReadModDataFileText("dbfoxtw.close-all-windows", 檔名)），這裡用記憶體
            var files = new Dictionary<string, string>();
            var asked = new List<string>();
            Func<string, string> read = name => { asked.Add(name); return files.TryGetValue(name, out var t) ? t : null; };
            Eq(CloseAllWindowsLocks.Read(read, 9, "abc").Count, 0, "沒有檔（一鍵關窗沒鎖過）當成沒有鎖");
            Eq(asked.LastOrDefault(), "slot_9.json", "讀的是 slot_9.json");
            files["slot_9.json"] = json;
            Check(CloseAllWindowsLocks.Read(read, 9, "abc").Contains(9992), "從 slot_9.json 讀");
            Eq(CloseAllWindowsLocks.Read(read, 3, "abc").Count, 0, "別的槽沒有檔：沒有鎖");
            Eq(CloseAllWindowsLocks.Read(_ => throw new System.IO.IOException("鎖住了"), 9, "abc").Count, 0, "讀不了當成沒有鎖");
            Check(files.Count == 1 && files["slot_9.json"] == json, "讀鎖不改寫一鍵關窗的檔");
            // 一鍵關窗 2.0.0（Newtonsoft）寫的檔，多了不認得的欄位
            Check(CloseAllWindowsLocks.Parse("{\"version\":1,\"slot\":9,\"runId\":\"abc\",\"locked\":[5],\"future\":{\"x\":1}}", "abc").Contains(5), "有不認得的欄位也讀得到");
        }

        // ── 多選與拖物品時能不能動作（Workshop 留言：選好物品後要能叫出另一組） ──

        /// <summary>
        /// Rules.DragBlockReason 的每一列（hasSelection、groupDragging、mouseHeld、draggingItem），叫出與儲存各測一次。
        /// 遊戲的多選狀態對應：Idle＝沒有選取；PendingBand／Banding／PendingGroupDrag＝有選取、不是拖一組、按著；
        /// Selected＝有選取、沒按著；GroupDragging＝拖一組（正常一定按著，沒按著的那一幀遊戲接著就重設）。
        /// </summary>
        static void DragRules()
        {
            void Case(string what, bool sel, bool group, bool held, bool item, bool recallOk, bool saveOk)
            {
                Eq(Rules.DragBlockReason(sel, group, held, item, false) == null, recallOk, $"{what}：叫出{(recallOk ? "照常" : "不動作")}");
                Eq(Rules.DragBlockReason(sel, group, held, item, true) == null, saveOk, $"{what}：儲存{(saveOk ? "照常" : "不動作")}");
            }
            Case("沒有選取、沒拖東西", false, false, false, false, true, true);
            Case("沒有選取、按著滑鼠（點東西）", false, false, true, false, true, true);
            Case("拉框、準備拉框、準備拖一組（按著）", true, false, true, false, false, false);
            Case("選好、放開（Selected）", true, false, false, false, true, true);
            Case("拖一組", true, true, true, false, true, false);
            Case("拖一組、滑鼠剛放開的那一幀", true, true, false, false, true, false);
            Case("拖單一物品", false, false, true, true, true, false);
            Case("拖單一物品、滑鼠剛放開的那一幀", false, false, false, true, true, false);
            Case("拉框中又在拖單一物品（不該同時發生，照拉框擋）", true, false, true, true, false, false);
            Check(Rules.DragBlockReason(true, false, true, false, false).Contains("框選"), "拉框不動作的原因寫框選");
            Check(Rules.DragBlockReason(false, false, true, true, true).Contains("不儲存"), "拖著時儲存不動作的原因寫不儲存");

            // 打開群組清單：拉框、準備拖時和叫出一樣不動作；拖著單一物品或一組時也不開（點清單時東西會被放掉）
            void ListCase(string what, bool sel, bool group, bool held, bool item, bool ok) =>
                Eq(Rules.DragBlockReason(sel, group, held, item, KeyAction.List) == null, ok, $"{what}：群組清單{(ok ? "照常開" : "不開")}");
            ListCase("沒有選取、沒拖東西", false, false, false, false, true);
            ListCase("拉框、準備拉框、準備拖一組（按著）", true, false, true, false, false);
            ListCase("選好、放開（Selected）", true, false, false, false, true);
            ListCase("拖一組", true, true, true, false, false);
            ListCase("拖單一物品", false, false, true, true, false);
            ListCase("拖單一物品、滑鼠剛放開的那一幀", false, false, false, true, false);
            Check(Rules.DragBlockReason(false, false, true, true, KeyAction.List).Contains("清單"), "拖著時不開清單的原因寫清單");
            // bool 的舊寫法和 KeyAction 的一樣（叫出、儲存）
            foreach (var (sel, grp, held, item) in new[] { (false, false, false, false), (true, false, true, false), (true, false, false, false), (true, true, true, false), (false, false, true, true) })
            {
                Eq(Rules.DragBlockReason(sel, grp, held, item, false), Rules.DragBlockReason(sel, grp, held, item, KeyAction.Recall), $"叫出：bool 與 KeyAction 一樣（{sel},{grp},{held},{item}）");
                Eq(Rules.DragBlockReason(sel, grp, held, item, true), Rules.DragBlockReason(sel, grp, held, item, KeyAction.Save), $"儲存：bool 與 KeyAction 一樣（{sel},{grp},{held},{item}）");
            }
        }

        // ── 再按一次 ──

        static void Repeat()
        {
            // 設定的值（下拉選單的字串）
            Eq(Rules.ParseRepeat("Rearrange"), RepeatMode.Rearrange, "Rearrange＝重新排好");
            Eq(Rules.ParseRepeat("Close if all open"), RepeatMode.CloseIfAllOpen, "Close if all open＝全開就關");
            Eq(Rules.ParseRepeat("Close if unmoved"), RepeatMode.CloseIfUnmoved, "Close if unmoved＝沒動才關");
            Eq(Rules.ParseRepeat(null), RepeatMode.CloseIfAllOpen, "沒有值：預設全開就關");
            Eq(Rules.ParseRepeat("別的"), RepeatMode.CloseIfAllOpen, "不認得的值：預設全開就關");
            Eq(Rules.RepeatDefault, "Close if all open", "預設是全開就關");
            Check(Rules.RepeatChoices.SequenceEqual(new[] { "Rearrange", "Close if all open", "Close if unmoved" }), "下拉選單三個選項、順序");
            Check(Rules.RepeatChoices.Contains(Rules.RepeatDefault), "預設值在選項裡（不然遊戲會一直換回預設）");

            (int, (float, float)?) Open(int id, float x, float y) => (id, (x, y));
            (int, (float, float)?) Closed(int id) => (id, null);
            var allOpen = new List<(int, (float, float)?)> { Open(10, 100, -50), Open(-102, 300, 20) };
            var oneClosed = new List<(int, (float, float)?)> { Open(10, 100, -50), Closed(-102) };
            var rec = new Dictionary<int, (float, float)> { [10] = (100, -50), [-102] = (300, 20) };

            // 重新排好：永遠照常叫出
            Check(!Rules.ShouldCloseOnRepeat(RepeatMode.Rearrange, allOpen, rec), "重新排好：全開也不關");
            // 全開就關
            Check(Rules.ShouldCloseOnRepeat(RepeatMode.CloseIfAllOpen, allOpen, null), "全開就關：全部開著就關（不需要叫出後的位置）");
            Check(Rules.ShouldCloseOnRepeat(RepeatMode.CloseIfAllOpen, new List<(int, (float, float)?)> { Open(10, 900, 900), Open(-102, -900, 0) }, rec), "全開就關：位置動過也關");
            Check(!Rules.ShouldCloseOnRepeat(RepeatMode.CloseIfAllOpen, oneClosed, rec), "全開就關：少了一個就照常叫出");
            Check(!Rules.ShouldCloseOnRepeat(RepeatMode.CloseIfAllOpen, new List<(int, (float, float)?)>(), rec), "沒有找得到的視窗：不關（只提示）");
            Check(Rules.ShouldCloseOnRepeat(RepeatMode.CloseIfAllOpen, new List<(int, (float, float)?)> { Open(10, 0, 0) }, null), "全開就關：一個視窗的組，開著就關");
            // 沒動才關
            Check(Rules.ShouldCloseOnRepeat(RepeatMode.CloseIfUnmoved, allOpen, rec), "沒動才關：全開、位置和叫出後一樣：關");
            Check(!Rules.ShouldCloseOnRepeat(RepeatMode.CloseIfUnmoved, allOpen, null), "沒動才關：沒有叫出後的位置（還沒叫出過、讀檔後）：當作動過");
            Check(!Rules.ShouldCloseOnRepeat(RepeatMode.CloseIfUnmoved, oneClosed, rec), "沒動才關：少了一個：照常叫出");
            float t = Rules.UnmovedTolerance;
            Check(Rules.ShouldCloseOnRepeat(RepeatMode.CloseIfUnmoved, new List<(int, (float, float)?)> { Open(10, 100 + t, -50 - t), Open(-102, 300 - t, 20 + t) }, rec), $"沒動才關：兩個方向都差 {t} 以內不算動過");
            Check(!Rules.ShouldCloseOnRepeat(RepeatMode.CloseIfUnmoved, new List<(int, (float, float)?)> { Open(10, 100 + t + 0.5f, -50), Open(-102, 300, 20) }, rec), "沒動才關：x 差超過容差算動過");
            Check(!Rules.ShouldCloseOnRepeat(RepeatMode.CloseIfUnmoved, new List<(int, (float, float)?)> { Open(10, 100, -50), Open(-102, 300, 20 - t - 1) }, rec), "沒動才關：y 差超過容差算動過");
            Check(!Rules.ShouldCloseOnRepeat(RepeatMode.CloseIfUnmoved, new List<(int, (float, float)?)> { Open(10, 100, -50), Open(-102, 300, 20), Open(77, 0, 0) }, rec), "沒動才關：叫出後的位置裡沒有的視窗（叫出時沒開起來）算動過");
            Check(Rules.ShouldCloseOnRepeat(RepeatMode.CloseIfUnmoved, new List<(int, (float, float)?)> { Open(10, 100, -50) }, rec), "沒動才關：紀錄裡多的不影響（找不到的不算在內）");
            Check(t >= 1f && t <= 8f, $"容差 {t} 是幾個單位（拖動一點點不算、明顯挪過算）");

            // 再按一次關掉時，鎖住的關不關
            var locked = new HashSet<int> { 10 };
            Check(Rules.ShouldCloseOnRepeatClose(10, true, locked), "也關鎖住的（預設開）：鎖住的也關");
            Check(!Rules.ShouldCloseOnRepeatClose(10, false, locked), "也關鎖住的關著：鎖住的留著");
            Check(Rules.ShouldCloseOnRepeatClose(-102, false, locked), "也關鎖住的關著：沒鎖的照關");
            Check(Rules.ShouldCloseOnRepeatClose(10, false, new HashSet<int>()), "也關鎖住的關著、一鍵關窗沒在跑或顯示鎖頭關著（沒有鎖）：照關");
            Check(Rules.ShouldCloseOnRepeatClose(0, false, new HashSet<int> { 0 }), "還沒發編號的物品不可能鎖過：照關");
            Check(Rules.ShouldCloseOnRepeatClose(10, false, null), "鎖的集合是 null：照關");

            // 一鍵關窗的「顯示鎖頭」：它的 ModConfig 裡 ShowLocks 的值
            Check(Rules.CloseAllWindowsShowsLocks(true), "顯示鎖頭開：鎖算數");
            Check(!Rules.CloseAllWindowsShowsLocks(false), "顯示鎖頭關：當作沒有鎖");
            Check(Rules.CloseAllWindowsShowsLocks(null), "一鍵關窗 2.0.0 沒有這個設定：鎖照樣算數");
            Check(Rules.CloseAllWindowsShowsLocks("false"), "不是布林（不認得的）：鎖照樣算數");
        }

        // ── 給視窗分頁看的記號 ──

        static void Marker()
        {
            Eq(Rules.RecallMarkerName(12345), "WindowGroups_Recalled:12345", "記號的名字＝開頭＋這一幀的編號（視窗分頁照這個格式讀）");
            Check(Rules.RecallMarkerName(7).StartsWith(Rules.RecallMarkerPrefix, StringComparison.Ordinal), "記號的名字以約定的開頭開始");
            Eq(Rules.RecallMarkerPrefix, "WindowGroups_Recalled:", "約定的開頭（和視窗分頁的 Rules.RecallMarkerPrefix 一樣）");
        }

        // ── 提示文字 ──

        static void Texts()
        {
            var en = LangTexts.For(Lang.En);
            Eq(en.Saved(3, 5), "Window group 3 saved (5 windows)", "英文：已儲存");
            Eq(en.Saved(3, 1), "Window group 3 saved (1 window)", "英文：1 個視窗用單數");
            Eq(en.Cleared(10), "Window group 10 cleared", "英文：已清空（群組 10 顯示 10）");
            Eq(en.Empty(4), "Window group 4 is empty", "英文：是空的");
            Eq(en.Skipped(3, 2, 0), "Window group 3: 2 not found", "英文：找不到");
            Eq(en.Skipped(3, 0, 1), "Window group 3: 1 can't be opened", "英文：打不開");
            Eq(en.Skipped(3, 2, 1), "Window group 3: 2 not found, 1 can't be opened", "英文：找不到又打不開");
            var zht = LangTexts.For(Lang.ZhHant);
            var zhs = LangTexts.For(Lang.ZhHans);
            Eq(zht.Saved(3, 5), "視窗群組 3 已儲存（5 個視窗）", "繁中：已儲存（和示意圖的字一樣）");
            Eq(zht.Cleared(3), "視窗群組 3 已清空", "繁中：已清空");
            Eq(zht.Empty(3), "視窗群組 3 是空的", "繁中：是空的");
            Eq(zht.Skipped(3, 2, 0), "視窗群組 3：2 個找不到", "繁中：找不到");
            Eq(zht.Skipped(3, 0, 1), "視窗群組 3：1 個打不開", "繁中：打不開");
            Eq(zht.Skipped(3, 2, 1), "視窗群組 3：2 個找不到、1 個打不開", "繁中：找不到又打不開");
            Eq(zhs.Skipped(3, 2, 1), "窗口组 3：2 个找不到、1 个打不开", "簡中：找不到又打不開");
            Eq(zhs.Saved(3, 5), "窗口组 3 已保存（5 个窗口）", "簡中：已儲存");
            Check(!zht.Saved(1, 2).Contains("窗口") && !zht.Skipped(1, 2, 1).Contains("个"), "繁中字串沒有簡體字");

            // mod 設定視窗的標籤與說明
            Eq(en.ConfigLabel(3, false), "Group 3: recall", "英文：叫出的標籤");
            Eq(en.ConfigLabel(12, true), "Group 12: save", "英文：儲存的標籤");
            Eq(zht.ConfigLabel(3, false), "視窗群組 3：叫出", "繁中：叫出的標籤");
            Eq(zhs.ConfigLabel(3, true), "窗口组 3：保存", "簡中：儲存的標籤");
            foreach (var lang in new[] { Lang.En, Lang.ZhHans, Lang.ZhHant })
            {
                var st = LangTexts.For(lang);
                foreach (var save in new[] { false, true })
                {
                    var tip = st.ConfigTip(7, save);
                    Check(tip.Contains("7"), $"{lang} 說明寫出群組編號");
                    Check(tip.Contains(save ? "Ctrl+Shift+3" : "Ctrl+3") && tip.Contains("F5"), $"{lang} 說明的例子照 Demo");
                    Check(!tip.Contains("F12") && !tip.Contains("+0"), $"{lang} 說明不舉 F12、0");
                }
            }
            Check(!zht.ConfigTip(1, true).Contains("窗口") && !zht.ConfigTip(1, false).Contains("这"), "繁中說明沒有簡體字");

            // 2.1.0 的三個設定（標籤要短，使用者 2026-11-03 定「也關鎖住的」）
            Eq(zht.CloseLockedLabel, "也關鎖住的", "繁中：也關鎖住的");
            Eq(zhs.CloseLockedLabel, "也关锁住的", "簡中：也关锁住的");
            Eq(en.CloseLockedLabel, "Close locked too", "英文：Close locked too");
            Eq(zht.RepeatLabel, "再按一次", "繁中：再按一次");
            Eq(zhs.RepeatLabel, "再按一次", "簡中：再按一次");
            Eq(en.RepeatLabel, "Press again", "英文：Press again");
            Eq(zht.TabsLabel, "也記儲物分頁", "繁中：也記儲物分頁（繁中 mod 對儲物標籤頁的譯名）");
            Eq(zhs.TabsLabel, "也记储物标签页", "簡中：也记储物标签页（遊戲的叫法）");
            Eq(en.TabsLabel, "Remember storage tabs", "英文：Remember storage tabs（遊戲的叫法）");
            foreach (var lang in new[] { Lang.En, Lang.ZhHans, Lang.ZhHant })
            {
                var st = LangTexts.For(lang);
                foreach (var choice in Rules.RepeatChoices)
                    Check(st.RepeatTip.Contains(choice), $"{lang}「再按一次」的說明寫出選項 {choice}");
                Check(st.CloseLockedTip.Contains("Close if all open") && st.CloseLockedTip.Contains("Close if unmoved"), $"{lang}「也關鎖住的」說明寫出有作用的兩個選項");
                Check(st.RepeatLabel.Length <= 12 && st.CloseLockedLabel.Length <= 16 && st.TabsLabel.Length <= 21, $"{lang} 標籤夠短");
            }
            Check(zht.RepeatTip.Contains("全開就關") && zht.RepeatTip.Contains("沒動才關") && zht.RepeatTip.Contains("重新排好"), "繁中說明有中文對照");
            Check(zhs.RepeatTip.Contains("全开就关") && zhs.RepeatTip.Contains("没动才关") && zhs.RepeatTip.Contains("重新排好"), "簡中說明有中文對照");
            foreach (var txt in new[] { zht.RepeatTip, zht.CloseLockedTip, zht.TabsTip, zht.RepeatLabel, zht.CloseLockedLabel, zht.TabsLabel })
                Check(!txt.Contains("窗口") && !txt.Contains("这") && !txt.Contains("关") && !txt.Contains("开") && !txt.Contains("记"), $"繁中新設定的文字沒有簡體字：{txt}");
        }

        // ── 資料檔 ──

        static void Store()
        {
            // 檔案放在哪裡由 GroupStore 收的兩個函式決定（遊戲裡是 ModHelper 的 ModData），這裡用記憶體
            var files = new Dictionary<string, string>();
            var warnings = new List<string>();
            var store = new GroupStore(name => files.TryGetValue(name, out var t) ? t : null, (name, text) => files[name] = text, warnings.Add);

            var r = store.Load(2, "run-a");
            Eq(r.Get(3).Count, 0, "沒有檔案時是空的");
            Eq(GroupStore.FileName(2), "slot_2.json", "檔名");
            r.Set(3, new[]
            {
                new WindowEntry { Id = 101, X = -120.5f, Y = 80f, Title = "工具箱" },
                new WindowEntry { Id = -102, X = 300f, Y = -40f, Title = "垃圾桶" },
                new WindowEntry { Id = 101, X = 0f, Y = 0f, Title = "重複" },
            });
            Eq(r.Get(3).Count, 2, "同一個編號只留第一個");
            r.Set(1, new[] { new WindowEntry { Id = 7, X = 1f, Y = 2f } });
            store.Save(r);
            Check(files.ContainsKey("slot_2.json"), "寫成 slot_2.json");
            Check(files["slot_2.json"].Contains("工具箱"), "中文標題照原樣寫（不跳脫成 \\u）");

            // 格式和 Demo 一樣：欄位名稱 version、slot、runId、groups；視窗的 id、x、y、title；沒有標題的不寫 title
            var json = JObject.Parse(files["slot_2.json"]);
            Check(json.Properties().Select(p => p.Name).SequenceEqual(new[] { "version", "slot", "runId", "groups" }), $"欄位名稱與順序：{string.Join(",", json.Properties().Select(p => p.Name))}");
            var w0 = (JObject)json["groups"]["3"][0];
            Check(w0.Properties().Select(p => p.Name).SequenceEqual(new[] { "id", "x", "y", "title" }), $"視窗的欄位：{string.Join(",", w0.Properties().Select(p => p.Name))}");
            Check(((JObject)json["groups"]["1"][0]).Property("title") == null, "沒有標題的不寫 title");

            var back = store.Load(2, "run-a");
            var g3 = back.Get(3);
            Eq(g3.Count, 2, "讀回來 2 個");
            Check(g3[0].Id == 101 && g3[1].Id == -102, "上下順序不變（下面的先）");
            Check(g3[0].X == -120.5f && g3[0].Y == 80f, "位置讀回來一樣（含小數、負數）");
            Eq(g3[1].Title, "垃圾桶", "標題讀回來一樣");
            Eq(back.Get(1).Count, 1, "別組也在");

            // Demo（MelonLoader 版，System.Text.Json）寫的檔照樣讀得到（Demo 的群組不搬，這裡只確認格式相同）
            files["slot_4.json"] = "{\n  \"version\": 1,\n  \"slot\": 4,\n  \"runId\": \"run-d\",\n  \"groups\": {\n    \"2\": [\n      {\n        \"id\": 2685,\n        \"x\": -320,\n        \"y\": 140.5,\n        \"title\": \"箱子\"\n      }\n    ]\n  }\n}";
            var demo = store.Load(4, "run-d").Get(2);
            Check(demo.Count == 1 && demo[0].Id == 2685 && demo[0].X == -320f && demo[0].Y == 140.5f && demo[0].Title == "箱子", "讀得到 Demo 格式的檔");

            Check(back.Clear(1), "清空有東西的組回傳 true");
            Eq(back.Get(1).Count, 0, "清空後是空的");
            Check(!back.Clear(1), "清空空的組回傳 false");
            Check(!back.Clear(5), "清空沒存過的組回傳 false");

            // 讀檔後丟掉「存檔裡還沒發過」的編號
            back.Set(4, new[] { new WindowEntry { Id = 50 }, new WindowEntry { Id = 150 }, new WindowEntry { Id = -103 } });
            Eq(back.PruneStale(100), 2, "群組 3 的 101 與群組 4 的 150 被丟掉");
            Check(back.Get(4).Select(e => e.Id).SequenceEqual(new[] { 50, -103 }), "留下的照原本順序");
            Check(back.Get(3).Select(e => e.Id).SequenceEqual(new[] { -102 }), "固定設施留著");

            // 別場遊戲（同一槽開了新遊戲）
            Eq(store.Load(2, "run-b").Get(3).Count, 0, "別場遊戲的群組不算");
            Eq(store.Load(2, "run-b").RunId, "run-b", "換成新的一場");

            // 不認得的欄位保留（新版 mod 加的，換回舊版時不丟）
            files["slot_2.json"] = "{\"version\":1,\"slot\":2,\"runId\":\"run-a\",\"future\":{\"a\":1},\"groups\":{\"6\":[{\"id\":9,\"x\":1,\"y\":2,\"size\":[3,4]}]}}";
            var fut = store.Load(2, "run-a");
            Eq(fut.Get(6).Count, 1, "讀得懂有多餘欄位的檔");
            store.Save(fut);
            var text = files["slot_2.json"];
            Check(text.Contains("future") && text.Contains("size"), "不認得的欄位（最外層與視窗裡）寫回去還在");

            // 讀檔丟例外（ModHelper 讀不了）：2.6.1 起回傳 null（不改用新的一份）、Load 自己不警告（Groups.Record 記）、不寫任何檔
            var throwing = new GroupStore(_ => throw new System.IO.IOException("鎖住了"), (n, t) => files[n] = t, warnings.Add);
            warnings.Clear();
            int before = files.Count;
            Check(throwing.Load(8, "r", out var throwErr) == null && throwErr == "鎖住了", "讀不了：回傳 null、readError 是例外的訊息");
            Check(throwing.Load(8, "r") == null, "讀不了：兩個參數的 Load 也是 null");
            Check(warnings.Count == 0 && files.Count == before && !files.ContainsKey("slot_8.json.bad"), "讀不了：Load 自己不警告、不寫任何檔");

            // 壞掉的檔：改用新的、原內容備份成 .bad、警告；原檔不動（下次存的時候才蓋掉）
            const string broken = "{ not json";
            files["slot_2.json"] = broken;
            warnings.Clear();
            var bad = store.Load(2, "run-a");
            Eq(bad.Get(6).Count, 0, "壞掉的檔改用新的一份");
            Check(files.TryGetValue("slot_2.json.bad", out var backup) && backup == broken, "壞掉的檔：原內容備份成 .bad");
            Check(files["slot_2.json"] == broken, "壞掉的檔：原檔不動");
            Eq(warnings.Count, 1, "壞掉時警告一次");
            files["slot_2.json"] = "null";
            Eq(store.Load(2, "run-a").Groups.Count, 0, "內容是 null 也改用新的一份");
        }

        /// <summary>
        /// 2.6.1 起群組檔讀不了時不動作、不寫回（GPT 整個審查 #2、#6；照視窗分頁 2.8.1）：讀檔丟例外、讀回 null 但檔案其實在
        /// （或列不出清單）、內容壞了而 .bad 寫不進去，都回傳 null、readError 寫原因（去掉路徑），不寫任何檔；之後讀得到時原本的群組還在。
        /// </summary>
        static void StoreReadErrors()
        {
            const string root = "C:/Users/Bob/AppData/LocalLow/Questing Goose Studio/Probably Stolen";
            const string full = @"C:\Users\Bob\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModData\dbfoxtw_window-groups\";
            var files = new Dictionary<string, string>();
            var warnings = new List<string>();
            const string original = "{\"version\":1,\"slot\":3,\"runId\":\"run-a\",\"groups\":{\"2\":[{\"id\":40,\"x\":1,\"y\":2}]},\"names\":{\"2\":\"倉庫\"}}";
            files["slot_3.json"] = original;

            // 讀不了 → 之後讀得到：原本的組還在。讀不了的時候檔案沒被動過
            bool locked = true;
            var listed = new List<string> { "other.json", "slot_3.json" };
            var store = new GroupStore(n => locked ? throw new System.IO.IOException($"Sharing violation on path {full}{n}") : files.TryGetValue(n, out var t) ? t : null,
                                       (n, t) => files[n] = t, warnings.Add, () => listed, root);
            var r = store.Load(3, "run-a", out var err);
            Check(r == null, "讀檔丟例外：回傳 null");
            Eq(err, $@"Sharing violation on path {Rules.SaveFolderAlias}\ModData\dbfoxtw_window-groups\slot_3.json", "讀檔丟例外：readError 去掉路徑、相對的部分留著");
            Check(files["slot_3.json"] == original && files.Count == 1 && warnings.Count == 0, "讀檔丟例外：檔案沒動、沒有別的檔、Load 自己不警告");
            locked = false;
            r = store.Load(3, "run-a", out err);
            Check(r != null && err == null && r.Get(2).Count == 1 && r.Get(2)[0].Id == 40 && r.GetName(2) == "倉庫", "之後讀得到：原本的組與名字都在");

            // 讀回 null（遊戲的 File.Exists 是 false）但清單列得到這個檔（不分大小寫）：讀不了、不用新的一份
            bool hidden = true;
            int listCalls = 0;
            listed = new List<string> { "other.json", "SLOT_3.JSON" };
            var hiding = new GroupStore(n => hidden ? null : files.TryGetValue(n, out var t) ? t : null, (n, t) => files[n] = t, warnings.Add,
                                        () => { listCalls++; return listed; }, root);
            r = hiding.Load(3, "run-a", out err);
            Check(r == null && err != null && err.Contains("檔案在") && err.Contains("讀不到內容"), $"讀回 null、清單列得到：回傳 null、readError 寫檔案在（實際「{err}」）");
            Eq(listCalls, 1, "讀回 null 時列一次清單");
            hidden = false;
            r = hiding.Load(3, "run-a", out err);
            Check(r != null && err == null && r.Get(2).Count == 1, "第二次讀得到：照常讀進來");
            Eq(listCalls, 1, "讀得到時不列清單");
            hidden = true;
            listed = new List<string> { "sub/slot_3.json", "slot_3.json.bad" };
            r = hiding.Load(3, "run-a", out err);
            Check(r != null && err == null && r.Groups.Count == 0 && r.Slot == 3 && r.RunId == "run-a", "清單只有子資料夾的同名檔、.bad：真的沒有，新的一份");
            listed = new List<string>();
            Check(hiding.Load(3, "run-a", out err) != null && err == null, "清單是空的（第一次玩）：新的一份");

            // 列舉丟例外、清單是 null：確認不了，當成讀不了
            var listThrows = new GroupStore(_ => null, (n, t) => files[n] = t, warnings.Add,
                                            () => throw new UnauthorizedAccessException($"Access to the path \"{full.TrimEnd('\\')}\" is denied."), root);
            r = listThrows.Load(3, "run-a", out err);
            Check(r == null && err != null && err.Contains("列出資料夾裡的檔案也失敗") && err.Contains(Rules.SaveFolderAlias) && !err.Contains("Bob"),
                $"讀回 null、列舉丟例外：回傳 null、readError 不含路徑（實際「{err}」）");
            IEnumerable<string> Lazy() { yield return "a.json"; throw new System.IO.IOException(@"disk error C:\Users\Bob\x"); }
            r = new GroupStore(_ => null, (n, t) => files[n] = t, warnings.Add, Lazy, root).Load(3, "run-a", out err);
            Check(r == null && err != null && !err.Contains("Bob") && err.Contains(Rules.UserFolderAlias), "列舉到一半才丟例外：照樣讀不了、不含路徑");
            Check(new GroupStore(_ => null, (n, t) => files[n] = t, warnings.Add, () => null, root).Load(3, "run-a", out err) == null && err != null,
                "清單是 null：當成讀不了");
            Check(new GroupStore(_ => null, (n, t) => files[n] = t, warnings.Add).Load(3, "run-a", out err) != null && err == null,
                "沒給列檔名的委派（只有離線測試）：讀回 null 當成沒有檔案");
            Eq(warnings.Count, 0, "讀回 null 的幾條 Load 自己都不警告");

            // 內容壞了、.bad 寫不進去：讀不了（下一次寫檔會把原內容蓋掉、沒有備份）；之後寫得進去就照舊備份、用新的一份
            const string broken = "{ not json";
            files["slot_3.json"] = broken;
            bool badWritable = false;
            var badFails = new GroupStore(n => files.TryGetValue(n, out var t) ? t : null, (n, t) =>
            {
                if (!badWritable && n.EndsWith(".bad", StringComparison.Ordinal)) throw new System.IO.IOException($"Disk full on path {full}{n}");
                files[n] = t;
            }, warnings.Add, () => listed, root);
            r = badFails.Load(3, "run-a", out err);
            Check(r == null && err != null && err.Contains("內容壞了") && err.Contains("slot_3.json.bad") && err.Contains(Rules.SaveFolderAlias) && !err.Contains("Bob"),
                $".bad 寫不進去：回傳 null、readError 寫原因與檔名、不含路徑（實際「{err}」）");
            Check(!files.ContainsKey("slot_3.json.bad") && files["slot_3.json"] == broken && warnings.Count == 0, ".bad 寫不進去：沒有備份檔、原檔不動、Load 自己不警告");
            badWritable = true;
            r = badFails.Load(3, "run-a", out err);
            Check(r != null && err == null && r.Groups.Count == 0, "之後 .bad 寫得進去：改用新的一份");
            Check(files.TryGetValue("slot_3.json.bad", out var backup) && backup == broken, "之後 .bad 寫得進去：原內容備份成 .bad");
            Check(warnings.Count == 1 && warnings[0].Contains("備份成 slot_3.json.bad"), "備份成功時警告寫「備份成」與檔名");

            // 壞檔、備份成功的警告：JSON 的例外訊息也過一次（Newtonsoft 轉不了型別時會把欄位的值寫進訊息，手改的檔可能放了路徑）
            warnings.Clear();
            var jsonPath = new GroupStore(n => n == "slot_3.json" ? $"{{ \"slot\": \"{full.Replace("\\", "\\\\")}\" }}" : null, (n, t) => files[n] = t, warnings.Add, () => listed, root);
            r = jsonPath.Load(3, "run-a", out err);
            Check(r != null && err == null && warnings.Count == 1 && !warnings[0].Contains("Bob") && warnings[0].Contains(Rules.SaveFolderAlias),
                $"壞檔的警告不含路徑、換成代稱（實際「{(warnings.Count > 0 ? warnings[0] : "")}」）");

            // runID 不同、真的沒有檔：照舊新的一份
            files["slot_3.json"] = original;
            r = store.Load(3, "run-b", out err);
            Check(r != null && err == null && r.Groups.Count == 0 && r.RunId == "run-b", "runID 不同：新的一份、不算讀不了");

            // Hide 用建構子給的存檔資料夾（Groups.Persist 的寫入警告用它）
            Eq(store.Hide($"Sharing violation on path {full}slot_3.json"), $@"Sharing violation on path {Rules.SaveFolderAlias}\ModData\dbfoxtw_window-groups\slot_3.json",
               "GroupStore.Hide：用建構子給的存檔資料夾");
            Eq(new GroupStore(_ => null, (n, t) => { }, null).Hide(@"on path C:\Users\Bob\x"), $@"on path {Rules.UserFolderAlias}\x", "GroupStore.Hide：沒給存檔資料夾時照樣換使用者資料夾");
        }

        /// <summary>群組檔讀寫失敗的訊息去掉玩家的路徑（Rules.HidePaths，2.6.1 起，照視窗分頁 2.8.1 的測試）。</summary>
        static void HidePathsTest()
        {
            const string root = "C:/Users/Bob Lee/AppData/LocalLow/Questing Goose Studio/Probably Stolen";
            const string save = Rules.SaveFolderAlias, user = Rules.UserFolderAlias;
            Eq(Rules.HidePaths(@"Sharing violation on path C:\Users\Bob Lee\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModData\dbfoxtw_window-groups\slot_132.json", root),
               $@"Sharing violation on path {save}\ModData\dbfoxtw_window-groups\slot_132.json", "存檔資料夾：例外訊息是反斜線、Unity 給的是正斜線");
            Eq(Rules.HidePaths("Could not find C:/Users/Bob Lee/AppData/LocalLow/Questing Goose Studio/Probably Stolen/ModData/x.json", root),
               $"Could not find {save}/ModData/x.json", "存檔資料夾：正斜線");
            Eq(Rules.HidePaths(@"path c:\USERS\bob lee\appdata\locallow\questing goose studio\PROBABLY STOLEN\ModData\a", root),
               $@"path {save}\ModData\a", "存檔資料夾：大小寫不同");
            Eq(Rules.HidePaths(@"Access to the path ""C:/Users/Bob Lee/AppData/LocalLow/Questing Goose Studio/Probably Stolen\ModData\dbfoxtw_window-groups"" is denied.", root),
               $@"Access to the path ""{save}\ModData\dbfoxtw_window-groups"" is denied.", "存檔資料夾：混著兩種斜線");
            Eq(Rules.HidePaths(@"Sharing violation on path C:\Users\Bob Lee\Desktop\x.json", root),
               $@"Sharing violation on path {user}\Desktop\x.json", "存檔資料夾以外：使用者資料夾換成代稱");
            Eq(Rules.HidePaths(@"Access to the path 'd:/users/Alice/x' is denied.", null),
               $"Access to the path '{user}/x' is denied.", "沒給存檔資料夾：照樣換使用者資料夾（正斜線、小寫）");
            Eq(Rules.HidePaths(@"Access to the path ""C:\Users\Alice"" is denied.", null),
               $@"Access to the path ""{user}"" is denied.", "路徑停在使用者資料夾本身：名稱到引號為止");
            Eq(Rules.HidePaths("Unexpected character encountered while parsing value: n. Path '', line 1, position 2.", root),
               "Unexpected character encountered while parsing value: n. Path '', line 1, position 2.", "沒有路徑的訊息原樣");
            Eq(Rules.HidePaths(null, root), "沒有訊息", "null 的訊息");
            Eq(Rules.HidePaths("", root), "沒有訊息", "空的訊息");
            Eq(Rules.HidePaths("x", ""), "x", "存檔資料夾是空字串：不換");
            Eq(Rules.HidePaths(@"on path C:\Users\Bob Lee\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModData\a", root + "/"),
               $@"on path {save}\ModData\a", "存檔資料夾結尾多一條斜線也認得");
            Check(!Rules.HidePaths(@"on path C:\Users\BobXLee\AppData\LocalLow\Q\P\ModData\a", "C:/Users/Bob.Lee/AppData/LocalLow/Q/P").Contains(save),
                "存檔資料夾的 . 不當成任意字元");
            Eq(Rules.HidePaths(@"on path C:\Users\Bob Lee\AppData\LocalLow\Questing Goose Studio\Probably Stolen Demo\x.json", root),
               $@"on path {user}\AppData\LocalLow\Questing Goose Studio\Probably Stolen Demo\x.json", "存檔資料夾後面接著別的字（Probably Stolen Demo）：只換使用者資料夾");
            Eq(Rules.HidePaths(@"Access to the path 'C:\Users\Bob Lee\AppData\LocalLow\Questing Goose Studio\Probably Stolen' is denied.", root),
               $"Access to the path '{save}' is denied.", "存檔資料夾後面接引號");
            Eq(Rules.HidePaths(@"on path \\srv\home\bob\Probably Stolen\ModData\a", "//srv/home/bob/Probably Stolen"),
               $@"on path {save}\ModData\a", "UNC 路徑的存檔資料夾（開頭兩條斜線）");
        }

        /// <summary>
        /// 讀檔後待整理的失效編號（PendingPrune，2.6.1 起）：讀檔那一刻群組檔讀不了時留著，之後第一次讀成功時用讀檔那一刻的計數器整理；
        /// 讀到的不是那一份就清掉；計數器拿不到時用整理當下的，也拿不到就留著。整理本身是 GroupRecord.PruneStale（變空的組連名字一起刪）。
        /// </summary>
        static void PruneLater()
        {
            var p = new PendingPrune();
            Check(!p.Pending && p.Take("3|a", 100, out var skip) == null && skip == null, "沒有待整理的：不整理、沒有原因");
            p.Arm(Rules.RunKey(3, "a"), 100);
            Eq(Rules.RunKey(3, "a"), "3|a", "RunKey 是 槽位|runID");
            Check(p.Pending, "讀檔事件後有待整理的");
            Eq(p.Take("3|a", 250, out skip), (int?)100, "讀成功時用讀檔那一刻的計數器（不用現在的 250）");
            Check(!p.Pending && skip == null, "整理後清掉待整理");
            Check(p.Take("3|a", 250, out skip) == null, "整理過一次就不再整理");

            p.Arm("3|a", 100);
            Check(p.Take("4|b", 250, out skip) == null && skip != null && !p.Pending, "讀到的不是讀檔時那一份：不整理、清掉、寫原因");

            p.Arm(null, null);
            Eq(p.Take("5|c", 120, out skip), (int?)120, "讀檔那一刻拿不到槽與計數器：不比對、用現在的計數器");
            p.Arm("3|a", null);
            Check(p.Take("3|a", null, out skip) == null && skip != null && p.Pending, "計數器都拿不到：留著、寫原因");
            Eq(p.Take("3|a", 90, out skip), (int?)90, "之後拿得到：整理");
            p.Arm("3|a", 100);
            p.Clear();
            Check(!p.Pending && p.Take("3|a", 100, out skip) == null, "離開店鋪畫面（Clear）：不整理");

            // 讀檔那一刻讀不了、之後讀得到：用讀檔那一刻的計數器整理，中間新發的編號（101～150）不會留在群組裡
            var store = new GroupStore(_ => null, (n, t) => { }, null);
            var r = store.Load(3, "a");
            r.Set(1, new[] { new WindowEntry { Id = 50 }, new WindowEntry { Id = 130 } });
            r.Set(2, new[] { new WindowEntry { Id = 120 } });
            r.SetName(2, "今天的");
            p.Arm("3|a", 100);
            var c = p.Take(Rules.RunKey(r.Slot, r.RunId), 150, out skip);
            Eq(c, (int?)100, "讀得到時拿讀檔那一刻的計數器");
            Eq(r.PruneStale(c.Value), 2, "丟掉 130、120（讀檔那一刻還沒發過）");
            Check(r.Get(1).Select(e => e.Id).SequenceEqual(new[] { 50 }) && r.Get(2).Count == 0 && r.GetName(2) == null, "留下 50；變空的組連名字一起刪");
        }

        /// <summary>
        /// 叫出後超過遊戲的可移動視窗上限時先關哪些（Rules.OverflowToClose，2.6.1 起）：照打開的先後，跳過這組的、鎖住的、沒開的，
        /// 不能移動的不算數也不關；沒超過、剛好等於上限都不關；候選不夠時能關的都關，剩下的交給遊戲。
        /// </summary>
        static void Overflow()
        {
            // (movable, open, member, locked)
            (bool, bool, bool, bool) Other() => (true, true, false, false);
            (bool, bool, bool, bool) Member() => (true, true, true, false);
            (bool, bool, bool, bool) Locked() => (true, true, false, true);
            (bool, bool, bool, bool) Fixed() => (false, true, false, false);
            List<(bool movable, bool open, bool member, bool locked)> Of(params (bool, bool, bool, bool)[] ws) =>
                ws.Select(w => (w.Item1, w.Item2, w.Item3, w.Item4)).ToList();

            Check(Rules.OverflowToClose(Of(Other(), Member(), Other()), 3).Count == 0, "沒超過：不關");
            Check(Rules.OverflowToClose(Of(Other(), Member(), Other(), Fixed()), 3).Count == 0, "剛好等於上限（不能移動的不算）：不關");
            Check(Rules.OverflowToClose(Of(Member(), Other(), Locked(), Other(), Member()), 3).SequenceEqual(new[] { 1, 3 }),
                "超過 2 個：從最早的開始，跳過組員與鎖住的，關索引 1、3");
            Check(Rules.OverflowToClose(Of(Fixed(), Fixed(), Other(), Member(), Other()), 2).SequenceEqual(new[] { 2 }),
                "不能移動的不算數也不關：只超過 1 個，關最早的別的視窗");
            Check(Rules.OverflowToClose(Of(Member(), Locked(), Other(), Member(), Member()), 2).SequenceEqual(new[] { 2 }),
                "候選不夠：能關的都關（只有一個），剩下的交給遊戲");
            Check(Rules.OverflowToClose(Of(Member(), Locked(), Member()), 1).Count == 0, "只剩組員與鎖住的：不關");
            Check(Rules.OverflowToClose(Of((true, false, false, false), Other(), Member()), 2).SequenceEqual(new[] { 1 }),
                "沒開著的（清單裡不該有）算數但不關");
            Check(Rules.OverflowToClose(null, 25).Count == 0, "null：不關");
            var many = Enumerable.Range(0, 30).Select(i => i % 3 == 0 ? Member() : Other()).ToArray();
            var picked = Rules.OverflowToClose(Of(many), 25);
            Check(picked.Count == 5 && picked.SequenceEqual(new[] { 1, 2, 4, 5, 7 }), $"30 個、上限 25：關最早的 5 個別的視窗（實際 {string.Join(",", picked)}）");
        }

        /// <summary>
        /// 超過上限時一個一個試關（Rules.CloseUntilWithin，2.6.1 起，GPT 發布審查 #2）：遊戲的關窗回呼丟例外時視窗關不掉，要接著試下一個；
        /// 每個之前重數可移動的數量（照實際，不是預先算好的）。假的 tryClose 照索引決定成敗、記下試過哪些；假的計數從可移動的數量開始，
        /// 關掉一個減 drop 個（預設 1）。
        /// </summary>
        static void OverflowTry()
        {
            (bool, bool, bool, bool) Other() => (true, true, false, false);
            (bool, bool, bool, bool) Member() => (true, true, true, false);
            (bool, bool, bool, bool) Locked() => (true, true, false, true);
            (bool, bool, bool, bool) Fixed() => (false, true, false, false);
            (bool, bool, bool, bool) Closed() => (true, false, false, false);
            List<(bool movable, bool open, bool member, bool locked)> Of(params (bool, bool, bool, bool)[] ws) =>
                ws.Select(w => (w.Item1, w.Item2, w.Item3, w.Item4)).ToList();
            (List<int> closed, List<int> tried, int left) Run(List<(bool movable, bool open, bool member, bool locked)> ws, int max,
                                                             Func<int, bool> ok, int drop = 1)
            {
                int count = ws.Count(w => w.movable);
                var tried = new List<int>();
                var closed = Rules.CloseUntilWithin(ws, max, i => { tried.Add(i); if (!ok(i)) return false; count -= drop; return true; }, () => count);
                return (closed, tried, count);
            }
            string Show(List<int> l) => string.Join(",", l);

            var r = Run(Of(Other(), Member(), Other(), Other()), 3, i => i != 0);
            Check(r.closed.SequenceEqual(new[] { 2 }) && r.tried.SequenceEqual(new[] { 0, 2 }) && r.left == 3,
                $"第一個候選關不掉、第二個關掉：只關了 2、數量照實際減到 3，後面的不試（關了 {Show(r.closed)}、試了 {Show(r.tried)}、剩 {r.left}）");

            r = Run(Of(Other(), Member(), Locked(), Fixed(), Other(), Other()), 2, _ => false);
            Check(r.closed.Count == 0 && r.tried.SequenceEqual(new[] { 0, 4, 5 }) && r.left == 5,
                $"全部關不掉：一個都沒關、每個候選都試過，組員、鎖住的、不能移動的不試（試了 {Show(r.tried)}、剩 {r.left}）");

            r = Run(Of(Other(), Other(), Other(), Other()), 2, _ => true);
            Check(r.closed.SequenceEqual(new[] { 0, 1 }) && r.tried.SequenceEqual(new[] { 0, 1 }) && r.left == 2,
                $"關到不超過就停：關 0、1，2、3 不試（試了 {Show(r.tried)}）");

            r = Run(Of(Other(), Other(), Other(), Other(), Other()), 3, i => i != 0);
            Check(r.closed.SequenceEqual(new[] { 1, 2 }) && r.tried.SequenceEqual(new[] { 0, 1, 2 }) && r.left == 3,
                $"超過 2 個、第一個關不掉：接著關 1、2，3、4 不試（關了 {Show(r.closed)}、試了 {Show(r.tried)}）");

            r = Run(Of(Member(), Locked(), Fixed(), Closed(), Other()), 1, _ => true);
            Check(r.closed.SequenceEqual(new[] { 4 }) && r.tried.SequenceEqual(new[] { 4 }) && r.left == 3,
                $"組員、鎖住的、不能移動的、沒開著的都不試，只試別的視窗；候選用完就停、剩下交給遊戲（試了 {Show(r.tried)}、剩 {r.left}）");

            r = Run(Of(Other(), Other(), Other(), Other()), 2, _ => true, drop: 2);
            Check(r.closed.SequenceEqual(new[] { 0 }) && r.tried.SequenceEqual(new[] { 0 }),
                $"數量每次重數、照實際的停：關一個後實際少了兩個（假的計數一次減 2）就不再關（試了 {Show(r.tried)}）");

            r = Run(Of(Other(), Other()), 2, _ => true);
            Check(r.closed.Count == 0 && r.tried.Count == 0, "沒超過（等於上限）：一個都不試");

            Check(Rules.CloseUntilWithin(null, 1, _ => true, () => 5).Count == 0, "null 的清單：不關");
            Check(Rules.CloseUntilWithin(Of(Other(), Other()), 1, null, () => 5).Count == 0, "沒有 tryClose：不關");
        }

        /// <summary>
        /// 2.1.0 的內容分頁欄位：新版寫的檔加了 tabs；舊版（2.0.0）寫的檔沒有。兩邊互讀都不壞。
        /// 舊版讀新檔：2.0.0 的 WindowEntry 沒有 tabs，Newtonsoft 放進 [JsonExtensionData]，這裡用一份只有舊欄位的類別模擬。
        /// </summary>
        static void StoreTabs()
        {
            var files = new Dictionary<string, string>();
            var store = new GroupStore(name => files.TryGetValue(name, out var t) ? t : null, (name, text) => files[name] = text, _ => { });
            var r = store.Load(5, "run");
            r.Set(1, new[]
            {
                new WindowEntry { Id = 11, X = 1, Y = 2, Title = "儲藏區", Tabs = "2" },
                new WindowEntry { Id = 12, X = 3, Y = 4, Title = "箱子" }, // 沒有內容分頁（或設定關著）：不寫 tabs
            });
            store.Save(r);
            var json = JObject.Parse(files["slot_5.json"]);
            var e0 = (JObject)json["groups"]["1"][0];
            var e1 = (JObject)json["groups"]["1"][1];
            Eq((string)e0["tabs"], "2", "新版：記了內容分頁就寫 tabs");
            Check(e1.Property("tabs") == null, "新版：沒記內容分頁的不寫 tabs（和 2.0.0 的檔一樣）");
            Check(e0.Properties().Select(p => p.Name).Take(4).SequenceEqual(new[] { "id", "x", "y", "title" }), "新版：原本的欄位名稱與順序不變");

            // 新版讀回來
            var back = store.Load(5, "run").Get(1);
            Eq(back[0].Tabs, "2", "新版讀新檔：內容分頁讀回來");
            Check(back[1].Tabs == null, "新版讀新檔：沒記的是 null（叫出時照遊戲自己套用的）");
            Check(back[0].Extra == null || !back[0].Extra.ContainsKey("tabs"), "新版讀新檔：tabs 不會跑進不認得的欄位");

            // 新版讀舊檔（2.0.0 寫的，沒有 tabs）
            files["slot_6.json"] = "{\"version\":1,\"slot\":6,\"runId\":\"run\",\"groups\":{\"2\":[{\"id\":9,\"x\":1,\"y\":2,\"title\":\"箱子\"}]}}";
            var old = store.Load(6, "run").Get(2);
            Check(old.Count == 1 && old[0].Id == 9 && old[0].Tabs == null, "新版讀舊檔：讀得到、沒有內容分頁");

            // 舊版讀新檔：2.0.0 的格式（不認得 tabs，放進 Extra）讀得到，寫回時 tabs 還在
            var oldRec = Newtonsoft.Json.JsonConvert.DeserializeObject<OldRecord>(files["slot_5.json"]);
            Check(oldRec != null && oldRec.Groups["1"].Count == 2 && oldRec.Groups["1"][0].Id == 11, "舊版讀新檔：讀得到群組");
            Check(oldRec.Groups["1"][0].Extra != null && oldRec.Groups["1"][0].Extra.ContainsKey("tabs"), "舊版讀新檔：tabs 放進不認得的欄位");
            var rewritten = Newtonsoft.Json.JsonConvert.SerializeObject(oldRec);
            Check(JObject.Parse(rewritten)["groups"]["1"][0]["tabs"]?.ToString() == "2", "舊版寫回去 tabs 還在（沒重新存那組的話）");
        }

        // ── 群組清單（2.3.0 起） ──

        /// <summary>群組清單的鍵和 40 個鍵一起讀成 Keymap：撞鍵檢查、工具箱與操作提示讓開照群組的鍵。</summary>
        static void ListKeys()
        {
            Eq(Rules.DefaultListKey, "Ctrl+0", "群組清單的預設鍵是 Ctrl+0");
            Eq(Rules.ListEntryName, "GroupList", "設定的名稱");
            var entries = Rules.WithListEntry(Rules.DefaultListKey, Defaults()).ToList();
            Eq(entries.Count, 41, "清單＋40 個鍵");
            Eq(entries[0].entry, "GroupList", "清單排在最前面（設定視窗：2.1.0 的三個設定後面、40 個鍵前面）");
            Eq(entries[1].entry, "Group1Recall", "接著是群組 1 叫出");
            Eq(Rules.WithListEntry(null, Defaults()).First().raw, "", "清單的值是 null 時當成空的");

            var map = Keymap.Build(entries, Resolve, GameDefaults());
            Eq(map.Warnings.Count, 0, "預設（含 Ctrl+0）沒有警告");
            Eq(map.Bindings.Count, 19, "預設 19 個按鍵（清單＋群組 1～9 各兩個）");
            var list = map.Bindings.FirstOrDefault(b => b.IsList);
            Check(list != null && list.Key.Display() == "Ctrl+0" && list.Key.Key == "Alpha0", "清單的鍵是 Ctrl+0（上排的 0）");
            Check(list != null && list.Group == Rules.ListGroup && list.Entry == "GroupList", "清單的 Binding：Group 是 0、名稱 GroupList");
            Check(map.Bindings.Count(b => b.IsList) == 1, "只有清單是 IsList");
            Check(list != null && list.Key.ModifiersMatch(true, false, false) && !list.Key.ModifiersMatch(true, true, false), "修飾鍵完全相同才算：Ctrl+Shift+0 不會開清單");

            // 和群組的鍵撞到：清單排在前面，清單的有效、群組的不使用並警告
            map = Keymap.Build(Rules.WithListEntry("Ctrl+1", Defaults()), Resolve, GameDefaults());
            Check(map.Bindings.Any(b => b.IsList && b.Key.Display() == "Ctrl+1"), "撞鍵時清單的有效");
            Check(!map.Bindings.Any(b => b.Entry == "Group1Recall"), "撞鍵時群組 1 叫出不使用");
            Check(map.Warnings.Any(w => w.Contains("Group1Recall") && w.Contains("GroupList")), "撞鍵警告兩個設定的名稱");
            // 群組 10 設成 Ctrl+0：和清單撞，清單的有效
            var g10 = Defaults().Select(e => e.Item1 == "Group10Recall" ? (e.Item1, e.Item2, e.Item3, "Ctrl+0") : e).ToList();
            map = Keymap.Build(Rules.WithListEntry(Rules.DefaultListKey, g10), Resolve, GameDefaults());
            Check(map.Bindings.Any(b => b.IsList) && !map.Bindings.Any(b => b.Entry == "Group10Recall") && map.Warnings.Any(w => w.Contains("Group10Recall")), "群組 10 設成 Ctrl+0：清單的有效、群組 10 警告");
            // 留空＝不使用、寫錯的警告、遊戲也用的鍵照用並警告
            map = Keymap.Build(Rules.WithListEntry("", Defaults()), Resolve, GameDefaults());
            Check(!map.Bindings.Any(b => b.IsList) && map.Warnings.Count == 0, "清單留空＝不使用，不警告");
            map = Keymap.Build(Rules.WithListEntry("Ctrl+Nope", Defaults()), Resolve, GameDefaults());
            Check(!map.Bindings.Any(b => b.IsList) && map.Warnings.Any(w => w.Contains("GroupList")), "清單寫錯：不使用並警告");
            map = Keymap.Build(Rules.WithListEntry("Delete", Defaults()), Resolve, GameDefaults());
            Check(map.Bindings.Any(b => b.IsList && b.Key.Key == "Delete") && map.Warnings.Any(w => w.Contains("GroupList") && w.Contains("trash_item")), "清單設成 Delete：照用並警告");
            // 操作提示讓開（Keys.HintPrefix 對清單的鍵也一樣比主要的鍵）：操作提示改綁 0 時 Ctrl+0 要讓開；預設 O 時不用
            Check(Rules.BlocksControlHints("Alpha0", "Alpha0"), "操作提示綁 0、清單是 Ctrl+0：讓開");
            Check(!Rules.BlocksControlHints("Alpha0", "O"), "操作提示是預設的 O、清單是 Ctrl+0：不用讓");
            Check(Rules.GameKeyUse("Alpha0", GameDefaults()) == null, "上排 0 不是遊戲在用的鍵（預設 Ctrl+0 沒有警告）");
        }

        /// <summary>名字的整理（去空白、空＝沒有名字、上限 16、控制字元拿掉）與照字面顯示（rich text 跳脫）。</summary>
        static void Names()
        {
            string fullSpace = ((char)0x3000).ToString();
            Eq(Rules.NormalizeName("倉庫"), "倉庫", "一般的名字照原樣");
            Eq(Rules.NormalizeName("  倉庫  "), "倉庫", "前後空白去掉");
            Eq(Rules.NormalizeName(fullSpace + "倉庫" + fullSpace), "倉庫", "全形空白也去掉");
            Eq(Rules.NormalizeName("倉 庫"), "倉 庫", "中間的空白留著");
            Eq(Rules.NormalizeName(""), null, "空字串＝沒有名字");
            Eq(Rules.NormalizeName("   "), null, "只有空白＝沒有名字");
            Eq(Rules.NormalizeName(null), null, "null＝沒有名字");
            Eq(Rules.NormalizeName("a" + (char)10 + "b" + (char)9 + "c"), "abc", "換行、Tab 拿掉（資料檔被手改過）");
            Eq(Rules.NormalizeName(new string('字', 20)), new string('字', 16), "超過 16 字截掉");
            Eq(Rules.NormalizeName(new string('x', 16)), new string('x', 16), "剛好 16 字不截");
            Eq(Rules.NormalizeName("123456789012345 7"), "123456789012345", "截掉後尾巴的空白也去掉");
            var emoji = new string('a', 15) + char.ConvertFromUtf32(0x1F600); // 15＋代理對 2＝17 個 UTF-16 字元
            Eq(Rules.NormalizeName(emoji), new string('a', 15), "不把代理對切成兩半");
            Eq(Rules.NameMaxLength, 16, "上限 16");
            Eq(Rules.NormalizeName("<b>粗</b>"), "<b>粗</b>", "標籤照字面存（顯示時才處理）");

            Eq(Rules.EscapeRichText("<b>粗</b>"), "<noparse><</noparse>b>粗<noparse><</noparse>/b>", "提示框的 < 包進 noparse");
            Eq(Rules.EscapeRichText("倉庫"), "倉庫", "沒有 < 照原樣");
            Eq(Rules.EscapeRichText(null), "", "null 變空字串");
            Check(!Rules.EscapeRichText("</noparse><color=red>x").Contains("<color"), "名字裡的 </noparse> 也被包住，後面的標籤不會生效");
        }

        /// <summary>slot_N.json 的 names：沒名字不寫、Set 保留、Clear 刪除、舊檔相容、2.2.0 讀新檔放進 Extra 保留。</summary>
        static void StoreNames()
        {
            var files = new Dictionary<string, string>();
            var store = new GroupStore(name => files.TryGetValue(name, out var t) ? t : null, (name, text) => files[name] = text, _ => { });
            var r = store.Load(3, "run");
            r.Set(2, new[] { new WindowEntry { Id = 1, X = 0, Y = 0, Title = "箱子" } });
            Eq(r.GetName(2), null, "沒取名是 null");
            store.Save(r);
            var json = JObject.Parse(files["slot_3.json"]);
            Check(json.Property("names") == null, "沒有名字時不寫 names（和 2.2.0 的檔一樣）");

            Eq(r.SetName(2, "  倉庫 "), "倉庫", "改名回傳整理後的名字");
            Eq(r.GetName(2), "倉庫", "讀得到名字");
            store.Save(r);
            json = JObject.Parse(files["slot_3.json"]);
            Eq((string)json["names"]?["2"], "倉庫", "寫成 names: {\"2\": \"倉庫\"}");
            Check(json.Properties().Select(p => p.Name).Take(4).SequenceEqual(new[] { "version", "slot", "runId", "groups" }), "原本的欄位與順序不變");
            Eq((int)json["version"], 1, "版本號不變");
            Check(files["slot_3.json"].Contains("倉庫"), "中文名字照原樣寫");

            var back = store.Load(3, "run");
            Eq(back.GetName(2), "倉庫", "讀回來有名字");
            Check(back.Extra == null || !back.Extra.ContainsKey("names"), "names 不會跑進不認得的欄位");
            back.Set(2, new[] { new WindowEntry { Id = 5, X = 1, Y = 1 } });
            Eq(back.GetName(2), "倉庫", "重存同一組（Set）名字保留");
            Eq(back.SetName(2, "   "), null, "改成空白＝拿掉名字");
            Eq(back.GetName(2), null, "拿掉後沒有名字（變回群組 N）");
            store.Save(back);
            Check(JObject.Parse(files["slot_3.json"]).Property("names") == null, "名字都拿掉後不寫 names");

            back.SetName(2, "倉庫");
            back.SetName(4, "機器");
            Check(back.Clear(2), "清空有東西的組");
            Eq(back.GetName(2), null, "清空（Clear）連名字一起刪");
            Eq(back.GetName(4), "機器", "別組的名字留著");
            back.SetName(9, "沒存過視窗");
            Check(!back.Clear(9) && back.GetName(9) == null, "清空沒有視窗的組也刪名字");

            // 讀檔後丟掉 stale 編號：一組變空時名字一起刪（和清空一致），還有視窗的組名字留著
            var pr = store.Load(11, "run");
            pr.Set(1, new[] { new WindowEntry { Id = 150 }, new WindowEntry { Id = 160 } }); // 全部 stale
            pr.Set(2, new[] { new WindowEntry { Id = 50 }, new WindowEntry { Id = 170 } });  // 一半 stale
            pr.Set(3, new[] { new WindowEntry { Id = 60 } });                                 // 沒有 stale
            pr.SetName(1, "全丟");
            pr.SetName(2, "丟一半");
            pr.SetName(3, "沒丟");
            pr.SetName(4, "沒存過視窗");
            Eq(pr.PruneStale(100), 3, "丟掉 3 個 stale 編號");
            Eq(pr.GetName(1), null, "整組變空：名字一起刪");
            Eq(pr.GetName(2), "丟一半", "還有視窗：名字留著");
            Eq(pr.GetName(3), "沒丟", "沒丟東西：名字留著");
            Eq(pr.GetName(4), "沒存過視窗", "本來就空的組不受影響（不是這次丟空的）");

            // 舊檔（2.2.0 寫的，沒有 names）照常讀
            files["slot_7.json"] = "{\"version\":1,\"slot\":7,\"runId\":\"run\",\"groups\":{\"2\":[{\"id\":9,\"x\":1,\"y\":2,\"title\":\"箱子\"}]}}";
            var old = store.Load(7, "run");
            Check(old.Get(2).Count == 1 && old.GetName(2) == null && old.Names == null, "舊檔照常讀、沒有名字");
            old.SetName(2, "x");
            Eq(old.GetName(2), "x", "舊檔讀進來之後可以改名");
            // 資料檔被手改：名字太長、前後空白、空字串照整理讀
            files["slot_8.json"] = "{\"version\":1,\"slot\":8,\"runId\":\"run\",\"groups\":{},\"names\":{\"1\":\"  \",\"2\":\"" + new string('a', 30) + "\",\"3\":\" b \"}}";
            var hand = store.Load(8, "run");
            Check(hand.GetName(1) == null && hand.GetName(2) == new string('a', 16) && hand.GetName(3) == "b", "手改的名字照規則整理");

            // 2.2.0 讀新檔：不認得 names，放進 Extra，寫回時還在
            r.SetName(2, "倉庫");
            store.Save(r);
            var oldRec = Newtonsoft.Json.JsonConvert.DeserializeObject<OldRecord>(files["slot_3.json"]);
            Check(oldRec.Extra != null && oldRec.Extra.ContainsKey("names"), "2.2.0 讀新檔：names 放進不認得的欄位");
            Check(JObject.Parse(Newtonsoft.Json.JsonConvert.SerializeObject(oldRec))["names"]?["2"]?.ToString() == "倉庫", "2.2.0 寫回去 names 還在");
        }

        /// <summary>提示帶名字（三語系）、清單的字、設定的標籤與說明。</summary>
        static void ListTexts()
        {
            var en = LangTexts.For(Lang.En);
            var zht = LangTexts.For(Lang.ZhHant);
            var zhs = LangTexts.For(Lang.ZhHans);
            // 沒名字照舊（null 與不給一樣）
            Eq(zht.Saved(2, 5, null), "視窗群組 2 已儲存（5 個視窗）", "繁中：沒名字照舊");
            Eq(en.Cleared(2, null), "Window group 2 cleared", "英文：沒名字照舊");
            // 有名字
            Eq(zht.Saved(2, 5, "倉庫"), "視窗群組 2「倉庫」已儲存（5 個視窗）", "繁中：已儲存帶名字");
            Eq(zht.Saved(2, 1, "倉庫"), "視窗群組 2「倉庫」已儲存（1 個視窗）", "繁中：1 個視窗");
            Eq(zht.Cleared(2, "倉庫"), "視窗群組 2「倉庫」已清空", "繁中：已清空帶名字");
            Eq(zht.Empty(2, "倉庫"), "視窗群組 2「倉庫」是空的", "繁中：是空的帶名字");
            Eq(zht.Skipped(2, 1, 2, "倉庫"), "視窗群組 2「倉庫」：1 個找不到、2 個打不開", "繁中：找不到、打不開帶名字");
            Eq(zhs.Saved(2, 5, "仓库"), "窗口组 2“仓库”已保存（5 个窗口）", "簡中：已儲存帶名字（中文彎引號）");
            Eq(zhs.Cleared(2, "仓库"), "窗口组 2“仓库”已清空", "簡中：已清空帶名字");
            Eq(zhs.Skipped(2, 3, 0, "仓库"), "窗口组 2“仓库”：3 个找不到", "簡中：找不到帶名字");
            Eq(en.Saved(2, 5, "Storage"), "Window group 2 \"Storage\" saved (5 windows)", "英文：已儲存帶名字");
            Eq(en.Saved(2, 1, "Storage"), "Window group 2 \"Storage\" saved (1 window)", "英文：1 個視窗用單數");
            Eq(en.Empty(2, "Storage"), "Window group 2 \"Storage\" is empty", "英文：是空的帶名字");
            Eq(en.Skipped(2, 0, 1, "Storage"), "Window group 2 \"Storage\": 1 can't be opened", "英文：打不開帶名字");
            Eq(zht.Saved(2, 5, "{0}{1}"), "視窗群組 2「{0}{1}」已儲存（5 個視窗）", "名字裡的大括號照字面（不是格式）");

            // 清單的字
            Eq(zht.ListTitle, "視窗群組", "繁中標題");
            Eq(zhs.ListTitle, "窗口组", "簡中標題");
            Eq(en.ListTitle, "Window Groups", "英文標題");
            Eq(zht.DisplayName(3, null), "群組 3", "繁中：沒取名寫群組 N");
            Eq(zhs.DisplayName(3, null), "窗口组 3", "簡中：沒取名寫窗口组 N（和標題、提示一致）");
            Eq(en.DisplayName(3, null), "Group 3", "英文：沒取名寫 Group N");
            Eq(zht.DisplayName(3, "倉庫"), "倉庫", "有名字寫名字");
            Eq(zht.WindowCount(3), "3 個", "繁中：N 個");
            Eq(zhs.WindowCount(3), "3 个", "簡中：N 个");
            Eq(en.WindowCount(3), "3 windows", "英文：N windows");
            Eq(en.WindowCount(1), "1 window", "英文：1 window");
            Eq(zht.TooltipHead("倉庫", 4), "倉庫：4 個視窗", "繁中：提示框第一行");
            Eq(zhs.TooltipHead("群组 3", 2), "群组 3：2 个窗口", "簡中：提示框第一行");
            Eq(en.TooltipHead("Storage", 4), "Storage: 4 windows", "英文：提示框第一行");
            Eq(en.TooltipHead("Storage", 1), "Storage: 1 window", "英文：提示框第一行單數");
            Check(zht.Rename == "改名" && zht.RenameOk == "確定" && zht.Delete == "刪除" && zht.DeleteSure == "確定？", "繁中：改名、確定、刪除、確定？");
            Check(zhs.Rename == "改名" && zhs.RenameOk == "确定" && zhs.Delete == "删除" && zhs.DeleteSure == "确定？", "簡中：改名、确定、删除、确定？");
            Check(en.Rename == "Rename" && en.RenameOk == "OK" && en.Delete == "Delete" && en.DeleteSure == "Sure?", "英文：Rename、OK、Delete、Sure?");
            Eq(zht.ListEmpty, "還沒有存過的群組", "繁中：沒有群組");
            Eq(zhs.ListEmpty, "还没有保存过的窗口组", "簡中：沒有群組");
            Eq(en.ListEmpty, "No saved groups yet", "英文：沒有群組");

            // 設定的標籤與說明
            Eq(zht.ListLabel, "群組清單", "繁中：設定標籤");
            Eq(zhs.ListLabel, "窗口组列表", "簡中：設定標籤");
            Eq(en.ListLabel, "Group list", "英文：設定標籤");
            // 2.7.0：加「換編號」，例子加滑鼠側鍵 Mouse5
            Eq(zht.ListTip, "打開群組清單的按鍵：列出存過的群組，點名字叫出那組，也能換編號、改名、刪除。\n例如 Ctrl+0，或滑鼠側鍵 Mouse5；留空＝不使用", "繁中：設定說明（例子另起一行）");
            Eq(en.ListTip, "Key that opens the group list: shows the saved groups; click a name to recall that group, or change its number, rename or delete it.\nE.g. Ctrl+0, or the mouse side button Mouse5; empty = not used", "英文：設定說明（例子另起一行）");
            Eq(zhs.ListTip, "打开窗口组列表的按键：列出保存过的窗口组，点名字调出那一组，也能换编号、改名、删除。\n例如 Ctrl+0，或鼠标侧键 Mouse5；留空＝不使用", "簡中：設定說明（定稿）");
            Check(zhs.ListTip.Contains("调出") && zhs.ListTip.Contains("保存") && zhs.ListTip.Contains("删除") && zhs.ListTip.Contains("Ctrl+0"), "簡中：設定說明用簡中用語（调出、保存、删除）");
            foreach (var txt in new[] { zht.ListLabel, zht.ListTip, zht.ListTitle, zht.ListEmpty, zht.DisplayName(1, null), zht.WindowCount(2), zht.Delete, zht.DeleteSure, zht.RenameOk, zht.TooltipHead("x", 2), zht.Saved(1, 2, "x") })
                Check(!txt.Contains("窗口") && !txt.Contains("组") && !txt.Contains("个") && !txt.Contains("删") && !txt.Contains("确") && !txt.Contains("开"), $"繁中清單的字沒有簡體字：{txt}");
        }

        /// <summary>清單的列：只列有視窗的組、照編號排、鍵的顯示與「—」、名字與標題。</summary>
        static void ListRows()
        {
            var counts = new Dictionary<int, int> { [5] = 6, [1] = 3, [3] = 2, [2] = 0, [20] = 1 };
            var names = new Dictionary<int, string> { [1] = "櫃台", [2] = "沒視窗的組", [5] = "  機器  " };
            var titles = new Dictionary<int, List<string>> { [1] = new List<string> { "燈牌", "", null, "食物", "  " } };
            var keys = new Dictionary<int, string> { [1] = "Ctrl+1", [3] = "Ctrl+3", [5] = "F1", [7] = "Ctrl+7" };
            var rows = Rules.BuildListRows(g => counts.TryGetValue(g, out var c) ? c : 0, g => names.TryGetValue(g, out var n) ? n : null,
                                           g => titles.TryGetValue(g, out var t) ? t : null, keys);
            Check(rows.Select(r => r.Group).SequenceEqual(new[] { 1, 3, 5, 20 }), $"只列有視窗的組、照編號排：{string.Join(",", rows.Select(r => r.Group))}");
            Eq(rows[0].Name, "櫃台", "名字");
            Eq(rows[1].Name, null, "沒取名是 null");
            Eq(rows[2].Name, "機器", "名字照整理（去空白）");
            Eq(rows[0].Count, 3, "視窗數");
            Eq(rows[0].Key, "Ctrl+1", "叫出鍵的顯示");
            Eq(rows[2].Key, "F1", "F 鍵照顯示");
            Eq(rows[3].Key, null, "沒設叫出鍵（或寫錯、重複）是 null");
            Eq(Rules.NoKey, "—", "沒有鍵時寫「—」");
            Check(rows[0].Titles.SequenceEqual(new[] { "燈牌", "食物" }), "標題略過空的");
            Eq(rows[1].Titles.Count, 0, "沒有標題時是空的清單");
            Eq(Rules.BuildListRows(_ => 0, _ => null, null, null).Count, 0, "一組都沒有存過：沒有列");
            Eq(Rules.BuildListRows(g => g == 20 ? 1 : 0, _ => null, null, null).Single().Key, null, "沒有叫出鍵的資料也不壞");
            Eq(Rules.ListMaxRowsWithoutScroll, 12, "超過 12 列才捲動");

            // 和 Keymap 接起來：重複、寫錯的叫出鍵沒有收下，清單那欄寫「—」（Settings.RecallKeys 只拿 Keymap 收下的叫出鍵）
            var custom = Defaults().ToList();
            custom[2] = ("Group2Recall", 2, false, "Ctrl+1"); // 和群組 1 重複
            var map = Keymap.Build(Rules.WithListEntry(Rules.DefaultListKey, custom), Resolve, GameDefaults());
            var recall = Rules.RecallKeyDisplays(map.Bindings); // Settings.RecallKeys 用的同一個函式
            Check(recall.ContainsKey(1) && !recall.ContainsKey(2) && !recall.ContainsKey(0), "重複的叫出鍵不在；清單的鍵不算叫出鍵");
            Eq(recall[1], "Ctrl+1", "叫出鍵的顯示");
            Check(!recall.ContainsKey(10), "沒設叫出鍵的組不在");
            Eq(recall.Count, 8, "預設 9 組裡群組 2 的重複了：8 個叫出鍵（儲存鍵不算）");
            Eq(Rules.RecallKeyDisplays(null).Count, 0, "沒有 Keymap 時是空的");
        }

        /// <summary>清單的位置：滑鼠右下 12，超出畫面往內推（離邊 8）。座標是圖層的本地座標（y 往上），範圍 -960～960、-540～540。</summary>
        static void ListPlacement()
        {
            const float minX = -960, minY = -540, maxX = 960, maxY = 540;
            Eq(Rules.PlaceList(0, 0, 400, 300, minX, minY, maxX, maxY), (12f, -12f), "平常：左上角在滑鼠右下 12");
            Eq(Rules.PlaceList(800, 0, 400, 300, minX, minY, maxX, maxY), (552f, -12f), "靠右邊：往左推到離邊 8");
            Eq(Rules.PlaceList(0, -400, 400, 300, minX, minY, maxX, maxY), (12f, -232f), "靠下面：往上推到離邊 8");
            Eq(Rules.PlaceList(900, -500, 400, 300, minX, minY, maxX, maxY), (552f, -232f), "右下角：兩個方向都推");
            Eq(Rules.PlaceList(-955, 535, 400, 300, minX, minY, maxX, maxY), (-943f, 523f), "左上角附近：照滑鼠右下（沒超出）");
            Eq(Rules.PlaceList(-2000, 2000, 400, 300, minX, minY, maxX, maxY), (-952f, 532f), "滑鼠在範圍外（左上）：推回離邊 8");
            Eq(Rules.PlaceList(0, 0, 3000, 2000, minX, minY, maxX, maxY), (-952f, 532f), "清單比畫面大：以左上角為準（標題列與 × 看得到）");
            Eq(Rules.ClampTopLeft(100, 200, 400, 300, minX, minY, maxX, maxY), (100f, 200f), "重畫：沒超出就不動");
            Eq(Rules.ClampTopLeft(100, -300, 400, 300, minX, minY, maxX, maxY), (100f, -232f), "重畫：變高了超出下面才往上推");
            Check(Rules.ListMouseOffset == 12f && Rules.ListEdgeMargin == 8f, "滑鼠右下 12、離邊 8");

            // 對齊螢幕像素（照遊戲 UIDragHandler.SnapToPixelGrid）
            Eq(Rules.SnapToPixel(10.3f, 1f), 10f, "scaleFactor 1：取整數");
            Eq(Rules.SnapToPixel(10.3f, 2f), 10.5f, "scaleFactor 2：對齊半個單位");
            Eq(Rules.SnapToPixel(-7.8f, 1f), -8f, "負數也對齊");
            Eq(Rules.SnapToPixel(10.3f, 0f), 10.3f, "scaleFactor 不合理時不動");
        }

        /// <summary>Esc 的判斷表（GroupList.ConsumeEscape）、清單開著時要直接關的狀態（GroupList.Tick）。</summary>
        static void ListEscape()
        {
            // 只有改名的 Esc 由清單用掉；關清單照遊戲的順序，在 CloseTopmostEscapeTarget 那一步（GroupList.CloseIfTopmost，離線測不到）
            Eq(Rules.DecideEscape(false, false, true, false), Rules.EscapeChoice.Ignore, "沒按 Esc：不管");
            Eq(Rules.DecideEscape(false, true, true, true), Rules.EscapeChoice.Ignore, "沒按 Esc 時其他都不看");
            Eq(Rules.DecideEscape(true, false, false, false), Rules.EscapeChoice.Ignore, "清單沒開：不管（遊戲照常）");
            Eq(Rules.DecideEscape(true, false, true, false), Rules.EscapeChoice.Ignore, "清單開著、沒改名：不用掉（照遊戲的順序，關清單在 CloseTopmostEscapeTarget）");
            Eq(Rules.DecideEscape(true, false, true, true), Rules.EscapeChoice.CancelRename, "改名中（輸入框還沒處理）：取消改名、清單留著");
            Eq(Rules.DecideEscape(true, true, true, false), Rules.EscapeChoice.AlreadyCanceled, "輸入框這一幀已經取消改名：用掉、清單留著");
            Eq(Rules.DecideEscape(true, true, false, false), Rules.EscapeChoice.AlreadyCanceled, "已經取消改名的那一幀，就算清單已經不在也用掉");
            Eq(Rules.DecideEscape(true, true, true, true), Rules.EscapeChoice.AlreadyCanceled, "已經取消改名優先於改名中");
            // 2.7.0 起編號選單：開著時 Esc 只關選單、清單留著；這一幀已經被別的路收掉的也用掉
            Eq(Rules.DecideEscape(true, false, true, false, true, false), Rules.EscapeChoice.CloseMenu, "編號選單開著：只關選單、清單留著");
            Eq(Rules.DecideEscape(true, false, true, true, true, false), Rules.EscapeChoice.CloseMenu, "選單與改名都成立時先關選單（最上面的先收）");
            Eq(Rules.DecideEscape(true, false, true, false, false, true), Rules.EscapeChoice.MenuAlreadyClosed, "選單這一幀已經收起來了：用掉、清單留著");
            Eq(Rules.DecideEscape(true, false, false, false, false, true), Rules.EscapeChoice.MenuAlreadyClosed, "選單這一幀已經收起來了，就算清單已經不在也用掉");
            Eq(Rules.DecideEscape(false, false, true, false, true, false), Rules.EscapeChoice.Ignore, "沒按 Esc：選單開著也不管");
            Eq(Rules.DecideEscape(true, false, true, false, false, false), Rules.EscapeChoice.Ignore, "選單沒開、沒改名：照遊戲的順序");
            Eq(Rules.DecideEscape(true, true, true, false, true, false), Rules.EscapeChoice.AlreadyCanceled, "輸入框這一幀已經取消改名：照舊用掉");
            Eq(Rules.DecideEscape(true, false, false, false, true, false), Rules.EscapeChoice.Ignore, "清單沒開（選單的旗標殘留）：不管，照遊戲");

            // 選了選單一項之後的那一下（審查後加）：雙擊間隔內、沒移動超過 8 像素才吃掉
            Eq(Rules.DoubleClickInterval(0.5f), 0.5f, "雙擊間隔：用遊戲的");
            Eq(Rules.DoubleClickInterval(0f), 0.3f, "雙擊間隔：遊戲的拿不到（0）用 0.3 秒");
            Eq(Rules.DoubleClickInterval(-1f), 0.3f, "雙擊間隔：不合理的值用 0.3 秒");
            Check(Rules.SwallowAfterMenuPick(0.1f, 0.3f, 0f, 0f), "0.1 秒、沒動：吃掉");
            Check(Rules.SwallowAfterMenuPick(0.3f, 0.3f, 3f, 4f), "剛好在間隔上、動了 5 像素：吃掉");
            Check(Rules.SwallowAfterMenuPick(0.2f, 0.3f, 8f, 0f), "剛好 8 像素：吃掉");
            Check(!Rules.SwallowAfterMenuPick(0.31f, 0.3f, 0f, 0f), "超過間隔：照常");
            Check(!Rules.SwallowAfterMenuPick(0.1f, 0.3f, 6f, 6f), "動了 8.5 像素：照常（移到別處點）");
            Check(!Rules.SwallowAfterMenuPick(0.1f, 0.3f, 0f, -40f), "往下移了一列：照常");
            Check(!Rules.SwallowAfterMenuPick(-0.1f, 0.3f, 0f, 0f), "時間倒退（不該發生）：照常");

            // 呼叫它的那條路（MenuPickGuard：GroupList.PressSwallowed 每幀問一次；FilterPress、雙擊、清單按鈕、選後擋點擊層都拿同一個結果）
            // 幀編號：選的那一幀是 100，之後的判斷用 101 以後（選的那一幀的按下不算，下面另外測）
            var guard = new MenuPickGuard();
            Check(!guard.Armed && !guard.Evaluate(1, 0f, 0.3f, true, 0f, 0f), "沒選過：不等、不吃");
            guard.Arm(100, 10f, 100f, 200f);
            Check(guard.Armed, "選了一項：開始等第二下");
            Check(!guard.Evaluate(101, 10.05f, 0.3f, false, 103f, 200f) && guard.Armed, "間隔內、原地、沒按：不吃，繼續等");
            Check(guard.Evaluate(102, 10.2f, 0.3f, true, 104f, 197f), "間隔內、沒移動超過 8 像素就按下：吃掉");
            Check(!guard.Armed, "吃掉之後不再等");
            Check(!guard.Evaluate(103, 10.25f, 0.3f, true, 100f, 200f), "第三下：照常（只吃一下）");
            guard.Arm(100, 10f, 100f, 200f);
            Check(!guard.Evaluate(101, 10.4f, 0.3f, false, 100f, 200f) && !guard.Armed, "過了間隔還沒按：不再等");
            Check(!guard.Evaluate(102, 10.41f, 0.3f, true, 100f, 200f), "過了間隔後按：照常");
            guard.Arm(100, 10f, 100f, 200f);
            Check(!guard.Evaluate(101, 10.05f, 0.3f, false, 100f, 240f) && !guard.Armed, "滑鼠移開超過門檻：不再等");
            Check(!guard.Evaluate(102, 10.1f, 0.3f, true, 100f, 200f), "移開又回到原處按：照常（不再等了，和擋點擊層的說法一致）");
            guard.Arm(100, 10f, 100f, 200f);
            Check(!guard.Evaluate(101, 10.1f, 0.3f, true, 100f, 230f) && !guard.Armed, "第一下按在別處：照常，也不再等");
            guard.Arm(100, 10f, 100f, 200f);
            Check(!guard.Evaluate(101, 9.9f, 0.3f, true, 100f, 200f) && !guard.Armed, "時間倒退（不該發生）：照常、不再等");
            guard.Arm(100, 10f, 100f, 200f);
            guard.Disarm();
            Check(!guard.Armed && !guard.Evaluate(101, 10.1f, 0.3f, true, 100f, 200f), "Disarm（清單關掉）：不再等");

            // 選的那一幀的按下不算（GPT 審查 2026-12-13-2126-release #3）：按下與放開在同一幀時，那一幀稍後讀到的「按下了」是選的那一下本身
            guard.Arm(100, 10f, 100f, 200f);
            Check(!guard.Evaluate(100, 10f, 0.3f, true, 100f, 200f) && guard.Armed, "選的那一幀按下：不吃、還在等");
            Check(guard.Evaluate(101, 10.1f, 0.3f, true, 101f, 200f), "接著下一幀在間隔內、原地按下：吃掉（真正的第二下照常擋）");
            Check(!guard.Armed, "同一幀不算之後吃掉第二下：不再等");
            guard.Arm(100, 10f, 100f, 200f);
            Check(!guard.Evaluate(100, 10f, 0.3f, false, 100f, 200f) && guard.Armed, "選的那一幀沒按：照舊，還在等");
            guard.Arm(100, 10f, 100f, 200f);
            Check(!guard.Evaluate(100, 10f, 0.3f, true, 100f, 200f) && guard.Armed, "選的那一幀按下（又一次）：不吃、還在等");
            Check(!guard.Evaluate(101, 10.4f, 0.3f, false, 100f, 200f) && !guard.Armed, "之後過了間隔還沒按：不再等");
            Check(!guard.Evaluate(102, 10.45f, 0.3f, true, 100f, 200f), "過了間隔才按：照常");
            guard.Arm(100, 10f, 100f, 200f);
            guard.Arm(105, 10.2f, 100f, 200f);
            Check(!guard.Evaluate(105, 10.2f, 0.3f, true, 100f, 200f) && guard.Armed, "又選了一次：不算的是新選的那一幀");
            // 10.45：從新選的 10.2 算是 0.25（間隔內），從舊的 10.0 算是 0.45（超過）——Arm 沒更新時間的話這條會失敗
            Check(guard.Evaluate(106, 10.45f, 0.3f, true, 100f, 200f), "又選了一次：間隔從新選的那一刻算，下一幀原地按下吃掉");

            // 吃掉的那一下，從按下到那顆鍵放開（ClickSwallow：GroupList.SwallowingClicks；GPT 審查 2026-12-13-2218-release #2、#3）
            // Query(幀, 擋的那顆鍵這一幀放開了, 按著)
            var sw = new ClickSwallow();
            Check(!sw.Active && !sw.Query(1, false, true) && !sw.Query(1, true, false), "沒開始：不擋");
            Check(!sw.IsButton(0) && !sw.IsButton(1), "沒開始：哪顆鍵都不是擋的那顆");
            sw.Start(0, 200);
            Check(sw.Query(200, false, true), "按下那一幀：擋");
            Check(sw.Query(201, false, true) && sw.Query(205, false, true), "按著：擋");
            Check(sw.Query(206, true, false), "放開那一幀：擋（清單按鈕的點擊回呼在這一幀才來）");
            Check(sw.Query(206, true, false) && sw.Query(206, true, false), "放開那一幀再問：答案一樣");
            Check(!sw.Query(207, false, false) && !sw.Active, "放開的下一幀：不擋、結束");
            Check(!sw.Query(208, false, true), "結束之後再按下：不擋");
            // #2：第 R 幀放開、第 R+1 幀又按下（按著），以前要等某一幀所有鍵都沒按著才清，第三下也被擋
            sw.Start(0, 300);
            Check(sw.Query(301, false, true) && sw.Query(302, true, false), "按著、第 302 幀放開：擋");
            Check(!sw.Query(303, false, true), "第 303 幀又按下（按著）：不擋（下一下照常，#2）");
            Check(!sw.Query(304, false, true) && !sw.Query(305, true, false), "之後一直連點：都不擋");
            // 按下與放開在同一幀（幀率很低、點得很快）
            sw.Start(1, 400);
            Check(sw.Query(400, true, false), "按下與放開同一幀：那一幀擋");
            Check(sw.Query(400, true, false), "同一幀再問：答案一樣");
            Check(!sw.Query(401, false, false), "下一幀：不擋");
            // 放開那一幀沒人問到（失焦這類），之後問到時那顆鍵沒按著
            sw.Start(0, 500);
            Check(sw.Query(501, false, true), "按著：擋");
            Check(!sw.Query(510, false, false) && !sw.Active, "放開那一幀沒人問，之後問到時沒按著：不擋、結束");
            // 按下的那一幀 held 是 false（不該發生）：照樣擋，因為是按下那一幀
            sw.Start(2, 600);
            Check(sw.Query(600, false, false), "按下那一幀沒按著（不該發生）：照樣擋");
            Check(sw.Query(600, false, false), "按下那一幀再問：答案一樣");
            Check(sw.Query(601, false, true), "之後按著：照樣擋");
            // 按著的同一幀問兩次
            Check(sw.Query(602, false, true) && sw.Query(602, false, true), "按著的同一幀問兩次：答案一樣");
            // #3：擋右鍵時，左鍵放開不是擋的那顆（選後擋點擊層不拆）
            sw.Start(1, 700);
            Check(!sw.IsButton(0), "擋右鍵時：左鍵不是擋的那顆（#3）");
            Check(sw.IsButton(1), "擋右鍵時：右鍵是擋的那顆");
            Check(!sw.IsButton(2), "擋右鍵時：中鍵不是擋的那顆");
            Eq(sw.Button, 1, "擋的是右鍵");
            sw.Stop();
            Check(!sw.Active && !sw.Query(701, false, true) && !sw.IsButton(1), "Stop（清單關掉）之後：不擋，右鍵也不是擋的那顆");
            // 又開始一次：放開的幀從頭記
            sw.Start(0, 800);
            Check(sw.Query(801, true, false) && !sw.Query(802, false, false), "結束後又開始一次：照新的那一下算");
            sw.Start(0, 900);
            Check(sw.Query(900, false, true) && sw.Query(901, false, true), "結束後又開始一次：按著照樣擋");
            // 不經過 Stop 直接重新開始（只讀審查後補）：Start 沒把放開的幀清掉的話，第 1000 幀會被當成「放開之後」
            sw.Start(0, 950);
            Check(sw.Query(951, true, false), "記下第 951 幀放開");
            sw.Start(0, 1000);
            Check(sw.Query(1000, false, true) && sw.Query(1001, false, true), "沒 Stop 就重新開始：上一次記的放開幀不留到新的一次");
            // 放開那一幀，擋的那顆鍵照樣是「擋的那顆」（選後擋點擊層在這一幀收到它的放開，靠這個決定拆）
            sw.Start(1, 1100);
            Check(sw.Query(1105, true, false) && sw.IsButton(1) && !sw.IsButton(0), "放開那一幀：右鍵仍是擋的那顆、左鍵不是");

            // 參數順序：外出、結算畫面、設定按鍵、暫停選單、選項。圖釘、協調器、漏斗開始挑選時不關，不在參數裡
            string R(int on) => Rules.ListCloseReason(on == 0, on == 1, on == 2, on == 3, on == 4);
            Eq(R(-1), null, "全部 false：不關（點外面、別的輸入框拿到焦點都不關）");
            Check(R(0) != null && R(0).Contains("外出"), "外出：關");
            Check(R(1) != null && R(1).Contains("結算"), "結算畫面開著：關");
            Check(R(2) != null && R(2).Contains("設定按鍵"), "選項正在設定按鍵：關");
            Check(R(3) != null && R(3).Contains("暫停選單"), "暫停選單開著：關");
            Check(R(4) != null && R(4).Contains("選項開著"), "選項開著：關");
        }

        /// <summary>
        /// 群組清單的換編號（2.7.0，GroupRecord.MoveGroup）：對調、搬到空的、選自己、名字跟著走、沒名字的不多寫 names、
        /// tabs 與不認得的欄位保留（寫檔讀回也在）；「再按一次」的記憶跟著內容走（Rules.RemapGroupKeys／RemapGroup）。
        /// </summary>
        static void ListMove()
        {
            var files = new Dictionary<string, string>();
            var store = new GroupStore(name => files.TryGetValue(name, out var t) ? t : null, (name, text) => files[name] = text, _ => { });
            var r = store.Load(5, "run");
            var tabbed = new WindowEntry { Id = 11, X = 1, Y = 2, Title = "儲藏區", Tabs = "2", Extra = new Dictionary<string, JToken> { ["future"] = 7 } };
            r.Set(1, new[] { tabbed, new WindowEntry { Id = 12, X = 3, Y = 4, Title = "櫃台" } });
            r.Set(3, new[] { new WindowEntry { Id = 31 } });
            r.Set(4, new[] { new WindowEntry { Id = 41 } });
            r.SetName(1, "倉庫");
            r.SetName(3, "機器");

            // 對調：視窗清單（位置、分頁、不認得的欄位）與名字一起換
            Eq(r.MoveGroup(1, 3), GroupMove.Swapped, "1 換到有組的 3：對調");
            Check(r.Get(3).Select(e => e.Id).SequenceEqual(new[] { 11, 12 }) && r.Get(1).Select(e => e.Id).SequenceEqual(new[] { 31 }), "對調：兩組的視窗清單互換（順序不變）");
            Check(r.Get(3)[0].X == 1 && r.Get(3)[0].Y == 2 && r.Get(3)[0].Tabs == "2", "對調：位置與分頁跟著走");
            Check(r.Get(3)[0].Extra != null && (int)r.Get(3)[0].Extra["future"] == 7, "對調：不認得的欄位跟著走");
            Eq(r.GetName(3), "倉庫", "對調：名字跟著內容到 3");
            Eq(r.GetName(1), "機器", "對調：3 的名字到 1");
            // 有名字和沒名字的對調：沒取名的組名字跟著編號
            Eq(r.MoveGroup(1, 4), GroupMove.Swapped, "1（機器）和 4（沒名字）對調");
            Eq(r.GetName(4), "機器", "有名字的那組換到 4，名字跟著");
            Eq(r.GetName(1), null, "沒取名的那組換到 1：沒有名字（顯示成群組 1）");
            Check(r.Get(1).Single().Id == 41 && r.Get(4).Single().Id == 31, "對調後內容正確");

            // 搬到空的：原本的編號空出來，不留空的清單
            Eq(r.MoveGroup(4, 9), GroupMove.Moved, "4 換到空的 9：搬過去");
            Check(r.Get(9).Single().Id == 31 && r.Get(4).Count == 0, "搬過去：內容在 9，4 空了");
            Check(!r.Groups.ContainsKey("4"), "搬走後原本的編號不留空的清單（和清空一樣）");
            Eq(r.GetName(9), "機器", "搬過去：名字跟著");
            Eq(r.GetName(4), null, "搬過去：原本的編號沒有名字");

            // 不動的情況：選自己、編號超出、從空的組
            Eq(r.MoveGroup(9, 9), GroupMove.None, "選自己的編號：不動");
            Eq(r.MoveGroup(9, 0), GroupMove.None, "目標 0：不動");
            Eq(r.MoveGroup(9, 21), GroupMove.None, "目標 21：不動");
            Eq(r.MoveGroup(0, 9), GroupMove.None, "來源 0：不動");
            Eq(r.MoveGroup(5, 9), GroupMove.None, "來源是空的組：不動");
            Check(r.Get(9).Single().Id == 31 && r.GetName(9) == "機器", "不動的時候資料沒變");

            // 搬到空的編號，那裡殘留舊名字（手改的檔、2.2.0 清空時沒刪的）：換成搬過去那組的，沒名字就拿掉
            r.SetName(15, "殘留");
            Eq(r.MoveGroup(1, 15), GroupMove.Moved, "沒名字的 1 搬到空的 15");
            Eq(r.GetName(15), null, "空的編號殘留的名字不會冒出來");
            r.SetName(16, "殘留");
            Eq(r.MoveGroup(9, 16), GroupMove.Moved, "有名字的 9 搬到空的 16");
            Eq(r.GetName(16), "機器", "殘留的名字換成搬過去那組的");

            // 目標在檔案裡是空陣列或 null、又殘留名字（手改的檔）：當成空的，搬過去、名字換掉
            foreach (var target in new[] { "[]", "null" })
            {
                files["slot_7.json"] = "{\"version\":1,\"slot\":7,\"runId\":\"run\",\"groups\":{\"1\":[{\"id\":5,\"x\":1,\"y\":2}],\"5\":" + target +
                                       "},\"names\":{\"1\":\"甲\",\"5\":\"殘留\"}}";
                var hand = store.Load(7, "run");
                Eq(hand.MoveGroup(1, 5), GroupMove.Moved, $"目標是 \"5\": {target}：當成空的，搬過去");
                Check(hand.Get(5).Single().Id == 5 && hand.Get(1).Count == 0 && !hand.Groups.ContainsKey("1"), $"目標是 {target}：內容搬到 5、1 空出來");
                Eq(hand.GetName(5), "甲", $"目標是 {target}：殘留的名字換成搬過去那組的");
                Eq(hand.GetName(1), null, $"目標是 {target}：1 沒有名字");
            }

            // 寫檔、讀回：視窗、分頁、不認得的欄位、名字都在
            store.Save(r);
            var back = store.Load(5, "run");
            Check(back.Get(3).Select(e => e.Id).SequenceEqual(new[] { 11, 12 }) && back.Get(3)[0].Tabs == "2", "讀回：3 的視窗與分頁");
            Check(back.Get(3)[0].Extra != null && (int)back.Get(3)[0].Extra["future"] == 7, "讀回：不認得的欄位還在");
            Eq(back.GetName(3), "倉庫", "讀回：名字");
            Check(back.Get(15).Single().Id == 41 && back.Get(16).Single().Id == 31 && back.Get(1).Count == 0 && back.Get(9).Count == 0, "讀回：搬過的編號");
            var json = JObject.Parse(files["slot_5.json"]);
            Check(json["groups"]?["1"] == null && json["groups"]?["9"] == null, "空出來的編號不寫進 groups");

            // 兩組都沒名字：換來換去 names 不多建一份，檔案照舊不寫 names
            var plain = store.Load(6, "run");
            plain.Set(2, new[] { new WindowEntry { Id = 21 } });
            plain.Set(7, new[] { new WindowEntry { Id = 71 } });
            Eq(plain.MoveGroup(2, 7), GroupMove.Swapped, "沒名字的兩組對調");
            Eq(plain.MoveGroup(7, 12), GroupMove.Moved, "沒名字的搬到空的");
            Check(plain.Names == null, "沒名字的組換編號：不多建 names");
            store.Save(plain);
            Check(JObject.Parse(files["slot_6.json"]).Property("names") == null, "沒名字的檔照舊不寫 names");

            // 「再按一次」的記憶跟著內容走（Groups._recalled、_pendingGroup）
            var mem = new Dictionary<int, string> { [1] = "a", [3] = "c", [5] = "e" };
            Rules.RemapGroupKeys(mem, 1, 3, GroupMove.Swapped);
            Check(mem.Count == 3 && mem[3] == "a" && mem[1] == "c" && mem[5] == "e", "對調：兩組的記憶互換，別組不動");
            mem = new Dictionary<int, string> { [1] = "a", [5] = "e" };
            Rules.RemapGroupKeys(mem, 1, 3, GroupMove.Swapped);
            Check(mem.Count == 2 && mem[3] == "a" && !mem.ContainsKey(1), "對調時只有一組有記憶：跟著換過去，另一組沒有");
            mem = new Dictionary<int, string> { [2] = "b", [8] = "過時的" };
            Rules.RemapGroupKeys(mem, 2, 8, GroupMove.Moved);
            Check(mem.Count == 1 && mem[8] == "b", "搬到空的：記憶跟過去，空的那組過時的記憶丟掉");
            mem = new Dictionary<int, string> { [8] = "過時的" };
            Rules.RemapGroupKeys(mem, 2, 8, GroupMove.Moved);
            Check(mem.Count == 0, "搬到空的、只有目標有舊紀錄：舊紀錄丟掉，什麼都不留");
            mem = new Dictionary<int, string> { [2] = "b" };
            Rules.RemapGroupKeys(mem, 2, 8, GroupMove.None);
            Check(mem.Count == 1 && mem[2] == "b", "沒換：記憶不動");
            Eq(Rules.RemapGroup(1, 1, 3, GroupMove.Swapped), 3, "待記的組 1 對調到 3");
            Eq(Rules.RemapGroup(3, 1, 3, GroupMove.Swapped), 1, "待記的組 3 對調到 1");
            Eq(Rules.RemapGroup(5, 1, 3, GroupMove.Swapped), 5, "別組不動");
            Eq(Rules.RemapGroup(1, 1, 3, GroupMove.Moved), 3, "搬過去：待記的組跟著");
            Eq(Rules.RemapGroup(3, 1, 3, GroupMove.Moved), 0, "搬過去：空的那組待記的丟掉");
            Eq(Rules.RemapGroup(1, 1, 3, GroupMove.None), 1, "沒換：不動");
        }

        /// <summary>
        /// 編號選單（2.7.0）：1～20 每項的叫出鍵與名字（空的寫「（空）」）、三語系的字、位置（開在編號鈕下面，放不下開在上面）、
        /// 一次看得到幾項（放不下 20 項才捲動）。
        /// </summary>
        static void ListMenu()
        {
            var counts = new Dictionary<int, int> { [1] = 3, [3] = 2, [5] = 0, [20] = 1 };
            var names = new Dictionary<int, string> { [1] = "  倉庫 ", [5] = "殘留的名字" };
            var keys = new Dictionary<int, string> { [1] = "Ctrl+1", [5] = "Mouse4", [20] = "" };
            var menu = Rules.BuildMenuEntries(g => counts.TryGetValue(g, out var c) ? c : 0, g => names.TryGetValue(g, out var n) ? n : null, keys);
            Eq(menu.Count, 20, "1～20 每個編號一項");
            Check(menu.Select(e => e.Group).SequenceEqual(Enumerable.Range(1, 20)), "照編號排");
            Check(menu[0].Used && menu[0].Name == "倉庫" && menu[0].Key == "Ctrl+1", "有視窗、有名字（照整理）、有叫出鍵");
            Check(menu[2].Used && menu[2].Name == null && menu[2].Key == null, "有視窗、沒名字、沒叫出鍵");
            Check(!menu[4].Used && menu[4].Name == null && menu[4].Key == "Mouse4", "沒視窗的編號：殘留的名字不列，叫出鍵照列");
            Check(menu[19].Used && menu[19].Key == null, "叫出鍵是空字串：當成沒有（顯示「—」）");
            Check(!menu[1].Used, "沒存過的編號：空的");
            Eq(Rules.BuildMenuEntries(_ => 0, _ => null, null).Count(e => e.Used), 0, "沒有叫出鍵的資料、一組都沒有也不壞");

            var en = LangTexts.For(Lang.En);
            var zht = LangTexts.For(Lang.ZhHant);
            var zhs = LangTexts.For(Lang.ZhHans);
            Eq(zht.MenuName(menu[0]), "倉庫", "繁中：有名字寫名字");
            Eq(zht.MenuName(menu[2]), "群組 3", "繁中：沒名字寫群組 N（和清單一樣）");
            Eq(zht.MenuName(menu[4]), "（空）", "繁中：空的編號寫（空）");
            Eq(zhs.MenuName(menu[4]), "（空）", "簡中：空的編號寫（空）");
            Eq(zhs.MenuName(menu[2]), "窗口组 3", "簡中：沒名字寫窗口组 N");
            Eq(en.MenuName(menu[4]), "(empty)", "英文：空的編號寫 (empty)");
            Eq(en.MenuName(menu[2]), "Group 3", "英文：沒名字寫 Group N");
            // 編號鈕的提示框
            Eq(zht.NumberTip, "換到別的編號：選有組的＝對調，選空的＝搬過去", "繁中：編號鈕的提示框");
            Eq(zhs.NumberTip, "换到别的编号：选有组的＝对调，选空的＝搬过去", "簡中：編號鈕的提示框");
            Eq(en.NumberTip, "Move to another number: pick a used one to swap, an empty one to move there", "英文：編號鈕的提示框");
            Check(!zht.NumberTip.Contains("换") && !zht.NumberTip.Contains("别") && !zht.NumberTip.Contains("调") && !zht.NumberTip.Contains("过"), "繁中編號鈕的字沒有簡體字");

            // 位置（圖層座標，範圍 -960～960、-540～540；編號鈕左上 (100,200)、左下 (100,168)）
            const float minX = -960, minY = -540, maxX = 960, maxY = 540;
            Eq(Rules.PlaceMenu(100, 200, 168, 300, 400, minX, minY, maxX, maxY), (100f, 166f), "平常：開在編號鈕下面（空 2）、左邊對齊");
            Eq(Rules.PlaceMenu(100, -300, -332, 300, 400, minX, minY, maxX, maxY), (100f, 102f), "下面放不下、上面放得下：開在編號鈕上面");
            Eq(Rules.PlaceMenu(100, 200, 168, 300, 1060, minX, minY, maxX, maxY), (100f, 528f), "上下都放不下：照下面的位置往內推（蓋到按鈕）");
            Eq(Rules.PlaceMenu(800, 200, 168, 300, 400, minX, minY, maxX, maxY), (652f, 166f), "靠右邊：往左推到離邊 8");
            // 一次看得到幾項：20 項的高（20×32＋19×2＋上下各 6＝690）放得下就不捲動
            Eq(Rules.MenuVisibleRows(1064), 20, "1080 高的畫面：20 項都放得下（不捲動）");
            Eq(Rules.MenuVisibleRows(690), 20, "剛好放得下 20 項");
            Eq(Rules.MenuVisibleRows(689), 19, "差一點：捲動，看得到 19 項");
            Eq(Rules.MenuVisibleRows(400), 11, "400 高：看得到 11 項");
            Eq(Rules.MenuVisibleRows(50), Rules.MenuMinVisibleRows, "很矮也至少看得到 5 項");
        }

        /// <summary>
        /// 2.7.0 的設定說明9 種語言都看：叫出鍵的例子有側鍵 Mouse4、群組清單鍵的有 Mouse5、儲存鍵不舉側鍵；
        /// 編號鈕的提示框與「（空）」有字、一行、夠短。按鍵名稱與 Mouse4、Mouse5 不翻。
        /// </summary>
        static void SideButtonTexts()
        {
            foreach (var lang in new[] { "en", "zh", "zh-Hant", "ja", "de", "ru", "fr", "es", "pl" })
            {
                var st = LangTexts.For(lang);
                var recall = st.ConfigTip(3, false).Split('\n');
                var save = st.ConfigTip(3, true);
                var list = st.ListTip.Split('\n');
                Check(recall.Length == 2 && recall[1].Contains("Mouse4") && !recall[1].Contains("Mouse5") && recall[1].Contains("Ctrl+3") && recall[1].Contains("F5"),
                    $"{lang}：叫出鍵的例子有 Ctrl+3、F5 與側鍵 Mouse4");
                Check(!save.Contains("Mouse"), $"{lang}：儲存鍵的例子不舉側鍵");
                Check(list.Length == 2 && list[1].Contains("Mouse5") && !list[1].Contains("Mouse4") && list[1].Contains("Ctrl+0"), $"{lang}：群組清單鍵的例子有 Ctrl+0 與側鍵 Mouse5");
                var tip = st.NumberTip;
                Check(!string.IsNullOrEmpty(tip) && tip != "number_tip" && !tip.Contains("\n"), $"{lang}：編號鈕的提示框有字、一行：{tip}");
                var empty = st.MenuName(new Rules.MenuEntry { Group = 4, Used = false });
                Check(!string.IsNullOrEmpty(empty) && empty != "number_empty" && empty.Length <= 10, $"{lang}：空的編號那欄有字、夠短：{empty}");
            }
        }

        /// <summary>設定「清單再按一次」與設定說明的寫法（換行、{0}、不寫預設）。</summary>
        static void ListAgainAndTips()
        {
            Eq(Rules.ParseListAgain("Close"), ListAgainMode.Close, "Close＝關掉清單");
            Eq(Rules.ParseListAgain("Move to mouse"), ListAgainMode.MoveToMouse, "Move to mouse＝移到滑鼠旁邊");
            Eq(Rules.ParseListAgain(null), ListAgainMode.Close, "沒有值：關掉清單");
            Eq(Rules.ParseListAgain("move to mouse"), ListAgainMode.Close, "不認得的值（大小寫不同也算）：關掉清單");
            Eq(Rules.ParseListAgain("別的"), ListAgainMode.Close, "不認得的值：關掉清單");
            Check(Rules.ListAgainChoices.SequenceEqual(new[] { "Close", "Move to mouse" }), "下拉兩個選項、順序");
            Eq(Rules.ListAgainDefault, "Close", "預設關掉清單（原本的行為）");
            Check(Rules.ListAgainChoices.Contains(Rules.ListAgainDefault), "預設值在選項裡（不然遊戲會一直換回預設）");
            Eq(Rules.ListAgainEntryName, "ListAgain", "設定的名稱");

            var en = LangTexts.For(Lang.En);
            var zht = LangTexts.For(Lang.ZhHant);
            var zhs = LangTexts.For(Lang.ZhHans);
            Eq(zht.ListAgainLabel, "清單再按一次", "繁中：清單再按一次");
            Eq(zhs.ListAgainLabel, "列表再按一次", "簡中：列表再按一次");
            Eq(en.ListAgainLabel, "List: press again", "英文：List: press again");
            Eq(zht.ListAgainTip, "清單開著時再按一次群組清單的鍵：\nClose＝關掉清單\nMove to mouse＝不關，把清單移到滑鼠旁邊", "繁中：清單再按一次的說明（定稿）");
            Eq(en.ListAgainTip, "When the group list is open, pressing its key again:\nClose = close the list\nMove to mouse = keep it open and move it next to the mouse", "英文：清單再按一次的說明（定稿）");
            Eq(zhs.ListAgainTip, "列表打开时再按一次窗口组列表的按键：\nClose＝关掉列表\nMove to mouse＝不关，把列表移到鼠标旁边", "簡中：清單再按一次的說明（定稿）");
            // 2.6.0 起不寫「先關掉其他箱子、機器視窗」：設定「關掉其他視窗」關著時不關，改由那個設定的說明講
            // 2.7.0 起叫出的例子加滑鼠側鍵 Mouse4，儲存的照舊（不鼓勵單獨一顆側鍵當儲存）
            Eq(zht.ConfigTip(3, false), "叫出視窗群組 3 的按鍵：把這組的箱子、機器視窗開在存的位置。\n例如 Ctrl+3、F5，或滑鼠側鍵 Mouse4；留空＝不使用", "繁中：叫出的說明（{0} 套得進去、例子另起一行）");
            Eq(en.ConfigTip(3, false), "Key that recalls group 3: opens this group's container/machine windows where they were saved.\nE.g. Ctrl+3, F5, or the mouse side button Mouse4; empty = not used", "英文：叫出的說明（2.6.0 起不寫關掉其他視窗）");
            Eq(en.ConfigTip(12, true), "Key that saves the open container/machine windows as group 12; with none open, it clears the group.\nE.g. Ctrl+Shift+3, Shift+F5; empty = not used", "英文：儲存的說明（{0} 套得進去）");
            Eq(zhs.ConfigTip(7, false), "调出窗口组 7 的按键：把这一组的箱子、机器窗口打开在保存的位置。\n例如 Ctrl+3、F5，或鼠标侧键 Mouse4；留空＝不使用", "簡中：叫出的說明（{0} 套得進去）");
            Eq(zht.CloseLockedTip, "有裝一鍵關窗 mod 時才有作用。\n再按一次關掉這組時，鎖住的視窗也關；只在「再按一次」選了 Close if all open 或 Close if unmoved 時。", "繁中：也關鎖住的（開頭寫要有一鍵關窗 mod）");
            Eq(en.CloseLockedTip, "Only works with the Close All Windows mod installed.\nWhen pressing the recall key again closes the group, also close its locked windows; only when \"Press again\" is Close if all open or Close if unmoved.", "英文：也關鎖住的");
            Eq(zht.TabsTip, "儲存群組時也記下每個視窗選的分頁，叫出時切回去（儲物分頁，以及有些機器視窗裡的分頁）。\n只對開著這個設定時儲存的群組有作用。", "繁中：也記儲物分頁（縮短）");

            foreach (var lang in new[] { Lang.En, Lang.ZhHans, Lang.ZhHant })
            {
                var st = LangTexts.For(lang);
                int Lines(string t) => t.Split('\n').Length;
                Eq(Lines(st.RepeatTip), 4, $"{lang}「再按一次」：開頭一行＋三個選項各一行");
                Eq(Lines(st.ListAgainTip), 3, $"{lang}「清單再按一次」：開頭一行＋兩個選項各一行");
                foreach (var choice in Rules.ListAgainChoices)
                    Check(st.ListAgainTip.Split('\n').Any(l => l.StartsWith(choice, StringComparison.Ordinal)), $"{lang}「清單再按一次」的選項 {choice} 一個一行");
                foreach (var choice in Rules.RepeatChoices)
                    Check(st.RepeatTip.Split('\n').Any(l => l.StartsWith(choice, StringComparison.Ordinal)), $"{lang}「再按一次」的選項 {choice} 一個一行");
                Eq(Lines(st.CloseLockedTip), 2, $"{lang}「也關鎖住的」兩行");
                Eq(Lines(st.TabsTip), 2, $"{lang}「也記儲物分頁」兩行");
                Eq(Lines(st.ListTip), 2, $"{lang}「群組清單」：例子另起一行");
                foreach (var save in new[] { false, true })
                {
                    var tip = st.ConfigTip(5, save);
                    Eq(Lines(tip), 2, $"{lang} 按鍵的說明：例子另起一行（{(save ? "儲存" : "叫出")}）");
                    Check(tip.Contains("5") && !tip.Contains("{0}"), $"{lang} 按鍵的說明：{{0}} 換成群組編號");
                }
                Check(st.CloseLockedTip.Contains("mod"), $"{lang}「也關鎖住的」寫明一鍵關窗是 mod");
                foreach (var t in new[] { st.RepeatTip, st.CloseLockedTip, st.TabsTip, st.ListTip, st.ListAgainTip, st.ConfigTip(1, false), st.ConfigTip(1, true) })
                    Check(!t.Contains("預設") && !t.Contains("默认") && !t.Contains("default", StringComparison.OrdinalIgnoreCase), $"{lang} 說明不寫哪個是預設：{t.Split('\n')[0]}");
            }
            foreach (var txt in new[] { zht.ListAgainLabel, zht.ListAgainTip })
                Check(!txt.Contains("窗口") && !txt.Contains("关") && !txt.Contains("开") && !txt.Contains("鼠标"), $"繁中清單再按一次的字沒有簡體字：{txt}");
        }

        /// <summary>
        /// 2.6.0 的設定「關掉其他視窗」的三語系定稿；「再按一次」的 Rearrange 那行不再寫關掉多開的（開關關著時不對）。
        /// 9 種語言都看：說明兩行、不提一鍵關窗（使用者定）、不寫預設。
        /// </summary>
        static void CloseOthersTexts()
        {
            var en = LangTexts.For(Lang.En);
            var zht = LangTexts.For(Lang.ZhHant);
            var zhs = LangTexts.For(Lang.ZhHans);
            Eq(en.CloseOthersLabel, "Close other windows", "英文：Close other windows");
            Eq(zhs.CloseOthersLabel, "关掉其他窗口", "簡中：关掉其他窗口");
            Eq(zht.CloseOthersLabel, "關掉其他視窗", "繁中：關掉其他視窗");
            Eq(en.CloseOthersTip, "When recalling a group, close the windows that aren't in it.\nWhen off, only this group opens and other windows stay open.", "英文：關掉其他視窗的說明（定稿）");
            Eq(zhs.CloseOthersTip, "调出一组时，关掉不在这一组的窗口。\n这个设置关闭时，只开这一组，其他窗口留着。", "簡中：關掉其他視窗的說明（定稿）");
            Eq(zht.CloseOthersTip, "叫出一組時，關掉不在這組的視窗。\n這個設定關掉時，只開這組，其他視窗留著。", "繁中：關掉其他視窗的說明（定稿）");
            foreach (var txt in new[] { zht.CloseOthersLabel, zht.CloseOthersTip })
                Check(!txt.Contains("窗口") && !txt.Contains("这") && !txt.Contains("关") && !txt.Contains("开") && !txt.Contains("设"), $"繁中關掉其他視窗的字沒有簡體字：{txt}");

            string Rearrange(LangTexts st) => st.RepeatTip.Split('\n').FirstOrDefault(l => l.StartsWith(Rules.RepeatRearrange, StringComparison.Ordinal));
            Eq(Rearrange(en), "Rearrange = put the windows back every time and reopen the closed ones", "英文：Rearrange 那行不寫關掉多開的");
            Eq(Rearrange(zhs), "Rearrange＝重新排好：每次都摆回原位，补开关掉的", "簡中：Rearrange 那行不寫关掉多开的");
            Eq(Rearrange(zht), "Rearrange＝重新排好：每次都擺回原位，補開關掉的", "繁中：Rearrange 那行不寫關掉多開的");

            foreach (var lang in new[] { "en", "zh", "zh-Hant", "ja", "de", "ru", "fr", "es", "pl" })
            {
                var st = LangTexts.For(lang);
                var label = st.CloseOthersLabel;
                var tip = st.CloseOthersTip;
                Check(!string.IsNullOrEmpty(label) && label != "close_others_label" && label.Length <= 26, $"{lang} 關掉其他視窗的標籤有字、夠短：{label}");
                Eq(tip.Split('\n').Length, 2, $"{lang} 關掉其他視窗的說明兩行（做什麼＋關著時）");
                Check(!tip.Contains("Close All Windows") && !tip.Contains("一鍵關窗") && !tip.Contains("一键关窗") && !tip.Contains("mod", StringComparison.OrdinalIgnoreCase),
                    $"{lang} 關掉其他視窗的說明不提一鍵關窗：{tip}");
                Check(!tip.Contains("預設") && !tip.Contains("默认") && !tip.Contains("default", StringComparison.OrdinalIgnoreCase), $"{lang} 關掉其他視窗的說明不寫預設");
                Eq(st.RepeatTip.Split('\n').Length, 4, $"{lang}「再按一次」照舊四行");
                Check(Rearrange(st) != null, $"{lang}「再按一次」照舊有 Rearrange 那行");
            }
        }

        // ── 多語系（2.4.0） ──

        /// <summary>
        /// Loc 的挑法（LocPick，照視窗分頁的測試）：最長字串模式在西文裡挑最寬的（多行比各行寬度的總和、同寬照 en、de、fr、es、ru、pl 取前面的、
        /// 不在西文清單的不看、全沒有回傳 null）；中文時要三個條件都成立才用 zh-Hant；Format 照遊戲的 GetLocalized；
        /// 另加單複數的字形（PluralCategory、PluralKey）與名字後面留不留空白（TightAfterName）。
        /// </summary>
        static void LocPickTest()
        {
            Func<string, float> len = s => s.Length;
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "Rename", ["de"] = "Umbenennen", ["fr"] = "Renommer" }, len),
                "de", "挑最寬的");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "abcd", ["ru"] = "abcd", ["pl"] = "abcd" }, len), "en", "同寬取 en");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["pl"] = "abc", ["es"] = "abc" }, len), "es", "同寬照順序（es 在 pl 前面）");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "short\nshort", ["de"] = "a much longer line\nx" }, len), "de",
                "多行比各行寬度的總和（de 18＋1 比 en 5＋5 寬）");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "aaaaaaaaaa\nb", ["de"] = "aaaaaa\naaaaaa" }, len), "de",
                "多行不看最寬的一行：de 6＋6 比 en 10＋1 寬");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "ab\ncd", ["de"] = "abcd" }, len), "en",
                "多行的總和同寬也照順序取 en");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "ab", ["ja"] = "とても長い日本語の文字列", ["zh"] = "很长很长很长很长" }, len), "en",
                "日文、中文不在西文清單，不看");
            Eq(LocPick.Widest(new Dictionary<string, string>(), len), null, "全都沒有回傳 null");
            Eq(LocPick.Widest(null, len), null, "沒有字典回傳 null");
            Func<string, float> wide = s => s.Sum(c => c == 'W' ? 3f : 1f);
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "iiii", ["de"] = "WWW" }, wide), "de", "照寬度函式量，不是字數");
            Eq(LocPick.TotalWidth("a\nbbb\ncc", len), 6f, "各行寬度的總和（換行不量）");

            Check(LocPick.UseZhHant("zh", true, true), "中文、繁中 mod 有跑、有 key：用 zh-Hant");
            Check(LocPick.UseZhHant("zh-Hans", true, true), "zh 開頭的 code 都算中文");
            Check(!LocPick.UseZhHant("zh", false, true), "繁中 mod 沒跑：不用");
            Check(!LocPick.UseZhHant("zh", true, false), "zh-Hant.csv 沒有這個 key：不用");
            Check(!LocPick.UseZhHant("en", true, true), "不是中文：不用");
            Check(!LocPick.UseZhHant("ja", true, true), "日文：不用");
            Check(!LocPick.UseZhHant(null, true, true), "還沒有語言：不用");
            Check(!LocPick.UseZhHant("", true, true), "語言是空字串：不用");

            Eq(LocPick.Format("{0} of {1}", new object[] { 1, 3 }), "1 of 3", "有參數就代入");
            Eq(LocPick.Format("Keep {braces}", new object[0]), "Keep {braces}", "沒有參數不格式化（大括號原樣）");
            Eq(LocPick.Format("Keep {braces}", null), "Keep {braces}", "參數是 null 也不格式化");
            Eq(LocPick.Format("Bad {0", new object[] { 1 }), "Bad {0", "格式寫壞了回傳原字串");
            Eq(LocPick.Format(null, new object[] { 1 }), null, "沒有文字回傳 null");

            // 單複數的字形（CLDR 的整數規則）
            void Cat(string lang, int n, string expected) => Eq(LocPick.PluralCategory(lang, n), expected, $"{lang ?? "null"} 的 {n}");
            Cat("en", 0, "other"); Cat("en", 1, "one"); Cat("en", 2, "other");
            Cat("fr", 0, "one"); Cat("fr", 1, "one"); Cat("fr", 2, "other");
            Cat("ru", 1, "one"); Cat("ru", 2, "few"); Cat("ru", 4, "few"); Cat("ru", 5, "many"); Cat("ru", 11, "many"); Cat("ru", 12, "many");
            Cat("ru", 14, "many"); Cat("ru", 21, "one"); Cat("ru", 22, "few"); Cat("ru", 25, "many"); Cat("ru", 101, "one"); Cat("ru", 111, "many");
            Cat("ru", 112, "many");
            Cat("pl", 1, "one"); Cat("pl", 2, "few"); Cat("pl", 4, "few"); Cat("pl", 5, "many"); Cat("pl", 12, "many"); Cat("pl", 22, "few");
            Cat("pl", 25, "many"); Cat("pl", 112, "many");
            Cat("ja", 1, "other"); Cat("zh", 1, "other"); Cat("zh-Hant", 1, "other"); Cat(null, 1, "other"); Cat("", 1, "other");
            Eq(LocPick.PluralKey("saved", "few"), "saved.few", "單複數組的 key");

            // 群組名字後面留不留空白：中文（含繁中）、日文不留，其他留
            Check(LocPick.TightAfterName("zh"), "中文：名字後面不留空白");
            Check(LocPick.TightAfterName("zh-Hans"), "zh 開頭的 code 都算中文");
            Check(LocPick.TightAfterName("ja"), "日文：名字後面不留空白");
            foreach (var code in new[] { "en", "de", "fr", "es", "ru", "pl" })
                Check(!LocPick.TightAfterName(code), $"{code}：名字後面留空白");
            Check(!LocPick.TightAfterName(null), "還沒有語言：留空白（英文的寫法）");
            Check(!LocPick.TightAfterName(""), "語言是空字串：留空白");
        }

        /// <summary>
        /// csv 本身（假 Loc 讀到的）：讀的時候沒有問題、前面的測試取過的 key 都找得到；en、zh、zh-Hant 都在；
        /// 單複數組照語言只有該有的字形，字形裡不寫死數字（{1}／{0} 佔位）；簡中、繁中不分單複數，1 個和 5 個用同一個字形。
        /// 名字後面留不留空白：日文要 ja 的表真的有 group_ref_named 才不留（沒有時退回英文，照留）。
        /// key 與佔位符的完整比對交給根目錄的 tools/locale_check.py。
        /// </summary>
        static void LocFiles()
        {
            Loc.Use(Lang.En);
            Check(Loc.Tables.ContainsKey("en") && Loc.Tables.ContainsKey("zh") && Loc.Tables.ContainsKey("zh-Hant"), "有 en、zh、zh-Hant 三份");
            if (!Loc.Tables.TryGetValue("en", out var en) || !Loc.Tables.TryGetValue("zh", out var zh) || !Loc.Tables.TryGetValue("zh-Hant", out var hant)) return;
            foreach (var b in new[] { "saved", "window_count", "tip_head" })
            {
                Check(en.ContainsKey(b + ".one") && en.ContainsKey(b + ".other") && !en.ContainsKey(b), $"en 的 {b} 是 one、other 兩個字形");
                Check(zh.ContainsKey(b + ".other") && !zh.ContainsKey(b + ".one") && hant.ContainsKey(b + ".other") && !hant.ContainsKey(b + ".one"),
                    $"中文的 {b} 只有 other");
                if (en.TryGetValue(b + ".one", out var one)) Check(!one.Replace("{0}", "").Replace("{1}", "").Any(char.IsDigit), $"en 的 {b}.one 不寫死數字：{one}");
            }
            // 英文的單數照舊（字形裡是佔位符，代入後和 2.3.0 一樣）
            var e = LangTexts.For(Lang.En);
            Eq(e.Saved(4, 1, "Storage"), "Window group 4 \"Storage\" saved (1 window)", "英文單數：代入的 1");
            Eq(e.WindowCount(0), "0 windows", "英文：0 用複數");
            Eq(e.TooltipHead("Group 4", 21), "Group 4: 21 windows", "英文：21 用複數（只有 1 是單數）");
            Eq(LangTexts.For(Lang.ZhHant).WindowCount(1), "1 個", "繁中：1 個（只有 other）");
            Eq(LangTexts.For(Lang.ZhHans).TooltipHead("仓库", 1), "仓库：1 个窗口", "簡中：1 個也是 other");
            // 繁中 mod 沒跑的中文（zh.csv）和有跑的（zh-Hant.csv）分得開
            Eq(LangTexts.For(Lang.ZhHans).ListTitle, "窗口组", "繁中 mod 沒跑：用 zh.csv");
            Eq(LangTexts.For(Lang.ZhHant).ListTitle, "視窗群組", "繁中 mod 有跑：用 zh-Hant.csv");
            // 名字後面的空白：中文不留（zh-Hant 也是 zh），英文留
            Check(LangTexts.For(Lang.ZhHant).Cleared(2, "倉庫").Contains("」已清空"), "繁中：名字後面不留空白");
            Check(LangTexts.For(Lang.En).Cleared(2, "Storage").Contains("\" cleared"), "英文：名字後面留空白");
            // 日文要 ja 的表真的有 group_ref_named 才不留空白：沒有 ja.csv、或表裡缺這條時字退回英文，照留空白（不然黏成 "Storage"cleared）。
            // 用自己組的表測，不看真的 ja.csv 寫了什麼；測完放回原本的
            Loc.Tables.TryGetValue("ja", out var realJa);
            try
            {
                string enCleared = LangTexts.For(Lang.En).Cleared(2, "Storage");
                Loc.Tables.Remove("ja");
                Eq(LangTexts.For("ja").Cleared(2, "Storage"), enCleared, "日文沒有 ja.csv：退回英文、名字後面留空白");
                Loc.Tables["ja"] = new Dictionary<string, string>(StringComparer.Ordinal);
                Eq(LangTexts.For("ja").Cleared(2, "Storage"), enCleared, "ja 的表沒有 group_ref_named：退回英文、名字後面留空白");
                Loc.Tables["ja"] = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["group_ref"] = "ウィンドウグループ {0}",
                    ["group_ref_named"] = "ウィンドウグループ {0}「{1}」",
                    ["cleared"] = "{0} をクリアしました",
                };
                Eq(LangTexts.For("ja").Cleared(2, "倉庫"), "ウィンドウグループ 2「倉庫」をクリアしました", "ja 的表有 group_ref_named：名字後面不留空白");
                Eq(LangTexts.For("ja").Cleared(2), "ウィンドウグループ 2 をクリアしました", "日文沒有名字：照 csv 原樣留空白");
            }
            finally
            {
                if (realJa != null) Loc.Tables["ja"] = realJa; else Loc.Tables.Remove("ja");
            }
            // 讀 csv 的問題與程式用到、csv 卻找不到的 key（前面所有取字的測試累積下來的；LocFiles 排在最後）
            foreach (var p in Loc.Problems) Check(false, p);
        }

        /// <summary>2.0.0 的 GroupRecord／WindowEntry（沒有 tabs），模擬舊版讀新檔。</summary>
        sealed class OldRecord
        {
            [Newtonsoft.Json.JsonProperty("version")] public int Version { get; set; }
            [Newtonsoft.Json.JsonProperty("slot")] public int Slot { get; set; }
            [Newtonsoft.Json.JsonProperty("runId")] public string RunId { get; set; }
            [Newtonsoft.Json.JsonProperty("groups")] public Dictionary<string, List<OldEntry>> Groups { get; set; }
            [Newtonsoft.Json.JsonExtensionData] public IDictionary<string, JToken> Extra { get; set; }
        }

        sealed class OldEntry
        {
            [Newtonsoft.Json.JsonProperty("id")] public int Id { get; set; }
            [Newtonsoft.Json.JsonProperty("x")] public float X { get; set; }
            [Newtonsoft.Json.JsonProperty("y")] public float Y { get; set; }
            [Newtonsoft.Json.JsonProperty("title")] public string Title { get; set; }
            [Newtonsoft.Json.JsonExtensionData] public IDictionary<string, JToken> Extra { get; set; }
        }
    }
}
