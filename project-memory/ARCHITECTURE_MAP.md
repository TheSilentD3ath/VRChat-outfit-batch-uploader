# Architekturkarte

## Die vier Schichten

| Ordner | Aufgabe | Kennt | Geprüft mit |
| --- | --- | --- | --- |
| `Editor/Core/` | Regeln: Was ist ein Lauf, was gilt als hochgeladen, welcher Status zählt, alle Texte | nichts von Unity oder SDK | `tools/run-tests.py` |
| `Editor/Studio/` | Neue Oberfläche (UI Toolkit): zeichnet einen `StudioState`, reicht Wünsche weiter | `UnityEngine.UIElements` und Core, **kein** `UnityEditor`, kein SDK | `tools/view-check.py` |
| `Editor/*.cs` | Fenster, klassische Ansicht, Szene, Persistenz | alles | `tools/compile-check.py`, Unity |
| `Editor/SdkCompat.cs` | Einziger Zugang zu SDK- und Unity-Interna | SDK per Name | `tools/compile-check.py`, Unity |

Alles unter `Editor/` ist eine Assembly, `ShiroTools.OutfitBatchUploader.Editor`.
Core und Studio sind Ordner, keine eigenen Assemblies. Dass sie nichts Fremdes
benutzen, zeigen die Prüfungen: Sie übersetzen diese Ordner ohne Unity.

## Kernaufteilung

- `Editor/OutfitBatchUploader.cs`: Hauptfenster, klassische Ansicht und
  Aktivierung eines Outfits (`ActivateOutfit`).
- `Editor/OutfitBatchRun.cs`: Batch-Ablauf. Verbindet `Core/UploadRunner.cs` mit
  Unity und SDK (`SdkUploadBackend`), nimmt einen Lauf nach einem Script Reload
  wieder auf, wechselt die Plattform und meldet das Ergebnis.
- `Editor/OutfitStudioHost.cs`: Gegenstück der neuen Oberfläche. Beschreibt die
  Daten des Fensters als `StudioState` und führt `IStudioActions` mit denselben
  Funktionen aus wie die klassische Ansicht. Hier wird nichts hochgeladen,
  Uploads sind simuliert.
- `Editor/OutfitStudioChecks.cs`: Prüfungen des SDK aus der neuen Oberfläche,
  Korrekturen, und woran das Tool merkt, dass ein Ergebnis veraltet ist.
- `Editor/OutfitProjectData.cs`: projektbezogene Persistenz und Migration aus
  älteren EditorPrefs-Daten.
- `Editor/AvatarVersionManager.cs`: Basis-Versionsnummern je Blueprint-ID in
  `ProjectSettings/ShiroOutfit_versions.json`. Schreibt über
  `OutfitProjectData.WriteAtomically`.
- `Editor/OutfitNewSetup.cs`: Express-/Advanced-Erstanlage neuer Outfits.
- `Editor/OutfitBatchSetupGate.cs`: geführte Vorbereitung neuer Outfits vor
  einem Batch.
- `Editor/OutfitItems.cs`: outfitspezifische Auswahl von Zubehör-Objekten.
- `Editor/OutfitFaceEmo.cs`: outfitspezifischer Capture-/Tag-Swap für FaceEmo.
- `Editor/OutfitOnboarding.cs`: Erststart-Karte für neue Nutzer (vier Schritte,
  die den Szenenzustand lesen und sich selbst abhaken; legt auf Wunsch die
  leeren Outfits-/Items-Objekte an) und einmalige Kontext-Tipps (`DrawTip`).
  Zustand je Rechner in EditorPrefs `ShiroOutfitUploader_Onboarding`.
- `Editor/OutfitVariants.cs`: Outfit-Varianten. Eine Variante ist ein normaler
  `OutfitData`-Datensatz mit `baseOutfit`/`variantName`, Name
  `"<Basis> – <Variante>"`, und ein `OutfitEntry` mit demselben `Go` wie die
  Basis. Eigen: Items, Blueprint-ID, Batch, Upload-Historie. Von der Basis:
  Blendshapes (geteilte Dictionary-Instanz), FaceEmo (`SettingsName`),
  Plattformen (`SyncVariantPlatforms`). **Regel:** Wer über `_outfits`
  iteriert und dabei GameObjects schaltet, vergleicht `Go`, nicht Einträge.
