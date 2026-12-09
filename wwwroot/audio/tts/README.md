# Pre-generated pronunciation

One MP3 per unique Japanese string, named by an FNV-1a hash of the original text.
`scripts/generate_tts_audio.py` writes them; `wwwroot/js/site.js` derives the same
key in the browser, so no manifest lookup is needed.

- Voice: `ja-JP-NanamiNeural` at normal rate.
- Slow playback uses `audio.playbackRate`, so the pitch stays natural.
- Strip rhythm: pre-generated MP3, then the visitor's Japanese system voice, then a notice.

Regenerate after changing lesson or vocabulary text:

    python scripts/generate_tts_audio.py

Existing files are skipped, so only new strings are synthesised. Pass `--rebuild`
to overwrite everything.
