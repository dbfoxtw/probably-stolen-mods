using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenCloseAllWindows
{
    /// <summary>一鍵關閉的三組範圍。</summary>
    enum Category
    {
        /// <summary>箱子、機器的格子視窗（PixelWindow，有所屬物品）。文件類型的容器（導師手冊）也算這組。</summary>
        Container,
        /// <summary>「文件」類物品打開的紙張面板。</summary>
        Document,
        /// <summary>其他所有 ESC 能關的（日曆、平板、電話、掃描器、營業結束、其他 mod 允許 ESC 關的視窗…）。</summary>
        Other,
    }

    /// <summary>三組各自開不開（設定檔）。</summary>
    readonly struct Scope
    {
        public readonly bool Containers, Documents, Others;

        public Scope(bool containers, bool documents, bool others)
        {
            Containers = containers;
            Documents = documents;
            Others = others;
        }

        public bool Includes(Category c) => c switch
        {
            Category.Container => Containers,
            Category.Document => Documents,
            _ => Others,
        };

        public override string ToString() => $"箱子機器={Containers}、文件={Documents}、其他={Others}";
    }

    /// <summary>不碰 Unity 的判斷規則，離線測試（mod\verify）直接測。</summary>
    static class Rules
    {
        /// <summary>
        /// 營業結束畫面的 EndOfDayUIManager.CloseUI 要傳的參數；認不得的簽名回傳 null（不叫）。
        /// 遊戲 VERSION 100-REV10 起是 CloseUI(bool restorePaperUI = true)，REV9 以前沒有參數。選用參數是編譯時補上的，
        /// 程式裡直接寫 eod.CloseUI() 會綁死編譯時那一版的簽名（2.1.0 對 REV9 建置，在 REV10 找不到沒有參數的那個，
        /// 整個關面板的方法都不能跑），所以照遊戲實際的參數用反射叫，兩版都能用（GameWindows.CloseEndOfDay）。
        /// restorePaperUI 的值見 EndOfDayRestorePaperUI。
        /// </summary>
        internal static object[] EndOfDayCloseArgs(Type[] parameterTypes, bool restorePaperUI)
        {
            if (parameterTypes == null) return null;
            if (parameterTypes.Length == 0) return new object[0];
            if (parameterTypes.Length == 1 && parameterTypes[0] == typeof(bool)) return new object[] { restorePaperUI };
            return null;
        }

        /// <summary>
        /// 一鍵關閉關營業結束畫面時的 restorePaperUI：一律 true，照 Esc（遊戲 REV10 起才有差）。
        /// 遊戲睡覺時把 paper 層開著的東西記下來、只 SetActive(false) 收起來，營業結束畫面關掉時傳 true 就開回來，
        /// 傳 false 不開回來，之後也不會（要進到隔天得再睡一次，那時遊戲把清單清掉重記，PaperUIManager.CloseAllPaperUIForSleep）。
        /// 開回來以後 WindowCloser 照範圍關：範圍含文件時全部同一幀開了又關，看起來沒跳回來；不含文件時文件留著。
        /// 不傳 false 的原因（2026-11-05 兩次審查）：false 的話睡前收起來的文件在「不關文件」時回不來，和設定相反；
        /// 而且漏斗、儲物協調器、鑑定清單這類官方框架的視窗會卡在「看不見、遊戲卻以為開著」（沒走 Close()），
        /// 再點那台機器第一下會去關看不見的視窗。代價：睡前開著電話的話，開回來再關會響一聲掛電話音。
        /// </summary>
        internal const bool EndOfDayRestorePaperUI = true;

        /// <summary>
        /// 遊戲裡「文件」類物品打開的紙張面板（CanvasPaperUI 底下的 GameObject 名稱）。
        /// 只列 Demo 拿得到的（官方規定：公開的程式碼不點名未發布的內容）；其他文件物品（正式版或其他 mod 加的）打開的面板，
        /// 由 DocumentTracker 在物品打開它時記下。
        /// </summary>
        internal static readonly HashSet<string> DocumentPanels = new HashSet<string>(StringComparer.Ordinal)
        {
            "_NewspaperPanel", "_TutorialNote", "_MultiPage",
            "_CigaretteGuide", "_CigaretteColorPanel", "_StampGuide", "_InjectorGuide", "_AugGuide",
            "_LotteryInfographic", "_RepublicLogoCheckPanel",
            "_ContractPanel", "_SlipPanel", "_GeneralSlipPanel", "_SecSlip", "_Handnote",
            "_JoeCard", "_BrewerCard", "_MiningCard", "_PharmaCard", "_ChemCard", "_RevCard",
            "_WantedPanel", "_SecurityRecord", "_ExchangePanel", "_LogPanel", "_Scratch",
        };

        /// <summary>
        /// 確定不是文件物品打開的紙張面板（店裡的固定物件、工具、電話、營業結束…）。文件物品啟用時剛好有這些面板打開
        /// （例如早上自動打開的日曆），也不會被 DocumentTracker 誤記成文件（2026-10-13 審查發現）。
        /// </summary>
        internal static readonly HashSet<string> OtherPanels = new HashSet<string>(StringComparer.Ordinal)
        {
            "_AdvCalendar", "_ClientelePanel", "_NegociationPanel", "_BargainSubPanel", "_SellConfirm", "_Phone",
            "_Commissary", "_WildUpgrade", "_ReputationPanel", "_RecorderPanel", "_MarketplaceRquestPC",
            "_InspectionUI", "_LabelerPanel", "_LabelerBluePanel", "_WaterScannerPanel", "_ChemScannerPanel",
            "_WaterTestingStripPanel", "_PlantAnalyser", "_EndOfDayPanel",
            // 正式版的平板（交易）、議價、營業結束改用官方 UI 框架做，執行時建的根物件叫這些名字
            "NegotiationTablet", "BargainPanel", "EndOfDayTablet",
        };

        /// <summary>CanvasPaperUI 底下不是視窗的東西：營業結束時的全畫面遮罩（跟著營業結束一起關）。</summary>
        internal const string BackingBlock = "_BackingBlock";

        /// <summary>
        /// 紙張面板屬於哪一組：文件名單上的算文件、確定不是的算其他；兩邊都不認得的，被文件物品打開過就算文件，否則算其他。
        /// </summary>
        internal static Category PanelCategory(string name, bool openedByDocument)
        {
            if (name != null && DocumentPanels.Contains(name)) return Category.Document;
            if (name != null && OtherPanels.Contains(name)) return Category.Other;
            return openedByDocument ? Category.Document : Category.Other;
        }

        /// <summary>格子視窗屬於哪一組：有所屬物品的是箱子／機器，沒有的（對話選項、右鍵選單）算「其他」。</summary>
        internal static Category WindowCategory(bool hasOwnerItem) => hasOwnerItem ? Category.Container : Category.Other;

        /// <summary>一鍵關閉要不要關它：鎖住的不關（鎖頭只在箱子／機器視窗），其他看那一組開了沒。</summary>
        internal static bool ShouldClose(Category c, bool locked, Scope scope) => !locked && scope.Includes(c);

        /// <summary>
        /// 這場遊戲的鎖現在有沒有作用（ESC 與 25 個上限的攔截先看這個，沒有就照原版）：設定「顯示鎖頭」關著時一律沒有，
        /// 鎖的紀錄留著、只是不算數。
        /// </summary>
        internal static bool LocksInEffect(bool showLocks, int lockedCount) => showLocks && lockedCount > 0;

        /// <summary>
        /// 一個視窗算不算鎖住：「顯示鎖頭」關著時都不算；太窄、不放鎖頭的機器樣式視窗不算（畫面上沒有鎖頭就不保護）；
        /// 編號 0（還沒發編號）的物品不可能鎖過；其他看鎖的紀錄。
        /// </summary>
        internal static bool CountsAsLocked(bool showLocks, bool hasRoomForLock, int itemId, bool idLocked) =>
            showLocks && hasRoomForLock && itemId != 0 && idLocked;

        /// <summary>
        /// 讀檔後要丟掉的鎖：遊戲的物品編號計數器（PlayerStore.currentUniqueId，先加 1 再回傳，所以發過的編號都 ≤ 它）
        /// 只在睡覺存檔時寫進存檔。今天才發的編號鎖住後沒睡覺就讀檔，計數器退回去，之後那個編號會發給別的物品，
        /// 那個物品就會莫名其妙變成鎖住（2026-10-13 審查發現）。所以編號大於計數器的鎖在讀檔後都不算數。
        /// 固定設施是負數編號，不受影響。
        /// </summary>
        internal static bool IsStale(int id, int currentUniqueId) => id > currentUniqueId;

        /// <summary>
        /// 多選時一鍵關閉要不要擋（GameWindows.CanAct）：hasSelection＝ItemMultiSelectHandler.HasSelection（不是 Idle），
        /// mouseHeld＝多選的鍵（滑鼠左鍵）按著。拉框、準備拉框、準備拖、拖一組都要一直按著，這時擋（拖一組時關掉會把來源視窗關掉）；
        /// 選好、放開（Selected）時鍵沒按著，照常一鍵關（遊戲的儲物協調器也不管選取）。
        /// </summary>
        internal static bool MultiSelectBlocks(bool hasSelection, bool mouseHeld) => hasSelection && mouseHeld;

        /// <summary>
        /// settings.json 的 key 對到哪一個按鍵名稱（2.3.1 起，GPT 發布審查 2026-12-13-1214-release #3）：只收剛好是一個名稱的（不分大小寫、
        /// 前後空白不算），回傳 names 裡那個名稱原本的寫法；對不到回傳 null。不用 Enum.TryParse：它也收逗號分隔的多個名稱、把數值做 OR
        /// （「A,B」＝97|98＝99，就是 C，還通過 IsDefined），也收「+99」這種數字字串。names 由呼叫的人給（遊戲裡是 Enum.GetNames(typeof(KeyCode))），
        /// 這裡不碰 Unity，離線測試直接測。
        /// </summary>
        internal static string MatchKeyName(string s, IEnumerable<string> names)
        {
            s = (s ?? "").Trim();
            if (s.Length == 0 || names == null) return null;
            foreach (var n in names)
                if (string.Equals(n, s, StringComparison.OrdinalIgnoreCase)) return n;
            return null;
        }

        /// <summary>例外訊息裡存檔資料夾換成的代稱（HidePaths）。</summary>
        internal const string SaveFolderAlias = "<存檔資料夾>";

        /// <summary>例外訊息裡使用者資料夾（X:\Users\名稱）換成的代稱（HidePaths）。</summary>
        internal const string UserFolderAlias = "<使用者資料夾>";

        /// <summary>
        /// X:\Users\名稱、X:/Users/名稱（不分大小寫）。名稱到下一個斜線、引號或換行為止（路徑停在使用者資料夾本身時，
        /// 例外訊息通常用引號把路徑括起來）。不用 RegexOptions.Compiled：那會在執行時產生程式碼，只在讀寫失敗時用，不在意速度。
        /// 已知的限制（照視窗分頁 2.8.1 搬來，那邊只讀審查提的；只影響存檔資料夾以外的路徑，鎖檔與 settings.json 都在存檔資料夾底下，
        /// HidePaths 先換掉了）：名稱裡有 ' 時只換到 ' 前面（C:\Users\O'Brien → 代稱'Brien）；同一行第一個路徑停在使用者資料夾本身、
        /// 後面沒有斜線時，名稱一路吃到下一個斜線，第二個路徑的名稱會露出來。之後拿到別處用要知道。
        /// </summary>
        static readonly Regex UserFolder = new Regex(@"[A-Za-z]:[\\/]+Users[\\/]+[^\\/'""\r\n]+",
                                                     RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>
        /// 讀寫檔案失敗的例外訊息去掉玩家的路徑（2.3.1 起，GPT 整個審查 2026-12-05 主線補的第 1 條，照視窗分頁 2.8.1）：Mono 的 IO 例外訊息含完整路徑
        /// （「Sharing violation on path C:\Users\名稱\AppData\LocalLow\…\slot_132.json」），玩家回報問題時會貼 Player.log，
        /// 遊戲自己不寫使用者路徑。鎖檔（LockStore、LockSession）與 settings.json（Settings）讀寫失敗的警告都經過它。
        /// saveRoot 是存檔資料夾（Application.persistentDataPath，由碰 Unity 的呼叫端給；null 或空的就只換使用者資料夾）：
        /// Unity 給的是正斜線、例外訊息是反斜線（Path.Combine 接出來的還可能混著），所以每個分隔符兩種都認，也不分大小寫（Windows 的路徑不分）。
        /// 先換存檔資料夾（比較具體，換完剩下的是 ModData\… 這種看得出是哪個檔的相對路徑），再用正規式把其他路徑裡的使用者資料夾換掉。
        /// 不用 System.Environment 找使用者資料夾：官方掃描可能把它算成要宣告的權限或可疑的呼叫。
        /// null 或空的訊息回傳「沒有訊息」（警告裡還看得出有這回事）。
        /// </summary>
        internal static string HidePaths(string message, string saveRoot)
        {
            if (string.IsNullOrEmpty(message)) return "沒有訊息";
            var s = message;
            var parts = (saveRoot ?? "").Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length > 0)
            {
                var lead = saveRoot.StartsWith("\\", StringComparison.Ordinal) || saveRoot.StartsWith("/", StringComparison.Ordinal) ? @"[\\/]+" : "";
                // 結尾要接斜線、引號或訊息結束：不然「…\Probably Stolen Demo\x」會被換成「代稱 Demo\x」，看起來像別的資料夾
                var pattern = lead + string.Join(@"[\\/]+", parts.Select(Regex.Escape)) + @"(?=[\\/'""]|$)";
                // 代稱裡沒有 $，不用另外跳脫取代字串
                s = Regex.Replace(s, pattern, SaveFolderAlias, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            }
            return UserFolder.Replace(s, UserFolderAlias);
        }
    }
}
