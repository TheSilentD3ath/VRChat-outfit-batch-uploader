// ============================================================
//  VRC Outfit Batch Uploader — the SDK's checks in plain words
//  (Editor/Core: no Unity types, tested outside Unity)
//
//  The SDK's checks have a text but no name, and its corrections
//  do not say what they change. Both are added here for the
//  messages this tool knows. A message it does not know, because
//  the SDK changed, keeps the SDK's own text and says that the
//  extent of its correction is unknown.
// ============================================================

using System;

namespace ShiroTools
{
    /// <summary>What a correction touches, and whether Ctrl+Z takes it back.</summary>
    internal enum FixReach
    {
        Unknown,
        Scene,           // objects in this scene, with Undo
        SceneNoUndo,
        SharedFiles      // import settings of files that other outfits and avatars may use, no Undo
    }

    internal sealed partial class Texts
    {
        private sealed class SdkMessage
        {
            public readonly string Phrase, TitleEn, TitleDe, FixEn, FixDe;
            public readonly FixReach Reach;
            public bool WholeAvatar;   // also looks at what is switched off or tagged EditorOnly, so it is the same for every outfit

            public SdkMessage(string phrase, string titleEn, string titleDe,
                string fixEn = "", string fixDe = "", FixReach reach = FixReach.Unknown)
            {
                Phrase = phrase; TitleEn = titleEn; TitleDe = titleDe; FixEn = fixEn; FixDe = fixDe; Reach = reach;
            }
        }

