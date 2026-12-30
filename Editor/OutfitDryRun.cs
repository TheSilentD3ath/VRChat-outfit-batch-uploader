// ============================================================
//  VRC Outfit Batch Uploader — this tool's own checks, dry run & upload log
//  (partial class — lives alongside OutfitBatchUploader.cs)
//
//  Own checks: what this tool can tell without the SDK — IDs and
//  names that collide, missing objects, contacts, lights, mobile
//  shaders. CheckOutfit covers one outfit, CheckAvatar the rest.
//  The dry run prints them for every outfit in the batch; the new
//  workspace shows them next to the SDK's checks.
//
//  Upload log: every batch/Express result is appended to
//  ProjectSettings/ShiroOutfit_upload.log — unlike the Unity
//  console this survives the domain reloads that platform
//  switches trigger mid-batch.
// ============================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ShiroTools
{
    public partial class OutfitBatchUploader
    {
        // ============================================================
        //  Upload log
        // ============================================================
        private static readonly string UPLOAD_LOG_PATH = Path.Combine("ProjectSettings", "ShiroOutfit_upload.log");

        /// <summary>Appends a timestamped line to the upload log. Never throws.</summary>
        internal static void LogUpload(string message)
        {
            try
            {
                var info = new FileInfo(UPLOAD_LOG_PATH);
                if (info.Exists && info.Length > 1_000_000)   // rotate at ~1 MB
                {
                    File.Copy(UPLOAD_LOG_PATH, UPLOAD_LOG_PATH + ".old", true);
                    File.Delete(UPLOAD_LOG_PATH);
                }
                File.AppendAllText(UPLOAD_LOG_PATH,
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
            }
            catch { /* logging must never break an upload */ }
        }

        /// <summary>The "Log" button: opens the upload log in the system's default text editor.</summary>
        private void OpenUploadLog()
        {
            if (!File.Exists(UPLOAD_LOG_PATH))
            {
                SetStatus("No upload log yet — it is created with the first upload.", MessageType.Info);
                return;
            }
            EditorUtility.OpenWithDefaultApp(Path.GetFullPath(UPLOAD_LOG_PATH));
        }

        // ============================================================
        //  Own checks
        // ============================================================
        private static CheckResult Found(CheckSeverity severity, string title, string text, GameObject about = null) => new CheckResult
        {
            Source     = CheckSource.Tool,
            Severity   = severity,
            Title      = title,
            Text       = text,
            ObjectName = about != null ? about.name : "",
            Select     = about != null ? (Action)(() => ShowInScene(about)) : null
        };

        private static void ShowInScene(GameObject go)
        {
            if (go == null) return;
            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);
        }

        /// <summary>What concerns every outfit of this avatar.</summary>
        private List<CheckResult> CheckAvatar(Texts t)
        {
            var found = new List<CheckResult>();
            if (_avatarRoot == null) return found;

            // Variants hang on their outfit's name: renaming the outfit object hides them.
            if (_outfitsParent != null)
            {
                var present = new HashSet<string>(_outfitsParent.transform.Cast<Transform>().Select(o => o.name));
                foreach (var o in OutfitProjectData.GetOrphanedVariants(_avatarRoot.name, present))
                    found.Add(Found(CheckSeverity.Warning, t.CheckVariant, t.VariantOrphaned(o.name, o.baseOutfit)));
            }

            // Everything is stored under the avatar's name, so two of the same name share one record.
            int sameName = _avatarsInScene.Count(a => a != null && a.name == _avatarRoot.name);
            if (sameName > 1)
                found.Add(Found(CheckSeverity.Blocking, t.CheckAvatarName, t.AvatarNameShared(sameName, _avatarRoot.name), _avatarRoot));

            var leftover = FindAvatarChild(FACEEMO_PREFAB_NAME);
            if (leftover != null)
                found.Add(Found(CheckSeverity.Warning, "FaceEmo", t.FaceEmoLeftover, leftover));
            return found;
        }

        /// <summary>What concerns one outfit. Uses the budget counters: call RecomputeBudgetsNow() before
        /// when they have to be exact.</summary>
        private List<CheckResult> CheckOutfit(OutfitEntry o, Texts t)
        {
            var found = new List<CheckResult>();
            void Add(CheckSeverity severity, string title, string text, GameObject about = null) =>
                found.Add(Found(severity, title, text, about));

            if (o.Go == null)
            {
                Add(CheckSeverity.Blocking, o.Name, t.OutfitGone);
                return found;
            }

            // Blueprint ID
            if (string.IsNullOrWhiteSpace(o.BlueprintId))
                Add(CheckSeverity.Info, t.CheckBlueprintId, t.IdMissing);
            else if (!IsValidBlueprintId(o.BlueprintId))
                Add(CheckSeverity.Blocking, t.CheckBlueprintId, t.IdInvalid(Truncate(o.BlueprintId, 40)));
            else
            {
                var others = _outfits.Where(x => x != o && x.BlueprintId == o.BlueprintId).Select(x => x.Name).ToList();
                if (others.Count > 0) Add(CheckSeverity.Blocking, t.CheckBlueprintId, t.IdShared(string.Join(", ", others)));
                else                  Add(CheckSeverity.Ok, t.CheckBlueprintId, t.IdValid);
            }

            // Settings are saved under the outfit's name.
            if (_outfits.Count(x => x.Name == o.Name) > 1)
                Add(CheckSeverity.Blocking, t.CheckName, t.NameShared, o.Go);

            // Platforms
            var platforms = PlatformsOf(o);
            if (platforms.Count == 0) Add(CheckSeverity.Warning, t.CheckPlatforms, t.NoPlatform(GetCurrentPlatform()));
            else                      Add(CheckSeverity.Ok, t.CheckPlatforms, string.Join(", ", platforms));

            // Contacts and lights
            bool pc = GetCurrentPlatform() == UploadPlatform.Windows;
            ContactsFor(o, out int networked, out int total);
            if (total >= CONTACT_HARD_LIMIT)          Add(CheckSeverity.Blocking, t.CheckContacts, t.ContactsOverCap(total, CONTACT_HARD_LIMIT));
            else if (networked > (pc ? 32 : 16))      Add(CheckSeverity.Warning, t.CheckContacts, t.ContactsVeryPoor(networked, pc));
            else                                      Add(CheckSeverity.Ok, t.CheckContacts, t.ContactsFine(networked, total, CONTACT_HARD_LIMIT));

            int lights = LightsFor(o);
            if (lights > 0) Add(CheckSeverity.Warning, t.CheckLights, t.LightsFound(lights), FirstLightOf(o));

            // FaceEmo and blendshapes
            string faceEmo = GetFaceEmoName(o.SettingsName);
            if (!string.IsNullOrEmpty(faceEmo) && FindAvatarChild(faceEmo) == null)
                Add(CheckSeverity.Warning, "FaceEmo", t.FaceEmoGone(faceEmo));

            if (o.BlendShapes.Count > 0 && (_skinRenderer == null || _skinRenderer.sharedMesh == null))
                Add(CheckSeverity.Warning, t.CheckBlendshapes, t.NoSkinMesh);

            // Android and iOS only accept the VRChat/Mobile shaders.
            if (o.BuildAndroid || o.BuildIOS)
            {
                Renderer firstWrong = null;
                var wrong = new HashSet<string>();
                foreach (var renderer in CollectUploadRenderers(o))
                    foreach (var material in renderer.sharedMaterials)
                        if (material != null && material.shader != null &&
                            !material.shader.name.StartsWith("VRChat/Mobile/", StringComparison.Ordinal))
                        {
                            wrong.Add($"{material.name} ({material.shader.name})");
                            if (firstWrong == null) firstWrong = renderer;
                        }

                if (wrong.Count > 0)
                    Add(CheckSeverity.Blocking, t.CheckMobileShaders,
                        t.MobileShadersWrong(wrong.Count, string.Join(", ", wrong.Take(4)) + (wrong.Count > 4 ? ", …" : "")),
                        firstWrong.gameObject);
                else
                    Add(CheckSeverity.Ok, t.CheckMobileShaders, t.MobileShadersFine);
            }
            return found;
        }

        private static List<UploadPlatform> PlatformsOf(OutfitEntry o)
        {
            var platforms = new List<UploadPlatform>();
            if (o.BuildWindows) platforms.Add(UploadPlatform.Windows);
            if (o.BuildAndroid) platforms.Add(UploadPlatform.Android);
            if (o.BuildIOS)     platforms.Add(UploadPlatform.iOS);
            return platforms;
        }

        // ============================================================
        //  Dry run
        // ============================================================
        private void RunDryRun()
        {
            var sb = new StringBuilder();
            int problems = 0, warnings = 0;

            void Add(CheckResult r)
            {
                if (r.Severity == CheckSeverity.Blocking) problems++;
                if (r.Severity == CheckSeverity.Warning) warnings++;
                string mark = r.Severity == CheckSeverity.Blocking ? "✖" : r.Severity == CheckSeverity.Warning ? "⚠"
                            : r.Severity == CheckSeverity.Info ? "•" : "✓";
                sb.AppendLine($"  {mark} {r.Title}: {r.Text}");
            }

            sb.AppendLine($"Dry run — {DateTime.Now:yyyy-MM-dd HH:mm}");
            sb.AppendLine();
            sb.AppendLine("General:");

            using (SdkCompat.HoldPanel())
                Add(SdkCompat.TryGetBuilder(out _)
                    ? Found(CheckSeverity.Ok, "VRChat SDK", "Builder available.")
                    : Found(CheckSeverity.Blocking, "VRChat SDK", "The builder is not available. Look for compile errors in the Console."));
            Add(SdkCompat.IsSignedIn
                ? Found(CheckSeverity.Ok, "Login", "Signed in to VRChat.")
                : Found(CheckSeverity.Warning, "Login", "Not signed in yet. The upload uses the login stored in the VRChat SDK, if there is one."));

            var included = _outfits.Where(o => o.IncludeInBatch).ToList();
            if (included.Count == 0)
                Add(Found(CheckSeverity.Blocking, "Batch", "No outfit has \"Include in batch\" checked."));

            RecomputeBudgetsNow();   // the report needs exact numbers right now
            EnsureItemsBuilt();
            CheckAvatar(Texts.English).ForEach(Add);
            foreach (var o in included)
            {
                sb.AppendLine();
                sb.AppendLine($"Outfit \"{o.Name}\":");
                CheckOutfit(o, Texts.English).ForEach(Add);
            }

            sb.AppendLine();
            sb.AppendLine($"Result: {problems} problem(s), {warnings} warning(s), {included.Count} outfit(s) checked. Nothing was uploaded.");

            string report = sb.ToString();
            Debug.Log("[OutfitBatchUploader] " + report);
            DryRunReportWindow.Open(report, problems, warnings);
        }

        /// <summary>Scrollable report window for the dry run.</summary>
        internal class DryRunReportWindow : EditorWindow
        {
            private string _text = "";
            private int _problems, _warnings;
            private Vector2 _scroll;

            internal static void Open(string text, int problems, int warnings)
            {
                var w = GetWindow<DryRunReportWindow>(true, "Dry run report");
                w._text = text;
                w._problems = problems;
                w._warnings = warnings;
                w.minSize = new Vector2(480, 360);
                w.Show();
            }

            private void OnGUI()
            {
                EditorGUILayout.Space(4);
                if (_problems > 0)
                    EditorGUILayout.HelpBox($"{_problems} problem(s) would stop or break the batch. Fix them first.", MessageType.Error);
                else if (_warnings > 0)
                    EditorGUILayout.HelpBox($"No blockers — {_warnings} warning(s) worth a look.", MessageType.Warning);
                else
                    EditorGUILayout.HelpBox("All checks passed — the batch should run through.", MessageType.Info);

                _scroll = EditorGUILayout.BeginScrollView(_scroll);
                EditorGUILayout.TextArea(_text, EditorStyles.wordWrappedLabel, GUILayout.ExpandHeight(true));
                EditorGUILayout.EndScrollView();

                if (GUILayout.Button("Close", GUILayout.Height(24))) Close();
                EditorGUILayout.Space(4);
            }
        }
    }
}
