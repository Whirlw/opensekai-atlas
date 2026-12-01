#!/usr/bin/env python3
"""Checks 申请 Ranked and 段位特殊奖牌 issues and carries out approved Ranked requests.

Run by .github/workflows/issue-requests.yml; see CONTRIBUTING.md for the flow. Standard library only.

    issue_bot.py check               reply to the issue in $ISSUE_NUMBER with what was found
    issue_bot.py rank-add            add the approved level to the community Ranked list (no network
                                     writes; the workflow commits and opens the pull request)
    issue_bot.py dan-approved        reply with the row a maintainer pastes into DanSpecialPlates.cs

The link rules mirror SonolusServerAddress.TryParse and the auto-Ranked rules mirror
ChartRankCache.IsRankedLevel; keep them in step.
"""

import json
import os
import re
import sys
import urllib.error
import urllib.parse
import urllib.request

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
RANK_LIST = os.path.join(ROOT, "Assets", "Game", "Resources", "Ranked", "community-ranked.json")
API = os.environ.get("GITHUB_API_URL", "https://api.github.com")
REPO = os.environ.get("GITHUB_REPOSITORY", "")
TOKEN = os.environ.get("GITHUB_TOKEN", "")
USER_AGENT = "opensekai-atlas-issue-bot"
DAN_PREFIX = "OpenSekai-Dan/1"
MARKER = "<!-- issue-bot -->"


# ---------------------------------------------------------------- GitHub

def github(method, path, body=None):
    request = urllib.request.Request(API + path, method=method, data=None if body is None else json.dumps(body).encode())
    request.add_header("Authorization", "Bearer " + TOKEN)
    request.add_header("Accept", "application/vnd.github+json")
    request.add_header("User-Agent", USER_AGENT)
    with urllib.request.urlopen(request, timeout=30) as response:
        text = response.read().decode()
        return json.loads(text) if text else None


def issue():
    return github("GET", f"/repos/{REPO}/issues/{os.environ['ISSUE_NUMBER']}")


def reply(number, text):
    """Keeps one bot comment per issue up to date rather than adding one per edit."""
    body = MARKER + "\n" + text
    comments = github("GET", f"/repos/{REPO}/issues/{number}/comments?per_page=100") or []
    mine = [c for c in comments if c.get("body", "").startswith(MARKER)]
    if mine:
        github("PATCH", f"/repos/{REPO}/issues/comments/{mine[-1]['id']}", {"body": body})
    else:
        github("POST", f"/repos/{REPO}/issues/{number}/comments", {"body": body})


def set_label(number, name, present):
    try:
        if present:
            github("POST", f"/repos/{REPO}/issues/{number}/labels", {"labels": [name]})
        else:
            github("DELETE", f"/repos/{REPO}/issues/{number}/labels/{urllib.parse.quote(name)}")
    except urllib.error.HTTPError as error:
        if error.code != 404:
            raise


def fields(body):
    """The answers of an issue form: each '### Label' heading and the text under it."""
    answers = {}
    label = None
    lines = []
    for line in (body or "").splitlines():
        heading = re.match(r"^###\s+(.+?)\s*$", line)
        if heading:
            if label is not None:
                answers[label] = "\n".join(lines).strip()
            label, lines = heading.group(1), []
        elif label is not None:
            lines.append(line)
    if label is not None:
        answers[label] = "\n".join(lines).strip()
    return {key: ("" if value == "_No response_" else value) for key, value in answers.items()}


def unfence(text):
    match = re.search(r"```[^\n]*\n(.*?)\n?```", text, re.S)
    return match.group(1) if match else text


# ---------------------------------------------------------------- Sonolus

def parse_link(text):
    """(host, prefix, level name) as SonolusServerAddress.TryParse reads a level link; raises ValueError."""
    text = (text or "").strip()
    if not text or len(text) > 2048:
        raise ValueError("链接为空或过长")
    rest = text
    if "://" in text:
        scheme, rest = text.split("://", 1)
        if scheme.lower() not in ("https", "sonolus"):
            raise ValueError("只支持 https:// 或 sonolus:// 链接")
    rest = re.split(r"[?#]", rest, 1)[0]
    host, _, path = rest.partition("/")
    host = host.lower()
    segments = [s for s in path.split("/") if s]
    if host == "open.sonolus.com" and segments:
        host = segments.pop(0).lower()
    if not re.fullmatch(r"[a-z0-9.-]+(:[0-9]{1,5})?", host) or "." not in host:
        raise ValueError("服务器地址无效")
    if len(segments) < 2 or segments[-2] != "levels":
        raise ValueError("这不是一张谱面的链接（应当以 /levels/谱面名 结尾）")
    name = urllib.parse.unquote(segments[-1])
    segments = segments[:-2]
    if segments and segments[-1] == "sonolus":
        segments.pop()
    if any(s in (".", "..") for s in segments) or name in ("", ".", ".."):
        raise ValueError("链接无效")
    return host, "".join("/" + s for s in segments), name


