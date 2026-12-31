# 版本紀錄（Changelog）

## v1.16.0（2026-12-31）

對應遊戲版本：正式版 1.0（VERSION 102-REV2）

- 自動屠宰機、化學製劑成型機的輸出區有東西時顯示勾號，資訊框寫一共有幾個，例如 `成品 3`。
- 自動屠宰機裝在動物籠、循環水養殖系統裡時，籠子和養殖系統上也顯示勾號和成品數。勾號跟「在箱子上顯示機器圖示」，選「全部」才有。
- 動物籠放在機器區這類箱子裡時，籠子上的警告和勾號，箱子上也會顯示，例如有老鼠挨餓、今晚飼料不夠。以前只有籠子耐久低會。

**English**

Supported game version: full release 1.0 (VERSION 102-REV2)

- Auto Butchers and Chem Finishers show a check mark when there's something in their output, and the info box shows how many items there are, e.g. `Output 3`.
- When an Auto Butcher is installed in an Animal Cage or a Recirculating Aquaculture System, the cage or system shows the check mark and the count too. The check mark follows Show machine icons on containers and only shows with All.
- When an Animal Cage is inside a container such as a Machine Bay, the container also shows the cage's warning sign and check mark, e.g. when a rat is starving or there isn't enough feed for tonight. Before, only low cage durability did this.

## v1.15.0（2026-12-28）

對應遊戲版本：正式版 1.0（VERSION 102-REV2）

- 發酵中的酒在還要幾天的上面多寫一行等級，由好到差是瓊漿、臻品、量產、手工、劣釀、難喝（遊戲等級名稱的簡稱）；用合成酵母釀的寫「假酒」。
- 「顯示酒的價值」改名「顯示酒的價值和等級」，從開關改成三選一：不顯示／價值／價值和等級（預設）。「價值」和以前開著時一樣，發酵中只寫還要幾天。更新前開著的是「價值和等級」、關著的是「不顯示」。
- 還沒開始發酵的酒瓶寫缺什麼：水不夠寫「缺水」，沒放螢光莓寫「缺莓」（放了合成酵母的不寫），都不缺寫「可釀」；沒裝水也沒放東西的空瓶不寫。新設定「顯示釀酒前的狀態」（物品頁，「顯示螢光莓的品質」下面）：不顯示／缺料（預設）／缺料和分數。選「缺料和分數」時，都不缺的改寫釀酒分數，例如 `+7`；放了合成酵母的、或勾了「要求有水質掃描器」卻沒有水質掃描器或成分光譜儀時，照寫「可釀」。
- 死掉的老鼠寫體重（照「顯示老鼠的體重」），有朊病毒病的上面多一行「朊病毒病」（照「顯示動物的狀態」和「顯示朊病毒病」）；死掉的魚照「顯示魚的體重和肉量」寫剩餘的肉量或體重。以前死掉的都不寫。

**English**

Supported game version: full release 1.0 (VERSION 102-REV2)

- Fermenting wine shows its grade above the days left, in short forms of the game's grade names, best to worst: Master (Master Vintage), Resrv. (Reserve), Prod. (Production Wine), Home (Homebrew), Bucket (Bucket Brew), Bad (Undrinkable); wine made with Synthetic Yeast shows Fake.
- Show wine value is now called Show wine value and grade, and is a choice of three instead of a switch: Off / Value / Value and grade (default). Value works like the old setting when it was on: fermenting wine shows only the days left. If it was on before updating, it's Value and grade now; if it was off, it's Off.
- Wine bottles show what they still need before you start fermenting: No water when there isn't enough, No berry without a BloomBerry (unless there's Synthetic Yeast in it), or Ready when nothing is missing; bottles with no water and nothing in them show nothing. New setting Show wine status before fermenting (Items tab, below Show BloomBerry quality): Off / Missing (default) / Missing and score. With Missing and score, bottles that have everything show their wine score instead, e.g. `+7`; they still say Ready with Synthetic Yeast in them, or when Require AquaScan is on and you own neither an AquaScan nor a Composition Spectrometer.
- Dead rats show their weight (with Show rat weight), and Prion Disease on the line above if they have it (with Show animal status and Show prion disease); dead fish show the meat left or their weight, following Show fish weight and meat. They used to show nothing.

## v1.14.0（2026-12-26）

對應遊戲版本：正式版 1.0（VERSION 102-REV2）

- 水改寫等級：純水、優質水、基礎水、幽靈水、鐵鏽水、溝渠水，例如 `幽靈水 97.2%`；純度不到 35% 的沒有等級，照寫「水」。機器裡的水也是。新設定「顯示水的等級」（液體頁，「顯示液體名稱」下面），預設開；關掉就都寫「水」。
- 新設定「液體量單位」（液體頁）：ml（預設）／L。選 L 時滿 1 公升的寫 L，不進位，例如 `3.8L`；不到 1 公升的照寫 ml。
- 新設定「電量單位」（電池頁最上面）：kJ（預設）／%，電池、充能器、機器一起換；機器上寫成 `電力 41%`。今晚會充多少電、今晚的電力收支和反應爐存的電照舊寫 kJ。
- 「顯示今晚不會運作的原因」從開關改成四選一：不顯示／1 個（預設）／最多 2 個／最多 3 個，選最多 2 個或 3 個時，同時缺好幾樣會一起寫，缺電排在最後，一定會寫到。更新前開著的是「1 個」、關著的是「不顯示」。
- 新設定「資訊框位置」（一般頁）：左下角（預設）／左上角。
- 兩個「名稱位置」都多了「下方」，「資訊框未顯示時」另外多了「左上角」。
- 新設定「模組的字」（物品頁，「顯示哪些模組效果」下面）：一般（預設）／縮寫。選「縮寫」時加成和效果用簡短的寫法，只有一種效果時和加成的名稱同一行，效果是淡藍字（劣質、過載、退化照舊橘字），例如 `側掛 性` 和下一行的 `+16%`。
- 設定視窗的 11 個分頁改成在左邊由上往下排，不用再按 ◀ ▶；一頁看得到 9 個設定（以前 7 個）。
- 修正：英文這類語言，「文字大小」選「大」或「特大」時，模組效果的長單字（例如 `Overcharged`）會從中間切開。

**English**

Supported game version: full release 1.0 (VERSION 102-REV2)

- Water shows its grade: Pure, HQ (High-Quality), BaseW (Basewater), Ghost, Rust or Gutter (Gutterflow), e.g. `Ghost 97.2%`; below 35% purity there's no grade, so it still says `Water`. This includes water in machines. New setting Show water grade (Liquids tab, below Show liquid name), on by default; turn it off to always show `Water`.
- New setting Liquid volume unit (Liquids tab): ml (default) / L. With L, volumes of 1 liter and up are shown in L, rounded down, e.g. `3.8L`; less than 1 liter still shows in ml.
- New setting Battery charge unit (top of the Batteries tab): kJ (default) / %, for batteries, Rechargers and machines alike; machines show it as `Pwr 41%`. Tonight's charge, tonight's net energy and a reactor's stored charge stay in kJ.
- Show why a machine won't run tonight is now a choice of four instead of a switch: Off / 1 reason (default) / Up to 2 / Up to 3. Up to 2 and Up to 3 list several missing things at once; No power goes last and always gets a spot. If it was on before updating, it's 1 reason now; if it was off, it's Off.
- New setting Info box position (General tab): Bottom left (default) / Top left.
- Both Name position settings have a new choice, Bottom, and Name position (info box hidden) also has Top left.
- New setting Module text (Items tab, below Module effects to show): Normal (default) / Abbreviated. Abbreviated uses short forms for bonuses and effects; effects are light blue (Inferior, Overcharged and Degrading stay orange), and a single effect shares a line with the bonus's name, e.g. `SM Pe` with `+16%` on the next line.
- The settings window's 11 tabs are now listed on the left, so there's no more ◀ ▶, and a tab shows 9 settings at once (it used to be 7).
- Fixed: with Text size set to Large or Extra large, long words in module effect names (e.g. `Overcharged`) were split in the middle.

## v1.13.1（2026-12-25）

對應遊戲版本：正式版 1.0（VERSION 102-REV2）

- 資訊框和名稱的字更清楚，小的字（例如 1080p 的「中」）最明顯：字對齊螢幕的像素，邊緣也比較不糊。
- 新設定「文字粗細」（一般頁，「文字大小」下面）：自動（預設）／一般／粗，資訊框和名稱都管。「自動」只把小的字加粗，字越大加得越少：1080p 的「中」和選「粗」一樣，4K 的「中」以上不加。不想加粗就選「一般」。
- 中文、日文的字往上移一點（4K 的「中」約 1 像素），在每一行裡上下置中。

