# VRChat Outfit Batch Uploader – Arbeitsregeln

## Projektgrenzen

Dieses Repository ist die maßgebliche Codex-Arbeitskopie des Unity-Editor-
Plugins. Es basiert auf
`https://github.com/TheSilentD3ath/VRChat-outfit-batch-uploader`.

Das installierte Plugin und freigegebene Unity-Testziel liegt unter:

`D:\Local\VRChatProjects\Main avi\Assets\VRChat-outfit-batch-uploader-3.0.0\VRChat-outfit-batch-uploader-2.0.0`

Der innere Ordnername `2.0.0` ist veraltet und falsch. Sein Inhalt entspricht
Version 3.1 beziehungsweise dem Stand nach v3.1.1 plus einer noch nicht
veröffentlichten Änderung. Den Ordnernamen niemals zur Versionsbestimmung
verwenden.

## Pflichtablauf

Vor Änderungen `PROJECT_STATE.md` und die relevanten Dateien unter
`project-memory/` lesen. Zuerst die vorhandenen Partial-Klassen und ihre
Zuständigkeiten untersuchen; keine parallelen Manager- oder Zustandsmodelle
einführen.

Nach materiellen Änderungen:

1. Unity-Kompilierung und einen passenden Editor-Workflow im Testprojekt
   prüfen, soweit verfügbar.
2. Eine Handoff-Datei unter
   `project-memory/handoffs/YYYY-MM-DD-kurzbeschreibung.md` schreiben.
3. `PROJECT_STATE.md` aktualisieren.
4. Geänderte Dateien, Tests und offene Risiken im Abschluss nennen.

## Entwicklungs- und Testworkflow

- Dieses Git-Repository bleibt die eigenständige, maßgebliche Code-
  Arbeitskopie. Änderungen werden zuerst hier nachvollziehbar entwickelt.
- Der oben genannte Pluginordner im laufenden Unity-Projekt auf `D:` ist als
  Testziel freigegeben. Für Kompilierungs- und Funktionstests dürfen geänderte
  Plugin-Dateien dorthin synchronisiert werden; Unity kompiliert sie während
  des Betriebs automatisch neu.
- Die Freigabe gilt ausschließlich für den genannten Pluginordner. Andere
  Assets, Szenen, Avatare, Packages oder ProjectSettings des Unity-Projekts
  dürfen nur verändert werden, wenn der Nutzer dies für einen konkreten Test
  verlangt.
- Vor jeder Synchronisierung die exakten Zieldateien nennen beziehungsweise
  dokumentieren. Keine pauschale Spiegelung, die projektspezifische Daten oder
  nicht zugehörige Dateien löschen könnte.
- Nach einem Test relevante Unity-Compilerfehler und das beobachtete Verhalten
  dokumentieren. Änderungen, die Unity selbst an `.meta`-Dateien vornimmt,
  kontrolliert gegen die Arbeitskopie prüfen.

## Sicherheits- und Release-Regeln

- `ProjectSettings/ShiroOutfit_data.json`,
  `ProjectSettings/ShiroOutfit_versions.json` und Upload-Logs enthalten
  nutzer- beziehungsweise avatarspezifischen Zustand und gehören nicht in das
  Plugin-Repository.
- Unity-`.meta`-Dateien erhalten; GUIDs nicht ohne zwingenden Grund ändern.
- Destruktive Texture-Import-Optimierungen nur nach expliziter Bestätigung und
  mit Hinweis, dass gemeinsam verwendete Texturen alle Outfits betreffen.
- VRChat-SDK-Interna werden per Reflection verwendet und müssen bei SDK-
  Updates defensiv ausfallen.
- Veröffentlichung, Commit, Push, Tag oder Release nur auf ausdrücklichen
  Auftrag.

## Architekturgrundsatz

Das Hauptfenster ist als `partial class OutfitBatchUploader` auf mehrere
Editor-Dateien verteilt. Neue Funktionen gehören in die fachlich passende
Partial-Datei. Gemeinsamer Zustand soll die vorhandene Persistenz in
`OutfitProjectData.cs` und die vorhandenen Domain-Reload-Mechanismen nutzen.

## Entwicklungsziel 4.0.0 – SDK und Bedienung

- Das offizielle VRChat SDK bleibt installiert und übernimmt Validierung,
  Build und Upload. Der normale Ablauf soll nach dem Unity-Start ohne manuell
  geöffnetes oder sichtbar aufspringendes SDK Control Panel funktionieren.
  Eine interne Instanz ist zulässig, sofern sie zuverlässig funktioniert.
  Ein vom Nutzer geöffnetes Panel bleibt jederzeit separat bedienbar.
  Fenster, Fokus und Layout des Nutzers nicht verändern.
