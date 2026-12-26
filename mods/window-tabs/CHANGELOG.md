# 版本紀錄（Changelog）

## v2.9.0（2026-12-27）

對應遊戲版本：正式版 1.0（VERSION 102-REV2）

- 新增「鎖住時固定分頁順序」：打開後，鎖住的組不能拖分頁換順序；在同一個分頁上放開照樣會切到那頁。預設關。
- 主選單的模組畫面選到這個 mod 時會顯示預覽圖（包裡多了 `preview.png`）；以前手動安裝的沒有圖。
- 讀檔時在 log（`Player.log`）記一行分頁組的摘要：讀到幾組幾頁、丟掉幾個編號、幾頁在店裡找不到。回報問題時比較好查。

**English**

Supported game version: full release 1.0 (VERSION 102-REV2)

- New: Keep tab order when locked. With it on, tabs in a locked set can't be dragged to reorder them; letting go on the same tab still switches to it. Off by default.
- The Mods screen of the main menu now shows a preview image when you select this mod (the package now includes `preview.png`). Manual installs used to show none.
- Loading a save now writes a one-line summary of your tab sets to `Player.log`: how many sets and tabs were read, how many entries were dropped, and how many tabs aren't in the shop. This helps when you report a problem.

## v2.8.2（2026-12-09）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 101-REV2）

- 修正：遊戲 101-REV2 起，有些機器視窗的右下角是空的，看得到也點得到後面的視窗。現在把標題列拖到那個角，也能併進從角落露出標題列的那組。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 101-REV2 beta)

- Fixed: since game version 101-REV2, some machine windows have an empty bottom-right corner where you can see and click the window behind. Dropping a title bar on that corner now merges it into the set whose title bar shows through.

## v2.8.1（2026-12-05）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV16）

- 修正：把目前那頁拖走時，如果接下來那頁的東西已經不在店裡（賣掉、丟掉或帶出門），整組會從畫面上消失；現在會跳過，打開下一頁還在店裡的。
- 修正：一組只剩一頁在店裡時，把別的視窗併到那個視窗上，現在會在它現在的位置開一個新的、沒鎖的組；以前會跳回那組原本的位置，鎖住的組還會留著鎖。
- 修正：抓著標題列很快拖一下就放開時，組沒有記住新位置，之後切頁會跳回原處。
- 分頁檔讀不了或寫不進去時（例如被別的程式占著），分頁先不動作、每 5 秒再試一次，不會用空的資料蓋掉原本的分頁組；log 的警告不再寫出完整的資料夾路徑。
- 分頁多、名字長時，分頁條沒變的那幾幀不再重建，少用一點記憶體。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV16 beta)

- Fixed: dragging away the current tab made the whole set vanish when the next tab's container was no longer in the shop (sold, thrown away or taken out). It now skips those and opens the next tab that's still in the shop.
- Fixed: merging a window into a set with only one tab left in the shop now starts a new, unlocked set where that window is. Before, it jumped back to the set's old position and, if the set was locked, kept the lock.
- Fixed: after a very quick drag by the title bar, the set didn't remember its new position, so switching tabs jumped back.
- If the tab file can't be read or written (for example, another program has it open), tabs pause and retry every 5 seconds instead of overwriting your saved sets with empty data. Log warnings no longer show your full folder path.
- Sets with many tabs or long names: the tab strip is no longer rebuilt on frames where nothing changed, so it allocates less memory.

## v2.8.0（2026-11-28）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV16）

- 新增「物品直接放進分頁」（預設關）：打開後，拖著物品（或框選的一組物品）停在分頁上只會變亮、不切頁，拖單一物品時遊戲的提示框會顯示放不放得下；放開就放進那一頁，放不下的留在原處。拖著時要切頁，用「下一個分頁」「上一個分頁」的按鍵。
- 新增「分頁條位置」（Top／Left，預設 Top）：選 Left 時分頁沿著視窗左邊往下排，一欄放不下就往左多排幾欄；「左側分頁最寬」設定左邊的分頁最寬多少，名字更長的截成「…」。
- 鎖住的組：鏈條小分頁固定在貼著標題列那排的最左邊，其他排從它右邊開始。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV16 beta)

- New: Drop items straight into tabs (off by default). With it on, holding dragged items (or a box-selected group) over a tab lights the tab up instead of switching to it, and for a single item the game's tooltip shows whether it fits; release to put them into that tab. What doesn't fit stays where it was. To switch tabs while dragging, use the Next tab and Previous tab keys.
- New: Tab strip position (Top or Left). With Left, the tabs stack down the left side of the window, adding columns when they don't fit; Left tab max width sets how wide a left tab can get.
- Locked tab sets: the chain tab now stays at the left end of the row next to the title bar, and the other rows start to its right.

