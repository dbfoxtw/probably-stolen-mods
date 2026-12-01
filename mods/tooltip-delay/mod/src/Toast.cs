using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ProbablyStolenTooltipDelay
{
    /// <summary>
    /// 按熱鍵時畫面上方中央短暫出現的一行字。寫法照視窗群組的 Toast，外觀照物品速覽的資訊框：
    /// 深色半透明底（物品速覽的底色 10,10,12，不透明度 85%）、白字（240,240,240）、方角；用遊戲目前語言的字型。
    /// 顯示約 1.5 秒、最後 0.3 秒淡出，再按一次就換字、重新計時。
    /// 遊戲沒有現成的通知系統，自己建一個 Canvas（螢幕空間、參考解析度 1920×1080，字的大小跟著畫面等比縮放）。
    /// **不能擋滑鼠**：不加 GraphicRaycaster、Image 與文字的 raycastTarget 都關、CanvasGroup 不擋射線。
    /// EmporiumEntry.Update 看 StoreUIManager.hoveringStoreUI 停用物品的提示框，我們的字被當成店的介面的話，提示框會整個出不來。
    /// </summary>
    static class Toast
    {
        /// <summary>完全顯示的秒數與淡出的秒數（合計 1.5 秒）。用不受遊戲暫停影響的時間。</summary>
        const float Hold = 1.2f, Fade = 0.3f;
        /// <summary>參考解析度（1080p）下的字級、左右與上下留白、離畫面頂端的距離。</summary>
        const float FontSize = 22f, PadX = 16f, PadY = 7f, Top = 40f;
        static readonly Color32 Back = new Color32(10, 10, 12, 217);
        static readonly Color32 White = new Color32(240, 240, 240, 255);

        /// <summary>
        /// 蓋在遊戲所有介面（遊戲最高的是 CustomUIManager 的 overlay 900）、簡易待辦的懸浮單（32000）與視窗群組的提示（32100）上面。
        /// </summary>
        const int SortingOrder = 32110;

        static GameObject _root;
        static Canvas _canvas;
        static RectTransform _panel;
        static TextMeshProUGUI _text;
        static CanvasGroup _group;
        static float _shownAt = -1f;

        internal static void Show(string message)
        {
            try
            {
                Ensure();
                var font = GameState.FindFont(); // 每次重挑：玩家可能在主選單的選項換了語言
                if (font != null && _text.font != font) _text.font = font;
                // 遊戲建 FloatingWindowCanvas 時把已經存在的 overlay Canvas 的 sortingOrder 各加 1（UIFamilyLayer.EnsureCanvas，
                // 每次進店鋪畫面一次）；這個 Canvas 不隨場景銷毀，每次顯示時設回來，免得一直往上加
                _canvas.sortingOrder = SortingOrder;
                // 先打開再設字、量字（同一幀裡，畫面上看不到大小不對的那一下）
                _group.alpha = 1f;
                _root.SetActive(true);
                // 先設 text 再量元件自己的字（不帶字串的 GetPreferredValues）：繁中 mod 在 text 的 setter 就把簡中轉成繁中，
                // 量傳進去的原字串會和顯示的不同
                _text.text = message;
                var size = _text.GetPreferredValues();
                _panel.sizeDelta = new Vector2(Mathf.Ceil(size.x) + PadX * 2, Mathf.Ceil(size.y) + PadY * 2);
                _shownAt = Time.unscaledTime;
            }
            catch (Exception e) { TooltipDelayMod.LogOnce("顯示提示訊息", e); }
        }

        /// <summary>每幀呼叫：時間到就淡出、藏起來。</summary>
        internal static void Tick()
        {
            if (_shownAt < 0f || _root == null) return;
            float t = Time.unscaledTime - _shownAt;
            if (t >= Hold + Fade) Hide();
            else if (t > Hold) _group.alpha = 1f - (t - Hold) / Fade;
        }

        static void Hide()
        {
            _shownAt = -1f;
            if (_root != null) _root.SetActive(false);
        }

        static void Ensure()
        {
            if (_root != null) return;
            _root = new GameObject("TooltipDelay_Toast");
            _root.layer = 5; // UI
            Object.DontDestroyOnLoad(_root); // 建一次就好，換場景時照樣在
            _canvas = _root.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = SortingOrder;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            // 沒有 GraphicRaycaster：這個 Canvas 不接任何滑鼠事件

            _panel = NewRect("Panel", _root.transform);
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(0.5f, 1f);
            _panel.anchoredPosition = new Vector2(0f, -Top);
            var bg = _panel.gameObject.AddComponent<Image>(); // 沒有 sprite 的 Image 畫成實心的方角色塊（同物品速覽的資訊框）
            bg.color = Back;
            bg.raycastTarget = false;
            // TMP 用到備用字型時會自己長出子網格（raycastTarget 預設開），用 CanvasGroup 一併蓋掉
            _group = _panel.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;

            var textRt = NewRect("Text", _panel);
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(PadX, PadY);
            textRt.offsetMax = new Vector2(-PadX, -PadY);
            _text = textRt.gameObject.AddComponent<TextMeshProUGUI>();
            _text.fontSize = FontSize;
            _text.color = White;
            _text.richText = false;
            _text.enableWordWrapping = false;
            _text.alignment = TextAlignmentOptions.Center;
            _text.raycastTarget = false;
            _root.SetActive(false);
        }

        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.layer = 5;
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            return rt;
        }
    }
}
