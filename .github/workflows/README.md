# UASwitcher 2.0

Native Windows 10/11 keyboard-layout assistant built with C#/.NET 8.

## Editions
- **Free:** offline keyboard-layout mapper, local dictionaries, SQLite Personal Brain, RU Guard, private-field protection, undo, Ukrainian/English interface, tray controls, and GitHub update checks.
- **PRO:** everything in Free plus optional Gemini AI correction using the user's own Google AI API key (BYOK). There is no developer proxy and no embedded developer API key. Google API usage is billed separately by Google. Cloud requests are sent only when PRO is active, the user enables AI, explicitly accepts cloud processing, and the focused field is not private/excluded.

## AI behavior and privacy
- Local deterministic correction always runs first. Gemini is called only when the local engine cannot make a confident decision.
- Requests include only the uncertain token and up to 100 preceding characters as context; no full document, clipboard, or typed history is uploaded.
- A cloud response is applied only if the same foreground window/focused control is still active and no further key has been typed while the request was pending.
- Manual selected-text correction is available with Ctrl+Shift+J; it runs only on an explicit user hotkey, temporarily uses the clipboard, and restores the previous clipboard content.
- AI cannot translate, paraphrase, rewrite style, or change meaning. Uncertain answers are ignored; AI never overrides the deterministic Russian-language guard.
- API keys are protected with Windows DPAPI for the current Windows user.
- Cloud failures/timeouts never block typing; local correction remains available offline.

## Build
Requires Windows, .NET 8 SDK, and Inno Setup 6 for the installer:
```powershell
dotnet restore src/UASwitcher/UASwitcher.csproj
dotnet test tests/UASwitcher.Tests/UASwitcher.Tests.csproj -c Release
dotnet publish src/UASwitcher/UASwitcher.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o artifacts/portable
```

GitHub Actions builds and tests the portable x64 package and Windows installer. WebView2 Runtime is used only for the optional Project Manager advertising panel.

## Personal settings and moving to another PC
- Create custom word shortcuts in **Settings → Quick replacements**. For example, `ццц` → `сквира`. Rules are applied automatically when the word is completed and are stored in the local SQLite Personal Brain.
- Use the tray menu → **Export settings to file** to create one `.uaswitcher.json` backup containing application preferences, custom quick replacements, and learned Personal Brain rules.
- On the new PC, install UASwitcher, start it once, then use tray menu → **Restore settings from file** and select the backup.
- The backup intentionally does not contain a Gemini API key. Enter the key again on the new PC; Windows DPAPI keys are tied to the Windows user account and cannot safely be moved as-is.
- The installer and portable build both include the application icon in the executable. The portable build can run from a folder or USB drive; the user profile is stored under `%APPDATA%\\UASwitcher` and can be moved using the backup file.
