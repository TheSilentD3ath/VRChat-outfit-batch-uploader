# Contributing / Mitwirken

[English](#english) · [Deutsch](#deutsch)

## English

Contributions are welcome, including during the release pause. The maintainer prioritizes security, predictable behavior, maintainability and verifiable fixes over feature volume. Acceptance and release timing remain at the maintainer's discretion.

### Before opening a pull request

- Open an issue first for large changes, architectural changes, new dependencies or SDK workarounds. Keep fixes focused and explain the problem, approach and affected workflows.
- Preserve existing Unity asset GUIDs, project data compatibility and the existing architecture where practical. Do not mix unrelated formatting or refactors into fixes.
- Test in a suitable Unity 2022.3.x / VRChat Avatars SDK project. Record exact versions, reproduction steps, expected and actual behavior, tests performed and known limitations. Be explicit about anything not tested. Static analysis alone is not a Unity integration test.
- For upload or state-management changes, check Blueprint ID ownership/selection, platform changes, cancellation, failure handling and restoration where relevant. Test in a disposable or backed-up project, using avatars you are authorized to modify.
- Never commit credentials, session tokens, personal avatar IDs, private assets, project-specific configuration, upload logs or unredacted screenshots. Do not request someone else's VRChat credentials.
- No hidden network calls, telemetry, credential collection, obfuscated payloads, unexpected downloads, destructive defaults, permission bypasses or unnecessary dependencies. Any proposed network or security-sensitive behavior must be clearly disclosed and justified; discuss it first.
- Respect VRChat's rules, asset licenses and the MIT license. Keep copyright and attribution notices. A contribution must be yours to submit under the project's license.
- Be respectful. Spam, harassment, deliberately misleading reports and unreviewable bulk changes are not accepted.

### Checks without opening Unity

Three scripts find many mistakes before Unity is started. They need Python 3 and the `Data` folder of a Unity 2022.3 editor. None of them opens a project for writing or contacts a server.

```
python3 tools/compile-check.py --unity <Editor/Data> --project <UnityProject>
python3 tools/run-tests.py     --unity <Editor/Data>
python3 tools/view-check.py    --unity <Editor/Data>
```

- `compile-check.py` compiles the plugin against your Unity and VRChat SDK, following Unity's own rules.
- `run-tests.py` tests the rules in `Editor/Core`, among them what counts as uploaded. Add a test when you change one.
- `view-check.py` plays through the new view (`Editor/Studio`) with mouse and keyboard, and checks its style sheet and contrast. It also needs Node.js with Playwright.

They do not replace a test in Unity, and so far they have only been run on Linux. Which file is responsible for what is described in [`project-memory/ARCHITECTURE_MAP.md`](project-memory/ARCHITECTURE_MAP.md) (German).

### AI-assisted contributions

The maintainer uses Claude and may use other AI tools for bug discovery, code analysis, refactoring and development assistance. Contributions using AI are welcome under the same quality bar. Disclose meaningful AI involvement in the PR and describe what you personally reviewed and tested. Do not submit generated changes you cannot explain or verify. Never send secrets, private avatar assets or personal data to an AI service. Human review and appropriate Unity testing are required before release; do not represent untested work as verified.

### Bug reports

Use [Issues](https://github.com/TheSilentD3ath/VRChat-outfit-batch-uploader/issues) for ordinary bugs. Include tool version, Unity version, SDK version, relevant optional integrations, platform, minimal reproduction, expected/actual behavior and sanitized logs. For security concerns, follow [SECURITY.md](SECURITY.md) instead of publishing exploit details.

## Deutsch

Beiträge sind auch während der Release-Pause willkommen. Sicherheit, vorhersagbares Verhalten, Wartbarkeit und nachvollziehbare Fehlerbehebungen haben Vorrang vor möglichst vielen Features. Über Annahme und Veröffentlichung entscheidet die Projektleitung.

- Größere Änderungen, neue Abhängigkeiten und SDK-Workarounds vorher als Issue besprechen. Pull Requests klein und nachvollziehbar halten.
- Bestehende Unity-GUIDs, Datenkompatibilität und Architektur möglichst erhalten. Keine sachfremden Änderungen beimischen.
- In einer passenden Unity-/SDK-Umgebung testen; Versionen, Reproduktion, Soll-/Ist-Verhalten, ausgeführte Tests und Einschränkungen angeben. Nicht getestete Punkte ausdrücklich kennzeichnen.
- Bei Upload- und Zustandsänderungen insbesondere Blueprint-Zuordnung, Plattformwechsel, Abbruch, Fehlerfälle und Wiederherstellung prüfen. Nur berechtigte Avatare und gesicherte Testprojekte nutzen.
- Keine Zugangsdaten, Tokens, persönlichen Avatar-IDs, privaten Assets, Projektdaten, unbereinigten Logs oder Screenshots veröffentlichen.
- Keine versteckten Netzwerkzugriffe, Telemetrie, Datensammlung, verschleierten Payloads, unerwarteten Downloads, destruktiven Voreinstellungen, Berechtigungsumgehungen oder unnötigen Abhängigkeiten. Sicherheitsrelevante Änderungen vorab offen begründen.
- VRChat-Regeln, Asset-Lizenzen, MIT-Lizenz und Urheberrechtshinweise respektieren. Nur Beiträge einreichen, für die die notwendigen Rechte vorliegen.
- Respektvoll bleiben; Spam, Belästigung, irreführende Meldungen und nicht nachvollziehbare Massenänderungen werden nicht akzeptiert.

### Prüfungen ohne Unity

Drei Skripte finden viele Fehler, bevor Unity gestartet wird. Sie brauchen Python 3 und den Ordner `Data` eines Unity-2022.3-Editors. Keines davon schreibt in ein Projekt oder spricht mit einem Server.

```
python3 tools/compile-check.py --unity <Editor/Data> --project <UnityProject>
python3 tools/run-tests.py     --unity <Editor/Data>
python3 tools/view-check.py    --unity <Editor/Data>
```

- `compile-check.py` übersetzt das Plugin gegen dein Unity und dein VRChat SDK, nach Unitys eigenen Regeln.
- `run-tests.py` testet die Regeln in `Editor/Core`, auch die Regel, was als hochgeladen gilt. Wer eine ändert, ergänzt einen Test.
- `view-check.py` spielt die neue Ansicht (`Editor/Studio`) mit Maus und Tastatur durch und prüft Stylesheet und Kontraste. Dafür braucht es zusätzlich Node.js mit Playwright.

Einen Test in Unity ersetzen sie nicht, und gelaufen sind sie bisher nur unter Linux. Welche Datei wofür zuständig ist, steht in [`project-memory/ARCHITECTURE_MAP.md`](project-memory/ARCHITECTURE_MAP.md).

### KI-gestützte Beiträge

Claude und gegebenenfalls weitere KI-Werkzeuge werden offen zur Fehlersuche, Analyse und zum Refactoring eingesetzt. Wesentliche KI-Nutzung im PR offenlegen, menschliche Prüfung und Tests dokumentieren und keine Änderungen einreichen, die man nicht erklären kann. Keine vertraulichen Daten an KI-Dienste übertragen. Vor einer Veröffentlichung sind menschliche Prüfung und geeignete Unity-Tests erforderlich; ungetestete Änderungen nicht als geprüft ausgeben.

Normale Fehler über [Issues](https://github.com/TheSilentD3ath/VRChat-outfit-batch-uploader/issues) melden. Versionen, Plattform, Reproduktion und bereinigte Logs angeben. Sicherheitsprobleme gemäß [SECURITY.md](SECURITY.md) melden.
