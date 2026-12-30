# 版本紀錄（Changelog）

## v2.8.0（2026-12-30）

對應遊戲版本：正式版 1.0（VERSION 102-REV2）

- 垃圾桶提示的「其餘 N 件會被清掉」換成兩行：差一點的，和值錢的（預估價值 16 以上，寫出最貴的 3 種，其他寫件數）。便宜的東西不再提。（預設行為改變）
- 營業結束時也用橘字提醒值錢的東西今晚會被清掉，交易所還沒解鎖時也會提醒；差一點的東西也列進提醒。
- 成瓶成盒的便宜東西（例如一瓶淨水錠、水質檢測試劑盒）看裡面加起來的價格；上鎖的箱子只看箱子本身；走私者暗格（改進）裡的不會被清掉，不列。
- 新設定「值錢東西的提醒」「值錢東西的最低價格」（填 0 就全部都算）；「結束一天的提醒」改名「交易所東西的提醒」，原本的設定會保留。
- 修正：交易所換來的物資箱還沒打開時，結束一天的提醒會把箱子裡的東西也列出來。現在只寫箱子。
- 模組畫面的預覽圖換成和 Workshop 一樣的。

**English**

Supported game version: full release 1.0 (VERSION 102-REV2)

- The tooltip's "N other items will be cleared" is now two lines: items from incomplete trades, and valuables (Est. Value 16 or more; the 3 most valuable are named and the rest are counted). Cheap items are no longer mentioned. (default changed)
- The End of Day screen now also warns in orange when valuables will be cleared tonight, even before the Exchange is unlocked. Items from incomplete trades are now part of the reminder too.
- Cheap items in a bottle or box (e.g. a Bottle of Water Purification Tablets or a Water Testing Kit) count by their total value; for locked crates, only the crate itself counts; items in a Smuggler's Bay (Modified) aren't cleared, so they aren't listed.
- New settings: "Valuables reminder" and "Minimum value for valuables" (0 includes everything). "End of day reminder" is now called "Exchange items reminder"; your choice is kept.
- Fixed: the end of day reminder listed what was inside a supply crate from the Exchange before you opened it. Now it only names the crate.
- The preview image on the Mods screen is now the same as on the Workshop.

## v2.7.3（2026-12-23）

對應遊戲版本：正式版 1.0（VERSION 102-REV2）

- 修正：遊戲 VERSION 102-REV2 起，早上的報告會跟著白天的存檔存起來，這個 mod 加的那一行也被存了進去（過一晚就會清掉）。現在那一行不會進存檔，讀白天的存檔時照樣看得到；已經存進去的，讀檔時會清掉。
- 修正：睡覺時遊戲的存檔沒寫成（例如檔案被鎖住、遊戲當掉），重新讀檔後，待收貨的提醒會不見。
- 修正：讀較早一天的存檔、白天又存檔時，如果剛好讀不到 mod 的資料檔，夜間報告的交易所那行和待收貨會不見。

**English**

Supported game version: full release 1.0 (VERSION 102-REV2)

- Fixed: from game VERSION 102-REV2 the morning report is stored in saves made during the day, and the line this mod adds was stored with it (until the next night). The line no longer goes into your save, and it still shows when you load a save made during the day. Lines already stored are removed when the save is loaded.
- Fixed: if the game failed to save when you went to sleep (for example, the file was locked or the game crashed), the pick up reminder was gone after loading again.
- Fixed: if the mod's data file could not be read while saving during the day on a save loaded from an earlier day, the night report's Exchange line and the pick up reminder disappeared.

## v2.7.2（2026-12-22）

對應遊戲版本：正式版 1.0（VERSION 101-REV5，也支援 beta 分支的 102-REV1）

- 支援遊戲 VERSION 102-REV1 的新規則：空白鑰匙卡（已破解）存的指揮權限不再能代替其他鑰匙卡。提示、垃圾桶紙條和結束一天的提醒照新規則算，101 照舊。
- 夜間報告也會列出遊戲在交易之外多送的東西。
- 修正：讀較早一天的存檔看一下，再讀回最新的存檔時，夜間報告的交易所那行和待收貨會不見。
- 修正：遊戲 VERSION 101-REV6 起白天也會存檔，讀回白天的存檔時，交易所換來、拿出來過又放回垃圾桶的東西會重新顯示待收貨。
- 包裡多了一張預覽圖（`preview.png`）：從 Nexus、GitHub 下載的，在主選單的模組畫面選到這個 mod 時會顯示。

