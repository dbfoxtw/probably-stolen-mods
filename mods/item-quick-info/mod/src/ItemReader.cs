using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 找畫面上看得到的物品、讀它要顯示的行。只讀物品的 tag 與遊戲的唯讀判斷，不改任何東西。
    /// 找畫面上的物品從遊戲的視窗清單往下走視窗、儲存區、物品（見 VisibleItems、FindItemsByData），出錯時才退回從每個場景的根物件往下找（FindItems）。
    /// 條件照遊戲提示框的各個 Helper，不白給遊戲藏起來的資訊。
    /// GameItem、ItemFeature、各種 GameInventory 是一般的 C# 類別，可以用 ?. 與 ??=；TreeNodeRender、RectMask2D 這些 Unity 物件用 == null。
    /// </summary>
    static class ItemReader
    {
        const string LiquidTag = "LIQUID_CONTAINER_TAG";
        const string WineTag = "WINE_CONTAINER_TAG";
        const string CapacityTag = "LIQUID_CONTAINER_CAPACITY";
        const string GraduatedTag = "GRADUATED_CONTAINER_TAG";
        /// <summary>裝濾材的東西（WaterHelper.InitLiquidContainerItem 的 isFilterContainer；正式版只有水罐 water_pitcher）。</summary>
        const string FilterContainerTag = "FILTER_CONTAINER_TAG";
        /// <summary>濾材（濾水器、高級濾水器、水耕蘆葦的莖、紫外線燈都有；紫外線燈沒有耐久，不算，見 AddFilter）。</summary>
        const string WaterFilterTag = "WATER_FILTER";
        const string PowerSourceTag = "power_source_item";
        const string EnergyTag = "power_source_item_energy";
        const string MaxEnergyTag = "power_source_item_max_energy";
        const string RechargeableTag = "MACHINE_RECHARGABLE_TAG";
        const string BrokenTag = "BROKEN_MACHINE_TAG";
        // 熱度、使用次數、耐久度、金屬錠純度的 tag：StolenHelper、UseCountHelper、DurabilityHelper、IngotPurityHelper 的常數
        const string StolenTag = "STOLEN_TAG";
        const string StolenValueTag = "STOLEN_VALUE_INT";
        // 違禁品（1.12.0）：ContrabandHelper.CONTRABAND_ITEM_TAG 與等級的字串 tag CONTRABAND_LEVEL
        const string ContrabandTag = "CONTRABAND_ITEM_TAG";
        const string ContrabandLevelTag = "CONTRABAND_LEVEL";
        const string UseCountTag = "USE_COUNT_ITEM_TAG";
        // 上限 MAX_USE_COUNT_INT 不顯示，不讀
        const string UseCurrentTag = "CURRENT_USE_COUNT_INT";
        /// <summary>耐久度的 tag，也是它的特徵的 identifier（DurabilityHelper.FeatureDurability）。</summary>
        const string DurabilityTag = "DURABILITY_TAG";
        const string DurabilityFakeTag = "DURABILITY_FAKE_TAG";
        const string MaxDurabilityTag = "MAX_DURABILITY_TAG";
        /// <summary>金屬錠純度的 tag（字串是 INGOT_PURITY_HIGH 這類常數），也是它的特徵的 identifier（IngotPurityHelper.FeaturePurity）。</summary>
        const string IngotPurityTag = "INGOT_PURITY_TAG";
        const string IngotPurityFakeTag = "INGOT_PURITY_FAKE_TAG";
        /// <summary>藥品的純度（double，ChemicalProductHelper.CHEMICAL_PRODUCT_PURITY_TAG；遊戲 GetPurity 沒有這個 tag 時回 0）。</summary>
        const string DrugPurityTag = "CHEMICAL_PRODUCT_PURITY_TAG";

        /// <summary>找節點的緩衝（舊的找法：每個場景的根物件輪流用，不每次配置）。</summary>
        static readonly List<TreeNodeRender> _nodes = new List<TreeNodeRender>();
        /// <summary>場景的根物件的緩衝。</summary>
        static readonly List<GameObject> _roots = new List<GameObject>();

        /// <summary>
        /// VisibleItems 回傳的清單（每 0.25 秒找一次，不每次 new）。呼叫端（Runner 的兩條重算）在同一幀用完、不留著它；
        /// 下一次找的時候先清掉，換場景（Reset）也清掉，不留著上一個場景的物品。
        /// </summary>
        static readonly List<GameItemElement> _visible = new List<GameItemElement>();
        /// <summary>
        /// 資料端的找法走過的節點與待走的佇列（正式的找法每輪都用，所以一開始就建、重複用）。遊戲的 GraphNodeStorage 實作（GameItem、
        /// 各種儲存區、PixelWindow）都沒有覆寫 Equals／GetHashCode（Rev16 查過），預設的比較就是參照比較，不另外寫比較器。用完清掉（不留遊戲物件的參照）。
        /// </summary>
        static readonly HashSet<GraphNodeStorage> _dataVisited = new HashSet<GraphNodeStorage>();
        static readonly Queue<GraphNodeStorage> _dataQueue = new Queue<GraphNodeStorage>();
        /// <summary>遊戲的視窗裡的儲存區（MachineryContainerUtils.Collect 收進來；不叫 PixelWindow.children，免得每個視窗 new 一個清單）。</summary>
        static readonly List<GraphNodeStorage> _windowStorage = new List<GraphNodeStorage>();
        /// <summary>正式的找法每輪的計數（只用「走了幾個節點」當效能 log 的「節點」；記數只是加整數）。</summary>
        static readonly DataFindStats _walk = new DataFindStats();
        /// <summary>
        /// 這個場景之內資料端的找法出過錯：之後這個場景都用舊的找法，免得每 0.25 秒丟一次例外；換場景（Reset）再試資料端。
        /// </summary>
        static bool _dataFailed;

        static bool _ddolLogged;
        // 資料端找法核對（除錯模式，CheckDataFind）用的，第一次核對時才建：玩家的版本不配置
        static List<GameItemElement> _dataItems, _dataCur, _dataOnlyCur, _dataOnlyData;
        static HashSet<GameItemElement> _dataSetItems, _dataSetCur;
        static DataFindStats _dataStats;

        /// <summary>
        /// 畫面上看得到的物品：要畫標籤的物品（GameItemElement，過 IsShown）。顯示中（按著鍵，或 Toggle 開著）每 0.25 秒叫一次（Runner）；
        /// 總是顯示名稱、狀態圖示 Always 開著時，不按鍵也每 0.25 秒叫一次（常駐）。
        /// 決定 399 起用資料端的找法（FindItemsByData：從遊戲的視窗清單往下走視窗 → 儲存區 → 物品，不碰物品的子節點），每輪整個找、不做快取。
        /// 出錯時才退回舊的找法（FindItems：從場景的根物件往下 GetComponentsInChildren）：LogOnce 記一次，這個場景之內都用舊的找法，換場景再試資料端；
        /// 不另外定期核對、不加設定（除錯模式放開鍵時核對兩種找法一不一致，CheckDataFind）。
        /// 會漏的（別的 mod 用自己的介面放遊戲物品：CustomUIManager 的視窗不是遊戲的 PixelWindow，不在視窗清單裡）接受、不補。
        /// 決定 405 的量測版對照組「舊的找法」量完、決定 409 時拿掉（以前的 oldFind 參數）。
        /// 回傳的清單是重用的（_visible）：呼叫端同一幀用完，下一次找會清掉。順序：資料端是視窗清單廣度優先的順序，舊的找法是階層的順序；
        /// Runner、LabelRenderer 不靠順序，只影響物件池裡哪個框給哪個物品（兩個物品的標籤疊到時哪個在上面）。
        /// nodes：走了幾個節點（效能 log 的「節點」）：資料端是走過的遊戲資料節點（視窗、儲存區、物品），舊的找法是 TreeNodeRender（每個物品約 13 個）。
        /// </summary>
        internal static List<GameItemElement> VisibleItems(out int nodes)
        {
            _visible.Clear();
            if (!_dataFailed)
            {
                _walk.Clear();
                try
                {
                    FindItemsByData(_visible, _walk);
                    nodes = _walk.Walked;
                    return _visible;
                }
                catch (System.Exception e)
                {
                    // 遊戲改版拿掉了用到的成員（叫 FindItemsByData 時 JIT 就丟）、或走的途中出錯：這個場景之內改用舊的找法
                    _dataFailed = true;
                    ItemQuickInfoMod.LogOnce("用資料端的找法找畫面上的物品（這個場景之內改用從場景根物件往下找）", e);
                    _visible.Clear();
                }
            }
            nodes = FindItems(_visible);
            return _visible;
        }

        /// <summary>
        /// 換場景（Runner.Reset）：資料端出過錯的記號清掉（再試一次），找到的清單清掉（不留上一個場景的物品）。
        /// 出門選背包視窗的對應（BackpackChoices）也清掉。
        /// </summary>
        internal static void Reset()
        {
            _dataFailed = false;
            _visible.Clear();
            MindReader.Reset();
            BackpackChoices.Reset();
        }

        /// <summary>
        /// 舊的找法（以前是正式的找法，現在是資料端出錯時的退路與核對的對照）：從畫面上開著的部分往下找，找到的加進 into，回傳節點數。
        /// 不用 FindObjectsOfType&lt;TreeNodeRender&gt;：對腳本型別它要看過場景裡所有的 MonoBehaviour，連停用的（關著的箱子裡的物品節點）
        /// 也看過才篩掉，成本跟著店裡全部的物品走（改前量測：店主擁有約 800 個物品的存檔每次 7 ms，佔重算的 85～98%）。
        /// 改成：每個已載入的場景、加上 DontDestroyOnLoad 的場景，各自的根物件（Scene.GetRootGameObjects）往下
        /// GetComponentsInChildren(false)：不走進停用的 GameObject 底下，關著的箱子、視窗整串跳過，成本跟著畫面上開著的物件走。
        /// 範圍和 FindObjectsOfType 一樣（所有場景裡啟用中的；它另外排除 HideFlags.DontSave 的物件，遊戲的物品節點沒有用），
        /// 所以找到的節點也一樣；根物件互不重疊，不會重複。
        /// DontDestroyOnLoad 的場景一定要找到：畫面不是剛好 16:9（有黑邊）時，遊戲把打開的視窗停靠到那裡（LetterboxManager 的停靠層），
        /// 漏掉就是整批沒有標籤。拿不到它的根物件（萬一這個 Unity 版本不准）就退回 1.0.0 的找法（FindItemsOld），不要靜靜地漏掉。
        /// 不從根 Canvas 找（討論時原本的做法）：遊戲會切換 Canvas 元件的 enabled（LetterboxManager 的停靠層），停用的 Canvas
        /// 找不找得到、它底下的 Canvas 算不算根都不確定，可能漏找或重複；場景的根物件沒有這個問題。
        /// 每次都重新拿根物件、不快取：視窗停靠、浮動視窗的物件可能後來才建。
        /// 最重的店（節點 14508）每次 4～6 ms，大多花在物品自己的 13 個子節點，所以決定 399 換成資料端的找法。
        /// </summary>
        static int FindItems(List<GameItemElement> into)
        {
            if (_fallback) return FindItemsOld(into);
            try
            {
                int nodes = 0;
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    var scene = SceneManager.GetSceneAt(i);
                    if (!scene.IsValid() || !scene.isLoaded) continue; // 還在載入的場景拿不到根物件
                    _roots.Clear();
                    scene.GetRootGameObjects(_roots);
                    nodes += FindInRoots(into);
                }
                // DontDestroyOnLoad 的場景不在 SceneManager 的清單裡，從我們自己放在那裡的物件拿。
                // 只看 IsValid、不看 isLoaded：文件沒寫它的 isLoaded 是什麼，看了萬一是 false 就整批跳過
                var runner = ItemQuickInfoMod.RunnerObject;
                if (runner != null && runner.scene.IsValid())
                {
                    _roots.Clear();
                    try { runner.scene.GetRootGameObjects(_roots); }
                    catch (System.Exception e)
                    {
                        _fallback = true;
                        ItemQuickInfoMod.LogOnce("拿 DontDestroyOnLoad 場景的根物件（之後改用舊的找法）", e);
                        into.Clear();
                        return FindItemsOld(into);
                    }
                    nodes += FindInRoots(into);
                }
                return nodes;
            }
            finally
            {
                // 不留著遊戲物件的參照（換場景後就是銷毀的物件）；中途出錯也一樣
                _nodes.Clear();
                _roots.Clear();
            }
        }

        /// <summary>拿 DontDestroyOnLoad 場景的根物件失敗過：之後舊的找法一律用 1.0.0 的找法（見 FindItems）。</summary>
        static bool _fallback;

        /// <summary>_roots 裡啟用中的根物件，各自往下找節點、篩選後加進 into；回傳節點數。</summary>
        static int FindInRoots(List<GameItemElement> into)
        {
            int nodes = 0;
            foreach (var root in _roots)
            {
                if (root == null || !root.activeSelf) continue; // 根物件的 activeSelf 就是 activeInHierarchy
                // 自己先清：不依賴 GetComponentsInChildren 會不會先清掉 list
                _nodes.Clear();
                root.GetComponentsInChildren(false, _nodes);
                nodes += _nodes.Count;
                foreach (var node in _nodes) AddIfItem(node, into);
            }
            return nodes;
        }

        /// <summary>
        /// 1.0.0 的找法：場景裡所有啟用中的 TreeNodeRender。回傳節點數。只剩拿不到 DontDestroyOnLoad 場景時的退路
        /// （拿掉了）。
        /// </summary>
        static int FindItemsOld(List<GameItemElement> into)
        {
            var all = Object.FindObjectsOfType<TreeNodeRender>();
            foreach (var node in all) AddIfItem(node, into);
            return all.Length;
        }

        /// <summary>是物品本身那個節點（element 是物品、而且它的 handler 就是這個節點），而且 IsShown，就加進 into。</summary>
        static void AddIfItem(TreeNodeRender node, List<GameItemElement> into)
        {
            if (node == null || !(node.element is GameItemElement el)) return;
            if (!ReferenceEquals(el.handler, node)) return;
            if (IsShown(el)) into.Add(el);
        }

        /// <summary>
        /// 資料端找法核對（除錯模式：debug 或 perf 標記，Perf.StopShowing 在放開鍵的那一幀叫）：資料端的找法（FindItemsByData，正式的）與
        /// 舊的找法（FindItems，出錯時的退路）在同一幀各找一次要畫的物品（都過 IsShown），各自計時、比對（DataFindCheck），回傳一行 log。資料端先找。
        /// 決定 399 起取代決定 75 的找節點核對（從場景根物件往下對 FindObjectsOfType，早就核對完）。
        /// 兩段各自記期間發生的 GC 次數（GC.CollectionCount(0) 的前後差，取在計時的外面）：GC 剛好落在其中一段時那段的時間會被拉長，log 註明。
        /// 清單、集合重複用，用完清掉（不留著遊戲物件的參照）；只有不一致時才另外配置描述的字串。
        /// 第一次核對時另外記一行 DontDestroyOnLoad 場景的狀態（舊的找法要找它：有黑邊時停靠的視窗都在那裡；原本在找節點核對裡）。
        /// </summary>
        internal static string CheckDataFind()
        {
            _dataItems ??= new List<GameItemElement>();
            _dataCur ??= new List<GameItemElement>();
            _dataOnlyCur ??= new List<GameItemElement>();
            _dataOnlyData ??= new List<GameItemElement>();
            _dataSetItems ??= new HashSet<GameItemElement>();
            _dataSetCur ??= new HashSet<GameItemElement>();
            _dataStats ??= new DataFindStats();
            if (!_ddolLogged)
            {
                // 第一次核對時記一次 DontDestroyOnLoad 場景的狀態：有黑邊時停靠的視窗都在那裡，isLoaded 是什麼 Unity 文件沒寫
                _ddolLogged = true;
                var runner = ItemQuickInfoMod.RunnerObject;
                if (runner != null)
                {
                    var ddol = runner.scene;
                    ItemQuickInfoMod.Log.Msg($"效能｜找節點：DontDestroyOnLoad 場景「{ddol.name}」IsValid={ddol.IsValid()}、isLoaded={ddol.isLoaded}、" +
                        $"根物件 {(ddol.IsValid() ? ddol.rootCount : 0)} 個{(_fallback ? "；拿不到根物件，舊的找法已改用 FindObjectsOfType" : "")}");
                }
            }
            var s = _dataStats;
            s.Clear();
            try
            {
                int gc0 = System.GC.CollectionCount(0);
                long t0 = Perf.Now();
                FindItemsByData(_dataItems, s);
                long t1 = Perf.Now();
                int gc1 = System.GC.CollectionCount(0);
                long t2 = Perf.Now();
                s.CurNodes = FindItems(_dataCur);
                long t3 = Perf.Now();
                int gc2 = System.GC.CollectionCount(0);
                s.DataMs = Perf.Ms(t1 - t0);
                s.CurMs = Perf.Ms(t3 - t2);
                s.DataGc = gc1 - gc0;
                s.CurGc = gc2 - gc1;
                _dataSetItems.UnionWith(_dataItems);
                _dataSetCur.UnionWith(_dataCur);
                FindCheck.Missing(_dataCur, _dataSetItems, _dataOnlyCur);
                FindCheck.Missing(_dataItems, _dataSetCur, _dataOnlyData);
                s.DataItems = _dataItems.Count;
                s.CurItems = _dataCur.Count;
                s.OnlyCurCount = _dataOnlyCur.Count;
                s.OnlyDataCount = _dataOnlyData.Count;
                s.Duplicates = _dataItems.Count - _dataSetItems.Count;
                bool same = DataFindCheck.Same(s);
                return DataFindCheck.Line(s, same ? null : Describe(_dataOnlyCur), same ? null : Describe(_dataOnlyData));
            }
            finally
            {
                _dataItems.Clear();
                _dataCur.Clear();
                _dataOnlyCur.Clear();
                _dataOnlyData.Clear();
                _dataSetItems.Clear();
                _dataSetCur.Clear();
                _dataVisited.Clear();
                _dataQueue.Clear();
            }
        }

        /// <summary>
        /// 資料端的找法（量、是正式的找法；遊戲的寫法照 Rev16 查的，用到的成員 Rev13 也都有）：不碰物品的 13 個子節點、
        /// 不 GetComponentsInChildren，沿著遊戲資料的父子關係（GraphNodeStorage 的 children）廣度優先往下走，要畫的物品（IsShown，條件和 AddIfItem 一樣）加進 into。
        /// - 起點：GraphHandler.windowGraphNodeRoots（沒有父物品的視窗，開關都在），加上 WindowsHandler 的 visibleWindows：PixelWindow.Hide 不會關子視窗，
        ///   箱子 A 放在關著的箱子 B 裡、A 的視窗還開著時，從根往下會在 B 的儲存區被剪掉、走不到 A 的視窗；開著的內容視窗都經過 Show → TryAddWindow，從這裡補得到。
        ///   走過的記在 _dataVisited，不重複、不繞圈。
        /// - 視窗：handler 已經銷毀的（場景卸載、停靠層清掉後留在清單裡的）跳過；其他不剪（stealUI 的內容視窗被 Lock 了，裡面的元件卻搬到格子裡照樣顯示）。
        /// - 物品：GameItemElement 照 IsShown 決定要不要加；不管加不加都往它的 contentWindow、examineWindow 走。
        /// - 其他有畫面的儲存區（PixelElement）：handler 沒了或 activeInHierarchy 是 false 就整支跳過（剪掉）：物品的 handler 一定掛在儲存區的 inner 底下，
        ///   儲存區沒開，裡面的物品一定不在畫面上（超科技儲藏區沒選到的分頁就是這樣剪掉的）。沒有畫面的 GraphNodeStorage 照樣往下走。
        /// - **少配置**（每 0.25 秒都跑）：遊戲的 children 每次呼叫都 new 一個清單（最重的店一輪 1121 次）。最多的兩種直接走底層、走到的和 children 一樣：
        ///   物品（GameItem.children＝child（就是 contentWindow）＋examineWindow，兩個都是公開的屬性；遊戲裡沒有子類別覆寫它）、
        ///   遊戲的視窗（PixelWindow.children＝MachineryContainerUtils.Collect(childElement, 新清單)，改收進重用的 _windowStorage）。
        ///   儲存區（GameGridInventory 的 items、GameSlotInventory 的 stolenUI 都是 private，沒有不配置的公開屬性）與其他照舊叫 children，次數記在 s.ChildrenCalls。
        ///   這幾個成員 Rev13 與 Rev16 的寫法一樣（2026-12-04 對兩份反編譯核對）。
        /// - 遊戲改版拿掉了這裡用到的成員時，JIT 這個方法就會丟例外：不內聯，讓例外丟在呼叫端（VisibleItems 的 try）裡、退回舊的找法。
        /// 照理會漏的（沒掛在任何視窗底下的儲存區、別的 mod 自己的元件）不補。
        /// 用完清掉走過的集合與佇列（finally；中途出錯也是），不留遊戲物件的參照。
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void FindItemsByData(List<GameItemElement> into, DataFindStats s)
        {
            try
            {
                var roots = GraphHandler.windowGraphNodeRoots;
                if (roots != null)
                    foreach (var w in roots)
                    {
                        s.Roots++;
                        EnqueueData(w);
                    }
                var handler = WindowsHandler.current;
                if (handler != null && handler.visibleWindows != null)
                    foreach (var w in handler.visibleWindows)
                    {
                        s.Visible++;
                        EnqueueData(w);
                    }
                while (_dataQueue.Count > 0)
                {
                    var n = _dataQueue.Dequeue();
                    if (n is GraphNodeWindow)
                    {
                        if (n is PixelElement window && window.handler == null)
                        {
                            s.DeadWindows++;
                            continue;
                        }
                        s.Windows++;
                        if (n is PixelWindow pw)
                        {
                            // PixelWindow.children 是 MachineryContainerUtils.Collect(childElement, 新清單)：收進重用的清單
                            _windowStorage.Clear();
                            MachineryContainerUtils.Collect(pw.childElement, _windowStorage);
                            foreach (var c in _windowStorage) EnqueueData(c);
                            _windowStorage.Clear();
                            continue;
                        }
                    }
                    else if (n is GameItem item)
                    {
                        s.Items++;
                        if (item is GameItemElement el && IsShown(el)) into.Add(el);
                        // GameItem.children 是 child（＝contentWindow）＋examineWindow：直接走這兩個屬性，順序一樣
                        EnqueueData(item.contentWindow);
                        EnqueueData(item.examineWindow);
                        continue;
                    }
                    else if (n is PixelElement storage)
                    {
                        var h = storage.handler;
                        if (h == null || !h.gameObject.activeInHierarchy)
                        {
                            s.Pruned++;
                            continue;
                        }
                        s.Storages++;
                    }
                    else s.Storages++;
                    var children = n.children;
                    s.ChildrenCalls++;
                    if (children == null) continue;
                    foreach (var c in children) EnqueueData(c);
                }
            }
            finally
            {
                _dataVisited.Clear();
                _dataQueue.Clear();
                _windowStorage.Clear();
            }
        }

        static void EnqueueData(GraphNodeStorage node)
        {
            if (node != null && _dataVisited.Add(node)) _dataQueue.Enqueue(node);
        }

        /// <summary>前 FindCheck.ListMax 個物品的描述：identifier 與往上第一個 Canvas 的名稱。</summary>
        static List<string> Describe(List<GameItemElement> items)
        {
            var list = new List<string>();
            for (int i = 0; i < items.Count && i < FindCheck.ListMax; i++)
            {
                var el = items[i];
                var h = el.handler;
                var canvas = h != null ? h.GetComponentInParent<Canvas>(true) : null;
                list.Add(FindCheck.Describe(el.identifier, canvas != null ? canvas.name : null));
            }
            return list;
        }

        /// <summary>
        /// 這個物品現在該不該有標籤：節點還在、在畫面上（activeInHierarchy）、沒被銷毀、不是 F9 除錯面板的物品、
        /// 遊戲會給它提示框（HasTooltip；水龍頭這類關掉提示框的不畫）、沒在拖曳（單獨拖或多選的群組拖曳）。
        /// 每幀擺位置時也用它（Runner），所以要便宜。
        /// </summary>
        internal static bool IsShown(GameItemElement el)
        {
            if (el == null || el.IsDestroyed()) return false;
            var h = el.handler;
            if (h == null || !h.gameObject.activeInHierarchy) return false;
            if (el.isDebugMenu || !el.HasTooltip()) return false;
            var drag = ItemMouseDragHandler.current;
            if (drag != null && drag.IsDraggingItem && ReferenceEquals(drag.GetCurrentItem(), el)) return false;
            var multi = ItemMultiSelectHandler.current;
            if (multi != null && multi.IsGroupDraggingItem(el)) return false;
            return true;
        }

        /// <summary>
        /// 這個物品要畫的行；沒有要畫的回 null 或空的清單（水容器、電池、機器；取過名的物品的名稱；
        /// 開關全關時沒有行）。
        /// - 機器（有電池槽、沒壞）：名稱、原因、濾材、比例、液量、剩幾天、成品、今晚的電力收支、電（Rules.MachineLines；名稱照「顯示機器名稱」；
        ///   原因排在名稱後面、其他行前面，循環水養殖系統的濾材是 ⚠ 的理由時接在原因後面）。
        /// - 充能器：裡面每顆電池的電量一行（Rules.RechargerLines，跟著「顯示電池電量」），取過名的前面照「顯示箱子名稱」加名稱。
        /// - 其他物品：水容器、電池的行（機器電池槽裡的電池今晚那行寫機器的收支），取過名的前面再加名稱：有自己視窗的（contentWindow 不是 null：背包、箱子、倉庫、沒有電池槽的機器、
        ///   壞掉的機器）照「顯示箱子名稱」，其他（水桶、金屬錠…）照「顯示其他物品名稱」。只有名稱的（取了名的背包）標籤就只有那一行。
        /// 名稱只有玩家取過的（GeneralHelper.GetCustomName：CUSTOM_NAME_TAG 啟用的字串；藍色標籤印表機取的，料斗自動編的 #1 也算；
        /// 常駐的名稱不畫料斗的號碼，見 ReadName），
        /// 客人的物品也照樣顯示（遊戲的提示框看得到）。
        /// 上面的行之後，任何物品（含機器、箱子、櫃檯上客人的東西）再接耐久度、金屬錠純度、使用次數（ReadExtras）；
        /// 熱度移到資訊框最上面（名稱與原因行下面，Rules.WithExtras），違禁品等級接在熱度下面（1.12.0）。
        /// - 自製反應爐：今晚爆炸、完好度、存的電（Rules.ReactorLines，跟著「顯示反應爐」），取過名的前面照「顯示其他物品名稱」加名稱。
        /// - 模組：泛用模組與神經核心三項加成裡最高的那項（ModuleRules.Lines，跟著「顯示模組加成」的三選一），
        ///   「數值＋效果」時上面再接隨機效果一個一行（1.13.0 起只寫「顯示哪些模組效果」勾著的），取過名的前面照「顯示其他物品名稱」加名稱；資訊框貼在形狀最長的那一橫排（LabelRenderer）。
        /// - 節點：模組加成那一行（ModuleRules.NodeLines，跟著「顯示模組加成」），效果永遠不寫；名稱照「顯示其他物品名稱」。
        /// - 機器電池槽裡的電流轉換器：和那台機器電那行一樣的電費（Rules.SlotConverterLines，跟著「顯示電量」）。
        /// - 特殊模組（機器專用模組）：短名一行（ModuleRules.SpecialLines，跟著「顯示特殊模組名稱」）；
        ///   取過名的照樣寫短名，前面照「顯示其他物品名稱」加名稱。
        /// - 密碼解序器晶片（1.12.0）：是哪一種一行（ModuleRules.CryptoChipLine，跟著「顯示密碼解序器晶片種類」）；違禁品那行由 WithExtras 插在上面。
        ///   解序器資訊框裡的那行在機器那條（MachineRules 填 MachineInfo.DesequencerChip：解序中是會寫哪種門卡）。
        /// - 音樂卡帶：「已有」（只有客人賣的）、狀態、曲名（CassetteRules.Lines），取過名的前面照「顯示其他物品名稱」加名稱。
        /// - 心智重編程器：充能、冷卻還剩幾天（Rules.MindLines，跟著「顯示心智重編程器」），用得上時 ✓。
        /// - 自動屠宰機、化學製劑成型機：「成品 7」（跟「顯示輸出區的成品數」），自己的、今晚會跑、輸出區有東西時 ✓；
        ///   動物籠插槽裡的屠宰機的成品數寫在籠子的資訊框（耐久那行上面），籠子上的 ✓ 從全店快照的箱子表來（機器那一邊）。
        /// - 有熱量的物品：本來的行後面加熱量那行（FeedRules.CalorieLine，跟著「顯示熱量」；走魚那條路的不加），在 Read 裡、耐久這些前面。
        /// - 出門選背包視窗裡背包的選項（BackpackChoices）：選項是遊戲另外建的空物品，只畫真正背包取的名稱（照「顯示箱子名稱」），其他都不讀、沒有圖示。
        /// - 只佔一格的物品（1.13.0）：「顯示1×1物品的資訊」沒勾的那一類只畫玩家取的名稱，狀態圖示照舊（OneCellNameOnly）；預設全勾時照下面這些畫。
        /// - 印表機晶片、子彈、彈藥復裝機的彈頭、槍、槍械模組（1.11.0 第二段，FirearmReader、FirearmRules）：晶片的「已有」與短名、子彈代碼、
        ///   槍的狀態、消音器、大小與六項、槍械模組的加減，各自跟槍械頁的開關。3D 印表機上插著的晶片在機器那條（MachineRules 填 MachineInfo.ChipName）。
        /// status：狀態圖示（ctx.Icons 時才算，不然是什麼都沒有）：機器照 MachineLogic.Status，水罐看濾材，
        /// 箱子（有自己視窗、不是機器、不是水容器）照裡面的機器換算（BoxStatus），反應爐今晚會爆炸時 ⚠，其他物品沒有。
        /// 行全被關掉時照樣算（圖示和資訊框的開關各自獨立）。
        /// </summary>
        internal static List<Line> Read(GameItem item, ReadContext ctx, out ItemStatus status)
        {
            // 出門選背包視窗裡背包的選項：只畫真正背包取的名稱，不讀選項物品（遊戲另外建的空物品）的其他東西，也沒有圖示
            if (BackpackChoices.TryGet(item, out var backpack))
            {
                status = default;
                // 和 ReadBody 一開頭一樣重設這一個物品的箱子台數與礦物質（除錯 log 讀它們），不帶到前一個物品的值
                ctx.BoxMachines = ctx.BoxAnimals = 0;
                ctx.Mineral = default;
                return Rules.ShowsName(NameKind.Container, ctx.D) && GeneralHelper.HasCustomName(backpack)
                    ? Rules.WithName(GeneralHelper.GetCustomName(backpack), true, null) : null;
            }
            // 「顯示1×1物品的資訊」：預設全勾時只比這一個遮罩就過去（每 0.25 秒對畫面上每個物品都會走到）；
            // 有取消勾的才看格數、只佔一格的才分類。沒勾的那一類不組資訊框（不先組好再丟），只剩名稱與狀態圖示（OneCellNameOnly）
            if (ctx.D.OneCellShown != OneCellRules.AllShown && OneCellHidden(item, ctx.D.OneCellShown))
                return OneCellNameOnly(item, ctx, out status);
            var body = ReadBody(item, ctx, out status, out var cage);
            // 熱量（1.8.0 第 ② 段）：有 CALORIE_VALUE_TAG 的都畫（不看物品種類 FOOD：飼料粒、工業魚飼料、夢帽菇、魚類邊角料也畫），
            // 接在那個物品本來的資訊後面（螢光莓的品質、取過的名稱這些），耐久這些（ReadExtras）前面；熱度照決定 490 在最上面。讀當下的 tag（收成的特性、分包的飼料會變）。
            // 走魚那條路的（魚、魚卵、魚苗：FishReader.SpeciesOf 認得的）不加。先看開關與 tag，大部分的物品到這裡就跳過
            if (ctx.D.Calories && item.IsTag(CalorieTag) && FishReader.SpeciesOf(item) == null)
            {
                body ??= new List<Line>(1);
                body.Add(FeedRules.CalorieLine(TagInt(item, CalorieTag), FeedReader.UnitText()));
            }
            return Rules.WithExtras(body, ctx.S, ReadExtras(item, ctx, cage), ctx.D);
        }

        /// <summary>食物的熱量（FoodItemHelper.CALORIE_VALUE_TAG，int、kcal；遊戲提示框有這個 tag 就寫熱量那行）。</summary>
        const string CalorieTag = "CALORIE_VALUE_TAG";

        /// <summary>遊戲的物品種類（GameItem.IsGameItemType；itemTypes 是清單，線性找）：藥品、食物（「顯示1×1物品的資訊」的分類）。</summary>
        const string MedicalItemType = "MEDICAL", FoodItemType = "FOOD";

        /// <summary>
        /// 這個物品是只佔一格、而且那一類沒勾：形狀是 modifiedShape（已經照旋轉、翻轉換過；屬性，不配置），null 時當作不是；
        /// 寬高都是 1 才分類（OneCellKindOf）。只在「顯示1×1物品的資訊」有取消勾時叫（Read 先比遮罩）。
        /// </summary>
        static bool OneCellHidden(GameItem item, int shown)
        {
            var shape = item.modifiedShape;
            if (shape == null || !OneCellRules.IsOneCell(shape.globalWidth, shape.globalHeight)) return false;
            return !OneCellRules.Shows(shown, OneCellKindOf(item));
        }

        /// <summary>
        /// 1×1 的物品是哪一類（先後在 OneCellRules.Classify，不碰 Unity、離線測試）：這裡只讀事實。七個都讀（IsTag、物品種類、FishReader.SpeciesOf 的查表，
        /// 都不配置）：只有玩家取消勾了某一類、而且物品只佔一格時才走到，讀滿也便宜；判斷的先後才能整個放在不碰 Unity 的那一半。
        /// 條件和各自那種物品的分支一樣：彈藥是子彈、彈頭、彈殼（FirearmReader），液體容器和 ReadWater 一樣（液體容器、不是酒瓶），
        /// 藥品是有藥品純度的 tag 或種類是 MEDICAL，食物是有熱量的 tag 或種類是 FOOD（小顆的夢帽菇除外：OneCellRules.IsFood）。
        /// </summary>
        internal static OneCellKind OneCellKindOf(GameItem item) => OneCellRules.Classify(new OneCellFacts
        {
            Ammo = FirearmReader.IsAmmo(item) || FirearmReader.IsProjectile(item) || FirearmReader.IsCasing(item),
            GunMod = FirearmReader.IsGunMod(item),
            Chip = FirearmReader.IsChip(item),
            Roe = FishReader.SpeciesOf(item) != null,
            Liquid = item.IsTag(LiquidTag) && !item.IsTag(WineTag),
            Drug = item.IsTag(DrugPurityTag) || item.IsGameItemType(MedicalItemType),
            Food = OneCellRules.IsFood(item.identifier, item.IsGameItemType(FoodItemType), item.IsTag(CalorieTag)),
        });

        /// <summary>
        /// 那一類沒勾的 1×1 物品：整個資訊框都不畫（違禁品等級、贓物熱度、使用次數這些任何物品都有的行也不寫），只剩玩家取的名稱
        /// （照名稱的三個開關，和 ReadBody 最後接名稱的寫法一樣；只有名稱的標籤就只有那一行）。
        /// 狀態圖示照舊、和勾著時一樣（魚卵可能有）：照常駐那條路的 ReadStatus 算（Claude 定的：和 ReadBody 同一套判斷，不組任何一行；
        /// 1×1 的物品沒有機器、箱子），狀態圖示這一輪不畫（ctx.Icons 關著）時是空的，和 ReadBody 一樣。
        /// </summary>
        static List<Line> OneCellNameOnly(GameItem item, ReadContext ctx, out ItemStatus status)
        {
            ctx.BoxMachines = ctx.BoxAnimals = 0;
            ctx.Mineral = default;
            status = ctx.Icons ? ReadStatus(item, ctx) : default;
            if (!Rules.ShowsName(NameKindOf(item), ctx.D) || !GeneralHelper.HasCustomName(item)) return null;
            return Rules.WithName(GeneralHelper.GetCustomName(item), true, null);
        }

        /// <summary>
        /// 本來的那幾種（機器、水容器、電池、箱子的名稱）的行；不是這幾種回 null。說明見 Read。
        /// cage＝動物籠這一輪讀到的耐久（原因行、狀態圖示、ReadExtras 的耐久那行共用，一輪只讀一次）；不是籠子、或三個都用不到時是 null。
        /// </summary>
        static List<Line> ReadBody(GameItem item, ReadContext ctx, out ItemStatus status, out CageFacts? cage)
        {
            status = default;
            cage = null;
            ctx.BoxMachines = ctx.BoxAnimals = 0;
            ctx.Mineral = default;
            // 名稱的分類和常駐的名稱（ReadName）共用：哪種物品看哪個名稱開關，兩條路一定一樣
            var kind = NameKindOf(item);
            if (kind == NameKind.Machine)
            {
                var m = MachineRules.Read(item, ctx);
                if (m != null)
                {
                    status = MachineStatus(m, ctx);
                    ctx.Mineral = m.Mineral; // 除錯 log 的礦物質（Runner）
                    return Rules.MachineLines(ctx.S, m, ctx.D);
                }
            }
            List<Line> body = null;
            var w = ReadWater(item);
            if (w != null)
            {
                // 掃描器頁「要求有水質掃描器」勾著又沒有掃描器時不寫純度那行
                HidePurity(w, ctx);
                // 水罐：比例、液量上面加濾材那行（有裝看「顯示耐久度」、沒裝看「顯示「沒濾材」」，
                // 客人的、沒裝的照樣寫），自己的水罐裝了濾材、耐久 0 才畫警告圖示（不看這兩個開關）。
                // 「顯示耐久度」關、「顯示「沒濾材」」開時也要讀濾材，才知道是不是沒裝
                var filters = ctx.D.Durability || ctx.D.NoFilter || ctx.Icons ? PitcherFilters(item) : null;
                body = Rules.WaterLines(ctx.S, w, ctx.D, filters);
                if (ctx.Icons && filters != null) status = MachineLogic.PitcherStatus(GeneralHelper.IsItemOwned(item), filters);
            }
            else if (item.IsTag(PowerSourceTag))
            {
                int max = item.GetTagReadonly(MaxEnergyTag).GetInt();
                // 容量 0 的（電流轉換器、超科技電池）遊戲的提示框也不顯示電量，不畫電量；機器電池槽裡的電流轉換器另外寫電費（下面）
                if (max > 0)
                {
                    int energy = item.GetTagReadonly(EnergyTag).GetInt();
                    // 機器電池槽裡的電池（機器視窗打開時）：今晚那行寫那台機器的收支，和機器標籤同一個數字
                    var machine = SlotMachine(item);
                    var m = machine != null ? MachineRules.Read(machine, ctx) : null;
                    // 電量照「電量單位」寫 kJ 或 %（1.14.0）：兩條路都傳這顆的容量
                    if (m != null && m.Power == PowerKind.Battery) body = Rules.SlotBatteryLines(energy, ctx.D, m, max);
                    else
                    {
                        // 今晚會充多少：開關關掉時不算全店的充電表。放在充能器裡的、單獨的電池照這裡（Batteries 段的開關）
                        int tonight = ctx.D.BatteryTonightCharge ? Rules.TonightGain(energy, max, ctx.ChargeOf(item).Total) : 0;
                        body = Rules.BatteryLines(energy, ctx.D, tonight, max);
                    }
                }
                else if (ctx.D.MachinePower && CurrentConverterHelper.IsCurrentConverter(item))
                {
                    // 機器電池槽裡的電流轉換器：寫和那台機器電那行一模一樣的字（Rules.SlotConverterLines → AddPower，同一個 PowerCost），
                    // 跟著「顯示電量」（關著時 MachineRules 也不組錢的字，連那台機器都不用讀）。範圍和槽裡的電池一樣（SlotMachine：電池槽、
                    // 有電池槽、沒壞的機器）：販賣機、售水機本身不畫資訊框，它們的電費只有這裡看得到；壞機器、販賣機庫存格裡的不畫。
                    // 機器那行不寫的（轉換器關著、服務今晚不啟用、停電、沒有能寫的價錢）這裡也不寫。超科技電池照舊不畫
                    var machine = SlotMachine(item);
                    var m = machine != null ? MachineRules.Read(machine, ctx) : null;
                    if (m != null) body = Rules.SlotConverterLines(ctx.D, m);
                }
            }
            else if (item.IsID(RechargerId))
            {
                // 充能器：每顆電池一行，跟著「顯示電池電量」；關著的充能器也從物品本身讀（不靠節點）
                if (ctx.D.BatteryCharge) body = Rules.RechargerLines(RechargerEnergies(item), ctx.D, _rechargerCapacity);
            }
            else if (ReactorHelper.IsReactor(item))
            {
                // 自製反應爐：沒有電池槽、沒有視窗，算其他物品（名稱照「顯示其他物品名稱」）。「顯示反應爐」關著時三行與 ⚠ 都沒有
                if (ctx.Reactor) body = Rules.ReactorLines(ctx.S, ReadReactor(item));
                status = ReactorStatus(item, ctx);
            }
            else if (IsBonusModule(item))
            {
                // 模組：泛用模組與神經核心最高的那項加成（目前值），跟著「顯示模組加成」。沒有視窗，算其他物品（名稱照「顯示其他物品名稱」）。
                // 資訊框擺在形狀最長的那一橫排，LabelRenderer 看那一行的種類（LineKind.ModuleBonus、ModuleEffect）自己找形狀。
                // 「數值＋效果」時加成上面再接隨機效果。效果的 id 兩種都讀（1.12.0）：自學習演算法還沒長出數值時寫會長的那項 +0
                // （選「數值」也畫），要看效果是不是自學習；效果那一行只有「數值＋效果」才組
                if (ctx.D.ModuleBonus != ModuleBonusMode.Off)
                {
                    string id1 = EffectId(item, ModuleEffect1Tag), id2 = EffectId(item, ModuleEffect2Tag);
                    Line? effect1 = null, effect2 = null;
                    if (ctx.D.ModuleBonus == ModuleBonusMode.ValuesAndEffects)
                    {
                        // 「顯示哪些模組效果」：沒勾的效果不組那一行（認不得的 id 照舊寫）；全部不勾時畫出來和選「數值」一樣
                        int shown = ctx.D.ModuleEffectsShown;
                        // 「模組的字」選縮寫：效果那行組縮寫、淡藍
                        bool abbr = ctx.D.ModuleText == ModuleTextMode.Abbreviated;
                        if (ModuleRules.EffectShown(id1, shown)) effect1 = ReadEffect(id1, ctx.S, abbr);
                        if (ModuleRules.EffectShown(id2, shown)) effect2 = ReadEffect(id2, ctx.S, abbr);
                    }
                    body = ModuleRules.Lines(ctx.S, ctx.D, TagInt(item, ModulePerformanceTag), TagInt(item, ModuleEfficiencyTag), TagInt(item, ModuleQualityTag),
                        effect1, effect2, LearningGrowth(item, id1, id2));
                }
            }
            else if (IsNode(item))
            {
                // 節點：模組那支的加成那行（取最大的那項，全部負的寫最不負的那項，0 不算；三項都 0 不畫：箱子、背包裡的節點一定是 0），
                // 跟著「顯示模組加成」，選「數值」「數值＋效果」都一樣只寫數值。效果永遠不讀（不然認不得的「輔助節點」會用遊戲的名稱寫出來）。
                // 資訊框擺在形狀最寬的那一塊（LineKind.ModuleBonus）。沒有視窗，名稱照「顯示其他物品名稱」（分類不變）
                if (ctx.D.ModuleBonus != ModuleBonusMode.Off)
                    body = ModuleRules.NodeLines(ctx.S, ctx.D, TagInt(item, ModulePerformanceTag), TagInt(item, ModuleEfficiencyTag), TagInt(item, ModuleQualityTag));
            }
            else if (ctx.D.SpecialModuleNames && IsSpecialModule(item))
            {
                // 特殊模組：名稱一行（認得的寫短名、精準提取模組掃過資料碟後「短名 (特性)」、認不得的照遊戲的全名 GetDisplayName），
                // 淡藍、資訊框內容的字級、照「長名稱換行」換行，不寫加成、不寫效果。玩家取過名的照樣寫：取過的名稱照下面的名稱行接在前面。
                // 設定關掉時連判斷都不做（和 1.6.1 一樣走到下面其他種類）。沒有視窗，算其他物品；客人的也畫（遊戲提示框看得到）
                body = ModuleRules.SpecialLines(ctx.D, SpecialModuleName(item, ctx.S));
            }
            else if (ctx.D.DesequencerChipType && CryptoChipIndex(item) is int crypto && crypto >= 0)
            {
                // 密碼解序器晶片（1.12.0）：是哪一種一行（白字；散放、箱子裡、打開解序器時晶片格裡的都畫，客人的也畫）。
                // 晶片本身是違禁品，違禁品那行照 Rules.WithExtras 插在它上面。設定關掉時連判斷都不做（和特殊模組一樣走到下面其他種類）。
                // 沒有視窗，名稱照「顯示其他物品名稱」
                body = OneLine(ModuleRules.CryptoChipLine(ctx.S, crypto));
            }
            else if (item.IsTag(DnaDiskTag))
            {
                // DNA 資料碟：特性名稱（第一行）、使用次數（第二行）。空白碟、登記裡找不到的特性不畫（取了名的照舊畫名稱）
                if (ctx.D.DnaTrait || ctx.D.UseCount) body = ReadDnaDisk(item, ctx);
            }
            else if (item.IsTag(BerryTag))
            {
                // 螢光莓：品質一行，三選一照設定
                if (ctx.D.BerryQuality != BerryQualityMode.Off) body = OneLine(Rules.BerryLine(ctx.S, TagInt(item, BerryConditionTag), TagInt(item, BerryVariantTag), ctx.D.BerryQuality));
            }
            else if (item.IsTag(WineTag))
            {
                // 酒瓶：釀好寫預估價值、發酵中寫剩幾天（選「價值和等級」時上面多一行等級）。液體容器的路（ReadWater）照遊戲不收酒瓶。
                // 還沒開始發酵的跟著「顯示釀酒前的狀態」寫缺什麼或分數；它不顯示時連狀態都不讀，照舊走下面（WineLines 對狀態 0 不畫）。
                // 兩個設定各管各的：發酵中、釀好的只看「顯示酒的價值和等級」（不顯示時連狀態都不讀）
                if (ctx.D.WinePrep != WinePrepMode.Off && TagInt(item, WineStateTag) == Rules.WineNotStarted) body = ReadWinePrep(item, ctx);
                else if (ctx.D.WineValue != WineValueMode.Off) body = Rules.WineLines(ctx.S, ReadWine(item, Rules.WineShowsGrade(ctx.D.WineValue)), ctx.D.WineValue);
            }
            else if (SmallContainers.IsCounted(item.identifier))
            {
                // 藥瓶與種子包：還剩幾個「5/9」，客人的也畫。有自己的視窗，名稱照「顯示箱子名稱」
                if (ctx.D.ItemsLeft && ItemsLeft(item, out int left, out int capacity)) body = OneLine(Rules.ItemsLeftLine(left, capacity));
            }
            else if (item.IsTag(RuinedRules.MachineTag))
            {
                // 報廢機器：哪一處還沒打開（淡藍）、上鎖的刷卡器要哪張卡（淡藍）、還有幾個零件沒拆（零件那行在最下面），
                // 跟著「顯示報廢機器狀態」（不跟「顯示還剩幾個」），關著時不讀；客人賣的、放在拆解機裡的也畫。
                // 沒有電池槽、有自己的視窗：名稱照「顯示箱子名稱」，分類不變；決定 608 起不畫任何狀態圖示（下面 WithBox 跳過 IsRuinedMachine）
                if (ctx.D.RuinedStatus) body = ReadRuined(item, ctx.S);
            }
            else if (MachineLogic.IsCompactedId(item.identifier) && item.IsTag(MachineLogic.CompactedTag))
            {
                // 壓塊：裡面有幾件「12/20」，跟著「顯示還剩幾個」；客人的也畫。沒有視窗，名稱照「顯示其他物品名稱」
                if (ctx.D.ItemsLeft) body = OneLine(Rules.CompactedLine(TagInt(item, MachineLogic.CompactedCountTag)));
            }
            else if (CompactorRules.IsToolId(item.identifier) && item.IsTag(CompactorRules.ToolTag))
            {
                // 三種壓塊機：裡面每種壓塊一行「廢金屬 25/40」、空的灰字「空」，跟著「顯示還剩幾個」；客人賣的也畫。
                // 沒有電池槽、有自己的視窗：mod 當箱子（名稱照「顯示箱子名稱」、箱子上的圖示照舊，下面 WithBox），分類不變。繞線器的模式不寫
                if (ctx.D.ItemsLeft) body = ReadCompactor(item, ctx.S);
            }
            // 1.11.0 第二段：印表機晶片、子彈、彈藥復裝機的彈頭、槍、槍械模組。開關關著時連判斷都不做（和特殊模組一樣走到下面其他種類）。
            // 都沒有視窗（槍可以改裝，有自己的視窗：名稱照「顯示箱子名稱」，分類不變），取過名的前面照名稱的開關加名稱；客人的也畫
            else if ((ctx.D.ChipNames || ctx.D.ChipHave != ChipHaveMode.Off) && FirearmReader.IsChip(item))
            {
                // 印表機晶片：由上往下「已有」（灰字，只有不是自己的，跟著三選一）、短名（淡藍，跟著「顯示3D印表機晶片名稱」）
                body = FirearmReader.ChipLines(item, ctx);
            }
            else if (ctx.D.AmmoCodes && FirearmReader.IsAmmo(item))
            {
                // 子彈：口徑與種類的代碼一行（淡藍）
                body = OneLine(FirearmReader.AmmoLine(item));
            }
            else if (ctx.D.AmmoCodes && FirearmReader.IsProjectile(item))
            {
                // 彈藥復裝機的彈頭：會做成的子彈的代碼一行，在「剩餘 N」（任何物品都有的使用次數，下面 ReadExtras）上面
                body = OneLine(FirearmReader.ProjectileLine(item));
            }
            else if (ctx.D.AmmoCodes && FirearmReader.IsCasing(item))
            {
                // 彈藥復裝機的彈殼箱、用過的彈殼：不帶種類的口徑一行（.22、10mm、12G、25mm），也在「剩餘 N」上面
                body = OneLine(FirearmReader.CasingLine(item));
            }
            else if ((ctx.D.GunStats || ctx.D.GunCondition || ctx.D.GunSuppressor || ctx.D.GunSize || ctx.D.GunCaliber) && FirearmReader.IsGun(item))
            {
                // 槍：狀態、消音器、口徑與大小（兩個都開時同一行兩欄），然後六項兩項一行（LabelRenderer 對齊第二欄）
                body = FirearmRules.GunLines(ctx.S, ctx.D, FirearmReader.ReadGun(item, ctx.D));
            }
            else if (ctx.D.GunModEffects != GunModEffectsMode.Off && FirearmReader.IsGunMod(item))
            {
                // 槍械模組：全部＝加的一行、減的一行，只寫最好的＝提高最多的一項一行（槍的前綴＋正負號，跟著「前綴長短」）；
                // 裝在槍上（改裝視窗裡）的也畫
                body = FirearmReader.ModLines(item, ctx.S, ctx.D.GunModEffects);
            }
            else if (CassetteReader.TryRead(item, out int cassetteTrack, out var cassetteCondition))
            {
                // 音樂卡帶（1.8.0 第 ② 段）：由上往下「已有」（灰字，跟著三選一）、狀態、曲名（跟著「顯示音樂卡帶的曲名」）。
                // 「已有」只畫在客人賣的卡帶上（CassetteRules.AsksHaveOne；自己的一律不寫），比全店自己的卡帶（全店快照，ReadContext.HaveCassette）。
                // 認不得的卡帶不走這裡（不猜）。沒有視窗，名稱照「顯示其他物品名稱」（只畫玩家取的名稱）
                var haveMode = ctx.D.CassetteHave;
                if (ctx.D.CassetteTracks || haveMode != CassetteHaveMode.Off)
                {
                    // 三選一是不顯示時不問擁有權（先看設定）；自己的不問店裡，連快照都不用建
                    bool have = haveMode != CassetteHaveMode.Off && CassetteRules.AsksHaveOne(GeneralHelper.IsItemOwned(item), haveMode)
                        && ctx.HaveCassette(cassetteTrack, cassetteCondition, haveMode);
                    body = CassetteRules.Lines(ctx.S, ctx.D, ctx.D.CassetteTracks ? CassetteReader.TrackName(cassetteTrack) : null, cassetteCondition, have);
                }
            }
            else if (FishReader.SpeciesOf(item) is FishSpecies species)
            {
                // 魚、魚卵、魚苗（1.6.0 第 ② 段）：性別＋年齡體重、狀態＋HP，跟著動物頁的四個開關；⚠ ✓ 照狀態圖示的設定（非機器的圖示路線）。
                // 沒有視窗，名稱照「顯示其他物品名稱」；偷來的魚照舊接熱度這些行（ReadExtras）
                body = ReadFish(item, species, ctx, out status);
            }
            else if (item.IsTag(FeedReader.DispenserTag))
            {
                // 牲畜飼料分配器（1.6.0 第 ④ 段）：那一群今晚吃不到的原因、它自己吃得到的熱量與那一群還撐幾晚、鼠肉，跟著「顯示飼料」。
                // 有自己的視窗，名稱照「顯示箱子名稱」；不畫 ⚠，箱子上的圖示照舊（下面 WithBox；裡面等著混合的魚、老鼠不算）
                if (ctx.D.Feed != FeedMode.Off) body = FeedReader.DispenserLines(item, ctx);
            }
            else if (RatReader.IsRat(item))
            {
                // 老鼠（1.6.0 第 ③ 段）：性別＋年齡體重、狀態＋HP（動物頁四個開關）、基因或絕育（老鼠頁）；
                // ⚠ 照狀態圖示的設定（非機器的圖示路線）。沒有視窗，名稱照「顯示其他物品名稱」
                body = ReadRat(item, ctx, out status);
            }
            else
            {
                // 非機器的狀態圖示（1.6.0：一次性渦輪增壓器，第 ③ 段的動物籠、捕鼠夾；魚、老鼠在上面那兩條）
                var other = OtherKindOf(item);
                if (other == OtherKind.Cage)
                {
                    // 動物籠：耐久一輪只讀一次，狀態圖示、原因行、ReadExtras 的耐久那行共用。耐久低時最上面（名稱後面）一行原因「耐久低」，
                    // 跟著「顯示耐久度」；耐久那行本身在 ReadExtras（和任何物品的耐久度那行一樣）
                    if (ctx.Icons || ctx.D.Durability) cage = RatReader.Cage(item);
                    if (ctx.Icons) status = MachineLogic.OtherStatus(other, RatReader.Facts(cage.Value));
                    if (ctx.D.Durability) body = OneLine(RatRules.CageReason(ctx.S, cage.Value, ctx.D));
                    // 飼料（1.6.0 第 ④ 段）：今晚吃不到的原因、熱量那行、鼠肉，接在「耐久低」後面（耐久那行在 ReadExtras，排在它們後面）
                    if (ctx.D.Feed != FeedMode.Off) body = FeedReader.CageLines(body, item, ctx);
                    // 插槽裡的自動屠宰機的成品數：飼料、鼠肉後面、耐久那行（ReadExtras，接在最後）上面，跟「顯示輸出區的成品數」，0 個不寫；
                    // 是誰的都寫。籠子上的 ✓ 不在這裡：屠宰機在全店快照裡算到籠子這個箱子的機器那一邊（下面 WithBox → BoxStatus，跟「在箱子上顯示機器圖示」）
                    if (ctx.D.MachineOutput)
                    {
                        var butcher = MachineRules.HostedButcher(item, MachineLogic.CageButcherStorage);
                        if (butcher != null) body = Rules.WithOutput(body, ctx.S, MachineRules.OwnOutput(butcher), ctx.D);
                    }
                }
                else if (other == OtherKind.MindReprogrammer)
                {
                    // 心智重編程器（1.8.0 第 ② 段）：冷卻還剩幾天、「充能 3」（Rules.MindLines；是 mod 的前綴寫法），用得上時 ✓（非機器的圖示路線）。
                    // 「顯示心智重編程器」關著時行與 ✓ 都沒有（ctx.MindReprogrammer，照「顯示反應爐」）。沒有視窗，名稱照「顯示其他物品名稱」；客人的行照寫
                    if (ctx.MindReprogrammer) body = Rules.MindLines(ctx.S, MindReader.Charge(item), MindReader.Cooldown(item));
                    status = OtherStatus(item, other, ctx);
                }
                else if (MachineLogic.IsOutputMachine(other))
                {
                    // 自動屠宰機、化學製劑成型機：「成品 7」一行（跟「顯示輸出區的成品數」，0 個不寫；不管今晚會不會跑、是誰的都寫，和機器一樣），
                    // 自己的、今晚會跑、輸出區有東西時 ✓（跟「顯示完成圖示」，照 OtherStatus 的條件；不畫 ⚠、💤、不寫原因）。有自己的視窗，名稱照「顯示箱子名稱」、
                    // 分類不變；自己的 ✓ 不照箱子的兩個下拉換算（下面 WithBox）。輸出區一輪只讀一次：圖示讀過（今晚會跑）就拿那個數字寫字
                    int count = -1;
                    if (ctx.Icons && (ctx.IconSet == null || ctx.IconSet.Done))
                    {
                        var f = Facts(item, other, ctx);
                        status = MachineLogic.OtherStatus(other, f);
                        if (f.RunsTonight) count = f.OutputCount;
                    }
                    if (ctx.D.MachineOutput) body = Rules.WithOutput(null, ctx.S, count >= 0 ? count : MachineRules.OwnOutput(item), ctx.D);
                }
                else if (other != OtherKind.None) status = OtherStatus(item, other, ctx);
            }
            // 箱子上的圖示：和「顯示箱子名稱」同一類（有自己視窗、不是機器）。水罐也有自己的視窗（濾材格），照上面看濾材、不當箱子。
            // 動物籠、捕鼠夾有自己的圖示（耐久低的 ⚠、抓到老鼠的 ✓）：算箱子上動物那一邊，換算好再和箱子上的圖示照決定 154 合併（WithBox）
            // 報廢機器不畫任何狀態圖示：裡面是拆的零件與戰利品，不是收東西的箱子；全店快照也不把裡面的東西記到任何箱子
            if (w == null && kind == NameKind.Container && !IsRuinedMachine(item)) status = WithBox(item, status, ctx);
            // 名稱：有自己視窗的照「顯示箱子名稱」，其他物品照「顯示其他物品名稱」。
            // 開關關掉或沒取名時直接回 body，不另外配置清單（大部分的物品；每 0.25 秒對畫面上每個物品叫一次）
            if (!Rules.ShowsName(kind, ctx.D) || !GeneralHelper.HasCustomName(item)) return body;
            return Rules.WithName(GeneralHelper.GetCustomName(item), true, body);
        }

        /// <summary>
        /// 畫機器標籤的條件：有電池槽的機器（MACHINE_RECHARGABLE_TAG，MachineHelper.SetupBatterySlot 設的）、沒壞、
        /// 電池槽拿得到（MachineRules.Read 也只在拿不到電池槽時回 null）。
        /// </summary>
        internal static bool IsMachine(GameItem item) =>
            item.IsTag(RechargeableTag) && !item.IsTag(BrokenTag) && MachineHelper.GetBatterySlot(item) != null;

        /// <summary>
        /// 報廢機器（RUINED_MACHINE_V2_TAG，RuinedRules.MachineTag）：有自己的視窗、mod 照樣當箱子（名稱照「顯示箱子名稱」），
        /// 但不畫任何狀態圖示（箱子的機器、動物兩邊都不算：ReadBody、ReadStatus 不叫 WithBox／BoxStatus），全店快照也不把直接放在裡面的東西
        /// 記到任何箱子（StoreScan.BuildBoxParts 三段都擋，不往外算一層）。裡面的物品自己的圖示照舊畫。IsTag 不配置。
        /// </summary>
        internal static bool IsRuinedMachine(GameItem item) => item.IsTag(RuinedRules.MachineTag);

        /// <summary>
        /// 只讀狀態圖示（Always、沒按鍵的常駐那條路）：機器（和畫機器資訊框同一個條件 IsMachine）照 MachineRules.Read 判斷
        /// （ctx.D 是全關的一份、ctx.Icons 開著：只讀圖示要的事實，不讀水、進度、收支），水罐看濾材（MachineLogic.PitcherStatus），
        /// 箱子照裡面的機器換算（BoxStatus），自製反應爐今晚會爆炸時 ⚠（ReactorStatus），其他物品沒有。不讀名稱、熱度這些，也不組任何一行。
        /// 哪些算箱子和 ReadBody 一樣：有自己視窗、不是機器、不是水容器（液體容器而且不是酒瓶，ReadWater 的條件）。
        /// </summary>
        internal static ItemStatus ReadStatus(GameItem item, ReadContext ctx)
        {
            ctx.BoxMachines = ctx.BoxAnimals = 0;
            ctx.Mineral = default;
            if (IsMachine(item))
            {
                var m = MachineRules.Read(item, ctx);
                return m != null ? MachineStatus(m, ctx) : default;
            }
            if (item.IsTag(LiquidTag) && !item.IsTag(WineTag))
            {
                // 不是自己的水罐不畫，也不用找濾材（GetFilterItem 每次建一個清單）
                bool owned = GeneralHelper.IsItemOwned(item);
                return MachineLogic.PitcherStatus(owned, owned ? PitcherFilters(item) : null);
            }
            // 非機器的狀態圖示（1.6.0：一次性渦輪增壓器，魚，第 ② 段；老鼠、動物籠、捕鼠夾，第 ③ 段）：和完整資訊那條路同一個判斷（OtherStatus）。
            // 動物籠、捕鼠夾有自己的視窗：自己的圖示算箱子上動物那一邊、和箱子上的圖示合併（WithBox），和完整資訊那條路一樣
            var other = OtherKindOf(item);
            if (other != OtherKind.None)
            {
                var own = OtherStatus(item, other, ctx);
                return item.contentWindow != null ? WithBox(item, own, ctx) : own;
            }
            // 報廢機器不畫任何狀態圖示（和完整資訊那條路一樣）
            if (item.contentWindow != null) return IsRuinedMachine(item) ? default : BoxStatus(item, ctx);
            // 自製反應爐：今晚會爆炸時 ⚠（和水罐一樣走非機器的路；沒有視窗，不會被當成箱子）
            return ReactorHelper.IsReactor(item) ? ReactorStatus(item, ctx) : default;
        }

        /// <summary>
        /// 非機器的物品的狀態圖示（1.6.0 的非機器路線；判斷在 MachineLogic.OtherStatus，不碰 Unity）：這裡只讀判斷要的事實（OtherFacts）。
        /// 狀態圖示整個關著（ctx.Icons）時不讀。完整資訊（ReadBody）、常駐的圖示（ReadStatus）走這裡；全店快照算箱子時（StoreScan.Build）
        /// 用同一個 Facts 的讀法（Facts）。心智重編程器（1.8.0）在「顯示心智重編程器」關著時（ctx.MindReprogrammer）不讀：✓ 跟著那個開關，
        /// 畫的時候 IconSettings.Visible 照樣會拿掉，這裡省得白叫遊戲的 CanApply。
        /// 一次性渦輪增壓器在「顯示渦輪增壓器就緒圖示」選「高級與超科技」時（IconSettings.DisposableTurbo 是 false）沒有圖示：
        /// 它唯一的圖示就是就緒的 ✓，不讀。箱子上的 ✓ 另外在 IconSettings.BoxStatus 扣掉（全店快照存原始的台數）。
        /// </summary>
        static ItemStatus OtherStatus(GameItem item, OtherKind kind, ReadContext ctx)
        {
            if (!ctx.Icons || kind == OtherKind.MindReprogrammer && !ctx.MindReprogrammer) return default;
            if (kind == OtherKind.DisposableTurbo && ctx.IconSet != null && !ctx.IconSet.DisposableTurbo) return default;
            // 自動屠宰機、化學製劑成型機：唯一的圖示是 ✓，跟「顯示完成圖示」：關著時不讀輸出區（常駐那條路每 0.25 秒都會走到）
            if (MachineLogic.IsOutputMachine(kind) && ctx.IconSet != null && !ctx.IconSet.Done) return default;
            return MachineLogic.OtherStatus(kind, Facts(item, kind, ctx));
        }

        /// <summary>
        /// 非機器的物品判斷狀態圖示要的事實（OtherStatus、StoreScan.Build 共用）：擁有權；魚另外讀它自己與那缸的事實、
        /// 照 FishRules.Icons 算好 ⚠ ✓（FishReader.Facts；缸的事實用 ctx 這一輪的快取）。全店快照算箱子時魚不走這裡
        /// （箱子只算今晚會死的魚，FishReader.BoxStatus）。
        /// </summary>
        internal static OtherFacts Facts(GameItem item, OtherKind kind, ReadContext ctx)
        {
            switch (kind)
            {
                case OtherKind.Fish:
                    var species = FishReader.SpeciesOf(item);
                    if (species != null) return FishReader.Facts(FishReader.Read(item, species, ctx, true, false, out var tank), tank);
                    break;
                // 老鼠：⚠ 照 RatRules.Icons；全店快照的箱子也用這個（箱子裡老鼠的 ⚠ 全部算；
                // 飼料分配器裡的不畫、分配器也不算）。只要圖示：只讀 ⚠ 用得到的 tag（RatReader.Read 的 lines 是 null）
                case OtherKind.Rat: return RatReader.Facts(RatReader.Read(item, ctx, null, true, out _), ctx);
                // 動物籠：自己的、耐久 < 20
                case OtherKind.Cage: return RatReader.Facts(RatReader.Cage(item));
                // 捕鼠夾：格槽裡是老鼠
                case OtherKind.MouseTrap: return new OtherFacts { Owned = GeneralHelper.IsItemOwned(item), TrapCaught = RatReader.TrapCaught(item) };
                // 心智重編程器：自己的才看按不按得下去（客人的不畫 ✓，全店快照的箱子也走這裡）
                case OtherKind.MindReprogrammer:
                    bool mindOwned = GeneralHelper.IsItemOwned(item);
                    return new OtherFacts { Owned = mindOwned, MindUsable = mindOwned && MindReader.Usable(item) };
                // 自動屠宰機、化學製劑成型機：自己的、今晚會跑時才讀輸出區（全店快照的箱子也走這裡）
                case OtherKind.AutoButcher:
                case OtherKind.ChemFinisher:
                    return MachineRules.OutputFacts(item, -1, ctx);
            }
            return new OtherFacts { Owned = GeneralHelper.IsItemOwned(item) };
        }

        /// <summary>
        /// 非機器的圖示路線的種類（常駐那條路、全店快照共用）：魚照 identifier 對遊戲的 FishSpecies 查（FishReader.SpeciesOf），
        /// 其他照 MachineLogic.OtherKindOf（只比 identifier）；1.6.0 第 ③ 段的老鼠、動物籠、捕鼠夾另外看遊戲的 tag（RatReader.IsRat／IsCage／IsMouseTrap），
        /// identifier 對了、tag 不對的（別的 mod 同名的物品）當作不是。
        /// </summary>
        internal static OtherKind OtherKindOf(GameItem item)
        {
            if (FishReader.SpeciesOf(item) != null) return OtherKind.Fish;
            var kind = MachineLogic.OtherKindOf(item.identifier);
            switch (kind)
            {
                case OtherKind.Rat: return RatReader.IsRat(item) ? kind : OtherKind.None;
                case OtherKind.Cage: return RatReader.IsCage(item) ? kind : OtherKind.None;
                case OtherKind.MouseTrap: return RatReader.IsMouseTrap(item) ? kind : OtherKind.None;
                case OtherKind.MindReprogrammer: return MindReader.IsMindReprogrammer(item) ? kind : OtherKind.None;
                // 自動屠宰機、化學製劑成型機：壞掉的（IsMachine 看的那個 BrokenTag）不算；屠宰機另外看遊戲的 AUTO_BUTCHER_TAG
                // （遊戲的插槽也只收有它的，MachineAutoButcher.SetupHostSlot）。成型機沒有自己的 tag，照遊戲提示框只比 identifier（MachineChemFinisher.CreateTooltip）
                case OtherKind.AutoButcher: return item.IsTag(MachineAutoButcher.AUTO_BUTCHER_TAG) && !item.IsTag(BrokenTag) ? kind : OtherKind.None;
                case OtherKind.ChemFinisher: return item.IsTag(BrokenTag) ? OtherKind.None : kind;
                default: return kind;
            }
        }

        /// <summary>
        /// 老鼠的資訊框與狀態圖示：動物頁四個開關、「顯示老鼠的體重」都關、「顯示老鼠的基因和絕育」是 Off、
        /// 狀態圖示也不畫時什麼都不讀。
        /// 狀態字照最重要的那個（RatRules.StatusOf，生病、朊病毒病照老鼠頁的兩個下拉）向 RatReader 取字（遊戲的字照語言、性別、擁擠等級快取；
        /// 免疫力低下、朊病毒病與絕育是 mod 自己的字），懷孕的「懷孕」另外取、接在狀態後面；
        /// 照開關只讀用得到的 tag（RatReader.Read 的 lines、icons）：狀態字和狀態圖示都用不到時（「顯示動物的狀態」關、這一輪 ctx.Icons 關）不算擁擠、
        /// 不讀免疫力；只畫字的那一輪不找飼料分配器（只管 ⚠）。
        /// 基因與絕育跟著「顯示老鼠的基因和絕育」，不看基因掃描器開沒開；掃描器頁「要求有基因掃描器」勾著時，最佳、最差看店裡擁有沒有
        /// （ScannerRules.GeneValue）。基因每隻快取（RatReader.GenesOf）。
        /// ⚠ 走非機器的圖示路線（MachineLogic.OtherStatus），和常駐那條路、全店快照同一個判斷（生病、朊病毒病當不當 ⚠ 照 ctx）。
        /// 屍體：RatReader.Read 只讀體重與朊病毒病，狀態只會是朊病毒病或沒有（RatRules.StatusOf），沒讀基因、懷孕、絕育，
        /// 下面取字與問掃描器的條件自然不成立；RatRules.Lines 只組體重與朊病毒病兩行，不畫 ⚠。
        /// </summary>
        static List<Line> ReadRat(GameItem item, ReadContext ctx, out ItemStatus status)
        {
            status = default;
            var d = ctx.D;
            bool lines = d.AnimalSex || d.AnimalAge || d.RatWeight || d.AnimalStatus || d.AnimalHealth || d.RatGenes != RatGenesMode.Off;
            if (!lines && !ctx.Icons) return null;
            var f = RatReader.Read(item, ctx, lines ? d : null, ctx.Icons, out var g);
            if (ctx.Icons) status = MachineLogic.OtherStatus(OtherKind.Rat, RatReader.Facts(f, ctx));
            if (!lines) return null;
            var st = d.AnimalStatus ? RatRules.StatusOf(f, d.RatDisease, d.RatPrion) : RatStatus.None;
            string text = d.AnimalStatus ? RatReader.StatusText(st, f.Overcrowding, f.Sex, ctx.S) : null;
            string pregnant = d.AnimalStatus && f.Pregnant ? RatReader.PregnantText(f.Sex) : null;
            string neutered = d.RatGenes != RatGenesMode.Off && f.Neutered ? RatReader.NeuteredText(f.Sex, ctx.S) : null;
            // 「要求有基因掃描器」：勾著、選最佳或最差、這隻真的要寫基因那行（讀了基因、顯示基因或絕育、有勾、沒絕育：
            // RatRules.WritesGenes）時才問全店擁有的掃描器；不用問時給 None（ScannerRules.GeneValue 在那種情況下不看它）。沒有時 RatRules 改用平均
            var owned = ctx.ScannersIf(g != null && RatRules.WritesGenes(d, f.Neutered) && ScannerRules.GeneValueAsks(d.RatGeneValue, d.RequireGeneScanner));
            return RatRules.Lines(ctx.S, f, st, text, pregnant, d, g, neutered, owned);
        }

        /// <summary>
        /// 機器的狀態圖示：循環水養殖系統裡動物的部分（m.AnimalStatus）有東西時，照 IconSettings.WithAnimals 和機器的部分合併
        /// （機器的部分照三個開關、動物的部分照「在箱子上顯示動物圖示」各自先換算，再合併：機器出事時動物那個選不顯示也照樣 ⚠）；
        /// 沒給設定（ctx.IconSet）時兩個直接併（FishRules.MergeIntoRas，和拆開以前一樣）。其他機器、動物的部分什麼都沒有時就是機器的部分（和以前一樣，
        /// Runner 照樣過 Visible）。完整資訊（ReadBody）、常駐的圖示（ReadStatus）都走這裡。
        /// 養殖系統插槽裡的自動屠宰機有 ✓ 時（m.ButcherStatus）另外照機器那一邊換算再合併（IconSettings.WithButcher）。
        /// </summary>
        static ItemStatus MachineStatus(MachineInfo m, ReadContext ctx)
        {
            var animal = m.AnimalStatus;
            // 循環水養殖系統插槽裡的自動屠宰機的 ✓：照機器那一邊換算（「在箱子上顯示機器圖示」是全部才有），和機器、動物兩部分合併
            // （IconSettings.WithButcher）。沒給設定時直接併（和動物的部分一樣）
            var butcher = m.ButcherStatus;
            if (!butcher.IsEmpty)
                return ctx.IconSet != null ? ctx.IconSet.WithButcher(m.Status, animal, butcher)
                    : IconSettings.Merge(FishRules.MergeIntoRas(m.Status, animal.Icon == StatusIcon.Warning ? 1 : 0, animal.Done ? 1 : 0), butcher);
            if (animal.IsEmpty) return m.Status;
            return ctx.IconSet != null ? ctx.IconSet.WithAnimals(m.Status, animal)
                : FishRules.MergeIntoRas(m.Status, animal.Icon == StatusIcon.Warning ? 1 : 0, animal.Done ? 1 : 0);
        }

        /// <summary>
        /// 有自己視窗的物品（箱子）的狀態圖示：箱子上的圖示（BoxStatus：機器那一邊與動物那一邊各自換算、合併好的），自己有圖示的
        /// （1.6.0 第 ③ 段的動物籠耐久低 ⚠、捕鼠夾抓到老鼠的 ✓）和動物籠的飼料 ⚠（第 ④ 段，今晚有老鼠吃不到、朊病毒病當 ⚠ 時能到的分配器有鼠肉）
        /// 都算動物那一邊：合在一起照「在箱子上顯示動物圖示」換算（IconSettings.AnimalStatus），再和箱子上的那份照決定 154 合併（IconSettings.Merge：
        /// 有 ⚠ 就是 ⚠，沒有才看 💤；任何一個 ✓ 就加 ✓）。兩邊各自先套開關再合併：警告圖示關掉時，籠子的耐久低不會把箱子裡的 💤 蓋掉；
        /// 動物那個不顯示時，籠子的耐久低、捕鼠夾的 ✓ 也不畫，機器那個不影響它們。完整資訊、常駐兩條路都經過這裡。
        /// 自己沒有圖示時就是箱子上的那份（和 1.5.0 一樣）；沒給設定（ctx.IconSet）時只用自己的。
        /// 例外是自動屠宰機、化學製劑成型機：自己的 ✓ 是機器自己的圖示，只照三個開關篩、不照兩個下拉（IconSettings.OutputMachineStatus）。
        /// </summary>
        static ItemStatus WithBox(GameItem item, ItemStatus own, ReadContext ctx)
        {
            var box = BoxStatus(item, ctx);
            var cfg = ctx.IconSet;
            if (cfg == null) return own;
            // 動物籠的飼料 ⚠（1.6.0 第 ④ 段）：和籠子自己的耐久低一樣算動物那一邊（跟著「在箱子上顯示動物圖示」與警告圖示開關）
            if (FeedReader.CageWarns(item, ctx)) own = IconSettings.Merge(own, new ItemStatus(StatusIcon.Warning, false));
            if (own.IsEmpty) return box;
            // 自動屠宰機、化學製劑成型機自己的 ✓：機器自己的圖示，只跟「顯示完成圖示」，不照兩個下拉換算（只比 identifier：
            // 自己有圖示的一定是 OtherKindOf 認過的）
            if (MachineLogic.IsOutputMachine(MachineLogic.OtherKindOf(item.identifier))) return cfg.OutputMachineStatus(box, own);
            return IconSettings.Merge(box, cfg.AnimalStatus(own));
        }

        /// <summary>
        /// 魚的資訊框與狀態圖示：動物頁的魚用到的五個（性別、年齡、魚的體重和肉量、狀態、健康值）都關、
        /// 狀態圖示也不畫時什麼都不讀。肉量只在選肉量或都寫時讀，單位照「顯示熱量」那行（FeedReader.UnitText）。
        /// 狀態字照最重要的那個（FishRules.StatusOf）向 FishReader 取遊戲的字（照語言與性別快取）；只開性別、年齡、HP 時不取字。
        /// 狀態字和狀態圖示都用不到時（「顯示動物的狀態」關、這一輪 ctx.Icons 關）只讀魚自己的 tag：不找它在哪裡、不算整缸的事實、
        /// 不叫 RasSuffocates、不碰全店快照（FishReader.Read 的 where）。
        /// ⚠ ✓ 走非機器的圖示路線（MachineLogic.OtherStatus），和常駐那條路同一個判斷。
        /// 死魚：只寫體重、剩餘肉量（FishReader.Carcass 補讀，FishRules.Lines 組），不畫 ⚠ ✓。
        /// </summary>
        static List<Line> ReadFish(GameItem item, FishSpecies species, ReadContext ctx, out ItemStatus status)
        {
            status = default;
            var d = ctx.D;
            bool lines = d.AnimalSex || d.AnimalAge || d.FishWeight != FishWeightMode.Off || d.AnimalStatus || d.AnimalHealth;
            if (!lines && !ctx.Icons) return null;
            // 肉量只在要寫的那一輪讀（只要圖示時 d 是全關的一份，FishWeight 是 Off）
            bool meat = FishRules.WritesMeat(d);
            var f = FishReader.Read(item, species, ctx, d.AnimalStatus || ctx.Icons, meat, out var tank);
            if (ctx.Icons) status = MachineLogic.OtherStatus(OtherKind.Fish, FishReader.Facts(f, tank));
            if (!lines) return null;
            // 死魚：Read 讀到「死了」就回去，這裡照「顯示魚的體重和肉量」補體重、剩餘肉量（只讀要寫的）
            if (f.Dead) f = FishReader.Carcass(item, species, f, FishRules.WritesWeight(d), meat);
            var st = d.AnimalStatus ? FishRules.StatusOf(f, tank) : FishStatus.None;
            string text = d.AnimalStatus ? FishReader.StatusText(st, f.Sex) : null;
            return FishRules.Lines(ctx.S, f, st, text, d, meat ? FeedReader.UnitText() : null);
        }

        /// <summary>
        /// 箱子上的圖示：箱子（有自己視窗、不是機器）裡的機器與動物的狀態，從全店快照的表（ctx.BoxOf）拿台數，
        /// 照 IconSettings.ContainerStatus 換算（機器那一邊 BoxStatus：三個開關 → 合併 → 下拉；動物那一邊 AnimalBoxStatus；兩邊再合併）。
        /// 只算直接裝著的那一層（快照建表時就只記那一層；例外是箱子裡的動物籠，整份往外算一層）。
        /// 狀態圖示整個關著（ctx.Icons）、沒給設定（ctx.IconSet，全店快照自己讀機器時）、照設定兩邊都一定畫不出圖示時（ShowsContainers、ShowsAnimals）不查：
        /// 只有這種物品會讓那一輪去拿快照，畫面上沒有機器、電池、箱子的那一輪照舊不碰全店。
        /// 不是自己的箱子也不查（和「客人的東西不畫圖示」一致）：表裡幾乎只有自己的箱子（機器區、超科技儲藏區、走私者暗格、
        /// 一般儲藏區收東西的條件都要求箱子本身是自己的，機器又只有自己的在全店清單裡），客人的、店外的箱子查了也幾乎都沒有，
        /// 卻會讓那一輪去拿快照（客人在櫃台上賣的戰利品箱裡的東西照遊戲預設是自己的，但鎖著、建表時跳過）。
        /// 表裡沒有（沒裝機器、裝的都不在全店清單裡或都鎖在箱子裡）是什麼都沒有。
        /// 名稱閃開圖示、位置、底色、不透明度、什麼時候畫都和機器一樣，Runner 照同一條路畫。
        /// </summary>
        static ItemStatus BoxStatus(GameItem item, ReadContext ctx)
        {
            var cfg = ctx.IconSet;
            if (!ctx.Icons || cfg == null || (!cfg.ShowsContainers && !cfg.ShowsAnimals) || !GeneralHelper.IsItemOwned(item) || !ctx.BoxOf(item, out var box)) return default;
            // 除錯 log 的台數：機器那一邊（今晚會爆炸的反應爐、有狀態的非機器物品也算一台）與動物那一邊分開數（養殖系統的動物部分不另外算，那台已經在機器裡）
            ctx.BoxMachines = box.MachineSideCount;
            ctx.BoxAnimals = box.Animals;
            return cfg.ContainerStatus(box);
        }

        /// <summary>模組的 tag（ModuleHelper.MODULE_TAG；節點也有，所以加成另外看 identifier 的白名單、節點另外看物品種類）。</summary>
        const string ModuleTag = "MODULE_TAG";
        /// <summary>
        /// 模組三項加成的目前值（ModuleHelper.TEMP_PERCENTAGE_*_INT；裝在模組格時算進相鄰效果，拿出來重設成基礎值，和遊戲提示框的主數字一樣）。
        /// 基礎值（遊戲提示框括號裡的「基礎」）不讀。
        /// </summary>
        const string ModulePerformanceTag = "TEMP_PERCENTAGE_PERFORMANCE_INT";
        const string ModuleEfficiencyTag = "TEMP_PERCENTAGE_EFFICIENCY_INT";
        const string ModuleQualityTag = "TEMP_PERCENTAGE_QUALITY_INT";

        /// <summary>
        /// 要畫加成的模組：遊戲提示框畫加成的條件（ModuleHelper.CreateModuleTooltip：有 MODULE_TAG），而且 identifier 在白名單裡
        /// （ModuleRules.IsBonusModule：泛用模組與神經核心；機器專用的、報廢、空白、節點不算，節點另外走 IsNode）。隨機形狀的（random_*_module）identifier 照舊是 system_module_*。
        /// </summary>
        static bool IsBonusModule(GameItem item) => ModuleRules.IsBonusModule(item.identifier) && item.IsTag(ModuleTag);

        /// <summary>節點的物品種類（ModuleEffectHelper.InitNode 設的 SetGameItemType("NODE")；遊戲的 ModuleHelper 算總加成時也這樣認節點）。</summary>
        const string NodeItemType = "NODE";

        /// <summary>
        /// 節點：物品種類 NODE（node_small、node_medium，拿得到的 random_node 也是 node_medium）。InitNode 也叫 InitModuleItem，
        /// 所以節點一定有 MODULE_TAG：先看它（一個 IsTag，大部分的物品到這裡就結束），再看物品種類（itemTypes 是清單，線性找）。
        /// 不照 identifier：別的 mod 用 InitNode 建的節點也算。
        /// </summary>
        static bool IsNode(GameItem item) => item.IsTag(ModuleTag) && item.IsGameItemType(NodeItemType);

        /// <summary>模組的種類（ModuleHelper.MODULE_TYPE：InitModuleItem 存的字串，例如 MODULE_TYPE_DNA_MANIPULATOR；泛用的是 MODULE_TYPE_UNIVERSAL）。</summary>
        const string ModuleTypeTag = "MODULE_TYPE";

        /// <summary>
        /// 特殊模組（判斷在 ModuleRules.IsSpecialModule）：有 MODULE_TAG、MODULE_TYPE 不是泛用。先看 MODULE_TAG（大部分的物品到這裡就結束），
        /// 再看 MODULE_TYPE 啟用了才讀字串：TagString 走遊戲的 ReadTagString（不配置，直接拿存著的字串）；先看 IsTag 是 1.8.1 以前 Rev13／14 的退路
        /// （GetTagReadonly 在 tag 不存在時會替物品建一個）留下來的，現在也省得讀沒啟用的字串（InitModuleItem 一定啟用它）。
        /// </summary>
        static bool IsSpecialModule(GameItem item) =>
            item.IsTag(ModuleTag) && item.IsTag(ModuleTypeTag) && ModuleRules.IsSpecialModule(true, TagString(item, ModuleTypeTag));

        /// <summary>密碼解序器晶片要寫的門卡（MachineDesequencer.DESEQUENCER_TARGET_ID_TAG）：認晶片時另外要有它（遊戲的晶片格也看它），別的 mod 同名的物品不算。</summary>
        const string DesequencerTargetTag = "DESEQUENCER_TARGET_ID_TAG";

        /// <summary>
        /// 密碼解序器晶片是哪一種：identifier 在 ModuleRules.CryptoChipIds 裡、而且有 DESEQUENCER_TARGET_ID_TAG 才算（照 identifier 認的理由見那裡）；
        /// 回那張表的位置，不是回 -1。identifier 先比（六個字串，大部分的物品到這裡就結束），才查 tag。不配置。
        /// </summary>
        internal static int CryptoChipIndex(GameItem item)
        {
            if (item == null) return -1;
            int i = ModuleRules.CryptoChipIndex(item.identifier);
            return i >= 0 && item.IsTag(DesequencerTargetTag) ? i : -1;
        }


        /// <summary>模組的兩個隨機效果（ModuleEffectHelper.MODULE_EFFECT1_TAG、MODULE_EFFECT2_TAG：字串，值是效果 id；拿掉效果時遊戲清成空字串並停用）。</summary>
        const string ModuleEffect1Tag = "MODULE_EFFECT1_TAG";
        const string ModuleEffect2Tag = "MODULE_EFFECT2_TAG";

        /// <summary>
        /// 模組的一個隨機效果的 id（1.12.0 起「數值」時也讀，自學習要看）：tag 沒啟用時回 null。先看 IsTag 再用 TagString 讀
        /// （不配置；沒啟用的照遊戲當作沒有；遊戲拿掉效果時清成空字串並停用，空字串由 ReadEffect 當沒有）。
        /// 只在按住鍵的完整資訊、「顯示模組加成」不是「不顯示」時叫（常駐那條路不碰）。
        /// </summary>
        static string EffectId(GameItem item, string tag)
        {
            if (!item.IsTag(tag)) return null;
            return TagString(item, tag);
        }

        /// <summary>
        /// 模組的一個隨機效果那一行（ModuleRules.EffectLine）：id（EffectId 讀的）是 null、空字串時沒有。
        /// 認得的 id 用 mod 的短名（Strings 存好的字，不配置）；認不得的（別的 mod、遊戲以後加的）才去查遊戲的名稱（GameEffectName）。
        /// 只在「顯示模組加成」是「數值＋效果」時叫。
        /// </summary>
        static Line? ReadEffect(string id, Strings s, bool abbreviated)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return ModuleRules.EffectLine(s, id, ModuleRules.EffectIndex(id) >= 0 ? null : GameEffectName(id), abbreviated);
        }

        /// <summary>
        /// 自學習演算法的上限（ModuleEffectHelper.LEARNING_ALGO_MAX_*_INT：InitLearningAlgo 把正的基礎值歸 0、記成原本的 2 倍；UndoLearningAlgo 停用、設回 0）。
        /// </summary>
        const string LearningMaxPerformanceTag = "LEARNING_ALGO_MAX_PERFORMANCE_INT";
        const string LearningMaxEfficiencyTag = "LEARNING_ALGO_MAX_EFFICIENCY_INT";
        const string LearningMaxQualityTag = "LEARNING_ALGO_MAX_QUALITY_INT";

        /// <summary>
        /// 自學習演算法的模組會長哪幾項（判斷在 ModuleRules.Growth：效果 id 是自學習、上限 &gt; 0 的那幾項）。
        /// 先看效果 id（大部分的模組到這裡就結束），是自學習才用 TagInt 讀三個上限（不配置、不建 tag）。
        /// </summary>
        static ModuleGrowth LearningGrowth(GameItem item, string id1, string id2)
        {
            if (!ModuleRules.IsLearning(id1) && !ModuleRules.IsLearning(id2)) return ModuleGrowth.None;
            return ModuleRules.Growth(id1, id2, TagInt(item, LearningMaxPerformanceTag), TagInt(item, LearningMaxEfficiencyTag), TagInt(item, LearningMaxQualityTag));
        }

        /// <summary>
        /// 認不得的效果 id 的名稱：遊戲的 ModuleEffectHelper.moduleEffects[id].displayName（public static 的字典；遊戲的提示框
        /// CreateModuleEffectTooltip 也是這樣拿名稱，但它直接用索引子，id 不在字典裡會丟例外，這裡用 TryGetValue）。
        /// 每次都讀現在的 displayName、不自己存：遊戲 102 起換語言時會重填（ModuleEffectHelper.RefreshLocalizedText），名稱跟著換；
        /// 101 只在字典建好時取一次，換語言後停在舊語言。和遊戲提示框一樣。
        /// 字典裡沒有、或讀的時候出錯（別的 mod 換掉了字典）回 null：不畫那一行（出錯記一次 log）。
        /// </summary>
        static string GameEffectName(string id)
        {
            try
            {
                var effects = ModuleEffectHelper.moduleEffects;
                return effects != null && effects.TryGetValue(id, out var e) && e != null ? e.displayName : null;
            }
            catch (System.Exception ex)
            {
                ItemQuickInfoMod.LogOnce("取遊戲的模組效果名稱", ex);
                return null;
            }
        }

        /// <summary>
        /// 模組效果的全名（設定視窗「顯示哪些模組效果」的子清單）：照目前的語言現查遊戲的字串表（Mechanic 的 mech_module_effect_*_name，
        /// key 是效果 id 的小寫前後加字，九種在 101、102 都對得上），不用 displayName（只讀審查抓到的）：101 的 displayName 在字典建好時取一次，
        /// 遊戲裡換語言後停在舊語言，子清單的字型卻照新語言挑，從中文換成西方語言時會整片空白。102 起遊戲會重填，照 key 現查一樣對，留著。
        /// 只在打開子清單時叫。
        /// 取到空白、key 本身（字串表沒有）或出錯（記一次 log）回 null：呼叫端寫 mod 的短名。
        /// </summary>
        internal static string GameEffectFullName(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            try
            {
                string key = "mech_" + id.ToLowerInvariant() + "_name";
                string text = LocHelper.GetLocalizedMechanic(key);
                return string.IsNullOrWhiteSpace(text) || string.Equals(text, key, System.StringComparison.Ordinal) ? null : text;
            }
            catch (System.Exception ex)
            {
                ItemQuickInfoMod.LogOnce("取遊戲的模組效果全名", ex);
                return null;
            }
        }

        /// <summary>
        /// 模組效果的說明（設定視窗「顯示哪些模組效果」的子清單，滑鼠停在一項上時用遊戲共用的提示框顯示）：遊戲的
        /// ModuleEffectHelper.moduleEffects[id].description（和遊戲的提示框 CreateModuleEffectTooltip 同一個字；101 與 102 都有這個欄位，
        /// 102 才有的 localizedDescription 不用）。字典裡沒有、空白、出錯（記一次 log）回 null：不掛提示。
        /// 字典的語言和現在的不同時（101 換過語言會停在舊語言；102 起遊戲會重填、不會發生：字典的名稱和現查的全名不同）也不掛，
        /// 免得說明和清單的字不同語言。說明裡有數字要填，不照 key 現查：
        /// 數字寫死在 mod 裡，遊戲改了就不對。
        /// </summary>
        internal static string GameEffectDescription(string id)
        {
            try
            {
                var effects = ModuleEffectHelper.moduleEffects;
                string text = effects != null && id != null && effects.TryGetValue(id, out var e) && e != null ? e.description : null;
                if (string.IsNullOrWhiteSpace(text)) return null;
                return string.Equals(GameEffectName(id), GameEffectFullName(id), System.StringComparison.Ordinal) ? text : null;
            }
            catch (System.Exception ex)
            {
                ItemQuickInfoMod.LogOnce("取遊戲的模組效果說明", ex);
                return null;
            }
        }

        /// <summary>精準提取模組記住的特性（MachineDnaManipulator.PRECISION_TRAIT_STRING：字串，值是特性 id；掃過資料碟才有）。</summary>
        const string PrecisionTraitTag = "DNA_PRECISION_TRAIT_STRING";

        /// <summary>
        /// 特殊模組要寫的名稱：認得的（ModuleRules.SpecialModuleIds）寫 mod 的短名（ModuleRules.SpecialName；gameName 傳 null，
        /// 認得的才不用先叫 GetDisplayName），認不得的（SpecialName 回 null）才寫遊戲的全名 GetDisplayName（和遊戲提示框的標題同一個）。
        /// 精準提取模組掃過資料碟後（DNA_PRECISION_TRAIT_STRING 啟用、不是空的、PlantTraitRegistry.Get 找得到）寫「短名 (特性)」：
        /// 特性用遊戲的名稱（TraitName，照語言快取），格式用 ModuleRules.NamedWithTrait（照遊戲 PlantGeneticsText.NamedWithTrait 的格式抄），
        /// 組好的字照短名與特性快取（PrecisionName），不每輪配置。
        /// </summary>
        static string SpecialModuleName(GameItem item, Strings s)
        {
            string shortName = ModuleRules.SpecialName(s, item.identifier, null);
            if (shortName == null) return item.GetDisplayName();
            if (string.Equals(item.identifier, ModuleRules.SpecialModuleIds[ModuleRules.PrecisionIndex], System.StringComparison.Ordinal)
                && item.IsTag(PrecisionTraitTag))
            {
                var trait = PlantTraitRegistry.Get(TagString(item, PrecisionTraitTag));
                if (trait != null) return PrecisionName(shortName, trait);
            }
            return shortName;
        }

        /// <summary>精準提取模組「短名 (特性)」的快取（PlantTrait → 組好的字）與建的時候的短名（換語言時短名換了一個字串，整份清掉）。</summary>
        static readonly Dictionary<PlantTrait, string> _precisionNames = new Dictionary<PlantTrait, string>();
        static string _precisionShort;

        /// <summary>
        /// 「短名 (特性)」：照短名（換語言就換一個字串，用參考比）與特性快取，畫面上的精準提取模組每輪不重組。
        /// 特性名稱用 TraitName（它自己照遊戲的語系代碼快取）。格式用 mod 自己的 ModuleRules.NamedWithTrait、不叫遊戲的 PlantGeneticsText.NamedWithTrait：
        /// 遊戲的方法萬一叫不到，JIT 編這個方法時就丟 MissingMethodException，同一個方法裡的 try/catch 接不到（1.8.1 以前的 TagStringCore 就是為這個拆出去的），
        /// 自己組就不依賴遊戲的方法。
        /// </summary>
        static string PrecisionName(string shortName, PlantTrait trait)
        {
            if (!ReferenceEquals(shortName, _precisionShort))
            {
                _precisionNames.Clear();
                _precisionShort = shortName;
            }
            if (_precisionNames.TryGetValue(trait, out var name)) return name;
            name = ModuleRules.NamedWithTrait(shortName, TraitName(trait));
            _precisionNames[trait] = name;
            return name;
        }

        /// <summary>充能器的 identifier（MachineRecharger.Recharger；沒有電池槽，在 mod 裡算箱子）。</summary>
        const string RechargerId = "recharger";
        /// <summary>充能器裡每顆電池的電量（RechargerEnergies 每次重用，不每台配置一個清單）。</summary>
        static readonly List<int> _rechargerEnergy = new List<int>(Rules.RechargerMax);
        /// <summary>
        /// 同一輪 RechargerEnergies 讀到的每顆電池的容量，順序同 _rechargerEnergy（1.14.0，「電量單位」選 % 時 Rules.RechargerLines 拿來算比例）。
        /// 容量本來就為了篩電池讀了一次，記下來不多讀。
        /// </summary>
        static readonly List<int> _rechargerCapacity = new List<int>(Rules.RechargerMax);

        /// <summary>
        /// 充能器裡的電池：照今晚的充電（PowerReader）的讀法，MachineHelper.GetBodyStorage(充能器, 0) 的 childItems，
        /// 只算有 power_source_item、容量 &gt; 0 的（電流轉換器、超科技電池充能器本來就不收），順序照 childItems（和充能器表面畫的電池一樣），
        /// 最多 Rules.RechargerMax 顆。關著的充能器（視窗的節點停用了）也讀得到。回傳的清單下一台會被重用，用完就丟（Rules.RechargerLines 只讀它）。
        /// 每顆的容量同時記在 _rechargerCapacity（1.14.0），同樣下一台會被重用。
        /// </summary>
        static List<int> RechargerEnergies(GameItem recharger)
        {
            _rechargerEnergy.Clear();
            _rechargerCapacity.Clear();
            if (!(MachineHelper.GetBodyStorage(recharger, 0) is GameInventory inv)) return _rechargerEnergy;
            foreach (var b in inv.childItems)
            {
                if (b == null || !b.IsTag(PowerSourceTag)) continue;
                int max = b.GetTagReadonly(MaxEnergyTag).GetInt();
                if (max <= 0) continue;
                _rechargerEnergy.Add(b.GetTagReadonly(EnergyTag).GetInt());
                _rechargerCapacity.Add(max);
                if (_rechargerEnergy.Count >= Rules.RechargerMax) break;
            }
            return _rechargerEnergy;
        }

        /// <summary>
        /// 裝濾材的東西（FILTER_CONTAINER_TAG，正式版只有水罐）裡的濾材；不是裝濾材的東西回 null。
        /// 子物品（遊戲 WaterHelper.GetFilterItem 用的同一個 FindAllChildItems；唯讀）裡每個算數的濾材都照 AddFilter 加總，
        /// 和循環水養殖系統一樣：原版水罐只有一格，結果和遊戲倒水時只用第一個 WATER_FILTER 一樣；
        /// 別的 mod 給容器加了好幾個濾材槽、一個用完換下一個時，第一個用完了也不會寫「濾材 0」加 ⚠。
        /// 紫外線燈也有 WATER_FILTER，但沒有耐久，AddFilter 不算（排在濾材前面也不會擋住）。
        /// </summary>
        static FilterInfo PitcherFilters(GameItem item)
        {
            if (!item.IsTag(FilterContainerTag)) return null;
            var f = new FilterInfo();
            foreach (var child in item.FindAllChildItems())
                AddFilter(f, child);
            return f;
        }

        /// <summary>
        /// 一個濾材加進加總（水罐、循環水養殖系統共用）：有 WATER_FILTER、有耐久（DURABILITY_TAG、上限 MAX_DURABILITY_TAG &gt; 0）的才算，
        /// 紫外線燈這類沒有耐久的不算（不進加總、也不算「有裝」）。
        /// 耐久看不看得到照單獨的濾材那行（ReadExtras：有耐久度的特徵、而且 Visible）：看不到的算有裝、不進加總（FilterInfo.AddHidden），
        /// 不把提示框藏起來的值寫進水罐、循環水養殖系統那行。沒有耐久度特徵的（照理不會有：InitItemWithDurability 一定加）
        /// 單獨那行也不畫，所以一樣當看不到。看得到的照決定 34 讀（ShowsReal：拆穿過、檢測過、標示和真的一樣時讀真值，不然讀標示的值）。
        /// item 是 null（空的格子）時不加。
        /// </summary>
        internal static void AddFilter(FilterInfo f, GameItem item)
        {
            if (item == null || !item.IsTag(WaterFilterTag) || !item.IsTag(DurabilityTag)) return;
            int max = item.GetTagReadonly(MaxDurabilityTag).GetInt();
            if (max <= 0) return;
            var feature = item.FindItemFeatureByID(DurabilityTag);
            if (feature == null || !Visible(feature))
            {
                f.AddHidden();
                return;
            }
            f.Add(item.GetTagReadonly(ShowsReal(feature) ? DurabilityTag : DurabilityFakeTag).GetInt(), max);
        }

        /// <summary>名稱看哪個開關（Rules.NameKindOf）：按鍵的完整資訊（ReadBody）和常駐的名稱（ReadName）共用。</summary>
        static NameKind NameKindOf(GameItem item) => Rules.NameKindOf(IsMachine(item), item.contentWindow != null);

        /// <summary>
        /// 常駐時這個物品的行（總是顯示名稱）：只有名稱一行，或 null／空的清單（沒取名、那種的名稱開關關掉、料斗自動編的號碼）。
        /// 只讀名稱：不讀水、電、機器、熱度這些，也不碰 ReadContext 的全店清單與今晚的充電表（常駐時每 0.25 秒對畫面上每個物品叫一次，要便宜）。
        /// 先看有沒有取名（一個 IsTag，大部分的物品到這裡就結束），再分類。行寫進 into（先清空）並回傳它，不每個物品配置清單（Rules.PinnedNameLines）。
        /// </summary>
        internal static List<Line> ReadName(GameItem item, Display d, List<Line> into)
        {
            // 出門選背包視窗裡背包的選項：名稱用真正背包取的，分類照「顯示箱子名稱」（和物品欄裡的背包一樣）
            if (BackpackChoices.TryGet(item, out var backpack))
            {
                if (!GeneralHelper.HasCustomName(backpack) || !Rules.ShowsName(NameKind.Container, d)) return null;
                return Rules.PinnedNameLines(GeneralHelper.GetCustomName(backpack), true, false, into);
            }
            if (!GeneralHelper.HasCustomName(item) || !Rules.ShowsName(NameKindOf(item), d)) return null;
            return Rules.PinnedNameLines(GeneralHelper.GetCustomName(item), true, HopperHelper.IsHopper(item), into);
        }

        /// <summary>
        /// 這顆電池（或電流轉換器）放在哪台機器的電池槽裡；不是就 null。照遊戲 MachineHelper.IsModuleBay 的找法：所在的格子（電池槽是單格的
        /// GameSlotInventory，大部分的電池先在這裡就不是）往上找到的第一個物品（GameInventory.GetParentItem），是有電池槽、沒壞的機器
        /// （和 ReadBody 畫機器標籤的條件一樣），而且它的電池槽（MachineHelper.GetBatterySlot）就是這一格。
        /// </summary>
        static GameItem SlotMachine(GameItem battery)
        {
            if (!(battery.parentInventory is GameSlotInventory slot)) return null;
            var machine = slot.GetParentItem();
            if (machine == null || !machine.IsTag(RechargeableTag) || machine.IsTag(BrokenTag)) return null;
            return ReferenceEquals(MachineHelper.GetBatterySlot(machine), slot) ? machine : null;
        }

        /// <summary>
        /// 任何物品都可能有的資訊：贓物熱度、違禁品等級、使用次數、耐久度、金屬錠純度；一個都沒有回 null（大部分的物品，不另外配置）。
        /// 開關關掉的不讀（Rules.ExtraLines 也照開關，離線測試靠那邊）。條件照遊戲提示框：
        /// - 熱度：STOLEN_TAG → STOLEN_VALUE_INT（StolenHelper.CreateStolenItemTooltip，任何物品都顯示）。自己的贓物另外查今晚貼著的再包裝機會降多少
        ///   （ctx.HeatDropOf：全店快照算好的表；客人的不查，也就不為了它們去拿快照）。
        /// - 違禁品（1.12.0）：CONTRABAND_ITEM_TAG → 字串 tag CONTRABAND_LEVEL（ContrabandHelper.CreateContrabandItemTooltip），照「顯示違禁品等級」寫得出來的才填。
        /// - 使用次數：USE_COUNT_ITEM_TAG → CURRENT_USE_COUNT_INT（UseCountHelper.CreateUseCountItemTooltip；上限不顯示）。
        /// - 耐久度、金屬錠純度：tag ＋ 同名的特徵（FindItemFeatureByID；沒有特徵、或提示框看不到時不顯示，見 Visible）。值見 ShowsReal。
        /// cage＝ReadBody 這一輪讀到的動物籠耐久（一輪只讀一次）；是 null 時照舊自己讀（ReadBody 沒走到籠子那一支時）。
        /// </summary>
        static ItemExtras ReadExtras(GameItem item, ReadContext ctx, CageFacts? cage)
        {
            var d = ctx.D;
            ItemExtras x = null;
            // x ??= FreshExtras()：用到才拿重用的那一份（清乾淨的；回傳後 Read 馬上交給 Rules.WithExtras 組成行，不留著）
            if (d.StolenHeat && item.IsTag(StolenTag))
            {
                x ??= FreshExtras();
                x.Stolen = true;
                x.Heat = item.GetTagReadonly(StolenValueTag).GetInt();
                // 再包裝機今晚會降的：遊戲只降自己的贓物（GetTargets 看 IsItemOwned），熱度已經 0 的不用問
                if (x.Heat > 0 && GeneralHelper.IsItemOwned(item)) x.HeatDrop = ctx.HeatDropOf(item);
            }
            // 違禁品的等級（1.12.0）：CONTRABAND_ITEM_TAG → 字串 tag CONTRABAND_LEVEL（ContrabandHelper.CreateContrabandItemTooltip 的條件）。
            // 有對應的許可證時遊戲把違禁品狀態拿掉（PermitHelper → RemoveContrabandStatus：停用 CONTRABAND_ITEM_TAG、等級寫 NONE），這裡自然不寫。
            // 設定照四選一，寫不出來的等級不填（Rules.ContrabandShown）。TagString 不配置
            if (d.Contraband != ContrabandMode.Off && item.IsTag(ContrabandTag))
            {
                int level = Rules.ContrabandLevelOf(TagString(item, ContrabandLevelTag));
                if (Rules.ContrabandShown(level, d.Contraband))
                {
                    x ??= FreshExtras();
                    x.Contraband = level;
                }
            }
            if (d.UseCount && item.IsTag(UseCountTag))
            {
                x ??= FreshExtras();
                x.HasUses = true;
                x.UsesLeft = item.GetTagReadonly(UseCurrentTag).GetInt();
            }
            if (d.Durability && item.IsTag(DurabilityTag))
            {
                var f = item.FindItemFeatureByID(DurabilityTag);
                if (f != null && Visible(f))
                {
                    x ??= FreshExtras();
                    x.HasDurability = true;
                    // 標示的值：遊戲設耐久度時只 SetInt、沒有啟用這個 tag（DurabilityHelper.SetDurability），所以不看 IsTag 直接讀
                    x.Durability = item.GetTagReadonly(ShowsReal(f) ? DurabilityTag : DurabilityFakeTag).GetInt();
                    x.DurabilityMax = item.GetTagReadonly(MaxDurabilityTag).GetInt();
                }
            }
            // 動物籠的耐久（1.6.0 第 ③ 段）：籠子的耐久不是 DURABILITY_TAG，照遊戲 AnimalCage 讀 CAGE_HEALTH_TAG／CAGE_MAX_HEALTH_TAG，
            // 寫法和上面的耐久度那行一樣（剩 1/4 以下橘字，跟著「顯示耐久度」）；提示框一律顯示，沒有特徵、不用看藏不藏
            if (d.Durability && RatReader.IsCage(item))
            {
                x ??= FreshExtras();
                RatRules.CageDurability(x, cage ?? RatReader.Cage(item));
            }
            if (d.IngotPurity && item.IsTag(IngotPurityTag))
            {
                var f = item.FindItemFeatureByID(IngotPurityTag);
                if (f != null && Visible(f))
                {
                    x ??= FreshExtras();
                    x.IngotPurity = item.GetTagReadonly(ShowsReal(f) ? IngotPurityTag : IngotPurityFakeTag).GetString();
                }
            }
            // 藥品純度：7 種化學成品。一律是真值（成分光譜儀用沒用過、標籤機改沒改過都一樣：只有玩家自己會改，不算洩漏）。
            // HasChemicalPurity 只看成品的 tag，純度的 tag 另外看：沒有的（照理只有別的 mod 的成品）GetPurity 回 0，不畫，免得寫 0%。
            // 「要求有成分光譜儀」勾著時要擁有成分光譜儀，沒有時整行不寫：擁有放在最後問（是化學成品、勾著才去拿全店快照）
            if (d.DrugPurity && ChemicalProductHelper.HasChemicalPurity(item) && item.IsTag(DrugPurityTag)
                && ScannerRules.DrugPurityShown(d.RequireChemScanner, ctx.ScannersIf(d.RequireChemScanner)))
            {
                x ??= FreshExtras();
                x.HasDrugPurity = true;
                x.DrugPurity = ChemicalProductHelper.GetPurity(item);
            }
            return x;
        }

        /// <summary>ReadExtras 重用的那一份（第二段審查後改：違禁品、贓物很多，每 0.25 秒每件 new 一份不值得）。只在主執行緒用。</summary>
        static readonly ItemExtras _extras = new ItemExtras();

        /// <summary>
        /// 清乾淨的那一份 ItemExtras（ItemExtras.Reset）：ReadExtras 回傳以後，Read 馬上交給 Rules.WithExtras 組成行，下一個物品讀之前就用完了
        /// （照 FirearmReader.ReadGun 重用 GunInfo 的做法）。
        /// </summary>
        static ItemExtras FreshExtras()
        {
            _extras.Reset();
            return _extras;
        }

        /// <summary>提示框看得到這個值嗎（判斷與理由見 Rules.FeatureVisible）。</summary>
        internal static bool Visible(ItemFeature f) => Rules.FeatureVisible(f.IsExposed(), f.IsFeatureDiscovered(), f.GetPublicHidden());

        /// <summary>顯示真值還是物品標示的值（判斷與理由見 Rules.FeatureShowsReal）。</summary>
        internal static bool ShowsReal(ItemFeature f) => Rules.FeatureShowsReal(f.IsExposed(), f.IsFeatureDiscovered(), f.IsFeatureMatch());

        /// <summary>
        /// 液體容器：條件照遊戲 WaterHelper.CreateWaterContainerTooltip（液體容器、不是酒瓶），不是就回 null。
        /// - 液量：各液體加總（和 WaterHelper.GetTotalVolume 同一個加法）；精確 ml 的條件照提示框（有刻度或 StartingPerk.IsExperiencedChemist，Rev11 起寫死 true，Rev12 照舊）。
        /// - 純度：量最多的那種液體佔總量的萬分比（MainLiquidPick.Ratio）。主成分是水時和遊戲的 WaterHelper.GetWaterPurity 同一個算法
        ///   （水 × 10000 ÷ 總量，無條件捨去），所以同一個迴圈自己算，不另外叫它再讀一輪。一律是真實的成分（拿掉「總是顯示真實水質」，
        ///   掃描結果的解析、鑑定過的範圍、「?」一起拿掉）。
        /// 1.4.0 第⑥段的主成分名稱決定 178 拿掉；1.12.0 再寫回來：主成分是哪一種（純度算的那一種，平手取清單前面的，
        /// MainLiquidPick.MainIndex）記在 WaterInfo.MainId（遊戲的 identifier）、MainName（遊戲的 displayName，認不得的液體用）。都是遊戲那份字串，不配置。
        /// 每種液體的量用 TagInt 讀（不配置、不建 tag）。
        /// </summary>
        internal static WaterInfo ReadWater(GameItem c)
        {
            if (c == null || !c.IsTag(LiquidTag) || c.IsTag(WineTag)) return null;
            var liquids = Liquid.Liquids;
            var pick = new MainLiquidPick();
            for (int i = 0; i < liquids.Count; i++) pick.Add(TagInt(c, liquids[i].currentPart));
            var main = pick.HasMain ? liquids[pick.MainIndex] : null;
            return new WaterInfo
            {
                VolumeUl = pick.Total,
                CapacityUl = c.GetTagReadonly(CapacityTag).GetInt(),
                ExactVolume = c.IsTag(GraduatedTag) || StartingPerk.IsExperiencedChemist(),
                Purity = pick.Ratio,
                MainId = main != null ? main.identifier : null,
                MainName = main != null ? main.displayName : null,
            };
        }

        /// <summary>
        /// 掃描器頁「要求有水質掃描器」勾著又沒有水質掃描器或成分光譜儀：記在 WaterInfo.PurityHidden，Rules.AddWater 不寫純度那行，
        /// 液體名稱也不寫（1.12.0）。
        /// 純度或名稱那行本來就要寫（「顯示純度」「顯示液體名稱」有一個不是不顯示、容器不是空的）時才判斷；ReadContext.CompositionKnown 在勾選沒開時不問全店：
        /// 沒勾的玩家、只畫圖示的那一輪（全關的一份）、空瓶都不多拿快照。單獨的液體容器（ReadBody）與機器裡的液體（MachineRules.Read）都經過這裡。
        /// </summary>
        internal static void HidePurity(WaterInfo w, ReadContext ctx)
        {
            if (w == null || ctx.D.WaterPurity == PurityFormat.Off && ctx.D.LiquidName == LiquidNameMode.Off || w.VolumeUl <= 0) return;
            w.PurityHidden = !ctx.CompositionKnown();
        }

        /// <summary>
        /// 讀物品的整數 tag：遊戲的 GameItem.ReadTagInt（TryGetTag：不配置記憶體，tag 不存在時回 0、不建；有這個 tag 但沒啟用時照樣回存的值）。
        /// 遊戲自己很多地方還是 GetTagReadonly(tag).GetInt()（每次 Clone 一個 TagState，tag 不存在時 TagSystem.GetTag 先建一個預設的、沒啟用的），
        /// 讀到的值一樣，所以 mod 讀數字都經過這裡。Rev13／14 沒有 ReadTagInt，1.8.1 以前包在不內聯的小方法裡、接 MissingMethodException 退回
        /// GetTagReadonly；預設分支也是 101 以後拿掉了。
        /// </summary>
        internal static int TagInt(GameItem item, string tag) => item.ReadTagInt(tag);

        /// <summary>
        /// 讀物品的字串 tag（1.6.0，DNA 資料碟的特性 id）：遊戲的 GameItem.ReadTagString（TryGetTag：不配置、tag 不存在時回 ""、不建）。
        /// null 一律回 ""。和 TagInt 一樣，1.8.1 以前的 Rev13／14 退路決定 528 拿掉。
        /// </summary>
        internal static string TagString(GameItem item, string tag) => item.ReadTagString(tag) ?? "";

        /// <summary>
        /// 讀物品的浮點數 tag（1.6.0 第 ② 段，魚的飢餓、健康、魚卵克數、長進身體的熱量）：遊戲的 GameItem.ReadTagFloat
        /// （TryGetTag：不配置、tag 不存在時回 0、不建）。和 TagInt 一樣，1.8.1 以前的 Rev13／14 退路（先看 IsTag 再 GetTagReadonly(tag).GetFloat()）
        /// 決定 528 拿掉；兩個只差在「有這個 tag 但沒啟用」時，魚的這幾個 tag 遊戲寫的時候一律 Enable，不會有這種情況。
        /// </summary>
        internal static float TagFloat(GameItem item, string tag) => item.ReadTagFloat(tag);

        // ── 1.6.0 物品頁的新資訊──

        /// <summary>DNA 資料碟的 tag（PlantGeneticsHelper；遊戲的 IsDisk 也看 DNA_DISK_TAG）。特性 id 是字串、次數是整數。</summary>
        const string DnaDiskTag = "DNA_DISK_TAG", DnaTraitTag = "DNA_DISK_TRAIT_STRING", DnaUsesTag = "DNA_DISK_USES_INT";
        /// <summary>螢光莓（WineHelper：只有螢光莓有 BERRY_TAG）的品級與哪一張圖（−1 時分未熟、過熟）。</summary>
        const string BerryTag = "BERRY_TAG", BerryConditionTag = "BERRY_CONDITION_INT", BerryVariantTag = "BERRY_VISUAL_VARIANT_INT";
        /// <summary>
        /// 酒瓶（WineHelper）的狀態、剩下的發酵量、酵母的力道、酒的分數（有它時遊戲提示框才寫剩幾天；發酵中的等級照它）、
        /// 放了合成酵母（開始發酵時打開；發酵中寫「假酒」）。WineTag 在上面。
        /// </summary>
        const string WineStateTag = "WINE_CONTAINER_STATE", WineRemainingTag = "FERMENTATION_TIME_REMAINING_INT", WineYeastTag = "WINE_YEAST_POWER_INT",
            WineScoreTag = "WINE_SCORE_INT", WineCounterfeitTag = "WINE_COUNTERFEIT_TAG";
        /// <summary>
        /// 酒瓶原料格裡的東西（WineHelper）：螢光莓（遊戲數原料看 WINE_INGREDIENT_TAG，不是 BERRY_TAG）、任何酵母（加 1 分）、
        /// 合成酵母（有它就不缺莓、分數固定）。
        /// </summary>
        const string WineIngredientTag = "WINE_INGREDIENT_TAG", WineYeastItemTag = "WINE_YEAST_TAG", WineIllegalYeastTag = "WINE_YEAST_ILLEGAL_TAG";
        /// <summary>用過的水質檢測試紙（WaterTestHelper.IS_SPENT）：留在盒子裡也不算還剩的。</summary>
        const string SpentTag = "IS_SPENT";

        /// <summary>只有一行或沒有（Rules 回 null）的資訊框。</summary>
        static List<Line> OneLine(Line? line) => line.HasValue ? new List<Line>(1) { line.Value } : null;

        /// <summary>
        /// DNA 資料碟：特性 id 用 TagString 讀（不配置），
        /// PlantTraitRegistry.Get 查（字典，不配置；空字串、登記裡找不到的回 null＝遊戲當空白碟，不畫）。名稱照語言快取（TraitName）。
        /// 次數照遊戲 GetDiskUses 的規則（有 DNA_DISK_USES_INT 時 Math.Max(1, 值)，沒有是 1），用 TagInt 讀：遊戲的 GetDiskUses、GetDiskRank 每次配置，不直接叫。
        /// 精準提取模組記住的特性不畫（它是模組，不是資料碟）。
        /// </summary>
        static List<Line> ReadDnaDisk(GameItem item, ReadContext ctx)
        {
            var trait = PlantTraitRegistry.Get(TagString(item, DnaTraitTag));
            if (trait == null) return null;
            int uses = item.IsTag(DnaUsesTag) ? System.Math.Max(1, TagInt(item, DnaUsesTag)) : 1;
            return Rules.DnaLines(ctx.S, TraitName(trait), trait.IsNegative, uses, ctx.D);
        }

        /// <summary>特性名稱的快取（PlantTrait → displayName）與它建的時候的遊戲語言。</summary>
        static readonly Dictionary<PlantTrait, string> _traitNames = new Dictionary<PlantTrait, string>();
        static string _traitNamesCode;

        /// <summary>
        /// 特性給玩家看的名稱（PlantTrait.displayName，跟著遊戲語言）：displayName 每次都重查字串表、組字串（產出那三種還要 string.Format），
        /// 所以照語言快取：遊戲的語系代碼變了整份清掉（24 種 × 語言）。用 PlantTrait 物件當 key：別的 mod 換掉同一個 id 的特性（PlantTraitRegistry.Add）時自然是新的一筆。
        /// 中文時繁中 mod 會把畫出來的字轉成繁體（資訊框與設定說明的 TMP 都經過它），這裡不用分。
        /// 「顯示DNA資料碟的特性」說明的例子也從這裡拿（ExampleTraitName）。
        /// </summary>
        internal static string TraitName(PlantTrait trait)
        {
            string code = GameState.LocaleCode();
            if (!string.Equals(code, _traitNamesCode, System.StringComparison.Ordinal))
            {
                _traitNames.Clear();
                _traitNamesCode = code;
            }
            if (_traitNames.TryGetValue(trait, out var name)) return name;
            name = trait.displayName;
            _traitNames[trait] = name;
            return name;
        }

        /// <summary>
        /// 「顯示DNA資料碟的特性」說明的 {0}（目前語言的一個特性名稱，例如 hardy 的「生命力頑強」）：Tips 不碰遊戲，
        /// ItemQuickInfoMod.Init 把這個交給 Tips.TraitExample。登記裡沒有 hardy（別的 mod 拿掉了）或出錯時回 null，Tips 改用英文的 Hardy。
        /// </summary>
        internal static string ExampleTraitName()
        {
            var trait = PlantTraitRegistry.Get(ExampleTraitId);
            return trait != null ? TraitName(trait) : null;
        }

        /// <summary>說明裡舉的特性（PlantTraitList 的 hardy：生命力頑強）。</summary>
        const string ExampleTraitId = "hardy";

        /// <summary>
        /// 酒瓶：狀態、發酵中的剩下的量與酵母（照遊戲提示框 WineHelper.CreateTooltip 讀的 tag），釀好時的預估價值。
        /// grade（選「價值和等級」）時發酵中另外讀分數的數字與合成酵母的 tag（開始發酵時就寫好、之後不會變），
        /// 只在發酵中讀，釀好的不讀（釀好時等級看瓶身）；選「價值」時不讀（只寫天數）。
        /// 不看水質掃描器（釀下去等級就定了，只是提前看）；不叫會 Clone 的 GetTagReadonly，也不叫用它的 WineHelper.GetWineQualityTier。
        /// 價值叫遊戲的 GameItem.GetCurrentValue()（和遊戲提示框的「預估價值」同一個數：特徵沒揭露時用表面值、含陳化、議價時跟著變），
        /// 它會讀 StoreStation.Instance 的事件清單。StoreStation.Instance 沒有實例時會自己建一個（不會是 null），所以照 mod 其他地方的做法
        /// 先看 PlayerStore.HasInstance（在遊戲裡）才叫；不在遊戲裡（照理看不到酒瓶）就不寫價值（HasValue 是 false）。
        /// 數字都用 TagInt 讀（不配置）。
        /// </summary>
        static WineInfo ReadWine(GameItem item, bool grade)
        {
            var w = new WineInfo { State = TagInt(item, WineStateTag) };
            if (w.State == Rules.WineFermenting)
            {
                w.HasScore = item.IsTag(WineScoreTag);
                w.Remaining = TagInt(item, WineRemainingTag);
                w.YeastPower = TagInt(item, WineYeastTag);
                if (grade)
                {
                    w.Score = TagInt(item, WineScoreTag);
                    w.Counterfeit = item.IsTag(WineCounterfeitTag);
                }
            }
            else if (w.State == Rules.WineFinished && PlayerStore.HasInstance)
            {
                w.Value = item.GetCurrentValue();
                w.HasValue = true;
            }
            return w;
        }

        /// <summary>
        /// 還沒開始發酵的酒瓶：照遊戲 WineHelper.TryStartFermentation、StartFermentation 讀的那幾樣，判斷與分數在 Rules.WinePrepLines。
        /// - 液體：照 ReadWater 一種一種 TagInt 讀（ReadWater 本身照遊戲提示框不收酒瓶，不動它），加總是全部液體、水另外記（水質的加分看水佔總量，不是主成分）。
        ///   沒有 LIQUID_CONTAINER_TAG 時照遊戲 GetCurrentCapacityML、GetWaterPurity 當 0（狀態 0 的瓶子照理都有）。
        /// - 原料格：MachineHelper.GetBodyStorage(瓶子, 0) 的 GameGridInventory（InitWineBottle 建的 6×2 格子），childItems 只讀一次（每次讀都複製一份清單）。
        ///   遊戲自己用 GraphUtils.FindAllChildrenType 走整棵樹、每次配置好幾個清單，這裡不用（每 0.25 秒對畫面上每個酒瓶叫一次）。拿不到格子就不畫。
        /// - tag 一律 IsTag／TagInt（不叫會 Clone 的 GetTagReadonly）。
        /// 只在真的要寫分數時才問成分看不看得到（ReadContext.CompositionKnown：沒勾「要求有水質掃描器」時不碰全店）。
        /// </summary>
        static List<Line> ReadWinePrep(GameItem item, ReadContext ctx)
        {
            if (!(MachineHelper.GetBodyStorage(item, 0) is GameGridInventory grid)) return null;
            var p = new WinePrepInfo { BaseScore = TagInt(item, WineScoreTag) };
            if (item.IsTag(LiquidTag))
            {
                var liquids = Liquid.Liquids;
                for (int i = 0; i < liquids.Count; i++)
                {
                    int part = TagInt(item, liquids[i].currentPart);
                    p.VolumeUl += part;
                    if (Rules.LiquidIndex(liquids[i].identifier) == 0) p.WaterUl += part;
                }
            }
            var items = grid.childItems;
            for (int i = 0; i < items.Count; i++)
            {
                var child = items[i];
                if (child == null) continue;
                p.HasItems = true;
                if (child.IsTag(WineIngredientTag))
                {
                    p.Berries++;
                    p.BerryScore += Rules.BerryWineScore(TagInt(child, BerryConditionTag));
                }
                if (child.IsTag(WineYeastItemTag)) p.Yeast = true;
                if (child.IsTag(WineIllegalYeastTag)) p.IllegalYeast = true;
            }
            if (Rules.WinePrepWritesScore(p, ctx.D.WinePrep)) p.ScoreHidden = !ctx.CompositionKnown();
            return Rules.WinePrepLines(ctx.S, p, ctx.D.WinePrep);
        }

        /// <summary>
        /// 藥瓶與種子包還剩幾個：
        /// MachineHelper.GetBodyStorage 對它們回 null（只認機器視窗的面板），所以直接拿物品自己的視窗（contentWindow，物品建立時就建好、關著也讀得到）
        /// 的 childElement（DirectoryUtils.CreateInventoryWindow 掛的 GameGridInventory）。PixelWindow、GameGridInventory 都是一般的 C# 類別（不是 Unity 物件）。
        /// - 剩幾個：childItems 的個數（每次新建清單，遊戲沒有不配置的公開讀法；只讀畫面上看得到的這幾種、0.25 秒一次）。單顆不能疊，一格一顆。
        ///   水質檢測試劑盒只算沒用過的試紙（IS_SPENT 的不算）。不快取：試紙在盒子裡用掉不經過物品進出（ItemMoves 抓不到）。
        /// - 格數：inventoryShape 裡 Get(x, y) == 0 的格子（建構時 SetDataFill(0).SetDataOutside(1)；遊戲自己數空格也這樣讀），
        ///   再照一顆佔幾格換成個數（SmallContainers.Capacity：試劑盒 20 格、試紙 1×2，放得下 10 張）。三種藥瓶與種子包是 9、試劑盒 10。
        /// 讀不到視窗或格子回 false（不畫）。
        /// </summary>
        static bool ItemsLeft(GameItem item, out int left, out int capacity)
        {
            left = capacity = 0;
            var window = item.contentWindow;
            if (window == null || !(window.childElement is GameGridInventory grid)) return false;
            var shape = grid.inventoryShape;
            if (shape == null) return false;
            for (int y = 0; y < shape.height; y++)
                for (int x = 0; x < shape.width; x++)
                    if (shape.Get(x, y) == 0) capacity++;
            capacity = SmallContainers.Capacity(item.identifier, capacity);
            bool skipSpent = SmallContainers.SkipsSpent(item.identifier);
            foreach (var child in grid.childItems)
                if (child != null && !(skipSpent && child.IsTag(SpentTag))) left++;
            return true;
        }

        /// <summary>
        /// 報廢機器：哪一處還沒打開（RuinedRules.SealedOf，照遊戲 HasUnopenedSection）、還有幾個零件沒拆（RuinedRules.CountsAsPart，
        /// 照遊戲 Deconstructor 挑零件的範圍與看的格子：外部一定看、內部要 REVEALED、暗格要 CACHE_REVEALED）。全用 tag 與格子 identifier 的字串讀，
        /// 不叫遊戲的報廢機器 Helper（101 才有的類別）。整台沒打開過時不找格子、不數（只寫「未打開」）。
        /// 卡名：數零件的同一圈裡，還上鎖的刷卡器讀 LOCK_ID（只看上面那幾個已經打開、看得到的格子；不讀機器的
        /// RUINED_CACHE_LOCK_STRING：那是暗格裡還沒看到的鎖，讀了會洩漏），記進位元遮罩、不多走一遍。放在拆解機裡的也照寫。
        /// 每 0.25 秒對畫面上看得到的報廢機器各叫一次：childItems 每次讀都複製一份清單，所以每格最多讀一次——內部格同一圈裡數零件、
        /// 也看還沒拆的檢修蓋板（暗格還封著的判斷）；內部還封著時內部格不讀（判斷用不到、零件也不算）。
        /// </summary>
        static List<Line> ReadRuined(GameItem item, Strings s)
        {
            bool populated = item.IsTag(RuinedRules.PopulatedTag);
            bool revealed = item.IsTag(RuinedRules.RevealedTag);
            bool cacheRevealed = item.IsTag(RuinedRules.CacheRevealedTag);
            int parts = 0, cards = 0;
            bool internalFound = false, panelLeft = false;
            if (populated)
            {
                try
                {
                    FindRuinedGrids(item, out var external, out var inner, out var cache);
                    internalFound = inner != null;
                    parts = CountRuinedParts(external, out _, ref cards);
                    if (revealed) parts += CountRuinedParts(inner, out panelLeft, ref cards);
                    if (cacheRevealed) parts += CountRuinedParts(cache, out _, ref cards);
                }
                finally { _ruinedStorage.Clear(); }
            }
            return RuinedRules.Lines(s, RuinedRules.SealedOf(populated, revealed, cacheRevealed, internalFound, panelLeft), parts, cards);
        }

        /// <summary>
        /// 壓塊機裡的壓塊：機器視窗（遊戲 CreateTool：MachineHelper.CreateMachineryWindow 包一個面板，裡面是 6×3 的格子）照報廢機器的
        /// FindRuinedGrids 走面板收格子，取第一個 GameGridInventory；不叫遊戲的 MaterialCompactorHelper（101 才有的類別）。
        /// 格子的直接子物品讀一次（childItems 每次複製一份清單）：有 COMPACTED_MATERIAL_TAG、identifier 是六種壓塊之一的照材料加總件數
        /// （TagInt 讀、照遊戲 GetCount 夾 1～20）與塊數，散裝的同種材料照種類數個數，算在重用的三個陣列（不配置）。
        /// 玩家自己的料斗跳過（壓塊機的格子沒掛 NO_HOPPER_INVENTORY_TAG，遊戲 HopperHelper.MayBypassGridRules 讓料斗不照 IsStoredByTool
        /// 也放得進來；它不是材料，只放料斗時寫「空」，和回收機的 FillRecycler、成品數的 OutputCount 一樣不算料斗；2026-12-13 只讀審查）。
        /// 其他認不得的東西（照理放不進去）只記有沒有。
        /// 視窗不是 MachineryPanelRow、找不到格子時不畫（回 null）。每 0.25 秒對畫面上看得到的壓塊機各叫一次，一台最多 18 格。
        /// </summary>
        static List<Line> ReadCompactor(GameItem item, Strings s)
        {
            GameGridInventory grid = null;
            try
            {
                var window = item.contentWindow;
                if (window == null || !(window.childElement is MachineryPanelRow row)) return null;
                var panels = row.Panels;
                _ruinedStorage.Clear();
                for (int i = 0; i < panels.Count; i++)
                {
                    var panel = panels[i];
                    if (panel != null) panel.CollectStorage(_ruinedStorage);
                }
                for (int i = 0; i < _ruinedStorage.Count && grid == null; i++)
                    grid = _ruinedStorage[i] as GameGridInventory;
            }
            finally { _ruinedStorage.Clear(); }
            if (grid == null) return null;
            System.Array.Clear(_compactorUnits, 0, CompactorRules.MaterialCount);
            System.Array.Clear(_compactorBlocks, 0, CompactorRules.MaterialCount);
            System.Array.Clear(_compactorLoose, 0, CompactorRules.MaterialCount);
            bool other = false;
            foreach (var child in grid.childItems)
            {
                if (child == null || HopperHelper.IsHopper(child)) continue;
                int m = CompactorRules.MaterialOf(child.identifier);
                if (m < 0 || !child.IsTag(MachineLogic.CompactedTag))
                {
                    int loose = CompactorRules.LooseOf(child.identifier);
                    if (loose >= 0) _compactorLoose[loose]++;
                    else other = true;
                    continue;
                }
                _compactorUnits[m] += MachineLogic.CompactedCount(TagInt(child, MachineLogic.CompactedCountTag));
                _compactorBlocks[m]++;
            }
            return CompactorRules.Lines(s, _compactorUnits, _compactorBlocks, _compactorLoose, other);
        }

        /// <summary>ReadCompactor 每種材料的壓塊件數、塊數與散裝的個數（重用，不每次配置；每次讀先清成 0）。</summary>
        static readonly int[] _compactorUnits = new int[CompactorRules.MaterialCount], _compactorBlocks = new int[CompactorRules.MaterialCount],
            _compactorLoose = new int[CompactorRules.MaterialCount];

        /// <summary>FindRuinedGrids、ReadCompactor 收格子用的清單（重用，不每次配置；用完就清掉，不留遊戲物件的參照）。</summary>
        static readonly List<GraphNodeStorage> _ruinedStorage = new List<GraphNodeStorage>(4);

        /// <summary>
        /// 報廢機器視窗裡的三個格子（identifier 是 rm_external_grid、rm_internal_grid、rm_cache_grid 的 GameGridInventory；找不到的是 null）。
        /// 遊戲自己用 GraphUtils.FindAllChildrenType&lt;GameGridInventory&gt;(機器) 找（每次走整棵子樹、新建清單，機器裡的物品與它們的視窗也走），
        /// 這裡改走機器視窗的面板：物品的 contentWindow（建立時就建好、關著也讀得到）的 childElement 是 MachineryPanelRow（遊戲 CreateMachineryWindow 建的），
        /// 它的 Panels（唯讀清單，不配置；用索引走，不用 foreach 免得介面的列舉器裝箱）每個面板 CollectStorage 把包在 MachineryIntake 裡的格子收進
        /// 重用的清單（遊戲的 MachineryPanelRow.children 也是這樣收，只是每次 new 一個清單）。三個 panel 照遊戲依序是外部、內部、暗格，
        /// 但一律比 identifier，不靠順序。視窗不是 MachineryPanelRow（遊戲改了做法、別的 mod 的東西）時三個都 null：「未開」照樣看 tag 判斷
        /// （內部格找不到算都打開了，和遊戲一樣），零件數是 0。
        /// </summary>
        static void FindRuinedGrids(GameItem item, out GameGridInventory external, out GameGridInventory inner, out GameGridInventory cache)
        {
            external = inner = cache = null;
            var window = item.contentWindow;
            if (window == null || !(window.childElement is MachineryPanelRow row)) return;
            var panels = row.Panels;
            _ruinedStorage.Clear();
            for (int i = 0; i < panels.Count; i++)
            {
                var panel = panels[i];
                if (panel != null) panel.CollectStorage(_ruinedStorage);
            }
            for (int i = 0; i < _ruinedStorage.Count; i++)
            {
                if (!(_ruinedStorage[i] is GameGridInventory grid)) continue;
                string id = grid.identifier;
                if (id == RuinedRules.ExternalGridId) external ??= grid;
                else if (id == RuinedRules.InternalGridId) inner ??= grid;
                else if (id == RuinedRules.CacheGridId) cache ??= grid;
            }
        }

        /// <summary>
        /// 一個格子裡還沒拆的零件數（只看直接子物品；一件算 1 個、不看堆疊數量，RuinedRules.CountsAsPart）。accessPanelLeft＝裡面有還沒拆的檢修蓋板
        /// （RUINED_ACCESS_PANEL_TAG、沒有 RUINED_REMOVED_TAG：遊戲 HasUnopenedSection 對內部格的判斷）。格子是 null 時 0。
        /// 刷卡器上鎖照遊戲 IsLockedSwiper 讀 LOCK_STATUS 的 bool（ReadTagBool：走 TryGetTag、不複製 TagState；只支援 101-Rev2 以後，直接用）。
        /// 上鎖的刷卡器另外讀 LOCK_ID（TagString：不配置），要哪張卡加進 cards（RuinedRules.AddCard 的位元遮罩）。
        /// </summary>
        static int CountRuinedParts(GameGridInventory grid, out bool accessPanelLeft, ref int cards)
        {
            accessPanelLeft = false;
            if (grid == null) return 0;
            int n = 0;
            foreach (var child in grid.childItems)
            {
                if (child == null) continue;
                bool removed = child.IsTag(RuinedRules.RemovedTag);
                if (!removed && child.IsTag(RuinedRules.AccessPanelTag)) accessPanelLeft = true;
                bool component = child.IsTag(RuinedRules.ComponentTag);
                // 不是零件的（戰利品、模組、電池）和已拆的，後面兩個 tag 都用不到，不讀
                bool live = component && !removed;
                bool reinforced = live && child.IsTag(RuinedRules.ReinforcedTag);
                bool swiper = live && !reinforced && child.IsTag(RuinedRules.CardSwiperTag);
                bool locked = swiper && child.ReadTagBool(RuinedRules.LockStatusTag);
                if (locked) cards = RuinedRules.AddCard(cards, RuinedRules.CardOf(TagString(child, RuinedRules.LockIdTag)));
                if (RuinedRules.CountsAsPart(component, removed, reinforced, swiper, locked)) n++;
            }
            return n;
        }

        /// <summary>
        /// 自製反應爐（makeshift_reactor）：照遊戲提示框 ReactorHelper.CreateTooltip 用的方法讀完好度與上限、今晚會不會爆炸、
        /// 存的電與上限（提示框每台都寫存電那行，這裡也一律讀）。都是 public 的唯讀方法。
        /// 存電（ReactorHelper.GetEnergy、GetMaxEnergy）1.8.1 以前包在不內聯的小方法裡、接 MissingMemberException（Rev13／14 沒有），決定 528 拿掉。
        /// </summary>
        static ReactorInfo ReadReactor(GameItem item) => new ReactorInfo
        {
            Explodes = ReactorHelper.WillExplodeNextNight(item),
            Integrity = ReactorHelper.GetIntegrity(item),
            MaxIntegrity = ReactorHelper.GetMaxIntegrity(item),
            Energy = ReactorHelper.GetEnergy(item),
            MaxEnergy = ReactorHelper.GetMaxEnergy(item),
        };

        /// <summary>
        /// 反應爐的狀態圖示：「顯示反應爐」開著（ctx.Reactor）、是自己的（客人的東西不畫圖示）、今晚會爆炸時 ⚠，其他都不畫。
        /// 畫不畫、位置、底色照狀態圖示的設定（Runner 照 IconSettings.Visible 套「顯示警告圖示」）。
        /// </summary>
        static ItemStatus ReactorStatus(GameItem item, ReadContext ctx) =>
            ctx.Icons && ctx.Reactor && GeneralHelper.IsItemOwned(item) && ReactorHelper.WillExplodeNextNight(item)
                ? new ItemStatus(StatusIcon.Warning, false) : default;
    }

    /// <summary>
    /// 一輪重算共用的東西：字串、開關、這一輪要不要算狀態圖示與它的設定，和全店快照（決定 149：「今晚會跑的機器」的清單、今晚的充電表、
    /// 箱子裡的機器的狀態）。
    /// 快照第一次用到時才向 StoreSnapshot 拿（必要時重建），這一輪之後都用同一份。
    /// </summary>
    sealed class ReadContext
    {
        public Strings S;
        public Display D;
        /// <summary>
        /// 這一輪要算狀態圖示：狀態圖示不是 Off、三個開關至少開一個（按鍵的完整資訊），或 Always 的常駐那條路。
        /// 開著時 MachineRules 照樣讀判斷要的事實與輸出區的成品數，不管原因、進度、成品數、收支的開關。
        /// </summary>
        public bool Icons;
        /// <summary>
        /// 這一輪用的全店資料（StoreScan）：第一次問 RunsTonight、ChargeOf 或 BoxOf 時向 StoreSnapshot.Get 拿快照，之後這一輪都用它；
        /// 畫面上沒有機器、電池、箱子的那一輪一直是 null，不檢查也不重建（箱子上的圖示不顯示時，箱子也不問）。StoreScan.Build 讀全店機器的狀態時直接給它自己那一份（不去拿快照）。
        /// </summary>
        public StoreScan Scan;
        /// <summary>這一輪拿快照時重建了（Runner 把重建的那份交給 Perf 量全店的時間）。</summary>
        public bool ScanRebuilt;
        /// <summary>
        /// 這一輪狀態圖示的設定（箱子上的圖示照它的三個開關與下拉換算）。null＝不畫箱子上的圖示：StoreScan.Build 讀全店機器的狀態時是 null
        /// （只讀機器，用不到）。
        /// </summary>
        public IconSettings IconSet;
        /// <summary>
        /// 剛讀的那個物品是箱子、狀態是照箱子表換算的時候，機器那一邊一共幾台（BoxSummary.MachineSideCount）與動物那一邊幾個（BoxSummary.Animals，
        /// 分開數）；不是箱子都是 0。ItemReader.Read、ReadStatus 每個物品先清成 0，
        /// Runner 拿來寫除錯 log（「箱子，機器 3 台、動物 2 個」「其中箱子 B 組」；兩個加起來大於 0＝是箱子）。
        /// </summary>
        public int BoxMachines, BoxAnimals;
        /// <summary>
        /// 「水培礦物質範圍警告」：開著時 MachineRules 讀水耕機的礦物質（資訊框的橘字、狀態圖示的 ⚠）；決定 636 起再加上掃描器頁兩格的條件，
        /// MachineRules 一律經過 MineralShown 問，不直接看這個欄位。
        /// 完整資訊、常駐的圖示、全店快照讀全店機器的狀態（StoreScan.Build，全店核對也是它）都照 Settings 給，箱子上的圖示才會跟著。
        /// </summary>
        public bool MineralWarning;
        /// <summary>剛讀的那個物品是水耕機時讀到的礦物質（除錯 log 用，Rules.MineralNote）；ItemReader.Read、ReadStatus 每個物品先清掉。</summary>
        public MineralCheck Mineral;
        /// <summary>
        /// 「顯示反應爐」：管自製反應爐的三行（今晚爆炸、完好度、存的電）和今晚爆炸的 ⚠。常駐的圖示那條路的 Display 是全關的一份，
        /// 所以和 MineralWarning 一樣另外給（完整資訊、常駐的圖示都照 Settings）。
        /// </summary>
        public bool Reactor;
        /// <summary>
        /// 「顯示心智重編程器」（1.8.0 第 ② 段）：管心智重編程器的行（充能、剩幾天）和用得上時的 ✓。常駐的圖示那條路的 Display 是全關的一份，
        /// 所以和 Reactor 一樣另外給（完整資訊、常駐的圖示都照 Settings）。全店快照（StoreScan.Build）不給：箱子存的是原始的台數，
        /// 畫的時候由 IconSettings.MindReprogrammer 套（StoreScan 直接叫 Facts，不經過 ItemReader.OtherStatus）。
        /// </summary>
        public bool MindReprogrammer;
        /// <summary>
        /// 「忽略沒裝電池的冰箱」：開著時電池槽空著的冰箱沒有原因、沒有狀態圖示（MachineLogic.Judge）。和 MineralWarning 一樣，
        /// 完整資訊、常駐的圖示、全店快照讀全店機器的狀態（StoreScan.Build，全店核對也是它）都照 Settings 給，箱子上的圖示才會跟著。
        /// </summary>
        public bool IgnoreFridgesWithoutBattery;
        /// <summary>
        /// 「水分收集器裝滿才打勾」（1.8.0）：開著時水分收集器只在容器滿了才 ✓（MachineLogic.Status）。和 IgnoreFridgesWithoutBattery 一樣，
        /// 完整資訊、常駐的圖示、全店快照（StoreScan.Build）三個建 ReadContext 的地方都照 Settings 給，箱子上的 ✓ 才會跟著。
        /// </summary>
        public bool MoistureFarmFullOnly;
        /// <summary>
        /// 「顯示生病的老鼠」「顯示朊病毒病」（1.6.0 第 ③ 段）：生病、朊病毒病當不當 ⚠（Warning 才畫）。常駐的圖示那條路的 Display 是全關的一份，
        /// 所以和 IgnoreFridgesWithoutBattery 一樣，完整資訊、常駐的圖示、全店快照（StoreScan.Build）三個建 ReadContext 的地方都照 Settings 給：
        /// 老鼠自己身上、箱子上的 ⚠ 三條路的判斷一樣。資訊框的字照 Display 的同名兩個（完整資訊那條路兩份一樣）。
        /// </summary>
        public RatAlertMode RatDisease, RatPrion;
        /// <summary>
        /// 「顯示飼料」（1.6.0 第 ④ 段）：循環水養殖系統、動物籠的飼料 ⚠ 畫不畫（不是不顯示才畫）。常駐的圖示那條路的 Display 是全關的一份，
        /// 所以和 RatPrion 一樣，完整資訊、常駐的圖示、全店快照（StoreScan.Build）三個建 ReadContext 的地方都照 Settings 給。資訊框的字照 Display.Feed
        /// （完整資訊那條路兩份一樣）。
        /// </summary>
        public FeedMode Feed;
        /// <summary>
        /// 掃描器頁的「要求有水質掃描器」「要求有植物分析儀」（預設關）：除了資訊框的字，也管淨水器、蒸發器靠成分判斷的原因（💤 ✓）與水耕機的 ⚠，
        /// 所以和 MineralWarning 一樣，完整資訊、常駐的圖示、全店快照（StoreScan.Build）三個建 ReadContext 的地方都照 Settings 給，箱子上的圖示才會跟著。
        /// 「要求有成分光譜儀」「要求有基因掃描器」只管資訊框的字，在 Display。
        /// </summary>
        public bool RequireAquaScan, RequirePlantAnalyser;

        /// <summary>
        /// 店裡擁有哪幾種掃描器（StoreScan.Scanners：全店清單第一次問到才掃、存在快照裡）。ask 是 false（勾選沒開、或已經確定不用問）時回 None、
        /// 不碰全店；要問時第一次才向 StoreSnapshot 拿快照（和 RunsTonight 同一份，一輪最多重建一次），之後這一輪都用記下的值。
        /// 結果交給 ScannerRules 的純函式（它們在不用問的情況下不看 owned）。StoreScan.Build 讀全店機器時 Scan 就是正在建的那份，用它自己的清單。
        /// </summary>
        internal ScannerSet ScannersIf(bool ask)
        {
            if (!ask) return ScannerSet.None;
            if (!_scanners.HasValue) _scanners = Snapshot().Scanners;
            return _scanners.Value;
        }

        ScannerSet? _scanners;

        /// <summary>
        /// 液體的成分看得到嗎（「要求有水質掃描器」那格，ScannerRules.CompositionKnown）：沒勾一律看得到（不碰全店）；勾著時要有水質掃描器或成分光譜儀。
        /// 看不到時純度那行不寫（ItemReader.HidePurity），淨水器、蒸發器靠成分判斷的原因也不判斷（MachineRules.Fill → MachineFacts.CompositionUnknown）。
        /// </summary>
        internal bool CompositionKnown() => ScannerRules.CompositionKnown(RequireAquaScan, ScannersIf(RequireAquaScan));

        /// <summary>
        /// 水培礦物質範圍警告這一輪作不作用（ScannerRules.MineralShown）：「水培礦物質範圍警告」開著，而且掃描器頁的兩格各管一半
        /// （植物分析儀：種子的最佳養分濃度；水質掃描器或成分光譜儀：水的礦物質比例）。警告關著、兩格都沒勾時不碰全店。MachineRules 讀水耕機的礦物質前問。
        /// </summary>
        internal bool MineralShown() =>
            ScannerRules.MineralShown(MineralWarning, RequirePlantAnalyser, RequireAquaScan, ScannersIf(MineralWarning && (RequirePlantAnalyser || RequireAquaScan)));

        /// <summary>
        /// 這一輪算過的飼料的一群（FeedReader：魚缸的格子、老鼠的格子），宿主與它的分配器共用、一群一輪只算一次。第一次用到時才建（4 格，不夠再加倍）；
        /// 這一輪結束就丟了，不留遊戲物件的參照。
        /// </summary>
        GameInventory[] _feedKey;
        FeedOutcome[] _feed;
        int _feedCount;

        /// <summary>
        /// 這一群這一輪算過了（照格子 ReferenceEquals 找，線性找就好：一輪裡的格子很少）：full＝要照 100 晚算的（熱量那行）；這一輪只算了今晚的
        /// （只要原因、⚠）不算數，呼叫端重算後 RememberFeed 換掉。
        /// </summary>
        internal bool FeedOf(GameInventory key, bool full, out FeedOutcome outcome)
        {
            for (int i = 0; i < _feedCount; i++)
                if (ReferenceEquals(_feedKey[i], key))
                {
                    outcome = _feed[i];
                    return outcome.Full || !full;
                }
            outcome = default;
            return false;
        }

        /// <summary>記下這一群這一輪的結果（已經有了就換掉：只算了今晚的換成照 100 晚算的）。</summary>
        internal void RememberFeed(GameInventory key, FeedOutcome outcome)
        {
            for (int i = 0; i < _feedCount; i++)
                if (ReferenceEquals(_feedKey[i], key))
                {
                    _feed[i] = outcome;
                    return;
                }
            if (_feedKey == null)
            {
                _feedKey = new GameInventory[4];
                _feed = new FeedOutcome[4];
            }
            else if (_feedCount == _feedKey.Length)
            {
                System.Array.Resize(ref _feedKey, _feedCount * 2);
                System.Array.Resize(ref _feed, _feedCount * 2);
            }
            _feedKey[_feedCount] = key;
            _feed[_feedCount++] = outcome;
        }

        /// <summary>這一輪算過擁擠等級的格子（CrowdOf）：第一次用到時才建（4 格，不夠再加倍）；這一輪結束就丟了，不留遊戲物件的參照。</summary>
        GameInventory[] _crowdInv;
        int[] _crowdLevel;
        int _crowdCount;

        /// <summary>
        /// 這個格子的擁擠等級（1.6.0 第 ③ 段，決定 285、289：遊戲 HusbandryHelper.GetAnimalOvercrowdingLevel，每次走一遍 childItems（新建清單）、
        /// 每隻叫 GetItemSize），照格子一輪只算一次、同格子的老鼠共用（一籠最多約 40 隻）。不是格子型的（格槽：捕鼠夾）照遊戲一律 0、不算也不記。
        /// 照 ReferenceEquals 比；一輪裡的格子很少，線性找就好（照 ParentOf）。
        /// </summary>
        internal int CrowdOf(GameInventory inv)
        {
            if (!(inv is GameGridInventory)) return 0;
            for (int i = 0; i < _crowdCount; i++)
                if (ReferenceEquals(_crowdInv[i], inv)) return _crowdLevel[i];
            int level = HusbandryHelper.GetAnimalOvercrowdingLevel(inv);
            if (_crowdInv == null)
            {
                _crowdInv = new GameInventory[4];
                _crowdLevel = new int[4];
            }
            else if (_crowdCount == _crowdInv.Length)
            {
                System.Array.Resize(ref _crowdInv, _crowdCount * 2);
                System.Array.Resize(ref _crowdLevel, _crowdCount * 2);
            }
            _crowdInv[_crowdCount] = inv;
            _crowdLevel[_crowdCount++] = level;
            return level;
        }

        /// <summary>
        /// 這一輪讀過的魚缸（1.6.0 第 ② 段：FishReader.TankOf、SeedTank）：每台養殖系統的整缸事實一輪只算一次，缸裡每隻魚共用。
        /// 第一次有魚時才建（4 格，不夠再加倍）；這一輪結束 ReadContext 就丟了，不留遊戲物件的參照。
        /// </summary>
        internal TankSlot[] Tanks;
        internal int TankCount;

        /// <summary>
        /// 這一輪找過的「格子往上的第一個物品」（ParentOf）：缸外的魚找自己在不在飼料分配器、全店快照找魚裝在哪個箱子。
        /// 第一次用到時才建（4 格，不夠再加倍）；這一輪結束就丟了，不留遊戲物件的參照。
        /// </summary>
        GameInventory[] _parentInv;
        GameItem[] _parentItem;
        int _parentCount;

        /// <summary>
        /// 這個格子往上找到的第一個物品（遊戲的 GameInventory.GetParentItem），照格子一輪只找一次：遊戲的 GetParentItem 走 FindParentsType，
        /// 每次建 HashSet、Queue、List 和 lambda，常駐那條路每 0.25 秒對畫面上每隻缸外的魚都要問；同一個背包裡的好幾隻魚共用一次。
        /// 格子是 null 回 null。找不到（null）也記下。照 ReferenceEquals 比（不走 Unity 的 ==）；一輪裡的格子很少，線性找就好。
        /// </summary>
        internal GameItem ParentOf(GameInventory inv)
        {
            if (inv == null) return null;
            for (int i = 0; i < _parentCount; i++)
                if (ReferenceEquals(_parentInv[i], inv)) return _parentItem[i];
            var parent = inv.GetParentItem();
            if (_parentInv == null)
            {
                _parentInv = new GameInventory[4];
                _parentItem = new GameItem[4];
            }
            else if (_parentCount == _parentInv.Length)
            {
                System.Array.Resize(ref _parentInv, _parentCount * 2);
                System.Array.Resize(ref _parentItem, _parentCount * 2);
            }
            _parentInv[_parentCount] = inv;
            _parentItem[_parentCount++] = parent;
            return parent;
        }

        /// <summary>這一輪讀過的格子的物品清單（ItemsOf）：第一次用到時才建（4 格，不夠再加倍）；這一輪結束就丟了，不留遊戲物件的參照。</summary>
        GameInventory[] _itemsInv;
        List<GameItem>[] _items;
        int _itemsCount;

        /// <summary>
        /// 這個格子的 childItems（遊戲每次新建一份清單），照格子一輪只拿一次（1.6.0 第 ④ 段審查後）：循環水養殖系統的缸，整缸的事實（FishReader.ComputeTank）、
        /// 合併缸裡的魚（MachineRules.WithFish）、飼料（FeedReader.Tank）都要走一遍，同一缸每 0.25 秒本來要複製三次；老鼠的格子（FeedReader.Rats）也走這裡。
        /// 拿到的清單是遊戲新建的那一份，只在這一輪裡讀、不改。照 ReferenceEquals 比；一輪裡的格子很少，線性找就好（照 ParentOf）。格子是 null 回空的清單。
        /// </summary>
        internal List<GameItem> ItemsOf(GameInventory inv)
        {
            if (inv == null) return _noItems;
            for (int i = 0; i < _itemsCount; i++)
                if (ReferenceEquals(_itemsInv[i], inv)) return _items[i];
            var list = inv.childItems ?? _noItems;
            if (_itemsInv == null)
            {
                _itemsInv = new GameInventory[4];
                _items = new List<GameItem>[4];
            }
            else if (_itemsCount == _itemsInv.Length)
            {
                System.Array.Resize(ref _itemsInv, _itemsCount * 2);
                System.Array.Resize(ref _items, _itemsCount * 2);
            }
            _itemsInv[_itemsCount] = inv;
            _items[_itemsCount++] = list;
            return list;
        }

        static readonly List<GameItem> _noItems = new List<GameItem>();

        /// <summary>這一輪重建的快照；沒重建（直接用現在那份、或沒用到全店）是 null。</summary>
        internal StoreScan Rebuilt => ScanRebuilt ? Scan : null;

        /// <summary>遊戲每晚會跑這台機器（StoreScan.RunsTonight）。</summary>
        internal bool RunsTonight(GameItem machine) => Snapshot().RunsTonight(machine);

        /// <summary>這顆電池今晚會充進多少（StoreScan.ChargeOf）。</summary>
        internal TonightCharge ChargeOf(GameItem battery) => Snapshot().ChargeOf(battery);

        /// <summary>
        /// 全店清單裡有沒有垃圾場藏匿處（StoreScan.StashInStore）：false 時電池槽裡的電流轉換器、幻影投影機不叫 HiddenStashHelper.IsInStash
        /// （它往上走父節點、每一層都 new 清單），直接當作不在藏匿處。和 RunsTonight、ChargeOf 同一份快照，一輪最多重建一次；只對那兩種問。
        /// </summary>
        internal bool StashInStore => Snapshot().StashInStore;

        /// <summary>
        /// 這個箱子裡的機器的狀態（StoreScan.BoxOf）：和 RunsTonight、ChargeOf 同一份快照，一輪最多重建一次。
        /// 這一輪第一次問到時記下用到了箱子（UsedBoxes：Runner 照它猜下一輪要不要先更新箱子），
        /// 箱子那兩段太舊（2 秒）或沒建就當場重算（StoreSnapshot.RefreshBoxesIfStale，BoxesUpdated）。
        /// </summary>
        internal bool BoxOf(GameItem box, out BoxSummary summary)
        {
            var s = Snapshot();
            if (!UsedBoxes)
            {
                UsedBoxes = true;
                BoxesUpdated = StoreSnapshot.RefreshBoxesIfStale(s);
            }
            return s.BoxOf(box, out summary);
        }

        /// <summary>這一輪問過箱子（BoxOf）：Runner 記下來，下一輪照它猜要不要在前一幀先更新箱子。</summary>
        internal bool UsedBoxes;
        /// <summary>這一輪問箱子時當場更新了箱子那兩段（Runner 把那份的時間交給 Perf）。</summary>
        internal bool BoxesUpdated;

        /// <summary>這一輪用到了全店（問過 RunsTonight、ChargeOf、BoxOf、SeedOf、電流轉換器、卡帶的「已有」HaveCassette 或掃描器 ScannersIf）：Runner 照它猜下一輪要不要在前一幀先重建。</summary>
        internal bool UsedStore => Scan != null;

        /// <summary>
        /// 水耕機裡這顆種子的最佳範圍與每輪用水量（StoreScan.SeedOf，存在快照裡、不每輪配置）：和 RunsTonight、ChargeOf 同一份快照，一輪最多重建一次。
        /// StoreScan.Build 讀全店機器時 Scan 就是正在建的那份，用它自己的表。
        /// </summary>
        internal SeedStats SeedOf(GameItem seed) => Snapshot().SeedOf(seed);

        /// <summary>
        /// 店裡有沒有同一首算「已有」（1.8.0 第 ② 段，StoreScan.HasCassette：全店自己的卡帶第一次問到才數、存在快照裡）：
        /// 只有客人賣的卡帶才問（CassetteRules.AsksHaveOne）。和 RunsTonight、ChargeOf 同一份快照，一輪最多重建一次。
        /// 播放器兩格的放進拿出、買下客人的卡帶會讓快照重建（物品進出、擁有權的攔截）。
        /// </summary>
        internal bool HaveCassette(int track, CassetteCondition condition, CassetteHaveMode mode) =>
            Snapshot().HasCassette(track, condition, mode);

        /// <summary>
        /// 店裡有沒有同一種晶片算「已有」（1.11.0 第二段，StoreScan.HasChip：全店自己的晶片第一次問到才收集、存在快照裡）：
        /// 只有不是自己的晶片才問（FirearmRules.AsksHaveOne）。和 RunsTonight、ChargeOf 同一份快照，一輪最多重建一次。
        /// </summary>
        internal bool HaveChip(string identifier, ChipHaveMode mode) => Snapshot().HasChip(identifier, mode);

        /// <summary>
        /// 這件自己的贓物今晚被再包裝機降多少熱度（StoreScan.HeatDropOf：表存在快照裡、第一次問到才建）：和 RunsTonight、ChargeOf 同一份快照，
        /// 一輪最多重建一次。只有「顯示贓物熱度」開著、自己的贓物才問（ItemReader.ReadExtras），客人的東西不碰全店。
        /// </summary>
        internal int HeatDropOf(GameItem item) => Snapshot().HeatDropOf(item, this);

        /// <summary>
        /// 電流轉換器的服務今晚會不會啟用（判斷在 Rules.ConverterServiceTonight，照打烊時遊戲 UpdateServiceCost 的結果）：
        /// 介紹過的照現在的勾選；還沒介紹過的（剛買第一顆的那天）看店裡有沒有自己的轉換器，這一步才要全店（StoreScan.HasOwnConverter，
        /// 和 RunsTonight 同一份快照）。一輪只算一次（每台接轉換器的機器都問）。沒有店（不在店鋪畫面）或沒有這個服務時不啟用。
        /// </summary>
        internal bool ConverterServiceTonight()
        {
            if (_converterService.HasValue) return _converterService.Value;
            bool on = false;
            var service = PlayerStore.HasInstance ? StoreService.GetCurrentConverterService() : null;
            if (service != null)
                on = Rules.ConverterServiceTonight(true, service.introduced, service.isUsing, !service.introduced && Snapshot().HasOwnConverter);
            _converterService = on;
            return on;
        }

        bool? _converterService;

        StoreScan Snapshot()
        {
            if (Scan == null) Scan = StoreSnapshot.Get(out ScanRebuilt);
            return Scan;
        }
    }
}
