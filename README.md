# Lyrics Translator (Windows)

A small standalone Windows translator for song lyrics. Paste lyrics, choose the source language (or Auto-detect) and target language (English by default), and every line is shown beside its translation.

## Run

Download `LyricsTranslator.exe` from the [latest release](../../releases/latest).

Double-click `LyricsTranslator.exe` (or `PLAY.cmd` in the distributed folder).

## Text size

Use the **A-** / **A+** buttons or the size dropdown in the toolbar (9-28 pt, default 12) to make the lyrics and translations bigger or smaller. Your choice is remembered in `font-size.txt` next to the app.

## Languages

English, German, Spanish, French, Italian, Portuguese, Russian, Japanese, Korean, Chinese, Norwegian, Swedish, Dutch, Polish and Latin. Source can be Auto-detect or a manual choice; target defaults to English.

## How it works

- Sends one lyric line per request to the free MyMemory endpoint, `https://api.mymemory.translated.net/get`, with `langpair=<source>|<target>`.
- No API key, account, build tool, or server is required at runtime.
- Requests are sequential with a 450 ms delay. Successful translations are cached in `%LOCALAPPDATA%\LyricsTranslator\cache.json`.
- If the service is unreachable or refuses a request, it shows an error and stops; it does not send the remaining lines.
- Only the lyric line is sent as `q`; no file names or other text are included.

Requires Windows 10/11 with .NET Framework 4.8 (installed by default on supported Windows versions).

## Build

From Windows:

```bat
cd desktop
build.cmd
```

`build.cmd` uses the .NET Framework C# compiler and produces `desktop\LyricsTranslator.exe`. The source is `desktop\LyricsTranslator.cs`.

## Files

- `desktop/LyricsTranslator.cs` — WinForms app and translation client.
- `desktop/build.cmd` — compiler invocation.
- `.gitignore` — build/cache artifacts.
