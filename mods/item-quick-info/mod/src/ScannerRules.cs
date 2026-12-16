using System;

namespace ProbablyStolenItemQuickInfo
{
    /// <summary>
    /// 店裡擁有哪幾種掃描器（StoreScan.Scanners 掃全店清單得到，ReadContext.Scanners 一輪拿一次）。位元可以合起來。
    /// 水質檢測試紙（water_test_strip）不算（消耗品，一張只測一瓶）。
    /// </summary>
    [Flags]
    enum ScannerSet
    {
        None = 0,
        /// <summary>水質掃描器（aquascan）。</summary>
        AquaScan = 1,
        /// <summary>成分光譜儀（chem_scanner）。</summary>
        ChemScanner = 2,
        /// <summary>基因掃描器（gene_scanner）：有就算，不用開著。</summary>
        GeneScanner = 4,
        /// <summary>植物分析儀（plant_analyser）。</summary>
        PlantAnalyser = 8,
        All = AquaScan | ChemScanner | GeneScanner | PlantAnalyser,
    }

    /// <summary>
    /// 「掃描器」頁的四格「要求有＜工具＞」的判斷，不碰 Unity，離線測試也編這個檔：
    /// identifier 認是哪一種掃描器、每格管的資訊這一輪顯不顯示（一樣資訊只歸一格管）。
    /// 「擁有」怎麼算（全店清單、自己的、跳過鎖著的）在 StoreScan.Scanners；這裡只拿算好的 ScannerSet。
    /// 勾選沒開時一律照舊（不管 owned）：呼叫端（ReadContext.ScannersIf）在勾選沒開、或已經確定不用問時傳 None、不拿全店快照，
    /// 所以這些函式的結果在那種情況下不能看 owned。
    /// </summary>
    static class ScannerRules
    {
        /// <summary>四種工具的 identifier（遊戲 AmenitiesItemDirectory、MedsItemDirectory、HydroponicDirectory 登記的名稱）。</summary>
        internal const string AquaScanId = "aquascan", ChemScannerId = "chem_scanner", GeneScannerId = "gene_scanner", PlantAnalyserId = "plant_analyser";

        /// <summary>這個 identifier 是哪一種掃描器；不是（含水質檢測試紙、null）回 None。只比字串，全店清單裡大部分的物品到這裡就跳過。</summary>
        internal static ScannerSet KindOf(string identifier) => identifier switch
        {
            AquaScanId => ScannerSet.AquaScan,
            ChemScannerId => ScannerSet.ChemScanner,
            GeneScannerId => ScannerSet.GeneScanner,
            PlantAnalyserId => ScannerSet.PlantAnalyser,
            _ => ScannerSet.None,
        };

        /// <summary>
        /// 「要求有水質掃描器」滿足了嗎：擁有水質掃描器**或成分光譜儀**（兩台都列出每種液體的佔比，含礦物質）。
        /// </summary>
        static bool HasLiquidScanner(ScannerSet owned) => (owned & (ScannerSet.AquaScan | ScannerSet.ChemScanner)) != 0;

        /// <summary>
        /// 液體的成分看得到嗎（「要求有水質掃描器」那格）：沒勾一律看得到；勾著時要擁有水質掃描器或成分光譜儀。
        /// 管純度那行（單獨的容器、機器裡的液體）、淨水器的「已淨化完」、淨水器與蒸發器容器不空時的「缺水」（看不到時照會運作算）。
        /// 「要求有成分光譜儀」不管液體（只勾那格時液體照樣顯示）。
        /// </summary>
        internal static bool CompositionKnown(bool requireAquaScan, ScannerSet owned) => !requireAquaScan || HasLiquidScanner(owned);

        /// <summary>藥品純度那行（「要求有成分光譜儀」那格）：沒勾照舊；勾著時要擁有成分光譜儀，沒有時整行不寫。</summary>
        internal static bool DrugPurityShown(bool requireChemScanner, ScannerSet owned) =>
            !requireChemScanner || (owned & ScannerSet.ChemScanner) != 0;

        /// <summary>
        /// 水培礦物質範圍警告作不作用（兩格各管一半）：「水培礦物質範圍警告」開著，而且（「要求有植物分析儀」沒勾或擁有植物分析儀：種子的最佳養分濃度），
        /// 而且（「要求有水質掃描器」沒勾或擁有水質掃描器或成分光譜儀：水的礦物質比例）。不作用時當作那個設定關掉（沒有字、沒有 ⚠）。
        /// </summary>
        internal static bool MineralShown(bool warning, bool requirePlantAnalyser, bool requireAquaScan, ScannerSet owned) =>
            warning && (!requirePlantAnalyser || (owned & ScannerSet.PlantAnalyser) != 0) && CompositionKnown(requireAquaScan, owned);

        /// <summary>
        /// 基因那行要不要問有沒有基因掃描器：「要求有基因掃描器」勾著、選的是最佳或最差時才要（平均本來就不受影響）。
        /// 呼叫端照它決定要不要去拿全店快照。
        /// </summary>
        internal static bool GeneValueAsks(RatGeneValueMode mode, bool requireGeneScanner) => requireGeneScanner && mode != RatGeneValueMode.Average;

        /// <summary>
        /// 基因那行實際用哪個值（「要求有基因掃描器」那格）：勾了又沒有基因掃描器（有就算、不用開著）時，最佳、最差改用平均
        /// （提示框本來就寫的數字，和做法一樣）；選平均、沒勾、有基因掃描器時照設定。顏色照舊（RatRules.GeneColor 照實際寫的那個值算）。
        /// </summary>
        internal static RatGeneValueMode GeneValue(RatGeneValueMode mode, bool requireGeneScanner, ScannerSet owned) =>
            GeneValueAsks(mode, requireGeneScanner) && (owned & ScannerSet.GeneScanner) == 0 ? RatGeneValueMode.Average : mode;
    }
}
