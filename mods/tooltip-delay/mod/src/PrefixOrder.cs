using System;
using System.Collections.Generic;
using System.Text;

namespace ProbablyStolenTooltipDelay
{
    /// <summary>
    /// 除錯模式：一個攔截點上所有 prefix 的執行順序。
    /// 別的 mod 的 prefix 回傳 false 跳過原方法時，Harmony 也不叫排在它後面、會影響原方法的 prefix（我們兩個攔截都回傳 bool，都算），
    /// 我們的計時就會斷。印出來實機看我們是不是排在會跳過原方法的 prefix 的第一個。
    /// 不碰 Unity 與 Harmony 型別，mod/verify 離線測。
    /// 順序不在這裡排：Patches.cs 用 Harmony 公開的 PatchProcessor.GetSortedPatchMethods 拿排好的（產生替換方法時用的同一個排序，
    /// 優先度、同分照註冊先後、before／after 都照 Harmony 真正的結果），Match 對回註冊的 patch 拿 owner 與優先度、照那個順序排成
    /// PrefixInfo，再 Describe 組字；Patches.cs 只把 Harmony 的型別轉成 SortedMethod／RegisteredPatch。自己照抄排序規則的話，
    /// 遊戲換了 Harmony 版本、或有人用 before／after 時會和實際的不同。
    /// </summary>
    static class PrefixOrder
    {
        /// <summary>
        /// 要寫進 log 的兩行：[0] 照執行順序列出每個 prefix，[1] 結論（會跳過原方法的 prefix 裡我們排第幾、排在前面的是誰）。
        /// label 是攔截點的名稱（例如「攔截 ① ItemTooltipHandler.OnEventUpdate」）；ordered 已經照執行順序排好。
        /// </summary>
        internal static string[] Describe(string label, IList<PrefixInfo> ordered)
        {
            if (ordered == null) ordered = Array.Empty<PrefixInfo>();
            var sb = new StringBuilder();
            sb.Append(label).Append(" 上的 prefix（照執行順序，").Append(ordered.Count).Append(" 個）：");
            for (int i = 0; i < ordered.Count; i++)
            {
                var p = ordered[i];
                if (i > 0) sb.Append("；");
                sb.Append(i + 1).Append(". ").Append(Name(p));
                sb.Append("（").Append(p.Skips ? "會跳過原方法" : "不會跳過原方法");
                if (p.Ours) sb.Append("，我們");
                sb.Append("）");
            }
            if (ordered.Count == 0) sb.Append("（無）");

            // 結論：只看會跳過原方法的（回傳 bool）；不回傳 bool 的不會讓我們被跳過，不算進排名
            int ours = -1;
            for (int i = 0; i < ordered.Count; i++)
                if (ordered[i].Ours && ordered[i].Skips)
                {
                    ours = i;
                    break;
                }
            string conclusion;
            if (ours < 0) conclusion = $"{label} 的結論：沒找到我們會跳過原方法的 prefix（攔截可能沒掛上）";
            else
            {
                int skippers = 0;
                var ahead = new List<string>();
                for (int i = 0; i < ordered.Count; i++)
                {
                    if (!ordered[i].Skips) continue;
                    skippers++;
                    if (i < ours) ahead.Add(Name(ordered[i]));
                }
                conclusion = $"{label} 的結論：會跳過原方法的 prefix 有 {skippers} 個，我們排第 {ahead.Count + 1}";
                if (skippers == 1) conclusion += "（只有我們），每次都會問到我們";
                else if (ahead.Count == 0) conclusion += "，每次都會先問到我們";
                else conclusion += $"；排在前面的：{string.Join("、", ahead)}，它們跳過原方法的幀我們不會被叫到";
            }
            return new[] { sb.ToString(), conclusion };
        }

        /// <summary>一個 prefix 的名稱：owner（Harmony id）、優先度、宣告型別.方法名；owner 不明的寫原因。</summary>
        static string Name(PrefixInfo p) =>
            p.Owner == null ? $"（{p.Unknown ?? NotFound}）{p.Method}" : $"{p.Owner} 優先度 {p.Priority} {p.Method}";

        internal const string NotFound = "對不回 Harmony 的 patch，owner 與優先度不明";

