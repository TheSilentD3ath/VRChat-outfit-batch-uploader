// ============================================================
//  VRC Outfit Batch Uploader — texts of the new view
//  (Editor/Core: no Unity types, tested outside Unity)
// ============================================================

using System;
using System.Globalization;

namespace ShiroTools
{
    internal sealed partial class Texts
    {
        private string Count(int n, string one, string many, string eine, string viele) =>
            string.Format(L(n == 1 ? one : many, n == 1 ? eine : viele), n);

        /// <summary>"2 of 5", never broken over two lines.</summary>
        private string Of(int n, int all) => L($"{n}\u00A0of\u00A0{all}", $"{n}\u00A0von\u00A0{all}");

        private CultureInfo Culture => CultureInfo.GetCultureInfo(L("en-US", "de-DE"));
        public string Number(double value) => value.ToString(value == Math.Floor(value) || value >= 100 ? "N0" : "N1", Culture);
        public string Time(DateTime time) => time.ToString("HH:mm", Culture);
        public string Ago(TimeSpan time)
        {
            if (time.TotalMinutes < 1) return L("just now", "gerade eben");
            if (time.TotalHours < 1)   return L($"{(int)time.TotalMinutes} min ago", $"vor {(int)time.TotalMinutes} Min.");
            if (time.TotalDays < 1)    return L($"{(int)time.TotalHours} h ago", $"vor {(int)time.TotalHours} Std.");
            return Count((int)time.TotalDays, "{0} day ago", "{0} days ago", "vor {0} Tag", "vor {0} Tagen");
        }

        // ---- Everywhere -------------------------------------------------------------------------

        public string AppName => "Outfit Studio";
        public string Cancel => L("Cancel", "Abbrechen");
        public string Close => L("Close", "Schließen");
        public string Back(string where) => L($"Back to {where}", $"Zurück zu {where}");
        public string Platform(UploadPlatform platform) => platform.ToString();

        // ---- Header -----------------------------------------------------------------------------

        public string PageOutfits => "Outfits";
        public string PageNew => L("New Outfit", "Neues Outfit");
        public string PageDefaults => L("Defaults", "Vorgaben");
        public string BaseAvatar => L("Base", "Basis");
        public string NoAvatar => L("No avatar", "Kein Avatar");
        public string ChooseAvatar => L("Base avatar: choose which one to work on", "Basis-Avatar: auswählen, an welchem gearbeitet wird");
        public string ChoosePlatform => L("Platform Unity builds for", "Plattform, für die Unity baut");
        public string MoreActions => L("More actions", "Weitere Aktionen");

        public string MenuRescan => L("Search the scene again", "Szene neu durchsuchen");
        public string MenuDryRun => L("Report on all queued outfits", "Bericht über alle vorgemerkten Outfits");
        public string MenuLog => L("Open the upload log", "Upload-Protokoll öffnen");
        public string MenuStill => L("Reduce motion", "Bewegung reduzieren");
        public string MenuClassic => L("Classic view", "Klassische Ansicht");

        // ---- Sharky and the status line ---------------------------------------------------------

        public string Status(WorkspaceStatus s)
        {
            switch (s.Kind)
            {
                case StatusKind.NoAvatar:             return L("Select an avatar", "Avatar auswählen");
                case StatusKind.NoOutfit:             return NoOutfitsTitle;
                case StatusKind.CheckRequired:        return L("Check required", "Prüfung nötig");
                case StatusKind.Checking:             return L("Checking avatar", "Avatar wird geprüft");
                case StatusKind.Ready:                return L("Ready", "Bereit");
                case StatusKind.ReviewWarnings:       return L("Review warnings", "Warnungen ansehen");
                case StatusKind.ActionRequired:       return L("Action required", "Eingriff nötig");
                case StatusKind.ConfirmationRequired: return L("Confirmation required", "Bestätigung nötig");
                case StatusKind.WaitingForVRChat:     return L("VRChat does not answer", "VRChat antwortet nicht");
                case StatusKind.Pausing:              return L("Pause before ", "Pause vor ") + Of(s.Number, s.Total);
                case StatusKind.Building:             return L("Building ", "Baut ") + Of(s.Number, s.Total);
                case StatusKind.Uploading:            return L($"Uploading {Of(s.Number, s.Total)}", $"Lädt {Of(s.Number, s.Total)} hoch");
                case StatusKind.PartialFailure:       return Of(s.Number, s.Total) + L(" not uploaded", " nicht hochgeladen");
                case StatusKind.NotConfirmed:         return Of(s.Number, s.Total) + L(" not confirmed", " nicht bestätigt");
                default:                              return L("Upload complete", "Upload abgeschlossen");
            }
        }

