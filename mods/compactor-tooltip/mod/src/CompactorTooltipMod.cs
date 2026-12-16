using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine.SceneManagement;

namespace ProbablyStolenCompactorTooltip
{
    /// <summary>
    /// 壓塊提示：拿著廢料壓塊機、零件整理器或繞線器指著材料時，滑鼠旁的提示多寫工具裡那種材料的壓塊數量；1.1.0 起拿壓塊指著同種壓塊時也寫被指的那塊（攔截在 Patches.cs、拖曳的在 DragTooltip.cs，挑哪一行的規則在 TooltipLines.cs）。
    /// 官方格式的 mod（manifest.xml 與 IMod，骨架照提示框延遲）：遊戲的 mod 載入器先用自己的 Harmony PatchAll，
    /// 再呼叫 Init、OnEnable；結束遊戲、信任清單封鎖或總開關暫停時呼叫 OnDisable。攔截在 Init 跑完之前一律放行（Ready）。
    /// 不做設定、不寫任何檔、不宣告任何權限；遊戲存檔完全不碰。
    /// </summary>
    public sealed class CompactorTooltipMod : IMod
    {
        /// <summary>manifest.xml 的 ID（也是 Mods\ 底下的資料夾名稱）；ModHelper 用它找這個 mod。</summary>
        internal const string ModId = "dbfoxtw.compactor-tooltip";
        /// <summary>遊戲替這個 mod PatchAll 用的 Harmony id（ModLoader：「mod.」＋ID）。</summary>
        const string HarmonyId = "mod." + ModId;

        internal static readonly ModLogger Log = new ModLogger();
        /// <summary>mod 資料夾裡的 debug 存在時（install.bat 裝的開發版）：情況與壓塊數量變了就寫進 log。</summary>
        internal static bool Debug;
        /// <summary>Init 跑完了：遊戲在 Init 之前就掛上攔截，這之前攔截一律放行。</summary>
        internal static bool Ready;

        /// <summary>除錯標記讀過了沒（Init 時讀不到 mod 資料夾，見 EnsureDebugFlag）。</summary>
        static bool _debugChecked;
        static readonly HashSet<string> _errorsLogged = new HashSet<string>();

        public void Init(ModManifest manifest)
        {
            Log.Attach(new ModLog(manifest));
            SceneManager.sceneLoaded += OnSceneLoaded;
            LogPatches();
            // 拖曳的兩個攔截用 Prepare 找目標，找不到時 PatchAll 略過它們（那時還沒有 log），這裡補記。
            // 兩個各管一半：能用時的綠字靠 UseItemOnOtherItem（不看 Drag 有沒有掛上），不能用時自己補的提示靠 Drag，警告照實際少掉的寫
            if (!DragPatch.Found) Log.Warning($"找不到 {DragPatch.Target}，拖曳到不能用的東西上時不補提示、不顯示壓塊數量（拖曳到能用的東西上、使用、裝備照常）");
            if (!UseItemPatch.Found) Log.Warning($"找不到 {UseItemPatch.Target}，拖曳到能用的東西上時綠字下面不加壓塊數量（拖曳到不能用的東西上、使用、裝備照常）");
            Ready = true;
        }

        /// <summary>沒有要做的：沒有設定，也不需要每幀的物件（加字的時機跟著遊戲組提示的那一刻）。</summary>
        public void OnEnable() { }

        /// <summary>
        /// 遊戲結束時（ModLoader.OnApplicationQuit）呼叫；遊戲執行中也會：官方的信任清單封鎖這個 mod、或開發者的總開關暫停全部 mod 時，
        /// 之後遊戲解除這個 mod 的攔截。這個 mod 沒有留在畫面上的東西，停掉攔截就好。
        /// </summary>
        public void OnDisable()
        {
            Ready = false;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        /// <summary>
        /// PatchAll 是遊戲做的，這裡只把結果寫進 log：預期 Patches.Expected 個方法（RichTextBuilder.Build；拖曳的 ItemMouseDragHandler.Drag、RichTextGenerator.UseItemOnOtherItem 找不到時少掛）。
        /// 屬性寫死的 Build 不見了 PatchAll 會丟例外、整個 mod 不能啟用；拖曳的兩個用 Prepare，找不到只是少掛，數到的不同多半是這個（Init 另外記是哪一個）。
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
        /// ModHelper 找不到 mod 資料夾，所以延到第一個場景載入、或第一次要加字時才讀（沒有每幀的物件）。
        /// </summary>
        internal static void EnsureDebugFlag()
        {
            if (_debugChecked || ModHelper.GetModFolder(ModId) == null) return;
            _debugChecked = true;
            try { Debug = ModHelper.ModFileExists(ModId, "debug"); }
            catch (Exception e) { Log.Warning($"讀取除錯標記失敗：{e.Message}"); }
            if (Debug) Log.Msg("除錯模式：拿著工具或材料指著東西時，情況、各塊壓塊的數量、有沒有空位變了就寫進 log");
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            try { EnsureDebugFlag(); }
            catch (Exception e) { LogOnce($"場景 {scene.name} 載入後的處理", e); }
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

    /// <summary>
    /// log：遊戲的 ModLog（寫進存檔資料夾的 Player.log，前綴是 manifest 的 Name「[Compactor Tooltip]:」）。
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