        // The phrases are parts of the SDK's English texts. All of them occur in 3.10.6 and 3.10.7; older
        // versions lack some of the checks. Whether Undo works was read from the SDK's corrections.
        private static readonly SdkMessage[] SDK_MESSAGES =
        {
            // ---- with a correction
            new SdkMessage("multiple pipeline manager components", "Several Pipeline Managers", "Mehrere Pipeline Manager",
                "Removes every Pipeline Manager except the one on the avatar's root.",
                "Entfernt alle Pipeline Manager außer dem auf dem Avatar selbst.", FixReach.Scene) { WholeAvatar = true },
            new SdkMessage("has no pipeline manager component", "No Pipeline Manager", "Kein Pipeline Manager",
                "Adds a Pipeline Manager to the avatar.", "Fügt dem Avatar einen Pipeline Manager hinzu.", FixReach.Scene),
            new SdkMessage("armature is not a direct child of its root", "Armature in the wrong place", "Armature an falscher Stelle",
                "Moves the armature and the objects next to it directly below the avatar.",
                "Verschiebt die Armature und die Objekte daneben direkt unter den Avatar.", FixReach.Scene),
            new SdkMessage("mixed base and special playable layers", "Playable layers mixed up", "Playable Layers vertauscht",
                "Moves the playable layers to the lists they belong in.",
                "Verschiebt die Playable Layers in die richtigen Listen.", FixReach.Scene),
            new SdkMessage("multiple playable layers of the same type", "Duplicate playable layers", "Doppelte Playable Layers",
                "Removes the duplicates. The last layer of each type stays.",
                "Entfernt die doppelten. Der letzte Layer jeder Art bleibt.", FixReach.Scene),
            new SdkMessage("Images used for Actions & Moods are too large", "Menu icons too large", "Menü-Icons zu groß",
                "Lowers the maximum size of the menu icons in their import settings.",
                "Verringert die maximale Größe der Menü-Icons in den Importeinstellungen.", FixReach.SharedFiles),
            new SdkMessage("depreciated DynamicBone components", "DynamicBone is no longer supported", "DynamicBone wird nicht mehr unterstützt",
                "Converts every DynamicBone on this avatar to a PhysBone. The movement can look different afterwards.",
                "Wandelt alle DynamicBones dieses Avatars in PhysBones um. Die Bewegung kann danach anders aussehen.", FixReach.SceneNoUndo) { WholeAvatar = true },
            new SdkMessage("Unity constraints are not allowed", "Unity constraints", "Unity-Constraints",
                "Replaces the Unity constraints with VRChat's and changes the animations that use them.",
                "Ersetzt die Unity-Constraints durch die von VRChat und ändert die Animationen, die sie benutzen.", FixReach.Unknown) { WholeAvatar = true },
            new SdkMessage("component types are found on the Avatar and will be removed", "Components VRChat does not allow", "Komponenten, die VRChat nicht erlaubt",
                "Deletes these components from the avatar in the scene.",
                "Löscht diese Komponenten vom Avatar in der Szene.", FixReach.Scene),
            new SdkMessage("audio clip with load type `Decompress On Load`", "Audio import setting", "Audio-Importeinstellung",
                "Turns on \"Load In Background\" in the import settings of the audio files.",
                "Schaltet „Load In Background“ in den Importeinstellungen der Audiodateien ein.", FixReach.SharedFiles),
            new SdkMessage("audio clips used in state behaviours", "Audio import setting", "Audio-Importeinstellung",
                "Turns on \"Load In Background\" in the import settings of the audio files.",
                "Schaltet „Load In Background“ in den Importeinstellungen der Audiodateien ein.", FixReach.SharedFiles),
            new SdkMessage("particle systems configured to destroy themselves", "Particles that delete themselves", "Partikel, die sich selbst löschen",
                "Lets these particle systems switch themselves off instead of deleting themselves.",
                "Lässt diese Partikelsysteme sich abschalten, statt sich zu löschen.", FixReach.SceneNoUndo) { WholeAvatar = true },
            new SdkMessage("particle system on the avatar root configured to disable itself", "Particles on the avatar's root", "Partikel auf dem Avatar selbst",
                "Turns off the stop action of this particle system.",
                "Schaltet die Stop-Aktion dieses Partikelsystems aus.", FixReach.SceneNoUndo),
            new SdkMessage("trail renderers configured to auto-destruct", "Trails that delete themselves", "Trails, die sich selbst löschen",
                "Turns off \"Autodestruct\" on these trail renderers.",
                "Schaltet „Autodestruct“ bei diesen Trail Renderern aus.", FixReach.SceneNoUndo) { WholeAvatar = true },
            new SdkMessage("apply collision forces to Pickups", "Particles push objects", "Partikel schieben Gegenstände",
                "The SDK asks which way you prefer: ignore those layers, or push with no force.",
                "Das SDK fragt, was du möchtest: diese Layer ignorieren oder ohne Kraft schieben.", FixReach.SceneNoUndo) { WholeAvatar = true },
            new SdkMessage("particle systems configured to emit dynamic lights", "Particles with lights", "Partikel mit Lichtern",
                "Removes the light from these particle systems.",
                "Entfernt das Licht aus diesen Partikelsystemen.", FixReach.SceneNoUndo) { WholeAvatar = true },
            new SdkMessage("mipmapped textures without 'Streaming Mip Maps'", "Texture streaming is off", "Textur-Streaming ist aus",
                "Turns on \"Streaming Mip Maps\" for these textures. They look the same afterwards.",
                "Schaltet „Streaming Mip Maps“ für diese Texturen ein. Sie sehen danach gleich aus.", FixReach.SharedFiles),
            new SdkMessage("has textures bigger than", "Texture size", "Texturgröße",
                "Lowers the maximum size of these textures to what the SDK allows.",
                "Verringert die maximale Größe dieser Texturen auf das, was das SDK erlaubt.", FixReach.SharedFiles),
            new SdkMessage("Blendshape Normals set to 'Calculate'", "Blendshape normals", "Blendshape-Normalen",
                "Turns on \"Legacy Blendshape Normals\" for these models. Shading on the blendshapes can change slightly.",
                "Schaltet „Legacy Blendshape Normals“ für diese Modelle ein. Die Schattierung der Blendshapes kann sich leicht ändern.", FixReach.SharedFiles),
            new SdkMessage("imported with Read/Write disabled", "Model import setting", "Modell-Importeinstellung",
                "Turns on \"Read/Write\" in the import settings of these models.",
                "Schaltet „Read/Write“ in den Importeinstellungen dieser Modelle ein.", FixReach.SharedFiles),

            // ---- without one
            new SdkMessage("uses Unity constraints. Consider", "Unity constraints", "Unity-Constraints") { WholeAvatar = true },
            new SdkMessage("uses Visemes but the Face Mesh", "Visemes without a face mesh", "Viseme ohne Gesichts-Mesh"),
            new SdkMessage("does not contain an Animator", "No Animator", "Kein Animator"),
            new SdkMessage("not imported as a humanoid rig", "Not a humanoid", "Kein Humanoid"),
            new SdkMessage("avatar is disabled in the scene", "Avatar is switched off", "Avatar ist ausgeschaltet"),
            new SdkMessage("Avatar feet are beneath", "Feet below the floor", "Füße unter dem Boden"),
            new SdkMessage("too many VRCHeadChop", "Too many Head Chop components", "Zu viele Head-Chop-Komponenten") { WholeAvatar = true },
            new SdkMessage("Gesture Layer needs valid mask", "Gesture layer mask", "Maske des Gesture-Layers"),
            new SdkMessage("object reference is missing", "Expressions menu or parameters missing", "Expressions-Menü oder -Parameter fehlen"),
            new SdkMessage("too many parameters defined", "Too many parameters", "Zu viele Parameter"),
            new SdkMessage("uses a parameter that is not defined", "Menu parameter missing", "Menü-Parameter fehlt"),
            new SdkMessage("uses an invalid parameter for a control", "Menu parameter invalid", "Menü-Parameter ungültig"),
            new SdkMessage("global PhysBone colliders", "Too many global colliders", "Zu viele globale Collider") { WholeAvatar = true },
            new SdkMessage("Audio sources found on Avatar", "Audio sources", "Audioquellen"),
            new SdkMessage("Stations found on Avatar", "Stations", "Stationen"),
            new SdkMessage("Substance materials", "Substance materials", "Substance-Materialien"),
            new SdkMessage("uses unsupported shader", "Shader not allowed on mobile", "Shader auf Mobilgeräten nicht erlaubt"),
            new SdkMessage("mixture of Write Defaults", "Mixed Write Defaults", "Gemischte Write Defaults"),
            new SdkMessage("Write Defaults disabled where", "Empty animation states", "Leere Animationszustände"),
            new SdkMessage("maximum dependency depth", "PhysBones nested too deeply", "PhysBones zu tief verschachtelt") { WholeAvatar = true },
            new SdkMessage("cyclic dependencies", "PhysBones depend on each other", "PhysBones hängen voneinander ab") { WholeAvatar = true },
            new SdkMessage("Spine hierarchy", "Spine bones", "Wirbelsäulen-Knochen"),
            new SdkMessage("must have head, hands and feet bones", "Bones not assigned", "Knochen nicht zugewiesen"),
            new SdkMessage("split hierarchy", "Bone hierarchy", "Knochen-Hierarchie"),
        };