        /// <summary>What activating Sharky does in this state.</summary>
        public string SharkyDoes(StatusKind kind)
        {
            switch (kind)
            {
                case StatusKind.NoAvatar:             return L("Choose an avatar", "Avatar auswählen");
                case StatusKind.NoOutfit:             return L("Go to the outfits", "Zu den Outfits");
                case StatusKind.CheckRequired:
                case StatusKind.Checking:
                case StatusKind.Ready:                return L("Show the checks", "Prüfungen anzeigen");
                case StatusKind.ReviewWarnings:       return L("Show the first warning", "Erste Warnung anzeigen");
                case StatusKind.ActionRequired:       return L("Show the problem", "Problem anzeigen");
                case StatusKind.ConfirmationRequired: return L("Go to the question", "Zur Frage");
                case StatusKind.PartialFailure:
                case StatusKind.NotConfirmed:         return L("Show the results", "Ergebnisse anzeigen");
                default:                              return L("Show the queue", "Warteschlange anzeigen");
            }
        }

        // ---- Outfit list ------------------------------------------------------------------------

        public string AddOutfit => L("Add outfit", "Outfit hinzufügen");
        public string SearchHint => L("Search outfits and variants", "Outfits und Varianten suchen");
        public string ClearSearch => L("Clear search", "Suche leeren");
        public string AsList => L("Show as list", "Als Liste anzeigen");
        public string AsGallery => L("Show as gallery", "Als Galerie anzeigen");
        public string Variants(int n) => Count(n, "{0} variant", "{0} variants", "{0} Variante", "{0} Varianten");
        public string NewAvatar => L("New avatar", "Neuer Avatar");
        public string New => L("New", "Neu");
        public string Update => L("Update", "Aktualisierung");
        public string Queue(int entries) => entries == 1
            ? L("Queue for upload (Space)", "Für den Upload vormerken (Leertaste)")
            : L($"Queue this outfit and its variants (Space)", $"Dieses Outfit und seine Varianten vormerken (Leertaste)");
        public string Unqueue => L("Take out of the queue (Space)", "Nicht mehr vormerken (Leertaste)");
        public string InBatch => L("In the next batch", "Im nächsten Batch");
        public string Original => L("Original", "Original");
        public string InScene => L("Active in the scene", "In der Szene aktiv");

        public string NotChecked => L("Not checked", "Nicht geprüft");
        public string CheckAgain => L("Check again", "Neu prüfen");
        public string NotCheckable => L("Could not be checked", "Nicht prüfbar");
        public string Warnings(int n) => Count(n, "{0} warning", "{0} warnings", "{0} Warnung", "{0} Warnungen");
        public string Problems(int n) => Count(n, "{0} problem", "{0} problems", "{0} Problem", "{0} Probleme");

