# VRChat Outfit Batch Uploader – Projektstatus

Letzte Aktualisierung: 31. Dezember 2026

Diese Datei beschreibt nur den **aktuellen Stand**. Wie es dazu kam, steht in
den Handoffs unter `project-memory/handoffs/` (Liste unten). Die frühere
ausführliche Chronik dieser Datei ist über `git show e9958f9:PROJECT_STATE.md`
abrufbar.

## Umgebung

- Unity 2022.3.22f1 mit VRChat SDK Base und Avatars **3.10.6** (Stand des
  Nutzerprojekts am 13.11.2026, laut Creator Companion). Was das Tool vom SDK
  benutzt, steht in `project-memory/SDK_NOTES.md`.
- Freigegebenes Unity-Testziel: der Pluginordner im Projekt `Main avi` auf `D:`
  (genauer Pfad und Regeln in `AGENTS.md`). Der innere Ordnername `…-2.0.0`
  ist ein falscher Altname und sagt nichts über die Version.
- In den Cloud-Sitzungen läuft kein Unity-Editor. Drei Skripte prüfen dort ohne
  ihn: `tools/compile-check.py`, `tools/run-tests.py` und `tools/view-check.py`.
  Sie brauchen den Ordner `Editor/Data` eines Unity 2022.3 und die SDK-Pakete.
  Ob etwas im Editor wirklich funktioniert, zeigt erst der Import beim Nutzer.

## Veröffentlicht

| Version | Tag auf | Asset | Größe | SHA-256 |
| --- | --- | --- | --- | --- |
| 3.2.0 | `79ae6b0` | `VRChat-outfit-batch-uploader-3.2.0.unitypackage` | 113351 | `2AA0E1969CD8546341CC9CE597212C42F06F552FAB58B9854C7C25D51E59281E` |
| 3.3.0 | `5aca50e` | `VRChat-outfit-batch-uploader-3.3.0.unitypackage` | 127687 | `3CF8A1D07E4A9354965E671FAE3FA8D34F3DB4238733C5842E4B571B720A323E` |

Ältere Tags: `3.0.0`, `3.1.0`; `main` enthielt danach den v3.1.1-Fix `75943ee`.
v3.3.0 (Source-Commit `3c28eb7`) ist der letzte Stand, der in Unity kompiliert
**und** im Editor sichtgeprüft wurde. Das GitHub-Wiki wurde dafür mit `ca3659c`
aktualisiert.

## Unveröffentlicht (Branch `claude/youthful-gates-udtpmv`)

Seit v3.3.0, jeweils mit Handoff:

- **SdkCompat, Zustands- und Performance-Fixes, VRAM-Umfang** (`54a0bb6` bis
  `2e74c29`, Compile-Fix `f7c5989`) →
  `2026-09-16-sdkcompat-aktivierung-und-zustandsfixes.md`
- **Erststart-Onboarding** (`43079ce`) → `2026-09-27-onboarding.md`
- **Outfit-Varianten** (`e9958f9`) → `2026-09-27-outfit-varianten.md`
- **Review-Fixes** (13.11., ab `522501e`): SDK-Interna-Typ per Name statt `typeof`,
  Aufklapp-Zustand überlebt den Listen-Neuaufbau, „rig"-Fehlererkennung nur
  noch als ganzes Wort, Select ohne Blueprint-ID leert die ID am Avatar,
  Build-Skript im Repo, Doku nachgezogen → `2026-11-13-review-fixes.md`

- **Avatar-Liste repariert, Zeitmessung** (13.11.): „☁ IDs" und ▾ holen die
  Liste jetzt über `VRCApi.Get`; jeder Batch-Upload schreibt eine `TIME`-Zeile
  ins Upload-Log, am Ende steht eine Zusammenfassung; neuer Knopf „Log" →
  `2026-11-13-avatarliste-und-zeitmessung.md`
