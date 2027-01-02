# 版本紀錄（Changelog）

## v1.2.0（2027-01-02）

對應遊戲版本：VERSION 102-REV2

- 晶片、3D印表機的提示框和配方選單的滑鼠提示寫出店裡已有幾個產物：產物那行下面多一行，例如「店裡已有：3（另有 1 個裝在槍上）」，一個都沒有時寫 0。算的是店裡自己的東西，包括容器裡和停放的隱蔽儲物格；裝在槍上的配件分開寫，彈藥零件寫個數，瓶子只算空的。
- 新設定「已有數量」（排在「類型」前面，預設開）：關掉就不寫那一行。
- 配方選單多一個模組下拉選單，照配方需要的3D印表機模組篩選：不用模組、金屬列印、電腦數控、金屬列印＋電腦數控。每一項後面寫數量，只列晶片裡有的種類。
- 配方選單的排列多了「已有數量」，每列右邊寫數量。
- 配方選單沒有符合的配方時寫「沒有符合的配方」，不再是一片空白。

**English**

Supported game version: VERSION 102-REV2

- Chip and 3D Printer tooltips and the recipe menu's hover tooltip show how many of the product your store already has: a line below the product, such as "In stock: 3 (+1 on guns)", or 0 when there are none. It counts your own items across the store, including those in containers and your parked Hidden Stash. Gun mods fitted to guns are counted separately, ammo parts are counted by piece, and bottles count only when empty.
- New setting In stock (before Item type, on by default): turn it off to hide that line.
- Recipe menu: a new Modules dropdown filters by the 3D Printer modules a recipe needs: no module, Metal Printing, CNC, or Metal Printing + CNC. Each choice shows its count, and only the kinds the chip has are listed.
- Recipe menu: you can sort by In stock, and each row shows the count on the right.
- Recipe menu: when no recipe matches, the list says "No matching recipes" instead of staying blank.

## v1.1.0（2026-12-21）

對應遊戲版本：正式版 1.0（VERSION 101-REV5，也支援 beta 分支的 101-REV6）

- 客人賣的晶片寫出店裡是否已有這個配方：不是自己的3D印表機晶片（例如客人擺在檯面上賣的），提示框在預估價值那行下面寫灰字「已有這個配方」或綠字「還沒有這個配方」。店裡（含3D印表機裡、停放的隱蔽儲物格）有同一種晶片就算已有；自己的晶片、可編程3D印表機晶片本身不寫。
- 新設定「晶片提示框顯示是否已有配方」（排在「新的配方選單」後面）：Off（不顯示）、Chips only（只算晶片）、+ Programmable（含可編程：可編程3D印表機晶片存著的配方也算，預設）。和「晶片提示框顯示產物資訊」各自獨立。

**English**

Supported game version: full release 1.0 (VERSION 101-REV5; the 101-REV6 beta branch is also supported)

- Chips a customer is selling show whether you already have the recipe: on a 3D Printer Chip that isn't yours (such as one a customer is selling), the tooltip adds a gray "Already have this recipe" or a green "Don't have this recipe yet" below Est. Value. You already have it when your store (3D Printers and your parked Hidden Stash included) has the same chip; your own chips and Programmable 3D Printer Chips themselves get no line.
- New setting Recipe check in chip tooltips (after New recipe menu): Off, Chips only, or + Programmable (a recipe saved on a Programmable 3D Printer Chip also counts; the default). It works on its own, separate from Product info in chip tooltips.

## v1.0.0（2026-12-20）

對應遊戲版本：正式版 1.0（VERSION 101-REV5，也支援 beta 分支的 101-REV6）

第一版。

- 3D印表機晶片的提示框：晶片的說明下面多一段產物，例如「產物：紅點瞄準鏡 x2」，寫類型（違禁品的寫等級）、價格（遊戲的預估價值與基礎價值，一次印好幾個時加整批合計；彈藥晶片寫零件的個數與會裝成幾盒）、槍匠參數（配件的加成、槍的數值、槍框的列印品質、近戰武器的狀態）與產物的簡短說明。晶片插在3D印表機裡時照那台算，不在印表機裡時寫基本值、最後加一行灰字註明。
- 3D印表機的提示框：插著晶片時，最後也加上同一段產物，照那台印表機算。
- 可編程3D印表機晶片換成新的配方選單：每列有產物的圖示、名稱與數量，最上面寫目前的配方；分類下拉選單（只列晶片裡有的分類，後面寫數量）；排列（名稱、價格、工作量、六項槍匠參數，旁邊的按鈕切換方向，照名稱以外的排時每列右邊寫那個值）；搜尋框（比對產物名稱與配方名稱）；滑鼠停在一列上看晶片名稱、工作量、材料、需要的機器與產物。分類、排列、搜尋在遊戲開著時記住。
- 設定（全部預設開）：晶片提示框顯示產物資訊、3D印表機提示框顯示產物資訊、新的配方選單，以及產物那段的類型、價格、說明、槍匠參數。mod 自己的文字跟著遊戲語言：英文、簡中、繁中（搭配繁中 mod）、俄文、德文、日文、法文、西班牙文、波蘭文。

**English**

Supported game version: full release 1.0 (VERSION 101-REV5; the 101-REV6 beta branch is also supported)

First release.

- 3D Printer Chip tooltips: a product section below the chip's text, such as "Product: Red Dot Sight x2", with the item type (and the level for contraband), price (the game's Est. Value and Base Value, plus the batch total when a chip prints more than one; ammo chips show the number of pieces and how many boxes they fill), gunsmith stats (gun mod bonuses, gun stats, a gun frame's print quality and a melee weapon's condition) and the product's short description. In a 3D Printer the numbers follow that printer; elsewhere they're base values, with a grey note at the end.
- 3D Printer tooltips: with a chip inserted, the same product section is added at the end, worked out for that printer.
- The Programmable 3D Printer Chip gets a new recipe menu: each row shows the product's icon, name and count, with the current recipe at the top; a category dropdown (only the categories the chip has, with counts); sorting (name, price, required work or the six gunsmith stats, with a button to flip the order; when not sorting by name, each row shows that value on the right); a search box (matches product and recipe names); hover over a row to see the chip's name, required work, materials, machine and the product. Category, sort and search are kept while the game is running.
- Settings (all on by default): Product info in chip tooltips, Product info in 3D printer tooltips, New recipe menu, and the product section's Item type, Price, Description and Gunsmith stats. The mod's own text follows the game language: English, Simplified Chinese, Traditional Chinese (with the Traditional Chinese mod), Russian, German, Japanese, French, Spanish and Polish.
