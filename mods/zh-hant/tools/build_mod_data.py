r"""組出 mod 要放進 mod 資料夾的 data\（<遊戲>\Mods\dbfoxtw.zh-hant\data\）的資料：翻譯規則（data/）加上 OpenCC s2tw 字典。

翻譯規則不含遊戲原文（見 data/ 各檔開頭的說明），mod 在遊戲裡讀簡中字串表、逐條即時翻譯。
例外是 old-items.tsv：存檔裡舊版的物品文字（遊戲讀檔照拿到物品時的簡中設回去），是官方改字串表以前的簡中原句，
mod 把它們對到現在的譯文；放進 mod 包與公開 repo 經過作者同意。
OpenCC 字典取自 Python 套件 OpenCC（pip install OpenCC==1.4.2）附的 .ocd2，用套件內的 opencc_dict 轉成文字檔。

用法：python tools/build_mod_data.py [翻譯規則資料夾，預設 data] [輸出資料夾，預設 build/mod-data]
輸出資料夾不能和翻譯規則資料夾重疊，也不能是 mod 資料夾本身或它的上層。重建時只換掉這個工具產生的東西：
輸出裡的 opencc/ 整個資料夾都是這個工具產生的（export_opencc 寫的字典、LICENSE 與 README.txt），所以整個換掉；
其他只換 DATA_FILES、OPTIONAL_FILES 列的那幾個檔，輸出資料夾裡別的檔留著。opencc/ 刪不掉、或是目錄連結時停下。
"""
from __future__ import annotations

import json
import os
import shutil
import subprocess
import sys
from pathlib import Path

import opencc

ROOT = Path(__file__).resolve().parents[1]
OPENCC_DICTS = ["CJK_Compatibility_Ideographs", "STPhrases", "STPhrases_GeneratedFromRegionalPhrases",
                "STCharacters", "TWVariantsPhrases", "TWVariants"]  # 要和 mod/src/OpenCC.cs 一致
DATA_FILES = ["terms.tsv", "overrides.tsv", "args.tsv", "hardcoded.tsv", "indent.tsv", "tables.txt"]
# 選用的：沒有 fills.tsv 時缺翻改顯示英文；overrides-old.tsv 只在要支援另一條 Steam 分支（舊版遊戲、原文不同）時才有；
# 沒有 old-items.tsv（存檔裡舊版的物品文字）時，以前拿到的物品照舊走後備轉換
OPTIONAL_FILES = ["fills.tsv", "overrides-old.tsv", "old-items.tsv"]


def export_opencc(out: Path) -> None:
    pkg = Path(opencc.__file__).parent
    share = pkg / "clib" / "share" / "opencc"
    tool = next((p for p in (pkg / "clib" / "bin" / "opencc_dict.exe", pkg / "clib" / "bin" / "opencc_dict") if p.is_file()), None)
    if tool is None:
        raise SystemExit("找不到 OpenCC 套件附的 opencc_dict，請安裝 OpenCC==1.4.2")
    config = json.loads((share / "s2tw.json").read_text(encoding="utf-8"))
    used = sorted(set(_dict_files(config)))
    if used != sorted(f"{d}.ocd2" for d in OPENCC_DICTS):
        raise SystemExit(f"s2tw.json 用到的字典和 mod 不同，要更新 mod/src/OpenCC.cs：{used}")
    out.mkdir(parents=True, exist_ok=True)
    for d in OPENCC_DICTS:
        subprocess.run([str(tool), "-i", str(share / f"{d}.ocd2"), "-o", str(out / f"{d}.txt"),
                        "-f", "ocd2", "-t", "text"], check=True)
    dist = next(pkg.parent.glob("opencc-*.dist-info"), None) or next(pkg.parent.glob("OpenCC-*.dist-info"))
    lic = next((p for p in (dist / "licenses" / "LICENSE", dist / "LICENSE") if p.is_file()))
    shutil.copy2(lic, out / "LICENSE")
    (out / "README.txt").write_text(
        f"OpenCC {opencc.__version__}（https://github.com/BYVoid/OpenCC）的 s2tw 字典，"
        "由 Python 套件附的 .ocd2 以 opencc_dict 轉成文字檔，內容未修改。授權：Apache License 2.0（見 LICENSE）。\n",
        encoding="utf-8", newline="\n")