## v2.7.0（2026-11-24）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV16）

- 新增「合併時視窗變透明」：抓著標題列把視窗拖到別的視窗的標題列或分頁條上時，被拖的視窗會變透明（不透明度 40%），看得到分頁會插在哪裡。預設開，可以在設定關掉。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV16 beta)

- New: Fade window when merging. When you drag a window by its title bar over another window's title bar or tab strip, the dragged window fades (40% opacity) so you can see where its tabs will go. On by default; you can turn it off in the settings.

## v2.6.0（2026-11-22）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV16）

- 新增「鎖住整組」：右鍵點任一個分頁就鎖住或解鎖那一組，鎖住時分頁條最左邊有一個鏈條小分頁。別的視窗和分頁併不進鎖住的組，組裡的分頁也不能拆出來或移到別組，只能重排。
- 「下一個分頁」「上一個分頁」寫了含逗號的鍵名（例如 A,B）時，改成不使用並在 log 寫警告；以前會被當成別的鍵。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV16 beta)

- New: Lock a tab set. Right-click any tab to lock or unlock its set; a locked set shows a small chain tab at the left end of its tab strip. Other windows and tabs can't join a locked set, and its tabs can't be split off or moved to another set; you can still reorder them.
- A Next tab or Previous tab key name with a comma (like A,B) is now ignored, with a warning in the log; before, it was read as a different key.

## v2.5.0（2026-11-14）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV14）

- 設定的文字多了俄文、德文、日文、法文、西班牙文、波蘭文，跟著遊戲的語言切換。
- 「下一個分頁」「上一個分頁」的 Ctrl 也可以寫成 Strg（德文鍵盤上的寫法，例如 Strg+Tab）。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV14 beta)

- The settings are now also in Russian, German, Japanese, French, Spanish and Polish, following the game's language.
- In the Next tab and Previous tab keys, Ctrl can also be written Strg (as on German keyboards, e.g. Strg+Tab).

## v2.4.0（2026-11-13）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV14）

- 「下一個分頁」「上一個分頁」也可以設成滑鼠側鍵（Mouse4、Mouse5，照遊戲按鍵綁定的名稱，例如 Mouse4、Ctrl+Mouse5）。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV14 beta)

- The Next tab and Previous tab keys can now be mouse side buttons (Mouse4 and Mouse5, named as in the game's Key Binds, e.g. Mouse4, Ctrl+Mouse5).

## v2.3.0（2026-11-12）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV14）

- 只有抓著標題列拖才會合併：抓視窗其他地方拖只會移動，不出現預告分頁、放開也不合併（以前整個視窗都能拖去合併，容易不小心把兩組併成一組）。抓分頁拖照舊。
- 新增「下一個分頁」「上一個分頁」兩個按鍵設定（預設空白，在主選單模組畫面的這個 mod 的設定裡填，例如 Ctrl+Tab、Ctrl+Shift+Tab）：切換滑鼠底下那組，拖著物品或框選的一組物品時也能按。
- 對應遊戲版本改成 VERSION 100-REV13，也支援 beta 分支的 100-REV14。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV14 beta)

