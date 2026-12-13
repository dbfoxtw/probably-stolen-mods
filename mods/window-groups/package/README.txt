Probably Stolen 視窗群組 mod（Window Groups） v{version}
==========================================================

把店裡開著的箱子、機器視窗和它們的位置存成群組，之後按一個鍵就全部叫回來、排回原位；
也可以打開群組清單，點名字叫出。最多 20 組。
對應遊戲版本：正式版 1.0（VERSION 101-REV5）

程式由 Claude 撰寫、GPT 審查，功能設計與實機測試由作者進行。如果有任何 bug 歡迎回報
（https://www.nexusmods.com/probablystolen/mods/804?tab=bugs
 或 https://github.com/dbfoxtw/probably-stolen-mods/issues）。

【安裝】
不需要任何權限（啟用時不會跳出權限確認）。
- Steam 工作坊：訂閱 https://steamcommunity.com/sharedfiles/filedetails/?id=3829576864 ，
  開遊戲後在主選單的「Mods」（模組）畫面啟用「Window Groups」、照提示重開遊戲。更新由 Steam 自動處理。
- 手動安裝（這個壓縮檔）：
  找遊戲資料夾：Steam 遊戲庫 → 在遊戲上按右鍵 → 管理 → 瀏覽本機檔案（裡面有 Probably Stolen.exe）。
  1. 關閉遊戲，把這個壓縮檔裡的 dbfoxtw.window-groups 資料夾，解壓縮到遊戲資料夾的 Mods 資料夾裡
     （解壓後是 Mods\dbfoxtw.window-groups\manifest.xml）。
  2. 開遊戲，在主選單的「Mods」（模組）畫面啟用「Window Groups」，再重開遊戲。
  3. 讀檔進到店鋪畫面，開幾個箱子排好，按 Ctrl+Shift+1 存起來；把它們關掉後按 Ctrl+1 叫回來。
  更新 mod 時：關閉遊戲，刪掉舊的 Mods\dbfoxtw.window-groups 資料夾，再重做第 1 步。存的群組與設定都會保留。
Demo 版（v1.0.1 以前，MelonLoader）在正式版不能用。

【移除】
關閉遊戲，刪除遊戲資料夾裡的 Mods\dbfoxtw.window-groups 資料夾（或在 Mods 畫面停用；工作坊的就取消訂閱）。
要清乾淨的話，再刪掉存檔資料夾（%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen）裡的
ModConfigs\dbfoxtw.window-groups.json 與 ModData\dbfoxtw_window-groups 資料夾（存的群組）。

【功能】
- 儲存（預設 Ctrl+Shift+1～9）：把店裡現在開著的箱子、機器視窗存成那一組，記下位置與上下順序，
  畫面上方會出現「視窗群組 1 已儲存（5 個視窗）」。箱子、機器、背包，以及垃圾桶、檔案箱、
  卡帶播放器都算；日曆、平板、文件這類紙張面板不算。沒開任何箱子、機器視窗時按儲存＝清空那一組。
- 叫出（預設 Ctrl+1～9）：把這一組的視窗開在存的位置、照存的上下順序。設定「關掉其他視窗」開著（預設）時，
  先關掉不在這一組的箱子、機器視窗（和按 ESC 關的一樣，不動裡面的東西）；沒開時其他視窗留著。
  放在別的箱子裡的箱子直接打開。叫出成功時不跳提示。
  拖著物品（或選好的一組物品）時按另一組的鍵：第 2 組打開（開著時第 1 組關掉），直接放進去。
- 同一組再按一次（設定「再按一次」，2.1.0 起預設全開就關）：
  全開就關（Close if all open）＝這組找得到、打得開的視窗都開著就關掉這組（多開的留著），少了任何一個就照常叫出；
  沒動才關（Close if unmoved）＝都開著、而且上次叫出後都沒移動過才關，動過就先排回原位；
  重新排好（Rearrange，2.0.0 以前的做法）＝每次都排回原位。關掉時不跳提示；一鍵關窗鎖住的預設也一起關。
