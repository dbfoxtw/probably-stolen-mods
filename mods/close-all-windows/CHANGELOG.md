# 版本紀錄（Changelog）

## v2.3.2（2026-12-20）

對應遊戲版本：正式版 1.0（VERSION 101-REV5）

- 包裡多了一張預覽圖（`preview.png`）：在主選單的模組畫面選到這個 mod 時會顯示。以前那裡沒有圖：從 Nexus、GitHub 下載的包裡沒有這張；從 Steam 工作坊訂閱的，工作坊的預覽圖是動圖，遊戲顯示不出來。

**English**

Supported game version: full release 1.0 (VERSION 101-REV5)

- The mod now includes a preview image (`preview.png`), shown on the main menu's Mods screen when you select this mod. Before, there was no image there: the downloads from Nexus and GitHub didn't include one, and the Steam Workshop preview is an animated GIF, which the game can't show.

## v2.3.1（2026-12-13）

對應遊戲版本：正式版 1.0（VERSION 101-REV5）

- 「關閉其他所有能用Esc關閉的」開著時，在太空站快速交通系統的畫面按一鍵關閉，會和按 Esc 一樣關掉它、回到店裡，遊戲開回來的視窗再照設定關（鎖住的照樣留著）；以前按了沒反應。移動中按了不動作。設定的說明也加上了太空站快速交通系統。
- 鎖的紀錄檔暫時讀不到時（例如被防毒或同步軟體占著），鎖頭先不動作、每 5 秒再讀一次，讀得到就恢復；以前會當成沒有鎖，之後一點鎖頭就把原本的鎖蓋掉。
- 手改 settings.json 把鍵設成遊戲保留的鍵（Esc、滑鼠左鍵），或寫了不是單一按鍵名稱的值（例如「A,B」、數字）時不採用，改用預設的 Backspace；以前「A,B」會被合成另一個鍵。
- 遊戲 log 裡讀寫失敗的訊息，路徑中的存檔資料夾、使用者資料夾換成代稱，貼到公開的地方不會露出 Windows 的使用者名稱。
- 賣掉、丟掉打開過的容器後，不再留著它的視窗的紀錄。
- 對應遊戲版本改成 VERSION 101-REV5。

**English**

Supported game version: full release 1.0 (VERSION 101-REV5)

- With "Close everything else Esc can close" on, pressing the key on the Station Rapid Transit System screen now closes it the same way Esc does: you return to the shop, and the windows the game reopens are then closed as set (locked ones stay). Before, the key did nothing there. It still does nothing while you're traveling. The setting's description now lists the Station Rapid Transit System too.
- If the lock file can't be read for a moment (e.g. it's held by antivirus or sync software), the padlocks don't work and the file is read again every 5 seconds until it can be read. Before, the mod treated it as no locks, and the next padlock click overwrote your saved locks.
- If settings.json is edited by hand to set the key to one the game reserves (Esc, left mouse button), or to something that isn't a single key name (e.g. "A,B" or a number), it isn't used; the default Backspace is used instead. Before, "A,B" turned into a different key.
- Error messages in the game's log replace the save folder and your user folder in file paths with placeholders, so your Windows user name isn't shown when you paste the log publicly.
- The mod no longer keeps track of the windows of containers you sold or threw away.
- Supported game version is now VERSION 101-REV5.

## v2.3.0（2026-11-14）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV14）

- 設定和按鍵綁定名稱的文字多了俄文、德文、日文、法文、西班牙文、波蘭文，跟著遊戲的語言切換。
- 對應遊戲版本改成 VERSION 100-REV13，也支援 beta 分支的 100-REV14。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV14 beta)

- The settings and the key bind name are now also in Russian, German, Japanese, French, Spanish and Polish, following the game's language.
- Supported game version is now VERSION 100-REV13 (also the 100-REV14 beta).

## v2.2.0（2026-11-07）

對應遊戲版本：正式版 1.0（VERSION 100-REV12）

- 選好一組物品、放開滑鼠以後也能一鍵關閉（以前選了一組物品就不動作）。拉框、拖著物品或一組物品時照舊不動作。
- 對應遊戲版本改成 VERSION 100-REV12。

**English**

Supported game version: full release 1.0 (VERSION 100-REV12)