- `Editor/OutfitTextureOptimizer.cs`: Textursammlung, VRAM-Schätzung und
  Importer-Optimierung.
- `Editor/OutfitContacts.cs`: Budgetauswertung für Contacts, Lights und
  Parameter.
- `Editor/OutfitDryRun.cs`: die eigenen Prüfungen des Tools (`CheckOutfit`,
  `CheckAvatar`), der Dry Run und das Upload-Log. Beide Ansichten benutzen
  dieselben Prüfungen.
- `Editor/OutfitApiTools.cs`: Avatarliste, Thumbnail-Update und
  Einstellungs-Export/Import über die VRChat-API. Die Liste kommt über das
  öffentliche `VRCApi.Get<List<VRCAvatar>>("avatars", …)` und wird auf Avatare
  des angemeldeten Kontos gefiltert (`AuthorId`).
- `Editor/OutfitTiming.cs`: Zeitmessung des Batches. Pro Upload eine
  `TIME`-Zeile im Upload-Log, am Batch-Ende eine Zusammenfassung. Bau- und
  Upload-Dauer kommen aus den öffentlichen Builder-Ereignissen des SDK
  (`OnSdkBuildStart/Finish`, `OnSdkUploadStart/Finish`); die Summen liegen als
  JSON im SessionState und überleben so den Plattformwechsel. Messen darf
  einen Upload nie abbrechen — alles dort fängt seine Ausnahmen selbst.
- `Editor/SdkCompat.cs`: Builder bei geschlossenem SDK-Fenster, Anmeldung,
  Rechteabfrage, Prüfungen samt Leistungswerten, ausgelieferte Datei. Einziger
  Anlaufpunkt für Reflection in VRChat-SDK- und Unity-Interna. Lookups sind
  gecacht, fehlende Typen und Methoden warnen einmalig und deaktivieren nur das
  betroffene Feature. **Regel:** Als Typ (`typeof`, Variablentyp) dürfen nur
  öffentliche SDK-Typen stehen (`VRCSdkControlPanel`, `VRCApi`, `VRCAvatar` …).
  Alles andere wird über `FindType` per Name gesucht — ein `typeof` auf eine
  SDK-Interna-Klasse lässt bei einem SDK-Update das gesamte Plugin nicht mehr
  kompilieren. Wie sich das SDK verhält, steht in `SDK_NOTES.md`.

### `Editor/Core/`

- `UploadRun.cs`, `UploadPlanner.cs`, `UploadRunner.cs`: ein Lauf als Daten,
  seine Reihenfolge, seine Schritte. Alles, was Unity oder das SDK berührt,
  steckt hinter `IUploadBackend`. `SimulatedUpload.cs` ist das zweite Backend.
  `Unattended` sagt dem Lauf, dass niemand davor sitzt: Er fragt nach einem Fehler
  nicht und wartet eine Störung vor dem Bauen ab.
- `UploadVerdict.cs`: wie ein Upload ausging. „Hochgeladen" nur, wenn VRChat
  eine neue Datei ausliefert.
- `Checks.cs`: Prüfergebnisse je Outfit und Plattform und ob sie noch gelten.
  `SdkMessages.cs`: kurze Titel für die Meldungen des SDK und was seine
  Korrekturen verändern. `Performance.cs`: was einen Rang drückt.
- `WorkspaceStatus.cs`: der eine Status, den Sharky zeigt.
- `Texts.cs`, `StudioTexts.cs`: alle Texte, Englisch und Deutsch nebeneinander.
  Das Upload-Log und die klassische Ansicht bleiben Englisch.
- `Cutout.cs`, `OutfitSearch.cs`, `VersionStamp.cs`: Vorschaubilder freistellen,
  Suche, Version in der Beschreibung.

### `Editor/Studio/`

- `StudioState.cs`: was die Oberfläche zeigt (`StudioState`, `StudioOutfit`),
  wo die Person gerade ist (`StudioUi`, übersteht Reloads) und was sie auslösen
  kann (`IStudioActions`).
