# UASwitcher 2.0

Native Windows 10/11 keyboard-layout assistant. The 2.0 rewrite is being built in C#/.NET 8; the legacy AutoHotkey implementation is retained only as a reference for mappings and dictionary material.

## Editions
- **Free:** local-first correction engine, dictionaries, SQLite Personal Brain, RU Guard, safe undo, import/export, community dictionary updates, bilingual interface and GitHub updates.
- **PRO:** everything in Free plus optional Gemini-powered contextual correction using the user's own API key. No developer proxy and no embedded API key.

## Build
Requires Windows and .NET 8 SDK:
```powershell
dotnet restore src/UASwitcher/UASwitcher.csproj
dotnet publish src/UASwitcher/UASwitcher.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## Current implementation status
The native .NET desktop shell, tray entry points, bilingual tray menu, settings shell, SQLite Brain schema and Windows CI workflow are the initial foundation. The keyboard hook, correction pipeline, privacy filters, updater, Gemini client and Project Manager integration remain staged implementation work; this repository does not yet represent a feature-complete release.

See docs/IMPLEMENTATION-PLAN-2.0.md for the agreed architecture and release gates.