- The key now also works with a group of items selected (after you release the mouse); before, it did nothing with items selected. It still does nothing while you draw the selection box or drag an item or a group of items.
- Supported game version is now VERSION 100-REV12.

## v2.1.1（2026-11-05）

對應遊戲版本：正式版 1.0（VERSION 100-REV6，也支援 beta 分支的 100-REV10）

- 修正遊戲 VERSION 100-REV10（beta 分支）上一鍵關閉關不掉文件與其他紙張面板（遊戲改了營業結束畫面的關閉方法，2.1.0 找不到它）。REV6 不受影響。
- 「關閉其他」開著時，在營業結束畫面按一鍵關閉（VERSION 100-REV10 起，遊戲睡覺時把開著的紙張面板收起來，關掉營業結束畫面時再開回來）：遊戲開回來的照設定關掉，「關閉文件」開著時看起來什麼都不會跳回來，關著時文件留著。

**English**

Supported game version: full release 1.0 (VERSION 100-REV6; the 100-REV10 beta branch is also supported)

- Fixed: on game VERSION 100-REV10 (beta branch) the key couldn't close documents and other paper panels (the game changed how the end-of-day screen closes, and 2.1.0 couldn't find it). REV6 was not affected.
- With "Close everything else Esc can close" on, the key on the end-of-day screen (from VERSION 100-REV10 the game puts open paper panels away when you go to bed and brings them back when that screen closes) closes what comes back as set: with "Close documents" on nothing pops back; with it off, documents stay.

## v2.1.0（2026-11-05）

對應遊戲版本：正式版 1.0（VERSION 100-REV6，也支援 beta 分支的 100-REV9）

