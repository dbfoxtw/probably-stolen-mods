using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ProbablyStolenTodo.Verify
{
    /// <summary>
    /// 資料檔的情境測試：在暫存資料夾模擬玩家的操作（開新遊戲、讀回舊存檔、檔案壞掉…），確認待辦對到正確的存檔、舊資料不會被刪。
    /// 遊戲裡資料檔透過 ModHelper 放在 ModData（TodoStore 的 IDataFiles），這裡換成暫存資料夾（<see cref="FolderFiles"/>）。
    /// 另外測介面字串（2.1.0 起的 Localization\*.csv）與挑語言、單複數（LocPick）。
    /// 結束時刪掉暫存資料夾。任何一項失敗就回傳非 0。執行：dotnet run --project mod\verify
    /// </summary>
    static class Program
    {
        /// <summary>
        /// 資料檔放在一個資料夾（遊戲裡是 ModHelper 的 ModData）：讀寫方式照 ModHelper（UTF-8 沒有 BOM、子資料夾自己建、刪不存在的檔回 false）。
        /// CrashOn：寫這個檔時只寫一半就丟例外，模擬寫到一半遊戲當掉。FailOn：寫這個檔時什麼都沒寫就丟例外（例如檔案被鎖住）。ReadFailOn：讀這個檔時丟例外。
        /// </summary>
        sealed class FolderFiles : IDataFiles
        {
            readonly string _root;
            public string CrashOn, FailOn, ReadFailOn;
            /// <summary>DeleteFailOn：刪這個檔時丟例外。ExistsFailOn：查這個開頭的路徑在不在時丟例外（模擬意料之外的錯誤）。</summary>
            public string DeleteFailOn, ExistsFailOn;
            /// <summary>位元組寫入一律丟例外（讀不懂的檔改名保留失敗）。</summary>
            public bool FailBytes;

            public FolderFiles(string root) => _root = root;

            string Full(string path) => Path.Combine(_root, path.Replace('/', Path.DirectorySeparatorChar));

            public bool Exists(string path)
            {
                if (ExistsFailOn != null && path.StartsWith(ExistsFailOn, StringComparison.Ordinal)) throw new IOException("模擬查不了");
                return File.Exists(Full(path));
            }

            public string Read(string path)
            {
                if (path == ReadFailOn) throw new IOException("模擬讀不了");
                return File.Exists(Full(path)) ? File.ReadAllText(Full(path)) : null;
            }

            public void Write(string path, string text)
            {
                var full = Full(path);
                Directory.CreateDirectory(Path.GetDirectoryName(full));
                if (path == FailOn) throw new IOException("模擬寫不進去");
                if (path == CrashOn)
                {
                    File.WriteAllText(full, text.Substring(0, text.Length / 2), new UTF8Encoding(false));
                    throw new IOException("模擬寫到一半當掉");
                }
                File.WriteAllText(full, text ?? "", new UTF8Encoding(false));
            }

            public byte[] ReadBytes(string path) => File.Exists(Full(path)) ? File.ReadAllBytes(Full(path)) : null;

            public void WriteBytes(string path, byte[] bytes)
            {
                var full = Full(path);
                Directory.CreateDirectory(Path.GetDirectoryName(full));
                if (FailBytes) throw new IOException("模擬寫不進去");
                File.WriteAllBytes(full, bytes ?? new byte[0]);
            }

            public bool Delete(string path)
            {
                if (path == DeleteFailOn) throw new IOException("模擬刪不掉");
                if (!File.Exists(Full(path))) return false;
                File.Delete(Full(path));
                return true;
            }
        }

        static TodoStore Store(string dir, ILog log) => new TodoStore(new FolderFiles(dir), log);

        sealed class ListLog : ILog
        {
            public readonly List<string> Lines = new List<string>();
            public void Msg(string s) => Lines.Add("[訊息] " + s);
            public void Warning(string s) => Lines.Add("[警告] " + s);
            public void Error(string s) => Lines.Add("[錯誤] " + s);
        }

        static int _fail, _pass;

        static void Check(bool ok, string what)
        {
            if (ok) _pass++;
            else { _fail++; Console.WriteLine("失敗：" + what); }
        }

        static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            if (args.Length == 2 && args[0] == "icons") return DumpIcons(args[1]);
            var dir = Path.Combine(Path.GetTempPath(), "ProbablyStolenTodo-verify-" + Guid.NewGuid().ToString("N"));
            try { Run(dir); }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            Console.WriteLine($"資料檔測試：{_pass} 項通過、{_fail} 項失敗");
            return _fail == 0 ? 0 : 1;
        }

        /// <summary>
        /// 開發用：把圖示的形狀畫成 PGM 灰階圖（白＝不透明），在遊戲外檢查長相。
        /// dotnet run --project mod\verify -- icons 輸出資料夾
        /// </summary>
        static int DumpIcons(string outDir)
        {
            Directory.CreateDirectory(outDir);
            var shapes = new (string name, Func<float, float, float> f)[]
            {
                ("repeat", IconShapes.Repeat),
                ("handle", IconShapes.Handle),
                ("arrow", IconShapes.Arrow),
                ("grip", IconShapes.Grip),
                ("gear", IconShapes.Gear),
                ("pencil", IconShapes.Pencil),
                ("lock-closed", IconShapes.LockClosed),
                ("lock-open", IconShapes.LockOpen),
            };
            foreach (var (name, f) in shapes)
            {
                var a = IconShapes.Render(f);
                int n = IconShapes.N;
                using var fs = File.Create(Path.Combine(outDir, name + ".pgm"));
                var head = Encoding.ASCII.GetBytes($"P5 {n} {n} 255\n");
                fs.Write(head, 0, head.Length);
                for (int y = n - 1; y >= 0; y--) // PGM 由上往下
                    for (int x = 0; x < n; x++)
                        fs.WriteByte((byte)Math.Round(a[y * n + x] * 255));
            }
            Console.WriteLine($"已輸出 {shapes.Length} 個圖示到 {outDir}");
            return 0;
        }

        static string[] Files(string dir) =>
            Directory.Exists(dir)
                ? Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(dir, f).Replace('\\', '/')).OrderBy(f => f).ToArray()
                : Array.Empty<string>();

        static void Run(string dir)
        {
            var log = new ListLog();
            var store = Store(dir, log);
            const string runA = "91c3eaa3-c879-4ae6-836d-0d5078fa1219", runB = "a31ac040-5aef-45e2-92bf-792ee6e36046";

            // 1. 第一次打開：沒有檔案、也不會建立檔案（玩家沒編輯就不寫）
            var a = store.Open(9, runA);
            Check(a.Slot == 9 && a.RunId == runA && a.Items.Count == 0, "新的一份是空的");
            Check(Files(dir).Length == 0, "只打開不寫檔");

            // 2. 編輯後存檔，中文直接寫出來，再讀回來內容相同
            a.Items.Add(new TodoItem { Kind = TodoItem.KindTodo, Text = "週六前備好房租" });
            a.Items.Add(new TodoItem { Kind = TodoItem.KindNote, Text = "房東：每 7 天收一次\n第二行" });
            a.Items[0].Done = true;
            store.Save(a);
            Check(Files(dir).SequenceEqual(new[] { "slot_9.json" }), "存成 slot_9.json、沒有留下暫存檔");
            var json = File.ReadAllText(Path.Combine(dir, "slot_9.json"), Encoding.UTF8);
            Check(json.Contains("週六前備好房租") && json.Contains(runA), "檔案裡中文沒有被跳脫、有記 runId");
            var a2 = Store(dir, log).Open(9, runA);
            Check(a2.Items.Count == 2 && a2.Items[0].Done && a2.Items[0].HasCheck && !a2.Items[1].HasCheck
                  && a2.Items[1].Text == "房東：每 7 天收一次\n第二行" && a2.Items[0].Id == a.Items[0].Id, "讀回來內容相同");

            // 3. 同一槽開了新遊戲（runId 不同）：舊的改名封存，新的是空的
            var b = store.Open(9, runB);
            Check(b.RunId == runB && b.Items.Count == 0, "新遊戲是空的一份");
            Check(Files(dir).SequenceEqual(new[] { $"archive/slot_9_{runA}.json" }), "舊的封存到 archive/、沒有刪");
            b.Items.Add(new TodoItem { Text = "新遊戲的待辦" });
            store.Save(b);

            // 4. 讀回舊遊戲的存檔（例如還原備份）：新的封存，舊的從封存區搬回來
            var a3 = store.Open(9, runA);
            Check(a3.RunId == runA && a3.Items.Count == 2 && a3.Items[0].Text == "週六前備好房租", "舊遊戲的待辦搬回來");
            Check(Files(dir).SequenceEqual(new[] { $"archive/slot_9_{runB}.json", "slot_9.json" }), "新遊戲的待辦改去封存");

            // 5. 封存時撞名：不覆蓋，另取加時間的名字
            File.Copy(Path.Combine(dir, "slot_9.json"), Path.Combine(dir, "archive", $"slot_9_{runA}.json"));
            var b2 = store.Open(9, runB);
            Check(b2.RunId == runB && b2.Items.Count == 1, "又切回新遊戲");
            var files = Files(dir);
            Check(files.Contains($"archive/slot_9_{runA}.json") && files.Count(f => f.StartsWith($"archive/slot_9_{runA}_", StringComparison.Ordinal)) == 1,
                  "撞名時另存一份，兩份都在");

            // 6. 同一場遊戲換了槽號（例如找回存檔把檔案搬到新槽號）：新槽號從空的開始，舊槽的檔不動
            var slot9 = File.ReadAllText(Path.Combine(dir, "slot_9.json"), Encoding.UTF8);
            var c = store.Open(3, runB);
            Check(!ReferenceEquals(c, b2) && c.Slot == 3 && c.RunId == runB && c.Items.Count == 0 && !File.Exists(Path.Combine(dir, "slot_3.json")),
                  "槽號變了：新槽號是空的");
            Check(File.ReadAllText(Path.Combine(dir, "slot_9.json"), Encoding.UTF8) == slot9, "槽號變了：舊槽的檔不動");
            c.Items.Add(new TodoItem { Text = "第 3 槽" });
            store.Save(c);

            // 7b. 壞檔裡有不合法的 UTF-8：改名留著的檔一個位元組都不變（用位元組搬，不讀成文字再寫回）
            var badBytes = new byte[] { 0x7B, 0x20, 0xFF, 0xFE, 0xC3, 0x28, 0x20, 0x7D };
            File.WriteAllBytes(Path.Combine(dir, "slot_4.json"), badBytes);
            store.Open(4, runA);
            var broken4 = Files(dir).FirstOrDefault(f => f.StartsWith("slot_4.broken-", StringComparison.Ordinal));
            Check(broken4 != null && File.ReadAllBytes(Path.Combine(dir, broken4)).SequenceEqual(badBytes) && !File.Exists(Path.Combine(dir, "slot_4.json")),
                  "不合法的 UTF-8：改名留著的檔位元組不變");

            // 7. 檔案壞掉：改名保留（內容不變），另開新的
            File.WriteAllText(Path.Combine(dir, "slot_5.json"), "{ 這不是 JSON", Encoding.UTF8);
            var broken = store.Open(5, runA);
            var brokenName = Files(dir).FirstOrDefault(f => f.StartsWith("slot_5.broken-", StringComparison.Ordinal) && f.EndsWith(".json", StringComparison.Ordinal));
            Check(broken.Items.Count == 0 && !File.Exists(Path.Combine(dir, "slot_5.json")) && brokenName != null, "壞掉的檔案改名留著");
            Check(brokenName != null && File.ReadAllText(Path.Combine(dir, brokenName), Encoding.UTF8) == "{ 這不是 JSON", "改名留著的檔案內容不變");
            Check(log.Lines.Any(l => l.StartsWith("[錯誤] 讀不懂 slot_5.json", StringComparison.Ordinal)), "壞檔有寫進 log");

            // 8. 新版 mod 加的欄位、不認得的種類，用這版存檔時原樣保留
            File.WriteAllText(Path.Combine(dir, "slot_6.json"),
                "{\"version\":9,\"slot\":6,\"runId\":\"r6\",\"tags\":[1,2],\"items\":[{\"id\":\"x\",\"kind\":\"weekly\",\"text\":\"週六開獎\",\"done\":false,\"weekday\":6}]}",
                Encoding.UTF8);
            var f6 = store.Open(6, "r6");
            Check(f6.Items.Count == 1 && f6.Items[0].Kind == "weekly" && !f6.Items[0].HasCheck, "不認得的種類照樣讀進來（當成筆記）");
            store.Save(f6);
            var j6 = File.ReadAllText(Path.Combine(dir, "slot_6.json"), Encoding.UTF8);
            Check(j6.Contains("\"tags\"") && j6.Contains("\"weekday\": 6") && j6.Contains("\"kind\": \"weekly\"") && j6.Contains("\"version\": 9"),
                  "多的欄位、比較新的版本號存回去沒有掉");

            // 8b. 舊版（version 1）的檔案用這版存過，版本號升上來
            File.WriteAllText(Path.Combine(dir, "slot_8.json"), "{\"version\":1,\"slot\":8,\"runId\":\"r8\",\"items\":[]}", Encoding.UTF8);
            var f8 = store.Open(8, "r8");
            store.Save(f8);
            Check(File.ReadAllText(Path.Combine(dir, "slot_8.json"), Encoding.UTF8).Contains($"\"version\": {SlotData.CurrentVersion}"), "舊版檔案存過後版本號升級");

            // 9. 舊資料缺欄位、items 有 null：補成預設值
            File.WriteAllText(Path.Combine(dir, "slot_7.json"), "{\"slot\":7,\"runId\":\"r7\",\"items\":[null,{\"kind\":\"note\"}]}", Encoding.UTF8);
            var f7 = store.Open(7, "r7");
            Check(f7.Items.Count == 1 && f7.Items[0].Text == "" && f7.Items[0].Kind == TodoItem.KindNote, "缺欄位補預設值");

            // 9b. 玩家在遊戲裡刪了存檔：那一槽的待辦檔直接刪掉（不封存），其他槽與封存區不動
            var before = Files(dir);
            Check(store.DeleteSlot(3) && !File.Exists(Path.Combine(dir, "slot_3.json")), "刪存檔：那一槽的待辦檔刪掉");
            Check(Files(dir).SequenceEqual(before.Where(f => f != "slot_3.json")), "刪存檔：其他槽與封存區不動、沒有另外封存");
            Check(!store.DeleteSlot(3) && !store.DeleteSlot(42), "刪存檔：沒有待辦檔時不做事");
            Check(store.DeleteSlot(9) && Files(dir).Contains($"archive/slot_9_{runA}.json"), "刪存檔：同一槽封存區裡的舊待辦不動");

            // 10. 設定檔：沒有檔案時用預設值，存了再讀回來
            var s = store.LoadSettings();
            Check(s.PanelX == null && s.PanelY == null, "沒有設定檔時是預設位置");
            Check(s.CollapsedSections != null && s.CollapsedSections.Count == 0, "沒有設定檔時沒有摺起來的分區");
            s.PanelX = 120.5f;
            s.PanelY = -300f;
            s.CollapsedSections.Add("abc");
            store.SaveSettings(s);
            var s2 = Store(dir, log).LoadSettings();
            Check(s2.PanelX == 120.5f && s2.PanelY == -300f && s2.CollapsedSections.SequenceEqual(new[] { "abc" }), "設定檔讀回來相同");
            File.WriteAllText(Path.Combine(dir, "settings.json"), "{\"panelX\":1,\"collapsedSections\":null}", Encoding.UTF8);
            Check(store.LoadSettings().CollapsedSections != null, "設定檔的清單是 null 時補成空的");
            File.WriteAllText(Path.Combine(dir, "settings.json"), "壞掉", Encoding.UTF8);
            Check(store.LoadSettings().PanelX == null, "設定檔壞掉時用預設值");

            Check(!Files(dir).Any(f => f.EndsWith(".tmp", StringComparison.Ordinal)), "沒有留下暫存檔");
            if (_fail > 0) foreach (var l in log.Lines) Console.WriteLine(l);

            Interrupted(Path.Combine(dir, "tmp"));
            DemoFormat(Path.Combine(dir, "demo"));
            DeleteSlot(Path.Combine(dir, "delete"));
            Duplicate(Path.Combine(dir, "duplicate"));
            DailyReset();
            NightLog();
            DayScenarios();
            Sections();
            FollowGame(Path.Combine(dir, "gate"));
            AutosaveBlockCheck();
            SettingsPage(Path.Combine(dir, "settings"));
            InputRulesCheck();
            EditRulesCheck();
            SlotDeleteFlow();
            SlotDuplicateFlow();
            StringsTest();
            LocPickTest();
            LogPathsTest();
            LogPathsSourceTest();
        }

        /// <summary>
        /// 寫到一半當掉（ModHelper 沒有改名，寫檔是「先寫 .tmp → 再寫正式檔 → 刪 .tmp」）：
        /// 下次打開時正式檔讀不懂或不在、.tmp 讀得懂就用 .tmp；正式檔讀得懂就用它、刪掉留下的 .tmp。
        /// </summary>
        static void Interrupted(string dir)
        {
            var log = new ListLog();
            var files = new FolderFiles(dir);
            var store = new TodoStore(files, log);
            string P(string name) => Path.Combine(dir, name);

            // 寫正式檔寫到一半當掉：正式檔只剩半截，.tmp 是完整的新內容
            var d = store.Open(13, "r13");
            d.Items.Add(Item(TodoItem.KindTodo, "第一版"));
            store.Save(d);
            d.Items.Add(Item(TodoItem.KindTodo, "寫到一半"));
            files.CrashOn = "slot_13.json";
            store.Save(d);
            files.CrashOn = null;
            Check(File.Exists(P("slot_13.json.tmp")) && log.Lines.Any(l => l.StartsWith("[錯誤] 寫入 slot_13.json 失敗", StringComparison.Ordinal)),
                  "寫正式檔失敗：留下 .tmp、log 有寫");
            var r = Store(dir, log).Open(13, "r13");
            Check(Names(r.Items) == "第一版,寫到一半" && !File.Exists(P("slot_13.json.tmp")), "正式檔寫到一半：用 .tmp 復原、.tmp 刪掉");
            Check(Names(Store(dir, log).Open(13, "r13").Items) == "第一版,寫到一半", "復原的內容寫回了正式檔");

            // 寫 .tmp 寫到一半當掉：正式檔沒動，用正式檔、刪掉半截的 .tmp
            files.CrashOn = "slot_13.json.tmp";
            r.Items.Add(Item(TodoItem.KindTodo, "沒寫成"));
            store.Save(r);
            files.CrashOn = null;
            var r2 = Store(dir, log).Open(13, "r13");
            Check(Names(r2.Items) == "第一版,寫到一半" && !File.Exists(P("slot_13.json.tmp")), "寫 .tmp 時當掉：用原本的正式檔、半截的 .tmp 刪掉");

            // 只有 .tmp（第一次寫正式檔之前當掉）
            File.WriteAllText(P("slot_14.json.tmp"), "{\"version\":2,\"slot\":14,\"runId\":\"r14\",\"items\":[{\"kind\":\"note\",\"text\":\"只有暫存檔\"}]}", Encoding.UTF8);
            var r14 = store.Open(14, "r14");
            Check(Names(r14.Items) == "只有暫存檔" && File.Exists(P("slot_14.json")) && !File.Exists(P("slot_14.json.tmp")), "只有 .tmp：用它、寫成正式檔");

            // 兩個都讀得懂：用 .tmp（寫的順序是 .tmp → 正式檔 → 刪 .tmp，兩個同時在時 .tmp 不會比較舊；正式檔可能是寫失敗留下的舊內容）
            File.WriteAllText(P("slot_15.json"), "{\"slot\":15,\"runId\":\"r15\",\"items\":[{\"text\":\"舊的正式檔\"}]}", Encoding.UTF8);
            File.WriteAllText(P("slot_15.json.tmp"), "{\"slot\":15,\"runId\":\"r15\",\"items\":[{\"text\":\"新的暫存\"}]}", Encoding.UTF8);
            Check(Names(store.Open(15, "r15").Items) == "新的暫存" && !File.Exists(P("slot_15.json.tmp")), "兩個都讀得懂：用 .tmp、刪掉 .tmp");
            Check(File.ReadAllText(P("slot_15.json"), Encoding.UTF8).Contains("新的暫存"), "兩個都讀得懂：.tmp 的內容寫回正式檔");

            // 寫正式檔失敗（沒寫到一半，例如檔案被鎖住）：正式檔還是舊的、讀得懂，下次打開要拿到 .tmp 的新內容
            var f18 = store.Open(18, "r18");
            f18.Items.Add(Item(TodoItem.KindTodo, "舊"));
            store.Save(f18);
            f18.Items.Add(Item(TodoItem.KindTodo, "新"));
            files.FailOn = "slot_18.json";
            Check(!store.Save(f18), "寫正式檔失敗時 Save 回傳 false");
            files.FailOn = null;
            Check(Names(Store(dir, log).Open(18, "r18").Items) == "舊,新" && !File.Exists(P("slot_18.json.tmp")), "寫正式檔失敗：下次打開用 .tmp 的新內容");

            // 兩個都讀不懂：正式檔改名留著，.tmp 刪掉，另開新的
            File.WriteAllText(P("slot_16.json"), "{ 壞", Encoding.UTF8);
            File.WriteAllText(P("slot_16.json.tmp"), "{ 也壞", Encoding.UTF8);
            var r16 = store.Open(16, "r16");
            Check(r16.Items.Count == 0 && !File.Exists(P("slot_16.json")) && !File.Exists(P("slot_16.json.tmp"))
                  && Files(dir).Any(f => f.StartsWith("slot_16.broken-", StringComparison.Ordinal)), "兩個都讀不懂：正式檔改名留著、.tmp 刪掉");

            // 設定檔也一樣
            File.WriteAllText(P("settings.json"), "{ \"fontScale\": 1", Encoding.UTF8);
            File.WriteAllText(P("settings.json.tmp"), "{\"fontScale\":130}", Encoding.UTF8);
            Check(store.LoadSettings().FontScale == 130 && !File.Exists(P("settings.json.tmp")), "設定檔寫到一半：用 .tmp 復原");

            // 封存（子資料夾）也走同樣的寫法：寫新的檔＋刪舊的，沒有留下暫存檔
            var a = store.Open(17, "runA");
            a.Items.Add(Item(TodoItem.KindTodo, "A"));
            store.Save(a);
            store.Open(17, "runB");
            Check(File.Exists(P("archive/slot_17_runA.json")) && !File.Exists(P("slot_17.json")), "封存到 archive/ 子資料夾");
            Check(Names(store.Open(17, "runA").Items) == "A" && !File.Exists(P("archive/slot_17_runA.json")), "從 archive/ 搬回來");

            // 封存的時候新的檔寫不進去：舊的留著，不會兩邊都沒有；這次不綁定（回傳 null），新的一場編輯了也不會蓋掉舊的
            var before17 = File.ReadAllText(P("slot_17.json"), Encoding.UTF8);
            files.CrashOn = "archive/slot_17_runA.json.tmp";
            var b = store.Open(17, "runB");
            files.CrashOn = null;
            Check(b == null && File.Exists(P("slot_17.json")) && log.Lines.Any(l => l.StartsWith("[錯誤] 封存 slot_17.json 失敗", StringComparison.Ordinal)),
                  "封存失敗時正式檔留著、不綁定（拿不到可以編輯的資料）");
            Check(log.Lines.Any(l => l.StartsWith("[警告] 第 17 槽換了另一場遊戲，但舊的待辦封存失敗：slot_17.json 留著沒動；這次不顯示待辦", StringComparison.Ordinal)),
                  "封存失敗時寫警告（哪一槽、舊檔留著、這次不顯示）");
            Check(File.ReadAllText(P("slot_17.json"), Encoding.UTF8) == before17 && !File.Exists(P("archive/slot_17_runA.json")),
                  "封存失敗後舊的 slot_17.json 內容沒變");
            // 之後封存成功（下次進店或讀檔再試）：照常綁定，舊的封存起來，新的一場編輯後寫進 slot_17.json
            var b2 = store.Open(17, "runB");
            Check(b2 != null && b2.RunId == "runB" && b2.Items.Count == 0 && Names(Store(dir, log).Open(17, "runA").Items) == "A",
                  "之後封存成功：照常綁定，舊的封存起來、讀回那一場時搬得回來");
            b2 = store.Open(17, "runB");
            b2.Items.Add(Item(TodoItem.KindTodo, "B"));
            Check(store.Save(b2) && Names(Store(dir, log).Open(17, "runB").Items) == "B" && File.Exists(P("archive/slot_17_runA.json")),
                  "之後封存成功：新的一場編輯後照常存，舊的在封存區");

            // 連續兩次寫檔失敗：第一次 .tmp 寫成、正式檔寫到一半壞掉（.tmp 是唯一完整的一份），第二次寫 .tmp 又寫到一半。
            // 寫新的之前先用留下的 .tmp 把正式檔寫回，兩份不會一起沒了：讀回來是第一次寫的內容
            var f40 = store.Open(40, "r40");
            f40.Items.Add(Item(TodoItem.KindTodo, "原本"));
            store.Save(f40);
            f40.Items.Add(Item(TodoItem.KindTodo, "第一次"));
            files.CrashOn = "slot_40.json";
            Check(!store.Save(f40) && File.Exists(P("slot_40.json.tmp")), "連續失敗：第一次正式檔寫到一半，.tmp 留著");
            f40.Items.Add(Item(TodoItem.KindTodo, "第二次"));
            files.CrashOn = "slot_40.json.tmp";
            Check(!store.Save(f40), "連續失敗：第二次寫 .tmp 寫到一半，Save 回傳 false");
            files.CrashOn = null;
            Check(Names(Store(dir, log).Open(40, "r40").Items) == "原本,第一次" && !File.Exists(P("slot_40.json.tmp")),
                  "連續兩次寫檔失敗：讀回來是第一次寫的內容，沒丟");

            // 上次的 .tmp 寫回正式檔也失敗：這次不寫新的、回傳 false，.tmp 原樣留著；之後寫得進去時先復原再寫，最後的改動也在
            var f41 = store.Open(41, "r41");
            f41.Items.Add(Item(TodoItem.KindTodo, "原本"));
            store.Save(f41);
            f41.Items.Add(Item(TodoItem.KindTodo, "第一次"));
            files.CrashOn = "slot_41.json";
            store.Save(f41);
            files.CrashOn = null;
            var tmp41 = File.ReadAllText(P("slot_41.json.tmp"), Encoding.UTF8);
            f41.Items.Add(Item(TodoItem.KindTodo, "第二次"));
            files.FailOn = "slot_41.json";
            Check(!store.Save(f41) && File.ReadAllText(P("slot_41.json.tmp"), Encoding.UTF8) == tmp41
                  && log.Lines.Any(l => l.StartsWith("[錯誤] 寫入 slot_41.json 先不寫：上次沒寫完的 slot_41.json.tmp 還沒寫回", StringComparison.Ordinal)),
                  "寫回正式檔失敗：這次不寫新的、回傳 false、.tmp 原樣留著");
            files.FailOn = null;
            Check(Names(Store(dir, log).Open(41, "r41").Items) == "原本,第一次", "寫回失敗後讀：用留著的 .tmp（第一次的內容）");
            Check(store.Save(f41) && Names(Store(dir, log).Open(41, "r41").Items) == "原本,第一次,第二次" && !File.Exists(P("slot_41.json.tmp")),
                  "之後寫得進去：最後的改動也存進去、沒有留下 .tmp");

            // 讀 .tmp 本身失敗（例如被別的程式占著）：不知道裡面是什麼，這次不寫、.tmp 原樣留著
            var f42 = store.Open(42, "r42");
            f42.Items.Add(Item(TodoItem.KindTodo, "原本"));
            store.Save(f42);
            File.WriteAllText(P("slot_42.json.tmp"), "{\"slot\":42,\"runId\":\"r42\",\"items\":[{\"text\":\"暫存\"}]}", Encoding.UTF8);
            files.ReadFailOn = "slot_42.json.tmp";
            Check(!store.Save(f42) && File.ReadAllText(P("slot_42.json.tmp"), Encoding.UTF8).Contains("暫存")
                  && log.Lines.Any(l => l.StartsWith("[錯誤] 寫入 slot_42.json 先不寫：讀不了上次沒寫完的 slot_42.json.tmp", StringComparison.Ordinal)),
                  "讀不了 .tmp：這次不寫、.tmp 原樣留著");
            files.ReadFailOn = null;
            Check(Names(Store(dir, log).Open(42, "r42").Items) == "暫存" && !File.Exists(P("slot_42.json.tmp")), "讀得到之後：照常用 .tmp 復原");

            // 正式檔一直寫不進去（唯讀、被占著），.tmp 寫得進去：正式檔完好，每次照常寫新的 .tmp（新的內容包含舊 .tmp 的改動）。
            // 連續存三次、重開讀回第三次的內容（不會因為 .tmp 寫不回去就整次不寫，「馬上存」關遊戲才不會丟）
            var f43 = store.Open(43, "r43");
            f43.Items.Add(Item(TodoItem.KindTodo, "原本"));
            store.Save(f43);
            files.FailOn = "slot_43.json";
            for (int i = 1; i <= 3; i++)
            {
                f43.Items.Add(Item(TodoItem.KindTodo, $"第{i}次"));
                Check(!store.Save(f43) && File.ReadAllText(P("slot_43.json.tmp"), Encoding.UTF8).Contains($"第{i}次"),
                      $"正式檔一直寫不進去：第 {i} 次存，Save 回傳 false、新的 .tmp 照常寫");
            }
            files.FailOn = null;
            Check(!log.Lines.Any(l => l.StartsWith("[錯誤] 寫入 slot_43.json 先不寫", StringComparison.Ordinal)), "正式檔完好時不會「先不寫」");
            Check(Names(Store(dir, log).Open(43, "r43").Items) == "原本,第1次,第2次,第3次" && !File.Exists(P("slot_43.json.tmp"))
                  && File.ReadAllText(P("slot_43.json"), Encoding.UTF8).Contains("第3次"), "正式檔一直寫不進去、連續存三次：重開讀回第三次的內容、寫回正式檔");

            // 讀不了待辦檔（讀檔本身失敗，例如被別的程式占著）：不綁定（回傳 null）、原檔不動、寫警告；讀得到之後照常
            var f44 = store.Open(44, "r44");
            f44.Items.Add(Item(TodoItem.KindTodo, "原本"));
            store.Save(f44);
            var before44 = File.ReadAllText(P("slot_44.json"), Encoding.UTF8);
            files.ReadFailOn = "slot_44.json";
            Check(store.Open(44, "r44") == null && File.ReadAllText(P("slot_44.json"), Encoding.UTF8) == before44, "讀不了待辦檔：不綁定、原檔不動");
            Check(log.Lines.Any(l => l.StartsWith("[警告] 第 44 槽的待辦檔 slot_44.json 讀不了（或讀不懂又沒能另存一份，或上次沒寫完的暫存檔讀不了）：檔案都留著沒動；這次不顯示待辦", StringComparison.Ordinal)),
                  "讀不了待辦檔：寫警告（哪一槽、原檔留著、這次不顯示）");
            Check(store.Open(44, "r44-new") == null && !File.Exists(P("archive/slot_44_r44.json")), "讀不了待辦檔、又換了另一場：照樣不綁定、不封存");
            files.ReadFailOn = null;
            Check(Names(store.Open(44, "r44").Items) == "原本", "讀得到之後：照常綁定");

            // 讀不懂、改名保留又失敗：原檔是唯一的一份，不綁定、原檔不動
            File.WriteAllText(P("slot_45.json"), "{ 壞", Encoding.UTF8);
            files.FailBytes = true;
            Check(store.Open(45, "r45") == null && File.ReadAllText(P("slot_45.json"), Encoding.UTF8) == "{ 壞"
                  && !Files(dir).Any(f => f.StartsWith("slot_45.broken-", StringComparison.Ordinal)), "讀不懂、改名保留又失敗：不綁定、原檔不動");
            files.FailBytes = false;
            // 讀不懂、改名保留成功：壞檔已經留了一份，照舊給空的一份
            var r45 = store.Open(45, "r45");
            Check(r45 != null && r45.Items.Count == 0 && !File.Exists(P("slot_45.json"))
                  && Files(dir).Any(f => f.StartsWith("slot_45.broken-", StringComparison.Ordinal)), "讀不懂、改名保留成功：照舊給空的一份");

            // 設定檔也一樣：.tmp 還在時寫新的設定前先復原
            File.WriteAllText(P("settings.json"), "{ \"fontScale\": 1", Encoding.UTF8);
            File.WriteAllText(P("settings.json.tmp"), "{\"fontScale\":120}", Encoding.UTF8);
            files.CrashOn = "settings.json.tmp";
            Check(!store.SaveSettings(new Settings { FontScale = 90 }), "設定檔：寫新的 .tmp 寫到一半，回傳 false");
            files.CrashOn = null;
            Check(store.LoadSettings().FontScale == 120 && !File.Exists(P("settings.json.tmp")), "設定檔：寫新的之前先用 .tmp 復原，沒丟");

            // 封存區的檔還留著寫到一半的 .tmp：搬回來時照樣用 .tmp 的內容
            File.WriteAllText(P("archive/slot_19_r19.json"), "{ 半截", Encoding.UTF8);
            File.WriteAllText(P("archive/slot_19_r19.json.tmp"), "{\"slot\":19,\"runId\":\"r19\",\"items\":[{\"text\":\"封存的\"}]}", Encoding.UTF8);
            Check(Names(store.Open(19, "r19").Items) == "封存的" && !File.Exists(P("archive/slot_19_r19.json")) && !File.Exists(P("archive/slot_19_r19.json.tmp")),
                  "從封存區搬回時用 .tmp 復原");
            // 封存區的檔讀不懂：不搬（留在封存區），新的一份是空的
            File.WriteAllText(P("archive/slot_20_r20.json"), "{ 壞掉", Encoding.UTF8);
            Check(store.Open(20, "r20").Items.Count == 0 && File.Exists(P("archive/slot_20_r20.json")) && !File.Exists(P("slot_20.json")),
                  "封存區的檔讀不懂：留在封存區、不搬");

            TmpLocked(dir, files, store, log);
            ArchiveLocked(dir, files, store, log);
            ReviewFixes(dir, files, store, log);

            Check(!Files(dir).Any(f => f.EndsWith(".tmp", StringComparison.Ordinal)), "復原後沒有留下暫存檔");
            if (_fail > 0) foreach (var l in log.Lines) Console.WriteLine(l);
        }

        /// <summary>
        /// 正式檔 A、上次沒寫完的 .tmp 是 A、B（寫正式檔失敗留下的）：.tmp 比正式檔新。
        /// </summary>
        static void NewerTmp(string dir, FolderFiles files, TodoStore store, int slot, string runId)
        {
            var d = store.Open(slot, runId);
            d.Items.Add(Item(TodoItem.KindTodo, "A"));
            store.Save(d);
            d.Items.Add(Item(TodoItem.KindTodo, "B"));
            files.FailOn = $"slot_{slot}.json";
            store.Save(d);
            files.FailOn = null;
            var main = File.ReadAllText(Path.Combine(dir, $"slot_{slot}.json"), Encoding.UTF8);
            var tmp = File.ReadAllText(Path.Combine(dir, $"slot_{slot}.json.tmp"), Encoding.UTF8);
            Check(main.Contains("\"A\"") && !main.Contains("\"B\"") && tmp.Contains("\"B\""), $"第 {slot} 槽：正式檔是 A、.tmp 是 A、B");
        }

        /// <summary>
        /// 上次沒寫完的 .tmp 讀不了（被防毒、雲端同步占著）：它可能比正式檔新，打開不綁定、複製存檔不複製，原檔與 .tmp 都不動。
        /// 用正式檔綁定的話，之後寫檔時 .tmp（那時讀得到）先寫回正式檔、再被記憶體裡的舊清單蓋掉，.tmp 多的那幾項就沒了。
        /// </summary>
        static void TmpLocked(string dir, FolderFiles files, TodoStore store, ListLog log)
        {
            string P(string name) => Path.Combine(dir, name);
            string Text(string name) => File.ReadAllText(P(name), Encoding.UTF8);

            // 打開：不綁定（回傳 null）、正式檔與 .tmp 不動、有警告；讀得到之後用 .tmp（A、B），加 C 存檔後重開是 A、B、C
            NewerTmp(dir, files, store, 46, "r46");
            var main46 = Text("slot_46.json");
            var tmp46 = Text("slot_46.json.tmp");
            int n = log.Lines.Count;
            files.ReadFailOn = "slot_46.json.tmp";
            Check(store.Open(46, "r46") == null && Text("slot_46.json") == main46 && Text("slot_46.json.tmp") == tmp46,
                  "讀不了 .tmp：不綁定、正式檔與 .tmp 都不動");
            var lines = log.Lines.Skip(n).ToList();
            Check(lines.Any(l => l.StartsWith("[錯誤] 讀不了 slot_46.json.tmp（模擬讀不了）：上次沒寫完的暫存檔", StringComparison.Ordinal))
                  && lines.Any(l => l.StartsWith("[警告] 第 46 槽的待辦檔 slot_46.json 讀不了", StringComparison.Ordinal)),
                  "讀不了 .tmp：寫錯誤（哪個暫存檔）與警告（哪一槽、這次不顯示）");
            Check(!lines.Any(l => l.Contains("照常讀")), "讀不了 .tmp：不再寫「照常讀正式檔」");
            Check(store.Open(46, "r46-new") == null && !File.Exists(P("archive/slot_46_r46.json")) && Text("slot_46.json.tmp") == tmp46,
                  "讀不了 .tmp、又換了另一場：照樣不綁定、不封存");
            files.ReadFailOn = null;
            var g46 = store.Open(46, "r46");
            Check(g46 != null && Names(g46.Items) == "A,B" && !File.Exists(P("slot_46.json.tmp")), "讀得到之後：用 .tmp 復原（A、B）");
            g46.Items.Add(Item(TodoItem.KindTodo, "C"));
            Check(store.Save(g46) && Names(Store(dir, log).Open(46, "r46").Items) == "A,B,C" && !File.Exists(P("slot_46.json.tmp")),
                  "讀得到之後加 C 存檔：重開是 A、B、C，B 沒丟、沒有留下 .tmp");

            // 複製存檔：來源的 .tmp 讀不了時不複製（回傳 false）、目的槽沒有任何檔、來源不動；讀得到之後照常複製（含 .tmp 的 B）
            NewerTmp(dir, files, store, 47, "r47");
            var main47 = Text("slot_47.json");
            var tmp47 = Text("slot_47.json.tmp");
            n = log.Lines.Count;
            files.ReadFailOn = "slot_47.json.tmp";
            Check(!store.CopySlot(47, 48, out var ids48) && ids48.Count == 0
                  && !Files(dir).Any(f => f.StartsWith("slot_48", StringComparison.Ordinal))
                  && Text("slot_47.json") == main47 && Text("slot_47.json.tmp") == tmp47,
                  "複製存檔、來源的 .tmp 讀不了：不複製、目的槽沒有檔、來源不動");
            Check(log.Lines.Skip(n).Any(l => l.StartsWith("[警告] 複製存檔：讀不了 slot_47.json.tmp", StringComparison.Ordinal)),
                  "複製存檔、來源的 .tmp 讀不了：寫警告");
            files.ReadFailOn = null;
            Check(store.CopySlot(47, 48, out _) && Names(store.Open(48, "r47").Items) == "A,B", "讀得到之後照常複製（含 .tmp 裡的 B）");
        }

        /// <summary>
        /// 封存區有這場遊戲的待辦、這次搬不回來（封存檔或它的 .tmp 讀不了、slot_N.json 寫不進去）：不綁定、封存檔不動，下次再試。
        /// 給空清單的話，第一次編輯就寫出同一個 runId 的 slot_N.json，封存區那份再也不會搬回來。
        /// </summary>
        static void ArchiveLocked(string dir, FolderFiles files, TodoStore store, ListLog log)
        {
            string P(string name) => Path.Combine(dir, name);
            string Text(string name) => File.ReadAllText(P(name), Encoding.UTF8);
            bool NoSlot(int slot) => !File.Exists(P($"slot_{slot}.json")) && !File.Exists(P($"slot_{slot}.json.tmp"));

            // 封存檔的 .tmp 讀不了：不搬、不綁定、封存檔與它的 .tmp 不動；讀得到之後照 .tmp 的內容搬回
            File.WriteAllText(P("archive/slot_49_r49.json"), "{\"slot\":49,\"runId\":\"r49\",\"items\":[{\"text\":\"A\"}]}", Encoding.UTF8);
            File.WriteAllText(P("archive/slot_49_r49.json.tmp"), "{\"slot\":49,\"runId\":\"r49\",\"items\":[{\"text\":\"A\"},{\"text\":\"B\"}]}", Encoding.UTF8);
            var arch49 = Text("archive/slot_49_r49.json");
            var archTmp49 = Text("archive/slot_49_r49.json.tmp");
            int n = log.Lines.Count;
            files.ReadFailOn = "archive/slot_49_r49.json.tmp";
            Check(store.Open(49, "r49") == null && Text("archive/slot_49_r49.json") == arch49 && Text("archive/slot_49_r49.json.tmp") == archTmp49 && NoSlot(49),
                  "封存檔的 .tmp 讀不了：不搬、不綁定、封存檔與 .tmp 不動");
            Check(log.Lines.Skip(n).Any(l => l.StartsWith("[警告] 第 49 槽這場遊戲的待辦從封存區（archive/slot_49_r49.json）搬不回來", StringComparison.Ordinal)),
                  "封存檔的 .tmp 讀不了：寫警告（哪一槽、在封存區、這次不顯示）");
            files.ReadFailOn = null;
            Check(Names(store.Open(49, "r49").Items) == "A,B" && !File.Exists(P("archive/slot_49_r49.json")) && !File.Exists(P("archive/slot_49_r49.json.tmp")),
                  "讀得到之後：照 .tmp 的內容搬回（A、B）");

            // 封存檔讀不了（被占著）：不綁定、封存檔不動、沒有產生 slot_N.json；讀得到之後搬回
            File.WriteAllText(P("archive/slot_50_r50.json"), "{\"slot\":50,\"runId\":\"r50\",\"items\":[{\"text\":\"封存的\"}]}", Encoding.UTF8);
            var arch50 = Text("archive/slot_50_r50.json");
            n = log.Lines.Count;
            files.ReadFailOn = "archive/slot_50_r50.json";
            Check(store.Open(50, "r50") == null && Text("archive/slot_50_r50.json") == arch50 && NoSlot(50),
                  "封存檔讀不了：不綁定、封存檔不動、沒有產生 slot_50.json");
            var lines = log.Lines.Skip(n).ToList();
            Check(lines.Any(l => l.StartsWith("[警告] 讀不了 archive/slot_50_r50.json（模擬讀不了），不搬", StringComparison.Ordinal))
                  && lines.Any(l => l.StartsWith("[警告] 第 50 槽這場遊戲的待辦從封存區（archive/slot_50_r50.json）搬不回來：封存區的檔留著沒動；這次不顯示待辦", StringComparison.Ordinal)),
                  "封存檔讀不了：寫警告（讀不了哪個檔、哪一槽、這次不顯示）");
            files.ReadFailOn = null;
            Check(Names(store.Open(50, "r50").Items) == "封存的" && !File.Exists(P("archive/slot_50_r50.json")), "讀得到之後：搬回原本的項目");

            // 搬回時 slot_N.json 寫不進去：不綁定、封存檔不動。.tmp 已經寫成，下次從 .tmp 復原出這場的待辦（封存區還留一份舊的副本）
            File.WriteAllText(P("archive/slot_51_r51.json"), "{\"slot\":51,\"runId\":\"r51\",\"items\":[{\"text\":\"封存的\"}]}", Encoding.UTF8);
            var arch51 = Text("archive/slot_51_r51.json");
            files.FailOn = "slot_51.json";
            Check(store.Open(51, "r51") == null && Text("archive/slot_51_r51.json") == arch51 && !File.Exists(P("slot_51.json")),
                  "搬回時 slot_51.json 寫不進去：不綁定、封存檔不動");
            files.FailOn = null;
            var r51 = store.Open(51, "r51");
            Check(r51 != null && Names(r51.Items) == "封存的" && File.Exists(P("slot_51.json")) && !File.Exists(P("slot_51.json.tmp")),
                  "寫得進去之後：從 .tmp 復原出這場的待辦，項目沒丟");
            Check(File.Exists(P("archive/slot_51_r51.json")), "寫得進去之後：封存區還留一份舊的副本（封存檔沒刪）");
            r51.Items.Add(Item(TodoItem.KindTodo, "新的"));
            Check(store.Save(r51) && Names(Store(dir, log).Open(51, "r51").Items) == "封存的,新的", "之後照常編輯、存檔");

            // 換場的完整路徑：run1 有待辦 → 換 run2（run1 封存）→ 換回 run1 時封存檔被鎖：不綁定；這時 run2 已經封存、slot_52.json 不在，
            // 下次打開 run1 再試一次搬回
            var a52 = store.Open(52, "r52a");
            a52.Items.Add(Item(TodoItem.KindTodo, "一"));
            store.Save(a52);
            var b52 = store.Open(52, "r52b");
            Check(b52 != null && File.Exists(P("archive/slot_52_r52a.json")), "換場：run1 封存");
            b52.Items.Add(Item(TodoItem.KindTodo, "二"));
            store.Save(b52);
            var arch52 = Text("archive/slot_52_r52a.json");
            files.ReadFailOn = "archive/slot_52_r52a.json";
            Check(store.Open(52, "r52a") == null && Text("archive/slot_52_r52a.json") == arch52, "換回 run1、封存檔被鎖：不綁定、封存檔不動");
            Check(File.Exists(P("archive/slot_52_r52b.json")) && NoSlot(52), "換回 run1、封存檔被鎖：run2 已經封存，slot_52.json 不在");
            files.ReadFailOn = null;
            Check(Names(store.Open(52, "r52a").Items) == "一" && !File.Exists(P("archive/slot_52_r52a.json")), "解鎖後再打開 run1：搬回原本的項目");
            Check(Names(store.Open(52, "r52b").Items) == "二", "再換回 run2：run2 的待辦也在");
        }

        /// <summary>
        /// 2.2.2 只讀審查後的修正：兩份都寫成、只有刪 .tmp 失敗時算寫成；搬檔後來源的 .tmp 也刪掉；
        /// Open 途中丟例外時不綁定；設定檔的 .tmp 讀不了時照常讀正式檔。
        /// </summary>
        static void ReviewFixes(string dir, FolderFiles files, TodoStore store, ListLog log)
        {
            string P(string name) => Path.Combine(dir, name);
            string Text(string name) => File.ReadAllText(P(name), Encoding.UTF8);

            // 寫檔：.tmp 與正式檔都寫成，最後刪 .tmp 丟例外：照樣算寫成（回傳 true），重開讀到新內容
            var f53 = store.Open(53, "r53");
            f53.Items.Add(Item(TodoItem.KindTodo, "原本"));
            store.Save(f53);
            f53.Items.Add(Item(TodoItem.KindTodo, "新"));
            int n = log.Lines.Count;
            files.DeleteFailOn = "slot_53.json.tmp";
            Check(store.Save(f53), "刪 .tmp 失敗：兩份都寫成，Save 照樣回傳 true");
            Check(log.Lines.Skip(n).Any(l => l.StartsWith("[警告] 刪除 slot_53.json.tmp 失敗", StringComparison.Ordinal))
                  && !log.Lines.Skip(n).Any(l => l.StartsWith("[錯誤] 寫入 slot_53.json 失敗", StringComparison.Ordinal)),
                  "刪 .tmp 失敗：只寫警告、不寫「寫入失敗」");
            files.DeleteFailOn = null;
            Check(Names(Store(dir, log).Open(53, "r53").Items) == "原本,新" && !File.Exists(P("slot_53.json.tmp")),
                  "刪 .tmp 失敗後重開：讀到新內容（留下的 .tmp 和正式檔一樣，寫回後刪掉）");

            // 搬檔：來源的 .tmp 讀得懂、寫回正式檔失敗（Kept）時封存，搬完來源與來源的 .tmp 都不在
            var f55 = store.Open(55, "r55a");
            f55.Items.Add(Item(TodoItem.KindTodo, "A"));
            store.Save(f55);
            f55.Items.Add(Item(TodoItem.KindTodo, "B"));
            files.FailOn = "slot_55.json";
            store.Save(f55); // 正式檔 A、.tmp 是 A、B
            var b55 = store.Open(55, "r55b"); // 寫回正式檔還是失敗（Kept），用 .tmp 的內容封存
            files.FailOn = null;
            Check(b55 != null && !File.Exists(P("slot_55.json")) && !File.Exists(P("slot_55.json.tmp")),
                  "來源的 .tmp 寫回失敗時封存：搬完 slot_55.json 與 slot_55.json.tmp 都不在");
            Check(Text("archive/slot_55_r55a.json").Contains("\"B\""), "來源的 .tmp 寫回失敗時封存：封存的是 .tmp 的內容（A、B）");
            Check(Names(store.Open(55, "r55a").Items) == "A,B", "換回那一場：搬回 A、B");

            // 搬檔：來源正式檔唯讀（寫回、刪除都失敗），.tmp 比它新（A、B）時封存：來源刪不掉，.tmp 也留著；
            // 還沒存新的一場就換回來時，從 .tmp 讀到 A、B（只刪 .tmp 的話只剩正式檔的 A）
            var f56 = store.Open(56, "r56a");
            f56.Items.Add(Item(TodoItem.KindTodo, "A"));
            store.Save(f56);
            f56.Items.Add(Item(TodoItem.KindTodo, "B"));
            files.FailOn = "slot_56.json";
            store.Save(f56); // 正式檔 A、.tmp 是 A、B
            files.DeleteFailOn = "slot_56.json";
            n = log.Lines.Count;
            var b56 = store.Open(56, "r56b");
            Check(b56 != null && Text("archive/slot_56_r56a.json").Contains("\"B\""), "來源刪不掉時封存：照樣封存 .tmp 的內容（A、B）、綁定新的一場");
            Check(File.Exists(P("slot_56.json")) && File.Exists(P("slot_56.json.tmp")) && Text("slot_56.json.tmp").Contains("\"B\""),
                  "來源刪不掉時封存：slot_56.json 與它的 .tmp（A、B）都留著");
            Check(log.Lines.Skip(n).Any(l => l.StartsWith("[警告] 搬到 archive/slot_56_r56a.json 之後刪不掉 slot_56.json（兩份都在，slot_56.json.tmp 也留著）", StringComparison.Ordinal)),
                  "來源刪不掉時封存：寫警告（.tmp 也留著）");
            files.FailOn = null;
            files.DeleteFailOn = null;
            Check(Names(store.Open(56, "r56a").Items) == "A,B" && !File.Exists(P("slot_56.json.tmp")), "還沒存新的一場就換回來：從 .tmp 讀到 A、B");

            // 搬檔：來源上次正常存完（沒有 .tmp）、刪不掉時，警告不寫「.tmp 也留著」（第三次 GPT 發布審查 #2）
            var f58 = store.Open(58, "r58a");
            f58.Items.Add(Item(TodoItem.KindTodo, "A"));
            store.Save(f58);
            Check(!File.Exists(P("slot_58.json.tmp")), "來源沒有 .tmp：前提");
            files.DeleteFailOn = "slot_58.json";
            n = log.Lines.Count;
            var b58 = store.Open(58, "r58b");
            files.DeleteFailOn = null;
            Check(b58 != null && Text("archive/slot_58_r58a.json").Contains("\"A\"") && File.Exists(P("slot_58.json")), "來源沒有 .tmp、刪不掉時封存：照樣封存、來源留著");
            Check(log.Lines.Skip(n).Any(l => l == "[警告] 搬到 archive/slot_58_r58a.json 之後刪不掉 slot_58.json（兩份都在）：模擬刪不掉")
                  && !log.Lines.Skip(n).Any(l => l.Contains("slot_58.json.tmp")),
                  "來源沒有 .tmp、刪不掉時封存：警告只寫「兩份都在」，不提 .tmp");

            // 查 .tmp 在不在本身丟例外：退回「有的話也留著」，搬檔照樣成功
            var f59 = store.Open(59, "r59a");
            f59.Items.Add(Item(TodoItem.KindTodo, "A"));
            store.Save(f59);
            files.DeleteFailOn = "slot_59.json";
            files.ExistsFailOn = "slot_59.json.tmp";
            n = log.Lines.Count;
            var b59 = store.Open(59, "r59b");
            files.DeleteFailOn = null;
            files.ExistsFailOn = null;
            Check(b59 != null && Text("archive/slot_59_r59a.json").Contains("\"A\""), "查不了 .tmp 在不在：搬檔照樣成功");
            Check(log.Lines.Skip(n).Any(l => l == "[警告] 搬到 archive/slot_59_r59a.json 之後刪不掉 slot_59.json（兩份都在，有 slot_59.json.tmp 的話也留著）：模擬刪不掉"),
                  "查不了 .tmp 在不在：警告寫「有的話也留著」");

            // 搬檔：來源只有 .tmp（第一次寫正式檔就失敗）時封存：刪來源回傳「本來就不在」，.tmp 照樣刪掉
            files.FailOn = "slot_57.json";
            var f57 = store.Open(57, "r57a");
            f57.Items.Add(Item(TodoItem.KindTodo, "A"));
            store.Save(f57); // 只有 slot_57.json.tmp
            var b57 = store.Open(57, "r57b");
            files.FailOn = null;
            Check(b57 != null && Text("archive/slot_57_r57a.json").Contains("\"A\""), "來源只有 .tmp 時封存：封存 .tmp 的內容");
            Check(!File.Exists(P("slot_57.json")) && !File.Exists(P("slot_57.json.tmp")), "來源只有 .tmp 時封存：slot_57.json 與它的 .tmp 都不在");

            // Open 途中丟例外（查封存區時）：不綁定、寫警告
            n = log.Lines.Count;
            files.ExistsFailOn = "archive/";
            Check(store.Open(54, "r54") == null, "Open 途中丟例外：不綁定（回傳 null）");
            files.ExistsFailOn = null;
            Check(log.Lines.Skip(n).Any(l => l.StartsWith("[警告] 第 54 槽這場遊戲的待辦從封存區（archive/slot_54_r54.json）搬不回來（模擬查不了）：封存區的檔留著沒動；這次不顯示待辦", StringComparison.Ordinal)),
                  "Open 途中丟例外：寫警告（哪一槽、原因、這次不顯示）");
            var r54 = store.Open(54, "r54");
            Check(r54 != null && r54.Items.Count == 0, "之後沒有例外：照常給空的一份");

            // 設定檔：.tmp 讀不了時照常讀正式檔、寫警告、.tmp 不動；下次啟動時讀得到就用 .tmp 復原
            // （同一次執行裡解鎖後第一次存設定，.tmp 那一次的改動會丟，見 LoadSettings 的註解）
            File.WriteAllText(P("settings.json"), "{\"fontScale\":110}", Encoding.UTF8);
            File.WriteAllText(P("settings.json.tmp"), "{\"fontScale\":130}", Encoding.UTF8);
            n = log.Lines.Count;
            files.ReadFailOn = "settings.json.tmp";
            Check(store.LoadSettings().FontScale == 110 && Text("settings.json.tmp") == "{\"fontScale\":130}",
                  "設定檔的 .tmp 讀不了：照常讀正式檔、.tmp 不動");
            Check(log.Lines.Skip(n).Count(l => l.Contains("settings.json.tmp")) == 1
                  && log.Lines.Skip(n).Any(l => l.StartsWith("[警告] 讀不了 settings.json.tmp（模擬讀不了），照常讀 settings.json", StringComparison.Ordinal)),
                  "設定檔的 .tmp 讀不了：寫一行警告");
            files.ReadFailOn = null;
            Check(store.LoadSettings().FontScale == 130 && !File.Exists(P("settings.json.tmp")), "設定檔的 .tmp 讀得到之後（下次啟動）：用它復原");
        }

        /// <summary>
        /// Demo（MelonLoader 版，System.Text.Json）寫的檔：玩家搬過來要讀得懂，用這版存回去不丟欄位。
        /// 日期是 System.Text.Json 的格式（帶時區）；不認得的欄位裡像日期的字串要原樣保留（不能被讀成日期再換格式寫回去）。
        /// </summary>
        static void DemoFormat(string dir)
        {
            var log = new ListLog();
            var store = Store(dir, log);
            Directory.CreateDirectory(dir);
            const string demo = """
                {
                  "version": 2,
                  "slot": 9,
                  "runId": "91c3eaa3-c879-4ae6-836d-0d5078fa1219",
                  "lastResetDay": 43,
                  "items": [
                    {
                      "id": "4f1c0d6a2b8e4c3d9a7b6e5f4d3c2b1a",
                      "kind": "section",
                      "text": "每天",
                      "done": false,
                      "created": "2026-10-04T21:15:30.1234567+08:00"
                    },
                    {
                      "id": "a1",
                      "kind": "daily",
                      "text": "澆水\n兩次",
                      "done": true,
                      "created": "2026-10-05T08:00:00+08:00",
                      "dueAt": "2026-10-06T00:00:00.000Z",
                      "meta": { "color": "red", "tags": [1, 2] }
                    },
                    {
                      "id": "w1",
                      "kind": "weekly",
                      "text": "週六開獎",
                      "done": false,
                      "created": "2026-10-06T09:30:00+08:00",
                      "weekday": 6
                    }
                  ],
                  "future": "2026-12-31T23:59:59.000Z"
                }
                """;
            File.WriteAllText(Path.Combine(dir, "slot_9.json"), demo, new UTF8Encoding(false));
            var d = store.Open(9, "91c3eaa3-c879-4ae6-836d-0d5078fa1219");
            Check(d.Items.Count == 3 && d.LastResetDay == 43 && d.Items[0].IsSection && d.Items[1].IsDaily && d.Items[1].Done
                  && d.Items[1].Text == "澆水\n兩次" && d.Items[2].Kind == "weekly" && !d.Items[2].HasCheck, "Demo 格式的檔讀得懂");
            var created = new DateTimeOffset(2026, 10, 4, 21, 15, 30, TimeSpan.FromHours(8)).AddTicks(1234567);
            Check(new DateTimeOffset(d.Items[0].Created) == created, "Demo 的 created 讀成同一個時間");
            // version 2 搬成 3：勾著的每日待辦補上 doneDay＝lastResetDay，其他項目不記
            Check(d.Version == 3 && d.Items[1].DoneDay == 43 && d.Items[0].DoneDay == null && d.Items[2].DoneDay == null,
                  "Demo 的檔搬成 version 3：勾著的每日待辦 doneDay＝lastResetDay");

            d.Items[2].Done = true;
            store.Save(d);
            var json = File.ReadAllText(Path.Combine(dir, "slot_9.json"), Encoding.UTF8);
            Check(json.Contains("\"version\": 3") && json.Contains("\"doneDay\": 43")
                  && json.IndexOf("\"doneDay\"", StringComparison.Ordinal) == json.LastIndexOf("\"doneDay\"", StringComparison.Ordinal),
                  "doneDay 有值才寫進檔案、null 的不寫");
            Check(Store(dir, log).Open(9, "91c3eaa3-c879-4ae6-836d-0d5078fa1219").Items[1].DoneDay == 43, "doneDay 存了再讀回來相同");

            // 舊檔沒看過天數（lastResetDay 是 null）：維持 null，第一次對照天數時補成那天、維持勾著
            File.WriteAllText(Path.Combine(dir, "slot_21.json"),
                "{\"version\":2,\"slot\":21,\"runId\":\"r21\",\"items\":[{\"kind\":\"daily\",\"text\":\"澆水\",\"done\":true}]}", Encoding.UTF8);
            var f21 = store.Open(21, "r21");
            Check(f21.Version == 3 && f21.Items[0].Done && f21.Items[0].DoneDay == null, "舊檔沒有 lastResetDay：doneDay 維持 null");
            Check(TodoList.ApplyLoadedDay(f21, 45, out _, out _) && f21.Items[0].Done && f21.Items[0].DoneDay == 45, "舊檔沒有 lastResetDay：第一次對照時補成那天");
            // 舊檔記 43、讀到第 45 天：取消勾選（和舊規則換日重置的結果一樣）
            File.WriteAllText(Path.Combine(dir, "slot_22.json"),
                "{\"version\":2,\"slot\":22,\"runId\":\"r22\",\"lastResetDay\":43,\"items\":[{\"kind\":\"daily\",\"text\":\"澆水\",\"done\":true}]}", Encoding.UTF8);
            var f22 = store.Open(22, "r22");
            Check(TodoList.ApplyLoadedDay(f22, 45, out int c22, out _) && c22 == 1 && !f22.Items[0].Done, "舊檔記 43、讀到第 45 天：取消勾選");
            // version 3 的檔裡勾著、沒有 doneDay（勾的時候還不確定是第幾天）：不搬成 lastResetDay
            File.WriteAllText(Path.Combine(dir, "slot_23.json"),
                "{\"version\":3,\"slot\":23,\"runId\":\"r23\",\"lastResetDay\":43,\"items\":[{\"kind\":\"daily\",\"text\":\"澆水\",\"done\":true}]}", Encoding.UTF8);
            var f23 = store.Open(23, "r23");
            Check(f23.Items[0].Done && f23.Items[0].DoneDay == null, "version 3 的檔不再搬：沒有 doneDay 的勾選留給讀檔規則補");
            // 沒有 version 欄位（手寫或手改的檔）：當成舊檔搬，不能因為屬性的預設值被當成 version 3
            const string noVersion = "{\"slot\":SLOT,\"runId\":\"rSLOT\",\"lastResetDay\":43,\"items\":[{\"kind\":\"daily\",\"text\":\"澆水\",\"done\":true}]}";
            File.WriteAllText(Path.Combine(dir, "slot_24.json"), noVersion.Replace("SLOT", "24"), Encoding.UTF8);
            var f24 = store.Open(24, "r24");
            Check(f24.Version == 3 && f24.Items[0].Done && f24.Items[0].DoneDay == 43, "沒有 version 的檔當成舊檔搬：doneDay＝lastResetDay");
            Check(TodoList.ApplyDay(f24, null, 45, false, out _, out int c24, out _) && c24 == 1 && !f24.Items[0].Done,
                  "沒有 version 的檔讀到第 45 天：取消勾選");
            File.WriteAllText(Path.Combine(dir, "slot_25.json"), noVersion.Replace("SLOT", "25"), Encoding.UTF8);
            var f25 = store.Open(25, "r25");
            TodoList.ApplyDay(f25, null, 43, false, out _, out int c25, out _);
            Check(c25 == 0 && f25.Items[0].Done && f25.Items[0].DoneDay == 43, "沒有 version 的檔讀到第 43 天：維持勾著");
            Check(new SlotData().Version == SlotData.CurrentVersion, "程式裡新開的一份是目前的版本");
            Check(json.Contains("\"dueAt\": \"2026-10-06T00:00:00.000Z\"") && json.Contains("\"future\": \"2026-12-31T23:59:59.000Z\""),
                  "不認得的欄位裡像日期的字串原樣保留");
            Check(json.Contains("\"color\": \"red\"") && json.Contains("\"weekday\": 6") && json.Contains("\"kind\": \"weekly\""),
                  "不認得的欄位（含巢狀）與種類存回去沒有掉");
            Check(json.Contains("每天") && json.Contains("週六開獎") && !json.Contains("\\u"), "中文沒有被跳脫");
            var back = Store(dir, log).Open(9, "91c3eaa3-c879-4ae6-836d-0d5078fa1219");
            Check(back.Items.Count == 3 && back.Items[2].Done && new DateTimeOffset(back.Items[0].Created) == created
                  && back.Items[1].Extra != null && back.Items[1].Extra.ContainsKey("meta") && back.Extra != null && back.Extra.ContainsKey("future"),
                  "存回去再讀：日期與多的欄位都還在");
            Check(!json.Contains("hasCheck") && !json.Contains("isDaily") && !json.Contains("styleId"), "算出來的屬性不寫進檔案");

            // 設定檔（Demo 的格式，含這版不認得的欄位）
            File.WriteAllText(Path.Combine(dir, "settings.json"),
                "{\"version\":1,\"panelX\":120.5,\"panelY\":-300,\"fontScale\":120,\"collapsedSections\":[\"abc\"],\"style\":\"crate\",\"newThing\":{\"x\":1}}",
                Encoding.UTF8);
            var st = store.LoadSettings();
            Check(st.PanelX == 120.5f && st.PanelY == -300f && st.FontScale == 120 && st.StyleId == Settings.StyleCrate
                  && st.CollapsedSections.SequenceEqual(new[] { "abc" }), "Demo 格式的設定檔讀得懂");
            store.SaveSettings(st);
            var sj = File.ReadAllText(Path.Combine(dir, "settings.json"), Encoding.UTF8);
            Check(sj.Contains("\"newThing\"") && !sj.Contains("fontK") && !sj.Contains("followGame\""), "設定檔不認得的欄位存回去沒有掉、算出來的屬性不寫");
            Check(store.LoadSettings().CollapsedSections.SequenceEqual(new[] { "abc" }), "設定檔的清單讀回來沒有重複");
            if (_fail > 0) foreach (var l in log.Lines) Console.WriteLine(l);
        }

        /// <summary>刪存檔（DeleteSlot）：只刪那一槽的待辦檔（連沒刪掉的 .tmp），別的槽、封存區不動。</summary>
        static void DeleteSlot(string dir)
        {
            var store = Store(dir, new ListLog());
            foreach (var (slot, run) in new[] { (1, "r1"), (2, "r2"), (12, "r12") })
            {
                var d = store.Open(slot, run);
                d.Items.Add(Item(TodoItem.KindTodo, $"槽 {slot}"));
                store.Save(d);
            }
            var old = store.Open(1, "r1-old"); // 第 1 槽的舊遊戲封存起來
            old.Items.Add(Item(TodoItem.KindTodo, "新遊戲"));
            store.Save(old);
            store.Open(1, "r1"); // 換回來：r1-old 那份封存
            File.WriteAllText(Path.Combine(dir, "slot_1.json.tmp"), "{", Encoding.UTF8);
            var before = Files(dir);
            Check(store.DeleteSlot(1), "刪存檔：第 1 槽的待辦檔刪掉");
            Check(Files(dir).SequenceEqual(before.Where(f => f != "slot_1.json" && f != "slot_1.json.tmp")), "刪存檔：只刪第 1 槽（連 .tmp），第 12 槽、封存區不動");
            Check(Files(dir).Contains("archive/slot_1_r1-old.json") && Files(dir).Contains("slot_12.json"), "刪存檔：同一槽封存的、號碼開頭一樣的槽都還在");
            Check(!store.DeleteSlot(1), "刪存檔：再刪一次不做事");
        }

        /// <summary>複製存檔（CopySlot）：待辦跟著複製到新槽號；新槽號已經有檔就不蓋。</summary>
        static void Duplicate(string dir)
        {
            var log = new ListLog();
            var store = Store(dir, log);
            var d = store.Open(5, "r5");
            d.Items.Add(Item(TodoItem.KindTodo, "原本的"));
            d.Items.Add(new TodoItem { Kind = TodoItem.KindDaily, Text = "每日", Done = true, DoneDay = 12 });
            d.LastResetDay = 12;
            store.Save(d);
            Check(store.CopySlot(5, 8, out _), "複製存檔：複製成功");
            var copy = Store(dir, log).Open(8, "r5");
            Check(Names(copy.Items) == "原本的,每日" && copy.Slot == 8 && copy.LastResetDay == 12 && copy.Items[0].Id == d.Items[0].Id
                  && File.ReadAllText(Path.Combine(dir, "slot_8.json"), Encoding.UTF8).Contains("\"slot\": 8"), "複製存檔：內容相同、槽號是新的");
            Check(copy.Items[1].Done && copy.Items[1].DoneDay == 12, "複製存檔：每日待辦勾在第幾天跟著複製");
            Check(Names(Store(dir, log).Open(5, "r5").Items) == "原本的,每日", "複製存檔：原本那一槽不動");
            // 兩份各自獨立
            copy.Items.Add(Item(TodoItem.KindNote, "只在複製的"));
            store.Save(copy);
            Check(Names(Store(dir, log).Open(5, "r5").Items) == "原本的,每日", "複製存檔：改複製的那份不影響原本的");
            // 新槽號已經有檔：不蓋
            var before = File.ReadAllText(Path.Combine(dir, "slot_8.json"), Encoding.UTF8);
            Check(!store.CopySlot(5, 8, out _) && File.ReadAllText(Path.Combine(dir, "slot_8.json"), Encoding.UTF8) == before
                  && log.Lines.Any(l => l.StartsWith("[警告] 複製存檔：第 8 槽已經有待辦檔", StringComparison.Ordinal)), "複製存檔：新槽號已經有檔時不蓋");
            // 原本那一槽沒有待辦檔：什麼都不做
            Check(!store.CopySlot(6, 9, out _) && !File.Exists(Path.Combine(dir, "slot_9.json")), "複製存檔：原本那一槽沒有待辦檔時不做事");
            // 原本那一槽只剩寫到一半的 .tmp：照樣用 .tmp 復原再複製
            File.WriteAllText(Path.Combine(dir, "slot_10.json.tmp"), "{\"slot\":10,\"runId\":\"r10\",\"items\":[{\"text\":\"暫存\"}]}", Encoding.UTF8);
            Check(store.CopySlot(10, 11, out _) && Names(Store(dir, log).Open(11, "r10").Items) == "暫存", "複製存檔：來源用 .tmp 復原");
            Check(!Files(dir).Any(f => f.EndsWith(".tmp", StringComparison.Ordinal)), "複製存檔：沒有留下暫存檔");
            // 來源是 version 2 的檔（還沒用這版存過）：複製出來的是搬好的新格式，勾著的每日待辦 doneDay＝來源的 lastResetDay
            File.WriteAllText(Path.Combine(dir, "slot_30.json"),
                "{\"version\":2,\"slot\":30,\"runId\":\"r30\",\"lastResetDay\":20,\"items\":[{\"kind\":\"daily\",\"text\":\"澆水\",\"done\":true}]}", Encoding.UTF8);
            var j31 = store.CopySlot(30, 31, out _) ? File.ReadAllText(Path.Combine(dir, "slot_31.json"), Encoding.UTF8) : "";
            Check(j31.Contains("\"version\": 3") && j31.Contains("\"doneDay\": 20") && j31.Contains("\"slot\": 31"),
                  "複製 version 2 的檔：複製出來是 version 3、勾著的每日待辦 doneDay＝lastResetDay");

            // 分區換新的 id，摺疊狀態（全域設定、只用 id 查）跟著複製一份：之後一邊摺起、展開或刪掉分區，另一邊不跟著變
            var s50 = store.Open(50, "r50");
            var secA = new TodoItem { Kind = TodoItem.KindSection, Text = "甲區" };
            var secB = new TodoItem { Kind = TodoItem.KindSection, Text = "乙區" };
            s50.Items.Add(secA);
            s50.Items.Add(Item(TodoItem.KindTodo, "甲的待辦"));
            s50.Items.Add(secB);
            store.Save(s50);
            var settings = new Settings();
            settings.CollapsedSections.Add(secA.Id); // 甲區摺著、乙區展開
            Check(store.CopySlot(50, 51, out var ids) && ids.Count == 2, "複製存檔：兩個分區都換了 id");
            var c51 = Store(dir, log).Open(51, "r50");
            Check(Names(c51.Items) == "甲區,甲的待辦,乙區" && c51.Items[0].Id != secA.Id && c51.Items[2].Id != secB.Id && c51.Items[0].Id != c51.Items[2].Id
                  && c51.Items[1].Id == s50.Items[1].Id, "複製存檔：兩槽的分區 id 不同，其他項目的 id 照抄");
            Check(ids[0] == (secA.Id, c51.Items[0].Id) && ids[1] == (secB.Id, c51.Items[2].Id), "複製存檔：回傳舊 id → 新 id");
            Check(Store(dir, log).Open(50, "r50").Items[0].Id == secA.Id, "複製存檔：原本那一槽的分區 id 不動");
            Check(settings.CopyCollapsed(ids) && settings.CollapsedSections.Contains(secA.Id) && settings.CollapsedSections.Contains(c51.Items[0].Id)
                  && !settings.CollapsedSections.Contains(c51.Items[2].Id), "複製存檔：原本摺著的分區在新槽也摺著，展開的照樣展開");
            Check(!settings.CopyCollapsed(ids), "複製存檔：摺疊狀態已經複製過，不重複加、不用再寫設定");
            // 懸浮單摺起或展開分區就是把 id 加進或拿掉（TodoPanel.SetCollapsed）
            settings.CollapsedSections.Remove(c51.Items[0].Id);
            settings.CollapsedSections.Add(c51.Items[2].Id);
            Check(settings.CollapsedSections.Contains(secA.Id) && !settings.CollapsedSections.Contains(secB.Id),
                  "複製後在新槽展開甲區、摺起乙區：原本那一槽的甲區照樣摺著、乙區照樣展開");
            Check(!settings.CopyCollapsed(new List<(string, string)>()) && !settings.CopyCollapsed(null), "沒有分區：不用寫設定");
            Check(!store.CopySlot(50, 51, out var none) && none.Count == 0, "複製失敗（新槽號已經有檔）：沒有要換的 id");
            if (_fail > 0) foreach (var l in log.Lines) Console.WriteLine(l);
        }

        /// <summary>存檔點（SaveGate）：「跟著遊戲存檔」時改動等遊戲存檔才寫，讀檔就丟掉；切回「馬上存」時補寫。</summary>
        static void FollowGame(string dir)
        {
            var log = new ListLog();
            var files = new FolderFiles(dir);
            var store = new TodoStore(files, log);
            bool following = false;
            var gate = new SaveGate(store, () => following);
            string Saved() => File.Exists(Path.Combine(dir, "slot_1.json")) ? Names(Store(dir, log).Open(1, "r").Items) : "（沒有檔案）";

            // 馬上存：改了就寫
            var d = store.Open(1, "r");
            d.Items.Add(Item(TodoItem.KindTodo, "a"));
            gate.Changed(d);
            Check(Saved() == "a" && !gate.Dirty, "馬上存：改了就寫");

            // 跟著遊戲存檔：改了只記下，檔案不動
            following = true;
            d.Items.Add(Item(TodoItem.KindTodo, "b"));
            gate.Changed(d);
            Check(Saved() == "a" && gate.Dirty, "跟著遊戲存檔：改了先不寫");
            // 遊戲存檔：寫進去
            // 遊戲存檔時寫失敗：留著「有改動」，下次遊戲存檔再寫
            files.FailOn = "slot_1.json.tmp";
            Check(gate.GameSaved(d, true) == GateSave.Nothing && gate.Dirty && Saved() == "a", "遊戲存檔時寫失敗：留著改動");
            files.FailOn = null;
            // 遊戲這次存檔沒寫成（1.0.1.6 起的 LastSaveWritten）：不寫、留著改動，下一次寫成的存檔才寫
            Check(gate.GameSaved(d, false) == GateSave.Held && gate.Dirty && Saved() == "a", "遊戲存檔沒寫成：不寫、留著改動");
            Check(gate.GameSaved(d, false) == GateSave.Held && gate.Dirty && Saved() == "a", "遊戲存檔又沒寫成：照樣留著");
            Check(gate.GameSaved(d, true) == GateSave.Wrote && Saved() == "a,b" && !gate.Dirty, "遊戲存檔時寫入");
            Check(gate.GameSaved(d, true) == GateSave.Nothing, "沒有改動時遊戲存檔不必再寫");
            Check(gate.GameSaved(d, false) == GateSave.Nothing, "沒有改動時遊戲存檔沒寫成：沒有東西留著，不警告");

            // 白天又改了，然後讀檔：丟掉，重新打開是上次遊戲存檔時的樣子
            d.Items.RemoveAt(0);
            d.Items.Add(Item(TodoItem.KindNote, "c"));
            gate.Changed(d);
            Check(gate.Discard() && !gate.Dirty, "讀檔時丟掉還沒寫的改動");
            d = store.Open(1, "r");
            Check(Names(d.Items) == "a,b", "重新打開是上次遊戲存檔時的樣子");

            // 有改動時切回馬上存：補寫
            d.Items.Add(Item(TodoItem.KindTodo, "e"));
            gate.Changed(d);
            Check(!gate.SettingsChanged(d) && Saved() == "a,b", "還是跟著遊戲存檔時，設定改了不寫");
            following = false;
            files.FailOn = "slot_1.json.tmp";
            Check(!gate.SettingsChanged(d) && gate.Dirty, "切回馬上存時補寫失敗：留著改動");
            files.FailOn = null;
            Check(gate.SettingsChanged(d) && Saved() == "a,b,e" && !gate.Dirty, "切回馬上存時補寫還沒存的改動");

            // 馬上存不受遊戲存檔有沒有寫成影響：改了就寫，遊戲存檔沒寫成時什麼都不做
            d.Items.Add(Item(TodoItem.KindTodo, "f"));
            gate.Changed(d);
            Check(Saved() == "a,b,e,f" && !gate.Dirty && gate.GameSaved(d, false) == GateSave.Nothing, "馬上存：遊戲存檔沒寫成也照樣改了就寫");
        }

        /// <summary>
        /// 編輯中擋住遊戲的自動存檔（AutosaveBlock）：該不該擋的組法（Want、Editing）、狀態變了才叫遊戲、叫失敗後之後還會再試解除（隔 1 秒）、
        /// 擋著時離開店鋪就解除、這版遊戲沒有 API 時停用。TodoMod 每幀用 Want 組出 want 交給 Next、叫完把結果交給 Done，這裡照那個順序跑。
        /// </summary>
        static void AutosaveBlockCheck()
        {
            // ── 該不該擋（Want）：五個條件都成立才擋，缺任何一個都不擋 ──
            int asked = 0;
            Func<bool> Focused(bool v) => () => { asked++; return v; };
            Check(AutosaveBlock.Want(true, true, true, true, Focused(true)), "該不該擋：在店鋪、懸浮單活著、跟著遊戲存檔、攔得到存檔、有焦點：擋");
            Check(!AutosaveBlock.Want(false, true, true, true, Focused(true)), "該不該擋：不在店鋪：不擋");
            Check(!AutosaveBlock.Want(true, false, true, true, Focused(true)), "該不該擋：懸浮單沒了：不擋");
            Check(!AutosaveBlock.Want(true, true, false, true, Focused(true)), "該不該擋：馬上存：不擋");
            Check(!AutosaveBlock.Want(true, true, true, false, Focused(true)), "該不該擋：攔不到遊戲存檔（跟著遊戲存檔沒生效）：不擋");
            Check(!AutosaveBlock.Want(true, true, true, true, Focused(false)), "該不該擋：沒有輸入框有焦點：不擋");
            asked = 0;
            AutosaveBlock.Want(false, true, true, true, Focused(true));
            AutosaveBlock.Want(true, true, false, true, Focused(true));
            Check(asked == 0, "該不該擋：前面的條件不成立時不問有沒有焦點（不讀 Unity）");

            // ── 編輯中（Editing）：打字、拖動排列、按住 ↻ 留著的空白列（2.2.3 GPT 發布審查 G2、G3）──
            // 拖動中直接搬資料、放開才算改動；按住 ↻ 時空白的新列先留著、放開才決定：這段時間自動存檔會寫進半途的狀態
            Check(AutosaveBlock.Editing(true, true, false, false), "編輯中：有輸入框有焦點");
            Check(AutosaveBlock.Editing(false, true, true, false), "編輯中：拖動排列中（放開才算改動）");
            Check(AutosaveBlock.Editing(false, true, false, true), "編輯中：按住 ↻ 留著的空白列（放開才決定留不留）");
            Check(!AutosaveBlock.Editing(false, true, false, false), "編輯中：都沒有就不算");
            Check(!AutosaveBlock.Editing(false, false, true, true), "編輯中：懸浮單藏著時，留著的拖動、空白列不算（藏著時清不掉，算進來會一直擋）");
            Check(AutosaveBlock.Want(true, true, true, true, () => AutosaveBlock.Editing(false, true, true, false)),
                  "該不該擋：跟著遊戲存檔、拖動排列中：擋");
            Check(!AutosaveBlock.Want(true, true, false, true, () => AutosaveBlock.Editing(false, true, true, true)),
                  "該不該擋：馬上存時拖動排列、留著空白列都不擋（不會寫進待辦檔）");

            // ── 叫遊戲失敗的例外：沒有這個 API 的才停用 ──
            Check(AutosaveBlock.MissingApi(new MissingMethodException()) && AutosaveBlock.MissingApi(new MissingFieldException())
                  && AutosaveBlock.MissingApi(new MissingMemberException()) && AutosaveBlock.MissingApi(new TypeLoadException()),
                  "沒有 API 的例外：MissingMethod、MissingField、MissingMember、TypeLoad");
            Check(!AutosaveBlock.MissingApi(new InvalidOperationException()) && !AutosaveBlock.MissingApi(new NullReferenceException())
                  && !AutosaveBlock.MissingApi(null),
                  "其他例外（API 本身出錯）不算沒有 API");

            var b = new AutosaveBlock();
            var calls = new List<AutosaveCall>();
            // 一幀：want＝該不該擋、now＝時間、ok＝這次叫遊戲會不會成功、missing＝失敗的話是不是「這版沒有這個 API」
            void Frame(bool want, float now, bool ok = true, bool missing = false)
            {
                var c = b.Next(want, now);
                if (c == AutosaveCall.None) return;
                calls.Add(c);
                b.Done(c, ok, now, !ok && missing);
            }

            Frame(false, 0f); Frame(false, 0.1f);
            Check(calls.Count == 0 && !b.MaybeBlocked, "沒打字：不叫遊戲");
            Frame(true, 1f); Frame(true, 1.1f); Frame(true, 1.2f);
            Check(calls.SequenceEqual(new[] { AutosaveCall.Block }) && b.Blocked && b.MaybeBlocked, "開始打字：只擋一次，之後幾幀不再叫");
            Frame(false, 2f); Frame(false, 2.1f);
            Check(calls.SequenceEqual(new[] { AutosaveCall.Block, AutosaveCall.Unblock }) && !b.Blocked && !b.MaybeBlocked, "結束打字：解除一次");

            // 解除失敗：之後還會再試，但隔 1 秒，不每幀叫
            calls.Clear();
            Frame(true, 10f);
            Frame(false, 11f, ok: false);
            Check(calls.SequenceEqual(new[] { AutosaveCall.Block, AutosaveCall.Unblock }) && b.MaybeBlocked && !b.Blocked, "解除失敗：還當成可能擋著");
            Frame(false, 11.5f);
            Check(calls.Count == 2, "解除失敗後 1 秒內不再叫");
            Frame(false, 12f);
            Check(calls.Count == 3 && calls[2] == AutosaveCall.Unblock && !b.MaybeBlocked, "解除失敗後 1 秒再試解除，成功就不再叫");
            Frame(false, 13f);
            Check(calls.Count == 3, "解除成功後不再叫");

            // 擋住失敗：當成可能擋著（不擋時照樣叫解除），要擋的話 1 秒後再試擋
            calls.Clear();
            Frame(true, 20f, ok: false);
            Check(calls.SequenceEqual(new[] { AutosaveCall.Block }) && !b.Blocked && b.MaybeBlocked, "擋住失敗：不算擋著，但當成可能擋著");
            Frame(true, 20.5f);
            Check(calls.Count == 1, "擋住失敗後 1 秒內不再叫");
            Frame(true, 21f);
            Check(calls.Count == 2 && calls[1] == AutosaveCall.Block && b.Blocked, "擋住失敗後 1 秒再試擋");
            calls.Clear();
            b = new AutosaveBlock();
            Frame(true, 30f, ok: false);
            Frame(false, 31f);
            Check(calls.SequenceEqual(new[] { AutosaveCall.Block, AutosaveCall.Unblock }) && !b.MaybeBlocked, "擋住失敗後不打字了：寧可多叫一次解除");

            // 擋著時離開店鋪：TodoMod 每幀照樣用 Want 組 want，回主選單時 inStore 是 false（其他條件都還成立），解除
            calls.Clear();
            b = new AutosaveBlock();
            Frame(AutosaveBlock.Want(true, true, true, true, () => true), 40f);
            Frame(AutosaveBlock.Want(false, true, true, true, () => true), 40.02f); // 回主選單（_inStore false），輸入框的焦點還沒清
            Check(calls.SequenceEqual(new[] { AutosaveCall.Block, AutosaveCall.Unblock }) && !b.MaybeBlocked, "擋著時離開店鋪：解除");
            // 擋著時切成馬上存：同樣解除
            calls.Clear();
            b = new AutosaveBlock();
            Frame(AutosaveBlock.Want(true, true, true, true, () => true), 41f);
            Frame(AutosaveBlock.Want(true, true, false, true, () => true), 41.02f);
            Check(calls.SequenceEqual(new[] { AutosaveCall.Block, AutosaveCall.Unblock }) && !b.MaybeBlocked, "擋著時切成馬上存：解除");

            // 判斷是 1.0.1.6、這版遊戲卻沒有擋的 API：停用，不記可能擋著，之後一律不叫（不每秒丟例外、OnDisable 也不叫解除）
            calls.Clear();
            b = new AutosaveBlock();
            Frame(true, 50f, ok: false, missing: true);
            Check(calls.SequenceEqual(new[] { AutosaveCall.Block }) && b.Disabled && !b.Blocked && !b.MaybeBlocked, "沒有擋的 API：停用、不記可能擋著");
            Frame(true, 52f); Frame(false, 53f); Frame(true, 60f);
            Check(calls.Count == 1, "沒有擋的 API：之後要擋、不擋都不再叫遊戲");
            Check(b.Next(true, 100f) == AutosaveCall.None && b.Next(false, 100f) == AutosaveCall.None, "停用後 Next 一律 None");

            // 擋成了、解除的 API 卻沒有：一樣停用（解除不了，不再每秒試）
            calls.Clear();
            b = new AutosaveBlock();
            Frame(true, 70f);
            Frame(false, 71f, ok: false, missing: true);
            Check(calls.SequenceEqual(new[] { AutosaveCall.Block, AutosaveCall.Unblock }) && b.Disabled && !b.Blocked && !b.MaybeBlocked, "沒有解除的 API：停用");
            Frame(false, 73f);
            Check(calls.Count == 2, "沒有解除的 API：之後不再叫");

            // 其他例外照舊再試（不停用）
            calls.Clear();
            b = new AutosaveBlock();
            Frame(true, 80f, ok: false, missing: false);
            Check(!b.Disabled && b.MaybeBlocked, "其他例外：不停用，照舊當成可能擋著");
        }

        /// <summary>設定頁的設定存了再讀回來；預設值。</summary>
        static void SettingsPage(string dir)
        {
            var store = Store(dir, new ListLog());
            var s = store.LoadSettings();
            Check(s.FontScale == 100 && s.FontK == 1f && !s.ShiftEnterNewline && !s.FollowGame && !s.Collapsed && s.PanelW == null && !s.AutoNext, "設定的預設值");
            s.AutoNext = true;
            Check(!s.AutoNextActive, "換行選 Enter 時，Enter 後自動新增沒有作用");
            s.FontScale = 130;
            s.Newline = Settings.NewlineShiftEnter;
            s.SaveMode = Settings.SaveFollowGame;
            s.Collapsed = true;
            s.PanelW = 500;
            s.PanelH = 640;
            store.SaveSettings(s);
            var s2 = store.LoadSettings();
            Check(s2.FontScale == 130 && Math.Abs(s2.FontK - 1.3f) < 1e-4 && s2.ShiftEnterNewline && s2.FollowGame && s2.Collapsed && s2.PanelW == 500 && s2.PanelH == 640
                  && s2.AutoNext && s2.AutoNextActive, "設定頁的設定讀回來相同");
            s2.FontScale = 999;
            Check(s2.FontK == 1.5f, "字型大小超出範圍時夾在 150%");
            s2.FontScale = 10; // 第三輪測試時存過的值
            Check(s2.FontK == 0.5f, "字型大小太小時夾在 50%");

            // 第五輪：不透明度、鎖定位置、快捷鍵
            var s3 = Store(Path.Combine(dir, "new"), new ListLog()).LoadSettings();
            Check(s3.Opacity == 100 && s3.OpacityK == 1f && !s3.Locked && s3.Hotkey == "" && s3.ShowProgress, "不透明度 100%、不鎖定、沒有快捷鍵、標題列顯示進度是預設值");
            s3.Opacity = 40;
            s3.Locked = true;
            s3.Hotkey = "Ctrl+B";
            s3.ShowProgress = false;
            store.SaveSettings(s3);
            var s4 = store.LoadSettings();
            Check(s4.Opacity == 40 && Math.Abs(s4.OpacityK - 0.4f) < 1e-4 && s4.Locked && s4.Hotkey == "Ctrl+B" && !s4.ShowProgress, "不透明度、鎖定、快捷鍵、進度開關讀回來相同");
            s4.Opacity = 0;
            Check(s4.OpacityK == 0.2f, "不透明度太低時夾在 20%（不會淡到看不見）");
            s4.Opacity = 300;
            Check(s4.OpacityK == 1f, "不透明度超過時夾在 100%");
            File.WriteAllText(Path.Combine(dir, "settings.json"), "{\"fontScale\":120}", Encoding.UTF8);
            var old = store.LoadSettings();
            Check(old.FontScale == 120 && old.Opacity == 100 && !old.Locked && old.Hotkey == "" && old.ShowProgress, "舊版的設定檔（沒有新欄位）用預設值，標題列照樣顯示進度");
            Check(old.StyleId == Settings.StyleClassic, "舊版的設定檔（沒有樣式）是經典");

            // 第八輪：樣式
            Check(Settings.Styles.Length == 6 && Settings.Styles[0] == Settings.StyleClassic && Settings.Styles.Distinct().Count() == 6, "六種樣式、經典排第一、代號不重複");
            old.Style = Settings.StyleReputation;
            store.SaveSettings(old);
            Check(store.LoadSettings().StyleId == Settings.StyleReputation, "樣式讀回來相同");
            File.WriteAllText(Path.Combine(dir, "settings.json"), "{\"style\":\"neon\"}", Encoding.UTF8);
            var unknown = store.LoadSettings();
            Check(unknown.Style == "neon" && unknown.StyleId == Settings.StyleClassic, "看不懂的樣式當經典（設定檔裡的值不動）");
            File.WriteAllText(Path.Combine(dir, "settings.json"), "{\"style\":null}", Encoding.UTF8);
            Check(store.LoadSettings().StyleId == Settings.StyleClassic, "樣式是 null 時當經典");
            // 2.1.0 起介面字串在 Localization\*.csv（Loc.Get），樣式名稱的 key 是「style_」＋代號（程式裡寫成字面 key，見 TodoPanel.StyleName）
            var tables = LocTables();
            foreach (var (lang, t) in tables)
                Check(t.TryGetValue("style", out var st) && st.Length > 0
                      && Settings.Styles.All(id => t.TryGetValue("style_" + id, out var n) && !string.IsNullOrWhiteSpace(n)), $"{lang} 的六個樣式名稱都有");

            KeyActions(Path.Combine(dir, "keyaction"));
            Hotkeys();
        }

        /// <summary>
        /// 2.2.0：鍵的作用（keyAction）與隱藏（hidden）存在 settings.json，
        /// 隱藏什麼時候生效、什麼時候要清掉（CollapseKey 叫的是同一份 Settings.HiddenActive／ClearStaleHidden）。
        /// </summary>
        static void KeyActions(string dir)
        {
            Directory.CreateDirectory(dir);
            var store = Store(dir, new ListLog());
            var path = Path.Combine(dir, "settings.json");

            var fresh = store.LoadSettings();
            Check(fresh.KeyAction == Settings.KeyActionCollapse && !fresh.KeyHides && !fresh.Hidden, "沒有設定檔時：鍵的作用是摺疊、沒有隱藏");
            // 2.1.0 存的設定檔：沒有 keyAction、hidden 兩欄
            File.WriteAllText(path, "{\"version\":1,\"collapsed\":true,\"hotkey\":\"F6\"}", Encoding.UTF8);
            var old = store.LoadSettings();
            Check(!old.KeyHides && !old.Hidden && old.Collapsed && old.Hotkey == "F6", "2.1.0 的設定檔（沒有 keyAction／hidden）：摺疊、沒有隱藏，其他欄照舊");
            Check(!old.ClearStaleHidden(true) && !old.HiddenActive(true), "2.1.0 的設定檔：沒有要清的隱藏、不會藏起來");

            old.KeyAction = Settings.KeyActionHide;
            old.Hidden = true;
            store.SaveSettings(old);
            var json = File.ReadAllText(path, Encoding.UTF8);
            Check(json.Contains("\"keyAction\": \"hide\"") && json.Contains("\"hidden\": true") && !json.Contains("keyHides"), "keyAction、hidden 寫進設定檔，算出來的屬性不寫");
            var back = store.LoadSettings();
            Check(back.KeyHides && back.Hidden && back.Collapsed && back.HiddenActive(true), "隱藏、摺疊讀回來相同（各自獨立）");

            File.WriteAllText(path, "{\"keyAction\":\"vanish\",\"hidden\":true}", Encoding.UTF8);
            var unknown = store.LoadSettings();
            Check(unknown.KeyAction == "vanish" && !unknown.KeyHides && !unknown.HiddenActive(true), "看不懂的 keyAction 當摺疊（設定檔裡的值不動），存著的隱藏不生效");
            File.WriteAllText(path, "{\"keyAction\":null}", Encoding.UTF8);
            Check(!store.LoadSettings().KeyHides, "keyAction 是 null 時當摺疊");
            File.WriteAllText(path, "{\"keyAction\":\"Hide\"}", Encoding.UTF8);
            Check(!store.LoadSettings().KeyHides, "keyAction 要照寫法（Hide 大寫不算，和樣式一樣）");

            // 隱藏只在「作用是隱藏、有鍵」時生效；不成立就清掉（回傳 true＝呼叫端要寫回）
            Settings S(string action, bool hidden) => new Settings { KeyAction = action, Hidden = hidden };
            var a = S(Settings.KeyActionHide, true);
            Check(a.HiddenActive(true) && !a.ClearStaleHidden(true) && a.Hidden, "隱藏模式、有鍵：藏著、不清");
            var b = S(Settings.KeyActionHide, true);
            Check(!b.HiddenActive(false) && b.ClearStaleHidden(false) && !b.Hidden, "隱藏模式、沒有鍵（例如鍵讀不懂）：顯示、清掉隱藏");
            var c = S(Settings.KeyActionCollapse, true);
            Check(!c.HiddenActive(true) && c.ClearStaleHidden(true) && !c.Hidden, "作用改回摺疊：顯示、清掉隱藏");
            var d = S("vanish", true);
            Check(d.ClearStaleHidden(true) && !d.Hidden && d.KeyAction == "vanish", "看不懂的作用（當摺疊）：清掉隱藏，作用的字不動");
            var e = S(Settings.KeyActionCollapse, false);
            Check(!e.ClearStaleHidden(false) && !e.HiddenActive(false), "沒有隱藏：不用清、不用寫檔");
            // 清掉以後重新綁鍵、改回隱藏：不會突然藏起來（這就是要清的理由）。c 的作用還是摺疊，先改回隱藏再看
            c.KeyAction = Settings.KeyActionHide;
            Check(!b.HiddenActive(true) && !c.HiddenActive(true), "清掉後重新綁鍵或改回隱藏：照樣顯示");
            var f = S(Settings.KeyActionHide, false);
            f.Collapsed = true;
            f.Hidden = true;
            Check(f.HiddenActive(true) && f.Collapsed, "藏起來不動摺疊（叫回來還是摺著）");
            f.KeyAction = Settings.KeyActionCollapse;
            Check(f.ClearStaleHidden(true) && f.Collapsed, "改回摺疊時清掉隱藏，摺疊照舊");

            // 選項裡作用的下拉按套用（CollapseKey.SetAction 叫的是同一份 Settings.ApplyKeyAction）
            var g = S(Settings.KeyActionCollapse, false);
            Check(!g.ApplyKeyAction(-1, true) && !g.ApplyKeyAction(2, true) && g.KeyAction == Settings.KeyActionCollapse,
                "作用的下拉：範圍外的值不動、回 false");
            Check(!g.ApplyKeyAction(0, true) && g.KeyAction == Settings.KeyActionCollapse, "作用的下拉：選的和目前相同（摺疊選摺疊）不改、回 false");
            var h = S("vanish", true);
            Check(!h.ApplyKeyAction(0, true) && h.KeyAction == "vanish" && h.Hidden, "作用的下拉：看不懂的作用選摺疊算相同，不改字、回 false");
            Check(g.ApplyKeyAction(1, true) && g.KeyAction == Settings.KeyActionHide && g.KeyHides && !g.Hidden, "作用的下拉：選隱藏就改、回 true（還沒藏）");
            Check(!g.ApplyKeyAction(1, true) && g.KeyHides, "作用的下拉：隱藏選隱藏不改、回 false");
            g.Hidden = true;
            g.Collapsed = true;
            Check(g.ApplyKeyAction(0, true) && g.KeyAction == Settings.KeyActionCollapse && !g.Hidden && g.Collapsed,
                "作用的下拉：從隱藏改回摺疊，清掉隱藏（摺疊不動）、回 true");
            var k = S("vanish", false);
            Check(k.ApplyKeyAction(1, false) && k.KeyHides && !k.Hidden, "作用的下拉：看不懂的作用選隱藏就改成 hide（沒有鍵也照改）");

            // 隱藏模式下按鍵（TodoPanel.PressHotkey 叫的是同一份 Settings.ToggleHidden）
            var m = S(Settings.KeyActionHide, false);
            m.Collapsed = true;
            Check(m.ToggleHidden() && m.Hidden && m.Collapsed, "按鍵：藏起來，回傳 true，摺疊不動");
            Check(!m.ToggleHidden() && !m.Hidden && m.Collapsed, "按鍵：再按叫回來，回傳 false，摺疊不動");
            var n = S(Settings.KeyActionHide, false);
            Check(n.ToggleHidden() && !n.Collapsed, "按鍵：展開著藏起來，摺疊照樣是展開");

            // 手改 settings.json 把鍵設成遊戲保留的 Escape、又藏著：讀設定時當成沒有鍵、清掉隱藏（CollapseKey.Init 接著寫回）
            File.WriteAllText(path, "{\"hotkey\":\"Escape\",\"keyAction\":\"hide\",\"hidden\":true}", Encoding.UTF8);
            var esc = store.LoadSettings();
            Check(Hotkey.Load<FakeKey>(esc, FakeBindable, FakeReserved, out var escKey, out bool escCleared) == Hotkey.Result.Invalid
                  && escKey == FakeKey.None && escCleared && !esc.HiddenActive(false), "設定檔的鍵是 Escape、hidden: true：當成沒有鍵，懸浮單恢復顯示");
            store.SaveSettings(esc);
            var escBack = store.LoadSettings();
            Check(!escBack.Hidden && escBack.KeyHides && escBack.Hotkey == "Escape", "寫回後：hidden 清掉，作用與鍵的字不動");
        }

        /// <summary>
        /// 離線測試用的按鍵列舉：照 UnityEngine.KeyCode 的數值抄幾個（None、Backspace、Escape、BackQuote、B、F6、LeftControl、Mouse0、Mouse1、Mouse3、Mouse6、JoystickButton0），
        /// mod 那邊的 Hotkey.Parse 拿真正的 KeyCode 當型別參數。
        /// </summary>
        enum FakeKey
        {
            None = 0, Backspace = 8, Escape = 27, BackQuote = 96, B = 98, F6 = 287, LeftControl = 306, Mouse0 = 323, Mouse1 = 324, Mouse3 = 326,
            Mouse6 = 329, JoystickButton0 = 330,
        }

        /// <summary>遊戲保留、不給綁的鍵（照遊戲 KeyBindHelper 的 reservedKeys：Escape、滑鼠左鍵）；CollapseKey 傳的是 KeyBindHelper.IsReserved。</summary>
        static bool FakeReserved(FakeKey k) => k == FakeKey.Escape || k == FakeKey.Mouse0;

        static bool FakeBindable(FakeKey k) => Hotkey.Bindable((int)k);

        /// <summary>摺疊整張的鍵在設定檔裡的文字（Hotkey）：單一個 KeyCode 名稱；1.0.x 的組合鍵、數字、亂打的字都當成沒有。</summary>
        static void Hotkeys()
        {
            // 和 CollapseKey 同一份判斷（Hotkey.Bindable，吃 KeyCode 的數值）：鍵盤鍵，加上遊戲 Rev9 起綁得了的 Mouse1～Mouse6（左鍵保留）
            static bool Bindable(FakeKey k) => Hotkey.Bindable((int)k);
            Hotkey.Result Parse(string s, out FakeKey k) => Hotkey.Parse<FakeKey>(s, Bindable, out k);
            Check(Parse("BackQuote", out var k1) == Hotkey.Result.Key && k1 == FakeKey.BackQuote, "BackQuote（使用者自己的設定檔）讀得進來");
            Check(Parse("F6", out var k2) == Hotkey.Result.Key && k2 == FakeKey.F6, "F6");
            Check(Parse(" backquote ", out var k3) == Hotkey.Result.Key && k3 == FakeKey.BackQuote, "大小寫、前後空白不拘");
            Check(Parse("", out var k4) == Hotkey.Result.None && k4 == FakeKey.None && Parse(null, out _) == Hotkey.Result.None
                  && Parse("None", out _) == Hotkey.Result.None, "空字串、None＝沒有");
            Check(Parse("Ctrl+B", out var k5) == Hotkey.Result.Combo && k5 == FakeKey.None, "1.0.x 的組合鍵 Ctrl+B：當成沒有（不只留 B）");
            Check(Parse("12345", out var k6) == Hotkey.Result.Invalid && k6 == FakeKey.None && Parse("98", out _) == Hotkey.Result.Invalid,
                  "數字字串：當成沒有（就算剛好是某個鍵的數值）");
            Check(Parse("asdf;lkj", out var k7) == Hotkey.Result.Invalid && k7 == FakeKey.None, "亂打的字：當成沒有");
            Check(Parse("Mouse0", out _) == Hotkey.Result.Invalid, "滑鼠左鍵不收（遊戲保留）");
            Check(Parse("Mouse3", out var k8) == Hotkey.Result.Key && k8 == FakeKey.Mouse3 && Parse("Mouse1", out _) == Hotkey.Result.Key
                  && Parse("Mouse6", out _) == Hotkey.Result.Key, "滑鼠的 Mouse1～Mouse6 收（遊戲 Rev9 起綁得了）");
            Check(Parse("JoystickButton0", out _) == Hotkey.Result.Invalid, "搖桿鍵不收");
            Check(Hotkey.Format(FakeKey.BackQuote) == "BackQuote" && Hotkey.Format(FakeKey.None) == "", "寫回設定檔：KeyCode 名稱，沒有是空字串");

            // 讀設定（CollapseKey.Init 叫的是同一份 Hotkey.Load）：遊戲保留的鍵也當成看不懂
            Check(Parse("Escape", out _) == Hotkey.Result.Key, "Escape 是鍵盤鍵：只看擷取得到的話會收下（所以要另外排除保留鍵）");
            Hotkey.Result Load(Settings s, out FakeKey k, out bool cleared) => Hotkey.Load<FakeKey>(s, FakeBindable, FakeReserved, out k, out cleared);
            var esc = new Settings { Hotkey = "Escape", KeyAction = Settings.KeyActionHide, Hidden = true };
            Check(Load(esc, out var ke, out bool escCleared) == Hotkey.Result.Invalid && ke == FakeKey.None, "設成 Escape：遊戲保留的鍵，當成沒有（改用預設的沒有鍵）");
            Check(escCleared && !esc.Hidden && !esc.HiddenActive(false) && esc.Hotkey == "Escape", "設成 Escape、hidden: true：懸浮單恢復顯示（清掉隱藏），設定檔裡鍵的字不動");
            var f6 = new Settings { Hotkey = "F6", KeyAction = Settings.KeyActionHide, Hidden = true };
            Check(Load(f6, out var kf, out bool f6Cleared) == Hotkey.Result.Key && kf == FakeKey.F6 && !f6Cleared && f6.Hidden && f6.HiddenActive(true),
                  "一般的鍵、hidden: true：照樣藏著");
            var mouse = new Settings { Hotkey = "Mouse3" };
            Check(Load(mouse, out var km, out _) == Hotkey.Result.Key && km == FakeKey.Mouse3, "滑鼠的 Mouse3 不是保留鍵：照樣收");
            var collapse = new Settings { Hotkey = "Escape", KeyAction = Settings.KeyActionCollapse };
            Check(Load(collapse, out var kc, out bool cc) == Hotkey.Result.Invalid && kc == FakeKey.None && !cc, "設成 Escape、作用是摺疊：當成沒有鍵，沒有要清的隱藏");
        }

        static TodoItem Item(string kind, string text, bool done = false) => new TodoItem { Kind = kind, Text = text, Done = done };

        /// <summary>
        /// 每日待辦對照遊戲天數：TodoList.ApplyDay 照「這次讀檔後上次對照的天數」（seenDay，null＝讀檔後還沒對照過）
        /// 與「是不是結束這一天的存檔」（dayEnded）選走讀檔的規則（ApplyLoadedDay）或玩到下一天（AdvanceDay）。
        /// TodoMod 也是呼叫同一個入口，這裡每次都帶明確的 seenDay，不另外模擬呼叫端記天數的方式。
        /// </summary>
        static void DailyReset()
        {
            var d = new SlotData { Slot = 1, RunId = "r" };
            bool adv = false;
            int cl = 0, rs = 0;
            bool Day(int? seen, int day, bool ended = false) => TodoList.ApplyDay(d, seen, day, ended, out adv, out cl, out rs);

            d.Items.Add(Item(TodoItem.KindDaily, "澆水", true));
            d.Items.Add(Item(TodoItem.KindTodo, "備好房租", true));
            d.Items.Add(Item(TodoItem.KindNote, "筆記"));
            d.Items.Add(Item(TodoItem.KindDaily, "開店前整理", false));

            // 第一次看到天數（讀檔）：勾著、還沒記天數的補成當天，維持勾著；要存檔（DoneDay 變了），但沒有取消或恢復
            Check(Day(null, 10) && !adv && cl == 0 && rs == 0 && d.Items[0].Done && d.Items[0].DoneDay == 10 && d.LastResetDay == 10
                  && d.Items[3].DoneDay == null && d.Items[1].DoneDay == null, "第一次看到天數：勾著的補記成當天、維持勾著（一次待辦不記）");
            // 同一天再對照：不動
            Check(!Day(10, 10) && !adv && d.Items[0].Done && d.Items[0].DoneDay == 10, "同一天不動");
            // 玩到下一天：每日待辦取消勾選、DoneDay 清掉，一次待辦不動
            Check(Day(10, 11) && adv && cl == 1 && !d.Items[0].Done && d.Items[0].DoneDay == null && d.Items[1].Done
                  && d.LastResetDay == 11, "玩到下一天：每日待辦取消勾選、DoneDay 清掉，一次待辦不動");
            // 沒有勾著的每日待辦：天數照樣記下來，回傳不用存檔
            Check(!Day(11, 12) && adv && d.LastResetDay == 12, "玩到下一天沒東西要取消時不用存檔");
            // 一次跳好幾天（同一次讀檔裡）也照樣重置
            TodoList.SetDone(d.Items[3], true, 12);
            Check(d.Items[3].DoneDay == 12, "勾選每日待辦記下今天");
            Check(Day(12, 16) && adv && cl == 1 && !d.Items[3].Done && d.Items[3].DoneDay == null && d.LastResetDay == 16, "跳好幾天也會重置");

            // 偷看再回來：第 58 天勾了 A，讀第 57 天的備份時 A 沒勾，讀回第 58 天 A 又勾著
            d = new SlotData { Slot = 1, RunId = "r" };
            var a = Item(TodoItem.KindDaily, "A");
            d.Items.Add(a);
            d.Items.Add(Item(TodoItem.KindTodo, "一次", true));
            Day(null, 58);
            TodoList.SetDone(a, true, 58);
            Check(Day(null, 57) && !adv && cl == 1 && rs == 0 && !a.Done && a.DoneDay == 58 && d.LastResetDay == 57,
                  "偷看：讀較早的備份時取消勾選、DoneDay 留著");
            Check(Day(null, 58) && !adv && rs == 1 && cl == 0 && a.Done && a.DoneDay == 58 && d.Items[1].Done,
                  "偷看再回來：讀回原本那天恢復勾選");

            // 重玩：讀第 57 天的備份，玩到下一天（第 58 天）時 A 照樣沒勾，前一輪的勾不能跑回來
            Day(null, 57);
            Check(Day(57, 58) && adv && cl == 0 && !a.Done && a.DoneDay == null, "重玩：玩到下一天時前一輪的勾不會回來、DoneDay 清掉");
            Check(!Day(null, 58) && !a.Done, "重玩後再讀這天的存檔：照樣沒勾");

            // 一條只記一天：在備份那天勾了，回到最新那天時最新那天的勾不見了（可以接受的代價）
            TodoList.SetDone(a, true, 58);
            Day(null, 57);
            TodoList.SetDone(a, true, 57);
            Check(Day(null, 58) && cl == 1 && !a.Done && a.DoneDay == 57, "一條只記一天：在備份那天勾了，回到最新那天時沒勾");

            // 天數變小（照理不會發生，讀檔會先清掉上次對照的天數）：當成讀檔；結束這一天的存檔也一樣
            Day(null, 57);
            Check(Day(57, 56) && !adv && !a.Done && a.DoneDay == 57, "同一次讀檔裡天數變小：當成讀檔");
            Day(null, 57);
            Check(Day(57, 56, true) && !adv && !a.Done && a.DoneDay == 57, "結束這一天的存檔但天數變小：照樣當成讀檔");

            // 讀檔時沒有任何變動：回傳不用存檔
            Check(!Day(null, 56) && cl == 0 && rs == 0 && d.LastResetDay == 56, "讀檔時沒有變動不用存檔");

            // SetDone：取消勾選清掉 DoneDay；今天未知時勾選記 null，讀檔規則再補成當天
            TodoList.SetDone(a, true, null);
            Check(a.Done && a.DoneDay == null, "還沒對照到天數時勾選：DoneDay 先記 null");
            Check(Day(null, 56) && a.Done && a.DoneDay == 56 && cl == 0 && rs == 0, "讀檔規則把 null 補成當天、維持勾著");
            TodoList.SetDone(a, false, 56);
            Check(!a.Done && a.DoneDay == null, "取消勾選清掉 DoneDay");
            var once = d.Items[1];
            TodoList.SetDone(once, false, 56);
            TodoList.SetDone(once, true, 56);
            Check(once.Done && once.DoneDay == null, "一次待辦勾選不記天數");

            // SetDaily：一次待辦改成每日待辦，勾著的記今天；每日待辦改成一次待辦，DoneDay 清掉、勾選不變
            TodoList.SetDaily(once, true, 56);
            Check(once.IsDaily && once.Done && once.DoneDay == 56, "↻ 改成每日待辦：勾著的記今天");
            TodoList.SetDaily(once, false, 56);
            Check(once.Kind == TodoItem.KindTodo && once.Done && once.DoneDay == null, "↻ 改成一次待辦：DoneDay 清掉、勾選不變");
            TodoList.SetDaily(once, true, null);
            Check(once.IsDaily && once.Done && once.DoneDay == null, "↻ 改成每日待辦、今天未知：記 null");
            once.Done = false;
            TodoList.SetDaily(once, false, 56);
            TodoList.SetDaily(once, true, 56);
            Check(once.IsDaily && !once.Done && once.DoneDay == null, "↻ 沒勾的改成每日待辦：不記天數");

            // 結束這一天的存檔、這次讀檔後還沒對照過天數（遊戲讀檔的通知沒到）：照樣算玩到下一天。
            // 這天勾的每日待辦 DoneDay 是 null，走讀檔的規則會補成新的一天、維持勾著，要取消才對
            d = new SlotData { Slot = 1, RunId = "r" };
            var b = Item(TodoItem.KindDaily, "B");
            d.Items.Add(b);
            TodoList.SetDone(b, true, null);
            Check(Day(null, 60, true) && adv && cl == 1 && rs == 0 && !b.Done && b.DoneDay == null && d.LastResetDay == 60,
                  "結束這一天、還沒對照過天數：勾著、沒記天數的每日待辦取消勾選");
            // 結束這一天但天數和上次對照的一樣（例如別的 mod 在白天呼叫遊戲的存檔）：不動
            TodoList.SetDone(b, true, 60);
            Check(!Day(60, 60, true) && !adv && cl == 0 && b.Done && b.DoneDay == 60, "存檔時天數沒變：不算換日、不動");
            // 結束這一天、天數變大：和輪詢看到天數變大一樣
            Check(Day(60, 61, true) && adv && cl == 1 && !b.Done && b.DoneDay == null, "結束這一天、天數變大：玩到下一天");

            var p = new List<TodoItem>
            {
                Item(TodoItem.KindDaily, "每日", true), Item(TodoItem.KindTodo, "一次", false), Item(TodoItem.KindNote, "筆記"), Item(TodoItem.KindDaily, "每日2"),
            };
            var (done, total) = TodoList.Progress(p);
            Check(done == 1 && total == 3, "進度：筆記不算、每日和一次合計");

            // 換日的診斷 log：每日待辦的數量
            p[3].Done = true;
            p[3].DoneDay = 12;
            Check(TodoList.DailyCounts(p) == (2, 2, 1), "每日待辦的數量：一次待辦、筆記不算，勾著沒記天數的算 undated");
            // 結束這一天、取消勾選 0 項也寫一行，寫出上次對照的天數
            var dl = TodoList.DescribeDay(11, 12, DayTrigger.Saved, true, 0, 0, 0, 0, 3);
            Check(dl == "第 12 天：每日待辦取消勾選 0 項（結束這一天，上次對照是第 11 天；現在勾著 0／3 項）", "log：結束這一天，0 項也寫");
            Check(TodoList.DescribeDay(null, 12, DayTrigger.Saved, true, 2, 0, 2, 0, 3).Contains("這次讀檔後還沒對照過天數"), "log：結束這一天、還沒對照過");
            Check(TodoList.DescribeDay(11, 13, DayTrigger.Poll, true, 1, 0, 0, 0, 3).Contains("天數從第 11 天變成第 13 天"), "log：輪詢看到天數變大");
            // 讀檔：0 項也寫；有勾著沒記天數的寫補記幾項
            Check(TodoList.DescribeDay(null, 12, DayTrigger.Poll, false, 0, 0, 0, 1, 3) == "第 12 天（讀檔）：每日待辦取消勾選 0 項、恢復勾選 0 項（現在勾著 1／3 項）",
                  "log：讀檔，0 項也寫");
            Check(TodoList.DescribeDay(null, 12, DayTrigger.Poll, false, 1, 2, 3, 4, 5).Contains("、補記成今天 3 項"), "log：讀檔時補記的項數");
            Check(TodoList.DescribeDay(14, 12, DayTrigger.Poll, false, 1, 0, 0, 0, 3).Contains("天數從第 14 天變回第 12 天"), "log：天數變小照讀檔");
            // 天數沒變：輪詢不寫；存檔時寫（看得出別的 mod 白天呼叫存檔，或天數沒加）
            Check(TodoList.DescribeDay(12, 12, DayTrigger.Poll, false, 0, 0, 0, 1, 3) == null, "log：輪詢天數沒變不寫");
            Check(TodoList.DescribeDay(12, 12, DayTrigger.Saved, false, 0, 0, 0, 1, 3).Contains("天數和上次對照的一樣"), "log：存檔時天數沒變也寫");
            // 對照加 log 的實際組合（ApplyDayWithLog，TodoMod 用的就是它）：undated 在對照之前數、done／total 在之後數
            var w = new SlotData { Items = new List<TodoItem> { Item(TodoItem.KindDaily, "w1", true), Item(TodoItem.KindDaily, "w2", true), Item(TodoItem.KindDaily, "w3") } };
            w.Items[1].DoneDay = 20;
            bool wc = TodoList.ApplyDayWithLog(w, null, 21, DayTrigger.Poll, out string wl);
            Check(wc && w.Items[0].Done && w.Items[0].DoneDay == 21 && !w.Items[1].Done
                  && wl == "第 21 天（讀檔）：每日待辦取消勾選 1 項、恢復勾選 0 項、補記成今天 1 項（勾的時候還不知道是第幾天）（現在勾著 1／3 項）",
                  "對照加 log：讀檔時補記的項數照對照之前數、現在勾著照之後數");
            TodoList.SetDone(w.Items[2], true, null); // 這次讀檔還沒對照過天數時勾的
            Check(TodoList.ApplyDayWithLog(w, null, 22, DayTrigger.Saved, out wl) && w.Items.All(i => !i.Done && i.DoneDay == null)
                  && wl == "第 22 天：每日待辦取消勾選 2 項（結束這一天，這次讀檔後還沒對照過天數；現在勾著 0／3 項）",
                  "對照加 log：結束這一天、還沒對照過");
            Check(!TodoList.ApplyDayWithLog(w, 22, 22, DayTrigger.Poll, out wl) && wl == null, "對照加 log：輪詢天數沒變，不動也不寫");
            Check(!TodoList.ApplyDayWithLog(w, 22, 22, DayTrigger.Saved, out wl) && wl != null && wl.Contains("結束這一天時天數沒有加"), "對照加 log：存檔時天數沒變，寫兩種可能");
            Check(TodoList.DescribeDay(21, 22, DayTrigger.Poll, true, 0, 0, 0, 0, 1).Contains("沒收到結束這一天的存檔通知"), "log：輪詢看到換日，點出沒收到存檔通知");
            Check(TodoList.DescribeDay(22, 20, DayTrigger.Saved, false, 0, 0, 0, 0, 1).Contains("存檔時看到"), "log：存檔時天數變小");
            // 每一行都有「每日待辦」（請玩家搜這四個字）
            Check(new[] { TodoList.DescribeDay(11, 12, DayTrigger.Saved, true, 0, 0, 0, 0, 1), TodoList.DescribeDay(null, 12, DayTrigger.Poll, false, 0, 0, 0, 0, 1),
                          TodoList.DescribeDay(12, 12, DayTrigger.Saved, false, 0, 0, 0, 0, 1) }.All(s => s.Contains("每日待辦")), "log：每一行都有「每日待辦」");
        }

        /// <summary>
        /// 起床時機與更多 log：起床換日的那一行、每晚的狀態（NightState）、睡覺與起床兩行、天數沒變的警告、
        /// 讀檔的兩個通知（LoadNotices）、天數 ≤ 0、勾選每日待辦、載入的 mod 與攔截的摘要（用合成的資料）。
        /// TodoMod 的 OnSleep、OnWake 只是把遊戲的狀態接到這些純函式上，這裡測判斷與文字。
        /// </summary>
        static void NightLog()
        {
            // ── 起床換日：存檔通知沒到，起床時照「結束這一天」的規則對照 ──
            var w = new SlotData { Items = new List<TodoItem> { Item(TodoItem.KindDaily, "w1", true), Item(TodoItem.KindDaily, "w2") } };
            w.Items[0].DoneDay = 47;
            Check(TodoList.ApplyDayWithLog(w, 47, 48, DayTrigger.Woke, out string wl) && !w.Items[0].Done && w.Items[0].DoneDay == null
                  && wl == "第 48 天：每日待辦取消勾選 1 項（起床時才換日，沒收到結束這一天的存檔通知；上次對照是第 47 天；現在勾著 0／2 項）",
                  "起床才換日：取消勾選、寫出上次對照的天數");
            // 這次讀檔後還沒對照過（讀檔的通知沒到）：起床照樣算換日，這天勾的（DoneDay 是 null）取消掉，不會被讀檔規則補成新的一天
            TodoList.SetDone(w.Items[1], true, null);
            Check(TodoList.ApplyDayWithLog(w, null, 49, DayTrigger.Woke, out wl) && !w.Items[1].Done && w.Items[1].DoneDay == null
                  && wl == "第 49 天：每日待辦取消勾選 1 項（起床時才換日，沒收到結束這一天的存檔通知；這次讀檔後還沒對照過天數；現在勾著 0／2 項）",
                  "起床才換日、這次讀檔後還沒對照過：照樣取消勾選");
            // 原版：存檔的通知先換日，起床時天數和剛對照的一樣，不動也不寫（起床那行已經交代了）
            TodoList.SetDone(w.Items[0], true, 49);
            Check(TodoList.ApplyDayWithLog(w, 49, 50, DayTrigger.Saved, out wl) && wl != null && wl.Contains("結束這一天，上次對照是第 49 天"), "原版：存檔時換日");
            Check(!TodoList.ApplyDayWithLog(w, 50, 50, DayTrigger.Woke, out wl) && wl == null, "原版：存檔後起床不重複寫");
            Check(TodoList.DescribeDay(50, 50, DayTrigger.Woke, false, 0, 0, 0, 0, 2) == null, "起床時天數和上次對照的一樣：不寫");
            Check(TodoList.DescribeDay(52, 50, DayTrigger.Woke, false, 0, 0, 0, 0, 2).Contains("天數從第 52 天變回第 50 天、起床時看到"), "起床時天數變小：照讀檔、寫起床時看到");

            // ── 每晚的狀態──
            var n = new NightState();
            n.Saved = true; // 前一晚（或開新遊戲）留下的
            n.Sleep(47);
            Check(n.Slept && n.SleepDay == 47 && !n.NightDone && !n.Saved, "睡覺：新的一晚，前一晚的存檔通知清掉");
            Check(n.DayUnchanged(47, null) && !n.DayUnchanged(48, 47) && !n.DayUnchanged(null, 47), "起床時天數沒變：和睡覺時的天數比");
            Check(n.DayUnchanged(47, 46), "睡覺時讀到天數：不看上次對照的");
            n.Reset();
            Check(!n.Slept && n.SleepDay == null && !n.NightDone && !n.Saved, "清掉這晚的狀態");
            Check(n.DayUnchanged(47, 47) && !n.DayUnchanged(48, 47) && !n.DayUnchanged(47, null), "沒收到睡覺：和這次讀檔後上次對照的天數比，不知道就不判斷");
            n.Sleep(null);
            Check(n.DayUnchanged(47, 47) && !n.DayUnchanged(47, null), "睡覺時讀不到天數：改和上次對照的比");
            n.Sleep(-5);
            Check(n.DayUnchanged(-5, null), "天數是負的也比得出沒變");
            n.Reset();
            n.DayAdvanced = true;
            Check(!n.DayUnchanged(48, 48), "這一晚換過日：一律不算沒變（沒收到睡覺時上次對照的天數已經是新的一天）");
            n.Sleep(47);
            Check(!n.DayAdvanced, "睡覺：換過日的紀錄清掉");

            // 睡覺那一行
            Check(DayLog.Sleep(47, true, 3, 7) == "睡覺：第 47 天（每日待辦勾著 3／7 項）", "睡覺那行");
            Check(DayLog.Sleep(47, false, 0, 0) == "睡覺：第 47 天（還沒打開這一場的待辦，不知道每日待辦勾了幾項）", "睡覺：還沒打開這一場");
            Check(DayLog.Sleep(null, true, 3, 7) == "睡覺：讀不到遊戲的天數（每日待辦勾著 3／7 項）", "睡覺：讀不到天數");
            Check(DayLog.Sleep(-5, true, 0, 7) == "睡覺：天數 -5（每日待辦勾著 0／7 項）", "睡覺：天數是負的照實寫");

            // 起床那一行
            n.Sleep(47);
            n.NightDone = true;
            n.Saved = true;
            Check(DayLog.Wake(48, n, true, 0, 7) == "起床：第 48 天（夜裡結算跑完了；遊戲存檔的通知：有；每日待辦勾著 0／7 項）", "起床那行（原版）");
            n.Saved = false;
            Check(DayLog.Wake(48, n, true, 3, 7) == "起床：第 48 天（夜裡結算跑完了；遊戲存檔的通知：沒有；每日待辦勾著 3／7 項）", "起床：存檔通知沒到");
            n.NightDone = false;
            Check(DayLog.Wake(47, n, true, 3, 7) == "起床：第 47 天（夜裡結算沒跑完；遊戲存檔的通知：沒有；每日待辦勾著 3／7 項）", "起床：夜裡結算沒跑完");
            n.Reset();
            Check(DayLog.Wake(47, n, true, 3, 7) == "起床：第 47 天（沒收到睡覺的通知；遊戲存檔的通知：沒有；每日待辦勾著 3／7 項）",
                  "起床：沒收到睡覺");
            Check(DayLog.Wake(null, n, false, 0, 0) == "起床：讀不到遊戲的天數（沒收到睡覺的通知；遊戲存檔的通知：沒有；還沒打開這一場的待辦，每日待辦不對照）",
                  "起床：讀不到天數、還沒打開這一場");

            // 起床了但天數沒變的警告：寫出斷在哪一段
            n.Sleep(47);
            n.NightDone = true;
            Check(DayLog.WakeSameDay(47, n) == "起床了但天數沒變（還是第 47 天；夜裡結算跑完了，出錯在那之後、天數加 1 之前）："
                  + "夜裡結算中途出錯，遊戲沒換日也沒存檔，每日待辦不動；請在遊戲的 log 搜 actionDuringBlack 看是哪裡出錯", "天數沒變：夜裡結算跑完了");
            n.NightDone = false;
            Check(DayLog.WakeSameDay(47, n).StartsWith("起床了但天數沒變（還是第 47 天；夜裡結算沒跑完，在夜裡結算中途出錯）："), "天數沒變：夜裡結算沒跑完");
            n.Reset();
            Check(DayLog.WakeSameDay(47, n).StartsWith("打開了早上的報告但天數沒變（還是第 47 天），也沒收到睡覺的通知：如果剛剛是睡覺，夜裡結算可能一開始就出錯"),
                  "天數沒變：沒收到睡覺只寫「可能」");
            Check(DayLog.WakeSameDay(-5, n).StartsWith("打開了早上的報告但天數沒變（還是天數 -5）"), "天數沒變：負的天數照實寫");

            // ── 讀檔的兩個通知──
            var ln = new LoadNotices();
            Check(ln.Check(true) == null, "讀檔通知：沒有讀檔不寫");
            ln.Got(true);
            ln.Got(false);
            Check(ln.Check(true) == null, "讀檔通知：兩個都到不寫");
            ln.Got(true);
            var lw = ln.Check(true);
            Check(lw != null && lw.Contains("攔截 PlayerStore.LoadGame 的通知沒到") && lw.Contains("排在前面的別的 mod 的攔截丟了例外"), "讀檔通知：攔截沒到，寫警告");
            Check(ln.Check(true) == null, "讀檔通知：檢查後清掉，下次輪詢不重複寫");
            ln.Got(true);
            Check(ln.Check(false) == null, "讀檔通知：攔截本來就沒掛上時只到官方的不重複警告");
            ln.Got(false);
            lw = ln.Check(true);
            Check(lw != null && lw.Contains("遊戲官方的讀檔時機（OnGameLoadedLate）沒到"), "讀檔通知：官方時機沒到，寫警告");

            // ── 天數是 0 或負的、存檔或起床時沒對照的原因 ──
            Check(DayLog.NonPositive(-5, DayTrigger.Poll) == "天數是 -5（0 或負的天數不對照），每日待辦先不對照", "天數 ≤ 0：輪詢");
            Check(DayLog.NonPositive(-5, DayTrigger.Saved) == "遊戲存檔時天數是 -5（0 或負的天數不對照），每日待辦沒有對照", "天數 ≤ 0：存檔時");
            Check(DayLog.NonPositive(0, DayTrigger.Woke) == "起床時天數是 0（0 或負的天數不對照），每日待辦沒有對照", "天數 ≤ 0：起床時");
            Check(DayLog.NotInStore(DayTrigger.Saved) == "遊戲存檔時不在店鋪畫面，每日待辦沒有對照天數"
                  && DayLog.NotInStore(DayTrigger.Woke) == "起床時不在店鋪畫面，每日待辦沒有對照天數", "不在店鋪畫面：存檔時、起床時");
            Check(DayLog.NoDay(DayTrigger.Saved) == "遊戲存檔時讀不到遊戲的天數，每日待辦沒有對照"
                  && DayLog.NoDay(DayTrigger.Woke) == "起床時讀不到遊戲的天數，每日待辦沒有對照", "讀不到天數：存檔時、起床時");

            // ── 勾選、取消勾選每日待辦：不寫待辦的文字 ──
            Check(DayLog.Check(true, 47, 3, 7) == "勾選 1 條每日待辦（記在第 47 天；現在勾著 3／7 項）", "勾選每日待辦：記在第幾天");
            Check(DayLog.Check(true, null, 1, 7) == "勾選 1 條每日待辦（還不知道今天是第幾天，之後對照時補記；現在勾著 1／7 項）", "勾選每日待辦：還不知道第幾天");
            Check(DayLog.Check(false, null, 2, 7) == "取消勾選 1 條每日待辦（現在勾著 2／7 項）", "取消勾選每日待辦");

            // ── 載入的 mod 與攔截的摘要（合成的資料）──
            Check(DayLog.ModList(new List<(string, string)> { ("dbfoxtw.todo", "2.2.0"), ("someone.save-optimizer", "1.3"), ("no.version", "") })
                  == "載入的 mod（3 個，每日待辦的診斷用）：dbfoxtw.todo 2.2.0、someone.save-optimizer 1.3、no.version", "載入的 mod：照順序、沒有版本只寫 ID");
            Check(DayLog.ModList(new List<(string, string)>()) == "載入的 mod（0 個，每日待辦的診斷用）：（無）", "載入的 mod：沒有");
            var patches = new List<(string, string, string)>
            {
                ("PlayerStore.SaveGame", "mod.dbfoxtw.todo", "postfix"), // 我們自己：排除
                ("PlayerStore.SaveGame", "mod.b", "postfix"),
                ("PlayerStore.SaveGame", "mod.a", "finalizer"),
                ("PlayerStore.SaveGame", "mod.a", "prefix"),
                ("EndOfDayUIManager+<>c__DisplayClass27_0.<OnEndDayButtonClick>b__0", "mod.c", "transpiler"),
                ("PlayerStore.LoadGame", "mod.dbfoxtw.todo", "postfix"), // 只有我們自己的方法不列
            };
            Check(DayLog.PatchSummary(patches, "mod.dbfoxtw.todo")
                  == "別的 mod 也攔了每日待辦換日用到的遊戲方法：EndOfDayUIManager+<>c__DisplayClass27_0.<OnEndDayButtonClick>b__0 ← mod.c（transpiler）；"
                     + "PlayerStore.SaveGame ← mod.a（prefix、finalizer）、mod.b（postfix）",
                  "攔截的摘要：排除自己、方法與 owner 照字母、攔法照執行順序");
            var none = DayLog.PatchSummary(new List<(string, string, string)> { ("PlayerStore.LoadGame", "mod.dbfoxtw.todo", "postfix") }, "mod.dbfoxtw.todo");
            Check(none.StartsWith("別的 mod 都沒有攔每日待辦換日用到的遊戲方法"), "攔截的摘要：只有自己時寫沒有");
            Check(DayLog.PatchSummary(new List<(string, string, string)> { ("StoreStation.StartDay", "mod.x", "prefix"), ("StoreStation.StartDay", "mod.x", "prefix") }, "mod.dbfoxtw.todo")
                  == "別的 mod 也攔了每日待辦換日用到的遊戲方法：StoreStation.StartDay ← mod.x（prefix）", "攔截的摘要：同一種攔法只寫一次");

            // 每一行都有「每日待辦」（請玩家搜這四個字）
            n.Sleep(47);
            Check(new[]
            {
                DayLog.Sleep(47, true, 0, 1), DayLog.Sleep(47, false, 0, 0), DayLog.Wake(48, n, true, 0, 1), DayLog.Wake(48, n, false, 0, 0),
                DayLog.WakeSameDay(47, n), DayLog.NonPositive(-1, DayTrigger.Poll), DayLog.NotInStore(DayTrigger.Woke), DayLog.NoDay(DayTrigger.Woke),
                DayLog.Check(true, 1, 1, 1), DayLog.Check(false, null, 0, 1), DayLog.ModList(new List<(string, string)>()), none, DayLog.UnloadOrder(),
                TodoList.DescribeDay(1, 2, DayTrigger.Woke, true, 0, 0, 0, 0, 1),
            }.All(s => s.Contains("每日待辦")), "新的 log 每一行都有「每日待辦」");
        }

        /// <summary>
        /// 換日的狀態照遊戲的順序一步一步跑（DayTracker）：模擬 TodoMod 接遊戲的方式
        /// （輪詢先檢查讀檔的兩個通知；存檔先記「有」、是這一場才對照；睡覺、起床讀天數），每步之後看寫了哪些 log、勾選對不對。
        /// </summary>
        sealed class DaySim
        {
            public readonly DayTracker T = new DayTracker();
            public SlotData D = new SlotData { Slot = 1, RunId = "r" };
            public int Day = 47;
            /// <summary>讀不到天數（StoreStation 不在）。</summary>
            public bool NoDay;
            public bool InStore = true, Current = true;
            /// <summary>攔 LoadGame 的有沒有掛上（GameHooks.LoadHooked）；fallback＝攔截失敗時綁定後已經過 3 秒。</summary>
            public bool PatchHooked = true, Fallback;
            public readonly List<string> Log = new List<string>();
            public int Untrusted;

            SlotData Data => Current ? D : null;
            int? Read() => InStore && !NoDay ? Day : (int?)null;
            void Take(DayResult r)
            {
                if (r.Untrusted) Untrusted++;
                foreach (var (warning, text) in r.Lines) Log.Add((warning ? "[警告] " : "") + text);
            }
            void Take(string warning)
            {
                if (warning != null) Log.Add("[警告] " + warning);
            }

            /// <summary>遊戲讀檔：預設兩個通知都到（官方的先、攔截後）；接著綁定這一槽（TodoMod 下一次輪詢時 Bind）。</summary>
            public void Load(bool official = true, bool patch = true)
            {
                if (official) T.Loaded(true);
                if (patch) T.Loaded(false);
            }
            public void Bind() => T.Bound();
            public void Poll()
            {
                Take(T.CheckLoads(PatchHooked));
                if (Current) Take(T.Compare(DayTrigger.Poll, D, InStore, Read, Fallback));
            }
            public void Sleep() => Take(T.Sleep(Read(), Data));
            public void NightDone() => T.NightDone();
            /// <summary>
            /// 遊戲存檔的通知（TodoMod.OnGameSaved 的順序）：DayTracker.GameSaved 設好狀態、給要用的觸發，是這一場就照它對照。
            /// 觸發由 GameSaved 決定、不在這裡另外寫：TodoMod 用的是同一個方法，傳錯規則這裡的情境測試會抓到。
            /// </summary>
            void GameSave(bool autosave)
            {
                var trigger = T.GameSaved(autosave);
                if (Current) Take(T.Compare(trigger, D, InStore, Read));
            }
            /// <summary>結束這一天（或開新遊戲、1.0.1.5）的存檔。</summary>
            public void Save() => GameSave(false);
            /// <summary>遊戲白天的自動存檔（1.0.1.6 起）：天數可以信了，是這一場就照輪詢的規則對照。</summary>
            public void AutoSave() => GameSave(true);
            public void Wake() => Take(T.Wake(Read(), InStore, Data));
            public void Leave() => Take(T.LeftStore(PatchHooked));
            public void Tick(TodoItem i, bool done) => TodoList.SetDone(i, done, T.SeenDay);
            /// <summary>從第 from 行起寫的 log。</summary>
            public List<string> Since(int from) => Log.GetRange(from, Log.Count - from);
        }

        static void DayScenarios()
        {
            // ── 原版：讀檔 → 輪詢 → 勾選 → 睡覺 → 夜裡結算跑完 → 天數加 1 → 存檔（換日）→ 輪詢 → 起床 ──
            var s = new DaySim();
            var a = Item(TodoItem.KindDaily, "a");
            s.D.Items.Add(a);
            s.D.Items.Add(Item(TodoItem.KindDaily, "b"));
            s.Load(); s.Bind(); s.Poll();
            Check(s.Log.Count == 1 && s.Log[0].StartsWith("第 47 天（讀檔）") && s.T.SeenDay == 47, "原版：讀檔後第一次對照寫一行");
            s.Tick(a, true);
            Check(a.DoneDay == 47, "原版：勾選記在第 47 天");
            int from = s.Log.Count;
            s.Sleep(); s.NightDone(); s.Day = 48; s.Save(); s.Poll(); s.Wake();
            var lines = s.Since(from);
            Check(lines.Count == 3 && lines[0] == "睡覺：第 47 天（每日待辦勾著 1／2 項）"
                  && lines[1] == "第 48 天：每日待辦取消勾選 1 項（結束這一天，上次對照是第 47 天；現在勾著 0／2 項）"
                  && lines[2] == "起床：第 48 天（夜裡結算跑完了；遊戲存檔的通知：有；每日待辦勾著 0／2 項）" && !a.Done,
                  "原版：睡覺、存檔換日、起床三行，起床不重複對照");
            Check(!s.T.Night.Slept && !s.T.Night.Saved && !s.T.Night.DayAdvanced, "原版：起床後清掉這一晚的狀態");

            // ── 存檔被跳過：睡覺 → 天數加 1 →（沒有存檔）→ 輪詢換日 → 起床 ──
            s = new DaySim();
            a = Item(TodoItem.KindDaily, "a");
            s.D.Items.Add(a);
            s.Load(); s.Bind(); s.Poll(); s.Tick(a, true);
            from = s.Log.Count;
            s.Sleep(); s.NightDone(); s.Day = 48; s.Poll(); s.Wake();
            lines = s.Since(from);
            Check(lines.Count == 3 && lines[1] == "第 48 天：每日待辦取消勾選 1 項（天數從第 47 天變成第 48 天，沒收到結束這一天的存檔通知、輪詢才看到；現在勾著 0／1 項）"
                  && lines[2] == "起床：第 48 天（夜裡結算跑完了；遊戲存檔的通知：沒有；每日待辦勾著 0／1 項）" && !a.Done,
                  "存檔被跳過：輪詢先換日，起床不重複對照、不誤報天數沒變");

            // 存檔被跳過、輪詢沒插進來：起床換日
            s = new DaySim();
            a = Item(TodoItem.KindDaily, "a");
            s.D.Items.Add(a);
            s.Load(); s.Bind(); s.Poll(); s.Tick(a, true);
            from = s.Log.Count;
            s.Sleep(); s.NightDone(); s.Day = 48; s.Wake();
            lines = s.Since(from);
            Check(lines.Count == 3 && lines[2] == "第 48 天：每日待辦取消勾選 1 項（起床時才換日，沒收到結束這一天的存檔通知；上次對照是第 47 天；現在勾著 0／1 項）"
                  && !a.Done, "存檔被跳過、輪詢沒插進來：起床換日");

            // 存檔被跳過、讀檔的通知也都沒到（輪詢不對照）：起床換日，這天勾的（還不知道第幾天）取消掉
            s = new DaySim();
            a = Item(TodoItem.KindDaily, "a");
            s.D.Items.Add(a);
            s.Bind(); s.Poll(); // 沒有讀檔通知：天數不能信
            Check(s.Untrusted == 1 && s.T.SeenDay == null && s.Log.Count == 0, "讀檔通知都沒到：輪詢不對照");
            s.Tick(a, true);
            Check(a.Done && a.DoneDay == null, "讀檔通知都沒到：勾選時還不知道第幾天");
            from = s.Log.Count;
            s.Sleep(); s.NightDone(); s.Day = 48; s.Poll(); s.Wake();
            lines = s.Since(from);
            Check(lines.Count == 3 && lines[2] == "第 48 天：每日待辦取消勾選 1 項（起床時才換日，沒收到結束這一天的存檔通知；這次讀檔後還沒對照過天數；現在勾著 0／1 項）"
                  && !a.Done && a.DoneDay == null, "存檔被跳過、讀檔通知都沒到：起床換日、取消勾選");

            // ── 睡覺後、天數加 1 前出錯：起床天數沒變，警告、不對照 ──
            s = new DaySim();
            a = Item(TodoItem.KindDaily, "a");
            s.D.Items.Add(a);
            s.Load(); s.Bind(); s.Poll(); s.Tick(a, true);
            from = s.Log.Count;
            s.Sleep(); s.NightDone(); s.Wake(); // 天數沒加、沒存檔
            lines = s.Since(from);
            Check(lines.Count == 3 && lines[2] == "[警告] 起床了但天數沒變（還是第 47 天；夜裡結算跑完了，出錯在那之後、天數加 1 之前）："
                  + "夜裡結算中途出錯，遊戲沒換日也沒存檔，每日待辦不動；請在遊戲的 log 搜 actionDuringBlack 看是哪裡出錯" && a.Done && a.DoneDay == 47,
                  "夜裡出錯（結算跑完了）：警告、勾選不動");
            from = s.Log.Count;
            s.Sleep(); s.Wake(); // 夜裡結算中途出錯
            lines = s.Since(from);
            Check(lines.Count == 3 && lines[2].Contains("夜裡結算沒跑完，在夜裡結算中途出錯") && a.Done, "夜裡出錯（結算沒跑完）：警告、勾選不動");

            // 這次讀檔後還沒對照過（讀檔通知都沒到）時夜裡出錯：照「結束這一天」對照的話會誤取消，起床要擋下來
            s = new DaySim();
            a = Item(TodoItem.KindDaily, "a");
            s.D.Items.Add(a);
            s.Bind(); s.Poll(); s.Tick(a, true);
            s.Sleep(); s.Wake();
            Check(a.Done && a.DoneDay == null && s.Log.Last().StartsWith("[警告] 起床了但天數沒變"), "夜裡出錯、還沒對照過：不誤取消");
            s.Poll(); // 起床後天數可以信了：照讀檔的規則補記成今天
            Check(a.Done && a.DoneDay == 47 && s.Log.Last().StartsWith("第 47 天（讀檔）"), "夜裡出錯後的輪詢：補記成今天、維持勾著");

            // ── 沒收到睡覺就起床（夜裡結算一開始就出錯，或別的 mod 白天打開早上的報告）──
            s = new DaySim();
            a = Item(TodoItem.KindDaily, "a");
            s.D.Items.Add(a);
            s.Load(); s.Bind(); s.Poll(); s.Tick(a, true);
            from = s.Log.Count;
            s.Wake();
            lines = s.Since(from);
            Check(lines.Count == 2 && lines[0] == "起床：第 47 天（沒收到睡覺的通知；遊戲存檔的通知：沒有；每日待辦勾著 1／1 項）"
                  && lines[1] == "[警告] 打開了早上的報告但天數沒變（還是第 47 天），也沒收到睡覺的通知：如果剛剛是睡覺，夜裡結算可能一開始就出錯，"
                     + "遊戲沒換日也沒存檔，請在遊戲的 log 搜 actionDuringBlack 看是哪裡出錯；每日待辦不動" && a.Done,
                  "沒收到睡覺、天數沒變：寫「可能」的警告、勾選不動");

            // ── 第 2 點的誤報：沒收到睡覺（別的 mod 整個跳過夜裡結算），存檔的通知或黑畫面的輪詢已經換過日 ──
            s = new DaySim();
            a = Item(TodoItem.KindDaily, "a");
            s.D.Items.Add(a);
            s.Load(); s.Bind(); s.Poll(); s.Tick(a, true);
            from = s.Log.Count;
            s.Day = 48; s.Save(); s.Wake();
            lines = s.Since(from);
            Check(lines.Count == 2 && lines[1] == "起床：第 48 天（沒收到睡覺的通知；遊戲存檔的通知：有；每日待辦勾著 0／1 項）" && !a.Done,
                  "沒收到睡覺、存檔已經換過日：起床不誤報天數沒變");
            from = s.Log.Count;
            s.Day = 49; s.Poll(); s.Wake();
            lines = s.Since(from);
            Check(lines.Count == 2 && !lines.Any(l => l.StartsWith("[警告]")), "沒收到睡覺、輪詢已經換過日：起床不誤報天數沒變");
            // 前一晚換過日，不能留到下一晚：下一晚沒收到睡覺、天數沒變照樣警告
            from = s.Log.Count;
            s.Wake();
            Check(s.Since(from).Count == 2 && s.Log.Last().StartsWith("[警告] 打開了早上的報告但天數沒變"), "換過日的紀錄起床後清掉，下一晚照樣判斷");
            // 起床時才換的日也一樣清掉
            s = new DaySim();
            s.Load(); s.Bind(); s.Poll();
            s.Sleep(); s.Day = 48; s.Wake();
            Check(!s.T.Night.DayAdvanced && s.T.SeenDay == 48, "起床換日後清掉這一晚的狀態");

            // ── 天數 0 → 1：0 不對照、每次讀檔只寫一次值；第 1 天的存檔照「結束這一天」取消第 0 天勾的 ──
            s = new DaySim { Day = 0 };
            a = Item(TodoItem.KindDaily, "a");
            s.D.Items.Add(a);
            s.Load(); s.Bind(); s.Poll(); s.Poll();
            Check(s.Log.Count == 1 && s.Log[0] == "[警告] 天數是 0（0 或負的天數不對照），每日待辦先不對照" && s.T.SeenDay == null, "天數 0：輪詢只寫一次");
            s.Tick(a, true);
            from = s.Log.Count;
            s.Sleep(); s.NightDone(); s.Day = 1; s.Save(); s.Wake();
            lines = s.Since(from);
            Check(lines.Count == 3 && lines[0] == "睡覺：天數 0（每日待辦勾著 1／1 項）"
                  && lines[1] == "第 1 天：每日待辦取消勾選 1 項（結束這一天，這次讀檔後還沒對照過天數；現在勾著 0／1 項）" && !a.Done,
                  "天數 0 → 1：存檔時換日、取消勾選");

            // 負的天數：存檔、起床、輪詢共用「這次讀檔寫過了」，每晚不重複寫；重新讀檔後再寫一次
            s = new DaySim { Day = -5 };
            s.Load(); s.Bind(); s.Poll();
            from = s.Log.Count;
            s.Sleep(); s.Day = -4; s.Save(); s.Poll(); s.Wake();
            lines = s.Since(from);
            Check(lines.Count == 2 && lines[0] == "睡覺：天數 -5（每日待辦勾著 0／0 項）" && lines[1].StartsWith("起床：天數 -4（"),
                  "負的天數：每次讀檔只寫一次，睡覺、起床那兩行寫出值");
            s.Load(); s.Bind(); s.Save();
            Check(s.Log.Last() == "[警告] 遊戲存檔時天數是 -4（0 或負的天數不對照），每日待辦沒有對照", "負的天數：重新讀檔後再寫一次（存檔時的寫法）");
            s = new DaySim { Day = -5 };
            s.Load(); s.Bind(); s.Wake();
            Check(s.Log.Last() == "[警告] 起床時天數是 -5（0 或負的天數不對照），每日待辦沒有對照" && s.Log.Count == 2, "負的天數：起床時的寫法");

            // ── 讀檔的通知只到一個──
            s = new DaySim();
            s.Load(official: true, patch: false); s.Bind(); s.Poll();
            Check(s.Log.Count == 2 && s.Log[0].Contains("攔截 PlayerStore.LoadGame 的通知沒到") && s.Log[1].StartsWith("第 47 天（讀檔）"),
                  "只到官方的：警告寫在讀檔那行之前，照常對照");
            s.Poll();
            Check(s.Log.Count == 2, "讀檔通知的警告只寫一次");
            s.Load(official: false, patch: true); s.Bind(); s.Poll();
            Check(s.Log[2].Contains("遊戲官方的讀檔時機（OnGameLoadedLate）沒到"), "只到攔截的：警告");
            s = new DaySim { PatchHooked = false };
            s.Load(official: true, patch: false); s.Bind(); s.Poll();
            Check(s.Log.Count == 1 && s.Log[0].StartsWith("第 47 天（讀檔）"), "攔截本來就沒掛上：只到官方的不警告");
            // 一次輪詢都還沒跑就離開店鋪：離開時先檢查，不會遮住下一次讀檔
            s = new DaySim();
            s.Load(official: true, patch: false); s.Leave();
            Check(s.Log.Count == 1 && s.Log[0].Contains("攔截 PlayerStore.LoadGame 的通知沒到"), "離開店鋪時先檢查讀檔通知");
            s.Load(official: true, patch: false); s.Bind(); s.Poll();
            Check(s.Log.Count == 3 && s.Log[1].Contains("攔截 PlayerStore.LoadGame 的通知沒到"), "離開後下一次讀檔照樣警告");

            // ── 回主選單後清掉：天數不能信、上次對照的天數、這一晚的狀態、天數 ≤ 0 寫過了 ──
            s = new DaySim();
            s.Load(); s.Bind(); s.Poll();
            s.Sleep(); s.Save();
            s.Leave();
            Check(!s.T.Trusted && s.T.SeenDay == null && !s.T.Night.Slept && !s.T.Night.Saved, "回主選單：清掉天數、信任與這一晚的狀態");
            s.Poll();
            Check(s.Untrusted == 1, "回主選單後再進店：等讀檔的通知才信天數");
            s.Fallback = true; // 攔截失敗時綁定後過了 3 秒
            s.Poll();
            Check(s.T.SeenDay == 47 && s.Log.Last().StartsWith("第 47 天（讀檔）"), "攔截失敗的退路：過 3 秒照讀檔的規則對照");
            s = new DaySim { Day = -1 };
            s.Load(); s.Bind(); s.Poll(); s.Leave(); s.Load(); s.Bind(); s.Poll();
            Check(s.Log.Count(l => l.Contains("天數是 -1")) == 2, "回主選單再讀檔：天數 ≤ 0 再寫一次");

            // ── 不是這一場、不在店鋪、讀不到天數 ──
            s = new DaySim { Current = false };
            s.Load(); s.Sleep(); s.Day = 48; s.Save(); s.Wake();
            Check(s.Log.Count == 2 && s.Log[0] == "睡覺：第 47 天（還沒打開這一場的待辦，不知道每日待辦勾了幾項）"
                  && s.Log[1].EndsWith("還沒打開這一場的待辦，每日待辦不對照）"), "不是這一場：睡覺、起床照寫，不對照");
            s = new DaySim();
            s.Load(); s.Bind(); s.Poll(); s.InStore = false; s.Wake();
            Check(s.Log.Last() == "[警告] 起床時不在店鋪畫面，每日待辦沒有對照天數", "起床時不在店鋪畫面");
            s = new DaySim();
            s.Load(); s.Bind(); s.Poll(); s.NoDay = true; s.Save();
            Check(s.Log.Last() == "[警告] 遊戲存檔時讀不到遊戲的天數，每日待辦沒有對照", "存檔時讀不到天數");

            // ── 1.0.1.6 白天的自動存檔：不算結束這一天 ──
            // 存檔的通知要用哪個規則（DayTracker.GameSaved，TodoMod.OnGameSaved 與 DaySim 共用）
            var gt = new DayTracker();
            Check(gt.GameSaved(true) == DayTrigger.Poll && gt.Trusted && !gt.Night.Saved, "自動存檔的通知：輪詢的規則、天數可信、不記這一晚的存檔通知");
            gt = new DayTracker();
            Check(gt.GameSaved(false) == DayTrigger.Saved && gt.Trusted && gt.Night.Saved, "其他存檔的通知：結束這一天的規則、天數可信、記這一晚的存檔通知");

            // 讀檔 → 輪詢 → 勾選 →（天數不變）自動存檔：勾選不動、不寫「天數和上次對照的一樣」、不記這一晚的存檔通知
            s = new DaySim();
            a = Item(TodoItem.KindDaily, "a");
            s.D.Items.Add(a);
            s.Load(); s.Bind(); s.Poll(); s.Tick(a, true);
            from = s.Log.Count;
            s.AutoSave(); s.AutoSave();
            Check(s.Since(from).Count == 0 && a.Done && a.DoneDay == 47, "自動存檔、天數不變：勾選不動、不寫 log");
            Check(!s.Log.Any(l => l.Contains("天數和上次對照的一樣")), "自動存檔：不寫「天數和上次對照的一樣」");
            Check(!s.T.Night.Saved, "自動存檔：不記這一晚的存檔通知");

            // 讀檔的通知都沒到（天數還不能信、這次讀檔還沒對照過）時自動存檔：走讀檔的規則補記今天，不取消今天勾的
            s = new DaySim();
            a = Item(TodoItem.KindDaily, "a");
            s.D.Items.Add(a);
            s.Bind(); s.Poll(); s.Tick(a, true);
            Check(!s.T.Trusted && s.T.SeenDay == null && a.DoneDay == null, "讀檔通知都沒到：自動存檔之前天數不能信");
            from = s.Log.Count;
            s.AutoSave();
            lines = s.Since(from);
            Check(s.T.Trusted && s.T.SeenDay == 47 && a.Done && a.DoneDay == 47 && lines.Count == 1 && lines[0].StartsWith("第 47 天（讀檔）"),
                  "讀檔通知都沒到時自動存檔：天數變成可信、照讀檔的規則補記今天、不取消勾選");

            // 自動存檔之後照常睡覺 → 天數加 1 → 晚上的存檔 → 起床：照舊換日，起床那行「遊戲存檔的通知：有」
            s = new DaySim();
            a = Item(TodoItem.KindDaily, "a");
            s.D.Items.Add(a);
            s.D.Items.Add(Item(TodoItem.KindDaily, "b"));
            s.Load(); s.Bind(); s.Poll(); s.Tick(a, true);
            s.AutoSave();
            from = s.Log.Count;
            s.Sleep(); s.NightDone(); s.Day = 48; s.Save(); s.Poll(); s.Wake();
            lines = s.Since(from);
            Check(lines.Count == 3 && lines[0] == "睡覺：第 47 天（每日待辦勾著 1／2 項）"
                  && lines[1] == "第 48 天：每日待辦取消勾選 1 項（結束這一天，上次對照是第 47 天；現在勾著 0／2 項）"
                  && lines[2] == "起床：第 48 天（夜裡結算跑完了；遊戲存檔的通知：有；每日待辦勾著 0／2 項）" && !a.Done,
                  "自動存檔後照常睡覺：晚上的存檔照舊換日，起床那行存檔的通知是「有」");
            from = s.Log.Count;
            s.AutoSave();
            Check(s.Since(from).Count == 0 && !s.T.Night.Saved, "起床後的自動存檔：不動、不寫");

            // 沒收到睡覺的通知：白天的自動存檔不讓起床那行誤記成「遊戲存檔的通知：有」
            s = new DaySim();
            a = Item(TodoItem.KindDaily, "a");
            s.D.Items.Add(a);
            s.Load(); s.Bind(); s.Poll(); s.Tick(a, true);
            s.AutoSave();
            from = s.Log.Count;
            s.Wake();
            lines = s.Since(from);
            Check(lines.Count == 2 && lines[0] == "起床：第 47 天（沒收到睡覺的通知；遊戲存檔的通知：沒有；每日待辦勾著 1／1 項）"
                  && lines[1].StartsWith("[警告] 打開了早上的報告但天數沒變") && a.Done,
                  "沒收到睡覺、白天自動存檔過：起床那行的存檔通知是「沒有」，勾選不動");

            // 不是這一場時自動存檔：天數照樣當成可信，不對照、不寫（TodoMod 只在除錯模式寫一行）
            s = new DaySim { Current = false };
            s.AutoSave();
            Check(s.T.Trusted && s.Log.Count == 0 && !s.T.Night.Saved, "不是這一場時自動存檔：不對照、不寫");
        }

        static string Names(List<TodoItem> items) => string.Join(",", items.Select(i => i.Text));

        /// <summary>分區與排列（TodoList 的 SectionEnd、SectionOf、Move、DeleteSection、SectionProgress）。</summary>
        static void Sections()
        {
            List<TodoItem> List() => new List<TodoItem>
            {
                Item(TodoItem.KindTodo, "a"),                // 0 不屬於任何分區
                Item(TodoItem.KindSection, "S1"),            // 1
                Item(TodoItem.KindTodo, "b", true),          // 2
                Item(TodoItem.KindNote, "n"),                // 3
                Item(TodoItem.KindDaily, "c"),               // 4
                Item(TodoItem.KindSection, "S2"),            // 5
                Item(TodoItem.KindTodo, "d"),                // 6
                Item(TodoItem.KindSection, "S3"),            // 7（空的）
            };
            var l = List();
            Check(TodoList.SectionEnd(l, 1) == 5 && TodoList.SectionEnd(l, 5) == 7 && TodoList.SectionEnd(l, 7) == 8, "分區的結尾");
            Check(TodoList.SectionOf(l, 0) == -1 && TodoList.SectionOf(l, 3) == 1 && TodoList.SectionOf(l, 5) == 5 && TodoList.SectionOf(l, 6) == 5, "項目屬於哪個分區");
            var p1 = TodoList.SectionProgress(l, 1);
            var p3 = TodoList.SectionProgress(l, 7);
            Check(p1 == (1, 2) && p3 == (0, 0), "分區進度：筆記與標題不算，空的分區 0/0");
            Check(TodoList.Progress(l) == (1, 4), "整張的進度不算分區標題");

            // 項目往下搬到另一區（插入點 7＝S3 前面＝S2 的最後）
            Check(TodoList.Move(l, 0, 1, 7) && Names(l) == "S1,b,n,c,S2,d,a,S3", "項目搬進另一區的最後");
            // 項目往上搬
            l = List();
            Check(TodoList.Move(l, 6, 1, 2) && Names(l) == "a,S1,d,b,n,c,S2,S3", "項目往上搬");
            // 放回原處（自己前面、自己後面）＝沒動
            l = List();
            Check(!TodoList.Move(l, 3, 1, 3) && !TodoList.Move(l, 3, 1, 4) && Names(l) == "a,S1,b,n,c,S2,d,S3", "放回原處不算搬動");
            // 整區（S1＋3 項）搬到 S3 前面
            l = List();
            Check(TodoList.Move(l, 1, 4, 7) && Names(l) == "a,S2,d,S1,b,n,c,S3", "整區往下搬");
            // 整區（S2＋1 項）搬到最後
            l = List();
            Check(TodoList.Move(l, 5, 2, 8) && Names(l) == "a,S1,b,n,c,S3,S2,d", "整區搬到最後");
            // 整區往上搬到 S1 前面
            l = List();
            Check(TodoList.Move(l, 7, 1, 1) && Names(l) == "a,S3,S1,b,n,c,S2,d", "整區往上搬");
            Check(!TodoList.Move(l, 0, 1, 99) && !TodoList.Move(l, 7, 2, 0), "超出範圍不搬");

            // 刪分區：只刪標題，項目併到上一區
            l = List();
            var gone = TodoList.DeleteSection(l, 5, true);
            Check(gone.Count == 1 && Names(l) == "a,S1,b,n,c,d,S3" && TodoList.SectionOf(l, 5) == 1, "只刪標題：項目併到上一區");
            // 第一個分區只刪標題：項目變成不屬於任何分區
            l = List();
            TodoList.DeleteSection(l, 1, true);
            Check(Names(l) == "a,b,n,c,S2,d,S3" && TodoList.SectionOf(l, 2) == -1, "第一個分區只刪標題：項目不屬於任何分區");
            // 全部刪除
            l = List();
            gone = TodoList.DeleteSection(l, 1, false);
            Check(gone.Count == 4 && Names(l) == "a,S2,d,S3", "全部刪除：標題與底下的項目");
        }

        /// <summary>擋輸入的規則（InputRules）：按鍵綁定的按下與按住要不要擋、失去焦點後多擋一幀。</summary>
        static void InputRulesCheck()
        {
            int letter = (int)FakeKey.B, right = (int)FakeKey.Mouse1, none = (int)FakeKey.None;
            bool Down(int k, bool typing, bool over) => InputRules.BlockBindingDown(k, typing, over);

            // 按下：鍵盤鍵只看打字中，滑鼠鍵只看游標在懸浮單上（四種狀態都試）
            Check(!Down(letter, false, false) && !Down(letter, false, true) && Down(letter, true, false) && Down(letter, true, true),
                  "按鍵綁定的按下：鍵盤鍵打字中才擋，游標在懸浮單上不管");
            Check(!Down(right, false, false) && Down(right, false, true) && !Down(right, true, false) && Down(right, true, true),
                  "按鍵綁定的按下：滑鼠鍵游標在懸浮單上才擋，打字中不管");
            Check(Down((int)FakeKey.Mouse0, false, true) && Down((int)FakeKey.Mouse6, false, true)
                  && !Down((int)FakeKey.JoystickButton0, false, true) && Down((int)FakeKey.JoystickButton0, true, false)
                  && Down((int)FakeKey.LeftControl, true, false), "滑鼠鍵是 Mouse0～Mouse6，前後的鍵算鍵盤鍵");
            Check(!Down(none, true, true) && !Down(none, false, true) && !Down(none, true, false), "沒有綁（None）不擋");

            // 按住：只有鍵盤鍵在打字中擋，滑鼠鍵不擋（拖東西經過懸浮單時不能被當成放開）
            Check(InputRules.BlockBindingHeld(letter, true) && !InputRules.BlockBindingHeld(letter, false), "按鍵綁定的按住：鍵盤鍵打字中擋");
            Check(!InputRules.BlockBindingHeld(right, true) && !InputRules.BlockBindingHeld(right, false)
                  && !InputRules.BlockBindingHeld((int)FakeKey.Mouse0, true), "按鍵綁定的按住：滑鼠鍵不擋");
            Check(!InputRules.BlockBindingHeld(none, true), "按住：沒有綁（None）不擋");

            // 失去焦點後只多擋一幀
            int last = -100;
            bool Step(int frame, bool focused)
            {
                last = InputRules.LastTypingFrame(frame, focused, last);
                return InputRules.Typing(frame, last);
            }
            Check(!Step(0, false) && !Step(1, false), "一開始沒有打字");
            Check(Step(10, true) && Step(11, true), "輸入框有焦點：打字中");
            Check(Step(12, false), "失去焦點的那一幀：照樣算打字中（多擋一幀）");
            Check(!Step(13, false) && !Step(14, false), "失去焦點後第二幀：放行");
            Check(Step(20, true) && Step(21, false) && !Step(22, false), "再打字、再失去焦點：一樣只多擋一幀");

            // 遊戲的「正在打字」：打字中才改成 true，這一幀按下了滑鼠鍵就不改（點物品離開輸入框的那一下不能被吃掉）
            Check(InputRules.OverrideTextFieldFocused(true, false), "正在打字：打字中、沒按滑鼠 → 改成正在打字");
            Check(!InputRules.OverrideTextFieldFocused(true, true), "正在打字：打字中、這一幀按下滑鼠 → 不改（照遊戲原本的結果）");
            Check(!InputRules.OverrideTextFieldFocused(false, false) && !InputRules.OverrideTextFieldFocused(false, true),
                  "正在打字：沒在打字 → 不改");
        }

        /// <summary>
        /// 讀檔畫面的刪除（SlotOps）：OnDeleteClicked 跑的期間 ShowDialog 的確認委派包成「先刪、再通知」；
        /// 按確認才通知、按取消不通知，不在刪除流程裡的確認框不包，原本的委派丟例外時不通知、例外照樣丟出。
        /// </summary>
        static void SlotDeleteFlow()
        {
            var ops = new SlotOps();
            var deleted = new List<int>();
            int ran = 0;
            Action original = () => ran++;

            // 玩家按刪除 → 確認框 → OnDeleteClicked 結束（暫存清掉）→ 之後玩家按確認
            ops.BeginDelete(4);
            var wrapped = ops.WrapConfirm(original, deleted.Add);
            ops.EndDelete();
            Check(!ReferenceEquals(wrapped, original) && deleted.Count == 0 && ran == 0, "刪除：確認框的委派包好了，還沒按確認不通知");
            wrapped();
            Check(ran == 1 && deleted.SequenceEqual(new[] { 4 }), "刪除：按確認才跑原本的、再通知第 4 槽（槽號在包的時候抓住）");

            // 按取消：包好的委派不會跑
            deleted.Clear();
            ops.BeginDelete(5);
            ops.WrapConfirm(original, deleted.Add);
            ops.EndDelete();
            Check(deleted.Count == 0, "刪除：按取消（委派沒跑）不通知");

            // 不在刪除流程裡的確認框（讀檔、找不到存檔）：原樣
            Check(ReferenceEquals(ops.WrapConfirm(original, deleted.Add), original), "刪除：不在刪除流程裡的確認框不包");
            Check(ops.WrapConfirm(null, deleted.Add) == null, "刪除：沒有委派（只有確定鈕的訊息框）不包");
            ops.BeginDelete(6);
            Check(ops.WrapConfirm(null, deleted.Add) == null, "刪除流程裡沒有委派：照樣是 null");
            ops.EndDelete();

            // 原本的委派丟例外：不通知，例外照樣丟出
            ops.BeginDelete(7);
            var throwing = ops.WrapConfirm(() => throw new InvalidOperationException("遊戲刪不掉"), deleted.Add);
            ops.EndDelete();
            bool thrown = false;
            try { throwing(); }
            catch (InvalidOperationException) { thrown = true; }
            Check(thrown && deleted.Count == 0, "刪除：原本的委派丟例外時不通知、例外照樣丟出");

            // 兩次刪除各抓各的槽號
            ops.BeginDelete(1);
            var w1 = ops.WrapConfirm(original, deleted.Add);
            ops.EndDelete();
            ops.BeginDelete(2);
            var w2 = ops.WrapConfirm(original, deleted.Add);
            ops.EndDelete();
            w2();
            w1();
            Check(deleted.SequenceEqual(new[] { 2, 1 }), "刪除：兩次刪除各自記著自己的槽號");
        }

        /// <summary>
        /// 讀檔畫面的複製（SlotOps）：OnDuplicateClicked 跑的期間，讀檔畫面快取登記的不是來源的槽號剛好一個，那就是新槽號；
        /// 沒收到（複製失敗）不通知，收到兩個以上（遊戲重建存檔清單，把舊槽都重新登記）放棄並回報候選數，
        /// 不在複製流程裡、結束後收到的不算。
        /// </summary>
        static void SlotDuplicateFlow()
        {
            var ops = new SlotOps();

            // 成功：來源本身（讀預覽時登記）不算，只有一個新槽號
            ops.BeginDuplicate(3);
            ops.CacheEntry(3);
            ops.CacheEntry(8);
            Check(ops.EndDuplicate(out int from, out int to, out int n) && from == 3 && to == 8 && n == 1, "複製：只有一個不是來源的槽號（第 3 槽複製成第 8 槽）");

            // 同一個新槽號登記兩次（RegisterSlot 之後重整清單又登記一次）：照樣成功
            ops.BeginDuplicate(3);
            ops.CacheEntry(8);
            ops.CacheEntry(3);
            ops.CacheEntry(8);
            Check(ops.EndDuplicate(out _, out to, out n) && to == 8 && n == 1, "複製：同一個新槽號登記兩次只算一個，照樣成功");

            // 遊戲重建存檔清單：舊槽 1、2（還有來源 3）先被重新登記，再登記新的 9 → 分不出新槽，放棄並回報候選數
            ops.BeginDuplicate(3);
            ops.CacheEntry(1);
            ops.CacheEntry(2);
            ops.CacheEntry(3);
            ops.CacheEntry(9);
            Check(!ops.EndDuplicate(out from, out to, out n) && from == 3 && to == -1 && n == 3, "複製：登記了好幾個槽（1、2、9）＝遊戲重建了清單，放棄、回報 3 個候選");
            ops.BeginDuplicate(3);
            ops.CacheEntry(1);
            ops.CacheEntry(9);
            Check(!ops.EndDuplicate(out _, out _, out n) && n == 2, "複製：兩個候選也放棄（不收第一個、也不收最後一個）");

            // 失敗：只有來源、或什麼都沒收到（候選 0 個，不警告）
            ops.BeginDuplicate(3);
            ops.CacheEntry(3);
            Check(!ops.EndDuplicate(out _, out _, out n) && n == 0, "複製：只收到來源本身＝失敗，不通知");
            ops.BeginDuplicate(5);
            Check(!ops.EndDuplicate(out _, out _, out n) && n == 0, "複製：沒收到新槽號（遊戲在登記前就失敗）不通知");
            ops.BeginDuplicate(5);
            ops.CacheEntry(-1);
            Check(!ops.EndDuplicate(out _, out _, out n) && n == 0, "複製：負的槽號不算");

            // 不在複製流程裡（遊戲存檔時也會登記）：不算，也不留到下一次
            ops.CacheEntry(11);
            ops.BeginDuplicate(2);
            Check(!ops.EndDuplicate(out _, out _, out n) && n == 0, "複製：不在複製流程裡收到的不算");

            // 放棄後的候選不留到下一次
            ops.BeginDuplicate(6);
            ops.CacheEntry(1);
            ops.CacheEntry(2);
            ops.EndDuplicate(out _, out _, out _);
            ops.BeginDuplicate(6);
            ops.CacheEntry(10);
            Check(ops.EndDuplicate(out _, out to, out n) && to == 10 && n == 1, "複製：上一次放棄時的候選清乾淨，這次只有新的 10");

            // 結束後才收到的不算
            ops.BeginDuplicate(4);
            ops.CacheEntry(12);
            Check(ops.EndDuplicate(out _, out int to2, out _) && to2 == 12, "複製：第 4 槽複製成第 12 槽");
            ops.CacheEntry(13);
            Check(!ops.EndDuplicate(out _, out _, out n) && n == 0, "複製：結束後才收到的不算、不會再通知一次");
            ops.BeginDuplicate(4);
            Check(!ops.EndDuplicate(out _, out _, out n) && n == 0, "複製：上一次結束後收到的不留到下一次");
        }

        /// <summary>
        /// 輸入框「剛好打了一個換行」的判斷（EditRules.InsertedNewlineAt，TodoPanel.Rows 用同一份）：沒選取時插入、選取一段或全部後換成換行都算，
        /// 一併回傳被換掉的原文；結束編輯時換回去（EditRules.UndoEnter），選取的字保留、結果就是按 Enter 之前的原文。
        /// 換行選 Shift+Enter 時，算了而且 Enter 按著才結束編輯。TMP 的貼上與輸入法送字都是一個字一個字觸發，遊戲裡不會一次多好幾個字；
        /// 多字的那幾項是防禦性的。
        /// </summary>
        static void EditRulesCheck()
        {
            int At(string before, string after) => EditRules.InsertedNewlineAt(before, after, out _);
            Eq(At("ab", "a\nb"), 1, "沒選取時在中間插入換行");
            Eq(At("ab", "ab\n"), 2, "沒選取時在結尾插入換行");
            Eq(At("", "\n"), 0, "空的輸入框按 Enter");
            Eq(At("abcd", "a\nd"), 1, "選取一段（bc）後按 Enter：那段換成換行");
            Eq(At("ab", "a\n"), 1, "選取結尾的一個字後按 Enter");
            Eq(At("abc", "\n"), 0, "選取全部後按 Enter");
            Eq(At("a\nb", "a\n"), 1, "選取的那段裡有換行（\\nb）也認得");
            Eq(At("x\ny", "x\n\n"), 2, "選取換行後面的字後按 Enter");
            Eq(At("a\n", "a\n\n"), 2, "在換行後面再打一個換行：位置和以前的判斷相同（最後面那個）");
            Eq(At("ab", "a\vb"), 1, "Shift+Enter 的 \\v 也找得到（呼叫端再看是不是 \\n）");
            Eq(At("ab", "a你b"), -1, "輸入法送一個字：不是換行");
            Eq(At("ab", "a你好b"), -1, "一次多好幾個字（防禦性；遊戲裡一個字一個字進來）：不算");
            Eq(At("abc", "a你好c"), -1, "選取後一次換成好幾個字（防禦性）：不算");
            Eq(At("ab", "a\nxb"), -1, "一次多了含換行的好幾個字（防禦性）：不算");
            Eq(At("abc", "a\nx\nc"), -1, "選取後一次換成含換行的好幾個字（防禦性）：不算");
            Eq(At("abc", "a\n\nc"), -1, "選取後一次換成兩個換行（防禦性）：不算");
            Eq(At("ab", "ab"), -1, "沒變");
            Eq(At("abc", "ac"), -1, "刪字");
            Eq(At(null, "\n"), 0, "原本是 null");
            Eq(At("ab", null), -1, "新的是 null");

            // 被換掉的原文與換回去（選取的字保留：結果就是按 Enter 之前的原文）
            void Keep(string before, string after, string wantReplaced, string what)
            {
                int at = EditRules.InsertedNewlineAt(before, after, out var replaced);
                Eq(replaced, wantReplaced, $"{what}：被換掉的原文");
                Eq(EditRules.UndoEnter(after, at, replaced), before, $"{what}：換回去是原文");
            }
            Keep("ab", "a\nb", "", "沒選取時按 Enter");
            Keep("", "\n", "", "空的輸入框按 Enter");
            Keep("abcd", "a\nd", "bc", "選取一段後按 Enter");
            Keep("週六前備好房租", "週六\n房租", "前備好", "選取中文的一段後按 Enter");
            Keep("abc", "\n", "abc", "選取全部後按 Enter");
            Keep("a\nb", "a\n", "\nb", "選取的那段裡有換行");
            Keep("a\n", "a\n\n", "", "在換行後面再打一個換行");
            EditRules.InsertedNewlineAt("ab", "a你b", out var none);
            Check(none == null, "不是換行時被換掉的原文是 null");
            // 判斷成按了 Enter 之後、結束編輯之前又進來別的字：只換回那一處，後面的字留著
            Eq(EditRules.UndoEnter("a\nX", 1, "bc"), "abcX", "abc 選取 bc 按 Enter 後又進來 X：bc 換回去、X 照樣留著（只換那一處）");
            Eq(EditRules.UndoEnter("abc", 1, "x"), "abc", "那個位置不是換行：原樣");
            Eq(EditRules.UndoEnter("a\n", 5, ""), "a\n", "位置超出範圍：原樣");
            Eq(EditRules.UndoEnter("a\n", -1, ""), "a\n", "沒有 Enter（-1）：原樣");
            Eq(EditRules.UndoEnter(null, 0, "x"), "", "內容是 null：空字串");

            // 分區名稱：插入的換行算不算按了 Enter（EditRules.SectionEnter）。取代了選取的字、Enter 沒按著＝貼上，不算
            Check(EditRules.SectionEnter(0, "舊", true), "分區：全選後按 Enter（Enter 按著）：算，選取的字保留");
            Check(!EditRules.SectionEnter(0, "舊", false), "分區：全選後貼上以換行開頭的字（Enter 沒按著）：不算");
            Check(EditRules.SectionEnter(1, "", false), "分區：沒選取時貼上換行：算（和 2.2.1 一樣，拿掉換行）");
            Check(EditRules.SectionEnter(1, "", true), "分區：沒選取時按 Enter：算");
            Check(!EditRules.SectionEnter(-1, null, true) && !EditRules.SectionEnter(-1, null, false), "分區：沒插入剛好一個換行（-1）：不算");
            // 整段走一次：全選「舊」貼上「\n新」，第一個字（換行）進來時判斷；不算的話結束時照分區名稱的規則（換行換成空白、去頭尾空白）
            {
                int at = EditRules.InsertedNewlineAt("舊", "\n", out var replaced);
                bool enter = EditRules.SectionEnter(at, replaced, false);
                var fin = EditRules.UndoEnter("\n新", enter ? at : -1, enter ? replaced : null);
                Eq(fin.Replace('\n', ' ').Trim(), "新", "分區：全選「舊」貼上「\\n新」：結果是「新」，舊名稱沒被加回來");
                enter = EditRules.SectionEnter(at, replaced, true);
                Eq(EditRules.UndoEnter("\n", enter ? at : -1, enter ? replaced : null), "舊", "分區：全選「舊」按 Enter：名稱保留「舊」");
            }
        }

        /// <summary>
        /// log 裡的例外訊息去掉玩家的路徑（LogPaths.Hide，2.2.2 起，照視窗分頁 2.8.1 的 Rules.HidePaths 與它的測試）：存檔資料夾兩種斜線、
        /// 不分大小寫都換成代稱，其他路徑裡的使用者資料夾用正規式換掉。
        /// </summary>
        static void LogPathsTest()
        {
            const string root = "C:/Users/Bob Lee/AppData/LocalLow/Questing Goose Studio/Probably Stolen";
            const string save = LogPaths.SaveFolderAlias, user = LogPaths.UserFolderAlias;
            Eq(LogPaths.Hide(@"Sharing violation on path C:\Users\Bob Lee\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModData\dbfoxtw_todo\slot_132.json", root),
               $@"Sharing violation on path {save}\ModData\dbfoxtw_todo\slot_132.json", "存檔資料夾：例外訊息是反斜線、Unity 給的是正斜線");
            Eq(LogPaths.Hide("Could not find C:/Users/Bob Lee/AppData/LocalLow/Questing Goose Studio/Probably Stolen/ModData/x.json", root),
               $"Could not find {save}/ModData/x.json", "存檔資料夾：正斜線");
            Eq(LogPaths.Hide(@"path c:\USERS\bob lee\appdata\locallow\questing goose studio\PROBABLY STOLEN\ModData\a", root),
               $@"path {save}\ModData\a", "存檔資料夾：大小寫不同");
            Eq(LogPaths.Hide(@"Access to the path ""C:/Users/Bob Lee/AppData/LocalLow/Questing Goose Studio/Probably Stolen\ModData\dbfoxtw_todo"" is denied.", root),
               $@"Access to the path ""{save}\ModData\dbfoxtw_todo"" is denied.", "存檔資料夾：Path.Combine 接出來混著兩種斜線");
            Eq(LogPaths.Hide(@"Sharing violation on path C:\Users\Bob Lee\Desktop\x.json", root),
               $@"Sharing violation on path {user}\Desktop\x.json", "存檔資料夾以外：使用者資料夾換成代稱");
            Eq(LogPaths.Hide(@"Access to the path 'd:/users/Alice/x' is denied.", null),
               $"Access to the path '{user}/x' is denied.", "沒給存檔資料夾：照樣換使用者資料夾（正斜線、小寫）");
            Eq(LogPaths.Hide(@"Access to the path ""C:\Users\Alice"" is denied.", null),
               $@"Access to the path ""{user}"" is denied.", "路徑停在使用者資料夾本身：名稱到引號為止");
            Eq(LogPaths.Hide(@"a C:\Users\Bob Lee\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModData\s.json b C:\Users\Bob Lee\Documents\t.txt", root),
               $@"a {save}\ModData\s.json b {user}\Documents\t.txt", "存檔資料夾在使用者資料夾底下：先換存檔資料夾，其他的換使用者資料夾");
            Eq(LogPaths.Hide("Unexpected character encountered while parsing value: n. Path '', line 1, position 2.", root),
               "Unexpected character encountered while parsing value: n. Path '', line 1, position 2.", "沒有路徑的訊息原樣");
            Eq(LogPaths.Hide("寫入 slot_9.json 失敗：磁碟滿了", root), "寫入 slot_9.json 失敗：磁碟滿了", "中文訊息、ModData 裡的相對路徑原樣");
            Eq(LogPaths.Hide((string)null, root), "沒有訊息", "null 的訊息");
            Eq(LogPaths.Hide("", root), "沒有訊息", "空的訊息");
            Eq(LogPaths.Hide("x", ""), "x", "存檔資料夾是空字串：不換");
            Eq(LogPaths.Hide(@"on path C:\Users\Bob Lee\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModData\a", root + "/"),
               $@"on path {save}\ModData\a", "存檔資料夾結尾多一條斜線也認得");
            Eq(LogPaths.Hide(@"on path C:\Users\Bob.Lee(1)\AppData\LocalLow\Q\P\ModData\a", "C:/Users/Bob.Lee(1)/AppData/LocalLow/Q/P"),
               $@"on path {save}\ModData\a", "存檔資料夾裡有正規式的特殊字元：照字面比對");
            // 不含括號的例子：有括號時就算沒有 Regex.Escape，(1) 變成群組也比不到 (，那項會一直過
            Check(!LogPaths.Hide(@"on path C:\Users\BobXLee\AppData\LocalLow\Q\P\ModData\a", "C:/Users/Bob.Lee/AppData/LocalLow/Q/P").Contains(save),
                "存檔資料夾的 . 不當成任意字元");
            Eq(LogPaths.Hide(@"on path C:\Users\Bob Lee\AppData\LocalLow\Questing Goose Studio\Probably Stolen Demo\x.json", root),
               $@"on path {user}\AppData\LocalLow\Questing Goose Studio\Probably Stolen Demo\x.json", "存檔資料夾後面接著別的字（Probably Stolen Demo）：不當成存檔資料夾，只換使用者資料夾");
            Eq(LogPaths.Hide(@"on path C:\Users\Bob Lee\AppData\LocalLow\Questing Goose Studio\Probably Stolen", root),
               "on path " + save, "存檔資料夾在訊息結尾");
            Eq(LogPaths.Hide(@"Access to the path 'C:\Users\Bob Lee\AppData\LocalLow\Questing Goose Studio\Probably Stolen' is denied.", root),
               $"Access to the path '{save}' is denied.", "存檔資料夾後面接引號");
            Eq(LogPaths.Hide(@"on path \\srv\home\bob\Probably Stolen\ModData\a", "//srv/home/bob/Probably Stolen"),
               $@"on path {save}\ModData\a", "UNC 路徑的存檔資料夾（開頭兩條斜線）");
            // 整個例外（型別、訊息、堆疊）與沒給存檔資料夾時用 SaveRoot
            var old = LogPaths.SaveRoot;
            try
            {
                LogPaths.SaveRoot = root;
                var ex = new IOException(@"Sharing violation on path C:\Users\Bob Lee\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModData\dbfoxtw_todo\slot_9.json");
                var shown = LogPaths.Hide(ex);
                Check(shown.StartsWith("System.IO.IOException: Sharing violation on path " + save, StringComparison.Ordinal) && !shown.Contains("Bob"),
                      $"整個例外：型別留著、路徑換成代稱（實際「{shown}」）");
                Eq(LogPaths.Hide((Exception)null), "沒有訊息", "例外是 null");
                Eq(LogPaths.Hide(@"on C:\Users\Bob Lee\AppData\LocalLow\Questing Goose Studio\Probably Stolen\a"), $@"on {save}\a", "只給訊息時用 SaveRoot");
                // TodoStore 的 log 也經過它：寫檔失敗的訊息不帶使用者名稱
                var log = new ListLog();
                var store = new TodoStore(new ThrowFiles(@"C:\Users\Bob Lee\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModData\dbfoxtw_todo\slot_3.json"), log);
                Check(!store.Save(new SlotData { Slot = 3, RunId = "r" }) && log.Lines.Count > 0 && log.Lines.All(l => !l.Contains("Bob"))
                      && log.Lines.Any(l => l.Contains(save + @"\ModData")), "TodoStore 寫檔失敗：log 不帶使用者名稱，存檔資料夾換成代稱");
            }
            finally { LogPaths.SaveRoot = old; }
        }

        /// <summary>寫檔一律丟含完整路徑的 IO 例外（Mono 的例外訊息那樣），讀檔都是沒有檔案。</summary>
        sealed class ThrowFiles : IDataFiles
        {
            readonly string _full;
            public ThrowFiles(string full) => _full = full;
            public bool Exists(string path) => false;
            public string Read(string path) => null;
            public void Write(string path, string text) => throw new IOException($"Sharing violation on path {_full}");
            public byte[] ReadBytes(string path) => null;
            public void WriteBytes(string path, byte[] bytes) => throw new IOException($"Sharing violation on path {_full}");
            public bool Delete(string path) => false;
        }

        /// <summary>
        /// 原始碼裡把例外寫進 log 的地方都經過 LogPaths.Hide（照視窗分頁的 HidePathsSourceTest）：.Message 一律包在 LogPaths.Hide( 裡、
        /// 不直接印整個例外（{e}、e.ToString()）；TodoStore 的 log 只走 Info／Warn／Err（整行經過 LogPaths.Hide）。比對前先拿掉整行的註解。
        /// </summary>
        static void LogPathsSourceTest()
        {
            var root = FindModRoot();
            Check(root != null, "找得到 mod 的資料夾，裡面有 mod/src");
            if (root == null) return;
            string Read(string file) => string.Join("\n", File.ReadAllText(file).Replace("\r\n", "\n")
                .Split('\n').Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
            int files = 0;
            foreach (var file in Directory.GetFiles(Path.Combine(root, "mod", "src"), "*.cs"))
            {
                var name = Path.GetFileName(file);
                if (name == "LogPaths.cs") continue;
                var src = Read(file);
                files++;
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(src, @"\b\w+\.Message\b"))
                {
                    if (name == "TodoStore.cs") continue; // TodoStore 整行經過 Info／Warn／Err，下面另外查
                    const string wrap = "LogPaths.Hide(";
                    int s = Math.Max(0, m.Index - wrap.Length);
                    Check(src.Substring(s, m.Index - s) == wrap, $"{name}：{m.Value} 經過 LogPaths.Hide（位置 {m.Index}）");
                }
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(src, @"\{(e|e2|ex|be|inner)\}|\b(e|e2|ex|be|inner)\.ToString\(\)"))
                    Check(false, $"{name}：不直接印整個例外（{m.Value}，位置 {m.Index}），改用 LogPaths.Hide(e)");
            }
            Check(files > 20, $"掃過 mod/src 的程式檔（{files} 個）");
            var store = Read(Path.Combine(root, "mod", "src", "TodoStore.cs"));
            int direct = System.Text.RegularExpressions.Regex.Matches(store, @"_log\.(Msg|Warning|Error)\(").Count;
            Eq(direct, 3, "TodoStore.cs：直接寫 _log 的只有 Info／Warn／Err 三個");
            Check(store.Contains("void Info(string s) => _log.Msg(LogPaths.Hide(s));") && store.Contains("void Warn(string s) => _log.Warning(LogPaths.Hide(s));")
                  && store.Contains("void Err(string s) => _log.Error(LogPaths.Hide(s));"), "TodoStore.cs：Info／Warn／Err 整行經過 LogPaths.Hide");
            var mod = Read(Path.Combine(root, "mod", "src", "TodoMod.cs"));
            Check(mod.Contains("LogPaths.SaveRoot = Application.persistentDataPath;"), "TodoMod.Init：存檔資料夾交給 LogPaths");
            Check(!Read(Path.Combine(root, "mod", "src", "LogPaths.cs")).Contains("Environment.") && !Read(Path.Combine(root, "mod", "src", "LogPaths.cs")).Contains("RegexOptions.Compiled"),
                  "LogPaths：不用 System.Environment、正規式不用 Compiled");
        }

        /// <summary>mod 的資料夾（裡面有 mod/src/TodoStore.cs）：從執行檔與目前的資料夾往上找（私人 repo 與公開 repo 都一樣）。</summary>
        static string FindModRoot()
        {
            foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
                    if (File.Exists(Path.Combine(d.FullName, "mod", "src", "TodoStore.cs"))) return d.FullName;
            return null;
        }

        static void Eq<T>(T actual, T expected, string what) =>
            Check(EqualityComparer<T>.Default.Equals(actual, expected), $"{what}（實際：{actual}，應該是：{expected}）");

        /// <summary>
        /// 介面字串（2.1.0 起在 Localization\*.csv）：資料夾裡每份 csv（en、zh、zh-Hant 一定要有，另有 6 種翻譯）的 key 和 en 一樣
        /// （單複數組照各語言的字形：en、de、fr、es 有 one、other，ru、pl 有 one、few、many，中文、日文只有 other）、
        /// 佔位符和 en 一樣（單複數組的字形和 en 的 .other 比）；符號與按鍵名不進 csv；英文的單複數照 2.1.0 定稿的字；
        /// 幾條手寫繁中、簡中照 2.0.0 的原字。8 種語言齊不齊、缺字由根目錄的 tools/locale_check.py 查。
        /// </summary>
        static void StringsTest()
        {
            var tables = LocTables();
            Check(tables.ContainsKey("en") && tables.ContainsKey("zh") && tables.ContainsKey("zh-Hant"), "有 en、zh、zh-Hant 三份");
            if (!tables.TryGetValue("en", out var en) || !tables.TryGetValue("zh", out var zh) || !tables.TryGetValue("zh-Hant", out var hant)) return;
            string[] plurals = { "delete_section_ask", "more_items" };
            // 把單複數組的字形換成 base 再比：四個字形（one、few、many、other）都要拿掉，ru、pl 的 few、many 才對得到 base、
            // 下面的佔位符比對才不會整組跳過；資料夾裡每份 csv（含 6 種翻譯）都和 en 比
            string[] suffixes = { "one", "few", "many", "other" };
            string Base(string k)
            {
                foreach (var s in suffixes)
                    if (k.Length > s.Length + 1 && k.EndsWith("." + s, StringComparison.Ordinal)) return k.Substring(0, k.Length - s.Length - 1);
                return k;
            }
            string Keys(Dictionary<string, string> t) => string.Join(",", t.Keys.Select(Base).Distinct().OrderBy(k => k, StringComparer.Ordinal));
            foreach (var (lang, t) in tables)
                if (lang != "en") Eq(Keys(t), Keys(en), $"{lang} 的 key 和英文一樣");
            // 每個語言該有的字形照 LocPick.PluralCategory 實際會查的（0～200 涵蓋各規則的全部字形）：少了 Loc.Plural 取不到字、多了多半是寫錯語言
            string Forms(string lang) => string.Join("、", suffixes.Where(s => Enumerable.Range(0, 201).Any(n => LocPick.PluralCategory(lang, n) == s)));
            foreach (var p in plurals)
            {
                Check(en.ContainsKey(p + ".one") && en.ContainsKey(p + ".other") && !en.ContainsKey(p), $"英文的 {p} 有 one、other");
                foreach (var (lang, t) in tables)
                    Eq(string.Join("、", suffixes.Where(s => t.ContainsKey(p + "." + s))) + (t.ContainsKey(p) ? "＋沒有字形的 base" : ""), Forms(lang),
                        $"{lang} 的 {p} 的字形");
            }
            // 佔位符：單複數組的每個字形都和 en 的 .other 比（和 tools/locale_check.py 一樣），其他照同一個 key
            static string Holes(string s) => string.Join(",", System.Text.RegularExpressions.Regex.Matches(s, @"\{\d+\}").Select(m => m.Value).OrderBy(x => x));
            foreach (var (lang, t) in tables)
                foreach (var (k, v) in t)
                {
                    var enKey = Base(k) != k ? Base(k) + ".other" : k;
                    if (en.TryGetValue(enKey, out var ev)) Eq(Holes(v), Holes(ev), $"{lang} 的 {k} 佔位符和英文的 {enKey} 一樣");
                }
            // 符號與按鍵名不分語言、留在程式裡
            foreach (var (lang, t) in tables)
                Check(!t.Values.Any(v => v == "×" || v == "Enter" || v == "Shift+Enter"), $"{lang} 沒有放 ×、Enter、Shift+Enter");
            // 2.1.0 定稿的字（英文的單複數、簡繁中）
            Eq(en.GetValueOrDefault("delete_section_ask.one"), "{0} still has {1} item.", "英文刪除分區的確認（1 項）");
            Eq(en.GetValueOrDefault("delete_section_ask.other"), "{0} still has {1} items.", "英文刪除分區的確認（其他）");
            Eq(zh.GetValueOrDefault("delete_section_ask.other"), "{0}里还有 {1} 项。", "簡中刪除分區的確認");
            Eq(hant.GetValueOrDefault("delete_section_ask.other"), "{0}裡還有 {1} 項。", "繁中刪除分區的確認");
            Eq(en.GetValueOrDefault("more_items.one"), "+{0} item", "英文拖分區的項數（1 項）");
            Eq(en.GetValueOrDefault("more_items.other"), "+{0} items", "英文拖分區的項數（其他）");
            Eq(zh.GetValueOrDefault("more_items.other"), "＋{0} 项", "簡中拖分區的項數");
            Eq(hant.GetValueOrDefault("more_items.other"), "＋{0} 項", "繁中拖分區的項數");
            // 2.0.0 的原字（搬進 csv 時一字不改）
            Eq(en.GetValueOrDefault("title"), "To-do", "英文標題");
            Eq(hant.GetValueOrDefault("title"), "待辦", "繁中標題");
            Eq(zh.GetValueOrDefault("title"), "待办", "簡中標題");
            Eq(en.GetValueOrDefault("empty"), "Nothing here yet.\nAdd a to-do or a note above.", "英文空清單的提示（\\n 換成換行）");
            Eq(hant.GetValueOrDefault("key_bind"), "切換簡易待辦顯示", "繁中按鍵綁定那列的名稱");
            Eq(hant.GetValueOrDefault("key_mode_tip"), "上面簡易待辦的鍵按下時做什麼。\n摺疊／展開＝只留標題列，和標題列最右邊的箭頭一樣。\n隱藏／顯示＝整張藏起來，再按一次鍵就會出現。",
                "繁中鍵的作用的說明（\\n 換成換行）");
            Eq(en.GetValueOrDefault("quote"), "“{0}”", "英文的引號");
            Eq(hant.GetValueOrDefault("quote"), "「{0}」", "繁中的引號");
            Eq(LocPick.Format(en.GetValueOrDefault("delete_section_ask.other"), new object[] { LocPick.Format(en["quote"], new object[] { "A{0}" }), 3 }),
                "“A{0}” still has 3 items.", "分區名稱有大括號也照字面代入");
        }

        /// <summary>
        /// Loc 的挑法（LocPick，照視窗分頁）：最長字串模式在西文裡挑最寬的（多行比各行寬度的總和、同寬照 en、de、fr、es、ru、pl 取前面的、
        /// 不在西文清單的不看、全沒有回傳 null）；中文時要三個條件都成立才用 zh-Hant；單複數的字形（CLDR 的整數規則）；
        /// Format 照遊戲的 GetLocalized。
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

            // 單複數的字形（CLDR 的整數規則，照各語言的文法分）
            void Cat(string lang, int n, string want) => Eq(LocPick.PluralCategory(lang, n), want, $"{lang ?? "null"} 的 {n}");
            Cat("en", 0, "other");
            Cat("en", 1, "one");
            Cat("en", 2, "other");
            Cat("fr", 0, "one");
            Cat("fr", 1, "one");
            Cat("fr", 2, "other");
            Cat("ru", 1, "one");
            Cat("ru", 2, "few");
            Cat("ru", 4, "few");
            Cat("ru", 5, "many");
            Cat("ru", 11, "many");
            Cat("ru", 12, "many");
            Cat("ru", 14, "many");
            Cat("ru", 21, "one");
            Cat("ru", 22, "few");
            Cat("ru", 25, "many");
            Cat("ru", 101, "one");
            Cat("ru", 111, "many");
            Cat("ru", 112, "many");
            Cat("pl", 1, "one");
            Cat("pl", 2, "few");
            Cat("pl", 4, "few");
            Cat("pl", 5, "many");
            Cat("pl", 12, "many");
            Cat("pl", 22, "few");
            Cat("pl", 25, "many");
            Cat("pl", 112, "many");
            Cat("ja", 1, "other");
            Cat("zh", 1, "other");
            Cat("zh-Hant", 1, "other");
            Cat(null, 1, "other");
            Cat("", 1, "other");
            Eq(LocPick.PluralKey("saved", "few"), "saved.few", "單複數組的 key");
            Eq(LocPick.PluralKey("more_items", LocPick.PluralCategory("en", 1)), "more_items.one", "英文 1 項查 more_items.one");

            Eq(LocPick.Format("{0} of {1}", new object[] { 1, 3 }), "1 of 3", "有參數就代入");
            Eq(LocPick.Format("Keep {braces}", new object[0]), "Keep {braces}", "沒有參數不格式化（大括號原樣）");
            Eq(LocPick.Format("Keep {braces}", null), "Keep {braces}", "參數是 null 也不格式化");
            Eq(LocPick.Format("Bad {0", new object[] { 1 }), "Bad {0", "格式寫壞了回傳原字串");
            Eq(LocPick.Format(null, new object[] { 1 }), null, "沒有文字回傳 null");
        }

        /// <summary>讀 Localization\*.csv（照檔名，不分大小寫，和遊戲的 LoadedMod.Localization 一樣）；找不到資料夾時記一項失敗、回傳空的。</summary>
        static Dictionary<string, Dictionary<string, string>> LocTables()
        {
            var tables = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            var dir = FindLocalizationDir();
            Check(dir != null, "找得到 Localization（public/Localization 或 Localization）");
            if (dir == null) return tables;
            foreach (var path in Directory.GetFiles(dir, "*.csv").OrderBy(p => p, StringComparer.Ordinal))
                tables[Path.GetFileNameWithoutExtension(path)] = ReadCsv(path);
            return tables;
        }

        static string FindLocalizationDir()
        {
            foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
                {
                    if (!Directory.Exists(Path.Combine(d.FullName, "mod", "verify"))) continue;
                    foreach (var p in new[] { Path.Combine(d.FullName, "public", "Localization"), Path.Combine(d.FullName, "Localization") })
                        if (File.Exists(Path.Combine(p, "en.csv"))) return p;
                }
            return null;
        }

        /// <summary>
        /// 照遊戲的 ModLoader 讀 Localization\*.csv（照視窗分頁的 verify）：空白行與 # 開頭的行略過；key 是第一個逗號之前（去空白）；
        /// 值（ParseCsvValue）去頭尾空白、頭尾都是 " 就拿掉並把 "" 換成 "，字面的 \n 換成換行。重複的 key、沒有逗號、空 key 算失敗。
        /// </summary>
        static Dictionary<string, string> ReadCsv(string path)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            int lineNo = 0;
            foreach (var line in File.ReadAllLines(path, Encoding.UTF8))
            {
                lineNo++;
                if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#")) continue;
                int comma = line.IndexOf(',');
                if (comma < 0) { Check(false, $"{Path.GetFileName(path)} 第 {lineNo} 行沒有逗號"); continue; }
                var key = line.Substring(0, comma).Trim();
                if (key.Length == 0) { Check(false, $"{Path.GetFileName(path)} 第 {lineNo} 行的 key 是空的"); continue; }
                Check(!d.ContainsKey(key), $"{Path.GetFileName(path)} 的 {key} 沒有重複");
                var v = line.Substring(comma + 1).Trim();
                if (v.Length >= 2 && v.StartsWith("\"") && v.EndsWith("\"")) v = v.Substring(1, v.Length - 2).Replace("\"\"", "\"");
                d[key] = v.Replace("\\n", "\n");
            }
            return d;
        }
    }
}
