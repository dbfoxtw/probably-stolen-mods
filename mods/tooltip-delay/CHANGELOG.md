# 版本紀錄（Changelog）

## v1.0.3（2026-12-20）

對應遊戲版本：正式版 1.0（VERSION 101-REV5）

- 主選單的模組畫面選到這個 mod 時，會顯示它的預覽圖（之前沒有圖）。

**English**

Supported game version: full release 1.0 (VERSION 101-REV5)

- The Mods screen of the main menu now shows a preview image when this mod is selected (it used to show none).

## v1.0.2（2026-12-13）

對應遊戲版本：正式版 1.0（VERSION 101-REV5）

- 提示框延遲現在比其他 mod 先處理提示框，避免效能相關的 mod 跳過提示框更新時，造成提示框出不來。
- 原始碼：從原始碼裝的開發版（`install.bat`）開著除錯模式時，log 會寫出提示框的兩個攔截點上各個 mod 的 prefix 先後，方便查和別的 mod 的衝突。

**English**

Supported game version: full release 1.0 (VERSION 101-REV5)

- Tooltip Delay now handles tooltips before other mods, so performance mods that skip tooltip updates no longer keep tooltips from showing.
- Source code: with the development build installed from source (`install.bat`), debug mode writes the order of every mod's prefixes on the two tooltip patch points to the log, to help track down conflicts with other mods.

## v1.0.1（2026-12-02）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV16）

- 拖著物品時按「隱藏／顯示提示框的按鍵」，拖曳中的提示不會再跟著消失（之前要動一下滑鼠才會回來）。
- 儲物協調器在錄按鍵時，按下的那個鍵不會再同時觸發這個 mod 的按鍵。
- 原始碼：照 README 在公開的原始碼裡跑離線測試，現在找得到語系檔。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV16 beta)

- Pressing the hide/show tooltips key while dragging an item no longer hides the hint shown while dragging (it used to come back only after you moved the mouse).
- A key you press while the Storage Coordinator is recording a key no longer also triggers this mod's keys.
- Source code: the offline tests now find the translation files when run from the public source, as the README describes.

## v1.0.0（2026-12-02）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV16）

第一版。

- 滑鼠在同一個物品或物件上停一下（預設 0.5 秒）才顯示提示框：物品、機器、格子、視窗裡的按鈕，以及店裡的物件（例如睡袋、門）都算。
- 連續顯示：已經有提示框時，直接移到另一個東西改等「連續顯示的延遲」（預設 0.5 秒，設成 0 就是立刻換）。
- 兩個選用的按鍵（預設不使用，在設定裡填）：隱藏／顯示提示框、開關提示框延遲；按下時畫面上方會顯示一行字。
- 設定在主選單「模組」畫面的齒輪，改完按「套用」就生效。
- 文字跟著遊戲語言：英文、簡中、繁中（搭配繁中 mod）、俄文、德文、日文、法文、西班牙文、波蘭文。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV16 beta)

First release.

- Tooltips wait until the mouse stays on the same item or object for a moment (0.5 seconds by default): items, machines, slots and window buttons, and objects in your shop such as the Sleeping Bag or the door.
- Next tooltip delay: once a tooltip is showing, moving straight onto another item or object uses "Next tooltip delay" instead (0.5 seconds by default; 0 switches right away).
- Two optional keys (not set by default; fill them in the settings): hide/show tooltips and turn the tooltip delay on/off; a line of text at the top of the screen shows what the key did.
- Settings are behind the gear on the Mods screen of the main menu and take effect when you click Apply.
- The mod's text follows the game language: English, Simplified Chinese, Traditional Chinese (with the Traditional Chinese mod), Russian, German, Japanese, French, Spanish and Polish.
