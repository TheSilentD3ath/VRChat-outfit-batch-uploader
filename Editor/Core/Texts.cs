// ============================================================
//  VRC Outfit Batch Uploader — texts in English and German
//  (Editor/Core: no Unity types, tested outside Unity)
//
//  Both languages stand side by side, so a text cannot exist in
//  only one of them. The upload log and the classic view always
//  use English.
// ============================================================

namespace ShiroTools
{
    internal enum UiLanguage { English, German }

    internal sealed partial class Texts
    {
        public static readonly Texts English = new Texts(UiLanguage.English);
        public static readonly Texts German = new Texts(UiLanguage.German);

        public static Texts For(UiLanguage language) => language == UiLanguage.German ? German : English;

        public readonly UiLanguage Language;
        private Texts(UiLanguage language) { Language = language; }

        private string L(string english, string german) => Language == UiLanguage.German ? german : english;

        // ---- How uploads end --------------------------------------------------------------------

        public string Outcome(UploadOutcome outcome)
        {
            switch (outcome)
            {
                case UploadOutcome.Confirmed: return L("Uploaded", "Hochgeladen");
                case UploadOutcome.Failed:    return L("Failed", "Fehlgeschlagen");
                case UploadOutcome.Blocked:   return L("Blocked by checks", "Durch Prüfung blockiert");
                case UploadOutcome.Declined:  return L("Rights not confirmed", "Rechte nicht bestätigt");
                case UploadOutcome.Cancelled: return L("Cancelled", "Abgebrochen");
                case UploadOutcome.Unclear:   return L("Not confirmed", "Nicht bestätigt");
                default:                      return L("Waiting", "Wartet");
            }
        }

        /// <summary>One or two sentences: what happened, and what that means for the avatar on VRChat.</summary>
        public string Explain(UploadItem item)
        {
            switch (item.reason)
            {
                case UploadReason.SdkError:
                    return item.detail.Length > 0 ? item.detail
                        : L("The VRChat SDK stopped with an error.", "Das VRChat SDK hat mit einem Fehler abgebrochen.");
                case UploadReason.AvatarMissing:
                    return L("The avatar is not in the open scene.", "Der Avatar ist nicht in der geöffneten Szene.");
                case UploadReason.OutfitMissing:
                    return L("The outfit is no longer in the scene.", "Das Outfit ist nicht mehr in der Szene.");
                case UploadReason.PlatformUnavailable:
                    return L($"Unity cannot build for {item.platform}. Its build support can be installed in Unity Hub.",
                             $"Unity kann nicht für {item.platform} bauen. Das Modul dafür lässt sich im Unity Hub installieren.");
                case UploadReason.InterruptedTwice:
                    return L("Unity reloaded its scripts twice during this build.",
                             "Unity hat während dieses Builds zweimal die Skripte neu geladen.");
                case UploadReason.TimedOut:
                    return L("The connection to VRChat timed out. VRChat still has the previous version.",
                             "Zeitüberschreitung bei der Verbindung zu VRChat. Dort liegt weiter die vorige Version.");
                case UploadReason.Unreachable:
                    string why = item.detail.Length > 0 ? $" ({item.detail})" : "";
                    return L($"VRChat could not be reached{why}. It still has the previous version.",
                             $"VRChat war nicht erreichbar{why}. Dort liegt weiter die vorige Version.");
                case UploadReason.StoppedSilently:
                    return L("The SDK stopped without an error, and VRChat still has the previous version. Usually the connection timed out.",
                             "Das SDK hat ohne Fehlermeldung aufgehört, bei VRChat liegt weiter die vorige Version. Meist war es eine Zeitüberschreitung.");
                case UploadReason.StillOldVersion:
                    return L("The SDK reported success, but VRChat still shows the previous version.",
                             "Das SDK hat Erfolg gemeldet, VRChat zeigt aber noch die vorige Version.");
                case UploadReason.NoAnswer:
                    return L("VRChat could not be asked whether the upload arrived.",
                             "VRChat war nicht erreichbar, um den Upload zu bestätigen.");
                case UploadReason.WrongOwner:
                    return L("This Blueprint ID belongs to another VRChat account.",
                             "Diese Blueprint-ID gehört zu einem anderen VRChat-Konto.");
                case UploadReason.NotReached:
                    return L("Stopped before this upload began.", "Abgebrochen, bevor dieser Upload begann.");
            }
            switch (item.outcome)
            {
                case UploadOutcome.Confirmed:
                    return L("VRChat has the new version.", "Die neue Version liegt bei VRChat.");
                case UploadOutcome.Declined:
                    return L("The rights question was answered with no. Nothing was uploaded.",
                             "Die Rechtefrage wurde mit Nein beantwortet. Nichts wurde hochgeladen.");
                case UploadOutcome.Cancelled:
                    return L("Cancelled. VRChat still has the previous version.",
                             "Abgebrochen. Bei VRChat liegt weiter die vorige Version.");
                default:
                    return item.detail;
            }
        }

        // ---- This tool's own checks: one outfit --------------------------------------------------------