        public string NothingFound(string query) => L($"No outfit matches \"{query}\".", $"Kein Outfit passt zu „{query}“.");
        public string NoAvatarTitle => L("No avatar in this scene", "Kein Avatar in dieser Szene");
        public string NoAvatarText => L("Open the scene with your avatar. It needs a VRC Avatar Descriptor.",
                                        "Öffne die Szene mit deinem Avatar. Er braucht einen VRC Avatar Descriptor.");
        public string PickAvatarTitle => L("Which avatar?", "Welcher Avatar?");
        public string PickAvatarText => L("This scene has more than one. Choose the one you want to dress.",
                                          "In dieser Szene gibt es mehrere. Wähle den, um den es geht.");
        public string NoFolderTitle(string folder) => L($"The avatar has no \"{folder}\" object yet", $"Der Avatar hat noch kein Objekt „{folder}“");
        public string NoFolderText(string itemsFolder) => L(
            $"All outfits lie below this one object, accessories below a second one named \"{itemsFolder}\". One click creates what is missing. Nothing else changes.",
            $"Alle Outfits liegen unter diesem einen Objekt, Accessoires unter einem zweiten namens „{itemsFolder}“. Ein Klick legt an, was fehlt. Sonst ändert sich nichts.");
        public string CreateFolder(string folder) => L($"Create \"{folder}\"", $"„{folder}“ anlegen");
        public string NoOutfitsTitle => L("No outfits yet", "Noch keine Outfits");
        public string HowToAdd(string folder) => L(
            $"Drag the outfit's prefab from the Project window onto \"{folder}\" in the Hierarchy. It appears here at once, and your prefab stays as it is.",
            $"Zieh das Prefab des Outfits aus dem Project-Fenster auf „{folder}“ in der Hierarchy. Es erscheint sofort hier, dein Prefab bleibt unverändert.");
        public string ShowFolder(string folder) => L($"Show \"{folder}\" in the Hierarchy", $"„{folder}“ in der Hierarchy zeigen");
        public string NothingNew => L("Nothing to set up", "Nichts einzurichten");
        public string AllSetUpTitle => L("Every outfit is set up", "Alle Outfits sind eingerichtet");
        public string AllSetUpText => L("Outfits without a Blueprint ID appear here until their first upload.",
                                        "Outfits ohne Blueprint-ID erscheinen hier bis zu ihrem ersten Upload.");

        // ---- Details: checks --------------------------------------------------------------------

        public string TabChecks => L("Validation", "Prüfung");
        public string TabPerformance => L("Performance", "Leistung");
        public string TabDetails => "Details";

        public string SdkChecks => L("SDK validation", "Prüfung durch das SDK");
        public string OwnChecks => L("Outfit checks", "Prüfung des Outfits");
        public string Check => L("Check now", "Jetzt prüfen");
        public string Recheck => L("Recheck", "Neu prüfen");
        public string CheckExplained(string platform) => L(
            $"Switches the scene to this outfit and runs the VRChat SDK's own checks for {platform}. Nothing is uploaded.",
            $"Schaltet die Szene auf dieses Outfit um und startet die Prüfungen des VRChat SDK für {platform}. Es wird nichts hochgeladen.");
        public string NeverChecked(string platform) => L($"Not checked for {platform} yet", $"Noch nicht für {platform} geprüft");
        public string OutOfDate(string time) => L($"Something changed since the check at {time}. These results may no longer apply.",
                                                  $"Seit der Prüfung um {time} Uhr hat sich etwas geändert. Diese Ergebnisse gelten vielleicht nicht mehr.");
        public string OutOfDateTitle => L("Out of date", "Nicht mehr aktuell");
        public string Unknown => L("Result unknown", "Ergebnis unbekannt");
        public string UnknownText => L("The SDK's checks could not run, so nothing is known about this outfit. That does not mean it is fine.",
                                       "Die Prüfungen des SDK konnten nicht laufen. Über dieses Outfit ist also nichts bekannt, es ist nicht automatisch in Ordnung.");
        public string WhyUnknown(CheckReport report)
        {
            switch (report.Obstacle)
            {
                case CheckObstacle.NoDescriptor:
                    return L("The avatar has no VRC Avatar Descriptor on its root object.", "Dem Avatar fehlt auf seinem obersten Objekt der VRC Avatar Descriptor.");
                case CheckObstacle.UnityIsBuilding:
                    return L("Unity is building right now. Check again afterwards.", "Unity baut gerade. Prüfe danach noch einmal.");
                case CheckObstacle.NoBuilder:
                    return L("The VRChat SDK's builder is not available. Look for compile errors in the Console.",
                             "Der Builder des VRChat SDK ist nicht verfügbar. Sieh in der Konsole nach Kompilierfehlern.");
                case CheckObstacle.OutOfReach:
                    return L("This version of the VRChat SDK keeps its checks where this tool cannot reach them.",
                             "In dieser Version des VRChat SDK kommt dieses Tool nicht an die Prüfungen heran.");
                case CheckObstacle.NotFinished:
                    return L("The VRChat SDK did not finish its checks.", "Das VRChat SDK hat seine Prüfungen nicht abgeschlossen.");
                default:
                    return L($"The VRChat SDK stopped with an error: {report.Error}", $"Das VRChat SDK hat mit einem Fehler abgebrochen: {report.Error}");
            }
        }
        public string NoProblems => L("The SDK found no problems", "Das SDK hat keine Probleme gefunden");
        public string CheckedAt(string platform, string time) => L($"Checked for {platform} at {time}. Tools that run during the build can still change the avatar.",
                                                                   $"Für {platform} um {time} Uhr geprüft. Werkzeuge, die beim Bauen laufen, können den Avatar noch verändern.");
        public string Running => L("The SDK is checking this outfit…", "Das SDK prüft dieses Outfit…");
        public string BlocksUpload => L("Blocks the upload", "Verhindert den Upload");
        public string SelectObject => L("Select object", "Objekt auswählen");
        public string FixIt => L("Fix…", "Beheben…");
        public string FixTitle => L("What this changes", "Was dabei geändert wird");
        public string ApplyFix => L("Fix and check again", "Beheben und neu prüfen");
        public string Hints(int n) => Count(n, "{0} note from the SDK", "{0} notes from the SDK", "{0} Hinweis vom SDK", "{0} Hinweise vom SDK");
        public string WholeAvatar => L("Whole avatar", "Ganzer Avatar");

