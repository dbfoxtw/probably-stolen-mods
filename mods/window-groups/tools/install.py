r"""建置 mod 並安裝到遊戲（正式版的官方 mod 格式，不需要 MelonLoader；只用 Python 標準函式庫，不用另外裝套件）。

事前準備：.NET SDK 8 以上（mod 是 net48，離線測試 mod\verify 是 net8.0）、Python 3.10 以上。編譯時參考正式版遊戲的
Probably Stolen_Data\Managed（只讀）。

用法：
  python tools/install.py build        編譯 mod（不動遊戲）
  python tools/install.py install      編譯後裝到遊戲的 Mods\dbfoxtw.window-groups\（整個資料夾清空重放；
                                       --debug：放除錯標記檔，Player.log 會記每次儲存、叫出群組時每個視窗的經過）
  python tools/install.py uninstall    移除 Mods\dbfoxtw.window-groups\（設定 ModConfigs 與資料 ModData：按鍵、存的群組保留，
                                       訊息會說在哪裡）
  python tools/install.py package      編譯後打包給玩家的 zip（build\ProbablyStolen-WindowGroups-<版本>.zip，最上層是
                                       dbfoxtw.window-groups\，不動遊戲；--out 改輸出資料夾）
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
    """把 preview.png 放在 mod 資料夾最上層：遊戲主選單的模組畫面選到這個 mod 時顯示它。
    不是從 Workshop 裝的（手動解壓、install.bat）遊戲只讀這張；從 Workshop 裝的，遊戲先抓 Workshop 的預覽圖，
    這個 mod 的預覽圖是 GIF，遊戲解不開，也會改讀這張。
    公開 repo 不放這張圖（圖裡是遊戲畫面），從原始碼建置時沒有它，只提醒、照樣安裝與打包。"""
    if PREVIEW.is_file():
        shutil.copy2(PREVIEW, dest / PREVIEW.name)
    else:
        print("提醒：沒有 preview.png（模組畫面選到這個 mod 時顯示的圖），模組畫面不會顯示預覽圖；mod 本身照常運作。")


class WindowGroupsMod(modkit.OfficialMod):
    """OfficialMod 加上 preview.png：安裝、打包、check 的官方掃描都經過 fill，三邊放進去的檔一樣。"""

    def fill(self, dest: Path, version: str, extra=None) -> None:
        super().fill(dest, version, extra)
        add_preview(dest)


MOD = WindowGroupsMod(
    root=HERE.parent,
    mod_id="dbfoxtw.window-groups",  # 和 mod/src/WindowGroupsMod.cs 的 ModId 一致
    name="Window Groups",
    description=("Save the container and machine windows you have open, and where they are, as a group; "
                 "press one key to bring that group back and put every window where it was. "
                 "By default Ctrl+Shift+1 to 9 saves and Ctrl+1 to 9 recalls, 20 groups in all; "
                 "Ctrl+0 opens a list of your groups to recall, rename, renumber or delete them. "
                 "Change the keys in the mod settings. Your save files are never modified."),
    assembly="ProbablyStolenWindowGroups",
    zip_name="ProbablyStolen-WindowGroups",
    debug_note=("這個檔存在時，mod 會把每次儲存、叫出群組時每個視窗的經過（找到沒有、開了沒有、位置）、按了鍵但不動作的原因"
                "寫進 Player.log（存檔資料夾，前綴 [Window Groups]:）。\n"),
)

if __name__ == "__main__":
    modkit.official_main(MOD)
