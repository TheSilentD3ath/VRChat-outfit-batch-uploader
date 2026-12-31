// ============================================================
//  VRC Outfit Batch Uploader — New Outfit Setup module
//  (partial class — lives alongside OutfitBatchUploader.cs)
//
//  Adds an "Express / Advanced" one-click setup for outfits that
//  do not have a Blueprint ID yet:
//    1. Clears the PipelineManager blueprint ID so the VRChat SDK
//       treats the avatar in the scene as a brand-new avatar.
//    2. Captures / assigns a thumbnail (scene camera with a filled
//       background, or a fixed default image).
//    3. Applies a default description, release status and content
//       warning tags (with optional SPS/DPS auto-detection that
//       adds the "Sexually Suggestive" tag automatically).
//    4. Builds + uploads as a NEW avatar and writes the freshly
//       created Blueprint ID back into the tool automatically.
//  The SDK asks its question about upload rights itself; this tool
//  neither answers it nor accepts SDK corrections on its own.
//
//  Defaults are configured in the "New Outfit Setup" section and
//  stored in EditorPrefs so they persist across sessions.
// ============================================================

using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.Core;
using VRC.SDKBase.Editor.Api;

namespace ShiroTools
{
    public partial class OutfitBatchUploader
    {
        // ---- The five VRChat content-warning tags (exact SDK strings) ----
        private static readonly string[] CONTENT_TAGS =
            { "content_sex", "content_adult", "content_violence", "content_gore", "content_horror" };

        private static string ContentTagLabel(string tag) => tag switch
        {
            "content_sex"      => "Sexually Suggestive",
            "content_adult"    => "Adult Language and Themes",
            "content_violence" => "Graphic Violence",
            "content_gore"     => "Excessive Gore",
            "content_horror"   => "Extreme Horror",
            _                  => tag
        };

        // ---- Defaults prefs keys ----
        private const string NS_DESC        = "ShiroNewOutfit_DescTemplate";
        private const string NS_NAME        = "ShiroNewOutfit_NameTemplate";
        private const string NS_RELEASE     = "ShiroNewOutfit_Release";          // "private" / "public"
        private const string NS_THUMB_MODE  = "ShiroNewOutfit_ThumbMode";        // "scene" / "image"
        private const string NS_THUMB_IMG   = "ShiroNewOutfit_ThumbImagePath";   // asset or absolute path
        private const string NS_BG_COLOR    = "ShiroNewOutfit_BgColor";          // html RGBA
        private const string NS_AUTO_SPS    = "ShiroNewOutfit_AutoDetectSps";
        private const string NS_TAG_PREFIX  = "ShiroNewOutfit_Tag_";             // + content tag

        // ---- Express resume (domain-reload-safe) ----
        private const string SESSION_EXPRESS_PENDING = "Shiro_Express_Pending";
        private const string SESSION_EXPRESS_OUTFIT  = "Shiro_Express_Outfit";
        private const string SESSION_EXPRESS_THUMB   = "Shiro_Express_Thumb";
        private const string SESSION_EXPRESS_DESC    = "Shiro_Express_Desc";
        private const string SESSION_EXPRESS_NAME    = "Shiro_Express_Name";
        private const string SESSION_EXPRESS_TAGS    = "Shiro_Express_Tags";
        private const string SESSION_EXPRESS_RELEASE = "Shiro_Express_Release";
        private const string SESSION_EXPRESS_QUIET   = "Shiro_Express_Quiet";

        // ---- Runtime defaults (loaded lazily) ----
        private bool   _nsLoaded;
        private string _nsDescTemplate;
        private string _nsNameTemplate;
        private string _nsRelease;
        private string _nsThumbMode;
        private string _nsThumbImagePath;
        private Color  _nsBgColor = new Color(0.10f, 0.10f, 0.12f, 1f);
        private bool   _nsAutoSps;
        private readonly Dictionary<string, bool> _nsTagDefaults = new Dictionary<string, bool>();

        // ---- UI state ----
        private bool _nsSectionExpanded;
        private Vector2 _nsDefaultsScroll;
        private string _nsAdvancedOutfit;           // which outfit's advanced panel is open
        private readonly Dictionary<string, AdvancedDraft> _nsDrafts = new Dictionary<string, AdvancedDraft>();

        internal class AdvancedDraft
        {
            public string Name;
            public string Description;
            public string Release = "private";
            public string ThumbMode = "scene";   // "scene" (auto-framed) / "sceneview" (current view) / "image"
            public string ImagePath = "";
            public readonly Dictionary<string, bool> Tags = new Dictionary<string, bool>();
        }

        // ============================================================
        //  Defaults persistence
        // ============================================================
        private void LoadNewSetupDefaults()
        {
            if (_nsLoaded) return;
            _nsLoaded = true;

            _nsDescTemplate   = EditorPrefs.GetString(NS_DESC, "");
            _nsNameTemplate   = EditorPrefs.GetString(NS_NAME, "{outfit}");
            _nsRelease        = EditorPrefs.GetString(NS_RELEASE, "private");
            _nsThumbMode      = EditorPrefs.GetString(NS_THUMB_MODE, "scene");
            _nsThumbImagePath = EditorPrefs.GetString(NS_THUMB_IMG, "");
            _nsAutoSps        = EditorPrefs.GetBool(NS_AUTO_SPS, true);

            string col = EditorPrefs.GetString(NS_BG_COLOR, "1A1A1FFF");
            if (ColorUtility.TryParseHtmlString("#" + col, out var parsed)) _nsBgColor = parsed;

            _nsTagDefaults.Clear();
            foreach (var tag in CONTENT_TAGS)
                _nsTagDefaults[tag] = EditorPrefs.GetBool(NS_TAG_PREFIX + tag, false);
        }

