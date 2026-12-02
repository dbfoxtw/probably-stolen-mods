# Probably Stolen 提示框延遲 mod（Tooltip Delay）

*Probably Stolen* 的 mod：滑鼠在同一個物品或物件上停一下（預設 0.5 秒）才顯示提示框，滑過裝滿東西的箱子時提示框不再閃個不停。另有兩個選用的按鍵：隱藏物品與物件的提示框、暫時關掉延遲。

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV16）

下載：[Steam 工作坊](https://steamcommunity.com/sharedfiles/filedetails/?id=3849176286)、[Nexus Mods](https://www.nexusmods.com/probablystolen/mods/1677)，或 GitHub 的 [Releases](https://github.com/dbfoxtw/probably-stolen-mods/releases)（找標題是 Tooltip Delay 的最新版，標記 `tooltip-delay-v…`）。版本紀錄見 [CHANGELOG.md](CHANGELOG.md)。

程式由 Claude 撰寫、GPT 審查，功能設計與實機測試由作者進行。如果有任何 bug 歡迎回報（[Issues](https://github.com/dbfoxtw/probably-stolen-mods/issues)，或 [Nexus 頁面](https://www.nexusmods.com/probablystolen/mods/1677?tab=bugs)的 Bugs 分頁）。

> A mod for *Probably Stolen*: tooltips wait until the mouse stays on the same item or object for a moment (0.5 seconds by default), so they stop flashing on and off as you move across full containers. Two optional keys hide item and object tooltips or turn the delay off for a while. See [English](#english) below.

## 功能

- **提示框延遲**：物品、機器、格子、視窗裡的按鈕，以及店裡的物件（例如睡袋、門、電腦、日曆），滑鼠在同一個東西上停一下才顯示提示框。
- **連續顯示**：已經有提示框時，提示框消失後 0.25 秒內直接移到另一個東西，改等「連續顯示的延遲」。預設和第一段一樣是 0.5 秒（每次都等一樣久），設成 0 就是立刻換。超過 0.25 秒才移到下一個，照樣等第一段。
- **兩個選用的按鍵**（預設不使用，在設定裡填）：
  - 隱藏／顯示提示框：按一下隱藏物品與物件的提示框，再按一下顯示。
  - 開關提示框延遲：按一下改成立刻顯示提示框，再按一下恢復延遲。
  - 按下時畫面上方中央會顯示一行字（例如「提示框延遲：開（0.5 秒）」），約 1.5 秒後淡出。
  - 切過的狀態不記：重開遊戲後回到顯示提示框、延遲開著。
  - 打字時（包括 F8 主控台、設定視窗的文字欄）、在選項裡設定按鍵時、儲物協調器正在挑選或錄快捷鍵時，按了不動作。
- 不會延遲、照樣立刻出現的：平板、ⓘ 說明、模組清單這類滑鼠移進去時才顯示一次的提示；用圖釘、料斗、儲物協調器挑選時的操作說明；拖曳、再點一次啟動、拿著物品要用在別的東西上時的提示。

## 設定

在主選單的「模組」畫面點 Tooltip Delay 的齒輪，改完按「套用」就生效，不用重開遊戲。設定存在存檔資料夾的 `ModConfigs\dbfoxtw.tooltip-delay.json`。

| 設定 | 預設 | 說明 |
|---|---|---|
| 延遲（秒） | 0.5 | 滑鼠在同一個東西上停多久才顯示提示框。0＝立刻顯示，和原版一樣。 |
| 連續顯示的延遲（秒） | 0.5 | 已經有提示框時，直接移到另一個東西要等多久。和上面一樣＝每次都等一樣久；0＝立刻換。 |
| 隱藏／顯示提示框的按鍵 | 空白（不使用） | |
| 開關提示框延遲的按鍵 | 空白（不使用） | |

- 兩個秒數的範圍是 0～2，超出的照 0、2 算。
- 按鍵的寫法：修飾鍵（Ctrl、Shift、Alt）加主要的鍵，用「+」連起來，例如 `Ctrl+H`、`F6`、`Ctrl+Shift+F1`；大小寫、修飾鍵的順序不拘。單一個數字是上排的數字（`3`），`Num3` 是小鍵盤。修飾鍵要完全一樣才動作：設 `Ctrl+H` 時單按 H、按 Ctrl+Shift+H 都不會動作。
- 下面這些不使用，存檔資料夾的 `Player.log` 會寫一行 `[Tooltip Delay]:` 開頭的警告：
  - 寫錯的鍵、滑鼠鍵、只有修飾鍵。
  - 和遊戲按鍵綁定撞到的鍵（照你在「選項 → 按鍵綁定」改過的算）。遊戲判斷自己的鍵不看 Ctrl、Shift，所以 `Ctrl+R` 也算撞到 R。遊戲固定使用的 Esc、T、小鍵盤數字，以及 Enter、空白鍵也算撞到。
  - 兩個設成同一個鍵時，「隱藏／顯示提示框的按鍵」有效、另一個不使用。
- 別的 mod 和儲物協調器的快捷鍵查不到。一個鍵同時做了別的事時，請換一個；`Ctrl+H` 這類組合鍵比較不容易撞到。

## 語言

設定視窗與提示訊息的文字跟著遊戲語言：英文、簡中（有裝[繁中 mod](https://www.nexusmods.com/probablystolen/mods/280) 時是繁中）、俄文、德文、日文、法文、西班牙文、波蘭文，其他語言是英文。設定視窗裡段落的標題固定是英文的「Tooltip Delay」。

## 安裝

不需要任何權限，啟用時不會跳出權限確認。

**從 Steam 工作坊**：在[工作坊頁面](https://steamcommunity.com/sharedfiles/filedetails/?id=3849176286)訂閱，開遊戲後在主選單的「Mods」（模組）畫面啟用「Tooltip Delay」、照提示重開遊戲。更新由 Steam 自動處理。

**手動安裝（Nexus 或 GitHub 的壓縮檔）**：

**找到遊戲資料夾**：Steam 遊戲庫 → 在 Probably Stolen 上按右鍵 → 管理 → 瀏覽本機檔案。開啟的資料夾裡有 `Probably Stolen.exe`，以下說的「遊戲資料夾」都是這裡。

1. 從 [Releases](https://github.com/dbfoxtw/probably-stolen-mods/releases) 找標題是 Tooltip Delay 的最新版（標記 `tooltip-delay-v…`），下載 Assets 底下的 `ProbablyStolen-TooltipDelay-<版本>.zip`，或到 [Nexus Mods](https://www.nexusmods.com/probablystolen/mods/1677) 下載。
2. 關閉遊戲，把壓縮檔裡的 `dbfoxtw.tooltip-delay` 資料夾**解壓縮到遊戲資料夾的 `Mods` 資料夾裡**（解壓後是 `Mods\dbfoxtw.tooltip-delay\manifest.xml`）。
3. 開遊戲，在主選單的「Mods」（模組）畫面啟用「Tooltip Delay」，再重開遊戲。
4. 讀檔進到店鋪畫面，把滑鼠移到物品上，提示框大約半秒後才出現。

更新 mod 時：關閉遊戲，刪掉舊的 `Mods\dbfoxtw.tooltip-delay` 資料夾，再重做第 2 步（舊版留下的檔可能讓遊戲不能啟用 mod）。設定會保留。

## 移除

關閉遊戲，刪除遊戲資料夾裡的 `Mods\dbfoxtw.tooltip-delay` 資料夾（或在 Mods 畫面停用；從工作坊訂閱的就取消訂閱）。要清乾淨的話，再刪掉存檔資料夾（`%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen`）裡的 `ModConfigs\dbfoxtw.tooltip-delay.json`。

## 存檔

**這個 mod 不讀寫遊戲的存檔檔案**，也不另外存資料：設定在上面說的 `ModConfigs` 裡，按鍵切過的狀態只在記憶體。

## 已知限制

- 底下的東西換了就重新等：滑鼠不動、捲動容器時，物品被疊合或被機器的產出換掉時，都算移到新的東西上。
- 拖曳放下、用完物品之後，滑鼠下的東西要重新等延遲。
- 停在同一個東西上時內容變了（例如電量），提示框照樣更新，不會重新等。

## 相容性

- [繁中 mod](https://www.nexusmods.com/probablystolen/mods/280)：有裝時設定與提示訊息用繁中。
- 在提示框裡加字的 mod（例如[交易所預覽](https://www.nexusmods.com/probablystolen/mods/509)的垃圾桶提示）照常能用，加的字跟著提示框一起出現。
- 會改變提示框顯示方式（出現的時機、位置）的 mod 沒有測試過。

## 從原始碼建置（開發者）

一般玩家請看上面的「安裝」，不需要建置。

需要 Windows、Python 3.10 以上（只用標準函式庫）、.NET SDK 8 以上，以及正式版的遊戲（編譯時參考遊戲的 `Probably Stolen_Data\Managed`，只讀）。

原始碼在合併的 repo [dbfoxtw/probably-stolen-mods](https://github.com/dbfoxtw/probably-stolen-mods) 的 `mods/tooltip-delay` 資料夾：先 `git clone https://github.com/dbfoxtw/probably-stolen-mods.git`，以下的指令都在 `mods\tooltip-delay` 資料夾裡執行。

1. 關閉遊戲，執行 `install.bat`：建置後安裝到遊戲的 `Mods\dbfoxtw.tooltip-delay\`（第一次要在 Mods 畫面啟用、重開遊戲）。移除用 `uninstall.bat`（設定保留）。
   - 遊戲不在 Steam 預設位置時，加上 `--game "遊戲資料夾"`。
   - 除錯模式：加上 `--debug`，存檔資料夾的 `Player.log` 會記下每次換目標（物品或店裡的物件）要等幾秒、是不是連續顯示，以及按鍵的動作。
2. 只建置、不安裝：`python tools/install.py build`；打包玩家用的壓縮檔：`python tools/install.py package`（壓縮檔最上層是 `dbfoxtw.tooltip-delay` 資料夾，Nexus 與 Steam 工作坊用同一包）。
3. 離線測試（等多久的規則、按鍵的寫法與比對、提示訊息的秒數、語系檔，不需要遊戲）：`dotnet run --project mod\verify`。

## 感謝

感謝 Nexus 的 Ivarov 提供點子。

## 授權

這個 mod（`mods/tooltip-delay` 資料夾）的程式碼以 [MIT 授權](LICENSE)釋出。

遊戲的文字、名稱與素材，權利屬於 Questing Goose Studio，不在授權範圍內。Harmony（MIT）由遊戲提供，不隨本 mod 散布。

## English

A mod for *Probably Stolen*: tooltips wait until the mouse stays on the same item or object for a moment (0.5 seconds by default), so they stop flashing on and off as you move across full containers. Two optional keys hide item and object tooltips or turn the delay off for a while. Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV16 beta). Get it from the [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3849176286), [Nexus Mods](https://www.nexusmods.com/probablystolen/mods/1677) or the GitHub [Releases](https://github.com/dbfoxtw/probably-stolen-mods/releases) (look for the latest release titled Tooltip Delay, tagged `tooltip-delay-v…`).

The code was written by Claude and reviewed by GPT; the feature design and in-game testing were done by the author. Bug reports are welcome, via [Issues](https://github.com/dbfoxtw/probably-stolen-mods/issues) or the Bugs tab on the [Nexus page](https://www.nexusmods.com/probablystolen/mods/1677?tab=bugs).

**Features**

- **Tooltip delay**: items, machines, slots and window buttons, and objects in your shop such as the Sleeping Bag, the door, the computer or the calendar, show their tooltip only after the mouse rests on the same thing for a moment.
- **Next tooltip delay**: once a tooltip is showing, moving straight onto another item or object within 0.25 seconds of it disappearing uses "Next tooltip delay" instead. It's 0.5 seconds by default, the same as the first delay (so every wait is the same); set it to 0 to switch right away. Moving on later than 0.25 seconds uses the first delay again.
- **Two optional keys** (not set by default; fill them in the settings):
  - Hide/show tooltips: press to hide item and object tooltips; press again to show them.
  - Tooltip delay on/off: press to show tooltips right away; press again to bring the delay back.
  - A line of text at the top center of the screen (such as "Tooltip delay: on (0.5 s)") shows what the key did and fades out after about 1.5 seconds.
  - Nothing is remembered: after restarting the game, tooltips show and the delay is on.
  - The keys do nothing while you're typing (including the F8 console and the text fields in the settings), while you're setting a key in Options, or while the Storage Coordinator is picking items or recording a hotkey.
- Not delayed, still shown right away: tooltips that show once when the mouse enters, like the tablet, the ⓘ icons and the mod list; instructions while pinning, setting up a hopper or picking for the Storage Coordinator; hints while dragging, clicking again to activate, or using an item on something else.

**Settings**

Click Tooltip Delay's gear on the Mods screen of the main menu; changes take effect when you click Apply, no restart needed. They're stored in `ModConfigs\dbfoxtw.tooltip-delay.json` in the save folder.

| Setting | Default | What it does |
|---|---|---|
| Delay (seconds) | 0.5 | How long the mouse has to stay on the same thing before its tooltip appears. 0 shows tooltips right away, like the base game. |
| Next tooltip delay (seconds) | 0.5 | Once a tooltip is showing, how long to wait when moving straight onto another thing. The same as above waits the same every time; 0 switches right away. |
| Hide/show tooltips key | empty (not used) | |
| Tooltip delay on/off key | empty (not used) | |

- Both delays range from 0 to 2; values outside are treated as 0 or 2.
- Writing keys: modifiers (Ctrl, Shift, Alt) plus the main key, joined with "+", such as `Ctrl+H`, `F6` or `Ctrl+Shift+F1`; case and modifier order don't matter. A single digit is the top-row digit (`3`); `Num3` is the numpad. The modifiers must match exactly: with `Ctrl+H`, pressing H alone or Ctrl+Shift+H does nothing.
- These aren't used, with a warning starting with `[Tooltip Delay]:` in `Player.log` in the save folder:
  - A key written wrong, a mouse button, or only modifiers.
  - A key that clashes with the game's Key Bindings (as you set them in Options). The game checks its own keys without looking at Ctrl or Shift, so `Ctrl+R` clashes with R. Esc, T and the numpad digits, which the game always uses, and Enter and Space clash too.
  - If both are set to the same key, Hide/show tooltips key works and the other isn't used.
- Keys used by other mods or by Storage Coordinator presets can't be checked. If a key also does something else, pick another one; key combinations like `Ctrl+H` clash less often.

**Language**: the settings and messages follow the game language: English, Simplified Chinese, Russian, German, Japanese, French, Spanish or Polish, English otherwise. The section title in the settings window is always the English "Tooltip Delay".

**Install**

This mod needs no capabilities (no permission prompt when you activate it).

- From the Steam Workshop: subscribe on the [Workshop page](https://steamcommunity.com/sharedfiles/filedetails/?id=3849176286), start the game, activate "Tooltip Delay" on the Mods screen of the main menu, and restart as prompted. Steam handles updates.
- Manually (the zip from Nexus or GitHub): find the game folder (Steam library → right-click Probably Stolen → Manage → Browse local files; it contains `Probably Stolen.exe`).
  1. Download `ProbablyStolen-TooltipDelay-<version>.zip` from the latest release titled Tooltip Delay on the [Releases](https://github.com/dbfoxtw/probably-stolen-mods/releases) page (tagged `tooltip-delay-v…`), or from [Nexus Mods](https://www.nexusmods.com/probablystolen/mods/1677).
  2. Close the game and extract the `dbfoxtw.tooltip-delay` folder into the `Mods` folder in the game folder (you should get `Mods\dbfoxtw.tooltip-delay\manifest.xml`).
  3. Start the game, activate "Tooltip Delay" on the Mods screen of the main menu, and restart the game.
  4. Load your save and move the mouse onto an item; its tooltip appears after about half a second.

To update: close the game, delete the old `Mods\dbfoxtw.tooltip-delay` folder, and repeat step 2 (files left from an old version can stop the game from activating the mod). Your settings are kept.

**Uninstall**: close the game and delete `Mods\dbfoxtw.tooltip-delay` in the game folder (or deactivate it on the Mods screen; unsubscribe if you got it from the Workshop). To clean up completely, also delete `ModConfigs\dbfoxtw.tooltip-delay.json` in the save folder (`%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen`).

**Saves**: your save files are never read or written, and the mod stores nothing else: the settings are in `ModConfigs` above, and what the keys switched lives only in memory.

**Known limitations**

- When the thing under the mouse changes, the wait starts over: scrolling a container with the mouse still, or an item being stacked or replaced by a machine's output, counts as moving onto a new thing.
- After dropping a dragged item or using an item, the thing under the mouse waits for the delay again.
- If what you're resting on changes (such as its charge), the tooltip updates as usual without waiting again.

**Compatibility**

- Mods that add text to tooltips (such as the trash can note of [Exchange Preview](https://www.nexusmods.com/probablystolen/mods/509)) work as usual; their text shows up when the tooltip does.
- Mods that change how tooltips are shown (when or where they appear) haven't been tested.

**Building from source (developers)**: you need Windows, Python 3.10+ (standard library only), the .NET SDK 8+ and the full release of the game (the build references `Probably Stolen_Data\Managed`, read-only). Clone [dbfoxtw/probably-stolen-mods](https://github.com/dbfoxtw/probably-stolen-mods) and run these in `mods\tooltip-delay`: close the game and run `install.bat` (builds and installs to `Mods\dbfoxtw.tooltip-delay\`; add `--game "game folder"` if the game isn't in Steam's default location, and `--debug` to log every wait and key press to `Player.log`); `uninstall.bat` removes it (settings are kept). Build only: `python tools/install.py build`; player zip: `python tools/install.py package`; offline tests (the wait rules, key parsing and matching, the seconds in the message, the language files; no game needed): `dotnet run --project mod\verify`.

**Thanks** to Ivarov on Nexus for the idea.

**License**: the code of this mod (the `mods/tooltip-delay` folder) is released under the [MIT License](LICENSE). The game's text, names and assets belong to Questing Goose Studio and aren't covered by it. Harmony (MIT) comes with the game and isn't distributed with this mod.