**English**

Supported game version: full release 1.0 (VERSION 101-REV5; the 102-REV1 beta branch is also supported)

- Updated for the new rule in game VERSION 102-REV1: Command access stored on a Hacked Blank Keycard can no longer stand in for other keycards. The tooltip, trash can note and end of day reminder follow the new rule; VERSION 101 works as before.
- The night report now also lists anything extra the game adds to the trades.
- Fixed: loading a save from an earlier day and then the latest one again made the night report's Exchange line and the pick up reminder disappear.
- Fixed: from game VERSION 101-REV6 the game also saves during the day, and after loading such a save, items from the Exchange that you had taken out and put back in the trash can were shown as ready to pick up again.
- The mod now includes a preview image (`preview.png`), shown on the main menu's Mods screen for downloads from Nexus and GitHub.

## v2.7.1（2026-12-11）

對應遊戲版本：正式版 1.0（VERSION 101-REV5）

- 遊戲 VERSION 101-REV5 起，空白鑰匙卡（已破解）在每種語言都有了名稱，中文、日文、法文的名稱本身就帶括號。這三種語言的成交行，扣的權限改用方括號，例如「空白鑰匙卡（已破解）[扣醫療 ×2]」，不再兩組括號連在一起。

**English**

Supported game version: full release 1.0 (VERSION 101-REV5)

- From game VERSION 101-REV5, the Hacked Blank Keycard has a name in every language, and in Chinese, Japanese and French that name already ends in brackets. In these three languages the trade line now shows the access used in square brackets, e.g. "Carte piratée (vierge) [utilise santé x2]", instead of a second pair of brackets.

## v2.7.0（2026-12-10）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 101-REV4）

- 支援遊戲 VERSION 101-REV3 起的新規則：垃圾桶裡駭改空白鑰匙卡存的權限可以代替鑰匙卡付交換（先用真的鑰匙卡；指揮的權限要等每筆交換都輪過一次，才補給還缺卡的那幾筆）。提示、垃圾桶紙條和結束一天的提醒照這個規則算，成交行寫出扣了什麼權限，例如「一次性鑰匙卡（醫療）×2、駭改空白鑰匙卡（扣醫療 ×2）→ 醫療艙物資箱」。
- 修正：遊戲 VERSION 101-REV3 起，夜間報告的交易所那行不見了。
- 裝了地下交易所加次時：它只算真的鑰匙卡，駭改空白鑰匙卡存的權限不會拿來付，提示會多一行說明。
- 相容性的細節與遊戲本身的行為：https://steamcommunity.com/workshop/filedetails/discussion/3829028450/573807881774832551/

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; the 101-REV4 beta branch is also supported)

- Updated for the new rules from game VERSION 101-REV3: a Hacked Blank Keycard's stored access in the trash can pays for keycard trades in place of keycards (real keycards first; Command access only goes to trades still short after every trade has had its turn). The tooltip, trash can note and end of day reminder follow these rules, and the trade line shows the access used, e.g. "Disposable Keycard (Medical) x2, Hacked Blank Keycard (uses Medical x2) for Medical Bay Supply Crate".
- Fixed: from game VERSION 101-REV3, the night report's Exchange line was missing.
- With Nightly Exchange Trades: it only counts real keycards, so a Hacked Blank Keycard's stored access isn't used; the tooltip says so in an extra line.
- Compatibility details and the game's own behavior: https://steamcommunity.com/workshop/filedetails/discussion/3829028450/573807881774832420/

## v2.6.0（2026-12-03）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV16）

- 新設定「走私者暗格（改進）防呆」（預設開）：走私者暗格（改進）裡，上鎖的箱子或機器裡有東西今晚會被交易所收走時，結束一天的畫面在清潔服務那一列下面用橘字提醒，寫出是哪個箱子、哪台機器裡的什麼（例如「熔爐裡的性能模組、效率模組」）。直接放在暗格裡的東西、其他容器（例如打開過的箱子）裡的東西不提醒。遊戲 VERSION 100-REV16 起才有作用。
- 修正：拾荒者信物那筆交換的黑市聲望照遊戲實際加的寫，算進難度與開局特性「大嘴巴」，最多兩位小數（例如困難模式「黑市聲望 +18.75」）；原本一律寫 +25。夜間報告也一樣，快到上限時加不到 1 點的那筆不會再從報告消失。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; the 100-REV16 beta branch is also supported)