**English**

Supported game version: full release 1.0 (VERSION 102-REV2)

- Clearer text in info boxes and names, most noticeable for small text (e.g. Medium at 1080p): letters line up with the screen's pixels, and their edges are less blurry.
- New setting Text weight (General tab, below Text size): Auto (default) / Normal / Bold, for both info boxes and names. Auto thickens only small text, and less the larger it is: Medium at 1080p looks the same as Bold, while Medium and larger at 4K isn't thickened. Choose Normal to never thicken text.
- Chinese and Japanese text sits slightly higher (about 1 pixel for Medium at 4K), so it's centered in its line.

## v1.13.0（2026-12-23）

對應遊戲版本：正式版 1.0（VERSION 102-REV2）

- 槍械寫口徑：淡藍字，和大小同一行，例如 `10mm　大小 12`；同一行放不下時（例如大字、直放的窄槍）口徑和大小各自一行。新設定「顯示槍械口徑」（槍械頁，「顯示彈藥的口徑與種類」下面），預設開。
- 「顯示槍械模組的加減」從開關改成三選一：不顯示／只寫最好的／全部（預設）。「只寫最好的」只寫提高最多的一項；風格和別項一樣高時寫別項。更新前開著的是「全部」、關著的是「不顯示」。
- 新設定「顯示哪些模組效果」（物品頁，「顯示模組加成」下面）：九種效果各自勾，預設全勾。「顯示模組加成」選「數值＋效果」時才有作用。
- 新設定「顯示1×1物品的資訊」（一般頁，「長文字換行」下面）：只佔一格的物品分成彈藥、槍械模組、3D印表機晶片、藥品、液體容器、食物、魚卵、其他八種，預設全勾。沒勾的整個資訊框都不顯示，包括違禁品等級和贓物熱度；取的名稱和狀態圖示照舊。
- 上面兩個新設定和「顯示哪些基因」：按設定上的按鈕，會在設定視窗旁邊打開清單，在裡面勾選，也有「全選」「全取消」。「顯示哪些基因」以前是一排小按鈕。
- 修正：「文字大小」選「大」或「特大」時，一格寬的瓶子上液體名稱會從中間切成兩行。

**English**

Supported game version: full release 1.0 (VERSION 102-REV2)

- Firearms show their caliber, in light blue on the same line as the size, e.g. `10mm  Size 12`; when they don't fit on one line (e.g. large text, or a narrow firearm turned upright), each gets its own line. New setting Show firearm caliber (Firearms tab, below Show ammo caliber and type), on by default.
- Show gun mod effects is now a choice of three instead of a switch: Off / Best only / All (default). Best only shows just the stat the gun mod raises the most; if Style ties with another stat, it shows the other one. If it was on before updating, it's All now; if it was off, it's Off.
- New setting Module effects to show (Items tab, below Show module bonuses): tick each of the nine effects; all are ticked by default. It only matters when Show module bonuses is set to Values + effects.
- New setting Show info on 1x1 items (General tab, below Wrap long text): items that take up a single square come in eight kinds (Ammunition, Gun mods, 3D Printer Chips, Drugs, Liquid containers, Food, Roe and Everything else), all ticked by default. Unticked kinds show no info box at all, not even contraband level or stolen heat; the names you gave items and the status icons still show.
- The two new settings above and Genes to show: click the button in the settings to open a list next to the settings window, where you tick what you want; there are Select all and Clear all buttons too. Genes to show used to be a row of small buttons.
- Fixed: with Text size set to Large or Extra large, liquid names on bottles one square wide were cut in the middle into two lines.

## v1.12.0（2026-12-22）

對應遊戲版本：正式版 1.0（VERSION 101-REV5，也支援 beta 分支的 101-REV6）

- 液體寫出是哪一種：純度那行前面加上主要成分的名稱，例如 `水 98.5%`；同一行放不下時（例如一格寬的瓶子），名稱自己一行。機器裡的液體也寫。
  - 新設定「顯示液體名稱」（液體頁，「顯示純度」下面）：不顯示／純度前（預設）／純度後。
  - 名稱太長的用簡稱；認不得的液體（例如別的 mod 加的）寫完整的名稱。
  - 關掉「顯示純度」時，名稱單獨寫一行。更新前就關掉純度的，名稱也一開始就關著。
  - 「要求有水質掃描器」勾著時，名稱和純度一樣，要有掃描器才寫。
- 違禁品寫等級：淺紅字一行，排在贓物熱度下面，例如 `違禁 高`（「每行開頭的字」選短的時是 `禁 高`）；四級是低、中、高、極。新設定「顯示違禁品等級」（物品頁，「顯示贓物熱度」下面）：不顯示／全部（預設）／中級以上／高級以上。有許可證、遊戲已經不算違禁品的不寫。
- 密碼解序器晶片寫是哪一種：指揮、治安、醫療、工程、補給、服務。密碼解序器的資訊框也寫裝著的晶片是哪一種（進度下面）；正在解序時，寫的是正在做哪一種鑰匙卡。新設定「顯示密碼解序器晶片種類」（物品頁，「顯示特殊模組名稱」下面），預設開。
- 自學習模組寫會長的那一項，還沒長出數值時寫 +0，例如 `性能 +0%`。以前三項都是 0 時不寫數值；超頻這種原本有負值的，以前寫負的那一項。
- 修正：音樂卡帶與3D印表機晶片的「已有」，以前一律不算垃圾桶裡的東西；遊戲只在清潔服務啟用（解鎖了、打烊時也勾了）的晚上才清垃圾桶，所以現在只有清潔服務啟用時才不算。
- 讀 1.10.0 以前的設定檔時，記的分頁號碼只收 0～9（正常的舊檔都在這個範圍）。
- 開發工具 `tools/chip_widths.py`：字型裡沒有的字算失敗（以前寬度當 0）。

**English**

Supported game version: full release 1.0 (VERSION 101-REV5; also the 101-REV6 beta)

- Liquids show which liquid they are: the purity line starts with the main component's name, e.g. `Water 98.5%`; when it doesn't fit on one line (e.g. a bottle one square wide), the name gets its own line. Liquid inside machines too.
  - New setting Show liquid name (Liquids tab, below Show purity): Off / Before purity (default) / After purity.
  - Long names are shortened; liquids the mod doesn't know (e.g. from other mods) show their full name.
  - With Show purity off, the name shows on its own line. If you had purity off before updating, the name starts off too.
  - With Require AquaScan on, the name needs a scanner just like purity.
- Contraband shows its level: a light red line below stolen heat, e.g. `Contra High` (`C High` with short line prefixes); the four levels are Low, Mid, High and Crit. New setting Show contraband level (Items tab, below Show stolen heat): Off / All (default) / Mid and up / High and up. Items a permit covers, which the game no longer counts as contraband, show nothing.
- Cryptographic Desequencer Chips show their type: Cmd, Sec, Med, Eng, Sup or Svc. A Cryptographic Desequencer also shows the type of the chip inside it (below the progress line); while desequencing, it shows which keycard it's making. New setting Show Desequencer chip type (Items tab, below Show special module names), on by default.
- Learning Algorithm modules show the stat that grows, at +0 before it has grown, e.g. `Perf +0%`. Before, they showed no value while all three were 0, and ones that start with a negative stat (such as Overclock) showed that one.
- Fixed: Have on Music Cassettes and 3D Printer Chips never counted what's in a Trash Can. The game only empties trash cans on nights the Janitorial Service is active (unlocked and checked at closing), so trash is now left out only then.
- Old settings files (1.10.0 and earlier) only accept tab numbers 0–9 (normal old files never have others).
- Dev tool `tools/chip_widths.py`: a character missing from the font now counts as a failure instead of width 0.

## v1.11.1（2026-12-20）

對應遊戲版本：正式版 1.0（VERSION 101-REV5，也支援 beta 分支的 101-REV6）

- 主選單的「模組」畫面選到物品速覽時，會顯示預覽圖：mod 資料夾裡多了一張靜態的 `preview.png`。從 Nexus 或 GitHub 手動安裝的以前一直沒有圖；從 Workshop 訂閱的，Workshop 的預覽圖換成會動的 GIF 以後，遊戲顯示不出來，也沒有圖。
- 程式沒有改。

**English**

