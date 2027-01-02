using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ProbablyStolenPrinterChipHelper
{
    /// <summary>
    /// 每幀的小工作（官方的 IMod 沒有每幀的回呼，Init 建一個不隨場景銷毀的物件掛這個元件）：
    /// 新選單打字時的延遲篩選與按 Enter 後把游標移回搜尋框的字尾（ChipMenu.Tick）、記錄搜尋框的焦點（SearchKeys，打字時擋空白鍵與 Esc）、
    /// 整個視窗重建後還原清單的捲動位置、店裡物品的清單過期後放掉（StoreItems.Tick，不留遊戲物件的參照）。
    /// 協程開在自己的元件上（this.StartCoroutine），不在遊戲的 MonoBehaviour 上開：後者遊戲的掃描算 threads（官方格式寫法.md「不宣告權限」）。
    /// </summary>
    sealed class Runner : MonoBehaviour
    {
        internal static Runner Instance;

        void Awake() => Instance = this;

        void Update()
        {
            if (!PrinterChipHelperMod.Ready) return;
            try { SearchKeys.NewFrame(); }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("記錄搜尋框的焦點", e); }
            try { ChipMenu.Tick(); }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("新選單的每幀處理", e); }
            try { StoreItems.Tick(); }
            catch (Exception e) { PrinterChipHelperMod.LogOnce("放掉過期的店裡物品清單", e); }
        }

        /// <summary>等這一幀畫完（版面排好）再把清單捲回原來的位置，照遊戲 ProgrammableChipHelper.RestoreScrollPosition。</summary>
        internal static void RestoreScroll(RectTransform content, Vector2 position)
        {
            if (Instance == null || content == null) return;
            Instance.StartRestore(content, position);
        }

        /// <summary>協程要在這個元件自己的方法裡開（this.StartCoroutine）：從別的地方叫 Instance.StartCoroutine，遊戲的掃描算成在別人的元件上開（threads）。</summary>
        void StartRestore(RectTransform content, Vector2 position) => StartCoroutine(RestoreScrollRoutine(content, position));

        IEnumerator RestoreScrollRoutine(RectTransform content, Vector2 position)
        {
            yield return new WaitForEndOfFrame();
            if (content == null) yield break;
            content.anchoredPosition = position;
            var scroll = content.GetComponentInParent<ScrollRect>();
            if (scroll != null) scroll.velocity = Vector2.zero;
        }
    }
}
