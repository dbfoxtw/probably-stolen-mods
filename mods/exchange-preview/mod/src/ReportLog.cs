using System;
using System.Collections.Generic;

namespace ProbablyStolenExchangePreview
{
    /// <summary>
    /// 早上報告裡交易所那一行，在遊戲的報告清單（nightLogs、102-Rev2 起的 shownNightLogs）裡的進出。
    /// 遊戲 102-Rev2 起把顯示過的報告抄進 shownNightLogs、白天存檔時寫進存檔，讀白天的存檔再畫一次；
    /// 那一行只在畫的時候放進去、畫完就拿掉，所以完全不進存檔，讀檔重畫時從資料檔補回（NightReport）。
    /// 純邏輯、不碰 Unity 與遊戲的型別，離線測試（mod/verify）直接測。
    /// </summary>
    static class ReportLog
    {
        /// <summary>紫色；格式照遊戲的 PlayerStore.AddNightLog（&lt;color=#hex&gt;…&lt;/color&gt;）。</summary>
        internal const string Purple = "6E3F78";
        /// <summary>句尾 mod 標示的灰色：遊戲的 RenderHandler.ColorPalette.Gray，和垃圾桶提示的標示同色。</summary>
        internal const string TagGray = "88948A";

        // 那一行的三段格式：PreviewText.ReportLine 用這幾段組，IsOurs 用同一組認，改一邊另一邊跟著變，不會悄悄認不得
        internal static string Head(string purple) => "<color=#" + purple + ">";
        internal static string Mid(string gray) => "</color><size=80%><color=#" + gray + ">";
        internal const string Tail = "</color></size>";

        static readonly string OurHead = Head(Purple);
        static readonly string OurMid = Mid(TagGray);

        /// <summary>
        /// 是不是我們插的那一行。只看格式、不看文字：2.7.2 存進存檔的那行可能是別的語言、別天的內容。
        /// 遊戲自己的 AddNightLog(log, hex) 只會產生 &lt;color=#hex&gt;…&lt;/color&gt;，後面不會有小一號的灰色標示，所以同一個紫色也不會認錯。
        /// </summary>
        internal static bool IsOurs(string line)
        {
            if (line == null || !line.StartsWith(OurHead, StringComparison.Ordinal) || !line.EndsWith(Tail, StringComparison.Ordinal)) return false;
            int mid = line.IndexOf(OurMid, OurHead.Length, StringComparison.Ordinal);
            return mid >= 0 && mid + OurMid.Length <= line.Length - Tail.Length;
        }

        /// <summary>拿掉清單裡所有我們的行，回傳拿掉幾行；清單是 null 回 0。</summary>
        internal static int Remove(List<string> logs) => logs == null ? 0 : logs.RemoveAll(IsOurs);

        /// <summary>
        /// 放進那一行（先拿掉所有我們的行，重複叫也只有一行），回傳放的位置；清單是 null 回 -1。
        /// 位置：接在 clean（遊戲的「店面已被打掃乾淨」）後面；找不到（換過語言，存檔裡的報告還是原本的語言）而原本有我們的行，
        /// 放回原本那個位置；都沒有就加在最後。
        /// </summary>
        internal static int Put(List<string> logs, string line, string clean)
        {
            if (logs == null) return -1;
            int old = logs.FindIndex(IsOurs);
            Remove(logs);
            if (line == null) return -1;
            int idx = clean == null ? -1 : logs.IndexOf(clean);
            int at = idx >= 0 ? idx + 1 : old >= 0 ? Math.Min(old, logs.Count) : logs.Count;
            logs.Insert(at, line);
            return at;
        }

        /// <summary>
        /// 遊戲畫報告之前（NightReport.InitPanelPrefix 對 nightLogs、RestorePrefix 對 shownNightLogs）：line 是今天該有的那一行，
        /// 不用加時是 null（設定關著、報告不是今天的），這時只拿掉清單裡我們的行（2.7.2 存進存檔的）。
        /// 有 line 而清單是 null 時建一個新的（logs 換成它，呼叫的人看參考變了就指派回遊戲）。有 line 時直接 Put，不先 Remove：
        /// Put 要用舊行的位置。回傳放的位置（沒放是 -1）；old 是原本有我們的幾行（log 用）。
        /// </summary>
        internal static int Before(ref List<string> logs, string line, string clean, out int old)
        {
            old = 0;
            if (logs != null)
                foreach (var l in logs)
                    if (IsOurs(l)) old++;
            if (line == null)
            {
                Remove(logs);
                return -1;
            }
            if (logs == null) logs = new List<string>();
            return Put(logs, line, clean);
        }

        /// <summary>
        /// 遊戲畫完報告之後（NightReport 的兩個 Finalizer，原方法丟例外也會跑）：兩份都拿掉我們的行，各回傳拿掉幾行。
        /// shown：102-Rev2 起的 shownNightLogs，白天存檔時會寫進存檔；night：nightLogs，InitPanel 在 Clear 之前丟例外時那一行會留在裡面。
        /// 讀檔重畫（RestoreShownReport）只動 shownNightLogs，night 給 null。清單是 null 的算 0 行。
        /// </summary>
        internal static (int shown, int night) After(List<string> shown, List<string> night) => (Remove(shown), Remove(night));
    }
}
