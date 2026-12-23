r"""從原始碼建置 mod 並安裝到遊戲（正式版的官方 mod 格式，不需要 MelonLoader）。

事前準備：.NET SDK 8 以上、Python 3.10 以上（pip install -r requirements.txt）。編譯時參考遊戲的
Probably Stolen_Data\Managed（只讀）。

用法：
  python tools/install.py build        產生資料並編譯 mod（不動遊戲）
  python tools/install.py install      建置後安裝到遊戲的 Mods\dbfoxtw.zh-hant\（整個資料夾清空重放）
  python tools/install.py uninstall    移除 Mods\dbfoxtw.zh-hant\（設定與資料保留，訊息會說在哪裡）
都可加 --game "遊戲資料夾"（也可設環境變數 PS_GAME_DIR）；install 可加 --font 手寫字型.ttf（支援繁體的手寫字型，
取代遊戲的簡體手寫字型），以及 --debug（記錄後備轉換到 ModData 的 misses.tsv、每分鐘統計、缺翻自我測試）。
第一次安裝後，要在遊戲的 mod 管理畫面啟用這個 mod，再重開遊戲。
找遊戲資料夾、編譯、產生 manifest.xml、安裝的做法在共用的 modkit.py（Probably Stolen 的 mod 都用同一份），
這裡只寫這個 mod 的名稱與翻譯資料、字型的安裝。
"""
from __future__ import annotations

import argparse
import shutil
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
# 共用的 modkit.py 在 repo 根目錄的 tools/（私人 monorepo 與合併的公開 repo 都是），往上層找
sys.path.insert(0, str(next((d for d in (HERE, *(p / "tools" for p in HERE.parents)) if (d / "modkit.py").is_file()), HERE)))
import modkit  # noqa: E402
# build_mod_data 在頂層 import OpenCC（建置時從 pip 的 OpenCC 轉出字典），只在建置、安裝的路上才 import：移除用不到 OpenCC

ROOT = HERE.parent
DATA_OUT = ROOT / "build" / "mod-data"
# mod 資料夾裡放翻譯資料與手寫字型的子資料夾（和 mod/src/ZhHantMod.cs 的 DataDir 一致）。
# 不用 Textures、Sounds 這類名稱：遊戲的 mod 載入器會自己載入那些資料夾
DATA_DIR = "data"
# 主選單的模組畫面選到這個 mod 時顯示的圖，放在 mod 資料夾最上層。遊戲對不是從 Workshop 裝的 mod（Nexus、手動解壓、這支安裝的）
# 只讀這張；從 Workshop 裝的會先抓 Workshop 頁面的預覽圖，抓不到才讀它。沒有這張（公開 repo 不放圖）時照樣能建置、安裝與打包
PREVIEW = "preview.png"


class ZhHantMod(modkit.OfficialMod):
    """OfficialMod 加上預覽圖：安裝、打包與官方掃描組資料夾都經過 fill，三邊放進去的檔一樣。
    圖從 self.root 找（用的時候才組路徑）：私人 repo 的工具會把 root 換成自己的資料夾。"""

    def fill(self, dest: Path, version: str, extra=None) -> None:
        def add_all(d: Path) -> None:
            src = self.root / PREVIEW
            if src.is_file():
                shutil.copy2(src, d / PREVIEW)
            else:
                print(f"提醒：沒有 {PREVIEW}（主選單的模組畫面選到這個 mod 時顯示的圖），模組畫面不顯示預覽。")
            if extra:
                extra(d)
        super().fill(dest, version, add_all)


MOD = ZhHantMod(
    root=ROOT,
    mod_id="dbfoxtw.zh-hant",  # 和 mod/src/ZhHantMod.cs 的 ModId 一致
    name="Traditional Chinese Translation",
    description=("Shows the game's Simplified Chinese text as Traditional Chinese (Taiwan usage), "
                 "converting it at display time; game files, string tables and saves are not modified. "
                 "Select Simplified Chinese in the game's language options to use it."),
    assembly="ProbablyStolenZhHant",
    zip_name="ProbablyStolen-ZhHant",
    debug_note="這個檔存在時，mod 會記錄後備轉換（ModData 的 misses.tsv）、每分鐘統計，並做缺翻自我測試。\n",
)


