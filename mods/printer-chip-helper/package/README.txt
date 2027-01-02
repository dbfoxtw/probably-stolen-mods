Probably Stolen 晶片助手 mod（Printer Chip Helper） v{version}
==========================================================

3D印表機晶片的提示框加上印出來的產物；可編程3D印表機晶片換成新的配方選單，
有產物圖示、分類、排列與搜尋。
對應遊戲版本：VERSION 102-REV2

程式由 Claude 撰寫、GPT 審查，功能設計與實機測試由作者進行。如果有任何 bug 歡迎回報
（https://www.nexusmods.com/probablystolen/mods/1782?tab=bugs
 或 https://github.com/dbfoxtw/probably-stolen-mods/issues）。

【安裝】
不需要任何權限（啟用時不會跳出權限確認）。
也可以從 Steam 工作坊訂閱（https://steamcommunity.com/sharedfiles/filedetails/?id=3859720175），訂閱後照第 2 步啟用。
找遊戲資料夾：Steam 遊戲庫 → 在遊戲上按右鍵 → 管理 → 瀏覽本機檔案（裡面有 Probably Stolen.exe）。

1. 關閉遊戲，把這個壓縮檔裡的 dbfoxtw.printer-chip-helper 資料夾，解壓縮到遊戲資料夾的 Mods 資料夾裡
   （解壓後是 Mods\dbfoxtw.printer-chip-helper\manifest.xml）。
2. 開遊戲，在主選單的「Mods」（模組）畫面啟用「Printer Chip Helper」，再重開遊戲。
3. 讀檔進到店鋪畫面，滑鼠停在3D印表機晶片上，提示框多一段「產物：…」。
更新 mod 時：關閉遊戲，刪掉舊的 Mods\dbfoxtw.printer-chip-helper 資料夾，再重做第 1 步
（遊戲只載入 manifest.xml 列出的檔，舊版留下的檔可能讓遊戲不能啟用 mod）。
手動裝在 Mods 裡的和工作坊訂閱的同時都有時，遊戲用手動裝的那份；改用工作坊版時，先刪掉手動裝的資料夾。

【移除】
關閉遊戲，刪除遊戲資料夾裡的 Mods\dbfoxtw.printer-chip-helper 資料夾（或在 Mods 畫面停用）。
設定存在存檔資料夾的 ModConfigs\dbfoxtw.printer-chip-helper.json，要清乾淨就一起刪掉。

【功能】
- 晶片的提示框：晶片的說明下面多一段產物（例如「產物：紅點瞄準鏡 x2」），寫店裡已有幾個、類型、
  價格（一次印好幾個時加整批合計）、槍匠參數與簡短說明。晶片插在3D印表機裡時照那台算，不在印表機裡時寫基本值並註明。
- 3D印表機的提示框：插著晶片時，最後也加上同一段產物，照那台印表機算。
- 客人賣的晶片：不是自己的3D印表機晶片，提示框在預估價值那行下面寫「已有這個配方」或「還沒有這個配方」。
- 可編程3D印表機晶片的配方選單：每列有產物的圖示、名稱與數量；分類與模組下拉選單、排列（名稱、價格、工作量、
  已有數量、六項槍匠參數，可切換方向）、搜尋框；滑鼠停在一列上看晶片的工作量、材料與產物。

【設定】
主選單「模組」畫面裡這個 mod 的設定（齒輪），按套用就生效，開關全部預設開：
晶片提示框顯示產物資訊、3D印表機提示框顯示產物資訊、新的配方選單，以及產物那段的已有數量、類型、
價格、說明、槍匠參數。
晶片提示框顯示是否已有配方：Off／Chips only／+ Programmable（預設，可編程3D印表機晶片存著的配方也算）。
和其他換掉可編程3D印表機晶片視窗的 mod 一起用時，把「新的配方選單」關掉。

【說明】
- 不讀寫遊戲的存檔檔案。
- mod 自己的文字跟著遊戲語言：英文、簡中、俄、德、日、法、西班牙、波蘭文，其他語言是英文；
  裝了繁體中文化 mod 會用繁中。類型、價格、槍匠參數這些用遊戲自己的文字。

