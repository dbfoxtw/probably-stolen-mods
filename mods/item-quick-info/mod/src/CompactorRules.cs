using System.Collections.Generic;
using System.Globalization;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 壓塊機收的六種材料，宣告順序就是資訊框裡那幾行由上往下的順序（固定照材料，不照格子位置）：
    /// 廢金屬、垃圾（廢料壓塊機）、電子元件（普通）、金屬螺絲（零件整理器）、線纜、3D列印耗材（繞線器）。也是 Strings.CompactorMaterials 的順序。
    /// </summary>
    enum CompactorMaterial { Scrap, Junk, Electronic, Screws, Wire, Filament }

    /// <summary>
    /// 三種壓塊機（101 的廢料客工具：廢料壓塊機、零件整理器、繞線器，遊戲 MaterialCompactorHelper.CreateTool）顯示裡面的壓塊。
    /// 不碰 Unity、不碰遊戲的型別（離線測試也編這個檔）：認壓塊機、壓塊是哪種材料、資訊框的行。從遊戲讀的那一半（機器視窗的格子）在 ItemReader.ReadCompactor。
    /// identifier 與 tag 全用字串寫（遊戲的常數在 101 才有的 MaterialCompactorHelper 裡，不碰它），離線測試核對拼法。
    /// </summary>
    static class CompactorRules
    {
        /// <summary>三種壓塊機的 identifier（MaterialCompactorHelper.TOOL_IDS）與它們都有的 tag（CreateTool 的 EnableTag）。</summary>
        internal const string ScrapCompactorId = "scrap_compactor", PartsOrganizerId = "parts_organizer", WireSpoolerId = "wire_spooler";
        internal const string ToolTag = "MATERIAL_COMPACTOR_TOOL_TAG";

        /// <summary>一種材料有幾種（CompactorMaterial 的個數）：ItemReader 重用的兩個計數陣列的長度。</summary>
        internal const int MaterialCount = 6;

        /// <summary>是不是三種壓塊機之一（只比 identifier；呼叫端另外看 ToolTag）。</summary>
        internal static bool IsToolId(string identifier) =>
            identifier == ScrapCompactorId || identifier == PartsOrganizerId || identifier == WireSpoolerId;

        /// <summary>
        /// 壓塊的 identifier → 哪種材料（MaterialCompactorHelper.KINDS 的 compactedId；和 MachineLogic.IsCompactedId 同一組）；不是壓塊回 -1。
        /// 呼叫端另外看 COMPACTED_MATERIAL_TAG（沒有 tag 的同名物品不算，和熔爐的 MaterialUnits 一樣）。
        /// </summary>
        internal static int MaterialOf(string compactedId) => compactedId switch
        {
            "compacted_scrap_metal" => (int)CompactorMaterial.Scrap,
            "compacted_junk" => (int)CompactorMaterial.Junk,
            "common_electronic_tray" => (int)CompactorMaterial.Electronic,
            "screw_box" => (int)CompactorMaterial.Screws,
            "wire_spool" => (int)CompactorMaterial.Wire,
            "filament_spool" => (int)CompactorMaterial.Filament,
            _ => -1,
        };

        /// <summary>
        /// 散裝材料的 identifier → 哪種材料（MaterialCompactorHelper.KINDS 的 materialId）；不是這六種回 -1。
        /// 壓塊機的格子也收散裝的同種材料（遊戲 IsStoredByTool 也收 materialId；在格子裡的壓塊上「拿出一件」時 TakeOneOut 放回同一格），決定 568 要寫出來。
        /// </summary>
        internal static int LooseOf(string materialId) => materialId switch
        {
            "scrap_metal" => (int)CompactorMaterial.Scrap,
            "junk" => (int)CompactorMaterial.Junk,
            "common_electronic" => (int)CompactorMaterial.Electronic,
            "nuts_metal" => (int)CompactorMaterial.Screws,
            "wire" => (int)CompactorMaterial.Wire,
            "printer_plastic" => (int)CompactorMaterial.Filament,
            _ => -1,
        };

        /// <summary>
        /// 資訊框的行：units[i]＝第 i 種材料的壓塊裡的件數加起來（每塊照遊戲 GetCount 夾 1～20），blocks[i]＝第 i 種有幾塊，
        /// loose[i]＝第 i 種散裝的物品有幾個（一個算 1 件，不看堆疊數量：照熔爐的件數與遊戲壓進壓塊時一個一件）。
        /// 有放的每種材料一行「短名 件數/塊數×20」（同一種兩塊合成一行：廢金屬 25/40），有散裝的在後面加「 +N」（廢金屬 25/40 +3）；
        /// 那種只有散裝、沒有壓塊時寫「廢金屬 +3」。照 CompactorMaterial 的順序、白字、沒有前綴、長短一樣。
        /// 壓塊與散裝都沒有時一行灰字「空」（現成的液量估計的「空」，info_estimate_empty；玩家的料斗讀的時候就跳過了，只放料斗也是「空」）；
        /// 格子裡只有認不得的東西（otherItems，照理放不進去）時不寫「空」、回 null（格子不是空的）。
        /// </summary>
        internal static List<Line> Lines(Strings s, int[] units, int[] blocks, int[] loose, bool otherItems)
        {
            var lines = new List<Line>(2);
            for (int i = 0; i < MaterialCount; i++)
            {
                if (blocks[i] <= 0 && loose[i] <= 0) continue;
                string text = s.CompactorMaterials[i];
                if (blocks[i] > 0)
                    text += " " + units[i].ToString(CultureInfo.InvariantCulture) + "/" + (blocks[i] * MachineLogic.CompactedMax).ToString(CultureInfo.InvariantCulture);
                if (loose[i] > 0) text += " +" + loose[i].ToString(CultureInfo.InvariantCulture);
                lines.Add(new Line(text, LineColor.White));
            }
            if (lines.Count > 0) return lines;
            if (otherItems) return null;
            lines.Add(new Line(s.Estimates[EmptyEstimate], LineColor.Grey));
            return lines;
        }

        /// <summary>「空」在 Strings.Estimates 的位置（液量估計的最後一段，info_estimate_empty）。</summary>
        internal const int EmptyEstimate = 6;
    }
}
