Probably Stolen 交易所預覽 mod（Exchange Preview） v{version}
==========================================================

滑鼠移到店裡的垃圾桶，就看得到今晚地下交易所會換成什麼、哪些東西會被清掉。
對應遊戲版本：正式版 1.0（VERSION 102-REV2）

程式由 Claude 撰寫、GPT 審查，功能設計與實機測試由作者進行。如果有任何 bug 歡迎回報
（https://www.nexusmods.com/probablystolen/mods/509?tab=bugs
 或 https://github.com/dbfoxtw/probably-stolen-mods/issues）。

【安裝】
也可以從 Steam 工作坊訂閱（https://steamcommunity.com/sharedfiles/filedetails/?id=3829028450），訂閱後照第 2 步啟用。
找遊戲資料夾：Steam 遊戲庫 → 在遊戲上按右鍵 → 管理 → 瀏覽本機檔案（裡面有 Probably Stolen.exe）。

1. 關閉遊戲，把這個壓縮檔裡的 dbfoxtw.exchange-preview 資料夾，解壓縮到遊戲資料夾的 Mods 資料夾裡
   （解壓後是 Mods\dbfoxtw.exchange-preview\manifest.xml）。
2. 開遊戲，在主選單的「Mods」（模組）畫面啟用「Exchange Preview」，再重開遊戲。
3. 讀檔進到店鋪畫面。交易所解鎖後，垃圾桶上會出現紙條，滑鼠移上去就看得到預覽。
更新 mod 時：關閉遊戲，刪掉舊的 Mods\dbfoxtw.exchange-preview 資料夾，再重做第 1 步（舊版留下的檔可能讓遊戲不能啟用 mod）。
設定和資料都會保留。
Demo 版（v1.0.2 以前，MelonLoader）在正式版不能用；Demo 時的設定與紀錄不會搬過來，設定回到預設值。

【移除】
關閉遊戲，刪除遊戲資料夾裡的 Mods\dbfoxtw.exchange-preview 資料夾（或在 Mods 畫面停用）。
要清乾淨的話，再刪掉存檔資料夾（%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen）裡的
ModConfigs\dbfoxtw.exchange-preview.json 與 ModData\dbfoxtw_exchange-preview 資料夾（如果有）。

【功能】
- 垃圾桶提示：會成交的（收走什麼 → 換到什麼）、差一點的（還差幾個）、
  多放的（每晚只換一次；裝了地下交易所加次 mod 時照它設定的次數）、
  會被清掉的值錢東西（預估價值 16 以上，數字可以在設定裡改；其他便宜的東西不提）；
  夢塵純度不夠、今晚沒勾清潔服務時也會提醒。
- 本週促銷：垃圾桶提示最後列出這週地下交易所的三筆促銷交易（要丟什麼 → 換到什麼），列出時提示框會變寬。
- 夢塵的純度：夢塵的交換會成交時，產出後面寫出純度和下一級的門檻，例如「（純度合計 85，120 以上更好）」；
  促銷交易的四瓶夢塵看平均純度，例如「（平均純度 72，80 以上更好）」。只寫門檻，不列每一級會給什麼。
- 垃圾桶上的紙條（或蓋子上的燈）：無交易、可交易、多放了、待收貨、禁止交易。
  紙條可以貼在正面、蓋子上，或掛在上方的櫃檯邊。
- 夜間報告：交易所換成功時多一行紫色，寫出在垃圾桶裡留下了什麼。
- 結束一天的提醒：今晚會被清掉的東西裡，交易所換來還沒拿的、多放的、差一點成交的用紫字，
  值錢的用橘字（和垃圾桶提示用同一個數字）。更便宜的東西不會列出來。
- 走私者暗格（改進）和直接放在裡面的東西，清潔服務不會清掉（遊戲 VERSION 100-REV5 起；
  100-REV16 起放在暗格裡的容器裡的東西也不會），所以不算在會被清掉的東西裡，
  交易所送來的暗格留在垃圾桶，紙條也不會顯示待收貨；暗格裡的東西照樣可能被交易所收走。
- 走私者暗格（改進）防呆：暗格裡上鎖的箱子或機器裡有東西今晚會被交易所收走時，結束一天用橘字提醒，
  寫出是哪個箱子、哪台機器裡的什麼（遊戲 VERSION 100-REV16 起才有作用）。
