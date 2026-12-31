# Handoff: v4 – technische Basis und erster Prototyp

Datum: 31. Dezember 2026 (gearbeitet vom 29. bis 31.12.)
Branch: `claude/youthful-gates-udtpmv`, Commits `ce9868d` bis `ed588ce`

## Auftrag

Den v4-Brief in `AGENTS.md` (Commit `d3b4dd1`) vollständig lesen und als
Richtung für die ganze Anwendung nehmen. Zuerst eine verlässliche technische
Basis schaffen, danach einen UI-Toolkit-Prototyp mit Sharky bauen und ihn gegen
den Brief prüfen.

## In Kürze

- **Klassische Ansicht:** sieht fast aus wie bisher, lädt aber über einen neu
  geschriebenen Ablauf hoch. Er braucht kein offenes SDK-Fenster und fragt nach
  jedem Upload bei VRChat nach, ob die neue Datei wirklich da ist.
- **Neue Ansicht** (Knopf **New view** oben im Fenster): prüft Outfits echt und
  bietet echte Korrekturen an. Uploads spielt sie nur durch.
- **Nichts davon lief bisher in Unity.** Es kompiliert, die Regeln sind getestet
  und die Abläufe der neuen Ansicht simuliert. Der Testplan unten ist deshalb der
  nächste Schritt.

## Technische Basis

Wo was liegt, steht in `project-memory/ARCHITECTURE_MAP.md`, das Verhalten des
SDK in `project-memory/SDK_NOTES.md`.

- **Ein Lauf statt vieler Einzelwerte.** Ein Batch ist ein `UploadRun`: eine
  Liste von Uploads mit Stand und Ergebnis, die Script Reload und
  Plattformwechsel übersteht. `UploadRunner` arbeitet sie ab. Beide liegen in
  `Editor/Core`, kennen kein Unity und haben Tests.
- **SDK-Fenster darf zu bleiben.** Der Builder des SDK braucht ein
  `VRCSdkControlPanel`-Objekt, aber kein sichtbares Fenster. Während eines Laufs
  hält `SdkCompat.HoldPanel()` ein Objekt, das nie gezeigt wird. Ein Fenster des
  Nutzers bleibt unberührt, auch wenn er es mitten im Upload öffnet oder schließt.
- **Rechteabfrage nur durch den Nutzer.** Das SDK fragt einmal pro Avatar und
  Unity-Sitzung. Der Batch stellt alle Fragen vor dem ersten Upload. Ein Nein
  heißt: Dieses Outfit wird nicht hochgeladen.
- **„Hochgeladen" heißt: VRChat liefert die neue Datei aus.** Vorher und nachher
  wird ihre Adresse verglichen. Lässt sich das nicht klären, steht dort „Not
  confirmed", und dieser Upload wird nie von allein wiederholt.
- **Eigene Assembly** (`.asmdef`). Fremde Skriptfehler halten das Tool nicht mehr
  auf, und fremde Skriptänderungen kompilieren es nicht mehr mit.

## Gefundene und behobene Fehler

In v3.3.0 oder im Stand `6804917` vorhanden:

- Ein Upload, der nie ankam, konnte als `OK` im Protokoll stehen. Das SDK meldet
  nach einer Zeitüberschreitung beim Senden Erfolg.
- Ein Script Reload während des Sendens konnte denselben Upload ein zweites Mal
  auslösen, bei Express sogar einen zweiten Avatar anlegen.
- Wer während eines Batches einen anderen Avatar auswählte, ließ den Batch mit
  dessen Outfits weiterlaufen.
- Nach dem Abbrechen stand „0/0 uploads finished" da.
- Beim Warten auf das SDK nach einem Script Reload füllte sich die Console mit
  Fehlern.
- Bei „Avatar validation failed" fehlte der Grund. Jetzt steht er dabei.
- Express meldete Erfolg, auch wenn kein neuer Avatar entstanden war.
- Wer das SDK-Fenster während eines Express-Uploads schloss, brach ihn ab.
- „Auto-accept SDK fixes" suchte an der falschen Stelle und hat nie etwas
  korrigiert. Die Einstellung ist entfernt.
- Die automatische Zustimmung zur Rechteabfrage ist entfernt, wie vom Brief
  verlangt.

Beim letzten Durchlesen im neuen Code selbst gefunden:

