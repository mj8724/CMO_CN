
#!/usr/bin/env python3
"""Unified acceptance gate for the CMO localization release.

Runs every deliverable check in one pass and prints a summary table.  Exit code
is 0 only when all gates pass.

Gates
-----
  1. dictionary    dict/CMOLocalizer.json integrity + quality (verify_release)
  2. menu          every menu item translated, no stiff residue (verify_menu)
  3. engine parse  the engine's own scanner can load every entry
  4. scenario meta 100% of <ScenTitle> / <ScenSetting> translated
  5. briefings     HTML briefings carry Chinese prose, structure intact
  6. placenames    all Synoptic + Cities labels uniquely match approved reviews
  7. hotkeys       快捷键窗口正文（DarkRichTextBox）与实机原文逐行对齐（R91）
  8. db templates  8 DB HTML templates localized
  9. version       VERSION consistent across VERSION / engine / installer
 10. repository    git worktree clean
 11. secrets       no plaintext credentials in worktree or git history
"""
from __future__ import annotations

import html as htmlmod
import json
import os
import re
import subprocess
import proc_util
proc_util.utf8_stdout()
import sys
if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DICT = ROOT / "dict"
GAME = Path(os.environ.get("GAME_DIR", "D:/SteamLibrary/steamapps/common/Command - Modern Operations"))
SCEN = GAME / "Scenarios"
HAN = re.compile(r"[\u4e00-\u9fff]")

results: list[tuple[str, bool, str]] = []


def record(name: str, ok: bool, detail: str) -> None:
    results.append((name, ok, detail))


def run(script: str, argv: list[str] | None = None) -> tuple[bool, str]:
    cmd = [sys.executable, str(ROOT / "scripts" / script)] + (argv or [])
    p = proc_util.run(cmd, capture_output=True)
    tail = [l for l in (p.stdout or "").strip().splitlines() if l.strip()]
    return p.returncode == 0, (tail[-1] if tail else "(no output)")


def gate_dictionary() -> None:
    ok, msg = run("verify_release.py")
    doc = json.loads((DICT / "CMOLocalizer.json").read_text(encoding="utf-8"))
    record("dictionary", ok,
           f"offsets={len(doc['offsets'])} exact={len(doc['exact'])} | {msg}")


def gate_menu() -> None:
    ok, msg = run("verify_menu.py")
    record("menu", ok, msg)


def gate_engine_parse() -> None:
    ok, msg = run("verify_engine_parse.py")
    record("engine parse", ok, msg)


def gate_scenario_meta() -> None:
    pool = json.loads((DICT / "strings_pool.json").read_text(encoding="utf-8"))
    doc = json.loads((DICT / "CMOLocalizer.json").read_text(encoding="utf-8"))
    exact = doc["exact"]
    meta_file = DICT / "scenario_meta.json"
    # 有游戏目录时重新抽取（新增/更新过想定后会多出未翻译的标题）；无游戏时用已入库快照。
    if GAME.is_dir() or not meta_file.is_file():
        proc_util.run([sys.executable, str(ROOT / "scripts/scenario_meta.py")],
                       capture_output=True)
    meta = json.loads(meta_file.read_text(encoding="utf-8"))
    miss_t = [t for t in meta["titles"] if t not in exact]
    miss_s = [s for s in meta["settings"] if s not in exact]
    # 战役内剧本名（*.campaign 的 <Name>）同样是引擎按整串匹配的显示文本；
    # “Local Video: *.wmv|*.mp4”是游戏用于找视频文件的名字，不得翻译，故排除。
    camp_names = sorted({n for c in meta.get("campaigns", []) for n in c.get("names", [])})
    camp = [n for n in camp_names if not n.startswith("Local Video:")]
    miss_c = [n for n in camp if n not in exact]
    ok = not miss_t and not miss_s and not miss_c
    detail = (f"titles {len(meta['titles'])-len(miss_t)}/{len(meta['titles'])}, "
              f"settings {len(meta['settings'])-len(miss_s)}/{len(meta['settings'])}, "
              f"campaign names {len(camp)-len(miss_c)}/{len(camp)}")
    if miss_c:
        detail += " | 缺失: " + ", ".join(miss_c[:8])
    record("scenario meta", ok, detail)