        // ---- Details: performance ---------------------------------------------------------------

        public string BuildFor(string platform) => L($"{platform} build", $"{platform}-Build");
        public string Estimated => L("Estimated", "Geschätzt");
        public string MeasuredHow => L("Measured by the VRChat SDK in the open scene. Tools that run during the build, such as VRCFury or Modular Avatar, can still change these figures.",
                                       "Vom VRChat SDK in der geöffneten Szene gemessen. Werkzeuge, die beim Bauen laufen, etwa VRCFury oder Modular Avatar, können diese Werte noch ändern.");
        public string NotMeasured => L("Not measured yet", "Noch nicht gemessen");
        public string NotMeasuredText => L("A check also measures performance.", "Eine Prüfung misst auch die Leistung.");
        public string CouldNotMeasure => L("Could not be measured", "Konnte nicht gemessen werden");
        public string NotUsed(string what) => L($"Not used: {what}", $"Nicht verwendet: {what}");
        public string OverallRank => L("Overall rank", "Gesamtrang");
        public string HeldBackBy(string what) => L($"Held back by: {what}", $"Ausschlaggebend: {what}");
        public string Rank(PerformanceRank rank)
        {
            switch (rank)   // VRChat's names, as people know them from the game
            {
                case PerformanceRank.Excellent: return "Excellent";
                case PerformanceRank.Good:      return "Good";
                case PerformanceRank.Medium:    return "Medium";
                case PerformanceRank.Poor:      return "Poor";
                case PerformanceRank.VeryPoor:  return "Very Poor";
                default:                        return L("Unknown", "Unbekannt");
            }
        }
        public string NextRank(Metric m)
        {
            string rank = Rank(m.BetterRank), limit = Figure(m.Kind, m.BetterLimit);
            return m.BetterLimit > 0 ? L($"{rank}: {limit} or less", $"{rank}: höchstens {limit}") : $"{rank}: {limit}";
        }
        public string Figure(Metric m) => m.Kind == MetricKind.Other && m.Value <= 0 ? "" : Figure(m.Kind, m.Value);
        public string Figure(MetricKind kind, double value)
        {
            switch (kind)
            {
                case MetricKind.TextureMemory:     return Number(value) + " MB";
                case MetricKind.Bounds:            return Number(value) + " m";
                case MetricKind.ParticleTrails:
                case MetricKind.ParticleCollision: return value > 0 ? L("On", "An") : L("Off", "Aus");
                default:                           return Number(value);
            }
        }
        public string Name(Metric m) => m.Kind == MetricKind.Other ? m.SdkName : Name(m.Kind);
        public string Name(MetricKind kind)
        {
            switch (kind)
            {
                case MetricKind.Triangles:          return L("Triangles", "Dreiecke");
                case MetricKind.TextureMemory:      return L("Texture memory", "Texturspeicher");
                case MetricKind.MaterialSlots:      return L("Material slots", "Material-Slots");
                case MetricKind.SkinnedMeshes:      return "Skinned Meshes";
                case MetricKind.Meshes:             return L("Basic meshes", "Einfache Meshes");
                case MetricKind.Bones:              return L("Bones", "Knochen");
                case MetricKind.PhysBones:          return "PhysBones";
                case MetricKind.PhysBoneTransforms: return L("PhysBone transforms", "PhysBone-Transforms");
                case MetricKind.PhysBoneColliders:  return L("PhysBone colliders", "PhysBone-Collider");
                case MetricKind.PhysBoneChecks:     return L("PhysBone collision checks", "PhysBone-Kollisionsprüfungen");
                case MetricKind.Contacts:           return L("Contacts", "Kontakte");
                case MetricKind.Constraints:        return "Constraints";
                case MetricKind.Animators:          return L("Animators", "Animatoren");
                case MetricKind.Lights:             return L("Lights", "Lichter");
                case MetricKind.ParticleSystems:    return L("Particle systems", "Partikelsysteme");
                case MetricKind.AudioSources:       return L("Audio sources", "Audioquellen");
                case MetricKind.Particles:          return L("Particles (Max Particles)", "Partikel (Max Particles)");
                case MetricKind.ParticleTriangles:  return L("Mesh particle triangles", "Dreiecke der Mesh-Partikel");
                case MetricKind.ParticleTrails:     return L("Particle trails", "Partikel-Trails");
                case MetricKind.ParticleCollision:  return L("Particle collision", "Partikel-Kollision");
                case MetricKind.TrailRenderers:     return L("Trail Renderers", "Trail Renderer");
                case MetricKind.LineRenderers:      return L("Line Renderers", "Line Renderer");
                case MetricKind.Cloths:             return L("Cloth components", "Cloth-Komponenten");
                case MetricKind.ClothVertices:      return L("Cloth vertices", "Cloth-Vertices");
                case MetricKind.PhysicsColliders:   return L("Physics colliders", "Physik-Collider");
                case MetricKind.Rigidbodies:        return "Rigidbodies";
                case MetricKind.ConstraintDepth:    return L("Constraint depth", "Constraint-Tiefe");
                default:                            return L("Size of the bounds", "Größe der Bounds");
            }
        }
        public string MemorySplit(string body, string outfit, string items) =>
            L($"Body {body} · outfit {outfit} · items {items}", $"Körper {body} · Outfit {outfit} · Gegenstände {items}");
        public string MemorySplitTitle => L("Where the texture memory goes", "Wohin der Texturspeicher geht");
        public string ReduceTriangles => L("Reduce triangles", "Dreiecke verringern");
        public string NotAvailable => L("Not available yet", "Noch nicht verfügbar");
        public string ReduceTrianglesText => L("Would work on a copy during the build and leave your meshes unchanged. This needs a separate tool, and none has been chosen and tested yet.",
                                               "Würde beim Bauen an einer Kopie arbeiten und deine Meshes unverändert lassen. Dafür ist ein eigenes Werkzeug nötig. Bisher ist keines ausgewählt und getestet.");

