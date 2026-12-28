Probably Stolen 物品速覽 mod（Item Quick Info） v{version}
======================================================

按住一個鍵（預設 Tab），畫面上的物品身上直接顯示重點資訊：液體量、純度與名稱、電量、今晚的電力收支、
機器今晚不會運作的原因、還要幾天完成、耐久度、使用次數、贓物熱度、違禁品等級、模組的加成與效果、魚和老鼠的狀態與基因、
飼料還撐幾晚、食物的熱量、音樂卡帶的曲名、報廢機器還有幾個零件沒拆、槍械數值、3D印表機晶片的名稱、
彈藥的口徑，還有你取的名稱；放開就消失。
機器和動物身上另有狀態圖示：⚠ 要處理、Zz 要補東西、✓ 可以收。
對應遊戲版本：正式版 1.0（VERSION 102-REV2）

程式由 Claude 撰寫、GPT 審查，功能設計與實機測試由作者進行。如果有任何 bug 歡迎回報
（https://steamcommunity.com/sharedfiles/filedetails/?id=3836004383 的留言、
 https://www.nexusmods.com/probablystolen/mods/1570 的 Bugs 分頁，
 或 https://github.com/dbfoxtw/probably-stolen-mods/issues）。

【安裝】
不需要任何權限（啟用時不會跳出權限確認）。
也可以從 Steam 工作坊訂閱（https://steamcommunity.com/sharedfiles/filedetails/?id=3836004383），訂閱後照第 2 步啟用。
找遊戲資料夾：Steam 遊戲庫 → 在遊戲上按右鍵 → 管理 → 瀏覽本機檔案（裡面有 Probably Stolen.exe）。

1. 關閉遊戲，把這個壓縮檔裡的 dbfoxtw.item-quick-info 資料夾，解壓縮到遊戲資料夾的 Mods 資料夾裡
   （解壓後是 Mods\dbfoxtw.item-quick-info\manifest.xml）。
2. 開遊戲，在主選單的「Mods」（模組）畫面啟用「Item Quick Info」，再重開遊戲。
3. 讀檔進到店鋪畫面，按住 Tab。
更新 mod 時：關閉遊戲，刪掉舊的 Mods\dbfoxtw.item-quick-info 資料夾，再重做第 1 步
（遊戲只載入 manifest.xml 列出的檔，舊版留下的檔可能讓遊戲不能啟用 mod）。設定和按鍵會保留。
手動裝在 Mods 裡的和工作坊訂閱的同時都有時，遊戲用手動裝的那份；改用工作坊版時，先刪掉手動裝的資料夾。

【移除】
關閉遊戲，刪除遊戲資料夾裡的 Mods\dbfoxtw.item-quick-info 資料夾（或在 Mods 畫面停用）。
要清乾淨的話，再刪掉存檔資料夾（%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen）裡的
ModData\dbfoxtw_item-quick-info 資料夾；用過 1.3.0 以前版本的，還有 ModConfigs\dbfoxtw.item-quick-info.json。

【功能】
- 按住顯示：在店鋪畫面按住 Tab，畫面上看得到的物品（店裡的格子、開著的箱子和機器視窗、櫃檯上客人的東西）
  身上出現資訊框，放開就消失。設定的「按鍵方式」選「切換」時，按一下顯示、再按一下消失；讀檔、回主選單時自動關掉。
- 狀態圖示：機器的右上角畫一個小圖示，⚠ 是需要處理（例如缺電、產出滿了）、Zz 是要補東西才會運作（例如缺料）、
  ✓ 是有東西可以收。可以改成一直顯示；機器收在箱子裡時，箱子上也畫裡面機器的圖示。
  設定打開「忽略沒裝電池的冰箱」時，電池槽空著的冰箱不畫圖示、不寫原因。
  設定打開「水分收集器裝滿才打勾」時，水分收集器的容器裝滿了才畫 ✓。
