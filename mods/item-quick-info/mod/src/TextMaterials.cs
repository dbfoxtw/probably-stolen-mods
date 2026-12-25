using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 資訊框與名稱的字用的材質：從遊戲字型的材質複製一份，改兩個參數，遊戲自己的字不受影響。
    /// - 收銳：TMP 的 shader 把字的邊緣固定糊開約 1.41 像素（算縮放時兩軸一樣就多一個 √2），_Sharpness 0.4 收回約 1 像素。粗細不變。
    /// - 加粗：_FaceDilate 多 TextRules.Thickness 算的量（中文、日文字型的材質本來就有 0.35 左右，加上去）。
    /// 兩個都不改字的前進寬：量字寬、換行、照字寬算的短名都不用重算。
    ///
    /// 整個字型共用一份，不用 fontMaterial（那會每個字一份）：TMP 同一個材質的字才能一起畫。
    /// 照「字型＋加粗量」記著重用（不加粗的也要一份：收銳一律有，沒有選項）。加粗量是整數、最多十幾種，換語言、換解析度、換設定都是在這幾份裡挑，不會越積越多。
    /// 字型裡沒有的字（英文介面的中文名稱）TMP 用備用字型畫，它的材質由 TMP 照這一份的參數做，一樣會收銳、加粗。
    /// </summary>
    static class TextMaterials
    {
        const float Sharpness = 0.4f;

        sealed class Entry
        {
            public TMP_FontAsset Font;
            public int Thickness;
            public Material Mat;
        }

        static readonly List<Entry> _made = new List<Entry>();

        /// <summary>這個字型、加這麼多粗的材質。排字時每一行叫一次（LabelRenderer.SetRows），平常不配置記憶體。</summary>
        internal static Material For(TMP_FontAsset font, int thickness)
        {
            var original = font.material;
            if (original == null) return original;
            for (int i = _made.Count - 1; i >= 0; i--)
            {
                var e = _made[i];
                // 字型被卸載了或材質被銷毀了：丟掉，要用到時重做
                if (e.Font == null || e.Mat == null)
                {
                    if (e.Mat != null) Object.Destroy(e.Mat);
                    _made.RemoveAt(i);
                    continue;
                }
                if (e.Font == font && e.Thickness == thickness) return e.Mat;
            }
            // DontUnloadUnusedAsset：換場景時遊戲會卸載沒人用的資源，這時標籤都還沒建，材質會被一起清掉
            var mat = new Material(original) { name = original.name + " (Item Quick Info)", hideFlags = HideFlags.DontUnloadUnusedAsset };
            mat.SetFloat(ShaderUtilities.ID_Sharpness, Sharpness);
            if (thickness != 0) mat.SetFloat(ShaderUtilities.ID_FaceDilate, mat.GetFloat(ShaderUtilities.ID_FaceDilate) + thickness * 0.01f);
            _made.Add(new Entry { Font = font, Thickness = thickness, Mat = mat });
            return mat;
        }

        /// <summary>mod 停用時收掉（標籤已經先銷毀，LabelRenderer.Reset）。</summary>
        internal static void Clear()
        {
            foreach (var e in _made)
                if (e.Mat != null) Object.Destroy(e.Mat);
            _made.Clear();
        }
    }
}
