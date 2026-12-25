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
這裡只寫這個 mod 的設定，和另外放進 mod 資料夾的預覽圖 preview.png（有的話，見 add_preview）。
"""
from __future__ import annotations

import shutil
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
# 共用的 modkit.py 在 repo 根目錄的 tools/（私人 monorepo 與合併的公開 repo 都是），往上層找
sys.path.insert(0, str(next((d for d in (HERE, *(p / "tools" for p in HERE.parents)) if (d / "modkit.py").is_file()), HERE)))
import modkit  # noqa: E402

ROOT = HERE.parent
PREVIEW = ROOT / "preview.png"


def add_preview(dest: Path) -> None:
    """把 preview.png 放在 mod 資料夾最上層：遊戲主選單的模組畫面選到這個 mod 時顯示的圖。
    從 Workshop 訂閱的，遊戲先抓 Workshop 的預覽圖（這個 mod 的是 JPG，抓得到），本來就有圖；
    不是從 Workshop 裝的（Nexus、GitHub 手動解壓、install.bat）遊戲只讀包裡這張，沒有就不顯示圖。
    公開的原始碼沒有這張圖（圖裡有遊戲畫面），所以沒有時只提醒、照樣裝與打包。"""
    if PREVIEW.is_file():
        shutil.copy2(PREVIEW, dest / PREVIEW.name)
    else:
        print("提醒：沒有 preview.png，模組畫面選到這個 mod 時不顯示圖（mod 本身照常能用）。")


class CompactorTooltipMod(modkit.OfficialMod):
    """OfficialMod 加上預覽圖：安裝、打包、check 的官方掃描都經過 fill，三邊放進去的檔一樣。"""

    def fill(self, dest: Path, version: str, extra=None) -> None:
        super().fill(dest, version, extra)
        add_preview(dest)


MOD = CompactorTooltipMod(
    root=ROOT,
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