- 群組清單（預設 Ctrl+0，2.3.0 起）：在滑鼠旁邊打開小視窗，列出存過的群組（編號、名字、叫出的鍵、視窗數）。
  點名字＝按那組的叫出鍵，清單留著，可以接著點別組；滑鼠停在名字上會列出這組的視窗。
  每列最前面的編號鈕（2.7.0 起）列出 1～20：選有組的編號＝兩組對調，選空的＝搬過去。換的是視窗、位置、
  記的分頁和名字，設定的按鍵不動（把一組換到 1 以後，按 Ctrl+1 叫出的就是它）。
  「改名」最多 16 字（Enter 或「確定」存、Esc 取消），提示也會帶名字，例如「視窗群組 2「倉庫」已儲存（5 個視窗）」；
  「刪除」點兩次確認，和沒開視窗時按儲存一樣清空那組。按住標題列可以拖到別處。
  點清單外面不會關；被箱子蓋住時點清單露出來的地方就回到最上面。關掉：×、再按一次清單的鍵、Esc
  （Esc 照遊戲的順序：先取消選取、拖曳，再關最上面的視窗，清單在最上面才關清單；改名時只取消改名）。
  拖著物品、固定模式、儲物協調器或料斗正在挑選物品時開不了；清單開著時進入這些模式，清單留著，
  但點名字不叫出、編號鈕不開選單。
- 找不到的（賣掉、丟掉、帶出門）、暫時打不開的（例如上鎖的）這次跳過，留在群組裡，並提示幾個找不到、
  幾個打不開；全部都開不了時什麼都不動。空的群組只提示「是空的」。
- 不在店裡（交通地圖開著、出門時）、在輸入框打字、拖著面板、拉框選取物品、暫停選單或選項開著、在選項裡設定按鍵、結算畫面、
  固定模式、儲物協調器或料斗正在挑選物品時，按鍵不動作。拖著物品或一組物品時只能叫出、不能儲存；
  選好一組物品、放開滑鼠以後照常（被選的物品所在的視窗被關掉時，選取照樣留著）。
- 群組的鍵按下時，遊戲的工具箱快捷鍵（數字鍵）與操作提示（O）不會一起動作（在遊戲選項改過鍵也一樣）。
畫面上的提示是這個 mod 加的，不是遊戲本身的訊息；有問題請回報給本 mod，不要回報給遊戲開發者。

【設定】
主選單的「Mods」（模組）畫面裡這個 mod 的設定。最上面一個是 2.6.0 加的：
- 關掉其他視窗（CloseOthers，預設開）：叫出一組時先關掉不在這組的箱子、機器視窗；關掉時只開這組，其他視窗留著。
接著三個是 2.1.0 加的：
- 再按一次（RecallAgain，預設 Close if all open）：下拉選單三選一，選項是英文：
  Close if all open＝全開就關、Close if unmoved＝沒動才關、Rearrange＝重新排好（見【功能】）。
- 也關鎖住的（CloseLockedToo，預設開）：再按一次關掉這組時，一鍵關窗鎖住的也關；關掉時鎖住的留著。
  只有「再按一次」是 Close if all open 或 Close if unmoved 時有作用。
- 也記儲物分頁（RememberTabs，預設開）：儲存時也記下每個視窗選的分頁（儲物分頁等），叫出時切回去。
  只對開著這個設定時儲存的群組有作用；關掉時連已經記的分頁也不套用。
接著兩個是 2.3.0 加的：
- 群組清單（GroupList，預設 Ctrl+0）：打開群組清單的鍵，留空＝不使用。和某一組的鍵相同時清單優先。
- 清單再按一次（ListAgain，預設 Close）：清單開著時再按一次清單的鍵，Close＝關掉清單、
  Move to mouse＝不關，把清單移到滑鼠旁邊。