- 黑市聲望太低被禁止使用交易所時，提示和交易所清單用紅字寫出目前的聲望和門檻。
- 交易所還沒解鎖時，只有結束一天的值錢東西提醒會顯示，那一行不會提到交易所，不會爆雷。

【設定】
在遊戲的 Mods 畫面打開這個 mod 的設定，按套用就生效，不用重開遊戲：
垃圾桶提示、垃圾桶提示列出本週促銷、清單紅字、夜間報告、交易所東西的提醒、值錢東西的提醒、
走私者暗格（改進）防呆預設開；
值錢東西的最低價格預設 16（預估價值在這個數字以上才算值錢，0＝全部都算）；
垃圾桶紙條預設貼在正面（Front），也可以選 Off、Lid、Counter（遇到其他在垃圾桶正面貼東西的 mod 時，可以改成 Lid 或 Counter）；
垃圾桶的燈（蓋子上的燈）預設關，可以和紙條同時開。

【說明】
- 不讀寫遊戲的存檔檔案。夜間報告那一行只在顯示報告時才加上去，顯示完就拿掉，不會寫進存檔。
  mod 自己的小紀錄存在存檔資料夾的 ModData\dbfoxtw_exchange-preview\slot_<N>.json
  （讀檔重看報告時補回那一行、記下交易所換來的東西），不會跟著 Steam 雲端同步。
- 不需要任何權限，啟用時不會跳出權限確認。
- 介面跟著遊戲的語言：英文、簡中、俄文、德文、日文、法文、西班牙文、波蘭文，其他語言顯示英文。
  繁體中文介面要另外裝玩家自製的「Probably Stolen 繁體中文化 mod」
  （https://www.nexusmods.com/probablystolen/mods/280），裝了以後在遊戲裡選簡中，這個 mod 就會顯示繁中。
- 相容性：Stackable Keycards mod（疊在一起的鑰匙卡照張數算）、地下交易所加次 mod（照它設定的每晚次數與順序算）。
  細節、限制與遊戲本身的行為：
  https://steamcommunity.com/workshop/filedetails/discussion/3829028450/573807881774832551/
- 已知限制：遊戲之後如果改了交換清單，新的交換會顯示「？」，要等 mod 更新；
  隨機的產出只寫類別（隨機食物、隨機模組…），實際拿到哪一件由遊戲當晚決定。

【授權】
- 本 mod：MIT 授權（LICENSE.txt）。原始碼：https://github.com/dbfoxtw/probably-stolen-mods/tree/main/mods/exchange-preview
- 遊戲的文字、名稱與素材，權利屬於 Questing Goose Studio。


Probably Stolen Exchange Preview mod v{version}
-----------------------------------------------

Hover over the trash can in your shop to see what the Underground Exchange will take and leave tonight,
and what the Janitorial Service will clear.
Supported game version: full release 1.0 (VERSION 102-REV2)