- New "Smuggler's Bay (Modified) warning" setting (on by default): when the Exchange will take items tonight from locked crates or machines inside a Smuggler's Bay (Modified), the End of Day screen shows an orange line under the Janitorial Service row naming the crate or machine and the items (e.g. "in the Furnace, Performance Module, Efficiency Module"). Items placed directly in the bay or in other containers (such as opened crates) aren't covered. Works from game VERSION 100-REV16 on.
- Fixed: the Scavenger's Token trade now shows the Blackmarket Reputation the game actually gives, with the difficulty and the Blabbermouth perk applied, to up to two decimal places (e.g. "Blackmarket Reputation +18.75" on Hard Mode); it always said +25 before. The night report does the same, and a gain of less than 1 near the cap no longer drops out of the report.

## v2.5.0（2026-11-29）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV16）

- 和地下交易所加次（Nightly Exchange Trades）mod 相容：裝了它之後，提示、垃圾桶紙條、夜間報告和結束一天的提醒照它設定的每晚次數（常駐、促銷分開設）與順序（先換本週促銷、再換常駐）算。同一筆換好幾次合併成一行（例如「一次性鑰匙卡（治安） ×6 → 治安部物資箱 ×2」），夢塵寫當晚最低的純度；次數用完還剩的寫「（次數用完）」；本週促銷的標題寫每晚幾次。原本照每筆每晚一次算，第二次以後要用的東西會被說成多放、會被清掉。
- 和 Stackable Keycards 一起裝時：地下交易所加次換不到的疊著的鑰匙卡，提示寫「疊著的…換不到（拆開再放）」，結束一天的提醒也會列出來。
- 西班牙文：設定「清單紅字」的說明裡的遊戲名詞改成小寫，和遊戲的譯文一樣。
- 相容性的細節、限制與遊戲本身的行為：https://steamcommunity.com/workshop/filedetails/discussion/3829028450/573807881774832551/

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; the 100-REV16 beta branch is also supported)

- Works with the Nightly Exchange Trades mod: with it installed, the tooltip, the trash can note, the night report and the end of day reminder follow its trades per night (set separately for permanent and promotional exchanges) and its order (this week's promotions first, then the permanent ones). The same trade made several times shows as one line (e.g. "Disposable Keycard (Security) x6 for Security Department Supply Crate x2"), and Dream Dust shows the night's lowest purity; extras left after the last trade say "(no trades left)"; the promotions header shows how many trades per night. Before, each trade was counted once per night, so items for the second and later trades were called extras that would be cleared.
- With Stackable Keycards also installed, stacked keycards that Nightly Exchange Trades can't trade show "can't be traded (unstack them first)", and the end of day reminder lists them.
- Spanish: game names in the "Exchange list warning" setting description are now lowercase, like the game's own text.
- Compatibility details, limits and the game's own behavior: https://steamcommunity.com/workshop/filedetails/discussion/3829028450/573807881774832420/

## v2.4.1（2026-11-19）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV16）

- 遊戲 VERSION 100-REV16 起，清潔服務也不會清掉走私者暗格（改進）裡的容器裡的東西，提示、垃圾桶紙條和結束一天的提醒都照遊戲的規則算，舊版遊戲照舊。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; the 100-REV16 beta branch is also supported)

- Since game VERSION 100-REV16, the Janitorial Service also leaves items in containers inside a Smuggler's Bay (Modified); the tooltip, the trash can note and the end of day reminder now follow that, and older game versions work as before.

## v2.4.0（2026-11-15）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV14）

- 新功能：垃圾桶紙條可以貼在正面、蓋子上（順著蓋子斜貼）或掛在垃圾桶上方的櫃檯邊，在設定「垃圾桶紙條」選。原本的開關換成下拉選單，關掉是 Off，原本的設定會照舊。別的 mod 在垃圾桶正面貼了東西時，可以換到上面去。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; the 100-REV14 beta branch is also supported)

- New: the trash can note can go on the front, on the lid (slanted along it) or hang from the counter above the trash can; choose in the "Trash can note" setting. The on/off switch is now a dropdown (Off turns it off), and your old choice is kept. Handy when another mod sticks something on the front of the trash can.

