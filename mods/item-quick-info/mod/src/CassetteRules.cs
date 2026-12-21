using System;
using System.Collections.Generic;
using System.Globalization;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 音樂卡帶的狀態：好到壞的順序（Pristine 完好 &gt; Damaged 受損 &gt; Corrupted 損壞），「一樣或更好」照這個順序比（數字小的比較好）。
    /// 遊戲的 identifier 尾碼：完好沒有、受損 l、損壞 d（MiscItemDirectory 的 cassette1～14、cassette1l、cassette1d…）。
    /// 數字也是 Strings.CassetteConditions 的位置。
    /// </summary>
    enum CassetteCondition { Pristine, Damaged, Corrupted }

    /// <summary>
    /// 「顯示音樂卡帶的「已有」」的三選一（設定 ShowCassetteHaveOne）：Off＝不顯示；SameOrBetter（預設）＝店裡有另一卷同一首、
    /// 狀態一樣或更好就寫「已有」（只有受損的時候，看到完好的算沒有：值得升級）；SameCondition＝要同一首、同一個狀態才算（三種狀態都要收集的玩家用）。
    /// 存名稱，不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum CassetteHaveMode { Off, SameOrBetter, SameCondition }

    /// <summary>
    /// 店裡自己的卡帶每一首、每種狀態各幾卷（全店快照的清單加上卡帶播放器的兩格；StoreScan.HasCassette 第一次問到才數，跟著快照一起丟）。
    /// 不碰 Unity：Unity 那一半（哪些卡帶、是不是自己的）在 CassetteReader.Collect，離線測試直接 Add。
    /// </summary>
    sealed class CassetteCounts
    {
        // 第 t 首、狀態 c 在 t × ConditionCount + c（0 號不用）。用一維陣列：二維陣列的存取是執行期產生的方法（Get、Address），
        // tools/modscan 的參考檢查找不到它們、算成不符（第 ② 段第一次寫成 int[,] 時擋下來的）
        readonly int[] _n = new int[(CassetteRules.TrackCount + 1) * CassetteRules.ConditionCount];

        /// <summary>加一卷（認不得的曲目、狀態不收：照理 TryParse 過的才會進來）。</summary>
        internal void Add(int track, CassetteCondition condition)
        {
            if (track < 1 || track > CassetteRules.TrackCount || (int)condition < 0 || (int)condition >= CassetteRules.ConditionCount) return;
            _n[track * CassetteRules.ConditionCount + (int)condition]++;
        }

        /// <summary>這一首、這個狀態有幾卷（範圍外是 0）。</summary>
        internal int Count(int track, CassetteCondition condition) =>
            track < 1 || track > CassetteRules.TrackCount || (int)condition < 0 || (int)condition >= CassetteRules.ConditionCount ? 0 : _n[track * CassetteRules.ConditionCount + (int)condition];

        /// <summary>一共幾卷（除錯 log 用）。</summary>
        internal int Total
        {
            get
            {
                int sum = 0;
                foreach (int n in _n) sum += n;
                return sum;
            }
        }
    }

    /// <summary>
    /// 音樂卡帶（1.8.0 第 ② 段）。不碰 Unity、不碰遊戲的型別（離線測試也編這個檔）：
    /// identifier 認曲目與狀態、曲名的遊戲字串 key、「已有」怎麼算、資訊框的三行。從遊戲讀的那一半（曲名照語言取、全店的卡帶）在 CassetteReader。
    /// </summary>
    static class CassetteRules
    {
        /// <summary>遊戲的曲目數（兩張專輯各 7 首，MiscItemDirectory 91～132 行）與狀態數。</summary>
        internal const int TrackCount = 14, ConditionCount = 3;

        /// <summary>
        /// 曲名的遊戲字串 key（Item 表；第 i 首在 i−1）：第一張專輯（A.L.I.S.O.N，1～7）遊戲用 GetLocalizedItem，
        /// 第二張（Harvey Bee，8～14）遊戲用 GetLocalizedOrDefault、拿不到時寫 TrackEnglish 的英文（照抄 MiscItemDirectory 91～132 行）。
        /// </summary>
        internal static readonly string[] TrackKeys =
        {
            "item_cassette_track_perseverance", "item_cassette_track_datasphere", "item_cassette_track_high_stakes", "item_cassette_track_stardust",
            "item_cassette_track_afterglow", "item_cassette_track_spaceflight", "item_cassette_track_dark_matter",
            "item_cassette_track_a_bao_a_qu", "item_cassette_track_the_wailing", "item_cassette_track_long_star_river", "item_cassette_track_deluge",
            "item_cassette_track_spellsinger", "item_cassette_track_golden_lotus", "item_cassette_track_junkyard_jockey",
        };

        /// <summary>
        /// 曲名的英文（遊戲的英文字串表；第二張專輯是遊戲 GetLocalizedOrDefault 的預設字）。拿不到遊戲的字時用它（CassetteReader.TrackName），
        /// 設定說明的例子拿不到時也是（Tips.CassetteTracks 用第 1 首）。
        /// </summary>
        internal static readonly string[] TrackEnglish =
        {
            "Perseverance", "Datasphere", "High Stakes", "Stardust", "Afterglow", "Spaceflight", "Dark Matter",
            "A Bao A Qu", "The Wailing", "Long Star River", "Deluge", "Spellsinger Radio Edition", "Golden Lotus", "Junkyard Jockey",
        };

        /// <summary>第幾首開始是第二張專輯（遊戲對它用 GetLocalizedOrDefault）。</summary>
        internal const int SecondAlbumFirst = 8;

        /// <summary>第幾首的遊戲字串 key（1～14；範圍外回 null）。</summary>
        internal static string TrackKey(int track) => track >= 1 && track <= TrackCount ? TrackKeys[track - 1] : null;

        /// <summary>第幾首的英文（1～14；範圍外回 null）。</summary>
        internal static string TrackFallback(int track) => track >= 1 && track <= TrackCount ? TrackEnglish[track - 1] : null;

        /// <summary>
        /// identifier → (首, 狀態)：遊戲的 42 種（cassette1～14，受損加 l、損壞加 d）。第一次用到時建好，之後查表、不配置
        /// （常駐那條路與全店快照每個卡帶都問）。
        /// </summary>
        static Dictionary<string, (int Track, CassetteCondition Condition)> _ids;

        /// <summary>
        /// 這個 identifier 是遊戲的哪一首、哪個狀態（曲目照 identifier 認，不讀 CASSETTE_CONTENT 的字串 tag：identifier 是欄位、不用讀 tag，
        /// 遊戲自己找「沒有的卡帶」也是比 identifier：101-Rev3 起是 CassetteHelper.GetOwnedCassetteIds，Rev13 是 StartingPerkContent.CreateUnownedDegradedCassette）。
        /// 認不得的（別的 mod 加的卡帶、遊戲以後加的曲目）回 false：不猜，卡帶的行都不畫（主線定的）。
        /// </summary>
        internal static bool TryParse(string identifier, out int track, out CassetteCondition condition)
        {
            track = 0;
            condition = CassetteCondition.Pristine;
            if (identifier == null) return false;
            if (_ids == null)
            {
                var ids = new Dictionary<string, (int, CassetteCondition)>(TrackCount * ConditionCount);
                for (int t = 1; t <= TrackCount; t++)
                {
                    string id = "cassette" + t.ToString(CultureInfo.InvariantCulture);
                    ids[id] = (t, CassetteCondition.Pristine);
                    ids[id + "l"] = (t, CassetteCondition.Damaged);
                    ids[id + "d"] = (t, CassetteCondition.Corrupted);
                }
                _ids = ids;
            }
            if (!_ids.TryGetValue(identifier, out var v)) return false;
            track = v.Track;
            condition = v.Condition;
            return true;
        }

        /// <summary>
        /// 「已有」要不要問店裡：只問不是自己的卡帶（客人擺在桌上賣的），自己的一律不寫（已經是自己的，寫「已有」沒有意義），三選一是不顯示時也不問。
        /// 傾倒場拾荒撿到的撿起來就是自己的，不管。
        /// </summary>
        internal static bool AsksHaveOne(bool owned, CassetteHaveMode mode) => !owned && mode != CassetteHaveMode.Off;

        /// <summary>
        /// 店裡有沒有同一首算「已有」：counts 是全店自己的卡帶（含播放器的兩格，垃圾桶裡今晚會清掉的不算）。
        /// 問的是客人賣的卡帶（AsksHaveOne），它不在 counts 裡，不用扣掉自己（拿掉了）。
        /// SameOrBetter：同一首、狀態一樣或更好（數字一樣或更小）的有幾卷；SameCondition：同一首、同一個狀態的有幾卷。Off 一律 false。
        /// </summary>
        internal static bool StoreHas(CassetteCounts counts, int track, CassetteCondition condition, CassetteHaveMode mode)
        {
            if (counts == null || mode == CassetteHaveMode.Off) return false;
            if (mode == CassetteHaveMode.SameCondition) return counts.Count(track, condition) > 0;
            for (int c = 0; c <= (int)condition; c++)
                if (counts.Count(track, (CassetteCondition)c) > 0) return true;
            return false;
        }

        /// <summary>
        /// 今晚垃圾桶會不會被清（1.12.0，TODO「已有」沒看清潔服務的 bug；照晶片助手 1.1.0）：遊戲夜裡只從 PlayerStore.HandleJanitorial 清垃圾桶，
        /// 清潔服務沒解鎖時直接回去、沒勾時只加髒亂度，兩個都成立（StoreService.IsActive）才 ClearTrash。janitorActive＝清潔服務的 IsActive；
        /// null＝讀不到（找不到清潔服務、遊戲拿掉了用到的成員）。只有 true 才扣垃圾桶裡的，其他一律不扣（Claude 定的：讀不到時照晶片助手，
        /// 玩家看得到垃圾桶裡有什麼，少扣比扣錯讓人以為沒有、買到重複的好）。
        /// </summary>
        internal static bool ClearsTrashTonight(bool? janitorActive) => janitorActive == true;

        /// <summary>
        /// 垃圾桶裡今晚會被清掉、數卡帶時不算的物品（2026-12-06 審查後加；CassetteReader.Collect 用）：遊戲每晚的 PlayerStore.ClearTrash
        /// 把垃圾桶（EmporiumEntry.trashcan）底下全部的物品銷毀，只留夾層（smuggler_bay_mod，IsKeptInTrash）本身與裡面的東西。
        /// 101-Rev4 起（Rev3 沒查過）駭客空白門卡與裝著它的容器也留（PlayerStore.IsNeverCleared），但容器裡的其他東西照樣一件一件清掉；
        /// 卡帶不是這兩種，所以數卡帶不用跟（Rev13 沒有駭客門卡）。
        /// 不算的話，自己唯一的那卷丟進垃圾桶、當天客人賣同一首時寫「已有」，玩家沒買，晚上垃圾桶清掉就沒有了（照現在，買下剛好補上）。
        /// underTrash＝垃圾桶底下全部的物品（遊戲 ClearTrash 用的同一個 GraphUtils.FindAllChildrenType）、isKept＝夾層、childrenOf＝夾層底下全部的物品。
        /// 夾層底下的照 Rev16 的 IsKeptInTrash（往上找任何一層是夾層就留；Rev13 只看最近的一層物品，箱子放夾層裡、卡帶放箱子裡的才不一樣）。
        /// 「裡面有夾層的也留」那條不照抄：只拿來數卡帶，卡帶裡面不會有東西。沒有要清掉的回 null。T 是遊戲的物品，這裡不碰（離線測試給假的）。
        /// </summary>
        internal static HashSet<T> Trashed<T>(List<T> underTrash, Func<T, bool> isKept, Func<T, List<T>> childrenOf) where T : class
        {
            if (underTrash == null || underTrash.Count == 0) return null;
            var trashed = new HashSet<T>();
            foreach (var x in underTrash)
                if (x != null) trashed.Add(x);
            foreach (var x in underTrash)
            {
                if (x == null || !isKept(x)) continue;
                trashed.Remove(x);
                var kept = childrenOf(x);
                if (kept != null)
                    foreach (var k in kept) if (k != null) trashed.Remove(k);
            }
            return trashed.Count == 0 ? null : trashed;
        }

        /// <summary>
        /// 卡帶的資訊框，由上往下：「已有」（灰字，有的時候才寫，只有客人賣的卡帶）、
        /// 狀態（白字，Strings.CassetteConditions：遊戲的字去掉括號，放不下的俄文完好是短字，不換行）、曲名（白字；比卡帶寬時照「長文字換行」換行，
        /// 和 DNA 資料碟的特性一樣，Line.Wrapping）。曲名貼最下面（取代「曲名、狀態、已有」：資訊框從左下角往上長，並排的卡帶曲名在同一個高度；
        /// 換行的長曲名佔最下面幾行，狀態、已有往上疊）。
        /// 曲名與狀態跟著「顯示音樂卡帶的曲名」（Display.CassetteTracks），「已有」跟著「顯示音樂卡帶的「已有」」（haveOne 由呼叫端照三選一與 AsksHaveOne 算好；
        /// Off、自己的卡帶傳 false），兩個各自獨立。trackName 是 null 或空的時候不寫曲名那行（照理不會：拿不到遊戲的字時有英文）。都沒有時回 null。
        /// </summary>
        internal static List<Line> Lines(Strings s, Display d, string trackName, CassetteCondition condition, bool haveOne)
        {
            if (!d.CassetteTracks && !haveOne) return null;
            var lines = new List<Line>(3);
            if (haveOne) lines.Add(new Line(s.HaveOne, LineColor.Grey));
            if (d.CassetteTracks)
            {
                string word = ConditionText(s, condition);
                if (!string.IsNullOrEmpty(word)) lines.Add(new Line(word));
                if (!string.IsNullOrEmpty(trackName)) lines.Add(Line.Wrapping(trackName, LineColor.White));
            }
            return lines;
        }

        /// <summary>狀態的字（Strings.CassetteConditions；範圍外回 null）。</summary>
        internal static string ConditionText(Strings s, CassetteCondition condition) =>
            s?.CassetteConditions != null && (int)condition >= 0 && (int)condition < s.CassetteConditions.Length ? s.CassetteConditions[(int)condition] : null;
    }
}
