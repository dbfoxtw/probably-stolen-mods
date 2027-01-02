# Probably Stolen 晶片助手 mod（Printer Chip Helper）

*Probably Stolen* 的 mod：3D印表機晶片的提示框加上印出來的產物；可編程3D印表機晶片換成新的配方選單，有產物圖示、分類、排列與搜尋。

對應遊戲版本：VERSION 102-REV2

下載：[Steam 工作坊](https://steamcommunity.com/sharedfiles/filedetails/?id=3859720175)、[Nexus Mods](https://www.nexusmods.com/probablystolen/mods/1782)，或 GitHub 的 [Releases](https://github.com/dbfoxtw/probably-stolen-mods/releases)（找標題是 Printer Chip Helper 的最新版，標記 `printer-chip-helper-v…`）。版本紀錄見 [CHANGELOG.md](CHANGELOG.md)。

程式由 Claude 撰寫、GPT 審查，功能設計與實機測試由作者進行。如果有任何 bug 歡迎回報（[Issues](https://github.com/dbfoxtw/probably-stolen-mods/issues)，或 [Nexus 頁面](https://www.nexusmods.com/probablystolen/mods/1782?tab=bugs)的 Bugs 分頁）。

> A mod for *Probably Stolen*: 3D Printer Chip tooltips also show what the chip prints, and the Programmable 3D Printer Chip gets a new recipe menu with item icons, categories, sorting and search. See [English](#english) below.

## 功能

**晶片的提示框**：滑鼠停在3D印表機晶片上時，晶片的說明下面多一段產物，例如「產物：紅點瞄準鏡 x2」，下面是：

- 店裡已有幾個，例如「店裡已有：3（另有 1 個裝在槍上）」，一個都沒有時寫 0。算的是店裡自己的東西，包括容器裡和停放的隱蔽儲物格；彈藥零件寫個數，瓶子只算空的。
- 類型（違禁品的寫等級）。
- 價格：遊戲的預估價值與基礎價值；一次印好幾個時，後面加整批合計。彈藥晶片寫零件的個數與會裝成幾盒。
- 槍匠參數：配件的加成、槍的數值（和物品自己的提示框一樣）、槍框的列印品質、近戰武器的狀態。
- 產物的簡短說明。

會隨印表機變的數值，晶片插在3D印表機裡時照那台算；不在印表機裡時寫基本值，最後加一行灰字註明。

**3D印表機的提示框**：插著晶片時，最後也加上同一段產物，照那台印表機算。沒插晶片、可編程晶片沒選配方時不加。

**客人賣的晶片：是否已有配方**：不是自己的3D印表機晶片（例如客人擺在檯面上賣的），提示框在預估價值那行下面寫灰字「已有這個配方」或綠字「還沒有這個配方」。店裡（含3D印表機裡、停放的隱蔽儲物格）有同一種晶片就算已有，可編程3D印表機晶片存著的配方也算。自己的晶片、可編程3D印表機晶片本身不寫。

**可編程3D印表機晶片的配方選單**（在晶片上按右鍵選「啟用」打開）：

- 每列寫產物的圖示、名稱與數量，最上面寫目前的配方。
- 分類下拉選單（槍、槍框與槍零件、配件照槽位分、近戰、彈藥、瓶子、其他），後面寫數量，只列晶片裡有的分類。
- 模組下拉選單：照配方需要的3D印表機模組篩選（金屬列印、電腦數控），後面寫數量，只列晶片裡有的種類。
- 排列：名稱、價格、工作量、已有數量、六項槍匠參數，旁邊的按鈕切換方向；照名稱以外的排時，每列右邊寫那個值。
- 搜尋框：在目前的分類與模組裡比對產物名稱與配方名稱。都沒有符合的就寫「沒有符合的配方」。
- 滑鼠停在一列上：晶片名稱、工作量、材料、需要的機器，加上產物那段。
- 啟用、刪除、掃描都和原版一樣。分類、模組、排列、搜尋在遊戲開著時記住，關遊戲就回到預設。

## 設定

主選單「模組」畫面裡這個 mod 的設定（齒輪），按套用就生效，不用重開遊戲。開關全部預設開：

- **晶片提示框顯示產物資訊**、**3D印表機提示框顯示產物資訊**：兩種提示框各自的開關。
- **新的配方選單**：關掉就用遊戲原本的視窗，例如和其他換掉這個視窗的 mod 一起用時。
- **晶片提示框顯示是否已有配方**：Off（不顯示）、Chips only（只算晶片：店裡要有那片晶片）、+ Programmable（含可編程：可編程3D印表機晶片存著的配方也算，預設）。遊戲的設定視窗只顯示英文選項，說明欄有各語言的對照。
- **已有數量**、**類型**、**價格**、**說明**、**槍匠參數**：產物那段要寫哪幾項，兩種提示框和選單的滑鼠提示共用。

## 語言

mod 自己的文字跟著遊戲語言：英文、簡中（有裝[繁中 mod](https://www.nexusmods.com/probablystolen/mods/280) 時是繁中）、俄文、德文、日文、法文、西班牙文、波蘭文，其他語言是英文。類型、價格、槍匠參數這些用遊戲自己的文字。

## 相容

和其他換掉可編程3D印表機晶片視窗的 mod 一起用時，把「新的配方選單」關掉。

## 安裝

不需要任何權限，啟用時不會跳出權限確認。

**從 Steam 工作坊**：在[工作坊頁面](https://steamcommunity.com/sharedfiles/filedetails/?id=3859720175)訂閱，開遊戲後在主選單的「Mods」（模組）畫面啟用「Printer Chip Helper」、照提示重開遊戲。更新由 Steam 自動處理。

**手動安裝（Nexus 或 GitHub 的壓縮檔）**：

**找到遊戲資料夾**：Steam 遊戲庫 → 在 Probably Stolen 上按右鍵 → 管理 → 瀏覽本機檔案。開啟的資料夾裡有 `Probably Stolen.exe`，以下說的「遊戲資料夾」都是這裡。

1. 從 [Releases](https://github.com/dbfoxtw/probably-stolen-mods/releases) 找標題是 Printer Chip Helper 的最新版（標記 `printer-chip-helper-v…`），下載 Assets 底下的 `ProbablyStolen-PrinterChipHelper-<版本>.zip`，或到 [Nexus Mods](https://www.nexusmods.com/probablystolen/mods/1782) 下載。
2. 關閉遊戲，把壓縮檔裡的 `dbfoxtw.printer-chip-helper` 資料夾**解壓縮到遊戲資料夾的 `Mods` 資料夾裡**（解壓後是 `Mods\dbfoxtw.printer-chip-helper\manifest.xml`）。
3. 開遊戲，在主選單的「Mods」（模組）畫面啟用「Printer Chip Helper」，再重開遊戲。
4. 讀檔進到店鋪畫面，滑鼠停在3D印表機晶片上，提示框多一段「產物：…」。

更新 mod 時：關閉遊戲，刪掉舊的 `Mods\dbfoxtw.printer-chip-helper` 資料夾，再重做第 2 步（舊版留下的檔可能讓遊戲不能啟用 mod）。

## 移除

關閉遊戲，刪除遊戲資料夾裡的 `Mods\dbfoxtw.printer-chip-helper` 資料夾（或在 Mods 畫面停用；從工作坊訂閱的就取消訂閱）。設定存在存檔資料夾（`%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen`）的 `ModConfigs\dbfoxtw.printer-chip-helper.json`，要清乾淨就一起刪掉。

## 存檔

**這個 mod 不讀寫遊戲的存檔檔案**。設定用遊戲官方的 mod 設定，存在上面那個檔。選單的啟用、刪除、掃描照樣交給遊戲自己做，結果和原版一樣。

## 從原始碼建置（開發者）

一般玩家請看上面的「安裝」，不需要建置。

需要 Windows、Python 3.10 以上（只用標準函式庫）、.NET SDK 8 以上，以及正式版的遊戲（編譯時參考遊戲的 `Probably Stolen_Data\Managed`，只讀）。

原始碼在合併的 repo [dbfoxtw/probably-stolen-mods](https://github.com/dbfoxtw/probably-stolen-mods) 的 `mods/printer-chip-helper` 資料夾：先 `git clone https://github.com/dbfoxtw/probably-stolen-mods.git`，以下的指令都在 `mods\printer-chip-helper` 資料夾裡執行。

1. 關閉遊戲，執行 `install.bat`：建置後安裝到遊戲的 `Mods\dbfoxtw.printer-chip-helper\`（第一次要在 Mods 畫面啟用、重開遊戲）。移除用 `uninstall.bat`。
   - 遊戲不在 Steam 預設位置時，加上 `--game "遊戲資料夾"`。
   - 除錯模式：加上 `--debug`，存檔資料夾的 `Player.log` 會記提示框組了哪個產物（數量、價格、印表機品質）、新選單開了幾列、快取建了哪些項目。
2. 只建置、不安裝：`python tools/install.py build`；打包玩家用的壓縮檔：`python tools/install.py package`（壓縮檔最上層是 `dbfoxtw.printer-chip-helper` 資料夾，Nexus 與 Steam 工作坊用同一包）。
3. 離線測試（產物分類、排列與搜尋、隨印表機變的數值、彈藥的盒數與價格、語系檔，不需要遊戲）：`dotnet run --project mod\verify -c Release`。

## 授權

這個 mod（`mods/printer-chip-helper` 資料夾）的程式碼以 [MIT 授權](LICENSE)釋出。

遊戲的文字、名稱與素材，權利屬於 Questing Goose Studio，不在授權範圍內。Harmony（MIT）由遊戲提供，不隨本 mod 散布。

---

## English

A mod for *Probably Stolen*: 3D Printer Chip tooltips also show what the chip prints, and the Programmable 3D Printer Chip gets a new recipe menu with item icons, categories, sorting and search.

Supported game version: VERSION 102-REV2

Download: [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3859720175), [Nexus Mods](https://www.nexusmods.com/probablystolen/mods/1782), or GitHub [Releases](https://github.com/dbfoxtw/probably-stolen-mods/releases) (look for the latest release titled Printer Chip Helper, tagged `printer-chip-helper-v…`). See [CHANGELOG.md](CHANGELOG.md) for the version history.

The code was written by Claude and reviewed by GPT; the feature design and in-game testing were done by the author. Bug reports are welcome ([Issues](https://github.com/dbfoxtw/probably-stolen-mods/issues), or the Bugs tab on the [Nexus page](https://www.nexusmods.com/probablystolen/mods/1782?tab=bugs)).

### Features

**Chip tooltips**: when you hover over a 3D Printer Chip, a product section is added below the chip's text, such as "Product: Red Dot Sight x2", followed by:

- How many your store already has, such as "In stock: 3 (+1 on guns)", or 0 when there are none. It counts your own items across the store, including those in containers and your parked Hidden Stash. Ammo parts are counted by piece, and bottles count only when empty.
- Item type (with the level for contraband).
- Price: the game's Est. Value and Base Value, plus the batch total when a chip prints more than one. Ammo chips show the number of pieces and how many boxes they fill.
- Gunsmith stats: gun mod bonuses and gun stats as in the item's own tooltip, a gun frame's print quality and a melee weapon's condition.
- The product's short description.

Numbers that depend on the printer follow that printer when the chip is in a 3D Printer; elsewhere they're base values, with a grey note at the end.

**3D Printer tooltips**: with a chip inserted, the same product section is added at the end, worked out for that printer. Nothing is added when no chip is inserted or a Programmable 3D Printer Chip has no active recipe.

**Recipe check on chips a customer is selling**: on a 3D Printer Chip that isn't yours (such as one a customer is selling), the tooltip adds a line below Est. Value: a gray "Already have this recipe" or a green "Don't have this recipe yet". You already have it when your store (3D Printers and your parked Hidden Stash included) has the same chip, or a Programmable 3D Printer Chip has that recipe saved. Your own chips and Programmable 3D Printer Chips themselves get no line.

**Recipe menu of the Programmable 3D Printer Chip** (right-click the chip and choose Activate):

- Each row shows the product's icon, name and count; the current recipe is at the top.
- Category dropdown (guns, gun frames and parts, gun mods by slot, melee, ammo, bottles, other) with counts, listing only the categories the chip has.
- Modules dropdown: filters by the 3D Printer modules a recipe needs (Metal Printing, CNC) with counts, listing only the kinds the chip has.
- Sort by name, price, required work, how many you already have or one of the six gunsmith stats, with a button to flip the order; when not sorting by name, each row shows that value on the right.
- Search box: matches product and recipe names within the current category and modules. When nothing matches, the list says "No matching recipes".
- Hover over a row to see the chip's name, required work, materials and machine, plus the product section.
- Activate, Delete and scanning work as in the game. Category, modules, sort and search are kept while the game is running and reset when you quit.

### Settings

This mod's settings (gear button) on the Mods screen of the main menu; changes apply when you press Apply, no restart needed. The switches are all on by default:

- **Product info in chip tooltips**, **Product info in 3D printer tooltips**: one switch for each kind of tooltip.
- **New recipe menu**: turn it off to use the game's own window, for example with another mod that replaces that window.
- **Recipe check in chip tooltips**: Off, Chips only (only an actual chip counts) or + Programmable (a recipe saved on a Programmable 3D Printer Chip also counts; the default).
- **In stock**, **Item type**, **Price**, **Description**, **Gunsmith stats**: which parts the product section shows, shared by both tooltips and the menu's hover tooltip.

### Language

The mod's own text follows the game language: English, Simplified Chinese (Traditional Chinese with the [Traditional Chinese Translation mod](https://www.nexusmods.com/probablystolen/mods/280)), Russian, German, Japanese, French, Spanish or Polish, English otherwise. Item types, prices and gunsmith stats use the game's own text.

### Compatibility

With another mod that replaces the Programmable 3D Printer Chip's window, turn off "New recipe menu".

### Install

This mod needs no capabilities, so there's no permission prompt when you activate it.

**From the Steam Workshop**: subscribe on the [Workshop page](https://steamcommunity.com/sharedfiles/filedetails/?id=3859720175), start the game, activate "Printer Chip Helper" on the Mods screen of the main menu, and restart as prompted. Steam keeps it up to date.

**Manual install (the zip from Nexus or GitHub)**:

**Find the game folder**: Steam library → right-click Probably Stolen → Manage → Browse local files. The folder that opens contains `Probably Stolen.exe`; that's the "game folder" below.

1. Download `ProbablyStolen-PrinterChipHelper-<version>.zip` from the Assets of the latest release titled Printer Chip Helper on [Releases](https://github.com/dbfoxtw/probably-stolen-mods/releases) (tagged `printer-chip-helper-v…`), or from [Nexus Mods](https://www.nexusmods.com/probablystolen/mods/1782).
2. Close the game and **extract the `dbfoxtw.printer-chip-helper` folder from the zip into the `Mods` folder in the game folder** (you should get `Mods\dbfoxtw.printer-chip-helper\manifest.xml`).
3. Start the game, activate "Printer Chip Helper" on the Mods screen of the main menu, and restart the game.
4. Load your save and hover over a 3D Printer Chip; its tooltip gets a "Product: …" section.

To update the mod: close the game, delete the old `Mods\dbfoxtw.printer-chip-helper` folder, and repeat step 2 (files left from an old version can stop the game from activating the mod).

### Uninstall

Close the game and delete `Mods\dbfoxtw.printer-chip-helper` in the game folder (or deactivate it on the Mods screen; unsubscribe if you got it from the Workshop). The settings are in `ModConfigs\dbfoxtw.printer-chip-helper.json` in the save folder (`%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen`); delete it too for a clean removal.

### Saves

**This mod never reads or writes your save files.** Its settings use the game's official mod settings, stored in the file above. Activate, Delete and scanning in the menu are still done by the game itself, with the same results as in the game's own window.

### Building from source (developers)

Players don't need this; see Install above.

You need Windows, Python 3.10+ (standard library only), .NET SDK 8+, and the full release of the game (the build references the game's `Probably Stolen_Data\Managed`, read-only).

The source is in the `mods/printer-chip-helper` folder of the combined repo [dbfoxtw/probably-stolen-mods](https://github.com/dbfoxtw/probably-stolen-mods): `git clone https://github.com/dbfoxtw/probably-stolen-mods.git`, then run the commands below in `mods\printer-chip-helper`.

1. Close the game and run `install.bat`: it builds the mod and installs it into the game's `Mods\dbfoxtw.printer-chip-helper\` (the first time, activate it on the Mods screen and restart the game). `uninstall.bat` removes it.
   - If the game isn't in Steam's default location, add `--game "game folder"`.
   - Debug mode: add `--debug`, and `Player.log` in the save folder records which product each tooltip was built for (count, price, printer quality), how many rows the menu opened with, and what was cached.
2. Build only: `python tools/install.py build`; package the zip for players: `python tools/install.py package` (the top level of the zip is the `dbfoxtw.printer-chip-helper` folder; Nexus and the Steam Workshop use the same package).
3. Offline tests (product categories, sorting and search, printer-dependent numbers, ammo boxes and prices, and the translation files; no game needed): `dotnet run --project mod\verify -c Release`.

### License

The code of this mod (the `mods/printer-chip-helper` folder) is released under the [MIT License](LICENSE).

The game's text, names and assets belong to Questing Goose Studio and are not covered by the license. Harmony (MIT) comes with the game and is not distributed with this mod.