- Erforderliche SDK-Dialoge bleiben sichtbar und bedienbar. Insbesondere die
  Bestätigung der Rechte an den Inhalten niemals automatisch beantworten.
  Abbruch respektieren. Bei einer offenen Rückfrage die Queue pausieren.
- SDK-Warnungen und Fehler beim betroffenen Avatar oder Outfit anzeigen.
  Verfügbare Korrekturen gezielt anbieten und anschließend erneut validieren.
  Fehlende Prüfergebnisse als unbekannt behandeln. Keine Freigabe vortäuschen.
- Vor Änderungen den tatsächlichen Builder-Lebenszyklus untersuchen. Öffentliche
  APIs bevorzugen, versionsabhängige Zugriffe in Editor/SdkCompat.cs kapseln.
  Falls das Panel erforderlich ist, den Grund nennen und das Öffnen per
  Nutzeraktion anbieten. Keine Fenster außerhalb des Bildschirms parken.
- Zuerst einen kleinen durchgängigen Ablauf prüfen. Kaltstart mit geschlossenem
  Panel, bereits geöffnetes und nachträglich geöffnetes Panel, Domain Reload,
  Validierungsfehler, abgebrochene Bestätigung und fehlender Builder abdecken.
  Nach Reload keine doppelten Events oder Uploads auslösen. Im Handoff zwischen
  statischer Prüfung, Unity-Tests und offenen Annahmen unterscheiden.

## v4 design brief for Claude Code and other contributors

Read this section before changing UI, workflow state or SDK integration.
These are design targets. Keep the current workflows usable during migration.
“Soft Precision” and “Outfit Studio” are working names only.

### Visual references — open both PNGs before UI work

Inspect the actual images with your image viewer or Read tool. If unavailable,
report that limitation. Preserve the visual hierarchy, spacing rhythm, cool
palette, small status shark, clear selection and persistent batch actions.
Adapt exact dimensions, artwork, controls and docking to Unity and user testing.
Compare the first Unity renders against both concepts and document intentional
differences. These are illustrative mockups. All names, checks and metrics are
sample data. Populate the product from actual project and SDK state.

![Dark outfit browser and validation](project-memory/design/outfits.png)

![Light per-build performance inspector](project-memory/design/performance.png)

### Purpose and references

Help creators turn one base avatar into multiple outfits and optimize each
variation without losing track of what will be uploaded. A first-time user
should know which avatar is selected, what needs attention and what to do next.
An experienced user should be able to compare many variants quickly.

