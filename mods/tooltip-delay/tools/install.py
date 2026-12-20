r"""建置 mod 並安裝到遊戲（正式版的官方 mod 格式，不需要 MelonLoader；只用 Python 標準函式庫，不用另外裝套件）。

事前準備：.NET SDK 8 以上（mod 是 net48，離線測試 mod\verify 是 net8.0）、Python 3.10 以上。編譯時參考正式版遊戲的
Probably Stolen_Data\Managed（只讀）。

用法：
  python tools/install.py build        編譯 mod（不動遊戲）
  python tools/install.py install      編譯後裝到遊戲的 Mods\dbfoxtw.tooltip-delay\（整個資料夾清空重放；
                                       --debug：放除錯標記檔，Player.log 會記換目標時要等幾秒、按熱鍵）
  python tools/install.py uninstall    移除 Mods\dbfoxtw.tooltip-delay\（設定 ModConfigs\dbfoxtw.tooltip-delay.json：
                                       兩個秒數與兩個熱鍵保留，訊息會說在哪裡）
  python tools/install.py package      編譯後打包給玩家的 zip（build\ProbablyStolen-TooltipDelay-<版本>.zip，最上層是
                                       dbfoxtw.tooltip-delay\，不動遊戲；--out 改輸出資料夾）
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
    不是從 Workshop 訂閱的（手動解壓、install.bat）遊戲只讀這張；Workshop 的預覽圖是會動的 GIF，
    遊戲解不開，也會退回讀這張。公開的原始碼沒有這張圖（圖裡有遊戲畫面），所以沒有時只提醒、照樣裝與打包。"""
    if PREVIEW.is_file():
        shutil.copy2(PREVIEW, dest / PREVIEW.name)
    else:
        print("提醒：沒有 preview.png，模組畫面選到這個 mod 時不顯示圖（mod 本身照常能用）。")


class TooltipDelayMod(modkit.OfficialMod):
    """OfficialMod 加上預覽圖：安裝、打包、check 的官方掃描都經過 fill，三邊放進去的檔一樣。"""

    def fill(self, dest: Path, version: str, extra=None) -> None:
        super().fill(dest, version, extra)
        add_preview(dest)


MOD = TooltipDelayMod(
    root=ROOT,
    mod_id="dbfoxtw.tooltip-delay",  # 和 mod/src/TooltipDelayMod.cs 的 ModId 一致
    name="Tooltip Delay",
    description=("Tooltips wait until the mouse stays on the same item or object for a moment (0.5 seconds by default), "
                 "so they stop flashing while you move across full containers. Two optional hotkeys, set in this mod's "
                 "settings, hide tooltips or turn the delay off. Your save files are never modified."),
    assembly="ProbablyStolenTooltipDelay",
    zip_name="ProbablyStolen-TooltipDelay",
    debug_note=("這個檔存在時，mod 會把每次換目標（物品或店裡的物件）要等幾秒、是不是接著看下一個，以及按熱鍵的動作寫進 Player.log"
                "（存檔資料夾，前綴 [Tooltip Delay]:）。\n"),
)

if __name__ == "__main__":
    modkit.official_main(MOD)