## v2.3.0（2026-11-15）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV14）

- 和 Stackable Keycards mod 相容：裝了它之後，垃圾桶裡疊在一起的鑰匙卡照張數算（提示、紙條、夜間報告、結束一天的提醒）。原本一疊只算 1 張，例如 4 張一次性鑰匙卡（醫療）疊成一疊時，提示說還差 3 張。
- 修正：提示與結束一天的提醒換行時，數量（例如「×2」）不會再和前面的名稱分開。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; the 100-REV14 beta branch is also supported)

- Works with the Stackable Keycards mod: with it installed, stacked keycards in the trash can are counted card by card (tooltip, note, night report, end of day reminder). A stack used to count as one card; for example, a stack of 4 Disposable Keycards (Medical) showed 3 more needed.
- Fixed: when a line wraps in the tooltip or the end of day reminder, a count (such as "x2") no longer gets separated from the name before it.

## v2.2.0（2026-11-14）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV14）

- 垃圾桶提示、紙條、夜間報告、結束一天的提醒、清單紅字和設定的文字多了俄文、德文、日文、法文、西班牙文、波蘭文，跟著遊戲的語言切換。
- 英文的件數照單複數寫：1 other item、3 other items（原本是 item(s)）。
- 繁中：搭配繁中 mod 2.12.0 起，句子裡兩個字的物品名稱（例如鐵撬）照樣換成繁中的用詞。
- 修正：交易所清單的紅字，聲望的數字不會再被拆成兩行（「-」和「200」）。
- 對應 VERSION 100-REV13（也支援 beta 分支的 100-REV14）。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; the 100-REV14 beta branch is also supported)

- The trash can tooltip, the note, the night report line, the end of day reminder, the Exchange Directive warning and the settings are now also in Russian, German, Japanese, French, Spanish and Polish, following the game's language.
- English counts now use singular and plural: 1 other item, 3 other items (was item(s)).
- Traditional Chinese: with the Traditional Chinese mod 2.12.0 or later, two-character item names inside sentences are converted again.
- Fixed: in the red text on the Exchange Directive, the reputation numbers are no longer split across two lines ("-" and "200").
- Supports VERSION 100-REV13 (also the 100-REV14 beta).

## v2.1.1（2026-11-04）

對應遊戲版本：正式版 1.0（主選單左下角顯示 VERSION 100-REV6，也支援 beta 分支的 100-REV7）

- 修正：交易所收走容器（例如走私者暗格、一包營養果種子）時，裡面沒被收走的東西會跟著一起不見。提示原本還把它們算給之後的交易，例如種子促銷那週，把裝了種子的一包營養果種子放進走私者暗格時，會說種子那筆也換得到能量電池（實際上不會，包跟著暗格沒了）。現在照遊戲實際的結果。
- 修正：會被清潔服務清掉的容器（例如背包）裡的危險廢棄物，會跟著容器一起被清掉。提示原本當成會留在垃圾桶。

**English**

Supported game version: full release 1.0 (the main menu shows VERSION 100-REV6; the 100-REV7 beta branch is also supported)

- Fixed: when the Exchange takes a container (such as a Smuggler's Bay or a Packet of Nutrifruit Seeds), whatever it doesn't take from inside goes with it. The tooltip still counted those items for later trades; for example, in a week with the seed promotion, with a Packet of Nutrifruit Seeds (with seeds in it) inside a Smuggler's Bay it said the seed trade for an Energy Cell would also go through (it doesn't: the packet is gone with the bay). It now follows what the game actually does.
- Fixed: hazardous waste inside a container that the Janitorial Service clears (such as a backpack) is cleared along with it. The tooltip used to treat it as staying in the trash can.

## v2.1.0（2026-11-01）

對應遊戲版本：正式版 1.0（主選單左下角顯示 VERSION 100-REV6，也支援 beta 分支的 100-REV7）

- 新增：垃圾桶提示的最後列出這週地下交易所的三筆促銷交易（要丟什麼 → 換到什麼），和地下交易所清單上的一樣，不用再去翻那張清單。列出時垃圾桶的提示框會變寬（只有垃圾桶，其他東西的提示不變）。
- 新設定「垃圾桶提示列出本週促銷」（`TrashPromos`，預設開）：不想看可以在 Mods 畫面裡這個 mod 的設定關掉，關掉後提示和以前一樣。