def find_game_dir(explicit: str | None = None) -> Path:
    return modkit.find_game_dir(explicit, demo=False)


is_game_running = modkit.is_game_running


def build_dll(game: Path) -> None:
    MOD.build(game)


def data_files(data: Path, font: Path | None, font_license: Path | None = None):
    """傳回給 modkit.OfficialMod 的 extra：把翻譯資料（build_mod_data 的輸出）、OpenCC 字典與手寫字型放進 mod 資料夾的 data\\。"""
    import build_mod_data

    def extra(dest: Path) -> None:
        out = dest / DATA_DIR
        out.mkdir(parents=True, exist_ok=True)
        for name in build_mod_data.DATA_FILES + build_mod_data.OPTIONAL_FILES:
            if (data / name).is_file():
                shutil.copy2(data / name, out / name)
        shutil.copytree(data / "opencc", out / "opencc")
        if font:
            shutil.copy2(font, out / f"handwritten{font.suffix.lower()}")
            print(f"手寫字型：{font.name}")
        if font_license:
            shutil.copy2(font_license, out / "handwritten-font-LICENSE.txt")
    return extra


FONT_SUFFIXES = {".ttf", ".otf"}  # mod 只讀 data\handwritten.ttf／.otf（mod/src/ZhHantMod.cs 的 ApplyHandwrittenFont）


def check_font(font: Path) -> Path:
    """--font 指定的手寫字型：在開始安裝（刪掉舊版）之前檢查，不然要等裝到一半才失敗，新版就少了字型。"""
    if not font.is_file():
        raise SystemExit(f"{'手寫字型不是檔案' if font.exists() else '找不到手寫字型檔'}：{font}")
    if font.suffix.lower() not in FONT_SUFFIXES:
        raise SystemExit(f"手寫字型要是 .ttf 或 .otf：{font}")
    return font


def check_font_location(game: Path, font: Path | None) -> None:
    """字型不能放在要裝的 mod 資料夾裡（例如現在裝著的 data 資料夾裡的 handwritten.ttf）：安裝會先清空那個資料夾，
    最後複製字型時檔案已經不在了（GPT 審查 2026-12-04-2007-release #2）。"""
    if font is not None and font.resolve().is_relative_to(MOD.mod_dir(game).resolve()):
        raise SystemExit(f"手寫字型 {font} 在要裝的 mod 資料夾 {MOD.mod_dir(game)} 裡面，安裝會先清空那個資料夾；"
                         "請先把字型複製到別的地方（例如這個 mod 的 fonts 資料夾）再指定")


def install_files(game: Path, data: Path, font: Path | None, debug: bool = False) -> None:
    """把編譯好的 mod 與資料裝到 <遊戲>\\Mods\\dbfoxtw.zh-hant\\。debug：放除錯標記檔。"""
    check_font_location(game, font)  # 清空舊版之前（呼叫端最好在建置之前就先檢查一次）
    MOD.install(game, debug, data_files(data, font))


def uninstall(game: Path) -> None:
    MOD.uninstall(game)


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("action", choices=["build", "install", "uninstall"])
    ap.add_argument("--game")
    ap.add_argument("--debug", action="store_true", help="除錯模式（見上）")
    ap.add_argument("--font", help="手寫字型 .ttf/.otf（預設 fonts/handwritten.ttf 或 .otf，沒有就維持遊戲原本的字型）")
    args = ap.parse_args()
    game = find_game_dir(args.game)
    if args.action == "uninstall":
        uninstall(game)
        return
    font = None
    if args.action == "install":
        modkit.require_game_closed()
        font = check_font(Path(args.font)) if args.font else next(
            (p for p in (ROOT / "fonts" / "handwritten.ttf", ROOT / "fonts" / "handwritten.otf") if p.is_file()), None)
        check_font_location(game, font)
    import build_mod_data
    build_mod_data.build(ROOT / "data", DATA_OUT)
    build_dll(game)
    if args.action == "install":
        install_files(game, DATA_OUT, font, args.debug)


if __name__ == "__main__":
    main()