- 新設定「顯示鎖頭」（預設開）：關掉時鎖頭不顯示、所有視窗都當作沒鎖（一鍵關閉、ESC、25 個上限照常關），只剩一鍵關閉。鎖過哪些會記著，再打開時鎖頭和鎖都回來。
- 說明加回和[視窗群組](https://www.nexusmods.com/probablystolen/mods/804)一起用的情形：叫出群組時鎖住的不關；視窗群組 2.1.0 的「再按一次」關掉整組時，預設鎖住的也一起關（視窗群組的設定可以改）；「顯示鎖頭」關掉時，視窗群組 2.1.0 也當作都沒鎖。
- 按鍵可以設成滑鼠鍵（左鍵以外，例如側鍵）：遊戲 VERSION 100-REV9 起「選項 → 按鍵綁定」能設滑鼠鍵，設了以後重開遊戲也會記住。

**English**

Supported game version: full release 1.0 (VERSION 100-REV6; the 100-REV9 beta branch is also supported)

- New setting "Show locks" (on by default): when off, the padlocks are hidden and every window counts as unlocked (the key, Esc and the 25-window limit close them as usual), leaving just the close-all key. Which windows you locked is remembered, and the padlocks and locks come back when you turn it on again.
- The description mentions [Window Groups](https://www.nexusmods.com/probablystolen/mods/804) again: locked windows aren't closed when you recall a group; when Window Groups 2.1.0's "Press again" closes a whole group, locked windows close too by default (you can change that in Window Groups' settings); with "Show locks" off, Window Groups 2.1.0 also treats every window as unlocked.
- The key can be a mouse button (not the left button, e.g. a side button): from game VERSION 100-REV9, Options → Key Binds accepts mouse buttons, and the mod now remembers one after you restart the game.

## v2.0.0（2026-10-29）

對應遊戲版本：正式版 1.0（主選單左下角顯示 VERSION 100-REV1）

- 支援正式版：改成遊戲官方的 mod 格式，不需要 MelonLoader。裝在遊戲資料夾的 `Mods\dbfoxtw.close-all-windows\`，在主選單的模組畫面啟用；也可以從 [Steam 工作坊](https://steamcommunity.com/sharedfiles/filedetails/?id=3829075091)訂閱（同一個版本）。不需要任何權限，啟用時不會跳出權限確認。
- 按鍵改到遊戲的「選項 → 按鍵綁定」（「一鍵關閉所有視窗」，預設照舊 Backspace）；三個範圍的開關移到模組畫面裡這個 mod 的設定視窗（段落「Close All Windows」），改了下次按鍵就生效，不用重開遊戲。
- 鎖頭跟著正式版新的視窗標題列，排在 × 左邊；點了有遊戲按鈕的「喀」一聲。標題太長時照遊戲截成「…」。
- 最窄的容器（單格、一欄寬的）放不下鎖頭，不放，也一律當成沒鎖。
- 「其他」多了王爾德的人脈網路。
- 儲物協調器按快捷鍵關掉一整組時，鎖住的也照關（和點 × 一樣）；協調器的鍵不要設成和一鍵關閉同一個。
- Demo 版（v1.0.1）在正式版不能用；這一版起不再支援 Demo。Demo 用的 v1.0.1 留在 Nexus 的 Old files 與 GitHub 標記 `close-all-windows-v1.0.1` 的 Release。

**English**

Supported game version: full release 1.0 (the main menu shows VERSION 100-REV1)

- Full release support: now uses the game's official mod format; MelonLoader is not needed. It goes in `Mods\dbfoxtw.close-all-windows\` in the game folder and is activated on the Mods screen of the main menu; also available on the [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3829075091) (same version). No capabilities are needed, so there is no permission prompt when you activate it.
- The key moved to the game's Options → Key Binds ("Close all windows", still Backspace by default); the three scope switches moved to this mod's settings window on the Mods screen (under "Close All Windows") and take effect the next time you press the key, no restart needed.
- The padlock follows the full release's new window title bars and sits left of the ×; clicking it makes the game's button click. Long titles are shortened with "…" as the game does.
- The narrowest containers (one slot or one column wide) have no room for the padlock, so they don't get one and always count as unlocked.
- "Everything else" now includes Wild's Network.
- When the Storage Coordinator closes a whole group with its hotkey, locked windows close too (like clicking the ×); don't give a group the same key as this mod.
- The Demo version (v1.0.1) does not work on the full release; Demo support ends with this version. v1.0.1 for the Demo stays under Old files on Nexus and as the GitHub release tagged `close-all-windows-v1.0.1`.

## v1.0.1（2026-10-19）

對應遊戲版本：DEMO Version 050REV5-L

- 實機確認可以在 Demo 050REV5-L 使用（程式沒有改變）。
- 原始碼搬到合併的 repo [dbfoxtw/probably-stolen-mods](https://github.com/dbfoxtw/probably-stolen-mods)（`mods/close-all-windows`）。
- 壓縮檔名加上 Demo（`ProbablyStolen-CloseAllWindows-Demo-1.0.1.zip`）。

**English**

Supported game version: DEMO Version 050REV5-L

- Tested in game on Demo 050REV5-L (no code changes).
- The source code moved to the combined repository [dbfoxtw/probably-stolen-mods](https://github.com/dbfoxtw/probably-stolen-mods) (`mods/close-all-windows`).
- The zip file name now includes Demo (`ProbablyStolen-CloseAllWindows-Demo-1.0.1.zip`).

## v1.0.0（2026-10-13）

對應遊戲版本：DEMO Version 049-REV5-L

首次發布。

- 按一個鍵（預設 Backspace，設定檔可以改）一次關掉箱子和機器的視窗。
- 設定檔可以把範圍加大：「文件」類物品打開的紙張（報紙、便條、指南、名片…），以及其他所有 ESC 能關的（日曆、平板、電話、掃描器…）。暫停選單與選項不關。
- 箱子和機器視窗的 × 左邊加一個鎖頭：鎖住的視窗不會被一鍵關閉、ESC、遊戲的 25 個視窗上限關掉；按 × 照常關。
- 鎖跟著箱子記住，每個存檔槽各一份，存在 mod 自己的檔案，不碰遊戲存檔。
- 窄視窗的標題太長時，標題字縮小讓出鎖頭的位置。

**English**

Supported game version: DEMO Version 049-REV5-L

Initial release.

- One key (Backspace by default, configurable) closes all container and machine windows.
- Settings can widen the scope: papers opened from Document items (newspaper, notes, guides, business cards…), and everything else Esc can close (calendar, tablet, phone, scanners…). The pause menu and options are never closed.
- A padlock left of the × on container and machine windows: locked windows aren't closed by the key, by Esc, or by the game's 25-window limit; the × still closes them.
- Locks are remembered per container, separately for each save slot, in the mod's own file; your save files are never touched.
- On narrow windows, a long title is shrunk to make room for the padlock.