**English**

Supported game version: full release 1.0 (the main menu shows VERSION 100-REV6; the 100-REV7 beta branch is also supported)

- New: the trash can tooltip now ends with the three promotional exchanges running this week (what to put in for what you get), the same as on the Underground Exchange Directive, so you don't have to go and find it. The trash can tooltip gets wider while they're shown (only the trash can; other tooltips are unchanged).
- New setting "Weekly promotions in tooltip" (`TrashPromos`, on by default): turn it off in this mod's settings on the Mods screen and the tooltip is the same as before.

## v2.0.1（2026-10-31）

對應遊戲版本：正式版 1.0（主選單左下角顯示 VERSION 100-REV5）

- 修正：遊戲 VERSION 100-REV5 起，走私者暗格（改進）和直接放在裡面的東西留在垃圾桶過夜，清潔服務不會清掉。提示、垃圾桶紙條、結束一天的提醒原本還把它們算成會被清掉，現在照遊戲的新規則；暗格裡的東西照樣可能被交易所收走。
- 交易所送來的走私者暗格（改進）留在垃圾桶時，紙條不再顯示「待收貨」（反正不會被清掉）。原本暗格留多久，紙條就卡在「待收貨」多久，看不到「可交易」「多放了」。直接放進暗格裡的換來品也一樣不算待收貨。
- 修正：英文介面的提示少了箭頭（正式版的英文字型沒有「→」，顯示成空白），改寫成「10mm Ammunition x2 for random food」「(2 more for New Water Filter)」。中文照舊。

**English**

Supported game version: full release 1.0 (the main menu shows VERSION 100-REV5)

