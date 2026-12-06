# UASwitcher 2.0

Native Windows 10/11 keyboard-layout assistant. The 2.0 rewrite is being built in C#/.NET 8; the legacy AutoHotkey implementation is retained only as a reference for mappings and dictionary material.

## Editions
- **Free:** local deterministic correction, bundled word lists, SQLite Personal Brain, RU Guard, privacy exclusions, immediate undo, Brain JSON import/export, bilingual tray/settings UI, GitHub release checks and Project Manager advertising.
- **PRO:** everything in Free plus Gemini Flash / Flash-Lite BYOK, using the purchaser's own API key. No developer proxy and no embedded developer API key. Cloud processing requires explicit consent and is disabled in private/excluded fields.

## Build
Requires Windows and .NET 8 SDK:
```powershell
dotnet restore src/UASwitcher/UASwitcher.csproj
dotnet publish src/UASwitcher/UASwitcher.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## Current implementation status
Implemented in the native project: Windows tray shell, left-click settings / right-click menu, Ukrainian and English menu/settings strings, SQLite Personal Brain schema and rule feedback, Win32 low-level keyboard and mouse hooks, physical-key/layout decoding, UK/EN punctuation mapping, deterministic dictionary correction, RU Guard, password/private-app checks, Unicode replacement, immediate Break/Ctrl+Z/Backspace undo, GitHub release-page checking, Gemini structured-output client with DPAPI key storage, and UA Project Manager Pay Box/ad clients.

Still required before a public release: full-size licensed dictionaries (the bundled legacy word lists are only a bootstrap set), full asynchronous AI span-tracking integration, manual selected-text correction hotkeys, local ONNX model, community dictionary sync/signature validation, complete settings controls, installer, and end-to-end testing on real editors. The latest source has not yet passed a fresh Windows CI build after the recent engine changes; do not treat the current main branch as a finished installer.

See docs/IMPLEMENTATION-PLAN-2.0.md and docs/DICTIONARY-SOURCES.md for the architecture and data licensing decisions.
