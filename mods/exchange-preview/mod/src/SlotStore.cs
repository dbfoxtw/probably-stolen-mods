using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ProbablyStolenExchangePreview
{
    /// <summary>交易所換來、還在垃圾桶裡的一件東西。Day＝換到它之後的那個早上是第幾天。</summary>
    sealed class TrackedItem
    {
        [JsonProperty("id")] public int Id { get; set; }
        [JsonProperty("day")] public int Day { get; set; }
        [JsonProperty("name")] public string Name { get; set; } = "";
    }

    /// <summary>
    /// 一個存檔槽的 mod 資料（不放進遊戲存檔）。RunId 是遊戲存檔的 playerStore.runID（每開一場新遊戲換一個），
    /// 同一槽開了新遊戲就整份重來（資料很小、只跟最近一晚有關，不用封存）。
    /// </summary>
    sealed class SlotRecord
    {
        public const int CurrentVersion = 1;
        [JsonProperty("version")] public int Version { get; set; } = CurrentVersion;
        [JsonProperty("slot")] public int Slot { get; set; }
        [JsonProperty("runId")] public string RunId { get; set; } = "";
        /// <summary>夜間報告那一行要在第幾天早上的報告出現（換到東西那晚的隔天）。</summary>
        [JsonProperty("reportDay")] public int? ReportDay { get; set; }
        [JsonProperty("reportText")] public string ReportText { get; set; }
        [JsonProperty("tracked")] public List<TrackedItem> Tracked { get; set; } = new List<TrackedItem>();
        /// <summary>
        /// 遊戲最近一次白天存檔時，Tracked 裡已經拿出垃圾桶過的編號；沒有是 null（不寫進檔案）。
        /// 和 Tracked 分開記、不直接從 Tracked 拿掉：讀回那天早上的備份時東西還沒拿出來過，要照樣提醒。
        /// </summary>
        [JsonProperty("takenOut")] public List<int> TakenOut { get; set; }
        /// <summary>TakenOut 是哪一份存檔的（DaySave.SavedAt，這場玩了幾秒）；沒有 TakenOut 時是 null。</summary>
        [JsonProperty("takenOutAt")] public double? TakenOutAt { get; set; }
        /// <summary>DropFuture 拿掉過東西：記憶體裡這份比資料檔少，白天存檔時不能整份寫回去（SlotStore.SaveTakenOut）。不寫進檔案。</summary>
        [JsonIgnore] public bool FutureDropped { get; private set; }
        /// <summary>
        /// 夜間服務跑完了、這晚的結果（報告、追蹤）還只在記憶體裡，等遊戲的存檔寫成才整份寫（SlotStore.OnGameSaved）。
        /// 遊戲那次沒寫成就留著，當天之後哪一次存檔寫成就寫；讀檔、回主選單時記憶體這份整個丟掉，資料檔還是前一份、和讀回來的存檔對得上。不寫進檔案。
        /// </summary>
        [JsonIgnore] public bool NightPending { get; set; }
        /// <summary>不認得的欄位（新版 mod 加的）原樣保留，用舊版時不會丟掉。</summary>
        [JsonExtensionData] public IDictionary<string, JToken> Extra { get; set; }

        /// <summary>
        /// 拿掉「未來」的資料：遊戲回到比記錄還早的一天（那晚之後沒存到檔就當掉、或讀了舊存檔），
        /// 那晚的報告與換到的東西在這條時間線上沒發生過。物品編號之後可能被別的東西用掉，不拿掉會誤提醒。
        /// 只改記憶體裡的這份，不用寫檔（ExchangePreviewMod.CurrentRecord），並記在 FutureDropped。回傳有沒有改。
        /// </summary>
        public bool DropFuture(int day)
        {
            bool changed = Tracked.RemoveAll(t => t.Day > day) > 0;
            if (ReportDay.HasValue && ReportDay.Value > day)
            {
                ReportDay = null;
                ReportText = null;
                changed = true;
            }
            if (changed) FutureDropped = true;
            return changed;
        }

        /// <summary>
        /// 遊戲存檔了（savedAt 是那份存檔的識別）：記下拿出垃圾桶過的（takenOut，只留還在追蹤的，照 Tracked 的順序）。
        /// 回傳要不要寫檔（SlotStore.SaveTakenOut）：有拿出來過的就要（識別換成這份的），沒有的話，上次記過才要（清掉）。
        /// </summary>
        public bool SetTakenOut(ICollection<int> takenOut, double savedAt)
        {
            var now = Tracked.Where(t => takenOut.Contains(t.Id)).Select(t => t.Id).ToList();
            if (now.Count == 0 && TakenOut == null) return false;
            TakenOut = now.Count > 0 ? now : null;
            TakenOutAt = now.Count > 0 ? savedAt : (double?)null;
            return true;
        }

        /// <summary>
        /// 讀完檔時，哪些當成已經拿出垃圾桶過：讀的就是上次記的那份存檔才接上（loadedAt 是 DaySave.LoadedAt，讀備份時是 null），
        /// 其他的（早上的、備份、寫資料檔失敗過的）是空的，照樣提醒：多提醒一次沒關係，該提醒的不提醒東西就沒了。
        /// 識別要完全相等：存檔與資料檔寫的數字來回都不變，容許誤差只會多認錯。TakenOut 留著不清：之後再讀回那份時還要用。
        /// </summary>
        public List<int> TakenOutAfterLoad(double? loadedAt) =>
            TakenOut != null && loadedAt.HasValue && TakenOutAt == loadedAt
                ? TakenOut.Where(id => Tracked.Any(t => t.Id == id)).ToList()
                : new List<int>();

        /// <summary>
        /// 第 day 天早上的報告要加的那一行的內容（NightReport.TodayLine）：設定開著（enabled，Settings.NightReport）、
        /// 報告是這天的、內容不是空的才有，不然是 null（這晚沒換到東西、報告是別天的、讀了較早的存檔）。
        /// </summary>
        public string ReportTextFor(int day, bool enabled) =>
            enabled && ReportDay == day && !string.IsNullOrEmpty(ReportText) ? ReportText : null;

        /// <summary>
        /// 夜間服務跑完時對紀錄做的全部事情（NightReport.OnNightLate 都算好了才一次叫，中途出錯的話紀錄整份不動）：
        /// - EndNight：被清掉的（不在 inTrash 裡）和白天拿出來過的（takenOut）不再追蹤。
        /// - 這晚新換到的（fresh：放完之後新出現在垃圾桶裡的編號與名稱）加進追蹤，Day 是隔天；編號 0 與已經在追蹤的跳過。
        /// - 報告換成隔天早上的（reportText 是 null＝這晚沒換到東西，清掉上一晚的）。
        /// - waitForSave：接上了遊戲的存檔通知，等遊戲這晚的存檔寫成才寫資料檔（NightPending）；
        ///   false 時由 SlotStore.SaveAfterNight 馬上寫。
        /// </summary>
        public void FinishNight(int day, ICollection<int> inTrash, ICollection<int> takenOut, IEnumerable<(int id, string name)> fresh,
            string reportText, bool waitForSave)
        {
            EndNight(inTrash, takenOut);
            foreach (var (id, name) in fresh)
                if (id != 0 && Tracked.All(t => t.Id != id))
                    Tracked.Add(new TrackedItem { Id = id, Day = day + 1, Name = name });
            // 早上（天數加 1 之後）的報告才出現
            ReportDay = day + 1;
            ReportText = reportText;
            NightPending = waitForSave;
        }

        /// <summary>
        /// 被清掉的（不在 inTrash 裡）和拿出來過的（takenOut）不再追蹤，白天存檔時記的也清掉
        /// （那是昨天的存檔，已經從 Tracked 拿掉了）。夜間服務跑完時由 FinishNight 叫，這晚新換到的在那裡加。
        /// </summary>
        public void EndNight(ICollection<int> inTrash, ICollection<int> takenOut)
        {
            KeepOnly(inTrash);
            Tracked.RemoveAll(t => takenOut.Contains(t.Id));
            TakenOut = null;
            TakenOutAt = null;
            FutureDropped = false; // 從這天玩下去了：遊戲這晚的存檔寫成時整份寫回去（NightPending）
        }

        /// <summary>拿掉已經不在垃圾桶裡的（拿出來過就不再追蹤）。回傳有沒有改。</summary>
        public bool KeepOnly(ICollection<int> idsInTrash) => Tracked.RemoveAll(t => !idsInTrash.Contains(t.Id)) > 0;
    }

    /// <summary>
    /// slot_&lt;N&gt;.json 的讀寫。檔案放在哪裡由呼叫端給的兩個函式決定：遊戲裡是 ModHelper 的 ModData（存檔資料夾的
    /// ModData\dbfoxtw_exchange-preview\），離線測試是記憶體。不直接用 System.IO：遊戲的掃描會要求宣告檔案權限，玩家啟用時跳警告。
    /// JSON 用遊戲自帶的 Newtonsoft.Json（Managed 裡有；Mono 版沒有 System.Text.Json）。
    /// </summary>
    sealed class SlotStore
    {
        static readonly JsonSerializerSettings Json = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented, // 中文照原樣寫（Newtonsoft 預設不跳脫），打開檔案看得懂
            NullValueHandling = NullValueHandling.Ignore,
        };

        readonly Func<string, string> _read;
        readonly Action<string, string> _write;
        readonly Action<string> _warn;

        /// <param name="read">讀檔：檔名 → 內容，沒有這個檔回傳 null。</param>
        /// <param name="write">寫檔：檔名、內容。</param>
        public SlotStore(Func<string, string> read, Action<string, string> write, Action<string> warn)
        {
            _read = read;
            _write = write;
            _warn = warn ?? (_ => { });
        }

        public static string FileName(int slot) => $"slot_{slot}.json";

        /// <summary>Read 的結果：讀到了這場遊戲的資料，或為什麼沒有。</summary>
        enum ReadResult { Ok, Missing, ReadFailed, Bad, OtherRun }

        /// <summary>
        /// 讀第 slot 槽的檔，只讀、不寫（壞檔的 .bad 由 Load 另外寫）。Ok 時 r 是讀到的那份（tracked 裡的 null 拿掉了），其他時候是 null；
        /// text 是讀到的原內容（壞檔時 Load 拿去備份），error 是讀不了、壞檔時的錯誤訊息。
        /// </summary>
        ReadResult Read(int slot, string runId, out SlotRecord r, out string text, out string error)
        {
            var name = FileName(slot);
            r = null;
            text = null;
            error = null;
            try { text = _read(name); }
            catch (Exception e)
            {
                error = e.Message;
                return ReadResult.ReadFailed;
            }
            if (text == null) return ReadResult.Missing;
            SlotRecord x;
            try
            {
                x = JsonConvert.DeserializeObject<SlotRecord>(text, Json);
                if (x == null) throw new JsonException("內容是 null");
                if (x.Tracked == null) x.Tracked = new List<TrackedItem>();
                if (x.RunId != (runId ?? "")) return ReadResult.OtherRun; // 同一槽開了新遊戲
                // tracked 裡有 null 項目（手改過、或寫壞的檔）：DropFuture、KeepOnly 讀 t.Day、t.Id 會丟例外，
                // 這個存檔槽的報告、紙條、提醒就一直不動。拿掉那幾項、其他照用
                int nulls = x.Tracked.RemoveAll(t => t == null);
                // 記 log 出錯不能被下面的 catch 當成壞檔（那會把好好的資料整份重來）
                if (nulls > 0)
                    try { _warn($"{name} 的 tracked 有 {nulls} 項是 null，拿掉了、其他照用"); }
                    catch { }
                x.Slot = slot;
            }
            catch (Exception e)
            {
                error = e.Message;
                return ReadResult.Bad;
            }
            r = x;
            return ReadResult.Ok;
        }

        /// <summary>
        /// 讀第 slot 槽，讀得出成不成功（SaveTakenOut 重讀用）：讀到這場遊戲的資料才回傳 true；讀不了、壞檔、沒有檔案、是別場遊戲的
        /// 都回傳 false，r 是 null、why 寫原因。只讀、不寫（壞檔不備份成 .bad：下次正常的 Load 會處理）。
        /// </summary>
        public bool TryLoad(int slot, string runId, out SlotRecord r, out string why)
        {
            switch (Read(slot, runId, out r, out _, out var error))
            {
                case ReadResult.Ok: why = null; return true;
                case ReadResult.Missing: why = "沒有檔案"; return false;
                case ReadResult.ReadFailed: why = $"讀不了：{error}"; return false;
                case ReadResult.Bad: why = $"內容壞了：{error}"; return false;
                default: why = "是別場遊戲的"; return false;
            }
        }

        /// <summary>讀第 slot 槽；沒有檔案、壞掉（內容另存成 .bad 保留）或是別場遊戲的，回傳一份新的。</summary>
        public SlotRecord Load(int slot, string runId)
        {
            var name = FileName(slot);
            switch (Read(slot, runId, out var r, out var text, out var error))
            {
                case ReadResult.Ok:
                    return r;
                case ReadResult.ReadFailed:
                    try { _warn($"{name} 讀不了（{error}），改用新的一份"); } catch { /* 記 log 出錯照樣用新的一份 */ }
                    break;
                case ReadResult.Bad:
                    var bad = name + ".bad";
                    try { _write(bad, text); } catch { /* 備份失敗也照樣重來 */ }
                    try { _warn($"{name} 讀不了（{error}），改用新的一份；原內容備份成 {bad}"); } catch { /* 記 log 出錯照樣用新的一份 */ }
                    break;
            }
            return new SlotRecord { Slot = slot, RunId = runId ?? "" };
        }

        /// <summary>
        /// 整份寫回。ModHelper 只有整檔寫入（沒有先寫暫存檔再換名的做法），寫到一半當掉的話下次讀到壞檔，
        /// Load 會備份成 .bad 再重來：資料只跟最近一晚有關，丟了只是少一行報告、不再提醒，不影響遊戲。
        /// </summary>
        public void Save(SlotRecord r) => _write(FileName(r.Slot), JsonConvert.SerializeObject(r, Json));

        /// <summary>
        /// 遊戲白天存檔時寫回 TakenOut（SlotRecord.SetTakenOut 之後），回傳有沒有寫。讀的是較早一天的備份時（FutureDropped），記憶體裡那份已經沒有
        /// 之後那幾天的報告與追蹤，整份寫回的話，再讀回最新那天的存檔就不提醒了（2026-12-22 審查發現）：重讀資料檔、只換這兩欄。
        /// 重讀不到原本的內容（讀不了、壞檔、檔案不見了、是別場遊戲的）就不寫、記一行：Load 這時回傳空白的一份，
        /// 換兩欄寫回去會把原本的報告與追蹤蓋掉。這次的拿出來過的沒記到，只是讀這份存檔時多提醒一次。
        /// </summary>
        public bool SaveTakenOut(SlotRecord r)
        {
            if (!r.FutureDropped)
            {
                Save(r);
                return true;
            }
            if (!TryLoad(r.Slot, r.RunId, out var file, out var why))
            {
                try { _warn($"{FileName(r.Slot)} 重讀不到原本的內容（{why}），這次不記拿出垃圾桶過的，資料檔不動"); } catch { /* 記 log 出錯照樣不寫 */ }
                return false;
            }
            file.TakenOut = r.TakenOut;
            file.TakenOutAt = r.TakenOutAt;
            Save(file);
            return true;
        }

        /// <summary>
        /// 夜間服務跑完、SlotRecord.FinishNight 之後（ExchangePreviewMod.SaveAfterNight），回傳有沒有寫：等遊戲存檔的（NightPending）不寫，
        /// 留給 OnGameSaved；沒接上存檔通知的（101-Rev5 以前）馬上整份寫。寫的時候丟例外照樣丟給呼叫的人記 log。
        /// </summary>
        public bool SaveAfterNight(SlotRecord r)
        {
            if (r.NightPending) return false;
            Save(r);
            return true;
        }

        /// <summary>
        /// 遊戲的存檔寫成了（ExchangePreviewMod.OnGameSaved；takenOut 是拿出垃圾桶過的、savedAt 是那份存檔的識別），回傳有沒有寫檔。
        /// 先記下拿出垃圾桶過的（SetTakenOut）；昨晚的結果還沒寫（NightPending）就整份寫，寫成功才清掉旗標（寫的時候丟例外就留著，
        /// 下一次存檔再寫；例外照樣丟給呼叫的人記 log）。不然只在 SetTakenOut 說要寫時寫拿出來過的（SaveTakenOut）。
        /// </summary>
        public bool OnGameSaved(SlotRecord r, ICollection<int> takenOut, double savedAt)
        {
            bool changed = r.SetTakenOut(takenOut, savedAt);
            if (r.NightPending)
            {
                Save(r);
                r.NightPending = false;
                return true;
            }
            return changed && SaveTakenOut(r);
        }

        /// <summary>給除錯 log 用的摘要。</summary>
        public static string Describe(SlotRecord r) =>
            $"第 {r.Slot} 槽：報告={(r.ReportDay.HasValue ? $"第 {r.ReportDay} 天「{r.ReportText}」" : "沒有")}，追蹤 {r.Tracked.Count} 件" +
            (r.Tracked.Count > 0 ? "（" + string.Join("、", r.Tracked.Select(t => $"{t.Name}#{t.Id}")) + "）" : "");
    }
}