        /// <summary>
        /// 把 Harmony 排好的方法（sorted，照執行順序）對回註冊的 patch（registered，Harmony 的 Prefixes，照註冊順序），拿 owner 與優先度。
        /// Harmony 排好的只有方法（PatchProcessor.GetSortedPatchMethods 回傳 MethodInfo），而同一個 prefix 方法可以被註冊不只一次
        /// （PatchInfo.Add 直接附加、PatchSorter 也不去重），所以用方法對回去時：
        /// - 這個方法只註冊一次、或註冊的幾次 owner 與優先度全部相同：照順序一個一個對（對到哪一次都一樣）。
        /// - 註冊了幾次、owner 或優先度不全相同：對不出哪個位置是哪一次（例如 A 用 200 先註冊、B 用 900 再註冊同一個方法，
        ///   排好後 B 在前，照註冊順序對就會寫反；GPT 發布審查 2026-12-13 #3），那幾個位置的 owner 與優先度都標成不明。
        /// - 對不到任何註冊（理論上不會）：標成不明。
        /// 「會不會跳過原方法」「是不是我們」看方法本身（SortedMethod），不受影響。方法用 object 當鍵（實機是 MethodInfo，用 Equals 比）。
        /// </summary>
        internal static List<PrefixInfo> Match(IList<SortedMethod> sorted, IList<RegisteredPatch> registered)
        {
            var result = new List<PrefixInfo>();
            if (sorted == null) return result;
            if (registered == null) registered = Array.Empty<RegisteredPatch>();
            var used = new bool[registered.Count];
            foreach (var m in sorted)
            {
                // 這個方法註冊了哪幾次
                int count = 0, first = -1;
                bool same = true;
                for (int i = 0; i < registered.Count; i++)
                {
                    if (!Equals(registered[i].Key, m.Key)) continue;
                    if (count == 0) first = i;
                    else if (registered[i].Owner != registered[first].Owner || registered[i].Priority != registered[first].Priority) same = false;
                    count++;
                }
                string unknown = null;
                RegisteredPatch hit = default;
                if (count == 0) unknown = NotFound;
                else if (!same) unknown = $"同一個方法註冊了 {count} 次、owner 或優先度不同，對不出是哪一次，owner 與優先度不明";
                else
                {
                    int i = first;
                    for (; i < registered.Count; i++)
                        if (!used[i] && Equals(registered[i].Key, m.Key)) break;
                    if (i < registered.Count)
                    {
                        used[i] = true;
                        hit = registered[i];
                    }
                    else unknown = NotFound; // 排好的比註冊的多（理論上不會）
                }
                result.Add(unknown == null
                    ? new PrefixInfo(hit.Owner, hit.Priority, m.Method, m.Skips, m.Ours)
                    : new PrefixInfo(null, 0, m.Method, m.Skips, m.Ours, unknown));
            }
            return result;
        }
    }

    /// <summary>Harmony 排好的一個 prefix 方法（Match 的輸入）：鍵（實機是 MethodInfo）、「宣告型別.方法名」、會不會跳過原方法、是不是我們。</summary>
    readonly struct SortedMethod
    {
        internal readonly object Key;
        internal readonly string Method;
        internal readonly bool Skips;
        internal readonly bool Ours;

        internal SortedMethod(object key, string method, bool skips, bool ours)
        {
            Key = key;
            Method = method;
            Skips = skips;
            Ours = ours;
        }
    }

    /// <summary>註冊的一個 prefix（Match 的輸入，Harmony 的 Patch 轉過來的）：方法的鍵、owner、優先度。</summary>
    readonly struct RegisteredPatch
    {
        internal readonly object Key;
        internal readonly string Owner;
        internal readonly int Priority;

        internal RegisteredPatch(object key, string owner, int priority)
        {
            Key = key;
            Owner = owner;
            Priority = priority;
        }
    }

    /// <summary>一個 prefix 的資料（Describe 的輸入，照執行順序）。</summary>
    readonly struct PrefixInfo
    {
        /// <summary>掛的人（Harmony id；官方格式的 mod 是「mod.」＋ID）。null＝不明（原因在 Unknown）。</summary>
        internal readonly string Owner;
        internal readonly int Priority;
        /// <summary>「宣告型別.方法名」。</summary>
        internal readonly string Method;
        /// <summary>會跳過原方法：prefix 回傳 bool（回傳 false 時原方法與排在後面、會影響原方法的 prefix 都不跑）。</summary>
        internal readonly bool Skips;
        /// <summary>是這個 mod 的攔截。</summary>
        internal readonly bool Ours;
        /// <summary>owner 與優先度不明的原因（Owner 是 null 時；沒給就是「對不回」）。</summary>
        internal readonly string Unknown;

        internal PrefixInfo(string owner, int priority, string method, bool skips, bool ours, string unknown = null)
        {
            Owner = owner;
            Priority = priority;
            Method = method;
            Skips = skips;
            Ours = ours;
            Unknown = unknown;
        }
    }
}
