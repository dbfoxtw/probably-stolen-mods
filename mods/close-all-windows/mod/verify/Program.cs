using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;

namespace ProbablyStolenCloseAllWindows.Verify
{
    /// <summary>
    /// 離線測試（不用開遊戲）：一鍵關閉的分組規則、鎖的資料檔、介面字串挑語言（LocPick，2.3.0 起）、
    /// 鎖檔讀不了時不快取、不寫回、隔幾秒重讀（LockSession、RetryGate，2.3.1 起）、log 去掉玩家的路徑（Rules.HidePaths，2.3.1 起）。
    /// 任何一項失敗就回傳非 0。執行：dotnet run --project mod\verify -c Release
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
            Categories();
            Closing();
            EndOfDayClose();
            Store();
            StoreConfirmTest();
            SessionTest();
            RetryGateTest();
            HidePathsTest();
            KeyNameTest();
            LocPickTest();
            Console.WriteLine($"離線測試：{_pass} 項通過、{_fail} 項失敗");
            return _fail == 0 ? 0 : 1;
        }

        /// <summary>
        /// Loc 的挑法（LocPick）：最長字串模式在西文裡挑最寬的（多行比各行寬度的總和、同寬照 en、de、fr、es、ru、pl 取前面的、
        /// 不在西文清單的不看、全沒有回傳 null）；中文時要三個條件都成立才用 zh-Hant；Format 照遊戲的 GetLocalized。
        /// </summary>
        static void LocPickTest()
        {
            Func<string, float> len = s => s.Length;
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "Next tab", ["de"] = "Nächster Tab", ["fr"] = "Onglet suivant" }, len),
                "fr", "挑最寬的");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "abcd", ["ru"] = "abcd", ["pl"] = "abcd" }, len), "en", "同寬取 en");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["pl"] = "abc", ["es"] = "abc" }, len), "es", "同寬照順序（es 在 pl 前面）");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "short\nshort", ["de"] = "a much longer line\nx" }, len), "de",
                "多行比各行寬度的總和（de 18＋1 比 en 5＋5 寬）");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "aaaaaaaaaa\nb", ["de"] = "aaaaaa\naaaaaa" }, len), "de",
                "多行不看最寬的一行：de 6＋6 比 en 10＋1 寬");
            Eq(LocPick.Widest(new Dictionary<string, string>
                {
                    ["en"] = new string('a', 500) + "\n" + new string('a', 100),
                    ["de"] = new string('a', 480) + "\n" + new string('a', 450),
                }, len), "de", "說明框折行後 de 比較高：en 500＋100、de 480＋450 挑 de");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "ab\ncd", ["de"] = "abcd" }, len), "en",
                "多行的總和同寬也照順序取 en");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "ab", ["ja"] = "とても長い日本語の文字列", ["zh"] = "很长很长很长很长" }, len), "en",
                "日文、中文不在西文清單，不看");
            Eq(LocPick.Widest(new Dictionary<string, string>(), len), null, "全都沒有回傳 null");
            Eq(LocPick.Widest(null, len), null, "沒有字典回傳 null");
            // 寬度照寬度函式量，不是字數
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
        }

        /// <summary>
        /// 營業結束畫面 CloseUI 的參數（Rules.EndOfDayCloseArgs）：REV9 以前沒有參數、REV10 起一個 bool，其他簽名不叫；
        /// restorePaperUI 一律 true。
        /// </summary>
        static void EndOfDayClose()
        {
            foreach (var restore in new[] { false, true })
            {
                var none = Rules.EndOfDayCloseArgs(new Type[0], restore);
                Check(none != null && none.Length == 0, $"CloseUI()：不帶參數叫（REV9 以前；要的值是 {restore} 也一樣）");
                var rev10 = Rules.EndOfDayCloseArgs(new[] { typeof(bool) }, restore);
                Check(rev10 != null && rev10.Length == 1 && rev10[0] is bool b && b == restore, $"CloseUI(bool)：傳 {restore}（REV10 起）");
            }
            Check(Rules.EndOfDayCloseArgs(new[] { typeof(int) }, false) == null, "CloseUI(int)：認不得，不叫");
            Check(Rules.EndOfDayCloseArgs(new[] { typeof(bool), typeof(bool) }, false) == null, "CloseUI(bool, bool)：認不得，不叫");
            Check(Rules.EndOfDayCloseArgs(null, false) == null, "沒有參數資料：不叫");

            // 一律照 Esc 讓遊戲開回來，再照範圍關：看範圍傳 false 會留下看不見、遊戲卻以為開著的視窗
            bool restoreValue = Rules.EndOfDayRestorePaperUI;
            Check(restoreValue, "營業結束畫面一律傳 true（照 Esc），開回來的再照範圍關");
        }

        /// <summary>分組：文件面板名單、被文件物品打開過的面板、格子視窗有沒有所屬物品。</summary>
        static void Categories()
        {
            // 文件物品打開的面板
            foreach (var name in new[] { "_NewspaperPanel", "_TutorialNote", "_MultiPage", "_Handnote", "_WantedPanel", "_ExchangePanel", "_Scratch", "_JoeCard" })
                Eq(Rules.PanelCategory(name, false), Category.Document, $"{name} 算文件");
            // 不是文件物品打開的：店裡的固定物件、工具、電話、營業結束
            foreach (var name in new[] { "_AdvCalendar", "_ClientelePanel", "_NegociationPanel", "_BargainSubPanel", "_SellConfirm", "_Phone",
                                         "_Commissary", "_RecorderPanel", "_InspectionUI", "_WaterScannerPanel", "_EndOfDayPanel" })
                Eq(Rules.PanelCategory(name, false), Category.Other, $"{name} 算其他");
            // 已知不是文件的面板：文件物品啟用時剛好一起打開（例如早上自動打開的日曆），也不改判成文件
            Eq(Rules.PanelCategory("_AdvCalendar", true), Category.Other, "日曆就算剛好和文件一起打開也算其他");
            Eq(Rules.PanelCategory("_NegociationPanel", true), Category.Other, "平板就算剛好和文件一起打開也算其他");
            // 正式版的平板、議價、營業結束（官方 UI 框架做的，執行時建的根物件名稱）
            foreach (var name in new[] { "NegotiationTablet", "BargainPanel", "EndOfDayTablet" })
                Eq(Rules.PanelCategory(name, true), Category.Other, $"{name} 算其他（就算剛好和文件一起打開）");
            Check(!Rules.DocumentPanels.Overlaps(Rules.OtherPanels), "文件名單和其他名單沒有重複");
            // 不在名單上、但被文件物品打開過（正式版或其他 mod 的文件）
            Eq(Rules.PanelCategory("_SomeNewPaper", true), Category.Document, "文件物品打開過的新面板算文件");
            Eq(Rules.PanelCategory("_SomeNewPaper", false), Category.Other, "沒被文件物品打開過的新面板算其他");
            Eq(Rules.PanelCategory(null, false), Category.Other, "沒有名稱算其他");

            // 名單只放 Demo 拿得到的（官方規定：公開的程式碼不點名未發布的內容）。這裡不能列出那些名稱來測（這個檔也會公開），
            // 改由同步到公開 repo 時檢查整個資料夾沒有那些名稱
            Check(!Rules.DocumentPanels.Contains(Rules.BackingBlock), "營業結束的遮罩不在文件名單上");

            Eq(Rules.WindowCategory(true), Category.Container, "有所屬物品的格子視窗算箱子機器（含文件類型的容器）");
            Eq(Rules.WindowCategory(false), Category.Other, "沒有所屬物品的格子視窗（對話選項、右鍵選單）算其他");
        }

        /// <summary>關不關：預設只關箱子機器；鎖住的永遠不關；三組各自看開關。</summary>
        static void Closing()
        {
            var def = new Scope(true, false, false);
            Check(Rules.ShouldClose(Category.Container, false, def), "預設：沒鎖的箱子關");
            Check(!Rules.ShouldClose(Category.Container, true, def), "預設：鎖住的箱子不關");
            Check(!Rules.ShouldClose(Category.Document, false, def), "預設：文件不關");
            Check(!Rules.ShouldClose(Category.Other, false, def), "預設：其他不關");

            var all = new Scope(true, true, true);
            Check(Rules.ShouldClose(Category.Document, false, all), "全開：文件關");
            Check(Rules.ShouldClose(Category.Other, false, all), "全開：其他關");
            Check(!Rules.ShouldClose(Category.Container, true, all), "全開：鎖住的箱子還是不關");

            var docOnly = new Scope(false, true, false);
            Check(!Rules.ShouldClose(Category.Container, false, docOnly), "只開文件：箱子不關");
            Check(Rules.ShouldClose(Category.Document, false, docOnly), "只開文件：文件關");
            Check(!Rules.ShouldClose(Category.Other, false, docOnly), "只開文件：其他不關");

            // 顯示鎖頭：關著時鎖都不算數，紀錄留著
            Check(Rules.LocksInEffect(true, 2), "顯示鎖頭開、有鎖：鎖有作用（ESC、上限要介入）");
            Check(!Rules.LocksInEffect(true, 0), "顯示鎖頭開、沒鎖：照原版");
            Check(!Rules.LocksInEffect(false, 2), "顯示鎖頭關、有鎖：當作沒鎖，照原版");
            Check(Rules.CountsAsLocked(true, true, 2685, true), "顯示鎖頭開、鎖住：算鎖住");
            Check(!Rules.CountsAsLocked(false, true, 2685, true), "顯示鎖頭關、鎖住：不算鎖住（ESC、一鍵關閉照關）");
            Check(!Rules.CountsAsLocked(true, false, 2685, true), "太窄、不放鎖頭的視窗：不算鎖住");
            Check(!Rules.CountsAsLocked(true, true, 0, true), "還沒發編號的物品：不算鎖住");
            Check(!Rules.CountsAsLocked(true, true, 2685, false), "沒鎖：不算鎖住");
            Check(Rules.CountsAsLocked(true, true, -102, true), "固定設施（負數編號）鎖住：算鎖住");
            // 關掉顯示鎖頭時一鍵關閉也照關（鎖住的判斷先過 CountsAsLocked 再交給 ShouldClose）
            Check(Rules.ShouldClose(Category.Container, Rules.CountsAsLocked(false, true, 2685, true), def), "顯示鎖頭關：鎖住的箱子也被一鍵關閉");

            // 多選（Workshop 留言：選好物品後要能換一批視窗）：只有按著多選的鍵時擋（拉框、準備拖、拖一組）
            Check(!Rules.MultiSelectBlocks(false, false), "沒有選取：照常");
            Check(!Rules.MultiSelectBlocks(false, true), "沒有選取、按著滑鼠（點東西）：照常");
            Check(Rules.MultiSelectBlocks(true, true), "拉框、準備拖、拖一組（按著）：不動作");
            Check(!Rules.MultiSelectBlocks(true, false), "選好、放開（Selected）：照常一鍵關");
        }

        static void Store()
        {
            // 檔案放在哪裡由 LockStore 收的兩個函式決定（遊戲裡是 ModHelper 的 ModData），這裡用記憶體
            var files = new Dictionary<string, string>();
            var warns = new List<string>();
            var store = new LockStore(name => files.TryGetValue(name, out var t) ? t : null, (name, text) => files[name] = text, warns.Add);

            // 沒有檔案：新的一份
            var r = store.Load(2, "run-a");
            Check(r.Slot == 2 && r.RunId == "run-a" && r.Locked.Count == 0, "沒有檔案：新的一份");
            Eq(LockStore.FileName(2), "slot_2.json", "檔名");

            // 切換、存檔、讀回來
            Check(r.Toggle(2685), "鎖住 #2685");
            Check(r.Toggle(-102), "鎖住垃圾桶（固定設施是負數編號）");
            Check(!r.Toggle(2685), "再點一次解鎖 #2685");
            store.Save(r);
            Check(files.ContainsKey("slot_2.json"), "寫進 slot_2.json");
            var back = store.Load(2, "run-a");
            Check(back.IsLocked(-102) && !back.IsLocked(2685) && back.Locked.Count == 1, "讀回來：只有垃圾桶鎖著");

            // 格式和 Demo 一樣（視窗群組 mod 照這個格式讀）：欄位名稱 version、slot、runId、locked
            var json = JObject.Parse(files["slot_2.json"]);
            Check(json.Properties().Select(p => p.Name).SequenceEqual(new[] { "version", "slot", "runId", "locked" }), $"欄位名稱與順序：{string.Join(",", json.Properties().Select(p => p.Name))}");
            Eq((int)json["version"], 1, "version");
            Eq((int)json["slot"], 2, "slot");
            Eq((string)json["runId"], "run-a", "runId");
            Check(json["locked"] is JArray arr && arr.Count == 1 && (int)arr[0] == -102, "locked 是編號的陣列");

            // Demo（MelonLoader 版，System.Text.Json）寫的檔照樣讀得到
            files["slot_3.json"] = "{\n  \"version\": 1,\n  \"slot\": 3,\n  \"runId\": \"run-c\",\n  \"locked\": [\n    9992,\n    -101\n  ]\n}";
            var demo = store.Load(3, "run-c");
            Check(demo.IsLocked(9992) && demo.IsLocked(-101) && demo.Locked.Count == 2, "讀得到 Demo 格式的檔");

            // 讀檔後丟掉存檔裡還沒發過的編號：計數器 3000，今天才發的 3001 沒存到；固定設施的負數編號留著
            var stale = new LockRecord { Slot = 9, RunId = "r" };
            stale.Toggle(2999);
            stale.Toggle(3000);
            stale.Toggle(3001);
            stale.Toggle(-102);
            Eq(stale.PruneStale(3000), 1, "讀檔：丟掉 1 個");
            Check(stale.IsLocked(2999) && stale.IsLocked(3000) && !stale.IsLocked(3001) && stale.IsLocked(-102), "讀檔：≤ 計數器的與負數編號留著，3001 丟掉");
            Eq(stale.PruneStale(3000), 0, "再整理一次：沒有要丟的");

            // 同一槽開了新遊戲：重來
            var other = store.Load(2, "run-b");
            Check(other.RunId == "run-b" && other.Locked.Count == 0, "runID 不同就重來");

            // 不認得的欄位原樣保留（新版 mod 加的欄位，用舊版時不丟）
            files["slot_5.json"] = "{\"version\":1,\"slot\":5,\"runId\":\"r\",\"future\":{\"x\":1},\"locked\":[7]}";
            var ext = store.Load(5, "r");
            Check(ext.IsLocked(7), "讀到別的版本寫的鎖");
            store.Save(ext);
            var extJson = JObject.Parse(files["slot_5.json"]);
            Check(extJson["future"] is JObject fut && (int)fut["x"] == 1, "不認得的欄位存回去");

            // 讀檔丟例外（ModHelper 讀不了）：2.3.1 起回傳 null（讀不了），不當成空的一份——之後一點鎖頭就整份寫回、把原本的鎖蓋掉
            // （GPT 整個審查 2026-12-05 #1）。警告由 LockSession 記（隔幾秒重試、連續失敗只記一次），Load 自己不記，也不寫 .bad
            files["slot_8.json"] = "{\"version\":1,\"slot\":8,\"runId\":\"r\",\"locked\":[5]}";
            var throwing = new LockStore(_ => throw new System.IO.IOException("鎖住了"), (n, t) => files[n] = t, warns.Add);
            int before = warns.Count;
            Check(throwing.Load(8, "r", out var ioError) == null, "讀檔丟例外：回傳 null（不改用新的一份）");
            Eq(ioError, "鎖住了", "讀檔丟例外：readError 是例外的訊息");
            Check(throwing.Load(8, "r") == null, "讀檔丟例外：兩個參數的 Load 也是 null");
            Check(warns.Count == before && !files.ContainsKey("slot_8.json.bad"), "讀檔丟例外：Load 自己不警告、不寫 .bad");
            Check(files["slot_8.json"].Contains("[5]"), "讀檔丟例外：原檔不動");
            var none = store.Load(11, "r", out var noneError);
            Check(none != null && none.Locked.Count == 0 && noneError == null, "沒有檔案（沒給檔案清單）：照舊新的一份、沒有讀檔的錯誤");

            // 壞掉的檔：重來，原內容備份成 .bad
            const string broken = "{ 這不是 JSON";
            files["slot_7.json"] = broken;
            before = warns.Count;
            var bad = store.Load(7, "r");
            Check(bad.Locked.Count == 0 && warns.Count == before + 1, "壞檔：重來、警告");
            Check(files.TryGetValue("slot_7.json.bad", out var backup) && backup == broken, "壞檔：原內容備份成 .bad");
            Check(files["slot_7.json"] == broken, "壞檔：原檔不動（下次存的時候才蓋掉）");
            files["slot_9.json"] = "null";
            Check(store.Load(9, "r").Locked.Count == 0 && files.ContainsKey("slot_9.json.bad"), "內容是 null：當成壞檔");

            // 壞檔、.bad 寫不進去：2.3.1 起當成讀不了（回傳 null、readError 寫原因、Load 自己不警告）。改用新的一份的話，
            // 下一次點鎖頭就把原內容蓋掉、再也拿不回來。之後重讀時寫得進去就照壞掉的那條
            bool badWritable = false;
            var badFails = new LockStore(name => files.TryGetValue(name, out var t) ? t : null, (n, t) =>
            {
                if (!badWritable && n.EndsWith(".bad", StringComparison.Ordinal)) throw new System.IO.IOException("磁碟滿了");
                files[n] = t;
            }, warns.Add);
            files["slot_7.json"] = broken;
            files.Remove("slot_7.json.bad");
            before = warns.Count;
            var noBackup = badFails.Load(7, "r", out var noBackupError);
            Check(noBackup == null, ".bad 寫不進去：回傳 null（當成讀不了，不用新的一份）");
            Check(noBackupError != null && noBackupError.Contains("內容壞了") && noBackupError.Contains("slot_7.json.bad") && noBackupError.Contains("磁碟滿了"),
                $".bad 寫不進去：readError 寫內容壞了、備份檔名與原因（實際「{noBackupError}」）");
            Check(warns.Count == before && !files.ContainsKey("slot_7.json.bad") && files["slot_7.json"] == broken, ".bad 寫不進去：不警告、沒有備份檔、原檔不動");
            badWritable = true;
            var retried = badFails.Load(7, "r", out var retriedError);
            Check(retried != null && retried.Locked.Count == 0 && retriedError == null && files.ContainsKey("slot_7.json.bad") && warns.Count == before + 1,
                "之後 .bad 寫得進去：照舊備份、警告、改用新的一份");
        }

        /// <summary>
        /// 讀回 null 時用檔案清單確認檔案真的不在（LockStore.ConfirmMissing，2.3.1 起，照視窗分頁 2.8.1）：遊戲的 ReadModDataFileText 先看
        /// File.Exists，它讀不到檔案屬性時也是 false。readError、警告都不含玩家的路徑（Rules.HidePaths）。
        /// </summary>
        static void StoreConfirmTest()
        {
            const string root = "C:/Users/Bob/AppData/LocalLow/Questing Goose Studio/Probably Stolen";
            const string full = @"C:\Users\Bob\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModData\dbfoxtw_close-all-windows\";
            var files = new Dictionary<string, string>();
            var warns = new List<string>();
            const string path = "slot_3.json";
            files[path] = "{\"version\":1,\"slot\":3,\"runId\":\"run-a\",\"locked\":[4,5]}";
            void Write(string n, string t) => files[n] = t;
            string Read(string n) => files.TryGetValue(n, out var t) ? t : null;

            // 讀回 null（遊戲的 File.Exists 是 false）但清單列得到這個檔：讀不了、不用新的一份
            bool hidden = true;
            List<string> listed = new List<string> { "other.json", "SLOT_3.JSON", "sub/slot_3.json", "settings.json" };
            int listCalls = 0;
            var store = new LockStore(n => hidden ? null : Read(n), Write, warns.Add, () => { listCalls++; return listed; }, root);
            var r = store.Load(3, "run-a", out var err);
            Check(r == null, "讀回 null、清單列得到（不分大小寫）：回傳 null");
            Check(err != null && err.Contains("檔案在") && err.Contains("讀不到內容"), $"讀回 null、清單列得到：readError 寫檔案在、讀不到內容（實際「{err}」）");
            Eq(warns.Count, 0, "讀回 null、清單列得到：Load 自己不警告");
            Eq(listCalls, 1, "讀回 null 時列一次清單");
            hidden = false;
            r = store.Load(3, "run-a", out err);
            Check(r != null && err == null && r.IsLocked(4) && r.IsLocked(5), "之後讀得到：照常讀進來");
            Eq(listCalls, 1, "讀得到時不列清單");

            // 清單列不到：真的沒有檔案，新的一份（子資料夾的同名檔、.bad 不算）
            hidden = true;
            listed = new List<string> { "other.json", "sub/slot_3.json", "slot_3.json.bad" };
            r = store.Load(3, "run-a", out err);
            Check(r != null && err == null && r.Locked.Count == 0, "讀回 null、清單列不到（只有子資料夾的同名檔、.bad）：新的一份");
            listed = new List<string>();
            r = store.Load(3, "run-a", out err);
            Check(r != null && err == null && r.Locked.Count == 0 && r.Slot == 3 && r.RunId == "run-a", "讀回 null、清單是空的（第一次玩）：新的一份");

            // 列舉丟例外：讀不了、readError 不含路徑
            var listThrows = new LockStore(_ => null, Write, warns.Add,
                                           () => throw new UnauthorizedAccessException($"Access to the path \"{full.TrimEnd('\\')}\" is denied."), root);
            r = listThrows.Load(3, "run-a", out err);
            Check(r == null, "讀回 null、列舉丟例外：回傳 null");
            Check(err != null && err.Contains("列出資料夾裡的檔案也失敗") && err.Contains(Rules.SaveFolderAlias) && !err.Contains("Bob"),
                $"讀回 null、列舉丟例外：readError 寫原因、不含路徑（實際「{err}」）");
            IEnumerable<string> Lazy() { yield return "a.json"; throw new System.IO.IOException(@"disk error C:\Users\Bob\x"); }
            r = new LockStore(_ => null, Write, warns.Add, Lazy, root).Load(3, "run-a", out err);
            Check(r == null && err != null && !err.Contains("Bob") && err.Contains(Rules.UserFolderAlias), "列舉到一半才丟例外：照樣讀不了、不含路徑");
            Check(new LockStore(_ => null, Write, warns.Add, () => null, root).Load(3, "run-a", out err) == null && err != null, "清單是 null：當成讀不了");
            Eq(warns.Count, 0, "讀回 null 的幾條 Load 自己都不警告");

            // 讀檔丟例外：readError 去掉路徑（Mono 實際的訊息格式）
            var readThrows = new LockStore(_ => throw new System.IO.IOException($"Sharing violation on path {full}slot_3.json"), Write, warns.Add, () => listed, root);
            r = readThrows.Load(3, "run-a", out err);
            Check(r == null, "讀檔丟例外：回傳 null");
            Eq(err, $@"Sharing violation on path {Rules.SaveFolderAlias}\ModData\dbfoxtw_close-all-windows\slot_3.json", "讀檔丟例外：readError 去掉路徑、相對的部分留著");

            // 壞檔、.bad 寫不進去：兩個例外的訊息都不含路徑
            files[path] = "{ not json";
            var badFails = new LockStore(Read, (n, t) =>
            {
                if (n.EndsWith(".bad", StringComparison.Ordinal)) throw new System.IO.IOException($"Disk full on path {full}{n}");
                Write(n, t);
            }, warns.Add, () => listed, root);
            r = badFails.Load(3, "run-a", out err);
            Check(r == null && err != null && err.Contains("內容壞了") && err.Contains(Rules.SaveFolderAlias) && !err.Contains("Bob") && err.Contains(path + ".bad"),
                $".bad 寫不進去：readError 不含路徑、還有檔名（實際「{err}」）");

            // 寫入失敗的警告（LockSession.Save）也不含路徑
            var writeFails = new LockStore(Read, (n, t) => throw new System.IO.IOException($"Sharing violation on path {full}{n}"), warns.Add, () => listed, root);
            var session = new LockSession(writeFails, warns.Add, null, null, @"ModData\dbfoxtw_close-all-windows");
            Check(!session.Save(new LockRecord { Slot = 3, RunId = "run-a" }), "寫不進去：Save 回傳 false");
            Check(warns.Count == 1 && warns[0].StartsWith(@"寫入 ModData\dbfoxtw_close-all-windows\slot_3.json 失敗", StringComparison.Ordinal)
                  && warns[0].Contains(Rules.SaveFolderAlias) && !warns[0].Contains("Bob"), $"寫不進去：警告寫檔案的位置、不含路徑（實際「{(warns.Count > 0 ? warns[0] : "")}」）");
        }

        /// <summary>
        /// 一場遊戲的鎖（LockSession，2.3.1 起，GPT 整個審查 2026-12-05 #1）：讀不了時不快取、點鎖頭不寫回、隔 5 秒才重讀、
        /// 同一槽連續失敗只警告一次、換槽重新算、讀得到時記一行恢復並叫 Recovered；讀檔那一刻讀不了時，之後讀得到再用當時的計數器整理。
        /// </summary>
        static void SessionTest()
        {
            const string root = "C:/Users/Bob/AppData/LocalLow/Questing Goose Studio/Probably Stolen";
            const string full = @"C:\Users\Bob\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModData\dbfoxtw_close-all-windows\";
            var files = new Dictionary<string, string>();
            var busy = new HashSet<string>(); // 被別的程式占著、讀不了的檔
            int reads = 0, writes = 0;
            var warns = new List<string>();
            var infos = new List<string>();
            var store = new LockStore(n =>
            {
                reads++;
                if (busy.Contains(n)) throw new System.IO.IOException($"Sharing violation on path {full}{n}");
                return files.TryGetValue(n, out var t) ? t : null;
            }, (n, t) => { writes++; files[n] = t; }, warns.Add, () => files.Keys, root);
            var s = new LockSession(store, warns.Add, infos.Add, null, @"ModData\dbfoxtw_close-all-windows");
            int recovered = 0;
            s.Recovered = () =>
            {
                recovered++;
                // Locks.RefreshAll 會再叫 Record()：這時這一份已經記好了，不會再讀檔（只在第一次恢復時看，之後的恢復是別的槽）
                if (recovered != 1) return;
                int before = reads;
                Check(s.Get(4, "r", 10f) != null && reads == before, "Recovered 裡再拿鎖：用記好的那一份、不再讀檔");
            };

            const string original = "{\"version\":1,\"slot\":4,\"runId\":\"r\",\"locked\":[11,22]}";
            files["slot_4.json"] = original;
            busy.Add("slot_4.json");

            // 讀不了：不快取、警告一次（寫檔案的位置、不含路徑、寫明每 5 秒再讀）
            Check(s.Get(4, "r", 0f) == null, "讀不了：拿不到鎖（回傳 null）");
            Check(s.LoadFailing, "讀不了：算在失敗");
            Check(warns.Count == 1 && warns[0].Contains(@"ModData\dbfoxtw_close-all-windows\slot_4.json") && warns[0].Contains("第 4 槽")
                  && warns[0].Contains(Rules.SaveFolderAlias) && !warns[0].Contains("Bob") && warns[0].Contains("每 5 秒再讀一次") && warns[0].Contains("蓋掉"),
                $"讀不了：警告一次、寫位置與重讀的間隔、不含路徑（實際「{(warns.Count > 0 ? warns[0] : "")}」）");
            Eq(reads, 1, "讀不了：讀了一次");

            // 讀不了時點鎖頭：不切換、不寫檔、不拿編號
            bool idAsked = false;
            var toggled = s.Toggle(4, "r", 1f, () => { idAsked = true; return 33; }, out int id);
            Check(toggled == null && !idAsked && id == 0, "讀不了時點鎖頭：不切換、不拿編號（GetUniqueID 不叫）");
            Check(writes == 0 && files["slot_4.json"] == original, "讀不了時點鎖頭：檔案沒被寫");

            // 5 秒內不重讀；到了再讀，仍讀不了也不再警告
            Check(s.Get(4, "r", 4.9f) == null && reads == 1, "5 秒內不重讀");
            Check(s.Get(4, "r", 5f) == null && reads == 2, "到了 5 秒重讀一次");
            Eq(warns.Count, 1, "同一槽連續失敗只警告一次");
            Check(s.Get(4, "r", 9.9f) == null && reads == 2, "再失敗：從這次起再等 5 秒");

            // 之後讀得到：原本的鎖還在，記一行恢復、叫 Recovered 一次
            busy.Remove("slot_4.json");
            var r = s.Get(4, "r", 10f);
            Check(r != null && r.IsLocked(11) && r.IsLocked(22) && r.Locked.Count == 2, "之後讀得到：原本的鎖還在");
            Check(!s.LoadFailing && infos.Count == 1 && infos[0].Contains("第 4 槽") && infos[0].Contains("恢復"), "讀得到時記一行恢復");
            Eq(recovered, 1, "讀得到時叫 Recovered 一次");
            int readsAfter = reads;
            Check(s.Get(4, "r", 10.1f) == r && reads == readsAfter, "讀到以後快取：不再讀檔");
            Eq(recovered, 1, "之後一直讀得到：不再叫 Recovered");

            // 讀到以後點鎖頭：原本的加上新的寫回
            toggled = s.Toggle(4, "r", 11f, () => 33, out id);
            Check(toggled == true && id == 33 && writes == 1, "讀到以後點鎖頭：鎖住、寫檔");
            var back = store.Load(4, "r");
            Check(back.IsLocked(11) && back.IsLocked(22) && back.IsLocked(33), "寫回的檔：原本的鎖與新的都在");

            // 換一槽重新算：另一槽讀不了時再警告一次；回到原本那槽也重新算
            busy.Add("slot_5.json");
            files["slot_5.json"] = "{\"version\":1,\"slot\":5,\"runId\":\"q\",\"locked\":[1]}";
            Check(s.Get(5, "q", 12f) == null && warns.Count == 2 && warns[1].Contains("第 5 槽"), "換一槽讀不了：重新警告一次");
            busy.Add("slot_4.json");
            Check(s.Get(4, "r", 12.5f) == null && warns.Count == 3 && warns[2].Contains("第 4 槽"), "換回原本那槽（還在等重試的時間）也重新算：馬上讀、讀不了再警告");
            busy.Remove("slot_4.json");
            infos.Clear();
            Check(s.Get(4, "r", 17.5f) != null && infos.Count == 1, "換回原本那槽之後讀得到：記恢復");
            busy.Remove("slot_5.json");

            // 離開店鋪畫面（Reset）：丟掉這一份、下次用到時馬上重讀（讀不了時不等重試的時間）
            busy.Add("slot_4.json");
            s.Reset();
            Check(s.Get(4, "r", 20f) == null, "Reset 之後重讀：讀不了");
            int warned = warns.Count;
            s.Reset();
            int readsBefore = reads;
            s.Get(4, "r", 20.1f);
            Check(reads == readsBefore + 1 && warns.Count == warned, "Reset：下次用到時不等重試的時間、仍在失敗不重記警告");
            busy.Remove("slot_4.json");

            // 讀檔後整理：讀得到時馬上用那時的計數器丟掉存檔裡還沒有的編號、寫回（照 2.3.0）
            files["slot_6.json"] = "{\"version\":1,\"slot\":6,\"runId\":\"r\",\"locked\":[100,200,300,-101]}";
            writes = 0;
            r = s.OnGameLoaded(true, 6, "r", 150, 30f);
            Check(r != null && r.IsLocked(100) && !r.IsLocked(200) && !r.IsLocked(300) && r.IsLocked(-101), "讀檔時讀得到：馬上丟掉大於計數器的編號（負數留著）");
            Check(writes == 1 && !s.PrunePending, "讀檔時讀得到：整理完寫回、沒有待整理的");
            Check(!store.Load(6, "r").IsLocked(200), "讀檔時讀得到：寫回的檔已經整理過");

            // 讀檔那一刻讀不了：記下當時的計數器，之後讀得到時用那時的計數器整理（不是之後變大的）
            files["slot_6.json"] = "{\"version\":1,\"slot\":6,\"runId\":\"r\",\"locked\":[100,200,300,-101]}";
            busy.Add("slot_6.json");
            writes = 0;
            Check(s.OnGameLoaded(true, 6, "r", 150, 40f) == null && s.PrunePending, "讀檔那一刻讀不了：拿不到鎖、留著待整理");
            Check(writes == 0 && files["slot_6.json"].Contains("300"), "讀檔那一刻讀不了：不整理、不寫檔");
            readsBefore = reads;
            s.Get(6, "r", 41f);
            Check(reads == readsBefore, "讀檔那一刻讀不了之後：一樣 5 秒內不重讀");
            busy.Remove("slot_6.json");
            r = s.Get(6, "r", 45f);
            Check(r != null && r.IsLocked(100) && !r.IsLocked(200) && !r.IsLocked(300) && r.IsLocked(-101),
                "之後讀得到：用讀檔那一刻的計數器（150）整理，200、300 都丟掉");
            Check(writes == 1 && !s.PrunePending && !store.Load(6, "r").IsLocked(200), "之後讀得到：整理完寫回、清掉待整理");

            // 讀檔事件讓重試馬上可以試：讀不了之後不到 5 秒又讀檔，照樣馬上讀
            busy.Add("slot_6.json");
            s.Get(6, "r", 50f); // 這時還是快取，不讀
            s.Reset();
            Check(s.Get(6, "r", 50f) == null, "（準備）讀不了");
            readsBefore = reads;
            s.OnGameLoaded(true, 6, "r", 150, 51f);
            Check(reads == readsBefore + 1, "讀檔事件：不等重試的時間，馬上重讀");

            // 待整理的遇到離開店鋪畫面：清掉，之後讀得到也不整理
            files["slot_6.json"] = "{\"version\":1,\"slot\":6,\"runId\":\"r\",\"locked\":[100,200]}";
            Check(s.PrunePending, "（準備）讀檔那一刻讀不了、留著待整理");
            s.Reset();
            Check(!s.PrunePending, "離開店鋪畫面：待整理清掉");
            busy.Remove("slot_6.json");
            writes = 0;
            r = s.Get(6, "r", 52f);
            Check(r != null && r.IsLocked(200) && writes == 0, "離開店鋪畫面之後讀得到：不整理、不寫檔");

            // 待整理的遇到讀到別的一份（換了一槽）：不整理、清掉
            busy.Add("slot_6.json");
            s.OnGameLoaded(true, 6, "r", 150, 60f);
            Check(s.PrunePending, "（準備）讀檔那一刻讀不了");
            busy.Remove("slot_6.json");
            files["slot_8.json"] = "{\"version\":1,\"slot\":8,\"runId\":\"z\",\"locked\":[999]}";
            writes = 0;
            r = s.Get(8, "z", 61f);
            Check(r != null && r.IsLocked(999) && writes == 0 && !s.PrunePending, "讀到的不是讀檔時那一份：不整理（999 留著）、清掉待整理");
            r = s.Get(6, "r", 62f);
            Check(r != null && r.IsLocked(200) && writes == 0, "之後讀回讀檔時那一槽：不再整理");

            // 讀檔時沒有計數器或還沒有這場遊戲：不整理（照 2.3.0）
            files["slot_6.json"] = "{\"version\":1,\"slot\":6,\"runId\":\"r\",\"locked\":[100,200]}";
            r = s.OnGameLoaded(true, 6, "r", null, 70f);
            Check(r != null && r.IsLocked(200) && !s.PrunePending && writes == 0, "讀檔時沒有計數器：不整理");
            Check(s.OnGameLoaded(false, 0, null, 150, 71f) == null && !s.PrunePending, "讀檔時還沒有這場遊戲：拿不到鎖、不整理");

            // 讀檔時讀得到、整理後寫不進去：只警告，記憶體裡是整理過的
            files["slot_6.json"] = "{\"version\":1,\"slot\":6,\"runId\":\"r\",\"locked\":[100,200]}";
            var noWrite = new LockStore(n =>
            {
                if (busy.Contains(n)) throw new System.IO.IOException($"Sharing violation on path {full}{n}");
                return files.TryGetValue(n, out var t) ? t : null;
            }, (n, t) => throw new System.IO.IOException($"Sharing violation on path {full}{n}"), warns.Add, () => files.Keys, root);
            var s2 = new LockSession(noWrite, warns.Add);
            warned = warns.Count;
            r = s2.OnGameLoaded(true, 6, "r", 150, 0f);
            Check(r != null && !r.IsLocked(200) && warns.Count == warned + 1 && !warns[warns.Count - 1].Contains("Bob"), "讀檔時讀得到、整理後寫不進去：記憶體裡整理過、警告一次（不含路徑）");
            Check(s2.Toggle(6, "r", 1f, () => 7, out _) == true && warns.Count == warned + 2, "寫不進去時點鎖頭：照樣切換（讀得到），寫不進去只警告");

            // 讀檔那一刻讀不了 → 之後恢復 → 整理時寫不進去：只警告，記憶體裡已整理（用讀檔那一刻的計數器）
            files["slot_6.json"] = "{\"version\":1,\"slot\":6,\"runId\":\"r\",\"locked\":[100,200]}";
            busy.Add("slot_6.json");
            var s3 = new LockSession(noWrite, warns.Add);
            warned = warns.Count;
            Check(s3.OnGameLoaded(true, 6, "r", 150, 0f) == null && s3.PrunePending && warns.Count == warned + 1, "（準備）讀檔那一刻讀不了：警告一次、留著待整理");
            busy.Remove("slot_6.json");
            r = s3.Get(6, "r", 5f);
            Check(r != null && r.IsLocked(100) && !r.IsLocked(200) && !s3.PrunePending, "之後恢復：記憶體裡用讀檔那一刻的計數器整理過、清掉待整理");
            Check(warns.Count == warned + 2 && warns[warns.Count - 1].StartsWith("寫入", StringComparison.Ordinal) && !warns[warns.Count - 1].Contains("Bob"),
                "之後恢復、整理時寫不進去：只警告一次（不含路徑）");
            Check(files["slot_6.json"].Contains("200"), "之後恢復、整理時寫不進去：檔案不變");

            // 恢復的那一下點擊不切換（只讀審查後改）：讀不了時鎖頭顯示沒鎖，玩家按下去的那一下剛好讀到「鎖住」的話，
            // 照讀回來的切換會把它切成沒鎖並寫檔。這一下只恢復（Recovered 重畫鎖頭），不切換、不寫檔、不拿編號；再點才切換
            files["slot_9.json"] = "{\"version\":1,\"slot\":9,\"runId\":\"r\",\"locked\":[33]}";
            busy.Add("slot_9.json");
            int writes4 = 0;
            var store4 = new LockStore(n =>
            {
                if (busy.Contains(n)) throw new System.IO.IOException("busy");
                return files.TryGetValue(n, out var t) ? t : null;
            }, (n, t) => { writes4++; files[n] = t; }, warns.Add, () => files.Keys, root);
            var s4 = new LockSession(store4, warns.Add);
            int recovered4 = 0;
            s4.Recovered = () => recovered4++;
            Check(s4.Get(9, "r", 0f) == null, "（準備）讀不了");
            busy.Remove("slot_9.json");
            bool asked = false;
            var first = s4.Toggle(9, "r", 5f, () => { asked = true; return 33; }, out int id4);
            Check(first == null && !asked && id4 == 0, "恢復的那一下點擊：不切換、不拿編號（回傳 null）");
            Check(writes4 == 0 && files["slot_9.json"].Contains("33"), "恢復的那一下點擊：檔案不變（原本的鎖還在）");
            Eq(recovered4, 1, "恢復的那一下點擊：Recovered 叫了一次（鎖頭重畫成真實的狀態）");
            var second = s4.Toggle(9, "r", 5.1f, () => 33, out id4);
            Check(second == false && id4 == 33 && writes4 == 1 && !store4.Load(9, "r").IsLocked(33), "再點一次：照真實的狀態切換（鎖住 → 沒鎖）並寫檔");
            Eq(recovered4, 1, "再點一次：不再叫 Recovered");
        }

        /// <summary>讀鎖檔失敗後的重試（RetryGate，2.3.1 起，照視窗分頁 2.8.1）：隔 5 秒才再試、連續失敗只警告一次、恢復記一行。</summary>
        static void RetryGateTest()
        {
            var gate = new RetryGate();
            Eq(RetryGate.Seconds, 5f, "隔 5 秒再試");
            Check(gate.Ready(0f) && !gate.Failing, "一開始：可以試、沒在失敗");
            Check(gate.Fail(10f), "第一次失敗：要記警告");
            Check(gate.Failing && !gate.Ready(10f) && !gate.Ready(14.9f) && gate.Ready(15f), "失敗後 5 秒才再試");
            Check(!gate.Fail(15f), "連續失敗：不再記警告");
            Check(!gate.Ready(19.9f) && gate.Ready(20f), "再失敗：從這次起再等 5 秒");
            gate.RetryNow();
            Check(gate.Ready(16f) && gate.Failing, "RetryNow：馬上可以試，仍算在失敗");
            Check(!gate.Fail(16f), "RetryNow 之後再失敗：不重記警告");
            Check(gate.Succeed(), "失敗後成功：要記恢復");
            Check(!gate.Failing && gate.Ready(16.1f), "成功後：不用等");
            Check(!gate.Succeed(), "一直成功：不記恢復");
            Check(gate.Fail(17f), "恢復後又失敗：重新警告");
            gate.Reset();
            Check(!gate.Failing && gate.Ready(17f), "Reset：重新開始算、馬上可以試");
            Check(!gate.Succeed(), "Reset 之後成功：不記恢復");
        }

        /// <summary>
        /// 讀寫檔案失敗的訊息去掉玩家的路徑（Rules.HidePaths，2.3.1 起，照視窗分頁 2.8.1）：存檔資料夾兩種斜線、不分大小寫都換成代稱，
        /// 其他路徑裡的使用者資料夾用正規式換掉。
        /// </summary>
        /// <summary>
        /// settings.json 的按鍵名稱（Rules.MatchKeyName，2.3.1 起，GPT 發布審查 2026-12-13-1214-release #3）：只收剛好一個名稱、不分大小寫，
        /// 回傳清單裡原本的寫法；逗號分隔的多個名稱（Enum.TryParse 會做 OR，「A,B」變成 C）、數字（含「+99」）、空的都不收。
        /// 名稱清單用一小份代替 KeyCode（離線測試不碰 Unity）。
        /// </summary>
        static void KeyNameTest()
        {
            var names = new[] { "None", "Backspace", "A", "B", "C", "F9", "Mouse3" };
            Eq(Rules.MatchKeyName("Backspace", names), "Backspace", "按鍵名稱：照原樣");
            Eq(Rules.MatchKeyName("  backspace ", names), "Backspace", "按鍵名稱：不分大小寫、前後空白不算，回傳原本的寫法");
            Eq(Rules.MatchKeyName("mouse3", names), "Mouse3", "按鍵名稱：滑鼠鍵");
            Eq(Rules.MatchKeyName("None", names), "None", "按鍵名稱：None（不綁鍵）照收，由呼叫的人決定");
            Eq(Rules.MatchKeyName("A,B", names), null, "按鍵名稱：逗號分隔的多個名稱不收（Enum.TryParse 會 OR 成 C）");
            Eq(Rules.MatchKeyName("A, B", names), null, "按鍵名稱：逗號後有空白也不收");
            Eq(Rules.MatchKeyName("99", names), null, "按鍵名稱：數字不收");
            Eq(Rules.MatchKeyName("+99", names), null, "按鍵名稱：帶正號的數字不收");
            Eq(Rules.MatchKeyName("-1", names), null, "按鍵名稱：負數不收");
            Eq(Rules.MatchKeyName("", names), null, "按鍵名稱：空的不收");
            Eq(Rules.MatchKeyName(null, names), null, "按鍵名稱：null 不收");
            Eq(Rules.MatchKeyName("Back space", names), null, "按鍵名稱：中間有空白的不收");
            Eq(Rules.MatchKeyName("Backspace", null), null, "按鍵名稱：沒有名稱清單時不收");
        }

        static void HidePathsTest()
        {
            const string root = "C:/Users/Bob Lee/AppData/LocalLow/Questing Goose Studio/Probably Stolen";
            const string save = Rules.SaveFolderAlias, user = Rules.UserFolderAlias;
            Eq(Rules.HidePaths(@"Sharing violation on path C:\Users\Bob Lee\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModData\dbfoxtw_close-all-windows\slot_132.json", root),
               $@"Sharing violation on path {save}\ModData\dbfoxtw_close-all-windows\slot_132.json", "存檔資料夾：例外訊息是反斜線、Unity 給的是正斜線（Mono 的實際格式）");
            Eq(Rules.HidePaths("Could not find C:/Users/Bob Lee/AppData/LocalLow/Questing Goose Studio/Probably Stolen/ModData/x.json", root),
               $"Could not find {save}/ModData/x.json", "存檔資料夾：正斜線");
            Eq(Rules.HidePaths(@"path c:\USERS\bob lee\appdata\locallow\questing goose studio\PROBABLY STOLEN\ModData\a", root),
               $@"path {save}\ModData\a", "存檔資料夾：大小寫不同");
            Eq(Rules.HidePaths(@"Access to the path ""C:/Users/Bob Lee/AppData/LocalLow/Questing Goose Studio/Probably Stolen\ModData\dbfoxtw_close-all-windows\settings.json"" is denied.", root),
               $@"Access to the path ""{save}\ModData\dbfoxtw_close-all-windows\settings.json"" is denied.", "存檔資料夾：Path.Combine 接出來混著兩種斜線");
            Eq(Rules.HidePaths(@"Sharing violation on path C:\Users\Bob Lee\Desktop\x.json", root),
               $@"Sharing violation on path {user}\Desktop\x.json", "存檔資料夾以外：使用者資料夾換成代稱");
            Eq(Rules.HidePaths(@"Access to the path 'd:/users/Alice/x' is denied.", null),
               $"Access to the path '{user}/x' is denied.", "沒給存檔資料夾：照樣換使用者資料夾（正斜線、小寫）");
            Eq(Rules.HidePaths(@"Access to the path ""C:\Users\Alice"" is denied.", null),
               $@"Access to the path ""{user}"" is denied.", "路徑停在使用者資料夾本身：名稱到引號為止");
            Eq(Rules.HidePaths($@"a C:\Users\Bob Lee\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModData\s.json b C:\Users\Bob Lee\Documents\t.txt", root),
               $@"a {save}\ModData\s.json b {user}\Documents\t.txt", "存檔資料夾在使用者資料夾底下：先換存檔資料夾，其他的換使用者資料夾");
            Eq(Rules.HidePaths("Unexpected character encountered while parsing value: n. Path '', line 1, position 2.", root),
               "Unexpected character encountered while parsing value: n. Path '', line 1, position 2.", "沒有路徑的訊息原樣");
            Eq(Rules.HidePaths("磁碟滿了", root), "磁碟滿了", "中文訊息原樣");
            Eq(Rules.HidePaths(null, root), "沒有訊息", "null 的訊息");
            Eq(Rules.HidePaths("", root), "沒有訊息", "空的訊息");
            Eq(Rules.HidePaths("x", ""), "x", "存檔資料夾是空字串：不換");
            Eq(Rules.HidePaths(@"on path C:\Users\Bob Lee\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModData\a", root + "/"),
               $@"on path {save}\ModData\a", "存檔資料夾結尾多一條斜線也認得");
            Eq(Rules.HidePaths(@"on path C:\Users\Bob.Lee(1)\AppData\LocalLow\Q\P\ModData\a", "C:/Users/Bob.Lee(1)/AppData/LocalLow/Q/P"),
               $@"on path {save}\ModData\a", "存檔資料夾裡有正規式的特殊字元：照字面比對");
            // 不含括號的例子：有括號時就算沒有 Regex.Escape，(1) 變成群組也比不到 (，那項會一直過
            Check(!Rules.HidePaths(@"on path C:\Users\BobXLee\AppData\LocalLow\Q\P\ModData\a", "C:/Users/Bob.Lee/AppData/LocalLow/Q/P").Contains(save),
                "存檔資料夾的 . 不當成任意字元");
            Eq(Rules.HidePaths(@"on path C:\Users\Bob Lee\AppData\LocalLow\Questing Goose Studio\Probably Stolen Demo\x.json", root),
               $@"on path {user}\AppData\LocalLow\Questing Goose Studio\Probably Stolen Demo\x.json", "存檔資料夾後面接著別的字（Probably Stolen Demo）：不當成存檔資料夾，只換使用者資料夾");
            Eq(Rules.HidePaths(@"on path C:\Users\Bob Lee\AppData\LocalLow\Questing Goose Studio\Probably Stolen", root),
               "on path " + save, "存檔資料夾在訊息結尾");
            Eq(Rules.HidePaths(@"Access to the path 'C:\Users\Bob Lee\AppData\LocalLow\Questing Goose Studio\Probably Stolen' is denied.", root),
               $"Access to the path '{save}' is denied.", "存檔資料夾後面接引號");
            Eq(Rules.HidePaths(@"on path \\srv\home\bob\Probably Stolen\ModData\a", "//srv/home/bob/Probably Stolen"),
               $@"on path {save}\ModData\a", "UNC 路徑的存檔資料夾（開頭兩條斜線）");
        }
    }
}