- **v4: technische Basis und erster Prototyp** (29. bis 31.12., `ce9868d` bis
  `ed588ce`) → `2026-12-31-v4-basis-und-prototyp.md`
  - Upload-Regeln in `Editor/Core`, ohne Unity und mit Tests. Der Batch arbeitet
    einen gespeicherten Lauf ab, das SDK-Fenster kann geschlossen bleiben, und
    „hochgeladen" heißt, dass VRChat die neue Datei ausliefert.
  - Die Rechteabfrage beantwortet nur noch der Nutzer. Auto-Zustimmung und
    „auto-accept SDK fixes" sind entfernt.
  - Eigene Assembly (`.asmdef`).
  - Neue Oberfläche in UI Toolkit mit Sharky, erreichbar über **New view**.
    Prüfungen des SDK sind echt, Uploads darin nur simuliert. Bewertung gegen den
    Brief: `project-memory/design/EVALUATION.md`.
- **Erster Test in Unity und „Go on after errors"** (31.12., `bd15bf3` bis
  `545c95c`): Absturz beim Freistellen der Vorschaubilder und drei Fehler im Aufbau
  behoben, Zahlen für alle Leistungswerte, neue Einstellung für Batches ohne
  Aufsicht → `2026-12-31-erster-unity-test-v4.md`

Nutzersicht dazu: `CHANGELOG.md`, Abschnitt `[Unreleased]`.

## Prüfstand