Supported game version: full release 1.0 (VERSION 101-REV5; also the 101-REV6 beta)

- The Mods screen of the main menu now shows a preview image for Item Quick Info: the mod folder now includes a still `preview.png`. Manual installs from Nexus or GitHub never had one, and Workshop installs lost theirs when the Workshop preview became an animated GIF, which the game can't show.
- No code changes.

## v1.11.0（2026-12-19）

對應遊戲版本：正式版 1.0（VERSION 101-REV5，也支援 beta 分支的 101-REV6）

- 新的「槍械」分頁（第 10 頁，排在「掃描器」前面，掃描器變第 11 頁），8 個設定一開始都是開的：
  - 顯示3D印表機晶片名稱：晶片寫它印的東西的短名（淡藍字），例如 `紅點`、`.22槍`（一次印 2 把的下一行寫 `×2`）；彈藥零件的晶片寫兩行，例如 `彈頭`／`.22AP`、`彈殼`／`10mm`。可編程晶片寫選用中的配方，沒選不寫。3D印表機也寫插著的晶片，在原因下面、剩幾天上面。認不得的晶片（例如別的 mod 加的）寫做出來的東西的名稱。8 種語言的字都放得進晶片的一格。
  - 顯示3D印表機晶片的「已有」：客人擺在檯面上賣的晶片，店裡已經有同一種時，在短名上面寫灰字「已有」。三選一：不顯示／只算晶片／含可編程（預設；自己的可編程晶片存著的配方也算）。可編程晶片本身不標。插在印表機裡、放在停放的隱蔽儲物格裡的也算；垃圾桶、鎖著還沒打開的箱子裡的不算。
  - 顯示彈藥的口徑與種類（淡藍字）：子彈寫 `.22AP`、`10NL`、`12G`、`25HE` 這樣的代碼（AP＝穿甲、NL＝非致命或低致命、HE＝高爆、AB＝空炸、G＝號）；彈頭寫它會做成的子彈的代碼，彈殼箱和用過的彈殼寫口徑（`.22`、`10mm`、`12G`、`25mm`），都在「剩餘 N」上面。
  - 顯示槍械數值：火力、風格、可靠性、後坐力控制、人體工學、精準度，兩項一行、第二欄對齊；比槍原本的值高是綠字、低是橘字。前綴長的是 `火力 風格 可靠 後坐 工學 精準`、短的是 `火 風 靠 後 工 準`，放不下時整框換短。客人拿來的槍、商人賣的槍也寫。
  - 顯示槍械狀態：全新、極佳、良好、一般、較差。
  - 顯示槍械的消音器：裝了消音器寫「消音器」，簡易的寫「簡易消音器」；沒裝不寫。
  - 顯示槍械大小：例如 `大小 14`，裝上槍械模組後佔幾格。
  - 顯示槍械模組的加減：讓哪幾項變好（綠字一行）、變差（橘字一行），例如 `風格+精準+`、`工學-`；跟著「每行開頭的字」用長或短的前綴，放不下時整框換短，還放不下就在項目之間換行。裝在槍上（打開槍的改裝視窗）時也寫；共用一張圖的特殊模組只寫加減。
- 出門時「選擇要攜帶的背包」的視窗裡，背包也畫你取的名稱（照「顯示箱子名稱」與「總是顯示名稱」）。
- 熔爐只放了助熔劑時算空機器：「顯示閒置圖示」選「空機器除外」時不畫 Zz（原因照舊寫「缺料」）。
- 隱蔽儲物格裡的充能器、能量陣列、電流轉換器、幻影投影機不算今晚會運作：裡面的電池不寫會充多少，不算耗電、不寫電費，也不寫「缺電」、不畫 ⚠。
- 隱蔽儲物格停放在看不到的地方時（人在店裡），裡面的東西也算擁有：音樂卡帶與晶片的「已有」、「掃描器」分頁的四個設定都照這樣算。

**English**

Supported game version: full release 1.0 (VERSION 101-REV5; also the 101-REV6 beta)

- New Firearms tab (the 10th tab, before Scanners, which becomes the 11th) with 8 settings, all on by default:
  - Show 3D Printer Chip names: a chip shows a short name of what it prints, in light blue, e.g. `RDS` or `Pistol` (with `×2` below for the chip that prints two); ammo part chips show two lines, e.g. `Proj` / `.22AP` or `Case` / `10mm`. A Programmable 3D Printer Chip shows its active recipe, or nothing without one. A 3D Printer shows the chip inside it too, below the reason and above days left. Chips the mod doesn't know (e.g. from other mods) show the name of what they make. The text fits in one chip square in all 8 languages.
  - Show "Have" on 3D Printer Chips: a chip a customer is selling shows Have in grey above its name when your store already has the same chip. Off / Chips only / + Programmable (the default; recipes saved on your own Programmable 3D Printer Chips count too). Programmable chips themselves are never marked. Chips in a 3D Printer or in your parked Hidden Stash count; ones in a trash can or a locked crate you haven't opened don't.
  - Show ammo caliber and type (light blue): ammunition shows a code such as `.22AP`, `10NL`, `12G` or `25HE` (AP = armor-piercing, NL = non-lethal or less-than-lethal, HE = high explosive, AB = airburst, G = gauge); a projectile shows the code of the ammo it makes, and casing boxes and used casings show their caliber (`.22`, `10mm`, `12G`, `25mm`), above Uses N.
  - Show firearm stats: Firepower, Style, Reliability, Recoil Control, Ergonomics and Accuracy, two per line with the second column aligned; green when above the firearm's base value, orange when below. Long prefixes are `Fire Style Rel Recoil Ergo Acc`, short ones `FP ST RL RC ER AC`; the whole box switches to short ones when the long ones don't fit. Customers' and merchants' firearms show them too.
  - Show firearm condition: New, Excellent, Good, Fair or Poor.
  - Show firearm suppressor: Suppressor or Makeshift Suppressor; nothing without one.
  - Show firearm size: e.g. `Size 14`, the squares it takes up with its gun mods.
  - Show gun mod effects: the stats a gun mod raises (one green line) and lowers (one orange line), e.g. `Style+Acc+` and `Ergo-`; uses long or short prefixes like the rest, switches to short when a line doesn't fit, and wraps between stats if even that doesn't fit. Also shown on a firearm's mod window; the special mods that share one picture show only the effects.
