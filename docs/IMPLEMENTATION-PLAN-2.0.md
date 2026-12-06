# UASwitcher 2.0 — implementation contract

Repository: portallcomua/UASwitcher
Target branch: main
Runtime: Windows 10/11 x64, .NET 8 Windows Forms shell; native Win32 keyboard engine is a separate component.

## Edition split

### Free
- Native local keyboard/layout engine, Ukrainian/English dictionaries and deterministic mapping.
- SQLite Personal Brain, in-memory hot-rule cache, user corrections and permanent per-rule KEEP locks.
- RU Guard, password/private-field exclusion, application exclusions, safe replacement and undo.
- Local AI runtime only when a redistributable model with compatible license and acceptable footprint is available; no API key required.
- Brain JSON import/export and validated community dictionary updates from this repository.
- Ukrainian and English UI, tray controls, GitHub update checks.
- Project Manager ad placement in settings, subject to the documented public app/ad API contract.

### PRO
- Everything in Free.
- User-supplied Gemini API key, entered in settings and stored locally using Windows DPAPI.
- Online context-aware correction and manual selected-text correction.
- Cloud calls are opt-in, rate-limited, timeout-bounded and never receive password fields, excluded-app text, or private/incognito-window text.
- No developer-owned proxy and no embedded developer API key.

## Cloud AI provider
- Default quality model: Gemini 3.8 Flash; optional lower-cost model: Gemini 3.1 Flash-Lite.
- API key is sent directly to Google in the x-goog-api-key header, never to UA Project Manager, and is stored locally using Windows DPAPI.
- Require an explicit consent checkbox before any text is sent. Warn that Google may use free-tier API requests to improve its products; the user must not send confidential or personal text.

## AI value statement
Do not advertise an unmeasured quality percentage. Measure Free and PRO against the same frozen, manually reviewed phrase corpus. Publish the observed improvement as:
(PRO correct cases - Free correct cases) / Free correct cases * 100%.
Until that benchmark exists, settings should say PRO can improve ambiguous/context-dependent corrections substantially, while API provider usage may be subject to its own free quotas and pricing.

## Personal Brain database
SQLite at %AppData%\UASwitcher\brain.db; preload hot rules into memory. Records include raw token/phrase, source and target layout, corrected text, verdict, hits, source, and user lock. Two explicit undo actions for the same AI-derived rule downgrade it to KEEP and set locked_by_user. Never write input from password/private/excluded fields to the database.

## Asynchronous safety
Capture foreground window, focused control, caret/selection state, input sequence number and submitted span. Any focus change, mouse click, navigation/editing key, or unprovable text range cancels replacement. Save validated learning output independently of whether replacement remains safe. Never erase a guessed L+K tail. Use editor-specific range replacement where supported; otherwise decline automatic replacement.

## Product integration constraints
- Freemius credentials and product/plan configuration belong in UA Project Manager, not in the executable.
- The app must not embed a developer secret or a proxy. Freemius Product ID, Plan ID, Product Secret Key and API Bearer Token remain in UA Project Manager; the desktop app uses only the public service contract.
- Service slug and project slug: ua-switcher. Public Pay Box reads: GET /wp-json/upb/v1/service?service=ua-switcher&locale=uk and GET /wp-json/upb/v1/license/status?service=ua-switcher&email=PURCHASER_EMAIL.
- Settings advertising reads: GET /wp-json/uapm/v1/ad/ua-switcher and GET /wp-json/uapm/v1/project-config/ua-switcher. No ad text or typed user content is sent with these requests.
- Cache safe creative metadata and provide an offline/empty state. The ad response is displayed in a script-disabled WebView2 surface.
- GitHub releases are the source of application updates.

## Delivery gates
1. Native .NET shell and reproducible Windows CI artifact.
2. Win32 low-level hook, keyboard-layout mapping, dictionary engine and phrase tests.
3. privacy filters, RU Guard, span tracking and undo.
4. settings, localization, Brain management and safe updater.
5. Project Manager PRO/ad integration against confirmed endpoint contract.
6. measured acceptance corpus, installer and portable archive.
