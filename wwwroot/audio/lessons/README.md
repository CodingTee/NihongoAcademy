# Lesson audio

Recordings are optional. When no MP3 is present the lesson plays the pre-generated
voice audio from `wwwroot/audio/tts`, so playback never depends on the visitor having
a Japanese system voice installed. Add recordings using the paths shown on
**Admin Panel → Audio Coverage** only if you later want a human voice.

Convention:

`{lessonId}/activity-{activityId}-slow.mp3`

`{lessonId}/activity-{activityId}-natural.mp3`

Both files should contain the same Japanese text. The slow recording is intended for learners; the natural recording should preserve normal Japanese rhythm. If a file is absent, the pre-generated audio for that text is used.
