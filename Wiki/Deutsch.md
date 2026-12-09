# VRC Outfit Batch Uploader – Deutsches Handbuch

**Ein Avatar-Projekt. Mehrere Outfits. Ein kontrollierter Upload-Workflow.**

[English documentation](Home.md) · [Download v3.3.0](https://github.com/TheSilentD3ath/VRChat-outfit-batch-uploader/releases/tag/3.3.0) · [Changelog](https://github.com/TheSilentD3ath/VRChat-outfit-batch-uploader/blob/main/CHANGELOG.md)

Kostenloses, quelloffenes Unity-Editor-Tool für VRChat-Creator, die mehrere Outfits auf einer gemeinsamen Avatar-Basis pflegen und separat veröffentlichen möchten. Das Tool automatisiert die Konfiguration, Blueprint-Zuordnung und wiederkehrende Build- und Upload-Vorgänge über das VRChat SDK.

> [!IMPORTANT]
> **Release-Pause / Refactoring:** Neue Feature-Releases sind vorübergehend ausgesetzt. Der Fokus liegt auf Zuverlässigkeit, Wartbarkeit und kontrollierbarem Fehlerverhalten. Das Projekt ist nicht aufgegeben. v3.3.0 ist die letzte veröffentlichte und laut Projektstatus in Unity kompilierte und visuell geprüfte Version. Unveröffentlichte Änderungen, etwa Varianten und Erststart-Onboarding, sind noch keine Release-Funktionen. Es gibt keinen festen Termin für die nächste Version.

## 01 / Installation und Voraussetzungen

Unity 2022.3.x, VRChat Avatars SDK über den Creator Companion sowie die benötigten Unity-Buildmodule für Windows, Android oder iOS. Das veröffentlichte Unity-Paket importieren oder den Ordner mit `Editor/` nach `Assets/` kopieren. Doppelte Installationen vermeiden. Öffnen über **Tools → Shiro → Outfit Batch Uploader**. Im VRChat SDK Control Panel anmelden und dieses geöffnet lassen. VRCFury und FaceEmo sind optional; FaceEmo benötigt Modular Avatar. Thry's Avatar Performance Tools muss für den integrierten Optimierer nicht installiert sein.

## 02 / Avatar einrichten

Unter dem Avatar einen konfigurierbaren Container `Outfits` mit einem direkten Kindobjekt je Outfit anlegen. Optional einen Container `Items` für Zubehör verwenden. Avatar-Root und Body-SkinnedMeshRenderer im Tool zuweisen. Das aktive Outfit wird als `Untagged` aktiviert; andere werden per `EditorOnly` vom Build ausgeschlossen. Jedes Outfit erhält eine eigene Blueprint-ID (`avtr_...`). Für bereits hochgeladene Outfits die korrekte ID hinterlegen. Optional eine Basisversion setzen; diese kann die Beschreibung ersetzen oder ergänzt werden.

## 03 / Oberfläche und Upload

**Outfits** zeigt die Outfit-Karten mit Auswahl, Plattform, Upload und Budgetwerten. **New Outfit** zeigt Outfits ohne Blueprint-ID. **Defaults** enthält gemeinsame Vorlagen, Thumbnail-, Textur-, Zubehör- und Backup-Einstellungen. Die Batch-Steuerung bleibt unterhalb der Liste.

**Select** aktiviert ein Outfit ohne Upload. Bei v3.3.0 insbesondere bei einem Outfit ohne ID vor einem manuellen SDK-Upload die PipelineManager-ID kontrollieren. **Upload** lädt ein vorhandenes Outfit hoch. **Express** legt einen neuen Avatar mit den Standardwerten an und speichert dessen ID. **Advanced** erlaubt eine vorherige Kontrolle von Name, Beschreibung, Tags, Sichtbarkeit und Thumbnail. Automatische SDK-Fixes und Dialogbehandlung sind versionsabhängig und erfolgen nach bestem Bemühen. Die Verantwortung für Content-Warnungen und Nutzungsrechte verbleibt beim Nutzer.

Mit **Include in batch** die gewünschten Outfits auswählen, **Dry Run** prüfen und **Upload All** starten. Neue Outfits werden zunächst auf der aktuellen Plattform eingerichtet; weitere Plattformen anschließend per Batch hochladen. Der reguläre Batch gruppiert Plattformen, um Wechsel zu reduzieren, und kann bei Domain Reloads fortsetzen. Eine Wiederaufnahme nach einem vollständigen Unity-Absturz ist nicht garantiert. Fehler und übersprungene Einträge prüfen und bei Bedarf **Retry failed** verwenden.

## 04 / Outfit-Funktionen

**Blendshapes:** Body-Mesh zuweisen, Werte im Inspector einstellen und als Overrides erfassen oder einzeln setzen. Der Batch stellt die ursprünglichen Blendshape-Werte am Ende wieder her. **Items:** Zubehör unter `Items` organisieren und pro Outfit an- oder abwählen. **FaceEmo:** FaceEmo-Menü generieren, das erzeugte `FaceEmoPrefab` beim Outfit über Capture zuordnen und für weitere Outfits wiederholen. Nicht erfasste Prefabs können in mehrere Builds gelangen. Weitere Details: [Blendshapes](Blendshapes.md), [Items](Items.md), [FaceEmo](FaceEmo.md).

## 05 / Performance und Texturen

Die Budgetanzeige berücksichtigt Outfit, ausgewählte Items und gemeinsame Komponenten. Kontakte, Echtzeit-Lichter und Expression-Parameter dienen als Orientierung; VRCFury-Kompression erfolgt erst beim Build. Der SDK-Bericht ist maßgeblich. Über **VRAM** kann eine Vorschau für BC7/DXT1-Kompression und Auflösungslimits angezeigt und bestätigt werden. Zubehörtexturen sind optional und standardmäßig ausgeschlossen. Gemeinsam verwendete Texturen werden innerhalb eines Plans nur einmal verarbeitet.

> [!WARNING]
> Änderungen an Texture-Import-Einstellungen wirken auf das Asset und damit auf alle Outfits, die es verwenden. Sie sind nicht über Unity Undo rückgängig zu machen. Vorher sichern und Vorschau kontrollieren.

## 06 / Daten, Sicherung und Fehlerbehebung

`ProjectSettings/ShiroOutfit_data.json` speichert Outfit-Zuordnungen und Einstellungen; `ProjectSettings/ShiroOutfit_versions.json` speichert Versionswerte. Globale Defaults bleiben in EditorPrefs. Beide JSON-Dateien werden atomar geschrieben und behalten eine .bak-Sicherung. Vor Updates beide Dateien sowie Szene und Projekt sichern. `ProjectSettings/ShiroOutfit_upload.log` kann bei Fehlern helfen; vor Weitergabe personenbezogene Daten und IDs entfernen.

Falls der SDK-Builder nicht verfügbar ist, Control Panel öffnen, Login prüfen und Unity-Kompilierung abwarten. Bei nicht unterstützten SDK-Autofixes die Korrekturen manuell im SDK vornehmen. Bei falschen Gesichtsausdrücken FaceEmo-Zuordnungen und nicht erfasste Prefabs prüfen. Bei fehlgeschlagenem Plattformwechsel Buildmodule und Console kontrollieren. Bei falscher Blueprint-ID nicht weiter hochladen; erst Zuordnung und PipelineManager prüfen. Weitere Hinweise: [Troubleshooting](Troubleshooting.md).

## 07 / Entwicklung, KI und Sicherheit

Sicherheit, nachvollziehbares Verhalten und menschliche Kontrolle haben Vorrang. Claude wird offen zur Fehlersuche, Analyse und zum Refactoring eingesetzt. Für Releases vorgesehener Code wird menschlich geprüft und in Unity getestet; unveröffentlichte Änderungen können noch ungeprüft sein. Keine Sicherheitsgarantie. Beiträge sind willkommen, müssen aber nachvollziehbar, sicher und angemessen getestet sein. Wesentliche KI-Nutzung ist offenzulegen. Keine Zugangsdaten, privaten Assets oder unbereinigten Logs veröffentlichen. [Contribution-Policy (DE/EN)](https://github.com/TheSilentD3ath/VRChat-outfit-batch-uploader/blob/main/CONTRIBUTING.md) · [Security-Policy (DE/EN)](https://github.com/TheSilentD3ath/VRChat-outfit-batch-uploader/blob/main/SECURITY.md).

## 08 / Danksagung und Lizenz

Vielen Dank an meine VRChat-Freunde und Creator-Kollegen, die das Tool in echten Projekten gründlich testen, gezielt Fehler provozieren und Rückmeldung geben.

[Synthos Batch Uploader](https://github.com/GRIMREAPER35487/VRC-Batch-Uploader) ist eine eigenständig weiterentwickelte Abzweigung des ursprünglichen v1.0-Codes. Vielen Dank an Synthos für die freundliche Erwähnung des Ursprungsprojekts und die eigene Weiterentwicklung. Beide Projekte werden unabhängig gepflegt und haben unterschiedliche Funktionsumfänge und Release-Zyklen.

Der Texturoptimierer orientiert sich an [Thry's Avatar Performance Tools](https://github.com/Thryrallo/VRC-Avatar-Performance-Tools). MIT-Lizenz; unabhängiges Community-Projekt, nicht offiziell mit VRChat oder Unity verbunden.
