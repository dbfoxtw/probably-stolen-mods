using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ProbablyStolenExchangePreview
{
    /// <summary>
    /// 提示每一行的色調；遊戲那邊對應到 RenderHandler.ColorPalette。
    /// Blank 不是顏色：空一行（遊戲的 AddEmptyLine，高度和我們那段前面空的一樣；今晚那段與本週促銷之間）。
    /// </summary>
    enum Tone { Header, Good, Partial, Warn, Bad, Normal, Dim, Blank }

    sealed class Line
    {
        public string Text;
        public Tone Tone;
        public Line(string text, Tone tone) { Text = text; Tone = tone; }
        public override string ToString() => $"[{Tone}] {Text}";
    }

    /// <summary>垃圾桶提示需要的狀態（交易所沒解鎖時根本不顯示，不會走到這裡）。</summary>
    sealed class PreviewInput
    {
        public bool Distrusted;
        public int Rep, Threshold;
        /// <summary>被禁用的說明（遊戲字串），空的話用 Strings.BannedShort。</summary>
        public string BannedText;
        /// <summary>今晚有用清潔服務（已解鎖而且有勾）。</summary>
        public bool JanitorialOn;
        /// <summary>清潔服務還沒開放（ExchangeState.JanitorialLocked）：警告改成「還沒有清潔服務」，玩家才不會去平板找勾選。</summary>
        public bool JanitorialLocked;
        public SimResult Result;
        /// <summary>
        /// 門禁 id → 給玩家看的短名稱（成交行裡駭客門卡扣了哪些門禁，例如「醫療」；ExchangeReader.LockName）。
        /// null 時直接寫門禁 id（離線測試不給就是這樣）。
        /// </summary>
        public Func<string, string> LockName;
        /// <summary>
        /// 值錢東西的最低價格（設定 ValuablesMinValue，PreviewText 不直接讀設定）。
        /// 小於 0 當 0、0 是全部都算（ExchangeSim.Valuables）。
        /// </summary>
        public long ValuablesMin = ExchangeSim.DefaultValuablesMin;
    }

    /// <summary>一晚實際成交的一筆（夜間報告用）。</summary>
    sealed class NightDeal
    {
        public string BarterId = "";
        public List<string> Taken = new List<string>();
        /// <summary>產出、而且最後放進了垃圾桶的東西。</summary>
        public List<string> Outputs = new List<string>();
        /// <summary>產出、但垃圾桶放不下被銷毀的東西（疊進垃圾桶裡同種東西的不算，那是放進去了）。</summary>
        public List<string> Destroyed = new List<string>();
        /// <summary>收走了卻什麼都沒留下（PreviewText.IsNoOutput：沒有產出、聲望的變化捨入後是 0）。</summary>
        public bool NoOutput;
        /// <summary>黑市聲望的變化（拾荒者信物那筆）：Accept 前後量的黑市聲望差，不含 ExchangeManager 在 Accept 之後另外加的 ModProgressReputation。</summary>
        public double RepDelta;
    }

    /// <summary>把模擬結果與實際結果組成給玩家看的文字（不碰 Unity，離線測試）。</summary>
    static class PreviewText
    {
        /// <summary>「A ×2、B」：同名的合併計數，保留第一次出現的順序。</summary>
        public static string Group(Strings s, IEnumerable<string> names)
        {
            var order = new List<string>();
            var count = new Dictionary<string, int>();
            foreach (var n in names)
            {
                if (count.TryGetValue(n, out int c)) count[n] = c + 1;
                else { count[n] = 1; order.Add(n); }
            }
            return string.Join(s.ListSep, order.Select(n => count[n] > 1 ? n + string.Format(s.Times, count[n]) : n));
        }

        /// <summary>
        /// 垃圾桶提示要加的行：成交 → 差一點 → 疊著換不到 → 駭客門卡（加次 mod）→ 多放的 →
        /// 差一點的會被清掉 → 值錢的會被清掉（後兩行 2.8.0 起）。
        /// </summary>
        public static List<Line> Tooltip(Strings s, PreviewInput p)
        {
            var lines = new List<Line>();
            var r = p.Result;
            if (p.Distrusted)
            {
                lines.Add(new Line(s.HeaderPlain, Tone.Header));
                lines.Add(new Line(string.IsNullOrEmpty(p.BannedText) ? s.BannedShort : p.BannedText, Tone.Bad));
                lines.Add(new Line(string.Format(s.RepLine, p.Rep, p.Threshold), Tone.Bad));
                // 被禁用時不交換，但清潔服務照樣清垃圾桶：照樣列值錢的。沒有交換，就沒有別行列過的東西
                if (p.JanitorialOn && r != null)
                {
                    var list = ValuableList(s, ExchangeSim.Valuables(r, p.ValuablesMin, null));
                    if (list != null) lines.Add(new Line(Fill(s, s.Valuables, list), Tone.Warn));
                }
                return lines;
            }

            lines.Add(new Line(s.Header, Tone.Header));
            if (!p.JanitorialOn) lines.Add(new Line(p.JanitorialLocked ? s.NoJanitorialService : s.NoJanitorial, Tone.Warn));
            if (r == null) return lines;
            // 今晚沒用清潔服務：照樣列出預覽，但用灰色（不會發生）
            var good = p.JanitorialOn ? Tone.Good : Tone.Dim;
            var warn = p.JanitorialOn ? Tone.Warn : Tone.Dim;
            var partial = p.JanitorialOn ? Tone.Partial : Tone.Dim;

            // 同一筆連續的幾次成交（地下交易所加次讓同一筆換好幾次）合併成一行；只換一次的照舊
            foreach (var run in Runs(r.Accepted))
                AddAccepted(lines, s, run, good, warn, p.LockName);
            if (r.Accepted.Count == 0) lines.Add(new Line(s.Nothing, p.JanitorialOn ? Tone.Normal : Tone.Dim));

            foreach (var pp in r.Partial)
                lines.Add(new Line(PartialText(s, pp), partial));

            // 加次 mod 把一疊鑰匙卡算一件、換不到的：每筆一行橘字，拆開再放就換得到
            foreach (var sb in r.StackBlocked)
                lines.Add(new Line(Fill(s, s.StackedBlocked, Group(s, sb.Items.Select(x => x.Name))), warn));

            // 遊戲 101＋地下交易所加次：它只數真的鑰匙卡，駭客門卡存的門禁今晚用得上卻不會拿來付（SimResult.NightlyHacked）。
            // 只在提示說明，不進紙條、不進結束一天的提醒（卡本身不會被清掉）
            if (r.NightlyHacked.Count > 0)
                lines.Add(new Line(Fill(s, s.HackedNightly, Group(s, r.NightlyHacked.Select(x => x.Name))), warn));

            // 多放的：緊跟在綠色成交行後面容易以為全用掉了，所以點明。
            // 清潔服務沒勾時照樣列（灰色），標示亮「多放了」時提示裡才找得到原因。裝了加次 mod 時原因是次數用完
            var surplus = r.Surplus();
            if (surplus.Count > 0)
                lines.Add(new Line(Fill(s, r.Nightly != null ? s.SurplusLineNightly : s.SurplusLine, Group(s, surplus.Select(x => x.Name))), warn));

            // 今晚會被清掉的（取代 2.7.x 的「其餘 N 件會被清掉」）：差一點的一行、值錢的一行，都是橘字。
            // 門檻以下的完全不提（每天都會丟的報紙、糞便不吵）；清潔服務沒開時不會清，不列
            if (p.JanitorialOn)
            {
                // 差一點的不看價格：玩家本來想拿去換的
                var partialCleared = ExchangeSim.PartialCleared(r);
                if (partialCleared.Count > 0)
                    lines.Add(new Line(Fill(s, s.PartialCleared, Group(s, partialCleared.Select(x => x.Name))), Tone.Warn));
                // 已經列在別行的不重複：多放的、疊著換不到的、差一點的
                var listed = ExchangeSim.Listed(true, surplus, r.StackBlocked.SelectMany(b => b.Items), partialCleared);
                var list = ValuableList(s, ExchangeSim.Valuables(r, p.ValuablesMin, listed));
                if (list != null) lines.Add(new Line(Fill(s, s.Valuables, list), Tone.Warn));
            }
            return lines;
        }

        /// <summary>值錢的東西最多列幾種（想過做成設定，選固定 3 種）；超過的收成件數。</summary>
        public const int MaxValuableKinds = 3;

        /// <summary>
        /// 值錢的東西寫成一串：同名合併計數（照 Group 的「×N」），種類照單件的價格由高到低
        /// （同名的取最高的；容器加總的用裡面的總和），同價照垃圾桶的順序。最多列 MaxValuableKinds 種，超過時照 fmt.more 接上件數：
        /// 中文、日文是全部的總數（「A、B、C 等 5 件」），其他語言是剩下的件數（「A, B, C and 2 more」），看 Strings.MoreCountsTotal。
        /// 代入照 Fill（中文名稱旁的空白、零寬空白）。沒有東西回傳 null（不加行）。
        /// </summary>
        public static string ValuableList(Strings s, IList<SimValuable> items)
        {
            if (items == null || items.Count == 0) return null;
            var order = new List<string>();
            var count = new Dictionary<string, int>();
            var price = new Dictionary<string, long>();
            foreach (var v in items)
            {
                var name = v.Item?.Name ?? "";
                if (count.TryGetValue(name, out int c))
                {
                    count[name] = c + 1;
                    if (v.Value > price[name]) price[name] = v.Value;
                }
                else
                {
                    count[name] = 1;
                    price[name] = v.Value;
                    order.Add(name);
                }
            }
            var kinds = order.OrderByDescending(k => price[k]).ToList(); // OrderBy 是穩定排序：同價照垃圾桶的順序
            string Kind(string k) => count[k] > 1 ? k + string.Format(s.Times, count[k]) : k;
            if (kinds.Count <= MaxValuableKinds) return string.Join(s.ListSep, kinds.Select(Kind));
            var shown = string.Join(s.ListSep, kinds.Take(MaxValuableKinds).Select(Kind));
            int more = s.MoreCountsTotal ? items.Count : kinds.Skip(MaxValuableKinds).Sum(k => count[k]);
            return Fill(s, s.More, shown, more.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>同一筆連續的成交分成一組（照成交順序）；原版每筆最多一次，每組就是一個。</summary>
        static List<List<SimAccepted>> Runs(IList<SimAccepted> accepted)
        {
            var runs = new List<List<SimAccepted>>();
            foreach (var a in accepted)
            {
                if (runs.Count > 0 && runs[runs.Count - 1][0].Barter == a.Barter) runs[runs.Count - 1].Add(a);
                else runs.Add(new List<SimAccepted> { a });
            }
            return runs;
        }

        /// <summary>
        /// 一筆交換今晚的成交行。只換一次：照舊「收走的 → 產出（純度）」，純度不夠的是「收走的：純度不夠…」。
        /// 換好幾次：收走的全部合併計數，產出接 ×次數（OutputTimes）；夢塵換得到東西的那幾次一行、括號只寫最差的那次（PurityNote 的清單版），
        /// 普通夢塵純度不夠的那幾次另外一行橘字（兩次以上寫最低的合計）。
        /// 遊戲 101 用駭客門卡的次數付的（SimAccepted.Charges）接在真物品後面一起合併（PaidNames）。
        /// </summary>
        static void AddAccepted(List<Line> lines, Strings s, List<SimAccepted> run, Tone good, Tone warn, Func<string, string> lockName)
        {
            if (run.Count == 1)
            {
                var a = run[0];
                var taken = Group(s, PaidNames(s, run, lockName));
                if (a.NoOutput)
                    lines.Add(new Line(taken + s.Colon + string.Format(s.PurityFail, a.PuritySum, ExchangeSim.DreamDustMinPurity), warn));
                else
                    lines.Add(new Line(taken + s.Arrow + a.Barter.Output + PurityNote(s, a), good));
                return;
            }
            var ok = run.Where(a => !a.NoOutput).ToList();
            var fail = run.Where(a => a.NoOutput).ToList();
            if (ok.Count > 0)
                lines.Add(new Line(Group(s, PaidNames(s, ok, lockName)) + s.Arrow + OutputTimes(s, ok[0].Barter, ok.Count) + PurityNote(s, ok), good));
            if (fail.Count > 0)
            {
                var text = fail.Count == 1
                    ? string.Format(s.PurityFail, fail[0].PuritySum, ExchangeSim.DreamDustMinPurity)
                    : string.Format(s.PurityFailMin, fail.Min(a => a.PuritySum), ExchangeSim.DreamDustMinPurity);
                lines.Add(new Line(Group(s, PaidNames(s, fail, lockName)) + s.Colon + text, warn));
            }
        }

        /// <summary>
        /// 這幾次成交付出去的名稱（交給 Group 合併）：先是收走的真物品，再接每筆駭客門卡扣的次數（HackedParts）。
        /// </summary>
        static IEnumerable<string> PaidNames(Strings s, IEnumerable<SimAccepted> run, Func<string, string> lockName)
        {
            var list = run.ToList();
            return list.SelectMany(a => a.Taken).Select(x => x.Name).Concat(list.SelectMany(a => HackedParts(s, a.Charges, lockName)));
        }

        /// <summary>
        /// 一筆成交用駭客門卡付的部分（遊戲 101 起）：每張卡一段（照第一次出現的順序），寫成 tip.hacked_paid
        /// 「卡名[扣門禁]」，門禁是那張卡這筆扣的、同名合併計數（Group，1 次不寫 ×1），例如「空白鑰匙卡（已破解）[扣醫療 ×2]」
        /// 「…[扣醫療、指揮]」。中文、日文、法文用方括號：遊戲 VERSION 101-REV5 起這三種語言的卡名本身以括號結尾（2.7.1）。卡名用卡自己的顯示名稱（SimItem.Name）；門禁名稱照 lockName（null 時寫門禁 id）。
        /// 代入照 Fill（中文名稱旁的空白、零寬空白）。夜間報告記收走的東西也用這個（NightReport）。
        /// </summary>
        public static List<string> HackedParts(Strings s, IEnumerable<(SimItem Card, string LockId)> charges, Func<string, string> lockName)
        {
            var result = new List<string>();
            if (charges == null) return result;
            var order = new List<SimItem>();
            var locks = new Dictionary<SimItem, List<string>>();
            foreach (var (card, lockId) in charges)
            {
                if (card == null) continue;
                if (!locks.TryGetValue(card, out var l))
                {
                    l = new List<string>();
                    locks[card] = l;
                    order.Add(card);
                }
                l.Add(lockName == null ? lockId : lockName(lockId) ?? lockId);
            }
            foreach (var card in order)
                result.Add(Fill(s, s.HackedPaid, card.Name, Group(s, locks[card])));
            return result;
        }

        /// <summary>
        /// 門禁的短名稱（ExchangeReader.LockName 用）：鑰匙卡的物品名稱裡最後一對括號裡的字（全形「（）」或半形「()」，去掉前後空白），
        /// 例如「Disposable Keycard (Medical)」→「Medical」、「一次性钥匙卡（医疗）」→「医疗」。
        /// 沒有括號、括號裡是空的（例如俄文的名稱「Одноразовая ключ-карта медработника」）時回傳原本的名稱；null 回傳 null。
        /// </summary>
        public static string LockShortName(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return itemName;
            int close = itemName.LastIndexOfAny(new[] { ')', '）' });
            if (close <= 0) return itemName;
            int open = itemName.LastIndexOfAny(new[] { '(', '（' }, close - 1);
            if (open < 0) return itemName;
            var inner = itemName.Substring(open + 1, close - open - 1).Trim();
            return inner.Length == 0 ? itemName : inner;
        }

        /// <summary>
        /// 換 n 次的產出：1 次照 Output；好幾次接 ×n（和夜間報告「治安部物資箱 ×2」一致），
        /// 有 SimBarter.OutputFor 的（一次就給好幾件、或給數值）照它寫總數。
        /// </summary>
        public static string OutputTimes(Strings s, SimBarter b, int n)
        {
            if (n <= 1) return b.Output;
            if (b.OutputFor != null) return b.OutputFor(n);
            return b.Output + string.Format(s.Times, n);
        }

        /// <summary>一次給 each 件 unit 的產出（指揮鑰匙卡那筆：隨機鑰匙卡 ×2）：換 n 次寫 unit ×(each×n)。</summary>
        public static Func<int, string> CountOutput(Strings s, string unit, int each) => n => unit + string.Format(s.Times, each * n);

        /// <summary>
        /// 一次給 each 點黑市聲望的產出（拾荒者信物那筆：普通難度是黑市聲望 +25，其他照遊戲的倍率，見 ExchangeReader.BmRepEach）：
        /// 換 n 次寫「黑市聲望 +(each×n)」，和夜間報告的加總一樣。數字照 FormatRep（例如困難難度「+18.75」）。
        /// 中日文和數字之間是不斷行空白（Strings.Space）。
        /// </summary>
        public static Func<int, string> RepOutput(Strings s, string repLabel, double each) => n => repLabel + s.Space + "+" + FormatRep(each * n);

        /// <summary>
        /// 黑市聲望的捨入：留兩位小數、0.5 進位（Math.Round 預設是銀行家捨入，0.125 會變 0.12）。
        /// 遊戲的聲望畫面寫兩位小數（ReputationElement：GetReputationExact().ToString("F2")），我們照它到兩位。
        /// 提示、夜間報告的數字與「這筆有沒有換到聲望」（IsNoOutput）都走這裡：要改成整數之類的寫法時只改這個與 FormatRep。
        /// 先捨到 6 位再捨到 2 位：夜間報告的差額是兩個大的聲望值相減（聲望累積了各種零頭），9.375 可能變成 9.374999999999993，
        /// 直接捨到 2 位會寫 9.37、和提示的 9.38 對不上；6 位以下的雜訊先去掉，真正的值（倍率都是 1/8 的倍數）不受影響。
        /// </summary>
        public static double RoundRep(double x) => Math.Round(Math.Round(x, 6), 2, MidpointRounding.AwayFromZero);

        /// <summary>
        /// 黑市聲望的數字：RoundRep 之後最多兩位小數、結尾的 0 不寫（25、18.75、12.5）。不加正負號以外的東西。
        /// 一律用小數點（InvariantCulture）：遊戲開機時就把文化固定成 InvariantCulture（CultureBootstrap），聲望畫面的 ToString("F2") 也是小數點；
        /// 照遊戲寫，不靠它的設定，也不會和清單的「, 」混在一起。
        /// </summary>
        public static string FormatRep(double x) => RoundRep(x).ToString("0.##", CultureInfo.InvariantCulture);

        /// <summary>
        /// 夜間報告裡這筆算不算「收走了卻什麼都沒留下」：沒有產出、而且黑市聲望的變化捨入後是 0（RoundRep）。
        /// 和報告寫的聲望用同一種捨入：變化小到報告寫不出來的（例如 0.004）才算沒留下，寫得出來的（0.25）照寫聲望，不會兩邊都不寫。
        /// </summary>
        public static bool IsNoOutput(int added, double repDelta) => added == 0 && RoundRep(repDelta) == 0;

        /// <summary>
        /// 垃圾桶提示要加的全部行：今晚那段 → 空一行 → 本週促銷 → mod 標示。
        /// promos 是本週的促銷（遊戲 promotionalBarter 的順序）；設定關掉時傳 null。列不列照 ShowPromos。
        /// </summary>
        public static List<Line> TooltipFull(Strings s, PreviewInput p, IList<SimBarter> promos)
        {
            var lines = Tooltip(s, p);
            if (ShowPromos(p, promos))
            {
                lines.Add(new Line("", Tone.Blank));
                lines.AddRange(Promos(s, promos, p.Result?.Nightly));
            }
            // 最後一行標明是 mod 加的；RichTextBuilder 沒有字級可設、照字數換行，所以用同字級的灰色（Dim）
            lines.Add(new Line(s.TooltipTag, Tone.Dim));
            return lines;
        }

        /// <summary>
        /// 要不要列本週促銷：被禁止交易時不列（不會交換）；沒有本週促銷時不列。
        /// 今晚沒用清潔服務、清潔服務還沒開放時照樣列（整週的資訊，不是今晚會發生的事）。
        /// 列的時候提示框加寬，所以垃圾桶提示也用這個判斷要不要加寬。
        /// </summary>
        public static bool ShowPromos(PreviewInput p, IList<SimBarter> promos) =>
            p != null && !p.Distrusted && promos != null && promos.Count > 0;

        /// <summary>
        /// 本週促銷那段：紫色標題（和「地下交易所・今晚」同色）＋每筆一行白字，
        /// 寫法和今晚會成交那行一樣：條件的名稱同名合併計數 → 產出。加強版夢塵不加純度提示（還不知道會丟哪幾瓶）。
        /// 固定照列遊戲清單上的每一筆（上面差一點、會成交的照列）；沒有就回傳空清單（不加標題）。
        /// nightly 不是 null（地下交易所加次有跑）時標題寫每晚的次數。
        /// </summary>
        public static List<Line> Promos(Strings s, IList<SimBarter> promos, NightlyTrades nightly = null)
        {
            var lines = new List<Line>();
            if (promos == null || promos.Count == 0) return lines;
            lines.Add(new Line(nightly == null ? s.PromoHeader : string.Format(s.PromoHeaderNightly, NightlyTrades.Clamp(nightly.Promo)), Tone.Header));
            foreach (var b in promos)
                lines.Add(new Line(Group(s, b.Conditions.Select(c => c.Label)) + s.Arrow + b.Output, Tone.Normal));
            return lines;
        }

        /// <summary>
        /// 夢塵會成交時接在產出後面的純度與下一級的門檻，例如「（平均純度 72，80 以上更好）」；
        /// 已經是最高級寫「最高級」。只寫門檻、不列每一級會給什麼。其他交換、收走卻不給的（純度不夠另有一句）回傳空字串。
        /// 加強版的平均顯示時捨去小數：門檻都是整數，捨去後一定比下一級的門檻小，不會出現「平均純度 80，80 以上更好」
        /// （四捨五入的話 79.6 會顯示成 80）；判斷級數用原始的 double。
        /// </summary>
        public static string PurityNote(Strings s, SimAccepted a)
        {
            if (a == null || a.NoOutput) return "";
            if (a.Barter.Id == ExchangeSim.DreamDustBarterId)
                return string.Format(s.Paren, a.PuritySum >= ExchangeSim.DreamDustBetterPurity
                    ? string.Format(s.PuritySumMax, a.PuritySum)
                    : string.Format(s.PuritySumNext, a.PuritySum, ExchangeSim.DreamDustBetterPurity));
            if (a.Barter.Id == ExchangeSim.ImprovedDreamDustBarterId)
            {
                int shown = (int)Math.Floor(a.PurityAverage);
                var next = ExchangeSim.NextImprovedTier(a.PurityAverage);
                return string.Format(s.Paren, next == null
                    ? string.Format(s.PurityAvgMax, shown)
                    : string.Format(s.PurityAvgNext, shown, next.Value));
            }
            return "";
        }

        /// <summary>
        /// 同一筆夢塵換好幾次、合併成一行時的純度：括號只寫最差的那次。只有一次的照 PurityNote(a)。
        /// 加強版看最低的平均（捨去小數、判斷級數用原始的 double，同 PurityNote）；普通夢塵看這幾次（都換得到東西的）裡最低的合計。
        /// 其他交換、空的清單回傳空字串。
        /// </summary>
        public static string PurityNote(Strings s, IList<SimAccepted> run)
        {
            if (run == null || run.Count == 0) return "";
            if (run.Count == 1) return PurityNote(s, run[0]);
            var id = run[0].Barter.Id;
            if (id == ExchangeSim.DreamDustBarterId)
            {
                int min = run.Min(a => a.PuritySum);
                return string.Format(s.Paren, min >= ExchangeSim.DreamDustBetterPurity
                    ? string.Format(s.PuritySumMinMax, min)
                    : string.Format(s.PuritySumMinNext, min, ExchangeSim.DreamDustBetterPurity));
            }
            if (id == ExchangeSim.ImprovedDreamDustBarterId)
            {
                double min = run.Min(a => a.PurityAverage);
                int shown = (int)Math.Floor(min);
                var next = ExchangeSim.NextImprovedTier(min);
                return string.Format(s.Paren, next == null
                    ? string.Format(s.PurityAvgMinMax, shown)
                    : string.Format(s.PurityAvgMinNext, shown, next.Value));
            }
            return "";
        }

        /// <summary>零寬空白（U+200B）：看不見、不佔寬度，繁中 mod 把它當成詞邊界。</summary>
        const char ZeroWidthSpace = (char)0x200B;

        /// <summary>
        /// 把遊戲名稱或名稱清單代進句子（{0}、{1}…），照這份字串要不要標名稱的邊界（Strings.MarkNameEdges，手寫繁中才有）、
        /// 補的空白要不要用不斷行空白（Strings.NoBreakSpaces，中文、日文）。
        /// </summary>
        public static string Fill(Strings s, string format, params string[] names) =>
            Fill(s != null && s.MarkNameEdges, s != null && s.NoBreakSpaces, format, names);

        /// <summary>
        /// 把名稱填進句子，名稱和前後的字之間：
        /// - 名稱以 ASCII 英數字結尾（例如「×2」）、後面直接接非 ASCII 的字母時補一個空白，
        ///   免得變成「彈藥 ×2會被清掉」（中英混排的習慣；每個語言都做）。noBreakSpaces（中文、日文）時補不斷行空白，
        ///   遊戲的提示框才不會在「×2」後面斷行。
        /// - markNameEdges（手寫繁中）：名稱的第一個字是漢字而前一個字也是漢字時前面加零寬空白，最後一個字是漢字而後一個字也是漢字時
        ///   後面加零寬空白。繁中 mod 的短詞表看詞邊界（詞的頭尾是漢字時，前後不能緊貼漢字），「多放的撬棍會被清掉」裡的 2 字名稱
        ///   不隔開就不會被轉成繁中（2026-11-14 使用者定的做法）。格式的開頭、結尾、標點旁本來就是邊界，不加。
        /// 只認 {數字} 這種佔位符（mod 的格式都是這種）；格式有別的寫法（{{、{0:N0}）時照 string.Format，不補空白與零寬空白。
        /// </summary>
        public static string Fill(bool markNameEdges, bool noBreakSpaces, string format, params string[] names)
        {
            if (format == null) return null;
            if (names == null) names = new string[0];
            // 切成字面與名稱，名稱的前後要看相鄰的字（相鄰的可能是另一個名稱，例如「全新」接「濾水器」）
            var parts = new List<string>();
            var isName = new List<bool>();
            int lit = 0;
            for (int i = 0; i < format.Length; i++)
            {
                char c = format[i];
                if (c != '{' && c != '}') continue;
                int j = i + 1;
                while (c == '{' && j < format.Length && format[j] >= '0' && format[j] <= '9') j++;
                if (c == '{' && j > i + 1 && j < format.Length && format[j] == '}'
                    && int.TryParse(format.Substring(i + 1, j - i - 1), out int idx) && idx < names.Length)
                {
                    parts.Add(format.Substring(lit, i - lit));
                    isName.Add(false);
                    parts.Add(names[idx] ?? "");
                    isName.Add(true);
                    i = j;
                    lit = j + 1;
                    continue;
                }
                return string.Format(format, names);
            }
            parts.Add(format.Substring(lit));
            isName.Add(false);

            var sb = new StringBuilder();
            for (int k = 0; k < parts.Count; k++)
            {
                var p = parts[k];
                if (!isName[k] || p.Length == 0)
                {
                    sb.Append(p);
                    continue;
                }
                if (markNameEdges && sb.Length > 0 && IsHan(sb[sb.Length - 1]) && IsHan(p[0])) sb.Append(ZeroWidthSpace);
                sb.Append(p);
                // 後一個字：後面第一個不是空的部分（字面或下一個名稱）的開頭；名稱在格式最後就沒有
                int after = k + 1;
                while (after < parts.Count && parts[after].Length == 0) after++;
                if (after >= parts.Count) continue;
                char next = parts[after][0];
                char last = p[p.Length - 1];
                if (last < 128 && char.IsLetterOrDigit(last) && next >= 128 && char.IsLetter(next)) sb.Append(noBreakSpaces ? Strings.NoBreakSpace : ' ');
                else if (markNameEdges && IsHan(last) && IsHan(next)) sb.Append(ZeroWidthSpace);
            }
            return sb.ToString();
        }

        /// <summary>
        /// 漢字（照繁中 mod 的 TextConverter.IsHan）：CJK 擴充 A、基本區、相容區、〇，代理字元（擴充 B 以後的字）也算。
        /// 範圍要和它一樣：它認的邊界才是我們要補的地方。
        /// </summary>
        static bool IsHan(char c) =>
            (c >= 0x3400 && c <= 0x4DBF) || (c >= 0x4E00 && c <= 0x9FFF) || (c >= 0xF900 && c <= 0xFAFF) || c == 0x3007
            || (c >= 0xD800 && c <= 0xDFFF);

        /// <summary>「濾水器 2/3（還差 1 個 → 全新濾水器）」；條件有好幾種時依名稱分組。名稱與「2/3」之間是 Strings.Space（中日文不斷行）。</summary>
        public static string PartialText(Strings s, SimPartial pp)
        {
            var order = new List<string>();
            var have = new Dictionary<string, int>();
            var need = new Dictionary<string, int>();
            for (int i = 0; i < pp.Barter.Conditions.Count; i++)
            {
                var label = pp.Barter.Conditions[i].Label;
                if (!need.ContainsKey(label)) { order.Add(label); need[label] = 0; have[label] = 0; }
                need[label]++;
                if (pp.Matched[i]) have[label]++;
            }
            int missing = pp.Matched.Count(m => !m);
            var groups = string.Join(s.ListSep, order.Select(l => $"{l}{s.Space}{have[l]}/{need[l]}"));
            return groups + string.Format(s.Paren, string.Format(s.Missing, missing) + s.Arrow + pp.Barter.Output);
        }

        /// <summary>
        /// 夜間報告那一行：只寫留下了什麼；只換到黑市聲望時寫聲望；
        /// 收走了卻什麼都沒留下（夢塵純度不夠）才寫收走了什麼。都沒有就回傳 null（不加行）。
        /// repLabel 是遊戲的「黑市聲望」；和數字之間是 Strings.Space（中日文不斷行）。
        /// 聲望是這晚各筆變化的總和，捨入與寫法照 RoundRep、FormatRep，和 NightDeal.NoOutput（IsNoOutput）同一種捨入。
        /// </summary>
        public static string Report(Strings s, IList<NightDeal> deals, string repLabel)
        {
            if (deals == null || deals.Count == 0) return null;
            var outputs = deals.SelectMany(d => d.Outputs).ToList();
            var destroyed = deals.SelectMany(d => d.Destroyed).ToList();
            double rep = RoundRep(deals.Sum(d => d.RepDelta));
            string repText = rep == 0 ? null : $"{repLabel}{s.Space}{(rep > 0 ? "+" : "")}{FormatRep(rep)}";

            var parts = new List<string>();
            if (outputs.Count > 0)
                parts.Add(Fill(s, s.ReportLeft, Group(s, outputs) + (repText == null ? "" : string.Format(s.Paren, repText))));
            else if (repText != null)
                parts.Add(Fill(s, s.ReportRepOnly, repText));
            // 純度那句只用在夢塵；其他（例如黑市聲望已經到頂、拾荒者信物換不到聲望）寫一般的
            // 同一筆換了好幾次、每次都沒留下東西（裝了地下交易所加次，普通夢塵每次都純度不夠）合成一句，收走的合併計數
            foreach (var g in deals.Where(d => d.NoOutput).GroupBy(d => d.BarterId)) // GroupBy 照第一次出現的順序
                parts.Add(Fill(s, g.Key == ExchangeSim.DreamDustBarterId ? s.ReportNothing : s.ReportNothingPlain, Group(s, g.SelectMany(d => d.Taken))));
            if (destroyed.Count > 0)
                parts.Add(Fill(s, s.ReportDestroyed, Group(s, destroyed)));
            // 兩兩照 fmt.sentences 接起來（英文中間空一格、中文直接接）
            return parts.Count == 0 ? null : parts.Aggregate((a, b) => string.Format(s.Sentences, a, b));
        }

        /// <summary>
        /// 結束一天的提醒（紫字）：交易所換來的一行、多放的一行、疊著換不到的一行（地下交易所加次＋Stackable Keycards）、
        /// 差一點的一行（2.8.0），照這個順序；第二行以後說「也會」。nightly（照加次 mod 的規則算的）時多放那句寫「次數用完」。都沒有回傳 null。
        /// </summary>
        public static string Reminder(Strings s, IList<string> outputs, IList<string> surplus, IList<string> stacked = null, bool nightly = false,
            IList<string> partial = null)
        {
            var parts = new List<string>();
            if (outputs != null && outputs.Count > 0) parts.Add(Fill(s, s.Reminder, Group(s, outputs)));
            if (surplus != null && surplus.Count > 0)
                parts.Add(Fill(s, parts.Count > 0
                    ? (nightly ? s.ReminderSurplusAlsoNightly : s.ReminderSurplusAlso)
                    : (nightly ? s.ReminderSurplusNightly : s.ReminderSurplus), Group(s, surplus)));
            if (stacked != null && stacked.Count > 0)
                parts.Add(Fill(s, parts.Count > 0 ? s.ReminderStackedAlso : s.ReminderStacked, Group(s, stacked)));
            if (partial != null && partial.Count > 0)
                parts.Add(Fill(s, parts.Count > 0 ? s.ReminderPartialAlso : s.ReminderPartial, Group(s, partial)));
            return parts.Count == 0 ? null : string.Join("\n", parts);
        }

        /// <summary>
        /// 結束一天的值錢東西那一行（橘字）：清單照 ValuableList；also（上面有紫字）時說「也會」。沒有東西回傳 null。
        /// </summary>
        public static string ValuablesReminder(Strings s, IList<SimValuable> items, bool also)
        {
            var list = ValuableList(s, items);
            return list == null ? null : Fill(s, also ? s.ReminderValuablesAlso : s.ReminderValuables, list);
        }

        /// <summary>
        /// 走私者暗格（改進）防呆那一行：groups 是 ExchangeSim.BayTaken 的分組換成名稱（容器的名稱、裡面會被收走的東西），照它的順序。
        /// 同名的容器合併成一組（例如兩個治安部物資箱），排在第一次出現的位置；組內的東西同名合併計數（Group，和其他行一樣）。
        /// 一組照 remind.bay_in、組與組之間 remind.bay_sep、整行 remind.bay；代入照 Fill（中文名稱旁的空白、零寬空白）。
        /// 沒有東西回傳 null（不顯示）。
        /// </summary>
        public static string BayWarning(Strings s, IEnumerable<(string Container, IEnumerable<string> Items)> groups)
        {
            if (groups == null) return null;
            var order = new List<string>();
            var items = new Dictionary<string, List<string>>();
            foreach (var (container, names) in groups)
            {
                var list = names?.ToList();
                if (list == null || list.Count == 0) continue;
                var key = container ?? "";
                if (!items.TryGetValue(key, out var all))
                {
                    all = new List<string>();
                    items[key] = all;
                    order.Add(key);
                }
                all.AddRange(list);
            }
            if (order.Count == 0) return null;
            var parts = order.Select(c => Fill(s, s.BayIn, c, Group(s, items[c])));
            return Fill(s, s.Bay, string.Join(s.BaySep, parts));
        }

        /// <summary>
        /// 夜間報告插進遊戲 nightLogs 的那一行：紫色的內容＋句尾小一號灰字的 mod 標示。
        /// 標示在顯示時才接上、不存進資料檔，所以舊版留下的紀錄重看時也有標示，語言跟著目前的設定。
        /// 格式的三段放在 ReportLog（認得哪一行是我們的也靠它）。
        /// </summary>
        public static string ReportLine(Strings s, string text, string purple, string gray) =>
            ReportLog.Head(purple) + text + ReportLog.Mid(gray) + s.ReportTag + ReportLog.Tail;

        /// <summary>
        /// 清單右下的紅字：兩行，第二行小一號。用 TMP 的 rich text。
        /// 第一行一律用 mod 的短句（遊戲的說明有三句，太長；見 Strings.BannedShort）。
        /// 聲望與門檻用 &lt;nobr&gt; 包起來：放不下時 TMP 自動換行會把減號當成可以斷的地方，「-200」被拆成「-」和「200」兩行
        /// （2.2.0 實機測試第 9 步，最長字串模式挑到西文那句時）。
        /// </summary>
        public static string BannedBlock(Strings s, int rep, int threshold, int bigSize, int smallSize)
        {
            var sb = new StringBuilder();
            sb.Append($"<size={bigSize}>").Append(s.BannedShort).Append("</size>\n");
            sb.Append($"<size={smallSize}>").Append(string.Format(s.RepLine, $"<nobr>{rep}</nobr>", $"<nobr>{threshold}</nobr>")).Append("</size>");
            return sb.ToString();
        }
    }
}
