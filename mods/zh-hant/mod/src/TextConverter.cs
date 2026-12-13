using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace ProbablyStolenZhHant
{
    /// <summary>
    /// 顯示層的簡轉繁：只在文字要顯示時轉換，不動字串表與存檔（遊戲內部仍是簡體，存檔可自由拔除 mod）。
    /// 順序：整句對照 → 佔位符樣板 → 短詞分詞＋OpenCC＋術語表。已經是繁體的字串不會再轉。
    /// 整句對照是執行時從遊戲的簡中字串表逐條翻譯（Translator）建立的，發布的檔案不含遊戲原文。
    /// </summary>
    public sealed class TextConverter
    {
        static readonly Regex Markup = Translator.Markup;

        readonly Translator _tr;
        readonly Dictionary<string, string> _exact = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<string, string> _exactTrim = new Dictionary<string, string>(StringComparer.Ordinal); // 去掉前後空白的版本
        // 模組權限的說明（字串表 UI/ui_mods_cap_* 的原文 → 譯文）：遊戲用「, 」接成清單、要逐項套譯文的只有 ModCapability.DisplayName（其他用「, 」接的清單照舊走後備轉換，結果相同），TryList 逐項只查這裡
        readonly Dictionary<string, string> _caps = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly HashSet<string> _keyPrefixes = new HashSet<string>(StringComparer.Ordinal);
        // 樣板第一個佔位符前的字不到 PrefixLen 個時的那幾個字（「房东将于{2}…」的「房东将于」）：畫面上那裡已經代入了數字，
        // 取前 PrefixLen 字查 _keyPrefixes 查不到，斷行的句子就不拼接（2026-11-21 離線驗證發現），另外用這個認開頭，見 CouldStartKey
        readonly HashSet<string> _keyHeads = new HashSet<string>(StringComparer.Ordinal);
        // 本身有空格的整句去掉空格後的樣子（去掉後和別句相同、譯文不同的不收），與字面有空格、前後都有固定文字的樣板：
        // 遊戲在空格斷行時拿掉那個空格，拼起來對不上，拼接比對時忽略空格再查一次，見 LookupJoined
        readonly Dictionary<string, string> _exactNoSpace = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly List<Template> _spacedTemplates = new List<Template>();
        readonly List<Template> _templates = new List<Template>();
        readonly List<Template> _plainTemplates = new List<Template>(); // 字面沒有簡體專用字的樣板，見 ConvertCore
        // 上面每個樣板最長的一段固定字（去重）：不用轉的帶標籤文字含有其中一段才逐段處理，見 ConvertSimplified
        string[] _plainLiterals = new string[0];
        readonly bool[] _plainLiteralStart = new bool[char.MaxValue + 1]; // 上面每段固定字的第一個字
        // 有樣板沒有任何固定字（字面全是標記與佔位符）：用固定字篩選會漏掉它，篩選就不用（目前沒有這種樣板）
        bool _plainWithoutLiteral;
        // 字串表裡本身有換行的整句（多行說明），去掉換行後的樣子，依第一個字分組，見 TryMultiline
        readonly Dictionary<char, List<MultiLine>> _multiline = new Dictionary<char, List<MultiLine>>();
        // 單位改成英文時，字面沒有簡體專用字、只因為單位才和譯文不同的樣板（「耗水率：{0}毫升/天」）：佔位符要是數字才套，見 TryUnits
        readonly List<Template> _unitTemplates = new List<Template>();
        // 沒有簡體專用字、譯文卻不同的短詞（例如聲望特性的狀態標籤、某些職稱）：不用轉的文字裡也要換掉，見 ReplacePlainPhrases。
        // 這裡的文字多半是玩家打的繁體、別的 mod 的繁中，所以換的時候要看詞的邊界（2026-11-14）：任何位置都換的話，
        // 「這表示例如」會變成「這表範例如」、「技巧手冊」變成「技心靈手巧冊」（短詞跨兩個詞對到）
        readonly Dictionary<char, List<KeyValuePair<string, string>>> _plainPhrases = new Dictionary<char, List<KeyValuePair<string, string>>>();
        // 上面的短詞裡，3 個字以上的物品名稱與顧客名稱：不看詞的邊界、任何位置都換。交易所預覽的繁中句子會代入遊戲的簡中物品名稱
        // （「多放的速食拉面會被清掉」），名稱前後都是漢字，看邊界就換不到；3 個字以上的名稱碰巧出現在別的句子裡的機會很小。
        // 2 個字的（「撬棍」「彩票」）照樣看邊界，見 ReplacePlainPhrases
        readonly HashSet<string> _freePlainPhrases = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<char, List<KeyValuePair<string, string>>> _phrases = new Dictionary<char, List<KeyValuePair<string, string>>>();
        readonly bool[] _trigger = new bool[char.MaxValue + 1];
        // 沒有簡體專用字、轉換後卻會變的詞，依開頭兩個字分組；_phraseStart 標開頭的字，見 Build。來源有兩個：OpenCC 的詞組
        // （「桶里」→「桶裡」、「一只」→「一隻」）與術語表標了「觸發」的詞（「信息」→「資訊」，Translator.TriggerTerms）
        readonly Dictionary<int, List<string>> _triggerPhrases = new Dictionary<int, List<string>>();
        readonly bool[] _phraseStart = new bool[char.MaxValue + 1];
        // 繁體的字：OpenCC 會轉出來、簡中原文裡從沒出現過的漢字（「這」「們」「裡」）。有這種字的文字已經是繁體，不看上面的詞，見 Build
        readonly bool[] _traditional = new bool[char.MaxValue + 1];
        // 轉換結果的快取，中文模式與其他語言各一份：樣板的佔位符、錄音機的台詞會再轉一次（Convert），那時中文模式才套寫死英文的規則，
        // 結果和語言有關。共用一份的話，換語言後照用另一個語言的結果（2026-11-14 審查時發現）
        readonly Dictionary<string, string> _cacheZh = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<string, string> _cacheOther = new Dictionary<string, string>(StringComparer.Ordinal);
        Dictionary<string, string> Cache => ChineseActive ? _cacheZh : _cacheOther;
        /// <summary>
        /// 每份快取的上限：含簡體字的動態文字（帶數字的提示框）每種寫法都留一筆，玩久了只增不減（GPT 審查 2026-12-04-1809-full #13）。
        /// 滿了就把那一份整個清掉（同 ShownText 的做法），清掉只是之後重算一次，結果不變。
        /// </summary>
        public int MaxCache = 20000;
        public long CacheClears;
        public int CacheCount => _cacheZh.Count + _cacheOther.Count;
        readonly HashSet<string> _unchanged = new HashSet<string>(StringComparer.Ordinal); // 轉換前後相同的短字串（例如沒有簡體專用字的人名），認說話者用

        TextConverter(Translator tr) { _tr = tr; }

        /// <summary>整句對照查不到、靠後備轉換的字串（原文 → 結果），用來檢查漏網之魚。只在 CollectMisses 時收集。</summary>
        public readonly Dictionary<string, string> Misses = new Dictionary<string, string>(StringComparer.Ordinal);
        /// <summary>
        /// 要不要收集 Misses：只有除錯模式會寫成 misses.tsv，平常收了也沒用、只會一直變大（GPT 審查 2026-12-04-1809-full #13）。
        /// mod 建正式的轉換器時照除錯模式設；離線驗證重播 misses.tsv 時打開。
        /// </summary>
        public bool CollectMisses;

        /// <summary>寫死在程式碼裡的英文（text/hardcoded.tsv）：觸發字串、正規表示式、替換文字。</summary>
        readonly List<(string trigger, Regex re, string repl)> _hardcoded = new List<(string, Regex, string)>();

        /// <summary>遊戲語言是中文時才翻譯寫死的英文（由 mod 依目前語言設定）。</summary>
        public bool ChineseActive;

        public long Calls, ExactHits, TemplateHits, FallbackHits, CacheHits, Skipped, HardcodedHits, Ticks;
        /// <summary>多行整句在組合文字裡對上的次數（TryMultiline），離線驗證確認每條多行整句都真的走到這裡。</summary>
        public long MultilineHits;
        /// <summary>
        /// 照原文行長分配譯文以後要不要做避頭尾（FixLineBreaks）。mod 一律開著；離線驗證另建一個關掉的轉換器，比較修前修後。
        /// 轉換結果有快取，轉過字以後再改這個不會重算
        /// </summary>
        internal bool LineBreakRules = true;
        /// <summary>避頭尾讓前一行讓字下去的次數、把標點吊回上一行的次數、兩種都做不到而照原樣的次數（離線驗證統計用）。</summary>
        internal long LineBreakShifts, LineBreakHangs, LineBreakUnfixed;
        public int ExactCount => _exact.Count;
        /// <summary>載入的寫死英文規則數（「=表/key」參照找不到而略過的不算），log 用來確認 hardcoded.tsv 有載入。</summary>
        public int HardcodedCount => _hardcoded.Count;
        public int TemplateCount => _templates.Count;
        public int TriggerCount { get; private set; }
        public int TriggerPhraseCount { get; private set; }
        /// <summary>術語表標了「觸發」、卻被篩掉的詞（「詞（原因）」），預期是空的；字串表還沒載入的暫用轉換器不建詞觸發，也是空的。</summary>
        public readonly List<string> SkippedTriggerTerms = new List<string>();
        public int PhraseCount { get; private set; }
        public int PlainPhraseCount { get; private set; }
        /// <summary>無簡體字的短詞裡，不看詞的邊界、任何位置都換的名稱數（3 個字以上的物品名稱與顧客名稱）。</summary>
        public int FreePlainPhraseCount => _freePlainPhrases.Count;
        /// <summary>建立時翻譯的字串表條目數；同一句原文有兩種譯文、只能留一種的次數。</summary>
        public int EntryCount { get; private set; }
        public int Conflicts { get; private set; }
        /// <summary>多行整句的索引收了幾條（見 TryMultiline）。</summary>
        public int MultilineCount { get; private set; }
        /// <summary>存檔裡舊版的物品文字（Translator.OldItems）收進整句對照的條數；log 用來核對（101-Rev5 是 89 條）。</summary>
        public int OldItemCount { get; private set; }
        /// <summary>舊版物品文字裡，這版字串表沒有那個 key（或那條是空的）、沒有現在的譯文可以對的條數。</summary>
        public int OldItemNoKey { get; private set; }
        /// <summary>舊版物品文字裡，就是那個 key 現在的原文的條數（官方改回去了，或跑的是舊版遊戲）：整句對照本來就有，不用另外收。</summary>
        public int OldItemCurrent { get; private set; }
        /// <summary>舊版物品文字撞到別的 key 現在的原文（或兩個 key 的舊句子相同、現在的譯文不同）、沒收的（「表/key（原因）」），預期是空的。</summary>
        public readonly List<string> OldItemClashes = new List<string>();
        /// <summary>多行整句裡沒收進索引的（「原文開頭（原因）」：譯文行數不同、空行對不上、去掉換行後和別句相同），預期是空的。</summary>
        public readonly List<string> MultilineSkipped = new List<string>();

        /// <summary>字面沒有簡體專用字、套用後字面會變的樣板（原文, 譯文），離線驗證逐條測用。</summary>
        internal List<KeyValuePair<string, string>> PlainTemplatePairs()
        {
            var list = new List<KeyValuePair<string, string>>();
            foreach (var t in _plainTemplates) list.Add(new KeyValuePair<string, string>(t.Source, t.Target));
            return list;
        }

        /// <summary>短詞表（_phrases、_plainPhrases、_freePlainPhrases）裡的每個詞（可能重複），離線驗證確認存檔裡舊版的物品文字一條都沒進去。</summary>
        internal List<string> PhraseKeys()
        {
            var list = new List<string>();
            foreach (var d in new[] { _phrases, _plainPhrases })
                foreach (var l in d.Values)
                    foreach (var kv in l) list.Add(kv.Key);
            list.AddRange(_freePlainPhrases);
            return list;
        }

        /// <summary>佔位符可以跨行的樣板（原文, 佔位符；見 Template.IsBlock），離線驗證確認只有已知的幾條用。</summary>
        internal List<KeyValuePair<string, string>> BlockPlaceholders()
        {
            var list = new List<KeyValuePair<string, string>>();
            foreach (var t in _templates)
                foreach (var n in t.BlockNames()) list.Add(new KeyValuePair<string, string>(t.Source, n));
            return list;
        }

        // TextMeshPro 內建標籤；其他 <...> 視為 Text Animator 標籤（Text Animator 會先拿掉自己的標籤再交給 TMP）
        static readonly HashSet<string> TmpTags = new HashSet<string>(StringComparer.Ordinal)
        {
            "a", "align", "allcaps", "alpha", "b", "br", "color", "cspace", "font", "font-weight", "gradient", "i",
            "indent", "line-height", "line-indent", "link", "lowercase", "margin", "mark", "mspace", "nobr",
            "noparse", "page", "pos", "rotate", "s", "size", "smallcaps", "space", "sprite", "strikethrough",
            "style", "sub", "sup", "u", "uppercase", "voffset", "width",
        };
        static readonly Regex TagRe = new Regex(@"<\s*/?\s*([A-Za-z\-]+)[^<>]*>", RegexOptions.Compiled);
        static readonly Regex PhraseExclude = new Regex(@"[<>{}\n。！？，…、；：]", RegexOptions.Compiled);

        static string StripAnimTags(string s) =>
            s.IndexOf('<') < 0 ? s : TagRe.Replace(s, m => TmpTags.Contains(m.Groups[1].Value.ToLowerInvariant()) ? m.Value : "");

        /// <summary>
        /// 由字串表的條目（表、key、簡中原文）建立對照；entries 依表名排序、表內依 key 的順序。
        /// 同一句原文有兩種譯文時，保留第一個（同 tools/export_mod_data.py）。hardcoded 是 hardcoded.tsv 的內容，可為 null（不套寫死英文的規則）。
        /// </summary>
        public static TextConverter Build(Translator tr, IEnumerable<(string table, string key, string src)> entries, string hardcoded)
        {
            var c = new TextConverter(tr);
            var outChars = new HashSet<char>();
            var srcChars = new HashSet<char>();
            var outText = new StringBuilder(); // 全部譯文，用來確認短詞不會出現在已轉好的文字裡
            var byKey = new Dictionary<string, string>(); // 「表/key」→ 譯文，給 hardcoded.tsv 的參照用
            // 單位改成英文時，另外記下三個開關都開時的整句對照與全部譯文：短詞表照它建，只差在單位的條目（原文和譯文本來一樣）
            // 不會變成短詞，玩家打的字裡有同樣的詞也不會被換（整句查表照樣換）；樣板也靠它分出只因為單位才收進來的。
            // 單位都用中文時就是 _exact 與 outText 本身
            bool split = !tr.Units.AllChinese;
            var zhExact = split ? new Dictionary<string, string>(StringComparer.Ordinal) : c._exact;
            var zhText = split ? new StringBuilder() : outText;
            // 物品名稱（Item 表的 *_name）與顧客名稱（ClientName 表）的原文：短詞表裡 3 個字以上的名稱不看詞的邊界，見 _freePlainPhrases
            var names = new HashSet<string>(StringComparer.Ordinal);
            void Add(string s, string d)
            {
                if (s == d && s.Length > 0 && s.Length <= MaxSpeaker) c._unchanged.Add(s);
                if (string.IsNullOrEmpty(s) || s == d) return;
                if (!TryAdd(c._exact, s, d) && c._exact[s] != d) c.Conflicts++;
            }
            void AddZh(string s, string d)
            {
                if (split && !string.IsNullOrEmpty(s) && s != d) TryAdd(zhExact, s, d);
            }
            // 舊版物品文字（見下面）用：每個 key 現在的原文與三個開關都開時的譯文、現在的原文（含去掉 Text Animator 標籤的）是哪個 key 的
            var srcByKey = new Dictionary<string, string>(StringComparer.Ordinal);
            var zhByKey = split ? new Dictionary<string, string>(StringComparer.Ordinal) : byKey;
            var keyBySrc = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (table, key, src) in entries)
            {
                if (string.IsNullOrEmpty(src)) continue;
                var dst = tr.Translate(table, key, src, out var zhDst);
                if ((table == "Item" && key.EndsWith("_name", StringComparison.Ordinal)) || table == "ClientName")
                {
                    names.Add(src);
                    names.Add(StripAnimTags(src));
                }
                byKey[table + "/" + key] = dst;
                srcByKey[table + "/" + key] = src;
                if (split) zhByKey[table + "/" + key] = zhDst;
                if (!keyBySrc.ContainsKey(src)) keyBySrc[src] = table + "/" + key;
                var stripped = StripAnimTags(src);
                if (!keyBySrc.ContainsKey(stripped)) keyBySrc[stripped] = table + "/" + key;
                if (table == "UI" && key.StartsWith(CapKeyPrefix, StringComparison.Ordinal) && src != dst) TryAdd(c._caps, src, dst);
                c.EntryCount++;
                foreach (var ch in dst) outChars.Add(ch);
                foreach (var ch in src) srcChars.Add(ch);
                outText.Append(dst).Append('\n');
                Add(src, dst);
                Add(StripAnimTags(src), StripAnimTags(dst));
                if (split)
                {
                    zhText.Append(zhDst).Append('\n');
                    AddZh(src, zhDst);
                    AddZh(StripAnimTags(src), StripAnimTags(zhDst));
                }
            }
            // 存檔裡舊版的物品文字（old-items.tsv）：遊戲讀檔時物品的名稱、短說明、flavor 照拿到那時的簡中設回去，官方改了字串表以後
            // 舊物品顯示舊句子。每條當成那個 key 的另一個原文，對到那個 key 現在的譯文（上面 Translate 的結果：自動轉換＋逐條修正＋縮排＋單位，
            // 和新拿到的物品一模一樣），收進整句對照。之後的多行索引、樣板（舊句子的 {0}）、拼接的開頭索引都從 _exact 建，
            // 所以逐行（多行說明書在提示框裡）、代入數字、拼在提示框裡都走和現在的條目一樣的路，不另開一條。
            // 只收整句：每次設文字的成本只是對照表多了這幾十條，沒命中的字串不多做事。
            // 舊句子不進短詞表（下面建短詞時跳過 oldSrcs，使用者 2026-12-13 定）：舊名稱「桶装水」是一般詞，進了短詞表，
            // 別的 mod 的簡中、玩家打的簡體裡的「用这个桶装水」也會被換成「用這個水桶」。代價是舊名稱夾在一整句裡時
            // （標籤印表機取過名的「自訂名 (原名)」、別的 mod 拼進句子的名稱）照舊走後備轉換、顯示舊名稱的自動轉換；
            // 遊戲用 {0} 樣板代入名稱的句子不受影響（代入的值會再整句查表）。例外是樣板在 {0} 後面接全形左括號、名稱本身也有的
            // （沒收清單「{0}（{1}信用点）」配「名片（药商）」）：樣板切在名稱裡的括號，代入的值不是整個名稱，和沒有 old-items.tsv 時一樣
            // 顯示自動轉換（樣板比對本來的限制，進不進短詞表都一樣）
            // 舊句子是現在某一條的原文時以現在的字串表為準：同一個 key 的（官方改回去了、或跑的是舊版遊戲）本來就有，不用收；
            // 別的 key 的（不該發生，tools/old_items.py 產生時就排除了）不收、記進 OldItemClashes。
            // 字串表還沒載入的暫用轉換器沒有現在的譯文，全部算「沒有這個 key」，不收
            var oldOwner = new Dictionary<string, string>(StringComparer.Ordinal); // 舊句子 → 對到的 表/key
            var oldSrcs = new HashSet<string>(StringComparer.Ordinal); // 收進整句對照的舊句子（含去掉標籤的）：建短詞時跳過
            foreach (var (table, key, src) in tr.OldItems)
            {
                var name = table + "/" + key;
                if (!byKey.TryGetValue(name, out var dst)) { c.OldItemNoKey++; continue; }
                if (srcByKey[name] == src) { c.OldItemCurrent++; continue; }
                var stripped = StripAnimTags(src);
                if (keyBySrc.TryGetValue(src, out var other) || keyBySrc.TryGetValue(stripped, out other))
                {
                    if (other == name) c.OldItemCurrent++; // 去掉標籤後就是這個 key 現在的原文
                    else c.OldItemClashes.Add($"{name}（舊句子是 {other} 現在的原文）");
                    continue;
                }
                if (oldOwner.TryGetValue(src, out var prev))
                {
                    if (byKey[prev] != dst) c.OldItemClashes.Add($"{name}（舊句子和 {prev} 的相同、現在的譯文不同）");
                    continue;
                }
                oldOwner[src] = name;
                c.OldItemCount++;
                oldSrcs.Add(src);
                oldSrcs.Add(stripped);
                Add(src, dst);
                Add(stripped, StripAnimTags(dst));
                if (split)
                {
                    var zd = zhByKey[name];
                    AddZh(src, zd);
                    AddZh(stripped, StripAnimTags(zd));
                }
            }
            foreach (var f in tr.Fills.Values)
            {
                foreach (var ch in f) outChars.Add(ch);
                outText.Append(f).Append('\n');
            }
            if (split)
                foreach (var f in tr.ChineseFillValues) zhText.Append(f).Append('\n');
            var zhOut = zhText.ToString();
            // 語言名稱不在這裡換（2026-12-13 起）：以前有「简体中文→繁體中文」（Demo 的中文語言選單）與
            // 「Simplified Chinese→Traditional Chinese」（正式版主選單的語言下拉選單）兩條整句對照，但別的 mod 的字也會被換
            // （Real Time Clock 自己的語言選單「繁體中文」「简体中文」兩個選項都變成繁體中文、关系网拓展說明的「支持简体中文」）。
            // 正式版遊戲裡已經沒有「简体中文」；下拉選單改由 LocaleDropdownPatch 只換那個選單

            // 簡體專用字：單獨轉換會變、而且沒出現在任何譯文裡；含這些字的字串才需要轉換
            for (int ch = 0; ch <= char.MaxValue; ch++)
                if (tr.Changes((char)ch) && !outChars.Contains((char)ch)) { c._trigger[ch] = true; c.TriggerCount++; }

            // 沒有簡體專用字、OpenCC 的詞組卻會轉的詞：別的 mod 的「收垃圾桶里的容器」沒有簡體專用字（「里」單獨轉是「裡」，
            // 但譯文裡有「卡路里」，所以不算），只看簡體專用字會整句跳過；「桶里」是 OpenCC 的詞組，要當成詞才轉成「桶裡」。
            // 只收 OpenCC 詞組會改、整個轉換（含術語表）結果也不同的詞，所以術語表換回去的不算（「台北」：OpenCC 轉成「臺北」，
            // 術語表「臺→台」又換回來）。同簡體專用字的規則，譯文裡出現過的詞也不算（「了解」「公布」），已轉好的文字不會被再轉一次。
            // 字串表還沒載入的暫用轉換器沒有譯文可以排除，不建（照舊只看簡體專用字，不然「我了解」會變成「我瞭解」）
            if (c.EntryCount > 0)
            {
                // 這些詞有些台灣繁體也會寫（「分布」→「分佈」、「看表格」的「看表」→「看錶」），別的 mod 自帶的繁中、玩家打的繁體字
                // 不能被轉，所以有繁體的字的文字不看這些詞。繁體的字是近似的判斷：OpenCC 會轉出來、和原本的字不同的漢字（字表與詞組的
                // 所有候選，見 OpenCC.IsOutput），扣掉簡中原文用過的。不用「譯文裡有、原文沒有」：譯文裡有逐條修正與術語表帶進來的
                // 簡繁共用字（「橘」「田」），簡中的「放在桶里的橘子」會被當成繁體
                for (int ch = 0x3400; ch <= char.MaxValue; ch++)
                    if (tr.CC.IsOutput((char)ch) && !srcChars.Contains((char)ch)) c._traditional[ch] = true;
                var candidates = new Dictionary<int, List<string>>();
                var added = new HashSet<string>(StringComparer.Ordinal);
                foreach (var kv in tr.CC.Phrases)
                    if (kv.Key.Length >= 2 && kv.Key != kv.Value && !c.HasTriggerChar(kv.Key) && tr.ConvertPlain(kv.Key) != kv.Key && added.Add(kv.Key))
                        AddByPair(candidates, kv.Key);
                // 術語表標了「觸發」的詞也算（2026-11-13）：台灣用語的換詞（「信息→資訊」「打印→列印」）只在術語表、OpenCC 第一層的詞組沒有，
                // 別的 mod 的「InfoBox＝信息框的第一行」沒有簡體專用字，以前整行不轉。術語表混著遊戲情境的修正（「天后→天後」）與
                // 台灣也常寫的詞（「智能」「禁用」），全收會誤轉繁體，所以只收人工挑過、標了觸發的。篩選和上面的詞組一樣，
                // 另外篩掉詞裡有繁體的字的；被篩掉的記在 SkippedTriggerTerms，log 與離線驗證列出來（標了卻沒生效要看得出來）
                var termCandidates = new List<string>();
                foreach (var k in tr.TriggerTerms)
                {
                    // 術語表的詞是 OpenCC 轉換後的寫法：標在轉了會變寫法的詞上（「網絡」，簡中是「网络」），詞裡有繁體的字，
                    // NeedsConversion 遇到繁體的字就不看詞觸發，收了也永遠不會生效，所以篩掉、列出來
                    string why = k.Length < 2 ? "不到 2 個字"
                        : c.HasTriggerChar(k) ? "詞裡有簡體專用字（本來就會轉）"
                        : c.HasTraditionalChar(k) ? "詞裡有繁體的字（不會生效）"
                        : tr.ConvertPlain(k) == k ? "轉換後不變"
                        : null;
                    if (why != null) { c.SkippedTriggerTerms.Add($"{k}（{why}）"); continue; }
                    termCandidates.Add(k);
                    if (added.Add(k)) AddByPair(candidates, k); // OpenCC 詞組已經收過的不重複算
                }
                var seen = new HashSet<string>(StringComparer.Ordinal);
                var outAll = outText.ToString();
                for (int i = 0; i + 1 < outAll.Length; i++)
                    if (candidates.TryGetValue(Pair(outAll, i), out var list))
                        foreach (var k in list)
                            if (k.Length <= outAll.Length - i && string.CompareOrdinal(outAll, i, k, 0, k.Length) == 0) seen.Add(k);
                foreach (var list in candidates.Values)
                    foreach (var k in list)
                        if (!seen.Contains(k))
                        {
                            AddByPair(c._triggerPhrases, k);
                            c._phraseStart[k[0]] = true;
                            c.TriggerPhraseCount++;
                        }
                foreach (var k in termCandidates)
                    if (seen.Contains(k)) c.SkippedTriggerTerms.Add($"{k}（出現在譯文裡）");
            }

            var noSpaceClash = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in c._exact)
            {
                var k = kv.Key.Trim();
                if (k.Length > 0 && !c._exactTrim.ContainsKey(k)) c._exactTrim[k] = kv.Value.Trim();
                // 拼接比對用的開頭索引（去掉前導空白／符號／括號後的前 1～6 字；樣板取第一個佔位符之前）
                int a = 0;
                while (a < k.Length && "-•·*[(（【「".IndexOf(k[a]) >= 0) a++;
                int end = k.IndexOf('{', a);
                if (end < 0) end = k.Length;
                for (int n = 1; n <= PrefixLen && a + n <= end; n++) c._keyPrefixes.Add(k.Substring(a, n));
                if (end < k.Length && end > a && end - a < PrefixLen) c._keyHeads.Add(k.Substring(a, end - a));
                if (k.IndexOf(' ') >= 0 && k.IndexOf('{') < 0)
                {
                    var ns = k.Replace(" ", "");
                    var v = kv.Value.Trim();
                    if (c._exactNoSpace.TryGetValue(ns, out var old) && old != v) noSpaceClash.Add(ns);
                    else c._exactNoSpace[ns] = v;
                }
            }
            foreach (var ns in noSpaceClash) c._exactNoSpace.Remove(ns);
            c.BuildMultiline();
            // 短詞（名稱、狀態等）：整句查不到時用來分詞，處理遊戲自己拼接的字串。照三個開關都開時的內容建（見上面 zhExact）。
            // 存檔裡舊版的物品文字不收（見上面 oldSrcs）
            foreach (var kv in zhExact)
            {
                if (oldSrcs.Contains(kv.Key)) continue;
                if (kv.Key.Length >= 2 && kv.Key.Length <= 12 && !PhraseExclude.IsMatch(kv.Key))
                {
                    // 「退出」「配置」「支付」這類原文也是正常的繁中詞、會出現在別的譯文裡，換掉會誤傷，所以只收譯文裡沒出現過的。
                    // 含簡體字的字串分詞時也一樣：行事曆上的某個短詞有專用譯文，同一個詞出現在別的句子裡時不能跟著換掉。
                    // 只看簡體專用字、不看詞觸發：「速食拉面」「游客」含詞觸發，但混在繁體裡（交易所預覽的繁中句子代入物品名稱）時
                    // NeedsConversion 不成立，要靠這張表換
                    bool plain = !c.HasTriggerChar(kv.Key);
                    if (plain && zhOut.IndexOf(kv.Key, StringComparison.Ordinal) >= 0) continue;
                    // 含簡體字、譯文和一般轉換不同的短詞（介面標籤「市场价」譯「市價」、「高级」譯「進階」）：一般轉換的結果出現在別的譯文裡，
                    // 表示別的句子照一般轉換譯，分詞時換成標籤的譯文會把長詞拆錯（「武器的市场价格」→「武器的市價格」），一樣不收。
                    // 譯文本身含一般轉換的結果時分不出來，照舊收
                    if (!plain)
                    {
                        var normal = tr.ConvertFallback(kv.Key);
                        if (normal != kv.Value && kv.Value.IndexOf(normal, StringComparison.Ordinal) < 0
                            && zhOut.IndexOf(normal, StringComparison.Ordinal) >= 0) continue;
                    }
                    AddByFirstChar(c._phrases, kv.Key, kv.Value);
                    c.PhraseCount++;
                    if (plain)
                    {
                        AddByFirstChar(c._plainPhrases, kv.Key, kv.Value);
                        c.PlainPhraseCount++;
                        if (names.Contains(kv.Key) && kv.Key.Trim().Length >= 3) c._freePlainPhrases.Add(kv.Key);
                    }
                }
            }
            foreach (var line in OpenCC.Lines(hardcoded))
            {
                if (line.Trim().Length == 0 || line.TrimStart().StartsWith("#")) continue;
                var p = line.Split('\t');
                if (p.Length < 3 || p[0].Length == 0) continue;
                var repl = p[2];
                // 「=表/key」：替換成字串表那一條的譯文（譯名和遊戲其他地方一致，公開的檔案也不用寫出遊戲原文）；
                // 字串表還沒載入（暫用轉換器）或找不到這條時先略過
                if (repl.StartsWith("="))
                {
                    if (!byKey.TryGetValue(repl.Substring(1), out var r)) continue;
                    repl = r.Replace("$", "$$");
                }
                // 單位改成英文時，替換文字的「$1千卡」換成「$1kcal」（參照的譯文在 Translator 已經換過）
                else repl = tr.Units.Apply(repl);
                c._hardcoded.Add((p[0], new Regex(p[1], RegexOptions.CultureInvariant), repl));
            }
            foreach (var d in new[] { c._phrases, c._plainPhrases })
                foreach (var list in d.Values)
                    list.Sort((a, b) => b.Key.Length.CompareTo(a.Key.Length)); // 長詞優先
            foreach (var kv in c._exact)
                if (kv.Key.IndexOf('{') >= 0 && Template.TryCreate(kv.Key, kv.Value, out var t))
                    c._templates.Add(t);
            // 字面部分越長的樣板越具體，先比對（避免「…{0}…」把別的樣板的字面也吃進佔位符）
            c._templates.Sort((a, b) => b.LiteralLength.CompareTo(a.LiteralLength));
            foreach (var t in c._templates)
                if (t.Anchored && t.Literal.IndexOf(' ') >= 0) c._spacedTemplates.Add(t);
            // 字面沒有簡體專用字、套用後字面卻會變的樣板（例如含「下周」「槽位」，套用後變成「下週」「欄位」）另外列出，
            // 不用轉的字串也要比對。只收字面會變的，所以單邊的樣板套上去也只是換掉那個詞，不怕寬鬆。
            // 只看簡體專用字、不看詞觸發：「你的{0}已被治愈！」的「治愈」是詞觸發，但佔位符填的是繁體（玩家取的名字）時
            // NeedsConversion 不成立，要靠這張表
            foreach (var t in c._templates)
            {
                if (c.HasTriggerChar(t.Literal) || t.KeepsLiteral) continue;
                c._plainTemplates.Add(t);
                // 三個開關都開時不會在這份清單裡的（原文和譯文本來一樣，例如「需要{0}毫升水」），是只因為單位改成英文才收進來的：
                // 佔位符什麼都吃，玩家打的「需要去超市買2000毫升水」也會對上，所以只在佔位符是遊戲代入的數字時才套。
                // 單位都用中文時不會有這種樣板、清單是空的，轉換和沒有開關時完全一樣
                if (split && !(zhExact.TryGetValue(t.Source, out var zd) && Template.TryCreate(t.Source, zd, out var zt) && !zt.KeepsLiteral))
                {
                    t.NumbersOnly = true;
                    c._unitTemplates.Add(t);
                }
            }
            var literals = new List<string>();
            foreach (var t in c._plainTemplates)
                if (t.LongestText.Length == 0) c._plainWithoutLiteral = true;
                else if (!literals.Contains(t.LongestText))
                {
                    literals.Add(t.LongestText);
                    c._plainLiteralStart[t.LongestText[0]] = true;
                }
            c._plainLiterals = literals.ToArray();
            return c;
        }

        /// <summary>
        /// 多行整句的索引（TryMultiline 用）：字串表裡 key 本身有換行的整句，去掉前後空白、再去掉換行，依第一個字分組。
        /// 譯文和原文行數不同、或某一行只有一邊是空行的不收：分不出譯文的哪一行該放到畫面上的哪一行。
        /// 去掉換行後和別的整句相同、或兩條多行整句去掉換行後相同但譯文不同的也不收：拼起來的字串分不出是哪一句。
        /// 有標記或佔位符的不收：拼接只接文字片段，標記不在拼起來的字串裡，永遠對不上。
        /// </summary>
        void BuildMultiline()
        {
            var all = new Dictionary<string, MultiLine>(StringComparer.Ordinal);
            var clash = new List<string>();
            foreach (var kv in _exact)
            {
                if (kv.Key.IndexOf('\n') < 0 || Markup.IsMatch(kv.Key)) continue;
                var src = kv.Key.Trim();
                var dst = kv.Value.Trim();
                var sl = src.Split('\n');
                if (sl.Length < 2) continue; // 換行只在頭尾：LookupFlexible 去掉空白就查得到
                var dl = dst.Split('\n');
                string why = sl.Length != dl.Length ? $"原文 {sl.Length} 行、譯文 {dl.Length} 行" : null;
                for (int i = 0; why == null && i < sl.Length; i++)
                    if ((sl[i].Trim().Length == 0) != (dl[i].Trim().Length == 0)) why = $"第 {i + 1} 行只有一邊是空行";
                var flat = src.Replace("\n", "");
                if (why == null && (_exact.ContainsKey(flat) || _exactTrim.ContainsKey(flat))) why = "去掉換行後和別的整句相同";
                if (why != null) { MultilineSkipped.Add($"{Head(src)}（{why}）"); continue; }
                if (all.TryGetValue(flat, out var old))
                {
                    if (string.Join("\n", old.Dst) != dst && !clash.Contains(flat)) clash.Add(flat);
                    continue;
                }
                var starts = new int[sl.Length + 1];
                for (int i = 0; i < sl.Length; i++) starts[i + 1] = starts[i] + sl[i].Length;
                all[flat] = new MultiLine
                {
                    Flat = flat, LineStart = starts, Dst = dl,
                    SrcLead = Lead(kv.Key), SrcTrail = Trail(kv.Key), DstLead = Lead(kv.Value), DstTrail = Trail(kv.Value),
                };
            }
            foreach (var f in clash)
            {
                all.Remove(f);
                MultilineSkipped.Add($"{Head(f)}（去掉換行後和別的多行整句相同、譯文不同）");
            }
            foreach (var m in all.Values)
            {
                if (!_multiline.TryGetValue(m.Flat[0], out var list)) _multiline[m.Flat[0]] = list = new List<MultiLine>();
                list.Add(m);
                MultilineCount++;
            }
        }

        static string Head(string s) => (s.Length > 20 ? s.Substring(0, 20) + "…" : s).Replace("\n", "⏎");
        static string Lead(string s) => s.Substring(0, s.Length - s.TrimStart().Length);
        static string Trail(string s) => s.Substring(s.TrimEnd().Length);

        /// <summary>不為 null 時記錄「轉換結果 → 原文」：字串表載入前的暫用轉換器用，載入後把畫面上這些字重新轉換。</summary>
        public Dictionary<string, string> Produced;

        /// <summary>
        /// 字串表載入、正式的轉換器換上之後，畫面上暫用轉換器那段時間設的字要設回哪個原文重轉（ZhHantMod.BuildConverter）；
        /// 傳回 null 表示不動。呼叫端再看正式的轉換器轉出來是不是和畫面一樣，一樣就不必重設。
        /// shown 是畫面上的字；recorded 是讀回的原文（ShownText 換回的，沒記就是 shown）；early 是暫用轉換器；
        /// produced 是暫用轉換器那段時間記下的 Produced（「轉換結果 → 原文」）的快照；
        /// wouldRepair 是顯示層會不會換 recorded 裡的缺翻訊息（MissingTranslations.WouldRepair）。
        /// 呼叫端要先把 early.Produced 拿出來、設成 null 再逐個物件呼叫：這裡的判斷會呼叫 early.Convert，Produced 還開著的話
        /// 會寫進新的「結果 → 原文」，後面的物件查到它，結果就和物件的順序有關（沒經過攔截的簡中先被處理，後面顯示同一段繁體、
        /// 沒有紀錄的物件會被設回簡中；2026-12-04 審查）。
        /// 1. 含缺翻訊息的：用 recorded（Produced 記的是顯示層換過之後的字，設回它會把原文記錯）。
        /// 2. 有紀錄的：畫面正是暫用轉換器從 recorded 轉出來的才用它。Produced 是「結果 → 原文」，兩條原文轉成同一個結果時只留最後一條，
        ///    每個物件自己記的原文才準。導師筆記、每日新聞是 mod 自己排好的字（ZhHantMod.PrepareNext），記的原文轉不出畫面上的樣子，
        ///    設回原文會被攔截重轉、丟掉排版，靠這個驗證跳過。
        /// 3. 沒有紀錄、produced 查得到：用反查的。沒有紀錄的是只轉換、不記原文的那幾條攔截（ZhHantMod.ConvertFirst），
        ///    以及 ShownText 超過上限被清空時。
        /// 4. 其他：暫用轉換器原樣放過的字（Produced 只記有變的）也要看，正式的轉換器多了整句對照、逐條修正、詞觸發（「信息」），
        ///    可能轉得不一樣（GPT 審查 2026-12-04-1809-full #7）。畫面上的字經暫用轉換器不變才用它；會變的是沒經過攔截的字，交給場景初始化。
        /// 不碰 Unity 型別，離線驗證（mod/verify）可以直接測。
        /// </summary>
        public static string RefreshSource(string shown, string recorded, TextConverter early, Dictionary<string, string> produced, bool wouldRepair)
        {
            if (wouldRepair) return recorded;
            if (recorded != shown) return early.Convert(recorded) == shown ? recorded : null;
            if (produced != null && produced.TryGetValue(shown, out var orig)) return orig;
            return early.Convert(shown) == shown ? shown : null;
        }

        public string Convert(string s)
        {
            var r = ConvertCore(s);
            if (Produced != null && !ReferenceEquals(r, s) && r != s) Produced[r] = s;
            return r;
        }

        string ConvertCore(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            Calls++;
            long t0 = Stopwatch.GetTimestamp();
            try
            {
                var r = ConvertSimplified(s);
                // 寫死英文的規則最後才套：說明框把物品名稱、說明（簡中）和寫死的英文拼成一整段，
                // 先套規則再直接傳回的話，同一段的簡中就沒轉到（Demo 050 的肉類熱量、模組鎖住提示）。
                // 轉換只動簡中，英文原樣留著，規則照樣比對得到，代入句子裡的物品名稱也已經是繁體
                if (ChineseActive && _hardcoded.Count > 0 && ApplyHardcoded(r) is string h) { HardcodedHits++; return h; }
                return r;
            }
            finally { Ticks += Stopwatch.GetTimestamp() - t0; }
        }

        /// <summary>簡中轉繁中（不含寫死英文的規則）。</summary>
        string ConvertSimplified(string s)
        {
            if (_exact.TryGetValue(s, out var r)) { ExactHits++; return r; }
            if ((r = TrySpeaker(s)) != null) { ExactHits++; return r; }
            if (!NeedsConversion(s))
            {
                // 樣板的字面沒有簡體專用字、填入的又是數字時，整句也沒有（例如房東說下週租金那句），仍要套樣板。
                // 樣板對得上的一定含它最長的那段固定字，所以先掃一遍固定字，沒有就不必一條條試（這裡每次設文字都會跑）；
                // 有樣板沒有固定字時照舊全試
                bool literal = HasPlainLiteral(s);
                if (literal || _plainWithoutLiteral)
                    foreach (var t in _plainTemplates)
                        if ((r = t.Apply(s, Convert)) != null) { TemplateHits++; return r; }
                // 整段對不上、但可能是標記或換行把樣板那一句和別的字接在一起的，逐段查：
                // - 單位改成英文時：「耗水率：100毫升/天」這種沒有簡體字的句子可能和別的行拼在一起、或前面有空白。
                //   每段查整句、只差在單位的樣板、字面沒有簡體專用字的樣板（佔位符要是數字）與短詞
                // - 標記或換行，而且含某個樣板的固定字、有數字：下班後活動的效果（撿垃圾的機率降低百分之幾那句，
                //   TransitUI 包上項目符號與 <indent> 縮排），整段沒有簡體字，以前原樣顯示「概率」。每段只套字面沒有簡體專用字的樣板
                //   （佔位符要是數字，所以整段沒有數字就不必切）與短詞，不查整句：這裡多半是玩家打的繁體、別的 mod 的繁中，
                //   「出售中\n明白了。」的「明白了。」剛好是字串表的整句，查了就會換成遊戲那句的譯文。
                //   一般的帶標籤文字（計時器、數字）沒有固定字，不會多做事
                bool units = _unitTemplates.Count > 0 && _tr.Units.HasEnglishUnit(s);
                if (units || ((literal || _plainWithoutLiteral) && (s.IndexOf('<') >= 0 || s.IndexOf('\n') >= 0) && HasDigit(s)))
                {
                    r = ConvertComposite(s, plainOnly: true, exact: units);
                    if (r != s) { TemplateHits++; return r; }
                }
                if ((r = ReplacePlainPhrases(s)) != null) { FallbackHits++; return r; }
                Skipped++;
                return s;
            }
            if (Cache.TryGetValue(s, out r)) { CacheHits++; return r; }
            r = LookupFlexible(s, templates: false);
            if (r != null) ExactHits++;
            else if ((r = TryTemplates(s)) != null || (r = TryInner(s)) != null) TemplateHits++;
            else
            {
                r = ConvertComposite(s);
                FallbackHits++;
            }
            var cache = Cache;
            if (cache.Count >= MaxCache && !cache.ContainsKey(s)) { cache.Clear(); CacheClears++; }
            cache[s] = r;
            return r;
        }

        /// <summary>套用寫死英文的翻譯規則；沒有任何規則生效時傳回 null。</summary>
        public string ApplyHardcoded(string s)
        {
            var r = s;
            foreach (var (trigger, re, repl) in _hardcoded)
                if (r.IndexOf(trigger, StringComparison.Ordinal) >= 0) r = re.Replace(r, repl);
            return ReferenceEquals(r, s) || r == s ? null : r;
        }

        /// <summary>
        /// 換語言（ChineseActive 改了）以後，畫面上的字要不要照新的語言重轉（ZhHantMod.RefreshForLocale）：
        /// 畫面上正是換語言前轉出來的結果、換語言後又會轉得不一樣，才要重設（設回 original，由攔截重轉並記下原文）。
        /// 會因為語言不一樣的只有寫死英文的規則（中文模式才套）。shown 是畫面上的字，original 是讀回的原文
        /// （ShownText 換回的；沒記就是畫面上的字），wasChinese 是換語言前的 ChineseActive。
        /// 遊戲換語言時已經重設的字（畫面上是新語言轉出來的）、mod 自己排好的字（導師筆記、每日新聞，和直接轉出來的不同）都不動。
        /// 中文換成別的語言時，原文有漢字的也不動：那是遊戲之後會重設的中文，重轉只會拿掉規則換的部分，
        /// 變成中英夾雜（模組詳細資料的「權限：Move and resize…」）或改回簡中的錯字（檔尾的係數 0.5、委託卡片的「一」）。
        /// 第二次轉換（假裝舊語言）也算進統計（Calls、HardcodedHits、Ticks），換語言那一段的數字會偏高。
        /// </summary>
        public bool StaleAfterLocaleChange(string shown, string original, bool wasChinese)
        {
            if (string.IsNullOrEmpty(shown) || string.IsNullOrEmpty(original) || wasChinese == ChineseActive) return false;
            if (wasChinese)
                foreach (var ch in original)
                    if (IsHan(ch)) return false;
            if (Convert(original) == shown) return false;
            // 暫時換回舊的語言算一次（只在遊戲的主執行緒上呼叫，算完馬上換回來）
            var now = ChineseActive;
            ChineseActive = wasChinese;
            try { return Convert(original) == shown; }
            finally { ChineseActive = now; }
        }

        /// <summary>
        /// 含有簡體專用字（繁體譯文裡出現過的字都不算）才需要轉；沒有的話，含有詞觸發（OpenCC 的詞組會轉的詞「桶里」、
        /// 術語表標了「觸發」的詞「信息」，見 Build）、而且沒有繁體的字（「這」「們」）時也要轉。
        /// </summary>
        public bool NeedsConversion(string s)
        {
            // 每次設文字都會跑，所以只掃一遍：簡體專用字一出現就要轉；詞觸發與繁體的字記下來，掃完再決定
            bool phrase = false, traditional = false;
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (_trigger[ch]) return true;
                if (_traditional[ch]) { traditional = true; continue; }
                if (phrase || traditional || !_phraseStart[ch] || i + 1 >= s.Length || !_triggerPhrases.TryGetValue(Pair(s, i), out var list)) continue;
                foreach (var k in list)
                    if (k.Length <= s.Length - i && string.CompareOrdinal(s, i, k, 0, k.Length) == 0) { phrase = true; break; }
            }
            return phrase && !traditional;
        }

        bool HasTriggerChar(string s)
        {
            foreach (var ch in s)
                if (_trigger[ch]) return true;
            return false;
        }

        bool HasTraditionalChar(string s)
        {
            foreach (var ch in s)
                if (_traditional[ch]) return true;
            return false;
        }

        /// <summary>s[i]、s[i+1] 兩個字合成的分組鍵（_triggerPhrases 用）。</summary>
        static int Pair(string s, int i) => s[i] << 16 | s[i + 1];

        static void AddByPair(Dictionary<int, List<string>> d, string s)
        {
            int key = Pair(s, 0);
            if (!d.TryGetValue(key, out var list)) d[key] = list = new List<string>();
            list.Add(s);
        }

        /// <summary>anchored：只用前後都有固定文字的樣板（拼接比對時，開頭或結尾就是佔位符的樣板會把別段也吃進去）。</summary>
        string TryTemplates(string s) => TryTemplates(s, anchored: false);

        string TryTemplates(string s, bool anchored)
        {
            foreach (var t in _templates)
            {
                if (anchored && !t.Anchored) continue;
                var r = t.Apply(s, Convert);
                if (r != null) return r;
            }
            return null;
        }

        /// <summary>
        /// 遊戲自己拼接的字串（說明框、新聞、夜間報告…）：依標記與換行切段，每段（去掉前後空白與「-」）
        /// 先查整句對照與樣板，都查不到才逐字轉換（CollectMisses 打開時記到 Misses）。
        /// plainOnly：整段已經判定不用轉（ConvertSimplified 的路徑 3），每段都只做沒有簡體專用字的片段那幾樣，也不試多行整句。
        /// 片段單獨看可能含詞觸發（「信息」），但整段有繁體的字（玩家打的、別的 mod 的繁中）時本來就不看詞觸發，切段後也不能看。
        /// exact：沒有簡體專用字的片段要不要查整句對照（只差在單位的樣板跟著它）。路徑 3 只因為樣板的固定字才逐段處理時不查，見 ConvertSimplified
        /// </summary>
        public string ConvertComposite(string s) => ConvertComposite(s, plainOnly: false, exact: true);

        string ConvertComposite(string s, bool plainOnly, bool exact)
        {
            // 切成「標記／換行」與「文字片段」；說明框的長句會被遊戲按字數斷行，而且每行各包一組 <color>，
            // 所以連續幾個文字片段（跨標記、跨換行）拼起來查整句，查到就依各片段原本的長度分配回去。
            // 拼起來的字串沒有換行，樣板的「佔位符不跨行」（Template.Apply）管不到，所以樣板從最短的拼法試起，見下面
            var tokens = new List<string>();
            var isText = new List<bool>();
            var parts = Markup.Split(s);
            for (int i = 0; i < parts.Length; i++)
            {
                if (i % 2 == 1) { tokens.Add(parts[i]); isText.Add(false); continue; }
                var lines = parts[i].Split('\n');
                for (int j = 0; j < lines.Length; j++)
                {
                    if (j > 0) { tokens.Add("\n"); isText.Add(false); }
                    if (lines[j].Length > 0) { tokens.Add(lines[j]); isText.Add(true); }
                }
            }
            var units = new List<int>();
            for (int i = 0; i < tokens.Count; i++) if (isText[i]) units.Add(i);

            for (int u = 0; u < units.Count; u++)
            {
                // 多行整句從這段開始：第一段沒有簡體專用字的也要試（「投入消耗增加\n-每晚产量增加\n-纯度降低」），
                // 不然它的逐條修正永遠套不上。依第一個字查，成本小；這條路（路徑 4）有快取
                if (!plainOnly)
                {
                    int mv = TryMultiline(tokens, units, u);
                    if (mv >= 0) { u = mv; continue; }
                }
                if (plainOnly || !NeedsConversion(tokens[units[u]]))
                {
                    // 沒有簡體專用字的片段：整句查得到，或含有譯文不同的短詞（例如聲望特性標題的狀態標籤）。
                    // 字面沒有簡體專用字的樣板也查（貸款合約第 3 行「1.3. 利率：年利率100%（周利率1.923%）」，前後幾行有簡體字、
                    // 整段不等於那一句），佔位符要是數字（見 TryPlainTemplates）。
                    // 單位改成英文時另外查只差在單位的樣板（說明框裡的「耗水率：100毫升/天」）
                    var tok = tokens[units[u]];
                    var ex = (exact ? LookupFlexible(tok, templates: false) : null) ?? TryPlainTemplates(tok)
                             ?? (exact ? TryUnits(tok) : null) ?? ReplacePlainPhrases(tok);
                    if (ex != null) tokens[units[u]] = ex;
                    continue;
                }
                int last = CouldStartKey(tokens[units[u]]) ? Math.Min(u + MaxJoin, units.Count) - 1 : u;
                int joinedTo = -1;
                foreach (bool templates in new[] { false, true })
                {
                    // 樣板那一輪：這一段自己就是完整的一句（整句或前後都有固定文字的樣板）時不往下拼，交給下面的 ConvertLine。
                    // 不然一行就是一句的「热量储备：{0}/{1}千卡」會往下拼，佔位符把下一行「肉类（{0}）：{1}千卡」吞進去，下一行改走
                    // 後備轉換、換行照原長錯位（2026-11-21 審查：_keyHeads 讓這種行也能當開頭以後才冒出來）。整句那一輪照舊先試
                    if (templates && (LookupFlexible(tokens[units[u]], templates: false)
                                      ?? LookupFlexible(tokens[units[u]], templates: true, anchored: true)) != null) break;
                    // 整句對照從最長的拼法試起，樣板從最短的試起：佔位符什麼都吃，從長的試起時，結尾相同的下一句會整段被這一句的
                    // 佔位符吞掉。模組的兩個效果「側邊掛載」「頂部掛載」的說明都以「獲得 {0}% 的某種加成」結尾，第一句的 {0} 吃到
                    // 第二個效果說明的前半，第二句沒套到逐條修正，譯文又照原文長度分配，換行與粗體錯位（2026-11-21 實機截圖）
                    for (int step = 0; step < last - u && joinedTo < 0; step++)
                    {
                        int v = templates ? u + 1 + step : last - step;
                        // 拼接不結束在只有空白的片段（例如 RichTextBuilder.AddEmptyLine 的「<size=14px> </size>」）：LookupFlexible 去掉頭尾空白
                        // 也查得到，但照長度分配時，譯文比原文長就把多出來的字分進空白片段（2.3.0 的「點兩下以打開」），短就分走它的空格。
                        // 少接這段查到的是同一句，空白原樣留著
                        if (string.IsNullOrWhiteSpace(tokens[units[v]])) continue;
                        var sb = new StringBuilder();
                        for (int k = u; k <= v; k++) sb.Append(tokens[units[k]]);
                        var r = LookupJoined(sb.ToString(), templates);
                        if (r == null) continue;
                        // 避頭尾的行長上限：分配前（下面會拿掉分不到字的段前面的換行）原文最長那行的字數
                        int limit = OrigLineMax(tokens, units, u, v);
                        int pos = 0;
                        for (int k = u; k <= v; k++)
                        {
                            var orig = tokens[units[k]];
                            int len = k == v ? r.Length - pos : Math.Min(orig.Length, r.Length - pos);
                            var piece = r.Substring(pos, len);
                            pos += len;
                            int br = -1; // 和前一段之間的換行
                            if (k > u)
                                for (int t = units[k] - 1; t > units[k - 1]; t--)
                                    if (tokens[t] == "\n") { br = t; break; }
                            // 遊戲在空格斷行時拿掉那個空格（FindBestSlice），譯文照原長分配後，空格落在換行後的開頭就拿掉
                            // （「采用.45 AFP弹药」斷在空格，第二行變成「 AFP彈藥…」，2026-11-21 審查）。同一行裡的段落邊界不動
                            if (br >= 0 && piece.Length > 0 && piece[0] == ' ' && orig.Length > 0 && !char.IsWhiteSpace(orig[0]))
                                piece = piece.Substring(1);
                            tokens[units[k]] = piece;
                            // 譯文比原文短時，最後幾段分不到字：遊戲斷行時插的換行跟著拿掉，不然畫面上多一行空白
                            // （2.3.0 垃圾桶的說明原文斷成兩行，譯文一行放得下，說明和「點兩下以打開」中間空了一行）
                            if (piece.Length == 0 && br >= 0) tokens[br] = "";
                        }
                        // 照原長分配不管標點，遊戲斷行的地方常常變成行首是「。」「）」（電擊警棍「…HARM（傷害」／「）兩種模式…」），
                        // 分好以後再做一次避頭尾。拼起來查整句時丟掉了換行，這一段裡的換行都是遊戲斷行插的
                        FixLineBreaks(tokens, units, u, v, limit, null);
                        joinedTo = v;
                    }
                    if (joinedTo >= 0) break;
                }
                if (joinedTo >= 0) u = joinedTo;
                else tokens[units[u]] = ConvertLine(tokens[units[u]]);
            }
            return string.Concat(tokens);
        }

        static readonly Regex OuterTags = new Regex(@"^((?:<[^<>/][^<>]*>)+)(.*?)((?:</[^<>]+>)+)$", RegexOptions.Compiled | RegexOptions.Singleline);

        /// <summary>遊戲在整句外面又包了標籤（例如 &lt;color&gt;），剝掉外層再查整句與樣板。</summary>
        string TryInner(string s)
        {
            var m = OuterTags.Match(s);
            if (!m.Success || m.Groups[2].Length == 0) return null;
            var inner = m.Groups[2].Value;
            var r = LookupFlexible(inner, templates: false) ?? TryTemplates(inner);
            return r == null ? null : m.Groups[1].Value + r + m.Groups[3].Value;
        }

        const int MaxJoin = 40;
        const int PrefixLen = 6;

        /// <summary>這段文字（去掉前導空白、項目符號、括號後）的開頭，是否可能是某句整句對照的開頭；不是就不必嘗試拼接。</summary>
        bool CouldStartKey(string t)
        {
            int a = 0;
            while (a < t.Length && (char.IsWhiteSpace(t[a]) || "-•·*[(（【「".IndexOf(t[a]) >= 0)) a++;
            if (a >= t.Length) return false;
            var p = t.Substring(a, Math.Min(PrefixLen, t.Length - a));
            if (_keyPrefixes.Contains(p) || _keyPrefixes.Contains(t.Substring(0, Math.Min(PrefixLen, t.Length)))) return true;
            // 樣板第一個佔位符前不到 PrefixLen 個字：後面接的是代入的數字，看前面那幾個字（_keyHeads）
            for (int n = 1; n < PrefixLen && n < t.Length - a; n++)
                if (_keyHeads.Contains(t.Substring(a, n))) return true;
            return false;
        }

        /// <summary>
        /// 拼接比對：整句或前後都有固定文字的樣板，查不到再忽略原文的空格查一次。遊戲在空格斷行時拿掉那個空格（RichTextBuilder.Build
        /// 的 FindBestSlice），拼起來的「…汲取20kJ」對不上「…汲取{0} kJ」（超科技電池的充能速度，2026-11-21 離線驗證發現）。
        /// 只看本身有空格的整句與字面有空格的樣板（_exactNoSpace、_spacedTemplates）
        /// </summary>
        string LookupJoined(string s, bool templates)
        {
            var r = LookupFlexible(s, templates, anchored: true);
            if (r != null) return r;
            if (templates)
                return _spacedTemplates.Count == 0 ? null : LookupFlexible(s, x =>
                {
                    foreach (var t in _spacedTemplates)
                        if (t.ApplyLoose(x, Convert) is string v) return v;
                    return null;
                });
            // 頭尾有空白的不在這裡查：Replace 會連縮排一起拿掉，查到的譯文也沒有縮排；LookupFlexible 去掉頭尾空白那一層再查、把縮排接回去
            return _exactNoSpace.Count == 0 ? null : LookupFlexible(s, x =>
                x.Length > 0 && !char.IsWhiteSpace(x[0]) && !char.IsWhiteSpace(x[x.Length - 1])
                && _exactNoSpace.TryGetValue(x.Replace(" ", ""), out var v) ? v : null);
        }

        // 由淺到深：只去空白 → 再去項目符號 → 再去「*」（原文本身可能就是「*動作描述*」）
        static readonly string[] TrimLevels = { "", "-•·", "-•·*" };
        // 成對的括號與引號（偶數位是左邊）；聲望特性的說明會被遊戲包上英文雙引號
        const string Brackets = "[]()（）【】「」\"\"“”";

        string ConvertLine(string line)
        {
            if (line.Length == 0 || !NeedsConversion(line)) return line;
            // 先查所有整句對照的變體，再查樣板：寬鬆的樣板（開頭或結尾就是佔位符）可能先吃到這行，把沒對上的部分丟給逐字轉換
            var r = LookupFlexible(line, templates: false) ?? LookupFlexible(line, templates: true) ?? TryJoined(line) ?? TryList(line);
            if (r != null) return r;
            r = Fallback(line);
            if (CollectMisses) Misses[line] = r;
            return r;
        }

        // 遊戲把兩段字串表的文字接成一行時用的分隔符號（兩個半形空格）
        const string JoinSep = "  ";

        /// <summary>
        /// 遊戲把兩段字串表的文字用兩個半形空格接成同一行：魚的提示「年龄：3天（50克）  肉类：54千卡」是年齡
        /// （husbandry_tooltip_age）＋「  」＋肉量（mech_feed_dispenser_meat），AquacultureHelper.CreateFishTooltip 接好才交給提示框。
        /// 整行對不上整句與樣板，走後備轉換會套不到逐條修正，單位改成英文時也換不到。所以照分隔符號切開、每段各自查整句與
        /// 前後都有固定文字的樣板（單位改成英文時再查只差在單位的樣板），每段都查得到才採用；有一段查不到就傳回 null、照舊走後備轉換，
        /// 玩家打的字裡剛好有兩個空格也不會被拆開亂套。空白的段落（分隔符號在頭尾、或連著三個以上空格）原樣留著。
        /// </summary>
        string TryJoined(string line)
        {
            if (line.IndexOf(JoinSep, StringComparison.Ordinal) < 0) return null;
            var parts = line.Split(new[] { JoinSep }, StringSplitOptions.None);
            int found = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Trim().Length == 0) continue;
                var r = LookupFlexible(parts[i], templates: false) ?? LookupFlexible(parts[i], templates: true, anchored: true) ?? TryUnits(parts[i]);
                if (r == null) return null;
                parts[i] = r;
                found++;
            }
            return found >= 2 ? string.Join(JoinSep, parts) : null;
        }

        // 遊戲把字串表的短句接成清單時用的分隔符號，與清單前面英文說明的結尾
        const string ListSep = ", ";
        const string ListHeadSep = ": ";
        // 模組權限說明在字串表的 key（UI 表；ModCapability.DisplayName 用的那幾條）
        const string CapKeyPrefix = "ui_mods_cap_";

        /// <summary>
        /// 遊戲用「, 」把字串表的短句接成清單：模組權限的說明（ModLoader 的沒載入原因、模組詳細資料的權限、模組清單的警告，
        /// 都是 string.Join(", ", ModCapability.DisplayName)）。清單代入樣板的佔位符、或接在字串表沒有簡中的英文句子後面
        /// （101-Rev3 起 Version Builds 的「…which uses capabilities it does not declare: 」，hardcoded.tsv 換前半）時，
        /// 整段查不到整句、走後備轉換，後備轉換只有 OpenCC＋術語表，逐條修正套不上（「…任意位置的文件」「通過映射訪問…」，2026-12-12 修）。
        /// 所以照分隔符號切開、每項各查權限說明（_caps：字串表 UI/ui_mods_cap_* 的原文），每項都查得到才採用；
        /// 有一項查不到就傳回 null、照舊走後備轉換（同 TryJoined：玩家打的字裡剛好有「, 」也不會被拆開亂套）。
        /// 以前每項查整張字串表，玩家打的「Field notes from last night: 受到压制」「受到压制, 受到压制」會被換成談判畫面專用的「已消音」
        /// （GPT 審查 2026-12-12-0124-release #2）；要逐項套譯文的只有權限說明（ModCapability.DisplayName），所以只查它。
        /// 錄音機「說話者: 台詞」的拆法（TrySpeaker，比這裡早）認得說話者時，台詞照舊整句查表，那是另一條路，不在這裡管。
        /// 清單前面可以接一段「英文: 」（有英文字母、沒有漢字的那段原樣留著，之後由寫死英文的規則換）；
        /// 沒有這段時至少要兩項（一項就是整句，前面已經查過了）。官方以後補了那幾句的簡中，樣板先對上，
        /// 清單代入佔位符後一樣走到這裡（沒有開頭那段）。只在後備轉換前跑（ConvertLine），
        /// 沒有「, 」也沒有「: 」的行兩次 IndexOf 就排除；結果和整段一起進快取。
        /// </summary>
        string TryList(string line)
        {
            int sep = line.IndexOf(ListSep, StringComparison.Ordinal);
            int colon = line.IndexOf(ListHeadSep, StringComparison.Ordinal);
            if (sep < 0 && colon < 0) return null;
            int head = 0;
            if (colon >= 0)
            {
                // 「英文: 」是第一個漢字之前最後一個「: 」以前的部分：英文說明本身也可能有「, 」與冒號
                // （「the game now runs another build of it, which uses …: 」）
                int han = 0;
                while (han < line.Length && !IsHan(line[han])) han++;
                int last = colon < han ? line.Substring(0, han).LastIndexOf(ListHeadSep, StringComparison.Ordinal) : -1;
                // 英文那段不限長度：以前每項查整張字串表，用比錄音機說話者長（MaxSpeaker）擋掉「Gun: 」這種短標籤（Claude 只讀審查 2026-12-12），
                // 長的標籤照樣擋不到。現在每項只查權限說明，標籤後面要剛好是一整句權限說明才會換，換上的就是那句的譯文、不會換錯意思，
                // 所以長度限制拿掉（GPT 審查 2026-12-12-0124-release #2）
                if (last >= 0 && IsEnglishHead(line, last + ListHeadSep.Length)) head = last + ListHeadSep.Length;
            }
            if (head == 0 && sep < 0) return null;
            var items = line.Substring(head).Split(new[] { ListSep }, StringSplitOptions.None);
            if (head == 0 && items.Length < 2) return null;
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i].Trim().Length == 0) return null;
                var r = LookupFlexible(items[i], s => _caps.TryGetValue(s, out var v) ? v : null);
                if (r == null) return null;
                items[i] = r;
            }
            return line.Substring(0, head) + string.Join(ListSep, items);
        }

        /// <summary>
        /// 清單前面的一段（s 的前 n 個字）是不是「英文: 」：有英文字母、沒有漢字、本身不用轉。
        /// 前面是中文的（玩家打的「我想要: 某句」）不算，整行照舊查不到、走後備轉換
        /// </summary>
        bool IsEnglishHead(string s, int n)
        {
            bool letter = false;
            for (int i = 0; i < n; i++)
            {
                char ch = s[i];
                if (IsHan(ch)) return false;
                if (ch < 128 && char.IsLetter(ch)) letter = true;
            }
            return letter && !NeedsConversion(s.Substring(0, n));
        }

        const string SpeakerSep = ": ";
        const int MaxSpeaker = 20;

        /// <summary>
        /// 錄音機的對話紀錄是「說話者: 台詞」一行。整行查不到整句對照，會走後備轉換而套不到逐條修正（例如短的回應句）；
        /// 名字若沒有簡體專用字（例如某些顧客類別），整行還可能被當成不用轉。所以說話者是字串表裡的整句（或寫死英文的
        /// 「Player」）時，名字查整句、台詞當成獨立的一句轉換。字串表的原文沒有「短字串: 」開頭的，不會誤拆。
        /// </summary>
        string TrySpeaker(string s)
        {
            if (s.IndexOf('\n') >= 0)
            {
                // 多筆紀錄放在同一個文字物件時逐行轉換：一行裡的標籤（<b>）會讓拼接字串的流程把台詞切斷，查不到整句
                var lines = s.Split('\n');
                bool any = false;
                foreach (var l in lines)
                    if (ParseSpeaker(l, out _, out _, out _)) { any = true; break; }
                if (!any) return null;
                for (int j = 0; j < lines.Length; j++) lines[j] = Convert(lines[j]);
                return string.Join("\n", lines);
            }
            if (!ParseSpeaker(s, out var a, out var i, out var n)) return null;
            return s.Substring(0, a) + n + SpeakerSep + Convert(s.Substring(i + SpeakerSep.Length));
        }

        /// <summary>單行是否為「 名字: 」開頭、而且名字認得；a 為名字起點，i 為分隔符位置，n 為名字的譯文。</summary>
        bool ParseSpeaker(string s, out int a, out int i, out string n)
        {
            n = null;
            // 實機的格式是「 名字: 台詞」，開頭有一個空格
            a = 0;
            while (a < s.Length && char.IsWhiteSpace(s[a])) a++;
            i = s.IndexOf(SpeakerSep, a, StringComparison.Ordinal);
            if (i <= a || i - a > MaxSpeaker) return false;
            var name = s.Substring(a, i - a);
            if (_exact.TryGetValue(name, out n)) return true;
            if (_unchanged.Contains(name)) { n = name; return true; }
            return ChineseActive && (n = ApplyHardcoded(name)) != null;
        }

        /// <summary>
        /// 整行、去掉前後空白、再去掉「-」「*」等符號，各自查一次；每一層也試著剝一對括號
        /// （例如新聞結尾、說明框裡用方括號包住的標籤）。空白差異用「去空白」的對照表比對，
        /// 因為原文本身也可能以空白開頭結尾。查到就把原本的前後綴接回去。
        /// </summary>
        string LookupFlexible(string line, bool templates, bool anchored = false) =>
            LookupFlexible(line, templates
                ? x => TryTemplates(x, anchored)
                : s => _exact.TryGetValue(s, out var v) ? v : _exactTrim.TryGetValue(s, out v) ? v : null);

        /// <summary>單位改成英文時，只差在單位的樣板（_unitTemplates，佔位符要是數字）；同樣去掉前後空白、符號、括號再查。沒有就傳回 null。</summary>
        string TryUnits(string line)
        {
            if (_unitTemplates.Count == 0 || !_tr.Units.HasEnglishUnit(line)) return null;
            return LookupFlexible(line, x =>
            {
                foreach (var t in _unitTemplates)
                    if (t.Apply(x, Convert) is string r) return r;
                return null;
            });
        }

        /// <summary>
        /// 組合文字裡沒有簡體專用字的一段，查字面沒有簡體專用字的樣板（_plainTemplates）；同樣去掉前後空白、符號、括號再查。
        /// 佔位符一律要是數字：這裡多半是玩家打的繁體、別的 mod 的繁中，佔位符什麼都吃的話，粗體的「槽位很多」也會對上「槽位{0}」。
        /// 整段比對（ConvertSimplified 的路徑 3）照舊不限數字：漏斗的「撬棍已在列表中。」代的是物品名稱。
        /// 先看有沒有樣板的固定字，沒有就不必一條條試。沒有就傳回 null
        /// </summary>
        string TryPlainTemplates(string line)
        {
            if (_plainTemplates.Count == 0 || (!_plainWithoutLiteral && !HasPlainLiteral(line))) return null;
            return LookupFlexible(line, x =>
            {
                foreach (var t in _plainTemplates)
                    if (t.Apply(x, Convert, numbersOnly: true) is string r) return r;
                return null;
            });
        }

        /// <summary>
        /// s 含有某個字面沒有簡體專用字的樣板最長的那段固定字（_plainLiterals）。不用轉的帶標籤文字每次設文字都會跑，
        /// 所以只掃一遍：遇到某段固定字的第一個字才比對（不是每段固定字各掃一次）
        /// </summary>
        bool HasPlainLiteral(string s)
        {
            if (_plainLiterals.Length == 0) return false;
            for (int i = 0; i < s.Length; i++)
            {
                if (!_plainLiteralStart[s[i]]) continue;
                foreach (var p in _plainLiterals)
                    if (p[0] == s[i] && p.Length <= s.Length - i && string.CompareOrdinal(s, i, p, 0, p.Length) == 0) return true;
            }
            return false;
        }

        /// <summary>s 有沒有 ASCII 數字：字面沒有簡體專用字的樣板逐段套時佔位符要是數字（Template.IsNumber 至少要一個 0～9）。</summary>
        static bool HasDigit(string s)
        {
            foreach (var ch in s)
                if (ch >= '0' && ch <= '9') return true;
            return false;
        }

        /// <summary>
        /// 多行整句：原文（去掉前後空白與換行）、每一行在裡面的起點（最後多一個＝長度）、譯文（去掉前後空白）的每一行，
        /// 以及原文與譯文前後的空白（導師筆記的原文開頭有空格，譯文換成縮排標籤、沒有空格）
        /// </summary>
        sealed class MultiLine
        {
            public string Flat;
            public int[] LineStart;
            public string[] Dst;
            public string SrcLead, SrcTrail, DstLead, DstTrail;
        }

        /// <summary>
        /// 字串表裡本身有換行的整句（機器說明書「[模组影响]：\n效率影响功耗\n…」、DNA 編輯器的說明）放進物品提示框時，
        /// 遊戲依換行拆成好幾行、每行各包標籤，太長的行再按字數斷（GameItemElement.GetTooltipBasic、RichTextBuilder）。
        /// 一般的拼接只接文字片段、丟掉換行，對不上 key 裡的換行，以前走後備轉換，逐條修正與譯文的縮排都套不上。
        /// 原文的換行和遊戲斷行插的換行在字串裡分不出來，所以從第 u 段起逐段和去掉換行的 key 比對，對上了再用 key 的行界線
        /// 判斷每段是原文第幾行，譯文第 i 行照原長分給原文第 i 行的那幾段（同一般的拼接）。
        /// 逐段比對、對不上就停，不受 MaxJoin 限制（DNA 編輯器的說明在提示框裡會斷成二十幾段）。
        /// 成功時改好 tokens、傳回最後一段的位置；對不上傳回 -1，tokens 不動
        /// </summary>
        int TryMultiline(List<string> tokens, List<int> units, int u)
        {
            if (_multiline.Count == 0) return -1;
            var head = tokens[units[u]];
            int a = 0;
            while (a < head.Length && char.IsWhiteSpace(head[a])) a++;
            if (a >= head.Length || !_multiline.TryGetValue(head[a], out var list)) return -1;
            var starts = new List<int>();
            foreach (var m in list)
            {
                int v = MatchMultiline(m, tokens, units, u, a, starts);
                if (v >= 0 && SplitMultiline(m, tokens, units, u, v, a, starts)) { MultilineHits++; return v; }
            }
            return -1;
        }

        /// <summary>從第 u 段（跳過開頭 a 個空白）起逐段比對 m.Flat；對上時傳回最後一段的位置，starts 是各段在 Flat 裡的起點。</summary>
        static int MatchMultiline(MultiLine m, List<string> tokens, List<int> units, int u, int a, List<int> starts)
        {
            starts.Clear();
            int pos = 0;
            for (int k = u; k < units.Count; k++)
            {
                var t = tokens[units[k]];
                int from = k == u ? a : 0;
                // 遊戲在空格斷行時拿掉那個空格（RichTextBuilder.Build），原文在這裡的空格畫面上沒有，跳過
                if (k > u && pos < m.Flat.Length && m.Flat[pos] == ' ' && t.Length > 0 && t[0] != ' ') pos++;
                starts.Add(pos);
                int len = t.Length - from, rest = m.Flat.Length - pos;
                if (len >= rest)
                {
                    // 最後一段：剩下的原文要對上，後面多的只能是空白
                    if (string.CompareOrdinal(t, from, m.Flat, pos, rest) != 0) return -1;
                    for (int i = from + rest; i < t.Length; i++)
                        if (!char.IsWhiteSpace(t[i])) return -1;
                    return k;
                }
                if (string.CompareOrdinal(t, from, m.Flat, pos, len) != 0) return -1;
                pos += len;
            }
            return -1;
        }

        /// <summary>
        /// 對上的第 u～v 段照原文的行分配譯文：每段屬於起點所在的那一行，同一行的幾段依原長分配譯文的那一行，多出來的給最後一段；
        /// 分不到字的段落，遊戲斷行插的換行跟著拿掉（同一般的拼接）。原文的換行不動。第一段前面的空白（提示框在說明前面加的空格）、
        /// 最後一段後面的空白原樣留著，其中原文本身的頭尾空白換成譯文的。有一段跨過原文的換行（不是遊戲組的，例如別人把整句去掉換行設成一行）、
        /// 或譯文有字的那一行一段都沒有時，不採用、傳回 false
        /// </summary>
        bool SplitMultiline(MultiLine m, List<string> tokens, List<int> units, int u, int v, int a, List<int> starts)
        {
            int n = v - u + 1;
            // 各段的原文在 Flat 裡的終點：下一段跳過了遊戲拿掉的空格時只到那個空格前面，最後一段到結尾（後面的空白不算）
            var ends = new int[n];
            for (int j = 0; j < n; j++)
                ends[j] = Math.Min(j + 1 < n ? starts[j + 1] : m.Flat.Length, starts[j] + tokens[units[u + j]].Length - (j == 0 ? a : 0));
            var pieces = new string[n];
            var dropBreak = new bool[n];
            var srcLine = new int[n]; // 每段是原文第幾行：避頭尾只動同一行原文裡遊戲斷行的地方，原文的換行是作者分的行
            int k = 0;
            for (int line = 0; line < m.Dst.Length; line++)
            {
                int lineEnd = m.LineStart[line + 1], first = k;
                for (; k < n && starts[k] < lineEnd; k++)
                {
                    if (ends[k] > lineEnd) return false;
                    srcLine[k] = line;
                }
                var dst = m.Dst[line];
                if (first == k)
                {
                    if (dst.Trim().Length > 0) return false;
                    continue;
                }
                int p = 0;
                for (int j = first; j < k; j++)
                {
                    int len = j == k - 1 ? dst.Length - p : NoTagCut(dst, p, Math.Min(ends[j] - starts[j], dst.Length - p));
                    pieces[j] = dst.Substring(p, len);
                    p += len;
                    if (len == 0 && j > first) dropBreak[j] = true;
                }
            }
            if (k < n) return false;
            // 避頭尾的行長上限：分配前（下面會拿掉分不到字的段前面的換行）原文最長那行的字數
            int limit = OrigLineMax(tokens, units, u, v);
            for (int j = 0; j < n; j++)
            {
                var t = tokens[units[u + j]];
                var r = pieces[j];
                if (j == 0)
                {
                    // 第一段前面的空白：提示框加的空格原樣留著，原文本身開頭的空白換成譯文開頭的
                    var lead = t.Substring(0, a);
                    if (lead.EndsWith(m.SrcLead, StringComparison.Ordinal)) lead = lead.Substring(0, lead.Length - m.SrcLead.Length) + m.DstLead;
                    r = lead + r;
                }
                if (j == n - 1)
                {
                    // 最後一段在原文結尾之後的空白，同上
                    int b = t.Length;
                    while (b > 0 && char.IsWhiteSpace(t[b - 1])) b--;
                    var trail = t.Substring(b);
                    if (trail.StartsWith(m.SrcTrail, StringComparison.Ordinal)) trail = m.DstTrail + trail.Substring(m.SrcTrail.Length);
                    r += trail;
                }
                tokens[units[u + j]] = r;
                if (dropBreak[j])
                    for (int x = units[u + j] - 1; x > units[u + j - 1]; x--)
                        if (tokens[x] == "\n") { tokens[x] = ""; break; }
            }
            // 原文太長的行被遊戲斷開的地方，照原長分配後一樣可能行首是標點（DNA 編輯器說明「…到目標成熟」／「。開啟基因掃描器…」）
            FixLineBreaks(tokens, units, u, v, limit, srcLine);
            return true;
        }

        // ===== 避頭尾（2026-12-13） =====
        // 遊戲的 RichTextBuilder 照寬度在字裡插換行、不避開標點（簡中原版也一樣），mod 再照原文每一行的長度把譯文分回去，
        // 譯文的標點位置和原文不同，斷行的地方常常變成行首是「。」「）」（實機：電擊警棍「…HARM（傷害」／「）兩種模式…」、
        // 一次性鑰匙卡「…權限的鎖」／「。」）。分好以後在遊戲斷行的地方調整換行的位置，見 FixLineBreaks

        /// <summary>行首不能放的收尾標點（全形）：一律算。</summary>
        const string NoStartFull = "）］｝」』】〕〉》、。，．：；！？…‥％";
        /// <summary>
        /// 行首不能放的收尾標點（半形）：前一個字是中文時才算，英文與數字（「0.25」「HARM)」）不動。
        /// 例外是 %：前面是數字時也算（見 NoLineStart）
        /// </summary>
        const string NoStartHalf = ")]},.:;!?%";
        /// <summary>行尾不能放的開頭括號（全形與半形）。</summary>
        const string NoEnd = "（［｛「『【〔〈《([{";
        /// <summary>
        /// 讓前一行讓字下去最多多試幾個（超出行長上限要往後推時，從超出的字數起再多試這麼多）、吊回上一行的標點最多幾個。
        /// 連續標點（「。」」）兩三個就夠；再多是排版本身的問題，不硬改
        /// </summary>
        const int MaxShift = 3;
        /// <summary>
        /// 成對出現、只管樣式的標籤：換行前後只有這些標籤、而且兩邊開著的一樣時，字搬過換行不會換色或換粗細。
        /// 遊戲的 RichTextBuilder 每行各包一組 color、b、i、u、s，同一段文字被斷開的兩行標籤一樣
        /// </summary>
        static readonly HashSet<string> StyleTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "color", "b", "i", "u", "s", "size", "font", "mark", "alpha", "cspace", "mspace", "voffset", "sup", "sub",
            "smallcaps", "lowercase", "uppercase", "allcaps", "link", "style", "indent", "line-height", "margin", "align",
        };

        /// <summary>
        /// 第 u～v 段剛照原文的行長分好譯文：在遊戲斷行的地方做避頭尾（行首不是收尾標點、行尾不是開頭括號）。只動換行的位置，不改字、不增刪字。
        /// - 優先讓前一行最後的字移到下一行開頭（跟標點一起；連續標點、讓完前一行又以開頭括號結尾的，多讓幾個）：前一行只會變短，
        ///   不會超過遊戲斷行的寬度；吊標點的話前一行會比遊戲排的寬。
        /// - 下一行因此變長、超過原文最長那行的字數時，在它後面那個斷行的地方再讓字下去（一樣要合避頭尾），一行一行往後推；
        ///   推不下去（後面是原文的換行、換了顏色、已經是最後一行）就接受，那一行比原文最長的行多一兩個字（TMP 不自動換行；物品提示框的寬度上限連標籤一起數，多一兩個字放得下）。
        /// - 讓不了（前一行會讓空、要讓的字是空白或標籤、讓了 MaxShift 個還是不合格）才把行首連續的標點吊回上一行；
        ///   下一行因此空了、那一行到下一個換行之間只剩樣式標籤時，連遊戲插的換行一起拿掉（不然多一行空行；有 sprite 等標記時留著）。吊不了就照原樣。
        /// - 只動中間只有樣式標籤與一個換行、而且兩邊開著的標籤一樣的地方（同一段文字被遊戲斷開），字不會搬過顏色或粗體的邊界；
        ///   srcLine 不是 null 時（多行說明）只動同一行原文裡的換行：原文本來的換行是作者分的行，不動。
        /// - 讓的字不拆開英數字：讓完前一行以英數字結尾、下一行也以英數字開頭時，整串英數字一起讓下去（「目前模式HARM」／「：」
        ///   只讓「M」會變成「HAR」／「M：」）；小數、千分位、數字和 % 也算同一串（「0.25」不拆成「0.」／「25」），
        ///   前面不是英數字的正負號與乘號和後面的數字（「+5」「-0.5」「×6」）、數字中間的時間、比例、範圍、運算符號（「12:30」「75/15」「1-8」）
        ///   也是（見 SplitsRun）；整串超過 MaxShift 個就改吊標點。
        /// - 半形的收尾標點只有前一個字是中文時才算行首標點，英數字後面的（「HARM」／「)」）不動；只有 % 前面是數字時也算：
        ///   遊戲自己會斷在數字和 % 中間（精密工具「…成功率提高20」／「%。…」），整串數字一起讓下去（「…成功率提高」／「20%。…」），
        ///   超過 MaxShift 個就把「%。」吊回上一行（見 NoLineStart）。
        /// limit 是呼叫端在分配前算的行長上限（OrigLineMax）：分配時分不到字的段，前面的換行會被拿掉，之後再算的話那段原本整行的字數
        /// 會加進上一行，上限變大、該往後推的沒推（審查時 UI/book_ingot_s2_body 寬度 40 修後第二行 27 字）。
        /// 大部分的拼接沒有要處理的標點，先粗看一遍就回去
        /// </summary>
        void FixLineBreaks(List<string> tokens, List<int> units, int u, int v, int limit, int[] srcLine)
        {
            if (!LineBreakRules || v <= u) return;
            bool any = false;
            for (int k = u; k <= v && !any; k++)
            {
                var t = tokens[units[k]];
                if (t.Length == 0) continue;
                any = k > u && (NoStartFull.IndexOf(t[0]) >= 0 || NoStartHalf.IndexOf(t[0]) >= 0) || k < v && NoEnd.IndexOf(t[t.Length - 1]) >= 0;
            }
            if (!any) return;

            // 每段在畫面上的第幾行（前面有幾個換行），與第 u～v 段那裡開著哪些樣式標籤
            var lineOf = new int[units.Count];
            var style = new string[v - u + 1];
            var stack = new List<string>();
            int line = 0, ui = 0;
            for (int t = 0; t < tokens.Count && ui < units.Count; t++)
            {
                if (t == units[ui])
                {
                    lineOf[ui] = line;
                    if (ui >= u && ui <= v) style[ui - u] = string.Concat(stack);
                    ui++;
                    continue;
                }
                var x = tokens[t];
                if (x == "\n") { line++; continue; }
                var name = TagName(x);
                if (name == null || !StyleTags.Contains(name)) continue;
                if (x[1] != '/') { stack.Add(x); continue; }
                for (int i = stack.Count - 1; i >= 0; i--)
                    if (string.Equals(TagName(stack[i]), name, StringComparison.OrdinalIgnoreCase)) { stack.RemoveAt(i); break; }
            }

            // 每一行現在的字數（同一行在這幾段以外的字也算）
            int first = lineOf[u], last = lineOf[v];
            var lineLen = new int[last - first + 1];
            int i0 = u, i1 = v;
            while (i0 > 0 && lineOf[i0 - 1] == first) i0--;
            while (i1 + 1 < units.Count && lineOf[i1 + 1] == last) i1++;
            for (int i = i0; i <= i1; i++)
                lineLen[lineOf[i] - first] += VisibleLength(tokens[units[i]]);

            int prev = -1;
            for (int k = u; k <= v; k++)
            {
                var b = tokens[units[k]];
                if (b.Length == 0) continue;
                if (prev < 0) { prev = k; continue; }
                int ka = prev;
                prev = k;
                int br = BreakBetween(tokens, units[ka], units[k]);
                if (br < 0 || style[ka - u] != style[k - u] || (srcLine != null && srcLine[ka - u] != srcLine[k - u])) continue;
                var a = tokens[units[ka]];
                int la = lineOf[ka] - first, lb = lineOf[k] - first;
                int excess = Math.Max(0, lineLen[la] - limit);
                bool bad = BadBreak(a, b);
                if (!bad && excess == 0) continue;
                // 前一行超出上限（前一個斷行讓字下來的）時多讓幾個字下去；讓不了就只管避頭尾
                int d = FindShift(a, b, excess);
                if (d < 0 && excess > 0) d = FindShift(a, b, 0);
                if (d > 0)
                {
                    var moved = a.Substring(a.Length - d);
                    tokens[units[ka]] = a.Substring(0, a.Length - d);
                    tokens[units[k]] = moved + b;
                    int m = VisibleLength(moved);
                    lineLen[la] -= m;
                    lineLen[lb] += m;
                    if (bad) LineBreakShifts++;
                    continue;
                }
                if (!bad) continue;
                if (!TryHang(a, b, out int h))
                {
                    LineBreakUnfixed++;
                    continue;
                }
                tokens[units[ka]] = a + b.Substring(0, h);
                tokens[units[k]] = b.Substring(h);
                lineLen[la] += h;
                lineLen[lb] -= h;
                LineBreakHangs++;
                if (h == b.Length)
                {
                    // 下一行只有標點、吊上去以後空了：那一行沒有別的東西的話，遊戲插的換行一起拿掉。下一個斷行接在前一行後面。
                    // 只看文字不夠：那一行還有 <sprite> 這類看得到的標記時拿掉換行，它會併到上一行（審查發現）
                    if (OnlyStyleUntilBreak(tokens, br)) tokens[br] = "";
                    prev = ka;
                }
            }
        }

        /// <summary>a 接在 b 前面、中間是換行時，b 的行首是收尾標點，或 a 的行尾是開頭括號。</summary>
        static bool BadBreak(string a, string b) =>
            a.Length > 0 && (NoEnd.IndexOf(a[a.Length - 1]) >= 0 || b.Length > 0 && NoLineStart(b[0], a[a.Length - 1]));

        /// <summary>
        /// ch 不能放在行首：全形的收尾標點、前一個字 prev 是中文的半形收尾標點，或前一個字是數字的半形 %。
        /// % 前面是數字也算，是因為遊戲自己會斷在數字和 % 中間（實機：精密工具的說明原文第一行「…成功率提高20」剛好排滿，
        /// 下一行是「%。…」），不算的話 mod 照遊戲的斷法不動；算了就整串數字一起讓下去（SplitsRun），
        /// 數字太長讓不下去就把「%。」吊回上一行
        /// </summary>
        static bool NoLineStart(char ch, char prev) =>
            NoStartFull.IndexOf(ch) >= 0 || NoStartHalf.IndexOf(ch) >= 0 && IsCjk(prev) || ch == '%' && IsAsciiDigit(prev);

        /// <summary>半形標點的前一個字算不算中文：漢字、全形標點與符號（「」）。」「：」）、刪節號。</summary>
        static bool IsCjk(char ch) => IsHan(ch) || ch >= 0x3000 && ch <= 0x303F || ch >= 0xFF00 && ch <= 0xFFEF || ch == '…' || ch == '‥';

        /// <summary>
        /// 從 a 的結尾讓 d 個字到 b 的開頭，讓完兩邊都合格（BadBreak 不成立）的最小 d（從 min 起，最多多試 MaxShift 個）；
        /// min 是 0 而且本來就合格時傳回 0。a 要留下看得到的字，讓的字不能是空白或標籤，也不拆開代理字元對與一串英數字
        /// （切點兩邊是同一串的不算，要整串一起讓；小數、百分比、正負號與乘號接數字、時間與比例也算一串，見 SplitsRun）。找不到傳回 -1
        /// </summary>
        static int FindShift(string a, string b, int min)
        {
            for (int d = 0; d <= min + MaxShift && d < a.Length; d++)
            {
                if (d > 0)
                {
                    // b 開頭是標記（譯文裡的縮排 <space=1em> 等）：讓下去的字會排在標記前面，縮排跑到字後面，不讓
                    if (b.Length > 0 && b[0] == '<') return -1;
                    char c = a[a.Length - d];
                    if (char.IsWhiteSpace(c) || c == '<' || c == '>') return -1;
                    if (char.IsLowSurrogate(c)) continue;
                    if (SplitsRun(a, b, a.Length - d)) continue;
                }
                if (d < min) continue;
                var rest = a.Substring(0, a.Length - d);
                if (!HasVisibleText(rest)) return -1;
                if (!BadBreak(rest, a.Substring(a.Length - d) + b)) return d;
            }
            return -1;
        }

        static bool IsAsciiAlnum(char c) => c >= '0' && c <= '9' || c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z';
        static bool IsAsciiDigit(char c) => c >= '0' && c <= '9';

        /// <summary>正負號（含減號 U+2212）與乘號（U+00D7）：緊接在數字前面、前面那個字不是英數字時，和後面的數字算同一串（SplitsRun）。</summary>
        const string SignChars = "+-\u2212\u00D7";
        /// <summary>兩個數字中間算同一串的符號：時間、比例、範圍、運算（「12:30」「75/15」「1-8」「2×3」；SplitsRun）。</summary>
        const string JoinBetweenDigits = ":/+-\u2212\u00D7";

        /// <summary>
        /// a 接著 b（中間是換行）看成一串字時，在第 p 個字前面斷開會不會拆開同一串：兩邊都是英數字（「HAR」／「M」）；
        /// 數字中間的小數點、千分位逗號（「0.」／「25」、「0」／「.25」、「1,」／「250」）；數字和後面的 %（「25」／「%」：半形的 % 前面是數字時
        /// 也不能放行首（NoLineStart），切在這裡讓完也不合格；這裡先擋掉，數字和 % 一起讓、不單獨試）。全形的 ％ 本來就不能放行首，不用另外管。
        /// 遊戲自己斷在數字和 % 中間時（「提高20」／「%。」），切點往前找到數字前面（「提高」／「20%。」）才不算拆開。
        /// 以前只看兩邊都是英數字，讓兩個字時切點落在小數點後面，「係數0.25」／「）」變成「係數0.」／「25）」（GPT 審查 2026-12-13-1404-release #3）。
        /// 正負號與乘號（SignChars）緊接在數字前面、前面那個字不是英數字（開頭也算）時，切在符號和數字之間也算拆開（「效果为+」／「5」、
        /// 「数量×」／「6」）；切在符號前面（「效果为」／「+5」）可以。前面是英數字的（「HP-5」「A+3」）是連字號或算式，只看英數字。
        /// 兩個數字中間的 JoinBetweenDigits（「12:30」「75/15」「1-8」）切在符號前後都算拆開，同小數點（只讀審查 2026-12-13，
        /// 改版前就會拆開：「效果为-」／「0.5」、「时间12:」／「30」）
        /// </summary>
        static bool SplitsRun(string a, string b, int p)
        {
            char l = CharAt(a, b, p - 1), r = CharAt(a, b, p);
            if (IsAsciiAlnum(l) && IsAsciiAlnum(r)) return true;
            if (IsAsciiDigit(l) && r == '%') return true;
            if (IsAsciiDigit(l) && (r == '.' || r == ',') && IsAsciiDigit(CharAt(a, b, p + 1))) return true;
            if ((l == '.' || l == ',') && IsAsciiDigit(r) && IsAsciiDigit(CharAt(a, b, p - 2))) return true;
            if (SignChars.IndexOf(l) >= 0 && IsAsciiDigit(r) && !IsAsciiAlnum(CharAt(a, b, p - 2))) return true;
            if (IsAsciiDigit(l) && JoinBetweenDigits.IndexOf(r) >= 0 && IsAsciiDigit(CharAt(a, b, p + 1))) return true;
            return JoinBetweenDigits.IndexOf(l) >= 0 && IsAsciiDigit(r) && IsAsciiDigit(CharAt(a, b, p - 2));
        }

        /// <summary>a 接著 b 看成一串字時的第 i 個字；超出範圍傳回 '\0'。</summary>
        static char CharAt(string a, string b, int i) =>
            i < 0 ? '\0' : i < a.Length ? a[i] : i - a.Length < b.Length ? b[i - a.Length] : '\0';

        /// <summary>
        /// 第 u～v 段所在的那幾行（同一行在這幾段以外的字也算），現在（分配前）最長那行的字數：避頭尾的行長上限。
        /// 要在分配前算：分配時分不到字的段，前面的換行會被拿掉
        /// </summary>
        static int OrigLineMax(List<string> tokens, List<int> units, int u, int v)
        {
            int t0 = units[u], t1 = units[v];
            while (t0 > 0 && tokens[t0 - 1] != "\n") t0--;
            while (t1 + 1 < tokens.Count && tokens[t1 + 1] != "\n") t1++;
            int max = 0, cur = 0;
            for (int t = t0; t <= t1; t++)
            {
                if (tokens[t] == "\n")
                {
                    max = Math.Max(max, cur);
                    cur = 0;
                    continue;
                }
                cur += VisibleLength(tokens[t]);
            }
            return Math.Max(max, cur);
        }

        /// <summary>換行 br 之後到下一個換行（或結尾）之間只有樣式標籤或空字串：那一行畫面上什麼都沒有，拿掉 br 不會把東西併到上一行。</summary>
        static bool OnlyStyleUntilBreak(List<string> tokens, int br)
        {
            for (int t = br + 1; t < tokens.Count && tokens[t] != "\n"; t++)
            {
                var x = tokens[t];
                if (x.Length == 0) continue;
                var name = TagName(x);
                if (name == null || !StyleTags.Contains(name)) return false;
            }
            return true;
        }

        /// <summary>b 開頭連續的收尾標點吊回 a 的結尾要幾個字（1～MaxShift，吊完 b 的開頭不能是空白）；吊不了傳回 false。</summary>
        static bool TryHang(string a, string b, out int n)
        {
            n = 0;
            while (n < b.Length && NoLineStart(b[n], n == 0 ? a[a.Length - 1] : b[n - 1])) n++;
            if (n == 0 || n > MaxShift) return false;
            return n == b.Length || !char.IsWhiteSpace(b[n]);
        }

        /// <summary>兩段文字中間是一個換行、其他只有樣式標籤（或已經拿掉的空字串）時，傳回那個換行的位置；不是傳回 -1。</summary>
        static int BreakBetween(List<string> tokens, int ta, int tb)
        {
            int br = -1;
            for (int t = ta + 1; t < tb; t++)
            {
                var x = tokens[t];
                if (x.Length == 0) continue;
                if (x == "\n")
                {
                    if (br >= 0) return -1;
                    br = t;
                    continue;
                }
                var name = TagName(x);
                if (name == null || !StyleTags.Contains(name)) return -1;
            }
            return br;
        }

        /// <summary>標籤（「&lt;color=#fff&gt;」「&lt;/b&gt;」）的名稱；不是標籤傳回 null。</summary>
        static string TagName(string x)
        {
            if (x.Length < 3 || x[0] != '<' || x[x.Length - 1] != '>') return null;
            int s = x[1] == '/' ? 2 : 1, e = s;
            while (e < x.Length - 1 && x[e] != '=' && x[e] != ' ') e++;
            return e > s ? x.Substring(s, e - s) : null;
        }

        /// <summary>畫面上的字數：標籤不算、控制字元不算（同遊戲 RichTextBuilder 的 GetLength）。</summary>
        static int VisibleLength(string s)
        {
            int n = 0;
            bool tag = false;
            foreach (var c in s)
            {
                if (c == '<') { tag = true; continue; }
                if (c == '>') { tag = false; continue; }
                if (!tag && !char.IsControl(c)) n++;
            }
            return n;
        }

        /// <summary>標籤以外有不是空白的字。</summary>
        static bool HasVisibleText(string s)
        {
            bool tag = false;
            foreach (var c in s)
            {
                if (c == '<') { tag = true; continue; }
                if (c == '>') { tag = false; continue; }
                if (!tag && !char.IsWhiteSpace(c)) return true;
            }
            return false;
        }

        /// <summary>從 s 的 p 起切 len 個字，切點落在標籤（譯文的縮排 &lt;space=1em&gt;）中間時移到標籤後面，傳回調整後的長度。</summary>
        static int NoTagCut(string s, int p, int len)
        {
            int q = p + len;
            if (q <= p || q >= s.Length) return len;
            int lt = s.LastIndexOf('<', q - 1, q - p);
            if (lt < 0) return len;
            int gt = s.IndexOf('>', lt);
            return gt < 0 || gt < q ? len : gt + 1 - p;
        }

        string LookupFlexible(string line, Func<string, string> find)
        {
            var r = find(line);
            if (r != null) return r;
            foreach (var set in TrimLevels)
            {
                int a = 0, b = line.Length;
                while (a < b && (char.IsWhiteSpace(line[a]) || set.IndexOf(line[a]) >= 0)) a++;
                while (b > a && (char.IsWhiteSpace(line[b - 1]) || set.IndexOf(line[b - 1]) >= 0)) b--;
                if (b <= a) continue;
                if (a > 0 || b < line.Length)
                {
                    r = find(line.Substring(a, b - a));
                    if (r != null) return line.Substring(0, a) + r + line.Substring(b);
                }
                int k = Brackets.IndexOf(line[a]);
                if (b - a > 2 && k >= 0 && k % 2 == 0 && line[b - 1] == Brackets[k + 1])
                {
                    int ia = a + 1, ib = b - 1;
                    while (ia < ib && char.IsWhiteSpace(line[ia])) ia++;
                    while (ib > ia && char.IsWhiteSpace(line[ib - 1])) ib--;
                    r = find(line.Substring(ia, ib - ia));
                    if (r != null) return line.Substring(0, ia) + r + line.Substring(ib);
                }
            }
            return null;
        }

        /// <summary>
        /// 沒有簡體專用字的文字裡，換掉「沒有簡體專用字、譯文卻不同」的短詞（例如狀態標籤、某些職稱）；一個都沒有時傳回 null。
        /// 這些詞在繁中譯文裡不會出現（出現了就是還沒轉），所以已轉好的文字不受影響（離線驗證的「譯文不會被重複轉換」把關）。
        /// 但這裡的文字多半是玩家打的繁體、別的 mod 的繁中，短詞會跨兩個詞對到（「顯示例子」的「示例」→「顯範例子」、
        /// 「上游客戶」的「游客」→「上遊客戶」），所以要符合詞的邊界才換（2026-11-14）：詞的頭尾是漢字時，那一側的鄰字不能是漢字，
        /// 見 OnWordBoundary。長的不符合就試短的，都不符合就往下一個字。
        /// 例外是 3 個字以上的物品名稱與顧客名稱（_freePlainPhrases）任何位置都換：交易所預覽的繁中句子代入遊戲的簡中物品名稱
        /// （「多放的速食拉面會被清掉」），名稱夾在漢字中間。代價是 2 個字的名稱（「撬棍」「彩票」）在那種句子裡照原樣；
        /// 交易所預覽之後會在名稱碰到漢字的那一側加零寬空格（U+200B），算邊界，就照轉
        /// </summary>
        string ReplacePlainPhrases(string s)
        {
            if (_plainPhrases.Count == 0) return null;
            StringBuilder sb = null;
            int gap = 0, i = 0;
            while (i < s.Length)
            {
                var hit = default(KeyValuePair<string, string>);
                if (_plainPhrases.TryGetValue(s[i], out var list))
                    foreach (var kv in list) // 已經依長度排好，長的在前
                        if (kv.Key.Length <= s.Length - i && string.CompareOrdinal(s, i, kv.Key, 0, kv.Key.Length) == 0
                            && (_freePlainPhrases.Contains(kv.Key) || OnWordBoundary(s, i, kv.Key.Length)))
                        {
                            hit = kv;
                            break;
                        }
                if (hit.Key == null) { i++; continue; }
                if (sb == null) sb = new StringBuilder(s.Length);
                sb.Append(s, gap, i - gap).Append(hit.Value);
                i += hit.Key.Length;
                gap = i;
            }
            return sb?.Append(s, gap, s.Length - gap).ToString();
        }

        /// <summary>
        /// s 從 i 開始、長 n 個字的詞是否符合詞的邊界：詞的第一個字是漢字時，前一個字不能是漢字（或在開頭）；
        /// 最後一個字是漢字時，後一個字不能是漢字（或在結尾）。詞本身用括號、空白開頭結尾的（「[未激活]」「 激活 」）那一側不用看。
        /// 中文不用空白分詞，這只是近似：前後都是漢字就當成可能跨詞、寧可不換。
        /// </summary>
        static bool OnWordBoundary(string s, int i, int n)
        {
            int end = i + n;
            if (IsHan(s[i]) && i > 0 && IsHan(s[i - 1])) return false;
            if (IsHan(s[end - 1]) && end < s.Length && IsHan(s[end])) return false;
            return true;
        }

        /// <summary>
        /// 詞邊界用的漢字判斷：中日韓統一表意文字（含擴充 A 與相容表意文字）與「〇」。代理字元（擴充 B 以後的漢字，
        /// 也可能是表情符號）保守地當成漢字，寧可不換。空白、標點、數字、英文、標籤的 &lt;&gt;、換行、零寬空格都不是。
        /// </summary>
        static bool IsHan(char ch) =>
            ch >= 0x3400 && ch <= 0x4DBF || ch >= 0x4E00 && ch <= 0x9FFF || ch >= 0xF900 && ch <= 0xFAFF
            || ch == 0x3007 || ch >= 0xD800 && ch <= 0xDFFF;

        /// <summary>
        /// 後備轉換：標記原樣保留；其餘用短詞分詞，詞以外的部分用 OpenCC 轉換再套術語表。
        /// 這裡可能是玩家打的字：不論單位的開關都不套「kJ→千焦」（Translator.ConvertFallback），也不換任何單位；
        /// 短詞表照三個開關都開時的內容建，只差在單位的條目不在裡面。
        /// </summary>
        public string Fallback(string s)
        {
            var parts = Markup.Split(s);
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < parts.Length; i++)
            {
                if (i % 2 == 1) { sb.Append(parts[i]); continue; }
                ConvertPlain(parts[i], sb);
            }
            return sb.ToString();
        }

        void ConvertPlain(string s, StringBuilder sb)
        {
            int gap = 0, i = 0;
            while (i < s.Length)
            {
                var hit = LongestMatch(_phrases, s, i);
                if (hit.Key == null) { i++; continue; }
                sb.Append(_tr.ConvertFallback(s.Substring(gap, i - gap)));
                sb.Append(hit.Value);
                i += hit.Key.Length;
                gap = i;
            }
            sb.Append(_tr.ConvertFallback(s.Substring(gap)));
        }

        static KeyValuePair<string, string> LongestMatch(Dictionary<char, List<KeyValuePair<string, string>>> dict, string s, int i)
        {
            if (dict.TryGetValue(s[i], out var list))
                foreach (var kv in list)
                    if (kv.Key.Length <= s.Length - i && string.CompareOrdinal(s, i, kv.Key, 0, kv.Key.Length) == 0)
                        return kv;
            return default;
        }

        /// <summary>沒有這個 key 才加（遊戲的 Mono 是 .NET Framework 4.x，Dictionary 沒有 TryAdd）。</summary>
        static bool TryAdd(Dictionary<string, string> d, string key, string value)
        {
            if (d.ContainsKey(key)) return false;
            d[key] = value;
            return true;
        }

        static void AddByFirstChar(Dictionary<char, List<KeyValuePair<string, string>>> d, string s, string v)
        {
            if (!d.TryGetValue(s[0], out var list)) d[s[0]] = list = new List<KeyValuePair<string, string>>();
            list.Add(new KeyValuePair<string, string>(s, v));
        }

        /// <summary>讀回之前記下的後備轉換（misses.tsv 的內容，可為 null）。讀寫檔案由呼叫端做（遊戲裡透過 ModHelper 的 ModData）。</summary>
        public void LoadMisses(string text)
        {
            foreach (var line in OpenCC.Lines(text))
            {
                int tab = line.IndexOf('\t');
                if (tab > 0) Misses[line.Substring(0, tab).Replace("⏎", "\n")] = line.Substring(tab + 1).Replace("⏎", "\n");
            }
        }

        /// <summary>misses.tsv 的內容（一行一段：原文⇥轉換結果，換行寫成 ⏎）。</summary>
        public string MissesText()
        {
            var sb = new StringBuilder();
            foreach (var kv in Misses)
                sb.Append(kv.Key.Replace("\n", "⏎")).Append('\t').Append(kv.Value.Replace("\n", "⏎")).Append('\n');
            return sb.ToString();
        }

        public string Stats()
        {
            double ms = Ticks * 1000.0 / Stopwatch.Frequency;
            return $"呼叫 {Calls}（整句 {ExactHits}、樣板 {TemplateHits}、後備 {FallbackHits}、快取 {CacheHits}、寫死英文 {HardcodedHits}、免轉 {Skipped}），累計 {ms:F1} ms" +
                   $"；快取 {CacheCount} 筆、清空 {CacheClears} 次";
        }

        /// <summary>含佔位符的整句：原文的字面部分要完全相符，佔位符的內容（名字、數字）再轉換後填進譯文。</summary>
        sealed class Template
        {
            readonly Regex _re;
            readonly Regex _loose; // 字面的空格可有可無（字面沒有空格時是 null），見 ApplyLoose
            readonly string _prefix, _suffix;
            readonly string[] _names;   // 原文中各佔位符的文字，例如 "{0}"
            readonly bool[] _block;     // 各佔位符是否自己佔一整塊行（內容可以跨行），見 TryCreate
            readonly string _target;
            public readonly string Source;  // 原文（整句對照的 key）
            public readonly string Literal; // 原文去掉佔位符後的字面部分
            public int LiteralLength => Literal.Length;
            /// <summary>原文標記與佔位符之間最長的一段文字（ConvertSimplified 篩要不要逐段處理用）。</summary>
            public readonly string LongestText;
            public string Target => _target;
            /// <summary>佔位符的內容要是數字才套（只因為單位改成英文才收進來的樣板，見 Build）。</summary>
            public bool NumbersOnly;
            /// <summary>譯文去掉佔位符後和原文字面相同：套用只會轉換佔位符的內容。</summary>
            public bool KeepsLiteral
            {
                get
                {
                    var r = _target;
                    foreach (var n in _names) r = r.Replace(n, "");
                    return r == Literal;
                }
            }
            public bool Anchored => _prefix.Length > 0 && _suffix.Length > 0;

            /// <summary>自己佔一整塊行、內容可以跨行的佔位符（見 IsBlock）。</summary>
            public IEnumerable<string> BlockNames()
            {
                for (int i = 0; i < _names.Length; i++)
                    if (_block[i]) yield return _names[i];
            }

            Template(Regex re, Regex loose, string prefix, string suffix, string[] names, bool[] block, string target, string source, string literal)
            {
                _re = re; _loose = loose; _prefix = prefix; _suffix = suffix; _names = names; _block = block; _target = target;
                Source = source; Literal = literal;
                var parts = Markup.Split(source);
                LongestText = "";
                for (int i = 0; i < parts.Length; i += 2)
                    if (parts[i].Length > LongestText.Length) LongestText = parts[i];
            }

            public static bool TryCreate(string src, string dst, out Template t)
            {
                t = null;
                var parts = Markup.Split(src);
                var names = new List<string>();
                var block = new List<bool>();
                var pattern = new StringBuilder("^");
                var loose = new StringBuilder("^");
                var literal = new StringBuilder();
                for (int i = 0; i < parts.Length; i++)
                {
                    if (i % 2 == 0 || parts[i][0] != '{')
                    {
                        pattern.Append(Regex.Escape(parts[i]));
                        // Regex.Escape 把空格寫成「\ 」，後面加「?」就是可有可無
                        loose.Append(Regex.Escape(parts[i]).Replace("\\ ", "\\ ?"));
                        literal.Append(parts[i]);
                        continue;
                    }
                    int seen = names.IndexOf(parts[i]);
                    if (seen >= 0)
                    {
                        // 同一佔位符出現兩次（超科技電池的充能速度「每周期{0}…汲取{0} kJ」，2026-11-21 以前整句略過、走後備轉換）：
                        // 第二次要和第一次代入的相同（反向參照）。寫成 (?:\n)：後面接數字時不會被讀成別的組號，
                        // 又是 Unity 的 Mono 和 .NET 都支援的寫法（\k<數字> 只在離線的 .NET 驗過，2026-11-21 審查）
                        var back = $"(?:\\{seen + 1})";
                        pattern.Append(back);
                        loose.Append(back);
                        continue;
                    }
                    names.Add(parts[i]);
                    block.Add(IsBlock(parts, i));
                    pattern.Append("(.*?)");
                    loose.Append("(.*?)");
                }
                if (names.Count == 0) return false;
                pattern.Append('$');
                loose.Append('$');
                string prefix = parts[0], suffix = parts[parts.Length - 1];
                const RegexOptions opt = RegexOptions.Singleline | RegexOptions.CultureInvariant;
                t = new Template(new Regex(pattern.ToString(), opt),
                                 literal.ToString().IndexOf(' ') >= 0 ? new Regex(loose.ToString(), opt) : null,
                                 prefix, suffix, names.ToArray(), block.ToArray(), dst, src, literal.ToString());
                return true;
            }

            /// <summary>
            /// 佔位符（parts[i]）在原文裡自己佔一整塊行：前面的固定字以換行結尾、而且換行前有字（「…權限：\n」），
            /// 後面的固定字以換行開頭、或佔位符就在原文結尾。遊戲在這種位置代入多行的清單：模組的權限（ModCapability.FormatList、
            /// ModEnablePromptUI.FormatCapabilities，每項一行）、掃描結果（ModScanResult.FormatFindings）。其他佔位符照舊不跨行，
            /// 免得把別段拼接的文字吃進來（見 Fill）。換行也認字面的「\n」：ui_mods_enable_refused_capability 的簡中原文
            /// 寫成反斜線 n（TMP 顯示時才換行），代入的清單本身是真的換行。101-Rev5 字串表裡這種佔位符只有模組畫面的 4 條，
            /// 前面都有一段模組畫面專用的說明，不會把一般的多行文字吃進來（2026-12-12）
            /// </summary>
            static bool IsBlock(string[] parts, int i)
            {
                string before = parts[i - 1], after = parts[i + 1];
                bool brBefore = before.EndsWith("\n", StringComparison.Ordinal) || before.EndsWith("\\n", StringComparison.Ordinal);
                if (!brBefore || before.Replace("\\n", "").Trim().Length == 0) return false;
                return after.StartsWith("\n", StringComparison.Ordinal) || after.StartsWith("\\n", StringComparison.Ordinal)
                       || (after.Length == 0 && i + 1 == parts.Length - 1);
            }

            static readonly Regex RichTag = new Regex(@"<[^<>]*>", RegexOptions.Compiled);
            // 遊戲代入的數字（整數、小數、千分位、正負號）；耗水、水量都是遊戲直接代入的 Int32
            static readonly Regex Number = new Regex(@"^[+\-]?[0-9]+(?:[.,][0-9]+)*$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

            /// <summary>佔位符的內容去掉 rich text 標籤後是不是數字（遊戲可能用 &lt;color&gt; 包住數字）。</summary>
            static bool IsNumber(string s) => Number.IsMatch(s.IndexOf('<') < 0 ? s : RichTag.Replace(s, ""));

            /// <summary>numbersOnly：這次佔位符要是數字才套（組合文字裡的片段，見 TryPlainTemplates），NumbersOnly 的樣板不論如何都要。</summary>
            public string Apply(string s, Func<string, string> convert, bool numbersOnly = false)
            {
                if (!s.StartsWith(_prefix, StringComparison.Ordinal) || !s.EndsWith(_suffix, StringComparison.Ordinal)) return null;
                return Fill(_re.Match(s), convert, numbersOnly);
            }

            /// <summary>字面的空格可有可無（拼接比對用，見 TextConverter.LookupJoined）；字面沒有空格的樣板傳回 null。</summary>
            public string ApplyLoose(string s, Func<string, string> convert)
            {
                if (_loose == null || s.Length == 0) return null;
                // 和 Apply 的開頭、結尾檢查一樣先擋掉大部分（拼接時每種拼法都會試）：固定文字的頭尾不是空格時，那個字一定要對上
                if (_prefix.Length > 0 && _prefix[0] != ' ' && s[0] != _prefix[0]) return null;
                if (_suffix.Length > 0 && _suffix[_suffix.Length - 1] != ' ' && s[s.Length - 1] != _suffix[_suffix.Length - 1]) return null;
                return Fill(_loose.Match(s), convert, false);
            }

            string Fill(Match m, Func<string, string> convert, bool numbersOnly)
            {
                if (!m.Success) return null;
                // 佔位符是名字、數字等，不會跨行；跨行代表把別段拼接的文字也吃進來了。
                // 例外是自己佔一整塊行的佔位符（多行的清單，見 IsBlock）
                bool numbers = NumbersOnly || numbersOnly;
                for (int i = 1; i < m.Groups.Count; i++)
                    if ((m.Groups[i].Value.IndexOf('\n') >= 0 && !_block[i - 1]) || (numbers && !IsNumber(m.Groups[i].Value))) return null;
                var r = _target;
                for (int i = 0; i < _names.Length; i++)
                    r = r.Replace(_names[i], convert(m.Groups[i + 1].Value));
                return r;
            }
        }
    }
}
