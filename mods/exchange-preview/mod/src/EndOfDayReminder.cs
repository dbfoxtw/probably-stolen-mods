using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProbablyStolenExchangePreview
{
    /// <summary>
    /// 結束一天的畫面（EndOfDayUIManager）：清潔服務有勾、垃圾桶裡還有交易所換來的東西時，
    /// 在清潔服務那一列正下方加一行紫色小字。只提醒交易所換來的（用物品編號分辨），玩家自己丟的雜物不提醒；
    /// 例外是多放的（每晚只成交一次，多的會被清掉），那是玩家想拿去換的，另起一行提醒；
    /// 裝了地下交易所加次時還有疊著換不到的鑰匙卡（加次 mod 把一疊算一件），也是玩家想拿去換的，再起一行。
    ///
    /// 掛在 RefreshUI 之後（攔截在 Patches.cs）：打開畫面（InitUI）與切換勾選（OnToggled）都會呼叫它。
    /// 正式版的結束一天改成平板（TabletUI）：服務列表是 frame.content 底下一列一列的 RowRoot（高 30、靠 LayoutElement 排），
    /// 名稱在 x=32、字級 18，費用的右緣在 x=498（EndOfDayUIManager.BuildServiceRow）。所以提醒也做成一列 RowRoot，
    /// 插在清潔服務那一列後面、高度照字的行數算，下面的列由版面自己往下推（Demo 時要照字和列的錯位換算位置，這裡不用）。
    /// 顏色、字級（名稱的 0.8 倍）照 Demo；平板上的位置要實機再看。
    ///
    /// 2.6.0 起同一列多一行橘字：走私者暗格（改進）防呆，暗格裡上鎖的箱子、機器裡的東西今晚會被交易所收走時提醒。
    /// 設定和上面的提醒各管各的（Settings.BayWarning），模擬只跑一次、兩種一起算；橘字是同一列裡的第二個字，放在紫字下面，
    /// 只有防呆時紫字藏起來、橘字放在最上面。
    /// </summary>
    static class EndOfDayReminder
    {
        const string ObjectName = "ExchangePreview_Reminder";
        /// <summary>服務名稱的 x（BuildServiceRow），再往右縮一點，看得出是清潔服務底下的說明。</summary>
        const float NameX = 32f, Indent = 12f;
        /// <summary>費用欄的右緣（368＋130）。</summary>
        const float RightEdge = 498f;
        /// <summary>服務名稱的字級（BuildServiceRow 的 18）。</summary>
        const float NameSize = 18f;
        const float FontScale = 0.8f;
        /// <summary>字的上下各留的空隙。</summary>
        const float Gap = 2f;
        static readonly Color Purple = new Color(0x6E / 255f, 0x3F / 255f, 0x78 / 255f);
        /// <summary>走私者暗格（改進）防呆的顏色：遊戲的 Orange（看示意圖選的）。</summary>
        static readonly Color Orange = new Color(0xAD / 255f, 0x61 / 255f, 0x07 / 255f);

        /// <summary>提醒那一列與它接在哪一列後面。InitUI 重建服務列時會把舊的列（包括這一列）排進 Destroy，清潔服務那一列換了新物件就重建。</summary>
        static GameObject _row;
        /// <summary>紫字（結束一天的提醒）與橘字（走私者暗格（改進）防呆），都在 _row 底下。</summary>
        static TextMeshProUGUI _text, _bayText;
        static Transform _anchor;

        // 由遊戲那邊呼叫（攔截），例外不能丟回去
        internal static void OnRefresh(EndOfDayTabletFrame frame, List<(StoreService service, TabletCheckbox checkbox)> rows)
        {
            try { Refresh(frame, rows); }
            catch (Exception e) { ExchangePreviewMod.Log.Error($"結束一天的提醒出錯：{e}"); }
        }

        static void Refresh(EndOfDayTabletFrame frame, List<(StoreService service, TabletCheckbox checkbox)> rows)
        {
            if (frame == null) return; // MonoBehaviour：用 == null（含已銷毀），不用 ?.
            var content = frame.content;
            if (content == null) return;
            var janRow = JanitorialRow(content, rows);
            // 服務列重建過（清潔服務那一列是新物件）：舊的提醒列跟著舊的列一起被排進 Destroy，自己先拿掉再重建
            if (_row != null && (_anchor != janRow || _row.transform.parent != content))
            {
                UnityEngine.Object.Destroy(_row);
                _row = null;
                _text = null;
                _bayText = null;
            }

            var outputs = new List<string>();
            var surplus = new List<string>();
            var stacked = new List<string>();
            var bay = new List<(string Container, IEnumerable<string> Items)>();
            bool reminderOn = Settings.EndOfDayReminder, bayOn = Settings.BayWarning;
            bool nightly = false;
            // 模擬只跑一次，兩種要提醒的一起算
            if (reminderOn || bayOn) nightly = Collect(reminderOn, bayOn, outputs, surplus, stacked, bay);
            var s = GameState.S;
            var text = reminderOn ? PreviewText.Reminder(s, outputs, surplus, stacked, nightly) : null;
            var bayText = bayOn ? PreviewText.BayWarning(s, bay) : null;
            var jan = StoreService.GetJanitorialService();
            bool show = janRow != null && (text != null || bayText != null) && jan != null && jan.unlocked && jan.isUsing;
            if (!show)
            {
                if (_row != null && _row.activeSelf)
                {
                    _row.SetActive(false);
                    Rebuild(content);
                }
                return;
            }

            float x = NameX + Indent;
            float width = RightEdge - x;
            if (_row == null || _text == null || _bayText == null)
            {
                if (_row != null) UnityEngine.Object.Destroy(_row);
                // 和遊戲的服務列同一套做法：RowRoot 建一列（帶 LayoutElement），NewText 建字（依語言換字型的元件也一起掛上）
                var root = TabletUI.RowRoot(content, ObjectName, 30f);
                _text = TabletUI.NewText(frame, root, "Text", x, Gap, width, 30f, FontLoader.FontRole.Noto_Sans, NameSize * FontScale,
                                         Purple, TextAlignmentOptions.TopLeft, wrap: true);
                _text.richText = false; // 物品名稱照原樣顯示
                // 走私者暗格（改進）防呆：同一列的第二個字，位置在 Place 時才定
                _bayText = TabletUI.NewText(frame, root, "BayWarning", x, Gap, width, 30f, FontLoader.FontRole.Noto_Sans, NameSize * FontScale,
                                            Orange, TextAlignmentOptions.TopLeft, wrap: true);
                _bayText.richText = false;
                _row = root.gameObject;
            }
            _anchor = janRow;
            // 放在清潔服務那一列正後面；提醒列原本在它前面時，拿掉自己後它會往前一格
            int el = janRow.GetSiblingIndex();
            _row.transform.SetSiblingIndex(_row.transform.GetSiblingIndex() < el ? el : el + 1);

            // 先打開列再放字、量：取消勾清潔服務時列藏起來過，在沒打開的上層底下量字不保險
            // （遊戲的 TabletUI.MeasureWidth 遇到這種情形會警告寬度會錯；審查時提的）
            _row.SetActive(true);
            // 紫字在上、橘字在下；沒有的那個藏起來，下一個往上補。列高＝看得到的字高加總＋上下空隙
            float y = Gap;
            float textH = Place(_text, text, x, ref y, width);
            float bayH = Place(_bayText, bayText, x, ref y, width);
            float h = y + Gap;
            var rt = _row.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, h);
            var le = _row.GetComponent<LayoutElement>();
            if (le != null)
            {
                le.preferredHeight = h;
                le.minHeight = h;
            }
            Rebuild(content);
            if (ExchangePreviewMod.Debug)
                ExchangePreviewMod.Log.Msg($"結束一天的提醒：「{text}」字高 {textH:0}；暗格防呆：「{bayText}」字高 {bayH:0}；x {x:0} 寬 {width:0} 列高 {h:0}（第 {_row.transform.GetSiblingIndex()} 列，清潔服務在第 {el} 列）");
        }

        /// <summary>
        /// 把一段字放在列裡的 y（從列的上緣往下量），y 往下推這段的高度，回傳字高。text 是 null 時把這個字藏起來、回傳 0。
        /// 先定寬再放字，然後量元件自己的文字（不帶字串的 GetPreferredValues）：繁中 mod 在 text 的 setter 就把簡中的物品名稱
        /// 轉掉了（長度可能變），量我們傳進去的原字串會在剛好多換一行時少算一行，字蓋到下一列服務（審查發現）。
        /// 先打開再放字、量：藏起來的元件不一定更新排版。
        /// </summary>
        static float Place(TextMeshProUGUI tmp, string text, float x, ref float y, float width)
        {
            if (text == null)
            {
                if (tmp.gameObject.activeSelf) tmp.gameObject.SetActive(false);
                return 0f;
            }
            if (!tmp.gameObject.activeSelf) tmp.gameObject.SetActive(true);
            WildNetworkUI.SetRect(tmp.rectTransform, x, y, width, 30f);
            tmp.text = text;
            float hgt = Mathf.Ceil(tmp.GetPreferredValues(width, 0f).y);
            WildNetworkUI.SetRect(tmp.rectTransform, x, y, width, hgt);
            y += hgt;
            return hgt;
        }

        /// <summary>清潔服務那一列（frame.content 的直接子物件）：從它的勾選框往上找。找不到回傳 null。</summary>
        static Transform JanitorialRow(Transform content, List<(StoreService service, TabletCheckbox checkbox)> rows)
        {
            if (rows == null) return null;
            foreach (var (service, checkbox) in rows)
            {
                if (service == null || service.id != ExchangeReader.JanitorialId || checkbox == null) continue;
                var t = checkbox.transform;
                while (t != null && t.parent != content) t = t.parent;
                return t;
            }
            return null;
        }

        /// <summary>
        /// 模擬今晚一次，收集要提醒的：reminder 是結束一天的提醒那三種（WillBeCleared），bay 是走私者暗格（改進）防呆
        /// （暗格裡上鎖的箱子、機器裡今晚會被交易所收走的東西，照容器分組；ExchangeSim.BayTaken）。
        /// 回傳這次是不是照加次 mod 的規則算的（多放那句要寫「次數用完」）。取不到垃圾桶時什麼都不加、回傳 false。
        /// </summary>
        static bool Collect(bool reminder, bool bay, List<string> outputs, List<string> surplus, List<string> stacked,
            List<(string Container, IEnumerable<string> Items)> bayGroups)
        {
            var st = ExchangeReader.ReadState();
            var result = ExchangeReader.Simulate(st, GameState.S, out var items);
            if (result == null) return false;
            if (bay)
                foreach (var g in ExchangeSim.BayTaken(result, items))
                    bayGroups.Add((g.Container.Name, g.Items.Select(x => x.Name).ToList()));
            if (reminder) WillBeCleared(result, outputs, surplus, stacked);
            return result.Nightly != null;
        }

        /// <summary>
        /// 今晚真的會被清掉、要提醒的東西（名稱照目前的語言重新取），照模擬的「會被清掉」過濾：
        /// 會被交易所收走去換別的、或是清潔服務不清的（危險廢棄物、走私者暗格（改進）與裡面的東西，哪些算照 ExchangeReader.KeptInTrash）都不算。
        /// - outputs：交易所換來、還在垃圾桶裡的（拿出來過的不算）。
        /// - surplus：多放的；交易所換來的已經列在 outputs，不重複。
        /// - stacked：地下交易所加次的件數算法擋住、今晚會被清掉的疊著的卡（SimResult.StackBlocked）；交易所換來的不重複。
        /// </summary>
        static void WillBeCleared(SimResult result, List<string> outputs, List<string> surplus, List<string> stacked)
        {
            var rec = ExchangePreviewMod.CurrentRecord();
            var ids = rec == null ? new HashSet<int>()
                : new HashSet<int>(rec.Tracked.Where(t => !ExchangePreviewMod.TakenOut.Contains(t.Id)).Select(t => t.Id));
            bool Tracked(SimItem x) => x.Handle is GameItem g && ids.Contains(g.uniqueId);
            outputs.AddRange(result.Cleared.Where(Tracked).Select(x => x.Name));
            surplus.AddRange(result.Surplus().Where(x => !Tracked(x)).Select(x => x.Name));
            // 疊著換不到的不一定都會被清掉（放在走私者暗格（改進）裡的留著），照 Cleared 過濾
            var cleared = new HashSet<SimItem>(result.Cleared);
            stacked.AddRange(result.StackBlocked.SelectMany(b => b.Items).Where(x => cleared.Contains(x) && !Tracked(x)).Select(x => x.Name));
        }

        static void Rebuild(RectTransform content) => LayoutRebuilder.ForceRebuildLayoutImmediate(content);
    }
}