        // ---- Details: settings ------------------------------------------------------------------

        public string BlueprintId => "Blueprint ID";
        public string BlueprintIdHint => "avtr_…";
        public string BlueprintIdNew => L("Empty: the first upload creates a new avatar on VRChat.", "Leer: Der erste Upload legt einen neuen Avatar bei VRChat an.");
        public string SetUpClassic => L("Set up in the classic view", "In der klassischen Ansicht einrichten");
        public string Platforms => L("Platforms", "Plattformen");
        public string CurrentPlatform(string platform) => L($"None selected: the upload uses the current one ({platform}).",
                                                              $"Keine ausgewählt: Der Upload nimmt die aktuelle ({platform}).");
        public string Locked => L("Can be changed again as soon as the current work has ended.", "Lässt sich wieder ändern, sobald der laufende Vorgang fertig ist.");
        public string FromOutfit(string outfit) => L($"From \"{outfit}\"", $"Von „{outfit}“");
        public string Items => L("Items", "Gegenstände");
        public string ItemsText(int on, int all) => L($"{on} of {all} upload with it", $"{on} von {all} werden mit hochgeladen");
        public string NoItems(string folder) => L(
            $"None yet. Put bags, glasses and other accessories below \"{folder}\" in the Hierarchy, then choose here what uploads with this outfit.",
            $"Noch keine. Leg Taschen, Brillen und andere Accessoires in der Hierarchy unter „{folder}“, dann wählst du hier, was mit diesem Outfit hochgeladen wird.");
        public string Overridden => L("Differs from the default", "Weicht von der Vorgabe ab");
        public string UseDefault => L("Back to the default", "Zurück zur Vorgabe");
        public string Blendshapes => "Blendshapes";
        public string BlendshapeCount(int n) => n == 0 ? L("None of its own", "Keine eigenen") : Count(n, "{0} value", "{0} values", "{0} Wert", "{0} Werte");
        public string FaceEmo => "FaceEmo";
        public string None => L("None", "Keins");
        public string LastUploads => L("Last upload", "Letzter Upload");
        public string Never => L("Never", "Noch nie");
        public string ShowInScene => L("Switch the scene to it", "Szene darauf umschalten");
        public string ShowInHierarchy => L("Show in the Hierarchy", "In der Hierarchy zeigen");
        public string VariantsTitle => L("Variants", "Varianten");
        public string VariantsText => L("The same outfit as an avatar of its own, with other items.", "Dasselbe Outfit als eigener Avatar, mit anderen Gegenständen.");
        public string VariantHint => L("Name of the new variant", "Name der neuen Variante");
        public string AddVariant => L("Add variant", "Variante hinzufügen");
        public string VariantNameMissing => L("Enter a name first.", "Gib zuerst einen Namen ein.");
        public string VariantNameTaken(string name) => L($"\"{name}\" already exists. Choose another name.", $"„{name}“ gibt es schon. Wähle einen anderen Namen.");
        public string RemoveVariant => L("Remove variant", "Variante entfernen");
        public string RemoveVariantTitle(string name) => L($"Remove \"{name}\"?", $"„{name}“ entfernen?");
        public string RemoveVariantText => L("This tool forgets its items and its Blueprint ID. The avatar on VRChat stays.",
                                             "Dieses Tool vergisst ihre Gegenstände und ihre Blueprint-ID. Der Avatar bei VRChat bleibt.");
        public string MoreSettings => L("Other settings", "Weitere Einstellungen");
        public string MoreInClassic => L("Blendshapes, FaceEmo, thumbnails and texture optimization are still in the classic view.",
                                         "Blendshapes, FaceEmo, Vorschaubilder und Texturoptimierung sind noch in der klassischen Ansicht.");

