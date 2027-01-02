using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProbablyStolenPrinterChipHelper
{
    /// <summary>
    /// 晶片助手：3D 印表機晶片與 3D 印表機的提示框加上產物的資訊（ChipTooltip.cs，Postfix GameItemElement.GetTooltipBasic 接在提示框最後；
    /// 找不到時退回官方事件 ModHook.OnCreateTooltipLate）；可編程3D印表機晶片換成新的編程選單（ChipMenu.cs，Harmony 屬性 patch
    /// ProgrammableChipHelper 私有的 OpenWindow）；在新選單的搜尋框打字時擋掉空白鍵與 Esc（SearchKeys.cs）；
    /// 1.1.0 起客人賣的 3D 印表機晶片在售價下面寫「已有／還沒有這個配方」（RecipeCheck.cs，官方事件 ModHook.OnCreateTooltipEarly）；
    /// 1.2.0 起產物那段寫店裡已有幾個、新選單可以照已有數量排（ProductStock.cs）。兩個共用店裡物品的清單（StoreItems.cs，一秒收一次）。
    /// 官方格式的 mod（manifest.xml 與 IMod，骨架照壓塊提示）：遊戲的 mod 載入器先用自己的 Harmony PatchAll，
    /// 再呼叫 Init、OnEnable；結束遊戲、信任清單封鎖或總開關暫停時呼叫 OnDisable。攔截在 Init 跑完之前一律放行（Ready）。
    /// 設定透過 ModConfig，不寫任何檔、不宣告任何權限；mod 自己不碰存檔（新選單的啟用、刪除、掃描呼叫遊戲自己的方法，和原版一樣改晶片）。
    /// </summary>
    public sealed class PrinterChipHelperMod : IMod
    {
        /// <summary>manifest.xml 的 ID（也是 Mods\ 底下的資料夾名稱）；ModHelper、ModConfig 都用它找這個 mod。</summary>
        internal const string ModId = "dbfoxtw.printer-chip-helper";
        /// <summary>遊戲替這個 mod PatchAll 用的 Harmony id（ModLoader：「mod.」＋ID）。</summary>
        const string HarmonyId = "mod." + ModId;
        /// <summary>
        /// 預期掛上的方法數（LogPatches 比對）：GameItemElement.GetTooltipBasic()、ProgrammableChipHelper.OpenWindow(GameItem, bool)、
        /// KeyBindHelper.GetKeyDown(string)、KeyBindHelper.GetBackDown()、StoreUIManager.IsTextFieldFocused()、StoreUIManager.ResolveEscape()。
        /// 都用 Prepare＋TargetMethod 找，找不到的略過（CheckTargets 記警告），這裡扣掉。「已有這個配方」（1.1.0）用官方事件，不算在這裡。
        /// </summary>
        const int ExpectedPatches = 6;

        internal static readonly ModLogger Log = new ModLogger();
        /// <summary>mod 資料夾裡的 debug 存在時（install.bat 裝的開發版）：提示框組了哪個產物、新選單開了幾列寫進 log。</summary>
        internal static bool Debug;
        /// <summary>Init 跑完了：遊戲在 Init 之前就掛上攔截，這之前攔截一律放行。</summary>
        internal static bool Ready;

        /// <summary>除錯標記讀過了沒（Init 時讀不到 mod 資料夾，見 EnsureDebugFlag）。</summary>
        static bool _debugChecked;
        static readonly HashSet<string> _errorsLogged = new HashSet<string>();
        /// <summary>退路的官方事件 OnCreateTooltipLate 訂了沒（GetTooltipBasic 找不到時才訂）。</summary>
        static bool _hooked;
        /// <summary>「已有這個配方」的官方事件 OnCreateTooltipEarly 訂了沒（一律訂，只訂一次）。</summary>
        static bool _earlyHooked;

        public void Init(ModManifest manifest)
        {
            Log.Attach(new ModLog(manifest));
            Settings.Init();
            // 新選單打字時的延遲篩選、重建後還原捲動位置要每幀的物件：官方的 IMod 沒有每幀的回呼，
            // 自己的元件上的協程不算 threads（官方格式寫法.md「不宣告權限」）
            var go = new GameObject("PrinterChipHelper");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<Runner>();
            SceneManager.sceneLoaded += OnSceneLoaded;
            int missing = CheckTargets();
            LogPatches(ExpectedPatches - missing);
            Log.Msg($"設定（ModConfigs\\{ModId}.json）：{Settings.Describe()}");
            Ready = true;
        }

        /// <summary>
        /// 兩件事各自判斷（放 OnEnable：遊戲在 Init 成功後才呼叫；各自只訂一次）：
        /// 1. 「已有這個配方」（1.1.0）：一律訂官方事件 OnCreateTooltipEarly（遊戲在價格那幾行之後觸發，這行要在售價下面；_earlyHooked）。
        /// 2. 退路：GetTooltipBasic 的 Postfix 目標找不到（遊戲改了這個私有方法）時才訂官方事件 OnCreateTooltipLate（產物那段加在晶片說明前面）。
        ///    找得到時不訂：兩條路同時只能有一條在加，不然會加兩次（_hooked）。
        /// 訂事件各放一個 NoInlining 的小方法、這裡 try/catch 叫：遊戲將來拿掉某個事件時，JIT 失敗只發生在那個小方法、這裡接得到；
        /// 寫在 OnEnable 本身的話，OnEnable 整個 JIT 失敗、例外丟給遊戲的 ModLoader，整個 mod 會被卸掉（產物資訊、新選單也沒了）。
        /// 旗標只在真的訂上時才設。Early 訂不上時「已有這個配方」關掉（RecipeCheck.Disabled），其他照常。
        /// </summary>
        public void OnEnable()
        {
            if (!_earlyHooked)
            {
                try
                {
                    HookEarly();
                    _earlyHooked = true;
                }
                catch (Exception e)
                {
                    RecipeCheck.Disabled = true;
                    Log.Warning($"訂不上官方事件 OnCreateTooltipEarly（遊戲可能改了，{e.GetType().Name}：{e.Message}），客人的晶片提示框不寫「已有這個配方」；產物資訊與新選單照常");
                }
            }
            if (!_hooked && TooltipBasicPatch.Target == null)
            {
                try
                {
                    HookLate();
                    _hooked = true;
                }
                catch (Exception e)
                {
                    Log.Warning($"訂不上官方事件 OnCreateTooltipLate（遊戲可能改了，{e.GetType().Name}：{e.Message}），GetTooltipBasic 也找不到，提示框不加產物資訊；新選單照常");
                }
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void HookEarly() => ModHook.OnCreateTooltipEarly += RecipeCheck.OnCreateTooltipEarly;

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void UnhookEarly() => ModHook.OnCreateTooltipEarly -= RecipeCheck.OnCreateTooltipEarly;

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void HookLate() => ModHook.OnCreateTooltipLate += ChipTooltip.OnCreateTooltipLate;

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void UnhookLate() => ModHook.OnCreateTooltipLate -= ChipTooltip.OnCreateTooltipLate;

        /// <summary>
        /// 遊戲結束時（ModLoader.OnApplicationQuit）呼叫；遊戲執行中也會：官方的信任清單封鎖這個 mod、或開發者的總開關暫停全部 mod 時，
        /// 之後遊戲解除這個 mod 的攔截與事件。那時新選單開著的話留在畫面上，按 X 或 Esc 照樣關得掉（關窗的回呼是 mod 自己的，不靠攔截）。
        /// </summary>
        public void OnDisable()
        {
            Ready = false;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            // 退訂也各自 try（同 OnEnable），失敗只記警告、不丟出去。退訂失敗只會是事件不見了（JIT 失敗），那時下次 OnEnable 也訂不上，旗標照樣清掉
            if (_hooked)
            {
                try { UnhookLate(); }
                catch (Exception e) { Log.Warning($"退訂官方事件 OnCreateTooltipLate 失敗：{e.Message}"); }
                _hooked = false;
            }
            if (_earlyHooked)
            {
                try { UnhookEarly(); }
                catch (Exception e) { Log.Warning($"退訂官方事件 OnCreateTooltipEarly 失敗：{e.Message}"); }
                _earlyHooked = false;
            }
        }

        /// <summary>
        /// 攔截的目標有沒有找到（Prepare 在 Init 之前跑、那時還沒有 log，結果存在各 patch 類別的 Target，這裡才寫）。
        /// 找不到的那個 patch 遊戲已經略過：OpenWindow 不見時新選單當作關掉（可編程晶片照原版的視窗，提示框照常）；
        /// GetTooltipBasic 不見時改訂官方事件（OnEnable）；取鍵與打字判斷的方法不見時只是打字時少擋那一條路。回傳找不到的個數。
        /// </summary>
        static int CheckTargets()
        {
            int missing = 0;
            try
            {
                if (TooltipBasicPatch.Target == null)
                {
                    missing++;
                    Log.Warning("找不到 GameItemElement.GetTooltipBasic()（遊戲可能改了），產物資訊改用官方事件 OnCreateTooltipLate，加在晶片與印表機自己的說明前面");
                }
                if (OpenWindowPatch.Target == null)
                {
                    missing++;
                    ChipMenu.Disabled = true;
                    Log.Warning("找不到 ProgrammableChipHelper.OpenWindow(GameItem, Boolean)（遊戲可能改了），新的編程選單關掉，可編程晶片的視窗照原版");
                }
                if (AdvanceKeyPatch.Target == null)
                {
                    missing++;
                    Log.Warning("找不到 KeyBindHelper.GetKeyDown(String)（遊戲可能改了），在新選單的搜尋框打字時不擋空白鍵");
                }
                if (BackKeyPatch.Target == null)
                {
                    missing++;
                    Log.Warning("找不到 KeyBindHelper.GetBackDown()（遊戲可能改了），在新選單的搜尋框打字時不擋 Esc");
                }
                if (TextFieldFocusedPatch.Target == null)
                {
                    missing++;
                    Log.Warning("找不到 StoreUIManager.IsTextFieldFocused()（遊戲可能改了），在新選單的搜尋框按 Esc 結束打字的那一幀，遊戲不會當成正在打字");
                }
                if (ResolveEscapePatch.Target == null)
                {
                    missing++;
                    Log.Warning("找不到 StoreUIManager.ResolveEscape()（遊戲可能改了），在新選單的搜尋框打字時按 Esc 少一層保護");
                }
            }
            catch (Exception e) { Log.Warning($"檢查攔截的目標失敗：{e.Message}"); }
            return missing;
        }

        /// <summary>
        /// PatchAll 是遊戲做的，這裡只把結果寫進 log：預期的方法數（找不到目標、略過的已經扣掉）。數到的不同只會是遊戲改了 Harmony 的行為，寫警告。
        /// </summary>
        static void LogPatches(int expected)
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
                if (names.Count != expected) Log.Warning($"攔截的方法和預期的不同（預期 {expected} 個）：{string.Join("、", names)}");
                else Log.Msg($"已攔截 {names.Count} 個方法：{string.Join("、", names)}");
            }
            catch (Exception e) { Log.Warning($"列出攔截的方法失敗：{e.Message}"); }
        }

        /// <summary>
        /// 除錯標記（mod 資料夾的 debug）。Init 時遊戲還沒把這個 mod 登記進 ModLoader.Mods（Init 回來之後才登記），
        /// ModHelper 找不到 mod 資料夾，所以延到第一個場景載入、或第一次組提示框、開選單時才讀。
        /// </summary>
        internal static void EnsureDebugFlag()
        {
            if (_debugChecked || ModHelper.GetModFolder(ModId) == null) return;
            _debugChecked = true;
            try { Debug = ModHelper.ModFileExists(ModId, "debug"); }
            catch (Exception e) { Log.Warning($"讀取除錯標記失敗：{e.Message}"); }
            if (Debug) Log.Msg("除錯模式：提示框組了哪個產物、新選單開了幾列、快取建了哪些項目、搜尋框打字時 Esc 從哪條路收到與擋了幾次、店裡的物品收集了幾個、「已有這個配方」收集到店裡幾種晶片寫進 log");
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
    /// log：遊戲的 ModLog（寫進存檔資料夾的 Player.log，前綴是 manifest 的 Name「[Printer Chip Helper]:」）。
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