| Stand | In Unity kompiliert | Im Editor benutzt |
| --- | --- | --- |
| v3.3.0 | ja (Exitcode 0) | ja, drei Sichtprüfungen per Video |
| Paket von `2e74c29` | **nein** — `SdkCompat.cs` CS0246 | — |
| `f7c5989` | laut Nutzer ja („Fehler scheint weg"), Editor.log nicht geprüft | nein |
| Testpaket `a9d3ce4` (Onboarding, Varianten, alle Review-Fixes inkl. Select-Fix) | laut Nutzer ja: „läuft" auf SDK 3.10.6 / Unity 2022.3.22f1 (13.11., Editor.log nicht geprüft) | laut Nutzer geprüft und in Ordnung (13.11.): Onboarding-Karte samt Höhe, Variante anlegen (Outfit bleibt offen), Select auf Variante ohne ID leert die ID am Avatar, Batch mit nur einer Eigentumsabfrage. Ob mit `a9d3ce4` oder schon mit `6804917`, hat er nicht gesagt |
| Avatar-Liste und Zeitmessung (`6804917`) | offen, Rückmeldung steht aus | offen |
| Testpaket `4e7a6e2` (v4-Basis und Prototyp; 242852 Bytes, SHA-256 `FCF92ABBC2EF730084250172B44DC619F024C6AD9959B06005A63D84CC510A32`) | ja, laut Bildschirmaufnahme vom 31.12. (SDK 3.10.6, Unity 2022.3.22f1) | **nur die neue Ansicht**, mit simuliertem Upload, dunkler Skin, Englisch, breites Fenster. Echter Upload, Rechteabfrage, Kaltstart, Batch: offen |
| Testpaket `814545e` (Korrekturen nach der Aufnahme, „Go on after errors"; 248489 Bytes, SHA-256 `B2510E51216933DD57FED2AAC6212E56C40B79E8091535A8BF572D12E1AE3175`) | **nein** — kompiliert außerhalb von Unity gegen alle zwölf stabilen SDK-Versionen von 3.8.0 bis 3.10.7 | **nein** — 91 Tests der Regeln und 36 simulierte Abläufe der neuen Ansicht bestanden |

Wichtig: Der 34-Outfit-Batch vom 26.09. (33/34 OK) lief auf dem **alten**
geladenen Code, weil der Compile des Testpakets fehlgeschlagen war. Er belegt
nichts über den unveröffentlichten Stand.

## Vor dem nächsten Release

Reihenfolge, vom Ungefährlichen zum Wichtigen. Ausführlich mit erwarteten
Ergebnissen im Handoff `2026-12-31-v4-basis-und-prototyp.md`.

1. Projekt sichern, Testpaket importieren, Console auf Compilerfehler prüfen.
2. **New view** ansehen: heller Skin, Deutsch, schmales Fenster, und ob die vorher
   fehlenden Vorschaubilder da sind. Der Rest ist auf der Aufnahme vom 31.12. zu
   sehen. Dabei wird nichts gesendet.
3. Ein einzelnes, unwichtiges Outfit hochladen, **bei geschlossenem SDK-Fenster**
   nach einem Unity-Neustart. Kommt die Rechteabfrage? Steht danach „confirmed by
   VRChat" da, und ist die neue Version in VRChat zu sehen?
4. Rechteabfrage verneinen, einen Batch abbrechen, ein Outfit mit bekanntem Fehler
   mitlaufen lassen. Mit **Go on after errors** eine Störung nachstellen, wie es
   im Handoff `2026-12-31-erster-unity-test-v4.md` steht.
5. Express mit einem neuen Outfit.
6. Batch mit wenigen Outfits, dann mit allen. Vorher kommt für jeden Avatar eine
   Rückfrage, danach läuft er allein, mit **Go on after errors** auch nach einem
   Fehler. Die `TIME`-Zeilen im Upload-Log entscheiden, wo sich bei der Upload-Zeit
   etwas lohnt.
7. **☁ IDs** und **▾** drücken: Es muss die Liste der eigenen Avatare kommen.
8. Avatare in VRChat prüfen (vom Nutzer angekündigt).
9. Erst dann, auf ausdrücklichen Auftrag: Versionsnummer, `[Unreleased]` im
   Changelog abschließen, „Unreleased"-Hinweise in Wiki und `Deutsch.md`
   auflösen, Paket, Tag, Release, Wiki-Abgleich.

## Bekannte offene Punkte

- **Select** auf einen Eintrag ohne Blueprint-ID nimmt jede ID vom Avatar,
  auch eine, die das Tool keinem Outfit zuordnen kann (etwa von einem Upload
  vor der Tool-Nutzung). Die wird in die Console geschrieben und ist per
  Strg+Z wieder holbar, steht danach aber nicht mehr im Inspector.
- **Der neue Upload-Weg lief noch nie in Unity.** Am wichtigsten sind die Annahmen
  über das SDK, die aus seinem Quelltext stammen: Builder ohne sichtbares Fenster,
  Anmeldung ohne Fenster, die ausgelieferte Datei als Beweis für einen Upload, und
  woran sich eine Störung bei VRChat erkennen lässt. Belegt ist seit dem 31.12.,
  dass die Prüfungen aus der neuen Ansicht laufen.
- **Eine Rechteabfrage pro Avatar und Unity-Sitzung.** Bei 34 Outfits sind das 34
  Klicks am Anfang des ersten Batches. Der Brief verlangt das so, und das SDK
  bietet keinen Weg, mehrere auf einmal zu beantworten.
- **„Go on after errors" ist ab Werk aus.** Ohne die Einstellung fragt der Batch nach
  einem Fehler des SDK oder des Netzes und wartet auf die Antwort. Den Ruhezustand
  von Windows verhindert auch die Einstellung nicht. In der neuen Ansicht fehlt
  sie noch.
- **Outfits ohne eigenen Prefab haben kein Vorschaubild**, und ein Prefab ohne seine
  Shader erscheint in Magenta. Unity zeichnet nur Prefabs. Ein selbst gerechnetes
  Bild aus der Szene würde beides lösen, ist aber nur eine Idee.
- **Die neue Ansicht ersetzt die klassische noch nicht.** Was fehlt, steht in
  `project-memory/design/EVALUATION.md`. Echte Uploads aus ihr sind der nächste
  Schritt, aber erst, wenn Punkt 2 und 3 oben in Ordnung sind.
- **„☁ IDs" und ▾ sind repariert, aber noch nie gelaufen.** Bis zum 13.11.
  riefen sie `VRCApi.GetAvatars` auf, das es in keinem SDK gibt. Die neue
  Abfrage ist aus dem SDK-Quelltext abgeleitet (`SDK_NOTES.md`), ob der Server
  so antwortet wie erwartet, zeigt erst der Test beim Nutzer.
- **Zeitmessung nur im Batch.** Express-Uploads neuer Avatare werden nicht
  gemessen. Was die Messung ergibt, entscheidet über die nächsten Schritte bei
  der Upload-Zeit (Outfits vor dem Build ausblenden, Upload und Build
  überlappen, unnötiges Szenenspeichern).
- Keine CI. Die Prüfungen in `tools/` laufen nur von Hand, weil sie Unitys
  Compiler und die SDK-Pakete brauchen.
- Identität über Namen: Umbenennen eines Outfits verliert seine Einstellungen
  und versteckt seine Varianten (Dry Run warnt). Varianten sind nicht
  umbenennbar, nur entfernen und neu anlegen.
- `OutfitBatchUploader.cs` (rund 1.550 Zeilen) enthält noch die ganze klassische
  Ansicht samt Scroll-Animation. Der Batch-Ablauf steht seit v4 daneben in
  `OutfitBatchRun.cs`.
- Express ist noch kein `UploadRun`. Die Schleife des Upload-All-Gates ist nicht
  gegen einen Domain Reload zwischen zwei Express-Setups gesichert.
- ↺ (`ScanScene`) klappt weiterhin alle Zeilen zu; nur `RebuildOutfitList`
  erhält den Aufklapp-Zustand.
- Kleineres: `FlushScene` speichert die Szene bei jedem Upload,
  Versionsstempel-Regex, keine Dauer-Schätzung im Dry Run.

## Paketbau

`python3 tools/build-unitypackage.py <ziel.unitypackage>` baut das Paket aus
einem sauberen Arbeitsbaum (braucht nur Python 3 und git) und gibt Assetzahl,
Größe und SHA-256 aus. Derselbe Commit ergibt bei gleicher Python-/zlib-Version
dieselben Bytes. Das Format ist am veröffentlichten v3.3.0-Asset abgeglichen. Ein
`.unitypackage` ist ein gzip-Tar mit je Asset einem Ordner `<GUID>/` (GUID aus der
`.meta`), darin `asset` (fehlt bei Ordnern), `asset.meta` und `pathname` (Zielpfad
ohne Zeilenumbruch am Ende). Zielpfad ist das historische Doppelordner-Layout
`Assets/VRChat-outfit-batch-uploader-3.0.0/VRChat-outfit-batch-uploader-2.0.0/…`,
damit ein Import bestehende Installationen über die GUIDs an Ort und Stelle
aktualisiert. Enthalten: alles unter `Editor/`, `Wiki/`, `LICENSE`, `README.md`,
`CHANGELOG.md`. Nicht enthalten: `AGENTS.md`, `PROJECT_STATE.md`, `PROMO_KIT.md`,
`project-memory/`, `tools/`, `Tests~/` und jeder projektspezifische Zustand.

**Vorwärts** genügt der Import: Seit v3.3.0 ist keine Datei weggefallen und keine
GUID geändert. **Zurück** auf ein Paket von vor v4 muss zuerst der Pluginordner in
Unity gelöscht werden. Ein Import löscht nichts, und mit den neuen Dateien daneben
kompiliert der alte Stand nicht (nachgeprüft: 8 Fehler, ohne sie keiner). Die
Einstellungen liegen in `ProjectSettings/` und bleiben dabei erhalten, ihr Format
hat sich nicht geändert.

## Handoffs

- `2026-08-23-claude-migration.md` — Übernahme aus Claude Cowork
- `2026-08-23-item-vram-git-vorbereitung.md` — Item-VRAM, Release v3.2.0
- `2026-08-23-stabilitaetsreview.md` — Stabilitäts-Pass nach v3.2.0
- `2026-08-23-ui-neustrukturierung.md` — drei Arbeitsbereiche, kompakte Karten
- `2026-08-23-release-v3.3.0.md` — Release v3.3.0
- `2026-09-16-sdkcompat-aktivierung-und-zustandsfixes.md`
- `2026-09-27-onboarding.md`
- `2026-09-27-outfit-varianten.md`
- `2026-11-13-review-fixes.md`
- `2026-11-13-avatarliste-und-zeitmessung.md`
- `2026-12-31-v4-basis-und-prototyp.md`
- `2026-12-31-erster-unity-test-v4.md`
- Nachschlagewerke, keine Handoffs: `project-memory/ARCHITECTURE_MAP.md`,
  `project-memory/SDK_NOTES.md`, `project-memory/design/EVALUATION.md`