- 液體：液量（ml，可以在設定改成滿 1 公升的寫 L）、純度（量最多的那種液體佔多少）與它的名稱（例如 酒精 95.0%；名稱太長的用簡稱，可以在設定改成寫在純度後面或不寫）。
  水寫的是等級（例如 幽靈水 97.2%），關掉「顯示水的等級」就寫「水」。純度是真實的值，不用水質掃描器檢測；想要擁有工具才看得到，打開設定的「掃描器」分頁。
- 電池：剩下的電量（kJ，可以在設定改成 %）；今晚會充電時，上面用綠字顯示會充多少（例如 +4kJ）。充能器裡的電池每顆一行。
- 機器：今晚不會運作的原因（橘字，排在最上面；可以在設定改成最多寫 2 個或 3 個）、還要幾天完成（例如 剩3天）、電量（不夠今晚用時變紅；
  接了電流轉換器時改寫今晚的電費，電池槽裡的轉換器也寫）、今晚的電力收支（在電量上面；增加綠字、減少橘字，括號裡是電池還撐幾天，例如 -8kJ (10天)）、
  輸出區的成品數、機器裡的液體。水培系統的礦物質不在種子的範圍內時寫「礦物質太少」或「礦物質太多」；
  簡易微型核反應爐顯示完整度、存的電，今晚會爆炸時寫「今晚爆炸」。渦輪增壓器可以使用時畫 ✓，還沒好時寫還要幾天。
  心智重編儀寫充能與冷卻還剩幾天，冷卻結束、充能也夠用時畫 ✓。模組編程器寫充能（例如 充能 2/6），就緒時畫 ✓。
  回收機、拆解機沒料時寫「缺料」，回收機寫還要幾天回收完。彈藥復裝機寫缺哪一樣（例如 缺火藥）、
  材料全部用完要幾晚（彈藥2天）與舊彈殼洗完要幾晚（清洗3天）。再包裝機旁邊沒有贓物時寫「沒有贓物」。
  3D印表機寫插著的晶片（例如 紅點），密碼解序器寫裝著的晶片是哪一種（正在解序時寫正在做哪一種鑰匙卡）。隱蔽儲物格裡的充能器、能量陣列、電流轉換器、幻影投影機不算今晚會運作。
- 模組：性能、效率、品質三項裡最高的加成（例如 性能 +16%）、附帶的效果（例如 過載），可以在設定改成縮寫（例如 側掛 性 +16%）；
  機器專用的模組（例如DNA編輯器的模組）寫短名（例如 穩定）。節點也寫最高的加成。自學習模組寫會長的那一項，還沒長出數值時寫 +0（例如 性能 +0%）。
- 任何物品：耐久度（水罐、循環水養殖系統顯示濾材的耐久）、金屬錠的純度等級、藥品的純度、還能用幾次、贓物的熱度（排在最上面；貼著今晚會運作的再包裝機時，後面用綠字寫今晚會降多少）、違禁品的等級（淺紅字，在熱度下面，例如 違禁 高）。
- 個別物品：藥瓶和試劑盒還剩幾個（例如 5/9）、DNA資料碟的特性、螢光莓的品質、酒的預估價值（發酵中寫等級和還要幾天；還沒開始發酵的寫缺什麼，例如 缺水）、
  食物和飼料的熱量（例如 1200kcal）、壓塊裡有幾份（例如 12/20）、壓塊機裡放了什麼（例如 廢金屬 25/40）、密碼解序器晶片是哪一種（例如 指揮）。
- 音樂卡帶：曲名和狀態（完好、受損、損壞）；客人賣的卡帶，店裡（含卡帶播放器、停放的隱蔽儲物格）已經有同一首時寫灰字「已有」。
- 報廢機器：哪一處還沒打開（例如 暗格未開）、鎖住暗格的刷卡器要哪張卡（例如 工程卡）、還有幾個零件沒拆（例如 零件 12）。
- 槍械與彈藥（「槍械」分頁）：槍械的狀態、消音器、口徑、大小（例如 10mm 大小 14）與六項數值（比原本的值高綠字、低橘字）；
  槍械模組讓哪幾項變好、變差（例如 風格+精準+、工學-）；3D印表機晶片印的東西的短名（例如 紅點、.22槍），
  客人賣的晶片，店裡已經有同一種時寫灰字「已有」；彈藥、彈頭、彈殼的口徑與種類（例如 .22AP、12G、10mm）。
