using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProbablyStolenExchangePreview
{
    /// <summary>
    /// 店鋪左下角的垃圾桶上貼紙條或 LED，顯示交易狀態。
    /// 垃圾桶是 GameItemElement，它的圖畫在 background 節點（TreeNodeRender）的 UnityEngine.UI.Image（sprite 名稱 trashcan0／25／50／75／100，
    /// 依內容換圖但 Image 物件不變）。標示掛成那個 Image 的子物件、用「圖的像素座標換成的比例」當錨點（IndicatorLogic），
    /// 所以位置與大小跟著垃圾桶縮放，換解析度、視窗大小都不會偏。整塊用 CanvasGroup 關掉射線，不擋滑鼠移到垃圾桶上。
    /// 紙條可以貼在正面、蓋子上（斜貼）或垃圾桶上方的櫃檯邊（Settings.TrashNotePlace；版面在 IndicatorLogic.Layout）。
    /// </summary>
    static class TrashIndicator
    {
        const string ObjectName = "ExchangePreview_Indicator";
        const float RecomputeInterval = 0.5f;
        /// <summary>垃圾桶內容沒變時，最久這麼久也重算一次（物品狀態、聲望這類不在快取鍵裡的會變）。</summary>
        const float ForceRecompute = 3f;

        static readonly Dictionary<IndicatorState, Color32> Paper = new Dictionary<IndicatorState, Color32>
        {
            [IndicatorState.None] = new Color32(214, 206, 176, 255),
            [IndicatorState.Ready] = new Color32(226, 216, 160, 255),
            // 多放了：比可交易的淡黃飽和得多的黃
            [IndicatorState.Surplus] = new Color32(240, 222, 110, 255),
            [IndicatorState.Pickup] = new Color32(232, 200, 150, 255),
            [IndicatorState.Banned] = new Color32(222, 196, 190, 255),
        };
        static readonly Dictionary<IndicatorState, Color32> Ink = new Dictionary<IndicatorState, Color32>
        {
            [IndicatorState.None] = new Color32(110, 104, 92, 255),
            [IndicatorState.Ready] = new Color32(60, 120, 40, 255),
            [IndicatorState.Surplus] = new Color32(130, 92, 0, 255),
            [IndicatorState.Pickup] = new Color32(170, 70, 50, 255),
            [IndicatorState.Banned] = new Color32(156, 55, 56, 255),
        };
        static readonly Dictionary<IndicatorState, Color32> LedColor = new Dictionary<IndicatorState, Color32>
        {
            [IndicatorState.None] = new Color32(70, 72, 78, 255),
            [IndicatorState.Ready] = new Color32(132, 220, 90, 255),
            // 多放了恆亮；閃燈只留給待收貨（最急），靠閃不閃和橘色分開
            [IndicatorState.Surplus] = new Color32(245, 220, 60, 255),
            [IndicatorState.Pickup] = new Color32(240, 170, 50, 255),
            [IndicatorState.Banned] = new Color32(220, 60, 60, 255),
        };

        /// <summary>紙條的像素圖：每個位置的形狀不同（Lid 是斜的），所以照（位置, 狀態）各一張。</summary>
        static readonly Dictionary<(NotePlace, IndicatorState), Sprite> _paperSprites = new Dictionary<(NotePlace, IndicatorState), Sprite>();
        static Sprite _white;

        static Image _trashImage;
        static GameObject _root;
        static Image _paper, _led, _glow;
        static TextMeshProUGUI _text;
        /// <summary>紙條是照哪個位置建的（Off＝沒建紙條）：玩家在設定換了位置就重建。</summary>
        static NotePlace _builtPlace;
        static bool _builtLed;
        /// <summary>斜字的事件出錯時只記一次（它在 TMP 重建網格時跑，出錯會一直重複）。</summary>
        static bool _warnedShear;
        /// <summary>紙條是用哪個語言代碼建的：換語言時重建（字型與粗體跟著語言）。</summary>
        static string _builtLang;
        static IndicatorState _state = IndicatorState.Hidden;
        static string _key;
        static float _nextCompute, _forceAt;
        static float _errorMuteUntil;
        /// <summary>找不到垃圾桶圖時，隔一段時間再找（GetComponentsInChildren 不便宜），警告只記一次。</summary>
        static float _findRetryAt;
        static bool _warnedNotFound;
        const float FindRetryInterval = 3f;

        /// <summary>每幀呼叫（店鋪畫面）：狀態每 0.5 秒重算，LED 的閃爍每幀更新。</summary>
        internal static void Tick()
        {
            try
            {
                // 紙條（選位置，Off＝不貼）和 LED（開關）可以同時開
                var place = Settings.TrashNotePlace;
                bool led = Settings.TrashLed;
                if (place == NotePlace.Off && !led)
                {
                    SetVisible(false);
                    return;
                }
                if (Time.unscaledTime >= _nextCompute)
                {
                    _nextCompute = Time.unscaledTime + RecomputeInterval;
                    Recompute(place, led);
                }
                // 待收貨的 LED 每 0.5 秒亮暗一次。暗的時候用「燈滅」的顏色蓋住，不能把燈關掉：
                // 底下是蓋子原本那顆小綠點，關掉會變成橘綠交替、像「可交易」在閃（2026-10-09 實機截圖）
                if (_led != null && _state == IndicatorState.Pickup)
                {
                    bool on = ((int)(Time.unscaledTime * 2f) & 1) == 0;
                    _led.color = on ? LedColor[IndicatorState.Pickup] : LedColor[IndicatorState.None];
                    if (_glow != null) _glow.enabled = on;
                }
            }
            catch (Exception e)
            {
                if (Time.unscaledTime < _errorMuteUntil) return;
                _errorMuteUntil = Time.unscaledTime + 10f;
                ExchangePreviewMod.Log.Error($"垃圾桶標示出錯（10 秒內不再記）：{e}");
            }
        }

        /// <summary>離開店鋪畫面：物件跟著場景卸載，參照清掉，下次重建。</summary>
        internal static void Reset()
        {
            ForgetObjects();
            _key = null;
            _state = IndicatorState.Hidden;
            _findRetryAt = 0f;
            _warnedNotFound = false;
        }

        /// <summary>
        /// 只清物件參照，不動算好的狀態。重建時不能呼叫 Reset：它會把狀態清回 Hidden，
        /// 接著 Apply 拿 Hidden 查顏色表就丟例外，還會先閃一塊沒貼圖的白框（審查發現）。
        /// </summary>
        static void ForgetObjects()
        {
            _trashImage = null;
            _root = null;
            _paper = _led = _glow = null;
            _text = null;
        }

        static void Recompute(NotePlace place, bool led)
        {
            var st = ExchangeReader.ReadState();
            if (!st.Ready) { SetVisible(false); return; }
            var trash = ExchangeReader.TrashItems();
            if (trash == null) { SetVisible(false); return; }

            var lang = GameState.LangCode();
            // 地下交易所加次的次數每次都重讀，算在快取鍵裡
            var nightly = ExchangeReader.ReadNightlyTrades();
            var key = Key(st, trash, lang, nightly);
            if (key != _key || Time.unscaledTime >= _forceAt)
            {
                _key = key;
                _forceAt = Time.unscaledTime + ForceRecompute;
                bool pickup = ExchangePreviewMod.PickupInTrash(trash).Count > 0;
                bool ready = false, surplus = false;
                if (st.Unlocked && !st.Distrusted && !pickup)
                {
                    // 只要判定，不組名稱與產出的文字（省掉遊戲的本地化查詢；字串表缺 key 時也不會一直往 Player.log 寫警告）
                    var items = ExchangeReader.ToSims(trash, false);
                    var result = ExchangeReader.Run(st, items, GameState.S, nightly, text: false);
                    ready = IndicatorLogic.AnyReady(result);
                    surplus = IndicatorLogic.AnySurplus(result);
                }
                // 清潔服務還沒開放時和交易所沒開放一樣不顯示：那幾天根本不會交換，亮「可交易」會誤導（2026-10-29 使用者決定）
                var next = IndicatorLogic.Decide(st.Unlocked && !st.JanitorialLocked, st.Distrusted, pickup, ready, surplus);
                if (next != _state && ExchangePreviewMod.Debug) ExchangePreviewMod.Log.Msg($"垃圾桶標示：{_state} → {next}");
                _state = next;
            }

            if (_state == IndicatorState.Hidden) { SetVisible(false); return; }
            if (!EnsureBuilt(place, led, lang)) return;
            Apply();
            // 遊戲把垃圾桶圖關掉時（GameItemElement.ToggleBackground(false)，例如拖曳、多選）標示跟著藏；子物件不受父 Image 的 enabled 影響
            SetVisible(_trashImage.enabled);
        }

        static string Key(ExchangeState st, List<GameItem> trash, string lang, NightlyTrades nightly)
        {
            var sb = new StringBuilder();
            sb.Append(lang).Append(st.Unlocked).Append(st.Distrusted).Append(ExchangePreviewMod.TakenOut.Count).Append('|');
            sb.Append(nightly == null ? "off" : nightly.ToString()).Append('|');
            TrashTooltip.AppendItems(sb, trash);
            return sb.ToString();
        }

        /// <summary>
        /// 垃圾桶的圖：EmporiumEntry.Instance.trashcan（GameItemElement）的 background 節點的 Image。
        /// 遊戲的建構子把物品圖設在 background.image（inner 是空節點；fakeBackground 是同一張圖的複本），
        /// 換圖（SpriteHelper.UpdateTrashcanSprite → SetSpriteAndShape）只換 sprite、不重建節點（審查時讀 ISIL 確認）。
        /// 名稱檢查（trashcan＋數字）當驗證；不對時才在底下找名稱相符、正在顯示的 Image。
        /// </summary>
        static Image FindTrashImage()
        {
            var entry = EmporiumEntry.Instance; // MonoBehaviour：用 == null（含已銷毀），不用 ?.
            if (entry == null) return null;
            var el = entry.trashcan as GameItemElement; // GameItem 是一般的 C# 類別，as 沒問題
            if (el == null) return null;
            var node = el.background;
            var bg = node != null ? node.image : null;
            if (IsTrashSprite(bg)) return bg;
            Transform t = el.handler != null ? el.handler.transform : el.rectTransform;
            if (t == null) return null;
            foreach (var img in t.GetComponentsInChildren<Image>(true))
                if (IsTrashSprite(img) && img.gameObject.activeInHierarchy) return img;
            return null;
        }

        static bool IsTrashSprite(Image img)
        {
            var n = img != null && img.sprite != null ? img.sprite.name : null;
            return n != null && n.StartsWith("trashcan", StringComparison.Ordinal) && n.Length > 8 && char.IsDigit(n[8]);
        }

        static bool EnsureBuilt(NotePlace place, bool led, string lang)
        {
            if (_trashImage == null || _root == null)
            {
                ForgetObjects();
                if (Time.unscaledTime < _findRetryAt) return false;
                _trashImage = FindTrashImage();
                if (_trashImage == null)
                {
                    _findRetryAt = Time.unscaledTime + FindRetryInterval;
                    if (!_warnedNotFound)
                    {
                        _warnedNotFound = true;
                        ExchangePreviewMod.Log.Warning($"垃圾桶標示：找不到垃圾桶的圖，每 {FindRetryInterval} 秒再找一次（只記這一次）");
                    }
                    return false;
                }
            }
            if (_root != null && _builtPlace == place && _builtLed == led && _builtLang == lang) return true;
            if (_root != null) UnityEngine.Object.Destroy(_root);

            _root = new GameObject(ObjectName);
            _root.transform.SetParent(_trashImage.transform, false);
            var rt = _root.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            _root.transform.SetAsLastSibling();
            // 整塊都不接滑鼠：TMP 用到備用字型時會自己長出子網格（TMP_SubMeshUI），它的 raycastTarget 預設是開的，
            // 用 CanvasGroup 一併蓋掉，之後才長出來的也算（審查發現）
            var group = _root.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            // 位置用量的時候的圖大小（96×144）當分母：材質 mod 換成高解析度的圖時，比例一樣就照樣對得上。
            // 實際的 sprite 只拿來算保持比例時的畫出範圍
            var sp = _trashImage.sprite;
            float sw = sp != null ? sp.rect.width : IndicatorLogic.SpriteW;
            float sh = sp != null ? sp.rect.height : IndicatorLogic.SpriteH;
            if (Math.Abs(sw * IndicatorLogic.SpriteH - sh * IndicatorLogic.SpriteW) > 0.01f * sw * IndicatorLogic.SpriteH)
                ExchangePreviewMod.Log.Warning($"垃圾桶標示：垃圾桶的圖是 {sw}×{sh}，和量位置時的 {IndicatorLogic.SpriteW}×{IndicatorLogic.SpriteH} 比例不同，位置可能不準");
            var r = _trashImage.rectTransform.rect;
            var pivot = _trashImage.rectTransform.pivot;
            var drawn = IndicatorLogic.Drawn(r.width, r.height, sw, sh, _trashImage.preserveAspect, pivot.x, pivot.y);

            _paper = _led = _glow = null;
            _text = null;
            // 先建紙條、字，再建燈的光暈與燈：燈畫在紙條上面。Front、Counter 和燈不重疊；
            // Lid 的紙條在燈的上方（燈露在紙條下面），底下的影子和光暈重疊一列，光暈蓋在影子上沒關係
            var layout = IndicatorLogic.Layout(place);
            if (place != NotePlace.Off)
            {
                _paper = NewImage("Paper", layout.Texture, drawn);
                _text = NewText(layout, drawn, lang);
            }
            if (led)
            {
                _glow = NewImage("Glow", IndicatorLogic.Glow, drawn);
                _glow.sprite = White();
                _led = NewImage("Led", IndicatorLogic.Led, drawn);
                _led.sprite = White();
            }
            _builtPlace = place;
            _builtLed = led;
            _builtLang = lang;
            if (ExchangePreviewMod.Debug)
            {
                ExchangePreviewMod.Log.Msg($"垃圾桶標示：建立 紙條={place} LED={led}，圖 {(sp != null ? sp.name : null)}（{sw}×{sh}）框 {r} pivot {pivot} 保持比例={_trashImage.preserveAspect} 畫出範圍 {drawn} 縮放 {_trashImage.transform.lossyScale}");
                // Counter 的紙條在垃圾桶圖外面（上方）：往上有 Mask／RectMask2D 的話，圖外的部分可能被裁掉（實機時查）
                if (place == NotePlace.Counter) ExchangePreviewMod.Log.Msg($"垃圾桶標示：Counter 的紙條在垃圾桶圖上方，{MasksAbove(_trashImage.transform)}");
            }
            return true;
        }

        /// <summary>從垃圾桶圖往上（含它自己）有哪些 Mask／RectMask2D（除錯用）。</summary>
        static string MasksAbove(Transform from)
        {
            var found = new List<string>();
            for (var t = from; t != null; t = t.parent)
            {
                if (t.GetComponent<Mask>() != null) found.Add($"{t.name}（Mask）");
                if (t.GetComponent<RectMask2D>() != null) found.Add($"{t.name}（RectMask2D）");
            }
            return found.Count == 0 ? "往上的父物件沒有 Mask／RectMask2D" : $"往上的父物件有 {string.Join("、", found)}，圖外的部分可能被裁掉";
        }

        static Image NewImage(string name, PixelRect area, (float x0, float y0, float x1, float y1) drawn)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            var rt = go.AddComponent<RectTransform>();
            Place(rt, area, drawn);
            var img = go.AddComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        static TextMeshProUGUI NewText(NoteLayout layout, (float x0, float y0, float x1, float y1) drawn, string lang)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(_root.transform, false);
            var rt = go.AddComponent<RectTransform>();
            Place(rt, layout.Text, drawn);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.font = GameState.FindFont();
            tmp.raycastTarget = false;
            tmp.richText = false;
            tmp.enableWordWrapping = false;
            tmp.alignment = TextAlignmentOptions.Center;
            // 自動縮到放得進紙條：框是垃圾桶圖的比例，大小跟著解析度變
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 1f;
            tmp.fontSizeMax = 200f;
            // 西文字型的 6 種語言用粗體才讀得清楚（示意圖）；中文、日文用自己的字型，照舊不加粗
            tmp.fontStyle = GameState.UsesWesternFont(lang) ? FontStyles.Bold : FontStyles.Normal;
            // Lid 的字照蓋子的斜度斜過去：自動縮放照樣以還沒斜的框為準，斜是畫之前才加在頂點上
            if (layout.Slant != 0f)
            {
                var text = layout.Text;
                float slant = layout.Slant;
                tmp.OnPreRenderText += info => Shear(tmp, info, text, slant);
            }
            return tmp;
        }

        /// <summary>
        /// 把字整塊剪切（shear，不是旋轉）：頂點的 x 加上「係數×離字框下緣的高度」（本地座標、y 往上），越往上越往右，和紙一樣的斜度。
        /// 掛在 TMP 的 OnPreRenderText：每次 TMP 重建網格（換字、自動縮放、換解析度）都會在送出網格前跑，所以斜度不會掉，也不會重複加。
        /// 用 characterInfo 找每個看得到的字的四個頂點，備用字型的字在 meshInfo 的其他份（materialReferenceIndex），一起斜。
        /// 不用 TMP 的 Italic：它的斜度看字型資產的設定，對不上紙。
        /// </summary>
        static void Shear(TextMeshProUGUI tmp, TMP_TextInfo info, PixelRect area, float slant)
        {
            try
            {
                if (tmp == null || info == null) return;
                var rect = tmp.rectTransform.rect;
                float k = IndicatorLogic.ShearFactor(slant, rect.width, rect.height, area);
                if (k == 0f) return;
                float baseY = rect.yMin; // 字框的下緣＝紙張下緣（LidText.Y1）
                for (int i = 0; i < info.characterCount; i++)
                {
                    var ch = info.characterInfo[i];
                    if (!ch.isVisible) continue;
                    int m = ch.materialReferenceIndex;
                    if (m < 0 || m >= info.meshInfo.Length) continue;
                    var verts = info.meshInfo[m].vertices;
                    if (verts == null || ch.vertexIndex < 0 || ch.vertexIndex + 3 >= verts.Length) continue;
                    for (int j = 0; j < 4; j++)
                    {
                        var v = verts[ch.vertexIndex + j];
                        v.x += k * (v.y - baseY);
                        verts[ch.vertexIndex + j] = v;
                    }
                }
            }
            catch (Exception e)
            {
                if (_warnedShear) return;
                _warnedShear = true;
                ExchangePreviewMod.Log.Warning($"垃圾桶標示：紙條的字斜不過去（只記這一次，字照樣顯示、不斜）：{e.Message}");
            }
        }

        static void Place(RectTransform rt, PixelRect area, (float x0, float y0, float x1, float y1) d)
        {
            var a = IndicatorLogic.Anchors(area, IndicatorLogic.SpriteW, IndicatorLogic.SpriteH, d.x0, d.y0, d.x1, d.y1);
            rt.anchorMin = new Vector2(a.minX, a.minY);
            rt.anchorMax = new Vector2(a.maxX, a.maxY);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static void Apply()
        {
            // 顏色表沒有 Hidden；Hidden 時呼叫端已經藏起來，這裡再擋一次
            if (_state == IndicatorState.Hidden) return;
            if (_paper != null)
            {
                _paper.sprite = PaperSprite(_builtPlace, _state);
                _paper.color = Color.white;
            }
            if (_text != null)
            {
                _text.text = IndicatorLogic.Label(GameState.S, _state);
                _text.color = Ink[_state];
            }
            if (_led != null)
            {
                Color32 c = LedColor[_state];
                _led.color = c;
                _led.enabled = true;
                if (_glow != null)
                {
                    _glow.color = new Color32(c.r, c.g, c.b, 90);
                    _glow.enabled = _state != IndicatorState.None; // 無交易＝燈滅，不發光
                }
            }
        }

        static void SetVisible(bool on)
        {
            if (_root != null && _root.activeSelf != on) _root.SetActive(on);
        }

        /// <summary>
        /// 紙條的像素圖（點取樣，和遊戲的像素畫一樣不糊）：紙張、底邊、右下影子、上緣膠帶。每個位置、每種狀態一張。
        /// 每一格是什麼由 IndicatorLogic.NotePixelAt 給（離線測試），這裡只上色。
        /// </summary>
        static Sprite PaperSprite(NotePlace place, IndicatorState st)
        {
            if (_paperSprites.TryGetValue((place, st), out var s) && s != null) return s;
            if (!Paper.TryGetValue(st, out var paper)) return null;
            var t = IndicatorLogic.Layout(place).Texture;
            int w = t.Width, h = t.Height;
            var px = new Color32[w * h];
            var edge = new Color32(180, 165, 120, 255);
            var shadow = new Color32(20, 30, 30, 110);
            var tapeC = new Color32(235, 235, 220, 150);
            var clear = new Color32(0, 0, 0, 0);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int gx = t.X0 + x, gy = t.Y0 + y; // 垃圾桶圖的像素座標（y 往下）
                    Color32 c = IndicatorLogic.NotePixelAt(place, gx, gy, out bool inTape) switch
                    {
                        NotePixel.Paper => paper,
                        NotePixel.Edge => edge,
                        NotePixel.Shadow => shadow,
                        _ => clear,
                    };
                    if (inTape) c = Blend(c, tapeC);
                    px[(h - 1 - y) * w + x] = c; // Texture2D 的 y 往上
                }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset; // 換場景時不要被卸掉
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return _paperSprites[(place, st)] = sprite;
        }

        static Sprite White()
        {
            if (_white != null) return _white;
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var px = new Color32[1];
            px[0] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            _white = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 100f);
            _white.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return _white;
        }

        static Color32 Blend(Color32 under, Color32 over)
        {
            float a = over.a / 255f;
            if (under.a == 0) return over;
            return new Color32((byte)(under.r + (over.r - under.r) * a), (byte)(under.g + (over.g - under.g) * a), (byte)(under.b + (over.b - under.b) * a), under.a);
        }
    }
}