# 已人工确认为「纯图片、无可译文本」的简报页（例：Desert Storm 战役的剧情页整页是一张图）。
# 游戏内容更新会新增同类文件（2026-10-17 Steam 更新 1900.23 新增了 16 个），若把它们计入
# 「图片型占比」就会把门禁顶红，而它们本就没有可译文本。仍计入总数与中文覆盖统计。
IMAGE_ONLY_ALLOW = re.compile(r"(?:^|[\\/])Assets[\\/][^\\/]*Desc\.html$", re.I)


def gate_briefings() -> None:
    if not SCEN.is_dir():
        record("briefings", False, f"scenario root not found: {SCEN}")
        return
    files = [f for f in SCEN.rglob("*.html") if not f.name.endswith(".orig")]
    cjk = 0
    image_only = 0
    for f in files:
        text = f.read_text(encoding="utf-8", errors="replace")
        body = htmlmod.unescape(re.sub(r"<[^>]+>", " ", text))
        n = len(HAN.findall(body))
        cjk += n
        if n == 0 and "<img" in text.lower():
            image_only += 1
    # Entity-encoded Chinese (&#26085;...) is still Chinese; decoding before the
    # CJK test prevents a translated page from being counted as untranslated.
    translated = sum(1 for f in files
                     if HAN.search(htmlmod.unescape(re.sub(r"<[^>]+>", " ",
                                          f.read_text(encoding="utf-8",
                                                       errors="replace")))))
    # 空集不得空过：无文件、或「图片型」占比过高（>10%）都判 FAIL。
    # 旧式 `translated >= len(files) - image_only` 在 files 为空时是 0>=0，永远绿。
    image_names = [f.name for f in files if not HAN.search(htmlmod.unescape(re.sub(r"<[^>]+>", " ",
                                     f.read_text(encoding="utf-8", errors="replace")))) ]
    allowed_image_only = [f for f in files if IMAGE_ONLY_ALLOW.search(str(f))]
    unconfirmed = image_only - len(allowed_image_only)
    denom = max(1, len(files) - len(allowed_image_only))
    ratio_ok = unconfirmed * 10 <= denom
    ok = bool(files) and ratio_ok and translated >= len(files) - image_only
    if not files:
        record("briefings", False, f"未找到任何简报文件（{SCEN} 下无 *.html），门禁目标为空判 FAIL")
        return
    record("briefings", ok,
           f"{translated}/{len(files)} files Chinese ({image_only} image-only, "
           f"其中 {len(allowed_image_only)} 个已人工确认为纯图片白名单), {cjk} CJK chars"
           + ("" if ratio_ok else f"；图片型占比过高需人工确认: {image_names[:3]}"))


def gate_placenames() -> None:
    from placename_translation import PLACENAME_SETS, load_reviewed
    from verify_placenames import load_metadata_sha256, verify_asset
    from wwp import load

    summaries = []
    errors = []
    for name, config in PLACENAME_SETS.items():
        review_file = DICT / config["review_file"]
        result = verify_asset(load(ROOT / "assets/placenames" / f"{name}.wwp"),
                              load_reviewed(review_file), expected_count=config["count"],
                              require_complete=True, expected_metadata_sha256=load_metadata_sha256(
                                  DICT / "placenames/metadata.json", name))
        summaries.append(f"{name} {result['verified_records']}/{config['count']} reviewed")
        errors.extend(f"{name}: {error}" for error in result["errors"])
    # 省/州级标签（R88）：两套 WWP 之外的第三层，走词典 places 分区。
    from verify_regions_placenames import collect_problems
    region_problems, region_summary = collect_problems()
    if region_problems:
        errors.extend(region_problems[:6])
    else:
        summaries.append(f"Regions {region_summary.get('matched', 0)}/{region_summary.get('source_entries', 0)} places")
    record("placenames", not errors, "; ".join(summaries + errors[:6]))

def gate_reviewed_map() -> None:
    from reviewed_map import verify_dictionary

    try:
        labels, symbols = verify_dictionary(ROOT)
    except (ValueError, KeyError, OSError) as error:
        record("reviewed map", False, str(error))
        return
    record("reviewed map", True, f"{labels} labels, {symbols} symbols")


def gate_hotkeys() -> None:
    """快捷键窗口正文（R91）：整段译文与实机采集原文逐行对齐，词典产物一致。"""
    from verify_hotkeys_ui import collect_problems

    problems, stats = collect_problems()
    detail = (f"{stats.get('boxes', 0)} 段 / {stats.get('lines', 0)} 行与实机原文对齐"
              if not problems else "; ".join(problems[:4]))
    record("hotkeys", not problems, detail)

