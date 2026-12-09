"""Pre-generate Japanese pronunciation MP3s into wwwroot/audio/tts.

Every unique Japanese string used by the site gets one file named after its
FNV-1a 32-bit hash, so the browser can request /audio/tts/<hash>.mp3 without a
manifest. The same hash is implemented in wwwroot/js/site.js and can be reused
server side; all three must stay in sync.

Usage:
    python scripts/generate_tts_audio.py            # fill in missing files
    python scripts/generate_tts_audio.py --limit 5  # smoke test
    python scripts/generate_tts_audio.py --rebuild  # ignore existing files
"""

import argparse
import asyncio
import os
import re
import subprocess
import sys
import tempfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_DIR = os.path.join(ROOT, "wwwroot", "audio", "tts")
SQLCMD = "sqlcmd"
SERVER = r"(localdb)\mssqllocaldb"
DATABASE = "NihongoAcademyDev"

VOICE = "ja-JP-NanamiNeural"
RATE = "+0%"

# Line breaks inside a dialogue come back from sqlcmd as this marker.
NEWLINE_MARKER = "<<N>>"

# "A:" / "先生：" at the start of a line is a speaker label, not speech.
SPEAKER_LABEL = re.compile(r"^\s*[^\s:：]{1,10}\s*[：:]\s*")


def fnv1a(text: str) -> str:
    value = 0x811C9DC5
    for byte in text.encode("utf-8"):
        value ^= byte
        value = (value * 0x01000193) & 0xFFFFFFFF
    return "%08x" % value


def query(sql: str) -> str:
    with tempfile.TemporaryDirectory() as tmp:
        out = os.path.join(tmp, "rows.txt")
        with open(os.path.join(tmp, "query.sql"), "w", encoding="utf-8-sig") as fh:
            fh.write("SET NOCOUNT ON;\n" + sql + "\n")
        result = subprocess.run(
            [SQLCMD, "-S", SERVER, "-d", DATABASE, "-i", "query.sql", "-h", "-1", "-W", "-u", "-o", "rows.txt"],
            cwd=tmp, stdin=subprocess.DEVNULL, capture_output=True, text=True,
        )
        if result.returncode != 0 or not os.path.exists(out):
            raise SystemExit("sqlcmd failed: " + (result.stderr or result.stdout))
        with open(out, "r", encoding="utf-16") as fh:
            return fh.read()


def clean(text: str) -> str:
    text = text.replace(NEWLINE_MARKER, "\n")
    lines = []
    for line in text.split("\n"):
        line = SPEAKER_LABEL.sub("", line).strip()
        if line:
            lines.append(line)
    return "\n".join(lines)


def collect() -> dict:
    """Return hash -> (spoken text, [sources])."""
    texts = {}

    def add(raw: str, source: str) -> None:
        # Hash the text exactly as the browser sees it: LF line breaks, trimmed.
        raw = (raw or "").replace(NEWLINE_MARKER, "\n").replace("\r\n", "\n").replace("\r", "\n").strip()
        if not raw:
            return
        spoken = clean(raw)
        if not spoken:
            return
        key = fnv1a(raw)
        texts.setdefault(key, {"raw": raw, "spoken": spoken, "sources": []})["sources"].append(source)

    rows = query(
        "SELECT CAST(a.Id AS varchar) + '|' + CAST(a.LessonId AS varchar) + '|' + "
        "REPLACE(REPLACE(a.JapaneseText, CHAR(13), ''), CHAR(10), '" + NEWLINE_MARKER + "') "
        "FROM LessonActivities a JOIN Lessons l ON l.Id = a.LessonId "
        "WHERE a.JapaneseText IS NOT NULL AND l.IsPublished = 1;"
    )
    for line in rows.splitlines():
        if line.count("|") < 2:
            continue
        _, lesson_id, text = line.split("|", 2)
        add(text, "activity " + lesson_id)

    rows = query(
        "SELECT CAST(Id AS varchar) + '|' + Japanese + '|' + ISNULL(ExampleJapanese, '') FROM Vocabulary;"
    )
    for line in rows.splitlines():
        parts = line.split("|")
        if len(parts) < 3:
            continue
        add(parts[1], "vocab " + parts[0])
        add(parts[2], "example " + parts[0])

    # Remaining text the site can speak: lesson titles, kana readings, grammar
    # examples, reading passages, listening scripts, and speaking / writing models.
    # Multi-line values must fold their line breaks, or sqlcmd splits one row into many.
    fold = "REPLACE(REPLACE({0}, CHAR(13), ''), CHAR(10), '" + NEWLINE_MARKER + "')"
    simple = [
        ("SELECT JapaneseTitle FROM Lessons WHERE JapaneseTitle IS NOT NULL AND IsPublished = 1;", "lesson title"),
        ("SELECT " + fold.format("ReadingSupportText") + " FROM LessonActivities WHERE ReadingSupportText IS NOT NULL;", "kana reading"),
        ("SELECT " + fold.format("ExampleJapanese") + " FROM GrammarPoints;", "grammar example"),
        ("SELECT " + fold.format("JapaneseText") + " FROM ReadingPassages;", "reading passage"),
        ("SELECT " + fold.format("ScriptJapanese") + " FROM ListeningTasks;", "listening script"),
        ("SELECT " + fold.format("PromptJapanese") + " FROM SpeakingTasks;", "speaking prompt"),
        ("SELECT " + fold.format("ModelResponse") + " FROM SpeakingTasks;", "speaking model"),
        ("SELECT " + fold.format("ModelAnswer") + " FROM WritingTasks;", "writing model"),
    ]
    for sql, source in simple:
        for line in query(sql).splitlines():
            add(line, source)

    return texts


