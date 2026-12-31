# Probably Stolen 物品速覽 mod（Item Quick Info）

*Probably Stolen* 的 mod：按住一個鍵（預設 Tab），畫面上的物品身上直接顯示重點資訊：液體量、純度與名稱、電量、今晚的電力收支、機器今晚不會運作的原因、還要幾天完成、耐久度、使用次數、贓物熱度、違禁品等級、模組加成、魚和老鼠的狀態與基因、飼料還撐幾晚、食物的熱量、音樂卡帶的曲名、報廢機器還有幾個零件沒拆、槍械數值、3D印表機晶片的名稱、彈藥的口徑，還有你取的名稱；放開就消失。機器和動物身上另有狀態圖示：⚠ 要處理、Zz 要補東西、✓ 可以收。

對應遊戲版本：正式版 1.0（VERSION 102-REV2）

下載：[Steam 工作坊](https://steamcommunity.com/sharedfiles/filedetails/?id=3836004383)（訂閱就好，見下面「安裝」）、[Nexus Mods](https://www.nexusmods.com/probablystolen/mods/1570)，或 GitHub 的 [Releases](https://github.com/dbfoxtw/probably-stolen-mods/releases)（找標題是 Item Quick Info 的最新版，標記 `item-quick-info-v…`）。版本紀錄見 [CHANGELOG.md](CHANGELOG.md)。

程式由 Claude 撰寫、GPT 審查，功能設計與實機測試由作者進行。如果有任何 bug 歡迎回報（[Issues](https://github.com/dbfoxtw/probably-stolen-mods/issues)、[工作坊頁面](https://steamcommunity.com/sharedfiles/filedetails/?id=3836004383)的留言，或 Nexus 頁面的 Bugs 分頁）。

> A mod for *Probably Stolen*: hold a key (Tab by default) to show key info right on the items on screen, such as liquid volume, purity and name, battery charge, tonight's net energy, why a machine won't run tonight, days left, durability, uses left, stolen heat, contraband level, module bonuses, the status and genes of fish and rats, how long the feed lasts, food calories, Music Cassette tracks, the parts left in Ruined Machines, firearm stats, 3D Printer Chip names, ammo calibers, and the names you gave things. Release to hide. Machines and animals also get status icons: ⚠ needs fixing, Zz needs something, ✓ ready to collect. See [English](#english) below.

## 功能

- **按住顯示**：在店鋪畫面按住 **Tab**，畫面上看得到的物品身上出現資訊框，放開就消失。店裡的格子、開著的箱子和機器視窗、櫃檯上客人的東西都算；拖著的物品不顯示。
  - 也可以在設定改成按一下顯示、再按一下消失（「按鍵方式」選「切換」）；讀檔、回主選單時自動關掉。
  - 打字中（遊戲或其他 mod 的輸入框）、正在設定按鍵時不會出現（設成一直顯示的名稱與狀態圖示照樣顯示）。
- **狀態圖示**：機器的右上角畫一個小圖示。⚠ 是需要處理（例如缺電、產出滿了），Zz 是要補東西才會運作（例如缺料、沒容器），✓ 是有東西可以收。
  - 一開始跟著資訊框一起出現，也可以改成一直顯示；可以挑要畫哪幾種、放右上角還是右下角。沒放任何東西的空機器一開始不畫 Zz（熔爐只放了助熔劑也算空的）。
  - 機器收在箱子裡（例如機器區）時，箱子上也畫裡面機器的圖示（設定「在箱子上顯示機器圖示」）；自動屠宰機裝在動物籠、循環水養殖系統裡時，籠子和養殖系統上也一樣。魚和老鼠的圖示見下面「魚和老鼠」。
  - 裝了濾材的水罐，濾材耐久用完時畫 ⚠。
  - 設定打開「忽略沒裝電池的冰箱」時，電池槽空著的冰箱（例如拿來當倉庫用的）不畫圖示、不寫原因。
  - 設定打開「水分收集器裝滿才打勾」時，水分收集器的容器裝滿了才畫 ✓（關著時有水就畫）。
- **液體**：液量（ml，也可以在設定改成滿 1 公升的寫 L，例如 `3.8L`）、純度（量最多的那種液體佔多少）與它的名稱。水寫的是等級，例如 `幽靈水 97.2%`（關掉「顯示水的等級」就寫「水」；純度不到 35% 的沒有等級，照寫「水」），其他液體寫名稱，例如 `酒精 95.0%`。名稱太長的用簡稱；同一行放不下時，名稱自己一行。名稱可以在設定改成寫在純度後面或不寫。純度是真實的值，不用水質掃描器檢測；想要擁有工具才看得到，打開設定的「掃描器」分頁（見下面「設定」）。
- **電池**：剩下的電量（kJ，也可以在設定改成 %）；今晚會充電時，上面用綠字顯示會充多少，例如 `+4kJ`。充能器裡的電池每顆一行。
- **機器**：
  - 今晚不會運作的原因（橘字，排在最上面），例如缺料、缺電、產出滿了。一開始只寫第一個，可以在設定改成最多寫 2 個或 3 個，這時缺電一定會寫到，排在最後。
  - 還要幾天完成，例如 `剩3天`。
  - 電量：機器的電池剩下的電，不夠今晚用時變紅（電量單位選 % 時寫成 `電力 41%`）。接了電流轉換器時改寫今晚的電費（白天按一下用一次的機器，寫用一次的價錢）。電池槽裡的電流轉換器也寫同樣的電費；自動販賣機、自動售水機本身不畫資訊框，它們的電費只看得到這裡。
  - 今晚的電力收支（會充進來的減掉會用掉的），在電量上面：增加是綠字，例如 `+4kJ`；減少是橘字，括號裡是電池還撐幾天，例如 `-8kJ (10天)`。
  - 輸出區的成品數（進料斗、出料斗不算；彈藥復裝機的子彈和洗好的彈殼加在一起）。自動屠宰機裝在動物籠、循環水養殖系統裡時，籠子和養殖系統上也寫。
  - 機器裡的液體的液量與純度。
  - 水培系統：水裡的礦物質不在種子的範圍內時，寫「礦物質太少」或「礦物質太多」，並畫 ⚠。
  - 簡易微型核反應爐：完整度、存的電；今晚會爆炸時寫「今晚爆炸」，並畫 ⚠。
  - 渦輪增壓器：可以使用時畫 ✓（高級、超科技的在狀態是「就緒」時；一次性的沒有狀態，「顯示渦輪增壓器就緒圖示」選「全部」時一直畫，選「高級與超科技」時不畫）；還沒好時寫還要幾天，超科技的存了兩次以上寫 `充能 2`。
  - 心智重編儀：充能（`充能 3`）與冷卻還剩幾天（`剩5天`）；冷卻結束、充能也夠用時畫 ✓（客人賣的不畫）。
  - 模組編程器：充能，例如 `充能 2/6`（超科技版沒有上限，寫 `充能 8`）；至少能改寫 1 次（狀態是「就緒」）時畫 ✓（客人的不畫）。
  - 回收機、拆解機：輸入區沒有東西（拆解機是沒有自己的報廢機器）時寫「缺料」；回收機另外寫還要幾天回收完，例如 `剩3天`（壓塊照裡面的份數算）。
  - 彈藥復裝機：開不了新的一發時寫缺哪一樣（缺彈頭、缺火藥、缺彈殼、缺底火）；`彈藥2天` 是材料全部用完要幾晚，`清洗3天` 是舊彈殼全部洗完要幾晚。今晚有事做而電不夠時，最上面寫「缺電」。
  - 再包裝機：旁邊沒有碰到的自己的贓物時寫「沒有贓物」。
  - 3D印表機：插著的晶片的短名（淡藍字），寫在原因下面、剩幾天上面，例如 `紅點`；可編程晶片寫選用中的配方。
  - 密碼解序器：裝著的晶片是哪一種（例如 `指揮`，在進度下面）；正在解序時，寫的是正在做哪一種鑰匙卡。
  - 放在隱蔽儲物格裡的充能器、能量陣列、電流轉換器、幻影投影機不算今晚會運作：不算充電、耗電，不寫電費與「缺電」。
- **模組**：
  - 性能、效率、品質三項裡最高的加成，例如 `性能 +16%`（負的是橘字），寫在模組最寬的那一排。
  - 模組附帶的效果，一個一行寫在加成上面，例如 `過載`（劣質、過載、退化是橘字）。「顯示模組加成」選「數值」時只寫加成；「顯示哪些模組效果」可以挑要寫哪幾種；「模組的字」選「縮寫」會把加成和效果縮短，例如 `側掛 性 +16%`。
  - 機器專用的模組（例如DNA編輯器的模組）寫淡藍的短名，例如 `穩定`；精準提取模組記住特性後寫 `精準 (特性)`。
  - 節點和其他模組一樣寫最高的加成（全部是負的時寫最不負的那項）；節點自己的效果不寫。
  - 自學習模組寫會長的那一項，還沒長出數值時寫 +0，例如 `性能 +0%`。
- **任何物品**：耐久度（剩 1/4 以下變橘色；水罐、循環水養殖系統顯示裡面濾材的耐久，水罐沒裝濾材時寫「沒濾材」）、金屬錠的純度等級、藥品的純度（例如 `88%`）、還能用幾次（用完變紅）、贓物的熱度（紅字，排在最上面；貼著今晚會運作的再包裝機時，後面用綠字寫今晚會降多少，例如 `熱度 60% -16`）、違禁品的等級（淺紅字，在熱度下面，例如 `違禁 高`；四級是低、中、高、極，可以在設定改成只寫中級或高級以上）。
- **個別物品**：
  - 一瓶淨水錠、水培營養片藥瓶、水質檢測試劑盒寫還剩幾個，例如 `5/9`（空的紅字；試劑盒只算沒用過的試紙）；一包營養果種子寫還剩幾顆。
  - 壓塊（廢金屬壓塊、垃圾壓塊、螺絲盒…）寫裡面有幾份，例如 `12/20`；廢料壓塊機、零件整理器、繞線器寫裡面放了什麼，一種一行，例如 `廢金屬 25/40`（還有散裝的材料時接著寫 `+3`，空的寫「空」）。
  - DNA資料碟：特性（顏色照遊戲的提示框），下一行是剩餘次數。
  - 螢光莓：品質（發酵指南裡的說法，例如「過熟」），也可以在設定改成對酒的加分 `+2`～`-1`。
  - 酒：還沒開始發酵的酒瓶寫缺什麼（「缺水」「缺莓」），都不缺寫「可釀」，可以在設定改成寫釀酒分數，例如 `+7`；發酵中的寫等級（遊戲等級名稱的簡稱，由好到差是瓊漿、臻品、量產、手工、劣釀、難喝；用合成酵母釀的寫「假酒」）和還要幾天，可以在設定改成只寫天數；釀好的寫預估價值，例如 `175₡`。
  - 食物和飼料：熱量，例如 `1200kcal`（魚卵、魚苗不寫）。
  - 音樂卡帶：曲名和狀態（完好、受損、損壞），曲名在最下面一行。客人擺在檯面上賣的卡帶，店裡（含卡帶播放器、停放的隱蔽儲物格）已經有同一首時寫灰字「已有」；可以在設定改成要狀態一樣才算，或不顯示。
  - 密碼解序器晶片：是哪一種（指揮、治安、醫療、工程、補給、服務）。
- **報廢機器**：由上往下寫哪一處還沒打開（淡藍字「內部未開」「暗格未開」；整台沒打開過寫「未打開」）、鎖住暗格的刷卡器要哪張卡（淡藍字，例如「工程卡」）、還有幾個零件沒拆（例如 `零件 12`：已經打開的部分裡拆解機還會拿走的東西都算，一個物品算 1 個）。報廢機器上不畫狀態圖示，裡面的東西也不算進箱子的圖示。
- **槍械與彈藥**（「槍械」分頁）：
  - 槍械：狀態（全新、極佳、良好、一般、較差）、裝著的消音器（「消音器」或「簡易消音器」）、口徑和大小同一行（例如 `10mm　大小 14`；口徑是淡藍字，大小是裝上槍械模組後佔幾格），下面是火力、風格、可靠性、後坐力控制、人體工學、精準度，兩項一行、第二欄對齊（長前綴 `火力 風格 可靠 後坐 工學 精準`，短的 `火 風 靠 後 工 準`）；比槍原本的值高是綠字、低是橘字。客人拿來的槍、商人賣的槍也寫。
  - 槍械模組：讓哪幾項變好（綠字一行）、變差（橘字一行），例如 `風格+精準+`、`工學-`；裝在槍上（打開槍的改裝視窗）時也寫。共用一張圖的特殊模組只寫加減。「顯示槍械模組的加減」選「只寫最好的」時，只寫提高最多的一項。
  - 3D印表機晶片：它印的東西的短名（淡藍字），例如 `紅點`、`.22槍`（一次印 2 把的下一行寫 `×2`）；彈藥零件的晶片寫兩行，例如 `彈頭`／`.22AP`。可編程晶片寫選用中的配方。客人擺在檯面上賣的晶片，店裡（含印表機裡、停放的隱蔽儲物格）已經有同一種時，在短名上面寫灰字「已有」；可以在設定改成只算實體的晶片（不算可編程晶片存著的配方），或不顯示。
  - 彈藥：口徑與種類的代碼（淡藍字），例如 `.22AP`、`10NL`、`12G`、`25HE`（AP＝穿甲、NL＝非致命或低致命、HE＝高爆、AB＝空炸、G＝號）；彈頭寫它會做成的子彈的代碼，彈殼箱和用過的彈殼寫口徑，都在「剩餘 N」上面。
- **魚和老鼠**：
  - 性別（藍色 ♂、粉色 ♀）、年齡；魚寫肉量（宰殺時拿到的肉的熱量，例如 `420kcal`；也可以在設定改成寫體重或都寫），老鼠寫體重；健康值低於 60% 時接著寫 HP（低於 25% 紅字）。死掉的老鼠只寫體重（有朊病毒病的多一行「朊病毒病」），死掉的魚只寫剩餘的肉量或體重。
  - 那行上面寫最要緊的一個狀態，例如挨餓、水體有毒、過度擁擠 2；懷孕的老鼠接著寫進度，例如 `懷孕 2/3`。魚卵寫已受精或未受精，魚苗寫還要幾天長成幼魚。
  - 老鼠的最後一行：勾選的基因（一開始是生長速度、預期產仔數、免疫力，例如 `長1.12 仔3.2 免33`），比一般好時綠色、差時紅色；絕育的老鼠改寫灰字「絕育」。
  - ⚠：魚是遊戲提示框裡紅字、橘字的狀態（例如挨餓、窒息中；恢復中除外）；老鼠是挨餓、過度擁擠 2 級以上、HP 低於 25%（生病、朊病毒病可以在設定改成也畫 ⚠）。懷卵的鱘魚畫 ✓。
  - 循環水養殖系統也畫缸裡的魚的 ⚠ ✓；動物籠、背包、機器區這些箱子也畫裡面動物的圖示（設定「在箱子上顯示動物圖示」），動物籠放在機器區裡時，機器區上也畫籠子的圖示。
  - 動物籠寫耐久，耐久低時畫 ⚠、寫「耐久低」。捕鼠夾抓到老鼠時畫 ✓。
- **飼料**：牲畜飼料分配器、循環水養殖系統、動物籠寫動物吃得到的熱量和還撐幾晚，例如 `12000kcal (15天)`；剩 3 晚以內橘字。
  - 今晚有動物吃不到時紅字、畫 ⚠，最上面寫原因：缺肉、缺飼料或「餵食至 0%」。
  - 同時養肉食魚和其他魚的缸寫兩行，例如 `肉 300kcal (8天)`、`飼料 4700kcal (40天)`；只養肉食魚的缸寫「肉」那行。
  - 餵老鼠的分配器裡有鼠肉時，在飼料那行上面多寫一行橘字，例如 `鼠肉 1340`（朊病毒病的設定可以改成也畫 ⚠）。
  - 設定「飼料那行顯示」可以改成只寫熱量（`12000kcal`）或只寫天數（`飼料 15天`；沒有動物吃時不寫）。
- **名稱**：你取過名稱的箱子、背包、機器和其他物品，用淺藍色顯示在物品上方置中，會讓開右上角的狀態圖示；按鍵顯示資訊時，也可以在設定改成放在物品下方，或資訊框的第一行。
  - 出門時「選擇要攜帶的背包」的視窗裡，背包也畫你取的名稱。
  - 設定打開「總是顯示名稱」，名稱就不用按鍵、一直顯示，其他資訊照舊按鍵才顯示。料斗自動編的號碼（#1、#2…）照舊只在按鍵時顯示。只顯示名稱時的位置另外設定，可以放在物品上方置中、中間、下方置中、左上角或左下角。
  - 「長文字換行」（一開始是開的）：比物品寬的名稱和資訊框裡的長行（例如DNA資料碟的特性、老鼠的基因）會換行，寬度不超過物品。
- **字的大小與寫法**：文字大小、文字粗細（「自動」只把小的字加粗）、每行開頭用短的字（`成 7`）還是長的詞（`成品 7`）、資訊框的底有多不透明，都可以在設定改。一格寬的物品放不下時，那個資訊框自動改用短的字，還放不下就拆成兩行。
- **只佔一格的物品**：「顯示1×1物品的資訊」可以挑哪幾種要顯示資訊框（彈藥、槍械模組、3D印表機晶片、藥品、液體容器、食物、魚卵、其他，一開始全部顯示）。沒勾的只剩你取的名稱和狀態圖示。
- **行的順序**：每種物品每次都有、用來認的那行（電量、液量、加成、曲名、性別年齡體重…）放在資訊框最下面，並排的同種物品對得齊；原因、熱度、狀態這類有條件才出現的行疊在上面。資訊框也可以在設定改放左上角，這時並排的不一定對得齊。

名稱、資訊框和狀態圖示都是這個 mod 加的，不是遊戲本身的功能；有問題請回報給本 mod，不要回報給遊戲開發者。

## 設定

**打開設定**：在店裡按住 Tab，點畫面右上角的「物品速覽」設定鈕（第一次進店時會有提示）；也可以替「打開物品速覽設定」綁一個鍵，按一下打開、再按一下關掉。改了馬上生效，不用按套用、不用重開遊戲。主選單「模組」畫面的齒輪是灰的（1.4.0 起設定不在那裡）。

**按鍵與設定鈕的位置**：遊戲的「選項」（主選單或店裡按 Esc 都打得開），「按鍵綁定」後面的「物品速覽」一區：

- 顯示物品資訊：預設 Tab。
- 打開物品速覽設定：一開始沒有綁。
- 設定鈕的位置：右上角、左上角、右下角、左下角或不顯示。

按鍵是點一下那列、再按想用的鍵，按套用就生效；Esc 和其他列已經用掉的鍵，遊戲會擋下來。

**設定視窗**左邊有 11 個分頁，設定多的分頁可以捲動。分頁、設定名稱和選項的字都跟著遊戲語言（下表是繁中）。設定名稱後面的 ⓘ，滑鼠指著就看得到說明。沒有作用的設定是灰的（例如「狀態圖示」選「不顯示」時，其他圖示的設定）。右下角的「恢復預設」只把這一頁改回預設（按一下變成「確定？」，再按一次才算）。

| 分頁 | 設定 |
|---|---|
| 一般 | 按鍵方式（按住／切換）、每行開頭的字（短／長）、文字大小（小／中／大／特大）、文字粗細（自動／一般／粗）、長文字換行、顯示1×1物品的資訊（清單）、資訊框位置（左下角／左上角）、資訊框不透明度 |
| 名稱 | 總是顯示名稱、名稱位置（資訊框未顯示時：上方／置中／下方／左上角／左下角）、名稱位置（資訊框顯示時：上方／下方／資訊框）、名稱文字大小、顯示箱子名稱、顯示機器名稱、顯示其他物品名稱 |
| 液體 | 顯示液體量（不顯示／空容器除外／一直顯示）、液體量單位（ml／L）、顯示純度、顯示液體名稱（不顯示／純度前／純度後）、顯示水的等級、顯示液體容器的「沒濾材」、顯示機器裡的液體 |
| 電池 | 電量單位（kJ／%）、顯示電池電量、顯示今晚會充多少電 |
| 機器 | 在箱子上顯示機器圖示（不顯示／只有警告／警告和閒置／全部）、顯示電量、顯示今晚的電力收支、顯示今晚不會運作的原因（不顯示／1 個／最多 2 個／最多 3 個）、顯示進度、顯示輸出區的成品數、顯示反應爐、顯示渦輪增壓器就緒圖示（不顯示／高級與超科技／全部）、顯示模組編程器、顯示心智重編儀、水培礦物質範圍警告、忽略沒裝電池的冰箱、水分收集器裝滿才打勾 |
| 狀態圖示 | 狀態圖示（不顯示／按鍵時／一直顯示）、圖示位置（右上角／右下角）、圖示底色（深色／淺色）、圖示底色不透明度、顯示警告圖示、顯示閒置圖示（不顯示／空機器除外／全部）、顯示完成圖示 |
| 物品 | 顯示贓物熱度、顯示違禁品等級（不顯示／全部／中級以上／高級以上）、顯示使用次數、顯示還剩幾個、顯示報廢機器狀態、顯示耐久度、顯示金屬錠純度、顯示藥品純度、顯示模組加成（不顯示／數值／數值＋效果）、顯示哪些模組效果（清單）、模組的字（一般／縮寫）、顯示特殊模組名稱、顯示密碼解序器晶片種類、顯示DNA資料碟的特性、顯示螢光莓的品質（不顯示／品質／釀酒加分）、顯示釀酒前的狀態（不顯示／缺料／缺料和分數）、顯示酒的價值和等級（不顯示／價值／價值和等級）、顯示熱量、顯示音樂卡帶的曲名、顯示音樂卡帶的「已有」（不顯示／一樣或更好／同一狀態） |
| 動物 | 在箱子上顯示動物圖示（不顯示／只有警告／全部）、顯示動物的性別、顯示動物的年齡、顯示魚的體重和肉量（不顯示／體重／肉量／都寫）、顯示動物的狀態、顯示動物的健康值、顯示飼料（不顯示／只有警告／全部）、飼料那行顯示（熱量和天數／熱量／天數） |
| 老鼠 | 顯示老鼠的體重、顯示生病的老鼠（不顯示／只寫字／寫字並顯示警告）、顯示朊病毒病（同左）、顯示老鼠的基因和絕育（不顯示／只顯示絕育／顯示基因或絕育）、基因顯示哪個值（平均／最佳／最差）、顯示哪些基因（清單） |
| 槍械 | 顯示3D印表機晶片名稱、顯示3D印表機晶片的「已有」（不顯示／只算晶片／含可編程）、顯示彈藥的口徑與種類、顯示槍械口徑、顯示槍械數值、顯示槍械狀態、顯示槍械的消音器、顯示槍械大小、顯示槍械模組的加減（不顯示／只寫最好的／全部） |
| 掃描器 | 要求有水質掃描器、要求有成分光譜儀、要求有基因掃描器、要求有植物分析儀 |

開關一開始只有「總是顯示名稱」「忽略沒裝電池的冰箱」「水分收集器裝滿才打勾」與「掃描器」頁的四個是關的，其他都是開的。

設定、按鍵與設定鈕的位置存在存檔資料夾（`%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen`）的 `ModData\dbfoxtw_item-quick-info\settings.json`。從 1.3.0 以前的版本更新的，第一次開遊戲時舊的設定（`ModConfigs\dbfoxtw.item-quick-info.json`）會自動搬過來，之後不再讀寫那個舊檔。

## 語言

資訊框、設定視窗、遊戲選項裡的三列和提示的字跟著遊戲語言：英文、簡中（有裝[繁中 mod](https://steamcommunity.com/sharedfiles/filedetails/?id=3828909380) 時是繁中）、俄文、德文、日文、法文、西班牙文、波蘭文，其他語言是英文。

## 安裝

不需要任何權限，啟用時不會跳出權限確認。

**從 Steam 工作坊**：在[工作坊頁面](https://steamcommunity.com/sharedfiles/filedetails/?id=3836004383)訂閱，開遊戲後在主選單的「Mods」（模組）畫面啟用「Item Quick Info」、照提示重開遊戲。更新由 Steam 自動處理。

**手動安裝（GitHub 或 Nexus 的壓縮檔）**：

**找到遊戲資料夾**：Steam 遊戲庫 → 在 Probably Stolen 上按右鍵 → 管理 → 瀏覽本機檔案。開啟的資料夾裡有 `Probably Stolen.exe`，以下說的「遊戲資料夾」都是這裡。

1. 從 [Releases](https://github.com/dbfoxtw/probably-stolen-mods/releases) 找標題是 Item Quick Info 的最新版（標記 `item-quick-info-v…`），下載 Assets 底下的 `ProbablyStolen-ItemQuickInfo-<版本>.zip`；或從 [Nexus Mods](https://www.nexusmods.com/probablystolen/mods/1570) 的 Files 分頁下載。
2. 關閉遊戲，把壓縮檔裡的 `dbfoxtw.item-quick-info` 資料夾**解壓縮到遊戲資料夾的 `Mods` 資料夾裡**（解壓後是 `Mods\dbfoxtw.item-quick-info\manifest.xml`）。
3. 開遊戲，在主選單的「Mods」（模組）畫面啟用「Item Quick Info」，再重開遊戲。
4. 讀檔進到店鋪畫面，按住 Tab。

更新 mod 時：關閉遊戲，刪掉舊的 `Mods\dbfoxtw.item-quick-info` 資料夾，再重做第 2 步（遊戲只載入 `manifest.xml` 列出的檔，舊版留下的檔可能讓遊戲不能啟用 mod）。設定和按鍵都會保留。

手動裝在 `Mods` 裡的和工作坊訂閱的同時都有時，遊戲用手動裝的那份（模組畫面上會註明）；改用工作坊版時，先刪掉 `Mods\dbfoxtw.item-quick-info` 資料夾。

## 移除

關閉遊戲，刪除遊戲資料夾裡的 `Mods\dbfoxtw.item-quick-info` 資料夾（或在模組畫面停用；從工作坊訂閱的就取消訂閱）。要清乾淨的話，再刪掉存檔資料夾（`%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen`）裡的 `ModData\dbfoxtw_item-quick-info` 資料夾；用過 1.3.0 以前版本的，還有 `ModConfigs\dbfoxtw.item-quick-info.json`。

## 存檔

**不讀寫遊戲的存檔檔案**，也不改任何物品：只讀物品身上的資訊、畫自己的資訊框與圖示。mod 自己存的只有上面的 `settings.json`（設定、按鍵、設定鈕與設定視窗的位置、第一次進店的提示看過沒），不會跟著 Steam 雲端同步（雲端只同步遊戲的存檔）；換電腦時沒複製過去，只是設定回到一開始的樣子。

## 已知限制

- **剩幾天**照機器現在的作業速度算，假設之後每晚都會運作。模組效果（例如過載、退化）之後改了速度，天數會跟著變；中途缺料、缺水、沒電停下來的晚上也不算。
- **電池還撐幾天**假設之後每晚的收入和耗電都和今晚一樣。
- **飼料還撐幾晚**假設之後每晚的動物都和現在一樣：之後生出來、長大、死掉的不算。
- **原因與收支**只看機器裡現在的東西：接了進料斗的機器，材料格空著時會寫缺料、收支也不扣今晚的耗電，就算料斗晚上會補上。
- **電流轉換器的電費**是每台各自的價錢，好幾台加起來，可能和遊戲晚上實際收的差一點。
- 名稱或資訊框比物品寬時（長名稱、大字）會伸出物品外，蓋住旁邊的物品；物品在格子邊緣時，伸出去太多的部分會被裁掉。名稱在物品上方時，一格高的物品的名稱和資訊框會疊在一起。「長文字換行」開著時，窄的物品上長名稱會變成好幾行，蓋住上下的物品。
- 名稱位置選「資訊框」、資訊框高到物品的上緣時，右上角的狀態圖示可能蓋住第一行名稱的最後一個字。
- 取過名的模組，加成寫在最上面那一排時（例如橫放的 L、T 形），名稱可能蓋住加成。
- 別的 mod 用自己的介面開的視窗（不是遊戲的視窗，例如某些 mod 自己做的倉庫畫面）裡的物品，不畫名稱與資訊框。遊戲的儲存區、容器，以及別的 mod 照遊戲的方式加的容器照常顯示。
- 遊戲之後如果改了物品或機器的做法，要等 mod 更新。

## 相容性

- [一鍵關窗（Close All Windows）](https://steamcommunity.com/sharedfiles/filedetails/?id=3829075091)、[視窗分頁（Window Tabs）](https://steamcommunity.com/sharedfiles/filedetails/?id=3829640155)：一起測過，鎖頭和分頁條不會被蓋住。
- Steam 工作坊的「容器与标签切换 / Container & Tab Switch」也用 Tab：一起裝時，把其中一個改成別的鍵。
- 其他也在物品身上畫標示的 mod（例如一直顯示水量、電量的）一起裝時，兩邊的標示可能疊在同一個物品上。

## 從原始碼建置（開發者）

一般玩家請看上面的「安裝」，不需要建置。

需要 Windows、Python 3.10 以上（只用標準函式庫）、.NET SDK 8 以上，以及 VERSION 101-REV5 以後的遊戲（編譯時參考遊戲的 `Probably Stolen_Data\Managed`，只讀）。

原始碼在合併的 repo [dbfoxtw/probably-stolen-mods](https://github.com/dbfoxtw/probably-stolen-mods) 的 `mods/item-quick-info` 資料夾：先 `git clone https://github.com/dbfoxtw/probably-stolen-mods.git`，以下的指令都在 `mods\item-quick-info` 資料夾裡執行。

1. 關閉遊戲，執行 `install.bat`：建置後安裝到遊戲的 `Mods\dbfoxtw.item-quick-info\`（整個資料夾清空重放；第一次要在模組畫面啟用、重開遊戲）。移除用 `uninstall.bat`（設定與按鍵保留）。
   - 遊戲不在 Steam 預設位置時，加上 `--game "遊戲資料夾"`。
   - 除錯模式：加上 `--debug`，每次開始顯示時，存檔資料夾的 `Player.log` 會記畫了幾個資訊框、前 20 個物品的內容。
2. 只建置、不安裝：`python tools/install.py build`；打包玩家用的壓縮檔：`python tools/install.py package`（壓縮檔最上層是 `dbfoxtw.item-quick-info` 資料夾，和 Steam 工作坊的內容一樣，只少了模組畫面的預覽圖 `preview.png`：這張圖不在公開的 repo 裡）。
3. 離線測試（資訊框的排版、每台機器的判斷、充電的計算、設定的讀寫，不需要遊戲）：`dotnet run --project mod\verify`。

## 授權

這個 mod（`mods/item-quick-info` 資料夾）的程式碼以 [MIT 授權](LICENSE)釋出。

遊戲的文字、名稱與素材，權利屬於 Questing Goose Studio。

## English

A mod for *Probably Stolen*: hold a key (Tab by default) to show key info right on the items on screen; release to hide. Machines also get status icons. Supported game version: full release 1.0 (VERSION 102-REV2). Subscribe on the [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3836004383), or download from [Nexus Mods](https://www.nexusmods.com/probablystolen/mods/1570) or the GitHub [Releases](https://github.com/dbfoxtw/probably-stolen-mods/releases) (look for the latest release titled Item Quick Info, tagged `item-quick-info-v…`).

The code was written by Claude and reviewed by GPT; the feature design and in-game testing were done by the author. Bug reports are welcome, via [Issues](https://github.com/dbfoxtw/probably-stolen-mods/issues), a comment on the [Workshop page](https://steamcommunity.com/sharedfiles/filedetails/?id=3836004383), or the Bugs tab on Nexus.

**Features**

- **Hold to show**: on the shop screen, hold **Tab** and small info boxes appear on the items you can see; release to hide them. Your shop's slots, open container and machine windows, and the client's items on the counter all count; the item you're dragging doesn't.
  - You can also switch it to press once to show and again to hide (set Key mode to Toggle); it turns off when you load a save or go back to the main menu.
  - Info boxes don't appear while you're typing (in the game's or another mod's text box) or setting a key; names and status icons set to always show stay.
- **Status icons**: a small icon at the top right of a machine. ⚠ means it needs fixing (e.g. No power, Output full), Zz means it needs something before it can run (e.g. No input, No container), ✓ means there's something to collect.
  - They appear with the info boxes at first; you can make them always show, pick which ones to draw, and put them at the top right or bottom right. Empty machines (nothing put in; a Furnace holding only Flux Smelting Agents counts as empty) don't get Zz at first.
  - Machines stored in a container (e.g. a Machine Bay) show their icons on the container too (Show machine icons on containers), and so does an Auto Butcher installed in an Animal Cage or a Recirculating Aquaculture System. For fish and rats, see Fish and rats below.
  - A Water Pitcher with a filter gets ⚠ when the filter is used up.
  - With Ignore Fridges without a battery on, a Fridge with an empty battery slot (e.g. one kept as storage) gets no icon and no reason.
  - With Moisture Farm check mark only when full on, a Moisture Farm gets ✓ only when its container is full (otherwise as soon as there's water).
- **Liquids**: volume (in ml, or set it to L for 1 liter and up, e.g. `3.8L`), purity (the share of the main liquid) and its name. Water shows its grade, e.g. `Ghost 97.2%` (turn off Show water grade to show `Water` instead; below 35% purity there's no grade, so it says `Water`); other liquids show their name, e.g. `Alc. 95.0%`. Long names are shortened; when it doesn't fit on one line, the name gets its own line. The settings can put the name after the purity or turn it off. Purity is always the real value, no AquaScan needed; to show it only once you own one, use the Scanners tab (see Settings below).
- **Batteries**: the energy left (in kJ, or set it to %); when a battery will be charged tonight, a green line above shows how much, e.g. `+4kJ`. Each battery in a Recharger gets its own line.
- **Machines**:
  - Why it won't run tonight (in orange, at the top), e.g. No input, No power, Output full. By default it shows only the first reason; the settings can make it up to 2 or 3, and then No power always gets a spot, at the end.
  - Days left, e.g. `3 days`.
  - Power: the energy left in the machine's battery, red when it's not enough for tonight (with Battery charge unit set to %, it shows as `Pwr 41%`). With a Current Converter, it shows tonight's cost instead (for machines you use during the day, the price of one use). A Current Converter in the battery slot shows the same cost; Vending Machines and Vending Fountains have no info box, so their cost shows only there.
  - Tonight's net energy (charged minus used), above the power line: green when it goes up, e.g. `+4kJ`; orange when it goes down, with how many days the battery lasts in brackets, e.g. `-8kJ (10d)`.
  - How many items are in its output (Intake and Outlet Hoppers don't count; for the Ammo Reloading Press, rounds and cleaned casings are added up). An Auto Butcher's count also shows on the Animal Cage or Recirculating Aquaculture System it's installed in.
  - Volume and purity of the liquid inside the machine.
  - Hydroponic System: Low minerals or High minerals, with ⚠, when the water is outside the seed's range.
  - Makeshift Micro Nuclear Reactor: its integrity and stored charge; Explodes tonight, with ⚠, when it will.
  - Turbo Boosters: ✓ when ready to use (Advanced and Hypertech ones when their status is Ready; Disposable ones have no status and always get it when Show Turbo Booster ready icon is All, never when it's Advanced and Hypertech); otherwise the days left until ready, and `Charge 2` on a Hypertech one with two or more boosts stored.
  - Mind Reprogrammer: its charge (`Charge 3`) and the days of cooldown left (`5 days`); ✓ when the cooldown is over and it has enough charge to use (not on a customer's).
  - Module Programmer: its charge, e.g. `Charge 2/6` (a Hypertech one has no limit: `Charge 8`); ✓ when it has at least one charge, i.e. its status is Ready (not on a customer's).
  - Recycler and Deconstructor: No input when the input is empty (for the Deconstructor, when there's no Ruined Machine of yours in it); the Recycler also shows the days until it has recycled everything, e.g. `3 days` (counting the units inside compacted materials).
  - Ammo Reloading Press: which part is missing when it can't start a new round (No projectile, No powder, No casing, No primer); `Ammo 2 days` is how many nights until its materials run out, `Cleaning 3 days` how many until all the used casings are cleaned. When it has work tonight but not enough power, No power goes at the top.
  - Repackager: No stolen items when no stolen item of yours touches it.
  - 3D Printer: a short name of the chip inside it, in light blue, below the reason and above days left, e.g. `RDS`; a Programmable 3D Printer Chip shows its active recipe.
  - Cryptographic Desequencer: the type of the chip inside it (e.g. `Cmd`, below the progress line); while desequencing, which keycard it's making.
  - Rechargers, PowerBlocs, Current Converters and Mirage Projectors inside a Hidden Stash don't count as running tonight: no charging, no power use, no cost and no No power.
- **Modules**:
  - The highest bonus among Performance, Efficiency and Quality, e.g. `Perf +16%` (orange when negative), on the module's widest row.
  - The effects a module comes with, one per line above the bonus, e.g. `Overcharged` (Inferior, Overcharged and Degrading are orange). Set Show module bonuses to Values to show only the bonus; Module effects to show lets you pick which effects are listed, and Module text set to Abbreviated shortens bonuses and effects, e.g. `SM Pe +16%`.
  - Modules made for one kind of machine (such as the DNA Manipulator's) show a short name in light blue, e.g. `Stabilizer`; a Precision Extraction Module that has stored a trait shows `Precision (trait)`.
  - Nodes show their highest bonus like other modules (the least negative one when all are negative); a node's own effect isn't listed.
  - Learning Algorithm modules show the stat that grows, at +0 before it has grown, e.g. `Perf +0%`.
- **Any item**: durability (orange at 1/4 or less; Water Pitchers and the Recirculating Aquaculture System show their filters' durability, and a Water Pitcher without a filter says No filter), a Metal Ingot's purity grade, a drug's purity (e.g. `88%`), uses left (red when used up), and the heat of a stolen item (in red, at the top; when it touches a Repackager that will run tonight, how much it will drop tonight follows in green, e.g. `Heat 60% -16`), and the level of contraband (light red, below the heat, e.g. `Contra High`; the four levels are Low, Mid, High and Crit, and the settings can show only Mid and up or High and up).
- **Specific items**:
  - A Bottle of Water Purification Tablets, a Hydroponic Nutrient Tablet Bottle and a Water Testing Kit show how many are left, e.g. `5/9` (red when empty; a kit only counts unused strips); a Packet of Nutrifruit Seeds shows how many seeds are left.
  - Compacted materials (Compacted Scrap Metal, Compacted Junk, Screw Box…) show how many units they hold, e.g. `12/20`; the Scrap Compactor, Parts Organizer and Wire Spooler show what's inside, one line per material, e.g. `Scrap 25/40` (with `+3` for loose material, or Empty).
  - DNA Data Disks: the trait (in the tooltip's colors), with uses left on the next line.
  - BloomBerries: the quality (the words from the Fermenting Guide, e.g. Overripe), or the wine score from `+2` to `-1` in the settings.
  - Wine: before you start fermenting, what a bottle still needs (No water, No berry), or Ready when nothing is missing (the settings can show the wine score instead, e.g. `+7`); while it ferments, its grade (short forms of the game's names, best to worst: Master, Resrv., Prod., Home, Bucket, Bad; Fake when made with Synthetic Yeast) and the days left (the settings can show only the days); when finished, its estimated value, e.g. `175₡`.
  - Food and animal feed: calories, e.g. `1200kcal` (not on roe and fry).
  - Music Cassettes: the track and condition (Pristine, Damaged, Corrupted), with the track on the last line. Cassettes a customer is selling show a gray Have one when your store, Cassette Player and parked Hidden Stash included, already has the same track; in the settings you can make only the same condition count, or turn it off.
  - Cryptographic Desequencer Chips: their type (Cmd, Sec, Med, Eng, Sup or Svc).
- **Ruined Machines**: from the top, which section is still sealed (in light blue: Internal sealed or Cache sealed; Unopened when it was never opened), which keycard opens a locked cache (in light blue, e.g. ENG Card), and how many parts are left (e.g. `Parts 12`: everything the Deconstructor would still take from the opened sections; each item counts as 1). Ruined Machines get no status icons, and what's inside them doesn't count toward a container's icons.
- **Firearms and ammo** (Firearms tab):
  - Firearms: condition (New, Excellent, Good, Fair, Poor), the suppressor fitted (Suppressor or Makeshift Suppressor), caliber and size on one line (e.g. `10mm  Size 14`; the caliber is light blue, and the size is the squares it takes up with its gun mods), then Firepower, Style, Reliability, Recoil Control, Ergonomics and Accuracy, two per line with the second column aligned (long prefixes `Fire Style Rel Recoil Ergo Acc`, short ones `FP ST RL RC ER AC`); green when above the firearm's base value, orange when below. Customers' and merchants' firearms show them too.
  - Gun mods: the stats they raise (one green line) and lower (one orange line), e.g. `Style+Acc+` and `Ergo-`; also on a firearm's mod window. The special mods that share one picture show only the effects. Set Show gun mod effects to Best only to show just the stat raised the most.
  - 3D Printer Chips: a short name of what they print, in light blue, e.g. `RDS` or `Pistol` (`×2` below for the chip that prints two); ammo part chips show two lines, e.g. `Proj` / `.22AP`. A Programmable 3D Printer Chip shows its active recipe. Chips a customer is selling show a gray Have above the name when your store (3D Printers and your parked Hidden Stash included) already has the same chip; in the settings you can count only actual chips (not recipes saved on Programmable 3D Printer Chips), or turn it off.
  - Ammo: a caliber and type code in light blue, e.g. `.22AP`, `10NL`, `12G` or `25HE` (AP = armor-piercing, NL = non-lethal or less-than-lethal, HE = high explosive, AB = airburst, G = gauge); projectiles show the code of the ammo they make, and casing boxes and used casings their caliber, above Uses N.
- **Fish and rats**:
  - Sex (blue ♂, pink ♀) and age; fish show their meat (the calories of meat you get when you slaughter them, e.g. `420kcal`; the settings can show weight or both instead) and rats their weight; HP when it's below 60% (red below 25%). Dead rats show only their weight (plus Prion Disease if they have it), and dead fish only the meat left or their weight.
  - Above that line, the most important status, e.g. Starving, Toxic Water, Overcrowding 2; pregnant rats also show how far along they are, e.g. `Pregnant 2/3`. Roe show Fertilized or Unfertilized, and fry show how many days until they grow into juveniles.
  - The last line of a rat: the genes you pick (Growth Rate, Expected Litter Size and Immunity at first, e.g. `G1.12 L3.2 I33`), green when better than usual and red when worse; neutered rats show Neutered in gray instead.
  - ⚠: for fish, the statuses the game's tooltip shows in red or orange (e.g. Starving, Suffocating; not Recovering); for rats, Starving, Overcrowding 2 or more, and HP below 25% (Diseased and Prion Disease can also get ⚠ in the settings). A gravid Sturgeon gets ✓.
  - Recirculating Aquaculture Systems show the ⚠ and ✓ of their fish; Animal Cages, backpacks, Machine Bays and other containers show the icons of the animals inside (Show animal icons on containers), and a Machine Bay also shows the icons of an Animal Cage inside it.
  - Animal Cages show their durability, with ⚠ and Low durability when it's low. Mouse Traps get ✓ when they caught a rat.
- **Feed**: Livestock Feed Dispensers, Recirculating Aquaculture Systems and Animal Cages show the calories the animals can eat and how many nights it lasts, e.g. `12000kcal (15d)`, in orange at 3 nights or less.
  - When some animals can't eat tonight, it turns red with ⚠, and the reason goes at the top: No meat, No feed or Feed up to 0%.
  - Tanks with meat-eating and other fish show two lines, e.g. `Meat 300kcal (8d)` and `Feed 4700kcal (40d)`; tanks with only meat-eating fish show the Meat line.
  - Dispensers that feed rats show an orange line above the feed line when they hold rat meat, e.g. `Rat meat 1340` (the Prion Disease setting can make it a ⚠ too).
  - With Feed line shows, the line can show only the calories (`12000kcal`) or only the days (`Feed 15d`; hidden when no animals eat from it).
- **Names**: the names you gave containers, backpacks, machines and other items, in light blue, centered at the top of the item and moved aside for the status icon. While the key shows the info, you can put them at the bottom of the item or on the first line of the info box instead in the settings.
  - The Select a Backpack To Take window shows the names you gave your backpacks too.
  - Turn on Always show names to keep names on screen without the key; the other info still needs the key. Hopper numbers the game assigns (#1, #2…) still show only with the key. Where names go when only names are shown is a separate setting: the top, the middle, the bottom, or the top-left or bottom-left corner of the item.
  - Wrap long text (on at first): names and long lines in the info box (such as DNA Data Disk traits and rat genes) wider than the item wrap onto more lines, within the item's width.
- **Text size and line prefixes**: change the text size, the text weight (Auto thickens only small text), whether each line starts with a short word (`Out 7`) or a long one (`Output 7`), and how see-through the info boxes are, in the settings. When an info box doesn't fit an item one cell wide, it switches to the short words, and splits into two lines if it still doesn't fit.
- **Items one square in size**: with Show info on 1x1 items you pick which kinds show an info box (Ammunition, Gun mods, 3D Printer Chips, Drugs, Liquid containers, Food, Roe and Everything else; all at first). Unticked kinds only show the names you gave them and their status icons.
- **Line order**: the line every item of a kind has (energy, volume, bonus, track, sex/age/weight…) is the last line of the info box, so items side by side line up; lines that only show up sometimes, such as the reason, stolen heat and status, stack above it. The settings can move the info box to the top left; items side by side may not line up then.

The names, info boxes and status icons come from this mod, not the base game; please report problems to this mod, not to the game developers.

**Settings**

- **Open the settings**: in your shop, hold Tab and click the Item Quick Info button at the top right of the screen (a hint shows the first time you enter the shop), or bind a key to Open Item Quick Info settings and press it to open and close the window. Changes apply right away; no Apply button, no restart. The gear on the Mods screen of the main menu is gray (from 1.4.0 the settings aren't there).
- **Keys and the button**: in the game's Options (open it from the main menu, or press Esc in your shop), the Item Quick Info section after Key Binds: Show item info (Tab by default), Open Item Quick Info settings (not bound at first), and Settings button (Top right, Top left, Bottom right, Bottom left or Hidden). Click a key row, press the key you want, and apply. The game won't let you pick Esc or a key another row already uses.
- **The settings window** has 11 tabs on the left, and tabs with many settings scroll. The tab names, settings and options follow the game language. Point at the ⓘ after a setting's name to see what it does. Settings that have no effect with your other choices are grayed out (e.g. the other icon settings when Status icons is Off). Reset tab at the bottom right resets only the current tab (click it, then click Sure? to confirm).

| Tab | Settings |
|---|---|
| General | Key mode (Hold / Toggle), Line prefixes (Short / Long), Text size (Small / Medium / Large / Extra large), Text weight (Auto / Normal / Bold), Wrap long text, Show info on 1x1 items (a list), Info box position (Bottom left / Top left), Info box opacity |
| Names | Always show names; Name position (info box hidden): Top / Center / Bottom / Top left / Bottom left; Name position (info box shown): Top / Bottom / Info box; Name text size; Show container names; Show machine names; Show other item names |
| Liquids | Show liquid volume (Off / Except empty / Always), Liquid volume unit (ml / L), Show purity, Show liquid name (Off / Before purity / After purity), Show water grade, Show "No filter" on liquid containers, Show liquid in machines |
| Batteries | Battery charge unit (kJ / %), Show battery charge, Show tonight's charge |
| Machines | Show machine icons on containers (Off / Warning only / Warning and idle / All), Show machine power, Show tonight's net energy, Show why a machine won't run tonight (Off / 1 reason / Up to 2 / Up to 3), Show machine progress, Show output count, Show reactor, Show Turbo Booster ready icon (Off / Advanced and Hypertech / All), Show Module Programmer, Show Mind Reprogrammer, Hydroponic mineral range warning, Ignore Fridges without a battery, Moisture Farm check mark only when full |
| Status icons | Status icons (Off / With key / Always), Icon position (Top right / Bottom right), Icon background (Dark / Light), Icon background opacity, Show warning icon, Show idle icon (Off / Except empty / All), Show done icon |
| Items | Show stolen heat, Show contraband level (Off / All / Mid and up / High and up), Show uses left, Show how many are left, Show Ruined Machine status, Show durability, Show ingot purity, Show drug purity, Show module bonuses (Off / Values / Values + effects), Module effects to show (a list), Module text (Normal / Abbreviated), Show special module names, Show Desequencer chip type, Show DNA Data Disk traits, Show BloomBerry quality (Off / Quality / Wine score), Show wine status before fermenting (Off / Missing / Missing and score), Show wine value and grade (Off / Value / Value and grade), Show calories, Show Music Cassette tracks, Show "Have one" on Music Cassettes (Off / Same or better / Same condition) |
| Animals | Show animal icons on containers (Off / Warning only / All), Show animal sex, Show animal age, Show fish weight and meat (Off / Weight / Meat / Both), Show animal status, Show animal health, Show feed (Off / Warning only / All), Feed line shows (Calories and days / Calories / Days) |
| Rats | Show rat weight, Show diseased rats (Off / Text only / Text and warning), Show prion disease (same), Show rat genes and neutering (Off / Neutered only / Genes or Neutered), Gene value (Average / Best / Worst), Genes to show (a list) |
| Firearms | Show 3D Printer Chip names, Show "Have" on 3D Printer Chips (Off / Chips only / + Programmable), Show ammo caliber and type, Show firearm caliber, Show firearm stats, Show firearm condition, Show firearm suppressor, Show firearm size, Show gun mod effects (Off / Best only / All) |
| Scanners | Require AquaScan, Require Composition Spectrometer, Require Gene Scanner, Require Plant Analyzer |

Of the switches, only Always show names, Ignore Fridges without a battery and Moisture Farm check mark only when full and the four on the Scanners tab start off. The settings, keys and the button's position are kept in `ModData\dbfoxtw_item-quick-info\settings.json` in the save folder (`%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen`). If you update from 1.3.0 or earlier, your old settings (`ModConfigs\dbfoxtw.item-quick-info.json`) are moved over the first time you start the game; the old file isn't read or written after that.

**Languages:** the info boxes, the settings window, the three rows in Options and the hint follow the game language: English, Simplified Chinese (Traditional Chinese with the [Traditional Chinese mod](https://steamcommunity.com/sharedfiles/filedetails/?id=3828909380)), Russian, German, Japanese, French, Spanish or Polish, English for any other language.

**Install**

This mod needs no capabilities, so there is no permission prompt when you activate it.

From the Steam Workshop: subscribe on the [Workshop page](https://steamcommunity.com/sharedfiles/filedetails/?id=3836004383), start the game, activate "Item Quick Info" on the Mods screen of the main menu and restart as prompted. Steam keeps it updated.

Manual install (archive from GitHub or Nexus):

Find the game folder: in your Steam library, right-click Probably Stolen → Manage → Browse local files. It contains `Probably Stolen.exe`.

1. Download `ProbablyStolen-ItemQuickInfo-<version>.zip` from the latest release titled Item Quick Info (tagged `item-quick-info-v…`) on [Releases](https://github.com/dbfoxtw/probably-stolen-mods/releases) (under Assets), or from the Files tab on [Nexus Mods](https://www.nexusmods.com/probablystolen/mods/1570).
2. Close the game and extract the `dbfoxtw.item-quick-info` folder from the archive **into the `Mods` folder in the game folder** (you should get `Mods\dbfoxtw.item-quick-info\manifest.xml`).
3. Start the game, activate "Item Quick Info" on the Mods screen of the main menu, and restart the game.
4. Load your save and hold Tab in your shop.

To update, close the game, delete the old `Mods\dbfoxtw.item-quick-info` folder and repeat step 2 (the game only loads the files listed in `manifest.xml`, and files left over from an old version can stop the game from activating the mod). Your settings and keys are kept.

If the mod is both in your `Mods` folder and subscribed on the Workshop, the game uses the copy in `Mods` (the Mods screen says so); to switch to the Workshop version, delete the `Mods\dbfoxtw.item-quick-info` folder first.

**Uninstall:** close the game and delete the `Mods\dbfoxtw.item-quick-info` folder (or deactivate it on the Mods screen; unsubscribe if you got it from the Workshop). To remove everything, also delete the `ModData\dbfoxtw_item-quick-info` folder in the save folder, and `ModConfigs\dbfoxtw.item-quick-info.json` if you used 1.3.0 or earlier.

**Your save files are never read or written**, and no item is changed: the mod only reads what's on the items and draws its own info boxes and icons. It only stores the `settings.json` above (settings, keys, where the button and the settings window are, and whether you've seen the first-time hint). It's not synced by Steam Cloud (it only syncs the game's saves); without it on another PC, the settings are just back to how they started.

**Known limitations**

- **Days left** goes by the machine's current Progress Speed and assumes it runs every night. If module effects (e.g. Overcharged, Degrading) change the speed later, the days change with it; nights it stops for lack of input, water or power aren't counted either.
- **How many days the battery lasts** assumes every night's charge and use stay the same as tonight's.
- **How many nights the feed lasts** assumes the animals stay the same every night: animals born, grown or dead later aren't counted.
- **Reasons** and **tonight's net energy** only look at what's in the machine now: a machine fed by an Intake Hopper says No input while its input slot is empty, and its net energy leaves out tonight's use, even if the hopper will fill it at night.
- **The Current Converter cost** is each machine's own price; added up, it can differ slightly from what the game charges at night.
- Names or info boxes wider than the item (long names, large text) stick out and cover the items next to it; on an item at the edge of a grid, what sticks out too far is cut off. With names at the top, the name and the info box of an item one cell high overlap. With Wrap long text on, a long name on a narrow item becomes several lines and covers the items above or below.
- With Name position (info box shown) set to Info box, when the info box reaches the top of the item, the status icon can cover the last letter of the name's first line.
- On a module you've named, the name can cover the bonus when the bonus sits on the top row (e.g. an L or T shape lying flat).
- Items in windows that other mods build with their own UI (not the game's windows, e.g. some mods' own storage screens) get no names or info boxes. The game's storage and containers, and containers other mods add the game's way, work as usual.
- If a game update changes how items or machines work, wait for a mod update.

**Compatibility**

- [Close All Windows](https://steamcommunity.com/sharedfiles/filedetails/?id=3829075091), [Window Tabs](https://steamcommunity.com/sharedfiles/filedetails/?id=3829640155): tested together; nothing covers the padlocks or the tab bars.
- "Container & Tab Switch" on the Steam Workshop also uses Tab: if you use both, change one of them to another key.
- Other mods that also draw markers on items (e.g. ones that always show water levels or battery charge) may put theirs on the same item as this mod's.

**Build from source** (developers only): clone https://github.com/dbfoxtw/probably-stolen-mods and run `install.bat` in `mods\item-quick-info` with the game closed (requires Python 3.10+, the .NET SDK 8+ and the game on VERSION 101-REV5 or later, whose `Probably Stolen_Data\Managed` is referenced at build time). It installs into `Mods\dbfoxtw.item-quick-info\`; activate it on the Mods screen and restart the first time. Add `--game "game folder"` if the game is not in a default Steam library, and `--debug` to log, in `Player.log` in the save folder, how many info boxes were drawn and what the first 20 items show each time the info boxes appear. `uninstall.bat` removes it (settings and keys are kept). `python tools/install.py package` builds the player zip (its top level is the `dbfoxtw.item-quick-info` folder, the same content as on the Steam Workshop except the Mods screen preview image `preview.png`, which isn't in this repository); `dotnet run --project mod\verify` runs the offline tests.

**License:** MIT for the code in this folder (`mods/item-quick-info`). The game's text, names, and assets belong to Questing Goose Studio.
