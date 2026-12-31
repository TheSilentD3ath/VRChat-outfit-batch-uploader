# Handoff: v4 – erster Test in Unity, „Go on after errors"

Datum: 31. Dezember 2026
Branch: `claude/youthful-gates-udtpmv`, Commits `bd15bf3` bis `545c95c`

## Anlass

1. Der Nutzer hat das Testpaket `4e7a6e2` in sein Projekt importiert und die
   neue Ansicht dreieinhalb Minuten lang auf Video benutzt. Dazu kamen zehn
   Protokolle der Hilfsprozesse von Unity aus derselben Zeit. Worte waren nicht
   dabei, die Tonspur ist stumm.
2. Der Nutzer möchte, dass ein Batch nach einem Fehler ohne Rückfrage weiterläuft.

Aufnahme und Protokolle enthalten Namen von Outfits und Pfade des Nutzers. Sie
gehören nicht ins Repository, hier stehen nur die Befunde.

## In Kürze

- **Der erste Meilenstein des Briefs ist in Unity gezeigt**, mit simuliertem Upload:
  Outfit wählen, prüfen, Problem finden, beheben, erneut prüfen, Batch durchsehen.
- **Die Prüfung hat dort einen Fehler gefunden, der jeden Upload des Batches
  verhindert hätte.** Er war nach einer Änderung im Inspector weg.
- Ein Absturz und drei Fehler im Aufbau der Ansicht sind behoben. Zwei
  Verbesserungen kamen dazu.
- **Neue Einstellung „Go on after errors"**, ab Werk aus.
- **Die Änderungen aus diesem Handoff liefen noch nicht in Unity.** Ein echter
  Upload über den neuen Ablauf ist weiterhin nirgends belegt.

## In Unity beobachtet

Paket `4e7a6e2`, Unity 2022.3.22f1, SDK 3.10.6, Windows, dunkler Skin, Englisch,
breites Fenster, ein echtes Projekt mit 46 Outfits.

| Gesehen | Damit belegt |
| --- | --- |
| Das Fenster öffnet sich, die Gestaltung ist da | Paket kompiliert, die Stilvorlage wird unter Windows gefunden |
| Galerie mit Vorschaubildern, Hintergrund meist sauber entfernt | Kopieren und Freistellen der Bilder |
| Prüfungen von mehreren Outfits, jede etwa 3 bis 4 Sekunden | Die Prüfungen des SDK laufen auch aus der neuen Ansicht |
| Ein Klick auf Sharky führt zum Problem, **Select object** markiert das Objekt | Verbindung zur Szene |
| Änderung im Inspector: Ergebnisse gelten sofort als veraltet | Erkennen von Änderungen |
| **Review batch** sperrt den Start, bis das Problem behoben ist | Regeln der Durchsicht |
| Simulation bis „Upload complete", danach eine neue Variante | Ablauf und Speichern |

**Nicht zu sehen:** echter Upload, Rechteabfrage, Kaltstart, Script Reload,
Deutsch, heller Skin, schmales Fenster, Bedienung nur mit der Tastatur. Ein
SDK-Fenster kommt in der Aufnahme nicht vor. Ob es als verdeckter Reiter offen
war, lässt sich nicht erkennen.

## Befunde und Korrekturen

| Befund | Ursache | Jetzt |
| --- | --- | --- |
| `DivideByZeroException` in Unitys Statuszeile, dem Outfit fehlt das Bild | `Cutout.cs`: Hinter einer höchstens vier Pixel tiefen Lücke ging der Hintergrund weiter. Ein Randpunkt hatte dann nur Nachbarn in seiner eigenen Farbe | Der Hintergrund hinter der Lücke wird mit entfernt. 400 Zufallsbilder laufen im Test durch |
| Auf schmalen Karten stößt die Zahl der Varianten an den Status | Kein Mindestabstand | Sie rutscht darunter, wenn der Platz fehlt |
| Waagerechter Scrollbalken in **Review batch** | Unity zeigt ihn, sobald irgendetwas übersteht, auch nach links und auch ein leerer Rand | Aus, und die Ränder stimmen wieder |
| Ein langer Variantenname schiebt den Knopf zum Entfernen aus dem Fenster | Der Name gab nicht nach. Nicht im Video, die neue Messung hat es gefunden | „…" und der volle Name im Tooltip |
| Karten mit japanischen Zeichen sind etwas höher | Ersatzschrift mit größerer Zeilenhöhe | Feste Höhe |
| **Performance** bewertet Partikel, Bounds, Rigidbodies und Ähnliches ohne Zahl | Dafür gab es keine eigenen Einträge | Zahl mit Einheit und nächster besserer Grenze |
| Bei „Too many global colliders" bleibt offen, warum es alle Outfits trifft | Zwölf Prüfungen des SDK sehen auch Ausgeschaltetes an, sagen es aber nicht | Ein Satz dazu, deutsch und englisch |

`tools/view-check.py flows` misst jetzt auch, ob sich Texte berühren und ob etwas
aus seiner Scroll-Seite herausragt, nach Unitys eigener Regel. Der alte Stand
fällt dabei durch.

## Was die Protokolle zeigen

- **Vorschaubilder.** Beim ersten Öffnen rechnen vier Hilfsprozesse 35 Bilder.
  Das letzte war nach etwa 47 Sekunden fertig. Danach kommen sie aus Unitys
  Zwischenspeicher.
- **14 Karten ohne Bild.** Bei fünf hatte Unity das Bild gerechnet, es ging durch
  den Absturz verloren. Neun Outfits haben keinen eigenen Prefab, für sie hat
  Unity nichts zu zeichnen.