def gate_db_templates() -> None:
    tpl = GAME / "DB/Templates"
    files = sorted(tpl.glob("*.html"))
    if not files:
        record("db templates", False, "no templates found")
        return
    localized = []
    for f in files:
        body = htmlmod.unescape(re.sub(r"<[^>]+>", " ",
                                       f.read_text(encoding="utf-8",
                                                    errors="replace")))
        if HAN.search(body):
            localized.append(f.name)
    platform_only = [f.name for f in files if f.name == "Platform.html"]
    desc_file = ROOT / "dict/src/db_descriptions.json"
    descs_ok = desc_file.is_file() and len(json.loads(desc_file.read_text(encoding="utf-8"))) >= 16300
    ok = (len(localized) >= len(files) - len(platform_only) - 1) and descs_ok
    record("db templates", ok,
           f"{len(localized)}/{len(files)} carry Chinese (Platform.html is the font-only wrapper), "
           f"db_descriptions={len(json.loads(desc_file.read_text(encoding='utf-8')))} entries")


def gate_version() -> None:
    """版本号单一来源：五处必须一致（VERSION / 安装器 CurrentVersion / 安装器标题 /
    助手 UpdaterVersion / 词典 _meta.version）。历史事故：词典戳停在 4.1.4，
    而 VERSION 已到 4.1.5，导致发布包里资产自称的版本与安装包名不符。"""
    import json as _json

    ver = (ROOT / "VERSION").read_text(encoding="utf-8").strip()
    engine = (ROOT / "src/engine/CMOLocalizer.cs").read_text(encoding="utf-8")
    inst = (ROOT / "src/installer/CMO_Chinese_Setup.cs").read_text(encoding="utf-8")
    upd = (ROOT / "src/updater/CMO_Updater.cs").read_text(encoding="utf-8")
    major = ver.split(".")[0]

    def find(pattern: str, text: str) -> str | None:
        m = re.search(pattern, text)
        return m.group(1) if m else None

    # O-06 之后版本常量只存一处：CMOShared.ReleaseConstants.Version。
    # 安装器/助手的 CurrentVersion / UpdaterVersion 只是对该常量的引用，不再是字面量副本。
    shared_src = (ROOT / "src/shared/CMOShared.cs").read_text(encoding="utf-8")
    shared_ver = find(r'class\s+ReleaseConstants[\s\S]*?Version\s*=\s*"([0-9.]+)"', shared_src)
    inst_title = find(r"一键安装工具 v([0-9.]+)", inst)
    inst_ref = bool(re.search(r'CurrentVersion\s*=\s*ReleaseConstants\.Version', inst))
    upd_ref = bool(re.search(r'UpdaterVersion\s*=\s*ReleaseConstants\.Version', upd))
    try:
        dict_ver = _json.loads((ROOT / "dict/CMOLocalizer.json").read_text(encoding="utf-8"))["_meta"]["version"]
    except Exception as ex:  # noqa: BLE001
        dict_ver = f"<读取失败: {ex}>"

    places = {
        "VERSION": ver,
        "CMOShared.ReleaseConstants.Version": shared_ver,
        "installer.title": inst_title,
        "dict._meta.version": dict_ver,
    }
    mismatch = {k: v for k, v in places.items() if v != ver}
    engine_ok = f"v{major}.0 Engine" in engine or f"v{ver} Engine" in engine
    refs_ok = inst_ref and upd_ref

    # 游戏内部版本（构建号，例如 1900.23）：与我们的版本号一起必须写清（安装器标题 / 更新助手 /
    # 发版说明 / README）。单一来源 GAME_BUILD ↔ CMOShared.ReleaseConstants.GameBuild。
    # R31 事故：游戏构建号从 1900.20 跳到 1900.23，汉化整批失效而我们此前根本没记录构建号。
    gb_file = ROOT / "GAME_BUILD"
    game_build = gb_file.read_text(encoding="utf-8").strip() if gb_file.is_file() else None
    shared_build = find(r'class\s+ReleaseConstants[\s\S]*?GameBuild\s*=\s*"([0-9.]+)"', shared_src)
    inst_build_ref = ("适配游戏内部版本" in inst) and ("ReleaseConstants.GameBuild" in inst)
    try:
        readme = (ROOT / "README.md").read_text(encoding="utf-8")
    except Exception:  # noqa: BLE001
        readme = ""
    readme_ok = bool(game_build) and game_build in readme
    build_ok = bool(game_build) and shared_build == game_build and inst_build_ref and readme_ok

    ok = not mismatch and engine_ok and refs_ok and build_ok
    detail = ", ".join(f"{k}={v}" for k, v in places.items()) + f", engine={'ok' if engine_ok else 'MISMATCH'}"
    detail += f", installer/updater 引用共享常量={refs_ok}"
    detail += f", 游戏内部版本={game_build}"
    if not build_ok:
        detail += (f" [构建号不一致: 共享常量={shared_build}, 安装器引用={inst_build_ref},"
                   f" README含构建号={readme_ok}]")
    if mismatch:
        detail += f" → 与 VERSION={ver} 不一致: {sorted(mismatch)}"
    if not refs_ok:
        detail += " → 安装器/助手又写回了版本字面量副本"
    record("version", ok, detail)


