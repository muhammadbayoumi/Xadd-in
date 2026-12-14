"""check_state.py against the committed state.json, the ways the state must fail, and the page's two rules."""
import copy
import importlib.util
import json
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
STATE = HERE / "state.json"
PAGE = HERE / "index.html"

spec = importlib.util.spec_from_file_location("check_state", HERE / "check_state.py")
check_state = importlib.util.module_from_spec(spec)
spec.loader.exec_module(check_state)

with open(STATE, encoding="utf-8") as file:
    REAL = json.load(file)


def broken():
    """A copy of the real state, for one test to break."""
    return copy.deepcopy(REAL)


def run(path):
    """check_state.py on a file, as a session runs it: (exit code, stdout, stderr)."""
    done = subprocess.run([sys.executable, str(HERE / "check_state.py"), str(path)], capture_output=True, text=True)
    return done.returncode, done.stdout, done.stderr


def page():
    with open(PAGE, encoding="utf-8") as file:
        return file.read()


def test_real_state_is_clean():
    assert check_state.check(broken()) == []


def test_state_json_has_no_bom_and_ends_with_newline():
    raw = STATE.read_bytes()
    assert not raw.startswith(b"\xef\xbb\xbf")
    assert raw.endswith(b"\n") and not raw.endswith((b"\n\n", b"\r\n\r\n"))


def test_missing_top_key():
    state = broken()
    del state["questions"]
    errors = check_state.check(state)
    assert len(errors) == 1 and "questions" in errors[0]


def test_unknown_state():
    state = broken()
    step = state["tracks"][0]["steps"][0]
    step["state"] = "paused"
    errors = check_state.check(state)
    assert len(errors) == 1 and step["id"] in errors[0] and "paused" in errors[0]


def test_duplicate_step_id():
    state = broken()
    state["tracks"][1]["steps"][0]["id"] = "R0"
    errors = check_state.check(state)
    assert len(errors) == 1 and "R0" in errors[0]


def test_url_outside_github():
    state = broken()
    step = state["tracks"][0]["steps"][0]
    step["url"] = "https://example.com/x"
    errors = check_state.check(state)
    assert len(errors) == 1 and step["id"] in errors[0]


def test_url_without_ref():
    state = broken()
    step = next(step for step in state["tracks"][0]["steps"] if "url" in step)
    del step["ref"]
    errors = check_state.check(state)
    assert len(errors) == 1 and step["id"] in errors[0]


def test_link_to_unknown_step():
    state = broken()
    state["links"][0]["waits"].append("ZZ")
    errors = check_state.check(state)
    assert len(errors) == 1 and "ZZ" in errors[0]


def test_now_unknown_track():
    state = broken()
    state["now"][0]["track"] = "nope"
    errors = check_state.check(state)
    assert len(errors) == 1 and "nope" in errors[0]


def test_main_exit_codes(tmp_path):
    assert run(STATE) == (0, "", "")
    state = broken()
    del state["now"], state["questions"]
    bad = tmp_path / "bad.json"
    bad.write_text(json.dumps(state, ensure_ascii=False), encoding="utf-8")
    code, out, err = run(bad)
    assert code == 1 and err == ""
    assert out.splitlines() == check_state.check(state)


def test_page_uses_no_html_injection():
    text = page()
    assert not any(word in text for word in ("innerHTML", "outerHTML", "insertAdjacentHTML", "document.write"))
    assert 'fetch("state.json"' in text


def test_page_head():
    text = page()
    assert '<html lang="ar" dir="rtl">' in text
    assert "<title>مسار RebarX وStationX ونافذة mbi</title>" in text
    assert 'name="claude:search"' in text