def level_page(host, prefix, name):
    return f"https://{host}{prefix}/levels/{urllib.parse.quote(name, safe='')}"


def read_level(host, prefix, name):
    url = f"https://{host}{prefix}/sonolus/levels/{urllib.parse.quote(name, safe='')}"
    request = urllib.request.Request(url, headers={"User-Agent": USER_AGENT, "Accept": "application/json"})
    with urllib.request.urlopen(request, timeout=30) as response:
        details = json.loads(response.read().decode())
    item = details.get("item") if isinstance(details, dict) else None
    if not isinstance(item, dict) or item.get("name") != name:
        raise ValueError("服务器返回的谱面详情无效")
    return item


def already_ranked(host, prefix, item):
    bare = host.removesuffix(":443")
    if bare == "sonolus.sbuga.com":
        return "sonolus.sbuga.com 上的谱面已经全部是 Ranked"
    if bare == "untitledcharts.com" and prefix == "" and any(
            tag.get("icon") == "trophy" and (tag.get("title") or "").lower() in ("", "staff pick") for tag in item.get("tags") or []):
        return "这张谱面带有 Staff Pick 标签，已经是 Ranked"
    if bare == "coconut.sonolus.com" and prefix == "/next-sekai":
        return "Next SEKAI 官方服务器的谱面审核发布后会自动成为 Ranked，不需要申请"
    return None


def one_line(text):
    """A server-supplied text as one short line, safe for a commit message, a step output and Markdown."""
    return re.sub(r"[\x00-\x1f\x7f]+", " ", str(text or "")).strip()[:80]


def round_half_even(value):
    return int(round(float(value)))  # Python rounds half to even, as C#'s Math.Round does


def load_list():
    with open(RANK_LIST, encoding="utf-8") as file:
        return json.load(file)


def listed(data, host, prefix, name):
    for entry in data.get("levels", []):
        try:
            if parse_link(entry.get("link")) == (host, prefix, name):
                return entry
        except ValueError:
            continue
    return None


# ---------------------------------------------------------------- Ranked

def inspect_rank(answers):
    """(entry or None, message lines) for a 申请 Ranked issue."""
    try:
        host, prefix, name = parse_link(answers.get("谱面链接", ""))
    except ValueError as error:
        return None, [f"❌ 谱面链接无法识别：{error}。请编辑 issue，填入谱面在 Sonolus 服务器上的链接。"]
    try:
        item = read_level(host, prefix, name)
    except (urllib.error.URLError, ValueError, json.JSONDecodeError, TimeoutError) as error:
        return None, [f"❌ 无法从 `{host}{prefix}` 读取这张谱面（{error}）。请确认链接可以公开访问。"]
    rating = item.get("rating")
    data_hash = (item.get("data") or {}).get("hash")
    title = one_line(item.get("title")) or name
    lines = [f"**{title}**（作者：{item.get('author') or '未知'}）", "",
             f"- 服务器：`{host}{prefix}`", f"- 谱面名：`{name}`", f"- 等级：{rating}", f"- 谱面文件哈希：`{data_hash}`", ""]
    reason = already_ranked(host, prefix, item)
    if reason:
        return None, lines + [f"ℹ️ {reason}。"]
    if not isinstance(rating, (int, float)) or round_half_even(rating) <= 0:
        return None, lines + ["❌ 服务器没有给出有效的等级，无法收录。"]
    if not data_hash:
        return None, lines + ["❌ 服务器没有给出谱面文件哈希，无法收录。"]
    known = listed(load_list(), host, prefix, name)
    if known and (known.get("dataHash") or "").lower() == data_hash.lower() and known.get("rating") == round_half_even(rating):
        return None, lines + [f"ℹ️ 这张谱面已经在收录名单里（#{known.get('issue')}）。"]
    entry = {"link": level_page(host, prefix, name), "title": title, "rating": round_half_even(rating), "dataHash": data_hash,
             "issue": int(os.environ["ISSUE_NUMBER"])}
    note = "（会替换名单里的旧版本）" if known else ""
    return entry, lines + [f"✅ 信息完整，等待维护者审核{note}。审核通过后会自动开一个 PR，把它加入收录名单，下一个版本起生效。"]