        // ---- Queue and batch --------------------------------------------------------------------

        public string Queued(int n) => n == 0 ? L("Nothing queued", "Nichts vorgemerkt")
            : Count(n, "{0} outfit queued", "{0} outfits queued", "{0} Outfit vorgemerkt", "{0} Outfits vorgemerkt");
        public string TickToQueue => L("Tick an outfit to queue it for upload.", "Hake ein Outfit an, um es für den Upload vorzumerken.");
        public string NewAndUpdates(int created, int updates)
        {
            string a = Count(created, "{0} new avatar", "{0} new avatars", "{0} neuer Avatar", "{0} neue Avatare");
            string b = Count(updates, "{0} update", "{0} updates", "{0} Aktualisierung", "{0} Aktualisierungen");
            return created == 0 ? b : updates == 0 ? a : a + ", " + b;
        }
        public string ViewQueue => L("View queue", "Warteschlange");
        public string Hide => L("Hide", "Ausblenden");
        public string ShowProgress => L("Show progress", "Verlauf anzeigen");
        public string ShowResults => L("Show results", "Ergebnisse anzeigen");
        public string ReviewBatch => L("Review batch", "Batch durchsehen");
        public string Remove => L("Remove", "Entfernen");

        public string Simulation => L("Simulation", "Simulation");
        public string Simulated(string what) => L($"Simulation: {what}", $"Simulation: {what}");
        public string SimulatedUpload => L("Simulated", "Simuliert");
        public string SimulatedQuestion => L("In a real upload, the VRChat SDK now asks whether you own the rights to this avatar's content, and waits for your answer.",
                                             "Bei einem echten Upload fragt das VRChat SDK jetzt, ob du die Rechte an den Inhalten dieses Avatars hast, und wartet auf deine Antwort.");
        public string WaitingText => L(
            $"VRChat is asked again every minute, up to {UploadRunner.MAX_WAITS} times. The upload goes on as soon as an answer comes. Without one it fails, and the next upload gets its turn.",
            $"VRChat wird jede Minute neu gefragt, höchstens {UploadRunner.MAX_WAITS}-mal. Sobald eine Antwort kommt, geht der Upload weiter. Bleibt sie aus, scheitert er, und der nächste ist an der Reihe.");
        public string Progress => L("Progress", "Verlauf");
        public string Results => L("Results", "Ergebnisse");
        public string CheckingOf(int number, int total) => L($"Checking {number} of {total}", $"Prüfung {number} von {total}");
        public string OtherPlatforms(string current, string others) => L(
            $"Only {current} can be checked now. The SDK checks {others} once Unity has switched to it.",
            $"Jetzt lässt sich nur {current} prüfen. {others} prüft das SDK, sobald Unity darauf umgestellt hat.");
        public string SimulationText => L("This view is a prototype: it plays through the upload without building or sending anything.",
                                          "Diese Ansicht ist ein Prototyp: Sie spielt den Upload durch, ohne etwas zu bauen oder zu senden.");
        public string UploadsPlanned(int n) => Count(n, "{0} upload", "{0} uploads", "{0} Upload", "{0} Uploads");
        public string FixFirst => L("Fix first", "Zuerst beheben");
        public string FixFirstText => L("These would fail. Fix them or take them out of the queue.", "Diese würden scheitern. Behebe sie oder nimm sie aus der Warteschlange.");
        public string LookAt => L("Review", "Ansehen");
        public string LookAtText => L("These can be uploaded.", "Diese können hochgeladen werden.");
        public string Unchecked => L("Not checked", "Nicht geprüft");
        public string UncheckedText => L("The SDK checks every avatar during the build anyway. Checking now shows problems before the batch starts.",
                                         "Das SDK prüft beim Bauen ohnehin jeden Avatar. Jetzt zu prüfen zeigt Probleme, bevor der Batch startet.");
        public string CheckAll(int n) => Count(n, "Check {0} outfit", "Check {0} outfits", "{0} Outfit prüfen", "{0} Outfits prüfen");
        public string ReadyGroup => L("Ready", "Bereit");
        public string RightsAhead => L("Before the first upload, the VRChat SDK asks for each avatar whether you own the rights to its content. An avatar you answer with no is not uploaded.",
                                       "Vor dem ersten Upload fragt das VRChat SDK für jeden Avatar, ob du die Rechte an den Inhalten hast. Ein Avatar, den du verneinst, wird nicht hochgeladen.");
        public string StartSimulation => L("Start simulation", "Simulation starten");
        public string Ending(SimulatedEnding ending)
        {
            switch (ending)
            {
                case SimulatedEnding.OneFails:    return L("One upload fails", "Ein Upload scheitert");
                case SimulatedEnding.OneUnclear:  return L("One result stays unclear", "Ein Ergebnis bleibt unklar");
                case SimulatedEnding.OneDeclined: return L("One rights question is declined", "Eine Rechtefrage wird verneint");
                case SimulatedEnding.Outage:      return L("VRChat is away for a moment", "VRChat ist kurz nicht erreichbar");
                default:                          return L("Everything succeeds", "Alles gelingt");
            }
        }
        public string EndingHint => L("How the simulation should end", "Wie die Simulation ausgehen soll");
        public string UploadForReal => L("Upload in the classic view", "In der klassischen Ansicht hochladen");
        public string StartBlocked(int n) => Count(n, "Fix {0} problem first", "Fix {0} problems first", "Behebe zuerst {0} Problem", "Behebe zuerst {0} Probleme");

