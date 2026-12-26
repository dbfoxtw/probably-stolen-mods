r"""建置 mod 並安裝到遊戲（正式版的官方 mod 格式，不需要 MelonLoader；只用 Python 標準函式庫，不用另外裝套件）。

事前準備：.NET SDK 8 以上（mod 是 net48，離線測試 mod\verify 是 net8.0）、Python 3.10 以上。編譯時參考正式版遊戲的
Probably Stolen_Data\Managed（只讀）。

用法：
  python tools/install.py build        編譯 mod（不動遊戲）
  python tools/install.py install      編譯後裝到遊戲的 Mods\dbfoxtw.window-tabs\（整個資料夾清空重放；
                                       --debug：放除錯標記檔，Player.log 會記每次合併、拆開、切分頁的經過）
  python tools/install.py uninstall    移除 Mods\dbfoxtw.window-tabs\（資料 ModData\dbfoxtw_window-tabs\：存的分頁組保留，
                                       訊息會說在哪裡）
  python tools/install.py package      編譯後打包給玩家的 zip（build\ProbablyStolen-WindowTabs-<版本>.zip，最上層是
                                       dbfoxtw.window-tabs\，不動遊戲；--out 改輸出資料夾）
都可加 --game "遊戲資料夾"（也可設環境變數 PS_GAME_DIR）。
第一次安裝後，要在遊戲的 mod 管理畫面啟用這個 mod，再重開遊戲。
找遊戲資料夾、編譯、產生 manifest.xml、安裝、打包的做法在共用的 modkit.py（Probably Stolen 的 mod 都用同一份），
這裡只寫這個 mod 的設定，和安裝、打包時另外放的 preview.png（見 add_preview）。
"""
from __future__ import annotations

import shutil
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
# 共用的 modkit.py 在 repo 根目錄的 tools/（私人 monorepo 與合併的公開 repo 都是），往上層找
sys.path.insert(0, str(next((d for d in (HERE, *(p / "tools" for p in HERE.parents)) if (d / "modkit.py").is_file()), HERE)))
import modkit  # noqa: E402

PREVIEW = HERE.parent / "preview.png"


def add_preview(dest: Path) -> None:
    """把 preview.png 放在 mod 資料夾最上層：遊戲主選單的模組畫面選到這個 mod 時顯示它（2.9.0 起，照視窗群組）。
    從 Workshop 裝的，遊戲先抓 Workshop 的預覽圖（這個 mod 的是 JPG，遊戲讀得了），Workshop 的玩家本來就看得到；
    Nexus 下載後手動解壓、install.bat 裝的沒有 Workshop 的預覽圖，遊戲只讀包裡這張。
    公開 repo 不放這張圖（圖裡是遊戲畫面），從原始碼建置時沒有它，只提醒、照樣安裝與打包。"""
    if PREVIEW.is_file():
        shutil.copy2(PREVIEW, dest / PREVIEW.name)
    else:
        print("提醒：沒有 preview.png（模組畫面選到這個 mod 時顯示的圖），模組畫面不會顯示預覽圖；mod 本身照常運作。")


class WindowTabsMod(modkit.OfficialMod):
    """OfficialMod 加上 preview.png：安裝、打包、check 的官方掃描都經過 fill，三邊放進去的檔一樣。"""

    def fill(self, dest: Path, version: str, extra=None) -> None:
        super().fill(dest, version, extra)
        add_preview(dest)


MOD = WindowTabsMod(
    root=HERE.parent,
    mod_id="dbfoxtw.window-tabs",  # 和 mod/src/WindowTabsMod.cs 的 ModId 一致
    name="Window Tabs",
    description=("Stack your container and machine windows into one window with tabs: drag a window by its "
                 "title bar onto another window's title bar or tab strip to merge them, click a tab to switch, drag a tab "
                 "out to split it off. Tab groups are kept per save slot in the mod's own data, not in your save files."),
    assembly="ProbablyStolenWindowTabs",
    zip_name="ProbablyStolen-WindowTabs",
    debug_note=("這個檔存在時，mod 會把每次合併、拆開、切分頁的經過寫進 Player.log"
                "（存檔資料夾，前綴 [Window Tabs]:）。\n"),
)

if __name__ == "__main__":
    modkit.official_main(MOD)
