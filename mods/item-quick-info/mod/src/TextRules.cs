using System;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 設定「文字粗細」：自動＝字越小加得越多、夠大就不加；一般＝不加；粗＝一律加滿。資訊框和名稱都管。
    /// 存的是這裡的名稱，名稱不要改；宣告順序就是下拉選單的順序。
    /// </summary>
    enum TextWeight { Auto, Normal, Bold }

    /// <summary>
    /// 小的字畫得清楚的算法（不碰 Unity，離線測試也編這個檔）：對齊整數像素、加多粗。
    /// LabelRenderer 照它排字與擺框，TextMaterials 照它做材質。
    ///
    /// 為什麼要做：1080p 的中字只有 9 像素、筆畫不到 1 像素，行的基線落在小數像素時筆畫糊成兩排、又淡又粗細不一。
    ///
    /// scale＝一個單位是幾像素（圖層的 lossyScale）。遊戲的視窗畫布是 Overlay，世界座標就是螢幕像素；螢幕不是 16:9、畫面有黑邊時
    /// 遊戲把畫布換成相機模式，相機的大小照遊戲區的高設，世界座標照樣一單位一像素，所以同一套算法都能用。
    /// 只有「畫在哪」對齊像素；一行放不放得下、怎麼斷都照沒對齊的內距算（LabelRenderer.FillInfo），每種解析度寫的字才會一樣（名稱框例外，LabelRenderer.NameLines；充能器的兩顆一行跟著名稱框實際的行數，Box.PlainHeight）。
    /// </summary>
    static class TextRules
    {
        /// <summary>
        /// 基線在一行的下緣上面幾個字級。就是 TMP 的垂直置中放西文內文字型的位置：行高 1.15 的一半，減掉字型上下緣的中點 0.388。
        /// 中文、日文字型的上下緣不一樣（中點 0.436），照 TMP 置中會低一點；所有語言都用這個數字，字在行裡才是正中間、每一行的基線也一樣高。
        /// </summary>
        internal const float BaselineRatio = 0.187f;

        /// <summary>
        /// 中文、日文的字（韓文的名稱也照它，HasCjk）比這個小（像素）時，基線不放在整數、放在整數上方 SmallCjkAbove 像素：漢字的橫筆畫平均分布在整個字高，
        /// 這麼小的字基線放在整數反而讓好幾筆橫筆畫落在兩排像素中間。更大的字差別很小，照整數。
        /// </summary>
        internal const float SmallCjkPixels = 10.5f, SmallCjkAbove = 0.7f;

        /// <summary>加滿是多少（材質 _FaceDilate 的百分之幾）、多少像素以下加滿、多少像素以上不加（設定選「自動」時）。</summary>
        internal const int FullThickness = 12;
        const float FullBelow = 9f, NoneAbove = 18f;

        /// <summary>
        /// 比這個小的縮放不可能是「一單位幾像素」（遊戲的畫面倍率最小是 1）：那個畫布的世界座標不是像素，
        /// 照它取整數會把框搬到很遠的地方，所以不對齊。
        /// </summary>
        const float MinScale = 0.25f;

        /// <summary>
        /// 四捨五入用 0.499 不用 0.5：剛好落在兩個像素中間時一律往下，不會因為浮點數的小誤差每幀跳來跳去。
        /// </summary>
        const double Half = 0.499;

        internal static bool Aligns(float scale) => scale >= MinScale;

        /// <summary>長度（單位）→ 最接近的整數像素的長度（單位），最少 min 像素。不能對齊時照原樣。</summary>
        internal static float Snap(float units, float scale, int min = 0) =>
            Aligns(scale) ? (float)(Math.Max(min, Math.Floor((double)units * scale + Half)) / scale) : units;

        /// <summary>寬度（單位）→ 放得下它的整數像素（單位）。超出不到 0.01 像素的當作浮點數的誤差，不多加一像素。</summary>
        internal static float Up(float units, float scale) =>
            Aligns(scale) ? (float)(Math.Ceiling((double)units * scale - 0.01) / scale) : units;

        /// <summary>
        /// 框的內距：對齊時最少 1 像素（字級小、解析度低時不會貼到框邊）。
        /// </summary>
        internal static float Pad(float pad, float scale) => Snap(pad, scale, 1);

        /// <summary>
        /// 基線在這一行的下緣上面多少（單位；行的下緣已經在整數像素）：離原本的位置最近的整數像素；
        /// 有中日文的小字（cjk，HasCjk）是最近的「整數上方 0.7 像素」。
        /// </summary>
        internal static float Baseline(float size, float scale, bool cjk)
        {
            float raw = size * BaselineRatio;
            if (!Aligns(scale)) return raw;
            double above = cjk && size * scale < SmallCjkPixels ? SmallCjkAbove : 0.0;
            return (float)((Math.Floor((double)raw * scale - above + Half) + above) / scale);
        }

        /// <summary>
        /// 框的左緣（或下緣）在圖層座標 local 時，移到最接近的整數像素以後的座標。origin＝圖層原點的世界座標（那一軸）。
        /// 每幀每個框叫兩次，只算數字。
        /// </summary>
        internal static float Corner(float local, float origin, float scale) =>
            Aligns(scale) ? (float)((Math.Floor(origin + (double)local * scale + Half) - origin) / scale) : local;

        /// <summary>
        /// 字要加多粗（材質 _FaceDilate 多百分之幾）：粗＝加滿、一般＝0、自動＝9 像素以下加滿、18 像素以上不加、中間照比例
        /// （1440p 的中字 12 像素是 8）。取整數，視窗拉來拉去時材質也只會有十幾種（TextMaterials）。
        /// 不知道字有幾像素（不能對齊）時自動不加。
        /// </summary>
        internal static int Thickness(TextWeight weight, float size, float scale)
        {
            if (weight == TextWeight.Bold) return FullThickness;
            if (weight != TextWeight.Auto || !Aligns(scale)) return 0;
            float part = (NoneAbove - size * scale) / (NoneAbove - FullBelow);
            return (int)Math.Round(FullThickness * Math.Min(1f, Math.Max(0f, part)));
        }

        /// <summary>排版的快取比對用的縮放（千分之一）：解析度改了要重排（對齊、粗細都照它算），浮點數的小誤差不會每輪重排。</summary>
        internal static int ScaleKey(float scale) => (int)Math.Round(scale * 1000.0);

        /// <summary>這一行有沒有中日韓的字（Rules.IsCjk）：照每一行的字看，不看語言，英文介面裡玩家取的中文名稱也算、中文介面裡只有數字的行不算。</summary>
        internal static bool HasCjk(string text)
        {
            if (text == null) return false;
            for (int i = 0; i < text.Length; i++)
                if (Rules.IsCjk(text, i)) return true;
            return false;
        }
    }
}