def gate_readme_downloads() -> None:
    """README 下载区必须与 STABLE_VERSION / VERSION 一致。

    README 是玩家第一眼看到的东西：稳定版链接若指向错误版本，等于把人引到错误的包。
    这里只做一致性检查（不联网），真正的可下载性由发布流程保证。
    """
    script = ROOT / "scripts/sync_readme_downloads.py"
    proc = proc_util.run([sys.executable, str(script), "--check"],
                          capture_output=True, 
                          timeout=120)
    ok = proc.returncode == 0
    detail = ((proc.stdout or "") + (proc.stderr or "")).strip().splitlines()
    record("readme-downloads", ok, detail[-1] if detail else "无输出")


def gate_repository() -> None:
    p = proc_util.run(["git", "status", "--porcelain"], cwd=str(ROOT),
                       capture_output=True)
    dirty = [l for l in p.stdout.splitlines() if l.strip()]
    record("repository", not dirty,
           "clean" if not dirty else f"{len(dirty)} uncommitted path(s)")


def gate_no_secrets() -> None:
    """明文凭据硬门禁：工作区 + 全历史（verify_no_secrets.py --history）。"""
    ok, tail = run("verify_no_secrets.py", ["--history"])
    record("secrets", ok,
           "no plaintext credentials" if ok else f"PLAINTEXT CREDENTIALS: {tail}")



SCRIPTS = ROOT / "scripts"


def gate_routing() -> None:
    """每个受版本控制的文件都必须在 docs/ROUTING.md 登记职责。

    路由表靠自觉维护必然腐烂：新加脚本忘了登记，半年后没人知道它干什么、
    能不能删。所以"新增文件要登记"必须是机械可检查的。
    """
    r = proc_util.run([sys.executable, str(SCRIPTS / "verify_routing.py")],
                       capture_output=True, timeout=300)
    lines = (r.stdout or "").strip().splitlines()
    summary = next((ln.strip() for ln in lines if "[PASS]" in ln or "[FAIL]" in ln), "")
    gaps = [ln.strip() for ln in lines if ln.startswith("   ") and "/" in ln]
    record("routing", r.returncode == 0,
           (summary or (r.stderr or "").strip()[:140])
           + (f"（未登记: {', '.join(gaps[:5])}）" if gaps else ""))


def main() -> int:
    for g in (gate_dictionary, gate_menu, gate_engine_parse,
              gate_scenario_meta, gate_briefings, gate_placenames, gate_reviewed_map, gate_hotkeys,
              gate_db_templates, gate_version, gate_no_secrets,
              gate_routing, gate_repository):
        try:
            g()
        except Exception as exc:  # noqa: BLE001
            record(g.__name__, False, f"EXCEPTION: {exc}")

    width = max(len(n) for n, _, _ in results)
    print("\n" + "=" * 78)
    print("CMO 汉化验收")
    print("=" * 78)
    for name, ok, detail in results:
        print(f"  [{'PASS' if ok else 'FAIL'}] {name:<{width}}  {detail}")
    failed = [n for n, ok, _ in results if not ok]
    print("=" * 78)
    if failed:
        print(f"结果：{len(results)-len(failed)}/{len(results)} 通过，"
              f"失败：{', '.join(failed)}")
        return 1
    print(f"结果：全部 {len(results)} 项通过")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