- Windows now merge only when you drag them by the title bar: dragging by the rest of a window just moves it, with no preview tab and no merge (before, dragging by any part of a window could merge it, which made it easy to merge two sets by accident). Dragging tabs works as before.
- New Next tab and Previous tab key settings (empty by default; fill them in this mod's settings on the Mods screen of the main menu, e.g. Ctrl+Tab, Ctrl+Shift+Tab): they switch the tab set under the mouse, also while you're dragging an item or a box-selected group of items.
- Supported game version is now VERSION 100-REV13 (also the 100-REV14 beta).

## v2.2.0（2026-11-07）

對應遊戲版本：正式版 1.0（VERSION 100-REV12）

- 拖著框選的一組物品停在分頁上約半秒，也會切到那頁（以前只有拖單一物品會切）。
- 選好一組物品、放開滑鼠以後，點分頁、拖視窗照常（以前選了一組物品就不動作）；拉框時照舊不動作。
- 對應遊戲版本改成 VERSION 100-REV12。

**English**

Supported game version: full release 1.0 (VERSION 100-REV12)

- Holding a box-selected group of items over a tab for about half a second now switches to it too (before, only a single dragged item did).
- With a group of items selected (after you release the mouse), clicking tabs and dragging windows work as usual (before, nothing happened with items selected); still nothing while you draw the selection box.
- Supported game version is now VERSION 100-REV12.

## v2.1.0（2026-11-05）

對應遊戲版本：正式版 1.0（VERSION 100-REV6，也支援 beta 分支的 100-REV9）

- 和[視窗群組](https://www.nexusmods.com/probablystolen/mods/804) 2.1.0 一起用時，叫出群組的那頁一律開在群組存的位置（以前存了群組之後那頁沒換位置就被切到別頁的話，會開在分頁組最後的位置）；分頁組的位置跟著改成那裡。視窗群組是舊版時照舊。

**English**

Supported game version: full release 1.0 (VERSION 100-REV6; the 100-REV9 beta branch is also supported)

- With [Window Groups](https://www.nexusmods.com/probablystolen/mods/804) 2.1.0, a recalled tab always opens at the group's position (before, if you switched away from that tab without moving it after saving the group, it opened where the tab set was last), and the tab set moves there too. With older versions of Window Groups, nothing changes.

## v2.0.0（2026-10-30）

對應遊戲版本：正式版 1.0（主選單左下角顯示 VERSION 100）

- 支援正式版：改成遊戲官方的 mod 格式，不需要 MelonLoader。裝在遊戲資料夾的 `Mods\dbfoxtw.window-tabs\`，在主選單的模組畫面啟用。不需要任何權限，啟用時不會跳出權限確認。功能和 v1.0.0 相同。
- 分頁改用正式版的配色：目前那頁和深灰的標題列同色、接成一塊，其他頁比較暗；拖著物品停在分頁上時字變黃。其他 mod 做的舊樣式（橘色標題列）箱子照舊用橘色。
- 分頁組改存在存檔資料夾的 `ModData\dbfoxtw_window-tabs\`。
- 遊戲的儲藏區擴建套件在儲藏區視窗裡加的分頁和這個 mod 的分頁是兩回事，可以一起用：擴建過的儲藏區也能當一頁，切走再切回來，它選的分頁會保持。
- 儲物協調器（正式版的新物品）的一個預設集裡有同一個分頁組的兩個以上的箱子時，按那個預設集的鍵只會開、不會關（說明的「已知限制」）。
- Demo 版（v1.0.0）在正式版不能用；這一版起不再支援 Demo。

**English**

Supported game version: full release 1.0 (the main menu shows VERSION 100)

- Full release support: now uses the game's official mod format; MelonLoader is not needed. It goes in `Mods\dbfoxtw.window-tabs\` in the game folder and is enabled on the Mods screen of the main menu. No permissions are needed, so there is no permission prompt when you enable it. Same features as v1.0.0.
- Tabs use the full release's colors: the current tab is the same dark gray as the title bar and joins it, the others are darker; while you hold an item over a tab its text turns yellow. Old-style containers (orange title bar) from other mods keep the orange colors.
- Tab sets are now kept in `ModData\dbfoxtw_window-tabs\` in the save folder.
- The tabs the game's Storage Bay Expansion Kit adds inside a Storage Bay's window are a separate thing from this mod's tabs, and the two work together: an expanded Storage Bay can be a tab too, and the tab it's on stays the same when you switch away and back.
- The Storage Coordinator (new in the full release): if one of its presets has two or more containers from the same tab set, its key only opens, never closes (see "Known limitations" in the readme).
- The Demo version (v1.0.0) does not work on the full release; Demo support ends with this version.

## v1.0.0（2026-10-22）

對應遊戲版本：DEMO Version 050REV5-L

首次發布。

- 把一個視窗拖到另一個視窗的標題列或分頁條上，就把店裡的箱子、機器視窗疊成分頁；點分頁切換，位置不變。
- 在分頁條裡拖分頁可以重排；拖到空的地方變回獨立的視窗，拖到別的視窗上就移過去。
- 分頁寫物品的名稱，同名的加編號；一排放不下換行成好幾排。
- 拖著物品停在分頁上約半秒就切到那頁。
- ESC、× 關掉整組；在店裡雙擊組裡的箱子，整組在上次的位置打開。分頁組每個存檔各記一份。

**English**

Supported game version: DEMO Version 050REV5-L

Initial release.

- Drag a window onto another window's title bar or tab strip to stack your shop's container and machine windows as tabs; click a tab to switch in place.
- Drag tabs along the tab strip to reorder them, onto an empty spot to split one off, or onto another window to move it there.
- Tabs show the item's name, numbered when names repeat, and wrap into more rows when they don't fit.
- Hold a dragged item over a tab for about half a second to switch to it.
- Esc or × closes the whole set; double-clicking one of its containers in your shop opens the set where it was. Tab sets are kept per save.
