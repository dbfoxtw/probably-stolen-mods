Probably Stolen 提示框延遲 mod（Tooltip Delay） v{version}
==========================================================

滑鼠在同一個物品或物件上停一下（預設 0.5 秒）才顯示提示框，滑過裝滿東西的箱子時提示框不再閃個不停。
另有兩個選用的按鍵：隱藏物品與物件的提示框、暫時關掉延遲。
對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV16）

程式由 AI（Claude）撰寫，功能設計與實機測試由作者進行。如果有任何 bug 歡迎回報
（https://www.nexusmods.com/probablystolen/mods/1677?tab=bugs
 或 https://github.com/dbfoxtw/probably-stolen-mods/issues）。

【安裝】
不需要任何權限（啟用時不會跳出權限確認）。
也可以從 Steam 工作坊訂閱（https://steamcommunity.com/sharedfiles/filedetails/?id=3849176286），訂閱後照第 2 步啟用。
找遊戲資料夾：Steam 遊戲庫 → 在遊戲上按右鍵 → 管理 → 瀏覽本機檔案（裡面有 Probably Stolen.exe）。

1. 關閉遊戲，把這個壓縮檔裡的 dbfoxtw.tooltip-delay 資料夾，解壓縮到遊戲資料夾的 Mods 資料夾裡
   （解壓後是 Mods\dbfoxtw.tooltip-delay\manifest.xml）。
2. 開遊戲，在主選單的「Mods」（模組）畫面啟用「Tooltip Delay」，再重開遊戲。
3. 讀檔進到店鋪畫面，把滑鼠移到物品上，提示框大約半秒後才出現。
更新 mod 時：關閉遊戲，刪掉舊的 Mods\dbfoxtw.tooltip-delay 資料夾，再重做第 1 步
（遊戲只載入 manifest.xml 列出的檔，舊版留下的檔可能讓遊戲不能啟用 mod）。設定會保留。
手動裝在 Mods 裡的和工作坊訂閱的同時都有時，遊戲用手動裝的那份；改用工作坊版時，先刪掉手動裝的資料夾。

【移除】
關閉遊戲，刪除遊戲資料夾裡的 Mods\dbfoxtw.tooltip-delay 資料夾（或在 Mods 畫面停用）。
要清乾淨的話，再刪掉存檔資料夾（%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen）裡的
ModConfigs\dbfoxtw.tooltip-delay.json。

【功能】
- 提示框延遲：物品、機器、格子、視窗裡的按鈕，以及店裡的物件（例如睡袋、門、電腦、日曆），
  滑鼠在同一個東西上停一下才顯示提示框。
- 連續顯示：已經有提示框時，提示框消失後 0.25 秒內直接移到另一個東西，改等「連續顯示的延遲」
  （預設和第一段一樣是 0.5 秒；設成 0 就是立刻換）。超過 0.25 秒才移到下一個，照樣等第一段。
- 兩個選用的按鍵（預設不使用，在設定裡填）：
  隱藏／顯示提示框：按一下隱藏物品與物件的提示框，再按一下顯示。
  開關提示框延遲：按一下改成立刻顯示提示框，再按一下恢復延遲。
  按下時畫面上方中央會顯示一行字，約 1.5 秒後淡出。切過的狀態不記，重開遊戲後回到顯示、延遲開著。
  打字時（包括 F8 主控台、設定視窗的文字欄）、在選項裡設定按鍵時、儲物協調器正在挑選或錄快捷鍵時，按了不動作。
- 不會延遲、照樣立刻出現的：平板、ⓘ 說明、模組清單這類滑鼠移進去時才顯示一次的提示；
  用圖釘、料斗、儲物協調器挑選時的操作說明；拖曳、再點一次啟動、拿著物品要用在別的東西上時的提示。

