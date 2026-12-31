# VRChat-SDK: was das Tool davon benutzt

Stand: 31. Dezember 2026. Aus den SDK-Paketen selbst gelesen, nicht aus der
Erinnerung: `com.vrchat.base` und `com.vrchat.avatars` in den Versionen 3.3.0,
3.4.0, 3.5.0, 3.6.0, 3.7.0, 3.7.6 (nur base) und alle zwölf stabilen von 3.8.0
bis 3.10.7. Gegen diese zwölf kompiliert das Tool mit `tools/compile-check.py`
ohne Fehler und Warnungen. In Unity ausgeführt ist davon nichts, solange es hier
nicht dabeisteht.

## Assemblies

Seit 3.3.0 unverändert, jeweils als Assembly Definition im Quelltext:

| Assembly | Paket | Plattform |
| --- | --- | --- |
| `VRC.SDKBase` | base | alle |
| `VRC.SDKBase.Editor` | base | Editor |
| `VRC.SDK3A` | avatars | alle |
| `VRC.SDK3A.Editor` | avatars | Editor |

`VRC.SDK3A.Editor` referenziert selbst `VRC.SDK3A`, `VRC.SDKBase.Editor`,
`VRC.SDKBase`, `VRC.Enums.Validation.Performance` und `UniTask`. VRChats Doku
nennt für fremde Pakete nur die beiden Editor-Assemblies; in 3.8.1-beta.1
reichte das nicht (ein Parametertyp lag in `VRC.SDK3A`, Fremd-Tools brachen mit
CS0012). Deshalb alle vier referenzieren.

Die vorkompilierten DLLs (`VRCCore-Editor.dll`, `VRCSDKBase.dll`,
`VRCSDK3A.dll`, `VRC.SDK3.Dynamics.*.dll` …) sind in 3.10.6 alle als „auto
referenced" markiert. Eine eigene Assembly mit `overrideReferences: false`
bekommt sie ohne Eintrag.

## Wo die benutzten Typen liegen (3.10.6)

| Typ | Namespace | Liegt in |
| --- | --- | --- |
| `VRCSdkControlPanel` | (global) | `VRC.SDKBase.Editor` |
| `IVRCSdkBuilderApi` | `VRC.SDKBase.Editor` | `VRC.SDKBase.Editor` |
| `IVRCSdkAvatarBuilderApi` | `VRC.SDK3A.Editor` | `VRC.SDK3A.Editor` |
| `VRCApi`, `VRCAvatar` | `VRC.SDKBase.Editor.Api` | `VRC.SDKBase.Editor` |
| `VRCCopyrightAgreement` | `VRC.SDKBase` | `VRC.SDKBase.Editor` |
| `PipelineManager`, `APIUser` | `VRC.Core` | `VRCCore-Editor.dll` |
| `VRCAvatarDescriptor`, `VRCExpressionParameters` | `VRC.SDK3.Avatars.*` | `VRCSDK3A.dll` |
| Contacts | `VRC.SDK3.Dynamics.Contact.*` | `VRC.SDK3.Dynamics.Contact.dll` |

Das erklärt den CS0246 vom ersten Unity-Test: `VRCCopyrightAgreement` liegt im
Namespace `VRC.SDKBase`, nicht in `VRC.Core` oder `…Editor.Api`.

## Signaturen und Versionsgrenzen

- `Task BuildAndUpload(GameObject target, VRCAvatar avatar, string thumbnailPath = null, CancellationToken cancellationToken = default)`
  — unverändert seit 3.3.0. Ab 3.8.0 zusätzlich `BuildAndUploadMultiPlatform`,
  ab 3.8.1 Varianten mit `List<PerPlatformOverrides.Option>`.