def check_rank(item):
    entry, lines = inspect_rank(fields(item["body"]))
    reply(item["number"], "\n".join(lines))
    set_label(item["number"], "needs-info", entry is None and not any(line.startswith("ℹ️") for line in lines))


def output(**values):
    with open(os.environ.get("GITHUB_OUTPUT", os.devnull), "a", encoding="utf-8") as out:
        for key, value in values.items():
            out.write(f"{key}={value}\n")


def rank_add():
    item = issue()
    entry, lines = inspect_rank(fields(item["body"]))
    if entry is None:
        already = any(line.startswith("ℹ️") for line in lines)
        reply(item["number"], "\n".join([("审核通过，不需要改动名单：" if already else "审核通过，但现在无法加入名单："), ""] + lines))
        output(changed="false")
        sys.exit(0 if already else 1)
    data = load_list()
    host, prefix, name = parse_link(entry["link"])
    data["levels"] = [e for e in data.get("levels", []) if listed({"levels": [e]}, host, prefix, name) is None] + [entry]
    with open(RANK_LIST, "w", encoding="utf-8", newline="\n") as file:
        json.dump(data, file, ensure_ascii=False, indent=2)
        file.write("\n")
    output(changed="true", title=entry["title"])


# ---------------------------------------------------------------- 段位特殊奖牌

def inspect_dan(answers):
    """(share text or None, code, message lines) for a 段位特殊奖牌 issue."""
    share = unfence(answers.get("段位分享文本", "")).strip()
    code = answers.get("识别码", "").strip().upper()
    first, _, body = share.partition("\n")
    problems = []
    course = None
    if first.strip() != DAN_PREFIX:
        problems.append(f"分享文本应当以 `{DAN_PREFIX}` 开头，请在段位页点「分享」重新复制整段文本")
    else:
        try:
            course = json.loads(body)
        except json.JSONDecodeError as error:
            problems.append(f"分享文本不完整或被改动过（{error.msg}），请重新复制整段文本")
    if course is not None and (not isinstance(course.get("songs"), list) or len(course["songs"]) < 2):
        problems.append("段位至少需要两首曲目")
    if not re.fullmatch(r"[0-9A-F]{6}", code):
        problems.append("识别码应当是 6 位，由数字和 A–F 组成，在曲间休息页或段位结算页可以看到")
    if problems:
        return None, code, ["❌ " + p for p in problems]
    style = course.get("style") or {}
    lines = [f"**{style.get('label', '？')}**", "", f"- 曲目：{len(course['songs'])} 首", f"- 初始生命：{course.get('initialLife')}",
             f"- 识别码：`{code}`", "",
             "✅ 格式正确，等待维护者审核。维护者会核对分享文本与识别码是否对应；获批后奖牌需要专门绘制，下一个版本起生效。"]
    return share, code, lines


def check_dan(item):
    share, _, lines = inspect_dan(fields(item["body"]))
    reply(item["number"], "\n".join(lines))
    set_label(item["number"], "needs-info", share is None)


def dan_approved():
    item = issue()
    share, code, lines = inspect_dan(fields(item["body"]))
    if share is None:
        reply(item["number"], "\n".join(["审核通过，但申请内容还有问题：", ""] + lines))
        sys.exit(1)
    verbatim = share.replace('"', '""')
    row = f'new Entry("NAME", {item["number"]}, "{code}", @"{verbatim}", () => new SpecialPlateArt.NameDanArt()),'
    reply(item["number"], "\n".join([
        "✅ 已获批，等待绘制奖牌。", "",
        "维护者：在 `Assets/Game/Runtime/OpenSekai/App/UI/Medals/SpecialPlateArt.Dan{Name}.cs` 画好奖牌，"
        "再把下面这行加进 `DanSpecialPlates.cs` 的 `_granted`（把 NAME 换成奖牌名）。`DanSpecialPlatesTests` 会核对识别码。", "",
        "```csharp", row, "```"]))


# ---------------------------------------------------------------- entry

def main():
    command = sys.argv[1] if len(sys.argv) > 1 else ""
    if command == "check":
        item = issue()
        labels = {label["name"] for label in item.get("labels", [])}
        if "rank-request" in labels:
            check_rank(item)
        elif "dan-plate" in labels:
            check_dan(item)
    elif command == "rank-add":
        rank_add()
    elif command == "dan-approved":
        dan_approved()
    else:
        sys.exit(__doc__)


if __name__ == "__main__":
    main()