【設定】
主選單的「Mods」（模組）畫面選這個 mod、按齒輪打開設定，改完按「套用」就生效，不用重開遊戲。
存在存檔資料夾的 ModConfigs\dbfoxtw.tooltip-delay.json。
- 延遲（秒）：預設 0.5。0＝立刻顯示，和原版一樣。
- 連續顯示的延遲（秒）：預設 0.5。和上面一樣＝每次都等一樣久；0＝立刻換。
  兩個秒數的範圍是 0～2，超出的照 0、2 算。
- 隱藏／顯示提示框的按鍵、開關提示框延遲的按鍵：預設空白（不使用）。
  寫法：修飾鍵（Ctrl、Shift、Alt）加主要的鍵，用「+」連起來，例如 Ctrl+H、F6、Ctrl+Shift+F1。
  單一個數字是上排的數字，Num3 是小鍵盤。修飾鍵要完全一樣才動作（設 Ctrl+H 時單按 H 不會動作）。
  寫錯的、滑鼠鍵、和遊戲按鍵綁定撞到的鍵不會生效（Player.log 會寫警告）；遊戲判斷自己的鍵不看 Ctrl、Shift，
  所以 Ctrl+R 也算撞到 R。兩個設成同一個鍵時，「隱藏／顯示提示框的按鍵」有效。
  別的 mod 和儲物協調器的快捷鍵查不到：一個鍵同時做了別的事時請換一個，組合鍵比較不容易撞到。

【說明】
- 不讀寫遊戲的存檔檔案，也不另外存資料：設定在上面的 ModConfigs 裡，按鍵切過的狀態只在記憶體。
- 設定視窗與提示訊息的文字跟著遊戲語言：英文、簡中、俄、德、日、法、西班牙、波蘭文，
  其他語言是英文；裝了繁體中文化 mod 會用繁中。
- 已知限制：底下的東西換了就重新等（滑鼠不動、捲動容器時，物品被疊合或被機器的產出換掉）；
  拖曳放下、用完物品之後，滑鼠下的東西要重新等延遲。
- 相容性：在提示框裡加字的 mod 照常能用，加的字跟著提示框一起出現。
  會改變提示框顯示方式（出現的時機、位置）的 mod 沒有測試過。

【感謝】
感謝 Nexus 的 Ivarov 提供點子。

【授權】
- 本 mod：MIT 授權（LICENSE.txt）。原始碼：https://github.com/dbfoxtw/probably-stolen-mods/tree/main/mods/tooltip-delay
- Harmony（MIT）由遊戲提供，不隨本 mod 散布。
- 遊戲的文字、名稱與素材，權利屬於 Questing Goose Studio。


Probably Stolen Tooltip Delay mod v{version}
--------------------------------------------

Tooltips wait until the mouse stays on the same item or object for a moment (0.5 seconds by default),
so they stop flashing on and off as you move across full containers.
Two optional keys hide item and object tooltips or turn the delay off for a while.
Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV16 beta)

