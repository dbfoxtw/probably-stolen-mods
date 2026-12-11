using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenTodo
{
    /// <summary>
    /// 寫進 log 的例外訊息去掉玩家的路徑（2.2.2 起，照視窗分頁 2.8.1 的 Rules.HidePaths）：Mono 的 IO 例外訊息含完整路徑
    /// （「Sharing violation on path C:\Users\名稱\AppData\LocalLow\…\slot_9.json」），2.2.1 起說明頁請玩家把 [Simple To-Do] 的 log
    /// 貼到公開的留言，路徑裡的 Windows 使用者名稱就跟著公開了；遊戲自己不寫使用者路徑。
    /// 不碰 Unity：存檔資料夾（Application.persistentDataPath）由 TodoMod.Init 設進 <see cref="SaveRoot"/>，離線測試直接傳。
    /// </summary>
    static class LogPaths
    {
        /// <summary>例外訊息裡存檔資料夾換成的代稱（和視窗分頁相同）。</summary>
        internal const string SaveFolderAlias = "<存檔資料夾>";

        /// <summary>例外訊息裡使用者資料夾（X:\Users\名稱）換成的代稱（和視窗分頁相同）。</summary>
        internal const string UserFolderAlias = "<使用者資料夾>";

        /// <summary>
        /// 存檔資料夾（Application.persistentDataPath）：TodoMod.Init 一開頭設。在那之前（PatchAll 時的攔截失敗）是 null，只換使用者資料夾。
        /// </summary>
        internal static string SaveRoot;

        /// <summary>
        /// X:\Users\名稱、X:/Users/名稱（不分大小寫）。名稱到下一個斜線、引號或換行為止（路徑停在使用者資料夾本身時，
        /// 例外訊息通常用引號把路徑括起來）。不用 RegexOptions.Compiled：那會在執行時產生程式碼，只在出錯時用，不在意速度。
        /// 已知的限制（照視窗分頁）：名稱裡有 ' 時只換到 ' 前面（C:\Users\O'Brien → 代稱'Brien）；同一行第一個路徑停在使用者資料夾本身、
        /// 後面沒有斜線時，名稱一路吃到下一個斜線，第二個路徑的名稱會露出來。資料檔的路徑都在存檔資料夾底下，會先被 SaveRoot 換掉。
        /// </summary>
        static readonly Regex UserFolder = new Regex(@"[A-Za-z]:[\\/]+Users[\\/]+[^\\/'""\r\n]+",
                                                     RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>用 <see cref="SaveRoot"/> 去掉路徑。</summary>
        internal static string Hide(string message) => Hide(message, SaveRoot);

        /// <summary>整個例外（型別、訊息、堆疊；寫錯誤時要看是哪裡出錯）去掉路徑。null 回傳「沒有訊息」。</summary>
        internal static string Hide(Exception e) => e == null ? Hide((string)null) : Hide(e.ToString());

        /// <summary>
        /// saveRoot 是存檔資料夾（null 或空的就只換使用者資料夾）：Unity 給的是正斜線、例外訊息是反斜線（Path.Combine 接出來的還可能混著），
        /// 所以每個分隔符兩種都認，也不分大小寫（Windows 的路徑不分）。
        /// 先換存檔資料夾（比較具體，換完剩下的是 ModData\… 這種看得出是哪個檔的相對路徑），再用正規式把其他路徑裡的使用者資料夾換掉。
        /// 不用 System.Environment 找使用者資料夾：官方掃描可能把它算成要宣告的權限或可疑的呼叫。
        /// null 或空的訊息回傳「沒有訊息」（警告裡還看得出有這回事）。
        /// </summary>
        internal static string Hide(string message, string saveRoot)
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