- **Drei Bilder in Magenta** gehören zu einem Prefab. Alle 66 Shader in den
  Protokollen wurden fehlerfrei übersetzt. Wahrscheinlich fehlt dem Prefab der
  Shader oder das Material. Belegt ist das nicht.
- Keine Zeile stammt von diesem Plugin. Die Fehler darin kommen aus anderen
  Paketen.

## Einstellung „Go on after errors"

Unter **Batch Upload** in der klassischen Ansicht, neben dem Ton am Ende. Ab
Werk aus, dann ist alles wie bisher. Sie lässt sich auch während eines Batches
umstellen. Gespeichert wird sie in EditorPrefs
(`ShiroOutfitUploader_GoOnAfterErrors`).

Eingeschaltet:

- Nach einem Fehler des SDK oder des Netzes kommt ohne Rückfrage das nächste
  Outfit an die Reihe.
- Antwortet VRChat **vor dem Bauen** nicht, wartet der Upload eine Minute und
  beginnt von vorn, höchstens 60-mal. Ohne das Warten würden bei einer kurzen
  Störung alle übrigen Outfits innerhalb von Sekunden scheitern.
- Was schon gesendet wurde, wird nie wiederholt. Lässt es sich nicht klären, steht
  dort „Not confirmed".
- Ein Nein zur Rechteabfrage fragt weiter nach, ob es weitergehen soll. Die
  Abfrage selbst braucht immer den Nutzer.

Unabhängig davon: Kommt ein Batch aus einem Plattformwechsel zurück und VRChat
antwortet nicht, fragt er jede Minute neu. Bisher hieß es dann, man sei nicht
angemeldet.

Windows im Ruhezustand hält jeden Batch an, das ändert die Einstellung nicht. In
der neuen Ansicht gibt es sie noch nicht, dort wird auch noch nichts gesendet. Als
Ende einer Simulation lässt sich „VRChat is away for a moment" ansehen.

## Geprüft

**Außerhalb von Unity**, mit den Skripten in `tools/`:

- Kompiliert gegen alle zwölf stabilen SDK-Versionen von 3.8.0 bis 3.10.7, ohne
  Fehler und Warnungen.
- 91 Tests der Regeln, alle bestanden. Elf davon spielen die neue Einstellung durch,
  zwei stellen den Absturz nach.
- 36 Abläufe der neuen Ansicht mit 235 Erwartungen, alle erfüllt. 8.082 Stellen auf
  Kontrast gemessen, keine zu schwach. Unitys Parser nimmt jede Zeile der
  Stilvorlage an.

**In Unity:** nur die Aufnahme oben, also der Stand davor.

**Angenommen, nicht belegt:** woran das Tool eine Störung erkennt. Die Arten von
Fehlern stammen aus dem Quelltext und den DLLs des SDK (`SDK_NOTES.md`, „Wenn
VRChat nicht antwortet"). Eine echte Störung hat noch niemand damit erlebt.

## Testplan

Der Testplan in `2026-12-31-v4-basis-und-prototyp.md` gilt weiter. Punkt 1 ist
erledigt, Punkt 2 zum Teil: Es fehlen der helle Skin, Deutsch und ein schmales
Fenster. Alles ab Punkt 3 ist offen. Neu dazu:

- **Bilder.** Fünf der Karten mit Kleiderbügel sollten jetzt ein Bild haben, die
  Statuszeile von Unity bleibt ohne Fehler.
- **Performance** eines Outfits mit Partikeln: Hinter jeder Bewertung steht eine
  Zahl.
- **Störung nachstellen**, nach einem normalen Upload in derselben Unity-Sitzung,
  damit die Anmeldung schon steht. „Go on after errors" einschalten, die
  Internetverbindung trennen, **Upload** bei einem unwichtigen Outfit drücken.
  Erwartet: „VRChat does not answer. It is asked again every minute (1 of 60)…".
  Verbindung wieder herstellen. Erwartet: Spätestens nach einer Minute geht es
  weiter. Nicht trennen, während „uploading…" dasteht, sonst kann das Ergebnis
  unklar bleiben. Ohne Anmeldung beginnt der Upload gar nicht erst, dann heißt es
  „Check your internet connection and try again."

## Offen

- **Outfits ohne eigenen Prefab haben kein Bild.** Ein selbst gerechnetes Bild aus
  der Szene würde das lösen, mit den richtigen Materialien und größer. Nur ein
  Vorschlag, nicht begonnen.
- Die Einstellung gehört in die neue Ansicht, sobald sie echte Uploads macht.
- Alles Weitere: `PROJECT_STATE.md`, „Bekannte offene Punkte".

## Geändert

- **Einstellung:** `UploadRunner`, `UploadRun`, `UploadVerdict`, `WorkspaceStatus`,
  `SimulatedUpload`, `Texts`, `StudioTexts` in `Editor/Core`, dazu
  `OutfitBatchRun`, `OutfitBatchUploader`, `OutfitNewSetup`, `SdkCompat`.
- **Korrekturen:** `Cutout`, `Performance`, `SdkMessages` in `Editor/Core`,
  `DetailPanel`, `BatchPanels`, `Kit`, `StudioView` und `Studio.uss` in
  `Editor/Studio`.
- **Prüfungen:** `UploadTests`, `StudioTests`, `View/` in `Tests~`.
- Keine Datei ist neu, gelöscht oder umbenannt. Keine GUID hat sich geändert.
  Neue Werte der gespeicherten Aufzählungen stehen am Ende, ein laufender Batch
  übersteht den Import.