async def synth(text: str, path: str) -> None:
    import edge_tts

    tmp = path + ".part"
    for attempt in range(4):
        try:
            communicate = edge_tts.Communicate(text, VOICE, rate=RATE)
            await communicate.save(tmp)
            if os.path.getsize(tmp) > 512:
                os.replace(tmp, path)
                return
            raise OSError("audio too small")
        except Exception:
            if os.path.exists(tmp):
                os.remove(tmp)
            if attempt == 3:
                raise
            await asyncio.sleep(1.5 * (attempt + 1))


async def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--limit", type=int, default=0)
    parser.add_argument("--rebuild", action="store_true")
    parser.add_argument("--prune", action="store_true", help="delete MP3s whose text no longer exists")
    parser.add_argument("--concurrency", type=int, default=4)
    args = parser.parse_args()

    os.makedirs(OUT_DIR, exist_ok=True)
    texts = collect()

    seen = {}
    for key, item in texts.items():
        if key in seen:
            raise SystemExit("hash collision: %r vs %r" % (seen[key], item["raw"]))
        seen[key] = item["raw"]

    todo = [(key, item) for key, item in texts.items()
            if args.rebuild or not os.path.exists(os.path.join(OUT_DIR, key + ".mp3"))]
    if args.limit:
        todo = todo[: args.limit]

    print("unique texts: %d, to generate: %d" % (len(texts), len(todo)))

    if args.prune:
        keep = {key + ".mp3" for key in texts}
        pruned = 0
        for name in os.listdir(OUT_DIR):
            if name.endswith(".mp3") and name not in keep:
                os.remove(os.path.join(OUT_DIR, name))
                pruned += 1
        print("pruned %d orphan files" % pruned)

    if not todo:
        return

    semaphore = asyncio.Semaphore(args.concurrency)
    done = 0
    failed = []

    async def worker(key: str, item: dict) -> None:
        nonlocal done
        async with semaphore:
            path = os.path.join(OUT_DIR, key + ".mp3")
            try:
                await synth(item["spoken"], path)
            except Exception as exc:
                failed.append((key, item["raw"], str(exc)))
            done += 1
            if done % 25 == 0 or done == len(todo):
                print("  %d/%d" % (done, len(todo)), flush=True)

    await asyncio.gather(*(worker(key, item) for key, item in todo))

    if failed:
        print("failed: %d" % len(failed))
        for key, raw, message in failed[:10]:
            print("  %s %r -> %s" % (key, raw[:40], message))
        sys.exit(1)

    total = sum(os.path.getsize(os.path.join(OUT_DIR, key + ".mp3")) for key, _ in todo
                if os.path.exists(os.path.join(OUT_DIR, key + ".mp3")))
    print("done. %d files, %.1f MB this run" % (len(todo), total / 1048576))


if __name__ == "__main__":
    asyncio.run(main())
