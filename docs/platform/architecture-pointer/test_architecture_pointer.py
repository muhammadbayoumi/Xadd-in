"""Every agent here is sent to the owner's platform architecture before it plans or builds.

ChatGPT's Codex and Antigravity read AGENTS.md by themselves. Claude Code reads CLAUDE.md, so that
file imports it. ci.yml runs this folder whenever either file changes, because both count as docs:
a PR that only drops the pointer would otherwise skip the code suite and run nothing.
"""
import pathlib
import re

ROOT = pathlib.Path(__file__).resolve().parents[3]
ADDRESS = "https://github.com/muhammadbayoumi/Xadd-in/blob/main/docs/platform/architecture.md"


def rules(name):
    """The file as an agent takes it: no HTML comment and no fenced block."""
    text = (ROOT / name).read_text(encoding="utf-8-sig")
    return re.sub(r"<!--.*?-->|^```.*?^```", "", text, flags=re.S | re.M)


def test_agents_md_gives_the_address():
    assert re.search(re.escape(ADDRESS) + r"(?![\w/-]|\.\w)", rules("AGENTS.md")), (
        "AGENTS.md no longer sends an agent to the platform architecture: " + ADDRESS)


def test_claude_md_imports_agents_md():
    assert re.search(r"^@AGENTS\.md$", rules("CLAUDE.md"), re.M), (
        "CLAUDE.md has no line `@AGENTS.md`, so Claude Code never reads the pointer in it")


def test_ci_runs_this_folder_when_either_file_changes():
    ci = (ROOT / ".github/workflows/ci.yml").read_text(encoding="utf-8")
    folder = pathlib.Path(__file__).parent.relative_to(ROOT).as_posix()
    line = next((l for l in ci.splitlines() if f"$docTests += '{folder}'" in l), "")
    assert "'AGENTS.md'" in line and "'CLAUDE.md'" in line and not line.lstrip().startswith("#"), (
        f"ci.yml no longer adds {folder} when AGENTS.md or CLAUDE.md changes")