- 魚和老鼠：性別、年齡、魚的肉量（宰殺時拿到的肉的熱量，例如 420kcal；可以改成寫體重）、老鼠的體重（死掉的魚和老鼠也寫）、偏低的 HP、最要緊的狀態（例如挨餓、懷孕 2/3）、魚卵有沒有受精、魚苗還要幾天長大；
  老鼠的基因（比一般好時綠色、差時紅色）或「絕育」。需要照顧時畫 ⚠，動物籠、背包這些箱子上也畫。
  動物籠寫耐久，捕鼠夾抓到老鼠時畫 ✓。
- 飼料：牲畜飼料分配器、循環水養殖系統、動物籠寫動物吃得到的熱量和還撐幾晚（例如 12000kcal (15天)），
  今晚有動物吃不到時畫 ⚠ 並寫原因。設定「飼料那行顯示」可以改成只寫熱量或只寫天數。
- 名稱：你取過名稱的箱子、背包、機器和其他物品，用淺藍色顯示在物品上方（也可以放在物品下方，或資訊框的第一行）。
  出門時「選擇要攜帶的背包」的視窗裡也畫背包的名稱。設定打開「總是顯示名稱」，名稱就不用按鍵、一直顯示。「長文字換行」一開始是開的：比物品寬的名稱和資訊框裡的長行會換行。
- 文字大小、文字粗細、每行開頭用短的字（成 7）還是長的詞（成品 7）、資訊框的底有多不透明，都可以在設定改。
- 每種物品每次都有的那行（電量、液量、加成、曲名…）放在資訊框最下面，並排的同種物品對得齊。資訊框也可以在設定改放左上角，這時並排的不一定對得齊。
名稱、資訊框和狀態圖示都是這個 mod 加的，不是遊戲本身的功能；有問題請回報給本 mod，不要回報給遊戲開發者。

【設定】
- 打開設定：在店裡按住 Tab，點畫面右上角的「物品速覽」設定鈕；也可以替「打開物品速覽設定」綁一個鍵。
  改了馬上生效，不用重開遊戲。11 個分頁：一般、名稱、液體、電池、機器、狀態圖示、物品、動物、老鼠、槍械、掃描器；
  設定名稱後面的 ⓘ，滑鼠指著就看得到說明。沒有作用的設定是灰的。主選單「模組」畫面的齒輪是灰的（1.4.0 起設定不在那裡）。
- 按鍵與設定鈕的位置：遊戲「選項」裡「按鍵綁定」後面的「物品速覽」一區（顯示物品資訊預設 Tab）。
- 設定、按鍵存在存檔資料夾的 ModData\dbfoxtw_item-quick-info\settings.json。
  1.3.0 以前的設定（ModConfigs\dbfoxtw.item-quick-info.json）第一次開遊戲時自動搬過來。

【說明】
- 不讀寫遊戲的存檔檔案，也不改任何物品：只讀物品身上的資訊、畫自己的資訊框與圖示。
- 資訊框、設定視窗的字跟著遊戲語言：英文、簡中（裝了繁體中文化 mod 時是繁中）、俄文、德文、日文、
  法文、西班牙文、波蘭文，其他語言是英文。
- 已知限制：剩幾天照機器現在的作業速度算，假設之後每晚都會運作；電池還撐幾天假設之後每晚的收支都和今晚一樣；
  飼料還撐幾晚假設之後每晚的動物都和現在一樣。
  原因與收支只看機器裡現在的東西（接了進料斗的機器，材料格空著時會寫缺料）。
  名稱或資訊框比物品寬時會伸出物品外，蓋住旁邊的物品；名稱放在資訊框裡時，狀態圖示可能蓋住名稱第一行的最後一個字。
  別的 mod 用自己的介面開的視窗（不是遊戲的視窗）裡的物品，不畫名稱與資訊框。
  遊戲之後如果改了物品或機器的做法，要等 mod 更新。