- `StudioView.cs` (Kopf und Aufteilung), `OutfitList.cs`, `DetailPanel.cs`,
  `BatchPanels.cs`, `Sharky.cs`, `Drawing.cs` (Formen und Zeichen), `Kit.cs`
  (kleine Bausteine), `Studio.uss` (Farben, Abstände, Zustände).

## Zustands- und Datenfluss

Avatar- und Outfitzustand wird projektbezogen unter `ProjectSettings`
gespeichert. Globale Bedienvorgaben bleiben in EditorPrefs. Batch- und
Express-Abläufe müssen Domain Reloads und Plattformwechsel überleben. Der
aktive Outfitzustand steuert Tags, Blueprint-ID, Blendshapes, Items und
FaceEmo gemeinsam; Erweiterungen dürfen diese Schritte nicht getrennt und
widersprüchlich nachbauen.

**Ein Lauf, eine Liste, ein Speicher.** Beide Ansichten arbeiten auf `_outfits`,
`_run` und `OutfitProjectData`. Der Lauf (`UploadRun`) wird nach jedem Schritt
als JSON im SessionState gespeichert und nach einem Reload dort fortgesetzt. Was
beim Senden unterbrochen wurde, wird auf VRChat nachgesehen und nie von selbst
wiederholt. Felder, die einen laufenden Vorgang beschreiben, sind
`[NonSerialized]`: Unity trägt sonst auch private Felder über einen Reload, der
Vorgang dahinter ist dann aber weg.

**Die neue Oberfläche hat keinen eigenen Zustand.** Jede Änderung setzt
`_studioStale`. `OnInspectorUpdate` baut dann höchstens zehnmal pro Sekunde einen
neuen `StudioState`, und nur Teile, die sich sichtbar unterscheiden, werden
ersetzt. Auslöser sind:

| Ereignis | Folge |
| --- | --- |
| `ObjectChangeEvents`, Undo, importierte Assets, andere Zahl von Teilen | Prüfergebnisse gelten als veraltet, eigene Prüfungen laufen neu |
| Hierarchie geändert | Outfit-Liste folgt der Szene |
| Schritt im Lauf, Fortschritt des SDK | Leiste unten, Karten, Sharky |
| Anderer Avatar | Auswahl, Suche, Eingaben, Ergebnisse beginnen neu |
| Plattformwechsel | ist ein Script Reload; Ergebnisse gelten je Plattform |

**Invariante:** Die Blueprint-ID am `PipelineManager` entspricht nach
`ActivateOutfit` immer dem aktiven Eintrag — dessen ID, oder leer, wenn er
noch keine hat. Eine stehengebliebene fremde ID lässt einen Upload aus dem
SDK-Fenster den falschen Avatar überschreiben. Wer die ID am Avatar nur lesen
will (Base Version), nimmt `GetMainBlueprintId()`; das weicht bei leerer ID auf
ein hochgeladenes Outfit aus.

## Externe Grenzen

VRChat SDK, VRCFury, FaceEmo und Modular Avatar sind externe Systeme. Optionale
Integrationen dürfen keine harte Compile-Abhängigkeit erzeugen, sofern das
bestehende Feature ausdrücklich reflektiv und optional gestaltet ist.

Neue Reflection auf SDK- oder Unity-Interna gehört nach `SdkCompat.cs` und nicht
in die aufrufende Datei. Drei Ausnahmen gehören eng zum Fachcode und rufen
nichts auf, sie lesen nur Felder: Kontakte (`OutfitContacts.cs`), der
Einrichtungsstand am Avatar (`OutfitNewSetup.cs`) und VRChats Begründung in einer
Fehlermeldung (`Core/UploadVerdict.cs`).

## Prüfen ohne Unity

- `tools/compile-check.py` übersetzt das Tool mit Unitys Compiler gegen die
  echten Assemblies von Unity und SDK.
- `tools/run-tests.py` führt `Tests~/` aus: die Regeln aus `Editor/Core`.
- `tools/view-check.py` lässt den echten Code aus `Editor/Studio` auf einem
  Nachbau der benutzten UI-Toolkit-Klassen laufen (`Tests~/View`). Chromium
  übernimmt Layout und Zeichnung. Das ersetzt keinen Blick in Unity.

Ordner mit `~` am Ende ignoriert Unity. Deshalb darf das Repo als Ganzes unter
`Assets/` liegen.
