r"""建置 mod 並安裝到遊戲（正式版的官方 mod 格式，不需要 MelonLoader；只用 Python 標準函式庫，不用另外裝套件）。

事前準備：.NET SDK 8 以上（mod 是 net48，離線測試 mod\verify 是 net8.0）、Python 3.10 以上。編譯時參考正式版遊戲的
Probably Stolen_Data\Managed（只讀）。

用法：
  python tools/install.py build        編譯 mod（不動遊戲）
  python tools/install.py install      編譯後裝到遊戲的 Mods\dbfoxtw.compactor-tooltip\（整個資料夾清空重放；
                                       --debug：放除錯標記檔，Player.log 會記拿著工具或材料指著東西時的情況與壓塊數量）
  python tools/install.py uninstall    移除 Mods\dbfoxtw.compactor-tooltip\（這個 mod 沒有設定、不寫檔，沒有別的東西要留）
  python tools/install.py package      編譯後打包給玩家的 zip（build\ProbablyStolen-CompactorTooltip-<版本>.zip，最上層是
                                       dbfoxtw.compactor-tooltip\，不動遊戲；--out 改輸出資料夾）
都可加 --game "遊戲資料夾"（也可設環境變數 PS_GAME_DIR）。
第一次安裝後，要在遊戲的 mod 管理畫面啟用這個 mod，再重開遊戲。
找遊戲資料夾、編譯、產生 manifest.xml、安裝、打包的做法在共用的 modkit.py（Probably Stolen 的 mod 都用同一份），
這裡只寫這個 mod 的設定。
"""
from __future__ import annotations

import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
# 共用的 modkit.py 在 repo 根目錄的 tools/（私人 monorepo 與合併的公開 repo 都是），往上層找
sys.path.insert(0, str(next((d for d in (HERE, *(p / "tools" for p in HERE.parents)) if (d / "modkit.py").is_file()), HERE)))
import modkit  # noqa: E402

MOD = modkit.OfficialMod(
    root=HERE.parent,
    mod_id="dbfoxtw.compactor-tooltip",  # 和 mod/src/CompactorTooltipMod.cs 的 ModId 一致
    name="Compactor Tooltip",
    # 模組畫面的介紹：和說明頁同一套寫短的說法
    description=("Hold a Scrap Compactor, Parts Organizer or Wire Spooler over a material, and the hint next to the cursor "
                 "also shows how full the tool's block is, such as \"Junk: 12/20\" or \"Junk: no room\". "
                 "Your save files are never modified."),
    assembly="ProbablyStolenCompactorTooltip",
    zip_name="ProbablyStolen-CompactorTooltip",
    debug_note=("這個檔存在時，mod 會把拿著工具或材料指著東西時的情況、各塊壓塊的數量、有沒有空位寫進 Player.log"
                "（存檔資料夾，前綴 [Compactor Tooltip]:）。\n"),
)

if __name__ == "__main__":
    modkit.official_main(MOD)