- Fixed: since game VERSION 100-REV5, the Smuggler's Bay (Modified) and items placed directly inside it stay in the trash can overnight instead of being cleared by the Janitorial Service. The tooltip, the trash can note and the end of day reminder still counted them as cleared; they now follow the game's new rule. The Exchange can still take items from inside the bay.
- A Smuggler's Bay (Modified) from the Exchange left in the trash can no longer makes the note show Pick up, since it won't be cleared. Before, the note stayed on Pick up for as long as the bay was there, hiding Ready and Too many. Items from the Exchange that you put directly inside the bay don't count for Pick up either.
- Fixed: the arrow was missing from the English tooltip (the full release's English font has no "→", so it showed as a blank). It now reads "10mm Ammunition x2 for random food" and "(2 more for New Water Filter)".

## v2.0.0（2026-10-29）

對應遊戲版本：正式版 1.0（主選單左下角顯示 VERSION 100）

- 支援正式版：改成遊戲官方的 mod 格式，不需要 MelonLoader。裝在遊戲資料夾的 `Mods\dbfoxtw.exchange-preview\`，在主選單的模組畫面啟用。不需要任何權限，啟用時不會跳出權限確認。
- 新增夢塵的純度提示：夢塵的交換會成交時，產出後面寫出純度和下一級的門檻，例如「（純度合計 85，120 以上更好）」；促銷交易的四瓶夢塵在正式版改成看平均純度，例如「（平均純度 72，80 以上更好）」。只寫門檻，不列每一級會給什麼。
- 設定移到模組畫面裡這個 mod 的設定視窗，按套用就生效。紀錄改存在存檔資料夾的 `ModData\dbfoxtw_exchange-preview\`。Demo 版在 `MelonPreferences.cfg` 的設定與 `UserData\ExchangePreview\` 的紀錄不會搬過來，設定回到預設值。
- 結束一天的提醒跟著正式版新的結束一天畫面，放在清潔服務那一列下面。
- Demo 版（v1.0.2）在正式版不能用；這一版起不再支援 Demo。

**English**

Supported game version: full release 1.0 (the main menu shows VERSION 100)

- Full release support: now uses the game's official mod format; MelonLoader is not needed. It goes in `Mods\dbfoxtw.exchange-preview\` in the game folder and is enabled on the Mods screen of the main menu. No permissions are needed, so there is no permission prompt when you enable it.
- New Dream Dust purity hint: when a Dream Dust trade will go through, the purity and the next threshold follow the reward, e.g. "(total purity 85, 120+ is better)"; the four-vial promotional exchange now uses the average purity in the full release, e.g. "(average purity 72, 80+ is better)". Only the thresholds are shown, not what each tier gives.
- Settings moved to this mod's settings window on the Mods screen and apply as soon as you press Apply. Records are now kept in `ModData\dbfoxtw_exchange-preview\` in the save folder. Settings in the Demo's `MelonPreferences.cfg` and records in `UserData\ExchangePreview\` are not carried over; the settings start from the defaults.
- The end of day reminder follows the full release's new End of Day screen and sits under the Janitorial Service row.
- The Demo version (v1.0.2) does not work on the full release; Demo support ends with this version.

## v1.0.2（2026-10-19）

對應遊戲版本：DEMO Version 050REV5-L

- 實機確認可以在 Demo 050REV5-L 使用（程式沒有改變）。
- 原始碼搬到合併的 repo [dbfoxtw/probably-stolen-mods](https://github.com/dbfoxtw/probably-stolen-mods)（`mods/exchange-preview`）。
- 壓縮檔名加上 Demo（`ProbablyStolen-ExchangePreview-Demo-1.0.2.zip`）。

**English**

Supported game version: DEMO Version 050REV5-L

- Tested in game on Demo 050REV5-L (no code changes).
- The source code moved to the combined repository [dbfoxtw/probably-stolen-mods](https://github.com/dbfoxtw/probably-stolen-mods) (`mods/exchange-preview`).
- The zip file name now includes Demo (`ProbablyStolen-ExchangePreview-Demo-1.0.2.zip`).

## v1.0.1（2026-10-09）

對應遊戲版本：DEMO Version 049-REV5-L

- 修正：提示裡夢塵 ×2 的產出寫成「隨機違禁品」，改成和交易所清單一樣的「隨機合法商品」；指揮鑰匙卡補上數量（隨機鑰匙卡 ×2）。
- 提示的最後一行、夜間報告那行的句尾加上灰字「交易所預覽」，截圖時看得出是 mod 加的。
- 被禁止使用時，交易所清單紅字的第一行改成「地下交易所不跟你交易」。

**English**

Supported game version: DEMO Version 049-REV5-L

- Fixed: the tooltip said Vial of "Dream Dust" x2 gives "random contraband"; it now says "Random Legal Goods", like the Exchange Directive. The Command keycard trade now shows the count (random keycard x2).
- The tooltip's last line and the end of the night report line now show "Exchange Preview" in gray, so screenshots make clear which parts come from the mod.
- When you're banned, the first red line on the Exchange Directive now reads "The Underground Exchange won't trade with you".

## v1.0.0（2026-10-09）

對應遊戲版本：DEMO Version 049-REV5-L

首次發布。

- 垃圾桶提示：今晚地下交易所會成交的（收走什麼 → 換到什麼）、差一點的、多放的、其餘會被清掉的；夢塵純度不夠、今晚沒勾清潔服務時提醒。
- 垃圾桶上的紙條或蓋子上的燈：無交易、可交易、多放了、待收貨、禁止交易。
- 夜間報告多一行，寫出交易所在垃圾桶裡留下了什麼；不會寫進存檔。
- 結束一天的提醒：交易所換來的東西還在垃圾桶裡、或多放的東西今晚會被清掉時提醒。
- 黑市聲望太低被禁止使用交易所時，提示和交易所清單用紅字寫出目前的聲望和門檻。
- 設定檔可以分別關掉各項功能；交易所解鎖前什麼都不顯示。
- 介面有英文、簡中；繁中要另外裝繁體中文化 mod。

**English**

Supported game version: DEMO Version 049-REV5-L

Initial release.

- Trash can tooltip: what the Underground Exchange will trade tonight (what is taken → what you get), trades that are almost there, extra items, and how many other items will be cleared; warns about low Dream Dust purity and when the Janitorial Service is off tonight.
- A note on the trash can or the light on its lid: No deal, Ready, Too many, Pick up, Banned.
- A night report line listing what the Exchange left in the trash can; never written into your save.
- End of day reminder when items from the Exchange are still in the trash can, or extra items will be cleared tonight.
- When your Blackmarket Reputation is too low to use the Exchange, the tooltip and the Exchange Directive show your reputation and the threshold in red.
- Each feature can be turned off in the settings; nothing is shown until the Exchange is unlocked.
- English and Simplified Chinese UI; Traditional Chinese with the Traditional Chinese Translation mod.
