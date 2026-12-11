using System;

namespace ProbablyStolenTodo
{
    /// <summary>
    /// 懸浮單輸入框的文字判斷（TodoPanel.Rows 用）。不碰 Unity，離線測試 mod/verify 測同一份。
    /// </summary>
    static class EditRules
    {
        /// <summary>換行字元：TMP 把 Enter 轉成 '\n'、Shift+Enter 轉成 '\v'，貼上的 Windows 換行有 '\r'。</summary>
        internal static readonly char[] Newlines = { '\n', '\v', '\r' };

        /// <summary>
        /// 這次的內容變化是不是「剛好打了一個換行」：after 是 before 的某一段（replaced，可以是空的，也就是沒選取）被換成單一個換行字元，
        /// 回傳那個換行在 after 裡的位置；不是就回傳 -1（replaced 是 null）。
        /// 沒選取時按 Enter 是插入一個換行；選取一段再按 Enter，TMP 用換行取代選取的字，長度不一定多 1，
        /// 所以比對前後相同的開頭與結尾，中間（after 這邊）剛好剩一個換行才算。replaced 是被換掉的原文：呼叫端把換行換回它，
        /// 選取的字就保留下來（按 Enter 的意思是「完成」，不是打字）。
        /// TMP 的貼上（Append(string)）與輸入法送字都是一個字一個字觸發 onValueChanged，所以遊戲裡每次變化本來就只多一個字；
        /// 真正擋住誤判的是「插入的是換行」加上呼叫端看的「Enter 正按著」（待辦、筆記；分區名稱在取代了選取的字時也看，見 <see cref="SectionEnter"/>）。
        /// 中間不只一個字時回傳 -1 是防禦性的。
        /// 開頭與結尾有重複的字時，換行的位置可能有好幾個說得通（例如在換行旁邊再打一個換行），從最靠後的那個往前找第一個換行：
        /// 沒選取時和只看「第一個不同的地方」的舊判斷結果相同；不管挑哪一個，把換行換回 replaced 都會得到 before。
        /// </summary>
        internal static int InsertedNewlineAt(string before, string after, out string replaced)
        {
            replaced = null;
            before ??= "";
            after ??= "";
            int al = after.Length, bl = before.Length;
            // 中間剛好一個字：after 比 before 長最多 1（換掉的那段可以是空的）
            if (al == 0 || al - 1 > bl) return -1;
            int prefix = 0;
            while (prefix < bl && prefix < al && after[prefix] == before[prefix]) prefix++;
            int suffix = 0;
            while (suffix < bl && suffix < al && after[al - 1 - suffix] == before[bl - 1 - suffix]) suffix++;
            // 換行在 p：after 的 [0, p) 是 before 的開頭、[p+1, al) 是 before 的結尾，
            // 所以要 p ≤ prefix、al-1-p ≤ suffix；al-1 ≤ bl 保證 before 的開頭與結尾不重疊
            int hi = Math.Min(prefix, al - 1), lo = Math.Max(0, al - 1 - suffix);
            for (int p = hi; p >= lo; p--)
                if (Array.IndexOf(Newlines, after[p]) >= 0)
                {
                    // 被換掉的是 before 的 [p, bl - (al-1-p))，長度 bl - al + 1
                    replaced = before.Substring(p, bl - al + 1);
                    return p;
                }
            return -1;
        }

        /// <summary>
        /// 分區名稱插入了換行時，算不算「按了 Enter」（結束時把換行換回 replaced、會觸發 Enter 後自動新增）。
        /// at、replaced 是 <see cref="InsertedNewlineAt"/> 的結果；enterPressed＝Enter 正按著（Shift+Enter 也是）。
        /// - 沒插入剛好一個換行（at &lt; 0）：不算。
        /// - 取代了選取的字（replaced 不是空的）：Enter 按著才算，選取的字保留。Enter 沒按著是貼上（貼上也是一個字一個字進來，
        ///   以換行開頭的字第一個字就是換行）：當成按了 Enter 的話，全選舊名稱貼上「\n新」會變成「舊新」、還會自動新增；
        ///   不算的話結束時換行換成空白、去頭尾空白，結果是「新」。
        /// - 沒選取（replaced 是空的）：不看 Enter，都算（拿掉那個換行，貼上多行時也一樣）。
        /// </summary>
        internal static bool SectionEnter(int at, string replaced, bool enterPressed) =>
            at >= 0 && (string.IsNullOrEmpty(replaced) || enterPressed);

        /// <summary>
        /// 結束編輯時把 Enter 打的那個換行（在 at）換回它換掉的原文（replaced；沒選取時是空的＝只拿掉換行）。
        /// 只換那一處、不整個還原成上一次的內容：判斷成按了 Enter 之後、下一次 Update 之前，同一幀後面可能還有別的字進來，整個還原會丟掉它們。
        /// at 不在範圍內或那裡不是換行時原樣回傳。
        /// </summary>
        internal static string UndoEnter(string text, int at, string replaced)
        {
            text ??= "";
            if (at < 0 || at >= text.Length || Array.IndexOf(Newlines, text[at]) < 0) return text;
            return text.Remove(at, 1).Insert(at, replaced ?? "");
        }
    }
}