【授權】
- 本 mod：MIT 授權（LICENSE.txt）。原始碼：https://github.com/dbfoxtw/probably-stolen-mods/tree/main/mods/printer-chip-helper
- Harmony（MIT）由遊戲提供，不隨本 mod 散布。
- 遊戲的文字、名稱與素材，權利屬於 Questing Goose Studio。


Probably Stolen Printer Chip Helper mod v{version}
--------------------------------------------------

3D Printer Chip tooltips also show what the chip prints, and the Programmable 3D Printer Chip gets
a new recipe menu with item icons, categories, sorting and search.
Supported game version: VERSION 102-REV2

The code was written by Claude and reviewed by GPT; the feature design and in-game testing were done by the author.
Bug reports are welcome
(https://www.nexusmods.com/probablystolen/mods/1782?tab=bugs
 or https://github.com/dbfoxtw/probably-stolen-mods/issues).

Install
This mod needs no capabilities (no permission prompt when you activate it).
Also available on the Steam Workshop (https://steamcommunity.com/sharedfiles/filedetails/?id=3859720175);
after subscribing, activate it as in step 2.
Find the game folder: Steam library → right-click the game → Manage → Browse local files
(it contains Probably Stolen.exe).

1. Close the game and extract the dbfoxtw.printer-chip-helper folder from this archive into the Mods folder
   in the game folder (you should get Mods\dbfoxtw.printer-chip-helper\manifest.xml).
2. Start the game, activate "Printer Chip Helper" on the Mods screen of the main menu, and restart the game.
3. Load your save and hover over a 3D Printer Chip; its tooltip gets a "Product: …" section.
To update the mod: close the game, delete the old Mods\dbfoxtw.printer-chip-helper folder, and repeat step 1
(the game only loads the files listed in manifest.xml; files left from an old version can stop the game
from activating the mod).
If both a manual copy in Mods and a Workshop subscription are present, the game uses the manual copy;
delete the manual folder when switching to the Workshop version.

Uninstall
Close the game and delete Mods\dbfoxtw.printer-chip-helper in the game folder (or deactivate it on the Mods screen).
The settings are in ModConfigs\dbfoxtw.printer-chip-helper.json in the save folder; delete it too for a clean removal.

Features
- Chip tooltips: a product section below the chip's text (such as "Product: Red Dot Sight x2") with how many
  you already have, the item type, price (plus the batch total when a chip prints more than one), gunsmith stats
  and short description. In a 3D Printer the numbers follow that printer; elsewhere they're base values, with a note.
- 3D Printer tooltips: with a chip inserted, the same product section is added at the end, worked out for that printer.
- Chips a customer is selling: on a 3D Printer Chip that isn't yours, the tooltip says "Already have this recipe" or
  "Don't have this recipe yet" below Est. Value.
- Recipe menu of the Programmable 3D Printer Chip: each row shows the product's icon, name and count; category
  and module dropdowns, sorting (name, price, required work, how many you already have or the six gunsmith stats,
  either order) and a search box; hover over a row to see the chip's work, materials and the product.

Settings
This mod's settings (gear button) on the Mods screen of the main menu; changes apply when you press Apply.
The switches are all on by default: Product info in chip tooltips, Product info in 3D printer tooltips, New recipe menu,
and the product section's In stock, Item type, Price, Description and Gunsmith stats.
Recipe check in chip tooltips: Off / Chips only / + Programmable (the default; recipes saved on a Programmable
3D Printer Chip count too).
With another mod that replaces the Programmable 3D Printer Chip's window, turn off "New recipe menu".

Notes
- Your save files are never read or written.
- The mod's own text follows the game language: English, Simplified Chinese, Russian, German, Japanese,
  French, Spanish or Polish, English otherwise. Item types, prices and gunsmith stats use the game's own text.

License
- This mod: MIT (LICENSE.txt). Source: https://github.com/dbfoxtw/probably-stolen-mods/tree/main/mods/printer-chip-helper
- Harmony (MIT) comes with the game and is not distributed with this mod.
- The game's text, names, and assets belong to Questing Goose Studio.