        private void SaveNewSetupDefaults()
        {
            EditorPrefs.SetString(NS_DESC, _nsDescTemplate ?? "");
            EditorPrefs.SetString(NS_NAME, string.IsNullOrWhiteSpace(_nsNameTemplate) ? "{outfit}" : _nsNameTemplate);
            EditorPrefs.SetString(NS_RELEASE, _nsRelease);
            EditorPrefs.SetString(NS_THUMB_MODE, _nsThumbMode);
            EditorPrefs.SetString(NS_THUMB_IMG, _nsThumbImagePath ?? "");
            EditorPrefs.SetBool(NS_AUTO_SPS, _nsAutoSps);
            EditorPrefs.SetString(NS_BG_COLOR, ColorUtility.ToHtmlStringRGBA(_nsBgColor));
            foreach (var tag in CONTENT_TAGS)
                EditorPrefs.SetBool(NS_TAG_PREFIX + tag, _nsTagDefaults.TryGetValue(tag, out var b) && b);
        }

        // ============================================================
        //  GUI — drawn from OnGUI via DrawNewOutfitSetupSection()
        // ============================================================
        private void DrawNewOutfitSetupSection(bool standalone = false)
        {
            LoadNewSetupDefaults();

            int newCount = _outfits.Count(o => o.Go != null && string.IsNullOrWhiteSpace(o.BlueprintId));

            if (!standalone)
            {
                _nsSectionExpanded = EditorGUILayout.Foldout(
                    _nsSectionExpanded,
                    newCount > 0
                        ? $"New Outfit Defaults  ({newCount} outfit(s) need setup — use ⚡/⚙ on each above)"
                        : "New Outfit Defaults",
                    true, EditorStyles.foldoutHeader);

                if (!_nsSectionExpanded) return;
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("New Outfit Defaults", EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();
                    if (newCount > 0)
                        EditorGUILayout.LabelField($"{newCount} need setup", EditorStyles.miniLabel, GUILayout.Width(92));
                }
            }

            // Keep the complete defaults page usable in short editor windows. Individual
            // nested lists retain their own scroll views; wheel routing is registered so
            // the main outfit list's momentum scrolling does not steal this section's input.
            float scrollHeight = Mathf.Clamp(position.height - 220f, 180f, 520f);
            _nsDefaultsScroll = standalone
                ? EditorGUILayout.BeginScrollView(_nsDefaultsScroll, GUILayout.ExpandHeight(true))
                : EditorGUILayout.BeginScrollView(_nsDefaultsScroll, GUILayout.Height(scrollHeight));
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.HelpBox(
                    "These defaults are applied by the ⚡ Express button shown on each outfit that has no Blueprint ID yet. " +
                    "Use ⚙ Advanced on an outfit to override them per upload.",
                    MessageType.Info);
                DrawDefaultsConfig();
                DrawTextureOptDefaults();
                DrawItemDefaultsConfig();

                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField("Backup", EditorStyles.miniBoldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Export settings…", EditorStyles.miniButton))
                        ExportAllSettings();
                    if (GUILayout.Button("Import settings…", EditorStyles.miniButton))
                        ImportAllSettings();
                }
                EditorGUILayout.LabelField(
                    "Exports/imports all per-avatar data (Blueprint IDs, blendshapes, items, FaceEmo, versions) " +
                    "as one JSON file — for backups or moving to another project.",
                    EditorStyles.wordWrappedMiniLabel);
            }
            EditorGUILayout.EndScrollView();
            RegisterNestedScrollRect();
        }

