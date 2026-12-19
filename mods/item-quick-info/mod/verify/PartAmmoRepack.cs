using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ProbablyStolenItemQuickInfo.Verify
{
    /// <summary>
    /// 彈藥復裝機與再包裝機：挑下一發與缺哪一樣（照遊戲 AmmoPressHelper.TryFindRound 的順序、第一個可用的彈頭、
    /// 不用底火的榴彈、好幾件火藥的次數加起來、口徑不合、別人的與剩 0 次的跳過、料斗不算）、彈藥天數（材料全部用完要幾晚的模擬：在裝一發、今晚開始、
    /// 火藥／彈殼／底火誰先用完、口徑、格子順序、一次性的零件、99+）、清洗天數、兩行的字（剩 1 天也寫）、缺電一行在最上面與第二行原因、
    /// 第 49 輪 C5 的五種情況、缺料卻會清洗的晚上照扣電與 ⚠／💤、空機器、再包裝機的沒有贓物與空機器、贓物身上的綠字（邊數最多 4、升級、兩台加起來、
    /// 夾在熱度以下、別人的、只走再包裝機那一格、再包裝機今晚不跑）與放不下時綠字再拆一行、行的字與順序、9 種語言的字，
    /// 和碰 Unity 那一半的原始碼。預期值自己寫，不從被測的程式算。
    /// </summary>
    static partial class Program
    {
        static void PartAmmoRepack()
        {
            AmmoRoundPick();
            AmmoDecide();
            AmmoDays();
            AmmoCleaning();
            AmmoPowerAndIcons();
            AmmoTonightCases();
            RepackagerReason();
            HeatDrops();
            HeatLines();
            HeatTailSplit();
            AmmoRepackWords();
            AmmoRepackSource();
        }

        /// <summary>
        /// 一件零件（AmmoPart）：預設是自己的、剩 10 次、口徑 22、要底火、一發 2 次火藥、功 20、有形狀在 (x, y)、用過彈殼有清洗後的 id、每次 5。
        /// </summary>
        static AmmoPart AP(string kind, int uses = 10, bool owned = true, int caliber = 22, bool noPrimer = false, int powder = 2, int work = 20,
            int x = 0, int y = 0, bool single = false, bool component = true, bool cleanId = true, int cleanWork = 5, bool shape = true, bool ammoId = true) =>
            new AmmoPart
            {
                Component = component, Kind = kind, Owned = owned, Single = single, UseCount = uses, Caliber = caliber, NoPrimer = noPrimer,
                PowderUses = powder, Work = work, HasCleanId = cleanId, CleanWork = cleanWork, HasShape = shape, MinX = x, MinY = y, HasAmmoId = ammoId,
            };

        /// <summary>料斗在格子裡的樣子：沒有 RELOAD_COMPONENT_TAG（不是零件）、種類字串是空的。</summary>
        static AmmoPart HopperPart(bool shape, int x, int y) => AP("", component: false, shape: shape, x: x, y: y);

        const string Proj = MachineLogic.AmmoProjectile, Powd = MachineLogic.AmmoPowder, Cas = MachineLogic.AmmoCasing, Prim = MachineLogic.AmmoPrimer, Used = MachineLogic.AmmoUsedCasing;

        static List<AmmoPart> L(params AmmoPart[] parts) => parts.ToList();

        /// <summary>挑下一發（照 TryFindRound）：回傳原因與那一發的功。</summary>
        static (Reason, int) Pick(List<AmmoPart> proj, List<AmmoPart> powder, List<AmmoPart> casing, List<AmmoPart> primer)
        {
            var r = MachineLogic.AmmoShortage(proj, powder, casing, primer, out int work);
            return (r, work);
        }

        /// <summary>
        /// 決定 576：火藥 0 → 缺火藥（彈頭格空的也是）；沒有可用的彈頭 → 缺彈頭；第一個可用的彈頭卡在底火 → 火藥次數 → 彈殼的順序；
        /// 有一發開得了就沒有原因、功是那一發的。
        /// </summary>
        static void AmmoRoundPick()
        {
            var ok = (Reason.None, 20);
            Eq(Pick(L(), L(), L(), L()), (Reason.NoPowder, 0), "全空：缺火藥（遊戲先看火藥）");
            Eq(Pick(L(AP(Proj)), L(), L(AP(Cas)), L(AP(Prim))), (Reason.NoPowder, 0), "沒有火藥：缺火藥");
            Eq(Pick(L(), L(AP(Powd)), L(AP(Cas)), L(AP(Prim))), (Reason.NoProjectile, 0), "有火藥、沒有彈頭：缺彈頭");
            Eq(Pick(L(AP(Proj)), L(AP(Powd)), L(AP(Cas)), L(AP(Prim))), ok, "四樣都有：開得了，功 20");
            Eq(Pick(L(AP(Proj)), L(AP(Powd)), L(AP(Cas)), L()), (Reason.NoPrimer, 0), "要底火、沒底火：缺底火");
            Eq(Pick(L(AP(Proj)), L(AP(Powd)), L(), L(AP(Prim))), (Reason.NoCasing, 0), "沒有彈殼：缺彈殼");
            Eq(Pick(L(AP(Proj, caliber: 10)), L(AP(Powd)), L(AP(Cas, caliber: 22)), L(AP(Prim))), (Reason.NoCasing, 0), "彈殼口徑不合：缺彈殼");
            Eq(Pick(L(AP(Proj, caliber: -1)), L(AP(Powd)), L(AP(Cas, caliber: 12)), L(AP(Prim))), ok, "彈頭口徑小於 0：哪種彈殼都行（FindComponent 的 caliber < 0）");
            Eq(Pick(L(AP(Proj, caliber: 22)), L(AP(Powd)), L(AP(Cas, caliber: 10), AP(Cas, caliber: 22)), L(AP(Prim))), ok, "第二件彈殼口徑對：開得了");
            // 不用底火的榴彈（RELOAD_PROJECTILE_NO_PRIMER_TAG）
            Eq(Pick(L(AP(Proj, noPrimer: true, work: 80)), L(AP(Powd, uses: 4)), L(AP(Cas)), L()), (Reason.None, 80), "榴彈不用底火：沒底火也開得了，功 80");
            Eq(Pick(L(AP(Proj, noPrimer: true)), L(AP(Powd)), L(), L()), (Reason.NoCasing, 0), "榴彈沒底火、沒彈殼：缺彈殼（不寫缺底火）");
            // 火藥的次數：好幾件加起來，比這種彈頭一發要的（GetPowderUses，最少 1）
            Eq(Pick(L(AP(Proj, powder: 4)), L(AP(Powd, uses: 2), AP(Powd, uses: 2)), L(AP(Cas)), L(AP(Prim))), (Reason.None, 20), "兩件火藥 2＋2＝4、一發要 4：開得了");
            Eq(Pick(L(AP(Proj, powder: 5)), L(AP(Powd, uses: 2), AP(Powd, uses: 2)), L(AP(Cas)), L(AP(Prim))), (Reason.NoPowder, 0), "2＋2＝4、一發要 5：缺火藥（次數不夠算缺火藥）");
            Eq(Pick(L(AP(Proj, powder: 0)), L(AP(Powd, uses: 1)), L(AP(Cas)), L(AP(Prim))), ok, "一發要 0 次：當 1 次（GetPowderUses 最少 1）");
            Eq(Pick(L(AP(Proj, powder: 2)), L(AP(Powd, uses: 0, single: true)), L(AP(Cas)), L(AP(Prim))), (Reason.NoPowder, 0), "一次性的火藥算 1 次：要 2 次不夠");
            Eq(Pick(L(AP(Proj, powder: 1)), L(AP(Powd, uses: 0, single: true)), L(AP(Cas)), L(AP(Prim))), ok, "一次性的火藥算 1 次（不看 CURRENT_USE_COUNT_INT）：要 1 次夠");
            // 跳過的：別人的、剩 0 次的、不是零件（料斗）、種類不對
            Eq(Pick(L(AP(Proj, owned: false)), L(AP(Powd)), L(AP(Cas)), L(AP(Prim))), (Reason.NoProjectile, 0), "別人的彈頭不算：缺彈頭");
            Eq(Pick(L(AP(Proj, uses: 0)), L(AP(Powd)), L(AP(Cas)), L(AP(Prim))), (Reason.NoProjectile, 0), "剩 0 次的彈頭不算：缺彈頭");
            Eq(Pick(L(AP(Proj, component: false)), L(AP(Powd)), L(AP(Cas)), L(AP(Prim))), (Reason.NoProjectile, 0), "料斗（沒有 RELOAD_COMPONENT_TAG）不算：缺彈頭");
            Eq(Pick(L(AP(Cas)), L(AP(Powd)), L(AP(Cas)), L(AP(Prim))), (Reason.NoProjectile, 0), "彈頭格裡的不是彈頭（種類不對）：缺彈頭");
            Eq(Pick(L(AP(Proj)), L(AP(Powd, owned: false)), L(AP(Cas)), L(AP(Prim))), (Reason.NoPowder, 0), "別人的火藥不算：缺火藥");
            Eq(Pick(L(AP(Proj)), L(AP(Powd, uses: 0), AP(Powd, component: false)), L(AP(Cas)), L(AP(Prim))), (Reason.NoPowder, 0), "剩 0 次的火藥、料斗都不算：缺火藥");
            Eq(Pick(L(AP(Proj)), L(AP(Powd)), L(AP(Cas, owned: false)), L(AP(Prim))), (Reason.NoCasing, 0), "別人的彈殼不算：缺彈殼");
            Eq(Pick(L(AP(Proj)), L(AP(Powd)), L(AP(Cas, uses: 0)), L(AP(Prim))), (Reason.NoCasing, 0), "剩 0 次的彈殼不算：缺彈殼");
            Eq(Pick(L(AP(Proj)), L(AP(Powd)), L(AP(Cas)), L(AP(Prim, owned: false))), (Reason.NoPrimer, 0), "別人的底火不算：缺底火");
            Eq(Pick(L(AP(Proj)), L(AP(Powd)), L(AP(Cas)), L(AP(Prim, uses: 0), AP(Prim, component: false))), (Reason.NoPrimer, 0), "剩 0 次的底火、料斗都不算：缺底火");
            Eq(Pick(L(AP(Proj, owned: false), AP(Proj, x: 1, work: 30)), L(AP(Powd)), L(AP(Cas)), L(AP(Prim))), (Reason.None, 30), "別人的彈頭跳過、下一件開得了：功是那一件的");
            // 同一件彈頭卡在好幾樣：底火 → 火藥 → 彈殼
            Eq(Pick(L(AP(Proj, powder: 9)), L(AP(Powd, uses: 1)), L(), L()), (Reason.NoPrimer, 0), "底火、火藥次數、彈殼都缺：先寫缺底火");
            Eq(Pick(L(AP(Proj, powder: 9)), L(AP(Powd, uses: 1)), L(), L(AP(Prim))), (Reason.NoPowder, 0), "火藥次數、彈殼都缺：先寫缺火藥");
            // 第一個可用的彈頭的原因（格子順序：先 minY 再 minX）
            var primerFirst = L(AP(Proj, noPrimer: true, caliber: 25, x: 1, y: 0), AP(Proj, caliber: 22, x: 0, y: 0));
            Eq(Pick(primerFirst, L(AP(Powd)), L(AP(Cas, caliber: 22)), L()), (Reason.NoPrimer, 0),
                "(0,0) 要底火、(1,0) 榴彈缺 25mm 彈殼：照格子順序寫第一件的缺底火（清單的順序不算）");
            var grenadeFirst = L(AP(Proj, caliber: 22, x: 0, y: 1), AP(Proj, noPrimer: true, caliber: 25, x: 3, y: 0));
            Eq(Pick(grenadeFirst, L(AP(Powd)), L(AP(Cas, caliber: 22)), L()), (Reason.NoCasing, 0), "(3,0) 在 (0,1) 前面（先比 minY）：寫榴彈的缺彈殼");
            Eq(Pick(L(AP(Proj, x: 2, work: 40), AP(Proj, x: 1, work: 30)), L(AP(Powd)), L(AP(Cas)), L(AP(Prim))), (Reason.None, 30),
                "兩件都開得了：挑格子順序第一件（(1,0) 的功 30）");
            Eq(Pick(L(AP(Proj, x: 0, powder: 11), AP(Proj, x: 1, work: 34)), L(AP(Powd)), L(AP(Cas)), L(AP(Prim))), (Reason.None, 34),
                "第一件火藥次數不夠、第二件開得了：沒有原因，功是第二件的");
            Eq(Pick(L(AP(Proj, work: 0)), L(AP(Powd)), L(AP(Cas)), L(AP(Prim))), (Reason.None, 1), "功 0：開始時當 1（StartRound 的 Mathf.Max(1, …)）");
            // 格子順序：穩定的插入排序，形狀是 null 的不動
            var order = L(AP(Proj, x: 2, y: 1, work: 1), AP(Proj, x: 0, y: 1, work: 2), AP(Proj, x: 5, y: 0, work: 3), AP(Proj, x: 0, y: 0, work: 4));
            MachineLogic.AmmoGridOrder(order);
            Eq(string.Join(",", order.Select(p => p.Work)), "4,3,2,1", "格子順序：(0,0)、(5,0)、(0,1)、(2,1)");
            var noShape = L(AP(Proj, shape: false, work: 1), AP(Proj, shape: false, work: 2));
            MachineLogic.AmmoGridOrder(noShape);
            Eq(string.Join(",", noShape.Select(p => p.Work)), "1,2", "沒有形狀的彼此比不出來：照原本的順序");
            var mixed = L(AP(Proj, shape: false, work: 1), AP(Proj, x: 3, y: 1, work: 2), AP(Proj, shape: false, work: 3), AP(Proj, x: 0, y: 0, work: 4));
            MachineLogic.AmmoGridOrder(mixed);
            Eq(string.Join(",", mixed.Select(p => p.Work)), "4,2,1,3", "有形狀的照 (minY, minX) 排在前、沒有形狀的在後（全序，排序不會卡在比不出來的那件）");
            // 全序：反對稱、遞移（2026-12-13 只讀審查後）
            var samples = new[] { AP(Proj, x: 0, y: 0), AP(Proj, x: 1, y: 0), AP(Proj, x: 0, y: 1), AP(Proj, shape: false), HopperPart(true, 2, 2) };
            foreach (var a in samples)
                foreach (var b in samples)
                {
                    Eq(Math.Sign(MachineLogic.AmmoCompare(a, b)), -Math.Sign(MachineLogic.AmmoCompare(b, a)), "AmmoCompare 反對稱");
                    foreach (var c in samples)
                        if (MachineLogic.AmmoCompare(a, b) <= 0 && MachineLogic.AmmoCompare(b, c) <= 0)
                            Check(MachineLogic.AmmoCompare(a, c) <= 0, "AmmoCompare 遞移");
                }
            // 料斗夾在兩件彈頭中間（料斗放得進機器的格子）：遊戲 InGridOrder 整格一起排，(0,0) 的彈頭排在最前面
            // childItems 的順序：P1 在 y=2（口徑不合）、料斗、P2 在 y=0（要底火、沒底火）→ 遊戲先看 P2：缺底火
            Eq(Pick(L(AP(Proj, caliber: 10, x: 0, y: 2), HopperPart(false, 0, 0), AP(Proj, x: 0, y: 0)), L(AP(Powd)), L(AP(Cas, caliber: 22)), L()), (Reason.NoPrimer, 0),
                "料斗（沒有形狀）夾在中間：照格子順序寫 (0,0) 那件的缺底火，不是 (0,2) 的缺彈殼");
            Eq(Pick(L(AP(Proj, caliber: 10, x: 0, y: 2), HopperPart(true, 1, 1), AP(Proj, x: 0, y: 0)), L(AP(Powd)), L(AP(Cas, caliber: 22)), L()), (Reason.NoPrimer, 0),
                "料斗（有形狀，在 (1,1)）夾在中間：一樣寫 (0,0) 那件的缺底火");
            Eq(Pick(L(AP(Proj, work: 60, x: 0, y: 2), HopperPart(false, 0, 0), AP(Proj, work: 30, x: 0, y: 0)), L(AP(Powd)), L(AP(Cas)), L(AP(Prim))), (Reason.None, 30),
                "料斗夾在中間、兩件都開得了：今晚開始的是 (0,0) 那件（功 30，剩幾天照它算）");
            // 子彈的 id 是空的彈頭（遊戲 TryFindRound 的 text.Length != 0）：永遠做不成一發，當作不是可用的彈頭
            Eq(Pick(L(AP(Proj, ammoId: false)), L(AP(Powd)), L(AP(Cas)), L(AP(Prim))), (Reason.NoProjectile, 0), "只有子彈 id 空的彈頭：缺彈頭");
            Eq(Pick(L(AP(Proj, ammoId: false, x: 0), AP(Proj, x: 1, work: 34)), L(AP(Powd)), L(AP(Cas)), L(AP(Prim))), (Reason.None, 34), "子彈 id 空的跳過、下一件開得了");
            Eq(Pick(L(AP(Proj, ammoId: false, x: 0), AP(Proj, x: 1, caliber: 10, noPrimer: true)), L(AP(Powd)), L(AP(Cas, caliber: 22)), L()), (Reason.NoCasing, 0),
                "子彈 id 空的不算第一件（它要底火也不寫缺底火）：寫下一件的缺彈殼");
            Check(MachineLogic.IsAmmoShortage(Reason.NoProjectile) && MachineLogic.IsAmmoShortage(Reason.NoPowder) && MachineLogic.IsAmmoShortage(Reason.NoCasing)
                && MachineLogic.IsAmmoShortage(Reason.NoPrimer) && !MachineLogic.IsAmmoShortage(Reason.NoPower) && !MachineLogic.IsAmmoShortage(Reason.NoInput)
                && !MachineLogic.IsAmmoShortage(Reason.NoStolen), "四種缺料是彈藥復裝機的原因，其他不是");
        }

        /// <summary>原因與進度：在裝一發時沒有原因、寫剩幾天；不然缺哪一樣，或今晚開始；原因優先於缺電。</summary>
        static void AmmoDecide()
        {
            var A = MachineKind.AmmoPress;
            Decide(A, new MachineFacts { State = MachineLogic.StateWorking, AmmoShortage = Reason.NoPowder }, Reason.None, ProgressKind.Working, "在裝一發：沒有原因（不挑新的一發），寫剩幾天");
            Decide(A, new MachineFacts { State = MachineLogic.StateReady, AmmoShortage = Reason.NoPrimer }, Reason.NoPrimer, ProgressKind.None, "就緒、缺底火：缺底火");
            Decide(A, new MachineFacts { State = MachineLogic.StateReady }, Reason.None, ProgressKind.Starting, "就緒、開得了：今晚開始");
            Decide(A, new MachineFacts { State = "" }, Reason.None, ProgressKind.Starting, "狀態讀不到（拿不到格子時）：當作有事做，沒有原因");
            Decide(A, new MachineFacts { RunsTonight = false, AmmoShortage = Reason.NoCasing }, Reason.None, ProgressKind.None, "今晚不會跑：沒有原因與進度");
            foreach (var r in new[] { Reason.NoProjectile, Reason.NoPowder, Reason.NoCasing, Reason.NoPrimer })
            {
                var info = new MachineInfo { Insufficient = true };
                MachineLogic.Judge(info, A, new MachineFacts { AmmoShortage = r }, true, false, false);
                Eq(info.Reason, r, $"{r} 又沒電：原因照寫缺哪一樣，不寫缺電");
            }
            var noPower = new MachineInfo { Insufficient = true };
            MachineLogic.Judge(noPower, A, new MachineFacts(), true, false, false);
            Eq(noPower.Reason, Reason.NoPower, "開得了、電不夠：缺電");
            var working = new MachineInfo { Insufficient = true };
            MachineLogic.Judge(working, A, new MachineFacts { State = MachineLogic.StateWorking }, true, false, false);
            Eq(working.Reason, Reason.NoPower, "在裝一發、電不夠：缺電");
        }

        /// <summary>
        /// 彈藥天數：材料全部用完要幾晚＝（在裝的那一發剩的＋之後照 TryFindRound 一發一發挑、照 StartRound 扣料到挑不出來的每一發的功）÷ 每晚點數、進一。
        /// 每晚點數由呼叫端傳進來（MachineRules.AmmoSpeed 叫遊戲的 GetSpeed）：這裡用 101-Rev5 沒升級的 40 驗大部分，另外驗 Rev6 的 80、升級的值。
        /// 剩 1 天也寫；到 99 天以上寫 99+。
        /// </summary>
        static void AmmoDays()
        {
            long Days(List<AmmoPart> proj, List<AmmoPart> powder, List<AmmoPart> casing, List<AmmoPart> primer, int speed = 40, bool working = false, int current = 0, int target = 0) =>
                MachineLogic.AmmoLoadDays(working, current, target, proj, powder, casing, primer, speed);
            // .22（功 20、一發 2 次火藥）、每晚 40：一晚兩發
            Eq(Days(L(AP(Proj, uses: 5)), L(AP(Powd, uses: 60)), L(AP(Cas, uses: 20)), L(AP(Prim, uses: 50))), 3L, "每晚 40、.22 一發 20、材料夠五發（彈頭 5 次）：100 點＝3 天");
            Eq(Days(L(AP(Proj, uses: 2)), L(AP(Powd, uses: 60)), L(AP(Cas, uses: 20)), L(AP(Prim, uses: 50))), 1L, "材料只夠兩發（今晚做完）：1 天（1 天也寫）");
            Eq(Days(L(AP(Proj, uses: 1)), L(AP(Powd, uses: 60)), L(AP(Cas, uses: 20)), L(AP(Prim, uses: 50))), 1L, "只夠一發：1 天");
            Eq(Days(L(AP(Proj, uses: 4)), L(AP(Powd, uses: 60)), L(AP(Cas, uses: 20)), L(AP(Prim, uses: 50))), 2L, "四發 80 點：剛好 2 天");
            Eq(Days(L(AP(Proj, uses: 10)), L(AP(Powd, uses: 60)), L(AP(Cas, uses: 20)), L(AP(Prim, uses: 50)), 50), 4L, "十發 200 點、速度升級 1 次（50）：4 天");
            // 101-Rev6 的每晚點數：實機測試的 SP1、SP2（劇本 ammo-speed）。Rev5 的 40 是 5 天
            Eq(Days(L(AP(Proj, uses: 9)), L(AP(Powd, uses: 60)), L(AP(Cas, uses: 20)), L(AP(Prim, uses: 50)), 80), 3L, "Rev6 每晚 80、九發 180 點：3 天");
            Eq(Days(L(AP(Proj, uses: 9)), L(AP(Powd, uses: 60)), L(AP(Cas, uses: 20)), L(AP(Prim, uses: 50)), 40), 5L, "同樣九發、Rev5 每晚 40：5 天");
            Eq(Days(L(AP(Proj, uses: 9)), L(AP(Powd, uses: 60)), L(AP(Cas, uses: 20)), L(AP(Prim, uses: 50)), 100), 2L, "Rev6 速度升級 2 次（100）：2 天");
            Eq(Days(L(AP(Proj, uses: 5)), L(AP(Powd, uses: 60)), L(AP(Cas, uses: 20)), L(AP(Prim, uses: 50)), 80), 2L, "Rev6 過一晚做了四發、剩五發 100 點：2 天");
            Eq(Days(L(AP(Proj, uses: 4)), L(AP(Powd, uses: 60)), L(AP(Cas, uses: 20)), L(AP(Prim, uses: 50)), 100), 1L, "升級 2 次過一晚做了五發、剩四發 80 點：1 天");
            // 哪一樣先用完
            Eq(Days(L(AP(Proj, uses: 10)), L(AP(Powd, uses: 6)), L(AP(Cas, uses: 20)), L(AP(Prim, uses: 50))), 2L, "火藥 6 次、一發 2 次：三發 60 點＝2 天");
            Eq(Days(L(AP(Proj, uses: 10)), L(AP(Powd, uses: 7)), L(AP(Cas, uses: 20)), L(AP(Prim, uses: 50))), 2L, "火藥 7 次：三發（剩 1 次不夠一發）");
            Eq(Days(L(AP(Proj, uses: 10)), L(AP(Powd, uses: 2), AP(Powd, uses: 3, x: 1)), L(AP(Cas, uses: 20)), L(AP(Prim, uses: 50))), 1L, "兩件火藥 2＋3 次加起來：兩發 40 點＝1 天");
            Eq(Days(L(AP(Proj, uses: 10)), L(AP(Powd, uses: 60)), L(AP(Cas, uses: 4)), L(AP(Prim, uses: 50))), 2L, "彈殼 4 次：四發 80 點＝2 天");
            Eq(Days(L(AP(Proj, uses: 10)), L(AP(Powd, uses: 60)), L(AP(Cas, uses: 20)), L(AP(Prim, uses: 1))), 1L, "底火 1 次：一發");
            Eq(Days(L(AP(Proj, uses: 10)), L(AP(Powd, uses: 60)), L(AP(Cas, uses: 20)), L(AP(Prim, uses: 3), AP(Prim, uses: 2, x: 1))), 3L, "兩件底火 3＋2 次：五發 100 點＝3 天");
            Eq(Days(L(AP(Proj, uses: 6, noPrimer: true, powder: 4, work: 80)), L(AP(Powd, uses: 8)), L(AP(Cas, uses: 20)), L()), 4L, "榴彈不用底火、火藥 8 次一發 4 次：兩發 160 點＝4 天");
            // 在裝一發（STATE_WORKING）：那一發剩的＋之後的
            Eq(Days(L(AP(Proj, uses: 5)), L(AP(Powd, uses: 60)), L(AP(Cas, uses: 20)), L(AP(Prim, uses: 50)), 40, true, 30, 40), 3L, "在裝的一發做到一半（30/40 剩 10）＋五發 100：110 點＝3 天");
            Eq(Days(L(), L(), L(), L(), 40, true, 10, 20), 1L, "在裝一發、之後沒料：剩 10 點＝1 天");
            Eq(Days(L(), L(), L(), L(), 40, true, 10, 90), 2L, "在裝一發 10/90、之後沒料：剩 80 點＝2 天");
            Eq(Days(L(), L(), L(), L(), 40, true, 50, 40), 1L, "在裝一發、目前已經 ≥ 目標：今晚做完，1 天");
            Eq(Days(L(AP(Proj, uses: 1)), L(AP(Powd, uses: 60)), L(AP(Cas, uses: 20)), L(AP(Prim, uses: 50)), 40, true, 30, 40), 1L, "做到一半剩 10＋一發 20：30 點＝1 天");
            // 兩種彈頭：照格子順序挑，火藥次數不夠時跳到下一種、都不夠就停
            var twoKinds = L(AP(Proj, uses: 2, x: 0), AP(Proj, uses: 5, x: 1, caliber: 10, powder: 3, work: 30));
            var twoCasings = L(AP(Cas, uses: 20, caliber: 22), AP(Cas, uses: 20, caliber: 10, x: 1));
            Eq(Days(twoKinds, L(AP(Powd, uses: 7)), twoCasings, L(AP(Prim, uses: 50))), 2L,
                "火藥 7：.22 兩發（各 2 次）用完彈頭、10mm 一發（3 次）、剩 0：20＋20＋30＝70 點＝2 天");
            twoKinds = L(AP(Proj, uses: 2, x: 0), AP(Proj, uses: 5, x: 1, caliber: 10, powder: 3, work: 30));
            twoCasings = L(AP(Cas, uses: 20, caliber: 22), AP(Cas, uses: 20, caliber: 10, x: 1));
            Eq(Days(twoKinds, L(AP(Powd, uses: 6)), twoCasings, L(AP(Prim, uses: 50))), 1L, "火藥 6：.22 兩發後剩 2 次、不夠 10mm 的 3 次：停在 40 點＝1 天");
            var heavyFirst = L(AP(Proj, uses: 5, x: 0, caliber: 10, powder: 3, work: 30), AP(Proj, uses: 5, x: 1));
            Eq(Days(heavyFirst, L(AP(Powd, uses: 5)), L(AP(Cas, uses: 20, caliber: 22), AP(Cas, uses: 20, caliber: 10, x: 1)), L(AP(Prim, uses: 50))), 2L,
                "火藥 5：10mm 一發（3 次）、剩 2 不夠 10mm 改挑 .22（2 次）：30＋20＝50 點＝2 天");
            // 口徑不合的彈殼不算；彈頭口徑小於 0 時哪種都行，扣格子順序第一件
            Eq(Days(L(AP(Proj, uses: 10)), L(AP(Powd, uses: 60)), L(AP(Cas, uses: 20, caliber: 10), AP(Cas, uses: 2, caliber: 22, x: 1)), L(AP(Prim, uses: 50))), 1L,
                ".22 彈頭、10mm 彈殼不算、.22 彈殼 2 次：兩發 40 點＝1 天");
            var anyCal = L(AP(Proj, uses: 1, caliber: -1, work: 30, x: 0), AP(Proj, uses: 1, caliber: 22, work: 30, x: 1));
            Eq(Days(anyCal, L(AP(Powd, uses: 60)), L(AP(Cas, uses: 1, caliber: 10, x: 1), AP(Cas, uses: 1, caliber: 22, x: 0)), L(AP(Prim, uses: 50))), 1L,
                "口徑 -1 的彈頭扣格子順序第一件彈殼（(0,0) 的 .22，不是清單第一件的 10mm）：.22 彈頭沒彈殼，只有一發 30 點＝1 天（扣錯的話是兩發 60＝2 天）");
            // 不算的：料斗、別人的、剩 0 次的、種類不對、子彈 id 是空的
            Eq(Days(L(HopperPart(true, 0, 0), AP(Proj, owned: false), AP(Proj, uses: 0), AP(Proj, ammoId: false), AP(Proj, uses: 3, x: 3)),
                    L(AP(Powd, owned: false, uses: 60), AP(Powd, uses: 60, x: 1)), L(AP(Cas, uses: 20, owned: false), AP(Cas, uses: 0), AP(Cas, uses: 20, x: 2)),
                    L(AP(Prim, uses: 50, owned: false), AP(Prim, uses: 50, x: 1))), 2L,
                "料斗、別人的、剩 0 次的、子彈 id 空的都不算：只有 (3,0) 那件三發 60 點＝2 天");
            Eq(Days(L(AP(Proj, owned: false)), L(AP(Powd, uses: 60)), L(AP(Cas)), L(AP(Prim))), 0L, "沒有可用的彈頭、不在裝一發：0（不寫）");
            Eq(Days(L(AP(Proj, owned: false)), L(AP(Powd, owned: false)), L(AP(Cas)), L(AP(Prim))), 0L, "火藥都是別人的：0");
            // 一次性的零件（25mm）：扣了就沒了
            Eq(Days(L(AP(Proj, single: true, uses: 0, caliber: 25, noPrimer: true, powder: 4, work: 80), AP(Proj, single: true, uses: 0, caliber: 25, noPrimer: true, powder: 4, work: 80, x: 1)),
                    L(AP(Powd, uses: 60)), L(AP(Cas, single: true, uses: 0, caliber: 25)), L()), 2L, "25mm 一次性彈頭兩件、一次性彈殼一件：一發 80 點＝2 天");
            Eq(Days(L(AP(Proj, single: true, uses: 0, caliber: 25, noPrimer: true, powder: 4, work: 80), AP(Proj, single: true, uses: 0, caliber: 25, noPrimer: true, powder: 4, work: 80, x: 1)),
                    L(AP(Powd, uses: 60)), L(AP(Cas, single: true, uses: 0, caliber: 25), AP(Cas, single: true, uses: 0, caliber: 25, x: 1)), L()), 4L, "彈殼也兩件：兩發 160 點＝4 天");
            Eq(MachineLogic.AmmoConsumed(AP(Proj, single: true, uses: 0)).Single, false, "一次性的扣了：不再是一次性");
            Eq(MachineLogic.AmmoUsesLeft(MachineLogic.AmmoConsumed(AP(Proj, single: true, uses: 0))), 0, "一次性的扣了：剩 0 次");
            Eq(MachineLogic.AmmoConsumed(AP(Proj, uses: 3)).UseCount, 2, "一般的扣 1 次");
            Eq(MachineLogic.AmmoConsumed(AP(Proj, uses: 0)).UseCount, 0, "剩 0 次的不會變負的");
            // 功 0 當 1、速度 0 不算
            Eq(Days(L(AP(Proj, uses: 40, work: 0)), L(AP(Powd, uses: 100)), L(AP(Cas, uses: 40)), L(AP(Prim, uses: 50))), 1L, "功 0 當 1：40 發 40 點＝1 天");
            Eq(Days(L(AP(Proj, uses: 5)), L(AP(Powd, uses: 60)), L(AP(Cas, uses: 20)), L(AP(Prim, uses: 50)), 0), 0L, "每晚點數 0（照理不會）：0");
            // 上限：99 天以上回 AmmoDaysCap（99+）
            Eq(MachineLogic.AmmoDaysCap, 100, "上限：100＝超過 99 天");
            Eq(Days(L(AP(Proj, uses: 198)), L(AP(Powd, uses: 1000)), L(AP(Cas, uses: 1000)), L(AP(Prim, uses: 1000))), 99L, "198 發 3960 點＝剛好 99 天");
            Eq(Days(L(AP(Proj, uses: 199)), L(AP(Powd, uses: 1000)), L(AP(Cas, uses: 1000)), L(AP(Prim, uses: 1000))), 100L, "199 發 3980 點：超過 99 天，回上限（99+）");
            Eq(Days(L(AP(Proj, uses: 1000000)), L(AP(Powd, uses: 10000000)), L(AP(Cas, uses: 1000000)), L(AP(Prim, uses: 1000000))), 100L, "材料很多：模擬到上限就停");
            Eq(Days(L(AP(Proj, uses: 1000000, work: 0)), L(AP(Powd, uses: 10000000)), L(AP(Cas, uses: 1000000)), L(AP(Prim, uses: 1000000)), 180), 100L,
                "每發 1 點、每晚 180（Rev6 升滿）：最多挑 99×180＋1 發就停");
            // 資訊框的那行：剩 1 天也寫、99+、電不夠不寫
            var noPower = new Display { MachinePower = false, MachineTonightNet = false, MachineOutput = false };
            string AmmoText(long days, Strings s = null, bool insufficient = false, PowerKind power = PowerKind.Battery, Display d = null) =>
                Join(Rules.MachineLines(s ?? HantL, new MachineInfo { AmmoDays = days, Insufficient = insufficient, Power = power, Energy = 50 }, d ?? noPower));
            Eq(AmmoText(3), "彈藥3天", "繁中：彈藥3天");
            Eq(AmmoText(1), "彈藥1天", "剩 1 天也寫");
            Eq(AmmoText(0), "", "0：不寫（裝填做不了、不顯示進度、今晚不會跑）");
            Eq(AmmoText(100), "彈藥99+天", "上限：彈藥99+天");
            Eq(AmmoText(3, Hant), "彈藥3天", "繁中短前綴：一樣（不分長短）");
            Eq(AmmoText(3, EnL), "Ammo 3 days", "英文長：Ammo 3 days");
            Eq(AmmoText(1, EnL), "Ammo 1 day", "英文長單數：Ammo 1 day");
            Eq(AmmoText(3, En), "Ammo 3d", "英文短：Ammo 3d");
            Eq(AmmoText(100, EnL), "Ammo 99+ days", "英文 99+");
            Eq(AmmoText(3, null, true), "", "電不夠：不寫（今晚不會動）");
            Eq(AmmoText(3, null, false, PowerKind.Empty), "", "電池槽沒有電源：不寫");
            Eq(AmmoText(3, null, false, PowerKind.Battery, new Display { MachinePower = false, MachineProgress = false }), "", "「顯示進度」關掉：不寫");
            var ammoLine = Rules.AmmoDaysLine(EnL, 3);
            Check(ammoLine.Prefix == null && ammoLine.Color == LineColor.White && ammoLine.Short == "Ammo 3d", "沒有可拆的前綴（只換短、不拆兩行）、白字");
            Eq(Rules.ChooseForm(new List<Line> { ammoLine }, 9f, s => s.Length), LabelForm.Short, "Ammo 3 days 放不下：換短 Ammo 3d");
            Eq(Rules.ChooseForm(new List<Line> { ammoLine }, 1f, s => s.Length), LabelForm.Short, "Ammo 3d 也放不下：沒有前綴，不拆");
            Eq(Rules.ChooseForm(new List<Line> { Rules.AmmoDaysLine(HantL, 3) }, 1f, s => 999f), LabelForm.Normal, "中文長短一樣：不換短、不拆");
            // 一般機器的剩幾天照舊（剩 1 天照寫）；彈藥復裝機不再走 HasProgress
            Eq(Join(Rules.MachineLines(HantL, new MachineInfo { HasProgress = true, ProgressCurrent = 60, ProgressTarget = 100, ProgressSpeed = 40, Power = PowerKind.Battery, Energy = 50 }, noPower)),
                "剩1天", "其他機器剩 1 天照寫");
        }

        /// <summary>
        /// 清洗：會洗的用過彈殼（自己的、剩次數、有清洗後的 id）、一件的點數（剩幾次 × 每次，各最少 1）、
        /// 洗完全部的點數（清洗中那批剩的＋排隊的）與天數；那行的字、兩天以上才寫、今晚電不夠不寫、裝填缺料照寫。
        /// </summary>
        static void AmmoCleaning()
        {
            Check(MachineLogic.AmmoCleanable(AP(Used)), "自己的、剩 10 次、有 id 的用過彈殼：會洗");
            Check(!MachineLogic.AmmoCleanable(AP(Used, cleanId: false)), "沒有清洗後的 id：不洗（FindUsedCasing）");
            Check(!MachineLogic.AmmoCleanable(AP(Used, owned: false)), "別人的：不洗");
            Check(!MachineLogic.AmmoCleanable(AP(Used, uses: 0)), "剩 0 次：不洗");
            Check(!MachineLogic.AmmoCleanable(AP(Used, component: false)), "料斗：不洗");
            Check(!MachineLogic.AmmoCleanable(AP(Cas)), "新彈殼放在清洗輸入格（種類不對）：不洗");
            Eq(MachineLogic.AmmoCleaningWork(AP(Used, uses: 10, cleanWork: 5)), 50L, ".22 用過彈殼 10 次 × 5：50 點");
            Eq(MachineLogic.AmmoCleaningWork(AP(Used, uses: 10, cleanWork: 8)), 80L, "10mm 用過彈殼 10 次 × 8：80 點");
            Eq(MachineLogic.AmmoCleaningWork(AP(Used, uses: 3, cleanWork: 0)), 3L, "每次的功 0：當 1");
            Eq(MachineLogic.AmmoCleaningWork(AP(Used, uses: 0, single: true, cleanWork: 5)), 5L, "一次性的：1 次 × 5");
            var queue = L(AP(Used, uses: 10, cleanWork: 5), AP(Used, uses: 10, cleanWork: 8), AP(Used, cleanId: false), AP(Used, owned: false), AP(Used, component: false));
            Eq(MachineLogic.AmmoCleaningLeft(true, 50, 20, queue), 30L + 50 + 80, "清洗中 20/50 剩 30＋排隊 50＋80（不會洗的不算）：160");
            Eq(MachineLogic.AmmoCleaningLeft(false, 50, 20, queue), 130L, "沒在清洗：目標、進度不算");
            Eq(MachineLogic.AmmoCleaningLeft(true, 50, 60, L()), 0L, "進度超過目標：剩 0");
            // Rev6 的每晚 80。(130, 80, 2)、(50, 80, 1)、(130, 40, 4)：實機測試的 SP3（劇本 ammo-speed：.22 舊彈殼 10 次 × 5＋10mm 舊彈殼 10 次 × 8）
            // 在 Rev6 是清洗2天、過一晚剩 50 點是 1 天，Rev5 的 40 是 4 天
            foreach (var (work, speed, want) in new (long, int, long)[] { (160, 40, 4), (40, 40, 1), (41, 40, 2), (80, 40, 2), (0, 40, 0), (-5, 40, 0), (100, 0, 0), (100, 50, 2),
                (100, 80, 2), (20, 80, 1), (130, 80, 2), (50, 80, 1), (130, 40, 4) })
                Eq(MachineLogic.AmmoCleaningDays(work, speed), want, $"清洗 {work} 點、每晚 {speed}：{want} 天");
            // 那行的字：中文長短一樣「清洗3天」；英文長「Cleaning 3 days」、短「Clean 3d」（取代「清洗 剩2天」）
            Eq(Rules.CleaningLine(HantL, 2).Text, "清洗2天", "繁中長");
            Eq(Rules.CleaningLine(HantL, 2).Short, "清洗2天", "繁中長的短寫法（一樣）");
            Eq(Rules.CleaningLine(Hant, 2).Text, "清洗2天", "繁中短");
            Eq(Rules.CleaningLine(HansL, 3).Text, "清洗3天", "簡中長");
            Eq(Rules.CleaningLine(EnL, 2).Text, "Cleaning 2 days", "英文長");
            Eq(Rules.CleaningLine(EnL, 1).Text, "Cleaning 1 day", "英文長單數");
            Eq(Rules.CleaningLine(En, 2).Text, "Clean 2d", "英文短");
            Eq(Rules.CleaningLine(EnL, 2).Short, "Clean 2d", "英文長的短寫法");
            Eq(Rules.CleaningLine(EnL, 100).Text, "Cleaning 99+ days", "上限：99+");
            Eq(Rules.CleaningLine(EnL, 2).Color, LineColor.White, "白字");
            Check(Rules.CleaningLine(EnL, 2).Prefix == null && !Rules.CleaningLine(EnL, 2).RichText, "不拆兩行、沒有格式標籤");
            var noPower = new Display { MachinePower = false, MachineTonightNet = false, MachineOutput = false };
            string Clean(long days, Reason reason = Reason.None, bool insufficient = false, PowerKind power = PowerKind.Battery, Display d = null) =>
                Join(Rules.MachineLines(HantL, new MachineInfo { CleaningDays = days, Reason = reason, Insufficient = insufficient, Power = power, Energy = 50 }, d ?? noPower));
            Eq(Clean(3), "清洗3天", "清洗剩 3 天");
            Eq(Clean(2), "清洗2天", "清洗剩 2 天");
            Eq(Clean(1), "清洗1天", "清洗剩 1 天也寫");
            Eq(Clean(0), "", "沒在洗：不寫");
            Eq(Clean(3, Reason.NoPrimer), "缺底火 / 清洗3天", "裝填缺底火、今晚會清洗：原因照寫、清洗照寫（缺料不擋清洗）");
            Eq(Clean(3, Reason.NoPower, true), "缺電", "電不夠：清洗不寫（今晚不會洗）");
            Eq(Clean(3, Reason.None, false, PowerKind.Empty), "", "電池槽空：不寫");
            Eq(Clean(3, Reason.None, false, PowerKind.Battery, new Display { MachinePower = false, MachineProgress = false }), "", "「顯示進度」關掉：不寫");
            // 行序：原因、彈藥天數、清洗天數、成品、收支、電
            var all = new MachineInfo { AmmoDays = 3, CleaningDays = 2, OutputCount = 5, Power = PowerKind.Battery, Energy = 40, TonightNet = -6 };
            Eq(Join(Rules.MachineLines(HantL, all, new Display())), "彈藥3天 / 清洗2天 / 成品 5 / -6kJ / 40kJ", "行序：彈藥、清洗、成品、收支、電");
            Eq(Join(Rules.MachineLines(EnL, all, new Display())), "Ammo 3 days / Cleaning 2 days / Output 5 / -6kJ / 40kJ", "英文的行序");
            Eq(Join(Rules.MachineLines(En, all, new Display())), "Ammo 3d / Clean 2d / Out 5 / -6kJ / 40kJ", "英文短");
            var shortage = new MachineInfo { Reason = Reason.NoCasing, CleaningDays = 4, OutputCount = 5, Power = PowerKind.Battery, Energy = 40, TonightNet = -6 };
            Eq(Join(Rules.MachineLines(HantL, shortage, new Display())), "缺彈殼 / 清洗4天 / 成品 5 / -6kJ / 40kJ", "缺彈殼、會清洗：原因、清洗、成品、收支（照扣）、電");
            Eq(Join(Rules.MachineLines(Hant, shortage, new Display())), "缺彈殼 / 清洗4天 / 成 5 / -6kJ / 40kJ", "繁中短前綴");
        }

        /// <summary>
        /// 缺料卻會清洗：今晚照扣電（TonightDraw 的 worksDespiteReason）、不畫 💤、電不夠時 ⚠（原因照寫缺哪一樣）；沒有要洗的照舊 💤、不扣。
        /// 空機器：五格全空（InputsEmpty）才帶記號。
        /// </summary>
        static void AmmoPowerAndIcons()
        {
            Eq(Rules.TonightDraw(true, Reason.NoPrimer, false, 6, true), 6, "缺底火、會清洗：照扣 6");
            Eq(Rules.TonightDraw(true, Reason.NoPrimer, false, 6, false), 0, "缺底火、不清洗：不扣");
            Eq(Rules.TonightDraw(true, Reason.NoPrimer, true, 6, true), 0, "缺底火、會清洗、電不夠：不扣（遊戲 DrawPowerSource 不成立）");
            Eq(Rules.TonightDraw(false, Reason.None, false, 6, true), 0, "今晚不會跑：不扣");
            Eq(Rules.TonightDraw(true, Reason.None, false, 6, true), 6, "開得了、會清洗：扣一次 6（遊戲每晚最多扣一次）");
            Eq(Rules.TonightDraw(true, Reason.None, false, 6, false), 6, "開得了：扣 6");
            var A = MachineKind.AmmoPress;
            foreach (var r in new[] { Reason.NoProjectile, Reason.NoPowder, Reason.NoCasing, Reason.NoPrimer })
            {
                Icon(A, new MachineFacts { AmmoShortage = r }, Idle, false, $"{r}、不清洗：💤");
                Icon(A, new MachineFacts { AmmoShortage = r, CleanPending = true }, NoIcon, false, $"{r}、今晚會清洗：不畫 💤");
                Icon(A, new MachineFacts { AmmoShortage = r, CleanPending = true }, Warn, false, $"{r}、會清洗、電不夠：⚠（擋住清洗的是電）", insufficient: true);
                Icon(A, new MachineFacts { AmmoShortage = r }, Idle, false, $"{r}、不清洗、電不夠：💤（原因優先）", insufficient: true);
                Icon(A, new MachineFacts { AmmoShortage = r, OutputCount = 3 }, Idle, true, $"{r}、產出格有東西：💤＋✓");
                Icon(A, new MachineFacts { AmmoShortage = r, CleanPending = true, OutputCount = 3 }, NoIcon, true, $"{r}、會清洗、產出格有東西：✓");
                // 照 Read 的流程算收支：判斷完的原因交給 TonightDraw
                foreach (var (clean, insufficient, want) in new[] { (true, false, 6), (false, false, 0), (true, true, 0) })
                {
                    var facts = new MachineFacts { AmmoShortage = r, CleanPending = clean };
                    var info = new MachineInfo { Insufficient = insufficient };
                    MachineLogic.Judge(info, A, facts, true, false, false);
                    Eq(Rules.TonightDraw(facts.RunsTonight, info.Reason, info.Insufficient, 6, facts.CleanPending), want, $"{r}、清洗 {clean}、電不夠 {insufficient}：今晚扣 {want}");
                }
            }
            // 第二行原因：缺料、會清洗、電不夠時原因換成缺電，缺哪一樣移到第二行
            foreach (var r in new[] { Reason.NoProjectile, Reason.NoPowder, Reason.NoCasing, Reason.NoPrimer })
            {
                var both = new MachineInfo { Insufficient = true };
                MachineLogic.Judge(both, A, new MachineFacts { AmmoShortage = r, CleanPending = true }, true, false, false);
                Check(both.Reason == Reason.NoPower && both.SecondReason == r, $"{r}、會清洗、電不夠：原因缺電、第二行 {r}");
                var noClean = new MachineInfo { Insufficient = true };
                MachineLogic.Judge(noClean, A, new MachineFacts { AmmoShortage = r }, true, false, false);
                Check(noClean.Reason == r && noClean.SecondReason == Reason.None, $"{r}、不清洗、電不夠：照舊只寫 {r}（今晚沒事做）");
                var cleanOk = new MachineInfo();
                MachineLogic.Judge(cleanOk, A, new MachineFacts { AmmoShortage = r, CleanPending = true }, true, false, false);
                Check(cleanOk.Reason == r && cleanOk.SecondReason == Reason.None, $"{r}、會清洗、電夠：只寫 {r}");
            }
            var loadOk = new MachineInfo { Insufficient = true };
            MachineLogic.Judge(loadOk, A, new MachineFacts { CleanPending = true }, true, false, false);
            Check(loadOk.Reason == Reason.NoPower && loadOk.SecondReason == Reason.None, "裝填做得了、要清洗、電不夠：只有缺電");
            var notRun = new MachineInfo { Insufficient = true };
            MachineLogic.Judge(notRun, A, new MachineFacts { RunsTonight = false, AmmoShortage = Reason.NoPowder, CleanPending = true }, true, false, false);
            Check(notRun.Reason == Reason.None && notRun.SecondReason == Reason.None, "今晚不會跑：沒有原因");
            foreach (var k in new[] { MachineKind.Other, MachineKind.Recycler, MachineKind.Repackager, MachineKind.Printer })
            {
                var other = new MachineInfo { Insufficient = true };
                MachineLogic.Judge(other, k, new MachineFacts { CleanPending = true, AmmoShortage = Reason.NoPowder }, true, false, false);
                Eq(other.SecondReason, Reason.None, $"{k}：沒有第二行原因");
            }
            var reused = new MachineInfo { Insufficient = true, SecondReason = Reason.NoPowder };
            MachineLogic.Judge(reused, A, new MachineFacts(), true, false, false);
            Eq(reused.SecondReason, Reason.None, "Judge 每次重設第二行原因");
            Icon(A, new MachineFacts { State = MachineLogic.StateWorking }, NoIcon, false, "在裝一發：不畫");
            Icon(A, new MachineFacts { State = MachineLogic.StateWorking }, Warn, false, "在裝一發、電不夠：⚠", insufficient: true);
            Icon(A, new MachineFacts(), NoIcon, false, "開得了：不畫");
            // 收支（電池 30/100、每晚 6）
            Eq(Rules.TonightNet(30, 100, 0, Rules.TonightDraw(true, Reason.NoCasing, false, 6, true), false), -6, "缺彈殼、會清洗：收支 -6");
            Eq(Rules.TonightNet(30, 100, 0, Rules.TonightDraw(true, Reason.NoCasing, false, 6, false), false), 0, "缺彈殼、不清洗：收支 0（不寫）");
            Eq(Rules.NightsLeft(30, 100, 0, 6, false), 5, "電池 30、每晚 6：還撐 5 晚");
            // 空機器：五格全空才帶記號；只放料斗（不是空的）、會清洗的不畫 💤
            var empty = MachineLogic.Status(A, new MachineFacts { AmmoShortage = Reason.NoPowder, InputsEmpty = true }, Reason.NoPowder, false, false);
            var partial = MachineLogic.Status(A, new MachineFacts { AmmoShortage = Reason.NoPowder }, Reason.NoPowder, false, false);
            Check(empty.Icon == Idle && empty.EmptyIdle, "五格全空：💤＋空機器的記號");
            Check(partial.Icon == Idle && !partial.EmptyIdle, "有放東西（含只放料斗）：💤、不是空機器");
            var except = new IconSettings { Idle = IdleIconMode.ExceptEmpty };
            Eq(except.Visible(empty).ToString(), "無", "全空、空機器除外（預設）：不畫");
            Eq(except.Visible(partial).ToString(), "閒置", "有放東西、空機器除外：畫 💤");
            Eq(new IconSettings { Idle = IdleIconMode.All }.Visible(empty).ToString(), "閒置", "全空、全部：畫 💤");
            Check(MachineLogic.Status(A, new MachineFacts { RunsTonight = false, AmmoShortage = Reason.NoPowder, InputsEmpty = true, OutputCount = 2 }, Reason.None, false, false).IsEmpty,
                "今晚不會跑：什麼都不畫");
        }

        /// <summary>
        /// 第 49 輪 C5 的五種情況與另外幾種：照 MachineRules.Read 的流程（Judge → TonightDraw → 收支 → 行），電池 50（電不夠時 2）、上限 100、
        /// 每晚耗電 6、沒有收入。① 兩邊都在做 ✓；② 缺火藥、清洗照洗，沒有圖示；③ 缺火藥、要清洗但電不夠 ⚠；④ 缺火藥、不清洗 💤；⑤ 材料只夠今晚 ✓。
        /// </summary>
        static void AmmoTonightCases()
        {
            (string lines, ItemStatus status, int draw) Press(MachineFacts f, bool insufficient, int output = 0, Strings s = null, Display d = null, ItemExtras x = null)
            {
                f.OutputCount = output;
                var info = new MachineInfo { Insufficient = insufficient, Power = PowerKind.Battery, Energy = insufficient ? 2 : 50, OutputCount = output };
                MachineLogic.Judge(info, MachineKind.AmmoPress, f, true, false, false);
                int draw = Rules.TonightDraw(f.RunsTonight, info.Reason, info.Insufficient, 6, f.CleanPending);
                info.TonightNet = Rules.TonightNet(info.Energy, 100, 0, draw, false);
                if (info.TonightNet < 0) info.NightsLeft = Rules.NightsLeft(info.Energy, 100, 0, draw, false);
                info.AmmoDays = f.AmmoDays;
                info.CleaningDays = f.CleaningDays;
                var d2 = d ?? new Display();
                return (Join(Rules.WithExtras(Rules.MachineLines(s ?? HantL, info, d2), s ?? HantL, x, d2)), info.Status, draw);
            }
            string Icons(ItemStatus st) => (st.Icon == StatusIcon.Warning ? "⚠" : st.Icon == StatusIcon.Idle ? "💤" : "") + (st.Done ? "✓" : "");
            // ① 兩邊都在做
            var c1 = Press(new MachineFacts { State = MachineLogic.StateWorking, CleanPending = true, AmmoDays = 3, CleaningDays = 2 }, false, 12);
            Eq(c1.lines, "彈藥3天 / 清洗2天 / 成品 12 / -6kJ (8天) / 50kJ", "① 兩邊都在做：彈藥3天／清洗2天／成品／收支／電");
            Eq(Icons(c1.status), "✓", "① ✓");
            Eq(c1.draw, 6, "① 扣一次電");
            // ② 缺火藥、清洗照洗
            var c2 = Press(new MachineFacts { AmmoShortage = Reason.NoPowder, CleanPending = true, CleaningDays = 2 }, false);
            Eq(c2.lines, "缺火藥 / 清洗2天 / -6kJ (8天) / 50kJ", "② 缺火藥、清洗照洗：缺火藥／清洗2天／收支／電");
            Eq(Icons(c2.status), "", "② 沒有圖示（有做一邊就不畫 💤）");
            Eq(c2.draw, 6, "② 清洗照扣電");
            // ③ 缺火藥、要清洗但電不夠
            var c3 = Press(new MachineFacts { AmmoShortage = Reason.NoPowder, CleanPending = true, CleaningDays = 2 }, true);
            Eq(c3.lines, "缺電 / 缺火藥 / 2kJ", "③ 缺火藥、要清洗、電不夠：缺電／缺火藥／紅字的電（兩邊都不寫天數）");
            Eq(Icons(c3.status), "⚠", "③ ⚠");
            Eq(c3.draw, 0, "③ 不扣電");
            var red = Rules.MachineLines(HantL, new MachineInfo { Insufficient = true, Power = PowerKind.Battery, Energy = 2, Reason = Reason.NoPower, SecondReason = Reason.NoPowder }, new Display());
            Check(red[0].IsReason && red[1].IsReason && red[0].Color == LineColor.Orange && red[1].Color == LineColor.Orange && red[2].Color == LineColor.Red,
                "③ 兩行都是原因行、橘字；電那行紅字");
            // ④ 缺火藥、不清洗
            var c4 = Press(new MachineFacts { AmmoShortage = Reason.NoPowder }, false);
            Eq(c4.lines, "缺火藥 / 50kJ", "④ 缺火藥、不清洗：缺火藥／電");
            Eq(Icons(c4.status), "💤", "④ 💤");
            Eq(c4.draw, 0, "④ 不扣電");
            var c4b = Press(new MachineFacts { AmmoShortage = Reason.NoPowder }, true);
            Eq(c4b.lines, "缺火藥 / 2kJ", "④ 電又不夠：照舊只寫缺火藥、不寫缺電");
            Eq(Icons(c4b.status), "💤", "④ 電又不夠：照舊 💤");
            // ⑤ 材料只夠今晚、不清洗
            var c5 = Press(new MachineFacts { AmmoDays = 1 }, false, 3);
            Eq(c5.lines, "彈藥1天 / 成品 3 / -6kJ (8天) / 50kJ", "⑤ 材料只夠今晚：彈藥1天／成品／收支／電");
            Eq(Icons(c5.status), "✓", "⑤ ✓");
            // 另外：有料、要清洗、電不夠：只有缺電 ⚠
            var c6 = Press(new MachineFacts { CleanPending = true, AmmoDays = 3, CleaningDays = 2 }, true);
            Eq(c6.lines, "缺電 / 2kJ", "有料、要清洗、電不夠：只有缺電");
            Eq(Icons(c6.status), "⚠", "有料、要清洗、電不夠：⚠");
            var c7 = Press(new MachineFacts { State = MachineLogic.StateWorking, AmmoDays = 2 }, true);
            Eq(c7.lines, "缺電 / 2kJ", "在裝一發、電不夠：缺電、不寫彈藥天數");
            // 「顯示原因」關著：原因行不畫，天數照舊照今晚會不會動判斷
            var off = new Display { MachineReason = false };
            Eq(Press(new MachineFacts { AmmoShortage = Reason.NoPowder, CleanPending = true, CleaningDays = 2 }, true, 0, null, off).lines, "2kJ", "③ 顯示原因關：兩行原因不畫、天數照舊不寫");
            Eq(Press(new MachineFacts { AmmoShortage = Reason.NoPowder, CleanPending = true, CleaningDays = 2 }, false, 0, null, off).lines, "清洗2天 / -6kJ (8天) / 50kJ", "② 顯示原因關：清洗照寫");
            // 熱度插在所有原因行下面
            var heat = new ItemExtras { Stolen = true, Heat = 45 };
            Eq(Press(new MachineFacts { AmmoShortage = Reason.NoPowder, CleanPending = true }, true, 0, null, null, heat).lines, "缺電 / 缺火藥 / 熱度 45% / 2kJ", "熱度接在兩行原因下面");
            // 英文
            Eq(Press(new MachineFacts { AmmoShortage = Reason.NoPowder, CleanPending = true, CleaningDays = 2 }, true, 0, EnL).lines, "No power / No powder / 2kJ", "③ 英文");
            Eq(Press(new MachineFacts { State = MachineLogic.StateWorking, CleanPending = true, AmmoDays = 3, CleaningDays = 2 }, false, 12, EnL).lines,
                "Ammo 3 days / Cleaning 2 days / Output 12 / -6kJ (8d) / 50kJ", "① 英文");
            // 箱子上的圖示走同一個 Status：③ 的 ⚠ 照缺電、④ 的 💤 照空機器的規則
            var box = new BoxSummary();
            box.Add(c3.status);
            box.Add(c4.status);
            box.Add(c2.status);
            Eq((box.Warning, box.Idle), (1, 1), "箱子表：③ 記警告、④ 記閒置、② 不記");
        }

        /// <summary>再包裝機：沒有贓物 💤 而且是空機器；有贓物、電不夠缺電 ⚠；沒電池又沒贓物是沒有贓物 💤（不再誤報缺電）。</summary>
        static void RepackagerReason()
        {
            var R = MachineKind.Repackager;
            Decide(R, new MachineFacts(), Reason.NoStolen, ProgressKind.None, "旁邊沒有贓物：沒有贓物");
            Decide(R, new MachineFacts { HasInput = true }, Reason.None, ProgressKind.None, "旁邊有贓物：沒有原因、沒有進度");
            Decide(R, new MachineFacts { RunsTonight = false }, Reason.None, ProgressKind.None, "今晚不會跑：沒有原因");
            Icon(R, new MachineFacts(), Idle, false, "沒有贓物：💤");
            Icon(R, new MachineFacts(), Idle, false, "沒有贓物又沒電：💤（不寫缺電 ⚠）", insufficient: true);
            Icon(R, new MachineFacts { HasInput = true }, NoIcon, false, "有贓物：不畫");
            Icon(R, new MachineFacts { HasInput = true }, Warn, false, "有贓物、電不夠：⚠", insufficient: true);
            var none = new MachineInfo { Insufficient = true };
            MachineLogic.Judge(none, R, new MachineFacts(), true, false, false);
            Eq(none.Reason, Reason.NoStolen, "沒有贓物又沒電：原因是沒有贓物");
            Check(none.Status.EmptyIdle, "沒有贓物算空機器");
            var except = new IconSettings { Idle = IdleIconMode.ExceptEmpty };
            Eq(except.Visible(none.Status).ToString(), "無", "空機器除外（預設）：不畫");
            Eq(new IconSettings { Idle = IdleIconMode.All }.Visible(none.Status).ToString(), "閒置", "全部：畫 💤");
            var power = new MachineInfo { Insufficient = true };
            MachineLogic.Judge(power, R, new MachineFacts { HasInput = true }, true, false, false);
            Eq(power.Reason, Reason.NoPower, "有贓物、電不夠：缺電");
            Eq(except.Visible(power.Status).ToString(), "警告", "缺電的 ⚠ 不受閒置的三選一影響");
            Eq(Rules.TonightDraw(true, none.Reason, false, 4), 0, "沒有贓物：不扣");
            Eq(Rules.TonightDraw(true, Reason.None, false, 4), 4, "有贓物、電夠：扣 4");
            Eq(Join(Rules.MachineLines(HantL, new MachineInfo { Reason = Reason.NoStolen, Power = PowerKind.Empty }, new Display())), "沒有贓物", "資訊框：沒有贓物");
            Eq(Join(Rules.MachineLines(EnL, new MachineInfo { Reason = Reason.NoStolen, Power = PowerKind.Empty }, new Display())), "No stolen items", "資訊框（英文）");
            Eq(Join(Rules.MachineLines(HantL, new MachineInfo { Reason = Reason.NoStolen, Power = PowerKind.Empty }, new Display { MachineReason = false })), "", "「顯示原因」關掉：不寫");
            var box = new BoxSummary();
            box.Add(none.Status);
            Eq((box.IdleEmpty, box.Idle), (1, 0), "放在機器區：記在空機器");
        }

        /// <summary>
        /// 贓物身上的降溫：一台對一件 min(邊數, 4) ×（8＋2×降溫升級，夾 0～4）；別人的、不是贓物、不同格子、沒碰到 0；
        /// 好幾台加起來、寫的時候夾在熱度以下；再包裝機要是自己的、今晚會跑、電夠才算。
        /// </summary>
        static void HeatDrops()
        {
            foreach (var (up, want) in new[] { (0, 8), (1, 10), (2, 12), (4, 16), (5, 16), (-1, 8) })
                Eq(MachineLogic.RepackagerHeatPerSide(up), want, $"降溫升級 {up} 次：每邊 {want}");
            foreach (var (sides, up, want) in new[] { (1, 0, 8), (2, 0, 16), (4, 0, 32), (5, 0, 32), (8, 0, 32), (3, 2, 36), (4, 4, 64), (0, 4, 0), (-1, 0, 0) })
                Eq(MachineLogic.RepackagerHeatDrop(true, true, sides, up), want, $"碰到 {sides} 邊、升級 {up}：降 {want}");
            Eq(MachineLogic.RepackagerHeatDrop(true, false, 2, 0), 0, "別人的贓物：0");
            Eq(MachineLogic.RepackagerHeatDrop(false, true, 2, 0), 0, "不是贓物：0");
            // 不同格子的東西不能比（格子座標）：只走再包裝機自己那一格，在 AmmoRepackSource 查原始碼
            // 兩台加起來（StoreScan 的表照 MachineRules.AddHeatDrops 一台一台加）、夾在熱度以下
            int sum = MachineLogic.RepackagerHeatDrop(true, true, 1, 0) + MachineLogic.RepackagerHeatDrop(true, true, 2, 4);
            Eq(sum, 8 + 32, "兩台：一台碰 1 邊沒升級 8、一台碰 2 邊升級 4 次 32：加起來 40");
            Eq(Rules.HeatDropShown(60, sum), 40, "熱度 60：寫 -40");
            Eq(Rules.HeatDropShown(30, sum), 30, "熱度 30：夾在熱度 -30");
            Eq(Rules.HeatDropShown(0, 16), 0, "熱度 0：不寫");
            Eq(Rules.HeatDropShown(60, 0), 0, "沒有再包裝機：不寫");
            Eq(Rules.HeatDropShown(60, -3), 0, "負數：不寫");
            // 再包裝機今晚會不會運作
            Check(MachineLogic.RepackagerWorksTonight(true, true, false), "自己的、今晚會跑、電夠：會運作");
            Check(!MachineLogic.RepackagerWorksTonight(false, true, false), "客人的：不運作");
            Check(!MachineLogic.RepackagerWorksTonight(true, false, false), "不在店裡各區：不運作");
            Check(!MachineLogic.RepackagerWorksTonight(true, true, true), "電不夠（電那行紅字、沒電池）：不運作");
            var noBattery = new MachineInfo { Power = PowerKind.Empty, Insufficient = true };
            Check(Rules.PowerStopsTonight(noBattery) && !MachineLogic.RepackagerWorksTonight(true, true, Rules.PowerStopsTonight(noBattery)), "沒電池：不運作");
            Check(!Rules.PowerStopsTonight(new MachineInfo { Power = PowerKind.Battery, Reason = Reason.NoStolen }), "PowerStopsTonight 不看原因");
            Check(Rules.StopsTonight(new MachineInfo { Power = PowerKind.Battery, Reason = Reason.NoStolen }), "StopsTonight 照舊看原因");
        }

        /// <summary>
        /// 熱度那行：紅字「熱度 60%」，有降的時候接綠字「-16」（&lt;color&gt; 只包數字，整行紅、打開格式標籤）；跟著「顯示贓物熱度」。
        /// </summary>
        static void HeatLines()
        {
            const string G = "<color=#AAEBAA>", E = "</color>";
            var plain = Rules.HeatLine(HantL, 60, 0);
            Eq(plain.Text, "熱度 60%", "沒有再包裝機：照舊");
            Check(plain.Color == LineColor.Red && !plain.RichText && plain.Kind == LineKind.Normal, "沒有再包裝機：紅字、一般的行");
            var drop = Rules.HeatLine(HantL, 60, 16);
            Eq(drop.Text, $"熱度 60% {G}-16{E}", "繁中長：熱度 60% 接綠字 -16");
            Eq(drop.Short, $"熱 60% {G}-16{E}", "繁中長的短寫法");
            Eq(drop.Prefix, "熱", "拆兩行的前綴照舊");
            Eq(drop.Value, $"60% {G}-16{E}", "拆兩行的數值帶綠字");
            Check(drop.Color == LineColor.Red && drop.RichText && drop.Kind == LineKind.Rich, "整行紅、打開格式標籤");
            Eq(FishRules.Hex(LineColor.Green), "AAEBAA", "綠字和收支的 +kJ 同一個綠 (170,235,170)");
            Eq(Rules.HeatLine(EnL, 60, 16).Text, $"Heat 60% {G}-16{E}", "英文長");
            Eq(Rules.HeatLine(En, 60, 16).Text, $"H 60% {G}-16{E}", "英文短");
            Eq(Rules.HeatLine(HantL, 10, 16).Text, $"熱度 10% {G}-10{E}", "降的比熱度多：夾在熱度");
            var x = new ItemExtras { Stolen = true, Heat = 60, HeatDrop = 16 };
            Eq(Rules.ExtraLines(HantL, x, new Display())[0].Text, $"熱度 60% {G}-16{E}", "ExtraLines 的熱度那行");
            Eq(Rules.ExtraLines(HantL, x, new Display { StolenHeat = false }).Count, 0, "「顯示贓物熱度」關掉：連綠字一起不寫");
            var body = Rules.WithExtras(new List<Line> { Line.Reason("缺料"), new Line("成品 3") }, HantL, x, new Display());
            Eq(string.Join(" / ", body.Select(l => l.Text)), $"缺料 / 熱度 60% {G}-16{E} / 成品 3", "照舊插在原因下面");
        }

        /// <summary>
        /// 熱度那行的綠字再拆一行：拆兩行以後「100% -32」還放不下時拆成「熱」「100%」「-32」；放得下不拆、換短放得下、拆兩行放得下都照舊；
        /// 沒有綠字的熱度行照舊兩行；量字只量會觸發的行、同一個字只量一次；Rows 的三行顏色與格式標籤；其他行不受影響。
        /// </summary>
        static void HeatTailSplit()
        {
            const string G = "<color=#AAEBAA>", E = "</color>";
            var heat = Rules.HeatLine(HantL, 100, 32);
            Eq(heat.ValueHead, "100%", "數值的第一段：100%");
            Eq(heat.ValueTail, $"{G}-32{E}", "數值的第二段：綠字的 -32");
            Eq(heat.Value, $"100% {G}-32{E}", "拆兩行的數值照舊");
            Check(Rules.HeatLine(HantL, 100, 0).ValueTail == null && Rules.HeatLine(HantL, 100, 0).ValueHead == null, "沒有綠字：不分兩段");
            Check(Rules.ExtraLines(HantL, new ItemExtras { Durability = 5, DurabilityMax = 400, HasDurability = true }, new Display()).All(l => l.ValueTail == null), "其他行沒有兩段");
            // 假的量字：每個字 1 寬、格式標籤不算（打開的狀態量）
            float Measure(string t, bool rich) => System.Text.RegularExpressions.Regex.Replace(t, "<[^>]+>", "").Length;
            var lines = new List<Line> { heat };
            // 熱度 100% -32（11）、熱 100% -32（10）、100% -32（8）、100%（4）
            Eq(Rules.ChooseForm(lines, 11f, Measure), LabelForm.Normal, "放得下：不拆");
            Eq(Rules.ChooseForm(lines, 10f, Measure), LabelForm.Short, "換短放得下：熱 100% -32");
            Eq(Rules.ChooseForm(lines, 8f, Measure), LabelForm.Split, "拆兩行放得下：熱／100% -32");
            Eq(Rules.ChooseForm(lines, 7.9f, Measure), LabelForm.SplitTail, "拆兩行還放不下：綠字再拆一行");
            Eq(Rules.ChooseForm(lines, 2f, Measure), LabelForm.SplitTail, "100% 自己也放不下（大字）：照樣拆三行，100% 伸出去");
            Eq(string.Join(" / ", Rules.Rows(lines, LabelForm.SplitTail).Select(r => r.Text)), $"熱 / 100% / {G}-32{E}", "三行：熱／100%／-32");
            Check(Rules.Rows(lines, LabelForm.SplitTail).All(r => r.Color == LineColor.Red && r.RichText), "三行都是紅字的行、打開格式標籤（-32 自己有綠色的標籤）");
            Eq(string.Join(" / ", Rules.Rows(lines, LabelForm.Split).Select(r => r.Text)), $"熱 / 100% {G}-32{E}", "Split 照舊兩行");
            // 沒有綠字的熱度行：拆兩行就好，不會變成 SplitTail
            var plain = new List<Line> { Rules.HeatLine(HantL, 100, 0) };
            Eq(Rules.ChooseForm(plain, 2f, Measure), LabelForm.Split, "沒有綠字：拆兩行（數值放不下照舊伸出去）");
            Eq(string.Join(" / ", Rules.Rows(plain, LabelForm.SplitTail).Select(r => r.Text)), "熱 / 100%", "沒有綠字的行就算排法是 SplitTail 也只拆兩行");
            // 和別的有前綴的行在一起：別的行觸發拆兩行，熱度的數值放不下才拆三行
            var dur = Rules.ExtraLines(HantL, new ItemExtras { Durability = 320, DurabilityMax = 400, HasDurability = true }, new Display())[0];
            var mixed = new List<Line> { heat, dur };
            Eq(Rules.ChooseForm(mixed, 7.9f, Measure), LabelForm.SplitTail, "耐 320（5）放得下、熱度的數值放不下：拆三行");
            Eq(string.Join(" / ", Rules.Rows(mixed, LabelForm.SplitTail).Select(r => r.Text)), $"熱 / 100% / {G}-32{E} / 耐 / 320", "耐久照舊拆兩行");
            // 只量會觸發的行、同一個字只量一次
            var measured = new List<string>();
            Rules.ChooseForm(lines, 100f, (t, rich) => { measured.Add(t); return Measure(t, rich); });
            Eq(string.Join("|", measured), $"熱度 100% {G}-32{E}", "放得下：只量長的那一行");
            measured.Clear();
            Rules.ChooseForm(new List<Line> { heat, heat }, 1f, (t, rich) => { measured.Add(t); return Measure(t, rich); });
            Eq(measured.Count, measured.Distinct().Count(), "同一個字只量一次");
            Check(measured.Contains($"100% {G}-32{E}") && !measured.Contains("100%") && !measured.Contains($"{G}-32{E}"), "拆三行的判斷只量數值（100%、-32 不另外量）");
            measured.Clear();
            Rules.ChooseForm(lines, 8f, (t, rich) => { measured.Add(t); return Measure(t, rich); });
            Check(measured.Contains($"100% {G}-32{E}"), "拆兩行時量數值");
            measured.Clear();
            Rules.ChooseForm(new List<Line> { dur }, 1f, (t, rich) => { measured.Add(t); return Measure(t, rich); });
            Check(!measured.Contains("320"), "沒有綠字的行不量數值");
            // 英文
            var en = new List<Line> { Rules.HeatLine(EnL, 60, 16) };
            Eq(string.Join(" / ", Rules.Rows(en, LabelForm.SplitTail).Select(r => r.Text)), $"H / 60% / {G}-16{E}", "英文：H／60%／-16");
            // AsReason 帶著兩段（濾材那種另外組好的行；照理熱度不會是原因，留著是讓行的資料不掉）
            Eq(heat.AsReason().ValueTail, heat.ValueTail, "AsReason 帶著兩段");
        }

        /// <summary>
        /// 新字：9 種語言都有、en／zh／zh-Hant 照定稿；原因和現有的差不多長；Strings 取得到；「顯示贓物熱度」的說明補一句、例子照舊只寫熱度。
        /// 另外 6 種語言照各語言遊戲的物品名（Item.json）擬的字也釘住，改了要一起改這裡。
        /// </summary>
        static void AmmoRepackWords()
        {
            var keys = new[] { "info_reason_no_projectile", "info_reason_no_powder", "info_reason_no_casing", "info_reason_no_primer", "info_reason_no_stolen" };
            var want = new Dictionary<string, string[]>
            {
                ["en"] = new[] { "No projectile", "No powder", "No casing", "No primer", "No stolen items" },
                ["zh"] = new[] { "缺弹头", "缺火药", "缺弹壳", "缺底火", "没有赃物" },
                ["zh-Hant"] = new[] { "缺彈頭", "缺火藥", "缺彈殼", "缺底火", "沒有贓物" },
                ["de"] = new[] { "Kein Geschoss", "Kein Pulver", "Keine Hülse", "Keine Zündkapsel", "Keine Diebesware" },
                ["es"] = new[] { "Sin proyectil", "Sin pólvora", "Sin casquillo", "Sin pistón", "Sin objeto robado" },
                ["fr"] = new[] { "Sans projectile", "Sans poudre", "Sans douille", "Sans amorce", "Sans objet volé" },
                ["ja"] = new[] { "弾丸なし", "火薬なし", "薬莢なし", "雷管なし", "盗品なし" },
                ["pl"] = new[] { "Brak pocisku", "Brak prochu", "Brak łuski", "Brak spłonki", "Brak kradzionych" },
                ["ru"] = new[] { "Нет снаряда", "Нет пороха", "Нет гильзы", "Нет капсюля", "Нет краденого" },
            };
            // 彈藥、清洗天數：長 2 天、短 2 天、長 1 天、長 5 天；清洗長 3 天、短 3 天、長 1 天
            var days = new Dictionary<string, string[]>
            {
                ["en"] = new[] { "Ammo 2 days", "Ammo 2d", "Ammo 1 day", "Ammo 5 days", "Cleaning 3 days", "Clean 3d", "Cleaning 1 day" },
                ["zh"] = new[] { "弹药2天", "弹药2天", "弹药1天", "弹药5天", "清洗3天", "清洗3天", "清洗1天" },
                ["zh-Hant"] = new[] { "彈藥2天", "彈藥2天", "彈藥1天", "彈藥5天", "清洗3天", "清洗3天", "清洗1天" },
                ["de"] = new[] { "Munition 2 Tage", "Mun. 2T", "Munition 1 Tag", "Munition 5 Tage", "Säuberung 3 Tage", "Säub. 3T", "Säuberung 1 Tag" },
                ["es"] = new[] { "Munición 2 días", "Mun. 2d", "Munición 1 día", "Munición 5 días", "Limpieza 3 días", "Limp. 3d", "Limpieza 1 día" },
                ["fr"] = new[] { "Munitions 2 jours", "Mun. 2j", "Munitions 1 jour", "Munitions 5 jours", "Nettoyage 3 jours", "Nett. 3j", "Nettoyage 1 jour" },
                ["ja"] = new[] { "弾薬2日", "弾薬2日", "弾薬1日", "弾薬5日", "洗浄3日", "洗浄3日", "洗浄1日" },
                ["pl"] = new[] { "Amunicja 2 dni", "Amun. 2d", "Amunicja 1 dzień", "Amunicja 5 dni", "Czyszczenie 3 dni", "Czysz. 3d", "Czyszczenie 1 dzień" },
                ["ru"] = new[] { "Патроны 2 дня", "Патр. 2д", "Патроны 1 день", "Патроны 5 дней", "Очистка 3 дня", "Очист. 3д", "Очистка 1 день" },
            };
            var reasons = new[] { Reason.NoProjectile, Reason.NoPowder, Reason.NoCasing, Reason.NoPrimer, Reason.NoStolen };
            foreach (var (lang, words) in want)
            {
                var csv = ReadCsv(Path.Combine(Loc.LocalizationDir, lang + ".csv"));
                for (int i = 0; i < keys.Length; i++)
                    Eq(csv.TryGetValue(keys[i], out var v) ? v : null, words[i], $"{lang}.csv {keys[i]}");
                // 原因和現有的原因差不多長（照最長的現有原因，多 2 個字以內；原因沒有前綴、放不下時伸出去）
                int longest = csv.Where(kv => kv.Key.StartsWith("info_reason_", StringComparison.Ordinal) && !keys.Contains(kv.Key)).Max(kv => kv.Value.Length);
                for (int i = 0; i < 5; i++)
                    Check(words[i].Length <= longest + 2, $"{lang}「{words[i]}」：和現有的原因差不多長（最長 {longest}）");
                var s = LangStrings.For(lang);
                var dw = days[lang];
                Eq(Rules.AmmoDaysLine(s, 2).Text, dw[0], $"{lang} 彈藥天數（長）");
                Eq(Rules.AmmoDaysLine(s, 2).Short, dw[1], $"{lang} 彈藥天數（短）");
                Eq(Rules.AmmoDaysLine(s.Short, 2).Text, dw[1], $"{lang} 短前綴那份");
                Eq(Rules.AmmoDaysLine(s, 1).Text, dw[2], $"{lang} 彈藥 1 天（單數）");
                Eq(Rules.AmmoDaysLine(s, 5).Text, dw[3], $"{lang} 彈藥 5 天");
                Eq(Rules.CleaningLine(s, 3).Text, dw[4], $"{lang} 清洗天數（長）");
                Eq(Rules.CleaningLine(s, 3).Short, dw[5], $"{lang} 清洗天數（短）");
                Eq(Rules.CleaningLine(s, 1).Text, dw[6], $"{lang} 清洗 1 天（單數）");
                Check(Rules.AmmoDaysLine(s, 100).Text.Contains("99+") && Rules.CleaningLine(s, 100).Short.Contains("99+"), $"{lang} 99+");
                Check(dw[0].Length >= dw[1].Length && dw[4].Length >= dw[5].Length, $"{lang}：短的不比長的長");
                for (int i = 0; i < 5; i++)
                {
                    Eq(s.ReasonText(reasons[i]), words[i], $"{lang} Strings 取得到 {reasons[i]}");
                    Eq(s.Short.ReasonText(reasons[i]), words[i], $"{lang} 短前綴那份也一樣（原因沒有前綴）");
                }
            }
            // 單複數的邊界（pl、ru 三種字形）
            Eq(Rules.AmmoDaysLine(LangStrings.For("ru"), 21).Text, "Патроны 21 день", "俄文 21：單數形");
            Eq(Rules.AmmoDaysLine(LangStrings.For("ru"), 12).Text, "Патроны 12 дней", "俄文 12：many");
            Eq(Rules.AmmoDaysLine(LangStrings.For("pl"), 22).Text, "Amunicja 22 dni", "波蘭文 22：few");
            Eq(Rules.CleaningLine(LangStrings.For("fr"), 0).Text, "Nettoyage 0 jour", "法文 0：one（照理不會寫 0 天，只看字形）");
            Eq(Rules.AmmoDaysLine(LangStrings.For("de"), 100).Text, "Munition 99+ Tage", "德文 99+：複數形");
            // 「顯示贓物熱度」的說明：補一句，例子照舊只寫熱度
            var tips = new Dictionary<string, string>
            {
                ["en"] = "Show the heat of a stolen item in red. When it touches a Repackager that will run tonight, also show in green how much it will drop tonight.\nShort: {0}\nLong: {1}",
                ["zh"] = "用红色显示赃物的热度；贴着今晚会运作的再包装机时，后面用绿色写今晚会被降多少。\n短：{0}\n长：{1}",
                ["zh-Hant"] = "用紅色顯示贓物的熱度；貼著今晚會運作的再包裝機時，後面用綠色寫今晚會被降多少。\n短：{0}\n長：{1}",
            };
            foreach (var (lang, tip) in tips)
            {
                var csv = ReadCsv(Path.Combine(Loc.LocalizationDir, lang + ".csv"));
                Eq((csv.TryGetValue("cfg_stolen_heat_tip", out var v) ? v : "").Replace("\\n", "\n"), tip, $"{lang} cfg_stolen_heat_tip 照定稿");
            }
            Eq(Tips.StolenHeat(LangStrings.For("zh-Hant")), "用紅色顯示贓物的熱度；貼著今晚會運作的再包裝機時，後面用綠色寫今晚會被降多少。\n短：熱 45%\n長：熱度 45%",
                "繁中說明：例子照舊只寫熱度");
            foreach (var lang in new[] { "de", "es", "fr", "ja", "pl", "ru" })
            {
                var csv = ReadCsv(Path.Combine(Loc.LocalizationDir, lang + ".csv"));
                string tip = csv.TryGetValue("cfg_stolen_heat_tip", out var v) ? v : "";
                Check(tip.Contains("{0}") && tip.Contains("{1}") && !tip.Contains("-16"), $"{lang} cfg_stolen_heat_tip：兩個例子照舊、沒有 -16");
                string repack = new Dictionary<string, string> { ["de"] = "Neuverpacker", ["es"] = "embaladora", ["fr"] = "reconditionneuse", ["ja"] = "リパッケージャー", ["pl"] = "pakowark", ["ru"] = "переупаковщик" }[lang];
                Check(tip.Contains(repack), $"{lang} cfg_stolen_heat_tip：用遊戲的再包裝機名稱（{repack}；句中照遊戲的譯文小寫，德文名詞大寫）");
            }
        }

        /// <summary>
        /// 碰 Unity 那一半只讀原始碼查：彈藥復裝機的格子與讀法（不複製的 tag、零件先看 IsTag 與擁有權、只排彈頭）、清洗只在要用時讀、空機器的五格、
        /// 再包裝機的原因、贓物的綠字（只走再包裝機那一格、IsAdjacent 最後、電照紅字的判斷、表存在快照裡、只問自己的贓物）、
        /// 不叫 AmmoPressHelper（每晚點數叫遊戲的，退路讀 tag）、RepackagerHelper.GetTargets、DirectoryMaster。
        /// </summary>
        static void AmmoRepackSource()
        {
            string root = Path.GetFullPath(Path.Combine(SourceDir(), "..", ".."));
            string Src(string name) => File.ReadAllText(Path.Combine(root, "mod", "src", name));
            string Code(string raw) => Regex.Replace(Regex.Replace(Regex.Replace(raw, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", ""), @"""(?:[^""\\\n]|\\.)*""", @"""""");
            string rules = Src("MachineRules.cs");
            string fill = Body(rules, "static void Fill(MachineKind kind, GameItem m, MachineFacts f, ReadContext ctx)");
            Check(fill.Contains("case MachineKind.AmmoPress:\n                    FillAmmoPress(m, f, ctx);\n                    return;"), "Fill：彈藥復裝機交給 FillAmmoPress");
            Check(fill.Contains("case MachineKind.Repackager:") && fill.Contains("f.HasInput = RepackagerHasTargets(m);"), "Fill：再包裝機的有沒有贓物照 RepackagerHasTargets");
            string ammo = Body(rules, "static void FillAmmoPress(GameItem m, MachineFacts f, ReadContext ctx)");
            Check(ammo.Contains("var projectile = Inv(m, 1);") && ammo.Contains("var powder = Inv(m, 2);") && ammo.Contains("var casing = Inv(m, 3);")
                && ammo.Contains("var primer = Inv(m, 4);") && ammo.Contains("var clean = Inv(m, 6);")
                && ammo.Contains("if (projectile == null || powder == null || casing == null || primer == null || clean == null) return;"),
                "FillAmmoPress：格子照 MachineAmmoPress 的 *_STORAGE_INDEX（1 彈頭、2 火藥、3 彈殼、4 底火、6 清洗輸入），拿不到當作有事做");
            Check(ammo.Contains("f.State = ItemReader.TagString(m, StateTag);") && ammo.Contains("bool working = f.State == MachineLogic.StateWorking;")
                && ammo.Contains("if (!working) f.AmmoShortage = MachineLogic.AmmoShortage(_projectiles, _powders, _casings, _primers, out _);"),
                "FillAmmoPress：狀態用 TagString（不複製），在裝一發時不挑新的一發");
            Check(ammo.Contains("if (!working || progress)"), "FillAmmoPress：不在裝一發，或要寫彈藥天數時才讀四格（在裝一發也要模擬之後的每一發）");
            Check(ammo.Contains("if (progress && f.AmmoShortage == Reason.None)")
                && ammo.Contains("f.AmmoDays = MachineLogic.AmmoLoadDays(working, working ? ItemReader.TagInt(m, ProgressCurrentTag) : 0, working ? ItemReader.TagInt(m, ProgressTargetTag) : 0,")
                && ammo.Contains("_projectiles, _powders, _casings, _primers, speed);"),
                "FillAmmoPress：顯示進度開著、裝填做得了時模擬彈藥天數；在裝的那一發用 TagInt 讀進度");
            int simAt = ammo.IndexOf("f.AmmoDays = MachineLogic.AmmoLoadDays(", StringComparison.Ordinal), clearAt = ammo.IndexOf("_projectiles.Clear();", StringComparison.Ordinal);
            Check(simAt > 0 && clearAt > simAt, "FillAmmoPress：模擬完才清掉四個清單");
            Check(ammo.Contains("if (f.AmmoShortage == Reason.None && !progress) return;"), "FillAmmoPress：開得了、不寫進度時不讀清洗輸入格");
            Check(ammo.Contains("bool cleaning = ItemReader.TagString(m, AmmoCleanOutputTag).Length > 0;") && ammo.Contains("if (MachineLogic.AmmoCleanable(p)) { pending = true; break; }")
                && ammo.Contains("f.CleanPending = pending;"), "FillAmmoPress：清洗中或有會洗的用過彈殼＝今晚會清洗");
            Check(ammo.Contains("int speed = progress ? AmmoSpeed(m) : 0;") && Regex.Matches(ammo, @"\bAmmoSpeed\(").Count == 1
                && ammo.Contains("f.CleaningDays = MachineLogic.AmmoCleaningDays(left, speed);"),
                "FillAmmoPress：兩邊的每晚點數問 AmmoSpeed（遊戲的 GetSpeed），只在進度開著時問一次");
            // 每晚點數叫遊戲的 GetSpeed：不內聯的小方法裡叫，例外在呼叫端接得到；出錯一次就不再叫、改讀 CURRENT_PROCESSING_SPEED_TAG；
            // 自己不留 40、80 這種基準值（猜錯一條分支就是錯的天數）
            string speedBody = Body(rules, "static int AmmoSpeed(GameItem m)");
            Check(speedBody.Contains("if (!_ammoSpeedFailed)") && speedBody.Contains("try { return GameAmmoSpeed(m); }")
                && speedBody.Contains("_ammoSpeedFailed = true;") && speedBody.Contains("ItemQuickInfoMod.LogOnce(")
                && speedBody.Contains("return Math.Max(0, ItemReader.TagInt(m, ProcessingSpeedTag));"),
                "AmmoSpeed：叫 GameAmmoSpeed，出錯記一次、之後讀 CURRENT_PROCESSING_SPEED_TAG（最少 0）");
            // 接 Exception（遊戲拿掉方法是 MissingMethodException、拿掉類別是 TypeLoadException、改成不公開是 MethodAccessException，只接一種會漏）
            Check(speedBody.Contains("catch (Exception e)"), "AmmoSpeed：接所有的例外");
            // GameAmmoSpeed 只在 AmmoSpeed 的 try 裡叫：別處直接叫的話 JIT 的例外沒人接，也不會切到退路（定義一次＋呼叫一次）
            Eq(Regex.Matches(Code(rules), @"\bGameAmmoSpeed\(").Count, 2, "GameAmmoSpeed 只有 AmmoSpeed 叫");
            Check(Regex.IsMatch(rules, @"\[MethodImpl\(MethodImplOptions\.NoInlining\)\]\s*static int GameAmmoSpeed\(GameItem m\) => AmmoPressHelper\.GetSpeed\(m\);"),
                "GameAmmoSpeed：不內聯，只叫遊戲的 AmmoPressHelper.GetSpeed");
            Check(rules.Contains("static bool _ammoSpeedFailed;") && Regex.Matches(Code(rules), @"AmmoPressHelper\.").Count == 1,
                "MachineRules 只在 GameAmmoSpeed 叫 AmmoPressHelper（註解不算）");
            string logicSrc = Src("MachineLogic.cs");
            Check(!logicSrc.Contains("AmmoPressSpeed") && !logicSrc.Contains("AmmoBaseSpeed") && !logicSrc.Contains("AmmoSpeedStep"),
                "MachineLogic 不再自己算每晚點數");
            Check(!ammo.Contains("GetProgress(") && !ammo.Contains("StartTarget"), "FillAmmoPress：不叫 GetProgress（GetTagReadonly）、不再填 StartTarget（彈藥天數不走一般機器的進度）");
            Check(rules.Contains("ProgressCurrentTag = \"MACHINE_PROGRESS_CURRENT_TAG\", ProgressTargetTag = \"MACHINE_PROGRESS_TARGET_TAG\";"), "在裝的那一發的進度 tag 照遊戲的常數");
            // 模擬不配置記憶體：MachineLogic.AmmoLoadDays 與挑一發的小方法裡沒有 new、沒有 LINQ
            string logic = Code(Src("MachineLogic.cs"));
            foreach (var sig in new[] { "internal static long AmmoLoadDays(", "static int AmmoFindRound(", "internal static AmmoPart AmmoConsumed(AmmoPart p)" })
            {
                int at = logic.IndexOf(sig, StringComparison.Ordinal);
                Check(at > 0, $"MachineLogic 有 {sig}");
                if (at < 0) continue;
                int open = logic.IndexOf('{', at), depth = 0, end = open;
                for (; end < logic.Length; end++)
                {
                    if (logic[end] == '{') depth++;
                    else if (logic[end] == '}' && --depth == 0) break;
                }
                string body = logic.Substring(open, end - open);
                Check(!Regex.IsMatch(body, @"\bnew\b") && !body.Contains(".Select(") && !body.Contains(".Where(") && !body.Contains("=>"), $"{sig}：不配置記憶體（沒有 new、LINQ、lambda）");
            }
            string parts = Body(rules, "static void ReadParts(GameInventory inv, List<AmmoPart> into)");
            Eq(Regex.Matches(parts, @"\.childItems\b").Count, 1, "ReadParts：一格的清單只讀一次");
            int shapeAt = parts.IndexOf("var shape = it.modifiedShape;", StringComparison.Ordinal), componentAt = parts.IndexOf("if (p.Component)", StringComparison.Ordinal);
            Check(shapeAt > 0 && shapeAt < componentAt && Regex.Matches(parts, @"modifiedShape").Count == 1,
                "ReadParts：每一件都讀形狀（料斗、別人的也是），在看是不是零件之前（遊戲 InGridOrder 整格一起排）");
            Check(parts.Contains("p.HasAmmoId = ItemReader.TagString(it, AmmoIdTag).Length > 0;"), "ReadParts：彈頭讀子彈的 id 是不是空的（TagString）");
            Check(parts.Contains("var p = new AmmoPart { Component = it.IsTag(ComponentTag) };") && parts.Contains("if (p.Component && p.Owned)"),
                "ReadParts：先看是不是零件、是不是自己的，不是的後面不讀");
            foreach (var (name, body) in new[] { ("FillAmmoPress", ammo), ("ReadParts", parts) })
                Check(!body.Contains("GetTagReadonly") && !body.Contains("AmmoPressHelper") && !body.Contains("GetMachineState"), $"{name}：不用會複製的 GetTagReadonly、不叫 AmmoPressHelper");
            Check(rules.Contains("const string StateTag = \"MACHINE_STATE_TAG\"") && rules.Contains("ComponentTag = \"RELOAD_COMPONENT_TAG\"")
                && rules.Contains("ComponentKindTag = \"RELOAD_COMPONENT_KIND_STRING\"") && rules.Contains("ComponentSingleTag = \"RELOAD_COMPONENT_SINGLE_TAG\"")
                && rules.Contains("UseCountTag = \"CURRENT_USE_COUNT_INT\"") && rules.Contains("CaliberTag = \"RELOAD_COMPONENT_CALIBER_INT\"")
                && rules.Contains("PowderUsesTag = \"RELOAD_PROJECTILE_POWDER_USES_INT\"") && rules.Contains("ProjectileWorkTag = \"RELOAD_PROJECTILE_WORK_INT\"") && rules.Contains("AmmoIdTag = \"RELOAD_PROJECTILE_AMMO_ID_STRING\"")
                && rules.Contains("CleanIdTag = \"RELOAD_USED_CASING_CLEAN_ID_STRING\"") && rules.Contains("CleanWorkTag = \"RELOAD_USED_CASING_WORK_INT\"")
                && rules.Contains("AmmoCleanTargetTag = \"AMMO_PRESS_CLEAN_TARGET_INT\"") && rules.Contains("AmmoCleanProgressTag = \"AMMO_PRESS_CLEAN_PROGRESS_INT\"")
                && rules.Contains("ProcessingSpeedTag = \"CURRENT_PROCESSING_SPEED_TAG\"") && rules.Contains("RepackagerHeatUpgradeTag = \"REPACKAGER_HEAT_UPGRADE_COUNT_INT\""),
                "tag 名稱照遊戲的常數");
            Check(Src("MachineLogic.cs").Contains("AmmoProjectile = \"projectile\", AmmoPowder = \"powder\", AmmoCasing = \"casing\", AmmoPrimer = \"primer\", AmmoUsedCasing = \"used_casing\""),
                "零件種類照遊戲的 KIND_*");
            // 空機器：五格（料斗算有放，照 Empty）
            string empty = Body(rules, "static bool InputsEmpty(MachineKind kind, GameItem m)");
            Check(empty.Contains("case MachineKind.AmmoPress:\n                    return Empty(Body(m, 1)) && Empty(Body(m, 2)) && Empty(Body(m, 3)) && Empty(Body(m, 4)) && Empty(Body(m, 6));"),
                "InputsEmpty：彈藥復裝機看 1、2、3、4、6 五格");
            Check(!empty.Contains("MachineKind.Repackager"), "InputsEmpty：再包裝機不看格子（MachineLogic.Status 照原因帶記號）");
            // 進度：彈藥、清洗兩行的天數，不走一般機器的剩幾天
            string read = Body(rules, "internal static MachineInfo Read(GameItem m, ReadContext ctx)");
            Check(read.Contains("if (kind == MachineKind.AmmoPress)\n            {\n                info.AmmoDays = facts.AmmoDays;\n                info.CleaningDays = facts.CleaningDays;\n                return info;\n            }"),
                "Read：彈藥復裝機照抄彈藥、清洗天數，不走下面一般機器的剩幾天");
            int progressOff = read.IndexOf("if (!ctx.D.MachineProgress) return info;", StringComparison.Ordinal), ammoAt = read.IndexOf("if (kind == MachineKind.AmmoPress)", StringComparison.Ordinal);
            Check(progressOff > 0 && ammoAt > progressOff, "Read：「顯示進度」關掉時先回去");
            Check(read.Contains("int draw = Rules.TonightDraw(facts.RunsTonight, info.Reason, info.Insufficient, power.Use, facts.CleanPending);"),
                "Read：今晚的耗電照判斷完的原因（缺電時不扣、缺料卻會清洗時扣）");
            // 贓物的綠字
            string drops = Body(rules, "internal static void AddHeatDrops(GameItem tool, ReadContext ctx, Dictionary<GameItem, int> drops)");
            Check(drops.Contains("var grid = tool.parentInventory;") && drops.Contains("foreach (var item in grid.childItems)")
                && Regex.Matches(drops, @"\bforeach\b").Count == 1 && !drops.Contains("FindAllChildren") && !drops.Contains("_all"),
                "AddHeatDrops：只走再包裝機自己那一格的 childItems（不同格子的東西不比，格子座標不能比）");
            Eq(Regex.Matches(drops, @"\.childItems\b").Count, 1, "AddHeatDrops：清單只讀一次");
            Check(drops.Contains("ReadPower(tool, battery, power, ctx, null, true);")
                && drops.Contains("if (!MachineLogic.RepackagerWorksTonight(GeneralHelper.IsItemOwned(tool), ctx.RunsTonight(tool), Rules.PowerStopsTonight(power))) return;"),
                "AddHeatDrops：自己的、今晚會跑、電夠（和紅字同一個判斷，照算早充）");
            Check(drops.Contains("if (item == null || item == tool || !StolenHelper.IsStolenItem(item) || !GeneralHelper.IsItemOwned(item)) continue;")
                && drops.Contains("MachineLogic.RepackagerHeatDrop(true, true, RepackagerHelper.CountTouchingSides(tool, item), upgrades);")
                && drops.Contains("if (drop <= 0 || !tool.IsAdjacent(item)) continue;"),
                "AddHeatDrops：先看自己的贓物、再數邊，IsAdjacent 最後看");
            Check(drops.Contains("int upgrades = ItemReader.TagInt(tool, RepackagerHeatUpgradeTag);") && !drops.Contains("GetTagReadonly") && !drops.Contains("GetTargets"),
                "AddHeatDrops：升級用 TagInt 讀，不叫 GetTargets");
            string scan = Src("StoreScan.cs");
            string heatOf = Body(scan, "internal int HeatDropOf(GameItem item, ReadContext ctx)");
            Check(heatOf.Contains("if (_heatDrops == null) BuildHeatDrops(ctx);"), "StoreScan.HeatDropOf：第一次問到才建表");
            string build = Body(scan, "void BuildHeatDrops(ReadContext ctx)");
            Check(build.Contains("if (item == null || item.identifier != MachineLogic.RepackagerId) continue;") && build.Contains("MachineRules.AddHeatDrops(item, ctx, drops);")
                && build.Contains("catch (Exception e) { ItemQuickInfoMod.LogOnce(\"再包裝機今晚降的熱度\", e); }"), "StoreScan.BuildHeatDrops：只走全店的再包裝機、每台接住例外");
            Check(!Code(Body(scan, "internal void RefreshBoxes()")).Contains("_heatDrops"), "箱子每 2 秒的更新不丟綠字的表（跟著快照的壽命）");
            string reader = Src("ItemReader.cs");
            string extras = Body(reader, "static ItemExtras ReadExtras(GameItem item, ReadContext ctx, CageFacts? cage)");
            Check(extras.Contains("if (x.Heat > 0 && GeneralHelper.IsItemOwned(item)) x.HeatDrop = ctx.HeatDropOf(item);"), "ReadExtras：自己的贓物才查綠字（客人的不拿快照）");
            Check(reader.Contains("internal int HeatDropOf(GameItem item) => Snapshot().HeatDropOf(item, this);"), "ReadContext.HeatDropOf：經過這一輪的快照");
            // 不叫遊戲會建物品、會複製的方法
            foreach (var f in Directory.GetFiles(Path.Combine(root, "mod", "src"), "*.cs"))
            {
                string code = Code(File.ReadAllText(f));
                string name = Path.GetFileName(f);
                // AmmoPressHelper 只准 MachineRules.GameAmmoSpeed 叫 GetSpeed 這一次（只讀一個 int tag、不配置）；TryFindRound 那些每次建清單的不叫
                int allowed = name == "MachineRules.cs" ? 1 : 0;
                Check(Regex.Matches(code, @"\bAmmoPressHelper\b").Count == allowed && Regex.Matches(code, @"\bAmmoPressHelper\.GetSpeed\(").Count == allowed
                    && !Regex.IsMatch(code, @"\bGetTargets\b") && Regex.Matches(code, @"\bDirectoryMaster\b").Count == (name == "FirearmReader.cs" ? 2 : 0),
                    $"{name}：不叫 AmmoPressHelper（只有 MachineRules 叫 GetSpeed）、RepackagerHelper.GetTargets、DirectoryMaster（FirearmReader 的 Temp 例外，1.11.0 第二段）");
            }
        }
    }
}
