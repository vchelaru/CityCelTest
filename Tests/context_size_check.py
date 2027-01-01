"""Holds .claude/hooks/context-size.py to its rules with made-up transcripts and hook inputs, no Claude: python3 Tests/context_size_check.py
Below the limit it says nothing, from the limit it says the size once, then only each 25,000 tokens further, and nothing that is broken stops a message. A second."""
import json, os, subprocess, sys, tempfile
sys.dont_write_bytecode = True

HOOK = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), ".claude", "hooks", "context-size.py")
folder = tempfile.mkdtemp()
environment = dict(os.environ, TMPDIR=folder, TEMP=folder, TMP=folder)   # where the hook keeps what it said last

def answer(tokens, **more):
    """One answer in a transcript that read this many tokens, split the way Claude Code writes it."""
    return json.dumps(dict({"type": "assistant", "message": {"usage": {"input_tokens": 2, "cache_creation_input_tokens": 998, "cache_read_input_tokens": tokens - 1000, "output_tokens": 90_000}}}, **more))

def said(lines, session="s1", raw=None, **more):
    """What the hook prints for a transcript of these lines: the text for the model, "" for nothing."""
    path = os.path.join(folder, "transcript.jsonl")
    open(path, "w").write("\n".join(lines) + "\n")
    given = raw if raw is not None else json.dumps(dict({"session_id": session, "transcript_path": path, "hook_event_name": "UserPromptSubmit", "prompt": "go on"}, **more))
    ran = subprocess.run([sys.executable, HOOK], input=given, capture_output=True, text=True, env=environment)
    if ran.returncode or ran.stderr: return f"code {ran.returncode} {ran.stderr}"
    if not ran.stdout.strip(): return ""
    out = json.loads(ran.stdout)["hookSpecificOutput"]
    return out["additionalContext"] if out["hookEventName"] == "UserPromptSubmit" else "wrong event"

wrong = 0
def check(what, got, expected):
    """expected: "" for silence, else a number that the text has to name."""
    global wrong
    ok = got == "" if expected == "" else expected in got and "handover note" in got and "fresh session" in got
    wrong += not ok
    print(("ok    " if ok else "WRONG ") + what + ("" if ok else f": said {got!r}, not {expected!r}"))

user = json.dumps({"type": "user", "message": {"content": "x"}})
check("below the limit: nothing", said([user, answer(99_999)]), "")
check("at the limit: says the size", said([user, answer(100_000)]), "100,000")
check("the same size again: nothing", said([user, answer(100_000)]), "")
check("24,999 further: nothing", said([user, answer(124_999)]), "")
check("25,000 further: says it again", said([user, answer(125_000)]), "125,000")
check("a little more: nothing", said([user, answer(140_000)]), "")
check("another session is told for itself", said([user, answer(140_000)], session="s2"), "140,000")
check("shrunk below the limit: nothing", said([user, answer(30_000)]), "")
check("and over it again: says it", said([user, answer(101_000)]), "101,000")
check("the newest answer counts, not the largest", said([answer(300_000), user, answer(50_000)], session="s3"), "")
check("an answer of a subagent in the transcript doesn't count", said([answer(50_000), answer(300_000, isSidechain=True)], session="s4"), "")
check("an answer without a size is passed over", said([answer(150_000), json.dumps({"type": "assistant", "message": {"usage": {"input_tokens": 0}}})], session="s5"), "150,000")
check("a subagent is not told", said([user, answer(200_000)], session="s6", agent_id="a1"), "")
check("a long transcript: only its end is read", said([answer(300_000)] + [json.dumps({"type": "user", "message": {"content": "x" * 1000}})] * 400 + [answer(110_000)], session="s7"), "110,000")
check("broken lines around a good one", said(['{"type": "assist', answer(160_000), "not json", "[1, 2]", '"text"'], session="s8"), "160,000")
check("a transcript of nothing but broken lines: nothing", said(["{{{", "", "\x00\x01"], session="s9"), "")
check("no transcript named: nothing", said([], raw=json.dumps({"session_id": "s10"})), "")
check("a transcript that isn't there: nothing", said([], raw=json.dumps({"session_id": "s11", "transcript_path": os.path.join(folder, "none.jsonl")})), "")
check("an input that isn't JSON: nothing", said([], raw="what"), "")
sys.exit(1 if wrong else 0)
