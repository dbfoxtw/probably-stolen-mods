using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace ProbablyStolenExchangePreview
{
    // 攔截都用 [HarmonyPatch] 屬性：遊戲的 mod 載入器在 Init 之前就用自己的 Harmony（id 是 mod.dbfoxtw.exchange-preview）PatchAll。
    // Mono 版的遊戲方法各有自己的程式碼，MelonLoader 版那種「同一個原生位址只能掛一次」的限制沒有了，一個方法一個類別就好。
    // 目標用 typeof＋方法名：遊戲的掃描只檢查屬性的目標是不是 mod 載入器自己的類別，不算 reflection-external；
    // 目標不存在時 PatchAll 會丟例外、整個 mod 不能啟用，由 check 的「官方掃描」離線確認都找得到。
    // PatchAll 在 Init 之前，每個攔截先看 ExchangePreviewMod.Ready；攔截裡的例外都在各功能的方法裡接住，不丟回遊戲。

    /// <summary>垃圾桶提示：GameItemElement.GetTooltipBasic（private）之後，接在回傳的 RichTextBuilder 最後。</summary>
    [HarmonyPatch(typeof(GameItemElement), "GetTooltipBasic")]
    static class TooltipPatch
    {
        static void Postfix(GameItemElement __instance, RichTextBuilder __result)
        {
            if (ExchangePreviewMod.Ready) TrashTooltip.OnTooltip(__instance, __result);
        }
    }

    /// <summary>清單紅字：每次打開交易所清單都重算（聲望會變）。</summary>
    [HarmonyPatch(typeof(ExchangeUIManager), nameof(ExchangeUIManager.OpenPanel))]
    static class OpenPanelPatch
    {
        static void Postfix(ExchangeUIManager __instance)
        {
            if (ExchangePreviewMod.Ready) ExchangeListWarning.OnOpenPanel(__instance);
        }
    }

    /// <summary>
    /// 夜間報告：一筆交換成交的前後（收走的東西、產出、黑市聲望的變化）。100（Rev13）的交易所叫它；101 起的交易所改叫 TryAccept
    /// （下面的 TryAcceptPatch），但別的 mod 照樣直接叫 Accept（地下交易所加次），101 起的 Accept 裡面再叫 TryAccept，
    /// 所以兩個都攔，巢狀的只記最外層那一筆（NightReport.Enter／Exit 的深度）。
    /// 結算放在 Finalizer：原方法丟例外時後置不跑、Finalizer 照樣跑，深度才不會卡住。Finalizer 回傳 void，例外照原樣丟回遊戲。
    /// </summary>
    [HarmonyPatch(typeof(ExchangeBarter), nameof(ExchangeBarter.Accept))]
    static class AcceptPatch
    {
        // 排第一個跑：別的 mod 可能也掛前置、自己做完成交、銷毀用掉的東西再回傳 false（Stackable Keycards（可叠钥匙卡）1.0.8 以前掛在 Accept，
        // 1.0.9 起掛在 101 的 TryAccept，都沒設優先序）。我們的前置要在它之前看垃圾桶，那時東西還沒銷毀，收走的才記得對
        // 。Finalizer 不用排：前置回傳 false 只跳過原版，Finalizer 照樣跑。
        [HarmonyPriority(Priority.First)]
        static void Prefix(ExchangeBarter __instance)
        {
            if (ExchangePreviewMod.Ready) NightReport.Enter(__instance, null);
        }

        static void Finalizer()
        {
            if (ExchangePreviewMod.Ready) NightReport.Exit();
        }
    }

    /// <summary>
    /// 夜間報告：遊戲 101 起交易所每晚對每筆交換叫 TryAccept(bool)（101 兩輪、102 起一輪；成交才回傳 true，沒成交的也會叫、要丟掉，NightReport.Exit 看次數有沒有少）。
    /// 100（Rev13）沒有這個方法：不用 [HarmonyPatch] 屬性寫死目標（PatchAll 找不到目標會讓整個 mod 不能啟用），
    /// 改由 Prepare 回傳 false 讓遊戲略過這個攔截，有的話 TargetMethod 給目標（ExchangeReader.TryAcceptMethod，對遊戲自己的型別用 typeof 反射）。
    /// 參數用位置（__0）拿，不依賴參數名稱。前置排第一個、結算放在 Finalizer，理由同 AcceptPatch。
    /// </summary>
    [HarmonyPatch]
    static class TryAcceptPatch
    {
        static bool Prepare() => ExchangeReader.TryAcceptMethod != null;

        static MethodBase TargetMethod() => ExchangeReader.TryAcceptMethod;

        [HarmonyPriority(Priority.First)]
        static void Prefix(ExchangeBarter __instance, bool __0)
        {
            if (ExchangePreviewMod.Ready) NightReport.Enter(__instance, __0);
        }

        static void Finalizer()
        {
            if (ExchangePreviewMod.Ready) NightReport.Exit();
        }
    }

    /// <summary>夜間報告：產出放進垃圾桶的前後（放之前記下遊戲另外送的東西與垃圾桶已有的編號）。</summary>
    [HarmonyPatch(typeof(ExchangeManager), nameof(ExchangeManager.TransferBuffer))]
    static class TransferBufferPatch
    {
        static void Prefix()
        {
            if (ExchangePreviewMod.Ready) NightReport.TransferPrefix();
        }

        static void Postfix()
        {
            if (ExchangePreviewMod.Ready) NightReport.TransferPostfix();
        }
    }

    /// <summary>夜間報告：放不進垃圾桶、被銷毀的產出。GraphUtils 只有這一個多載，照樣寫出參數型別，遊戲加了多載也不會掛錯。</summary>
    [HarmonyPatch(typeof(GraphUtils), nameof(GraphUtils.DestroyIfUnplaced), typeof(GameItem), typeof(string))]
    static class DestroyIfUnplacedPatch
    {
        static void Prefix(GameItem __0)
        {
            if (ExchangePreviewMod.Ready) NightReport.DestroyIfUnplacedPrefix(__0);
        }
    }

    /// <summary>
    /// 夜間報告（顯示）：早上的報告（StartOfDayUIManager.ShowMorningReport，睡醒、與讀到早上還沒看過報告的存檔時呼叫）把 nightLogs 排成畫面之前，
    /// 插進交易所那一行；排好之後拿掉：遊戲 102-Rev2 起把 nightLogs 抄進 shownNightLogs、白天存檔時寫進存檔。
    /// 拿掉放在 Finalizer：原方法丟例外時也要拿，不然那一行留在 nightLogs 裡跟著進存檔。Finalizer 回傳 void，例外照原樣丟回遊戲。
    /// </summary>
    [HarmonyPatch(typeof(StartOfDayUIManager), nameof(StartOfDayUIManager.InitPanel))]
    static class InitPanelPatch
    {
        static void Prefix()
        {
            if (ExchangePreviewMod.Ready) NightReport.InitPanelPrefix();
        }

        static void Finalizer()
        {
            if (ExchangePreviewMod.Ready) NightReport.InitPanelFinalizer();
        }
    }

    /// <summary>
    /// 夜間報告（讀白天的存檔）：遊戲 102-Rev2 起讀完檔照存檔裡的 shownNightLogs 再畫一次早上的報告（StartOfDayUIManager.RestoreShownReport），
    /// 畫之前從資料檔補回交易所那一行、畫完拿掉。
    /// 102-Rev1 以前沒有這個方法與 shownNightLogs：不用 [HarmonyPatch] 屬性寫死目標，Prepare 回傳 false 讓遊戲略過這個攔截，
    /// 有的話 TargetMethod 給目標（NightReport.RestoreMethod，對遊戲自己的型別用 typeof 反射）。寫法與理由同 TryAcceptPatch；
    /// 拿掉放在 Finalizer，理由同 InitPanelPatch。
    /// </summary>
    [HarmonyPatch]
    static class RestoreShownReportPatch
    {
        static bool Prepare() => NightReport.RestoreMethod != null;

        static MethodBase TargetMethod() => NightReport.RestoreMethod;

        static void Prefix()
        {
            if (ExchangePreviewMod.Ready) NightReport.RestorePrefix();
        }

        static void Finalizer()
        {
            if (ExchangePreviewMod.Ready) NightReport.RestoreFinalizer();
        }
    }

    /// <summary>
    /// 結束一天的提醒：打開平板（InitUI）與切換勾選（OnToggled）都會呼叫 RefreshUI。
    /// 平板的框與服務列表是 private 欄位，用 Harmony 的 ___欄位名稱 參數拿（不用反射，不必宣告權限）。
    /// </summary>
    [HarmonyPatch(typeof(EndOfDayUIManager), nameof(EndOfDayUIManager.RefreshUI))]
    static class RefreshUIPatch
    {
        static void Postfix(EndOfDayTabletFrame ___frame, List<(StoreService service, TabletCheckbox checkbox)> ___rows)
        {
            if (ExchangePreviewMod.Ready) EndOfDayReminder.OnRefresh(___frame, ___rows);
        }
    }
}