        public string Stage(UploadItem item)
        {
            if (item.IsDone) return Outcome(item.outcome);
            switch (item.stage)
            {
                case UploadStage.Preparing:  return L("Preparing", "Wird vorbereitet");
                case UploadStage.Confirming: return L("Checking rights", "Rechte werden geprüft");
                case UploadStage.Building:   return L("Building", "Wird gebaut");
                case UploadStage.Uploading:  return L("Uploading", "Wird hochgeladen");
                case UploadStage.Checking:   return L("Checking arrival", "Ankunft wird geprüft");
                case UploadStage.Waiting:    return L("Waiting for VRChat", "Wartet auf VRChat");
                default:                     return L("Waiting", "Wartet");
            }
        }
        public string RunTitle(UploadRun run) => run.InProgress == null ? ""
            : run.InProgress.stage == UploadStage.Queued ? Status(new WorkspaceStatus { Kind = StatusKind.Pausing, Number = run.CurrentNumber, Total = run.Total })
            : Stage(run.InProgress) + ": " + Of(run.CurrentNumber, run.Total);
        public string ResultTitle(UploadRun run) =>
            Of(run.Count(UploadOutcome.Confirmed), run.Total) + L(" uploaded", " hochgeladen");
        public string ResultCounts(UploadRun run)
        {
            var parts = new System.Collections.Generic.List<string>();
            foreach (var outcome in new[] { UploadOutcome.Failed, UploadOutcome.Blocked, UploadOutcome.Declined,
                                            UploadOutcome.Unclear, UploadOutcome.Cancelled })
                if (run.Count(outcome) > 0) parts.Add($"{Outcome(outcome)}: {run.Count(outcome)}");
            if (parts.Count > 0) return string.Join(" · ", parts);
            return run.simulated ? L("Played through. Nothing was built or sent.", "Durchgespielt. Nichts wurde gebaut oder gesendet.")
                                 : L("VRChat has every new version.", "Alle neuen Versionen liegen bei VRChat.");
        }
        public string Retry(int n) => Count(n, "Retry {0} upload", "Retry {0} uploads", "{0} Upload wiederholen", "{0} Uploads wiederholen");
        public string RetryForReal => L("Repeat in the classic view", "In der klassischen Ansicht wiederholen");
        public string RetryUnclear => L("Look at the avatar on VRChat first. It is not repeated automatically, because it may have arrived.",
                                        "Sieh dir den Avatar zuerst bei VRChat an. Er wird nicht automatisch wiederholt, weil er angekommen sein kann.");
        public string UploadAgain => L("Upload again", "Noch einmal hochladen");
        public string Dismiss => L("Done", "Fertig");
        public string OpenSdkPanel => L("Open the VRChat SDK panel", "VRChat-SDK-Panel öffnen");
        public string QuestionInPanel => L("The VRChat SDK is waiting for your answer in its own panel.", "Das VRChat SDK wartet in seinem eigenen Panel auf deine Antwort.");

