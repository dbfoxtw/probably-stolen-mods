r"""建置 mod 並安裝到遊戲（正式版的官方 mod 格式，不需要 MelonLoader；只用 Python 標準函式庫，不用另外裝套件）。

事前準備：.NET SDK 8 以上（mod 是 net48，離線測試 mod\verify 是 net8.0）、Python 3.10 以上。編譯時參考正式版遊戲的
Probably Stolen_Data\Managed（只讀）。

用法：
  python tools/install.py build        編譯 mod（不動遊戲）
  python tools/install.py install      編譯後裝到遊戲的 Mods\dbfoxtw.close-all-windows\（整個資料夾清空重放；
                                       --debug：放除錯標記檔，Player.log 會記每次一鍵關閉時開著的視窗與面板、鎖頭與 ESC 的動作）
  python tools/install.py uninstall    移除 Mods\dbfoxtw.close-all-windows\（設定 ModConfigs 與資料 ModData：按鍵、記住的鎖保留，
                                       訊息會說在哪裡）
  python tools/install.py package      編譯後打包給玩家的 zip（build\ProbablyStolen-CloseAllWindows-<版本>.zip，最上層是
                                       dbfoxtw.close-all-windows\，不動遊戲；--out 改輸出資料夾）
都可加 --game "遊戲資料夾"（也可設環境變數 PS_GAME_DIR）。
第一次安裝後，要在遊戲的 mod 管理畫面啟用這個 mod，再重開遊戲。
這個資料夾最上層有 preview.png 的話，安裝與打包都會把它放進 mod 資料夾最上層（主選單模組畫面選到這個 mod 時顯示的圖）；
沒有就只印一句提醒、照樣裝、照樣打包（公開 repo 沒有這張圖，從原始碼建置也能用）。
找遊戲資料夾、編譯、產生 manifest.xml、安裝、打包的做法在共用的 modkit.py（Probably Stolen 的 mod 都用同一份），
這裡只寫這個 mod 的設定。
"""
from __future__ import annotations

import shutil
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
# 共用的 modkit.py 在 repo 根目錄的 tools/（私人 monorepo 與合併的公開 repo 都是），往上層找
sys.path.insert(0, str(next((d for d in (HERE, *(p / "tools" for p in HERE.parents)) if (d / "modkit.py").is_file()), HERE)))
import modkit  # noqa: E402

# 主選單模組畫面的預覽圖。遊戲對不是從 Workshop 裝的 mod 只讀 mod 資料夾最上層的 preview.png；
# 從 Workshop 裝的會先抓 Workshop 的預覽圖，可是它是 GIF、遊戲解不開，也會退回讀這張。
PREVIEW = HERE.parent / "preview.png"


def add_preview(dest: Path) -> None:
    """把 preview.png（有的話）放進 mod 資料夾最上層。"""
    if PREVIEW.is_file():
        shutil.copy2(PREVIEW, dest / PREVIEW.name)
    else:
        print("提醒：沒有 preview.png（主選單模組畫面選到這個 mod 時顯示的圖），模組畫面不顯示預覽。")


class CloseAllWindowsMod(modkit.OfficialMod):
    """OfficialMod 加上 preview.png：安裝、打包與官方掃描組資料夾都經過 fill，三邊放進去的檔一樣。"""

    def fill(self, dest: Path, version: str, extra=None) -> None:
        def add_all(d: Path) -> None:
            add_preview(d)
            if extra:
                extra(d)
        super().fill(dest, version, add_all)


MOD = CloseAllWindowsMod(
    root=HERE.parent,
    mod_id="dbfoxtw.close-all-windows",  # 和 mod/src/CloseAllWindowsMod.cs 的 ModId 一致
    name="Close All Windows",
    description=("Press Backspace to close every container and machine window at once "
                 "(change the key in Options > Key Binds). Click the lock left of a window's close button to keep "
                 "that window open: locked windows are skipped by this key, by Esc and by the game's limit on open "
                 "windows. Documents and everything else Esc can close can be included in the mod settings. "
                 "Your save files are never modified."),
    assembly="ProbablyStolenCloseAllWindows",
    zip_name="ProbablyStolen-CloseAllWindows",
    debug_note=("這個檔存在時，mod 會把每次一鍵關閉時開著的視窗與面板、鎖頭與 ESC 的動作寫進 Player.log"
                "（存檔資料夾，前綴 [Close All Windows]:）。\n"),
)

if __name__ == "__main__":
    modkit.official_main(MOD)
