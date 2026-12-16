using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProbablyStolenTodo
{
    /// <summary>
    /// 店鋪畫面的懸浮待辦清單。待辦資料另外存在存檔資料夾的 ModData\dbfoxtw_todo\（透過 ModHelper，不宣告任何權限），
    /// 用「存檔槽位＋這場遊戲的 runID」對應存檔，遊戲存檔完全不碰（只從記憶體讀槽位、runID 與天數；攔截遊戲的存檔與讀檔也只是在之後收到通知）。
    /// 官方格式的 mod（manifest.xml 與 IMod，照一鍵關窗）：遊戲的 mod 載入器先用自己的 Harmony PatchAll（攔截都在 Patches.cs），
    /// 再呼叫 Init、OnEnable；結束遊戲時呼叫 OnDisable。攔截在 Init 跑完之前一律放行（Ready）。
    /// 每幀的工作交給不隨場景銷毀的 TodoRunner（官方的 IMod 沒有每幀的回呼），場景用 SceneManager 的事件。
    /// 每日待辦對照天數（換日）與它的診斷 log 在 TodoMod.Day.cs。
    /// </summary>
    public sealed partial class TodoMod : IMod
    {
        /// <summary>manifest.xml 的 ID（也是 Mods\ 底下的資料夾名稱）；ModHelper 用它找這個 mod。</summary>
        internal const string ModId = "dbfoxtw.todo";
        /// <summary>遊戲替這個 mod PatchAll 用的 Harmony id（ModLoader：「mod.」＋ID）。</summary>
        const string HarmonyId = "mod." + ModId;
        /// <summary>ModData 底下的資料夾名稱（遊戲把 ID 的 . 換成 _），只用在 log。</summary>
        internal const string DataFolder = "ModData\\dbfoxtw_todo";

        internal static readonly ModLogger Log = new ModLogger();
        /// <summary>Init 跑完了：遊戲在 Init 之前就掛上攔截，這之前攔截一律放行。</summary>
        internal static bool Ready;
        /// <summary>mod 資料夾裡的 debug 存在時（install.bat 裝的開發版）：每分鐘把輸入攔截的統計寫進 log。</summary>
        static bool _debug;
        /// <summary>除錯標記讀過了沒（Init 時讀不到 mod 資料夾，見 EnsureDebugFlag）。</summary>
        static bool _debugChecked;
        /// <summary>除錯模式（Loc 在最長字串模式下記每個 key 挑了哪個語言時看）。</summary>
        internal static bool Debug => _debug;

        TodoStore _store;
        Settings _settings;
        TodoPanel _panel;
        SlotData _data;
        string _localeCode;
        bool _inStore;
        float _nextPoll, _nextReport = 60f;
        /// <summary>遊戲剛讀完存檔：下次輪詢時重新打開這一槽的待辦（即使槽位與 runID 沒變）。</summary>
        bool _reload;
        float _bindTime;
        /// <summary>這次進店鋪後寫過「還沒收到讀檔或存檔的通知」的警告了（<see cref="WarnUntrusted"/>，一次進店只寫一次）。</summary>
        bool _untrustedWarned;
        /// <summary>存檔點：改動什麼時候寫進資料檔（馬上，或等遊戲存檔）。</summary>
        SaveGate _gate;
        bool _followWarned;
        string _lastStats;

        public void Init(ModManifest manifest)
        {
            Log.Attach(new ModLog(manifest));
            // log 裡的例外訊息去掉存檔資料夾（含使用者名稱）用；LogPaths 不碰 Unity，路徑從這裡給
            LogPaths.SaveRoot = Application.persistentDataPath;
            // ModData 的讀寫 Init 就能用（路徑只看存檔資料夾，不查 ModLoader.Mods）
            _store = new TodoStore(new ModDataFiles(), Log);
            _settings = _store.LoadSettings();
            CollapseKey.Init(_settings, () => _store.SaveSettings(_settings));
            // 「跟著遊戲存檔」要攔得到遊戲存檔才有作用；攔不到時照樣馬上存，免得什麼都存不到
            _gate = new SaveGate(_store, () => _settings.FollowGame && GameHooks.SaveHooked);
            InputBlocker.TypingProbe = () => _panel != null && _panel.Typing;
            InputBlocker.PointerProbe = () => _panel != null && _panel.PointerOver();
            GameHooks.Saved = OnGameSaved;
            GameHooks.Loaded = OnGameLoaded;
            GameHooks.Slept = OnSleep;
            GameHooks.NightDone = OnNightDone;
            GameHooks.Woke = OnWake;
            GameHooks.SlotDeleted = OnSlotDeleted;
            GameHooks.SlotDuplicated = OnSlotDuplicated;
            // 遊戲官方的時機（照一鍵關窗，Init 訂閱、OnDisable 退訂）：讀檔的最後一步（攔 LoadGame 的備援）、
            // 睡覺、夜裡結算跑完、起床。處理函式在 GameHooks，先看 Ready、自己接住例外
            ModHook.OnGameLoadedLate += GameHooks.OnLoadedOfficial;
            ModHook.OnGoingSleepEarly += GameHooks.OnSleepEarly;
            ModHook.OnGoingSleepLate += GameHooks.OnSleepLate;
            ModHook.OnWakingUpEarly += GameHooks.OnWakeEarly;
            // 每幀的工作交給一個不隨場景銷毀的物件：官方的 IMod 沒有每幀的回呼
            var go = new GameObject("ProbablyStolenTodo");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<TodoRunner>().Mod = this;
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            LogPatches();
            Log.Msg($"資料夾：{DataFolder}");
            Ready = true;
        }

        /// <summary>遊戲「選項 → 按鍵綁定」裡簡易待辦的鍵與它的作用那兩列（官方指南：從 OnEnable 加、OnDisable 拿掉）。</summary>
        public void OnEnable()
        {
            try { CollapseKey.AddKeyBind(); }
            catch (Exception e) { Log.Warning($"加進按鍵綁定失敗（簡易待辦的鍵照樣是 settings.json 的 {CollapseKey.Key}，只是不能在選項裡改）：{LogPaths.Hide(e.Message)}"); }
        }

        /// <summary>
        /// 遊戲結束時（ModLoader.OnApplicationQuit）呼叫，之後遊戲解除這個 mod 的攔截。
        /// 「馬上存」：打到一半的字存起來。「跟著遊戲存檔」：遊戲關掉不存檔，懸浮單的改動也跟著不算。
        /// </summary>
        public void OnDisable()
        {
            try { _panel?.FlushEdits(); }
            catch (Exception e) { Log.Warning($"關遊戲前存檔失敗：{LogPaths.Hide(e.Message)}"); }
            // 編輯中擋著遊戲的自動存檔（或擋的時候失敗、不確定擋了沒）的話解除。遊戲停用 mod 時自己也會清掉，這裡是保險
            if (_autosave.MaybeBlocked && !GameVersion.TryUnblockAutosave(out _, out var unblockError))
                Log.Warning($"關遊戲前解除擋自動存檔失敗：{LogPaths.Hide(unblockError)}");
            if (_debug) Log.Msg(InputBlocker.Stats());
            Ready = false;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            ModHook.OnGameLoadedLate -= GameHooks.OnLoadedOfficial;
            ModHook.OnGoingSleepEarly -= GameHooks.OnSleepEarly;
            ModHook.OnGoingSleepLate -= GameHooks.OnSleepLate;
            ModHook.OnWakingUpEarly -= GameHooks.OnWakeEarly;
            try { ModHelper.RemoveGameOptions(ModId); }
            catch (Exception e) { Log.Warning($"拿掉按鍵綁定失敗：{LogPaths.Hide(e.Message)}"); }
        }

        /// <summary>
        /// PatchAll 是遊戲做的，這裡只把結果寫進 log，並照實際掛上的方法決定退路（取代 Demo 由 Patcher 回報的成功與否）：
        /// 攔不到存檔時「跟著遊戲存檔」照樣馬上存、攔不到讀檔或存檔時天數過 3 秒才信。
        /// 刪除、複製要兩個掛點都在才算掛上（少一個就收不到通知）。輸入的掛點各自獨立，少哪一個就只少擋那一種，不用另外的退路。
        /// 預期 Patches.GameExpected＋InputExpected 個方法（noinput 時只有前者）；掛不上的由各類別的 Cleanup 記在 Patches.Failures。
        /// </summary>
        static void LogPatches()
        {
            foreach (var f in Patches.Failures) Log.Warning($"攔截失敗：{f}");
            bool noInput = Patches.NoInput;
            if (noInput) Log.Warning("有 noinput 檔：不攔截輸入，打字時遊戲的快捷鍵會照常觸發");
            bool deleteClicked = false, showDialog = false, duplicateClicked = false, cacheEntry = false;
            try
            {
                var names = new List<string>();
                foreach (var m in new Harmony(HarmonyId).GetPatchedMethods())
                {
                    var type = m.DeclaringType;
                    if (type == typeof(PlayerStore) && m.Name == nameof(PlayerStore.SaveGame)) GameHooks.SaveHooked = true;
                    else if (type == typeof(PlayerStore) && m.Name == nameof(PlayerStore.LoadGame)) GameHooks.LoadHooked = true;
                    else if (type == typeof(LoadGameUI) && m.Name == "OnDeleteClicked") deleteClicked = true;
                    else if (type == typeof(LoadGameUI) && m.Name == "ShowDialog") showDialog = true;
                    else if (type == typeof(LoadGameUI) && m.Name == "OnDuplicateClicked") duplicateClicked = true;
                    else if (type == typeof(SaveUIManager) && m.Name == nameof(SaveUIManager.UpdateCacheEntry)) cacheEntry = true;
                    var ps = m.GetParameters();
                    names.Add($"{type.Name}.{m.Name}({string.Join(", ", Array.ConvertAll(ps, p => p.ParameterType.Name))})");
                }
                names.Sort(StringComparer.Ordinal);
                int expected = Patches.GameExpected + (noInput ? 0 : Patches.InputExpected);
                if (names.Count != expected) Log.Warning($"攔截的方法和預期的不同（預期 {expected} 個，掛上 {names.Count} 個）：{string.Join("、", names)}");
                else Log.Msg($"已攔截 {names.Count} 個方法：{string.Join("、", names)}");
            }
            catch (Exception e) { Log.Warning($"列出攔截的方法失敗：{LogPaths.Hide(e.Message)}"); }
            GameHooks.DeleteHooked = deleteClicked && showDialog;
            GameHooks.DuplicateHooked = duplicateClicked && cacheEntry;
            Log.Msg($"攔截遊戲存檔：{(GameHooks.SaveHooked ? "成功" : "失敗")}；讀檔：{(GameHooks.LoadHooked ? "成功" : "失敗")}；"
                    + $"刪存檔（讀檔畫面的確認）：{(GameHooks.DeleteHooked ? "成功" : "失敗（玩家刪存檔時待辦不會跟著刪）")}；"
                    + $"複製存檔（讀檔畫面的複製）：{(GameHooks.DuplicateHooked ? "成功" : "失敗（複製存檔時待辦不會跟著複製）")}");
        }

        /// <summary>
        /// 除錯標記（mod 資料夾的 debug）。Init 時遊戲還沒把這個 mod 登記進 ModLoader.Mods（Init 回來之後才登記），
        /// ModHelper 找不到 mod 資料夾，所以延到第一個場景載入或第一幀才讀（照一鍵關窗）。
        /// </summary>
        static void EnsureDebugFlag()
        {
            if (_debugChecked || ModHelper.GetModFolder(ModId) == null) return;
            _debugChecked = true;
            try { _debug = ModHelper.ModFileExists(ModId, "debug"); }
            catch (Exception e) { Log.Warning($"讀取除錯標記失敗：{LogPaths.Hide(e.Message)}"); }
            if (_debug)
            {
                Log.Msg("除錯模式：每分鐘把輸入攔截的統計寫進 log");
                // 實機測試靠這行確認走對了哪一邊（兩條 Steam 分支用同一份 DLL）
                Log.Msg(GameVersion.Rev6
                    ? "遊戲 1.0.1.6 以後：有白天的自動存檔（「跟著遊戲存檔」時編輯中擋住；自動存檔不算結束這一天）"
                    : "遊戲 1.0.1.6 以前：沒有白天的自動存檔");
            }
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            try
            {
                EnsureDebugFlag();
                if (scene.name == GameState.StoreScene) _storeHandle = scene.handle;
                OnStoreLoaded(scene.name);
            }
            catch (Exception e) { Log.Error($"場景 {scene.name} 載入後的處理出錯：{LogPaths.Hide(e)}"); }
        }

        void OnSceneUnloaded(Scene scene)
        {
            try
            {
                // 卸載的店鋪場景不是最後一次載入的那個：舊的比新的晚卸載（在店裡直接重新載入店鋪場景的 mod）。
                // 行為照舊（底下照樣當成離開店鋪），只寫警告
                if (scene.name == GameState.StoreScene && _storeHandle != null && scene.handle != _storeHandle.Value)
                    Log.Warning(DayLog.UnloadOrder());
                OnStoreUnloaded(scene.name);
            }
            catch (Exception e) { Log.Error($"場景 {scene.name} 卸載時的處理出錯：{LogPaths.Hide(e)}"); }
        }

        /// <summary>最後一次載入的店鋪場景（Scene.handle）：卸載時比對順序。</summary>
        int? _storeHandle;

        void OnStoreLoaded(string sceneName)
        {
            if (sceneName != GameState.StoreScene) return;
            _inStore = true;
            _nextPoll = 0;
            // 不在這裡把天數設回不能信（回主選單時已經設了）：sceneLoaded 在場景物件的 Start 之前、遊戲在 Start 才讀檔，
            // 但 Demo 的 MelonLoader 通知可能比讀檔晚，留著同樣的寫法比較保險。
            // 攔截失敗時的退路（過 3 秒才信天數）從進店鋪重新起算：回主選單再讀同一場時不會重新綁定
            _bindTime = Time.unscaledTime;
            _untrustedWarned = false;
            // 這次進店還沒認出是哪一場：回主選單時 _data 留著上一場的，讀檔中途出錯、認不出這一場（runID 是空的）時，
            // 照舊顯示的話上一場的待辦會蓋在這一場上、還能編輯。Poll 認出槽號與 runID、_data 也對上之後才顯示
            _recognized = false;
            // 打開失敗（封存失敗、讀不了待辦檔或它的 .tmp、封存區搬不回來）不重試的紀錄只管這一次進店：下次進店再試
            _openFailed = null;
        }

        /// <summary>這次進店已經認出是哪一場，而且 _data 就是這一場的（Poll 設；OnStoreLoaded 清掉）。沒認出時懸浮單不顯示。</summary>
        bool _recognized;

        /// <summary>
        /// 這次進店打開過、但沒綁定的槽號與 runID（<see cref="TodoStore.Open"/> 回傳 null：封存舊待辦失敗，待辦檔讀不了、讀不懂又沒能另存一份，
        /// 上次沒寫完的 .tmp 讀不了，或封存區這場的待辦搬不回來）。
        /// Poll 每 0.5 秒都會因為 _data 是 null 再叫 Bind，記下來就不每 0.5 秒重試封存、重寫警告；下次進店或收到讀檔通知（_reload）再試。
        /// </summary>
        (int slot, string runId)? _openFailed;

        void OnStoreUnloaded(string sceneName)
        {
            if (sceneName != GameState.StoreScene) return;
            _inStore = false;
            // 回主選單：下次進來可能是另一場遊戲，等遊戲讀完檔再信天數；下次進店鋪是讀了某個存檔（同一場的備份也可能），
            // 天數照讀檔的規則對照。讀檔通知的紀錄先檢查（一次輪詢都還沒跑就離開時，只到一個的警告在這裡寫）
            var loadWarning = _day.LeftStore(GameHooks.LoadHooked);
            if (loadWarning != null) Log.Warning(loadWarning);
            // 「跟著遊戲存檔」：回主選單後遊戲會從存檔重來，下次進店鋪重新讀資料檔、丟掉還沒存的改動
            // （平常靠 LoadGame 的通知；攔截失敗時靠這裡）
            if (_settings.FollowGame) _reload = true;
            if (_panel != null && _panel.Alive)
            {
                _panel.SetVisible(false);
                _panel.ExitEditMode(); // 編輯模式不留到下一次（Esc 選單只是藏起來，不關）
            }
        }

        /// <summary>
        /// 玩家在讀檔畫面刪掉了第 slot 槽的存檔：那一槽的待辦檔跟著刪掉（使用者決定，不封存）。
        /// 只有玩家在確認框按確認才會通知到這裡（讀檔畫面的刪除按鈕與確認委派，GameHooks）；
        /// 遊戲發現存檔檔案不見、自己清索引時不經過那裡，待辦檔留著。
        /// 綁定中的剛好是這一槽（回主選單後還留著上一場）的話先放掉，免得之後又被寫回去；還沒寫的改動也不要了。
        /// 槽號就是讀檔畫面按鈕的參數，和 save_&lt;N&gt;.es3 的號碼相同（Demo 時另外用 File.Exists 確認，正式版那要宣告檔案權限，拿掉了）。
        /// </summary>
        void OnSlotDeleted(int slot)
        {
            if (_data != null && _data.Slot == slot)
            {
                _gate.Discard();
                _data = null;
                _panel?.SetData(null);
            }
            if (_store.DeleteSlot(slot)) Log.Msg($"遊戲刪掉了第 {slot} 槽的存檔：待辦檔 slot_{slot}.json 一起刪掉");
            else Log.Msg($"遊戲刪掉了第 {slot} 槽的存檔（沒有待辦檔）");
        }

        /// <summary>
        /// 遊戲複製了存檔（讀檔畫面的複製，第 from 槽複製成第 to 槽，runID 相同）：待辦跟著複製。
        /// 複製的是資料檔（「跟著遊戲存檔」還沒寫的改動不算，和遊戲複製存檔檔案一致）。
        /// 分區在新槽換了新的 id，原本摺著的分區在新槽也記成摺著（摺疊狀態是全域設定，之後兩槽各管各的）。
        /// </summary>
        void OnSlotDuplicated(int from, int to)
        {
            if (!_store.CopySlot(from, to, out var sectionIds)) return;
            if (_settings.CopyCollapsed(sectionIds)) _store.SaveSettings(_settings);
        }

        /// <summary>設定頁改了設定：存設定檔；從「跟著遊戲存檔」切回「馬上存」時，把還沒存的改動寫進去。</summary>
        void OnSettingsChanged()
        {
            _store.SaveSettings(_settings);
            if (_gate.SettingsChanged(_data)) Log.Msg("存檔點改回「馬上存」：寫入還沒存的改動");
            if (_settings.FollowGame && !GameHooks.SaveHooked && !_followWarned)
            {
                _followWarned = true;
                Log.Warning("攔截遊戲存檔失敗，「跟著遊戲存檔」沒有作用，照樣馬上存");
            }
        }

        /// <summary>每幀（TodoRunner.Update）。</summary>
        internal void Update()
        {
            if (!Ready) return;
            EnsureDebugFlag();
            InputBlocker.NewFrame();
            if (_inStore)
            {
                // 設定頁換了樣式：整張重建（在顯示與更新之前，同一幀就照新的樣式畫，不會閃一下）
                if (_panel != null && _panel.Alive && _panel.RestyleRequested)
                {
                    try { RebuildPanel(true); }
                    catch (Exception e) { LogOnce("換樣式失敗", e); }
                }
                if (Time.unscaledTime >= _nextPoll)
                {
                    _nextPoll = Time.unscaledTime + 0.5f;
                    Poll();
                }
                try
                {
                    if (_panel != null && _panel.Alive)
                    {
                        // 還沒綁定待辦、這次進店還沒認出是哪一場（_recognized）、Esc 選單開著時不顯示，鍵也不觸發；其他時候照隱藏
                        bool show = _recognized && _data != null && !GameState.EscapeMenuOpen();
                        _panel.SetVisible(show && !CollapseKey.HiddenActive);
                        // 鍵在這裡檢查（懸浮單藏著時也要收得到），而且在 SetVisible 之後：剛關掉 Esc 選單的那一幀，
                        // 摺疊要在已經顯示的單上做（和 2.1.0 以前在懸浮單的 Update 裡檢查時一樣）。一幀只檢查這一次
                        if (show && _panel.HotkeyPressed())
                        {
                            _panel.PressHotkey();
                            _panel.SetVisible(!CollapseKey.HiddenActive); // 隱藏的切換同一幀就生效
                        }
                        _panel.Update();
                    }
                }
                catch (Exception e) { LogOnce("更新懸浮單失敗", e); }
            }
            // 不在店鋪時也要跑：擋著的時候回主選單，要在這裡解除
            UpdateAutosaveBlock();
            if (_debug && Time.unscaledTime >= _nextReport)
            {
                _nextReport = Time.unscaledTime + 60f;
                var stats = InputBlocker.Stats();
                if (stats != _lastStats) Log.Msg(stats);
                _lastStats = stats;
            }
        }

        /// <summary>編輯中擋住遊戲自動存檔的狀態（判斷在不碰 Unity 的 AutosaveBlock）。</summary>
        readonly AutosaveBlock _autosave = new AutosaveBlock();
        /// <summary>擋住、解除自動存檔失敗的警告各寫過了（失敗後每秒再試，不每次寫）。</summary>
        bool _blockWarned, _unblockWarned;
        /// <summary>
        /// 「懸浮單在編輯中」（TodoPanel.Editing）交給 AutosaveBlock.Want 最後才問（前面的條件不成立就不讀 Unity）。存成欄位：
        /// 每幀寫 lambda 的話，抓 this 的 lambda 每次都會建一個新的委派。
        /// </summary>
        Func<bool> _editing;
        /// <summary>擋自動存檔的原因：遊戲只在它的除錯畫面顯示（「blocked by the mod dbfoxtw.todo: …」），用英文。</summary>
        const string AutosaveReason = "the player is editing the Simple To-Do list";

        /// <summary>
        /// 每一幀（不只在店鋪裡）：「跟著遊戲存檔」時編輯中擋住遊戲白天的自動存檔（1.0.1.6 起）。
        /// 不擋的話自動存檔時 OnGameSaved 先結束輸入框（FlushEdits），玩家打到一半的字會被中斷；拖動排列中、按住 ↻ 留著空白列時
        /// 資料是半途的狀態，會被寫進待辦檔（2.2.3 GPT 發布審查 G2、G3）。
        /// 該不該擋：在店鋪、懸浮單活著、「跟著遊戲存檔」真的生效（和存檔點用的同一個條件）、懸浮單在編輯中（TodoPanel.Editing：
        /// 讀每列輸入框的 isFocused 與拖動、留著的空白列，懸浮單藏著時一定是 false）。和上次套用的狀態不同時才叫遊戲（AutosaveBlock.Next），其他幀不碰遊戲。
        /// 1.0.1.5 沒有自動存檔、也沒有這些 API：完全不叫，也不記狀態。
        /// 判斷是 1.0.1.6 以後、叫遊戲時卻發現沒有這個 API（AutosaveBlock.MissingApi）：寫一次警告，之後停用（AutosaveBlock.Disabled）。
        /// </summary>
        void UpdateAutosaveBlock()
        {
            if (!GameVersion.Rev6 || _autosave.Disabled) return;
            if (_editing == null) _editing = () => _panel != null && _panel.Editing();
            bool want = false;
            try
            {
                want = AutosaveBlock.Want(_inStore, _panel != null && _panel.Alive, _settings.FollowGame, GameHooks.SaveHooked, _editing);
            }
            catch (Exception e) { LogOnce("判斷要不要擋自動存檔失敗（當成不擋）", e); }
            float now = Time.unscaledTime;
            var call = _autosave.Next(want, now);
            if (call == AutosaveCall.None) return;
            Exception error;
            bool ok;
            bool wasBlocked = _autosave.Blocked;
            if (call == AutosaveCall.Block)
            {
                ok = GameVersion.TryBlockAutosave(AutosaveReason, out error);
                if (ok && _debug) Log.Msg("編輯中：擋住遊戲的自動存檔");
            }
            else
            {
                ok = GameVersion.TryUnblockAutosave(out bool removed, out error);
                if (ok && _debug) Log.Msg($"結束編輯（或離開店鋪、改了存檔點）：解除擋自動存檔{(removed ? "" : "（遊戲那邊已經沒有擋了）")}");
            }
            bool missingApi = !ok && AutosaveBlock.MissingApi(error);
            if (missingApi)
            {
                // 停用後不會再走到這裡，只寫一次。解除的 API 不見而之前擋成了的話，遊戲那邊的擋解除不了
                Log.Warning(call == AutosaveCall.Unblock
                    ? $"這版遊戲沒有解除擋自動存檔的 API，之後不再擋（編輯中遊戲照樣可能自動存檔、結束輸入框"
                      + $"{(wasBlocked ? "；剛才擋住的解除不了，遊戲可能不會自動存檔" : "")}）：{LogPaths.Hide(error)}"
                    : $"這版遊戲沒有擋自動存檔的 API，之後不再擋（編輯中遊戲照樣可能自動存檔、結束輸入框）：{LogPaths.Hide(error)}");
            }
            else if (!ok && call == AutosaveCall.Block && !_blockWarned)
            {
                _blockWarned = true;
                Log.Warning($"擋住遊戲的自動存檔失敗（編輯中遊戲照樣可能自動存檔、結束輸入框）：{LogPaths.Hide(error)}");
            }
            else if (!ok && call == AutosaveCall.Unblock && !_unblockWarned)
            {
                _unblockWarned = true;
                Log.Warning($"解除擋自動存檔失敗（之後每秒再試；一直失敗的話遊戲不會自動存檔）：{LogPaths.Hide(error)}");
            }
            _autosave.Done(call, ok, now, missingApi);
        }

        /// <summary>每 0.5 秒：語言變了就重建介面；這場遊戲（槽位、runID）變了就換一份待辦。</summary>
        void Poll()
        {
            try
            {
                var code = GameState.LocaleCode();
                if (_panel == null || !_panel.Alive || code != _localeCode)
                {
                    _localeCode = code;
                    RebuildPanel();
                }
                // 同一次讀檔的兩個通知只到一個：寫在這次讀檔的對照那行之前
                var loadWarning = _day.CheckLoads(GameHooks.LoadHooked);
                if (loadWarning != null) Log.Warning(loadWarning);
                if (!_modsLogged)
                {
                    _modsLogged = true;
                    LogOtherMods();
                }
                if (GameState.TryGetRun(out int slot, out string runId))
                {
                    bool other = _data == null || _data.Slot != slot || _data.RunId != runId;
                    // 這次進店對同一場打開失敗過（Open 回傳 null）：不每 0.5 秒重試、重寫警告，等讀檔通知（_reload）或下次進店
                    bool failed = _openFailed.HasValue && _openFailed.Value.slot == slot && _openFailed.Value.runId == runId;
                    if (_reload || (other && !failed))
                    {
                        _reload = false;
                        Bind(slot, runId);
                    }
                    // 認出了這一場、_data 也是這一場的（原本就對上，或剛換成這一場）：這次進店起懸浮單才顯示
                    if (_data != null && _data.Slot == slot && _data.RunId == runId) _recognized = true;
                }
                if (IsCurrentRun()) PollDay();
                if (_data != null && !_noEventSystemLogged && UnityEngine.EventSystems.EventSystem.current == null)
                {
                    _noEventSystemLogged = true;
                    Log.Warning("店鋪畫面沒有 EventSystem，懸浮單的按鈕與輸入框會沒有反應");
                }
            }
            catch (Exception e) { LogOnce("更新狀態（換存檔、每日待辦換日）失敗", e); }
        }

        bool _noEventSystemLogged;
        string _lastError;

        /// <summary>每幀或每 0.5 秒都會跑到的地方出錯時，同一個錯誤只記一次，免得洗版。</summary>
        void LogOnce(string what, Exception e)
        {
            var msg = $"{what}：{LogPaths.Hide(e)}";
            if (msg == _lastError) return;
            _lastError = msg;
            Log.Error(msg);
        }

        /// <summary>重建懸浮單：換了語言，或設定頁換了樣式（restyle：設定頁照原本的捲動位置維持開著）。</summary>
        void RebuildPanel(bool restyle = false)
        {
            bool settingsOpen = false, editMode = false;
            float scroll = 0, listScroll = 0;
            if (restyle && _panel != null && _panel.Alive)
            {
                settingsOpen = _panel.SettingsOpen;
                scroll = _panel.SettingsScroll;
                editMode = _panel.EditMode;
                listScroll = _panel.ListScroll;
            }
            _panel?.FlushEdits();
            _panel?.Destroy();
            var font = GameState.FindFont();
            _panel = new TodoPanel(font, _settings, _gate.Changed, OnSettingsChanged, () => _day.SeenDay);
            if (_data != null) _panel.SetData(_data);
            if (restyle) _panel.RestoreView(editMode, listScroll);
            if (settingsOpen) _panel.OpenSettings(scroll);
            if (restyle) Log.Msg($"樣式：{_settings.StyleId}");
            else Log.Msg($"介面：語言 {_localeCode ?? "（未知）"}{(GameState.ZhHantModLoaded() ? "（有繁中 mod）" : "")}，字型 {(font != null ? font.name : "（無）")}，樣式 {_settings.StyleId}");
        }

        void Bind(int slot, string runId)
        {
            _panel?.FlushEdits(); // 打到一半的字先存回原本那份（「跟著遊戲存檔」時只是記下改動，下面重新打開就丟掉了）
            _panel?.StopDragging(); // 正在拖的話，搬過的順序也存回原本那份
            if (_gate.Discard()) Log.Msg("跟著遊戲存檔：讀檔或換了存檔，丟掉還沒存的改動");
            // null＝這一槽的舊待辦是別場遊戲的、封存失敗，待辦檔（或上次沒寫完的 .tmp）讀不了，或封存區這場的待辦搬不回來
            // （Open 寫了警告）：不綁定，懸浮單和還沒綁定時一樣不顯示，免得第一次編輯就把舊待辦蓋掉、或封存的那份再也搬不回來
            _data = _store.Open(slot, runId);
            _day.Bound(); // 剛打開（或重新打開）這一槽：下次對照天數走讀檔的規則；開新遊戲那次的存檔通知不算這一晚的
            _bindTime = Time.unscaledTime;
            _panel?.SetData(_data);
            if (_data == null)
            {
                _openFailed = (slot, runId);
                return;
            }
            _openFailed = null;
            Log.Msg($"存檔槽 {slot}（runID {runId}）：{_data.Items.Count} 項");
        }

    }

    /// <summary>
    /// 官方的 IMod 沒有每幀的回呼，掛一個不隨場景銷毀的 MonoBehaviour 代替 MelonLoader 的 OnUpdate
    /// （1.0.x 的 OnLateUpdate 只給輸入法組字的游標用，2.0.0 拿掉了）。
    /// 例外不丟回 Unity（每個地方自己接住寫 log）。
    /// </summary>
    public sealed class TodoRunner : MonoBehaviour
    {
        internal TodoMod Mod;

        void Update()
        {
            if (Mod != null) Mod.Update();
        }
    }

    /// <summary>
    /// log：遊戲的 ModLog（寫進存檔資料夾的 Player.log，前綴是 manifest 的 Name「[Simple To-Do]:」）。
    /// Init 之前（攔截已經掛上）還沒有 ModLog，那時的訊息丟掉（攔截失敗另外記在 Patches.Failures，Init 時補寫）。
    /// </summary>
    sealed class ModLogger : ILog
    {
        ModLog _log;

        internal void Attach(ModLog log) => _log = log;
        public void Msg(string s) => _log?.Log(s);
        public void Warning(string s) => _log?.Warning(s);
        public void Error(string s) => _log?.Error(s);
    }

    /// <summary>資料檔放存檔資料夾的 ModData\dbfoxtw_todo\，一律透過 ModHelper（不宣告檔案權限；TodoStore 的 IDataFiles）。</summary>
    sealed class ModDataFiles : IDataFiles
    {
        public bool Exists(string path) => ModHelper.ModDataFileExists(TodoMod.ModId, path);
        public string Read(string path) => ModHelper.ReadModDataFileText(TodoMod.ModId, path);
        public void Write(string path, string text) => ModHelper.WriteModDataFileText(TodoMod.ModId, path, text);
        public byte[] ReadBytes(string path) => ModHelper.ReadModDataFileBytes(TodoMod.ModId, path);
        public void WriteBytes(string path, byte[] bytes) => ModHelper.WriteModDataFileBytes(TodoMod.ModId, path, bytes);
        public bool Delete(string path) => ModHelper.DeleteModDataFile(TodoMod.ModId, path);
    }
}
