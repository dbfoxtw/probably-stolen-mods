using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ProbablyStolenItemQuickInfo
{
    // 1.4.0 的店內設定視窗才開始有攔截，寫法照視窗群組的 Patches.cs：
    // 攔截都用 [HarmonyPatch] 屬性，遊戲的 mod 載入器在 Init 之前就用自己的 Harmony（id 是 mod.dbfoxtw.item-quick-info）PatchAll。
    // 目標用 typeof＋方法名（遊戲的掃描只檢查屬性的目標是不是 mod 載入器自己的類別，不算 reflection-external）；目標不存在時 PatchAll 會丟例外、
    // 整個 mod 不能啟用，由根目錄 check 的「官方掃描」離線確認都找得到。PatchAll 在 Init 之前，設定視窗的每個攔截先看 ItemQuickInfoMod.Ready；
    // 攔截裡的例外都在 SettingsUI 的方法裡接住，不丟回遊戲。設定視窗、設定鈕、提示都沒開的時候，每個攔截只多一兩個判斷。
    // 全店快照另外攔物品進出儲存區的 8 個方法，決定 410 再加擁有權、反應爐升級樹選節點、反應爐升級 3 個，決定 414 加魚死亡 1 個
    // （檔案最後面），只把計數加 1；這 12 個找不到目標時略過、不讓 mod 啟用失敗。
    // 決定 678 加出門選背包的視窗 1 個（AfterhoursResponsePatch，接在設定視窗的 6 個後面）：照上面那 12 個的寫法，找不到目標時略過。

    static class Patches
    {
        /// <summary>預期掛上的方法數：下面每個類別一個方法（設定視窗 6 個＋出門選背包的視窗 1 個＋物品進出 8 個＋全店快照的其他變化 4 個）。</summary>
        internal const int Expected = 19;
        /// <summary>
        /// 其中出門選背包的視窗（ResponseList.CreateAfterhoursResponse）有幾個：找不到目標的略過，少了的話那個視窗裡的背包照遊戲不畫名稱
        /// （LogPatches 寫明）。
        /// </summary>
        internal const int ExpectedBackpack = 1;
        /// <summary>其中物品進出（UncheckedAccept、Expel）的有幾個：找不到目標的略過，少了的話快照的物品變動只能等超過上限才更新（ItemQuickInfoMod.LogPatches 寫明）。</summary>
        internal const int ExpectedMoves = 8;
        /// <summary>
        /// 其中全店快照的其他變化（擁有權、反應爐升級樹選節點、反應爐升級；魚死亡）有幾個：找不到目標的略過（Rev13 沒有反應爐升級樹），
        /// 少了的話那種變化只能等超過上限才更新（LogPatches 寫明）。
        /// </summary>
        internal const int ExpectedSnapshot = 4;
    }

    /// <summary>
    /// 遊戲的輸入處理器收按下的鍵（InputActionManager.Update 對每個處理器叫一次）：滑鼠在設定視窗、設定鈕、提示上時，滑鼠鍵不交給它們
    /// （SettingsUI.FilterPress）。遊戲找物品的射線會穿過它們，不擋的話點它們會點到、拖到底下的物品。
    /// </summary>
    [HarmonyPatch(typeof(InputActionHandler), nameof(InputActionHandler.UpdatePress))]
    static class InputPressPatch
    {
        static void Prefix(InputActionHandler __instance, ISet<KeyCode> keysPressed)
        {
            if (ItemQuickInfoMod.Ready) SettingsUI.FilterPress(__instance, keysPressed);
        }
    }

    /// <summary>
    /// 遊戲的輸入處理器收滾輪（InputActionManager.Update 對每個處理器叫一次；倉庫的捲動在 ItemMouseHandler.OnEventMouseScroll，
    /// 它的射線穿過設定視窗）：滑鼠在設定視窗上時跳過，滾輪只作用在視窗。
    /// 沒捲動也每幀叫（遊戲自己在方法裡才看 sqrMagnitude），所以先看滾輪量，沒捲動直接放行、不打射線。
    /// 參數名 scrollDelta 要和遊戲的一樣（Harmony 靠名字綁）。
    /// </summary>
    [HarmonyPatch(typeof(InputActionHandler), nameof(InputActionHandler.UpdateMouseScroll))]
    static class InputScrollPatch
    {
        static bool Prefix(Vector2 scrollDelta) =>
            !ItemQuickInfoMod.Ready || scrollDelta.sqrMagnitude == 0f || !SettingsUI.BlocksScroll();
    }

    /// <summary>丟垃圾鍵（StoreUIManager.TryTrashHoveredItem，private）：滑鼠在設定視窗上時跳過，不然它的射線穿過視窗、把底下的物品丟進垃圾桶。</summary>
    [HarmonyPatch(typeof(StoreUIManager), "TryTrashHoveredItem")]
    static class TrashPatch
    {
        static bool Prefix() => !ItemQuickInfoMod.Ready || !SettingsUI.BlocksTrash();
    }

    /// <summary>
    /// 遊戲的 Esc（StoreUIManager.ResolveEscape：依序取消確認框、選取、拖曳……，再關最上面的箱子視窗或紙張面板，都沒有就開暫停選單）：
    /// 只有這一幀的 Esc 被設定視窗的下拉選單用掉時跳過（回傳 true＝處理掉了）。其他照跑：關視窗在 CloseTopmostEscapeTarget 那一步。
    /// </summary>
    [HarmonyPatch(typeof(StoreUIManager), nameof(StoreUIManager.ResolveEscape))]
    static class ResolveEscapePatch
    {
        static bool Prefix(ref bool __result)
        {
            if (!ItemQuickInfoMod.Ready || !SettingsUI.ConsumeEscape()) return true;
            __result = true;
            return false;
        }
    }

    /// <summary>
    /// 遊戲關最上面的 Esc 目標（StoreUIManager.CloseTopmostEscapeTarget，private）：設定視窗開著而且在最上面就由本 mod 正式關掉、回傳 true，
    /// 原方法不跑（SettingsUI.CloseIfTopmost）；不然原方法會把視窗當最上面的紙張面板直接 SetActive(false)。
    /// Priority.Low：照視窗群組，排在一鍵關窗的 Prefix（預設 Normal，先把鎖住的箱子從 visibleWindows 暫時拿掉）後面。
    /// 視窗群組的群組清單也是 Low：兩個都比焦點編號，只有在最上面的那個會關。
    /// </summary>
    [HarmonyPatch(typeof(StoreUIManager), "CloseTopmostEscapeTarget")]
    static class CloseTopmostPatch
    {
        [HarmonyPriority(Priority.Low)]
        static bool Prefix(ref bool __result)
        {
            if (!ItemQuickInfoMod.Ready || !SettingsUI.CloseIfTopmost()) return true;
            __result = true;
            return false;
        }
    }

    /// <summary>
    /// 官方 UI 框架的 Esc（CustomUIManager.Update 每幀叫的 private 方法：關最後一個 closeOnEscape 的框架視窗）：設定視窗的下拉選單用掉 Esc、
    /// 或設定視窗在最上面時跳過；不在最上面時照跑，但跑的時候設定視窗的 closeOnEscape 暫時關掉、跑完開回來
    /// （SettingsUI.BeforeFrameworkEscape／AfterFrameworkEscape）：視窗只從 CloseTopmostEscapeTarget 那一步關，一個 Esc 只關一樣東西。
    /// </summary>
    [HarmonyPatch(typeof(CustomUIManager), "HandleEscape")]
    static class CustomUIEscapePatch
    {
        static bool Prefix() => !ItemQuickInfoMod.Ready || SettingsUI.BeforeFrameworkEscape();

        static void Postfix()
        {
            if (ItemQuickInfoMod.Ready) SettingsUI.AfterFrameworkEscape();
        }
    }

    /// <summary>
    /// 出門選背包的視窗的攔截目標：預期攔的 1 個（類別.方法），LogPatches 和實際掛上的比、寫出沒掛上的。
    /// 和下面 AfterhoursResponsePatch 一致（離線測試核對）。
    /// </summary>
    static class BackpackTarget
    {
        internal static string[] Names() => new[] { "ResponseList.CreateAfterhoursResponse" };

        /// <summary>找到的方法能不能攔：不是 null、是 static、回傳 StoreResponse（遊戲改了回傳型別就當作找不到）；不能就回 null（Prepare 略過）。</summary>
        internal static MethodBase Usable(MethodInfo m) => m != null && m.IsStatic && m.ReturnType == typeof(StoreResponse) ? m : null;
    }

    /// <summary>
    /// 出門選背包的視窗：遊戲 ResponseList.CreateAfterhoursResponse（public static、沒有參數、回 StoreResponse；101-Rev5、Rev6 整檔一樣）
    /// 建好選項之後，記下「選項物品 → 真正的背包」（BackpackChoices.Record），選項上畫背包取的名稱。
    /// 照物品進出那幾個的寫法（Prepare＋TargetMethod、型別在 Find 裡直接寫 typeof）：遊戲改了這個方法時找不到就略過、不讓 mod 啟用失敗
    /// （那個視窗照遊戲不畫背包的名稱，LogPatches 寫明）。回傳值用 object 接（__result 照名字綁回傳值，型別不同也綁得上），在 try 裡才轉型。
    /// 不能讓遊戲建視窗失敗：Record 自己接住例外，這裡再包一層。
    /// </summary>
    [HarmonyPatch]
    static class AfterhoursResponsePatch
    {
        static MethodBase Find() => BackpackTarget.Usable(AccessTools.DeclaredMethod(typeof(ResponseList), "CreateAfterhoursResponse", new Type[0]));
        static bool Prepare() { try { return Find() != null; } catch (Exception) { return false; } }
        static MethodBase TargetMethod() => Find();

        static void Postfix(object __result)
        {
            try
            {
                if (ItemQuickInfoMod.Ready) BackpackChoices.Record(__result as StoreResponse);
            }
            catch (Exception) { /* 不能讓遊戲出門的視窗出錯：對應不到就不畫名稱 */ }
        }
    }

    /// <summary>
    /// 物品進出儲存區的計數：下面 8 個攔截在 UncheckedAccept／Expel 成功時加 1，全店快照（StoreSnapshot）看它和建的時候
    /// 一不一樣，搬東西下一輪（0.25 秒內）就重建。只會一直加、比的是相不相等，int 溢位繞回去也沒關係（C# 預設不檢查溢位，不會丟例外）。
    /// 靜態欄位沒有初始值（沒有靜態建構式，照 Perf 的寫法）。
    /// </summary>
    static class ItemMoves
    {
        internal static int Count;
    }

    // 物品進出儲存區：基底 GameInventory 的 UncheckedAccept(GameItem)、Expel(GameItem) 是 abstract，
    // 遊戲裡的四個儲存區類別各自 override（public override bool），所以每個各攔一次、一共 8 個。只在 __result 是 true（真的放進去、拿出來）時加 1：
    // 不配置、不碰 Unity、不可能丟例外，也不看 ItemQuickInfoMod.Ready（PatchAll 在 Init 之前，讀檔時的進出照樣數，沒有壞處）。玩家的版本也跑。
    // 目標用 Prepare＋TargetMethod 找、找不到就略過（Prepare 傳回 false；寫法同繁中 mod 的 TextAnimatorPatch）：寫在屬性上的話，
    // 遊戲更新改了其中一個（改名、改簽名、拿掉 override）PatchAll 就會丟例外、整個 mod 不能啟用；這 8 個本來就有快照超過上限（10 秒）重建的退路，
    // 不該因為它們讓 mod 失效。略過了哪幾個由 ItemQuickInfoMod.LogPatches 寫進 log。
    // 找法是 AccessTools 對 Assembly-CSharp 的型別（不算 reflection-external），型別要在每個類別的 Find 裡直接寫 typeof：遊戲的掃描看呼叫的地方，
    // 型別從參數傳進來會被當成「computed type」算 reflection-external。只找那個類別自己宣告的（DeclaredMethod：拿掉 override 時
    // 不會找到基底的 abstract 方法、patch 失敗），參數是一個 GameItem，回傳 bool（postfix 的 __result 才綁得上；MoveTarget.Usable 看）。

    static class MoveTarget
    {
        /// <summary>預期攔的 8 個（類別.方法），LogPatches 和實際掛上的比、寫出沒掛上的。和下面 8 個 patch 類別一致（離線測試核對）。</summary>
        internal static string[] Names() => new[]
        {
            "GameGridInventory.UncheckedAccept", "GameGridInventory.Expel",
            "GameSlotInventory.UncheckedAccept", "GameSlotInventory.Expel",
            "GameGridScrollableInventory.UncheckedAccept", "GameGridScrollableInventory.Expel",
            "GameCharacterRaidInventory.UncheckedAccept", "GameCharacterRaidInventory.Expel",
        };

        /// <summary>找到的方法能不能攔：不是 null、不是 abstract、回傳 bool；不能就回 null（Prepare 略過）。</summary>
        internal static MethodBase Usable(MethodInfo m) => m != null && !m.IsAbstract && m.ReturnType == typeof(bool) ? m : null;
    }

    // 每個類別：Find 的例外（類別本身不見時，載入型別的例外在 JIT Find 的時候丟出來）由 Prepare 的 try 接住、略過（同 TextAnimatorPatch）

    [HarmonyPatch]
    static class GridAcceptPatch
    {
        static MethodBase Find() => MoveTarget.Usable(AccessTools.DeclaredMethod(typeof(GameGridInventory), "UncheckedAccept", new[] { typeof(GameItem) }));
        static bool Prepare() { try { return Find() != null; } catch (Exception) { return false; } }
        static MethodBase TargetMethod() => Find();
        static void Postfix(bool __result) { if (__result) ItemMoves.Count++; }
    }

    [HarmonyPatch]
    static class GridExpelPatch
    {
        static MethodBase Find() => MoveTarget.Usable(AccessTools.DeclaredMethod(typeof(GameGridInventory), "Expel", new[] { typeof(GameItem) }));
        static bool Prepare() { try { return Find() != null; } catch (Exception) { return false; } }
        static MethodBase TargetMethod() => Find();
        static void Postfix(bool __result) { if (__result) ItemMoves.Count++; }
    }

    [HarmonyPatch]
    static class SlotAcceptPatch
    {
        static MethodBase Find() => MoveTarget.Usable(AccessTools.DeclaredMethod(typeof(GameSlotInventory), "UncheckedAccept", new[] { typeof(GameItem) }));
        static bool Prepare() { try { return Find() != null; } catch (Exception) { return false; } }
        static MethodBase TargetMethod() => Find();
        static void Postfix(bool __result) { if (__result) ItemMoves.Count++; }
    }

    [HarmonyPatch]
    static class SlotExpelPatch
    {
        static MethodBase Find() => MoveTarget.Usable(AccessTools.DeclaredMethod(typeof(GameSlotInventory), "Expel", new[] { typeof(GameItem) }));
        static bool Prepare() { try { return Find() != null; } catch (Exception) { return false; } }
        static MethodBase TargetMethod() => Find();
        static void Postfix(bool __result) { if (__result) ItemMoves.Count++; }
    }

    [HarmonyPatch]
    static class ScrollableAcceptPatch
    {
        static MethodBase Find() => MoveTarget.Usable(AccessTools.DeclaredMethod(typeof(GameGridScrollableInventory), "UncheckedAccept", new[] { typeof(GameItem) }));
        static bool Prepare() { try { return Find() != null; } catch (Exception) { return false; } }
        static MethodBase TargetMethod() => Find();
        static void Postfix(bool __result) { if (__result) ItemMoves.Count++; }
    }

    [HarmonyPatch]
    static class ScrollableExpelPatch
    {
        static MethodBase Find() => MoveTarget.Usable(AccessTools.DeclaredMethod(typeof(GameGridScrollableInventory), "Expel", new[] { typeof(GameItem) }));
        static bool Prepare() { try { return Find() != null; } catch (Exception) { return false; } }
        static MethodBase TargetMethod() => Find();
        static void Postfix(bool __result) { if (__result) ItemMoves.Count++; }
    }

    [HarmonyPatch]
    static class RaidAcceptPatch
    {
        static MethodBase Find() => MoveTarget.Usable(AccessTools.DeclaredMethod(typeof(GameCharacterRaidInventory), "UncheckedAccept", new[] { typeof(GameItem) }));
        static bool Prepare() { try { return Find() != null; } catch (Exception) { return false; } }
        static MethodBase TargetMethod() => Find();
        static void Postfix(bool __result) { if (__result) ItemMoves.Count++; }
    }

    [HarmonyPatch]
    static class RaidExpelPatch
    {
        static MethodBase Find() => MoveTarget.Usable(AccessTools.DeclaredMethod(typeof(GameCharacterRaidInventory), "Expel", new[] { typeof(GameItem) }));
        static bool Prepare() { try { return Find() != null; } catch (Exception) { return false; } }
        static MethodBase TargetMethod() => Find();
        static void Postfix(bool __result) { if (__result) ItemMoves.Count++; }
    }

    /// <summary>
    /// 全店快照的其他變化的計數：擁有權（Owned）、反應爐（Reactor：升級樹選了節點、反應爐升級）、魚死亡（Fish）。
    /// 和 ItemMoves 一樣只會一直加、比的是和快照建的時候相不相等（int 溢位繞回去也沒關係）；靜態欄位沒有初始值（沒有靜態建構式）。
    /// </summary>
    static class StoreChanges
    {
        internal static int Owned;
        internal static int Reactor;
        internal static int Fish;
    }

    // 全店快照的其他變化：寫法照上面物品進出的 8 個（Prepare＋TargetMethod、找不到就略過、型別在 Find 裡直接寫 typeof）。
    // 玩家的版本也跑；不配置、不碰 Unity、不丟例外。
    // - 擁有權：全遊戲只有 GeneralHelper.SetItemOwned 改 IS_OWNED_TAG（Rev16／Rev13 都在 GeneralHelper.cs:188）。買賣、偷來的東西都經過它，
    //   新建物品、選單選項也會叫，所以 prefix 只在物品在儲存區裡、狀態真的會變時算一次（SnapshotRule.CountsOwnership）。
    // - 反應爐升級樹選節點：ReactorUpgradeGraph.Spend（Rev16 ReactorUpgradeGraph.cs:305，回傳 bool；Rev13 沒有這個類別，
    //   Find 在 JIT 時丟型別載入的例外、由 Prepare 的 try 接住、略過）。postfix 只在 __result 是 true 時算。
    // - 反應爐升級：ReactorHelper.Upgrade（Rev16 470、Rev13 276，public static void）：改造者天賦有 20% 不消耗材料（StartingPerkContent.cs:406-411），
    //   那時沒有物品進出，補這一個。升級失敗（CanUpgrade 不成立）時也算一次，只是多重建一次快照。
    // - 魚死亡：AquacultureHelper.OnFishDead（Rev16 AquacultureHelper.cs:834，public static void；Rev13 的 AquacultureHelper 逐字一樣）。
    //   白天用刀殺缸裡的電鰻（OnBladeUsed → OnFishDead）只改標記、魚留在原格，沒有物品進出：不攔的話電池的今晚充電、靠牠供電的機器缺電的 ⚠
    //   最多晚 10 秒。晚上缸裡死亡（TickTank）、缸外過夜、自動屠宰機、飼料分配器也會叫，多重建一次而已。prefix 只在物品在儲存區裡、
    //   呼叫前還沒死時算一次（SnapshotRule.CountsFishDeath；遊戲自己也是還沒死才改）。
    // 參數照位置綁（__0、__1），不照名字：遊戲改了參數名時照名字綁不上，會讓整個 PatchAll 丟例外（官方格式寫法.md「不宣告權限」）。

    static class SnapshotTarget
    {
        /// <summary>預期攔的 4 個（類別.方法），LogPatches 和實際掛上的比、寫出沒掛上的。和下面 4 個 patch 類別一致（離線測試核對）。</summary>
        internal static string[] Names() => new[] { "GeneralHelper.SetItemOwned", "ReactorUpgradeGraph.Spend", "ReactorHelper.Upgrade", "AquacultureHelper.OnFishDead" };

        /// <summary>找到的方法能不能攔：不是 null、是 static、回傳型別對（postfix 的 __result 才綁得上）；不能就回 null（Prepare 略過）。</summary>
        internal static MethodBase Usable(MethodInfo m, Type returns) => m != null && m.IsStatic && m.ReturnType == returns ? m : null;
    }

    [HarmonyPatch]
    static class OwnedPatch
    {
        static MethodBase Find() =>
            SnapshotTarget.Usable(AccessTools.DeclaredMethod(typeof(GeneralHelper), "SetItemOwned", new[] { typeof(GameItem), typeof(bool) }), typeof(void));
        static bool Prepare() { try { return Find() != null; } catch (Exception) { return false; } }
        static MethodBase TargetMethod() => Find();

        static void Prefix(GameItem __0, bool __1)
        {
            try
            {
                if (__0 != null && SnapshotRule.CountsOwnership(__0.parentInventory != null, __0.IsTag(GeneralHelper.IS_OWNED_TAG), __1)) StoreChanges.Owned++;
            }
            catch (Exception) { /* 不能讓遊戲設擁有權失敗：讀不到就不算（靠 10 秒的上限） */ }
        }
    }

    [HarmonyPatch]
    static class ReactorSpendPatch
    {
        static MethodBase Find() =>
            SnapshotTarget.Usable(AccessTools.DeclaredMethod(typeof(ReactorUpgradeGraph), "Spend", new[] { typeof(GameItem), typeof(ReactorUpgradeGraph.Node) }), typeof(bool));
        static bool Prepare() { try { return Find() != null; } catch (Exception) { return false; } }
        static MethodBase TargetMethod() => Find();
        static void Postfix(bool __result) { if (__result) StoreChanges.Reactor++; }
    }

    [HarmonyPatch]
    static class ReactorUpgradePatch
    {
        static MethodBase Find() =>
            SnapshotTarget.Usable(AccessTools.DeclaredMethod(typeof(ReactorHelper), "Upgrade", new[] { typeof(GameItem), typeof(GameItem) }), typeof(void));
        static bool Prepare() { try { return Find() != null; } catch (Exception) { return false; } }
        static MethodBase TargetMethod() => Find();
        static void Postfix() => StoreChanges.Reactor++;
    }

    [HarmonyPatch]
    static class FishDeadPatch
    {
        static MethodBase Find() =>
            SnapshotTarget.Usable(AccessTools.DeclaredMethod(typeof(AquacultureHelper), "OnFishDead", new[] { typeof(GameItem) }), typeof(void));
        static bool Prepare() { try { return Find() != null; } catch (Exception) { return false; } }
        static MethodBase TargetMethod() => Find();

        static void Prefix(GameItem __0)
        {
            try
            {
                if (__0 != null && SnapshotRule.CountsFishDeath(__0.parentInventory != null, AquacultureHelper.IsDead(__0))) StoreChanges.Fish++;
            }
            catch (Exception) { /* 不能讓遊戲的殺魚失敗：讀不到就不算（靠 10 秒的上限） */ }
        }
    }
}
