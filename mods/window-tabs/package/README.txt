Probably Stolen 視窗分頁 mod（Window Tabs） v{version}
========================================================

把店裡的箱子、機器視窗疊成一個有分頁的視窗：抓著一個視窗的標題列拖到另一個視窗的標題列上
就合併成分頁，點分頁切換，把分頁拖出來就拆開。
對應遊戲版本：正式版 1.0（VERSION 102-REV2）

程式由 Claude 撰寫、GPT 審查，功能設計與實機測試由作者進行。如果有任何 bug 歡迎回報
（https://www.nexusmods.com/probablystolen/mods/1061?tab=bugs
 或 https://github.com/dbfoxtw/probably-stolen-mods/issues）。

【安裝】
不需要任何權限（啟用時不會跳出權限確認）。
- Steam 工作坊：訂閱 https://steamcommunity.com/sharedfiles/filedetails/?id=3829640155 ，
  開遊戲後在主選單的「Mods」（模組）畫面啟用「Window Tabs」、照提示重開遊戲。更新由 Steam 自動處理。
- 手動安裝（這個壓縮檔）：
  找遊戲資料夾：Steam 遊戲庫 → 在遊戲上按右鍵 → 管理 → 瀏覽本機檔案（裡面有 Probably Stolen.exe）。
  1. 關閉遊戲，把這個壓縮檔裡的 dbfoxtw.window-tabs 資料夾，解壓縮到遊戲資料夾的 Mods 資料夾裡
     （解壓後是 Mods\dbfoxtw.window-tabs\manifest.xml）。
  2. 開遊戲，在主選單的「Mods」（模組）畫面啟用「Window Tabs」，再重開遊戲。
  3. 讀檔進到店鋪畫面，開兩個箱子，抓著一個的標題列拖到另一個的標題列上放開。
  更新 mod 時：關閉遊戲，刪掉舊的 Mods\dbfoxtw.window-tabs 資料夾，再重做第 1 步。分頁組會保留。
Demo 版（v1.0.0，MelonLoader）在正式版不能用。

【移除】
關閉遊戲，刪除遊戲資料夾裡的 Mods\dbfoxtw.window-tabs 資料夾（或在 Mods 畫面停用；工作坊的就取消訂閱）。
要清乾淨的話，再刪掉存檔資料夾（%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen）裡的
ModData\dbfoxtw_window-tabs 資料夾（分頁組）。

【功能】
- 合併：抓著一個視窗的標題列拖，讓滑鼠停在另一個視窗的標題列或分頁條上放開。滑鼠移過去時會先出現虛線的預告分頁；
  停在標題列上＝加在最後，停在兩個分頁中間＝插在那裡。拖過來的變成目前那頁，位置用目標那組的；
  拖的視窗本身就有分頁時整組一起併過去。抓標題列以外的地方拖只會移動，不會合併。
  停在標題列或分頁條上時，被拖的視窗會變透明（不透明度 40%），看得到預告分頁插在哪裡（可以在設定關掉）。
- 切換：點分頁，位置不變。沒在看的分頁其實是關著的視窗，一整組只算一個視窗。
- 重排：在分頁條裡拖分頁。拆開：把分頁拖到空的地方。移到別組：拖到別的視窗的標題列或分頁條上。
  只剩一頁時分頁條消失。
- 鎖住整組：右鍵點任一個分頁就鎖住整組，分頁條貼著標題列那排的最左邊會多一個鏈條小分頁，
  其他排從它右邊開始（分頁條放左邊時在貼著視窗那欄的最上面）；再右鍵點一次分頁就解鎖。
  別的視窗和分頁併不進鎖住的組；抓著鎖住的組的標題列拖，只會移動。組裡的分頁照樣可以重排，
  但不能拆出來，也不能移到別組。設定「鎖住時固定分頁順序」打開後，也不能重排。
- 分頁寫物品的名稱（用藍色標籤印表機改過名字的就用改的名字），同一組裡同名的加編號（儲藏區 1、儲藏區 2），
  編號跟著箱子走。一排放不下就換行成好幾排。目前那頁和深灰的標題列接成一塊，其他頁比較暗。
- 拖著物品（或框選的一組物品）停在分頁上約半秒就切到那頁（停著時字變黃）。
- 物品直接放進分頁（設定打開時）：拖著物品停在分頁上只會變亮、不切頁（目前那頁也變亮），
  拖單一物品時遊戲的提示框會說放不放得下；放開就放進那一頁，放得下多少放多少，剩下的留在原處。
  放不進去的分頁不變亮。拖著時要切頁，用「下一個分頁」「上一個分頁」的按鍵。
