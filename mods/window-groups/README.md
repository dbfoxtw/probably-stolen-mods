# Probably Stolen 視窗群組 mod（Window Groups）

*Probably Stolen* 的 mod：把店裡開著的箱子、機器視窗和它們的位置存成群組，之後按一個鍵就全部叫回來、排回原位；也可以打開群組清單，點名字叫出。最多 20 組。

對應遊戲版本：正式版 1.0（VERSION 101-REV5）

下載：[Steam 工作坊](https://steamcommunity.com/sharedfiles/filedetails/?id=3829576864)、[Nexus Mods](https://www.nexusmods.com/probablystolen/mods/804)，或 GitHub 的 [Releases](https://github.com/dbfoxtw/probably-stolen-mods/releases)（找標題是 Window Groups 的最新版，標記 `window-groups-v…`）。版本紀錄見 [CHANGELOG.md](CHANGELOG.md)。

程式由 Claude 撰寫、GPT 審查，功能設計與實機測試由作者進行。如果有任何 bug 歡迎回報（[Issues](https://github.com/dbfoxtw/probably-stolen-mods/issues)，或 [Nexus 頁面](https://www.nexusmods.com/probablystolen/mods/804?tab=bugs)的 Bugs 分頁）。

> A mod for *Probably Stolen*: save the container and machine windows you have open, and where they are, as a group; press one key to bring them all back in place. Up to 20 groups. See [English](#english) below.

## 功能

- **儲存（預設 Ctrl+Shift+1～9）**：把店裡現在開著的箱子、機器視窗存成那一組，記下每個視窗的位置與上下順序。畫面上方正中會出現「視窗群組 1 已儲存（5 個視窗）」，約 2 秒後淡出。
  - 算進去的：箱子、機器、背包，以及垃圾桶、檔案箱、卡帶播放器這類店裡固定的設施。日曆、平板、文件這類紙張面板，和對話選項、右鍵選單不算。
  - 不是自己店裡的東西（例如客人的箱子）不存。
  - 沒開任何箱子、機器視窗時按儲存＝清空那一組。
- **叫出（預設 Ctrl+1～9）**：把這一組的視窗開在存的位置，上下順序也和存的時候一樣。設定「關掉其他視窗」開著（預設）時，會先關掉不在這一組的箱子、機器視窗（和按 ESC 關的一樣，不動裡面的東西；紙張面板不動）；沒開時其他視窗留著，配「再按一次」的全開就關，就是每組各自開關。
  - **同一組再按一次**（設定「再按一次」，2.1.0 起預設是「全開就關」）：
    - 全開就關（Close if all open，預設）：這組找得到、打得開的視窗都開著，就關掉這組的視窗，不管位置有沒有動；多開的別的視窗留著。少了任何一個就照常叫出（補開、排好）。和遊戲的儲物協調器同一個判斷。
    - 沒動才關（Close if unmoved）：都開著、而且上次叫出之後都沒移動過才關；動過的話先排回原位，再按一次才關。拖動一點點不算動過；這次開遊戲還沒叫出、也還沒儲存過這組（或讀檔之後）算動過，第一次按會先照常叫出。
    - 重新排好（Rearrange，2.0.0 以前的做法）：每次都排回原位：移動過的歸位、被關掉的補開；「關掉其他視窗」開著時，多開的也關掉。
    - 關掉時不跳提示。一鍵關窗鎖住的視窗預設也一起關（設定「也關鎖住的」可以改成留著）。
  - 放在別的箱子裡的箱子直接打開，不用先開外層。
  - 一次開好幾個視窗只響一次開啟音效。叫出成功時不跳提示，視窗排好就是結果。
  - **拖著物品時也能叫出**：拖著物品（或選好的一組物品）時按另一組的鍵，第 2 組打開（「關掉其他視窗」開著時第 1 組關掉），直接放進去。
- **群組清單（預設 Ctrl+0，2.3.0 起）**：在滑鼠旁邊打開一個小視窗（遊戲機器視窗的樣式），列出存過的群組：編號鈕、名字、叫出的鍵（沒設鍵的寫「—」）、視窗數，以及「改名」「刪除」。還沒存過的組不列。
  - **點名字＝按那組的叫出鍵**（含「再按一次」）。清單留著，可以接著點別組；滑鼠停在名字上會列出這組的視窗。
  - **換編號（2.7.0 起）**：點每列最前面的編號鈕，列出 1～20：每項寫編號、那個編號的叫出鍵、名字（沒存過的寫「（空）」），目前這組標成淡黃。選有組的編號＝兩組對調，選空的＝搬過去、原本的編號空出來，選目前的編號＝不動。跟著換的是視窗、位置、記的分頁和名字，設定的按鍵不動：把一組換到 1 以後，按 Ctrl+1 叫出的就是它；沒取名的組，名字跟著新編號（「群組 4」搬到 3 就是「群組 3」）。不確認、不跳提示，選錯了再選回去。選單開著時按 Esc 或點選單外面，只收起選單。
  - **改名**：點「改名」後直接打字，最多 16 字，按 Enter 或「確定」存起來，Esc 取消；改到一半點了別的地方也會存。清空名字＝沒有名字。有名字時提示也會帶名字，例如「視窗群組 2「倉庫」已儲存（5 個視窗）」。重新儲存同一組時名字保留，清空那組時名字一起清掉。
  - **刪除**：點兩次確認（第一次變成「確定?」，滑鼠移開就取消），和沒開視窗時按儲存一樣清空那組。
  - 按住標題列可以拖到別處；下次打開照樣開在滑鼠旁邊。
  - 點清單外面不會關。點了箱子視窗、它蓋過清單時，點清單露出來的地方就回到最上面；整個被蓋住時按清單的鍵（設定「清單再按一次」：Close 先關再按一次重開，Move to mouse 直接移過來）。
  - 關掉：右上角的 ×、再按一次清單的鍵（Close 時）、Esc。Esc 照遊戲的順序：有選取、拖曳時先取消它們，再按才輪到關最上面的視窗，清單在最上面才關清單；改名時按 Esc 只取消改名。打開暫停選單、選項、結算畫面時清單也會關。
  - 拖著物品、固定模式、儲物協調器或料斗正在挑選物品時開不了。清單開著時進入這些模式，清單留著，但點名字不會叫出（和按叫出鍵一樣）、編號鈕不開選單（開著的選單會收起來），滑鼠停在名字、編號鈕上也不顯示提示框，只留遊戲自己的說明；改名、刪除照常。
- **找不到、打不開的**：賣掉、丟掉或帶出門的箱子這次跳過，但留在群組裡，之後帶回店裡下次叫出又會出現；暫時打不開的（例如上鎖的）也會跳過。提示「視窗群組 1：1 個找不到」或「1 個打不開」。全部都開不了時什麼都不動，開著的視窗不會被關掉。
- **空的群組**（沒存過或清空了）：只提示「視窗群組 3 是空的」，什麼都不動。
- **什麼時候不動作**：不在店裡（交通地圖開著、出門時）、在輸入框打字時（遊戲的或其他 mod 的）、拖著面板、拉框選取物品時、暫停選單或選項開著、在選項裡設定按鍵時、結算畫面、固定模式、儲物協調器或料斗正在挑選物品時。
  - 拖著物品或一組物品時只能叫出，不能儲存。
  - 選好一組物品、放開滑鼠以後，叫出與儲存照常；被選的物品所在的視窗被關掉時，選取照樣留著。
- **數字鍵**：遊戲的數字鍵 1～9 是工具箱的快捷鍵（拿起工具箱第 N 格的工具），O 是顯示或隱藏操作提示，這兩個都不看 Ctrl、Shift。群組的鍵按下時這兩個會讓開（在遊戲選項改過鍵也一樣），按 Ctrl+1 不會同時拿起工具；Shift+1、Ctrl+Alt+1 這類沒設的組合照原版。

畫面上的提示是這個 mod 加的，開頭都是「視窗群組」，不是遊戲本身的訊息；有問題請回報給本 mod，不要回報給遊戲開發者。

## 設定

在遊戲主選單的「Mods」（模組）畫面打開這個 mod 的設定：最上面是六個設定（第一張表：關掉其他視窗是 2.6.0 加的，接著三個是 2.1.0 加的，群組清單、清單再按一次是 2.3.0 加的），接著 20 組各有「叫出」「儲存」兩欄，共 40 欄，每欄旁邊的 i 有說明。按套用就生效，不用重開遊戲；「恢復預設設定」回到下表的預設。設定存在存檔資料夾（`%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen`）的 `ModConfigs\dbfoxtw.window-groups.json`。

| 設定 | 預設 | 內容 |
|---|---|---|
| 關掉其他視窗（`CloseOthers`） | 開 | 叫出一組時，先關掉不在這組的箱子、機器視窗（見上面「叫出」）。關掉這個設定時只開這組，其他視窗留著；配「再按一次」的 Close if all open，就是每組各自開關 |
| 再按一次（`RecallAgain`） | Close if all open | 同一組再按一次叫出鍵時怎麼做，下拉選單三選一：Close if all open＝全開就關、Close if unmoved＝沒動才關、Rearrange＝重新排好（見上面「叫出」）。選項只有英文（遊戲的下拉選單不能換語言），說明欄有中文對照 |
| 也關鎖住的（`CloseLockedToo`） | 開 | 再按一次關掉這組時，一鍵關窗鎖住的視窗也關；關掉這個設定時，鎖住的留著。只有「再按一次」是 Close if all open 或 Close if unmoved 時有作用；沒裝一鍵關窗時沒有作用 |
| 也記儲物分頁（`RememberTabs`） | 開 | 儲存時也記下每個視窗裡選的分頁（儲藏區擴建套件加的儲物分頁，以及視窗裡其他的分頁），叫出時切回去。只對開著這個設定時儲存的群組有作用；其他的照遊戲記的分頁打開（那個箱子上次關掉時的那一頁）。關掉這個設定時，連已經記的分頁也不套用 |
| 群組清單（`GroupList`） | `Ctrl+0` | 打開群組清單的鍵（見上面「群組清單」），寫法和群組的鍵一樣，留空＝不使用。和某一組的鍵相同時清單優先，那一組的鍵沒有作用 |
| 清單再按一次（`ListAgain`） | Close | 清單開著時再按一次清單的鍵怎麼做，下拉選單二選一：Close＝關掉清單、Move to mouse＝不關，把清單移到滑鼠旁邊（被箱子蓋住時也回到最上面）。選項只有英文 |

| 群組 | 叫出（`GroupNRecall`） | 儲存（`GroupNSave`） |
|---|---|---|
| 1～9 | `Ctrl+1`～`Ctrl+9` | `Ctrl+Shift+1`～`Ctrl+Shift+9` |
| 10～20 | 空白（不使用） | 空白（不使用） |

- **寫法**：修飾鍵（`Ctrl`、`Shift`、`Alt`）加主要的鍵，用 `+` 連起來，大小寫不拘，例如 `Ctrl+3`、`F5`、`Ctrl+Shift+3`、`Shift+F5`。主要的鍵用 Unity 的 KeyCode 名稱（`F1`、`Z`、`Keypad3`…），單寫一個數字 `3` 是鍵盤上排的 3。留空＝不使用。滑鼠側鍵也可以（2.7.0 起），名稱照遊戲「按鍵綁定」的寫法：`Mouse4`、`Mouse5`（例如 `Mouse4`、`Ctrl+Mouse5`）。左鍵、右鍵、中鍵不行。
- **修飾鍵要完全一樣才算**：設了 `Ctrl+3`，按 Ctrl+Shift+3 不會觸發它。左右兩邊的 Ctrl、Shift、Alt 都可以。
- 寫錯的那一欄當成沒填；同一個鍵設給兩個動作時只有前面那個有效（順序是群組清單、群組 1 叫出、群組 1 儲存、群組 2 叫出…）；設成遊戲自己也用的鍵（遊戲選項「按鍵綁定」裡的鍵，例如 Delete、P、K、空白鍵，以及 Esc、T、小鍵盤數字）照樣能用，但遊戲的功能也會一起動作。這三種情況都會在存檔資料夾的 `Player.log` 留警告（開頭是 `[Window Groups]:`）。
- 單設一個數字鍵（例如 `3`）時，群組優先，工具箱那一格的快捷鍵就不能用了。
- Demo 版在 `MelonPreferences.cfg` 的設定不會搬過來，正式版第一次用時是預設值。

**實機測過的按鍵**：預設的 Ctrl+1～9／Ctrl+Shift+1～9、群組清單的 Ctrl+0、滑鼠側鍵（Mouse4、Ctrl+Mouse4、Ctrl+Mouse5），和下面的 F1～F11（群組 1～11）。其他按鍵與群組 12～20 沒有實機測過，請自行測試。有些組合鍵可能在進到遊戲之前就被別的程式攔走（作者的電腦上 Ctrl+Shift+0 就完全沒有反應），**按了沒反應就換一個鍵**。F12 是 Steam 的截圖鍵，不建議用。

**改用 F1～F11**（F1～F11 叫出、Shift+F1～F11 儲存，共 11 組）：在設定視窗一欄一欄改也可以，或直接換掉設定檔：

1. 關掉遊戲。
2. 在檔案總管的網址列貼上 `%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModConfigs`，用記事本打開 `dbfoxtw.window-groups.json`（裝好 mod、開過一次遊戲後就有）。
3. 整個檔換成下面這段，存檔後再開遊戲。

```json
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
```

- 這段只寫了群組 1～11；群組 12～20 回到預設（空白），開遊戲時 mod 會把它們補回檔案裡。
- 整份換掉後，最上面六個設定（關掉其他視窗、再按一次、也關鎖住的、也記儲物分頁、群組清單、清單再按一次）也回到預設。
- **遊戲開著時改這個檔沒有用**：遊戲只在開遊戲時讀一次，之後在設定視窗按套用，還會把你改的蓋掉。
- 格式寫壞了（例如少了逗號或引號）的話，整份都會用預設值，開遊戲時檔案也會被蓋回預設。改之前可以先複製一份備份。
- 要回到預設：在設定視窗按「恢復預設設定」。

## 語言

提示、群組清單與設定視窗的文字跟著遊戲語言：英文、簡中（有裝[繁中 mod](https://www.nexusmods.com/probablystolen/mods/280) 時是繁中）、俄文、德文、日文、法文、西班牙文、波蘭文，其他語言是英文。設定視窗裡段落的標題固定是英文的「Window Groups」。

## 安裝

不需要任何權限，啟用時不會跳出權限確認。

**從 Steam 工作坊**：在[工作坊頁面](https://steamcommunity.com/sharedfiles/filedetails/?id=3829576864)訂閱，開遊戲後在主選單的「Mods」（模組）畫面啟用「Window Groups」、照提示重開遊戲。更新由 Steam 自動處理。

**手動安裝（Nexus 或 GitHub 的壓縮檔）**：

**找到遊戲資料夾**：Steam 遊戲庫 → 在 Probably Stolen 上按右鍵 → 管理 → 瀏覽本機檔案。開啟的資料夾裡有 `Probably Stolen.exe`，以下說的「遊戲資料夾」都是這裡。

1. 從 [Releases](https://github.com/dbfoxtw/probably-stolen-mods/releases) 找標題是 Window Groups 的最新版（標記 `window-groups-v…`），下載 Assets 底下的 `ProbablyStolen-WindowGroups-<版本>.zip`，或到 [Nexus Mods](https://www.nexusmods.com/probablystolen/mods/804) 下載。
2. 關閉遊戲，把壓縮檔裡的 `dbfoxtw.window-groups` 資料夾**解壓縮到遊戲資料夾的 `Mods` 資料夾裡**（解壓後是 `Mods\dbfoxtw.window-groups\manifest.xml`）。
3. 開遊戲，在主選單的「Mods」（模組）畫面啟用「Window Groups」，再重開遊戲。
4. 讀檔進到店鋪畫面，開幾個箱子排好，按 Ctrl+Shift+1 存起來；把它們關掉後按 Ctrl+1 叫回來。

更新 mod 時：關閉遊戲，刪掉舊的 `Mods\dbfoxtw.window-groups` 資料夾，再重做第 2 步（舊版留下的檔可能讓遊戲不能啟用 mod）。存的群組與設定都會保留。

Demo 版（v1.0.1 以前，MelonLoader）在正式版不能用。

## 移除

關閉遊戲，刪除遊戲資料夾裡的 `Mods\dbfoxtw.window-groups` 資料夾（或在 Mods 畫面停用；從工作坊訂閱的就取消訂閱）。要清乾淨的話，再刪掉存檔資料夾（`%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen`）裡的 `ModConfigs\dbfoxtw.window-groups.json` 與 `ModData\dbfoxtw_window-groups` 資料夾（存的群組）。

## 存檔

**這個 mod 不讀寫遊戲的存檔檔案**。群組（連同名字）存在存檔資料夾的 `ModData\dbfoxtw_window-groups\slot_<存檔編號>.json`，每個存檔各一套；同一個存檔位置開新遊戲，群組就整份重來。這份資料不會跟著 Steam 雲端同步，換了電腦要重新存群組。Demo 版在 `UserData\WindowGroups\` 的群組不會搬過來（Demo 的存檔和正式版不同）。

不過遊戲本身會記住每個箱子視窗最後的位置（存在存檔裡）：群組叫出來的視窗被關掉時，遊戲照原本的方式記下那時的位置，之後一般雙擊打開也會開在那裡，和你自己拖過視窗一樣。mod 不碰這份資料。

## 已知限制

- 只記位置，不記視窗大小。
- 視窗裡的分頁（例如儲藏區擴建套件加的儲物分頁）只有設定「也記儲物分頁」開著時存的群組才記；沒記的叫出時開在那個箱子上次關掉時的分頁，和雙擊打開一樣。這個設定 2.5.0 起新裝的預設開，以前就裝了的照原本的設定（原本預設關）。
- 「沒動才關」比的位置只記在這次開遊戲的記憶體裡：重開遊戲、讀檔之後，第一次再按會先照常叫出，再按一次才關。
- 遊戲同時最多開 25 個可以移動的視窗，超過時會關掉最舊的，沒有提示。叫出一組後超過的話，mod 先關掉不在這組、最早打開的視窗（一鍵關窗鎖住的不關），這組的視窗都留著。「關掉其他視窗」開著時，群組本身不會超過（叫出時先關掉不在群組的），但加上一鍵關窗鎖住、留著的視窗還是超過的話，遊戲會關掉這組裡最早打開的那個。
- 拖著視窗的標題列時按鍵沒有擋：拖到一半的視窗可能被移回去或關掉，不會壞東西。
- 拖著物品的途中把物品原本所在的視窗關掉再打開（例如「關掉其他視窗」開著時拖著按第 2 組、再按回第 1 組），拖著的物品圖案會消失、只剩選取的框，照樣放得下。遊戲的儲物協調器也是這樣。
- 群組清單：
  - Esc 看的是誰最後被打開或點到，不是畫面上誰在上面（遊戲自己的視窗也是這樣）。點一個箱子時遊戲會把開著的箱子全部升到清單上面，這時畫在清單上面的箱子不一定比清單「新」，Esc 可能先關清單。
  - 固定模式中按 Esc 退出時，清單在最上面的話會一起關（遊戲最上面的箱子也會一起關）；用 P 或右鍵退出就留著。被清單蓋住的物品要先把清單拖開，才釘得到、挑得到。
  - 超過 12 組時清單改成可以捲動（13～20 組預設沒有鍵，沒有實機測過）。
  - 名字照字面顯示；名字裡的反斜線（例如 `\n`）在滑鼠停在名字上的提示框裡會被遊戲當成換行這類控制字元。

## 相容性

- [繁中 mod](https://www.nexusmods.com/probablystolen/mods/280)：有裝時提示與設定視窗用繁中。
- [一鍵關窗（Close All Windows）](https://www.nexusmods.com/probablystolen/mods/720)：叫出群組時，用它的鎖頭鎖住的視窗不會被關；群組叫出來的視窗一樣有鎖頭。要一鍵關窗 2.0.0 以上。「再按一次」關掉這組時，預設鎖住的也一起關（設定「也關鎖住的」）。一鍵關窗的「顯示鎖頭」關掉時（一鍵關窗 2.1.0 起），叫出與再按一次關掉都當作沒有鎖。一鍵關窗的設定「關閉其他所有能用Esc關閉的」打開時，按它的鍵也會關掉群組清單；群組清單在最上面、上面只有鎖住的箱子時，Esc 照樣關清單（鎖住的跳過）。
- **儲物協調器**（遊戲的物品）：它每一組的快捷鍵是單一個鍵，不看 Ctrl、Shift。協調器的某一組設成 `1` 的話，按 Ctrl+1 叫出群組 1 時，協調器那一組也會跟著開（那一組全部開著時則跟著關）。兩邊請用不同的數字，或把群組改成 F 鍵（見上面「改用 F1～F11」）。
- 其他 mod 用了同一個鍵時，兩邊都會動作，到設定把其中一個換掉。
- 其他也會移動或縮放視窗的 mod，可能在叫出後又把視窗挪走，沒有測試過。

## 從原始碼建置（開發者）

一般玩家請看上面的「安裝」，不需要建置。

需要 Windows、Python 3.10 以上（只用標準函式庫）、.NET SDK 8 以上，以及正式版的遊戲（編譯時參考遊戲的 `Probably Stolen_Data\Managed`，只讀）。

原始碼在合併的 repo [dbfoxtw/probably-stolen-mods](https://github.com/dbfoxtw/probably-stolen-mods) 的 `mods/window-groups` 資料夾：先 `git clone https://github.com/dbfoxtw/probably-stolen-mods.git`，以下的指令都在 `mods\window-groups` 資料夾裡執行。

1. 關閉遊戲，執行 `install.bat`：建置後安裝到遊戲的 `Mods\dbfoxtw.window-groups\`（第一次要在 Mods 畫面啟用、重開遊戲）。移除用 `uninstall.bat`（存的群組與設定保留）。
   - 遊戲不在 Steam 預設位置時，加上 `--game "遊戲資料夾"`。
   - 除錯模式：加上 `--debug`，每次儲存、叫出群組時，存檔資料夾的 `Player.log` 會列出每個視窗的經過（找到沒有、開了沒有、位置）。
2. 只建置、不安裝：`python tools/install.py build`；打包玩家用的壓縮檔：`python tools/install.py package`（壓縮檔最上層是 `dbfoxtw.window-groups` 資料夾，Nexus 與 Steam 工作坊用同一包）。
3. 離線測試（按鍵的寫法與比對、群組資料檔的讀寫、叫出時關哪些、提示文字，不需要遊戲）：`dotnet run --project mod\verify`。

## 授權

這個 mod（`mods/window-groups` 資料夾）的程式碼以 [MIT 授權](LICENSE)釋出。

遊戲的文字、名稱與素材，權利屬於 Questing Goose Studio，不在授權範圍內。Harmony（MIT）由遊戲提供，不隨本 mod 散布。

## English

A mod for *Probably Stolen*: save the container and machine windows you have open, and where they are, as a group; press one key to bring them all back in place, or open the group list and click a name. Up to 20 groups. Supported game version: full release 1.0 (VERSION 101-REV5). Get it from the [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3829576864), [Nexus Mods](https://www.nexusmods.com/probablystolen/mods/804) or the GitHub [Releases](https://github.com/dbfoxtw/probably-stolen-mods/releases) (look for the latest release titled Window Groups, tagged `window-groups-v…`).

The code was written by Claude and reviewed by GPT; the feature design and in-game testing were done by the author. Bug reports are welcome, via [Issues](https://github.com/dbfoxtw/probably-stolen-mods/issues) or the Bugs tab on the [Nexus page](https://www.nexusmods.com/probablystolen/mods/804?tab=bugs).

**Features**

- **Save (Ctrl+Shift+1–9 by default)**: stores the container and machine windows open in your shop as that group, with each window's position and stacking order. "Window group 1 saved (5 windows)" appears at the top of the screen and fades out after about 2 seconds.
  - Counted: containers, machines, backpacks, and the shop's fixed ones like the Trash Can, the Dossier and the Cassette Player. Paper panels (the calendar, tablet, documents), dialogue choices and right-click menus aren't.
  - Things that aren't your shop's (e.g. a customer's box) aren't saved.
  - Saving with no container or machine window open clears that group.
- **Recall (Ctrl+1–9 by default)**: opens the group's windows where they were saved, stacked the same way. With the setting "Close other windows" on (the default), it first closes the container and machine windows that aren't in the group (the same way Esc closes them; their contents aren't touched, and paper panels stay); with it off, other windows stay open, and with "Press again" on Close if all open, each group opens and closes on its own.
  - **Pressing the same group's key again** (setting "Press again"; from 2.1.0 the default is Close if all open):
    - Close if all open (default): if every window of the group that can be found and opened is open, close the group's windows, wherever they are; other windows stay open. If any is missing, recall as usual (reopen and arrange). The same check as the game's Storage Coordinator.
    - Close if unmoved: close only if they're all open and none has been moved since the group was last recalled; if one was moved, put them back first and close on the next press. Nudging a window a tiny bit doesn't count; a group you haven't recalled or saved yet since starting the game (or since loading) counts as moved, so the first press recalls it.
    - Rearrange (the behavior before 2.1.0): put the group back in order every time: moved windows go back and closed ones reopen; with "Close other windows" on, extra ones close too.
    - Closing shows no message. Windows locked with Close All Windows close too by default (turn off "Close locked too" to keep them open).
  - A box inside another box opens directly, without opening the outer one first.
  - You hear the opening sound once, however many windows open. A successful recall shows no message: the windows are the result.
  - **Recall while dragging**: while dragging an item (or a selected group of items), press another group's key: group 2 opens (and group 1 closes, with "Close other windows" on), and you can drop them straight in.
- **Group list (Ctrl+0 by default, from 2.3.0)**: opens a small window next to the mouse, styled like the game's machine windows, listing your saved groups: number button, name, recall key ("—" if none), number of windows, plus Rename and Delete. Groups you haven't saved aren't listed.
  - **Clicking a name is the same as pressing that group's recall key** (Press again included). The list stays open, so you can click another; hover a name to see the group's windows.
  - **Change a number (from 2.7.0)**: click the number button at the start of a row to see the numbers 1–20, each with its recall key and name ("(empty)" if unused); the current group is highlighted in pale yellow. Pick a number that holds a group to swap the two, an empty one to move the group there (its old number becomes empty), or the current one to leave it. The windows, positions, remembered tabs and name move; the keys in the settings stay with the numbers, so after moving a group to 1, Ctrl+1 recalls it. An unnamed group takes its new number's name ("Group 4" moved to 3 becomes "Group 3"). There's no confirmation or message; if you pick the wrong one, pick it back. While the menu is open, Esc or a click outside it only closes the menu.
  - **Rename**: click Rename and type, up to 16 characters; Enter or OK saves, Esc cancels, and clicking elsewhere mid-edit saves too. Clearing the name removes it. A named group's messages show the name, e.g. Window group 2 "Storage" saved (5 windows). Saving the group again keeps the name; clearing the group removes it.
  - **Delete**: click twice to confirm (the first click turns it into "Sure?"; moving the mouse away cancels), which clears the group like saving with no windows open.
  - Drag the title bar to move it; it still opens next to the mouse next time.
  - Clicking outside doesn't close it. If a container window you clicked covers it, click the part of the list that shows to bring it back on top; if it's fully covered, press the list's key ("List: press again": Close closes it so the next press reopens it, Move to mouse brings it over).
  - To close it: the × at the top right, its key again (with Close), or Esc. Esc follows the game's order: it cancels a selection or drag first, then closes the topmost window, and closes the list only when the list is on top; while renaming, Esc only cancels the rename. Opening the pause menu, the options or the run summary closes it too.
  - It can't be opened while dragging items, in Pin mode, or while the Storage Coordinator or a hopper is picking items. If you enter one of these with the list open, it stays open, but clicking a name doesn't recall (just like the keys), the number button doesn't open its menu (an open menu closes), and hovering a name or number button shows no tooltip, leaving only the game's own hint; Rename and Delete still work.
- **Not found / can't be opened**: a box you sold, threw away or took out of the shop is skipped this time but stays in the group, so it comes back once it's in the shop again. Ones that can't be opened right now (e.g. locked) are skipped too. You'll see "Window group 1: 1 not found" or "1 can't be opened". If nothing in the group can be opened, nothing changes and your open windows stay.
- **Empty group** (never saved, or cleared): just shows "Window group 3 is empty"; nothing changes.
- **When the keys do nothing**: away from the shop (including while the transit map is open), while typing in a text box (the game's or another mod's), while dragging a panel, while drawing a selection box around items, with the pause menu or options open, while setting a key in the options, on the run summary, in Pin mode, or while the Storage Coordinator or a hopper is picking items.
  - While dragging an item or a group of items, the keys can recall but not save.
  - With a group of items selected (after you release the mouse), recalling and saving work as usual, and the selection stays when the window holding the selected items closes.
- **Number keys**: in the game, 1–9 pick up a tool from your Toolbox and O toggles the control hints, both regardless of Ctrl and Shift. When a group key fires, those stay quiet (even if you rebound them in the options), so Ctrl+1 doesn't also pick up a tool. Combinations you haven't set, like Shift+1 or Ctrl+Alt+1, work as usual.

The messages come from this mod, not the base game (they all start with "Window group"); please report problems to this mod, not to the game developers.

**Settings**: open this mod's settings on the Mods screen of the main menu: six settings at the top (the first table: Close other windows added in 2.6.0, the next three in 2.1.0, Group list and List: press again in 2.3.0), then a recall key and a save key for each of the 20 groups, 40 fields in all, each with an i for its description. Changes apply when you press Apply, no restart needed; Reset to Defaults brings back the defaults below. Settings are kept in `ModConfigs\dbfoxtw.window-groups.json` in the save folder (`%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen`).

| Setting | Default | What it does |
|---|---|---|
| Close other windows (`CloseOthers`) | on | When recalling a group, first close the container and machine windows that aren't in it (see Recall above). Turned off, only the group opens and other windows stay open; with "Press again" on Close if all open, each group opens and closes on its own |
| Press again (`RecallAgain`) | Close if all open | What pressing the same group's recall key again does: Close if all open, Close if unmoved, or Rearrange (see Recall above) |
| Close locked too (`CloseLockedToo`) | on | When pressing again closes the group, also close its windows locked with Close All Windows; turned off, locked ones stay open. Only matters when "Press again" is Close if all open or Close if unmoved, and only with Close All Windows |
| Remember storage tabs (`RememberTabs`) | on | When saving, also remember which tab each window shows (the storage tabs added by the Storage Bay Expansion Kit, and other tabs inside a window), and switch back to it on recall. Only for groups saved while this is on; others open on the tab the game remembers (the one shown when the container was last closed). While it's off, tabs already remembered aren't applied either |
| Group list (`GroupList`) | `Ctrl+0` | The key that opens the group list (see Group list above), written like the group keys; empty = not used. If a group uses the same key, the list wins and that group's key does nothing |
| List: press again (`ListAgain`) | Close | What pressing the list's key again does while it's open: Close closes the list, Move to mouse keeps it open and moves it next to the mouse (back on top if a window covered it) |

| Group | Recall (`GroupNRecall`) | Save (`GroupNSave`) |
|---|---|---|
| 1–9 | `Ctrl+1`–`Ctrl+9` | `Ctrl+Shift+1`–`Ctrl+Shift+9` |
| 10–20 | empty (not used) | empty (not used) |

- **Format**: modifiers (`Ctrl`, `Shift`, `Alt`) and a key joined with `+`, case-insensitive, e.g. `Ctrl+3`, `F5`, `Ctrl+Shift+3`, `Shift+F5`. The key is a Unity KeyCode name (`F1`, `Z`, `Keypad3`…); a single digit like `3` is the top-row 3. Empty = not used. Mouse side buttons work too (from 2.7.0), named as in the game's Key Binds: `Mouse4` and `Mouse5` (e.g. `Mouse4`, `Ctrl+Mouse5`). The left, right and middle buttons can't be used.
- **Modifiers must match exactly**: with `Ctrl+3` set, Ctrl+Shift+3 doesn't trigger it. Left and right Ctrl, Shift and Alt both work.
- A field that can't be read counts as empty; a key set for two actions only works for the first one (in the order group list, group 1 recall, group 1 save, group 2 recall…); a key the game also uses (the keys under Key Binds in the game's options, such as Delete, P, K and Space, plus Esc, T and the numpad digits) still works, but the game's action happens too. All three leave a warning in `Player.log` in the save folder (lines starting with `[Window Groups]:`).
- A bare digit (e.g. `3`) takes priority over the Toolbox shortcut for that slot.
- Settings from the Demo's `MelonPreferences.cfg` aren't carried over; the full release starts from the defaults.

**Tested in-game**: the default Ctrl+1–9 / Ctrl+Shift+1–9, the group list's Ctrl+0, the mouse side buttons (Mouse4, Ctrl+Mouse4, Ctrl+Mouse5), and F1–F11 (groups 1–11) below. Other keys and groups 12–20 haven't been tested in-game; please try them yourself. Some key combinations may be taken by another program before they reach the game (on the author's PC, Ctrl+Shift+0 never does anything), so **if a key does nothing, pick another one**. F12 is Steam's screenshot key and isn't recommended.

**Using F1–F11 instead** (F1–F11 recall, Shift+F1–F11 save, 11 groups): change the fields one by one in the settings window, or replace the settings file:

1. Close the game.
2. Paste `%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModConfigs` into the File Explorer address bar and open `dbfoxtw.window-groups.json` in Notepad (it's there once you've started the game with the mod).
3. Replace the whole file with the block below, save, and start the game.

```json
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
```

- The block only covers groups 1–11; groups 12–20 go back to the defaults (empty), and the mod writes them back into the file when the game starts.
- Replacing the whole file also puts the six settings at the top (Close other windows, Press again, Close locked too, Remember storage tabs, Group list, List: press again) back to their defaults.
- **Editing the file while the game is running does nothing**: the game reads it once at startup, and pressing Apply in the settings window later overwrites your edit.
- If the file is broken (a missing comma or quote, say), all the defaults are used and the file is overwritten with them when the game starts. You may want to copy it somewhere first.
- To go back to the defaults, press Reset to Defaults in the settings window.

**Languages:** messages, the group list and the settings window follow the game language: English, Simplified Chinese (Traditional Chinese with the [Traditional Chinese mod](https://www.nexusmods.com/probablystolen/mods/280)), Russian, German, Japanese, French, Spanish or Polish, English for any other language. The section title in the settings window is always "Window Groups".

**Install**

No permissions are needed, so there is no permission prompt when you enable it.

**From the Steam Workshop**: subscribe on the [Workshop page](https://steamcommunity.com/sharedfiles/filedetails/?id=3829576864), start the game, enable "Window Groups" on the Mods screen of the main menu, and restart as prompted. Steam keeps it updated.

**Manual install (zip from Nexus or GitHub)**: find the game folder (in your Steam library, right-click Probably Stolen → Manage → Browse local files; it contains `Probably Stolen.exe`).

1. Download `ProbablyStolen-WindowGroups-<version>.zip` from the latest release titled Window Groups (tagged `window-groups-v…`) on [Releases](https://github.com/dbfoxtw/probably-stolen-mods/releases) (under Assets) or from [Nexus Mods](https://www.nexusmods.com/probablystolen/mods/804).
2. Close the game and **extract the `dbfoxtw.window-groups` folder into the `Mods` folder inside the game folder** (you should end up with `Mods\dbfoxtw.window-groups\manifest.xml`).
3. Start the game, enable "Window Groups" on the Mods screen of the main menu, and restart the game.
4. Load your save, open a few containers and arrange them, press Ctrl+Shift+1 to save; close them and press Ctrl+1 to bring them back.

To update: close the game, delete the old `Mods\dbfoxtw.window-groups` folder, and repeat step 2 (files left over from an old version may stop the game from enabling the mod). Your groups and settings are kept. The Demo version (v1.0.1 and earlier, MelonLoader) does not work on the full release.

**Uninstall:** close the game and delete the `Mods\dbfoxtw.window-groups` folder in the game folder (or disable it on the Mods screen; unsubscribe if you got it from the Workshop). To remove everything, also delete `ModConfigs\dbfoxtw.window-groups.json` and the `ModData\dbfoxtw_window-groups` folder (your saved groups) in the save folder (`%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen`).

**Your save files are never read or written.** Groups (and their names) are kept in `ModData\dbfoxtw_window-groups\slot_<save number>.json` in the save folder, one set per save; starting a new game in the same save slot starts the groups over. This data isn't synced by Steam Cloud, so on another PC you save your groups again. Groups from the Demo's `UserData\WindowGroups\` aren't carried over (the Demo's saves differ from the full release's). The game itself remembers where each container's window was last (in your save): when a window opened by a group is closed, the game records its position as usual, so a normal double-click opens it there next time, just as if you had dragged it there. The mod doesn't touch that data.

**Known limitations**

- Only positions are saved, not window sizes.
- Tabs inside a window (e.g. the storage tabs added by the Storage Bay Expansion Kit) are only saved for groups saved while "Remember storage tabs" is on; otherwise a recalled window opens on the tab it was last closed on, just like a double-click. Since 2.5.0 this setting is on by default for new installs; if you installed earlier, it stays as you had it (it used to be off by default).
- The positions Close if unmoved compares with are only kept in memory: after restarting the game or loading a save, the first press recalls it as usual and the next one closes it.
- The game keeps at most 25 movable windows open and closes the oldest beyond that, without a message. If recalling a group goes over, the mod first closes the oldest windows outside the group (not ones locked by Close All Windows), so the group's windows stay. With "Close other windows" on, a group alone never goes over (recalling closes the others first), but if windows kept open by Close All Windows' padlock still push it over, the game closes the group's window that was opened earliest.
- Keys aren't blocked while you drag a window by its title bar: that window may jump back or close. Nothing breaks.
- If the window a dragged item came from is closed and reopened mid-drag (e.g. with "Close other windows" on, pressing group 2, then group 1 again), the dragged item's image disappears and only the selection highlight remains; you can still drop it. The game's Storage Coordinator does the same.
- Group list:
  - Esc goes by which window was opened or clicked last, not by what's drawn on top (the game's own windows work the same way). Clicking one container makes the game raise all open containers above the list, so a container drawn over the list isn't necessarily "newer" than it, and Esc may close the list first.
  - Leaving Pin mode with Esc also closes the list if it's on top (the game's topmost container closes too); leave with P or a right-click to keep it. Items covered by the list can only be pinned or picked after you drag the list away.
  - With more than 12 groups the list scrolls (groups 13–20 have no keys by default; not tested in-game).
  - Names are shown as typed; a backslash in a name (e.g. `\n`) is treated by the game as a control sequence such as a line break in the tooltip you see when hovering the name.

**Compatibility**

- [Traditional Chinese mod](https://www.nexusmods.com/probablystolen/mods/280): messages and the settings window are shown in Traditional Chinese.
- [Close All Windows](https://www.nexusmods.com/probablystolen/mods/720): windows locked with its padlock aren't closed when you recall a group, and windows opened by a group get the padlock as usual. Needs Close All Windows 2.0.0 or later. When pressing again closes the group, locked windows close too by default ("Close locked too"). With Close All Windows' "Show locks" turned off (from Close All Windows 2.1.0), recalling and pressing again treat every window as unlocked. With Close All Windows' "Close everything else Esc can close" on, its key closes the group list too; if only locked containers are above the list, Esc still closes the list (locked ones are skipped).
- **Storage Coordinator** (an item in the game): each of its presets has a single-key hotkey that ignores Ctrl and Shift. If a preset is set to `1`, pressing Ctrl+1 to recall group 1 also opens that preset (or closes it if all its windows are already open). Use different digits for the two, or switch the groups to F keys (see "Using F1–F11 instead" above).
- If another mod uses the same key, both react; change one of them in the settings.
- Other mods that also move or resize windows may move them after a recall; not tested.

**Build from source** (developers only): clone https://github.com/dbfoxtw/probably-stolen-mods and run `install.bat` in `mods\window-groups` with the game closed (requires Python 3.10+, the .NET SDK 8+ and the full release of the game, whose `Probably Stolen_Data\Managed` is referenced read-only; add `--game "game folder"` if the game is not in a default Steam library, `--debug` to log what happens to each window on every save and recall in `Player.log`). Enable the mod on the Mods screen and restart the first time. `python tools/install.py package` builds the player zip (the same one for Nexus and the Steam Workshop); `dotnet run --project mod\verify` runs the offline tests.

**License:** MIT for the code in this folder (`mods/window-groups`). The game's text, names, and assets belong to Questing Goose Studio. Harmony (MIT) comes with the game and isn't distributed with this mod.