- 相容性：和一鍵關窗、視窗分頁一起測過，鎖頭和分頁條不會被蓋住。
  工作坊的「容器与标签切换 / Container & Tab Switch」也用 Tab，一起裝時把其中一個改成別的鍵。
  其他也在物品身上畫標示的 mod 一起裝時，兩邊的標示可能疊在同一個物品上。

【授權】
- 本 mod：MIT 授權（LICENSE.txt）。原始碼：https://github.com/dbfoxtw/probably-stolen-mods/tree/main/mods/item-quick-info
- 遊戲的文字、名稱與素材，權利屬於 Questing Goose Studio。


Probably Stolen Item Quick Info mod v{version}
----------------------------------------------

Hold a key (Tab by default) to show key info right on the items on screen: liquid volume, purity and name,
battery charge, tonight's net energy, why a machine won't run tonight, days left, durability, uses left,
stolen heat, contraband level, module bonuses and effects, the status and genes of fish and rats, how long the feed lasts, food calories,
Music Cassette tracks, the parts left in Ruined Machines, firearm stats, 3D Printer Chip names, ammo calibers,
and the names you gave things. Release to hide.
Machines and animals also get status icons: ⚠ needs fixing, Zz needs something, ✓ ready to collect.
Supported game version: full release 1.0 (VERSION 102-REV2)

