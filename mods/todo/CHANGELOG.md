# 版本紀錄（Changelog）

## v2.2.3（2026-12-16）

對應遊戲版本：正式版 1.0（VERSION 101-REV5，也支援 beta 分支的 101-REV6）

- beta 分支 101-REV6 白天會自動存檔，跟著調整：
  - 存檔點選「跟著遊戲存檔」時，在懸浮單打字的期間，遊戲的自動儲存會等你打完；以前自動存檔的那一刻會結束正在打字的輸入框。
  - 白天的自動存檔不算睡覺結束今日，遊戲的 log 也不會每次自動存檔都多一行。
  - 遊戲這次存檔沒寫成時（例如存檔檔案被別的程式占著），「跟著遊戲存檔」這次也不寫待辦，等下一次存檔。
- 存檔點「跟著遊戲存檔」的說明不再列出遊戲什麼時候存檔。
- 封存或搬回待辦檔後刪不掉舊檔時，log 的警告照實寫有沒有留下暫存檔。
- 對應遊戲版本加上 beta 分支的 101-REV6。

**English**

Supported game version: full release 1.0 (VERSION 101-REV5; the 101-REV6 beta branch is also supported)

- Changes for the daytime autosave of the 101-REV6 beta branch:
  - With Save set to "With the game", the game's autosave now waits while you're typing in the list. Before, the autosave ended the text field you were typing in.
  - Daytime autosaves are no longer treated as the end of the day, and no longer add a line to the game's log each time.
  - When the game fails to write a save (for example, the save file is held by another program), "With the game" doesn't save the list that time either and waits for the next save.
- The "With the game" description no longer lists when the game saves.
- After archiving or restoring a to-do file, if the old file can't be deleted, the log warning now says correctly whether a temp file was left.
- Supported game version now includes the 101-REV6 beta branch.

## v2.2.2（2026-12-12）

對應遊戲版本：正式版 1.0（VERSION 101-REV5）

- 在讀檔畫面複製存檔後，兩個存檔的分區各自記摺疊：以前在其中一個摺起或刪掉分區，另一個也跟著變（2.2.2 以前複製的存檔照舊共用）。
- 「換行」設成 Shift+Enter 時，選取一段字再按 Enter 也會完成編輯，選取的字保留；以前會把選取的字換成換行、繼續編輯。分區名稱也一樣。
- 待辦檔（或上次沒寫完的暫存檔）讀不了、同一格換了另一場遊戲而舊的待辦封存失敗，或封存的待辦搬不回來時，這次先不顯示待辦、檔案不動，下次進店或讀檔再試；以前會給一張空的清單，一編輯就把原檔蓋掉（或從此看不到封存的待辦）。
- 寫檔連續失敗時，不再蓋掉唯一完整的暫存檔。
- 讀檔中途出錯、認不出是哪一場時，不再顯示上一場的待辦。
- 手改 settings.json 把鍵設成 Escape（遊戲保留的鍵）時當成沒設，懸浮單藏著的話會恢復顯示。
- 遊戲 log 裡出錯訊息的路徑，把存檔資料夾、使用者資料夾換成代稱，貼到公開的地方不會露出 Windows 的使用者名稱。
- 對應遊戲版本改成 VERSION 101-REV5。

**English**

Supported game version: full release 1.0 (VERSION 101-REV5)

- After duplicating a save on the load screen, each save keeps its own collapsed sections. Before, collapsing or deleting a section in one also changed the other (saves duplicated before 2.2.2 still share them).
- With "New line" set to Shift+Enter, pressing Enter with text selected now finishes editing and keeps the selected text, instead of replacing it with a line break. Section names too.
- If a list file (or its unfinished temporary file) can't be read, a slot now holds a different game and the old list can't be archived, or an archived list can't be moved back, the list isn't shown this time and the files are left untouched; it tries again the next time you enter the store or load. Before, an empty list was shown, and the first edit overwrote the file (or the archived list was never shown again).
- Two failed writes in a row no longer overwrite the only complete temporary file.
- If loading fails partway and the game can't be identified, the previous game's list is no longer shown.
- If settings.json is edited by hand to set the key to Escape (reserved by the game), it is treated as unset, and a hidden list is shown again.
- Error messages in the game's log replace the save folder and your user folder in file paths with placeholders, so your Windows user name isn't shown when you paste the log publicly.
- Supported game version is now VERSION 101-REV5.