- The Select a Backpack To Take window shows the names you gave your backpacks (following Show container names and Always show names).
- Furnaces holding only Flux Smelting Agents count as empty machines: with Show idle icon set to Except empty they get no Zz (the reason is still No input).
- Rechargers, PowerBlocs, Current Converters and Mirage Projectors inside a Hidden Stash no longer count as running tonight: no charge on their batteries, no power use or bill, no No power and no ⚠.
- While your Hidden Stash is parked out of sight (you're in your store), what's in it counts as yours: Have on Music Cassettes and chips, and all four Scanners tab settings.

## v1.10.0（2026-12-16）

對應遊戲版本：正式版 1.0（VERSION 101-REV5，也支援 beta 分支的 101-REV6）

- 新的「掃描器」分頁（第 10 頁，排在「老鼠」後面），四個設定預設關閉。打開一個，就要擁有對應的工具，才顯示下面那些資訊；擁有＝店裡任何地方有自己的，放在箱子裡也算，鎖著還沒打開的箱子裡的不算。
  - 要求有水質掃描器：液體的純度（單獨的容器、機器裡的液體）、淨水器的「已淨化完」、淨水器與蒸發器容器不空時的「缺水」。有成分光譜儀也算。
  - 要求有成分光譜儀：藥品純度。
  - 要求有基因掃描器：老鼠基因的最佳與最差值（掃描器不用打開）；沒有時寫平均。
  - 要求有植物分析儀：水培礦物質範圍警告。這個警告也要看水的成分，「要求有水質掃描器」也勾著時，還要有水質掃描器或成分光譜儀。
  - 沒有那台工具時，那些資訊不寫；淨水器、蒸發器照會運作算，不寫靠液體成分判斷的原因。
- 「顯示液體量」從開關改成三選一：不顯示、空容器除外、一直顯示。
  - 空容器除外：空的容器不寫液量那行，看到這行就表示有液體；只剩一點點、寫成 0ml 的照寫。機器的容器空了照樣寫「缺水」。
  - 1.9.0 開著的變成「一直顯示」，關著的變成「不顯示」。
- 彈藥復裝機的「彈藥」「清洗」天數改用遊戲自己的每晚速度：beta 分支 101-REV6 把基礎速度從 40 改成 80，兩條分支都算得對。

**English**

Supported game version: full release 1.0 (VERSION 101-REV5; also the 101-REV6 beta)

- New Scanners tab (the 10th tab, after Rats) with four settings, all off by default. With one on, the info below only shows once you own the matching tool: one of yours anywhere in your store, in a container too, but not in a locked crate you haven't opened.
  - Require AquaScan: liquid purity (in containers and in machines), Max purity on Water Purifiers, and No water on Water Purifiers and Evaporators whose container isn't empty. A Composition Spectrometer also counts.
  - Require Composition Spectrometer: drug purity.
  - Require Gene Scanner: the Best and Worst rat gene values (the scanner doesn't need to be on); Average shows otherwise.
  - Require Plant Analyzer: the hydroponic mineral range warning. The warning also needs the water's composition, so with Require AquaScan also on, you need an AquaScan or a Composition Spectrometer too.
  - Without the tool, that info isn't shown; Water Purifiers and Evaporators are treated as running, without the reasons that depend on the liquid's composition.
- Show liquid volume is now a dropdown: Off / Except empty / Always.
  - Except empty: empty containers show no volume line, so a volume line means there's liquid; a container with a trace left that shows as 0ml still shows it. A machine's empty container still shows No water.
  - If you had it on in 1.9.0 it becomes Always; off becomes Off.
- The Ammo Reloading Press's Ammo and Cleaning days now use the game's own nightly speed: the 101-REV6 beta raised its base speed from 40 to 80, and both branches now come out right.

## v1.9.0（2026-12-15）

對應遊戲版本：正式版 1.0（VERSION 101-REV5）

- 報廢機器（物品頁的新設定「顯示報廢機器狀態」，一開始是開的）：
  - 哪一處還沒打開（淡藍字）：「內部未開」「暗格未開」；整台沒打開過寫「未打開」，這時不寫零件數。
  - 鎖住暗格的刷卡器要哪張卡（淡藍字），例如「工程卡」，寫在「暗格未開」下面。
  - 還有幾個零件沒拆，例如 `零件 12`，在最下面一行：已經打開的部分裡還沒拆的零件（線、螺絲也算），加上戰利品、模組這些拆解機還會拿走的物品，一個物品算 1 個。
  - 報廢機器上不畫狀態圖示（⚠ Zz ✓），裡面的東西也不算進任何箱子的圖示；裡面的物品自己的圖示照舊。
- 「顯示還剩幾個」也寫壓塊與壓塊機（說明跟著改）：
  - 廢金屬壓塊、垃圾壓塊、電子元件托盤（普通）、螺絲盒、線纜捲軸、列印耗材捲軸寫裡面有幾份，例如 `12/20`。
  - 廢料壓塊機、零件整理器、繞線器寫裡面放了什麼，一種一行，例如 `廢金屬 25/40`（同一種的壓塊加在一起）；還有散裝的材料時接著寫 `+3`；空的寫灰字「空」。
- 新機器的完整支援（1.8.1 只修了沒事做的晚上的耗電）：
  - 回收機：輸入區沒有東西時寫「缺料」；有料時寫還要幾天回收完，例如 `剩3天`（輸入區的件數 ÷ 每晚回收的件數，壓塊照裡面的份數）。
  - 拆解機：輸入區沒有自己的報廢機器時寫「缺料」。不寫還要幾天（零件要撬開才知道有幾個）。
  - 彈藥復裝機：
    - 開不了新的一發時寫缺哪一樣：「缺彈頭」「缺火藥」「缺彈殼」「缺底火」（火藥剩的次數不夠這種彈頭算缺火藥，口徑不對算缺彈殼）。
    - `彈藥2天`：材料全部用完要幾晚；`清洗3天`：清洗輸入區的舊彈殼全部洗完要幾晚。剩 1 天也寫。
    - 今晚有事做（裝填或清洗）而電不夠時，最上面寫「缺電」、畫 ⚠；只剩清洗要做時，下面再寫缺哪一樣。
    - 裝填缺料、但今晚照樣清洗時，寫缺哪一樣、不畫 Zz。
  - 再包裝機：旁邊沒有碰到的自己的贓物時寫「沒有贓物」（算空機器）。
  - 回收機、拆解機、彈藥復裝機寫成品數（彈藥復裝機的子彈和洗好的彈殼加在一起），有東西就畫 ✓。
  - 這幾台沒料又電不夠時寫原因、畫 Zz，不再寫「缺電」、畫 ⚠。
- 贓物貼著今晚會運作的再包裝機時，熱度後面用綠字寫今晚會被降多少，例如 `熱度 60% -16`（好幾台加起來）；跟著「顯示贓物熱度」，說明跟著改。一格寬的物品放不下時拆成「熱」「100%」「-32」三行。
- 新設定「顯示模組編程器」（機器頁「顯示渦輪增壓器就緒圖示」下面，一開始是開的）：
  - 寫充能，例如 `充能 2/6`（超科技版沒有上限，寫 `充能 8`）；客人的也寫。
  - 至少能改寫 1 次（狀態是「就緒」）時畫 ✓，放著它的箱子也一樣；客人的不畫。
  - 「狀態圖示」選「一直顯示」、又關掉其他圖示的，更新後模組編程器上會一直有 ✓；不要的話關掉「顯示模組編程器」（充能那行一起關）。
- 「充能」前綴：心智重編儀那行改成 `充能 3`（原本是遊戲提示框的字），超科技渦輪增壓器存 2 次以上的 `×2` 改成 `充能 2`；跟著「每行開頭的字」，短的寫 `充 3`。
- 「顯示渦輪增壓器就緒圖示」改成三選一：不顯示／高級與超科技／全部（一開始是這個）。「高級與超科技」不在一次性渦輪增壓器和放著它的箱子上打勾。1.8.1 時開著的搬成「全部」，關著的搬成「不顯示」。
- 魚的肉量：
  - 「顯示動物的年齡和體重」拆成三個設定：「顯示動物的年齡」（動物頁）、「顯示魚的體重和肉量」（動物頁，不顯示／體重／肉量／都寫，一開始是「肉量」）、「顯示老鼠的體重」（老鼠頁第一列）。
  - 肉量是宰殺時拿到的肉的熱量，例如 `420kcal`，和遊戲提示框的「肉類」一樣；魚苗、魚卵不寫。
  - 1.8.1 時「顯示動物的年齡和體重」開著的：年齡、老鼠的體重照舊，魚改寫肉量（想照舊寫體重，把「顯示魚的體重和肉量」改成「體重」）；關著的三個都關。
- 設定名稱「顯示心智重編程器」跟著遊戲 101 的新名稱改成「顯示心智重編儀」（簡中、繁中、俄、德、日、法、波蘭文）。
- 修正：一般版模組編程器存滿 6 次時，今晚的收支照算耗電，電池不夠時還寫「缺電」、畫 ⚠（遊戲存滿時不充、不扣電）。
- 只支援遊戲 101：拿掉 VERSION 100-REV13 的相容寫法（遊戲 101 上了預設分支，100-REV13 已經選不到）。

**English**

Supported game version: full release 1.0 (VERSION 101-REV5)

- Ruined Machines (new setting Show Ruined Machine status on the Items tab, on at first):
  - Which section is still sealed, in light blue: Internal sealed or Cache sealed; Unopened when the machine was never opened, with no parts line.
  - Which keycard opens a locked cache, in light blue, e.g. ENG Card, under Cache sealed.
  - How many parts are left, e.g. `Parts 12`, on the last line: the parts not yet stripped in the opened sections (wires and screws included), plus loot, modules and other items the Deconstructor would take; each item counts as 1.
  - Ruined Machines get no status icons (⚠ Zz ✓), and what's inside them doesn't count toward any container's icons; the items inside still get their own.
- Show how many are left also covers compacted materials and compactors (its description says so):
  - Compacted Scrap Metal, Compacted Junk, Electronic Parts Tray (Common), Screw Box, Wire Spool and Filament Spool show how many units they hold, e.g. `12/20`.
  - The Scrap Compactor, Parts Organizer and Wire Spooler show what's inside, one line per material, e.g. `Scrap 25/40` (blocks of the same material added up), with `+3` for loose material, or a gray Empty.
- Full support for the new machines (1.8.1 only fixed their power use on nights they have nothing to do):
  - Recycler: No input when its input is empty; otherwise the days until it has recycled everything, e.g. `3 days` (the items in its input ÷ the items it recycles a night, counting the units inside compacted materials).
  - Deconstructor: No input when there's no Ruined Machine of yours in its input. No days left (the parts aren't known until a section is pried open).
  - Ammo Reloading Press:
    - When it can't start a new round, which part is missing: No projectile, No powder, No casing or No primer (too few powder uses for that projectile counts as No powder, a casing of the wrong caliber as No casing).
    - `Ammo 2 days`: how many nights until its materials run out; `Cleaning 3 days`: how many nights until all the used casings in the cleaning input are cleaned. 1 day shows too.
    - When it has work tonight (reloading or cleaning) but not enough power, No power at the top with ⚠; when only cleaning is left, the missing part goes on the line below.
    - When reloading is short of a part but it will still clean tonight, it shows the missing part without Zz.
  - Repackager: No stolen items when no stolen item of yours touches it (it counts as an empty machine).
  - The Recycler, Deconstructor and Ammo Reloading Press show their output count (rounds and cleaned casings added up for the Ammo Reloading Press), with ✓ when there's something to collect.
  - When these machines have no input and not enough power, they show the reason with Zz instead of No power with ⚠.
- A stolen item touching a Repackager that will run tonight shows in green how much heat it will lose tonight, e.g. `Heat 60% -16` (added up for several Repackagers), with Show stolen heat; its description says so. On an item one cell wide where it doesn't fit, it splits into three lines: H, 100%, -32.
- New setting Show Module Programmer (Machines tab, under Show Turbo Booster ready icon, on at first):
  - Its charge, e.g. `Charge 2/6` (a Hypertech one has no limit: `Charge 8`); a customer's shows it too.
  - ✓ when it has at least one charge (its status is Ready), on containers holding it too; not on a customer's.
  - If Status icons is Always and you turned off the other icons, Module Programmers now always get ✓; to drop it, turn off Show Module Programmer (the charge line goes too).
- Charge prefix: the Mind Reprogrammer's line now reads `Charge 3` (it used the game's tooltip text, `Charge: 3`), and a Hypertech Turbo Booster with two or more boosts stored shows `Charge 2` instead of `×2`; with short Line prefixes, `Chg 3`.
- Show Turbo Booster ready icon is now a dropdown: Off / Advanced and Hypertech / All (at first). Advanced and Hypertech leaves out Disposable Turbo Boosters and the boxes holding them. If you had it on in 1.8.1 it becomes All; off becomes Off.
- Fish meat:
  - Show animal age and weight is now three settings: Show animal age (Animals tab), Show fish weight and meat (Animals tab: Off / Weight / Meat / Both, Meat at first) and Show rat weight (first row of the Rats tab).
  - Meat is the calories of meat you get when you slaughter the fish, e.g. `420kcal`, the same as Meat in the game's tooltip; fry and roe don't show it.
  - If you had Show animal age and weight on in 1.8.1, age and rat weight stay, and fish show meat instead of weight (set Show fish weight and meat to Weight to keep weight); if it was off, all three are off.
