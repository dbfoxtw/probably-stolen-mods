r"""建置 mod 並安裝到遊戲（正式版的官方 mod 格式，不需要 MelonLoader；只用 Python 標準函式庫，不用另外裝套件）。

事前準備：.NET SDK 8 以上（mod 是 net48，離線測試 mod\verify 是 net8.0）、Python 3.10 以上。編譯時參考正式版遊戲的
Probably Stolen_Data\Managed（只讀）。

用法：
  python tools/install.py build        編譯 mod（不動遊戲）
  python tools/install.py install      編譯後裝到遊戲的 Mods\dbfoxtw.item-quick-info\（整個資料夾清空重放；
                                       --debug：放除錯標記檔，Player.log 會記每次開始顯示時畫了幾個標籤、前 20 個物品的內容，
                                       和「效能｜」開頭的效能量測；
                                       --perf：量效能用（自動加 --debug），另外放 perf 標記檔：每按一次顯示的鍵換一種對照組模式
                                       （正常、不擺位置、不重算、都不做、位置沒變不重設），物品內容不記。
                                       一般安裝會清空 mod 資料夾，perf 標記就沒了）
                                       --longest：看字串長度用（自動加 --debug），另外放 longest 標記檔：資訊框與設定的字
                                       都改顯示英、德、法、西、俄、波蘭文裡最寬的那個（install-longest.bat）
  python tools/install.py uninstall    移除 Mods\dbfoxtw.item-quick-info\（ModData 裡的設定與按鍵、1.3.0 以前的 ModConfigs 保留，
                                       訊息會說在哪裡）
  python tools/install.py package      編譯後打包給玩家的 zip（build\ProbablyStolen-ItemQuickInfo-<版本>.zip，最上層是
                                       dbfoxtw.item-quick-info\，不動遊戲；--out 改輸出資料夾）
都可加 --game "遊戲資料夾"（也可設環境變數 PS_GAME_DIR）。
安裝、打包都會把 mod 根目錄的 preview.png（主選單的模組畫面顯示的圖）放進 mod 資料夾最上層；沒有這張圖時只印提醒、照樣繼續。
第一次安裝後，要在遊戲的 mod 管理畫面啟用這個 mod，再重開遊戲。
找遊戲資料夾、編譯、產生 manifest.xml、安裝、打包的做法在共用的 modkit.py（Probably Stolen 的 mod 都用同一份），
這裡只寫這個 mod 的設定。
"""
from __future__ import annotations

import argparse
import shutil
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
# 共用的 modkit.py 在 repo 根目錄的 tools/（私人 monorepo 與合併的公開 repo 都是），往上層找
sys.path.insert(0, str(next((d for d in (HERE, *(p / "tools" for p in HERE.parents)) if (d / "modkit.py").is_file()), HERE)))
import modkit  # noqa: E402

# 主選單的模組畫面選到這個 mod 時顯示的圖。遊戲讀 mod 資料夾最上層的 preview.png：不是從 Workshop 裝的
# （Nexus、手動解壓、install）只讀這張；從 Workshop 裝的先抓 Workshop 的預覽圖，那張是 GIF，遊戲解不開，也退回讀這張。
# 公開 repo 沒有這張圖（圖裡有遊戲的截圖），從原始碼建置照樣能裝、能打包，只是模組畫面沒有圖。
PREVIEW = HERE.parent / "preview.png"


def add_preview(dest: Path) -> None:
    """把 preview.png 放進 mod 資料夾最上層；沒有就印提醒、照樣繼續。"""
    if PREVIEW.is_file():
        shutil.copy2(PREVIEW, dest / PREVIEW.name)
    else:
        print("提醒：沒有 preview.png（主選單的模組畫面選到這個 mod 時顯示的圖），模組畫面不會顯示預覽圖。")


class ItemQuickInfoMod(modkit.OfficialMod):
    """OfficialMod 加上 preview.png：安裝、打包、check 的官方掃描都經過 fill，三邊放進去的檔一樣。
    不改共用的 modkit.py：它是每個 mod 共用的打包程式，改了每個 mod 傳上去的內容都要重新確認。"""

    def fill(self, dest: Path, version: str, extra=None) -> None:
        def add(d: Path) -> None:
            add_preview(d)
            if extra:
                extra(d)
        super().fill(dest, version, add)


MOD = ItemQuickInfoMod(
    root=HERE.parent,
    mod_id="dbfoxtw.item-quick-info",  # 和 mod/src/ItemQuickInfoMod.cs 的 ModId 一致
    name="Item Quick Info",
    # 不列會顯示哪些資訊（和按鍵的說明一樣）：不然每加一種資訊這裡也要跟著改。
    # 不寫 Unofficial：模組畫面上本來就全是 mod，官方規定只要求不冒充本體。
    # 1.4.0 起設定在店內設定視窗（主選單的齒輪是灰的），所以這裡寫怎麼打開；不改存檔不用提（只有英文）
    description=("Hold Tab to show info right on the items on screen, based on your settings and the item type. "
                 "Release to hide. To change the settings, show the info in the store and click the Item Quick Info button "
                 "(top-right corner by default). The keys and the button's position are in Options, in the Item Quick Info section after Key Binds."),
    assembly="ProbablyStolenItemQuickInfo",
    zip_name="ProbablyStolen-ItemQuickInfo",
    debug_note=("這個檔存在時，mod 會在每次開始顯示時把畫了幾個標籤、前 20 個物品的識別值與每行內容寫進 Player.log"
                "（存檔資料夾，前綴 [Item Quick Info]:），也會記「效能｜」開頭的效能量測（每次按住、沒按的期間各一行）。\n"),
)

# 效能的對照組標記：mod 用 ModHelper.ModFileExists(ModId, "perf") 判斷（mod/src/ItemQuickInfoMod.cs 的 EnsureDebugFlag）
PERF_FILE = "perf"
PERF_NOTE = ("這個檔存在時，每按一次顯示的鍵換一種對照組模式（正常 → 不擺位置 → 不重算 → 都不做 → 位置沒變不重設 → 正常…，"
             "換場景時回到正常），Player.log 記「效能｜」開頭的量測，物品內容不記。只在量效能時放，平常測試不要放"
             "（看到的行為會跟著模式變）。\n")


def take_perf_flag(argv: list[str]) -> bool:
    """--perf 是這個 mod 自己的參數，共用的 official_main 不認得：先從 argv 拿掉，並當作 --debug。"""
    if "--perf" not in argv:
        return False
    argv[:] = [a for a in argv if a != "--perf"]
    if "--debug" not in argv:
        argv.append("--debug")
    return True


def write_perf_flag(argv: list[str]) -> None:
    """install 完把 perf 標記寫進裝好的 mod 資料夾。遊戲資料夾照 --game 與環境變數找，和 official_main 找的同一個。"""
    ap = argparse.ArgumentParser(add_help=False)
    ap.add_argument("action", nargs="?")
    ap.add_argument("--game")
    args, _ = ap.parse_known_args(argv[1:])
    if args.action != "install":
        print("--perf 只在 install 時有用，這次沒有放 perf 標記。")
        return
    dest = MOD.mod_dir(modkit.find_game_dir(args.game, demo=False))
    (dest / PERF_FILE).write_text(PERF_NOTE, encoding="utf-8")
    print(f"已放效能的對照組標記：{dest / PERF_FILE}（重新用 install.bat 安裝就會拿掉）")


if __name__ == "__main__":
    perf = take_perf_flag(sys.argv)
    modkit.official_main(MOD)
    if perf:
        write_perf_flag(sys.argv)