The code was written by Claude and reviewed by GPT; the feature design and in-game testing were done by the author.
Bug reports are welcome
(https://www.nexusmods.com/probablystolen/mods/509?tab=bugs
 or https://github.com/dbfoxtw/probably-stolen-mods/issues).

Install
You can also subscribe on the
Steam Workshop (https://steamcommunity.com/sharedfiles/filedetails/?id=3829028450)
and enable it as in step 2.
Find the game folder: Steam library → right-click the game → Manage → Browse local files
(it contains Probably Stolen.exe).

1. Close the game and extract the dbfoxtw.exchange-preview folder from this archive into the Mods folder
   in the game folder (you should get Mods\dbfoxtw.exchange-preview\manifest.xml).
2. Start the game, enable "Exchange Preview" on the Mods screen of the main menu, and restart the game.
3. Load your save. Once the Exchange is unlocked, a note appears on the trash can; hover over it for the preview.
To update the mod: close the game, delete the old Mods\dbfoxtw.exchange-preview folder, and repeat step 1
(files left over from an old version can stop the game from enabling the mod). Your settings and data are kept.
The Demo version (v1.0.2 and earlier, MelonLoader) does not work on the full release; its settings and records
are not carried over, so the settings start from the defaults.

Uninstall
Close the game and delete the Mods\dbfoxtw.exchange-preview folder in the game folder (or disable it on the Mods screen).
To remove everything, also delete ModConfigs\dbfoxtw.exchange-preview.json and the ModData\dbfoxtw_exchange-preview
folder (if any) in the save folder (%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen).

Features
- Trash can tooltip: trades that will go through (what is taken → what you get), trades that are almost there
  (how many more), extra items (each trade happens once per night, or as many times as the Nightly Exchange Trades
  mod is set to), and valuables that will be cleared (Est. Value 16 or more; you can change the number in the
  settings; other cheap items aren't mentioned);
  also warns about low Dream Dust purity and when the Janitorial Service is off tonight.
- This week's promotions: the trash can tooltip ends with the three promotional exchanges running this week
  (what to put in for what you get); the tooltip gets wider while they're shown.
- Dream Dust purity: when a Dream Dust trade will go through, the purity and the next threshold follow the reward,
  e.g. "(total purity 85, 120+ is better)"; the four-vial promotional exchange uses the average purity,
  e.g. "(average purity 72, 80+ is better)". Only the thresholds are shown, not what each tier gives.
- A note on the trash can (or the light on its lid): No deal, Ready, Too many, Pick up, Banned.
  The note can go on the front, on the lid, or hang from the counter above.
- Night report: a purple line listing what the Exchange left in the trash can.
- End of day reminder of what will be cleared tonight: items from the Exchange still in the trash can, extra items
  and items from incomplete trades in purple, and valuables in orange (using the same number as the tooltip).
  Cheaper things aren't listed.
- The Smuggler's Bay (Modified) and items placed directly inside it are not cleared by the Janitorial Service
  (since game VERSION 100-REV5; since 100-REV16, items in containers inside the bay aren't either),
  so they are not counted as cleared, and a bay from the Exchange left in the trash can doesn't make
  the note show Pick up. The Exchange can still take items from inside the bay.
- Smuggler's Bay (Modified) warning: when the Exchange will take items tonight from locked crates or machines
  inside the bay, an orange line at the end of the day names the crate or machine and the items
  (from game VERSION 100-REV16 on).
- When your Blackmarket Reputation is too low to use the Exchange, the tooltip and the Exchange Directive
  show your reputation and the threshold in red.
- Until the Exchange is unlocked, only the end of day reminder about valuables is shown. It doesn't mention
  the Exchange, so there are no spoilers.

Settings
Open this mod's settings on the game's Mods screen; changes apply as soon as you press Apply, no restart needed:
trash can tooltip, weekly promotions in tooltip, Exchange list warning, night report, Exchange items reminder,
valuables reminder and Smuggler's Bay (Modified) warning are on by default; the minimum value for valuables
is 16 by default (items with an Est. Value of this or more count as valuables; 0 = everything counts);
the trash can note goes on the front by default (Front; also Off, Lid or Counter;
if another mod sticks something on the front of the trash can, choose Lid or Counter);
the trash can light (on the lid) is off by default and can be on together with the note.

Notes
- Your save files are never read or written. The night report line is only added while the report is being shown
  and is removed right after, so it never goes into your save. The mod keeps a small record in ModData\dbfoxtw_exchange-preview\slot_<N>.json
  in the save folder (to show that line again when you reload, and to know which items came from the Exchange);
  it is not synced by Steam Cloud.
- No permissions are needed, so the game shows no permission prompt when you enable it.
- The UI follows the game's language: English, Simplified Chinese, Russian, German, Japanese, French, Spanish
  or Polish; other languages get the English UI. For a Traditional Chinese UI, install the
  Traditional Chinese Translation mod (https://www.nexusmods.com/probablystolen/mods/280) and choose
  Simplified Chinese in the game.
- Compatibility: the Stackable Keycards mod (stacked keycards are counted card by card) and the Nightly Exchange
  Trades mod (follows its trades per night and order). Details, limits and the game's own behavior:
  https://steamcommunity.com/workshop/filedetails/discussion/3829028450/573807881774832420/
- Known limitations: if a later game update changes the exchange list, new trades show "?"
  until the mod is updated. Random rewards are named by category only (random food, random module…);
  the actual item is decided by the game that night.

License
- This mod: MIT (LICENSE.txt). Source: https://github.com/dbfoxtw/probably-stolen-mods/tree/main/mods/exchange-preview
- The game's text, names, and assets belong to Questing Goose Studio.
