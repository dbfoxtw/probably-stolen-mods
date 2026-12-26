using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace ProbablyStolenWindowTabs.Verify
{
    /// <summary>
    /// 離線測試（不用開遊戲）：合併、拆開、重排、分頁名稱的編號跟著箱子與預告分頁的名稱、
    /// 分頁條的排法（多排時下排拉長）與插入位置、打開時用不用這組的位置、
    /// 切頁鍵的寫法（含滑鼠側鍵）、切到哪頁與設定欄的文字（2.5.0 起在 Localization\*.csv）、
    /// 介面字串挑語言（LocPick：最長字串模式、中文時用不用 zh-Hant）、讀檔後失效的編號、
    /// 資料檔（含編號、舊版格式、Demo 版 System.Text.Json 寫的檔；讀寫函式用記憶體代替 ModHelper）、
    /// 鎖住整組（2.6.0 起，各種拖法的結果、鏈條小分頁的排法與插入位置、資料檔的 locked）、鍵名含逗號不收、
    /// 拖視窗時變透明（2.7.0 起，什麼時候變、alpha 怎麼算、恢復時還不還原，設定與恢復時機讀原始碼查）、
    /// 物品直接放進分頁（2.8.0 起，能不能放、出不出提示框、放開時放不放、每個物品跳不跳過，設定與接法讀原始碼查）、
    /// 分頁條放左邊與放上面時鎖住的新排法（2.8.0 起，排法、插入位置、範圍、夾住、設定）、
    /// 2.8.1 的修正（拖走目前那頁時跳過不在店裡的、併到只剩一頁在店裡的組時開新組、甩一下也記住組的位置、
    /// 讀不了分頁檔時不覆寫、寫入失敗後重試、.bad 備份寫不進去時當成讀不了；審查後：讀檔後丟失效編號用讀檔那一刻的計數器、
    /// 換槽時丟掉寫不進去的改動、接下來那頁打不開就試下一個；GPT 發布審查後，讀回 null 時用檔案清單確認檔案在不在、
    /// 讀寫失敗的訊息去掉玩家的路徑）、2.9.0 的鎖住時固定分頁順序與讀檔的 log 摘要。
    /// 任何一項失敗就回傳非 0。執行：dotnet run --project mod\verify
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

        static void Seq(IEnumerable<int> actual, IEnumerable<int> expected, string what) =>
            Check(actual != null && actual.SequenceEqual(expected), $"{what}：預期 [{string.Join(",", expected)}]，實際 [{(actual == null ? "null" : string.Join(",", actual))}]");

        static int Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            MergeTest();
            DetachTest();
            NextAliveTest();
            ReorderTest();
            LabelsTest();
            NumberTest();
            LayoutTest();
            LiftedReorderTest();
            PositionTest();
            MultiSelectTest();
            HotkeyTest();
            CommaKeyTest();
            SwitchOrderTest();
            LockRulesTest();
            KeepOrderRulesTest();
            KeepOrderSourceTest();
            FadeRulesTest();
            FadeSourceTest();
            DropRulesTest();
            DropSourceTest();
            LockRecordTest();
            NewGroupTest();
            ChainLayoutTest();
            TopChainFixedTest();
            LeftLayoutTest();
            SideSettingTest();
            LeftWidthTest();
            StringsTest();
            LocPickTest();
            StaleTest();
            LoadSummaryTest();
            StoreTest();
            RetryGateTest();
            HidePathsTest();
            StoreConfirmTest();
            HidePathsSourceTest();
            FixSourceTest();
            StripShownTest();
            LabelMemoTest();
            StripReuseSourceTest();
            LockStoreTest();
            DemoFileTest();
            DateStringTest();
            Console.WriteLine($"離線測試：{_pass} 項通過、{_fail} 項失敗");
            return _fail == 0 ? 0 : 1;
        }

        static TabRecord Rec(params int[][] groups)
        {
            var r = new TabRecord { Slot = 1, RunId = "run" };
            foreach (var g in groups) r.Groups.Add(new TabGroup { Members = g.ToList(), Active = g[0], X = g[0], Y = -g[0] });
            return r;
        }

        static void MergeTest()
        {
            // 兩個獨立的視窗合併：用目標開一組新的，位置是目標視窗的，拖過來的變目前那頁
            var r = Rec();
            var g = r.Merge(new[] { 2 }, 2, 1, null, 10, 20, out var src);
            Seq(g.Members, new[] { 1, 2 }, "兩個獨立視窗合併");
            Eq(g.Active, 2, "拖過來的變目前那頁");
            Eq((g.X, g.Y), (10f, 20f), "位置用目標視窗的");
            Eq(src.Count, 0, "拖的是獨立視窗，沒有要收拾的組");
            Eq(r.Groups.Count, 1, "多了一組");

            // 拖到已經有組的標題列：加在最後，位置不變
            g = r.Merge(new[] { 3 }, 3, 2, null, 99, 99, out _);
            Seq(g.Members, new[] { 1, 2, 3 }, "加在最後");
            Eq((g.X, g.Y), (10f, 20f), "已經有組時位置不變");
            Eq(r.Groups.Count, 1, "還是一組");

            // 拖到分頁條中間：插在指定的分頁前面
            g = r.Merge(new[] { 4 }, 4, 1, 2, 0, 0, out _);
            Seq(g.Members, new[] { 1, 4, 2, 3 }, "插在 2 前面");
            Eq(g.Active, 4, "插進去的變目前那頁");

            // 整組併過去（拖標題列）：照原本的順序整段插進去，目前那頁是拖的那個視窗
            r = Rec(new[] { 1, 2 }, new[] { 5, 6, 7 });
            r.Groups[1].Active = 6;
            g = r.Merge(new[] { 5, 6, 7 }, 6, 2, null, 0, 0, out src);
            Seq(g.Members, new[] { 1, 2, 5, 6, 7 }, "整組併到最後");
            Eq(g.Active, 6, "整組併過去時目前那頁是拖的那個");
            Eq(r.Groups.Count, 1, "被併的組不見了");
            Eq(src.Count, 1, "被併的組要收拾");
            Check(src[0].Dissolved && src[0].Remaining.Count == 0, "被併的組整個拿走、解散");

            // 從一組拖一頁到另一組：原本那組少一頁；拖走的是目前那頁時改看右邊那頁
            r = Rec(new[] { 1, 2, 3 }, new[] { 8, 9 });
            r.Groups[0].Active = 2;
            g = r.Merge(new[] { 2 }, 2, 9, null, 0, 0, out src);
            Seq(g.Members, new[] { 8, 9, 2 }, "移到另一組");
            Seq(r.Groups[0].Members, new[] { 1, 3 }, "原本那組少一頁");
            Check(src[0].ActiveMoved && src[0].NewActive == 3 && !src[0].Dissolved, "原本那組改看右邊那頁（3）");
            Eq((src[0].X, src[0].Y), (1f, -1f), "原本那組的位置傳回來");

            // 拖走最右邊的目前那頁：改看左邊
            r = Rec(new[] { 1, 2, 3 }, new[] { 8, 9 });
            r.Groups[0].Active = 3;
            r.Merge(new[] { 3 }, 3, 8, null, 0, 0, out src);
            Eq(src[0].NewActive, 2, "最右邊被拖走時改看左邊那頁");

            // 拖走沒在看的那頁：原本那組的目前那頁不變
            r = Rec(new[] { 1, 2, 3 }, new[] { 8, 9 });
            r.Merge(new[] { 3 }, 3, 8, null, 0, 0, out src);
            Check(!src[0].ActiveMoved && src[0].NewActive == 1, "拖走沒在看的頁，目前那頁不變");

            // 原本那組只剩一頁：解散
            r = Rec(new[] { 1, 2 }, new[] { 8, 9 });
            r.Merge(new[] { 1 }, 1, 8, null, 0, 0, out src);
            Check(src[0].Dissolved && src[0].NewActive == 2, "只剩一頁時解散，剩下的那個要顯示");
            Eq(r.Groups.Count, 1, "解散的組拿掉");
            Check(r.Find(2) == null, "剩下的那個不在任何一組");

            // 不合理的合併不動作
            r = Rec(new[] { 1, 2 });
            Check(r.Merge(new[] { 1, 2 }, 1, 2, null, 0, 0, out _) == null, "拖到自己的組不動作");
            Check(r.Merge(new int[0], 0, 2, null, 0, 0, out _) == null, "沒有要拖的不動作");
            Check(r.Merge(new[] { 5 }, 5, 0, null, 0, 0, out _) == null, "目標沒有編號不動作");
            Check(r.Merge(new[] { 5 }, 6, 1, null, 0, 0, out _) == null, "目前那頁不在拖的裡面不動作");
            Seq(r.Groups[0].Members, new[] { 1, 2 }, "不動作時資料不變");

            // 同一組裡用 Merge 拖（插到自己組的另一頁前面）＝重排
            r = Rec(new[] { 1, 2, 3 });
            g = r.Merge(new[] { 3 }, 3, 1, 1, 0, 0, out src);
            Seq(g.Members, new[] { 3, 1, 2 }, "同一組裡插到前面");
            Eq(src.Count, 0, "同一組不用收拾");
        }

        static void DetachTest()
        {
            var r = Rec(new[] { 1, 2, 3 });
            r.Groups[0].Active = 1;
            var c = r.Detach(1);
            Seq(r.Groups[0].Members, new[] { 2, 3 }, "拖出一頁");
            Check(c.ActiveMoved && c.NewActive == 2 && !c.Dissolved, "拖出目前那頁，改看右邊那頁");

            c = r.Detach(3);
            Check(c.Dissolved && !c.ActiveMoved && c.NewActive == 2, "只剩一頁時解散，目前那頁還是 2");
            Eq(r.Groups.Count, 0, "解散後沒有組");
            Check(r.Detach(42) == null, "不在任何一組的不動作");
        }

        static void ReorderTest()
        {
            var r = Rec(new[] { 1, 2, 3, 4 });
            Check(r.Reorder(4, 2), "移到 2 前面");
            Seq(r.Groups[0].Members, new[] { 1, 4, 2, 3 }, "重排後的順序");
            Check(r.Reorder(1, null), "移到最後");
            Seq(r.Groups[0].Members, new[] { 4, 2, 3, 1 }, "移到最後的順序");
            Check(!r.Reorder(3, 1), "已經在 1 前面，沒變");
            Check(!r.Reorder(2, 2), "插到自己前面不動");
            Eq(r.Groups[0].Active, 1, "重排不改目前那頁");
            Check(!r.Reorder(42, null), "不在組裡的不動");
        }

        // ---- 分頁名稱的編號（編號跟著箱子） ----

        /// <summary>物品編號 → 現在的名字（不在裡面＝不知道）。</summary>
        static Dictionary<int, string> _itemNames = new Dictionary<int, string>();

        static string NameOf(int id) => _itemNames.TryGetValue(id, out var n) ? n : null;

        /// <summary>這組的分頁條照 UpdateStrips 的方式組出來的名稱（只列名字知道的，和畫面上一樣）。</summary>
        static string Tabs(TabGroup g) =>
            string.Join("、", g.Members.Where(id => NameOf(id) != null).Select(id => Rules.Label(NameOf(id), g.NumberOf(id, NameOf(id)))));

        static TabRecord Named(params (int id, string name)[][] groups)
        {
            _itemNames = new Dictionary<int, string>();
            var r = new TabRecord { Slot = 1, RunId = "run" };
            foreach (var g in groups)
            {
                foreach (var (id, name) in g) if (name != null) _itemNames[id] = name;
                r.Groups.Add(new TabGroup { Members = g.Select(x => x.id).ToList(), Active = g[0].id });
            }
            return r;
        }

        static void LabelsTest()
        {
            Eq(Rules.Label("木箱", 2), "木箱 2", "名稱＋編號");
            Eq(Rules.Label(" 水 ", 0), "水", "沒編號、去掉前後空白");
            Eq(Rules.Label("", 0), "?", "空的名稱當成「?」");
            Eq(Rules.Label(null, 0), "?", "不知道的名稱寫「?」");
            Check(Rules.Labels(new[] { "日用", "食物" }, new[] { 0, 3 }).SequenceEqual(new[] { "日用", "食物 3" }), "整條的名稱");
        }

        static void NumberTest()
        {
            // 舊的資料檔（沒有編號）：第一次分配照分頁順序補，和舊版照位置編的（舊的 Rules.Labels）一樣
            var r = Named(new[] { (1, "木箱"), (2, "其他"), (3, "木箱"), (4, "木箱") });
            var g = r.Groups[0];
            Check(g.Renumber(NameOf, null), "舊資料第一次分配：有變（要寫檔）");
            Eq(Tabs(g), "木箱 1、其他、木箱 2、木箱 3", "舊資料照順序補，和舊版一樣");
            Check(!g.Renumber(NameOf, null), "再分配一次結果不變（不會每次都寫檔）");
            r = Named(new[] { (1, ""), (2, "  "), (3, "水") });
            r.Groups[0].Renumber(NameOf, null);
            Eq(Tabs(r.Groups[0]), "? 1、? 2、水", "空的名稱當成「?」、同樣加編號");
            r = Named(new[] { (1, "日用"), (2, "食物") });
            Check(!r.Groups[0].Renumber(NameOf, null) && r.Groups[0].Numbers == null, "不同名的不加、沒有編號資料");

            // 重排不改編號：對調後看得出來
            r = Named(new[] { (1, "木箱"), (2, "其他"), (3, "木箱"), (4, "木箱") });
            g = r.Groups[0];
            g.Renumber(NameOf, null);
            r.Reorder(4, 1);
            Check(!g.Renumber(NameOf, null), "重排後再分配：不變");
            Eq(Tabs(g), "木箱 3、木箱 1、其他、木箱 2", "重排後編號跟著箱子");

            // 別的分頁離開：留下的編號不變；只剩一個同名的：編號留著
            r.Detach(1);
            g.Renumber(NameOf, null);
            Eq(Tabs(g), "木箱 3、其他、木箱 2", "別頁離開，留下的不變");
            r.Detach(4);
            g.Renumber(NameOf, null);
            Eq(Tabs(g), "其他、木箱 2", "只剩一個同名的，編號留著");
            Check(g.Numbers != null && !g.Numbers.ContainsKey(1) && !g.Numbers.ContainsKey(4), "拆出來的分頁編號資料跟著拿掉");

            // 新來的拿這個名字目前沒人用的最小號
            r = Named(new[] { (1, "儲藏區"), (2, "儲藏區"), (3, "儲藏區"), (9, "工具") });
            g = r.Groups[0];
            g.Renumber(NameOf, null);
            r.Detach(2); // 剩「儲藏區 1、儲藏區 3」
            _itemNames[5] = "儲藏區";
            var arrivals = r.Arrivals(new[] { 5 }, 1);
            g = r.Merge(new[] { 5 }, 5, 1, null, 0, 0, out _);
            g.Renumber(NameOf, arrivals);
            Eq(Tabs(g), "儲藏區 1、儲藏區 3、工具、儲藏區 2", "新來的拿沒人用的最小號（2）");

            // 原本只有一個沒編號的，加進一個同名的：原本的是 1、新來的是 2（新來的排在前面也一樣）
            foreach (bool front in new[] { false, true })
            {
                r = Named(new[] { (1, "儲藏區"), (2, "工具") }, new[] { (7, "儲藏區"), (8, "食物") });
                g = r.Groups[0];
                g.Renumber(NameOf, null);
                r.Groups[1].Renumber(NameOf, null);
                Eq(Tabs(g), "儲藏區、工具", "單獨一個不加編號");
                arrivals = r.Arrivals(new[] { 7 }, 1);
                g = r.Merge(new[] { 7 }, 7, 1, front ? 1 : (int?)null, 0, 0, out _);
                g.Renumber(NameOf, arrivals);
                Eq(Tabs(g), front ? "儲藏區 2、儲藏區 1、工具" : "儲藏區 1、工具、儲藏區 2",
                    $"原本的是 1、新來的是 2（新來的{(front ? "排在前面" : "加在最後")}）");
            }
            // 獨立的視窗（還沒有組）合併：目標是原本的
            r = Named();
            _itemNames[1] = "儲藏區";
            _itemNames[2] = "儲藏區";
            arrivals = r.Arrivals(new[] { 2 }, 1);
            g = r.Merge(new[] { 2 }, 2, 1, 1, 0, 0, out _);
            g.Renumber(NameOf, arrivals);
            Eq(Tabs(g), "儲藏區 2、儲藏區 1", "兩個獨立的同名視窗合併：目標是 1、拖過來的是 2");
            // 新來的本來就有編號、撞號：原本那個沒編號的先拿 1，新來的改拿 2
            r = Named(new[] { (1, "儲藏區"), (2, "工具") }, new[] { (7, "儲藏區"), (8, "儲藏區") });
            r.Groups[0].Renumber(NameOf, null);
            r.Groups[1].Renumber(NameOf, null); // 7 是 1、8 是 2
            arrivals = r.Arrivals(new[] { 7 }, 1);
            g = r.Merge(new[] { 7 }, 7, 1, null, 0, 0, out _);
            g.Renumber(NameOf, arrivals);
            Eq(Tabs(g), "儲藏區 1、工具、儲藏區 2", "新來的撞號拿沒人用的最小號");
            Check(r.Find(8) == null, "原本那組只剩一頁、解散");

            // 整組併過去：目標原有的編號不動，新來的撞號或沒號拿最小號（新來的之間照分頁順序）
            r = Named(new[] { (1, "箱"), (2, "箱"), (3, "其他") }, new[] { (4, "箱"), (5, "箱"), (6, "箱") });
            r.Groups[0].Renumber(NameOf, null); // 1→1、2→2
            r.Groups[1].Renumber(NameOf, null); // 4→1、5→2、6→3
            arrivals = r.Arrivals(new[] { 4, 5, 6 }, 1);
            g = r.Merge(new[] { 4, 5, 6 }, 5, 1, null, 0, 0, out _);
            g.Renumber(NameOf, arrivals);
            Eq(Tabs(g), "箱 1、箱 2、其他、箱 4、箱 5、箱 3", "整組併入：目標的 1、2 不動，新來的 3 留著，撞號的照順序拿 4、5");

            // 在同一組的分頁條裡用 Merge 拖：不算新來的，編號不動
            r = Named(new[] { (1, "箱"), (2, "箱"), (3, "箱") });
            g = r.Groups[0];
            g.Renumber(NameOf, null);
            arrivals = r.Arrivals(new[] { 3 }, 1);
            Eq(arrivals.Count, 0, "同一組裡拖不算新來的");
            g = r.Merge(new[] { 3 }, 3, 1, 1, 0, 0, out _);
            Check(!g.Renumber(NameOf, arrivals), "同一組裡拖：編號不動");
            Eq(Tabs(g), "箱 3、箱 1、箱 2", "同一組裡拖：編號跟著箱子");

            // 改名：在舊名字下拿的編號不算，照規則重新拿
            r = Named(new[] { (1, "箱"), (2, "箱"), (3, "箱") });
            g = r.Groups[0];
            g.Renumber(NameOf, null);
            _itemNames[3] = "工具箱";
            Eq(Tabs(g), "箱 1、箱 2、工具箱", "剛改名、還沒重新分配：不顯示舊號");
            g.Renumber(NameOf, null);
            Eq(Tabs(g), "箱 1、箱 2、工具箱", "改名後只有一個：不帶舊號");
            _itemNames[1] = "工具箱";
            g.Renumber(NameOf, null);
            Eq(Tabs(g), "工具箱 1、箱 2、工具箱 2", "又有一個改成同名：照順序拿 1、2");

            // 名字不知道的（賣掉、丟掉、帶出門）：資料原樣保留，號碼算有人用
            r = Named(new[] { (1, "箱"), (2, "箱"), (3, "其他") });
            g = r.Groups[0];
            g.Renumber(NameOf, null);
            _itemNames.Remove(2); // 2 帶出門
            _itemNames[4] = "箱";
            arrivals = r.Arrivals(new[] { 4 }, 1);
            g = r.Merge(new[] { 4 }, 4, 1, null, 0, 0, out _);
            g.Renumber(NameOf, arrivals);
            Eq(Tabs(g), "箱 1、其他、箱 3", "不知道名字的 2 號算有人用：新來的拿 3");
            Check(g.Numbers.TryGetValue(2, out var kept) && kept.N == 2 && kept.Name == "箱", "不知道名字的資料原樣保留");
            _itemNames[2] = "箱"; // 帶回來
            Check(!g.Renumber(NameOf, null), "帶回來：編號不變");
            Eq(Tabs(g), "箱 1、箱 2、其他、箱 3", "帶回來還是 2 號");
            // 只剩不知道名字的同名頁：知道的那個單獨一個、沒號的不加
            r = Named(new[] { (1, "箱"), (2, "箱"), (3, "其他") });
            g = r.Groups[0];
            g.Numbers = new Dictionary<int, TabNumber> { [2] = new TabNumber { N = 2, Name = "箱" } };
            _itemNames.Remove(2);
            g.Renumber(NameOf, null);
            Eq(Tabs(g), "箱、其他", "知道名字的只有一個、沒號：不加");

            // 編號裡不認得的欄位：別的分頁的分配變了，沒變的那幾個照樣留著（沿用原本的物件）
            r = Named(new[] { (1, "箱"), (2, "箱"), (3, "箱") });
            g = r.Groups[0];
            var extra = new Dictionary<string, JToken> { ["color"] = new JValue("red") };
            var hidden = new Dictionary<string, JToken> { ["color"] = new JValue("blue") };
            g.Numbers = new Dictionary<int, TabNumber>
            {
                [1] = new TabNumber { N = 1, Name = "箱", Extra = extra },
                [2] = new TabNumber { N = 2, Name = "箱", Extra = hidden },
            };
            _itemNames.Remove(2); // 2 名字不知道（帶出門）
            Check(g.Renumber(NameOf, null), "3 拿到號：分配有變");
            Eq(Tabs(g), "箱 1、箱 3", "3 拿 3（2 號有人用）");
            Check(g.Numbers[1].Extra == extra, "沒變的編號：不認得的欄位還在");
            Check(g.Numbers[2].Extra == hidden, "名字不知道的編號：原樣留著（連不認得的欄位）");

            // 重複的號：不是新來的優先，再來是分頁順序前面的
            r = Named(new[] { (1, "箱"), (2, "箱"), (3, "箱") });
            g = r.Groups[0];
            g.Numbers = new Dictionary<int, TabNumber>
            {
                [1] = new TabNumber { N = 2, Name = "箱" },
                [2] = new TabNumber { N = 2, Name = "箱" },
                [3] = new TabNumber { N = 2, Name = "箱" },
            };
            g.Renumber(NameOf, new HashSet<int> { 1 });
            Eq(Tabs(g), "箱 3、箱 2、箱 1", "同號：不是新來的 2 留著，3 拿 1，新來的 1 拿 3");
            g.Numbers = new Dictionary<int, TabNumber>
            {
                [1] = new TabNumber { N = 5, Name = "箱" },
                [2] = new TabNumber { N = 5, Name = "箱" },
            };
            g.Renumber(NameOf, null);
            Eq(Tabs(g), "箱 5、箱 1、箱 2", "同號、都不是新來的：前面的留著");

            // 預告分頁寫的名稱＝放開後真的拿到的
            PreviewCase("加進原本沒號的單獨一個", new[] { (1, "儲藏區"), (2, "工具") }, new[] { (7, "儲藏區"), (8, "食物") }, new[] { 7 }, 7, 1, "儲藏區 2");
            PreviewCase("整組併入、拖的那頁撞號", new[] { (1, "箱"), (2, "箱") }, new[] { (4, "箱"), (5, "箱") }, new[] { 4, 5 }, 4, 1, "箱 3");
            PreviewCase("整組併入、拖的那頁沒撞號", new[] { (1, "箱"), (2, "其他") }, new[] { (4, "箱"), (5, "箱") }, new[] { 4, 5 }, 5, 2, "箱 2");
            // 新來的在新的組裡沒有別的同名分頁：不帶編號（和先拖出來變獨立視窗再拖進去一樣）
            PreviewCase("名字不同", new[] { (1, "箱"), (2, "其他") }, new[] { (4, "櫃"), (5, "櫃") }, new[] { 5 }, 5, 1, "櫃");
            // 整組併過來、某個名字在新組只有它一個：那個不帶編號；同名有兩個以上的照常（新來的有號又沒撞號留著）
            PreviewCase("整組併過來、櫃在新組只有一個", new[] { (1, "箱"), (2, "其他") }, new[] { (4, "櫃"), (5, "櫃"), (6, "箱"), (7, "箱") },
                new[] { 4, 6, 7 }, 4, 1, "櫃");
            r = Named(new[] { (1, "箱"), (2, "其他") }, new[] { (4, "櫃"), (5, "櫃"), (6, "箱"), (7, "箱") });
            foreach (var g0 in r.Groups) g0.Renumber(NameOf, null); // 4 櫃 1、5 櫃 2、6 箱 1、7 箱 2
            r.Detach(5); // 原本的組剩「櫃 1、箱 1、箱 2」（櫃 1 只剩一個、留著號）
            Eq(Tabs(r.Groups[1]), "櫃 1、箱 1、箱 2", "原本的組：只剩一個的櫃留著號");
            arrivals = r.Arrivals(new[] { 4, 6, 7 }, 1);
            g = r.Merge(new[] { 4, 6, 7 }, 6, 1, null, 0, 0, out _);
            g.Renumber(NameOf, arrivals);
            Eq(Tabs(g), "箱 1、其他、櫃、箱 3、箱 2", "整組併過來：櫃只有一個不帶號，箱照規則（原本的 1、新來的 2 留著、撞號的拿 3）");
            PreviewCase("名字不同、單獨過去", new[] { (1, "箱"), (2, "其他") }, new[] { (4, "櫃"), (5, "盒") }, new[] { 5 }, 5, 1, "盒");
            // 目標、拖的都還沒有組（拖的還沒發編號：假編號）
            r = Named();
            _itemNames[1] = "儲藏區";
            _itemNames[int.MinValue] = "儲藏區";
            var p = r.PreviewNumbers(new[] { int.MinValue }, 1, NameOf);
            Eq(p.TryGetValue(int.MinValue, out var pn) ? pn.N : 0, 2, "兩個獨立的同名視窗：預告是 2");
            Eq(r.Groups.Count, 0, "預告不改資料");
        }

        /// <summary>預告（PreviewNumbers）和放開後（Arrivals＋Merge＋Renumber）拿到的編號一樣。</summary>
        static void PreviewCase(string what, (int, string)[] target, (int, string)[] source, int[] moving, int dragged, int targetId, string expected)
        {
            var r = Named(target, source);
            foreach (var g0 in r.Groups) g0.Renumber(NameOf, null);
            var before = Snapshot(r);
            var p = r.PreviewNumbers(moving, targetId, NameOf);
            string preview = Rules.Label(NameOf(dragged), p.TryGetValue(dragged, out var n) ? n.N : 0);
            Eq(Snapshot(r), before, $"{what}：預告不改資料");
            var arrivals = r.Arrivals(moving, targetId);
            var g = r.Merge(moving, dragged, targetId, null, 0, 0, out _);
            g.Renumber(NameOf, arrivals);
            string actual = Rules.Label(NameOf(dragged), g.NumberOf(dragged, NameOf(dragged)));
            Eq(preview, expected, $"{what}：預告分頁的名稱");
            Eq(actual, expected, $"{what}：放開後的名稱");
        }

        static string Snapshot(TabRecord r) =>
            string.Join("|", r.Groups.Select(g => string.Join(",", g.Members) + ":" +
                (g.Numbers == null ? "" : string.Join(",", g.Numbers.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}={kv.Value.N}{kv.Value.Name}")))));

        static void LayoutTest()
        {
            // 寬 100 的視窗：40＋40 放得下（重疊 2：第二個從 38 開始），第三個換到上面一排
            var s = Rules.Layout(new float[] { 40, 40, 40, 30 }, 100, 2);
            Eq(s[0].Row, 0, "第一個在貼著視窗的那排");
            Eq(s[1].X, 38f, "相鄰的重疊一條線");
            Eq(s[2].Row, 1, "放不下換到上面一排");
            Eq(s[2].X, 0f, "新的一排從左邊開始");
            Eq((s[3].Row, s[3].X), (1, 38f), "第四個接在第三個後面");
            Eq(Rules.RowCount(s), 2, "兩排");

            // 比整排還寬的單獨一排、寬度夾到整排
            s = Rules.Layout(new float[] { 30, 150, 30 }, 100, 2);
            Eq((s[1].Row, s[1].Width), (1, 100f), "太寬的單獨一排、夾到 100");
            Eq(s[2].Row, 2, "太寬的後面再換一排");
            Eq(s[0].Width, 100f, "上面那排是 100：最下排的拉到 100");
            Eq(s[2].Width, 30f, "最上排不動");
            Eq(Rules.Layout(new float[0], 100, 2).Count, 0, "沒有分頁");

            // 多排時下排至少和上排一樣寬（2026-10-21 示意圖 D）：窄視窗、第一個很寬
            var widths = new float[] { 97, 65, 65, 65, 75, 65, 70, 97 };
            s = Rules.Layout(widths, 150, 0);
            Check(s.Select(x => x.Row).SequenceEqual(new[] { 0, 1, 1, 2, 2, 3, 3, 4 }), $"分排照原本的方式：{string.Join(",", s.Select(x => x.Row))}");
            Check(s.Select(x => x.Width).SequenceEqual(new float[] { 140, 70, 70, 65, 75, 65, 70, 97 }),
                $"第 0、1 排拉到 140，其他不動：{string.Join(",", s.Select(x => x.Width))}");
            Eq(s[2].X, 70f, "拉長後 X 重新算");
            Check(RowWidths(s, 0).SequenceEqual(new float[] { 140, 140, 140, 135, 97 }), $"每排寬度 140,140,140,135,97：{string.Join(",", RowWidths(s, 0))}");
            // 真的分頁相鄰重疊 1：整排剛好是目標寬度、不超過 maxWidth、分頁接得起來
            s = Rules.Layout(widths, 150, 1);
            var plain = PlainRowWidths(widths, 150, 1);
            var rw = RowWidths(s, 1);
            float target = 0;
            for (int row = rw.Length - 1; row >= 0; row--)
            {
                target = Math.Max(target, plain[row]);
                Check(Math.Abs(rw[row] - target) < 0.001f, $"重疊 1：第 {row} 排寬 {rw[row]}，目標 {target}");
                Check(rw[row] <= 150.001f, $"重疊 1：第 {row} 排不超過 maxWidth");
            }
            for (int i = 1; i < s.Count; i++)
                if (s[i].Row == s[i - 1].Row)
                    Check(Math.Abs(s[i].X - (s[i - 1].X + s[i - 1].Width - 1)) < 0.001f, $"重疊 1：第 {i} 個接在前一個後面");
            Check(s.All(x => x.Width == Math.Round(x.Width)), "拉長後的寬度是整數（像素不糊）");
            // 寬視窗：上排本來就比較短，完全不動
            widths = new float[] { 97, 70, 70, 70, 88, 70, 69, 94 };
            s = Rules.Layout(widths, 528, 0);
            Eq(Rules.RowCount(s), 2, "寬視窗兩排");
            Check(s.Select(x => x.Width).SequenceEqual(widths), "寬視窗：上排比較短，寬度都不動");
            // 只有一排：不動、不會撐滿整個視窗
            s = Rules.Layout(new float[] { 40, 50 }, 300, 1);
            Check(s[0].Width == 40 && s[1].Width == 50 && s[1].X == 39, "只有一排不動");
            // 預告分頁（在 widths 裡）一起排、一起拉長
            s = Rules.Layout(new float[] { 100, 65 }, 150, 0); // 100｜65
            Eq(s[0].Width, 100f, "沒有預告：上排比較短，不動");
            s = Rules.Layout(new float[] { 100, 60, 65 }, 150, 0); // 100｜60（預告）＋65＝125
            Eq((s[1].Row, s[0].Width), (1, 125f), "預告分頁讓上排變寬：最下排跟著拉到 125");
            s = Rules.Layout(new float[] { 60, 50, 65, 65 }, 150, 0); // 60（預告）＋50＝110｜65＋65＝130
            Check(s[0].Width == 71 && s[1].Width == 59 && s[1].X == 71, $"預告分頁在拉長的排裡也照比例拉長：{s[0].Width},{s[1].Width}");
            // 插入位置照拉長後的位置算：第 0 排只有 140 寬的一個、第 1 排是 70＋70
            s = Rules.Layout(new float[] { 97, 65, 65, 65, 75, 65, 70, 97 }, 150, 0);
            Eq(Rules.InsertIndex(s, 0, 60), 0, "第 0 排拉長後中線在 70：60 插在它前面");
            Eq(Rules.InsertIndex(s, 1, 100), 2, "第 1 排拉長後第二個的中線在 105：100 插在它前面");

            // 插入位置：第 0 排有 0、1，第 1 排有 2、3
            s = Rules.Layout(new float[] { 40, 40, 40, 30 }, 100, 2);
            Eq(Rules.InsertIndex(s, 0, 5), 0, "第 0 排最左邊：插在第一個前面");
            Eq(Rules.InsertIndex(s, 0, 50), 1, "第 0 排中間：插在第二個前面");
            Eq(Rules.InsertIndex(s, 0, 95), 2, "第 0 排最右邊：插在這排最後一個後面");
            Eq(Rules.InsertIndex(s, 1, 45), 3, "第 1 排：插在第四個前面（第四個的中線在 53）");
            Eq(Rules.InsertIndex(s, 1, 99), 4, "第 1 排最右邊：插在最後");
            Eq(Rules.InsertIndex(s, 5, 99), 4, "排數超出範圍夾回最上面一排");
            Eq(Rules.InsertIndex(s, -1, 5), 0, "負的排數夾回第 0 排");
            Eq(Rules.InsertIndex(new List<Rules.Slot>(), 0, 5), 0, "沒有分頁時插在 0");
        }

        /// <summary>
        /// 在自己的分頁條裡重排：插入位置照「拿掉被拖那頁之後」的排法算、換成 Reorder 的 insertBefore，
        /// 放開後的順序＝拖曳中畫出來的順序；被拖的那頁畫在哪裡都不影響算出來的位置（沒有回饋）。
        /// </summary>
        static void LiftedReorderTest()
        {
            // 寬 100、重疊 2：拖第 1 個（id 20）。剩下 [40,40,30]：第 0 排 40＋40（0～40、38～78），第 1 排 30
            var widths = new float[] { 40, 40, 40, 30 };
            var ids = new[] { 10, 20, 30, 40 };
            Eq(Rules.LiftedInsertIndex(widths, 1, 100, 2, 0, 5), 0, "往前：第 0 排最左邊");
            Eq(Rules.LiftedInsertIndex(widths, 1, 100, 2, 0, 50), 1, "拖到原位附近：拿掉之後的第 1 個前面");
            Eq(Rules.LiftedInsertIndex(widths, 1, 100, 2, 1, 5), 2, "多排：第 1 排最左邊");
            Eq(Rules.LiftedInsertIndex(widths, 1, 100, 2, 1, 99), 3, "拖到最後");
            Eq(Rules.LiftedInsertIndex(widths, 1, 100, 2, 5, 99), 3, "排數超出範圍夾回最上面一排");
            DragCase("拖到原位＝不變", ids, 20, 1, new[] { 10, 20, 30, 40 }, false);
            DragCase("往前", ids, 30, 0, new[] { 30, 10, 20, 40 }, true);
            DragCase("往後", ids, 10, 2, new[] { 20, 30, 10, 40 }, true);
            DragCase("拖到最後", ids, 20, 3, new[] { 10, 30, 40, 20 }, true);
            DragCase("最後一個拖到最後＝不變", ids, 40, 3, new[] { 10, 20, 30, 40 }, false);

            // 沒有回饋：被拖的那頁畫在哪裡（MoveTo 到任何位置），拿掉它之後算出來的位置都一樣
            var wide = new float[] { 97, 65, 65, 65, 75, 65, 70, 97 };
            foreach (int from in new[] { 0, 3, 7 })
                for (int at = 0; at < wide.Length; at++)
                {
                    var drawn = Rules.MoveTo(wide, from, at);
                    foreach (var (row, x) in new[] { (0, 10f), (0, 100f), (1, 60f), (2, 139f), (3, 5f) })
                        Check(Rules.LiftedInsertIndex(drawn, at, 150, 1, row, x) == Rules.LiftedInsertIndex(wide, from, 150, 1, row, x),
                            $"沒有回饋：拖第 {from} 個畫在第 {at} 個，({row},{x}) 算出來一樣");
                }
            // 和拉長一起：拖很寬的第 0 個（97），剩下 [65,65｜65,75｜65,70｜97]，第 0 排 130 拉到 140（70＋70）
            Eq(Rules.LiftedInsertIndex(wide, 0, 150, 0, 0, 100), 1, "拉長後第 0 排第二個的中線在 105：100 插在它前面");
            Eq(Rules.LiftedInsertIndex(wide, 0, 150, 0, 3, 30), 6, "最上排只有 97（中線 48.5）：30 插在它前面");
            Eq(Rules.LiftedInsertIndex(wide, 0, 150, 0, 3, 90), 7, "最上排：90 在最後");
            // 被拖的是很寬的分頁（比整排還寬、單獨一排）：拿掉之後剩下的擠成一排，它不佔位置
            Eq(Rules.LiftedInsertIndex(new float[] { 30, 200, 30 }, 1, 100, 2, 0, 50), 2, "拖很寬的：剩下一排，50 在最後");
            Eq(Rules.LiftedInsertIndex(new float[] { 30, 200, 30 }, 1, 100, 2, 2, 5), 2, "拖很寬的：高於剩下的最上排＝放最後");

            // 組裡還有沒顯示的分頁（賣掉、帶出門）：顯示出來的順序照樣和畫出來的一樣
            var r = new TabRecord();
            r.Groups.Add(new TabGroup { Members = new List<int> { 10, 99, 20, 30, 98, 40 }, Active = 10 });
            var shown = new[] { 10, 20, 30, 40 };
            var drawnIds = Rules.MoveTo(shown, 3, 1);
            r.Reorder(40, Rules.ReorderBefore(shown, 40, 1));
            Seq(r.Groups[0].Members.Where(shown.Contains), drawnIds, "有沒顯示的分頁：放開後顯示的順序＝畫出來的");
            Seq(Rules.MoveTo(Rules.MoveTo(shown, 3, 1), 1, 3), shown, "MoveTo 推回原本的順序（分頁條用它找原本的排法）");

            // 放回原位不動資料：組裡有沒顯示的分頁 [10, 99(帶出門), 20, 30]，10 拖回原位
            r = new TabRecord();
            r.Groups.Add(new TabGroup { Members = new List<int> { 10, 99, 20, 30 }, Active = 10 });
            shown = new[] { 10, 20, 30 };
            Check(!Rules.ReorderPlan(shown, 10, 0, 0, out var before) && before == null, "拖回原位：不重排");
            Seq(r.Groups[0].Members, new[] { 10, 99, 20, 30 }, "拖回原位：資料不變");
            Check(r.Reorder(10, Rules.ReorderBefore(shown, 10, 0)), "（對照）照下一個分頁插會把它移到沒顯示的分頁後面，資料變了");
            Check(Rules.ReorderPlan(shown, 20, 1, 0, out before) && before == 10, "往前一格：重排、插在 10 前面");
            Check(!Rules.ReorderPlan(shown, 20, -1, 0, out _), "原位不知道（不在顯示的分頁裡）：不重排");

            // 自己的分頁條的容忍範圍（寬 120、重疊 1、一排的高度 step 15）
            // [A40, B40, C40｜D100]：拖 C 到最後，變淡的 C 自己在第 2 排（原本只有兩排）
            var abcd = new float[] { 40, 40, 40, 100 };
            var baseSlots = Rules.Layout(abcd, 120, 1);
            Eq(Rules.RowCount(baseSlots), 2, "原本兩排");
            int cAt = Rules.LiftedInsertIndex(abcd, 2, 120, 1, 1, 110); // 第 1 排 D 的右邊
            Eq(cAt, 3, "C 拖到 D 後面＝最後");
            var drawnSlots = Rules.Layout(Rules.MoveTo(abcd, 2, cAt), 120, 1);
            Eq(drawnSlots[3].Row, 2, "畫出來 C 自己在第 2 排");
            float cx = drawnSlots[3].X + 10, cy = 2 * 15 + 5;
            Check(Rules.InStripArea(baseSlots, 15, 1, 120, true, cx, cy), "滑鼠跟著 C 往上移到第 2 排：還在自己的分頁條上（上緣多一排）");
            Eq(Rules.LiftedInsertIndex(abcd, 2, 120, 1, 2, cx), 3, "第 2 排高於剩下的最上排：還是放最後（不會回饋）");
            Check(!Rules.InStripArea(baseSlots, 15, 1, 120, true, cx, 3 * 15 + 5), "再高一排就不算");
            Check(!Rules.InStripArea(baseSlots, 15, 1, 120, false, cx, cy), "別人的分頁條沒有容忍範圍");
            // 寬視窗、兩個短分頁：往右拖過最後一個一點點也還在自己的分頁條上，放最後
            var two = new float[] { 40, 40 };
            var twoSlots = Rules.Layout(two, 300, 1);
            Check(Rules.InStripArea(twoSlots, 15, 1, 300, true, 120, 5), "寬視窗：右緣算到視窗寬");
            Check(!Rules.InStripArea(twoSlots, 15, 1, 300, true, 301, 5), "超過視窗寬就不算");
            Eq(Rules.LiftedInsertIndex(two, 0, 300, 1, 0, 120), 1, "寬視窗往右拖過最後一個：放最後");

            // 別人的分頁條：預告擠進來可能把最寬的那排拆開、整條變窄。寬 120 的 [長名 110｜40, 80]，第 0 排拉長到 119
            var other = new float[] { 110, 40, 80 };
            var otherBase = Rules.Layout(other, 120, 1);
            Eq(otherBase[0].Width, 119f, "第 0 排被拉長到 119");
            var withPreview = Rules.Layout(new float[] { 110, 60, 40, 80 }, 120, 1); // 寬 60 的預告插在第 1 個前面
            float drawnRight = withPreview.Max(s => s.X + s.Width);
            Check(drawnRight < 115, $"預告擠進來後畫出來只剩 {drawnRight} 寬");
            Check(Rules.InStripArea(otherBase, 15, 1, 120, false, 115, 5), "x 115 在原本的範圍裡（ContainsBase 一定算，不會因為預告畫法來回）");
        }

        /// <summary>從 ids 拖 dragged 到「拿掉之後的第 at 個前面」：畫出來的順序＝Reorder 後的順序。</summary>
        static void DragCase(string what, int[] ids, int dragged, int at, int[] expected, bool changed)
        {
            var drawn = Rules.MoveTo(ids, Array.IndexOf(ids, dragged), at);
            Seq(drawn, expected, $"{what}：畫出來的順序");
            var r = new TabRecord();
            r.Groups.Add(new TabGroup { Members = ids.ToList(), Active = ids[0] });
            Eq(r.Reorder(dragged, Rules.ReorderBefore(ids, dragged, at)), changed, $"{what}：Reorder 有沒有變");
            Seq(r.Groups[0].Members, expected, $"{what}：放開後的順序＝畫出來的");
        }

        /// <summary>每排的寬度（最右邊分頁的右緣）。</summary>
        static float[] RowWidths(List<Rules.Slot> slots, float overlap)
        {
            var w = new float[Rules.RowCount(slots)];
            foreach (var s in slots) w[s.Row] = Math.Max(w[s.Row], s.X + s.Width);
            return w;
        }

        /// <summary>沒拉長前每排的寬度（照 Layout 的分排方式自己算一次）。</summary>
        static float[] PlainRowWidths(IList<float> widths, float maxWidth, float overlap)
        {
            var rows = new List<float>();
            float x = 0;
            foreach (var w0 in widths)
            {
                float w = Math.Min(w0, maxWidth);
                if (x > 0 && x + w > maxWidth + 0.01f) x = 0;
                if (x == 0) rows.Add(0);
                rows[rows.Count - 1] = x + w;
                x += w - overlap;
            }
            return rows.ToArray();
        }

        static void PositionTest()
        {
            Check(Rules.OpenedAtGamePosition(false, 0, 0, 123, 456), "遊戲沒記過位置（開在滑鼠旁邊）算遊戲的位置");
            Check(Rules.OpenedAtGamePosition(true, 10, 20, 10.2f, 19.9f), "和遊戲記的位置一樣");
            Check(!Rules.OpenedAtGamePosition(true, 10, 20, 300, 20), "別的 mod 另外擺了位置");

            // 視窗群組 2.1.0 叫出時做的記號（格式和視窗群組的 Rules.RecallMarkerName 一樣：開頭＋幀號）
            Eq(Rules.RecallMarkerPrefix, "WindowGroups_Recalled:", "記號的開頭和視窗群組約定的一樣");
            Check(Rules.IsFreshRecallMarker("WindowGroups_Recalled:500", 500), "同一幀的記號：照群組擺的位置");
            Check(Rules.IsFreshRecallMarker("WindowGroups_Recalled:499", 500), "上一幀的記號也算（執行順序的保險）");
            Check(!Rules.IsFreshRecallMarker("WindowGroups_Recalled:498", 500), "更早叫出留下的記號不算（之後遊戲自己打開時照舊）");
            Check(!Rules.IsFreshRecallMarker("WindowGroups_Recalled:501", 500), "幀號比現在大（不可能）不算");
            Check(!Rules.IsFreshRecallMarker("WindowTabs_Strip", 500), "別的物件不算");
            Check(!Rules.IsFreshRecallMarker("WindowGroups_Recalled:", 500), "沒有幀號不算");
            Check(!Rules.IsFreshRecallMarker("WindowGroups_Recalled:-1", 0), "負的幀號不算");
            Check(!Rules.IsFreshRecallMarker("WindowGroups_Recalled:12x", 12), "幀號不是數字不算");
            Check(!Rules.IsFreshRecallMarker(null, 500), "沒有名字不算");
        }

        /// <summary>
        /// 多選時分頁的操作要不要擋（Rules.MultiSelectBlocks；Workshop 留言：選好物品後要能換別的視窗）。
        /// 遊戲的多選狀態：Idle＝沒有選取；PendingBand／Banding／PendingGroupDrag＝有選取、不是拖一組、按著；
        /// Selected＝有選取、沒按著；GroupDragging＝拖一組。
        /// </summary>
        static void MultiSelectTest()
        {
            Check(!Rules.MultiSelectBlocks(false, false, false), "沒有選取：照常");
            Check(!Rules.MultiSelectBlocks(false, false, true), "沒有選取、按著滑鼠（點分頁、拖視窗）：照常");
            Check(Rules.MultiSelectBlocks(true, false, true), "拉框、準備拉框、準備拖一組：不動作");
            Check(!Rules.MultiSelectBlocks(true, false, false), "選好、放開（Selected）：照常");
            Check(!Rules.MultiSelectBlocks(true, true, true), "拖一組：照常（當成拖物品，停在分頁上切頁）");
            Check(!Rules.MultiSelectBlocks(true, true, false), "拖一組、滑鼠剛放開的那一幀：照常");
        }

        // ── 切頁鍵 ──

        /// <summary>
        /// 模擬 mod 裡的 Settings.Resolve（那邊用 Unity 的 KeyCode 列舉）：認得的 KeyCode 名稱（大小寫不拘）回傳正式的寫法，
        /// 修飾鍵本身、滑鼠鍵、不存在的回傳 null（照視窗群組的離線測試）。滑鼠側鍵（2.4.0 起）由 Hotkey.Parse 自己處理、不經過這裡。
        /// </summary>
        static readonly string[] KnownKeys = Enumerable.Range(0, 10).Select(i => "Alpha" + i)
            .Concat(Enumerable.Range(0, 10).Select(i => "Keypad" + i))
            .Concat(Enumerable.Range(1, 15).Select(i => "F" + i))
            .Concat(Enumerable.Range('A', 26).Select(c => ((char)c).ToString()))
            .Concat(new[] { "Tab", "Backspace", "BackQuote", "Insert", "Home", "PageUp", "PageDown", "Delete", "Escape", "Space" })
            .ToArray();

        static string Resolve(string name) => KnownKeys.FirstOrDefault(k => string.Equals(k, name, StringComparison.OrdinalIgnoreCase));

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

        static Hotkey P(string s, out string error) => Hotkey.Parse(s, Resolve, out error);

        static void HotkeyTest()
        {
            var h = P("Ctrl+Tab", out var err);
            Check(h != null && err == null, "Ctrl+Tab 讀得懂");
            Check(h.Ctrl && !h.Shift && !h.Alt && h.Key == "Tab", "Ctrl+Tab 只有 Ctrl、主要的鍵是 Tab");
            Eq(h.Display(), "Ctrl+Tab", "給玩家看的寫法");
            h = P("ctrl+shift+tab", out err);
            Check(h != null && h.Ctrl && h.Shift && !h.Alt && h.Key == "Tab", "大小寫不拘：ctrl+shift+tab");
            Eq(P("Shift+Ctrl+Tab", out _).ToString(), P("Ctrl+Shift+Tab", out _).ToString(), "修飾鍵的順序不拘，正式寫法相同");
            h = P("control + alt + pagedown", out err);
            Check(h != null && h.Ctrl && h.Alt && !h.Shift && h.Key == "PageDown", "control 也算 Ctrl、可以有空白、KeyCode 名稱照正式寫法");
            h = P("Strg+Tab", out err);
            Check(h != null && err == null && h.Ctrl && !h.Shift && !h.Alt && h.Key == "Tab", "Strg（德文鍵盤的 Ctrl）也算 Ctrl");
            Eq(h.Display(), "Ctrl+Tab", "Strg 寫的給玩家看照舊是 Ctrl");
            Eq(P("strg+shift+tab", out _).ToString(), P("Ctrl+Shift+Tab", out _).ToString(), "Strg 和 Ctrl 的正式寫法相同（比對重複時算同一個鍵）");
            h = P("Ctrl+Shift+F1", out err);
            Check(h != null && h.Ctrl && h.Shift && h.Key == "F1", "Ctrl+Shift+F1（視窗群組說明附的寫法）");
            h = P("F5", out err);
            Check(h != null && !h.Ctrl && !h.Shift && !h.Alt && h.Key == "F5", "沒有修飾鍵的 F5");
            Eq(P("Ctrl+3", out _)?.Key, "Alpha3", "單一個數字是上排的數字鍵");
            Eq(P("Num3", out _)?.Display(), "Num3", "Num3 是小鍵盤、照原樣顯示");

            Check(P("", out err) == null && err == null, "空的＝不使用，不警告");
            Check(P("   ", out err) == null && err == null, "只有空白＝不使用，不警告");
            Check(P(null, out err) == null && err == null, "null＝不使用，不警告");
            Check(P("Ctrl+", out err) == null && err != null, "只有修飾鍵、沒有主要的鍵：警告");
            Check(P("Ctrl", out err) == null && err != null, "只寫 Ctrl：警告");
            Check(P("Win+Tab", out err) == null && err != null, "不認得的修飾鍵：警告");
            Check(P("Ctrl+Tabb", out err) == null && err != null, "不存在的鍵：警告");
            Check(P("Ctrl+LeftControl", out err) == null && err != null, "修飾鍵本身不能當主要的鍵");

            // 修飾鍵要完全相同才算：Ctrl+Shift+Tab 不會觸發 Ctrl+Tab，反過來也一樣
            var next = P("Ctrl+Tab", out _);
            var prev = P("Ctrl+Shift+Tab", out _);
            Check(next.ModifiersMatch(true, false, false), "按 Ctrl 時 Ctrl+Tab 成立");
            Check(!next.ModifiersMatch(true, true, false), "按 Ctrl+Shift 時 Ctrl+Tab 不成立");
            Check(prev.ModifiersMatch(true, true, false), "按 Ctrl+Shift 時 Ctrl+Shift+Tab 成立");
            Check(!prev.ModifiersMatch(true, false, false), "只按 Ctrl 時 Ctrl+Shift+Tab 不成立");
            Check(!next.ModifiersMatch(true, false, true), "多按了 Alt 時 Ctrl+Tab 不成立");
            Check(!next.ModifiersMatch(false, false, false), "沒按 Ctrl 時 Ctrl+Tab 不成立（單按 Tab）");

            // 兩個設定讀成按鍵（Settings.Refresh 用的 SwitchKeys.Build）
            var keys = SwitchKeys.Build("NextTab", "", "PreviousTab", "", Resolve);
            Check(keys.Next == null && keys.Prev == null && keys.Warnings.Count == 0, "預設兩個都空：都不使用、不警告");
            keys = SwitchKeys.Build("NextTab", "Ctrl+Tab", "PreviousTab", "Ctrl+Shift+Tab", Resolve);
            Check(keys.Next?.ToString() == "Ctrl+Tab" && keys.Prev?.ToString() == "Ctrl+Shift+Tab" && keys.Warnings.Count == 0, "兩個都設：都有效");
            keys = SwitchKeys.Build("NextTab", "Ctrl+Tab", "PreviousTab", "", Resolve);
            Check(keys.Next != null && keys.Prev == null && keys.Warnings.Count == 0, "只設下一頁：上一頁不使用、不警告");
            keys = SwitchKeys.Build("NextTab", "Ctrl+Nope", "PreviousTab", "Ctrl+Shift+Tab", Resolve);
            Check(keys.Next == null && keys.Prev != null && keys.Warnings.Count == 1 && keys.Warnings[0].StartsWith("NextTab"), "下一頁寫錯：不使用、警告一次，上一頁照用");
            keys = SwitchKeys.Build("NextTab", "Ctrl+Tab", "PreviousTab", "tab+ctrl", Resolve);
            Check(keys.Warnings.Count == 1 && keys.Warnings[0].StartsWith("PreviousTab"), "上一頁寫錯（修飾鍵寫在後面）：警告");
            keys = SwitchKeys.Build("NextTab", "Ctrl+Tab", "PreviousTab", "control+TAB", Resolve);
            Check(keys.Next != null && keys.Prev == null && keys.Warnings.Count == 1, "兩個設成同一個鍵：只有下一頁有效、警告");

            MouseSideButtonTest();
        }

        /// <summary>
        /// 滑鼠側鍵（2.4.0）：寫法照遊戲按鍵綁定的名稱 Mouse4～Mouse7，存成 Unity 的 KeyCode 名稱 Mouse3～Mouse6
        /// （mod 裡 Settings.ToCode 直接拿 Key 轉 KeyCode）；左鍵、右鍵、中鍵與更後面的編號不收。
        /// </summary>
        static void MouseSideButtonTest()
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

            // 大小寫與空白
            Eq(P("mouse5", out _)?.Key, "Mouse4", "大小寫不拘：mouse5");
            Eq(P("MOUSE5", out _)?.Key, "Mouse4", "大小寫不拘：MOUSE5");
            Eq(P("mouse 5", out _)?.Key, "Mouse4", "Mouse 和數字中間有空白：mouse 5");
            Eq(P("Mouse 4", out _)?.Key, "Mouse3", "Mouse 4（遊戲選項顯示的樣子）");
            Eq(P("  Ctrl + Mouse 7 ", out _)?.ToString(), "Ctrl+Mouse6", "前後與加號旁的空白");

            // 修飾鍵：完全相同才算
            var cm = P("Ctrl+Mouse5", out var err);
            Check(cm != null && err == null && cm.Ctrl && !cm.Shift && !cm.Alt && cm.Key == "Mouse4", "Ctrl+Mouse5：Ctrl 加 Unity 的 Mouse4");
            Eq(cm?.Display(), "Ctrl+Mouse5", "Ctrl+Mouse5 給玩家看的是遊戲的名稱（不是 Ctrl+Mouse4）");
            Eq(cm?.ToString(), "Ctrl+Mouse4", "正式寫法（比對重複用）是 Unity 的名稱");
            Check(cm.ModifiersMatch(true, false, false), "按 Ctrl 時 Ctrl+Mouse5 成立");
            Check(!cm.ModifiersMatch(false, false, false), "單按側鍵時 Ctrl+Mouse5 不成立");
            Check(!cm.ModifiersMatch(true, true, false), "按 Ctrl+Shift 時 Ctrl+Mouse5 不成立");
            Check(!P("Mouse5", out _).ModifiersMatch(true, false, false), "按著 Ctrl 時單獨的 Mouse5 不成立");
            Eq(P("shift+alt+mouse6", out _)?.Display(), "Shift+Alt+Mouse6", "多個修飾鍵加側鍵");

            // 左鍵、右鍵、中鍵與更後面的編號：不收、警告寫明只收側鍵
            foreach (var bad in new[] { "Mouse0", "Mouse1", "Mouse2", "Mouse3", "Mouse8", "Mouse9", "Mouse10", "mouse 3", "Ctrl+Mouse3", "Mouse99999999999" })
            {
                Check(P(bad, out err) == null && err != null, $"{bad} 不收、有警告");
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
            Check(P("Tab", out err) != null && err == null, "鍵盤的鍵照舊");

            // 兩欄寫成同一顆側鍵（寫法不同）：只有下一頁有效、警告
            var keys = SwitchKeys.Build("NextTab", "Mouse4", "PreviousTab", "mouse 4", Resolve);
            Check(keys.Next != null && keys.Prev == null && keys.Warnings.Count == 1 && keys.Warnings[0].StartsWith("PreviousTab"), "Mouse4 和 mouse 4 算同一個鍵：只有下一頁有效、警告");
            keys = SwitchKeys.Build("NextTab", "Mouse5", "PreviousTab", "Mouse4", Resolve);
            Check(keys.Next?.Key == "Mouse4" && keys.Prev?.Key == "Mouse3" && keys.Warnings.Count == 0, "下一頁 Mouse5、上一頁 Mouse4（說明的例子）：都有效");
            keys = SwitchKeys.Build("NextTab", "Ctrl+Mouse5", "PreviousTab", "Mouse5", Resolve);
            Check(keys.Next != null && keys.Prev != null && keys.Warnings.Count == 0, "同一顆側鍵、修飾鍵不同：不算重複");
            keys = SwitchKeys.Build("NextTab", "Mouse3", "PreviousTab", "Mouse4", Resolve);
            Check(keys.Next == null && keys.Prev?.Display() == "Mouse4" && keys.Warnings.Count == 1 && keys.Warnings[0].StartsWith("NextTab") && keys.Warnings[0].Contains("只收側鍵"),
                "下一頁寫 Mouse3（中鍵）：不使用、警告只收側鍵，上一頁照用");
        }

        static void SwitchOrderTest()
        {
            Seq(Rules.SwitchCandidates(4, 1, 1), new[] { 2, 3, 0 }, "下一頁：從旁邊那頁開始繞一圈，不含目前那頁");
            Seq(Rules.SwitchCandidates(4, 1, -1), new[] { 0, 3, 2 }, "上一頁：反過來繞");
            Seq(Rules.SwitchCandidates(3, 2, 1), new[] { 0, 1 }, "最後一頁的下一頁是第一頁");
            Seq(Rules.SwitchCandidates(3, 0, -1), new[] { 2, 1 }, "第一頁的上一頁是最後一頁");
            Seq(Rules.SwitchCandidates(1, 0, 1), new int[0], "只有一頁：沒有可以切的");
            Seq(Rules.SwitchCandidates(3, -1, 1), new int[0], "目前那頁不在裡面：不動作");
            Seq(Rules.SwitchCandidates(3, 0, 0), new int[0], "沒有方向：不動作");

            Eq(Rules.NextTab(4, 1, 1, i => true), 2, "下一頁");
            Eq(Rules.NextTab(4, 1, -1, i => true), 0, "上一頁");
            Eq(Rules.NextTab(4, 3, 1, i => true), 0, "最後一頁的下一頁回到第一頁");
            Eq(Rules.NextTab(4, 0, -1, i => true), 3, "第一頁的上一頁是最後一頁");
            Eq(Rules.NextTab(4, 1, 1, i => i != 2), 3, "下一頁打不開（上鎖的容器）：跳到再下一個");
            Eq(Rules.NextTab(4, 1, 1, i => i == 0), 0, "後面的都不能用：繞回前面能用的");
            Eq(Rules.NextTab(4, 1, -1, i => i != 0), 3, "上一頁跳過不能用的，繞到最後一頁");
            Eq(Rules.NextTab(4, 1, 1, i => false), -1, "其他頁全都不能用：不動作");
            Eq(Rules.NextTab(4, 1, 1, i => i == 1), -1, "只有目前那頁能用：不動作（不會切到自己）");
            Eq(Rules.NextTab(2, 0, 1, i => true), 1, "兩頁：下一頁是另一頁");
            Eq(Rules.NextTab(2, 0, -1, i => true), 1, "兩頁：上一頁也是另一頁");
            Eq(Rules.NextTab(1, 0, 1, i => true), -1, "只有一頁：不動作");

            // 切過頁之後的停留切頁凍結（2026-11-12 實機：換頁後分頁條重排，滑鼠沒動、底下換成別的分頁又被切走）
            Check(Rules.StillFrozen(Rules.UnknownTab, 7, true), "剛凍住：不管底下是哪個、滑鼠有沒有動，先記下、繼續凍著");
            Check(Rules.StillFrozen(5, 7, false), "滑鼠沒動、底下換成別的分頁（分頁條重排）：繼續凍著");
            Check(Rules.StillFrozen(5, 0, false), "滑鼠沒動、分頁條縮走（底下沒有分頁了）：繼續凍著");
            Check(Rules.StillFrozen(5, 5, true), "滑鼠在同一個分頁上動：繼續凍著（移開再回來才算）");
            Check(!Rules.StillFrozen(5, 7, true), "滑鼠自己移到別的分頁上：解開");
            Check(!Rules.StillFrozen(5, 0, true), "滑鼠移出分頁條：解開");
            Check(!Rules.StillFrozen(0, 5, true), "凍住時不在分頁上、滑鼠移到分頁上：解開");
        }

        /// <summary>
        /// 設定欄的文字（2.5.0 起放 public/Localization/*.csv，用和遊戲一樣的解析規則讀）：
        /// 每一份都剛好這幾個 key、切頁鍵的說明欄有兩行，第二行是例子與「留空」；英文、簡中、繁中的定稿一字不差。
        /// 之後加的語言也跑同樣的檢查：按鍵名稱與 Mouse4、Mouse5 不翻。
        /// 2.7.0 起多了合併時變透明的開關（cfg_fade、cfg_fade_tip）：每份都有、非空、說明只有一行；英文、簡中、繁中照定稿。
        /// 2.8.0 起多了物品直接放進分頁的開關（cfg_drop、cfg_drop_tip）：每份都有、標籤一行、說明兩行；英文、簡中、繁中逐字照定稿。
        /// 2.8.0 還有分頁條位置（cfg_side、cfg_side_tip）與左側分頁最寬（cfg_maxw、cfg_maxw_tip）。
        /// 2.9.0 起多了鎖住時固定分頁順序的開關（cfg_order、cfg_order_tip）：標籤一行、說明兩行、不寫預設；英文、簡中、繁中逐字照定稿。
        /// </summary>
        static void StringsTest()
        {
            var dir = FindLocalizationDir();
            Check(dir != null, "找得到 Localization（public/Localization 或 Localization）");
            if (dir == null) return;
            var keys = new[] { "cfg_next", "cfg_next_tip", "cfg_prev", "cfg_prev_tip", "cfg_fade", "cfg_fade_tip", "cfg_drop", "cfg_drop_tip", "cfg_side", "cfg_side_tip",
                               "cfg_maxw", "cfg_maxw_tip", "cfg_order", "cfg_order_tip" };
            var tables = new Dictionary<string, Dictionary<string, string>>();
            foreach (var path in Directory.GetFiles(dir, "*.csv").OrderBy(p => p, StringComparer.Ordinal))
                tables[Path.GetFileNameWithoutExtension(path)] = ReadCsv(path);
            Check(tables.ContainsKey("en") && tables.ContainsKey("zh") && tables.ContainsKey("zh-Hant"), "有 en、zh、zh-Hant 三份");
            foreach (var (lang, t) in tables)
            {
                Eq(string.Join(",", t.Keys.OrderBy(k => k, StringComparer.Ordinal)), string.Join(",", keys.OrderBy(k => k, StringComparer.Ordinal)), $"{lang}：剛好這十四個 key");
                if (!keys.All(t.ContainsKey)) continue;
                Check(t["cfg_next"].Length > 0 && t["cfg_prev"].Length > 0, $"{lang}：兩欄都有標籤");
                Eq(t["cfg_next_tip"].Split('\n').Length, 2, $"{lang}：下一頁的說明是兩行");
                Eq(t["cfg_prev_tip"].Split('\n').Length, 2, $"{lang}：上一頁的說明是兩行");
                Check(t["cfg_next_tip"].Contains("Ctrl+Tab") && !t["cfg_next_tip"].Contains("Shift"), $"{lang}：下一頁的例子是 Ctrl+Tab");
                Check(t["cfg_prev_tip"].Contains("Ctrl+Shift+Tab"), $"{lang}：上一頁的例子是 Ctrl+Shift+Tab");
                // 2.4.0：第二行的例子加滑鼠側鍵，下一頁 Mouse5、上一頁 Mouse4（照瀏覽器的前進、後退）
                Check(t["cfg_next_tip"].Split('\n')[1].Contains("Mouse5") && !t["cfg_next_tip"].Contains("Mouse4"), $"{lang}：下一頁的例子有側鍵 Mouse5");
                Check(t["cfg_prev_tip"].Split('\n')[1].Contains("Mouse4") && !t["cfg_prev_tip"].Contains("Mouse5"), $"{lang}：上一頁的例子有側鍵 Mouse4");
                // 2.7.0：合併時變透明的開關，標籤與一句說明（不加換行）
                Check(t["cfg_fade"].Trim().Length > 0 && t["cfg_fade_tip"].Trim().Length > 0, $"{lang}：變透明的開關有標籤與說明");
                Check(!t["cfg_fade"].Contains('\n') && !t["cfg_fade_tip"].Contains('\n'), $"{lang}：變透明的標籤與說明都只有一行");
                // 2.8.0：物品直接放進分頁的開關，標籤一行、說明兩行（第二行講拖著時要切頁請設定切頁鍵）。不寫哪個是預設
                Check(t["cfg_drop"].Trim().Length > 0 && !t["cfg_drop"].Contains('\n'), $"{lang}：直接放進分頁的標籤有字、只有一行");
                Eq(t["cfg_drop_tip"].Split('\n').Length, 2, $"{lang}：直接放進分頁的說明是兩行");
                Check(t["cfg_drop_tip"].Split('\n').All(l => l.Trim().Length > 0), $"{lang}：直接放進分頁的說明兩行都有字");
                // 2.8.0：分頁條位置（下拉）。標籤一行；說明開頭一行講做什麼，接著一個選項一行、行首是字面的 Top／Left（選項不翻，
                // 說明頁寫法.md「遊戲內的設定說明（tooltip）」：選項＝意思）
                Check(t["cfg_side"].Trim().Length > 0 && !t["cfg_side"].Contains('\n'), $"{lang}：分頁條位置的標籤有字、只有一行");
                var side = t["cfg_side_tip"].Split('\n');
                Eq(side.Length, 3, $"{lang}：分頁條位置的說明是三行（開頭一行＋兩個選項）");
                if (side.Length == 3)
                {
                    Check(side[0].Trim().Length > 0 && !side[0].Contains("Top") && !side[0].Contains("Left"), $"{lang}：分頁條位置的說明第一行講做什麼");
                    Check(side[1].StartsWith("Top", StringComparison.Ordinal) && side[1].Length > 4, $"{lang}：第二行是 Top 的意思");
                    Check(side[2].StartsWith("Left", StringComparison.Ordinal) && side[2].Length > 5, $"{lang}：第三行是 Left 的意思");
                }
                // 不寫哪個是預設（設定視窗有還原預設的按鈕）
                Check(!new[] { "default", "Default", "預設", "默认", "默認" }.Any(w => t["cfg_side_tip"].Contains(w)), $"{lang}：分頁條位置的說明不寫預設");
                // 2.8.0：左側分頁最寬（整數滑桿）。標籤與說明各一行；說明講截成「…」（每種語言都有這個字）、不寫預設與數字
                // （滑桿不顯示數字，寫了玩家也對不上）
                Check(t["cfg_maxw"].Trim().Length > 0 && !t["cfg_maxw"].Contains('\n'), $"{lang}：左側分頁最寬的標籤有字、只有一行");
                Check(t["cfg_maxw_tip"].Trim().Length > 0 && !t["cfg_maxw_tip"].Contains('\n'), $"{lang}：左側分頁最寬的說明有字、只有一行");
                Check(t["cfg_maxw_tip"].Contains('…'), $"{lang}：左側分頁最寬的說明提到截成「…」");
                Check(!new[] { "default", "Default", "預設", "默认", "默認", "112", "48", "240" }.Any(w => t["cfg_maxw_tip"].Contains(w)), $"{lang}：左側分頁最寬的說明不寫預設與數字");
                // 2.9.0：鎖住時固定分頁順序的開關，標籤一行、說明兩行（第二行講怎麼鎖住整組）。不寫哪個是預設
                Check(t["cfg_order"].Trim().Length > 0 && !t["cfg_order"].Contains('\n'), $"{lang}：固定分頁順序的標籤有字、只有一行");
                Eq(t["cfg_order_tip"].Split('\n').Length, 2, $"{lang}：固定分頁順序的說明是兩行");
                Check(t["cfg_order_tip"].Split('\n').All(l => l.Trim().Length > 0), $"{lang}：固定分頁順序的說明兩行都有字");
                Check(!new[] { "default", "Default", "預設", "默认", "默認" }.Any(w => t["cfg_order_tip"].Contains(w)), $"{lang}：固定分頁順序的說明不寫預設");
            }
            // 手寫繁中沒有簡體字（繁中 mod 才不會再轉）、簡中沒有繁體字（照交易所預覽的檢查；只列兩邊寫法不同的字）
            const string simplifiedOnly = "们这会过还说个里么为后对没换获见纯级标显红声间报写进结画洁东贴纸条灯盖状闪开单笔销丢变宽边页栏键时设动视组";
            const string traditionalOnly = "們這會過還說個裡麼為後對沒換獲見純級標顯紅聲間報寫進結畫潔東貼紙條燈蓋狀閃開單筆銷丟變寬邊頁欄鍵時設動視組";
            if (tables.TryGetValue("zh-Hant", out var hantAll))
                foreach (var (k, v) in hantAll)
                {
                    var ch = v.FirstOrDefault(simplifiedOnly.Contains);
                    Check(ch == default(char), $"zh-Hant.{k} 有簡體字「{ch}」：{v}");
                }
            if (tables.TryGetValue("zh", out var hansAll))
                foreach (var (k, v) in hansAll)
                {
                    var ch = v.FirstOrDefault(traditionalOnly.Contains);
                    Check(ch == default(char), $"zh.{k} 有繁體字「{ch}」：{v}");
                }
            if (!tables.TryGetValue("en", out var en) || !tables.TryGetValue("zh", out var zh) || !tables.TryGetValue("zh-Hant", out var hant)) return;
            string Line2(Dictionary<string, string> t, string key) => t.TryGetValue(key, out var v) && v.Contains('\n') ? v.Split('\n')[1] : null;
            Eq(Line2(en, "cfg_next_tip"), "E.g. Ctrl+Tab, or the mouse side button Mouse5; empty = not used", "英文下一頁的第二行（定稿）");
            Eq(Line2(en, "cfg_prev_tip"), "E.g. Ctrl+Shift+Tab, or the mouse side button Mouse4; empty = not used", "英文上一頁的第二行（定稿）");
            Eq(Line2(zh, "cfg_next_tip"), "例如 Ctrl+Tab，或鼠标侧键 Mouse5；留空＝不使用", "簡中下一頁的第二行（定稿）");
            Eq(Line2(zh, "cfg_prev_tip"), "例如 Ctrl+Shift+Tab，或鼠标侧键 Mouse4；留空＝不使用", "簡中上一頁的第二行（定稿）");
            Eq(Line2(hant, "cfg_next_tip"), "例如 Ctrl+Tab，或滑鼠側鍵 Mouse5；留空＝不使用", "繁中下一頁的第二行（定稿）");
            Eq(Line2(hant, "cfg_prev_tip"), "例如 Ctrl+Shift+Tab，或滑鼠側鍵 Mouse4；留空＝不使用", "繁中上一頁的第二行（定稿）");
            Eq(hant.GetValueOrDefault("cfg_next"), "下一個分頁", "繁中的標籤");
            Eq(zh.GetValueOrDefault("cfg_prev"), "上一个标签页", "簡中的標籤");
            Eq(en.GetValueOrDefault("cfg_next"), "Next tab", "英文的標籤");
            Eq(en.GetValueOrDefault("cfg_prev"), "Previous tab", "英文上一頁的標籤");
            // 2.7.0 合併時變透明（作者看過的定稿）
            Eq(en.GetValueOrDefault("cfg_fade"), "Fade window when merging", "英文變透明的標籤（定稿）");
            Eq(en.GetValueOrDefault("cfg_fade_tip"), "When you drag a window by its title bar over another window's title bar or tab strip, the dragged window fades so you can see where its tabs will go.", "英文變透明的說明（定稿）");
            Eq(zh.GetValueOrDefault("cfg_fade"), "合并时窗口变透明", "簡中變透明的標籤（定稿）");
            Eq(zh.GetValueOrDefault("cfg_fade_tip"), "抓着标题栏把窗口拖到另一个窗口的标题栏或标签栏上时，被拖的窗口会变透明，看得到标签页会插在哪里。", "簡中變透明的說明（定稿）");
            Eq(hant.GetValueOrDefault("cfg_fade"), "合併時視窗變透明", "繁中變透明的標籤（定稿）");
            Eq(hant.GetValueOrDefault("cfg_fade_tip"), "抓著標題列把視窗拖到另一個視窗的標題列或分頁條上時，被拖的視窗會變透明，看得到分頁會插在哪裡。", "繁中變透明的說明（定稿）");
            // 2.8.0 物品直接放進分頁（csv 裡的 \n 讀進來是換行）
            Eq(en.GetValueOrDefault("cfg_drop"), "Drop items straight into tabs", "英文直接放進分頁的標籤（定稿）");
            Eq(en.GetValueOrDefault("cfg_drop_tip"), "While dragging items, hovering over a tab no longer switches to it; releasing on the tab puts them straight into it.\nTo switch tabs while dragging, set the tab-switching hotkeys.", "英文直接放進分頁的說明（定稿）");
            Eq(zh.GetValueOrDefault("cfg_drop"), "物品直接放进标签页", "簡中直接放進分頁的標籤（定稿）");
            Eq(zh.GetValueOrDefault("cfg_drop_tip"), "拖着物品停在标签页上不再切页，松开就直接放进那一页。\n拖着时要切页，请设置切页快捷键。", "簡中直接放進分頁的說明（定稿）");
            Eq(hant.GetValueOrDefault("cfg_drop"), "物品直接放進分頁", "繁中直接放進分頁的標籤（定稿）");
            Eq(hant.GetValueOrDefault("cfg_drop_tip"), "拖著物品停在分頁上不再切頁，放開就直接放進那一頁。\n拖著時要切頁，請設定切頁快速鍵。", "繁中直接放進分頁的說明（定稿）");
            // 2.8.0 分頁條位置（作者看過的定稿）
            Eq(en.GetValueOrDefault("cfg_side"), "Tab strip position", "英文分頁條位置的標籤（定稿）");
            Eq(en.GetValueOrDefault("cfg_side_tip"), "Which side of the window the tab strip goes on.\nTop = above the window\nLeft = to the left of the window", "英文分頁條位置的說明（定稿）");
            Eq(zh.GetValueOrDefault("cfg_side"), "标签栏位置", "簡中分頁條位置的標籤（定稿）");
            Eq(zh.GetValueOrDefault("cfg_side_tip"), "标签栏放在窗口的哪一边。\nTop＝上面\nLeft＝左边", "簡中分頁條位置的說明（定稿）");
            Eq(hant.GetValueOrDefault("cfg_side"), "分頁條位置", "繁中分頁條位置的標籤（定稿）");
            Eq(hant.GetValueOrDefault("cfg_side_tip"), "分頁條放在視窗的哪一邊。\nTop＝上面\nLeft＝左邊", "繁中分頁條位置的說明（定稿）");
            // 2.8.0 左側分頁最寬。英文的半形雙引號照原樣：遊戲只在值的頭尾都是引號時才去掉引號，中間的照字面顯示
            Eq(en.GetValueOrDefault("cfg_maxw"), "Left tab max width", "英文左側分頁最寬的標籤（定稿）");
            Eq(en.GetValueOrDefault("cfg_maxw_tip"), "How wide a tab can get when the tab strip is on the left. Longer names are cut off with \"…\". On top, tabs follow the window's width instead.", "英文左側分頁最寬的說明（定稿）");
            Eq(zh.GetValueOrDefault("cfg_maxw"), "左侧标签最大宽度", "簡中左側分頁最寬的標籤（定稿）");
            Eq(zh.GetValueOrDefault("cfg_maxw_tip"), "标签栏放在左边时，一个标签最宽多少；名字更长的会截成“…”。放在上面时，标签照窗口宽度排，不看这个。", "簡中左側分頁最寬的說明（定稿）");
            Eq(hant.GetValueOrDefault("cfg_maxw"), "左側分頁最寬", "繁中左側分頁最寬的標籤（定稿）");
            Eq(hant.GetValueOrDefault("cfg_maxw_tip"), "分頁條放左邊時，一個分頁最寬多少；名字比這長的截成「…」。放上面時分頁照視窗寬度排，不看這個。", "繁中左側分頁最寬的說明（定稿）");
            // 2.9.0 鎖住時固定分頁順序（csv 裡的 \n 讀進來是換行）
            Eq(en.GetValueOrDefault("cfg_order"), "Keep tab order when locked", "英文固定分頁順序的標籤（定稿）");
            Eq(en.GetValueOrDefault("cfg_order_tip"), "When on, tabs in a locked set can't be dragged to reorder them.\nTo lock a set, right-click any of its tabs.", "英文固定分頁順序的說明（定稿）");
            Eq(zh.GetValueOrDefault("cfg_order"), "锁住时固定标签页顺序", "簡中固定分頁順序的標籤（定稿）");
            Eq(zh.GetValueOrDefault("cfg_order_tip"), "开启后，锁住的组不能拖标签页换顺序。\n锁住整组：右键点击组里的任意标签页。", "簡中固定分頁順序的說明（定稿）");
            Eq(hant.GetValueOrDefault("cfg_order"), "鎖住時固定分頁順序", "繁中固定分頁順序的標籤（定稿）");
            Eq(hant.GetValueOrDefault("cfg_order_tip"), "開啟後，鎖住的組不能拖分頁換順序。\n鎖住整組：右鍵點組裡的任何一個分頁。", "繁中固定分頁順序的說明（定稿）");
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
        /// 照遊戲的 ModLoader 讀 Localization\*.csv（照一鍵收水的 verify）：空白行與 # 開頭的行略過；key 是第一個逗號之前（去空白）；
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

        // ── 鍵名含逗號（2.6.0，照一鍵收水 2.7.0 審查提出的） ──

        /// <summary>
        /// 代替 Unity 的 KeyCode：數值照 Unity（A＝97、B＝98、C＝99），用來重現 Enum.TryParse 把「A,B」當成旗標組合（97|98＝99＝C）的問題。
        /// 沒有 [Flags]，TryParse 照樣收逗號分隔的寫法。
        /// </summary>
        enum FakeKeyCode { None = 0, Tab = 9, A = 97, B = 98, C = 99 }

        /// <summary>照 mod 的 Settings.Resolve 寫的（Unity 的 KeyCode 換成 FakeKeyCode）：先看 Hotkey.KeyNameShapeOk，再交給 Enum.TryParse＋IsDefined。</summary>
        static string EnumResolve(string name)
        {
            if (!Hotkey.KeyNameShapeOk(name)) return null;
            if (!Enum.TryParse(name, true, out FakeKeyCode k) || !Enum.IsDefined(typeof(FakeKeyCode), k) || k == FakeKeyCode.None) return null;
            return k.ToString();
        }

        static void CommaKeyTest()
        {
            // 對照：沒有逗號的檢查時，TryParse 真的會把「A,B」讀成 C、IsDefined 也成立（問題是真的）
            Check(Enum.TryParse("A,B", true, out FakeKeyCode raw) && raw == FakeKeyCode.C && Enum.IsDefined(typeof(FakeKeyCode), raw),
                "（對照）Enum.TryParse 把 A,B 讀成 C");
            Check(!Hotkey.KeyNameShapeOk("A,B"), "名稱含逗號：樣子不對");
            Check(!Hotkey.KeyNameShapeOk("Tab,"), "結尾有逗號：樣子不對");
            Check(!Hotkey.KeyNameShapeOk("12345") && !Hotkey.KeyNameShapeOk("-1") && !Hotkey.KeyNameShapeOk("") && !Hotkey.KeyNameShapeOk(null),
                "數字開頭、負號開頭、空的：樣子不對（原本的檢查照舊）");
            Check(Hotkey.KeyNameShapeOk("Tab") && Hotkey.KeyNameShapeOk("A"), "一般的鍵名：樣子對");
            Eq(EnumResolve("A,B"), null, "A,B 不收（不會默默變成 C）");
            Eq(EnumResolve("a"), "A", "A 照收");
            Check(Hotkey.Parse("A,B", EnumResolve, out var err) == null && err != null, "A,B：不使用、有警告");
            Check(Hotkey.Parse("Ctrl+A,B", EnumResolve, out err) == null && err != null, "Ctrl+A,B：不使用、有警告");
            var keys = SwitchKeys.Build("NextTab", "A,B", "PreviousTab", "Ctrl+Tab", EnumResolve);
            Check(keys.Next == null && keys.Prev?.ToString() == "Ctrl+Tab" && keys.Warnings.Count == 1 && keys.Warnings[0].StartsWith("NextTab"),
                "下一頁寫 A,B：那一欄照「寫錯的鍵」不使用、警告一次，上一頁照用");
        }

        // ── 鎖住整組（2.6.0） ──

        /// <summary>各種拖法遇到鎖的結果（Rules 裡不碰 Unity 的判斷）。</summary>
        static void LockRulesTest()
        {
            // 放開分頁：沒鎖的組的分頁
            Eq(Rules.TabDrop(false, Rules.TabDropSpot.OwnStrip), Rules.TabDropAction.Reorder, "沒鎖：自己的分頁條＝重排");
            Eq(Rules.TabDrop(false, Rules.TabDropSpot.OwnTitle), Rules.TabDropAction.Cancel, "沒鎖：自己的標題列＝取消");
            Eq(Rules.TabDrop(false, Rules.TabDropSpot.Other), Rules.TabDropAction.Move, "沒鎖：沒鎖的別組或獨立視窗＝移過去");
            Eq(Rules.TabDrop(false, Rules.TabDropSpot.None), Rules.TabDropAction.Detach, "沒鎖：空處＝拆出來");
            Eq(Rules.TabDrop(false, Rules.TabDropSpot.LockedOther), Rules.TabDropAction.Cancel, "決定 68：別組的分頁放在鎖住的組上＝取消、回原位（不是拆出來）");
            // 鎖住的組的分頁：拖不出自己的分頁條，放開一律照重排的位置放
            foreach (Rules.TabDropSpot spot in Enum.GetValues(typeof(Rules.TabDropSpot)))
                Eq(Rules.TabDrop(true, spot), Rules.TabDropAction.Reorder, $"決定 57～59：鎖住的組的分頁放在 {spot}＝照重排的位置放");

            // 拖視窗（抓標題列拖整組或單一視窗）
            Check(Rules.WindowDragSeeksTarget(true, false), "沒鎖、從標題列拖：找目標");
            Check(!Rules.WindowDragSeeksTarget(true, true), "決定 60：鎖住的組抓標題列拖：不找目標，只是移動");
            Check(!Rules.WindowDragSeeksTarget(false, false), "決定 35：從內容區拖：不找目標");
            Check(!Rules.WindowDragSeeksTarget(false, true), "鎖住的組從內容區拖：不找目標");
            Check(!Rules.AcceptsMerge(true), "決定 51、67：鎖住的組不算合併的目標（不出預告、放開只是移動）");
            Check(Rules.AcceptsMerge(false), "沒鎖的組照常是目標");

            // 右鍵切換鎖住的條件（照切頁鍵）
            Check(Rules.LockToggleAllowed(true, true, true, false, false, false, false), "右鍵剛按下、在分頁上、閒著：切換");
            Check(!Rules.LockToggleAllowed(false, true, true, false, false, false, false), "不是剛按下：不切換");
            Check(!Rules.LockToggleAllowed(true, false, true, false, false, false, false), "不在分頁上（被蓋住、點在別處）：不切換");
            Check(!Rules.LockToggleAllowed(true, true, false, false, false, false, false), "拖視窗、拖分頁、拖物品的途中：不切換");
            Check(!Rules.LockToggleAllowed(true, true, true, true, false, false, false), "按著左鍵：不切換");
            Check(!Rules.LockToggleAllowed(true, true, true, false, true, false, false), "打字中：不切換");
            Check(!Rules.LockToggleAllowed(true, true, true, false, false, true, false), "選項正在設定按鍵：不切換");
            Check(!Rules.LockToggleAllowed(true, true, true, false, false, false, true), "遊戲剛用右鍵退出圖釘模式、放大鏡、協調器或漏斗的選取：不切換");

            // 鎖有不有效（審查後改）：存的旗標＋活著的組員至少兩個；不知道（−1）照旗標
            Check(Rules.LockHolds(true, 2) && Rules.LockHolds(true, 5), "鎖住、活著兩頁以上：有效");
            Check(!Rules.LockHolds(true, 1) && !Rules.LockHolds(true, 0), "鎖住、只剩一頁活著（其他賣掉、丟掉）：不算數");
            Check(Rules.LockHolds(true, -1), "鎖住、店裡的物品清單抓不到（不知道）：照樣算");
            Check(!Rules.LockHolds(false, 3) && !Rules.LockHolds(false, -1), "沒鎖：不算");
        }

        // ── 拖視窗時變透明（2.7.0） ──

        /// <summary>Rules 裡不碰 Unity 的判斷：什麼時候變透明、設多少、恢復時還不還原。</summary>
        static void FadeRulesTest()
        {
            // 什麼時候變：設定開 × 會找目標 × 有目標，只有三個都成立才變
            foreach (var enabled in new[] { false, true })
                foreach (var seek in new[] { false, true })
                    foreach (var hasTarget in new[] { false, true })
                        Eq(Rules.FadeWhileDragging(enabled, seek, hasTarget), enabled && seek && hasTarget,
                           $"變透明：設定{(enabled ? "開" : "關")}、{(seek ? "會" : "不會")}找目標、{(hasTarget ? "有" : "沒有")}目標");
            Check(Rules.FadeWhileDragging(true, true, true), "抓標題列拖到別組的分頁條或標題列上（有目標）：變透明");
            Check(!Rules.FadeWhileDragging(true, true, false), "移開、沒有目標（含停在鎖住的組上）：恢復");
            Check(!Rules.FadeWhileDragging(true, false, true), "從內容區抓、拖鎖住的組：不變");
            Check(!Rules.FadeWhileDragging(false, true, true), "設定關掉：完全不變");

            // 設多少（不透明度 40%，乘在原本的值上；原本 30%，2026-11-24 實測太淡，試過 50%、40% 後定 40%）
            Eq(Rules.MergeFadeFactor, 0.4f, "不透明度 40%");
            Check(Math.Abs(Rules.FadedAlpha(1f) - 0.4f) < 1e-6f, $"原本 1 → 0.4（實際 {Rules.FadedAlpha(1f)}）");
            Check(Math.Abs(Rules.FadedAlpha(0.5f) - 0.2f) < 1e-6f, $"原本 0.5（別人調過）→ 0.2（實際 {Rules.FadedAlpha(0.5f)}）");
            Check(Rules.FadedAlpha(0f) == 0f, "原本 0 → 0");

            // 恢復時還不還原：還是我們設的才還原，被別人改了就不動
            Check(Rules.FadeStillOurs(Rules.FadedAlpha(1f), Rules.FadedAlpha(1f)), "alpha 還是我們設的：還原");
            Check(Rules.FadeStillOurs(0.4f + 1e-6f, 0.4f), "浮點誤差（差一百萬分之一）：算我們設的、還原");
            Check(Rules.FadeStillOurs((float)(0.5 * 0.4), Rules.FadedAlpha(0.5f)), "double 算的 0.2 和 float 算的：算同一個");
            Check(!Rules.FadeStillOurs(1f, 0.4f), "被改回 1：不動");
            Check(!Rules.FadeStillOurs(0.8f, 0.4f), "被別的 mod 改成 0.8：不動");
            Check(!Rules.FadeStillOurs(0.41f, 0.4f), "被改成 0.41（只差一點）：不動");
            Check(!Rules.FadeStillOurs(0f, 0.2f), "被改成 0：不動");

            // 恢復時怎麼做：我們設的 → 還原；還是原本的（還沒設成功）→ 不用還原、我們加的照樣拿掉；其他 → 別人改了
            Eq(Rules.UndoFade(0.4f, 1f, 0.4f), Rules.FadeUndo.Restore, "alpha 是我們設的 0.4：還原");
            Eq(Rules.UndoFade(0.2f + 1e-6f, 0.5f, Rules.FadedAlpha(0.5f)), Rules.FadeUndo.Restore, "alpha 是我們設的 0.2，有浮點誤差：還原");
            Eq(Rules.UndoFade(1f, 1f, 0.4f), Rules.FadeUndo.NotApplied, "alpha 還是原本的 1：還沒設成功，不算別人改的");
            Eq(Rules.UndoFade(0.5f, 0.5f, 0.2f), Rules.FadeUndo.NotApplied, "alpha 還是原本的 0.5：還沒設成功");
            Eq(Rules.UndoFade(0f, 0f, 0f), Rules.FadeUndo.Restore, "原本是 0：設的也是 0，算還原");
            Eq(Rules.UndoFade(0.8f, 1f, 0.4f), Rules.FadeUndo.Changed, "alpha 被改成 0.8：別人改的，不動");
            Eq(Rules.UndoFade(0.41f, 1f, 0.4f), Rules.FadeUndo.Changed, "alpha 被改成 0.41：別人改的，不動");
        }

        /// <summary>
        /// 讀原始碼查（Settings、Tabs、DragFade 碰 Unity，編不進離線測試）：設定排在兩個按鍵欄後面、預設開；
        /// 放開視窗時先恢復透明度再 DropWindow；所有結束拖曳的路都恢復：EndDrag 第一句、Tick 的 finally 保險、Reset 經過 EndDrag；
        /// DragWindow 裡不直接改 _mode，免得繞過 EndDrag；恢復時先設回 alpha 再拿掉元件；變淡時先找既有的 CanvasGroup。
        /// 比對前先拿掉整行的註解，註解掉的程式不算。
        /// </summary>
        static void FadeSourceTest()
        {
            var root = FindModRoot();
            Check(root != null, "找得到 mod 的資料夾，裡面有 mod/src");
            if (root == null) return;
            // 讀進來、去掉整行的註解：// 與 /// 開頭的行
            string Read(string name) => string.Join("\n", File.ReadAllText(Path.Combine(root, "mod", "src", name)).Replace("\r\n", "\n")
                .Split('\n').Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
            // 從 signature 開始到它的結尾：八格縮排的 }
            string Body(string src, string signature)
            {
                int i = src.IndexOf(signature, StringComparison.Ordinal);
                if (i < 0) return "";
                int j = src.IndexOf("\n        }\n", i, StringComparison.Ordinal);
                return j < 0 ? src.Substring(i) : src.Substring(i, j - i);
            }
            // 方法本體的第一句：第一個 { 之後第一個不是空白的那行
            string FirstStatement(string body)
            {
                int brace = body.IndexOf('{');
                if (brace < 0) return "";
                return body.Substring(brace + 1).Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "";
            }
            // 兩段文字在 src 裡都有、而且 first 在 second 前面
            bool Before(string src, string first, string second)
            {
                int a = src.IndexOf(first, StringComparison.Ordinal), b = src.IndexOf(second, StringComparison.Ordinal);
                return a >= 0 && b > a;
            }

            var settings = Read("Settings.cs");
            Check(settings.Contains("internal const string FadeEntry = \"FadeWhileMerging\";"), "Settings：開關的 key 是 FadeWhileMerging");
            var init = Body(settings, "internal static void Init()");
            int next = init.IndexOf("cfg.Define(NextEntry,", StringComparison.Ordinal);
            int prev = init.IndexOf("cfg.Define(PrevEntry,", StringComparison.Ordinal);
            int fade = init.IndexOf("cfg.Define(FadeEntry, true,", StringComparison.Ordinal);
            Check(next >= 0 && prev > next && fade > prev, "Settings.Init：變透明的開關定義在兩個按鍵欄後面、預設 true");
            Check(init.Contains("Loc.Get(\"cfg_fade\")") && init.Contains("Loc.Get(\"cfg_fade_tip\")"), "Settings.Init：標籤與說明用 cfg_fade、cfg_fade_tip");
            Check(!init.Contains("requiresRestart"), "Settings.Init：不標 requiresRestart，按套用就生效");

            var tabs = Read("Tabs.cs");
            int caseAt = tabs.IndexOf("case Mode.DragWindow:", StringComparison.Ordinal);
            int caseEnd = caseAt >= 0 ? tabs.IndexOf("case Mode.DragItem:", caseAt, StringComparison.Ordinal) : -1;
            var dragCase = caseAt >= 0 && caseEnd > caseAt ? tabs.Substring(caseAt, caseEnd - caseAt) : "";
            Check(dragCase.Length > 0, "Tabs：找得到 DragWindow 的 case");
            Check(Before(dragCase, "DragFade.Restore();", "DropWindow(r);"), "Tabs 的 DragWindow：放開時先恢復透明度再 DropWindow");
            var compact = Regex.Replace(dragCase, @"\s+", "");
            Check(compact.Contains("DragFade.Update(_dragWindow,Rules.FadeWhileDragging(FadeSetting(),_seekTarget,_target!=null))"),
                  "Tabs 的 DragWindow：按著時照 Rules.FadeWhileDragging 變透明：設定、會不會找目標、有沒有目標");
            Check(!dragCase.Contains("_mode ="), "Tabs 的 DragWindow：不直接改 _mode，結束拖曳一律經過 EndDrag");
            var fadeSetting = Body(tabs, "static bool FadeSetting()");
            Check(fadeSetting.Contains("Settings.FadeWhileMerging") && fadeSetting.Contains("catch") && fadeSetting.Contains("return false;"),
                  "Tabs.FadeSetting：讀設定出錯時當作不變透明，不讓例外取消拖曳");
            Eq(FirstStatement(Body(tabs, "static void EndDrag()")), "DragFade.End();", "Tabs.EndDrag 的第一句：恢復透明度");
            Check(Body(tabs, "internal static void Reset()").Contains("EndDrag();"), "Tabs.Reset：換場景時經過 EndDrag");
            var tick = Body(tabs, "internal static void Tick()");
            int fin = tick.IndexOf("finally", StringComparison.Ordinal);
            Check(fin >= 0 && tick.Substring(fin).Contains("if (_mode != Mode.DragWindow) DragFade.Restore();"),
                  "Tabs.Tick 的 finally：不是 DragWindow 就恢復透明度，漏掉 EndDrag 的路也收得回來");
            int tabAt = tabs.IndexOf("case Mode.DragTab:", StringComparison.Ordinal);
            int tabEnd = tabAt >= 0 ? tabs.IndexOf("case Mode.PressWindow:", tabAt, StringComparison.Ordinal) : -1;
            Check(tabAt >= 0 && tabEnd > tabAt && !tabs.Substring(tabAt, tabEnd - tabAt).Contains("DragFade"), "拖分頁 DragTab 不變透明");

            var fadeSrc = Read("DragFade.cs");
            Check(Body(fadeSrc, "internal static void End()").Contains("Restore();"), "DragFade.End：呼叫 Restore");
            var restoreBody = Body(fadeSrc, "internal static void Restore()");
            Check(restoreBody.Contains("Rules.UndoFade("), "DragFade.Restore：照 Rules.UndoFade 決定怎麼恢復");
            Check(Before(restoreBody, "group.alpha = original", "Destroy(group)"), "DragFade.Restore：先設回 alpha 再拿掉我們加的 CanvasGroup");
            var begin = Body(fadeSrc, "static void Begin(PixelWindow w)");
            Check(Before(begin, "GetComponent<CanvasGroup>", "AddComponent<CanvasGroup>"), "DragFade.Begin：先找既有的 CanvasGroup，沒有才加");
            Check(begin.Contains("Rules.FadedAlpha("), "DragFade.Begin：alpha 照 Rules.FadedAlpha 算");
        }

        // ── 物品直接放進分頁（2.8.0） ──

        /// <summary>Rules 裡不碰 Unity 的判斷：能不能放、出不出提示框、提示框收不收、沿不沿用上一幀的提示框、放開時放不放（拖一組另外看放開那一幀的游標）、放開時每個物品跳不跳過。</summary>
        static void DropRulesTest()
        {
            // 一個物品放不放得進去：有格子、不是本來就在裡面
            foreach (var slot in new[] { false, true })
                foreach (var inside in new[] { false, true })
                    Eq(Rules.ItemFitsTab(slot, inside), slot && !inside, $"物品放得進：{(slot ? "有" : "沒有")}放得進的格子、{(inside ? "本來就在裡面" : "在別處")}");

            // 那頁能不能放（「Claude 定的細節」）：四個都成立才能放
            foreach (var dragged in new[] { false, true })
                foreach (var canOpen in new[] { false, true })
                    foreach (var mayInsert in new[] { false, true })
                        foreach (var fits in new[] { false, true })
                            Eq(Rules.TabAcceptsDrop(dragged, canOpen, mayInsert, fits), !dragged && canOpen && mayInsert && fits,
                               $"能放：{(dragged ? "被拖的箱子" : "別的箱子")}、{(canOpen ? "打得開" : "上鎖")}、{(mayInsert ? "遊戲讓放" : "遊戲不讓放")}、{(fits ? "有放得進的" : "都放不進")}");
            Check(!Rules.TabAcceptsDrop(true, true, true, true), "被拖的箱子自己那頁：不能放");
            Check(!Rules.TabAcceptsDrop(false, false, true, true), "上鎖的容器：不能放");
            Check(!Rules.TabAcceptsDrop(false, true, false, true), "遊戲不讓玩家放進去（MayPlayerInsertInto）：不能放");
            Check(!Rules.TabAcceptsDrop(false, true, true, false), "根本不收這種物品、或本來就在裡面：不能放");
            Check(Rules.TabAcceptsDrop(false, true, true, true), "別的箱子、打得開、讓放、放得進：能放");
            // 一組：至少一個放得進就算（呼叫的人用 ItemFitsTab 一個個看，有一個成立就傳 true）
            var groupFits = new[] { (false, false), (true, true), (true, false) }.Any(p => Rules.ItemFitsTab(p.Item1, p.Item2));
            Check(Rules.TabAcceptsDrop(false, true, true, groupFits), "一組裡有一個放得進（其他放不進或本來就在裡面）：能放");
            var noneFit = new[] { (false, false), (true, true) }.Any(p => Rules.ItemFitsTab(p.Item1, p.Item2));
            Check(!Rules.TabAcceptsDrop(false, true, true, noneFit), "一組裡一個都放不進：不能放");
            // 鎖住整組、目前那頁都不影響：判斷根本不看它們
            var ps = typeof(Rules).GetMethod("TabAcceptsDrop", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)?.GetParameters()
                .Select(p => p.Name).ToList();
            Eq(ps == null ? "" : string.Join(",", ps), "beingDragged,canOpen,mayPlayerInsert,anyItemFits",
               "能不能放只看這四個：鎖住的組照樣能放、目前那頁也算（沒有鎖、目前那頁的參數）");

            // 提示框：只有拖單一物品而且能放
            foreach (var single in new[] { false, true })
                foreach (var accepts in new[] { false, true })
                    Eq(Rules.ShowDropTooltip(single, accepts), single && accepts, $"提示框：{(single ? "拖單一物品" : "拖一組")}、{(accepts ? "能放" : "不能放")}");
            Check(!Rules.ShowDropTooltip(false, true), "拖一組時只標亮、不出提示框");

            // 收提示框：我們上一幀顯示的、這一幀不顯示、滑鼠沒動才收
            foreach (var shown in new[] { false, true })
                foreach (var show in new[] { false, true })
                    foreach (var moved in new[] { false, true })
                        Eq(Rules.HideDropTooltip(shown, show, moved), shown && !show && !moved,
                           $"收提示框：上一幀{(shown ? "是我們顯示的" : "不是我們顯示的")}、這一幀{(show ? "照樣顯示" : "不顯示")}、滑鼠{(moved ? "動了" : "沒動")}");
            Check(!Rules.HideDropTooltip(false, false, false), "我們沒顯示過：不收（不蓋掉遊戲自己的提示框）");
            Check(!Rules.HideDropTooltip(true, false, true), "滑鼠動了（遊戲這一幀自己重算過提示框）：不收");
            Check(Rules.HideDropTooltip(true, false, false), "滑鼠沒動、游標底下換了分頁（按切頁鍵後重排）：收一次");

            // 提示框沿用上一幀的（不每幀重算）：上一幀是我們顯示的、這一幀照樣要顯示、滑鼠沒動、箱子物品數量都一樣
            foreach (var shown in new[] { false, true })
                foreach (var show in new[] { false, true })
                    foreach (var moved in new[] { false, true })
                        foreach (var same in new[] { false, true })
                            Eq(Rules.KeepDropTooltip(shown, show, moved, same), shown && show && !moved && same,
                               $"沿用提示框：上一幀{(shown ? "是我們顯示的" : "不是我們顯示的")}、這一幀{(show ? "要顯示" : "不顯示")}、滑鼠{(moved ? "動了" : "沒動")}、{(same ? "箱子物品數量都一樣" : "換了箱子、物品或數量")}");
            Check(Rules.KeepDropTooltip(true, true, false, true), "游標停著不動、什麼都沒變：什麼都不叫（提示框還在畫面上）");
            Check(!Rules.KeepDropTooltip(true, true, true, true), "滑鼠動了（遊戲在 Update 收掉了）：重算重顯示");
            Check(!Rules.KeepDropTooltip(true, true, false, false), "滑鼠沒動、按切頁鍵後游標底下換了分頁（箱子變了）：重算");
            Check(!Rules.KeepDropTooltip(false, true, false, true), "上一幀不是我們顯示的：重算");

            // 放開時放不放：放開左鍵＋上一幀標亮的那頁＋遊戲有焦點；拖一組另外要放開那一幀游標還在那頁上
            foreach (var focused in new[] { false, true })
                foreach (var was in new[] { false, true })
                    foreach (var held in new[] { false, true })
                        foreach (var target in new[] { 0, 7 })
                            foreach (var group in new[] { false, true })
                                foreach (var now in new[] { 0, 7, 8 })
                                {
                                    var expect = !focused ? Rules.DropRelease.LostFocus
                                        : !was || held ? Rules.DropRelease.Cancelled
                                        : target == 0 ? Rules.DropRelease.NoTarget
                                        : group && now != target ? Rules.DropRelease.MovedOff : Rules.DropRelease.Drop;
                                    Eq(Rules.OnRelease(was, held, focused, target, group, now), expect,
                                       $"放開時：{(focused ? "有焦點" : "失去焦點")}、上一幀{(was ? "按著" : "沒按")}、這一幀{(held ? "按著" : "放開")}、目標 {target}、{(group ? "拖一組" : "拖單一物品")}、放開那一幀在 {now}");
                                }
            Eq(Rules.OnRelease(true, false, true, 7, false, 0), Rules.DropRelease.Drop, "放開左鍵、上一幀標亮的那頁能放：放進去");
            Eq(Rules.OnRelease(true, true, true, 7, false, 7), Rules.DropRelease.Cancelled, "拖曳被取消（Esc、AbortDrag，左鍵還按著）：不放");
            Eq(Rules.OnRelease(true, false, true, 0, false, 0), Rules.DropRelease.NoTarget, "上一幀沒標亮（不能放的頁）：不放");
            Eq(Rules.OnRelease(true, false, false, 7, false, 7), Rules.DropRelease.LostFocus, "遊戲失去焦點（按鍵狀態歸零像放開）：不放");
            Eq(Rules.OnRelease(true, false, true, 7, false, 8), Rules.DropRelease.Drop, "拖單一物品：照上一幀的目標（遊戲 EndDrag 也用上一幀的 lastItem／lastInventory），不看放開那一幀");
            Eq(Rules.OnRelease(true, false, true, 7, true, 7), Rules.DropRelease.Drop, "拖一組、放開那一幀游標還在同一頁上：放進去");
            Eq(Rules.OnRelease(true, false, true, 7, true, 0), Rules.DropRelease.MovedOff, "拖一組、放開那一幀游標移到格子或物品上（遊戲 EndGroupDrag 用這一幀的游標，自己會動作）：不放");
            Eq(Rules.OnRelease(true, false, true, 7, true, 8), Rules.DropRelease.MovedOff, "拖一組、放開那一幀游標換到別的分頁：不放");

            // 放開時每個物品跳不跳過（照遊戲的 EndDrag／EndGroupDrag）
            Eq(Rules.ItemSkip(false, false, false, true, false, false, true), Rules.DropSkip.None, "拖單一物品、放得進：放");
            Eq(Rules.ItemSkip(false, true, false, true, false, false, true), Rules.DropSkip.Gone, "物品銷毀或不在格子裡：不放");
            Eq(Rules.ItemSkip(false, false, true, true, false, false, true), Rules.DropSkip.MovedByGame, "遊戲已經把物品放到別處（換格子或數量變了）：不放，免得重複搬");
            Eq(Rules.ItemSkip(false, false, false, false, false, false, true), Rules.DropSkip.None, "拖單一物品不看拿不拿得起（遊戲開始拖時看過了）");
            Eq(Rules.ItemSkip(false, false, false, true, false, true, true), Rules.DropSkip.AlreadyInside, "本來就在那個箱子裡：不放");
            Eq(Rules.ItemSkip(false, false, false, true, false, false, false), Rules.DropSkip.DoesNotFit, "放不進去：不放");
            Eq(Rules.ItemSkip(true, false, false, true, false, false, true), Rules.DropSkip.None, "一組裡的一個、放得進：放");
            Eq(Rules.ItemSkip(true, false, false, false, false, false, true), Rules.DropSkip.NotRemovable, "一組裡拿不起來的（!MayRemove、MaxNumRemove < 1）：跳過");
            Eq(Rules.ItemSkip(true, false, false, true, true, false, true), Rules.DropSkip.IsTarget, "一組裡的就是那頁的箱子：跳過");
            Eq(Rules.ItemSkip(true, false, false, true, false, true, true), Rules.DropSkip.AlreadyInside, "一組裡本來就在那個箱子的：跳過");
            Eq(Rules.ItemSkip(true, true, true, false, true, true, false), Rules.DropSkip.Gone, "銷毀的最先看（其他條件都不準）");
        }

        /// <summary>
        /// 讀原始碼查（Settings、Tabs、ItemDrop 碰 Unity，編不進離線測試）：開關排在 FadeWhileMerging 後面、預設關；
        /// 私有欄位的反射都用 typeof 直接指定遊戲的型別（官方掃描不算 reflection-external）；不攔遊戲的方法、不用 System.IO；
        /// DragItem 怎麼接（開關打開才走直接放進分頁、拖曳結束時放、停留切頁不動）；能不能放的判斷不看鎖與目前那頁。
        /// 比對前先拿掉整行的註解，註解掉的程式不算。
        /// </summary>
        static void DropSourceTest()
        {
            var root = FindModRoot();
            Check(root != null, "找得到 mod 的資料夾，裡面有 mod/src");
            if (root == null) return;
            string Read(string name) => string.Join("\n", File.ReadAllText(Path.Combine(root, "mod", "src", name)).Replace("\r\n", "\n")
                .Split('\n').Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
            string Body(string src, string signature)
            {
                int i = src.IndexOf(signature, StringComparison.Ordinal);
                if (i < 0) return "";
                int j = src.IndexOf("\n        }\n", i, StringComparison.Ordinal);
                return j < 0 ? src.Substring(i) : src.Substring(i, j - i);
            }
            bool Before(string src, string first, string second)
            {
                int a = src.IndexOf(first, StringComparison.Ordinal), b = src.IndexOf(second, StringComparison.Ordinal);
                return a >= 0 && b > a;
            }

            // 設定：key、排在變透明的開關後面、預設關、標籤與說明的 key、按套用就生效
            var settings = Read("Settings.cs");
            Check(settings.Contains("internal const string DropEntry = \"DropIntoTabs\";"), "Settings：開關的 key 是 DropIntoTabs");
            var init = Body(settings, "internal static void Init()");
            int prev = init.IndexOf("cfg.Define(PrevEntry,", StringComparison.Ordinal);
            int fade = init.IndexOf("cfg.Define(FadeEntry,", StringComparison.Ordinal);
            int drop = init.IndexOf("cfg.Define(DropEntry, false,", StringComparison.Ordinal);
            Check(prev >= 0 && fade > prev && drop > fade, "Settings.Init：直接放進分頁的開關定義在 FadeWhileMerging 後面、預設 false");
            Check(init.Contains("Loc.Get(\"cfg_drop\")") && init.Contains("Loc.Get(\"cfg_drop_tip\")"), "Settings.Init：標籤與說明用 cfg_drop、cfg_drop_tip");
            Check(!init.Contains("requiresRestart"), "Settings.Init：不標 requiresRestart，按套用就生效");
            Check(Regex.Replace(settings, @"\s+", "").Contains("internalstaticboolDropIntoTabs=>_drop!=null&&_drop.Value;"),
                  "Settings.DropIntoTabs：還沒讀設定時當作關著（照預設）");
            Check(Body(settings, "internal static string Describe()").Contains("物品直接放進分頁"), "Settings.Describe：log 寫出這個開關的狀態");

            // 不攔遊戲的方法、不宣告權限：src 裡沒有 [HarmonyPatch]、不用 System.IO
            foreach (var path in Directory.GetFiles(Path.Combine(root, "mod", "src"), "*.cs"))
            {
                var src = Read(Path.GetFileName(path));
                Check(!src.Contains("HarmonyPatch"), $"{Path.GetFileName(path)}：沒有 [HarmonyPatch]");
                Check(!src.Contains("System.IO"), $"{Path.GetFileName(path)}：不用 System.IO");
            }

            // 私有欄位的反射：兩個欄位、型別用 typeof 直接寫在 GetField 前面；沒有別的反射寫法
            var drop2 = Read("ItemDrop.cs");
            Check(drop2.Contains("typeof(ItemMouseDragHandler).GetField(\"currentRemove\","), "ItemDrop：拖著的數量讀 ItemMouseDragHandler.currentRemove，型別用 typeof 指定");
            Check(drop2.Contains("typeof(ItemMultiSelectHandler).GetField(\"selectedItems\","), "ItemDrop：拖著的一組讀 ItemMultiSelectHandler.selectedItems，型別用 typeof 指定");
            int getField = Regex.Matches(drop2, @"\.GetField\(").Count, typedGetField = Regex.Matches(drop2, @"typeof\(\w+\)\.GetField\(").Count;
            Check(getField == 2 && typedGetField == 2, $"ItemDrop：GetField 只有這兩個、都用 typeof（共 {getField} 個，typeof 的 {typedGetField} 個）");
            Check(!drop2.Contains("AccessTools") && !drop2.Contains("GetMethod(") && !drop2.Contains("GetProperty("), "ItemDrop：沒有別的反射");
            var capture = Body(drop2, "internal static bool Capture(");
            Check(capture.Contains("return false;") && capture.Contains("Log.Warning("), "ItemDrop.Capture：讀不到就回傳 false、log 警告");

            // 能不能放：照 Rules.TabAcceptsDrop，不看鎖住整組、不看目前那頁
            var accepts = Body(drop2, "internal static bool Accepts(");
            Check(accepts.Contains("Rules.TabAcceptsDrop(") && accepts.Contains("Rules.ItemFitsTab("), "ItemDrop.Accepts：照 Rules.TabAcceptsDrop、ItemFitsTab");
            Check(accepts.Contains("GameWindows.IsBeingDragged(box)") && accepts.Contains("GameWindows.CanOpen(box)") &&
                  accepts.Contains("GeneralHelper.MayPlayerInsertInto(box)") && accepts.Contains("box.MayHaveValidInventorySlot("),
                  "ItemDrop.Accepts：看被不被拖、打不打得開、讓不讓放、有沒有放得進的格子");
            Check(!accepts.Contains("Lock") && !accepts.Contains(".Active"), "ItemDrop.Accepts：不看鎖住整組、不看目前那頁");
            Check(accepts.Contains("{ anyFits = true; break; }"), "ItemDrop.Accepts：一組裡任一個放得進就算能放");
            var place = Body(drop2, "internal static Result Place(");
            Check(place.Contains("Rules.ItemSkip(") && place.Contains("GraphUtils.TryAcceptAll(box, item, amount)"), "ItemDrop.Place：照 Rules.ItemSkip 跳過、用遊戲的 TryAcceptAll 放");
            Check(place.Contains("!ReferenceEquals(item.parentInventory, e.Home) || item.unitCount != e.Units"),
                  "ItemDrop.Place：換了格子或數量變了＝遊戲已經動過（MovedByGame），不重複搬");
            Check(place.Contains("Math.Min(count, item.unitCount)"), "ItemDrop.Place：拖單一物品放拖著的數量，夾到物品現有的數量");
            Check(place.Contains("res.Why = Rules.DropSkip.NoAmount;") && place.Contains("res.Why = Rules.DropSkip.Failed;"),
                  "ItemDrop.Place：拖單一物品數量不夠、出錯時記下原因（log 不寫成放進去 0 個）");
            var tip = Body(drop2, "internal static bool ShowTooltip(");
            Check(tip.Contains("RichTextGenerator.InsertItemInOtherItem(item, box, canInsert, _builder)") && tip.Contains("tooltipTranslation"),
                  "ItemDrop.ShowTooltip：用遊戲把物品拖到箱子上的同一個提示框與位置");

            // Tabs 怎麼接
            var tabs = Read("Tabs.cs");
            int caseAt = tabs.IndexOf("case Mode.DragItem:", StringComparison.Ordinal);
            int caseEnd = caseAt >= 0 ? tabs.IndexOf("case Mode.PressChain:", caseAt, StringComparison.Ordinal) : -1;
            var itemCase = caseAt >= 0 && caseEnd > caseAt ? tabs.Substring(caseAt, caseEnd - caseAt) : "";
            Check(itemCase.Length > 0, "Tabs：找得到 DragItem 的 case");
            Check(Before(itemCase, "ReleaseDrop(r, held, mouse);", "_mode = Mode.Idle;"), "Tabs 的 DragItem：拖曳結束時先看要不要放進分頁（帶這一幀的游標），再回 Idle");
            Check(itemCase.Contains("DragItemFrame(r, mouse);"), "Tabs 的 DragItem：拖著時交給 DragItemFrame");
            var frame = Body(tabs, "static void DragItemFrame(");
            Check(Before(frame, "DropSetting()", "HoverForDrop(r, mouse)") && Before(frame, "HoverForDrop(r, mouse)", "HoverWhileDraggingItem(r, mouse)"),
                  "Tabs.DragItemFrame：開關打開走 HoverForDrop，關著照舊停留切頁");
            var dropSetting = Body(tabs, "static bool DropSetting()");
            Check(dropSetting.Contains("Settings.DropIntoTabs") && dropSetting.Contains("catch") && dropSetting.Contains("return false;"),
                  "Tabs.DropSetting：讀設定出錯時當作關著，不讓例外取消拖曳");
            var hover = Body(tabs, "static void HoverForDrop(");
            var tabAt = Body(tabs, "static int DropTabAt(");
            Check(hover.Contains("DropTabAt(mouse)") && tabAt.Contains("RaycastTab(mouse, true)"), "Tabs.HoverForDrop：游標底下的分頁照 DropTabAt，射線跳過拖曳中物品那幾層");
            Check(hover.Contains("_dropTargetId = accepts ? id : 0;") && hover.Contains("_hoverId = _dropTargetId;"),
                  "Tabs.HoverForDrop：只有能放的分頁才是放開時的目標、才標亮");
            Check(hover.Contains("Rules.KeepDropTooltip(_dropTooltipShown, want, moved, sameTip) || (want && ItemDrop.ShowTooltip("),
                  "Tabs.HoverForDrop：沿用得了就不叫 ShowTooltip（先看 KeepDropTooltip）");
            Check(hover.Contains("ReferenceEquals(box, _tipBox)") && hover.Contains("ReferenceEquals(tipItem, _tipItem)") && hover.Contains("_dropCount == _tipCount"),
                  "Tabs.HoverForDrop：沿用提示框要箱子、物品、拖著的數量都和上一幀顯示時一樣");
            Check(hover.Contains("_tipBox = show ? box : null;") && Body(tabs, "static void ForgetDropTooltip()").Contains("_tipBox = null;"),
                  "Tabs：記下提示框顯示的是哪個箱子，不再記著時一起清掉");
            Check(!hover.Contains("Switch(") && !hover.Contains("HoverSwitchSeconds") && !hover.Contains("FreezeHover"), "Tabs.HoverForDrop：不計時、不切頁、不凍住");
            Check(!hover.Contains("Lock") && !hover.Contains(".Active"), "Tabs.HoverForDrop：不看鎖住整組、不看目前那頁");
            Check(hover.Contains("Rules.ShowDropTooltip(!group, accepts)") && hover.Contains("Rules.HideDropTooltip(_dropTooltipShown, show, moved)"),
                  "Tabs.HoverForDrop：提示框照 Rules.ShowDropTooltip／HideDropTooltip");
            var release = Body(tabs, "static void ReleaseDrop(");
            Check(release.Contains("Rules.OnRelease(_wasHeld, held, Application.isFocused, target, group, releaseTab)"), "Tabs.ReleaseDrop：照 Rules.OnRelease 看是不是真的放開左鍵");
            Check(release.Contains("int releaseTab = group ? DropTabAt(mouse) : 0;"), "Tabs.ReleaseDrop：拖一組時用放開那一幀的游標再找一次分頁（拖單一物品照上一幀的）");
            Check(Before(release, "ClearDrop();", "if (over == 0) return;"), "Tabs.ReleaseDrop：每次都先清乾淨，再看上一幀在不在分頁上");
            Check(release.Contains("bool debug = WindowTabsMod.Debug;") && release.Contains("string tab = debug ?"), "Tabs.ReleaseDrop：分頁名稱的字串只在除錯模式組");
            Check(release.Contains("ItemDrop.Place(") && !release.Contains("Switch("), "Tabs.ReleaseDrop：放進去、不切頁");
            Check(Before(release, "ItemDrop.Place(", "BringGroupToFront(g);"), "Tabs.ReleaseDrop：放進去以後把那組的視窗拉到最上面");
            Check(Body(tabs, "static void EndDrag()").Contains("ClearDrop();"), "Tabs.EndDrag：清掉直接放進分頁的狀態");
            Check(Body(tabs, "static void FreezeHover()").Contains("_dropTargetId = 0;"), "Tabs.FreezeHover：按切頁鍵切完頁，這一幀算好的放進目標作廢");
            Check(hover.Contains("string key = now == null ? null : $\"{id}|{now}\";") && hover.Contains("if (key != _dropLogged)"),
                  "Tabs.HoverForDrop：除錯 log 換了分頁也記（不只比狀態）");
            // 決定 85：目前那頁能放時也標亮（2.8.0 實測後）；停留切頁時照舊不亮
            Check(Body(tabs, "static void ApplyDragState(").Contains("if (spec.Hover == spec.Active && _hoverId != _dropTargetId) spec.Hover = -1;"),
                  "Tabs.ApplyDragState：直接放進分頁時目前那頁也標亮，停留切頁時不亮");
            Check(frame.Contains("ClearDrop();"),"Tabs.DragItemFrame：開關關著時每幀清掉放進目標（目前那頁才不會被當成標亮）");
            var strip = Read("TabStrip.cs");
            Check(strip.Contains("connect, s.Row == 0, active && i == spec.Hover);"), "TabStrip.Show：目前那頁同時是標亮的分頁時傳 lit");
            var style = Body(strip, "static void Style(View v, TabPalette p, TabLook look, bool connect, bool onWindow, bool lit = false)");
            Check(style.Contains("var paint = lit ? TabLook.Hover : look;") && style.Contains("StyleBevel(v, p, look, paint, fill, connect, onWindow)"),
                  "TabStrip.Style：lit 時顏色照標亮、形狀照目前那頁");
            var tick = Body(tabs, "internal static void Tick()");
            int fin = tick.IndexOf("finally", StringComparison.Ordinal);
            Check(fin >= 0 && tick.Substring(fin).Contains("if (_mode != Mode.DragItem) ForgetDropTooltip();"),
                  "Tabs.Tick 的 finally：不在拖物品了就不再記著我們顯示的提示框");
        }

        // ── 鎖住時固定分頁順序（2.9.0） ──

        /// <summary>
        /// Rules：設定擋不擋（KeepOrderBlocks）、按著分頁移動時開不開始拖（TabDragStarts）、放開時算不算移動過（TabReleaseMoved，
        /// 含很快甩一下：放開這一幀才超過門檻）、算不算點了那頁（TabReleaseClicks），每種組合。
        /// </summary>
        static void KeepOrderRulesTest()
        {
            foreach (bool keep in new[] { false, true })
                foreach (bool locked in new[] { false, true })
                    Eq(Rules.KeepOrderBlocks(keep, locked), keep && locked, $"KeepOrderBlocks（設定 {keep}、鎖算數 {locked}）");
            foreach (bool past in new[] { false, true })
                foreach (bool blocks in new[] { false, true })
                    Eq(Rules.TabDragStarts(past, blocks), past && !blocks, $"TabDragStarts（超過門檻 {past}、擋下 {blocks}）");
            Check(!Rules.TabDragStarts(false, false) && !Rules.TabDragStarts(false, true), "沒超過門檻：不開始拖");
            Check(Rules.TabDragStarts(true, Rules.KeepOrderBlocks(false, true)), "決定 121：設定關著時鎖住的組照舊開始拖（在自己的分頁條裡重排，和 2.8.2 一樣）");
            Check(!Rules.TabDragStarts(true, Rules.KeepOrderBlocks(true, true)), "決定 121、122：設定開著、組鎖住：不開始拖");
            Check(Rules.TabDragStarts(true, Rules.KeepOrderBlocks(true, false)), "設定開著、沒鎖（或鎖不算數）：照舊開始拖");

            foreach (bool held in new[] { false, true })
                foreach (bool past in new[] { false, true })
                    foreach (bool blocks in new[] { false, true })
                        Eq(Rules.TabReleaseMoved(held, past, blocks), held || (past && blocks), $"TabReleaseMoved（按著時移動過 {held}、放開時超過門檻 {past}、擋下 {blocks}）");
            // 放開的規則，照情境逐一核對（設定、鎖、按著時移動過沒有、放開這一幀超過門檻沒有、放開時在不在同一頁上）
            bool Clicks(bool keep, bool locked, bool movedWhileHeld, bool pastAtRelease, bool overSame) =>
                Rules.TabReleaseClicks(Rules.TabReleaseMoved(movedWhileHeld, pastAtRelease, Rules.KeepOrderBlocks(keep, locked)), overSame);
            Check(Clicks(true, true, false, false, false), "沒移動過：照舊是點一下（不看游標在哪）");
            Check(Clicks(true, true, true, false, true), "決定 122：按著時移動過、放開時還在同一個分頁上：當成點了那頁");
            Check(!Clicks(true, true, true, false, false), "決定 122：按著時移動過、放在別的地方：什麼都不做");
            Check(!Clicks(true, true, false, true, false), "很快甩一下（放開這一幀才超過門檻）、放在別的地方：一樣算移動過，什麼都不做");
            Check(Clicks(true, true, false, true, true), "很快甩一下、放開時還在同一個分頁上：當成點了那頁");
            Check(Clicks(false, true, false, true, false), "設定關著：很快甩一下照舊是點一下（和 2.8.2 相同）");
            Check(Clicks(true, false, false, true, false), "沒鎖：很快甩一下照舊是點一下（和 2.8.2 相同）");
            Check(Rules.TabReleaseClicks(false, false) && Rules.TabReleaseClicks(false, true) && Rules.TabReleaseClicks(true, true) && !Rules.TabReleaseClicks(true, false),
                  "TabReleaseClicks：沒移動過一律點、移動過要在同一頁上");
        }

        /// <summary>
        /// 設定與 Tabs 的接法讀原始碼查（碰 Unity，離線跑不了）：key、排在最後、預設關、標籤與說明的 key、還沒讀設定時當作關著、log；
        /// PressTab 超過門檻才算擋不擋（KeepOrderBlocks：先看設定、設定開著才算鎖），被擋時留在 PressTab、只記一次 log；
        /// 放開時補算距離、照 TabReleaseMoved／TabReleaseClicks，同一頁才算；按著與放開用同一支 KeepOrderBlocks；
        /// 設定關著時那條（DragTab 裡鎖住的組夾在自己的分頁條裡重排）不變。
        /// </summary>
        static void KeepOrderSourceTest()
        {
            var root = FindModRoot();
            Check(root != null, "找得到 mod 的資料夾，裡面有 mod/src");
            if (root == null) return;
            string Read(string name) => string.Join("\n", File.ReadAllText(Path.Combine(root, "mod", "src", name)).Replace("\r\n", "\n")
                .Split('\n').Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
            string Body(string src, string signature)
            {
                int i = src.IndexOf(signature, StringComparison.Ordinal);
                if (i < 0) return "";
                int j = src.IndexOf("\n        }\n", i, StringComparison.Ordinal);
                return j < 0 ? src.Substring(i) : src.Substring(i, j - i);
            }
            string Between(string src, string from, string to)
            {
                int a = src.IndexOf(from, StringComparison.Ordinal);
                int b = a >= 0 ? src.IndexOf(to, a, StringComparison.Ordinal) : -1;
                return a >= 0 && b > a ? src.Substring(a, b - a) : "";
            }
            bool Before(string src, string first, string second)
            {
                int a = src.IndexOf(first, StringComparison.Ordinal), b = src.IndexOf(second, StringComparison.Ordinal);
                return a >= 0 && b > a;
            }

            var settings = Read("Settings.cs");
            Check(settings.Contains("internal const string KeepOrderEntry = \"KeepOrderWhenLocked\";"), "Settings：開關的 key 是 KeepOrderWhenLocked");
            var init = Body(settings, "internal static void Init()");
            int drop = init.IndexOf("cfg.Define(DropEntry,", StringComparison.Ordinal);
            int keep = init.IndexOf("cfg.Define(KeepOrderEntry, false,", StringComparison.Ordinal);
            Check(drop >= 0 && keep > drop && init.IndexOf("cfg.Define(", keep + 1, StringComparison.Ordinal) < 0,
                  "Settings.Init：固定分頁順序的開關排在最後（直接放進分頁後面）、預設 false");
            Check(init.Contains("Loc.Get(\"cfg_order\")") && init.Contains("Loc.Get(\"cfg_order_tip\")"), "Settings.Init：標籤與說明用 cfg_order、cfg_order_tip");
            Check(Regex.Replace(settings, @"\s+", "").Contains("internalstaticboolKeepOrderWhenLocked=>_keepOrder!=null&&_keepOrder.Value;"),
                  "Settings.KeepOrderWhenLocked：還沒讀設定時當作關著（照預設）");
            Check(Body(settings, "internal static string Describe()").Contains("鎖住時固定分頁順序"), "Settings.Describe：log 寫出這個開關的狀態");

            var tabs = Read("Tabs.cs");
            var press = Between(tabs, "case Mode.PressTab:", "case Mode.DragTab:");
            Check(press.Length > 0, "Tabs：找得到 PressTab 的 case");
            Check(Before(press, "(mouse - _pressMouse).magnitude > Rules.DragThresholdPixels", "if (Rules.TabDragStarts(true, KeepOrderBlocks(r))) StartTabDrag(mouse);"),
                  "Tabs 的 PressTab：超過門檻才算擋不擋，照 Rules.TabDragStarts 開始拖");
            var blocks = Body(tabs, "static bool KeepOrderBlocks(TabRecord r)");
            Check(Before(blocks, "bool keepOrder = KeepOrderSetting();", "keepOrder && LockHolds(r.Find(_pressId), OwnerId(_pressStrip.Window))")
                  && blocks.Contains("Rules.KeepOrderBlocks(keepOrder,"),
                  "Tabs.KeepOrderBlocks：先看設定（便宜），設定開著才算鎖；鎖的判斷和 DragTab 同一個");
            Check(Regex.Matches(tabs, @"= KeepOrderSetting\(\);").Count == 1 && Regex.Matches(tabs, @"Rules\.KeepOrderBlocks\(").Count == 1,
                  "Tabs：設定與鎖的判斷只有 KeepOrderBlocks 一份（按著與放開都叫它）");
            Check(press.Contains("else if (!_pressMoved)") && press.Contains("_pressMoved = true;") && Regex.Matches(press, @"DebugLog\(").Count == 1,
                  "Tabs 的 PressTab：被擋時記下移動過，除錯 log 只在這次按著第一次被擋時記");
            Check(press.Contains("ReleasePressedTab(r, mouse);") && !press.Contains("ClickTab("), "Tabs 的 PressTab：放開交給 ReleasePressedTab");
            Check(!press.Contains("Ghost") && !press.Contains("FindTarget(") && !press.Contains("Reorder(") && !press.Contains("_target"),
                  "Tabs 的 PressTab：被擋時不出影子、不找目標、不重排（不顯示任何東西）");
            var release = Body(tabs, "static void ReleasePressedTab(");
            Check(release.Contains("bool past = !_pressMoved && (mouse - _pressMouse).magnitude > Rules.DragThresholdPixels;")
                  && release.Contains("bool moved = Rules.TabReleaseMoved(_pressMoved, past, past && KeepOrderBlocks(r));"),
                  "Tabs.ReleasePressedTab：按著時沒被擋過才補算距離，超過門檻才算擋不擋（很快甩一下，審查 #3）");
            Check(Before(release, "if (moved)", "var (strip, index) = RaycastTab(mouse, false);"), "Tabs.ReleasePressedTab：移動過才射線看游標底下（沒移動過照舊點一下）");
            Check(release.Contains("ReferenceEquals(strip, _pressStrip)") && release.Contains("index >= 0") && release.Contains("strip.Spec.Ids[index] == _pressId"),
                  "Tabs.ReleasePressedTab：要同一條分頁條、同一頁（鏈條小分頁的 index 是負的，被別的視窗蓋住時射線打不到它）");
            Check(release.Contains("bool click = Rules.TabReleaseClicks(moved, overSame);") && release.Contains("if (click) ClickTab(r, _pressStrip, _pressId);"),
                  "Tabs.ReleasePressedTab：照 Rules.TabReleaseClicks 決定要不要切頁");
            var keepSetting = Body(tabs, "static bool KeepOrderSetting()");
            Check(keepSetting.Contains("Settings.KeepOrderWhenLocked") && keepSetting.Contains("catch") && keepSetting.Contains("return false;"),
                  "Tabs.KeepOrderSetting：讀設定出錯時當作關著，不讓例外取消按著的分頁");
            Check(Body(tabs, "static void EndDrag()").Contains("_pressMoved = false;"), "Tabs.EndDrag：清掉移動過");
            var idle = Between(tabs, "case Mode.Idle:", "case Mode.PressTab:");
            Check(Before(idle, "_pressId = strip.Spec.Ids[index];", "_pressMoved = false;"), "Tabs 的 Idle：按下分頁時清掉移動過");
            var dragTab = Between(tabs, "case Mode.DragTab:", "case Mode.PressWindow:");
            Check(dragTab.Contains("bool srcLocked = LockHolds(gDrag, OwnerId(_pressStrip.Window));") && dragTab.Contains("_pressStrip.ClampToOwn(mouse, _pressId, out at)")
                  && !dragTab.Contains("KeepOrder") && !dragTab.Contains("_pressMoved"),
                  "Tabs 的 DragTab：鎖住的組夾在自己的分頁條裡重排照舊（設定關著時還在用），不看新設定");
        }

        // ── 讀檔的 log 摘要（2.9.0） ──

        /// <summary>
        /// 讀檔的摘要：不在店裡的分類與句子（Rules.NotInStoreText、IdList、CreatedAfterSave）、整句的各種組合（Rules.LoadSummary）、
        /// PruneStale 真的丟了幾個與少了幾組（含落在存檔的計數器與讀檔後的計數器之間、不會被丟、算進「存檔之後才有的」的例子）、
        /// Normalize 拿掉了幾個編號與幾組、Load 填的 TabRecord.Loaded（別場遊戲、沒有檔案）、資料檔不會多出欄位；
        /// Tabs 的接法讀原始碼查（玩家版也寫、不影響讀檔流程、店裡的物品不經過 Items 的快取、讀檔前記下存檔的計數器）。
        /// </summary>
        static void LoadSummaryTest()
        {
            // 存檔之後才有的：編號大於存檔的計數器；固定設施是負數
            Check(Rules.CreatedAfterSave(101, 100) && !Rules.CreatedAfterSave(100, 100) && !Rules.CreatedAfterSave(-102, 100),
                  "CreatedAfterSave：大於存檔的計數器才算（等於的、固定設施的負數不算）");
            // 編號清單：「、」分開，最多 20 個，多的寫「…共 N 個」
            Eq(Rules.IdList(new[] { 12 }), "12", "IdList：一個");
            Eq(Rules.IdList(new[] { 12, 34, -102 }), "12、34、-102", "IdList：用「、」分開");
            var twenty = Enumerable.Range(1, 20).ToList();
            Eq(Rules.IdList(twenty), string.Join("、", twenty), "IdList：剛好 20 個全列");
            var many = Enumerable.Range(1, 25).ToList();
            Eq(Rules.IdList(many), string.Join("、", Enumerable.Range(1, 20)) + "…共 25 個", "IdList：超過 20 個只列前 20 個、寫共幾個");

            // 不在店裡那段的各種組合
            Eq(Rules.NotInStoreText(null, 100), "；店裡的物品列不出來", "不在店裡：店裡的物品列不出來");
            Eq(Rules.NotInStoreText(null, null), "；店裡的物品列不出來", "不在店裡：列不出來（沒記到計數器也一樣）");
            Eq(Rules.NotInStoreText(new int[0], 100), "；都在店裡", "不在店裡：都在");
            Eq(Rules.NotInStoreText(new int[0], null), "；都在店裡", "不在店裡：都在（沒記到計數器也一樣）");
            Eq(Rules.NotInStoreText(new[] { 120, 130 }, 100), "；不在店裡的 2 頁：存檔之後才有的 2 頁、其他 0 頁", "不在店裡：只有存檔之後才有的（沒有「其他」時括號整個不寫）");
            Eq(Rules.NotInStoreText(new[] { 12, 34 }, 100), "；不在店裡的 2 頁：存檔之後才有的 0 頁、其他 2 頁（賣掉、丟掉的也算；編號 12、34）", "不在店裡：只有其他");
            Eq(Rules.NotInStoreText(new[] { 120, 12, 130 }, 100), "；不在店裡的 3 頁：存檔之後才有的 2 頁、其他 1 頁（賣掉、丟掉的也算；編號 12）", "不在店裡：兩種都有");
            var manyOther = Enumerable.Range(1, 25).Concat(new[] { 150 }).ToList();
            Eq(Rules.NotInStoreText(manyOther, 100),
               "；不在店裡的 26 頁：存檔之後才有的 1 頁、其他 25 頁（賣掉、丟掉的也算；編號 " + string.Join("、", Enumerable.Range(1, 20)) + "…共 25 個）",
               "不在店裡：其他超過 20 個");
            Eq(Rules.NotInStoreText(new[] { 120, 12, 130 }, null), "；不在店裡的 3 頁（賣掉、丟掉的也算；編號 120、12、130）", "不在店裡：沒記到存檔的計數器時不分兩種");

            // 整句
            Eq(Rules.LoadSummary(3, false, 0, 0, 0, 0, 0, 0, new int[0], 100), "第 3 槽讀檔：沒有分頁組", "摘要：沒有組、沒丟東西");
            Eq(Rules.LoadSummary(3, true, 0, 0, 0, 0, 0, 0, new int[0], 100), "第 3 槽讀檔：沒有分頁組（分頁檔是這一槽另一場遊戲的，換成新的一份）", "摘要：同一槽別場遊戲的檔");
            Eq(Rules.LoadSummary(9, false, 2, 7, 1, 0, 0, 0, new int[0], 100),
               "第 9 槽讀檔：分頁組 2 組 7 頁（鎖住 1 組）；丟掉的編號：檔案裡不合理的 0 個（0 或重複）、存檔裡還沒有的 0 個；都在店裡",
               "摘要：有組、沒丟、都在店裡（0 個也寫，看得出確實沒丟）");
            Eq(Rules.LoadSummary(9, false, 2, 7, 0, 2, 1, 1, new[] { 120, 12, 130 }, 100),
               "第 9 槽讀檔：分頁組 2 組 7 頁（鎖住 0 組）；丟掉的編號：檔案裡不合理的 2 個（0 或重複）、存檔裡還沒有的 1 個；剩不到兩頁而拿掉的組 1 組；" +
               "不在店裡的 3 頁：存檔之後才有的 2 頁、其他 1 頁（賣掉、丟掉的也算；編號 12）",
               "摘要：有丟、有拿掉的組、有不在店裡的");
            Eq(Rules.LoadSummary(9, false, 1, 2, 1, 0, 0, 0, null, 100),
               "第 9 槽讀檔：分頁組 1 組 2 頁（鎖住 1 組）；丟掉的編號：檔案裡不合理的 0 個（0 或重複）、存檔裡還沒有的 0 個；店裡的物品列不出來",
               "摘要：店裡的物品列不出來");
            Eq(Rules.LoadSummary(4, false, 0, 0, 0, 1, 2, 2, null, null),
               "第 4 槽讀檔：沒有分頁組；丟掉的編號：檔案裡不合理的 1 個（0 或重複）、存檔裡還沒有的 2 個；剩不到兩頁而拿掉的組 2 組",
               "摘要：組全拿掉了（看得出組數變少；沒有組時不寫不在店裡的）");

            // 純資料跑一次讀檔後的整理：存檔的計數器 100，讀檔後（解碼時每件物品先發一個新號）的計數器 150。
            // 160、170 大於讀檔後的計數器，PruneStale 丟掉；120 落在兩個計數器之間（存檔之後才生、沒存檔就讀回來的），不丟，
            // 店裡也找不到，摘要算進「存檔之後才有的」；12 是存檔裡就有、後來賣掉的，算進「其他」
            var pr = Rec(new[] { 10, 120, 160, 12 }, new[] { 20, 170 }, new[] { 30, 40 });
            int before = pr.Groups.Count;
            int stale = pr.PruneStale(150);
            Eq(stale, 2, "PruneStale：丟掉大於讀檔後計數器的兩個（160、170）");
            Eq(before - pr.Groups.Count, 1, "PruneStale：[20, 170] 剩一頁、少了一組");
            Seq(pr.Groups[0].Members, new[] { 10, 120, 12 }, "PruneStale：落在存檔的計數器與讀檔後的計數器之間的 120 不丟（門檻偏大是已知不改）");
            var store = new HashSet<int> { 10, 30, 40 }; // 店裡現在有的
            var notIn = pr.Groups.SelectMany(g => g.Members).Where(id => !store.Contains(id)).ToList();
            int pages = pr.Groups.Sum(g => g.Members.Count);
            Eq(Rules.LoadSummary(1, false, pr.Groups.Count, pages, 0, 0, stale, before - pr.Groups.Count, notIn, 100),
               "第 1 槽讀檔：分頁組 2 組 5 頁（鎖住 0 組）；丟掉的編號：檔案裡不合理的 0 個（0 或重複）、存檔裡還沒有的 2 個；剩不到兩頁而拿掉的組 1 組；" +
               "不在店裡的 2 頁：存檔之後才有的 1 頁、其他 1 頁（賣掉、丟掉的也算；編號 12）",
               "摘要：沒被丟的 120 算進存檔之後才有的，12 算進其他");

            // Normalize 拿掉了什麼：0 與重複的編號、剩不到兩頁的組（null 的組不算）
            var r = new TabRecord
            {
                Groups = new List<TabGroup>
                {
                    new TabGroup { Members = new List<int> { 1, 0, 2, 1 }, Active = 1 }, // 0 與重複的 1：2 個
                    new TabGroup { Members = new List<int> { 2, 3 }, Active = 3 },       // 2 已經在第一組：1 個，剩 [3] 拿掉
                    new TabGroup { Members = new List<int> { 7 } },                      // 本來就一頁：拿掉
                    null,
                    new TabGroup { Members = new List<int> { 8, 9 }, Active = 8 },
                }
            };
            var note = TabStore.Normalize(r);
            Eq(note.BadIds, 3, "Normalize：不合理的編號（0、重複、已經在前面的組裡）");
            Eq(note.DroppedGroups, 2, "Normalize：剩不到兩頁拿掉的組（null 的組不算）");
            Check(!note.OtherRun, "Normalize：不是別場遊戲");
            Eq(r.Groups.Count, 2, "Normalize：留下兩組");
            var clean = TabStore.Normalize(Rec(new[] { 1, 2 }, new[] { 3, 4, 5 }));
            Eq((clean.BadIds, clean.DroppedGroups), (0, 0), "Normalize：沒有要拿掉的時候都是 0");

            // Load 填 TabRecord.Loaded
            var warnings = new List<string>();
            var files = new MemoryFiles();
            var tabStore = NewStore(files, warnings);
            var path = TabStore.FileName(5);
            files.Files[path] = "{\"version\":1,\"slot\":5,\"runId\":\"run-a\",\"groups\":[" +
                                "{\"members\":[1,0,2],\"active\":1,\"locked\":true},{\"members\":[2,3],\"active\":3},{\"members\":[4,5],\"active\":4}]}";
            var loaded = tabStore.Load(5, "run-a");
            Check(loaded.Loaded != null && loaded.Loaded.BadIds == 2 && loaded.Loaded.DroppedGroups == 1 && !loaded.Loaded.OtherRun,
                  "Load：Loaded 記下 Normalize 拿掉的（0 與重複的 2：2 個；剩 [3] 的組：1 組）");
            Eq(loaded.Groups.Count, 2, "Load：整理後兩組");
            var other = tabStore.Load(5, "run-b");
            Check(other.Loaded != null && other.Loaded.OtherRun && other.Groups.Count == 0, "Load：同一槽別場遊戲的檔，Loaded 記下 OtherRun");
            var none = tabStore.Load(6, "run-a");
            Check(none.Loaded != null && !none.Loaded.OtherRun && none.Loaded.BadIds == 0 && none.Loaded.DroppedGroups == 0, "Load：沒有檔案時 Loaded 都是 0");
            Check(new TabRecord().Loaded == null, "TabRecord：不是 Load 讀進來的沒有 Loaded");

            // 資料檔不多寫欄位（Loaded 是 JsonIgnore）
            tabStore.Save(loaded);
            var saved = JObject.Parse(files.Files[path]);
            Eq(string.Join(",", saved.Properties().Select(p => p.Name)), "version,slot,runId,groups", "寫回去的最外層只有原本的四個欄位（沒有 Loaded）");
            Check(saved["groups"] is JArray ga && ga.OfType<JObject>().All(g => g.Properties().All(p => new[] { "members", "active", "x", "y", "numbers", "locked" }.Contains(p.Name))),
                  "寫回去的每組只有原本的欄位");
            Check(!files.Files[path].Contains("Loaded") && !files.Files[path].Contains("BadIds") && !files.Files[path].Contains("OtherRun"), "資料檔裡沒有摘要用的欄位");
            var reread = tabStore.Load(5, "run-a");
            Check(reread.Loaded != null && reread.Loaded.BadIds == 0 && reread.Loaded.DroppedGroups == 0, "整理過寫回去的檔再讀：沒有要拿掉的");

            // Tabs 的接法（碰 Unity，讀原始碼查）
            var root = FindModRoot();
            Check(root != null, "找得到 mod 的資料夾，裡面有 mod/src");
            if (root == null) return;
            string Read(string name) => string.Join("\n", File.ReadAllText(Path.Combine(root, "mod", "src", name)).Replace("\r\n", "\n")
                .Split('\n').Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
            string Body(string src, string signature)
            {
                int i = src.IndexOf(signature, StringComparison.Ordinal);
                if (i < 0) return "";
                int j = src.IndexOf("\n        }\n", i, StringComparison.Ordinal);
                return j < 0 ? src.Substring(i) : src.Substring(i, j - i);
            }
            bool Before(string src, string first, string second)
            {
                int a = src.IndexOf(first, StringComparison.Ordinal), b = src.IndexOf(second, StringComparison.Ordinal);
                return a >= 0 && b > a;
            }
            var tabs = Read("Tabs.cs");
            var prune = Body(tabs, "static void PrunePending(TabRecord r)");
            Check(Before(prune, "int? saved = _savedCounter;", "ClearPrune();\n            int groupsBefore")
                  && Before(prune, "int groupsBefore = r.Groups.Count;", "int n = r.PruneStale(counter);")
                  && Before(prune, "int n = r.PruneStale(counter);", "LogLoadSummary(r, n, groupsBefore - r.Groups.Count, saved);")
                  && Before(prune, "LogLoadSummary(", "if (n == 0) return;"),
                  "PrunePending：存檔的計數器在 ClearPrune 之前拿出來，整理完記摘要（沒丟也記），再看要不要寫檔");
            Check(Before(prune, "if (_pruneKey != null && RunKey(r.Slot, r.RunId) != _pruneKey)", "LogLoadSummary(") && Regex.Matches(prune, @"LogLoadSummary\(").Count == 1,
                  "PrunePending：讀到的不是讀檔時那一份時不記摘要（照舊只有除錯 log）");
            Check(!Body(tabs, "static TabRecord Record()").Contains("LogLoadSummary"), "Record：讀不了時照舊只有原本的警告，不記摘要");
            var summary = Body(tabs, "static void LogLoadSummary(");
            Check(summary.Contains("WindowTabsMod.Log.Msg(Rules.LoadSummary(") && summary.Contains("notInStore, saved)") && !summary.Contains("DebugLog"),
                  "LogLoadSummary：玩家版也寫（Log.Msg，不是除錯 log），帶上不在店裡的與存檔的計數器");
            Check(summary.Contains("catch (Exception e) { LogOnce("), "LogLoadSummary：出錯只記一次、不往外丟（不影響讀檔後的整理）");
            Check(summary.Contains("r.Loaded ?? new LoadNote()"), "LogLoadSummary：沒有 Loaded 時當成都是 0");
            var notInStore = Body(tabs, "static List<int> NotInStore(");
            Check(notInStore.Contains("GameWindows.StoreItems(out _)") && !Regex.IsMatch(notInStore, @"(?<!Store)Items\(") && !notInStore.Contains("_items") && !notInStore.Contains("UseItems"),
                  "NotInStore：直接列店裡的物品，不經過 Items（不動 _items 與它的快取時間）");
            Check(Regex.Matches(notInStore, @"return null;").Count == 2, "NotInStore：列不出來（例外或 null）時回傳 null");
            // 讀檔前記下存檔的計數器：訂閱、取消訂閱照 OnGameLoadedLate；出錯只記一次；和 _pruneCounter 同時清掉，OnGameLoaded 不清
            var early = Body(tabs, "internal static void OnGameLoadedEarly()");
            Check(early.Contains("_savedCounter = ps != null ? ps.currentUniqueId : (int?)null;") && early.Contains("LogOnce("), "OnGameLoadedEarly：記下存檔的計數器，出錯只記一次");
            Check(Body(tabs, "static void ClearPrune()").Contains("_savedCounter = null;"), "ClearPrune：和讀檔後的計數器一起清掉存檔的計數器（整理完、換槽、回主選單）");
            Check(!Body(tabs, "internal static void OnGameLoaded()").Contains("_savedCounter") && !Body(tabs, "internal static void OnGameLoaded()").Contains("ClearPrune"),
                  "OnGameLoaded：不清剛記下的存檔計數器");
            var mod = Read("WindowTabsMod.cs");
            Check(Body(mod, "public void Init(").Contains("ModHook.OnGameLoadedEarly += Tabs.OnGameLoadedEarly;") || mod.Contains("ModHook.OnGameLoadedEarly += Tabs.OnGameLoadedEarly;"),
                  "WindowTabsMod.Init：訂閱 OnGameLoadedEarly");
            Check(Body(mod, "public void OnDisable()").Contains("ModHook.OnGameLoadedEarly -= Tabs.OnGameLoadedEarly;"), "WindowTabsMod.OnDisable：取消訂閱 OnGameLoadedEarly");
        }

        static string FindModRoot()
        {
            foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
                    if (Directory.Exists(Path.Combine(d.FullName, "mod", "verify")) && File.Exists(Path.Combine(d.FullName, "mod", "src", "Tabs.cs")))
                        return d.FullName;
            return null;
        }

        /// <summary>
        /// 拖走目前那頁時，接下來那頁跳過不在店裡的（2.8.1 起，GPT 審查 #4）：右邊、左邊都先找活著的，都不活著或不知道（alive 是 null）照舊。
        /// 拖出來（Detach）與拖到別組（Merge 的來源）兩條路。
        /// </summary>
        static void NextAliveTest()
        {
            Func<int, bool> twoGone = id => id != 2;

            // 拖出來
            var r = Rec(new[] { 1, 2, 3, 4 });
            var c = r.Detach(1, twoGone);
            Check(c.ActiveMoved && c.NewActive == 3 && r.Groups[0].Active == 3, "拖出來：右邊那頁（2）不在，改看再右邊在的（3）");
            r = Rec(new[] { 1, 2, 3, 4 });
            r.Groups[0].Active = 4;
            c = r.Detach(4, id => id != 3);
            Check(c.NewActive == 2 && r.Groups[0].Active == 2, "拖出來：最右邊那頁被拖走、左邊那頁（3）不在，改看再左邊在的（2）");
            r = Rec(new[] { 1, 2, 3, 4 });
            r.Groups[0].Active = 2;
            c = r.Detach(2, id => id == 1);
            Check(c.NewActive == 1, "拖出來：右邊都不在、左邊在：改看左邊在的（1）");
            r = Rec(new[] { 1, 2, 3 });
            c = r.Detach(1, id => id == 1);
            Check(c.NewActive == 2 && !c.Dissolved, "拖出來：其他都不在：照舊改看右邊那頁（2）");
            r = Rec(new[] { 1, 2, 3 });
            c = r.Detach(1, null);
            Check(c.NewActive == 2, "拖出來：不知道（alive 是 null）：照舊改看右邊那頁（2）");
            r = Rec(new[] { 1, 2, 3, 4 });
            r.Groups[0].Active = 3;
            c = r.Detach(1, twoGone);
            Check(!c.ActiveMoved && c.NewActive == 3, "拖出來：拖走的不是目前那頁：目前那頁不變");

            // 拖到別組（Merge 的來源）
            r = Rec(new[] { 1, 2, 3, 4 }, new[] { 8, 9 });
            var g = r.Merge(new[] { 1 }, 1, 9, null, 0, 0, out var src, twoGone);
            Check(g != null && src.Count == 1 && src[0].ActiveMoved && src[0].NewActive == 3 && r.Find(3).Active == 3,
                "拖到別組：右邊那頁（2）不在，原本那組改看再右邊在的（3）");
            r = Rec(new[] { 1, 2, 3 }, new[] { 8, 9 });
            r.Groups[0].Active = 3;
            r.Merge(new[] { 3 }, 3, 9, null, 0, 0, out src, twoGone);
            Check(src.Count == 1 && src[0].NewActive == 1, "拖到別組：最右邊那頁被拖走、左邊那頁（2）不在，改看再左邊在的（1）");
            r = Rec(new[] { 1, 2, 3 }, new[] { 8, 9 });
            r.Merge(new[] { 1 }, 1, 9, null, 0, 0, out src, id => id == 1 || id == 8 || id == 9);
            Check(src.Count == 1 && src[0].NewActive == 2, "拖到別組：原本那組其他都不在：照舊改看右邊那頁（2）");
            r = Rec(new[] { 1, 2, 3 }, new[] { 8, 9 });
            r.Merge(new[] { 1 }, 1, 9, null, 0, 0, out src, null);
            Check(src.Count == 1 && src[0].NewActive == 2, "拖到別組：不知道（alive 是 null）：照舊改看右邊那頁（2）");
            // 清讀檔後失效的編號（PruneStale）不看活著沒有：照舊
            r = Rec(new[] { 1, 2, 3 });
            r.PruneStale(1); // 2、3 失效，只剩 1：解散
            Eq(r.Groups.Count, 0, "PruneStale 照舊（剩不到兩頁解散）");

            // 目前那頁不在組裡（資料不一致，activeIndex < 0）＋給了 alive：先挑第一個活著的留下者，沒有再退回第一個留下者
            r = Rec(new[] { 1, 2, 3, 4 });
            r.Groups[0].Active = 99;
            c = r.Detach(1, twoGone);
            Check(c.ActiveMoved && c.NewActive == 3 && r.Groups[0].Active == 3, "目前那頁不在組裡：第一個留下者（2）不在，挑第一個活著的（3）");
            r = Rec(new[] { 1, 2, 3, 4 });
            r.Groups[0].Active = 99;
            c = r.Detach(1, id => id == 1);
            Check(c.ActiveMoved && c.NewActive == 2 && r.Groups[0].Active == 2, "目前那頁不在組裡、留下的都不在：退回第一個留下者（2）");

            // 接下來那頁打不開（上鎖的容器）時 ShowSource 依序試的（SourceChange.OpenOrder）：先 NewActive，再離它近的、一樣近先右後左
            Seq(new SourceChange { Remaining = new List<int> { 1, 2, 3, 4, 5 }, NewActive = 3 }.OpenOrder(), new[] { 3, 4, 2, 5, 1 },
                "打開的順序：NewActive，再近的先右後左");
            Seq(new SourceChange { Remaining = new List<int> { 1, 2, 3, 4 }, NewActive = 1 }.OpenOrder(), new[] { 1, 2, 3, 4 },
                "打開的順序：NewActive 在最左邊，往右依序");
            Seq(new SourceChange { Remaining = new List<int> { 1, 2, 3, 4 }, NewActive = 4 }.OpenOrder(), new[] { 4, 3, 2, 1 },
                "打開的順序：NewActive 在最右邊，往左依序");
            Seq(new SourceChange { Remaining = new List<int> { 1, 2, 3, 4, 5, 6 }, NewActive = 2 }.OpenOrder(), new[] { 2, 3, 1, 4, 5, 6 },
                "打開的順序：左邊用完了就只剩右邊");
            Seq(new SourceChange { Remaining = new List<int> { 7 }, NewActive = 7, Dissolved = true }.OpenOrder(), new[] { 7 },
                "打開的順序：解散時只有剩下的那個");
            Seq(new SourceChange { Remaining = new List<int> { 1, 2 }, NewActive = null }.OpenOrder(), new int[0], "打開的順序：沒有 NewActive 是空的");
            Seq(new SourceChange { Remaining = new List<int> { 1, 2 }, NewActive = 9 }.OpenOrder(), new[] { 9, 1, 2 },
                "打開的順序：NewActive 不在 Remaining 裡時照 Remaining 的順序");
            r = Rec(new[] { 1, 2, 3, 4 });
            r.Groups[0].Active = 2;
            c = r.Detach(2, null);
            Seq(c.OpenOrder(), new[] { 3, 4, 1 }, "打開的順序：拖走 2 之後先 3，再 4（右）、1（左）");
        }

        /// <summary>
        /// 併到「只剩一頁在店裡」的組時開新的、沒鎖的組（2.8.1 起，GPT 審查 #3）：目標從舊組拿出來，位置用傳進去的（目標視窗現在的位置）；
        /// 舊組剩兩個以上（不在的）照舊留著（鎖、位置、編號），剩不到兩個解散；沒鎖的組一樣；不知道（alive 是 null）照舊；
        /// 兩頁以上在店裡時照舊。預告分頁的編號（PreviewNumbers）和放開後一樣。
        /// </summary>
        static void NewGroupTest()
        {
            // 舊組剩兩個以上（都不在店裡）：留著等它們回來，鎖、位置、編號都不動；目標的編號跟著舊組拿掉
            var r = Rec(new[] { 1, 2, 3 }, new[] { 8, 9 });
            var old = r.Groups[0];
            old.Locked = true;
            old.Numbers = new Dictionary<int, TabNumber>
            {
                [1] = new TabNumber { N = 1, Name = "箱" },
                [2] = new TabNumber { N = 2, Name = "箱" },
                [3] = new TabNumber { N = 3, Name = "箱" },
            };
            Func<int, bool> onlyOne = id => id == 1 || id == 5 || id == 8 || id == 9;
            Check(TabRecord.StartsNewGroup(old, onlyOne) && !TabRecord.StartsNewGroup(old, _ => true) && !TabRecord.StartsNewGroup(old, null)
                  && !TabRecord.StartsNewGroup(null, onlyOne), "StartsNewGroup：活著不到兩個才成立、不知道與沒有組時不成立");
            var g = r.Merge(new[] { 5 }, 5, 1, null, 30, 40, out var src, onlyOne);
            Check(g != null && g != old && g.Members.SequenceEqual(new[] { 1, 5 }) && g.Active == 5 && !g.Locked && g.X == 30 && g.Y == 40,
                "新組＝目標＋拖過來的、沒鎖、位置是傳進去的");
            Eq(src.Count, 0, "舊組不在畫面上：不放進要收拾的（不會去開不在的頁）");
            Check(r.Groups.Contains(old) && old.Members.SequenceEqual(new[] { 2, 3 }) && old.Locked && old.X == 1 && old.Y == -1,
                "舊組剩兩個（不在的）：照舊留著，鎖與位置不動");
            Check(old.Numbers != null && !old.Numbers.ContainsKey(1) && old.Numbers.ContainsKey(2) && old.Numbers.ContainsKey(3),
                "目標的編號跟著舊組拿掉，其他的留著");
            Check(g.Numbers == null || !g.Numbers.ContainsKey(1), "目標沒有把舊編號帶進新組");
            Check(old.Active == 2 || old.Active == 3, "舊組的目前那頁換成留下來的");
            Check(r.Find(2) == old && r.Find(1) == g, "賣掉的回來時在舊組，不在新組");

            // 舊組剩不到兩個：解散
            r = Rec(new[] { 1, 2 }, new[] { 8, 9 });
            r.Groups[0].Locked = true;
            g = r.Merge(new[] { 5 }, 5, 1, null, 30, 40, out src, onlyOne);
            Check(g != null && !g.Locked && g.Members.SequenceEqual(new[] { 1, 5 }) && r.Find(2) == null && r.Groups.Count == 2,
                "舊組剩一個：解散（不在的那頁不在任何一組），新組沒鎖");

            // 沒鎖的組一樣開新組：位置用傳進去的（原本會跳回那組存的舊位置）
            r = Rec(new[] { 1, 2, 3 });
            old = r.Groups[0];
            g = r.Merge(new[] { 5 }, 5, 1, null, 30, 40, out _, onlyOne);
            Check(g != old && g.X == 30 && g.Y == 40 && old.Members.SequenceEqual(new[] { 2, 3 }), "沒鎖的組：一樣開新組，位置是傳進去的");

            // 整組併過來（拖標題列）也一樣：拖過來的全都算新來的
            r = Rec(new[] { 1, 2, 3 }, new[] { 5, 6 });
            Seq(r.Arrivals(new[] { 5, 6 }, 1, onlyOne), new[] { 5, 6 }, "Arrivals：開新組時拖過來的都算新來的");
            g = r.Merge(new[] { 5, 6 }, 6, 1, 1, 30, 40, out src, id => id != 2 && id != 3);
            Check(g.Members.SequenceEqual(new[] { 5, 6, 1 }) && g.Active == 6 && !g.Locked && g.X == 30, "整組併過來：插在目標前面、開新組");
            Check(src.Count == 1 && src[0].Dissolved, "整組併過來：拖過來的那組照舊收拾（拿走就解散）");
            // 拖過來的在目標的舊組裡、卻被當成不在（只有 alive 給得不一致時）：在新組裡照樣算新來的
            r = Rec(new[] { 1, 2 });
            Seq(r.Arrivals(new[] { 2 }, 1, id => id == 1), new[] { 2 }, "Arrivals：開新組時，舊組裡的也算新來的");
            Seq(r.Arrivals(new[] { 2 }, 1, null), new int[0], "Arrivals：不知道時照舊（同一組不算新來的）");

            // 不知道（alive 是 null）：照舊。鎖住的擋下、沒鎖的併進舊組、位置不變
            r = Rec(new[] { 1, 2 });
            r.Groups[0].Locked = true;
            Check(r.Merge(new[] { 5 }, 5, 1, null, 30, 40, out _, null) == null, "不知道：鎖住的照舊擋下");
            r = Rec(new[] { 1, 2 });
            old = r.Groups[0];
            g = r.Merge(new[] { 5 }, 5, 1, null, 30, 40, out _, null);
            Check(g == old && g.Members.SequenceEqual(new[] { 1, 2, 5 }) && g.X == 1 && g.Y == -1, "不知道：沒鎖的照舊併進舊組、位置不變");

            // 目標那組兩頁以上在店裡：完全照舊
            r = Rec(new[] { 1, 2, 3 });
            old = r.Groups[0];
            g = r.Merge(new[] { 5 }, 5, 1, null, 30, 40, out _, id => id != 3);
            Check(g == old && g.Members.SequenceEqual(new[] { 1, 2, 3, 5 }) && g.X == 1, "兩頁以上在店裡：照舊併進原本那組、位置不變");
            r = Rec(new[] { 1, 2, 3 });
            r.Groups[0].Locked = true;
            Check(r.Merge(new[] { 5 }, 5, 1, null, 30, 40, out _, id => id != 3) == null, "兩頁以上在店裡、鎖住：照舊擋下");

            // 預告分頁的編號＝放開後真的拿到的（舊組裡不在的組員不算進來，目標的舊編號跟著舊組拿掉）
            var named = Named(new[] { (1, "箱"), (2, "箱") }, new[] { (5, "箱"), (6, "櫃") });
            foreach (var g0 in named.Groups) g0.Renumber(NameOf, null); // 1 箱 1、2 箱 2；5、6 沒號
            _itemNames.Remove(2); // 2 賣掉了：名字不知道
            Func<int, bool> twoGone = id => id != 2;
            var before = Snapshot(named);
            var p = named.PreviewNumbers(new[] { 5 }, 1, NameOf, twoGone);
            string preview = Rules.Label(NameOf(5), p.TryGetValue(5, out var pn) ? pn.N : 0);
            Eq(Snapshot(named), before, "只剩一頁在店裡：預告不改資料");
            var arrivals = named.Arrivals(new[] { 5 }, 1, twoGone);
            g = named.Merge(new[] { 5 }, 5, 1, null, 0, 0, out _, twoGone);
            g.Renumber(NameOf, arrivals);
            string actual = Rules.Label(NameOf(5), g.NumberOf(5, NameOf(5)));
            Eq(preview, "箱 2", "只剩一頁在店裡：預告分頁的名稱（新組＝目標＋拖過來的）");
            Eq(actual, "箱 2", "只剩一頁在店裡：放開後的名稱");
            Eq(Tabs(g), "箱 1、箱 2", "只剩一頁在店裡：新組的編號重新分配");
            // 對照：照舊（不知道）時賣掉的 2 號佔著，拖過來的拿 3
            named = Named(new[] { (1, "箱"), (2, "箱") }, new[] { (5, "箱"), (6, "櫃") });
            foreach (var g0 in named.Groups) g0.Renumber(NameOf, null);
            _itemNames.Remove(2);
            p = named.PreviewNumbers(new[] { 5 }, 1, NameOf, null);
            Eq(p.TryGetValue(5, out pn) ? pn.N : 0, 3, "（對照）不知道時照舊：賣掉的 2 號佔著，預告是 3");
        }

        /// <summary>TabRecord 守住鎖：合併、拆開擋住，重排照常；鎖跟著組，解散時消失。</summary>
        static void LockRecordTest()
        {
            var r = Rec(new[] { 1, 2 }, new[] { 3, 4 });
            r.Groups[0].Locked = true;
            Check(r.Merge(new[] { 5 }, 5, 1, null, 0, 0, out var src) == null && src.Count == 0, "單一視窗併進鎖住的組：不動作");
            Check(r.Merge(new[] { 3, 4 }, 3, 2, null, 0, 0, out _) == null, "沒鎖的整組併進鎖住的組：不動作");
            Check(r.Merge(new[] { 3 }, 3, 1, 2, 0, 0, out _) == null, "別組的分頁移進鎖住的組：不動作");
            Check(r.Merge(new[] { 1, 2 }, 1, 3, null, 0, 0, out _) == null, "鎖住的組整組併到別組：不動作");
            Check(r.Merge(new[] { 1 }, 1, 3, null, 0, 0, out _) == null, "鎖住的組的分頁移到別組：不動作");
            Check(r.Merge(new[] { 2 }, 2, 9, null, 0, 0, out _) == null && r.Find(9) == null, "鎖住的組的分頁拖到獨立視窗上：不動作、不開新組");
            Check(r.Detach(1) == null, "鎖住的組的分頁拆出來：不動作");
            Seq(r.Groups[0].Members, new[] { 1, 2 }, "被擋之後鎖住的組沒變");
            Seq(r.Groups[1].Members, new[] { 3, 4 }, "被擋之後別組沒變");
            Eq(r.Groups.Count, 2, "被擋之後沒有多出新的組");
            Check(r.Reorder(2, 1), "決定 58：鎖住的組裡重排照常");
            Seq(r.Groups[0].Members, new[] { 2, 1 }, "重排後的順序");
            Check(r.Groups[0].Locked, "重排後還是鎖住");
            Check(r.Merge(new[] { 4 }, 4, 9, null, 0, 0, out _) != null, "（對照）沒鎖的組照常移到獨立視窗");

            // 鎖住的兩頁組其中一頁不活著（賣掉、丟掉只是不顯示，組不會解散）：鎖不算數，不擋（審查後改）
            r = Rec(new[] { 1, 2 }, new[] { 3, 4 });
            r.Groups[0].Locked = true;
            Func<int, bool> allAlive = _ => true, twoGone = id => id != 2;
            Check(!TabRecord.LockHolds(r.Groups[0], twoGone) && TabRecord.LockHolds(r.Groups[0], allAlive) && TabRecord.LockHolds(r.Groups[0], null),
                "LockHolds：一頁不活著不算數、兩頁活著算、不知道算");
            Check(r.Merge(new[] { 5 }, 5, 1, null, 0, 0, out _, allAlive) == null, "兩頁都活著：單一視窗併不進來");
            Check(r.Merge(new[] { 5 }, 5, 1, null, 0, 0, out _, null) == null, "清單抓不到（不知道）：照樣擋");
            var lone = r.Merge(new[] { 5 }, 5, 1, null, 7, 8, out _, twoGone);
            // 2.8.1 起：開新的、沒鎖的組，位置用傳進去的（目標視窗現在的位置）；原本沿用舊組、帶著舊的鎖（GPT 審查 #3）
            Check(lone != null && lone.Members.SequenceEqual(new[] { 1, 5 }) && !lone.Locked && lone.X == 7 && lone.Y == 8,
                "只剩一頁活著：別的視窗併得進來，開新的、沒鎖的組，位置是傳進去的");
            Check(r.Groups.All(g0 => g0 == lone || !g0.Contains(1)), "只剩一頁活著：目標不在舊組裡");
            r = Rec(new[] { 1, 2 }, new[] { 3, 4 });
            r.Groups[0].Locked = true;
            Check(r.Merge(new[] { 1 }, 1, 3, null, 0, 0, out _, allAlive) == null, "兩頁都活著：組員移不到別組");
            Check(r.Merge(new[] { 1 }, 1, 3, null, 0, 0, out _, twoGone) != null && r.Find(1) == r.Find(3), "只剩一頁活著：抓它的標題列拖得進別組");
            r = Rec(new[] { 1, 2 });
            r.Groups[0].Locked = true;
            Check(r.Detach(1, allAlive) == null, "兩頁都活著：拆不出來");
            Check(r.Detach(1, twoGone) != null, "只剩一頁活著：不再擋（資料一致）");

            // 鎖跟著組：少一頁鎖還在；剩一頁、解散時鎖跟著消失，之後再併成組是沒鎖的
            r = Rec(new[] { 1, 2, 3 });
            r.Groups[0].Locked = true;
            r.PruneStale(2); // 3 不見了
            Check(r.Groups.Count == 1 && r.Groups[0].Locked, "少一頁：鎖還在");
            r.PruneStale(1); // 2 也不見了，只剩一頁
            Eq(r.Groups.Count, 0, "只剩一頁：組解散、鎖跟著消失");
            var g = r.Merge(new[] { 5 }, 5, 1, null, 0, 0, out _);
            Check(g != null && !g.Locked, "之後再併成組：沒鎖");
        }

        /// <summary>
        /// 鏈條小分頁：13×5 的圖示、寬 19；鎖住時在分頁條的第一格，插入位置、重排的索引換算跳過它（lead）；
        /// 鎖住的組的分頁拖曳中夾在分頁條裡。
        /// 2.8.0 起放上面也照 5B 排：鏈條固定 19×16 在第 0 排最左邊、不換行不拉長，其他分頁在「視窗寬減 18」裡排、往右移 18
        /// （TopChainFixedTest）。這裡的期望值照新的排法；2.6.0 的版本鏈條是 Layout 的第一格、和其他分頁一起換行與拉長。
        /// </summary>
        static void ChainLayoutTest()
        {
            Eq(Rules.ChainIcon.Length, 5, "鏈條圖示 5 列");
            Check(Rules.ChainIcon.All(row => row.Length == 13 && row.All(c => c == '#' || c == '.')), "鏈條圖示每列 13 格、只有 # 與 .");
            Eq(Rules.ChainTabWidth, 19f, "鏈條小分頁寬 19（圖示 13＋左右各 3）");

            // 一排：鏈條小分頁在最左邊，後面的分頁照常接上（相鄰重疊 1）
            var s = Rules.LayoutTop(new[] { 40f, 40f }, 100, 1, true);
            Check(s[0].Row == 0 && s[0].X == 0 && s[0].Width == 19, "鏈條小分頁是第一格（第 0 排最左邊、寬 19）");
            Check(s[1].X == 18 && s[2].X == 57 && s.All(x => x.Row == 0), "後面的分頁接在它後面：18、57");
            // 它佔位置：沒鎖時放得下的，鎖住後換行；上面的排也從 18 開始（鏈條上面空著）
            Eq(Rules.RowCount(Rules.LayoutTop(new[] { 50f, 50f }, 100, 1, false)), 1, "沒鎖：50＋50 一排放得下");
            s = Rules.LayoutTop(new[] { 50f, 50f }, 100, 1, true);
            Check(Rules.RowCount(s) == 2 && s[0].Row == 0 && s[1].Row == 0 && s[2].Row == 1 && s[2].X == 18,
                $"鎖住：多了 18 寬，最後一個換到上面一排、從 18 開始（{s[2].X}）");
            // 多排拉長：只拉其他分頁，鏈條固定 19（2.6.0 時被一起拉到 26）
            s = Rules.LayoutTop(new[] { 60f, 110f }, 120, 1, true);
            Check(s[0].Width == 19 && s[1].X == 18 && s[1].Width == 102 && s[2].Row == 1 && s[2].X == 18 && s[2].Width == 102,
                $"多排時：鏈條 19 不拉長；110 夾到 102（120−18）自己一排，第 0 排的 60 拉到 102（{s[0].Width},{s[1].Width},{s[2].Width}）");

            // 插入位置跳過它：分頁 [50, 50]，第 0 排是 鏈條(0～19)＋第一頁(18～68)，第 1 排是第二頁(18～68)
            s = Rules.LayoutTop(new[] { 50f, 50f }, 100, 1, true);
            Eq(Rules.InsertIndex(s, 0, 5, 1), 0, "拖到鏈條小分頁的左半邊：插在第一頁前面");
            Eq(Rules.InsertIndex(s, 0, 15, 1), 0, "拖到鏈條小分頁的右半邊：還是第一頁前面");
            Eq(Rules.InsertIndex(s, 0, 30, 1), 0, "第一頁的左半邊：第一頁前面");
            Eq(Rules.InsertIndex(s, 0, 60, 1), 1, "第一頁的右半邊：第二頁前面");
            Eq(Rules.InsertIndex(s, 1, 10, 1), 1, "第 1 排鏈條上面的空處：第二頁前面");
            Eq(Rules.InsertIndex(s, 1, 50, 1), 2, "第 1 排右半邊（中線 43 右邊）：最後（分頁數 2，不算鏈條小分頁）");
            Eq(Rules.InsertIndex(s, 0, 5, 0), 0, "（對照）lead 0 時照原本的算法");

            // 重排（拿掉被拖那頁之後的位置）也跳過它：分頁 [40,40,40,30]，寬 100、重疊 2，拖第 1 頁
            // 剩下 [40,40,30] 在 100−17＝83 裡排：第 0 排 鏈條＋17～57＋55～95，第 1 排 17～47
            var widths = new[] { 40f, 40f, 40f, 30f };
            Eq(Rules.LiftedInsertIndex(widths, 1, 100, 2, 0, 5, true), 0, "重排：鏈條小分頁上＝第一頁前面");
            Eq(Rules.LiftedInsertIndex(widths, 1, 100, 2, 0, 30, true), 0, "重排：第一頁左半邊＝第一頁前面");
            Eq(Rules.LiftedInsertIndex(widths, 1, 100, 2, 0, 50, true), 1, "重排：拖回原位附近＝拿掉之後的第 1 個前面");
            Eq(Rules.LiftedInsertIndex(widths, 1, 100, 2, 0, 99, true), 2, "重排：第 0 排最右邊");
            Eq(Rules.LiftedInsertIndex(widths, 1, 100, 2, 1, 99, true), 3, "重排：最後（剩下 3 頁）");
            Eq(Rules.LiftedInsertIndex(widths, 1, 100, 2, 5, 5, true), 3, "重排：高於剩下的最上排＝放最後（不算鏈條小分頁）");
            // 換算成 Reorder：組員的位置不因為鏈條小分頁位移（它不在 ids 裡）
            var ids = new[] { 10, 20, 30, 40 };
            int at = Rules.LiftedInsertIndex(widths, 1, 100, 2, 0, 5, true);
            Check(Rules.ReorderPlan(ids, 20, 1, at, out var before) && before == 10, "拖到鏈條小分頁上放開：插在第一頁（10）前面");
            DragCase("鎖住的組：拖到最前面", ids, 20, at, new[] { 20, 10, 30, 40 }, true);
            at = Rules.LiftedInsertIndex(widths, 1, 100, 2, 0, 50, true);
            Check(!Rules.ReorderPlan(ids, 20, 1, at, out _), "鎖住的組：拖回原位不重排");

            // 鎖住的組的分頁拖不出分頁條：滑鼠夾回分頁條的範圍，影子（半寬 20、半高 8）整個留在裡面
            var b = Rules.LayoutTop(new[] { 40f, 40f }, 100, 1, true); // 右緣 97、一排（上緣 16）
            Rules.ClampToStrip(b, 15, 1, 20, 8, 50, 8, out var cx, out var cy);
            Check(cx == 50 && cy == 8, "在分頁條裡：不動");
            Rules.ClampToStrip(b, 15, 1, 20, 8, -30, 50, out cx, out cy);
            Check(cx == 20 && cy == 8, $"拖到左上外面：停在左邊（{cx},{cy}）");
            Rules.ClampToStrip(b, 15, 1, 20, 8, 500, -40, out cx, out cy);
            Check(cx == 77 && cy == 8, $"拖到右下外面（視窗內容區）：停在右邊（{cx},{cy}）");
            Eq(Rules.LiftedInsertIndex(new[] { 40f, 40f }, 0, 100, 1, (int)Math.Floor(cy / 15), cx, true), 1, "夾在右邊放開：放最後");
            b = Rules.LayoutTop(new[] { 50f, 50f }, 100, 1, true); // 兩排：上緣 31
            Rules.ClampToStrip(b, 15, 1, 25, 8, 30, 200, out cx, out cy);
            Check(cy == 23 && (int)Math.Floor(cy / 15) == 1, $"兩排、拖到上面外面：停在最上排（y {cy}）");
            Rules.ClampToStrip(b, 15, 1, 25, 8, 30, -200, out cx, out cy);
            Check(cy == 8 && (int)Math.Floor(cy / 15) == 0, "兩排、拖到下面外面：停在貼著視窗那排");
            Rules.ClampToStrip(Rules.Layout(new[] { 30f }, 100, 1), 15, 1, 20, 8, 99, 8, out cx, out _);
            Eq(cx, 15f, "範圍比影子窄：放正中間");

            // 插入位置用只夾、不內縮的點（審查後改）：寬的分頁拖得到最前面
            var wideW = new[] { 30f, 100f };
            b = Rules.LayoutTop(wideW, 200, 1, true); // 一排：鏈條 0～19、30 在 18～48、100 在 47～147
            Rules.ClampToStrip(b, 15, 1, 50, 8, -40, 8, out cx, out cy);
            Eq(Rules.LiftedInsertIndex(wideW, 1, 200, 1, 0, cx, true), 1, "（對照）用影子內縮過的點：100 寬的那頁插不到第 0 個");
            Rules.ClampForInsert(b, 15, -40, 8, out var ix, out var iy);
            Check(ix == 0 && iy == 8, $"插入用的點：x 夾到 0（{ix},{iy}）");
            Eq(Rules.LiftedInsertIndex(wideW, 1, 200, 1, (int)Math.Floor(iy / 15), ix, true), 0, "寬的分頁拖到最左邊放開＝第 0 個");
            Rules.ClampForInsert(b, 15, 999, 999, out ix, out iy);
            Check(ix == 147 && iy < 15 && iy > 14.9f, $"插入用的點：右上夾到最寬那排的右緣、最上排以內（{ix},{iy}）");
            Eq(Rules.LiftedInsertIndex(wideW, 0, 200, 1, (int)Math.Floor(iy / 15), ix, true), 1, "拖到右邊外面放開＝最後");
            Rules.ClampForInsert(Rules.LayoutTop(new[] { 50f, 50f }, 100, 1, true), 15, 30, 500, out _, out iy);
            Eq((int)Math.Floor(iy / 15), 1, "兩排：拖到上面外面＝最上排");
            Rules.ClampForInsert(Rules.LayoutTop(new[] { 50f, 50f }, 100, 1, true), 15, 30, -500, out _, out iy);
            Eq(iy, 0f, "拖到下面外面＝貼著視窗那排");

            // 窄視窗、第一頁寬到和鏈條擠不下：2.6.0 時鏈條自己佔第 0 排、被拉到 100；T1 起鏈條固定 19，第一頁夾到 82 和它同一排
            s = Rules.LayoutTop(new[] { 120f }, 100, 1, true);
            Check(s[0].Row == 0 && s[0].Width == 19 && s[1].Row == 0 && s[1].X == 18 && s[1].Width == 82,
                $"鏈條不再自己佔一排：第一頁夾到 82、在 18（{s[1].X},{s[1].Width}）");
            Eq(Rules.InsertIndex(s, 0, 10, 1), 0, "第 0 排左邊（鏈條與第一頁的左半邊）＝第一頁前面");
            Eq(Rules.InsertIndex(s, 0, 90, 1), 1, "第 0 排右邊（第一頁的右半邊，中線 59）＝最後");
            var loneW = new[] { 120f, 40f }; // 第 0 排 鏈條＋82，第 1 排 40（18～58）
            Eq(Rules.LiftedInsertIndex(loneW, 1, 100, 1, 0, 50, true), 0, "重排（拖 40 那頁、剩下一排）：50 在第一頁左半邊＝第一頁前面");
            Eq(Rules.LiftedInsertIndex(loneW, 1, 100, 1, 0, 90, true), 1, "重排（拖 40 那頁）：第一頁右半邊＝最後");
            Eq(Rules.LiftedInsertIndex(loneW, 1, 100, 1, 1, 10, true), 1, "重排（拖 40 那頁）：高於剩下的最上排＝最後");
            Eq(Rules.LiftedInsertIndex(loneW, 0, 100, 1, 0, 5, true), 0, "重排（拖 120 那頁、剩下一排）：鏈條上＝第一頁前面");
            Eq(Rules.LiftedInsertIndex(loneW, 0, 100, 1, 0, 50, true), 1, "重排（拖 120 那頁）：40 那頁的右半邊＝最後");
        }

        /// <summary>
        /// 放上面時鎖住的組照新排法（2.8.0）：鏈條固定、上排從 18 開始、比「視窗寬減 18」還寬的夾到那個寬度；
        /// 沒鎖時和舊排法完全一樣（Layout 與 2.7.0 的 LiftedInsertIndex 照抄一份對照）。
        /// </summary>
        static void TopChainFixedTest()
        {
            float c = Rules.ChainTabWidth;
            var cases = new[]
            {
                (new[] { 40f, 40f, 40f, 30f }, 100f, 2f),
                (new[] { 97f, 65f, 65f, 65f, 75f, 65f, 70f, 97f }, 150f, 1f),
                (new[] { 97f, 70f, 70f, 70f, 88f, 70f, 69f, 94f }, 528f, 1f),
                (new[] { 30f, 150f, 30f }, 100f, 1f),
                (new[] { 110f, 40f, 80f }, 120f, 1f),
                (new[] { 120f, 40f }, 100f, 1f),
                (new float[0], 100f, 1f),
            };
            foreach (var (w, max, ov) in cases)
            {
                string name = $"[{string.Join(",", w)}] 寬 {max}";
                // 沒鎖：和 Layout 一模一樣
                var plain = Rules.Layout(w, max, ov);
                var top = Rules.LayoutTop(w, max, ov, false);
                Check(plain.Count == top.Count && plain.Zip(top, (a, b) => a.Row == b.Row && a.X == b.X && a.Width == b.Width).All(x => x),
                    $"沒鎖時 LayoutTop＝Layout：{name}");
                // 沒鎖：LiftedInsertIndex 和 2.7.0 的版本一樣
                for (int lifted = 0; lifted < w.Length; lifted++)
                    foreach (var (row, x) in new[] { (0, 5f), (0, 50f), (1, 20f), (1, 99f), (2, 60f), (4, 10f) })
                        Eq(Rules.LiftedInsertIndex(w, lifted, max, ov, row, x), OldLiftedInsertIndex(w, lifted, max, ov, row, x),
                            $"沒鎖時重排的位置和 2.7.0 一樣：{name} 拖第 {lifted} 個到 ({row},{x})");

                // 鎖住：第 0 格是鏈條（0, 0, 19），其他是「視窗寬減 18」的 Layout 往右移 18
                float shift = c - ov;
                var locked = Rules.LayoutTop(w, max, ov, true);
                var inner = Rules.Layout(w, max - shift, ov);
                Check(locked.Count == w.Length + 1 && locked[0].Row == 0 && locked[0].X == 0 && locked[0].Width == c, $"鎖住：第 0 格是固定 19 的鏈條：{name}");
                Check(inner.Select((s, i) => locked[i + 1].Row == s.Row && locked[i + 1].X == s.X + shift && locked[i + 1].Width == s.Width).All(x => x),
                    $"鎖住：其他分頁＝在 {max - shift} 寬裡排、往右移 {shift}：{name}");
                Check(locked.Skip(1).All(s => s.X >= shift && s.X + s.Width <= max + 0.001f), $"鎖住：分頁都在 {shift}～{max} 之間（上排也跳過鏈條那一格）：{name}");
            }
            // 長名字（作者知道的代價）：比「視窗寬減 18」還寬的單獨一排、夾到那個寬度
            var s2 = Rules.LayoutTop(new[] { 40f, 200f, 30f }, 120, 1, true);
            Check(s2[2].Row == 1 && s2[2].X == 18 && s2[2].Width == 102, $"長名字夾到 102、單獨一排（{s2[2].Row},{s2[2].X},{s2[2].Width}）");
            Check(s2[1].Row == 0 && s2[1].Width == 102, $"第 0 排照比例拉到 102（{s2[1].Width}）");
            Eq(s2[0].Width, 19f, "鏈條照樣 19");
            // 12 頁排三排（top_fixed.png 的情況）：只有第 0 排最左邊是鏈條，第 1、2 排的第一頁都在 18
            var twelve = Enumerable.Repeat(40f, 12).ToArray();
            var s3 = Rules.LayoutTop(twelve, 176, 1, true);
            Eq(Rules.RowCount(s3), 3, "12 頁在 176 寬裡排三排");
            Check(Enumerable.Range(0, 3).All(r => s3.Where(s => s.Row == r).Min(s => s.X) == (r == 0 ? 0 : 18)), "第 0 排從 0（鏈條），上面的排從 18");
            // 插入位置扣掉鏈條：拖到上面的排的空處（x 小於 18）＝那排第一頁前面
            int firstRow1 = s3.FindIndex(s => s.Row == 1);
            Eq(Rules.InsertIndex(s3, 1, 3, 1), firstRow1 - 1, "上面的排在鏈條正上方的空處：那排第一頁前面");
            // 鎖住時沒有分頁（理論上不會：組至少兩頁）：只有鏈條
            Eq(Rules.LayoutTop(new float[0], 100, 1, true).Count, 1, "沒有分頁：只有鏈條一格");
        }

        /// <summary>2.7.0 的 LiftedInsertIndex（lead 0），對照「沒鎖時的排法完全不變」。</summary>
        static int OldLiftedInsertIndex(IList<float> widths, int lifted, float maxWidth, float overlap, int row, float x)
        {
            var rest = new List<float>();
            for (int i = 0; i < widths.Count; i++)
                if (i != lifted) rest.Add(widths[i]);
            var slots = Rules.Layout(rest, maxWidth, overlap);
            if (row >= Rules.RowCount(slots)) return rest.Count;
            return Rules.InsertIndex(slots, row, x);
        }

        /// <summary>
        /// 分頁條放左邊（2.8.0）：第 0 欄貼著視窗、從頂端往下、排不下往左再開一欄（每欄至少一頁），
        /// 每欄寬照那欄最寬的、夾到上限（是設定的左側分頁最寬，不是視窗寬；這裡多半給 176，比測試的名字都寬）；
        /// 鎖住時鏈條在第 0 欄最上面、每欄從 15 開始。插入位置、重排、範圍、夾住照放上面換方向。
        /// 單位：分頁高 16、共用外框 1（step 15）；u＝往左多遠、v＝往下多遠。
        /// </summary>
        static void LeftLayoutTest()
        {
            const float h = 16, ov = 1;
            // 一欄放得下：從視窗頂端往下，相鄰共用一條線
            var b = Rules.LayoutLeft(new[] { 40f, 60f, 30f }, false, h, ov, 149, 176);
            Eq(b.Columns, 1, "一欄放得下");
            Check(b.Slots.Select(s => (s.Row, s.X, s.Width)).SequenceEqual(new[] { (0, 0f, 16f), (0, 15f, 16f), (0, 30f, 16f) }),
                $"從 v 0 往下排、step 15：{string.Join(" ", b.Slots.Select(s => $"({s.Row},{s.X})"))}");
            Check(b.ColWidth[0] == 60 && b.ColStart[0] == 0 && b.Outer == 60 && b.Bottom == 46, $"欄寬照最寬的 60、整條 60×46（{b.Outer}×{b.Bottom}）");
            Check(b.CellWidth(0) == 60 && b.CellWidth(2) == 60 && b.CellRight(1) == 0, "同一欄的分頁一樣寬、右緣貼著視窗");
            Eq(b.Lead, 0, "沒鎖：沒有鏈條那一格");

            // 換欄：視窗高 50，一欄放 3 頁（30＋16＝46 ≤ 50，45＋16 放不下）；每欄寬度各自照最寬的
            var seven = new[] { 40f, 60f, 30f, 50f, 20f, 70f, 25f };
            b = Rules.LayoutLeft(seven, false, h, ov, 50, 176);
            Eq(b.Columns, 3, "七頁在高 50 的視窗：三欄");
            Check(b.Slots.Select(s => s.Row).SequenceEqual(new[] { 0, 0, 0, 1, 1, 1, 2 }), $"每欄 3 頁：{string.Join(",", b.Slots.Select(s => s.Row))}");
            Check(b.Slots.Select(s => s.X).SequenceEqual(new[] { 0f, 15f, 30f, 0f, 15f, 30f, 0f }), "每欄都從頂端開始");
            Check(b.ColWidth.SequenceEqual(new[] { 60f, 70f, 25f }), $"欄寬各自照最寬的：{string.Join(",", b.ColWidth)}");
            Check(b.ColStart.SequenceEqual(new[] { 0f, 59f, 128f }), $"往左排、相鄰共用一條線：{string.Join(",", b.ColStart)}");
            Check(b.Outer == 153 && b.Bottom == 46, $"整條 153×46（{b.Outer}×{b.Bottom}）");
            Check(b.CellWidth(3) == 70 && b.CellRight(3) == 59 && b.CellWidth(6) == 25 && b.CellRight(6) == 128, "第 1、2 欄的分頁照那欄的寬與位置");
            // 寬度有上限（左側分頁最寬；固定上限的測試在 LeftWidthTest）
            b = Rules.LayoutLeft(new[] { 300f, 40f }, false, h, ov, 149, 100);
            Eq(b.ColWidth[0], 100f, "比上限寬的名字：欄寬夾到上限 100");
            // 視窗矮到放不下一頁：每欄照放一頁
            b = Rules.LayoutLeft(new[] { 40f, 50f }, false, h, ov, 10, 176);
            Check(b.Columns == 2 && b.Slots[0].Row == 0 && b.Slots[1].Row == 1 && b.Slots[1].X == 0, "視窗比一頁矮：每欄一頁");
            Eq(Rules.LayoutLeft(new float[0], false, h, ov, 50, 176).Columns, 0, "沒有分頁：沒有欄");

            // 鎖住：鏈條 19×16 在第 0 欄最上面、右緣貼著視窗；每欄都從 15 開始，高 50 時一欄放 2 頁（15、30）
            var five = new[] { 40f, 60f, 30f, 50f, 20f };
            b = Rules.LayoutLeft(five, true, h, ov, 50, 176);
            Eq(b.Lead, 1, "鎖住：第 0 格是鏈條");
            Check(b.Slots[0].Row == 0 && b.Slots[0].X == 0 && b.CellWidth(0) == 19 && b.CellRight(0) == 0, "鏈條在 (−19, 0)～(0, 16)：寬 19、右緣貼著視窗");
            Check(b.Slots.Skip(1).Select(s => (s.Row, s.X)).SequenceEqual(new[] { (0, 15f), (0, 30f), (1, 15f), (1, 30f), (2, 15f) }),
                $"第 0 欄與第 1 欄起都從 15 開始：{string.Join(" ", b.Slots.Skip(1).Select(s => $"({s.Row},{s.X})"))}");
            Check(b.ColWidth.SequenceEqual(new[] { 60f, 50f, 20f }), $"欄寬照分頁，鏈條不拉長：{string.Join(",", b.ColWidth)}");
            Eq(Rules.LayoutLeft(new[] { 10f }, true, h, ov, 50, 176).ColWidth[0], 19f, "第 0 欄至少鏈條的寬");

            // 插入位置（照原本的排法；沒鎖的七頁、高 50）：哪一欄看 u、欄裡看 v
            b = Rules.LayoutLeft(seven, false, h, ov, 50, 176);
            Eq(Rules.InsertIndexLeft(b, 10, 5), 0, "第 0 欄第一頁的上半：插在它前面");
            Eq(Rules.InsertIndexLeft(b, 10, 20), 1, "第 0 欄第二頁的上半（中線 23）：插在第二頁前面");
            Eq(Rules.InsertIndexLeft(b, 10, 45), 3, "第 0 欄最下面：插在這欄最後一個後面");
            Eq(Rules.InsertIndexLeft(b, -5, 5), 0, "在視窗裡面（u < 0）算第 0 欄");
            Eq(Rules.InsertIndexLeft(b, 59, 5), 0, "兩欄共用的那條線算內側那欄");
            Eq(Rules.InsertIndexLeft(b, 70, 5), 3, "第 1 欄最上面：第四頁前面");
            Eq(Rules.InsertIndexLeft(b, 140, 40), 7, "第 2 欄最下面：最後");
            Eq(Rules.InsertIndexLeft(b, 500, 0), 6, "超出最外欄：夾回最外欄");
            Eq(Rules.InsertIndexLeft(Rules.LayoutLeft(new float[0], false, h, ov, 50, 176), 5, 5), 0, "沒有分頁：插在 0");
            // 鎖住：拖到鏈條上＝第一頁前面；第 1 欄鏈條旁邊的空處＝那欄第一頁前面
            b = Rules.LayoutLeft(five, true, h, ov, 50, 176);
            Eq(Rules.InsertIndexLeft(b, 5, 3), 0, "鎖住：拖到鏈條小分頁上＝第一頁前面");
            Eq(Rules.InsertIndexLeft(b, 5, 20), 0, "鎖住：第一頁的上半＝第一頁前面");
            Eq(Rules.InsertIndexLeft(b, 5, 40), 2, "鎖住：第 0 欄最下面＝第三頁前面（不算鏈條）");
            Eq(Rules.InsertIndexLeft(b, 70, 5), 2, "鎖住：第 1 欄最上面的空處＝第三頁前面");
            Eq(Rules.InsertIndexLeft(b, 200, 40), 5, "鎖住：超出最外欄的最下面＝最後（分頁數 5）");

            // 在自己的分頁條裡重排：照拿掉被拖那頁之後的排法；超出剩下的最外欄＝放最後
            var four = new[] { 40f, 60f, 30f, 50f };
            Eq(Rules.LiftedInsertIndexLeft(four, 1, false, h, ov, 50, 176, 10, 5), 0, "重排：最上面＝第一頁前面");
            Eq(Rules.LiftedInsertIndexLeft(four, 1, false, h, ov, 50, 176, 10, 20), 1, "重排：拖回原位附近＝拿掉之後的第 1 個前面");
            Eq(Rules.LiftedInsertIndexLeft(four, 1, false, h, ov, 50, 176, 10, 46), 3, "重排：這欄最下面＝最後");
            Eq(Rules.LiftedInsertIndexLeft(four, 1, false, h, ov, 50, 176, 60, 5), 3, "重排：超出剩下的最外欄（剩下一欄、寬 50）＝放最後");
            foreach (int from in new[] { 0, 2, 3 })
                for (int to = 0; to < four.Length; to++)
                    foreach (var (u, v) in new[] { (10f, 5f), (10f, 40f), (55f, 20f), (90f, 5f) })
                        Check(Rules.LiftedInsertIndexLeft(Rules.MoveTo(four, from, to), to, false, h, ov, 50, 176, u, v) ==
                              Rules.LiftedInsertIndexLeft(four, from, false, h, ov, 50, 176, u, v),
                            $"沒有回饋：拖第 {from} 個畫在第 {to} 個，({u},{v}) 算出來一樣");
            // 鎖住的重排：拖第 0 頁，剩下 [60,30｜50,20]（每欄從 15 開始）
            Eq(Rules.LiftedInsertIndexLeft(five, 0, true, h, ov, 50, 176, 5, 3), 0, "鎖住重排：鏈條上＝第一頁前面");
            Eq(Rules.LiftedInsertIndexLeft(five, 0, true, h, ov, 50, 176, 70, 20), 2, "鎖住重排：第 1 欄第一頁的上半＝拿掉之後的第 2 個前面");
            Eq(Rules.LiftedInsertIndexLeft(five, 0, true, h, ov, 50, 176, 200, 20), 4, "鎖住重排：超出最外欄＝最後");

            // 範圍（審查後改）：別人的分頁條逐欄判斷（那欄最後一頁的下緣以內）；自己的分頁條是外框再加容忍範圍：
            // 左緣多一欄（被拖那頁自己的寬）、下緣到視窗底、往視窗裡多 20（標題列的高度）
            b = Rules.LayoutLeft(seven, false, h, ov, 50, 176); // 153×46；第 2 欄（128～153）只有一頁，下緣 16
            Check(Rules.InStripAreaLeft(b, 50, 40), "別人的分頁條：第 0 欄裡");
            Check(Rules.InStripAreaLeft(b, 150, 10), "別人的分頁條：最外欄那一頁上");
            Check(!Rules.InStripAreaLeft(b, 150, 40), "別人的分頁條：短的最外欄下面的空處不算（底下的視窗拖得到）");
            Check(!Rules.InStripAreaLeft(b, 154, 10), "別人的分頁條：超出最外欄就不算");
            Check(!Rules.InStripAreaLeft(b, 10, 47), "別人的分頁條：低於那欄最下面那頁就不算");
            Check(!Rules.InStripAreaLeft(b, -1, 10), "別人的分頁條：在視窗裡面（u < 0）不算，沒有往裡的緩衝");
            Check(Rules.InOwnStripAreaLeft(b, 50, 25, 20, 150, 40), "自己的分頁條：短的最外欄下面也算（外框）");
            Check(Rules.InOwnStripAreaLeft(b, 50, 25, 20, 170, 48), "自己的分頁條：左緣多一欄、寬是被拖那頁的 25（到 177）、下緣到視窗底 50");
            Check(!Rules.InOwnStripAreaLeft(b, 50, 25, 20, 178, 10), "自己的分頁條：再外面就不算");
            Check(Rules.InOwnStripAreaLeft(b, 50, 70, 20, 200, 10), "自己的分頁條：被拖的是 70 寬那頁時多到 222");
            Check(!Rules.InOwnStripAreaLeft(b, 50, 25, 20, 10, 51), "自己的分頁條：低於視窗底不算");
            Check(Rules.InOwnStripAreaLeft(b, 50, 25, 20, -1, 20) && Rules.InOwnStripAreaLeft(b, 50, 25, 20, -19, 20),
                "自己的分頁條：往視窗裡 1、19 還算（游標滑進視窗一點點不會變成拆出來）");
            Check(!Rules.InOwnStripAreaLeft(b, 50, 25, 20, -21, 20), "自己的分頁條：往視窗裡 21 就不算");
            Eq(Rules.LiftedInsertIndexLeft(four, 1, false, h, ov, 50, 176, -1, 20), 1, "滑進視窗 1：照第 0 欄的高度重排（拖回原位附近）");
            Eq(Rules.LiftedInsertIndexLeft(four, 1, false, h, ov, 50, 176, -19, 5), 0, "滑進視窗 19：照第 0 欄的高度重排（最上面）");
            // 10 頁、一欄 9 頁（視窗高 149）：第 1 欄只有一頁
            var ten = Enumerable.Repeat(40f, 10).ToArray();
            b = Rules.LayoutLeft(ten, false, h, ov, 149, 176);
            Check(b.Columns == 2 && b.Slots.Count(x => x.Row == 0) == 9 && b.ColumnBottom(1) == 16, $"10 頁、一欄 9 頁：第 1 欄一頁（下緣 {b.ColumnBottom(1)}）");
            Check(Rules.InStripAreaLeft(b, 60, 8), "別人的分頁條：第 1 欄第 1 頁上算");
            Check(!Rules.InStripAreaLeft(b, 60, 30), "別人的分頁條：第 1 欄第 1 頁下面不算");
            Check(Rules.InOwnStripAreaLeft(b, 149, 40, 20, 60, 30), "自己的分頁條：同一點算（外框）");

            // 夾住（鎖住的組的分頁拖不出自己的分頁條）：鎖住的五頁，整條 128×46
            b = Rules.LayoutLeft(five, true, h, ov, 50, 176);
            Check(b.Outer == 128 && b.Bottom == 46, $"鎖住的五頁：整條 {b.Outer}×{b.Bottom}");
            Rules.ClampToStripLeft(b, 30, 8, 50, 20, out var cu, out var cv);
            Check(cu == 50 && cv == 20, "在分頁條裡：不動");
            Rules.ClampToStripLeft(b, 30, 8, -50, 100, out cu, out cv);
            Check(cu == 30 && cv == 38, $"拖到右下外面（視窗裡、比分頁條低）：影子停在邊上（{cu},{cv}）");
            Rules.ClampToStripLeft(b, 30, 8, 500, -9, out cu, out cv);
            Check(cu == 98 && cv == 8, $"拖到左上外面：影子停在邊上（{cu},{cv}）");
            Rules.ClampForInsertLeft(b, -50, 100, out var iu, out var iv);
            Check(iu == 0 && Math.Abs(iv - 45.99f) < 0.0001f, $"插入用的點只夾、不內縮（下緣少 0.01）（{iu},{iv}）");
            Eq(Rules.LiftedInsertIndexLeft(five, 1, true, h, ov, 50, 176, iu, iv), 2, "夾在第 0 欄最下面放開：那欄的最後（拿掉第 1 頁後第 0 欄是 40、30，插在 50 前面）");
            Rules.ClampForInsertLeft(b, 999, -5, out iu, out iv);
            Check(Math.Abs(iu - 127.99f) < 0.0001f && iv == 0, $"插入用的點：左上夾到最外欄的左緣（少 0.01）、頂端（{iu},{iv}）");
            Eq(Rules.LiftedInsertIndexLeft(five, 1, true, h, ov, 50, 176, iu, iv), 4, "拖到左邊外面放開：剩下的排法只有兩欄、128 超出最外欄＝最後");
            Rules.ClampToStripLeft(Rules.LayoutLeft(new[] { 30f }, false, h, ov, 50, 176), 40, 8, 5, 8, out cu, out _);
            Eq(cu, 15f, "範圍比影子窄：放正中間");
            // 插入用的點夾到最外欄左緣少 0.01（審查後改）：拿掉被拖那頁後最外欄的左緣不變時，u＝Outer 照 v 算、不是放最後。
            // 八頁 [七頁＋25]，拖最後一頁：剩下就是那七頁，最外欄左緣一樣是 153
            var eight = seven.Concat(new[] { 25f }).ToArray();
            b = Rules.LayoutLeft(eight, false, h, ov, 50, 176);
            Eq(b.Outer, 153f, "八頁的最外欄左緣 153（和拿掉最後一頁後一樣）");
            Eq(Rules.LiftedInsertIndexLeft(eight, 7, false, h, ov, 50, 176, 153.004f, 5), 7, "（對照）換算回來多一點點（153.004）：被當成超出最外欄、放最後");
            Rules.ClampForInsertLeft(b, 153.004f, 5, out iu, out iv);
            Check(iu < 153f, $"插入用的點夾在最外欄左緣以內（{iu}）");
            Eq(Rules.LiftedInsertIndexLeft(eight, 7, false, h, ov, 50, 176, iu, iv), 6, "夾過的點：照 v 算，最外欄最上面＝第 7 頁前面");
            Rules.ClampForInsertLeft(b, 153f, 5, out iu, out iv);
            Eq(Rules.LiftedInsertIndexLeft(eight, 7, false, h, ov, 50, 176, iu, iv), 6, "u＝Outer 夾過：照 v 算");
        }

        /// <summary>
        /// 設定「分頁條位置」（2.8.0）：下拉的選項是英文 Top、Left（存進設定檔），預設 Top、不認得的當 Top；
        /// 定義是第一欄（第 26 輪以前是最後一欄）；Tabs 每幀讀、出錯當作放上面；分頁條換邊要重畫、跑出畫面左邊往右推。讀原始碼查。
        /// </summary>
        static void SideSettingTest()
        {
            Check(Rules.SideChoices.SequenceEqual(new[] { "Top", "Left" }), "選項是 Top、Left（照這個順序）");
            Check(Rules.SideChoices.Contains(Rules.SideDefault) && Rules.SideDefault == "Top", "預設 Top，而且在選項裡（不然遊戲載入時換回預設）");
            Eq(Rules.SideEntryName, "TabStripSide", "設定的 key");
            Eq(Rules.ParseSide("Left"), Rules.StripSide.Left, "Left＝放左邊");
            Eq(Rules.ParseSide("Top"), Rules.StripSide.Top, "Top＝放上面");
            foreach (var v in new[] { null, "", "left", "Right", "Bottom", " Left" })
                Eq(Rules.ParseSide(v), Rules.StripSide.Top, $"不認得的值「{v ?? "null"}」當成放上面");

            var root = FindModRoot();
            Check(root != null, "找得到 mod 的資料夾，裡面有 mod/src");
            if (root == null) return;
            string Read(string name) => string.Join("\n", File.ReadAllText(Path.Combine(root, "mod", "src", name)).Replace("\r\n", "\n")
                .Split('\n').Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
            string Body(string src, string signature)
            {
                int i = src.IndexOf(signature, StringComparison.Ordinal);
                if (i < 0) return "";
                int j = src.IndexOf("\n        }\n", i, StringComparison.Ordinal);
                return j < 0 ? src.Substring(i) : src.Substring(i, j - i);
            }

            var settings = Read("Settings.cs");
            var init = Body(settings, "internal static void Init()");
            int side = init.IndexOf("cfg.Define(Rules.SideEntryName, Rules.SideDefault, Section, () => Loc.Get(\"cfg_side\"), Rules.SideChoices, () => Loc.Get(\"cfg_side_tip\"));", StringComparison.Ordinal);
            Check(side >= 0, "Settings.Init：分頁條位置的選項 Rules.SideChoices、標籤與說明 cfg_side、cfg_side_tip");
            // 設定視窗照 Define 的順序：分頁條位置 → 左側分頁最寬 → 下一頁 → 上一頁 → 合併時變透明 → 物品直接放進分頁
            // → 鎖住時固定分頁順序（2.9.0 起排在最後）
            var order = new[] { "cfg.Define(Rules.SideEntryName,", "cfg.Define(Rules.LeftWidthEntryName,", "cfg.Define(NextEntry,", "cfg.Define(PrevEntry,",
                                "cfg.Define(FadeEntry,", "cfg.Define(DropEntry,", "cfg.Define(KeepOrderEntry," }
                .Select(s => init.IndexOf(s, StringComparison.Ordinal)).ToArray();
            Check(order.All(i => i >= 0) && order.Zip(order.Skip(1), (a, c) => a < c).All(x => x),
                  $"Settings.Init：定義順序是分頁條位置、左側分頁最寬、下一頁、上一頁、變透明、直接放進分頁、固定分頁順序（{string.Join(",", order)}）");
            Eq(Regex.Matches(init, @"cfg\.Define\(").Count, 7, "Settings.Init：剛好七個設定");
            Check(order[0] >= 0 && init.IndexOf("cfg.Define(", StringComparison.Ordinal) == order[0], "Settings.Init：分頁條位置是第一欄");
            Check(!init.Contains("requiresRestart"), "Settings.Init：不標 requiresRestart，按套用就生效");
            Check(Regex.Replace(settings, @"\s+", "").Contains("internalstaticboolStripOnLeft=>Rules.ParseSide(_side!=null?_side.Value:Rules.SideDefault)==Rules.StripSide.Left;"),
                  "Settings.StripOnLeft：照 Rules.ParseSide，還沒讀設定時當作放上面");
            Check(Body(settings, "internal static string Describe()").Contains("分頁條位置"), "Settings.Describe：log 寫出分頁條的位置（Init 與進店鋪畫面）");

            var tabs = Read("Tabs.cs");
            var update = Body(tabs, "static void UpdateStrips(");
            Check(update.Contains("bool left = SideSetting();") && Regex.Matches(update, @"spec\.Left = left;").Count == 2,
                  "Tabs.UpdateStrips：每幀讀一次設定，兩種分頁條（組的、獨立視窗加預告的）都照它");
            var sideSetting = Body(tabs, "static bool SideSetting()");
            Check(sideSetting.Contains("Settings.StripOnLeft") && sideSetting.Contains("catch") && sideSetting.Contains("left = false;"),
                  "Tabs.SideSetting：讀設定出錯時當作放上面");
            Check(sideSetting.Contains("設定換了"), "Tabs.SideSetting：換邊時記一行除錯 log");
            var show = Body(tabs, "static void ShowStrip(");
            Check(show.Contains("strip.OverflowLeft()") && show.Contains("p.x + overLeft") && show.Contains("視窗往右推"),
                  "Tabs.ShowStrip：分頁條跑出畫面左邊時把視窗往右推、記除錯 log");
            Check(show.IndexOf("if (_mode != Mode.Idle || spec.PreviewAt >= 0 || g == null) return;", StringComparison.Ordinal) is int guard &&
                  guard >= 0 && guard < show.IndexOf("strip.OverflowLeft()", StringComparison.Ordinal),
                  "Tabs.ShowStrip：拖曳中、有預告分頁時不推（和往下推同一個條件）");

            var strip = Read("TabStrip.cs");
            // 換了放左右、放左邊時視窗高度變了要重畫：比對本身在 StripShownTest 直接測，這裡查 Show 有把它們交給比對
            var stripShow = Body(strip, "internal void Show(StripSpec spec)");
            Check(stripShow.Contains("_shown.Matches(spec, h, fontSize, maxWidth, maxHeight, palette.Name)") &&
                  stripShow.Contains("float maxHeight = GameWindows.Height(Window);"),
                  "TabStrip.Show：視窗高度交給比對（放左右在 spec 裡，StripShown 照放左右決定看不看高度）");
            Check(Body(strip, "internal float OverflowTop()").Contains("if (!Visible || _left) return 0f;"), "TabStrip.OverflowTop：放左邊時不往下推");
            // 推不動（審查後加）：先看 PushBlocked、推完沒真的動就 MarkPushBlocked，不每幀 Place、不每幀記 log
            Check(show.IndexOf("strip.PushBlocked(", StringComparison.Ordinal) is int blocked && blocked >= 0 &&
                  blocked < show.IndexOf("strip.OverflowTop()", StringComparison.Ordinal), "Tabs.ShowStrip：推不動時先跳過，不再 Place");
            Check(show.Contains("if (Math.Abs(q.y - p.y) < 0.5f) stuck = true;") && show.Contains("if (Math.Abs(q.x - p.x) < 0.5f) stuck = true;") &&
                  show.Contains("strip.MarkPushBlocked("), "Tabs.ShowStrip：往下推、往右推完位置沒變（差不到 0.5）就記成推不動");
            // 自己的分頁條的容忍範圍要知道被拖的是哪頁（左緣多一欄＝它的寬）；別組的分頁條逐欄判斷（Contains 也是）
            Check(tabs.Contains("strip.ContainsBase(mouse, cam, true, _pressId)"), "Tabs.FindTarget：自己的分頁條把被拖的那頁傳給 ContainsBase");
            var contains = Body(strip, "internal bool Contains(Vector2 screen, Camera cam)");
            Check(contains.Contains("Rules.InStripAreaLeft(_leftSlots,"), "TabStrip.Contains：放左邊時照畫出來的排法逐欄判斷，不用根物件的矩形");
            var containsBase = Body(strip, "internal bool ContainsBase(");
            Check(containsBase.Contains("Rules.InOwnStripAreaLeft(") && containsBase.Contains("GameWindows.TitleBarHeight(Window)"),
                  "TabStrip.ContainsBase：放左邊時自己的分頁條往視窗裡多標題列的高度");
        }

        /// <summary>
        /// 設定「左側分頁最寬」（2.8.0）：放左邊時一欄最寬是固定的上限（48～240、預設 112），不看目前的視窗；
        /// 讀設定時夾在範圍裡；放上面照舊看視窗寬。排法的部分測 Rules，接線（每幀讀、傳給分頁條、只在放左邊用）讀原始碼查。
        /// </summary>
        static void LeftWidthTest()
        {
            const float h = 16, ov = 1;
            Eq(Rules.LeftWidthEntryName, "LeftTabMaxWidth", "設定的 key");
            Check(Rules.LeftWidthDefault == 112 && Rules.LeftWidthMin == 48 && Rules.LeftWidthMax == 240, "範圍 48～240、預設 112");
            // 夾值：範圍內不動、範圍外夾到邊上（設定檔可以手改）
            foreach (var (v, want) in new[] { (112, 112), (48, 48), (240, 240), (100, 100), (47, 48), (0, 48), (-5, 48), (int.MinValue, 48), (241, 240), (1000, 240), (int.MaxValue, 240) })
                Eq(Rules.ClampLeftWidth(v), want, $"讀設定夾值：{v} → {want}");

            // 上限：放左邊是設定值、不看視窗寬；沒設（0）用預設；放上面是視窗寬
            foreach (var ww in new[] { 64f, 112f, 300f })
            {
                Eq(Rules.StripMaxWidth(true, 112, ww), 112f, $"放左邊、視窗寬 {ww}：上限照設定 112");
                Eq(Rules.StripMaxWidth(true, 0, ww), 112f, $"放左邊、沒設、視窗寬 {ww}：上限用預設 112");
                Eq(Rules.StripMaxWidth(false, 112, ww), ww, $"放上面、視窗寬 {ww}：上限是視窗寬");
            }
            Eq(Rules.StripMaxWidth(true, 48, 300), 48f, "放左邊、設定 48：上限 48（視窗再寬也一樣）");
            Eq(Rules.StripMaxWidth(true, 240, 64), 240f, "放左邊、設定 240：上限 240（窄視窗旁邊照樣這麼寬，接受的代價）");

            // 同樣的分頁、不同的視窗寬（腰包 64、側背包（小）112、寬的 300）：排法完全一樣（換分頁時分頁條不跳）
            var names = new[] { 30f, 90f, 150f, 40f };
            string Shape(Rules.LeftStrip s) =>
                $"{string.Join(" ", s.Slots.Select(x => $"({x.Row},{x.X})"))}|{string.Join(",", s.ColWidth)}|{string.Join(",", s.ColStart)}|{s.Outer}×{s.Bottom}";
            var shapes = new[] { 64f, 112f, 300f }.Select(ww => Shape(Rules.LayoutLeft(names, false, h, ov, 149, Rules.StripMaxWidth(true, 112, ww)))).ToList();
            Check(shapes.Distinct().Count() == 1, $"不同視窗寬的排法一樣：{string.Join(" ／ ", shapes)}");
            // 對照舊做法（上限＝視窗寬）：這組名字在 64 和 112 寬時排得不一樣，上面的「排法一樣」才真的驗到上限不看視窗寬
            Check(Shape(Rules.LayoutLeft(names, false, h, ov, 149, 64f)) != Shape(Rules.LayoutLeft(names, false, h, ov, 149, 112f)),
                "對照：上限跟著視窗寬（舊做法）時，64 和 112 的排法不同");
            var at112 = Rules.LayoutLeft(names, false, h, ov, 149, Rules.StripMaxWidth(true, 112, 64));
            Eq(at112.ColWidth[0], 112f, "長名字（150）夾到上限 112，不是腰包的 64");
            // 鎖住時也一樣
            var lockedShapes = new[] { 64f, 300f }.Select(ww => Shape(Rules.LayoutLeft(names, true, h, ov, 149, Rules.StripMaxWidth(true, 112, ww)))).ToList();
            Check(lockedShapes.Distinct().Count() == 1, "鎖住時不同視窗寬的排法也一樣");
            // 一欄排幾頁照樣看視窗高：高 50 時一欄 3 頁，換欄了，但欄寬一樣照上限夾
            var tall = Rules.LayoutLeft(names, false, h, ov, 50, 112);
            Check(tall.Columns == 2 && tall.ColWidth[0] == 112 && tall.ColWidth[1] == 40, $"視窗矮一點換成兩欄、欄寬照上限夾：{string.Join(",", tall.ColWidth)}");

            // 上限在範圍兩端的排法
            var min = Rules.LayoutLeft(new[] { 30f, 60f, 300f }, false, h, ov, 50, Rules.LeftWidthMin);
            Check(min.Columns == 1 && min.ColWidth[0] == 48 && min.Outer == 48, $"上限 48：60、300 都夾到 48（{min.ColWidth[0]}，整條 {min.Outer}）");
            Eq(Rules.LayoutLeft(new[] { 30f, 40f }, false, h, ov, 50, Rules.LeftWidthMin).ColWidth[0], 40f, "上限 48：比它窄的名字照自然寬度（40）");
            var max = Rules.LayoutLeft(new[] { 200f, 300f, 30f }, false, h, ov, 50, Rules.LeftWidthMax);
            Check(max.ColWidth[0] == 240 && max.Outer == 240, $"上限 240：300 夾到 240（{max.ColWidth[0]}）");
            Eq(Rules.LayoutLeft(new[] { 200f, 30f }, false, h, ov, 50, Rules.LeftWidthMax).ColWidth[0], 200f, "上限 240：200 照自然寬度");
            var minTwo = Rules.LayoutLeft(new[] { 100f, 30f, 30f, 200f }, false, h, ov, 50, Rules.LeftWidthMin);
            Check(minTwo.ColWidth.SequenceEqual(new[] { 48f, 48f }) && minTwo.ColStart.SequenceEqual(new[] { 0f, 47f }) && minTwo.Outer == 95,
                  $"上限 48、兩欄：每欄 48、相鄰共用一條線（{string.Join(",", minTwo.ColStart)}，整條 {minTwo.Outer}）");
            // 重排與插入位置也照上限：剩下 [40,30,50] 一欄，u 49 在上限 48 時超出最外欄（放最後），在上限 112 時（欄寬 50）落在第 0 欄
            var four = new[] { 40f, 60f, 30f, 50f };
            Eq(Rules.LiftedInsertIndexLeft(four, 1, false, h, ov, 50, 48, 49, 5), 3, "重排、上限 48：u 49 超出夾過的欄（48）＝放最後");
            Eq(Rules.LiftedInsertIndexLeft(four, 1, false, h, ov, 50, 112, 49, 5), 0, "重排、上限 112：u 49 在欄寬 50 裡＝第一頁前面");

            var root = FindModRoot();
            Check(root != null, "找得到 mod 的資料夾，裡面有 mod/src");
            if (root == null) return;
            string Read(string name) => string.Join("\n", File.ReadAllText(Path.Combine(root, "mod", "src", name)).Replace("\r\n", "\n")
                .Split('\n').Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
            string Body(string src, string signature)
            {
                int i = src.IndexOf(signature, StringComparison.Ordinal);
                if (i < 0) return "";
                int j = src.IndexOf("\n        }\n", i, StringComparison.Ordinal);
                return j < 0 ? src.Substring(i) : src.Substring(i, j - i);
            }
            string Compact(string s) => Regex.Replace(s, @"\s+", "");

            var settings = Read("Settings.cs");
            var init = Body(settings, "internal static void Init()");
            Check(init.Contains("cfg.Define(Rules.LeftWidthEntryName, Rules.LeftWidthDefault, Section, () => Loc.Get(\"cfg_maxw\"), Rules.LeftWidthMin, Rules.LeftWidthMax, () => Loc.Get(\"cfg_maxw_tip\"));"),
                  "Settings.Init：整數設定給了 min、max（遊戲畫成滑桿），標籤與說明 cfg_maxw、cfg_maxw_tip");
            Check(Compact(settings).Contains("internalstaticintLeftTabMaxWidth=>Rules.ClampLeftWidth(_leftWidth!=null?_leftWidth.Value:Rules.LeftWidthDefault);"),
                  "Settings.LeftTabMaxWidth：讀的時候再夾一次，還沒讀設定時用預設");
            Check(Body(settings, "internal static string Describe()").Contains("左側分頁最寬：{LeftTabMaxWidth}"), "Settings.Describe：log 寫出左側分頁最寬");

            var tabs = Read("Tabs.cs");
            var update = Body(tabs, "static void UpdateStrips(");
            Check(update.Contains("float leftMax = LeftWidthSetting();") && Regex.Matches(update, @"spec\.LeftMaxWidth = leftMax;").Count == 2,
                  "Tabs.UpdateStrips：每幀讀一次，兩種分頁條（組的、獨立視窗加預告的）都帶上");
            var widthSetting = Body(tabs, "static float LeftWidthSetting()");
            Check(widthSetting.Contains("Settings.LeftTabMaxWidth") && widthSetting.Contains("catch") && widthSetting.Contains("width = Rules.LeftWidthDefault;"),
                  "Tabs.LeftWidthSetting：讀設定出錯時用預設");
            Check(widthSetting.Contains("設定換了：左側分頁最寬"), "Tabs.LeftWidthSetting：值換了記一行除錯 log");

            var strip = Read("TabStrip.cs");
            var show = Body(strip, "internal void Show(StripSpec spec)");
            Check(show.Contains("float maxWidth = Rules.StripMaxWidth(spec.Left, spec.LeftMaxWidth, GameWindows.Width(Window));"),
                  "TabStrip.Show：上限照 Rules.StripMaxWidth（放左邊是設定值、放上面是視窗寬）");
            Eq(Regex.Matches(strip, @"GameWindows\.Width\(").Count, 1, "TabStrip：視窗寬只在 Show 算上限時讀（放左邊的排法、範圍、插入位置都用 _maxWidth）");
            Check(show.Contains("_shown.Matches(spec, h, fontSize, maxWidth, maxHeight, palette.Name)") &&
                  show.Contains("new StripShown(spec, h, fontSize, maxWidth, maxHeight, palette.Name)"),
                  "TabStrip.Show：上限交給比對與記下的內容（改了設定要重畫；放左邊換視窗寬不重畫，上限照 Rules.StripMaxWidth）");
        }

        /// <summary>
        /// 分頁條上次畫好的內容（2.8.1 起，StripShown）：同樣的內容算一樣、每一欄改了算不一樣、
        /// 名稱內容一樣但是不同的字串物件算一樣、浮點數照以前簽名的精度量化、放上面時視窗高度不算、放左邊時算。
        /// </summary>
        static void StripShownTest()
        {
            StripSpec Spec(params string[] labels)
            {
                var s = new StripSpec { Active = 1, PreviewAt = -1, Hover = -1, Dim = -1, LiftedFrom = -1, LeftMaxWidth = 112 };
                foreach (var l in labels) { s.Ids.Add(s.Ids.Count + 1); s.Labels.Add(l); }
                return s;
            }
            const float h = 16f, fs = 9f, mw = 200f, mh = 150f;
            const string pal = "Machinery";
            var baseSpec = Spec("木箱 1", "木箱 2", "冰箱");
            var shown = new StripShown(baseSpec, h, fs, mw, mh, pal);
            Check(shown.Matches(baseSpec, h, fs, mw, mh, pal), "同一份內容：一樣");
            Check(shown.Matches(Spec("木箱 1", "木箱 2", "冰箱"), h, fs, mw, mh, pal), "另一份 StripSpec、同樣的內容：一樣");
            // 名稱內容一樣、但是不同的字串物件（每 2 秒重取名字、重組的名稱）
            var copies = Spec(new string("木箱 1".ToCharArray()), new string("木箱 2".ToCharArray()), new string("冰箱".ToCharArray()));
            Check(!ReferenceEquals(copies.Labels[0], baseSpec.Labels[0]) && shown.Matches(copies, h, fs, mw, mh, pal), "名稱內容一樣、不同的字串物件：一樣");
            // 記下的是名稱的複本：之後原本的清單被換掉內容，比對照記下的那份
            var mutable = Spec("甲", "乙");
            var shownMutable = new StripShown(mutable, h, fs, mw, mh, pal);
            mutable.Labels[1] = "丙";
            Check(!shownMutable.Matches(mutable, h, fs, mw, mh, pal) && shownMutable.Matches(Spec("甲", "乙"), h, fs, mw, mh, pal), "記下的是名稱的複本");

            // 每一欄改了都算不一樣
            var changes = new (string what, Action<StripSpec> change)[]
            {
                ("名稱內容", s => s.Labels = new List<string> { "木箱 1", "木箱 3", "冰箱" }),
                ("名稱少一個", s => s.Labels = new List<string> { "木箱 1", "木箱 2" }),
                ("名稱多一個", s => s.Labels = new List<string> { "木箱 1", "木箱 2", "冰箱", "櫃" }),
                ("名稱順序", s => s.Labels = new List<string> { "木箱 2", "木箱 1", "冰箱" }),
                ("目前那頁", s => s.Active = 0),
                ("預告分頁的位置", s => s.PreviewAt = 2),
                ("預告分頁的名稱", s => s.PreviewLabel = "櫃"),
                ("標亮", s => s.Hover = 2),
                ("變淡", s => s.Dim = 0),
                ("重排前的位置", s => s.LiftedFrom = 2),
                ("鎖住", s => s.Locked = true),
                ("放左右", s => s.Left = true),
            };
            foreach (var (what, change) in changes)
            {
                var s = Spec("木箱 1", "木箱 2", "冰箱");
                change(s);
                Check(!shown.Matches(s, h, fs, mw, mh, pal), $"改了{what}：不一樣");
            }
            Check(!shown.Matches(baseSpec, 18f, fs, mw, mh, pal), "改了分頁高度：不一樣");
            Check(!shown.Matches(baseSpec, h, 10f, mw, mh, pal), "改了字級：不一樣");
            Check(!shown.Matches(baseSpec, h, fs, 112f, mh, pal), "改了寬度上限：不一樣");
            Check(!shown.Matches(baseSpec, h, fs, mw, mh, "Demo"), "換了配色：不一樣");
            Check(!shown.Matches(baseSpec, h, fs, mw, mh, null), "配色是 null：不一樣");

            // 預告分頁的名稱 null 和空字串畫起來一樣（TabStrip.Draw 用 ?? ""），以前的簽名也一樣
            var nullPreview = Spec("甲", "乙");
            nullPreview.PreviewAt = 1;
            var shownPreview = new StripShown(nullPreview, h, fs, mw, mh, pal);
            var emptyPreview = Spec("甲", "乙");
            emptyPreview.PreviewAt = 1;
            emptyPreview.PreviewLabel = "";
            Check(shownPreview.Matches(emptyPreview, h, fs, mw, mh, pal), "預告分頁的名稱 null 和空字串：一樣");

            // 浮點數量化：分頁高度、字級到 0.01，寬度上限、視窗高度到 0.1（以前簽名的 0.## 與 0.#）
            Check(shown.Matches(baseSpec, 16.004f, fs, mw, mh, pal), "分頁高度差 0.004：一樣");
            Check(!shown.Matches(baseSpec, 16.01f, fs, mw, mh, pal), "分頁高度差 0.01：不一樣");
            Check(shown.Matches(baseSpec, h, 9.0001f, mw, mh, pal), "字級差 0.0001：一樣");
            Check(!shown.Matches(baseSpec, h, 9.02f, mw, mh, pal), "字級差 0.02：不一樣");
            Check(shown.Matches(baseSpec, h, fs, 200.04f, mh, pal), "寬度上限差 0.04：一樣");
            Check(!shown.Matches(baseSpec, h, fs, 200.1f, mh, pal), "寬度上限差 0.1：不一樣");
            Eq(StripShown.Hundredths(9f), 900L, "量化到 0.01：9 → 900");
            Eq(StripShown.Tenths(112.04f), 1120L, "量化到 0.1：112.04 → 1120");
            Eq(StripShown.Tenths(112.06f), 1121L, "量化到 0.1：112.06 → 1121");
            Check(StripShown.Tenths(float.NaN) == StripShown.Tenths(float.NaN), "NaN 量化成同一個值（照樣算沒變，不每幀重畫）");
            Check(StripShown.Tenths(float.PositiveInfinity) != StripShown.Tenths(float.NegativeInfinity), "正負無限大量化成不同的值");

            // 視窗高度：放上面時不算（不必重畫），放左邊時算（換欄的位置跟著變）
            Check(shown.Matches(baseSpec, h, fs, mw, 300f, pal), "放上面、視窗高度變了：一樣");
            var leftSpec = Spec("木箱 1", "木箱 2", "冰箱");
            leftSpec.Left = true;
            var shownLeft = new StripShown(leftSpec, h, fs, mw, mh, pal);
            Check(shownLeft.Matches(leftSpec, h, fs, mw, mh, pal), "放左邊、同樣的內容：一樣");
            Check(!shownLeft.Matches(leftSpec, h, fs, mw, 300f, pal), "放左邊、視窗高度變了：不一樣");
            Check(shownLeft.Matches(leftSpec, h, fs, mw, 150.04f, pal), "放左邊、視窗高度差 0.04：一樣");
            Check(!shownLeft.Matches(baseSpec, h, fs, mw, mh, pal), "放左邊記下的、這一幀放上面：不一樣");
        }

        /// <summary>
        /// 每組沿用上一次算好的分頁名稱（2.8.1 起，Rules.LabelMemo）：名字和編號都一樣時回傳同一份清單（名字是不同的字串物件也一樣）；
        /// 名字、編號、數量變了重算一份新的，舊的那份不動；算出來的和 Rules.Labels 一樣。
        /// </summary>
        static void LabelMemoTest()
        {
            var memo = new Rules.LabelMemo();
            var first = memo.Get(new List<string> { "木箱", "木箱", "冰箱" }, new List<int> { 1, 2, 0 });
            Check(first.SequenceEqual(new[] { "木箱 1", "木箱 2", "冰箱" }), $"第一次照 Rules.Labels 算：{string.Join("、", first)}");
            var again = memo.Get(new List<string> { "木箱", "木箱", "冰箱" }, new List<int> { 1, 2, 0 });
            Check(ReferenceEquals(first, again), "名字和編號都一樣：沿用同一份清單");
            var copies = memo.Get(new List<string> { new string("木箱".ToCharArray()), new string("木箱".ToCharArray()), new string("冰箱".ToCharArray()) },
                                  new List<int> { 1, 2, 0 });
            Check(ReferenceEquals(first, copies), "名字內容一樣、不同的字串物件：沿用同一份清單");

            // Tabs.GroupLabels 每次傳同一個暫存清單（清掉重填）：LabelMemo 要自己記一份輸入，不能留著呼叫端的清單，
            // 不然拿它和自己比永遠一樣，改名、重新編號都不會顯示
            var shared = new Rules.LabelMemo();
            var buf = new List<string> { "木箱", "冰箱" };
            var nums = new List<int> { 0, 0 };
            var s1 = shared.Get(buf, nums);
            buf.Clear(); buf.Add("木箱"); buf.Add("水");
            var s2 = shared.Get(buf, nums);
            Check(!ReferenceEquals(s1, s2) && s2.SequenceEqual(new[] { "木箱", "水" }), $"同一個清單物件改了內容：照樣重算（{string.Join("、", s2)}）");
            nums[0] = 4;
            var s3 = shared.Get(buf, nums);
            Check(!ReferenceEquals(s2, s3) && s3[0] == "木箱 4", "同一個編號清單物件改了內容：照樣重算");
            Check(ReferenceEquals(s3, shared.Get(buf, nums)), "同一個清單物件、內容沒變：沿用");

            var renamed = memo.Get(new List<string> { "木箱", "櫃", "冰箱" }, new List<int> { 1, 0, 0 });
            Check(!ReferenceEquals(first, renamed) && renamed.SequenceEqual(new[] { "木箱 1", "櫃", "冰箱" }), $"改了名字：重算一份新的（{string.Join("、", renamed)}）");
            Check(first.SequenceEqual(new[] { "木箱 1", "木箱 2", "冰箱" }), "重算時舊的那份不動（上一幀的 StripSpec 可能還拿著）");
            var renumbered = memo.Get(new List<string> { "木箱", "櫃", "冰箱" }, new List<int> { 2, 0, 0 });
            Check(!ReferenceEquals(renamed, renumbered) && renumbered[0] == "木箱 2", "只改了編號：重算");
            var fewer = memo.Get(new List<string> { "木箱", "櫃" }, new List<int> { 2, 0 });
            Check(!ReferenceEquals(renumbered, fewer) && fewer.SequenceEqual(new[] { "木箱 2", "櫃" }), "少了一頁：重算");
            var more = memo.Get(new List<string> { "木箱", "櫃", "水" }, new List<int> { 2, 0, 0 });
            Check(!ReferenceEquals(fewer, more) && more.SequenceEqual(new[] { "木箱 2", "櫃", "水" }), "多了一頁：重算");
            Check(ReferenceEquals(more, memo.Get(new List<string> { "木箱", "櫃", "水" }, new List<int> { 2, 0, 0 })), "重算後再問一樣的：沿用新的那份");
            var swapped = memo.Get(new List<string> { "櫃", "木箱", "水" }, new List<int> { 0, 2, 0 });
            Check(!ReferenceEquals(more, swapped) && swapped.SequenceEqual(new[] { "櫃", "木箱 2", "水" }), "順序換了：重算");

            // 名字不知道（null）寫「?」、null 和「?」不算同一個名字；編號給 null 或比較短時當成沒有編號（和 Rules.Labels 一樣）
            var unknown = new Rules.LabelMemo();
            var u1 = unknown.Get(new List<string> { null, "櫃" }, new List<int> { 0, 0 });
            Check(u1.SequenceEqual(new[] { "?", "櫃" }), "名字不知道寫「?」");
            var u2 = unknown.Get(new List<string> { "?", "櫃" }, new List<int> { 0, 0 });
            Check(!ReferenceEquals(u1, u2) && u2.SequenceEqual(new[] { "?", "櫃" }), "名字從不知道變成「?」：重算（結果一樣）");
            var noNumbers = new Rules.LabelMemo();
            var n1 = noNumbers.Get(new List<string> { "木箱", "櫃" }, null);
            Check(n1.SequenceEqual(new[] { "木箱", "櫃" }), "編號是 null：都沒有編號");
            Check(ReferenceEquals(n1, noNumbers.Get(new List<string> { "木箱", "櫃" }, new List<int> { 0 })), "編號比較短、補 0 後一樣：沿用");
            Check(!ReferenceEquals(n1, noNumbers.Get(new List<string> { "木箱", "櫃" }, new List<int> { 0, 3 })), "補上編號：重算");
        }

        /// <summary>
        /// 分頁條沒變時不重建（2.8.1 起）碰 Unity 的部分讀原始碼查：TabStrip.Show 逐欄比對、畫完才記、畫失敗的同一份隔一秒重試；
        /// Tabs.UpdateStrips 用每組的 LabelMemo、不用 LINQ 與新配的清單、集合、委派（StripSpec 與 Ids 照舊每幀新建）、清掉沿用名稱的地方；沒有人就地改 StripSpec.Labels。比對前先拿掉整行的註解。
        /// </summary>
        static void StripReuseSourceTest()
        {
            var root = FindModRoot();
            Check(root != null, "找得到 mod 的資料夾，裡面有 mod/src");
            if (root == null) return;
            string Read(string name) => string.Join("\n", File.ReadAllText(Path.Combine(root, "mod", "src", name)).Replace("\r\n", "\n")
                .Split('\n').Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
            string Body(string src, string signature)
            {
                int i = src.IndexOf(signature, StringComparison.Ordinal);
                if (i < 0) return "";
                int j = src.IndexOf("\n        }\n", i, StringComparison.Ordinal);
                return j < 0 ? src.Substring(i) : src.Substring(i, j - i);
            }
            bool Before(string body, string a, string b)
            {
                int i = body.IndexOf(a, StringComparison.Ordinal), j = body.IndexOf(b, StringComparison.Ordinal);
                return i >= 0 && j >= 0 && i < j;
            }

            var strip = Read("TabStrip.cs");
            Check(!strip.Contains("Signature(") && !strip.Contains("_signature") && !strip.Contains("string.Join("), "TabStrip：不再組簽名字串");
            var show = Body(strip, "internal void Show(StripSpec spec)");
            Check(Before(show, "Spec = spec;", "_shown.Matches(") && Before(show, "_rootRt.SetAsLastSibling();", "_shown.Matches("),
                "TabStrip.Show：Spec、顯示、移到最上層照舊每幀做，比對在後面");
            Check(show.Contains("if (_shown != null && _shown.Matches(spec, h, fontSize, maxWidth, maxHeight, palette.Name)) return;"), "TabStrip.Show：和上次畫好的一樣就不重畫");
            Check(show.Contains("if (_failed != null && Time.unscaledTime < _retryAt && _failed.Matches(spec, h, fontSize, maxWidth, maxHeight, palette.Name)) return;"),
                "TabStrip.Show：畫失敗的同一份內容隔 RetrySeconds 才重試");
            Check(Before(show, "_shown = null;", "Draw(spec,") && Before(show, "Draw(spec,", "_shown = new StripShown(") &&
                  Before(show, "catch", "_failed = new StripShown(") && Before(show, "_failed = new StripShown(", "throw;") &&
                  Before(show, "_shown = new StripShown(", "_failed = null;"),
                "TabStrip.Show：畫完才記下畫好的內容；丟例外時記成失敗的那份、照樣往外丟");
            Eq(System.Text.RegularExpressions.Regex.Matches(show, @"new StripShown\(").Count, 2, "TabStrip.Show：只在畫完、畫失敗時建新的一份");

            var tabs = Read("Tabs.cs");
            var update = Body(tabs, "static void UpdateStrips(");
            Check(update.Contains("spec.Labels = GroupLabels(g, spec.Ids, visibleId, w);"), "Tabs.UpdateStrips：組的名稱交給 GroupLabels（沿用上一次的）");
            foreach (var bad in new[] { ".ToList()", ".Select(", "FirstOrDefault(", "new HashSet<", "new List<", "=>" })
                Check(!update.Contains(bad), $"Tabs.UpdateStrips：不在每幀的路上用 LINQ、新配清單、集合與委派（沒有「{bad}」；StripSpec 與 Ids 照舊每幀新建）");
            Check(update.Contains("spec.Locked = g.Locked && !TabRecord.StartsNewGroup(g, AliveFor(items, visibleId));"),
                "Tabs.UpdateStrips：鏈條的判斷只在鎖住時才建委派（AliveFor）");
            Check(update.Contains("_labelMemos.Remove(g);"), "Tabs.UpdateStrips：這一幀沒算名稱的組拿掉沿用的名稱");
            var groupLabels = Body(tabs, "static List<string> GroupLabels(");
            Check(groupLabels.Contains("_stripNames.Clear();") && groupLabels.Contains("_stripNumbers.Clear();") &&
                  groupLabels.Contains("_stripNumbers.Add(g.NumberOf(id, name));") && groupLabels.Contains("return memo.Get(_stripNames, _stripNumbers);") &&
                  groupLabels.Contains("_labelsUsed.Add(g);"),
                "Tabs.GroupLabels：名字與編號放進重用的暫存，交給這組的 LabelMemo");
            foreach (var (sig, who) in new[] { ("internal static void Reset()", "Reset"), ("internal static void OnGameLoaded()", "OnGameLoaded"), ("static TabRecord Record()", "Record") })
                Check(Body(tabs, sig).Contains("_labelMemos.Clear();"), $"Tabs.{who}：清掉沿用的分頁名稱");

            // 沒有人就地改 StripSpec.Labels：只有獨立視窗那條（自己剛 new 的 StripSpec）會 Add，換順序都用 MoveTo 另做一份
            var all = string.Join("\n", Directory.GetFiles(Path.Combine(root, "mod", "src"), "*.cs").Select(f => Read(Path.GetFileName(f))));
            Check(!System.Text.RegularExpressions.Regex.IsMatch(all, @"Labels\s*\.\s*(Insert|Remove|RemoveAt|RemoveAll|RemoveRange|Clear|Sort|Reverse|AddRange|InsertRange)\s*\(") &&
                  !System.Text.RegularExpressions.Regex.IsMatch(all, @"Labels\s*\[[^\]]*\]\s*=[^=]"),
                "沒有就地改分頁名稱清單的寫法");
            Eq(System.Text.RegularExpressions.Regex.Matches(all, @"Labels\s*\.\s*Add\s*\(").Count, 1, "只有一處 Labels.Add");
            Check(Before(update, "var spec = new StripSpec();\n                var item = GameWindows.OwnerItem(w);", "spec.Labels.Add("),
                "那一處是獨立視窗＋預告分頁那條：Add 到自己剛建的 StripSpec");
            Check(Body(tabs, "static void ApplyDragState(").Contains("spec.Labels = Rules.MoveTo(spec.Labels, from, to);"), "ApplyDragState：換順序用 MoveTo 另做一份");
        }

        /// <summary>資料檔的 locked（與「Claude 定的細節」）：沒鎖不寫、舊檔沒有這欄讀成沒鎖、不認得的欄位照舊保留、不到兩頁的組連鎖一起拿掉。</summary>
        static void LockStoreTest()
        {
            var warnings = new List<string>();
            var files = new MemoryFiles();
            var store = NewStore(files, warnings);
            var path = TabStore.FileName(4);

            var r = store.Load(4, "run-l");
            r.Groups.Add(new TabGroup { Members = new List<int> { 4, 5 }, Active = 4, Locked = true });
            r.Groups.Add(new TabGroup { Members = new List<int> { 6, 7 }, Active = 6 });
            store.Save(r);
            var text = files.Files[path];
            Check(text.Contains("\"locked\": true"), "鎖住的組寫 \"locked\": true");
            Eq(text.Split("\"locked\"").Length - 1, 1, "沒鎖的組不寫 locked（只有一個）");
            var back = store.Load(4, "run-l");
            Check(back.Groups.Count == 2 && back.Groups[0].Locked && !back.Groups[1].Locked, "讀回來：第一組鎖住、第二組沒鎖");

            // 舊檔沒有這欄：讀成沒鎖，寫回去也不多這欄
            files.Files[path] = "{\"version\":1,\"slot\":4,\"runId\":\"run-l\",\"groups\":[{\"members\":[4,5],\"active\":4,\"x\":1,\"y\":2}]}";
            back = store.Load(4, "run-l");
            Check(back.Groups.Count == 1 && !back.Groups[0].Locked, "舊檔沒有 locked：讀成沒鎖");
            store.Save(back);
            Check(!files.Files[path].Contains("locked"), "沒鎖時不寫 locked");
            files.Files[path] = "{\"version\":1,\"slot\":4,\"runId\":\"run-l\",\"groups\":[{\"members\":[4,5],\"active\":4,\"locked\":false}]}";
            back = store.Load(4, "run-l");
            store.Save(back);
            Check(!back.Groups[0].Locked && !files.Files[path].Contains("locked"), "寫著 locked: false 的讀成沒鎖、寫回去拿掉");

            // 不認得的欄位照舊保留（和 locked 並存）
            files.Files[path] = "{\"version\":1,\"slot\":4,\"runId\":\"run-l\",\"future\":1,\"groups\":[{\"members\":[4,5],\"active\":4,\"locked\":true,\"color\":\"red\"}]}";
            back = store.Load(4, "run-l");
            Check(back.Groups[0].Locked && back.Groups[0].Extra != null && back.Groups[0].Extra.ContainsKey("color") && !back.Groups[0].Extra.ContainsKey("locked"),
                "locked 讀成欄位、不認得的 color 留在 Extra");
            store.Save(back);
            text = files.Files[path];
            Check(text.Contains("\"locked\": true") && text.Contains("\"color\": \"red\"") && text.Contains("\"future\""), "寫回去：locked 與不認得的欄位都在");

            // 不到兩頁的組讀檔時拿掉，鎖跟著消失
            files.Files[path] = "{\"version\":1,\"slot\":4,\"runId\":\"run-l\",\"groups\":[{\"members\":[7],\"active\":7,\"locked\":true},{\"members\":[8,9],\"active\":8}]}";
            back = store.Load(4, "run-l");
            Check(back.Groups.Count == 1 && back.Groups[0].Members.SequenceEqual(new[] { 8, 9 }) && !back.Groups[0].Locked, "只有一頁的鎖住的組讀檔時拿掉");
            store.Save(back);
            Check(!files.Files[path].Contains("locked"), "拿掉後寫回去沒有 locked");

            // 舊版 mod（沒有 locked 這欄）讀新檔：當成不認得的欄位原樣留著，寫回去新版讀到還是鎖住
            r = store.Load(4, "run-l");
            r.Groups[0].Locked = true;
            store.Save(r);
            var opts = new System.Text.Json.JsonSerializerOptions { WriteIndented = true };
            var old = System.Text.Json.JsonSerializer.Deserialize<OldRecord>(files.Files[path], opts);
            Check(old != null && old.Groups.Count == 1 && old.Groups[0].Extra != null && old.Groups[0].Extra.ContainsKey("locked"), "舊版讀新檔：locked 留在不認得的欄位");
            files.Files[path] = System.Text.Json.JsonSerializer.Serialize(old, opts);
            back = store.Load(4, "run-l");
            Check(back.Groups.Count == 1 && back.Groups[0].Locked, "舊版寫回去，新版讀到的還是鎖住");
        }

        static void StaleTest()
        {
            Check(Rules.IsStale(101, 100), "大於計數器的編號失效");
            Check(!Rules.IsStale(100, 100), "等於計數器的還算數");
            Check(!Rules.IsStale(-102, 100), "固定設施的負數編號不受影響");

            var r = Rec(new[] { 1, 200 }, new[] { 3, 4, 300 });
            r.Groups[1].Active = 300;
            int n = r.PruneStale(100);
            Eq(n, 2, "丟掉兩個失效的編號");
            Eq(r.Groups.Count, 1, "剩一頁的組解散");
            Seq(r.Groups[0].Members, new[] { 3, 4 }, "留下的組");
            Eq(r.Groups[0].Active, 4, "目前那頁失效時改成留下的");
        }

        /// <summary>代替 ModHelper 的 ModData：檔名 → 內容（沒有的檔讀到 null，照 ReadModDataFileText）。</summary>
        sealed class MemoryFiles
        {
            public readonly Dictionary<string, string> Files = new Dictionary<string, string>();
            public string Read(string name) => Files.TryGetValue(name, out var t) ? t : null;
            public void Write(string name, string text) => Files[name] = text ?? "";
        }

        static TabStore NewStore(MemoryFiles files, List<string> warnings) => new TabStore(files.Read, files.Write, w => warnings.Add(w));

        static void StoreTest()
        {
            var warnings = new List<string>();
            var files = new MemoryFiles();
            var store = NewStore(files, warnings);
            var path = TabStore.FileName(2);
            Eq(path, "slot_2.json", "檔名");

            Eq(store.Load(2, "run-a").Groups.Count, 0, "沒有檔案時是空的");

            var r = store.Load(2, "run-a");
            r.Merge(new[] { 5 }, 5, 4, null, 12.5f, -30f, out _);
            store.Save(r);
            Check(files.Files.ContainsKey(path) && files.Files.Count == 1, "寫進 slot_2.json（整檔寫入，沒有暫存檔）");
            var back = store.Load(2, "run-a");
            Eq(back.Groups.Count, 1, "讀回來一組");
            Seq(back.Groups[0].Members, new[] { 4, 5 }, "讀回來的順序");
            Eq((back.Groups[0].Active, back.Groups[0].X, back.Groups[0].Y), (5, 12.5f, -30f), "目前那頁與位置");
            Eq(store.Load(2, "run-b").Groups.Count, 0, "別場遊戲的不算");
            Check(files.Files[path].Contains("\"runId\": \"run-a\""), "別場遊戲讀的時候不改檔案");

            // 手改壞的資料整理成合理的樣子
            files.Files[path] =
                "{\"version\":1,\"slot\":2,\"runId\":\"run-a\",\"future\":1,\"groups\":[" +
                "{\"members\":[1,0,2,1],\"active\":9,\"x\":0,\"y\":0,\"color\":\"red\"}," +
                "{\"members\":[2,3],\"active\":3}," +
                "{\"members\":[7]},null]}";
            var fixedUp = store.Load(2, "run-a");
            Eq(fixedUp.Groups.Count, 1, "重複的編號只留在第一組、不到兩頁的組拿掉");
            Seq(fixedUp.Groups[0].Members, new[] { 1, 2 }, "去掉 0 與重複");
            Eq(fixedUp.Groups[0].Active, 1, "目前那頁不在組裡時改成第一頁");
            store.Save(fixedUp);
            var text = files.Files[path];
            Check(text.Contains("future") && text.Contains("color"), "不認得的欄位（最外層與組裡）寫回去還在");

            // 壞掉的檔：改用新的、原內容另存成 .bad、警告
            const string broken = "{ not json";
            files.Files[path] = broken;
            warnings.Clear();
            Eq(store.Load(2, "run-a").Groups.Count, 0, "壞掉的檔改用新的一份");
            Check(files.Read(path + ".bad") == broken, "壞掉的檔的原內容備份成 .bad");
            Eq(warnings.Count, 1, "壞掉時警告一次");
            Check(warnings.Count == 1 && warnings[0].Contains(".bad"), "警告裡寫了備份的檔名");
            Check(files.Read(path) == broken, "壞掉的檔本身不動（下次存檔才蓋掉）");
            files.Files[path] = "null";
            Eq(store.Load(2, "run-a").Groups.Count, 0, "內容是 null 也改用新的一份");

            // 讀檔函式丟例外（ModHelper 讀不了）：2.8.1 起回傳 null（失敗），不當成空的一份——之後一寫檔就把原本的分頁組蓋掉（GPT 審查 #1）。
            // 警告由 Tabs 記（隔幾秒重試、連續失敗只記一次），Load 自己不記
            var throwing = new TabStore(_ => throw new InvalidOperationException("讀不了"), files.Write, w => warnings.Add(w));
            warnings.Clear();
            Check(throwing.Load(2, "run-a", out var readError) == null, "讀檔丟例外時回傳 null（不改用新的一份）");
            Eq(readError, "讀不了", "讀檔丟例外時給例外的訊息");
            Check(throwing.Load(2, "run-a") == null, "讀檔丟例外時兩個參數的 Load 也是 null");
            Eq(warnings.Count, 0, "讀檔丟例外時 Load 自己不警告");
            Check(files.Read(path) == "null", "讀檔丟例外時不動檔案");
            // 其他兩條照舊：沒有檔案＝新的一份、內容壞掉＝備份 .bad 再用新的一份（沒有讀檔的錯誤）
            var none = store.Load(8, "run-a", out var noneError);
            Check(none != null && none.Groups.Count == 0 && none.Slot == 8 && noneError == null, "沒有檔案時仍是新的一份、沒有讀檔的錯誤");
            files.Files[path] = broken;
            files.Files.Remove(path + ".bad");
            warnings.Clear();
            var badOne = store.Load(2, "run-a", out var badError);
            Check(badOne != null && badOne.Groups.Count == 0 && badError == null, "內容壞掉時仍是新的一份（不算讀檔丟例外）");
            Check(files.Read(path + ".bad") == broken, "內容壞掉時仍備份成 .bad");
            Check(warnings.Count == 1 && warnings[0].Contains("備份成 " + path + ".bad"), "備份成功時警告寫「備份成」與檔名");

            // .bad 寫不進去：當成讀不了（回傳 null、readError 寫原因、Load 自己不警告），不用新的一份——下一次寫檔會把原內容蓋掉、
            // 再也拿不回來（2.8.1 審查後改；原本照樣用新的一份、警告寫沒有備份）。之後重讀時寫得進去就照壞掉的那條
            bool badWritable = false;
            var badFails = new TabStore(files.Read, (n, t) =>
            {
                if (!badWritable && n.EndsWith(".bad", StringComparison.Ordinal)) throw new InvalidOperationException("磁碟滿了");
                files.Write(n, t);
            }, w => warnings.Add(w));
            files.Files.Remove(path + ".bad");
            warnings.Clear();
            var noBackup = badFails.Load(2, "run-a", out var noBackupError);
            Check(noBackup == null, ".bad 寫不進去：回傳 null（當成讀不了，不用新的一份）");
            Check(noBackupError != null && noBackupError.Contains("內容壞了") && noBackupError.Contains(path + ".bad") && noBackupError.Contains("磁碟滿了"),
                ".bad 寫不進去：readError 寫內容壞了、備份檔名與原因");
            Eq(warnings.Count, 0, ".bad 寫不進去：Load 自己不警告（由 Tabs 照讀不了的做法警告一次）");
            Check(!files.Files.ContainsKey(path + ".bad"), ".bad 寫不進去：沒有備份檔");
            Check(files.Read(path) == broken, ".bad 寫不進去：原檔不動");
            badWritable = true;
            var retried = badFails.Load(2, "run-a", out var retriedError);
            Check(retried != null && retried.Groups.Count == 0 && retriedError == null, "之後 .bad 寫得進去：照舊改用新的一份");
            Check(files.Read(path + ".bad") == broken, "之後 .bad 寫得進去：原內容備份成 .bad");
            Check(warnings.Count == 1 && warnings[0].Contains("備份成 " + path + ".bad"), "之後 .bad 寫得進去：警告寫「備份成」與檔名");

            // 分頁名稱的編號：寫進去讀回來還在；組裡沒有的、不合理的拿掉；編號裡不認得的欄位保留
            files.Files.Remove(path);
            r = store.Load(2, "run-a");
            r.Groups.Add(new TabGroup { Members = new List<int> { 4, 5, 6 }, Active = 4 });
            r.Groups[0].Numbers = new Dictionary<int, TabNumber>
            {
                [4] = new TabNumber { N = 1, Name = "儲藏區" },
                [6] = new TabNumber { N = 3, Name = "儲藏區" },
            };
            store.Save(r);
            text = files.Files[path];
            Check(text.Contains("\"numbers\"") && text.Contains("儲藏區"), "編號寫進檔案（中文不跳脫）");
            back = store.Load(2, "run-a");
            var nums = back.Groups[0].Numbers;
            Check(nums != null && nums.Count == 2 && nums[4].N == 1 && nums[6].N == 3 && nums[6].Name == "儲藏區", "編號讀回來還在");
            files.Files[path] =
                "{\"version\":1,\"slot\":2,\"runId\":\"run-a\",\"groups\":[" +
                "{\"members\":[4,5],\"active\":4,\"numbers\":{\"4\":{\"n\":2,\"name\":\"箱\",\"color\":\"red\"},\"9\":{\"n\":1,\"name\":\"箱\"},\"5\":{\"n\":0,\"name\":\"箱\"}}}]}";
            back = store.Load(2, "run-a");
            nums = back.Groups[0].Numbers;
            Check(nums != null && nums.Count == 1 && nums[4].N == 2, "組裡沒有的（9）、不合理的（0 號）編號拿掉");
            store.Save(back);
            Check(files.Files[path].Contains("color"), "編號裡不認得的欄位寫回去還在");

            // 舊版的檔（沒有編號）：讀得進來、沒有編號資料、寫回去也不多一個空的欄位
            files.Files[path] = "{\"version\":1,\"slot\":2,\"runId\":\"run-a\",\"groups\":[{\"members\":[4,5],\"active\":4,\"x\":1,\"y\":2}]}";
            back = store.Load(2, "run-a");
            Check(back.Groups.Count == 1 && back.Groups[0].Numbers == null, "舊版的檔讀得進來、沒有編號");
            store.Save(back);
            Check(!files.Files[path].Contains("numbers"), "沒有編號時不寫這欄");

            // 舊版 mod（0.1.0，沒有 numbers 這欄）讀新檔：當成不認得的欄位原樣留著，寫回去還在
            r = store.Load(2, "run-a");
            r.Groups[0].Numbers = new Dictionary<int, TabNumber> { [4] = new TabNumber { N = 2, Name = "箱" } };
            store.Save(r);
            var opts = new System.Text.Json.JsonSerializerOptions { WriteIndented = true };
            var old = System.Text.Json.JsonSerializer.Deserialize<OldRecord>(files.Files[path], opts);
            Check(old != null && old.Groups.Count == 1 && old.Groups[0].Members.SequenceEqual(new[] { 4, 5 }), "舊版讀得懂新檔的組");
            files.Files[path] = System.Text.Json.JsonSerializer.Serialize(old, opts);
            back = store.Load(2, "run-a");
            Check(back.Groups[0].Numbers != null && back.Groups[0].Numbers[4].N == 2, "舊版寫回去，新版讀到的編號還在");
        }

        /// <summary>讀寫分頁檔失敗後的重試（RetryGate，2.8.1 起，GPT 審查 #1、#7）：隔 5 秒才再試、連續失敗只警告一次、恢復記一行。</summary>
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
        /// 分頁檔讀寫失敗的訊息去掉玩家的路徑（Rules.HidePaths，2.8.1 起，GPT 發布審查 #4）：存檔資料夾兩種斜線、不分大小寫都換成代稱，
        /// 其他路徑裡的使用者資料夾用正規式換掉。
        /// </summary>
        static void HidePathsTest()
        {
            const string root = "C:/Users/Bob Lee/AppData/LocalLow/Questing Goose Studio/Probably Stolen";
            const string save = Rules.SaveFolderAlias, user = Rules.UserFolderAlias;
            Eq(Rules.HidePaths(@"Sharing violation on path C:\Users\Bob Lee\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModData\dbfoxtw_window-tabs\slot_132.json", root),
               $@"Sharing violation on path {save}\ModData\dbfoxtw_window-tabs\slot_132.json", "存檔資料夾：例外訊息是反斜線、Unity 給的是正斜線");
            Eq(Rules.HidePaths("Could not find C:/Users/Bob Lee/AppData/LocalLow/Questing Goose Studio/Probably Stolen/ModData/x.json", root),
               $"Could not find {save}/ModData/x.json", "存檔資料夾：正斜線");
            Eq(Rules.HidePaths(@"path c:\USERS\bob lee\appdata\locallow\questing goose studio\PROBABLY STOLEN\ModData\a", root),
               $@"path {save}\ModData\a", "存檔資料夾：大小寫不同");
            Eq(Rules.HidePaths(@"Access to the path ""C:/Users/Bob Lee/AppData/LocalLow/Questing Goose Studio/Probably Stolen\ModData\dbfoxtw_window-tabs"" is denied.", root),
               $@"Access to the path ""{save}\ModData\dbfoxtw_window-tabs"" is denied.", "存檔資料夾：Path.Combine 接出來混著兩種斜線");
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
            // 不含括號的例子：有括號時就算沒有 Regex.Escape，(1) 變成群組也比不到 (，那項會一直過（只讀審查提的）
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

        /// <summary>
        /// 讀回 null 時用檔案清單確認檔案真的不在（TabStore.ConfirmMissing，2.8.1 起，GPT 發布審查 #1），
        /// 以及讀寫失敗的 readError、警告不含路徑（#4）。
        /// </summary>
        static void StoreConfirmTest()
        {
            const string root = "C:/Users/Bob/AppData/LocalLow/Questing Goose Studio/Probably Stolen";
            const string full = @"C:\Users\Bob\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModData\dbfoxtw_window-tabs\";
            var warnings = new List<string>();
            var files = new MemoryFiles();
            var path = TabStore.FileName(3);
            files.Files[path] = "{\"version\":1,\"slot\":3,\"runId\":\"run-a\",\"groups\":[{\"members\":[4,5],\"active\":5}]}";

            // 讀回 null（遊戲的 File.Exists 是 false）但清單列得到這個檔：讀不了、不用新的一份
            bool hidden = true;
            List<string> listed = new List<string> { "other.json", "SLOT_3.JSON", "sub/slot_3.json" };
            int listCalls = 0;
            var store = new TabStore(n => hidden ? null : files.Read(n), files.Write, w => warnings.Add(w), () => { listCalls++; return listed; }, root);
            var r = store.Load(3, "run-a", out var err);
            Check(r == null, "讀回 null、清單列得到（不分大小寫）：回傳 null");
            Check(err != null && err.Contains("檔案在") && err.Contains("讀不到內容"), $"讀回 null、清單列得到：readError 寫檔案在、讀不到內容（實際「{err}」）");
            Eq(warnings.Count, 0, "讀回 null、清單列得到：Load 自己不警告");
            Eq(listCalls, 1, "讀回 null 時列一次清單");
            // 之後讀得到：照常
            hidden = false;
            r = store.Load(3, "run-a", out err);
            Check(r != null && err == null && r.Groups.Count == 1 && r.Groups[0].Members.SequenceEqual(new[] { 4, 5 }), "第二次讀得到：照常讀進來");
            Eq(listCalls, 1, "讀得到時不列清單");

            // 子資料夾裡的同名檔不算
            hidden = true;
            listed = new List<string> { "other.json", "sub/slot_3.json", "slot_3.json.bad" };
            r = store.Load(3, "run-a", out err);
            Check(r != null && err == null && r.Groups.Count == 0, "讀回 null、清單列不到（只有子資料夾的同名檔、.bad）：新的一份");
            listed = new List<string>();
            r = store.Load(3, "run-a", out err);
            Check(r != null && err == null && r.Groups.Count == 0 && r.Slot == 3 && r.RunId == "run-a", "讀回 null、清單是空的（第一次玩）：新的一份");

            // 列舉丟例外：讀不了、readError 不含路徑
            var listThrows = new TabStore(_ => null, files.Write, w => warnings.Add(w),
                                          () => throw new UnauthorizedAccessException($"Access to the path \"{full.TrimEnd('\\')}\" is denied."), root);
            r = listThrows.Load(3, "run-a", out err);
            Check(r == null, "讀回 null、列舉丟例外：回傳 null");
            Check(err != null && err.Contains("列出資料夾裡的檔案也失敗") && err.Contains(Rules.SaveFolderAlias) && !err.Contains("Bob"),
                $"讀回 null、列舉丟例外：readError 寫原因、不含路徑（實際「{err}」）");
            // 列舉是延後執行的（foreach 時才丟）也接得住
            IEnumerable<string> Lazy() { yield return "a.json"; throw new System.IO.IOException(@"disk error C:\Users\Bob\x"); }
            var lazyThrows = new TabStore(_ => null, files.Write, w => warnings.Add(w), Lazy, root);
            r = lazyThrows.Load(3, "run-a", out err);
            Check(r == null && err != null && !err.Contains("Bob") && err.Contains(Rules.UserFolderAlias), "列舉到一半才丟例外：照樣讀不了、不含路徑");
            var listNull = new TabStore(_ => null, files.Write, w => warnings.Add(w), () => null, root);
            Check(listNull.Load(3, "run-a", out err) == null && err != null, "清單是 null：當成讀不了（不確定檔案在不在）");
            Eq(warnings.Count, 0, "讀回 null 的幾條 Load 自己都不警告");

            // 沒給列檔名的委派（只有離線測試）：照 2.8.1 以前，null 當成沒有檔案
            var noList = new TabStore(_ => null, files.Write, w => warnings.Add(w));
            r = noList.Load(3, "run-a", out err);
            Check(r != null && err == null && r.Groups.Count == 0, "沒給列檔名的委派：讀回 null 當成沒有檔案");

            // 讀檔丟例外：readError 不含路徑
            var readThrows = new TabStore(_ => throw new System.IO.IOException($"Sharing violation on path {full}slot_3.json"), files.Write, w => warnings.Add(w), () => listed, root);
            r = readThrows.Load(3, "run-a", out err);
            Eq(err, $@"Sharing violation on path {Rules.SaveFolderAlias}\ModData\dbfoxtw_window-tabs\slot_3.json", "讀檔丟例外：readError 去掉路徑、相對的部分留著");
            Check(r == null, "讀檔丟例外：回傳 null");

            // 壞檔、.bad 寫不進去：兩個例外的訊息都不含路徑
            files.Files[path] = "{ not json";
            var badFails = new TabStore(files.Read, (n, t) =>
            {
                if (n.EndsWith(".bad", StringComparison.Ordinal)) throw new System.IO.IOException($"Disk full on path {full}{n}");
                files.Write(n, t);
            }, w => warnings.Add(w), () => listed, root);
            r = badFails.Load(3, "run-a", out err);
            Check(r == null && err != null && err.Contains("內容壞了") && err.Contains(Rules.SaveFolderAlias) && !err.Contains("Bob")
                  && err.Contains(path + ".bad"), $".bad 寫不進去：readError 不含路徑、還有檔名（實際「{err}」）");

            // 壞檔、備份成功的警告：JSON 的例外訊息也過一次（Newtonsoft 轉不了型別時會把欄位的值寫進訊息，手改的檔可能放了路徑）
            warnings.Clear();
            var jsonPath = new TabStore(n => n == path ? $"{{ \"slot\": \"{full.Replace("\\", "\\\\")}\" }}" : files.Read(n), files.Write, w => warnings.Add(w), () => listed, root);
            r = jsonPath.Load(3, "run-a", out err);
            Check(r != null && err == null && warnings.Count == 1 && warnings[0].Contains("備份成 " + path + ".bad"), "壞檔、備份成功：新的一份、警告一次");
            Check(warnings.Count == 1 && !warnings[0].Contains("Bob") && warnings[0].Contains(Rules.SaveFolderAlias), $"壞檔的警告不含路徑、換成代稱（實際「{(warnings.Count > 0 ? warnings[0] : "")}」）");

            // Hide 用建構子給的存檔資料夾（Tabs.Persist 的寫入警告用它）
            Eq(store.Hide($"Sharing violation on path {full}slot_3.json"), $@"Sharing violation on path {Rules.SaveFolderAlias}\ModData\dbfoxtw_window-tabs\slot_3.json",
               "TabStore.Hide：用建構子給的存檔資料夾");
            Eq(noList.Hide(@"on path C:\Users\Bob\x"), $@"on path {Rules.UserFolderAlias}\x", "TabStore.Hide：沒給存檔資料夾時照樣換使用者資料夾");
        }

        /// <summary>
        /// 讀寫分頁檔失敗的警告都去掉路徑（#4）、正式版有給列檔名的委派與存檔資料夾（#1、#4；2.8.1 起）：讀原始碼查。
        /// 比對前先拿掉整行的註解。
        /// </summary>
        static void HidePathsSourceTest()
        {
            var root = FindModRoot();
            Check(root != null, "找得到 mod 的資料夾，裡面有 mod/src");
            if (root == null) return;
            string Read(string name) => string.Join("\n", File.ReadAllText(Path.Combine(root, "mod", "src", name)).Replace("\r\n", "\n")
                .Split('\n').Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
            var store = Read("TabStore.cs");
            Check(store.Contains("readError = Hide(e.Message);"), "TabStore.Load：讀檔丟例外的 readError 經過 Hide");
            Check(store.Contains("readError = $\"內容壞了（{Hide(e.Message)}），備份 {bad} 也寫不進去（{Hide(be.Message)}）\";"),
                "TabStore.Load：壞檔與 .bad 寫不進去的兩個例外都經過 Hide");
            Check(store.Contains("_warn($\"{name} 讀不了（{Hide(e.Message)}），改用新的一份；原內容備份成 {bad}\");"), "TabStore.Load：壞檔的警告經過 Hide");
            Check(store.Contains("return $\"讀回空的，列出資料夾裡的檔案也失敗（{Hide(e.Message)}）\";"), "TabStore.ConfirmMissing：列舉丟例外的訊息經過 Hide");
            // 用 Regex 找出所有 .Message 的用法，每個都要包在 Hide( 裡
            foreach (var src in new[] { ("TabStore.cs", store) })
                foreach (Match m in Regex.Matches(src.Item2, @"\b\w+\.Message\b"))
                {
                    int s = Math.Max(0, m.Index - 5);
                    Check(src.Item2.Substring(s, m.Index - s) == "Hide(", $"{src.Item1}：{m.Value} 經過 Hide（位置 {m.Index}）");
                }
            // 印整個例外（{e}、{be}、e.ToString()）也會帶出含路徑的訊息，TabStore 裡一律不准（只讀審查提的）
            foreach (Match m in Regex.Matches(store, @"\{(e|be|ex)\}|\b(e|be|ex)\.ToString\(\)"))
                Check(false, $"TabStore.cs：不印整個例外（{m.Value}，位置 {m.Index}）");
            Check(!Regex.IsMatch(store, @"\{(e|be|ex)\}|\b(e|be|ex)\.ToString\(\)"), "TabStore.cs：沒有印整個例外的插值");
            Check(store.Contains("readError = ConfirmMissing(name);") && store.Contains("return readError == null ? fresh : null;"),
                "TabStore.Load：讀回 null 時用清單確認，確認不了回傳 null");
            var tabs = Read("Tabs.cs");
            Check(tabs.Contains("失敗：{_store.Hide(e.Message)}（每 {RetryGate.Seconds:0} 秒再試"), "Tabs.Persist：寫入失敗的警告經過 Hide");
            Check(tabs.Contains("WindowTabsMod.Log.Warning($\"讀不了 {WindowTabsMod.DataFolder}\\\\{TabStore.FileName(slot)}（第 {slot} 槽；{readError}）："),
                "Tabs.Record：讀不了的警告寫 readError（TabStore 已經去掉路徑）");
            var mod = Read("WindowTabsMod.cs");
            Check(mod.Contains("() => ModHelper.ListModDataFiles(ModId),") && mod.Contains("Application.persistentDataPath));"),
                "WindowTabsMod.Init：TabStore 有給列檔名的委派與存檔資料夾");
            Check(!Read("Rules.cs").Contains("Environment.") && !store.Contains("Environment."), "去路徑不用 System.Environment");
            Check(!Read("Rules.cs").Contains("RegexOptions.Compiled"), "正規式不用 Compiled（不在執行時產生程式碼）");
        }

        /// <summary>
        /// 2.8.1 的修正碰 Unity 的部分（Tabs）讀原始碼查：甩一下就放開也記住組的位置（#6）、讀不了分頁檔時不快取不動作（#1）、
        /// 寫入失敗後隔幾秒重試（#7）、併到只剩一頁在店裡的組時目標位置與預告用同一個判斷（#3）；
        /// 審查後改的：讀檔後丟失效編號用讀檔那一刻的計數器、回主選單與讀檔時丟掉寫不進去的改動並記警告、
        /// 拖走目前那頁時接下來那頁打不開就試下一個。比對前先拿掉整行的註解。
        /// </summary>
        static void FixSourceTest()
        {
            var root = FindModRoot();
            Check(root != null, "找得到 mod 的資料夾，裡面有 mod/src");
            if (root == null) return;
            string Read(string name) => string.Join("\n", File.ReadAllText(Path.Combine(root, "mod", "src", name)).Replace("\r\n", "\n")
                .Split('\n').Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
            string Body(string src, string signature)
            {
                int i = src.IndexOf(signature, StringComparison.Ordinal);
                if (i < 0) return "";
                int j = src.IndexOf("\n        }\n", i, StringComparison.Ordinal);
                return j < 0 ? src.Substring(i) : src.Substring(i, j - i);
            }
            bool Before(string src, string first, string second)
            {
                int a = src.IndexOf(first, StringComparison.Ordinal), b = src.IndexOf(second, StringComparison.Ordinal);
                return a >= 0 && b > a;
            }
            var tabs = Read("Tabs.cs");

            // #6：Reconcile 在 DragWindow 時跟著被拖的視窗改組的位置，不看按著沒有（放開那一幀也記）、不看走不到的 PressWindow
            var reconcile = Body(tabs, "static void Reconcile(");
            Check(reconcile.Contains("else if (_mode == Mode.DragWindow && _dragWindow != null && ReferenceEquals(_dragWindow, w))\n                    SetGroupPos(g, cur);"),
                "Reconcile：DragWindow 而且是被拖的視窗就記組的位置");
            Check(reconcile.Length > 0 && !reconcile.Contains("held") && !reconcile.Contains("Mode.PressWindow") && !reconcile.Contains("_pressWindow"),
                "Reconcile：不看按著沒有、不看 PressWindow 與 _pressWindow（只是按著沒動不記）");
            var tick = Body(tabs, "internal static void Tick()");
            Check(Before(tick, "Reconcile(r, byId, items);", "HandleInput(r, windows, held);"), "Tick：先整理再處理滑鼠（放開那一幀整理時還在 DragWindow）");

            // #1：讀不了時 Record 回傳 null、不快取，隔幾秒再讀，警告只記一次，恢復記一行；TryGetRun 不成立不碰重試的計時
            var record = Body(tabs, "static TabRecord Record()");
            Check(Before(record, "GameState.TryGetRun(", "_loadGate.Ready(now)") && Before(record, "_loadGate.Ready(now)", "_store.Load(slot, runId, out var readError)"),
                "Record：先看遊戲載入了沒，再看重試的時間，才讀檔");
            int iNull = record.IndexOf("if (rec == null)", StringComparison.Ordinal);
            int iFail = iNull < 0 ? -1 : record.IndexOf("if (_loadGate.Fail(now))", iNull, StringComparison.Ordinal);
            int iWarn = iFail < 0 ? -1 : record.IndexOf("Log.Warning(", iFail, StringComparison.Ordinal);
            int iRet = iWarn < 0 ? -1 : record.IndexOf("return null;", iWarn, StringComparison.Ordinal);
            int iCache = record.IndexOf("_rec = rec;", StringComparison.Ordinal);
            Check(iNull >= 0 && iFail > iNull && iWarn > iFail && iRet > iWarn && iCache > iRet,
                "Record：讀不了時（rec 是 null）記一次警告、回傳 null，不快取");
            int iFailKey = iNull < 0 ? -1 : record.IndexOf("_loadFailKey = key;", iNull, StringComparison.Ordinal);
            Check(iFailKey > iNull && iFailKey < iRet, "Record：讀不了時記下是哪一槽（_loadFailKey）");
            Check(record.Contains("string key = RunKey(slot, runId);")
                  && Before(record, "if (_loadGate.Failing && key != _loadFailKey) _loadGate.Reset();", "_loadGate.Ready(now)"),
                "Record：換了一槽（key 和讀不了的那一槽不同）時重新算，再看重試的時間");
            Check(record.Contains("if (_loadGate.Succeed()) WindowTabsMod.Log.Msg("), "Record：恢復時記一行");
            Check(tick.Contains("if (r == null || GameWindows.Outside()) { HideAll(); return; }"), "Tick：r 是 null 時收起分頁條、不動作（不會寫檔）");
            var reset = Body(tabs, "internal static void Reset()");
            var onLoaded = Body(tabs, "internal static void OnGameLoaded()");
            Check(reset.Contains("_loadGate.RetryNow();") && onLoaded.Contains("_loadGate.RetryNow();"),
                "Reset、OnGameLoaded：讀不了的話馬上再讀一次");

            // 讀檔後丟失效編號用讀檔那一刻的計數器與那一份的 key（審查後改）：等重讀的這段時間遊戲照常發編號，用整理當下的會漏丟
            Check(Before(onLoaded, "_prunePending = true;", "PrunePending(Record());")
                  && Before(onLoaded, "_pruneCounter = ps != null ? ps.currentUniqueId : (int?)null;", "PrunePending(Record());")
                  && Before(onLoaded, "_pruneKey = GameState.TryGetRun(out int slot, out string runId) ? RunKey(slot, runId) : null;", "PrunePending(Record());")
                  && onLoaded.Contains("var ps = GameState.Store();"),
                "OnGameLoaded：先記下要整理、讀檔那一刻的計數器與是哪一份，再讀、整理");
            var prune = Body(tabs, "static void PrunePending(TabRecord r)");
            int iKey = prune.IndexOf("if (_pruneKey != null && RunKey(r.Slot, r.RunId) != _pruneKey)", StringComparison.Ordinal);
            int iKeyClear = iKey < 0 ? -1 : prune.IndexOf("ClearPrune();", iKey, StringComparison.Ordinal);
            int iKeyRet = iKeyClear < 0 ? -1 : prune.IndexOf("return;", iKeyClear, StringComparison.Ordinal);
            int iCounter = prune.IndexOf("if (_pruneCounter.HasValue) counter = _pruneCounter.Value;", StringComparison.Ordinal);
            Check(Before(prune, "if (!_prunePending || r == null) return;", "if (_pruneKey != null") && iKey >= 0 && iKeyClear > iKey && iKeyRet > iKeyClear && iCounter > iKeyRet,
                "PrunePending：讀不了（r 是 null）時留到下次；讀到的不是讀檔時那一份就清掉待整理、不整理");
            int iElse = iCounter < 0 ? -1 : prune.IndexOf("var ps = GameState.Store();", iCounter, StringComparison.Ordinal);
            int iPsNull = iElse < 0 ? -1 : prune.IndexOf("if (ps == null) return;", iElse, StringComparison.Ordinal);
            int iPsCounter = iPsNull < 0 ? -1 : prune.IndexOf("counter = ps.currentUniqueId;", iPsNull, StringComparison.Ordinal);
            Check(iElse > iCounter && iPsNull > iElse && iPsCounter > iPsNull,
                "PrunePending：用讀檔那一刻記下的計數器，記的時候拿不到 PlayerStore 才用現在的（這時也拿不到就留到下次）");
            int iClear = iPsCounter < 0 ? -1 : prune.IndexOf("ClearPrune();", iPsCounter, StringComparison.Ordinal);
            int iPrune = iClear < 0 ? -1 : prune.IndexOf("int n = r.PruneStale(counter);", iClear, StringComparison.Ordinal);
            Check(iClear > iPsCounter && iPrune > iClear && !prune.Contains("PruneStale(ps.") && Before(prune, "if (n == 0) return;", "Persist(r);"),
                "PrunePending：整理了才清待整理、用記下的計數器整理、有丟才寫");
            var clearPrune = Body(tabs, "static void ClearPrune()");
            Check(clearPrune.Contains("_prunePending = false;") && clearPrune.Contains("_pruneCounter = null;") && clearPrune.Contains("_pruneKey = null;"),
                "ClearPrune：清掉待整理、記下的計數器與 key");
            Check(reset.Contains("ClearPrune();"), "Reset：回主選單、換場景時清掉待整理");
            Check(Before(tick, "var r = Record();", "PrunePending(r);") && Before(tick, "PrunePending(r);", "if (r == null || GameWindows.Outside())"),
                "Tick：讀檔那一刻讀不了的話，重讀成功的那一幀整理失效編號");

            // 回主選單、讀檔（_rec 清掉）時，寫入一直失敗中的改動記警告並丟掉，寫入失敗的狀態重新算（審查後改）
            Check(Before(reset, "DropUnsaved();", "_rec = null;") && Before(onLoaded, "DropUnsaved();", "_rec = null;"),
                "Reset、OnGameLoaded：清掉 _rec 之前先處理還沒寫進去的（DropUnsaved，槽號從清掉前的 _rec 拿）");
            var dropUnsaved = Body(tabs, "static void DropUnsaved()");
            int iDu = dropUnsaved.IndexOf("if (_dirty && _saveGate.Failing)", StringComparison.Ordinal);
            int iDuWarn = iDu < 0 ? -1 : dropUnsaved.IndexOf("WindowTabsMod.Log.Warning(", iDu, StringComparison.Ordinal);
            int iDuDirty = iDuWarn < 0 ? -1 : dropUnsaved.IndexOf("\n            _dirty = false;", iDuWarn, StringComparison.Ordinal);
            int iDuGate = iDuDirty < 0 ? -1 : dropUnsaved.IndexOf("\n            _saveGate.Reset();", iDuDirty, StringComparison.Ordinal);
            Check(iDu >= 0 && iDuWarn > iDu && iDuDirty > iDuWarn && iDuGate > iDuDirty,
                "DropUnsaved：寫入失敗中的改動記警告；不管失不失敗都清掉 _dirty、寫入失敗的狀態重新算");
            Check(dropUnsaved.Contains("_rec != null ?") && dropUnsaved.Contains("_rec.Slot"), "DropUnsaved：警告的槽號從 _rec 拿，拿不到就不寫");

            // #7：寫不進去時 _dirty 設回 true、隔幾秒再寫、警告只記一次、成功記一行；直接叫 Persist 的不等
            var persist = Body(tabs, "static void Persist(TabRecord r)");
            Check(Before(persist, "_dirty = false;", "_store.Save(r);") && Before(persist, "catch (Exception e)", "_dirty = true;"), "Persist：寫入丟例外時設回還沒寫");
            Check(Before(persist, "_saveGate.Fail(Time.unscaledTime)", "Log.Warning(") && persist.Contains("if (_saveGate.Succeed()) WindowTabsMod.Log.Msg("),
                "Persist：連續失敗只警告一次、成功記恢復");
            Check(tick.Contains("if (_dirty && !held && _saveGate.Ready(Time.unscaledTime)) Persist(r);"), "Tick：還沒寫的等重試時間到了才再寫");
            Check(!persist.Contains("_saveGate.Ready"), "Persist 本身不看重試的時間（合併、重排照舊馬上寫）");

            // #3：DropWindow、DropTab 的目標位置與 Arrivals、Merge 用同一個 alive；預告與鏈條用同一個判斷
            Check(tabs.Contains("gT != null && !TabRecord.StartsNewGroup(gT, alive) ? new Vector2(gT.X, gT.Y) : GameWindows.Position(target);"),
                "TargetPosition：目標那組會開新組時用目標視窗現在的位置");
            foreach (var (sig, who, drag) in new[] { ("static void DropWindow(TabRecord r)", "DropWindow", "idD"), ("static void DropTab(TabRecord r,", "DropTab", "_pressId") })
            {
                var body = Body(tabs, sig);
                Check(body.Contains($"var alive = AliveOrNull({drag}, idT);") && body.Contains("var tPos = TargetPosition(gT, t.Window, alive);")
                      && body.Contains("r.Arrivals(moving, idT, alive);") && Regex.IsMatch(body, @"r\.Merge\([^;]*, alive\);")
                      && !body.Contains("new Vector2(gT.X, gT.Y)"),
                    $"{who}：目標位置、Arrivals、Merge 用同一個 alive");
            }
            Check(Body(tabs, "static string PreviewLabel(TabRecord r, Target t)").Contains("r.PreviewNumbers(moving, idT, NameOf, AliveOrNull(dragged, idT));"),
                "PreviewLabel：預告的編號用和放開時一樣的 alive");
            Check(Body(tabs, "static void UpdateStrips(").Contains("spec.Locked = g.Locked && !TabRecord.StartsNewGroup(g,"),
                "UpdateStrips：只剩一頁在店裡、畫預告時不畫鏈條（放開後是沒鎖的新組）");

            // 拖走目前那頁、接下來那頁打不開（上鎖的容器）時試下一個（審查後改）：照 OpenOrder、只試店裡有的，開得起來的改成那組的目前那頁
            var showSource = Body(tabs, "static void ShowSource(TabRecord r, SourceChange c, Dictionary<int, GameItem> items)");
            Check(showSource.Contains("foreach (var id in c.OpenOrder())")
                  && showSource.Contains("if (!items.TryGetValue(id, out var item) || !GameWindows.Open(item, pos, false)) continue;")
                  && showSource.Contains("var pos = new Vector2(c.X, c.Y);"),
                "ShowSource：照 OpenOrder 依序試店裡有的，用原本的位置開（GameWindows.Open，不出聲）");
            int iOpen = showSource.IndexOf("GameWindows.Open(item, pos, false)", StringComparison.Ordinal);
            int iFind = iOpen < 0 ? -1 : showSource.IndexOf("var g = r.Find(id);", iOpen, StringComparison.Ordinal);
            int iSet = iFind < 0 ? -1 : showSource.IndexOf("if (g != null && g.Active != id) { g.Active = id; _dirty = true; }", iFind, StringComparison.Ordinal);
            int iStop = iSet < 0 ? -1 : showSource.IndexOf("return;", iSet, StringComparison.Ordinal);
            Check(iFind > iOpen && iSet > iFind && iStop > iSet, "ShowSource：開起來的不是 NewActive 時改成那組的目前那頁、標成要寫檔；第一個開得起來的就停");
            var dropTab = Body(tabs, "static void DropTab(TabRecord r,");
            int iShow1 = dropTab.IndexOf("ShowSource(r, c, items);", StringComparison.Ordinal);
            int iShow2 = iShow1 < 0 ? -1 : dropTab.IndexOf("ShowSource(r, c, items);", iShow1 + 1, StringComparison.Ordinal);
            Check(dropTab.Contains("foreach (var c in sources) ShowSource(r, c, items);") && iShow2 > iShow1
                  && dropTab.IndexOf("Persist(r);", iShow2, StringComparison.Ordinal) > iShow2 && !dropTab.Contains("ShowSource(c, items)"),
                "DropTab：移過去、拖出來都把分頁組給 ShowSource，之後寫檔");
        }

        /// <summary>
        /// Demo 版（1.0.0，MelonLoader）用 System.Text.Json 寫出來的檔（照格式：縮排、中文不跳脫、
        /// 位置是整數或小數、numbers 的鍵是字串、各層都可能有不認得的欄位）。玩家自己把 Demo 的檔搬過來、或新版 mod 加了欄位時，
        /// 正式版（Newtonsoft）照樣讀得懂、寫回去欄位不丟；System.Text.Json 也讀得懂 Newtonsoft 寫的。
        /// </summary>
        static void DemoFileTest()
        {
            const string demo = @"{
  ""version"": 1,
  ""slot"": 9,
  ""runId"": ""5f0c2a7e-1d2b-4c3a-9e8f-0a1b2c3d4e5f"",
  ""groups"": [
    {
      ""members"": [
        123,
        456,
        -102
      ],
      ""active"": 456,
      ""x"": -210,
      ""y"": 140.5,
      ""numbers"": {
        ""123"": {
          ""n"": 1,
          ""name"": ""儲藏區"",
          ""tint"": ""#ff0000""
        },
        ""456"": {
          ""n"": 2,
          ""name"": ""儲藏區""
        }
      },
      ""pinned"": true
    },
    {
      ""members"": [
        7,
        8
      ],
      ""active"": 7,
      ""x"": 0,
      ""y"": 0
    }
  ],
  ""future"": {
    ""list"": [
      1,
      2
    ],
    ""note"": ""中文""
  }
}";
            var warnings = new List<string>();
            var files = new MemoryFiles();
            files.Files[TabStore.FileName(9)] = demo;
            var store = NewStore(files, warnings);
            var r = store.Load(9, "5f0c2a7e-1d2b-4c3a-9e8f-0a1b2c3d4e5f");
            Eq(warnings.Count, 0, "Demo 版的檔：讀的時候沒有警告");
            Eq(r.Groups.Count, 2, "Demo 版的檔：兩組都在");
            var g = r.Groups[0];
            Seq(g.Members, new[] { 123, 456, -102 }, "Demo 版的檔：分頁順序（含固定設施的負數）");
            Eq((g.Active, g.X, g.Y), (456, -210f, 140.5f), "Demo 版的檔：目前那頁與位置（整數、小數都讀得懂）");
            Check(g.Numbers != null && g.Numbers.Count == 2 && g.Numbers[123].N == 1 && g.Numbers[456].N == 2 && g.Numbers[456].Name == "儲藏區",
                "Demo 版的檔：分頁名稱的編號");
            Check(g.Numbers[123].Extra != null && (string)g.Numbers[123].Extra["tint"] == "#ff0000", "Demo 版的檔：編號裡不認得的欄位讀進來");
            Check(g.Extra != null && (bool)g.Extra["pinned"], "Demo 版的檔：組裡不認得的欄位讀進來");
            Check(r.Extra != null && r.Extra.ContainsKey("future"), "Demo 版的檔：最外層不認得的欄位讀進來");
            Check(r.Groups[1].Numbers == null, "Demo 版的檔：沒有編號的組是 null");

            store.Save(r);
            var text = files.Files[TabStore.FileName(9)];
            Check(text.Contains("儲藏區") && text.Contains("\"note\": \"中文\""), "寫回去：中文照原樣、不跳脫");
            Check(text.Contains("\"tint\"") && text.Contains("\"pinned\"") && text.Contains("\"future\""), "寫回去：各層不認得的欄位都還在");
            Check(!text.Contains("\"Extra\"") && !text.Contains("\"Members\""), "寫回去：欄位名稱照原本的小寫（沒有用 C# 的名稱）");
            Check(text.Contains("\n  \"groups\": ["), "寫回去：照樣縮排（玩家打開看得懂）");

            // 寫回去的再讀一次（Newtonsoft 自己讀自己）：內容不變
            var again = store.Load(9, "5f0c2a7e-1d2b-4c3a-9e8f-0a1b2c3d4e5f");
            Check(again.Groups.Count == 2 && again.Groups[0].Members.SequenceEqual(new[] { 123, 456, -102 }) && again.Groups[0].Active == 456
                  && again.Groups[0].X == -210f && again.Groups[0].Y == 140.5f && again.Groups[0].Numbers[456].N == 2,
                "寫回去再讀：組、位置、編號都一樣");
            var future = again.Extra["future"] as JObject;
            Check(future != null && (string)future["note"] == "中文" && future["list"] is JArray list && list.Count == 2,
                "寫回去再讀：最外層不認得的欄位內容（物件、陣列）一樣");

            // System.Text.Json（Demo 版的寫法）也讀得懂 Newtonsoft 寫的
            var stj = System.Text.Json.JsonSerializer.Deserialize<OldRecord>(text);
            Check(stj != null && stj.Slot == 9 && stj.Groups.Count == 2 && stj.Groups[0].Members.SequenceEqual(new[] { 123, 456, -102 }) && stj.Groups[0].X == -210f,
                "System.Text.Json 讀得懂寫回去的檔");

            // 同一槽開了新遊戲（runId 不同）：新的一份、不警告
            warnings.Clear();
            var other = store.Load(9, "another-run");
            Check(other.Groups.Count == 0 && other.RunId == "another-run" && other.Slot == 9, "別場遊戲：新的一份（槽位、runId 是現在的）");
            Eq(warnings.Count, 0, "別場遊戲：不警告");
            Check(!files.Files.ContainsKey(TabStore.FileName(9) + ".bad"), "別場遊戲：不當成壞檔");
        }

        /// <summary>
        /// 不認得的欄位裡像日期的字串：Newtonsoft 預設會把含時間的 ISO 日期讀成 DateTime、寫回去格式變了
        /// （小數秒的寫法、時區換成本機的），TabStore 設了 DateParseHandling.None，最外層、每組、每個編號裡都要原樣寫回去。
        /// 三個值都挑了預設會被改掉的寫法（拿掉 DateParseHandling.None 時這裡會失敗，2026-10-29 試過）；
        /// 只有日期的（"2026-10-29"）Newtonsoft 本來就不當日期，一起放著確認。
        /// </summary>
        static void DateStringTest()
        {
            const string withDates = @"{
  ""version"": 1,
  ""slot"": 3,
  ""runId"": ""run-d"",
  ""seen"": ""2026-10-29T00:00:00.000Z"",
  ""day"": ""2026-10-29"",
  ""groups"": [
    {
      ""members"": [
        4,
        5
      ],
      ""active"": 4,
      ""x"": 0,
      ""y"": 0,
      ""seen"": ""2026-10-28T12:34:56.100"",
      ""numbers"": {
        ""4"": {
          ""n"": 1,
          ""name"": ""箱"",
          ""seen"": ""2026-10-27T01:02:03-05:00""
        },
        ""5"": {
          ""n"": 2,
          ""name"": ""箱""
        }
      }
    }
  ]
}";
            var warnings = new List<string>();
            var files = new MemoryFiles();
            var path = TabStore.FileName(3);
            files.Files[path] = withDates;
            var store = NewStore(files, warnings);
            var r = store.Load(3, "run-d");
            Eq(warnings.Count, 0, "像日期的字串：讀的時候沒有警告");
            Check(r.Extra != null && r.Extra["seen"].Type == JTokenType.String, "像日期的字串：最外層讀進來還是字串");
            Check(r.Groups.Count == 1 && r.Groups[0].Extra != null && r.Groups[0].Extra["seen"].Type == JTokenType.String,
                "像日期的字串：組裡讀進來還是字串");
            Check(r.Groups.Count == 1 && r.Groups[0].Numbers != null && r.Groups[0].Numbers[4].Extra != null
                  && r.Groups[0].Numbers[4].Extra["seen"].Type == JTokenType.String, "像日期的字串：編號裡讀進來還是字串");
            store.Save(r);
            var text = files.Files[path];
            Check(text.Contains("\"seen\": \"2026-10-29T00:00:00.000Z\"") && text.Contains("\"day\": \"2026-10-29\""),
                "像日期的字串：最外層寫回去完全一樣");
            Check(text.Contains("\"seen\": \"2026-10-28T12:34:56.100\""), "像日期的字串：組裡寫回去完全一樣");
            Check(text.Contains("\"seen\": \"2026-10-27T01:02:03-05:00\""), "像日期的字串：編號裡寫回去完全一樣");
        }

        /// <summary>舊版 mod（0.1.0）的資料檔格式：沒有 numbers，不認得的欄位用 JsonExtensionData 留著。</summary>
        sealed class OldRecord
        {
            [System.Text.Json.Serialization.JsonPropertyName("version")] public int Version { get; set; }
            [System.Text.Json.Serialization.JsonPropertyName("slot")] public int Slot { get; set; }
            [System.Text.Json.Serialization.JsonPropertyName("runId")] public string RunId { get; set; }
            [System.Text.Json.Serialization.JsonPropertyName("groups")] public List<OldGroup> Groups { get; set; }
            [System.Text.Json.Serialization.JsonExtensionData] public Dictionary<string, System.Text.Json.JsonElement> Extra { get; set; }
        }

        sealed class OldGroup
        {
            [System.Text.Json.Serialization.JsonPropertyName("members")] public List<int> Members { get; set; }
            [System.Text.Json.Serialization.JsonPropertyName("active")] public int Active { get; set; }
            [System.Text.Json.Serialization.JsonPropertyName("x")] public float X { get; set; }
            [System.Text.Json.Serialization.JsonPropertyName("y")] public float Y { get; set; }
            [System.Text.Json.Serialization.JsonExtensionData] public Dictionary<string, System.Text.Json.JsonElement> Extra { get; set; }
        }
    }
}