## v2.2.1（2026-12-05）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV16）

- 換日多一個判斷的時機：除了睡覺結束今日後遊戲的存檔，睡醒時也會對照天數；讀檔也多一個遊戲官方的時機當備援。裝了會跳過或改動這些步驟的 mod 時，每日待辦比較不會漏掉取消勾選。
- 遊戲的 log（存檔資料夾的 `Player.log`，開頭是 `[Simple To-Do]:`）多寫換日的經過，方便回報問題：
  - 每晚睡覺、睡醒各一行（第幾天、每日待辦勾著幾項、夜裡有沒有跑完、遊戲有沒有存檔）；每次換日或讀檔後對照天數各一行。
  - 勾選、取消勾選每日待辦各一行。
  - 第一次進店時，列出載入的 mod，以及哪些 mod 也攔了換日用到的遊戲方法。
  - 看起來不對時寫警告：睡醒了但天數沒變（夜裡中途出錯）、讀檔的兩個通知只到一個、天數是 0 或負的、別的 mod 在店裡直接重新載入店鋪讓懸浮單停住。
- 對應遊戲版本改成 VERSION 100-REV13，也支援 beta 分支的 100-REV16。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV16 beta)

- One more check for a new day: besides the game's save after you sleep, the list now also compares days when you wake up, and loading a save has an extra hook from the game's official mod API as a backup. With mods that skip or change these steps, daily to-dos are less likely to stay checked.
- The game's log (`Player.log` in the save folder; lines start with `[Simple To-Do]:`, in Chinese) now records each new day, to help with bug reports:
  - One line when you sleep and one when you wake up (the day, how many daily to-dos are checked, whether the night finished, whether the game saved); one line each time the days are compared after a new day or a load.
  - One line when you check or uncheck a daily to-do.
  - The first time you enter the store: the loaded mods, and which mods also patch the game methods used for the day change.
  - Warnings when something looks wrong: you woke up but the day didn't change (an error during the night), only one of the two load notices arrived, the day is 0 or negative, or another mod reloaded the store directly and the list stopped.
- Supported game version is now VERSION 100-REV13 (also the 100-REV16 beta).

## v2.2.0（2026-11-18）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV15）

- 按鍵可以改成整張藏起來：在「選項 → 按鍵綁定」的「簡易待辦按鍵的作用」選「隱藏／顯示」，再按一次就出現；預設照舊是摺疊／展開。
- 按鍵綁定那一列改名為「切換簡易待辦顯示」。
- 修正：拖標題列拖到一半時懸浮單被藏起來（例如按 Esc 打開選單），新位置沒有存起來。
- 對應遊戲版本改成 VERSION 100-REV13，也支援 beta 分支的 100-REV15。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV15 beta)

- The key can now hide the whole list: in Options → Key Binds, set "Simple To-Do key action" to "Hide / show", and press the key again to bring the list back. Collapse / expand is still the default.
- The key bind row is renamed "Toggle Simple To-Do".
- Fixed: when the list was hidden while you were dragging its title bar (for example by pressing Esc), its new position was not saved.
- Supported game version is now VERSION 100-REV13 (also the 100-REV15 beta).

## v2.1.0（2026-11-14）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV14）

- 懸浮單（按鈕、提示與設定頁）和按鍵綁定名稱的文字多了俄文、德文、日文、法文、西班牙文、波蘭文，跟著遊戲的語言切換。
- 對應遊戲版本改成 VERSION 100-REV13，也支援 beta 分支的 100-REV14。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV14 beta)