- 分頁條放左邊：設定「分頁條位置」選 Left，分頁從視窗頂端沿著左邊往下排，一欄放不下就往左多排一欄；
  每欄的寬度照那欄最長的名字，最寬到「左側分頁最寬」，名字更長的截成「…」。
- 按鍵切頁：在設定裡設好「下一個分頁」「上一個分頁」的鍵，按下去就切換滑鼠底下那組
  （拖著物品時也能按，拖著的箱子自己那頁跳過；打字時不動作）。
- 視窗的 ×、ESC 關掉整組；在店裡雙擊組裡的箱子，整組在上次的位置打開，雙擊的那個是目前那頁。
- 可以組的：店裡的箱子、機器、背包，以及垃圾桶、檔案箱、卡帶播放器（紙張面板、客人的箱子不行）。
- 賣掉、丟掉或帶出門的分頁先不顯示，帶回店裡又會出現。不在店裡時不動作。
- 遊戲的儲藏區擴建套件在儲藏區視窗裡加的分頁（「分頁1」「分頁2」…）是同一個儲藏區的幾頁，
  這個 mod 的分頁是把不同的視窗疊在一起，兩個可以一起用：裝了擴建套件的儲藏區也能當一頁，
  切走再切回來，它選的分頁會保持。
分頁條是這個 mod 加的，不是遊戲本身的介面；有問題請回報給本 mod，不要回報給遊戲開發者。

【設定】
在主選單的「Mods」（模組）畫面打開這個 mod 的設定，有七個設定：
- 分頁條位置（預設 Top）：分頁條放在視窗上面（Top）或左邊（Left）。
- 左側分頁最寬（滑桿）：分頁條放左邊時一個分頁最寬多少；放上面時不看這個。
- 下一個分頁（預設空白，留空＝不使用）：把滑鼠底下那組切到下一頁，最後一頁之後回到第一頁。
- 上一個分頁（預設空白，留空＝不使用）：切到上一頁，第一頁之前是最後一頁。
- 合併時視窗變透明（預設開）：抓著標題列把視窗拖到另一個視窗的標題列或分頁條上時，被拖的視窗會變透明。
- 物品直接放進分頁（預設關）：拖著物品停在分頁上不切頁，放開就放進那一頁。
- 鎖住時固定分頁順序（預設關）：鎖住的組不能拖分頁換順序。
按鍵的寫法例如 Ctrl+Tab、Ctrl+Shift+Tab、F5；修飾鍵要完全一樣才算。
滑鼠側鍵也可以，名稱照遊戲「按鍵綁定」的寫法：Mouse4、Mouse5（例如 Mouse4、Ctrl+Mouse5）。
主要的鍵（Ctrl+Tab 的 Tab）如果在遊戲的「按鍵綁定」裡用了，按下去遊戲的那個功能也會動作，請換一個鍵。
按了沒反應可能是被別的程式攔走了，請換一個鍵。
設定存在存檔資料夾的 ModConfigs\dbfoxtw.window-tabs.json。

【說明】
- 不讀寫遊戲的存檔檔案。分頁組存在存檔資料夾的 ModData\dbfoxtw_window-tabs\slot_<存檔編號>.json，
  每個存檔各一套，不會跟著 Steam 雲端同步。
  不過遊戲本身會記住每個箱子視窗最後的位置（存在存檔裡）：切分頁時遊戲照原本的方式記下位置，
  所以組裡的箱子記的位置會是這組的位置。
- 分頁上的名稱與設定視窗的文字跟著遊戲語言（有裝繁中 mod 時是繁中）；設定視窗另有俄、德、日、法、
  西班牙、波蘭文。
- 已知限制：快速轉移（Ctrl＋點擊）只會放進目前那頁。
  儲物協調器的一個預設集裡有同一個分頁組的兩個以上的箱子時，按那個預設集的鍵只會開、不會關（要用 ESC 或 × 關）；
  打開時留下最後開的那頁，擺在分頁組的位置。
  拖著物品從 A 頁切到 B 頁再切回 A 頁，拖著的物品圖案會消失、只剩選取的框，照樣放得下
  （用遊戲的儲物協調器把來源視窗關掉再打開也是這樣）。