接著 20 組各有叫出（Group1Recall～Group20Recall）、
儲存（Group1Save～Group20Save）兩欄。群組 1～9 預設是 Ctrl+1～9／Ctrl+Shift+1～9，10～20 預設空白（不使用）。
按套用就生效，不用重開遊戲；「恢復預設設定」回到預設。
設定存在存檔資料夾的 ModConfigs\dbfoxtw.window-groups.json。
- 寫法：修飾鍵（Ctrl、Shift、Alt）加主要的鍵，用 + 連起來，例如 Ctrl+3、F5、Ctrl+Shift+3、Shift+F5。
  主要的鍵用 Unity 的 KeyCode 名稱（F1、Z、Keypad3…），單寫一個數字是鍵盤上排的數字。留空＝不使用。
  滑鼠側鍵也可以（2.7.0 起）：Mouse4、Mouse5（例如 Mouse4、Ctrl+Mouse5），左鍵、右鍵、中鍵不行。
- 修飾鍵要完全一樣才算（設了 Ctrl+3，按 Ctrl+Shift+3 不會觸發）。
- 寫錯的、重複的、和遊戲自己的鍵重疊的，會在存檔資料夾的 Player.log 留警告（開頭是 [Window Groups]:）。
- 實機測過的按鍵：預設的 Ctrl+1～9／Ctrl+Shift+1～9、群組清單的 Ctrl+0、滑鼠側鍵（Mouse4、Ctrl+Mouse4、
  Ctrl+Mouse5），和下面的 F1～F11（群組 1～11）。
  其他按鍵與群組 12～20 沒有實機測過，請自行測試。有些組合鍵可能被別的程式攔走、進不到遊戲，
  按了沒反應就換一個鍵。F12 是 Steam 的截圖鍵，不建議用。
- Demo 版在 MelonPreferences.cfg 的設定不會搬過來。
- 改用 F1～F11（F1～F11 叫出、Shift+F1～F11 儲存）：在設定視窗一欄一欄改，或關掉遊戲，
  在檔案總管的網址列貼上 %USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModConfigs ，
  用記事本打開 dbfoxtw.window-groups.json，整個檔換成下面這段，存檔後再開遊戲：
    {
        "entries": [
            {"key": "Group1Recall", "value": "F1"},
            {"key": "Group1Save", "value": "Shift+F1"},
            {"key": "Group2Recall", "value": "F2"},
            {"key": "Group2Save", "value": "Shift+F2"},
            {"key": "Group3Recall", "value": "F3"},
            {"key": "Group3Save", "value": "Shift+F3"},
            {"key": "Group4Recall", "value": "F4"},
            {"key": "Group4Save", "value": "Shift+F4"},
            {"key": "Group5Recall", "value": "F5"},
            {"key": "Group5Save", "value": "Shift+F5"},
            {"key": "Group6Recall", "value": "F6"},
            {"key": "Group6Save", "value": "Shift+F6"},
            {"key": "Group7Recall", "value": "F7"},
            {"key": "Group7Save", "value": "Shift+F7"},
            {"key": "Group8Recall", "value": "F8"},
            {"key": "Group8Save", "value": "Shift+F8"},
            {"key": "Group9Recall", "value": "F9"},
            {"key": "Group9Save", "value": "Shift+F9"},
            {"key": "Group10Recall", "value": "F10"},
            {"key": "Group10Save", "value": "Shift+F10"},
            {"key": "Group11Recall", "value": "F11"},
            {"key": "Group11Save", "value": "Shift+F11"}
        ]
    }
  群組 12～20 回到預設（空白），開遊戲時 mod 會把它們補回檔案裡；最上面六個設定（關掉其他視窗、再按一次、
  也關鎖住的、也記儲物分頁、群組清單、清單再按一次）也回到預設。遊戲開著時改這個檔沒有用
  （遊戲只在開遊戲時讀一次，之後按套用還會蓋掉）。格式寫壞了的話整份用預設值、檔案也會被蓋回預設，
  改之前可以先複製一份備份。要回到預設：在設定視窗按「恢復預設設定」。

【說明】
- 不讀寫遊戲的存檔檔案。群組（連同名字）存在存檔資料夾的 ModData\dbfoxtw_window-groups\slot_<存檔編號>.json，
  每個存檔各一套，不會跟著 Steam 雲端同步。Demo 版在 UserData\WindowGroups\ 的群組不會搬過來。
  不過遊戲本身會記住每個箱子視窗最後的位置（存在存檔裡）：群組叫出來的視窗被關掉時，
  遊戲照原本的方式記下那時的位置，之後一般雙擊打開也會開在那裡。