def _dict_files(node):
    if isinstance(node, dict):
        if node.get("type") == "ocd2":
            yield node["file"]
        for v in node.values():
            yield from _dict_files(v)
    elif isinstance(node, list):
        for v in node:
            yield from _dict_files(v)


def _check_dirs(data: Path, out: Path) -> None:
    """輸出資料夾會先清掉這個工具產生的東西，指錯了可能刪到翻譯規則或整個 repo：輸入、輸出重疊，
    或輸出是 mod 資料夾本身、它的上層時拒絕。"""
    d, o = data.resolve(), out.resolve()
    if d == o or d.is_relative_to(o) or o.is_relative_to(d):
        raise SystemExit(f"輸入 {data} 和輸出 {out} 是同一個資料夾或互相包含，請把輸出指到別的地方（預設 build/mod-data）")
    if ROOT.resolve().is_relative_to(o):
        raise SystemExit(f"輸出 {out} 是 mod 資料夾本身或它的上層，請把輸出指到別的地方（預設 build/mod-data）")


def _remove_opencc(d: Path) -> None:
    """清掉上次產生的 opencc/。刪不掉（檔案被占用、沒有權限）就停下：安靜繼續的話，留著的舊字典會和新的混在一起。
    是目錄連結（symlink、Windows 的 junction）時拒絕：刪下去會刪到連結指向的別的資料夾，或留著連結、把字典寫進別處。"""
    if not os.path.lexists(d):
        return
    # 連結本身的實際路徑和「上層的實際路徑＋opencc」不同，就是連結（symlink 與 junction 都抓得到，不靠 3.12 才有的 is_junction）
    real = os.path.normcase(os.path.realpath(d))
    if d.is_symlink() or real != os.path.normcase(os.path.join(os.path.realpath(d.parent), d.name)):
        raise SystemExit(f"{d} 是目錄連結，不刪（會刪到連結指向的地方）；請自己拿掉這個連結再重建")
    if not d.is_dir():
        raise SystemExit(f"{d} 不是資料夾，不刪；請自己確認後拿掉再重建")
    try:
        shutil.rmtree(d)
    except OSError as e:
        raise SystemExit(f"刪不掉上次產生的 {d}（{e}）；關掉用著它的程式（例如開著字典的編輯器）再重建") from None


def build(data: Path, out: Path) -> None:
    _check_dirs(data, out)
    # 只清掉自己產生的，不整個刪輸出資料夾：opencc/ 整個資料夾都是 export_opencc 寫的（字典、LICENSE、README.txt），整個換掉；
    # 翻譯規則只刪 DATA_FILES、OPTIONAL_FILES 那幾個檔（沒有 fills.tsv、overrides-old.tsv 時舊的要拿掉），輸出資料夾裡別的東西留著
    _remove_opencc(out / "opencc")
    for name in DATA_FILES + OPTIONAL_FILES:
        (out / name).unlink(missing_ok=True)
    out.mkdir(parents=True, exist_ok=True)
    export_opencc(out / "opencc")
    for name in DATA_FILES:
        shutil.copy2(data / name, out / name)
    for name in OPTIONAL_FILES:
        if (data / name).is_file():
            shutil.copy2(data / name, out / name)
    print(f"OpenCC {opencc.__version__} 字典 {len(OPENCC_DICTS)} 個＋翻譯規則 → {out}")


def main() -> None:
    data = Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "data"
    out = Path(sys.argv[2]) if len(sys.argv) > 2 else ROOT / "build" / "mod-data"
    build(data, out)


if __name__ == "__main__":
    main()