Use [Apple HIG](https://developer.apple.com/design/human-interface-guidelines/)
and [accessibility guidance](https://developer.apple.com/design/human-interface-guidelines/accessibility)
for hierarchy, familiar interactions, feedback and adaptability.
[HAJstack](https://github.com/TheSilentD3ath/hajstack/blob/main/docs/design/design-system.md)
is the family reference. Give this Unity tool its own identity through cooler
blue surfaces, outfit previews, precise typography and Sharky. Draw original
assets or use approved project artwork. Avoid reproducing platform chrome.

### Visual system

Use semantic theme tokens. Starting values below are proposals for testing.
Follow the Unity skin by default. Keep content opaque and text legible.

| Role | Dark | Light |
| --- | --- | --- |
| Canvas | #151C26 | #F3F6FA |
| Surface | #212B38 | #FFFFFF |
| Raised / selected surface | #2D3949 | #E4EDF5 |
| Pearl / primary text | #F1F4F8 | #182536 |
| Secondary text | #B5C4D5 | #46596C |
| Shark Blue / action and focus | #A1CDE6 | #175C86 |
| Sakura / variant accent | #F3B4D3 | #913B68 |
| Seafoam / success | #98DCC9 | #146754 |
| Warning | #F0C48C | #845009 |
| Error | #F1A0AC | #A12440 |

- Use dark ink on pastel buttons. Check actual foreground/background pairs
  in both skins, including focus, hover, pressed and selected states.
  Target 4.5:1 for normal text and 3:1 for meaningful controls and graphics.
- Start with Unity's editor font, 13–14 px body, 16 px section headings,
  20 px workspace title, adjusted for editor scaling. Align numeric columns.
  Use monospace selectively for IDs and diagnostic output.
- Space on a 4/8/12/16/24/32 grid. Try 6–8 px control radii and 12 px panels.
  Use rows and dividers for dense data. Reserve cards for visual previews.
  Keep one clear primary action per task. Avoid decorative badges, heavy
  gradients, persistent blur, nested cards and excessive empty space.
- Keep optional transitions short (150–200 ms). Respect reduced motion and
  provide a static mode. Avoid continuous editor repaints when idle.
- Support keyboard traversal, visible focus, explicit labels and predictable
  Escape behavior. Pair every status color with text and a distinct symbol.
  Prepare English and German strings. Allow wrapping and longer German labels.

### Workspace and interaction

- Header shows active base avatar, target platform and Sharky with status.
  Keep Outfits, New Outfit and Defaults discoverable. Preserve Express,
  Advanced, onboarding, Select, Base Version and variant behavior.
- Wide window: searchable outfit/variant list or preview gallery on the left,
  selected outfit and its settings in a contextual inspector on the right.
  Show inherited values and overrides. Distinguish selection, queue membership
  and the item currently uploading. Mark new uploads versus updates clearly.
- Narrow dock: collapse the inspector into a detail view with Back. Preserve
  selection, scroll, filters, drafts and queue across resize and navigation.
  Keep the batch summary and controls reachable at short heights. Collapse
  onboarding after setup and keep help available on demand.
- Footer shows queued count, platform, progress and the next valid action.
  Expand it for per-item results, cancellation and safe retry. Preserve
  completed results after partial failure. Never retry an uncertain upload
  automatically. Explain why actions are unavailable beside the action.
- Start with a small UI Toolkit prototype against the project's Unity version.
  Compare with the current IMGUI workflow before migrating. Reuse existing
  data and services. Keep business logic out of view callbacks. Protect edits
  through rebinds and release event subscriptions on teardown.

### Sharky / BLÅHAJ

Use a small original plush shark as a functional status indicator. Clicking
or keyboard-activating Sharky opens the relevant issue or diagnostics.
Drive status from real events for the active avatar and platform.

| Signal | Pose and visible label |
| --- | --- |
| No avatar | Resting · Select an avatar |
| Stale or missing validation | Curious · Check required |
| Validating | Looking closely · Checking avatar |
| Verified ready | Alert · Ready |
| Advisory | Tilted head · Review warnings |
| Blocking issue | Concerned · Action required |
| Confirmation pending | Waiting · Confirmation required |
| Build / upload | Swimming · Building or Uploading, item n of total |
| Partial failure | Concerned · Show counts and failed items |
| Confirmed completion | Happy · Upload complete |

Blocking issues and pending decisions take priority over activity. Keep
progress separately visible. Invalidate readiness after relevant edits,
platform changes or lost SDK state. Use indeterminate progress if unavailable.
Never infer upload success from elapsed time. All information must remain
available with motion disabled or artwork missing.

### Workflows to design for

1. **Add Outfit** — Browse available project outfits with search, previews
   and a compact list fallback. Show the source prefab and target base.
   Inspect armature links, missing bones and available clothing toggles.
   Explain ambiguous matches and let users configure them before adding.
   Preserve originals. Detect duplicates and handle missing references.
2. **Validation** — Group SDK issues by affected outfit and severity. Show
   the object, the source of the check and a useful next action. Offer
   Select Object and supported fixes. Preview the scope of changes, support
   Undo where possible, then revalidate. Keep local checks distinguishable.
3. **Performance** — Show measured metrics per platform with units. Explore
   optional triangle reduction per outfit and upload using a compatible
   provider. Evaluate compatibility and licensing before adding dependencies.
   Show estimated versus measured results explicitly. Use temporary build
   copies, protect shared assets and clean up on error or cancellation.
   Verify skinning, blend shapes and material slots. Keep optimization off
   by default and explain unavailable options.
4. **Diagnostics** — Provide a local log export with preview and redaction
   before saving. Include relevant versions, stage, sanitized errors and
   reproducible steps. Exclude credentials, tokens, private paths, personal
   identifiers and raw avatar IDs by default. No automatic transmission.
5. **Batch review** — Show affected variants, target platform, new versus
   existing uploads, warnings and blockers before starting. Keep required
   rights prompts interactive. A declined prompt must never lead to upload.

### First design milestone and acceptance

During the architecture pass, identify the state and events these views need.
Then prototype one complete flow from selecting a variant through validation,
locating a problem, correcting it and rechecking readiness. Use a simulated
upload for UI tests. Preserve the existing working path during evaluation.

Test both skins, EN/DE, keyboard-only operation, reduced motion, long names,
empty projects, missing previews, many variants, narrow and wide docking,
high DPI, domain reload, cancellation and partial failures. Check that changing
variants cannot retain the previous Blueprint ID or stale validation results.
Document what was demonstrated in Unity, what was simulated and what remains
unverified. Treat broader feature ideas as roadmap items until implemented.
