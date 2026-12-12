using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ProbablyStolenTooltipDelay.Verify
{
    /// <summary>
    /// 離線測試（不用開遊戲）：計時規則（TooltipGate）、提示訊息的秒數格式、
    /// 熱鍵的寫法、撞到遊戲的鍵、兩個鍵重複、什麼時候重新解析（Hotkey、Keymap、KeyRules、KeymapCache）、儲物協調器上一幀在忙也擋（BusyLatch）、介面字串挑語言（LocPick）、除錯模式列的 prefix 先後（PrefixOrder）、9 個語系檔的 key 一致（tools/locale_check.py 在根目錄的 check 也會查，這裡先擋）。
    /// 任何一項失敗就回傳非 0。執行：dotnet run --project mod\verify -c Release
    /// 時間用 1/64 秒一幀（二進位剛好表示得出來，比較「剛好等滿」時不會被 float 的誤差干擾）。
    /// </summary>
    static class Program
    {
        static int _fail, _pass;

        static void Check(bool ok, string what)
        {
            if (ok) _pass++;
            else { _fail++; Console.WriteLine("失敗：" + what); }
        }

        static void Eq<T>(T actual, T expected, string what) =>
            Check(EqualityComparer<T>.Default.Equals(actual, expected), $"{what}：預期「{expected}」，實際「{actual}」");

        const float Dt = 1f / 64f;
        const float D = 0.5f, N = 0.5f;

        static int Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            FirstStop();
            Sweep();
            ExactDelay();
            FrameGap();
            NextDelay();
            NextDelayZero();
            Hidden();
            DelayOffAndZero();
            BypassItemsTest();
            SharedChannels();
            PerOwner();
            EnterWait();
            LargeTime();
            ClampTest();
            FormatTest();
            KeyNameTest();
            HotkeyTest();
            GameKeyTest();
            KeymapTest();
            KeymapCacheTest();
            BusyLatchTest();
            LocPickTest();
            PrefixOrderTest();
            CsvTest();
            Console.WriteLine($"離線測試：{_pass} 項通過、{_fail} 項失敗");
            return _fail == 0 ? 0 : 1;
        }

        /// <summary>同一個目標從 frame 開始連續停 frames 幀，回傳每一幀的回答。</summary>
        static List<Answer> Hover(TooltipGate g, Channel ch, object target, int startFrame, int frames, float delay = D, float next = N)
        {
            var list = new List<Answer>();
            for (int f = startFrame; f < startFrame + frames; f++) list.Add(g.Ask(ch, target, f * Dt, f, delay, next));
            return list;
        }

        /// <summary>第一次停在東西上：要等滿延遲（0.5 秒＝32 幀）才顯示，之後一直顯示。</summary>
        static void FirstStop()
        {
            var g = new TooltipGate();
            var a = Hover(g, g.Items, "A", 100, 40);
            Check(a[0].NewTarget, "第一幀算換了新目標");
            Check(!a[0].Chained, "第一次停不是接著看");
            Eq(a[0].Wait, D, "第一次停等「延遲」");
            Check(a.Take(32).All(x => !x.Show), "停不到 0.5 秒（前 32 幀）都不顯示");
            Check(a.Skip(32).All(x => x.Show), "停滿 0.5 秒起都顯示");
            Check(a.Skip(1).All(x => !x.NewTarget), "同一個目標停著不算換目標");
        }

        /// <summary>橫掃：每幀都換一個目標，永遠不顯示（掃過滿滿的容器不閃）。</summary>
        static void Sweep()
        {
            var g = new TooltipGate();
            bool any = false;
            for (int f = 1; f <= 600; f++) any |= g.Ask(g.Items, string.Intern("item" + (f % 7)), f * Dt, f, D, N).Show;
            Check(!any, "每幀換目標（10 秒）一次都不顯示");
            // 每 20 幀換一個（0.31 秒，比延遲短）也一樣（目標用 Intern 的字串：規則用 ReferenceEquals 比目標，和遊戲的物件一樣）
            any = false;
            for (int f = 1000; f <= 1600; f++) any |= g.Ask(g.Items, string.Intern("slow" + (f / 20)), f * Dt, f, D, N).Show;
            Check(!any, "每 0.31 秒換一個目標也不顯示");
        }

        /// <summary>同一個目標停住，剛好等滿延遲那一刻就顯示；差一點點不顯示。</summary>
        static void ExactDelay()
        {
            var g = new TooltipGate();
            Check(!g.Ask(g.Items, "A", 1.0f, 10, D, N).Show, "開始時不顯示");
            Check(!g.Ask(g.Items, "A", 1.49f, 11, D, N).Show, "停 0.49 秒不顯示");
            Check(g.Ask(g.Items, "A", 1.5f, 12, D, N).Show, "停剛好 0.5 秒顯示");
            // 延遲 1 秒
            var h = new TooltipGate();
            h.Ask(h.Objects, "X", 3.0f, 1, 1f, N);
            Check(!h.Ask(h.Objects, "X", 3.9f, 2, 1f, N).Show, "延遲 1 秒：停 0.9 秒不顯示");
            Check(h.Ask(h.Objects, "X", 4.0f, 3, 1f, N).Show, "延遲 1 秒：停 1 秒顯示");
            // 同一幀被問兩次不算跳號
            var k = new TooltipGate();
            k.Ask(k.Items, "A", 1.0f, 5, D, N);
            var again = k.Ask(k.Items, "A", 1.0f, 5, D, N);
            Check(!again.NewTarget, "同一幀同一個目標再問一次不算換目標");
        }

        /// <summary>
        /// 同一個目標斷一下（0.1 秒內）回來不算換目標：照樣從一開始停的時間算，顯示中的繼續顯示。斷超過 0.1 秒才重新計時。
        /// 很卡（一幀超過 0.1 秒）時，每幀都被問到的照樣不算換。
        /// </summary>
        static void FrameGap()
        {
            var g = new TooltipGate();
            Hover(g, g.Items, "A", 1, 20); // 停 20 幀（0.31 秒），還沒顯示
            var a = g.Ask(g.Items, "A", 22 * Dt, 22, D, N); // 跳過第 21 幀
            Check(!a.NewTarget && !a.Show, "等待中斷一幀：不算換目標，還沒停滿");
            var rest = Hover(g, g.Items, "A", 23, 40);
            Eq(rest.FindIndex(x => x.Show) + 23, 1 + 32, "斷一幀後照樣從一開始停的時間算，停滿 0.5 秒顯示");
            // 顯示中斷 0.05 秒（3 幀沒被問到）回來：照樣顯示，不藏
            var h = new TooltipGate();
            Hover(h, h.Items, "A", 1, 40); // 第 33 幀起顯示，最後一次在 40*Dt
            var b = h.Ask(h.Items, "A", 40 * Dt + 0.05f, 44, D, 0.25f);
            Check(b.Show && !b.NewTarget && !b.EnterWait, "顯示中斷 0.05 秒回來：照樣顯示");
            // 顯示中斷 0.2 秒回來：重新等（0.25 秒內顯示過，所以是接著看、等第二段）
            var k = new TooltipGate();
            Hover(k, k.Items, "A", 1, 40);
            var c = k.Ask(k.Items, "A", 40 * Dt + 0.2f, 53, D, 0.25f);
            Check(c.NewTarget && !c.Show && c.EnterWait, "顯示中斷 0.2 秒回來：算換新目標，藏一次、重新等");
            Check(c.Chained, "斷 0.2 秒：0.25 秒內有顯示過，是接著看");
            Eq(c.Wait, 0.25f, "斷 0.2 秒回來等第二段延遲");
            // 等待中斷 0.2 秒回來：重新計時
            var m = new TooltipGate();
            Hover(m, m.Items, "A", 1, 20); // 最後一次在 20*Dt，還沒顯示
            int fm = 20 + 13; // 13 幀 ≈ 0.203 秒
            var d = m.Ask(m.Items, "A", fm * Dt, fm, D, N);
            Check(d.NewTarget && !d.Chained, "等待中斷 0.2 秒回來：重新計時（沒顯示過，不是接著看）");
            var more = Hover(m, m.Items, "A", fm + 1, 40);
            Eq(more.FindIndex(x => x.Show) + fm + 1, fm + 32, "從回來的那一幀起算，停滿 0.5 秒才顯示");
            // 很卡：每幀 0.15 秒，但幀號連續（每幀都被問到）：不算換目標，停滿就顯示
            var s = new TooltipGate();
            var slow = new List<Answer>();
            for (int f = 1; f <= 6; f++) slow.Add(s.Ask(s.Items, "A", f * 0.15f, f, D, N));
            Check(slow.Skip(1).All(x => !x.NewTarget), "很卡（一幀 0.15 秒）但每幀都問到：不算換目標");
            Check(slow[4].Show, "很卡時照樣停滿 0.5 秒就顯示（第 5 幀＝0.6 秒）");
        }

        /// <summary>接著看下一個：最後一次顯示後 0.25 秒內換目標用第二段延遲，超過用第一段。</summary>
        static void NextDelay()
        {
            const float next = 0.25f;
            var g = new TooltipGate();
            Hover(g, g.Items, "A", 1, 40, D, next); // 第 33～40 幀顯示，最後一次顯示在 40*Dt
            // 0.2 秒後（中間經過空格，這個通道沒被問）換到 B
            int fb = 40 + 13; // 13 幀 ≈ 0.203 秒
            var b = g.Ask(g.Items, "B", fb * Dt, fb, D, next);
            Check(b.NewTarget && b.Chained, "0.2 秒內換目標算接著看");
            Eq(b.Wait, next, "接著看等第二段延遲");
            var bs = Hover(g, g.Items, "B", fb + 1, 30, D, next);
            Eq(bs.FindIndex(x => x.Show) + fb + 1, fb + 16, "接著看：停 0.25 秒（16 幀）就顯示");
            // 剛好 0.25 秒也算
            var h = new TooltipGate();
            h.Ask(h.Items, "A", 1.0f, 1, 0f, next); // 延遲 0：立刻顯示，最後一次顯示在 1.0
            var c = h.Ask(h.Items, "B", 1.25f, 20, D, next);
            Check(c.Chained, "剛好 0.25 秒換目標也算接著看");
            // 超過 0.25 秒用第一段
            var k = new TooltipGate();
            k.Ask(k.Items, "A", 1.0f, 1, 0f, next);
            var d = k.Ask(k.Items, "B", 1.3f, 30, D, next);
            Check(!d.Chained, "超過 0.25 秒不算接著看");
            Eq(d.Wait, D, "超過 0.25 秒等第一段延遲");
            // 第二段比第一段長也照設定（兩個秒數各自獨立）
            var m = new TooltipGate();
            m.Ask(m.Items, "A", 1.0f, 1, 0f, 1.5f);
            Eq(m.Ask(m.Items, "B", 1.1f, 2, D, 1.5f).Wait, 1.5f, "第二段可以比第一段長");
            // 接著看要從「最後一次顯示」算，不是從開始等的時候：A 顯示後移到 B 等了 0.3 秒還沒顯示，再換 C 就回到第一段
            var p = new TooltipGate();
            Hover(p, p.Items, "A", 1, 40, D, 1f); // 最後一次顯示在 40*Dt
            Hover(p, p.Items, "B", 41, 19, D, 1f); // 等第二段 1 秒，19 幀（0.3 秒）還沒顯示
            var q = p.Ask(p.Items, "C", 60 * Dt, 60, D, 1f);
            Check(!q.Chained, "上一個顯示的已經過了 0.3 秒，換到 C 不算接著看");
        }

        /// <summary>第二段 0＝立刻換：顯示過一個以後，掃到的每個都立刻顯示。</summary>
        static void NextDelayZero()
        {
            var g = new TooltipGate();
            Hover(g, g.Items, "A", 1, 40, D, 0f);
            bool all = true;
            for (int f = 41; f < 80; f++) all &= g.Ask(g.Items, "B" + f, f * Dt, f, D, 0f).Show;
            Check(all, "第二段 0：之後每幀換目標都立刻顯示");
            // 但一開始（還沒顯示過）照樣要等第一段
            var h = new TooltipGate();
            Check(!h.Ask(h.Items, "A", 1f, 1, D, 0f).Show, "第二段 0：第一個照樣要等第一段");
        }

        /// <summary>隱藏中永遠不顯示；切回顯示後從那一刻起等滿延遲；進入隱藏時只藏一次。</summary>
        static void Hidden()
        {
            var g = new TooltipGate();
            Hover(g, g.Items, "A", 1, 40); // 顯示中
            g.Hidden = true;
            var h = Hover(g, g.Items, "A", 41, 200, 0f, 0f);
            Check(h.All(x => !x.Show), "隱藏中：延遲 0 也不顯示");
            Check(h[0].EnterWait, "隱藏後的第一幀要藏一次（剛才還在顯示）");
            Check(h.Skip(1).All(x => !x.EnterWait), "隱藏中同一個目標不每幀藏");
            var o = g.Ask(g.Objects, "X", 300 * Dt, 300, D, N);
            Check(!o.Show, "隱藏中：店裡的物件也不顯示");
            g.DelayOff = true;
            Check(!g.Ask(g.Items, "A", 241 * Dt, 241, D, N).Show, "隱藏中：延遲關掉也不顯示");
            g.DelayOff = false;
            // 切回顯示：同一個目標停著，從切回的那一刻起等滿 0.5 秒
            g.Hidden = false;
            var s = Hover(g, g.Items, "A", 242, 40);
            Eq(s.FindIndex(x => x.Show) + 242, 241 + 32, "切回顯示後從最後一次隱藏的那一幀起等滿延遲");
            // 隱藏中換了目標再切回顯示：等第一段延遲（就算隱藏前剛顯示過、第二段是 0 也一樣）
            var k = new TooltipGate();
            Hover(k, k.Items, "A", 1, 40, D, 0f); // A 顯示到第 40 幀
            k.Hidden = true;
            var hb = Hover(k, k.Items, "B", 41, 5, D, 0f); // 隱藏中移到 B
            Check(hb[0].NewTarget && hb.All(y => !y.Show), "隱藏中換到 B：不顯示");
            k.Hidden = false;
            var sb = Hover(k, k.Items, "B", 46, 40, D, 0f);
            Check(!sb[0].Show && !sb[0].NewTarget, "切回顯示的那一幀：B 不是新目標，也還不顯示");
            Eq(sb[0].Wait, D, "切回顯示後等第一段延遲，不是接著看");
            Eq(sb.FindIndex(y => y.Show) + 46, 45 + 32, "從最後一次隱藏的那一幀起等滿 0.5 秒");
        }

        /// <summary>延遲關掉（熱鍵）或延遲設定 0：立刻顯示。</summary>
        static void DelayOffAndZero()
        {
            var g = new TooltipGate { DelayOff = true };
            bool all = true;
            for (int f = 1; f < 50; f++) all &= g.Ask(g.Items, "T" + f, f * Dt, f, D, N).Show;
            Check(all, "延遲關掉：每幀換目標都立刻顯示");
            var h = new TooltipGate();
            all = true;
            for (int f = 1; f < 50; f++) all &= h.Ask(h.Objects, "T" + f, f * Dt, f, 0f, N).Show;
            Check(all, "延遲 0：每幀換目標都立刻顯示（和原版一樣）");
            all = true;
            for (int f = 100; f < 150; f++) all &= h.Ask(h.Items, "U" + f, f * Dt, f, 0f, 2f).Show;
            Check(all, "延遲 0：第二段設多少都不用等");
            // 延遲開回來時，停著的目標已經停超過延遲，照樣顯示（不會突然藏起來）
            var k = new TooltipGate { DelayOff = true };
            Hover(k, k.Items, "A", 1, 40);
            k.DelayOff = false;
            Check(k.Ask(k.Items, "A", 41 * Dt, 41, D, N).Show, "延遲切回來時停著的目標照樣顯示");
            // 延遲剛切回來、停的時間還不夠：藏起來等滿（進入等待只藏一次）
            var m = new TooltipGate { DelayOff = true };
            Hover(m, m.Items, "A", 1, 10);
            m.DelayOff = false;
            var w = Hover(m, m.Items, "A", 11, 30);
            Check(!w[0].Show && w[0].EnterWait, "延遲切回來時停不到 0.5 秒：這一幀藏一次");
            Check(w.Skip(1).All(x => !x.EnterWait), "之後不再藏");
            Eq(w.FindIndex(x => x.Show) + 11, 1 + 32, "從一開始停的時間算，停滿 0.5 秒顯示");
            // 等待中按熱鍵關掉延遲：下一次問就顯示
            var n = new TooltipGate();
            Hover(n, n.Items, "A", 1, 10); // 停 10 幀，還在等
            n.DelayOff = true;
            var off = n.Ask(n.Items, "A", 11 * Dt, 11, D, N);
            Check(off.Show && !off.NewTarget, "等待中關掉延遲：立刻顯示");
        }

        /// <summary>
        /// 照 ItemTooltipPatch 真正的呼叫方式走一幀：BypassItems 回傳 true（延遲用不到）就放行、不問規則（遊戲照原版顯示，算成 Show），
        /// 不然才 Ask。回傳的 Answer 在捷徑那幾幀是 null。
        /// </summary>
        static Answer? ItemFrame(TooltipGate g, object target, int f, float delay = D, float next = N) =>
            g.BypassItems(delay) ? (Answer?)null : g.Ask(g.Items, target, f * Dt, f, delay, next);

        /// <summary>
        /// 物品那條延遲用不到時的捷徑（BypassItems）：捷徑那幾幀不問規則，同時忘掉記著的目標。0.1 秒內切成隱藏、或把延遲切回來，
        /// 下一次問到時要算新目標、進入等待（藏一次），不能接著捷徑之前的舊回答算（舊回答是「不顯示」時不藏、提示框凍在畫面上）。
        /// </summary>
        static void BypassItemsTest()
        {
            // 什麼時候走捷徑
            Check(!new TooltipGate().BypassItems(D), "延遲開著、不是 0：不走捷徑");
            Check(new TooltipGate().BypassItems(0f), "延遲 0：走捷徑");
            Check(new TooltipGate { DelayOff = true }.BypassItems(D), "延遲關掉：走捷徑");
            Check(!new TooltipGate { DelayOff = true, Hidden = true }.BypassItems(0f), "隱藏中：一律不走捷徑（要問規則才擋得住）");

            // 延遲 0、隱藏中快速連按兩下隱藏鍵（顯示 → 隱藏），兩次間隔 1～3 幀（60fps 下的連按、鍵盤彈跳）
            for (int gap = 1; gap <= 3; gap++)
            {
                var g = new TooltipGate { Hidden = true };
                for (int f = 1; f <= 40; f++) ItemFrame(g, "A", f, 0f);
                g.Hidden = false;
                bool bypassed = true;
                for (int f = 41; f < 41 + gap; f++) bypassed &= ItemFrame(g, "A", f, 0f) == null;
                Check(bypassed, $"延遲 0、切回顯示的 {gap} 幀：走捷徑（遊戲照原版顯示）");
                g.Hidden = true;
                var a = ItemFrame(g, "A", 41 + gap, 0f);
                Check(a.HasValue && !a.Value.Show && a.Value.EnterWait, $"延遲 0、隔 {gap} 幀又切成隱藏：這一幀藏一次（不凍在畫面上）");
            }

            // 延遲 0、顯示中（一直走捷徑）切成隱藏：下一幀藏
            var z = new TooltipGate();
            for (int f = 1; f <= 40; f++) ItemFrame(z, "A", f, 0f);
            z.Hidden = true;
            var zh = ItemFrame(z, "A", 41, 0f);
            Check(zh.HasValue && !zh.Value.Show && zh.Value.EnterWait, "延遲 0、顯示中切成隱藏：下一幀藏一次");

            // 等待中按延遲關（走捷徑、遊戲顯示），1～3 幀內再按隱藏：下一次問到要藏
            for (int gap = 1; gap <= 3; gap++)
            {
                var g = new TooltipGate();
                for (int f = 1; f <= 10; f++) ItemFrame(g, "A", f); // 停 10 幀，還在等
                g.DelayOff = true;
                for (int f = 11; f < 11 + gap; f++) ItemFrame(g, "A", f);
                g.Hidden = true;
                var a = ItemFrame(g, "A", 11 + gap);
                Check(a.HasValue && !a.Value.Show && a.Value.EnterWait, $"等待中按延遲關、隔 {gap} 幀按隱藏：藏一次");
            }

            // 等待中按延遲關，1～3 幀內又切回延遲開：滑鼠下的算新目標，藏一次、重新等滿第一段延遲
            for (int gap = 1; gap <= 3; gap++)
            {
                var g = new TooltipGate();
                for (int f = 1; f <= 10; f++) ItemFrame(g, "A", f);
                g.DelayOff = true;
                for (int f = 11; f < 11 + gap; f++) ItemFrame(g, "A", f);
                g.DelayOff = false;
                int start = 11 + gap;
                var w = new List<Answer>();
                for (int f = start; f < start + 40; f++) w.Add(ItemFrame(g, "A", f).Value);
                Check(w[0].NewTarget && !w[0].Show && w[0].EnterWait, $"等待中延遲關、隔 {gap} 幀切回開：算新目標、藏一次");
                Check(w.Skip(1).All(x => !x.EnterWait), $"隔 {gap} 幀切回開：之後不再藏");
                Eq(w.FindIndex(x => x.Show), 32, $"隔 {gap} 幀切回開：從切回的那一幀起等滿 0.5 秒");
            }

            // 顯示中（延遲開著、停滿了）按延遲關、1 幀後切回開：一樣算新目標、藏一次重新等
            var r = new TooltipGate();
            for (int f = 1; f <= 40; f++) ItemFrame(r, "A", f);
            r.DelayOff = true;
            ItemFrame(r, "A", 41);
            r.DelayOff = false;
            var rb = ItemFrame(r, "A", 42);
            Check(rb.HasValue && rb.Value.NewTarget && !rb.Value.Show && rb.Value.EnterWait, "顯示中延遲關、1 幀後切回開：藏一次、重新等");

            // 店裡的物件那條不受捷徑影響：停著的目標照樣接著算
            var o = new TooltipGate { DelayOff = true };
            for (int f = 1; f <= 10; f++) o.Ask(o.Objects, "Bed", f * Dt, f, D, N);
            o.BypassItems(D);
            var ob = o.Ask(o.Objects, "Bed", 11 * Dt, 11, D, N);
            Check(!ob.NewTarget && ob.Show, "捷徑只忘物品那條：店裡的物件照樣是同一個目標");
        }

        /// <summary>兩個通道共用「最近有提示框在顯示」：從物品移到店裡的物件也算接著看；各自的目標分開記。</summary>
        static void SharedChannels()
        {
            var g = new TooltipGate();
            Hover(g, g.Items, "A", 1, 40, D, 0.1f);
            var x = g.Ask(g.Objects, "Bed", 45 * Dt, 45, D, 0.1f);
            Check(x.Chained, "物品顯示後 0.08 秒移到店裡的物件：接著看");
            Eq(x.Wait, 0.1f, "店裡的物件等第二段");
            var h = new TooltipGate();
            Hover(h, h.Objects, "Gun", 1, 40, D, 0.1f);
            Check(h.Ask(h.Items, "A", 42 * Dt, 42, D, 0.1f).Chained, "店裡的物件顯示後移到物品：接著看");
            // 兩個通道的目標分開記：同一幀兩個都問，各自不算換目標
            var k = new TooltipGate();
            for (int f = 1; f <= 40; f++)
            {
                k.Ask(k.Items, "A", f * Dt, f, D, N);
                k.Ask(k.Objects, "Bed", f * Dt, f, D, N);
            }
            Check(k.Ask(k.Items, "A", 41 * Dt, 41, D, N).Show && k.Ask(k.Objects, "Bed", 41 * Dt, 41, D, N).Show,
                "兩個通道各自計時，互不打斷");
        }

        /// <summary>
        /// 店裡的物件照 owner 分開計時：父子兩個物件同一幀都在問（交替問），兩個各自停滿延遲後都可以顯示；
        /// 很久沒被問到的 owner 會清掉。物品那條只記一個目標。
        /// </summary>
        static void PerOwner()
        {
            var g = new TooltipGate();
            var parent = new List<Answer>();
            var child = new List<Answer>();
            for (int f = 1; f <= 40; f++)
            {
                parent.Add(g.Ask(g.Objects, "Parent", f * Dt, f, D, N));
                child.Add(g.Ask(g.Objects, "Child", f * Dt, f, D, N));
            }
            Check(parent.Skip(1).All(x => !x.NewTarget) && child.Skip(1).All(x => !x.NewTarget), "同一幀交替問兩個 owner：各自不算換目標");
            Eq(parent.FindIndex(x => x.Show) + 1, 1 + 32, "父物件停滿 0.5 秒顯示");
            Eq(child.FindIndex(x => x.Show) + 1, 1 + 32, "子物件停滿 0.5 秒顯示");
            Check(parent.Skip(32).All(x => x.Show) && child.Skip(32).All(x => x.Show), "之後兩個都一直顯示");
            Eq(g.Objects.Count, 2, "記著兩個 owner");
            // 超過 1 秒沒被問到的 owner 清掉
            g.Ask(g.Objects, "Other", 40 * Dt + 1.5f, 200, D, N);
            Eq(g.Objects.Count, 1, "1.5 秒沒被問到的兩個 owner 清掉，只剩新的");
            // 物品那條只記一個目標
            var h = new TooltipGate();
            h.Ask(h.Items, "A", 1f, 1, D, N);
            h.Ask(h.Items, "B", 1f, 1, D, N);
            Eq(h.Items.Count, 1, "物品那條只記一個目標");
            Check(h.Ask(h.Items, "A", 1f + Dt, 2, D, N).NewTarget, "物品那條：A、B 交替就算換目標");
        }

        /// <summary>「進入等待」只在換新目標或剛從顯示變成不顯示的那一幀（物品那條只在這一刻藏一次舊的提示框）。</summary>
        static void EnterWait()
        {
            var g = new TooltipGate();
            var a = Hover(g, g.Items, "A", 1, 40);
            Check(a[0].EnterWait, "第一次停：第一幀進入等待");
            Check(a.Skip(1).All(x => !x.EnterWait), "等待中、顯示中都不再進入等待");
            var b = g.Ask(g.Items, "B", 41 * Dt, 41, D, N);
            Check(b.EnterWait && !b.Show, "從顯示中的 A 換到 B：進入等待（藏一次 A 的提示框）");
            var c = g.Ask(g.Items, "C", 42 * Dt, 42, D, 0f);
            Check(c.Show && !c.EnterWait, "第二段 0、立刻顯示時不算進入等待");
        }

        /// <summary>
        /// 遊戲跑很久（第 100000 秒）：float 的秒數精度變差（這時候最小差 1/128 秒），停滿延遲照樣回答可以。
        /// 1/64 秒一幀剛好表示得出來，要剛好在第 32 幀顯示；1/60 秒一幀（四捨五入）最多晚一幀。
        /// </summary>
        static void LargeTime()
        {
            const float T0 = 100000f;
            var g = new TooltipGate();
            var a = new List<Answer>();
            for (int i = 0; i < 40; i++) a.Add(g.Ask(g.Items, "A", T0 + i * Dt, 1000 + i, D, N));
            Check(a.Skip(1).All(x => !x.NewTarget), "第 100000 秒：同一個目標停著不算換目標");
            Eq(a.FindIndex(x => x.Show), 32, "第 100000 秒：停滿 0.5 秒（32 幀）顯示");
            var h = new TooltipGate();
            var b = new List<Answer>();
            for (int i = 0; i < 60; i++) b.Add(h.Ask(h.Items, "A", (float)(100000.0 + i / 60.0), 2000 + i, D, N));
            int first = b.FindIndex(x => x.Show);
            Check(first >= 29 && first <= 31, $"第 100000 秒、一幀 1/60 秒：第 30 幀左右顯示（實際第 {first} 幀）");
            Check(first >= 0 && b.Skip(first).All(x => x.Show), "顯示後一直顯示");
        }

        static void ClampTest()
        {
            Eq(TooltipGate.Clamp(0.5f, 9f), 0.5f, "0.5 照用");
            Eq(TooltipGate.Clamp(0f, 9f), 0f, "0 照用");
            Eq(TooltipGate.Clamp(2f, 9f), 2f, "2 照用");
            Eq(TooltipGate.Clamp(3f, 9f), TooltipGate.MaxSeconds, "超過上限夾到上限");
            Eq(TooltipGate.Clamp(-1f, 9f), 0f, "負數當 0");
            Eq(TooltipGate.Clamp(float.NaN, 0.5f), 0.5f, "NaN 用預設");
            Eq(TooltipGate.Clamp(float.PositiveInfinity, 0.5f), TooltipGate.MaxSeconds, "正無限大夾到上限");
            Eq(TooltipGate.Clamp(float.NegativeInfinity, 0.5f), 0f, "負無限大當 0");
            Eq(TooltipGate.MaxSeconds, 2f, "上限是 2 秒");
            Eq(TooltipGate.DefaultDelay, 0.5f, "延遲預設 0.5");
            Eq(TooltipGate.DefaultNextDelay, 0.5f, "接著看下一個的延遲預設 0.5");
            Eq(TooltipGate.ChainWindow, 0.25f, "接著看的時間窗 0.25 秒");
            Eq(TooltipGate.GapTolerance, 0.1f, "同一個目標斷 0.1 秒內不算換");
            Eq(TooltipGate.ForgetAfter, 1f, "店裡的物件 1 秒沒被問到就忘掉");
        }

        /// <summary>
        /// 提示訊息的秒數：最多兩位小數、去尾 0；小數點每種語言都用點（遊戲把數字格式固定成 InvariantCulture）。
        /// 測試程式自己的文化設定換成德文再跑一次：FormatSeconds 不能跟著執行緒的文化設定變成逗號。
        /// </summary>
        static void FormatTest()
        {
            var saved = CultureInfo.CurrentCulture;
            try
            {
                foreach (var culture in new[] { CultureInfo.InvariantCulture, new CultureInfo("de-DE") })
                {
                    CultureInfo.CurrentCulture = culture;
                    string tag = culture.Name.Length == 0 ? "Invariant" : culture.Name;
                    Eq(TooltipGate.FormatSeconds(0.5f), "0.5", $"0.5 用點（執行緒文化 {tag}）");
                    Eq(TooltipGate.FormatSeconds(1f), "1", $"整數不寫小數點（{tag}）");
                    Eq(TooltipGate.FormatSeconds(0f), "0", $"0（{tag}）");
                    Eq(TooltipGate.FormatSeconds(0.25f), "0.25", $"兩位小數（{tag}）");
                    Eq(TooltipGate.FormatSeconds(0.15f), "0.15", $"float 的 0.15 不多出位數（{tag}）");
                    Eq(TooltipGate.FormatSeconds(0.333f), "0.33", $"超過兩位四捨五入（{tag}）");
                    Eq(TooltipGate.FormatSeconds(0.666f), "0.67", $"超過兩位四捨五入，進位（{tag}）");
                    Eq(TooltipGate.FormatSeconds(1.2f), "1.2", $"去掉尾巴的 0（{tag}）");
                    Eq(TooltipGate.FormatSeconds(1.999f), "2", $"四捨五入後是整數就不寫小數點（{tag}）");
                    Eq(TooltipGate.FormatSeconds(float.NaN), "0", $"NaN 寫 0（不會發生：讀的時候已經夾過；{tag}）");
                }
            }
            finally { CultureInfo.CurrentCulture = saved; }
        }

        // ── 熱鍵（照視窗群組的測試） ──

        /// <summary>
        /// 模擬 Unity 的 KeyCode 名稱（含 None、滑鼠鍵、搖桿鍵、修飾鍵與它們的別名），給 Resolve 查：
        /// 這些不能用的也放進來，才測得到 KeyRules.IsUsableMainKey 真的把它們擋掉（不是因為查不到）。
        /// </summary>
        static readonly string[] KnownKeys = new[] { "None" }
            .Concat(Enumerable.Range(0, 10).Select(i => "Alpha" + i))
            .Concat(Enumerable.Range(0, 10).Select(i => "Keypad" + i))
            .Concat(Enumerable.Range(1, 15).Select(i => "F" + i))
            .Concat(Enumerable.Range('A', 26).Select(c => ((char)c).ToString()))
            .Concat(new[] { "Backspace", "Insert", "Home", "PageUp", "Delete", "Escape", "Space", "Return", "KeypadEnter", "BackQuote" })
            .Concat(Enumerable.Range(0, 7).Select(i => "Mouse" + i))
            .Concat(new[] { "JoystickButton0", "Joystick1Button3" })
            .Concat(new[] { "LeftShift", "RightShift", "LeftControl", "RightControl", "LeftAlt", "RightAlt", "AltGr",
                            "LeftCommand", "LeftApple", "LeftMeta", "RightCommand", "RightApple", "RightMeta", "LeftWindows", "RightWindows" })
            .ToArray();

        /// <summary>照 Settings.Resolve 的三步：KeyRules.IsParsableKeyName → 查名稱（大小寫不拘，換成正式的寫法）→ KeyRules.IsUsableMainKey。</summary>
        static string Resolve(string name)
        {
            if (!KeyRules.IsParsableKeyName(name)) return null;
            var k = KnownKeys.FirstOrDefault(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));
            return k != null && KeyRules.IsUsableMainKey(k) ? k : null;
        }

        /// <summary>和 Unity 的 KeyCode 同一組值的幾個鍵（A＝97、B＝98、C＝99），證明 Enum.TryParse 會把「A,B」當成旗標的組合。</summary>
        enum FakeKeyCode { A = 97, B = 98, C = 99 }

        /// <summary>Settings.Resolve 真正的前兩步（IsParsableKeyName → Enum.TryParse＋IsDefined），列舉換成 FakeKeyCode。</summary>
        static string FakeResolve(string name) =>
            KeyRules.IsParsableKeyName(name) && Enum.TryParse(name, true, out FakeKeyCode k) && Enum.IsDefined(typeof(FakeKeyCode), k) ? k.ToString() : null;

        static Hotkey P(string s, out string error) => Hotkey.Parse(s, Resolve, out error);

        /// <summary>按鍵名稱能不能交給 Enum.TryParse（KeyRules.IsParsableKeyName）、查到的鍵能不能當主要的鍵（KeyRules.IsUsableMainKey）。</summary>
        static void KeyNameTest()
        {
            // 擋的理由：Enum.TryParse 把逗號當旗標的分隔，A,B＝97|98＝99＝C，IsDefined 也成立
            Check(Enum.TryParse("A,B", true, out FakeKeyCode flag) && flag == FakeKeyCode.C && Enum.IsDefined(typeof(FakeKeyCode), flag),
                "Enum.TryParse 把 A,B 讀成 C（不擋的話玩家寫 A,B 會默默變成 C 鍵）");
            foreach (var bad in new[] { "A,B", "A, B", ",", "", null, "1", "-1", "12345", "6F" })
                Check(!KeyRules.IsParsableKeyName(bad), $"按鍵名稱「{bad ?? "null"}」不交給 Enum.TryParse");
            foreach (var ok in new[] { "A", "F6", "Keypad1", "alpha3", "h" })
                Check(KeyRules.IsParsableKeyName(ok), $"按鍵名稱「{ok}」照常查");
            Check(FakeResolve("A,B") == null, "照 Settings.Resolve 的步驟：A,B 不收（不會變成 C）");
            Check(FakeResolve("a") == "A", "照 Settings.Resolve 的步驟：A 照常收（大小寫不拘）");
            Check(Hotkey.Parse("Ctrl+A,B", FakeResolve, out var err) == null && err != null, "照 Settings.Resolve 的步驟：Ctrl+A,B 是寫錯的鍵");

            foreach (var bad in new[] { "None", "", null, "Mouse0", "Mouse1", "Mouse6", "JoystickButton0", "Joystick1Button3",
                                        "LeftShift", "RightShift", "LeftControl", "RightControl", "LeftAlt", "RightAlt", "AltGr",
                                        "LeftCommand", "LeftApple", "LeftMeta", "RightCommand", "RightApple", "RightMeta", "LeftWindows", "RightWindows" })
                Check(!KeyRules.IsUsableMainKey(bad), $"「{bad ?? "null"}」不能當主要的鍵");
            foreach (var ok in new[] { "F6", "H", "Alpha3", "Keypad3", "Delete", "Escape", "Space", "BackQuote" })
                Check(KeyRules.IsUsableMainKey(ok), $"「{ok}」可以當主要的鍵（撞不撞到遊戲另外看）");
        }

        /// <summary>寫法（Hotkey.Parse）：F6、Ctrl+H、大小寫、空白、留空、寫錯、數字開頭、滑鼠鍵、修飾鍵本身；修飾鍵完全相同才觸發。</summary>
        static void HotkeyTest()
        {
            var h = P("F6", out var err);
            Check(h != null && err == null && !h.Ctrl && !h.Shift && !h.Alt && h.Key == "F6", "F6 讀得懂、沒有修飾鍵");
            h = P("Ctrl+H", out err);
            Check(h != null && err == null && h.Ctrl && !h.Shift && !h.Alt && h.Key == "H", "Ctrl+H 讀得懂、只有 Ctrl");
            Eq(h.ToString(), "Ctrl+H", "Ctrl+H 的正式寫法");
            h = P("ctrl+shift+f1", out err);
            Check(h != null && h.Ctrl && h.Shift && !h.Alt && h.Key == "F1", "大小寫不拘：ctrl+shift+f1");
            Eq(h.Display(), "Ctrl+Shift+F1", "ctrl+shift+f1 給人看的寫法");
            Eq(P("Shift+Ctrl+F1", out _)?.ToString(), "Ctrl+Shift+F1", "修飾鍵的順序不拘，正式寫法相同");
            h = P("  control + alt + j  ", out err);
            Check(h != null && err == null && h.Ctrl && h.Alt && !h.Shift && h.Key == "J", "control 也算 Ctrl、前後與中間可以有空白");
            h = P(" f7 ", out err);
            Check(h != null && err == null && h.Key == "F7", "前後有空白的 f7");
            h = P("Strg+H", out err);
            Check(h != null && err == null && h.Ctrl && h.Key == "H", "Strg（德文鍵盤的 Ctrl）也算 Ctrl");
            Eq(h.Display(), "Ctrl+H", "Strg 寫的給人看照舊是 Ctrl");
            h = P("3", out err);
            Check(h != null && h.Key == "Alpha3", "單一個數字是上排的數字鍵");
            Eq(h.Display(), "3", "上排數字給人看的寫法");
            h = P("Num3", out err);
            Check(h != null && h.Key == "Keypad3", "Num3 是小鍵盤");
            Eq(h.Display(), "Num3", "小鍵盤給人看的寫法");
            Eq(P("numpad7", out _)?.Key, "Keypad7", "numpad7 也是小鍵盤");

            // 留空＝不使用，不警告
            Check(P("", out err) == null && err == null, "空的＝不使用，不警告");
            Check(P("   ", out err) == null && err == null, "只有空白＝不使用，不警告");
            Check(P(null, out err) == null && err == null, "null＝不使用，不警告");
            // 寫錯：不使用、給警告
            Check(P("F66", out err) == null && err != null, "F66 不存在：警告");
            Check(P("Ctrl+Foo", out err) == null && err != null, "不存在的鍵：警告");
            Check(P("Ctrl+", out err) == null && err != null, "只有修飾鍵、沒有主要的鍵：警告");
            Check(P("Ctrl", out err) == null && err != null, "只寫 Ctrl：警告（修飾鍵本身不能當主要的鍵）");
            Check(P("Win+H", out err) == null && err != null, "不認得的修飾鍵：警告");
            Check(P("Ctrl+A,B", out err) == null && err != null, "含逗號：警告");
            Check(P("A, B", out err) == null && err != null, "含逗號和空白：警告");
            Check(P("12", out err) == null && err != null, "兩位數字（數字開頭）不是按鍵：警告");
            Check(P("Ctrl+-1", out err) == null && err != null, "「-」開頭：警告");
            Check(P("Mouse3", out err) == null && err != null, "滑鼠鍵不收：警告");
            Check(P("Ctrl+Mouse1", out err) == null && err != null, "加了修飾鍵的滑鼠鍵也不收");
            Check(P("JoystickButton0", out err) == null && err != null, "搖桿鍵不收");
            Check(P("LeftControl", out err) == null && err != null, "修飾鍵本身不收（LeftControl）");
            Check(P("Shift+RightShift", out err) == null && err != null, "修飾鍵本身不收（RightShift）");
            Check(P("LeftApple", out err) == null && err != null, "Command 的別名也不收");
            Check(P("None", out err) == null && err != null, "None 不收（要不使用就留空）");

            // 修飾鍵要完全相同才算：Ctrl+Shift+H 不會觸發 Ctrl+H，單按的 H 也不會
            var ch = P("Ctrl+H", out _);
            var csh = P("Ctrl+Shift+H", out _);
            var f6 = P("F6", out _);
            Check(ch.ModifiersMatch(true, false, false), "按 Ctrl 時 Ctrl+H 成立");
            Check(!ch.ModifiersMatch(false, false, false), "只按 H 時 Ctrl+H 不成立");
            Check(!ch.ModifiersMatch(true, true, false), "按 Ctrl+Shift 時 Ctrl+H 不成立");
            Check(!ch.ModifiersMatch(true, false, true), "多按了 Alt 時 Ctrl+H 不成立");
            Check(csh.ModifiersMatch(true, true, false), "按 Ctrl+Shift 時 Ctrl+Shift+H 成立");
            Check(!csh.ModifiersMatch(true, false, false), "只按 Ctrl 時 Ctrl+Shift+H 不成立");
            Check(f6.ModifiersMatch(false, false, false), "沒按修飾鍵時 F6 成立");
            Check(!f6.ModifiersMatch(true, false, false), "按著 Ctrl 時單按的 F6 不成立");
        }

        /// <summary>
        /// 遊戲按鍵綁定的預設值（正式版 KeyBindHelper 的清單：id 與預設的 KeyCode 名稱），模擬 mod 裡的 Settings.GameBindings。
        /// menu_back 預設沒綁（None）；secondary_click、flip_item_alt 預設是滑鼠鍵（我們不收滑鼠鍵，撞不到；改綁成鍵盤鍵時才撞得到）。
        /// </summary>
        static List<(string id, string key)> GameDefaults() => new List<(string id, string key)>
        {
            ("rotate_cw", "E"), ("rotate_ccw", "Q"), ("flip_item", "F"), ("flip_item_alt", "Mouse2"), ("reset_orientation", "R"),
            ("secondary_click", "Mouse1"), ("trash_item", "Delete"), ("sort_menu", "S"), ("quick_move_inventory", "LeftControl"),
            ("quick_move_showcase", "LeftShift"), ("quick_move_storage", "LeftAlt"), ("pin_mode", "P"), ("open_options", "K"),
            ("menu_back", "None"), ("control_hints", "O"), ("advance_dialogue", "Space"), ("call_next_customer", "B"),
        }.Concat(Enumerable.Range(1, 9).Select(i => ("toolbox_slot_" + i, "Alpha" + i))).ToList();

        /// <summary>遊戲也用的鍵（KeyRules.GameKeyUse）：按鍵綁定（照目前綁的鍵）與寫死的 Esc、T、小鍵盤數字、Enter、小鍵盤 Enter、空白鍵。</summary>
        static void GameKeyTest()
        {
            var gd = GameDefaults();
            Check(KeyRules.GameKeyUse("Escape", gd) != null && KeyRules.GameKeyUse("T", gd) != null, "遊戲寫死的 Esc、T");
            Check(KeyRules.GameKeyUse("Escape", null) != null && KeyRules.GameKeyUse("T", null) != null, "寫死的不看遊戲的綁定");
            Check(KeyRules.GameKeyUse("Keypad0", gd) != null && KeyRules.GameKeyUse("Keypad9", null) != null, "小鍵盤數字是電話");
            foreach (var k in new[] { "E", "Q", "F", "R", "Delete", "S", "P", "K", "O", "Space", "B" })
                Check(KeyRules.GameKeyUse(k, gd) != null, $"遊戲預設綁定的 {k} 算");
            // 視窗群組自己會擋工具箱與操作提示所以不算；這個 mod 不擋，算
            Check(KeyRules.GameKeyUse("Alpha1", gd) != null && KeyRules.GameKeyUse("Alpha9", gd) != null, "工具箱的數字算（這個 mod 不擋工具箱）");
            Check(KeyRules.GameKeyUse("Alpha1", gd).Contains("toolbox_slot_1") && KeyRules.GameKeyUse("Alpha1", gd).Contains("第 1 格"), "工具箱寫出第幾格與 id");
            Check(KeyRules.GameKeyUse("O", gd).Contains("操作提示"), "操作提示的 O 算");
            Check(KeyRules.GameKeyUse("Space", gd).Contains("對話") && KeyRules.GameKeyUse("P", gd).Contains("圖釘") && KeyRules.GameKeyUse("B", gd).Contains("客人"),
                "用途照正式版：空白鍵對話、P 圖釘、B 叫客人");
            foreach (var k in new[] { "F6", "F7", "H", "J", "Alpha0", "Backspace" })
                Check(KeyRules.GameKeyUse(k, gd) == null, $"{k} 遊戲沒用到");
            // Enter、小鍵盤 Enter、空白鍵：Unity 的 EventSystem 用它們按下選取中的按鈕，不看遊戲的綁定一律算
            foreach (var k in new[] { "Return", "KeypadEnter", "Space" })
            {
                var use = KeyRules.GameKeyUse(k, null);
                Check(use != null && use.Contains("選取中的按鈕"), $"{k} 寫死：遊戲介面用它按下選取中的按鈕（沒有遊戲的綁定也算）");
            }
            var dialogueMoved = GameDefaults().Select(b => b.id == "advance_dialogue" ? (b.id, "F8") : b).ToList();
            Check(KeyRules.GameKeyUse("Space", dialogueMoved) != null && !KeyRules.GameKeyUse("Space", dialogueMoved).Contains("對話"),
                "對話鍵改成別的鍵：空白鍵照樣算（只寫按鈕那條）");
            var spaceBoth = KeyRules.GameKeyUse("Space", gd);
            Check(spaceBoth.Contains("選取中的按鈕") && spaceBoth.Contains("advance_dialogue"), "空白鍵也是對話鍵時兩個用途都寫");
            // secondary_click、flip_item_alt 預設是滑鼠鍵；玩家改綁成鍵盤鍵時寫得出用途
            var mouseMoved = new List<(string, string)> { ("secondary_click", "G"), ("flip_item_alt", "H") };
            var g = KeyRules.GameKeyUse("G", mouseMoved);
            Check(g != null && g.Contains("物品選單") && g.Contains("secondary_click") && !g.Contains("按鍵綁定 secondary_click 的功能"),
                "secondary_click 改綁成 G：寫出用途（物品選單、取消）");
            var hh = KeyRules.GameKeyUse("H", mouseMoved);
            Check(hh != null && hh.Contains("翻轉物品（備用鍵）") && hh.Contains("flip_item_alt"), "flip_item_alt 改綁成 H：寫出用途（翻轉物品的備用鍵）");
            Check(KeyRules.GameKeyUse("Mouse1", gd) != null, "比對本身照綁定（滑鼠鍵是 Resolve 先擋掉，不是 GameKeyUse）");
            Check(KeyRules.GameKeyUse("P", null) == null, "沒有遊戲的綁定時 P 不算");
            Check(KeyRules.GameKeyUse("F6", new List<(string, string)> { ("some_new_binding", "F6") }).Contains("some_new_binding"), "不認得的綁定照 id 寫");
            var twice = new List<(string, string)> { ("rotate_cw", "G"), ("flip_item", "G") };
            var both = KeyRules.GameKeyUse("G", twice);
            Check(both != null && both.Contains("旋轉") && both.Contains("翻轉"), "同一個鍵綁了兩個功能：兩個都寫");
            Check(KeyRules.GameKeyUse("", gd) == null && KeyRules.GameKeyUse(null, gd) == null, "空的不算");
        }

        static Keymap Build(string hide, string delay, List<(string id, string key)> game = null) =>
            Keymap.Build(new[] { ("HideKey", hide), ("DelayKey", delay) }, Resolve, game ?? GameDefaults());

        /// <summary>兩個鍵讀成 Keymap：留空、可以用、寫錯、撞到遊戲的鍵、兩個重複（前面的有效）、修飾鍵完全相同才算同一個鍵。</summary>
        static void KeymapTest()
        {
            var map = Build("", "");
            Check(map.Get("HideKey") == null && map.Get("DelayKey") == null, "預設兩個都留空：都不使用");
            Eq(map.Warnings.Count, 0, "留空不警告");
            Eq(map.Results.Count, 2, "兩個結果，照設定的順序");
            Check(map.Results[0].Describe().Contains("留空"), "留空的 log 寫留空");

            map = Build("F6", "Ctrl+J");
            Eq(map.Get("HideKey")?.ToString(), "F6", "隱藏鍵 F6 可以用");
            Eq(map.Get("DelayKey")?.ToString(), "Ctrl+J", "延遲開關鍵 Ctrl+J 可以用");
            Eq(map.Warnings.Count, 0, "可以用的不警告");
            Eq(map.Results[1].Describe(), "Ctrl+J", "可以用的 log 寫正式寫法");

            // 寫錯：不使用、警告寫出設定名稱與原本的值
            map = Build("F66", "F7");
            Check(map.Get("HideKey") == null && map.Get("DelayKey")?.Key == "F7", "寫錯的不使用，另一個照用");
            Check(map.Warnings.Count == 1 && map.Warnings[0].Contains("HideKey") && map.Warnings[0].Contains("F66"), "寫錯的警告寫設定名稱與值");
            Check(map.Results[0].Problem != null && map.Results[0].Describe().Contains("F66"), "寫錯的 log 寫原因");
            map = Build("Ctrl+A,B", "Mouse3");
            Check(map.Get("HideKey") == null && map.Get("DelayKey") == null && map.Warnings.Count == 2, "含逗號、滑鼠鍵：兩個都不使用並警告");

            // 撞到遊戲的鍵：不使用（遊戲讀這些鍵不看修飾鍵，所以加了修飾鍵也算撞到）
            map = Build("R", "Ctrl+Delete");
            Check(map.Get("HideKey") == null && map.Get("DelayKey") == null, "R、Ctrl+Delete 撞到遊戲的鍵：不使用");
            Check(map.Warnings.Any(w => w.Contains("HideKey") && w.Contains("reset_orientation")), "R 的警告寫出遊戲綁定的 id");
            Check(map.Warnings.Any(w => w.Contains("DelayKey") && w.Contains("垃圾桶") && w.Contains("trash_item")), "Ctrl+Delete 的警告寫出用途與 id");
            Check(map.Results[0].Describe().Contains("撞到遊戲的鍵"), "撞到的 log 寫原因");
            map = Build("Ctrl+1", "Escape");
            Check(map.Get("HideKey") == null && map.Get("DelayKey") == null, "Ctrl+1（工具箱）、Esc（遊戲保留）：不使用");
            map = Build("Num5", "T");
            Check(map.Get("HideKey") == null && map.Get("DelayKey") == null, "小鍵盤 5（電話）、T（滑鼠平滑）：不使用");
            map = Build("Ctrl+Return", "KeypadEnter");
            Check(map.Get("HideKey") == null && map.Get("DelayKey") == null && map.Warnings.All(w => w.Contains("選取中的按鈕")),
                "Ctrl+Enter、小鍵盤 Enter（按下選取中的按鈕）：不使用");
            map = Build("Space", "", new List<(string, string)>());
            Check(map.Get("HideKey") == null && map.Warnings.Count == 1, "空白鍵：讀不到遊戲的綁定時也不使用");

            // 玩家在遊戲的選項改了鍵：照目前綁的鍵比
            var rebound = GameDefaults().Select(b => b.id == "trash_item" ? (b.id, "F6") : b).ToList();
            map = Build("F6", "Delete", rebound);
            Check(map.Get("HideKey") == null && map.Warnings.Any(w => w.Contains("HideKey") && w.Contains("trash_item")), "丟垃圾改成 F6：F6 撞到、不使用");
            Eq(map.Get("DelayKey")?.Key, "Delete", "丟垃圾改成 F6：Delete 不再撞到、照用");
            map = Build("R", "", new List<(string, string)>());
            Eq(map.Get("HideKey")?.Key, "R", "讀不到遊戲的綁定（空清單）時只比寫死的，R 照用");

            // 兩個重複：前面的（隱藏）有效、後面的不使用並警告；修飾鍵完全相同才算同一個鍵
            map = Build("Ctrl+H", "ctrl + h");
            Eq(map.Get("HideKey")?.ToString(), "Ctrl+H", "重複時前面的（隱藏）有效");
            Check(map.Get("DelayKey") == null, "重複時後面的（延遲開關）不使用");
            Check(map.Warnings.Count == 1 && map.Warnings[0].Contains("DelayKey") && map.Warnings[0].Contains("HideKey"), "重複時警告兩個設定的名稱");
            Check(map.Results[1].Describe().Contains("HideKey"), "重複的 log 寫和哪個重複");
            map = Build("Strg+H", "Ctrl+H");
            Check(map.Get("HideKey") != null && map.Get("DelayKey") == null, "Strg+H 和 Ctrl+H 算同一個鍵");
            map = Build("3", "Alpha3");
            Check(map.Get("HideKey") == null && map.Get("DelayKey") == null, "3 和 Alpha3 都撞到工具箱（同一個鍵，先算撞到）");
            map = Build("Ctrl+H", "H");
            Check(map.Get("HideKey") != null && map.Get("DelayKey") != null && map.Warnings.Count == 0, "Ctrl+H 和 H 修飾鍵不同，不算重複");
            map = Build("Ctrl+H", "Ctrl+Shift+H");
            Check(map.Get("HideKey") != null && map.Get("DelayKey") != null && map.Warnings.Count == 0, "Ctrl+H 和 Ctrl+Shift+H 不算重複");
            map = Build("F66", "F66");
            Check(map.Get("HideKey") == null && map.Get("DelayKey") == null && map.Warnings.Count == 2, "兩個都寫錯：各警告一次（寫錯的不佔用鍵）");
            map = Build("R", "R");
            Check(map.Warnings.Count == 2 && map.Warnings.All(w => w.Contains("reset_orientation")), "兩個都撞到遊戲：都寫撞到（不佔用鍵、不算重複）");
        }

        /// <summary>
        /// 什麼時候重新解析（KeymapCache，Settings.RefreshKeys 的規則）：值或遊戲的綁定變了才重建、
        /// 兩個都空白時連遊戲的綁定都不讀、同一句警告只寫一次。
        /// </summary>
        static void KeymapCacheTest()
        {
            var game = GameDefaults();
            int reads = 0;
            Func<List<(string id, string key)>> read = () => { reads++; return new List<(string id, string key)>(game); };
            var c = new KeymapCache("HideKey", "DelayKey");
            Check(c.Map == null, "還沒解析時沒有結果");

            // 預設兩個都空白：第一次照樣解析（log 要寫留空），之後連遊戲的綁定都不讀
            Check(c.Refresh("", "", read, Resolve), "第一次一定解析");
            Eq(reads, 1, "第一次讀一次遊戲的綁定");
            Check(c.Map.Get("HideKey") == null && c.Map.Get("DelayKey") == null && c.NewWarnings.Count == 0, "兩個都空白：都不使用、不警告");
            for (int i = 0; i < 100; i++)
                Check(!c.Refresh("", "", read, Resolve), $"兩個都空白：第 {i + 2} 次不重建");
            Eq(reads, 1, "兩個都空白時之後按鍵都不讀遊戲的綁定");
            game = game.Select(b => b.id == "trash_item" ? (b.id, "F6") : b).ToList();
            Check(!c.Refresh("", "", read, Resolve), "兩個都空白時遊戲的綁定變了也不重建");
            Eq(reads, 1, "兩個都空白時遊戲的綁定變了也不讀");
            Check(!c.Refresh(null, null, read, Resolve), "null 和空字串一樣（ConfigEntry 讀到 null 時）");
            Eq(reads, 1, "null 也不讀遊戲的綁定");
            Check(c.Refresh("  ", "", read, Resolve), "只有空白但和上次的值不同：重建一次（結果一樣是不使用）");
            Check(!c.Refresh("  ", "", read, Resolve), "只有空白、和上次相同：不重建");
            game = GameDefaults();

            // 設了鍵：值沒變、遊戲的綁定沒變就不重建，但每次都讀遊戲的綁定
            reads = 0;
            Check(c.Refresh("F6", "", read, Resolve), "設了 F6：重建");
            Eq(c.Map.Get("HideKey")?.Key, "F6", "F6 可以用");
            Check(!c.Refresh("F6", "", read, Resolve), "值與遊戲的綁定都沒變：不重建");
            Eq(reads, 2, "設了鍵時每次都讀遊戲的綁定");
            // 玩家在遊戲的選項把丟垃圾改成 F6：撞到、不使用、警告一次
            game = game.Select(b => b.id == "trash_item" ? (b.id, "F6") : b).ToList();
            Check(c.Refresh("F6", "", read, Resolve), "遊戲的綁定變了：重建");
            Check(c.Map.Get("HideKey") == null, "丟垃圾改成 F6 後：F6 不使用");
            Check(c.NewWarnings.Count == 1 && c.NewWarnings[0].Contains("trash_item"), "撞到的警告第一次寫");
            // 改回來：照用、不警告
            game = GameDefaults();
            Check(c.Refresh("F6", "", read, Resolve) && c.Map.Get("HideKey")?.Key == "F6", "遊戲的綁定改回來：F6 又可以用");
            Eq(c.NewWarnings.Count, 0, "可以用的不警告");

            // 同一句警告只寫一次：改另一個鍵時，沒變的那個不再警告；同一個寫錯的值改走又改回來也不再寫
            Check(c.Refresh("F66", "", read, Resolve), "寫錯的 F66：重建");
            Check(c.NewWarnings.Count == 1 && c.NewWarnings[0].Contains("F66"), "F66 警告一次");
            Check(c.Refresh("F66", "F7", read, Resolve), "改另一個鍵：重建");
            Eq(c.NewWarnings.Count, 0, "改另一個鍵時，沒變的 F66 不再警告");
            Eq(c.Map.Get("DelayKey")?.Key, "F7", "另一個鍵照用");
            Check(c.Refresh("F66", "R", read, Resolve), "另一個改成撞到遊戲的 R：重建");
            Check(c.NewWarnings.Count == 1 && c.NewWarnings[0].Contains("DelayKey") && c.NewWarnings[0].Contains("reset_orientation"),
                "只有新的那句（R 撞到）是新警告");
            Check(c.Refresh("F6", "F7", read, Resolve) && c.NewWarnings.Count == 0, "改成都可以用：不警告");
            Check(c.Refresh("F66", "F7", read, Resolve), "改回 F66：重建");
            Eq(c.NewWarnings.Count, 0, "改回寫過的 F66：同一句不再寫");

            // 從有鍵清回兩個都空白：重建一次（兩個都不使用），之後不再讀
            reads = 0;
            Check(c.Refresh("", "", read, Resolve), "清成兩個都空白：重建一次");
            Check(c.Map.Get("HideKey") == null && c.Map.Get("DelayKey") == null, "清成空白後都不使用");
            Check(!c.Refresh("", "", read, Resolve), "清成空白之後：不重建");
            Eq(reads, 1, "清成空白之後不再讀遊戲的綁定");
        }

        /// <summary>
        /// 儲物協調器「這一幀或上一幀」在忙（BusyLatch）：協調器收下按鍵的同一幀就不忙了，
        /// 我們的 Update 排在它後面時讀到的是不忙，靠上一幀擋掉；再下一幀才放行。沒按鍵的幀也要更新。
        /// </summary>
        static void BusyLatchTest()
        {
            var l = new BusyLatch();
            Check(!l.Update(false), "一直不忙：可以按");
            Check(l.Update(true), "錄鍵中：擋");
            Check(l.Update(true), "錄鍵中（下一幀）：擋");
            Check(l.Update(false), "協調器收下按鍵的那一幀（已經不忙）：上一幀在忙，還是擋");
            Check(!l.Update(false), "再下一幀：可以按");
            Check(!l.Update(false), "之後一直不忙：可以按");
            // 只忙一幀（例如挑選剛開始就取消）：那一幀與下一幀擋
            Check(l.Update(true), "只忙一幀：那一幀擋");
            Check(l.Update(false), "只忙一幀：下一幀擋");
            Check(!l.Update(false), "只忙一幀：再下一幀可以按");
        }

        /// <summary>Loc 的挑法（LocPick，照一鍵關窗的測試取幾項）：最寬的西文、中文三個條件都成立才用 zh-Hant、Format 照遊戲。</summary>
        static void LocPickTest()
        {
            Func<string, float> len = s => s.Length;
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "Tooltips: shown", ["de"] = "Tooltips: angezeigt" }, len), "de", "挑最寬的");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["en"] = "abcd", ["ru"] = "abcd" }, len), "en", "同寬取 en");
            Eq(LocPick.Widest(new Dictionary<string, string> { ["ja"] = "とても長い日本語" }, len), null, "不在西文清單的不看");
            Check(LocPick.UseZhHant("zh", true, true), "中文、繁中 mod 有跑、有 key：用 zh-Hant");
            Check(!LocPick.UseZhHant("zh", false, true), "繁中 mod 沒跑：不用 zh-Hant");
            Check(!LocPick.UseZhHant("zh", true, false), "zh-Hant.csv 沒有這個 key：不用");
            Check(!LocPick.UseZhHant("en", true, true), "不是中文：不用");
            Eq(LocPick.Format("Tooltip delay: on ({0} s)", new object[] { "0.5" }), "Tooltip delay: on (0.5 s)", "Format 代入秒數");
            Eq(LocPick.Format("a {0", new object[] { "x" }), "a {0", "格式壞了回傳原字串");
            Eq(LocPick.Format("{0}", null), "{0}", "沒有參數原樣回傳");
        }

        /// <summary>
        /// 語系檔：9 個檔（8 種語言＋手寫繁中）的 key 和 en.csv 一樣；msg_delay_on 都有 {0}；英、簡、繁的提示訊息照定稿。
        /// 照遊戲的解析規則讀（ModLoader.LoadLocalization：# 開頭是註解、第一個逗號分 key 和值、值去掉前後空白）。
        /// </summary>
        static void CsvTest()
        {
            var dir = FindLocalization();
            if (dir == null)
            {
                Check(false, "找不到語系檔（public/Localization 或 Localization，要有 en.csv；從 verify 的輸出資料夾與目前資料夾往上找）");
                return;
            }
            string[] langs = { "en", "zh", "ru", "de", "ja", "fr", "es", "pl", "zh-Hant" };
            var tables = new Dictionary<string, Dictionary<string, string>>();
            foreach (var lang in langs)
            {
                var path = Path.Combine(dir, lang + ".csv");
                if (!File.Exists(path))
                {
                    Check(false, $"{lang}.csv 不存在");
                    continue;
                }
                tables[lang] = ReadCsv(path);
            }
            if (!tables.TryGetValue("en", out var en)) return;
            Eq(en.Count, 12, "en.csv 有 12 個 key");
            foreach (var kv in tables)
            {
                var missing = en.Keys.Except(kv.Value.Keys).ToList();
                var extra = kv.Value.Keys.Except(en.Keys).ToList();
                Check(missing.Count == 0 && extra.Count == 0,
                    $"{kv.Key}.csv 的 key 和 en.csv 一樣（少：{string.Join(",", missing)}；多：{string.Join(",", extra)}）");
                Check(kv.Value.TryGetValue("msg_delay_on", out var on) && on.Contains("{0}"), $"{kv.Key}.csv 的 msg_delay_on 有 {{0}}");
            }
            Eq(LocPick.Format(en["msg_delay_on"], new object[] { "0.5" }), "Tooltip delay: on (0.5 s)", "英文的延遲開");
            // 兩個熱鍵的說明：例子另起一行，csv 裡是字面的反斜線加 n（遊戲讀的時候換成換行）
            Eq(en["key_hide_tip"], "Key that hides item and object tooltips; press again to show them. They come back when you restart the game." +
                BsN + "E.g. Ctrl+H; empty = not used", "英文的隱藏鍵說明");
            Eq(en["key_delay_tip"], "Key that shows tooltips right away; press again to bring the delay back. The delay comes back when you restart the game." +
                BsN + "E.g. Ctrl+J; empty = not used", "英文的延遲開關鍵說明");
            if (tables.TryGetValue("zh", out var zh))
            {
                Eq(LocPick.Format(zh["msg_delay_on"], new object[] { "0.5" }), "提示框延迟：开（0.5 秒）", "簡中的延遲開");
                Eq(zh["key_delay_tip"], "改成立刻显示提示框的按键，再按一下恢复延迟。重开游戏后恢复延迟。" + BsN + "例如 Ctrl+J；留空＝不使用",
                    "簡中的延遲開關鍵說明");
                Eq(zh["cfg_next_delay"], "连续显示的延迟（秒）", "簡中的第二個設定名稱");
            }
            if (tables.TryGetValue("zh-Hant", out var zt))
            {
                Eq(LocPick.Format(zt["msg_delay_on"], new object[] { "0.5" }), "提示框延遲：開（0.5 秒）", "繁中的延遲開");
                Eq(zt["key_hide"], "隱藏／顯示提示框的按鍵", "繁中的隱藏鍵名稱");
                Eq(zt["key_hide_tip"], "隱藏物品與物件提示框的按鍵，再按一下顯示。重開遊戲後恢復顯示。" + BsN + "例如 Ctrl+H；留空＝不使用",
                    "繁中的隱藏鍵說明");
                Eq(zt["cfg_next_delay"], "連續顯示的延遲（秒）", "繁中的第二個設定名稱");
            }
        }

        const string Us = "mod.dbfoxtw.tooltip-delay";

        static PrefixInfo Pre(string owner, int priority, string method, bool skips, bool ours = false) =>
            new PrefixInfo(owner, priority, method, skips, ours);

        /// <summary>
        /// 除錯模式列的 prefix 先後（PrefixOrder）：傳進來的已經照執行順序排好（實機是 Harmony 的 GetSortedPatchMethods），
        /// 照那個順序列；結論只看會跳過原方法的（回傳 bool）裡我們排第幾。
        /// Match：排好的方法對回註冊的 patch，同一個方法註冊多次、owner 或優先度不同時標成不明（GPT 發布審查 2026-12-13 #3）。
        /// </summary>
        static void PrefixOrderTest()
        {
            const string L = "攔截 ① ItemTooltipHandler.OnEventUpdate";
            // 我們排第一：開發版（本機 Mods\）比 Workshop 的效能核心 0.5.3 先載入，800 對 800 同分時我們先
            var first = PrefixOrder.Describe(L, new[]
            {
                Pre(Us, 800, "ItemTooltipPatch.Prefix", true, ours: true),
                Pre("mod.psperf.core", 800, "TooltipThrottle.OnEventTimingPrefix", false),
                Pre("mod.psperf.core", 200, "TooltipThrottle.SkipPrefix", true),
            });
            Eq(first.Length, 2, "印兩行（列表與結論）");
            Eq(first[0], L + " 上的 prefix（照執行順序，3 個）：1. " + Us + " 優先度 800 ItemTooltipPatch.Prefix（會跳過原方法，我們）；"
                + "2. mod.psperf.core 優先度 800 TooltipThrottle.OnEventTimingPrefix（不會跳過原方法）；3. mod.psperf.core 優先度 200 TooltipThrottle.SkipPrefix（會跳過原方法）",
                "列表照傳進來的順序（不自己重排）");
            Eq(first[1], L + " 的結論：會跳過原方法的 prefix 有 2 個，我們排第 1，每次都會先問到我們", "我們排第一的結論");

            // 我們不是第一：效能核心 0.5.2 先載入的樣子（兩個都是預設 400，它先註冊）
            var notFirst = PrefixOrder.Describe(L, new[]
            {
                Pre("mod.psperf.core", 400, "TooltipThrottle.SkipPrefix", true),
                Pre(Us, 400, "ItemTooltipPatch.Prefix", true, ours: true),
            });
            Eq(notFirst[1], L + " 的結論：會跳過原方法的 prefix 有 2 個，我們排第 2；排在前面的：mod.psperf.core 優先度 400 TooltipThrottle.SkipPrefix，"
                + "它們跳過原方法的幀我們不會被叫到", "我們不是第一時寫出排在前面的是誰");

            // 照傳進來的順序算，不看優先度：例如 before 讓低優先度的排到前面時，照 Harmony 排好的結果
            var byOrder = PrefixOrder.Describe(L, new[]
            {
                Pre("other", 100, "Other.Prefix", true),
                Pre(Us, 800, "ItemTooltipPatch.Prefix", true, ours: true),
            });
            Check(byOrder[0].Contains("1. other 優先度 100 Other.Prefix"), "優先度低的排在前面時照樣列第 1（不自己重排）");
            Check(byOrder[1].Contains("我們排第 2"), "排名照傳進來的順序");

            // 不回傳 bool 的不算進排名：排在前面也不讓我們變成第 2
            var probeAhead = PrefixOrder.Describe(L, new[]
            {
                Pre("other", 900, "Timer.Prefix", false),
                Pre(Us, 800, "ItemTooltipPatch.Prefix", true, ours: true),
            });
            Check(probeAhead[0].Contains("1. other 優先度 900 Timer.Prefix（不會跳過原方法）"), "不跳過原方法的照樣列在前面");
            Eq(probeAhead[1], L + " 的結論：會跳過原方法的 prefix 有 1 個，我們排第 1（只有我們），每次都會問到我們",
                "不回傳 bool 的不算進會跳過的排名");

            // 只有我們一個
            var alone = PrefixOrder.Describe(L, new[] { Pre(Us, 800, "ItemTooltipPatch.Prefix", true, ours: true) });
            Eq(alone[0], L + " 上的 prefix（照執行順序，1 個）：1. " + Us + " 優先度 800 ItemTooltipPatch.Prefix（會跳過原方法，我們）", "只有我們一個的列表");
            Eq(alone[1], L + " 的結論：會跳過原方法的 prefix 有 1 個，我們排第 1（只有我們），每次都會問到我們", "只有我們一個的結論");

            // 排好的方法對不回 Harmony 的 Patch（owner 是 null）：照實寫，照樣算進排名
            var unmatched = PrefixOrder.Describe(L, new[]
            {
                Pre(null, 0, "Factory.Made", true),
                Pre(Us, 800, "ItemTooltipPatch.Prefix", true, ours: true),
            });
            Check(unmatched[0].Contains("1. （對不回 Harmony 的 patch，owner 與優先度不明）Factory.Made（會跳過原方法）"), "對不回的照順序列、註明");
            Check(unmatched[1].Contains("我們排第 2；排在前面的：（對不回 Harmony 的 patch，owner 與優先度不明）Factory.Made"), "對不回的也算進排名");

            // 找不到我們的（不該發生：攔截沒掛上）
            var none = PrefixOrder.Describe(L, new[] { Pre("other", 400, "Other.Prefix", true) });
            Eq(none[1], L + " 的結論：沒找到我們會跳過原方法的 prefix（攔截可能沒掛上）", "沒有我們的 prefix 時照實寫");
            var empty = PrefixOrder.Describe(L, new PrefixInfo[0]);
            Eq(empty[0], L + " 上的 prefix（照執行順序，0 個）：（無）", "一個 prefix 都沒有");
            Eq(PrefixOrder.Describe(L, null)[0], L + " 上的 prefix（照執行順序，0 個）：（無）", "傳 null 當成沒有 prefix");
            // Match：Harmony 排好的方法對回註冊的 patch（實機的鍵是 MethodInfo，這裡用字串代表）
            static SortedMethod S(string key, bool skips = true, bool ours = false) => new SortedMethod(key, key, skips, ours);
            static RegisteredPatch R(string key, string owner, int priority) => new RegisteredPatch(key, owner, priority);
            // 正常：每個方法只註冊一次，排好的順序和註冊順序不同也照方法對
            var normal = PrefixOrder.Match(new[] { S("Us.P", ours: true), S("Timing.P", skips: false), S("Skip.P") },
                new[] { R("Skip.P", "mod.psperf.core", 200), R("Us.P", Us, 800), R("Timing.P", "mod.psperf.core", 800) });
            Eq(string.Join(",", normal.Select(p => $"{p.Owner}/{p.Priority}/{p.Method}")),
                Us + "/800/Us.P,mod.psperf.core/800/Timing.P,mod.psperf.core/200/Skip.P", "每個方法註冊一次：照方法對回 owner 與優先度");
            Check(normal[0].Ours && normal[0].Skips && !normal[1].Skips, "是不是我們、會不會跳過照方法本身");
            // GPT 發布審查 #3 的例子：A 用 200 先註冊 M、B 用 900 再註冊 M、我們 800；Harmony 排成 M(B)、我們、M(A)
            var dup = PrefixOrder.Match(new[] { S("M"), S("Us.P", ours: true), S("M") },
                new[] { R("M", "A", 200), R("M", "B", 900), R("Us.P", Us, 800) });
            Check(dup[0].Owner == null && dup[2].Owner == null, "同一個方法註冊兩次、owner 與優先度不同：兩個位置都標成不明");
            Check(dup[0].Unknown != null && dup[0].Unknown.Contains("同一個方法註冊了 2 次"), "不明的原因寫出註冊了幾次");
            Eq(dup[1].Owner + "/" + dup[1].Priority, Us + "/800", "不明的方法不影響別的方法的對應");
            var dupText = PrefixOrder.Describe(L, dup);
            Check(dupText[0].StartsWith(L + " 上的 prefix（照執行順序，3 個）：1. （同一個方法註冊了 2 次、owner 或優先度不同，對不出是哪一次，owner 與優先度不明）M（會跳過原方法）",
                StringComparison.Ordinal), "不明的照 Harmony 的順序列、寫原因");
            Check(dupText[1].Contains("我們排第 2"), "不明的照樣算進排名");
            // 同一個方法註冊兩次、owner 與優先度完全相同：照常對
            var same = PrefixOrder.Match(new[] { S("M"), S("M"), S("Us.P", ours: true) },
                new[] { R("M", "A", 400), R("M", "A", 400), R("Us.P", Us, 800) });
            Eq(string.Join(",", same.Select(p => p.Owner + "/" + p.Priority)), "A/400,A/400," + Us + "/800", "同一個方法兩筆完全相同：照常對");
            // 只有優先度不同也算不明
            var prio = PrefixOrder.Match(new[] { S("M"), S("M") }, new[] { R("M", "A", 400), R("M", "A", 600) });
            Check(prio[0].Owner == null && prio[1].Owner == null, "同一個 owner、只有優先度不同也標成不明");
            // 對不到任何註冊、排好的比註冊的多（理論上不會）：標成「對不回」
            var miss = PrefixOrder.Match(new[] { S("X"), S("M"), S("M") }, new[] { R("M", "A", 400) });
            Check(miss[0].Owner == null && miss[0].Unknown == PrefixOrder.NotFound, "對不到任何註冊的標成對不回");
            Check(miss[1].Owner == "A" && miss[2].Owner == null && miss[2].Unknown == PrefixOrder.NotFound, "排好的比註冊的多：多出來的標成對不回");
            Eq(PrefixOrder.Match(null, null).Count, 0, "沒有排好的方法時回傳空的");
        }

        /// <summary>csv 裡字面的反斜線加 n（ReadCsv 不換，比對原文用）。</summary>
        static readonly string BsN = '\\' + "n";

        static Dictionary<string, string> ReadCsv(string path)
        {
            var d = new Dictionary<string, string>();
            foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                int comma = line.IndexOf(',');
                if (comma <= 0)
                {
                    Check(false, $"{Path.GetFileName(path)} 有沒有逗號或空 key 的行：{line}");
                    continue;
                }
                var key = line.Substring(0, comma).Trim();
                Check(!d.ContainsKey(key), $"{Path.GetFileName(path)} 的 {key} 重複");
                d[key] = line.Substring(comma + 1).Trim();
            }
            return d;
        }

        /// <summary>
        /// 語系檔的資料夾（照一鍵收水的 FindLocalizationDir）：從 verify 的輸出資料夾與目前資料夾往上找 mod 的根目錄（有 mod/verify 的那層），
        /// 私人 repo 在 public/Localization，公開 repo 把 public/ 攤平、在 mod 根目錄的 Localization/，兩個都找，以有 en.csv 的為準。
        /// </summary>
        static string FindLocalization()
        {
            foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
                {
                    if (!Directory.Exists(Path.Combine(d.FullName, "mod", "verify"))) continue;
                    foreach (var p in new[] { Path.Combine(d.FullName, "public", "Localization"), Path.Combine(d.FullName, "Localization") })
                        if (File.Exists(Path.Combine(p, "en.csv"))) return p;
                }
            return null;
        }
    }
}