        // ---- Messages of the host ---------------------------------------------------------------

        public string SwitchPlatformTitle(string platform) => L($"Switch Unity to {platform}?", $"Unity auf {platform} umstellen?");
        public string SwitchPlatformText => L("Unity converts the project's files for this platform and reloads its scripts. The first time this can take many minutes.",
                                              "Unity wandelt die Dateien des Projekts für diese Plattform um und lädt die Skripte neu. Beim ersten Mal kann das viele Minuten dauern.");
        public string Switch => L("Switch", "Umstellen");
        public string FixFailed(string why) => L($"The SDK's correction stopped with an error: {why}", $"Die Korrektur des SDK ist mit einem Fehler abgebrochen: {why}");
        public string FixDone => L("Corrected. The checks below are new.", "Behoben. Die Prüfungen unten sind neu.");
        public string FixWithoutEffect => L("The SDK's correction has run, but its check still finds this problem.",
                                            "Die Korrektur des SDK ist gelaufen, aber die Prüfung findet dieses Problem noch immer.");
        public string FixUnchecked => L("The SDK's correction has run. Whether it helped is unknown, because the check afterwards could not run.",
                                        "Die Korrektur des SDK ist gelaufen. Ob sie geholfen hat, ist unbekannt, weil die Prüfung danach nicht laufen konnte.");
        public string IdTakenOff(string outfit, string id) => L(
            $"\"{outfit}\" has no Blueprint ID yet, so {id} was taken off the avatar. No outfit here uses that ID. Ctrl+Z puts it back.",
            $"„{outfit}“ hat noch keine Blueprint-ID, deshalb wurde {id} vom Avatar genommen. Kein Outfit hier benutzt diese ID. Strg+Z holt sie zurück.");
        public string NoLogYet => L("There is no upload log yet. The first real upload creates it.", "Es gibt noch kein Upload-Protokoll. Der erste echte Upload legt es an.");
        public string StyleMissing => L("The new view cannot find its style file. Import the package again.",
                                        "Die neue Ansicht findet ihre Stildatei nicht. Importiere das Paket noch einmal.");
        public string ViewFailed => L("The new view could not be shown. The Console has the reason.",
                                      "Die neue Ansicht konnte nicht angezeigt werden. Der Grund steht in der Konsole.");
    }
}