        private void DrawDefaultsConfig()
        {
            EditorGUI.BeginChangeCheck();

            EditorGUILayout.LabelField("Avatar name template", EditorStyles.miniBoldLabel);
            _nsNameTemplate = EditorGUILayout.TextField(_nsNameTemplate);
            EditorGUILayout.LabelField("Tokens: {outfit}, {avatar}", EditorStyles.miniLabel);

            EditorGUILayout.Space(2);
            EditorGUILayout.LabelField("Description template", EditorStyles.miniBoldLabel);
            _nsDescTemplate = EditorGUILayout.TextArea(_nsDescTemplate ?? "", GUILayout.MinHeight(40));

            EditorGUILayout.Space(2);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Release status", GUILayout.Width(110));
                int relIdx = _nsRelease == "public" ? 1 : 0;
                relIdx = EditorGUILayout.Popup(relIdx, new[] { "private", "public" });
                _nsRelease = relIdx == 1 ? "public" : "private";
            }

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Default content warnings", EditorStyles.miniBoldLabel);
            foreach (var tag in CONTENT_TAGS)
            {
                bool cur = _nsTagDefaults.TryGetValue(tag, out var b) && b;
                _nsTagDefaults[tag] = EditorGUILayout.ToggleLeft(ContentTagLabel(tag), cur);
            }
            _nsAutoSps = EditorGUILayout.ToggleLeft(
                "Auto-detect SPS/DPS → add \"Sexually Suggestive\" automatically", _nsAutoSps);

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Thumbnail", EditorStyles.miniBoldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Source", GUILayout.Width(110));
                int tIdx = _nsThumbMode == "image" ? 2 : (_nsThumbMode == "sceneview" ? 1 : 0);
                tIdx = EditorGUILayout.Popup(tIdx, new[]
                {
                    "Standard view (auto-framed front shot)",
                    "Scene view camera (exactly what you see)",
                    "Default image"
                });
                _nsThumbMode = tIdx == 2 ? "image" : (tIdx == 1 ? "sceneview" : "scene");
            }
            if (_nsThumbMode != "image")
            {
                if (_nsThumbMode == "sceneview")
                    EditorGUILayout.LabelField(
                        "Uses your current Scene view angle & position. Arrange the view first, then check with Preview. " +
                        "The scene background is replaced by the fill color below.",
                        EditorStyles.wordWrappedMiniLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Background", GUILayout.Width(110));
                    _nsBgColor = EditorGUILayout.ColorField(_nsBgColor);
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(114);
                    using (new EditorGUI.DisabledScope(_avatarRoot == null))
                    {
                        if (GUILayout.Button("👁 Preview thumbnail", EditorStyles.miniButton, GUILayout.Width(140)))
                        {
                            string p = CaptureSceneThumbnail(_nsThumbMode == "sceneview");
                            if (p != null) ThumbPreviewWindow.Open(p);
                            else SetStatus("Thumbnail preview failed — see Console.", MessageType.Error);
                        }
                    }
                }
            }
            else
            {
                Texture2D tex = null;
                if (!string.IsNullOrEmpty(_nsThumbImagePath) && _nsThumbImagePath.StartsWith("Assets"))
                    tex = AssetDatabase.LoadAssetAtPath<Texture2D>(_nsThumbImagePath);

                var picked = (Texture2D)EditorGUILayout.ObjectField("Image", tex, typeof(Texture2D), false);
                if (picked != null)
                {
                    string p = AssetDatabase.GetAssetPath(picked);
                    if (!string.IsNullOrEmpty(p)) _nsThumbImagePath = p;
                }
                EditorGUILayout.LabelField(string.IsNullOrEmpty(_nsThumbImagePath) ? "(none)" : _nsThumbImagePath,
                    EditorStyles.miniLabel);
            }

            if (EditorGUI.EndChangeCheck())
                SaveNewSetupDefaults();
        }

        /// <summary>Drawn inside the normal outfit row (from DrawOutfitRow) when the outfit has no
        /// Blueprint ID yet — gives the Express / Advanced first-time-setup buttons right there.</summary>
        private void DrawInlineNewOutfitButtons(OutfitEntry entry)
        {
            LoadNewSetupDefaults();

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("First-time setup:", GUILayout.Width(96));

                using (new EditorGUI.DisabledScope(IsBusy))
                {
                    var old = GUI.backgroundColor;
                    GUI.backgroundColor = new Color(0.4f, 0.75f, 1f);
                    if (GUILayout.Button("⚡ Express setup", GUILayout.Height(22)))
                        AfterGui(() => Begin(ExpressSetupAsync(entry)));
                    GUI.backgroundColor = old;

                    bool advOpen = _nsAdvancedOutfit == entry.Name;
                    if (GUILayout.Button(advOpen ? "⚙ Advanced ▲" : "⚙ Advanced ▼", GUILayout.Width(110), GUILayout.Height(22)))
                    {
                        _nsAdvancedOutfit = advOpen ? null : entry.Name;
                        if (_nsAdvancedOutfit == entry.Name) EnsureDraft(entry);
                    }
                }
            }

            if (_nsAdvancedOutfit == entry.Name)
                DrawAdvancedPanel(entry);
        }

        /// <summary>Drops the Express/Advanced drafts. They are keyed by outfit NAME and carry the
        /// avatar name, description and content tags of the upload, so a draft left over from
        /// another avatar would silently decide what a new avatar is published as.</summary>
        private void ResetNewSetupUiState()
        {
            _nsDrafts.Clear();
            _nsAdvancedOutfit = null;
        }

        private void EnsureDraft(OutfitEntry entry)
        {
            if (_nsDrafts.ContainsKey(entry.Name)) return;
            var d = new AdvancedDraft
            {
                Name        = ApplyTokens(_nsNameTemplate, entry),
                Description = ApplyTokens(_nsDescTemplate, entry),
                Release     = _nsRelease,
                ThumbMode   = _nsThumbMode,
                ImagePath   = _nsThumbImagePath
            };
            foreach (var tag in CONTENT_TAGS)
                d.Tags[tag] = _nsTagDefaults.TryGetValue(tag, out var b) && b;
            if (_nsAutoSps && DetectSpsOrDps(entry)) d.Tags["content_sex"] = true;
            _nsDrafts[entry.Name] = d;
        }

        private void DrawAdvancedPanel(OutfitEntry entry)
        {
            if (!_nsDrafts.TryGetValue(entry.Name, out var d)) { EnsureDraft(entry); d = _nsDrafts[entry.Name]; }

            EditorGUILayout.Space(2);
            d.Name        = EditorGUILayout.TextField("Avatar name", d.Name);
            EditorGUILayout.LabelField("Description", EditorStyles.miniBoldLabel);
            d.Description = EditorGUILayout.TextArea(d.Description ?? "", GUILayout.MinHeight(36));

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Release status", GUILayout.Width(110));
                int relIdx = d.Release == "public" ? 1 : 0;
                relIdx = EditorGUILayout.Popup(relIdx, new[] { "private", "public" });
                d.Release = relIdx == 1 ? "public" : "private";
            }

            EditorGUILayout.LabelField("Content warnings", EditorStyles.miniBoldLabel);
            foreach (var tag in CONTENT_TAGS)
                d.Tags[tag] = EditorGUILayout.ToggleLeft(ContentTagLabel(tag),
                    d.Tags.TryGetValue(tag, out var b) && b);

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Thumbnail", GUILayout.Width(110));
                int tIdx = d.ThumbMode == "image" ? 2 : (d.ThumbMode == "sceneview" ? 1 : 0);
                tIdx = EditorGUILayout.Popup(tIdx, new[]
                {
                    "Standard view (auto-framed front shot)",
                    "Scene view camera (exactly what you see)",
                    "Default image"
                });
                d.ThumbMode = tIdx == 2 ? "image" : (tIdx == 1 ? "sceneview" : "scene");
            }
            if (d.ThumbMode == "image")
            {
                Texture2D tex = (!string.IsNullOrEmpty(d.ImagePath) && d.ImagePath.StartsWith("Assets"))
                    ? AssetDatabase.LoadAssetAtPath<Texture2D>(d.ImagePath) : null;
                var picked = (Texture2D)EditorGUILayout.ObjectField("Image", tex, typeof(Texture2D), false);
                if (picked != null)
                {
                    string p = AssetDatabase.GetAssetPath(picked);
                    if (!string.IsNullOrEmpty(p)) d.ImagePath = p;
                }
            }
            else if (GUILayout.Button("👁 Preview thumbnail", EditorStyles.miniButton, GUILayout.Width(140)))
            {
                string p = CaptureSceneThumbnail(d.ThumbMode == "sceneview");
                if (p != null) ThumbPreviewWindow.Open(p);
            }

            EditorGUILayout.Space(2);
            using (new EditorGUI.DisabledScope(IsBusy))
            {
                if (GUILayout.Button("Create & Upload as new avatar", GUILayout.Height(26)))
                    AfterGui(() => Begin(ExpressSetupAsync(entry, d)));
            }
        }

        // ============================================================
        //  Express / new-avatar creation flow
        // ============================================================
        [NonSerialized] private bool _isExpressBusy;   // after a script reload, TryResumeExpress decides anew
        private bool _expressQuietMode;   // true while the Upload-All gate runs several Express setups (one sound at the end instead of one per outfit)

        /// <summary>Uploads an outfit as a new avatar. True when VRChat has it.</summary>
        private async Task<bool> ExpressSetupAsync(OutfitEntry entry, AdvancedDraft draft = null, bool skipConfirm = false)
        {
            if (IsBusy) return false;
            if (_avatarRoot == null)    { SetStatus("No avatar root selected.", MessageType.Error); return false; }
            if (_outfitsParent == null) { SetStatus("No outfits parent found.", MessageType.Error); return false; }

            using (SdkCompat.HoldPanel())
            {
                if (await ConnectAsync() != SdkCompat.Readiness.Ready || this == null || _avatarRoot == null || IsBusy) return false;
                _isExpressBusy = true;
                _expressQuietMode = skipConfirm;
                try
                {
                    return PrepareExpress(entry, draft, skipConfirm) && await UploadExpressAsync();
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                    SetStatus("Express setup failed: " + Truncate(UploadProblem.From(ex).Text, 160), MessageType.Error);
                    return false;
                }
                finally { EndExpress(); }
            }
        }

        /// <summary>Everything before the upload. False when the person cancelled or something is missing.</summary>
        private bool PrepareExpress(OutfitEntry entry, AdvancedDraft draft, bool skipConfirm)
        {
            // Activate the target outfit FIRST (this outfit → Untagged, all others → EditorOnly)
            // so SPS/DPS auto-detection and tags reflect exactly what will be uploaded.
            ActivateOutfit(entry);

            // Resolve the values to use (Advanced draft overrides defaults)
            string name = draft?.Name ?? ApplyTokens(_nsNameTemplate, entry);
            if (string.IsNullOrWhiteSpace(name)) name = entry.Name;
            string desc = draft?.Description ?? ApplyTokens(_nsDescTemplate, entry);
            string release = draft?.Release ?? _nsRelease;
            var tags = ComputeContentTags(entry, draft);

            // Skipped when the batch setup-gate already asked. The rights question is not part of this:
            // the SDK asks it itself, before it builds.
            bool confirmed = skipConfirm || EditorUtility.DisplayDialog(
                "Create new avatar",
                $"This will register \"{entry.Name}\" as a BRAND-NEW VRChat avatar:\n\n" +
                $"• Name: {name}\n" +
                $"• Release: {release}\n" +
                $"• Tags: {(tags.Count == 0 ? "none" : string.Join(", ", tags.Select(ContentTagLabel)))}\n\n" +
                "The VRChat SDK will ask about your rights to the content next.",
                "Create it", "Cancel");
            if (!confirmed) { SetStatus("New-avatar setup cancelled.", MessageType.Warning); return false; }

            SetStatus($"Setting up new avatar for '{entry.Name}'…", MessageType.Info);
            Repaint();

            // 1) Optionally optimize this outfit's textures (VRAM) before uploading
            MaybeOptimizeDuringExpress(entry);

            // 2) Resolve a thumbnail before clearing the shared PipelineManager state.
            string thumbPath = ResolveThumbnailPath(entry, draft);
            if (string.IsNullOrEmpty(thumbPath))
            {
                SetStatus("Could not produce a thumbnail — aborting.", MessageType.Error);
                return false;
            }

            // 3) Persist the complete resume record BEFORE any operation that may trigger
            // a domain reload (scene save or asset refresh).
            SessionState.SetBool(SESSION_EXPRESS_PENDING, true);
            SessionState.SetString(SESSION_EXPRESS_OUTFIT, entry.Name);
            SessionState.SetString(SESSION_EXPRESS_THUMB, thumbPath);
            SessionState.SetString(SESSION_EXPRESS_DESC, desc ?? "");
            SessionState.SetString(SESSION_EXPRESS_NAME, name);
            SessionState.SetString(SESSION_EXPRESS_TAGS, string.Join(";", tags));
            SessionState.SetString(SESSION_EXPRESS_RELEASE, release);
            // Quiet mode is a plain field, so a domain reload during the Upload-All gate
            // resets it to false and the resumed upload plays the per-outfit confirm sound
            // that quiet mode exists to suppress.
            SessionState.SetBool(SESSION_EXPRESS_QUIET, _expressQuietMode);

            // 4) Clear the Blueprint ID so the SDK creates a NEW avatar.
            ClearBlueprintId();

            // 5) Save the scene so the SDK sees the changes.
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            return true;
        }

        /// <summary>Builds and uploads the new avatar from the resume record. True when VRChat has it.
        /// Call while holding the SDK panel.</summary>
        private async Task<bool> UploadExpressAsync()
        {
            // After a domain reload this runs before the GUI has drawn once, so the defaults may be unset.
            LoadNewSetupDefaults();
            _expressQuietMode = SessionState.GetBool(SESSION_EXPRESS_QUIET, _expressQuietMode);

            string outfitName = SessionState.GetString(SESSION_EXPRESS_OUTFIT, "");
            string name       = SessionState.GetString(SESSION_EXPRESS_NAME, outfitName);
            var tags = SessionState.GetString(SESSION_EXPRESS_TAGS, "")
                        .Split(';').Where(s => !string.IsNullOrWhiteSpace(s)).ToList();

            if (AvatarPipeline() == null || !SdkCompat.TryGetBuilder(out var builder))
            {
                SetStatus(AvatarPipeline() == null ? "No PipelineManager on the avatar." : "The VRChat SDK's builder is not available.",
                    MessageType.Error);
                return false;
            }

            SetStatus($"Uploading new avatar '{name}'… The VRChat SDK may ask about your rights to the content first.", MessageType.Info);
            Repaint();

            var newAvatar = new VRCAvatar
            {
                Name          = name,
                Description   = SessionState.GetString(SESSION_EXPRESS_DESC, "") ?? "",
                Tags          = tags,
                ReleaseStatus = SessionState.GetString(SESSION_EXPRESS_RELEASE, "private")
            };

            string problem = null;
            try
            {
                // With a token of our own: without one, the SDK drops the upload when its panel or a scene is closed.
                await builder.BuildAndUpload(_avatarRoot, newAvatar, SessionState.GetString(SESSION_EXPRESS_THUMB, ""),
                    new CancellationTokenSource().Token);
            }
            catch (Exception ex) { problem = DescribeExpressProblem(ex); }

            // The SDK writes the new ID onto the PipelineManager. On some versions that happens a
            // moment AFTER BuildAndUpload returns, so wait up to ~5 seconds for it.
            string newId = AvatarPipeline()?.blueprintId;
            for (int i = 0; i < 25 && problem == null && string.IsNullOrWhiteSpace(newId); i++)
            {
                await Task.Delay(200);
                newId = AvatarPipeline()?.blueprintId;
            }
            return await SettleExpressAsync(outfitName, newId ?? "", problem);
        }

        private static string DescribeExpressProblem(Exception ex)
        {
            var problem = UploadProblem.From(ex);
            if (problem.Kind == ProblemKind.RightsDeclined) return "The rights question was answered with no.";

            Debug.LogException(ex);
            if (problem.Kind != ProblemKind.Validation) return problem.Text;
            // The SDK's exception only says "validation failed". The reasons are in its check results.
            var reasons = SdkCompat.ReadLastChecks().Results.Where(r => r.Severity == CheckSeverity.Blocking).Select(r => r.Text).Distinct();
            return problem.Text + ": " + string.Join(" / ", reasons);
        }

        /// <summary>How it ended is VRChat's to say: the SDK can return without an error although the file
        /// never arrived, and report an error although it did.</summary>
        private async Task<bool> SettleExpressAsync(string outfitName, string newId, string problem)
        {
            bool? arrived = string.IsNullOrWhiteSpace(newId) ? false : await HasFileOnVRChatAsync(newId);

            if (arrived == false)
            {
                string text = problem ?? "The VRChat SDK stopped without an error, but the avatar's file did not arrive.";
                // The SDK treats an ID it finds on the avatar as an existing avatar, so this one cannot be used again.
                string leftover = string.IsNullOrWhiteSpace(newId) ? ""
                    : $" VRChat keeps an empty avatar from this attempt ({newId}); you can delete it there.";
                if (leftover.Length > 0) ClearBlueprintId();
                LogUpload($"FAIL  {outfitName} (Express new avatar): {text}{leftover}");
                SetStatus($"No new avatar for '{outfitName}'. {Truncate(text, 300)}{leftover}", MessageType.Error);
                return false;
            }

            // Persist straight into the project store — works even if the outfit list
            // was rebuilt in the meantime and the UI entry object is stale/gone.
            var entry = _outfits.FirstOrDefault(o => o.Name == outfitName);
            var data = entry?.Data ?? (_avatarRoot != null
                ? OutfitProjectData.GetOutfit(_avatarRoot.name, outfitName)
                : null);
            if (entry != null) entry.BlueprintId = newId;
            if (data != null)
            {
                data.blueprintId = newId;
                if (arrived == true) OutfitProjectData.MarkUploaded(data, GetCurrentPlatform().ToString());
                else                 OutfitProjectData.Save();
            }

            if (arrived == null)
            {
                LogUpload($"CHECK {outfitName} (Express new avatar) → {newId}: VRChat could not be asked whether it arrived. {problem}");
                SetStatus($"VRChat could not be asked whether the new avatar for '{outfitName}' arrived. " +
                          "Look at it on VRChat before you upload it again.", MessageType.Warning);
                return false;
            }

            LogUpload($"OK    {outfitName} (Express new avatar) → {newId}");
            SetStatus($"✓ Created new avatar for '{outfitName}'  →  {newId}", MessageType.Info);
            if (_soundEnabled && !_expressQuietMode) PlayConfirmSound();
            return true;
        }

        /// <summary>Null when VRChat does not answer.</summary>
        private static async Task<bool?> HasFileOnVRChatAsync(string blueprintId)
        {
            bool? answer = null;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                if (attempt > 0) await Task.Delay(2000);
                try
                {
                    if (SdkCompat.ServedFile(await VRCApi.GetAvatar(blueprintId, forceRefresh: true)).Length > 0) return true;
                    answer = false;
                }
                catch (Exception) { /* no answer this time */ }
            }
            return answer;
        }

        private PipelineManager AvatarPipeline() =>
            _avatarRoot != null ? _avatarRoot.GetComponentInChildren<PipelineManager>() : null;

        /// <summary>Called from OnEnable (in the main file) to resume a new-avatar upload
        /// if a domain reload interrupted the flow.</summary>
        private void TryResumeExpress()
        {
            if (_isExpressBusy || !SessionState.GetBool(SESSION_EXPRESS_PENDING, false)) return;
            if (IsBatchRunning) return; // batch takes priority
            _isExpressBusy = true;
            EditorApplication.update += HandleResumeExpress;
        }

        private void HandleResumeExpress()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= HandleResumeExpress;
            Begin(ResumeExpressAsync());
        }

        private async Task ResumeExpressAsync()
        {
            string outfitName = SessionState.GetString(SESSION_EXPRESS_OUTFIT, "");
            using (SdkCompat.HoldPanel())
            {
                try
                {
                    if (await ConnectAsync() != SdkCompat.Readiness.Ready)
                    {
                        SetStatus($"Setting up '{outfitName}' was interrupted by a script reload. {_statusMessage} Then start Express again.",
                            MessageType.Warning);
                        return;
                    }

                    // With an ID on it, the SDK had already created the avatar on VRChat. Starting over would create a second one.
                    string reserved = AvatarPipeline()?.blueprintId ?? "";
                    if (reserved.Length == 0) await UploadExpressAsync();
                    else await SettleExpressAsync(outfitName, reserved, "Unity reloaded its scripts before the avatar's file was sent.");
                }
                finally { EndExpress(); }
            }
        }

        private void EndExpress()
        {
            CleanupTempThumb(SessionState.GetString(SESSION_EXPRESS_THUMB, ""));
            ClearExpressState();
            _isExpressBusy = false;
            Repaint();
        }

        private void ClearExpressState()
        {
            SessionState.EraseBool(SESSION_EXPRESS_PENDING);
            SessionState.EraseString(SESSION_EXPRESS_OUTFIT);
            SessionState.EraseString(SESSION_EXPRESS_THUMB);
            SessionState.EraseString(SESSION_EXPRESS_DESC);
            SessionState.EraseString(SESSION_EXPRESS_NAME);
            SessionState.EraseString(SESSION_EXPRESS_TAGS);
            SessionState.EraseString(SESSION_EXPRESS_RELEASE);
            SessionState.EraseBool(SESSION_EXPRESS_QUIET);
        }

        // ============================================================
        //  Helpers
        // ============================================================
        private void ClearBlueprintId()
        {
            var pm = _avatarRoot.GetComponentInChildren<PipelineManager>();
            if (pm == null) return;
            Undo.RecordObject(pm, "Clear Blueprint ID for new avatar");
            pm.blueprintId = "";
            // Best-effort: reset the "completed setup" flag if it exists on this SDK version
            var f = pm.GetType().GetField("completedSDK3Setup");
            if (f != null && f.FieldType == typeof(bool)) f.SetValue(pm, false);
            EditorUtility.SetDirty(pm);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        private List<string> ComputeContentTags(OutfitEntry entry, AdvancedDraft draft)
        {
            var tags = new List<string>();
            foreach (var tag in CONTENT_TAGS)
            {
                bool on = draft != null
                    ? (draft.Tags.TryGetValue(tag, out var b) && b)
                    : (_nsTagDefaults.TryGetValue(tag, out var d) && d);
                if (on) tags.Add(tag);
            }

            if (draft == null && _nsAutoSps && DetectSpsOrDps(entry) && !tags.Contains("content_sex"))
                tags.Add("content_sex");

            return tags.Distinct().ToList();
        }

        private string ApplyTokens(string template, OutfitEntry entry)
        {
            if (string.IsNullOrEmpty(template)) return "";
            string avatarName = _avatarRoot != null ? _avatarRoot.name : "";
            return template.Replace("{outfit}", entry.Name).Replace("{avatar}", avatarName);
        }

        private static string Truncate(string s, int n) =>
            string.IsNullOrEmpty(s) ? s : (s.Length > n ? s.Substring(0, n) + "…" : s);

        /// <summary>Detects VRChat SPS (VRCFury Haptic Plug/Socket) or DPS markers that will actually
        /// be uploaded for this outfit — i.e. not on an "EditorOnly" (do-not-upload) subtree and not
        /// inside a different outfit. Call AFTER the target outfit has been activated.</summary>
        private bool DetectSpsOrDps(OutfitEntry target)
        {
            if (_avatarRoot == null) return false;

            // SPS — VRCFury haptic components (internal types, matched by name)
            foreach (var comp in _avatarRoot.GetComponentsInChildren<Component>(true))
            {
                if (comp == null) continue;
                string tn = comp.GetType().Name;
                if (tn == "VRCFuryHapticSocket" || tn == "VRCFuryHapticPlug" || tn == "VRCFuryHapticTouchReceiver")
                    if (IsUploadRelevant(comp.transform, target))
                    {
                        Debug.Log($"[OutfitBatchUploader] SPS auto-detection: {tn} on '{comp.gameObject.name}' → adding \"Sexually Suggestive\" tag.");
                        return true;
                    }
            }

            // DPS — name heuristic on GameObjects. "dps" only matches as its own word
            // (so e.g. "HandPSprite" or "SoundPS" can't trigger a false positive).
            foreach (var t in _avatarRoot.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                bool hit = n.Contains("penetrator") || n.Contains("orifice") ||
                           System.Text.RegularExpressions.Regex.IsMatch(n, @"(?<![a-z0-9])dps(?![a-z0-9])");
                if (hit && IsUploadRelevant(t, target))
                {
                    Debug.Log($"[OutfitBatchUploader] DPS auto-detection: object name '{t.name}' → adding \"Sexually Suggestive\" tag.");
                    return true;
                }
            }
            return false;
        }

        /// <summary>True if this transform is part of what gets uploaded for the target outfit:
        /// not under an EditorOnly tag, and not inside a different outfit.</summary>
        private bool IsUploadRelevant(Transform t, OutfitEntry target)
        {
            if (_outfitsParent != null)
            {
                var owner = DirectChildUnder(_outfitsParent.transform, t);
                if (owner != null)
                    return owner.gameObject == target?.Go && !IsUnderEditorOnlyBelowOwner(t, owner);
            }

            EnsureItemsBuilt();
            if (_itemsParent != null)
            {
                var owner = DirectChildUnder(_itemsParent.transform, t);
                if (owner != null)
                    return target != null && ItemIncludedFor(target.Name, owner.name) &&
                           !IsUnderEditorOnlyBelowOwner(t, owner);
            }

            return !IsUnderEditorOnly(t);
        }

        /// <summary>True if the transform or any ancestor (up to the avatar root) is tagged "EditorOnly".</summary>
        private bool IsUnderEditorOnly(Transform t)
        {
            Transform cur = t;
            Transform rootT = _avatarRoot != null ? _avatarRoot.transform : null;
            while (cur != null)
            {
                if (cur.CompareTag("EditorOnly")) return true;
                if (cur == rootT) break;
                cur = cur.parent;
            }
            return false;
        }

        // ---- Thumbnail ----
        private string ResolveThumbnailPath(OutfitEntry entry, AdvancedDraft draft)
        {
            string mode = draft != null ? draft.ThumbMode : _nsThumbMode;
            string imgPath = draft != null ? draft.ImagePath : _nsThumbImagePath;

            if (mode == "image" && !string.IsNullOrEmpty(imgPath))
            {
                try
                {
                    string abs = imgPath.StartsWith("Assets")
                        ? Path.GetFullPath(imgPath)
                        : imgPath;
                    if (File.Exists(abs)) return abs;
                    Debug.LogWarning("[OutfitBatchUploader] Default thumbnail image not found, falling back to scene capture: " + abs);
                }
                catch (Exception ex) { Debug.LogWarning("[OutfitBatchUploader] Thumbnail path error: " + ex.Message); }
            }

            return CaptureSceneThumbnail(mode == "sceneview");
        }

        /// <summary>Renders the avatar with a temporary camera against a solid (filled) background
        /// and writes a 1200x900 PNG to a temp file. Returns the absolute path or null.
        /// With <paramref name="useSceneView"/> the current Scene view's camera angle/position/FOV
        /// is used (exactly what you see); otherwise a standard auto-framed front shot.</summary>
        private string CaptureSceneThumbnail(bool useSceneView = false)
        {
            const int W = 1200, H = 900;
            GameObject camGo = null;
            RenderTexture rt = null;
            RenderTexture prevActive = RenderTexture.active;
            try
            {
                camGo = new GameObject("~ShiroThumbCam") { hideFlags = HideFlags.HideAndDontSave };
                var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = _nsBgColor;           // fills the background
                cam.fieldOfView = 30f;
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = 100f;

                if (useSceneView)
                {
                    var sv = SceneView.lastActiveSceneView;
                    if (sv != null && sv.camera != null)
                    {
                        cam.transform.position = sv.camera.transform.position;
                        cam.transform.rotation = sv.camera.transform.rotation;
                        cam.fieldOfView        = sv.camera.fieldOfView;
                        cam.orthographic       = sv.camera.orthographic;
                        cam.orthographicSize   = sv.camera.orthographicSize;
                    }
                    else
                    {
                        Debug.LogWarning("[OutfitBatchUploader] No Scene view open — falling back to the standard auto-framed thumbnail.");
                        useSceneView = false;
                    }
                }

                if (!useSceneView)
                {
                    // Frame the avatar from the renderers' combined bounds
                    Bounds b = ComputeRenderBounds(_avatarRoot);
                    Vector3 center = b.center;
                    float radius = Mathf.Max(0.25f, b.extents.magnitude);
                    float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                    // Slightly above center, looking at the upper body
                    Vector3 dir = new Vector3(0f, 0.15f, 1f).normalized;
                    cam.transform.position = center + dir * dist * 1.05f + Vector3.up * radius * 0.15f;
                    cam.transform.LookAt(center + Vector3.up * radius * 0.15f);
                }

                rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();

                byte[] png = tex.EncodeToPNG();
                DestroyImmediate(tex);

                string path = Path.Combine(Path.GetTempPath(),
                    "shiro_thumb_" + DateTime.Now.Ticks + ".png");
                File.WriteAllBytes(path, png);
                return path;
            }
            catch (Exception ex)
            {
                Debug.LogError("[OutfitBatchUploader] Thumbnail capture failed: " + ex);
                return null;
            }
            finally
            {
                RenderTexture.active = prevActive;
                if (rt != null) { rt.Release(); DestroyImmediate(rt); }
                if (camGo != null) DestroyImmediate(camGo);
            }
        }

        private static Bounds ComputeRenderBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(false)
                .Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray();
            if (renderers.Length == 0)
                return new Bounds(root.transform.position + Vector3.up, Vector3.one);
            Bounds b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        private static void CleanupTempThumb(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
                string fullPath = Path.GetFullPath(path);
                string tempRoot = Path.GetFullPath(Path.GetTempPath())
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string parent = Path.GetDirectoryName(fullPath)?.TrimEnd(
                    Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string fileName = Path.GetFileName(fullPath);
                if (string.Equals(parent, tempRoot, StringComparison.OrdinalIgnoreCase) &&
                    fileName.StartsWith("shiro_thumb_", StringComparison.Ordinal) &&
                    fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    File.Delete(fullPath);
            }
            catch { /* ignore */ }
        }

        /// <summary>Small window that shows exactly what the captured VRChat thumbnail will look like.</summary>
        internal class ThumbPreviewWindow : EditorWindow
        {
            private Texture2D _tex;
            private string _path;
            private Action _onUpload;   // optional: shown as an "Upload" button (used by the per-outfit Thumb update)

            internal static void Open(string pngPath, Action onUpload = null)
            {
                try
                {
                    var bytes = File.ReadAllBytes(pngPath);
                    var tex = new Texture2D(2, 2);
                    if (!tex.LoadImage(bytes)) { DestroyImmediate(tex); return; }

                    var w = GetWindow<ThumbPreviewWindow>(true, "Thumbnail preview");
                    if (w._tex != null) DestroyImmediate(w._tex);
                    CleanupTempThumb(w._path);
                    w._tex = tex;
                    w._path = pngPath;
                    w._onUpload = onUpload;
                    w.minSize = new Vector2(430, 400);
                    w.Show();
                }
                catch (Exception ex)
                {
                    Debug.LogError("[OutfitBatchUploader] Could not open thumbnail preview: " + ex.Message);
                }
            }

            private void OnGUI()
            {
                if (_tex == null) { Close(); return; }

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("This is exactly what the VRChat thumbnail will look like:", EditorStyles.miniBoldLabel);
                EditorGUILayout.Space(2);

                float aspect = (float)_tex.width / _tex.height;
                Rect r = GUILayoutUtility.GetAspectRect(aspect);
                GUI.DrawTexture(r, _tex, ScaleMode.ScaleToFit);

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField(
                    "Not happy? Adjust the Scene view (or the background color) and press Preview again.",
                    EditorStyles.wordWrappedMiniLabel);

                if (_onUpload != null)
                {
                    var old = GUI.backgroundColor;
                    GUI.backgroundColor = new Color(0.4f, 0.75f, 1f);
                    if (GUILayout.Button("⬆ Upload this thumbnail", GUILayout.Height(28)))
                    {
                        var cb = _onUpload;
                        _path = null;      // keep the file — the upload needs it (it cleans up itself)
                        Close();
                        cb();
                        return;
                    }
                    GUI.backgroundColor = old;
                }
                if (GUILayout.Button(_onUpload != null ? "Cancel" : "Close", GUILayout.Height(24))) Close();
            }

            private void OnDestroy()
            {
                if (_tex != null) DestroyImmediate(_tex);
                CleanupTempThumb(_path);
            }
        }
    }
}
