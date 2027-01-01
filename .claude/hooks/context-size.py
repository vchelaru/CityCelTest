"""Tells a Claude Code session that its conversation has grown past LIMIT tokens, see "hands over to a fresh session" in CLAUDE.md.
A UserPromptSubmit hook (.claude/settings.json): the hook's input comes as JSON on stdin, and what this prints goes to the model with the user's message.
The size is what the newest answer in the transcript was charged for reading. Whatever goes wrong, it prints nothing and the message goes through."""
import json, os, re, sys, tempfile

LIMIT = 100_000   # tokens of context from which the session is told to hand over
AGAIN = 25_000    # and told again each time it has grown by this much
TAIL = 200_000    # bytes read from the end of the transcript

def size(path):
    """Tokens that the newest answer of the main conversation read, or None."""
    with open(path, "rb") as f:
        f.seek(0, os.SEEK_END)
        start = max(0, f.tell() - TAIL)
        f.seek(start)
        lines = f.read().split(b"\n")
    for line in reversed(lines[1:] if start else lines):
        try: entry = json.loads(line)
        except ValueError: continue
        if not isinstance(entry, dict) or entry.get("type") != "assistant" or entry.get("isSidechain"): continue
        usage = (entry.get("message") or {}).get("usage") or {}
        total = sum(int(usage.get(k) or 0) for k in ("input_tokens", "cache_read_input_tokens", "cache_creation_input_tokens"))
        if total > 0: return total
    return None

def main():
    given = json.loads(sys.stdin.read())
    if given.get("agent_id"): return   # a subagent: its coordinator decides
    tokens = size(given["transcript_path"])
    if tokens is None: return
    told = os.path.join(tempfile.gettempdir(), "claude-context-size-" + re.sub(r"[^A-Za-z0-9_-]", "_", str(given["session_id"]))[:80] + ".txt")
    if tokens < LIMIT:
        if os.path.exists(told): os.remove(told)   # shrunk again (compacted): the next time over the limit is a first time
        return
    try: last = int(open(told).read())
    except (OSError, ValueError): last = None
    if last is not None and last <= tokens < last + AGAIN: return
    with open(told, "w") as f: f.write(str(tokens))
    text = (f"This conversation is at about {tokens:,} tokens of context, over the {LIMIT:,} at which CLAUDE.md asks a session to hand over: "
            "write the open work into issues or tasks, write a handover note of under 1 KB, and tell the user to start a fresh session with it.")
    print(json.dumps({"hookSpecificOutput": {"hookEventName": "UserPromptSubmit", "additionalContext": text}}))

try: main()
except Exception: pass
sys.exit(0)
