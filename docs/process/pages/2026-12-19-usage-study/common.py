import json, os, re
from datetime import datetime, timedelta, timezone

# the lab repository (mbi-lab) is named by the environment, never in this public file
LAB = os.environ.get("MBI_LAB_REPO", "")
HERE = os.path.dirname(os.path.abspath(__file__))
W = {"input": 1.0, "cw1h": 2.0, "cw5m": 1.25, "read": 0.1, "output": 5.0}
DAY0 = datetime(2026, 12, 9, 21, tzinfo=timezone.utc)   # owner's day starts 21:00Z (as #131/#132)

# change points
CHANGES = [
    ("2026-12-14T21:04:03Z", "review pack + merged PR ends a piece (#149, #152)"),
    ("2026-12-15T17:52:45Z", "one check run, hand over before compaction, fix-round delta, touched ranges (#162-#172)"),
    ("2026-12-17T10:27:25Z", "verdicts to a file, session keeps a summary (#180)"),
    ("2026-12-18T06:14:38Z", "300k limit (#189), no-overlap (#184), docs-only skip (X#741), main never cancelled (X#750)"),
]
PERIODS = [  # name, start, end
    ("P0 baseline", "2026-12-13T21:00:00Z", "2026-12-14T21:04:03Z"),
    ("P1 pack+one-piece", "2026-12-14T21:04:03Z", "2026-12-15T17:52:45Z"),
    ("P2 all #131/#132 fixes", "2026-12-15T17:52:45Z", "2026-12-17T10:27:25Z"),
    ("P3 verdict files (#180)", "2026-12-17T10:27:25Z", "2026-12-18T06:14:38Z"),
    ("P4 300k + no-overlap + CI", "2026-12-18T06:14:38Z", "2026-12-19T12:00:00Z"),
]


def ts(s):
    return datetime.fromisoformat(s.replace("Z", "+00:00")) if s else None


def ite(r):
    # r = [ts, model, input, cw1h, cw5m, read, output]
    return r[2] * 1 + r[3] * 2 + r[4] * 1.25 + r[5] * 0.1 + r[6] * 5


def ctx(r):
    return r[2] + r[3] + r[4] + r[5]


def day_of(t):
    return (t - DAY0).days


def day_label(i):
    d = DAY0 + timedelta(days=i)
    return (d + timedelta(hours=3)).strftime("%m-%d")   # the calendar day the 21:00Z day mostly covers


def period_of(t):
    for n, a, b in PERIODS:
        if ts(a) <= t < ts(b):
            return n
    return None


REVIEW_RX = re.compile(r"review|gate|verdict|judge|critic|adversar|requirements|architecture|code quality|tests? dim", re.I)

TRACKS = [
    ("coordinator", r"coordinator session|you are the coordinator"),
    ("rebarx", r"rebarx|rebar|#310|#638|#610|#788"),
    ("stationx", r"stationx|\bb4\b|#127|#228"),
    ("window", r"mbi-window|w-s\d|#306|two-way|tableeditor"),
    ("canvas", r"canvas|#149"),
    ("shell", r"shell lane|#303|\bp3[a-d]\b|p2b"),
    ("oxygen", r"oxygen"),
    ("ratex", r"ratex|#679|diesel|#836"),
    ("skills", r"mbi-skills|skill"),
    ("repository", r"aashto|#705|repository"),
]


def track_of(txt):
    t = (txt or "")
    if "<scheduled-task" in t[:40]:
        return "daily-review"
    i = t.find("Task:")
    t = (t[i:i + 1500] if i >= 0 else t[:1500]).lower()
    best, bn = "other", 0
    for n, rx in TRACKS:
        k = len(re.findall(rx, t))
        if k > bn:
            best, bn = n, k
    return best


def load():
    return json.load(open(os.path.join(HERE, "extract.json"), encoding="utf-8"))