- The Mind Reprogrammer's setting follows the game's new name for it in Simplified and Traditional Chinese, Russian, German, Japanese, French and Polish.
- Fixed: a Module Programmer with all 6 charges stored still counted tonight's power use, and showed No power with ⚠ when the battery was low (the game doesn't charge it or draw power when it's full).
- Game 101 only: the compatibility code for VERSION 100-REV13 is removed (game 101 is on the default branch, so 100-REV13 can no longer be picked).

## v1.8.1（2026-12-09）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 101-REV2）

修正 beta 分支 101-REV2 上的問題（預設分支 100-REV13 上照舊）：

- 熔爐算壓縮廢金屬、壓縮垃圾裡面的件數，只放壓縮材料時不再寫「缺料」。
- 3D 印表機插著還沒選配方的可編程3D印表機晶片時，寫「未選配方」、畫 ⚠。
- 密碼解序器放駭改空白鑰匙卡時不再寫「缺鑰匙卡」。
- 滴管的液量寫到小數兩位，例如 `0.10ml`，不再寫 `0ml`。
- 回收機、拆解機、彈藥復裝機、重新包裝機沒事做的晚上，今晚的收支與電池還撐幾天不再算進耗電。
- 這四台新機器的完整支援（今晚不會運作的原因、進度），等這次的遊戲更新上了預設分支再做。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 101-REV2 beta)

Fixes on the 101-REV2 beta (nothing changes on the 100-REV13 default branch):

- Furnaces count the items inside Compacted Scrap Metal and Compacted Junk, so they no longer show No input when that's all they hold.
- A 3D Printer whose Programmable 3D Printer Chip has no recipe active shows No recipe and ⚠.
- A Cryptographic Desequencer with a Hacked Blank Keycard no longer shows No card.
- The Pipette's volume shows two decimals, e.g. `0.10ml`, instead of `0ml`.
- The Recycler, Deconstructor, Ammo Reloading Press and Repackager no longer count power use in tonight's net energy or the days the battery lasts on nights they have nothing to do.
- Full support for these new machines (why they won't run, progress) will come once this game update reaches the default branch.

## v1.8.0（2026-12-06）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV16）

- 音樂卡帶（物品頁的新設定）：
  - 「顯示音樂卡帶的曲名」（一開始是開的）：寫曲名和狀態（完好、受損、損壞）。曲名在最下面一行，比卡帶寬時跟著「長文字換行」。
  - 「顯示音樂卡帶的「已有」」：客人擺在檯面上賣的卡帶，店裡（含卡帶播放器）已經有同一首時寫灰字「已有」；自己的卡帶不寫。選項：不顯示／一樣或更好（一開始是這個：店裡那卷的狀態一樣或更好才算）／同一狀態（要狀態一樣才算，三種狀態都要收集時用）。垃圾桶裡今晚會清掉的不算。
- 新設定「顯示熱量」（物品頁，一開始是開的）：有熱量的東西寫熱量，例如 `1200kcal`，食物、飼料粒、魚飼料都算；魚卵、魚苗不寫。
- 新設定「顯示心智重編程器」（機器頁，一開始是開的）：寫充能（`充能: 3`）與冷卻還剩幾天（`剩5天`）；冷卻結束、充能也夠用時顯示 ✓（箱子上也是）。客人賣的照寫，不畫 ✓。
- 電池槽裡的電流轉換器寫和機器電那行一樣的電費，例如 `-6₡`（跟著「顯示電量」）。自動販賣機、自動售水機本身不畫資訊框，它們的電費只看得到這裡。
- 節點和其他模組一樣寫最高的加成，例如 `性能 +7%`（全部是負的時寫最不負的那項，橘字），跟著「顯示模組加成」；節點自己的效果不寫。
- 新設定「水分收集器裝滿才打勾」（機器頁，一開始是關的）：打開時，水分收集器的容器裝滿了才顯示 ✓。
- 新設定「飼料那行顯示」（動物頁，「顯示飼料」選「全部」時才有作用）：熱量和天數（一開始是這個，`12000kcal (15天)`）／熱量（`12000kcal`）／天數（`飼料 15天`；沒有動物吃時不寫）。
- 資訊框的行序：每次都有、用來認東西的那行放最下面，並排的同種物品對得齊；有條件才出現的行疊在上面。
  - 今晚會充多少、機器今晚的收支移到電量上面。
  - 液體的比例移到液量上面，水罐的濾材移到最上面（濾材是 ⚠ 時算原因，排在第一行）。
  - 魚和老鼠的狀態移到「性別、年齡、體重」那行上面；老鼠的基因照舊在最後一行。
  - 鼠肉移到飼料那行上面。
  - 贓物熱度移到最上面（今晚不會運作的原因下面）。
- 「特殊」頁拿掉：「忽略沒裝電池的冰箱」搬到機器頁最後；「顯示渦輪增壓器就緒圖示」「顯示心智重編程器」「水培礦物質範圍警告」也排在機器頁後半（「顯示反應爐」下面）。設定值照舊。
- 「顯示今晚的電力收支」「顯示今晚會充多少電」的說明改成新的位置。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV16 beta)

- Music Cassettes (new settings on the Items tab):
  - Show Music Cassette tracks (on at first): the track and condition (Pristine, Damaged, Corrupted). The track is the last line and wraps with Wrap long text when it's wider than the cassette.
  - Show "Have one" on Music Cassettes: cassettes a customer is selling show a gray Have one when your store, Cassette Player included, already has the same track; your own cassettes never do. Choices: Off / Same or better (at first: a copy in the same or better condition counts) / Same condition (only the same condition counts, for collecting every condition). Cassettes in the trash that will be cleared tonight don't count.