- 相容性：
  繁中 mod（https://www.nexusmods.com/probablystolen/mods/280）：分頁的名稱是繁中。
  一鍵關窗（https://www.nexusmods.com/probablystolen/mods/720）：每一頁各自有鎖頭；
  從被一鍵關窗 mod 鎖住的那頁切到別頁時，換上來的那頁沒鎖的話，ESC 和一鍵關窗照樣會關掉整組。
  視窗群組（https://www.nexusmods.com/probablystolen/mods/804）：存群組時只存得到目前那頁，叫出時那頁開在群組存的位置
  （視窗群組 2.1.0 起）、分頁條照樣出現。
  其他 mod 做的舊樣式（橘色標題列）箱子：分頁照舊用橘色，左上角的圓角補成直角。
  其他會移動、縮放視窗或改視窗樣式的 mod 沒有測試過。

【感謝】
感謝 Discord 的 arachnids_nacha 提供點子。

【授權】
- 本 mod：MIT 授權（LICENSE.txt）。原始碼：https://github.com/dbfoxtw/probably-stolen-mods/tree/main/mods/window-tabs
- 遊戲的文字、名稱與素材，權利屬於 Questing Goose Studio。


Probably Stolen Window Tabs mod v{version}
------------------------------------------

Stack your shop's container and machine windows into one window with tabs: drag a window by its title bar
onto another window's title bar to merge them, click a tab to switch, drag a tab out to split it off.
Supported game version: full release 1.0 (VERSION 102-REV2)

