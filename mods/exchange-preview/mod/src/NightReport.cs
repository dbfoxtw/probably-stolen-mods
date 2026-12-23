using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace ProbablyStolenExchangePreview
{
    /// <summary>
    /// 功能 5：夜間報告寫交易所留下了什麼，以及記下交易所換來的東西（結束一天的提醒用）。
    ///
    /// 晚上（PlayerStore.EndNight）：
    /// - ModHook.OnHandlingNightlyServicesEarly：開始記錄（除錯模式順便寫下預測）。
    /// - ExchangeBarter.Accept 前後（100），與遊戲 101 起的 ExchangeBarter.TryAccept 前後（101 的交易所跑兩輪、102 起一輪；巢狀的只記最外層，見 Enter／Exit）：
    ///   記下收走的東西、產出（前後 itemsBuffer 多出來的）、黑市聲望的變化；這筆的次數沒減少（沒成交）就丟掉。
    /// - ExchangeManager.TransferBuffer 之前：itemsBuffer 裡不是任何一筆產出的，是遊戲在交換之外另外送的（AddExtras），報告照樣列。
    /// - ExchangeManager.TransferBuffer 前後：把產出放進垃圾桶（GraphUtils.TryAcceptAllOrDestroy）。能疊就疊到垃圾桶裡同種東西上
    ///   （產出本身數量歸零、不在垃圾桶裡，但東西其實放進去了），放不下的才由 GraphUtils.DestroyIfUnplaced 銷毀。
    ///   所以放之前記下垃圾桶裡已有的編號、攔 DestroyIfUnplaced 記下真的被銷毀的（數量還大於 0 的）。
    /// - ModHook.OnHandlingNightlyServicesLate：清潔服務跑完了，組成報告那一行；放完後新出現的編號就是交易所換來的，記進 mod 自己的資料。
    ///   資料檔等遊戲這晚的存檔寫成才寫（ExchangePreviewMod.OnGameSaved）；遊戲沒有存檔通知時（101-Rev5 以前）馬上寫。
    /// 早上（StartOfDayUIManager.InitPanel）：排畫面之前把那一行插進遊戲的 nightLogs，接在「店面已被打掃乾淨」後面；排好就拿掉。
    /// 遊戲 102-Rev2 起把顯示的報告抄一份進 shownNightLogs、白天存檔時寫進存檔，不拿掉的話那一行會跟著進存檔。
    /// 讀白天的存檔（StartOfDayUIManager.RestoreShownReport，102-Rev2 起）：遊戲照 shownNightLogs 再畫一次報告，畫之前從資料檔補回那一行、畫完拿掉。
    /// 攔截在 Patches.cs；ModHook 的事件在 Init 時訂閱（Subscribe）、OnDisable 時取消（結束遊戲、或遊戲在執行中停用這個 mod）。
    /// </summary>
    static class NightReport
    {
        static bool _capturing, _subscribed;
        static List<NightDeal> _deals = new List<NightDeal>();
        static readonly List<(NightDeal deal, GameItem item, string name)> _outputs = new List<(NightDeal, GameItem, string)>();
        static NightDeal _cur;
        static int _bufBefore;
        static double _repBefore;
        static List<string> _predicted;
        /// <summary>TransferBuffer 之前垃圾桶裡已有的物品編號（null＝沒攔到 TransferBuffer）。</summary>
        static HashSet<int> _beforeTransfer;
        static bool _inTransfer;
        /// <summary>放不進垃圾桶、被 DestroyIfUnplaced 銷毀的產出（數量還大於 0 的）。GameItem 沒有覆寫 Equals，比的是物件本身。</summary>
        static readonly HashSet<GameItem> _destroyed = new HashSet<GameItem>();

        /// <summary>訂閱 ModHook 的夜間服務與讀檔事件（Init 時）。</summary>
        internal static void Subscribe()
        {
            if (_subscribed) return;
            ModHook.OnHandlingNightlyServicesEarly += OnNightEarly;
            ModHook.OnHandlingNightlyServicesLate += OnNightLate;
            ModHook.OnGameLoadedLate += OnGameLoaded;
            _subscribed = true;
        }

        /// <summary>取消訂閱（OnDisable：結束遊戲、或遊戲在執行中停用這個 mod）。</summary>
        internal static void Unsubscribe()
        {
            if (!_subscribed) return;
            ModHook.OnHandlingNightlyServicesEarly -= OnNightEarly;
            ModHook.OnHandlingNightlyServicesLate -= OnNightLate;
            ModHook.OnGameLoadedLate -= OnGameLoaded;
            _subscribed = false;
        }

        // ── 以下都由遊戲那邊呼叫（事件與攔截），例外不能丟回去 ──

        static void OnGameLoaded()
        {
            if (!ExchangePreviewMod.Ready) return;
            try { ExchangePreviewMod.OnGameLoaded(); }
            catch (Exception e) { ExchangePreviewMod.Log.Error($"讀檔後的處理出錯：{e}"); }
        }

        static void OnNightEarly()
        {
            if (!ExchangePreviewMod.Ready) return;
            try
            {
                _capturing = true;
                _deals = new List<NightDeal>();
                _outputs.Clear();
                _cur = null;
                _curBarter = null;
                _depth = 0;
                _predicted = null;
                _beforeTransfer = null;
                _inTransfer = false;
                _destroyed.Clear();
                if (!ExchangePreviewMod.Debug) return;
                var st = ExchangeReader.ReadState();
                // Simulate 自己讀地下交易所加次的次數：有它時同一筆成交幾次就列幾次，順序照它的（促銷先、常駐後），和 [實際] 一筆一筆對
                var result = ExchangeReader.Simulate(st, GameState.S, out _);
                bool runs = st.Ready && st.Unlocked && !st.Distrusted && st.JanitorialOn;
                _predicted = runs && result != null ? result.Accepted.Select(x => x.Barter.Id).ToList() : new List<string>();
                ExchangePreviewMod.Log.Msg($"[預測] 解鎖={st.Unlocked} 禁用={st.Distrusted} 清潔服務={st.JanitorialOn}" +
                    $"{(result?.Nightly == null ? "" : $" 加次={result.Nightly}")}；今晚成交：{(_predicted.Count == 0 ? "無" : string.Join("、", _predicted))}" +
                    (result == null ? "" : $"；差一點：{string.Join("、", result.Partial.Select(p => p.Barter.Id))}" +
                        (result.StackBlocked.Count == 0 ? "" : $"；疊著換不到：{string.Join("、", result.StackBlocked.Select(b => $"{b.Barter.Id}×{b.Items.Count}"))}") +
                        $"；清掉 {result.Cleared.Count} 件（其中多放的 {result.Surplus().Count} 件）"));
            }
            catch (Exception e) { ExchangePreviewMod.Log.Error($"夜間服務開始時出錯：{e}"); }
        }

        /// <summary>
        /// Accept／TryAccept 的巢狀深度（101 起的 Accept 裡面再叫 TryAccept）：只有最外層開一筆記錄、最外層結束時結算。
        /// 結算在 Harmony 的 Finalizer（原方法丟例外也會跑）；夜間服務開始與結束時也歸零，萬一卡住不會影響下一晚。
        /// </summary>
        static int _depth;
        /// <summary>最外層開記錄時這筆的 currentBarterCounter：結束時比它少才算成交（Exit）。</summary>
        static int _counterBefore;
        static ExchangeBarter _curBarter;
        /// <summary>除錯 log 算付了什麼出過錯了沒（Enter）：警告只記一次。</summary>
        static bool _paidNamesWarned;

        /// <summary>
        /// Accept（wildcard 是 null）或 TryAccept（wildcard 是遊戲傳的 allowCommandWildcard）之前：深度 +1，最外層才記下
        /// 成交前的狀態（次數、itemsBuffer 長度、黑市聲望）與收走的東西。
        /// 收走的：GetRequiredItems 的真物品（唯讀；和等一下要收走的是同一批）。遊戲 101 起、開著除錯模式時換成 ExchangeReader.PaidNames：
        /// 疊著的鑰匙卡照張數、另外接上駭客門卡扣的次數（寫法同垃圾桶提示）。
        /// 收走的除了給除錯 log 的 [實際]，報告也會用：收走了卻什麼都沒留下的成交（PreviewText.IsNoOutput：沒有產出、聲望變化捨入後是 0，
        /// 例如夢塵純度不夠、黑市聲望到頂時的拾荒者信物）照它寫「收走了…」（PreviewText.Report），所以真物品不管開不開除錯都要記。
        /// PaidNames 只在除錯模式算：和 GetRequiredItems 不一樣的只有鑰匙卡條件的那幾筆（指揮鑰匙卡、三筆物資箱的促銷），一定有產出（隨機鑰匙卡、物資箱），
        /// 報告用不到（GPT 審查 2026-12-10-2129-release #3、2026-12-10-2203-release #1）。
        /// </summary>
        internal static void Enter(ExchangeBarter barter, bool? wildcard)
        {
            if (++_depth != 1) return;
            _cur = null;
            _curBarter = null;
            try
            {
                if (!_capturing || barter == null) return;
                // TryAccept 在次數用完時馬上回 false（101 第一輪成交的，第二輪都是這樣）：不開記錄，省掉下面讀垃圾桶的工夫
                if (wildcard.HasValue && barter.currentBarterCounter <= 0) return;
                var em = PlayerStore.HasInstance ? PlayerStore.Instance.exchangeManager : null;
                _bufBefore = em?.itemsBuffer?.Count ?? 0;
                _repBefore = StoreReputation.GetBMFaction()?.GetReputationExact() ?? 0;
                _counterBefore = barter.currentBarterCounter;
                var taken = new List<string>();
                var req = barter.GetRequiredItems(); // 唯讀：和等一下要收走的是同一批（101 起的 FindPayment 挑真物品的方法一樣）
                if (req != null)
                    for (int i = 0; i < req.Count; i++)
                        if (req[i] != null) taken.Add(ExchangeReader.Name(req[i]));
                if (ExchangePreviewMod.Debug && ExchangeReader.Rules101)
                {
                    // 只是除錯 log 寫得更清楚（關掉除錯時不算）：出錯或算出來付不出來時照上面的，這筆成交照樣記
                    try
                    {
                        var paid = ExchangeReader.PaidNames(barter, wildcard, GameState.S);
                        if (paid.Count > 0) taken = paid;
                    }
                    catch (Exception e)
                    {
                        if (!_paidNamesWarned)
                        {
                            _paidNamesWarned = true;
                            ExchangePreviewMod.Log.Warning($"除錯 log 算這筆付了什麼出錯，照遊戲的 GetRequiredItems 寫（只記這一次）：{e.GetType().Name}：{e.Message}");
                        }
                    }
                }
                _cur = new NightDeal { BarterId = barter.identifier ?? "", Taken = taken };
                _curBarter = barter;
            }
            catch (Exception e) { _cur = null; _curBarter = null; ExchangePreviewMod.Log.Error($"記錄交換（成交前）出錯：{e}"); }
        }

        /// <summary>
        /// Accept／TryAccept 結束（Finalizer）：深度 -1，回到 0 時結算最外層那筆。
        /// 成交與否看這筆的 currentBarterCounter 有沒有比開始時少：遊戲的 TryAccept、100 的 Accept、Stackable Keycards 自己的成交都會減 1；
        /// 沒少就是沒成交（101 起每一筆每輪都會被叫），丟掉這筆。
        /// </summary>
        internal static void Exit()
        {
            if (_depth <= 0) return;
            if (--_depth != 0) return;
            try
            {
                if (_cur == null) return;
                var deal = _cur;
                var barter = _curBarter;
                _cur = null;
                _curBarter = null;
                if (barter == null || barter.currentBarterCounter >= _counterBefore) return;
                var buf = PlayerStore.HasInstance ? PlayerStore.Instance.exchangeManager?.itemsBuffer : null;
                int added = 0;
                if (buf != null)
                    for (int i = _bufBefore; i < buf.Count; i++)
                    {
                        var it = buf[i];
                        if (it == null) continue;
                        _outputs.Add((deal, it, ExchangeReader.Name(it))); // 名稱現在就取：放不進垃圾桶的會被銷毀
                        added++;
                    }
                deal.RepDelta = (StoreReputation.GetBMFaction()?.GetReputationExact() ?? 0) - _repBefore;
                // 和報告寫的聲望同一種捨入：快到上限時換到的零頭（例如 0.25）照寫聲望，不會從報告消失
                deal.NoOutput = PreviewText.IsNoOutput(added, deal.RepDelta);
                _deals.Add(deal);
                if (ExchangePreviewMod.Debug)
                    ExchangePreviewMod.Log.Msg($"[實際] {deal.BarterId}：收走 {string.Join("、", deal.Taken)}；產出 {added} 件；黑市聲望 {deal.RepDelta:+0.##;-0.##;0}");
            }
            catch (Exception e) { ExchangePreviewMod.Log.Error($"記錄交換（成交後）出錯：{e}"); }
        }

        /// <summary>
        /// 遊戲在交換之外另外放進交貨清單（itemsBuffer）的東西，也算交易所留下的、早上報告照樣列：
        /// 清單裡不是任何一筆產出的就是。遊戲 102 起，聖誕季一個存檔第一次成交時會多送一個禮物（XmasHelper.OnExchangeDealAccepted，
        /// 在 TryAccept 回來之後才加，所以 Exit 看不到）。不認是什麼東西、不看版本和日期，以後多送別的也跟著列。
        /// 記在今晚最後一筆成交上（報告只看整晚的合計）；沒有成交時不記：那時報告本來就不加行。
        /// </summary>
        static void AddExtras()
        {
            if (_deals.Count == 0) return;
            var buf = PlayerStore.HasInstance ? PlayerStore.Instance.exchangeManager?.itemsBuffer : null;
            if (buf == null) return;
            var deal = _deals[_deals.Count - 1];
            foreach (var it in ExchangeSim.Extras(buf, _outputs.Select(o => o.item)))
            {
                var name = ExchangeReader.Name(it); // 現在就取，理由同 Exit
                _outputs.Add((deal, it, name));
                if (ExchangePreviewMod.Debug) ExchangePreviewMod.Log.Msg($"[實際] 遊戲另外送的：{name}");
            }
        }

        internal static void TransferPrefix()
        {
            if (!_capturing) return;
            try { AddExtras(); }
            catch (Exception e) { ExchangePreviewMod.Log.Error($"記錄遊戲另外送的東西出錯：{e}"); }
            try
            {
                var trash = ExchangeReader.TrashItems();
                _beforeTransfer = trash == null ? null : new HashSet<int>(trash.Select(t => t.uniqueId));
                _inTransfer = true;
            }
            catch (Exception e) { _beforeTransfer = null; ExchangePreviewMod.Log.Error($"記錄垃圾桶（放進產出前）出錯：{e}"); }
        }

        internal static void TransferPostfix() => _inTransfer = false;

        /// <summary>DestroyIfUnplaced：已經放進容器的直接回傳；數量還大於 0、又沒地方放的才銷毀（數量 0＝整疊都疊進別的東西了）。</summary>
        internal static void DestroyIfUnplacedPrefix(GameItem item)
        {
            try
            {
                if (!_inTransfer || item == null) return;
                if (item.unitCount > 0) _destroyed.Add(item);
            }
            catch (Exception e) { ExchangePreviewMod.Log.Error($"記錄被銷毀的產出出錯：{e}"); }
        }

        static void OnNightLate()
        {
            if (!ExchangePreviewMod.Ready) return;
            try
            {
                // 交換都跑完了：Accept／TryAccept 的深度與沒結算的記錄一律清掉（萬一中途出錯卡住，不影響之後）
                _depth = 0;
                _cur = null;
                _curBarter = null;
                if (!_capturing) return;
                _capturing = false;
                _inTransfer = false;
                ExchangePreviewMod.MarkLoaded(); // 撐過一晚，垃圾桶的內容一定是這場遊戲的
                var rec = ExchangePreviewMod.CurrentRecord();
                if (rec == null || !GameState.TryGetDay(out int day))
                {
                    ExchangePreviewMod.Log.Warning("夜間服務跑完時讀不到存檔槽或天數，這晚的報告與追蹤跳過");
                    return;
                }
                var trash = ExchangeReader.TrashItems() ?? new List<GameItem>();
                var inTrash = new HashSet<GameItem>(trash);
                // 先把要寫進紀錄的都算好（產出的去向、新換到的名稱、報告的文字），最後才一次改紀錄（SlotRecord.FinishNight）：
                // 中途出錯的話紀錄與 TakenOut 都不動
                foreach (var (deal, item, name) in _outputs)
                {
                    // 在垃圾桶裡＝放進去了；不在、但沒被銷毀＝疊到垃圾桶裡同種東西上了，也算放進去
                    bool lost = !inTrash.Contains(item) && (_destroyed.Contains(item) || _beforeTransfer == null && item.unitCount > 0);
                    if (lost) deal.Destroyed.Add(name);
                    else deal.Outputs.Add(name);
                }
                // 交易所換來的：放完之後新出現在垃圾桶裡的（清潔服務已經清過，只剩它不清的和產出；不清的放進前就在，不會被當成新的）。
                // 沒攔到 TransferBuffer 時退而求其次：產出本身還在垃圾桶裡的
                var fresh = (_beforeTransfer != null
                    ? trash.Where(t => !_beforeTransfer.Contains(t.uniqueId))
                    : _outputs.Select(o => o.item).Where(it => inTrash.Contains(it)))
                    .Select(it => (it.uniqueId, ExchangeReader.Name(it))).ToList();
                // 這晚沒換到東西時是 null：清掉上一晚的
                var text = PreviewText.Report(GameState.S, _deals, ExchangeReader.RepLabel());
                // 資料檔等遊戲這晚的存檔寫成才寫：那次沒寫成、當掉、當晚遊戲結束的話，重讀的是前一份存檔，
                // 那晚被清掉的東西回到垃圾桶，資料檔裡的追蹤也要還在。遊戲沒有存檔通知（101-Rev5 以前）時照舊馬上寫
                bool pending = DaySave.Connected;
                // 被清潔服務清掉的、白天拿出來過的（記在記憶體裡）不再追蹤，新換到的加進來，報告換成隔天早上的
                rec.FinishNight(day, new HashSet<int>(trash.Select(t => t.uniqueId)), ExchangePreviewMod.TakenOut, fresh, text, pending);
                ExchangePreviewMod.TakenOut.Clear();
                ExchangePreviewMod.SaveAfterNight();
                if (ExchangePreviewMod.Debug)
                {
                    var actual = _deals.Select(d => d.BarterId).ToList();
                    if (_predicted != null)
                    {
                        bool same = _predicted.SequenceEqual(actual);
                        ExchangePreviewMod.Log.Msg($"[對照] 預測 {(_predicted.Count == 0 ? "無" : string.Join("、", _predicted))}；實際 {(actual.Count == 0 ? "無" : string.Join("、", actual))} → {(same ? "一致" : "不一致！")}");
                    }
                    ExchangePreviewMod.Log.Msg($"[報告] 第 {day + 1} 天早上：{rec.ReportText ?? "（不加行）"}；{SlotStore.Describe(rec)}" +
                        // DestroyIfUnplaced 對放進去的產出也會呼叫（數量照樣大於 0），所以 _destroyed 不等於真的被銷毀的；真的被銷毀的是不在垃圾桶裡的那些
                        $"（放進前 {(_beforeTransfer == null ? "沒攔到" : _beforeTransfer.Count + " 件")}、放不下被銷毀 {_deals.Sum(d => d.Destroyed.Count)} 件）" +
                        (pending ? "；等遊戲存檔寫成才寫進資料檔" : "；已馬上寫進資料檔（這版遊戲沒有存檔通知）"));
                }
            }
            catch (Exception e) { ExchangePreviewMod.Log.Error($"夜間服務跑完時出錯：{e}"); }
        }

        /// <summary>
        /// 今天早上的報告該有的那一行（設定開著、資料檔有今天的報告，SlotRecord.ReportTextFor）；不用加時是 null。
        /// day 是今天（讀不到天數時是 0），只給 log 用。
        /// </summary>
        static string TodayLine(out int day)
        {
            day = 0;
            var rec = ExchangePreviewMod.CurrentRecord();
            if (rec == null || !GameState.TryGetDay(out day)) return null;
            var text = rec.ReportTextFor(day, Settings.NightReport);
            return text == null ? null : PreviewText.ReportLine(GameState.S, text, ReportLog.Purple, ReportLog.TagGray);
        }

        /// <summary>遊戲的「店面已被打掃乾淨」：那一行接在它後面。</summary>
        static string CleanLine() => ExchangeReader.Mechanic("mech_nightlog_storefront_clean", null);

        /// <summary>
        /// 早上的報告排畫面之前（InitPanel 的前置）：把那一行插進 nightLogs（ReportLog.Before）。沒有要加的行時也把清單裡我們的行拿掉。
        /// nightLogs 是 null 時不動（遊戲自己也排不了）。
        /// </summary>
        internal static void InitPanelPrefix()
        {
            try
            {
                var logs = PlayerStore.HasInstance ? PlayerStore.Instance.nightLogs : null;
                if (logs == null) return;
                var line = TodayLine(out int day);
                int at = ReportLog.Before(ref logs, line, line == null ? null : CleanLine(), out int old);
                if (!ExchangePreviewMod.Debug) return;
                if (line != null) ExchangePreviewMod.Log.Msg($"夜間報告：第 {day} 天加了一行（位置 {at}／{logs.Count}）");
                else if (old > 0) ExchangePreviewMod.Log.Msg($"夜間報告：第 {day} 天不用加，拿掉清單裡原本有的 {old} 行");
            }
            catch (Exception e) { ExchangePreviewMod.Log.Error($"夜間報告加行出錯：{e}"); }
        }

        /// <summary>
        /// 早上的報告排好之後（InitPanel 的 Finalizer，丟例外也會跑）：從遊戲要存檔的那份拿掉那一行（ReportLog.After）。
        /// 遊戲排畫面是同步的（BuildLogLines 把字複製進 TMP），排好就拿掉不影響顯示。
        /// shownNightLogs（102-Rev2 起遊戲抄過去的那份）與 nightLogs 都拿，理由見 ReportLog.After。
        /// </summary>
        internal static void InitPanelFinalizer()
        {
            try
            {
                if (!PlayerStore.HasInstance) return;
                var (shown, night) = ReportLog.After(ShownLogs(), PlayerStore.Instance.nightLogs);
                if (ExchangePreviewMod.Debug)
                    ExchangePreviewMod.Log.Msg($"夜間報告：排好後從遊戲要存檔的那份拿掉 {shown + night} 行（shownNightLogs {shown}、nightLogs {night}）");
            }
            catch (Exception e) { ExchangePreviewMod.Log.Error($"夜間報告排好後拿掉那一行出錯：{e}"); }
        }

        /// <summary>
        /// 讀白天的存檔、遊戲照 shownNightLogs 再畫一次報告之前（RestoreShownReport 的前置，102-Rev2 起）：
        /// 拿掉清單裡我們的行（2.7.2 存進存檔的；設定關著、報告不是今天的也要清），今天有報告就從資料檔補回一行（ReportLog.Before）。
        /// 清單是 null 而要補時 Before 建一個新的，這裡指派回遊戲。
        /// </summary>
        internal static void RestorePrefix()
        {
            try
            {
                FindMembers();
                if (!PlayerStore.HasInstance || _shownField == null) return;
                var shown = ShownLogs();
                var before = shown;
                var line = TodayLine(out int day);
                int at = ReportLog.Before(ref shown, line, line == null ? null : CleanLine(), out int old);
                if (shown != before) _shownField.SetValue(PlayerStore.Instance, shown);
                if (!ExchangePreviewMod.Debug) return;
                if (line == null) ExchangePreviewMod.Log.Msg($"夜間報告：讀檔重畫第 {day} 天的報告，不用補（存檔裡原本有我們的 {old} 行）");
                else ExchangePreviewMod.Log.Msg($"夜間報告：讀檔重畫第 {day} 天的報告，補回一行（位置 {at}／{shown.Count}；存檔裡原本有我們的 {old} 行）");
            }
            catch (Exception e) { ExchangePreviewMod.Log.Error($"夜間報告讀檔補行出錯：{e}"); }
        }

        /// <summary>讀檔重畫完（RestoreShownReport 的 Finalizer）：從 shownNightLogs 拿掉那一行，之後的白天存檔不會帶著它。</summary>
        internal static void RestoreFinalizer()
        {
            try
            {
                if (!PlayerStore.HasInstance) return;
                int n = ReportLog.After(ShownLogs(), null).shown;
                if (ExchangePreviewMod.Debug) ExchangePreviewMod.Log.Msg($"夜間報告：讀檔重畫完，從 shownNightLogs 拿掉 {n} 行");
            }
            catch (Exception e) { ExchangePreviewMod.Log.Error($"夜間報告讀檔重畫後拿掉那一行出錯：{e}"); }
        }

        // ── 102-Rev2 起才有的遊戲成員 ──
        // PlayerStore.shownNightLogs、StartOfDayUIManager.RestoreShownReport 在 102-Rev1 以前沒有：程式裡直接引用的話，
        // Mono 編譯到含它的方法就丟 MissingFieldException／MissingMethodException（理由同 DaySave、ExchangeReader.TryAcceptMethod），
        // 所以用反射拿（typeof 指向遊戲自己的型別，官方掃描直接放行）。PatchAll（Init 之前）的 Prepare 就會用到，找的時候不丟例外、不寫 log。

        static bool _membersChecked;
        static FieldInfo _shownField;
        static MethodInfo _restoreMethod;

        static void FindMembers()
        {
            if (_membersChecked) return;
            _membersChecked = true;
            try
            {
                var f = typeof(PlayerStore).GetField("shownNightLogs");
                if (f != null && !f.IsStatic && f.FieldType == typeof(List<string>)) _shownField = f;
                var m = AccessTools.Method(typeof(StartOfDayUIManager), "RestoreShownReport", Type.EmptyTypes);
                if (m != null && !m.IsStatic && m.ReturnType == typeof(void)) _restoreMethod = m;
            }
            catch (Exception)
            {
                _shownField = null;
                _restoreMethod = null;
            }
        }

        /// <summary>
        /// 遊戲的 RestoreShownReport（Patches.cs 的 RestoreShownReportPatch 用）；它或 shownNightLogs 找不到時是 null（102-Rev1 以前），
        /// 這時 Prepare 回傳 false，遊戲略過那個攔截。
        /// </summary>
        internal static MethodInfo RestoreMethod
        {
            get
            {
                FindMembers();
                return _shownField != null ? _restoreMethod : null;
            }
        }

        /// <summary>遊戲的 shownNightLogs（102-Rev2 起）；這版遊戲沒有、或還沒有 PlayerStore 時是 null。先看 HasInstance：Instance 沒有實例時會順手建一個新的。</summary>
        static List<string> ShownLogs()
        {
            FindMembers();
            if (_shownField == null || !PlayerStore.HasInstance) return null;
            return _shownField.GetValue(PlayerStore.Instance) as List<string>;
        }
    }
}
