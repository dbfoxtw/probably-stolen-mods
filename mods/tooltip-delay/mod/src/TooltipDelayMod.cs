using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProbablyStolenTooltipDelay
{
    /// <summary>
    /// 提示框延遲：滑鼠在同一個東西上停滿「延遲」秒數，才讓遊戲顯示提示框（攔截在 Patches.cs，計時規則在 Rules.cs）；
    /// 兩個熱鍵切換「隱藏提示框」與「延遲開關」，按下時畫面上方中央短暫顯示一行字（Hotkeys、Toast）。
    /// 官方格式的 mod（manifest.xml 與 IMod，骨架照一鍵關窗）：遊戲的 mod 載入器先用自己的 Harmony PatchAll，
    /// 再呼叫 Init、OnEnable；結束遊戲、信任清單封鎖或總開關暫停時呼叫 OnDisable。攔截在 Init 跑完之前一律放行（Ready）。
    /// 設定透過 ModConfig，不宣告任何權限；遊戲存檔完全不碰。
    /// </summary>
    public sealed class TooltipDelayMod : IMod
    {
        /// <summary>manifest.xml 的 ID（也是 Mods\ 底下的資料夾名稱）；ModHelper、ModConfig 都用它找這個 mod。</summary>
        internal const string ModId = "dbfoxtw.tooltip-delay";
        /// <summary>遊戲替這個 mod PatchAll 用的 Harmony id（ModLoader：「mod.」＋ID）；除錯模式列 prefix 的先後也用它找自己掛上的方法。</summary>
        internal const string HarmonyId = "mod." + ModId;

        internal static readonly ModLogger Log = new ModLogger();
        /// <summary>計時規則與熱鍵切過的狀態（隱藏、延遲開關只存在記憶體）。</summary>
        internal static readonly TooltipGate Gate = new TooltipGate();
        /// <summary>mod 資料夾裡的 debug 存在時（install.bat 裝的開發版）：換目標、按熱鍵寫進 log。</summary>
        internal static bool Debug;
        /// <summary>Init 跑完了：遊戲在 Init 之前就掛上攔截，這之前攔截一律放行。</summary>
        internal static bool Ready;

        /// <summary>除錯標記讀過了沒（Init 時讀不到 mod 資料夾，見 EnsureDebugFlag）。</summary>
        static bool _debugChecked;
        /// <summary>除錯標記讀過了（Debug 是最後的值）：攔截列 prefix 的先後要等到這時候（Patches.LogPrefixOrderOnce）。</summary>
        internal static bool DebugChecked => _debugChecked;
        static readonly HashSet<string> _errorsLogged = new HashSet<string>();

        public void Init(ModManifest manifest)
        {
            Log.Attach(new ModLog(manifest));
            Settings.Init();
            // 每幀的工作（讀熱鍵、提示訊息淡出）交給一個不隨場景銷毀的物件：官方的 IMod 沒有每幀的回呼
            var go = new GameObject("TooltipDelay");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<TooltipDelayRunner>();
            SceneManager.sceneLoaded += OnSceneLoaded;
            LogPatches();
            Log.Msg($"設定（ModConfigs\\{ModId}.json）：{Settings.Describe()}");
            Ready = true;
        }

        /// <summary>沒有要做的：設定（含兩個熱鍵）與每幀的物件都在 Init 建好。</summary>
        public void OnEnable() { }

        /// <summary>
        /// 遊戲結束時（ModLoader.OnApplicationQuit）呼叫；遊戲執行中也會：官方的信任清單封鎖這個 mod、或開發者的總開關暫停全部 mod 時
        /// （ModLoader.ReapplyListVerdicts → StopRunningMod(callOnDisable: true)），之後遊戲解除這個 mod 的攔截、銷毀 mod 組件型別的物件。
        /// 那時提示訊息（Toast，DontDestroyOnLoad）剛好在顯示的話會留在畫面上到重開遊戲；要同時遇上封鎖與按熱鍵後 1.5 秒內，
        /// 幾乎不會發生，不另外收。
        /// </summary>
        public void OnDisable()
        {
            Ready = false;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        /// <summary>
        /// PatchAll 是遊戲做的，這裡只把結果寫進 log：預期 Patches.Expected 個方法（ItemTooltipHandler.OnEventUpdate、
        /// TooltipManager.SetAndShowTooltip(string, Component)）。目標不見了 PatchAll 會丟例外、整個 mod 不能啟用，
        /// 所以數到的不同只會是遊戲改了 Harmony 的行為，寫警告。
        /// </summary>
        static void LogPatches()
        {
            try
            {
                var names = new List<string>();
                foreach (var m in new Harmony(HarmonyId).GetPatchedMethods())
                {
                    var ps = m.GetParameters();
                    names.Add($"{m.DeclaringType.Name}.{m.Name}({string.Join(", ", Array.ConvertAll(ps, p => p.ParameterType.Name))})");
                }
                names.Sort(StringComparer.Ordinal);
                if (names.Count != Patches.Expected) Log.Warning($"攔截的方法和預期的不同（預期 {Patches.Expected} 個）：{string.Join("、", names)}");
                else Log.Msg($"已攔截 {names.Count} 個方法：{string.Join("、", names)}");
            }
            catch (Exception e) { Log.Warning($"列出攔截的方法失敗：{e.Message}"); }
        }

        /// <summary>
        /// 除錯標記（mod 資料夾的 debug）。Init 時遊戲還沒把這個 mod 登記進 ModLoader.Mods（Init 回來之後才登記），
        /// ModHelper 找不到 mod 資料夾，所以延到第一個場景載入或第一幀才讀。
        /// 讀到時把兩個秒數與兩個鍵記一次（Init 那行正式版也有；這行標出除錯模式開著）。
        /// </summary>
        static void EnsureDebugFlag()
        {
            if (_debugChecked || ModHelper.GetModFolder(ModId) == null) return;
            _debugChecked = true;
            try { Debug = ModHelper.ModFileExists(ModId, "debug"); }
            catch (Exception e) { Log.Warning($"讀取除錯標記失敗：{e.Message}"); }
            if (Debug) Log.Msg($"除錯模式：換目標、按熱鍵會寫進 log；{Settings.Describe()}");
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            try { EnsureDebugFlag(); }
            catch (Exception e) { LogOnce($"場景 {scene.name} 載入後的處理", e); }
        }

        /// <summary>每幀（TooltipDelayRunner.Update）：讀熱鍵、提示訊息淡出。</summary>
        internal static void Tick()
        {
            if (!Ready) return;
            try
            {
                EnsureDebugFlag();
                Toast.Tick();
                Hotkeys.Tick();
            }
            catch (Exception e) { LogOnce("每幀的處理（熱鍵、提示訊息）", e); }
        }

        internal static void DebugLog(string msg)
        {
            if (Debug) Log.Msg(msg);
        }

        /// <summary>同一處、同一種例外只記一次（每幀都會跑的地方出錯時不洗版）。</summary>
        internal static void LogOnce(string what, Exception e)
        {
            if (!_errorsLogged.Add(what + "|" + e.GetType().FullName)) return;
            Log.Error($"{what}出錯（之後同類錯誤不再記）：{e}");
        }
    }

    /// <summary>官方的 IMod 沒有每幀的回呼，掛一個不隨場景銷毀的 MonoBehaviour 代替。</summary>
    public sealed class TooltipDelayRunner : MonoBehaviour
    {
        void Update() => TooltipDelayMod.Tick();
    }

    /// <summary>
    /// log：遊戲的 ModLog（寫進存檔資料夾的 Player.log，前綴是 manifest 的 Name「[Tooltip Delay]:」）。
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