- `Task<string> Build(GameObject target)` — seit 3.3.0; liefert den Bundle-Pfad.
- `VRCApi`: `GetAvatar`, `UpdateAvatarInfo`, `UpdateAvatarImage`,
  `UpdateAvatarBundle`, `CreateNewAvatar` seit 3.3.0; ab 3.9.0 dazu
  `CreateAvatarRecord`, `DeleteAvatar`, `GetAvatarStyles`. Signatur in 3.10.6
  (über die Versionen nicht verglichen):
  `UpdateAvatarImage(string id, VRCAvatar data, string pathToImage, Action<string, float> onProgress = null, CancellationToken cancellationToken = default)`.
- `VRCCopyrightAgreement`: in 3.8.0 `internal`, **ab 3.8.1** `public static`
  mit dem öffentlichen `CheckCopyrightAgreement` (siehe „Rechteabfrage"). In
  3.7.6 kommt der Name in beiden Paketen weder im Quelltext noch in einer DLL
  vor. Das veröffentlichte Tool v3.3.0 mit `typeof(VRCCopyrightAgreement)`
  kompiliert deshalb erst ab 3.8.1 (nachgeprüft: 3.8.0 bricht mit CS0122 ab, 3.8.1
  geht).
- `IVRCSdkBuilderApi` hat in 3.10.6 öffentliche Ereignisse `OnSdkBuildStart/Progress/
  Finish/Success/Error`, `OnSdkUploadStart/Progress/Finish/Success/Error` sowie
  `BuildState`, `UploadState`, `CancelUpload()`.

**Folgerung Mindestversion:** `com.vrchat.avatars >= 3.8.0`. Alle Namen, die
`SdkCompat.cs` per Reflection sucht, gibt es in allen zwölf Versionen von 3.8.0
bis 3.10.7. Einzige Ausnahme ist `CheckCopyrightAgreement` in 3.8.0, dort fragt das
SDK erst beim Hochladen. Wirklich ausgeführt ist das Tool nur auf der Version
des Nutzers: **3.10.6** mit Unity 2022.3.22f1 (Testpakete `a9d3ce4`, 13.11., und
`4e7a6e2`, 31.12.).

## Builder und SDK-Fenster

- `VRCSdkControlPanel.TryGetBuilder` braucht **irgendeine** Instanz von
  `VRCSdkControlPanel`, kein sichtbares Fenster. Die Builder entstehen beim
  ersten Aufruf. Ohne Instanz schreibt jeder Aufruf einen Fehler in die Console,
  deshalb sieht `SdkCompat.TryGetBuilder` vorher nach.
- Der Konstruktor setzt `VRCSdkControlPanel.window = this`. `CreateGUI` läuft
  erst, wenn Unity das Fenster zeigt. Bauen und Hochladen benutzen kein
  Bedienelement des Fensters (gelesen in 3.8.0 und 3.10.6).
- `EditorWindow.GetWindow` übernimmt eine vorhandene, nicht gezeigte Instanz.
  Öffnet der Nutzer das Fenster über das Menü, wird also genau die versteckte
  Instanz sichtbar. Es gibt nie zwei.
- **Folgerung:** Während eines Laufs hält `SdkCompat.HoldPanel()` bei
  geschlossenem Fenster eine Instanz, die nie gezeigt wird. Ein Fenster des
  Nutzers bleibt unberührt. Vor einem Script Reload wird die Instanz verworfen.
- Ohne eigenes `CancellationToken` hängt ein Upload am Fenster und an der Szene:
  Wird eins von beiden geschlossen, bricht das SDK ihn ab und kehrt ohne Fehler
  zurück. Das Tool übergibt deshalb immer ein eigenes.
- Das sichtbare Fenster leert `pipelineManager.blueprintId`, wenn VRChat den
  Avatar nicht kennt oder er einem anderen Konto gehört.

## Anmeldung

Das SDK lädt die gespeicherte Anmeldung erst, wenn sein Fenster gezeigt wird.
`SdkCompat.RestoreLoginAsync` geht denselben Weg ohne Fenster:
`API.SetOnlineMode`, `ConfigManager.RemoteConfig.Init`, `ApiCredentials.Load`,
`APIUser.InitialFetchCurrentUser`. Die Anmeldedaten bleiben im SDK. Nur für das
allererste Anmelden braucht es das Fenster.

`InitialFetchCurrentUser` nennt im Fehlerfall einen `Code`: **0** heißt, dass es
keine Antwort gab, **401**, dass VRChat die Anmeldung nicht annimmt. `RemoteConfig.
Init` lädt nur, solange noch nichts geladen ist, und lässt sich deshalb
gefahrlos wiederholen.

## Wenn VRChat nicht antwortet

Gelesen in den Quelltexten und DLLs, noch nie bei einer echten Störung gesehen:

| Fehler des SDK | Bedeutung | Fürs Tool |
| --- | --- | --- |
| `TaskCanceledException` | Zeitgrenze überschritten | Störung |
| `HttpRequestException` | keine Verbindung; der Grund steht in der `InnerException` | Störung |
| `RequestFailedException` | Antwort ohne JSON, Feld `StatusCode`. `Message` enthält die Adresse samt Avatar-ID und wird nicht angezeigt | Störung bei 408, 429 und ab 500 |
| `ApiErrorException` | Antwort mit JSON, Felder `StatusCode` und `ErrorMessage` | ebenso, sonst endgültig |
| `ApiModeratedException` | 422, VRChat lehnt den Inhalt ab | endgültig |

Eine Störung gibt es für das Tool nur, solange noch nichts gesendet ist. Danach
zählt allein, welche Datei VRChat ausliefert.

## Rechteabfrage

- Das SDK fragt **einmal pro Avatar und Editor-Sitzung**. Gemerkt wird das auf
  dem Server und im SessionState
  (`VRCSdkControlPanel.CopyrightAgreement.ContentList`).
- Hat das Fenster schon Bedienelemente (`builder-panel`/`section-3`), erscheint
  die Frage darin. Sonst kommt ein Unity-Dialog. Der Text nennt den Avatar in
  beiden Fällen nicht, deshalb zeigt das Tool vorher, um welches Outfit es geht.
- `CheckCopyrightAgreement` ist seit 3.8.1 öffentlich. Es braucht einen
  `PipelineManager` mit ID, das Tool nimmt dafür ein vorübergehendes,
  unsichtbares Objekt.
- **Regel aus `AGENTS.md`:** Das Tool beantwortet die Frage nie. Ein Nein führt
  nie zu einem Upload.

## Was „Erfolg" beim SDK heißt

Das SDK meldet auch dann Erfolg, wenn nichts Neues angekommen ist:

- Läuft beim Senden eine Zeitgrenze von 30 Sekunden ab, wird der Fehler
  verschluckt, und `BuildAndUpload` kehrt normal zurück.
- Scheitert ein später Schritt des Hochladens, bleibt die alte Datei. Das
  Erfolgsereignis kommt trotzdem.
- Im Dry-Run-Zustand des SDK kehrt der Aufruf still zurück.
- Ein Abbruch ist eine gewöhnliche `UploadException("Request Cancelled")` mit
  innerer `TaskCanceledException`.

**Folgerung:** Zeuge ist VRChat. Das Tool liest vor und nach dem Upload, welche
Datei der Avatar für die Plattform ausliefert
(`GetLatestAssetUrlForCurrentPlatform`). Nur eine neue Datei heißt
„hochgeladen". Lässt sich das nicht klären, heißt es „nicht bestätigt" und wird
nie von selbst wiederholt. `VRCApi.GetAvatar` antwortet ohne
`forceRefresh: true` möglicherweise aus dem Zwischenspeicher des SDK.

`ApiErrorException.ErrorMessage` enthält VRChats Begründung, `Message` nennt nur
den Typ.

## Prüfungen des SDK

- `BuilderException("Avatar validation failed")` nennt keinen Grund. Die Gründe
  stehen nur in privaten Dictionaries des Fensters (`GUIErrors`, `GUIWarnings`,
  `GUIInfos`, `GUILinks`, `GUIStats`). Daher kamen die Fehler ohne Erklärung im
  34er-Batch vom 26.09.
- Meshes, Materialien, Texturen, Audio, Stationen und verbotene Komponenten prüft
  das SDK ohne alles, was mit `EditorOnly` markiert ist, also nur für das
  aktive Outfit. **Zwölf Prüfungen sehen dagegen den ganzen Avatar**, auch
  Ausgeschaltetes und `EditorOnly` (gelesen in 3.10.6): mehrere Pipeline Manager,
  DynamicBones, Unity-Constraints (zwei Texte), Head Chop, globale Collider, zwei
  zur Reihenfolge von PhysBones und vier zu Partikeln und Trails. Eine solche
  Meldung steht bei jedem Outfit und ist mit einer Korrektur überall weg. Die
  Ansicht sagt das dazu.
- Werkzeuge, die beim Bauen eingreifen (VRCFury, Modular Avatar), sind bei der
  Prüfung noch nicht gelaufen.
- 20 Prüfungen bieten eine Korrektur an. Einige entfernen oder wandeln
  Komponenten um, ändern Import-Einstellungen gemeinsam benutzter Dateien oder
  haben kein Undo. Welche was tut, steht in `Editor/Core/SdkMessages.cs`. Eine
  unbekannte Prüfung behält den Text des SDK und den Hinweis, dass der Umfang
  ihrer Korrektur unbekannt ist.
- **Globale Collider** (seit 3.10.4): höchstens vier pro Avatar, sonst kein Upload.
  Gezählt werden alle `VRCPhysBoneColliderBase` mit eingeschalteter Global
  Collision. Eine eigene Korrektur bietet das SDK dafür nicht an.
- Die 44 bekannten Meldungen gibt es wörtlich in 3.10.6 und 3.10.7. In 3.8.0
  fehlen acht, das schadet nicht.

## Leistungswerte

Die Schnittstelle ist öffentlich und in 3.8.0, 3.10.6 und 3.10.7 gleich, bis auf
zusätzliche Kategorien. Alles unterhalb eines Objekts mit dem Tag `EditorOnly`
zählt nicht mit. Der Gesamtrang ist der schlechteste Einzelrang. Gruppen von
Constraints frischt erst die Prüfung des SDK auf, deshalb wird direkt danach
gemessen.

Die Felder von `AvatarPerformanceStats` und `AvatarPerformanceStatsLevel` heißen
wie die Kategorien. Werte, die erst spätere SDKs kennen (in 3.10.6 etwa Raycasts
und Face Tracking), liest das Tool deshalb über den Namen. Bei den Bounds hat jede
Seite ihre eigene Grenze, die schlechteste entscheidet. Partikel-Trails und
-Kollision sind Schalter: ab Medium erlaubt, auf dem Handy erst bei Poor.

## Neue Avatare (3.10.6)

- `ReserveAvatarId` legt den Eintrag auf VRChat an und schreibt die ID an den
  Avatar. Scheitert der Bau oder wird die Rechtefrage verneint, löscht das SDK
  beides wieder.
- Scheitert erst das **Hochladen**, bleiben ein leerer Eintrag und seine ID
  zurück. Ein zweiter Versuch gilt dann als Aktualisierung und setzt kein
  Vorschaubild. Verlässlich weiterverwenden lässt sich der Eintrag nicht.
- `CreateNewAvatar` kehrt ohne Fehler zurück, wenn eine Datei-Adresse leer ist.
  Das SDK meldet auch dann Erfolg.
- **Folgerung:** Express entscheidet nach der Antwort von VRChat, ob es den
  neuen Avatar gibt, und legt nach einem Script Reload keinen zweiten an.

## Befund: `VRCApi.GetAvatars` gibt es nicht

In keiner der geprüften Versionen. `SdkCompat.GetAvatarsMethod` findet daher
nichts, und **„☁ IDs" sowie der ▾-Auswahlknopf können mit keinem SDK seit 3.3.0
funktionieren** — sie enden mit „This SDK version has no VRCApi.GetAvatars".
Der Onboarding-Text (Schritt 4) und `PROJECT_STATE.md` verweisen seit dem
13.11. auf ▾; das ist bis zu einer Reparatur falsch.

**Repariert am 13.11.** über den ersten der beiden Wege unten (Laufzeittest
beim Nutzer noch offen). `VRCApi.Get<T>` hat in 3.8.0 dieselbe Signatur wie in
3.10.6 und ist mit `[PublicAPI]` markiert; das SDK ruft es selbst mit einem
Listentyp auf (`Get<List<VRCAvatarStyle>>("avatarStyles")`). Die
Parameternamen `user`, `me`, `releaseStatus`, `offset` stehen als Zeichenketten
in `VRCCore-Editor.dll`. Zusätzlich filtert das Tool auf
`AuthorId == APIUser.CurrentUser?.id` — genau der Vergleich, den das SDK
selbst für die Eigentumsprüfung benutzt.

Zwei Wege, die Liste zu holen:
- `VRCApi.Get<T>(string requestUrl, Dictionary<string, string> queryParams = null, bool forceRefresh = false, bool allowRetry = false, CancellationToken cancellationToken = default)`
  ist in 3.10.6 öffentlich; mit `T = List<VRCAvatar>` und dem Endpunkt
  `avatars` (Parameter `user=me`, `releaseStatus=all`, `n`, `offset`) käme
  direkt der Typ zurück, den das Tool schon verwendet. Über die Versionen noch
  nicht verglichen.
- `ApiAvatar.FetchList(…)` aus `VRCCore-Editor.dll` benutzt das SDK selbst im
  Content Manager, in allen geprüften Versionen. Callback-API, liefert
  `ApiAvatar` statt `VRCAvatar`.

## Multi-Platform des SDK ersetzt unsere Queue nicht

`BuildAndUploadMultiPlatform` nimmt die im SDK-Fenster gewählten Plattformen,
baut Windows zuerst, wechselt die Plattform und **kehrt beim Wechsel zurück**;
den Rest erledigt das SDK nach dem Domain Reload selbst. Für einen Avatar ist
das bequem. Für einen Batch würde es pro Outfit die Plattform wechseln. Unsere
Queue wechselt einmal pro Plattform für alle Outfits und bleibt deshalb die
bessere Lösung.

## Für die Upload-Zeit interessant

Bauen und Hochladen sind getrennt aufrufbar (`Build` liefert den Bundle-Pfad,
`VRCApi.UpdateAvatarBundle` lädt ihn hoch), und die Ereignisse oben erlauben,
Bau- und Upload-Dauer getrennt zu messen. Erst messen, wie sich die rund 2:36
pro Outfit aufteilen; davon hängt ab, ob sich ein Upload im Hintergrund während
des nächsten Builds lohnt. Ob das SDK das verträgt, ist ungeprüft.

## Eigene Assembly und Paket

`Editor/ShiroTools.OutfitBatchUploader.Editor.asmdef` (seit `6abfba9`)
referenziert genau die vier Assemblies aus der Tabelle oben, mit
`overrideReferences: false` und `autoReferenced: false`. Unity übersetzt das
Tool damit getrennt vom Rest des Projekts.

Das VCC-Paket steht noch aus: `com.shirotools.outfit-batch-uploader` (vom Nutzer
bestätigt), `vpmDependencies: { "com.vrchat.avatars": ">=3.8.0" }`, Unity 2022.3.

## So lässt es sich wiederholen

- Liste: `https://packages.vrchat.com/official?download`. Der Server verlangt
  einen User-Agent; ein generischer Client-Name genügt.
- Zips: `https://github.com/vrchat/packages/releases/download/<Version>/com.vrchat.<base|avatars>-<Version>.zip`,
  SHA-256 steht in der Liste (`zipSHA256`). Der Nutzer hat das Lesen von
  `vrchat/packages` am 13.11. ausdrücklich erlaubt.
- Zum Nachschlagen die Zips nicht entpacken, nur lesen (`.asmdef`, `.cs`,
  `.dll.meta`). Für `tools/compile-check.py --packages` müssen beide Pakete einer
  Version entpackt sein, außerhalb des Repos und samt ihren DLLs.