        public string CheckBlueprintId => "Blueprint ID";
        public string IdMissing => L("None yet. The first upload sets this outfit up as a new avatar.",
                                     "Noch keine. Der erste Upload richtet dieses Outfit als neuen Avatar ein.");
        public string IdInvalid(string id) => L($"\"{id}\" is not a valid ID (avtr_ and a GUID). Nothing will be uploaded.",
                                                $"„{id}“ ist keine gültige ID (avtr_ und eine GUID). Es wird nichts hochgeladen.");
        public string IdShared(string others) => L($"Also used by {others}. They would overwrite each other on VRChat.",
                                                   $"Wird auch von {others} benutzt. Beide würden sich bei VRChat überschreiben.");
        public string IdValid => L("Has the right format.", "Hat das richtige Format.");

        public string CheckName => L("Name", "Name");
        public string NameShared => L("Another outfit has the same name, so both share one set of saved settings. Rename one.",
                                      "Ein anderes Outfit heißt genauso, beide teilen sich die gespeicherten Einstellungen. Benenne eines um.");
        public string OutfitGone => L("The outfit is no longer in the scene.", "Das Outfit ist nicht mehr in der Szene.");

        public string CheckPlatforms => L("Platforms", "Plattformen");
        public string NoPlatform(UploadPlatform current) => L($"None selected. The upload uses the current one ({current}).",
                                                              $"Keine ausgewählt. Der Upload nimmt die aktuelle ({current}).");

        public string CheckContacts => L("Contacts", "Kontakte");
        public string ContactsOverCap(int total, int cap) => L($"{total} of at most {cap}. The SDK will refuse the upload.",
                                                               $"{total} von höchstens {cap}. Das SDK lehnt den Upload ab.");
        public string ContactsVeryPoor(int networked, bool pc) => L($"{networked} networked contacts, rank Very Poor on {(pc ? "PC" : "mobile")}.",
                                                                    $"{networked} vernetzte Kontakte, Rang Very Poor auf {(pc ? "PC" : "Mobilgeräten")}.");
        public string ContactsFine(int networked, int total, int cap) => L($"{networked} networked, {total} of {cap} in total.",
                                                                           $"{networked} vernetzt, {total} von {cap} insgesamt.");

        public string CheckLights => L("Lights", "Lichter");
        public string LightsFound(int count) => count == 1
            ? L("One realtime light uploads with this outfit. Avatars should have none.",
                "Ein Echtzeitlicht wird mit diesem Outfit hochgeladen. Avatare sollten keine haben.")
            : L($"{count} realtime lights upload with this outfit. Avatars should have none.",
                $"{count} Echtzeitlichter werden mit diesem Outfit hochgeladen. Avatare sollten keine haben.");

        public string FaceEmoGone(string name) => L($"The assigned object \"{name}\" is missing from the scene.",
                                                    $"Das zugewiesene Objekt „{name}“ fehlt in der Szene.");

        public string CheckBlendshapes => "Blendshapes";
        public string NoSkinMesh => L("This outfit has blendshape overrides, but no skin mesh is selected for the avatar. They will not be applied.",
                                      "Dieses Outfit hat eigene Blendshape-Werte, aber für den Avatar ist kein Körper-Mesh ausgewählt. Sie werden nicht angewendet.");

        public string CheckMobileShaders => L("Android and iOS materials", "Materialien für Android und iOS");
        public string MobileShadersWrong(int count, string examples) => count == 1
            ? L($"One material does not use a VRChat/Mobile shader. The SDK will refuse the mobile upload: {examples}",
                $"Ein Material benutzt keinen VRChat/Mobile-Shader. Das SDK lehnt den mobilen Upload ab: {examples}")
            : L($"{count} materials do not use a VRChat/Mobile shader. The SDK will refuse the mobile upload: {examples}",
                $"{count} Materialien benutzen keinen VRChat/Mobile-Shader. Das SDK lehnt den mobilen Upload ab: {examples}");
        public string MobileShadersFine => L("All materials use VRChat/Mobile shaders.", "Alle Materialien benutzen VRChat/Mobile-Shader.");

        // ---- This tool's own checks: the whole avatar --------------------------------------------------

        public string CheckVariant => L("Variant", "Variante");
        public string VariantOrphaned(string variant, string outfit) =>
            L($"\"{variant}\" belongs to \"{outfit}\", which is no longer among the outfits, so it is hidden. Renaming the outfit back shows it again.",
              $"„{variant}“ gehört zu „{outfit}“. Dieses Outfit gibt es nicht mehr, deshalb ist die Variante ausgeblendet. Wird das Outfit zurückbenannt, erscheint sie wieder.");

        public string CheckAvatarName => L("Avatar name", "Avatarname");
        public string AvatarNameShared(int count, string name) =>
            L($"{count} avatars in the scene are named \"{name}\". Settings are saved per avatar name, so they overwrite each other's Blueprint IDs, blendshapes, items and FaceEmo. Rename one.",
              $"{count} Avatare in der Szene heißen „{name}“. Einstellungen werden pro Avatarname gespeichert, sie überschreiben sich also gegenseitig Blueprint-IDs, Blendshapes, Gegenstände und FaceEmo. Benenne einen um.");

        public string FaceEmoLeftover => L("There is a \"FaceEmoPrefab\" that belongs to no outfit. It would be part of every upload. Capture or delete it.",
                                           "Es gibt ein „FaceEmoPrefab“, das zu keinem Outfit gehört. Es wäre in jedem Upload enthalten. Ordne es zu oder lösche es.");
    }
}