- New setting Show calories (Items tab, on at first): anything with calories shows them, e.g. `1200kcal`, including food, animal feed and fish feed; roe and fry don't.
- New setting Show Mind Reprogrammer (Machines tab, on at first): its charge (`Charge: 3`) and the days of cooldown left (`5 days`), and ✓ when the cooldown is over and it has enough charge to use (on containers too). A customer's shows the lines but no ✓.
- A Current Converter in a battery slot shows the same cost as its machine's power line, e.g. `-6₡` (with Show machine power). Vending Machines and Vending Fountains have no info box, so this is the only place their cost shows.
- Nodes show their highest bonus like other modules, e.g. `Perf +7%` (the least negative one, in orange, when all are negative), following Show module bonuses; a node's own effect isn't listed.
- New setting Moisture Farm check mark only when full (Machines tab, off at first): when on, a Moisture Farm shows ✓ only when its container is full.
- New setting Feed line shows (Animals tab; works when Show feed is All): Calories and days (at first, `12000kcal (15d)`) / Calories (`12000kcal`) / Days (`Feed 15d`; hidden when no animals eat from it).
- Info box line order: the line every item of a kind has stays at the bottom so items side by side line up; lines that only show up sometimes stack above it.
  - Tonight's charge and a machine's net energy are now above the energy.
  - A liquid's share is above its volume, and a Water Pitcher's filter is at the top (a ⚠ filter counts as a reason and comes first).
  - Fish and rat status is above the sex, age and weight line; rat genes stay on the last line.
  - Rat meat is above the feed line.
  - Stolen heat is at the top, under the reason a machine won't run.
- The Special tab is gone: Ignore Fridges without a battery is now at the end of the Machines tab. Show Turbo Booster ready icon, Show Mind Reprogrammer and Hydroponic mineral range warning are also in the second half of the Machines tab, after Show reactor. Your settings stay the same.
- The descriptions of Show tonight's net energy and Show tonight's charge now give the new position.

## v1.7.0（2026-12-05）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV16）

- 模組：
  - 「顯示模組加成」從開關改成下拉：不顯示／數值／數值＋效果。選「數值＋效果」時，模組另外寫附帶的效果，一個一行、排在加成上面，例如「過載」；劣質、過載、退化是橘字，自學習演算法寫「自學習」。1.6.1 時開著的搬成「數值＋效果」，關著的搬成「不顯示」。
  - 新設定「顯示特殊模組名稱」（物品頁，一開始是開的）：機器專用的模組（例如DNA編輯器的模組）按住 Tab 時寫淡藍的短名，例如「穩定」；精準提取模組記住特性後寫「精準 (特性)」。取過名的兩個都寫：取的名稱在上面，短名在資訊框裡。
- 只養陰溝羅非魚（含魚卵、魚苗）的循環水養殖系統，沒裝濾材時不畫 ⚠、不寫「沒濾材」，濾材用完或快用完也是白字。
- 用刀殺了電鰻以後，今晚的充電（電池與機器的收支、還撐幾天）馬上更新，原本最晚要 10 秒。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV16 beta)

- Modules:
  - Show module bonuses is now a dropdown: Off / Values / Values + effects. With Values + effects, modules also list the effects they come with, one per line above the bonus, e.g. Overcharged; Inferior, Overcharged and Degrading are orange, and Learning Algorithm shows as Learning. If you had it on in 1.6.1, it becomes Values + effects; off becomes Off.
  - New setting Show special module names (Items tab, on at first): modules made for one kind of machine (such as the DNA Manipulator's) show a short name in light blue while you hold Tab, e.g. Stabilizer; a Precision Extraction Module that has stored a trait shows Precision (trait). A module you named shows both: your name above, the short name in the info box.
- A Recirculating Aquaculture System with only Gutter Tilapia (including roe and fry) no longer gets ⚠ or No filter when it has no filter, and a used-up or low filter is shown in white.
- After you kill an Electric Eel with a knife, tonight's charge (batteries' and machines' net energy, days left) updates right away instead of up to 10 seconds later.

## v1.6.1（2026-12-04）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV16）

- 效能（物品多的店）：
  - 按下 Tab 不再頓一下：約 1000 個物品的測試店，按下那一幀從約 60 ms 降到約 15 ms。
  - 顯示中（按住 Tab，或常駐的名稱、狀態圖示）每 0.25 秒找一次畫面上的物品，從 4～6 ms 降到 1 ms 以內：改從遊戲的視窗往下找，不再掃整個畫面。
  - 全店的資訊（今晚的充電、箱子上的圖示）原本每 2 秒重算一次，改成有變化時才重算（搬東西、物品的歸屬改變、電力服務、反應爐升級），最久 10 秒也會重算一次；箱子上的圖示照舊每 2 秒更新。
- 找物品的新做法只看遊戲的視窗：別的 mod 用自己的介面開的視窗（不是遊戲的視窗）裡的物品，不畫名稱與資訊框（README 的已知限制）。
- 模組畫面的介紹改正：按鍵與設定鈕的位置在「選項」裡「按鍵綁定」後面的「物品速覽」一區（原本寫「選項 → 按鍵綁定」）。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV16 beta)

- Performance in shops with many items:
  - Pressing Tab no longer stutters: in a test shop with about 1,000 items, that frame went from about 60 ms to about 15 ms.
  - While info is shown (holding Tab, or always-on names and status icons), finding the items on screen every quarter second went from 4–6 ms to under 1 ms: it now goes down from the game's windows instead of searching the whole screen.
  - Shop-wide info (tonight's charge, icons on containers) used to be rebuilt every 2 seconds; now it's rebuilt when something changes (items moved, item ownership, the power service, reactor upgrades), and at least every 10 seconds. Icons on containers still update every 2 seconds.
- The new way of finding items only looks at the game's windows: items in windows that other mods build with their own UI (not the game's windows) get no names or info boxes (see Known limitations in the README).
- The Mods screen description now gives the right place for the keys and the button position: Options, in the Item Quick Info section after Key Binds (it said Options → Key Binds).

## v1.6.0（2026-11-30）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV16）

- 魚和老鼠（新的「動物」「老鼠」分頁）：
  - 第一行是性別（藍色 ♂、粉色 ♀）、年齡、體重，健康值低於 60% 時接著寫 HP（低於 25% 紅字）。
  - 第二行是最要緊的一個狀態，例如挨餓、水體有毒、過度擁擠 2；懷孕的老鼠接著寫進度，例如 `懷孕 2/3`。魚卵寫已受精或未受精，魚苗寫還要幾天長成幼魚。
  - 需要照顧時顯示 ⚠，例如挨餓的老鼠、今晚會死的魚；懷卵的鱘魚顯示 ✓。循環水養殖系統也畫缸裡的魚的 ⚠ ✓。
  - 新設定：在箱子上顯示動物圖示、顯示動物的性別、顯示動物的年齡和體重、顯示動物的狀態、顯示動物的健康值、顯示生病的老鼠、顯示朊病毒病。
- 老鼠的基因：最後一行寫勾選的基因（一開始是生長速度、預期產仔數、免疫力，例如 `長1.12 仔3.2 免33`），比一般好時綠色、差時紅色；絕育的老鼠改寫灰字「絕育」。新設定：顯示老鼠的基因和絕育、基因顯示哪個值（平均／最佳／最差）、顯示哪些基因。
- 飼料（新設定「顯示飼料」）：牲畜飼料分配器、循環水養殖系統、動物籠寫動物吃得到的熱量和還撐幾晚，例如 `12000kcal (15天)`，剩 3 晚以內橘字。今晚有動物吃不到時紅字、顯示 ⚠，最上面寫原因（缺肉、缺飼料、餵食至 0%）。同時養肉食魚和其他魚的缸，「肉」「飼料」分兩行寫。餵老鼠的分配器裡有鼠肉時多寫一行「鼠肉」。
- 動物籠寫耐久，耐久低時顯示 ⚠、寫「耐久低」；捕鼠夾抓到老鼠時顯示 ✓。
- 渦輪增壓器：可以使用時顯示 ✓（新設定「顯示渦輪增壓器就緒圖示」）；還沒好時寫還要幾天，超科技渦輪增壓器存了兩次以上寫 `×2`。
- 物品（物品頁的新設定）：
  - 顯示還剩幾個：一瓶淨水錠、水培營養片藥瓶、水質檢測試劑盒寫 `5/9` 這樣（空的紅字），一包營養果種子寫還剩幾顆。
  - 顯示DNA資料碟的特性：顏色照遊戲的提示框。
  - 顯示螢光莓的品質：發酵指南裡的說法，也可以改成對酒的加分 `+2`～`-1`。
  - 顯示酒的價值：釀好的酒寫預估價值，例如 `175₡`；發酵中的寫還要幾天。