        private static SdkMessage Known(string sdkText)
        {
            foreach (var message in SDK_MESSAGES)
                if (sdkText != null && sdkText.IndexOf(message.Phrase, StringComparison.OrdinalIgnoreCase) >= 0) return message;
            return null;
        }

        /// <summary>For tests: every phrase has to occur in the SDK's sources.</summary>
        internal static string[] KnownSdkPhrases => Array.ConvertAll(SDK_MESSAGES, m => m.Phrase);

        /// <summary>A short name for one of the SDK's checks.</summary>
        public string SdkTitle(CheckResult result)
        {
            var known = Known(result.Text);
            if (known != null) return L(known.TitleEn, known.TitleDe);
            return result.Severity == CheckSeverity.Blocking ? L("Problem", "Problem") : L("Warning", "Warnung");
        }

        /// <summary>Why the same finding shows up for every outfit. Empty for checks that only see the outfit which is on.</summary>
        public string SdkNote(CheckResult result) => Known(result.Text)?.WholeAvatar != true ? "" : L(
            "The SDK looks at the whole avatar here, including outfits and items that are switched off. So every outfit shows this, and correcting it once is enough.",
            "Das SDK sieht sich hier den ganzen Avatar an, auch ausgeschaltete Outfits und Gegenstände. Deshalb steht das bei jedem Outfit, und einmal korrigieren genügt.");

        /// <summary>What the SDK's correction changes, as far as this tool knows.</summary>
        public string SdkFix(CheckResult result, out FixReach reach)
        {
            var known = Known(result.Text);
            if (known == null || known.FixEn.Length == 0)
            {
                reach = FixReach.Unknown;
                return L("This tool does not know what the VRChat SDK changes here.",
                         "Dieses Werkzeug weiß nicht, was das VRChat SDK hier ändert.");
            }
            reach = known.Reach;
            return L(known.FixEn, known.FixDe);
        }

        public string Reach(FixReach reach)
        {
            switch (reach)
            {
                case FixReach.Scene:
                    return L("Changes this scene. Ctrl+Z takes it back.", "Ändert diese Szene. Strg+Z macht es rückgängig.");
                case FixReach.SceneNoUndo:
                    return L("Changes this scene. Ctrl+Z does not take it back, so save the scene first.",
                             "Ändert diese Szene. Strg+Z macht es nicht rückgängig, speichere die Szene also vorher.");
                case FixReach.SharedFiles:
                    return L("Changes files in the project. Every outfit and avatar that uses them changes too, and Ctrl+Z does not take it back.",
                             "Ändert Dateien im Projekt. Das betrifft jedes Outfit und jeden Avatar, der sie benutzt, und Strg+Z macht es nicht rückgängig.");
                default:
                    return L("Save the scene first. Ctrl+Z may not take it back.",
                             "Speichere die Szene vorher. Strg+Z macht es vielleicht nicht rückgängig.");
            }
        }
    }
}
