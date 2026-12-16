# Probably Stolen 壓塊提示 mod（Compactor Tooltip）

*Probably Stolen* 的 mod：拿著廢料壓塊機、零件整理器或繞線器指著材料時，滑鼠旁的提示多寫工具裡的壓塊裝到多少。

對應遊戲版本：正式版 1.0（VERSION 101-REV5，也支援 beta 分支的 101-REV6）

下載：[Steam 工作坊](https://steamcommunity.com/sharedfiles/filedetails/?id=3854994233)、[Nexus Mods](https://www.nexusmods.com/probablystolen/mods/1736)，或 GitHub 的 [Releases](https://github.com/dbfoxtw/probably-stolen-mods/releases)（找標題是 Compactor Tooltip 的最新版，標記 `compactor-tooltip-v…`）。版本紀錄見 [CHANGELOG.md](CHANGELOG.md)。

程式由 Claude 撰寫、GPT 審查，功能設計與實機測試由作者進行。如果有任何 bug 歡迎回報（[Issues](https://github.com/dbfoxtw/probably-stolen-mods/issues)，或 [Nexus 頁面](https://www.nexusmods.com/probablystolen/mods/1736?tab=bugs)的 Bugs 分頁）。

> A mod for *Probably Stolen*: hold a Scrap Compactor, Parts Organizer or Wire Spooler over a material, and the hint next to the cursor also shows how full the tool's block is. See [English](#english) below.

## 功能

拿著三種工具指著材料時，滑鼠旁的提示下面多一行，寫下一個會放進去的那塊，例如「垃圾：12/20」；沒有空位時用橘字寫「垃圾：沒有空位」。

沒有設定，裝了就有；不想要就在 Mods 畫面停用。

## 語言

「沒有空位」的文字跟著遊戲語言：英文、簡中（有裝[繁中 mod](https://www.nexusmods.com/probablystolen/mods/280) 時是繁中）、俄文、德文、日文、法文、西班牙文、波蘭文，其他語言是英文。數量那行用遊戲自己的文字。

## 安裝

不需要任何權限，啟用時不會跳出權限確認。

**從 Steam 工作坊**：在[工作坊頁面](https://steamcommunity.com/sharedfiles/filedetails/?id=3854994233)訂閱，開遊戲後在主選單的「Mods」（模組）畫面啟用「Compactor Tooltip」、照提示重開遊戲。更新由 Steam 自動處理。

**手動安裝（Nexus 或 GitHub 的壓縮檔）**：

**找到遊戲資料夾**：Steam 遊戲庫 → 在 Probably Stolen 上按右鍵 → 管理 → 瀏覽本機檔案。開啟的資料夾裡有 `Probably Stolen.exe`，以下說的「遊戲資料夾」都是這裡。

1. 從 [Releases](https://github.com/dbfoxtw/probably-stolen-mods/releases) 找標題是 Compactor Tooltip 的最新版（標記 `compactor-tooltip-v…`），下載 Assets 底下的 `ProbablyStolen-CompactorTooltip-<版本>.zip`，或到 [Nexus Mods](https://www.nexusmods.com/probablystolen/mods/1736) 下載。
2. 關閉遊戲，把壓縮檔裡的 `dbfoxtw.compactor-tooltip` 資料夾**解壓縮到遊戲資料夾的 `Mods` 資料夾裡**（解壓後是 `Mods\dbfoxtw.compactor-tooltip\manifest.xml`）。
3. 開遊戲，在主選單的「Mods」（模組）畫面啟用「Compactor Tooltip」，再重開遊戲。
4. 讀檔進到店鋪畫面，拖著廢料壓塊機移到垃圾上，提示下面多一行「垃圾：…/20」。

更新 mod 時：關閉遊戲，刪掉舊的 `Mods\dbfoxtw.compactor-tooltip` 資料夾，再重做第 2 步（舊版留下的檔可能讓遊戲不能啟用 mod）。

## 移除

關閉遊戲，刪除遊戲資料夾裡的 `Mods\dbfoxtw.compactor-tooltip` 資料夾（或在 Mods 畫面停用；從工作坊訂閱的就取消訂閱）。這個 mod 沒有設定、也不另外存檔案，不會留下別的東西。

## 存檔

**這個 mod 不讀寫遊戲的存檔檔案**，也不另外存資料。

## 從原始碼建置（開發者）

一般玩家請看上面的「安裝」，不需要建置。

需要 Windows、Python 3.10 以上（只用標準函式庫）、.NET SDK 8 以上，以及正式版的遊戲（編譯時參考遊戲的 `Probably Stolen_Data\Managed`，只讀；要 VERSION 101 以後，三種工具是 101 才有的）。

原始碼在合併的 repo [dbfoxtw/probably-stolen-mods](https://github.com/dbfoxtw/probably-stolen-mods) 的 `mods/compactor-tooltip` 資料夾：先 `git clone https://github.com/dbfoxtw/probably-stolen-mods.git`，以下的指令都在 `mods\compactor-tooltip` 資料夾裡執行。

1. 關閉遊戲，執行 `install.bat`：建置後安裝到遊戲的 `Mods\dbfoxtw.compactor-tooltip\`（第一次要在 Mods 畫面啟用、重開遊戲）。移除用 `uninstall.bat`。
   - 遊戲不在 Steam 預設位置時，加上 `--game "遊戲資料夾"`。
   - 除錯模式：加上 `--debug`，存檔資料夾的 `Player.log` 會在提示的情況、各塊的數量、有沒有空位變了的時候記一行。
2. 只建置、不安裝：`python tools/install.py build`；打包玩家用的壓縮檔：`python tools/install.py package`（壓縮檔最上層是 `dbfoxtw.compactor-tooltip` 資料夾，Nexus 與 Steam 工作坊用同一包）。
3. 離線測試（挑哪一行、寫什麼的規則，語系檔，不需要遊戲）：`dotnet run --project mod\verify`。

## 授權

這個 mod（`mods/compactor-tooltip` 資料夾）的程式碼以 [MIT 授權](LICENSE)釋出。

遊戲的文字、名稱與素材，權利屬於 Questing Goose Studio，不在授權範圍內。Harmony（MIT）由遊戲提供，不隨本 mod 散布。

---

## English

A mod for *Probably Stolen*: hold a Scrap Compactor, Parts Organizer or Wire Spooler over a material, and the hint next to the cursor also shows how full the tool's block is.

Supported game version: full release 1.0 (VERSION 101-REV5; the 101-REV6 beta branch is also supported)

Download: [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3854994233), [Nexus Mods](https://www.nexusmods.com/probablystolen/mods/1736), or GitHub [Releases](https://github.com/dbfoxtw/probably-stolen-mods/releases) (look for the latest release titled Compactor Tooltip, tagged `compactor-tooltip-v…`). See [CHANGELOG.md](CHANGELOG.md) for the version history.

The code was written by Claude and reviewed by GPT; the feature design and in-game testing were done by the author. Bug reports are welcome ([Issues](https://github.com/dbfoxtw/probably-stolen-mods/issues), or the Bugs tab on the [Nexus page](https://www.nexusmods.com/probablystolen/mods/1736?tab=bugs)).

### Features

While you hold one of the three tools over a material, the hint next to the cursor gets one more line showing the block the next one goes into, such as "Junk: 12/20", or "Junk: no room" in orange when there's no room for more.

No settings: it works once installed. If you don't want it, deactivate it on the Mods screen.

### Language

The "no room" text follows the game language: English, Simplified Chinese (Traditional Chinese with the [Traditional Chinese Translation mod](https://www.nexusmods.com/probablystolen/mods/280)), Russian, German, Japanese, French, Spanish or Polish, English otherwise. The count line uses the game's own text.

### Install

This mod needs no capabilities, so there's no permission prompt when you activate it.

**From the Steam Workshop**: subscribe on the [Workshop page](https://steamcommunity.com/sharedfiles/filedetails/?id=3854994233), start the game, activate "Compactor Tooltip" on the Mods screen of the main menu, and restart as prompted. Steam keeps it up to date.

**Manual install (the zip from Nexus or GitHub)**:

**Find the game folder**: Steam library → right-click Probably Stolen → Manage → Browse local files. The folder that opens contains `Probably Stolen.exe`; that's the "game folder" below.

1. Download `ProbablyStolen-CompactorTooltip-<version>.zip` from the Assets of the latest release titled Compactor Tooltip on [Releases](https://github.com/dbfoxtw/probably-stolen-mods/releases) (tagged `compactor-tooltip-v…`), or from [Nexus Mods](https://www.nexusmods.com/probablystolen/mods/1736).
2. Close the game and **extract the `dbfoxtw.compactor-tooltip` folder from the zip into the `Mods` folder in the game folder** (you should get `Mods\dbfoxtw.compactor-tooltip\manifest.xml`).
3. Start the game, activate "Compactor Tooltip" on the Mods screen of the main menu, and restart the game.
4. Load your save and drag a Scrap Compactor onto some Junk; the hint gets one more line, "Junk: …/20".

To update the mod: close the game, delete the old `Mods\dbfoxtw.compactor-tooltip` folder, and repeat step 2 (files left from an old version can stop the game from activating the mod).

### Uninstall

Close the game and delete `Mods\dbfoxtw.compactor-tooltip` in the game folder (or deactivate it on the Mods screen; unsubscribe if you got it from the Workshop). This mod has no settings and stores no files of its own, so nothing else is left behind.

### Saves

**This mod never reads or writes your save files**, and it stores nothing else.

### Building from source (developers)

Players don't need this; see Install above.

You need Windows, Python 3.10+ (standard library only), .NET SDK 8+, and the full release of the game (the build references the game's `Probably Stolen_Data\Managed`, read-only; VERSION 101 or later, since the three tools were added in 101).

The source is in the `mods/compactor-tooltip` folder of the combined repo [dbfoxtw/probably-stolen-mods](https://github.com/dbfoxtw/probably-stolen-mods): `git clone https://github.com/dbfoxtw/probably-stolen-mods.git`, then run the commands below in `mods\compactor-tooltip`.

1. Close the game and run `install.bat`: it builds the mod and installs it into the game's `Mods\dbfoxtw.compactor-tooltip\` (the first time, activate it on the Mods screen and restart the game). `uninstall.bat` removes it.
   - If the game isn't in Steam's default location, add `--game "game folder"`.
   - Debug mode: add `--debug`, and `Player.log` in the save folder gets a line whenever the case, the block counts or whether there's room changes.
2. Build only: `python tools/install.py build`; package the zip for players: `python tools/install.py package` (the top level of the zip is the `dbfoxtw.compactor-tooltip` folder; Nexus and the Steam Workshop use the same package).
3. Offline tests (which line to show and what it says, and the translation files; no game needed): `dotnet run --project mod\verify`.

### License

The code of this mod (the `mods/compactor-tooltip` folder) is released under the [MIT License](LICENSE).

The game's text, names and assets belong to Questing Goose Studio and are not covered by the license. Harmony (MIT) comes with the game and is not distributed with this mod.