- 設定改名、搬位置（原本的值都保留）：「箱子上的圖示」改名「在箱子上顯示機器圖示」，和「顯示渦輪增壓器就緒圖示」一起放在機器頁；「長名稱換行」改名「長文字換行」、搬到一般頁，也管DNA資料碟的特性、老鼠的基因這些長行。
- 更新後會多出來的圖示：
  - 原本把「顯示警告圖示」「顯示閒置圖示」「顯示完成圖示」都關掉的，就緒的渦輪增壓器還是會顯示 ✓；不要的話關掉「顯示渦輪增壓器就緒圖示」。
  - 原本把「箱子上的圖示」設成「不顯示」的，新設定「在箱子上顯示動物圖示」照樣從「全部」開始，動物籠、背包、機器區上會出現裡面動物的 ⚠ ✓。
- 設定視窗：沒有作用的設定變灰（例如「狀態圖示」選「不顯示」時，其他圖示的設定）；分頁放不下時用 ◀ ▶ 換頁，設定多的分頁可以捲動。
- 繁中：反應爐的「完好度」改成「完整度」，和繁中 mod 的遊戲提示框一樣。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV16 beta)

- Fish and rats (new Animals and Rats tabs):
  - The first line shows sex (blue ♂, pink ♀), age and weight, then HP when it's below 60% (red below 25%).
  - The second line shows the most important status, e.g. Starving, Toxic Water, Overcrowding 2; pregnant rats also show how far along they are, e.g. `Pregnant 2/3`. Roe show Fertilized or Unfertilized, and fry show how many days until they grow into juveniles.
  - ⚠ when they need attention, e.g. a starving rat or a fish that will die tonight; ✓ on a gravid Sturgeon. Recirculating Aquaculture Systems also show the ⚠ and ✓ of their fish.
  - New settings: Show animal icons on containers, Show animal sex, Show animal age and weight, Show animal status, Show animal health, Show diseased rats, Show prion disease.
- Rat genes: the last line shows the genes you pick (Growth Rate, Expected Litter Size and Immunity at first, e.g. `G1.12 L3.2 I33`), green when better than usual and red when worse; neutered rats show Neutered in gray instead. New settings: Show rat genes and neutering, Gene value (Average / Best / Worst), Genes to show.
- Feed (new setting Show feed): Livestock Feed Dispensers, Recirculating Aquaculture Systems and Animal Cages show the calories the animals can eat and how many nights it lasts, e.g. `12000kcal (15d)`, in orange at 3 nights or less. When some animals can't eat tonight, it turns red with ⚠, and the reason goes at the top (No meat, No feed, Feed up to 0%). Tanks with meat-eating and other fish show Meat and Feed on separate lines. Dispensers that feed rats show Rat meat when they hold rat meat.
- Animal Cages show their durability, with ⚠ and Low durability when it's low; Mouse Traps get ✓ when they caught a rat.
- Turbo Boosters: ✓ when ready to use (new setting Show Turbo Booster ready icon); otherwise the days left until ready, and `×2` on a Hypertech Turbo Booster with two or more charges stored.
- Items (new settings on the Items tab):
  - Show how many are left: a Bottle of Water Purification Tablets, a Hydroponic Nutrient Tablet Bottle and a Water Testing Kit show e.g. `5/9` (red when empty); a Packet of Nutrifruit Seeds shows how many seeds are left.
  - Show DNA Data Disk traits: in the tooltip's colors.
  - Show BloomBerry quality: the words from the Fermenting Guide, or the wine score from `+2` to `-1`.
  - Show wine value: the estimated value of finished wine, e.g. `175₡`, or the days left while it ferments.
- Renamed and moved (your values are kept): Icons on containers is now Show machine icons on containers, on the Machines tab with Show Turbo Booster ready icon; Wrap long names is now Wrap long text, on the General tab, and also wraps long lines such as DNA Data Disk traits and rat genes.
- New icons after the update:
  - If you turned off Show warning icon, Show idle icon and Show done icon, ready Turbo Boosters still get ✓; turn off Show Turbo Booster ready icon if you don't want it.
  - If you set Icons on containers to Off, the new Show animal icons on containers still starts on All, so cages, backpacks and Machine Bays get the ⚠ and ✓ of the animals inside.
- Settings window: settings that have no effect with your other choices are grayed out (e.g. the other icon settings when Status icons is Off); ◀ ▶ switch tabs when they don't all fit, and tabs with many settings scroll.

## v1.5.0（2026-11-24）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV16）

- 新設定「顯示模組加成」（物品頁，一開始是開的）：模組顯示性能、效率、品質三項裡最高的加成，例如 `性能 +16%`（負的是橘字）。機器專用的模組不顯示。
- 設定視窗多了「特殊」分頁，放新設定「忽略沒裝電池的冰箱」（一開始是關的）：電池槽空著的冰箱不顯示狀態圖示，也不寫「缺電」這類原因，適合把冰箱當倉庫用的時候。
- 新設定「顯示液體容器的『沒濾材』」（液體頁，一開始是開的）：關掉時，沒裝濾材的水罐不寫「沒濾材」。原本關掉「顯示耐久度」的，這個也從關開始。
- 修正：換了遊戲語言以後，「物品速覽」設定鈕沒有字。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV16 beta)

- New setting Show module bonuses (Items tab, on at first): modules show their highest bonus among Performance, Efficiency and Quality, e.g. `Perf +16%` (orange when negative). Modules made for one kind of machine aren't shown.
- New Special tab with the setting Ignore Fridges without a battery (off at first): a Fridge with an empty battery slot shows no status icons and no reason such as No power. Useful when you keep Fridges as storage.
- New setting Show "No filter" on liquid containers (Liquids tab, on at first): turn it off to hide No filter on Water Pitchers without a filter. If you had Show durability off, it starts off too.
- Fixed: the Item Quick Info button had no text after you switched the game language.

## v1.4.0（2026-11-23）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV16）

- 機器的狀態圖示：⚠ 是卡住了、Zz 是要補東西才會運作、✓ 是有東西可以收。新設定：狀態圖示（不顯示／按鍵時／一直顯示）、圖示位置、圖示底色、圖示底色不透明度、顯示警告圖示、顯示閒置圖示（不顯示／空機器除外／全部）、顯示完成圖示。
- 新設定「箱子上的圖示」：機器收在箱子裡時，箱子上也看得到它的圖示。
- 設定搬進店裡：按住 Tab，點「物品速覽」設定鈕，或替「打開物品速覽設定」綁一個鍵；改了馬上生效。按鍵與設定鈕的位置在「選項 → 按鍵綁定」的「物品速覽」一區。主選單模組畫面的齒輪變成灰色；1.3.0 的設定會自動搬過來。
- 液體：每種液體都寫液量和量最多的那種液體的比例（例如 98.5%），不只是水。設定改名成「顯示液體量」「顯示純度」「顯示機器裡的液體」。「顯示純度」可以選小數位數（不顯示／整數／小數一位／小數兩位），從 1.3.0 搬過來的照舊兩位。拿掉「總是顯示真實水質」：純度一律是真實的值。
- 充能器：每顆電池的電量一行。
- 機器：今晚不會運作的原因移到最上面。今晚的電力收支是負數時，接著寫電池還撐幾天，例如 `-8kJ (10天)`。接電流轉換器時，電那行改寫今晚的電費（白天按一下用一次的機器寫用一次的價錢）。
- 新設定「水培礦物質範圍警告」：水培系統的水不在種子的範圍內時，寫「礦物質太少」或「礦物質太多」，並顯示 ⚠。
- 新設定「顯示反應爐」：簡易微型核反應爐顯示完好度、存的電，今晚會爆炸時寫「今晚爆炸」並顯示 ⚠。
- 「顯示耐久度」也管濾材：水罐、循環水養殖系統顯示濾材的耐久。
- 新設定「顯示藥品純度」：藥品顯示純度，例如 `88%`。
- 名稱會閃開狀態圖示，不被蓋住。新設定「資訊框不透明度」。
- 「長名稱換行」改成一開始就打開（新玩家、按「恢復預設」時）；從 1.3.0 搬過來的設定照舊。
- 效能：全店的資訊（今晚的充電、箱子裡的機器）存起來，有變動時才重算，不再每 0.25 秒全部重讀。
- 也支援 beta 分支的 VERSION 100-REV16。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV16 beta)