The code was written by Claude and reviewed by GPT; the feature design and in-game testing were done by the author.
Bug reports are welcome
(a comment on https://steamcommunity.com/sharedfiles/filedetails/?id=3836004383,
 the Bugs tab on https://www.nexusmods.com/probablystolen/mods/1570,
 or https://github.com/dbfoxtw/probably-stolen-mods/issues).

Install
This mod needs no capabilities (no permission prompt when you activate it). Also available on the Steam Workshop
(https://steamcommunity.com/sharedfiles/filedetails/?id=3836004383); after subscribing, activate it as in step 2.
Find the game folder: Steam library → right-click the game → Manage → Browse local files
(it contains Probably Stolen.exe).

1. Close the game and extract the dbfoxtw.item-quick-info folder from this archive into the Mods folder
   in the game folder (you should get Mods\dbfoxtw.item-quick-info\manifest.xml).
2. Start the game, activate "Item Quick Info" on the Mods screen of the main menu, and restart the game.
3. Load your save and hold Tab in your shop.
To update the mod: close the game, delete the old Mods\dbfoxtw.item-quick-info folder, and repeat step 1
(the game only loads the files listed in manifest.xml, and files left over from an old version can stop
the game from activating the mod). Your settings and keys are kept.
If the mod is both in your Mods folder and subscribed on the Workshop, the game uses the copy in Mods;
to switch to the Workshop version, delete that folder first.

Uninstall
Close the game and delete the Mods\dbfoxtw.item-quick-info folder in the game folder (or deactivate it
on the Mods screen). To remove everything, also delete the ModData\dbfoxtw_item-quick-info folder in the
save folder (%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen), and
ModConfigs\dbfoxtw.item-quick-info.json if you used 1.3.0 or earlier.

Features
- Hold to show: on the shop screen, hold Tab and small info boxes appear on the items you can see (your shop's
  slots, open container and machine windows, the client's items on the counter); release to hide them.
  With Key mode set to Toggle in the settings, press once to show and again to hide; it turns off when
  you load a save or go back to the main menu.
- Status icons: a small icon at the top right of a machine. ⚠ means it needs fixing (e.g. No power, Output full),
  Zz means it needs something before it can run (e.g. No input), ✓ means there's something to collect.
  You can make them always show; machines stored in a container show their icons on the container too.
  With Ignore Fridges without a battery on, a Fridge with an empty battery slot gets no icon and no reason.
  With Moisture Farm check mark only when full on, a Moisture Farm gets ✓ only when its container is full.
- Liquids: volume (in ml, or set it to L for 1 liter and up), purity (the share of the main liquid) and its
  name (e.g. Alc. 95.0%; long names are shortened, and the settings can put the name after the purity or turn
  it off). Water shows its grade (e.g. Ghost 97.2%); turn off Show water grade to show Water instead. Purity is always the real
  value, no AquaScan needed; to show it only once you own one, use the Scanners tab in the settings.
- Batteries: the energy left (in kJ, or set it to %); when a battery will be charged tonight, a green line above shows how much
  (e.g. +4kJ). Each battery in a Recharger gets its own line.
- Machines: why it won't run tonight (in orange, at the top; the settings can make it up to 2 or 3 reasons), days left (e.g. 3 days), power (red when
  it's not enough for tonight; tonight's cost with a Current Converter, also on the converter in the battery
  slot), tonight's net energy (above the power line; green when
  it goes up, orange when it goes down, with how many days the battery lasts in brackets, e.g. -8kJ (10d)),
  how many items are in its output, and the liquid inside it. A Hydroponic System shows Low minerals or
  High minerals when the water is outside the seed's range; the Makeshift Micro Nuclear Reactor shows its
  integrity, stored charge, and Explodes tonight when it will. Turbo Boosters get ✓ when ready to use,
  otherwise they show the days left. A Mind Reprogrammer shows its charge and the days of cooldown left,
  and ✓ when the cooldown is over and it has enough charge to use. A Module Programmer shows its charge
  (e.g. Charge 2/6), and ✓ when it's ready. The Recycler and Deconstructor show No input when they have
  nothing to work on, and the Recycler the days until it's done. The Ammo Reloading Press shows which part
  is missing (e.g. No powder), the nights until its materials run out (Ammo 2 days) and until its used
  casings are cleaned (Cleaning 3 days). A Repackager with no stolen items next to it shows No stolen items.
  A 3D Printer shows the chip inside it (e.g. RDS), and a Cryptographic Desequencer the type of its chip
  (while desequencing, which keycard it's making). Rechargers, PowerBlocs, Current Converters and Mirage
  Projectors inside a Hidden Stash don't count as running tonight.
- Modules: the highest bonus among Performance, Efficiency and Quality (e.g. Perf +16%) and the effects
  a module comes with (e.g. Overcharged), which the settings can abbreviate (e.g. SM Pe +16%); modules made for one kind of machine show a short name
  (e.g. Stabilizer). Nodes show their highest bonus too. Learning Algorithm modules show the stat that grows,
  at +0 before it has grown (e.g. Perf +0%).
- Any item: durability (Water Pitchers and the Recirculating Aquaculture System show their filters'),
  a Metal Ingot's purity grade, a drug's purity, uses left, and the heat of a stolen item (at the top; when it touches a Repackager that will run tonight,
  how much it will drop tonight follows in green), and the level of contraband (light red, below the heat,
  e.g. Contra High).
- Specific items: what's left in bottles and kits (e.g. 5/9), DNA Data Disk traits, BloomBerry quality,
  the estimated value of wine (its grade and the days left while it ferments; what's missing before that, e.g. No water),
  the calories of food and animal feed
  (e.g. 1200kcal), the units in compacted materials (e.g. 12/20) and what's inside a compactor
  (e.g. Scrap 25/40), and the type of a Cryptographic Desequencer Chip (e.g. Cmd).
- Music Cassettes: the track and condition (Pristine, Damaged, Corrupted); cassettes a customer is selling
  show a gray Have one when your store, Cassette Player and parked Hidden Stash included, already has
  the same track.
- Ruined Machines: which section is still sealed (e.g. Cache sealed), which keycard opens a locked cache
  (e.g. ENG Card), and how many parts are left (e.g. Parts 12).
- Firearms and ammo (Firearms tab): a firearm's condition, suppressor, caliber, size (e.g. 10mm
  Size 14) and six stats (green above its base value, orange below); the stats a gun mod raises and lowers (e.g. Style+Acc+, Ergo-);
  a short name of what a 3D Printer Chip prints (e.g. RDS, Pistol), with a gray Have on chips a customer
  is selling when your store already has the same chip; the caliber and type of ammo, projectiles and
  casings (e.g. .22AP, 12G, 10mm).
- Fish and rats: sex, age, a fish's meat (the calories of meat you get when you slaughter it, e.g. 420kcal;
  it can show weight instead), a rat's weight (dead fish and rats show these too), HP when low, the most important status (e.g. Starving, Pregnant 2/3),
  whether roe are fertilized and how many days until fry grow up; rat genes (green when better than usual,
  red when worse) or Neutered. ⚠ when they need attention, also on cages, backpacks and other containers.
  Animal Cages show their durability, and Mouse Traps get ✓ when they caught a rat.
- Feed: Livestock Feed Dispensers, Recirculating Aquaculture Systems and Animal Cages show the calories
  the animals can eat and how many nights it lasts (e.g. 12000kcal (15d)), with ⚠ and the reason when
  some animals can't eat tonight. With Feed line shows, the line can show only the calories or only the days.
- Names: the names you gave containers, backpacks, machines and other items, in light blue above the item
  (or below it, or on the first line of the info box), also in the Select a Backpack To Take window. Turn on Always show
  names to keep names on screen without the key.
  Wrap long text (on at first) wraps names and long lines in the info box wider than the item.
- Change the text size and weight, whether each line starts with a short word (Out 7) or a long one
  (Output 7), and how see-through the info boxes are, in the settings.
- The line every item of a kind has (energy, volume, bonus, track…) is the last line of the info box,
  so items side by side line up. The settings can move the info box to the top left; items side by side
  may not line up then.
The names, info boxes and status icons come from this mod, not the base game; please report problems
to this mod, not to the game developers.

Settings
- Open the settings: in your shop, hold Tab and click the Item Quick Info button at the top right of the
  screen, or bind a key to Open Item Quick Info settings. Changes apply right away; no restart needed.
  11 tabs: General, Names, Liquids, Batteries, Machines, Status icons, Items, Animals, Rats, Firearms, Scanners;
  point at the ⓘ after a setting's name to see what it does. Settings with no effect are grayed out.
  The gear on the Mods screen of the main menu is gray (from 1.4.0 the settings aren't there).
- Keys and where the button goes: the Item Quick Info section after Key Binds in the game's Options
  (Show item info is Tab by default).
- The settings and keys are kept in ModData\dbfoxtw_item-quick-info\settings.json in the save folder.
  Settings from 1.3.0 or earlier (ModConfigs\dbfoxtw.item-quick-info.json) are moved over the first time
  you start the game.

Notes
- Your save files are never read or written, and no item is changed: the mod only reads what's on
  the items and draws its own info boxes and icons.
- The info boxes and the settings window follow the game language: English, Simplified Chinese
  (Traditional Chinese with the Traditional Chinese mod), Russian, German, Japanese, French, Spanish
  or Polish, English for any other language.
- Known limitations: days left goes by the machine's current Progress Speed and assumes it runs every
  night; how many days the battery lasts assumes every night's charge and use stay the same as tonight's;
  how many nights the feed lasts assumes the animals stay the same every night.
  Reasons and tonight's net energy only look at what's in the machine now (a machine fed by an Intake
  Hopper says No input while its input slot is empty). Names or info boxes wider than the item stick out
  and cover the items next to it; with names in the info box, the status icon can cover the last letter
  of the name's first line. Items in windows that other mods build with their own UI (not the game's windows) get no
  names or info boxes. If a game update changes how items or machines work, wait for a mod update.
- Compatibility: tested with Close All Windows and Window Tabs; nothing covers the padlocks or
  the tab bars. "Container & Tab Switch" on the Workshop also uses Tab: if you use both, change one of them
  to another key. Other mods that also draw markers on items may put theirs on the same item as this mod's.

License
- This mod: MIT (LICENSE.txt). Source: https://github.com/dbfoxtw/probably-stolen-mods/tree/main/mods/item-quick-info
- The game's text, names, and assets belong to Questing Goose Studio.