- 提示、群組清單與設定視窗的文字跟著遊戲語言：英文、簡中（有裝繁中 mod 時是繁中）、俄、德、日、法、
  西班牙、波蘭文，其他語言是英文。
- 已知限制：只記位置，不記視窗大小；視窗裡的分頁只有設定「也記儲物分頁」開著時存的才記
  （沒記的開在那個箱子上次關掉時的分頁；這個設定 2.5.0 起新裝的預設開，以前就裝了的照原本的設定）；
  「沒動才關」比的位置只記在記憶體裡，重開遊戲、讀檔後第一次按會先照常叫出；
  遊戲最多同時開 25 個可移動的視窗，超過時遊戲會關掉最舊的（叫出一組後超過的話，mod 先關掉不在這組、
  最早打開的視窗，一鍵關窗鎖住的不關；「關掉其他視窗」開著時，加上一鍵關窗鎖住的視窗還是超過的話，
  遊戲會關掉這組裡最早打開的那個）；
  拖著物品的途中把物品原本所在的視窗關掉再打開，拖著的物品圖案會消失、只剩選取的框，照樣放得下
  （遊戲的儲物協調器也是這樣）；
  群組清單：Esc 看的是誰最後被打開或點到（和遊戲一樣），不是畫面上誰在上面；固定模式中按 Esc 退出時，
  清單在最上面的話會一起關（用 P 或右鍵退出就留著）；超過 12 組時清單改成捲動（沒有實機測過）。
- 相容性：
  繁中 mod（https://www.nexusmods.com/probablystolen/mods/280）：有裝時提示與設定視窗用繁中。
  一鍵關窗（https://www.nexusmods.com/probablystolen/mods/720，2.0.0 以上）：鎖住的視窗叫出群組時不會被關；
  再按一次關掉這組時，預設鎖住的也一起關（設定「也關鎖住的」）。一鍵關窗 2.1.0 的「顯示鎖頭」關掉時都當作沒鎖。
  一鍵關窗的「關閉其他所有能用Esc關閉的」打開時，按它的鍵也會關掉群組清單。
  儲物協調器（遊戲的物品）：它的快捷鍵不看 Ctrl、Shift。協調器的某一組設成 1 的話，按 Ctrl+1 叫出群組 1 時，
  協調器那一組也會跟著開（全部開著時跟著關）。兩邊請用不同的數字，或把群組改成 F 鍵。
  其他 mod 用了同一個鍵時兩邊都會動作，請換一個鍵；其他會移動或縮放視窗的 mod 沒有測試過。

【授權】
- 本 mod：MIT 授權（LICENSE.txt）。原始碼：https://github.com/dbfoxtw/probably-stolen-mods/tree/main/mods/window-groups
- Harmony（MIT）由遊戲提供，不隨本 mod 散布。
- 遊戲的文字、名稱與素材，權利屬於 Questing Goose Studio。


Probably Stolen Window Groups mod v{version}
--------------------------------------------

Save the container and machine windows you have open, and where they are, as a group; press one key
to bring them all back in place, or open the group list and click a name. Up to 20 groups.
Supported game version: full release 1.0 (VERSION 101-REV5)