The code was written by Claude and reviewed by GPT; the feature design and in-game testing were done by the author.
Bug reports are welcome
(https://www.nexusmods.com/probablystolen/mods/1061?tab=bugs
 or https://github.com/dbfoxtw/probably-stolen-mods/issues).

Install
No permissions are needed (no permission prompt when you enable it).
- Steam Workshop: subscribe at https://steamcommunity.com/sharedfiles/filedetails/?id=3829640155 ,
  start the game, enable "Window Tabs" on the Mods screen of the main menu, and restart as prompted.
  Steam keeps it updated.
- Manual install (this zip):
  Find the game folder: Steam library → right-click the game → Manage → Browse local files
  (it contains Probably Stolen.exe).
  1. Close the game and extract the dbfoxtw.window-tabs folder from this archive into the Mods folder
     inside the game folder (you should end up with Mods\dbfoxtw.window-tabs\manifest.xml).
  2. Start the game, enable "Window Tabs" on the Mods screen of the main menu, and restart the game.
  3. Load your save, open two containers, and drag one by its title bar onto the other's title bar.
  To update: close the game, delete the old Mods\dbfoxtw.window-tabs folder, and repeat step 1.
  Your tab sets are kept.
The Demo version (v1.0.0, MelonLoader) does not work on the full release.

Uninstall
Close the game and delete the Mods\dbfoxtw.window-tabs folder in the game folder (or disable it on the Mods
screen; unsubscribe if it came from the Workshop). To remove everything, also delete
the ModData\dbfoxtw_window-tabs folder (your tab sets) in the save folder
(%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen).

Features
- Merge: drag a window by its title bar and release it with the mouse over another window's title bar or tab strip.
  A dashed preview tab shows where it will go: over the title bar = at the end, between two tabs = right there.
  The dragged window becomes the current tab, at the target's position; if it already has tabs,
  the whole set joins. Dragging a window by anywhere else just moves it.
  While it's over a title bar or tab strip, the dragged window fades (40% opacity) so you can see where the
  preview tab goes (you can turn this off in the settings).
- Switch: click a tab; the window stays in place. Tabs you aren't looking at are really closed windows,
  so a whole set counts as one window.
- Reorder: drag a tab along the tab strip. Split off: drop a tab on an empty spot. Move: drop it on another
  window's title bar or tab strip. With one tab left, the tab strip disappears.
- Lock a tab set: right-click any tab to lock the set; a small chain tab appears at the left end of the tab
  strip's row next to the title bar, and the other rows start to its right (with the tab strip on the left,
  it's at the top of the column next to the window). Right-click a tab again to unlock. Other windows and tabs can't join a locked set, and dragging it by
  its title bar just moves it. Its tabs can still be reordered (unless
  Keep tab order when locked is on), but not split off or moved to another set.
- Tabs show the item's name (or the name you gave it with the Blue Labeler), numbered when names repeat
  in a set (Storage Bay 1, Storage Bay 2); a number stays with its container. Tabs wrap into more rows.
  The current tab joins the dark gray title bar; the others are darker.
- Hold a dragged item (or a box-selected group of items) over a tab for about half a second to switch to it
  (its text turns yellow).
- Drop items straight into tabs (with the setting on): holding dragged items over a tab only lights it up,
  without switching (the current tab lights up too), and for a single item the game's tooltip shows whether
  it fits; release to put them into that tab. As much as fits goes in, and the rest stays where it was.
  Tabs that can't take it don't light up. To switch tabs while dragging, use the Next tab and Previous tab keys.
- Tab strip on the left: set Tab strip position to Left, and the tabs stack down the left side of the window
  from its top, adding columns to the left when they don't fit. Each column is as wide as its longest name,
  up to Left tab max width; longer names are cut off with "...".
- Switch with keys: set Next tab and Previous tab keys in the settings and press them to switch the tab set
  under the mouse (also while dragging items, skipping the tab of the container you're dragging; not while typing).
- The window's × or Esc closes the whole set; double-click one of its containers in your shop to open
  the set where it was, with that container as the current tab.
- Works with your shop's containers, machines and backpacks, and the Trash Can, the Dossier and the
  Cassette Player (not paper panels or a customer's box).
- Tabs of containers you sold, threw away or took out are hidden until they're back in the shop.
  Nothing happens away from the shop.
- The tabs the game's Storage Bay Expansion Kit adds inside a Storage Bay's window (Tab 1, Tab 2...) are
  pages of one Storage Bay; this mod's tabs stack different windows together. The two work together:
  a Storage Bay with the Expansion Kit can be a tab too, and the tab it's on stays the same when you switch away and back.
The tab strips come from this mod, not the base game; please report problems to this mod, not to the game
developers.

Settings
Open this mod's settings on the Mods screen of the main menu. There are seven settings:
- Tab strip position (Top by default): puts the tab strip above the window (Top) or to its left (Left).
- Left tab max width (a slider): how wide a tab can get when the tab strip is on the left; not used on top.
- Next tab (empty by default; empty = not used): switches the tab set under the mouse to the next tab;
  after the last tab comes the first.
- Previous tab (empty by default; empty = not used): switches to the previous tab; before the first tab
  comes the last.
- Fade window when merging (on by default): when you drag a window by its title bar over another window's
  title bar or tab strip, the dragged window fades.
- Drop items straight into tabs (off by default): holding dragged items over a tab doesn't switch to it;
  releasing puts them into that tab.
- Keep tab order when locked (off by default): tabs in a locked set can't be dragged to reorder them.
Write keys like Ctrl+Tab, Ctrl+Shift+Tab or F5; modifiers must match exactly. Mouse side buttons work too,
named as in the game's Key Binds: Mouse4 and Mouse5 (e.g. Mouse4, Ctrl+Mouse5). If the main key (the Tab in
Ctrl+Tab) is also used in the game's Key Binds, that game action happens too; pick another key. If a key does
nothing, another program may be taking it; pick another one. Settings are stored in
ModConfigs\dbfoxtw.window-tabs.json in the save folder.

Notes
- Your save files are never read or written. Tab sets are kept in
  ModData\dbfoxtw_window-tabs\slot_<save number>.json in the save folder, one set per save, and aren't synced
  by Steam Cloud.
  The game itself remembers where each container's window was last (in your save): switching tabs lets the game
  record positions as usual, so the containers in a set remember the set's position.
- Tab names and the settings window follow the game language (Traditional Chinese with the Traditional Chinese mod);
  the settings window is also in Russian, German, Japanese, French, Spanish and Polish.
- Known limitations: Quick Transfer (Ctrl + Click) only goes into the current tab.
  If one of the Storage Coordinator's presets has two or more containers from the same tab set, its key only
  opens, never closes (close with Esc or ×); the tab opened last stays, at the tab set's position.
  If you drag an item from tab A to tab B and back to A, the dragged item's image disappears and only the
  selection highlight remains; you can still drop it (the same happens if you close and reopen the source
  window with the game's Storage Coordinator).
- Compatibility:
  Traditional Chinese mod (https://www.nexusmods.com/probablystolen/mods/280): tab names in Traditional Chinese.
  Close All Windows (https://www.nexusmods.com/probablystolen/mods/720): each tab has its own padlock; after you
  switch away from a tab locked by the Close All Windows mod, Esc and Close All Windows close the set unless
  the new tab is locked too.
  Window Groups (https://www.nexusmods.com/probablystolen/mods/804): a group only saves the current tab;
  recalling it opens that tab at the group's position (Window Groups 2.1.0 or later) and brings back the tab strip.
  Old-style containers (orange title bar) from other mods: tabs keep the orange colors, and the window's
  rounded top-left corner is squared off.
  Other mods that move, resize or restyle windows haven't been tested.

Thanks
Thanks to arachnids_nacha on Discord for the idea.

License
- This mod: MIT (LICENSE.txt). Source: https://github.com/dbfoxtw/probably-stolen-mods/tree/main/mods/window-tabs
- The game's text, names, and assets belong to Questing Goose Studio.