- Status icons on machines: ⚠ when it's stuck, Zz when it needs something before it can run, ✓ when there's something to collect. New settings: Status icons (Off, With key, Always), Icon position, Icon background, Icon background opacity, Show warning icon, Show idle icon (Off, Except empty, All) and Show done icon.
- New setting Icons on containers: machines stored in a container show their icons on the container too.
- Settings moved into the shop: hold Tab and click the Item Quick Info button, or bind a key to Open Item Quick Info settings. Changes apply right away. The keys and where the button goes are in Options → Key Binds, in the Item Quick Info section. The gear on the Mods screen is now gray; your settings from 1.3.0 carry over.
- Liquids now show the volume and the main liquid's share (e.g. 98.5%) for any liquid, not just water. The settings are now Show liquid volume, Show purity and Show liquid in machines. Show purity now lets you pick the decimals (Off, Whole number, 1 decimal, 2 decimals); settings carried over from 1.3.0 keep 2 decimals. Always show real water purity is removed: purity is always the real value.
- Rechargers: each battery's energy on its own line.
- Machines: why it won't run tonight is now at the top. When tonight's net energy is negative, it also shows how many days the battery lasts, e.g. -8kJ (10d). With a Current Converter, the power line shows tonight's cost (or the price of one use, for machines you use during the day).
- New setting Hydroponic mineral range warning: a Hydroponic System shows Low minerals or High minerals, with ⚠, when the water is outside the seed's range.
- New setting Show reactor: the Makeshift Micro Nuclear Reactor shows its integrity, stored charge, and Explodes tonight with ⚠.
- Show durability now also covers filters, on Water Pitchers and the Recirculating Aquaculture System.
- New setting Show drug purity: drugs show their purity, e.g. 88%.
- Names move aside so status icons don't cover them. New setting Info box opacity.
- Wrap long names now starts on for new players (and after Reset tab); settings carried over from 1.3.0 keep what you had.
- Performance: the shop-wide info (tonight's charge, the machines in containers) is kept and only rebuilt when items move, instead of being re-read every quarter second.
- Also supports the 100-REV16 beta.

## v1.3.0（2026-11-18）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV15）

- 文字大小多一級 ExtraLarge（特大），「文字大小」和「名稱文字大小」都可以選。
- 名稱位置拆成兩個設定。「名稱位置（資訊框未顯示時）」管沒按鍵、只顯示名稱的時候（要打開「總是顯示名稱」），可以選 Top（物品上方置中）、Center（物品中間）、BottomLeft（物品左下角）；「名稱位置（資訊框顯示時）」就是原本的名稱位置。原本選 InfoBox 的，未顯示時自動設成 BottomLeft，畫面和以前一樣。
- 新設定「長名稱換行」（一開始是關的）：打開時，比物品寬的名稱會換行，寬度不超過物品。
- beta 分支 100-REV15：反應爐的升級樹點了 Industrial Power（工業電力）以後，能量陣列、充能器今晚會充的電照遊戲加倍顯示（+4kJ、+6kJ）。
- 也支援 beta 分支的 VERSION 100-REV15。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV15 beta)

- New text size ExtraLarge, for both Text size and Name text size.
- Name position is now two settings. Name position (info box hidden) is for when only names are on screen without the key (needs Always show names): Top (centered at the top), Center (middle of the item) or BottomLeft (bottom-left corner). Name position (info box shown) is the old Name position. If you had InfoBox, the new setting starts at BottomLeft, so names stay where they were.
- New setting Wrap long names (off at first): names wider than the item wrap onto more lines to stay within the item's width.
- 100-REV15 beta: once a reactor's upgrade tree has Industrial Power, tonight's charge from PowerBlocs and Rechargers shows doubled (+4kJ, +6kJ), as the game does.
- Also supports the 100-REV15 beta.

## v1.2.0（2026-11-15）

對應遊戲版本：正式版 1.0（VERSION 100-REV13，也支援 beta 分支的 100-REV14）

- 資訊框和設定的文字多了俄文、德文、日文、法文、西班牙文、波蘭文，跟著遊戲的語言切換。
- 英文的剩幾天照單複數寫：1 day、3 days（原本是 3day）。
- 金屬錠的純度在英文、德文、法文、西班牙文、俄文、波蘭文只寫等級（例如 Very High，原本是 Very High Purity），比較不會被旁邊的框或物品欄的邊框蓋住。
- 也支援 beta 分支的 VERSION 100-REV14。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13; also the 100-REV14 beta)

- Info boxes and settings are now also in Russian, German, Japanese, French, Spanish and Polish, following the game's language.
- Days left in English now uses singular and plural: 1 day, 3 days (was 3day).
- Metal Ingot purity now shows only the grade in English, German, French, Spanish, Russian and Polish (e.g. Very High instead of Very High Purity), so it's less often covered by other info boxes or the inventory edge.
- Also supports the 100-REV14 beta.

## v1.1.0（2026-11-13）

對應遊戲版本：正式版 1.0（VERSION 100-REV13）

- 新設定「總是顯示名稱」（Names 段，一開始是關的）：打開後名稱不用按鍵、一直顯示，其他資訊照舊按鍵才顯示。料斗自動編的號碼（#1、#2…）照舊只在按鍵時顯示。
- 畫在物品上的框改叫「資訊框」，免得和遊戲的標籤印表機搞混：設定的段落 Labels 改名 General，名稱位置的選項 Label 改名 InfoBox（原本選 Label 的會自動換成 InfoBox）。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13)

- New setting Always show names (Names section, off at first): names stay on screen without the key; the other info still needs the key. Hopper numbers the game assigns (#1, #2…) still show only with the key.
- The boxes drawn on items are now called info boxes, so they aren't mixed up with the game's Labeler: the Labels section of the settings is now General, and the Name position option Label is now InfoBox (a saved Label switches to InfoBox automatically).

## v1.0.1（2026-11-09）

對應遊戲版本：正式版 1.0（VERSION 100-REV13）

- 效能：顯示標籤時，物品多的店不再每 0.25 秒卡一下。找畫面上的物品改成只看開著的地方，不再連關著的箱子裡的物品也看過一遍。

**English**

Supported game version: full release 1.0 (VERSION 100-REV13)

- Performance: while the labels are shown, shops with many items no longer hitch every quarter second. Finding the items on screen now only looks at what's open, instead of also going through everything in closed containers.

## v1.0.0（2026-11-08）

對應遊戲版本：正式版 1.0（VERSION 100-REV12）

首次發布。

- 按住一個鍵（預設 Tab，可以在「選項 → 按鍵綁定」改）在畫面上的物品身上顯示資訊，放開就消失；設定可以改成按一下切換（Toggle）。
- 水容器：水量、水質（預設顯示真實水質，設定可以改回照遊戲的規則：掃描過的顯示百分比，其他顯示 ?）。
- 電池：電量、今晚會充多少（綠字）。
- 機器：電量（不夠今晚用時變紅）、今晚的電力收支（增加綠字、減少橘字）、今晚不會運作的原因（含缺電）、還要幾天完成、輸出區的成品數、機器裡的水。
- 任何物品：耐久度、金屬錠純度、使用次數、贓物熱度。
- 取過名稱的箱子、機器和其他物品顯示名稱，位置與大小可以改。
- 每種資訊一個開關；文字大小、每行開頭用短的字還是長的詞可以改，一格寬的物品放不下時自動改用短的字或拆成兩行。

**English**

Supported game version: full release 1.0 (VERSION 100-REV12)

Initial release.

- Hold a key (Tab by default, change it in Options → Key Binds) to show info on the items on screen; release to hide. The settings can switch it to press to toggle.
- Water containers: volume and purity (real purity by default; the settings can switch back to the game's rules: scanned water shows the exact %, other water shows ?).
- Batteries: energy left and tonight's charge (in green).
- Machines: power (red when it's not enough for tonight), tonight's net energy (green when up, orange when down), why it won't run tonight (including No power), days left, output count, and the water inside.
- Any item: durability, Metal Ingot purity, uses left, stolen heat.
- Names of containers, machines and other items you named, with adjustable position and size.
- A switch for each kind of info; adjustable text size and short or long line prefixes, and labels on items one cell wide switch to short words or split into two lines when they don't fit.