The code was written by Claude and reviewed by GPT; the feature design and in-game testing were done by the author.
Bug reports are welcome
(https://www.nexusmods.com/probablystolen/mods/804?tab=bugs
 or https://github.com/dbfoxtw/probably-stolen-mods/issues).

Install
No permissions are needed (no permission prompt when you enable it).
- Steam Workshop: subscribe at https://steamcommunity.com/sharedfiles/filedetails/?id=3829576864 ,
  start the game, enable "Window Groups" on the Mods screen of the main menu, and restart as prompted.
  Steam keeps it updated.
- Manual install (this zip):
  Find the game folder: Steam library → right-click the game → Manage → Browse local files
  (it contains Probably Stolen.exe).
  1. Close the game and extract the dbfoxtw.window-groups folder from this archive into the Mods folder
     inside the game folder (you should end up with Mods\dbfoxtw.window-groups\manifest.xml).
  2. Start the game, enable "Window Groups" on the Mods screen of the main menu, and restart the game.
  3. Load your save, open a few containers and arrange them, press Ctrl+Shift+1 to save;
     close them and press Ctrl+1 to bring them back.
  To update: close the game, delete the old Mods\dbfoxtw.window-groups folder, and repeat step 1.
  Your groups and settings are kept.
The Demo version (v1.0.1 and earlier, MelonLoader) does not work on the full release.

Uninstall
Close the game and delete the Mods\dbfoxtw.window-groups folder in the game folder (or disable it on the Mods
screen; unsubscribe if it came from the Workshop). To remove everything, also delete
ModConfigs\dbfoxtw.window-groups.json and the ModData\dbfoxtw_window-groups folder (your saved groups)
in the save folder (%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen).

Features
- Save (Ctrl+Shift+1-9 by default): stores the container and machine windows open in your shop as that group,
  with their positions and stacking order; "Window group 1 saved (5 windows)" appears at the top of the screen.
  Containers, machines, backpacks, the Trash Can, the Dossier and the Cassette Player count; paper panels
  (the calendar, tablet, documents) don't. Saving with no container or machine window open clears the group.
- Recall (Ctrl+1-9 by default): opens the group's windows where they were saved, stacked the same way.
  With the setting "Close other windows" on (the default), it first closes the container and machine windows
  that aren't in the group (the same way Esc does; contents untouched); with it off, other windows stay open.
  A box inside another box opens directly. A successful recall shows no message.
  While dragging an item (or a selected group of items), press another group's key: group 2 opens
  (group 1 closes with "Close other windows" on), and you can drop them straight in.
- Pressing the same group's key again (setting "Press again"; from 2.1.0 the default is Close if all open):
  Close if all open = if every window of the group that can be found and opened is open, close the group
  (other windows stay), otherwise recall as usual; Close if unmoved = close only if they're all open and none
  was moved since the last recall, otherwise put them back first; Rearrange (the behavior before 2.1.0) =
  put them back every time. Closing shows no message; windows locked with Close All Windows close too by default.
- Group list (Ctrl+0 by default, from 2.3.0): opens a small window next to the mouse listing your saved groups
  (number, name, recall key, number of windows). Clicking a name is the same as pressing that group's recall key;
  the list stays open, so you can click another. Hover a name to see the group's windows.
  The number button at the start of each row (from 2.7.0) lists 1-20: pick a used number to swap two groups,
  or an empty one to move the group there. The windows, positions, remembered tabs and name move; the keys
  in the settings stay with the numbers (after moving a group to 1, Ctrl+1 recalls it).
  Rename a group (up to 16 characters; Enter or OK saves, Esc cancels), and messages show the name, e.g.
  Window group 2 "Storage" saved (5 windows); Delete (click twice) clears the group. Drag the title bar to move it.
  Clicking outside doesn't close it; if a container covers it, click the part that shows to bring it back on top.
  Close it with the x, its key again or Esc (Esc follows the game's order: it cancels a selection or drag first,
  then closes the topmost window, the list only when it's on top; while renaming, Esc only cancels the rename).
  It can't be opened while dragging items, in Pin mode, or while the Storage Coordinator or a hopper is picking
  items; if you enter one of these with the list open, it stays, but clicking a name doesn't recall
  and the number button doesn't open its menu.
- Windows that can't be found (sold, thrown away, taken out) or can't be opened right now (e.g. locked)
  are skipped but stay in the group, with a message saying how many; if nothing can be opened, nothing changes.
  An empty group just says it's empty.
- The keys do nothing away from the shop (including while the transit map is open), while typing in a text box, while dragging a panel,
  while drawing a selection box, with the pause menu or options open, while setting a key in the options,
  on the run summary, in Pin mode, or while the Storage Coordinator or a hopper is picking items.
  While dragging an item or a group of items, they recall but don't save; with a group of items selected
  (after you release the mouse), they work as usual (the selection stays when its window closes).
- When a group key fires, the game's Toolbox shortcuts (number keys) and the control hints (O) stay quiet,
  even if you rebound them in the game's options.
The messages come from this mod, not the base game; please report problems to this mod,
not to the game developers.

Settings
This mod's settings on the Mods screen of the main menu. The one at the top was added in 2.6.0:
- Close other windows (CloseOthers, default on): when recalling a group, first close the container and machine
  windows that aren't in it; turned off, only the group opens and other windows stay open.
The next three were added in 2.1.0:
- Press again (RecallAgain, default Close if all open): Close if all open, Close if unmoved or Rearrange
  (see Features).
- Close locked too (CloseLockedToo, default on): when pressing again closes the group, also close windows
  locked with Close All Windows; turned off, they stay open. Only matters with Close if all open or Close if unmoved.
- Remember storage tabs (RememberTabs, default on): when saving, also remember which tab each window shows
  (storage tabs and other tabs inside a window) and switch back to it on recall. Only for groups saved while
  this is on; while it's off, tabs already remembered aren't applied either.
The next two were added in 2.3.0:
- Group list (GroupList, default Ctrl+0): the key that opens the group list; empty = not used.
  If a group uses the same key, the list wins.
- List: press again (ListAgain, default Close): pressing the list's key again while it's open:
  Close closes the list, Move to mouse keeps it open and moves it next to the mouse.
Then a recall key (Group1Recall-Group20Recall) and a save key
(Group1Save-Group20Save) for each of the 20 groups. Groups 1-9 default to Ctrl+1-9 / Ctrl+Shift+1-9;
groups 10-20 are empty (not used). Changes apply when you press Apply, no restart needed;
Reset to Defaults brings back the defaults. Settings are kept in ModConfigs\dbfoxtw.window-groups.json
in the save folder.
- Format: modifiers (Ctrl, Shift, Alt) and a key joined with +, e.g. Ctrl+3, F5, Ctrl+Shift+3, Shift+F5.
  The key is a Unity KeyCode name (F1, Z, Keypad3...); a single digit is the top-row digit. Empty = not used.
  Mouse side buttons work too (from 2.7.0): Mouse4 and Mouse5 (e.g. Mouse4, Ctrl+Mouse5);
  not the left, right or middle button.
- Modifiers must match exactly (with Ctrl+3 set, Ctrl+Shift+3 doesn't trigger it).
- Unreadable, duplicate and game-reserved keys leave a warning in Player.log in the save folder
  (lines starting with [Window Groups]:).
- Tested in-game: the default Ctrl+1-9 / Ctrl+Shift+1-9, the group list's Ctrl+0, the mouse side buttons
  (Mouse4, Ctrl+Mouse4, Ctrl+Mouse5) and F1-F11 (groups 1-11) below. Other keys and groups 12-20 haven't been tested in-game; please try them yourself. Some key combinations may be taken by
  another program before they reach the game; if a key does nothing, pick another one.
  F12 is Steam's screenshot key and isn't recommended.
- Settings from the Demo's MelonPreferences.cfg aren't carried over.
- Using F1-F11 (F1-F11 recall, Shift+F1-F11 save): change the fields in the settings window, or close the game,
  paste %USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModConfigs into the File Explorer
  address bar, open dbfoxtw.window-groups.json in Notepad, replace the whole file with the block below,
  save, and start the game:
    {
        "entries": [
            {"key": "Group1Recall", "value": "F1"},
            {"key": "Group1Save", "value": "Shift+F1"},
            {"key": "Group2Recall", "value": "F2"},
            {"key": "Group2Save", "value": "Shift+F2"},
            {"key": "Group3Recall", "value": "F3"},
            {"key": "Group3Save", "value": "Shift+F3"},
            {"key": "Group4Recall", "value": "F4"},
            {"key": "Group4Save", "value": "Shift+F4"},
            {"key": "Group5Recall", "value": "F5"},
            {"key": "Group5Save", "value": "Shift+F5"},
            {"key": "Group6Recall", "value": "F6"},
            {"key": "Group6Save", "value": "Shift+F6"},
            {"key": "Group7Recall", "value": "F7"},
            {"key": "Group7Save", "value": "Shift+F7"},
            {"key": "Group8Recall", "value": "F8"},
            {"key": "Group8Save", "value": "Shift+F8"},
            {"key": "Group9Recall", "value": "F9"},
            {"key": "Group9Save", "value": "Shift+F9"},
            {"key": "Group10Recall", "value": "F10"},
            {"key": "Group10Save", "value": "Shift+F10"},
            {"key": "Group11Recall", "value": "F11"},
            {"key": "Group11Save", "value": "Shift+F11"}
        ]
    }
  Groups 12-20 go back to the defaults (empty), and the mod writes them back into the file when the game starts;
  the six settings at the top (Close other windows, Press again, Close locked too, Remember storage tabs,
  Group list, List: press again) go back to their defaults too.
  Editing the file while the game is running does nothing (the game reads it once at startup, and pressing
  Apply later overwrites it). If the file is broken, all the defaults are used and the file is overwritten
  with them; you may want to copy it first. To go back to the defaults, press Reset to Defaults.

Notes
- Your save files are never read or written. Groups (and their names) are kept in
  ModData\dbfoxtw_window-groups\slot_<save number>.json in the save folder, one set per save, and aren't synced
  by Steam Cloud. Groups from the Demo's UserData\WindowGroups\ aren't carried over.
  The game itself remembers where each container's window was last (in your save): when a window opened by
  a group is closed, the game records its position as usual, so a normal double-click opens it there next time.
- Messages, the group list and the settings window follow the game language: English, Simplified Chinese (Traditional
  Chinese with the Traditional Chinese mod), Russian, German, Japanese, French, Spanish or Polish, English otherwise.
- Known limitations: only positions are saved, not window sizes; tabs inside a window are only saved while
  "Remember storage tabs" is on (otherwise a recalled window opens on the tab it was last closed on; since 2.5.0
  it's on by default for new installs, earlier installs keep their setting);
  the positions Close if unmoved compares with are only kept in memory, so after restarting or loading,
  the first press recalls the group as usual; the game keeps at most 25 movable windows open and closes the
  oldest beyond that (if recalling a group goes over, the mod first closes the oldest windows outside the group,
  not ones locked by Close All Windows; with "Close other windows" on, if windows kept open by Close All Windows'
  padlock still push it over, the game closes the group's window that was opened earliest);
  if the window a dragged item came from is closed and reopened mid-drag, the dragged item's image
  disappears and only the selection highlight remains, but you can still drop it (the game's Storage
  Coordinator does the same); group list: Esc goes by which window was opened or clicked last (like the game),
  not by what's drawn on top; leaving Pin mode with Esc also closes the list if it's on top (leave with P or
  a right-click to keep it); with more than 12 groups the list scrolls (not tested in-game).
- Compatibility:
  Traditional Chinese mod (https://www.nexusmods.com/probablystolen/mods/280): messages and the settings window
  in Traditional Chinese.
  Close All Windows (https://www.nexusmods.com/probablystolen/mods/720, 2.0.0 or later): locked windows aren't
  closed by a recall; when pressing again closes the group, they close too by default ("Close locked too").
  With Close All Windows 2.1.0's "Show locks" off, every window counts as unlocked. With its
  "Close everything else Esc can close" on, its key closes the group list too.
  Storage Coordinator (an item in the game): its hotkeys ignore Ctrl and Shift. If one of its presets is set to 1,
  pressing Ctrl+1 to recall group 1 also opens that preset (or closes it if it's all open). Use different digits
  for the two, or switch the groups to F keys.
  If another mod uses the same key, both react; change one of them. Other mods that move or resize windows
  haven't been tested.

License
- This mod: MIT (LICENSE.txt). Source: https://github.com/dbfoxtw/probably-stolen-mods/tree/main/mods/window-groups
- Harmony (MIT) comes with the game and isn't distributed with this mod.
- The game's text, names, and assets belong to Questing Goose Studio.