The code was written by AI (Claude); the feature design and in-game testing were done by the author.
Bug reports are welcome
(https://www.nexusmods.com/probablystolen/mods/1677?tab=bugs
 or https://github.com/dbfoxtw/probably-stolen-mods/issues).

Install
This mod needs no capabilities (no permission prompt when you activate it).
Also available on the Steam Workshop (https://steamcommunity.com/sharedfiles/filedetails/?id=3849176286);
after subscribing, activate it as in step 2.
Find the game folder: Steam library → right-click the game → Manage → Browse local files
(it contains Probably Stolen.exe).

1. Close the game and extract the dbfoxtw.tooltip-delay folder from this archive into the Mods folder
   in the game folder (you should get Mods\dbfoxtw.tooltip-delay\manifest.xml).
2. Start the game, activate "Tooltip Delay" on the Mods screen of the main menu, and restart the game.
3. Load your save and move the mouse onto an item; its tooltip appears after about half a second.
To update the mod: close the game, delete the old Mods\dbfoxtw.tooltip-delay folder, and repeat step 1
(the game only loads the files listed in manifest.xml; files left from an old version can stop the game
from activating the mod). Your settings are kept.
If both a manual copy in Mods and a Workshop subscription are present, the game uses the manual copy;
delete the manual folder when switching to the Workshop version.

Uninstall
Close the game and delete Mods\dbfoxtw.tooltip-delay in the game folder (or deactivate it on the Mods screen).
To clean up completely, also delete ModConfigs\dbfoxtw.tooltip-delay.json in the save folder
(%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen).

Features
- Tooltip delay: items, machines, slots and window buttons, and objects in your shop such as the Sleeping Bag,
  the door, the computer or the calendar, show their tooltip only after the mouse rests on the same thing for a moment.
- Next tooltip delay: once a tooltip is showing, moving straight onto another item or object within 0.25 seconds
  of it disappearing uses "Next tooltip delay" instead (0.5 seconds by default, the same as the first delay;
  0 switches right away). Moving on later than that uses the first delay again.
- Two optional keys (not set by default; fill them in the settings):
  Hide/show tooltips: press to hide item and object tooltips; press again to show them.
  Tooltip delay on/off: press to show tooltips right away; press again to bring the delay back.
  A line of text at the top center of the screen shows what the key did and fades out after about 1.5 seconds.
  Nothing is remembered: after restarting the game, tooltips show and the delay is on.
  The keys do nothing while you're typing (including the F8 console and the text fields in the settings),
  while you're setting a key in Options, or while the Storage Coordinator is picking items or recording a hotkey.
- Not delayed, still shown right away: tooltips that show once when the mouse enters, like the tablet,
  the ⓘ icons and the mod list; instructions while pinning, setting up a hopper or picking for the
  Storage Coordinator; hints while dragging, clicking again to activate, or using an item on something else.

Settings
Select this mod on the Mods screen of the main menu and click its gear; changes take effect when you click Apply,
no restart needed. Stored in ModConfigs\dbfoxtw.tooltip-delay.json in the save folder.
- Delay (seconds): 0.5 by default. 0 shows tooltips right away, like the base game.
- Next tooltip delay (seconds): 0.5 by default. The same as above waits the same every time; 0 switches right away.
  Both range from 0 to 2; values outside are treated as 0 or 2.
- Hide/show tooltips key, Tooltip delay on/off key: empty by default (not used).
  Write modifiers (Ctrl, Shift, Alt) plus the main key joined with "+", such as Ctrl+H, F6 or Ctrl+Shift+F1.
  A single digit is the top-row digit; Num3 is the numpad. The modifiers must match exactly
  (with Ctrl+H, pressing H alone does nothing).
  A key written wrong, a mouse button, or a key that clashes with the game's Key Bindings won't work
  (Player.log gets a warning); the game checks its own keys without looking at Ctrl or Shift,
  so Ctrl+R clashes with R. If both are set to the same key, Hide/show tooltips key works.
  Keys used by other mods or by Storage Coordinator presets can't be checked: if a key also does something else,
  pick another one; key combinations clash less often.

Notes
- Your save files are never read or written, and the mod stores nothing else: the settings are in ModConfigs above,
  and what the keys switched lives only in memory.
- The settings and messages follow the game language: English, Simplified Chinese, Russian, German, Japanese,
  French, Spanish or Polish, English otherwise.
- Known limitations: when the thing under the mouse changes, the wait starts over (scrolling a container with
  the mouse still, or an item being stacked or replaced by a machine's output); after dropping a dragged item
  or using an item, the thing under the mouse waits for the delay again.
- Compatibility: mods that add text to tooltips work as usual; their text shows up when the tooltip does.
  Mods that change how tooltips are shown (when or where they appear) haven't been tested.

Thanks
Thanks to Ivarov on Nexus for the idea.

License
- This mod: MIT (LICENSE.txt). Source: https://github.com/dbfoxtw/probably-stolen-mods/tree/main/mods/tooltip-delay
- Harmony (MIT) comes with the game and is not distributed with this mod.
- The game's text, names, and assets belong to Questing Goose Studio.
