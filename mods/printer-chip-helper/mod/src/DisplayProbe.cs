using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ProbablyStolenPrinterChipHelper
{
    /// <summary>
    /// 讀「畫面上實際顯示的字」的探針：搜尋時原字與顯示的字都比。
    /// 繁中 mod 在 TMP_Text.text 的 setter 前把簡中轉成繁中、getter 換回原文（官方格式寫法.md「和繁中 mod 共存」），
    /// 所以遊戲給的配方名稱、產物名稱是簡體，畫面上與玩家打的是繁體。這裡不偵測、不呼叫任何別的 mod：
    /// 用一個不顯示的 TMP 元件設字（經過所有掛在 setter 上的轉換），再讀元件裡存的字（TMP_Text 的 protected 欄位 m_text，
    /// 子類別直接讀，不用反射；getter 會被換回原文，所以不讀 text）。沒有任何 mod 改字時兩者一樣，回傳 null。
    /// 不用 ForceMeshUpdate＋GetParsedText：那要元件啟用、有字型，字型裡沒有的字還會被換掉，讀到的不一定是轉換後的原樣。
    /// 照「名稱＋語言」快取：只在打開或重建選單時讀（LoadEntries），語言換了清掉（ProductCache.CheckLocale）。
    /// </summary>
    static class DisplayProbe
    {
        /// <summary>除錯模式下記幾個探針讀到的字（實機確認繁中 mod 有轉到；只記前幾個，免得洗版）。</summary>
        const int MaxLogged = 5;

        static ProbeText _probe;
        static bool _failed;
        static int _logged;
        /// <summary>名稱 → 顯示的字（和原字一樣時存 null）。</summary>
        static readonly Dictionary<string, string> _cache = new Dictionary<string, string>();

        internal static void ClearCache() => _cache.Clear();

        /// <summary>畫面上顯示的字；和原字一樣、名稱是空的、或探針壞了（記一次 log、之後不再試）時回傳 null。</summary>
        internal static string Shown(string name)
        {
            if (string.IsNullOrEmpty(name) || _failed) return null;
            if (_cache.TryGetValue(name, out var cached)) return cached;
            string raw;
            try
            {
                var probe = Probe();
                probe.text = name;
                raw = probe.Stored;
            }
            catch (Exception e)
            {
                _failed = true;
                PrinterChipHelperMod.LogOnce("讀畫面上顯示的名稱（搜尋用；之後只比對原字）", e);
                return null;
            }
            string shown = !string.IsNullOrEmpty(raw) && raw != name ? raw : null;
            _cache[name] = shown;
            if (PrinterChipHelperMod.Debug && _logged < MaxLogged)
            {
                _logged++;
                PrinterChipHelperMod.DebugLog($"搜尋的探針：原字「{name}」→ 顯示「{raw}」{(shown == null ? "（一樣）" : "")}");
            }
            return shown;
        }

        /// <summary>
        /// 第一次用到時建：GameObject 先停用再加元件，元件的 Awake／OnEnable 都不會跑（不碰字型、不登記到 Canvas 的重繪），
        /// TMP 的 setter 在元件停用時只存字、不排重繪。掛在 Runner 的物件底下（不隨場景銷毀）；被銷毀了（Unity 的 == null）就重建。
        /// </summary>
        static ProbeText Probe()
        {
            if (_probe != null) return _probe;
            var go = new GameObject("PrinterChipHelper.DisplayProbe", typeof(RectTransform));
            go.SetActive(false);
            var runner = Runner.Instance;
            if (runner != null) go.transform.SetParent(runner.transform, false);
            else UnityEngine.Object.DontDestroyOnLoad(go);
            _probe = go.AddComponent<ProbeText>();
            return _probe;
        }
    }

    /// <summary>探針元件：TextMeshProUGUI 的子類別，只為了讀 protected 的 m_text（setter 存進去的、已經被轉換過的字）。</summary>
    sealed class ProbeText : TextMeshProUGUI
    {
        internal string Stored => m_text;
    }
}
