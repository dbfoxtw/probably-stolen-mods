using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace ProbablyStolenZhHant
{
    /// <summary>
    /// 遊戲缺翻時顯示的錯誤訊息（Unity.Localization 的 NoTranslationFoundMessage 代入 key 與表名後的字，遊戲設成
    /// 「Translation Error '{key}' in {table.TableCollectionName}」）的篩選與解析。不依賴 Unity，離線驗證（mod/verify）測得到。
    ///
    /// 自己從範本組正規表示式，不呼叫遊戲的 LocHelper.TryParseMissingTranslation：
    /// - 遊戲的是錨定的（^…$），表名是 .+?，訊息後面接了字（TMPLocalizer 在後面接 Inspector 填的 &lt;link&gt;／&lt;sprite&gt;）會被吃進表名，
    ///   前面有字（ResolutionLocalizer 的「1920x1080 (訊息)」、TooltipContainer 前面加的灰字）就整句對不上。
    ///   這裡的不錨定、key 與表名限定字元集，找得出句子裡的每一段，只換那一段。
    /// - 少依賴一個遊戲方法：遊戲改版拿掉或改了它時，每次取字串都會丟例外。
    ///
    /// key 的字元集照 text/zh-Hans 與 text/en 全部的 key 掃過（2026-11-09，正式版 100-Rev13）：只有英數、底線，
    /// 和一條帶句點的（ClientName/name_dr._jackson）。表名（tables.txt）只有英數。
    /// 遊戲加了別的字元的 key 時，那幾條認不出來、照遊戲原本的訊息顯示（不會換錯）。
    /// </summary>
    internal sealed class MissingMessage
    {
        const string KeyChars = "[A-Za-z0-9_.]+";
        const string TableChars = "[A-Za-z0-9_]+";

        /// <summary>
        /// 遊戲的 RichTextBuilder（物品提示框等）照字數斷行，每行各自包顏色、粗體等標籤。TextSlice.GetString 由內往外包：
        /// 先 &lt;u&gt;、&lt;s&gt;，Style 先包 &lt;b&gt;、再在外面包 &lt;i&gt;，最外面是顏色，所以一行是
        /// &lt;color=#xxxxxx&gt;&lt;i&gt;&lt;b&gt;&lt;s&gt;&lt;u&gt;字&lt;/u&gt;&lt;/s&gt;&lt;/b&gt;&lt;/i&gt;&lt;/color&gt;（沒設的樣式就沒有那個標籤），
        /// 行與行之間是「&lt;/b&gt;&lt;/color&gt;\n&lt;color=#…&gt;&lt;b&gt;」這種字串。
        /// 中文介面每行只放 maxCharWidth×0.66 個字（物品提示框 26），缺翻訊息比這長：在空格斷開（空格被拿掉），
        /// key 太長時從中間硬切（FindCharBreak）。102-Rev1 的新物品名稱（聖誕海報、禮物）在提示框裡就是這樣，2026-12-22 實機看到沒換。
        /// 所以範本裡的空格也認這種斷行，key 中間與前後也可以有斷行（換的時候拿掉）；表名不認：表名後面接的下一行
        /// （下一個 AddLine 前面也是同樣的斷行）會被吃進表名，整段就因為表名不認得而不換。
        /// 整段換掉時，前一行開頭的標籤和最後一行結尾的標籤留在比對範圍外面：同一個 slice 斷開的各行標籤一定相同，
        /// 所以換掉以後標籤還是成對的。手拼、斷行兩側樣式不同的字串換掉以後會不成對，但遊戲不會產生這種字串。
        /// </summary>
        internal const string Break = @"(?:</[bius]>)*(?:</color>)?\n(?:<color=#[0-9A-Fa-f]{6,8}>)?(?:<[bius]>)*";
        static readonly Regex BreakRx = new Regex(Break, RegexOptions.CultureInvariant);
        static readonly Regex TagRx = new Regex("<[^<>]*>", RegexOptions.CultureInvariant);

        /// <summary>中文重新斷行時不能放在行首的標點（簡單的避頭尾，見 Rewrap）。</summary>
        const string NoLineStart = "，。、；：！？）」』》〉】％%…,.;:!?)";

        /// <summary>範本第一個 { 之前的字面前綴；取字串（LocHelper.Get）時用它篩（StartsWith），對上了才跑正規表示式。</summary>
        public readonly string Prefix;
        /// <summary>
        /// 顯示層的篩選：前綴用空格切開後最長的那個字（同樣長取前面的；前綴沒有空格時是整個前綴）。提示框斷行會在前綴的空格斷開
        /// （「Translation Error」／「'key' in」），整個前綴就找不到了，只能拿其中一個字篩；每次設定 TMP 文字都會經過，只做一次 IndexOf。
        /// 取最長的而不是第一個：Unity 預設範本「No translation found for '」的第一個字是「No」，很多英文都含 No，
        /// 含 No 的句子都要多跑一次正規表示式；最長的「translation」少見得多（遊戲範本取到的是「Translation」）。
        /// 單字中間被硬切（前面同一行是一長串沒有空格的字）時篩不到、照原樣顯示，見離線驗證的反面測例。
        /// </summary>
        readonly string _filter;
        readonly Regex _whole, _any;

        MissingMessage(string prefix, string pattern)
        {
            Prefix = prefix;
            _filter = LongestWord(prefix);
            const RegexOptions opts = RegexOptions.Singleline | RegexOptions.CultureInvariant;
            _whole = new Regex("^" + pattern + @"\z", opts);
            _any = new Regex(pattern, opts);
        }

        /// <summary>前綴用空格切開後最長的那段（同樣長取前面的）；沒有空格、或切開後都是空的時傳回整個前綴。</summary>
        static string LongestWord(string prefix)
        {
            string best = "";
            foreach (var w in prefix.Split(' '))
                if (w.Length > best.Length) best = w;
            return best.Length > 0 ? best : prefix;
        }

        /// <summary>拿掉 key 裡的提示框斷行（硬切的地方）。</summary>
        static string KeyOf(Match m)
        {
            var k = m.Groups["key"].Value;
            return k.IndexOf('\n') < 0 ? k : BreakRx.Replace(k, "");
        }

        /// <summary>
        /// 從範本建解析器。認不出時傳回 null（呼叫端只寫一次警告、不換）：範本是空的或開頭就是 {（前綴是空字串的話
        /// 每一句都會通過篩選，每次都要跑正規表示式，寧可不篩），或沒有 {key}、{table.TableCollectionName}（找不出是哪一條）。
        /// </summary>
        public static MissingMessage From(string template)
        {
            var prefix = PrefixOf(template);
            if (prefix == null) return null;
            var p = Regex.Escape(template); // 會把 { 跳脫成 \{、} 不動（遊戲的 TryParseMissingTranslation 也是這樣替換）
            var keyTok = Regex.Escape("{key}");
            var tableTok = Regex.Escape("{table.TableCollectionName}");
            if (p.IndexOf(keyTok, StringComparison.Ordinal) < 0 || p.IndexOf(tableTok, StringComparison.Ordinal) < 0) return null;
            p = p.Replace(keyTok, "(?:" + Break + ")?(?<key>" + KeyChars + "(?:" + Break + KeyChars + ")*)(?:" + Break + ")?")
                 .Replace(tableTok, "(?<table>" + TableChars + ")");
            p = Regex.Replace(p, @"\\\{[^}]*\}", ".*?"); // 其他佔位符（範本之後加的）什麼都可能代入
            // 範本裡的空格（Regex.Escape 成「\ 」）：提示框可能在這裡斷行，空格會被拿掉（見 Break）。要放在佔位符換完之後，
            // 上面換進去的式子都沒有「\ 」
            p = p.Replace(@"\ ", @"(?:\ |" + Break + ")");
            return new MissingMessage(prefix, p);
        }

        /// <summary>範本第一個 { 之前的字面前綴；範本是空的、或開頭就是 { 時傳回 null。</summary>
        public static string PrefixOf(string template)
        {
            if (string.IsNullOrEmpty(template)) return null;
            int i = template.IndexOf('{');
            if (i == 0) return null;
            return i < 0 ? template : template.Substring(0, i);
        }

        /// <summary>句子裡可能有缺翻訊息（含前綴裡最長的那個字，見 _filter）。顯示層的篩選，每次設定 TMP 文字都會經過，只做一次 IndexOf。</summary>
        public bool MayContain(string text) => text != null && text.IndexOf(_filter, StringComparison.Ordinal) >= 0;

        /// <summary>可能整句就是缺翻訊息（以前綴開頭）。取字串（LocHelper.Get）的篩選：整句才算，以前綴開頭就夠，比 IndexOf 便宜。</summary>
        public bool MayBeWhole(string text) => text != null && text.StartsWith(Prefix, StringComparison.Ordinal);

        /// <summary>整句就是一段缺翻訊息時取出表名與 key。</summary>
        public bool TryParseWhole(string text, out string table, out string key)
        {
            table = key = null;
            if (!MayBeWhole(text)) return false;
            var m = _whole.Match(text);
            if (!m.Success) return false;
            table = m.Groups["table"].Value;
            key = KeyOf(m);
            return true;
        }

        /// <summary>
        /// 找出句子裡每一段缺翻訊息，表名在 knownTables 裡的才交給 resolve（表名, key → 要換成的字，null＝不換），
        /// 只換那一段、前後文留著。表名不認得的不問 resolve：顯示層會為它向 Unity 要英文，不能拿一段看起來像訊息的字去載不存在的表。
        /// 那一段在提示框裡被斷成好幾行時，換上去的字照原本的寬度、連同同一行的前後文重新斷行（Rewrap）。
        /// 什麼都沒換時傳回同一個字串實體（呼叫端用 ReferenceEquals 判斷有沒有換）。
        /// </summary>
        public string Replace(string text, ICollection<string> knownTables, Func<string, string, string> resolve)
        {
            if (!MayContain(text)) return text;
            StringBuilder sb = null;
            int last = 0;
            int sbLine = 0; // sb 裡最後一行從哪裡開始（sb 結尾那一行，前面的訊息換完以後的樣子）
            for (var m = _any.Match(text); m.Success; m = m.NextMatch())
            {
                var table = m.Groups["table"].Value;
                if (!knownTables.Contains(table)) continue;
                var r = resolve(table, KeyOf(m));
                if (r == null) continue;
                if (m.Value.IndexOf('\n') >= 0)
                {
                    // 同一行在訊息前後的字（自訂名稱的「Bobby Tables (」與「)」、行首行尾的標籤）也佔寬度，一起交給 Rewrap。
                    // before、after 從原文切：寬度要照遊戲斷行時的原文算。after 裡如果還有下一段訊息，它還沒換、原文就是當下的樣子，
                    // 換完以後的寬度是下一段 Rewrap 算 pre 時的事。
                    // pre 則要照實際會顯示的字算（beforeNow）：同一行前面還有一段已經換掉的訊息時，換上去的字可能比原本長，
                    // 照原文算會高估第一行剩的位置、接成超寬的一行（GPT 審查的例子：前一段補譯最後一行剩 6 個字，
                    // 這一段照原文的「UI 」只算 3 個字的前文，23 字的補譯接上去成了 30 字）；換上去的字比原本短時，也不會白白多斷一行
                    int end = m.Index + m.Length;
                    int lineStart = m.Index > 0 ? text.LastIndexOf('\n', m.Index - 1) + 1 : 0;
                    int lineEnd = text.IndexOf('\n', end);
                    if (lineEnd < 0) lineEnd = text.Length;
                    var before = text.Substring(lineStart, m.Index - lineStart);
                    // 這一行從已經換過的地方開始（原文的行首在 last 前面）時，前文是 sb 最後一行加上 last 到訊息開頭的原文；
                    // 否則這一行前面沒有換過的字，就是原文的 before
                    var beforeNow = sb != null && lineStart < last
                        ? sb.ToString(sbLine, sb.Length - sbLine) + text.Substring(last, m.Index - last)
                        : before;
                    r = Rewrap(r, m.Value, before, text.Substring(end, lineEnd - end), beforeNow);
                }
                if (sb == null) sb = new StringBuilder(text.Length + r.Length);
                // 記下 sb 最後一行的開頭：換上去的字有斷行就從它最後一個 \n 之後算，沒有的話看前面接的原文有沒有 \n
                int segStart = sb.Length;
                sb.Append(text, last, m.Index - last);
                int nl = r.LastIndexOf('\n');
                if (nl >= 0) sbLine = sb.Length + nl + 1;
                else if (m.Index > last)
                {
                    int t = text.LastIndexOf('\n', m.Index - 1, m.Index - last);
                    if (t >= 0) sbLine = segStart + (t - last) + 1;
                }
                sb.Append(r);
                last = m.Index + m.Length;
            }
            if (sb == null) return text;
            sb.Append(text, last, text.Length - last);
            return sb.ToString();
        }

        /// <summary>
        /// 換進提示框斷開的缺翻訊息（matched 含 \n）的字重新斷行：提示框的 TMP 不自動換行（RichTextElement 的
        /// enableWordWrapping 是 false），原本斷成好幾行的訊息換成一行長字，框會被撐寬或字被切掉。現在的補譯都是短名稱碰不到，
        /// 新物品的說明缺翻、走英文備援時就會碰到。
        /// 寬度是遊戲斷行時的那個寬度：比對範圍涵蓋的每一整行（第一行連同前文 before、最後一行連同後文 after）
        /// 拿掉標籤後最長的字數（遊戲數字元數，中英文都算 1）。只看 matched 的話，自訂名稱「Bobby Tables (」＋訊息＋「)」
        /// 這種同一行還有別的字的，換完會比原本最長的一行還長。
        /// before＝第一行在訊息前面的字、after＝最後一行在訊息後面的字（都不含 \n；Replace 從原文切出來），寬度照它們算。
        /// beforeNow＝第一行在訊息前面實際會顯示的字（同一行前面的訊息換掉以後的樣子；沒給就是 before）。
        /// pre＝beforeNow、post＝after 拿掉標籤後的字數：第一行只剩「寬度 − pre」個字的位置，最後一段接上 post 超過寬度時，
        /// 結尾多接一段斷行，讓後文自己一行（不動前後文本身，它們在比對範圍外面）。
        /// 斷行字串原樣用 matched 裡的第一段，顏色、粗體等標籤就和遊戲包的一樣（同一個 slice 斷開的各行標籤相同，見 Break）。
        /// 不斷行、照原樣傳回 r 的：matched 沒有斷行；r 是空的，或本來就有 \n、標籤（&lt;，拆開會壞）或 {；
        /// pre＋r＋post 放得進一行；寬度算不出來。
        /// 英文（r 含空格）照遊戲的做法在空格斷開、拿掉斷開處的空格、盡量塞滿一行，比寬度還長的單字硬切；
        /// 中文（沒有空格）每行塞滿切一刀，下一行開頭是不能放行首的標點（NoLineStart）時這一刀往前挪一個字。
        /// 切點都不切開 UTF-16 代理對（SafeCut）。
        /// </summary>
        internal static string Rewrap(string r, string matched, string before = "", string after = "", string beforeNow = null)
        {
            if (string.IsNullOrEmpty(r) || matched == null || matched.IndexOf('\n') < 0) return r;
            if (r.IndexOf('\n') >= 0 || r.IndexOf('<') >= 0 || r.IndexOf('{') >= 0) return r;
            before = before ?? "";
            after = after ?? "";
            var brk = BreakRx.Match(matched).Value; // 只有 \n 也符合 Break，一定找得到
            int width = 0;
            foreach (var line in (before + matched + after).Split('\n'))
                width = Math.Max(width, Visible(line));
            int pre = Visible(beforeNow ?? before), post = Visible(after);
            if (width <= 0 || pre + r.Length + post <= width) return r;
            // 第一行的容量可能 ≤ 0（前文已經佔滿）：兩種斷行都會先放一行空的，換上去的字從下一行開始。
            // 只看原文的話碰不到（第一行至少還有範本開頭那個字，寬度一定比 pre 大）；同一行前面換掉的訊息
            // 比原本長、或它自己的寬度比這一段大時，beforeNow 就可能佔滿
            var lines = r.IndexOf(' ') >= 0 ? WrapWords(r, width, width - pre) : WrapChars(r, width, width - pre);
            // 最後一段接上後文會超寬時，後文自己一行：結尾多一段空的，Join 出來就是多接一段斷行字串
            int lastVisible = (lines.Count == 1 ? pre : 0) + lines[lines.Count - 1].Length;
            if (post > 0 && lastVisible + post > width) lines.Add("");
            return string.Join(brk, lines);
        }

        /// <summary>拿掉標籤後的字數（遊戲斷行數的字）。</summary>
        static int Visible(string s) => TagRx.Replace(s, "").Length;

        /// <summary>
        /// 切點落在 UTF-16 代理對中間（s[cut] 是低位、s[cut-1] 是高位）時挪開：先往前挪一格；往前挪會讓這一行（從 start 起）
        /// 變空的話改往後挪一格（這一行多一個字，比把字切壞好）。兩種斷行定好切點以後都經過這裡，
        /// 中文的避頭往前挪了一格以後也要再查一次（GPT 審查的例子：15 個「甲」接「𠮷，乙」、寬度 17，避開「，」往前挪就切進「𠮷」）。
        /// </summary>
        static int SafeCut(string s, int start, int cut)
        {
            if (cut <= start || cut >= s.Length || !char.IsLowSurrogate(s[cut]) || !char.IsHighSurrogate(s[cut - 1])) return cut;
            return cut - 1 > start ? cut - 1 : cut + 1;
        }

        /// <summary>
        /// 英文：在空格斷開（斷開處的空格拿掉），盡量塞滿一行；比 width 還長的單字硬切。
        /// 第一行只放得下 first 個字（同一行前面還有前文）：第一個字放不下就從下一行開始（第一行留空）；
        /// 比 width 還長、反正要硬切的字照遊戲的 FindCharBreak 先塞滿第一行剩的位置。
        /// </summary>
        static List<string> WrapWords(string r, int width, int first)
        {
            var lines = new List<string>();
            int Cap() => lines.Count == 0 ? first : width; // 正在排的這一行放得下幾個字
            string line = null; // null＝這一行還沒開始
            foreach (var word in r.Split(' '))
            {
                if (line != null && line.Length + 1 + word.Length <= Cap())
                {
                    line += " " + word;
                    continue;
                }
                if (line != null)
                {
                    if (line.Length > 0) lines.Add(line); // r 以空格開頭、第一個字又塞不下時，不留一行空的
                    // 斷開處連續的空格（切出空字）一起拿掉，不讓下一行以空格開頭
                    if (word.Length == 0) { line = null; continue; }
                }
                else if (word.Length == 0 && lines.Count > 0) continue;
                var w = word;
                if (lines.Count == 0 && w.Length > first && (first <= 0 || w.Length <= width)) lines.Add("");
                bool cutAny = false;
                while (w.Length > Cap())
                {
                    int cut = SafeCut(w, 0, Cap());
                    lines.Add(w.Substring(0, cut));
                    w = w.Substring(cut);
                    cutAny = true;
                }
                // 硬切剛好切完（代理對往後挪了一格）時沒有剩下的字，不開一行空的；沒切過的空字是 r 開頭的空格，要留著
                line = cutAny && w.Length == 0 ? null : w;
            }
            if (line != null) lines.Add(line);
            return lines;
        }

        /// <summary>
        /// 中文：每行塞滿切一刀（第一行只放得下 first 個字，≤ 0 時第一行留空）；下一行開頭是不能放行首的標點時
        /// 往前挪一個字（挪了這一行會變空的就不挪），最後再避開代理對（SafeCut）。
        /// </summary>
        static List<string> WrapChars(string r, int width, int first)
        {
            var lines = new List<string>();
            int cap = first;
            if (cap <= 0) { lines.Add(""); cap = width; }
            int i = 0;
            while (r.Length - i > cap)
            {
                int cut = i + cap;
                if (cut - 1 > i && NoLineStart.IndexOf(r[cut]) >= 0) cut--;
                cut = SafeCut(r, i, cut);
                lines.Add(r.Substring(i, cut - i));
                i = cut;
                cap = width;
            }
            // 代理對往後挪了一格、剛好切完時沒有剩下的字，不留一行空的
            if (i < r.Length) lines.Add(r.Substring(i));
            return lines;
        }

        /// <summary>
        /// 有沒有佔位符：任何 { 都算（{0}、{1:N0}、具名的 {count}；UI/inte_client_counter 的英文就是具名的）。
        /// 顯示層拿到的是遊戲已經代入完（或根本沒代入）的字，參數早就丟了，換上去的字帶佔位符的話畫面會直接顯示 {0}，所以這種不換。
        /// </summary>
        public static bool HasArgPlaceholder(string text) => text != null && text.IndexOf('{') >= 0;
    }
}
