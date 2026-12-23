using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProbablyStolenExchangePreview
{
    /// <summary>
    /// 地下交易所（垃圾桶交易）的預覽與通知：垃圾桶提示、清單紅字、夜間報告、結束一天的提醒、垃圾桶標示（各自的檔案）。
    /// 官方格式的 mod（manifest.xml 與 IMod）：遊戲的 mod 載入器先用自己的 Harmony PatchAll（攔截都在 Patches.cs），
    /// 再呼叫 Init、OnEnable；結束遊戲時（遊戲執行中停用這個 mod 時也會）呼叫 OnDisable。攔截在 Init 跑完之前一律放行（Ready）。
    /// mod 自己的資料存在存檔資料夾的 ModData\dbfoxtw_exchange-preview\slot_&lt;N&gt;.json（透過 ModHelper，不宣告任何權限），
    /// 用「存檔槽位＋這場遊戲的 runID」對應存檔；遊戲存檔完全不碰。
    /// </summary>
    public sealed class ExchangePreviewMod : IMod
    {
        /// <summary>manifest.xml 的 ID（也是 Mods\ 底下的資料夾名稱）；ModHelper、ModConfig 都用它找這個 mod。</summary>
        internal const string ModId = "dbfoxtw.exchange-preview";
        /// <summary>遊戲替這個 mod PatchAll 用的 Harmony id（ModLoader：「mod.」＋ID）。</summary>
        const string HarmonyId = "mod." + ModId;
        /// <summary>ModData 底下的資料夾名稱（遊戲把 ID 的 . 換成 _），只用在 log。</summary>
        internal const string DataFolder = "ModData\\dbfoxtw_exchange-preview";

        internal static readonly ModLogger Log = new ModLogger();
        /// <summary>mod 資料夾裡的 debug 存在時（install.bat 裝的開發版）：每晚的預測與實際結果、介面的位置寫進 log。</summary>
        internal static bool Debug;
        /// <summary>Init 跑完了：遊戲在 Init 之前就掛上攔截，這之前攔截一律放行。</summary>
        internal static bool Ready;

        static SlotStore _store;
        static SlotRecord _rec;
        /// <summary>
        /// 白天拿出垃圾桶過的追蹤編號（拿出來過就不再追蹤）。平常只記在記憶體，夜間服務跑完時才從追蹤拿掉：
        /// 沒存檔就寫的話，讀檔時東西回到垃圾桶、卻已經不追蹤了（2026-10-09 審查發現）。拿掉的結果和那晚的報告一起，
        /// 等遊戲那晚的存檔寫成才寫進資料檔（遊戲沒有存檔通知時夜間服務跑完就寫）。
        /// 101-Rev6 起白天也會存檔：遊戲存完時另外記進資料檔（OnGameSaved），讀回那份存檔時接上（OnGameLoaded），見 DaySave。
        /// </summary>
        internal static readonly HashSet<int> TakenOut = new HashSet<int>();
        /// <summary>遊戲讀完檔（或撐過一晚）的時間：之後垃圾桶的內容才是這場遊戲的，可以拿來修剪追蹤。</summary>
        static float _loadedAt = -1f;
        static bool _inStore;
        static float _nextPoll;
        /// <summary>除錯標記讀過了沒（Init 時讀不到 mod 資料夾，見 EnsureDebugFlag）。</summary>
        static bool _debugChecked;
        static bool _tickError;

        public void Init(ModManifest manifest)
        {
            Log.Attach(new ModLog(manifest));
            Settings.Init();
            _store = new SlotStore(name => ModHelper.ReadModDataFileText(ModId, name),
                                   (name, text) => ModHelper.WriteModDataFileText(ModId, name, text),
                                   w => Log.Warning(w));
            NightReport.Subscribe();
            DaySave.Subscribe();
            // 每幀的工作（垃圾桶標示、修剪追蹤）交給一個不隨場景銷毀的物件：官方的 IMod 沒有每幀的回呼
            var go = new GameObject("ExchangePreview");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<ExchangePreviewRunner>();
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            LogPatches();
            // 清潔服務不清的東西照哪套規則（遊戲的 IsKeptInTrash 或照抄的舊規則）：載入時就記一行，實機測試看 Player.log；查找本身吞例外
            ExchangeReader.InitKeptRule();
            // 交換照哪套規則（102 起的一輪、101 的兩輪，或 100 的每筆一次）：同樣載入時記一行
            ExchangeReader.InitRules();
            Log.Msg($"資料：{DataFolder}\\slot_<N>.json；設定（ModConfigs\\{ModId}.json）：{Settings.Describe()}");
            Ready = true;
        }

        public void OnEnable() { }

        /// <summary>
        /// 遊戲結束時（ModLoader.OnApplicationQuit）呼叫；遊戲在執行中停用這個 mod 時也會呼叫：信任清單封鎖、或官方用總開關暫停 mod 載入時
        /// （ModLoader.StopRunningMod）。呼叫完遊戲解除這個 mod 的攔截。
        /// 執行中停用時，已經畫在畫面上的垃圾桶紙條、LED、清單紅字不收：官方沒有理由停掉這個 mod，這個情況不處理。
        /// </summary>
        public void OnDisable()
        {
            Ready = false;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            NightReport.Unsubscribe();
            DaySave.Unsubscribe();
        }

        /// <summary>
        /// PatchAll 是遊戲做的，這裡只把結果寫進 log（預期 102-Rev2 起 9 個方法、101 到 102-Rev1 是 8 個、100 是 7 個：
        /// ExchangeBarter.TryAccept 101 起才有、StartOfDayUIManager.RestoreShownReport 102-Rev2 起才有，沒有時各自的 Prepare 讓遊戲略過；
        /// 少了別的就是遊戲改了簽名）。
        /// </summary>
        static void LogPatches()
        {
            try
            {
                var names = new Harmony(HarmonyId).GetPatchedMethods().Select(m => m.DeclaringType.Name + "." + m.Name).OrderBy(n => n, StringComparer.Ordinal).ToList();
                Log.Msg($"已攔截 {names.Count} 個方法：{string.Join("、", names)}");
            }
            catch (Exception e) { Log.Warning($"列出攔截的方法失敗：{e.Message}"); }
        }

        /// <summary>
        /// 除錯標記（mod 資料夾的 debug）。Init 時遊戲還沒把這個 mod 登記進 ModLoader.Mods（Init 回來之後才登記），
        /// ModHelper 找不到 mod 資料夾，所以延到第一個場景載入或第一幀才讀；在那之前只會到主選單，沒有要記的東西。
        /// </summary>
        static void EnsureDebugFlag()
        {
            if (_debugChecked || ModHelper.GetModFolder(ModId) == null) return;
            _debugChecked = true;
            try { Debug = ModHelper.ModFileExists(ModId, "debug"); }
            catch (Exception e) { Log.Warning($"讀取除錯標記失敗：{e.Message}"); }
            if (Debug) Log.Msg("除錯模式：每晚的預測與實際結果、介面的位置會寫進 log");
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            try
            {
                EnsureDebugFlag();
                if (scene.name != GameState.StoreScene) return;
                _inStore = true;
                if (Debug) Log.Msg($"進店鋪畫面；設定：{Settings.Describe()}");
            }
            catch (Exception e) { Log.Error($"場景 {scene.name} 載入後的處理出錯：{e}"); }
        }

        static void OnSceneUnloaded(Scene scene)
        {
            try
            {
                if (scene.name != GameState.StoreScene) return;
                _inStore = false;
                _loadedAt = -1f; // 下次進來可能是另一場遊戲，等遊戲讀完檔
                _rec = null;
                TakenOut.Clear(); // 回主選單：遊戲會從存檔重來，上次存檔之後的改動都不算（存檔時的那份在資料檔裡）
                TrashIndicator.Reset();
            }
            catch (Exception e) { Log.Error($"場景 {scene.name} 卸載時的處理出錯：{e}"); }
        }

        /// <summary>遊戲讀完存檔（ModHook.OnGameLoadedLate，在 PlayerStore.LoadGame 結尾）：重新綁定資料檔、拿掉「未來」的資料。</summary>
        internal static void OnGameLoaded()
        {
            _rec = null;
            TakenOut.Clear();
            MarkLoaded();
            var rec = CurrentRecord();
            if (rec == null) return;
            // 讀的就是上次記下的那份存檔：那時已經拿出垃圾桶過的接上（CurrentRecord 會清空 TakenOut，所以在它之後）
            foreach (var id in rec.TakenOutAfterLoad(DaySave.LoadedAt)) TakenOut.Add(id);
            if (Debug) Log.Msg($"讀檔（玩了 {DaySave.SavedAt:0.0} 秒的{(DaySave.LoadedAt == null ? "備份" : "最新的存檔")}）：{SlotStore.Describe(rec)}；其中存檔時拿出垃圾桶過的 {TakenOut.Count} 件");
        }

        /// <summary>
        /// 遊戲的存檔寫成了（DaySave；savedAt 是那份存檔的識別）：和這份存檔對得上的寫進資料檔（SlotStore.OnGameSaved）。
        /// 晚上的存檔：昨晚的報告與追蹤還沒寫（SlotRecord.NightPending，NightReport.OnNightLate 設的）就整份寫；
        /// 那次沒寫成的話 DaySave 不會叫到這裡，留到當天之後哪一次存檔寫成再寫。
        /// 白天的存檔：把拿出垃圾桶過的記進資料檔；沒有要記的東西（開新遊戲的也是）不寫檔。
        /// </summary>
        internal static void OnGameSaved(double savedAt)
        {
            var rec = CurrentRecord();
            if (rec == null) return;
            // 每秒才比對一次：剛拿出來、還沒輪到的，存檔這一刻補比一次。剛讀檔的 1 秒內不比（垃圾桶可能還沒載入，同 PollTracked）
            if (_inStore && _loadedAt >= 0 && Time.unscaledTime >= _loadedAt + 1f) MarkTakenOut(rec);
            bool night = rec.NightPending;
            bool wrote = false;
            Write(rec, r => wrote = _store.OnGameSaved(r, TakenOut, savedAt));
            if (!Debug) return;
            if (night)
                Log.Msg(wrote
                    ? $"遊戲存檔（玩了 {savedAt:0.0} 秒）：昨晚的報告與追蹤寫進資料檔（{SlotStore.Describe(rec)}；拿出垃圾桶過的 {rec.TakenOut?.Count ?? 0} 件）"
                    : $"遊戲存檔（玩了 {savedAt:0.0} 秒）：昨晚的報告與追蹤沒寫成，留到下一次存檔再寫");
            else if (wrote)
                Log.Msg($"遊戲存檔（玩了 {savedAt:0.0} 秒）：記下拿出垃圾桶過的 {rec.TakenOut?.Count ?? 0} 件（追蹤 {rec.Tracked.Count} 件）");
        }

        internal static void MarkLoaded()
        {
            if (_loadedAt < 0) _loadedAt = Time.unscaledTime;
        }

        /// <summary>
        /// 目前這場遊戲的資料（槽位或 runID 變了就換一份）。遊戲還沒載入時回傳 null。
        /// 正式版每天另存的備份檔（save_&lt;N&gt;_day…）讀檔時讀回同一個槽，天數變早就由 DropFuture 處理。
        /// </summary>
        internal static SlotRecord CurrentRecord()
        {
            if (_store == null || !GameState.TryGetRun(out int slot, out string runId)) return null;
            if (_rec != null && _rec.Slot == slot && _rec.RunId == runId) return _rec;
            _rec = _store.Load(slot, runId);
            TakenOut.Clear();
            // 只改記憶體、不寫檔：玩家可能只是讀較早一天的備份看一下，再讀回最新的存檔時報告與追蹤要還在（2026-12-22 審查發現，
            // 原本在這裡就寫檔，看一眼舊的備份，最新那份的提醒就全沒了）。真的從這天玩下去的話，睡一晚之後整份寫回時就換掉了
            if (GameState.TryGetDay(out int day) && _rec.DropFuture(day) && Debug)
                Log.Msg($"第 {slot} 槽回到第 {day} 天：之後才發生的報告與追蹤先不算（資料檔不動）");
            return _rec;
        }

        /// <summary>
        /// 垃圾桶標示的「待收貨」：交易所換來、還在垃圾桶裡、沒拿出來過，而且清潔服務會清掉的東西。
        /// 清潔服務不清的（交易所送來的走私者暗格（改進）、放進暗格裡的；哪些算照 ExchangeReader.KeptInTrash）不拿出來也不會不見，算進來的話，
        /// 玩家把暗格留在垃圾桶多久，標示就卡在待收貨多久（待收貨優先，可交易、多放了都看不到）。
        /// 追蹤照舊：從暗格拿出來、放在垃圾桶裡的話又會算。
        /// </summary>
        internal static List<GameItem> PickupInTrash(List<GameItem> trash)
        {
            var rec = CurrentRecord();
            if (rec == null || rec.Tracked.Count == 0 || trash == null) return new List<GameItem>();
            var ids = new HashSet<int>(rec.Tracked.Where(t => !TakenOut.Contains(t.Id)).Select(t => t.Id));
            return trash.Where(it => ids.Contains(it.uniqueId) && !ExchangeReader.NotCleared(it)).ToList();
        }

        /// <summary>
        /// 夜間服務跑完、紀錄改好之後（NightReport.OnNightLate）：沒接上存檔通知的馬上寫，等遊戲存檔的不寫（SlotStore.SaveAfterNight）。
        /// 失敗照 Write 只記一行。
        /// </summary>
        internal static void SaveAfterNight()
        {
            if (_rec != null && _store != null) Write(_rec, r => _store.SaveAfterNight(r));
        }

        /// <summary>寫資料檔：失敗只記一行，不丟例外。</summary>
        static void Write(SlotRecord rec, Action<SlotRecord> save)
        {
            try { save(rec); }
            catch (Exception e) { Log.Warning($"寫入 {DataFolder}\\{SlotStore.FileName(rec.Slot)} 失敗：{e.Message}"); }
        }

        /// <summary>每幀（ExchangePreviewRunner.Update）。</summary>
        internal static void Tick()
        {
            if (!Ready) return;
            try
            {
                EnsureDebugFlag();
                if (_inStore) TrashIndicator.Tick();
                PollTracked();
            }
            catch (Exception e)
            {
                if (!_tickError) Log.Error($"每幀的工作失敗（只記這一次）：{e}");
                _tickError = true;
            }
        }

        /// <summary>
        /// 每秒看一次追蹤中的東西還在不在垃圾桶：拿出來過就記進 TakenOut（不再提醒，之後丟回去也一樣）。
        /// 剛讀檔時垃圾桶的內容可能還沒載入，讀完檔 1 秒後才開始。
        /// </summary>
        static void PollTracked()
        {
            if (!_inStore || _loadedAt < 0 || Time.unscaledTime < _loadedAt + 1f || Time.unscaledTime < _nextPoll) return;
            _nextPoll = Time.unscaledTime + 1f;
            try
            {
                var rec = CurrentRecord();
                if (rec != null) MarkTakenOut(rec);
            }
            catch (Exception e) { Log.Error($"檢查追蹤中的東西出錯：{e}"); _nextPoll = Time.unscaledTime + 10f; }
        }

        /// <summary>追蹤中的東西現在不在垃圾桶裡的，記進 TakenOut（PollTracked 每秒、OnGameSaved 存檔時）。</summary>
        static void MarkTakenOut(SlotRecord rec)
        {
            if (rec.Tracked.Count == 0) return;
            var trash = ExchangeReader.TrashItems();
            if (trash == null) return;
            var inTrash = new HashSet<int>(trash.Select(t => t.uniqueId));
            foreach (var t in rec.Tracked)
                if (!inTrash.Contains(t.Id) && TakenOut.Add(t.Id) && Debug)
                    Log.Msg($"追蹤：{t.Name}#{t.Id} 拿出垃圾桶了，不再提醒");
        }
    }

    /// <summary>
    /// 官方的 IMod 沒有每幀的回呼，掛一個不隨場景銷毀的 MonoBehaviour 代替 MelonLoader 的 OnUpdate。
    /// </summary>
    public sealed class ExchangePreviewRunner : MonoBehaviour
    {
        void Update() => ExchangePreviewMod.Tick();
    }

    /// <summary>
    /// log：遊戲的 ModLog（寫進存檔資料夾的 Player.log，前綴是 manifest 的 Name「[Exchange Preview]:」）。
    /// Init 之前（攔截已經掛上）還沒有 ModLog，那時的訊息丟掉。
    /// </summary>
    sealed class ModLogger
    {
        ModLog _log;

        internal void Attach(ModLog log) => _log = log;
        internal void Msg(string s) => _log?.Log(s);
        internal void Warning(string s) => _log?.Warning(s);
        internal void Error(string s) => _log?.Error(s);
    }
}