- The list (its buttons, hints and settings page) and the key bind name are now also in Russian, German, Japanese, French, Spanish and Polish, following the game's language.
- Supported game version is now VERSION 100-REV13 (also the 100-REV14 beta).

## v2.0.0（2026-11-10）

對應遊戲版本：正式版 1.0（VERSION 100-REV13）

- 對應正式版 1.0：改成遊戲官方的 mod 格式，不需要 MelonLoader；Steam 工作坊也有。
- 改名為簡易待辦（Simple To-Do）。
- 摺疊的鍵移到遊戲的「選項 → 按鍵綁定」。
- 平板、資訊、箱子、選單樣式照正式版的畫面重新配色。
- 在「載入遊戲」畫面複製存檔時，待辦也複製一份。
- 每日待辦記住勾在哪一天：讀前幾天的存檔看看再讀回來，今天的勾選還在。
- 拿掉輸入法組字的游標與底線（需要額外權限）；組字時游標停在組字的最後，和遊戲自己的輸入框一樣。
- 滑鼠在懸浮單上時，丟棄物品的鍵（預設 Delete）不會再丟掉被懸浮單蓋住的物品。
- Demo 版（1.0.1）不能用在正式版。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13)

- For the full game (1.0): now uses the game's official mod format, no MelonLoader needed; also on the Steam Workshop.
- Renamed to Simple To-Do.
- The collapse key moved to the game's Options → Key Binds.
- The Tablet, Info, Crate and Menu styles were recolored to match the full game's screens.
- Duplicating a save on the Load Game screen copies its list.
- Daily to-dos remember the day they were checked: loading an earlier day's save and coming back keeps today's checks.
- The input method cursor and underline were removed (they would need extra permissions); while composing, the cursor stays at the end, as in the game's own text fields.
- With the mouse over the list, the key that throws items in the trash (Delete by default) no longer throws away the item hidden behind the list.
- The Demo version (1.0.1) does not work on the full game.

## v1.0.1（2026-10-19）

對應遊戲版本：DEMO Version 050REV5-L

- 實機確認可以在 Demo 050REV5-L 使用（程式沒有改變）。
- 原始碼搬到合併的 repo [dbfoxtw/probably-stolen-mods](https://github.com/dbfoxtw/probably-stolen-mods)（`mods/todo`）。
- 壓縮檔名加上 Demo（`ProbablyStolen-ToDoList-Demo-1.0.1.zip`）。

**English**

Supported game version: DEMO Version 050REV5-L

- Tested in game on Demo 050REV5-L (no code changes).
- The source code moved to the combined repository [dbfoxtw/probably-stolen-mods](https://github.com/dbfoxtw/probably-stolen-mods) (`mods/todo`).
- The zip file name now includes Demo (`ProbablyStolen-ToDoList-Demo-1.0.1.zip`).

## v1.0.0（2026-10-07）

對應遊戲版本：DEMO Version 049-REV5-L

首次發布。

- 店鋪畫面的懸浮單：可以移動、縮放、整張摺疊、鎖定位置。
- 待辦、每日待辦（遊戲過一天自動取消勾選）、筆記；分區與進度；編輯模式拖動排列。
- 六種樣式，以及字型大小、不透明度、摺疊快捷鍵等設定。
- 每個存檔各有一份待辦；完全不讀寫遊戲的存檔。
- 介面有英文、簡中；繁中要另外裝繁體中文化 mod。

**English**

Supported game version: DEMO Version 049-REV5-L

Initial release.

- A floating panel on the shop screen: move, resize, collapse, or lock it in place.
- To-dos, daily to-dos (unchecked automatically each new in-game day), and notes; sections with progress; drag to reorder in edit mode.
- Six styles, plus text size, opacity, a collapse hotkey and more in settings.
- A separate list for each save; game saves are never read or written.
- English and Simplified Chinese UI; Traditional Chinese with the Traditional Chinese Translation mod.