- Die neue Ansicht hätte unter Windows ihre Stildatei nicht gefunden und sich
  sofort wieder geschlossen (Pfad mit `\`).
- Ein Fehler beim Aufbau der neuen Ansicht hätte ein leeres Fenster ohne Rückweg
  hinterlassen. Jetzt öffnet sich wieder die klassische.

## Neue Ansicht

Bewertung gegen den Brief, bewusste Abweichungen und Lücken:
`project-memory/design/EVALUATION.md`. Kurz: Der erste Meilenstein (Variante
wählen, prüfen, Problem finden, beheben, erneut prüfen) geht mit Maus und mit
Tastatur. Es fehlen echte Uploads, der Add-Outfit-Ablauf, die
Dreieck-Reduzierung und der Diagnose-Export.

## Geprüft

**Ohne Unity, statisch**

- Kompiliert ohne Fehler und Warnungen gegen Unity 2022.3.22f1 und alle zwölf
  stabilen SDK-Versionen von 3.8.0 bis 3.10.7 (40 Dateien, Stand `ed588ce`).
- 73 Tests für Upload-Regeln, Ergebnisse, Status, Prüfungen und Texte.
- Stildatei: 369 Regeln, von Unitys eigenem Parser angenommen.

**Simuliert** (echter Code der Ansicht, aber nachgebaute UI-Klassen und ein
Browser als Zeichner)

- 31 Abläufe mit 207 Prüfpunkten.
- Kontrast an 7986 Stellen, beide Skins, keine zu schwach.

**In Unity: nichts.** Weder Kompilierung noch Bedienung noch Upload.

## Was erst Unity zeigen kann

| Annahme aus dem Quelltext | Woran man merkt, dass sie falsch ist | Dann |
| --- | --- | --- |
| Der Builder arbeitet ohne sichtbares Fenster | „The VRChat SDK's builder is not available." oder Fehler in der Console | SDK-Fenster öffnen, das Tool nimmt dieses |
| Die gespeicherte Anmeldung lässt sich ohne Fenster laden | „You are not signed in to VRChat…", obwohl man es war | SDK-Fenster öffnen und anmelden |
| Jeder Upload bekommt eine neue Dateiadresse | „Not confirmed", obwohl die neue Version in VRChat zu sehen ist | Nichts erneut senden, Protokoll schicken |
| Die Prüfungen des SDK laufen auch aus der neuen Ansicht | „Not checked" mit Begründung | Prüfungen im SDK-Fenster ansehen |
| Vorschaubilder lassen sich kopieren | Kleiderbügel statt Bild, oder grauer Rand | Nur ein Schönheitsfehler |

## Testplan

Vorher das Projekt sichern, mindestens `ProjectSettings/` und die Szene. Die
Reihenfolge geht vom Ungefährlichen zum Wichtigen. Bis einschließlich Punkt 2
wird nichts gesendet.

1. **Importieren.** Erwartet: keine Compilerfehler in der Console, das Fenster
   öffnet sich mit den gewohnten Outfits und Einstellungen.
2. **New view.** Aussehen in beiden Skins, Vorschaubilder, Fenster breit und
   schmal ziehen, ein Outfit prüfen (**Check now**), **Review batch**, **Start
   simulation**. Zurück über das Menü, **Classic view**. Die genaue Liste steht am
   Ende von `EVALUATION.md`.
3. **Kaltstart.** SDK-Fenster schließen, Unity neu starten, ein unwichtiges Outfit
   hochladen. Erwartet: Es springt kein SDK-Fenster auf. Die Rechteabfrage kommt
   als Unity-Dialog. Am Ende steht „Queue complete — 1 of 1 confirmed by VRChat."
   Die neue Version ist in VRChat zu sehen.
4. **Mit offenem SDK-Fenster.** Ein Outfit, für das in dieser Unity-Sitzung noch
   keine Frage kam. Erwartet: Die Frage erscheint im SDK-Fenster, das Tool weist
   darauf hin und bietet **Open the VRChat SDK panel** an.
5. **SDK-Fenster während eines Uploads öffnen und schließen.** Erwartet: Der
   Upload läuft weiter.
6. **Nein sagen.** Zwei Outfits, die erste Frage verneinen, dann „Go on".
   Erwartet: Das erste steht als „Rights not confirmed" da und wurde nicht
   gesendet, das zweite kommt an.
7. **Bekannter Fehler.** Ein Outfit mit Prüffehler zwischen zwei gesunden.
   Erwartet: „Blocked by checks" mit dem Text des SDK, die anderen laufen ohne
   Rückfrage durch.
8. **Abbrechen.** Batch mit drei Outfits beim zweiten abbrechen. Erwartet:
   richtige Zahlen, das vorher aktive Outfit samt Blendshapes ist wieder da.
9. **Script Reload beim Senden.** Während „uploading…" ein beliebiges Skript
   speichern. Erwartet: Danach wird nur nachgesehen, nicht noch einmal gesendet.
10. **Windows und Android.** Ein Outfit mit beiden Plattformen. Erwartet: Unity
    wechselt, macht ohne zweite Rechteabfrage weiter und wechselt am Ende zurück.
11. **Express** mit einem neuen Outfit. Erwartet: genau ein neuer Avatar bei
    VRChat, seine ID steht beim Outfit.
12. **Kleiner Batch, dann alle 34.** Vorher kommen bis zu 34 Rückfragen, danach
    läuft er allein. Die `TIME`-Zeilen zeigen, wo die Zeit bleibt.

Ein fehlender Builder lässt sich kaum absichtlich herbeiführen. Dieser Fall ist
nur gelesen und in den Tests der Regeln enthalten.

**Zurückmelden:** bei Fehlern den Text aus der Console und die letzten Zeilen des
Protokolls (Knopf **Log**). Darin stehen Avatarnamen und Blueprint-IDs, es gehört
also nicht ins Repository und nicht in ein öffentliches Issue.

## Zurück auf den alten Stand

Zuerst den Pluginordner in Unity löschen, dann das alte Paket importieren. Ein
Import löscht nichts, und mit den neuen Dateien daneben kompiliert der alte Stand
nicht (nachgeprüft: 8 Fehler, ohne sie keiner). Die Einstellungen liegen in
`ProjectSettings/` und bleiben erhalten.

## Offen

- Bei einem Fehler des SDK oder des Netzes fragt der Batch, ob er weitermachen
  soll, und wartet. Über Nacht bliebe er dort stehen. *Nachtrag: Dafür gibt es
  jetzt die Einstellung „Go on after errors", siehe
  `2026-12-31-erster-unity-test-v4.md`.*
- Echte Uploads aus der neuen Ansicht. Erst wenn Punkt 2 und 3 des Testplans in
  Ordnung sind.
- Upload-Zeit: wartet auf die ersten `TIME`-Zeilen.
- Paket für den Creator Companion (`com.shirotools.outfit-batch-uploader`): Die
  Assembly ist die Vorarbeit dafür, mehr ist noch nicht gemacht.
- Express ist noch kein `UploadRun`. Bei „Express all" ist ein Script Reload
  zwischen zwei Outfits nicht abgesichert.
- Alles Weitere: `PROJECT_STATE.md`, „Bekannte offene Punkte".

## Geändert

- **Neu:** `Editor/Core/` (14 Dateien), `Editor/Studio/` (8 C#-Dateien und
  `Studio.uss`), `Editor/OutfitBatchRun.cs`, `Editor/OutfitStudioHost.cs`,
  `Editor/OutfitStudioChecks.cs`, `Editor/ShiroTools.OutfitBatchUploader.Editor.asmdef`,
  `Tests~/`, `tools/compile-check.py`, `tools/run-tests.py`, `tools/view-check.py`,
  `project-memory/design/EVALUATION.md` mit zwei Bildern.
- **Geändert:** `OutfitBatchUploader`, `SdkCompat`, `OutfitNewSetup`,
  `OutfitDryRun`, `OutfitTiming`, `OutfitBatchSetupGate`, `OutfitContacts`,
  `OutfitVariants`, `OutfitApiTools`, `OutfitTextureOptimizer`,
  `OutfitOnboarding` (alle in `Editor/`), `tools/build-unitypackage.py`,
  `CHANGELOG.md`, `CONTRIBUTING.md`, `PROJECT_STATE.md`, sechs Wiki-Seiten,
  `ARCHITECTURE_MAP.md`, `SDK_NOTES.md`.
- **Gelöscht oder umbenannt:** nichts. Keine GUID hat sich geändert.
